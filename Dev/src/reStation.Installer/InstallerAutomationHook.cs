// @module: reStation.Installer.InstallerAutomationHook
// @purpose: Debug/RESTATION_TEST_AUTOMATION-only Win32 WizardControl naming + AutomationLoopbackServer hook for live visible Setup Wizard testing.
// @depends-on: System, System.Security.Cryptography, Foundation.Automation, Foundation.Core, Foundation.Installer
// @exports: InstallerAutomationHook

#if DEBUG || RESTATION_TEST_AUTOMATION
using System.Security.Cryptography;
using Foundation.Automation;
using Foundation.Core;
using Foundation.Installer;

namespace reStation.Installer;

/// <summary>Attaches deterministic control IDs and a loopback automation server to <see cref="InstallerWizardForm"/> in Debug/Test builds only.</summary>
internal sealed class InstallerAutomationHook : IDisposable
{
    private readonly AutomationLoopbackServer _server;
    private readonly ManualResetEventSlim _started = new(false);
    private bool _disposed;

    private InstallerAutomationHook(AutomationLoopbackServer server) => _server = server;

    public int ListeningPort => _server.AutomationPort;
    public string BearerToken => _server.BearerToken;

    /// <summary>Assigns stable automation control identifiers to interactive <see cref="InstallerWizardForm"/> controls.</summary>
    public static void ApplyControlNames(InstallerWizardForm wizard) =>
        WizardAutomationSurfaceTarget.ApplyControlNames(wizard);

    /// <summary>Starts loopback HTTP automation backed by <see cref="WizardAutomationSurfaceTarget"/>.</summary>
    public static InstallerAutomationHook Attach(
        InstallerWizardForm wizard,
        int port,
        string? token,
        InstallerRuntimeContext ctx)
    {
        ArgumentNullException.ThrowIfNull(wizard);
        ArgumentNullException.ThrowIfNull(ctx);

        ApplyControlNames(wizard);
        string effectiveToken = !string.IsNullOrWhiteSpace(token)
            ? token.Trim()
            : (Environment.GetEnvironmentVariable("FOUNDATION_AUTOMATION_TOKEN")?.Trim()
               ?? Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant());

        var opts = new AutomationServerOptions(port, effectiveToken, ReStationInstallerTheme.AppId, AllowedSnapshotRoot: null);
        SandboxResolution effectiveSandbox = ctx.IsSandboxActive ? ctx.Sandbox : SandboxResolution.Inactive;
        var surfaceTarget = new WizardAutomationSurfaceTarget(wizard);
        var server = new AutomationLoopbackServer(opts, surfaceTarget, renderProvider: null, sandbox: effectiveSandbox);
        var hook = new InstallerAutomationHook(server);
        server.Start();
        hook._started.Set();
        ctx.WriteLog("AUTOMATION", $"Wizard loopback listening on 127.0.0.1:{server.AutomationPort}");
        Console.WriteLine($"AUTOMATION: Wizard loopback listening on 127.0.0.1:{server.AutomationPort}");
        return hook;
    }

    public bool WaitUntilListening(TimeSpan timeout) => _started.Wait(timeout);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Thread.Sleep(75);
        _server.Dispose();
        _started.Dispose();
    }
}
#endif
