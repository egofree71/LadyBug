using LadyBug.Gameplay.Enemies;
using Xunit;

namespace LadyBug.Tests;

public sealed class EnemyReleaseBorderTimerTests
{
    [Fact]
    public void CountdownWaitsForConfiguredPeriod()
    {
        // Synthetic timer parameters; independent of a particular game level.
        var timer = new EnemyReleaseBorderTimer(tileCount: 7, ticksPerTile: 4);

        for (int tick = 1; tick < 4; tick++)
        {
            var step = timer.AdvanceOneTick();
            Assert.False(step.VisualChanged);
            Assert.False(step.ShouldReleaseEnemy);
            Assert.Equal(0, step.Progress);
            Assert.Equal(4 - tick, step.TicksRemaining);
        }

        var changed = timer.AdvanceOneTick();
        Assert.True(changed.VisualChanged);
        Assert.False(changed.ShouldReleaseEnemy);
        Assert.Equal(1, changed.Progress);
        Assert.Equal(4, changed.TicksRemaining);
    }

    [Fact]
    public void ResetRestoresFreshInstanceBehavior()
    {
        var timer = new EnemyReleaseBorderTimer(tileCount: 7, ticksPerTile: 4);

        // Exercise more than one configured phase before resetting.
        for (int i = 0; i < 37; i++)
            timer.AdvanceOneTick();
        timer.Reset();

        Assert.Equal(0, timer.Progress);
        Assert.Equal(timer.TicksPerTile, timer.TicksRemaining);

        var fresh = new EnemyReleaseBorderTimer(tileCount: 7, ticksPerTile: 4);
        for (int i = 0; i < 78; i++)
            Assert.Equal(fresh.AdvanceOneTick(), timer.AdvanceOneTick());
    }

    [Fact]
    public void EmptyTimerDoesNotProduceReleaseEvents()
    {
        var timer = new EnemyReleaseBorderTimer(tileCount: 0, ticksPerTile: 4);
        for (int i = 0; i < 20; i++)
        {
            var step = timer.AdvanceOneTick();
            Assert.False(step.VisualChanged);
            Assert.False(step.ShouldReleaseEnemy);
            Assert.Equal(0, step.Progress);
        }
    }
}
