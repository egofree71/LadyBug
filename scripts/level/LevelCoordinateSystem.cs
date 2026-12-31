using Godot;

/// <summary>
/// Converts between the coordinate spaces used by one Lady Bug level.
/// </summary>
/// <remarks>
/// Gameplay logic uses integer arcade-pixel coordinates relative to the maze
/// origin. Godot rendering uses scene-space floating-point positions. Logical
/// maze cells and gate pivots are higher-level board coordinates on top of the
/// arcade-pixel space.
///
/// Keeping these conversions in one small value object makes the level runtime
/// easier to read and avoids scattering cell-size / render-scale assumptions
/// through unrelated systems.
/// </remarks>
public sealed class LevelCoordinateSystem
{
    /// <summary>
    /// Logical cell size in original arcade pixels.
    /// </summary>
    public const int CellSizeArcade = 16;

    /// <summary>
    /// Player / collectible gameplay anchor inside one logical cell.
    /// </summary>
    /// <remarks>
    /// Enemies use a decision center one pixel higher; see EnemyMovementTuning.
    /// </remarks>
    public static readonly Vector2I GameplayAnchorArcade = new(8, 7);

    // Origin of the vertical mirror between gameplay Y and original player Y.
    private const int OriginalScreenYMirrorOrigin = 0xDD;

    private readonly int _renderScale;

    /// <summary>
    /// Creates a coordinate system for one level layout.
    /// </summary>
    /// <param name="renderScale">Scale factor from arcade pixels to Godot scene pixels.</param>
    public LevelCoordinateSystem(int renderScale)
    {
        _renderScale = renderScale;
    }

    /// <summary>
    /// Converts a player gameplay Y into the original mirrored screen Y, or back.
    /// </summary>
    /// <remarks>
    /// Gameplay Y grows downward from the top of the maze while the original
    /// runtime uses a mirrored vertical axis. The conversion is its own inverse.
    /// Callers that need 8-bit wrapping apply it themselves.
    /// </remarks>
    public static int MirrorOriginalScreenY(int y)
    {
        return OriginalScreenYMirrorOrigin - y;
    }

    /// <summary>
    /// Converts a logical maze cell into its gameplay arcade-pixel anchor.
    /// </summary>
    public Vector2I LogicalCellToArcadePixel(Vector2I cell)
    {
        return cell * CellSizeArcade + GameplayAnchorArcade;
    }

    /// <summary>
    /// Converts a gameplay arcade-pixel position back into the logical cell that
    /// owns that position.
    /// </summary>
    public Vector2I ArcadePixelToLogicalCell(Vector2I arcadePixel)
    {
        int halfCell = CellSizeArcade / 2;

        int x = FloorDiv(
            arcadePixel.X - GameplayAnchorArcade.X + halfCell,
            CellSizeArcade);

        int y = FloorDiv(
            arcadePixel.Y - GameplayAnchorArcade.Y + halfCell,
            CellSizeArcade);

        return new Vector2I(x, y);
    }

    /// <summary>
    /// Converts one logical gate pivot into an arcade-pixel pivot position.
    /// </summary>
    public Vector2I GatePivotToArcadePixel(Vector2I pivot)
    {
        return new Vector2I(
            pivot.X * CellSizeArcade,
            pivot.Y * CellSizeArcade);
    }

    /// <summary>
    /// Converts a gameplay arcade-pixel position into Godot scene coordinates.
    /// </summary>
    /// <param name="arcadePixel">Gameplay position in arcade pixels.</param>
    /// <param name="mazeSceneOrigin">Scene-space origin of the visual maze node.</param>
    public Vector2 ArcadePixelToScenePosition(Vector2I arcadePixel, Vector2 mazeSceneOrigin)
    {
        float x = mazeSceneOrigin.X + arcadePixel.X * _renderScale;
        float y = mazeSceneOrigin.Y + arcadePixel.Y * _renderScale;
        return new Vector2(x, y);
    }

    /// <summary>
    /// Converts an arcade-pixel delta into a Godot scene-space delta.
    /// </summary>
    public Vector2 ArcadeDeltaToSceneDelta(Vector2I arcadeDelta)
    {
        return new Vector2(
            arcadeDelta.X * _renderScale,
            arcadeDelta.Y * _renderScale);
    }

    /// <summary>
    /// Converts a logical cell directly into a Godot scene-space position.
    /// </summary>
    public Vector2 LogicalCellToScenePosition(Vector2I cell, Vector2 mazeSceneOrigin)
    {
        return ArcadePixelToScenePosition(
            LogicalCellToArcadePixel(cell),
            mazeSceneOrigin);
    }

    /// <summary>
    /// Converts one logical gate pivot directly into a Godot scene-space position.
    /// </summary>
    public Vector2 GatePivotToScenePosition(Vector2I pivot, Vector2 mazeSceneOrigin)
    {
        return ArcadePixelToScenePosition(
            GatePivotToArcadePixel(pivot),
            mazeSceneOrigin);
    }

    /// <summary>
    /// Computes floor division for integers, including negative values.
    /// </summary>
    private static int FloorDiv(int value, int divisor)
    {
        int quotient = value / divisor;
        int remainder = value % divisor;

        if (remainder != 0 && ((value < 0) != (divisor < 0)))
            quotient--;

        return quotient;
    }
}
