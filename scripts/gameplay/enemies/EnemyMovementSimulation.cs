using System;
using System.Collections.Generic;
using Godot;
using LadyBug.Gameplay.Gates;
using LadyBug.Gameplay.Maze;

namespace LadyBug.Gameplay.Enemies;

/// <summary>
/// Owns the stateful enemy movement systems independently of scene nodes.
/// EnemyRuntime owns the entities, their lifecycle and view synchronization.
/// </summary>
public sealed class EnemyMovementSimulation
{
    private readonly EnemyPlayfield _playfield;
    private readonly MazeGrid _mazeGrid;
    private readonly GateSystem _gateSystem;
    private readonly int _levelNumber;

    // Per-tick navigation map rebuilt from the static maze plus current rotating gates.
    private readonly EnemyNavigationGrid _navigationGrid;

    // One-pixel movement and direction-decision helper.
    private readonly EnemyMovementAi _movementAi;

    // Arcade-inspired non-chase base preference generator.
    private readonly EnemyBasePreferenceSystem _basePreferenceSystem;

    // Temporary chase timer system with round-robin enemy activation.
    private readonly EnemyChaseSystem _chaseSystem;

    // Arcade speed chain: one global fractional accumulator, one sub-step count
    // per tick shared by all four enemies.
    private readonly EnemySpeedSystem _speedSystem;

    /// <summary>
    /// Creates the simulation for one active playfield.
    /// </summary>
    /// <param name="playfield">Geometry and collision queries of the playfield.</param>
    /// <param name="mazeGrid">Static maze used to rebuild navigation.</param>
    /// <param name="gateSystem">Current rotating gates used to rebuild navigation.</param>
    /// <param name="levelNumber">Visible level number used by the timing tables.</param>
    /// <param name="useHardSpeedTable">Selects the hard-side arcade speed table.</param>
    /// <param name="useHardChaseTable">Selects the hard-side arcade chase duration table.</param>
    public EnemyMovementSimulation(
        EnemyPlayfield playfield,
        MazeGrid mazeGrid,
        GateSystem gateSystem,
        int levelNumber,
        bool useHardSpeedTable = false,
        bool useHardChaseTable = false)
    {
        _playfield = playfield ?? throw new ArgumentNullException(nameof(playfield));
        _mazeGrid = mazeGrid ?? throw new ArgumentNullException(nameof(mazeGrid));
        _gateSystem = gateSystem ?? throw new ArgumentNullException(nameof(gateSystem));
        _levelNumber = Math.Max(1, levelNumber);
        _navigationGrid = new EnemyNavigationGrid(mazeGrid.Width, mazeGrid.Height);
        _movementAi = new EnemyMovementAi(playfield);
        _basePreferenceSystem = new EnemyBasePreferenceSystem(_levelNumber);
        _chaseSystem = new EnemyChaseSystem(_levelNumber, useHardChaseTable);
        _speedSystem = new EnemySpeedSystem(useHardSpeedTable);
    }

    /// <summary>
    /// Gets the vegetable freeze that suspends enemy updates.
    /// </summary>
    public EnemyFreeze Freeze { get; } = new();

    /// <summary>
    /// Resets the simulation's internal counters and preference-generator state.
    /// The caller remains responsible for initializing its entities and board.
    /// </summary>
    public void Reset()
    {
        _basePreferenceSystem.Reset();
        _chaseSystem.Reset();
        _speedSystem.Reset();
        Freeze.Reset();
    }

    /// <summary>
    /// Advances existing entities for one simulation tick. The caller may
    /// handle lifecycle events immediately after each attempted pixel step.
    /// </summary>
    public void AdvanceOneTick(
        IReadOnlyList<MonsterEntity> monsters,
        Vector2I playerArcadePixelPos,
        Vector2I playerCurrentDirection,
        Action<MonsterEntity>? afterPixelStep = null)
    {
        // The life clock runs first: a chase that ends on this tick already receives a
        // base preference, and a freeze that ends on this tick already lets enemies move.
        _chaseSystem.AdvanceOneTick(monsters, Freeze.IsActive);
        Freeze.AdvanceOneTick(_chaseSystem.LifeSecondChanged);

        _navigationGrid.RebuildAllowedDirections(_mazeGrid, _gateSystem);

        if (Freeze.IsActive)
        {
            _basePreferenceSystem.SkipOneTick();
        }
        else
        {
            _basePreferenceSystem.PrepareBasePreferredDirections(monsters, playerCurrentDirection);
            _chaseSystem.ApplyBfsOverride(
                monsters,
                _navigationGrid,
                _playfield.ArcadePixelToLogicalCell);
        }

        // Rebuilt after its use: arcade enemies follow the guidance of the previous tick.
        _navigationGrid.BuildBfsGuidanceFromPlayer(EnemyPlayfield.GetChaseTargetCell(playerArcadePixelPos));

        if (Freeze.IsActive)
            return;

        // Arcade order (0x40B1 / 0x40B4): the sub-step count is computed once per
        // tick from the global accumulator, then each enemy runs ALL of its
        // sub-steps before the next enemy is processed. The skull check runs on
        // every sub-step so the existing kill/return-to-lair cycle is preserved
        // at any speed.
        int subSteps = _speedSystem.ComputeStepsForThisTick(
            _levelNumber,
            _chaseSystem.LifeSecondsCapped);

        foreach (MonsterEntity monster in monsters)
        {
            if (!monster.MovementActive)
                continue;

            for (int step = 0; step < subSteps; step++)
            {
                _movementAi.UpdateMonsterOnePixel(monster, _navigationGrid);
                afterPixelStep?.Invoke(monster);

                if (!monster.MovementActive)
                    break;
            }
        }
    }
}
