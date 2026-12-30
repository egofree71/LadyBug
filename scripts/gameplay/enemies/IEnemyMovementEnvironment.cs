using Godot;
using LadyBug.Gameplay;

namespace LadyBug.Gameplay.Enemies;

/// <summary>
/// Gameplay geometry and collision queries required by enemy movement.
/// The environment does not own or update enemy state.
/// </summary>
public interface IEnemyMovementEnvironment
{
    /// <summary>Converts a gameplay position into a logical navigation cell.</summary>
    Vector2I ArcadePixelToLogicalCell(Vector2I arcadePixelPos);

    /// <summary>Evaluates a movement step against the current playfield.</summary>
    PlayfieldStepResult EvaluateArcadePixelStepWithGates(
        Vector2I arcadePixelPos,
        Vector2I direction,
        PlayfieldCollisionProfile collisionProfile);

    /// <summary>Reports whether a gate blocks movement at the supplied probe.</summary>
    bool IsGateBlockingEnemyProbe(
        Vector2I arcadePixelPos,
        Vector2I direction,
        Vector2I probeLead);
}
