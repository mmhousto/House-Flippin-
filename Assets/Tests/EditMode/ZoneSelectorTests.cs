using HouseFlippin.Core;
using NUnit.Framework;

namespace HouseFlippin.Core.Tests
{
    public class ZoneSelectorTests
    {
        private static ZoneCandidate[] Zones(params int[] idPriorityPairs)
        {
            var zones = new ZoneCandidate[idPriorityPairs.Length / 2];
            for (int i = 0; i < zones.Length; i++)
                zones[i] = new ZoneCandidate(idPriorityPairs[i * 2], idPriorityPairs[i * 2 + 1]);
            return zones;
        }

        [Test]
        public void PicksHighestPriority()
        {
            var selector = new ZoneSelector();
            Assert.AreEqual(2, selector.Update(Zones(1, 5, 2, 10), 0.016f));
        }

        [Test]
        public void KeepsCurrentRoom_WhileOverlappingAnotherOfSamePriority()
        {
            var selector = new ZoneSelector();
            selector.Update(Zones(1, 10), 0.016f);
            Assert.AreEqual(1, selector.Update(Zones(1, 10, 2, 10), 0.016f), "doorway overlap: stay");
            Assert.AreEqual(2, selector.Update(Zones(2, 10), 0.016f), "fully in the next room: switch");
            Assert.AreEqual(2, selector.Update(Zones(1, 10, 2, 10), 0.016f), "and no flicker back");
        }

        [Test]
        public void HigherPriorityRoom_TakesOverFromHouse()
        {
            var selector = new ZoneSelector();
            selector.Update(Zones(9, 5), 0.016f);
            Assert.AreEqual(3, selector.Update(Zones(9, 5, 3, 10), 0.016f));
        }

        [Test]
        public void LeavingAllZones_WaitsForGracePeriod()
        {
            var selector = new ZoneSelector { ExitGraceSeconds = 0.25f };
            selector.Update(Zones(1, 10), 0.016f);
            Assert.AreEqual(1, selector.Update(Zones(), 0.1f));
            Assert.AreEqual(1, selector.Update(Zones(), 0.1f));
            Assert.AreEqual(ZoneSelector.None, selector.Update(Zones(), 0.1f));
        }

        [Test]
        public void ReenteringDuringGrace_ResetsTheClock()
        {
            var selector = new ZoneSelector { ExitGraceSeconds = 0.25f };
            selector.Update(Zones(1, 10), 0.016f);
            selector.Update(Zones(), 0.2f);
            selector.Update(Zones(1, 10), 0.016f);
            Assert.AreEqual(1, selector.Update(Zones(), 0.2f));
        }

        [Test]
        public void StartsWithNoZone_AndHandlesNull()
        {
            var selector = new ZoneSelector();
            Assert.AreEqual(ZoneSelector.None, selector.Update(null, 0.016f));
            selector.Update(Zones(4, 1), 0.016f);
            selector.Reset();
            Assert.AreEqual(ZoneSelector.None, selector.CurrentId);
        }
    }

    public class MovementFrameTests
    {
        [Test]
        public void FollowsCamera_WhenItTurnsSmoothly()
        {
            var frame = new MovementFrame();
            Assert.AreEqual(0f, frame.Update(0f, 0f, 1f), 0.001f);
            Assert.AreEqual(5f, frame.Update(5f, 0f, 1f), 0.001f);
            Assert.AreEqual(10f, frame.Update(10f, 0f, 1f), 0.001f);
        }

        [Test]
        public void HoldsOldDirection_AfterCameraCut_WhileStickHeld()
        {
            var frame = new MovementFrame();
            frame.Update(0f, 0f, 1f);
            Assert.AreEqual(0f, frame.Update(180f, 0f, 1f), 0.001f, "cut: keep walking the same way");
            Assert.IsTrue(frame.IsHolding);
            Assert.AreEqual(0f, frame.Update(180f, 0.1f, 1f), 0.001f, "small stick change keeps the hold");
        }

        [Test]
        public void ReleasingStick_EndsHold()
        {
            var frame = new MovementFrame();
            frame.Update(0f, 0f, 1f);
            frame.Update(90f, 0f, 1f);
            Assert.AreEqual(90f, frame.Update(90f, 0f, 0f), 0.001f);
            Assert.IsFalse(frame.IsHolding);
            Assert.AreEqual(90f, frame.Update(90f, 0f, 1f), 0.001f);
        }

        [Test]
        public void TurningStickFar_EndsHold()
        {
            var frame = new MovementFrame();
            frame.Update(0f, 0f, 1f);
            frame.Update(120f, 0f, 1f);
            Assert.AreEqual(120f, frame.Update(120f, 1f, 0f), 0.001f, "stick turned 90 degrees");
            Assert.IsFalse(frame.IsHolding);
        }

        [Test]
        public void CutWhileIdle_AppliesImmediately()
        {
            var frame = new MovementFrame();
            frame.Update(0f, 0f, 0f);
            Assert.AreEqual(200f, frame.Update(200f, 0f, 0f), 0.001f);
        }

        [Test]
        public void CutAcrossZeroDegrees_IsMeasuredTheShortWay()
        {
            var frame = new MovementFrame();
            frame.Update(350f, 0f, 1f);
            Assert.AreEqual(10f, frame.Update(10f, 0f, 1f), 0.001f, "a 20 degree turn is not a cut");
        }

        [TestCase(0f, 90f, 90f)]
        [TestCase(350f, 10f, 20f)]
        [TestCase(10f, 350f, -20f)]
        [TestCase(0f, 180f, 180f)]
        [TestCase(0f, 540f, 180f)]
        public void DeltaAngle(float from, float to, float expected)
        {
            Assert.AreEqual(expected, MovementFrame.DeltaAngle(from, to), 0.001f);
        }
    }

    public class EasingTests
    {
        [Test]
        public void CurvesStartAtZeroAndEndAtOne()
        {
            Assert.AreEqual(0f, Easing.OutCubic(0f), 0.0001f);
            Assert.AreEqual(1f, Easing.OutCubic(1f), 0.0001f);
            Assert.AreEqual(0f, Easing.InOutSine(0f), 0.0001f);
            Assert.AreEqual(1f, Easing.InOutSine(1f), 0.0001f);
            Assert.AreEqual(0f, Easing.OutBack(0f), 0.0001f);
            Assert.AreEqual(1f, Easing.OutBack(1f), 0.0001f);
        }

        [Test]
        public void OutBack_Overshoots()
        {
            float max = 0f;
            for (int i = 0; i <= 100; i++) max = System.Math.Max(max, Easing.OutBack(i / 100f));
            Assert.Greater(max, 1.05f);
        }

        [Test]
        public void ClampsInput()
        {
            Assert.AreEqual(1f, Easing.OutCubic(5f), 0.0001f);
            Assert.AreEqual(0f, Easing.OutCubic(-5f), 0.0001f);
        }
    }

    public class ProceduralAudioTests
    {
        private static void AssertAudible(float[] samples, float seconds)
        {
            Assert.AreEqual((int)(seconds * ProceduralAudio.DefaultSampleRate), samples.Length, 2);
            double sum = 0;
            foreach (float s in samples)
            {
                Assert.LessOrEqual(System.Math.Abs(s), 1f);
                sum += s * s;
            }
            Assert.Greater(System.Math.Sqrt(sum / samples.Length), 0.01, "not silent");
        }

        [Test] public void Whoosh() => AssertAudible(ProceduralAudio.Whoosh(), 0.5f);
        [Test] public void Crash() => AssertAudible(ProceduralAudio.Crash(), 0.8f);
        [Test] public void Pop() => AssertAudible(ProceduralAudio.Pop(), 0.35f);
        [Test] public void Tick() => AssertAudible(ProceduralAudio.Tick(), 0.06f);
        [Test] public void Bonk() => AssertAudible(ProceduralAudio.Bonk(), 0.22f);
        [Test] public void Success() => AssertAudible(ProceduralAudio.Success(), 0.11f * 4 + 0.35f);
        [Test] public void Fail() => AssertAudible(ProceduralAudio.Fail(), 0.22f * 2 + 0.3f);

        [Test]
        public void IsDeterministic()
        {
            CollectionAssert.AreEqual(ProceduralAudio.Crash(), ProceduralAudio.Crash());
        }
    }
}
