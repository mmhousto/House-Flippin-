using System.Linq;
using System;
using System.Collections.Generic;
using System.Text;
using HouseFlippin.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// House Flippin ▸ Build Shore (Map Edge).
///
/// Makes the town an island, so the edge of the map is something you can see and not an invisible
/// wall. All the ground (and everything on it, with a strip of grass to spare) is squared off, a sandy
/// beach runs from it down into the sea, and the sea goes out to the horizon. Walking off the beach
/// drops the player into the water, and <see cref="WaterEdge"/> puts them back on the nearest dry land;
/// a house flipped into the sea splashes and sinks. Build Districts runs it at the end; run it again
/// any time the town changes.
/// </summary>
public static partial class SimplePolyNeighborhood
{
    private const string ShoreRootName = "==== SHORE ====";
    private const string ShoreModels = "Assets/Models/Shore";
    private const string ShoreMaterials = "Assets/Materials/Shore";
    private const float ShoreMargin = 20f;   // grass between the outermost things and the beach (where the player is put back)
    private const float BeachWidth = 18f;
    private const float BeachDrop = 1.6f;    // the beach runs this far down, into the water
    private const float WaterBelowGround = 0.6f;
    private const float SeaReach = 2500f;    // how far the sea goes out
    private const float TriggerDepth = 400f;

    [MenuItem("House Flippin/Build Shore (Map Edge)")]
    public static void BuildShoreMenu()
    {
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player == null)
        {
            EditorUtility.DisplayDialog("House Flippin'", "Open GameScene first: no object tagged Player was found.", "OK");
            return;
        }
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Build Shore");
        var report = new StringBuilder();
        try
        {
            BuildShore(player.transform, report);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            report.AppendLine().AppendLine("Stopped with an error (see the Console): " + e.Message);
        }
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(player.scene);
        report.AppendLine().AppendLine("Save the scene to keep it. Edit > Undo takes it back.");
        Debug.Log("Shore:\n" + report);
        EditorUtility.DisplayDialog("Shore built", report.ToString(), "OK");
    }

    private static void RemoveShore()
    {
        var old = GameObject.Find(ShoreRootName);
        if (old != null) Undo.DestroyObjectImmediate(old);
        RemovePaving();
    }

    private static void BuildShore(Transform player, StringBuilder report)
    {
        RemoveShore();
        var root = new GameObject(ShoreRootName);
        Undo.RegisterCreatedObjectUndo(root, "Create shore");

        var ground = FindGround(root.transform);
        if (ground == null)
        {
            report.AppendLine("• No ground plane found, so no shore was built.");
            Undo.DestroyObjectImmediate(root);
            return;
        }
        float groundY = ground.bounds.max.y;
        float waterY = groundY - WaterBelowGround;

        // ---- The island: every bit of ground and everything built, squared off, with grass to spare ----
        var town = OccupiedBounds(player, root.transform);
        var island = ToRect(town);
        foreach (var r in GroundRects(root.transform)) island = Union(island, r);
        var connectors = GameObject.Find(ConnectorsRootName);
        if (connectors != null)
        {
            var b = RendererBounds(connectors);
            if (b.size != Vector3.zero) island = Union(island, ToRect(b));
        }
        foreach (var road in AllRoads()) island = Union(island, RectOf(road));
        island = island.Inflate(ShoreMargin);
        report.AppendLine($"• The town is an island {island.Width:0} x {island.Depth:0} m.");

        // ---- A coast road all the way round, streets on over the open ground, join them all up and pave them ----
        CoastRoad(root.transform, island);
        report.AppendLine("• A coast road runs right round the island, just inside the beach.");
        // Each of these on its own: if one goes wrong, the island still gets its grass, beach and sea.
        void Try(string what, System.Action action)
        {
            try { action(); }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                string where = e.StackTrace?.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Contains("SimplePolyNeighborhood")) ?? "";
                report.AppendLine($"• {what} stopped with an error: {e.GetType().Name}: {e.Message} {where}");
            }
        }
        Try("Carrying the streets on", () => ExtendStreets(root.transform, island, groundY, player, report));
        Try("Connecting the roads", () => ConnectRoads(player, report));
        List<RoadLine> streets = null;
        Try("Paving the roads", () => streets = PaveRoads(groundY, player, report));
        if (streets == null) streets = AllRoads(streetsOnly: true);

        // ---- Buildings along every street, then trees and bushes over the rest ----
        Try("Filling the island", () => FillEmptySpace(root.transform, island, groundY, player, streets, report));

        // ---- One grass and one ground for the whole island ----
        int removed = RemoveOldGrass();
        IslandGround(root.transform, island, ground, groundY);
        report.AppendLine($"• One grass surface and one ground collider cover the whole island{(removed > 0 ? $" (replaced {removed} grass tiles)" : "")}: no gaps.");

        // ---- Beach: sand from the grass down into the sea ----
        var sand = ShoreMaterial("Sand", new Color(0.96f, 0.86f, 0.62f), 0.1f);
        var water = ShoreMaterial("Water", new Color(0.16f, 0.56f, 0.84f), 0.92f);
        var outer = island.Inflate(BeachWidth);
        var beachMesh = SaveShoreMesh(BeachMesh(island, outer, groundY), "Beach");
        var beach = new GameObject("Beach");
        Undo.RegisterCreatedObjectUndo(beach, "Beach");
        beach.transform.SetParent(root.transform, false);
        beach.isStatic = true;
        beach.layer = ground.gameObject.layer;
        beach.AddComponent<MeshFilter>().sharedMesh = beachMesh;
        beach.AddComponent<MeshRenderer>().sharedMaterial = sand;
        var beachCollider = beach.AddComponent<MeshCollider>();
        beachCollider.sharedMesh = beachMesh;
        if (ground.sharedMaterial != null) beachCollider.sharedMaterial = ground.sharedMaterial;
        int rocks = ScatterRocks(root.transform, island, outer, groundY);
        report.AppendLine($"• A {BeachWidth:0} m beach all round runs down into the water{(rocks > 0 ? $", with {rocks} rocks" : "")}.");

        // ---- Sea: out to the horizon, no floor; falling in puts the player back on the shore ----
        var sea = new GameObject("Sea");
        Undo.RegisterCreatedObjectUndo(sea, "Sea");
        sea.transform.SetParent(root.transform, false);
        sea.isStatic = true;
        sea.AddComponent<MeshFilter>().sharedMesh = SaveShoreMesh(SeaMesh(outer, outer.Inflate(SeaReach), waterY), "Sea");
        var seaRenderer = sea.AddComponent<MeshRenderer>();
        seaRenderer.sharedMaterial = water;
        seaRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        var land = island.Inflate(-2f);
        var sides = new[]
        {
            new Rect2(outer.MinX - SeaReach, outer.MaxZ, outer.MaxX + SeaReach, outer.MaxZ + SeaReach), // +z
            new Rect2(outer.MinX - SeaReach, outer.MinZ - SeaReach, outer.MaxX + SeaReach, outer.MinZ), // -z
            new Rect2(outer.MaxX, outer.MinZ, outer.MaxX + SeaReach, outer.MaxZ),                       // +x
            new Rect2(outer.MinX - SeaReach, outer.MinZ, outer.MinX, outer.MaxZ),                       // -x
        };
        foreach (var side in sides)
        {
            var go = new GameObject("Water Edge");
            Undo.RegisterCreatedObjectUndo(go, "Water edge");
            go.transform.SetParent(root.transform, false);
            go.transform.position = new Vector3(side.CenterX, waterY - TriggerDepth * 0.5f, side.CenterZ);
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(side.Width, TriggerDepth, side.Depth);
            var edge = go.AddComponent<WaterEdge>();
            edge.landMin = new Vector2(land.MinX, land.MinZ);
            edge.landMax = new Vector2(land.MaxX, land.MaxZ);
            edge.groundY = groundY;
            edge.waterY = waterY;
        }
        report.AppendLine("• The sea goes out to the horizon. Walk off the beach and you splash in and are put back on dry land; " +
                          "houses flipped into the sea sink. No invisible walls.");
        // Write the grass, beach and sea meshes to disk now: saving the scene alone leaves the old ones there,
        // and the next time the project opens the beach would be the old size.
        AssetDatabase.SaveAssets();
    }

    private static Rect2 Union(Rect2 a, Rect2 b) =>
        new Rect2(Mathf.Min(a.MinX, b.MinX), Mathf.Min(a.MinZ, b.MinZ), Mathf.Max(a.MaxX, b.MaxX), Mathf.Max(a.MaxZ, b.MaxZ));

    /// <summary>A ring sloping from the grass's edge (<paramref name="inner"/>) down to <paramref name="outer"/>, with a skirt under its outer edge.</summary>
    private static Mesh BeachMesh(Rect2 inner, Rect2 outer, float groundY)
    {
        float top = groundY - 0.01f, low = groundY - BeachDrop, bottom = groundY - BeachDrop - 8f;
        Vector3[] Corners(Rect2 r, float y) => new[]
        {
            new Vector3(r.MinX, y, r.MinZ), new Vector3(r.MaxX, y, r.MinZ), new Vector3(r.MaxX, y, r.MaxZ), new Vector3(r.MinX, y, r.MaxZ),
        };
        var i = Corners(inner, top);
        var o = Corners(outer, low);
        var d = Corners(outer, bottom);
        var center = new Vector3(inner.CenterX, groundY, inner.CenterZ);

        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var triangles = new List<int>();
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 e, Vector3 facing)
        {
            var n = Vector3.Cross(b - a, c - a).normalized;
            bool flip = Vector3.Dot(n, facing) < 0f;
            if (flip) n = -n;
            int s = vertices.Count;
            vertices.AddRange(new[] { a, b, c, e });
            normals.AddRange(new[] { n, n, n, n });
            // Unity draws clockwise faces: pick the order that faces along n.
            if (!flip) triangles.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
            else triangles.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
        }
        for (int k = 0; k < 4; k++)
        {
            int n = (k + 1) % 4;
            var mid = (o[k] + o[n]) * 0.5f;
            var outward = new Vector3(mid.x - center.x, 0f, mid.z - center.z).normalized;
            Quad(i[k], i[n], o[n], o[k], Vector3.up + outward * 0.1f);   // the sloping sand
            Quad(o[k], o[n], d[n], d[k], outward);                       // the skirt under the water
        }
        var mesh = new Mesh { name = "Beach" };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// The sea: a frame from the beach's outer edge out to <paramref name="area"/>'s edge. Never under
    /// the island, so a gap in the ground can't open onto water.
    /// </summary>
    private static Mesh SeaMesh(Rect2 hole, Rect2 area, float y)
    {
        // Slightly under the beach's outer edge, so the sand meets the water with no crack.
        hole = hole.Inflate(-1f);
        var pieces = Subtract(new List<Rect2> { area }, hole);
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        foreach (var r in pieces)
        {
            int s = vertices.Count;
            vertices.Add(new Vector3(r.MinX, y, r.MinZ));
            vertices.Add(new Vector3(r.MinX, y, r.MaxZ));
            vertices.Add(new Vector3(r.MaxX, y, r.MaxZ));
            vertices.Add(new Vector3(r.MaxX, y, r.MinZ));
            triangles.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
        }
        var normals = new List<Vector3>();
        foreach (var _ in vertices) normals.Add(Vector3.up);
        var mesh = new Mesh { name = "Sea" };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>Rocks along the beach, half sunk in the sand. Just scenery: no colliders, nothing to flip.</summary>
    private static int ScatterRocks(Transform root, Rect2 inner, Rect2 outer, float groundY)
    {
        var big = Load("Natures/Natures_Rock_Big");
        var small = Load("Natures/Natures_Rock_small");
        if (big == null && small == null) return 0;
        var parent = Child(root, "Rocks");
        float k = PackScale(root);
        var rng = new System.Random(2468);
        int count = 0;
        float perimeter = 2f * (inner.Width + inner.Depth);
        for (float along = 10f; along < perimeter; along += 22f + (float)rng.NextDouble() * 20f)
        {
            // Walk round the ring: a point on the inner edge and the matching one on the outer edge.
            float t = along;
            Vector2 a, b;
            if (t < inner.Width) { a = new Vector2(inner.MinX + t, inner.MinZ); b = new Vector2(a.x, outer.MinZ); }
            else if ((t -= inner.Width) < inner.Depth) { a = new Vector2(inner.MaxX, inner.MinZ + t); b = new Vector2(outer.MaxX, a.y); }
            else if ((t -= inner.Depth) < inner.Width) { a = new Vector2(inner.MaxX - t, inner.MaxZ); b = new Vector2(a.x, outer.MaxZ); }
            else { t -= inner.Width; a = new Vector2(inner.MinX, inner.MaxZ - t); b = new Vector2(outer.MinX, a.y); }
            float across = 0.25f + (float)rng.NextDouble() * 0.55f;
            var p = Vector2.Lerp(a, b, across);
            float y = groundY - BeachDrop * across - 0.2f;
            var prefab = (rng.Next(3) == 0 ? big : small) ?? big ?? small;
            var rock = Place(prefab, parent, new Vector3(p.x, y, p.y), (float)rng.NextDouble() * 360f, k * (0.8f + (float)rng.NextDouble() * 0.8f));
            foreach (var c in rock.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
            rock.isStatic = true;
            count++;
        }
        return count;
    }

    private static Material ShoreMaterial(string name, Color color, float smoothness)
    {
        EnsureFolder(ShoreMaterials);
        string path = $"{ShoreMaterials}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        mat.color = color;
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>Saves a built mesh as an asset (replacing the last one), so the scene doesn't carry it inline.</summary>
    private static Mesh SaveShoreMesh(Mesh mesh, string name)
    {
        EnsureFolder(ShoreModels);
        string path = $"{ShoreModels}/{name}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
        EditorUtility.CopySerialized(mesh, existing);
        UnityEngine.Object.DestroyImmediate(mesh);
        EditorUtility.SetDirty(existing);
        return existing;
    }
}
