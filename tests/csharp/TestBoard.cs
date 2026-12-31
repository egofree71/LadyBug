using System.Text.Json;
using Godot;
using LadyBug.Gameplay;
using LadyBug.Gameplay.Enemies;
using LadyBug.Gameplay.Gates;
using LadyBug.Gameplay.Maze;

namespace LadyBug.Tests;

/// <summary>
/// Wires the production playfield classes the way Level does, without a scene.
/// Contains no geometry or movement rule of its own.
/// </summary>
internal sealed class TestBoard
{
    // Render scale only affects scene coordinates, which the tests never use.
    private static readonly LevelCoordinateSystem Coordinates = new(renderScale: 1);

    public TestBoard(MazeGrid maze, IEnumerable<RotatingGateRuntimeState> gates)
    {
        Maze = maze;
        Gates = GateSystem.FromRuntimeStates(gates);
        Playfield = new EnemyPlayfield(
            new PlayfieldCollisionResolver(Maze, Gates, Coordinates), Gates, Coordinates);
        Navigation = new EnemyNavigationGrid(Maze.Width, Maze.Height);
        RebuildNavigation();
    }

    /// <summary>The maze shipped with the game (data/maze.json).</summary>
    public static MazeGrid GameMaze { get; } = MazeGrid.FromDataFile(
        JsonSerializer.Deserialize<MazeDataFile>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "maze.json")))!);

    public MazeGrid Maze { get; }
    public GateSystem Gates { get; }
    public EnemyPlayfield Playfield { get; }
    public EnemyNavigationGrid Navigation { get; }

    public void RebuildNavigation() => Navigation.RebuildAllowedDirections(Maze, Gates);
}
