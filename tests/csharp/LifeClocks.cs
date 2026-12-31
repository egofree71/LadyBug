using LadyBug.Gameplay.Enemies;

namespace LadyBug.Tests;

/// <summary>
/// Runs the production border timer, lair and chase timing together from the start
/// of a life, in the order used by Level.
/// </summary>
internal sealed class LifeClocks
{
    // Tiles built by MazeBorderTimerView around the 11x11 maze.
    private const int BorderTileCount = 92;

    private readonly EnemyReleaseBorderTimer _border;

    public LifeClocks(int level, bool useHardChaseTable = false)
    {
        _border = new EnemyReleaseBorderTimer(
            BorderTileCount, EnemyReleaseBorderTimer.GetTicksPerTileForLevel(level));
        Enemies = Enumerable.Range(0, 4).Select(slot => new MonsterEntity(slot)).ToArray();
        Lair = new EnemyLair(Enemies);
        Lair.Reset();
        Chase = new EnemyChaseSystem(level, useHardChaseTable);
    }

    public MonsterEntity[] Enemies { get; }
    public EnemyLair Lair { get; }
    public EnemyChaseSystem Chase { get; }

    /// <summary>Number of ticks since the life started.</summary>
    public int Tick { get; private set; }

    public void AdvanceOneTick()
    {
        Tick++;
        if (_border.AdvanceOneTick().ShouldReleaseEnemy)
            Lair.TryReleaseEnemy();
        Chase.AdvanceOneTick(Enemies);
    }
}
