using System;
using System.Collections.Generic;
using Godot;
using LadyBug.Gameplay.Collectibles;
using LadyBug.Gameplay.Enemies;

/// <summary>
/// Runtime-only vegetable bonus coordinator.
///
/// Installed through Level.VegetableBonus.cs and advanced by the Level tick. The freeze
/// itself belongs to the enemy simulation.
/// </summary>
public sealed partial class VegetableBonusRuntime : Node2D
{
    // Logical maze cell occupied by the central lair / vegetable pickup.
    private static readonly Vector2I LairLogicalCell = new(5, 5);

    // Owning Level. Used through small support methods exposed by Level.VegetableBonus.cs.
    private Level? _level;

    // Runtime visual node that shows/hides the current vegetable sprite.
    private VegetableBonusView? _view;

    // Tracks the transition from "not all enemies are out" to "all enemies are out".
    private bool _wasAllEnemiesInMaze;

    // Prevents the same vegetable from respawning until an enemy returns to the lair
    // and all four enemies leave the lair again.
    private bool _consumedDuringCurrentAllEnemiesOutCycle;

    // Local visibility flag used for pickup detection without querying the view node.
    private bool _isVisible;

    /// <summary>
    /// Initializes the runtime after the owning Level has entered the scene tree.
    /// </summary>
    public void Initialize(Level level)
    {
        _level = level ?? throw new ArgumentNullException(nameof(level));

        _view = new VegetableBonusView
        {
            Position = _level.VegetableSupport_GetLairScenePosition()
        };

        AddChild(_view);
        HideVegetable();
    }

    /// <summary>
    /// Clears the vegetable while the board is being replaced.
    /// </summary>
    public override void _Process(double delta)
    {
        if (_level?.VegetableSupport_ShouldResetBonusRuntime() == true)
            ResetRuntimeState();
    }

    /// <summary>
    /// Advances the vegetable by one gameplay tick, after the player has moved.
    /// </summary>
    /// <remarks>
    /// Called by the Level tick, so that no player position is skipped when one displayed
    /// frame runs several ticks.
    /// </remarks>
    public void AdvanceOneSimulationTick()
    {
        if (_level == null)
            return;

        UpdateSpawnState(AreAllEnemiesInMaze(), _level.VegetableSupport_LevelNumber);

        if (_isVisible && _level.VegetableSupport_IsPlayerAtCellCenter(LairLogicalCell))
            ConsumeVegetable();
    }

    /// <summary>
    /// Updates whether the vegetable should currently be visible.
    /// </summary>
    private void UpdateSpawnState(bool allEnemiesInMaze, int levelNumber)
    {
        if (!allEnemiesInMaze)
        {
            _wasAllEnemiesInMaze = false;
            _consumedDuringCurrentAllEnemiesOutCycle = false;
            HideVegetable();
            return;
        }

        if (!_wasAllEnemiesInMaze)
        {
            _wasAllEnemiesInMaze = true;
            _consumedDuringCurrentAllEnemiesOutCycle = false;
        }

        if (!_consumedDuringCurrentAllEnemiesOutCycle)
            ShowForLevel(levelNumber);
    }

    /// <summary>
    /// Consumes the visible vegetable: add score, hide it, and start enemy freeze.
    /// </summary>
    private void ConsumeVegetable()
    {
        if (_level == null)
            return;

        _consumedDuringCurrentAllEnemiesOutCycle = true;
        HideVegetable();

        _level.VegetableSupport_PlayPickupSound();

        int score = VegetableBonusCatalog.GetScore(_level.VegetableSupport_LevelNumber);
        _level.VegetableSupport_AddScore(score);

        _level.VegetableSupport_StartPickupPause();
        _level.VegetableSupport_EnemyRuntime?.StartVegetableFreeze();
    }

    /// <summary>
    /// Returns whether all four enemy slots are currently in the maze and fatal.
    /// MovementActive is deliberately ignored so the vegetable freeze does not look
    /// like an enemy returning to the lair.
    /// </summary>
    private bool AreAllEnemiesInMaze()
    {
        IReadOnlyList<MonsterEntity>? monsters = GetMonsters();

        if (monsters == null || monsters.Count == 0)
            return false;

        foreach (MonsterEntity monster in monsters)
        {
            if (monster.RuntimeState != MonsterRuntimeState.InMaze || !monster.CollisionActive)
                return false;
        }

        return true;
    }

    /// <summary>
    /// Gets the enemy slots of the current board, or null before it is created.
    /// </summary>
    private IReadOnlyList<MonsterEntity>? GetMonsters()
    {
        return _level?.VegetableSupport_EnemyRuntime?.Monsters;
    }

    /// <summary>
    /// Shows the correct vegetable for the current level.
    /// </summary>
    private void ShowForLevel(int levelNumber)
    {
        if (_view == null)
            return;

        _isVisible = true;
        _view.ShowForLevel(levelNumber);
    }

    /// <summary>
    /// Hides the vegetable and marks it as unavailable for pickup.
    /// </summary>
    private void HideVegetable()
    {
        _isVisible = false;
        _view?.HideVegetable();
    }

    /// <summary>
    /// Clears vegetable state during board teardown / replacement states.
    /// The end-level freeze only stops the Level tick, so the board keeps
    /// the exact visual state it had when the last progression collectible was consumed.
    /// </summary>
    private void ResetRuntimeState()
    {
        _wasAllEnemiesInMaze = false;
        _consumedDuringCurrentAllEnemiesOutCycle = false;
        HideVegetable();
    }
}
