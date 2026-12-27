# House Flippin' Roadmap

From the current prototype to a fun prototype, then 1.0 and release.
This plan is based on the Game Design Document (GDD) and the prototype on the `Chad` branch (Unity 6000.7.1f1, URP).

## Where the prototype is today

**What works**
- A third-person player (Starter Assets controller) walks up to a house and presses **E** or the gamepad button to flip it.
- The flip uses an explosion force. The player then grows: ×1.5 scale, ×2 mass, and more speed, jump and flip force.
- Houses unlock in a chain: Barbie house (0), Backyard toy house (1), Shed (2), Tree house (3), then six suburban houses (4).
- Five Cinemachine "still shot" cameras switch as the player moves up a level.
- A context-sensitive "Press E / X to FLIP!" prompt.

**What's missing compared with the GDD**
- No timer or lose condition ("run out of time before the house is flipped").
- No title screen, pause menu, options, save/load, stats or character select.
- No audio: no chaos sounds and no "Do a Flip!" voice line.
- No objects flying around inside the houses.
- Only one scene. Levels after the suburbs don't exist yet.

**Technical debt**
- ~~Level progression is hard-coded by object name and count.~~ Fixed in Milestone 1: levels are data (`LevelStage`).
- ~~The growth animation's speed depends on frame rate.~~ Fixed in Milestone 1.
- ~~`CanFlip.Flip` ends with `StopAllCoroutines()`.~~ Fixed in Milestone 1.
- ~~No "too heavy!" feedback.~~ Fixed in Milestone 1.
- `ContextSensitiveButton` shows "X" for every gamepad. The GDD maps flip to the shoulder buttons, and PlayStation, Xbox and Switch all label their buttons differently.
- Two building art styles are in the project: the Suburban Structure Kit and the new SimplePoly City pack. Pick one look; see "Art direction" below.

**Done on `Chad` (Milestone 0)**
- Core rules (house unlocking, flip eligibility, growth numbers) moved into `Assets/Scripts/Core`, a UnityEngine-free assembly with 25 unit tests.
- PR checks: core tests and a Unity project check run on every pull request into `main`. A full Unity Test Runner job is ready to switch on once a license is added. See [CI.md](CI.md).
- Crash guards: a null rigidbody or missing `Flippable` in the flip trigger, and `NextLevel` going past the last camera, no longer throw exceptions.

---

## Milestone 1: Fun prototype

**Status:** built on `Chad`. Needs the one-time scene setup and a first look in the editor. See [MILESTONE1.md](MILESTONE1.md).

**Goal:** answer one question: *is flipping a house satisfying enough to want to flip the next one?* Polish the first five levels (Barbie house through the suburbs) rather than adding more.

### 1. Make the flip feel great (highest priority)
- [x] Anticipation: a short wind-up animation and slow motion (about 0.2 s at `Time.timeScale` 0.3) as the house leaves the ground.
- [x] Impact: camera shake (Cinemachine Impulse), dust and debris particles, a screen flash, and a hit-stop on landing.
- [x] Chaos inside (placeholder shapes until real furniture is added): furniture and props inside each house as rigidbodies that wake up on the flip and tumble out. This is the GDD's "objects flying around".
- [x] Audio (placeholder sounds; the voice line needs a recording): a whoosh, a crash, props clattering, and the "Do a Flip!" voice line. Randomise the pitch.
- [x] Growth moment: a squash-and-stretch on the player, a size-up sound, and a short camera pull-back so the new size reads clearly.
- [x] Fix the frame-rate-dependent grow easing (see technical debt).

### 2. Core loop and rules
- [x] Data-driven levels: `LevelStage` scene components (camera, spawn point, goal houses, time limit, flips needed) replace the name and count checks. The rules are in `HouseFlippin.Core` with tests. Components rather than ScriptableObjects, because each level points at scene cameras.
- [x] Level timer and lose state (from the GDD), with a retry option.
- [x] "Too heavy!" feedback: the prompt changes, plus a bonk and a hint.
- [x] Stage-clear card. ~~1–3 star rating~~ replaced by Hole.io-style XP and player levels: every flip earns XP, a full bar levels you up and you grow; clearing a stage always levels you up (see [MILESTONE1.md](MILESTONE1.md)).
- [x] Flip cooldown per object, so one object can't be spammed (it can be flipped again after the cooldown).
- [x] Simple Poly City neighborhood: neighbor houses, fences, streets and flippable street props (cars, lights, bins, trees...).
- [x] Restart level, and return the player to the level start if they fall off.

### 2b. Rooms in the starting house (added at your request)
- [x] Walk between the rooms of the starting house. Doorways were being filled in by convex colliders.
- [x] Each room has its own still-shot camera, which cuts in when you enter.
- [x] Movement stays steady through camera cuts.
- [x] Doors swing open as you approach.

### 3. Playtest
- [ ] Five or more people play the first five levels with no explanation. Watch them, and log time per level, failed flip attempts and restarts.
- [ ] **Exit criteria:** most testers flip a house within 30 seconds without help, and most want to keep going after level 5.

---

## Milestone 2: Alpha (content complete for the first city)

- [x] **Houses up to Mansion:** built by House Flippin > Build Uptown (see [MILESTONE2.md](MILESTONE2.md)). Originally planned as: Studio, Single Family, Duplex, 2 Story, Apartment, Big Home, Corner Store, Coffee Shop, Bar, Mansion. SimplePoly City already has `Building_House_01–04`, `Building_Residential`, `Building_Coffee Shop`, `Building_Bar`, `Building_Super Market` and the `Building Sky` prefabs.
- [x] Turn every building into a `Flippable` prefab with one box collider, not `EnableConvex` on detailed meshes. This keeps physics fast as buildings get bigger. They're saved as prefabs that nest the pack model (`Assets/Prefabs/Buildings`), not prefab variants.
- [x] Camera framing that scales with the player's size (`ScaledFollowCamera`, used by the Uptown stages; stages 1–4 keep their still shots).
- [x] **Front end:** title screen ("press any button"), main menu (Play / Player / Store / Options / Credits / Quit, Quit hidden on mobile; Play has Story Mode and Time Attack, Player has Character, Stats, Achievements and Leaderboards), Credits and pause menu.
- [x] **Options:** master, music and SFX volume, brightness, screen shake, fullscreen and control rebinding (see [MILESTONE2.md](MILESTONE2.md)). The other accessibility items are in Milestone 3.
- [x] **Save and load:** progress, best times, player level and XP, written as JSON to `Application.persistentDataPath`. Keep serialization in Core so it can be tested.
- [x] **Input:** proper button glyphs per device (Keyboard, Xbox, PlayStation, Switch) and the GDD layout (shoulder buttons to flip).
- [x] **Music and sound:** "Friendly Town" on the menus and "Adventure Game Loop" in play (Cyberwave-Orchestra), and Universfield's cartoon sound effects and menu click, all from Pixabay and credited.

## Milestone 3: Beta (all content, feature complete)

- [x] **All 24 houses**, smallest to biggest (Studio up to the SkyScraper), across Uptown, Downtown and City Center (made-up for now; built by House Flippin > Build Districts, see [MILESTONE3.md](MILESTONE3.md)). Still needs balancing in play.
- [x] **A town to explore**: every building two or three times, two roads a district with cross streets (more than one way through each stage), shape-fitted colliders, and an island shore as the map edge (no invisible walls).
- [x] Character select: 23 fed-up kids from the imported packs (Niko, Koko and Pink Niko free, 10 unlocked by achievements, 5 store-only, and the 5 Kung Fu kids sold alone or as a pack), shown one at a time with a 3D preview. Pick a pet from Animals FREE on its own screen in the same style. Run House Flippin > Set Up Characters and Pets once.
- [x] In-game store on iOS (Unity IAP 5, Store screen, Restore Purchases). Products are in App Store Connect; still to test with a Sandbox account.
- [x] Leaderboards (Steam and Game Center) with an in-game screen. Still needs the boards created in App Store Connect and Steamworks ([STORES.md](STORES.md)).
- [x] Touch controls, safe areas and controller-friendly menus for iOS.
- [x] All streets connected into one road network and paved with the pack's road pieces; the whole island filled with streets, bonus buildings and trees.
- [x] Objective checklist and an arrow to the nearest goal you can flip (from level 5).
- [x] Save migration: saves from before the level reorder load safely (version 2).
- [x] Stats screen: total flips, best times, highest level and total XP (pulled into Milestone 2).
- [x] Achievements: the 15 achievements, the screen and the save, sent to Game Center on iOS. (Steam: below.)
- [ ] **Accessibility:** hold to flip, screen-flash and screen-shake toggles and rebinding are done. Still to do: an editor pass on colour-blind-safe prompts (the only voice line is already shown as on-screen text).
- [ ] **Performance:** a steady 60 fps on an older iPhone and a low-end PC. Profile physics when large houses break apart.
- [x] **Replayability:** stars per story stage (and a Stages screen to replay them), twists unlocked by stars (Low Gravity, Speedy, Bouncy, Mega Flips, Giant), Frenzy (start at Level 4, buildings come back) and a Daily Challenge with a streak and a daily leaderboard. Still to balance in play.
- [x] **Online Frenzy** (v0.3): up to 4 players on Unity Multiplayer Services (Sessions over Relay) and Netcode for GameObjects, with the host deciding scores. Quick Match, Host with a code, Join with a code, a live leaderboard during the match and final standings. See [NETWORKING.md](NETWORKING.md). Still to do: turn on Relay and Lobby in the Unity Cloud dashboard, test in Multiplayer Play Mode, and update the privacy answers.
- [x] **Online:** join mid-match, host migration (the match carries on with a new host), controller entry for join codes.
- [ ] **Online, later:** next round after a countdown, flip other players to stun them.
- [x] **Builds:** Windows and Linux build jobs in CI with GameCI `unity-builder`, attached to tagged releases (`.github/workflows/release.yml`).
- [ ] **Wider playtest:** a TestFlight beta.

## 1.0 Release (iOS and Steam)

- [ ] iOS: set the bundle ID, turn on Game Center and In-App Purchase, add the achievements, leaderboards and products in App Store Connect (Apple ID 1636753802, all listed in [STORES.md](STORES.md)), test with a Sandbox account, then TestFlight.
- [x] iOS: an iOS build job in CI (GameCI builds the Xcode project, kept as a workflow artifact). Signing and upload still need a Mac or Xcode Cloud.
- [ ] iOS: App Store listing, screenshots for each iPhone and iPad size, the age rating questionnaire, and the App Privacy answers. Online Frenzy collects a Unity player ID, gameplay content and coarse location, so it isn't "Data Not Collected". See [STORES.md](STORES.md#app-privacy-app-store-connect).
- [ ] A 30–60 s trailer built around the flip moment, for the App Store preview and social posts.

### Steam
See [STORES.md](STORES.md#steam) and [STEAM_STORE.md](STEAM_STORE.md):
- [x] Steam App ID (5982460) and Steamworks.NET (turns on the achievement, leaderboard and DLC code).
- [ ] Create the achievements and leaderboards in Steamworks, then test them with Steam running.
- [ ] Steam store page: capsule art featuring Niko and Koko (Capture Store Art makes it), screenshots, the trailer and tags, live as "Coming Soon" two to three months ahead.
- [ ] DLC for the store kids and the two packs as Steam bundles.
- [ ] Press kit and influencer keys.
- [ ] A privacy policy on mms-gaming.com. It's needed now: Online Frenzy collects data through Unity's services, and the App Store asks for one anyway. The draft is in [STORES.md](STORES.md#app-privacy-app-store-connect). There are no accounts, so the GDD's "Account Deletion" option still isn't needed. Deleting a Unity player ID is done on request.
- [ ] Release-candidate checklist: no errors in the Player log, save migration tested, a full playthrough on an older iPhone, and all CI checks green on `main`.
- [ ] Tag `v1.0.0` on `main`. CI builds and attaches the release.

### Legal and naming check before release
- **"Barbie"** is a registered Mattel trademark. Rename the first level, for example to "Dollhouse", in all shipped text and assets.
- **"MalWart"** is a parody of a real retailer's name. Consider a more distinct name to avoid store-review or legal friction.
- Check every third-party asset's license allows commercial use. `THIRD_PARTY_NOTICES.md` lists every pack; the ones marked _to confirm_ still need checking against where they came from.

## After 1.0

- Consoles (the GDD's target platforms). This needs developer program approval, dev kits and certification for each platform, so plan it as a separate project.
- New modes from the GDD: Table Flippin', Car Flippin', Planet Flippin' (Planets, then Sun, then Stars).
- Bear the dog, who follows you and helps flip things. The GDD lists this as out of scope for now.
- Mobile, using the on-screen controls already in the GDD control table and in Starter Assets.

---

## Art direction and free assets

**Recommendation:** make **SimplePoly City** the main style. It has flat colours, clean silhouettes and lots of buildings that match the house list. Restyle or phase out the Suburban Structure Kit so all levels share one look.

Free assets to look at. Check each license before importing. Most of these are CC0 or allow commercial use.

| Need | Source | Notes |
|---|---|---|
| Furniture and props to fly out of houses | Kenney "Furniture Kit"; Quaternius furniture packs | CC0, low poly, flat colour; fits SimplePoly |
| Extra buildings and roads | Kenney "City Kit (Suburban / Commercial / Roads)" | CC0; same flat-colour style |
| Characters for character select | Quaternius "Ultimate Animated Characters"; Kenney "Mini Characters"; Asset Store picks in [MILESTONE3.md](MILESTONE3.md) | CC0 or free; rig as Humanoid for the Starter Assets animator |
| Particles (dust, debris, stars) | Unity Asset Store "Cartoon FX Remaster Free" | Free Asset Store license |
| UI and button glyphs | Kenney "UI Pack" and "Input Prompts" | CC0; has Xbox, PlayStation, Switch and keyboard glyphs |
| Sound effects | Kenney "Impact Sounds", "Interface Sounds" | CC0 |
| Music | Kevin MacLeod (incompetech) | CC BY: credit needed |
| Fonts | Google Fonts, e.g. "Fredoka" or "Baloo 2" | SIL Open Font License |

I couldn't import these myself: the Asset Store needs your Unity account, and this environment can't reach kenney.nl. Add them through the Package Manager (My Assets) or by downloading the zip, then commit on a feature branch so the project check runs on the PR.
