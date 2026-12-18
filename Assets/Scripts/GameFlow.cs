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

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        NextEntry = Entry.Title;
        NextStage = 0;
        NextFromCheckpoint = false;
    }

    public static void Play(int stage, bool fromCheckpoint)
    {
        NextEntry = Entry.Play;
        NextStage = Mathf.Max(0, stage);
        NextFromCheckpoint = fromCheckpoint;
        Reload();
    }

    /// <summary>Starts a Time Attack run (fresh town, Lv 1, every house unlocked).</summary>
    public static void TimeAttack()
    {
        NextEntry = Entry.TimeAttack;
        NextFromCheckpoint = false;
        Reload();
    }

    public static void ToMainMenu()
    {
        NextEntry = Entry.MainMenu;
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
