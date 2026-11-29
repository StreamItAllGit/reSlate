// @module: reStation.Core.Cpu.PsxCpu.Readiness
// @purpose: Pure-static AOT readiness report and runtime gate evaluation on PsxCpu (T1).
// @depends-on: reStation.Contracts, reStation.Core.Cpu.PsxCpu
// @exports: PureStaticReadinessReport, PsxCpu.EvaluatePureStaticReadiness

using reStation.Contracts;

namespace reStation.Core.Cpu;

/// <summary>Snapshot of pure-static AOT readiness metrics for runtime verification.</summary>
public sealed record PureStaticReadinessReport(
    bool IsPureStaticReady,
    string ExecutionTierMode,
    long CompiledDispatchCount,
    long JitDispatchCount,
    long ThreadedIrDispatchCount,
    long InterpreterFallbackCount,
    bool IsSpinWatchdogTripped,
    string Summary);

public sealed partial class PsxCpu
{
    /// <summary>Evaluates whether execution ran strictly in <c>staticAotOnly</c> with zero dynamic/fallback dispatches.</summary>
    public PureStaticReadinessReport EvaluatePureStaticReadiness()
    {
        string tier = Tier3Coordinator.ExecutionTierMode;
        long compiled = Math.Max(CompiledDispatchCount, Tier3Coordinator.CompiledDispatchCount);
        long jit = Tier3Coordinator.JitDispatchCount;
        long threadedIr = Tier3Coordinator.ThreadedIrDispatchCount;
        long interp = Math.Max(InterpreterFallbackCount, Tier3Coordinator.InterpreterFallbackCount);
        bool spinTripped = BringupRecorder?.IsSpinWatchdogTripped ?? false;

        bool isStaticOnlyTier = string.Equals(tier, ReStationExecutionTierModes.StaticAotOnly, StringComparison.Ordinal);
        bool isReady = isStaticOnlyTier
            && jit == 0L
            && threadedIr == 0L
            && interp == 0L
            && !spinTripped;

        string summary = isReady
            ? $"pureStaticReady (tier={tier}, compiled={compiled}, jit=0, ir=0, interp=0)"
            : $"notPureStatic (tier={tier}, compiled={compiled}, jit={jit}, ir={threadedIr}, interp={interp}, spin={spinTripped})";

        return new PureStaticReadinessReport(
            IsPureStaticReady: isReady,
            ExecutionTierMode: tier,
            CompiledDispatchCount: compiled,
            JitDispatchCount: jit,
            ThreadedIrDispatchCount: threadedIr,
            InterpreterFallbackCount: interp,
            IsSpinWatchdogTripped: spinTripped,
            Summary: summary);
    }
}
