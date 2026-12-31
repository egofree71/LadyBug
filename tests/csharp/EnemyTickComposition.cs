using Godot;
using LadyBug.Gameplay.Enemies;

namespace LadyBug.Tests;

/// <summary>
/// Runs one enemy tick from the production subsystems, with the life clock and
/// chase timers supplied by the caller instead of being owned by EnemyMovementSimulation.
/// </summary>
/// <remarks>
/// A recording starts in the middle of a life, whereas the production simulation
/// only starts from its reset state. Composing the public subsystems avoids adding
/// a test-only state import to production code. EnemyMovementRulesTests verifies
/// that this composition is identical to EnemyMovementSimulation.
/// </remarks>
internal sealed class EnemyTickComposition(int level)
{
    // Each replayed sample has its own board, so the guidance is kept here.
    private EnemyNavigationGrid? _guidance;

    public EnemyBasePreferenceSystem BasePreferences { get; } = new(level);
    public EnemyChaseSystem Chase { get; } = new(level);
    public EnemySpeedSystem Speed { get; } = new();
    public EnemyFreeze Freeze { get; } = new();

    public void AdvanceOneTick(
        TestBoard board,
        MonsterEntity[] enemies,
        Vector2I playerPosition,
        Vector2I playerDirection,
        Func<bool> advanceLifeClock, // Updates chase timers, returns whether the second changed.
        Func<int> lifeSeconds)
    {
        Freeze.AdvanceOneTick(advanceLifeClock());
        board.RebuildNavigation();

        if (Freeze.IsActive)
        {
            BasePreferences.SkipOneTick();
        }
        else
        {
            BasePreferences.PrepareBasePreferredDirections(enemies, playerDirection);
            Chase.ApplyBfsOverride(enemies, _guidance ?? board.Navigation, board.Playfield.ArcadePixelToLogicalCell);
        }

        BuildGuidance(board, playerPosition);
        if (Freeze.IsActive)
            return;

        int subSteps = Speed.ComputeStepsForThisTick(level, lifeSeconds());
        var movement = new EnemyMovementAi(board.Playfield);

        foreach (MonsterEntity enemy in enemies.Where(enemy => enemy.MovementActive))
            for (int step = 0; step < subSteps; step++)
                movement.UpdateMonsterOnePixel(enemy, board.Navigation);
    }

    /// <summary>Builds the chase guidance read on the next tick.</summary>
    public void BuildGuidance(TestBoard board, Vector2I playerPosition)
    {
        board.Navigation.BuildBfsGuidanceFromPlayer(EnemyPlayfield.GetChaseTargetCell(playerPosition));
        _guidance = board.Navigation;
    }
}
