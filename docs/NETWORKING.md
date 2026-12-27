# Online Frenzy: networking decision record

Online Frenzy puts up to 4 players in the same town for a 2:00 Frenzy match. The player with the most points wins. A live leaderboard sits under the XP bar during the match, and the results card shows the final standings.

## Stack

| Part | Choice | Why |
|---|---|---|
| Finding and joining matches | **Unity Multiplayer Services** (`com.unity.services.multiplayer` 2.6.0): Sessions over **Relay** | Quick Match, Host with a code, Join with a code. Relay means nobody opens ports and no dedicated server is needed. |
| Moving data | **Netcode for GameObjects** 2.14.0, with named custom messages only | NGO 3.x pulls in Entities (`com.unity.netcode`). The game needs neither NetworkObjects nor scene sync (see below). |
| Who decides | **The host** (client-hosted listen server) | One player's game is the authority for the roster, the clock, every flip's score and when things come back. |
| Sign-in | Unity Authentication, anonymous | Needed by Sessions. No account and no personal data. The display name is the Steam persona name, or Unity's generated name without its `#1234`. |

The roadmap's first plan was distributed authority. It was dropped because scores need one referee: with distributed authority every client owns its own state, so a modified client could award itself points. With 4 players, the host's upload is not a problem.

## Why messages instead of NetworkObjects

The game reloads its one scene between the menus and play (`GameFlow`). Each screen already runs the town's physics, so a flip goes over the network as **"thing 42 was flipped from here, this hard, rolling left"**, not as a moving building. As a result:

- there are no network prefabs to register, no prefab-hash mismatches and no NetworkObjects to lose across a scene reload;
- each machine runs its own physics, so flipped things can land slightly differently on each screen. Scores don't depend on where things land, and the host brings every thing home after 15 s, so the screens never drift far apart;
- the NetworkManager is created in code (`OnlineFrenzy.EnsureNetworkManager`), kept across scene loads, with scene management off.

`OnlineTown` numbers every `Flippable` in the scene's hierarchy order, the same on every machine. A fingerprint of the names, house numbers and count goes in the hello, so a different build is turned away ("different version").

## Flow

1. **Lobby:** the client connects and sends `Hello` (protocol version, town fingerprint, name, kid and a random 16-byte secret). The host checks it, adds the player and broadcasts the `Roster`. A connection that sends no hello within 10 s is dropped.
2. **Start** (host, 2+ players): phase `Loading`. Everyone reloads into the town and sends `Ready`. The session stays open: players can still join (see below).
3. **Countdown:** once everyone is ready (or after 20 s), the host sets `StartAt = now + 3` and `EndAt = StartAt + 120` on the network clock (`NetworkManager.ServerTime`). Each screen counts down to the same moment.
4. **Playing:** a player flips something. It flies on their screen at once, and they send `Flip`. The host checks it, scores it with the same `FlipScoring` as solo Frenzy (per-player combo, repeat flips worth less), sends `FlipResult` back and `Flipped` to the others, who launch it with `CanFlip.LaunchRemote`. Each player sends a `Pose` about 10 times a second, and the host relays them all as `Poses`. Other players are collider-free ghosts with name tags (`RemoteKids`), drawn 0.15 s behind so they move smoothly.
5. **Results:** at `EndAt` plus 0.5 s grace, the host sends the final standings. The host chooses **Play Again** or **Lobby** (Lobby unlocks the session); the other players can **Leave**.

A client leaving is removed from the standings. The host leaving hands the match to someone else (see below).

## Joining mid-match

Quick Match and Join with Code work at any point in a match, up to 4 players. A player who joins mid-match:

- gets the roster, sees a phase other than the lobby, and loads the town on their own;
- starts from zero at Frenzy's starting size, and plays whatever is left of the host's clock. During `Loading` the host also waits for them, but the 20 s timeout isn't extended.

Things already lying flipped on the others' screens are still standing on the joiner's screen until the host brings them back (15 s at most). Scores don't depend on that.

## Host migration

Sessions are created (and joined) with `WithHostMigration`, so any player can take over:

1. **While hosting**, the host saves the town's state every 2 s for a possible successor (`OnlineMatch.SaveThings`: which things are down, how often they've been flipped, and for how long). The session stores this as Lobby migration data.
2. **When the host goes away** (leaves, quits or drops), the session picks a new host and restarts Relay on it. Every other player sees the disconnect and shows "The host left. Switching to a new host...". This is told apart from a refusal because refusals carry an `HF:` reason. The match clock keeps running: start and end times are moved onto this machine's clock while there's no host, then onto the new host's clock.
3. **The new host** rebuilds the match from the last roster it received (scores, flips, phase, clock) plus the saved town (`OnlineMatch.Restore`). It keeps everyone else's place for 20 s.
4. **The others reconnect** to the new host on their own and say hello again. A player gets their place and score back only if their secret matches the key in the roster (see Security). Network ids change in a host change, so rows are matched by key, not id. Flips made during the switch (up to 6) are sent once there's a new host. A player still loading the town says `Ready` again.
5. Places nobody reclaims within 20 s are dropped, which includes the old host. If no new host shows up within 30 s, players go back to the Online screen with "Lost the connection to the host."

The last player to leave deletes the session; anyone else leaving just leaves it.

## Join codes with a controller

The Join with Code screen has on-screen keys: digits, letters in keyboard order, and DEL. With a controller, the first key is selected, the left face button deletes and the top face button joins. Keyboard and phone-keyboard typing in the box still works. An invalid code shakes the box instead of sending a request.

## Security

Everything from another machine is treated as hostile:

- **Strict parsing** (`OnlineProtocol`, with tests). Messages are at most 1 KB. Anything with an unknown type, a short or long body, leftover bytes, a string over 64 bytes, a non-finite or out-of-range number, a coordinate beyond 100 km, or more than 4 players is refused.
- **Roles.** The host accepts only client→host message types. Clients accept only host→client types, and only from the host's id. The host overwrites the sender id in poses and flips with the real connection id.
- **Rate limits** (`OnlineMatch.TryFlip`): at most 6 flips a second per player, the same thing at most once every 0.75 s, flips only inside the match window, and thing numbers must exist in the town. The host computes every score; clients never send points.
- **Who's who after a host change.** Each player makes a new random 16-byte secret per match and sends it only to the host, in the hello. The roster shows everyone just the key, which is the first 8 bytes of the secret's SHA-256 and can't be turned back into the secret. A new host gives a kept place, with its score, back only to the connection that shows the matching secret. A second connection using a key that's already in the match is refused.
- **Migration data** is written by whoever hosted last, so it is parsed as strictly as a message: version byte, at most 4096 entries, thing numbers inside the town, sane counts and times, nothing left over. Anything wrong and it is ignored whole. At most 32 messages are held for replay while a new host takes over.
- **Names and kids.** Names are sanitized on read (letters, digits and `_ - . # '`, 16 characters, no tags or control characters). They show as plain text (`richText` off on name tags) or through the sanitizer. Character ids must be a catalog id, so another player can only make you load a shipped kid.
- **Join codes** are cleaned (A–Z, 0–9, 4–12 characters) before any request is made.
- **No solo records.** Online matches never touch solo bests or the Time Attack, Frenzy or Daily leaderboards. Only lifetime flips and achievements count.

## Setup you need to do

1. **Unity Cloud dashboard** → the linked project (`House Flippin'`) → **Multiplayer**: turn on **Relay** and **Lobby** (Sessions uses both). Anonymous sign-in is on by default under **Authentication**.
2. Open the project. Unity downloads the two new packages and updates `Packages/packages-lock.json`. Commit the updated lock file.
3. Test with **Multiplayer Play Mode** (Window → Multiplayer → Multiplayer Play Mode, 2–4 players) or two builds: one Host Game, one Join with Code.
4. **Store privacy answers:** online play sends a Unity player id and a display name to Unity's services and to the other players. Update the App Store privacy answers (Identifiers → User ID, used for app functionality, not tracking) and mention it in the privacy policy.

Protocol version 2: builds from before host migration don't meet these in a match.

## Not verified here

This was built and compile-checked against the package sources, and the rules and protocol have unit tests. It has **not** been run in Play Mode or between real machines. The first things to check are:

- the countdown starts together;
- flips appear on the other screens;
- the live leaderboard updates;
- a client leaving is handled cleanly;
- a player can join mid-match;
- the host leaving mid-match hands over, with scores and clock intact (Multiplayer Play Mode: close the host's player).

## Later

- Flipping other players to stun them, and an automatic next round, as in the roadmap.
- Sending a mid-match joiner which things are already down, so their town matches at once.
