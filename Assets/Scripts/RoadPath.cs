using UnityEngine;

/// <summary>
/// Where a street runs, written by the town builder (House Flippin > Build Districts) on each street's
/// "Road" group. The builder reads these back to join the streets up and pave them with the road
/// pieces; nothing uses them in play.
/// </summary>
[DisallowMultipleComponent]
public class RoadPath : MonoBehaviour
{
    [Tooltip("The world axis the street runs along: 0 = x, 2 = z.")]
    public int along;
    [Tooltip("The middle of the street on the other axis.")]
    public float center;
    [Tooltip("Where the street starts and ends along its axis.")]
    public float from, to;
}
