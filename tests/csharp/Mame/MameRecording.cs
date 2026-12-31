using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using Godot;
using LadyBug.Gameplay.Enemies;
using LadyBug.Gameplay.Gates;

namespace LadyBug.Tests.Mame;

/// <summary>One enemy slot, in gameplay coordinates.</summary>
internal readonly record struct EnemyObservation(bool Active, Vector2I Position, MonsterDir Direction);

/// <summary>One video frame, in gameplay coordinates.</summary>
internal sealed record MameSample
{
    public required int Index { get; init; }

    /// <summary>False while the arcade gameplay loop is paused (pickup popup).</summary>
    public required bool IsGameplayTick { get; init; }

    public required int PreferenceCounter { get; init; } // 61B9
    public required int LifeSeconds { get; init; }       // 61B8
    public required Vector2I PlayerPosition { get; init; }
    public required Vector2I PlayerDirection { get; init; }
    public required EnemyObservation[] Enemies { get; init; }
    public required MonsterDir[] Preferred { get; init; } // 61C4..61C7
    public required int[] ChaseTimers { get; init; }      // 61CE..61D1
    public required RotatingGateRuntimeState[] Gates { get; init; }
    public required MonsterDir[,] Allowed { get; init; }  // 6200 map, high nibble
    public required MonsterDir[,] Guidance { get; init; } // 6200 map, low nibble

    public TestBoard CreateBoard() => new(TestBoard.GameMaze, Gates);

    public MonsterEntity[] CreateEnemies() => Enemies.Select((enemy, slot) => new MonsterEntity(slot)
    {
        ArcadePixelPos = enemy.Position,
        Direction = enemy.Direction,
        PreferredDirection = Preferred[slot],
        ChaseTimer = ChaseTimers[slot],
        MovementActive = enemy.Active,
        CollisionActive = enemy.Active
    }).ToArray();
}

/// <summary>
/// Reads one recording made by tools/mame/mame_interactive_observation.lua.
/// Incomplete or discontinuous recordings are rejected.
/// </summary>
internal sealed class MameRecording
{
    private const int NavigationStride = 16; // 6200..62AF: 16 bytes per maze row
    private const int BorderPeriodOffset = 0xAB; // 60AB in the RAM dump starting at 6000

    /// <summary>
    /// Recordings used by the replay tests. To add one, gzip the JSONL file into
    /// Mame/Recordings and list it here with the level that was played.
    /// </summary>
    public static IReadOnlyList<MameRecording> All { get; } = new[]
    {
        Load("20261230_221846_001", level: 1),
        Load("20261230_221904_002", level: 1)
    };

    private MameRecording(string name, int level, IReadOnlyList<MameSample> samples)
    {
        Name = name;
        Level = level;
        Samples = samples;
    }

    public string Name { get; }
    public int Level { get; }
    public IReadOnlyList<MameSample> Samples { get; }

    /// <summary>Consecutive samples around each arcade gameplay tick.</summary>
    public IEnumerable<(MameSample Previous, MameSample Current)> GameplayTicks() =>
        Samples.Zip(Samples.Skip(1)).Where(pair => pair.Second.IsGameplayTick);

    private static MameRecording Load(string name, int level)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Mame", "Recordings",
            $"observation_interactive_{name}.jsonl.gz");
        using var reader = new StreamReader(new GZipStream(File.OpenRead(path), CompressionMode.Decompress));

        List<MameSample> samples = new();
        int firstFrame = 0;
        bool ended = false;

        while (reader.ReadLine() is { } line)
        {
            Require(!ended, name, "data after the end record");
            using JsonDocument document = JsonDocument.Parse(line);
            JsonElement record = document.RootElement;

            switch (record.GetProperty("type").GetString())
            {
                case "start":
                    Require(samples.Count == 0, name, "unexpected start record");
                    JsonElement initial = record.GetProperty("initial");
                    int borderPeriod = HexByte(initial.GetProperty("ram6000_62AF").GetString()!, BorderPeriodOffset);
                    Require(borderPeriod == EnemyReleaseBorderTimer.GetTicksPerTileForLevel(level), name,
                        $"border period {borderPeriod} does not match level {level}");
                    firstFrame = initial.GetProperty("tick0").GetProperty("mameFrame").GetInt32();
                    samples.Add(ReadSample(initial.GetProperty("tick0"), null, name));
                    break;

                case "frame":
                    JsonElement data = record.GetProperty("data");
                    Require(samples.Count > 0 &&
                            data.GetProperty("tick").GetInt32() == samples.Count &&
                            data.GetProperty("mameFrame").GetInt32() == firstFrame + samples.Count,
                        name, $"sample {samples.Count} is not consecutive");
                    samples.Add(ReadSample(data, samples[^1], name));
                    break;

                case "end":
                    Require(record.GetProperty("samples").GetInt32() == samples.Count &&
                            record.GetProperty("reason").GetString() == "key",
                        name, "incomplete recording");
                    ended = true;
                    break;
            }
        }

        Require(ended, name, "missing end record");
        return new MameRecording(name, level, samples);
    }

    private static MameSample ReadSample(JsonElement data, MameSample? previous, string name)
    {
        JsonElement player = data.GetProperty("player");
        JsonElement work = data.GetProperty("enemyWork");
        JsonElement timers = data.GetProperty("timers");
        string map = data.GetProperty("logicalMaze6200_62AF").GetString()!;
        MazeSize size = new(TestBoard.GameMaze.Width, TestBoard.GameMaze.Height);

        // The byte counter 61B9 decrements exactly once per gameplay tick.
        int counter = Hex(timers, "61B9");
        int elapsed = previous == null ? 0 : (previous.PreferenceCounter - counter) & 0xFF;
        int index = data.GetProperty("tick").GetInt32();
        Require(elapsed <= 1, name, $"sample {index} spans several gameplay ticks");

        return new MameSample
        {
            Index = index,
            IsGameplayTick = elapsed == 1,
            PreferenceCounter = counter,
            LifeSeconds = Hex(timers, "61B8"),
            PlayerPosition = ArcadeFrame.PlayerPosition(Hex(player, "x"), Hex(player, "y")),
            PlayerDirection = ArcadeFrame.Directions(Hex(player, "currentDir")).ToVector(),
            Enemies = data.GetProperty("enemies").EnumerateArray().Select(enemy => new EnemyObservation(
                enemy.GetProperty("collisionActive").GetBoolean(),
                ArcadeFrame.EnemyPosition(Hex(enemy, "x"), Hex(enemy, "y")),
                ArcadeFrame.Directions(Hex(enemy, "dir")))).ToArray(),
            Preferred = HexArray(work, "preferred").Select(ArcadeFrame.Directions).ToArray(),
            ChaseTimers = HexArray(work, "chaseTimers").ToArray(),
            Gates = data.GetProperty("gates").EnumerateArray()
                .Select((gate, slot) => ReadGate(gate, previous?.Gates[slot], name, index)).ToArray(),
            Allowed = ReadMap(map, size, value => value >> 4),
            Guidance = ReadMap(map, size, value => value & 0x0F)
        };
    }

    private static RotatingGateRuntimeState ReadGate(
        JsonElement gate, RotatingGateRuntimeState? previous, string name, int sample)
    {
        JsonElement pivot = gate.GetProperty("pivot");

        // The diagonal tiles are displayed for one frame before the arcade updates
        // its navigation map: the gate still blocks its previous axis.
        GateLogicalState? state = gate.GetProperty("tile").GetString() switch
        {
            "36" => GateLogicalState.BlocksVertical,
            "3E" => GateLogicalState.BlocksHorizontal,
            "42" or "48" => previous?.LogicalState,
            _ => null
        };
        Require(state != null, name, $"sample {sample}: unknown gate state");

        return new RotatingGateRuntimeState(
            gate.GetProperty("godotGateId").GetInt32(),
            new Vector2I(pivot.GetProperty("x").GetInt32(), pivot.GetProperty("y").GetInt32()),
            state!.Value);
    }

    private static MonsterDir[,] ReadMap(string hex, MazeSize size, Func<int, int> nibble)
    {
        var map = new MonsterDir[size.Width, size.Height];
        for (int y = 0; y < size.Height; y++)
            for (int x = 0; x < size.Width; x++)
                map[x, y] = ArcadeFrame.Directions(nibble(HexByte(hex, y * NavigationStride + x)));
        return map;
    }

    private static int HexByte(string hex, int offset) =>
        int.Parse(hex.AsSpan(offset * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    private static int Hex(JsonElement element, string property) =>
        HexByte(element.GetProperty(property).GetString()!, 0);

    private static IEnumerable<int> HexArray(JsonElement element, string property) =>
        element.GetProperty(property).EnumerateArray().Select(value => HexByte(value.GetString()!, 0));

    private static void Require(bool condition, string name, string problem)
    {
        if (!condition)
            throw new InvalidDataException($"MAME recording {name}: {problem}.");
    }

    private readonly record struct MazeSize(int Width, int Height);
}
