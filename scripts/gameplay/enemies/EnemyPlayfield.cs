using System;
using Godot;
using LadyBug.Gameplay;

namespace LadyBug.Gameplay.Enemies;

/// <summary>
/// Gameplay geometry and collision queries used by enemy movement.
/// </summary>
/// <remarks>
/// Scene-independent: it only combines the level coordinate system with the
/// playfield collision resolver shared with the player. It does not own or
/// update enemies, gates or the maze.
/// </remarks>
public sealed class EnemyPlayfield
{
    private readonly PlayfieldCollisionResolver _collisionResolver;
    private readonly LevelCoordinateSystem _coordinateSystem;

    /// <summary>
    /// Creates the enemy view of one active playfield.
    /// </summary>
    /// <param name="collisionResolver">Static maze and rotating-gate collision rules.</param>
    /// <param name="coordinateSystem">Coordinate conversions of the same playfield.</param>
    public EnemyPlayfield(
        PlayfieldCollisionResolver collisionResolver,
        LevelCoordinateSystem coordinateSystem)
    {
        _collisionResolver = collisionResolver ?? throw new ArgumentNullException(nameof(collisionResolver));
        _coordinateSystem = coordinateSystem ?? throw new ArgumentNullException(nameof(coordinateSystem));
    }

    /// <summary>
    /// Converts a gameplay position into the logical navigation cell that owns it.
    /// </summary>
    public Vector2I ArcadePixelToLogicalCell(Vector2I arcadePixelPos)
    {
        return _coordinateSystem.ArcadePixelToLogicalCell(arcadePixelPos);
    }

    /// <summary>
    /// Evaluates a one-pixel enemy step against the static maze and current gates.
    /// </summary>
    public PlayfieldStepResult EvaluateStep(
        Vector2I arcadePixelPos,
        Vector2I direction,
        PlayfieldCollisionProfile collisionProfile)
    {
        return _collisionResolver.EvaluateArcadePixelStep(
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
    public bool IsGateBlockingProbe(
        Vector2I arcadePixelPos,
        Vector2I direction,
        Vector2I probeLead)
    {
        // Static-wall lead stays at the plain one-pixel step so a wall probe at
        // the arcade gate offsets cannot short-circuit the gate detection.
        PlayfieldStepResult step = _collisionResolver.EvaluateArcadePixelStep(
            arcadePixelPos,
            direction,
            new PlayfieldCollisionProfile(Vector2I.Zero, probeLead));

        return step.Kind == PlayfieldStepKind.BlockedByGate;
    }
}
