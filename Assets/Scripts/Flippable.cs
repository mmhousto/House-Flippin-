using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using HouseFlippin.Core;

public class Flippable : MonoBehaviour
{

    private LookAtConstraint lookAt;
    private Rigidbody rb;

    public Transform explosionPoint;
    public bool flipped = false;
    public bool canFlip;
    public int houseNumber;

    // Start is called before the first frame update
    void Start()
    {
        lookAt = GetComponentInChildren<LookAtConstraint>();
        rb = GetComponent<Rigidbody>();
        canFlip = houseNumber == 0;
    }

    private void Update()
    {
        if (canFlip) return;
        var gameManager = GameManager.Instance;
        if (houseNumber == 0 || (gameManager != null && HouseProgress.IsUnlocked(houseNumber, gameManager.housesFlipped)))
            canFlip = true;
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
