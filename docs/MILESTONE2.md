# Milestone 2: front end, saving and input (first slice)

The game now has a title screen, menus, save files, settings and per-device button names. The houses up to Mansion and the camera that scales with the player are the next part of Milestone 2.

## What's in

- **Title screen:** "Press any button" opens the main menu.
- **Main menu:**
  - **Continue** starts from the furthest stage you reached, at the size, XP and position you had when that stage began.
  - **New Game** asks first if a save exists. Best times and stats are kept.
  - **Level Select:** stages you haven't reached are locked.
  - **Options**, **Stats**, **Quit**.
- **Pause menu:** open it with Esc or Start while a stage is running, or from the Time Up card. It has Resume, Restart Stage (from that stage's checkpoint), Options, Main Menu and Quit.
- **Options:**
  - Master, music and effects volume.
  - Screen shake on/off. FlipJuice checks this setting.
  - Fullscreen, on desktop builds.
  - Saved when you leave the screen.
- **Saving:**
  - Files: `save.json` and `settings.json` in `Application.persistentDataPath`.
  - A checkpoint is written at the start of each stage. Best times and total XP are saved at each stage clear, and the save is also written on quit.
- **Button names:** prompts follow the device you're using: Keyboard, Xbox, PlayStation, Switch, or a generic gamepad.
  - Covers the flip prompt, menu footers, and the Time Up and finale cards.
  - Flip is now also on both shoulder buttons, as in the GDD.
- **Music:** drop a looping clip on `GameManager > Music`. Its volume follows the settings.
- **Editor shortcut:** tick `GameManager > Skip Menus In Editor` to start playing straight away.

## How it works

- Menus pick where to go next (`GameFlow`) and reload the scene, so every house and prop resets. On load, `GameManager` reads `GameFlow.NextEntry` and shows the title, the main menu, or starts a stage.
- Serialization lives in Core (`MiniJson`, `SaveData`, `SaveCodec`) and has unit tests in `Assets/Tests/EditMode/SaveTests.cs`.
- `FrontEnd` builds its UI in code, like the HUD. It works with mouse, keyboard and gamepad through uGUI navigation and the Input System UI module.

## Save file safety

- Only fixed file names inside `persistentDataPath` are read or written. No path ever comes from the save itself.
- A file over 1 MB, deeper than 16 levels, or malformed in any way is not loaded. It is copied aside as `*.corrupt` and a fresh save is started.
- Every number read is clamped to a sane range: stage indexes, levels, XP, times and positions.
- Writes go to a temp file first and then replace the old file, so a crash mid-save doesn't leave a half-written save.

## To test in the editor

1. Play from the title. Check that mouse, keyboard and gamepad all reach every menu.
2. Clear stage 1, quit to the main menu and Continue. You should be back at stage 2 at the same size.
3. Let the timer run out, then open the menu and choose Restart Stage.
4. Turn off screen shake and lower the effects volume, then flip a house.
5. Delete `save.json` (on Windows it's under `%USERPROFILE%/AppData/LocalLow/<company>/<product>`) and check that a fresh game starts.
