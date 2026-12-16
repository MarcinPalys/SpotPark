using SpotPark.Domain.Services;
using static SpotPark.UnitTests.TestTime;

namespace SpotPark.UnitTests.Domain;

public class TimeRangeCalculatorTests
{
    private static readonly (DateTime, DateTime)[] AdjacentWindows = [(T(1, 8), T(1, 12)), (T(1, 12), T(1, 16))];

    [Theory]
    [InlineData(8, 12, 12, 14, false)]  // touching end-to-start does not overlap
    [InlineData(8, 12, 11, 14, true)]
    [InlineData(8, 12, 9, 10, true)]    // contained
    [InlineData(8, 12, 6, 8, false)]
    public void Overlaps_UsesHalfOpenIntervals(int aStart, int aEnd, int bStart, int bEnd, bool expected)
    {
        Assert.Equal(expected, TimeRangeCalculator.Overlaps(T(1, aStart), T(1, aEnd), T(1, bStart), T(1, bEnd)));
    }

    [Fact]
    public void Merge_JoinsOverlappingAndAdjacent_AndSorts()
    {
        var merged = TimeRangeCalculator.Merge([(T(1, 14), T(1, 16)), (T(1, 8), T(1, 10)), (T(1, 10), T(1, 12)), (T(1, 11), T(1, 13))]);

        Assert.Equal([(T(1, 8), T(1, 13)), (T(1, 14), T(1, 16))], merged);
    }

    [Fact]
    public void Merge_IgnoresEmptyOrInvertedRanges()
    {
        Assert.Empty(TimeRangeCalculator.Merge([(T(1, 10), T(1, 10)), (T(1, 12), T(1, 11))]));
    }

    [Theory]
    [InlineData(10, 14, true)]   // spans two back-to-back windows
    [InlineData(8, 16, true)]    // exact bounds
    [InlineData(7, 9, false)]    // starts before the first window
    [InlineData(15, 17, false)]  // ends after the last window
    [InlineData(10, 10, false)]  // empty range
    public void Covers_TreatsBackToBackWindowsAsContinuous(int start, int end, bool expected)
    {
        Assert.Equal(expected, TimeRangeCalculator.Covers(AdjacentWindows, T(1, start), T(1, end)));
    }

    [Fact]
    public void Covers_IsFalseWhenThereIsAGap()
    {
        Assert.False(TimeRangeCalculator.Covers([(T(1, 8), T(1, 10)), (T(1, 11), T(1, 14))], T(1, 9), T(1, 12)));
    }

    [Fact]
    public void Subtract_RemovesBusyIntervalsFromWindows()
    {
        var free = TimeRangeCalculator.Subtract(AdjacentWindows, [(T(1, 9), T(1, 10)), (T(1, 13), T(1, 17))], T(1, 0), T(2, 0));

        Assert.Equal([(T(1, 8), T(1, 9)), (T(1, 10), T(1, 13))], free);
    }

    [Fact]
    public void Subtract_ClipsToRequestedRange()
    {
        var free = TimeRangeCalculator.Subtract(AdjacentWindows, [], T(1, 10), T(1, 11));

        Assert.Equal([(T(1, 10), T(1, 11))], free);
    }

    [Fact]
    public void Subtract_ReturnsNothingWhenFullyBooked()
    {
        Assert.Empty(TimeRangeCalculator.Subtract(AdjacentWindows, [(T(1, 7), T(1, 17))], T(1, 0), T(2, 0)));
    }
}
