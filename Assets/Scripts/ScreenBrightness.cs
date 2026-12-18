using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// The Brightness option: a global post-exposure volume made at runtime.
/// GameScene's Main Camera has post-processing on. If a camera has it off, this turns it on
/// while brightness isn't at the default, and back off afterwards.
/// </summary>
public static class ScreenBrightness
{
    /// <summary>Exposure change, in stops, at the ends of the slider.</summary>
    public const float MaxStops = 1f;

    private static Volume volume;
    private static ColorAdjustments adjustments;
    private static UniversalAdditionalCameraData turnedOn;

    /// <summary>
    /// The exposure set in the project's default volume profile (it lifts the image a little under ACES).
    /// This volume replaces post-exposure, so the slider is added on top of that.
    /// </summary>
    private static float BaseExposure()
    {
        var profile = VolumeManager.instance.globalDefaultProfile;
        return profile != null && profile.TryGet<ColorAdjustments>(out var defaults) && defaults.postExposure.overrideState
            ? defaults.postExposure.value
            : 0f;
    }

    /// <param name="brightness">-1 (darker) to +1 (brighter); 0 is the game as authored.</param>
    public static void Apply(float brightness)
    {
        brightness = Mathf.Clamp(brightness, -1f, 1f);
        bool active = Mathf.Abs(brightness) > 0.01f;

        var camera = Camera.main;
        var data = camera != null ? camera.GetUniversalAdditionalCameraData() : null;
        if (data != null)
        {
            // Only switch post-processing off again if this option switched it on.
            if (active && !data.renderPostProcessing)
            {
                data.renderPostProcessing = true;
                turnedOn = data;
            }
            else if (!active && turnedOn == data)
            {
                data.renderPostProcessing = false;
                turnedOn = null;
            }
        }

        if (!active)
        {
            if (volume != null) volume.enabled = false;
            return;
        }

        if (volume == null)
        {
            // Lives in the scene; a scene reload makes a new one.
            var go = new GameObject("Brightness Volume");
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1000f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Brightness (runtime)";
            adjustments = profile.Add<ColorAdjustments>();
            volume.sharedProfile = profile;
        }
        volume.enabled = true;
        adjustments.postExposure.Override(BaseExposure() + brightness * MaxStops);
    }
}
