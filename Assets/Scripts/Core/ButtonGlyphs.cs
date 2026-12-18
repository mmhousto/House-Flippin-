namespace HouseFlippin.Core
{
    /// <summary>The kinds of controller the prompts know how to label.</summary>
    public enum DeviceFamily
    {
        Keyboard,
        Xbox,
        PlayStation,
        Switch,
        GenericGamepad,
    }

    /// <summary>
    /// Button names shown in prompts, per device. Flip is on the shoulder buttons (as in
    /// the GDD) and on the left face button; prompts show the shoulder button.
    /// </summary>
    public static class ButtonGlyphs
    {
        /// <summary>Works out the device family from Unity's device layout name (e.g. "DualSenseGamepadHID").</summary>
        public static DeviceFamily FromLayout(string layout)
        {
            if (string.IsNullOrEmpty(layout)) return DeviceFamily.Keyboard;
            string l = layout.ToLowerInvariant();
            if (l.Contains("keyboard") || l.Contains("mouse")) return DeviceFamily.Keyboard;
            if (l.Contains("dualshock") || l.Contains("dualsense") || l.Contains("playstation")) return DeviceFamily.PlayStation;
            if (l.Contains("xinput") || l.Contains("xbox")) return DeviceFamily.Xbox;
            if (l.Contains("switch") || l.Contains("procontroller") || l.Contains("joycon")) return DeviceFamily.Switch;
            return DeviceFamily.GenericGamepad;
        }

        public static string Flip(DeviceFamily device)
        {
            switch (device)
            {
                case DeviceFamily.Keyboard: return "E";
                case DeviceFamily.Xbox: return "RB";
                case DeviceFamily.PlayStation: return "R1";
                case DeviceFamily.Switch: return "R";
                default: return "R Shoulder";
            }
        }

        public static string Pause(DeviceFamily device)
        {
            switch (device)
            {
                case DeviceFamily.Keyboard: return "Esc";
                case DeviceFamily.Xbox: return "Menu";
                case DeviceFamily.PlayStation: return "Options";
                case DeviceFamily.Switch: return "+";
                default: return "Start";
            }
        }

        /// <summary>"Retry" after time runs out: the top face button.</summary>
        public static string Retry(DeviceFamily device)
        {
            switch (device)
            {
                case DeviceFamily.Keyboard: return "R";
                case DeviceFamily.Xbox: return "Y";
                case DeviceFamily.PlayStation: return "Triangle";
                case DeviceFamily.Switch: return "X";
                default: return "Top button";
            }
        }

        public static string FlipPrompt(DeviceFamily device) => $"Press {Flip(device)} to FLIP!";

        /// <summary>Menu "select": Unity's UI submit is the bottom face button.</summary>
        public static string Confirm(DeviceFamily device)
        {
            switch (device)
            {
                case DeviceFamily.Keyboard: return "Enter";
                case DeviceFamily.Xbox: return "A";
                case DeviceFamily.PlayStation: return "Cross";
                case DeviceFamily.Switch: return "B";
                default: return "Bottom button";
            }
        }

        /// <summary>Menu "back": the right face button.</summary>
        public static string Back(DeviceFamily device)
        {
            switch (device)
            {
                case DeviceFamily.Keyboard: return "Esc";
                case DeviceFamily.Xbox: return "B";
                case DeviceFamily.PlayStation: return "Circle";
                case DeviceFamily.Switch: return "A";
                default: return "Right button";
            }
        }
    }
}
