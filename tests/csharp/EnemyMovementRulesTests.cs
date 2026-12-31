using Godot;
using LadyBug.Gameplay.Enemies;
using LadyBug.Gameplay.Gates;
using LadyBug.Gameplay.Maze;
using Xunit;

namespace LadyBug.Tests;

/// <summary>
/// Movement rules that the current MAME recordings do not exercise.
/// </summary>
public sealed class EnemyMovementRulesTests
{
    // Pivot (32,32) of the single gate used by the tests below.
    private static readonly Vector2I GatePivot = new(2, 2);

    /// <summary>
    /// A turning gate sends back an enemy that probes its diagonal arm. The next tick
    /// is too late: the gate is at rest and the enemy keeps going.
    /// </summary>
    /// <remarks>
    /// The recordings confirm reversals in the four directions, and the late pass of an
    /// enemy moving left. The exact limits follow from the probed pixel and the 8x8 corner
    /// tile that holds the arm.
    /// </remarks>
    [Theory]
    // First and last pixels of each approach where the probe meets the arm.
    [InlineData(15, 38, MonsterDir.Right, true, false)]
    [InlineData(16, 38, MonsterDir.Right, true, true)]
    [InlineData(23, 38, MonsterDir.Right, true, true)]
    [InlineData(25, 38, MonsterDir.Right, true, false)]
    [InlineData(49, 38, MonsterDir.Left, false, false)]
    [InlineData(48, 38, MonsterDir.Left, false, true)]
    [InlineData(41, 38, MonsterDir.Left, false, true)]
    [InlineData(39, 38, MonsterDir.Left, false, false)]
    [InlineData(24, 13, MonsterDir.Down, false, false)]
    [InlineData(24, 14, MonsterDir.Down, false, true)]
    [InlineData(24, 21, MonsterDir.Down, false, true)]
    [InlineData(24, 23, MonsterDir.Down, false, false)]
    [InlineData(24, 49, MonsterDir.Up, true, false)]
    [InlineData(24, 48, MonsterDir.Up, true, true)]
    [InlineData(24, 41, MonsterDir.Up, true, true)]
    [InlineData(24, 39, MonsterDir.Up, true, false)]
    // Same positions, arm in the other corners.
    [InlineData(19, 38, MonsterDir.Right, false, false)]
    [InlineData(45, 38, MonsterDir.Left, true, false)]
    [InlineData(24, 17, MonsterDir.Down, true, false)]
    [InlineData(24, 45, MonsterDir.Up, false, false)]
    public void OnlyTheArmOfATurningGateSendsAnEnemyBack(
        int x, int y, MonsterDir direction, bool slash, bool expectReversal)
    {
        // The gate starts open for the enemy and turns to block it.
        bool horizontal = direction is MonsterDir.Left or MonsterDir.Right;
        var gate = new RotatingGateRuntimeState(0, GatePivot,
            horizontal ? GateLogicalState.BlocksVertical : GateLogicalState.BlocksHorizontal);
        var board = new TestBoard(new MazeGrid(4, 4), new[] { gate });
        GateContactHalf half = (horizontal, slash) switch
        {
            (true, true) => GateContactHalf.Right,
            (true, false) => GateContactHalf.Left,
            (false, true) => GateContactHalf.Top,
            _ => GateContactHalf.Bottom
        };

        // Level order: the player pushes last, gates advance first on each new tick.
        Assert.True(board.Gates.TryPush(gate.Id, horizontal ? Vector2I.Up : Vector2I.Right, half));
        Assert.Equal(expectReversal ? direction.Opposite() : direction, DirectionAfterOneTick());
        Assert.Equal(direction, DirectionAfterOneTick());

        MonsterDir DirectionAfterOneTick()
        {
            board.Gates.AdvanceOneTick();
            board.RebuildNavigation();
            MonsterEntity enemy = CreateEnemy(0, new Vector2I(x, y), direction);
            new EnemyMovementAi(board.Playfield).UpdateMonsterOnePixel(enemy, board.Navigation);
            return enemy.Direction;
        }
    }

    /// <summary>
    /// Pins the enemy anchor: the recordings are converted with the production
    /// constants, so they cannot detect a shift applied to the whole frame.
    /// </summary>
    [Fact]
    public void LairPositionMatchesTheArcade()
    {
        Vector2I lair = Mame.ArcadeFrame.EnemyPosition(0x58, 0x86);

        Assert.Equal(new Vector2I(88, 86), lair);
        Assert.Equal(lair, EnemyMovementTuning.LairArcadePixelPos);
        Assert.True(EnemyMovementTuning.IsDecisionCenter(lair));
    }

    [Fact]
    public void AnEnemyRemovedDuringItsTickStopsImmediately()
    {
        // Level 20 on the hard table moves two pixels per tick.
        var board = new TestBoard(new MazeGrid(4, 4), Array.Empty<RotatingGateRuntimeState>());
        var simulation = new EnemyMovementSimulation(
            board.Playfield, board.Maze, board.Gates, levelNumber: 20, useHardSpeedTable: true);
        MonsterEntity[] enemies = Enumerable.Range(0, 4)
            .Select(slot => CreateEnemy(slot, new Vector2I(20, 22), MonsterDir.Right)).ToArray();
        enemies[3].MovementActive = false;

        simulation.AdvanceOneTick(enemies, new Vector2I(8, 7), Vector2I.Right,
            enemy => enemy.MovementActive &= enemy.Id != 0);

        Assert.Equal(new[] { 21, 22, 22, 20 }, enemies.Select(enemy => enemy.ArcadePixelPos.X));
    }

    /// <summary>
    /// Justifies the composition used by the MAME replays, and covers Reset().
    /// </summary>
    [Fact]
    public void ReplayCompositionIsIdenticalToTheProductionSimulation()
    {
        const int level = 6; // Fractional speed after 16 seconds.
        const int ticks = 60 * 60;
        TestBoard board = Mame.MameRecording.All[0].Samples[0].CreateBoard();
        var simulation = new EnemyMovementSimulation(board.Playfield, board.Maze, board.Gates, level);

        string[] composed = RunComposition();
        Assert.Equal(composed, RunSimulation());
        simulation.Reset();
        Assert.Equal(composed, RunSimulation());

        string[] RunSimulation() => Run(simulation.Freeze, (enemies, position, direction) =>
            simulation.AdvanceOneTick(enemies, position, direction));

        string[] RunComposition()
        {
            var composition = new EnemyTickComposition(level);
            return Run(composition.Freeze, (enemies, position, direction) => composition.AdvanceOneTick(
                board, enemies, position, direction,
                advanceLifeClock: () =>
                {
                    composition.Chase.AdvanceOneTick(enemies, composition.Freeze.IsActive);
                    return composition.Chase.LifeSecondChanged;
                },
                lifeSeconds: () => composition.Chase.LifeSecondsCapped));
        }

        string[] Run(EnemyFreeze freeze, Action<MonsterEntity[], Vector2I, Vector2I> advance)
        {
            var directions = new[] { Vector2I.Right, Vector2I.Down, Vector2I.Left, Vector2I.Up };
            MonsterEntity[] enemies = Enumerable.Range(0, 4)
                .Select(slot => CreateEnemy(slot, EnemyMovementTuning.LairArcadePixelPos, MonsterDir.Up)).ToArray();
            var trajectory = new string[ticks];

            for (int tick = 0; tick < ticks; tick++)
            {
                // The last freeze is still active when the simulation is reset.
                if (tick == ticks / 2 || tick == ticks - 1)
                    freeze.Start();

                // The player crosses the top row again and again.
                Vector2I player = LevelCoordinateSystem.GameplayAnchorArcade + new Vector2I(tick % 160, 0);
                advance(enemies, player, directions[tick / 40 % 4]);
                trajectory[tick] = string.Join(" ", enemies.Select(enemy =>
                    $"{enemy.ArcadePixelPos}{enemy.Direction}{enemy.PreferredDirection}{enemy.ChaseTimer}"));
            }

            return trajectory;
        }
    }

    private static MonsterEntity CreateEnemy(int slot, Vector2I position, MonsterDir direction) => new(slot)
    {
        ArcadePixelPos = position,
        Direction = direction,
        PreferredDirection = direction,
        MovementActive = true,
        CollisionActive = true
    };
}
