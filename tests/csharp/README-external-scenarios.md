# External movement regression runner

This test harness exercises the existing C# movement simulation on
independently specified scenarios. It is independent of Godot scenes and
does not modify production classes.

It never generates an expected reference. It can compare independently
obtained, already aligned positions, but does not convert an emulator
observation into an executable scenario or reconstruct another engine's
initial state, level geometry, timing or random inputs.

## Running

From the repository root:

```powershell
dotnet test .\tests\csharp\LadyBug.Tests.csproj
dotnet build .\LadyBug.csproj
```

To run just the external scenario comparison:

```powershell
dotnet test .\tests\csharp\LadyBug.Tests.csproj --filter "FullyQualifiedName~ExternalMovementScenarioTests" --logger "console;verbosity=normal"
```

The runner reports a **skip** when no external scenarios have been supplied.
This is not a successful trajectory comparison. The four
`ExternalPositionComparisonTests` test the comparison infrastructure only.

## Scenario storage

Each complete scenario is stored in its own folder. Add as many as necessary.

```text
tests/csharp/Fixtures/External/
  scenario-a/
    scenario.json
    expected.json
  scenario-b/
    scenario.json
    expected.json
```

The existing test project copies JSON fixtures automatically to the build
output directory. Do a clean test build after removing or renaming a fixture
directory, so that stale copied fixtures are not discovered:

```powershell
dotnet clean .\tests\csharp\LadyBug.Tests.csproj
dotnet test .\tests\csharp\LadyBug.Tests.csproj
```

No fixtures are included here because no matching external input/expected
pairs have been supplied. A directory with only one of the two files is an
error, not a skip.

## Input contract: scenario.json

| Field | Meaning |
| --- | --- |
| `version` | 1 |
| `initialization` | `"csharp-reset"`, the only supported starting boundary |
| `referenceSource` | Independent source of the expected positions |
| `alignmentDescription` | How the common coordinate, slot and update boundaries were established |
| `level` | Positive level number for the existing C# engine |
| `hardSpeed`, `hardChase` | Explicit C# difficulty flags |
| `board` | Controlled maze object in the existing C# `MazeDataFile` format: `width`, `height`, `cells` |
| `gates` | Array of gate definitions, each with `id`, `x`, `y` (logical pivot), and `logicalState` |
| `enemies` | Four initial slot definitions, including inactive slots |
| `steps` | Ordered list of input updates, one per C# simulation tick |

The controlled playfield uses the same geometry convention as the independent
integration tests: 16-pixel cells, a logical grid origin at (0, 0), and
gate pivots given as logical cell corners. It is **not** a mapping from the
original arcade maze or a conversion of screen coordinates. Supply the
controlled geometry and its matching coordinate convention explicitly.

The initial enemy records each have `slot` (0–3), `x`, `y`,
`direction`, `preferredDirection`, `movementActive`, and
`collisionActive`. Position coordinates are decimal integers.
Direction names are `Up`, `Down`, `Left`, `Right` or `None`.
Initial individual chase timers are zero; internal speed, chase and
preference-generator state is initialized by the existing C# reset. The
runner does not support importing arbitrary mid-session snapshots.

The step records contain `x`, `y` and `direction` for the prescribed
player position/direction. Optional arrays are `gatePushes` and
`activityChanges`. Omit empty arrays. A gate action contains `id`,
`direction` (cardinal direction) and `contactHalf` (Top/Bottom/Left/Right).
The runner applies the actual C# gate API; rejected pushes fail the scenario.
An activity event contains `slot`, `movementActive`, `collisionActive`.
These events are explicit controlled inputs, not inferred from expected
outputs or from player collisions.

Gate logical state names are `BlocksHorizontal` and `BlocksVertical`.
The board, initial gates and enemies are provided once, not per tick. The
gate timer is advanced before the prescribed actions at each input step.
Player movement, enemy release, death, skull collisions, freezes, level
changes and other lifecycle logic are outside the movement-only boundary.
Activity events do not test the release system.

## Expected results: expected.json

Use the common output format of the previously delivered
`compare_observed_positions.py`:

- an ordinary JSON array;
- one object per sample containing `sample` and `enemies`;
- samples numbered continuously from zero, including initial positions;
- all four slots per sample, each with `slot`, `collisionActive`, `x`, `y`.

The expected array must have exactly `steps.length + 1` samples.
The expected file is read only by the comparison, never by the movement
simulation. The test does not synchronize the simulated enemies to expected
positions after each step or set their direction to an expected output.
Inactive positions are not compared; activity differences are reported
separately. Tick zero is checked but is not counted as a movement update.
A scenario in which no active position after an update can be compared fails.

## Diagnostics

The runner tries all scenario directories, collects failures and reports
the first mismatching sample and slot for each completed comparison.
For each executed scenario the full actual output is written under:

```text
tests/csharp/bin/Debug/net8.0/ExternalMovementResults/<name>.actual.json
```

Those files are diagnostics, not expected references; do not copy them into
the expected fixture folder or commit them. This directory is normally
ignored with the rest of the test build output.
The existing Python comparison tool can read the same position format.

## What remains unresolved for the MAME recordings

The two already recorded sequences are descriptive observations. Their sample
indexes are not verified equivalent to C# update boundaries; their starting
state is not a known C# reset state, and they do not contain the complete
consumed random inputs with an established correspondence to the C# generator.

This package intentionally does not add a recording-to-scenario converter,
an emulator-state restoration mechanism, game-specific extraction or random
tape reconstruction. Supplying a position projection as `expected.json`
by itself is insufficient. A scenario is meaningful only if its controlled
input sequence and the expected outputs are independently established as
comparable. The two MAME recordings therefore cannot yet be presented as
passing/failing deterministic tests with this runner.
