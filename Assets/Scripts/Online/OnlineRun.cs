using System.Collections.Generic;
using HouseFlippin.Core;
using UnityEngine;

/// <summary>
/// One online Frenzy match on this screen: waits for everyone to load, counts down with the host's
/// clock, sends where this player is and what they flip, launches the others' flips, brings things
/// back when the host says, keeps the live leaderboard up to date and shows the final standings.
/// Made by <see cref="GameManager"/> when the run is online.
/// </summary>
public sealed class OnlineRun : MonoBehaviour
{
    private static readonly int SpeedId = Animator.StringToHash("Speed");

    private GameManager game;
    private OnlineFrenzy online;
    private RemoteKids kids;
    private Animator playerAnimator;
    private CharacterController playerController;
    private bool started;
    private bool ended;
    /// <summary>The final standings have been counted for achievements (once a match).</summary>
    private bool resultCounted;
    private int lastCountdown = -1;
    private float nextPose;
    private bool flipping;
    private bool wasMigrating;
    private float flippingUntil;
    private readonly List<(int thing, float at)> respawns = new List<(int, float)>();

    /// <summary>True once the host's clock has started the match.</summary>
    public bool Started => started;

    public void Begin(GameManager owner)
    {
        game = owner;
        online = OnlineFrenzy.Instance;
        if (online == null || !OnlineFrenzy.IsOnline)
        {
            GameFlow.ToOnlineScreen();
            return;
        }
        online.Changed += OnChanged;
        online.RemoteFlip += OnRemoteFlip;
        online.FlipScored += OnFlipScored;
        online.Respawned += OnRespawned;
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            playerAnimator = player.GetComponent<Animator>();
            playerController = player.GetComponent<CharacterController>();
        }
        kids = RemoteKids.Create(playerAnimator != null ? playerAnimator.runtimeAnimatorController : null);
        online.SendReady();
        OnChanged();
    }

    private void OnDestroy()
    {
        if (online == null) return;
        online.Changed -= OnChanged;
        online.RemoteFlip -= OnRemoteFlip;
        online.FlipScored -= OnFlipScored;
        online.Respawned -= OnRespawned;
    }

    private void OnChanged()
    {
        if (online == null || game == null) return;
        if (!ended) game.Hud.SetLeaderboard(online.Players, online.MyKey);
        if (online.Migrating != wasMigrating)
        {
            wasMigrating = online.Migrating;
            if (wasMigrating) game.Hud.ShowHint("The host left. Switching to a new host...", OnlineRules.MigrationWaitSeconds);
            else game.Hud.ShowHint("New host. Carry on!", 2f);
        }
        if (online.Phase == OnlinePhase.Results) ShowResults();
    }

    private void Update()
    {
        if (online == null || game == null || !OnlineFrenzy.IsOnline) return;
        double now = online.Now;

        // The countdown, from the host's clock, then go.
        if (!started && (online.Phase == OnlinePhase.Countdown || online.Phase == OnlinePhase.Playing))
        {
            double toGo = online.StartAt - now;
            if (toGo > 0)
            {
                int second = Mathf.CeilToInt((float)toGo);
                if (second != lastCountdown)
                {
                    lastCountdown = second;
                    game.Hud.Shout(second.ToString());
                    game.Juice?.PlayTick();
                }
            }
            else
            {
                started = true;
                game.Hud.Shout("GO!");
                game.StartOnlineClock((float)(online.EndAt - now));
            }
        }

        // Things the host brought back that were blocked by this player: try again shortly.
        for (int i = respawns.Count - 1; i >= 0; i--)
        {
            if (Time.time < respawns[i].at) continue;
            int thing = respawns[i].thing;
            respawns.RemoveAt(i);
            TryReturnHome(thing);
        }

        if (started && !ended && Time.unscaledTime >= nextPose) SendPose();
    }

    /// <summary>Seconds the run's clock should move this frame so it ends when the host's does.</summary>
    public float ClockStep(TimeAttackRun run)
    {
        if (!run.IsRunning || online == null) return 0f;
        float remaining = Mathf.Max(0f, (float)(online.EndAt - online.Now));
        return Mathf.Max(0f, run.Timer.Remaining - remaining);
    }

    private void SendPose()
    {
        nextPose = Time.unscaledTime + OnlineRules.PoseInterval;
        var player = game.PlayerTransform;
        if (player == null) return;
        if (flipping && Time.time > flippingUntil) flipping = false;
        byte flags = 0;
        if (playerController == null || playerController.isGrounded) flags |= 1;
        if (flipping) flags |= 2;
        var p = player.position;
        online.SendPose(new PoseMsg
        {
            X = p.x, Y = p.y, Z = p.z,
            Yaw = player.eulerAngles.y,
            Scale = Mathf.Max(0.01f, Mathf.Abs(player.lossyScale.x)),
            Speed = playerAnimator != null ? Mathf.Clamp(playerAnimator.GetFloat(SpeedId), 0f, 100f) : 0f,
            Flags = flags,
            Level = Mathf.Clamp(game.PlayerLevel, 1, OnlineRules.MaxLevel),
        });
    }

    /// <summary>This player flipped something: it already flies here; ask the host to score it and tell the others.</summary>
    public void SendFlip(Flippable flippable, CanFlip.FlipLaunch launch)
    {
        int thing = OnlineTown.IndexOf(flippable);
        if (thing < 0 || online == null) return;
        flipping = true;
        flippingUntil = Time.time + 0.6f;
        online.SendFlip(new FlipMsg
        {
            Thing = thing,
            Force = Mathf.Clamp(launch.Strength, 0.01f, 999f),
            FromX = launch.From.x, FromY = launch.From.y, FromZ = launch.From.z,
            Side = launch.Side < 0f ? (sbyte)-1 : (sbyte)1,
        });
    }

    private void OnFlipScored(FlipResultMsg result)
    {
        if (!result.Accepted || ended) return;
        game.OnlineFlipScored(OnlineTown.Get(result.Thing), result.Xp, result.Multiplier);
    }

    private void OnRemoteFlip(FlipMsg flip)
    {
        var flippable = OnlineTown.Get(flip.Thing);
        var flipper = game.Flipper;
        if (flippable == null || flipper == null) return;
        flipper.LaunchRemote(flippable, new Vector3(flip.FromX, flip.FromY, flip.FromZ), flip.Force, flip.Side);
    }

    private void OnRespawned(int thing) => TryReturnHome(thing);

    private void TryReturnHome(int thing)
    {
        var flippable = OnlineTown.Get(thing);
        if (flippable == null) return;
        var player = game.PlayerTransform;
        float radius = playerController != null && player != null ? playerController.radius * Mathf.Abs(player.lossyScale.x) : 1f;
        // Not on top of this player: in a moment, then.
        if (player != null && flippable.HomeBlocked(player.position, radius)) { respawns.Add((thing, Time.time + 2f)); return; }
        flippable.ReturnHome();
    }

    /// <summary>This screen's clock ran out: wait for the host's final standings.</summary>
    public void LocalTimeUp()
    {
        if (ended) return;
        ended = true;
        game.Hud.SetLeaderboard(null, 0);
        game.EndOnlineRun();
        if (online.Phase == OnlinePhase.Results) ShowResults();
        else game.Hud.ShowOnlineResult(online.Players, online.MyKey, "Adding up the scores...");
    }

    private void ShowResults()
    {
        if (!ended) { ended = true; game.Hud.SetLeaderboard(null, 0); game.EndOnlineRun(); }
        CountResult();
        game.Hud.ShowOnlineResult(online.Players, online.MyKey, online.IsHost ? "Play again, or back to the lobby to let others join." : "Waiting for the host...");
        ShowResultButtons();
    }

    /// <summary>King of the Block (a win in the host's final standings) and Full House (a 4-player match played to the end).</summary>
    private void CountResult()
    {
        if (resultCounted || online.Phase != OnlinePhase.Results) return;
        resultCounted = true;
        bool won = Achievements.IsOnlineWin(online.Players, online.MyKey, out int players);
        SaveStore.Save.RecordOnlineMatch(players);
        if (won) SaveStore.Save.RecordOnlineWin(players);
        SaveStore.WriteSave();
        AchievementService.Check();
    }

    /// <summary>The host picks what's next; the others can leave whenever they like.</summary>
    public void ShowResultButtons()
    {
        if (online == null || online.Phase != OnlinePhase.Results) return;
        if (online.IsHost) game.ShowOnlineCardButtons(online.StartMatch, "Play Again", online.BackToLobby, "Lobby");
        else game.ShowOnlineCardButtons(null, null, GameFlow.ToMainMenu, "Leave");
    }
}
