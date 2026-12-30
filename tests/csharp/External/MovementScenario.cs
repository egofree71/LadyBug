using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;
using LadyBug.Gameplay;
using LadyBug.Gameplay.Enemies;
using LadyBug.Gameplay.Gates;
using LadyBug.Gameplay.Maze;

namespace LadyBug.Tests.External;

// Input only: an explicitly authored controlled scenario starting at the
// existing C# simulation reset boundary. Not an arcade-state importer.
internal sealed class MovementScenario
{
    public MovementScenario() { }

    public required int Version { get; init; }
    public required string Initialization { get; init; }
    public required string ReferenceSource { get; init; }
    public required string AlignmentDescription { get; init; }
    public required int Level { get; init; }
    public required bool HardSpeed { get; init; }
    public required bool HardChase { get; init; }
    public required MazeDataFile Board { get; init; }
    public required InitialGate[] Gates { get; init; }
    public required InitialEnemy[] Enemies { get; init; }
    public required MovementStep[] Steps { get; init; }
}

internal sealed class InitialGate
{
    public InitialGate() { }

    public required int Id { get; init; }
    public required int X { get; init; }
    public required int Y { get; init; }
    public required GateLogicalState LogicalState { get; init; }
}

internal sealed class InitialEnemy
{
    public InitialEnemy() { }

    public required int Slot { get; init; }
    public required int X { get; init; }
    public required int Y { get; init; }
    public required MonsterDir Direction { get; init; }
    public required MonsterDir PreferredDirection { get; init; }
    public required bool MovementActive { get; init; }
    public required bool CollisionActive { get; init; }
}

internal sealed class MovementStep
{
    public MovementStep() { }

    public required int X { get; init; }
    public required int Y { get; init; }
    public required MonsterDir Direction { get; init; }
    public GatePush[] GatePushes { get; init; } = Array.Empty<GatePush>();
    public ActivityChange[] ActivityChanges { get; init; } = Array.Empty<ActivityChange>();
}

internal sealed class GatePush
{
    public GatePush() { }

    public required int Id { get; init; }
    public required MonsterDir Direction { get; init; }
    public required GateContactHalf ContactHalf { get; init; }
}

internal sealed class ActivityChange
{
    public ActivityChange() { }

    public required int Slot { get; init; }
    public required bool MovementActive { get; init; }
    public required bool CollisionActive { get; init; }
}

// Output only: intentionally compatible with the previously delivered
// positional comparison tool. A sample index is not automatically a MAME tick.
internal sealed class PositionFrame
{
    public PositionFrame() { }

    public required int Sample { get; init; }
    public required PositionValue[] Enemies { get; init; }
}

internal sealed class PositionValue
{
    public PositionValue() { }

    public required int Slot { get; init; }
    public required bool CollisionActive { get; init; }
    public required int X { get; init; }
    public required int Y { get; init; }
}

internal static class ScenarioFiles
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    public static T Read<T>(string path) where T : class =>
        JsonSerializer.Deserialize<T>(File.ReadAllText(path), JsonOptions)
            ?? throw new InvalidDataException($"Null JSON document: {path}");

    public static void WriteActual(string path, IReadOnlyList<PositionFrame> frames)
    {
        // The callers supply a build-output path, never an expected file.
        using var writer = new StreamWriter(path);
        writer.WriteLine("[");
        for (int i = 0; i < frames.Count; i++)
        {
            writer.Write("  ");
            writer.Write(JsonSerializer.Serialize(frames[i], JsonOptions));
            writer.WriteLine(i + 1 < frames.Count ? "," : "");
        }
        writer.WriteLine("]");
    }
}

internal static class MovementScenarioRunner
{
    public static PositionFrame[] Run(MovementScenario scenario)
    {
        Validate(scenario);

        bool oldSpeed = EnemySpeedSystem.UseHardSpeedTable;
        bool oldChase = EnemyChaseSystem.UseHardChaseTable;
        try
        {
            EnemySpeedSystem.UseHardSpeedTable = scenario.HardSpeed;
            EnemyChaseSystem.UseHardChaseTable = scenario.HardChase;

            var maze = MazeGrid.FromDataFile(scenario.Board);
            var gates = GateSystem.FromRuntimeStates(scenario.Gates.Select(g =>
                new RotatingGateRuntimeState(g.Id, new Vector2I(g.X, g.Y), g.LogicalState)));
            var field = new ControlledPlayfield(maze, gates);
            var simulation = new EnemyMovementSimulation(field, maze, gates, scenario.Level);

            // Entity state is supplied once. Expected positions are not available
            // anywhere inside this runner and cannot affect the simulation.
            var enemies = scenario.Enemies.OrderBy(e => e.Slot).Select(e => new MonsterEntity(e.Slot)
            {
                ArcadePixelPos = new Vector2I(e.X, e.Y),
                Direction = e.Direction,
                PreferredDirection = e.PreferredDirection,
                MovementActive = e.MovementActive,
                CollisionActive = e.CollisionActive
            }).ToArray();
            simulation.Reset();

            var frames = new List<PositionFrame> { Snapshot(0, enemies) };
            foreach (var step in scenario.Steps)
            {
                int sample = frames.Count;
                gates.AdvanceOneTick();
                foreach (var push in step.GatePushes)
                {
                    Require(gates.TryPush(push.Id, push.Direction.ToVector(), push.ContactHalf),
                        $"Sample {sample}: gate {push.Id} rejected the prescribed push.");
                }
                foreach (var change in step.ActivityChanges)
                {
                    enemies[change.Slot].MovementActive = change.MovementActive;
                    enemies[change.Slot].CollisionActive = change.CollisionActive;
                }

                simulation.AdvanceOneTick(enemies, new Vector2I(step.X, step.Y), step.Direction.ToVector());
                frames.Add(Snapshot(sample, enemies));
            }
            return frames.ToArray();
        }
        finally
        {
            EnemySpeedSystem.UseHardSpeedTable = oldSpeed;
            EnemyChaseSystem.UseHardChaseTable = oldChase;
        }
    }

    public static void Validate(MovementScenario s)
    {
        Require(s.Version == 1, "Unsupported scenario version.");
        Require(s.Initialization == "csharp-reset", "Only a known C# reset state is supported.");
        Require(!string.IsNullOrWhiteSpace(s.ReferenceSource), "Missing independent reference source.");
        Require(!string.IsNullOrWhiteSpace(s.AlignmentDescription), "Missing alignment description.");
        Require(s.Level > 0, "Level must be positive.");
        Require(s.Board is not null && s.Board.Width is > 0 and <= 128 &&
                s.Board.Height is > 0 and <= 128 && s.Board.Cells is not null &&
                s.Board.Cells.Length == s.Board.Width * s.Board.Height &&
                s.Board.Cells.All(value => value is >= 0 and <= 15), "Invalid controlled maze.");
        Require(s.Gates is not null && s.Gates.All(g => g is not null), "Missing or invalid gates.");
        var gateIds = new HashSet<int>();
        var pivots = new HashSet<(int, int)>();
        foreach (var gate in s.Gates)
        {
            Require(gate.Id >= 0 && gateIds.Add(gate.Id), "Invalid or duplicate gate id.");
            Require(gate.X > 0 && gate.X < s.Board.Width &&
                    gate.Y > 0 && gate.Y < s.Board.Height &&
                    pivots.Add((gate.X, gate.Y)), "Invalid or duplicate internal gate pivot.");
            Require(Enum.IsDefined(gate.LogicalState), "Invalid gate state.");
        }

        Require(s.Enemies is not null && s.Enemies.Length == 4 &&
                s.Enemies.All(e => e is not null) &&
                s.Enemies.Select(e => e.Slot).OrderBy(id => id).SequenceEqual(new[] { 0, 1, 2, 3 }),
                "Expected all four distinct enemy slots (including inactive ones).");
        foreach (var enemy in s.Enemies)
        {
            Require(Inside(s.Board, enemy.X, enemy.Y), $"Slot {enemy.Slot}: position outside controlled maze.");
            Require(IsDirection(enemy.Direction, allowNone: true) &&
                    IsDirection(enemy.PreferredDirection, allowNone: true),
                    $"Slot {enemy.Slot}: invalid direction.");
        }

        Require(s.Steps is not null && s.Steps.Length > 0, "No simulation updates specified.");
        for (int i = 0; i < s.Steps.Length; i++)
        {
            var step = s.Steps[i];
            string context = $"Sample {i + 1}";
            Require(step is not null && Inside(s.Board, step.X, step.Y), $"{context}: invalid player position.");
            Require(IsDirection(step.Direction, allowNone: true), $"{context}: invalid player direction.");
            Require(step.GatePushes is not null && step.GatePushes.All(p => p is not null) &&
                    step.GatePushes.Select(p => p.Id).Distinct().Count() == step.GatePushes.Length,
                    $"{context}: missing or duplicate gate actions.");
            foreach (var push in step.GatePushes)
            {
                Require(gateIds.Contains(push.Id) && IsDirection(push.Direction, allowNone: false) &&
                        Enum.IsDefined(push.ContactHalf), $"{context}: invalid gate action.");
            }
            Require(step.ActivityChanges is not null &&
                    step.ActivityChanges.All(a => a is not null && a.Slot is >= 0 and < 4) &&
                    step.ActivityChanges.Select(a => a.Slot).Distinct().Count() == step.ActivityChanges.Length,
                    $"{context}: invalid or duplicate activity changes.");
        }
    }

    private static bool Inside(MazeDataFile board, int x, int y) =>
        x >= 0 && y >= 0 && x < board.Width * ControlledPlayfield.CellSize &&
        y < board.Height * ControlledPlayfield.CellSize;

    private static bool IsDirection(MonsterDir dir, bool allowNone) =>
        dir is MonsterDir.Left or MonsterDir.Right or MonsterDir.Up or MonsterDir.Down
        || (allowNone && dir == MonsterDir.None);

    private static void Require([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool condition,
        string message)
    {
        if (!condition)
            throw new InvalidDataException(message);
    }

    private static PositionFrame Snapshot(int sample, MonsterEntity[] enemies) => new()
    {
        Sample = sample,
        Enemies = enemies.Select(e => new PositionValue
        {
            Slot = e.Id,
            CollisionActive = e.CollisionActive,
            X = e.ArcadePixelPos.X,
            Y = e.ArcadePixelPos.Y
        }).ToArray()
    };

    // The same independently defined geometry convention as the existing
    // integration tests. Does not import or transform an emulator's playfield.
    private sealed class ControlledPlayfield : IEnemyMovementEnvironment
    {
        public const int CellSize = 16;
        private readonly PlayfieldCollisionResolver _resolver;

        public ControlledPlayfield(MazeGrid maze, GateSystem gates) =>
            _resolver = new PlayfieldCollisionResolver(
                maze, gates, ArcadePixelToLogicalCell, pivot => pivot * CellSize);

        public Vector2I ArcadePixelToLogicalCell(Vector2I position) =>
            new((int)Math.Floor(position.X / (double)CellSize),
                (int)Math.Floor(position.Y / (double)CellSize));

        public PlayfieldStepResult EvaluateArcadePixelStepWithGates(
            Vector2I position, Vector2I direction, PlayfieldCollisionProfile profile) =>
            _resolver.EvaluateArcadePixelStep(position, direction, profile);

        public bool IsGateBlockingEnemyProbe(Vector2I position, Vector2I direction, Vector2I lead) =>
            _resolver.EvaluateArcadePixelStep(position, direction, new PlayfieldCollisionProfile(
                Vector2I.Zero, lead)).Kind == PlayfieldStepKind.BlockedByGate;
    }
}
