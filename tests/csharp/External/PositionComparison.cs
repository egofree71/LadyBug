namespace LadyBug.Tests.External;

internal sealed record PositionComparisonResult(
    int ComparedPositions, int MatchingPositions, int ActivityDifferences,
    int PositionDifferences, string? FirstDifference)
{
    public bool Matches => ComparedPositions > 0 && ActivityDifferences == 0 && PositionDifferences == 0;
}

// Pure comparison, independent of the movement code.
internal static class PositionComparison
{
    public static void Validate(PositionFrame[] frames, int expectedCount, string label)
    {
        if (frames.Length != expectedCount)
            throw new InvalidDataException($"{label}: expected {expectedCount} samples, got {frames.Length}.");
        for (int i = 0; i < frames.Length; i++)
        {
            var frame = frames[i];
            if (frame is null || frame.Sample != i || frame.Enemies is null || frame.Enemies.Length != 4 ||
                frame.Enemies.Any(e => e is null) ||
                !frame.Enemies.Select(e => e.Slot).OrderBy(s => s).SequenceEqual(new[] { 0, 1, 2, 3 }))
                throw new InvalidDataException($"{label}: sample {i} requires four distinct slots.");
        }
    }

    public static PositionComparisonResult Compare(PositionFrame[] expected, PositionFrame[] actual)
    {
        Validate(expected, actual.Length, "Reference");
        Validate(actual, actual.Length, "Actual");
        int compared = 0, matching = 0, activityDiffs = 0, positionDiffs = 0;
        string? first = null;
        for (int index = 0; index < actual.Length; index++)
        {
            var refs = expected[index].Enemies.OrderBy(e => e.Slot).ToArray();
            var values = actual[index].Enemies.OrderBy(e => e.Slot).ToArray();
            for (int slot = 0; slot < refs.Length; slot++)
            {
                var want = refs[slot];
                var got = values[slot];
                string prefix = $"Sample {index}, slot {slot}";
                if (want.CollisionActive != got.CollisionActive)
                {
                    activityDiffs++;
                    first ??= $"{prefix}: collision activity expected {want.CollisionActive}, actual {got.CollisionActive}.";
                }
                else if (want.CollisionActive)
                {
                    bool same = want.X == got.X && want.Y == got.Y;
                    // Initial sample is checked but does not count as a movement update.
                    if (index > 0)
                    {
                        compared++;
                        if (same)
                            matching++;
                    }
                    if (!same)
                    {
                        positionDiffs++;
                        first ??= $"{prefix}: expected ({want.X}, {want.Y}), actual ({got.X}, {got.Y}).";
                    }
                }
            }
        }
        return new(compared, matching, activityDiffs, positionDiffs, first);
    }
}
