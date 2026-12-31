# Enemy Movement: Differences Observed Against MAME

Eleven recordings of levels 1 to 6 (14792 usable frames, moving player, 169 gate rotations,
up to four active enemies, three enemies killed by skulls, two vegetables) are replayed by
the automated tests described in `regression_tests.md`. This document explains the
differences they revealed. The exact list of remaining differences is in
`tests/csharp/Mame/known-divergences.txt` and the tests keep it up to date.

| Difference | Status |
| --- | --- |
| Deterministic preferences | fixed |
| Fallback order | fixed |
| Forced gate reversal | fixed |
| Decisions in straight corridors | fixed |
| Chase guidance ties | fixed |
| Chase schedule | fixed |
| Lair slot order | fixed |
| Speed above level 1 | fixed |
| Vegetable freeze and pause | fixed |
| Chase guidance delay and target cell | fixed |
| Skull contact position | open, minor |
| Incomplete chase guidance map | open, rare arcade race condition |

## What matches

- The maze and gate topology: all 121 cells, on every gameplay tick.
- 39011 of 39014 enemy moves, when each tick starts from the arcade state. The three
  others are the skull contacts described below.
- Every deterministic preference and every complete chase guidance map (7071).
- 57 of 62 deterministic windows from their first to their last sample, when the
  engine is initialized once and left running. The speed is computed by the engine.
- The enemy speed, 1.0 and 1.2 pixels per tick, including the fractional accumulator.
- The pickup pause: 30 ticks, 33 for the vegetable.
- The vegetable freeze, from pickup to resumption (480 frozen ticks).
- From the start of a life, tick by tick over 74 seconds: lair exits, waiting enemy,
  life clock, chase activations and durations.

## Common cause: the vertical axis

The arcade vertical coordinate is mirrored relative to gameplay coordinates:

```text
player gameplay Y = 0xDD - raw Y
enemy gameplay Y  = 0xDC - raw Y   (enemy anchors are one pixel higher)

raw 01 = left    raw 02 = down    raw 04 = right    raw 08 = up
```

Evidence: in the arcade navigation map, bit `02` leads to the next maze row, while
raw enemy Y decreases when the enemy moves with direction `02`. With this frame, the
maze and all gates match exactly.

The enemy code originally used raw direction names, orders and offsets directly as
screen directions (`02` = Up). This affected differences 1, 2, 3 and 5.

## Fixed differences

### 1. Deterministic preferences

The rotation turned in the opposite direction: slots 0 and 2 always received the
opposite of the arcade direction. `EnemyBasePreferenceSystem` now rotates through
Left, Up, Right, Down.

### 2. Fallback order

The raw order `01, 02, 04, 08` is Left, Down, Right, Up on screen. `EnemyMovementAi`
used Left, Up, Right, Down.

### 3. Forced gate reversal

The engine reversed an enemy whenever a probe met a gate blocking its axis. This
produced thirteen reversals that do not exist in the arcade.

The arcade reacts only to a gate **being turned**. The diagonal gate tiles are visible
during a single enemy update, and routine `0x4189` looks for them (the previously
documented tile `0x49` is one of them). The arm covers two opposite 8x8 corner tiles
around the gate center tile.

Recording `20261231_182227_001` shows both outcomes on the same gate:

- sample 201: the enemy is 13 pixels before the pivot, its far probe meets the arm, and
  it turns back;
- sample 405: the enemy is 7 pixels from the pivot, already past the arm. It keeps going
  and **passes through the closed gate**. This is arcade behavior, not a defect.

Reversals are recorded in the four directions. They need only one probed pixel per
direction: left `X-1`, right `X+8`, up `Y-4`, down `Y+7`. The earlier documentation listed
a second pixel for each direction:

- left `X-3` is refuted by `20261231_183021_003`, sample 598: the arm covers that pixel on
  the first sub-step of a double step, but the arcade reverses only on the second one,
  when `X-1` meets it;
- down `Y+1` is refuted by `20261231_192643_005_level_4`, sample 838, slot 1: the arm covers
  that pixel and the enemy keeps going down;
- right `X+2` and up `Y-2` are neither confirmed nor refuted. They were removed too, because
  no recording needs them and the two similar ones are wrong.

### 4. Decisions in straight corridors

The arcade takes no decision at the center of a cell whose fixed walls leave only two
opposite exits, so an enemy never turns back there. Gates are ignored by this rule: a
cell next to a gate remains a decision cell. The maze has 22 such corridor cells.

Nine recorded decisions differed. They were first attributed to sampling uncertainty in
random mode, until sample 266 of the third recording showed the same refusal with a
stable, deterministic preference. With this rule, all 572 recorded center crossings use
the preference of their own sample.

### 5. Chase guidance ties

When several shortest paths exist, the arcade expands each search layer from its last
cell to its first, trying raw `08, 04, 02, 01`: Up, Right, Down, Left on screen.

### 6. Chase schedule

Three rules were missing. They were established with recording `20261231_184306_001`,
which starts before the first enemy leaves the lair:

- an activation window is skipped, without advancing the round robin, while no enemy is
  in the maze. The selected slot itself may be waiting or dead;
- the life-seconds clock starts 36 ticks after the border timer and the preference
  counter. This explains the constant offset found in every recording;
- the window is evaluated one tick after the second changes.

The first rule also explains the activation seconds previously documented for levels 2,
4 and 15, which the tests now check from the start of a life. The 36-tick delay is
the same in every recording, on levels 1 to 6.

### 7. Lair slot order

The next enemy enters the lair when the previous one leaves, as the first free slot. An
enemy killed by a skull stays out of play until the next exit and does not replace the
enemy already waiting; its chase timer keeps running. The C# engine used to put it back
in the lair at once, which released the enemies in a different order. `EnemyLair` now
owns these rules.

When all four enemies are out, the lair is empty. This case is not recorded; the engine
then sends the next killed enemy directly to the lair, as before.

### 8. Speed above level 1

The base index table at ROM `0x0EA6` is indexed by the visible level, as `enemy_movement.md`
states. The C# engine used `level - 1`, so every level above 1 took the speed ramp of the
previous one. Level 1 hid the error because the first two entries are both 0.

The level-2 recordings measure 1.2 pixels per tick from second 72 to 91, where the engine
gave 1.0. Only the direct index matches all the recordings. In particular, levels 4 and 9
now start slower than the level before them, as the table specifies. The level-6 recording
also contains the change from 1.0 to 1.2 at second 16, during play.

### 9. Vegetable freeze and pause

Two pickups are recorded (`..._legume` and `..._level_5`):

- the vegetable is collected when the player reaches the exact center of the lair cell;
- the whole game then pauses for 33 ticks, against 30 for hearts and letters;
- `61E1` is set to 5 and decremented when the life second changes, so the freeze lasts
  from 241 to 300 gameplay ticks. Enemies move again on the tick that reaches zero;
- enemy positions, preferences and the speed accumulator stand still. The preference
  counter, the life clock, running chase timers and the guidance map keep going.

The C# engine used a fixed 300 ticks without pause, and collected the vegetable as soon as
the player entered the cell. `EnemyFreeze` now owns the countdown.

A chase window that opens during a freeze is not recorded. The engine skips it, because
the arcade tests `61E1` before the whole enemy update.

### 10. Chase guidance delay and target cell

- Enemies read the guidance map before it is rebuilt, so they follow the map of the
  previous tick. Whenever both maps gave different valid directions, the arcade followed
  the older one. This changed two recorded decisions.
- The arcade finds the player's cell by dividing the mirrored `Y` by 16. The player changes
  rows one pixel away from where the C# conversion placed the boundary. All complete
  maps agree. The previous test missed this because it took the target
  cell from the recording.

A chase that ends on a tick also receives a base preference on that same tick.

## Open differences

### 11. Skull contact position

The arcade kills an enemy slightly before the center of the skull cell, after stopping it
for one tick: 2 pixels before the center when moving up (two contacts), 5 pixels when
moving left (one contact). The C#
engine uses the center. The effect is limited to the last few pixels of an enemy that dies
anyway. Contacts to the right and downward are not recorded.

### 12. Incomplete chase guidance map

The arcade needs about two frames to rebuild the chase guidance map, but updates enemies on
every frame. On alternate ticks, a chasing enemy far from the player can read a cell that is
not written yet. Its preference becomes 0 and, at a decision center, it keeps its current
direction instead of turning toward the player.

Every null preference recorded during a chase corresponds to such an unwritten cell. This
changed 8 decisions out of 470 chase decisions, and explains the five remaining windows.
The number of cells written in time depends on the Z80 workload, so reproducing it would
require cycle-level emulation. The C# engine always uses a complete map.

## Not covered by the recordings

- levels above 6, and speeds above 1.2 pixels per tick;
- a killed enemy returning to an empty lair;
- a chase window that opens during a vegetable freeze;
- what the arcade displays during the vegetable pause: the traces only hold numbers;
- the random source: recorded preferences are used as inputs instead.
