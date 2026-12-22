# Milestone 1: Fun Prototype

What's in this milestone, how to set it up in the editor, and how to playtest it.
See [ROADMAP.md](ROADMAP.md) for the bigger plan.

## One-time setup (about 2 minutes)

1. Open the project in Unity and open `Assets/Scenes/GameScene.unity`.
2. Choose **House Flippin ▸ Set Up Milestone 1 Scene** from the menu bar. It:
   - creates five **levels** under `==== LEVELS ====`, with the names, goals and time limits below;
   - finds the **starting house** (the one the player spawns in) and makes a **camera room** for each room with a ceiling light, a **Whole House** zone for hallways and stairs, and a **Yard** zone inside the fence;
   - adds **AutoDoor** to the house's doors, so they swing open as you walk up;
   - adds **FlipJuice** to the player and creates the dust material in `Assets/Materials/VFX`.

   A summary window lists everything it did. All of it can be undone with Ctrl+Z.
3. **Check the rooms.** Select each object under `==== CAMERA ZONES ====`:
   - Drag the box handles in the Scene view so each box covers its room. Neighbouring boxes should overlap slightly in doorways.
   - **Look Through Camera** shows the room's shot. **Re-aim Camera** places it again. Or move the `CM Room …` child by hand.
   - **Fit Box To Walls** measures the room again from the box's center.
   - Missing a room? Frame it in the Scene view (select something inside it and press F), then choose **House Flippin ▸ Add Camera Room Here**.
4. Choose **House Flippin ▸ Build Simple Poly Neighborhood** (see [Simple Poly neighborhood](#simple-poly-neighborhood) below).
5. Save the scene and press Play.

The tool finds rooms by casting rays out from each ceiling light to the walls, floor and ceiling. It's a best guess, so expect to nudge a box or camera or two.

Without step 2 the game still runs, using the built-in levels and the original five cameras, but there are no room cameras.

## What's new

### Rooms and cameras
- Each room in the starting house has its own **still-shot camera**. The view **cuts** to it as you walk in.
- Overlapping zones pick the highest **priority**: Room 10, Whole House 5, Yard 0. Outside every zone you see the level's camera.
- Movement no longer flips around when the camera cuts. If you hold a direction through a doorway, you keep walking the same way until you let go or change direction. (`MovementFrame` in Core, used by `ThirdPersonController`.)
- **Interior doorways are open.** The house used to turn all its mesh colliders convex when the game started, which filled every doorway in. Now that only happens at the moment the house is flipped (`EnableConvex`).
- Doors swing open away from you (`AutoDoor`).
- The starting-house zones turn off after level 2 (each zone's **Max Level** setting), once you're too big to fit inside.

### Flip juice
- A **"DO A FLIP!"** shout on screen during the wind-up. Drop a recorded voice line into **FlipJuice ▸ Do A Flip Voice** to hear it too.
- **Slow motion** as the house leaves the ground, then a **camera shake**, a **screen flash** and a **dust burst**.
- **Furniture-sized props** fly out of the house. These are colorful placeholder shapes until real furniture models are added.
- **Landing impacts**: a crash sound, a brief freeze (hit-stop), more shake and dust when the house hits the ground.
- **Growth** has a springy overshoot and a "pop" sound. It's now based on time, so it plays the same at any frame rate.
- All sounds are placeholders made in code. Put real clips in the **FlipJuice** slots and they're used instead.

### Levels, timer, winning and losing
- Levels are scene objects (`LevelStage`). Edit the name, objective, goal house numbers, flips needed, time limit and camera in the Inspector.
- A **timer** counts down at the top of the screen. It turns red and ticks in the last 10 seconds.
- **Stage clear:** the player always **levels up**, and gets bonus XP for the time left (5 XP a second). The card shows the new level and the XP earned.
- **Time's up:** the game pauses. **R** (or **Y** on a gamepad) retries with a fresh timer; any flips you already made still count. **Backspace** (or **Select**) starts over.
- **Too heavy:** the prompt says "Too heavy! Reach Lv 4" (the level you need), and pressing flip gives a bonk and a hint.
- **Flip cooldown:** after a flip, that object can't be flipped again for 4 seconds (3 for street props). The prompt counts down "Ready in 3". Flipped objects can be flipped again after that.
- Fall off the world and you're put back at the level start.
- Finishing the last level shows your final level, total XP and total time. Press **R** or **Select** to play again.

### XP and levels (Hole.io style)
- **Every flip earns XP**, shown as "+40 XP" floating up from the object: 10 XP per unit of the object's mass.
- **Repeat flips** of the same object are worth half as much each time, so farming one object doesn't pay.
- **Combos:** flips within 4 seconds of each other chain. Each one adds ×0.5, up to ×3 ("COMBO x2").
- **The XP bar** (top right) fills up; when it's full you **level up**: "LEVEL UP!", the badge bounces and you **grow** (scale ×1.5, mass ×2, more flip force, faster, jumpier).
- Growth now comes from levelling up, not from each new house. Since mass doubles each level, so does the XP needed: 250 XP for Lv 2, 500 for Lv 3, and so on.
- **What you can flip** depends on mass: anything no heavier than you. You start at mass 9 (Lv 1): bins, cones, benches, bushes. Lv 2: street lights, bus stops, small trees. Lv 3: cars and houses. Lv 4: ambulances and trucks. Lv 5: buses.
- Houses still unlock in order: dollhouse ▸ playhouse and shed ▸ tree house ▸ neighbors.

### Simple Poly neighborhood
**House Flippin ▸ Build Simple Poly Neighborhood** swaps in the Simple Poly City pack:
- **The 5 neighbor houses** become Simple Poly houses, sized to the old footprints, with the same house number and mass. Their fences become Simple Poly fences with a gap facing the street.
- **A street in front of each row of houses**, with road tiles, sidewalks, street lights, parked cars, bins, hydrants, benches, bushes, trees, a bus stop and barriers at the ends.
- **Every street prop is flippable** for XP, gated by its mass (see above). Props get lighter effects than houses: no slow motion, shout or flying furniture.
- **Grass:** the ground plane is covered with Simple Poly grass tiles. The plane's own mesh is hidden, but its collider stays, so walking works the same.
- **Ground level** comes from the ground plane. Roads sit 4 cm above the grass and sidewalks 8 cm, so they don't flicker. An earlier version measured from the bottom of the house foundations, which put everything about 0.4 m underground.
- **Fences:** where two lots share a side, the fence is built once. Fences are as tall as the old ones (that height decides what the player can step over). The starting house gets the same fence, with a gate facing the street.
- **Tree house and shed:** they were single brown meshes. They are split into parts (`Assets/Models/TreeHouse`) and recolored in the pack's palette: green leaves, brown trunk, cream walls, red roof and a wooden ladder (`Assets/Materials/TreeHouse`). The shapes, colliders and physics are unchanged; the old mesh is only hidden. Change the colors in those materials.
- **Kept:** the starting house itself (Simple Poly houses have no interiors, and the rooms and room cameras need one), and the dollhouse and playhouse (the level goals).
- Old houses and fences are switched off and renamed "(replaced)", not deleted. Running the tool again tears down the last build (bringing back the old objects, the ground mesh and the brown tree house) and builds it fresh. Edit ▸ Undo takes it all back.
- The pack's 70 materials used a legacy built-in shader that shows pink in URP. They are now URP Lit with the same textures.
- The tool can't see the models, so it guesses: which way each Simple Poly house faces, how big the pack is (it scales the pack so a car is 4.6 m long) and where the streets go. Look it over, rotate any house that faces backwards (they're under `==== SIMPLE POLY CITY ==== ▸ Houses`), and move or delete props freely.

| # | Level | Goal | Time |
|---|---|---|---|
| 1 | Home Sweet Home | Flip the dollhouse (house 0) | 90 s |
| 2 | The Backyard | Flip the playhouse and the shed (houses 1 and 2) | 90 s |
| 3 | Over the Fence | Flip the tree house, then a neighbor's house (3, then 4) | 120 s |
| 4 | The Whole Block | Flip all six suburban houses (house 4 × 6) | 180 s |
| 5 | City Flipped! (was Neighborhood Flipped!) | Finale | – |

Same flow as the prototype, now written as data instead of special cases keyed on object names. The first level is called "dollhouse" on screen instead of "Barbie" (see the trademark note in the roadmap).

## Tuning knobs

| What | Where |
|---|---|
| Time limits, goals, level names | `==== LEVELS ====` ▸ each **LevelStage** |
| Slow-mo strength and length, shake, number of props, dust color, volume | Player ▸ **FlipJuice** |
| Wind-up time, growth duration | Player ▸ **CanFlip** |
| Growth amounts (scale ×1.5, mass ×2, …) | `Assets/Scripts/Core/GrowthTuning.cs` |
| XP per level, max level | `Assets/Scripts/Core/PlayerProgression.cs` (`LevelCurve.Default`) |
| XP per mass, repeat-flip penalty, time bonus, combo | `Assets/Scripts/Core/FlipScoring.cs` |
| Flip cooldown | each **Flippable** ▸ Flip Cooldown Seconds |
| Prop masses (what level can flip them) | each prop's **Rigidbody** ▸ Mass, or the tables in `SimplePolyNeighborhood.cs` |
| Room boxes, priorities, cut or blend, last level used | `==== CAMERA ZONES ====` ▸ each **CameraZone** |
| Blend times, doorway grace period | Game Manager ▸ **CameraDirector** (added on Play) |
| Result card timing, fall height | Game Manager ▸ **GameManager** |

## How this was checked

- **104 unit tests** for the rules: level flow, timer, XP and levels, flip scoring, combos, flip cooldown, flip counting, room choice, movement-after-cut, easing and the placeholder sounds. They run on every pull request.
- **Every script compiles** against Unity 6.6's real engine, editor, uGUI/TMP, Cinemachine 3 and Input System assemblies, in both editor and player-build mode, with no warnings in our code. The project uses 6.7.1; no 6.7 compiler image was available.
- **Not tested in the editor or in play.** Nobody has run the game yet: the room detection, camera shots, door swing direction, effect sizes and timing all need a first look in Unity.

## Playtest plan (exit criteria from the roadmap)

1. Five or more people play levels 1–5 with no explanation.
2. Note for each person: time per level, failed flip attempts ("too heavy" bonks), time-outs, and any moment they got lost or stuck between rooms.
3. **Pass if** most testers flip their first house within 30 seconds without help, and most want to keep going after level 5.
4. Tune the time limits and XP curve so a first-time player clears most stages with some time to spare, and levels up a few times between stages from street props.
