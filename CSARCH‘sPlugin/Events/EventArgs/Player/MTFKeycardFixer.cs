using InventorySystem.Items;
using CSARCHsPlugins.API.Enums;
using Exiled.Events.EventArgs.Player;
using PlayerRoles;
using System.Linq;

namespace CSARCHsPlugins.Events.EventArgs.Player
{
    public class MTFKeycardFixer
    {
        public void OnPlayerSpawned(SpawnedEventArgs ev)
        {
            var player = ev?.Player;
            if (player == null || !player.IsConnected || player.Role.Type != RoleTypeId.NtfPrivate)
                return;
            foreach (var item in player.Items.Where(item => item.Type == ItemType.KeycardMTFOperative).ToArray())
            {
                if (player.RemoveItem(item))
                    player.AddItem(ItemType.KeycardMTFPrivate);
            }
        }
    }
}
