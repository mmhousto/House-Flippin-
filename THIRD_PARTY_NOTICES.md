# Third-party notices

Every third-party asset in the project, and the license it's used under. **This is a first draft:**
anything marked _to confirm_ is a guess from the folder name and must be checked against where it was
actually bought or downloaded (the Asset Store's "My Assets" page shows the license for Asset Store
packs) before release. Assets the shipped game doesn't use can be deleted rather than listed.

| Asset | Folder | Used in the game | License | Checked |
|---|---|---|---|---|
| Lilita One font (Juan Montoreano) | `Assets/Fonts/LilitaOne` | Yes: all text | SIL Open Font License 1.1 (`OFL.txt` in the folder) | Yes |
| Liberation Sans (Red Hat; TextMesh Pro's default font) | `Assets/TextMesh Pro/Fonts` | Fallback only | SIL Open Font License 1.1 (`LiberationSans - OFL.txt`) | Yes |
| Starter Assets: Third Person (Unity) | `Assets/StarterAssets` | Yes: player controller and input | Unity Companion License (`license.txt` in the folder) | Yes |
| SimplePoly City: Low Poly Assets (VenCreations) | `Assets/SimplePoly City - Low Poly Assets` | Yes: buildings, roads, props, trees | Unity Asset Store Standard EULA | _to confirm_ |
| Animals FREE (ithappy) | `Assets/ithappy` | Yes: pets | Unity Asset Store Standard EULA | _to confirm_ |
| Niko & Capyta (SKULLVERTEX) | `Assets/Niko&Capyta` | Yes: characters | Unity Asset Store Standard EULA | _to confirm_ |
| Teddy Kid Suit (SKULLVERTEX) | `Assets/TeddySuitKid` | Yes: characters | Unity Asset Store Standard EULA | _to confirm_ |
| Teddy Kid Suit 2099 (SKULLVERTEX) | `Assets/TeddySuitKid2099` | Yes: characters | Unity Asset Store Standard EULA | _to confirm_ |
| Kung Fu Pack (SKULLVERTEX) | `Assets/Kung Fu Pack` | Yes: paid characters (loaded by the character setup) | _to confirm_ | _to confirm_ |
| Floreswa | `Assets/Floreswa` | Not referenced by GameScene or the prefabs | _to confirm_ | _to confirm_ |
| Suburban Structure Kit (Ferocious Industries) | `Assets/Suburban Structure Kit` | Yes: 2 of its assets are used in GameScene | _to confirm_ | _to confirm_ |
| SimplePoly: Town Pack | `Assets/SimplePoly - Town Pack` | Not used (Built-in materials) | _to confirm_ | _to confirm_ |
| Low Poly City Asset Pack | `Assets/LowPolyCityAssetPack` | Not used (Built-in materials) | _to confirm_ | _to confirm_ |
| Music: "Friendly Town" and "Adventure Game Loop" (Cyberwave-Orchestra) | `Assets/Audio/Pixabay/Music` | Yes: menu and gameplay music | Pixabay Content License (free for use in a game; no attribution required, credited anyway; not to be redistributed as standalone files) | Yes |
| Sound effects (Universfield) | `Assets/Audio/Pixabay/SFX` | Yes: flip, crash, grow, success, fail, tick, bonk and menu click | Pixabay Content License | Yes |
| "Do a Flip" voice lines (recorded by Morgan Houston) | `Assets/Audio` | Yes: big flips | Original, owned by the developer | Yes |

The in-game **Credits** screen (`Assets/Scripts/Core/Credits.cs`) lists the same assets; keep the two in step.

## Notes
- The Unity Asset Store Standard EULA allows the assets in a shipped game but not redistributing them
  as assets, so the repository should stay private (or the packs left out of a public one).
- The Unity Companion License covers use with Unity only, which the game is.
- The SIL Open Font License lets the font ship with the game; keep `OFL.txt` with it and don't sell the
  font on its own.
- Game Center, StoreKit and Steamworks are platform services, not bundled assets; Steamworks.NET (MIT)
  will need a line here once it's added.
