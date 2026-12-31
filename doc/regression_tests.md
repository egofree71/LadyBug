# Regression Tests

Project: Lady Bug remake in Godot 4.6.2 (.NET) with C#

## Purpose

This document explains what the automated tests check, how to run them, and how to add a
MAME recording. The differences found with them are explained in
`enemy_movement_mame_divergences.md`.

The tests cover the **enemy engine**. They replay enemy movement recorded in the original
arcade game and compare it with the C# engine.

## Run the tests

From the repository root:

```powershell
dotnet test .\tests\csharp\LadyBug.Tests.csproj
```

This also builds the game. Neither the Godot editor nor MAME is needed, only the .NET 8 SDK
and access to NuGet for the first restore.

The tests use the real game assembly and the real `data/maze.json`. They never ship with
the game: `LadyBug.csproj` excludes `tests/`, and `tests/.gdignore` hides it from Godot.

## Principles

- **Production classes only.** Geometry, coordinate conversions, gates, maze and enemy
  rules come from the game. A test never contains its own version of a rule.
- **No test logic in production.** The enemy engine does not depend on scene nodes, which
  is enough to run it in a test.
- **Two complementary methods.** Recordings show what the arcade does. Rule tests cover
  exact limits and situations that no recording contains.

## Contents

Paths are relative to `tests/`.

| File | Role |
| --- | --- |
| `csharp/MameReplayTests.cs` | Replays the recordings against the engine |
| `csharp/EnemyMovementRulesTests.cs` | Limits of the gate reversal, lair position, tick composition |
| `csharp/EnemyTimingRulesTests.cs` | Speed, chase and preference timing |
| `csharp/EnemyReleaseBorderTimerTests.cs` | Maze-border timer |
| `csharp/TestBoard.cs`, `EnemyTickComposition.cs`, `LifeClocks.cs` | Wiring of production classes |
| `csharp/Mame/` | Recording reader, recordings, known divergences |
| `tools/mame/mame_interactive_observation.lua` | MAME recorder |

### Replay tests

| Test | What it compares |
| --- | --- |
| `MazeAndGateTopologyMatchesTheArcadeNavigationMap` | Allowed directions of all cells, gates included |
| `GameplayPausesLastAsLongAsInTheArcade` | Pause after a heart or letter, and after a vegetable |
| `VegetableFreeze` | Duration of the freeze, and what stands still meanwhile |
| `OneTickMoves` | Every enemy move, each tick starting from the arcade state |
| `DeterministicPreferences` | Preferred directions derived from the player |
| `ChaseGuidance` | Chase guidance map and the cell it leads to |
| `LifeTimeline` | From the start of a life: lair exits, waiting enemy, life clock, chases |
| `FreeRunningDeterministicWindows` | Longer sequences, initialized once and left running |

### Recordings

They are in `tests/csharp/Mame/Recordings/`, compressed. "Samples" is the usable part.

| Recording | Level | Samples | Particular interest |
| --- | ---: | ---: | --- |
| `20261230_221846_001` | 1 | 426 | |
| `20261230_221904_002` | 1 | 814 | |
| `20261231_182227_001` | 1 | 427 | Enemy passing just after a gate turned |
| `20261231_184306_001` | 1 | 4563 | Starts with the life; two enemies killed by skulls |
| `20261231_182947_001` | 2 | 961 | |
| `20261231_183021_003` | 2 | 1216 | |
| `20261231_192134_001_legume` | 2 | 554 | Vegetable |
| `20261231_192349_003_level_3` | 3 | 2333 | |
| `20261231_192643_005_level_4` | 4 | 991 | |
| `20261231_193412_001_level_5` | 5 | 1501 | Vegetable |
| `20261231_222736_001_level_6` | 6 | 1006 | Enemy speed increasing during play; one enemy killed by a skull |

## Read a failure

`tests/csharp/Mame/known-divergences.txt` lists every known difference between the arcade
and the C# engine. Green therefore means "the engine behaves as documented", not "the engine
matches the arcade".

A replay test fails in two cases:

- **New** line: a regression, or an intended change of behavior.
- **No longer observed** line: a fix. Delete the line in the same commit.

The failure message prints lines in the format of the file.

## Add a recording

1. Start MAME with the recorder (adapt both paths):

   ```powershell
   .\mame.exe ladybug -autoboot_script "C:\path\to\LadyBug\tests\tools\mame\mame_interactive_observation.lua" -window
   ```

2. Press **K** to start, play, and press **K** again to stop within the same life. The JSONL
   file is written to MAME's working directory.
3. Compress it into the recordings folder, from the repository root:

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
5. Run the tests and review the reported lines. Add them to `known-divergences.txt` once
   they are understood. Update the expected totals in `MameReplayTests`: deterministic
   windows, pauses, frozen ticks and life events.
6. Update the table above and the statistics in `enemy_movement_mame_divergences.md`.

The reader rejects incomplete or discontinuous files, another recording format, and a
border period or an enemy sprite that does not match the declared level.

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

## Not covered

- Player movement: the recorded position is an input. `player_movement.md` lists
  scenarios to test.
- The fatal contact between the player and an enemy.
- The wiring in `Level` and the vegetable pickup itself, which need a running scene.
- Scoring, collectibles, level transitions and the HUD.
- Situations missing from the recordings: see the end of
  `enemy_movement_mame_divergences.md`.
