using HouseFlippin.Core;
using UnityEngine;

/// <summary>
/// Dresses the player as the character chosen on the character select screen. For now each
/// character is a colour scheme on the Starter Assets robot, set with a MaterialPropertyBlock
/// so the shared materials are never changed. Updates when the settings change.
/// Later, a character can get its own model: swap it in here, keyed by the same ID.
/// </summary>
[DisallowMultipleComponent]
public class PlayerLook : MonoBehaviour
{
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColor = Shader.PropertyToID("_Color");

    private Renderer[] renderers;
    private MaterialPropertyBlock block;
    private string applied;

    private void OnEnable()
    {
        SaveStore.SettingsChanged += Apply;
        Apply();
    }

    private void OnDisable() => SaveStore.SettingsChanged -= Apply;

    /// <summary>Applies the character in the settings (only when it changed).</summary>
    public void Apply()
    {
        var character = CharacterCatalog.Get(SaveStore.Settings.Character);
        if (character.Id == applied) return;
        applied = character.Id;

        renderers ??= GetComponentsInChildren<Renderer>(true);
        block ??= new MaterialPropertyBlock();
        foreach (var r in renderers)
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
}
