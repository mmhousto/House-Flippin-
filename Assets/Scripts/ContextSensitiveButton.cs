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
        if (promptUGUI == null) return;
        string text = overrideText ?? HouseFlippin.Core.ButtonGlyphs.FlipPrompt(InputGlyphs.Current);
        if (promptUGUI.text != text) promptUGUI.text = text;
    }
}
