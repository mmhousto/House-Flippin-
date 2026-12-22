using System.Collections.Generic;
using HouseFlippin.Core;
using UnityEngine;

/// <summary>
/// A ring on the ground round the player with an arrow pointing at the nearest goal that hasn't been
/// flipped yet and can be flipped now (unlocked, and the player is heavy enough), from <see cref="GameManager.objectiveMarkerFromStage"/> on (level 5, once the town is
/// big enough to get lost in). Made at run time by the GameManager; nothing to set up in the scene.
/// </summary>
public class ObjectiveMarker : MonoBehaviour
{
    private const float Refresh = 0.25f;      // seconds between looks for the nearest goal
    private const float Lift = 0.08f;         // above the ground, per metre of player size
    private const float CloseEnough = 2.5f;   // arrow hides when the goal is this many ring radii away

    private static readonly Color RingColor = new Color(1f, 0.82f, 0.2f, 0.85f);

    private GameManager game;
    private Transform player;
    private CharacterController body;
    private Rigidbody playerBody;
    private Transform ring, arrow;
    private readonly List<Flippable> candidates = new List<Flippable>();
    private readonly List<float> xs = new List<float>(), zs = new List<float>();
    private int candidatesFor = int.MinValue;
    private float nextLook;
    private Vector3? target;

    public static ObjectiveMarker Create(GameManager game)
    {
        var go = new GameObject("Objective Marker");
        var marker = go.AddComponent<ObjectiveMarker>();
        marker.game = game;
        marker.Build();
        return marker;
    }

    private void Build()
    {
        var material = MakeMaterial();
        if (material == null)
        {
            enabled = false; // no shader to draw it with
            return;
        }
        ring = Part("Ring", RingMesh(1f, 1.18f, 64), material);
        arrow = Part("Arrow", ArrowMesh(), material);
        Show(false, false);
    }

    private Transform Part(string partName, Mesh mesh, Material material)
    {
        var go = new GameObject(partName);
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return go.transform;
    }

    private void Show(bool showRing, bool showArrow)
    {
        if (ring == null || arrow == null) return;
        if (ring.gameObject.activeSelf != showRing) ring.gameObject.SetActive(showRing);
        if (arrow.gameObject.activeSelf != showArrow) arrow.gameObject.SetActive(showArrow);
    }

    private void LateUpdate()
    {
        if (game == null) game = GameManager.Instance;
        if (game == null || (player == null && !FindPlayer()))
        {
            Show(false, false);
            return;
        }

        int stage = game.ActiveStage;
        var goal = stage >= 0 ? game.Session.LevelAt(stage) : null;
        if (!ObjectivePointer.ShowsAt(stage, game.objectiveMarkerFromStage, goal) || Time.timeScale <= 0f)
        {
            Show(false, false);
            candidatesFor = int.MinValue;
            return;
        }

        if (candidatesFor != stage) Collect(stage, goal);
        if (Time.unscaledTime >= nextLook)
        {
            nextLook = Time.unscaledTime + Refresh;
            target = NearestGoal();
        }
        if (target == null)
        {
            Show(false, false);
            return;
        }

        // Sit on the ground at the player's feet, as wide as the player (they grow), arrow toward the goal.
        float radius = body != null ? body.radius * Mathf.Abs(player.lossyScale.x) : 0.5f * Mathf.Abs(player.lossyScale.x);
        float size = Mathf.Max(0.6f, radius * 3f);
        var feet = player.position;
        // On the ground under the player, even mid-jump.
        float groundY = feet.y;
        int mask = ~(1 << player.gameObject.layer);
        if (Physics.Raycast(feet + Vector3.up * 0.5f * size, Vector3.down, out var hit, 50f * size, mask, QueryTriggerInteraction.Ignore))
            groundY = hit.point.y;
        transform.position = new Vector3(feet.x, groundY + Lift * Mathf.Max(1f, size), feet.z);
        transform.localScale = Vector3.one * size;
        var to = target.Value - feet;
        to.y = 0f;
        float distance = to.magnitude;
        transform.rotation = Quaternion.Euler(0f, ObjectivePointer.Heading(0f, 0f, to.x, to.z), 0f);
        Show(true, distance > size * CloseEnough);
    }

    private bool FindPlayer()
    {
        var found = GameObject.FindGameObjectWithTag("Player");
        if (found == null) return false;
        player = found.transform;
        body = found.GetComponent<CharacterController>();
        playerBody = found.GetComponent<Rigidbody>();
        return true;
    }

    /// <summary>Every flippable that counts toward this stage's goal (gathered once per stage).</summary>
    private void Collect(int stage, LevelDefinition goal)
    {
        candidatesFor = stage;
        candidates.Clear();
        foreach (var f in FindObjectsByType<Flippable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (ObjectivePointer.IsGoal(goal, f.houseNumber)) candidates.Add(f);
        nextLook = 0f;
    }

    private Vector3? NearestGoal()
    {
        xs.Clear();
        zs.Clear();
        var points = new List<Vector3>();
        foreach (var f in candidates)
        {
            if (f == null || !f.isActiveAndEnabled || game.HasFlipped(f)) continue;
            if (!CanFlipNow(f)) continue; // locked (an earlier building comes first) or still too heavy
            var p = Center(f);
            points.Add(p);
            xs.Add(p.x);
            zs.Add(p.z);
        }
        var feet = player.position;
        int i = ObjectivePointer.Nearest(feet.x, feet.z, xs, zs);
        return i >= 0 ? points[i] : (Vector3?)null;
    }

    /// <summary>True if the player could flip it right now: unlocked in the chain and heavy enough.</summary>
    private bool CanFlipNow(Flippable f)
    {
        if (!f.canFlip) return false;
        if (playerBody == null) playerBody = player.GetComponent<Rigidbody>();
        var body = f.Body;
        return playerBody == null || body == null || FlipRules.CanFlip(playerBody.mass, body.mass, true);
    }

    private static Vector3 Center(Flippable f)
    {
        var c = f.GetComponentInChildren<Collider>();
        return c != null ? c.bounds.center : f.transform.position;
    }

    // ---------- Look ----------

    private static Material MakeMaterial()
    {
        var shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) return null;
        var material = new Material(shader) { name = "Objective Marker (runtime)" };
        material.color = RingColor;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", RingColor);
        if (material.HasProperty("_Surface")) FlipJuice.MakeTransparent(material);
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 10;
        return material;
    }

    /// <summary>A flat ring, facing up, between the two radii.</summary>
    private static Mesh RingMesh(float inner, float outer, int segments)
    {
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        for (int i = 0; i <= segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            vertices.Add(dir * inner);
            vertices.Add(dir * outer);
            if (i == segments) continue;
            int v = i * 2;
            triangles.AddRange(new[] { v, v + 1, v + 3, v, v + 3, v + 2 });
        }
        return Flat("Objective Ring", vertices, triangles);
    }

    /// <summary>A flat arrowhead just outside the ring, pointing along +z.</summary>
    private static Mesh ArrowMesh()
    {
        var vertices = new List<Vector3>
        {
            new Vector3(0f, 0f, 1.95f),      // tip
            new Vector3(-0.45f, 0f, 1.3f),   // left wing
            new Vector3(0f, 0f, 1.5f),       // notch
            new Vector3(0.45f, 0f, 1.3f),    // right wing
        };
        return Flat("Objective Arrow", vertices, new List<int> { 0, 2, 1, 0, 3, 2 });
    }

    private static Mesh Flat(string meshName, List<Vector3> vertices, List<int> triangles)
    {
        // Clockwise seen from above faces up; add the back faces too so it shows from any angle.
        int n = triangles.Count;
        for (int i = 0; i < n; i += 3) triangles.AddRange(new[] { triangles[i], triangles[i + 2], triangles[i + 1] });
        var mesh = new Mesh { name = meshName };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
