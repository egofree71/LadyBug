# Assessment of the two interactive observations

These measurements are descriptive diagnostics for the two recordings supplied
on 2026-12-30. Neither recording is an executable C# regression fixture.

| Measurement | Recording 001 | Recording 002 |
| --- | ---: | ---: |
| Observations including initial sample | 426 | 814 |
| Consecutive observed video frames | Yes | Yes |
| All four slot IDs present in every observation | Yes | Yes |
| All twenty gate IDs present in every observation | Yes | Yes |
| Observations with one collision-active slot | 426 | 0 |
| Observations with two collision-active slots | 0 | 607 |
| Observations with three collision-active slots | 0 | 207 |
| Observations with four collision-active slots | 0 | 0 |
| Player-position changes between observations | 331 | 557 |
| Player-direction changes between observations | 12 | 20 |
| Observations containing an unknown gate blocking state | 8 | 9 |
| Observations containing a sampled preference change | 189 | 416 |
| Total sampled preference changes | 615 | 1185 |
| Observations without a sampled preference change | 237 | 398 |
| Consecutive observation pairs with no displacement among consistently collision-active slots | 30 | 30 |

Sources:

- `observation_interactive_20261230_221846_001.jsonl`
- `observation_interactive_20261230_221904_002.jsonl`

Both recordings contain the player position and direction fields throughout.
The diagnostic preference-change counts agree with their respective end records.
The visible level number is not an explicit field in either recording.

## Follow-up: observation cadence

The project's existing `doc/gameplay_timers_reverse_engineering.md` and
`scripts/actors/PlayerMovementTuning.cs` establish the C# simulation rate
as 60.1145 fixed updates per second. The project's `doc/enemy_movement.md`
also describes a counter that changes on gameplay updates. That diagnostic
counter is already included in the supplied observations.

A comparison of consecutive samples (accounting for the documented counter
wraparound) gives:

| Measurement | Recording 001 | Recording 002 |
| --- | ---: | ---: |
| Consecutive observation pairs | 425 | 813 |
| Counter decreased by one | 395 | 783 |
| Counter unchanged | 30 | 30 |
| Any other counter change | 0 | 0 |
| Counter unchanged and neither player nor comparable active enemy displaced | 30 | 30 |

In both recordings, every consecutive pair with a one-unit decrease also
contains displacement of at least one consistently collision-active enemy.
The unchanged-counter pairs coincide with no player or comparable active enemy
displacement. This is strong observational evidence for a gameplay update
cadence consistent with one update per video-frame interval during active
movement in these samples. It is not proof of the exact sampling phase,
unobserved intermediate writes, or universal correspondence during every
game state. It also does not establish why the 30 unchanged intervals occur
in each recording.

No change to the acquisition mechanism is currently needed just to study this
relationship. Keep all observations, including stationary intervals; do not
silently discard or retime them. This assessment does not convert observation
indexes into a deterministic C# replay schedule.

## Interpretation

These observations establish coverage and recording continuity, not logical
update timing. A zero-displacement observation pair does not establish that a
game-logic update was skipped. Likewise, successive video frames are not proof
of corresponding simulation ticks in a different engine.

The reported unknown gate states are genuine uncertainties in the observed
representation; do not silently replace them with a preceding or subsequent
known state. The rendered transition and the logical blocking change are
different concepts in the C# project's own gate model.

The sampled preference differences are not a record of every intermediate
state change and do not establish the random input consumed by another engine.

An arbitrary recording start is also not equivalent to resetting the C#
runtime. A reproducible runtime regression needs a known starting state and
controlled inputs. The existing source contains stateful speed, chase and
preference systems, so positions alone do not characterize that state.

## Follow-up: initial state and randomness

The two initial observations have the following coverage:

| Initial observation | Recording 001 | Recording 002 |
| --- | ---: | ---: |
| Collision-active enemy slots | 1 | 2 |
| Nonzero individual chase counters | 0 | 1 |
| Unknown gate blocking states | 0 | 0 |
| All four observed preferred-direction values present | Yes | Yes |
| All four observed chase counters present | Yes | Yes |
| Explicit random draw results recorded | No | No |

The outer initial snapshot and its embedded initial sample agree for player,
enemy slot, enemy-work, timer and port fields in both recordings. This confirms
that the useful initial diagnostic fields are internally consistent. It does
not establish equivalence to an internal state of the C# runtime.

### C# state ownership (existing code)

- `MonsterEntity` stores individual position, direction, preference, chase
  counter and active flags.
- `EnemyBasePreferenceSystem` owns a stateful preference counter and the
  project's own deterministic pseudo-random generator.
- `EnemyChaseSystem` maintains its own divider, elapsed-time counter and
  selection index, in addition to per-entity chase counters.
- `EnemySpeedSystem` maintains a fractional accumulator.
- Release timing is owned separately from the movement update; gate states
  and consumable obstacles are also separate systems.

The existing reset methods establish reproducible state for these C# systems.
A mid-session snapshot under a different engine does not initialize the C#
generator. Its sampled CPU register is not the C# random state.

### Test boundary

For a movement-component test, the current preferred direction is already an
input field of the existing entity. An independently authored test can set
that preference and assert the position/direction returned by
`EnemyMovementAi`. Such a test does not exercise preference generation.

For a full-runtime test, the preference is an internal result: the base
preference layer computes it, and the chase layer may replace it before
movement. A deterministic full-runtime regression should exercise that
pipeline from the C# reset state with controlled external inputs.

The currently recorded preference-change events are sampled observations,
not explicit random draws or a validated sequence of movement-component
inputs. Use them for diagnostics, not as substitutes for a known random stream
or as values to overwrite the runtime's expected outputs. No mapping from
emulator internal state to C# state is established by this assessment.

## Next steps for project testing

Use controlled, independently authored scenarios for the existing C# runtime.
Retain the supplied observations for descriptive comparison and diagnosis,
rather than assuming they already constitute deterministic expected results.

Keep original JSONL files unchanged. Record descriptive context such as the
level and difficulty alongside any future observations. Do not infer missing
values simply to make the fixture smaller. Use a separate test fixture
contract with independently defined expected results.

No original recordings, ROMs, save states, or executable gameplay logic are
included in this assessment.
