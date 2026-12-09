using Exiled.API.Features;
using Exiled.Events.EventArgs.Player;
using MEC;
using PlayerRoles;
using System;
using CSARCHsPlugins.API.UI;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ExiledPlayer = Exiled.API.Features.Player;

namespace CSARCHsPlugins.Events.EventArgs.Server
{
    public class PreRoundLobby
    {
        private readonly RueHint countdownHint = new RueHint("csarch_lobby_countdown");
        private const float CountdownRefreshIntervalSeconds = 1f;
        private readonly PreRoundLobbyConfig config;
        private readonly Dictionary<ExiledPlayer, float> roleRefreshAt = new Dictionary<ExiledPlayer, float>();
        private readonly HashSet<ExiledPlayer> positionedPlayers = new HashSet<ExiledPlayer>();
        private readonly HashSet<ExiledPlayer> lobbyPlayers = new HashSet<ExiledPlayer>();
        private CoroutineHandle countdown;
        private bool isWaiting;
        private bool spectatorPhase;
        private int remainingSeconds = -1;
        private GameObject hiddenStartRound;
        private Vector3 originalScale;

        public PreRoundLobby(PreRoundLobbyConfig config)
        {
            this.config = config;
        }

        public void OnWaitingForPlayers()
        {
            Stop();
            isWaiting = true;
            countdown = Timing.RunCoroutine(CountdownLoop());
        }

        public void OnVerified(VerifiedEventArgs ev)
        {
            if (isWaiting && Round.IsLobby)
                ApplyPlayerLobbyState(ev?.Player);
        }

        public void OnLeft(LeftEventArgs ev)
        {
            if (ev?.Player == null)
                return;

            roleRefreshAt.Remove(ev.Player);
            positionedPlayers.Remove(ev.Player);
            lobbyPlayers.Remove(ev.Player);
            countdownHint.Remove(ev.Player);
        }

        // Release lobby roles before ForceRoundStart changes the round state. The
        // native role assigner only considers spectators when choosing players.
        public void OnRoundStarting(Exiled.Events.EventArgs.Server.RoundStartingEventArgs ev)
        {
            if (ev.IsAllowed)
                Finish(resetRoles: true);
        }

        public void OnBeforePlayersSpawned() => Finish(resetRoles: true);

        public void Stop() => Finish(resetRoles: Round.IsLobby);

        private void Finish(bool resetRoles)
        {
            if (!isWaiting)
                return;

            isWaiting = false;
            Timing.KillCoroutines(countdown);
            RestoreNativeCountdown();
            remainingSeconds = -1;
            spectatorPhase = false;
            roleRefreshAt.Clear();
            positionedPlayers.Clear();

            ExiledPlayer[] players = lobbyPlayers.ToArray();
            lobbyPlayers.Clear();
            foreach (ExiledPlayer player in players)
            {
                try
                {
                    if (resetRoles && player.IsConnected && player.IsAlive && player.Role.Type == config.Role)
                        player.Role.Set(RoleTypeId.Spectator, Exiled.API.Enums.SpawnReason.RoundStart);
                }
                catch (Exception exception)
                {
                    Log.Error($"[PreRoundLobby] Failed to release a lobby role: {exception}");
                }

                try
                {
                    countdownHint.Remove(player);
                }
                catch (Exception exception)
                {
                    Log.Error($"[PreRoundLobby] Failed to remove a countdown hint: {exception}");
                }
            }
        }

        private IEnumerator<float> CountdownLoop()
        {
            float nextCountdownRefreshAt = 0f;
            while (isWaiting && Round.IsLobby)
            {
                float now = Time.realtimeSinceStartup;
                if (now >= nextCountdownRefreshAt)
                {
                    remainingSeconds = GameCore.RoundStart.singleton != null ? Round.LobbyWaitingTime : -1;
                    if (remainingSeconds >= 0)
                    {
                        spectatorPhase = config.SpectatorCountdownThreshold > 0 &&
                            remainingSeconds <= config.SpectatorCountdownThreshold;
                    }

                    nextCountdownRefreshAt = now + CountdownRefreshIntervalSeconds;
                }

                if (config.HideNativeCountdown)
                    HideNativeCountdown();

                foreach (ExiledPlayer player in ExiledPlayer.List)
                    ApplyPlayerLobbyState(player);

                float interval = IsFinite(config.UpdateInterval) ? Math.Max(0.05f, config.UpdateInterval) : 0.2f;
                yield return Timing.WaitForSeconds(interval);
            }
        }

        private void ApplyPlayerLobbyState(ExiledPlayer player)
        {
            if (player == null || !player.IsConnected || !player.IsVerified || player.IsNPC)
                return;

            lobbyPlayers.Add(player);
            AddCountdown(player);
            float now = Time.realtimeSinceStartup;
            if (roleRefreshAt.TryGetValue(player, out float refreshAt))
            {
                if (now < refreshAt)
                    return;
                roleRefreshAt.Remove(player);
            }

            RoleTypeId targetRole = spectatorPhase ? RoleTypeId.Spectator : config.Role;
            if (!Enum.IsDefined(typeof(RoleTypeId), targetRole) ||
                targetRole == RoleTypeId.None || targetRole == RoleTypeId.Destroyed)
                targetRole = RoleTypeId.Spectator;

            if (player.Role.Type != targetRole)
            {
                positionedPlayers.Remove(player);
                roleRefreshAt[player] = now + (IsFinite(config.RoleRefreshDelay)
                    ? Math.Max(0.05f, config.RoleRefreshDelay) : 0.2f);
                player.Role.Set(targetRole, Exiled.API.Enums.SpawnReason.LateJoin);
                return;
            }

            if (player.IsAlive && IsFinite(config.XPosition) && IsFinite(config.YPosition) &&
                IsFinite(config.ZPosition) && positionedPlayers.Add(player))
            {
                player.Position = new Vector3(config.XPosition, config.YPosition, config.ZPosition);
            }
        }

        private void AddCountdown(ExiledPlayer player)
        {
            string text = (config.CountdownText ?? string.Empty)
                .Replace("{time}", remainingSeconds < 0 ? "--" : remainingSeconds.ToString());
            countdownHint.Set(player, text, RueHint.FromLegacyY(config.HintYPosition), config.HintXPosition);
        }

        private void HideNativeCountdown()
        {
            GameObject startRound = GameObject.Find("StartRound");
            if (startRound == null || startRound == hiddenStartRound)
                return;

            RestoreNativeCountdown();
            hiddenStartRound = startRound;
            originalScale = startRound.transform.localScale;
            startRound.transform.localScale = Vector3.zero;
        }

        private void RestoreNativeCountdown()
        {
            if (hiddenStartRound != null)
                hiddenStartRound.transform.localScale = originalScale;
            hiddenStartRound = null;
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
