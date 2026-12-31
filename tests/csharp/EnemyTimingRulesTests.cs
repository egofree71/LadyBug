using Godot;
using LadyBug.Gameplay.Enemies;
using LadyBug.Tests.Mame;
using Xunit;

namespace LadyBug.Tests;

/// <summary>
/// Speed, chase and preference timing documented in doc/enemy_movement.md, for
/// the levels that the current MAME recordings do not cover.
/// </summary>
public sealed class EnemyTimingRulesTests
{
    [Theory]
    [InlineData(1, 0, false, 256)]          // 1.0 pixel per tick
    [InlineData(6, 48, false, 256 + 0x33)]  // 1.2
    [InlineData(16, 0, false, 256 + 0x80)]  // 1.5
    [InlineData(20, 0, false, 256 + 0xCC)]  // 1.8
    [InlineData(20, 0, true, 512)]          // 2.0, hard table only
    public void SpeedOver256Ticks(int level, int lifeSeconds, bool hard, int expectedPixels)
    {
        var speed = new EnemySpeedSystem(hard);
        int[] steps = Enumerable.Range(0, 256)
            .Select(_ => speed.ComputeStepsForThisTick(level, lifeSeconds)).ToArray();

        Assert.Equal(expectedPixels, steps.Sum());
        Assert.InRange(steps.Max() - steps.Min(), 0, 1);
    }

    // Activation seconds validated by MAME traces, as listed in the documentation.
    [Theory]
    [InlineData(2, new[] { 13, 21, 29 })]
    [InlineData(4, new[] { 11, 15, 19, 23 })]
    [InlineData(15, new[] { 5, 7, 9, 11 })]
    public void ChaseActivationSeconds(int level, int[] expectedSeconds)
    {
        var chase = new EnemyChaseSystem(level);
        // Slots still waiting in the lair (inactive) are armed too.
        MonsterEntity[] enemies = Enumerable.Range(0, 4).Select(slot => new MonsterEntity(slot)).ToArray();
        List<int> seconds = new(), slots = new();

        while (chase.LifeSecondsCapped < expectedSeconds[^1])
        {
            AdvanceOneSecond(chase, enemies);
            MonsterEntity? armed = enemies.SingleOrDefault(enemy => enemy.ChaseTimer > 0);
            if (armed == null || chase.LifeSecondsCapped < expectedSeconds[0])
            {
                ClearTimers(enemies);
                continue;
            }

            seconds.Add(chase.LifeSecondsCapped);
            slots.Add(armed.Id);
            ClearTimers(enemies);
        }

        Assert.Equal(expectedSeconds, seconds);
        Assert.Equal(slots.Select((_, i) => (slots[0] + i) % 4), slots); // Round robin.
    }

    [Theory]
    [InlineData(false, 21, 4)]
    [InlineData(false, 37, 5)] // Also observed in recording 20261230_221904_002.
    [InlineData(true, 21, 12)]
    [InlineData(true, 37, 14)]
    public void ChaseDurationGrowsWithLifeTime(bool hard, int second, int expectedDuration)
    {
        var chase = new EnemyChaseSystem(levelNumber: 1, hard);
        MonsterEntity[] enemies = Enumerable.Range(0, 4).Select(slot => new MonsterEntity(slot)).ToArray();

        while (chase.LifeSecondsCapped < second)
        {
            ClearTimers(enemies);
            AdvanceOneSecond(chase, enemies);
        }

        Assert.Equal(expectedDuration, enemies.Max(enemy => enemy.ChaseTimer));
        AdvanceOneSecond(chase, enemies);
        Assert.Equal(expectedDuration - 1, enemies.Max(enemy => enemy.ChaseTimer));
    }

    // 61B9 starts at B3; preferences follow the player down to 90 (odd levels) or 24 (even).
    [Theory]
    [InlineData(1, 0xB3 - 0x90 + 1)]
    [InlineData(2, 0xB3 - 0x24 + 1)]
    public void PreferencesFollowThePlayerUntilTheLevelThreshold(int level, int deterministicTicks)
    {
        var preferences = new EnemyBasePreferenceSystem(level);
        MonsterEntity[] enemies = CreateActiveEnemies();
        MonsterDir[] expected = { MonsterDir.Up, MonsterDir.Right, MonsterDir.Down, MonsterDir.Left };

        bool[] follows = Enumerable.Range(0, deterministicTicks + 32).Select(_ =>
        {
            preferences.PrepareBasePreferredDirections(enemies, Vector2I.Left);
            return enemies.Select(enemy => enemy.PreferredDirection).SequenceEqual(expected);
        }).ToArray();

        Assert.All(follows[..deterministicTicks], Assert.True);
        Assert.Contains(false, follows[deterministicTicks..]);
    }

    // Raw arcade values, as listed in the documentation.
    [Theory]
    [InlineData(0x01, new[] { 0x08, 0x04, 0x02, 0x01 })]
    [InlineData(0x02, new[] { 0x01, 0x08, 0x04, 0x02 })]
    [InlineData(0x04, new[] { 0x02, 0x01, 0x08, 0x04 })]
    [InlineData(0x08, new[] { 0x04, 0x02, 0x01, 0x08 })]
    public void PreferencesRotateFromThePlayerDirection(int rawPlayer, int[] rawPreferences)
    {
        MonsterEntity[] enemies = CreateActiveEnemies();

        new EnemyBasePreferenceSystem(1).PrepareBasePreferredDirections(
            enemies, ArcadeFrame.Directions(rawPlayer).ToVector());

        Assert.Equal(rawPreferences.Select(ArcadeFrame.Directions),
            enemies.Select(enemy => enemy.PreferredDirection));
    }

    private static MonsterEntity[] CreateActiveEnemies() => Enumerable.Range(0, 4)
        .Select(slot => new MonsterEntity(slot) { MovementActive = true }).ToArray();

    private static void AdvanceOneSecond(EnemyChaseSystem chase, MonsterEntity[] enemies)
    {
        for (int second = chase.LifeSecondsCapped; chase.LifeSecondsCapped == second;)
            chase.AdvanceOneTick(enemies);
    }

    private static void ClearTimers(MonsterEntity[] enemies)
    {
        foreach (MonsterEntity enemy in enemies)
            enemy.ChaseTimer = 0;
    }
}
