using UnityEngine;
using UnityEngine.Animations;
using HouseFlippin.Core;

/// <summary>
/// Something the player can flip. Houses unlock in order by house number;
/// a house number below 0 marks a street prop (car, bin, bench...) that only
/// needs the player to be heavy enough.
/// </summary>
public class Flippable : MonoBehaviour
{
    /// <summary>House number used for props that are not part of the house chain.</summary>
    public const int PropNumber = -1;

    private LookAtConstraint lookAt;
    private Rigidbody rb;

    public Transform explosionPoint;
    public bool flipped = false;
    public bool canFlip;
    [Tooltip("Position in the unlock chain: 0 first, then 1, 2... Use -1 for street props that only need the player to be big enough.")]
    public int houseNumber;

    [Tooltip("Seconds before this object can be flipped again. Stops players spamming flip on one object.")]
    [Min(0f)]
    public float flipCooldownSeconds = 4f;

    [Tooltip("Multiplies the player's flip force for this object. Big buildings need more than 1 to fly (see BuildingCatalog.LaunchScale).")]
    [Min(0.01f)]
    public float launchScale = 1f;

    private FlipCooldown cooldown;

    /// <summary>How many times it has been flipped. Repeat flips are worth less XP.</summary>
    public int TimesFlipped { get; private set; }

    public Rigidbody Body => rb != null ? rb : rb = GetComponent<Rigidbody>();

    private FlipCooldown Cooldown => cooldown ??= new FlipCooldown(flipCooldownSeconds);

    /// <summary>Space round the building's outline where the player can flip it from, in meters.</summary>
    public const float MinReach = 1.5f, MaxReach = 8f;

    private void Awake()
    {
        FitReach();
    }

    /// <summary>
    /// The flip zone: a box trigger round the whole object (its models and solid colliders) with room to
    /// spare on every side and down to the ground, so it can be flipped from any side. It replaces the old
    /// sphere, which sat round the middle of tall buildings and only reached the ground on some sides.
    /// </summary>
    private void FitReach()
    {
        bool any = false;
        var local = new Bounds();
        void Add(Bounds world)
        {
            var c = world.center;
            var e = world.extents;
            for (int i = 0; i < 8; i++)
            {
                var corner = transform.InverseTransformPoint(c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z));
                if (!any) { local = new Bounds(corner, Vector3.zero); any = true; }
                else local.Encapsulate(corner);
            }
        }
        foreach (var r in GetComponentsInChildren<Renderer>())
            if (r.enabled && !(r is ParticleSystemRenderer)) Add(r.bounds);
        foreach (var c in GetComponentsInChildren<Collider>())
            if (c.enabled && !c.isTrigger) Add(c.bounds);
        if (!any) return;

        foreach (var old in GetComponents<Collider>())
            if (old.isTrigger) old.enabled = false;

        var size = local.size;
        float reach = Mathf.Clamp(Mathf.Max(size.x, size.z) * 0.12f, MinReach, MaxReach);
        var zone = gameObject.AddComponent<BoxCollider>();
        zone.isTrigger = true;
        // Grown on every side, and down past the ground so it never starts above the player's feet.
        zone.center = local.center - new Vector3(0f, reach * 0.5f, 0f);
        zone.size = new Vector3(size.x + reach * 2f, size.y + reach * 2f, size.z + reach * 2f);
    }

    // Start is called before the first frame update
    void Start()
    {
        lookAt = GetComponentInChildren<LookAtConstraint>();
        rb = GetComponent<Rigidbody>();
        // Prefabs can't reference the scene's player, so aim the explosion pivot at it here.
        if (lookAt != null && lookAt.sourceCount == 0)
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
                lookAt.AddSource(new ConstraintSource { sourceTransform = player.transform, weight = 1f });
            lookAt.constraintActive = true;
            lookAt.enabled = false;
        }
        canFlip = houseNumber <= 0;
    }

    private void Update()
    {
        if (canFlip) return;
        var gameManager = GameManager.Instance;
        if (houseNumber <= 0 || (gameManager != null && HouseProgress.IsUnlocked(houseNumber, gameManager.housesFlipped)))
            canFlip = true;
    }

    /// <summary>True when the cooldown from the last flip is over.</summary>
    public bool IsReady => Cooldown.IsReady(Time.time);

    /// <summary>Seconds until it can be flipped again.</summary>
    public float CooldownRemaining => Cooldown.Remaining(Time.time);

    /// <summary>Starts the cooldown. Returns false if it is still cooling down from the last flip.</summary>
    public bool TryStartFlip()
    {
        Cooldown.Seconds = flipCooldownSeconds;
        return Cooldown.TryUse(Time.time);
    }

    /// <summary>Counts a completed launch. Returns how many times it had been flipped before.</summary>
    public int RecordFlip()
    {
        int before = TimesFlipped;
        TimesFlipped++;
        flipped = true;
        return before;
    }

    public void EnableDisableLookAt(bool newState)
    {
        if (lookAt != null) lookAt.enabled = newState;
    }

    public void EnableKinematics()
    {
        //rb.isKinematic = true;
        rb.mass = 50;
    }
}
