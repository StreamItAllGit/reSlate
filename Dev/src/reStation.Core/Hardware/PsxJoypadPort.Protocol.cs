// @module: reStation.Core.Hardware.PsxJoypadPort.Protocol
// @purpose: Per-port DualShock 0x42-0x4D / 0x73 state machine, actuator motor mapping, and haptic callback dispatch (T2).
// @depends-on: reStation.Core.Cpu.PsxCpu
// @exports: PsxJoypadPort (partial)

namespace reStation.Core.Hardware;

public sealed partial class PsxJoypadPort
{
    internal sealed class PadPortState
    {
        public bool? ExplicitAnalogOverride;
        public bool ConfigMode;
        public bool ConfigAnalogMode;
        public bool Locked;
        public readonly byte[] ActuatorMap = [0x00, 0x01, 0xFF, 0xFF, 0xFF, 0xFF];
        public byte SmallMotor;
        public byte LargeMotor;
        public byte PendingSmallMotor;
        public byte PendingLargeMotor;
        public bool HasPendingRumble;

        public void Reset()
        {
            ConfigMode = false;
            ConfigAnalogMode = false;
            Locked = false;
            SmallMotor = 0;
            LargeMotor = 0;
            PendingSmallMotor = 0;
            PendingLargeMotor = 0;
            HasPendingRumble = false;
        }
    }

    private string ResolvePortType(int port)
    {
        PadPortState state = _ports[port];
        if (state.ExplicitAnalogOverride is { } ov)
            return ov ? PsxPadTypes.AnalogDualStick : PsxPadTypes.Digital;

        string raw = port == 0 ? _cpu.Settings.PadPort1Type : _cpu.Settings.PadPort2Type;
        return PsxPadTypes.Normalize(raw, port == 0 ? PsxPadTypes.AnalogDualStick : PsxPadTypes.None);
    }

    private bool IsPortConnected(int port) => !string.Equals(ResolvePortType(port), PsxPadTypes.None, StringComparison.Ordinal);

    private bool IsPortAnalogCapable(int port) => string.Equals(ResolvePortType(port), PsxPadTypes.AnalogDualStick, StringComparison.Ordinal);

    private bool IsPortCurrentlyAnalog(int port)
    {
        PadPortState state = _ports[port];
        if (state.ExplicitAnalogOverride is { } ov)
            return ov;
        if (!IsPortAnalogCapable(port))
            return false;
        return state.ConfigAnalogMode || string.Equals(ResolvePortType(port), PsxPadTypes.AnalogDualStick, StringComparison.Ordinal);
    }

    private bool TryBuildCommandResponse(int port, byte cmd)
    {
        PadPortState state = _ports[port];
        bool analogCapable = IsPortAnalogCapable(port);
        if (!analogCapable)
        {
            if (cmd != 0x42) return false;
            BuildDigitalResponse(port);
            return true;
        }

        switch (cmd)
        {
            case 0x42:
                if (state.ConfigMode) FillHeader(0xF3);
                else if (IsPortCurrentlyAnalog(port)) BuildAnalogResponse(port);
                else BuildDigitalResponse(port);
                return true;
            case 0x43:
                if (state.ConfigMode) FillHeader(0xF3);
                else if (IsPortCurrentlyAnalog(port)) BuildAnalogResponse(port);
                else BuildDigitalResponse(port);
                return true;
            case 0x44:
                FillHeader(0xF3);
                return true;
            case 0x45:
                FillHeader(0xF3, 0x03, 0x02, IsPortCurrentlyAnalog(port) ? (byte)0x01 : (byte)0x00, 0x02, 0x01, 0x00);
                return true;
            case 0x46:
                FillHeader(0xF3, 0x00, 0x00, 0x01, 0x02, 0x00, 0x0A);
                return true;
            case 0x47:
                FillHeader(0xF3, 0x00, 0x00, 0x02, 0x00, 0x01, 0x00);
                return true;
            case 0x4C:
                FillHeader(0xF3, 0x00, 0x00, 0x00, 0x04, 0x00, 0x00);
                return true;
            case 0x4D:
                FillHeader(
                    0xF3,
                    state.ActuatorMap[0], state.ActuatorMap[1], state.ActuatorMap[2],
                    state.ActuatorMap[3], state.ActuatorMap[4], state.ActuatorMap[5]);
                return true;
            default:
                return false;
        }
    }

    private void ApplyTxPayloadByte(int port, int seq, byte tx)
    {
        PadPortState state = _ports[port];
        if (!IsPortAnalogCapable(port))
            return;

        int slot = seq - 2;
        if (_cmd == 0x43 && seq == 2)
        {
            state.ConfigMode = tx == 0x01;
            return;
        }

        if (_cmd == 0x44)
        {
            if (seq == 2 && !state.Locked)
                state.ConfigAnalogMode = (tx & 0x01) != 0;
            else if (seq == 3)
                state.Locked = tx == 0x03;
            return;
        }

        if (_cmd == 0x46 && seq == 2 && tx == 0x01)
        {
            _response[4] = 0x01; _response[5] = 0x01; _response[6] = 0x01; _response[7] = 0x14;
            return;
        }

        if (_cmd == 0x4C && seq == 2 && tx == 0x01)
        {
            _response[5] = 0x07;
            return;
        }

        if (_cmd == 0x4D && slot is >= 0 and < 6)
        {
            state.ActuatorMap[slot] = tx;
            return;
        }

        if (_cmd == 0x42 && slot is >= 0 and < 6)
        {
            byte mapped = state.ActuatorMap[slot];
            if (mapped == 0x00)
            {
                state.PendingSmallMotor = tx != 0 ? (byte)0xFF : (byte)0x00;
                state.HasPendingRumble = true;
            }
            else if (mapped == 0x01)
            {
                state.PendingLargeMotor = tx;
                state.HasPendingRumble = true;
            }
        }
    }

    private void FlushPendingRumble(int port)
    {
        if ((uint)port >= 2) return;
        PadPortState state = _ports[port];
        if (!state.HasPendingRumble) return;
        state.HasPendingRumble = false;

        byte nextSmall = state.PendingSmallMotor;
        byte nextLarge = state.PendingLargeMotor;
        state.SmallMotor = nextSmall;
        state.LargeMotor = nextLarge;
        OnRumbleRequested?.Invoke(port, nextSmall, nextLarge);
    }

    private void FillHeader(byte id, byte b2 = 0, byte b3 = 0, byte b4 = 0, byte b5 = 0, byte b6 = 0, byte b7 = 0)
    {
        _response[0] = id; _response[1] = 0x5A;
        _response[2] = b2; _response[3] = b3;
        _response[4] = b4; _response[5] = b5;
        _response[6] = b6; _response[7] = b7;
        _responseLength = 8;
    }

    private void BuildDigitalResponse(int port)
    {
        ushort pressedLow = (ushort)~_cpu.GetControllerButtons(port);
        _response[0] = 0x41; _response[1] = 0x5A;
        _response[2] = (byte)pressedLow; _response[3] = (byte)(pressedLow >> 8);
        _responseLength = 4;
    }

    private void BuildAnalogResponse(int port)
    {
        ushort pressedLow = (ushort)~_cpu.GetControllerButtons(port);
        (byte lx, byte ly, byte rx, byte ry) = _cpu.GetControllerAxes(port);
        FillHeader(0x73, (byte)pressedLow, (byte)(pressedLow >> 8), rx, ry, lx, ly);
    }
}
