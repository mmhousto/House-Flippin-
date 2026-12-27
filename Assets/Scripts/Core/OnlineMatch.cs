using System;
using System.Collections.Generic;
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
        public const int ProtocolVersion = 1;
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
        public ulong Id { get; }
        public string Name { get; internal set; }
        public string Character { get; internal set; }
        public long Score { get; internal set; }
        public int Flips { get; internal set; }
        public int Level { get; internal set; } = 1;
        public bool Ready { get; internal set; }
        /// <summary>Order of joining, to break ties.</summary>
        public int JoinOrder { get; }

        internal readonly ComboTracker Combo = new ComboTracker();
        internal readonly Queue<double> RecentFlips = new Queue<double>();
        internal readonly Dictionary<int, double> LastFlipOf = new Dictionary<int, double>();

        public OnlinePlayer(ulong id, string name, string character, int joinOrder)
        {
            Id = id; Name = name; Character = character; JoinOrder = joinOrder;
        }

        /// <summary>A copy for the screen (and for clients, built from the host's roster).</summary>
        public static OnlinePlayer FromRoster(ulong id, string name, string character, long score, int flips, int level, bool ready, int order)
            => new OnlinePlayer(id, PlayerNames.Sanitize(name), PlayerNames.SanitizeCharacterId(character), order)
            {
                Score = Math.Max(0, score), Flips = Math.Max(0, flips), Level = Clamp(level, 1, OnlineRules.MaxLevel), Ready = ready,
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

        /// <summary>Adds a player in the lobby. False when full, already in, or a match is on (no joining mid-match).</summary>
        public bool Join(ulong id, string name, string character)
        {
            if (players.ContainsKey(id) || IsFull || Phase != OnlinePhase.Lobby) return false;
            players[id] = new OnlinePlayer(id, PlayerNames.Sanitize(name), PlayerNames.SanitizeCharacterId(character), joined++);
            Dirty = true;
            return true;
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
            switch (Phase)
            {
                case OnlinePhase.Loading:
                    bool allReady = players.Count > 0;
                    foreach (var p in players.Values) allReady &= p.Ready;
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
