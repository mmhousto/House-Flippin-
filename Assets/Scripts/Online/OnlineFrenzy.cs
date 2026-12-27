using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using HouseFlippin.Core;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

/// <summary>
/// Online Frenzy: up to four players in one town, racing for the most points in two minutes.
///
/// Unity Multiplayer Services finds and connects the match (Quick Match, Host with a code, Join with a
/// code) over Relay, so nobody opens ports. Netcode for GameObjects carries the game's messages. One player
/// hosts and decides everything (who's in, the clock, every flip's score, when flipped things come back);
/// the others send requests and show what the host says. Each screen runs the town's physics itself:
/// a flip is sent as "who flipped what, and how", not as moving buildings. See docs/NETWORKING.md.
///
/// Players can join at any time, mid-match included. If the host leaves, the session picks another
/// player to host (host migration) and the match carries on: scores, clock and the town come with it.
///
/// Lives across scene reloads (the game reloads its one scene between the menus and play).
/// </summary>
public sealed class OnlineFrenzy : MonoBehaviour
{
    public enum State { Offline, Connecting, Connected }

    private const string Channel = "HF.Frenzy";
    private const string SessionType = "houseflippin-frenzy";
    /// <summary>Session property quick match filters on, so players only meet the same build.</summary>
    private const string VersionKey = "v";
    /// <summary>Seconds a new connection has to say hello before the host drops it.</summary>
    private const float HelloTimeout = 10f;
    /// <summary>Marks a disconnect reason the host gave on purpose (a refusal), as opposed to the host going away.</summary>
    private const string KickTag = "HF:";
    /// <summary>Flips made while switching host, sent to the new host once there is one.</summary>
    private const int MaxPendingFlips = 6;

    public static OnlineFrenzy Instance { get; private set; }

    /// <summary>True while in a match (lobby or playing), including while switching host.</summary>
    public static bool IsOnline => Instance != null && Instance.Status == State.Connected;

    public State Status { get; private set; } = State.Offline;
    /// <summary>The host left and the session is handing the match to another player.</summary>
    public bool Migrating { get; private set; }
    /// <summary>What went wrong last (shown on the Online screen), or null.</summary>
    public string LastError { get; private set; }
    /// <summary>The join code friends type in (Host Game matches; anyone hosting it shows it).</summary>
    public string JoinCode { get; private set; }
    public bool IsHost => net != null && net.IsHost && !Migrating;
    public ulong LocalId => net != null ? net.LocalClientId : 0;
    /// <summary>This player's key: who they are across a host change (see <see cref="PlayerKeys"/>).</summary>
    public ulong MyKey { get; private set; }
    /// <summary>The network clock, shared with the host (seconds). Falls back to this machine's clock while switching host.</summary>
    public double Now => Listening ? net.ServerTime.Time : Time.realtimeSinceStartupAsDouble;

    /// <summary>The host's latest word on the match: phase, clock and players (best first).</summary>
    public OnlinePhase Phase { get; private set; } = OnlinePhase.Lobby;
    public double StartAt { get; private set; }
    public double EndAt { get; private set; }
    public IReadOnlyList<OnlinePlayer> Players => players;

    /// <summary>The roster or phase changed, or a host change started or ended.</summary>
    public event Action Changed;
    /// <summary>Another player flipped something.</summary>
    public event Action<FlipMsg> RemoteFlip;
    /// <summary>The host scored (or refused) one of this player's flips.</summary>
    public event Action<FlipResultMsg> FlipScored;
    /// <summary>A flipped thing goes back where it stood.</summary>
    public event Action<int> Respawned;
    /// <summary>Where everyone is (about ten times a second).</summary>
    public event Action<List<PoseMsg>> PosesReceived;

    /// <summary>The town as this screen has it: how many flippable things, a fingerprint, and each one's mass (host scoring).</summary>
    public static Func<int> TownCount;
    public static Func<uint> TownChecksum;
    public static Func<int, float> TownMass;

    private NetworkManager net;
    private ISession session;
    private readonly List<OnlinePlayer> players = new List<OnlinePlayer>();
    private bool helloSent;
    private bool leaving;
    private byte[] secret;
    private bool localReady;
    private MigrationData migration;
    private float migratingSince;
    private readonly List<FlipMsg> pendingFlips = new List<FlipMsg>();
    private bool wasListening;
    private double lastNow;
    private double lastRealtime;
    /// <summary>Messages that reached this player as the new host before it finished taking over (replayed then).</summary>
    private readonly List<(ulong sender, byte[] data)> heldForNewHost = new List<(ulong, byte[])>();
    private const int MaxHeld = 32;

    // Host only
    private OnlineMatch match;
    private readonly Dictionary<ulong, float> waitingForHello = new Dictionary<ulong, float>();
    private readonly Dictionary<ulong, PoseMsg> poses = new Dictionary<ulong, PoseMsg>();
    private float nextPoses;

    private bool Listening => net != null && net.IsListening && (net.IsHost || net.IsConnectedClient);

    public static OnlineFrenzy GetOrCreate()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("Online Frenzy");
        DontDestroyOnLoad(go);
        return go.AddComponent<OnlineFrenzy>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        TownCount = null;
        TownChecksum = null;
        TownMass = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        migration = new MigrationData(this);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ---------- Joining ----------

    /// <summary>Joins any open match of this version (lobby or mid-match), or opens a new public one if there isn't one.</summary>
    public Task QuickMatch() => Connect(async () =>
    {
        var quick = new QuickJoinOptions { CreateSession = true };
        quick.Filters.Add(new FilterOption(FilterField.StringIndex1, VersionTag, FilterOperation.Equal));
        return await MultiplayerService.Instance.MatchmakeSessionAsync(quick, NewSessionOptions(false));
    });

    /// <summary>Opens a private match that friends join with its code.</summary>
    public Task Host() => Connect(async () => await MultiplayerService.Instance.CreateSessionAsync(NewSessionOptions(true)));

    /// <summary>Joins a friend's match by its code, whether it has started or not.</summary>
    public Task Join(string code)
    {
        code = CleanCode(code);
        if (code == null)
        {
            Fail("That code doesn't look right. Codes are letters and numbers, like ABC123.");
            return Task.CompletedTask;
        }
        return Connect(async () => await MultiplayerService.Instance.JoinSessionByCodeAsync(code, WithMigration(new JoinSessionOptions())));
    }

    /// <summary>A join code as typed: trimmed, upper case, letters and digits only, 4 to 12 long; null if it can't be one.</summary>
    public static string CleanCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        var sb = new System.Text.StringBuilder(code.Length);
        foreach (char c in code.Trim().ToUpperInvariant())
        {
            if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')) sb.Append(c);
            else if (c != ' ' && c != '-') return null;
        }
        return sb.Length >= 4 && sb.Length <= 12 ? sb.ToString() : null;
    }

    private static string VersionTag => $"{Application.version}/{OnlineRules.ProtocolVersion}";

    private SessionOptions NewSessionOptions(bool isPrivate)
    {
        var options = new SessionOptions
        {
            Type = SessionType,
            MaxPlayers = OnlineRules.MaxPlayers,
            IsPrivate = isPrivate,
        };
        options.SessionProperties[VersionKey] = new SessionProperty(VersionTag, VisibilityPropertyOptions.Public, PropertyIndex.String1);
        return WithMigration(options.WithRelayNetwork());
    }

    /// <summary>Every player can take over as host: each one carries the handler that saves and restores the match.</summary>
    private T WithMigration<T>(T options) where T : BaseSessionOptions =>
        options.WithHostMigration(migration, TimeSpan.FromSeconds(OnlineRules.MigrationUploadSeconds), TimeSpan.FromSeconds(3));

    private async Task Connect(Func<Task<ISession>> open)
    {
        if (Status != State.Offline) return;
        Status = State.Connecting;
        LastError = null;
        leaving = false;
        Migrating = false;
        secret = PlayerKeys.NewSecret(); // a new one every match: nothing to steal between matches
        MyKey = PlayerKeys.KeyOf(secret);
        localReady = false;
        pendingFlips.Clear();
        migration.Clear();
        Changed?.Invoke();
        try
        {
            await SignIn();
            EnsureNetworkManager();
            var opened = await open();
            if (this == null) return; // quit while connecting
            session = opened;
            session.RemovedFromSession += OnRemovedFromSession;
            session.Deleted += OnRemovedFromSession;
            session.SessionHostChanged += OnSessionHostChanged;
            session.SessionMigrated += OnSessionMigrated;
            JoinCode = session.IsPrivate ? session.Code : null;
            RegisterChannel();
            Status = State.Connected;
            players.Clear();
            Phase = OnlinePhase.Lobby;
            if (net.IsHost) StartHosting();
            else TrySayHello();
            Changed?.Invoke();
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            await Cleanup();
            Fail(FriendlyError(e));
        }
    }

    private static async Task SignIn()
    {
        if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync();
        if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
    }

    private static string FriendlyError(Exception e)
    {
        string text = (e.Message ?? string.Empty).ToLowerInvariant();
        if (e is SessionException se && se.Error == SessionError.SessionNotFound) return "No match with that code. Check it and try again.";
        if (text.Contains("full")) return "That match is full.";
        if (text.Contains("not found") || text.Contains("code")) return "No match with that code. Check it and try again.";
        if (e is RequestFailedException) return "Couldn't reach the online service. Check your connection and try again.";
        return "Couldn't connect. Check your connection and try again.";
    }

    private void Fail(string message)
    {
        LastError = message;
        Status = State.Offline;
        Migrating = false;
        Changed?.Invoke();
    }

    /// <summary>A NetworkManager made in code (with Unity Transport), kept across scene loads. No network prefabs: everything goes by message.</summary>
    private void EnsureNetworkManager()
    {
        if (net != null) return;
        net = NetworkManager.Singleton;
        if (net == null)
        {
            var go = new GameObject("NetworkManager");
            go.SetActive(false); // configure before Awake
            DontDestroyOnLoad(go);
            var transport = go.AddComponent<UnityTransport>();
            net = go.AddComponent<NetworkManager>();
            if (net.NetworkConfig == null) net.NetworkConfig = new NetworkConfig();
            net.NetworkConfig.NetworkTransport = transport;
            net.NetworkConfig.EnableSceneManagement = false; // each screen loads the town itself
            net.NetworkConfig.ConnectionApproval = false;
            net.NetworkConfig.PlayerPrefab = null;
            net.RunInBackground = true; // a match keeps going when the window loses focus
            go.SetActive(true);
        }
        net.OnClientConnectedCallback += OnClientConnected;
        net.OnClientDisconnectCallback += OnClientDisconnected;
        // Netcode makes a new message manager each time it starts (a host change restarts it): listen again.
        net.OnServerStarted += RegisterChannel;
        net.OnClientStarted += RegisterChannel;
    }

    private void RegisterChannel()
    {
        if (net == null || net.CustomMessagingManager == null || Status == State.Offline && session == null) return;
        net.CustomMessagingManager.UnregisterNamedMessageHandler(Channel);
        net.CustomMessagingManager.RegisterNamedMessageHandler(Channel, OnMessage);
    }

    // ---------- Leaving ----------

    /// <summary>Leaves the match. If others are still in it, one of them takes over as host and it goes on.</summary>
    public async Task Leave()
    {
        if (Status == State.Offline) return;
        leaving = true;
        await Cleanup();
        LastError = null;
        Status = State.Offline;
        Migrating = false;
        Changed?.Invoke();
    }

    /// <summary>Called by GameFlow when the player heads to the main menu: going there means leaving.</summary>
    public static void LeaveIfOnline()
    {
        if (Instance != null && Instance.Status != State.Offline) _ = Instance.Leave();
    }

    private async Task Cleanup()
    {
        var s = session;
        session = null;
        match = null;
        waitingForHello.Clear();
        poses.Clear();
        players.Clear();
        pendingFlips.Clear();
        heldForNewHost.Clear();
        helloSent = false;
        localReady = false;
        JoinCode = null;
        if (net != null && net.CustomMessagingManager != null) net.CustomMessagingManager.UnregisterNamedMessageHandler(Channel);
        if (s != null)
        {
            s.RemovedFromSession -= OnRemovedFromSession;
            s.Deleted -= OnRemovedFromSession;
            s.SessionHostChanged -= OnSessionHostChanged;
            s.SessionMigrated -= OnSessionMigrated;
            try
            {
                // The last one out closes the match; otherwise leaving hands it to someone else.
                if (s.IsHost && s.PlayerCount <= 1) await s.AsHost().DeleteAsync();
                else await s.LeaveAsync();
            }
            catch (Exception e) { Debug.LogWarning("Online Frenzy: leaving the session failed: " + e.Message); }
        }
        if (net != null && net.IsListening && !net.ShutdownInProgress) net.Shutdown();
    }

    private void OnRemovedFromSession() => Lost("The match has ended.");

    /// <summary>The match went away for good (kicked, removed, no new host): back to the Online screen with a note.</summary>
    private async void Lost(string why)
    {
        if (leaving || Status == State.Offline) return;
        bool wasPlaying = Phase != OnlinePhase.Lobby;
        leaving = true;
        await Cleanup();
        Fail(why);
        if (wasPlaying || GameManager.Instance != null) GameFlow.ToOnlineScreen();
    }

    // ---------- Host changes ----------

    /// <summary>The host's connection dropped without a refusal: wait for the session to pick a new host.</summary>
    private void BeginMigrating()
    {
        if (Migrating || leaving || Status != State.Connected || session == null) return;
        CheckClockBase();
        Migrating = true;
        migratingSince = Time.unscaledTime;
        helloSent = false;
        heldForNewHost.Clear();
        match = null;
        waitingForHello.Clear();
        poses.Clear();
        Changed?.Invoke();
    }

    private void OnSessionHostChanged(string newHostId)
    {
        if (leaving || session == null) return;
        // The new host restarts its network, so it drops off the old one first: same wait for everyone.
        BeginMigrating();
    }

    /// <summary>The session finished moving the network: the new host takes over; the others reconnect and say hello.</summary>
    private void OnSessionMigrated()
    {
        if (leaving || session == null || net == null) return;
        if (session.IsHost && net.IsHost) BecomeHost();
        else TrySayHello();
    }

    /// <summary>
    /// This player hosts now. The match comes from the last roster the old host sent (scores, phase and
    /// clock, already on this machine's clock) and the town from the old host's last save. Everyone else's
    /// place is kept while they reconnect.
    /// </summary>
    private void BecomeHost()
    {
        CheckClockBase();
        RegisterChannel();
        JoinCode = session.IsPrivate ? session.Code : null;
        var roster = new RosterMsg { Phase = Phase, StartAt = StartAt, EndAt = EndAt, Players = new List<OnlinePlayer>(players) };
        match = OnlineMatch.Restore(roster, MyKey, net.LocalClientId, Now, TownCount?.Invoke() ?? 0, migration.Saved);
        if (!match.Has(net.LocalClientId)) match.Join(net.LocalClientId, LocalName(), LocalCharacter(), MyKey);
        poses.Clear();
        Migrating = false;
        if (localReady) match.MarkReady(net.LocalClientId);
        FlushPendingFlips();
        // Players who reconnected (and said hello) before this player finished taking over.
        var held = new List<(ulong sender, byte[] data)>(heldForNewHost);
        heldForNewHost.Clear();
        foreach (var (sender, data) in held)
            if (IsConnected(sender)) FromPlayer(sender, data);
        Changed?.Invoke();
    }

    private bool IsConnected(ulong id)
    {
        foreach (var c in net.ConnectedClientsIds) if (c == id) return true;
        return false;
    }

    /// <summary>
    /// Keeps the match clock steady when the clock it runs on changes: the network clock while connected,
    /// this machine's while switching host, then the new host's. Times move so the seconds left stay the same.
    /// </summary>
    private void CheckClockBase()
    {
        bool listening = Listening;
        double now = Now;
        double real = Time.realtimeSinceStartupAsDouble;
        if (listening != wasListening)
        {
            double expected = lastNow + (real - lastRealtime);
            double shift = now - expected;
            if (StartAt != 0) StartAt += shift;
            if (EndAt != 0) EndAt += shift;
            wasListening = listening;
        }
        lastNow = now;
        lastRealtime = real;
    }

    /// <summary>Saves the match for whoever takes over (host), and hands that save to the new host.</summary>
    private sealed class MigrationData : IMigrationDataHandler
    {
        /// <summary>Anything bigger isn't a save of this game.</summary>
        private const int MaxBytes = 64 * 1024;
        private readonly OnlineFrenzy owner;
        public byte[] Saved { get; private set; }

        public MigrationData(OnlineFrenzy owner) => this.owner = owner;

        public void Clear() => Saved = null;

        public byte[] Generate() => owner != null && owner.match != null ? owner.match.SaveThings(owner.Now) : new byte[] { 1, 0, 0 };

        public void Apply(byte[] migrationData)
        {
            // Written by whoever hosted last: checked again when it's read (OnlineMatch.LoadThings).
            Saved = migrationData != null && migrationData.Length <= MaxBytes ? migrationData : null;
        }
    }

    // ---------- Host ----------

    private void StartHosting()
    {
        match = new OnlineMatch { ThingCount = TownCount?.Invoke() ?? 0 };
        match.Join(net.LocalClientId, LocalName(), LocalCharacter(), MyKey);
    }

    private void OnClientConnected(ulong id)
    {
        CheckClockBase();
        if (net.IsHost)
        {
            if (id != net.LocalClientId) waitingForHello[id] = Time.unscaledTime;
            return;
        }
        if (id == net.LocalClientId)
        {
            helloSent = false; // a new connection (first, or to a new host): say hello again
            TrySayHello();
        }
    }

    private void TrySayHello()
    {
        if (helloSent || net == null || net.IsHost || !net.IsConnectedClient || Status != State.Connected) return;
        helloSent = true;
        ToHost(OnlineProtocol.Hello(new HelloMsg
        {
            Protocol = OnlineRules.ProtocolVersion,
            TownChecksum = TownChecksum?.Invoke() ?? 0,
            Name = LocalName(),
            Character = LocalCharacter(),
            Secret = secret,
        }));
    }

    private void OnClientDisconnected(ulong id)
    {
        if (net == null) return;
        CheckClockBase();
        if (net.IsHost && id != net.LocalClientId)
        {
            waitingForHello.Remove(id);
            poses.Remove(id);
            match?.Leave(id);
            return;
        }
        if (id != net.LocalClientId && id != NetworkManager.ServerClientId) return;
        if (leaving || Status != State.Connected) return;
        string reason = net.DisconnectReason ?? string.Empty;
        int tag = reason.IndexOf(KickTag, StringComparison.Ordinal);
        if (tag >= 0) Lost(Clean(reason.Substring(tag + KickTag.Length)));
        else if (session != null) BeginMigrating(); // the host went away: someone else takes over
        else Lost("Lost the connection to the host.");
    }

    private static string Clean(string s)
    {
        s = s.Trim();
        if (s.Length > 120) s = s.Substring(0, 120);
        return s.Replace('<', '(').Replace('>', ')');
    }

    /// <summary>The host starts the match: everyone loads the town.</summary>
    public void StartMatch()
    {
        if (match == null || Migrating) return;
        match.Start(Now);
    }

    /// <summary>Host, on the results: back to the lobby.</summary>
    public void BackToLobby()
    {
        if (match == null || match.Phase != OnlinePhase.Results || Migrating) return;
        match.BackToLobby();
    }

    private void Update()
    {
        if (Status != State.Connected || net == null) return;
        CheckClockBase();

        if (Migrating)
        {
            if (Time.unscaledTime - migratingSince > OnlineRules.MigrationWaitSeconds) Lost("Lost the connection to the host.");
            return;
        }
        if (match == null || !net.IsHost) return;
        double now = Now;

        // Connections that never say hello aren't players: drop them.
        if (waitingForHello.Count > 0)
        {
            List<ulong> late = null;
            foreach (var kv in waitingForHello)
                if (Time.unscaledTime - kv.Value > HelloTimeout) (late ??= new List<ulong>()).Add(kv.Key);
            if (late != null)
                foreach (var id in late) { waitingForHello.Remove(id); net.DisconnectClient(id, KickTag + "No hello."); }
        }

        if (match.ThingCount == 0 && TownCount != null) match.ThingCount = TownCount();
        match.Tick(now);
        foreach (int thing in match.TakeRespawns(now)) Broadcast(OnlineProtocol.Respawn(thing), null);
        if (match.Dirty)
        {
            match.Dirty = false;
            Broadcast(OnlineProtocol.Roster(match.Phase, match.StartAt, match.EndAt, match.Standings()), null);
        }
        if (Time.unscaledTime >= nextPoses && poses.Count > 0 && (match.Phase == OnlinePhase.Countdown || match.Phase == OnlinePhase.Playing))
        {
            nextPoses = Time.unscaledTime + OnlineRules.PoseInterval;
            Broadcast(OnlineProtocol.Poses(new List<PoseMsg>(poses.Values)), null, NetworkDelivery.UnreliableSequenced);
        }
    }

    /// <summary>A message to the host (the host handles its own at once). Dropped while there's no host.</summary>
    private void ToHost(byte[] data, NetworkDelivery delivery = NetworkDelivery.ReliableSequenced)
    {
        if (net == null || Status != State.Connected || Migrating) return;
        if (net.IsHost) { FromPlayer(net.LocalClientId, data); return; }
        Send(data, NetworkManager.ServerClientId, delivery);
    }

    /// <summary>The host tells every player (itself included, at once), or just one with <paramref name="only"/>.</summary>
    private void Broadcast(byte[] data, ulong? only, NetworkDelivery delivery = NetworkDelivery.ReliableSequenced, ulong? except = null)
    {
        if (net == null || !net.IsHost) return;
        foreach (var id in net.ConnectedClientsIds)
        {
            if (only.HasValue && id != only.Value) continue;
            if (except.HasValue && id == except.Value) continue;
            if (id == net.LocalClientId) continue;
            if (match != null && !match.Has(id)) continue; // not a player yet
            Send(data, id, delivery);
        }
        bool toSelf = (!only.HasValue || only.Value == net.LocalClientId) && (!except.HasValue || except.Value != net.LocalClientId);
        if (toSelf) FromHost(data);
    }

    private void Send(byte[] data, ulong to, NetworkDelivery delivery)
    {
        if (!Listening || net.CustomMessagingManager == null) return;
        try
        {
            using var writer = new FastBufferWriter(data.Length + 4, Allocator.Temp);
            writer.WriteValueSafe((ushort)data.Length);
            writer.WriteBytesSafe(data);
            net.CustomMessagingManager.SendNamedMessage(Channel, to, writer, delivery);
        }
        catch (Exception e) { Debug.LogWarning("Online Frenzy: couldn't send: " + e.Message); }
    }

    private void OnMessage(ulong sender, FastBufferReader reader)
    {
        byte[] data;
        try
        {
            reader.ReadValueSafe(out ushort length);
            if (length == 0 || length > OnlineProtocol.MaxMessageBytes || reader.Length - reader.Position < length) return;
            data = new byte[length];
            reader.ReadBytesSafe(ref data, length);
        }
        catch (Exception) { return; } // malformed: ignore it
        CheckClockBase(); // a message from a new host is on its clock: move the old times over first
        if (net.IsHost)
        {
            if (!Migrating) FromPlayer(sender, data);
            else if (heldForNewHost.Count < MaxHeld) heldForNewHost.Add((sender, data));
        }
        else if (sender == NetworkManager.ServerClientId) FromHost(data); // only the host speaks for the match
    }

    /// <summary>The host handles a player's request. Everything in it is checked: it comes from someone else's machine.</summary>
    private void FromPlayer(ulong sender, byte[] data)
    {
        if (match == null || !OnlineProtocol.TryType(data, out var type)) return;
        switch (type)
        {
            case OnlineMessage.Hello:
                if (sender == net.LocalClientId) return;
                if (!OnlineProtocol.TryReadHello(data, out var hello)) { Refuse(sender, null); return; }
                waitingForHello.Remove(sender);
                if (hello.Protocol != OnlineRules.ProtocolVersion) { Refuse(sender, RefuseReason.OldVersion); return; }
                uint town = TownChecksum?.Invoke() ?? 0;
                if (town != 0 && hello.TownChecksum != town) { Refuse(sender, RefuseReason.DifferentTown); return; }
                ulong key = PlayerKeys.KeyOf(hello.Secret);
                var already = match.Get(sender);
                if (already != null)
                {
                    // The same connection saying hello again: welcome it again if it's really them.
                    if (already.Key == key) Send(OnlineProtocol.Welcome(sender), sender, NetworkDelivery.ReliableSequenced);
                    return;
                }
                // Mid-match is fine: they load the town and play what's left of the clock.
                var joined = match.Join(sender, hello.Name, hello.Character, key);
                if (joined == JoinResult.Full) { Refuse(sender, RefuseReason.Full); return; }
                if (joined == JoinResult.Duplicate) { Refuse(sender, null); return; }
                Send(OnlineProtocol.Welcome(sender), sender, NetworkDelivery.ReliableSequenced);
                break;
            case OnlineMessage.Ready:
                if (OnlineProtocol.TryReadReady(data)) match.MarkReady(sender);
                break;
            case OnlineMessage.Flip:
                if (!OnlineProtocol.TryReadFlip(data, false, out var flip)) return;
                float mass = flip.Thing < match.ThingCount && TownMass != null ? TownMass(flip.Thing) : 1f;
                var outcome = match.TryFlip(sender, flip.Thing, mass, Now);
                var result = OnlineProtocol.FlipResult(new FlipResultMsg { Thing = flip.Thing, Accepted = outcome.Accepted, Xp = outcome.Xp, Multiplier = outcome.Multiplier });
                if (sender == net.LocalClientId) FromHost(result);
                else Send(result, sender, NetworkDelivery.ReliableSequenced);
                if (outcome.Accepted)
                {
                    flip.By = sender;
                    Broadcast(OnlineProtocol.Flip(flip, true), null, NetworkDelivery.ReliableSequenced, except: sender);
                }
                break;
            case OnlineMessage.Pose:
                if (!match.Has(sender) || !OnlineProtocol.TryReadPose(data, out var pose)) return;
                pose.Id = sender;
                poses[sender] = pose;
                match.SetLevel(sender, pose.Level);
                break;
        }
    }

    private void Refuse(ulong id, RefuseReason? reason)
    {
        if (id == net.LocalClientId) return;
        if (reason.HasValue) Send(OnlineProtocol.Refused(reason.Value), id, NetworkDelivery.ReliableSequenced);
        net.DisconnectClient(id, KickTag + (reason.HasValue ? RefusalText(reason.Value) : "The host turned you away."));
    }

    private static string RefusalText(RefuseReason reason)
    {
        switch (reason)
        {
            case RefuseReason.Full: return "That match is full.";
            case RefuseReason.MatchOn: return "That match has already started.";
            case RefuseReason.OldVersion:
            case RefuseReason.DifferentTown: return "That player has a different version of the game. Update and try again.";
            default: return "The host turned you away.";
        }
    }

    // ---------- Everyone ----------

    /// <summary>What the host says (for the host, its own messages arrive here at once).</summary>
    private void FromHost(byte[] data)
    {
        if (!OnlineProtocol.TryType(data, out var type)) return;
        switch (type)
        {
            case OnlineMessage.Welcome:
                if (!OnlineProtocol.TryReadWelcome(data, out _)) return;
                // In (or back in, after a host change): catch the new host up.
                Migrating = false;
                if (localReady) ToHost(OnlineProtocol.Ready());
                FlushPendingFlips();
                Changed?.Invoke();
                break;
            case OnlineMessage.Roster:
                if (OnlineProtocol.TryReadRoster(data, out var roster)) ApplyRoster(roster);
                break;
            case OnlineMessage.Refused:
                if (OnlineProtocol.TryReadRefused(data, out var reason)) Lost(RefusalText(reason));
                break;
            case OnlineMessage.Flipped:
                if (OnlineProtocol.TryReadFlip(data, true, out var flip) && flip.By != LocalId) RemoteFlip?.Invoke(flip);
                break;
            case OnlineMessage.FlipResult:
                if (OnlineProtocol.TryReadFlipResult(data, out var result)) FlipScored?.Invoke(result);
                break;
            case OnlineMessage.Respawn:
                if (OnlineProtocol.TryReadRespawn(data, out int thing)) Respawned?.Invoke(thing);
                break;
            case OnlineMessage.Poses:
                if (OnlineProtocol.TryReadPoses(data, out var list)) PosesReceived?.Invoke(list);
                break;
        }
    }

    private void ApplyRoster(RosterMsg roster)
    {
        var before = Phase;
        Phase = roster.Phase;
        StartAt = roster.StartAt;
        EndAt = roster.EndAt;
        players.Clear();
        players.AddRange(OnlineMatch.Rank(roster.Players));
        if (Phase == OnlinePhase.Loading && before != OnlinePhase.Loading) localReady = false; // a new match: load again
        Changed?.Invoke();

        // Set the moment the town is asked for (before the scene reloads), so a roster mid-load doesn't ask again.
        bool inRun = GameFlow.NextEntry == GameFlow.Entry.TimeAttack && GameFlow.NextRun != null && GameFlow.NextRun.Online;
        bool newMatch = Phase == OnlinePhase.Loading && before != OnlinePhase.Loading;
        // Everyone loads the town together; a player joining mid-match loads it on their own.
        if (newMatch || (Phase != OnlinePhase.Lobby && !inRun)) GameFlow.Run(RunRules.OnlineFrenzy());
        else if (Phase == OnlinePhase.Lobby && inRun) GameFlow.ToOnlineScreen();
    }

    /// <summary>This player has loaded the town and waits at the start (told again to a new host).</summary>
    public void SendReady()
    {
        localReady = true;
        ToHost(OnlineProtocol.Ready());
    }

    /// <summary>
    /// This player flipped something (it's already flying on this screen): ask the host to score it and
    /// tell the others. While switching host, the last few wait for the new host.
    /// </summary>
    public void SendFlip(FlipMsg flip)
    {
        if (Migrating)
        {
            if (pendingFlips.Count < MaxPendingFlips) pendingFlips.Add(flip);
            return;
        }
        ToHost(OnlineProtocol.Flip(flip, false));
    }

    private void FlushPendingFlips()
    {
        if (pendingFlips.Count == 0) return;
        var flips = new List<FlipMsg>(pendingFlips);
        pendingFlips.Clear();
        foreach (var f in flips) ToHost(OnlineProtocol.Flip(f, false));
    }

    public void SendPose(PoseMsg pose) => ToHost(OnlineProtocol.Pose(pose), NetworkDelivery.UnreliableSequenced);

    /// <summary>This player's row, or null.</summary>
    public OnlinePlayer Me
    {
        get
        {
            foreach (var p in players) if (p.Key == MyKey && MyKey != 0) return p;
            return null;
        }
    }

    /// <summary>True for this player's row (by key, which survives a host change; ids don't).</summary>
    public bool IsMe(OnlinePlayer p) => p != null && MyKey != 0 && p.Key == MyKey;

    // ---------- Who this player is ----------

    private static string LocalName()
    {
        string name = null;
#if HOUSEFLIPPIN_STEAM && !UNITY_IOS
        if (SteamManager.Initialized) name = Steamworks.SteamFriends.GetPersonaName();
#endif
        if (string.IsNullOrEmpty(name))
        {
            try { name = AuthenticationService.Instance.PlayerName; } catch (Exception) { name = null; }
            // Generated names end in #1234; the number means nothing to other players.
            int hash = name != null ? name.IndexOf('#') : -1;
            if (hash > 0) name = name.Substring(0, hash);
        }
        return PlayerNames.Sanitize(name);
    }

    private static string LocalCharacter() => PlayerNames.SanitizeCharacterId(SaveStore.Settings.Character);
}
