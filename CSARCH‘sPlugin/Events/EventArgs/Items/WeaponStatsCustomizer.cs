using Exiled.API.Enums;
using Exiled.API.Features;
using Exiled.API.Features.Items;
using Exiled.Events.EventArgs.Player;
using System;
using System.Collections.Generic;
using System.Linq;
using InventorySystem.Items.Firearms.Modules;
using UnityEngine;

namespace CSARCHsPlugins.Events.EventArgs.Items
{
    public class WeaponStatsCustomizer
    {
        private readonly Dictionary<FirearmType, WeaponStatsOverride> weapons;
        private readonly HashSet<string> unsupportedWarnings = new HashSet<string>();
        private readonly Dictionary<Firearm, float> lastAcceptedShotAt = new Dictionary<Firearm, float>();
        private readonly Dictionary<Firearm, Dictionary<string, Action>> restoreActions =
            new Dictionary<Firearm, Dictionary<string, Action>>();

        public WeaponStatsCustomizer(WeaponStatsConfig config)
        {
            weapons = config?.Weapons ?? new Dictionary<FirearmType, WeaponStatsOverride>();

            foreach (KeyValuePair<FirearmType, WeaponStatsOverride> weapon in weapons)
            {
                WeaponStatsOverride settings = weapon.Value;
                if (settings == null || !settings.Enabled)
                    continue;

                if ((settings.Damage.HasValue && !IsFiniteNonNegative(settings.Damage)) ||
                    (settings.FireRate.HasValue && !IsValidFireInterval(settings.FireRate)) ||
                    (settings.Inaccuracy.HasValue && !IsFiniteNonNegative(settings.Inaccuracy)) ||
                    (settings.Penetration.HasValue && !IsValidPenetration(settings.Penetration)) ||
                    (settings.DamageFalloffDistance.HasValue && !IsFiniteNonNegative(settings.DamageFalloffDistance)) ||
                    (settings.RecoilAnimationTime.HasValue && !IsFiniteNonNegative(settings.RecoilAnimationTime)) ||
                    (settings.RecoilZAxis.HasValue && !IsValidOptionalFinite(settings.RecoilZAxis)) ||
                    (settings.RecoilFovKick.HasValue && !IsValidOptionalFinite(settings.RecoilFovKick)) ||
                    (settings.RecoilUpKick.HasValue && !IsValidOptionalFinite(settings.RecoilUpKick)) ||
                    (settings.RecoilSideKick.HasValue && !IsValidOptionalFinite(settings.RecoilSideKick)))
                {
                    Exiled.API.Features.Log.Warn($"[WeaponStats] Invalid numeric value in configuration for {weapon.Key}; invalid values will be ignored.");
                }
            }

            int enabledWeaponCount = weapons.Count(pair => pair.Value != null && pair.Value.Enabled);
            if (enabledWeaponCount == 0)
                Log.Warn("[WeaponStats] The system is enabled, but no firearm override is enabled. No weapon will be changed.");
            else
                Log.Info($"[WeaponStats] Loaded {enabledWeaponCount} enabled firearm override(s).");
        }

        public void ApplyExistingPlayers()
        {
            foreach (Exiled.API.Features.Player player in Exiled.API.Features.Player.List)
                ApplyPlayerWeapons(player);
        }

        public void OnRoundStarted()
        {
            ApplyExistingPlayers();
        }

        public void OnPlayerSpawned(SpawnedEventArgs ev)
        {
            if (ev?.Player == null)
                return;

            ApplyPlayerWeapons(ev.Player);
        }

        public void OnItemAdded(ItemAddedEventArgs ev)
        {
            Apply(ev?.Item as Firearm);
        }

        public void OnChangedItem(ChangedItemEventArgs ev)
        {
            Apply(ev?.Item as Firearm);
        }

        public void OnItemRemoved(ItemRemovedEventArgs ev)
        {
            Firearm firearm = ev?.Item as Firearm;
            if (firearm != null)
                lastAcceptedShotAt.Remove(firearm);
            Restore(firearm);
        }

        public void OnShooting(ShootingEventArgs ev)
        {
            Firearm firearm = ev?.Firearm;
            if (firearm == null || !ev.IsAllowed ||
                !weapons.TryGetValue(firearm.FirearmType, out WeaponStatsOverride settings) ||
                settings == null || !settings.Enabled ||
                !IsValidFireInterval(settings.FireRate))
                return;

            float now = Time.realtimeSinceStartup;
            if (lastAcceptedShotAt.TryGetValue(firearm, out float previous) &&
                now - previous < settings.FireRate.Value)
            {
                ev.IsAllowed = false;
                return;
            }

            lastAcceptedShotAt[firearm] = now;
        }

        public void Stop()
        {
            lastAcceptedShotAt.Clear();
            foreach (Firearm firearm in restoreActions.Keys.ToArray())
                Restore(firearm);
        }

        private void Restore(Firearm firearm)
        {
            if (firearm == null || !restoreActions.TryGetValue(firearm, out var actions))
                return;

            restoreActions.Remove(firearm);
            if (firearm.Base == null)
                return;

            foreach (Action restore in actions.Values)
            {
                try
                {
                    restore();
                }
                catch (Exception exception)
                {
                    Log.Error($"[WeaponStats] Could not restore {firearm.FirearmType}: {exception}");
                }
            }
        }

        private void ApplyPlayerWeapons(Exiled.API.Features.Player player)
        {
            if (player == null || !player.IsConnected)
                return;

            foreach (Firearm firearm in player.Items.OfType<Firearm>())
                Apply(firearm);
        }

        private void Apply(Firearm firearm)
        {
            if (firearm == null || !weapons.TryGetValue(firearm.FirearmType, out WeaponStatsOverride settings) ||
                settings == null || !settings.Enabled)
                return;

            if (firearm.HitscanHitregModule != null)
            {
                if (IsFiniteNonNegative(settings.Damage))
                    SetStat(firearm, nameof(settings.Damage), settings.Damage.Value, () => firearm.Damage, value => firearm.Damage = value);
                if (IsFiniteNonNegative(settings.Inaccuracy))
                    SetStat(firearm, nameof(settings.Inaccuracy), settings.Inaccuracy.Value, () => firearm.Inaccuracy, value => firearm.Inaccuracy = value);
                if (IsValidPenetration(settings.Penetration))
                    SetStat(firearm, nameof(settings.Penetration), settings.Penetration.Value, () => firearm.Penetration, value => firearm.Penetration = value);
                if (IsFiniteNonNegative(settings.DamageFalloffDistance))
                    SetStat(firearm, nameof(settings.DamageFalloffDistance), settings.DamageFalloffDistance.Value,
                        () => firearm.DamageFalloffDistance, value => firearm.DamageFalloffDistance = value);
            }
            else if (settings.Damage.HasValue || settings.Inaccuracy.HasValue ||
                     settings.Penetration.HasValue || settings.DamageFalloffDistance.HasValue)
            {
                WarnUnsupported(firearm.FirearmType, "hitscan statistics");
            }

            if (IsValidFireInterval(settings.FireRate))
            {
                var actionModule = firearm.AutomaticActionModule;
                if (actionModule != null && settings.FireRate.Value < actionModule.TimeBetweenShots)
                    WarnClientLimit(firearm.FirearmType);
            }

            if (HasRecoilOverride(settings))
            {
                var module = firearm.Base.Modules
                    .OfType<RecoilPatternModule>().FirstOrDefault();
                if (module == null)
                {
                    WarnUnsupported(firearm.FirearmType, "recoil");
                    return;
                }

                CameraShaking.RecoilSettings recoil = module.BaseRecoil;
                if (IsFiniteNonNegative(settings.RecoilAnimationTime))
                    recoil.AnimationTime = settings.RecoilAnimationTime.Value;
                if (IsValidOptionalFinite(settings.RecoilZAxis))
                    recoil.ZAxis = settings.RecoilZAxis.Value;
                if (IsValidOptionalFinite(settings.RecoilFovKick))
                    recoil.FovKick = settings.RecoilFovKick.Value;
                if (IsValidOptionalFinite(settings.RecoilUpKick))
                    recoil.UpKick = settings.RecoilUpKick.Value;
                if (IsValidOptionalFinite(settings.RecoilSideKick))
                    recoil.SideKick = settings.RecoilSideKick.Value;
                SetStat(firearm, nameof(Firearm.Recoil), recoil, () => firearm.Recoil, value => firearm.Recoil = value);
            }
        }

        private void SetStat<T>(Firearm firearm, string field, T value, Func<T> get, Action<T> set)
        {
            T previous = get();
            if (EqualityComparer<T>.Default.Equals(previous, value))
                return;

            set(value);
            if (!restoreActions.TryGetValue(firearm, out var actions))
            {
                actions = new Dictionary<string, Action>();
                restoreActions.Add(firearm, actions);
            }

            if (!actions.ContainsKey(field))
            {
                actions.Add(field, () =>
                {
                    if (EqualityComparer<T>.Default.Equals(get(), value))
                        set(previous);
                });
            }
        }

        private void WarnUnsupported(FirearmType type, string field)
        {
            if (unsupportedWarnings.Add($"{type}:{field}"))
                Log.Warn($"[WeaponStats] {type} does not support {field}. Override skipped.");
        }

        private void WarnClientLimit(FirearmType type)
        {
            if (unsupportedWarnings.Add($"{type}:client-fire-rate"))
                Log.Warn($"[WeaponStats] {type} fire_rate is faster than the native client rate; a server plugin cannot make the client shoot faster.");
        }

        private static bool HasRecoilOverride(WeaponStatsOverride settings)
        {
            return settings.RecoilAnimationTime.HasValue || settings.RecoilZAxis.HasValue ||
                settings.RecoilFovKick.HasValue || settings.RecoilUpKick.HasValue ||
                settings.RecoilSideKick.HasValue;
        }

        private static bool IsFiniteNonNegative(float? value)
        {
            return value.HasValue &&
                !float.IsNaN(value.Value) &&
                !float.IsInfinity(value.Value) &&
                value.Value >= 0f;
        }

        private static bool IsValidFireInterval(float? secondsPerShot) =>
            IsValidOptionalFinite(secondsPerShot) && secondsPerShot.Value > 0f;

        private static bool IsValidPenetration(float? value) => IsFiniteNonNegative(value) && value.Value <= 1f;

        private static bool IsValidOptionalFinite(float? value)
        {
            return value.HasValue &&
                !float.IsNaN(value.Value) &&
                !float.IsInfinity(value.Value);
        }
    }
}
