using System.Collections.Generic;
using System.Linq;
using System.Text;
using HouseFlippin.Core;
using UnityEditor;
using UnityEngine;

/// <summary>
/// House Flippin ▸ Furnish Starting House (Kenney Furniture).
/// Puts flippable furniture from the Kenney Furniture Kit (CC0) on the floor round the dollhouses in the
/// starting house: tables (for Table Flippin'), chairs, a bed, a sofa and small things. Every piece is a
/// street prop (house number -1), light enough to flip at level 1, and sized to the player.
/// Run it again to put the furniture back in new spots: it replaces what it placed before.
/// </summary>
public static partial class SimplePolyNeighborhood
{
    private const string FurnitureRoot = "Assets/Kenney-furniture-FBX format/";
    private const string FurnitureGroupName = "==== FURNITURE ====";

    /// <summary>Model, height in metres for a 1.4 m kid, mass (the dollhouse is 0.8).</summary>
    private static readonly (string model, float height, float mass)[] Furniture =
    {
        ("table", 0.75f, 0.6f), ("tableRound", 0.75f, 0.5f), ("tableCoffee", 0.45f, 0.4f), ("sideTable", 0.55f, 0.3f),
        ("chair", 0.9f, 0.3f), ("chairCushion", 0.9f, 0.3f), ("desk", 0.75f, 0.6f), ("chairDesk", 0.95f, 0.3f),
        ("bedSingle", 0.6f, 0.8f), ("loungeSofa", 0.8f, 0.8f), ("bookcaseOpenLow", 0.8f, 0.6f),
        ("televisionVintage", 0.5f, 0.3f), ("lampRoundFloor", 1.5f, 0.2f), ("pottedPlant", 0.8f, 0.2f),
        ("cardboardBoxClosed", 0.4f, 0.1f), ("bear", 0.4f, 0.05f),
    };

    private const float KidHeight = 1.4f;

    [MenuItem("House Flippin/Furnish Starting House (Kenney Furniture)")]
    public static void FurnishStartingHouse()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(FurnitureRoot + "table.fbx") == null)
        {
            EditorUtility.DisplayDialog("Kenney Furniture Kit not found", "Could not find the furniture models at\n" + FurnitureRoot, "OK");
            return;
        }
        var player = GameObject.FindGameObjectWithTag("Player");
        var dollhouses = Object.FindObjectsByType<Flippable>(FindObjectsInactive.Exclude).Where(f => f.houseNumber == 0).ToList();
        if (player == null || dollhouses.Count == 0)
        {
            EditorUtility.DisplayDialog("House Flippin'", "Open GameScene first. It needs the Player and the level 1 dollhouses (house number 0).", "OK");
            return;
        }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Furnish Starting House");

        var old = GameObject.Find(FurnitureGroupName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        // Where: the floor the dollhouses stand on, round the middle of them.
        var dollBounds = dollhouses.Select(d => RendererBounds(d.gameObject)).ToList();
        var middle = dollBounds.Aggregate(Vector3.zero, (sum, b) => sum + b.center) / dollBounds.Count;
        float floorY = dollBounds.Min(b => b.min.y);
        var room = dollhouses[0].transform.parent;

        // How big: real furniture sizes for a kid as tall as the player.
        var controller = player.GetComponent<CharacterController>();
        float playerHeight = controller != null ? controller.height * Mathf.Abs(player.transform.lossyScale.y) : 1.8f;
        float sizeScale = playerHeight / KidHeight;

        var group0 = new GameObject(FurnitureGroupName);
        Undo.RegisterCreatedObjectUndo(group0, "Create furniture");
        if (room != null) group0.transform.SetParent(room, true);

        var pivotTemplate = FindPivotTemplate();
        var placed = new List<string>();
        var skipped = new List<string>();
        var rng = new System.Random(20261227);
        Physics.SyncTransforms();

        foreach (var (model, height, mass) in Furniture)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FurnitureRoot + model + ".fbx");
            if (prefab == null) { skipped.Add(model + " (no model)"); continue; }
            float scale = ScaleToHeight(prefab, height * sizeScale);
            if (scale <= 0f) { skipped.Add(model + " (empty model)"); continue; }

            float yaw = rng.Next(4) * 90f;
            var go = NewFlippable(model, group0.transform, prefab, new Vector3(middle.x, floorY, middle.z), yaw, scale, mass,
                Flippable.PropNumber, player.transform, pivotTemplate);
            go.GetComponent<Flippable>().flipCooldownSeconds = 3f;

            if (TryFindSpot(go, middle, floorY, playerHeight, rng, out var spot))
            {
                go.transform.position += spot - new Vector3(middle.x, floorY, middle.z);
                Physics.SyncTransforms();
                placed.Add(model);
            }
            else
            {
                Undo.DestroyObjectImmediate(go);
                skipped.Add(model + " (no room)");
            }
        }

        Undo.CollapseUndoOperations(group);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(player.scene);
        var report = new StringBuilder();
        report.AppendLine($"Placed {placed.Count} pieces of furniture round the dollhouses: {string.Join(", ", placed)}.");
        report.AppendLine($"Tables: {placed.Count(p => FlipKinds.Of(p, Flippable.PropNumber) == FlipKind.Table)} (Table Flippin' needs at least one).");
        if (skipped.Count > 0) report.AppendLine("Left out: " + string.Join(", ", skipped) + ".");
        report.AppendLine("\nCheck them in the Scene view, move any that look wrong, then save the scene.");
        Debug.Log(report.ToString());
        EditorUtility.DisplayDialog("Furnish Starting House", report.ToString(), "OK");
    }

    /// <summary>The scale that makes the model this tall, measured from a throwaway copy.</summary>
    private static float ScaleToHeight(GameObject prefab, float height)
    {
        var probe = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        try
        {
            probe.transform.localScale = Vector3.one;
            var b = RendererBounds(probe);
            return b.size.y > 0.0001f ? height / b.size.y : 0f;
        }
        finally { Object.DestroyImmediate(probe); }
    }

    /// <summary>
    /// A clear patch of the same floor, in the same room as the dollhouses: floor under it, nothing in the way
    /// (walls, the dollhouses, furniture already placed), and a clear line back to the middle so it isn't
    /// through a wall in the next room.
    /// </summary>
    private static bool TryFindSpot(GameObject piece, Vector3 middle, float floorY, float playerHeight, System.Random rng, out Vector3 spot)
    {
        spot = default;
        var own = piece.GetComponentsInChildren<Collider>();
        foreach (var c in own) c.enabled = false; // don't find itself
        try
        {
            var size = RendererBounds(piece).size;
            var half = new Vector3(size.x * 0.5f + 0.1f, size.y * 0.5f, size.z * 0.5f + 0.1f);
            var origin = new Vector3(middle.x, floorY + Mathf.Min(0.5f, playerHeight * 0.3f), middle.z);
            float start = (float)rng.NextDouble() * 360f;
            for (float radius = 1.2f; radius <= 6f; radius += 0.4f)
            {
                for (int step = 0; step < 16; step++)
                {
                    float angle = (start + step * 22.5f) * Mathf.Deg2Rad;
                    var p = new Vector3(middle.x + Mathf.Cos(angle) * radius, floorY, middle.z + Mathf.Sin(angle) * radius);

                    // Floor right under it, at the dollhouses' floor height.
                    if (!Physics.Raycast(p + Vector3.up * 0.3f, Vector3.down, out var hit, 0.6f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (Mathf.Abs(hit.point.y - floorY) > 0.1f) continue;

                    // Nothing in the way of the piece (lifted a little off the floor so the floor itself doesn't count).
                    var centre = p + Vector3.up * (half.y + 0.05f);
                    if (Physics.CheckBox(centre, half - new Vector3(0f, 0.04f, 0f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;

                    // Same room: a clear line from the middle of the dollhouses.
                    var target = new Vector3(p.x, origin.y, p.z);
                    var toTarget = target - origin;
                    // (the dollhouses and other flippables don't count: only walls and fixed things).
                    bool walled = Physics.RaycastAll(origin, toTarget.normalized, toTarget.magnitude, ~0, QueryTriggerInteraction.Ignore)
                        .Any(h => h.collider.GetComponentInParent<Flippable>() == null && h.collider.GetComponentInParent<CharacterController>() == null);
                    if (walled) continue;

                    spot = new Vector3(p.x, hit.point.y, p.z);
                    return true;
                }
            }
            return false;
        }
        finally { foreach (var c in own) if (c != null) c.enabled = true; }
    }
}
