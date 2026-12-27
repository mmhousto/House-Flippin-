#if HOUSEFLIPPIN_STEAM
using System;
using System.Collections.Generic;
using HouseFlippin.Core;
using Steamworks;
using UnityEngine;

/// <summary>
/// Steam leaderboards. Compiled only with the HOUSEFLIPPIN_STEAM scripting define (see docs/MILESTONE3.md).
/// Create the boards in Steamworks with the names in HouseFlippin.Core.Leaderboards (docs/STORES.md lists
/// them); if one is missing it is created here with the right sort order. Uploads keep the player's best.
/// Not compiled against Steamworks.NET here.
/// </summary>
public sealed class SteamLeaderboards : ILeaderboardBackend
{
    private readonly Dictionary<string, SteamLeaderboard_t> handles = new Dictionary<string, SteamLeaderboard_t>();
    private readonly Dictionary<string, List<Action<SteamLeaderboard_t>>> waiting = new Dictionary<string, List<Action<SteamLeaderboard_t>>>();
    // CallResults must stay referenced until they fire.
    private readonly List<object> pending = new List<object>();

    public string PlatformName => "Steam";
    public LeaderboardPlatforms Platform => LeaderboardPlatforms.Steam;
    public bool IsAvailable => SteamManager.Initialized;
    public bool HasNativeUI => false;
    public void ShowNativeLeaderboards() { }
    public void ShowNativeAchievements() { }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (SteamManager.Initialized) LeaderboardService.Backend = new SteamLeaderboards();
    }

    public void Submit(LeaderboardDef board, long score)
    {
        WithBoard(board, handle =>
        {
            var call = SteamUserStats.UploadLeaderboardScore(handle, ELeaderboardUploadScoreMethod.k_ELeaderboardUploadScoreMethodKeepBest,
                (int)Math.Min(ToSteam(board, score), int.MaxValue), null, 0);
            var result = CallResult<LeaderboardScoreUploaded_t>.Create();
            pending.Add(result);
            result.Set(call, (_, __) => pending.Remove(result));
        });
    }

    public void Load(LeaderboardDef board, LeaderboardScope scope, int count, Action<IReadOnlyList<LeaderboardEntry>> done)
    {
        WithBoard(board, handle =>
        {
            ELeaderboardDataRequest request;
            int start, end;
            switch (scope)
            {
                case LeaderboardScope.Friends: request = ELeaderboardDataRequest.k_ELeaderboardDataRequestFriends; start = 1; end = count; break;
                case LeaderboardScope.AroundPlayer: request = ELeaderboardDataRequest.k_ELeaderboardDataRequestGlobalAroundUser; start = -count / 2; end = count / 2; break;
                default: request = ELeaderboardDataRequest.k_ELeaderboardDataRequestGlobal; start = 1; end = count; break;
            }
            var call = SteamUserStats.DownloadLeaderboardEntries(handle, request, start, end);
            var result = CallResult<LeaderboardScoresDownloaded_t>.Create();
            pending.Add(result);
            result.Set(call, (data, failed) =>
            {
                pending.Remove(result);
                var rows = new List<LeaderboardEntry>();
                if (!failed)
                {
                    var me = SteamUser.GetSteamID();
                    for (int i = 0; i < data.m_cEntryCount && rows.Count < count; i++)
                    {
                        if (!SteamUserStats.GetDownloadedLeaderboardEntry(data.m_hSteamLeaderboardEntries, i, out var entry, null, 0)) continue;
                        rows.Add(new LeaderboardEntry
                        {
                            Rank = entry.m_nGlobalRank,
                            Score = FromSteam(board, entry.m_nScore),
                            IsPlayer = entry.m_steamIDUser == me,
                            Name = SteamFriends.GetFriendPersonaName(entry.m_steamIDUser),
                        });
                    }
                }
                done(rows);
            });
        }, () => done(Array.Empty<LeaderboardEntry>()));
    }

    // Steam shows time boards in milliseconds; the game keeps hundredths of a second.
    private static long ToSteam(LeaderboardDef board, long score) => board.Format == ScoreFormat.Centiseconds ? score * 10 : score;
    private static long FromSteam(LeaderboardDef board, long score) => board.Format == ScoreFormat.Centiseconds ? score / 10 : score;

    /// <summary>Finds (or creates) a board once, then runs the action with its handle.</summary>
    private void WithBoard(LeaderboardDef board, Action<SteamLeaderboard_t> action, Action failed = null)
    {
        if (!IsAvailable) { failed?.Invoke(); return; }
        if (handles.TryGetValue(board.SteamName, out var known)) { action(known); return; }
        if (waiting.TryGetValue(board.SteamName, out var queue)) { queue.Add(action); return; }
        waiting[board.SteamName] = new List<Action<SteamLeaderboard_t>> { action };

        var sort = board.HigherIsBetter ? ELeaderboardSortMethod.k_ELeaderboardSortMethodDescending : ELeaderboardSortMethod.k_ELeaderboardSortMethodAscending;
        var display = board.Format == ScoreFormat.Centiseconds ? ELeaderboardDisplayType.k_ELeaderboardDisplayTypeTimeMilliSeconds : ELeaderboardDisplayType.k_ELeaderboardDisplayTypeNumeric;
        var call = SteamUserStats.FindOrCreateLeaderboard(board.SteamName, sort, display);
        var result = CallResult<LeaderboardFindResult_t>.Create();
        pending.Add(result);
        result.Set(call, (data, ioFailed) =>
        {
            pending.Remove(result);
            var actions = waiting[board.SteamName];
            waiting.Remove(board.SteamName);
            if (ioFailed || data.m_bLeaderboardFound == 0) { failed?.Invoke(); return; }
            handles[board.SteamName] = data.m_hSteamLeaderboard;
            foreach (var a in actions) a(data.m_hSteamLeaderboard);
        });
    }
}
#endif
