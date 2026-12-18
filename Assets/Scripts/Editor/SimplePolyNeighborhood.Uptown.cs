using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HouseFlippin.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;

/// <summary>
/// House Flippin ▸ Build Uptown (Studio to Mansion).
///
/// Adds the buildings from <see cref="BuildingCatalog"/> as a new district next to the neighborhood:
/// a road with props, Main Street shops and the Mansion on the near side, homes from the
/// Studio to the Big Home on the far side. Each building is saved as a Flippable prefab in
/// Assets/Prefabs/Buildings (one box collider, no mesh colliders) and placed in the scene.
/// It also adds the five new stages before the finale, each with a camera that follows the
/// player and pulls back as they grow. If the district doesn't fit on the ground plane, the
/// ground is extended with a grass-covered slab. Run it again to rebuild.
/// </summary>
public static partial class SimplePolyNeighborhood
{
    private const string UptownRootName = "==== UPTOWN ====";
    private const string BuildingPrefabFolder = "Assets/Prefabs/Buildings";

    private const float UptownGap = 4f;         // from the neighborhood to the first row
    private const float NearSetback = 3f;       // sidewalk to shop fronts
    private const float FarSetback = 12f;       // sidewalk to house fronts (front yards with trees)
    private const float BuildingGap = 6f;       // between buildings in a row
    private const float MansionGap = 14f;       // extra room around the Mansion
    private const float BackMargin = 12f;       // behind the far row
    private const float EdgeMargin = 5f;

    private static bool IsUptown(Transform t)
    {
        for (; t != null; t = t.parent)
            if (t.name == UptownRootName) return true;
        return false;
    }

    [MenuItem("House Flippin/Build Uptown (Studio to Mansion)")]
    public static void BuildUptown()
    {
        if (!Load("Buildings/Building_House_01_color01"))
        {
            EditorUtility.DisplayDialog("Simple Poly City not found", "Could not find the Simple Poly City pack at\n" + PackRoot, "OK");
            return;
        }
        var gameManager = UnityEngine.Object.FindAnyObjectByType<GameManager>();
        var player = GameObject.FindGameObjectWithTag("Player");
        if (gameManager == null || player == null)
        {
            EditorUtility.DisplayDialog("House Flippin'", "Open GameScene first. It needs a GameManager and an object tagged Player.", "OK");
            return;
        }
        if (gameManager.levels == null || gameManager.levels.Count(l => l != null) == 0)
        {
            EditorUtility.DisplayDialog("House Flippin'", "Run House Flippin > Set Up Milestone 1 Scene first, so the levels exist.", "OK");
            return;
        }

        var existing = GameObject.Find(UptownRootName);
        if (existing != null && !EditorUtility.DisplayDialog("Rebuild Uptown?",
                "Uptown is already built. Delete it and build it again?\n\nAny hand edits under '" + UptownRootName +
                "' and to its stages will be lost. The building prefabs are rewritten.", "Rebuild", "Cancel"))
            return;

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Build Uptown");

        var report = new StringBuilder();
        try
        {
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
                DropMissingStages(gameManager);
            }
            BuildUptownInto(gameManager, player.transform, report);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            report.AppendLine().AppendLine("Stopped with an error (see the Console): " + e.Message);
        }

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(player.scene);
        report.AppendLine().AppendLine("Save the scene to keep it. Edit > Undo takes the scene changes back (not the prefab files).");
        Debug.Log("Uptown:\n" + report);
        EditorUtility.DisplayDialog("Uptown built", report.ToString(), "OK");
    }

    private sealed class Placement
    {
        public BuildingTier Tier;
        public GameObject Prefab;
        public float Width, Depth;
        public bool NearRow;
        public Vector3 Front;   // middle of the building's front, on the ground
        public Vector3 Center;
    }

    private static void BuildUptownInto(GameManager gameManager, Transform player, StringBuilder report)
    {
        var root = new GameObject(UptownRootName);
        Undo.RegisterCreatedObjectUndo(root, "Create Uptown root");

        var ground = FindGround(root.transform);
        if (ground == null)
        {
            report.AppendLine("• No ground plane found. Nothing was built.");
            Undo.DestroyObjectImmediate(root);
            return;
        }
        // The ground's mesh may be hidden under the grass, so measure its collider.
        var plane = ground.bounds;
        float groundY = plane.max.y;
        var pivotTemplate = FindPivotTemplate();
        float k = PackScale(root.transform);
        int layer = HouseLayer();

        // ---- Prefabs ----
        var placements = new List<Placement>();
        foreach (var tier in BuildingCatalog.Tiers)
        {
            var prefab = SaveBuildingPrefab(tier, pivotTemplate, layer);
            if (prefab == null)
            {
                report.AppendLine($"• Skipped {tier.Name}: model {tier.Model} not found.");
                continue;
            }
            var box = prefab.GetComponent<BoxCollider>();
            placements.Add(new Placement
            {
                Tier = tier,
                Prefab = prefab,
                Width = box.size.x,
                Depth = box.size.z,
                NearRow = tier.Stage >= 3, // Main Street shops and the Mansion
            });
        }
        report.AppendLine($"• Saved {placements.Count} Flippable building prefabs in {BuildingPrefabFolder}.");
        if (placements.Count == 0) return;

        // ---- Where: the side of the neighborhood with the most free ground ----
        var occupied = OccupiedBounds(player);
        int across = 2;
        float sign = 1f, bestFree = float.MinValue;
        foreach (var (axis, s) in new[] { (2, 1f), (2, -1f), (0, 1f), (0, -1f) })
        {
            float free = s > 0f ? plane.max[axis] - occupied.max[axis] : occupied.min[axis] - plane.min[axis];
            if (free > bestFree) { bestFree = free; across = axis; sign = s; }
        }
        int along = across == 2 ? 0 : 2;
        float edge = sign > 0f ? occupied.max[across] : occupied.min[across];

        var near = placements.Where(p => p.NearRow).ToList();
        var far = placements.Where(p => !p.NearRow).ToList();
        float nearDepth = near.Count > 0 ? near.Max(p => p.Depth) : 0f;
        float farDepth = far.Count > 0 ? far.Max(p => p.Depth) : 0f;

        float nearBack = edge + sign * UptownGap;
        float nearFront = nearBack + sign * nearDepth;
        float roadCenter = nearFront + sign * (NearSetback + SidewalkWidth + RoadWidth * 0.5f);
        float farFront = roadCenter + sign * (RoadWidth * 0.5f + SidewalkWidth + FarSetback);
        float districtEnd = farFront + sign * (farDepth + BackMargin);

        // ---- Lay out the rows along the road ----
        float RowLength(List<Placement> row) =>
            row.Sum(p => p.Width) + BuildingGap * Mathf.Max(0, row.Count - 1) +
            row.Count(p => p.Tier.Name == "Mansion") * (MansionGap - BuildingGap) * 2f;
        float length = Mathf.Max(RowLength(near), RowLength(far));
        float minAlong = plane.min[along] + EdgeMargin, maxAlong = plane.max[along] - EdgeMargin;
        float middle = Mathf.Clamp(occupied.center[along], minAlong + length * 0.5f, maxAlong - length * 0.5f);
        if (length > maxAlong - minAlong)
        {
            middle = plane.center[along];
            report.AppendLine($"• The rows ({length:0} m) are longer than the ground ({maxAlong - minAlong:0} m); the ends hang over the edge.");
        }

        Vector3 Point(float alongValue, float acrossValue)
        {
            var p = new Vector3(0f, groundY, 0f);
            p[along] = alongValue;
            p[across] = acrossValue;
            return p;
        }

        void LayRow(List<Placement> row, float front, float away)
        {
            float cursor = middle - RowLength(row) * 0.5f;
            foreach (var p in row)
            {
                bool mansion = p.Tier.Name == "Mansion";
                if (mansion) cursor += MansionGap - BuildingGap;
                float mid = cursor + p.Width * 0.5f;
                p.Front = Point(mid, front);
                p.Center = Point(mid, front + away * p.Depth * 0.5f);
                cursor += p.Width + BuildingGap + (mansion ? MansionGap - BuildingGap : 0f);
            }
        }
        LayRow(near, nearFront, -sign);
        LayRow(far, farFront, sign);

        // ---- Ground: extend it if the district runs off the plane ----
        float planeEdge = sign > 0f ? plane.max[across] : plane.min[across];
        if (sign * (districtEnd - planeEdge) > 0f)
        {
            var area = new Bounds(plane.center, plane.size);
            var min = area.min; var max = area.max;
            if (sign > 0f) { min[across] = planeEdge; max[across] = districtEnd; }
            else { min[across] = districtEnd; max[across] = planeEdge; }
            min.y = groundY - 1f; max.y = groundY;
            area.SetMinMax(min, max);

            var slab = new GameObject("Ground Extension");
            Undo.RegisterCreatedObjectUndo(slab, "Ground extension");
            slab.transform.SetParent(root.transform, false);
            slab.transform.position = area.center;
            slab.layer = ground.gameObject.layer;
            slab.isStatic = true;
            var collider = slab.AddComponent<BoxCollider>();
            collider.size = area.size;
            if (ground.sharedMaterial != null) collider.sharedMaterial = ground.sharedMaterial;
            int tiles = LayGrassArea(area, Child(root.transform, "Grass"), groundY);
            report.AppendLine($"• Extended the ground by {Mathf.Abs(districtEnd - planeEdge):0} m with {tiles} grass tiles so Uptown fits.");
        }

        // ---- Street ----
        float streetFrom = middle - length * 0.5f - StreetOverhang;
        float streetTo = middle + length * 0.5f + StreetOverhang;
        var street = new Street
        {
            AcrossAxis = across,
            Center = roadCenter,
            Toward = sign, // from the near row toward the road
            From = Mathf.Max(streetFrom, plane.min[along] + 1f),
            To = Mathf.Min(streetTo, plane.max[along] - 1f),
            GroundY = groundY,
        };
        int props = BuildStreet(street, Child(root.transform, "Street"), k, new System.Random(4242), player, pivotTemplate);
        report.AppendLine($"• Laid Uptown Road with {props} flippable props.");

        // ---- Buildings ----
        var buildings = Child(root.transform, "Buildings");
        foreach (var p in placements)
        {
            // Face the road: the model's front is +Z.
            float toward = p.NearRow ? sign : -sign;
            float yaw = across == 2 ? (toward > 0f ? 0f : 180f) : (toward > 0f ? 90f : 270f);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(p.Prefab, buildings);
            Undo.RegisterCreatedObjectUndo(go, "Place building");
            go.transform.SetPositionAndRotation(p.Center, Quaternion.Euler(0f, yaw, 0f));
            AimPivotAt(go, player);
        }
        string sideName = (sign > 0f ? "+" : "-") + (across == 2 ? "Z" : "X");
        report.AppendLine($"• Placed {placements.Count} buildings on the {sideName} side of the neighborhood: " +
                          "homes on the far side of the road, Main Street and the Mansion on the near side.");

        // ---- Stages ----
        AddStages(gameManager, root.transform, placements, roadCenter, sign, across, along, groundY, report);
    }

    private static void AddStages(GameManager gameManager, Transform root, List<Placement> placements, float roadCenter,
        float sign, int across, int along, float groundY, StringBuilder report)
    {
        var stagesRoot = Child(root, "Stages");
        var definitions = BuildingCatalog.Stages();
        var created = new List<LevelStage>();
        for (int i = 0; i < definitions.Length; i++)
        {
            var go = new GameObject($"Uptown {i + 1}: {definitions[i].Name}");
            Undo.RegisterCreatedObjectUndo(go, "Create stage");
            go.transform.SetParent(stagesRoot, false);
            var stage = go.AddComponent<LevelStage>();
            stage.CopyFrom(definitions[i]);

            // Spawn on the sidewalk across the road from the stage's first building, facing it.
            var first = placements.FirstOrDefault(p => p.Tier.Stage == i);
            Vector3 lookDir = Vector3.zero;
            lookDir[across] = first == null || !first.NearRow ? sign : -sign;
            var spawn = new GameObject("Spawn Point").transform;
            Undo.RegisterCreatedObjectUndo(spawn.gameObject, "Create spawn");
            spawn.SetParent(go.transform, false);
            Vector3 at = new Vector3(0f, groundY + 0.1f, 0f);
            at[across] = roadCenter - lookDir[across] * (RoadWidth * 0.5f + SidewalkWidth * 0.5f);
            at[along] = first != null ? first.Front[along] : 0f;
            spawn.SetPositionAndRotation(at, Quaternion.LookRotation(lookDir));
            stage.spawnPoint = spawn;

            // A camera that follows the player from behind the spawn and zooms out as they grow.
            var camera = RoomTools.CreateCamera("CM Uptown " + (i + 1), go.transform);
            var follow = camera.AddComponent<ScaledFollowCamera>();
            follow.yaw = Mathf.Atan2(lookDir.x, lookDir.z) * Mathf.Rad2Deg;
            stage.levelCamera = camera;
            created.Add(stage);
        }

        Undo.RecordObject(gameManager, "Add Uptown stages");
        var levels = gameManager.levels.Where(l => l != null).ToList();
        int finale = levels.FindIndex(l => l.flipsRequired <= 0);
        int insertAt = finale >= 0 ? finale : levels.Count;
        levels.InsertRange(insertAt, created);
        gameManager.levels = levels.ToArray();

        int needed = BuildingCatalog.HighestHouseNumber + 1;
        if (gameManager.housesFlipped == null || gameManager.housesFlipped.Length < needed)
        {
            var flipped = new bool[needed];
            if (gameManager.housesFlipped != null) Array.Copy(gameManager.housesFlipped, flipped, gameManager.housesFlipped.Length);
            gameManager.housesFlipped = flipped;
        }
        EditorUtility.SetDirty(gameManager);
        report.AppendLine($"• Added {created.Count} stages as levels {insertAt + 1}–{insertAt + created.Count}, before the finale. " +
                          "Each has a spawn point and a camera that scales with the player.");
        if (insertAt != BuildingCatalog.FirstStageIndex)
            report.AppendLine($"• Note: the stages were balanced to start at level {BuildingCatalog.FirstStageIndex + 1}; " +
                              "with a different number of levels before them, check the weights in BuildingCatalog.");
    }

    /// <summary>Removes stage slots whose objects were deleted (after a rebuild).</summary>
    private static void DropMissingStages(GameManager gameManager)
    {
        if (gameManager.levels == null || gameManager.levels.All(l => l != null)) return;
        Undo.RecordObject(gameManager, "Remove old Uptown stages");
        gameManager.levels = gameManager.levels.Where(l => l != null).ToArray();
        EditorUtility.SetDirty(gameManager);
    }

    /// <summary>Builds one building as a Flippable prefab asset and returns it.</summary>
    private static GameObject SaveBuildingPrefab(BuildingTier tier, Transform pivotTemplate, int layer)
    {
        var model = Load(tier.Model);
        if (model == null) return null;
        EnsureFolder(BuildingPrefabFolder);

        var go = NewFlippable(tier.Name, null, model, Vector3.zero, 0f, 1f, tier.Mass, tier.HouseNumber, null, pivotTemplate);
        try
        {
            var visual = go.transform.GetChild(0);
            var b = RendererBounds(visual.gameObject);
            if (b.size.x > 0.01f) visual.localScale *= tier.Width / b.size.x;
            Settle(go.transform, visual, Vector3.zero);
            FitColliders(go);
            PlacePivot(go.transform);
            go.layer = layer;

            var flippable = go.GetComponent<Flippable>();
            flippable.launchScale = BuildingCatalog.LaunchScale(tier.Mass);
            flippable.flipCooldownSeconds = 5f;

            // The pivot copied from the scene aims at the scene's player; a prefab can't keep that.
            // Flippable aims it at the player when the game starts.
            foreach (var constraint in go.GetComponentsInChildren<LookAtConstraint>(true))
                constraint.SetSources(new List<ConstraintSource>());

            string path = $"{BuildingPrefabFolder}/Flippable {tier.HouseNumber:00} {tier.Name}.prefab";
            return PrefabUtility.SaveAsPrefabAsset(go, path);
        }
        finally
        {
            Undo.DestroyObjectImmediate(go);
        }
    }

    private static void AimPivotAt(GameObject building, Transform player)
    {
        foreach (var constraint in building.GetComponentsInChildren<LookAtConstraint>(true))
        {
            Undo.RecordObject(constraint, "Aim pivot");
            constraint.SetSources(new List<ConstraintSource> { new ConstraintSource { sourceTransform = player, weight = 1f } });
            constraint.constraintActive = true;
            constraint.enabled = false;
        }
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        string parent = System.IO.Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(folder));
    }

    /// <summary>The layer the neighborhood's houses use, so the buildings collide the same way.</summary>
    private static int HouseLayer()
    {
        var house = UnityEngine.Object.FindObjectsByType<Flippable>(FindObjectsInactive.Exclude)
            .FirstOrDefault(f => f.houseNumber == 4 && !IsUptown(f.transform));
        return house != null ? house.gameObject.layer : 0;
    }

    /// <summary>Everything already built: houses, props, fences and streets (not the grass).</summary>
    private static Bounds OccupiedBounds(Transform player)
    {
        var bounds = new Bounds(player.position, Vector3.zero);
        void Add(GameObject go)
        {
            var b = RendererBounds(go);
            if (b.size != Vector3.zero) bounds.Encapsulate(b);
        }
        foreach (var f in UnityEngine.Object.FindObjectsByType<Flippable>(FindObjectsInactive.Exclude))
            if (!IsUptown(f.transform)) Add(f.gameObject);
        var neighborhood = GameObject.Find(RootName);
        if (neighborhood != null)
            foreach (Transform child in neighborhood.transform)
                if (child.name != "Grass") Add(child.gameObject);
        return bounds;
    }
}
