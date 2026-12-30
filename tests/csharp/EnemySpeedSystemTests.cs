using LadyBug.Gameplay.Enemies;
using Xunit;

namespace LadyBug.Tests;

[Collection("Enemy simulation")]
public sealed class EnemySpeedSystemTests
{
    [Theory]
    [InlineData(1, false)]
    [InlineData(6, false)]
    [InlineData(6, true)]
    public void ResetRestoresFreshInstanceBehavior(int level, bool hardDifficulty)
    {
        bool previousDifficulty = EnemySpeedSystem.UseHardSpeedTable;
        try
        {
            EnemySpeedSystem.UseHardSpeedTable = hardDifficulty;
            var speed = new EnemySpeedSystem();

            // Exercise the stateful accumulator before resetting it.
            Advance(speed, level, 18, 137);
            speed.Reset();

            int[] expected = Advance(new EnemySpeedSystem(), level, 18, 256);
            int[] actual = Advance(speed, level, 18, 256);

            Assert.Equal(expected, actual);
            Assert.All(actual, steps => Assert.True(steps >= 0));
        }
        finally
        {
            EnemySpeedSystem.UseHardSpeedTable = previousDifficulty;
        }
    }

    [Fact]
    public void IndependentInstancesDoNotShareAccumulatorState()
    {
        bool previousDifficulty = EnemySpeedSystem.UseHardSpeedTable;
        try
        {
            EnemySpeedSystem.UseHardSpeedTable = false;
            const int level = 6;
            const int seconds = 18;
            int[] expected = Advance(new EnemySpeedSystem(), level, seconds, 256);
            var first = new EnemySpeedSystem();
            var second = new EnemySpeedSystem();
            var actual = new int[expected.Length];

            // Interleave unequal numbers of updates on two independent instances.
            for (int i = 0; i < actual.Length; i++)
            {
                second.ComputeStepsForThisTick(level, seconds);
                second.ComputeStepsForThisTick(level, seconds);
                actual[i] = first.ComputeStepsForThisTick(level, seconds);
            }

            Assert.Equal(expected, actual);
        }
        finally
        {
            EnemySpeedSystem.UseHardSpeedTable = previousDifficulty;
        }
    }

    private static int[] Advance(EnemySpeedSystem speed, int level, int seconds, int count)
    {
        var result = new int[count];
        for (int i = 0; i < result.Length; i++)
            result[i] = speed.ComputeStepsForThisTick(level, seconds);
        return result;
    }
}
