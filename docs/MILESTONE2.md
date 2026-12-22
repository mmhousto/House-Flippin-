# Milestone 2: front end, saving, input and Uptown

The game now has a title screen, menus, save files, settings and per-device button names. It also has a second district, Uptown, with every building from the Studio to the Mansion, and a camera that pulls back as the player grows.

## Uptown: Studio to Mansion

Run **House Flippin > Build Districts (Uptown, Downtown, City Center)** (formerly Build Uptown) with GameScene open, then save the scene. Run it again any time to rebuild.

What the tool does:
- Saves ten Flippable building prefabs to `Assets/Prefabs/Buildings`. Each has one box collider, a reach trigger and an explosion pivot.
- Places them as a new district on the side of the neighborhood with the most free ground, along a new road with flippable props:
  - Homes on the far side of the road.
  - Main Street and the Mansion on the near side.
- Extends the ground with a grass-covered slab if the district doesn't fit on the plane.
- Adds five stages before the finale, each with a spawn point and a camera that scales with the player.

| Stage | Buildings | Weight (kg) | Lowest level that can flip it |
|---|---|---|---|
| Moving In | Studio (flip 2) | 96 | 5 |
| Night Out | Bar, Coffee Shop | 144, 200 | 5–6 |
| Moving Up | Single Family (flip 2) | 288 | 6 |
| Corner Shops | Corner Store, Diner | 400, 576 | 7 |
| Room to Grow | Duplex, 2 Story, Gas Station | 700, 900, 1152 | 8 |

(Milestone 3 reordered every building by size; see MILESTONE3.md for the full list.)

- **Balance:** every stage clear gives at least one level, so the player always reaches a stage heavy enough to flip its buildings. Extra XP from props makes the flips come sooner. A unit test checks this rule.
- **Launch force:** flip force grows by a fixed step per level, but weight doubles. Each building's `Flippable.launchScale` is set so its first flip gets the same push per kilogram as a suburban house at level 3, which is the flip that felt good in playtests.
- **Tuning:** weights, sizes, models and stages are in `Assets/Scripts/Core/BuildingCatalog.cs`. Rebuild Uptown after changing them.
- **Camera:** `ScaledFollowCamera` follows the player from a fixed direction and moves back 4.5 m for every meter of player height. You can tune the distance, angle and smoothing on each Uptown stage camera.

## What's in

- **Title screen:** "Press any button" opens the main menu.
- **Main menu:**
  - **Continue** starts from the furthest stage you reached, at the size, XP and position you had when that stage began.
  - **New Game** asks first if a save exists. Best times and stats are kept.
  - **Level Select:** stages you haven't reached are locked. (Replaced in Milestone 3 by Story Mode and Time Attack.)
  - **Options**, **Stats**, **Quit**.
- **Pause menu:** open it with Esc or Start while a stage is running, or from the Time Up card. It has Resume, Restart Stage (from that stage's checkpoint), Options, Main Menu and Quit.
- **Options:**
  - Master, music and effects volume.
  - Screen shake on/off. FlipJuice checks this setting.
  - Brightness, from one stop darker to one stop brighter, applied as post-exposure. Post-processing is on for the Main Camera.
  - Fullscreen, on desktop builds.
  - **Controls:** rebind Flip, Jump and Sprint, separately for keyboard/mouse and controller. Pick a control, then press the new key or button. Esc (or Start) cancels.
    - A key already used by another action in the same scheme is refused, and so are Esc and Start, which open the menus.
    - **Reset to defaults** undoes every change.
    - The flip prompt follows your rebinding.
  - Saved when you leave the screen. Rebinds save straight away.
- **Saving:**
  - Files: `save.json` and `settings.json` in `Application.persistentDataPath`.
  - A checkpoint is written at the start of each stage. Best times and total XP are saved at each stage clear, and the save is also written on quit.
- **Button names:** prompts follow the device you're using: Keyboard, Xbox, PlayStation, Switch, or a generic gamepad.
  - Covers the flip prompt, menu footers, and the Time Up and finale cards.
  - Flip is now also on both shoulder buttons, as in the GDD.
- **Music:** drop a looping clip on `GameManager > Music`. Its volume follows the settings.
- **Editor shortcut:** tick `GameManager > Skip Menus In Editor` to start playing straight away.

## Look (post-processing)

The project's default volume profile (`Assets/DefaultVolumeProfile.asset`, used by every camera) now has:

| Effect | Setting |
|---|---|
| Tonemapping | ACES |
| Color Adjustments | Post-exposure +0.3, contrast +10, saturation +15 |
| Bloom | Threshold 1, intensity 0.35, scatter 0.65 |
| Vignette | Intensity 0.18, smoothness 0.4 |
| White Balance | Temperature +4 |

- ACES darkens midtones a little, so the +0.3 exposure brings them back up. The Brightness option adds to that base exposure rather than replacing it.
- To tune the look, edit the profile under Project Settings > Graphics > URP > Default Volume Profile. To give one area its own look, add a local Volume there.

## How it works

- Menus pick where to go next (`GameFlow`) and reload the scene, so every house and prop resets. On load, `GameManager` reads `GameFlow.NextEntry` and shows the title, the main menu, or starts a stage.
- Serialization lives in Core (`MiniJson`, `SaveData`, `SaveCodec`) and has unit tests in `Assets/Tests/EditMode/SaveTests.cs`.
- `FrontEnd` builds its UI in code, like the HUD. It works with mouse, keyboard and gamepad through uGUI navigation and the Input System UI module.

## Save file safety

- Rebinds are saved in `bindings.json`. The file is checked before the Input System reads it:
  - Only button paths on the keyboard, mouse or gamepad are allowed, with no interactions or processors, and there's a cap on size and entries (`BindingOverrides.IsSafe`).
  - A file that fails the check is copied aside as `bindings.json.corrupt`, and the default controls are used.

- Only fixed file names inside `persistentDataPath` are read or written. No path ever comes from the save itself.
- A file over 1 MB, deeper than 16 levels, or malformed in any way is not loaded. It is copied aside as `*.corrupt` and a fresh save is started.
- Every number read is clamped to a sane range: stage indexes, levels, XP, times and positions.
- Writes go to a temp file first and then replace the old file, so a crash mid-save doesn't leave a half-written save.

## To test in the editor

1. In Options, try Brightness, then rebind Flip on the keyboard and on a controller. Check that the prompt shows the new button, and that it's still bound after a restart.
2. Run Build Districts, save, then play through to the Mansion. Watch how the big flips feel and how the camera frames them, and tune `launchScale` or the camera if needed.
3. Play from the title. Check that mouse, keyboard and gamepad all reach every menu.
4. Clear stage 1, quit to the main menu and Continue. You should be back at stage 2 at the same size.
5. Let the timer run out, then open the menu and choose Restart Stage.
6. Turn off screen shake and lower the effects volume, then flip a house.
7. Delete `save.json` (on Windows it's under `%USERPROFILE%/AppData/LocalLow/<company>/<product>`) and check that a fresh game starts.
