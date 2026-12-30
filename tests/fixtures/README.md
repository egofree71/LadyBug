# Regression fixtures — proposed format

The recording format and the C# regression fixture are separate contracts.
Raw observations remain diagnostic documents. This draft specifies a small
contract for testing the existing C# movement code with controlled scenarios
and expected outcomes from the project itself.

The [JSON example](examples/format.example.json) is deliberately synthetic:
its coordinates, gate count, enemy count and expected values are illustrative,
not a playable scenario or an executable regression test. A test runner must
not discover files under `examples/` as fixtures.

## Structure

A fixture is an ordinary JSON document.

| Property | Meaning |
| --- | --- |
| `version` | Fixture schema version, independent of the recorder version |
| `name` | Human-readable scenario identifier |
| `source` | Provenance of the scenario and expected results |
| `initial` | Information establishing the starting state, once |
| `steps` | Ordered list of controlled inputs and expected outputs |

Each step represents one invocation of the tested C# simulation update, not
necessarily one emulator video frame. Its index in the array is sufficient;
there is no separate timestamp or tick number in the fixture.

## Starting state

Initially, use the existing C# reset path for the systems under test.
Record the level and the difficulty choices once; the implementation exposes
separate speed and chase difficulty settings. This lets the project's own
deterministic initialization set its private counters and random-generator state.

Starting a test partway through a level is a separate case. It would require
a supported snapshot contract covering the relevant persistent state, including
enemy activity and positions, directions, chase state, global timing and speed
state, and random-generator state where applicable. That contract is not
defined or implemented yet. Existing mid-session observations must not be
treated as equivalent to a C# reset.

## Inputs and expected outputs

For a controlled test of an existing enemy-runtime update:

- `input.player` contains integer gameplay coordinates and effective direction,
  independent of visible sprites or keyboard state.
- `input.gates` contains the logical blocking states, in the project's stable
  gate-ID order. Use explicit names for the blocked axis. A real fixture must
  provide the whole applicable set; the example deliberately uses a smaller set.
  No visual orientation, animation frames, VRAM fields or redundant coordinates
  are needed. Do not guess unknown observations.
- `input.releaseRequested` specifies a controlled external release request.
  This isolates movement-runtime tests from the independent release timer.
  Tests that include the timer will need a different boundary.
- `expected.enemies` contains the enemy-slot results that the test checks:
  identity, activity, position and direction where active. Real runtime fixtures
  should account for each slot. An inactive slot initially needs only its
  identity and activity flag.

Fixed walls, gate pivot locations, and other static configuration belong to
the tested project, not to every fixture or every step.

The test must not copy expected positions, actual chosen directions, activity
flags or other expected results into the system under test. Initialize once,
advance using the inputs, and check outputs without resetting the system after
each step.

## Deliberate limitations of this first draft

- Random-dependent tests should initially use the existing C# deterministic
  initialization or an independently controlled random source. A controlled
  random input is different from a direction chosen by the movement code.
  Sampled diagnostic changes do not establish the precise random input. The
  schema does not yet prescribe a random-event format.
- Start with scenarios that exclude skull interactions, level changes, pauses,
  deaths and other board-level effects; add dedicated cases later.
- Validate any observations separately. A complete JSONL file is not evidence
  that its observed video frames correspond to the C# simulation boundaries.
  This draft makes no assumption about that correspondence and provides no
  recording-to-fixture mapping.
- Keep the original observations intact. Do not commit converted diagnostic
  JSON as test fixtures merely because it is syntactically valid.

No C# runner or production state restoration changes are introduced by this
draft. The format should be reviewed against the first executable controlled
regression scenarios before it is considered stable.
