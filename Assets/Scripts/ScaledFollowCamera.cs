using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// A stage camera that follows the player and pulls back as the player grows, so a giant
/// player and a mansion both stay in frame. With <see cref="orbit"/> on, the player turns it
/// with the mouse or right stick (the usual third-person camera); otherwise it keeps a fixed direction.
/// Put it on a CinemachineCamera with no Position Control or Rotation Control: Cinemachine
/// then uses this object's transform. The CameraDirector switches it on like any level camera.
/// </summary>
public class ScaledFollowCamera : MonoBehaviour
{
    [Tooltip("Followed object. Found by the Player tag if empty.")]
    public Transform target;

    [Tooltip("Compass direction the camera looks along, in degrees (0 = +Z).")]
    public float yaw;

    [Tooltip("Degrees the camera looks down.")]
    [Range(5f, 80f)] public float pitch = 28f;

    [Tooltip("Distance when the player is tiny.")]
    [Min(0f)] public float minDistance = 6f;

    [Tooltip("Extra distance per meter of player height.")]
    [Min(0f)] public float distancePerHeight = 4.5f;

    [Tooltip("Aim this far up the player, as a fraction of their height.")]
    [Range(0f, 1f)] public float lookHeight = 0.6f;

    [Tooltip("Seconds to catch up with the player. Lower is snappier.")]
    [Min(0f)] public float followSeconds = 0.25f;

    [Tooltip("Seconds to settle at a new distance after the player grows.")]
    [Min(0f)] public float zoomSeconds = 0.8f;

    [Tooltip("Let the player turn the camera with the look input (mouse or right stick).")]
    public bool orbit;

    [Tooltip("Lowest and highest look-down angles while orbiting.")]
    public float minPitch = 8f, maxPitch = 65f;

    [Tooltip("Look speed while orbiting.")]
    [Min(0f)] public float lookSensitivity = 1f;

    private CharacterController controller;
    private StarterAssets.StarterAssetsInputs inputs;
    private PlayerInput playerInput;
    private Vector3 focus;
    private Vector3 focusVelocity;
    private float distance;
    private float distanceVelocity;
    private bool placed;

    private void OnEnable()
    {
        // Jump straight into place when the camera goes live; the brain blends from the last camera.
        placed = false;
        LateUpdate();
    }

    private void LateUpdate()
    {
        if (target == null)
        {
            var found = GameObject.FindGameObjectWithTag("Player");
            if (found == null) return;
            target = found.transform;
            controller = null;
            inputs = null;
        }
        if (controller == null) controller = target.GetComponent<CharacterController>();
        if (orbit) Orbit();

        float height = PlayerHeight();
        Vector3 wantFocus = target.position + Vector3.up * height * lookHeight;
        float wantDistance = minDistance + distancePerHeight * height;

        float dt = Time.unscaledDeltaTime;
        if (!placed)
        {
            focus = wantFocus;
            distance = wantDistance;
            focusVelocity = Vector3.zero;
            distanceVelocity = 0f;
            placed = true;
        }
        else
        {
            focus = Vector3.SmoothDamp(focus, wantFocus, ref focusVelocity, followSeconds, Mathf.Infinity, dt);
            distance = Mathf.SmoothDamp(distance, wantDistance, ref distanceVelocity, zoomSeconds, Mathf.Infinity, dt);
        }

        var rotation = Quaternion.Euler(pitch, yaw, 0f);
        transform.SetPositionAndRotation(focus - rotation * Vector3.forward * distance, rotation);
    }

    /// <summary>Turns the camera with the look input, the same way the Starter Assets camera does.</summary>
    private void Orbit()
    {
        if (inputs == null)
        {
            inputs = target.GetComponent<StarterAssets.StarterAssetsInputs>();
            playerInput = target.GetComponent<PlayerInput>();
        }
        if (inputs == null) return;
        Vector2 look = inputs.look;
        if (look.sqrMagnitude < 0.0001f) return;
        bool mouse = playerInput != null && playerInput.currentControlScheme == "KeyboardMouse";
        float multiplier = (mouse ? 1f : Time.unscaledDeltaTime) * lookSensitivity;
        yaw = Mathf.Repeat(yaw + look.x * multiplier, 360f);
        pitch = Mathf.Clamp(pitch + look.y * multiplier, minPitch, maxPitch);
    }

    private float PlayerHeight()
    {
        float scale = Mathf.Abs(target.lossyScale.y);
        float height = controller != null ? controller.height : 1.8f;
        return Mathf.Max(0.1f, height * scale);
    }
}
