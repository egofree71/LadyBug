using Godot;
using LadyBug.Gameplay.Enemies;

public partial class Level
{
    // Advanced by the Level tick, after the player.
    private VegetableBonusRuntime? _vegetableBonusRuntime;

    /// <summary>
    /// Adds the runtime-only vegetable bonus system.
    /// </summary>
    public override void _EnterTree()
    {
        if (!Engine.IsEditorHint())
            CallDeferred(nameof(InstallVegetableBonusRuntimeNode));
    }

    /// <summary>
    /// Creates the vegetable runtime node once the normal Level scene is in the tree.
    /// </summary>
    private void InstallVegetableBonusRuntimeNode()
    {
        if (Engine.IsEditorHint() || GetNodeOrNull<VegetableBonusRuntime>("VegetableBonusRuntime") != null)
            return;

        VegetableBonusRuntime runtime = new()
        {
            Name = "VegetableBonusRuntime"
        };

        runtime.Initialize(this);
        AddChild(runtime);
        _vegetableBonusRuntime = runtime;

        // Render the vegetable above the enemy/maze layers but below the player.
        Node2D? playerNode = GetNodeOrNull<Node2D>("Player");
        if (playerNode != null)
            MoveChild(runtime, playerNode.GetIndex());
    }

    // Current level number used to select the vegetable frame and score.
    internal int VegetableSupport_LevelNumber => _levelNumber;

    // Current enemy runtime, queried by the vegetable system to inspect enemy slots.
    internal EnemyRuntime? VegetableSupport_EnemyRuntime => _enemyRuntime;

    // The arcade collects the vegetable when the player reaches the exact cell center.
    internal bool VegetableSupport_IsPlayerAtCellCenter(Vector2I cell) =>
        _player != null && _player.ArcadePixelPos == _coordinateSystem.LogicalCellToArcadePixel(cell);

    /// <summary>
    /// Pauses the whole game after the pickup, like the arcade.
    /// </summary>
    internal void VegetableSupport_StartPickupPause()
    {
        _pickupPopupState.StartVegetablePause();
    }

    /// <summary>
    /// Gets the scene-space position for the vegetable, aligned with the lair enemy visual anchor.
    /// </summary>
    internal Vector2 VegetableSupport_GetLairScenePosition()
    {
        Vector2 mazeSceneOrigin = _mazeSprite?.Position ?? Vector2.Zero;
        return _coordinateSystem.ArcadePixelToScenePosition(
            EnemyMovementTuning.LairArcadePixelPos + EnemyMovementTuning.SpriteRenderOffsetVerticalArcade,
            mazeSceneOrigin);
    }

    /// <summary>
    /// Returns true when the vegetable runtime should clear its local state.
    /// This is used for real board teardown / replacement states, not for the
    /// visible end-level freeze where the board should remain unchanged.
    /// </summary>
    internal bool VegetableSupport_ShouldResetBonusRuntime()
    {
        return _isGameOver || _isLevelTransitionScreenActive || _isPlayerDeathSequenceActive;
    }

    /// <summary>
    /// Plays the central vegetable pickup sound.
    /// </summary>
    internal void VegetableSupport_PlayPickupSound()
    {
        _soundPlayer?.PlayVegetablePickup();
    }

    /// <summary>
    /// Adds vegetable score immediately, without popup and without heart multiplier.
    /// </summary>
    internal void VegetableSupport_AddScore(int score)
    {
        if (score <= 0)
            return;

        _scoreState.AddPoints(score);
        _hud?.SetScore(_scoreState.Score);
    }
}
