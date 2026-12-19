using HouseFlippin.Core;
using UnityEngine.InputSystem;

/// <summary>Which kind of device the player is using right now, for button prompts.</summary>
public static class InputGlyphs
{
    public static DeviceFamily Current
    {
        get
        {
            // A touch screen counts while it is the last thing touched (a phone, or a tablet with a pad paired).
            if (TouchControls.LastInputWasTouch) return DeviceFamily.Touch;
            // PlayerInput switches to whichever device was used last.
            if (PlayerInput.all.Count > 0)
            {
                var devices = PlayerInput.all[0].devices;
                for (int i = 0; i < devices.Count; i++)
                    if (devices[i] is Gamepad || devices[i] is Keyboard) return ButtonGlyphs.FromLayout(devices[i].layout);
            }
            return Gamepad.current != null && Keyboard.current == null
                ? ButtonGlyphs.FromLayout(Gamepad.current.layout)
                : DeviceFamily.Keyboard;
        }
    }
}
