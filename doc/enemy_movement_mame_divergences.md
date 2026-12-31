# Enemy Movement: Differences Observed Against MAME

Six recordings, four of level 1 and two of level 2 (8407 usable frames, moving player, 83
gate rotations, up to four active enemies, two enemies killed by skulls) are replayed by the automated tests. This document explains the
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
| Skull contact position | open, minor |
| Incomplete chase guidance map | open, rare arcade race condition |

## What matches

- The maze and gate topology: all 121 cells, on every gameplay tick.
- 17786 of 17788 enemy moves, when each tick starts from the arcade state. The two
  others are the skull contacts described below.
- Every deterministic preference and every complete chase guidance map (4036).
- 32 of 34 deterministic windows from their first to their last sample, when the
  engine is initialized once and left running. The speed is computed by the engine.
- The enemy speed, 1.0 and 1.2 pixels per tick, including the fractional accumulator.
- The pickup pause: 30 ticks.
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

The recordings contain three real reversals, of enemies moving right, left and up. The
one to the left (`20261231_183021_003`, sample 598) refutes the documented `X-3` probe: the
arm covers that pixel on the first sub-step of a double step, but the arcade reverses only
on the second one, when `X-1` meets it. `X-3` was therefore removed. For the other
directions the recordings do not tell which of the two documented probes are needed, and a
reversal of an enemy moving down is not recorded.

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
4 and 15, which the tests now check from the start of a life. The 36-tick delay was
measured in three level-1 lives and in one level-2 life.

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
gave 1.0. Only the direct index matches all six recordings. In particular, levels 4 and 9
now start slower than the level before them, as the table specifies.

## Open differences

### 9. Skull contact position

The arcade kills an enemy slightly before the center of the skull cell, after stopping it
for one tick: 2 pixels before the center when moving up, 5 pixels when moving left. The C#
engine uses the center. The effect is limited to the last few pixels of an enemy that dies
anyway. Contacts to the right and downward are not recorded.

### 10. Incomplete chase guidance map

The arcade needs about two frames to rebuild the chase guidance map, but updates enemies on
every frame. On alternate ticks, a chasing enemy far from the player can read a cell that is
not written yet. Its preference becomes 0 and, at a decision center, it keeps its current
direction instead of turning toward the player.

Every null preference recorded during a chase corresponds to such an unwritten cell. This
changed 2 decisions out of 212 chase decisions, and explains the two remaining windows.
The number of cells written in time depends on the Z80 workload, so reproducing it would
require cycle-level emulation. The C# engine always uses a complete map.

## Not covered by the recordings

- levels above 2, and speeds above 1.2 pixels per tick;
- a killed enemy returning to an empty lair;
- the vegetable freeze;
- forced reversals of enemies moving down;
- the random source: recorded preferences are used as inputs instead.
