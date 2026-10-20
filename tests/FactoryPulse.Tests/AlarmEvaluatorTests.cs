using FactoryPulse.Core.Models;
using FactoryPulse.Core.Services;

namespace FactoryPulse.Tests;

public class AlarmEvaluatorTests
{
    private readonly AlarmEvaluator _evaluator = new();

    private static readonly TagDefinition Temperature =
        new("LINE01.Temperature", "Tank Sıcaklığı", "°C", WarningHigh: 80, CriticalHigh: 90);

    private static readonly TagDefinition Pressure =
        new("LINE01.Pressure", "Hat Basıncı", "bar", WarningLow: 2.5, CriticalLow: 2.0, WarningHigh: 7.5, CriticalHigh: 8.0);

    private static TagReading Reading(TagDefinition tag, double value) =>
        new(tag.Name, value, DateTimeOffset.Now);

    [Fact]
    public void NormalValue_NoAlarm()
    {
        Assert.Null(_evaluator.Evaluate(Reading(Temperature, 68), Temperature));
    }

    [Fact]
    public void ExactlyAtWarningLimit_NoAlarm()
    {
        // Limits are strict (">"), a value exactly on the limit is not an alarm.
        Assert.Null(_evaluator.Evaluate(Reading(Temperature, 80), Temperature));
    }

    [Fact]
    public void AboveWarning_GivesWarning()
    {
        var alarm = _evaluator.Evaluate(Reading(Temperature, 85), Temperature);

        Assert.NotNull(alarm);
        Assert.Equal(AlarmSeverity.Warning, alarm!.Severity);
        Assert.Equal("LINE01.Temperature", alarm.TagName);
    }

    [Fact]
    public void AboveCritical_CriticalWinsOverWarning()
    {
        var alarm = _evaluator.Evaluate(Reading(Temperature, 95), Temperature);

        Assert.NotNull(alarm);
        Assert.Equal(AlarmSeverity.Critical, alarm!.Severity);
    }

    [Fact]
    public void BelowCriticalLow_GivesCritical()
    {
        var alarm = _evaluator.Evaluate(Reading(Pressure, 1.5), Pressure);

        Assert.NotNull(alarm);
        Assert.Equal(AlarmSeverity.Critical, alarm!.Severity);
    }

    [Fact]
    public void BelowWarningLow_GivesWarning()
    {
        var alarm = _evaluator.Evaluate(Reading(Pressure, 2.2), Pressure);

        Assert.NotNull(alarm);
        Assert.Equal(AlarmSeverity.Warning, alarm!.Severity);
    }
}
