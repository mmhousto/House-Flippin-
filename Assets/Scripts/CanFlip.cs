using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using StarterAssets;
using UnityEngine.Animations;
using HouseFlippin.Core;
using UnityEngine.InputSystem;

/// <summary>
/// Lets the player flip Flippable objects they are standing next to.
/// Every flip is reported to the GameManager, which awards XP; the player grows
/// when they level up (<see cref="LevelUp"/>). Effects go through FlipJuice.
/// </summary>
public class CanFlip : MonoBehaviour
{

    public GameManager gameManager;
    public GameObject contextPrompt;
    public bool canFlip = false;

    [Tooltip("Seconds the growth animation takes.")]
    [SerializeField]
    private float growSeconds = 0.6f;

    [Tooltip("Seconds from pressing flip to the house leaving the ground (the wind-up).")]
    [SerializeField]
    private float windUpSeconds = 0.5f;

    private StarterAssetsInputs _inputs;
    private ThirdPersonController _playerController;
    private Animator _anim;
    private Rigidbody _rb;
    private FlipJuice _juice;
    private ContextSensitiveButton _promptButton;
    private bool _isGrowing;

    /// <summary>How long the flip button must be held with the Hold to flip option on.</summary>
    public const float HoldSeconds = 0.4f;
    private InputAction _flipAction;
    private float _holdTime;
    private bool _holdSpent;

    /// <summary>0 to 1 while the flip button is being held (Hold to flip option).</summary>
    public float HoldProgress => SaveStore.Settings.HoldToFlip && !_holdSpent ? Mathf.Clamp01(_holdTime / HoldSeconds) : 0f;

    // A press only counts for a moment. Without this, a press that wasn't used (out of reach, or on
    // something that can't be flipped) stayed latched and flipped the next thing the player walked into.
    private const float FlipPressLifetime = 0.25f;
    private float _flipPressedAt = -10f;
    private bool _flipWasDown;

    private readonly Collider[] _nearby = new Collider[64];
    private readonly HashSet<Collider> _walkedThrough = new HashSet<Collider>();
    private CharacterController _controller;
    private float _nextWalkCheck;

    private void Update()
    {
        if (Time.time >= _nextWalkCheck)
        {
            _nextWalkCheck = Time.time + 0.2f;
            IgnoreSmallThings();
        }

        if (_inputs != null)
        {
            if (_inputs.flip && !_flipWasDown) _flipPressedAt = Time.unscaledTime;
            if (_inputs.flip && Time.unscaledTime - _flipPressedAt > FlipPressLifetime) _inputs.flip = false;
            _flipWasDown = _inputs.flip;
        }

        if (!SaveStore.Settings.HoldToFlip)
        {
            _holdTime = 0f;
            _holdSpent = false;
            return;
        }
        if (_flipAction == null)
        {
            var playerInput = GetComponent<PlayerInput>();
            _flipAction = playerInput != null && playerInput.actions != null ? playerInput.actions.FindAction("Flip") : null;
        }
        if (!TouchControls.FlipHeld && (_flipAction == null || !_flipAction.IsPressed()))
        {
            // Let go: the next hold can flip again.
            _holdTime = 0f;
            _holdSpent = false;
            return;
        }
        if (!_holdSpent) _holdTime += Time.unscaledDeltaTime;
    }

    /// <summary>True once per flip request: a tap normally, or a long enough hold with Hold to flip on.</summary>
    private bool ConsumeFlipRequest()
    {
        if (!SaveStore.Settings.HoldToFlip) return _inputs.flip && Time.unscaledTime - _flipPressedAt <= FlipPressLifetime;
        _inputs.flip = false; // taps don't count in this mode
        if (_holdSpent || _holdTime < HoldSeconds) return false;
        _holdSpent = true;    // let go before the next one
        return true;
    }

    [Header("Flip motion")]
    [Tooltip("Spin, in radians a second, that tips the object over backwards (away from the player).")]
    [SerializeField]
    private float tumbleSpeed = 4f;

    [Tooltip("Spin, in radians a second, that rolls the object onto its side.")]
    [SerializeField]
    private float rollSpeed = 1.8f;

    [Tooltip("Speed, in meters a second, the object is knocked away from the player.")]
    [SerializeField]
    private float backKick = 2.5f;

    [Header("Getting around when big")]
    [Tooltip("Once the player is at least this tall (meters), things smaller than Walk Through Fraction of their height stop blocking them.")]
    [SerializeField]
    private float walkThroughFromHeight = 3f;

    [Tooltip("Objects smaller than this fraction of the player's height are walked through instead of snagging the player.")]
    [SerializeField]
    [Range(0f, 1f)]
    private float walkThroughFraction = 0.35f;

    [SerializeField]
    private float flipForce = 500f;

    /// <summary>Twists (see <see cref="RunTwists"/>): flip force, and how much each level adds to speed and jump.</summary>
    public static float ForceScale = 1f, SpeedScale = 1f, JumpScale = 1f;
    [SerializeField]
    private float flipRadius = 5f;

    // Start is called before the first frame update
    void Start()
    {
        SetPrompt(false);
        _anim = GetComponent<Animator>();
        _rb = GetComponent<Rigidbody>();
        _inputs = GetComponent<StarterAssetsInputs>();
        _playerController = GetComponent<ThirdPersonController>();
        _juice = GetComponent<FlipJuice>();
        if (_juice == null) _juice = gameObject.AddComponent<FlipJuice>();
        if (contextPrompt != null) _promptButton = contextPrompt.GetComponentInChildren<ContextSensitiveButton>(true);
        if (gameManager == null) gameManager = GameManager.Instance;
        // Size comes only from player levels, which the GameManager hands over (instantly from a checkpoint).
        flipRadius = FlipRules.StartingFlipRadius(1);
        flipForce = FlipRules.StartingFlipForce(1);
        _started = true;
        if (_pendingLevels > 0)
        {
            int levels = _pendingLevels;
            _pendingLevels = 0;
            ApplyLevelsInstant(levels);
        }
    }

    private bool _started;
    private int _pendingLevels;
    /// <summary>The level the player's size matches (growth slows after GrowthTuning.LateGrowthLevel).</summary>
    private int _sizeLevel = 1;

    /// <summary>
    /// Applies whole levels of growth with no animation or sound, as when loading a checkpoint.
    /// Safe to call before Start: the levels are applied once the player is set up.
    /// </summary>
    public void ApplyLevelsInstant(int levels)
    {
        if (levels <= 0) return;
        if (!_started)
        {
            _pendingLevels += levels;
            return;
        }
        var growth = GrowthTuning.Default;
        for (int i = 0; i < levels; i++)
        {
            transform.localScale *= growth.ScaleMultiplierInto(++_sizeLevel);
            ApplyGrowthStats(growth);
        }
    }

    private void ApplyGrowthStats(GrowthTuning growth)
    {
        _rb.mass *= growth.MassMultiplier;
        flipRadius += growth.FlipRadiusStep;
        flipForce += growth.FlipForceStep;
        _playerController.MoveSpeed += growth.MoveSpeedStep * SpeedScale;
        _playerController.SprintSpeed += growth.SprintSpeedStep * SpeedScale;
        _playerController.JumpHeight += growth.JumpHeightStep * JumpScale;
    }

    // ---------- What to flip ----------
    // The player can be inside several flip zones at once: standing in the starting house next to the
    // dollhouse, both triggers overlap. Each used to act on the press in turn, so whichever Unity
    // reported first took it (often the house around the player, too heavy), and the dollhouse never
    // flipped. Now every zone the player is in is tracked and one target is chosen for the prompt and
    // the press: something that can be flipped right now beats something too heavy or cooling down,
    // and among equals the one nearest the player wins.

    private readonly HashSet<Collider> _inRange = new HashSet<Collider>();
    private readonly List<Collider> _stale = new List<Collider>();
    private Collider _target;

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Flippable") && other.GetComponent<Flippable>() != null) _inRange.Add(other);
    }

    private void OnTriggerStay(Collider other)
    {
        // Also catches zones the player was already in when they spawned.
        if (other.CompareTag("Flippable") && other.GetComponent<Flippable>() != null) _inRange.Add(other);
    }

    private void OnTriggerExit(Collider other)
    {
        if (_inRange.Remove(other) && other == _target) SetTarget(null);
    }

    private void LateUpdate()
    {
        SetTarget(ChooseTarget());
        if (_target == null)
        {
            // Nothing in reach: a press doesn't wait for the next thing the player walks into.
            if (_inputs != null && !SaveStore.Settings.HoldToFlip) _inputs.flip = false;
            return;
        }
        var flippable = _target.GetComponent<Flippable>();
        UpdatePromptText(_target, flippable);
        if (_inputs == null || !ConsumeFlipRequest()) return;
        _inputs.flip = false;

        var houseBody = _target.attachedRigidbody;
        if (!flippable.canFlip || houseBody == null) return;
        if (!flippable.IsReady) return; // still settling from the last flip: the prompt shows the countdown

        if (FlipRules.CanFlip(_rb.mass, houseBody.mass, flippable.canFlip))
        {
            if (!flippable.TryStartFlip()) return;
            _anim.SetTrigger("Flip");
            StartCoroutine(Flip(_target.gameObject));
        }
        else
        {
            _juice.OnTooHeavy();
        }
    }

    /// <summary>The zone to act on: ready and light enough first, then unlocked, then nearest.</summary>
    private Collider ChooseTarget()
    {
        Collider best = null;
        int bestRank = int.MaxValue;
        float bestDistance = float.MaxValue;
        Vector3 at = transform.position;
        _stale.Clear();
        foreach (var col in _inRange)
        {
            if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) { _stale.Add(col); continue; }
            var flippable = col.GetComponent<Flippable>();
            if (flippable == null) { _stale.Add(col); continue; }
            var body = col.attachedRigidbody;
            int rank;
            if (!flippable.canFlip) rank = 3;                                   // locked: shows nothing
            else if (body == null || !FlipRules.CanFlip(_rb.mass, body.mass, true)) rank = 2; // too heavy
            else if (!flippable.IsReady) rank = 1;                             // cooling down
            else rank = 0;                                                     // flip it!
            float distance = (col.ClosestPoint(at) - at).sqrMagnitude;
            // Inside a zone, ClosestPoint is the player's own position: fall back to the object's centre,
            // so the small thing beside the player wins over the big house around them.
            if (distance < 0.0001f) distance = ((body != null ? body.worldCenterOfMass : col.bounds.center) - at).sqrMagnitude;
            if (rank < bestRank || (rank == bestRank && distance < bestDistance))
            {
                best = col;
                bestRank = rank;
                bestDistance = distance;
            }
        }
        foreach (var col in _stale) _inRange.Remove(col);
        return bestRank <= 2 ? best : null;
    }

    private void SetTarget(Collider target)
    {
        if (target == _target) return;
        if (_target != null)
        {
            var old = _target.GetComponent<Flippable>();
            if (old != null) old.EnableDisableLookAt(false);
        }
        _target = target;
        canFlip = target != null;
        SetPrompt(canFlip);
        if (_promptButton != null) _promptButton.SetOverride(null);
        if (target != null) target.GetComponent<Flippable>().EnableDisableLookAt(true);
    }

    private void UpdatePromptText(Collider other, Flippable flippable)
    {
        if (_promptButton == null) return;
        var body = other.attachedRigidbody;
        string text = null;
        if (flippable.canFlip && !flippable.IsReady)
        {
            text = "Ready in " + Mathf.CeilToInt(flippable.CooldownRemaining);
        }
        else if (body != null && !FlipRules.CanFlip(_rb.mass, body.mass, flippable.canFlip) && flippable.canFlip)
        {
            int level = gameManager != null ? gameManager.PlayerLevel : 1;
            int needed = FlipScoring.LevelNeeded(_rb.mass, level, body.mass, GrowthTuning.Default.MassMultiplier);
            text = needed == int.MaxValue ? "Too heavy!" : "Too heavy! Reach Lv " + needed;
        }
        _promptButton.SetOverride(text);
    }

    private void SetPrompt(bool newState)
    {
        if (contextPrompt != null) contextPrompt.SetActive(newState);
    }

    private IEnumerator Flip(GameObject house)
    {
        var rb = house.GetComponent<Rigidbody>();
        var flippable = house.GetComponent<Flippable>();

        bool big = flippable.houseNumber >= 0;
        _juice.OnFlipStarted(big);
        yield return new WaitForSeconds(windUpSeconds);

        // Trees stand on a trunk-sized collider; they fly and land as a whole tree.
        var trunk = house.GetComponent<TrunkCollider>();
        if (trunk != null) trunk.UseFull();
        // Dynamic bodies need convex colliders; houses keep exact ones (open doorways) until now.
        EnableConvex.Apply(house.transform);
        // The player's controller is an immovable wall to physics: a flipped object that clipped it stopped dead.
        StartCoroutine(IgnorePlayerWhileFlying(house, rb));
        // Houses used to catch on the yard fences and hang there: they go straight through them instead.
        if (big) IgnoreFences(house);
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.isKinematic = false;
        float force = flipForce * ForceScale * flippable.launchScale;
        rb.AddExplosionForce(force, flippable.explosionPoint.position, flipRadius);
        float side = Tumble(house, rb, transform.position, 0);
        flippable.EnableDisableLookAt(false);
        _juice.OnHouseLaunched(house, big);
        // Online Frenzy: the others see the same push, from here, rolling the same way.
        LastLaunch = new FlipLaunch(transform.position, force / FlipRules.StartingFlipForce(1), side);

        int timesBefore = flippable.RecordFlip();
        if (timesBefore == 0 && gameManager != null)
        {
            HouseProgress.MarkFlipped(flippable.houseNumber, gameManager.housesFlipped);
            Flippable.RefreshLocks();
        }
        if (gameManager != null) gameManager.RegisterFlip(flippable, timesBefore);
    }

    /// <summary>
    /// Knocks the object away from the player and spins it so it goes over backwards and lands on its side,
    /// whatever its mass: the explosion lifts it, this decides how it turns. Big objects turn slower.
    /// </summary>
    /// <param name="from">Where the player who flipped it stands.</param>
    /// <param name="side">-1 or 1 to roll that way, 0 to pick one. Returns the way it rolls.</param>
    private float Tumble(GameObject house, Rigidbody rb, Vector3 from, float side)
    {
        Vector3 away = house.transform.position - from;
        away.y = 0f;
        if (away.sqrMagnitude < 0.0001f) away = transform.forward;
        away.Normalize();

        float size = 1f;
        foreach (var col in house.GetComponents<Collider>())
            if (!col.isTrigger) size = Mathf.Max(size, col.bounds.size.magnitude);
        float slow = 1f / Mathf.Sqrt(size);

        // Spinning about up x away tips the top away from the player; spinning about away rolls it sideways.
        Vector3 backwards = Vector3.Cross(Vector3.up, away);
        if (side == 0f) side = Random.value < 0.5f ? -1f : 1f;
        Vector3 spin = (backwards * tumbleSpeed + away * side * rollSpeed * Random.Range(0.8f, 1.2f)) * Mathf.Clamp(slow * 1.6f, 0.25f, 1f);
        rb.maxAngularVelocity = Mathf.Max(rb.maxAngularVelocity, 20f);
        rb.angularVelocity += spin;
        rb.linearVelocity += away * Mathf.Min(backKick + size * 0.1f, backKick * 2.5f);
        return side;
    }

    /// <summary>How the last flip was launched: where from, how hard (in starting pushes) and which way it rolled.</summary>
    public readonly struct FlipLaunch
    {
        public readonly Vector3 From;
        public readonly float Strength;
        public readonly float Side;
        public FlipLaunch(Vector3 from, float strength, float side) { From = from; Strength = strength; Side = side; }
    }

    public FlipLaunch LastLaunch { get; private set; }

    /// <summary>
    /// Online Frenzy: another player flipped this. It flies on this screen the same way (no wind-up,
    /// no points here: the host scores it for them), and stays out of this player's way while it flies.
    /// </summary>
    public void LaunchRemote(Flippable flippable, Vector3 from, float strength, float side)
    {
        if (flippable == null) return;
        var house = flippable.gameObject;
        var rb = flippable.Body;
        if (rb == null || flippable.explosionPoint == null) return;
        bool big = flippable.houseNumber >= 0;
        var trunk = house.GetComponent<TrunkCollider>();
        if (trunk != null) trunk.UseFull();
        EnableConvex.Apply(house.transform);
        StartCoroutine(IgnorePlayerWhileFlying(house, rb));
        if (big) IgnoreFences(house);
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.isKinematic = false;
        rb.AddExplosionForce(Mathf.Clamp(strength, 0.01f, 1000f) * FlipRules.StartingFlipForce(1), flippable.explosionPoint.position, flipRadius);
        Tumble(house, rb, from, side < 0f ? -1f : 1f);
        flippable.EnableDisableLookAt(false);
        flippable.RecordFlip(); // the same cooldown as on their screen
    }

    /// <summary>
    /// Stops the flipped object hitting the player until it has landed and is clear of them,
    /// so the player can't stop it mid-air or end up stuck inside it.
    /// </summary>
    private IEnumerator IgnorePlayerWhileFlying(GameObject house, Rigidbody rb)
    {
        var houseColliders = Solid(house.GetComponentsInChildren<Collider>());
        var playerColliders = Solid(GetComponentsInChildren<Collider>());
        SetIgnored(houseColliders, playerColliders, true);

        float start = Time.time;
        var wait = new WaitForSeconds(0.25f);
        yield return new WaitForSeconds(1f);
        while (house != null && rb != null && Time.time - start < 6f && rb.linearVelocity.sqrMagnitude > 1f) yield return wait;
        while (house != null && Touching(houseColliders)) yield return wait;
        SetIgnored(houseColliders, playerColliders, false);
    }

    private readonly Collider[] _overlaps = new Collider[32];

    /// <summary>
    /// Once the player is big, small things on the ground (props, fences, kerb clutter) snag the
    /// character controller and can trap it. Anything much smaller than the player stops blocking them.
    /// Size only goes up during a run, so nothing is switched back.
    /// </summary>
    private void IgnoreSmallThings()
    {
        if (_controller == null) _controller = GetComponent<CharacterController>();
        if (_controller == null) return;
        float scale = Mathf.Abs(transform.lossyScale.y);
        float height = _controller.height * scale;
        if (height < walkThroughFromHeight) return;

        float limit = height * walkThroughFraction;
        Vector3 center = transform.TransformPoint(_controller.center);
        float radius = _controller.radius * scale * 1.5f + 0.5f + height * 0.25f;
        int count = Physics.OverlapSphereNonAlloc(center, radius, _nearby, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var col = _nearby[i];
            if (col == null || col == _controller || col is TerrainCollider || _walkedThrough.Contains(col)) continue;
            if (col.transform.IsChildOf(transform)) continue;
            Vector3 size = col.bounds.size;
            // Wide things (the ground, roads, pavements) never qualify, however flat.
            if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) >= limit) continue;
            Physics.IgnoreCollision(_controller, col, true);
            _walkedThrough.Add(col);
        }
    }

    private static readonly Collider[] FenceHits = new Collider[256];

    /// <summary>Lets a flipped house pass through the fences around it for good.</summary>
    private static void IgnoreFences(GameObject house)
    {
        var houseColliders = Solid(house.GetComponentsInChildren<Collider>());
        if (houseColliders.Count == 0) return;
        var bounds = houseColliders[0].bounds;
        foreach (var c in houseColliders) bounds.Encapsulate(c.bounds);
        float radius = bounds.extents.magnitude * 3f + 5f;
        int count = Physics.OverlapSphereNonAlloc(bounds.center, radius, FenceHits, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var col = FenceHits[i];
            if (col == null || col.attachedRigidbody != null || !IsFence(col.transform)) continue;
            foreach (var h in houseColliders)
                if (h != null) Physics.IgnoreCollision(h, col, true);
        }
    }

    /// <summary>
    /// True for fence pieces: a "Props_Fence" model, or something in a "... fence" group (how the
    /// neighborhood builder names them). "Fenced House" groups hold whole houses, so they don't count.
    /// </summary>
    private static bool IsFence(Transform t)
    {
        for (int depth = 0; t != null && depth < 2; depth++, t = t.parent)
        {
            string name = t.name;
            if (name.StartsWith("Props_Fence", System.StringComparison.OrdinalIgnoreCase)) return true;
            if (name.EndsWith("fence", System.StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private static List<Collider> Solid(Collider[] colliders)
    {
        var list = new List<Collider>(colliders.Length);
        foreach (var c in colliders)
            if (c != null && !c.isTrigger) list.Add(c);
        return list;
    }

    private static void SetIgnored(List<Collider> a, List<Collider> b, bool ignore)
    {
        foreach (var x in a)
            foreach (var y in b)
                if (x != null && y != null) Physics.IgnoreCollision(x, y, ignore);
    }

    /// <summary>True while any of these colliders overlaps the player's capsule.</summary>
    private bool Touching(List<Collider> colliders)
    {
        var controller = GetComponent<CharacterController>();
        if (controller == null) return false;
        float scale = Mathf.Abs(transform.lossyScale.y);
        float radius = controller.radius * scale;
        float half = Mathf.Max(0f, controller.height * scale * 0.5f - radius);
        Vector3 center = transform.TransformPoint(controller.center);
        int count = Physics.OverlapCapsuleNonAlloc(center + Vector3.up * half, center - Vector3.up * half, radius,
            _overlaps, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (colliders.Contains(_overlaps[i])) return true;
        return false;
    }

    /// <summary>Grows the player once per level gained. Called by the GameManager on level-up.</summary>
    public void LevelUp(int levels)
    {
        for (int i = 0; i < levels; i++) StartCoroutine(Grow());
    }

    private IEnumerator Grow()
    {
        // Wait for any earlier growth to finish so sizes compound correctly.
        while (_isGrowing) yield return null;
        _isGrowing = true;

        var growth = GrowthTuning.Default;
        Vector3 from = transform.localScale;
        Vector3 to = from * growth.ScaleMultiplierInto(++_sizeLevel);
        _juice.OnGrow();

        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, growSeconds))
        {
            transform.localScale = Vector3.LerpUnclamped(from, to, Easing.OutBack(t));
            yield return null;
        }
        transform.localScale = to;

        ApplyGrowthStats(growth);
        _isGrowing = false;
    }
}
