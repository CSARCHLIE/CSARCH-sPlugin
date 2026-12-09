using Exiled.API.Features;
using Exiled.API.Extensions;
using Exiled.Events.EventArgs.Player;
using PlayerRoles;
using System.Linq;
using ExiledPlayer = Exiled.API.Features.Player;

namespace CSARCHsPlugins.Events.EventArgs.Player
{
    public class Keycardgive
    {
        private readonly Config config;

        public Keycardgive(Config config)
        {
            this.config = config;
        }

        public void OnPlayerSpawned(SpawnedEventArgs ev)
        {
            ExiledPlayer player = ev?.Player;
            if (player == null || !player.IsConnected || player.Role.Type != RoleTypeId.ClassD)
                return;

            GiveKeyCardConfig settings = config.GiveKeyCard;
            if (settings == null || !settings.GiveKeycard)
                return;

            if (!(settings.KeycardType.GetItemBase() is InventorySystem.Items.Keycards.KeycardItem))
            {
                Log.Warn($"[KeycardDistribution] Invalid keycard type {settings.KeycardType}.");
                return;
            }

            if (player.Items.Any(item => item.Type == settings.KeycardType))
                return;

            if (settings.ClearInventory)
                player.ClearInventory();

            if (player.AddItem(settings.KeycardType) == null ||
                !settings.BroadcastEnabled || settings.BroadcastDuration == 0)
                return;

            string message = string.IsNullOrEmpty(settings.BroadcastMessageTemplate)
                ? settings.BroadcastMessage : settings.BroadcastMessageTemplate;
            if (!string.IsNullOrWhiteSpace(message))
            {
                player.Broadcast(settings.BroadcastDuration, message
                    .Replace("{prefix}", settings.BroadcastPrefix ?? string.Empty)
                    .Replace("{player}", player.Nickname ?? string.Empty));
            }
        }
    }
}
