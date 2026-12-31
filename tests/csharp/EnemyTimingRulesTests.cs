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
    [InlineData(2, 63, false, 256)]
    [InlineData(2, 64, false, 256 + 0x33)]  // 1.2, observed in MAME from second 72
    [InlineData(3, 32, false, 256 + 0x33)]
    [InlineData(4, 79, false, 256)]         // Level 4 starts slower than level 3.
    [InlineData(4, 80, false, 256 + 0x33)]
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

    // Seconds observed in MAME, as listed in the documentation. The first theoretical
    // windows are skipped because no enemy has left the lair yet.
    [Theory]
    [InlineData(2, new[] { 13, 21, 29 })]
    [InlineData(4, new[] { 11, 15, 19, 23 })]
    [InlineData(15, new[] { 5, 7, 9, 11 })]
    public void ChaseActivationSeconds(int level, int[] expectedSeconds)
    {
        var activations = RunChaseActivations(level, hard: false, expectedSeconds[^1]);

        Assert.Equal(expectedSeconds, activations.Select(activation => activation.Second));
        Assert.Equal(Enumerable.Range(0, expectedSeconds.Length), activations.Select(activation => activation.Slot));
    }

    [Theory]
    [InlineData(false, new[] { 4, 4, 5, 5 })]
    [InlineData(true, new[] { 12, 13, 14, 15 })]
    public void ChaseDurationGrowsWithLifeTime(bool hard, int[] expectedDurations)
    {
        var activations = RunChaseActivations(level: 1, hard, lastSecond: 45);

        Assert.Equal(new[] { 21, 29, 37, 45 }, activations.Select(activation => activation.Second));
        Assert.Equal(expectedDurations, activations.Select(activation => activation.Duration));
    }

    /// <summary>
    /// Running chases were seen counting down during a freeze. A window that opens during
    /// one was never recorded: it is skipped here because of the arcade routine order.
    /// </summary>
    [Fact]
    public void AFreezeLetsChasesExpireAndSkipsNewOnes()
    {
        var life = new LifeClocks(level: 15);
        while (life.Enemies.Count(enemy => enemy.ChaseTimer > 0) < 2)
            life.AdvanceOneTick();

        int[] before = life.Enemies.Select(enemy => enemy.ChaseTimer).ToArray();
        for (int tick = 0; tick < 2 * 60; tick++)
            life.Chase.AdvanceOneTick(life.Enemies, enemiesFrozen: true);

        Assert.Equal(before.Select(timer => Math.Max(0, timer - 2)), life.Enemies.Select(enemy => enemy.ChaseTimer));
    }

    /// <summary>
    /// Not observed yet: with four enemies out, the killed one takes the empty lair.
    /// </summary>
    [Fact]
    public void AKilledEnemyTakesTheLairOnlyWhenItIsEmpty()
    {
        MonsterEntity[] enemies = Enumerable.Range(0, 4).Select(slot => new MonsterEntity(slot)).ToArray();
        var lair = new EnemyLair(enemies);
        lair.Reset();

        Assert.True(lair.TryReleaseEnemy());
        lair.HandleEnemyKilled(enemies[0]);
        Assert.Same(enemies[1], lair.WaitingEnemy);

        for (int i = 0; i < 4; i++)
            Assert.True(lair.TryReleaseEnemy());
        Assert.Null(lair.WaitingEnemy);
        Assert.False(lair.TryReleaseEnemy());

        lair.HandleEnemyKilled(enemies[2]);
        Assert.Same(enemies[2], lair.WaitingEnemy);
        Assert.Equal(EnemyMovementTuning.LairArcadePixelPos, enemies[2].ArcadePixelPos);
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

    private static List<(int Second, int Slot, int Duration)> RunChaseActivations(
        int level, bool hard, int lastSecond)
    {
        var life = new LifeClocks(level, hard);
        List<(int, int, int)> activations = new();

        while (life.Chase.LifeSecondsCapped <= lastSecond)
        {
            int[] before = life.Enemies.Select(enemy => enemy.ChaseTimer).ToArray();
            life.AdvanceOneTick();
            activations.AddRange(life.Enemies
                .Where(enemy => enemy.ChaseTimer > before[enemy.Id])
                .Select(enemy => (life.Chase.LifeSecondsCapped, enemy.Id, enemy.ChaseTimer)));
        }

        return activations;
    }
}
