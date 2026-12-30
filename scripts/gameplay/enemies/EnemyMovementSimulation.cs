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
    private readonly IEnemyMovementEnvironment _environment;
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
    private readonly EnemySpeedSystem _speedSystem = new();

    /// <summary>Creates the simulation using the current gameplay environment.</summary>
    public EnemyMovementSimulation(
        IEnemyMovementEnvironment environment,
        MazeGrid mazeGrid,
        GateSystem gateSystem,
        int levelNumber)
    {
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
        _mazeGrid = mazeGrid ?? throw new ArgumentNullException(nameof(mazeGrid));
        _gateSystem = gateSystem ?? throw new ArgumentNullException(nameof(gateSystem));
        _levelNumber = Math.Max(1, levelNumber);
        _navigationGrid = new EnemyNavigationGrid(mazeGrid.Width, mazeGrid.Height);
        _movementAi = new EnemyMovementAi(environment);
        _basePreferenceSystem = new EnemyBasePreferenceSystem(_levelNumber);
        _chaseSystem = new EnemyChaseSystem(_levelNumber);
    }

    /// <summary>
    /// Resets the simulation's internal counters and preference-generator state.
    /// The caller remains responsible for initializing its entities and board.
    /// </summary>
    public void Reset()
    {
        _basePreferenceSystem.Reset();
        _chaseSystem.Reset();
        _speedSystem.Reset();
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
        _navigationGrid.RebuildAllowedDirections(_mazeGrid, _gateSystem);
        _navigationGrid.BuildBfsGuidanceFromPlayer(_environment.ArcadePixelToLogicalCell(playerArcadePixelPos));

        _basePreferenceSystem.PrepareBasePreferredDirections(monsters, playerCurrentDirection);

        _chaseSystem.AdvanceOneTick(monsters);
        _chaseSystem.ApplyBfsOverride(
            monsters,
            _navigationGrid,
            _environment.ArcadePixelToLogicalCell);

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
