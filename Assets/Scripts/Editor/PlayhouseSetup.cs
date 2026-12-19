using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// House Flippin ▸ Build Backyard Playhouse.
///
/// The backyard playhouse was a plain cube. This builds a little playhouse in its place: a cream body
/// with white corner trim, a red gable roof and a chimney, a teal front door with a brass knob,
/// windows with white frames and crossbars, and flower boxes under the side windows. It's made
/// from boxes, sized to the same 1 x 1 x 1 box as the old cube (the prefab's scale makes it 1.5 m),
/// so its collider, mass and flip feel don't change. The door is on the prefab's +Z side.
///
/// Writes Assets/Models/PlayHouse/PlayHouse.asset and its materials in Assets/Materials/PlayHouse, and
/// puts them on Assets/Prefabs/BackyardToyPlayHouse.prefab. Runs by itself the first time the editor
/// opens the project with the prefab still a cube; run it again from the menu any time.
/// </summary>
[InitializeOnLoad]
public static class PlayhouseSetup
{
    private const string PrefabPath = "Assets/Prefabs/BackyardToyPlayHouse.prefab";
    private const string MeshFolder = "Assets/Models/PlayHouse";
    private const string MeshPath = MeshFolder + "/PlayHouse.asset";
    private const string MaterialFolder = "Assets/Materials/PlayHouse";

    // Submeshes, in material order.
    private const int Walls = 0, Roof = 1, Trim = 2, Door = 3, Glass = 4, Leaves = 5, Flowers = 6, Brass = 7;

    private static readonly (string name, Color color, float smoothness)[] Materials =
    {
        ("PH_Walls", new Color(1f, 0.93f, 0.72f), 0.15f),
        ("PH_Roof", new Color(0.86f, 0.24f, 0.2f), 0.2f),
        ("PH_Trim", new Color(0.97f, 0.97f, 0.95f), 0.25f),
        ("PH_Door", new Color(0.13f, 0.62f, 0.66f), 0.3f),
        ("PH_Glass", new Color(0.62f, 0.85f, 1f), 0.85f),
        ("PH_Leaves", new Color(0.35f, 0.7f, 0.3f), 0.1f),
        ("PH_Flowers", new Color(1f, 0.45f, 0.7f), 0.2f),
        ("PH_Brass", new Color(1f, 0.8f, 0.3f), 0.7f),
    };

    static PlayhouseSetup()
    {
        EditorApplication.delayCall += () =>
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!StillACube()) return;
            Debug.Log("House Flippin: " + Run());
        };
    }

    [MenuItem("House Flippin/Build Backyard Playhouse")]
    private static void Menu()
    {
        string report = Run();
        Debug.Log("Playhouse: " + report);
        EditorUtility.DisplayDialog("Backyard playhouse", report, "OK");
    }

    private static bool StillACube()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        var filter = prefab != null ? prefab.GetComponent<MeshFilter>() : null;
        return filter != null && (filter.sharedMesh == null || filter.sharedMesh.name == "Cube");
    }

    private static string Run()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null) return $"{PrefabPath} not found.";
        var mesh = SaveMesh(BuildMesh());
        var materials = SaveMaterials();

        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var filter = root.GetComponent<MeshFilter>();
            var renderer = root.GetComponent<MeshRenderer>();
            if (filter == null || renderer == null) return "The playhouse prefab has no MeshFilter/MeshRenderer on its root.";
            filter.sharedMesh = mesh;
            renderer.sharedMaterials = materials;
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        return "the backyard playhouse is now a little house (red roof, teal door, windows and flower boxes) " +
               "instead of a cube. Same size, collider and mass. Its door faces the prefab's +Z: turn it in the scene to face the yard.";
    }

    // ---------- Model ----------

    private sealed class Builder
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        public readonly List<Vector2> Uvs = new List<Vector2>();
        public readonly List<int>[] Triangles;

        public Builder(int submeshes)
        {
            Triangles = new List<int>[submeshes];
            for (int i = 0; i < submeshes; i++) Triangles[i] = new List<int>();
        }

        /// <summary>A flat face from corners in order (counter-clockwise seen from outside).</summary>
        public void Face(int sub, params Vector3[] corners)
        {
            var normal = Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]).normalized;
            int start = Vertices.Count;
            for (int i = 0; i < corners.Length; i++)
            {
                Vertices.Add(corners[i]);
                Normals.Add(normal);
                Uvs.Add(new Vector2(corners[i].x + corners[i].z, corners[i].y)); // flat colours: any UVs do
            }
            for (int i = 1; i < corners.Length - 1; i++)
            {
                // Unity is clockwise-front: wind the fan the other way.
                Triangles[sub].Add(start);
                Triangles[sub].Add(start + i + 1);
                Triangles[sub].Add(start + i);
            }
        }

        /// <summary>A box from min to max, turned by <paramref name="rotation"/> about its centre.</summary>
        public void Box(int sub, Vector3 min, Vector3 max, Quaternion rotation)
        {
            var c = (min + max) * 0.5f;
            var e = (max - min) * 0.5f;
            Vector3 P(float x, float y, float z) => c + rotation * new Vector3(x * e.x, y * e.y, z * e.z);
            Face(sub, P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1));      // +z
            Face(sub, P(1, -1, -1), P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1));  // -z
            Face(sub, P(1, -1, 1), P(1, -1, -1), P(1, 1, -1), P(1, 1, 1));      // +x
            Face(sub, P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1));  // -x
            Face(sub, P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), P(-1, 1, -1));      // top
            Face(sub, P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1));  // bottom
        }

        public void Box(int sub, Vector3 min, Vector3 max) => Box(sub, min, max, Quaternion.identity);
    }

    /// <summary>The playhouse in a 1 x 1 x 1 box centred on the origin (floor at y = -0.5), door on +Z.</summary>
    private static Mesh BuildMesh()
    {
        var b = new Builder(Materials.Length);
        const float floor = -0.5f, eave = 0.1f, half = 0.4f;

        // Base, body and corner trim.
        b.Box(Trim, new Vector3(-0.44f, floor, -0.44f), new Vector3(0.44f, floor + 0.04f, 0.44f));
        b.Box(Walls, new Vector3(-half, floor + 0.04f, -half), new Vector3(half, eave, half));
        foreach (float x in new[] { -1f, 1f })
            foreach (float z in new[] { -1f, 1f })
                b.Box(Trim, new Vector3(x * half - 0.03f, floor + 0.04f, z * half - 0.03f), new Vector3(x * half + 0.03f, eave, z * half + 0.03f));
        b.Box(Trim, new Vector3(-0.42f, eave - 0.03f, -0.42f), new Vector3(0.42f, eave, 0.42f)); // band under the roof

        // Gables: a triangular prism along z under the roof (ridge along z).
        const float ridge = 0.42f;
        var l0 = new Vector3(-half, eave, -half); var r0 = new Vector3(half, eave, -half); var t0 = new Vector3(0f, ridge, -half);
        var l1 = new Vector3(-half, eave, half); var r1 = new Vector3(half, eave, half); var t1 = new Vector3(0f, ridge, half);
        b.Face(Walls, l1, r1, t1);          // front (+z)
        b.Face(Walls, r0, l0, t0);          // back (-z)

        // Roof: two slabs from the ridge out past the walls.
        float run = 0.5f, rise = ridge + 0.03f - (eave - 0.02f);
        float slope = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
        float length = Mathf.Sqrt(run * run + rise * rise) + 0.02f;
        foreach (float side in new[] { -1f, 1f })
        {
            var center = new Vector3(side * run * 0.5f, (ridge + 0.03f + eave - 0.02f) * 0.5f, 0f);
            var rot = Quaternion.Euler(0f, 0f, -side * slope);
            b.Box(Roof, center - new Vector3(length * 0.5f, 0.025f, 0.48f), center + new Vector3(length * 0.5f, 0.025f, 0.48f), rot);
        }
        b.Box(Trim, new Vector3(-0.025f, ridge + 0.02f, -0.48f), new Vector3(0.025f, ridge + 0.06f, 0.48f)); // ridge cap
        b.Box(Roof, new Vector3(0.17f, 0.2f, -0.24f), new Vector3(0.27f, 0.48f, -0.14f));                 // chimney
        b.Box(Trim, new Vector3(0.155f, 0.46f, -0.255f), new Vector3(0.285f, 0.49f, -0.125f));            // chimney cap

        // Front door with a frame, a knob and a step.
        b.Box(Trim, new Vector3(-0.15f, floor + 0.04f, half), new Vector3(0.15f, 0f, half + 0.01f));
        b.Box(Door, new Vector3(-0.12f, floor + 0.04f, half + 0.005f), new Vector3(0.12f, -0.03f, half + 0.02f));
        b.Box(Brass, new Vector3(0.06f, -0.27f, half + 0.02f), new Vector3(0.09f, -0.24f, half + 0.045f));
        b.Box(Trim, new Vector3(-0.17f, floor, half), new Vector3(0.17f, floor + 0.06f, half + 0.08f));
        // A small window in the front gable.
        Window(b, new Vector3(0f, 0.24f, half), Vector3.forward, 0.1f, 0.1f, false);

        // Windows: two either side of the door, one on the back, one on each side with a flower box.
        Window(b, new Vector3(-0.27f, -0.12f, half), Vector3.forward, 0.12f, 0.16f, false);
        Window(b, new Vector3(0.27f, -0.12f, half), Vector3.forward, 0.12f, 0.16f, false);
        Window(b, new Vector3(0f, -0.14f, -half), Vector3.back, 0.24f, 0.2f, false);
        Window(b, new Vector3(half, -0.14f, 0f), Vector3.right, 0.26f, 0.2f, true);
        Window(b, new Vector3(-half, -0.14f, 0f), Vector3.left, 0.26f, 0.2f, true);

        var mesh = new Mesh { name = "PlayHouse" };
        mesh.SetVertices(b.Vertices);
        mesh.SetNormals(b.Normals);
        mesh.SetUVs(0, b.Uvs);
        mesh.subMeshCount = b.Triangles.Length;
        for (int i = 0; i < b.Triangles.Length; i++) mesh.SetTriangles(b.Triangles[i], i);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }

    /// <summary>A framed window with crossbars on the wall facing <paramref name="outward"/>, centred on <paramref name="at"/>.</summary>
    private static void Window(Builder b, Vector3 at, Vector3 outward, float width, float height, bool flowerBox)
    {
        var rot = Quaternion.LookRotation(outward); // local +z = outward, +x = along the wall
        void Part(int sub, float x0, float y0, float z0, float x1, float y1, float z1)
        {
            var min = new Vector3(x0, y0, z0);
            var max = new Vector3(x1, y1, z1);
            var center = at + rot * ((min + max) * 0.5f);
            var size = max - min;
            b.Box(sub, center - size * 0.5f, center + size * 0.5f, rot);
        }
        float w = width * 0.5f, h = height * 0.5f, f = 0.025f;
        Part(Trim, -w - f, -h - f, 0f, w + f, h + f, 0.012f);      // frame
        Part(Glass, -w, -h, 0.004f, w, h, 0.016f);                 // glass
        Part(Trim, -0.008f, -h, 0f, 0.008f, h, 0.022f);            // crossbars
        Part(Trim, -w, -0.008f, 0f, w, 0.008f, 0.022f);
        if (!flowerBox) return;
        Part(Door, -w - 0.01f, -h - 0.07f, 0f, w + 0.01f, -h - 0.025f, 0.06f); // the box
        Part(Leaves, -w, -h - 0.03f, 0.005f, w, -h, 0.055f);                    // greenery
        for (int i = 0; i < 4; i++)                                             // flowers
        {
            float x = -w + (i + 0.5f) * (width / 4f);
            Part(Flowers, x - 0.015f, -h - 0.005f, 0.015f, x + 0.015f, -h + 0.025f, 0.045f);
        }
    }

    // ---------- Assets ----------

    private static Mesh SaveMesh(Mesh mesh)
    {
        EnsureFolder(MeshFolder);
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (existing != null)
        {
            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            AssetDatabase.SaveAssets();
            return existing;
        }
        AssetDatabase.CreateAsset(mesh, MeshPath);
        return mesh;
    }

    private static Material[] SaveMaterials()
    {
        EnsureFolder(MaterialFolder);
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var result = new Material[Materials.Length];
        for (int i = 0; i < Materials.Length; i++)
        {
            var (name, color, smoothness) = Materials[i];
            string path = $"{MaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            mat.color = color;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            result[i] = mat;
        }
        AssetDatabase.SaveAssets();
        return result;
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }
}
