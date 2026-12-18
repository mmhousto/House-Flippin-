using UnityEngine;

/// <summary>
/// Added to a house when it is launched. Reports hard landings back to FlipJuice
/// for the crash sound, hit-stop and dust, but only during that flip: it switches off
/// after a few impacts, once the house comes to rest, or after a few seconds, so walking
/// into it later (or something else hitting it) doesn't replay the effects.
/// The next flip arms it again.
/// </summary>
public class FlipImpactProbe : MonoBehaviour
{
    private const float MinImpactSpeed = 2f;
    private const float Cooldown = 0.35f;
    private const int MaxImpacts = 3;
    private const float MaxArmedSeconds = 4f;
    private const float RestSpeed = 0.5f;
    private const float RestSeconds = 0.4f;

    private FlipJuice juice;
    private Rigidbody body;
    private float armedAt;
    private float lastImpact;
    private float restingFor;
    private int impacts;
    private float size;

    private bool Armed => juice != null;

    public void Arm(FlipJuice owner)
    {
        juice = owner;
        body = GetComponent<Rigidbody>();
        armedAt = Time.time;
        lastImpact = -10f;
        restingFor = 0f;
        impacts = 0;
        enabled = true;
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

    private void Disarm()
    {
        juice = null;
        enabled = false; // stops Update; collision messages are checked against Armed
    }

    private void Update()
    {
        if (!Armed) { enabled = false; return; }
        if (Time.time - armedAt > MaxArmedSeconds || impacts >= MaxImpacts) { Disarm(); return; }

        // Settled: give it a moment after launch, then switch off once it has stopped moving.
        if (body != null && Time.time - armedAt > 0.75f)
        {
            bool still = body.IsSleeping() || body.linearVelocity.magnitude < RestSpeed;
            restingFor = still ? restingFor + Time.deltaTime : 0f;
            if (restingFor >= RestSeconds) Disarm();
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!Armed || impacts >= MaxImpacts) return;
        if (Time.time - armedAt < 0.25f || Time.time - lastImpact < Cooldown) return;
        if (collision.collider.CompareTag("Player") || collision.collider.GetComponentInParent<CharacterController>() != null) return;
        if (collision.collider.attachedRigidbody != null && collision.collider.attachedRigidbody.mass < 1f) return; // flying props

        float speed = collision.relativeVelocity.magnitude;
        if (speed < MinImpactSpeed) return;

        impacts++;
        lastImpact = Time.time;
        Vector3 point = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
        juice.OnHouseLanded(point, size, Mathf.Clamp01(speed / 15f) / impacts);
        if (impacts >= MaxImpacts) Disarm();
    }
}
