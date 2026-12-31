using System;
using System.Collections.Generic;

namespace LadyBug.Gameplay.Enemies;

/// <summary>
/// Decides which enemy slot waits in the central lair and which one leaves it.
/// </summary>
/// <remarks>
/// Scene-independent. The arcade keeps at most one waiting enemy: it is chosen when
/// the previous one leaves, as the first free slot. An enemy killed in the maze stays
/// out of play until then and never replaces the enemy that is already waiting.
/// </remarks>
public sealed class EnemyLair
{
    private readonly IReadOnlyList<MonsterEntity> _monsters;

    /// <summary>
    /// Creates the lair rules for the given enemy slots.
    /// </summary>
    /// <param name="monsters">Enemy slots owned by the enemy runtime.</param>
    public EnemyLair(IReadOnlyList<MonsterEntity> monsters)
    {
        _monsters = monsters ?? throw new ArgumentNullException(nameof(monsters));
    }

    /// <summary>
    /// Gets the enemy currently waiting in the lair, if any.
    /// </summary>
    public MonsterEntity? WaitingEnemy => FindFirst(MonsterRuntimeState.WaitingInLair);

    /// <summary>
    /// Clears every slot and prepares the first enemy, as at the start of a life.
    /// </summary>
    public void Reset()
    {
        foreach (MonsterEntity monster in _monsters)
        {
            RemoveFromPlay(monster);
            monster.ChaseTimer = 0;
        }

        PrepareNextEnemy();
    }

    /// <summary>
    /// Sends the waiting enemy into the maze and prepares the next free slot.
    /// </summary>
    /// <returns><see langword="true"/> when one enemy left the lair.</returns>
    public bool TryReleaseEnemy()
    {
        MonsterEntity? monster = WaitingEnemy;

        if (monster == null)
            return false;

        monster.RuntimeState = MonsterRuntimeState.InMaze;
        monster.MovementActive = true;
        monster.CollisionActive = true;

        PrepareNextEnemy();
        return true;
    }

    /// <summary>
    /// Removes a killed enemy from the maze.
    /// </summary>
    /// <remarks>
    /// Its chase timer keeps running, like in the arcade. When the lair is empty
    /// because all four enemies were out, the killed enemy takes the place at once.
    /// </remarks>
    public void HandleEnemyKilled(MonsterEntity monster)
    {
        RemoveFromPlay(monster);

        if (WaitingEnemy == null)
            PrepareNextEnemy();
    }

    private void PrepareNextEnemy()
    {
        MonsterEntity? monster = FindFirst(MonsterRuntimeState.EmptyOrDead);

        if (monster == null)
            return;

        monster.ArcadePixelPos = EnemyMovementTuning.LairArcadePixelPos;
        monster.Direction = MonsterDir.Up;
        monster.PreferredDirection = MonsterDir.Up;
        monster.RuntimeState = MonsterRuntimeState.WaitingInLair;
    }

    private MonsterEntity? FindFirst(MonsterRuntimeState state)
    {
        foreach (MonsterEntity monster in _monsters)
        {
            if (monster.RuntimeState == state)
                return monster;
        }

        return null;
    }

    private static void RemoveFromPlay(MonsterEntity monster)
    {
        monster.RuntimeState = MonsterRuntimeState.EmptyOrDead;
        monster.MovementActive = false;
        monster.CollisionActive = false;
    }
}
