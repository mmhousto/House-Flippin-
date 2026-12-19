using System.Collections;
using UnityEngine;

/// <summary>
/// The sea around the town (built by House Flippin > Build Shore). The edge of the map is a beach
/// that runs down into the water: walk off it and the player splashes in and is put back on dry land
/// at the nearest spot along the shore, rather than walking into an invisible wall. Anything else that
/// lands in the sea (a house flipped off the edge) splashes, sinks and is put away.
///
/// Sits on the trigger boxes under the water around the island; each knows the land to return to.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class WaterEdge : MonoBehaviour
{
    [Tooltip("The land the player is put back on (x, z): the island inside the beach, kept clear of buildings.")]
    public Vector2 landMin;
    public Vector2 landMax;
    [Tooltip("Height of the ground the player is put back on.")]
    public float groundY;
    [Tooltip("Height of the water surface, where splashes start.")]
    public float waterY;

    private static float lastReturn = -10f;
    private static ParticleSystem splash;

    private void Reset()
    {
        GetComponent<BoxCollider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.isTrigger) return;
        var body = other.attachedRigidbody;
        var player = other.CompareTag("Player") ? other.transform
            : body != null && body.CompareTag("Player") ? body.transform : null;
        if (player != null)
        {
            ReturnToShore(player);
            return;
        }
        if (body != null && !body.isKinematic)
            StartCoroutine(Sink(body));
    }

    private void ReturnToShore(Transform player)
    {
        // Several boxes surround the island: only the first one the player falls into acts.
        if (Time.time - lastReturn < 1f) return;
        lastReturn = Time.time;

        Vector3 from = player.position;
        Splash(new Vector3(from.x, waterY, from.z), Mathf.Max(1f, Mathf.Abs(player.lossyScale.y)));

        // The nearest dry land, a little way in from the beach (more for a big player).
        var controller = player.GetComponent<CharacterController>();
        float scale = Mathf.Abs(player.lossyScale.x);
        float inset = controller != null ? controller.radius * scale * 2f + 1f : 2f;
        float x = Mathf.Clamp(from.x, landMin.x + inset, Mathf.Max(landMin.x + inset, landMax.x - inset));
        float z = Mathf.Clamp(from.z, landMin.y + inset, Mathf.Max(landMin.y + inset, landMax.y - inset));
        var target = new Vector3(x, groundY + 0.5f, z);

        if (controller != null) controller.enabled = false;
        player.position = target;
        // Face back toward the town.
        var inland = new Vector3((landMin.x + landMax.x) * 0.5f - x, 0f, (landMin.y + landMax.y) * 0.5f - z);
        if (inland.sqrMagnitude > 0.01f) player.rotation = Quaternion.LookRotation(inland.normalized);
        if (controller != null) controller.enabled = true;

        var gameManager = GameManager.Instance;
        if (gameManager != null && gameManager.Hud != null) gameManager.Hud.ShowHint("Splash! Back to dry land.");
    }

    private IEnumerator Sink(Rigidbody body)
    {
        var bounds = new Bounds(body.worldCenterOfMass, Vector3.one);
        foreach (var c in body.GetComponentsInChildren<Collider>())
            if (!c.isTrigger) bounds.Encapsulate(c.bounds);
        Splash(new Vector3(bounds.center.x, waterY, bounds.center.z), Mathf.Max(1f, bounds.extents.magnitude * 0.5f));
        body.linearDamping = Mathf.Max(body.linearDamping, 4f);
        body.angularDamping = Mathf.Max(body.angularDamping, 4f);
        yield return new WaitForSeconds(3f);
        if (body != null) body.gameObject.SetActive(false); // gone to the bottom of the sea
    }

    private static void Splash(Vector3 at, float size)
    {
        if (splash == null)
        {
            splash = TitleArt.Dust(null, 0, 1f, TitleArt.DustMaterial());
            if (splash == null) return;
            splash.gameObject.name = "Water Splash";
            var main = splash.main;
            main.startColor = new Color(0.85f, 0.95f, 1f, 0.9f);
            main.gravityModifier = 0.6f;
            main.useUnscaledTime = false;
        }
        var shape = splash.shape;
        shape.radius = size * 0.6f;
        var m = splash.main;
        m.startSpeed = new ParticleSystem.MinMaxCurve(size * 1.5f, size * 4f);
        m.startSize = new ParticleSystem.MinMaxCurve(size * 0.25f, size * 0.6f);
        var limit = splash.limitVelocityOverLifetime;
        limit.limit = size * 2f;
        splash.transform.position = at;
        splash.Emit(40);
    }
}
