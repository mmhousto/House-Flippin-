using HouseFlippin.Core;
using NUnit.Framework;

namespace HouseFlippin.Core.Tests
{
    public class BindingOverridesTests
    {
        private const string Id = "e293b82f-4bbf-4d0d-83bb-e7e313dbc156";

        private static string File(string path, string extra = "") =>
            "{\"bindings\":[{\"action\":\"Player/Flip\",\"id\":\"" + Id + "\",\"path\":\"" + path + "\",\"interactions\":\"\",\"processors\":\"\"" + extra + "}]}";

        [TestCase("<Keyboard>/q")]
        [TestCase("<Mouse>/rightButton")]
        [TestCase("<Gamepad>/buttonNorth")]
        [TestCase("")]
        public void AcceptsWhatTheGameWrites(string path)
        {
            Assert.IsTrue(BindingOverrides.IsSafe(File(path)));
            Assert.IsTrue(BindingOverrides.IsSafe("{\"bindings\":[]}"));
        }

        [TestCase("<Keyboard>/q/../x")]
        [TestCase("<Pointer>/delta")]
        [TestCase("*/{Submit}")]
        [TestCase("<Gamepad>/leftStick/x")]
        [TestCase("<HID::Evil>/button1")]
        public void RejectsOtherPaths(string path)
        {
            Assert.IsFalse(BindingOverrides.IsSafe(File(path)));
        }

        [Test]
        public void RejectsAnythingElse()
        {
            Assert.IsFalse(BindingOverrides.IsSafe(null));
            Assert.IsFalse(BindingOverrides.IsSafe(""));
            Assert.IsFalse(BindingOverrides.IsSafe("garbage"));
            Assert.IsFalse(BindingOverrides.IsSafe("[]"));
            Assert.IsFalse(BindingOverrides.IsSafe("{\"bindings\":[],\"more\":1}"));
            Assert.IsFalse(BindingOverrides.IsSafe(File("<Keyboard>/q", ",\"extra\":\"x\"")));
            Assert.IsFalse(BindingOverrides.IsSafe(File("<Keyboard>/q").Replace("\"interactions\":\"\"", "\"interactions\":\"hold\"")));
            Assert.IsFalse(BindingOverrides.IsSafe(File("<Keyboard>/q").Replace("\"processors\":\"\"", "\"processors\":\"scale(factor=9)\"")));
            Assert.IsFalse(BindingOverrides.IsSafe(File("<Keyboard>/q").Replace(Id, "not-a-guid")));
            Assert.IsFalse(BindingOverrides.IsSafe(File("<Keyboard>/q").Replace("Player/Flip", "Flip")));
            Assert.IsFalse(BindingOverrides.IsSafe("{\"bindings\":[1]}"));
            Assert.IsFalse(BindingOverrides.IsSafe("{\"bindings\":[" + new string(' ', BindingOverrides.MaxLength) + "]}"));

            var many = new System.Text.StringBuilder("{\"bindings\":[");
            for (int i = 0; i <= BindingOverrides.MaxEntries; i++)
                many.Append(i == 0 ? "" : ",").Append("{\"action\":\"Player/Flip\",\"path\":\"<Keyboard>/q\"}");
            Assert.IsFalse(BindingOverrides.IsSafe(many.Append("]}").ToString()));
        }

        [Test]
        public void EscapeAndStartStayReservedForMenus()
        {
            Assert.IsFalse(BindingOverrides.IsAllowedPath("<Keyboard>/escape"));
            Assert.IsFalse(BindingOverrides.IsAllowedPath("<Gamepad>/start"));
            Assert.IsFalse(BindingOverrides.IsAllowedPath(null));
            Assert.IsFalse(BindingOverrides.IsAllowedPath("<Pointer>/position"));
            Assert.IsTrue(BindingOverrides.IsAllowedPath("<Keyboard>/f"));
            Assert.IsTrue(BindingOverrides.IsAllowedPath("<Gamepad>/rightShoulder"));
        }

        [TestCase("<Keyboard>/e", DeviceFamily.Keyboard, "E")]
        [TestCase("<Keyboard>/leftShift", DeviceFamily.Keyboard, "Left Shift")]
        [TestCase("<Keyboard>/space", DeviceFamily.Keyboard, "Space")]
        [TestCase("<Keyboard>/digit1", DeviceFamily.Keyboard, "1")]
        [TestCase("<Mouse>/leftButton", DeviceFamily.Keyboard, "Left Click")]
        [TestCase("<Gamepad>/rightShoulder", DeviceFamily.Xbox, "RB")]
        [TestCase("<Gamepad>/rightShoulder", DeviceFamily.PlayStation, "R1")]
        [TestCase("<Gamepad>/rightShoulder", DeviceFamily.Switch, "R")]
        [TestCase("<Gamepad>/rightShoulder", DeviceFamily.GenericGamepad, "R Shoulder")]
        [TestCase("<Gamepad>/buttonSouth", DeviceFamily.PlayStation, "Cross")]
        [TestCase("<Gamepad>/buttonSouth", DeviceFamily.Switch, "B")]
        [TestCase("", DeviceFamily.Xbox, "-")]
        public void ControlNames(string path, DeviceFamily device, string expected)
        {
            Assert.AreEqual(expected, BindingOverrides.ControlName(path, device));
        }

        [Test]
        public void DefaultFlipNameMatchesThePrompt()
        {
            foreach (DeviceFamily family in System.Enum.GetValues(typeof(DeviceFamily)))
            {
                if (family == DeviceFamily.Touch) continue; // the on-screen FLIP button isn't rebound
                string path = family == DeviceFamily.Keyboard ? "<Keyboard>/e" : "<Gamepad>/rightShoulder";
                Assert.AreEqual(ButtonGlyphs.Flip(family), BindingOverrides.ControlName(path, family), family.ToString());
            }
        }

        [Test]
        public void AccessibilitySettingsRoundTripWithSafeDefaults()
        {
            var defaults = SaveCodec.ReadSettings("{}");
            Assert.IsFalse(defaults.HoldToFlip);
            Assert.IsTrue(defaults.ScreenFlashes);
            var back = SaveCodec.ReadSettings(SaveCodec.WriteSettings(new SettingsData { HoldToFlip = true, ScreenFlashes = false }));
            Assert.IsTrue(back.HoldToFlip);
            Assert.IsFalse(back.ScreenFlashes);
            Assert.IsTrue(SaveCodec.ReadSettings("{\"screenFlashes\":\"no\"}").ScreenFlashes, "wrong type keeps the default");
        }

        [Test]
        public void BrightnessRoundTripsAndClamps()
        {
            var back = SaveCodec.ReadSettings(SaveCodec.WriteSettings(new SettingsData { Brightness = 0.4f }));
            Assert.AreEqual(0.4f, back.Brightness, 0.0001f);
            Assert.AreEqual(1f, SaveCodec.ReadSettings("{\"brightness\":7}").Brightness);
            Assert.AreEqual(-1f, SaveCodec.ReadSettings("{\"brightness\":-7}").Brightness);
            Assert.AreEqual(0f, SaveCodec.ReadSettings("{}").Brightness);
        }
    }
}
