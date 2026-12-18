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

    private void Update()
    {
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
        if (_flipAction == null || !_flipAction.IsPressed())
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

    [SerializeField]
    private float flipForce = 500f;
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
        _playerController.MoveSpeed += growth.MoveSpeedStep;
        _playerController.SprintSpeed += growth.SprintSpeedStep;
        _playerController.JumpHeight += growth.JumpHeightStep;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Flippable")) return;
        var flippable = other.GetComponent<Flippable>();
        if (flippable != null && flippable.canFlip)
        {
            SetPrompt(true);
            canFlip = true;
            flippable.EnableDisableLookAt(true);
            UpdatePromptText(other, flippable);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Flippable")) return;
        SetPrompt(false);
        canFlip = false;
        if (_inputs != null) _inputs.flip = false; // a press doesn't carry over to the next thing
        if (_promptButton != null) _promptButton.SetOverride(null);
        var flippable = other.GetComponent<Flippable>();
        if (flippable != null) flippable.EnableDisableLookAt(false);
    }

    private void OnTriggerStay(Collider other)
    {
        if (!other.CompareTag("Flippable")) return;
        var flippable = other.GetComponent<Flippable>();
        var houseBody = other.attachedRigidbody;
        if (flippable == null || houseBody == null) return;
        if (canFlip) UpdatePromptText(other, flippable);
        if (!ConsumeFlipRequest()) return;

        if (flippable.canFlip && !flippable.IsReady)
        {
            // Still settling from the last flip: ignore the press, the prompt shows the countdown.
            _inputs.flip = false;
            return;
        }

        if (FlipRules.CanFlip(_rb.mass, houseBody.mass, flippable.canFlip))
        {
            _inputs.flip = false;
            if (!flippable.TryStartFlip()) return;
            _anim.SetTrigger("Flip");
            StartCoroutine(Flip(other.gameObject));
        }
        else if (flippable.canFlip)
        {
            _inputs.flip = false;
            _juice.OnTooHeavy();
        }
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

        // Dynamic bodies need convex colliders; houses keep exact ones (open doorways) until now.
        EnableConvex.Apply(house.transform);
        rb.isKinematic = false;
        rb.AddExplosionForce(flipForce * flippable.launchScale, flippable.explosionPoint.position, flipRadius);
        flippable.EnableDisableLookAt(false);
        _juice.OnHouseLaunched(house, big);

        int timesBefore = flippable.RecordFlip();
        if (timesBefore == 0 && gameManager != null)
            HouseProgress.MarkFlipped(flippable.houseNumber, gameManager.housesFlipped);
        if (gameManager != null) gameManager.RegisterFlip(flippable, timesBefore);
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
