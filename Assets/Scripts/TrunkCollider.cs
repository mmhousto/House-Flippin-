using UnityEngine;

/// <summary>
/// Gives a tree a trunk-sized collider while it stands, so the player can walk under the canopy
/// and get close enough to flip it, and puts the full-size box back the moment it is flipped
/// (so it tumbles and lands like a whole tree). The reach trigger is left as it is.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class TrunkCollider : MonoBehaviour
{
    [Tooltip("Trunk width as a fraction of the tree's narrowest side.")]
    [Range(0.05f, 1f)] public float widthFraction = 0.2f;

    [Tooltip("Narrowest the trunk collider gets, in local units.")]
    [Min(0.05f)] public float minWidth = 0.35f;

    private BoxCollider box;
    private Vector3 fullCenter, fullSize;
    private bool trunk;

    private void Awake()
    {
        box = GetSolidBox();
        if (box == null) return;
        fullCenter = box.center;
        fullSize = box.size;
        var flippable = GetComponent<Flippable>();
        if (flippable == null || !flippable.flipped) UseTrunk();
    }

    /// <summary>Shrinks the box to a trunk standing at the base of the tree.</summary>
    public void UseTrunk()
    {
        if (box == null) return;
        float width = Mathf.Max(minWidth, Mathf.Min(fullSize.x, fullSize.z) * widthFraction);
        box.size = new Vector3(Mathf.Min(width, fullSize.x), fullSize.y, Mathf.Min(width, fullSize.z));
        box.center = fullCenter;
        trunk = true;
    }

    /// <summary>Puts the full-size box back. Called when the tree is flipped.</summary>
    public void UseFull()
    {
        if (box == null || !trunk) return;
        box.size = fullSize;
        box.center = fullCenter;
        trunk = false;
    }

    private BoxCollider GetSolidBox()
    {
        foreach (var b in GetComponents<BoxCollider>())
            if (!b.isTrigger) return b;
        return null;
    }

    /// <summary>
    /// Adds a trunk collider to every flippable tree that lacks one. Trees from the Simple Poly
    /// builders are named after their models ("Natures_Fir Tree"), so scenes built before this
    /// component existed are fixed when the level loads.
    /// </summary>
    public static int ApplyToTrees()
    {
        int count = 0;
        foreach (var flippable in FindObjectsByType<Flippable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!IsTreeName(flippable.name) || flippable.GetComponent<TrunkCollider>() != null) continue;
            if (flippable.GetComponent<BoxCollider>() == null) continue;
            flippable.gameObject.AddComponent<TrunkCollider>();
            count++;
        }
        return count;
    }

    public static bool IsTreeName(string name) =>
        name != null && name.IndexOf("Tree", System.StringComparison.OrdinalIgnoreCase) >= 0
        && name.IndexOf("Street", System.StringComparison.OrdinalIgnoreCase) < 0;
}
