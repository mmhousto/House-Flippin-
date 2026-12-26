# Steam store page: House Flippin'

What to enter in each section of **Steamworks > your app > Edit Store Page**, in the order Steamworks shows
them. Text in boxes is ready to paste. Achievements, leaderboards and DLC setup are in `STORES.md` (Steam section).

> **Before you tick Steam features:** Steam Achievements and Steam Leaderboards only work once Steamworks.NET is in
> the project and `HOUSEFLIPPIN_STEAM` is defined (see `STORES.md`, Steam). Steam is still on hold in the roadmap,
> so do that before release, or leave those two boxes unticked.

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

**Short description** (max 300 characters; this is 230):

```
Flip houses. Literally. Grab anything from a dollhouse to a skyscraper and send it flying. Every flip grows
you bigger, so you can flip bigger things. Race the clock, chase three stars, and take on a new Daily
Challenge every day.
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

[h2]Kids and pets[/h2]
Play as Niko, Koko and a growing crew of kids, from teddy suits to space suits. Unlock more by earning achievements, and bring a pet along: Biscuit, Mittens, Nugget, Waddles or Stripes.

[h2]Features[/h2]
[list]
[*]Full controller support (Xbox, PlayStation and Switch Pro), plus keyboard and mouse
[*]15 Steam Achievements
[*]Steam Leaderboards for Time Attack, Frenzy, the Daily Challenge, Fastest Story, Highest Level and Total Flips
[*]Settings for screen shake, screen flashes and hold-to-flip
[/list]
```

Only keep the Achievements and Leaderboards lines if Steamworks is switched on at release.

**Optional extras:** Steam lets you put animated GIFs or images between sections (up to 616 px wide). Short
clips from the trailer work well under "Do a flip!" and "Ways to play again". Export them at 616 px wide.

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

**Screenshots:** upload at least 5 at 1920 x 1080, all gameplay (Steam asks that the first four show the game
being played, not menus or art). Good moments from the trailer clips:

1. A flip mid-air with "DO A FLIP!" and debris (The Whole Block)
2. The bear towering over the town, mid-combo
3. The girl in Time Attack with the timer and a combo showing
4. The Stadium flip
5. A stage-clear card with three stars
6. The Twists menu, or the Daily Challenge screen
7. A high-rise flip downtown

## Trailers

- Upload `Recordings/HouseFlippin_Trailer.mp4` (1080p30 H.264, AAC, 40 s). Steam re-encodes it. For the best
  quality, Steam asks for the highest-bitrate file you have, so this one is fine.
- Steam plays the first trailer in the store page's top slot. Leave it unmarked as *mature content*.
- For the thumbnail, pick a frame with a big flip, not the end card.

## Rating and content survey

Answer from what the game has:

- **Violence:** none against people or animals. The only destruction is cartoon buildings flipping over and
  scattering blocks. Nobody is hurt.
- **Blood/gore, nudity, sexual content, drugs, alcohol, gambling, mature language:** none. The bar in Night
  Out is a building model only.
- **User-generated content, chat or online interaction between players:** none.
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
3D, Cartoony, Stylized, Singleplayer, Action, Controller, Replay Value, Short, Indie, Relaxing.

**Store features** (under *Edit Store Page > Features*, and the Steamworks settings each one needs):

| Feature | Tick? |
| --- | --- |
| Single-player | Yes |
| Full controller support | Yes (see below) |
| Steam Achievements | Only with Steamworks switched on |
| Steam Leaderboards | Only with Steamworks switched on |
| Steam Cloud | Optional: set up Auto-Cloud below, then tick it |
| Family Sharing | Leave on (the default) |

## Controller support

**Answer: Full Controller Support, without the Steam Input API.**

The game reads controllers directly through Unity's Input System, not through Steam Input. Everything works
on a controller: every menu, the store, options, the pause menu and the game-over buttons. There's no text entry,
so no on-screen keyboard is needed. Button prompts follow the controller in use:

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
