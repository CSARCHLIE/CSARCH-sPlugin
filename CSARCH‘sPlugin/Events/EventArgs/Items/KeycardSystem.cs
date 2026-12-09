using Exiled.API.Enums;
using Exiled.API.Features;
using Exiled.API.Features.Items;
using Exiled.Events.EventArgs.Player;
using System.Linq;

namespace CSARCHsPlugins.Events.EventArgs.Items
{
    /// <summary>
    /// Allows a player to use any qualifying keycard in their inventory without holding it.
    /// </summary>
    public class KeycardSystem
    {
        public KeycardSystem(Config config)
        {
            Config = config;
            if(!config.KeycardSystem.Enabled)
            {
                Log.Warn("KeycardSystem已禁用");
            }
        }

        public Config Config { get; }

        public void OnInteractingDoor(InteractingDoorEventArgs ev)
        {
            if (ev?.Player == null || ev.Door == null || ev.IsAllowed || !ev.CanInteract || ev.Door.IsLocked)
                return;

            if (HasMatchingKeycard(ev.Player, ev.Door.KeycardPermissions, ev.Door.RequireAllPermissions))
                ev.IsAllowed = true;
        }

        public void OnInteractingLocker(InteractingLockerEventArgs ev)
        {
            if (ev == null || ev.Player == null || ev.InteractingChamber == null || ev.IsAllowed)
                return;

            if (HasMatchingKeycard(ev.Player, ev.InteractingChamber.RequiredPermissions, true))
                ev.IsAllowed = true;
        }

        private static bool HasMatchingKeycard(
            Exiled.API.Features.Player player,
            KeycardPermissions requiredPermissions,
            bool requireAllPermissions)
        {
            return requiredPermissions != KeycardPermissions.None && player.Items
                .OfType<Keycard>()
                .Any(card => HasRequiredPermissions(
                    card.Permissions,
                    requiredPermissions,
                    requireAllPermissions));
        }

        private static bool HasRequiredPermissions(
            KeycardPermissions cardPermissions,
            KeycardPermissions requiredPermissions,
            bool requireAllPermissions)
        {
            return requireAllPermissions
                ? (cardPermissions & requiredPermissions) == requiredPermissions
                : (cardPermissions & requiredPermissions) != KeycardPermissions.None;
        }
    }
}
