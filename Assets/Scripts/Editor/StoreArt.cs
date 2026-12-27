using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HouseFlippin.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// House Flippin > Capture Store Art: renders the app icon and the store graphics from the game's own
/// pieces, in the title screen's look. The house is caught halfway through its flip with confetti
/// popping, the HOUSE FLIPPIN' logo goes on top, and Niko and Koko stand either side where there's room
/// (Niko mid-flip, Koko idle). Everything is opaque on the title's sky, except Steam's library logo,
/// which Steam wants clear. Files go to StoreArt/ next to Assets (ignored by git).
/// Needs House Flippin > Set Up Font and Title, and the characters set up.
/// </summary>
public static class StoreArt
{
    private const int Layer = CharacterPreview.PreviewLayer;
    private const string AnimationFolder = "Assets/StarterAssets/ThirdPersonController/Character/Animations/";
    private const string HousePath = "Assets/Resources/" + TitleLogo.HouseResource + ".prefab";
    private const string DustMaterialPath = "Assets/Materials/VFX/FlipDust.mat";
    private const float FieldOfView = 24f;
    /// <summary>How far through its flip the house is caught: past standing on end, tipping over backwards.</summary>
    private const float FlipAngle = 115f;
    private const float HouseDepth = 30f, KidDepth = 20f;

    private sealed class Shot
    {
        public string Name, Use;
        public int Width, Height;
        public bool Clear;              // a clear background (Steam library logo)
        public bool Logo = true;
        public Vector2 LogoAt;          // viewport, 0 to 1
        public float LogoWidth;         // the words' width, as a fraction of the picture's width
        public bool House = true;
        public Vector2 HouseAt;
        public float HouseHeight;       // at most this fraction of the picture's height, as it lies
        public float HouseWidth = 0.42f; // and at most this fraction of its width
        public bool Kids;
        public Vector2 NikoAt, KokoAt;
        public float KidHeight;
        public int Confetti = 160;
    }

    private static readonly Shot[] Shots =
    {
        new Shot
        {
            Name = "AppIcon_1024", Use = "App Store / iOS app icon (opaque; iOS rounds the corners)",
            Width = 1024, Height = 1024, LogoAt = new Vector2(0.5f, 0.33f), LogoWidth = 0.86f,
            HouseAt = new Vector2(0.5f, 0.6f), HouseHeight = 0.46f, HouseWidth = 0.8f, Confetti = 130,
        },
        new Shot
        {
            Name = "Steam_MainCapsule_2464x1412", Use = "Steam main capsule (1232x706 at 2x)",
            Width = 2464, Height = 1412, LogoAt = new Vector2(0.5f, 0.36f), LogoWidth = 0.5f,
            HouseAt = new Vector2(0.5f, 0.64f), HouseHeight = 0.5f,
            Kids = true, NikoAt = new Vector2(0.16f, 0.42f), KokoAt = new Vector2(0.84f, 0.42f), KidHeight = 0.7f,
        },
        new Shot
        {
            Name = "Steam_Header_1840x860", Use = "Steam header capsule (920x430 at 2x)",
            Width = 1840, Height = 860, LogoAt = new Vector2(0.5f, 0.36f), LogoWidth = 0.48f,
            HouseAt = new Vector2(0.5f, 0.64f), HouseHeight = 0.52f,
            Kids = true, NikoAt = new Vector2(0.15f, 0.42f), KokoAt = new Vector2(0.85f, 0.42f), KidHeight = 0.74f,
        },
        new Shot
        {
            Name = "Steam_SmallCapsule_924x348", Use = "Steam small capsule (462x174 at 2x): mostly logo, to read when tiny",
            Width = 924, Height = 348, LogoAt = new Vector2(0.5f, 0.47f), LogoWidth = 0.62f,
            HouseAt = new Vector2(0.5f, 0.55f), HouseHeight = 0.7f, HouseWidth = 0.5f, Confetti = 90,
        },
        new Shot
        {
            Name = "Steam_VerticalCapsule_1496x1792", Use = "Steam vertical capsule (748x896 at 2x)",
            Width = 1496, Height = 1792, LogoAt = new Vector2(0.5f, 0.7f), LogoWidth = 0.9f,
            HouseAt = new Vector2(0.5f, 0.82f), HouseHeight = 0.3f, HouseWidth = 0.75f,
            Kids = true, NikoAt = new Vector2(0.29f, 0.27f), KokoAt = new Vector2(0.71f, 0.27f), KidHeight = 0.46f,
        },
        new Shot
        {
            Name = "Steam_LibraryCapsule_1200x1800", Use = "Steam library capsule (600x900 at 2x)",
            Width = 1200, Height = 1800, LogoAt = new Vector2(0.5f, 0.7f), LogoWidth = 0.92f,
            HouseAt = new Vector2(0.5f, 0.82f), HouseHeight = 0.28f, HouseWidth = 0.75f,
            Kids = true, NikoAt = new Vector2(0.28f, 0.27f), KokoAt = new Vector2(0.72f, 0.27f), KidHeight = 0.44f,
        },
        new Shot
        {
            Name = "Steam_LibraryHero_3840x1240", Use = "Steam library hero (no logo or text on it, as Steam asks)",
            Width = 3840, Height = 1240, Logo = false,
            HouseAt = new Vector2(0.5f, 0.56f), HouseHeight = 0.6f, HouseWidth = 0.3f,
            Kids = true, NikoAt = new Vector2(0.3f, 0.42f), KokoAt = new Vector2(0.7f, 0.42f), KidHeight = 0.78f,
        },
        new Shot
        {
            Name = "Steam_LibraryLogo_1280x720", Use = "Steam library logo (clear background, laid over the hero)",
            Width = 1280, Height = 720, Clear = true, LogoAt = new Vector2(0.5f, 0.5f), LogoWidth = 0.92f, House = false, Confetti = 0,
        },
        new Shot
        {
            Name = "Poster_2160x3240", Use = "posters, social, press kit (2:3)",
            Width = 2160, Height = 3240, LogoAt = new Vector2(0.5f, 0.71f), LogoWidth = 0.9f,
            HouseAt = new Vector2(0.5f, 0.83f), HouseHeight = 0.26f, HouseWidth = 0.75f,
            Kids = true, NikoAt = new Vector2(0.28f, 0.27f), KokoAt = new Vector2(0.72f, 0.27f), KidHeight = 0.44f, Confetti = 200,
        },
        new Shot
        {
            Name = "Feature_3840x2160", Use = "feature graphics, trailer end card, press kit (16:9)",
            Width = 3840, Height = 2160, LogoAt = new Vector2(0.5f, 0.36f), LogoWidth = 0.46f,
            HouseAt = new Vector2(0.5f, 0.64f), HouseHeight = 0.48f,
            Kids = true, NikoAt = new Vector2(0.17f, 0.42f), KokoAt = new Vector2(0.83f, 0.42f), KidHeight = 0.7f, Confetti = 200,
        },
    };

    [MenuItem("House Flippin/Capture Store Art")]
    private static void Capture()
    {
        var housePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HousePath);
        if (housePrefab == null || GameFont.Font == null)
        {
            EditorUtility.DisplayDialog("Capture Store Art", "Run House Flippin > Set Up Font and Title first.", "OK");
            return;
        }
        var kidPrefabs = MainCharacters.All.Select(id =>
            AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Resources/{CharacterCatalog.ResourceFolder}/{id}.prefab")).ToArray();
        var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AnimationFolder + "StarterAssetsThirdPerson.controller");
        var dustMaterial = TitleArt.DustMaterial(AssetDatabase.LoadAssetAtPath<Material>(DustMaterialPath));
        var confettiMaterial = TitleArt.ConfettiMaterial(dustMaterial);

        string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "StoreArt");
        Directory.CreateDirectory(folder);
        var report = new StringBuilder($"Saved to {folder}:\n\n");
        bool kidsMissing = kidPrefabs.Any(p => p == null);

        var rig = new GameObject("Store Art Rig") { hideFlags = HideFlags.HideAndDontSave };
        rig.transform.position = new Vector3(0f, -8000f, 0f);
        var camera = MakeCamera(rig.transform);
        MakeLights(rig.transform);
        try
        {
            for (int i = 0; i < Shots.Length; i++)
            {
                var shot = Shots[i];
                EditorUtility.DisplayProgressBar("Capture Store Art", shot.Name, (float)i / Shots.Length);
                Random.InitState(1234 + i); // the same confetti every time
                var built = new List<GameObject>();
                var rt = RenderTexture.GetTemporary(new RenderTextureDescriptor(shot.Width, shot.Height, RenderTextureFormat.ARGB32, 24) { sRGB = true, msaaSamples = 8 });
                try
                {
                    camera.targetTexture = rt;
                    camera.aspect = (float)shot.Width / shot.Height;
                    camera.backgroundColor = shot.Clear ? new Color(0f, 0f, 0f, 0f) : new Color(0.5f, 0.78f, 0.97f, 1f);
                    if (!shot.Clear) built.Add(Background(camera, shot));
                    if (shot.House) built.AddRange(House(camera, shot, housePrefab, confettiMaterial));
                    if (shot.Kids && !kidsMissing)
                    {
                        // Both mid-flip, a beat apart so they don't look copied.
                        built.Add(Kid(camera, kidPrefabs[0], shot.NikoAt, shot.KidHeight, 25f, controller, 0.3f));
                        built.Add(Kid(camera, kidPrefabs[1], shot.KokoAt, shot.KidHeight, -25f, controller, 0.22f));
                    }
                    if (shot.Logo) built.Add(Logo(camera, shot));
                    // Twice: the first sizes the canvases to the picture, the second lays them out at that size.
                    Canvas.ForceUpdateCanvases();
                    Canvas.ForceUpdateCanvases();
                    File.WriteAllBytes(Path.Combine(folder, shot.Name + ".png"), Render(camera, rt));
                    report.AppendLine($"• {shot.Name}: {shot.Use}");
                }
                finally
                {
                    camera.targetTexture = null;
                    RenderTexture.ReleaseTemporary(rt);
                    foreach (var go in built) if (go != null) Object.DestroyImmediate(go);
                }
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            Object.DestroyImmediate(rig);
            if (confettiMaterial != null) Object.DestroyImmediate(confettiMaterial);
        }

        if (kidsMissing) report.AppendLine("\nNiko or Koko isn't set up, so they were left out. Run House Flippin > Set Up Characters and Pets.");
        report.AppendLine("\nFor sizes Steam or the App Store ask for at 1x, scale these down by half.");
        Debug.Log("Store art:\n" + report);
        if (EditorUtility.DisplayDialog("Capture Store Art", report.ToString(), "Show folder", "OK"))
            EditorUtility.RevealInFinder(folder);
    }

    // ---------- Kid store pictures (in-app purchases) ----------

    private const int KidArtSize = 1024;

    /// <summary>
    /// House Flippin > Capture Kid Store Art: one 1024x1024 picture per store product (each paid kid, and
    /// the Kung Fu Pack with all five), in the same look as the store art: the title's sky and sunburst,
    /// confetti popping behind, the kid mid-flip, and their name in the logo's lettering. Opaque, for the
    /// App Store's in-app purchase promotional images and the Steam DLC pages. Files go to StoreArt/Kids/.
    /// </summary>
    [MenuItem("House Flippin/Capture Kid Store Art (In-App Purchases)")]
    private static void CaptureKids()
    {
        if (GameFont.Font == null)
        {
            EditorUtility.DisplayDialog("Capture Kid Store Art", "Run House Flippin > Set Up Font and Title first.", "OK");
            return;
        }
        var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AnimationFolder + "StarterAssetsThirdPerson.controller");
        var dustMaterial = TitleArt.DustMaterial(AssetDatabase.LoadAssetAtPath<Material>(DustMaterialPath));
        var confettiMaterial = TitleArt.ConfettiMaterial(dustMaterial);

        string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "StoreArt", "Kids");
        Directory.CreateDirectory(folder);
        var report = new StringBuilder($"Saved to {folder}:\n\n");
        var missing = new List<string>();
        var notes = new List<string>();

        var rig = new GameObject("Kid Store Art Rig") { hideFlags = HideFlags.HideAndDontSave };
        rig.transform.position = new Vector3(0f, -8000f, 0f);
        var camera = MakeCamera(rig.transform);
        MakeLights(rig.transform);
        try
        {
            var products = StoreCatalog.All;
            for (int i = 0; i < products.Length; i++)
            {
                var product = products[i];
                EditorUtility.DisplayProgressBar("Capture Kid Store Art", product.Name, (float)i / products.Length);
                var kids = new List<GameObject>();
                foreach (var id in product.CharacterIds)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Resources/{CharacterCatalog.ResourceFolder}/{id}.prefab");
                    if (prefab != null) kids.Add(prefab);
                    else missing.Add(CharacterCatalog.Get(id)?.Name ?? id);
                }
                if (kids.Count == 0) continue;

                Random.InitState(4321 + i);
                string file = "IAP_" + product.Id.Substring(product.Id.LastIndexOf('.') + 1) + "_1024";
                var built = new List<GameObject>();
                var rt = RenderTexture.GetTemporary(new RenderTextureDescriptor(KidArtSize, KidArtSize, RenderTextureFormat.ARGB32, 24) { sRGB = true, msaaSamples = 8 });
                try
                {
                    camera.targetTexture = rt;
                    camera.aspect = 1f;
                    camera.backgroundColor = new Color(0.5f, 0.78f, 0.97f, 1f);
                    var middle = new Vector2(0.5f, 0.58f);
                    built.Add(KidBackground(camera, middle));
                    built.AddRange(KidConfetti(camera, middle, kids.Count == 1 ? 110 : 160, confettiMaterial));
                    if (kids.Count == 1)
                    {
                        built.Add(Kid(camera, kids[0], middle, 0.66f, 22f, controller, 0.28f, out var note));
                        notes.Add(note);
                    }
                    else
                    {
                        // A row, the middle one a little bigger and in front, each a beat apart in the flip.
                        for (int k = 0; k < kids.Count; k++)
                        {
                            float u = kids.Count == 1 ? 0.5f : (float)k / (kids.Count - 1);
                            float x = Mathf.Lerp(0.15f, 0.85f, u);
                            bool centre = Mathf.Abs(u - 0.5f) < 0.01f;
                            float height = centre ? 0.5f : 0.42f;
                            float turn = Mathf.Lerp(30f, -30f, u);
                            var kid = Kid(camera, kids[k], new Vector2(x, centre ? 0.6f : 0.57f), height, turn, controller, 0.16f + 0.05f * k, out var note);
                            notes.Add(note);
                            if (!centre) kid.transform.position += camera.transform.forward * 2f; // behind the middle one
                            built.Add(kid);
                        }
                    }
                    built.Add(KidName(camera, product.Name.ToUpperInvariant()));
                    Canvas.ForceUpdateCanvases();
                    Canvas.ForceUpdateCanvases();
                    File.WriteAllBytes(Path.Combine(folder, file + ".png"), Render(camera, rt));
                    report.AppendLine($"• {file}: {product.Name} ({product.Id})");
                    if (kids.Count == 1) report.AppendLine("    " + notes[notes.Count - 1]);
                }
                finally
                {
                    camera.targetTexture = null;
                    RenderTexture.ReleaseTemporary(rt);
                    foreach (var go in built) if (go != null) Object.DestroyImmediate(go);
                }
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            Object.DestroyImmediate(rig);
            if (confettiMaterial != null) Object.DestroyImmediate(confettiMaterial);
        }

        if (missing.Count > 0)
            report.AppendLine($"\nNot set up, so left out: {string.Join(", ", missing.Distinct())}. Run House Flippin > Set Up Characters and Pets.");
        report.AppendLine("\nApp Store Connect: add each as its in-app purchase's promotional image (1024x1024).");
        Debug.Log("Kid store art:\n" + report);
        if (EditorUtility.DisplayDialog("Capture Kid Store Art", report.ToString(), "Show folder", "OK"))
            EditorUtility.RevealInFinder(folder);
    }

    /// <summary>
    /// One Steam store-bundle picture: where the game's logo and the pack's name go (as fractions of the
    /// picture), and the stretch the pack's kids stand along. Rendered at exactly Steam's upload size.
    /// </summary>
    private sealed class BundleShot
    {
        public string Name;
        public int Width, Height;
        public Vector2 LogoAt;
        /// <summary>The logo's width as a fraction of the picture's (the words are about 0.38 as tall as wide).</summary>
        public float LogoWidth;
        public Vector2 NameAt;
        /// <summary>The pack name's font size as a fraction of the picture's height, and its widest as a fraction of the width.</summary>
        public float NameSize, NameWidth;
        public float KidsFrom, KidsTo, KidsY, KidHeight;
        public Vector2 SunAt;
    }

    private static readonly BundleShot[] BundleShots =
    {
        new BundleShot
        {
            Name = "PackageHeader_1414x464", Width = 1414, Height = 464,
            LogoAt = new Vector2(0.26f, 0.68f), LogoWidth = 0.34f, NameAt = new Vector2(0.26f, 0.22f), NameSize = 0.2f, NameWidth = 0.46f,
            KidsFrom = 0.55f, KidsTo = 0.95f, KidsY = 0.5f, KidHeight = 0.84f, SunAt = new Vector2(0.75f, 0.5f),
        },
        new BundleShot
        {
            Name = "HeaderCapsule_920x430", Width = 920, Height = 430,
            LogoAt = new Vector2(0.27f, 0.67f), LogoWidth = 0.42f, NameAt = new Vector2(0.27f, 0.23f), NameSize = 0.19f, NameWidth = 0.5f,
            KidsFrom = 0.58f, KidsTo = 0.95f, KidsY = 0.5f, KidHeight = 0.8f, SunAt = new Vector2(0.77f, 0.5f),
        },
        new BundleShot
        {
            Name = "SmallCapsule_462x174", Width = 462, Height = 174,
            LogoAt = new Vector2(0.32f, 0.66f), LogoWidth = 0.52f, NameAt = new Vector2(0.32f, 0.18f), NameSize = 0.2f, NameWidth = 0.6f,
            KidsFrom = 0.65f, KidsTo = 0.96f, KidsY = 0.5f, KidHeight = 0.84f, SunAt = new Vector2(0.82f, 0.5f),
        },
        new BundleShot
        {
            Name = "MainCapsule_1232x706", Width = 1232, Height = 706,
            LogoAt = new Vector2(0.5f, 0.83f), LogoWidth = 0.4f, NameAt = new Vector2(0.5f, 0.1f), NameSize = 0.13f, NameWidth = 0.8f,
            KidsFrom = 0.16f, KidsTo = 0.84f, KidsY = 0.46f, KidHeight = 0.5f, SunAt = new Vector2(0.5f, 0.46f),
        },
    };

    /// <summary>
    /// House Flippin > Capture Bundle Store Art (Steam): the Steam store bundle graphics for each pack (the
    /// Kung Fu Pack, the Space Pack) at exactly the upload sizes: package header 1414x464, header capsule
    /// 920x430, small capsule 462x174 and main capsule 1232x706. Each has the game's logo, the pack's name and
    /// its kids mid-flip, on the title's sky. Files go to StoreArt/Bundles/.
    /// </summary>
    [MenuItem("House Flippin/Capture Bundle Store Art (Steam)")]
    private static void CaptureBundles()
    {
        if (GameFont.Font == null)
        {
            EditorUtility.DisplayDialog("Capture Bundle Store Art", "Run House Flippin > Set Up Font and Title first.", "OK");
            return;
        }
        var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AnimationFolder + "StarterAssetsThirdPerson.controller");
        var dustMaterial = TitleArt.DustMaterial(AssetDatabase.LoadAssetAtPath<Material>(DustMaterialPath));
        var confettiMaterial = TitleArt.ConfettiMaterial(dustMaterial);

        string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "StoreArt", "Bundles");
        Directory.CreateDirectory(folder);
        var report = new StringBuilder($"Saved to {folder}:\n\n");
        var missing = new List<string>();

        var rig = new GameObject("Bundle Store Art Rig") { hideFlags = HideFlags.HideAndDontSave };
        rig.transform.position = new Vector3(0f, -8000f, 0f);
        var camera = MakeCamera(rig.transform);
        MakeLights(rig.transform);
        try
        {
            var packs = StoreCatalog.All.Where(p => p.CharacterIds.Length > 1).ToArray();
            int done = 0, total = packs.Length * BundleShots.Length;
            foreach (var pack in packs)
            {
                var kids = new List<GameObject>();
                foreach (var id in pack.CharacterIds)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Resources/{CharacterCatalog.ResourceFolder}/{id}.prefab");
                    if (prefab != null) kids.Add(prefab);
                    else missing.Add(CharacterCatalog.Get(id)?.Name ?? id);
                }
                if (kids.Count == 0) continue;
                string packName = pack.Id.Substring(pack.Id.LastIndexOf('.') + 1);
                foreach (var shot in BundleShots)
                {
                    EditorUtility.DisplayProgressBar("Capture Bundle Store Art", $"{pack.Name}: {shot.Name}", (float)done++ / total);
                    Random.InitState(9876 + done);
                    string file = $"Bundle_{packName}_{shot.Name}";
                    var built = new List<GameObject>();
                    var rt = RenderTexture.GetTemporary(new RenderTextureDescriptor(shot.Width, shot.Height, RenderTextureFormat.ARGB32, 24) { sRGB = true, msaaSamples = 8 });
                    try
                    {
                        camera.targetTexture = rt;
                        camera.aspect = (float)shot.Width / shot.Height;
                        camera.backgroundColor = new Color(0.5f, 0.78f, 0.97f, 1f);
                        var back = MakeCanvas(camera, "Background", camera.farClipPlane * 0.9f);
                        TitleArt.Backdrop((RectTransform)back.transform, shot.SunAt, Mathf.Max(shot.Width, shot.Height) * 1.6f);
                        built.Add(back.gameObject);
                        var middle = new Vector2((shot.KidsFrom + shot.KidsTo) * 0.5f, shot.KidsY);
                        built.AddRange(KidConfetti(camera, middle, 90 + 20 * kids.Count, confettiMaterial));
                        built.AddRange(KidRow(camera, kids, shot.KidsFrom, shot.KidsTo, shot.KidsY, shot.KidHeight, controller));
                        built.Add(BundleText(camera, shot, pack.Name.ToUpperInvariant()));
                        Canvas.ForceUpdateCanvases();
                        Canvas.ForceUpdateCanvases();
                        File.WriteAllBytes(Path.Combine(folder, file + ".png"), Render(camera, rt));
                        report.AppendLine($"• {file}");
                    }
                    finally
                    {
                        camera.targetTexture = null;
                        RenderTexture.ReleaseTemporary(rt);
                        foreach (var go in built) if (go != null) Object.DestroyImmediate(go);
                    }
                }
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            Object.DestroyImmediate(rig);
            if (confettiMaterial != null) Object.DestroyImmediate(confettiMaterial);
        }

        if (missing.Count > 0)
            report.AppendLine($"\nNot set up, so left out: {string.Join(", ", missing.Distinct())}. Run House Flippin > Set Up Characters and Pets.");
        report.AppendLine("\nSteamworks: upload each in its store bundle's Graphical Assets, at the size in its name (no scaling needed).");
        Debug.Log("Bundle store art:\n" + report);
        if (EditorUtility.DisplayDialog("Capture Bundle Store Art", report.ToString(), "Show folder", "OK"))
            EditorUtility.RevealInFinder(folder);
    }

    /// <summary>
    /// Kids in a row from <paramref name="from"/> to <paramref name="to"/> across the picture, a beat apart in
    /// the flip; the middle one (for an odd count) bigger and in front. Posed first, then measured on the
    /// picture and shrunk together until no two overlap and none runs off the edge, so they never clip
    /// into each other however wide their flip poses are.
    /// </summary>
    private static List<GameObject> KidRow(Camera camera, List<GameObject> kids, float from, float to, float y, float height, RuntimeAnimatorController controller)
    {
        var made = new List<GameObject>();
        for (int k = 0; k < kids.Count; k++)
        {
            float u = kids.Count == 1 ? 0.5f : (float)k / (kids.Count - 1);
            bool centre = kids.Count % 2 == 1 && Mathf.Abs(u - 0.5f) < 0.01f;
            var kid = Kid(camera, kids[k], new Vector2(Mathf.Lerp(from, to, u), centre ? y + 0.02f : y), centre ? height : height * 0.86f,
                Mathf.Lerp(30f, -30f, u), controller, 0.16f + 0.05f * k);
            if (!centre) kid.transform.position += camera.transform.forward * 2f; // behind the middle one
            made.Add(kid);
        }
        // Perspective makes one pass slightly off, so measure again after each shrink.
        for (int pass = 0; pass < 4; pass++)
        {
            var spans = made.Select(kid => ViewportSpan(camera, kid)).ToList();
            float scale = 1f;
            const float Gap = 0.012f; // a little sky between neighbours, as a fraction of the picture's width
            for (int k = 0; k + 1 < spans.Count; k++)
            {
                float centres = spans[k + 1].y + spans[k + 1].x - spans[k].y - spans[k].x; // twice the centre distance
                float widths = spans[k].y - spans[k].x + spans[k + 1].y - spans[k + 1].x;
                if (widths > 0.0001f) scale = Mathf.Min(scale, (centres - 2f * Gap) / widths);
            }
            if (spans.Count > 0)
            {
                float firstCentre = (spans[0].x + spans[0].y) * 0.5f, firstHalf = (spans[0].y - spans[0].x) * 0.5f;
                float lastCentre = (spans[spans.Count - 1].x + spans[spans.Count - 1].y) * 0.5f, lastHalf = (spans[spans.Count - 1].y - spans[spans.Count - 1].x) * 0.5f;
                if (firstHalf > 0.0001f) scale = Mathf.Min(scale, (firstCentre - Gap) / firstHalf);
                if (lastHalf > 0.0001f) scale = Mathf.Min(scale, (1f - Gap - lastCentre) / lastHalf);
            }
            if (scale >= 0.995f) break;
            scale = Mathf.Max(0.2f, scale * 0.98f);
            foreach (var kid in made)
            {
                var before = VisibleBounds(kid).center;
                kid.transform.localScale *= scale;
                kid.transform.position += before - VisibleBounds(kid).center;
            }
        }
        return made;
    }

    /// <summary>Where a kid starts and ends across the picture (x = left edge, y = right edge, 0 to 1).</summary>
    private static Vector2 ViewportSpan(Camera camera, GameObject kid)
    {
        var b = VisibleBounds(kid);
        float min = float.MaxValue, max = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
            float x = camera.WorldToViewportPoint(corner).x;
            min = Mathf.Min(min, x);
            max = Mathf.Max(max, x);
        }
        return new Vector2(min, max);
    }

    /// <summary>The game's logo and the pack's name, in front of everything.</summary>
    private static GameObject BundleText(Camera camera, BundleShot shot, string packName)
    {
        var canvas = MakeCanvas(camera, "Words", 1f);
        var logo = new GameObject("Logo", typeof(RectTransform)).GetComponent<RectTransform>();
        logo.SetParent(canvas.transform, false);
        logo.anchorMin = logo.anchorMax = shot.LogoAt;
        logo.sizeDelta = Vector2.zero;
        TitleArt.Words(logo, shot.Width * shot.LogoWidth / 1000f);
        var name = new GameObject("Name", typeof(RectTransform)).GetComponent<RectTransform>();
        name.SetParent(canvas.transform, false);
        name.anchorMin = name.anchorMax = shot.NameAt;
        name.sizeDelta = Vector2.zero;
        name.localRotation = Quaternion.Euler(0f, 0f, 3f);
        TitleArt.Label(name, packName, shot.Height * shot.NameSize, Vector2.zero, shot.Width * shot.NameWidth);
        SetLayer(canvas.gameObject);
        foreach (var text in canvas.GetComponentsInChildren<TMPro.TMP_Text>()) text.ForceMeshUpdate();
        return canvas.gameObject;
    }

    private static GameObject KidBackground(Camera camera, Vector2 sunAt)
    {
        var canvas = MakeCanvas(camera, "Background", camera.farClipPlane * 0.9f);
        TitleArt.Backdrop((RectTransform)canvas.transform, sunAt, KidArtSize * 1.8f);
        return canvas.gameObject;
    }

    /// <summary>Confetti popping behind the kids (further from the camera than they are).</summary>
    private static IEnumerable<GameObject> KidConfetti(Camera camera, Vector2 at, int count, Material material)
    {
        if (material == null || count <= 0) yield break;
        var target = camera.ViewportToWorldPoint(new Vector3(at.x, at.y, HouseDepth));
        var confetti = TitleArt.Confetti(camera.transform.parent, Layer, VisibleHeight(camera, HouseDepth) * 0.45f, material);
        confetti.gameObject.hideFlags = HideFlags.HideAndDontSave;
        var main = confetti.main;
        main.useUnscaledTime = false;
        TitleArt.Pop(confetti, target, count);
        confetti.Simulate(0.42f, true, false, true);
        yield return confetti.gameObject;
    }

    /// <summary>The product's name along the bottom, in the logo's lettering, shrunk to fit if it's long.</summary>
    private static GameObject KidName(Camera camera, string name)
    {
        var canvas = MakeCanvas(camera, "Name", 1f);
        var holder = new GameObject("Name", typeof(RectTransform)).GetComponent<RectTransform>();
        holder.SetParent(canvas.transform, false);
        holder.anchorMin = holder.anchorMax = new Vector2(0.5f, 0.13f);
        holder.sizeDelta = Vector2.zero;
        holder.localRotation = Quaternion.Euler(0f, 0f, 3f);
        TitleArt.Label(holder, name, 150f, Vector2.zero, KidArtSize * 0.86f);
        SetLayer(canvas.gameObject);
        foreach (var text in canvas.GetComponentsInChildren<TMPro.TMP_Text>()) text.ForceMeshUpdate();
        return canvas.gameObject;
    }

    // ---------- Pieces ----------

    /// <summary>The title's sky and sunburst, on a canvas at the very back.</summary>
    private static GameObject Background(Camera camera, Shot shot)
    {
        var canvas = MakeCanvas(camera, "Background", camera.farClipPlane * 0.9f);
        var sunAt = shot.Logo ? shot.LogoAt : shot.HouseAt;
        TitleArt.Backdrop((RectTransform)canvas.transform, sunAt, Mathf.Max(shot.Width, shot.Height) * 1.6f);
        return canvas.gameObject;
    }

    /// <summary>The logo words, on a canvas in front of everything.</summary>
    private static GameObject Logo(Camera camera, Shot shot)
    {
        var canvas = MakeCanvas(camera, "Logo", 1f);
        var holder = new GameObject("Logo", typeof(RectTransform)).GetComponent<RectTransform>();
        holder.SetParent(canvas.transform, false);
        holder.anchorMin = holder.anchorMax = shot.LogoAt;
        holder.sizeDelta = Vector2.zero;
        // The words are about 1000 units wide at scale 1 (FLIPPIN' is the wide line).
        TitleArt.Words(holder, shot.Width * shot.LogoWidth / 1000f);
        SetLayer(canvas.gameObject);
        foreach (var text in canvas.GetComponentsInChildren<TMPro.TMP_Text>()) text.ForceMeshUpdate();
        return canvas.gameObject;
    }

    /// <summary>
    /// The house, caught halfway through flipping over backwards, with confetti bursting from it. It's
    /// tipped first and then sized, so it fits <see cref="Shot.HouseHeight"/> of the picture's height and
    /// <see cref="Shot.HouseWidth"/> of its width as it lies.
    /// </summary>
    private static IEnumerable<GameObject> House(Camera camera, Shot shot, GameObject prefab, Material confettiMaterial)
    {
        var copy = Copy(prefab, camera.transform.parent);
        var bounds = VisibleBounds(copy);
        var pivot = new GameObject("House Pivot") { hideFlags = HideFlags.HideAndDontSave };
        pivot.transform.SetParent(camera.transform.parent, false);
        pivot.transform.position = bounds.center;
        copy.transform.SetParent(pivot.transform, true);
        // Face the camera three-quarters on, then tip over backwards (away from the camera) with a little roll.
        pivot.transform.rotation = Quaternion.Euler(0f, 180f + 32f, 0f) * Quaternion.Euler(-FlipAngle, 0f, 14f);

        bounds = VisibleBounds(pivot);
        float visibleHeight = VisibleHeight(camera, HouseDepth);
        float visibleWidth = visibleHeight * camera.aspect;
        float scale = Mathf.Min(shot.HouseHeight * visibleHeight / Mathf.Max(0.01f, bounds.size.y),
                                shot.HouseWidth * visibleWidth / Mathf.Max(0.01f, bounds.size.x));
        pivot.transform.localScale = Vector3.one * scale;
        bounds = VisibleBounds(pivot);
        var target = camera.ViewportToWorldPoint(new Vector3(shot.HouseAt.x, shot.HouseAt.y, HouseDepth));
        pivot.transform.position += target - bounds.center;
        SetLayer(pivot);

        var made = new List<GameObject> { pivot };
        if (shot.Confetti > 0 && confettiMaterial != null)
        {
            float size = Mathf.Max(bounds.size.x, bounds.size.y); // the house's size as it lies
            var confetti = TitleArt.Confetti(camera.transform.parent, Layer, size * 0.8f, confettiMaterial);
            confetti.gameObject.hideFlags = HideFlags.HideAndDontSave;
            var main = confetti.main;
            main.useUnscaledTime = false;
            TitleArt.Pop(confetti, target, shot.Confetti);
            confetti.Simulate(0.42f, true, false, true); // popped and flying out
            made.Add(confetti.gameObject);
        }
        return made;
    }

    /// <summary>
    /// A kid mid-flip at a point in the picture, the given height, turned toward the middle. Posed by
    /// playing the game's own Animator controller (Flip trigger) with root motion off, so the kid stays
    /// where it's put; then measured from the posed mesh, and sized and placed.
    /// </summary>
    private static GameObject Kid(Camera camera, GameObject prefab, Vector2 at, float height, float turn, RuntimeAnimatorController controller, float flipSeconds)
        => Kid(camera, prefab, at, height, turn, controller, flipSeconds, out _);

    private static GameObject Kid(Camera camera, GameObject prefab, Vector2 at, float height, float turn, RuntimeAnimatorController controller, float flipSeconds, out string note)
    {
        var kid = Copy(prefab, camera.transform.parent);
        kid.transform.localPosition = Vector3.zero;
        kid.transform.rotation = Quaternion.Euler(0f, 180f + turn, 0f);
        string posed = Pose(kid, controller, flipSeconds);
        var bounds = VisibleBounds(kid);
        // Safety net: the renderers' own bounds are only from the bind pose, but they're the right size.
        // If the posed measurement is wildly off from them, trust them instead.
        var rough = RendererBounds(kid);
        bool fellBack = false;
        if (rough.size.y > 0.0001f && (bounds.size.y < rough.size.y * 0.3f || bounds.size.y > rough.size.y * 3f))
        {
            bounds = rough;
            fellBack = true;
        }
        var renderers = kid.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !(r is ParticleSystemRenderer)).ToList();
        var pink = renderers.SelectMany(r => r.sharedMaterials).Where(m => m == null || m.shader == null || !m.shader.name.StartsWith("Universal Render Pipeline"))
            .Select(m => m == null ? "(none)" : m.shader.name).Distinct().ToList();
        note = $"{prefab.name}: {posed}; {renderers.Count} renderers;{(fellBack ? " measured from renderer bounds (posed mesh looked wrong);" : string.Empty)} posed size {bounds.size.x:0.##} x {bounds.size.y:0.##} x {bounds.size.z:0.##}" +
               (pink.Count > 0 ? $"; non-URP shaders: {string.Join(", ", pink)}" : string.Empty);
        float scale = height * VisibleHeight(camera, KidDepth) / Mathf.Max(0.0001f, bounds.size.y);
        kid.transform.localScale *= scale;
        bounds = fellBack ? RendererBounds(kid) : VisibleBounds(kid);
        var target = camera.ViewportToWorldPoint(new Vector3(at.x, at.y, KidDepth));
        kid.transform.position += target - bounds.center;
        return kid;
    }

    private static readonly int GroundedId = Animator.StringToHash("Grounded");
    private static readonly int FlipId = Animator.StringToHash("Flip");
    private static readonly int MotionSpeedId = Animator.StringToHash("MotionSpeed");

    private static string Pose(GameObject kid, RuntimeAnimatorController controller, float flipSeconds)
    {
        var animator = kid.GetComponentInChildren<Animator>(true);
        if (controller == null) return "not posed: the Starter Assets controller is missing";
        if (animator == null) return "not posed: no Animator";
        if (animator.avatar == null) return $"not posed: the Animator on {animator.name} has no avatar";
        if (!animator.avatar.isHuman) return $"not posed: {animator.avatar.name} isn't a humanoid avatar";
        animator.enabled = true;
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.Rebind();
        animator.SetBool(GroundedId, true);
        animator.SetFloat(MotionSpeedId, 1f);
        animator.Update(0.5f); // settle into idle
        animator.SetTrigger(FlipId);
        animator.Update(0f);
        // Step through the flip in small steps (one big step can skip the transition).
        for (float t = 0f; t < flipSeconds; t += 1f / 60f) animator.Update(1f / 60f);
        // Left enabled: nothing ticks an Animator in edit mode, so the pose holds for the render.
        return $"posed with {animator.avatar.name} on {animator.name}";
    }

    // ---------- Helpers ----------

    /// <summary>A copy with its scripts, colliders and bodies removed (made under an inactive holder so none wake up).</summary>
    private static GameObject Copy(GameObject prefab, Transform parent)
    {
        var holder = new GameObject("Holder") { hideFlags = HideFlags.HideAndDontSave };
        holder.SetActive(false);
        var copy = Object.Instantiate(prefab, holder.transform);
        PlayerPet.StripToModel(copy);
        copy.transform.SetParent(parent, false);
        Object.DestroyImmediate(holder);
        copy.SetActive(true);
        foreach (var r in copy.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        SetLayer(copy);
        return copy;
    }

    private static void SetLayer(GameObject root)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.layer = Layer;
            t.gameObject.hideFlags = HideFlags.HideAndDontSave;
        }
    }

    private static Canvas MakeCanvas(Camera camera, string name, float distance)
    {
        var go = new GameObject(name, typeof(RectTransform)) { hideFlags = HideFlags.HideAndDontSave };
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = distance;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize; // one unit per pixel of the picture
        scaler.scaleFactor = 1f;
        SetLayer(go);
        return canvas;
    }

    private static float VisibleHeight(Camera camera, float depth) => 2f * depth * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);

    /// <summary>
    /// World bounds of what's actually showing: active, enabled renderers only (a hidden spare face would
    /// otherwise count), with skinned meshes measured in their current pose (baked), not their stale bounds.
    /// </summary>
    private static Bounds VisibleBounds(GameObject go)
    {
        bool any = false;
        var b = new Bounds(go.transform.position, Vector3.zero);
        void Add(Vector3 p)
        {
            if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
            else b.Encapsulate(p);
        }
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r is ParticleSystemRenderer) continue;
            if (r is SkinnedMeshRenderer skinned && skinned.sharedMesh != null)
            {
                foreach (var p in SkinnedPoints(skinned)) Add(p);
            }
            else
            {
                var rb = r.bounds;
                Add(rb.min);
                Add(rb.max);
            }
        }
        return b;
    }

    /// <summary>World bounds of the enabled renderers as Unity keeps them (not re-skinned).</summary>
    private static Bounds RendererBounds(GameObject go)
    {
        bool any = false;
        var b = new Bounds(go.transform.position, Vector3.zero);
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r is ParticleSystemRenderer) continue;
            if (!any) { b = r.bounds; any = true; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

    /// <summary>
    /// Where a skinned mesh's vertices are in the world in its current pose, skinned here the way the GPU
    /// does it (each vertex moved by its bones' matrices times their bind poses, by weight). BakeMesh
    /// isn't used: for rigs under a big scale (Niko's x171, the Kung Fu kids' x132) it came out about a
    /// hundred times too small, and the kid was then blown up to fill the whole picture.
    /// </summary>
    private static IEnumerable<Vector3> SkinnedPoints(SkinnedMeshRenderer skinned)
    {
        var mesh = skinned.sharedMesh;
        var vertices = mesh.vertices;
        var weights = mesh.boneWeights;
        var bones = skinned.bones;
        var binds = mesh.bindposes;
        var toWorld = skinned.transform.localToWorldMatrix;
        bool skin = weights.Length == vertices.Length && bones.Length > 0 && binds.Length == bones.Length;
        Matrix4x4[] matrices = null;
        if (skin)
        {
            matrices = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++)
                matrices[i] = bones[i] != null ? bones[i].localToWorldMatrix * binds[i] : toWorld;
        }
        int step = Mathf.Max(1, vertices.Length / 6000); // plenty for a bounding box
        for (int v = 0; v < vertices.Length; v += step)
        {
            var p = vertices[v];
            if (!skin)
            {
                yield return toWorld.MultiplyPoint3x4(p);
                continue;
            }
            var w = weights[v];
            var sum = Vector3.zero;
            float total = 0f;
            void Blend(int bone, float weight)
            {
                if (weight <= 0f || bone < 0 || bone >= matrices.Length) return;
                sum += matrices[bone].MultiplyPoint3x4(p) * weight;
                total += weight;
            }
            Blend(w.boneIndex0, w.weight0);
            Blend(w.boneIndex1, w.weight1);
            Blend(w.boneIndex2, w.weight2);
            Blend(w.boneIndex3, w.weight3);
            yield return total > 0f ? sum / total : toWorld.MultiplyPoint3x4(p);
        }
    }

    private static Camera MakeCamera(Transform rig)
    {
        var go = new GameObject("Store Art Camera") { hideFlags = HideFlags.HideAndDontSave };
        go.transform.SetParent(rig, false); // looks along +Z
        var camera = go.AddComponent<Camera>();
        camera.enabled = false;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.cullingMask = 1 << Layer;
        camera.fieldOfView = FieldOfView;
        camera.nearClipPlane = 0.3f;
        camera.farClipPlane = 100f;
        camera.allowHDR = false; // keeps the clear alpha for the library logo
        camera.allowMSAA = true;
        camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
        return camera;
    }

    private static void MakeLights(Transform rig)
    {
        // The camera looks along +Z: key from the front left and above, fill from the right, rim from behind.
        MakeLight(rig, "Key", Quaternion.Euler(30f, 35f, 0f), 1.25f, Color.white);
        MakeLight(rig, "Fill", Quaternion.Euler(10f, -40f, 0f), 0.45f, new Color(0.85f, 0.9f, 1f));
        MakeLight(rig, "Rim", Quaternion.Euler(25f, 200f, 0f), 0.8f, new Color(1f, 0.95f, 0.85f));
    }

    private static void MakeLight(Transform rig, string name, Quaternion rotation, float intensity, Color color)
    {
        var light = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Light>();
        light.transform.SetParent(rig, false);
        light.transform.rotation = rotation;
        light.type = LightType.Directional;
        light.intensity = intensity;
        light.color = color;
        light.cullingMask = 1 << Layer;
        light.shadows = LightShadows.None;
    }

    private static byte[] Render(Camera camera, RenderTexture rt)
    {
        var previous = RenderTexture.active;
        var image = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
        try
        {
            camera.Render();
            RenderTexture.active = rt;
            image.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            image.Apply();
            return image.EncodeToPNG();
        }
        finally
        {
            RenderTexture.active = previous;
            Object.DestroyImmediate(image);
        }
    }
}
