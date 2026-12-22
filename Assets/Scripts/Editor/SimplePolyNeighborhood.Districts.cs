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
/// House Flippin ▸ Build Districts (Uptown, Downtown, City Center).
///
/// Builds each district in <see cref="BuildingCatalog.Districts"/> on the side of the town with the
/// most free ground: a road with props, with the district's buildings in a row on each side
/// (the tiers marked NearSide, usually shops and landmarks, between the town and the road).
/// Each building is saved as a Flippable prefab in Assets/Prefabs/Buildings (one box collider,
/// no mesh colliders) and placed in the scene. The catalog's stages are added before the finale,
/// each with a spawn point and a camera that follows the player and pulls back as they grow.
/// Every building is there two or three times (<see cref="BuildingCatalog.CopiesOf"/>), over two parallel
/// roads joined by cross streets at both ends and through the middle, so a stage can be cleared more
/// than one way. Wherever a district runs off the ground, grass-covered ground is added under it.
/// Run it again to rebuild every district. At the end, Connect Roads joins all the streets and
/// Build Shore makes the town an island (the map edge).
/// </summary>
public static partial class SimplePolyNeighborhood
{
    private static string DistrictRootName(string district) => "==== " + district.ToUpperInvariant() + " ====";
    private const string BuildingPrefabFolder = "Assets/Prefabs/Buildings";

    private const float UptownGap = 4f;         // from the neighborhood to the first row
    private const float NearSetback = 3f;       // sidewalk to shop fronts
    private const float FarSetback = 12f;       // sidewalk to house fronts (front yards with trees)
    private const float BuildingGap = 6f;       // between buildings in a row
    private const float LandmarkGap = 14f;      // extra room around landmarks
    private const float BackMargin = 12f;       // behind the far row
    private const float EdgeMargin = 5f;

    /// <summary>True for anything under a district root (Uptown, Downtown...) or one of the extra neighborhoods.</summary>
    private static bool IsDistrict(Transform t)
    {
        if (IsSuburb(t)) return true;
        for (; t != null; t = t.parent)
            foreach (var district in BuildingCatalog.Districts)
                if (t.name == DistrictRootName(district)) return true;
        return false;
    }

    [MenuItem("House Flippin/Build Districts (Uptown, Downtown, City Center)")]
    public static void BuildDistricts()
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

        var existing = BuildingCatalog.Districts.Select(DistrictRootName).Concat(Suburbs.Select(SuburbRootName))
            .Select(GameObject.Find).Where(g => g != null).ToList();
        if (existing.Count > 0 && !EditorUtility.DisplayDialog("Rebuild districts?",
                "The districts are already built. Delete them and build them again?\n\nAny hand edits under the district roots " +
                "and to their stages will be lost. The building prefabs are rewritten.", "Rebuild", "Cancel"))
            return;

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Build Districts");

        var report = new StringBuilder();
        var stages = new List<LevelStage>();
        int failed = 0;
        // Each step on its own: if one goes wrong the rest are still built, and the report says which one and where.
        void Step(string what, Action action)
        {
            try { action(); }
            catch (Exception e)
            {
                failed++;
                Debug.LogException(e);
                string where = e.StackTrace?.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Contains("SimplePolyNeighborhood")) ?? "";
                report.AppendLine($"• {what} stopped with an error: {e.GetType().Name}: {e.Message} {where}");
            }
        }
        Step("Clearing the old districts", () =>
        {
            RemoveShore(); // rebuilt around the new town at the end
            RemoveRoadConnectors();
            foreach (var root in existing) Undo.DestroyObjectImmediate(root);
            DropMissingStages(gameManager);
        });
        Step("Fencing the starting backyards", () => RefenceStartingLots(report));
        Step("The starting loop", () => StartLoop(report));
        report.AppendLine("<b>Neighborhoods</b>");
        for (int i = 0; i < Suburbs.Length; i++)
        {
            int index = i;
            Step(Suburbs[index], () => BuildSuburbInto(Suburbs[index], index, player.transform, report));
        }
        report.AppendLine();
        foreach (var district in BuildingCatalog.Districts)
        {
            report.AppendLine($"<b>{district}</b>");
            Step(district, () => BuildDistrictInto(district, player.transform, report, stages));
            report.AppendLine();
        }
        Step("Adding the stages", () => InsertStages(gameManager, stages, report));
        report.AppendLine().AppendLine("<b>Roads</b>");
        Step("Connecting the roads", () => ConnectRoads(player.transform, report));
        report.AppendLine().AppendLine("<b>Shore</b>");
        Step("The shore, streets and fill", () => BuildShore(player.transform, report));
        report.AppendLine().AppendLine("<b>Performance</b>");
        Step("Optimizing the scene", () => OptimizeSceneInto(report));
        if (failed > 0) report.Insert(0, $"{failed} step(s) went wrong: see the lines marked 'stopped with an error' and the Console.\n\n");

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(player.scene);
        report.AppendLine().AppendLine("Save the scene to keep it. Edit > Undo takes the scene changes back (not the prefab files).");
        Debug.Log("Districts:\n" + report);
        EditorUtility.DisplayDialog("Districts built", report.ToString().Replace("<b>", "").Replace("</b>", ""), "OK");
    }

    private sealed class Placement
    {
        public BuildingTier Tier;
        public bool IsBonus;       // a bonus building (not a stage goal): Tier is unused
        public string Name;
        public bool Landmark;
        public GameObject Prefab;
        public float Width, Depth;
        public bool NearRow;
        public Vector3 Front;   // middle of the building's front, on the ground
        public Vector3 Center;
    }

    private static void BuildDistrictInto(string district, Transform player, StringBuilder report, List<LevelStage> stages)
    {
        var root = new GameObject(DistrictRootName(district));
        Undo.RegisterCreatedObjectUndo(root, "Create district root");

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
        foreach (var tier in BuildingCatalog.Tiers.Where(t => t.District == district))
        {
            var prefab = SaveBuildingPrefab(tier, pivotTemplate, layer, out var footprint);
            if (prefab == null)
            {
                report.AppendLine($"• Skipped {tier.Name}: model {tier.Model} not found.");
                continue;
            }
            placements.Add(new Placement
            {
                Tier = tier,
                Name = tier.Name,
                Landmark = tier.Landmark,
                Prefab = prefab,
                Width = footprint.size.x,
                Depth = footprint.size.z,
                NearRow = tier.NearSide,
            });
        }
        var bonus = new List<Placement>();
        foreach (var extra in BuildingCatalog.Bonus.Where(b => b.District == district))
        {
            var prefab = SaveBonusPrefab(extra, pivotTemplate, layer, out var footprint);
            if (prefab == null)
            {
                report.AppendLine($"• Skipped bonus {extra.Name}: model {extra.Model} not found.");
                continue;
            }
            bonus.Add(new Placement
            {
                IsBonus = true,
                Name = extra.Name,
                Prefab = prefab,
                Width = footprint.size.x,
                Depth = footprint.size.z,
                NearRow = extra.NearSide,
            });
        }
        report.AppendLine($"• Saved {placements.Count} goal and {bonus.Count} bonus building prefabs in {BuildingPrefabFolder}.");
        if (placements.Count == 0) return;

        // ---- Where: the side of the town (with any districts built so far) with the most free ground ----
        var occupied = OccupiedBounds(player, root.transform);
        int across = 2;
        float sign = 1f, bestFree = float.MinValue;
        foreach (var (axis, s) in new[] { (2, 1f), (2, -1f), (0, 1f), (0, -1f) })
        {
            float free = s > 0f ? plane.max[axis] - occupied.max[axis] : occupied.min[axis] - plane.min[axis];
            if (free > bestFree) { bestFree = free; across = axis; sign = s; }
        }
        int along = across == 2 ? 0 : 2;
        float edge = sign > 0f ? occupied.max[across] : occupied.min[across];

        // ---- Copies: every building is here more than once, over parallel roads ----
        // Rows, outward from the town, two to a road: shops facing road r (row 2r), then houses across it
        // (row 2r + 1), which back onto the next road's shops. Cross streets join every road at both ends
        // and through a gap in the middle of every row, so there are loops and more than one way round.
        // The goal buildings are spread over the roads; bonus buildings fill the rows out to an even length.
        const int roads = DistrictRoads;
        var rows = new List<Placement>[roads * 2];
        for (int r = 0; r < rows.Length; r++) rows[r] = new List<Placement>();
        Placement Copy(Placement p, int row) => new Placement
        {
            Tier = p.Tier, IsBonus = p.IsBonus, Name = p.Name, Landmark = p.Landmark, Prefab = p.Prefab,
            Width = p.Width, Depth = p.Depth, NearRow = row % 2 == 0,
        };
        for (int t = 0; t < placements.Count; t++)
        {
            var p = placements[t];
            int copies = BuildingCatalog.CopiesOf(p.Tier);
            for (int c = 0; c < copies; c++)
            {
                int road = (t + c) % roads; // each copy on a different road
                int row = road * 2 + (p.NearRow ? 0 : 1);
                rows[row].Add(Copy(p, row));
            }
        }
        float target = rows.Max(r => RowLength(r));
        int bonusCount = 0;
        if (bonus.Count > 0)
        {
            for (int row = 0; row < rows.Length; row++)
            {
                bool shops = row % 2 == 0;
                var kinds = bonus.Where(b => b.NearRow == shops).ToList();
                if (kinds.Count == 0) kinds = bonus;
                // Fill to the longest row, and at least two bonus buildings a row.
                for (int i = 0; RowLength(rows[row]) < target - 8f || i < 2; i++)
                {
                    rows[row].Add(Copy(kinds[(row * 3 + i) % kinds.Count], row));
                    bonusCount++;
                    if (i > 40) break;
                }
            }
        }
        var rng = new System.Random(777 + district.Length);
        foreach (var row in rows) Shuffle(row, rng);

        float DepthOf(bool near) => rows.Where((r, i) => (i % 2 == 0) == near).SelectMany(r => r).Select(p => p.Depth).DefaultIfEmpty(0f).Max();
        float nearDepth = DepthOf(true);
        float farDepth = DepthOf(false);
        float toRoad = NearSetback + SidewalkWidth + RoadWidth * 0.5f;        // shop front to road centre
        float fromRoad = RoadWidth * 0.5f + SidewalkWidth + FarSetback;       // road centre to house front

        var roadCenters = new float[roads];
        var rowFronts = new float[rows.Length];
        float cursorAcross = edge + sign * UptownGap;
        for (int r = 0; r < roads; r++)
        {
            rowFronts[r * 2] = cursorAcross + sign * nearDepth;
            roadCenters[r] = rowFronts[r * 2] + sign * toRoad;
            rowFronts[r * 2 + 1] = roadCenters[r] + sign * fromRoad;
            cursorAcross = rowFronts[r * 2 + 1] + sign * (farDepth + BackMargin);
        }
        float districtEnd = cursorAcross;

        // ---- Lay out the rows along the roads, split around the middle cross street ----
        float longest = rows.Max(r => RowLength(r)) + CrossGap;
        float minAlong = plane.min[along] + EdgeMargin, maxAlong = plane.max[along] - EdgeMargin;
        float middle = Mathf.Clamp(occupied.center[along], minAlong + longest * 0.5f, maxAlong - longest * 0.5f);
        if (longest > maxAlong - minAlong) middle = plane.center[along]; // the ground is extended to fit below

        Vector3 Point(float alongValue, float acrossValue)
        {
            var p = new Vector3(0f, groundY, 0f);
            p[along] = alongValue;
            p[across] = acrossValue;
            return p;
        }

        void LayHalf(List<Placement> half, float start, float direction, float front, float away)
        {
            // From the middle outward: start is the edge of the cross street's gap.
            float cursor = start;
            foreach (var p in half)
            {
                float room = p.Landmark ? LandmarkGap : BuildingGap;
                if (p.Landmark) cursor += direction * (LandmarkGap - BuildingGap);
                float mid = cursor + direction * p.Width * 0.5f;
                p.Front = Point(mid, front);
                p.Center = Point(mid, front + away * p.Depth * 0.5f);
                cursor += direction * (p.Width + room);
            }
        }
        for (int row = 0; row < rows.Length; row++)
        {
            int split = (rows[row].Count + 1) / 2;
            float away = row % 2 == 0 ? -sign : sign;
            LayHalf(rows[row].Take(split).ToList(), middle - CrossGap * 0.5f, -1f, rowFronts[row], away);
            LayHalf(rows[row].Skip(split).ToList(), middle + CrossGap * 0.5f, 1f, rowFronts[row], away);
        }

        var all = rows.SelectMany(r => r).ToList();
        float lowAlong = all.Count > 0 ? all.Min(p => p.Center[along] - p.Width * 0.5f) : middle - 20f;
        float highAlong = all.Count > 0 ? all.Max(p => p.Center[along] + p.Width * 0.5f) : middle + 20f;
        float streetFrom = lowAlong - StreetOverhang;
        float streetTo = highAlong + StreetOverhang;

        // ---- Ground: cover everything the district needs that has no ground yet ----
        {
            float a0 = Mathf.Min(edge, districtEnd), a1 = Mathf.Max(edge, districtEnd);
            var want = across == 0 ? new Rect2(a0, streetFrom, a1, streetTo) : new Rect2(streetFrom, a0, streetTo, a1);
            float added = CoverGround(want, root.transform, ground, groundY);
            if (added > 0f) report.AppendLine($"• Extended the ground by {added:0} m² with grass so {district} fits.");
        }

        // ---- Streets: the roads along the rows, and cross streets through all of them ----
        int props = 0;
        for (int i = 0; i < roads; i++)
        {
            var street = new Street
            {
                AcrossAxis = across,
                Center = roadCenters[i],
                Toward = sign, // from the shops toward the road
                From = streetFrom,
                To = streetTo,
                GroundY = groundY,
            };
            props += BuildStreet(street, Child(root.transform, $"Street {i + 1}"), k, new System.Random(4242 + district.Length + i), player, pivotTemplate);
        }
        // Both ends, and a third and two thirds of the way along if the rows are long, through the middle gap otherwise.
        var crossings = new List<float> { lowAlong - StreetOverhang * 0.55f, middle, highAlong + StreetOverhang * 0.55f };
        var crossRects = new List<Rect2>();
        for (int i = 0; i < crossings.Count; i++)
            crossRects.AddRange(CrossStreet(Child(root.transform, $"Street Cross {i + 1}"), crossings[i], roadCenters, across, along, groundY, k, player, pivotTemplate));
        int cleared = ClearProps(root.transform, crossRects);
        report.AppendLine($"• Laid {roads} {district} roads with {props} flippable props, joined by {crossings.Count} cross streets" +
                          (cleared > 0 ? $" ({cleared} props moved out of their way)." : "."));

        // ---- Buildings ----
        var buildings = Child(root.transform, "Buildings");
        foreach (var p in all)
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
        report.AppendLine($"• Placed {all.Count} buildings on the {sideName} side of the town: {placements.Count} kinds of goal, " +
                          $"each 2–3 times, and {bonusCount} bonus buildings to flip for XP.");
        // Stage spawns: the first copy of each goal on road 1.
        placements = rows.SelectMany(r => r).Where(p => !p.IsBonus)
            .OrderBy(p => Mathf.Abs(p.Front[across] - roadCenters[0])).ToList();
        float roadCenter = roadCenters[0];

        // ---- Stages ----
        stages.AddRange(AddStages(district, root.transform, placements, roadCenter, sign, across, along, groundY));
    }

    private static List<LevelStage> AddStages(string district, Transform root, List<Placement> placements, float roadCenter,
        float sign, int across, int along, float groundY)
    {
        var stagesRoot = Child(root, "Stages");
        var definitions = BuildingCatalog.Stages();
        var created = new List<LevelStage>();
        for (int i = 0; i < definitions.Length; i++)
        {
            if (!placements.Any(p => p.Tier.Stage == i)) continue; // another district's stage
            var go = new GameObject($"{district} {created.Count + 1}: {definitions[i].Name}");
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
            var camera = RoomTools.CreateCamera($"CM {district} {created.Count + 1}", go.transform);
            var follow = camera.AddComponent<ScaledFollowCamera>();
            follow.yaw = Mathf.Atan2(lookDir.x, lookDir.z) * Mathf.Rad2Deg;
            stage.levelCamera = camera;
            created.Add(stage);
        }
        return created;
    }

    /// <summary>Puts the districts' stages into the level list, before the finale.</summary>
    private static void InsertStages(GameManager gameManager, List<LevelStage> created, StringBuilder report)
    {
        Undo.RecordObject(gameManager, "Add district stages");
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
        Undo.RecordObject(gameManager, "Remove old district stages");
        gameManager.levels = gameManager.levels.Where(l => l != null).ToArray();
        EditorUtility.SetDirty(gameManager);
    }

    /// <summary>Builds one building as a Flippable prefab asset and returns it.</summary>
    private static GameObject SaveBuildingPrefab(BuildingTier tier, Transform pivotTemplate, int layer, out Bounds footprint)
    {
        footprint = new Bounds(Vector3.zero, Vector3.one);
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
            FitShapeColliders(go); // boxes where it stands: yards stay walkable
            footprint = LocalBounds(go.transform);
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

    /// <summary>Builds a bonus building as a Flippable prefab (no house number, so flippable once the player is heavy enough, unless it counts as a goal).</summary>
    private static GameObject SaveBonusPrefab(BonusBuilding bonus, Transform pivotTemplate, int layer, out Bounds footprint)
    {
        footprint = new Bounds(Vector3.zero, Vector3.one);
        var model = Load(bonus.Model);
        if (model == null) return null;
        EnsureFolder(BuildingPrefabFolder);

        // Another of a goal building (the Cottage is a studio) counts toward that goal; the rest are plain bonus buildings.
        int houseNumber = bonus.CountsAs != BonusBuilding.NoGoal ? bonus.CountsAs : Flippable.PropNumber;
        var go = NewFlippable(bonus.Name, null, model, Vector3.zero, 0f, 1f, bonus.Mass, houseNumber, null, pivotTemplate);
        try
        {
            var visual = go.transform.GetChild(0);
            var b = RendererBounds(visual.gameObject);
            if (b.size.x > 0.01f) visual.localScale *= bonus.Width / b.size.x;
            Settle(go.transform, visual, Vector3.zero);
            FitShapeColliders(go);
            footprint = LocalBounds(go.transform);
            PlacePivot(go.transform);
            go.layer = layer;

            var flippable = go.GetComponent<Flippable>();
            flippable.launchScale = BuildingCatalog.LaunchScale(bonus.Mass);
            flippable.flipCooldownSeconds = 5f;
            foreach (var constraint in go.GetComponentsInChildren<LookAtConstraint>(true))
                constraint.SetSources(new List<ConstraintSource>());

            string path = $"{BuildingPrefabFolder}/Flippable Bonus {bonus.Name}.prefab";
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
            .FirstOrDefault(f => f.houseNumber == 4 && !IsDistrict(f.transform));
        return house != null ? house.gameObject.layer : 0;
    }

    /// <summary>Everything already built (houses, props, fences, streets and earlier districts; not grass), except <paramref name="exclude"/>.</summary>
    private static Bounds OccupiedBounds(Transform player, Transform exclude)
    {
        var bounds = new Bounds(player.position, Vector3.zero);
        void Add(GameObject go)
        {
            var b = RendererBounds(go);
            if (b.size != Vector3.zero) bounds.Encapsulate(b);
        }
        foreach (var f in UnityEngine.Object.FindObjectsByType<Flippable>(FindObjectsInactive.Exclude))
            if (!f.transform.IsChildOf(exclude)) Add(f.gameObject);
        var roots = new List<GameObject> { GameObject.Find(RootName) };
        roots.AddRange(BuildingCatalog.Districts.Select(d => GameObject.Find(DistrictRootName(d))));
        roots.AddRange(Suburbs.Select(n => GameObject.Find(SuburbRootName(n))));
        foreach (var r in roots)
        {
            if (r == null || r.transform == exclude) continue;
            foreach (Transform child in r.transform)
                if (child.name != "Grass" && child.name != "Ground Extension" && child.name != "Stages") Add(child.gameObject);
        }
        return bounds;
    }
}
