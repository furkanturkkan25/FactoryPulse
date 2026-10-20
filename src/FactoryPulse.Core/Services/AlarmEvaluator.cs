using FactoryPulse.Core.Models;

namespace FactoryPulse.Core.Services;

/// <summary>
/// Stateless limit checker: one reading in, at most one alarm out.
/// Critical limits win over warning limits; low limits are checked before high limits.
/// </summary>
public sealed class AlarmEvaluator
{
    public Alarm? Evaluate(TagReading reading, TagDefinition definition)
    {
        var now = reading.Timestamp;

        if (definition.CriticalLow is { } criticalLow && reading.Value < criticalLow)
        {
            return new Alarm(reading.TagName, AlarmSeverity.Critical,
                $"{definition.DisplayName} kritik düşük: {reading.Value:F1} {definition.Unit} (limit {criticalLow:F1})",
                reading.Value, now);
        }

        if (definition.CriticalHigh is { } criticalHigh && reading.Value > criticalHigh)
        {
            return new Alarm(reading.TagName, AlarmSeverity.Critical,
                $"{definition.DisplayName} kritik yüksek: {reading.Value:F1} {definition.Unit} (limit {criticalHigh:F1})",
                reading.Value, now);
        }

        if (definition.WarningLow is { } warningLow && reading.Value < warningLow)
        {
            return new Alarm(reading.TagName, AlarmSeverity.Warning,
                $"{definition.DisplayName} düşük: {reading.Value:F1} {definition.Unit} (limit {warningLow:F1})",
                reading.Value, now);
        }

        if (definition.WarningHigh is { } warningHigh && reading.Value > warningHigh)
        {
            return new Alarm(reading.TagName, AlarmSeverity.Warning,
                $"{definition.DisplayName} yüksek: {reading.Value:F1} {definition.Unit} (limit {warningHigh:F1})",
                reading.Value, now);
        }

        return null;
    }
}
