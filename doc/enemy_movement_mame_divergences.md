# Enemy Movement: Differences Observed Against MAME

Two level-1 recordings (2026-12-30, 1240 frames, moving player, 17 gate rotations,
up to three active enemies) are replayed by the automated tests. This document
explains the differences they reveal. The exact list of remaining differences is in
`tests/csharp/Mame/known-divergences.txt` and the tests keep it up to date.

| Difference | Status |
| --- | --- |
| Deterministic preferences | fixed |
| Fallback order | fixed |
| Forced gate reversal | open, needs a recording |
| Chase guidance ties | open |
| Chase schedule | open, needs a recording |

## What matches

- The maze and gate topology: all 121 cells, in every sample.
- Deterministic preferences: every compared slot, on all 528 ticks.
- 2154 of 2167 one-pixel enemy steps, when each step starts from the arcade state.
- Three of the five deterministic windows, from their first to their last sample,
  when the engine is initialized once and left running.
- The pickup pause: 30 ticks.
- Chase guidance: every C# direction is on a shortest path.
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

The enemy code originally used raw direction names and offsets directly as screen
directions (`02` = Up). This caused differences 1 to 3.

## Fixed differences

### 1. Deterministic preferences

The rotation turned in the opposite direction: slots 0 and 2 always received the
opposite of the arcade direction. `EnemyBasePreferenceSystem` now rotates through
Left, Up, Right, Down.

### 2. Fallback order

The raw order `01, 02, 04, 08` is Left, Down, Right, Up on screen. `EnemyMovementAi`
used Left, Up, Right, Down, which changed seven observed decisions.

## Open differences

### 3. Forced gate reversal

Thirteen reversals occur in C# but not in the arcade:

- the vertical probe offsets are not mirrored: gameplay Up should use -2/-4 and Down
  +1/+7;
- the collision resolver adds the one-pixel step to the probe, so it looks one pixel
  too far.

The recordings contain **no actual forced reversal**: no gate turns less than 40 pixels
away from an active enemy, while the probes reach at most 8 pixels. They prove the false
triggers, not the corrected rule. Disabling the rule would satisfy them equally well.
A recording of gates turned right in front of an enemy is needed before a fix.

### 4. Chase guidance ties

When several shortest paths exist, the arcade often picks another one. This affects
1197 and 2107 cells in the two recordings.

Candidate fix: expand each search layer from its last cell to its first, trying Up,
Right, Down, Left. This rule reproduced 564 of 576 compared maps in a separate
analysis; the remaining maps were not explained.

### 5. Chase schedule

The C# engine opens activation windows at seconds 5 and 13. The arcade shows no chase
timer at second 14, and its round-robin index is still 0. At seconds 31 and 37, the
chasing slots are 1 and 2; C# selects 3 and 0. Durations are correct. This is
consistent with the first two windows being skipped.

The level 2, 4 and 15 examples in `enemy_movement.md` also start after the first
theoretical windows. The arcade rule for the first window is not established, so no
fix is proposed. A recording started in the first five seconds of a life and lasting at
least 30 seconds should settle it.

## Combined effect

Before fixes 1 and 2, the C# engine diverged 7 to 23 ticks after the start of each
deterministic window. Now only two windows diverge, after 38 and 54 gameplay ticks,
both on a false gate reversal. With candidate fix 3 also applied to a disposable copy,
all five windows and all 2167 one-pixel steps matched.

## Not covered by the recordings

- levels other than 1 and fractional speeds;
- four active enemies;
- skulls and vegetable freeze;
- the random source: recorded preferences are used as inputs instead;
- the phase between the preference counter and the life-seconds divider, which
  differs by 35 ticks from the C# reset state in both recordings.
