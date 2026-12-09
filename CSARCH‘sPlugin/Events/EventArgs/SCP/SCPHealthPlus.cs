using Exiled.Events.EventArgs.Player;
using MEC;
using PlayerRoles;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CSARCHsPlugins.Events.EventArgs.SCP
{
    public class SCPHealthPlus
    {
        private readonly float recoveryDelaySeconds;
        private readonly float recoveryIntervalSeconds;
        private readonly float recoveryAmountPerInterval;
        private readonly float movementThresholdSquared;

        public SCPHealthPlus(Config config)
        {
            SCPHealthPlusConfig settings = config?.SCPHealthPlus;
            recoveryDelaySeconds = settings?.RecoveryDelaySeconds ?? 20f;
            recoveryIntervalSeconds = settings?.RecoveryIntervalSeconds ?? 0.2f;
            recoveryAmountPerInterval = settings?.RecoveryAmountPerInterval ?? 0.5f;
            movementThresholdSquared = settings?.MovementThresholdSquared ?? 0.01f;
        }

        private readonly Dictionary<global::Exiled.API.Features.Player, RecoveryState> recoveryStates =
            new Dictionary<global::Exiled.API.Features.Player, RecoveryState>();
        private CoroutineHandle recoveryLoop;

        public void Start()
        {
            if (!Timing.IsRunning(recoveryLoop))
                recoveryLoop = Timing.RunCoroutine(RecoveryLoop());
        }

        public void Stop()
        {
            if (Timing.IsRunning(recoveryLoop))
                Timing.KillCoroutines(recoveryLoop);

            Reset();
        }

        public void Reset() => recoveryStates.Clear();

        public void OnSpawned(SpawnedEventArgs ev) => RemovePlayer(ev?.Player);

        public void OnLeft(LeftEventArgs ev) => RemovePlayer(ev?.Player);

        private void RemovePlayer(global::Exiled.API.Features.Player player)
        {
            if (player != null)
                recoveryStates.Remove(player);
        }

        public void OnHurt(HurtEventArgs ev)
        {
            if (ev?.Player == null || ev.Player.Role.Team != Team.SCPs)
                return;

            float now = Time.realtimeSinceStartup;
            RecoveryState state = GetOrCreateState(ev.Player, now);
            state.LastDamageAt = now;
        }

        private IEnumerator<float> RecoveryLoop()
        {
            while (true)
            {
                float now = Time.realtimeSinceStartup;
                if (!Exiled.API.Features.Round.IsStarted || Exiled.API.Features.Round.IsEnded)
                {
                    yield return Timing.WaitForSeconds(recoveryIntervalSeconds);
                    continue;
                }

                foreach (global::Exiled.API.Features.Player player in global::Exiled.API.Features.Player.List.ToList())
                {
                    if (!player.IsConnected || !player.IsAlive || player.Role.Team != Team.SCPs)
                    {
                        recoveryStates.Remove(player);
                        continue;
                    }

                    RecoveryState state = GetOrCreateState(player, now);
                    Vector3 position = player.Position;

                    if ((position - state.StationaryPosition).sqrMagnitude > movementThresholdSquared)
                    {
                        state.StationarySince = now;
                        state.StationaryPosition = position;
                    }

                    if (now - state.LastDamageAt < recoveryDelaySeconds ||
                        now - state.StationarySince < recoveryDelaySeconds ||
                        player.Health >= player.MaxHealth)
                    {
                        continue;
                    }
                    player.Health = Math.Min(player.Health + recoveryAmountPerInterval, player.MaxHealth);
                }

                yield return Timing.WaitForSeconds(recoveryIntervalSeconds);
            }
        }

        private RecoveryState GetOrCreateState(global::Exiled.API.Features.Player player, float now)
        {
            if (!recoveryStates.TryGetValue(player, out RecoveryState state))
            {
                state = new RecoveryState(now, player.Position);
                recoveryStates.Add(player, state);
            }

            return state;
        }

        private sealed class RecoveryState
        {
            public float LastDamageAt { get; set; }
            public float StationarySince { get; set; }
            public Vector3 StationaryPosition { get; set; }

            public RecoveryState(float now, Vector3 position)
            {
                LastDamageAt = now;
                StationarySince = now;
                StationaryPosition = position;
            }
        }
    }
}
