// @module: reStation.Player.HostRumbleDispatcher
// @purpose: Throttled 2-port haptic rumble dispatcher routing PsxJoypadPort motor requests to reEngine.Host.Input.Sdl3GamepadProvider (T2).
// @depends-on: System.Diagnostics, reEngine.Host.Contracts, reEngine.Host.Input, reStation.Core
// @exports: HostRumbleDispatcher

using System.Diagnostics;
using reEngine.Host.Contracts;
using reEngine.Host.Input;
using reStation.Core;

namespace reStation.Player;

/// <summary>Routes guest Port 1+2 motor requests through <see cref="Sdl3GamepadProvider"/> with delta/100ms throttling and clean mute-on-pause.</summary>
internal sealed class HostRumbleDispatcher : IDisposable
{
    private const double KeepaliveIntervalMs = 100.0;
    private const uint RumblePulseDurationMs = 200u;

    private readonly Sdl3GamepadProvider _provider;
    private readonly RecompSettings _settings;
    private readonly object _sync = new();
    private readonly (byte Small, byte Large)[] _requested = new (byte, byte)[2];
    private readonly (byte Small, byte Large)[] _lastSent = new (byte, byte)[2];
    private readonly long[] _lastSentTicks = new long[2];
    private bool _disposed;

    public HostRumbleDispatcher(Sdl3GamepadProvider provider, RecompSettings settings)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    }

    /// <summary>Queues guest motor intensities from SIO0 without blocking the CPU thread.</summary>
    public void OnGuestRumble(int port, byte smallMotor, byte largeMotor)
    {
        if ((uint)port >= 2) return;
        lock (_sync)
        {
            _requested[port] = (smallMotor, largeMotor);
        }
    }

    /// <summary>Flushes delta or 100 ms keepalive haptics to connected SDL3 controllers; mutes cleanly when paused, unfocused, or disabled.</summary>
    public void Tick(bool pausedOrDrawerOpen, bool windowFocused)
    {
        if (_disposed) return;
        bool active = _settings.IsRumbleEnabled && !pausedOrDrawerOpen && windowFocused;
        long now = Stopwatch.GetTimestamp();

        for (int port = 0; port < 2; port++)
        {
            (byte small, byte large) desired;
            (byte prevSmall, byte prevLarge) sent;
            long prevTicks;
            lock (_sync)
            {
                desired = active ? _requested[port] : ((byte)0, (byte)0);
                sent = _lastSent[port];
                prevTicks = _lastSentTicks[port];
            }

            bool changed = desired.small != sent.prevSmall || desired.large != sent.prevLarge;
            bool nonZero = desired.small != 0 || desired.large != 0;
            double elapsedMs = prevTicks == 0 ? KeepaliveIntervalMs : (now - prevTicks) * 1000.0 / Stopwatch.Frequency;
            if (!changed && (!nonZero || elapsedMs < KeepaliveIntervalMs))
                continue;

            ushort lowFreq = (ushort)(desired.large * 257);
            ushort highFreq = (ushort)(desired.small * 257);
            uint duration = nonZero ? RumblePulseDurationMs : 0u;
            _ = _provider.TryRumble(port, new HostRumbleRequest(lowFreq, highFreq, duration));

            lock (_sync)
            {
                _lastSent[port] = desired;
                _lastSentTicks[port] = now;
            }
        }
    }

    public void StopAll()
    {
        for (int port = 0; port < 2; port++)
        {
            _ = _provider.TryRumble(port, new HostRumbleRequest(0, 0, 0));
            lock (_sync)
            {
                _requested[port] = (0, 0);
                _lastSent[port] = (0, 0);
                _lastSentTicks[port] = Stopwatch.GetTimestamp();
            }
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        StopAll();
        _disposed = true;
    }
}
