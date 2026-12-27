using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace HouseFlippin.Core
{
    /// <summary>Every message in online Frenzy. The first byte of each message says which it is.</summary>
    public enum OnlineMessage : byte
    {
        // Player to host
        Hello = 1,
        Ready = 2,
        Flip = 3,
        Pose = 4,
        // Host to players
        Welcome = 20,
        Refused = 21,
        Roster = 22,
        Flipped = 23,
        FlipResult = 24,
        Respawn = 25,
        Poses = 26,
    }

    /// <summary>Why the host turned a player away.</summary>
    public enum RefuseReason : byte
    {
        Full = 1,
        MatchOn = 2,
        OldVersion = 3,
        DifferentTown = 4,
    }

    /// <summary>A player says hello: who they are and which game build and town they have.</summary>
    public struct HelloMsg
    {
        public int Protocol;
        public uint TownChecksum;
        public string Name;
        public string Character;
        /// <summary><see cref="OnlineRules.SecretBytes"/> random bytes: the player's proof of who they are after a host change.</summary>
        public byte[] Secret;
    }

    /// <summary>A flip: which thing, and how (so other screens can throw it the same way).</summary>
    public struct FlipMsg
    {
        public int Thing;
        /// <summary>Who flipped it (filled in by the host when it tells the others).</summary>
        public ulong By;
        public float Force;
        public float FromX, FromY, FromZ;
        /// <summary>-1 or 1: which way it rolls.</summary>
        public sbyte Side;
    }

    public struct FlipResultMsg
    {
        public int Thing;
        public bool Accepted;
        public int Xp;
        public float Multiplier;
    }

    /// <summary>Where a player is and how they move, for the others' screens.</summary>
    public struct PoseMsg
    {
        public ulong Id;
        public float X, Y, Z, Yaw, Scale, Speed;
        /// <summary>Bit 0: on the ground; bit 1: flipping.</summary>
        public byte Flags;
        public int Level;
    }

    /// <summary>The host's word on the match: phase, clock and every player.</summary>
    public struct RosterMsg
    {
        public OnlinePhase Phase;
        public double StartAt, EndAt;
        public List<OnlinePlayer> Players;
    }

    /// <summary>
    /// Writes and reads online Frenzy messages as bytes. Reading is strict: a message from another player
    /// is untrusted, so anything short, too long, out of range or not a number is refused (returns false)
    /// rather than half-read. Strings are length-prefixed UTF-8 with a hard cap and are sanitized.
    /// </summary>
    public static class OnlineProtocol
    {
        /// <summary>No message is bigger than this; anything larger is refused unread.</summary>
        public const int MaxMessageBytes = 1024;
        private const int MaxStringBytes = 64;
        /// <summary>Positions further out than this are nonsense (the town is a few hundred units across).</summary>
        public const float MaxCoordinate = 100000f;

        // ---------- Writing ----------

        private static byte[] Write(OnlineMessage type, Action<BinaryWriter> body)
        {
            using var ms = new MemoryStream(64);
            using (var w = new BinaryWriter(ms, Encoding.UTF8, true))
            {
                w.Write((byte)type);
                body?.Invoke(w);
            }
            return ms.ToArray();
        }

        private static void WriteString(BinaryWriter w, string s)
        {
            var bytes = Encoding.UTF8.GetBytes(s ?? string.Empty);
            int n = Math.Min(bytes.Length, MaxStringBytes);
            w.Write((byte)n);
            w.Write(bytes, 0, n);
        }

        public static byte[] Hello(HelloMsg m) => Write(OnlineMessage.Hello, w =>
        {
            w.Write((ushort)m.Protocol);
            w.Write(m.TownChecksum);
            WriteString(w, PlayerNames.Sanitize(m.Name));
            WriteString(w, PlayerNames.SanitizeCharacterId(m.Character));
            var secret = m.Secret != null && m.Secret.Length == OnlineRules.SecretBytes ? m.Secret : new byte[OnlineRules.SecretBytes];
            w.Write(secret);
        });

        public static byte[] Ready() => Write(OnlineMessage.Ready, null);

        public static byte[] Flip(FlipMsg m, bool fromHost) => Write(fromHost ? OnlineMessage.Flipped : OnlineMessage.Flip, w =>
        {
            w.Write(m.Thing);
            if (fromHost) w.Write(m.By);
            w.Write(m.Force);
            w.Write(m.FromX); w.Write(m.FromY); w.Write(m.FromZ);
            w.Write(m.Side);
        });

        public static byte[] FlipResult(FlipResultMsg m) => Write(OnlineMessage.FlipResult, w =>
        {
            w.Write(m.Thing);
            w.Write(m.Accepted);
            w.Write(m.Xp);
            w.Write(m.Multiplier);
        });

        public static byte[] Respawn(int thing) => Write(OnlineMessage.Respawn, w => w.Write(thing));

        public static byte[] Welcome(ulong yourId) => Write(OnlineMessage.Welcome, w => w.Write(yourId));

        public static byte[] Refused(RefuseReason reason) => Write(OnlineMessage.Refused, w => w.Write((byte)reason));

        public static byte[] Pose(PoseMsg m) => Write(OnlineMessage.Pose, w => WritePose(w, m, false));

        public static byte[] Poses(IReadOnlyList<PoseMsg> poses) => Write(OnlineMessage.Poses, w =>
        {
            int n = Math.Min(poses.Count, OnlineRules.MaxPlayers);
            w.Write((byte)n);
            for (int i = 0; i < n; i++) WritePose(w, poses[i], true);
        });

        private static void WritePose(BinaryWriter w, PoseMsg m, bool withId)
        {
            if (withId) w.Write(m.Id);
            w.Write(m.X); w.Write(m.Y); w.Write(m.Z);
            w.Write(m.Yaw); w.Write(m.Scale); w.Write(m.Speed);
            w.Write(m.Flags);
            w.Write((ushort)OnlinePlayer.Clamp(m.Level, 1, OnlineRules.MaxLevel));
        }

        public static byte[] Roster(OnlinePhase phase, double startAt, double endAt, IReadOnlyList<OnlinePlayer> players) => Write(OnlineMessage.Roster, w =>
        {
            w.Write((byte)phase);
            w.Write(startAt);
            w.Write(endAt);
            int n = Math.Min(players.Count, OnlineRules.MaxPlayers);
            w.Write((byte)n);
            for (int i = 0; i < n; i++)
            {
                var p = players[i];
                w.Write(p.Id);
                WriteString(w, p.Name);
                WriteString(w, p.Character);
                w.Write(p.Score);
                w.Write(p.Flips);
                w.Write((ushort)OnlinePlayer.Clamp(p.Level, 1, OnlineRules.MaxLevel));
                w.Write((byte)((p.Ready ? 1 : 0) | (p.Waiting ? 2 : 0)));
                w.Write((byte)Math.Min(255, p.JoinOrder));
                w.Write(p.Key);
            }
        });

        // ---------- Reading ----------

        /// <summary>The message's type, or false for an empty or oversized message.</summary>
        public static bool TryType(byte[] data, out OnlineMessage type)
        {
            type = 0;
            if (data == null || data.Length == 0 || data.Length > MaxMessageBytes) return false;
            type = (OnlineMessage)data[0];
            return Enum.IsDefined(typeof(OnlineMessage), type);
        }

        private delegate T Reader<T>(BinaryReader r);

        private static bool TryRead<T>(byte[] data, OnlineMessage expected, Reader<T> read, out T value)
        {
            value = default;
            if (!TryType(data, out var type) || type != expected) return false;
            try
            {
                using var ms = new MemoryStream(data, 1, data.Length - 1, false);
                using var r = new BinaryReader(ms, Encoding.UTF8);
                value = read(r);
                return ms.Position == ms.Length; // nothing left over
            }
            catch (Exception e) when (e is EndOfStreamException || e is InvalidDataException || e is ArgumentException || e is DecoderFallbackException)
            {
                value = default;
                return false;
            }
        }

        private static string ReadString(BinaryReader r)
        {
            int n = r.ReadByte();
            if (n > MaxStringBytes) throw new InvalidDataException();
            var bytes = r.ReadBytes(n);
            if (bytes.Length != n) throw new EndOfStreamException();
            return Encoding.UTF8.GetString(bytes);
        }

        private static float Finite(float v, float max)
        {
            if (float.IsNaN(v) || float.IsInfinity(v) || Math.Abs(v) > max) throw new InvalidDataException();
            return v;
        }

        private static double Finite(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v) || Math.Abs(v) > 1e9) throw new InvalidDataException();
            return v;
        }

        public static bool TryReadHello(byte[] data, out HelloMsg m) => TryRead(data, OnlineMessage.Hello, r => new HelloMsg
        {
            Protocol = r.ReadUInt16(),
            TownChecksum = r.ReadUInt32(),
            Name = PlayerNames.Sanitize(ReadString(r)),
            Character = PlayerNames.SanitizeCharacterId(ReadString(r)),
            Secret = ReadExactly(r, OnlineRules.SecretBytes),
        }, out m);

        private static byte[] ReadExactly(BinaryReader r, int n)
        {
            var bytes = r.ReadBytes(n);
            if (bytes.Length != n) throw new EndOfStreamException();
            return bytes;
        }

        public static bool TryReadReady(byte[] data) => TryRead(data, OnlineMessage.Ready, r => true, out _);

        public static bool TryReadFlip(byte[] data, bool fromHost, out FlipMsg m) => TryRead(data, fromHost ? OnlineMessage.Flipped : OnlineMessage.Flip, r =>
        {
            var f = new FlipMsg { Thing = r.ReadInt32() };
            if (fromHost) f.By = r.ReadUInt64();
            // A player's push is at most a few dozen times the starting one (they grow): anything wild is refused.
            f.Force = Finite(r.ReadSingle(), 1000f);
            if (f.Force <= 0f) throw new InvalidDataException();
            f.FromX = Finite(r.ReadSingle(), MaxCoordinate);
            f.FromY = Finite(r.ReadSingle(), MaxCoordinate);
            f.FromZ = Finite(r.ReadSingle(), MaxCoordinate);
            f.Side = r.ReadSByte() < 0 ? (sbyte)-1 : (sbyte)1;
            if (f.Thing < 0) throw new InvalidDataException();
            return f;
        }, out m);

        public static bool TryReadFlipResult(byte[] data, out FlipResultMsg m) => TryRead(data, OnlineMessage.FlipResult, r =>
        {
            var f = new FlipResultMsg { Thing = r.ReadInt32(), Accepted = r.ReadBoolean(), Xp = r.ReadInt32(), Multiplier = Finite(r.ReadSingle(), 100f) };
            if (f.Xp < 0) throw new InvalidDataException();
            return f;
        }, out m);

        public static bool TryReadRespawn(byte[] data, out int thing)
        {
            bool ok = TryRead(data, OnlineMessage.Respawn, r => r.ReadInt32(), out thing);
            return ok && thing >= 0;
        }

        public static bool TryReadWelcome(byte[] data, out ulong id) => TryRead(data, OnlineMessage.Welcome, r => r.ReadUInt64(), out id);

        public static bool TryReadRefused(byte[] data, out RefuseReason reason) => TryRead(data, OnlineMessage.Refused, r => (RefuseReason)r.ReadByte(), out reason);

        public static bool TryReadPose(byte[] data, out PoseMsg m) => TryRead(data, OnlineMessage.Pose, r => ReadPose(r, false), out m);

        public static bool TryReadPoses(byte[] data, out List<PoseMsg> poses) => TryRead(data, OnlineMessage.Poses, r =>
        {
            int n = r.ReadByte();
            if (n > OnlineRules.MaxPlayers) throw new InvalidDataException();
            var list = new List<PoseMsg>(n);
            for (int i = 0; i < n; i++) list.Add(ReadPose(r, true));
            return list;
        }, out poses);

        private static PoseMsg ReadPose(BinaryReader r, bool withId)
        {
            var p = new PoseMsg();
            if (withId) p.Id = r.ReadUInt64();
            p.X = Finite(r.ReadSingle(), MaxCoordinate);
            p.Y = Finite(r.ReadSingle(), MaxCoordinate);
            p.Z = Finite(r.ReadSingle(), MaxCoordinate);
            p.Yaw = Finite(r.ReadSingle(), 100000f);
            p.Scale = Finite(r.ReadSingle(), 1000f);
            if (p.Scale <= 0f) throw new InvalidDataException();
            p.Speed = Math.Max(0f, Finite(r.ReadSingle(), 10000f));
            p.Flags = r.ReadByte();
            p.Level = OnlinePlayer.Clamp(r.ReadUInt16(), 1, OnlineRules.MaxLevel);
            return p;
        }

        public static bool TryReadRoster(byte[] data, out RosterMsg m) => TryRead(data, OnlineMessage.Roster, r =>
        {
            byte phase = r.ReadByte();
            if (phase > (byte)OnlinePhase.Results) throw new InvalidDataException();
            var msg = new RosterMsg { Phase = (OnlinePhase)phase, StartAt = Finite(r.ReadDouble()), EndAt = Finite(r.ReadDouble()) };
            int n = r.ReadByte();
            if (n > OnlineRules.MaxPlayers) throw new InvalidDataException();
            msg.Players = new List<OnlinePlayer>(n);
            for (int i = 0; i < n; i++)
            {
                ulong id = r.ReadUInt64();
                string name = ReadString(r), character = ReadString(r);
                long score = r.ReadInt64();
                int flips = r.ReadInt32();
                int level = r.ReadUInt16();
                byte flags = r.ReadByte();
                if (flags > 3) throw new InvalidDataException();
                int order = r.ReadByte();
                ulong key = r.ReadUInt64();
                msg.Players.Add(OnlinePlayer.FromRoster(id, name, character, score, flips, level, (flags & 1) != 0, order, key, (flags & 2) != 0));
            }
            return msg;
        }, out m);
    }
}
