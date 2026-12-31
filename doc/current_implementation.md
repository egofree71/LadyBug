# Current Implementation

**Project:** Lady Bug remake in Godot 4.6.2 (.NET) with C#

**Purpose of this document:**
- describe only what is actually implemented in the repository now
- provide a reliable starting point for future discussions
- avoid mixing current code with longer-term architectural ideas

This document is intentionally concrete.
It does not describe systems that are only planned.

## 1. Project Entry Point

**The Godot project currently starts from:**

- scenes/Main.tscn

**In project.godot:**
- main scene = Main.tscn
- viewport width = 746
- viewport height = 880
- the viewport height has been increased to leave room for the upper HUD strip above the maze and the score / lives HUD below the maze

**Declared movement input actions:**
- move_left
- move_right
- move_up
- move_down

**Current input mapping:**
- keyboard arrow keys
- gamepad D-pad
- gamepad left analog stick
- movement action deadzone is currently 0.5 so small analog-stick drift is ignored

**Global quit input:**
- Escape quits the desktop game from any screen
- Main handles this globally through `_Input`
- Escape is marked as handled so it does not also trigger title-screen start input

## 2. Current File / Folder State

**Relevant folders currently present in the repository:**

- assets/
- data/
- doc/
- scenes/
- scripts/
- tests/ (automated tests, hidden from Godot; see `regression_tests.md`)

**Important currently used scene files:**

```text
scenes/
├─ Main.tscn
├─ enemies/
│  └─ Enemy.tscn
├─ level/
│  ├─ Collectible.tscn
│  ├─ Level.tscn
│  ├─ MazeBorderTimer.tscn
│  └─ RotatingGate.tscn
├─ player/
│  └─ Player.tscn
└─ ui/
   └─ TitleScreen.tscn
```

**Important currently used scripts:**

```text
scripts/
├─ Main.cs
├─ actors/
│  ├─ EnemyController.cs
│  ├─ PlayerController.cs
│  ├─ PlayerDebugOverlay.cs
│  ├─ PlayerInputState.cs
│  ├─ PlayerMovementDebugTrace.cs
│  ├─ PlayerMovementMotor.cs
│  ├─ PlayerMovementSegment.cs
│  ├─ PlayerMovementStepResult.cs
│  ├─ PlayerMovementTuning.cs
│  ├─ PlayerTurnAssistFlags.cs
│  ├─ PlayerTurnPath.cs
│  ├─ PlayerTurnWindowDecision.cs
│  ├─ PlayerTurnWindowMaps.cs
│  └─ PlayerTurnWindowResolver.cs
├─ audio/
│  └─ PickupSoundPlayer.cs
├─ debug/
│  └─ LevelDebugShortcuts.cs
├─ gameplay/
│  ├─ collectibles/
│  │  ├─ CollectibleAnchorFamilies.cs
│  │  ├─ CollectibleAnchorFamily.cs
│  │  ├─ CollectibleColor.cs
│  │  ├─ CollectibleColorCycle.cs
│  │  ├─ CollectibleKind.cs
│  │  ├─ CollectibleLayoutFile.cs
│  │  ├─ CollectibleLoader.cs
│  │  ├─ CollectiblePickupPopupState.cs
│  │  ├─ CollectiblePickupResult.cs
│  │  ├─ CollectiblePlacement.cs
│  │  ├─ CollectibleSpawnPlan.cs
│  │  ├─ CollectibleSpawnPlanner.cs
│  │  ├─ LetterKind.cs
│  │  ├─ VegetableBonusCatalog.cs
│  │  └─ WordProgressState.cs
│  ├─ enemies/
│  │  ├─ EnemyBasePreferenceSystem.cs
│  │  ├─ EnemyChaseSystem.cs
│  │  ├─ EnemyFreeze.cs
│  │  ├─ EnemyLair.cs
│  │  ├─ EnemyLevelCatalog.cs
│  │  ├─ EnemyLevelDefinition.cs
│  │  ├─ EnemyMovementAi.cs
│  │  ├─ EnemyMovementSimulation.cs
│  │  ├─ EnemyMovementTuning.cs
│  │  ├─ EnemyNavigationCell.cs
│  │  ├─ EnemyNavigationGrid.cs
│  │  ├─ EnemyPlayfield.cs
│  │  ├─ EnemyReleaseBorderTimer.cs
│  │  ├─ EnemyRuntime.cs
│  │  ├─ EnemySpeedSystem.cs
│  │  ├─ MonsterDir.cs
│  │  ├─ MonsterEntity.cs
│  │  └─ MonsterRuntimeState.cs
│  ├─ gates/
│  │  ├─ GateContactHalf.cs
│  │  ├─ GateLogicalState.cs
│  │  ├─ GateOrientation.cs
│  │  ├─ GateSystem.cs
│  │  ├─ GateTuning.cs
│  │  ├─ GateTurningVisual.cs
│  │  ├─ GateVisualState.cs
│  │  └─ RotatingGateRuntimeState.cs
│  ├─ maze/
│  │  ├─ WallFlags.cs
│  │  ├─ MazeCell.cs
│  │  ├─ MazeDataFile.cs
│  │  ├─ MazeGrid.cs
│  │  ├─ MazeLoader.cs
│  │  └─ MazeStepResult.cs
│  ├─ player/
│  │  ├─ PlayerDeathSequenceState.cs
│  │  ├─ PlayerDeathState.cs
│  │  ├─ PlayerDeathVisualSheet.cs
│  │  └─ PlayerLifeState.cs
│  ├─ scoring/
│  │  ├─ CollectibleScoreCalculation.cs
│  │  ├─ CollectibleScoreService.cs
│  │  ├─ HeartMultiplierState.cs
│  │  └─ ScoreState.cs
│  ├─ PlayfieldCollisionProfile.cs
│  ├─ PlayfieldCollisionResolver.cs
│  ├─ PlayfieldStepKind.cs
│  └─ PlayfieldStepResult.cs
├─ level/
│  ├─ Collectible.cs
│  ├─ CollectibleFieldRuntime.cs
│  ├─ CollectiblePickupPopupView.cs
│  ├─ Level.cs
│  ├─ Level.VegetableBonus.cs
│  ├─ LevelCoordinateSystem.cs
│  ├─ LevelGameOverOverlay.cs
│  ├─ LevelGateRuntime.cs
│  ├─ LevelInitialTransition.cs
│  ├─ LevelTransitionOverlay.cs
│  ├─ MazeBorderTimerView.cs
│  ├─ RotatingGateView.cs
│  ├─ VegetableBonusRuntime.cs
│  └─ VegetableBonusView.cs
└─ ui/
   ├─ Hud.cs
   └─ TitleScreen.cs
```

**Important current data files:**

```text
data/
├─ collectibles_layout.json
└─ maze.json
```

**Important current documentation files:**

```text
doc/
├─ architecture.md
├─ current_implementation.md
├─ collectibles_reverse_engineering.md
├─ enemy_movement.md
├─ enemy_movement_mame_divergences.md
├─ enemy_sprite_selection.md
├─ gameplay_timers_reverse_engineering.md
├─ maze_reverse_engineering.md
├─ player_movement.md
└─ regression_tests.md
```

**Important currently used visual assets:**
- assets/images/maze_background.png
- assets/images/title_lady_bug_logo.png
- assets/fonts/PressStart2P-Regular.ttf
- assets/sprites/player/ladybug_spritesheet.png
- assets/sprites/player/player_dead_red.png
- assets/sprites/player/player_dead_ghost.png
- assets/sprites/enemies/enemy_level1.png
- assets/sprites/enemies/enemy_level2.png
- assets/sprites/enemies/enemy_level3.png
- assets/sprites/enemies/enemy_level4.png
- assets/sprites/enemies/enemy_level5.png
- assets/sprites/enemies/enemy_level6.png
- assets/sprites/enemies/enemy_level7.png
- assets/sprites/enemies/enemy_level8.png
- assets/sprites/props/collectibles.png
- assets/sprites/props/vegetables.png
- assets/sprites/props/maze_border_timer_tiles.png
- assets/sprites/props/rotating_gate.png
- assets/audio/collectible_pickup.wav
- assets/audio/death_enemy.wav
- assets/audio/death_sequence.wav
- assets/audio/end_level.wav
- assets/audio/enemy_exit.wav
- assets/audio/enter_maze.wav
- assets/audio/flower_pickup.wav
- assets/audio/gate_rotated.wav
- assets/audio/timer.wav
- assets/audio/vegetable_pickup.wav

## 3. Current Scene Structure

### 3.1 Main scene

**Scene:**
- scenes/Main.tscn

**Current structure:**

```text
Main (Node)
```

**Current script:**
- scripts/Main.cs

**Current role:**
- application entry point
- owns the coarse screen flow
- starts on the title screen
- handles Escape as a global quit input from any screen
- instantiates a fresh Level scene when the title screen requests the game start
- attaches the gameplay-only function-key debug shortcut node under Level when debugging is enabled and the Level scene option allows it
- returns to the title screen after the Level game-over overlay has completed

### 3.1.1 Title screen

**Scene:**
- scenes/ui/TitleScreen.tscn

**Current structure:**

```text
TitleScreen (Node2D)
```

**Current script:**
- scripts/ui/TitleScreen.cs

**Current role:**
- arcade-style entry screen before gameplay
- builds its visible UI from code at runtime
- displays a black background, animated enemy sprites, the Lady Bug logo, a ladybug sprite, and a Press Start 2P start prompt
- the start prompt pulses between white and light gray rather than blinking by transparency
- the prompt ladybug is positioned in the free space to the left of the prompt text so it is not clipped by the screen edge
- emits StartRequested when a normal key or joypad button is pressed
- deliberately ignores Escape, F1, F2, F3, and F12 as start inputs
- Escape is reserved for quitting the desktop game
- F1, F2, F3, and F12 remain reserved for gameplay debug shortcuts
- does not touch gameplay state, enemy AI, score state, lives, or session data

### 3.2 Level scene

**Scene:**
- scenes/level/Level.tscn

**Current structure:**

```text
Level (Node2D)
├─ Maze (Sprite2D)
├─ MazeBorderTimer (instance of scenes/level/MazeBorderTimer.tscn)
├─ Collectibles (Node2D)
├─ Gates (Node2D)
│  └─ 20 instances of scenes/level/RotatingGate.tscn
├─ Player (instance of scenes/player/Player.tscn)
├─ Enemies (runtime-created Node2D when not already present)
└─ Hud (CanvasLayer)
   └─ Root (Control)
	  ├─ SpecialWordLabel (RichTextLabel)
	  ├─ ExtraWordLabel (RichTextLabel)
	  ├─ MultipliersLabel (RichTextLabel)
	  ├─ ScoreLabel (Label)
	  └─ LivesLabel (Label used as the sprite-icon anchor)
```

**Current main script:**
- scripts/level/Level.cs

**Important current properties:**
- PlayerStartCell = Vector2I(5, 8)
- EnableFunctionKeyDebugShortcuts controls whether gameplay function-key debug shortcuts are active for this Level scene

**Maze node:**
- type = Sprite2D
- texture = assets/images/maze_background.png
- centered = false
- offset = Vector2(16, 24)
- scene position = Vector2(0, 40)
- the maze is shifted down to make room for the upper HUD strip

**MazeBorderTimer node:**
- instance of scenes/level/MazeBorderTimer.tscn
- script = scripts/level/MazeBorderTimerView.cs
- renders the animated white / green border tiles around the maze
- creates the individual Sprite2D tile views at runtime from assets/sprites/props/maze_border_timer_tiles.png
- keeps the border-timer graphics separate from the static purple maze background
- uses scripts/gameplay/enemies/EnemyReleaseBorderTimer.cs for the arcade-style countdown / reload timing
- starts the visual cycle near the middle of the top border and advances clockwise
- emits a completion condition used by Level to release the next waiting enemy
- is reset after player death so the next life begins a fresh enemy-release cadence

**Collectibles node:**
- runtime parent for spawned collectible instances
- owned at runtime by CollectibleFieldRuntime

**Gates node:**
- contains the pre-placed rotating gate instances
- each gate instance stores:
  - GateId
  - GatePivot
  - InitialOrientation
- owned at runtime by LevelGateRuntime
- gate scene positions are shifted down consistently with the maze background

**Player node:**
- instance of scenes/player/Player.tscn

**Enemies node:**
- runtime-created Node2D named Enemies if it is not already present in Level.tscn
- used as the parent for the four enemy views created by EnemyRuntime
- inserted before the Player node so enemies render below the player but above the maze / collectibles / gates

**Hud node:**
- type = CanvasLayer
- script = scripts/ui/Hud.cs
- displays SPECIAL progress, EXTRA progress, blue-heart multipliers, lives, and score
- uses the bundled Press Start 2P font for the SPECIAL / EXTRA / multiplier labels and the numeric score
- lives are rendered as one player sprite icon per visible life instead of numeric text
- during normal gameplay, HUD life icons represent spare lives only; the active life is the player sprite in the maze
- on the very first PART screen only, the HUD shows the initial total life stock before the first active life enters the maze
- during later PART screens, the HUD keeps showing spare lives only because the current active life continues into the next level
- the semantic life count is not capped, but the HUD renders at most five visible life icons
- the upper HUD uses three RichTextLabel nodes:
  - SPECIAL aligned to the left third of the screen
  - EXTRA centered in the middle third
  - x2 x3 x5 aligned to the right third
- the bottom HUD displays lives on the left and score on the right
- visual layout, font sizes, anchors, and positions are controlled in Level.tscn rather than hardcoded in Hud.cs

**Level transition overlay:**
- runtime-created CanvasLayer named LevelTransitionOverlay
- script = scripts/level/LevelTransitionOverlay.cs
- displays an arcade-style PART transition panel between levels
- the black panel is drawn only inside the purple maze frame, leaving the upper HUD, lower HUD, maze-border timer tiles, and purple maze frame visible
- displays the upcoming PART number
- displays the upcoming level vegetable icon, bonus value, and vegetable name
- uses the bundled Press Start 2P font for PART, the vegetable bonus formula, the vegetable name, and GOOD LUCK
- displays the skull icons, letter icons, and heart icons planned for the upcoming level
- heart icons are rendered as a composite of the heart ring frame and the fixed inner heart overlay frame, matching the runtime Collectible scene model
- uses assets/sprites/props/vegetables.png for vegetable icons
- uses assets/sprites/props/collectibles.png for skull, letter, and heart icons
- is not authored directly in Level.tscn yet; Level creates it at runtime
- normal board simulation is frozen while the transition overlay is active

### 3.3 Collectible scene

**Scene:**
- scenes/level/Collectible.tscn

**Current structure:**

```text
Collectible (Node2D)
├─ MainSprite (Sprite2D)
└─ OverlaySprite (Sprite2D)
```

**Current script:**
- scripts/level/Collectible.cs

**Current role:**
- visual collectible scene used at runtime for:
  - flowers
  - hearts
  - letters
  - skulls

**Current visual model:**
- one shared spritesheet is used for collectible graphics
- flowers and skulls use one visible sprite layer
- hearts use two visible sprite layers:
  - MainSprite = tinted outer ring
  - OverlaySprite = fixed inner heart overlay
- letters use one tinted sprite layer
- heart and letter colors are applied through Sprite2D.Modulate

**Current color constants used for hearts and letters:**

```text
Red    = #FF5100
Yellow = #FFFF00
Blue   = #00AEFF
```

**Current letter frame mapping in assets/sprites/props/collectibles.png:**

```text
E = 4
X = 5
T = 6
R = 7
A = 8
S = 9
P = 10
C = 11
I = 12
L = 13
```

Important:
- this mapping affects only which spritesheet frame is displayed for a logical LetterKind
- it does not affect which logical letters are selected by CollectibleSpawnPlanner

### 3.4 RotatingGate scene

**Scene:**
- scenes/level/RotatingGate.tscn

**Current structure:**

```text
RotatingGate (Node2D)
└─ AnimatedSprite2D
```

**Current script:**
- scripts/level/RotatingGateView.cs

**Current role:**
- visual gate scene used both for:
  - editor authoring inside Level.tscn
  - runtime rendering synced from LevelGateRuntime / GateSystem

**Current editor-authored properties:**
- GateId
- GatePivot
- InitialOrientation

**Current visual states available:**
- horizontal
- vertical
- slash
- backslash

### 3.5 Player scene

**Scene:**
- scenes/player/Player.tscn

**Current structure:**

```text
Player (Node2D)
└─ AnimatedSprite2D
```

**Current main script:**
- scripts/actors/PlayerController.cs

**Current living-player visual setup:**
- AnimatedSprite2D uses assets/sprites/player/ladybug_spritesheet.png
- two animations are currently defined:
  - move_right
  - move_up
- left is handled by FlipH
- down is handled by FlipV
- the player sprite can be temporarily hidden while a heart / letter pickup popup is active

**Current death visual setup:**
- PlayerController creates a runtime Sprite2D named DeathSprite
- the death sprite uses:
  - assets/sprites/player/player_dead_red.png
  - assets/sprites/player/player_dead_ghost.png
- the death sequence is tick-driven by PlayerDeathSequenceState
- the normal AnimatedSprite2D is hidden while the death sprite is active


### 3.6 Enemy scene

**Scene:**
- scenes/enemies/Enemy.tscn

**Current structure:**

```text
Enemy (Node2D)
```

**Current script:**
- scripts/actors/EnemyController.cs

**Current role:**
- lightweight visual node used by EnemyRuntime for each enemy slot
- creates and owns the AnimatedSprite2D runtime child used to display the enemy
- chooses a slot-aware arcade enemy visual definition through EnemyLevelCatalog / EnemyLevelDefinition
- currently supports assets/sprites/enemies/enemy_level1.png through enemy_level8.png
- levels 1 through 8 use one insect type for all enemy slots
- levels 9 and later select enemy visuals from both the current level number and the enemy slot id
- keeps enemy rendering separate from enemy movement logic

**Current visual setup:**
- the spritesheet contains three right-moving frames followed by three upward-moving frames
- right and up animations are built at runtime
- left is handled by horizontal flip
- down is handled by vertical flip
- a small visual offset is applied so the sprite lines up with the maze while preserving the enemy decision-center anchor

## 4. Logical Maze System

The project already includes a logical maze system separated from the visual maze.

**Visual maze:**
- represented by the Maze Sprite2D background image in Level.tscn

**Logical maze:**
- stored in data/maze.json
- loaded at runtime by MazeLoader
- represented by MazeGrid and MazeCell

**Current maze JSON:**
- width = 11
- height = 11
- cells = flat array of wall bitmasks

**Important:**
- maze.json describes only the static maze
- rotating gates are no longer serialized in maze.json
- rotating gates are authored directly in Level.tscn
- collectibles use a separate data file

## 5. Coordinate System

Coordinate conversion has been extracted from Level into LevelCoordinateSystem.

**File:**
- scripts/level/LevelCoordinateSystem.cs

**Current coordinate spaces:**
- logical cell coordinates
- gameplay arcade-pixel coordinates
- gate pivot coordinates
- Godot scene-space coordinates

**Current constants:**
- logical cell size = 16 arcade pixels
- render scale = 4
- gameplay anchor inside a logical cell = Vector2I(8, 7)

**Enemy-specific note:**
- enemy decision centers use the reverse-engineered anchor X&0x0F=0x08 and Y&0x0F=0x06
- the visible waiting enemy in the lair is placed at logical cell (5, 5) using that enemy anchor
- enemy sprite rendering applies a small visual offset so the graphics align with the current maze art without changing gameplay coordinates

**Current Level wrapper methods:**
- LogicalCellToArcadePixel(...)
- ArcadePixelToLogicalCell(...)
- ArcadePixelToScenePosition(...)
- ArcadeDeltaToSceneDelta(...)
- LogicalCellToScenePosition(...)
- GatePivotToScenePosition(...)

**Important:**
Level remains the public owner of coordinate conversion for other gameplay systems, but the conversion math, the board constants and the original mirrored screen Y live in LevelCoordinateSystem.

## 6. Level Runtime Logic

**File:**
- scripts/level/Level.cs

Level.cs is currently the runtime coordinator for one active board.

**Current direct responsibilities:**
- load the static logical maze from res://data/maze.json
- load the base flower layout from res://data/collectibles_layout.json
- create LevelGateRuntime from Level/Gates
- create CollectibleFieldRuntime from Level/Collectibles
- create PlayfieldCollisionResolver from MazeGrid and GateSystem
- create EnemyRuntime from the runtime Enemies parent, MazeGrid, GateSystem and coordinate converters
- generate the start-of-level special collectible plan
- initialize collectible color cycling for hearts and letters
- own the current bonus vegetable runtime state
- award vegetable bonus score when the central bonus is collected
- pause the game, then freeze enemies after a vegetable bonus pickup while keeping enemy collisions fatal
- configure the maze-border enemy-release timer for the current level number
- detect board completion when all progression collectibles are consumed
- own the initial level-transition screen state before the first active life enters the maze
- own the current level-transition screen state
- rebuild board-local runtime state when advancing to the next level
- own the current prototype score state
- own the current prototype heart multiplier state
- own the current prototype SPECIAL / EXTRA word progress state
- own the current prototype life state
- own the HUD-to-maze life-entry animation state used at game start and after death
- own the short heart / letter pickup popup state
- own the player death sequence state at board-coordinator level
- own the minimal game-over guard used by the GAME OVER overlay driver
- own the fixed gameplay tick for board-level systems, the maze-border timer, enemies, and the player
- expose runtime MazeGrid and GateSystem
- expose coordinate conversion wrapper methods
- expose TryConsumeCollectible(...) for the player pickup path
- expose TryPushGate(...) for movement / gate interactions
- expose EvaluateArcadePixelStepWithGates(...) for actor movement probes, including actor-specific collision profiles
- check player/enemy collision after enemy and player movement have both advanced
- restart only the attempt-level enemy state after player death while preserving collectibles and rotating gates
- preserve prototype session-like state while advancing to the next level
- expose debug methods used by gameplay function-key shortcuts: F1 for next-level transition and F2 for EXTRA completion / extra-life testing
- initialize the player after maze, gates, collectibles, HUD, and collision resolver have been prepared
- update player and gate previews in the editor

**Delegated responsibilities:**
- coordinate conversion math: LevelCoordinateSystem
- gate view/runtime management: LevelGateRuntime
- maze-border timer rendering and visual state: MazeBorderTimerView
- maze-border countdown / reload timing: EnemyReleaseBorderTimer
- collectible field management: CollectibleFieldRuntime
- maze + gate collision evaluation: PlayfieldCollisionResolver
- enemy state, enemy views, enemy navigation, chase, release and reset: EnemyRuntime
- bonus vegetable visibility / collection: VegetableBonusRuntime, advanced by Level after the player
- vegetable freeze timing: EnemyFreeze, inside EnemyMovementSimulation
- collectible scoring calculation: CollectibleScoreService
- SPECIAL / EXTRA word progress: WordProgressState
- lives: PlayerLifeState
- player death animation timing: PlayerDeathSequenceState
- HUD rendering: Hud
- pickup popup rendering: CollectiblePickupPopupView
- transition overlay rendering: LevelTransitionOverlay
- initial PART transition helper: LevelInitialTransition
- game-over overlay rendering / return-to-title flow: LevelGameOverOverlay
- gameplay-only function-key shortcuts: LevelDebugShortcuts
- gameplay sound effects: PickupSoundPlayer

**Fixed tick ownership:**
- Level owns the fixed gameplay simulation tick
- board-level systems are advanced before the player
- the maze-border timer is advanced as a normal board-level system
- the enemy runtime is advanced before the player, then the vegetable pickup and the player/enemy collision are checked after player movement
- while the vegetable freeze is active, enemy movement is skipped but player/enemy collision remains active
- while a pickup popup or the vegetable pause is active, normal gameplay is frozen and only the pause timer advances
- after a level is cleared, the board stays visible and frozen for 120 ticks before the PART screen
- while the player death sequence is active, normal gameplay is frozen and only the death animation advances
- while the HUD-to-maze life-entry animation is active, normal gameplay is frozen and the player sprite is hidden until the animation reaches the start cell
- while the level-transition screen is active, normal gameplay is frozen and only the transition timer advances
- when the death sequence completes, the player either starts a new-life HUD entry animation or the GAME OVER overlay / return-to-title flow starts
- when the transition timer completes for the first level, Level starts the initial HUD-to-maze entry animation
- when the transition timer completes for later levels, Level rebuilds the board and places the already-active player directly at PlayerStartCell without replaying the HUD entry animation

## 7. Collectible System

Collectibles are implemented as a separate runtime and visual system.

**Current structure:**
- the base flower layout is loaded from JSON
- collectible views are spawned at runtime under Level/Collectibles
- start-of-level special collectibles are generated from anchor families and replace some of the base flowers visually
- CollectibleFieldRuntime owns the runtime lookup and spawned views
- collectible visuals are kept separate from the static maze and gates
- CollectiblePickupResult carries semantic pickup information back to Level

### 7.1 Base flower layout

**Current model:**
- data/collectibles_layout.json stores the base flower mask
- the file currently uses a 2D grid matching the 11 x 11 logical maze
- one cell value means one flower should be spawned at that logical cell
- empty cells are explicitly represented in the layout

### 7.2 Start-of-level special collectible placement

**Current model:**
- the level start planner generates:
  - 3 letters
  - 3 hearts
  - 2 to 6 skulls depending on the level
- the planner uses three anchor families named A, B, and C
- four anchors are drawn without replacement in each family
- letters use draw[0], hearts use draw[1], and skulls use draw[2] then draw[3]
- the three letters are first selected by family, then permuted across the three family placements
- the transition overlay can ask CollectibleSpawnPlanner to generate a preview plan for the upcoming level
- the generated preview plan is cached so the next normal level rebuild consumes the same placements that were shown on the PART screen

Current implementation detail:
- anchor family coordinates are expressed directly in the Godot logical-cell coordinate system, with origin at the top-left of the maze

### 7.3 CollectibleFieldRuntime

**File:**
- scripts/level/CollectibleFieldRuntime.cs

**Current responsibilities:**
- spawn the base flower layout at level initialization
- keep one collectible view per occupied logical cell
- store semantic runtime state for each collectible:
  - kind
  - current color
  - letter kind, if any
- apply the start-of-level special collectible plan
- apply the global color cycle to hearts and letters
- support consumption of one collectible by logical cell
- expose HasRemainingProgressCollectibles() for level-completion checks
- expose CountRemainingProgressCollectibles() for debugging / future UI if needed
- support enemy skull checks through TryConsumeSkullAt(...)
- support clearing all remaining skulls when the player dies from a skull
- return a CollectiblePickupResult when something is consumed
- clear tracked collectible views if needed

### 7.4 Collectible color cycle

**Files:**
- scripts/gameplay/collectibles/CollectibleColorCycle.cs
- scripts/gameplay/collectibles/CollectibleColor.cs

**Current behavior:**
- only hearts and letters are affected by the color cycle
- flowers and skulls remain visually fixed
- the implemented cycle uses a 600-tick loop based on the reverse-engineered timing:
  - red: 31 ticks
  - yellow: 149 ticks
  - blue: 420 ticks
- the remake starts the visible cycle in blue
- the same current color is used for rendering, scoring, word progress, and blue-heart multiplier effects

### 7.5 Pickup timing

**Current pickup behavior:**
- PlayerController consumes collectibles when the movement motor reports that the player crossed a collectible anchor
- PlayerMovementStepResult exposes the real movement segments completed during the tick
- assisted turns can produce more than one movement segment in one tick
- checking all movement segments avoids missing collectibles during assisted turns
- Level.TryConsumeCollectible(...) delegates to CollectibleFieldRuntime.TryConsume(...)

### 7.6 Pickup consequences currently implemented

**Flower:**
- consumed immediately
- adds 10 points multiplied by the active heart multiplier
- no popup is shown
- if it was the final remaining progression collectible, the next-level transition starts immediately with the end-of-level pause

**Heart:**
- consumed and scored according to the current color
- blue = base 100 points
- yellow = base 300 points
- red = base 800 points
- active heart multiplier is applied to the score
- if the heart is blue, the heart multiplier advances after the score for that heart is calculated
- the HUD multiplier display updates when the multiplier step advances
- triggers the temporary pickup popup
- if it was the final remaining progression collectible, the next-level transition is queued until the popup finishes

**Letter:**
- consumed and scored according to the current color
- blue = base 100 points
- yellow = base 300 points
- red = base 800 points
- active heart multiplier is applied to the score
- blue letters are score-only
- red letters can progress SPECIAL when the letter belongs to SPECIAL
- yellow letters can progress EXTRA when the letter belongs to EXTRA
- A and E can progress either SPECIAL or EXTRA depending on color
- triggers the temporary pickup popup
- if it was the final remaining progression collectible, the next-level transition is queued until the popup finishes
- when EXTRA completes, the player gains one extra life immediately and EXTRA progress is reset so a future extra-life award requires collecting the full word again
- when SPECIAL completes, the web remake grants three extra lives immediately and SPECIAL progress is reset so the reward can be earned again
- SPECIAL / EXTRA completion does not yet trigger an immediate separate stage transition; normal board-clear level transition is implemented

**Skull:**
- consumed with no score when touched by the player
- removes all remaining skulls from the board before the player death sequence starts
- starts the player death sequence when touched by the player
- decrements lives immediately when it kills the player
- freezes normal gameplay while the player death sequence runs
- respawns the player at PlayerStartCell if lives remain
- starts the GAME OVER overlay / return-to-title flow if no lives remain
- can also kill an enemy through EnemyRuntime / TryConsumeSkullAt(...), in which case the enemy returns to the lair and the skull is removed

### 7.7 Level completion participation

CollectibleFieldRuntime now distinguishes between progression collectibles and non-progression hazards.

**Progression collectibles:**
- flowers
- hearts
- letters

**Non-progression collectibles:**
- skulls

A level is considered cleared when no flower, heart or letter remains in the collectible field.
Skulls do not block level completion.

Level checks this after each non-skull collectible pickup:
- if the last collectible was a flower, the end-of-level pause starts immediately
- if the last collectible was a heart or letter, the normal pickup popup finishes first
- the board then stays visible and frozen for 120 ticks before the level-transition screen is shown

### 7.8 Bonus vegetable

The central bonus vegetable system is implemented.

Current behavior:
- a bonus vegetable can appear in the central area after the enemy-release conditions are met
- collecting the vegetable awards the level-dependent vegetable bonus value
- the vegetable is collected at the exact center of its cell
- the whole game then pauses for 33 ticks, without popup
- enemies stay frozen until the life second has changed five times (241 to 300 ticks)
- frozen enemies remain collision-active and still kill the player on contact
- the freeze affects enemy movement / AI updates only; it does not disable player movement or enemy hitboxes
- timing is checked against MAME recordings; what the arcade displays during the pause is not known

Current arcade-facing rule:
```text
vegetable collected
-> award vegetable score
-> pause the game for 33 ticks
-> freeze enemy movement for five life-second changes
-> keep enemy collision fatal
```

## 8. Scoring, Heart Multiplier, Lives, and Word Progress

Current scoring and session-like files:

```text
scripts/gameplay/scoring/
├─ ScoreState.cs
├─ HeartMultiplierState.cs
├─ CollectibleScoreCalculation.cs
└─ CollectibleScoreService.cs

scripts/gameplay/collectibles/
└─ WordProgressState.cs

scripts/gameplay/player/
└─ PlayerLifeState.cs
```

### 8.1 ScoreState

**Purpose:**
- owns the current score value for the prototype level
- supports resetting and adding points

**Important:**
- score is currently owned by Level
- later this should probably move to GameSession when screen flow and persistent session state exist

### 8.2 HeartMultiplierState

**Purpose:**
- stores the current blue-heart multiplier step
- exposes the active multiplier value

**Current multiplier values:**

```text
step 0 = x1
step 1 = x2
step 2 = x3
step 3 = x5
```

**Current blue-heart behavior:**
- the score for a blue heart is calculated using the multiplier active before the heart is collected
- after the blue-heart score is applied, the multiplier step advances
- multiplier step is capped at step 3, which corresponds to x5
- the HUD highlights x2, x3, and x5 as they are unlocked
- the multiplier returns to x1 when the next PART screen appears

### 8.3 CollectibleScoreService

**Purpose:**
- calculates the base score and final score delta for a consumed collectible
- keeps the Level class from hardcoding collectible score tables directly

**Current score values:**

```text
Flower = 10
Blue heart / letter = 100
Yellow heart / letter = 300
Red heart / letter = 800
Skull = 0
```

**Current rule:**
- final score delta = base score × active heart multiplier

### 8.4 WordProgressState

**Purpose:**
- tracks collected SPECIAL letters
- tracks collected EXTRA letters
- applies color-based word progress rules
- reports whether a pickup changed a word or completed a word

**Current SPECIAL word:**

```text
S P E C I A L
```

**Current EXTRA word:**

```text
E X T R A
```

**Current rules:**
- red letters can progress SPECIAL
- yellow letters can progress EXTRA
- blue letters are score-only
- letters already active in the relevant word do not progress again
- letters not present in the relevant word do not progress
- after EXTRA completes, EXTRA progress is cleared back to inactive letters

### 8.5 PlayerLifeState

**Purpose:**
- tracks current player lives
- supports resetting lives, losing one life, and adding lives

**Current rules:**
- default initial lives = 3
- skull death removes one life
- EXTRA completion adds one life and resets EXTRA progress
- game over is true when lives <= 0

## 9. Temporary Pickup Popup

Current popup-related files:

```text
scripts/gameplay/collectibles/CollectiblePickupPopupState.cs
scripts/level/CollectiblePickupPopupView.cs
```

**Current behavior:**
- shown only when the player collects a heart or a letter; the vegetable uses the same state for its 33-tick pause, without popup
- displayed at the logical cell where the heart / letter was consumed
- top label displays the base score value: 100, 300, or 800
- bottom label displays the active multiplier when multiplier > 1
- player sprite is hidden while the popup is active
- normal gameplay is frozen while the popup is active
- popup duration = 30 simulation ticks
- after the popup finishes:
  - popup view is removed
  - player sprite is restored
  - normal gameplay resumes unless a next-level transition was queued
  - if a final heart / letter cleared the board, the PART transition screen starts after the popup

**Current popup tuning:**
- font size = 22
- score label position = Vector2(-4, 4)
- multiplier label position = Vector2(-8, 26)
- label line size = Vector2(48, 26)

## 10. Player Lives and Death Sequence

Current player-life and death-related files:

```text
scripts/gameplay/player/
├─ PlayerDeathSequenceState.cs
├─ PlayerDeathState.cs
├─ PlayerDeathVisualSheet.cs
└─ PlayerLifeState.cs
```

**Current skull-death behavior:**
- the touched skull is consumed and removed from the collectible field
- all remaining skulls are removed before the death sequence starts
- no score is awarded
- one life is removed immediately
- the HUD lives display updates immediately
- normal gameplay freezes
- the player plays the arcade-style death sequence
- when the death sequence completes:
  - if lives remain, the player respawns at PlayerStartCell
  - if no lives remain, the player remains hidden, GAME OVER is shown, and Main returns to the title screen after the configured delay

**Current enemy-death behavior:**
- touching an active enemy immediately hides all enemy views before the player death sequence starts
- no collectible is consumed and no score is awarded
- one life is removed immediately
- normal gameplay freezes during the death sequence
- when the death sequence completes and lives remain:
  - the player respawns at PlayerStartCell
  - all enemies active in the maze are cleared
  - one enemy is shown waiting in the lair again
  - the maze-border timer is reset
  - already consumed collectibles remain consumed
  - rotating gate orientations are preserved

**Current death visual behavior:**
- phase 1: red player shrink sequence
- phase 2: ghost apparition sequence
- phase 3: ghost zigzag upward sequence
- total duration = 240 simulation ticks, about 4 seconds at arcade timing
- the movement motor is not advanced during death
- the normal player sprite is hidden while the runtime death sprite is visible

**Current limitations:**
- full original arcade game-over / high-score flow is not implemented yet
- player death still uses the current high-level red shrink / ghost sequence rather than exact tile-level arcade rendering

### 10.1 HUD-to-maze life entry animation

**Current behavior:**
- the animation is played when the first life enters the maze after the initial PART screen
- the animation is played again after a death, when at least one life remains
- the animation is not played when the player clears a level and advances to the next PART screen; the same active life continues and is placed directly at `PlayerStartCell` in the next maze
- the animated ladybug starts from the rightmost currently visible HUD life slot and moves horizontally first, then vertically, until it reaches the player start position
- movement speed is `4` scene pixels per simulation tick, matching one arcade pixel per tick with the current render scale
- the normal player sprite is hidden while the entry animation is active
- board simulation is frozen until the animated sprite reaches the start position
- if the life counter exceeds the visible HUD cap, the source HUD slot is temporarily hidden during the animation to avoid a duplicate sprite remaining under the moving sprite
- `assets/audio/enter_maze.wav` is played as soon as the HUD-to-maze animation actually starts

**Life display rules validated against MAME observation:**
- before level 1 starts, the initial PART screen shows the total starting stock of lives; with 3 lives, the HUD shows 3 ladybug sprites
- once gameplay starts, the HUD shows spare lives only; with 3 total lives, this means 2 HUD sprites plus the active player in the maze
- after clearing a level without dying, later PART screens still show only the spare lives, because the active player life is carried forward into the next level
- after death, the active player life is lost; if lives remain, one spare life leaves the HUD and becomes the new active player in the maze

## 11. HUD

**Current HUD script:**
- scripts/ui/Hud.cs

**Current scene setup:**

```text
Level
└─ Hud (CanvasLayer)
   └─ Root (Control)
	  ├─ SpecialWordLabel (RichTextLabel)
	  ├─ ExtraWordLabel (RichTextLabel)
	  ├─ MultipliersLabel (RichTextLabel)
	  ├─ ScoreLabel (Label)
	  └─ LivesLabel (Label used as the sprite-icon anchor)
```

**Current responsibilities:**
- find the score label
- find the lives label
- find the SPECIAL word RichTextLabel
- find the EXTRA word RichTextLabel
- find the multiplier RichTextLabel
- display the current score
- display the current lives as sprite icons, capped to five visible icons
- distinguish between total lives and spare lives by tracking whether the current life is already in the maze
- on the initial PART screen, temporarily show the full starting stock before the first active life enters the maze
- hide the source HUD slot while the HUD-to-maze life-entry animation is active
- create and advance the temporary animated sprite used for the HUD-to-maze life-entry sequence
- use frame index 1 from the player spritesheet by default for the spare-life icon
- display SPECIAL with inactive letters in grey and active letters in red
- display EXTRA with inactive letters in grey and active letters in yellow
- display x2 / x3 / x5 with inactive entries in grey and active entries in blue

**Current typography:**
- Hud.cs loads `res://assets/fonts/PressStart2P-Regular.ttf`
- SPECIAL, EXTRA, and x2 / x3 / x5 use Press Start 2P through RichTextLabel theme overrides
- the numeric score uses Press Start 2P through Label theme overrides
- current font-size constants are 26 for the upper HUD labels and 30 for the numeric score
- the upper HUD label positions are still controlled by Level.tscn; after the font change, their vertical offset was adjusted so the glyphs are not clipped at the top of the viewport

**Important:**
- Hud.cs does not hardcode label positions, anchors, sizes, or editor layout
- Hud.cs does build the BBCode text used to color individual word letters and multiplier entries
- Hud.cs creates the runtime TextureRect children used for the life icons under LivesLabel
- Hud.cs owns the temporary life-entry sprite and exposes tick-based methods so Level can advance it from the fixed simulation loop
- visual placement is controlled by Level.tscn
- credits, top score, and full arcade screen flow are not implemented yet


## 12. Maze Border Enemy Release Timer

Current maze-border timer files:

```text
scenes/level/MazeBorderTimer.tscn
scripts/level/MazeBorderTimerView.cs
scripts/gameplay/enemies/EnemyReleaseBorderTimer.cs
assets/sprites/props/maze_border_timer_tiles.png
```

**Current role:**
- render the animated white / green border tiles around the maze
- represent the arcade enemy-release clock visually
- keep the border clock separate from the collectible heart / letter color cycle
- return a completion signal used by Level / EnemyRuntime to release the next waiting enemy

**Current visual model:**
- MazeBorderTimerView creates Sprite2D tile instances at runtime
- the fixed purple maze wall remains inside assets/images/maze_background.png
- the timer layer uses transparent white / green tiles from assets/sprites/props/maze_border_timer_tiles.png
- the simplified tilesheet contains:
  - top-left corner
  - top-right corner
  - bottom-left corner
  - bottom-right corner
  - vertical border tile
  - horizontal border tile
- the right and bottom edge tiles use separate placement offsets so the simplified tileset can match the current maze background
- the visual sequence starts near the middle of the top border and proceeds clockwise

**Current timing model:**
- EnemyReleaseBorderTimer implements a countdown / reload model based on the reverse-engineered arcade RAM pair 60AA / 60AB
- the border timer is independent from the 600-tick collectible color cycle used by hearts and letters
- the first border step occurs only after a full countdown period
- current level-based periods are:

```text
Level 1       = 9 simulation ticks per border step
Levels 2 to 4 = 6 simulation ticks per border step
Level 5+      = 3 simulation ticks per border step
```

**Current Level integration:**
- Level finds the optional MazeBorderTimer node at startup
- Level configures it from the current _levelNumber
- Level advances it from AdvanceBoardSimulationOneTick()
- the timer is frozen during heart / letter popup pauses
- the timer is frozen during the player death sequence
- the timer is frozen during the level-transition screen
- when the border cycle completes, Level asks EnemyRuntime to release the next waiting enemy
- after player death, Level resets the border timer as part of the attempt restart

**Current implementation note:**
- the border clock is now connected to enemy release
- every completed release cycle should provide a release opportunity; the current implementation avoids creating an extra visual cycle that releases no enemy
- the remake uses high-level Sprite2D rendering rather than reproducing the original VRAM / color RAM writes literally


## 13. Enemy System

Enemies now use an arcade-informed runtime with validated chase timing, progressive
speed and precise rotating-gate reversal probes. The implementation remains
intentionally high-level and maintainable: it preserves reverse-engineered gameplay
principles without copying the original RAM layout literally.

Current enemy-related files:

```text
scenes/enemies/Enemy.tscn
assets/sprites/enemies/enemy_level1.png
assets/sprites/enemies/enemy_level2.png
assets/sprites/enemies/enemy_level3.png
assets/sprites/enemies/enemy_level4.png
assets/sprites/enemies/enemy_level5.png
assets/sprites/enemies/enemy_level6.png
assets/sprites/enemies/enemy_level7.png
assets/sprites/enemies/enemy_level8.png

scripts/actors/EnemyController.cs
scripts/gameplay/enemies/
├─ EnemyBasePreferenceSystem.cs
├─ EnemyChaseSystem.cs
├─ EnemyFreeze.cs
├─ EnemyLair.cs
├─ EnemyLevelCatalog.cs
├─ EnemyLevelDefinition.cs
├─ EnemyMovementAi.cs
├─ EnemyMovementSimulation.cs
├─ EnemyMovementTuning.cs
├─ EnemyNavigationCell.cs
├─ EnemyNavigationGrid.cs
├─ EnemyPlayfield.cs
├─ EnemyReleaseBorderTimer.cs
├─ EnemyRuntime.cs
├─ EnemySpeedSystem.cs
├─ MonsterDir.cs
├─ MonsterEntity.cs
└─ MonsterRuntimeState.cs
```

### 13.1 Runtime architecture

**EnemyRuntime** is the top-level enemy coordinator owned by Level.
It creates the runtime Enemies parent if needed, instantiates four enemy views,
owns the four logical enemy slots, checks skull deaths after each sub-step, starts the
vegetable freeze, exposes collision-active monsters to Level, handles release from the
lair through EnemyLair, and resets attempt-level enemy state after player death.

**EnemyMovementSimulation** owns the enemy tick without scene nodes, so the automated
tests run the same code as the game. On each tick it:
- advances the life clock, chase timers and vegetable freeze
- rebuilds the allowed directions from the maze and gates
- prepares base preferences, then applies the chase guidance of the previous tick
- rebuilds the chase guidance for the next tick
- moves the enemies, unless they are frozen

It preserves the arcade processing order: the sub-step count is computed
once per fixed tick, then Enemy0 completes all of its sub-steps before Enemy1,
Enemy2 and Enemy3. When the vegetable freeze is active, the simulation skips enemy
movement updates but Level still checks collision-active monsters after player movement,
so frozen enemies remain fatal.

**MonsterEntity** stores the gameplay state of one enemy slot:
- slot id
- arcade-pixel position
- current direction
- preferred direction
- chase timer
- arcade sprite code assigned to the slot
- arcade sprite attribute / palette value assigned to the slot
- runtime state
- movement / collision flags
- lair visibility flag

**EnemyController** owns only the visual node for one enemy.
It receives the slot-specific visual definition, loads the matching enemy
spritesheet, builds right/up animations at runtime, mirrors the sprite for
left/down, and applies the visual offset used to align the enemy art with the maze.

**EnemyLevelCatalog / EnemyLevelDefinition** map the current level number and enemy
slot id to the arcade sprite code, arcade attribute, spritesheet path, and animation
frame layout used by EnemyController. The current implementation provides enemy
visual sheets for the eight arcade insect types through
`assets/sprites/enemies/enemy_level1.png` through `enemy_level8.png`.

Current arcade sprite selection model:
- levels 1 through 8 ignore the enemy slot and use one insect type for all four slots
- levels 1 through 8 use explicit reverse-engineered tables:
  - sprite codes = 18, 30, 60, 48, 78, 90, A8, C0
  - attributes   = 01, 02, 04, 03, 05, 06, 07, 08
- the level 3 / level 4 inversion is preserved: level 3 uses spriteCode 0x60 / attr 0x04, and level 4 uses spriteCode 0x48 / attr 0x03
- levels 9 and later use the reverse-engineered slot formula:
  - start = (level - 1) & 0x07
  - if start >= 5, start -= 5
  - n = start + enemySlot
  - spriteCode = 0x18 + 0x18 * n
  - attr = n + 1
- current Godot spritesheets are stored by first visible level name, so spriteCode 0x48 maps to enemy_level4.png and spriteCode 0x60 maps to enemy_level3.png

**EnemyNavigationGrid** builds an enemy navigation map from the static MazeGrid and
the current GateSystem state. It stores allowed directions and BFS guidance
directions separately.

**EnemyMovementAi** performs one active enemy sub-step of exactly one arcade pixel.
At decision centers it follows the validated preferred -> current -> fallback
order, using a local `61C1`-like rejected-direction mask and the fixed arcade
fallback order Left, Down, Right, Up. Candidate directions are validated through
both the navigation grid and the local playfield resolver.

On every sub-step, including immediately after a decision-center choice,
`EnemyMovementAi` also evaluates one precise rotating-gate reversal probe. Its
offsets are Left (-1), Up (-4), Right (+8), Down (+7) on the
movement axis. `EnemyPlayfield.IsTurningGateArmAt(...)` reports only the diagonal arm of
a gate being turned; a gate at rest never reverses an enemy.

**EnemyBasePreferenceSystem** prepares non-chase preferred directions continuously
before chase/BFS overrides. Its B9-like counter starts at `0xB3`, decrements once
per gameplay tick with byte wrapping, and uses threshold `0x90` on odd levels or
`0x24` on even levels. The pseudo-random branch remains a deterministic C#
approximation of the Z80 R-register source.

**EnemyChaseSystem** owns the arcade-inspired chase timing state:
- a 60-tick divider and capped per-life elapsed-time counter
- level activation-pattern table at ROM 0x4788
- activation match table at ROM 0x47A6
- round-robin enemy selector
- chase duration tables at ROM 0x47AE / 0x47CD
- optional hard-table selection

Activation windows are skipped while no enemy is in the maze, and the life clock starts
36 ticks after the maze-border timer.

**EnemyLair** chooses the waiting enemy: the first free slot, each time an enemy leaves.
A killed enemy stays out of play until the next exit unless the lair is empty.

A waiting lair enemy may receive a chase timer. BFS guidance is applied after the
enemy becomes movement-active.

**EnemySpeedSystem** computes one global sub-step count per fixed tick from the
level base-index table at ROM 0x0EA6, the per-life time ramp, and the speed tables
at ROM 0x0ED8 / 0x0EE8. Encoded speeds range from 1.0 to 2.0 pixels per tick. One
shared 8-bit fractional accumulator reproduces the 1.2, 1.5 and 1.8 speeds.

### 13.2 Current enemy behavior

Current implemented behavior:
- four enemy slots exist
- one enemy is visible in the central lair before the first release
- the visible waiting enemy is placed at logical cell (5, 5), using the enemy decision anchor X&0x0F=0x08 and Y&0x0F=0x06
- enemies are released by the maze-border timer
- enemy spritesheets are selected through the reverse-engineered arcade sprite/attribute rules
- levels 1 through 8 use the same insect for all four enemy slots
- levels 9 and later use the current level number plus enemy slot id to produce four different insects per level
- each MonsterEntity stores the arcade-facing SpriteCode and SpriteAttribute values used to select its visual definition
- after one enemy leaves the lair, another waiting enemy becomes visible if a slot is available
- active enemies move through one or more one-pixel sub-steps per fixed tick
- the speed is selected from arcade ROM tables by level and elapsed time in the current life, with one global fractional accumulator shared by all enemies
- the default speed table ranges from 1.0 to about 1.8 pixels per tick; the optional hard table reaches 2.0
- enemies make direction choices at decision centers, except in straight corridor cells without an adjacent gate
- at decision centers, the preferred direction is validated before movement
- if the preferred direction is rejected, the current direction is tested before fallback
- preferred/current-direction rejection feeds a local `61C1`-like rejected-direction mask
- fallback scans the arcade direction order Left, Down, Right, Up / raw 01, 02, 04, 08 only after preferred and current directions both fail
- fallback candidates are validated through both the enemy navigation grid and the local playfield / gate probe
- apparent center reversals can be normal fallback results after rejection, not forced-reversal events
- outside decision centers, preferred direction and fallback are ignored and the enemy normally keeps its current direction
- one precise gate probe per direction can force an immediate reversal on any sub-step when it meets the diagonal arm of a gate being turned
- normal local movement probes use simulator-derived directional offsets: left = X-1,Y; up = X,Y-7; right = X+8,Y; down = X,Y+2
- gate-reversal probes use the arcade offsets in gameplay coordinates: left X-1, up Y-4, right X+8, down Y+7
- enemy directions use a separate MonsterDir enum: Left=0x01, Up=0x02, Right=0x04, Down=0x08
- navigation considers the static maze and current rotating-gate states
- base preferred directions are recalculated continuously before chase/BFS override
- B9 starts at 0xB3 and switches mode at 0x90 on odd levels or 0x24 on even levels
- the deterministic mode rotates the player's current/effective direction through Left, Up, Right, Down, one step per enemy slot
- the pseudo-random mode generates one direction per enemy through a reproducible C# approximation of the Z80 R-register source
- a BFS guidance map can temporarily override preferred directions during chase phases
- chase activation follows the level/pattern ROM tables rather than a single first-threshold approximation
- chase duration is indexed by elapsed life time through the ROM duration table
- a waiting enemy in the lair can be armed for chase, and its timer counts down normally
- enemies collide with the player using the strict arcade-style window: abs(dx) < 9 and abs(dy) < 9
- enemies can be frozen by the central vegetable bonus; while frozen, movement is skipped but collision remains fatal
- enemies can be killed by skulls; they return to the lair at the next enemy exit, or at once when the lair is empty

### 13.3 Enemy visual selection by level and slot

The current enemy visual selection follows the reverse-engineered arcade initialization logic from FUN_ram_3061 / FUN_ram_3087.

For levels 1 through 8, all four enemy slots use the same insect type for the current level:

```text
Level 1 = spriteCode 18 / attr 01
Level 2 = spriteCode 30 / attr 02
Level 3 = spriteCode 60 / attr 04
Level 4 = spriteCode 48 / attr 03
Level 5 = spriteCode 78 / attr 05
Level 6 = spriteCode 90 / attr 06
Level 7 = spriteCode A8 / attr 07
Level 8 = spriteCode C0 / attr 08
```

For levels 9 and later, the visual type depends on both the current level and the enemy slot id:

```text
start = (level - 1) & 0x07
if start >= 5:
    start -= 5

n = start + enemySlot

spriteCode = 0x18 + 0x18 * n
attr       = n + 1
```

Validation examples:

```text
Level 9  : 18/01, 30/02, 48/03, 60/04
Level 10 : 30/02, 48/03, 60/04, 78/05
Level 13 : 78/05, 90/06, A8/07, C0/08
Level 14 : 18/01, 30/02, 48/03, 60/04
```

Important mapping detail:
- the natural arcade order is 18, 30, 48, 60, 78, 90, A8, C0
- the first eight visible levels present level 3 and level 4 crossed relative to that natural order
- therefore spriteCode 0x48 maps to assets/sprites/enemies/enemy_level4.png
- spriteCode 0x60 maps to assets/sprites/enemies/enemy_level3.png

### 13.4 Player death from enemy

When the player touches an active enemy:
- enemy views are hidden immediately before the red shrink / ghost death sequence starts
- the player loses one life
- normal board simulation freezes while the death sequence runs
- if lives remain, the board attempt restarts after the death sequence

The attempt restart resets only the enemy-related attempt state:
- active enemies in the maze are cleared
- one enemy is placed back in the lair as waiting / visible
- chase timers and round-robin state are reset
- the maze-border release timer is reset

The attempt restart deliberately preserves:
- consumed flowers, hearts, letters and skulls
- current rotating-gate orientations
- score
- lives after the already-applied life loss
- SPECIAL / EXTRA progress
- heart multiplier state

### 13.5 Current enemy limitations

The current enemy system is substantially closer to the arcade than the earlier
first-playable implementation, but it is not claimed to be a literal or fully
verified hardware reproduction.

Remaining approximations / open points:
- the pseudo-random branch uses a deterministic C# generator rather than the Z80 R register
- the exact UI difficulty-label mapping for the alternative chase and speed tables has not been validated end-to-end in the remake
- the speed accumulator is reset on each life; if the arcade preserves a fractional phase in an edge case, at most one sub-step phase can differ
- the rejected-direction mask is local to one Godot decision call rather than persisting across multiple sub-steps of the same enemy frame
- the precise semantic mapping from every original local tile code to the high-level rotating-gate model is not reproduced literally
- the exact enemy path and visual state progression while leaving or returning to the lair remain simplified
- enemy movement is covered by automated tests that replay MAME recordings; the measured differences are listed in `enemy_movement_mame_divergences.md`

## 14. Rotating Gate System

Rotating gates are implemented as a dynamic gameplay system.

**Current structure:**
- gate views are authored in Level.tscn
- LevelGateRuntime scans those placed views
- LevelGateRuntime builds the runtime GateSystem
- gate logic is kept separate from the static maze
- gate collision is evaluated by PlayfieldCollisionResolver
- actor-specific probe timing is supplied through PlayfieldCollisionProfile
- gate timers are advanced by the Level-owned fixed simulation tick

Current gate-related files:
- scripts/gameplay/gates/GateContactHalf.cs
- scripts/gameplay/gates/GateLogicalState.cs
- scripts/gameplay/gates/GateOrientation.cs
- scripts/gameplay/gates/GateSystem.cs
- scripts/gameplay/gates/GateTuning.cs
- scripts/gameplay/gates/GateTurningVisual.cs
- scripts/gameplay/gates/GateVisualState.cs
- scripts/gameplay/gates/RotatingGateRuntimeState.cs
- scripts/level/LevelGateRuntime.cs
- scripts/level/RotatingGateView.cs

## 15. Playfield Step Evaluation

Dynamic movement legality is evaluated beyond the static maze.

**Files:**
- scripts/gameplay/PlayfieldCollisionProfile.cs
- scripts/gameplay/PlayfieldCollisionResolver.cs

Current flow:
- an actor movement system requests one attempted pixel step
- the actor supplies a PlayfieldCollisionProfile
- the profile contains one probe for fixed maze walls and one probe for rotating-gate contact
- Level forwards the request to PlayfieldCollisionResolver
- PlayfieldCollisionResolver asks MazeGrid for the static result using the profile's static-wall probe
- if the static maze blocks the step, the result is BlockedByFixedWall
- otherwise, PlayfieldCollisionResolver overlays dynamic rotating-gate checks using the profile's gate-contact probe
- the final result is returned as PlayfieldStepResult
- if a gate blocks a player step and can be pushed, PlayerMovementMotor asks Level to push the gate and then re-evaluates the same step

**Current possible outcomes:**
- Allowed
- BlockedByFixedWall
- BlockedByGate

**Current collision profiles:**
- player fixed-wall leads remain calibrated as Left=8, Right=7, Up=8, Down=7
- player rotating-gate contact leads are calibrated separately as Left=6, Right=6, Up=6, Down=6
- enemies keep their simulator-derived local probe offsets for both fixed-wall and gate checks: Left=1, Right=8, Up=7, Down=2

This keeps the player-specific gate contact timing from leaking into enemy movement and decision validation.

## 16. Player Movement System

The current player movement system is an arcade-oriented fixed-tick model.
It includes reverse-engineered assisted-turn behavior and is split into dedicated helper classes.

Current player-related files:
- PlayerController.cs
- PlayerDebugOverlay.cs
- PlayerInputState.cs
- PlayerMovementDebugTrace.cs
- PlayerMovementMotor.cs
- PlayerMovementSegment.cs
- PlayerMovementStepResult.cs
- PlayerMovementTuning.cs
- PlayerTurnAssistFlags.cs
- PlayerTurnPath.cs
- PlayerTurnWindowDecision.cs
- PlayerTurnWindowMaps.cs
- PlayerTurnWindowResolver.cs

### 16.1 PlayerController

**File:**
- scripts/actors/PlayerController.cs

**Current role:**
- orchestrate input, player movement, sprite facing, render offset, debug overlay updates, and collectible pickup checks
- receive the Level reference
- forward input events to PlayerInputState
- advance PlayerMovementMotor only when Level asks it to run one fixed simulation tick
- update facing animation immediately from input
- apply gameplay position and render offset to the scene node
- update PlayerDebugOverlay when debug drawing is enabled
- consume collectibles along every movement segment reported by the motor
- hide or show the gameplay sprite when Level starts / finishes a pickup popup
- run the visual player death sequence through a separate runtime death sprite
- expose the current arcade-pixel position used by Level for player/enemy collision and enemy BFS guidance
- respawn the player at the level start cell after death when lives remain

**Important:**
- PlayerController no longer owns the global fixed tick accumulator
- Level owns the fixed gameplay tick and calls PlayerController.AdvanceOneSimulationTick()
- PlayerController is intentionally light for movement rules; gameplay movement rules are implemented in PlayerMovementMotor
- PlayerController currently also owns the death visual orchestration because it owns the player sprites

### 16.2 Player movement helpers

**PlayerInputState:**
- tracks held movement directions
- receives movement actions that may come from keyboard arrows, gamepad D-pad, or gamepad left analog stick
- tracks the relative order in which they were pressed
- resolves the currently intended direction
- if several movement keys are held, the last pressed one wins

**PlayerMovementMotor:**
- owns gameplay movement state
- applies arcade-style movement rules one fixed tick at a time
- validates every committed pixel segment against the active playfield
- resolves pushable rotating gates and re-evaluates the same step
- returns the complete set of one-pixel movement segments completed during the tick
- supports resetting the gameplay position to PlayerStartCell during respawn

**PlayerTurnWindowMaps:**
- generates available player turn lanes from MazeGrid
- keeps generated Y lanes in the mirrored original-screen order expected by the turn-window policy

**PlayerTurnWindowResolver:**
- applies the arcade-style pixel window policy around the generated lanes
- chooses high-level turn paths

**PlayerMovementStepResult / PlayerMovementSegment:**
- represent the outcome of one movement-motor tick
- expose the real one-pixel movement segments completed during that tick

## 17. Current Player Movement Behavior

The current player movement model includes:

- fixed tick update owned by Level
- integer arcade-pixel gameplay position
- 1 pixel straight movement per normal tick
- assisted-turn ticks that can include two one-pixel segments
- buffered multi-key input using last-pressed-wins
- movement input works through Godot actions mapped to keyboard arrows, gamepad D-pad, and gamepad left analog stick
- request latching for some direction changes
- preserved movement context during short taps
- explicit current / wanted / facing / offset directions
- lane alignment inside 16x16 logical cells
- turn lanes generated from MazeGrid through PlayerTurnWindowMaps
- turn-window selection through PlayerTurnWindowResolver
- close-range alignment assists
- full assisted turns with orthogonal correction
- static maze validation for every committed movement segment
- dynamic rotating-gate validation layered on top of the static maze
- same-tick gate push resolution and re-evaluation
- short gate turning visuals
- collectible pickup checks across all movement segments in a tick
- pause of normal player movement while a heart / letter popup is active
- pause of normal player movement while the player death sequence is active
- respawn reset to PlayerStartCell after a completed death sequence when lives remain

## 18. Level Progression and Transition Screen

The game now supports automatic progression from one level to the next.

### 18.1 Completion rule

A board is complete when all progression collectibles have been consumed:

```text
flowers + hearts + letters = required for level clear
skulls = hazards only, not required for level clear
```

This rule is evaluated by Level using CollectibleFieldRuntime after each non-skull pickup.

### 18.2 Transition timing

When the final progression collectible is consumed:

```text
last flower consumed
-> board stays visible and frozen for 120 ticks
-> PART screen

last heart / letter consumed
-> normal score popup runs first
-> board stays visible and frozen for 120 ticks
-> PART screen
```

Normal board simulation is frozen during the pause and while the transition screen is active. The HUD-to-maze life-entry animation is not replayed for normal level transitions: the active player life is carried into the next board and placed directly at the start cell after the PART screen ends.

### 18.3 Transition overlay

The temporary transition screen is implemented by LevelTransitionOverlay.
It is created by Level at runtime and displays an arcade-style PART panel for the upcoming level.

Current displayed information:

```text
PART <next level>
<vegetable icon> = <bonus value>
<vegetable name>
<skulls planned for next level>
<letters planned for next level>
<hearts planned for next level>
GOOD LUCK
```

Current visual behavior:
- the black transition panel stays inside the purple maze frame
- the purple maze frame remains visible
- the upper HUD and lower HUD remain visible
- the maze-border timer tiles remain visible
- PART, the bonus formula, the vegetable name, and GOOD LUCK use the bundled Press Start 2P font
- current transition-label font sizes are 28 for PART, 24 for the bonus formula, 26 for the vegetable name, and 24 for GOOD LUCK
- sprites are rendered through high-level Godot UI controls rather than arcade VRAM / color RAM writes

Current preview-plan behavior:
- LevelTransitionOverlay asks CollectibleSpawnPlanner for a preview spawn plan for the upcoming level
- CollectibleSpawnPlanner caches that plan
- the next normal CollectibleSpawnPlanner.Generate(...) call for the same level returns the cached plan
- this makes the skull count, letter icons, and heart icons shown on the PART screen match the collectibles spawned when the board starts

Current duration of the PART screen:

```text
120 fixed simulation ticks, roughly two seconds
```

### 18.4 State preserved and reset

The current prototype still owns session-like state inside Level.
When moving to the next level, the following state is preserved:

```text
score
lives
SPECIAL progress
EXTRA progress
```

The heart multiplier returns to x1.

The following board-local runtime state is rebuilt:

```text
rotating gate runtime state
collectible field and special collectible placement
collectible color cycle
enemy runtime and enemy views
maze-border enemy-release timer
player gameplay position
```

When advancing after level 1 or later, the active life is preserved. Only board-local state is rebuilt; the HUD spare-life count is not decremented and no entry animation is played. The first level is the exception: after the initial PART screen, the first active life is animated from the HUD into the maze.

### 18.5 Gameplay function-key debug shortcuts

Gameplay-only function-key shortcuts are implemented in `scripts/debug/LevelDebugShortcuts.cs`. Main creates this runtime child under the active Level scene only when debugging is enabled and the Level scene has `EnableFunctionKeyDebugShortcuts` enabled.

Current shortcuts:

```text
F1  = start the normal transition to the next level
F2  = simulate collecting E X T R A as yellow letters
F3  = simulate collecting S P E C I A L as red letters
F12 = save the current viewport as a PNG screenshot
```

F2 is intended for testing the EXTRA extra-life award and the five-icon lives HUD cap. It resets EXTRA first, simulates the full yellow-letter sequence, awards one life through the normal completion path, and then resets EXTRA again so no letters remain active afterward. F3 does the same for SPECIAL with red letters, awarding three lives through the normal completion path and resetting SPECIAL afterward.

These shortcuts are development-only and should later either be removed or guarded behind a broader debug build / tooling policy.


## 19. Title Screen, Game Over, and Function Keys

The project now has a minimal top-level screen loop owned by Main:

```text
TitleScreen
-> Level
-> GAME OVER overlay
-> TitleScreen
```

Current behavior:
- Main starts with scenes/ui/TitleScreen.tscn.
- TitleScreen builds its visual layout from code and emits StartRequested on normal key / joypad button input.
- The title-screen PRESS ANY KEY prompt uses `res://assets/fonts/PressStart2P-Regular.ttf` at size 26.
- The prompt color pulses between white and light gray; the current minimum brightness used in the local tuning is 0.55.
- The small prompt ladybug is positioned to the left of the text without being clipped by the left edge of the viewport.
- Main then instantiates scenes/level/Level.tscn and asks Level to show the initial PART transition before gameplay begins.
- When the player reaches game over, LevelGameOverOverlay draws a GAME OVER panel inside the maze frame.
- The GAME OVER text uses the bundled Press Start 2P font; the current local tuning uses font size 28.
- After the measured arcade-style delay, Level emits GameOverFinished and Main returns to the title screen.
- Escape is reserved for quitting the desktop game and is ignored by the title screen start-input handler.
- F1, F2, F3, and F12 are reserved for Level debug shortcuts and are ignored by the title screen start-input handler.

## 20. What Is Currently Working

The following is already implemented and functional:

- Main scene launches correctly
- Main starts on the title screen
- the title screen starts a fresh Level scene on normal key / joypad button input
- Escape quits the game from any screen
- Escape does not start the game from the title screen
- F1, F2, F3, and F12 do not start the game from the title screen
- player movement works with keyboard arrow keys
- player movement works with gamepad D-pad and left analog stick
- Level scene is instantiated from Main
- maze background is displayed
- upper HUD strip has room above the maze
- lower HUD displays lives and score below the maze
- SPECIAL, EXTRA, and x2/x3/x5 are displayed in the upper HUD
- the title prompt, upper HUD labels, score, PART transition labels, and GAME OVER overlay use Press Start 2P
- the title prompt pulses between white and light gray
- pre-placed rotating gates are displayed
- maze-border timer tiles are displayed around the maze
- maze-border timer animation starts near the middle of the top border and advances clockwise
- maze-border timer speed follows the reverse-engineered level periods: 9 ticks at level 1, 6 ticks at levels 2-4, and 3 ticks at level 5+
- maze-border timer completion is connected to enemy release
- player is displayed
- player start position is defined through Level.PlayerStartCell
- player preview updates in the editor
- rotating gate preview updates in the editor
- logical static maze is loaded from JSON
- logical cell walls are interpreted correctly
- coordinate conversion is centralized through LevelCoordinateSystem
- playfield collision evaluation is centralized through PlayfieldCollisionResolver
- movement is validated against the static maze
- movement outside the maze bounds is blocked
- rotating gates influence movement legality
- rotating gates can be pushed
- gate runtime state is managed through LevelGateRuntime
- maze-border timer is driven by the Level-owned fixed simulation tick
- maze-border timer is frozen during pickup popups and the player death sequence
- gate logical state toggles immediately on successful push
- gate turning visuals are shown briefly
- Level owns the fixed simulation tick
- player movement runs pixel by pixel in gameplay coordinates
- keyboard and gamepad movement share the same PlayerInputState / PlayerMovementMotor path
- buffered multi-key input works
- short-tap turn behavior preserves movement context
- assisted turns work at intersections
- blocked wall corrections no longer cause unintended sideways sliding
- pushable gates can be handled from assisted-turn contexts
- movement segments are reported to the controller
- collectibles can be consumed reliably during assisted turns
- movement architecture is refactored into dedicated helper classes
- player turn-lane candidates are generated from the logical maze instead of hardcoded ROM-style masks
- the base flower layout is loaded from JSON and spawned at runtime
- collectible runtime state is managed through CollectibleFieldRuntime
- flowers are displayed at the correct logical cells of the maze
- start-of-level letters, hearts, and skulls are generated and displayed
- special collectible placement uses corrected Godot logical-cell anchors
- hearts use an overlay-based visual setup
- hearts and letters use a global visual color cycle
- heart and letter colors use the arcade-style measured RGB values
- collectible letter sprite mapping matches the current spritesheet
- flowers add score immediately
- hearts and letters add score according to current color and multiplier
- blue hearts advance the heart multiplier after their own score is computed
- the upper HUD highlights x2 / x3 / x5 as blue hearts unlock multiplier steps
- heart / letter pickup shows a temporary score / multiplier popup
- player sprite is hidden and normal gameplay is frozen during the popup
- popup is removed and player sprite is restored after 30 ticks
- SPECIAL word progress works for valid red letters
- EXTRA word progress works for valid yellow letters
- EXTRA completion grants one extra life and resets EXTRA progress
- SPECIAL completion grants three extra lives and resets SPECIAL progress
- lives are tracked and displayed as sprite icons, with no semantic cap and a five-icon HUD display cap
- spare-life icons use the second player spritesheet frame by default
- the initial PART screen shows the full starting life stock before the first active life enters the maze
- during gameplay and later PART screens, the HUD shows spare lives only while the active life is represented by the player in the maze
- the HUD-to-maze life-entry animation runs at game start and after death, but not when advancing to the next level
- the life-entry animation plays `assets/audio/enter_maze.wav` when it starts
- skull pickup is lethal to the player
- skull death removes all remaining skulls before the death sequence starts
- skull death removes one life and starts the player death sequence
- enemies use an arcade-informed movement system with ROM-table chase timing, progressive speed and precise gate reversals
- one enemy is visible waiting in the central lair before the first release
- enemies are released by the maze-border timer
- enemy movement is fixed-tick and built from one-pixel sub-steps
- enemy speed follows arcade ROM tables by level and elapsed life time, using one shared fractional accumulator
- enemies use a separate direction enum from player movement
- enemies use decision-center movement at X&0x0F=0x08 and Y&0x0F=0x06
- enemy center decisions use preferred-direction validation before movement
- enemy center decisions test the current direction before falling back when the preferred direction is rejected
- enemy center decisions use a local `61C1`-like rejected-direction mask
- enemy fallback scans the arcade order Left, Down, Right, Up / raw 01, 02, 04, 08 only after preferred and current directions both fail
- enemy fallback validates candidates through the navigation grid and local playfield / gate probe
- outside centers, enemies normally keep their current direction, but a precise gate probe can force an immediate reversal
- enemy local movement probes and gate-reversal probes use separate reverse-engineered directional offsets
- enemies use a navigation grid generated from the static maze and current rotating-gate states
- enemies can receive temporary BFS chase guidance toward the player, including chase timers armed while waiting in the lair
- enemy chase activation uses a round-robin selector and the reverse-engineered level/pattern ROM tables
- enemies collide with the player using a strict <9 pixels window on both axes
- touching an enemy starts the player death sequence
- enemy views are hidden immediately when the player dies from an enemy
- after player death, the player respawns at PlayerStartCell when lives remain
- after player death, active enemies are cleared and one waiting enemy is restored in the lair
- after player death, the maze-border timer is reset
- after player death, consumed collectibles remain consumed and rotating gate states are preserved
- enemies can be killed by skulls and return to the lair
- bonus vegetables can appear in the central area
- collecting a bonus vegetable awards the current level vegetable bonus score
- collecting a bonus vegetable pauses the game for 33 ticks, then freezes enemy movement temporarily
- frozen enemies remain fatal on contact
- enemy movement and timing are checked by automated tests against MAME recordings of levels 1 to 6
- enemy visuals use the reverse-engineered arcade sprite/attribute selection rules, including four different enemy types per level from level 9 onward
- all flowers, hearts and letters are now required for normal level clear
- skulls do not block level clear
- completing a board starts the next-level transition
- the transition screen displays the next PART number, vegetable bonus, skull preview, letter preview, heart preview, and GOOD LUCK line
- the transition screen uses Press Start 2P for its text labels while leaving collectible / vegetable sprites unchanged
- the transition screen preserves the visible purple maze frame and HUD instead of covering the whole viewport
- the transition-screen collectible preview uses the same cached spawn plan that the next level rebuild consumes
- F1 can be used as a debug shortcut to test the normal next-level transition
- F2 can be used as a debug shortcut to test yellow EXTRA completion, extra-life award, and EXTRA reset
- F3 can be used as a debug shortcut to test red SPECIAL completion, three-life award, and SPECIAL reset
- F12 can be used as a debug shortcut to save screenshots
- player death uses the red shrink, ghost apparition, and ghost zigzag sequence
- the player respawns at PlayerStartCell when lives remain
- a GAME OVER overlay appears when no lives remain and Main returns to the title screen after the arcade-style delay

## 21. What Is Not Implemented Yet

The following systems are still not implemented yet:

- full arcade screen-flow architecture beyond the current title / gameplay / game-over loop
- high score screen flow
- persistent session state / GameSession
- high-score persistence
- immediate separate next-level transition when SPECIAL or EXTRA is completed
- credits / coin / arcade-style free-play handling
- top score display
- automated player-movement regression tests

## 22. Current Limitations

The movement, gate, collectible, scoring, HUD, death-sequence, bonus-vegetable, and enemy systems are functional enough to continue development from this point.
The enemy system now implements several validated arcade timing and movement mechanisms, while still avoiding a claim of complete hardware-level equivalence.

Current limitations include:
- level transition is implemented as a Level-owned prototype state rather than a future GameplayScreen / GameSession flow
- the PART screen is implemented with high-level Godot UI controls rather than original tile / color RAM rendering
- score, lives, multiplier, and word progress are still owned by Level rather than a future GameSession
- HUD is functional but still scene-local rather than part of a full screen-flow architecture
- the HUD-to-maze life-entry animation is high-level Sprite2D/UI rendering rather than original VRAM / color RAM reproduction
- pickup popup uses Label-based temporary text, not original tile-based popup graphics
- SPECIAL completion uses a web-remake reward of three extra lives instead of arcade credits/free games
- SPECIAL / EXTRA completion does not yet trigger its own immediate stage transition; EXTRA currently awards one life and resets EXTRA progress, while SPECIAL awards three lives and resets SPECIAL progress
- game over has a visible overlay and return-to-title flow, but not the full original arcade screen flow
- exact low-level tile / color RAM behavior is not reproduced literally
- enemy base preference cadence now uses B9=0xB3 and odd/even thresholds 0x90/0x24, but the pseudo-random branch still approximates the Z80 R register
- enemy center decisions follow the validated preferred -> current -> fallback order; the rejected mask remains local to one decision call rather than persisting across multiple sub-steps of one enemy frame
- precise outside-center rotating-gate reversal probes are implemented, but the remake maps them through semantic gate state rather than reproducing every original local tile code literally
- enemy release from and return to the lair are simplified and do not reproduce every visual / state transition from the arcade
- chase activation and duration now use the extracted ROM tables; the alternative difficulty-table label mapping remains configurable rather than hard-wired to an unverified UI label
- enemy speed now uses the extracted level/time tables and a global fractional accumulator; resetting its fractional phase on each life is a documented approximation
- vegetable freeze and pause durations match MAME recordings, but central-area state transitions and the display during the pause may need more traces

## 23. Current Development Priority

A reasonable current priority is now:

1) keep the current enemy fidelity pass as a stable checkpoint and avoid unrelated movement refactors
2) run the regression tests (`regression_tests.md`) after any change to enemy behavior, and extend them when new recordings are available
3) keep the current movement, gate, scoring, collectible, HUD, lives, death and level-transition systems stable
4) refine enemy lair visuals, Z80-style pseudo-random behavior or difficulty-table mapping only if new evidence or a visible gameplay problem justifies the work
5) continue the remaining screen-flow, high-score and session-state work independently from low-level enemy tuning
