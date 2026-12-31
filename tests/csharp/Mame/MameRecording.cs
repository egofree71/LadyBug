using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using Godot;
using LadyBug.Gameplay.Enemies;
using LadyBug.Gameplay.Gates;

namespace LadyBug.Tests.Mame;

/// <summary>One enemy slot, in gameplay coordinates.</summary>
internal readonly record struct EnemyObservation(
    bool Active, bool Waiting, Vector2I Position, MonsterDir Direction);

/// <summary>One video frame, in gameplay coordinates.</summary>
internal sealed record MameSample
{
    public required int Index { get; init; }

    /// <summary>False while the arcade gameplay loop is paused (pickup popup).</summary>
    public required bool IsGameplayTick { get; init; }

    public required int PreferenceCounter { get; init; } // 61B9
    public required int SpeedAccumulator { get; init; }  // 61B5
    public required int FreezeSeconds { get; init; }     // 61E1, vegetable bonus
    public required int LifeSeconds { get; init; }       // 61B8
    public required int LifeTicks { get; init; }         // 61B8 and divider 61B6
    public required Vector2I PlayerPosition { get; init; }
    public required Vector2I PlayerDirection { get; init; }
    public required EnemyObservation[] Enemies { get; init; }
    public required MonsterDir[] Preferred { get; init; } // 61C4..61C7
    public required int[] ChaseTimers { get; init; }      // 61CE..61D1
    public required RotatingGateRuntimeState[] Gates { get; init; }
    public required MonsterDir[,] Allowed { get; init; }  // 6200 map, high nibble
    public required MonsterDir[,] Guidance { get; init; } // 6200 map, low nibble

    /// <summary>The board seen by enemies on the tick that follows this sample.</summary>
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
    private const string Schema = "mame-interactive-observation-v2";

    // Raw enemy byte: direction in the high nibble, and these two bits.
    private const int ActiveBit = 0x02;
    private const int WaitingBit = 0x01;

    /// <summary>
    /// Recordings used by the replay tests. To add one, gzip the JSONL file into
    /// Mame/Recordings and list it here with the level that was played. Give the last
    /// useful sample when the player lost the life before the end of the recording, and
    /// tell whether it started before the first enemy left the lair.
    /// </summary>
    public static IReadOnlyList<MameRecording> All { get; } = new[]
    {
        Load("20261230_221846_001", level: 1),
        Load("20261230_221904_002", level: 1),
        Load("20261231_182227_001", level: 1, lastSample: 426),
        Load("20261231_184306_001", level: 1, coversLifeStart: true),
        Load("20261231_182947_001", level: 2, lastSample: 960),
        Load("20261231_183021_003", level: 2, lastSample: 1215),
        Load("20261231_192134_001_legume", level: 2),
        Load("20261231_192349_003_level_3", level: 3, lastSample: 2332),
        Load("20261231_192643_005_level_4", level: 4, lastSample: 990),
        Load("20261231_193412_001_level_5", level: 5),
        Load("20261231_222736_001_level_6", level: 6)
    };

    private MameRecording(string name, int level, IReadOnlyList<MameSample> samples, bool coversLifeStart)
    {
        Name = name;
        Level = level;
        Samples = samples;
        CoversLifeStart = coversLifeStart;
    }

    public string Name { get; }
    public int Level { get; }
    public IReadOnlyList<MameSample> Samples { get; }

    /// <summary>True when recording started before the first enemy left the lair.</summary>
    public bool CoversLifeStart { get; }

    /// <summary>
    /// True when preferences are derived from the player on this tick, false when the
    /// arcade uses the Z80 R register. The 61B9 threshold depends on the level parity.
    /// </summary>
    public bool IsDeterministic(MameSample sample) =>
        sample.PreferenceCounter >= (Level % 2 != 0 ? 0x90 : 0x24);

    /// <summary>Consecutive samples around each arcade gameplay tick.</summary>
    public IEnumerable<(MameSample Previous, MameSample Current)> GameplayTicks() =>
        Samples.Zip(Samples.Skip(1)).Where(pair => pair.Second.IsGameplayTick);

    private static MameRecording Load(string name, int level, int? lastSample = null, bool coversLifeStart = false)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Mame", "Recordings",
            $"observation_interactive_{name}.jsonl.gz");
        using var reader = new StreamReader(new GZipStream(File.OpenRead(path), CompressionMode.Decompress));

        List<MameSample> samples = new();
        GateDefinition[]? gates = null;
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
                    Require(gates == null, name, "unexpected start record");
                    Require(record.GetProperty("schema").GetString() == Schema, name, $"schema is not {Schema}");
                    int borderPeriod = HexByte(record.GetProperty("ram6000_62AF").GetString()!, BorderPeriodOffset);
                    Require(borderPeriod == EnemyReleaseBorderTimer.GetTicksPerTileForLevel(level), name,
                        $"border period {borderPeriod} does not match level {level}");
                    gates = record.GetProperty("gates").EnumerateArray().Select(gate => new GateDefinition(
                        gate.GetProperty("id").GetInt32(),
                        new Vector2I(gate.GetProperty("x").GetInt32(), gate.GetProperty("y").GetInt32()))).ToArray();
                    break;

                case "frame":
                    int frame = record.GetProperty("mameFrame").GetInt32();
                    if (samples.Count == 0)
                    {
                        firstFrame = frame;
                        RequireSprites(record, level, name);
                    }

                    Require(gates != null &&
                            record.GetProperty("tick").GetInt32() == samples.Count &&
                            frame == firstFrame + samples.Count,
                        name, $"sample {samples.Count} is not consecutive");
                    samples.Add(ReadSample(record, gates!, samples.LastOrDefault(), name));
                    break;

                case "end":
                    // Loading a state also ends a recording; what precedes remains valid
                    // when the last useful sample is given.
                    string reason = record.GetProperty("reason").GetString()!;
                    Require(record.GetProperty("samples").GetInt32() == samples.Count &&
                            (reason == "key" || reason == "state_load" && lastSample != null),
                        name, $"incomplete recording ({reason})");
                    ended = true;
                    break;
            }
        }

        Require(ended, name, "missing end record");
        Require(lastSample is null || lastSample < samples.Count, name, "last sample out of range");
        return new MameRecording(name, level, samples.Take(lastSample + 1 ?? samples.Count).ToArray(), coversLifeStart);
    }

    private static MameSample ReadSample(
        JsonElement data, GateDefinition[] gates, MameSample? previous, string name)
    {
        JsonElement player = data.GetProperty("player");
        JsonElement work = data.GetProperty("enemyWork");
        JsonElement timers = data.GetProperty("timers");
        string gateTiles = data.GetProperty("gates").GetString()!;
        string map = data.GetProperty("maze6200_62AF").GetString()!;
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
            SpeedAccumulator = Hex(timers, "61B5"),
            FreezeSeconds = Hex(timers, "61E1"),
            LifeSeconds = Hex(timers, "61B8"),
            LifeTicks = Hex(timers, "61B8") * 60 + 60 - Hex(timers, "61B6"),
            PlayerPosition = ArcadeFrame.PlayerPosition(Hex(player, "x"), Hex(player, "y")),
            PlayerDirection = ArcadeFrame.Directions(Hex(player, "currentDir")).ToVector(),
            Enemies = data.GetProperty("enemies").EnumerateArray().Select(ReadEnemy).ToArray(),
            Preferred = HexArray(work, "preferred").Select(ArcadeFrame.Directions).ToArray(),
            ChaseTimers = HexArray(work, "chaseTimers").ToArray(),
            Gates = gates.Select((gate, slot) =>
                ReadGate(gate, HexByte(gateTiles, slot), previous?.Gates[slot], name, index)).ToArray(),
            Allowed = ReadMap(map, size, value => value >> 4),
            Guidance = ReadMap(map, size, value => value & 0x0F)
        };
    }

    // An empty slot can keep the sprite of the previous level.
    private static void RequireSprites(JsonElement data, int level, string name)
    {
        int slot = 0;
        foreach (JsonElement enemy in data.GetProperty("enemies").EnumerateArray())
        {
            int raw = Hex(enemy, "raw"), sprite = Hex(enemy, "sprite");
            Require((raw & (ActiveBit | WaitingBit)) == 0 ||
                    sprite == EnemyLevelCatalog.GetEnemySpriteInfo(level, slot).SpriteCode,
                name, $"enemy sprite {sprite:X2} does not match level {level}");
            slot++;
        }
    }

    private static EnemyObservation ReadEnemy(JsonElement enemy)
    {
        int raw = Hex(enemy, "raw");
        return new EnemyObservation(
            (raw & ActiveBit) != 0,
            (raw & WaitingBit) != 0,
            ArcadeFrame.EnemyPosition(Hex(enemy, "x"), Hex(enemy, "y")),
            ArcadeFrame.Directions(raw >> 4));
    }

    private static RotatingGateRuntimeState ReadGate(
        GateDefinition gate, int tile, RotatingGateRuntimeState? previous, string name, int sample)
    {
        // Diagonal tiles are displayed for one frame. The player turned the gate during
        // that tick, so enemies meet the turning gate on the next one.
        if (tile is 0x42 or 0x48)
        {
            Require(previous != null, name, $"sample {sample}: gate already turning");
            return previous!.IsRotating ? previous : Turn(previous, tile == 0x48);
        }

        Require(tile is 0x36 or 0x3E, name, $"sample {sample}: unknown gate tile {tile:X2}");
        return new RotatingGateRuntimeState(gate.Id, gate.Pivot,
            tile == 0x36 ? GateLogicalState.BlocksVertical : GateLogicalState.BlocksHorizontal);
    }

    // Pushes a copy of the gate from a side that displays the recorded diagonal.
    private static RotatingGateRuntimeState Turn(RotatingGateRuntimeState gate, bool slash)
    {
        var turning = new RotatingGateRuntimeState(gate.Id, gate.Pivot, gate.LogicalState);
        if (gate.LogicalState == GateLogicalState.BlocksVertical)
            turning.TryBeginPush(Vector2I.Up, slash ? GateContactHalf.Right : GateContactHalf.Left);
        else
            turning.TryBeginPush(Vector2I.Right, slash ? GateContactHalf.Top : GateContactHalf.Bottom);
        return turning;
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

    private readonly record struct GateDefinition(int Id, Vector2I Pivot);

    private readonly record struct MazeSize(int Width, int Height);
}
