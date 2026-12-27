using HouseFlippin.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// What happens when the game scene loads: the title screen, the main menu, straight
/// into play at a story stage, or a Time Attack run. Menus pick the next entry and reload the scene, which resets
/// every house and prop.
/// </summary>
public static class GameFlow
{
    public enum Entry
    {
        Title,
        MainMenu,
        Play,
        TimeAttack,
    }

    public static Entry NextEntry { get; private set; } = Entry.Title;
    public static int NextStage { get; private set; }
    /// <summary>Start from the saved checkpoint (size and position) rather than from scratch.</summary>
    public static bool NextFromCheckpoint { get; private set; }
    /// <summary>The rules of the timed run to start (Time Attack, Frenzy or the Daily Challenge).</summary>
    public static RunRules NextRun { get; private set; }
    /// <summary>Play one stage from Story Mode > Stages: the story's progress isn't touched, and it ends back there.</summary>
    public static bool NextIsReplay { get; private set; }
    /// <summary>Open the main menu on the Online Frenzy screen (the lobby when still in a match).</summary>
    public static bool NextOnline { get; private set; }
    /// <summary>Open the main menu on the Stages screen at this stage (-1 = the main menu).</summary>
    public static int NextMenuStage { get; private set; } = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        NextEntry = Entry.Title;
        NextStage = 0;
        NextFromCheckpoint = false;
        NextRun = null;
        NextIsReplay = false;
        NextMenuStage = -1;
        NextOnline = false;
    }

    public static void Play(int stage, bool fromCheckpoint)
    {
        NextIsReplay = false;
        NextEntry = Entry.Play;
        NextStage = Mathf.Max(0, stage);
        NextFromCheckpoint = fromCheckpoint;
        Reload();
    }

    /// <summary>Starts a timed run (Time Attack, Frenzy or the Daily Challenge) in a fresh town, every house unlocked.</summary>
    public static void Run(RunRules rules)
    {
        NextOnline = false;
        NextEntry = Entry.TimeAttack;
        NextRun = rules;
        NextFromCheckpoint = false;
        Reload();
    }

    /// <summary>The same run again (Retry).</summary>
    public static void RunAgain() => Run(NextRun);

    /// <summary>Replays one stage you've reached before, at the size you had there, for a better time and stars.</summary>
    public static void Replay(int stage)
    {
        NextEntry = Entry.Play;
        NextStage = Mathf.Max(0, stage);
        NextFromCheckpoint = true;
        NextIsReplay = true;
        Reload();
    }

    public static void ToMainMenu()
    {
        // Heading to the main menu from an online match means leaving it.
        OnlineFrenzy.LeaveIfOnline();
        NextEntry = Entry.MainMenu;
        NextMenuStage = -1;
        NextOnline = false;
        Reload();
    }

    /// <summary>The main menu's Online Frenzy screen: the lobby while still in a match, or Quick Match / Host / Join.</summary>
    public static void ToOnlineScreen()
    {
        NextEntry = Entry.MainMenu;
        NextMenuStage = -1;
        NextOnline = true;
        Reload();
    }

    /// <summary>Back to Story Mode > Stages, on this stage.</summary>
    public static void ToStages(int stage)
    {
        NextEntry = Entry.MainMenu;
        NextOnline = false;
        NextMenuStage = Mathf.Max(0, stage);
        Reload();
    }

    public static void Quit()
    {
        SaveStore.WriteSave();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private static void Reload()
    {
        SaveStore.WriteSave();
        Time.timeScale = 1f;
        var scene = SceneManager.GetActiveScene();
        if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
        else SceneManager.LoadScene(scene.name);
    }
}
