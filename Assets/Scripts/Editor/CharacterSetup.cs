using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HouseFlippin.Core;
using UnityEditor;
using UnityEngine;

/// <summary>
/// House Flippin ▸ Set Up Characters and Pets.
///
/// Characters: imports each model in <see cref="CharacterCatalog"/> as a Humanoid, with an explicit
/// bone map for its Blender (Rigify metarig) skeleton and the arms raised into a T-pose, so the
/// Starter Assets animations play on it. Saves Resources/Characters/{Id}.prefab for PlayerLook.
///
/// Pets: copies each animal in <see cref="PetCatalog"/> to Resources/Pets/{Id}.prefab with only its
/// model and Animator (the pack's movement and camera scripts are left out). PlayerPet drives it.
///
/// Run it again after changing the catalogs or re-importing the packs.
/// </summary>
public static class CharacterSetup
{
    private const string ResourcesRoot = "Assets/Resources";

    /// <summary>Unity humanoid bone ← bone name in the Rigify metarig the pack uses.</summary>
    private static readonly (string human, string bone)[] MetarigMap =
    {
        ("Hips", "spine"), ("Spine", "spine.001"), ("Chest", "spine.002"), ("UpperChest", "spine.003"),
        ("Neck", "spine.004"), ("Head", "spine.006"),
        ("LeftShoulder", "shoulder.L"), ("LeftUpperArm", "upper_arm.L"), ("LeftLowerArm", "forearm.L"), ("LeftHand", "hand.L"),
        ("RightShoulder", "shoulder.R"), ("RightUpperArm", "upper_arm.R"), ("RightLowerArm", "forearm.R"), ("RightHand", "hand.R"),
        ("LeftUpperLeg", "thigh.L"), ("LeftLowerLeg", "shin.L"), ("LeftFoot", "foot.L"), ("LeftToes", "toe.L"),
        ("RightUpperLeg", "thigh.R"), ("RightLowerLeg", "shin.R"), ("RightFoot", "foot.R"), ("RightToes", "toe.R"),
    };

    [MenuItem("House Flippin/Set Up Characters and Pets")]
    public static void SetUp()
    {
        var report = new StringBuilder();
        EnsureFolder(ResourcesRoot + "/" + CharacterCatalog.ResourceFolder);
        EnsureFolder(ResourcesRoot + "/" + PetCatalog.ResourceFolder);

        report.AppendLine("Characters");
        foreach (var c in CharacterCatalog.All)
        {
            if (!c.HasModel) { report.AppendLine($"• {c.Name}: the robot, nothing to set up."); continue; }
            report.AppendLine($"• {c.Name}: {SetUpCharacter(c)}");
        }
        report.AppendLine().AppendLine("Pets");
        foreach (var p in PetCatalog.All.Where(p => !p.IsNone))
            report.AppendLine($"• {p.Label}: {SetUpPet(p)}");

        AssetDatabase.SaveAssets();
        report.AppendLine().AppendLine("Commit the new files under Assets/Resources. Pick a character and pet from the main menu's Character screen.");
        Debug.Log("Characters and pets:\n" + report);
        EditorUtility.DisplayDialog("Characters and pets", report.ToString(), "OK");
    }

    private static string SetUpCharacter(CharacterDef c)
    {
        string path = $"{CharacterCatalog.ModelFolder}/{c.Model}.fbx";
        var importer = AssetImporter.GetAtPath(path) as ModelImporter;
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (importer == null || model == null) return $"model not found at {path}. Skipped (the robot is used instead).";

        // The skeleton in a T-pose, taken from a copy of the model.
        var copy = Object.Instantiate(model);
        copy.name = model.name;
        HumanBone[] human;
        SkeletonBone[] skeleton;
        try
        {
            var bones = copy.GetComponentsInChildren<Transform>(true)
                .GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            var missing = MetarigMap.Where(m => !bones.ContainsKey(m.bone)).Select(m => m.bone).ToList();
            if (missing.Count > 0) return "its skeleton is missing " + string.Join(", ", missing) + ". Skipped.";
            StraightenArms(bones);
            human = MetarigMap.Select(m => new HumanBone
            {
                humanName = m.human,
                boneName = m.bone,
                limit = new HumanLimit { useDefaultValues = true },
            }).ToArray();
            skeleton = copy.GetComponentsInChildren<Transform>(true).Select(t => new SkeletonBone
            {
                name = t.name,
                position = t.localPosition,
                rotation = t.localRotation,
                scale = t.localScale,
            }).ToArray();
        }
        finally
        {
            Object.DestroyImmediate(copy);
        }

        var description = importer.humanDescription;
        description.human = human;
        description.skeleton = skeleton;
        description.upperArmTwist = 0.5f;
        description.lowerArmTwist = 0.5f;
        description.upperLegTwist = 0.5f;
        description.lowerLegTwist = 0.5f;
        description.armStretch = 0.05f;
        description.legStretch = 0.05f;
        description.feetSpacing = 0f;
        description.hasTranslationDoF = false;
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.humanDescription = description;
        importer.SaveAndReimport();

        var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
        if (avatar == null || !avatar.isValid || !avatar.isHuman)
            return "Unity couldn't make a humanoid avatar (see the Console). Skipped (the robot is used instead).";

        model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
        try
        {
            instance.name = model.name; // humanoid bones bind by name; keep the model's own
            var animator = instance.GetComponent<Animator>();
            if (animator == null) animator = instance.AddComponent<Animator>();
            animator.avatar = avatar;
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.enabled = false; // PlayerLook takes the avatar and drives the player's own Animator
            string target = $"{ResourcesRoot}/{CharacterCatalog.ResourceFolder}/{c.Id}.prefab";
            PrefabUtility.SaveAsPrefabAsset(instance, target);
            return $"humanoid set up from {c.Model}, saved {target}.";
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    /// <summary>Raises the arms straight out to the sides (the pack's models stand in an A-pose).</summary>
    private static void StraightenArms(Dictionary<string, Transform> bones)
    {
        var side = bones["upper_arm.L"].position - bones["upper_arm.R"].position; // toward the character's left
        side.y = 0f;
        if (side.sqrMagnitude < 1e-8f) return;
        side.Normalize();
        Align(bones["upper_arm.L"], bones["forearm.L"], side);
        Align(bones["forearm.L"], bones["hand.L"], side);
        Align(bones["upper_arm.R"], bones["forearm.R"], -side);
        Align(bones["forearm.R"], bones["hand.R"], -side);
    }

    private static void Align(Transform bone, Transform child, Vector3 direction)
    {
        var current = child.position - bone.position;
        if (current.sqrMagnitude < 1e-8f) return;
        bone.rotation = Quaternion.FromToRotation(current, direction) * bone.rotation;
    }

    private static string SetUpPet(PetDef pet)
    {
        string path = $"{PetCatalog.SourceFolder}/{pet.Source}.prefab";
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (source == null) return $"prefab not found at {path}. Skipped.";

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
        try
        {
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            instance.name = pet.Source;
            // Only the model and its Animator: scripts first (they require the controller), then physics and cameras.
            foreach (var b in instance.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(b);
            foreach (var c in instance.GetComponentsInChildren<CharacterController>(true)) Object.DestroyImmediate(c);
            foreach (var c in instance.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var r in instance.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(r);
            foreach (var c in instance.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(c.gameObject);
            foreach (var l in instance.GetComponentsInChildren<AudioListener>(true)) Object.DestroyImmediate(l);
            var animator = instance.GetComponentInChildren<Animator>(true);
            if (animator == null) return "it has no Animator. Skipped.";
            animator.applyRootMotion = false;
            string target = $"{ResourcesRoot}/{PetCatalog.ResourceFolder}/{pet.Id}.prefab";
            PrefabUtility.SaveAsPrefabAsset(instance, target);
            return $"saved {target}.";
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }
}
