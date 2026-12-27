using System.Collections.Generic;
using HouseFlippin.Core;
using TMPro;
using UnityEngine;

/// <summary>
/// The other players in online Frenzy, drawn from where the host says they are (about ten times a
/// second), a moment behind so their movement is smooth. They are pictures only: no colliders, so they
/// can't push anything on this screen, and their flips arrive as messages. Each has a name tag.
/// </summary>
public sealed class RemoteKids : MonoBehaviour
{
    /// <summary>How far behind the newest position each kid is drawn, to have two to blend between.</summary>
    private const float Delay = 0.15f;

    private sealed class Kid
    {
        public GameObject Root;
        public Animator Animator;
        public TextMeshPro Tag;
        public string Character;
        public readonly List<(float time, PoseMsg pose)> Snapshots = new List<(float, PoseMsg)>();
    }

    private static readonly int SpeedId = Animator.StringToHash("Speed");
    private static readonly int MotionSpeedId = Animator.StringToHash("MotionSpeed");
    private static readonly int GroundedId = Animator.StringToHash("Grounded");
    private static readonly int FlipId = Animator.StringToHash("Flip");

    private readonly Dictionary<ulong, Kid> kids = new Dictionary<ulong, Kid>();
    private RuntimeAnimatorController controller;
    private OnlineFrenzy online;

    public static RemoteKids Create(RuntimeAnimatorController controller)
    {
        var go = new GameObject("Remote Kids");
        var kids = go.AddComponent<RemoteKids>();
        kids.controller = controller;
        return kids;
    }

    private void OnEnable()
    {
        online = OnlineFrenzy.Instance;
        if (online == null) return;
        online.PosesReceived += OnPoses;
        online.Changed += OnRoster;
        OnRoster();
    }

    private void OnDisable()
    {
        if (online == null) return;
        online.PosesReceived -= OnPoses;
        online.Changed -= OnRoster;
    }

    /// <summary>Players who left lose their kid; names follow the roster.</summary>
    private void OnRoster()
    {
        if (online == null) return;
        var present = new HashSet<ulong>();
        foreach (var p in online.Players)
        {
            present.Add(p.Id);
            if (kids.TryGetValue(p.Id, out var kid) && kid.Tag != null) kid.Tag.text = p.Name;
        }
        var gone = new List<ulong>();
        foreach (var id in kids.Keys) if (!present.Contains(id)) gone.Add(id);
        foreach (var id in gone) { Destroy(kids[id].Root); kids.Remove(id); }
    }

    private void OnPoses(List<PoseMsg> poses)
    {
        float now = Time.unscaledTime;
        foreach (var pose in poses)
        {
            if (pose.Id == online.LocalId) continue;
            var player = FindPlayer(pose.Id);
            if (player == null) continue; // not (or no longer) in the match
            if (!kids.TryGetValue(pose.Id, out var kid) || kid.Character != player.Character)
            {
                if (kid != null) Destroy(kid.Root);
                kid = Make(player);
                kids[pose.Id] = kid;
            }
            bool flipping = (pose.Flags & 2) != 0;
            if (flipping && kid.Animator != null && (kid.Snapshots.Count == 0 || (kid.Snapshots[kid.Snapshots.Count - 1].pose.Flags & 2) == 0))
                kid.Animator.SetTrigger(FlipId);
            kid.Snapshots.Add((now, pose));
            if (kid.Snapshots.Count > 8) kid.Snapshots.RemoveAt(0);
        }
    }

    private OnlinePlayer FindPlayer(ulong id)
    {
        foreach (var p in online.Players) if (p.Id == id) return p;
        return null;
    }

    private Kid Make(OnlinePlayer player)
    {
        var kid = new Kid { Character = player.Character };
        kid.Root = new GameObject("Remote " + player.Name);
        kid.Root.transform.SetParent(transform, false);
        // Only kids from the catalog are loaded: the ID came from another player.
        var def = CharacterCatalog.Get(player.Character);
        var prefab = def != null && def.HasModel ? Resources.Load<GameObject>(CharacterCatalog.ResourceFolder + "/" + def.Id) : null;
        GameObject model;
        if (prefab != null)
        {
            model = Instantiate(prefab, kid.Root.transform);
            model.name = prefab.name;
        }
        else
        {
            model = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            model.transform.SetParent(kid.Root.transform, false);
            model.transform.localPosition = Vector3.up;
        }
        foreach (var c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);
        foreach (var b in model.GetComponentsInChildren<Rigidbody>(true)) Destroy(b);
        kid.Animator = model.GetComponentInChildren<Animator>();
        if (kid.Animator != null)
        {
            if (controller != null) kid.Animator.runtimeAnimatorController = controller;
            kid.Animator.applyRootMotion = false;
            kid.Animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        }

        kid.Tag = new GameObject("Name").AddComponent<TextMeshPro>();
        kid.Tag.transform.SetParent(kid.Root.transform, false);
        kid.Tag.transform.localPosition = new Vector3(0f, 2.3f, 0f);
        GameFont.Apply(kid.Tag);
        kid.Tag.richText = false; // the name is someone else's text
        kid.Tag.text = player.Name;
        kid.Tag.fontSize = 4f;
        kid.Tag.alignment = TextAlignmentOptions.Center;
        kid.Tag.textWrappingMode = TextWrappingModes.NoWrap;
        kid.Tag.outlineWidth = 0.2f;
        kid.Tag.outlineColor = new Color32(20, 20, 35, 255);
        return kid;
    }

    private void LateUpdate()
    {
        float renderAt = Time.unscaledTime - Delay;
        var cam = Camera.main;
        foreach (var kid in kids.Values)
        {
            var snaps = kid.Snapshots;
            if (snaps.Count == 0) continue;
            // The two snapshots either side of the render time; past the newest, hold it.
            PoseMsg a = snaps[0].pose, b = a;
            float t = 0f;
            for (int i = snaps.Count - 1; i >= 0; i--)
            {
                if (snaps[i].time > renderAt) continue;
                a = snaps[i].pose;
                if (i + 1 < snaps.Count)
                {
                    b = snaps[i + 1].pose;
                    float span = snaps[i + 1].time - snaps[i].time;
                    t = span > 0.0001f ? Mathf.Clamp01((renderAt - snaps[i].time) / span) : 1f;
                }
                else b = a;
                break;
            }
            var root = kid.Root.transform;
            root.position = Vector3.Lerp(new Vector3(a.X, a.Y, a.Z), new Vector3(b.X, b.Y, b.Z), t);
            root.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(a.Yaw, b.Yaw, t), 0f);
            root.localScale = Vector3.one * Mathf.Clamp(Mathf.Lerp(a.Scale, b.Scale, t), 0.05f, 500f);
            if (kid.Animator != null && kid.Animator.runtimeAnimatorController != null)
            {
                kid.Animator.SetFloat(SpeedId, Mathf.Lerp(a.Speed, b.Speed, t));
                kid.Animator.SetFloat(MotionSpeedId, 1f);
                kid.Animator.SetBool(GroundedId, (b.Flags & 1) != 0);
            }
            if (cam != null && kid.Tag != null) kid.Tag.transform.rotation = Quaternion.LookRotation(kid.Tag.transform.position - cam.transform.position);
        }
    }
}
