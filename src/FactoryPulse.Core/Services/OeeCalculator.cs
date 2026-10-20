namespace FactoryPulse.Core.Services;

/// <summary>Inputs for an OEE calculation over a time window (typically one shift).</summary>
public sealed record OeeInput(
    double PlannedSeconds,
    double RunSeconds,
    double IdealCycleTimeSeconds,
    int TotalCount,
    int RejectCount);

/// <summary>
/// OEE = Availability x Performance x Quality. All components are 0..1.
/// This is the standard every MES (incl. Siemens Opcenter) reports.
/// </summary>
public sealed record OeeResult(
    double Availability,
    double Performance,
    double Quality,
    double Oee,
    int GoodCount);

public static class OeeCalculator
{
    public static OeeResult Calculate(OeeInput input)
    {
        // Availability: share of planned time the line actually ran.
        var availability = input.PlannedSeconds <= 0
            ? 0
            : Clamp01(input.RunSeconds / input.PlannedSeconds);

        // Performance: actual output vs. what the running time could have produced
        // at the ideal cycle time. Capped at 1 (producing "faster than ideal"
        // means the ideal cycle time is wrong, not >100% performance).
        var theoreticalMax = input.IdealCycleTimeSeconds <= 0
            ? 0
            : input.RunSeconds / input.IdealCycleTimeSeconds;
        var performance = theoreticalMax <= 0
            ? 0
            : Clamp01(input.TotalCount / theoreticalMax);

        var goodCount = Math.Max(0, input.TotalCount - input.RejectCount);

        // Quality: good units out of all units produced.
        var quality = input.TotalCount <= 0 ? 1 : Clamp01((double)goodCount / input.TotalCount);

        return new OeeResult(
            availability,
            performance,
            quality,
            availability * performance * quality,
            goodCount);
    }

    private static double Clamp01(double value) => Math.Clamp(value, 0, 1);
}
