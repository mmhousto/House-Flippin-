using UnityEngine;

/// <summary>
/// Makes every MeshCollider under this object convex, which Unity needs before a
/// Rigidbody can stop being kinematic.
///
/// On a Flippable house this waits until the flip (CanFlip calls <see cref="Apply"/>):
/// a convex hull fills in doorways, so converting early would wall off the rooms.
/// Kinematic bodies are fine with the original, exact colliders.
/// </summary>
public class EnableConvex : MonoBehaviour
{
    private void Awake()
    {
        if (GetComponent<Flippable>() != null) return; // converted at launch instead
        Apply(transform);
    }

    /// <summary>Makes all mesh colliders under <paramref name="root"/> (inactive ones too) convex.</summary>
    public static void Apply(Transform root)
    {
        foreach (var meshCollider in root.GetComponentsInChildren<MeshCollider>(true))
        {
            if (!meshCollider.convex) meshCollider.convex = true;
        }
    }
}
