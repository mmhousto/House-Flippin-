using UnityEngine;

/// <summary>Loops one music track at the Music volume from Options. Keeps playing while paused.</summary>
public class MusicPlayer : MonoBehaviour
{
    private AudioSource source;

    public static MusicPlayer Create(Transform parent, AudioClip clip)
    {
        var go = new GameObject("Music");
        go.transform.SetParent(parent, false);
        var player = go.AddComponent<MusicPlayer>();
        player.source = go.AddComponent<AudioSource>();
        player.source.loop = true;
        player.source.playOnAwake = false;
        player.source.spatialBlend = 0f;
        player.source.ignoreListenerPause = true;
        player.source.clip = clip;
        player.Apply();
        if (clip != null) player.source.Play();
        return player;
    }

    private void OnEnable() => SaveStore.SettingsChanged += Apply;
    private void OnDisable() => SaveStore.SettingsChanged -= Apply;

    private void Apply()
    {
        if (source != null) source.volume = SaveStore.Settings.MusicVolume;
    }
}
