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

    public static OnlineFrenzy Instance { get; private set; }

    /// <summary>True while connected to a match (lobby or playing).</summary>
    public static bool IsOnline => Instance != null && Instance.Status == State.Connected;

    public State Status { get; private set; } = State.Offline;
    /// <summary>What went wrong last (shown on the Online screen), or null.</summary>
    public string LastError { get; private set; }
    /// <summary>The join code friends type in (host only, and only for a Host Game match).</summary>
    public string JoinCode { get; private set; }
    public bool IsHost => net != null && net.IsHost;
    public ulong LocalId => net != null ? net.LocalClientId : 0;
    /// <summary>The network clock, shared with the host (seconds).</summary>
    public double Now => net != null && net.IsListening ? net.ServerTime.Time : Time.realtimeSinceStartupAsDouble;

    /// <summary>The host's latest word on the match: phase, clock and players (best first).</summary>
    public OnlinePhase Phase { get; private set; } = OnlinePhase.Lobby;
    public double StartAt { get; private set; }
    public double EndAt { get; private set; }
    public IReadOnlyList<OnlinePlayer> Players => players;

    /// <summary>The roster or phase changed.</summary>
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

    // Host only
    private OnlineMatch match;
    private readonly Dictionary<ulong, float> waitingForHello = new Dictionary<ulong, float>();
    private readonly Dictionary<ulong, PoseMsg> poses = new Dictionary<ulong, PoseMsg>();
    private float nextPoses;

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
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ---------- Joining ----------

    /// <summary>Joins any open match of this version, or opens a new public one if there isn't one.</summary>
    public Task QuickMatch() => Connect(async () =>
    {
        var quick = new QuickJoinOptions { CreateSession = true };
        quick.Filters.Add(new FilterOption(FilterField.StringIndex1, VersionTag, FilterOperation.Equal));
        return await MultiplayerService.Instance.MatchmakeSessionAsync(quick, NewSessionOptions(false));
    });

    /// <summary>Opens a private match that friends join with its code.</summary>
    public Task Host() => Connect(async () => await MultiplayerService.Instance.CreateSessionAsync(NewSessionOptions(true)));

    /// <summary>Joins a friend's match by its code.</summary>
    public Task Join(string code)
    {
        code = CleanCode(code);
        if (code == null)
        {
            Fail("That code doesn't look right. Codes are letters and numbers, like ABC123.");
            return Task.CompletedTask;
        }
        return Connect(async () => await MultiplayerService.Instance.JoinSessionByCodeAsync(code));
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

    private static SessionOptions NewSessionOptions(bool isPrivate)
    {
        var options = new SessionOptions
        {
            Type = SessionType,
            MaxPlayers = OnlineRules.MaxPlayers,
            IsPrivate = isPrivate,
        };
        options.SessionProperties[VersionKey] = new SessionProperty(VersionTag, VisibilityPropertyOptions.Public, PropertyIndex.String1);
        return options.WithRelayNetwork();
    }

    private async Task Connect(Func<Task<ISession>> open)
    {
        if (Status != State.Offline) return;
        Status = State.Connecting;
        LastError = null;
        leaving = false;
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
            JoinCode = session.IsHost && session.IsPrivate ? session.Code : null;
            net.CustomMessagingManager.RegisterNamedMessageHandler(Channel, OnMessage);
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
        if (text.Contains("locked")) return "That match has already started.";
        if (text.Contains("not found") || text.Contains("code")) return "No match with that code. Check it and try again.";
        if (e is RequestFailedException) return "Couldn't reach the online service. Check your connection and try again.";
        return "Couldn't connect. Check your connection and try again.";
    }

    private void Fail(string message)
    {
        LastError = message;
        Status = State.Offline;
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
    }

    // ---------- Leaving ----------

    /// <summary>Leaves the match (the host's leaving ends it for everyone).</summary>
    public async Task Leave()
    {
        if (Status == State.Offline) return;
        leaving = true;
        await Cleanup();
        LastError = null;
        Status = State.Offline;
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
        helloSent = false;
        JoinCode = null;
        if (net != null && net.CustomMessagingManager != null) net.CustomMessagingManager.UnregisterNamedMessageHandler(Channel);
        if (s != null)
        {
            s.RemovedFromSession -= OnRemovedFromSession;
            s.Deleted -= OnRemovedFromSession;
            try
            {
                if (s.IsHost) await s.AsHost().DeleteAsync();
                else await s.LeaveAsync();
            }
            catch (Exception e) { Debug.LogWarning("Online Frenzy: leaving the session failed: " + e.Message); }
        }
        if (net != null && net.IsListening && !net.ShutdownInProgress) net.Shutdown();
    }

    private void OnRemovedFromSession() => Lost("The match has ended.");

    /// <summary>The match went away under us (host left, connection dropped): back to the Online screen with a note.</summary>
    private async void Lost(string why)
    {
        if (leaving || Status == State.Offline) return;
        bool wasPlaying = Phase != OnlinePhase.Lobby;
        leaving = true;
        await Cleanup();
        Fail(why);
        if (wasPlaying || GameManager.Instance != null) GameFlow.ToOnlineScreen();
    }

    // ---------- Host ----------

    private void StartHosting()
    {
        match = new OnlineMatch { ThingCount = TownCount?.Invoke() ?? 0 };
        match.Join(net.LocalClientId, LocalName(), LocalCharacter());
    }

    private void OnClientConnected(ulong id)
    {
        if (net.IsHost)
        {
            if (id != net.LocalClientId) waitingForHello[id] = Time.unscaledTime;
            return;
        }
        if (id == net.LocalClientId) TrySayHello();
    }

    private void TrySayHello()
    {
        if (helloSent || net == null || !net.IsConnectedClient || Status != State.Connected) return;
        helloSent = true;
        ToHost(OnlineProtocol.Hello(new HelloMsg
        {
            Protocol = OnlineRules.ProtocolVersion,
            TownChecksum = TownChecksum?.Invoke() ?? 0,
            Name = LocalName(),
            Character = LocalCharacter(),
        }));
    }

    private void OnClientDisconnected(ulong id)
    {
        if (net == null) return;
        if (net.IsHost)
        {
            waitingForHello.Remove(id);
            poses.Remove(id);
            match?.Leave(id);
            return;
        }
        if (id == net.LocalClientId || id == NetworkManager.ServerClientId)
            Lost(string.IsNullOrEmpty(net.DisconnectReason) || net.DisconnectReason.StartsWith("Client-") ? "Lost the connection to the host." : Clean(net.DisconnectReason));
    }

    private static string Clean(string s) => s.Length > 120 ? s.Substring(0, 120) : s.Replace('<', '(').Replace('>', ')');

    /// <summary>The host starts the match: everyone loads the town.</summary>
    public void StartMatch()
    {
        if (match == null || !match.Start(Now)) return;
        if (session != null && session.IsHost)
        {
            var host = session.AsHost();
            host.IsLocked = true; // nobody joins mid-match
            _ = SaveSession(host);
        }
    }

    /// <summary>Host, on the results: back to the lobby, where new players can join.</summary>
    public void BackToLobby()
    {
        if (match == null || match.Phase != OnlinePhase.Results) return;
        match.BackToLobby();
        if (session != null && session.IsHost)
        {
            var host = session.AsHost();
            host.IsLocked = false;
            _ = SaveSession(host);
        }
    }

    private static async Task SaveSession(IHostSession host)
    {
        try { await host.SavePropertiesAsync(); }
        catch (Exception e) { Debug.LogWarning("Online Frenzy: couldn't update the session: " + e.Message); }
    }

    private void Update()
    {
        if (Status != State.Connected || net == null || match == null || !net.IsHost) return;
        double now = Now;

        // Connections that never say hello aren't players: drop them.
        if (waitingForHello.Count > 0)
        {
            List<ulong> late = null;
            foreach (var kv in waitingForHello)
                if (Time.unscaledTime - kv.Value > HelloTimeout) (late ??= new List<ulong>()).Add(kv.Key);
            if (late != null)
                foreach (var id in late) { waitingForHello.Remove(id); net.DisconnectClient(id, "No hello."); }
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

    /// <summary>A message to the host (the host handles its own at once).</summary>
    private void ToHost(byte[] data, NetworkDelivery delivery = NetworkDelivery.ReliableSequenced)
    {
        if (net == null || Status != State.Connected) return;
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
        using var writer = new FastBufferWriter(data.Length + 4, Allocator.Temp);
        writer.WriteValueSafe((ushort)data.Length);
        writer.WriteBytesSafe(data);
        net.CustomMessagingManager.SendNamedMessage(Channel, to, writer, delivery);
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
        if (net.IsHost) FromPlayer(sender, data);
        else if (sender == NetworkManager.ServerClientId) FromHost(data); // only the host speaks for the match
    }

    /// <summary>The host handles a player's request. Everything in it is checked: it comes from someone else's machine.</summary>
    private void FromPlayer(ulong sender, byte[] data)
    {
        if (match == null || !OnlineProtocol.TryType(data, out var type)) return;
        switch (type)
        {
            case OnlineMessage.Hello:
                if (match.Has(sender) && sender == net.LocalClientId) return;
                if (!OnlineProtocol.TryReadHello(data, out var hello)) { Refuse(sender, null); return; }
                waitingForHello.Remove(sender);
                if (hello.Protocol != OnlineRules.ProtocolVersion) { Refuse(sender, RefuseReason.OldVersion); return; }
                uint town = TownChecksum?.Invoke() ?? 0;
                if (town != 0 && hello.TownChecksum != town) { Refuse(sender, RefuseReason.DifferentTown); return; }
                if (match.Phase != OnlinePhase.Lobby) { Refuse(sender, RefuseReason.MatchOn); return; }
                if (!match.Join(sender, hello.Name, hello.Character)) { Refuse(sender, RefuseReason.Full); return; }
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
        net.DisconnectClient(id, reason.HasValue ? RefusalText(reason.Value) : "Bad hello.");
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
        Changed?.Invoke();
        if (before == Phase) return;
        // Everyone loads the town together, and goes back to the lobby together.
        if (Phase == OnlinePhase.Loading) GameFlow.Run(RunRules.OnlineFrenzy());
        else if (Phase == OnlinePhase.Lobby && before == OnlinePhase.Results) GameFlow.ToOnlineScreen();
    }

    /// <summary>This player has loaded the town and waits at the start.</summary>
    public void SendReady() => ToHost(OnlineProtocol.Ready());

    /// <summary>This player flipped something (it's already flying on this screen): ask the host to score it and tell the others.</summary>
    public void SendFlip(FlipMsg flip) => ToHost(OnlineProtocol.Flip(flip, false));

    public void SendPose(PoseMsg pose) => ToHost(OnlineProtocol.Pose(pose), NetworkDelivery.UnreliableSequenced);

    /// <summary>This player's row, or null.</summary>
    public OnlinePlayer Me
    {
        get
        {
            foreach (var p in players) if (p.Id == LocalId) return p;
            return null;
        }
    }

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
