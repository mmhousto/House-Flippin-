using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HouseFlippin.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// One-click scene setup for Milestone 1. Safe to run again: it offers to rebuild what it made.
/// Everything it does can be undone with Ctrl+Z.
/// </summary>
public static class Milestone1SceneSetup
{
    private const string LevelsRootName = "==== LEVELS ====";
    private const string VfxFolder = "Assets/Materials/VFX";
    private const string DustTexturePath = VfxFolder + "/SoftPuff.png";
    private const string DustMaterialPath = VfxFolder + "/FlipDust.mat";

    /// <summary>Rooms in the starting house stop switching cameras after this level (the player outgrows them).</summary>
    private const int StartingHouseLastLevel = 2;

    [MenuItem("House Flippin/Set Up Milestone 1 Scene", priority = 0)]
    public static void Run()
    {
        var gameManager = Object.FindAnyObjectByType<GameManager>();
        var player = GameObject.FindGameObjectWithTag("Player");
        if (gameManager == null || player == null)
        {
            EditorUtility.DisplayDialog("House Flippin'", "Open GameScene first. It needs a GameManager and an object tagged Player.", "OK");
            return;
        }

        var oldLevels = GameObject.Find(LevelsRootName);
        var oldZones = RoomTools.ZonesRoot(false);
        if (oldLevels != null || oldZones != null)
        {
            if (!EditorUtility.DisplayDialog("House Flippin'",
                    "This scene was already set up. Rebuild the levels and camera rooms? Changes you made to them will be replaced.",
                    "Rebuild", "Cancel"))
                return;
        }

        Undo.SetCurrentGroupName("Set Up Milestone 1 Scene");
        int undoGroup = Undo.GetCurrentGroup();
        if (oldLevels != null) Undo.DestroyObjectImmediate(oldLevels);
        if (oldZones != null) Undo.DestroyObjectImmediate(oldZones.gameObject);

        var report = new StringBuilder();
        CreateLevels(gameManager, report);

        var house = FindStartingHouse(player.transform);
        if (house == null)
        {
            report.AppendLine("• Couldn't find a Flippable house around the player's start, so no rooms were made. Use House Flippin > Add Camera Room Here.");
        }
        else
        {
            report.AppendLine($"• Starting house: {house.name}");
            CreateZones(gameManager, house, report);
            AddDoors(house, report);
        }

        SetUpPlayer(player, report);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(gameManager.gameObject.scene);
        Debug.Log("House Flippin' scene setup:\n" + report);
        EditorUtility.DisplayDialog("House Flippin' scene setup", report + "\nSave the scene (Ctrl+S) to keep these changes.", "OK");
    }

    [MenuItem("House Flippin/Add Camera Room Here", priority = 20)]
    public static void AddRoomAtSceneView()
    {
        var view = SceneView.lastActiveSceneView;
        if (view == null)
        {
            EditorUtility.DisplayDialog("House Flippin'", "Open a Scene view and move its pivot (press F on something) into the room first.", "OK");
            return;
        }

        Vector3 point = view.pivot;
        var house = FindHouseAt(point);
        Quaternion frame = house != null ? Quaternion.Euler(0f, house.eulerAngles.y, 0f) : Quaternion.identity;
        if (!RoomTools.TryDetectRoom(point, frame, house, out var box, out string problem))
        {
            box = new RoomTools.RoomBox { center = point + Vector3.up * 1.25f, rotation = frame, size = new Vector3(4f, 2.5f, 4f), floorY = point.y };
            Debug.LogWarning($"Add Camera Room: couldn't measure the room ({problem}). Made a 4 x 2.5 x 4 box; resize it with the handles.");
        }

        bool rootExisted = RoomTools.ZonesRoot(false) != null;
        var root = RoomTools.ZonesRoot(true);
        if (!rootExisted) Undo.RegisterCreatedObjectUndo(root.gameObject, "Add Camera Room");
        int count = root.GetComponentsInChildren<CameraZone>(true).Length + 1;
        var camera = RoomTools.CreateCamera("CM Room " + count, root);
        var zone = RoomTools.CreateZone("Room " + count, root, box, 10, 0, true, camera);
        camera.transform.SetParent(zone.transform, true);
        RoomTools.PlaceCamera(zone, ReferenceForward(Object.FindAnyObjectByType<GameManager>()));
        Undo.RegisterCreatedObjectUndo(zone.gameObject, "Add Camera Room");
        Selection.activeGameObject = zone.gameObject;
        EditorSceneManager.MarkSceneDirty(zone.gameObject.scene);
    }

    // ---------- Levels ----------

    private static void CreateLevels(GameManager gameManager, StringBuilder report)
    {
        var root = new GameObject(LevelsRootName);
        Undo.RegisterCreatedObjectUndo(root, "Create levels");
        var definitions = DefaultLevels.Create();
        var stages = new LevelStage[definitions.Length];
        for (int i = 0; i < definitions.Length; i++)
        {
            var go = new GameObject($"Level {i + 1}: {definitions[i].Name}");
            go.transform.SetParent(root.transform, false);
            var stage = go.AddComponent<LevelStage>();
            stage.CopyFrom(definitions[i]);
            stage.levelCamera = gameManager.cams != null && i < gameManager.cams.Length ? gameManager.cams[i] : null;
            stages[i] = stage;
        }

        Undo.RecordObject(gameManager, "Assign levels");
        gameManager.levels = stages;
        int highestHouse = definitions.SelectMany(d => d.GoalHouseNumbers).DefaultIfEmpty(0).Max();
        if (gameManager.housesFlipped == null || gameManager.housesFlipped.Length <= highestHouse)
            gameManager.housesFlipped = new bool[highestHouse + 1];
        EditorUtility.SetDirty(gameManager);
        report.AppendLine($"• {stages.Length} levels under \"{LevelsRootName}\" (names, goals and time limits are editable there).");
    }

    // ---------- Rooms ----------

    private static Transform FindStartingHouse(Transform player)
    {
        return FindHouseAt(player.position + Vector3.up * 0.3f);
    }

    private static Transform FindHouseAt(Vector3 point)
    {
        Transform best = null;
        float bestVolume = float.MaxValue;
        foreach (var flippable in Object.FindObjectsByType<Flippable>(FindObjectsInactive.Exclude))
        {
            var renderers = flippable.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) continue;
            Bounds bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            float volume = bounds.size.x * bounds.size.y * bounds.size.z;
            if (bounds.Contains(point) && volume < bestVolume)
            {
                best = flippable.transform;
                bestVolume = volume;
            }
        }
        return best;
    }

    private static void CreateZones(GameManager gameManager, Transform house, StringBuilder report)
    {
        var root = RoomTools.ZonesRoot(true);
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Create camera zones");
        Quaternion frame = Quaternion.Euler(0f, house.eulerAngles.y, 0f);
        Vector3 reference = ReferenceForward(gameManager);

        // One room per ceiling light.
        var rooms = new List<RoomTools.RoomBox>();
        var skipped = new List<string>();
        foreach (var light in house.GetComponentsInChildren<Light>(true))
        {
            if (light.type != LightType.Point && light.type != LightType.Spot) continue;
            Vector3 seed = light.transform.position;
            if (rooms.Any(r => Inside(r, seed))) continue; // second light in a room we already have
            if (RoomTools.TryDetectRoom(seed, frame, house, out var box, out string problem))
                rooms.Add(box);
            else
                skipped.Add($"{light.name}: {problem}");
        }

        float groundFloor = rooms.Count > 0 ? rooms.Min(r => r.floorY) : 0f;
        rooms = rooms.OrderBy(r => r.floorY > groundFloor + 1f ? 1 : 0).ThenBy(r => r.center.x).ThenBy(r => r.center.z).ToList();
        for (int i = 0; i < rooms.Count; i++)
        {
            bool upstairs = rooms[i].floorY > groundFloor + 1f;
            string name = $"Room {i + 1}{(upstairs ? " (upstairs)" : string.Empty)}";
            var camera = RoomTools.CreateCamera("CM " + name, root);
            var zone = RoomTools.CreateZone(name, root, rooms[i], 10, StartingHouseLastLevel, true, camera);
            camera.transform.SetParent(zone.transform, true);
            RoomTools.PlaceCamera(zone, reference);
        }
        report.AppendLine($"• {rooms.Count} rooms found in the house, each with its own camera.");
        foreach (var s in skipped) report.AppendLine($"    skipped light {s}");

        // Whole house: covers hallways and stairs between rooms, using the original house camera.
        GameObject houseCamera = gameManager.cams != null && gameManager.cams.Length > 0 ? gameManager.cams[0] : null;
        if (houseCamera != null && RoomTools.TryFrameBounds(house.GetComponentsInChildren<Renderer>(), frame, out var houseBox))
        {
            if (rooms.Count > 0)
            {
                // Floor to top ceiling only, so standing on the roof doesn't count as inside.
                float bottom = groundFloor - 0.2f;
                float top = rooms.Max(r => r.center.y + r.size.y * 0.5f) + 0.2f;
                houseBox.center.y = (bottom + top) * 0.5f;
                houseBox.size.y = top - bottom;
            }
            RoomTools.CreateZone("Whole House", root, houseBox, 5, StartingHouseLastLevel, true, houseCamera);
            report.AppendLine($"• \"Whole House\" zone uses {houseCamera.name} for spots between rooms.");
        }

        // Yard: inside the fence, using the backyard camera.
        GameObject yardCamera = gameManager.cams != null && gameManager.cams.Length > 1 ? gameManager.cams[1] : null;
        var fence = house.parent != null
            ? house.parent.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.Contains("Fence") && t != house.parent)
            : null;
        if (yardCamera != null && fence != null && RoomTools.TryFrameBounds(fence.GetComponentsInChildren<Renderer>(), frame, out var yardBox))
        {
            yardBox.center.y = yardBox.center.y - yardBox.size.y * 0.5f + 4f;
            yardBox.size.y = 8f;
            RoomTools.CreateZone("Yard", root, yardBox, 0, StartingHouseLastLevel, false, yardCamera);
            report.AppendLine($"• \"Yard\" zone (inside the fence) uses {yardCamera.name}.");
        }
    }

    private static Vector3 ReferenceForward(GameManager gameManager)
    {
        if (gameManager != null && gameManager.cams != null && gameManager.cams.Length > 0 && gameManager.cams[0] != null)
            return gameManager.cams[0].transform.forward;
        return Camera.main != null ? Camera.main.transform.forward : Vector3.forward;
    }

    private static bool Inside(RoomTools.RoomBox box, Vector3 point)
    {
        Vector3 local = Quaternion.Inverse(box.rotation) * (point - box.center);
        Vector3 half = box.size * 0.5f;
        return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y + 0.5f && Mathf.Abs(local.z) <= half.z;
    }

    // ---------- Doors ----------

    private static void AddDoors(Transform house, StringBuilder report)
    {
        int added = 0;
        foreach (var t in house.GetComponentsInChildren<Transform>(true))
        {
            if (!t.name.Contains("Slab") || t.GetComponentInChildren<Renderer>() == null) continue;
            if (t.GetComponent<AutoDoor>() != null) continue;
            Undo.AddComponent<AutoDoor>(t.gameObject);
            added++;
        }
        report.AppendLine(added > 0
            ? $"• {added} doors now swing open when the player walks up to them."
            : "• No new doors needed an AutoDoor.");
    }

    // ---------- Player ----------

    private static void SetUpPlayer(GameObject player, StringBuilder report)
    {
        var juice = player.GetComponent<FlipJuice>();
        if (juice == null) juice = Undo.AddComponent<FlipJuice>(player);

        var material = DustMaterial();
        if (material != null)
        {
            Undo.RecordObject(juice, "Assign dust material");
            juice.dustMaterial = material;
            EditorUtility.SetDirty(juice);
        }
        report.AppendLine("• Player has FlipJuice (sounds, slow motion, shake, dust, flying props). Drop real sounds into its slots any time.");
    }

    private static Material DustMaterial()
    {
        var existing = AssetDatabase.LoadAssetAtPath<Material>(DustMaterialPath);
        if (existing != null) return existing;

        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) return null;

        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder(VfxFolder)) AssetDatabase.CreateFolder("Assets/Materials", "VFX");

        if (AssetDatabase.LoadAssetAtPath<Texture2D>(DustTexturePath) == null)
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size - 0.5f, dy = (y + 0.5f) / size - 0.5f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 2f);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            }
            File.WriteAllBytes(DustTexturePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(DustTexturePath);
            if (AssetImporter.GetAtPath(DustTexturePath) is TextureImporter importer)
            {
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
        }

        var material = new Material(shader) { name = "FlipDust" };
        material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(DustTexturePath));
        FlipJuice.MakeTransparent(material);
        AssetDatabase.CreateAsset(material, DustMaterialPath);
        AssetDatabase.SaveAssets();
        return material;
    }
}
