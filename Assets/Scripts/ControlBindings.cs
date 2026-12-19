using System;
using HouseFlippin.Core;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Control rebinding: which bindings can be changed, the interactive "press a button" step,
/// and saving the changes to bindings.json. A saved file is checked with
/// <see cref="BindingOverrides.IsSafe"/> before the Input System reads it.
/// </summary>
public static class ControlBindings
{
    public const string KeyboardGroup = "KeyboardMouse";
    public const string GamepadGroup = "Gamepad";

    /// <summary>One rebindable control: an action's binding in one control scheme, found by its default path.</summary>
    public readonly struct Slot
    {
        public readonly string Action;
        public readonly string Label;
        public readonly bool Gamepad;
        public readonly string DefaultPath;

        public Slot(string action, string label, bool gamepad, string defaultPath)
        {
            Action = action;
            Label = label;
            Gamepad = gamepad;
            DefaultPath = defaultPath;
        }
    }

    public static readonly Slot[] Slots =
    {
        new Slot("Flip", "Flip", false, "<Keyboard>/e"),
        new Slot("Flip", "Flip", true, "<Gamepad>/rightShoulder"),
        new Slot("Jump", "Jump", false, "<Keyboard>/space"),
        new Slot("Jump", "Jump", true, "<Gamepad>/buttonSouth"),
        new Slot("Sprint", "Sprint", false, "<Keyboard>/leftShift"),
        new Slot("Sprint", "Sprint", true, "<Gamepad>/leftTrigger"),
    };

    /// <summary>The player's live actions, or null before the player exists.</summary>
    public static InputActionAsset Actions => PlayerInput.all.Count > 0 ? PlayerInput.all[0].actions : null;

    /// <summary>Applies saved rebinds to the player's actions. Call once the player exists.</summary>
    public static void Load()
    {
        var actions = Actions;
        if (actions == null) return;
        string json = SaveStore.ReadBindings();
        if (json == null) return;
        try
        {
            actions.LoadBindingOverridesFromJson(json);
        }
        catch (Exception e)
        {
            Debug.LogWarning("Saved controls could not be applied, using the defaults: " + e.Message);
            actions.RemoveAllBindingOverrides();
        }
    }

    public static void Save()
    {
        var actions = Actions;
        if (actions != null) SaveStore.WriteBindings(actions.SaveBindingOverridesAsJson());
    }

    public static void ResetAll()
    {
        var actions = Actions;
        if (actions == null) return;
        actions.RemoveAllBindingOverrides();
        Save();
    }

    /// <summary>The name of another action in the same control scheme already bound to <paramref name="path"/>, or null.</summary>
    private static string UsedBy(InputAction self, int selfIndex, string path, string group)
    {
        foreach (var other in self.actionMap.actions)
        {
            var bindings = other.bindings;
            for (int i = 0; i < bindings.Count; i++)
            {
                if (other == self && i == selfIndex) continue;
                var binding = bindings[i];
                if (binding.isComposite || binding.groups == null || !binding.groups.Contains(group)) continue;
                if (binding.effectivePath == path) return other.name;
            }
        }
        return null;
    }

    /// <summary>The action and binding index for a slot, or false if the input asset doesn't have it.</summary>
    public static bool TryFind(Slot slot, out InputAction action, out int index)
    {
        index = -1;
        action = Actions?.FindAction(slot.Action);
        if (action == null) return false;
        var bindings = action.bindings;
        for (int i = 0; i < bindings.Count; i++)
        {
            if (bindings[i].path == slot.DefaultPath) { index = i; return true; }
        }
        return false;
    }

    /// <summary>The path a slot is bound to now (the override if there is one).</summary>
    public static string CurrentPath(Slot slot)
    {
        return TryFind(slot, out var action, out int index) ? action.bindings[index].effectivePath : slot.DefaultPath;
    }

    public static string CurrentName(Slot slot, DeviceFamily device)
    {
        if (slot.Gamepad && device == DeviceFamily.Keyboard) device = DeviceFamily.Xbox;
        return BindingOverrides.ControlName(CurrentPath(slot), device);
    }

    /// <summary>The flip button for the device in use, following any rebind.</summary>
    public static string FlipName(DeviceFamily device)
    {
        if (device == DeviceFamily.Touch) return "FLIP";
        bool gamepad = device != DeviceFamily.Keyboard;
        foreach (var slot in Slots)
            if (slot.Action == "Flip" && slot.Gamepad == gamepad) return CurrentName(slot, device);
        return ButtonGlyphs.Flip(device);
    }

    public static string FlipPrompt(DeviceFamily device)
    {
        if (device == DeviceFamily.Touch) return SaveStore.Settings.HoldToFlip ? "Hold FLIP!" : "Tap FLIP!";
        return SaveStore.Settings.HoldToFlip ? $"Hold {FlipName(device)} to FLIP!" : $"Press {FlipName(device)} to FLIP!";
    }

    /// <summary>
    /// Waits for the player to press a button and binds it to the slot. Esc or Start cancels.
    /// <paramref name="done"/> gets null on success or a short message saying why nothing changed.
    /// Returns the running operation (cancel it to stop), or null if the slot can't be rebound.
    /// </summary>
    public static InputActionRebindingExtensions.RebindingOperation Rebind(Slot slot, Action<string> done)
    {
        if (!TryFind(slot, out var action, out int index))
        {
            done?.Invoke("This control can't be changed.");
            return null;
        }

        string previousOverride = action.bindings[index].overridePath;
        bool wasEnabled = action.enabled;
        if (wasEnabled) action.Disable();

        var operation = action.PerformInteractiveRebinding(index)
            .WithExpectedControlType("Button")
            .WithCancelingThrough("<Keyboard>/escape")
            .WithControlsExcluding("<Mouse>/position")
            .WithControlsExcluding("<Mouse>/delta")
            .WithControlsExcluding("<Mouse>/scroll")
            .WithControlsExcluding("<Pointer>")
            .WithControlsExcluding("<Gamepad>/start")
            .WithControlsExcluding("<Gamepad>/dpad")
            .WithControlsExcluding("<Gamepad>/leftStick")
            .WithControlsExcluding("<Gamepad>/rightStick")
            .OnMatchWaitForAnother(0.1f);
        if (slot.Gamepad) operation.WithControlsHavingToMatchPath("<Gamepad>");
        else operation.WithControlsHavingToMatchPath("<Keyboard>").WithControlsHavingToMatchPath("<Mouse>");

        void Finish(InputActionRebindingExtensions.RebindingOperation op, string message)
        {
            op.Dispose();
            if (wasEnabled) action.Enable();
            if (message == null) Save();
            done?.Invoke(message);
        }

        void Revert()
        {
            if (string.IsNullOrEmpty(previousOverride)) action.RemoveBindingOverride(index);
            else action.ApplyBindingOverride(index, previousOverride);
        }

        operation.OnCancel(op => Finish(op, "Cancelled."));
        operation.OnComplete(op =>
        {
            string path = action.bindings[index].effectivePath;
            if (!BindingOverrides.IsAllowedPath(path))
            {
                Revert();
                Finish(op, "That button can't be used. Try another.");
                return;
            }
            string clash = UsedBy(action, index, path, slot.Gamepad ? GamepadGroup : KeyboardGroup);
            if (clash != null)
            {
                Revert();
                Finish(op, $"Already used by {clash}.");
                return;
            }
            Finish(op, null);
        });
        return operation.Start();
    }
}
