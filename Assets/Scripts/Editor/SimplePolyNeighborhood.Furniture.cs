using System.Collections.Generic;
using System.Linq;
using System.Text;
using HouseFlippin.Core;
using UnityEditor;
using UnityEngine;

/// <summary>
/// House Flippin ▸ Furnish Starting House (Kenney Furniture).
/// Furnishes the starting house room by room with the Kenney Furniture Kit (CC0), from
/// <see cref="FurnitureCatalog"/>: a dining room where the player starts (Room 4), a living room to the
/// right of the entry hall (Room 1) and a bedroom upstairs (Room 5). Each room is found by its camera
/// zone. Pieces are sized to the room's real ceiling height, stand on clear floor inside the room,
/// back onto a wall facing in (or sit round the table, or in front of the sofa), and keep clear of the
/// player's start and the dollhouses. Every piece is a light flippable prop (house number -1).
/// Run it again to redo it: it replaces what it placed before.
/// </summary>
public static partial class SimplePolyNeighborhood
{
    private const string FurnitureRoot = "Assets/Kenney-furniture-FBX format/";
    private const string FurnitureGroupName = "==== FURNITURE ====";

    /// <summary>
    /// The way a Kenney model faces, in its own space. If the sofas and beds end up facing the wall,
    /// change this to Vector3.forward and run the tool again.
    /// </summary>
    private static readonly Vector3 KenneyFront = Vector3.back;

    /// <summary>Space kept clear round the player's start and each dollhouse, in metres.</summary>
    private const float KeepClear = 0.9f;
    private const float WallGap = 0.05f;

    private sealed class Room
    {
        public FurnitureRoom Kind;
        public string ZoneName;
        public Rect Floor;      // inside of the room on the floor (x, z), a little in from the walls
        public float FloorY;
        public float Height;
        public float Scale;
        public Transform Group;
        public readonly List<GameObject> Placed = new List<GameObject>();
        public GameObject Table, Sofa;
        /// <summary>Why spots were turned down, for the report when nothing fits.</summary>
        public readonly Dictionary<string, int> Refused = new Dictionary<string, int>();
        public void Refuse(string why) => Refused[why] = Refused.TryGetValue(why, out var n) ? n + 1 : 1;
    }

    [MenuItem("House Flippin/Furnish Starting House (Kenney Furniture)")]
    public static void FurnishStartingHouse()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(FurnitureRoot + "table.fbx") == null)
        {
            EditorUtility.DisplayDialog("Kenney Furniture Kit not found", "Could not find the furniture models at\n" + FurnitureRoot, "OK");
            return;
        }
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player == null)
        {
            EditorUtility.DisplayDialog("House Flippin'", "Open GameScene first. It needs the object tagged Player.", "OK");
            return;
        }

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Furnish Starting House");

        var old = GameObject.Find(FurnitureGroupName);
        if (old != null && !EditorUtility.DisplayDialog("Furnish Starting House",
                "The house is already furnished. Running this again replaces all of it, including pieces you moved or removed by hand.\n\n(Undo brings it back.)",
                "Replace it", "Cancel"))
        {
            Undo.CollapseUndoOperations(undoGroup);
            return;
        }
        if (old != null) Undo.DestroyObjectImmediate(old);
        Physics.SyncTransforms();

        var root = new GameObject(FurnitureGroupName);
        Undo.RegisterCreatedObjectUndo(root, "Create furniture");

        var report = new StringBuilder();
        var keepClear = new List<Vector3> { player.transform.position };
        keepClear.AddRange(Object.FindObjectsByType<Flippable>(FindObjectsInactive.Exclude)
            .Where(f => f.houseNumber == 0).Select(f => RendererBounds(f.gameObject).center));

        var zones = Object.FindObjectsByType<CameraZone>(FindObjectsInactive.Include);
        var rooms = new Dictionary<FurnitureRoom, Room>();
        foreach (FurnitureRoom kind in System.Enum.GetValues(typeof(FurnitureRoom)))
        {
            string name = FurnitureCatalog.ZoneName(kind);
            var zone = zones.FirstOrDefault(z => z.name == name);
            if (zone == null) { report.AppendLine($"• {kind}: no camera room called \"{name}\", so it's left empty."); continue; }
            var room = MeasureRoom(kind, zone, root.transform);
            if (room == null) { report.AppendLine($"• {kind} ({name}): couldn't find its floor, so it's left empty."); continue; }
            rooms[kind] = room;
        }

        var pivotTemplate = FindPivotTemplate();
        var skipped = new List<string>();
        foreach (var piece in FurnitureCatalog.Pieces)
        {
            if (!rooms.TryGetValue(piece.Room, out var room)) continue;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FurnitureRoot + piece.Model + ".fbx");
            if (prefab == null) { skipped.Add(piece.Model + " (no model)"); continue; }
            float scale = ScaleFor(prefab, piece) * room.Scale;
            if (scale <= 0f) { skipped.Add(piece.Model + " (empty model)"); continue; }

            var go = PlacePiece(piece, prefab, scale, room, keepClear, player.transform, pivotTemplate);
            if (go == null) { skipped.Add($"{piece.Model} ({piece.Room}: no room)"); continue; }
            room.Placed.Add(go);
            if (piece.Spot == FurnitureSpot.Middle && room.Table == null && FlipKinds.Of(piece.Model, Flippable.PropNumber).HasFlag(FlipKind.Table)) room.Table = go;
            if (piece.Model.StartsWith("loungeSofa")) room.Sofa = go;
            Physics.SyncTransforms();
        }

        Undo.CollapseUndoOperations(undoGroup);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(player.scene);

        foreach (var room in rooms.Values)
            report.AppendLine($"• {room.Kind} ({room.ZoneName}, ceiling {room.Height:0.0} m, sizes x{room.Scale:0.00}): " +
                              (room.Placed.Count > 0 ? string.Join(", ", room.Placed.Select(p => p.name)) : "nothing fitted") +
                              (room.Placed.Count < FurnitureCatalog.Pieces.Count(p => p.Room == room.Kind) && room.Refused.Count > 0
                                  ? "\n    spots turned down: " + string.Join(", ", room.Refused.OrderByDescending(r => r.Value).Take(4).Select(r => $"{r.Key} ×{r.Value}"))
                                  : ""));
        if (skipped.Count > 0) report.AppendLine("Left out: " + string.Join(", ", skipped) + ".");
        foreach (var room in rooms.Values)
            report.AppendLine($"  {room.Kind} floor at y {room.FloorY:0.00}, inside x {room.Floor.xMin:0.0}–{room.Floor.xMax:0.0}, z {room.Floor.yMin:0.0}–{room.Floor.yMax:0.0}");
        report.AppendLine("\nCheck each room in the Scene view, nudge anything that looks off, then save the scene. " +
                          "If the sofa and bed face the wall, flip KenneyFront in SimplePolyNeighborhood.Furniture.cs and run it again.");
        Debug.Log(report.ToString());
        EditorUtility.DisplayDialog("Furnish Starting House", report.ToString(), "OK");
    }

    /// <summary>
    /// House Flippin ▸ Refit Furniture Colliders: after moving furniture models by hand, moves each piece's
    /// object onto its model (on the floor, under its middle) without moving the model, then fits its box
    /// collider and flip pivot to the model again. Run it whenever you've moved a model rather than its
    /// parent object, then save the scene.
    /// </summary>
    [MenuItem("House Flippin/Refit Furniture Colliders")]
    public static void RefitFurnitureColliders()
    {
        var group = GameObject.Find(FurnitureGroupName);
        if (group == null)
        {
            EditorUtility.DisplayDialog("Refit Furniture Colliders", "No " + FurnitureGroupName + " in the open scene.", "OK");
            return;
        }
        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Refit Furniture Colliders");
        var moved = new List<string>();
        int count = 0;
        foreach (var flippable in group.GetComponentsInChildren<Flippable>(true))
        {
            var go = flippable.gameObject;
            var pivot = go.transform.Find(PivotName);
            var children = new List<Transform>();
            foreach (Transform child in go.transform) children.Add(child);
            Undo.RecordObject(go.transform, "Refit furniture");
            foreach (var c in children) Undo.RecordObject(c, "Refit furniture");
            foreach (var c in go.GetComponents<Collider>()) Undo.RecordObject(c, "Refit furniture");

            // The model's footprint, from its renderers (not the pivot's).
            Bounds model = default;
            bool any = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (pivot != null && r.transform.IsChildOf(pivot)) continue;
                if (!any) { model = r.bounds; any = true; } else model.Encapsulate(r.bounds);
            }
            if (!any) continue;
            count++;
            var target = new Vector3(model.center.x, model.min.y, model.center.z);
            if ((target - go.transform.position).sqrMagnitude > 0.0004f)
            {
                moved.Add(go.name);
                // Move the object onto the model and its children back, so nothing moves on screen.
                var worldPoses = children.Select(c => (c, c.position, c.rotation)).ToList();
                go.transform.position = target;
                foreach (var (c, p, r) in worldPoses) c.SetPositionAndRotation(p, r);
            }
            FitColliders(go);
            PlacePivot(go.transform);
        }
        Undo.CollapseUndoOperations(undoGroup);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(group.scene);
        string message = $"Refitted {count} pieces." + (moved.Count > 0 ? "\nMoved onto their models: " + string.Join(", ", moved) + "." : "") + "\n\nSave the scene to keep it.";
        Debug.Log(message);
        EditorUtility.DisplayDialog("Refit Furniture Colliders", message, "OK");
    }

    // ---------- The rooms ----------

    /// <summary>The room's floor from its camera zone: the box on the ground, the floor height under the middle, the ceiling above.</summary>
    private static Room MeasureRoom(FurnitureRoom kind, CameraZone zone, Transform root)
    {
        var t = zone.transform;
        var half = zone.size * 0.5f;
        var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
        for (int i = 0; i < 8; i++)
        {
            var local = zone.center + new Vector3((i & 1) == 0 ? -half.x : half.x, (i & 2) == 0 ? -half.y : half.y, (i & 4) == 0 ? -half.z : half.z);
            var w = t.TransformPoint(local);
            min = Vector3.Min(min, w);
            max = Vector3.Max(max, w);
        }
        var middle = (min + max) * 0.5f;

        // The floor: the first fixed thing straight down from the middle of the box (from half way up,
        // so a box drawn up into the roof doesn't find the roof).
        if (!FixedHit(middle, Vector3.down, middle.y - min.y + 1f, out var floor)) return null;
        // The ceiling: straight up from the floor (or the top of the box if there's none).
        float ceiling = FixedHit(floor.point + Vector3.up * 0.05f, Vector3.up, 6f, out var up) ? up.point.y : max.y;
        float height = Mathf.Max(1f, ceiling - floor.point.y);

        // The walls: out from the middle at knee height, so a zone drawn past a wall doesn't put furniture in it.
        var knee = floor.point + Vector3.up * 0.4f;
        float WallAt(Vector3 dir, float zoneEdge, bool positive)
        {
            if (!FixedHit(knee, dir, 12f, out var wall)) return zoneEdge; // an open doorway: the zone's edge will do
            float hitAt = positive ? Vector3.Dot(wall.point, dir) : -Vector3.Dot(wall.point, dir);
            return positive ? Mathf.Min(zoneEdge, hitAt) : Mathf.Max(zoneEdge, hitAt);
        }
        float xMax = WallAt(Vector3.right, max.x, true), xMin = WallAt(Vector3.left, min.x, false);
        float zMax = WallAt(Vector3.forward, max.z, true), zMin = WallAt(Vector3.back, min.z, false);

        var group = new GameObject(kind + " furniture");
        Undo.RegisterCreatedObjectUndo(group, "Create furniture");
        group.transform.SetParent(root, false);

        return new Room
        {
            Kind = kind,
            ZoneName = zone.name,
            Floor = Rect.MinMaxRect(xMin, zMin, xMax, zMax),
            FloorY = floor.point.y,
            Height = height,
            Scale = Mathf.Clamp(height / FurnitureCatalog.RoomHeight, 0.6f, 1.3f),
            Group = group.transform,
        };
    }

    /// <summary>
    /// Props (house number -1, furniture included), the level 1 dollhouses (0) and the player: things
    /// standing in a room, not part of it. The house being furnished is a flippable too (a higher
    /// number), and its walls and floors count.
    /// </summary>
    private static bool IsLoose(Collider c)
    {
        if (c.GetComponentInParent<CharacterController>() != null) return true;
        var f = c.GetComponentInParent<Flippable>();
        return f != null && f.houseNumber <= 0;
    }

    /// <summary>A raycast for walls, floors and ceilings: ignores triggers and loose things.</summary>
    private static bool FixedHit(Vector3 from, Vector3 dir, float distance, out RaycastHit hit)
    {
        var hits = Physics.RaycastAll(from, dir, distance, ~0, QueryTriggerInteraction.Ignore);
        foreach (var h in hits.OrderBy(h => h.distance))
        {
            if (IsLoose(h.collider)) continue;
            hit = h;
            return true;
        }
        hit = default;
        return false;
    }

    // ---------- Sizes ----------

    /// <summary>The scale that gives the model its real size (height, or longest side on the floor), measured from a throwaway copy.</summary>
    private static float ScaleFor(GameObject prefab, FurniturePiece piece)
    {
        var probe = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        try
        {
            probe.transform.localScale = Vector3.one;
            var b = RendererBounds(probe);
            float measured = piece.ByLength ? Mathf.Max(b.size.x, b.size.z) : b.size.y;
            return measured > 0.0001f ? piece.Size / measured : 0f;
        }
        finally { Object.DestroyImmediate(probe); }
    }

    // ---------- Placing ----------

    private struct Candidate
    {
        public Vector3 Point;   // middle of the footprint, on the floor
        public float Yaw;
        public float Score;     // lower is better
    }

    private static GameObject PlacePiece(FurniturePiece piece, GameObject prefab, float scale, Room room,
        List<Vector3> keepClear, Transform player, Transform pivotTemplate)
    {
        var candidates = new List<Candidate>();
        var floorMiddle = new Vector3(room.Floor.center.x, room.FloorY, room.Floor.center.y);

        // A copy to measure and test with, turned to each yaw in turn.
        var go = NewFlippable(piece.Model, room.Group, prefab, floorMiddle, 0f, scale, piece.Mass, Flippable.PropNumber, player, pivotTemplate);
        go.GetComponent<Flippable>().flipCooldownSeconds = 3f;
        var own = go.GetComponentsInChildren<Collider>();

        switch (piece.Spot)
        {
            case FurnitureSpot.Wall:
                foreach (var yaw in new[] { 0f, 90f, 180f, 270f }) AddWallCandidates(go, yaw, room, candidates);
                break;
            case FurnitureSpot.Middle:
                AddMiddleCandidates(go, room, candidates);
                break;
            case FurnitureSpot.AtTable:
                if (room.Table != null) AddAroundCandidates(go, room.Table, room, candidates, facing: true);
                if (candidates.Count == 0) AddMiddleCandidates(go, room, candidates);
                break;
            case FurnitureSpot.BeforeSofa:
                if (room.Sofa != null) AddInFrontCandidates(go, room.Sofa, candidates);
                if (candidates.Count == 0) AddMiddleCandidates(go, room, candidates);
                break;
        }

        // Spread out: prefer spots away from what's already in the room.
        foreach (var c in candidates.OrderBy(c => c.Score - 0.15f * NearestPlaced(c.Point, room)))
        {
            Pose(go, c.Yaw, c.Point);
            if (Fits(go, own, room, keepClear)) return go;
        }
        Undo.DestroyObjectImmediate(go);
        return null;
    }

    /// <summary>Turns the piece and moves its footprint's middle onto the point, standing on the floor.</summary>
    private static void Pose(GameObject go, float yaw, Vector3 point)
    {
        // Turn so the model's front points along yaw.
        float frontYaw = Mathf.Atan2(KenneyFront.x, KenneyFront.z) * Mathf.Rad2Deg;
        go.transform.rotation = Quaternion.Euler(0f, yaw - frontYaw, 0f);
        Physics.SyncTransforms();
        var b = RendererBounds(go);
        go.transform.position += new Vector3(point.x - b.center.x, point.y - b.min.y, point.z - b.center.z);
        Physics.SyncTransforms();
    }

    private static Vector3 FootprintAt(GameObject go, float yaw)
    {
        Pose(go, yaw, go.transform.position);
        return RendererBounds(go).size;
    }

    /// <summary>Spots along each wall, back to the wall, facing into the room.</summary>
    private static void AddWallCandidates(GameObject go, float yaw, Room room, List<Candidate> list)
    {
        var size = FootprintAt(go, yaw);
        var r = room.Floor;
        var face = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward; // facing into the room
        // Which wall faces that way: the piece's back is on the opposite side.
        float hx = size.x * 0.5f + WallGap, hz = size.z * 0.5f + WallGap;
        const float step = 0.25f;
        if (face.z > 0.5f) for (float x = r.xMin + hx; x <= r.xMax - hx; x += step) list.Add(new Candidate { Point = new Vector3(x, room.FloorY, r.yMin + hz), Yaw = yaw, Score = 0f });
        else if (face.z < -0.5f) for (float x = r.xMin + hx; x <= r.xMax - hx; x += step) list.Add(new Candidate { Point = new Vector3(x, room.FloorY, r.yMax - hz), Yaw = yaw, Score = 0f });
        else if (face.x > 0.5f) for (float z = r.yMin + hz; z <= r.yMax - hz; z += step) list.Add(new Candidate { Point = new Vector3(r.xMin + hx, room.FloorY, z), Yaw = yaw, Score = 0f });
        else for (float z = r.yMin + hz; z <= r.yMax - hz; z += step) list.Add(new Candidate { Point = new Vector3(r.xMax - hx, room.FloorY, z), Yaw = yaw, Score = 0f });
    }

    /// <summary>Spots out on the floor, the middle of the room first, its long side along the room's.</summary>
    private static void AddMiddleCandidates(GameObject go, Room room, List<Candidate> list)
    {
        var r = room.Floor;
        float along = r.width >= r.height ? 90f : 0f; // a long side along the room's long side
        foreach (var yaw in new[] { along, along + 90f })
        {
            var size = FootprintAt(go, yaw);
            float hx = size.x * 0.5f + WallGap, hz = size.z * 0.5f + WallGap;
            for (float x = r.xMin + hx; x <= r.xMax - hx; x += 0.2f)
                for (float z = r.yMin + hz; z <= r.yMax - hz; z += 0.2f)
                {
                    var p = new Vector3(x, room.FloorY, z);
                    list.Add(new Candidate { Point = p, Yaw = yaw, Score = Vector2.Distance(new Vector2(x, z), r.center) + (yaw == along ? 0f : 0.3f) });
                }
        }
    }

    /// <summary>Round a table, one on each side, facing it.</summary>
    private static void AddAroundCandidates(GameObject go, GameObject table, Room room, List<Candidate> list, bool facing)
    {
        var tb = RendererBounds(table);
        foreach (var yaw in new[] { 0f, 90f, 180f, 270f })
        {
            var size = FootprintAt(go, yaw);
            var face = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            // Facing the table: the chair is on the side the face points away from.
            float dx = -face.x * (tb.extents.x + size.x * 0.5f + 0.05f);
            float dz = -face.z * (tb.extents.z + size.z * 0.5f + 0.05f);
            var p = new Vector3(tb.center.x + dx, room.FloorY, tb.center.z + dz);
            list.Add(new Candidate { Point = p, Yaw = yaw, Score = -1f });
        }
    }

    /// <summary>In front of the sofa, a little out from it.</summary>
    private static void AddInFrontCandidates(GameObject go, GameObject sofa, List<Candidate> list)
    {
        var sb = RendererBounds(sofa);
        var face = Vector3.ProjectOnPlane(sofa.transform.rotation * KenneyFront, Vector3.up).normalized;
        float yaw = Mathf.Round(Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg / 90f) * 90f;
        var size = FootprintAt(go, yaw);
        float depthSofa = Mathf.Abs(face.x) > 0.5f ? sb.extents.x : sb.extents.z;
        float depthTable = Mathf.Abs(face.x) > 0.5f ? size.x * 0.5f : size.z * 0.5f;
        for (float gap = 0.35f; gap <= 0.8f; gap += 0.15f)
        {
            var p = sb.center + face * (depthSofa + gap + depthTable);
            list.Add(new Candidate { Point = new Vector3(p.x, sb.min.y, p.z), Yaw = yaw, Score = -1f + gap });
        }
    }

    private static float NearestPlaced(Vector3 point, Room room)
    {
        float best = 3f; // past this it makes no difference
        foreach (var p in room.Placed)
        {
            if (p == null) continue;
            var c = p.transform.position;
            best = Mathf.Min(best, Vector2.Distance(new Vector2(point.x, point.z), new Vector2(c.x, c.z)));
        }
        return best;
    }

    /// <summary>
    /// Inside the room, with floor under every corner (not over the stairwell), nothing in the way
    /// (walls, other furniture, the dollhouses) and clear of the player's start.
    /// </summary>
    private static bool Fits(GameObject go, Collider[] own, Room room, List<Vector3> keepClear)
    {
        var b = RendererBounds(go);
        if (b.min.x < room.Floor.xMin - 0.01f || b.max.x > room.Floor.xMax + 0.01f ||
            b.min.z < room.Floor.yMin - 0.01f || b.max.z > room.Floor.yMax + 0.01f) { room.Refuse("past the walls"); return false; }
        if (b.size.y > room.Height - 0.1f) { room.Refuse("taller than the ceiling"); return false; }

        foreach (var k in keepClear)
        {
            var nearest = b.ClosestPoint(new Vector3(k.x, b.center.y, k.z));
            if (Vector2.Distance(new Vector2(nearest.x, nearest.z), new Vector2(k.x, k.z)) < KeepClear) { room.Refuse("too near the start or a dollhouse"); return false; }
        }

        foreach (var c in own) c.enabled = false; // don't find itself
        try
        {
            for (int i = 0; i < 5; i++)
            {
                var at = i == 4 ? b.center : new Vector3((i & 1) == 0 ? b.min.x + 0.05f : b.max.x - 0.05f, 0f, (i & 2) == 0 ? b.min.z + 0.05f : b.max.z - 0.05f);
                if (!FixedHit(new Vector3(at.x, room.FloorY + 0.3f, at.z), Vector3.down, 0.6f, out var hit)) { room.Refuse("no floor under it"); return false; }
                if (Mathf.Abs(hit.point.y - room.FloorY) > 0.08f) { room.Refuse("floor not level (" + hit.collider.name + ")"); return false; }
            }
            var half = b.extents - new Vector3(0.02f, 0.04f, 0.02f);
            var centre = b.center + Vector3.up * 0.05f;
            foreach (var c in Physics.OverlapBox(centre, half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c.GetComponentInParent<CharacterController>() != null) continue;
                room.Refuse("in the way: " + c.name);
                return false;
            }
            return true;
        }
        finally { foreach (var c in own) if (c != null) c.enabled = true; }
    }
}
