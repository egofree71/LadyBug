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
    private const int GateX = 2 * LevelCoordinateSystem.CellSizeArcade;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GateSwingingInFrontOfAnEnemySendsItBack(bool gateSwings)
    {
        // Open 4x4 board with one gate that initially lets horizontal movement through.
        var gate = new RotatingGateRuntimeState(0, new Vector2I(2, 1), GateLogicalState.BlocksVertical);
        var board = new TestBoard(new MazeGrid(4, 4), new[] { gate });
        var movement = new EnemyMovementAi(board.Playfield);
        MonsterEntity enemy = CreateEnemy(0, new Vector2I(GateX - 7, 22), MonsterDir.Right);

        movement.UpdateMonsterOnePixel(enemy, board.Navigation);
        if (gateSwings)
        {
            Assert.True(board.Gates.TryPush(gate.Id, Vector2I.Down, GateContactHalf.Left));
            board.RebuildNavigation();
        }

        int furthestX = enemy.ArcadePixelPos.X;
        for (int i = 0; i < 10; i++)
        {
            movement.UpdateMonsterOnePixel(enemy, board.Navigation);
            furthestX = Math.Max(furthestX, enemy.ArcadePixelPos.X);
        }

        Assert.Equal(gateSwings ? MonsterDir.Left : MonsterDir.Right, enemy.Direction);
        Assert.Equal(gateSwings, furthestX < GateX);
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
        const int level = 6; // Fractional speed after 48 seconds.
        const int ticks = 60 * 60;
        TestBoard board = Mame.MameRecording.All[0].Samples[0].CreateBoard();
        var simulation = new EnemyMovementSimulation(board.Playfield, board.Maze, board.Gates, level);

        string[] composed = RunComposition();
        Assert.Equal(composed, RunSimulation());
        simulation.Reset();
        Assert.Equal(composed, RunSimulation());

        string[] RunSimulation() => Run((enemies, position, direction) =>
            simulation.AdvanceOneTick(enemies, position, direction));

        string[] RunComposition()
        {
            var composition = new EnemyTickComposition(level);
            return Run((enemies, position, direction) => composition.AdvanceOneTick(
                board, enemies, position, direction,
                updateChaseTimers: () => composition.Chase.AdvanceOneTick(enemies),
                lifeSeconds: () => composition.Chase.LifeSecondsCapped));
        }

        string[] Run(Action<MonsterEntity[], Vector2I, Vector2I> advance)
        {
            var directions = new[] { Vector2I.Right, Vector2I.Down, Vector2I.Left, Vector2I.Up };
            MonsterEntity[] enemies = Enumerable.Range(0, 4)
                .Select(slot => CreateEnemy(slot, EnemyMovementTuning.LairArcadePixelPos, MonsterDir.Up)).ToArray();
            var trajectory = new string[ticks];

            for (int tick = 0; tick < ticks; tick++)
            {
                advance(enemies, LevelCoordinateSystem.GameplayAnchorArcade, directions[tick / 40 % 4]);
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
