using LadyBug.Tests.External;
using Xunit;

namespace LadyBug.Tests;

// These are tests of the comparison infrastructure, not gameplay references.
public sealed class ExternalPositionComparisonTests
{
    [Fact]
    public void PositionsOfInactiveSlotsAreIgnored()
    {
        var expected = Frames();
        var actual = Frames(inactiveX: 99);
        var result = PositionComparison.Compare(expected, actual);
        Assert.True(result.Matches);
        Assert.Equal(1, result.ComparedPositions); // One active slot after one update.
    }

    [Fact]
    public void FirstDivergenceAndItsSlotAreReported()
    {
        var result = PositionComparison.Compare(Frames(), Frames(activeX: 3));
        Assert.False(result.Matches);
        Assert.Equal(1, result.PositionDifferences);
        Assert.Contains("Sample 1, slot 0", result.FirstDifference!);
    }

    [Fact]
    public void IncompleteReferenceIsRejected()
    {
        Assert.Throws<InvalidDataException>(() =>
            PositionComparison.Compare(Frames()[..1], Frames()));
    }

    [Fact]
    public void ActivityMismatchIsReportedSeparately()
    {
        var result = PositionComparison.Compare(Frames(), Frames(secondActive: true));
        Assert.False(result.Matches);
        Assert.Equal(1, result.ActivityDifferences);
        Assert.Equal(0, result.PositionDifferences);
    }

    private static PositionFrame[] Frames(int activeX = 2, int inactiveX = 10, bool secondActive = false) =>
        new[]
        {
            Frame(0, 1, 10, false),
            Frame(1, activeX, inactiveX, secondActive)
        };

    private static PositionFrame Frame(int sample, int activeX, int inactiveX, bool secondActive) => new()
    {
        Sample = sample,
        Enemies = Enumerable.Range(0, 4).Select(slot => new PositionValue
        {
            Slot = slot,
            CollisionActive = slot == 0 || (slot == 1 && secondActive),
            X = slot == 0 ? activeX : inactiveX,
            Y = 5
        }).ToArray()
    };
}
