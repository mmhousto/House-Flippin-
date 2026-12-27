using System;
using System.Collections.Generic;
using HouseFlippin.Core;

/// <summary>One row of a leaderboard.</summary>
public struct LeaderboardEntry
{
    public int Rank;
    public string Name;
    public long Score;
    public bool IsPlayer;
}

public enum LeaderboardScope
{
    Global,
    Friends,
    AroundPlayer,
}

/// <summary>What a platform (Steam, Game Center) must provide for leaderboards.</summary>
public interface ILeaderboardBackend
{
    /// <summary>"Steam" or "Game Center", for the screen.</summary>
    string PlatformName { get; }
    /// <summary>Which boards this platform has (see LeaderboardDef.Platforms).</summary>
    LeaderboardPlatforms Platform { get; }
    bool IsAvailable { get; }
    void Submit(LeaderboardDef board, long score);
    /// <summary>Loads up to <paramref name="count"/> rows; calls back with an empty list on failure.</summary>
    void Load(LeaderboardDef board, LeaderboardScope scope, int count, Action<IReadOnlyList<LeaderboardEntry>> done);
    /// <summary>True when the platform has its own leaderboard and achievement screens (Game Center).</summary>
    bool HasNativeUI { get; }
    void ShowNativeLeaderboards();
    void ShowNativeAchievements();
}

/// <summary>
/// Posts scores to the platform's leaderboards and loads them for the in-game Leaderboards screen.
/// With no backend (an editor or a build without Steam or Game Center), nothing is posted and the
/// screen shows the player's own bests. Scores are posted from this device, so the platforms keep the
/// best one; treat the boards as for fun, not as proof (see docs/STORES.md).
/// </summary>
public static class LeaderboardService
{
    private static ILeaderboardBackend backend;

    public static ILeaderboardBackend Backend
    {
        get => backend;
        set
        {
            backend = value;
            SyncFromSave();
        }
    }

    public static bool IsAvailable => backend != null && backend.IsAvailable;

    /// <summary>The platform whose boards apply: the backend's, or with none, iOS's Game Center or the PC's Steam.</summary>
    public static LeaderboardPlatforms Platform => backend != null ? backend.Platform
        : UnityEngine.Application.platform == UnityEngine.RuntimePlatform.IPhonePlayer ? LeaderboardPlatforms.GameCenter : LeaderboardPlatforms.Steam;

    /// <summary>The boards to show and post to on this platform.</summary>
    public static LeaderboardDef[] Boards => Leaderboards.For(Platform);

    /// <summary>Posts a score (the platform keeps the player's best).</summary>
    public static void Submit(string boardId, long score)
    {
        var board = Leaderboards.Find(boardId);
        if (board == null || score <= 0 || !IsAvailable || !board.IsOn(backend.Platform)) return;
        backend.Submit(board, score);
    }

    /// <summary>Posts every best the save holds, e.g. once the player signs in.</summary>
    public static void SyncFromSave()
    {
        if (!IsAvailable) return;
        foreach (var board in Leaderboards.For(backend.Platform))
        {
            long? best = Leaderboards.BestFromSave(board, SaveStore.Save);
            if (best.HasValue && best.Value > 0) backend.Submit(board, best.Value);
        }
    }

    public static void Load(LeaderboardDef board, LeaderboardScope scope, int count, Action<IReadOnlyList<LeaderboardEntry>> done)
    {
        if (!IsAvailable || board == null)
        {
            done?.Invoke(Array.Empty<LeaderboardEntry>());
            return;
        }
        backend.Load(board, scope, count, done);
    }
}
