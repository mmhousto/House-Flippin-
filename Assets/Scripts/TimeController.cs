using System.Collections;
using UnityEngine;

/// <summary>
/// Owns Time.timeScale so slow motion, hit-stop and pause don't fight each other.
/// Pause wins; otherwise the slowest active effect wins.
/// Physics steps are scaled too, so slow motion stays smooth.
/// </summary>
public class TimeController : MonoBehaviour
{
    private static TimeController instance;

    public static TimeController Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindAnyObjectByType<TimeController>();
                if (instance == null) instance = new GameObject("Time Controller").AddComponent<TimeController>();
            }
            return instance;
        }
    }

    private float baseFixedDeltaTime;
    private float slowScale = 1f;
    private float slowUntil;
    private float slowEase;
    private bool paused;

    public bool Paused
    {
        get => paused;
        set { paused = value; Apply(); }
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(this);
            return;
        }
        instance = this;
        baseFixedDeltaTime = Time.fixedDeltaTime;
    }

    private void OnDestroy()
    {
        if (instance != this) return;
        Time.timeScale = 1f;
        Time.fixedDeltaTime = baseFixedDeltaTime;
        instance = null;
    }

    /// <summary>Slows time to <paramref name="scale"/> for <paramref name="seconds"/> of real time, easing back at the end.</summary>
    public void SlowMotion(float scale, float seconds, float easeOutSeconds = 0.15f)
    {
        float until = Time.unscaledTime + seconds;
        if (scale < slowScale || until > slowUntil)
        {
            slowScale = Mathf.Min(slowScale, Mathf.Clamp(scale, 0.01f, 1f));
            slowUntil = Mathf.Max(slowUntil, until);
            slowEase = Mathf.Max(0.01f, easeOutSeconds);
        }
    }

    /// <summary>Freezes time almost completely for a few frames: makes an impact land.</summary>
    public void HitStop(float seconds = 0.06f)
    {
        SlowMotion(0.02f, seconds, 0.04f);
    }

    private void Update()
    {
        if (slowScale < 1f)
        {
            float overrun = Time.unscaledTime - slowUntil;
            if (overrun >= slowEase)
            {
                slowScale = 1f;
            }
            else if (overrun > 0f)
            {
                // Ease from the slow scale back towards normal speed.
                slowScale = Mathf.Lerp(slowScale, 1f, overrun / slowEase);
            }
        }
        Apply();
    }

    private void Apply()
    {
        float scale = paused ? 0f : slowScale;
        Time.timeScale = scale;
        Time.fixedDeltaTime = baseFixedDeltaTime * Mathf.Max(scale, 0.05f);
    }
}
