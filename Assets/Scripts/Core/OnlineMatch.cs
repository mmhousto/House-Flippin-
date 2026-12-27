using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace HouseFlippin.Core
{
    /// <summary>Where an online Frenzy match is.</summary>
    public enum OnlinePhase : byte
    {
        /// <summary>In the menus: players join and the host can start.</summary>
        Lobby = 0,
        /// <summary>Everyone is loading the town; the clock waits for them.</summary>
        Loading = 1,
        /// <summary>3, 2, 1...</summary>
        Countdown = 2,
        Playing = 3,
        /// <summary>Time's up: the final standings.</summary>
        Results = 4,
    }

    /// <summary>The fixed rules of online Frenzy.</summary>
    public static class OnlineRules
    {
        public const int MaxPlayers = 4;
        /// <summary>Bump when the messages change, so old and new builds never meet in a match.</summary>
        public const int ProtocolVersion = 2;
        public const float CountdownSeconds = 3f;
        /// <summary>The host starts without anyone still loading after this long.</summary>
        public const float LoadTimeoutSeconds = 20f;
        /// <summary>Flips that land this soon after the buzzer still count (they were sent in time).</summary>
        public const float LateFlipGraceSeconds = 0.5f;
        /// <summary>More flips than a player can really make in a second are ignored.</summary>
        public const int MaxFlipsPerSecond = 6;
        /// <summary>The same player can't flip the same thing again sooner than this (a flip takes longer).</summary>
        public const float SameThingSeconds = 0.75f;
        /// <summary>How often each player sends where they are, and the host sends everyone's.</summary>
        public const float PoseInterval = 0.1f;
        public const int NameMaxLength = 16;
        public const int CharacterIdMaxLength = 24;
        public const int MaxLevel = 999;
        /// <summary>Length of each player's secret (sent only to the host, never shown to the others).</summary>
        public const int SecretBytes = 16;
        /// <summary>After a host change, how long a new host keeps a player's place (and score) for them to reconnect.</summary>
        public const float RejoinSeconds = 20f;
        /// <summary>How long a player waits for a new host before giving up on the match.</summary>
        public const float MigrationWaitSeconds = 30f;
        /// <summary>How often the host saves the match for whoever takes over if it leaves.</summary>
        public const float MigrationUploadSeconds = 2f;
    }

    /// <summary>
    /// Who's who across a host change. Network ids change when everyone reconnects to a new host, so each
    /// player makes a random secret when they join and tells only the host. Everyone sees just a key made
    /// from it (the first 8 bytes of its SHA-256), which can't be turned back into the secret: a new host
    /// gives a place back only to the player who shows the secret behind its key.
    /// </summary>
    public static class PlayerKeys
    {
        public static byte[] NewSecret()
        {
            var secret = new byte[OnlineRules.SecretBytes];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(secret);
            return secret;
        }

        /// <summary>The public key for a secret, or 0 for anything that isn't a secret.</summary>
        public static ulong KeyOf(byte[] secret)
        {
            if (secret == null || secret.Length != OnlineRules.SecretBytes) return 0;
            byte[] hash;
            using (var sha = SHA256.Create()) hash = sha.ComputeHash(secret);
            ulong key = BitConverter.ToUInt64(hash, 0);
            return key == 0 ? 1 : key;
        }
    }

    /// <summary>What happened when a player asked to join.</summary>
    public enum JoinResult
    {
        Joined,
        /// <summary>Back in their old place, with their score (after a host change).</summary>
        Rejoined,
        Full,
        /// <summary>Already in, or someone else is using that key.</summary>
        Duplicate,
    }

    /// <summary>Player names as other players see them: short, plain text, nothing that styles or breaks the screen.</summary>
    public static class PlayerNames
    {
        public const string Fallback = "Player";

        /// <summary>
        /// Keeps letters, digits, spaces and a few marks (no rich-text tags, control or invisible
        /// characters), squeezes spaces, and cuts it to <see cref="OnlineRules.NameMaxLength"/>.
        /// </summary>
        public static string Sanitize(string name)
        {
            if (string.IsNullOrEmpty(name)) return Fallback;
            var sb = new StringBuilder(OnlineRules.NameMaxLength);
            bool space = false;
            foreach (char c in name)
            {
                if (sb.Length >= OnlineRules.NameMaxLength) break;
                if (char.IsWhiteSpace(c)) { space = sb.Length > 0; continue; }
                bool ok = char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '.' || c == '#' || c == '\'';
                if (!ok || char.IsSurrogate(c)) continue;
                if (space && sb.Length < OnlineRules.NameMaxLength - 1) sb.Append(' ');
                space = false;
                sb.Append(c);
            }
            return sb.Length == 0 ? Fallback : sb.ToString();
        }

        /// <summary>A character ID as sent by a player: letters and digits only, or empty (the default kid).</summary>
        public static string SanitizeCharacterId(string id)
        {
            if (string.IsNullOrEmpty(id)) return string.Empty;
            var sb = new StringBuilder(Math.Min(id.Length, OnlineRules.CharacterIdMaxLength));
            foreach (char c in id)
            {
                if (sb.Length >= OnlineRules.CharacterIdMaxLength) break;
                if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_') sb.Append(c);
            }
            return sb.ToString();
        }
    }

    /// <summary>One player in an online match, as everyone sees them.</summary>
    public sealed class OnlinePlayer
    {
        public ulong Id { get; internal set; }
        /// <summary>Made from the player's secret (see <see cref="PlayerKeys"/>): who they are across a host change.</summary>
        public ulong Key { get; internal set; }
        /// <summary>Lost in a host change and not back yet: their place is kept for a while.</summary>
        public bool Waiting { get; internal set; }
        internal double WaitingSince;
        public string Name { get; internal set; }
        public string Character { get; internal set; }
        public long Score { get; internal set; }
        public int Flips { get; internal set; }
        public int Level { get; internal set; } = 1;
        public bool Ready { get; internal set; }
        /// <summary>Order of joining, to break ties.</summary>
        public int JoinOrder { get; internal set; }

        internal readonly ComboTracker Combo = new ComboTracker();
        internal readonly Queue<double> RecentFlips = new Queue<double>();
        internal readonly Dictionary<int, double> LastFlipOf = new Dictionary<int, double>();

        public OnlinePlayer(ulong id, string name, string character, int joinOrder)
        {
            Id = id; Name = name; Character = character; JoinOrder = joinOrder;
        }

        /// <summary>A copy for the screen (and for clients, built from the host's roster).</summary>
        public static OnlinePlayer FromRoster(ulong id, string name, string character, long score, int flips, int level, bool ready, int order, ulong key = 0, bool waiting = false)
            => new OnlinePlayer(id, PlayerNames.Sanitize(name), PlayerNames.SanitizeCharacterId(character), order)
            {
                Score = Math.Max(0, score), Flips = Math.Max(0, flips), Level = Clamp(level, 1, OnlineRules.MaxLevel), Ready = ready,
                Key = key, Waiting = waiting,
            };

        internal static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;
    }

    /// <summary>What the host decided about a flip.</summary>
    public readonly struct FlipOutcome
    {
        public readonly bool Accepted;
        public readonly int Xp;
        public readonly float Multiplier;
        public readonly int TimesBefore;
        public FlipOutcome(bool accepted, int xp, float multiplier, int timesBefore)
        {
            Accepted = accepted; Xp = xp; Multiplier = multiplier; TimesBefore = timesBefore;
        }
        public static readonly FlipOutcome Rejected = new FlipOutcome(false, 0, 1f, 0);
    }

    /// <summary>
    /// The host's copy of an online Frenzy match, and the only one that decides anything: who is in, the
    /// phase and clock, every flip's score, and when flipped things come back. Clients only ask (join,
    /// ready, flip) and show what the host sends. Times are the network's server time, in seconds.
    /// </summary>
    public sealed class OnlineMatch
    {
        private readonly Dictionary<ulong, OnlinePlayer> players = new Dictionary<ulong, OnlinePlayer>();
        private readonly Dictionary<int, int> timesFlipped = new Dictionary<int, int>();
        private readonly Dictionary<int, double> lastFlip = new Dictionary<int, double>();
        private int joined;
        private double loadingSince;

        public OnlinePhase Phase { get; private set; } = OnlinePhase.Lobby;
        /// <summary>When play starts (end of the countdown).</summary>
        public double StartAt { get; private set; }
        public double EndAt { get; private set; }
        public float Seconds { get; }
        public float RespawnSeconds { get; }
        /// <summary>How many flippable things the town has (indices are 0 to this - 1).</summary>
        public int ThingCount { get; set; }
        /// <summary>Raised whenever the roster or phase changes, so the host sends it again.</summary>
        public bool Dirty { get; set; } = true;

        public OnlineMatch(float seconds = RunRules.FrenzySeconds, float respawnSeconds = RunRules.RespawnSeconds)
        {
            Seconds = seconds > 0f ? seconds : RunRules.FrenzySeconds;
            RespawnSeconds = Math.Max(1f, respawnSeconds);
        }

        public int PlayerCount => players.Count;
        public bool IsFull => players.Count >= OnlineRules.MaxPlayers;
        public bool Has(ulong id) => players.ContainsKey(id);
        public OnlinePlayer Get(ulong id) => players.TryGetValue(id, out var p) ? p : null;

        /// <summary>
        /// Adds a player, in the lobby or mid-match (they start from zero and play what's left of the clock).
        /// A player whose key matches a place kept after a host change gets that place, and its score, back.
        /// </summary>
        public JoinResult Join(ulong id, string name, string character, ulong key = 0)
        {
            if (players.ContainsKey(id)) return JoinResult.Duplicate;
            OnlinePlayer kept = null;
            if (key != 0)
            {
                foreach (var p in players.Values)
                {
                    if (p.Key != key) continue;
                    if (!p.Waiting) return JoinResult.Duplicate;
                    kept = p;
                }
            }
            name = PlayerNames.Sanitize(name);
            character = PlayerNames.SanitizeCharacterId(character);
            if (kept != null)
            {
                players.Remove(kept.Id);
                kept.Id = id;
                kept.Name = name;
                kept.Character = character;
                kept.Waiting = false;
                kept.Ready = false;
                players[id] = kept;
                Dirty = true;
                return JoinResult.Rejoined;
            }
            if (IsFull) return JoinResult.Full;
            players[id] = new OnlinePlayer(id, name, character, joined++) { Key = key };
            Dirty = true;
            return JoinResult.Joined;
        }

        /// <summary>
        /// A new host picks up the match from the last roster it was sent (times already on its own clock):
        /// it keeps its own place, and holds everyone else's for <see cref="OnlineRules.RejoinSeconds"/>
        /// while they reconnect. <paramref name="things"/> is the old host's last save of the town, if any.
        /// </summary>
        public static OnlineMatch Restore(RosterMsg roster, ulong selfKey, ulong selfId, double now, int thingCount, byte[] things = null)
        {
            var m = new OnlineMatch { ThingCount = thingCount, Phase = roster.Phase, StartAt = roster.StartAt, EndAt = roster.EndAt };
            m.loadingSince = now;
            ulong placeholder = ulong.MaxValue;
            if (roster.Players != null)
            {
                foreach (var r in roster.Players)
                {
                    bool self = selfKey != 0 && r.Key == selfKey;
                    if (!self && (r.Key == 0 || m.players.Count >= OnlineRules.MaxPlayers)) continue; // no way to come back
                    var p = OnlinePlayer.FromRoster(self ? selfId : placeholder--, r.Name, r.Character, r.Score, r.Flips, r.Level, false, r.JoinOrder, r.Key, !self);
                    p.WaitingSince = now;
                    if (m.players.ContainsKey(p.Id)) continue;
                    m.players[p.Id] = p;
                    m.joined = Math.Max(m.joined, p.JoinOrder + 1);
                }
            }
            if (things != null) m.LoadThings(things, now);
            m.Dirty = true;
            return m;
        }

        public bool Leave(ulong id)
        {
            if (!players.Remove(id)) return false;
            Dirty = true;
            return true;
        }

        /// <summary>The host starts a match from the lobby: everyone loads the town. Scores start from zero.</summary>
        public bool Start(double now)
        {
            if (Phase != OnlinePhase.Lobby && Phase != OnlinePhase.Results) return false;
            DropWaiting(double.MaxValue);
            if (players.Count == 0) return false;
            foreach (var p in players.Values)
            {
                p.Score = 0; p.Flips = 0; p.Ready = false; p.Level = 1;
                p.RecentFlips.Clear(); p.LastFlipOf.Clear(); p.Combo.Reset();
            }
            timesFlipped.Clear();
            lastFlip.Clear();
            Phase = OnlinePhase.Loading;
            loadingSince = now;
            StartAt = EndAt = 0;
            Dirty = true;
            return true;
        }

        /// <summary>Back to the lobby after the results, so new players can join for the next match.</summary>
        public void BackToLobby()
        {
            Phase = OnlinePhase.Lobby;
            foreach (var p in players.Values) p.Ready = false;
            Dirty = true;
        }

        /// <summary>A player has loaded the town and is waiting at the start.</summary>
        public void MarkReady(ulong id)
        {
            if (Phase != OnlinePhase.Loading || !players.TryGetValue(id, out var p) || p.Ready) return;
            p.Ready = true;
            Dirty = true;
        }

        /// <summary>A player's level, for the leaderboard (each player grows on their own screen).</summary>
        public void SetLevel(ulong id, int level)
        {
            if (!players.TryGetValue(id, out var p)) return;
            level = OnlinePlayer.Clamp(level, 1, OnlineRules.MaxLevel);
            if (p.Level == level) return;
            p.Level = level;
            Dirty = true;
        }

        /// <summary>Moves the match on with the clock: loading to countdown (everyone ready, or waited long enough), then play, then results.</summary>
        public void Tick(double now)
        {
            DropWaiting(now);
            switch (Phase)
            {
                case OnlinePhase.Loading:
                    bool allReady = players.Count > 0;
                    foreach (var p in players.Values) allReady &= p.Ready || p.Waiting;
                    if (allReady || now - loadingSince >= OnlineRules.LoadTimeoutSeconds)
                    {
                        Phase = OnlinePhase.Countdown;
                        StartAt = now + OnlineRules.CountdownSeconds;
                        EndAt = StartAt + Seconds;
                        Dirty = true;
                    }
                    break;
                case OnlinePhase.Countdown:
                    if (now >= StartAt) { Phase = OnlinePhase.Playing; Dirty = true; }
                    break;
                case OnlinePhase.Playing:
                    if (now >= EndAt + OnlineRules.LateFlipGraceSeconds) { Phase = OnlinePhase.Results; Dirty = true; }
                    break;
            }
        }

        /// <summary>
        /// A player flipped thing <paramref name="thing"/> (its mass comes from the host's own town, never from
        /// the player). Scored like single-player Frenzy: less for something already flipped, more in a combo.
        /// Ignored outside play, for a thing that doesn't exist, or faster than anyone can flip.
        /// </summary>
        public FlipOutcome TryFlip(ulong id, int thing, float mass, double now)
        {
            if (!players.TryGetValue(id, out var p)) return FlipOutcome.Rejected;
            bool inTime = Phase == OnlinePhase.Playing || (Phase == OnlinePhase.Results && now <= EndAt + OnlineRules.LateFlipGraceSeconds);
            if (!inTime || now < StartAt || now > EndAt + OnlineRules.LateFlipGraceSeconds) return FlipOutcome.Rejected;
            if (thing < 0 || (ThingCount > 0 && thing >= ThingCount)) return FlipOutcome.Rejected;
            if (float.IsNaN(mass) || float.IsInfinity(mass) || mass <= 0f) mass = 1f;

            while (p.RecentFlips.Count > 0 && now - p.RecentFlips.Peek() >= 1.0) p.RecentFlips.Dequeue();
            if (p.RecentFlips.Count >= OnlineRules.MaxFlipsPerSecond) return FlipOutcome.Rejected;
            if (p.LastFlipOf.TryGetValue(thing, out double last) && now - last < OnlineRules.SameThingSeconds) return FlipOutcome.Rejected;
            p.RecentFlips.Enqueue(now);
            p.LastFlipOf[thing] = now;

            timesFlipped.TryGetValue(thing, out int before);
            timesFlipped[thing] = before + 1;
            lastFlip[thing] = now;

            float multiplier = p.Combo.Register((float)(now - StartAt));
            int xp = FlipScoring.XpForFlip(mass, before, multiplier);
            p.Score += xp;
            p.Flips++;
            Dirty = true;
            return new FlipOutcome(true, xp, multiplier, before);
        }

        /// <summary>Things that have lain flipped for <see cref="RespawnSeconds"/> since their last flip: they go back now, worth full XP again.</summary>
        public List<int> TakeRespawns(double now)
        {
            var due = new List<int>();
            foreach (var kv in lastFlip)
                if (now - kv.Value >= RespawnSeconds) due.Add(kv.Key);
            foreach (int thing in due)
            {
                lastFlip.Remove(thing);
                timesFlipped.Remove(thing);
            }
            due.Sort();
            return due;
        }

        /// <summary>Places kept after a host change whose players didn't come back in time are let go.</summary>
        private void DropWaiting(double now)
        {
            List<ulong> gone = null;
            foreach (var p in players.Values)
                if (p.Waiting && (now == double.MaxValue || now - p.WaitingSince >= OnlineRules.RejoinSeconds)) (gone ??= new List<ulong>()).Add(p.Id);
            if (gone == null) return;
            foreach (var id in gone) players.Remove(id);
            Dirty = true;
        }

        /// <summary>
        /// The town as the host knows it (what's lying flipped, how often, and for how long), saved for a
        /// new host. Small: one entry per thing that's down.
        /// </summary>
        public byte[] SaveThings(double now)
        {
            using var ms = new MemoryStream(16 + lastFlip.Count * 10);
            using (var w = new BinaryWriter(ms, Encoding.UTF8, true))
            {
                w.Write((byte)1);
                int n = Math.Min(lastFlip.Count, MaxSavedThings);
                w.Write((ushort)n);
                foreach (var kv in lastFlip)
                {
                    if (n-- <= 0) break;
                    timesFlipped.TryGetValue(kv.Key, out int times);
                    w.Write(kv.Key);
                    w.Write((ushort)Math.Min(times, ushort.MaxValue));
                    w.Write((float)Math.Max(0, now - kv.Value));
                }
            }
            return ms.ToArray();
        }

        private const int MaxSavedThings = 4096;

        /// <summary>Reads <see cref="SaveThings"/> (from another player's machine: checked, and ignored whole if anything is off).</summary>
        public bool LoadThings(byte[] data, double now)
        {
            if (data == null || data.Length < 3 || data.Length > 3 + MaxSavedThings * 10) return false;
            var times = new Dictionary<int, int>();
            var last = new Dictionary<int, double>();
            try
            {
                using var ms = new MemoryStream(data, false);
                using var r = new BinaryReader(ms, Encoding.UTF8);
                if (r.ReadByte() != 1) return false;
                int n = r.ReadUInt16();
                if (n > MaxSavedThings) return false;
                for (int i = 0; i < n; i++)
                {
                    int thing = r.ReadInt32();
                    int count = r.ReadUInt16();
                    float ago = r.ReadSingle();
                    if (thing < 0 || (ThingCount > 0 && thing >= ThingCount)) return false;
                    if (float.IsNaN(ago) || ago < 0f || ago > 3600f) return false;
                    if (count > 0) times[thing] = count;
                    last[thing] = now - ago;
                }
                if (ms.Position != ms.Length) return false;
            }
            catch (EndOfStreamException) { return false; }
            timesFlipped.Clear();
            lastFlip.Clear();
            foreach (var kv in times) timesFlipped[kv.Key] = kv.Value;
            foreach (var kv in last) lastFlip[kv.Key] = kv.Value;
            return true;
        }

        /// <summary>Everyone, best first: score, then flips, then who joined first.</summary>
        public List<OnlinePlayer> Standings() => Rank(players.Values);

        public static List<OnlinePlayer> Rank(IEnumerable<OnlinePlayer> list)
        {
            var ranked = new List<OnlinePlayer>(list);
            ranked.Sort((a, b) =>
            {
                int c = b.Score.CompareTo(a.Score);
                if (c != 0) return c;
                c = b.Flips.CompareTo(a.Flips);
                return c != 0 ? c : a.JoinOrder.CompareTo(b.JoinOrder);
            });
            return ranked;
        }

        /// <summary>Seconds of play left at <paramref name="now"/> (the whole match before it starts).</summary>
        public float Remaining(double now) =>
            Phase == OnlinePhase.Playing || Phase == OnlinePhase.Countdown ? (float)Math.Max(0, Math.Min(Seconds, EndAt - Math.Max(now, StartAt))) : Phase == OnlinePhase.Results ? 0f : Seconds;
    }
}
