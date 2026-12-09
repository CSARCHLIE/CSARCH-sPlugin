using Exiled.API.Enums;
using Exiled.API.Features.Items;
using Exiled.API.Features.Pickups;
using Exiled.Events.EventArgs.Player;
using MEC;
using System.Collections.Generic;
using System.Linq;
using ExiledPlayer = Exiled.API.Features.Player;

namespace CSARCHsPlugins.Events.EventArgs.Server
{
    public class InfiniteAmmo
    {
        private readonly Config config;
        private readonly Dictionary<ExiledPlayer, ReserveGrant> grants = new Dictionary<ExiledPlayer, ReserveGrant>();

        public InfiniteAmmo(Config config)
        {
            this.config = config;
        }

        public void OnRoundStarted()
        {
            if (!config.InfiniteAmmo.Enabled || config.InfiniteAmmo.ExcludedWeapons?.Count > 0)
                return;

            foreach (AmmoPickup pickup in AmmoPickup.List.ToList())
            {
                if (!pickup.InUse && GetReserveAmmo(pickup.AmmoType) > 0)
                    pickup.Destroy();
            }
        }

        public void OnReloadingWeapon(ReloadingWeaponEventArgs ev)
        {
            ExiledPlayer player = ev?.Player;
            Firearm firearm = ev?.Firearm;
            if (player == null || !ev.IsAllowed || !CanSupply(player, firearm))
                return;

            if (firearm.MagazineAmmo >= firearm.MaxMagazineAmmo)
                return;

            AmmoType type = firearm.AmmoType;
            ushort reserve = GetReserveAmmo(type);
            if (grants.TryGetValue(player, out ReserveGrant grant) &&
                (grant.Firearm != firearm || grant.IsReloadGrant))
                return;

            ushort current = player.GetAmmo(type);
            if (current >= reserve)
                return;

            ushort original = grant == null ? current : (ushort)System.Math.Max(0, current - 1);
            grant = new ReserveGrant(type, original, firearm) { IsReloadGrant = true };
            grants[player] = grant;
            player.SetAmmo(type, reserve);
            grant.Watcher = Timing.RunCoroutine(WatchReload(player, grant));
        }

        public void OnReloadedWeapon(ReloadedWeaponEventArgs ev)
        {
            if (ev?.Player != null && grants.TryGetValue(ev.Player, out ReserveGrant grant) &&
                grant.IsReloadGrant && grant.Firearm == ev.Firearm)
                RefreshHeldWeapon(ev.Player);
        }

        public void OnPlayerSpawned(SpawnedEventArgs ev) => EndGrant(ev?.Player, restoreReserve: false);

        public void OnLeft(LeftEventArgs ev) => EndGrant(ev?.Player, restoreReserve: false);

        public void OnDying(DyingEventArgs ev)
        {
            if (ev?.IsAllowed == true)
                EndGrant(ev.Player, restoreReserve: true);
        }

        public void OnChangedItem(ChangedItemEventArgs ev) => RefreshHeldWeapon(ev?.Player);

        public void OnItemAdded(ItemAddedEventArgs ev)
        {
            if (ev?.Item is Firearm firearm && IsExcluded(firearm))
                RefreshHeldWeapon(ev.Player);
        }

        public void OnItemRemoved(ItemRemovedEventArgs ev)
        {
            if (ev?.Item is Firearm firearm && IsExcluded(firearm))
                RefreshHeldWeapon(ev.Player);
        }

        public void OnDroppedAmmo(DroppedAmmoEventArgs ev)
        {
            if (ev?.Player != null && !grants.ContainsKey(ev.Player))
                RefreshHeldWeapon(ev.Player);
        }

        public void OnDroppingAmmo(DroppingAmmoEventArgs ev)
        {
            if (ev?.Player == null || !grants.TryGetValue(ev.Player, out ReserveGrant grant) || grant.Type != ev.AmmoType)
                return;

            ushort current = ev.Player.GetAmmo(grant.Type);
            if (grant.IsReloadGrant || ev.Amount >= current)
                ev.IsAllowed = false;
        }

        public void ApplyExistingPlayers()
        {
            foreach (ExiledPlayer player in ExiledPlayer.List)
                RefreshHeldWeapon(player);
        }

        public void Stop()
        {
            foreach (ExiledPlayer player in grants.Keys.ToArray())
                EndGrant(player, restoreReserve: true);
        }

        private IEnumerator<float> WatchReload(ExiledPlayer player, ReserveGrant grant)
        {
            yield return Timing.WaitForSeconds(0.1f);
            while (player.IsConnected && player.IsAlive &&
                player.CurrentItem == grant.Firearm && grant.Firearm.IsReloading)
                yield return Timing.WaitForSeconds(0.1f);

            RefreshHeldWeapon(player, cancelWatcher: false);
        }

        private void RefreshHeldWeapon(ExiledPlayer player, bool cancelWatcher = true)
        {
            EndGrant(player, restoreReserve: true, cancelWatcher: cancelWatcher);
            if (player == null || !player.IsConnected || !player.IsAlive ||
                !(player.CurrentItem is Firearm firearm) || !CanSupply(player, firearm))
                return;

            AmmoType type = firearm.AmmoType;
            if (player.GetAmmo(type) != 0)
                return;

            // Native reload validation runs before the reload event and requires reserve ammo.
            grants.Add(player, new ReserveGrant(type, 0, firearm));
            player.SetAmmo(type, 1);
        }

        private void EndGrant(ExiledPlayer player, bool restoreReserve, bool cancelWatcher = true)
        {
            if (player == null || !grants.TryGetValue(player, out ReserveGrant grant))
                return;

            grants.Remove(player);
            if (cancelWatcher && Timing.IsRunning(grant.Watcher))
                Timing.KillCoroutines(grant.Watcher);

            if (!restoreReserve || !player.IsConnected)
                return;

            ushort current = player.GetAmmo(grant.Type);
            if (grant.IsReloadGrant && current > grant.Original)
                player.SetAmmo(grant.Type, grant.Original);
            else if (!grant.IsReloadGrant && current > 0)
                player.SetAmmo(grant.Type, (ushort)(current - 1));
        }

        private bool CanSupply(ExiledPlayer player, Firearm firearm)
        {
            if (!player.IsAlive || !config.InfiniteAmmo.Enabled || firearm?.PrimaryMagazine == null || IsExcluded(firearm))
                return false;

            AmmoType type = firearm.AmmoType;
            return GetReserveAmmo(type) > 0 && !player.Items.OfType<Firearm>().Any(other =>
                IsExcluded(other) && other.PrimaryMagazine != null && other.AmmoType == type);
        }

        private bool IsExcluded(Firearm firearm) => config.InfiniteAmmo.ExcludedWeapons?.Contains(firearm.Type) == true;

        private static ushort GetReserveAmmo(AmmoType ammoType)
        {
            switch (ammoType)
            {
                case AmmoType.Nato9: return 60;
                case AmmoType.Nato556: return 120;
                case AmmoType.Nato762: return 100;
                case AmmoType.Ammo12Gauge: return 16;
                case AmmoType.Ammo44Cal: return 8;
                default: return 0;
            }
        }

        private sealed class ReserveGrant
        {
            public readonly AmmoType Type;
            public readonly ushort Original;
            public readonly Firearm Firearm;
            public CoroutineHandle Watcher;
            public bool IsReloadGrant;

            public ReserveGrant(AmmoType type, ushort original, Firearm firearm)
            {
                Type = type;
                Original = original;
                Firearm = firearm;
            }
        }
    }
}
