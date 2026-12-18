using System.Collections.Generic;
using HouseFlippin.Core;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// Decides which still-shot camera is live: the camera of the room (CameraZone)
/// the player is standing in, otherwise the current level's camera.
/// Only one managed camera is enabled at a time; the Cinemachine brain does the cut or blend.
/// </summary>
public class CameraDirector : MonoBehaviour
{
    [Tooltip("Found by the Player tag if left empty.")]
    public Transform player;

    [Tooltip("Blend time between level cameras.")]
    public float levelBlendSeconds = 1.25f;

    [Tooltip("Blend time into or out of a zone whose 'cut' box is off.")]
    public float zoneBlendSeconds = 0.5f;

    [Tooltip("Extra room around the current zone before you count as having left it. Stops flicker at the edges.")]
    public float stayMargin = 0.25f;

    [Tooltip("How long you can be outside every zone before the camera leaves the room. Covers doorway gaps.")]
    public float exitGraceSeconds = 0.25f;

    private readonly ZoneSelector selector = new ZoneSelector();
    private readonly List<ZoneCandidate> candidates = new List<ZoneCandidate>();
    private readonly HashSet<GameObject> managed = new HashSet<GameObject>();
    private CinemachineBrain brain;
    private GameObject levelCamera;
    private GameObject liveCamera;
    private CameraZone liveZone;

    public CameraZone CurrentZone => liveZone;
    public GameObject LiveCamera => liveCamera;

    private void Awake()
    {
        selector.ExitGraceSeconds = exitGraceSeconds;
        brain = FindAnyObjectByType<CinemachineBrain>();
    }

    /// <summary>Sets the camera used outside any zone, e.g. when a new level starts.</summary>
    public void SetLevelCamera(GameObject camera, bool instant)
    {
        Manage(camera);
        levelCamera = camera;
        if (liveZone == null) Activate(camera, instant ? 0f : levelBlendSeconds);
    }

    /// <summary>Adds a camera so the director switches it off when another camera goes live.</summary>
    public void Manage(GameObject camera)
    {
        if (camera == null || !managed.Add(camera)) return;
        if (camera.GetComponent<CinemachineImpulseListener>() == null)
            camera.AddComponent<CinemachineImpulseListener>();
        if (camera != liveCamera) camera.SetActive(false);
    }

    private void Update()
    {
        if (player == null)
        {
            var found = GameObject.FindGameObjectWithTag("Player");
            if (found == null) return;
            player = found.transform;
        }

        int level = GameManager.Instance != null ? GameManager.Instance.level : 1;
        Vector3 point = player.position + Vector3.up * 0.2f * Mathf.Max(0.1f, player.lossyScale.y);

        candidates.Clear();
        var zones = CameraZone.Active;
        for (int i = 0; i < zones.Count; i++)
        {
            var zone = zones[i];
            if (zone.zoneCamera == null || !zone.IsActiveForLevel(level)) continue;
            float margin = zone == liveZone ? stayMargin : 0f;
            if (zone.Contains(point, margin))
                candidates.Add(new ZoneCandidate(i, zone.priority));
        }

        // Ids are list positions; remap the selector's current zone if the list changed since last frame.
        if (liveZone != null && selector.CurrentId != ZoneSelector.None && selector.CurrentId < zones.Count && zones[selector.CurrentId] != liveZone)
            selector.Reset();
        int id = selector.Update(candidates, Time.unscaledDeltaTime);
        CameraZone next = id != ZoneSelector.None && id < zones.Count ? zones[id] : null;

        if (next == liveZone) return;

        // Cut when entering or leaving a room that asks for cuts.
        bool cut = (next != null && next.cut) || (liveZone != null && liveZone.cut);
        liveZone = next;
        GameObject target = next != null ? next.zoneCamera : levelCamera;
        Manage(target);
        Activate(target, cut ? 0f : next == null ? levelBlendSeconds : zoneBlendSeconds);
    }

    private void Activate(GameObject camera, float blendSeconds)
    {
        if (camera == null || camera == liveCamera) return;

        if (brain == null) brain = FindAnyObjectByType<CinemachineBrain>();
        if (brain != null)
        {
            brain.DefaultBlend = blendSeconds <= 0f
                ? new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f)
                : new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, blendSeconds);
        }

        foreach (var other in managed)
        {
            if (other != null && other != camera) other.SetActive(false);
        }
        camera.SetActive(true);
        liveCamera = camera;
    }
}
