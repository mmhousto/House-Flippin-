using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HouseFlippin.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// House Flippin > Capture Key Art: renders Niko and Koko, the game's two main characters, as
/// high-resolution PNGs to build the app icon, store graphics, capsules and posters from.
/// Each shot is saved twice: with a clear background (to lay over your own art) and on a sky-blue one.
/// Files go to KeyArt/ next to Assets (ignored by git; keep the finished art wherever you like).
/// Needs the characters set up first (House Flippin > Set Up Characters and Pets).
/// </summary>
public static class KeyArtCapture
{
    private const string AnimationFolder = "Assets/StarterAssets/ThirdPersonController/Character/Animations/";
    private const int Layer = CharacterPreview.PreviewLayer;
    private static readonly Color Sky = new Color(0.49f, 0.78f, 0.94f, 1f);
    /// <summary>Both kids are scaled to this height (m), as in game where every kid is the same size.</summary>
    private const float KidHeight = 1.4f;

    private struct Shot
    {
        public string Name;
        public int Width, Height;
        public string[] Kids;
        public string Pose; // "Idle" or "Flip"
        public string Use;
    }

    private static readonly Shot[] Shots =
    {
        new Shot { Name = "Niko_Idle", Width = 2048, Height = 2048, Kids = new[] { MainCharacters.Niko }, Pose = "Idle", Use = "app icon, avatars, social" },
        new Shot { Name = "Koko_Idle", Width = 2048, Height = 2048, Kids = new[] { MainCharacters.Koko }, Pose = "Idle", Use = "app icon, avatars, social" },
        new Shot { Name = "Niko_Flip", Width = 2048, Height = 2048, Kids = new[] { MainCharacters.Niko }, Pose = "Flip", Use = "stickers, posters, trailer end card" },
        new Shot { Name = "Koko_Flip", Width = 2048, Height = 2048, Kids = new[] { MainCharacters.Koko }, Pose = "Flip", Use = "stickers, posters, trailer end card" },
        new Shot { Name = "NikoKoko_Wide", Width = 3840, Height = 2160, Kids = MainCharacters.All, Pose = "Idle", Use = "feature graphics, Steam main capsule and header (crop), press kit" },
        new Shot { Name = "NikoKoko_Flip_Wide", Width = 3840, Height = 2160, Kids = MainCharacters.All, Pose = "Flip", Use = "feature graphics, trailer, press kit" },
        new Shot { Name = "NikoKoko_Poster", Width = 2160, Height = 3240, Kids = MainCharacters.All, Pose = "Idle", Use = "posters, Steam library capsule (600x900) and vertical capsule" },
        new Shot { Name = "NikoKoko_Hero", Width = 3840, Height = 1240, Kids = MainCharacters.All, Pose = "Flip", Use = "Steam library hero (no logo or text on it)" },
    };

    [MenuItem("House Flippin/Capture Key Art (Niko and Koko)")]
    private static void Capture()
    {
        var clips = new Dictionary<string, AnimationClip>
        {
            ["Idle"] = LoadClip(AnimationFolder + "Stand--Idle.anim.fbx"),
            ["Flip"] = LoadClip(AnimationFolder + "Flip.anim"),
        };
        foreach (var id in MainCharacters.All)
        {
            if (Prefab(id) == null)
            {
                EditorUtility.DisplayDialog("Capture Key Art",
                    $"{CharacterCatalog.Get(id).Name} isn't set up yet. Run House Flippin > Set Up Characters and Pets first.", "OK");
                return;
            }
        }

        string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "KeyArt");
        Directory.CreateDirectory(folder);
        var report = new StringBuilder();
        bool alphaLost = false;

        var rig = new GameObject("Key Art Rig") { hideFlags = HideFlags.HideAndDontSave };
        rig.transform.position = new Vector3(0f, -6000f, 0f);
        MakeLights(rig.transform);
        var camera = MakeCamera(rig.transform);
        try
        {
            for (int i = 0; i < Shots.Length; i++)
            {
                var shot = Shots[i];
                EditorUtility.DisplayProgressBar("Capture Key Art", shot.Name, (float)i / Shots.Length);
                clips.TryGetValue(shot.Pose, out var clip);
                var kids = Place(rig.transform, shot, clip);
                try
                {
                    Frame(camera, kids, shot);
                    foreach (bool clear in new[] { true, false })
                    {
                        camera.backgroundColor = clear ? new Color(0f, 0f, 0f, 0f) : Sky;
                        var image = Render(camera, shot.Width, shot.Height, out bool hasAlpha);
                        if (clear && !hasAlpha) alphaLost = true;
                        string file = Path.Combine(folder, $"{shot.Name}{(clear ? string.Empty : "_Sky")}.png");
                        File.WriteAllBytes(file, image);
                    }
                    report.AppendLine($"• {shot.Name} ({shot.Width}x{shot.Height}{(clip == null ? ", pose not found" : string.Empty)}): {shot.Use}");
                }
                finally
                {
                    foreach (var kid in kids) Object.DestroyImmediate(kid);
                }
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
            Object.DestroyImmediate(rig);
        }

        report.Insert(0, $"Saved to {folder} (each with a clear background, and _Sky on sky blue):\n\n");
        report.AppendLine().AppendLine("The iOS app icon must be opaque: use a _Sky image or put a clear one over your own background.");
        if (alphaLost)
            report.AppendLine("\nThe clear-background images came out opaque. Turn off HDR and post-processing on the URP asset's camera settings, or use the _Sky images.");
        Debug.Log("Key art:\n" + report);
        if (EditorUtility.DisplayDialog("Capture Key Art", report.ToString(), "Show folder", "OK"))
            EditorUtility.RevealInFinder(folder);
    }

    private static GameObject Prefab(string id) =>
        AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Resources/{CharacterCatalog.ResourceFolder}/{id}.prefab");

    private static AnimationClip LoadClip(string path) =>
        AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));

    /// <summary>Puts the shot's kids side by side, the same height, turned a little toward each other, posed.</summary>
    private static List<GameObject> Place(Transform rig, Shot shot, AnimationClip clip)
    {
        var kids = new List<GameObject>();
        int n = shot.Kids.Length;
        for (int i = 0; i < n; i++)
        {
            var go = Object.Instantiate(Prefab(shot.Kids[i]), rig);
            go.hideFlags = HideFlags.HideAndDontSave;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
            float height = KidBounds(go).size.y;
            if (height > 0.01f) go.transform.localScale = Vector3.one * (KidHeight / height);
            float x = n == 1 ? 0f : (i - (n - 1) * 0.5f) * KidHeight * 0.62f;
            // Positive yaw turns a kid to its left, which is the right of the picture.
            float yaw = n == 1 ? 15f : (i == 0 ? 18f : -18f);
            go.transform.localPosition = new Vector3(-x, 0f, 0f); // the first kid on the left of the picture
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Pose(go, clip, i);
            kids.Add(go);
        }
        return kids;
    }

    /// <summary>Samples the clip onto the kid's humanoid avatar. The second kid is a beat behind, for variety.</summary>
    private static void Pose(GameObject go, AnimationClip clip, int index)
    {
        if (clip == null) return;
        var animator = go.GetComponent<Animator>();
        if (animator == null || animator.avatar == null || !animator.avatar.isHuman) return;
        animator.enabled = true;
        if (!AnimationMode.InAnimationMode()) AnimationMode.StartAnimationMode();
        // The flip's big moment is a little before halfway; idle is the same throughout.
        float time = clip.length * (clip.name.Contains("Flip") ? 0.38f + index * 0.08f : 0.25f + index * 0.3f);
        AnimationMode.BeginSampling();
        AnimationMode.SampleAnimationClip(go, clip, time);
        AnimationMode.EndSampling();
    }

    private static Light[] MakeLights(Transform rig)
    {
        // Key from the front left, fill from the right, rim from behind (the picture's camera looks along -Z).
        return new[]
        {
            MakeLight(rig, "Key", Quaternion.Euler(28f, 210f, 0f), 1.25f, Color.white),
            MakeLight(rig, "Fill", Quaternion.Euler(10f, 140f, 0f), 0.45f, new Color(0.85f, 0.9f, 1f)),
            MakeLight(rig, "Rim", Quaternion.Euler(20f, 10f, 0f), 0.8f, new Color(1f, 0.95f, 0.85f)),
        };
    }

    private static Light MakeLight(Transform rig, string name, Quaternion rotation, float intensity, Color color)
    {
        var light = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Light>();
        light.transform.SetParent(rig, false);
        light.transform.rotation = rotation;
        light.type = LightType.Directional;
        light.intensity = intensity;
        light.color = color;
        light.cullingMask = 1 << Layer;
        light.shadows = LightShadows.None;
        return light;
    }

    private static Camera MakeCamera(Transform rig)
    {
        var go = new GameObject("Key Art Camera") { hideFlags = HideFlags.HideAndDontSave };
        go.transform.SetParent(rig, false);
        var camera = go.AddComponent<Camera>();
        camera.enabled = false;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.cullingMask = 1 << Layer;
        camera.fieldOfView = 22f; // long lens: flattering, little distortion
        camera.nearClipPlane = 0.05f;
        camera.farClipPlane = 100f;
        camera.allowHDR = false; // keeps the clear alpha
        camera.allowMSAA = true;
        var data = camera.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = false;
        return camera;
    }

    /// <summary>Points the camera at the kids from the front, a little below eye level, fitting them with a margin.</summary>
    private static void Frame(Camera camera, List<GameObject> kids, Shot shot)
    {
        var bounds = KidBounds(kids[0]);
        foreach (var kid in kids.Skip(1)) bounds.Encapsulate(KidBounds(kid));
        float aspect = (float)shot.Width / shot.Height;
        float margin = shot.Height < shot.Width / 2 ? 1.12f : 1.3f; // the hero banner is cropped tight
        float halfV = Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float fitHeight = bounds.size.y * 0.5f * margin / halfV;
        float fitWidth = bounds.size.x * 0.5f * margin / (halfV * aspect);
        float distance = Mathf.Max(fitHeight, fitWidth) + bounds.extents.z;
        var target = bounds.center;
        camera.transform.position = target + new Vector3(0f, -bounds.size.y * 0.06f, distance);
        camera.transform.LookAt(target);
    }

    /// <summary>The kid's rest-pose renderer bounds, a little widened so a pose's arms stay in the picture.</summary>
    private static Bounds KidBounds(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.one);
        var b = renderers[0].bounds;
        foreach (var r in renderers.Skip(1)) b.Encapsulate(r.bounds);
        b.Expand(new Vector3(b.size.y * 0.15f, b.size.y * 0.08f, 0f));
        return b;
    }

    private static byte[] Render(Camera camera, int width, int height, out bool hasAlpha)
    {
        var rt = RenderTexture.GetTemporary(new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGB32, 24)
        {
            sRGB = true,
            msaaSamples = 8,
        });
        var previous = RenderTexture.active;
        try
        {
            camera.targetTexture = rt;
            camera.Render();
            RenderTexture.active = rt;
            var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                hasAlpha = image.GetPixels32().Any(p => p.a < 250);
                return image.EncodeToPNG();
            }
            finally
            {
                Object.DestroyImmediate(image);
            }
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
        }
    }
}
