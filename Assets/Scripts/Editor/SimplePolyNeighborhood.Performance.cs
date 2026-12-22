using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// House Flippin > Optimize Scene: cheap wins for a town of thousands of props, safe to run any number
/// of times (Build Districts runs it last).
/// <list type="bullet">
/// <item>Scenery that never moves (roads, fences, street lights, rocks, the shore) is marked Batching
/// Static, so Unity draws each material's copies together instead of one by one.</item>
/// <item>Low props (fences, bushes, small rocks, pots) stop casting shadows: they're barely visible and
/// there are thousands of them, each drawn again into every shadow cascade.</item>
/// <item>Small things, moving or not, get a <see cref="LODGroup"/> that hides them once they're tiny
/// on screen. As the player grows the camera pulls back over the whole island, and fences, bins and
/// bushes far away are a few pixels each.</item>
/// </list>
/// Nothing that moves (flippables, doors, anything with a Rigidbody or an Animator) or belongs to the
/// player is marked static.
/// </summary>
public static partial class SimplePolyNeighborhood
{
    /// <summary>Props lower than this (in meters) don't cast shadows.</summary>
    public const float NoShadowBelowHeight = 1.2f;
    /// <summary>Things no bigger than this (in meters, on their longest side) are hidden when tiny on screen.</summary>
    public const float CullBelowSize = 6f;
    /// <summary>Hidden below this fraction of the screen's height.</summary>
    public const float CullScreenHeight = 0.012f;

    [MenuItem("House Flippin/Optimize Scene (Performance)")]
    public static void OptimizeScene()
    {
        var scene = EditorSceneManager.GetActiveScene();
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Optimize Scene");
        var report = new StringBuilder();
        OptimizeSceneInto(report);
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("Optimize Scene:\n" + report);
        EditorUtility.DisplayDialog("Scene optimized", report + "\nSave the scene to keep it.", "OK");
    }

    private static void OptimizeSceneInto(StringBuilder report)
    {
        var scene = EditorSceneManager.GetActiveScene();
        var player = GameObject.FindGameObjectWithTag("Player");
        int madeStatic = 0, noShadow = 0, culled = 0;
        var grouped = new HashSet<GameObject>();

        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var go = renderer.gameObject;
                if (player != null && go.transform.IsChildOf(player.transform)) continue;
                if (go.GetComponentInParent<Canvas>(true) != null || go.GetComponentInParent<Camera>(true) != null) continue;
                if (go.GetComponentInParent<Animator>(true) != null || go.GetComponentInParent<Animation>(true) != null) continue;
                if (go.GetComponentInParent<ObjectiveMarker>(true) != null || go.GetComponentInParent<CharacterPreview>(true) != null) continue;

                bool moves = Moves(go);
                var bounds = renderer.bounds;
                float longest = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));

                if (!moves)
                {
                    var flags = GameObjectUtility.GetStaticEditorFlags(go);
                    if ((flags & StaticEditorFlags.BatchingStatic) == 0)
                    {
                        Undo.RecordObject(go, "Mark static");
                        GameObjectUtility.SetStaticEditorFlags(go, flags | StaticEditorFlags.BatchingStatic);
                        madeStatic++;
                    }
                    if (bounds.size.y < NoShadowBelowHeight && renderer.shadowCastingMode != ShadowCastingMode.Off)
                    {
                        Undo.RecordObject(renderer, "No shadows");
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                        noShadow++;
                    }
                }

                // One LODGroup per placed thing (the prefab instance, or the flippable), covering all its renderers.
                var owner = Owner(go);
                if (owner == null || grouped.Contains(owner)) continue;
                grouped.Add(owner);
                if (owner.GetComponent<LODGroup>() != null || owner.GetComponentInParent<LODGroup>(true) != null) continue;
                if (owner.GetComponentsInChildren<LODGroup>(true).Length > 0) continue;
                var all = owner.GetComponentsInChildren<MeshRenderer>(true);
                var size = new Bounds(bounds.center, Vector3.zero);
                foreach (var r in all) size.Encapsulate(r.bounds);
                if (Mathf.Max(size.size.x, Mathf.Max(size.size.y, size.size.z)) > CullBelowSize) continue;
                var lods = Undo.AddComponent<LODGroup>(owner);
                lods.SetLODs(new[] { new LOD(CullScreenHeight, all) });
                lods.RecalculateBounds();
                culled++;
            }
        }

        report.AppendLine($"Marked {madeStatic} scenery pieces Batching Static.");
        report.AppendLine($"Turned shadows off on {noShadow} low props (under {NoShadowBelowHeight} m).");
        report.AppendLine($"Gave {culled} small things (up to {CullBelowSize} m) a cull distance: hidden below {CullScreenHeight * 100f:0.#}% of the screen's height.");
    }

    /// <summary>True for anything that can move: flippables, physics bodies, doors and the like.</summary>
    private static bool Moves(GameObject go)
    {
        if (go.GetComponentInParent<Flippable>(true) != null) return true;
        if (go.GetComponentInParent<Rigidbody>(true) != null) return true;
        if (go.GetComponentInParent<AutoDoor>(true) != null || go.GetComponentInParent<OpenDoor>(true) != null) return true;
        if (go.GetComponentInParent<WaterEdge>(true) != null) return true;
        if (go.GetComponentInParent<ParticleSystem>(true) != null) return true;
        if (go.GetComponentInChildren<Joint>(true) != null || go.GetComponentInParent<Joint>(true) != null) return true;
        return false;
    }

    /// <summary>The thing a renderer belongs to: its flippable, else its outermost prefab instance, else itself.</summary>
    private static GameObject Owner(GameObject go)
    {
        var flippable = go.GetComponentInParent<Flippable>(true);
        if (flippable != null) return flippable.gameObject;
        var instance = PrefabUtility.GetOutermostPrefabInstanceRoot(go);
        if (instance != null && instance.transform.parent != null) return instance;
        return go;
    }
}
