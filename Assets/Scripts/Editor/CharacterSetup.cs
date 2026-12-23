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
/// Characters: copies each kid's pack prefab from <see cref="CharacterCatalog"/>, without the pack's
/// demo scripts, with its face and outfit set (Niko gets her angry face), its Built-in materials
/// converted to URP Lit, and its bones renamed so they can't clash with the robot's under the player.
/// It then builds a humanoid avatar for it (found from the bone names, or taken from the model if it is
/// already humanoid), with the arms raised into a T-pose, so the Starter Assets animations play on it.
/// Saves Resources/Characters/{Id}.prefab for PlayerLook and the avatar under Assets/Characters/Avatars.
/// The packs' own files are left alone apart from the material conversion.
///
/// Pets: copies each animal in <see cref="PetCatalog"/> to Resources/Pets/{Id}.prefab with only its
/// model and Animator (the pack's movement and camera scripts are left out). PlayerPet drives it.
///
/// Run it again after changing the catalogs or re-importing the packs.
/// </summary>
public static class CharacterSetup
{
    private const string ResourcesRoot = "Assets/Resources";
    private const string AvatarFolder = "Assets/Characters/Avatars";
    private const string MeshFolder = "Assets/Characters/Meshes";
    /// <summary>Put in front of every bone name: the robot's skeleton under the player has a "Head" too.</summary>
    private const string BonePrefix = "Kid_";

    /// <summary>
    /// Unity humanoid bone ← bone names to look for, in order. Covers the packs' rigs: Blender Rigify
    /// ("spine" is the hips; Niko, Space Kid), the woven-suit kids ("hips", "chest.013" shoulders) and T-Bot.
    /// </summary>
    private static readonly (string human, bool required, string[] names)[] BoneNames =
    {
        ("Hips", true, new[] { "hips", "Hips", "pelvis", "spine" }),
        ("Spine", true, new[] { "spine", "Spine", "spine.001" }),
        ("Chest", false, new[] { "chest", "Chest", "spine.002" }),
        ("UpperChest", false, new[] { "spine.003", "UpperChest" }),
        ("Neck", false, new[] { "Neck", "neck", "spine.004", "chest.001" }),
        ("Head", true, new[] { "Head", "head", "Head 1", "spine.006", "spine.005" }),
        ("LeftShoulder", false, new[] { "shoulder.L", "chest.014", "LeftShoulder" }),
        ("LeftUpperArm", true, new[] { "upper_arm.L", "LeftUpperArm", "LeftArm" }),
        ("LeftLowerArm", true, new[] { "forearm.L", "LeftLowerArm", "LeftForeArm" }),
        ("LeftHand", true, new[] { "hand.L", "LeftHand" }),
        ("RightShoulder", false, new[] { "shoulder.R", "chest.013", "RightShoulder" }),
        ("RightUpperArm", true, new[] { "upper_arm.R", "RightUpperArm", "RightArm" }),
        ("RightLowerArm", true, new[] { "forearm.R", "RightLowerArm", "RightForeArm" }),
        ("RightHand", true, new[] { "hand.R", "RightHand" }),
        ("LeftUpperLeg", true, new[] { "thigh.L", "LeftUpperLeg", "LeftUpLeg" }),
        ("LeftLowerLeg", true, new[] { "shin.L", "LeftLowerLeg", "LeftLeg" }),
        ("LeftFoot", true, new[] { "foot.L", "LeftFoot" }),
        ("LeftToes", false, new[] { "toe.L", "LeftToes", "LeftToeBase" }),
        ("RightUpperLeg", true, new[] { "thigh.R", "RightUpperLeg", "RightUpLeg" }),
        ("RightLowerLeg", true, new[] { "shin.R", "RightLowerLeg", "RightLeg" }),
        ("RightFoot", true, new[] { "foot.R", "RightFoot" }),
        ("RightToes", false, new[] { "toe.R", "RightToes", "RightToeBase" }),
    };

    [MenuItem("House Flippin/Set Up Characters and Pets")]
    public static void SetUp()
    {
        var report = new StringBuilder();
        EnsureFolder(ResourcesRoot + "/" + CharacterCatalog.ResourceFolder);
        EnsureFolder(ResourcesRoot + "/" + PetCatalog.ResourceFolder);
        EnsureFolder(AvatarFolder);
        RemoveRetiredCharacters(report);

        report.AppendLine("Characters");
        foreach (var c in CharacterCatalog.All)
            report.AppendLine($"• {c.Name}: {SetUpCharacter(c)}");
        report.AppendLine().AppendLine("Pets");
        foreach (var p in PetCatalog.All.Where(p => !p.IsNone))
            report.AppendLine($"• {p.Label}: {SetUpPet(p)}");

        AssetDatabase.SaveAssets();
        report.AppendLine().AppendLine("Commit the new files under Assets/Resources and Assets/Characters, and the converted pack materials. Pick a character and pet from the main menu's Character screen.");
        Debug.Log("Characters and pets:\n" + report);
        EditorUtility.DisplayDialog("Characters and pets", report.ToString(), "OK");
    }

    /// <summary>Deletes set-up prefabs for characters no longer in the catalog (the old realtors).</summary>
    private static void RemoveRetiredCharacters(StringBuilder report)
    {
        var keep = new HashSet<string>(CharacterCatalog.All.Select(c => c.Id));
        string folder = ResourcesRoot + "/" + CharacterCatalog.ResourceFolder;
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetDirectoryName(path).Replace('\\', '/') != folder) continue;
            string id = Path.GetFileNameWithoutExtension(path);
            if (keep.Contains(id)) continue;
            AssetDatabase.DeleteAsset(path);
            report.AppendLine($"Removed {path} (no longer a character).");
        }
    }

    private static string SetUpCharacter(CharacterDef c)
    {
        string path = $"Assets/{c.Model}.prefab";
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (source == null) return $"prefab not found at {path}. Skipped (the robot is used instead).";

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
        try
        {
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            instance.name = c.Id; // PlayerLook names the copy after the prefab
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            // The packs' demo scripts read the old Input Manager and would throw every frame.
            PlayerPet.StripToModel(instance);
            if (instance.GetComponentsInChildren<MonoBehaviour>(true).Length > 0)
                return "couldn't remove the pack's scripts (see the Console). Skipped.";
            foreach (var name in c.Show) SetActiveByName(instance.transform, name, true);
            foreach (var name in c.Hide) SetActiveByName(instance.transform, name, false);
            int converted = ConvertMaterials(instance);

            var bones = FindBones(instance, source, out string problem);
            if (bones == null) return problem + " Skipped.";
            RenameBones(instance.transform, bones);

            // Unity's reasons for refusing an avatar only go to the Console; catch them for the report.
            var errors = new List<string>();
            void Catch(string message, string stack, LogType type)
            {
                if (type != LogType.Log && errors.Count < 3 && !errors.Contains(message)) errors.Add(message);
            }
            Application.logMessageReceived += Catch;
            Avatar avatar;
            string how, baked = string.Empty;
            try
            {
                avatar = BuildAvatar(instance, bones, out how);
                // Last resort (T-Bot): move a scaled parent's size into the bones and try again.
                if (avatar == null)
                {
                    baked = BakeSkeletonScale(instance, bones["Hips"], c.Id);
                    if (baked.Length > 0) avatar = BuildAvatar(instance, bones, out how);
                }
            }
            finally
            {
                Application.logMessageReceived -= Catch;
            }
            if (avatar == null)
                return "Unity couldn't make a humanoid avatar, even with only the required bones" +
                       (errors.Count > 0 ? ". Unity said: " + string.Join(" / ", errors) : " (see the Console)") +
                       $". Bones used: {string.Join(", ", bones.Select(kv => kv.Key + "=" + kv.Value.name))}. Skipped (the robot is used instead).";
            avatar.name = c.Id;
            string avatarPath = $"{AvatarFolder}/{c.Id}.asset";
            AssetDatabase.DeleteAsset(avatarPath);
            AssetDatabase.CreateAsset(avatar, avatarPath);

            // Only the root Animator stays live in the copy (PlayerLook removes it and uses the player's own);
            // any others (a backpack) would play the pack's controllers.
            var animator = instance.GetComponent<Animator>();
            if (animator == null) animator = instance.AddComponent<Animator>();
            foreach (var other in instance.GetComponentsInChildren<Animator>(true))
                if (other != animator) other.enabled = false;
            animator.avatar = avatar;
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.enabled = false;

            string target = $"{ResourcesRoot}/{CharacterCatalog.ResourceFolder}/{c.Id}.prefab";
            PrefabUtility.SaveAsPrefabAsset(instance, target);
            return $"set up from {Path.GetFileName(path)}{how}{baked}{(converted > 0 ? $", {converted} materials converted to URP" : string.Empty)}, saved {target}.";
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    /// <summary>
    /// A humanoid avatar is built from the bones' own positions, without the scale of the transforms above
    /// them. T-Bot's skeleton sits under "TBotBones", scaled x147, so its bones are only millimetres long
    /// and Unity refuses the avatar. This moves any such scale between the root and the hips into the
    /// bones' positions (same size on screen, scale 1), and gives the skinned meshes copies whose bind
    /// poses match, saved under <see cref="MeshFolder"/>. Returns a note for the report, or "" if nothing was scaled.
    /// </summary>
    private static string BakeSkeletonScale(GameObject instance, Transform hips, string id)
    {
        var scaled = new List<(Transform t, float s)>();
        for (var t = hips.parent; t != null && t != instance.transform; t = t.parent)
        {
            var ls = t.localScale;
            float s = (ls.x + ls.y + ls.z) / 3f;
            if (Mathf.Abs(s - 1f) > 0.01f && Mathf.Abs(ls.x - s) < 0.01f * s && Mathf.Abs(ls.y - s) < 0.01f * s && Mathf.Abs(ls.z - s) < 0.01f * s)
                scaled.Add((t, s));
        }
        if (scaled.Count == 0) return string.Empty;

        // Bones under each scaled transform, before anything moves: their bind poses need the same factor.
        var factor = new Dictionary<Transform, float>();
        foreach (var (t, s) in scaled)
            foreach (var d in t.GetComponentsInChildren<Transform>(true))
                if (d != t) factor[d] = (factor.TryGetValue(d, out var f) ? f : 1f) * s;

        foreach (var (t, s) in scaled)
        {
            foreach (var d in t.GetComponentsInChildren<Transform>(true))
                if (d != t) d.localPosition *= s;
            t.localScale = Vector3.one;
        }

        EnsureFolder(MeshFolder);
        int meshes = 0;
        foreach (var skinned in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (skinned.sharedMesh == null) continue;
            var skinBones = skinned.bones;
            if (!skinBones.Any(b => b != null && factor.ContainsKey(b))) continue;
            var mesh = Object.Instantiate(skinned.sharedMesh);
            var poses = mesh.bindposes;
            // The bone's world matrix lost a uniform scale of f, so its bind pose gains it: S(f) * bindpose.
            for (int i = 0; i < poses.Length && i < skinBones.Length; i++)
                if (skinBones[i] != null && factor.TryGetValue(skinBones[i], out var f))
                    poses[i] = Matrix4x4.Scale(Vector3.one * f) * poses[i];
            mesh.bindposes = poses;
            mesh.name = $"{id}_{skinned.sharedMesh.name}";
            string meshPath = $"{MeshFolder}/{mesh.name}.asset";
            AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(mesh, meshPath);
            skinned.sharedMesh = mesh;
            // Its bounds are kept in the root bone's space, which lost the scale too.
            if (skinned.rootBone != null && factor.TryGetValue(skinned.rootBone, out var rootFactor))
            {
                var b = skinned.localBounds;
                skinned.localBounds = new Bounds(b.center * rootFactor, b.size * rootFactor);
            }
            meshes++;
        }
        string what = string.Join(", ", scaled.Select(x => $"{x.t.name} x{x.s:0.##}"));
        return $" (skeleton scale {what} moved into the bones, {meshes} mesh{(meshes == 1 ? "" : "es")} re-bound)";
    }

    /// <summary>
    /// Builds the humanoid avatar, trying gentler set-ups when Unity refuses one (T-Bot's short robot rig):
    /// first from a T-pose, then in the pack's own pose, then with only the required bones.
    /// The pack's pose is put back after every try. Returns null if none worked.
    /// </summary>
    private static Avatar BuildAvatar(GameObject instance, Dictionary<string, Transform> bones, out string how)
    {
        var pose = instance.GetComponentsInChildren<Transform>(true).ToDictionary(t => t, t => t.localRotation);
        var required = bones.Where(kv => BoneNames.Any(b => b.required && b.human == kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value);
        var tries = new (string how, bool straighten, Dictionary<string, Transform> map)[]
        {
            (string.Empty, true, bones),
            (" (in its own pose)", false, bones),
            (" (required bones only)", true, required),
            (" (required bones only, in its own pose)", false, required),
        };
        foreach (var attempt in tries)
        {
            if (attempt.straighten) StraightenArms(attempt.map);
            var avatar = AvatarBuilder.BuildHumanAvatar(instance, Describe(instance, attempt.map));
            foreach (var kv in pose) kv.Key.localRotation = kv.Value;
            if (avatar != null && avatar.isValid && avatar.isHuman)
            {
                how = attempt.how;
                return avatar;
            }
            if (avatar != null) Object.DestroyImmediate(avatar);
        }
        how = null;
        return null;
    }

    /// <summary>
    /// Humanoid bone → transform. Taken from the model's own humanoid avatar when it has one (the Kung Fu
    /// pack), otherwise found by name under the hips. Returns null, with the reason, if a required bone is missing.
    /// </summary>
    private static Dictionary<string, Transform> FindBones(GameObject instance, GameObject source, out string problem)
    {
        problem = null;
        var all = instance.GetComponentsInChildren<Transform>(true);
        var bones = new Dictionary<string, Transform>();

        var sourceAvatar = source.GetComponentInChildren<Animator>(true)?.avatar;
        if (sourceAvatar != null && sourceAvatar.isValid && sourceAvatar.isHuman)
        {
            foreach (var hb in sourceAvatar.humanDescription.human)
            {
                var t = all.FirstOrDefault(x => x.name == hb.boneName && x.GetComponent<Renderer>() == null);
                if (t != null && BoneNames.Any(b => b.human == hb.humanName)) bones[hb.humanName] = t;
            }
        }
        else
        {
            var used = new HashSet<Transform>();
            Transform hips = null;
            foreach (var (human, _, names) in BoneNames)
            {
                Transform found = null;
                foreach (var name in names)
                {
                    // Bones only (a mesh can share a bone's name, as T-Bot's "Head" does), and under the hips.
                    found = all.FirstOrDefault(t => t.name == name && !used.Contains(t) && t.GetComponent<Renderer>() == null
                                                    && (hips == null || t.IsChildOf(hips)));
                    if (found != null) break;
                }
                if (found == null) continue;
                bones[human] = found;
                used.Add(found);
                if (human == "Hips") hips = found;
            }
        }

        // The spine bones must lead to the head, and shoulders to the arms; drop optional ones that don't.
        DropUnless(bones, "Chest", "Head");
        DropUnless(bones, "UpperChest", "Head");
        DropUnless(bones, "Neck", "Head");
        DropUnless(bones, "LeftShoulder", "LeftUpperArm");
        DropUnless(bones, "RightShoulder", "RightUpperArm");

        var missing = BoneNames.Where(b => b.required && !bones.ContainsKey(b.human)).Select(b => b.human).ToList();
        if (missing.Count > 0)
        {
            problem = "couldn't find these bones: " + string.Join(", ", missing) + ".";
            return null;
        }
        return bones;
    }

    private static void DropUnless(Dictionary<string, Transform> bones, string bone, string descendant)
    {
        if (bones.TryGetValue(bone, out var t) && (!bones.TryGetValue(descendant, out var d) || !d.IsChildOf(t) || d == t))
            bones.Remove(bone);
    }

    /// <summary>Prefixes every name under the root and makes them unique, so the avatar binds to these bones only.</summary>
    private static void RenameBones(Transform root, Dictionary<string, Transform> bones)
    {
        var taken = new HashSet<string> { root.name };
        var mapped = new HashSet<Transform>(bones.Values);
        // Mapped bones first, so they keep their plain prefixed names.
        var order = root.GetComponentsInChildren<Transform>(true).Where(t => t != root)
            .OrderBy(t => mapped.Contains(t) ? 0 : 1).ToList();
        foreach (var t in order)
        {
            string name = BonePrefix + t.name;
            for (int i = 2; !taken.Add(name); i++) name = $"{BonePrefix}{t.name} {i}";
            t.name = name;
        }
    }

    private static HumanDescription Describe(GameObject instance, Dictionary<string, Transform> bones)
    {
        var description = new HumanDescription
        {
            human = bones.Select(kv => new HumanBone
            {
                humanName = kv.Key,
                boneName = kv.Value.name,
                limit = new HumanLimit { useDefaultValues = true },
            }).ToArray(),
            skeleton = instance.GetComponentsInChildren<Transform>(true).Select(t => new SkeletonBone
            {
                name = t.name,
                position = t.localPosition,
                rotation = t.localRotation,
                scale = t.localScale,
            }).ToArray(),
            upperArmTwist = 0.5f,
            lowerArmTwist = 0.5f,
            upperLegTwist = 0.5f,
            lowerLegTwist = 0.5f,
            armStretch = 0.05f,
            legStretch = 0.05f,
            feetSpacing = 0f,
            hasTranslationDoF = false,
        };
        return description;
    }

    private static void SetActiveByName(Transform root, string name, bool active)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) t.gameObject.SetActive(active);
    }

    /// <summary>
    /// Switches the model's Built-in Standard materials to URP Lit, keeping their colour, texture, normal
    /// map, emission and smoothness (the packs ship Built-in materials, which render pink in URP).
    /// Changes the pack's material assets, as the Render Pipeline Converter would. Returns how many changed.
    /// </summary>
    private static int ConvertMaterials(GameObject instance)
    {
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) return 0;
        int count = 0;
        var done = new HashSet<Material>();
        foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
        {
            foreach (var m in r.sharedMaterials)
            {
                if (m == null || !done.Add(m) || m.shader == null) continue;
                string shader = m.shader.name;
                if (shader != "Standard" && shader != "Standard (Specular setup)" && !shader.StartsWith("Legacy Shaders/")) continue;
                if (!AssetDatabase.Contains(m)) continue;

                Texture main = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                Color color = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
                Texture bump = m.HasProperty("_BumpMap") ? m.GetTexture("_BumpMap") : null;
                Texture emissionMap = m.HasProperty("_EmissionMap") ? m.GetTexture("_EmissionMap") : null;
                Color emission = m.HasProperty("_EmissionColor") && m.IsKeywordEnabled("_EMISSION") ? m.GetColor("_EmissionColor") : Color.black;
                float smoothness = m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") : 0.3f;
                float metallic = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f;

                Undo.RecordObject(m, "Convert to URP");
                m.shader = lit;
                m.SetTexture("_BaseMap", main);
                m.SetColor("_BaseColor", color);
                m.SetFloat("_Smoothness", smoothness);
                m.SetFloat("_Metallic", metallic);
                if (bump != null)
                {
                    m.SetTexture("_BumpMap", bump);
                    m.EnableKeyword("_NORMALMAP");
                }
                if (emission.maxColorComponent > 0f || emissionMap != null)
                {
                    m.SetColor("_EmissionColor", emission);
                    if (emissionMap != null) m.SetTexture("_EmissionMap", emissionMap);
                    m.EnableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                EditorUtility.SetDirty(m);
                count++;
            }
        }
        return count;
    }

    /// <summary>Raises the arms straight out to the sides (most of the kids stand in an A-pose).</summary>
    private static void StraightenArms(Dictionary<string, Transform> bones)
    {
        var side = bones["LeftUpperArm"].position - bones["RightUpperArm"].position; // toward the character's left
        side.y = 0f;
        if (side.sqrMagnitude < 1e-8f) return;
        side.Normalize();
        Align(bones["LeftUpperArm"], bones["LeftLowerArm"], side);
        Align(bones["LeftLowerArm"], bones["LeftHand"], side);
        Align(bones["RightUpperArm"], bones["RightLowerArm"], -side);
        Align(bones["RightLowerArm"], bones["RightHand"], -side);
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
            // Only the model and its Animator (scripts are removed dependents first: MovePlayerInput needs CreatureMover).
            PlayerPet.StripToModel(instance);
            if (instance.GetComponentsInChildren<MonoBehaviour>(true).Length > 0 || instance.GetComponentInChildren<CharacterController>(true) != null)
                return "couldn't remove the pack's scripts (see the Console). Skipped.";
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
