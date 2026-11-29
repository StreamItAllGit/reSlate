// @module: reStation.Player.HostInputMapper
// @purpose: Aggregates SDL3 keyboard, mouse delta/buttons, and 2-port Sdl3GamepadProvider axes/buttons into reSlate HostInputState.
// @depends-on: reEngine.Host.Contracts, reEngine.Host.Input, reStation.Contracts, reStation.Core, reStation.Core.Cpu, reStation.Core.Input
// @exports: HostInputMapper
// @owner: devv-player-ui (T6)

using reEngine.Host.Contracts;
using reEngine.Host.Input;
using reStation.Contracts;
using reStation.Core;
using reStation.Core.Cpu;
using reStation.Core.Input;

namespace reStation.Player;

/// <summary>Reads SDL3 input devices and maps Port 1+2 controls into <see cref="HostInputState"/> and <see cref="PsxCpu"/>.</summary>
internal static unsafe class HostInputMapper
{
    private const float StickDeadzone = 0.15f;

    public static HostInputState BuildLiveInputFromProvider(
        IReStationCpuEx cpu,
        bool drawerOpen,
        bool sdlAvailable,
        RecompSettings settings,
        KeyBindingsConfig? globalBindings,
        IModuleInputProfileProvider? profileProvider,
        Sdl3GamepadProvider provider,
        ref float dx,
        ref float dy,
        bool wheelUp,
        bool wheelDown,
        ReadOnlySpan<byte> latchedKeys,
        uint latchedMouseMask,
        INativeGameActionHook? nativeHook,
        ISet<string> prevNativeActions,
        List<string> activeNativeBuffer,
        List<string> pressedNativeBuffer,
        out bool releaseMouseCapture,
        out (float RightX, float RightY) port0RightStick
#if DEBUG || RESTATION_TEST_AUTOMATION
        , DebugAutomationDiagnostics? diagnostics = null
#endif
        )
    {
        ArgumentNullException.ThrowIfNull(provider);
        IReadOnlyList<HostGamepadPortSnapshot> ports = sdlAvailable ? provider.PollAllPorts() : Array.Empty<HostGamepadPortSnapshot>();
        HostGamepadPortSnapshot port0 = ports.Count > 0 ? ports[0] : default;
        port0RightStick = port0.IsConnected ? (port0.RightX, port0.RightY) : (0f, 0f);

        if (drawerOpen)
        {
            dx = 0f; dy = 0f; releaseMouseCapture = false; prevNativeActions.Clear();
            if (cpu is PsxCpu drawerCpu)
            {
                ModernInputController.ApplyToCpu(drawerCpu, default, settings);
                drawerCpu.SetControllerState(1, 0, 0x80, 0x80, 0x80, 0x80);
            }
            return default;
        }

        ReadSnapshotKeyboardAndMouse(sdlAvailable, latchedKeys, latchedMouseMask, out byte[] mergedKeysArr, out uint mergedMouseMask);
        Span<byte> mergedKeys = mergedKeysArr;
        var st = new HostInputState
        {
            MouseDeltaX = dx, MouseDeltaY = dy, WheelUp = wheelUp, WheelDown = wheelDown,
            ControllerConnected = port0.IsConnected,
            RawLeftStickX = port0.LeftX, RawLeftStickY = port0.LeftY,
            LeftStickX = port0.LeftX, LeftStickY = port0.LeftY,
            RightStickX = port0.RightX, RightStickY = port0.RightY,
            GamepadButtonsMask = port0.RawButtonsMask
        };
#if DEBUG || RESTATION_TEST_AUTOMATION
        diagnostics?.ApplyVirtualOverrides(mergedKeys, ref st);
#endif
        FinalizeInput(
            cpu, settings, globalBindings, profileProvider, mergedKeys, mergedMouseMask,
            nativeHook, prevNativeActions, activeNativeBuffer, pressedNativeBuffer,
            gamepadHandle: IntPtr.Zero, port0, ports.Count > 1 ? ports[1] : default, hasProviderPorts: true,
            ref st, ref dx, ref dy, out releaseMouseCapture);
        return st;
    }

    public static HostInputState BuildLiveInput(
        IReStationCpuEx cpu, bool drawerOpen, bool sdlAvailable, RecompSettings settings,
        KeyBindingsConfig? globalBindings, IModuleInputProfileProvider? profileProvider, IntPtr gamepad,
        ref float dx, ref float dy, bool wheelUp, bool wheelDown,
        INativeGameActionHook? nativeHook, ISet<string> prevNativeActions,
        List<string> activeNativeBuffer, List<string> pressedNativeBuffer, out bool releaseMouseCapture) =>
        BuildLiveInput(
            cpu, drawerOpen, sdlAvailable, settings, globalBindings, profileProvider, gamepad,
            ref dx, ref dy, wheelUp, wheelDown, ReadOnlySpan<byte>.Empty, 0u,
            nativeHook, prevNativeActions, activeNativeBuffer, pressedNativeBuffer, out releaseMouseCapture);

    public static HostInputState BuildLiveInput(
        IReStationCpuEx cpu, bool drawerOpen, bool sdlAvailable, RecompSettings settings,
        KeyBindingsConfig? globalBindings, IModuleInputProfileProvider? profileProvider, IntPtr gamepad,
        ref float dx, ref float dy, bool wheelUp, bool wheelDown,
        ReadOnlySpan<byte> latchedKeys, uint latchedMouseMask, INativeGameActionHook? nativeHook,
        ISet<string> prevNativeActions, List<string> activeNativeBuffer, List<string> pressedNativeBuffer,
        out bool releaseMouseCapture
#if DEBUG || RESTATION_TEST_AUTOMATION
        , DebugAutomationDiagnostics? diagnostics = null
#endif
        )
    {
        if (drawerOpen)
        {
            dx = 0f; dy = 0f; releaseMouseCapture = false; prevNativeActions.Clear();
            if (cpu is PsxCpu drawerCpu) ModernInputController.ApplyToCpu(drawerCpu, default, settings);
            return default;
        }

        ReadSnapshotKeyboardAndMouse(sdlAvailable, latchedKeys, latchedMouseMask, out byte[] mergedKeysArr, out uint mergedMouseMask);
        Span<byte> mergedKeys = mergedKeysArr;
        bool controllerConnected = sdlAvailable && gamepad != IntPtr.Zero;
        float rawLx = controllerConnected ? ReadRawAxis(gamepad, 0) : 0f;
        float rawLy = controllerConnected ? ReadRawAxis(gamepad, 1) : 0f;
        var st = new HostInputState
        {
            MouseDeltaX = dx, MouseDeltaY = dy, WheelUp = wheelUp, WheelDown = wheelDown,
            ControllerConnected = controllerConnected,
            RawLeftStickX = rawLx, RawLeftStickY = rawLy,
            LeftStickX = ApplyDeadzone(rawLx), LeftStickY = ApplyDeadzone(rawLy),
            RightStickX = controllerConnected ? ReadAxis(gamepad, 2) : 0f,
            RightStickY = controllerConnected ? ReadAxis(gamepad, 3) : 0f,
            GamepadButtonsMask = controllerConnected ? ReadGamepadButtonsMask(gamepad) : 0u
        };
#if DEBUG || RESTATION_TEST_AUTOMATION
        diagnostics?.ApplyVirtualOverrides(mergedKeys, ref st);
#endif
        FinalizeInput(
            cpu, settings, globalBindings, profileProvider, mergedKeys, mergedMouseMask,
            nativeHook, prevNativeActions, activeNativeBuffer, pressedNativeBuffer,
            gamepad, port0: default, port1: default, hasProviderPorts: false,
            ref st, ref dx, ref dy, out releaseMouseCapture);
        return st;
    }

    private static void FinalizeInput(
        IReStationCpuEx cpu, RecompSettings settings, KeyBindingsConfig? globalBindings,
        IModuleInputProfileProvider? profileProvider, Span<byte> mergedKeys, uint mergedMouseMask,
        INativeGameActionHook? nativeHook, ISet<string> prevNativeActions,
        List<string> activeNativeBuffer, List<string> pressedNativeBuffer,
        IntPtr gamepadHandle, HostGamepadPortSnapshot port0, HostGamepadPortSnapshot port1,
        bool hasProviderPorts, ref HostInputState st, ref float dx, ref float dy, out bool releaseMouseCapture)
    {
        ModernInputController.ApplyProfileBindings(mergedKeys, mergedMouseMask, cpu, settings, globalBindings, profileProvider, ref st);

        if (st.ControllerConnected && !(settings.InputProfileMode == InputProfileMode.PerGameModern && profileProvider is not null))
        {
            KeyBindingsConfig? activeKb = settings.InputProfileMode == InputProfileMode.GlobalController
                ? (globalBindings ?? settings.KeyBindings) : settings.KeyBindings;
            if (hasProviderPorts)
            {
                if (!IsControllerCodeBound(activeKb, GamepadBindingCode.L3) && (port0.Buttons & HostGamepadButtons.LeftStickClick) != 0)
                    st.Buttons |= PsxPadButton.L3;
                if (!IsControllerCodeBound(activeKb, GamepadBindingCode.R3) && (port0.Buttons & HostGamepadButtons.RightStickClick) != 0)
                    st.Buttons |= PsxPadButton.R3;
            }
            else if (gamepadHandle != IntPtr.Zero)
            {
                ApplyStickClickPassthrough(gamepadHandle, activeKb, ref st);
            }
        }

        if (cpu is PsxCpu livePsxCpu)
        {
            ModernInputController.ApplyToCpu(livePsxCpu, in st, settings);
            if (hasProviderPorts) ApplyPort2FromSnapshot(livePsxCpu, port1, settings, globalBindings);
        }

        ModernInputController.ApplyNativeGameActions(
            mergedKeys, mergedMouseMask, in st, cpu, settings, profileProvider,
            nativeHook, prevNativeActions, activeNativeBuffer, pressedNativeBuffer, out releaseMouseCapture);

        dx = 0f;
        dy = 0f;
    }

    private static void ReadSnapshotKeyboardAndMouse(bool sdlAvailable, ReadOnlySpan<byte> latchedKeys, uint latchedMouseMask, out byte[] mergedKeysArr, out uint mergedMouseMask)
    {
        mergedKeysArr = new byte[KeyBindingsConfig.MaxScancode + 1];
        ReadOnlySpan<byte> liveKeys = ReadOnlySpan<byte>.Empty;
        uint liveMouseMask = 0u;
        if (sdlAvailable)
        {
            byte* ks = Sdl3Native.SDL_GetKeyboardState(out int n);
            if (ks != null && n > 0) liveKeys = new ReadOnlySpan<byte>(ks, n);
            liveMouseMask = Sdl3Native.GetMouseButtonsMask();
        }
        int liveCopy = Math.Min(liveKeys.Length, mergedKeysArr.Length);
        liveKeys[..liveCopy].CopyTo(mergedKeysArr);
        int latchedCopy = Math.Min(latchedKeys.Length, mergedKeysArr.Length);
        for (int i = 0; i < latchedCopy; i++)
            mergedKeysArr[i] |= latchedKeys[i];
        mergedMouseMask = liveMouseMask | latchedMouseMask;
    }

    private static void ApplyPort2FromSnapshot(PsxCpu cpu, HostGamepadPortSnapshot snap, RecompSettings settings, KeyBindingsConfig? globalBindings)
    {
        if (string.Equals(settings.PadPort2Type, PsxPadTypes.None, StringComparison.OrdinalIgnoreCase) || !snap.IsConnected)
        {
            cpu.SetControllerState(1, 0, 0x80, 0x80, 0x80, 0x80);
            return;
        }
        var p2State = new HostInputState
        {
            ControllerConnected = true,
            LeftStickX = snap.LeftX, LeftStickY = snap.LeftY,
            RightStickX = snap.RightX, RightStickY = snap.RightY,
            GamepadButtonsMask = snap.RawButtonsMask
        };
        KeyBindingsConfig kb = settings.InputProfileMode == InputProfileMode.GlobalController
            ? (globalBindings ?? settings.KeyBindings) : settings.KeyBindings;
        var p2Settings = new RecompSettings { InputProfileMode = InputProfileMode.GlobalController, KeyBindings = kb };
        ModernInputController.ApplyProfileBindings(ReadOnlySpan<byte>.Empty, 0u, null, p2Settings, kb, null, ref p2State);
        if ((snap.Buttons & HostGamepadButtons.LeftStickClick) != 0) p2State.Buttons |= PsxPadButton.L3;
        if ((snap.Buttons & HostGamepadButtons.RightStickClick) != 0) p2State.Buttons |= PsxPadButton.R3;
        cpu.SetControllerState(1, (ushort)p2State.Buttons,
            ToAnalogByte(p2State.LeftStickX), ToAnalogByte(p2State.LeftStickY),
            ToAnalogByte(p2State.RightStickX), ToAnalogByte(p2State.RightStickY));
    }

    private static byte ToAnalogByte(float v) => (byte)Math.Clamp((int)Math.Round((Math.Clamp(v, -1f, 1f) + 1f) * 127.5f), 0, 255);

    public static (float StickX, float StickY) ReadRightStick(IntPtr gamepad) => (ReadAxis(gamepad, 2), ReadAxis(gamepad, 3));

    public static IntPtr OpenFirstGamepad()
    {
        uint* ids = Sdl3Native.SDL_GetGamepads(out int count);
        IntPtr gp = count > 0 && ids != null ? Sdl3Native.SDL_OpenGamepad(ids[0]) : IntPtr.Zero;
        if (ids != null) Sdl3Native.SDL_free(ids);
        return gp;
    }

    private static uint ReadGamepadButtonsMask(IntPtr gamepad)
    {
        uint mask = 0u;
        IReadOnlyList<int> codes = GamepadBindingCode.StandardCodes;
        for (int i = 0; i < codes.Count; i++)
        {
            int code = codes[i];
            bool down = code == GamepadBindingCode.LT ? ReadRawAxis(gamepad, 4) >= 0.4f
                : code == GamepadBindingCode.RT ? ReadRawAxis(gamepad, 5) >= 0.4f
                : GamepadBindingCode.TryToSdlButtonIndex(code, out int btnIdx) && Sdl3Native.SDL_GetGamepadButton(gamepad, btnIdx) != 0;
            if (down) mask |= 1u << (code - GamepadBindingCode.MinCode);
        }
        return mask;
    }

    internal static void ApplyStickClickPassthrough(IntPtr gamepad, KeyBindingsConfig? activeKb, ref HostInputState st)
    {
        if (!IsControllerCodeBound(activeKb, GamepadBindingCode.L3) && Sdl3Native.SDL_GetGamepadButton(gamepad, 7) != 0) st.Buttons |= PsxPadButton.L3;
        if (!IsControllerCodeBound(activeKb, GamepadBindingCode.R3) && Sdl3Native.SDL_GetGamepadButton(gamepad, 8) != 0) st.Buttons |= PsxPadButton.R3;
    }

    internal static bool IsControllerCodeBound(KeyBindingsConfig? kb, int code)
    {
        if (kb?.ControllerBindings is null) return false;
        foreach (int bound in kb.ControllerBindings.Values)
            if (bound == code) return true;
        return false;
    }

    private static float ReadRawAxis(IntPtr gamepad, int axis) =>
        gamepad == IntPtr.Zero ? 0f : Math.Clamp(Sdl3Native.SDL_GetGamepadAxis(gamepad, axis) / 32768f, -1f, 1f);

    private static float ApplyDeadzone(float raw) => MathF.Abs(raw) < StickDeadzone ? 0f : raw;
    private static float ReadAxis(IntPtr gamepad, int axis) => ApplyDeadzone(ReadRawAxis(gamepad, axis));
}
