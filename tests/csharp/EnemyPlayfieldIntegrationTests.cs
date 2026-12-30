using Godot;
using LadyBug.Gameplay;
using LadyBug.Gameplay.Enemies;
using LadyBug.Gameplay.Gates;
using LadyBug.Gameplay.Maze;
using Xunit;

namespace LadyBug.Tests;

/// <summary>
/// Integration tests of the existing gameplay components on a small,
/// independently constructed test geometry. No Godot scene is instantiated.
/// </summary>
public sealed class EnemyPlayfieldIntegrationTests
{
    private static readonly Vector2I OriginCell = new(1, 1);

    [Fact]
    public void FixedWallIsRespectedByNavigationAndMovement()
    {
        var field = new SyntheticPlayfield();
        var neighbor = OriginCell + Vector2I.Right;
        field.Maze.SetCell(OriginCell, new MazeCell(WallFlags.Right));
        field.Maze.SetCell(neighbor, new MazeCell(WallFlags.Left));
        field.RebuildNavigation();

        // Independently verify the wall at an actual cell crossing.
        var edge = new Vector2I(2 * SyntheticPlayfield.CellSize - 1,
                               SyntheticPlayfield.Center(OriginCell).Y);
        var collision = field.EvaluateArcadePixelStepWithGates(
            edge, Vector2I.Right, PlayfieldCollisionProfile.SameLead(Vector2I.Zero));
        Assert.False(collision.Allowed);
        Assert.Equal(PlayfieldStepKind.BlockedByFixedWall, collision.Kind);

        // Then ask the real movement component to choose and take one step.
        Assert.False(field.Navigation.IsDirectionAllowed(OriginCell, MonsterDir.Right));
        Assert.True(field.Navigation.IsDirectionAllowed(OriginCell, MonsterDir.Down));

        var start = SyntheticPlayfield.Center(OriginCell);
        var enemy = CreateEnemy(0, start, MonsterDir.Down, MonsterDir.Right, true);
        var ai = new EnemyMovementAi(field);
        ai.UpdateMonsterOnePixel(enemy, field.Navigation);

        Assert.Equal(start + Vector2I.Down, enemy.ArcadePixelPos);
        Assert.Equal(MonsterDir.Down, enemy.Direction);
    }

    [Fact]
    public void GateRotationChangesNavigationAndMovementDecision()
    {
        // A single invented gate at an interior corner of the small test grid.
        var gate = new RotatingGateRuntimeState(
            id: 0, pivot: new Vector2I(2, 1), logicalState: GateLogicalState.BlocksHorizontal);
        var field = new SyntheticPlayfield(gate);
        var ai = new EnemyMovementAi(field);
        var start = SyntheticPlayfield.Center(OriginCell);

        // First, test the same initial movement state with the gate blocking.
        field.RebuildNavigation();
        Assert.False(field.Navigation.IsDirectionAllowed(OriginCell, MonsterDir.Right));
        Assert.True(field.Navigation.IsDirectionAllowed(OriginCell, MonsterDir.Down));
        var before = CreateEnemy(0, start, MonsterDir.Down, MonsterDir.Right, true);
        ai.UpdateMonsterOnePixel(before, field.Navigation);
        Assert.Equal(start + Vector2I.Down, before.ArcadePixelPos);

        // Use the real gate API, not a manually changed navigation mask.
        Assert.True(field.Gates.TryPush(gate.Id, Vector2I.Right, GateContactHalf.Top));
        field.RebuildNavigation();
        Assert.True(field.Navigation.IsDirectionAllowed(OriginCell, MonsterDir.Right));

        // A separate, identical initial enemy now uses the changed topology.
        var after = CreateEnemy(0, start, MonsterDir.Down, MonsterDir.Right, true);
        ai.UpdateMonsterOnePixel(after, field.Navigation);
        Assert.Equal(start + Vector2I.Right, after.ArcadePixelPos);
        Assert.Equal(MonsterDir.Right, after.Direction);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MultipleSlotsKeepIndependentPositionsOverSeveralUpdates(bool fourthActive)
    {
        var field = new SyntheticPlayfield();
        field.RebuildNavigation();
        var ai = new EnemyMovementAi(field);

        var starts = new[]
        {
            SyntheticPlayfield.Center(new Vector2I(1, 1)),
            SyntheticPlayfield.Center(new Vector2I(2, 1)),
            SyntheticPlayfield.Center(new Vector2I(2, 2)),
            SyntheticPlayfield.Center(new Vector2I(1, 2))
        };
        var enemies = new[]
        {
            CreateEnemy(0, starts[0], MonsterDir.Right, MonsterDir.Right, true),
            CreateEnemy(1, starts[1], MonsterDir.Down, MonsterDir.Down, true),
            CreateEnemy(2, starts[2], MonsterDir.Left, MonsterDir.Left, true),
            CreateEnemy(3, starts[3], MonsterDir.Up, MonsterDir.Up, fourthActive)
        };
        var expectedDeltas = new[]
        {
            new Vector2I(1, 0), new Vector2I(0, 1),
            new Vector2I(-1, 0), fourthActive ? new Vector2I(0, -1) : Vector2I.Zero
        };

        for (int step = 1; step <= 4; step++)
        {
            foreach (var enemy in enemies)
                ai.UpdateMonsterOnePixel(enemy, field.Navigation);

            for (int i = 0; i < enemies.Length; i++)
            {
                Vector2I expected = starts[i] + expectedDeltas[i] * step;
                Assert.True(enemies[i].ArcadePixelPos == expected,
                    $"Slot {i}, update {step}: expected {expected}, got {enemies[i].ArcadePixelPos}");
            }
        }
    }

    private static MonsterEntity CreateEnemy(
        int id, Vector2I position, MonsterDir current, MonsterDir preferred, bool active) =>
        new(id)
        {
            ArcadePixelPos = position,
            Direction = current,
            PreferredDirection = preferred,
            MovementActive = active,
            CollisionActive = active
        };

    /// <summary>
    /// Test-only wiring of the original components. Geometry is synthetic;
    /// collision, navigation and gate rules come from the game assembly.
    /// </summary>
    private sealed class SyntheticPlayfield : IEnemyMovementEnvironment
    {
        public const int CellSize = 16;
        public MazeGrid Maze { get; } = new(4, 4);
        public GateSystem Gates { get; }
        public EnemyNavigationGrid Navigation { get; }
        private readonly PlayfieldCollisionResolver _resolver;

        public SyntheticPlayfield(params RotatingGateRuntimeState[] gates)
        {
            Gates = GateSystem.FromRuntimeStates(gates);
            Navigation = new EnemyNavigationGrid(Maze.Width, Maze.Height);
            _resolver = new PlayfieldCollisionResolver(
                Maze, Gates, ArcadePixelToLogicalCell, pivot => pivot * CellSize);
        }

        public static Vector2I Center(Vector2I cell) =>
            cell * CellSize + new Vector2I(EnemyMovementTuning.DecisionCenterXLowNibble,
                                           EnemyMovementTuning.DecisionCenterYLowNibble);

        public void RebuildNavigation() => Navigation.RebuildAllowedDirections(Maze, Gates);

        public Vector2I ArcadePixelToLogicalCell(Vector2I arcadePixelPos) =>
            new((int)Math.Floor(arcadePixelPos.X / (double)CellSize),
                (int)Math.Floor(arcadePixelPos.Y / (double)CellSize));

        public PlayfieldStepResult EvaluateArcadePixelStepWithGates(
            Vector2I arcadePixelPos, Vector2I direction, PlayfieldCollisionProfile collisionProfile) =>
            _resolver.EvaluateArcadePixelStep(arcadePixelPos, direction, collisionProfile);

        public bool IsGateBlockingEnemyProbe(
            Vector2I arcadePixelPos, Vector2I direction, Vector2I probeLead) =>
            _resolver.EvaluateArcadePixelStep(arcadePixelPos, direction,
                new PlayfieldCollisionProfile(Vector2I.Zero, probeLead)).Kind ==
            PlayfieldStepKind.BlockedByGate;
    }
}
