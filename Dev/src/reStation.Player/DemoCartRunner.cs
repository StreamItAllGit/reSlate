// @module: reStation.Player.DemoCartRunner
// @purpose: Clean-room built-in --demo-cart synthetic bringup cart (zero retail assets) rendering deterministic color bars via GP0 (T5).
// @depends-on: reStation.Contracts, reStation.Core.Cpu, reStation.Core.DiscIngestion
// @exports: DemoCartRunner

using Foundation.Retro;
using reStation.Contracts;
using reStation.Core.Cpu;
using reStation.Core.DiscIngestion;

namespace reStation.Player;

/// <summary>Creates a clean-room synthetic demo module & virtual disc manifest for <c>--demo-cart</c> launches.</summary>
internal static class DemoCartRunner
{
    public static (ReStationModuleManifest Manifest, DiscManifest Disc, IRecompGameModule Module) Create()
    {
        var manifest = new ReStationModuleManifest
        {
            SchemaVersion = 1,
            ModuleId = "demo-cart",
            Title = "reSlate Clean-Room Demo Cart",
            DisplayName = "reSlate Clean-Room Demo Cart",
            SerialNumber = "DEMO-0001",
            EngineId = ReStationEngineInfo.EngineId,
            EngineVersion = ReStationEngineInfo.Version,
            CompatibleEngineTrack = ReStationEngineInfo.CompatibleEngineTrack,
            EntryAssembly = string.Empty,
            DefaultBootExecutable = "DEMO.EXE",
            ModuleTypeName = typeof(SyntheticDemoModule).FullName ?? "SyntheticDemoModule",
            ExecutionTierMode = ReStationExecutionTierModes.StaticAotOnly
        };

        var disc = new DiscManifest
        {
            ModuleId = manifest.ModuleId,
            SerialNumber = manifest.SerialNumber,
            VolumeId = "RESLATE_DEMO_CART",
            DiscCount = 1,
            ActiveDiscIndex = 0
        };

        return (manifest, disc, new SyntheticDemoModule(manifest));
    }

    private sealed class SyntheticDemoModule(ReStationModuleManifest manifest) : IRecompGameModule
    {
        private IReStationHost? _host;
        private int _frame;

        public IRecompModuleManifest Manifest => manifest;

        public IReadOnlyList<RecompPatchDescriptor> TimingPatches => [];

        public Task InitializeAsync(IRecompHost host, CancellationToken cancellationToken)
        {
            _host = host as IReStationHost;
            return Task.CompletedTask;
        }

        public Task StepFrameAsync(CancellationToken cancellationToken)
        {
            if (_host is ReStationHost rsHost)
                RenderDemoFrame(rsHost.Machine, _frame++);
            return Task.CompletedTask;
        }

        public Task LoadSaveStateAsync(string saveStatePath, CancellationToken cancellationToken) => Task.CompletedTask;

        private static void RenderDemoFrame(PsxCpu cpu, int frame)
        {
            var gpu = cpu.Gpu;
            gpu.WriteGp1(0x03000000U); // display enable
            gpu.WriteGp1(0x05000000U); // display origin (0,0)
            gpu.WriteGp1(0x06C60260U); // horizontal display range
            gpu.WriteGp1(0x07042018U); // vertical display range (240 lines)

            uint[] palette = [0x0018120EU, 0x00F8BD38U, 0x00C8E022U, 0x0048C860U, 0x003890F8U, 0x00A858E0U, 0x00F0F0F0U, 0x00303848U];
            int barW = 320 / palette.Length;
            for (int i = 0; i < palette.Length; i++)
                FillRect(gpu, palette[i], i * barW, 0, barW, 240);

            int markerX = Math.Abs((frame * 4) % 520 - 260);
            FillRect(gpu, 0x00FFFFFFU, markerX, 108, 24, 24);
            FillRect(gpu, 0x0038BDF8U, markerX + 4, 112, 16, 16);
        }

        private static void FillRect(Core.Gpu.PsxGpu gpu, uint bbGgRr, int x, int y, int w, int h)
        {
            gpu.WriteGp0(0x02000000U | (bbGgRr & 0x00FFFFFFU));
            gpu.WriteGp0(((uint)(y & 0x1FF) << 16) | (uint)(x & 0x3FF));
            gpu.WriteGp0(((uint)(h & 0x1FF) << 16) | (uint)(w & 0x3FF));
        }
    }
}
