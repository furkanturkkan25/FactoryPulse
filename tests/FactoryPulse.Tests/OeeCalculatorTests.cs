using FactoryPulse.Core.Services;

namespace FactoryPulse.Tests;

public class OeeCalculatorTests
{
    [Fact]
    public void PerfectLine_Gives100Percent()
    {
        // 3600s planned & running, ideal 0.5s/unit -> 7200 units, no rejects.
        var result = OeeCalculator.Calculate(new OeeInput(3600, 3600, 0.5, 7200, 0));

        Assert.Equal(1, result.Availability);
        Assert.Equal(1, result.Performance);
        Assert.Equal(1, result.Quality);
        Assert.Equal(1, result.Oee);
        Assert.Equal(7200, result.GoodCount);
    }

    [Fact]
    public void TypicalLine_MultipliesComponents()
    {
        // A=0.8 (800/1000), P=0.9 (900 of 1000 theoretical), Q=0.95 (855/900)
        var result = OeeCalculator.Calculate(new OeeInput(
            PlannedSeconds: 1000, RunSeconds: 800, IdealCycleTimeSeconds: 0.8,
            TotalCount: 900, RejectCount: 45));

        Assert.Equal(0.8, result.Availability, precision: 3);
        Assert.Equal(0.9, result.Performance, precision: 3);
        Assert.Equal(0.95, result.Quality, precision: 3);
        Assert.Equal(0.8 * 0.9 * 0.95, result.Oee, precision: 3);
        Assert.Equal(855, result.GoodCount);
    }

    [Fact]
    public void ZeroPlannedTime_GivesZeroAvailabilityAndOee()
    {
        var result = OeeCalculator.Calculate(new OeeInput(0, 0, 0.5, 0, 0));

        Assert.Equal(0, result.Availability);
        Assert.Equal(0, result.Oee);
    }

    [Fact]
    public void NoProduction_QualityDefaultsToOne_ButOeeStaysZero()
    {
        var result = OeeCalculator.Calculate(new OeeInput(1000, 500, 0.5, 0, 0));

        Assert.Equal(1, result.Quality);
        Assert.Equal(0, result.Performance);
        Assert.Equal(0, result.Oee);
    }

    [Fact]
    public void FasterThanIdeal_PerformanceIsCappedAtOne()
    {
        // 2000 units in time that should yield 1000 -> ideal cycle time is wrong, cap at 100%.
        var result = OeeCalculator.Calculate(new OeeInput(1000, 1000, 1, 2000, 0));

        Assert.Equal(1, result.Performance);
    }

    [Fact]
    public void AllRejected_GivesZeroQuality()
    {
        var result = OeeCalculator.Calculate(new OeeInput(1000, 1000, 1, 100, 100));

        Assert.Equal(0, result.Quality);
        Assert.Equal(0, result.GoodCount);
        Assert.Equal(0, result.Oee);
    }
}
