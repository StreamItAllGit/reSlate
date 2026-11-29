// @module: reStation.Installer.WizardAutomationSurfaceTarget
// @purpose: Debug/RESTATION_TEST_AUTOMATION-only IAutomationSurfaceTarget driving and screenshotting pure Win32 InstallerWizardForm HWNDs without WinForms.
// @depends-on: System, System.Collections.Generic, System.Runtime.InteropServices, Foundation.Automation, Foundation.Core, Foundation.Installer
// @exports: WizardAutomationSurfaceTarget

#if DEBUG || RESTATION_TEST_AUTOMATION
using System.Runtime.InteropServices;
using Foundation.Automation;
using Foundation.Core;
using Foundation.Installer;

namespace reStation.Installer;

internal sealed class WizardAutomationSurfaceTarget : IAutomationSurfaceTarget
{
    private const uint BmClick = 0x00F5;
    private const uint WmClose = 0x0010;
    private const uint WmSetText = 0x000C;
    private const uint GaRoot = 2;
    private const uint PwRenderFullContent = 0x00000002;

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public uint biSize;
        public int biWidth;
        public int biHeight;
        public ushort biPlanes;
        public ushort biBitCount;
        public uint biCompression;
        public uint biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public uint biClrUsed;
        public uint biClrImportant;
    }

    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hwnd, uint gaFlags);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hwnd, out Rect rect);
    [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);
    [DllImport("user32.dll")] private static extern IntPtr SendMessageW(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool PostMessageW(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BitmapInfoHeader pbmi, uint usage, out IntPtr ppvBits, IntPtr hSection, uint offset);

    private readonly InstallerWizardForm _wizard;

    public WizardAutomationSurfaceTarget(InstallerWizardForm wizard) =>
        _wizard = wizard ?? throw new ArgumentNullException(nameof(wizard));

    public static void ApplyControlNames(InstallerWizardForm wizard)
    {
        ArgumentNullException.ThrowIfNull(wizard);
        wizard.PrimaryButton.Name = "Wizard_PrimaryButton";
        wizard.CancelButton.Name = "Wizard_CancelButton";
        wizard.BrowseButton.Name = "Wizard_BrowseButton";
        wizard.DetailsToggleButton.Name = "Wizard_DetailsToggle";
        wizard.InstallDirTextBox.Name = "Wizard_InstallDir";
        wizard.SecondaryDirTextBox.Name = "Wizard_SecondaryDir";
        wizard.LightweightProfileRadioButton.Name = "Wizard_ProfileLightweight";
        wizard.FullProfileRadioButton.Name = "Wizard_ProfileFull";
        wizard.ShortcutsCheckBox.Name = "Wizard_Shortcuts";
        wizard.LaunchAfterCheckBox.Name = "Wizard_LaunchAfter";
        wizard.MigrateLegacyCheckBox.Name = "Wizard_MigrateLegacy";
        wizard.StatusLabel.Name = "Wizard_StatusLabel";
        wizard.LogTextBox.Name = "Wizard_LogTextBox";
    }

    public AutomationControlNode? InspectTree()
    {
        var children = new List<AutomationControlNode>(_wizard.Controls.Count);
        foreach (WizardControl ctrl in _wizard.Controls)
        {
            if (ctrl is WizardPanel panel)
            {
                var panelChildren = new List<AutomationControlNode>(panel.Controls.Count);
                foreach (WizardControl nested in panel.Controls) panelChildren.Add(ToNode(nested, []));
                children.Add(ToNode(panel, panelChildren));
            }
            else
            {
                children.Add(ToNode(ctrl, []));
            }
        }
        return new AutomationControlNode("InstallerWizardRoot", "Window", "InstallerWizardRoot", _wizard.Text, 0, 0, _wizard.ClientSize.Width, _wizard.ClientSize.Height, true, true, children);
    }

    public bool ExecutePointer(AutomationPointerRequest request)
    {
        WizardControl? target = FindTarget(request.TargetId, request.X, request.Y);
        if (target is null) return false;
        if (target.NativeHwnd != IntPtr.Zero)
        {
            _ = SendMessageW(target.NativeHwnd, BmClick, IntPtr.Zero, IntPtr.Zero);
            return true;
        }
        return false;
    }

    public bool ExecuteKeyboard(AutomationKeyboardRequest request)
    {
        IntPtr rootHwnd = ResolveRootHwnd();
        if (rootHwnd == IntPtr.Zero) return false;
        if (!string.IsNullOrWhiteSpace(request.TargetId) && !string.IsNullOrEmpty(request.Text))
        {
            WizardControl? target = FindTarget(request.TargetId, 0, 0);
            if (target is WizardTextBox tb && tb.NativeHwnd != IntPtr.Zero)
            {
                IntPtr pText = Marshal.StringToHGlobalUni(request.Text);
                try { _ = SendMessageW(tb.NativeHwnd, WmSetText, IntPtr.Zero, pText); }
                finally { Marshal.FreeHGlobal(pText); }
                tb.Text = request.Text;
                return true;
            }
        }
        string key = (request.Key ?? string.Empty).Trim().ToUpperInvariant();
        if (key is "ESC" or "ESCAPE") return PostMessageW(rootHwnd, WmClose, IntPtr.Zero, IntPtr.Zero);
        if (key is "SPACE" or " ")
        {
            WizardControl? target = !string.IsNullOrWhiteSpace(request.TargetId) ? FindTarget(request.TargetId, 0, 0) : _wizard.PrimaryButton;
            if (target is not null && target.NativeHwnd != IntPtr.Zero)
            {
                _ = SendMessageW(target.NativeHwnd, BmClick, IntPtr.Zero, IntPtr.Zero);
                return true;
            }
            return false;
        }
        if (key is "ENTER" or "RETURN")
        {
            WizardControl? target = !string.IsNullOrWhiteSpace(request.TargetId) ? FindTarget(request.TargetId, 0, 0) : _wizard.PrimaryButton;
            if (target is not null && target.NativeHwnd != IntPtr.Zero)
                return PostMessageW(target.NativeHwnd, BmClick, IntPtr.Zero, IntPtr.Zero);
        }
        return false;
    }

    public bool TryCapturePng(string? targetId, out byte[] pngBytes, out int width, out int height)
    {
        IntPtr hwnd = !string.IsNullOrWhiteSpace(targetId) ? (FindTarget(targetId, 0, 0)?.NativeHwnd ?? IntPtr.Zero) : ResolveRootHwnd();
        if (hwnd == IntPtr.Zero || (!GetWindowRect(hwnd, out Rect r) && !GetClientRect(hwnd, out r)))
        {
            pngBytes = Array.Empty<byte>(); width = height = 0; return false;
        }
        width = Math.Max(1, r.Right - r.Left);
        height = Math.Max(1, r.Bottom - r.Top);
        IntPtr screenDc = GetDC(IntPtr.Zero);
        IntPtr memDc = CreateCompatibleDC(screenDc);
        var bmi = new BitmapInfoHeader { biSize = (uint)Marshal.SizeOf<BitmapInfoHeader>(), biWidth = width, biHeight = -height, biPlanes = 1, biBitCount = 32 };
        IntPtr hBmp = CreateDIBSection(memDc, ref bmi, 0, out IntPtr bits, IntPtr.Zero, 0);
        if (hBmp == IntPtr.Zero || bits == IntPtr.Zero)
        {
            if (memDc != IntPtr.Zero) DeleteDC(memDc);
            if (screenDc != IntPtr.Zero) ReleaseDC(IntPtr.Zero, screenDc);
            pngBytes = Array.Empty<byte>(); width = height = 0; return false;
        }
        IntPtr old = SelectObject(memDc, hBmp);
        try
        {
            _ = PrintWindow(hwnd, memDc, PwRenderFullContent);
            byte[] rgba = new byte[checked(width * height * 4)];
            Marshal.Copy(bits, rgba, 0, rgba.Length);
            for (int i = 0; i < rgba.Length; i += 4)
            {
                (rgba[i], rgba[i + 2]) = (rgba[i + 2], rgba[i]);
                rgba[i + 3] = 255;
            }
            pngBytes = RgbaPngWriter.Encode(width, height, rgba);
            return pngBytes.Length > 0;
        }
        finally
        {
            _ = SelectObject(memDc, old);
            _ = DeleteObject(hBmp);
            _ = DeleteDC(memDc);
            _ = ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    private IntPtr ResolveRootHwnd()
    {
        IntPtr child = _wizard.PrimaryButton.NativeHwnd != IntPtr.Zero ? _wizard.PrimaryButton.NativeHwnd : _wizard.CancelButton.NativeHwnd;
        return child == IntPtr.Zero ? IntPtr.Zero : GetAncestor(child, GaRoot);
    }

    private WizardControl? FindTarget(string? targetId, int x, int y)
    {
        foreach (WizardControl ctrl in EnumerateAll())
        {
            if (!string.IsNullOrWhiteSpace(targetId))
            {
                if (string.Equals(ctrl.Name, targetId, StringComparison.OrdinalIgnoreCase)) return ctrl;
            }
            else if (ctrl is not WizardPanel && ctrl.Visible && ContainsPoint(ctrl, x, y))
            {
                return ctrl;
            }
        }
        return null;
    }

    private IEnumerable<WizardControl> EnumerateAll()
    {
        foreach (WizardControl ctrl in _wizard.Controls)
        {
            yield return ctrl;
            if (ctrl is WizardPanel panel) foreach (WizardControl nested in panel.Controls) yield return nested;
        }
    }

    private static bool ContainsPoint(WizardControl ctrl, int x, int y)
    {
        int ax = ctrl.Left + (ctrl.Parent?.Left ?? 0);
        int ay = ctrl.Top + (ctrl.Parent?.Top ?? 0);
        return x >= ax && x < ax + ctrl.Width && y >= ay && y < ay + ctrl.Height;
    }

    private static AutomationControlNode ToNode(WizardControl ctrl, IReadOnlyList<AutomationControlNode> children)
    {
        string type = ctrl switch { WizardButton => "Button", WizardCheckBox => "CheckBox", WizardRadioButton => "RadioButton", WizardTextBox => "TextBox", WizardPanel => "Panel", WizardProgressBar => "ProgressBar", _ => "Label" };
        string id = string.IsNullOrWhiteSpace(ctrl.Name) ? ctrl.Text : ctrl.Name;
        int ax = ctrl.Left + (ctrl.Parent?.Left ?? 0);
        int ay = ctrl.Top + (ctrl.Parent?.Top ?? 0);
        return new AutomationControlNode(id, type, id, ctrl.Text, ax, ay, ctrl.Width, ctrl.Height, ctrl.Visible, ctrl.Enabled, children);
    }
}
#endif
