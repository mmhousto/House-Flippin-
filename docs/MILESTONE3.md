# Milestone 3: Beta (in progress)

## Done so far

### Release builds
- Pushing a `vX.Y.Z` tag builds Windows and Linux players in CI and attaches them to a GitHub pre-release.
- See [CI.md](CI.md#release-builds). It needs the Unity license secrets, and a GameCI image for the editor version.

### Achievements
- 10 achievements, defined in `Assets/Scripts/Core/Achievements.cs` and covered by unit tests:
  - Do a Flip!, Serial Flipper (100 flips), Flip Tycoon (1,000 flips)
  - Growth Spurt (Lv 5), Big Deal (Lv 10)
  - Chain Reaction (a 5-flip combo), In a Hurry (clear a stage with half its time left)
  - Block Party (clear the whole block), Lifestyles of the Flipped (flip the Mansion; hidden), Neighborhood Flipped (finish the game)
- **How they're tracked:** they're worked out from lifetime stats in the save (total flips, best combo, highest level, houses ever flipped and so on), so an achievement can't be missed.
  - Earned ones are saved and kept through New Game.
  - An unlock shows a message on the HUD.
  - The main menu has an **Achievements** screen. Hidden ones show as "???" until earned.
- **Save safety:** only known achievement IDs are read back from `save.json`, and the new stats are clamped like the rest of the save.

### Steam hook (not active yet)
`Assets/Scripts/Steam/SteamAchievements.cs` sends unlocks to Steam. It's compiled only with the `HOUSEFLIPPIN_STEAM` scripting define, so nothing changes until you set Steam up:
1. Get a Steam App ID, and create the achievements in Steamworks with the same API names as the IDs (`FIRST_FLIP`, `FLIPS_100`...).
2. Add [Steamworks.NET](https://steamworks.github.io/) and its `SteamManager` script to the project, with your App ID.
3. Add `HOUSEFLIPPIN_STEAM` under Project Settings > Player > Scripting Define Symbols.
4. On launch, achievements earned offline are sent again.

This code has not been compiled against Steamworks.NET here.

### Accessibility
Options now has an **Accessibility** screen:
- **Screen shake** (moved here from Options).
- **Screen flashes:** turns off the white flash on big flips, for players sensitive to flashing.
- **Hold to flip:** the flip button must be held for 0.4 s, so a stray press doesn't launch anything. The prompt changes to "Hold … to FLIP!".

Controls can be rebound under Options > Controls (Milestone 2).

## Still to do
- **All 24 houses up to the SkyScraper across 2–3 areas.** This needs the GDD's house list and area themes. Uptown covers houses 5–14; `BuildingCatalog` and the Uptown builder extend to more tiers and districts.
- **Character select:** needs the GDD's characters (two to four).
- **Accessibility, the rest:**
  - Subtitles: the only voice line ("DO A FLIP!") already shows on screen as text. Its clip currently plays at volume 0.
  - A full colour-blind pass on prompts in the editor. The new screens never use colour alone to show state.
- **Performance:** profile on a low-end PC or Steam Deck, especially Uptown's big flips with post-processing on.
- **Wider playtest:** Steam Playtest or a closed beta.

## To test in the editor
1. Flip something and check that "Achievement unlocked: Do a Flip!" appears. Then quit to the menu and check the Achievements screen.
2. Turn Hold to flip on. A tap shouldn't flip; holding for about half a second should. The prompt should say "Hold".
3. Turn Screen flashes off and flip a house: there should be no white flash.
