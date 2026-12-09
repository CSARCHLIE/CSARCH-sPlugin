using CSARCHsPlugins.API.Enums;
using Exiled.API.Features;
using PlayerRoles;
using System.Linq;

namespace CSARCHsPlugins.Events.EventArgs.SCP
{
    public class SCP3114
    {
        private readonly Config config;

        public SCP3114(Config config)
        {
            this.config = config;
        }

        public void OnRoundStarted()
        {
            if (!config.SCP3114.Enabled)
                return;

            var players = global::Exiled.API.Features.Player.List
                .Where(player => player.IsConnected && player.IsVerified && !player.IsNPC)
                .ToList();
            if (players.Count < System.Math.Max(0, config.SCP3114.MinPlayersToReplace) ||
                players.Any(player => player.Role.Type == RoleTypeId.Scp3114))
                return;

            var candidates = players
                .Where(player => player.IsAlive && (player.Role.Team == Team.FoundationForces ||
                    player.Role.Team == Team.ClassD || player.Role.Team == Team.ChaosInsurgency))
                .ToList();

            if (candidates.Count == 0)
                return;

            var selectedPlayer = candidates[UnityEngine.Random.Range(0, candidates.Count)];

            selectedPlayer.Role.Set(RoleTypeId.Scp3114, Exiled.API.Enums.SpawnReason.RoundStart);

            if (selectedPlayer.Role.Type == RoleTypeId.Scp3114 && config.SCP3114.BroadcastDuration > 0 &&
                !string.IsNullOrWhiteSpace(config.SCP3114.BroadcastMessage))
            {
                Map.Broadcast(config.SCP3114.BroadcastDuration, config.SCP3114.BroadcastMessage);
            }
        }
    }
}
