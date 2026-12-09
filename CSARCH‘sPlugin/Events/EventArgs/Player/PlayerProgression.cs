using System.Collections.Generic;
using System.Linq;
using CSARCHsPlugins.API.Progression;
using Exiled.API.Extensions;
using Exiled.API.Enums;
using Exiled.API.Features;
using Exiled.Events.EventArgs.Player;
using Exiled.Events.EventArgs.Server;
using PlayerRoles;

namespace CSARCHsPlugins.Events.EventArgs.Player
{
    internal sealed class PlayerProgression
    {
        private readonly SqlPlayerProgress store;
        private readonly HashSet<string> participants = new HashSet<string>();
        private bool activeRound;

        public PlayerProgression(SqlPlayerProgress store) => this.store = store;

        public void Start()
        {
            store.Start();
            foreach (Exiled.API.Features.Player player in Exiled.API.Features.Player.List)
                Track(player);

            if (Round.IsStarted && !Round.IsEnded)
                OnRoundStarted();
        }

        public void Stop() => store.Stop();

        public void OnVerified(VerifiedEventArgs ev) => Track(ev.Player);

        public void OnRoundStarted()
        {
            participants.Clear();
            activeRound = true;
            foreach (Exiled.API.Features.Player player in Exiled.API.Features.Player.List)
                MarkParticipant(player);
        }

        public void OnRestartingRound()
        {
            activeRound = false;
            participants.Clear();
        }

        public void OnSpawned(SpawnedEventArgs ev) => MarkParticipant(ev.Player);

        public void OnDied(DiedEventArgs ev)
        {
            if (!activeRound || !IsAccount(ev.Attacker) || !IsAccount(ev.Player) ||
                ev.Attacker.UserId == ev.Player.UserId)
                return;

            switch (RoleExtensions.GetTeam(ev.TargetOldRole))
            {
                case Team.SCPs:
                    store.Award(ev.Attacker.UserId, 10);
                    break;
                case Team.ClassD:
                case Team.Scientists:
                case Team.FoundationForces:
                case Team.ChaosInsurgency:
                    store.Award(ev.Attacker.UserId, 5);
                    break;
            }
        }

        public void OnEscaping(EscapingEventArgs ev)
        {
            if (!activeRound || !IsAccount(ev.Player) || ev.Player.Role.Type != RoleTypeId.FacilityGuard ||
                ev.Player.Role.ActiveTime.TotalSeconds < 10 || ev.EscapeScenario != EscapeScenario.None)
                return;

            // The stock escape zone has no scenario for facility guards.
            ev.NewRole = RoleTypeId.NtfPrivate;
            ev.IsAllowed = true;
        }

        public void OnEscaped(EscapedEventArgs ev)
        {
            if (!activeRound || !IsAccount(ev.Player))
                return;

            switch (ev.OldRole.Type)
            {
                case RoleTypeId.FacilityGuard:
                case RoleTypeId.ClassD:
                case RoleTypeId.Scientist:
                    store.Award(ev.Player.UserId, 20);
                    break;
            }
        }

        public void OnRoundEnded(RoundEndedEventArgs ev)
        {
            if (!activeRound)
                return;

            activeRound = false;
            foreach (string userId in Exiled.API.Features.Player.List.Where(IsAccount)
                .Select(player => player.UserId).Distinct())
            {
                if (participants.Contains(userId))
                    store.Award(userId, 3);
            }

            participants.Clear();
        }

        private void Track(Exiled.API.Features.Player player)
        {
            if (IsAccount(player))
                store.Track(player.UserId, player.Nickname);
        }

        private void MarkParticipant(Exiled.API.Features.Player player)
        {
            if (activeRound && IsAccount(player) && player.IsAlive)
                participants.Add(player.UserId);
        }

        private static bool IsAccount(Exiled.API.Features.Player player) =>
            player != null && player.IsConnected && player.IsVerified && !player.IsNPC &&
            !string.IsNullOrWhiteSpace(player.UserId);
    }
}
