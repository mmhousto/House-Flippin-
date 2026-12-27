using System;
using System.Collections.Generic;

namespace HouseFlippin.Core
{
    /// <summary>Where the player was, and how big, when a stage started. Continue and Level Select start from here.</summary>
    public struct StageCheckpoint
    {
        public bool Reached;
        public int PlayerLevel;
        public int Xp;
        public float X, Y, Z;
    }

    /// <summary>
    /// Everything that is saved between sessions. Plain data with no Unity types,
    /// written to JSON by <see cref="SaveCodec"/>.
    /// </summary>
    public sealed class SaveData
    {
        /// <summary>
        /// 2: the district levels were split up and put in size order, so stage indexes from 4 on and house
        /// numbers from 5 on mean something else than in version 1 (see <see cref="SaveCodec.MigrateFromV1"/>).
        /// </summary>
        public const int CurrentVersion = 2;

        /// <summary>Stages 0 to this one are the same in every version (the starting neighborhood and the first district level).</summary>
        public const int StableStages = 5;
        /// <summary>House numbers below this are the same in every version (the neighborhood's houses).</summary>
        public const int StableHouses = 5;
        public const int MaxStages = 64;

        public int Version = CurrentVersion;
        /// <summary>The furthest stage started (0-based). -1 for a brand new save.</summary>
        public int HighestStage = -1;
        public int PlayerLevel = 1;
        public long TotalXp;
        public long TotalFlips;
        public bool Finished;
        public float[] BestTimes = new float[0];
        public StageCheckpoint[] Checkpoints = new StageCheckpoint[0];
        /// <summary>
        /// Where each stage started the last time it was reached, kept through New Game, so any stage ever reached can
        /// be replayed from Story Mode > Stages (<see cref="CanReplay"/>) even after the story is started again.
        /// </summary>
        public StageCheckpoint[] StageStarts = new StageCheckpoint[0];
        /// <summary>Most things flipped in one combo.</summary>
        public int BestCombo;
        /// <summary>Highest Time Attack score.</summary>
        public long BestTimeAttack;
        /// <summary>Fastest whole Story Mode run, in seconds (0 = not finished yet).</summary>
        public float BestStoryTime;
        /// <summary>A stage was cleared fast enough for In a Hurry (see <see cref="Achievements.IsFastClear"/>).</summary>
        public bool FastClear;
        /// <summary>One bit per house number (0-52) that has ever been flipped.</summary>
        public long FlippedHouses;
        /// <summary>IDs of earned achievements (see <see cref="Achievements"/>).</summary>
        public List<string> EarnedAchievements = new List<string>();
        /// <summary>Stars per Story Mode stage (0-3, see <see cref="StageStars"/>); only ever goes up.</summary>
        public int[] Stars = new int[0];
        /// <summary>Highest Frenzy score (runs without twists).</summary>
        public long BestFrenzy;
        /// <summary>The last day a Daily Challenge was played (<see cref="DailyChallenge.DayNumber"/>); -1 = never.</summary>
        public int DailyDay = -1;
        /// <summary>Best score in that day's challenge.</summary>
        public long DailyBest;
        /// <summary>That day's flip goal was beaten.</summary>
        public bool DailyGoalMet;
        /// <summary>Days in a row with a Daily Challenge played, up to <see cref="DailyDay"/>.</summary>
        public int DailyStreak;
        public int BestDailyStreak;
        /// <summary>Daily Challenge goals beaten, all time.</summary>
        public int DailyGoals;
        /// <summary>Online Frenzy matches won (most points, against at least one other player).</summary>
        public int OnlineWins;
        /// <summary>Won an Online Frenzy match with four players in it.</summary>
        public bool FullHouseWin;
        /// <summary>Finished a Time Attack or Frenzy run with every twist on.</summary>
        public bool AllTwistsRun;
        /// <summary>Pets a story stage was cleared with: bit i is <see cref="PetCatalog.All"/>[i] (never "No pet").</summary>
        public int PetsTaken;
        /// <summary>Cleared a story stage with under a second left.</summary>
        public bool PhotoFinish;
        /// <summary>Flipped the SkyScraper in a Time Attack run without twists.</summary>
        public bool TimeAttackSkyScraper;
        /// <summary>Kinds of prop ever flipped (<see cref="FlipKind"/> bits).</summary>
        public int FlippedKinds;
        public long TreesFlipped;
        /// <summary>Played an Online Frenzy match to the end with four players in it.</summary>
        public bool FullHouseMatch;

        public bool HasProgress => HighestStage >= 0;

        public const int MaxHouseNumber = 52; // stays exact as a JSON number (53-bit)

        public void MarkHouseFlipped(int houseNumber)
        {
            if (houseNumber >= 0 && houseNumber <= MaxHouseNumber) FlippedHouses |= 1L << houseNumber;
        }

        public bool HasFlippedHouse(int houseNumber) =>
            houseNumber >= 0 && houseNumber <= MaxHouseNumber && (FlippedHouses & (1L << houseNumber)) != 0;

        public bool HasAchievement(string id) => EarnedAchievements.Contains(id);

        /// <summary>Every bit a real pet can have in <see cref="PetsTaken"/>.</summary>
        public static int AllPetBits
        {
            get
            {
                int bits = 0;
                for (int i = 0; i < PetCatalog.All.Length && i < 31; i++)
                    if (!PetCatalog.All[i].IsNone) bits |= 1 << i;
                return bits;
            }
        }

        /// <summary>Notes that a story stage was cleared with this pet. Unknown IDs and "No pet" are ignored.</summary>
        public void TakePet(string petId)
        {
            for (int i = 0; i < PetCatalog.All.Length && i < 31; i++)
                if (PetCatalog.All[i].Id == petId && !PetCatalog.All[i].IsNone) PetsTaken |= 1 << i;
        }

        public int PetsTakenCount
        {
            get
            {
                int n = 0;
                for (int bits = PetsTaken & AllPetBits; bits != 0; bits &= bits - 1) n++;
                return n;
            }
        }

        /// <summary>An Online Frenzy win, in a match of this many players.</summary>
        public void RecordOnlineWin(int players)
        {
            if (players < 2) return;
            if (OnlineWins < 1000000) OnlineWins++;
            if (players >= OnlineRules.MaxPlayers) FullHouseWin = true;
        }

        /// <summary>An Online Frenzy match played to the final standings, with this many players.</summary>
        public void RecordOnlineMatch(int players)
        {
            if (players >= OnlineRules.MaxPlayers) FullHouseMatch = true;
        }

        public const int AllKindBits = (int)(FlipKind.Car | FlipKind.Tree | FlipKind.Table);

        /// <summary>Counts a flip towards the "flip a car / tree / table" achievements.</summary>
        public void NoteFlipped(FlipKind kind)
        {
            FlippedKinds |= (int)kind & AllKindBits;
            if ((kind & FlipKind.Tree) != 0 && TreesFlipped < 1000000000L) TreesFlipped++;
        }

        public bool HasFlipped(FlipKind kind) => kind != FlipKind.None && (FlippedKinds & (int)kind) == (int)kind;

        public int StarsFor(int stage) => stage >= 0 && stage < Stars.Length ? Stars[stage] : 0;

        public int TotalStars
        {
            get { int n = 0; foreach (int s in Stars) n += s; return n; }
        }

        /// <summary>Keeps the most stars earned on a stage. Returns true if it went up.</summary>
        public bool RecordStars(int stage, int stars)
        {
            if (stage < 0 || stage >= MaxStages) return false;
            stars = Math.Max(0, Math.Min(StageStars.Max, stars));
            if (stars <= StarsFor(stage)) return false;
            if (Stars.Length <= stage) Array.Resize(ref Stars, stage + 1);
            Stars[stage] = stars;
            return true;
        }

        /// <summary>Sets a stage's stars outright (re-rating from best times when the targets change).</summary>
        public void SetStars(int stage, int stars)
        {
            if (stage < 0 || stage >= MaxStages) return;
            stars = Math.Max(0, Math.Min(StageStars.Max, stars));
            if (stars == StarsFor(stage)) return;
            if (Stars.Length <= stage) Array.Resize(ref Stars, stage + 1);
            Stars[stage] = stars;
        }

        /// <summary>The streak as it stands today: it's broken once a whole day passes without a challenge.</summary>
        public int CurrentDailyStreak(int today) => DailyDay >= 0 && today - DailyDay <= 1 && today >= DailyDay ? DailyStreak : 0;

        /// <summary>
        /// Records a Daily Challenge run for <paramref name="day"/>: the day's best score and goal, the streak
        /// (one more for the next day, back to 1 after a gap) and goals beaten. Returns true for the day's best.
        /// A run for an earlier day than the last one played (a clock turned back) changes nothing.
        /// </summary>
        public bool RecordDaily(int day, long score, bool goalMet)
        {
            if (day < 0 || day < DailyDay) return false;
            score = Math.Max(0, score);
            if (day != DailyDay)
            {
                DailyStreak = DailyDay >= 0 && day == DailyDay + 1 ? DailyStreak + 1 : 1;
                DailyDay = day;
                DailyBest = 0;
                DailyGoalMet = false;
            }
            if (DailyStreak > BestDailyStreak) BestDailyStreak = DailyStreak;
            if (goalMet && !DailyGoalMet)
            {
                DailyGoalMet = true;
                DailyGoals++;
            }
            if (score <= DailyBest) return false;
            DailyBest = score;
            return true;
        }

        public void AddAchievement(string id)
        {
            if (!HasAchievement(id)) EarnedAchievements.Add(id);
        }

        /// <summary>Records that a stage was started with the player at this size and spot.</summary>
        public void ReachStage(int stage, int playerLevel, int xp, float x, float y, float z)
        {
            if (stage < 0 || stage >= MaxStages) return;
            EnsureStages(stage + 1);
            Checkpoints[stage] = new StageCheckpoint { Reached = true, PlayerLevel = Math.Max(1, playerLevel), Xp = Math.Max(0, xp), X = x, Y = y, Z = z };
            if (StageStarts.Length <= stage) Array.Resize(ref StageStarts, stage + 1);
            StageStarts[stage] = Checkpoints[stage];
            if (stage > HighestStage) HighestStage = stage;
            if (playerLevel > PlayerLevel) PlayerLevel = playerLevel;
        }

        /// <summary>Keeps the fastest clear of each stage. Returns true for a new best.</summary>
        public bool RecordTime(int stage, float seconds)
        {
            if (stage < 0 || stage >= MaxStages || !(seconds > 0f) || float.IsInfinity(seconds)) return false;
            EnsureStages(stage + 1);
            if (BestTimes[stage] > 0f && BestTimes[stage] <= seconds) return false;
            BestTimes[stage] = seconds;
            return true;
        }

        public bool IsUnlocked(int stage) => stage == 0 || (stage > 0 && stage < Checkpoints.Length && Checkpoints[stage].Reached);

        /// <summary>Reached in this story or an earlier one, or cleared before (an older save): it can be replayed.</summary>
        public bool CanReplay(int stage) =>
            IsUnlocked(stage) || (stage >= 0 && stage < StageStarts.Length && StageStarts[stage].Reached) || BestTime(stage) > 0f;

        /// <summary>The best start for a replay: this story's checkpoint, else the last one from any story.</summary>
        public bool TryGetReplayStart(int stage, out StageCheckpoint start)
        {
            if (stage > 0 && stage < Checkpoints.Length && Checkpoints[stage].Reached) { start = Checkpoints[stage]; return true; }
            if (stage > 0 && stage < StageStarts.Length && StageStarts[stage].Reached) { start = StageStarts[stage]; return true; }
            start = default;
            return false;
        }

        /// <summary>
        /// A fresh story that keeps everything earned: lifetime stats, best times, stars, Time Attack, Frenzy and
        /// Daily Challenge records, achievements and where every stage was reached (for replays).
        /// </summary>
        public SaveData NewGame()
        {
            return new SaveData
            {
                TotalFlips = TotalFlips,
                BestTimes = (float[])BestTimes.Clone(),
                StageStarts = (StageCheckpoint[])StageStarts.Clone(),
                BestCombo = BestCombo,
                BestTimeAttack = BestTimeAttack,
                BestStoryTime = BestStoryTime,
                FastClear = FastClear,
                FlippedHouses = FlippedHouses,
                EarnedAchievements = new List<string>(EarnedAchievements),
                Stars = (int[])Stars.Clone(),
                BestFrenzy = BestFrenzy,
                DailyDay = DailyDay,
                DailyBest = DailyBest,
                DailyGoalMet = DailyGoalMet,
                DailyStreak = DailyStreak,
                BestDailyStreak = BestDailyStreak,
                DailyGoals = DailyGoals,
                OnlineWins = OnlineWins,
                FullHouseWin = FullHouseWin,
                AllTwistsRun = AllTwistsRun,
                PetsTaken = PetsTaken,
                PhotoFinish = PhotoFinish,
                TimeAttackSkyScraper = TimeAttackSkyScraper,
                FlippedKinds = FlippedKinds,
                TreesFlipped = TreesFlipped,
                FullHouseMatch = FullHouseMatch,
            };
        }

        public float BestTime(int stage) => stage >= 0 && stage < BestTimes.Length ? BestTimes[stage] : 0f;

        private void EnsureStages(int count)
        {
            if (BestTimes.Length < count) Array.Resize(ref BestTimes, count);
            if (Checkpoints.Length < count) Array.Resize(ref Checkpoints, count);
        }
    }

    /// <summary>Player options, saved separately from progress.</summary>
    public sealed class SettingsData
    {
        public float MasterVolume = 1f;
        public float MusicVolume = 0.6f;
        public float SfxVolume = 0.8f;
        public bool ScreenShake = true;
        public bool Fullscreen = true;
        /// <summary>Screen brightness as an exposure change, from -1 (darker) to +1 (brighter). 0 = as authored.</summary>
        public float Brightness;
        /// <summary>Hold the flip button for a moment instead of tapping it (fewer accidental flips).</summary>
        public bool HoldToFlip;
        /// <summary>Twists picked for Time Attack and Frenzy (only unlocked ones are used).</summary>
        public Twist Twists;
        /// <summary>White screen flashes on big flips. Off for players sensitive to flashing.</summary>
        public bool ScreenFlashes = true;
        /// <summary>The chosen character's ID from <see cref="CharacterCatalog"/>. Always a known ID.</summary>
        public string Character = CharacterCatalog.DefaultId;
        /// <summary>The chosen pet's ID from <see cref="PetCatalog"/>. Always a known ID.</summary>
        public string Pet = PetCatalog.NoneId;

        public SettingsData Clone() => (SettingsData)MemberwiseClone();
    }

    /// <summary>
    /// Turns saves and settings into JSON and back. Reading never throws: a missing,
    /// corrupt or edited file gives sensible defaults, and every value is clamped to a sane range.
    /// </summary>
    public static class SaveCodec
    {
        private const int MaxLevel = 999;
        private const float MaxCoordinate = 100000f;

        public static string Write(SaveData save)
        {
            var w = new MiniJson.Writer().BeginObject()
                .Field("version", SaveData.CurrentVersion)
                .Field("highestStage", save.HighestStage)
                .Field("playerLevel", save.PlayerLevel)
                .Field("totalXp", save.TotalXp)
                .Field("totalFlips", save.TotalFlips)
                .Field("finished", save.Finished)
                .Field("bestCombo", save.BestCombo)
                .Field("bestTimeAttack", save.BestTimeAttack)
                .Field("bestStoryTime", save.BestStoryTime)
                .Field("fastClear", save.FastClear)
                .Field("flippedHouses", save.FlippedHouses)
                .Field("bestFrenzy", save.BestFrenzy)
                .Field("dailyDay", save.DailyDay)
                .Field("dailyBest", save.DailyBest)
                .Field("dailyGoalMet", save.DailyGoalMet)
                .Field("dailyStreak", save.DailyStreak)
                .Field("bestDailyStreak", save.BestDailyStreak)
                .Field("dailyGoals", save.DailyGoals)
                .Field("onlineWins", save.OnlineWins)
                .Field("fullHouseWin", save.FullHouseWin)
                .Field("allTwistsRun", save.AllTwistsRun)
                .Field("petsTaken", save.PetsTaken)
                .Field("photoFinish", save.PhotoFinish)
                .Field("timeAttackSkyScraper", save.TimeAttackSkyScraper)
                .Field("flippedKinds", save.FlippedKinds)
                .Field("treesFlipped", save.TreesFlipped)
                .Field("fullHouseMatch", save.FullHouseMatch)
                .BeginArray("stars");
            foreach (var n in save.Stars) w.Item(n);
            w.EndArray().BeginArray("achievements");
            foreach (var id in save.EarnedAchievements) w.Item(id);
            w.EndArray().BeginArray("bestTimes");
            foreach (var t in save.BestTimes) w.Item(t);
            w.EndArray().BeginArray("checkpoints");
            foreach (var c in save.Checkpoints) WriteCheckpoint(w, c);
            w.EndArray().BeginArray("stageStarts");
            foreach (var c in save.StageStarts) WriteCheckpoint(w, c);
            return w.EndArray().EndObject().ToString();
        }

        private static void WriteCheckpoint(MiniJson.Writer w, StageCheckpoint c)
        {
            w.BeginObject()
                .Field("reached", c.Reached).Field("level", c.PlayerLevel).Field("xp", c.Xp)
                .Field("x", c.X).Field("y", c.Y).Field("z", c.Z)
                .EndObject();
        }

        private static StageCheckpoint ReadCheckpoint(object item)
        {
            if (!(item is Dictionary<string, object> c)) return default;
            return new StageCheckpoint
            {
                Reached = MiniJson.Bool(c, "reached", false),
                PlayerLevel = (int)Clamp(MiniJson.Number(c, "level", 1), 1, MaxLevel),
                Xp = (int)Clamp(MiniJson.Number(c, "xp", 0), 0, int.MaxValue / 4),
                X = (float)Clamp(MiniJson.Number(c, "x", 0), -MaxCoordinate, MaxCoordinate),
                Y = (float)Clamp(MiniJson.Number(c, "y", 0), -MaxCoordinate, MaxCoordinate),
                Z = (float)Clamp(MiniJson.Number(c, "z", 0), -MaxCoordinate, MaxCoordinate),
            };
        }

        /// <summary>Reads a save. Returns false (with a fresh save) if the text is not a usable save.</summary>
        public static bool TryRead(string json, out SaveData save)
        {
            save = new SaveData();
            if (!MiniJson.TryParse(json, out var parsed) || !(parsed is Dictionary<string, object> obj)) return false;

            int version = (int)Clamp(MiniJson.Number(obj, "version", 0), 0, 1000);
            if (version < 1 || version > SaveData.CurrentVersion) return false;

            int stages = 0;
            var times = MiniJson.Array(obj, "bestTimes");
            var checkpoints = MiniJson.Array(obj, "checkpoints");
            stages = Math.Min(SaveData.MaxStages, Math.Max(times.Count, checkpoints.Count));

            save.BestTimes = new float[stages];
            for (int i = 0; i < stages && i < times.Count; i++)
                save.BestTimes[i] = times[i] is double d ? (float)Clamp(d, 0, 360000) : 0f;

            save.Checkpoints = new StageCheckpoint[stages];
            for (int i = 0; i < stages && i < checkpoints.Count; i++)
                save.Checkpoints[i] = ReadCheckpoint(checkpoints[i]);

            // Saves from before replays kept their own: start from this story's checkpoints.
            var starts = MiniJson.Array(obj, "stageStarts");
            int startCount = Math.Min(SaveData.MaxStages, Math.Max(starts.Count, stages));
            save.StageStarts = new StageCheckpoint[startCount];
            for (int i = 0; i < startCount; i++)
            {
                var start = i < starts.Count ? ReadCheckpoint(starts[i]) : default;
                save.StageStarts[i] = start.Reached || i >= stages ? start : save.Checkpoints[i];
            }

            save.HighestStage = (int)Clamp(MiniJson.Number(obj, "highestStage", -1), -1, stages - 1);
            save.PlayerLevel = (int)Clamp(MiniJson.Number(obj, "playerLevel", 1), 1, MaxLevel);
            save.TotalXp = (long)Clamp(MiniJson.Number(obj, "totalXp", 0), 0, 1e15);
            save.TotalFlips = (long)Clamp(MiniJson.Number(obj, "totalFlips", 0), 0, 1e15);
            save.Finished = MiniJson.Bool(obj, "finished", false);
            save.BestCombo = (int)Clamp(MiniJson.Number(obj, "bestCombo", 0), 0, 100000);
            save.BestTimeAttack = (long)Clamp(MiniJson.Number(obj, "bestTimeAttack", 0), 0, 1e12);
            save.BestStoryTime = (float)Clamp(MiniJson.Number(obj, "bestStoryTime", 0), 0, 1e7);
            save.FastClear = MiniJson.Bool(obj, "fastClear", false);
            save.FlippedHouses = (long)Clamp(MiniJson.Number(obj, "flippedHouses", 0), 0, (double)(1L << 53));
            // Only achievements this game knows, each once; anything else in the file is dropped.
            foreach (var item in MiniJson.Array(obj, "achievements"))
                if (item is string id && Achievements.IsKnown(id)) save.AddAchievement(id);
            var stars = MiniJson.Array(obj, "stars");
            for (int i = 0; i < stars.Count && i < SaveData.MaxStages; i++)
                if (stars[i] is double n) save.RecordStars(i, (int)Clamp(n, 0, StageStars.Max));
            save.BestFrenzy = (long)Clamp(MiniJson.Number(obj, "bestFrenzy", 0), 0, 1e12);
            save.DailyDay = (int)Clamp(MiniJson.Number(obj, "dailyDay", -1), -1, 1e6);
            save.DailyBest = (long)Clamp(MiniJson.Number(obj, "dailyBest", 0), 0, 1e12);
            save.DailyGoalMet = MiniJson.Bool(obj, "dailyGoalMet", false);
            save.DailyStreak = (int)Clamp(MiniJson.Number(obj, "dailyStreak", 0), 0, 1e6);
            save.BestDailyStreak = (int)Clamp(MiniJson.Number(obj, "bestDailyStreak", 0), save.DailyStreak, 1e6);
            save.DailyGoals = (int)Clamp(MiniJson.Number(obj, "dailyGoals", 0), 0, 1e6);
            save.OnlineWins = (int)Clamp(MiniJson.Number(obj, "onlineWins", 0), 0, 1e6);
            save.FullHouseWin = MiniJson.Bool(obj, "fullHouseWin", false);
            save.AllTwistsRun = MiniJson.Bool(obj, "allTwistsRun", false);
            // Only bits for real pets: anything else in the file is dropped.
            save.PetsTaken = (int)Clamp(MiniJson.Number(obj, "petsTaken", 0), 0, int.MaxValue) & SaveData.AllPetBits;
            save.PhotoFinish = MiniJson.Bool(obj, "photoFinish", false);
            save.TimeAttackSkyScraper = MiniJson.Bool(obj, "timeAttackSkyScraper", false);
            save.FlippedKinds = (int)Clamp(MiniJson.Number(obj, "flippedKinds", 0), 0, int.MaxValue) & SaveData.AllKindBits;
            save.TreesFlipped = (long)Clamp(MiniJson.Number(obj, "treesFlipped", 0), 0, 1e9);
            save.FullHouseMatch = MiniJson.Bool(obj, "fullHouseMatch", false);
            if (version < 2) MigrateFromV1(save);
            save.Version = SaveData.CurrentVersion;
            return true;
        }

        /// <summary>
        /// Version 1 saves came from before the district levels were reordered: their best times and
        /// checkpoints past the first district level, and their flipped-building marks past the
        /// neighborhood, would land on the wrong levels and buildings. Those are dropped (Continue starts
        /// at the first district level at the furthest); everything else (totals, level, XP, achievements,
        /// Time Attack best) is kept.
        /// </summary>
        public static void MigrateFromV1(SaveData save)
        {
            int keep = Math.Min(SaveData.StableStages, save.BestTimes.Length);
            if (save.BestTimes.Length > keep) Array.Resize(ref save.BestTimes, keep);
            keep = Math.Min(SaveData.StableStages, save.Checkpoints.Length);
            if (save.Checkpoints.Length > keep) Array.Resize(ref save.Checkpoints, keep);
            if (save.HighestStage >= keep) save.HighestStage = keep - 1;
            keep = Math.Min(SaveData.StableStages, save.StageStarts.Length);
            if (save.StageStarts.Length > keep) Array.Resize(ref save.StageStarts, keep);
            keep = Math.Min(SaveData.StableStages, save.Stars.Length);
            if (save.Stars.Length > keep) Array.Resize(ref save.Stars, keep);
            while (save.HighestStage >= 0 && !save.Checkpoints[save.HighestStage].Reached) save.HighestStage--;
            save.FlippedHouses &= (1L << SaveData.StableHouses) - 1;
            save.Finished = false; // the story has more levels now
            save.BestStoryTime = 0f; // a full run is a different length
        }

        public static string WriteSettings(SettingsData s)
        {
            return new MiniJson.Writer().BeginObject()
                .Field("version", 1)
                .Field("masterVolume", s.MasterVolume)
                .Field("musicVolume", s.MusicVolume)
                .Field("sfxVolume", s.SfxVolume)
                .Field("screenShake", s.ScreenShake)
                .Field("fullscreen", s.Fullscreen)
                .Field("brightness", s.Brightness)
                .Field("holdToFlip", s.HoldToFlip)
                .Field("twists", (int)HouseFlippin.Core.Twists.Normalize(s.Twists))
                .Field("screenFlashes", s.ScreenFlashes)
                .Field("character", CharacterCatalog.Normalize(s.Character))
                .Field("pet", PetCatalog.Normalize(s.Pet))
                .EndObject().ToString();
        }

        public static SettingsData ReadSettings(string json)
        {
            var s = new SettingsData();
            if (!MiniJson.TryParse(json, out var parsed) || !(parsed is Dictionary<string, object> obj)) return s;
            s.MasterVolume = (float)Clamp(MiniJson.Number(obj, "masterVolume", s.MasterVolume), 0, 1);
            s.MusicVolume = (float)Clamp(MiniJson.Number(obj, "musicVolume", s.MusicVolume), 0, 1);
            s.SfxVolume = (float)Clamp(MiniJson.Number(obj, "sfxVolume", s.SfxVolume), 0, 1);
            s.ScreenShake = MiniJson.Bool(obj, "screenShake", s.ScreenShake);
            s.Fullscreen = MiniJson.Bool(obj, "fullscreen", s.Fullscreen);
            s.Brightness = (float)Clamp(MiniJson.Number(obj, "brightness", s.Brightness), -1, 1);
            s.HoldToFlip = MiniJson.Bool(obj, "holdToFlip", s.HoldToFlip);
            s.Twists = HouseFlippin.Core.Twists.Normalize((Twist)(int)Clamp(MiniJson.Number(obj, "twists", 0), 0, 1 << 20));
            s.ScreenFlashes = MiniJson.Bool(obj, "screenFlashes", s.ScreenFlashes);
            // Only a known ID is kept, so an edited file can't name anything the game doesn't ship.
            s.Character = CharacterCatalog.Normalize(obj.TryGetValue("character", out var c) ? c as string : null);
            s.Pet = PetCatalog.Normalize(obj.TryGetValue("pet", out var pet) ? pet as string : null);
            return s;
        }

        private static double Clamp(double v, double min, double max)
        {
            if (double.IsNaN(v)) return min;
            return v < min ? min : v > max ? max : v;
        }
    }
}
