using System.Collections.Generic;
using HouseFlippin.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Gives every flippable thing in the town a number that is the same on every player's screen: its
/// place in the scene's hierarchy order (every player loads the same scene). Messages say "thing 42",
/// never a name or a position. A fingerprint of the list lets the host turn away a different build.
/// </summary>
public static class OnlineTown
{
    private static readonly List<Flippable> things = new List<Flippable>();
    private static readonly Dictionary<Flippable, int> index = new Dictionary<Flippable, int>();
    private static uint checksum;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        things.Clear();
        index.Clear();
        checksum = 0;
    }

    /// <summary>Numbers the town's things (call once the scene has loaded) and hands the town to <see cref="OnlineFrenzy"/>.</summary>
    public static void Build()
    {
        things.Clear();
        index.Clear();
        uint hash = 2166136261u; // FNV-1a over each thing's name and house number
        var scene = SceneManager.GetActiveScene();
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var f in root.GetComponentsInChildren<Flippable>(true))
            {
                index[f] = things.Count;
                things.Add(f);
                foreach (char c in f.name) hash = (hash ^ c) * 16777619u;
                hash = (hash ^ (uint)f.houseNumber) * 16777619u;
            }
        }
        hash = (hash ^ (uint)things.Count) * 16777619u;
        checksum = hash == 0 ? 1u : hash;
        OnlineFrenzy.TownCount = () => things.Count;
        OnlineFrenzy.TownChecksum = () => checksum;
        OnlineFrenzy.TownMass = i =>
        {
            var f = Get(i);
            var body = f != null ? f.Body : null;
            return body != null ? body.mass : 1f;
        };
    }

    public static int Count => things.Count;

    public static Flippable Get(int i) => i >= 0 && i < things.Count ? things[i] : null;

    /// <summary>The thing's number, or -1.</summary>
    public static int IndexOf(Flippable f) => f != null && index.TryGetValue(f, out int i) ? i : -1;
}
