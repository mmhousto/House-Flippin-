using HouseFlippin.Core;
using UnityEngine;

/// <summary>
/// Dresses the player as the character chosen on the character screen, if it is unlocked. A robot character tints the
/// Starter Assets robot with a MaterialPropertyBlock (the shared materials are never changed). A
/// character with a model swaps in its prefab from Resources/Characters (made by House Flippin >
/// Set Up Characters and Pets): the robot is hidden and the player's Animator plays the same
/// animations on the model through its humanoid avatar. If that prefab hasn't been set up, the
/// robot is used, tinted in the character's colours. Updates when the settings change.
/// </summary>
[DisallowMultipleComponent]
public class PlayerLook : MonoBehaviour
{
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColor = Shader.PropertyToID("_Color");

    private Renderer[] robotRenderers;
    private MaterialPropertyBlock block;
    private Animator animator;
    private Avatar robotAvatar;
    private float robotHeight; // in the player's local units
    private GameObject model;
    private string applied;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        if (animator != null) robotAvatar = animator.avatar;
        // The robot's body parts are its skinned meshes (effects and other children are left alone).
        robotRenderers = GetComponentsInChildren<SkinnedMeshRenderer>(true);
        robotHeight = LocalHeight(robotRenderers);
    }

    private void OnEnable()
    {
        SaveStore.SettingsChanged += Apply;
        Store.Changed += Apply; // a purchase finishing, or a refund
        Apply();
    }

    private void OnDisable()
    {
        SaveStore.SettingsChanged -= Apply;
        Store.Changed -= Apply;
    }

    /// <summary>Applies the character in the settings (only when it changed).</summary>
    public void Apply()
    {
        // A locked character (named in an edited settings file, or a refunded purchase) isn't worn.
        var character = CharacterUnlocks.Playable(SaveStore.Settings.Character, SaveStore.Save, Store.Entitlements);
        if (character.Id == applied) return;
        applied = character.Id;

        if (character.HasModel && TryUseModel(character)) return;
        UseRobot(character);
    }

    private bool TryUseModel(CharacterDef character)
    {
        if (animator == null) return false;
        // The ID comes from the catalog (never straight from the settings file), so this only loads shipped prefabs.
        var prefab = Resources.Load<GameObject>(CharacterCatalog.ResourceFolder + "/" + character.Id);
        var source = prefab != null ? prefab.GetComponent<Animator>() : null;
        var avatar = source != null ? source.avatar : null;
        if (avatar == null || !avatar.isValid || !avatar.isHuman) return false;

        RemoveModel();
        model = Instantiate(prefab, transform);
        model.name = prefab.name; // humanoid bones are found by name
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        var own = model.GetComponent<Animator>();
        if (own != null) DestroyImmediate(own); // the player's Animator drives it

        // Same height as the robot, so the camera, controller and reach still fit.
        float height = LocalHeight(model.GetComponentsInChildren<Renderer>(true));
        if (height > 0.01f && robotHeight > 0.01f)
            model.transform.localScale = Vector3.one * (robotHeight / height);

        SetRobotVisible(false);
        animator.avatar = avatar;
        animator.Rebind();
        return true;
    }

    private void UseRobot(CharacterDef character)
    {
        if (model != null || (animator != null && animator.avatar != robotAvatar))
        {
            RemoveModel();
            if (animator != null)
            {
                animator.avatar = robotAvatar;
                animator.Rebind();
            }
        }
        SetRobotVisible(true);
        Tint(character);
    }

    private void RemoveModel()
    {
        if (model == null) return;
        Destroy(model);
        model = null;
    }

    private void SetRobotVisible(bool visible)
    {
        foreach (var r in robotRenderers)
            if (r != null && r.gameObject != null) r.enabled = visible;
    }

    private void Tint(CharacterDef character)
    {
        block ??= new MaterialPropertyBlock();
        foreach (var r in robotRenderers)
        {
            if (r == null) continue;
            var materials = r.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                var m = materials[i];
                if (m == null) continue;
                Rgb? tint = Part(m.name, character);
                if (tint == null) continue;
                var c = tint.Value;
                var color = new Color(c.R, c.G, c.B, 1f);
                r.GetPropertyBlock(block, i);
                block.SetColor(BaseColor, color);
                block.SetColor(LegacyColor, color);
                r.SetPropertyBlock(block, i);
            }
        }
    }

    /// <summary>Which colour a robot material takes, by its name (M_Armature_Body, _Arms, _Legs).</summary>
    private static Rgb? Part(string materialName, CharacterDef c)
    {
        if (materialName.Contains("Body")) return c.Body;
        if (materialName.Contains("Arms")) return c.Arms;
        if (materialName.Contains("Legs")) return c.Legs;
        return null;
    }

    /// <summary>Height of the renderers in this object's local units (so it doesn't change as the player grows).</summary>
    private float LocalHeight(Renderer[] renderers)
    {
        bool any = false;
        var b = new Bounds();
        foreach (var r in renderers)
        {
            if (r == null || r is ParticleSystemRenderer) continue;
            if (!any) { b = r.bounds; any = true; }
            else b.Encapsulate(r.bounds);
        }
        float scale = Mathf.Max(0.0001f, transform.lossyScale.y);
        return any ? b.size.y / scale : 0f;
    }
}
