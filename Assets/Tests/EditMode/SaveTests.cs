using System.Collections.Generic;
using HouseFlippin.Core;
using NUnit.Framework;

namespace HouseFlippin.Core.Tests
{
    public class MiniJsonTests
    {
        [Test]
        public void RoundTripsObjectsArraysAndEscapes()
        {
            string json = new MiniJson.Writer().BeginObject()
                .Field("name", "a \"quoted\"\nline\\")
                .Field("n", 1.5)
                .Field("ok", true)
                .BeginArray("list").Item(1).Item(2).Item(false).EndArray()
                .EndObject().ToString();

            Assert.IsTrue(MiniJson.TryParse(json, out var value));
            var obj = (Dictionary<string, object>)value;
            Assert.AreEqual("a \"quoted\"\nline\\", obj["name"]);
            Assert.AreEqual(1.5, obj["n"]);
            Assert.AreEqual(true, obj["ok"]);
            Assert.AreEqual(3, ((List<object>)obj["list"]).Count);
        }

        [TestCase("")]
        [TestCase("{")]
        [TestCase("{\"a\":}")]
        [TestCase("{\"a\":1,}")]
        [TestCase("[1 2]")]
        [TestCase("{\"a\":NaN}")]
        [TestCase("{\"a\":1} trailing")]
        [TestCase("\"unterminated")]
        [TestCase("{\"a\":\"\\x\"}")]
        public void RejectsMalformed(string json)
        {
            Assert.IsFalse(MiniJson.TryParse(json, out var value));
            Assert.IsNull(value);
        }

        [Test]
        public void RejectsTooDeep()
        {
            Assert.IsFalse(MiniJson.TryParse(new string('[', 100) + new string(']', 100), out _));
        }

        [Test]
        public void RejectsTooLong()
        {
            Assert.IsFalse(MiniJson.TryParse("\"" + new string('a', MiniJson.MaxLength + 1) + "\"", out _));
        }

        [Test]
        public void ReadsUnicodeEscapes()
        {
            Assert.IsTrue(MiniJson.TryParse("\"caf\\u00e9\"", out var value));
            Assert.AreEqual("café", value);
        }
    }

    public class SaveCodecTests
    {
        [Test]
        public void RoundTripsASave()
        {
            var save = new SaveData { TotalXp = 12345, TotalFlips = 42, Finished = true };
            save.ReachStage(0, 1, 0, 1f, 2f, 3f);
            save.ReachStage(2, 4, 99, -5f, 0f, 7.5f);
            save.RecordTime(0, 33.5f);

            Assert.IsTrue(SaveCodec.TryRead(SaveCodec.Write(save), out var loaded));
            Assert.AreEqual(2, loaded.HighestStage);
            Assert.AreEqual(4, loaded.PlayerLevel);
            Assert.AreEqual(12345, loaded.TotalXp);
            Assert.AreEqual(42, loaded.TotalFlips);
            Assert.IsTrue(loaded.Finished);
            Assert.AreEqual(33.5f, loaded.BestTime(0), 0.0001f);
            Assert.IsTrue(loaded.IsUnlocked(2));
            Assert.IsFalse(loaded.IsUnlocked(1), "stage 1 was skipped, so it stays locked");
            Assert.AreEqual(99, loaded.Checkpoints[2].Xp);
            Assert.AreEqual(7.5f, loaded.Checkpoints[2].Z, 0.0001f);
        }

        [TestCase(null)]
        [TestCase("not json")]
        [TestCase("[]")]
        [TestCase("{\"version\":999}")]
        [TestCase("{}")]
        public void BadFiles_GiveAFreshSave(string json)
        {
            Assert.IsFalse(SaveCodec.TryRead(json, out var save));
            Assert.IsNotNull(save);
            Assert.IsFalse(save.HasProgress);
        }

        [Test]
        public void EditedValues_AreClamped()
        {
            string json = "{\"version\":2,\"highestStage\":500,\"playerLevel\":-7,\"totalXp\":-1," +
                          "\"bestTimes\":[\"x\",-4,1e30],\"checkpoints\":[{\"reached\":true,\"level\":1e9,\"x\":1e12},7]}";
            Assert.IsTrue(SaveCodec.TryRead(json, out var save));
            Assert.AreEqual(2, save.HighestStage, "clamped to the stages actually in the file");
            Assert.AreEqual(1, save.PlayerLevel);
            Assert.AreEqual(0, save.TotalXp);
            Assert.AreEqual(0f, save.BestTime(0));
            Assert.AreEqual(0f, save.BestTime(1));
            Assert.LessOrEqual(save.BestTime(2), 360000f);
            Assert.AreEqual(999, save.Checkpoints[0].PlayerLevel);
            Assert.AreEqual(100000f, save.Checkpoints[0].X);
            Assert.IsFalse(save.Checkpoints[1].Reached);
        }

        [Test]
        public void TooManyStages_AreCut()
        {
            var sb = new System.Text.StringBuilder("{\"version\":2,\"bestTimes\":[");
            for (int i = 0; i < 500; i++) sb.Append(i == 0 ? "1" : ",1");
            sb.Append("]}");
            Assert.IsTrue(SaveCodec.TryRead(sb.ToString(), out var save));
            Assert.AreEqual(SaveData.MaxStages, save.BestTimes.Length);
        }

        [Test]
        public void RecordTime_KeepsTheBest()
        {
            var save = new SaveData();
            Assert.IsTrue(save.RecordTime(1, 50f));
            Assert.IsFalse(save.RecordTime(1, 60f));
            Assert.IsTrue(save.RecordTime(1, 40f));
            Assert.AreEqual(40f, save.BestTime(1));
            Assert.IsFalse(save.RecordTime(1, 0f));
            Assert.IsFalse(save.RecordTime(-1, 10f));
        }

        [Test]
        public void Settings_RoundTripAndClamp()
        {
            var s = new SettingsData { MasterVolume = 0.3f, ScreenShake = false };
            var back = SaveCodec.ReadSettings(SaveCodec.WriteSettings(s));
            Assert.AreEqual(0.3f, back.MasterVolume, 0.0001f);
            Assert.IsFalse(back.ScreenShake);

            var clamped = SaveCodec.ReadSettings("{\"masterVolume\":5,\"sfxVolume\":-2}");
            Assert.AreEqual(1f, clamped.MasterVolume);
            Assert.AreEqual(0f, clamped.SfxVolume);
            Assert.AreEqual(0.6f, SaveCodec.ReadSettings("garbage").MusicVolume, 0.0001f);
        }
    }

    public class SessionStartTests
    {
        [Test]
        public void Begin_AtLaterLevel_AndClamps()
        {
            var levels = DefaultLevels.Create();
            var session = new GameSession(levels);
            session.Begin(2);
            Assert.AreEqual(2, session.LevelIndex);
            Assert.AreEqual(SessionState.Playing, session.State);

            var late = new GameSession(levels);
            late.Begin(99);
            Assert.AreEqual(levels.Length - 1, late.LevelIndex);
            Assert.AreEqual(SessionState.Finished, late.State, "the last level is the finale");
        }

        [Test]
        public void Progression_Restore_Clamps()
        {
            var p = new PlayerProgression(new LevelCurve(100, 2f, 5));
            p.Restore(3, 9999, 500);
            Assert.AreEqual(3, p.Level);
            Assert.AreEqual(399, p.Xp, "can't restore past the next level");
            Assert.AreEqual(500, p.TotalXp);
            p.Restore(50, 10, -5);
            Assert.AreEqual(5, p.Level);
            Assert.AreEqual(0, p.TotalXp);
        }
    }

    public class ButtonGlyphTests
    {
        [TestCase("Keyboard", DeviceFamily.Keyboard, "E")]
        [TestCase("DualSenseGamepadHID", DeviceFamily.PlayStation, "R1")]
        [TestCase("DualShock4GamepadHID", DeviceFamily.PlayStation, "R1")]
        [TestCase("XInputControllerWindows", DeviceFamily.Xbox, "RB")]
        [TestCase("SwitchProControllerHID", DeviceFamily.Switch, "R")]
        [TestCase("Gamepad", DeviceFamily.GenericGamepad, "R Shoulder")]
        public void FamilyAndFlipButton(string layout, DeviceFamily family, string flip)
        {
            Assert.AreEqual(family, ButtonGlyphs.FromLayout(layout));
            Assert.AreEqual(flip, ButtonGlyphs.Flip(family));
        }

        [Test]
        public void Prompt()
        {
            Assert.AreEqual("Press RB to FLIP!", ButtonGlyphs.FlipPrompt(DeviceFamily.Xbox));
            Assert.AreEqual(DeviceFamily.Keyboard, ButtonGlyphs.FromLayout(null));
            Assert.AreEqual("Cross", ButtonGlyphs.Confirm(DeviceFamily.PlayStation));
            Assert.AreEqual("Esc", ButtonGlyphs.Back(DeviceFamily.Keyboard));
            Assert.AreEqual("Triangle", ButtonGlyphs.Retry(DeviceFamily.PlayStation));
            Assert.AreEqual("+", ButtonGlyphs.Pause(DeviceFamily.Switch));
            // Touch players get on-screen RETRY and MENU buttons on the result cards.
            Assert.AreEqual("RETRY", ButtonGlyphs.Retry(DeviceFamily.Touch));
            Assert.AreEqual("MENU", ButtonGlyphs.Pause(DeviceFamily.Touch));
            Assert.AreEqual("Tap FLIP!", ButtonGlyphs.FlipPrompt(DeviceFamily.Touch));
        }
    
        [Test]
        public void OldSavesDropWhatMovedWhenTheLevelsWereReordered()
        {
            var old = new SaveData { TotalFlips = 321, PlayerLevel = 12, BestTimeAttack = 9000, BestStoryTime = 1500f, Finished = true };
            for (int stage = 0; stage < 10; stage++)
            {
                old.ReachStage(stage, stage + 1, 0, stage, 0f, 0f);
                old.RecordTime(stage, 30f + stage);
            }
            old.MarkHouseFlipped(0);
            old.MarkHouseFlipped(4);
            old.MarkHouseFlipped(14); // the Mansion's number in version 1
            old.AddAchievement("FIRST_FLIP");
            string json = SaveCodec.Write(old).Replace("\"version\":" + SaveData.CurrentVersion, "\"version\":1");

            Assert.IsTrue(SaveCodec.TryRead(json, out var save));
            Assert.AreEqual(SaveData.CurrentVersion, save.Version);
            Assert.AreEqual(SaveData.StableStages, save.Checkpoints.Length, "checkpoints after the first district level are dropped");
            Assert.AreEqual(SaveData.StableStages, save.BestTimes.Length);
            Assert.AreEqual(SaveData.StableStages - 1, save.HighestStage, "Continue starts at the first district level");
            Assert.AreEqual(33f, save.BestTime(3), 0.001f, "the neighborhood's times are kept");
            Assert.IsTrue(save.HasFlippedHouse(0));
            Assert.IsTrue(save.HasFlippedHouse(4));
            Assert.IsFalse(save.HasFlippedHouse(14), "district house numbers changed");
            Assert.IsFalse(save.Finished, "the story has more levels now");
            Assert.AreEqual(0f, save.BestStoryTime);
            Assert.AreEqual(321, save.TotalFlips);
            Assert.AreEqual(12, save.PlayerLevel);
            Assert.AreEqual(9000, save.BestTimeAttack);
            Assert.IsTrue(save.HasAchievement("FIRST_FLIP"));
        }

        [Test]
        public void CurrentSavesAreNotMigrated()
        {
            var now = new SaveData();
            for (int stage = 0; stage < 10; stage++) now.ReachStage(stage, 1, 0, 0f, 0f, 0f);
            now.MarkHouseFlipped(18);
            now.Finished = true;
            Assert.IsTrue(SaveCodec.TryRead(SaveCodec.Write(now), out var save));
            Assert.AreEqual(10, save.Checkpoints.Length);
            Assert.AreEqual(9, save.HighestStage);
            Assert.IsTrue(save.HasFlippedHouse(18));
            Assert.IsTrue(save.Finished);
        }
}
}
