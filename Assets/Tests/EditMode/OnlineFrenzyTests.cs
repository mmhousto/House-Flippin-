using System.Collections.Generic;
using System.Linq;
using HouseFlippin.Core;
using NUnit.Framework;

namespace HouseFlippin.Core.Tests
{
    public class OnlineFrenzyTests
    {
        private static OnlineMatch Playing(out double now, params ulong[] ids)
        {
            var m = new OnlineMatch { ThingCount = 100 };
            foreach (var id in ids) Assert.IsTrue(m.Join(id, "P" + id, "KID"));
            Assert.IsTrue(m.Start(0));
            foreach (var id in ids) m.MarkReady(id);
            m.Tick(1);
            Assert.AreEqual(OnlinePhase.Countdown, m.Phase);
            now = m.StartAt;
            m.Tick(now);
            Assert.AreEqual(OnlinePhase.Playing, m.Phase);
            return m;
        }

        [Test]
        public void OnlineRunsAreFrenzyButNeverRanked()
        {
            var rules = RunRules.OnlineFrenzy();
            Assert.IsTrue(rules.Online);
            Assert.AreEqual(RunMode.Frenzy, rules.Mode);
            Assert.AreEqual(RunRules.FrenzySeconds, rules.Seconds);
            Assert.AreEqual(Twist.None, rules.Twists);
            Assert.IsFalse(rules.Ranked, "online scores don't go on the solo bests or leaderboards");
            Assert.AreEqual("Online Frenzy", rules.Title);
            Assert.IsTrue(RunRules.Frenzy(Twist.None).Ranked);
        }

        [Test]
        public void LobbyTakesFourPlayersAndNoneMidMatch()
        {
            var m = new OnlineMatch();
            for (ulong i = 0; i < OnlineRules.MaxPlayers; i++) Assert.IsTrue(m.Join(i, "P", ""));
            Assert.IsFalse(m.Join(9, "Late", ""), "full");
            Assert.IsFalse(m.Join(0, "Again", ""), "already in");
            m.Leave(3);
            Assert.IsTrue(m.Start(0));
            Assert.IsFalse(m.Join(3, "Back", ""), "no joining once the match is on");
            m.BackToLobby();
            Assert.IsTrue(m.Join(3, "Back", ""));
        }

        [Test]
        public void ClockWaitsForEveryoneOrTheTimeout()
        {
            var m = new OnlineMatch();
            m.Join(0, "Host", "");
            m.Join(1, "Guest", "");
            m.Start(10);
            m.MarkReady(0);
            m.Tick(12);
            Assert.AreEqual(OnlinePhase.Loading, m.Phase, "still waiting for the guest");
            m.Tick(10 + OnlineRules.LoadTimeoutSeconds);
            Assert.AreEqual(OnlinePhase.Countdown, m.Phase, "doesn't wait forever");
            Assert.AreEqual(m.StartAt + RunRules.FrenzySeconds, m.EndAt, 1e-6);
            m.Tick(m.StartAt);
            Assert.AreEqual(OnlinePhase.Playing, m.Phase);
            m.Tick(m.EndAt);
            Assert.AreEqual(OnlinePhase.Playing, m.Phase, "late flips still land");
            m.Tick(m.EndAt + OnlineRules.LateFlipGraceSeconds);
            Assert.AreEqual(OnlinePhase.Results, m.Phase);
        }

        [Test]
        public void HostScoresFlipsLikeFrenzy()
        {
            var m = Playing(out double t, 0, 1);
            var first = m.TryFlip(0, 5, 10f, t + 1);
            Assert.IsTrue(first.Accepted);
            Assert.AreEqual(FlipScoring.XpForFlip(10f, 0, 1f), first.Xp);
            // Someone else flipping the same thing: it's already been flipped, so it's worth less.
            var second = m.TryFlip(1, 5, 10f, t + 2);
            Assert.IsTrue(second.Accepted);
            Assert.AreEqual(1, second.TimesBefore);
            Assert.Less(second.Xp, first.Xp);
            // A chain of flips builds a combo.
            var chained = m.TryFlip(0, 6, 10f, t + 3);
            Assert.AreEqual(1.5f, chained.Multiplier);
            Assert.AreEqual(first.Xp + chained.Xp, m.Get(0).Score);
            Assert.AreEqual(2, m.Get(0).Flips);
            Assert.AreEqual(new ulong[] { 0, 1 }, m.Standings().Select(p => p.Id).ToArray());
        }

        [Test]
        public void HostIgnoresImpossibleFlips()
        {
            var m = Playing(out double t, 0);
            Assert.IsFalse(m.TryFlip(7, 1, 1f, t + 1).Accepted, "not a player");
            Assert.IsFalse(m.TryFlip(0, -1, 1f, t + 1).Accepted, "no such thing");
            Assert.IsFalse(m.TryFlip(0, 100, 1f, t + 1).Accepted, "past the last thing");
            Assert.IsTrue(m.TryFlip(0, 1, 1f, t + 1).Accepted);
            Assert.IsFalse(m.TryFlip(0, 1, 1f, t + 1.1).Accepted, "the same thing again at once");
            // No more than a few flips a second.
            int accepted = 0;
            for (int i = 0; i < 20; i++) if (m.TryFlip(0, 10 + i, 1f, t + 2 + i * 0.01).Accepted) accepted++;
            Assert.AreEqual(OnlineRules.MaxFlipsPerSecond, accepted);
            Assert.IsFalse(m.TryFlip(0, 50, 1f, m.EndAt + 5).Accepted, "after the buzzer");
            Assert.IsTrue(m.TryFlip(0, 51, float.NaN, t + 4).Accepted, "a bad mass is treated as 1, not trusted");
        }

        [Test]
        public void FlippedThingsComeBackAfterTheirLastFlip()
        {
            var m = Playing(out double t, 0, 1);
            m.TryFlip(0, 3, 5f, t + 1);
            m.TryFlip(1, 3, 5f, t + 10); // flipped again: the wait starts over
            m.TryFlip(0, 4, 5f, t + 2);
            CollectionAssert.AreEqual(new[] { 4 }, m.TakeRespawns(t + 2 + RunRules.RespawnSeconds));
            CollectionAssert.IsEmpty(m.TakeRespawns(t + 2 + RunRules.RespawnSeconds), "only once");
            CollectionAssert.AreEqual(new[] { 3 }, m.TakeRespawns(t + 10 + RunRules.RespawnSeconds));
            Assert.AreEqual(0, m.TryFlip(0, 3, 5f, t + 30).TimesBefore, "back home: full XP again");
        }

        [Test]
        public void NewMatchStartsFromZero()
        {
            var m = Playing(out double t, 0);
            m.TryFlip(0, 1, 5f, t + 1);
            m.Tick(m.EndAt + 1);
            Assert.AreEqual(OnlinePhase.Results, m.Phase);
            Assert.IsTrue(m.Start(m.EndAt + 2));
            Assert.AreEqual(0, m.Get(0).Score);
            Assert.AreEqual(OnlinePhase.Loading, m.Phase);
        }

        [Test]
        public void NamesArePlainShortText()
        {
            Assert.AreEqual("Morgan", PlayerNames.Sanitize("  Morgan  "));
            Assert.AreEqual("colorredHacker", PlayerNames.Sanitize("<color=red>Hacker"), "no rich-text tags");
            Assert.AreEqual("Ann Lee", PlayerNames.Sanitize("Ann \n\t  Lee"));
            Assert.AreEqual(PlayerNames.Fallback, PlayerNames.Sanitize("<<<>>>"));
            Assert.AreEqual(PlayerNames.Fallback, PlayerNames.Sanitize(null));
            Assert.AreEqual(OnlineRules.NameMaxLength, PlayerNames.Sanitize(new string('a', 100)).Length);
            Assert.AreEqual("Fox#1234", PlayerNames.Sanitize("Fox#1234"));
            Assert.AreEqual("abc", PlayerNames.Sanitize("a\u200Bb\u0000c"), "no invisible or control characters");
            Assert.AreEqual("KungFu_1b", PlayerNames.SanitizeCharacterId("Kung Fu_1</b>"), "only letters, digits and underscores");
        }

        [Test]
        public void MessagesRoundTrip()
        {
            Assert.IsTrue(OnlineProtocol.TryReadHello(OnlineProtocol.Hello(new HelloMsg { Protocol = 1, TownChecksum = 0xDEADBEEF, Name = "<b>Kid</b>", Character = "TBOT" }), out var hello));
            Assert.AreEqual(1, hello.Protocol);
            Assert.AreEqual(0xDEADBEEF, hello.TownChecksum);
            Assert.AreEqual("bKidb", hello.Name);
            Assert.AreEqual("TBOT", hello.Character);

            var flip = new FlipMsg { Thing = 42, By = 7, Force = 2.5f, FromX = 1, FromY = 2, FromZ = 3, Side = -1 };
            Assert.IsTrue(OnlineProtocol.TryReadFlip(OnlineProtocol.Flip(flip, false), false, out var asked));
            Assert.AreEqual(42, asked.Thing);
            Assert.AreEqual(0UL, asked.By, "players don't say who they are: the host knows");
            Assert.IsTrue(OnlineProtocol.TryReadFlip(OnlineProtocol.Flip(flip, true), true, out var told));
            Assert.AreEqual(7UL, told.By);
            Assert.AreEqual(-1, told.Side);
            Assert.IsFalse(OnlineProtocol.TryReadFlip(OnlineProtocol.Flip(flip, true), false, out _), "wrong direction");

            var players = new List<OnlinePlayer> { OnlinePlayer.FromRoster(3, "Ann", "FOXKID", 1234, 9, 7, true, 0) };
            Assert.IsTrue(OnlineProtocol.TryReadRoster(OnlineProtocol.Roster(OnlinePhase.Playing, 10.5, 130.5, players), out var roster));
            Assert.AreEqual(OnlinePhase.Playing, roster.Phase);
            Assert.AreEqual(130.5, roster.EndAt);
            Assert.AreEqual("Ann", roster.Players[0].Name);
            Assert.AreEqual(1234, roster.Players[0].Score);

            var poses = new List<PoseMsg> { new PoseMsg { Id = 2, X = 1, Y = 2, Z = 3, Yaw = 90, Scale = 4, Speed = 5, Flags = 1, Level = 6 } };
            Assert.IsTrue(OnlineProtocol.TryReadPoses(OnlineProtocol.Poses(poses), out var back));
            Assert.AreEqual(4f, back[0].Scale);
            Assert.AreEqual(6, back[0].Level);
        }

        [Test]
        public void BadMessagesAreRefused()
        {
            Assert.IsFalse(OnlineProtocol.TryType(null, out _));
            Assert.IsFalse(OnlineProtocol.TryType(new byte[0], out _));
            Assert.IsFalse(OnlineProtocol.TryType(new byte[] { 99 }, out _), "unknown type");
            Assert.IsFalse(OnlineProtocol.TryType(new byte[OnlineProtocol.MaxMessageBytes + 1], out _), "too big");

            var good = OnlineProtocol.Flip(new FlipMsg { Thing = 1, Force = 1, Side = 1 }, false);
            var cut = good.Take(good.Length - 2).ToArray();
            Assert.IsFalse(OnlineProtocol.TryReadFlip(cut, false, out _), "cut short");
            var extra = good.Concat(new byte[] { 0 }).ToArray();
            Assert.IsFalse(OnlineProtocol.TryReadFlip(extra, false, out _), "bytes left over");
            Assert.IsFalse(OnlineProtocol.TryReadFlip(OnlineProtocol.Flip(new FlipMsg { Thing = 1, Force = float.NaN }, false), false, out _), "not a number");
            Assert.IsFalse(OnlineProtocol.TryReadFlip(OnlineProtocol.Flip(new FlipMsg { Thing = 1, Force = 1, FromX = 1e9f }, false), false, out _), "far outside the town");
            Assert.IsFalse(OnlineProtocol.TryReadFlip(OnlineProtocol.Flip(new FlipMsg { Thing = -5, Force = 1 }, false), false, out _), "negative thing");
            Assert.IsFalse(OnlineProtocol.TryReadPose(OnlineProtocol.Pose(new PoseMsg { Scale = 0 }), out _), "no size");

            // A roster that claims more players than a match can hold.
            var roster = OnlineProtocol.Roster(OnlinePhase.Lobby, 0, 0, new List<OnlinePlayer>());
            roster[roster.Length - 1] = 200;
            Assert.IsFalse(OnlineProtocol.TryReadRoster(roster, out _));
            // A string longer than allowed.
            var hello = OnlineProtocol.Hello(new HelloMsg { Name = "Kid" });
            hello[7] = 250;
            Assert.IsFalse(OnlineProtocol.TryReadHello(hello, out _));
        }
    }
}
