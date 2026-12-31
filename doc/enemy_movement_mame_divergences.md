# Enemy Movement: Differences Observed Against MAME

Three level-1 recordings (1667 usable frames, moving player, 20 gate rotations, up to
three active enemies) are replayed by the automated tests. This document explains the
differences they revealed. The exact list of remaining differences is in
`tests/csharp/Mame/known-divergences.txt` and the tests keep it up to date.

| Difference | Status |
| --- | --- |
| Deterministic preferences | fixed |
| Fallback order | fixed |
| Forced gate reversal | fixed |
| Decisions in straight corridors | fixed |
| Chase guidance ties | fixed |
| Chase schedule | open, needs a recording |

## What matches

- The maze and gate topology: all 121 cells, on every gameplay tick.
- Every one-pixel enemy step, when each step starts from the arcade state.
- Every deterministic preference and every complete chase guidance map (787).
- All seven deterministic windows from their first to their last sample, when the
  engine is initialized once and left running.
- The pickup pause: 30 ticks.
- Chase durations at the observed activations.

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

Only one real reversal is recorded, for an enemy moving right. The other directions
follow from the documented probes and from the shape of the diagonals.

### 4. Decisions in straight corridors

The arcade takes no decision at the center of a cell whose fixed walls leave only two
opposite exits, so an enemy never turns back there. Gates are ignored by this rule: a
cell next to a gate remains a decision cell. The maze has 22 such corridor cells.

Nine recorded decisions differed. They were first attributed to sampling uncertainty in
random mode, until sample 266 of the third recording showed the same refusal with a
stable, deterministic preference. With this rule, all 188 recorded center crossings use
the preference of their own sample.

### 5. Chase guidance ties

When several shortest paths exist, the arcade expands each search layer from its last
cell to its first, trying raw `08, 04, 02, 01`: Up, Right, Down, Left on screen.

## Open difference

### 6. Chase schedule

The C# engine opens activation windows from second 5 of a life. In the first two
recordings, which belong to the same life, the round-robin index shows that the arcade
skipped two windows; in the third one it skipped three. The chasing slot is therefore
shifted. Durations are correct.

The arcade condition for the first window is not established, so no fix is proposed.
A recording started in the first five seconds of a life and lasting at least 30 seconds
should settle it.

## Not covered by the recordings

- levels other than 1 and fractional speeds;
- four active enemies;
- skulls and vegetable freeze;
- forced reversals of enemies moving left, up or down;
- the random source: recorded preferences are used as inputs instead;
- the phase between the preference counter and the life-seconds divider, which
  differs by 35 ticks from the C# reset state in every recording.
