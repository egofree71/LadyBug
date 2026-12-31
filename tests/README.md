# Tests

C# regression tests for the enemy engine. They run without Godot or MAME, on the
real game assembly and the real `data/maze.json`. Test code never ships with the
game: `LadyBug.csproj` excludes `tests/`, and `.gdignore` hides it from Godot.

```powershell
dotnet build .\LadyBug.csproj
dotnet test .\tests\csharp\LadyBug.Tests.csproj
```

Requires the .NET 8 SDK and access to NuGet for the first restore.

## Contents

| File | Role |
| --- | --- |
| `csharp/MameReplayTests.cs` | Replays MAME recordings against the engine |
| `csharp/EnemyMovementRulesTests.cs` | Movement rules the recordings do not exercise |
| `csharp/EnemyTimingRulesTests.cs` | Documented speed, chase and preference timing |
| `csharp/EnemyReleaseBorderTimerTests.cs` | Border timer |
| `csharp/TestBoard.cs`, `EnemyTickComposition.cs`, `LifeClocks.cs` | Wiring of production classes |
| `csharp/Mame/` | Recording reader, recordings, documented divergences |
| `tools/mame/mame_interactive_observation.lua` | MAME recorder |

## Documented divergences

`csharp/Mame/known-divergences.txt` lists every known difference between the arcade
and the C# engine; `doc/enemy_movement_mame_divergences.md` explains them.

A replay test fails in two cases:

- **New** line: a regression, or an intended change of behavior.
- **No longer observed** line: a fix. Delete the line in the same commit.

The failure message prints lines in the format of the file. Green therefore means
"the engine behaves as documented", not "the engine matches the arcade".

## Add a recording

1. Start MAME with the recorder (adapt both paths):

   ```powershell
   .\mame.exe ladybug -autoboot_script "C:\path\to\LadyBug\tests\tools\mame\mame_interactive_observation.lua" -window
   ```

2. Press **K** to start, play, and press **K** again to stop within the same life. The JSONL file is
   written to MAME's working directory.
3. Compress it into the recordings folder:

   ```powershell
   $name = "observation_interactive_YYYYMMDD_HHMMSS_NNN.jsonl"
   $source = [IO.File]::OpenRead("C:\path\to\$name")
   $target = [IO.File]::Create("$PWD\tests\csharp\Mame\Recordings\$name.gz")
   $gzip = [IO.Compression.GZipStream]::new($target, [IO.Compression.CompressionLevel]::Optimal)
   $source.CopyTo($gzip); $gzip.Dispose(); $target.Dispose(); $source.Dispose()
   ```

4. Add one line with the level played to `MameRecording.All`. If the player was
   caught, also give the last sample before the pause (`lastSample`). Set
   `coversLifeStart` when it starts before the first enemy leaves the lair.
5. Run the tests, review the reported lines, and add them to
   `known-divergences.txt` once they are understood. Update the expected numbers of
   deterministic windows, pickup pauses and life events in `MameReplayTests`.

The reader rejects incomplete or discontinuous files and a wrong border period for
the declared level. It also checks the enemy sprite against the level.

## Recording format

`mame-interactive-observation-v2`: one JSON object per line, memory bytes in hexadecimal.

| Line | Content |
| --- | --- |
| `start` | Gate pivots and VRAM addresses, DIP switches, dump of the RAM and VRAM |
| `frame` | Player, four enemy slots, enemy work area, timers, inputs, gate tiles, navigation map |
| `end` | Number of frames and reason |

- `gates` holds one tile per gate, two digits each, in the order of the `start` line.
- The enemy `raw` byte holds the direction (high nibble), the active bit (`02`) and the
  waiting-in-the-lair bit (`01`).
- `timers` and `enemyWork` contain more than the tests read. They help to explain a
  difference without recording again.

## How samples are interpreted

- One video frame is one gameplay tick when the byte counter `61B9` decrements.
  It stops for the 30 frames of a pickup popup, or 33 after a vegetable.
- Enemies move before the player: a tick reads the player and the gates from the
  previous sample.
- Raw vertical coordinates are mirrored; `ArcadeFrame` converts them.
- Gate tiles `42` and `48` mean that the player turned the gate during that frame.
  Enemies meet the turning gate on the next tick only.
- About half of the frames are sampled while the arcade rebuilds its guidance map.
  Only complete maps are compared.
- The random source is not recorded. In random mode the recorded preference of the
  same sample is used as an input.
