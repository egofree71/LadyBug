using System;
using Godot;
using LadyBug.Audio;
using LadyBug.Actors;
using LadyBug.Gameplay;
using LadyBug.Gameplay.Collectibles;
using LadyBug.Gameplay.Gates;
using LadyBug.Gameplay.Maze;
using LadyBug.Gameplay.Enemies;
using LadyBug.Gameplay.Player;
using LadyBug.Gameplay.Scoring;

/// <summary>
/// Represents one playable level of the game.
/// </summary>
/// <remarks>
/// <para>
/// The level coordinates the board-specific runtime systems: logical maze loading,
/// rotating-gate state, collectible state, playfield collision evaluation, player
/// initialization, and the minimal gameplay HUD.
/// </para>
/// <para>
/// Specialized work is delegated to smaller runtime classes. Coordinate conversion is
/// handled by <see cref="LevelCoordinateSystem"/>, rotating gates by
/// <see cref="LevelGateRuntime"/>, collectibles by <see cref="CollectibleFieldRuntime"/>,
/// and movement blocking by <see cref="PlayfieldCollisionResolver"/>.
/// </para>
/// <para>
/// Gameplay actors use arcade-pixel positions and logical cells. Visual placement is
/// converted at the level boundary so gameplay rules stay independent from scene-space
/// rendering details.
/// </para>
/// </remarks>
[Tool]
public partial class Level : Node2D, IEnemyMovementEnvironment
{
    [Export(PropertyHint.Range, "1,999,1")]
    private int _levelNumber = 1;

    // Godot RNG used by the start-of-level collectible spawn planner.
    private readonly RandomNumberGenerator _rng = new();

    // Score state currently owned by the level prototype.
    // Later this can move to a broader game/session state if score must persist across scenes.
    private readonly ScoreState _scoreState = new();

    // Global color cycle used by hearts and letters.
    private readonly CollectibleColorCycle _collectibleColorCycle = new();

    // Multiplier unlocked by collecting blue hearts.
    // This is level-scoped: SPECIAL / EXTRA progress carries between levels,
    // but blue-heart score multipliers must return to x1 when a new PART starts.
    private readonly HeartMultiplierState _heartMultiplierState = new();

    // Progress through the SPECIAL and EXTRA words.
    private readonly WordProgressState _wordProgressState = new();

    // Short heart / letter pickup popup state. While active, normal gameplay is frozen.
    private readonly CollectiblePickupPopupState _pickupPopupState = new();

    // Current prototype life state. Later this can move to a broader game/session state.
    private readonly PlayerLifeState _lifeState = new();

    // True while the player death animation is running.
    private bool _isPlayerDeathSequenceActive;

    // Minimal game-over guard until proper screen flow exists.
    private bool _isGameOver;

    // True while the board is frozen after the last progression collectible was consumed,
    // before the PART transition screen becomes visible.
    private bool _isEndLevelFreezeActive;

    // Remaining fixed ticks for the post-clear frozen-board pause.
    private int _endLevelFreezeTicksRemaining;

    // True while the simple between-level part screen is visible.
    private bool _isLevelTransitionScreenActive;

    // Queues the next level until the current pickup popup has finished.
    private bool _isNextLevelQueuedAfterPopup;

    // Next visible level number that should start after the transition screen.
    private int _queuedNextLevelNumber;

    // Remaining fixed ticks while the transition screen stays visible.
    private int _levelTransitionTicksRemaining;

    // True while the rightmost HUD life icon is travelling into the player start
    // position. Normal board simulation is frozen until this short sequence ends.
    private bool _isPlayerEntryAnimationActive;

    // True only for transitions that must spawn a fresh playable life from the HUD.
    // This happens when a new game starts from the title screen, but not when the
    // player clears a board and continues to the next part with the same active life.
    private bool _shouldPlayPlayerEntryAnimationAfterTransition;

    // True only while the pre-game PART screen is visible before level 1.
    // MAME shows all available lives there, unlike later PART screens where the
    // active life is already considered to be carried forward to the next maze.
    private bool _isInitialLevelTransitionScreen;

    // Duration of the frozen-board pause after a board clear.
    // This is intentionally 120 fixed ticks: roughly 2 seconds at the arcade-like
    // 60 Hz simulation cadence. The end-level sound starts at the beginning of this
    // same pause, so the audible jingle is included in the 2-second freeze.
    private const int EndLevelFreezeDurationTicks = 120;

    // Duration of the temporary between-level PART screen.
    private const int LevelTransitionDurationTicks = 120;

    // Remake-equivalent reward for completing SPECIAL. The arcade awards a free game;
    // this web version has no credit flow, so SPECIAL grants three extra lives instead.
    private const int SpecialCompletionExtraLives = 3;

    // Data files loaded when the runtime level starts.
    private const string MazeJsonPath = "res://data/maze.json";
    private const string CollectiblesJsonPath = "res://data/collectibles_layout.json";

    // --- Coordinate System --------------------------------------------------

    private const int CellSizeArcade = 16;
    private const int RenderScale = 4;
    private static readonly Vector2I GameplayAnchorArcade = new(8, 7);

    // Central conversion helper between logical cells, arcade pixels, and Godot scene space.
    private readonly LevelCoordinateSystem _coordinateSystem =
        new(CellSizeArcade, RenderScale, GameplayAnchorArcade);

    // --- Scene References ---------------------------------------------------

    // Maze background sprite; its scene position is used as the playfield origin.
    private Sprite2D? _mazeSprite;

    // Parent node containing the editor-authored rotating gate views.
    private Node2D? _gatesRoot;

    // Parent node used by CollectibleFieldRuntime to spawn collectible views.
    private Node2D? _collectiblesRoot;

    // Runtime parent used for enemy views. It is created automatically when the
    // scene does not already contain an Enemies node, so Level.tscn does not need
    // to be edited manually for this first enemy package.
    private Node2D? _enemiesRoot;

    // Optional visual/runtime maze-border timer. It is advanced only from the
    // Level-owned fixed gameplay tick, never from its own _Process callback.
    private MazeBorderTimerView? _mazeBorderTimer;

    // Runtime helper that owns the short global gameplay sound effects.
    private PickupSoundPlayer? _soundPlayer;

    // Runtime player controller owned by this level.
    private PlayerController? _player;

    // Optional HUD node. It currently displays score, lives, word progress, and multipliers.
    private Hud? _hud;

    // Runtime popup view displayed when collecting hearts and letters.
    private CollectiblePickupPopupView? _pickupPopupView;

    // Runtime-only between-level overlay shown before starting the next part.
    private LevelTransitionOverlay? _levelTransitionOverlay;

    // --- Runtime State ------------------------------------------------------

    // Static logical maze loaded from maze.json.
    private MazeGrid _mazeGrid = null!;

    // Runtime owner for rotating gate state and gate view synchronization.
    private LevelGateRuntime _gateRuntime = null!;

    // Runtime lookup and view owner for flowers, hearts, letters, and skulls.
    private CollectibleFieldRuntime _collectibleField = null!;

    // Movement collision facade combining the static maze and dynamic rotating gates.
    private PlayfieldCollisionResolver _playfieldCollisionResolver = null!;

    // Runtime enemy system. It owns the four enemy slots, their views, navigation,
    // release from the center area, chase timers, and player-collision checks.
    private EnemyRuntime? _enemyRuntime;

    // Accumulates frame time for the level-owned fixed simulation tick.
    private double _simulationAccumulator = 0.0;

    // --- Exported Properties ------------------------------------------------

    // Backing field for the exported player start cell.
    private Vector2I _playerStartCell = Vector2I.Zero;

    /// <summary>
    /// Enables gameplay-only function-key shortcuts while this Level scene is active.
    /// </summary>
    /// <remarks>
    /// This is intentionally disabled by default so development shortcuts such as
    /// F1 level advance and F12 screenshot capture cannot be triggered accidentally.
    /// Enable it on the Level root node in the Godot inspector when debug testing
    /// those shortcuts.
    /// </remarks>
    [Export]
    public bool EnableFunctionKeyDebugShortcuts { get; set; } = false;

    /// <summary>
    /// Gets or sets the logical start cell used to place the player.
    /// </summary>
    /// <remarks>
    /// In the editor, changing this value immediately updates the previewed player
    /// instance position.
    /// </remarks>
    [Export]
    public Vector2I PlayerStartCell
    {
        get => _playerStartCell;
        set
        {
            if (_playerStartCell == value)
                return;

            _playerStartCell = value;
            UpdatePlayerPositionFromLogicalCell();
        }
    }

    /// <summary>
    /// Gets the runtime logical maze used by gameplay actors.
    /// </summary>
    public MazeGrid MazeGrid => _mazeGrid;

    /// <summary>
    /// Gets the runtime rotating-gate system used by the active level.
    /// </summary>
    public GateSystem GateSystem => _gateRuntime.GateSystem;

    // --- Lifecycle ----------------------------------------------------------

    /// <summary>
    /// Initializes editor previews or builds the full runtime board.
    /// </summary>
    public override void _Ready()
    {
        _mazeSprite = GetNodeOrNull<Sprite2D>("Maze");
        _gatesRoot = GetNodeOrNull<Node2D>("Gates");
        _collectiblesRoot = GetNodeOrNull<Node2D>("Collectibles");
        _enemiesRoot = GetNodeOrNull<Node2D>("Enemies");
        _mazeBorderTimer = GetNodeOrNull<MazeBorderTimerView>("MazeBorderTimer");

        if (_gatesRoot == null)
        {
            GD.PushError("Level is missing required child node: Gates");
            return;
        }

        _gateRuntime = new LevelGateRuntime(_gatesRoot);
        _gateRuntime.RefreshPlacedGateViewsFromDefinitions();

        if (Engine.IsEditorHint())
        {
            UpdatePlayerPositionFromLogicalCell();
            return;
        }

        if (_collectiblesRoot == null)
        {
            GD.PushError("Level is missing required child node: Collectibles");
            return;
        }

        InitializeRuntimeSystems();
        InitializeGameplaySoundPlayer();
        InitializeHud();
        InitializePlayer();
        EnsureLevelTransitionOverlay();
    }

    /// <summary>
    /// Owns the fixed gameplay tick for board-level systems and the player.
    /// </summary>
    /// <param name="delta">Frame delta time in seconds.</param>
    public override void _Process(double delta)
    {
        if (Engine.IsEditorHint() || _player == null)
            return;

        _simulationAccumulator += delta;

        bool ranSimulationTick = false;
        while (_simulationAccumulator >= PlayerMovementTuning.TickDuration)
        {
            _simulationAccumulator -= PlayerMovementTuning.TickDuration;
            RunOneSimulationTick();
            ranSimulationTick = true;
        }

        if (ranSimulationTick)
        {
            _enemyRuntime?.SynchronizeViewsFromEntities();
            _player.SynchronizeSceneFromGameplay();
        }
    }


    /// <summary>
    /// Starts the normal transition flow for the next level from the gameplay debug shortcuts.
    /// </summary>
    /// <remarks>
    /// F1 is handled centrally by <c>LevelDebugShortcuts</c>. This method keeps the
    /// actual next-level transition logic inside Level, where the board state lives.
    /// The transition screen is used instead of instantly rebuilding the board, so the
    /// shortcut remains useful for validating the intermission flow.
    /// </remarks>
    public void DebugAdvanceToNextLevel()
    {
        if (_isGameOver ||
            _isPlayerDeathSequenceActive ||
            _isPlayerEntryAnimationActive ||
            _isEndLevelFreezeActive ||
            _isLevelTransitionScreenActive)
        {
            return;
        }

        _pickupPopupState.Clear();
        ClearPickupPopupView();
        _isNextLevelQueuedAfterPopup = false;

        StartLevelTransitionScreen(_levelNumber + 1);
    }

    /// <summary>
    /// Simulates collecting every EXTRA letter while the collectible color is yellow.
    /// </summary>
    /// <remarks>
    /// This is a gameplay debug shortcut used to test the extra-life award and the
    /// spare-life HUD display without having to wait for the exact letter sequence
    /// to appear during normal play. It intentionally touches only SPECIAL / EXTRA
    /// word progress and the resulting life award: it does not consume board
    /// collectibles, add letter score, or show pickup popups.
    ///
    /// EXTRA is reset before the simulated sequence, then reset again by the normal
    /// completion path after the life is awarded. This keeps the debug shortcut
    /// faithful to the repeatable EXTRA-award rule even when partial EXTRA progress
    /// already exists.
    /// </remarks>
    public void DebugCompleteExtraWordAsYellowLetters()
    {
        if (_isGameOver ||
            _isPlayerDeathSequenceActive ||
            _isPlayerEntryAnimationActive ||
            _isEndLevelFreezeActive ||
            _isLevelTransitionScreenActive)
        {
            return;
        }

        _pickupPopupState.Clear();
        ClearPickupPopupView();
        _isNextLevelQueuedAfterPopup = false;

        // Start from a clean EXTRA word before replaying the full yellow-letter
        // sequence. Otherwise, if one of the later letters is already active,
        // completion can happen before the debug loop reaches the final A; the
        // normal completion path then resets EXTRA, and the remaining loop item
        // would reactivate a letter immediately after the award.
        _wordProgressState.ResetExtra();
        _hud?.SetWordProgress(_wordProgressState);

        foreach (LetterKind letter in WordProgressState.ExtraWordLetters)
            ApplyLetterWordProgress(letter, CollectibleColor.Yellow);

        _hud?.SetWordProgress(_wordProgressState);
    }

    /// <summary>
    /// Simulates collecting every SPECIAL letter while the collectible color is red.
    /// </summary>
    /// <remarks>
    /// This mirrors <see cref="DebugCompleteExtraWordAsYellowLetters"/> for the
    /// remake SPECIAL reward. It uses the normal word-completion path, so it awards
    /// the configured extra lives and resets SPECIAL exactly like regular gameplay.
    /// </remarks>
    public void DebugCompleteSpecialWordAsRedLetters()
    {
        if (_isGameOver ||
            _isPlayerDeathSequenceActive ||
            _isPlayerEntryAnimationActive ||
            _isEndLevelFreezeActive ||
            _isLevelTransitionScreenActive)
        {
            return;
        }

        _pickupPopupState.Clear();
        ClearPickupPopupView();
        _isNextLevelQueuedAfterPopup = false;

        _wordProgressState.ResetSpecial();
        _hud?.SetWordProgress(_wordProgressState);

        foreach (LetterKind letter in WordProgressState.SpecialWordLetters)
            ApplyLetterWordProgress(letter, CollectibleColor.Red);

        _hud?.SetWordProgress(_wordProgressState);
    }

    /// <summary>
    /// Builds all runtime-only board systems after the scene nodes have been resolved.
    /// </summary>
    /// <remarks>
    /// This method keeps the startup order explicit: load the static maze first,
    /// build gate collision state, create collectible runtime state, apply the
    /// start-of-level special collectible plan and initial color cycle, then configure
    /// the optional maze-border timer for the current level number.
    /// </remarks>
    private void InitializeRuntimeSystems()
    {
        _mazeGrid = MazeLoader.LoadFromJsonFile(MazeJsonPath);

        _enemiesRoot = EnsureEnemiesRoot();
        _collectibleField = new CollectibleFieldRuntime(
            _collectiblesRoot!,
            LogicalCellToScenePosition);

        RebuildBoardForCurrentLevel();
    }

    /// <summary>
    /// Rebuilds the per-level runtime state while preserving session state such as score and lives.
    /// </summary>
    private void RebuildBoardForCurrentLevel()
    {
        _gateRuntime.RefreshPlacedGateViewsFromDefinitions();
        _gateRuntime.BuildRuntimeGateSystem();
        _gateRuntime.SyncGateViewsFromRuntimeState();

        _playfieldCollisionResolver = new PlayfieldCollisionResolver(
            _mazeGrid,
            _gateRuntime.GateSystem,
            ArcadePixelToLogicalCell,
            GatePivotToArcadePixel);

        _collectibleField.Clear();

        CollectibleLayoutFile collectibleLayout =
            CollectibleLoader.LoadFromJsonFile(CollectiblesJsonPath);

        _collectibleField.SpawnInitialFlowers(collectibleLayout);

        _rng.Randomize();
        CollectibleSpawnPlan spawnPlan =
            CollectibleSpawnPlanner.Generate(_levelNumber, _rng);

        _collectibleField.ApplySpecialCollectibleSpawnPlan(spawnPlan);

        _collectibleColorCycle.ResetToBlue();
        _collectibleField.ApplyColorCycle(_collectibleColorCycle.CurrentColor);

        _enemiesRoot = EnsureEnemiesRoot();
        QueueFreeAllChildren(_enemiesRoot);
        _enemyRuntime = new EnemyRuntime(
            _enemiesRoot,
            this,
            _mazeGrid,
            _gateRuntime.GateSystem,
            _levelNumber);

        _mazeBorderTimer?.ConfigureForLevel(_levelNumber);
        _soundPlayer?.ResetTimerStepCadence(_levelNumber);
    }

    /// <summary>
    /// Initializes prototype session state that is currently displayed through the HUD.
    /// </summary>
    /// <remarks>
    /// Score, multiplier, word progress, lives, death state, and game-over state are
    /// still owned by <see cref="Level"/>. They can later move to a persistent
    /// game-session object when title screen, level transitions, and game-over flow
    /// are implemented.
    /// </remarks>
    private void InitializeHud()
    {
        _hud = GetNodeOrNull<Hud>("Hud");

        if (_hud == null)
            GD.PushWarning("Level could not find optional child node: Hud");

        _scoreState.Reset();
        _heartMultiplierState.Reset();
        _wordProgressState.Reset();
        _lifeState.Reset();
        _isPlayerDeathSequenceActive = false;
        _isGameOver = false;
        _isEndLevelFreezeActive = false;
        _endLevelFreezeTicksRemaining = 0;
        _isLevelTransitionScreenActive = false;
        _isNextLevelQueuedAfterPopup = false;
        _queuedNextLevelNumber = 0;
        _levelTransitionTicksRemaining = 0;
        _isPlayerEntryAnimationActive = false;
        _shouldPlayPlayerEntryAnimationAfterTransition = false;

        _hud?.SetScore(_scoreState.Score);
        _hud?.SetCurrentLifeInMaze(true);
        _hud?.SetLives(_lifeState.Lives);
        _hud?.SetWordProgress(_wordProgressState);
        _hud?.SetMultiplierStep(_heartMultiplierState.Step);
    }

    /// <summary>
    /// Creates the runtime helper that owns short gameplay sound effects.
    /// </summary>
    private void InitializeGameplaySoundPlayer()
    {
        if (_soundPlayer != null && GodotObject.IsInstanceValid(_soundPlayer))
            return;

        _soundPlayer = new PickupSoundPlayer
        {
            Name = "PickupSoundPlayer"
        };

        AddChild(_soundPlayer);

        if (_mazeBorderTimer != null)
        {
            _mazeBorderTimer.EnemyExitWarningReached -= HandleEnemyExitWarningReached;
            _mazeBorderTimer.EnemyExitWarningReached += HandleEnemyExitWarningReached;
        }
    }

    /// <summary>
    /// Finds the player scene instance and initializes its movement state from this level.
    /// </summary>
    /// <remarks>
    /// The player must be initialized after the maze, gates, collectibles, HUD, and
    /// collision resolver exist, because the movement motor queries the level for
    /// maze geometry and playfield collision checks.
    /// </remarks>
    private void InitializePlayer()
    {
        _player = GetNodeOrNull<PlayerController>("Player");
        _player?.Initialize(this);
        _simulationAccumulator = 0.0;
    }

    /// <summary>
    /// Creates the runtime-only level transition overlay if needed.
    /// </summary>
    private void EnsureLevelTransitionOverlay()
    {
        if (_levelTransitionOverlay != null && GodotObject.IsInstanceValid(_levelTransitionOverlay))
            return;

        _levelTransitionOverlay = new LevelTransitionOverlay
        {
            Name = "LevelTransitionOverlay"
        };

        AddChild(_levelTransitionOverlay);
    }

    // --- Simulation Tick ----------------------------------------------------

    /// <summary>
    /// Advances one full level simulation tick.
    /// </summary>
    /// <remarks>
    /// Board-level systems are advanced before the player, matching the previous
    /// order used by PlayerController while keeping global systems out of the
    /// player-specific class.
    /// </remarks>
    private void RunOneSimulationTick()
    {
        if (_isGameOver)
            return;

        if (_isEndLevelFreezeActive)
        {
            AdvanceEndLevelFreezeOneTick();
            return;
        }

        if (_isLevelTransitionScreenActive)
        {
            AdvanceLevelTransitionOneTick();
            return;
        }

        if (_isPlayerDeathSequenceActive)
        {
            AdvancePlayerDeathOneTick();
            return;
        }

        if (_isPlayerEntryAnimationActive)
        {
            AdvancePlayerEntryAnimationOneTick();
            return;
        }

        if (_pickupPopupState.IsActive)
        {
            AdvancePickupPopupOneTick();
            return;
        }

        AdvanceBoardSimulationOneTick();
        _player?.AdvanceOneSimulationTick();
        CheckPlayerEnemyCollisions();
    }

    /// <summary>
    /// Advances board-level systems that are not owned by a specific actor.
    /// </summary>
    /// <remarks>
    /// The maze-border timer is advanced separately from the collectible color cycle.
    /// Reverse engineering showed that the arcade updates the border timer routine
    /// before the heart / letter color-cycle routine in the main gameplay loop.
    /// </remarks>
    private void AdvanceBoardSimulationOneTick()
    {
        _gateRuntime.AdvanceOneTick();

        if (_mazeBorderTimer?.AdvanceOneSimulationTick() == true)
            _enemyRuntime?.TryReleaseNextEnemy();

        _soundPlayer?.AdvanceTimerSoundOneTick(_levelNumber);

        if (_player != null)
        {
            _enemyRuntime?.AdvanceOneSimulationTick(
                _player.ArcadePixelPos,
                _player.CurrentDirectionForEnemies,
                _collectibleField.TryConsumeSkullAt,
                HandleEnemyDeathFromSkull);
        }

        if (_collectibleColorCycle.AdvanceOneTick())
            _collectibleField.ApplyColorCycle(_collectibleColorCycle.CurrentColor);
    }

    /// <summary>
    /// Advances the frozen board pause that happens immediately after clearing a level.
    /// </summary>
    /// <remarks>
    /// The current board stays visible during this pause: no player movement, no enemy
    /// movement, no border timer and no color-cycle updates. When the pause finishes,
    /// the normal PART transition screen is shown.
    /// </remarks>
    private void AdvanceEndLevelFreezeOneTick()
    {
        if (!_isEndLevelFreezeActive)
            return;

        _endLevelFreezeTicksRemaining--;

        if (_endLevelFreezeTicksRemaining > 0)
            return;

        _isEndLevelFreezeActive = false;
        _endLevelFreezeTicksRemaining = 0;
        ShowLevelTransitionScreen();
    }

    /// <summary>
    /// Advances the current between-level screen by one gameplay tick.
    /// </summary>
    private void AdvanceLevelTransitionOneTick()
    {
        if (!_isLevelTransitionScreenActive)
            return;

        _levelTransitionTicksRemaining--;

        if (_levelTransitionTicksRemaining > 0)
            return;

        CompleteLevelTransition();
    }

    /// <summary>
    /// Starts the temporary between-level screen for the upcoming part.
    /// </summary>
    private void StartLevelTransitionScreen(int nextLevelNumber)
    {
        if (_isEndLevelFreezeActive || _isLevelTransitionScreenActive)
            return;

        _isNextLevelQueuedAfterPopup = false;
        _queuedNextLevelNumber = Math.Max(1, nextLevelNumber);
        _shouldPlayPlayerEntryAnimationAfterTransition = false;
        _isInitialLevelTransitionScreen = false;

        CancelPlayerEntryAnimation();
        _pickupPopupState.Clear();
        ClearPickupPopupView();

        // First keep the current board visible and frozen for two seconds.
        // The PART overlay is intentionally not shown yet: it appears only after
        // this pause has elapsed.
        _isEndLevelFreezeActive = true;
        _endLevelFreezeTicksRemaining = EndLevelFreezeDurationTicks;
        _simulationAccumulator = 0.0;

        _soundPlayer?.PlayEndLevel();

        if (_enemiesRoot != null)
            _enemiesRoot.Visible = true;

        if (_player != null)
        {
            _player.SetGameplaySpriteVisible(true);
            _player.SynchronizeSceneFromGameplay();
        }
    }

    /// <summary>
    /// Shows the temporary PART screen after the post-clear board freeze has finished.
    /// </summary>
    private void ShowLevelTransitionScreen()
    {
        if (_isLevelTransitionScreenActive)
            return;

        EnsureLevelTransitionOverlay();

        _isLevelTransitionScreenActive = true;
        _levelTransitionTicksRemaining = LevelTransitionDurationTicks;

        // The blue-heart multiplier lasts only for the board that has just ended.
        // Reset it as soon as the upcoming PART screen becomes visible, while
        // deliberately preserving SPECIAL / EXTRA word progress.
        ResetLevelScopedScoreMultiplier();

        _levelTransitionOverlay?.ShowForUpcomingLevel(_queuedNextLevelNumber);

        // MAME has a slightly asymmetric HUD rule:
        // - before PART 1, the HUD shows the full starting stock of ladybugs;
        // - on later PART screens, the active ladybug is carried to the next maze,
        //   so the HUD still shows only reserve lives.
        _hud?.SetCurrentLifeInMaze(!_isInitialLevelTransitionScreen);
        _hud?.SetLives(_lifeState.Lives);

        if (_player != null)
        {
            _player.SetGameplaySpriteVisible(false);
            _player.SynchronizeSceneFromGameplay();
        }

        if (_enemiesRoot != null)
            _enemiesRoot.Visible = false;
    }

    /// <summary>
    /// Applies the queued next level after the transition screen has finished.
    /// </summary>
    private void CompleteLevelTransition()
    {
        _isEndLevelFreezeActive = false;
        _endLevelFreezeTicksRemaining = 0;
        _isLevelTransitionScreenActive = false;
        _levelTransitionOverlay?.HideOverlay();

        _levelNumber = Math.Max(1, _queuedNextLevelNumber);
        _queuedNextLevelNumber = 0;
        _levelTransitionTicksRemaining = 0;

        bool shouldPlayEntry = _shouldPlayPlayerEntryAnimationAfterTransition;
        _shouldPlayPlayerEntryAnimationAfterTransition = false;
        _isInitialLevelTransitionScreen = false;

        RebuildBoardForNextLevel();

        if (shouldPlayEntry)
            StartPlayerEntryAnimation();
    }

    /// <summary>
    /// Rebuilds the board state for the new current level while preserving score, lives,
    /// and SPECIAL / EXTRA word progress. The blue-heart score multiplier is level-scoped
    /// and is therefore reset for the new board.
    /// </summary>
    private void RebuildBoardForNextLevel()
    {
        _pickupPopupState.Clear();
        ClearPickupPopupView();
        _simulationAccumulator = 0.0;
        _isPlayerDeathSequenceActive = false;
        _isEndLevelFreezeActive = false;
        _endLevelFreezeTicksRemaining = 0;
        _isNextLevelQueuedAfterPopup = false;

        ResetLevelScopedScoreMultiplier();

        RebuildBoardForCurrentLevel();

        if (_enemiesRoot != null)
            _enemiesRoot.Visible = true;

        _player?.RespawnAtStartCell();
        _player?.SetGameplaySpriteVisible(true);

        _hud?.SetScore(_scoreState.Score);
        _hud?.SetCurrentLifeInMaze(true);
        _hud?.SetLives(_lifeState.Lives);
        _hud?.SetWordProgress(_wordProgressState);
        _hud?.SetMultiplierStep(_heartMultiplierState.Step);
    }

    /// <summary>
    /// Resets the blue-heart score multiplier for a new level without touching score,
    /// lives, or SPECIAL / EXTRA word progress.
    /// </summary>
    private void ResetLevelScopedScoreMultiplier()
    {
        _heartMultiplierState.Reset();
        _hud?.SetMultiplierStep(_heartMultiplierState.Step);
    }

    /// <summary>
    /// Ensures that the runtime enemy parent exists.
    /// </summary>
    /// <remarks>
    /// This keeps the package drop-in friendly: if a future Level.tscn contains an
    /// editor-authored Enemies node, it will be reused; otherwise the node is
    /// created at runtime and inserted just before the Player node so enemies render
    /// below the player but above the maze, collectibles, and gates.
    /// </remarks>
    private Node2D EnsureEnemiesRoot()
    {
        if (_enemiesRoot != null && GodotObject.IsInstanceValid(_enemiesRoot))
            return _enemiesRoot;

        Node2D enemiesRoot = new()
        {
            Name = "Enemies"
        };

        AddChild(enemiesRoot);

        Node2D? playerNode = GetNodeOrNull<Node2D>("Player");
        if (playerNode != null)
            MoveChild(enemiesRoot, playerNode.GetIndex());

        _enemiesRoot = enemiesRoot;
        return enemiesRoot;
    }

    /// <summary>
    /// Queues all children of the given parent for deletion.
    /// </summary>
    private static void QueueFreeAllChildren(Node parent)
    {
        foreach (Node child in parent.GetChildren())
            child.QueueFree();
    }

    /// <summary>
    /// Checks the arcade-style player/enemy collision window after both enemies
    /// and the player have advanced for the current simulation tick.
    /// </summary>
    /// <remarks>
    /// The reverse-engineered collision window is strict: both absolute coordinate
    /// differences must be smaller than nine arcade pixels. This method intentionally
    /// runs after <see cref="AdvanceBoardSimulationOneTick"/> and
    /// <see cref="PlayerController.AdvanceOneSimulationTick"/> to match the observed
    /// arcade ordering.
    /// </remarks>
    private void CheckPlayerEnemyCollisions()
    {
        if (_player == null || _enemyRuntime == null ||
            _pickupPopupState.IsActive ||
            _isPlayerDeathSequenceActive ||
            _isEndLevelFreezeActive ||
            _isLevelTransitionScreenActive ||
            _isGameOver)
        {
            return;
        }

        Vector2I playerPos = _player.ArcadePixelPos;

        foreach (MonsterEntity monster in _enemyRuntime.CollisionActiveMonsters)
        {
            int dx = Math.Abs(playerPos.X - monster.ArcadePixelPos.X);
            int dy = Math.Abs(playerPos.Y - monster.ArcadePixelPos.Y);

            if (dx < EnemyMovementTuning.PlayerCollisionWindow &&
                dy < EnemyMovementTuning.PlayerCollisionWindow)
            {
                HandlePlayerDeathFromEnemy();
                return;
            }
        }
    }

    // --- Collectibles -------------------------------------------------------

    /// <summary>
    /// Plays the lair-exit warning sound when the border timer reaches the warning point.
    /// </summary>
    /// <remarks>
    /// The warning is suppressed if every enemy slot is already active, because no
    /// upcoming release can happen in that case.
    /// </remarks>
    private void HandleEnemyExitWarningReached()
    {
        if (_enemyRuntime?.HasReleaseCandidate == true)
            _soundPlayer?.PlayEnemyExitWarning();
    }

    /// <summary>
    /// Plays the short sound used when an active enemy touches a skull.
    /// </summary>
    /// <remarks>
    /// The actual skull consumption and monster reset are owned by <see cref="EnemyRuntime"/>.
    /// This callback is only the sound hook for a confirmed enemy-skull death.
    /// </remarks>
    private void HandleEnemyDeathFromSkull()
    {
        _soundPlayer?.PlayEnemyDeathFromSkull();
    }

    /// <summary>
    /// Tries to consume the collectible currently present at the given logical cell.
    /// </summary>
    /// <param name="cell">Logical cell to evaluate.</param>
    /// <returns>
    /// <see langword="true"/> if one collectible was found and consumed;
    /// otherwise, <see langword="false"/>.
    /// </returns>
    public bool TryConsumeCollectible(Vector2I cell)
    {
        if (_pickupPopupState.IsActive ||
            _isPlayerDeathSequenceActive ||
            _isEndLevelFreezeActive ||
            _isLevelTransitionScreenActive ||
            _isGameOver)
            return false;

        CollectiblePickupResult pickupResult = _collectibleField.TryConsume(cell);

        if (!pickupResult.Consumed)
            return false;

        ApplyCollectiblePickupResult(cell, pickupResult);
        return true;
    }

    /// <summary>
    /// Applies the gameplay consequences of one consumed collectible.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see cref="CollectibleFieldRuntime"/> has already removed the collectible
    /// from the board before this method runs. This method is therefore responsible
    /// only for semantic consequences: score changes, multiplier changes, word
    /// progress, popup startup, or skull death.
    /// </para>
    /// <para>
    /// Skull handling is intentionally routed before score calculation because skulls
    /// are lethal objects with no score value and no pickup popup.
    /// </para>
    /// </remarks>
    /// <param name="cell">Logical cell where the collectible was consumed.</param>
    /// <param name="pickupResult">Semantic result returned by the collectible runtime.</param>
    private void ApplyCollectiblePickupResult(
        Vector2I cell,
        CollectiblePickupResult pickupResult)
    {
        if (pickupResult.Kind == CollectibleKind.Skull)
        {
            HandlePlayerDeathFromSkull();
            return;
        }

        _soundPlayer?.PlayForCollectible(pickupResult.Kind);

        CollectibleScoreCalculation scoreCalculation =
            CollectibleScoreService.Calculate(
                pickupResult.Kind,
                pickupResult.Color,
                _heartMultiplierState.CurrentMultiplier);

        if (scoreCalculation.HasScore)
        {
            _scoreState.AddPoints(scoreCalculation.ScoreDelta);
            _hud?.SetScore(_scoreState.Score);
        }

        bool needsPopup =
            pickupResult.Kind == CollectibleKind.Heart ||
            pickupResult.Kind == CollectibleKind.Letter;

        if (pickupResult.Kind == CollectibleKind.Letter)
            ApplyLetterWordProgress(pickupResult.Letter, pickupResult.Color);

        if (pickupResult.Kind == CollectibleKind.Heart &&
            pickupResult.Color == CollectibleColor.Blue)
        {
            _heartMultiplierState.AdvanceOneStep();
            _hud?.SetMultiplierStep(_heartMultiplierState.Step);
        }

        if (needsPopup && scoreCalculation.HasScore)
        {
            StartPickupPopup(cell, scoreCalculation);
        }

        TryQueueNextLevelAfterBoardClear();
    }

    /// <summary>
    /// Queues or starts the next level when all non-skull collectibles are gone.
    /// </summary>
    private void TryQueueNextLevelAfterBoardClear()
    {
        if (_collectibleField.HasRemainingProgressCollectibles() ||
            _isEndLevelFreezeActive ||
            _isLevelTransitionScreenActive ||
            _isPlayerDeathSequenceActive ||
            _isGameOver)
        {
            return;
        }

        int nextLevelNumber = _levelNumber + 1;

        if (_pickupPopupState.IsActive)
        {
            _isNextLevelQueuedAfterPopup = true;
            _queuedNextLevelNumber = nextLevelNumber;
            return;
        }

        StartLevelTransitionScreen(nextLevelNumber);
    }

    /// <summary>
    /// Applies SPECIAL / EXTRA progress for one collected letter.
    /// </summary>
    /// <remarks>
    /// Red letters can progress SPECIAL, yellow letters can progress EXTRA, and blue
    /// letters are points-only. When EXTRA completes, the current player gains one
    /// life immediately, then clears EXTRA so the next extra-life award requires
    /// collecting the full word again. When SPECIAL completes, the web remake grants
    /// three extra lives, then clears SPECIAL so the reward can be earned again.
    /// </remarks>
    private void ApplyLetterWordProgress(LetterKind letter, CollectibleColor color)
    {
        LetterWordProgressResult wordResult =
            _wordProgressState.TryApplyLetter(letter, color);

        if (!wordResult.Changed)
            return;

        _hud?.SetWordProgress(_wordProgressState);

        if (wordResult.CompletedWord == WordCompletionKind.Extra)
        {
            _lifeState.AddLife();
            _wordProgressState.ResetExtra();
            _hud?.SetLives(_lifeState.Lives);
            _hud?.SetWordProgress(_wordProgressState);
            GD.Print("EXTRA completed: awarded one extra life and reset EXTRA progress. Level transition is not implemented yet.");
        }
        else if (wordResult.CompletedWord == WordCompletionKind.Special)
        {
            _lifeState.AddLife(SpecialCompletionExtraLives);
            _wordProgressState.ResetSpecial();
            _hud?.SetLives(_lifeState.Lives);
            _hud?.SetWordProgress(_wordProgressState);
            GD.Print($"SPECIAL completed: awarded {SpecialCompletionExtraLives} extra lives and reset SPECIAL progress.");
        }
    }

    /// <summary>
    /// Starts the short score / multiplier popup shown after collecting a heart or letter.
    /// </summary>
    /// <remarks>
    /// While this state is active, normal gameplay ticks are frozen and only the popup
    /// timer advances. The player sprite is hidden to match the current high-level
    /// interpretation of the arcade pickup pause.
    /// </remarks>
    /// <param name="cell">Logical cell where the popup should be displayed.</param>
    /// <param name="scoreCalculation">Score information to display and track during the popup.</param>
    private void StartPickupPopup(
        Vector2I cell,
        CollectibleScoreCalculation scoreCalculation)
    {
        ClearPickupPopupView();

        _pickupPopupState.Start(
            cell,
            scoreCalculation.BaseScore,
            scoreCalculation.Multiplier,
            scoreCalculation.ScoreDelta);

        _pickupPopupView = new CollectiblePickupPopupView();
        AddChild(_pickupPopupView);
        _pickupPopupView.Position = LogicalCellToScenePosition(cell);
        _pickupPopupView.Configure(
            scoreCalculation.BaseScore,
            scoreCalculation.Multiplier);

        _player?.SetGameplaySpriteVisible(false);
    }

    /// <summary>
    /// Advances the active pickup popup by one fixed simulation tick.
    /// </summary>
    /// <remarks>
    /// When the popup completes, its temporary view is removed and the player sprite
    /// becomes visible again so normal gameplay can resume on the next tick.
    /// </remarks>
    private void AdvancePickupPopupOneTick()
    {
        if (!_pickupPopupState.AdvanceOneTick())
            return;

        ClearPickupPopupView();
        _player?.SetGameplaySpriteVisible(true);

        if (_isNextLevelQueuedAfterPopup)
            StartLevelTransitionScreen(_queuedNextLevelNumber);
    }

    /// <summary>
    /// Removes the temporary popup view if it currently exists.
    /// </summary>
    /// <remarks>
    /// The instance-valid check protects against cases where Godot has already queued
    /// or freed the node during scene teardown.
    /// </remarks>
    private void ClearPickupPopupView()
    {
        if (_pickupPopupView != null && GodotObject.IsInstanceValid(_pickupPopupView))
            _pickupPopupView.QueueFree();

        _pickupPopupView = null;
    }

    // --- Player Entry Animation -------------------------------------------

    /// <summary>
    /// Starts the HUD-to-player life-entry animation and freezes gameplay until it finishes.
    /// </summary>
    /// <remarks>
    /// The HUD owns the temporary moving sprite because it already owns the life
    /// icons. The Level owns the gameplay freeze because the animation must pause
    /// player movement, enemy movement, the border timer, and the collectible color cycle.
    /// </remarks>
    private void StartPlayerEntryAnimation()
    {
        _isPlayerEntryAnimationActive = false;

        if (_player == null || _hud == null)
        {
            _player?.SetGameplaySpriteVisible(true);
            return;
        }

        Vector2 targetCenter = GetPlayerEntryTargetCanvasPosition();

        // Entry always starts from the full set of available HUD lives. If the
        // animation cannot start for any reason, gameplay still begins with the
        // player in the maze, so the HUD falls back to reserve-life display.
        _hud.SetCurrentLifeInMaze(false);
        _hud.SetLives(_lifeState.Lives);

        if (!_hud.TryStartLifeEntryAnimation(targetCenter))
        {
            _hud.SetCurrentLifeInMaze(true);
            _hud.SetLives(_lifeState.Lives);
            _player.SetGameplaySpriteVisible(true);
            return;
        }

        _isPlayerEntryAnimationActive = true;
        _simulationAccumulator = 0.0;
        _soundPlayer?.PlayEnterMaze();
        _player.SetGameplaySpriteVisible(false);
        _player.SynchronizeSceneFromGameplay();
    }

    /// <summary>
    /// Advances the active life-entry animation by one fixed simulation tick.
    /// </summary>
    private void AdvancePlayerEntryAnimationOneTick()
    {
        bool finished = _hud == null || _hud.AdvanceLifeEntryAnimationOneTick();
        if (!finished)
            return;

        _isPlayerEntryAnimationActive = false;
        _simulationAccumulator = 0.0;
        _hud?.SetCurrentLifeInMaze(true);
        _hud?.SetLives(_lifeState.Lives);
        _player?.SetGameplaySpriteVisible(true);
        _player?.SynchronizeSceneFromGameplay();
    }

    /// <summary>
    /// Cancels the life-entry animation if another higher-priority state starts.
    /// </summary>
    private void CancelPlayerEntryAnimation()
    {
        if (!_isPlayerEntryAnimationActive && _hud?.IsLifeEntryAnimationActive != true)
            return;

        _isPlayerEntryAnimationActive = false;
        _hud?.CancelLifeEntryAnimation();
    }

    /// <summary>
    /// Returns the player sprite center position in canvas coordinates for the HUD animation target.
    /// </summary>
    private Vector2 GetPlayerEntryTargetCanvasPosition()
    {
        Vector2 localTarget =
            LogicalCellToScenePosition(PlayerStartCell) +
            ArcadeDeltaToSceneDelta(PlayerMovementTuning.SpriteRenderOffsetVerticalArcade);

        return ToGlobal(localTarget);
    }

    // --- Player Life / Death ----------------------------------------------

    /// <summary>
    /// Starts the player death sequence after touching an active enemy.
    /// </summary>
    /// <remarks>
    /// This mirrors the skull-death path but does not consume any collectible.
    /// Normal board simulation will be frozen by <see cref="RunOneSimulationTick"/>
    /// while the player death sequence is active.
    /// </remarks>
    private void HandlePlayerDeathFromEnemy()
    {
        _pickupPopupState.Clear();
        ClearPickupPopupView();
        CancelPlayerEntryAnimation();
        _isNextLevelQueuedAfterPopup = false;
        _isEndLevelFreezeActive = false;
        _endLevelFreezeTicksRemaining = 0;
        _isLevelTransitionScreenActive = false;
        _levelTransitionOverlay?.HideOverlay();

        // In the arcade, the monster that hit Lady Bug disappears before the
        // red shrink / ghost death animation starts. Because normal board
        // simulation freezes during death, hide enemy views immediately here
        // instead of waiting for the after-death attempt reset.
        _enemyRuntime?.HideAllViewsForPlayerDeathSequence();

        _lifeState.LoseLife();

        // The active life has just been consumed by the death sequence. The HUD
        // must now show all remaining reserve lives, not `Lives - 1`, until one
        // of those lives enters the maze after the death animation.
        _hud?.SetCurrentLifeInMaze(false);
        _hud?.SetLives(_lifeState.Lives);

        _soundPlayer?.PlayDeathSequenceStart();

        _isPlayerDeathSequenceActive = true;
        _player?.StartDeathSequence();
    }

    /// <summary>
    /// Starts the player death sequence after touching a skull.
    /// </summary>
    /// <remarks>
    /// The skull has already been removed by <see cref="CollectibleFieldRuntime"/>.
    /// This method clears any active pickup popup, decrements the life count, starts
    /// the visual red-shrink / ghost-zigzag animation, and freezes normal gameplay
    /// until the animation reports completion.
    /// </remarks>
    private void HandlePlayerDeathFromSkull()
    {
        // The skull touched by the player has already been removed by
        // CollectibleFieldRuntime.TryConsume. In the arcade, every remaining skull
        // icon disappears before the red shrink / ghost death animation starts.
        _pickupPopupState.Clear();
        ClearPickupPopupView();
        CancelPlayerEntryAnimation();
        _isNextLevelQueuedAfterPopup = false;
        _isEndLevelFreezeActive = false;
        _endLevelFreezeTicksRemaining = 0;
        _isLevelTransitionScreenActive = false;
        _levelTransitionOverlay?.HideOverlay();

        _collectibleField.ClearSkulls();

        _lifeState.LoseLife();

        // The active life has just been consumed by the death sequence. The HUD
        // must now show all remaining reserve lives, not `Lives - 1`, until one
        // of those lives enters the maze after the death animation.
        _hud?.SetCurrentLifeInMaze(false);
        _hud?.SetLives(_lifeState.Lives);

        _soundPlayer?.PlayDeathSequenceStart();

        _isPlayerDeathSequenceActive = true;
        _player?.StartDeathSequence();
    }

    /// <summary>
    /// Advances the player death animation and performs respawn or game-over handling.
    /// </summary>
    /// <remarks>
    /// Normal board simulation remains frozen while this method runs. The simulation
    /// accumulator is cleared when the sequence ends so the player does not process
    /// a backlog of movement ticks immediately after respawning.
    /// </remarks>
    private void AdvancePlayerDeathOneTick()
    {
        bool sequenceCompleted = _player == null || _player.AdvanceDeathSequenceOneTick();

        if (!sequenceCompleted)
            return;

        _isPlayerDeathSequenceActive = false;

        // Avoid consuming accumulated ticks immediately after respawn or game over.
        _simulationAccumulator = 0.0;

        if (_lifeState.IsGameOver)
        {
            _isGameOver = true;
            _player?.HideAfterDeathSequence();
            GD.Print("Game Over placeholder: proper game-over flow is not implemented yet.");
            return;
        }

        RestartBoardAttemptAfterPlayerDeath();
        _player?.RespawnAtStartCell();
        StartPlayerEntryAnimation();
    }

    /// <summary>
    /// Restarts only the systems that the arcade resets after the player loses a life.
    /// </summary>
    /// <remarks>
    /// The current collectible field and rotating-gate states are deliberately
    /// preserved. Consumed flowers, hearts, letters and skulls stay consumed, and
    /// gates keep the orientations chosen by the player. The enemy slots and
    /// border-release timer restart so the next life begins like a fresh board
    /// attempt instead of resuming with monsters already in the maze.
    /// </remarks>
    private void RestartBoardAttemptAfterPlayerDeath()
    {
        _enemyRuntime?.ResetAfterPlayerDeath();
        _mazeBorderTimer?.ResetTimer();
        _soundPlayer?.ResetTimerStepCadence(_levelNumber);

        if (_enemiesRoot != null)
            _enemiesRoot.Visible = true;
    }

    // --- Rotating Gates -----------------------------------------------------

    /// <summary>
    /// Attempts to push one rotating gate.
    /// </summary>
    /// <param name="gateId">Identifier of the gate to push.</param>
    /// <param name="moveDir">Attempted one-pixel gameplay movement direction.</param>
    /// <param name="contactHalf">Half of the gate being pushed.</param>
    /// <returns><see langword="true"/> if the push is accepted; otherwise, <see langword="false"/>.</returns>
    public bool TryPushGate(int gateId, Vector2I moveDir, GateContactHalf contactHalf)
    {
        bool pushed = _gateRuntime.TryPushGate(gateId, moveDir, contactHalf);
        if (pushed)
            _soundPlayer?.PlayGateRotated();

        return pushed;
    }

    // --- Playfield Step Evaluation -----------------------------------------

    /// <summary>
    /// Evaluates one attempted arcade-pixel step against the active playfield:
    /// static maze plus dynamic rotating gates.
    /// </summary>
    public PlayfieldStepResult EvaluateArcadePixelStepWithGates(
        Vector2I arcadePixelPos,
        Vector2I direction,
        Vector2I collisionLead)
    {
        return EvaluateArcadePixelStepWithGates(
            arcadePixelPos,
            direction,
            PlayfieldCollisionProfile.SameLead(collisionLead));
    }

    /// <summary>
    /// Evaluates one attempted arcade-pixel step with separate probes for fixed
    /// maze walls and rotating-gate contact.
    /// </summary>
    public PlayfieldStepResult EvaluateArcadePixelStepWithGates(
        Vector2I arcadePixelPos,
        Vector2I direction,
        PlayfieldCollisionProfile collisionProfile)
    {
        return _playfieldCollisionResolver.EvaluateArcadePixelStep(
            arcadePixelPos,
            direction,
            collisionProfile);
    }

    /// <summary>
    /// Returns whether a rotating-gate arm blocks the given movement axis at one probe offset.
    /// </summary>
    /// <param name="arcadePixelPos">Enemy gameplay position in arcade pixels.</param>
    /// <param name="direction">Attempted one-pixel movement direction.</param>
    /// <param name="probeLead">Probe offset relative to the enemy position.</param>
    /// <remarks>
    /// Used by the enemy gate-reversal rule (arcade routine 0x4189). Only a
    /// gate block matters here; fixed walls at the probed pixel are ignored
    /// because the resolver reports a gate contact with priority.
    /// </remarks>
    public bool IsGateBlockingEnemyProbe(
        Vector2I arcadePixelPos,
        Vector2I direction,
        Vector2I probeLead)
    {
        // Static-wall lead stays at the plain one-pixel step so a wall probe at
        // the arcade gate offsets cannot short-circuit the gate detection.
        PlayfieldStepResult step = _playfieldCollisionResolver.EvaluateArcadePixelStep(
            arcadePixelPos,
            direction,
            new PlayfieldCollisionProfile(Vector2I.Zero, probeLead));

        return step.Kind == PlayfieldStepKind.BlockedByGate;
    }

    // --- Coordinate Conversion ---------------------------------------------

    /// <summary>
    /// Converts one logical maze cell into the corresponding arcade-pixel anchor.
    /// </summary>
    public Vector2I LogicalCellToArcadePixel(Vector2I cell)
    {
        return _coordinateSystem.LogicalCellToArcadePixel(cell);
    }

    /// <summary>
    /// Converts one arcade-pixel position back into a logical maze cell.
    /// </summary>
    public Vector2I ArcadePixelToLogicalCell(Vector2I arcadePixel)
    {
        return _coordinateSystem.ArcadePixelToLogicalCell(arcadePixel);
    }

    /// <summary>
    /// Converts one logical gate pivot into an arcade-pixel pivot position.
    /// </summary>
    public Vector2I GatePivotToArcadePixel(Vector2I pivot)
    {
        return _coordinateSystem.GatePivotToArcadePixel(pivot);
    }

    /// <summary>
    /// Converts one arcade-pixel position into scene coordinates.
    /// </summary>
    public Vector2 ArcadePixelToScenePosition(Vector2I arcadePixel)
    {
        return _coordinateSystem.ArcadePixelToScenePosition(
            arcadePixel,
            GetMazeSceneOrigin());
    }

    /// <summary>
    /// Converts an arcade-pixel delta into a scene-space delta.
    /// </summary>
    public Vector2 ArcadeDeltaToSceneDelta(Vector2I arcadeDelta)
    {
        return _coordinateSystem.ArcadeDeltaToSceneDelta(arcadeDelta);
    }

    /// <summary>
    /// Converts one logical maze cell directly into a scene position.
    /// </summary>
    public Vector2 LogicalCellToScenePosition(Vector2I cell)
    {
        return _coordinateSystem.LogicalCellToScenePosition(
            cell,
            GetMazeSceneOrigin());
    }

    /// <summary>
    /// Converts one logical gate pivot directly into a scene position.
    /// </summary>
    public Vector2 GatePivotToScenePosition(Vector2I pivot)
    {
        return _coordinateSystem.GatePivotToScenePosition(
            pivot,
            GetMazeSceneOrigin());
    }

    /// <summary>
    /// Gets the scene-space origin used by all playfield coordinate conversions.
    /// </summary>
    /// <remarks>
    /// The maze sprite position is treated as the visual origin of the arcade
    /// playfield. Returning <see cref="Vector2.Zero"/> keeps editor previews and
    /// runtime code safe if the node is temporarily unavailable.
    /// </remarks>
    private Vector2 GetMazeSceneOrigin()
    {
        _mazeSprite ??= GetNodeOrNull<Sprite2D>("Maze");
        return _mazeSprite?.Position ?? Vector2.Zero;
    }

    // --- Editor Preview -----------------------------------------------------

    /// <summary>
    /// Updates the editor player preview from the configured logical start cell.
    /// </summary>
    private void UpdatePlayerPositionFromLogicalCell()
    {
        Node2D? player = GetNodeOrNull<Node2D>("Player");
        if (player == null)
            return;

        player.Position = LogicalCellToScenePosition(_playerStartCell);

        if (!Engine.IsEditorHint())
            return;

        AnimatedSprite2D? animatedSprite =
            player.GetNodeOrNull<AnimatedSprite2D>("AnimatedSprite2D");

        if (animatedSprite != null)
        {
            Vector2 spriteOffset = ArcadeDeltaToSceneDelta(new Vector2I(5, 8));
            animatedSprite.Position = spriteOffset;
        }

        player.NotifyPropertyListChanged();
        QueueRedraw();
    }
}
