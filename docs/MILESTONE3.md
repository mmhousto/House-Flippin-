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
| Uptown | 5 Studio, 6 Bar, 7 Coffee Shop, 8 Single Family, 9 Corner Store, 10 Diner, 11 Duplex, 12 2 Story, 13 Gas Station | "Moving In", "Night Out", "Moving Up", "Corner Shops", "Room to Grow" |
| Downtown | 14 Apartment, 15 Bookstore, 16 Big Home, 17 Office Tower, 18 Mansion, 19 High Rise | "Going Up", "Living Large", "The Mansion", "Sky High" |
| City Center | 20 Department Store, 21 Factory, 22 Stadium, 23 SkyScraper | "Big Business", "Game Day", "Top of the World" |

- **Smallest first:** the buildings go in order of size (each one's bounding box at the width it's built, measured from the models and kept in `BuildingTier.Size`), so nothing smaller ever comes after something bigger. The weights still double every stage or two, so the balance rule holds. Bonus buildings weigh what a goal building their size would, and are built in the district where buildings that heavy are, so a smaller bonus building is never heavier than a bigger one. Tests check both. The districts are now in size order, not by kind: Uptown has the small homes and shops, Downtown the mid-size ones up to the Mansion and the High Rise, City Center the biggest. The last building is the SkyScraper, the biggest: it's built 40 m wide (the Bank Tower, the same model, is 24 m), so it's bigger than the Stadium just before it.
- **Neighborhood houses stay small:** Maple Grove's and Willow Creek's houses are kept a bit smaller than a Studio (some were bigger, at 13 m wide); the starting block's already were.
- **The Cottage is a studio:** it's the Studio's model in another colour, so it now counts toward the studio goal (house 5), weighs the same and unlocks with it.

- **Build them:** open GameScene and run **House Flippin > Build Districts (Uptown, Downtown, City Center)**, then save the scene. It replaces the old Build Uptown command and rebuilds Uptown too. Each district goes on the side of the town with the most free ground, with the ground extended if needed.
- **Two of everything:** every building is in its district two or three times (houses three, shops and landmarks two; `BuildingCatalog.CopiesOf`). Each district has two parallel roads with a row of buildings either side, joined by cross streets at both ends and through a gap in the middle of every row, so there are loops and more than one way round. A stage asks for a number of flips among its buildings and any copy counts (houses still unlock in order), so it can be cleared different ways. The checklist shows a line for each flip.
- **Three roads a district, and bonus buildings:** each district now has three parallel roads (six rows of buildings), with cross streets through all of them at both ends and in the middle. The goal buildings are spread over the roads, and every row is filled out with **bonus buildings** made from the Simple Poly models the stages don't use (cottages, a bakery, a pizza place, an auto shop, glass towers... `BuildingCatalog.Bonus`). They aren't goals: flip them for XP once you're heavy enough, like the street props. Their prefabs are `Flippable Bonus ...` in Assets/Prefabs/Buildings.
- **Two more neighborhoods, Maple Grove and Willow Creek:** Build Districts builds them first, next to the starting block. Each has two roads with 24 houses on fenced lots (gate to the street, front yard, backyard with a tree and bushes), street props and three cross streets. The houses are suburban houses (house 4), so any of them count toward The Whole Block.
- **One grass for the whole map:** the grass tiles are gone. Build Shore lays one grass surface over the whole island and one ground collider under it, so there are no gaps. The sea stops at the beach and never runs under the town.
- **A loop round the starting houses:** the starting block's two streets are joined at both ends into a loop, and Connect Roads branches off it to the neighborhoods and districts.
- **A coast road** runs right round the island just inside the beach, joined to the rest of the roads.
- **Streets everywhere, buildings by the streets:** after the coast road, every street carries straight on across the open ground until something is in the way, so the districts' and neighborhoods' streets run on and meet. New streets then go through any stretch that's still wide open, never closer than 44 m to a street beside them. Bonus buildings go only along streets, facing them, with a small lawn in front (lighter ones near the start, heavier further out). They're placed along every street at once, so if the limit of 420 is reached they're still spread over the whole map. Trees and then bushes are spread evenly over the ground that's left (250 flippable trees, the rest scenery). Fenced yards and the outer strip by the beach stay clear.
- **Road pieces:** each builder now only records where its streets run (a `RoadPath` on each street's `Road` object). One paving pass then joins every street up and lays the pack's own road pieces under `==== ROADS ====`: Road Intersection_01 where streets cross, Road T_Intersection_01 where one ends on another, Road Corner_01 where two end together (all with crosswalks), and Road Lane_01 between, all scaled to a 15 m street. The flat Road Tile and Road Concrete Tile pieces are no longer used (old streets laid with them are converted). Before paving, streets are tidied (`StreetPaving` in Core, with tests): pieces of the same street join up; a street on top of another becomes part of it; one running close beside another loses that stretch; an end that stops just short of a street (or pokes just past it) runs on to meet it; loose ends past the last junction are cut back; and streets that meet nothing go. If any streets are still on their own after that, short link roads join them to the rest. Street lights are put in last: on the sidewalk, alternating sides every 26 m, at least 14 m apart, never in a junction or another street's road, with the arm out over the road.
- **Two dollhouses:** level 1 (Home Sweet Home) now has two dollhouses in the starting house, and you have to flip both to clear it ("Flip both dollhouses!").
- **Studios first:** studios are their own level, Moving In (level 5): flip 2 studios (cottages count). Update District Levels brings a built scene's levels in line with the catalog without a rebuild when only the levels change; when buildings move between districts (as with the size order), run Build Districts.
- **Objective arrow:** from level 5 (Moving In) on, a yellow ring on the ground round the player has an arrow pointing at the nearest goal that hasn't been flipped yet and that you can flip now: never one still locked behind an earlier building (a two-story before you've flipped a duplex) or still too heavy. If none can be flipped yet, it hides. It follows the player as they grow, points at the next goal once one is flipped, hides the arrow when you're right next to the goal, and goes away while paused, between stages and in the finale. It works in Time Attack too, once the run reaches level 5. Change where it starts with the GameManager's "Objective Marker From Stage" (4 = level 5).
- **Flip from any side:** every flippable's flip zone is now a box round the whole thing (its models and solid colliders) with room to spare on every side: 1.5 m for small things, up to 8 m for the biggest (12% of its width), reaching down below the ground. It's made when the level loads, so no rebuild is needed. The old zone was a sphere round the middle of the building, sized from its width, so on tall buildings it floated above the ground and only reached you on some sides.
- **Follow camera always the same:** from level 4 on, and in Time Attack, the camera always looks along +Z (yaw 0) with pitch 35, minimum distance 6, look height 0.35 and no follow delay (follow seconds 0). Before, it took its direction from whatever view was live, so a reset or Continue could face another way.
- **Objective checklist:** the objective in the top left now reads "Flip" with a line for each flip the level needs, in unlock order ("Duplex", "2 Story", "Gas Station"; "Studio", "Studio"), and each is ticked and struck through once flipped. Flipping extra of one kind still counts: the next open line is ticked and renamed. The level goals no longer say "Flip any…" ("Flip a duplex, a two-story and a gas station!").
- **Starting backyards:** the starting houses' fences go round the backyard only: along the back, down both sides to the back of the house, and in to the house's back corners, so the house closes the yard and no fence runs into a house. A gate goes in the wider gap beside the house.
- **Colliders follow the building:** instead of one box around the whole model, each building gets boxes where it stands tall (from rays cast down on the model), plus a thin slab under it that's lower than a step. Yards, lawns and low fences have no box of their own, so the Mansion's backyard can be walked in. The neighborhood houses get the same when the neighborhood is rebuilt.
- **Growth:** from level 7, the player grows ×1.2 a level instead of ×1.5, so they're about 20–50 m tall at the SkyScraper instead of hundreds of metres. Flip force and mass are unchanged.
- **Achievements:** Industrial Revolution (Factory), Home Field Disadvantage (Stadium) and Top of the World (the SkyScraper, the last building; hidden, and worth the most with City Flipped). Top of the World also unlocks Glow Niko.

### Game modes
The main menu's Level Select is replaced by two modes:
- **Story Mode:** Continue (from the start of the furthest stage you reached, at the size you were) or New Game (character select first). Every stage start is saved.
- **Time Attack:** starts in the house at Lv 1, like Story Mode, with every house unlocked. Flip as much as you can in 3:00. Each flip scores the XP it earns, combos included.
  - The run moves through the story stages as you flip each stage's goal, so the fixed cameras (and the follow camera from The Whole Block) work as in Story Mode. Clearing a goal levels you up, as a stage clear does.
  - Flip XP counts double towards growing (`timeAttackGrowthXp`); the score is unchanged.
  - The best score is saved, shown on the Time Attack screen, the HUD and Stats, and kept through New Game.
  - A run doesn't touch story checkpoints or best times. Lifetime stats and achievements still count.
  - R (or Y / Triangle) plays again, and Esc (or Start) goes to the main menu.
  - The length and spawn are set on the GameManager (`timeAttackSeconds`, `timeAttackGrowthXp`). The rules are in `Core/TimeAttackRun.cs`, with tests.

### Replay: stars, twists, Frenzy and the Daily Challenge
Play now has Story Mode, Daily Challenge, Time Attack and Frenzy. The rules are in Core (`StageStars`,
`Twists`, `RunRules`, `DailyChallenge`) with tests; Time Attack, Frenzy and the Daily Challenge are all the same
timed run (`TimeAttackRun`) with different `RunRules`.
- **One minute a stage:** every story stage has 60 seconds on the clock (`LevelDefinition.MaxStageSeconds`, set in
  the scene, `BuildingCatalog` and the defaults; a test checks all three).
- **Stars:** every timed story stage has up to 3 stars from its best clear time: 1 for a clear, and 2 and 3 for
  beating the stage's own target times in `StageStars.Targets` (16 stages, 48 stars). Three stars is meant to be
  hard: about a quarter slower than the developer's best clear (The Backyard 0:05, Going Up 0:28). Stars are
  re-rated from best times every time the game starts, so changing a target applies to every save. They show on the stage-clear card (with the time the
  next star needs) and on **Story Mode > Stages**, which replays any stage you've ever reached or cleared, even
  after a New Game, at the size you had there. A replay is one stage: it doesn't change the story's progress or
  checkpoints, and clearing it goes back to Stages.
  Older saves get their stars from their best times. Stars and the totals are in Stats.
- **Twists** (Time Attack and Frenzy, picked on their screen): Low Gravity (3 stars), Speedy (8), Bouncy (15),
  Mega Flips (24) and Giant (34). They can be combined. Runs with twists don't save a best or go to the
  leaderboards, so the boards stay fair. `RunTwists.cs` applies them and puts gravity back when the scene changes.
- **Frenzy:** starts at Level 4 (The Whole Block) at Lv 4, 2:00 on the clock, and every flipped building goes back
  where it stood after 15 seconds (not while you're standing in its spot), worth full XP again. Things that sank
  in the sea come back too. Its own best and leaderboard.
- **Daily Challenge:** one a day, worked out from the UTC date so everyone gets the same one with no server: a
  start level (Levels 1-7, sized to match), a length (1:30 to 3:00), one twist (two, one day in four) and a flip
  goal (one per 6 seconds). Buildings come back as in Frenzy. Play it as often as you like: the day's best score
  goes to a daily leaderboard, and playing on consecutive days builds a streak (shown on its screen and in Stats).
  A clock turned back can't rewrite an earlier day.
- New Game keeps stars, bests, the streak and where each stage was reached (for replays), like the other stats.

### Follow camera
- From The Whole Block (`followCameraFromStage` = 3 on the GameManager) and in Time Attack, one camera follows the player at a fixed angle (30° down, facing the way the last stage camera faced). It can't be turned, and it pulls back as you grow.
- This replaces the stage cameras from that point on, including The Whole Block's camera, which looked down too steeply. Room cameras in the starting house still take over indoors.
- Buildings, trees and other big objects between the camera and the player are hidden while they're in the way (`CameraOccluderHider`). They still cast shadows, and come back once they're clear.

### The edge of the map: an island
- **House Flippin > Build Shore (Map Edge)** (Build Districts runs it at the end) squares the ground off around everything, with 20 m of grass to spare, and puts a sandy beach all round that runs down into a sea out to the horizon. No invisible walls: walk off the beach and you splash into the water and are put back on the nearest dry land ("Splash! Back to dry land.", `WaterEdge`). A house flipped into the sea splashes and sinks. Everything goes under `==== SHORE ====`; the meshes and materials are in `Assets/Models/Shore` and `Assets/Materials/Shore`.

### Backyard playhouse
- It was a cube. **House Flippin > Build Backyard Playhouse** (runs by itself the first time the project opens with the cube) puts a little playhouse on the prefab: cream walls with white trim, a red roof and chimney, a teal door, windows and flower boxes. Same size, collider and mass. The door is on the prefab's +Z side; turn the playhouse in the scene if it faces the wrong way.

### Flips
- **What gets flipped:** standing in more than one flip zone (in the starting house next to the dollhouse, say), the flip goes to the thing you can flip right now, and the nearest of those. Before, whichever zone Unity reported first took the press: in Time Attack, with every house unlocked, the house around you took it ("Too heavy!") and the dollhouse never flipped.
- A flip knocks the object away from the player and spins it so it goes over backwards and lands on its side (`CanFlip.Tumble`; tune `tumbleSpeed`, `rollSpeed` and `backKick` on the player). Big objects spin slower.
- The flipped object passes through the player until it has landed and is clear of them, so the player can't stop it mid-air.
- Flipped houses pass through the yard fences instead of catching on them.
- Once the player is 3 m tall (`walkThroughFromHeight` on CanFlip), anything smaller than 35% of their height (`walkThroughFraction`) stops blocking them, so ground clutter can't trap a giant. The ground, roads and pavements never count.
- Trees stand on a trunk-sized collider (`TrunkCollider`), so you can walk under the canopy and get close enough to flip them. The full-size box comes back when the tree is flipped. Trees in scenes built earlier get one when the level loads.
- The flip prompt now sits low in the middle of the screen, clear of the timer.

### Stats screen
- Two aligned columns, best combo and Time Attack best added, and best times in a two-column table, so nothing overlaps.

### Connected roads
- **House Flippin > Connect Roads** joins every street (the neighborhood's two and each district's) into one network. Build Districts and the neighborhood builder run it at the end; run it on its own after moving things by hand.
- **How it plans:** `RoadNetwork` (in Core, unit tested against the town as built) tries every way to join two separate groups of streets: stretch one street to meet a crossing one, or add a cross street between two parallel ones. It keeps the shortest that stays 1 m clear of every building, yard, fence and flippable thing, and repeats until everything is joined.
- **What it lays:** the same road and sidewalk tiles, street lights, and asphalt over the curbs where roads meet (a T or L keeps the curb on its far side). It removes street props that would end up in the new road, and adds ground under any part that runs off the edge. Everything goes under `==== ROAD CONNECTORS ====`.
- If a street can't be reached without going through something, the report says which.

### Characters: fed-up kids
The hero is a fed-up kid who has had enough and must flip something. The old realtors and tinted robots are gone. There are 22 kids from the imported packs (Niko & Capyta, TeddySuitKid, TeddySuitKid2099 and the Kung Fu Pack), listed in `Assets/Scripts/Core/CharacterCatalog.cs`. The names and blurbs are made up, so change them freely. They're all purely cosmetic.

| How you get them | Characters |
| --- | --- |
| Free (you start with these) | **Niko** (the default, with her angry face on), **Koko**, **Pink Niko** |
| Achievements | **Foxy** (Growth Spurt), **Bubbles** (In a Hurry), **Badge** (Chain Reaction), **Porky** (Serial Flipper), **Gummy** (Block Party), **Kitty Niko** (Big Deal), **Sunny Niko** (Lifestyles of the Flipped), **Glow Niko** (Top of the World), **Rosy Niko** (Flip Tycoon), **Space Badge** (City Flipped) |
| Store only | **Space Cadet**, **Astro Fox**, **T-Bot**, **Space Fish**, **Polka Niko**. The four space kids are also sold together as the **Space Pack**. |
| Store: Kung Fu Pack | **Xiao Mao**, **Xiong**, **Jiantou**, **Ci**, **Dashi**. Each one on its own, or all five in the pack. |

**Niko and Koko are the game's two main characters.** Use them for the app icon, feature graphics, store capsules, posters and the trailer. Niko is the default kid, Koko is her best friend, and both are free from the start (`MainCharacters` in `CharacterCatalog.cs`).

Every ID to enter in App Store Connect and Steamworks (achievements, leaderboards, products) is in [STORES.md](STORES.md).

- **Set up once:** run **House Flippin > Set Up Characters and Pets**, then commit what it makes and changes:
  - `Resources/Characters/{ID}.prefab` and `Characters/Avatars/{ID}.asset` for each kid.
  - The packs' materials, which it converts from Built-in Standard (pink in URP) to URP Lit.

  For each kid it copies the pack prefab, removes the pack's demo scripts (they use the old Input Manager and would throw errors), and sets the face or outfit. It renames the bones with a `Kid_` prefix, because the robot's skeleton under the player also has a "Head". Then it builds a humanoid avatar with the arms raised into a T-pose. If Unity refuses that, it tries again in the pack's own pose, then with only the required bones; the report says which worked. T-Bot's old-format prefab names its head bone "Head 1" (its head mesh took "Head"), so that name is looked for too. Bones are found by name for the Generic rigs, or taken from the model's own avatar for the Kung Fu Pack. The pack FBX import settings aren't changed. If a kid can't be set up, the report says why and the player shows as the robot.
- **How they look in game:** `PlayerLook` hides the robot, scales the kid to the robot's height and switches the player's Animator to the kid's avatar.
- **Select screen:** one kid at a time, with the name on top and a turning 3D model below it (`CharacterPreview` renders it to a texture on its own layer, 31, with its own light).
  - Step with the arrows, left and right on the name, LB and RB, or a swipe across the model.
  - The status line says SELECTED, UNLOCKED or how to unlock, in words and not just colour. Hidden achievements read "Earn a secret achievement".
  - Paid kids show **Buy** (with the store's price) and, for the Kung Fu kids, **Pack**. On iOS they also show **Restore**.
  - **Pet** opens a pet screen in the same style.
- **Locks are enforced in game:** if the settings name a locked kid (an edited file, or a refunded purchase), the default is worn instead.

### Store (in-app purchases, not live yet)
- Paid kids are sold through `Store` (`Assets/Scripts/Store/Store.cs`), which asks a platform backend (`IStoreBackend`) whether each product is owned.
- **Ownership is never saved locally.** It comes from the store every time, so editing the save or settings file can't unlock a paid kid. With no backend installed, nothing is for sale and the store kids stay locked.
- **Steam:** `Assets/Scripts/Steam/SteamStore.cs` sells each paid kid as a Steam DLC. Steam checks ownership with `BIsDlcInstalled` and handles payment in its overlay. It's compiled only with `HOUSEFLIPPIN_STEAM`, like the achievements. To turn it on:
  1. Create one DLC per paid kid in Steamworks.
  2. Fill in the product ID to DLC App ID table at the top of the file.

- **App Store:** `Assets/Scripts/Store/AppStoreStore.cs` uses Unity IAP 5 (`PurchasingController`, StoreKit 2, which verifies every transaction on the device). `HOUSEFLIPPIN_IAP` is on for iOS and the editor. **Store** in the main menu lists every pack and kid with its price, Buy and Restore Purchases. The setup steps are in [STORES.md](STORES.md).
- **Kung Fu Pack:** each Kung Fu kid is its own product, and `houseflippin.pack.kung_fu` unlocks all five. On Steam the pack is a Steam bundle of the five DLC.
- **Space Pack:** `houseflippin.pack.space` unlocks Space Cadet, Astro Fox, Space Fish and T-Bot, each also sold alone. On Steam it's a bundle of their four DLC.

### Font and title logo
- **One font everywhere:** [Lilita One](https://fonts.google.com/specimen/Lilita+One) by Juan Montoreano, under the SIL Open Font License 1.1.
  - It's free to ship in a paid game, embed and modify. Its licence is next to it, in `Assets/Fonts/LilitaOne/OFL.txt`.
  - The licence forbids selling the font file by itself, and a modified version may not be called "Lilita".
  - Chunky, rounded and readable at small sizes, which suits a cartoon physics game.
- **TextMesh Pro asset:** **House Flippin > Set Up Font and Title** generates `Assets/Resources/Fonts/LilitaOne SDF.asset`. It also runs by itself the first time the editor opens the project without it.
  - **Atlas:** SDF, 90 pt sampling, 9 px padding, 1024 x 1024.
  - **Baked characters:** printable ASCII and the punctuation the UI uses. It stays dynamic, and the baked characters are kept in builds.
  - **Fallback:** Liberation Sans, for characters Lilita One lacks (for example, a player name in another alphabet).
  - **Default font:** it becomes TextMesh Pro's default font.
  - **Existing text:** every TextMesh Pro text in `Assets/Prefabs`, `Assets/Resources` and the open scene is switched to it, which includes the flip prompt.
  - **Built in code:** the menus, HUD and touch buttons ask for it through `GameFont`.
  - The ◀ ▶ arrows aren't in the font, so the steppers use ‹ ›.
- **Title screen** (`TitleLogo.cs`, with the shared pieces in `TitleArt.cs`):
  - **Background:** a fully opaque sky gradient with a slowly turning sunburst, covering the whole screen, notch included. The game no longer shows through.
  - **Logo:** HOUSE over FLIPPIN', stacked and tilted. The letters have a yellow-to-orange gradient, a thick navy outline and a drop shadow (a dark copy of each word behind it, so it never gets cut off).
  - **House:** behind the words, the Single Family (which the setup copies to `Resources/Title/TitleHouse.prefab`) sits, crouches, hops, flips over backwards and slams down, every 3.4 seconds.
  - **Niko and Koko** stand either side, turned toward the logo, and take turns: one does the flip animation while the other idles, and each flip sends the house over.
  - **Confetti** bursts the moment the house leaves the ground. Dust puffs where it lands, and the logo punches on each landing.
  - **How it renders:** the house renders full screen behind everything, so the confetti can fly anywhere without being clipped. The kids and the house each have their own `CharacterPreview` slot, on unscaled time.
  - **If pieces are missing:** a kid that isn't set up is left out. With no copied house it borrows one from the scene. With none at all, the words show alone.
- **Store art:** **House Flippin > Capture Store Art** renders the icon and store graphics in the title's look, opaque on the sky, into `StoreArt/` next to `Assets`. That folder is git-ignored because the PNGs are large.
- **Kid store art:** **House Flippin > Capture Kid Store Art (In-App Purchases)** renders a 1024x1024 picture for every store product into `StoreArt/Kids/`: the same sky, sunburst and confetti, the kid mid-flip and their name in the logo's lettering. The Kung Fu Pack shows all five in a row, and the Space Pack all four. Kids that aren't set up are left out and named in the report.
- **T-Bot fix:** T-Bot's skeleton sits under a parent scaled x147, so its bones are only millimetres long. If Unity refuses its avatar, Set Up Characters and Pets now moves that scale into the bones and re-binds the meshes (copies saved in `Assets/Characters/Meshes`), then tries again. If a kid still fails, the report now quotes Unity's own error and lists the bones it used.
  - The house is caught halfway through flipping over backwards, with confetti popping from it.
  - The logo goes on top.
  - Niko and Koko both stand either side mid-flip (posed from the game's own Flip animation), in every shot with room for them. The house is tipped first and then sized to fit both the height and width it's given, so it isn't cropped.

  | File | For |
  | --- | --- |
  | `AppIcon_1024` | iOS app icon: the house mid-flip, confetti and the logo only, opaque. iOS rounds the corners. |
  | `Steam_MainCapsule_2464x1412`, `Steam_Header_1840x860` | Steam main and header capsules, with Niko and Koko |
  | `Steam_SmallCapsule_924x348` | Steam small capsule: mostly logo, so it reads when tiny |
  | `Steam_VerticalCapsule_1496x1792`, `Steam_LibraryCapsule_1200x1800` | Logo at the top, Niko and Koko below |
  | `Steam_LibraryHero_3840x1240` | Niko, Koko and the house, with no text, as Steam asks |
  | `Steam_LibraryLogo_1280x720` | The words alone on a clear background, as Steam asks |
  | `Poster_2160x3240`, `Feature_3840x2160` | Posters, feature graphics, trailer end card, press kit |

  The Steam ones are at 2x: scale them down by half for the upload sizes. Layouts are in the `Shots` table at the top of `StoreArt.cs`. The flip angle is `FlipAngle` (115°, just past standing on end).

### Leaderboards (Steam and Game Center)
- Four boards (`Assets/Scripts/Core/Leaderboards.cs`):
  - Time Attack (best score)
  - Fastest Story (story finish time)
  - Biggest Kid (highest level)
  - Most Flips (all time)
- Scores are sent when a run, a level-up or the story ends. Bests already in the save are sent once the player signs in.
- **In-game screen:** *Leaderboards* on the main menu.
  - Change board with the arrows, LB / RB or a swipe.
  - The board can show the top 10, friends, or players near you.
  - With no platform signed in, it shows your own bests.
  - Player names from the platform are shown as plain text: rich-text tags are neutralised and names are cut to 20 characters.
- **iOS:** `GameCenter.cs` signs in at launch, sends achievements and scores, and adds **Open Game Center** to the Leaderboards and Achievements screens.
- **Steam:** `SteamLeaderboards.cs` (with `HOUSEFLIPPIN_STEAM`).
- Scores are sent from the player's device, so the boards are for fun (see [STORES.md](STORES.md)).

### Touch and controller
- **Touch controls** (`TouchControls.cs`) appear on phones and tablets, and on any device once the screen is touched. They hide in menus.
  - A floating joystick on the left half. Push it all the way to run.
  - **FLIP** and **JUMP** buttons on the right. FLIP works with Hold to flip.
  - A pause button under the XP bar.
  - **RETRY** and **MENU** buttons on the time-up and result cards.
- The Starter Assets sample joysticks in the scene are switched off at runtime.
- Prompts say "Tap FLIP!" and the footer hides on touch. The title says "Tap to start" and accepts a tap.
- The HUD, menus and touch controls stay inside the screen's safe area (notches and the home bar). The game is landscape only.
- **Quit** is hidden on phones and tablets: Apple doesn't allow it.
- Every screen works with a controller. The one-at-a-time screens step with left and right on the name, or LB / RB.
- Achievement kids follow the achievements, which come from the save's stats like the achievements themselves.

### Pets (Animals FREE)
- On the character screen, **Pet** cycles through: no pet, Biscuit the dog, Mittens the cat, Nugget the chicken, Waddles the penguin and Stripes the tiger (`Assets/Scripts/Core/PetCatalog.cs`).
- The setup tool copies each animal to `Resources/Pets/{ID}.prefab` with only its model and Animator. The pack's movement, input and camera scripts are left out.
- `PlayerPet` keeps the pet just behind the player: it walks, runs to catch up, snaps back if it falls far behind, and grows with the player. It has no collider, so it never blocks a flip.
- **Pet screen:** one pet at a time with the same 3D preview, arrows, swipe and LB / RB.
- **Where to pick:** New Game now opens "Pick your kid" before starting, and the main menu has a Character button. The choice is saved in settings, so it survives New Game. The selected character is labelled "SELECTED", not only by colour.
- **Security:** only an ID from the catalog is ever read from or written to the settings file. Anything else falls back to Flip.
- **Security:** characters and pets are loaded from Resources only by catalog ID, never by a name read from the settings file. The setup tool strips the animal pack's scripts from the prefabs the game uses.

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
- 15 achievements, defined in `Assets/Scripts/Core/Achievements.cs` and covered by unit tests:
  - Do a Flip!, Serial Flipper (100 flips), Flip Tycoon (1,000 flips)
  - Growth Spurt (Lv 5), Big Deal (Lv 10)
  - Chain Reaction (a 5-flip combo), In a Hurry (clear a stage in under 5 seconds)
  - Block Party (clear the whole block), Lifestyles of the Flipped (flip the Mansion; hidden)
  - Industrial Revolution (flip the Factory), Home Field Disadvantage (flip the Stadium), Top of the World (flip the SkyScraper, the last building; hidden)
  - City Flipped (finish Story Mode)
  - Superstar (earn all 48 stars), Every Day I'm Flippin' (play the Daily Challenge 7 days in a row)
  - Quick Flip (finish Story Mode in under 3 minutes), Beat the Clock and Flip Out (1,000,000 in one Time Attack or Frenzy run without twists).
  - **Harder ones:**
    - Domino Effect (a 15-flip combo), Photo Finish (clear a stage with under a second left; hidden).
    - Pet Parade (clear a stage with each of the five pets), Total Chaos (a Time Attack or Frenzy run with all five twists).
    - Skyline Sprint (flip the SkyScraper in one Time Attack without twists; 100 points).
  - **Short ones that don't need weeks of play:** Flip Habit (3 days in a row of the Daily Challenge) and King of the Block (win an Online Frenzy match: the most points outright in the host's final standings, no tie).
  - **Quick ones:** Car Flippin' (flip a car, bus or truck), Big Wheels (flip a bus), Down with Trees (flip 10 trees), Table Flippin' (flip a table) and Tidy Your Room (flip 10 pieces of furniture, Niko's way of tidying). Cars and trees are already in the town; the tables come from **House Flippin > Furnish Starting House (Kenney Furniture)**, below. A prop's kind comes from its object name (`Core/FlipKinds.cs`), so the scene needs no other rebuild.
  - That makes **30 achievements and exactly 1,000 points**, each a multiple of 5 so they work as Xbox Gamerscore too (`Achievements.cs`; table in [STORES.md](STORES.md#game-center-achievements)). City Flipped 50, Quick Flip 75, Superstar 100, Domino Effect 50.
  - The Achievements screen shows ten a page (arrows or LB / RB to turn).
  - **Check in play:** Skyline Sprint and Domino Effect are guesses at "hard but possible". Try a Time Attack run to the SkyScraper and a long combo in Frenzy, and lower `BigCombo` in `Achievements.cs` (or drop Skyline Sprint) if they turn out impossible.

- **How they're tracked:** they're worked out from lifetime stats in the save (total flips, best combo, highest level, houses ever flipped and so on), so an achievement can't be missed.
  - Earned ones are saved and kept through New Game.
  - An unlock shows a message on the HUD.
  - The main menu has an **Achievements** screen. Hidden ones show as "???" until earned.
- **Save safety:** only known achievement IDs are read back from `save.json`, and the new stats are clamped like the rest of the save.

### Furniture in the starting house (Kenney Furniture Kit, CC0)
- **House Flippin > Furnish Starting House (Kenney Furniture)** furnishes the house room by room from `FurnitureCatalog` (`Core/FlipKinds.cs`), 19 pieces:
  - **Dining room**, the starting room (camera room "Room 4"): a table in the middle with four chairs round it, and a plant.
  - **Living room**, the room to the right of the entry hall ("Room 1"): a sofa with a coffee table in front of it, a TV cabinet and TV, a bookcase, a floor lamp and a side table.
  - **Bedroom** upstairs ("Room 5 (upstairs)"): a bed and nightstand, a desk and desk chair, a box and a teddy bear.
- **Sizes:** each piece has a real size (its height, or its length for beds, sofas, tables and the desk), scaled to the room's measured ceiling height. Change a size in `FurnitureCatalog` and run it again if something still looks too big or small.
- **Where:** inside the room's walls (found from its camera room and by raycasts), on floor under every corner (so nothing hangs over the stairwell), with nothing in the way, and at least 0.9 m from the player's start and the dollhouses. Wall pieces stand with their back to a wall, facing in. Anything that doesn't fit is left out and named in the report, with why its spots were turned down (past the walls, no floor, what was in the way). The house itself is a flippable (house 4), so only props, the dollhouses and the player are skipped when finding walls and floors.
- **If the sofa, bed and TV face the wall,** change `KenneyFront` in `SimplePolyNeighborhood.Furniture.cs` to `Vector3.forward` and run it again. (I couldn't open the models to check which way they face.)
- Every piece is a flippable prop (house number -1) no heavier than a dollhouse (0.8). They count for Tidy Your Room, and the tables for Table Flippin'.
- **Locked until Level 2:** furniture can't be flipped in Level 1 ("Home Sweet Home"). It unlocks when Level 2 starts, once both dollhouses are flipped (`FurnitureCatalog.IsUnlocked`, `GameManager.FurnitureUnlocked`). Time Attack and Frenzy have it unlocked from the start, like every house.
- **Close up only:** a piece's flip zone reaches 0.5 m round it (`FurnitureCatalog.Reach`), not the 1.5 m minimum other props get, which reached across a small room. The two level 1 dollhouses (house 0, about 1 m across) get the same 0.5 m.
- Copies made in the editor ("chair (1)") still count as furniture.
- **Moved a model by hand?** Run **House Flippin > Refit Furniture Colliders**, then save the scene. It moves each piece's object onto its model (without moving the model) and fits the box collider and flip pivot to it again. Moving a model inside its object left the collider and pivot behind. In play, furniture also refits its box and pivot to the model when the scene loads, so a forgotten refit can't break a build.
- **The layout in GameScene was adjusted by hand** after the tool ran (17 pieces: two dining chairs). Running the tool again asks first, because it replaces everything, hand edits included.
- Run it again to redo it: it replaces everything under `==== FURNITURE ====`. Check each room in the Scene view, nudge what looks off, then save the scene.
- **Check after import:** if anything shows pink, set its materials to URP Lit (or use Render Pipeline Converter).

### Steam (App ID 5982460)
`Assets/Scripts/Steam/` sends achievements and leaderboard scores to Steam and sells the paid kids as DLC. Steamworks.NET 2025.165 (SDK 1.65) is in the project, `SteamManager` has the App ID, and `HOUSEFLIPPIN_STEAM` is on for desktop builds (not iOS). The code compiles against Steamworks.NET; it hasn't been run against Steam yet.
1. Create the achievements in Steamworks with the same API names as the IDs (`FIRST_FLIP`, `FLIPS_100`...).
2. On launch, achievements earned offline are sent again.
3. Setup details are in [STORES.md](STORES.md#steam).

### Performance pass
The town has about 8,000 placed objects (3,000 fence pieces, 1,500 trees, 840 road pieces, 480 street lights) and 1,460 flippables. Not profiled on hardware yet; these are the cheap wins that don't change how it plays:
- **House Flippin > Optimize Scene (Performance)**, also run at the end of Build Districts. Safe to run again.
  - Scenery that never moves (roads, fences, street lights, rocks, the shore) is marked **Batching Static**, so each material's copies are drawn together. Nothing that moves is touched (flippables, doors, anything with a Rigidbody or Animator, the player).
  - Props under 1.2 m tall (fences, bushes, small rocks, pots) **stop casting shadows**.
  - Everything up to 6 m (fences, bins, bushes, trees, small bonus buildings) gets a **cull distance**: hidden once it's under 1.2% of the screen's height. Big at the start, so nothing pops near you; it matters once the camera pulls back over the island.
- **Shadows:** 2 cascades instead of 4 (every shadow caster was drawn four times), a 2048 shadow map instead of 4096, and shadows for extra lights off (the scene only has the sun). If shadows look worse near you, raise the resolution back first.
- **Physics:** Automatic Box Pruning broadphase, made for big worlds with lots of colliders. Standing buildings don't interpolate; they start when launched.
- **Scripts:** locked flippables no longer check every frame whether they've unlocked (1,400+ checks a frame); they're unlocked when a house is flipped.

Still worth trying with the Profiler: the **GPU Resident Drawer** (Unity 6, needs the Forward+ renderer), which draws repeated meshes in very few calls and could replace static batching; and lowering MSAA from 4x to 2x on Steam Deck.

### Save migration
Saves are now version 2. A version 1 save (from before the district levels were split up and put in size order) keeps its totals, player level, XP, achievements and Time Attack best, but drops the best times and checkpoints past the first district level and the flipped-building marks past the neighborhood, which would now point at the wrong levels and buildings. Continue then starts at the first district level at the furthest. Tests cover both old and new saves.

### Accessibility
Options now has an **Accessibility** screen:
- **Screen shake** (moved here from Options).
- **Screen flashes:** turns off the white flash on big flips, for players sensitive to flashing.
- **Hold to flip:** the flip button must be held for 0.4 s, so a stray press doesn't launch anything. The prompt changes to "Hold … to FLIP!".

Controls can be rebound under Options > Controls (Milestone 2).

## Still to do
Steam is switched on (App ID 5982460, see [STORES.md](STORES.md#steam)); the Steamworks setup is still to do. The rest is aimed at iOS first.

Needs you (accounts, files or a real device):
- **iOS Bundle Identifier:** still empty in `ProjectSettings.asset`. Set it to the one registered for Apple ID 1636753802; purchases and Game Center only work in a build signed with it.
- **Re-run Build Districts and save,** so the SkyScraper is built at its new 40 m width (it's last already, but still the old size until then).
- **Game Center and App Store Connect:** update the Stadium (75, visible) and SkyScraper (100, hidden) achievements to match [STORES.md](STORES.md), and the City Flipped "earned" text. Add the two new achievements (Superstar, Every Day I'm Flippin') and the two new leaderboards (Frenzy, and Daily Challenge as a **recurring daily** board).
- **Balance the replay modes:** the star targets (set from the developer's bests), the Daily goal (one flip per 6 seconds), Frenzy's 15-second rebuild and the twist strengths are first guesses in `StageStars`, `DailyChallenge`, `RunRules` and `Twists`.
- **Sandbox test on an iPhone:** buy a kid and a pack, delete and reinstall, Restore Purchases; check Game Center achievements and leaderboards (MILESTONE3 step 35).
- **First build to TestFlight:** run the release workflow by hand, download **Xcode-iOS**, sign and upload from a Mac. This also starts the **wider playtest** as a TestFlight beta.
- **App Store listing:** screenshots for each iPhone and iPad size (the store art tools make the icon and promo images), the age rating (4+, not the Kids category), App Privacy and a privacy policy URL. Online Frenzy collects data through Unity's services, so the answers and a draft policy are in [STORES.md](STORES.md#app-privacy-app-store-connect).
- **Balance in play:** play Uptown to City Center and tune the weights and timers in `BuildingCatalog` (the tests keep the size order and the balance rule).
- **Performance on an older iPhone:** run House Flippin > Optimize Scene and save, then profile big flips in City Center with the camera pulled back. See "Performance pass" above.
- **Colour-blind pass** on the prompts and HUD in the editor. Nothing relies on colour alone (the checklist ticks and strikes through, the arrow is a shape, locked and owned are also written).
- **Check the character models in play:** the arm T-pose fix is computed, not checked by eye. If arms look twisted, open the model's Avatar (Configure) and use Pose > Enforce T-Pose, then re-run the setup.

Done since the last review:
- Music and sound effects (Pixabay, credited), menu music and click, Credits screen.
- Licenses: every Asset Store pack is under the Unity Asset Store Standard EULA, the voice lines are the developer's own; `THIRD_PARTY_NOTICES.md` has no open items.
- iOS build job in CI (the Xcode project as a workflow artifact).
- Deleted the unused packs (SimplePoly Town, Low Poly City Asset Pack, Floreswa) and two unused Pixabay sounds; nothing referenced them.

Tidying (optional):
- **Replace the made-up content** with the GDD's houses, areas and characters when they're written. Only the catalogs need to change.

## To test in the editor
1. Story Mode: play through The Backyard and Over the Fence (still shots), then The Whole Block. The camera should switch to the follow camera, stay at a fixed angle (the mouse shouldn't turn it), and pull back each time you grow. Walk behind a building: it should disappear while it's in the way.
2. Time Attack: start a run. You should start in the house with its fixed camera. Flip the house goal, then the backyard (including the toy play house): the camera should move on with each stage, you should grow, and the follow camera should take over at The Whole Block. Check the score, combo points, the 3:00 clock and the result card (new best, play again, menu).
3. Check the Stats screen layout with all the stages listed.
4. Run Build Districts (or just Connect Roads), save, and drive round: every street should join up, with paved junctions and no props in the road.
5. Play from Uptown to the SkyScraper. Check that the cameras frame the Stadium and the SkyScraper, and each stage can be cleared in time.
6. Run Set Up Characters and Pets and read the report. Every kid should be set up, with materials converted. Start a New Game: Niko should be the default, with her angry face. Try Koko and Pink Niko: each should walk, run, jump and flip with their arms at their sides, and no pack script should log errors. Locked kids should show how to unlock them. Foxy and the others should be locked. Earn Chain Reaction (5-flip combo) and Badge should unlock. Step through the kids with the arrows, LB/RB and a mouse drag across the model: each should turn slowly below its name. Open Pet and do the same.
7. Flip something and check that "Achievement unlocked: Do a Flip!" appears. Then quit to the menu and check the Achievements screen.
8. Turn Hold to flip on. A tap shouldn't flip; holding for about half a second should. The prompt should say "Hold".
9. Turn Screen flashes off and flip a house: there should be no white flash.
10. Flip a neighbor's house towards its fence: it should go through, not hang on it. Grow big and walk over props and fences: they shouldn't stop you.
11. Flip a few props and houses: each should go over backwards, away from you, and roll onto its side. Stand where it lands: it shouldn't stop on you or trap you.
12. Turn on *Edit > Project Settings > Editor > Simulator* or use the Device Simulator (an iPhone, landscape). Check the joystick, FLIP (and Hold to flip), JUMP and pause buttons, the RETRY / MENU buttons when time runs out, the notch, and that Quit is gone. Then pick up a controller and check that the touch controls hide and the prompts switch.
13. Open the project: the Console should say the Lilita One font asset was generated (or run House Flippin > Set Up Font and Title). Save the scene and commit `Assets/Resources/Fonts` and `Assets/Resources/Title`. Every menu, the HUD, the touch buttons and the flip prompt should be in Lilita One. On the title screen, the sky should be opaque (no game showing through). Niko and Koko should take turns flipping while the other idles, and the house should go over with each flip. Confetti should burst as it takes off, and dust and the logo punch should come on landing. Then run House Flippin > Capture Store Art and check the PNGs, the app icon especially.
14. Open Leaderboards from the main menu: with no Steam or Game Center it should show your own bests.
15. Walk up to a tree: you should get under the canopy, near the trunk, and be able to flip it. The prompt should appear low in the middle of the screen.
16. Time Attack: in the starting house, walk up to the dollhouse and flip it. It should flip, not show "Too heavy!" for the house around you.
17. Open the project and check the backyard playhouse is a little house, not a cube (or run House Flippin > Build Backyard Playhouse). Turn it in the scene if its door faces away from the yard. Save the scene and the prefab.
18. Run House Flippin > Build Districts, then save. Each district should have two roads with buildings either side, cross streets at both ends and in the middle, and every building two or three times. Walk into the Mansion's backyard. Clear a stage two different ways (for example two studios, or a studio and a family home).
19. Walk to the edge of the map: there should be a beach and the sea. Walk into the water: you should splash and be put back on the grass. Flip a house into the sea: it should splash and sink.
20. After Build Districts: Maple Grove and Willow Creek should be next to the starting block, with fenced lots and gates; flip six of their houses to clear The Whole Block. Each district should have three roads with bonus buildings in every row; a bonus building should say "Too heavy! Reach Lv N" until you can flip it. The starting area should have grass everywhere, with no hole down to the sea.
21. After Build Districts: the grass should be one surface with no gaps anywhere. Drive round the loop road round the starting houses and out along a branch to another area, and along the coast road. Look across the island: there should be no bare lawns, only buildings, trees and bushes (yards stay yards).
22. After Build Districts: both halves of the island should look as full as each other. Every bonus building should face a street with its sidewalk just in front.
23. After Build Districts: every road should be the pack's road pieces (lanes with a centre line, crossroads, Ts and corners with crosswalks), with no flat grey tiles. Wherever two roads meet there should be a junction piece, with no gaps or overlaps between roads and no two roads running side by side. Street lights should stand on the sidewalks, evenly spaced, with the lamp out over the road, never in the road or a junction. The report should say the streets make one network. In the starting block, each backyard fence should meet the back of its house, with a gate beside it, and no fence should go into a house.
24. Level 1: flip one dollhouse. The level should not end. Flip the other and it should clear.
25. From level 5 on: a yellow ring should sit on the ground round the player with an arrow pointing at the nearest goal for that level. Flip it and the arrow should swing to the next one. Walk right up to a goal and the arrow should hide (the ring stays). Pause and it should go away. Levels 1 to 4 should have no ring.
26. After Build Districts: level 5 should be Moving In, "Flip 2 studios!"; studios and cottages count, and it clears after two. The levels should then go Night Out, Moving Up, Corner Shops, Room to Grow, Going Up, Living Large, The Mansion, Sky High, Big Business, Top of the World, Game Day, then the finale. Walking from level to level, every goal should be bigger than the one before it, and no bonus building should be heavier ("Too heavy!") than a bigger one next to it.
27. On Room to Grow: the arrow should point at a duplex even if a two-story or gas station is closer. Flip it and the arrow should move to a two-story, then a gas station. The objective should read "Flip" with Duplex, 2 Story and Gas Station below, each ticked off as it's flipped.
28. Walk up to a tall building (an office tower or the SkyScraper) from each side in turn, without running into it. The flip prompt should show from every side, a step or two before you touch it.
29. Start level 4 or later, then reset (and separately, quit and Continue). The camera should face the same way every time: looking along +Z, tilted down 35°.
30. With a save from before this change: Continue should start no further than level 5 (Moving In), with your player level and achievements kept. A new save should Continue from wherever you got to.
31. Run House Flippin > Optimize Scene (Performance) and save. Play through: nothing that should move is stuck (flippables, doors, trees all still flip), no fence or bush vanishes close to you, and the Stats window (Game view) shows far fewer Batches than before, especially from far out in City Center.
32. Run Set Up Characters and Pets: T-Bot should now say "set up", possibly noting the skeleton scale was moved into the bones. If not, send me the T-Bot line from the report (it now includes Unity's error). Commit `Assets/Resources/Characters/TBOT.prefab`, its avatar and `Assets/Characters/Meshes`. Pick T-Bot (unlock it with a test purchase or the editor) and check it walks, jumps and flips the right size.
33. Run House Flippin > Capture Kid Store Art (In-App Purchases) and check `StoreArt/Kids/`: twelve 1024x1024 pictures, each kid big and mid-flip with their name readable, the Kung Fu Pack with all five and the Space Pack with all four.
34. In the editor, open **Store** from the main menu. It should say *Connecting to the App Store...* for a moment, then show the Space Pack with a price and Buy. Step through all 12 with the arrows or LB / RB; a pack's preview cycles through its kids. Buy one in the fake-store dialog: it turns OWNED and the kid unlocks in Character. Restore Purchases is there. In menus the *Enter: select / Esc: back* hints sit below the panel and never cover a button, also in a short wide Game view such as 2000x923.
35. On an iPhone with a Sandbox tester: the Store shows the App Store's prices, a purchase unlocks the kid, and after deleting and reinstalling, Restore Purchases brings it back.
36. Play Story Mode through City Center: the Stadium is now "Game Day" (stage 2 there) and the SkyScraper is last, "Top of the World", with its own camera. Flipping the Stadium earns Home Field Disadvantage; the SkyScraper earns the hidden Top of the World and unlocks Glow Niko. To make the SkyScraper physically bigger (40 m wide instead of 34), run House Flippin > Build Districts again and save; until then it's the same size as before.
37. Main menu: Play, Player, Store, Options, Credits, Quit. Play opens Story Mode / Time Attack / Back, Player opens Character / Stats / Achievements / Leaderboards / Back, and Back always returns to the menu it came from. Every button, step and back plays the bubble-pop click (at the Effects volume). The title and menus play "Friendly Town"; starting a stage switches to "Adventure Game Loop". Credits shows seven pages (LB / RB or the arrows): the developer and publisher first, then music, sound effects, characters and pets, the town, fonts and tools.
38. Stars: clear a story stage slowly, then replay it from **Story Mode > Stages** under its 3-star time (shown on Stages); the card shows 1 star then 3, with "New star record!", and Stages and Stats show the totals. At 3 stars the HUD says the Low Gravity twist is unlocked.
39. Twists: on Time Attack, pick Twists, turn on Low Gravity (and later the others). Jumps float, flipped buildings drift, and the banner names the twist. The result card says the run is just for fun, and the best score doesn't change. Back on the main menu, gravity is normal again.
40. Frenzy: starts at The Whole Block, a few levels bigger, 2:00 on the clock. Flip a house, keep moving: after 15 seconds it's back in place. Stand in its spot and it waits for you to move.
41. Daily Challenge: the screen shows today's date, start level, twist and goal, and when the next one comes. Play it: the HUD shows the goal's progress, and the result card the streak. Play tomorrow and the streak is 2; skip a day and it's back to 1. On iOS the score goes to the Daily Challenge board.
42. Replays after a New Game: with stages cleared, start a New Game, then open Story Mode > Stages. Every stage cleared before is listed and plays at the size you had there; clearing one goes back to Stages, and Continue still starts the new story at the beginning.
43. Game over: let a story stage run out of time, and finish a Time Attack run. The card has **Play Again** and **Main Menu** buttons (Main Menu only after the finale) that work with the mouse, touch, and a controller or keyboard (the first is selected; Enter or A presses it). The R / Esc shortcuts still work.
44. Unlocks after New Game: with City Flipped earned, start a New Game. Space Badge (and Kitty Niko, Gummy) stay unlocked in Character select.
45. Steam: with Steam running and signed in to an account that owns House Flippin' (App ID 5982460), press Play. The Console shouldn't show a Steamworks.NET error. Flip something: **Do a Flip!** unlocks on Steam (Shift+Tab overlay > Achievements), once the achievements are created in Steamworks. Finish a Time Attack run: your score shows on the Leaderboards screen. Then close Steam and press Play again: the game still plays, and the Leaderboards screen says "Open Steam to see how you rank."
46. Steam Stats: once the stats in STORES.md are added and published in Steamworks, play with Steam running and flip a few things, then quit. On your Steam profile's achievements page for House Flippin', Serial Flipper shows progress such as "12 / 100".
