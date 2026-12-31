using Godot;
using LadyBug.Gameplay.Collectibles;
using LadyBug.Gameplay.Enemies;
using LadyBug.Tests.Mame;
using Xunit;

namespace LadyBug.Tests;

/// <summary>
/// Compares the production enemy engine with recorded MAME gameplay.
/// </summary>
/// <remarks>
/// Arcade order inside one tick: enemies move before the player, so an enemy tick
/// reads the player from the previous sample.
/// </remarks>
public sealed class MameReplayTests
{
    // Arcade counter 61B9: value at life start, and lowest value for which odd
    // levels derive preferences from the player instead of the Z80 R register.
    private const int PreferenceCounterAtLifeStart = 0xB3;
    private const int DeterministicThreshold = 0x90;

    [Fact]
    public void MazeAndGateTopologyMatchesTheArcadeNavigationMap()
    {
        foreach (MameRecording recording in MameRecording.All)
            foreach (MameSample sample in recording.Samples)
            {
                EnemyNavigationGrid navigation = sample.CreateBoard().Navigation;
                foreach (Vector2I cell in Cells())
                    Assert.True(sample.Allowed[cell.X, cell.Y] == navigation.GetCell(cell).AllowedDirections,
                        $"{recording.Name} sample {sample.Index} cell {cell}");
            }
    }

    [Fact]
    public void GameplayPausesLastAsLongAsThePickupPopup()
    {
        foreach (MameRecording recording in MameRecording.All)
        {
            // Consecutive paused samples share the same index once their rank is removed.
            MameSample[][] pauses = recording.Samples.Skip(1).Where(sample => !sample.IsGameplayTick)
                .Select((sample, rank) => (sample, rank))
                .GroupBy(item => item.sample.Index - item.rank, item => item.sample)
                .Select(pause => pause.ToArray()).ToArray();

            Assert.NotEmpty(pauses);
            foreach (MameSample[] pause in pauses)
            {
                Assert.Equal(CollectiblePickupPopupState.DurationTicks, pause.Length);
                Assert.All(pause, sample => Assert.Equal(pause[0].Enemies, sample.Enemies));
            }
        }
    }

    [Fact]
    public void OnePixelDecisions()
    {
        List<string> divergences = new();

        foreach (MameRecording recording in MameRecording.All)
            foreach ((MameSample previous, MameSample current) in recording.GameplayTicks())
            {
                TestBoard board = current.CreateBoard();
                var movement = new EnemyMovementAi(board.Playfield);

                for (int slot = 0; slot < current.Enemies.Length; slot++)
                {
                    EnemyObservation expected = current.Enemies[slot];
                    if (!previous.Enemies[slot].Active || !expected.Active)
                        continue;

                    // The recorder samples once per frame. In random mode the value read
                    // by the arcade may be the one visible just before or just after.
                    MonsterDir[] candidates = IsDeterministic(current)
                        ? new[] { current.Preferred[slot] }
                        : new[] { current.Preferred[slot], previous.Preferred[slot] };

                    EnemyObservation[] results = candidates.Select(preferred =>
                    {
                        MonsterEntity enemy = previous.CreateEnemies()[slot];
                        enemy.PreferredDirection = preferred;
                        movement.UpdateMonsterOnePixel(enemy, board.Navigation);
                        return new EnemyObservation(true, enemy.ArcadePixelPos, enemy.Direction);
                    }).ToArray();

                    if (!results.Contains(expected))
                        divergences.Add($"{recording.Name} sample {current.Index} slot {slot}: " +
                            $"from {Text(previous.Enemies[slot])}, arcade {Text(expected)}, C# {Text(results[0])}");
                }
            }

        DivergenceBaseline.Verify("one-pixel decisions", divergences);
    }

    [Fact]
    public void DeterministicPreferences()
    {
        List<string> divergences = new();

        foreach (MameRecording recording in MameRecording.All)
        {
            int[] compared = new int[4], different = new int[4];

            foreach ((MameSample previous, MameSample current) in
                     recording.GameplayTicks().Where(tick => IsDeterministic(tick.Current)))
            {
                // Activate every slot: the arcade prepares all four values.
                MonsterEntity[] enemies = Enumerable.Range(0, 4)
                    .Select(slot => new MonsterEntity(slot) { MovementActive = true }).ToArray();
                CreatePreferencesAt(current.PreferenceCounter, recording.Level)
                    .PrepareBasePreferredDirections(enemies, previous.PlayerDirection);

                for (int slot = 0; slot < 4; slot++)
                {
                    if (current.ChaseTimers[slot] != 0)
                        continue; // Overwritten by the chase guidance.
                    compared[slot]++;
                    if (enemies[slot].PreferredDirection != current.Preferred[slot])
                        different[slot]++;
                }
            }

            for (int slot = 0; slot < 4; slot++)
            {
                Assert.True(compared[slot] > 0);
                if (different[slot] > 0)
                    divergences.Add($"{recording.Name} slot {slot}: {different[slot]} of {compared[slot]} ticks");
            }
        }

        DivergenceBaseline.Verify("deterministic preferences", divergences);
    }

    [Fact]
    public void ChaseGuidance()
    {
        List<string> divergences = new();

        foreach (MameRecording recording in MameRecording.All)
        {
            int maps = 0, differentMaps = 0, differentCells = 0;

            foreach (MameSample sample in recording.Samples)
            {
                // About half of the frames are sampled while the arcade is still
                // rebuilding the map; those have unwritten cells.
                if (Cells().Any(cell => Guidance(cell) == MonsterDir.None))
                    continue;

                // The arcade marks the player's cell with a value that is no direction.
                Vector2I origin = Assert.Single(Cells(), cell => !IsSingleDirection(Guidance(cell)));
                EnemyNavigationGrid navigation = sample.CreateBoard().Navigation;
                navigation.BuildBfsGuidanceFromPlayer(origin);
                Dictionary<Vector2I, int> distances = DistancesFrom(origin, navigation);

                int different = 0;
                foreach (Vector2I cell in Cells().Where(cell => cell != origin))
                {
                    MonsterDir actual = navigation.GetBfsDirection(cell);
                    Assert.True(distances[cell + actual.ToVector()] == distances[cell] - 1,
                        $"{recording.Name} sample {sample.Index} cell {cell}: not a shortest path");
                    if (actual != Guidance(cell))
                        different++;
                }

                maps++;
                differentMaps += different > 0 ? 1 : 0;
                differentCells += different;

                MonsterDir Guidance(Vector2I cell) => sample.Guidance[cell.X, cell.Y];
            }

            Assert.True(maps > 0);
            if (differentMaps > 0)
                divergences.Add($"{recording.Name}: {differentMaps} of {maps} maps, {differentCells} cells");
        }

        DivergenceBaseline.Verify("chase guidance ties", divergences);
    }

    [Fact]
    public void ChaseSchedule()
    {
        List<string> divergences = new();

        foreach (MameRecording recording in MameRecording.All)
        {
            var chase = new EnemyChaseSystem(recording.Level);
            MonsterEntity[] enemies = Enumerable.Range(0, 4).Select(slot => new MonsterEntity(slot)).ToArray();

            // The last sample of each life second avoids the exact update instant.
            foreach (MameSample sample in recording.Samples.GroupBy(sample => sample.LifeSeconds).Select(g => g.Last()))
            {
                while (chase.LifeSecondsCapped < sample.LifeSeconds)
                    chase.AdvanceOneTick(enemies);

                string arcade = string.Join(",", sample.ChaseTimers);
                string actual = string.Join(",", enemies.Select(enemy => enemy.ChaseTimer));
                if (arcade != actual)
                    divergences.Add($"{recording.Name} second {sample.LifeSeconds}: arcade {arcade}, C# {actual}");
            }
        }

        DivergenceBaseline.Verify("chase schedule", divergences);
    }

    /// <summary>
    /// Initializes each deterministic window once, then runs without resynchronizing.
    /// Player, gates, chase timers and lair exits are inputs; positions and
    /// preferences are computed by the engine.
    /// </summary>
    [Fact]
    public void FreeRunningDeterministicWindows()
    {
        List<string> divergences = new();
        int windows = 0;

        foreach (MameRecording recording in MameRecording.All)
            foreach (MameSample[] window in DeterministicWindows(recording))
            {
                windows++;
                string? divergence = FirstDivergence(recording, window);
                if (divergence != null)
                    divergences.Add($"{recording.Name} from sample {window[0].Index}: {divergence}");
            }

        Assert.Equal(5, windows);
        DivergenceBaseline.Verify("free-running windows", divergences);
    }

    private static string? FirstDivergence(MameRecording recording, MameSample[] window)
    {
        MonsterEntity[] enemies = window[0].CreateEnemies();
        var composition = new EnemyTickComposition(recording.Level);
        AdvancePreferencesTo((window[0].PreferenceCounter - 1) & 0xFF, composition.BasePreferences);

        for (int i = 1; i < window.Length; i++)
        {
            MameSample previous = window[i - 1], current = window[i];
            if (!current.IsGameplayTick)
                continue;

            foreach (MonsterEntity enemy in enemies)
                enemy.MovementActive |= current.Enemies[enemy.Id].Active;

            composition.AdvanceOneTick(current.CreateBoard(), enemies,
                previous.PlayerPosition, previous.PlayerDirection,
                updateChaseTimers: () =>
                {
                    foreach (MonsterEntity enemy in enemies)
                        enemy.ChaseTimer = current.ChaseTimers[enemy.Id];
                },
                lifeSeconds: () => current.LifeSeconds);

            foreach (MonsterEntity enemy in enemies)
            {
                EnemyObservation expected = current.Enemies[enemy.Id];
                EnemyObservation actual = new(enemy.MovementActive, enemy.ArcadePixelPos, enemy.Direction);
                if (expected.Active && actual != expected)
                    return $"sample {current.Index} slot {enemy.Id}: arcade {Text(expected)}, C# {Text(actual)}";
            }
        }

        return null;
    }

    private static bool IsDeterministic(MameSample sample) => sample.PreferenceCounter >= DeterministicThreshold;

    private static IEnumerable<MameSample[]> DeterministicWindows(MameRecording recording)
    {
        List<MameSample> window = new();
        foreach (MameSample sample in recording.Samples)
        {
            if (IsDeterministic(sample))
            {
                window.Add(sample);
                continue;
            }

            if (window.Count > 0)
                yield return window.ToArray();
            window.Clear();
        }

        if (window.Count > 0)
            yield return window.ToArray();
    }

    private static EnemyBasePreferenceSystem CreatePreferencesAt(int counter, int level)
    {
        var system = new EnemyBasePreferenceSystem(level);
        AdvancePreferencesTo(counter, system);
        return system;
    }

    // The counter starts at its life-start value and decrements on every update,
    // even without enemies, so no private state has to be set.
    private static void AdvancePreferencesTo(int counter, EnemyBasePreferenceSystem system)
    {
        for (int i = (PreferenceCounterAtLifeStart - counter) & 0xFF; i > 0; i--)
            system.PrepareBasePreferredDirections(Array.Empty<MonsterEntity>(), Vector2I.Zero);
    }

    private static Dictionary<Vector2I, int> DistancesFrom(Vector2I origin, EnemyNavigationGrid navigation)
    {
        Dictionary<Vector2I, int> distances = new() { [origin] = 0 };
        Queue<Vector2I> queue = new(new[] { origin });
        while (queue.TryDequeue(out Vector2I cell))
            foreach (MonsterDir direction in Enum.GetValues<MonsterDir>())
                if (navigation.IsDirectionAllowed(cell, direction) &&
                    distances.TryAdd(cell + direction.ToVector(), distances[cell] + 1))
                    queue.Enqueue(cell + direction.ToVector());
        return distances;
    }

    private static IEnumerable<Vector2I> Cells() =>
        from y in Enumerable.Range(0, TestBoard.GameMaze.Height)
        from x in Enumerable.Range(0, TestBoard.GameMaze.Width)
        select new Vector2I(x, y);

    private static bool IsSingleDirection(MonsterDir value) => System.Numerics.BitOperations.IsPow2((int)value);

    private static string Text(EnemyObservation enemy) =>
        $"({enemy.Position.X},{enemy.Position.Y}) {enemy.Direction}";
}
