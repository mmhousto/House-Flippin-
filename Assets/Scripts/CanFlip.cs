using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using StarterAssets;
using UnityEngine.Animations;
using HouseFlippin.Core;

public class CanFlip : MonoBehaviour
{

    public GameManager gameManager;
    public GameObject contextPrompt;
    public bool canFlip = false;
    public AnimationCurve easingCurve;

    private StarterAssetsInputs _inputs;
    private ThirdPersonController _playerController;
    private Animator _anim;
    private Rigidbody _rb;

    private Vector3 newSize;
    private bool isChanging;
    private Vector3 offset;
    private float duration = 1.0f;
    private float elapsedTime = 0.0f;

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
        offset = new Vector3(0.01f, 0.01f, 0.01f);
        flipRadius = FlipRules.StartingFlipRadius(gameManager.level);
        flipForce = FlipRules.StartingFlipForce(gameManager.level);
    }

    private void Update()
    {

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
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Flippable")) return;
        SetPrompt(false);
        canFlip = false;
        var flippable = other.GetComponent<Flippable>();
        if (flippable != null) flippable.EnableDisableLookAt(false);
    }

    private void OnTriggerStay(Collider other)
    {
        if (!other.CompareTag("Flippable") || !_inputs.flip) return;
        var flippable = other.GetComponent<Flippable>();
        var houseBody = other.attachedRigidbody;
        if (flippable == null || houseBody == null) return;

        if (FlipRules.CanFlip(_rb.mass, houseBody.mass, flippable.canFlip))
        {
            _anim.SetTrigger("Flip");
            _inputs.flip = false;
            isChanging = true;
            StartCoroutine(Flip(other.gameObject));

        }
    }

    private void SetPrompt(bool newState)
    {
        contextPrompt.SetActive(newState);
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

        yield return new WaitForSeconds(.5f);
        
        
        rb.isKinematic = false;
        rb.AddExplosionForce(flipForce, flippable.explosionPoint.position, flipRadius);
        flippable.EnableDisableLookAt(false);

        if (firstFlip)
        {

            var growth = GrowthTuning.Default;

            if (isChanging)
            {
                newSize = transform.localScale * growth.ScaleMultiplier;
                isChanging = false;
            }

            elapsedTime += Time.deltaTime;

            float t = Mathf.Clamp01(elapsedTime / duration);
            float easedValue = easingCurve.Evaluate(t);

            while (transform.localScale.x <= (newSize - offset).x)
            {
                transform.localScale = Vector3.Lerp(transform.localScale, newSize, easedValue);
                yield return null;
            }

            _rb.mass *= growth.MassMultiplier;
            flipRadius += growth.FlipRadiusStep;
            flipForce += growth.FlipForceStep;
            _playerController.MoveSpeed += growth.MoveSpeedStep;
            _playerController.SprintSpeed += growth.SprintSpeedStep;
            _playerController.JumpHeight += growth.JumpHeightStep;

            if (house.name == "Shed")
            {
                gameManager.Invoke("NextLevel", 1f);
            }
            bool firstOfItsNumber = HouseProgress.MarkFlipped(flippable.houseNumber, gameManager.housesFlipped);
            if (house.name == "SuburbanHouse" && firstOfItsNumber)
            {
                gameManager.Invoke("NextLevel", 1f);
            }
            if (house.name == "SuburbanHouse")
            {
                gameManager.suburbHouseFlipped++;
            }

        }

        StopAllCoroutines();
        //flippable.Invoke("EnableKinematics", 2f);
        
    }
}
