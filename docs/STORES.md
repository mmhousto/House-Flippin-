# Store setup: App Store, Game Center and Steam

Everything to enter in App Store Connect and Steamworks, plus what to switch on in the project. The Steam store page itself (description, art, tags, controller survey, Steam Cloud) is in `STEAM_STORE.md`.
The IDs below are the ones the game sends. A test (`LeaderboardTests.TheStoreDocListsEveryIdToSetUp`)
fails if a new achievement, leaderboard or product is added in code and not listed here.

- **Apple ID:** 1636753802
- **Bundle ID:** set *Player Settings > Other Settings > Bundle Identifier* to the one registered for
  that Apple ID. It is still empty in `ProjectSettings.asset`. Purchases and Game Center only work
  in a build signed with it.
- **Store art:** Niko and Koko are the main characters. Feature them on the app icon, the App Store
  and Steam feature graphics, capsules and posters. You start with them (and Pink Niko); every
  other kid is unlocked with an achievement or bought. The logo and all text use Lilita One (SIL Open Font
  License), which may also be used in store art and marketing. **House Flippin > Capture Store Art** renders the
  app icon (the house halfway flipped, confetti and the logo) and the Steam capsules, hero, library logo and posters
  (see MILESTONE3.md).
- **Orientation:** landscape only. Portrait is turned off in Player Settings because the HUD,
  touch controls and menus are laid out for landscape.

## Game Center achievements

Add these under *App Store Connect > your app > Services (Game Center) > Achievements*.

- *Achievable more than once:* **No** for all of them.
- **Image:** 512x512 or 1024x1024 PNG (needed for each one).
- **Points:** 30 achievements totalling **1,000**, exactly Apple's limit, so a new achievement needs points taken from another.
  The points come from `Achievements.cs` (each is a multiple of 5, so the same numbers work as Xbox Gamerscore).
  The quick ones (Car Flippin', Table Flippin', Down with Trees) are worth 10–15; Superstar and Skyline Sprint 100.
- **Already set up in App Store Connect?** Lower the points on the existing ones to match this table before adding
  new ones, or App Store Connect will refuse them for going over 1,000.

| Achievement ID | Reference name / title | Points | Hidden | Pre-earned description | Earned description |
| --- | --- | ---: | --- | --- | --- |
| `houseflippin.achievement.first_flip` | Do a Flip! | 5 | No | Flip anything. | You flipped your first thing. |
| `houseflippin.achievement.flips_100` | Serial Flipper | 10 | No | Flip 100 things. | You flipped 100 things. |
| `houseflippin.achievement.flips_1000` | Flip Tycoon | 25 | No | Flip 1,000 things. | You flipped 1,000 things. |
| `houseflippin.achievement.level_5` | Growth Spurt | 10 | No | Reach level 5. | You reached level 5. |
| `houseflippin.achievement.level_10` | Big Deal | 15 | No | Reach level 10. | You reached level 10. |
| `houseflippin.achievement.combo_5` | Chain Reaction | 10 | No | Flip 5 things in one combo. | You flipped 5 things in one combo. |
| `houseflippin.achievement.speedy` | In a Hurry | 20 | No | Clear a stage in under 5 seconds. | You cleared a stage in under 5 seconds. |
| `houseflippin.achievement.whole_block` | Block Party | 15 | No | Flip every house on the block. | You flipped every house on the block. |
| `houseflippin.achievement.mansion` | Lifestyles of the Flipped | 20 | **Yes** | Flip the Mansion. | You flipped the Mansion. |
| `houseflippin.achievement.factory` | Industrial Revolution | 20 | No | Flip the Factory. | You flipped the Factory. |
| `houseflippin.achievement.stadium` | Home Field Disadvantage | 25 | No | Flip the Stadium. | You flipped the Stadium. |
| `houseflippin.achievement.skyscraper` | Top of the World | 30 | **Yes** | Flip the SkyScraper, the biggest building in town. | You flipped the SkyScraper. |
| `houseflippin.achievement.finished` | City Flipped | 50 | No | Finish Story Mode. | You flipped the whole city, SkyScraper and all! |
| `houseflippin.achievement.quick_flip` | Quick Flip | 75 | No | Finish Story Mode in under 3 minutes. | You finished Story Mode in under 3 minutes. |
| `houseflippin.achievement.superstar` | Superstar | 100 | No | Earn all 48 stars in Story Mode. | You earned all 48 stars. |
| `houseflippin.achievement.time_attack` | Beat the Clock | 25 | No | Score 1,000,000 in one Time Attack run, without twists. | You scored 1,000,000 in Time Attack. |
| `houseflippin.achievement.frenzy` | Flip Out | 25 | No | Score 1,000,000 in one Frenzy run, without twists. | You scored 1,000,000 in Frenzy. |
| `houseflippin.achievement.daily_streak` | Every Day I'm Flippin' | 40 | No | Play the Daily Challenge 7 days in a row. | You played the Daily Challenge 7 days in a row. |
| `houseflippin.achievement.combo_15` | Domino Effect | 50 | No | Flip 15 things in one combo. | You flipped 15 things in one combo. |
| `houseflippin.achievement.photo_finish` | Photo Finish | 50 | **Yes** | Clear a stage with less than 1 second left. | You cleared a stage with less than a second to spare. |
| `houseflippin.achievement.pet_parade` | Pet Parade | 50 | No | Clear a stage with each of the five pets. | You cleared a stage with every pet. |
| `houseflippin.achievement.all_twists` | Total Chaos | 50 | No | Finish a Time Attack or Frenzy run with all five twists on. | You finished a run with every twist on. |
| `houseflippin.achievement.ta_skyscraper` | Skyline Sprint | 100 | No | Flip the SkyScraper in one Time Attack run, without twists. | You flipped the SkyScraper in Time Attack. |
| `houseflippin.achievement.streak_3` | Flip Habit | 15 | No | Play the Daily Challenge 3 days in a row. | You played the Daily Challenge 3 days in a row. |
| `houseflippin.achievement.online_win` | King of the Block | 50 | No | Win an Online Frenzy match. | You won an Online Frenzy match. |
| `houseflippin.achievement.car` | Car Flippin' | 10 | No | Flip a car. | You flipped a car. |
| `houseflippin.achievement.trees` | Down with Trees | 15 | No | Flip 10 trees. | You flipped 10 trees. |
| `houseflippin.achievement.table` | Table Flippin' | 10 | No | Flip a table. | You flipped a table. (╯°□°)╯︵ ┻━┻ |
| `houseflippin.achievement.tidy_room` | Tidy Your Room | 40 | No | Flip 10 pieces of furniture. | You tidied your room. Sort of. |
| `houseflippin.achievement.bus` | Big Wheels | 40 | No | Flip a bus. | You flipped a bus. |

Some achievements also unlock a kid in the game:

| Achievement | Kid it unlocks |
| --- | --- |
| Growth Spurt | Foxy |
| In a Hurry | Bubbles |
| Chain Reaction | Badge |
| Serial Flipper | Porky |
| Block Party | Gummy |
| Big Deal | Kitty Niko |
| Lifestyles of the Flipped | Sunny Niko |
| Top of the World | Glow Niko |
| Flip Tycoon | Rosy Niko |
| City Flipped | Space Badge |

The same IDs in upper case (`FIRST_FLIP`, `FLIPS_100`, ...) are the **Steam** achievement API names.

## Game Center leaderboards

Add these under *Leaderboards*.

- Type: **Classic**.
- Score submission type: **Best score**.
- Localization: English, with the name below.

| Leaderboard ID | Reference name / display name | Score format type | Sort order | Score range | Steam name |
| --- | --- | --- | --- | --- | --- |
| `houseflippin.leaderboard.time_attack` | Time Attack | Integer | High to low | 1 to 10,000,000 | `TimeAttack` |
| `houseflippin.leaderboard.story_time` | Fastest Story | Elapsed time, to the hundredth of a second | Low to high | 1,000 to 1,000,000,000 | `FastestStory` |
| `houseflippin.leaderboard.highest_level` | Biggest Kid | Integer | High to low | 1 to 1,000 | `HighestLevel` |
| `houseflippin.leaderboard.total_flips` | Most Flips | Integer | High to low | 1 to 100,000,000 | `TotalFlips` |
| `houseflippin.leaderboard.frenzy` | Frenzy | Integer | High to low | 1 to 10,000,000 | `Frenzy` |
| `houseflippin.leaderboard.daily` | Daily Challenge | Integer | High to low | 1 to 10,000,000 | Not on Steam (see Daily Goals) |

**Daily Challenge is a Recurring leaderboard,** not Classic: start date any midnight UTC, duration **1 day**,
repeating, so it starts empty every day at the same moment the game's challenge changes (midnight UTC). The
game only sends a score from that day's challenge. Someone who turns their device's clock back gets a
different day's challenge, but the score still lands on today's board; there is no way to stop that without
a server, so treat it as a friendly board.

What each board measures:

- **Time Attack:** most points in one Time Attack run.
- **Fastest Story:** quickest time to finish Story Mode. It is sent in hundredths of a second, which is the Game Center elapsed-time format.
- **Biggest Kid:** highest level reached.
- **Most Flips:** things flipped, all time.
- **Frenzy:** most points in one 2-minute Frenzy run (runs with twists don't count).
- **Daily Challenge:** best score in today's challenge (Game Center only; Steam has **Daily Goals** instead, below).

The score range is optional. It makes Game Center drop impossible scores, so set it.

## In-app purchases (App Store)

Every product is **Non-Consumable**, so it is bought once and restored on a new device.

- *Display name:* 30 characters at most.
- *Description:* 45 characters at most, so these are shorter than the in-game text.
- *Prices:* only a suggestion.

| Product ID | Reference name | Display name | Description (≤ 45 chars) | Suggested price |
| --- | --- | --- | --- | --- |
| `houseflippin.kid.space_cadet` | Kid - Space Cadet | Space Cadet | Play as Space Cadet. | $0.99 |
| `houseflippin.kid.astro_fox` | Kid - Astro Fox | Astro Fox | Play as Astro Fox. | $0.99 |
| `houseflippin.kid.tbot` | Kid - T-Bot | T-Bot | Play as T-Bot, the robot teddy. | $1.99 |
| `houseflippin.kid.space_fish` | Kid - Space Fish | Space Fish | Play as Space Fish, back from orbit. | $0.99 |
| `houseflippin.kid.polka_niko` | Kid - Polka Niko | Polka Niko | Play as Niko in a polka-dot outfit. | $0.99 |
| `houseflippin.kid.xiao_mao` | Kung Fu - Xiao Mao | Xiao Mao | Play as Xiao Mao from the Kung Fu Pack. | $0.99 |
| `houseflippin.kid.xiong` | Kung Fu - Xiong | Xiong | Play as Xiong from the Kung Fu Pack. | $0.99 |
| `houseflippin.kid.jiantou` | Kung Fu - Jiantou | Jiantou | Play as Jiantou from the Kung Fu Pack. | $0.99 |
| `houseflippin.kid.ci` | Kung Fu - Ci | Ci | Play as Ci from the Kung Fu Pack. | $0.99 |
| `houseflippin.kid.dashi` | Kung Fu - Dashi | Dashi | Play as Dashi from the Kung Fu Pack. | $0.99 |
| `houseflippin.pack.kung_fu` | Kung Fu Pack | Kung Fu Pack | All five Kung Fu kids, for less. | $2.99 |
| `houseflippin.pack.space` | Space Pack | Space Pack | All four space kids, for less. | $2.99 |

**How the packs work.** The App Store has no bundles of in-app purchases. The **Kung Fu Pack** and
the **Space Pack** (Space Cadet, Astro Fox, Space Fish and T-Bot; $4.96 bought one by one) are each
their own non-consumable: owning one unlocks all its kids, and each kid can also be bought on
its own. If a player already owns some of a pack's kids, the pack still costs the same. Say so in the
pack's App Store review notes and its promotional text.

Each product also needs:

- A review screenshot. The character screen with that kid showing works.
- A **promotional image** (1024x1024, optional but shown on the App Store when you promote it).
  **House Flippin > Capture Kid Store Art (In-App Purchases)** renders one per product into
  `StoreArt/Kids/`, named after the product ID (`IAP_tbot_1024.png`, `IAP_kung_fu_1024.png`, ...).
- The **Paid Apps** agreement, signed in App Store Connect.

### Purchases in the project (iOS)

Already done in the project:

- **In-App Purchasing 5.6** (`com.unity.purchasing`) is installed. `Assets/Scripts/Store/AppStoreStore.cs`
  uses its `PurchasingController` and asks for every product in `StoreCatalog` as a non-consumable.
- `HOUSEFLIPPIN_IAP` is in the iOS (and Standalone, for the editor) Scripting Define Symbols, which
  compiles it. In the editor, Unity IAP's fake store answers, so the Store screen can be tried there.
- No receipt obfuscator (`AppleTangle`) is needed: Unity IAP 5 uses StoreKit 2, which checks Apple's
  signature on every transaction on the device.
- Never paste App Store Connect API keys or shared secrets into the project.

Still to do on your side:

1. Set the iOS **Bundle Identifier** (above).
2. In Xcode (or the generated project), make sure the **In-App Purchase** capability is on.
3. Each product must be *Ready to Submit* (or approved) in App Store Connect, with the **Paid Apps**
   agreement signed, before the store returns it. The first ones are submitted with an app version.
4. Test with a **Sandbox** tester (*Users and Access > Sandbox*) on a device, then with TestFlight.
   Buy a kid, a pack, then delete and reinstall the app and use **Restore Purchases**.

**The in-game store:** **Store** in the main menu shows every pack and kid one at a time (packs first),
with the App Store's own localized price, a Buy button and **Restore Purchases**, which Apple requires
for non-consumables. A pack cycles through its kids in the preview and says how many you already have.
The character screen also has Buy, Pack and Restore on a locked store kid. Until the store connects,
both say so (*Connecting to the App Store...*), and the Store screen offers **Try again** if it can't.

**How ownership is decided:**

- Only transactions that StoreKit 2 has verified reach the game; one that fails verification is a failed purchase.
- Only product IDs in `StoreCatalog` count.
- Ownership is kept in memory and rebuilt from the App Store at every launch. It is never written to
  the save or settings file, so editing those can't unlock a paid kid, and refunds or a revoked
  Family Sharing purchase take the kid away again.

## Game Center in the project (iOS)

`Assets/Scripts/Online/GameCenter.cs` uses Unity's built-in Social API, so no plugin is needed.

1. Turn on **Game Center** for the app in App Store Connect, and add the achievements and leaderboards above.
2. In Xcode, add the **Game Center** capability.
3. Run on a device signed into Game Center (a Sandbox account works).

When it is running:

- The game signs in at launch.
- Achievements already earned in the save are sent once sign-in works.
- *Leaderboards* and *Achievements* each get an **Open Game Center** button for Apple's own screens.

Unity marks the Social API as obsolete. It still works in this Unity version. Apple's
**GameKit plugin for Unity** (github.com/apple/unityplugins) is the long-term replacement.
`GameCenter.cs` is the only file to change if you switch to it.

## App Privacy (App Store Connect)

*App Store Connect > your app > App Privacy.* Online Frenzy and Unity In-App Purchasing mean the answer is no longer "Data Not Collected". These answers follow what the game sends and the privacy manifests (`PrivacyInfo.xcprivacy`) that the Unity packages in this version ship with: Unity Authentication (Online Frenzy) and **Unity In-App Purchasing 5.6.2** (`Plugins/UnityPurchasing/unitypurchasing.bundle`). Apple expects the label to cover the SDKs inside the app, not only your own code. Check the manifests again whenever you update those packages: they're in each package's `Runtime/` folder.

**Do you or your third-party partners collect data from this app?** Yes.

| Data type (Apple's name) | Why | Purposes | Linked to the user? | Tracking? |
| --- | --- | --- | --- | --- |
| Purchases > **Purchase History** | Unity IAP: which kid packs were bought and restored | App Functionality, Analytics | Yes | No |
| Identifiers > **User ID** | Unity's anonymous player ID (made the first time someone opens Online Frenzy), and the ID Unity IAP uses | App Functionality, Analytics | Yes | No |
| Identifiers > **Device ID** | Unity IAP | App Functionality, Analytics | Yes | No |
| User Content > **Gameplay Content** | Online match data: the display name, kid, position and flips, sent through Unity Relay to the other players | App Functionality | Yes | No |
| Location > **Coarse Location** | Unity's Relay, Lobby and network-quality services use the IP address to pick the nearest server region. The game never asks for location. | App Functionality | Yes | No |
| Usage Data > **Product Interaction** | Unity IAP (store screen and purchase events) | App Functionality, Analytics | Yes | No |
| Usage Data > **Other Usage Data** | Unity Authentication (sign-in events) and Unity IAP | App Functionality, Analytics | Yes | No |
| Diagnostics > **Crash Data** | Unity Authentication | App Functionality | **No** | No |
| Diagnostics > **Other Diagnostic Data** | Unity IAP | Analytics | Yes | No |

- **Purposes** are what the packages' manifests list. "Analytics" here is Unity's, inside its packages: the game itself sends no analytics, and the old built-in Unity Analytics is switched off and removed (see below).
- **Tracking:** No for everything. There are no ads, no ad IDs and no data sharing with data brokers, so the app doesn't need the App Tracking Transparency prompt.
- **Not collected:** contact info (email, name, phone), financial info (Apple handles payment), contacts, precise location, health, browsing history, search history and sensitive info.
  - The Authentication manifest also lists Email Address, Other User Contact Info and Customer Support. Those only apply to username/password and other sign-in methods, which the game doesn't use: it signs in anonymously only. Leave them out.
- **Game Center** and Apple's own payment handling are Apple's services, and Apple's guidance is that you don't declare data only Apple handles. **Unity IAP is a third-party SDK, so its data is declared** (the Purchases, Device ID, Product Interaction and Other Diagnostic Data rows).
- **When data goes out:** Unity IAP starts when the game launches on iOS, to check which kid packs the player owns. Unity Authentication, Lobby and Relay start only when the Online Frenzy screen connects: players who never open it send none of the online rows.
- **Unity Analytics is off:** the built-in Unity Analytics module (`com.unity.modules.unityanalytics`) is removed from `Packages/manifest.json`, and Analytics is switched off in `ProjectSettings/UnityConnectSettings.asset`, so the engine sends no analytics of its own. Leave it off, or these answers and the privacy policy need updating.

**Privacy policy URL:** App Store Connect requires one for every app. Host it on mms-gaming.com and use the draft below.

**Don't put the game in the Kids category.** Apple restricts third-party SDKs from sending data in Kids category apps, and Unity's services would count. A 4+ age rating in a normal category is fine.

### Privacy policy (draft)

Review this before publishing it. It is a starting point, not legal advice. Fill in the contact line yourself.

```
House Flippin' Privacy Policy
Last updated: [date]

House Flippin' is made by MM's Gaming Community LLC ("we"). This policy explains what the game collects.

Playing alone
Story Mode, Time Attack, Frenzy and the Daily Challenge keep your progress on your device. We don't collect it.

Online Frenzy
When you open Online Frenzy, the game uses Unity Gaming Services (by Unity Technologies) to connect you with other players:
- An anonymous player ID that Unity creates for your device. It isn't linked to your name, email or contact details.
- Your display name (your Steam name on Steam, or a randomly generated name), your character, and what you do in the match. These are sent to the other players in your match.
- Your IP address, which Unity's services use to connect you and to pick a nearby server region.
Unity may also collect sign-in and diagnostic information so its services work. See Unity's privacy policy: https://unity.com/legal/privacy-policy
There is no voice or text chat.

Purchases
Extra characters are bought through the App Store on iOS and as DLC through Steam on PC. On iOS, purchases go through Unity In-App Purchasing, which collects your purchase history, an ID for your device, and how you use the store and its diagnostics, so purchases and restores work. We never see or store your payment details.

Achievements and leaderboards
These go through Apple Game Center on iOS and Steam on PC. Their privacy policies cover them.

What we don't do
We don't show ads, sell data, track you across other apps or websites, ask for your location, or collect analytics of our own.

Children
The game is suitable for all ages. We don't knowingly collect personal information from children. The online data above is anonymous and is used only to run matches.

Deleting your data
Uninstalling the game deletes your progress. To have your Unity player ID or Unity's purchase data deleted, contact us at the address below.

Contact
[your support contact]
```

## Steam

**App ID: 5982460.** Steamworks.NET is in the project and `HOUSEFLIPPIN_STEAM` is on for Windows, Mac and Linux,
so the achievement, leaderboard and DLC code is live in desktop builds. The store page is in `STEAM_STORE.md`.

**Windows for Steam or not:** *House Flippin ▸ Build ▸ Windows Build Is for Steam* (ticked by default). It's saved in
`ProjectSettings/HouseFlippinBuild.asset` (`windowsForSteam`), so commit it and CI builds follow it too.
- **On:** Windows builds are Steam builds, as now.
- **Off:** a plain Windows build for another store. `HOUSEFLIPPIN_STEAM` comes out of the defines and `DISABLESTEAMWORKS` goes in,
  so no Steam code runs. After the build, `steam_api64.dll`, `steam_api.dll` and `steam_appid.txt` are deleted from the build folder.
  There are no Steam achievements, leaderboards or DLC, and Online Frenzy uses Unity's generated names.
- Mac and Linux builds are always Steam builds. Windows, Mac and Linux share one defines list, so the defines follow the platform
  you're on: they're updated when you flip the switch, switch platform, or open the project. If a build's defines don't match the
  switch, the build stops, fixes them, and asks you to build again once Unity has recompiled.

- **The App ID** is `SteamManager.AppId` (`Assets/Scripts/Steamworks.NET/SteamManager.cs`) and `steam_appid.txt`
  in the project root. Keep the two the same.
- **Testing in the editor:** have Steam running and signed in to an account that owns the game (or has a
  developer key). `steam_appid.txt` lets the editor talk to Steam without launching through it.
- **Builds started outside Steam** (the CI zips, a build folder you double-click) close and ask Steam to launch
  them, because `steam_appid.txt` isn't in builds. That's Valve's intended check. To run one outside Steam while
  testing, put a copy of `steam_appid.txt` next to the executable. Never upload it in a Steam depot.
- **Without Steam running,** the game still plays: achievements and bests stay in the save and are sent next time,
  and the leaderboards screen asks the player to open Steam.

### Achievements and stats

In *Steamworks > Stats & Achievements*, add one achievement per row in the Game Center table.

**Quickest way:** add the stats below first (the progress bars point at them), then import
`docs/steam/5982460-achievements-definitions.csv` on the Achievements page. It sets every API name, the two
hidden ones and the progress bars. Then fill in each one's display name, description and its two 256x256
icons (earned, and the grey unearned one) from the Game Center table, and publish.

- **API name:** the upper-case ID (`FIRST_FLIP`, ...).
- **Display name and description:** the same as Game Center.
- **Hidden:** set for `MANSION` and `SKYSCRAPER`.

### Stats

In *Steamworks > Stats & Achievements > Stats*, add one stat per row. For every one: **Type** INT, **Set By**
Client, **Increment Only** on, **Default** 0, no max, not aggregated. The game only ever raises a stat, so a
lower number (your level after New Game, say) is never sent. A stat Steamworks doesn't have yet is skipped.

| API name | Display name | From the save |
| --- | --- | --- |
| `TOTAL_FLIPS` | Things flipped | Everything flipped, all time |
| `HIGHEST_LEVEL` | Highest level | The highest level reached |
| `BEST_COMBO` | Best combo | The longest combo |
| `STAGES_CLEARED` | Story stages cleared | Stages with a best time (out of 16) |
| `TOTAL_STARS` | Stars earned | Stars across all stages (out of 48) |
| `BUILDING_KINDS` | Kinds of building flipped | Different kinds of building flipped |
| `BEST_TIME_ATTACK` | Best Time Attack score | The best 3-minute run |
| `BEST_FRENZY` | Best Frenzy score | The best 2-minute run |
| `DAILY_GOALS` | Daily Challenge goals beaten | Daily goals beaten, all time |
| `BEST_DAILY_STREAK` | Longest Daily Challenge streak | Days in a row |
| `ONLINE_WINS` | Online Frenzy wins | Online matches won outright |
| `PETS_TAKEN` | Pets taken through a stage | Different pets a story stage was cleared with (out of 5) |
| `TREES_FLIPPED` | Trees flipped | Trees flipped, all time |
| `FURNITURE_FLIPPED` | Furniture flipped | Pieces of furniture flipped, all time |

**Progress bars:** in each achievement below, set **Progress Stat** to the stat and the range from 0 to the max.
Steam then shows how close the player is ("37 / 100"). The game unlocks the achievement itself at the same number.

| Achievement | Stat | Max |
| --- | --- | ---: |
| `FLIPS_100` | `TOTAL_FLIPS` | 100 |
| `FLIPS_1000` | `TOTAL_FLIPS` | 1000 |
| `LEVEL_5` | `HIGHEST_LEVEL` | 5 |
| `LEVEL_10` | `HIGHEST_LEVEL` | 10 |
| `COMBO_5` | `BEST_COMBO` | 5 |
| `SUPERSTAR` | `TOTAL_STARS` | 48 |
| `TIME_ATTACK` | `BEST_TIME_ATTACK` | 1000000 |
| `FRENZY` | `BEST_FRENZY` | 1000000 |
| `DAILY_STREAK` | `BEST_DAILY_STREAK` | 7 |
| `COMBO_15` | `BEST_COMBO` | 15 |
| `PET_PARADE` | `PETS_TAKEN` | 5 |
| `STREAK_3` | `BEST_DAILY_STREAK` | 3 |
| `TIDY_ROOM` | `FURNITURE_FLIPPED` | 10 |
| `TREES` | `TREES_FLIPPED` | 10 |

Stats are set on the device whenever they change, and uploaded to Steam at most every 30 seconds and when the
game closes (Valve limits how often a game may upload). Like the leaderboards, they're sent from the player's PC,
so treat them as for fun.

**Publish:** after adding stats or changing achievements, press *Publish* on the Steamworks page. Steam ignores
unpublished stats, and `GetStat` fails until they're published.

### Leaderboards

The game creates them on first use with the right sort order. You can also make them in
*Stats & Achievements > Leaderboards*:

| Name | Sort method | Display type |
| --- | --- | --- |
| `TimeAttack` | Descending | Numeric |
| `FastestStory` | Ascending | Time (milliseconds) |
| `HighestLevel` | Descending | Numeric |
| `TotalFlips` | Descending | Numeric |
| `Frenzy` | Descending | Numeric |
| `DailyGoals` | Descending | Numeric |

**Daily Goals** is Steam's daily board: Daily Challenge goals beaten, all time. Steam boards can't reset each
day the way Game Center's recurring board does, so a day's score would stay on top forever; a running count of
goals rewards coming back every day instead. It's posted after each Daily Challenge run. The in-game
Leaderboards screen shows Daily Goals on PC and Daily Challenge on iOS. If you already made a `Daily` board in
Steamworks, delete it: the game no longer posts to it.

Fastest Story is uploaded in milliseconds on Steam. The game converts it.

### Paid kids (DLC)

1. Create one **DLC** app per paid kid. That is ten: Space Cadet, Astro Fox, T-Bot, Space Fish, Polka Niko,
   and the five Kung Fu kids. Use the names and descriptions from the App Store table. The 1024x1024
   pictures from Capture Kid Store Art work for each DLC's library art and store page.
   Name each DLC and bundle with the game's name first, so it reads right in a player's library:

   | Product ID | Steam DLC name |
   | --- | --- |
   | `houseflippin.kid.space_cadet` | House Flippin' - Space Cadet |
   | `houseflippin.kid.astro_fox` | House Flippin' - Astro Fox |
   | `houseflippin.kid.tbot` | House Flippin' - T-Bot |
   | `houseflippin.kid.space_fish` | House Flippin' - Space Fish |
   | `houseflippin.kid.polka_niko` | House Flippin' - Polka Niko |
   | `houseflippin.kid.xiao_mao` | House Flippin' - Xiao Mao |
   | `houseflippin.kid.xiong` | House Flippin' - Xiong |
   | `houseflippin.kid.jiantou` | House Flippin' - Jiantou |
   | `houseflippin.kid.ci` | House Flippin' - Ci |
   | `houseflippin.kid.dashi` | House Flippin' - Dashi |
   | `houseflippin.pack.kung_fu` (bundle) | House Flippin' - Kung Fu Pack |
   | `houseflippin.pack.space` (bundle) | House Flippin' - Space Pack |

   **DLC descriptions** (the same text works for the short description and *About This Content*):

   | DLC | Description |
   | --- | --- |
   | Space Cadet | Couldn't go to space camp, so space came to the suburbs. Play as Space Cadet in a teddy space suit and flip the whole city from orbit height. Cosmetic only: every kid plays the same. Requires House Flippin'. |
   | Astro Fox | Grounded on Earth. Literally. Play as Astro Fox, the space fox who'd rather be flipping houses than stuck on the launch pad. Cosmetic only: every kid plays the same. Requires House Flippin'. |
   | T-Bot | A robot teddy with a single setting: flip. Play as T-Bot and send houses, shops and skyscrapers tumbling. Cosmetic only: every kid plays the same. Requires House Flippin'. |
   | Space Fish | Too puffy for the pool, so she tried orbit instead. Splashdown was rough. Play as Space Fish, back from space and puffed up about it. Cosmetic only: every kid plays the same. Requires House Flippin'. |
   | Polka Niko | Dressed up for a party nobody invited her to. Play as Niko in her polka-dot party outfit and flip the party to her. Cosmetic only: every kid plays the same. Requires House Flippin'. |
   | Xiao Mao | Skipped nap time. Every ounce of that crankiness goes into kung fu flips. Play as Xiao Mao from the Kung Fu Pack. Cosmetic only: every kid plays the same. Requires House Flippin'. |
   | Xiong | Big bear energy, tiny patience. Play as Xiong from the Kung Fu Pack and flip anything that gets in the way. Cosmetic only: every kid plays the same. Requires House Flippin'. |
   | Jiantou | Practised one move for a month. It's a flip. Play as Jiantou from the Kung Fu Pack. Cosmetic only: every kid plays the same. Requires House Flippin'. |
   | Ci | Banned from the trampoline. Found something bigger to flip. Play as Ci from the Kung Fu Pack. Cosmetic only: every kid plays the same. Requires House Flippin'. |
   | Dashi | The grumpiest kid in town. Has flipped it all, twice. Play as Dashi from the Kung Fu Pack. Cosmetic only: every kid plays the same. Requires House Flippin'. |

   **Bundles:** set the **bundle discount to 40%**. That matches the App Store packs ($2.99 for about $4.95 of
   kids). Steam takes the discount off the total of the DLC inside, and a player who already owns some kids
   pays only for the rest, with the discount still applied.

   | Bundle | Description |
   | --- | --- |
   | Kung Fu Pack | All five Kung Fu kids for less: Xiao Mao, Xiong, Jiantou, Ci and Dashi. Already own some? You only pay for the rest. Cosmetic only: every kid plays the same. Requires House Flippin'. |
   | Space Pack | All four space kids for less: Space Cadet, Astro Fox, Space Fish and T-Bot. Already own some? You only pay for the rest. Cosmetic only: every kid plays the same. Requires House Flippin'. |

   **Bundle graphics:** run **House Flippin > Capture Bundle Store Art (Steam)** in Unity. It writes eight PNGs
   to `StoreArt/Bundles/` (git-ignored), four per pack at exactly Steam's sizes: package header 1414x464,
   header capsule 920x430, small capsule 462x174 and main capsule 1232x706. Each has the logo, the pack's name
   and its kids mid-flip on the title's sky. Upload them in each bundle's *Graphical Assets*.

2. Create a **Steam bundle** called *Kung Fu Pack* holding the five Kung Fu DLC, and one called
   *Space Pack* holding Space Cadet, Astro Fox, Space Fish and T-Bot. Steam prices a bundle
   for what the player doesn't own yet, so owners of some kids pay less.
3. Put the DLC app IDs in `DlcAppIds` in `Assets/Scripts/Steam/SteamStore.cs`, keyed by the product IDs above.
   - The Kung Fu Pack's and Space Pack's bundle IDs go in `BundleIds`.
   - Buying the pack opens its store page in the overlay.
   - Owning it means owning its five DLC.
4. Add `HOUSEFLIPPIN_STEAM` to the Windows/Mac scripting defines once Steamworks.NET is in (see MILESTONE3.md).

Ownership on Steam is `SteamApps.BIsDlcInstalled`, checked live and never saved.

## What the leaderboards are, and are not

Scores are worked out on the player's device and sent from there. That is how Game Center and
Steam leaderboards work without a game server. A determined cheater can post a fake score.

- The score ranges above, Game Center's own checks, and removing entries by hand from App Store
  Connect / Steamworks are the tools for that.
- Treat the boards as for fun. Never tie a prize to them.
