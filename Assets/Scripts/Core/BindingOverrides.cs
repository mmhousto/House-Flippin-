using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace HouseFlippin.Core
{
    /// <summary>
    /// Checks the control-rebinding file before the Input System reads it, and names bound controls
    /// for prompts. The file is written by InputActionAsset.SaveBindingOverridesAsJson:
    /// {"bindings":[{"action":"Player/Flip","id":"...","path":"&lt;Keyboard&gt;/q","interactions":"","processors":""}]}.
    /// Only plain button paths on the keyboard, mouse or gamepad are accepted, with no interactions or
    /// processors, so an edited file can't inject anything else into the input setup.
    /// </summary>
    public static class BindingOverrides
    {
        public const int MaxLength = 64 * 1024;
        public const int MaxEntries = 64;

        private static readonly Regex ActionName = new Regex(@"^[A-Za-z0-9 _\-]{1,32}/[A-Za-z0-9 _\-]{1,32}$");
        private static readonly Regex Id = new Regex(@"^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$");
        private static readonly Regex ButtonPath = new Regex(@"^<(Keyboard|Mouse|Gamepad)>/[A-Za-z0-9]{1,32}$");

        private static readonly HashSet<string> Keys = new HashSet<string> { "action", "id", "path", "interactions", "processors" };

        /// <summary>True if <paramref name="json"/> is a binding-override file this game would write.</summary>
        public static bool IsSafe(string json)
        {
            if (string.IsNullOrEmpty(json) || json.Length > MaxLength) return false;
            if (!MiniJson.TryParse(json, out var parsed) || !(parsed is Dictionary<string, object> root)) return false;
            if (root.Count != 1 || !root.TryGetValue("bindings", out var list) || !(list is List<object> bindings)) return false;
            if (bindings.Count > MaxEntries) return false;

            foreach (var item in bindings)
            {
                if (!(item is Dictionary<string, object> binding)) return false;
                foreach (var pair in binding)
                    if (!Keys.Contains(pair.Key) || !(pair.Value is string)) return false;
                if (!(binding.TryGetValue("action", out var action) && ActionName.IsMatch((string)action))) return false;
                if (binding.TryGetValue("id", out var id) && !Id.IsMatch((string)id)) return false;
                if (binding.TryGetValue("path", out var path) && ((string)path).Length > 0 && !ButtonPath.IsMatch((string)path)) return false;
                if (binding.TryGetValue("interactions", out var interactions) && ((string)interactions).Length > 0) return false;
                if (binding.TryGetValue("processors", out var processors) && ((string)processors).Length > 0) return false;
            }
            return true;
        }

        /// <summary>True for a control path the rebinding screen may assign.</summary>
        public static bool IsAllowedPath(string path)
        {
            return path != null && ButtonPath.IsMatch(path) && !IsReserved(path);
        }

        /// <summary>Esc and Start open and close menus, so they can't be bound to actions.</summary>
        public static bool IsReserved(string path)
        {
            return path == "<Keyboard>/escape" || path == "<Gamepad>/start";
        }

        /// <summary>A short name for a control path, in the words of the given device, e.g. "RB" or "Left Shift".</summary>
        public static string ControlName(string path, DeviceFamily device)
        {
            if (string.IsNullOrEmpty(path)) return "-";
            int slash = path.IndexOf('/');
            if (slash < 0 || slash == path.Length - 1) return path;
            string layout = path.Substring(0, slash);
            string control = path.Substring(slash + 1);

            if (layout == "<Gamepad>") return GamepadName(control, device);
            if (layout == "<Mouse>")
            {
                switch (control)
                {
                    case "leftButton": return "Left Click";
                    case "rightButton": return "Right Click";
                    case "middleButton": return "Middle Click";
                    case "forwardButton": return "Mouse 5";
                    case "backButton": return "Mouse 4";
                }
            }
            return Words(control);
        }

        private static string GamepadName(string control, DeviceFamily device)
        {
            // Unity names face buttons by position: South is A on Xbox, Cross on PlayStation, B on Switch.
            string[] names;
            switch (device)
            {
                case DeviceFamily.PlayStation: names = new[] { "Cross", "Circle", "Square", "Triangle", "L1", "R1", "L2", "R2", "Share", "Options", "L3", "R3" }; break;
                case DeviceFamily.Switch: names = new[] { "B", "A", "Y", "X", "L", "R", "ZL", "ZR", "-", "+", "L Stick", "R Stick" }; break;
                case DeviceFamily.Xbox:
                case DeviceFamily.Keyboard: names = new[] { "A", "B", "X", "Y", "LB", "RB", "LT", "RT", "View", "Menu", "LS", "RS" }; break;
                default: names = new[] { "Bottom", "Right", "Left", "Top", "L Shoulder", "R Shoulder", "L Trigger", "R Trigger", "Select", "Start", "L Stick", "R Stick" }; break;
            }
            switch (control)
            {
                case "buttonSouth": return names[0];
                case "buttonEast": return names[1];
                case "buttonWest": return names[2];
                case "buttonNorth": return names[3];
                case "leftShoulder": return names[4];
                case "rightShoulder": return names[5];
                case "leftTrigger": return names[6];
                case "rightTrigger": return names[7];
                case "select": return names[8];
                case "start": return names[9];
                case "leftStickPress": return names[10];
                case "rightStickPress": return names[11];
            }
            return Words(control);
        }

        /// <summary>"leftShift" → "Left Shift", "e" → "E", "digit1" → "1".</summary>
        private static string Words(string control)
        {
            if (control.StartsWith("digit") && control.Length == 6) return control.Substring(5);
            if (control.StartsWith("numpad") && control.Length == 7) return "Num " + control.Substring(6);
            var sb = new System.Text.StringBuilder(control.Length + 4);
            for (int i = 0; i < control.Length; i++)
            {
                char c = control[i];
                if (i == 0) sb.Append(char.ToUpperInvariant(c));
                else if (char.IsUpper(c) || (char.IsDigit(c) && !char.IsDigit(control[i - 1]))) sb.Append(' ').Append(c);
                else sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
