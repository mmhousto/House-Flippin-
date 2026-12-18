using UnityEngine;

/// <summary>
/// Added to a house when it is launched. Reports hard landings back to FlipJuice
/// for the crash sound, hit-stop and dust. Gives up after a few impacts.
/// </summary>
public class FlipImpactProbe : MonoBehaviour
{
    private const float MinImpactSpeed = 2f;
    private const float Cooldown = 0.35f;
    private const int MaxImpacts = 3;

    private FlipJuice juice;
    private float armedAt;
    private float lastImpact;
    private int impacts;
    private float size;

    public void Arm(FlipJuice owner)
    {
        juice = owner;
        armedAt = Time.time;
        lastImpact = -10f;
        impacts = 0;
        var renderers = GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            size = bounds.extents.magnitude;
        }
        else
        {
            size = 1f;
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (juice == null || impacts >= MaxImpacts) return;
        if (Time.time - armedAt < 0.25f || Time.time - lastImpact < Cooldown) return;
        if (collision.collider.attachedRigidbody != null && collision.collider.attachedRigidbody.mass < 1f) return; // flying props

        float speed = collision.relativeVelocity.magnitude;
        if (speed < MinImpactSpeed) return;

        impacts++;
        lastImpact = Time.time;
        Vector3 point = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
        juice.OnHouseLanded(point, size, Mathf.Clamp01(speed / 15f) / impacts);
    }
}
