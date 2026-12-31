using System;
using Godot;
using LadyBug.Gameplay;
using LadyBug.Gameplay.Gates;

namespace LadyBug.Gameplay.Enemies;

/// <summary>
/// Gameplay geometry and collision queries used by enemy movement.
/// </summary>
/// <remarks>
/// Scene-independent: it only combines the level coordinate system, the runtime
/// gates and the playfield collision resolver shared with the player. It does not own or
/// update enemies, gates or the maze.
/// </remarks>
public sealed class EnemyPlayfield
{
    // Original background tile size in arcade pixels.
    private const int TileSizeArcade = 8;

    // Mirrored screen row, in 16-pixel units, of the first logical maze row.
    private const int TopMazeScreenRow = 13;

    // Top-left pixel of the gate center tile relative to the gate pivot, in enemy
    // coordinates. Tile rows start three pixels above the pivot.
    private static readonly Vector2I GateCenterTileOrigin = new(0, -3);

    private readonly PlayfieldCollisionResolver _collisionResolver;
    private readonly GateSystem _gateSystem;
    private readonly LevelCoordinateSystem _coordinateSystem;

    /// <summary>
    /// Creates the enemy view of one active playfield.
    /// </summary>
    /// <param name="collisionResolver">Static maze and rotating-gate collision rules.</param>
    /// <param name="gateSystem">Runtime gates of the same playfield.</param>
    /// <param name="coordinateSystem">Coordinate conversions of the same playfield.</param>
    public EnemyPlayfield(
        PlayfieldCollisionResolver collisionResolver,
        GateSystem gateSystem,
        LevelCoordinateSystem coordinateSystem)
    {
        _collisionResolver = collisionResolver ?? throw new ArgumentNullException(nameof(collisionResolver));
        _gateSystem = gateSystem ?? throw new ArgumentNullException(nameof(gateSystem));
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
    /// Gets the cell that chasing enemies aim at for one player position.
    /// </summary>
    /// <remarks>
    /// The arcade divides the mirrored screen Y by 16, so Lady Bug enters the next row one
    /// pixel earlier than with <see cref="ArcadePixelToLogicalCell"/> when moving down,
    /// and one pixel later when moving up.
    /// </remarks>
    public static Vector2I GetChaseTargetCell(Vector2I playerArcadePixelPos)
    {
        int screenRow = LevelCoordinateSystem.MirrorOriginalScreenY(playerArcadePixelPos.Y) >> 4;
        return new Vector2I(playerArcadePixelPos.X >> 4, TopMazeScreenRow - screenRow);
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
    /// Returns whether a pixel is covered by the diagonal arm of a gate being turned.
    /// </summary>
    /// <param name="arcadePixel">Probed pixel, in enemy gameplay coordinates.</param>
    /// <remarks>
    /// Used by the enemy forced-reversal rule (arcade routine 0x4189). The arcade
    /// reacts to the transient diagonal gate tiles only: an arm occupies the two
    /// opposite corner tiles around the gate center tile. A gate at rest never
    /// matches, whatever its orientation.
    /// </remarks>
    public bool IsTurningGateArmAt(Vector2I arcadePixel)
    {
        foreach (RotatingGateRuntimeState gate in _gateSystem.Gates)
        {
            if (!gate.IsRotating)
                continue;

            Vector2I offset = arcadePixel
                - _coordinateSystem.GatePivotToArcadePixel(gate.Pivot)
                - GateCenterTileOrigin;
            int column = Mathf.FloorToInt(offset.X / (float)TileSizeArcade);
            int row = Mathf.FloorToInt(offset.Y / (float)TileSizeArcade);

            if (Math.Abs(column) != 1 || Math.Abs(row) != 1)
                continue;

            // '/' covers bottom-left and top-right, '\\' the two other corners.
            bool isSlashCorner = column != row;
            if (isSlashCorner == (gate.TurningVisual == GateTurningVisual.Slash))
                return true;
        }

        return false;
    }
}
