using CSARCHsPlugins.API.Enums;
using Exiled.API.Enums;
using Exiled.API.Features;
using Exiled.Events.EventArgs.Player;
using Exiled.Events.EventArgs.Scp079;
using Exiled.Events.EventArgs.Server;
using MEC;
using PlayerRoles;
using System.Collections.Generic;
using UnityEngine;

namespace CSARCHsPlugins.Events.EventArgs.Server
{
    public class LightContainmentGuard
    {
        private readonly Config config;
        private CoroutineHandle unlockCoroutine;
        private bool elevatorAccessLocked;

        public LightContainmentGuard(Config config)
        {
            this.config = config;
        }

        public void OnRoundStarted()
        {
            if (!config.LightContainmentGuard.Enabled)
                return;

            Stop();
            float duration = config.LightContainmentGuard.DurationSeconds;
            if (float.IsNaN(duration) || float.IsInfinity(duration) || duration < 0f)
            {
                Log.Warn($"[{SystemType.LightContainmentGuard}] Invalid lock duration.");
                return;
            }
            duration -= (float)Round.ElapsedTime.TotalSeconds;
            if (duration <= 0f)
                return;

            elevatorAccessLocked = true;
            ApplyCheckpointLightColor(isLocked: true);
            BroadcastToScps(config.LightContainmentGuard.SCPBroadcastMessageLock);
            unlockCoroutine = Timing.RunCoroutine(UnlockAfterDelay(duration));
            Log.Info($"[{SystemType.LightContainmentGuard}] SCP elevator access locked for {duration} seconds");
        }

        public void OnInteractingElevator(InteractingElevatorEventArgs ev)
        {
            if (ev == null || ev.Player == null || !elevatorAccessLocked || !IsLightContainmentElevator(ev.Lift))
                return;

            if (ev.Player.Role.Team == Team.SCPs)
                ev.IsAllowed = false;
        }

        public void OnElevatorTeleporting(ElevatorTeleportingEventArgs ev)
        {
            if (ev == null || ev.Player == null || !elevatorAccessLocked || !IsLightContainmentElevator(ev.Lift))
                return;

            if (ev.Player.Role.Team == Team.SCPs)
                ev.IsAllowed = false;
        }

        private static bool IsLightContainmentElevator(Lift lift)
        {
            return lift != null && (lift.Type == ElevatorType.LczA || lift.Type == ElevatorType.LczB);
        }

        private void BroadcastToScps(string message)
        {
            ushort duration = config.LightContainmentGuard.SCPBroadcastDuration;
            if (duration == 0 || string.IsNullOrWhiteSpace(message))
                return;

            foreach (global::Exiled.API.Features.Player player in global::Exiled.API.Features.Player.List)
            {
                if (player != null && player.IsConnected && player.Role.Team == Team.SCPs)
                    player.Broadcast(duration, message);
            }
        }

        private void ApplyCheckpointLightColor(bool isLocked)
        {
            LightContainmentGuardConfig settings = config.LightContainmentGuard;
            if (!settings.LczHzChackPointLightColorOverride)
                return;

            string configuredColor = isLocked
                ? settings.LczHzChackPointLockColor
                : settings.LczHzChackPointUnlockColor;
            if (!ColorUtility.TryParseHtmlString(configuredColor ?? string.Empty, out Color color))
            {
                Log.Warn($"[{SystemType.LightContainmentGuard}] Invalid {(isLocked ? "locked" : "unlocked")} checkpoint light color '{configuredColor}'.");
                return;
            }

            foreach (Room room in Room.List)
            {
                if (room.Type == RoomType.LczCheckpointA || room.Type == RoomType.LczCheckpointB)
                    room.Color = color;
            }
        }

        public void Stop()
        {
            elevatorAccessLocked = false;
            ApplyCheckpointLightColor(isLocked: false);

            if (Timing.IsRunning(unlockCoroutine))
                Timing.KillCoroutines(unlockCoroutine);
        }

        public void OnRoundEnded(RoundEndedEventArgs ev) => Stop();

        private IEnumerator<float> UnlockAfterDelay(float delay)
        {
            if (delay > 0f)
                yield return Timing.WaitForSeconds(delay);

            elevatorAccessLocked = false;
            ApplyCheckpointLightColor(isLocked: false);
            BroadcastToScps(config.LightContainmentGuard.SCPBoradcastMessageUnlock);

            foreach (global::Exiled.API.Features.Player player in global::Exiled.API.Features.Player.List)
            {
                if (player == null || !player.IsConnected || player.Zone != ZoneType.LightContainment ||
                    player.Role.Team == Team.SCPs)
                    continue;

                if (config.LightContainmentGuard.BroadcastDuration > 0 &&
                    !string.IsNullOrWhiteSpace(config.LightContainmentGuard.BroadcastMessage))
                    player.Broadcast(config.LightContainmentGuard.BroadcastDuration, config.LightContainmentGuard.BroadcastMessage);
            }

            Log.Info($"[{SystemType.LightContainmentGuard}] SCP elevator access unlocked");
        }
    }
}
