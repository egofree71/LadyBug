using Godot;
using LadyBug.Gameplay.Enemies;

namespace LadyBug.Tests;

/// <summary>
/// Runs one enemy tick from the production subsystems, with chase timing supplied
/// by the caller instead of being owned by EnemyMovementSimulation.
/// </summary>
/// <remarks>
/// A recording starts in the middle of a life, whereas the production simulation
/// only starts from its reset state. Composing the public subsystems avoids adding
/// a test-only state import to production code. EnemyMovementRulesTests verifies
/// that this composition is identical to EnemyMovementSimulation.
/// </remarks>
internal sealed class EnemyTickComposition(int level)
{
    public EnemyBasePreferenceSystem BasePreferences { get; } = new(level);
    public EnemyChaseSystem Chase { get; } = new(level);
    private readonly EnemySpeedSystem _speed = new();

    public void AdvanceOneTick(
        TestBoard board,
        MonsterEntity[] enemies,
        Vector2I playerPosition,
        Vector2I playerDirection,
        Action updateChaseTimers,
        Func<int> lifeSeconds)
    {
        board.RebuildNavigation();
        board.Navigation.BuildBfsGuidanceFromPlayer(board.Playfield.ArcadePixelToLogicalCell(playerPosition));

        BasePreferences.PrepareBasePreferredDirections(enemies, playerDirection);
        updateChaseTimers();
        Chase.ApplyBfsOverride(enemies, board.Navigation, board.Playfield.ArcadePixelToLogicalCell);

        int subSteps = _speed.ComputeStepsForThisTick(level, lifeSeconds());
        var movement = new EnemyMovementAi(board.Playfield);

        foreach (MonsterEntity enemy in enemies.Where(enemy => enemy.MovementActive))
            for (int step = 0; step < subSteps; step++)
                movement.UpdateMonsterOnePixel(enemy, board.Navigation);
    }
}
