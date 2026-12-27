#pragma warning disable CS0618 // Unity's Social API is deprecated but still the built-in way to reach Game Center
#if UNITY_IOS
using System;
using System.Collections.Generic;
using System.Linq;
using HouseFlippin.Core;
using UnityEngine;
using UnityEngine.SocialPlatforms;
using UnityEngine.SocialPlatforms.GameCenter;

/// <summary>
/// Game Center on iOS: signs the player in, then sends achievements and leaderboard scores, loads
/// leaderboards for the in-game screen, and opens Apple's own leaderboard and achievement screens.
/// The IDs are in HouseFlippin.Core (AchievementPlatforms, Leaderboards) and docs/STORES.md.
/// Uses Unity's built-in Social API, so no plugin is needed.
/// </summary>
public sealed class GameCenter : ILeaderboardBackend, IAchievementBackend
{
    public string PlatformName => "Game Center";
    public LeaderboardPlatforms Platform => LeaderboardPlatforms.GameCenter;
    public bool IsAvailable => Social.localUser.authenticated;
    public bool HasNativeUI => true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        var gameCenter = new GameCenter();
        Social.localUser.Authenticate(ok =>
        {
            if (!ok) return; // not signed in, or Game Center isn't set up for the app yet
            GameCenterPlatform.ShowDefaultAchievementCompletionBanner(true);
            AchievementService.Backend = gameCenter;
            AchievementService.SyncAll();
            LeaderboardService.Backend = gameCenter;
        });
    }

    // ---------- Achievements ----------

    public void Unlock(string id)
    {
        if (!IsAvailable) return;
        Social.ReportProgress(AchievementPlatforms.GameCenterId(id), 100.0, _ => { });
    }

    // ---------- Leaderboards ----------

    public void Submit(LeaderboardDef board, long score)
    {
        if (!IsAvailable) return;
        Social.ReportScore(score, board.GameCenterId, _ => { });
    }

    public void Load(LeaderboardDef board, LeaderboardScope scope, int count, Action<IReadOnlyList<LeaderboardEntry>> done)
    {
        if (!IsAvailable)
        {
            done(Array.Empty<LeaderboardEntry>());
            return;
        }
        var leaderboard = Social.CreateLeaderboard();
        leaderboard.id = board.GameCenterId;
        leaderboard.userScope = scope == LeaderboardScope.Friends ? UserScope.FriendsOnly : UserScope.Global;
        leaderboard.timeScope = TimeScope.AllTime;
        leaderboard.range = new UnityEngine.SocialPlatforms.Range(1, count);
        leaderboard.LoadScores(ok =>
        {
            if (!ok)
            {
                done(Array.Empty<LeaderboardEntry>());
                return;
            }
            // Around the player: load again centred on their rank.
            var mine = leaderboard.localUserScore;
            if (scope == LeaderboardScope.AroundPlayer && mine != null && mine.rank > count / 2)
            {
                leaderboard.range = new UnityEngine.SocialPlatforms.Range(Math.Max(1, mine.rank - count / 2), count);
                leaderboard.LoadScores(_ => Finish(leaderboard.scores, done));
                return;
            }
            Finish(leaderboard.scores, done);
        });
    }

    private static void Finish(IScore[] scores, Action<IReadOnlyList<LeaderboardEntry>> done)
    {
        if (scores == null || scores.Length == 0)
        {
            done(Array.Empty<LeaderboardEntry>());
            return;
        }
        string me = Social.localUser.id;
        Social.LoadUsers(scores.Select(s => s.userID).Distinct().ToArray(), users =>
        {
            var names = (users ?? Array.Empty<IUserProfile>()).Where(u => u != null).GroupBy(u => u.id).ToDictionary(g => g.Key, g => g.First().userName);
            var rows = scores.Select(s => new LeaderboardEntry
            {
                Rank = s.rank,
                Score = s.value,
                IsPlayer = s.userID == me,
                Name = names.TryGetValue(s.userID, out var n) && !string.IsNullOrEmpty(n) ? n : "Player",
            }).ToList();
            done(rows);
        });
    }

    public void ShowNativeLeaderboards() => Social.ShowLeaderboardUI();

    public void ShowNativeAchievements() => Social.ShowAchievementsUI();
}
#endif
