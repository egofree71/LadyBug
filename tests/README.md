# Tests and observations

This directory keeps testing tools and future regression fixtures separate from
the Godot game. No production C# changes or automated gameplay-regression tests are
introduced by the observation tools.

## Directory layout

- `tools/mame/`: Lua recorder and Python recording validation tools.
- `fixtures/`: future, curated test inputs and expected results.
  See [fixture guidelines](fixtures/README.md).

## Record an observation

The interactive recorder runs in MAME, not in Godot. It is based on the
observation readers previously used by the project.

From a working MAME installation on Windows (with the game already configured):

```powershell
.\mame.exe ladybug -autoboot_script "C:\path\to\LadyBug\tests\tools\mame\mame_interactive_observation.lua" -window
```

Replace the example path with the actual path to the checked-out repository.

1. Play normally and press **K** to start a recording.
2. Play the desired sequence. A red recording indicator shows the number of
   observations collected, including the initial observation.
3. Press **K** again to stop and save the recording.
4. Repeat for each independent scenario.

The recorder writes `observation_interactive_YYYYMMDD_HHMMSS_NNN.jsonl`
in MAME's working directory by default. The output directory and hotkey
can be configured at the beginning of the Lua script.

## Output format

Each line is a standalone JSON object (JSON Lines / JSONL), not an element
of a single JSON document:

- `start`: recording metadata and the initial observation (sample 0).
- `frame`: one subsequent video-frame observation.
- `end`: sample count, diagnostic event count and stop reason.

The sample count includes the initial observation. A missing end record
indicates incomplete output. A reason other than `key` should be reviewed
before the recording is used as a test input.

Video-frame observations are not necessarily game-logic updates. Diagnostic
changes are sampled between frames, not at the exact instruction that wrote
them. Unknown gate states remain unknown in the raw data.

Preserve the original recording for analysis. Do not assume all diagnostic
fields belong in the final fixtures. No ROMs, MAME save states or recordings
are included in this directory at this stage.

## Validate a recording

The Python 3 tool in `tools/mame/validate_recording.py` checks the recording
envelope, JSON syntax, consecutive sample indexes and video-frame numbers,
and the declared sample count. It reports unexpected stop reasons as warnings.
It does not validate gameplay or infer simulation ticks.

From the repository root on Windows (replace the example path):

```powershell
py -3 tests/tools/mame/validate_recording.py "C:\path\to\observation.jsonl"
```

For an ordinary JSON document suitable for a JSON editor, add an output path:

```powershell
py -3 tests/tools/mame/validate_recording.py "C:\path\to\observation.jsonl" --export-json "C:\path\to\observation.json"
```

The export is a JSON array of the original records, not a minimal fixture.
It preserves the data and refuses to overwrite an existing file.
No third-party Python packages are required.

Run the structural tests (no MAME required):

```powershell
py -3 -B -m unittest discover -s tests/tools/mame -p "test_*.py"
```

## Next step

Define and validate a minimal fixture format, then add a separate regression
test runner for the existing C# code. The runner should not introduce
test-specific behavior into production classes.
