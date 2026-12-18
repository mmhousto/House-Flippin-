# Milestone 3: Beta (in progress)

## Done so far

### Release builds
- Pushing a `vX.Y.Z` tag builds Windows and Linux players in CI and attaches them to a GitHub pre-release.
- See [CI.md](CI.md#release-builds). It needs the Unity license secrets, and a GameCI image for the editor version.

### Districts: all 24 houses (made-up content, swap freely)
The GDD doesn't list the houses past the Mansion, so these are placeholders built from SimplePoly City models. Everything lives in `Assets/Scripts/Core/BuildingCatalog.cs`; change names, weights or models there and rebuild.

| District | Houses | Stages |
|---|---|---|
| Neighborhood | 0–4 (hand built) | 1–4 |
| Uptown | 5 Studio … 14 Mansion | Uptown 1–5 |
| Downtown | 15 Gas Station, 16 Diner, 17 Bookstore, 18 Department Store, 19 Factory | "Gas & Grub", "Shopping Spree", "Factory Floor" |
| City Center | 20 Office Tower, 21 High Rise, 22 Stadium, 23 SkyScraper | "Office Hours", "Game Day", "Top of the World" |

- **Build them:** open GameScene and run **House Flippin > Build Districts (Uptown, Downtown, City Center)**, then save the scene. It replaces the old Build Uptown command and rebuilds Uptown too. Each district goes on the side of the town with the most free ground, with the ground extended if needed.
- **Growth:** from level 7, the player grows ×1.2 a level instead of ×1.5, so they're about 20–50 m tall at the SkyScraper instead of hundreds of metres. Flip force and mass are unchanged.
- **Achievements:** Industrial Revolution (Factory), Home Field Disadvantage (Stadium; hidden) and Top of the World (SkyScraper).

### Character select (made-up characters)
- Five characters in `Assets/Scripts/Core/CharacterCatalog.cs`: **Flip** (the default), **Dottie Deed**, **Big Brick**, **Minty Fresh** and **Nova Lot**. Each has a name, a one-line blurb and a body, arms and legs colour. They're purely cosmetic.
- **How they look:** `PlayerLook` tints the Starter Assets robot with a MaterialPropertyBlock, so the shared materials aren't changed. It's added to the player at runtime by GameManager.
- **Where to pick:** New Game now opens "Pick your flipper" before starting, and the main menu has a Character button. The choice is saved in settings, so it survives New Game. The selected character is labelled "SELECTED", not only by colour.
- **Security:** only an ID from the catalog is ever read from or written to the settings file. Anything else falls back to Flip.
- **Real models later:** keep the IDs and swap the model in `PlayerLook`. See the asset list below.

### Free assets that fit the low-poly style
I can't download from the Asset Store here (it needs your Unity account). Check each license and the Unity version before importing.

| Need | Asset | Notes |
|---|---|---|
| Buildings (best match) | [SimplePoly Town Pack](https://assetstore.unity.com/packages/3d/environments/simplepoly-town-pack-62400) | Free, same author and style as SimplePoly City |
| Buildings | [Free Low Poly Simple Urban City](https://assetstore.unity.com/packages/3d/environments/urban/free-low-poly-simple-urban-city-3d-asset-pack-239474) | Free |
| Buildings | [Low Poly City Asset Pack](https://assetstore.unity.com/packages/3d/environments/urban/low-poly-city-asset-pack-306443) | Free |
| Buildings (paid, cheap) | [SimplePoly Buildings](https://assetstore.unity.com/packages/3d/environments/simplepoly-buildings-low-poly-assets-62637), [Downtown Skyscrapers](https://assetstore.unity.com/packages/3d/environments/industrial/downtown-skyscrapers-136673), [Skyscraper City Pack](https://assetstore.unity.com/packages/3d/environments/urban/skyscraper-city-pack-85222) | For more City Center variety |
| Characters | [Character Pack - Lowpoly FREE](https://assetstore.unity.com/packages/3d/characters/humanoids/character-pack-lowpoly-free-221766) | 2 rigged humanoids |
| Characters | [Squared Characters - Free Sample](https://assetstore.unity.com/packages/3d/characters/squared-characters-free-sample-192216) | 1 rigged character, Mixamo-ready |
| Characters | [Low Poly Character Pack](https://assetstore.unity.com/packages/3d/characters/humanoids/low-poly-character-pack-357288) | Listed as free; check what's inside |
| Pets or a mascot | [Animals FREE](https://assetstore.unity.com/packages/3d/characters/animals/animals-free-260727) | Rigged and animated |

A humanoid character needs its rig set to Humanoid so it can use the Starter Assets animator. There is no SimplePoly characters pack, so pick whichever pack's colours sit best next to the city.

### Achievements
- 13 achievements, defined in `Assets/Scripts/Core/Achievements.cs` and covered by unit tests:
  - Do a Flip!, Serial Flipper (100 flips), Flip Tycoon (1,000 flips)
  - Growth Spurt (Lv 5), Big Deal (Lv 10)
  - Chain Reaction (a 5-flip combo), In a Hurry (clear a stage with half its time left)
  - Block Party (clear the whole block), Lifestyles of the Flipped (flip the Mansion; hidden)
  - Industrial Revolution (flip the Factory), Home Field Disadvantage (flip the Stadium; hidden), Top of the World (flip the SkyScraper)
  - Neighborhood Flipped (finish the game)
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
- **Replace the made-up content** with the GDD's houses, areas and characters when they're written. Only the catalogs need to change.
- **Character models:** import a pack from the list above and swap it in for the tinted robot.
- **Balance Downtown and City Center:** the weights and timers are a first guess. Play them through and tune them in `BuildingCatalog`.
- **Accessibility, the rest:**
  - Subtitles: the only voice line ("DO A FLIP!") already shows on screen as text. Its clip currently plays at volume 0.
  - A full colour-blind pass on prompts in the editor. The new screens never use colour alone to show state.
- **Performance:** profile on a low-end PC or Steam Deck, especially Uptown's big flips with post-processing on.
- **Wider playtest:** Steam Playtest or a closed beta.

## To test in the editor
1. Run Build Districts, save, and play from Uptown to the SkyScraper. Check that the three districts don't overlap, the cameras frame the Stadium and SkyScraper, and each stage can be cleared in time.
2. Start a New Game: the character screen should come first. Pick each character and check the robot's colours change behind the menu.
3. Flip something and check that "Achievement unlocked: Do a Flip!" appears. Then quit to the menu and check the Achievements screen.
4. Turn Hold to flip on. A tap shouldn't flip; holding for about half a second should. The prompt should say "Hold".
5. Turn Screen flashes off and flip a house: there should be no white flash.
