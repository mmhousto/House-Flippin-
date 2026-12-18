using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using StarterAssets;
using UnityEngine.Animations;
using HouseFlippin.Core;

/// <summary>
/// Lets the player flip Flippable objects they are standing next to, then grow.
/// Level progress is reported to the GameManager; effects go through FlipJuice.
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
        int level = gameManager != null ? gameManager.level : 1;
        flipRadius = FlipRules.StartingFlipRadius(level);
        flipForce = FlipRules.StartingFlipForce(level);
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
        if (!_inputs.flip) return;

        if (FlipRules.CanFlip(_rb.mass, houseBody.mass, flippable.canFlip))
        {
            _anim.SetTrigger("Flip");
            _inputs.flip = false;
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
        bool tooHeavy = other.attachedRigidbody != null && !FlipRules.CanFlip(_rb.mass, other.attachedRigidbody.mass, flippable.canFlip);
        _promptButton.SetOverride(tooHeavy ? "Too heavy!" : null);
    }

    private void SetPrompt(bool newState)
    {
        if (contextPrompt != null) contextPrompt.SetActive(newState);
    }

    private IEnumerator Flip(GameObject house)
    {
        var rb = house.GetComponent<Rigidbody>();
        var flippable = house.GetComponent<Flippable>();
        bool firstFlip = false;
        if (flippable.flipped == false)
        {
            flippable.flipped = true;
            firstFlip = true;
        }

        _juice.OnFlipStarted();
        yield return new WaitForSeconds(windUpSeconds);

        // Dynamic bodies need convex colliders; houses keep exact ones (open doorways) until now.
        EnableConvex.Apply(house.transform);
        rb.isKinematic = false;
        rb.AddExplosionForce(flipForce, flippable.explosionPoint.position, flipRadius);
        flippable.EnableDisableLookAt(false);
        _juice.OnHouseLaunched(house);

        if (!firstFlip) yield break;

        // Progress first, so the timer stops on the flip itself rather than after the growth animation.
        HouseProgress.MarkFlipped(flippable.houseNumber, gameManager.housesFlipped);
        gameManager.RegisterFlip(flippable);

        yield return Grow();
    }

    private IEnumerator Grow()
    {
        // Wait for any earlier growth to finish so sizes compound correctly.
        while (_isGrowing) yield return null;
        _isGrowing = true;

        var growth = GrowthTuning.Default;
        Vector3 from = transform.localScale;
        Vector3 to = from * growth.ScaleMultiplier;
        _juice.OnGrow();

        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, growSeconds))
        {
            transform.localScale = Vector3.LerpUnclamped(from, to, Easing.OutBack(t));
            yield return null;
        }
        transform.localScale = to;

        _rb.mass *= growth.MassMultiplier;
        flipRadius += growth.FlipRadiusStep;
        flipForce += growth.FlipForceStep;
        _playerController.MoveSpeed += growth.MoveSpeedStep;
        _playerController.SprintSpeed += growth.SprintSpeedStep;
        _playerController.JumpHeight += growth.JumpHeightStep;
        _isGrowing = false;
    }
}
