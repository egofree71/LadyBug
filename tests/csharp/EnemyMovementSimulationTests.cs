using Godot;
using LadyBug.Gameplay;
using LadyBug.Gameplay.Enemies;
using LadyBug.Gameplay.Gates;
using LadyBug.Gameplay.Maze;
using Xunit;

namespace LadyBug.Tests;

// Speed/difficulty flags are static in the existing implementation.
// Use the same xUnit collection as EnemySpeedSystemTests.
[Collection("Enemy simulation")]
public sealed class EnemyMovementSimulationTests
{
    [Fact]
    public void ResetReproducesAnEntireControlledRun()
    {
        bool previousSpeed = EnemySpeedSystem.UseHardSpeedTable;
        bool previousChase = EnemyChaseSystem.UseHardChaseTable;
        try
        {
            EnemySpeedSystem.UseHardSpeedTable = false;
            EnemyChaseSystem.UseHardChaseTable = false;

            var simulation = CreateSimulation();
            var first = Run(simulation, CreateEntities(), 320);

            // Perturb the persistent internal state before resetting it.
            Run(simulation, CreateEntities(), 37);
            simulation.Reset();
            var second = Run(simulation, CreateEntities(), 320);

            Assert.Equal(first, second);
            Assert.True(first.Where(s => s.Id == 0)
                .Select(s => (s.X, s.Y)).Distinct().Count() > 1);
            Assert.All(first.Where(s => s.Id == 3), s =>
            {
                Assert.Equal(35, s.X);
                Assert.Equal(45, s.Y);
                Assert.False(s.Active);
            });
        }
        finally
        {
            EnemySpeedSystem.UseHardSpeedTable = previousSpeed;
            EnemyChaseSystem.UseHardChaseTable = previousChase;
        }
    }

    [Fact]
    public void AfterPixelStepMayDeactivateAnEntity()
    {
        bool previousSpeed = EnemySpeedSystem.UseHardSpeedTable;
        try
        {
            EnemySpeedSystem.UseHardSpeedTable = false;
            var simulation = CreateSimulation();
            var enemies = CreateEntities();
            int observed = 0;

            for (int i = 0; i < 20; i++)
                simulation.AdvanceOneTick(enemies, Vector2I.Zero, Vector2I.Right, enemy =>
                {
                    Assert.NotEqual(3, enemy.Id);
                    if (enemy.Id == 0)
                    {
                        observed++;
                        enemy.MovementActive = false;
                    }
                });

            Assert.Equal(1, observed);
            Assert.False(enemies[0].MovementActive);
        }
        finally
        {
            EnemySpeedSystem.UseHardSpeedTable = previousSpeed;
        }
    }

    private static EnemyMovementSimulation CreateSimulation() =>
        new(new OpenEnvironment(), new MazeGrid(3, 3),
            GateSystem.FromRuntimeStates(Array.Empty<RotatingGateRuntimeState>()), levelNumber: 1);

    private static MonsterEntity[] CreateEntities() =>
        Enumerable.Range(0, 4).Select(id => new MonsterEntity(id)
        {
            ArcadePixelPos = new Vector2I(20 + 5 * id, 30 + 5 * id),
            Direction = MonsterDir.Right,
            PreferredDirection = MonsterDir.Right,
            MovementActive = id != 3,
            CollisionActive = id != 3
        }).ToArray();

    private static Sample[] Run(EnemyMovementSimulation simulation, MonsterEntity[] enemies, int ticks)
    {
        // Synthetic inputs, not a recorded game or game-specific trajectory.
        var samples = new List<Sample>(ticks * enemies.Length);
        var directions = new[] { Vector2I.Right, Vector2I.Down, Vector2I.Left, Vector2I.Up };

        for (int tick = 0; tick < ticks; tick++)
        {
            simulation.AdvanceOneTick(enemies, new Vector2I(40, 40),
                directions[(tick / 11) % directions.Length]);

            foreach (var enemy in enemies)
                samples.Add(new Sample(enemy.Id, enemy.ArcadePixelPos.X, enemy.ArcadePixelPos.Y,
                    enemy.Direction, enemy.PreferredDirection, enemy.ChaseTimer, enemy.MovementActive));
        }

        return samples.ToArray();
    }

    private readonly record struct Sample(int Id, int X, int Y, MonsterDir Direction,
        MonsterDir Preferred, int ChaseTimer, bool Active);

    // Deliberately abstract environment: geometry is not part of this test.
    // The production simulation still builds its navigation map and advances
    // all of its real stateful subsystems.
    private sealed class OpenEnvironment : IEnemyMovementEnvironment
    {
        private static readonly Vector2I Cell = new(1, 1);

        public Vector2I ArcadePixelToLogicalCell(Vector2I arcadePixelPos) => Cell;

        public PlayfieldStepResult EvaluateArcadePixelStepWithGates(
            Vector2I arcadePixelPos, Vector2I direction, PlayfieldCollisionProfile collisionProfile) =>
            PlayfieldStepResult.AllowedStep(new MazeStepResult(true, Cell, Cell));

        public bool IsGateBlockingEnemyProbe(
            Vector2I arcadePixelPos, Vector2I direction, Vector2I probeLead) => false;
    }
}
