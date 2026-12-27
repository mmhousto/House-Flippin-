# Steam store page: House Flippin'

What to enter in each section of **Steamworks > your app > Edit Store Page**, in the order Steamworks shows
them. Text in boxes is ready to paste. Achievements, leaderboards and DLC setup are in `STORES.md` (Steam section).

> **App ID 5982460.** Steamworks.NET is in and switched on, so Steam Achievements and Leaderboards work once
> they're created in Steamworks (the IDs are in `STORES.md`, Steam). Test them with Steam running before you tick
> those features.

## Basic Info

| Field | Enter |
| --- | --- |
| Name | House Flippin' |
| Developer | Morgan Houston |
| Publisher | MM's Gaming Community LLC |
| Franchise | Leave empty |
| Website | Your game's page on mms-gaming.com, if it has one |
| Release date | **Coming soon** (or a quarter, such as "Q1 2027", once you know it) |
| Supported OS | **Windows** and **Linux + SteamOS** (CI builds both). Leave macOS unticked: there's no Mac build yet. |
| Supported languages | **English:** Interface ✔, Full Audio ✖, Subtitles ✖. The only voice line is "Do a Flip!", so full audio doesn't apply. |

## Description

**Short description** (max 300 characters; this is 251):

```
Flip houses. Literally. Grab anything from a dollhouse to a skyscraper and send it flying. Every flip grows
you bigger, so you can flip bigger things. Race the clock, chase three stars, take on the Daily Challenge,
and battle up to 3 friends in Online Frenzy.
```

**About This Game** (Steam formatting; paste as is):

```
[h2]Do a flip![/h2]
Start small in your own front room, flipping dollhouses. Every flip earns XP, and every level makes you bigger. Soon you're flipping backyard sheds, then the house next door, then the whole block. Keep going and you'll be flipping coffee shops, high rises, the Stadium, and finally the tallest SkyScraper in the city.

[h2]Story Mode[/h2]
[list]
[*]16 stages, from Home Sweet Home to Top of the World, each against a one-minute clock
[*]Earn up to three stars on every stage by beating its target times (48 in all)
[*]Chain flips into combos for big XP
[/list]

[h2]Ways to play again[/h2]
[list]
[*][b]Time Attack:[/b] flip as much as you can in 3 minutes, starting from scratch
[*][b]Frenzy:[/b] start at level 4 and flip non-stop for 2 minutes while the city rebuilds around you
[*][b]Daily Challenge:[/b] a new run every day, the same for everyone, with a goal to beat and a streak to keep
[*][b]Twists:[/b] unlock Low Gravity, Speedy, Bouncy, Mega Flips and Giant with your stars, and mix them however you like
[/list]

[h2]Online Frenzy[/h2]
[list]
[*]Up to 4 players, one town, two minutes: most points wins
[*]Quick Match into a game, or host a private one and share the code
[*]Join mid-match, and if the host leaves, the match carries on
[*]A live leaderboard shows who's on top
[/list]

[h2]Kids and pets[/h2]
Play as Niko, Koko and a growing crew of kids, from teddy suits to space suits. Unlock more by earning achievements, and bring a pet along: Biscuit, Mittens, Nugget, Waddles or Stripes.

[h2]Features[/h2]
[list]
[*]Full controller support (Xbox, PlayStation and Switch Pro), plus keyboard and mouse
[*]18 Steam Achievements
[*]Steam Leaderboards for Time Attack, Frenzy, Daily Challenge goals, Fastest Story, Highest Level and Total Flips
[*]Settings for screen shake, screen flashes and hold-to-flip
[/list]
```

Keep the Achievements and Leaderboards lines once they're created in Steamworks and tested.

**Optional extras:** GIFs between sections. Five are ready; see *Graphical Assets* below for which goes where.

## Graphical Assets

**House Flippin > Capture Store Art** renders all of these into `StoreArt/` at 2x. Scale each one to 50%
for upload.

| Steam asset | Upload size | File from Capture Store Art |
| --- | --- | --- |
| Header capsule | 920 x 430 | `Steam_Header_1840x860` |
| Small capsule | 462 x 174 | `Steam_SmallCapsule_924x348` |
| Main capsule | 1232 x 706 | `Steam_MainCapsule_2464x1412` |
| Vertical capsule | 748 x 896 | `Steam_VerticalCapsule_1496x1792` |
| Library capsule | 600 x 900 | `Steam_LibraryCapsule_1200x1800` |
| Library hero | 3840 x 1240 | `Steam_LibraryHero_3840x1240` (already full size) |
| Library logo | 1280 x 720, transparent PNG | `Steam_LibraryLogo_1280x720` (already full size) |
| Library header | 920 x 430 | Same as the header capsule |

Steam rejects capsules with review quotes, award badges or "Coming Soon" text on them. Store Art has none.

**Screenshots:** upload at least 5 at 1920 x 1080, all gameplay. Steam asks that the first four show the game
being played, not menus or art. Ten are ready in `Recordings/Steam/Screenshots/` (git-ignored), taken from the trailer clips.
Upload them in this order:

| # | File | Shows |
| --- | --- | --- |
| 1 | `01_Stadium_DoAFlip.png` | The bear flipping the Stadium, with a big "DO A FLIP!" |
| 2 | `02_Building_Tips_Over.png` | A red house tipping over the bear just after a level up |
| 3 | `03_Bookstore_Combo.png` | The bookstore flipping mid-combo (+90,000 XP, combo x3) |
| 4 | `04_TimeAttack_LevelUp.png` | Niko levelling up in Time Attack, with a score and combo |
| 5 | `05_Yellow_Building_Flip.png` | A yellow apartment going over in town |
| 6 | `06_Town_Flip.png` | A house flying across the road past a car and the pet |
| 7 | `07_HighRise_Flip.png` | Flipping a high rise downtown |
| 8 | `08_Dollhouse_Start.png` | Level 1: flipping the dollhouse indoors (Start small) |
| 9 | `09_Three_Stars.png` | A three-star stage clear card after the Stadium |
| 10 | `10_Twists_Menu.png` | The Twists menu (keep it last: it's a menu) |

**GIFs for the description** (optional): five loops in `Recordings/Steam/GIFs/`, 616 px wide (Steam's
description width), all under 3 MB. Upload them in *Edit Store Page > Description* with the image button,
and Steam inserts an `[img]` tag where your cursor is. Suggested places in About This Game:

| File | Put it under | Shows |
| --- | --- | --- |
| `1_Do_A_Flip.gif` | "Do a flip!" | Flipping the dollhouse at level 1 |
| `2_Grow_Bigger.gif` | "Do a flip!" (after the paragraph) | A level up, then a house tipping over |
| `3_City_Combo.gif` | "Story Mode" | The bookstore combo downtown |
| `5_Time_Attack.gif` | "Ways to play again" | Niko flipping an apartment in Time Attack |
| `4_Stadium.gif` | "Features" or the end | The Stadium flip |

## Trailers

- Upload `Recordings/HouseFlippin_Trailer.mp4` (1080p30 H.264, AAC, 40 s). Steam re-encodes it. For the best
  quality, Steam asks for the highest-bitrate file you have, so this one is fine.
- Steam plays the first trailer in the store page's top slot. Leave it unmarked as *mature content*.
- For the thumbnail, pick a frame with a big flip, not the end card.

## YouTube

**Title:** House Flippin' Gameplay Trailer

**Description** (paste; swap in the links you have):

```
Flip houses. Literally. 🏠➡️🙃

In House Flippin', you start small, flipping dollhouses in your front room. Every flip earns XP and makes you bigger, so soon you're flipping sheds, the house next door, coffee shops, high rises, the Stadium, and finally the tallest skyscraper in the city.

🏠 Story Mode: 16 stages, each against a one-minute clock, with 3 stars to earn on every one
⏱️ Time Attack, Frenzy and a new Daily Challenge every day
🌐 Online Frenzy: up to 4 players, one town, most points wins
🌀 Twists: Low Gravity, Bouncy, Giant and more
🧒 Unlock kids and bring a pet along
🎮 Full controller support

Wishlist on Steam: https://store.steampowered.com/app/5982460/

Made by MM's Gaming Community LLC
https://mms-gaming.com

#HouseFlippin #IndieGame #PhysicsGame #IndieDev #GameTrailer #MadeWithUnity
```

- **Thumbnail:** a frame with a big flip (the Stadium "DO A FLIP!" works), not the end card.
- **Settings:** Category *Gaming*. "Made for kids": **No**. The game is all-ages, but the trailer is marketing aimed at a general audience, and "Made for kids" turns off comments and end screens.
- **End screen:** link a playlist or your channel; add a link to the Steam page once your channel can use external links.
- The trailer was cut before Online Frenzy. Keep the Online Frenzy line only if you're happy to describe more than the video shows, or recut it with an online clip.

## Rating and content survey

Answer from what the game has:

- **Violence:** none against people or animals. The only destruction is cartoon buildings flipping over and
  scattering blocks. Nobody is hurt.
- **Blood/gore, nudity, sexual content, drugs, alcohol, gambling, mature language:** none. The bar in Night
  Out is a building model only.
- **Online interaction between players:** yes, in **Online Frenzy** (up to 4 players, matched by Unity
  Multiplayer Services). Players see each other's kids and display names (the Steam persona name), and nothing
  else: there's **no voice or text chat** and no way to send messages, images or anything else. Names are
  shown as plain text (letters, digits and a few marks, 16 characters at most). If Steam asks whether the game
  has unmoderated user-generated content, the honest answer is that player names are the only thing one player
  shows another.
- **User-generated content:** none apart from those display names (no level editor, uploads or sharing).
- **In-game purchases:** paid kids are Steam DLC (cosmetic only, no gameplay advantage). There are no loot
  boxes or random rewards.
- **AI-generated content disclosure:** Steam asks whether AI tools were used to make the game's content.
  Your answer is your call. For reference: the art, models, music and sound come from the Asset Store,
  Pixabay and your own voice recording; code and docs were written with Claude Code's help.

## System Requirements

These are estimates for a Unity 6 URP game of this size. **Check them on a low-end machine before release.**

| | Minimum | Recommended |
| --- | --- | --- |
| OS | Windows 10 64-bit | Windows 11 64-bit |
| Processor | Dual core, 2.5 GHz (Intel Core i3 / AMD Ryzen 3) | Quad core, 3 GHz (Core i5 / Ryzen 5) |
| Memory | 4 GB RAM | 8 GB RAM |
| Graphics | DirectX 11, 2 GB VRAM (GTX 750 Ti / RX 560 / Intel Iris Xe) | DirectX 12, 4 GB VRAM (GTX 1060 / RX 580) |
| Storage | The size of the release build folder, rounded up (check the Windows zip from CI) | Same |

**Linux + SteamOS:** Ubuntu 22.04 or newer / SteamOS 3, with a Vulkan-capable GPU and the same specs as Windows.

## Tags, genre and features

**Genre:** Casual, Action, Indie.

**Tags** (Steam allows 20; the first ones carry the most weight):
Casual, Physics, Destruction, Arcade, Funny, Cute, Colorful, Family Friendly, Score Attack, Time Attack,
3D, Cartoony, Stylized, Singleplayer, Online PvP, Multiplayer, Action, Controller, Replay Value, Indie.

(Short and Relaxing were dropped to make room for the online tags; Online PvP fits a 4-player score race.)

**Store features** (under *Edit Store Page > Features*, and the Steamworks settings each one needs):

| Feature | Tick? |
| --- | --- |
| Single-player | Yes |
| Online PvP | Yes (Online Frenzy, 2–4 players) |
| Cross-Platform Multiplayer | Leave unticked unless you test Steam players matching iOS players (the same build version can meet online) |
| Full controller support | Yes (see below) |
| Steam Achievements | Yes, once they're created in Steamworks |
| Steam Leaderboards | Yes, once tested (the game creates the boards on first use) |
| Stats | Yes, once the stats in `STORES.md` are added and published |
| Steam Cloud | Optional: set up Auto-Cloud below, then tick it |
| Family Sharing | Leave on (the default) |

## Controller support

**Answer: Full Controller Support, without the Steam Input API.**

The game reads controllers directly through Unity's Input System, not through Steam Input. Everything works
on a controller: every menu, the store, options, the pause menu and the game-over buttons. The only text entry is
the Online Frenzy join code, and that screen has its own on-screen keys (the left face button deletes, the top one
joins), so Steam's on-screen keyboard isn't needed. Button prompts follow the controller in use:

| Controller | Prompts shown |
| --- | --- |
| Xbox (and anything Steam Input presents as one, such as Steam Deck) | A / RB / Y / Menu |
| PlayStation (DualShock 4, DualSense) | Cross / R1 / Triangle / Options |
| Switch Pro | B / R / X / + |
| Keyboard and mouse | Enter / E / R / Esc |

In the Steamworks controller survey:

- **Full Controller Support:** Yes
- **Xbox controllers:** Supported
- **PlayStation controllers:** Supported, with PlayStation prompts
- **Steam Input API:** No
- **Uses Steam Input for PlayStation / Switch controllers:** **opt out**. The game handles them itself, and its
  PlayStation and Switch prompts are only shown when it sees those controllers directly. With Steam Input on,
  Steam presents them as an Xbox controller, so the prompts would read A/RB instead of Cross/R1.
- **Requires a keyboard for text input:** No

**Test before you submit:** on Steam with a DualSense and an Xbox controller, start from the main menu
and get through the whole game without touching the mouse. Check the prompts match each controller. On a
Steam Deck (or at 1280 x 800), check the text is readable for Valve's Deck review.

## Steam Cloud (optional)

Saves are three small files in Unity's data folder: `save.json`, `settings.json` and `bindings.json`.
Auto-Cloud syncs them with no code change. In *Steamworks > Application > Steam Cloud*:

1. Byte quota per user: 1 MB. Number of files per user: 10.
2. Add an Auto-Cloud root for each OS:

| OS | Root | Subdirectory | Pattern |
| --- | --- | --- | --- |
| Windows | WinAppDataLocalLow | `MorganHouston/House Flippin'` | `*.json` |
| Linux | LinuxXdgConfigHome | `unity3d/MorganHouston/House Flippin'` | `*.json` |

The folder names come from *Company Name* and *Product Name* in Player Settings. If you change either one,
change these too, or players' saves stop syncing. Paid kids are never in the save (ownership is checked on
Steam each time), so the cloud can't grant DLC.

## Pricing

Set in *Steamworks > Pricing*. Pick a base price in USD and accept Steam's suggested regional prices. Add
the DLC prices from `STORES.md` (the suggested $0.99 per kid matches iOS).
