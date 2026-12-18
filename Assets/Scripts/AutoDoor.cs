using UnityEngine;

/// <summary>
/// Swings a door open, away from the player, when they walk up to it.
/// Put it on the door slab. The slab's pivot should be on its hinge edge.
/// Stops as soon as the door's Rigidbody stops being kinematic, e.g. once the house is flipped.
/// </summary>
public class AutoDoor : MonoBehaviour
{
    [Tooltip("How far the door swings, in degrees.")]
    public float openAngle = 95f;

    [Tooltip("Opens when the player is within this distance of the middle of the door.")]
    public float openDistance = 1.4f;

    [Tooltip("Seconds to swing fully open.")]
    public float swingSeconds = 0.35f;

    [Tooltip("Close again once the player walks away.")]
    public bool closeWhenAway = false;

    private Quaternion closedLocalRotation;
    private Vector3 localDoorCenter;
    private Rigidbody body;
    private Transform player;
    private float angle;
    private float targetAngle;

    private void Start()
    {
        closedLocalRotation = transform.localRotation;
        body = GetComponent<Rigidbody>();

        var renderers = GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            localDoorCenter = transform.InverseTransformPoint(bounds.center);
        }
    }

    private void Update()
    {
        if (body != null && !body.isKinematic)
        {
            enabled = false;
            return;
        }

        if (player == null)
        {
            var found = GameObject.FindGameObjectWithTag("Player");
            if (found == null) return;
            player = found.transform;
        }

        Vector3 doorCenter = transform.TransformPoint(localDoorCenter);
        Vector3 toPlayer = player.position - doorCenter;
        toPlayer.y = 0f;
        float distance = toPlayer.magnitude;

        if (targetAngle == 0f && distance < openDistance)
        {
            // Swing away from the player. Measured against the closed door's facing.
            Vector3 closedForward = (transform.parent != null ? transform.parent.rotation : Quaternion.identity) * closedLocalRotation * Vector3.forward;
            float side = Mathf.Sign(Vector3.Dot(toPlayer, closedForward));
            targetAngle = -side * openAngle;
        }
        else if (closeWhenAway && targetAngle != 0f && distance > openDistance * 1.5f)
        {
            targetAngle = 0f;
        }

        if (Mathf.Approximately(angle, targetAngle)) return;

        float speed = openAngle / Mathf.Max(0.01f, swingSeconds);
        angle = Mathf.MoveTowards(angle, targetAngle, speed * Time.deltaTime);
        Quaternion local = closedLocalRotation * Quaternion.AngleAxis(angle, Vector3.up);

        if (body != null && transform.parent != null)
            body.MoveRotation(transform.parent.rotation * local);
        else
            transform.localRotation = local;
    }
}
