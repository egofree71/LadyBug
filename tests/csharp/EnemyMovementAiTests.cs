using System.Text.Json;
using Godot;
using LadyBug.Gameplay;
using LadyBug.Gameplay.Enemies;
using LadyBug.Gameplay.Maze;
using Xunit;

namespace LadyBug.Tests;

public sealed class EnemyMovementAiTests
{
    [Fact]
    public void OpenMovementMatchesExpectedPositionSequence()
    {
        // This file describes a synthetic, unobstructed environment.
        // The expected data is only read for assertions.
        string path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "open-movement.json");
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
        JsonElement fixture = document.RootElement;
        JsonElement initial = fixture.GetProperty("initial");
        var enemy = CreateEnemy(ReadPosition(initial), ReadDirection(initial), active: true);
        var ai = new EnemyMovementAi(new ControlledEnvironment());
        var navigation = CreateNavigation();

        int stepIndex = 0;
        foreach (JsonElement step in fixture.GetProperty("steps").EnumerateArray())
        {
            ai.UpdateMonsterOnePixel(enemy, navigation);
            JsonElement expected = step.GetProperty("expected");
            Vector2I expectedPosition = ReadPosition(expected);
            MonsterDir expectedDirection = ReadDirection(expected);

            Assert.True(enemy.ArcadePixelPos == expectedPosition,
                $"Step {stepIndex}: expected {expectedPosition}, got {enemy.ArcadePixelPos}");
            Assert.Equal(expectedDirection, enemy.Direction);
            stepIndex++;
        }

        Assert.True(stepIndex > 0, "The fixture must include at least one step.");
    }

    [Fact]
    public void InactiveEnemyDoesNotMove()
    {
        var position = new Vector2I(20, 30);
        var enemy = CreateEnemy(position, MonsterDir.Right, active: false);
        var ai = new EnemyMovementAi(new ControlledEnvironment());
        var navigation = CreateNavigation();

        for (int i = 0; i < 5; i++)
        {
            var result = ai.UpdateMonsterOnePixel(enemy, navigation);
            Assert.False(result.Moved);
            Assert.Equal(position, enemy.ArcadePixelPos);
            Assert.Equal(MonsterDir.Right, enemy.Direction);
        }
    }

    [Fact]
    public void BlockedDecisionDoesNotMoveThroughAnObstacle()
    {
        // Use the existing component's public decision-center configuration;
        // the playfield and obstacle response are synthetic, not a game map.
        var position = new Vector2I(EnemyMovementTuning.DecisionCenterXLowNibble,
                                    EnemyMovementTuning.DecisionCenterYLowNibble);
        Assert.True(EnemyMovementTuning.IsDecisionCenter(position));
        var enemy = CreateEnemy(position, MonsterDir.Right, active: true);
        var ai = new EnemyMovementAi(new ControlledEnvironment(allowStep: false));

        var result = ai.UpdateMonsterOnePixel(enemy, CreateNavigation());

        Assert.False(result.Moved);
        Assert.Equal(position, enemy.ArcadePixelPos);
    }

    private static MonsterEntity CreateEnemy(Vector2I position, MonsterDir direction, bool active) =>
        new MonsterEntity(0)
        {
            ArcadePixelPos = position,
            Direction = direction,
            PreferredDirection = direction,
            MovementActive = active,
            CollisionActive = active
        };

    private static EnemyNavigationGrid CreateNavigation()
    {
        var navigation = new EnemyNavigationGrid(1, 1);
        navigation.GetCell(Vector2I.Zero).AllowedDirections =
            MonsterDir.Left | MonsterDir.Right | MonsterDir.Up | MonsterDir.Down;
        return navigation;
    }

    private static Vector2I ReadPosition(JsonElement element) =>
        new(element.GetProperty("x").GetInt32(), element.GetProperty("y").GetInt32());

    private static MonsterDir ReadDirection(JsonElement element) =>
        Enum.Parse<MonsterDir>(element.GetProperty("direction").GetString()!);

    /// <summary>
    /// Minimal controlled environment: one logical cell, no gate contact,
    /// and a configurable step response. It does not implement any maze rules.
    /// </summary>
    private sealed class ControlledEnvironment(bool allowStep = true) : IEnemyMovementEnvironment
    {
        public Vector2I ArcadePixelToLogicalCell(Vector2I arcadePixelPos) => Vector2I.Zero;

        public PlayfieldStepResult EvaluateArcadePixelStepWithGates(
            Vector2I arcadePixelPos,
            Vector2I direction,
            PlayfieldCollisionProfile collisionProfile)
        {
            var step = new MazeStepResult(allowStep, Vector2I.Zero, Vector2I.Zero);
            return PlayfieldStepResult.FromMazeStep(step);
        }

        public bool IsGateBlockingEnemyProbe(
            Vector2I arcadePixelPos,
            Vector2I direction,
            Vector2I probeLead) => false;
    }
}
