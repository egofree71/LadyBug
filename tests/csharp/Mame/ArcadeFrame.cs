using Godot;
using LadyBug.Gameplay.Enemies;

namespace LadyBug.Tests.Mame;

/// <summary>
/// Converts raw arcade values into the project's gameplay frame.
/// </summary>
/// <remarks>
/// The arcade vertical axis is mirrored relative to gameplay coordinates, so the
/// raw direction bits 02 and 08 mean down and up on screen. The mirror origin and
/// both anchors come from production code; only the direction swap is stated here.
/// </remarks>
internal static class ArcadeFrame
{
    // Both actors use raw Y low nibble 6 at a cell center, but the project anchors
    // the player at 7 and enemies at 6.
    private static readonly int EnemyAnchorOffsetY =
        EnemyMovementTuning.DecisionCenterYLowNibble - LevelCoordinateSystem.GameplayAnchorArcade.Y;

    public static Vector2I PlayerPosition(int rawX, int rawY) =>
        new(rawX, LevelCoordinateSystem.MirrorOriginalScreenY(rawY));

    public static Vector2I EnemyPosition(int rawX, int rawY) =>
        PlayerPosition(rawX, rawY) + new Vector2I(0, EnemyAnchorOffsetY);

    /// <summary>Converts one raw direction, or a mask of raw directions.</summary>
    public static MonsterDir Directions(int rawBits)
    {
        MonsterDir result = MonsterDir.None;
        if ((rawBits & 0x01) != 0) result |= MonsterDir.Left;
        if ((rawBits & 0x02) != 0) result |= MonsterDir.Down;
        if ((rawBits & 0x04) != 0) result |= MonsterDir.Right;
        if ((rawBits & 0x08) != 0) result |= MonsterDir.Up;
        return result;
    }
}
