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
/// reads the player and the gates from the previous sample.
/// </remarks>
public sealed class MameReplayTests
{
    // Arcade counter 61B9 at life start.
    private const int PreferenceCounterAtLifeStart = 0xB3;

    [Fact]
    public void MazeAndGateTopologyMatchesTheArcadeNavigationMap()
    {
        foreach (MameRecording recording in MameRecording.All)
            foreach ((MameSample previous, MameSample current) in recording.GameplayTicks())
            {
                EnemyNavigationGrid navigation = previous.CreateBoard().Navigation;
                foreach (Vector2I cell in Cells())
                    Assert.True(current.Allowed[cell.X, cell.Y] == navigation.GetCell(cell).AllowedDirections,
                        $"{recording.Name} sample {current.Index} cell {cell}");
            }
    }

    [Fact]
    public void GameplayPausesLastAsLongAsInTheArcade()
    {
        int pickups = 0, vegetables = 0;

        foreach (MameRecording recording in MameRecording.All)
        {
            // Consecutive paused samples share the same index once their rank is removed.
            MameSample[][] pauses = recording.Samples.Skip(1).Where(sample => !sample.IsGameplayTick)
                .Select((sample, rank) => (sample, rank))
                .GroupBy(item => item.sample.Index - item.rank, item => item.sample)
                .Select(pause => pause.ToArray()).ToArray();

            foreach (MameSample[] pause in pauses)
            {
                bool vegetable = pause[0].FreezeSeconds > recording.Samples[pause[0].Index - 1].FreezeSeconds;
                var state = new CollectiblePickupPopupState();
                if (vegetable)
                    state.StartVegetablePause();
                else
                    state.Start(Vector2I.Zero, baseScore: 0, multiplier: 1, scoreDelta: 0);

                int ticks = 1;
                while (!state.AdvanceOneTick())
                    ticks++;

                Assert.Equal(ticks, pause.Length);
                Assert.All(pause, sample => Assert.Equal(pause[0].Enemies, sample.Enemies));
                pickups += vegetable ? 0 : 1;
                vegetables += vegetable ? 1 : 0;
            }
        }

        Assert.Equal((11, 2), (pickups, vegetables));
    }

    /// <summary>
    /// Replays the vegetable freeze from its pickup, with the recorded life clock.
    /// </summary>
    [Fact]
    public void VegetableFreeze()
    {
        int frozenTicks = 0;

        foreach (MameRecording recording in MameRecording.All)
        {
            var freeze = new EnemyFreeze();

            foreach ((MameSample previous, MameSample current) in recording.Samples.Zip(recording.Samples.Skip(1)))
            {
                if (previous.FreezeSeconds == 0 && current.FreezeSeconds > 0)
                    freeze.Start();
                if (current.IsGameplayTick)
                    freeze.AdvanceOneTick(current.LifeSeconds != previous.LifeSeconds);

                Assert.Equal(current.FreezeSeconds, freeze.SecondsRemaining);
                if (!freeze.IsActive)
                    continue;

                // Everything owned by the enemy update stands still.
                Assert.Equal(previous.Enemies, current.Enemies);
                Assert.Equal(previous.Preferred, current.Preferred);
                Assert.Equal(previous.SpeedAccumulator, current.SpeedAccumulator);
                frozenTicks += current.IsGameplayTick ? 1 : 0;
            }
        }

        Assert.Equal(480, frozenTicks);
    }

    [Fact]
    public void OneTickMoves()
    {
        List<string> divergences = new();

        foreach (MameRecording recording in MameRecording.All)
            foreach ((MameSample previous, MameSample current) in recording.GameplayTicks())
            {
                TestBoard board = previous.CreateBoard();
                var movement = new EnemyMovementAi(board.Playfield);
                int subSteps = current.FreezeSeconds > 0 ? 0 : CreateSpeedAt(previous.SpeedAccumulator)
                    .ComputeStepsForThisTick(recording.Level, current.LifeSeconds);

                for (int slot = 0; slot < current.Enemies.Length; slot++)
                {
                    EnemyObservation expected = current.Enemies[slot];
                    if (!previous.Enemies[slot].Active || !expected.Active)
                        continue;

                    MonsterEntity enemy = previous.CreateEnemies()[slot];
                    enemy.PreferredDirection = current.Preferred[slot];
                    for (int step = 0; step < subSteps; step++)
                        movement.UpdateMonsterOnePixel(enemy, board.Navigation);

                    EnemyObservation actual = new(true, false, enemy.ArcadePixelPos, enemy.Direction);
                    if (actual != expected)
                        divergences.Add($"{recording.Name} sample {current.Index} slot {slot}: " +
                            $"from {Text(previous.Enemies[slot])}, arcade {Text(expected)}, C# {Text(actual)}");
                }
            }

        DivergenceBaseline.Verify("one-tick moves", divergences);
    }

    [Fact]
    public void DeterministicPreferences()
    {
        List<string> divergences = new();

        foreach (MameRecording recording in MameRecording.All)
        {
            int[] compared = new int[4], different = new int[4];

            foreach ((MameSample previous, MameSample current) in
                     recording.GameplayTicks().Where(tick => recording.IsDeterministic(tick.Current) && UpdatesEnemies(tick)))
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

            foreach ((MameSample previous, MameSample sample) in recording.GameplayTicks())
            {
                // About half of the frames are sampled while the arcade is still
                // rebuilding the map; those have unwritten cells.
                if (Cells().Any(cell => Guidance(cell) == MonsterDir.None))
                    continue;

                // The arcade marks the player's cell with a value that is no direction.
                Vector2I origin = Assert.Single(Cells(), cell => !IsSingleDirection(Guidance(cell)));
                EnemyNavigationGrid navigation = previous.CreateBoard().Navigation;
                Assert.Equal(origin, EnemyPlayfield.GetChaseTargetCell(previous.PlayerPosition));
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

    /// <summary>
    /// Runs the production clocks from the start of a life: border timer, lair, chase
    /// timing and preference counter. Only enemy deaths come from the recording.
    /// </summary>
    [Fact]
    public void LifeTimeline()
    {
        int releases = 0, activations = 0, deaths = 0;

        foreach (MameRecording recording in MameRecording.All.Where(recording => recording.CoversLifeStart))
        {
            var life = new LifeClocks(recording.Level);
            MameSample first = recording.Samples[0];

            // The byte counter gives the tick modulo 256; the life clock, which starts
            // slightly later, removes the ambiguity.
            while (life.Tick < first.LifeTicks ||
                   ((PreferenceCounterAtLifeStart - (life.Tick - 1)) & 0xFF) != first.PreferenceCounter)
                life.AdvanceOneTick();

            foreach ((MameSample previous, MameSample current) in recording.GameplayTicks())
            {
                life.AdvanceOneTick();
                Assert.Equal(current.LifeSeconds, life.Chase.LifeSecondsCapped);

                foreach (MonsterEntity enemy in life.Enemies)
                {
                    EnemyObservation before = previous.Enemies[enemy.Id], expected = current.Enemies[enemy.Id];
                    if (before.Active && !expected.Active)
                    {
                        life.Lair.HandleEnemyKilled(enemy);
                        deaths++;
                    }

                    string where = $"{recording.Name} sample {current.Index} slot {enemy.Id}";
                    Assert.True(expected.Active == enemy.CollisionActive, $"{where}: active");
                    Assert.True(expected.Waiting == enemy.VisibleInLair, $"{where}: waiting in the lair");
                    Assert.True(current.ChaseTimers[enemy.Id] == enemy.ChaseTimer, $"{where}: chase timer");

                    releases += expected.Active && !before.Active ? 1 : 0;
                    activations += current.ChaseTimers[enemy.Id] > previous.ChaseTimers[enemy.Id] ? 1 : 0;
                }
            }
        }

        Assert.Equal((5, 6, 2), (releases, activations, deaths));
    }

    /// <summary>
    /// Initializes each deterministic window once, then runs without resynchronizing.
    /// Player, gates, life clock, chase timers, vegetable pickups, lair exits and deaths
    /// are inputs; positions and preferences are computed by the engine.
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

        Assert.Equal(62, windows);
        DivergenceBaseline.Verify("free-running windows", divergences);
    }

    private static string? FirstDivergence(MameRecording recording, MameSample[] window)
    {
        MonsterEntity[] enemies = window[0].CreateEnemies();
        var composition = new EnemyTickComposition(recording.Level);
        AdvancePreferencesTo((window[0].PreferenceCounter - 1) & 0xFF, composition.BasePreferences);
        AdvanceAccumulatorTo(window[0].SpeedAccumulator, composition.Speed);

        if (window[0].Index > 0)
        {
            MameSample before = recording.Samples[window[0].Index - 1];
            composition.BuildGuidance(before.CreateBoard(), before.PlayerPosition);
        }

        if (window[0].FreezeSeconds > 0)
            composition.Freeze.Start();
        while (composition.Freeze.SecondsRemaining > window[0].FreezeSeconds)
            composition.Freeze.AdvanceOneTick(lifeSecondChanged: true);

        for (int i = 1; i < window.Length; i++)
        {
            MameSample previous = window[i - 1], current = window[i];
            if (previous.FreezeSeconds == 0 && current.FreezeSeconds > 0)
                composition.Freeze.Start();
            if (!current.IsGameplayTick)
                continue;

            foreach (MonsterEntity enemy in enemies)
            {
                // Lair exits and deaths are inputs.
                enemy.MovementActive = current.Enemies[enemy.Id].Active;
                if (enemy.MovementActive && !previous.Enemies[enemy.Id].Active)
                {
                    enemy.ArcadePixelPos = previous.Enemies[enemy.Id].Position;
                    enemy.Direction = previous.Enemies[enemy.Id].Direction;
                }
            }

            composition.AdvanceOneTick(previous.CreateBoard(), enemies,
                previous.PlayerPosition, previous.PlayerDirection,
                advanceLifeClock: () =>
                {
                    foreach (MonsterEntity enemy in enemies)
                        enemy.ChaseTimer = current.ChaseTimers[enemy.Id];
                    return current.LifeSeconds != previous.LifeSeconds;
                },
                lifeSeconds: () => current.LifeSeconds);

            foreach (MonsterEntity enemy in enemies)
            {
                EnemyObservation expected = current.Enemies[enemy.Id];
                EnemyObservation actual = new(enemy.MovementActive, false, enemy.ArcadePixelPos, enemy.Direction);
                if (expected.Active && actual != expected)
                    return $"sample {current.Index} slot {enemy.Id}: arcade {Text(expected)}, C# {Text(actual)}";
            }
        }

        return null;
    }

    // The arcade leaves the enemy work area untouched while no enemy is in the maze
    // and during the vegetable freeze.
    private static bool UpdatesEnemies((MameSample Previous, MameSample Current) tick) =>
        tick.Current.FreezeSeconds == 0 &&
        tick.Previous.Enemies.Any(enemy => enemy.Active) && tick.Current.Enemies.Any(enemy => enemy.Active);

    private static IEnumerable<MameSample[]> DeterministicWindows(MameRecording recording)
    {
        List<MameSample> window = new();
        foreach (MameSample sample in recording.Samples)
        {
            if (recording.IsDeterministic(sample))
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

    private static EnemySpeedSystem CreateSpeedAt(int accumulator)
    {
        var system = new EnemySpeedSystem();
        AdvanceAccumulatorTo(accumulator, system);
        return system;
    }

    // At 1.2 pixels per tick (level 6 at second 48) every update adds 0x33, which
    // reaches all 256 accumulator values.
    private static void AdvanceAccumulatorTo(int accumulator, EnemySpeedSystem system)
    {
        for (int value = 0; value != accumulator; value = (value + 0x33) & 0xFF)
            system.ComputeStepsForThisTick(levelNumber: 6, lifeSecondsCapped: 48);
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
