using System;
using HouseFlippin.Core;
using UnityEngine;

/// <summary>Where unlocked achievements are reported besides the save file (e.g. Steam).</summary>
public interface IAchievementBackend
{
    void Unlock(string id);
}

/// <summary>
/// Checks the save for newly earned achievements, records them, tells the HUD, and passes
/// them on to the platform backend if there is one. Earned achievements live in the save,
/// so they are never lost if the platform isn't running.
/// </summary>
public static class AchievementService
{
    /// <summary>Set by a platform layer at startup (see Assets/Scripts/Steam). Null means save file only.</summary>
    public static IAchievementBackend Backend { get; set; }

    public static event Action<AchievementDef> Unlocked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Unlocked = null;
        Backend = null;
    }

    /// <summary>Call after the save's stats change. Saves only when something new was earned.</summary>
    public static void Check()
    {
        var added = Achievements.Update(SaveStore.Save);
        if (added.Count == 0) return;
        foreach (var achievement in added)
        {
            Report(achievement.Id);
            Unlocked?.Invoke(achievement);
        }
        SaveStore.WriteSave();
    }

    /// <summary>Re-sends every earned achievement to the backend, e.g. ones earned while offline.</summary>
    public static void SyncAll()
    {
        foreach (var id in SaveStore.Save.EarnedAchievements) Report(id);
    }

    private static void Report(string id)
    {
        if (Backend == null) return;
        try
        {
            Backend.Unlock(id);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"Achievement {id} could not be sent to the platform: {e.Message}");
        }
    }
}
