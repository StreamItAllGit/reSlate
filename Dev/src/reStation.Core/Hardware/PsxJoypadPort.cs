// @module: reStation.Core.Hardware.PsxJoypadPort
// @purpose: SIO0 joypad/memory-card serial port (0x1F801040-0x1F80104F) speaking Port 1+2 digital/analog DualShock and 0x81 Memory Card protocols.
// @depends-on: reStation.Core.Cpu.PsxCpu, reStation.Core.Hardware.PsxTimersAndDma, reStation.Core.Hardware.SioMemCardProtocol
// @exports: PsxJoypadPort
// @owner: devv-cpu-cd (T2)

using reStation.Core.Cpu;

namespace reStation.Core.Hardware;

/// <summary>Direct-I/O controller port for titles that bypass the BIOS pad driver (libpad / custom SIO drivers).</summary>
public sealed partial class PsxJoypadPort
{
    /// <summary>Approximate byte transfer + /ACK latency at the default 250 kHz baud (in CPU cycles).</summary>
    public const long AckDelayCycles = 1088;
    /// <summary>Finite /ACK low pulse width in CPU cycles (~2.8 us at 33.8688 MHz).</summary>
    public const long AckPulseCycles = 96;
    private const uint SnapshotMarker = 0x55534A52U; // "RJSU"

    private readonly PsxCpu _cpu;
    private readonly SioMemCardProtocol _memCard;
    private readonly PadPortState[] _ports = [new(), new()];
    private readonly byte[] _response = new byte[9];
    private int _responseLength;
    private int _sequence = -1;
    private int _activePort;
    private byte _cmd;
    private byte _rxData = 0xFF;
    private bool _rxPending;
    private bool _ackLine;
    private bool _irqPending;
    private long _ackAtCycle = long.MaxValue;
    private long _ackEndCycle = long.MaxValue;
    private ushort _mode, _control, _baud;

    public PsxJoypadPort(PsxCpu cpu)
    {
        _cpu = cpu ?? throw new ArgumentNullException(nameof(cpu));
        _memCard = new SioMemCardProtocol(() => _cpu.Bios.MemCard);
    }

    internal SioMemCardProtocol MemCardProtocol => _memCard;

    /// <summary>When true, port 1 answers as an analog gamepad (ID 0x73) instead of a digital pad (0x41).</summary>
    public bool AnalogMode
    {
        get => IsPortCurrentlyAnalog(0);
        set
        {
            _ports[0].ExplicitAnalogOverride = value;
            _ports[0].ConfigAnalogMode = value;
        }
    }

    /// <summary>Raised cleanly on host rumble motor updates <c>(portIndex, smallMotor, largeMotor)</c> without mutating guest RAM.</summary>
    public Action<int, byte, byte>? OnRumbleRequested { get; set; }

    public long BytesTransferred { get; private set; }
    public long NextWakeCycle => Math.Min(_ackAtCycle, _ackEndCycle);

    public byte Read8(uint address) => (byte)Read16(address);

    public ushort Read16(uint address)
    {
        if (_ackAtCycle != long.MaxValue || _ackEndCycle != long.MaxValue) TickTo(_cpu.TotalCycles);
        switch (address & 0xFU)
        {
            case 0x0:
                byte value = _rxPending ? _rxData : (byte)0xFF;
                _rxPending = false;
                return value;
            case 0x4: return (ushort)(0x0005 | (_rxPending ? 0x0002 : 0) | (_ackLine ? 0x0080 : 0) | (_irqPending ? 0x0200 : 0));
            case 0x8: return _mode;
            case 0xA: return _control;
            case 0xE: return _baud;
            default: return 0;
        }
    }

    public void Write8(uint address, byte value) => Write16(address, value);

    public void Write16(uint address, ushort value)
    {
        if (_ackAtCycle != long.MaxValue || _ackEndCycle != long.MaxValue) TickTo(_cpu.TotalCycles);
        switch (address & 0xFU)
        {
            case 0x0: Transfer((byte)value); break;
            case 0x8: _mode = value; break;
            case 0xA:
                _control = (ushort)(value & ~0x0050);
                if ((value & 0x0010) != 0) _irqPending = false;
                if ((value & 0x0040) != 0) Reset();
                if ((value & 0x0002) == 0)
                {
                    FlushPendingRumble(_activePort);
                    _sequence = -1;
                    _memCard.ResetSession();
                    _ackAtCycle = long.MaxValue;
                    _ackEndCycle = long.MaxValue;
                    _ackLine = false;
                }
                break;
            case 0xE: _baud = value; break;
        }
    }

    /// <summary>Raises IRQ7 and starts the finite /ACK pulse, then deasserts /ACK after <see cref="AckPulseCycles"/>.</summary>
    public void TickTo(long totalCycles)
    {
        if (totalCycles >= _ackAtCycle)
        {
            long pulseEnd = _ackAtCycle + AckPulseCycles;
            _ackAtCycle = long.MaxValue;
            _ackLine = true;
            _ackEndCycle = pulseEnd;
            _irqPending = true;
            if ((_control & 0x1000) != 0) _cpu.TimersAndDma.RaiseIrq(PsxIrq.Controller);
        }
        if (totalCycles >= _ackEndCycle)
        {
            _ackEndCycle = long.MaxValue;
            _ackLine = false;
        }
    }

    /// <summary>Returns the last reported <c>(smallMotor, largeMotor)</c> intensities for <paramref name="port"/> (<c>0..1</c>).</summary>
    public (byte SmallMotor, byte LargeMotor) GetMotorState(int port) =>
        (uint)port < 2 ? (_ports[port].SmallMotor, _ports[port].LargeMotor) : ((byte)0, (byte)0);

    private void Transfer(byte tx)
    {
        BytesTransferred++;
        _ackLine = false;
        _ackEndCycle = long.MaxValue;
        bool port2 = (_control & 0x2000) != 0;
        int port = port2 ? 1 : 0;
        bool ack;
        if (_memCard.IsActive)
        {
            (_rxData, ack) = _memCard.TransferByte(tx);
        }
        else if (_sequence < 0)
        {
            if (tx == SioMemCardProtocol.AddressSelect)
            {
                (_rxData, ack) = _memCard.BeginSession(port);
            }
            else
            {
                ack = tx == 0x01 && IsPortConnected(port);
                _rxData = 0xFF;
                if (ack)
                {
                    _activePort = port;
                    _sequence = 0;
                }
            }
        }
        else if (_sequence == 0)
        {
            _cmd = tx;
            if (TryBuildCommandResponse(_activePort, tx))
            {
                _rxData = _response[0];
                _sequence = 1;
                ack = true;
            }
            else
            {
                _rxData = 0xFF;
                ack = false;
                _sequence = -1;
            }
        }
        else
        {
            ApplyTxPayloadByte(_activePort, _sequence, tx);
            _rxData = _sequence < _responseLength ? _response[_sequence] : (byte)0xFF;
            _sequence++;
            ack = _sequence < _responseLength;
            if (!ack)
            {
                FlushPendingRumble(_activePort);
                _sequence = -1;
            }
        }
        _rxPending = true;
        _ackAtCycle = ack ? _cpu.TotalCycles + AckDelayCycles : long.MaxValue;
    }

    private void Reset()
    {
        ResetTransientSio0State();
        _mode = 0;
        _control = 0;
        _baud = 0;
    }

    private void ResetTransientSio0State()
    {
        _sequence = -1;
        _activePort = 0;
        _memCard.ResetSession();
        _rxPending = false;
        _ackLine = false;
        _irqPending = false;
        for (int i = 0; i < _ports.Length; i++)
        {
            _ports[i].Reset();
            OnRumbleRequested?.Invoke(i, 0, 0);
        }
        _ackAtCycle = long.MaxValue;
        _ackEndCycle = long.MaxValue;
    }

    public void WriteSnapshotState(BinaryWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        w.Write(SnapshotMarker);
        w.Write(_mode); w.Write(_control); w.Write(_baud); w.Write(AnalogMode);
    }

    public void ReadSnapshotState(BinaryReader r)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (r.ReadUInt32() != SnapshotMarker) throw new InvalidDataException("Snapshot joypad marker mismatch.");
        _mode = r.ReadUInt16(); _control = r.ReadUInt16(); _baud = r.ReadUInt16();
        bool analog = r.ReadBoolean();
        ResetTransientSio0State();
        _ports[0].ExplicitAnalogOverride = analog;
        _ports[0].ConfigAnalogMode = analog;
    }
}
