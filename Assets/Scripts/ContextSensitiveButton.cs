using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

public class ContextSensitiveButton : MonoBehaviour
{

    public TextMeshProUGUI promptUGUI;
    public PlayerInput playerInput;

    private string overrideText;

    /// <summary>Shows this text instead of the usual "Press E to FLIP!". Pass null to go back.</summary>
    public void SetOverride(string text)
    {
        overrideText = text;
        if (promptUGUI != null && text != null) promptUGUI.text = text;
    }

    // Start is called before the first frame update
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        UpdatePrompt();
    }

    void UpdatePrompt()
    {
        if (overrideText != null)
        {
            if (promptUGUI.text != overrideText) promptUGUI.text = overrideText;
            return;
        }
        var controlScheme = playerInput.currentControlScheme;
        if (controlScheme == "Gamepad" && promptUGUI.text != "Press X to FLIP!")
        {
            promptUGUI.text = "Press X to FLIP!";
        }
        else if (controlScheme == "KeyboardMouse" && promptUGUI.text != "Press 'E' to FLIP!")
        {
            promptUGUI.text = "Press 'E' to FLIP!";
        }
    }
}
