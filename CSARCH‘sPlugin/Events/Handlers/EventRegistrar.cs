using CSARCHsPlugins.API.Progression;
using System.IO;
using CSARCHsPlugins.API.Enums;
using CSARCHsPlugins.API.UI;
using CSARCHsPlugins.API.Commands;
using CSARCHsPlugins.Events.EventArgs.Items;
using CSARCHsPlugins.Events.EventArgs.Player;
using CSARCHsPlugins.Events.EventArgs.SCP;
using CSARCHsPlugins.Events.EventArgs.Server;
using Exiled.Events.Handlers;
using Exiled.Events.Features;
using System;
using System.Collections.Generic;
using Log = Exiled.API.Features.Log;
using Scp079Handler = Exiled.Events.Handlers.Scp079;

namespace CSARCHsPlugins.Events.Handlers
{
    public class EventRegistrar
    {
        private readonly Keycardgive keycardgive;
        private readonly InfiniteAmmo infiniteAmmo;
        private readonly Cleaner cleaner;
        private readonly SCP207Yes scp207Yes;
        private readonly MTFKeycardFixer mtfKeycardFixer;
        private readonly KeycardSystem keycardSystem;
        private readonly SCP3114 scp3114;
        private readonly SCPHealthPlus scpHealthPlus;
        private readonly PlayerNameDisplay playernameDisplay;
        private readonly PlayerProgression playerProgression;
        private readonly DatabasePlayerAssignments databaseAssignments;
        private readonly LightContainmentGuard lightContainmentGuard;
        private readonly WeaponStatsCustomizer weaponStatsCustomizer;
        private readonly PreRoundLobby preRoundLobby;
        private readonly Lcz15min lcz15min;
        private readonly bool consoleChatEnabled;
        private readonly Stack<Action> cleanup = new Stack<Action>();
        private bool isRegistered;

        public EventRegistrar(Config config)
        {
            if (config.GiveKeyCard?.GiveKeycard == true)
            {
                keycardgive = new Keycardgive(config);
                Log.Info($"[{SystemType.KeycardDistribution}] Loaded");
            }

            if (config.InfiniteAmmo?.Enabled == true)
            {
                infiniteAmmo = new InfiniteAmmo(config);
                Log.Info($"[{SystemType.InfiniteAmmo}] Loaded");
            }

            if (config.Cleaner?.Enabled == true)
            {
                cleaner = new Cleaner(config);
                Log.Info($"[{SystemType.Cleaner}] Loaded");
            }

            if (config.SCP207?.Enabled == true)
            {
                scp207Yes = new SCP207Yes(config);
                Log.Info($"[{SystemType.SCP207System}] Loaded");
            }

            if (config.MTFKeycard?.Enabled == true)
            {
                mtfKeycardFixer = new MTFKeycardFixer();
                Log.Info($"[{SystemType.MTFKeycardFixer}] Loaded");
            }

            if (config.KeycardSystem?.Enabled == true)
            {
                keycardSystem = new KeycardSystem(config);
                Log.Info($"[{SystemType.KeycardSystem}] Loaded");
            }

            if (config.SCP3114?.Enabled == true)
            {
                scp3114 = new SCP3114(config);
                Log.Info($"[{SystemType.SCP3114Generator}] Loaded");
            }

            if (config.SCPHealthPlus?.Enabled == true)
            {
                scpHealthPlus = new SCPHealthPlus(config);
                Log.Info($"[{SystemType.SCPHealthPlus}] Loaded");
            }

            SqlPlayerProgress progress = null;
            if (config.PlayerProgression != null)
            {
                string outbox = Path.Combine(Exiled.API.Features.Paths.Configs, "CSARCH.PlayerProgression",
                    Exiled.API.Features.Server.Port.ToString());
                progress = new SqlPlayerProgress(config.PlayerProgression, outbox);
                playerProgression = new PlayerProgression(progress);
                databaseAssignments = new DatabasePlayerAssignments(progress, config.PlayerProgression);
            }

            if (config.PlayerNameDisplay?.Enabled == true)
            {
                playernameDisplay = new PlayerNameDisplay(config.PlayerNameDisplay, progress);
                Log.Info($"[{SystemType.PlayerNameDisplay}] Loaded");
            }

            if (config.LightContainmentGuard?.Enabled == true)
            {
                lightContainmentGuard = new LightContainmentGuard(config);
                Log.Info($"[{SystemType.LightContainmentGuard}] Loaded");
            }

            if (config.WeaponStats?.Enabled == true)
            {
                weaponStatsCustomizer = new WeaponStatsCustomizer(config.WeaponStats);
                Log.Info($"[{SystemType.WeaponStats}] Loaded");
            }

            if (config.PreRoundLobby?.Enabled == true)
            {
                preRoundLobby = new PreRoundLobby(config.PreRoundLobby);
                Log.Info($"[{SystemType.PreRoundLobby}] Loaded");
            }

            if (config.Lcz15min?.IsEnabled == true)
            {
                lcz15min = new Lcz15min(config.Lcz15min);
                Log.Info("[LCZ15Min] Loaded");
            }

            consoleChatEnabled = config.ConsoleChat?.Enabled == true;
            if (consoleChatEnabled)
            {
                ConsoleChat.Configure(config.ConsoleChat);
                Log.Info($"[{SystemType.ConsoleChat}] Loaded");
            }
        }

        public void Register()
        {
            if (isRegistered)
                return;

            isRegistered = true;
            if (keycardgive != null)
                Subscribe(Player.Spawned, keycardgive.OnPlayerSpawned);
            if (infiniteAmmo != null)
            {
                cleanup.Push(infiniteAmmo.Stop);
                Subscribe(Server.RoundStarted, infiniteAmmo.OnRoundStarted);
                Subscribe(Player.Spawned, infiniteAmmo.OnPlayerSpawned);
                Subscribe(Player.ReloadingWeapon, infiniteAmmo.OnReloadingWeapon);
                Subscribe(Player.ReloadedWeapon, infiniteAmmo.OnReloadedWeapon);
                Subscribe(Player.Left, infiniteAmmo.OnLeft);
                Subscribe(Player.Dying, infiniteAmmo.OnDying);
                Subscribe(Player.ChangedItem, infiniteAmmo.OnChangedItem);
                Subscribe(Player.ItemAdded, infiniteAmmo.OnItemAdded);
                Subscribe(Player.ItemRemoved, infiniteAmmo.OnItemRemoved);
                Subscribe(Player.DroppingAmmo, infiniteAmmo.OnDroppingAmmo);
                Subscribe(Player.DroppedAmmo, infiniteAmmo.OnDroppedAmmo);
                Subscribe(Server.RestartingRound, infiniteAmmo.Stop);
                infiniteAmmo.ApplyExistingPlayers();
            }
            if (mtfKeycardFixer != null)
                Subscribe(Player.Spawned, mtfKeycardFixer.OnPlayerSpawned);
            if (cleaner != null)
            {
                cleanup.Push(cleaner.Stop);
                Subscribe(Server.RoundStarted, cleaner.Start);
                Subscribe(Server.RoundEnded, cleaner.OnRoundEnded);
                Subscribe(Server.RestartingRound, cleaner.Stop);
                if (Exiled.API.Features.Round.IsStarted && !Exiled.API.Features.Round.IsEnded)
                    cleaner.Start();
            }
            if (scp207Yes != null)
                Subscribe(Player.Hurting, scp207Yes.OnHurting);
            if (keycardSystem != null)
            {
                Subscribe(Player.InteractingDoor, keycardSystem.OnInteractingDoor);
                Subscribe(Player.InteractingLocker, keycardSystem.OnInteractingLocker);
            }
            if (scp3114 != null)
                Subscribe(Server.AllPlayersSpawned, scp3114.OnRoundStarted);
            if (scpHealthPlus != null)
            {
                cleanup.Push(scpHealthPlus.Stop);
                Subscribe(Player.Hurt, scpHealthPlus.OnHurt);
                Subscribe(Player.Spawned, scpHealthPlus.OnSpawned);
                Subscribe(Player.Left, scpHealthPlus.OnLeft);
                Subscribe(Server.RestartingRound, scpHealthPlus.Reset);
            }
            if (playerProgression != null)
            {
                cleanup.Push(playerProgression.Stop);
                Subscribe(Player.Verified, playerProgression.OnVerified);
                Subscribe(Player.Spawned, playerProgression.OnSpawned);
                Subscribe(Player.Died, playerProgression.OnDied);
                Subscribe(Player.Escaping, playerProgression.OnEscaping);
                Subscribe(Player.Escaped, playerProgression.OnEscaped);
                Subscribe(Server.RoundStarted, playerProgression.OnRoundStarted);
                Subscribe(Server.RoundEnded, playerProgression.OnRoundEnded);
                Subscribe(Server.RestartingRound, playerProgression.OnRestartingRound);
                playerProgression.Start();
                cleanup.Push(databaseAssignments.Stop);
                Subscribe(Player.Left, databaseAssignments.OnLeft);
                databaseAssignments.Start();
            }
            if (playernameDisplay != null)
            {
                cleanup.Push(playernameDisplay.Stop);
                Subscribe(Player.Left, playernameDisplay.OnLeft);
                playernameDisplay.Start();
            }
            if (lightContainmentGuard != null)
            {
                cleanup.Push(lightContainmentGuard.Stop);
                Subscribe(Server.RoundStarted, lightContainmentGuard.OnRoundStarted);
                Subscribe(Server.RoundEnded, lightContainmentGuard.OnRoundEnded);
                Subscribe(Server.RestartingRound, lightContainmentGuard.Stop);
                Subscribe(Player.InteractingElevator, lightContainmentGuard.OnInteractingElevator);
                Subscribe(Scp079Handler.ElevatorTeleporting, lightContainmentGuard.OnElevatorTeleporting);
                if (Exiled.API.Features.Round.IsStarted && !Exiled.API.Features.Round.IsEnded)
                    lightContainmentGuard.OnRoundStarted();
            }
            if (weaponStatsCustomizer != null)
            {
                cleanup.Push(weaponStatsCustomizer.Stop);
                Subscribe(Server.RoundStarted, weaponStatsCustomizer.OnRoundStarted);
                Subscribe(Player.Spawned, weaponStatsCustomizer.OnPlayerSpawned);
                Subscribe(Player.ItemAdded, weaponStatsCustomizer.OnItemAdded);
                Subscribe(Player.ItemRemoved, weaponStatsCustomizer.OnItemRemoved);
                Subscribe(Player.Shooting, weaponStatsCustomizer.OnShooting);
                Subscribe(Player.ChangedItem, weaponStatsCustomizer.OnChangedItem);
                Subscribe(Server.RestartingRound, weaponStatsCustomizer.Stop);
                weaponStatsCustomizer.ApplyExistingPlayers();
            }
            if (preRoundLobby != null)
            {
                cleanup.Push(preRoundLobby.Stop);
                Subscribe(Server.WaitingForPlayers, preRoundLobby.OnWaitingForPlayers);
                Subscribe(Server.RoundStarting, preRoundLobby.OnRoundStarting);

                Type roleAssignerType = typeof(PlayerRoles.RoleAssign.RoleAssigner);
                System.Reflection.FieldInfo beforePlayersSpawnedField = roleAssignerType.GetField(
                    "OnBeforePlayersSpawned",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

                if (beforePlayersSpawnedField != null)
                {
                    Action beforePlayersSpawned = preRoundLobby.OnBeforePlayersSpawned;
                    Action handlers = (Action)beforePlayersSpawnedField.GetValue(null);
                    beforePlayersSpawnedField.SetValue(null, (Action)Delegate.Combine(handlers, beforePlayersSpawned));
                    cleanup.Push(() =>
                    {
                        Action remainingHandlers = (Action)beforePlayersSpawnedField.GetValue(null);
                        beforePlayersSpawnedField.SetValue(null, (Action)Delegate.Remove(remainingHandlers, beforePlayersSpawned));
                    });
                }

                Subscribe(Server.RestartingRound, preRoundLobby.Stop);
                Subscribe(Player.Left, preRoundLobby.OnLeft);
                Subscribe(Player.Verified, preRoundLobby.OnVerified);
                if (Exiled.API.Features.Round.IsLobby)
                    preRoundLobby.OnWaitingForPlayers();
            }

            if (consoleChatEnabled)
            {
                cleanup.Push(ConsoleChat.Clear);
                Subscribe(Player.Verified, ConsoleChat.OnVerified);
                Subscribe(Player.Left, ConsoleChat.OnLeft);
                Subscribe(Server.RestartingRound, ConsoleChat.ResetMessages);
                ConsoleChat.Start();
            }

            if (lcz15min != null)
            {
                lcz15min.Initialize();
                cleanup.Push(lcz15min.Stop);
                Subscribe(Server.WaitingForPlayers, lcz15min.OnWaitingForPlayers);
                Subscribe(Server.RoundStarted, lcz15min.OnRoundStarted);
                Subscribe(Server.RoundEnded, lcz15min.OnRoundEnded);
                Subscribe(Server.RestartingRound, lcz15min.OnRestartingRound);
                if (Exiled.API.Features.Round.IsStarted && !Exiled.API.Features.Round.IsEnded)
                    Log.Warn("[LCZ15Min] Loaded during an active round; timing changes will begin next round.");
            }

            if (scpHealthPlus != null)
                scpHealthPlus.Start();
        }

        public void Unregister()
        {
            isRegistered = false;
            while (cleanup.Count > 0)
            {
                try
                {
                    cleanup.Pop().Invoke();
                }
                catch (Exception exception)
                {
                    Log.Error($"[EventRegistrar] Cleanup failed: {exception}");
                }
            }
        }

        private void Subscribe(Event source, CustomEventHandler handler)
        {
            cleanup.Push(() => source.Unsubscribe(handler));
            source.Subscribe(handler);
        }

        private void Subscribe<T>(Event<T> source, CustomEventHandler<T> handler)
        {
            cleanup.Push(() => source.Unsubscribe(handler));
            source.Subscribe(handler);
        }
    }
}
