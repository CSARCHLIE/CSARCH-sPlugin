using System;
using System.Collections.Generic;
using System.Linq;
using Exiled.API.Features;
using ExiledServer = Exiled.API.Features.Server;
using Exiled.Events.EventArgs.Player;
using MEC;
using CSARCHsPlugins.API.Progression;
using CentralAuth;

namespace CSARCHsPlugins.Events.EventArgs.Player
{
    internal sealed class DatabasePlayerAssignments
    {
        private readonly SqlPlayerProgress store;
        private readonly bool badgesEnabled;
        private readonly HashSet<string> allowedGroups;
        private readonly Dictionary<Exiled.API.Features.Player, Applied> applied =
            new Dictionary<Exiled.API.Features.Player, Applied>();
        private CoroutineHandle loop;

        public DatabasePlayerAssignments(SqlPlayerProgress store, PlayerProgressionConfig config)
        {
            this.store = store;
            badgesEnabled = config.DatabaseBadgesEnabled;
            allowedGroups = new HashSet<string>(config.AllowedDatabaseRemoteAdminGroups ??
                Enumerable.Empty<string>(), StringComparer.Ordinal);
        }

        public void Start() => loop = Timing.RunCoroutine(Synchronize());

        public void Stop()
        {
            Timing.KillCoroutines(loop);
            foreach (var entry in applied)
            {
                if (entry.Key.IsConnected)
                {
                    ClearBadge(entry.Key, entry.Value);
                    ClearGroup(entry.Key, entry.Value);
                }
            }

            applied.Clear();
        }

        public void OnLeft(LeftEventArgs ev) => applied.Remove(ev.Player);

        private IEnumerator<float> Synchronize()
        {
            int tick = 0;
            while (true)
            {
                foreach (Exiled.API.Features.Player player in Exiled.API.Features.Player.List)
                {
                    if (!player.IsConnected || !player.IsVerified || player.IsNPC)
                        continue;

                    if (tick == 0)
                        store.Track(player.UserId, player.Nickname);

                    Apply(player);
                }

                tick = (tick + 1) % 5;
                yield return Timing.WaitForSeconds(1f);
            }
        }

        private void Apply(Exiled.API.Features.Player player)
        {
            SqlPlayerProgress.Snapshot profile = PlayerAuthenticationManager.OnlineMode &&
                SqlPlayerProgress.TryGetSteam64(player.UserId, out _) ? store.GetFreshProfile(player.UserId) : null;
            UserGroup desiredGroup = GetAllowedGroup(profile?.RemoteAdminGroup);
            string badge = badgesEnabled ? ValidBadge(profile?.BadgeText) : null;

            if (!applied.TryGetValue(player, out Applied state))
            {
                if (desiredGroup == null && badge == null)
                    return;

                applied.Add(player, state = new Applied());
            }

            bool hasLocalGroup = ExiledServer.PermissionsHandler?.Members.ContainsKey(player.UserId) == true;
            if (state.Group != null && (hasLocalGroup || !ReferenceEquals(state.Group, desiredGroup) ||
                !ReferenceEquals(player.Group, state.Group)))
            {
                ClearBadge(player, state);
                ClearGroup(player, state);
            }

            if (!hasLocalGroup && player.Group == null && !player.RemoteAdminAccess && desiredGroup != null)
            {
                ClearBadge(player, state);
                player.Group = desiredGroup;
                if (ReferenceEquals(player.Group, desiredGroup))
                {
                    state.Group = desiredGroup;
                    if (!player.RemoteAdminAccess)
                        player.ReferenceHub.serverRoles.FinalizeSetGroup();
                    Log.Info($"[PlayerProgression] DB remote admin granted: {player.UserId} / {profile.RemoteAdminGroup}");
                }
            }

            string color = profile?.BadgeColor?.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(color) || !player.ReferenceHub.serverRoles.NamedColors.Any(c => c.Name == color))
                color = "default";

            bool canSetBadge = badge != null && !player.BadgeHidden && player.GlobalBadge == null &&
                !hasLocalGroup && (state.Group != null || (player.Group == null && !player.RemoteAdminAccess));

            if (state.Badge != null && (!canSetBadge || badge != state.Badge || color != state.Color))
                ClearBadge(player, state);

            if (canSetBadge && state.Badge == null &&
                (string.IsNullOrEmpty(player.RankName) || player.RankName == state.Group?.BadgeText))
            {
                state.PreviousBadge = player.RankName;
                state.PreviousColor = player.RankColor;
                player.RankColor = color;
                player.RankName = badge;
                state.Badge = badge;
                state.Color = color;
            }

            if (state.Badge == null && state.Group == null)
                applied.Remove(player);
        }

        private UserGroup GetAllowedGroup(string name)
        {
            if (string.IsNullOrEmpty(name) || !allowedGroups.Contains(name))
                return null;

            PermissionsHandler permissions = ExiledServer.PermissionsHandler;
            return permissions != null && permissions.Groups.TryGetValue(name, out UserGroup group) &&
                permissions.IsRaPermitted(group.Permissions) ? group : null;
        }

        private static string ValidBadge(string badge)
        {
            badge = badge?.Trim();
            return string.IsNullOrEmpty(badge) || badge.Any(c => char.IsControl(c) || c == '<' || c == '>')
                ? null : badge;
        }

        private static void ClearBadge(Exiled.API.Features.Player player, Applied state)
        {
            if (state.Badge != null && player.RankName == state.Badge)
            {
                player.RankName = state.PreviousBadge;
                if (player.RankColor == state.Color)
                    player.RankColor = state.PreviousColor;
            }

            state.Badge = null;
        }

        private static void ClearGroup(Exiled.API.Features.Player player, Applied state)
        {
            PermissionsHandler permissions = ExiledServer.PermissionsHandler;
            UserGroup localGroup = null;
            if (permissions != null && permissions.Members.TryGetValue(player.UserId, out string localName) &&
                !string.IsNullOrEmpty(localName))
                permissions.Groups.TryGetValue(localName, out localGroup);

            if (state.Group != null && ReferenceEquals(player.Group, state.Group))
            {
                if (!ReferenceEquals(localGroup, state.Group))
                {
                    player.Group = localGroup;
                    if (ReferenceEquals(player.Group, state.Group))
                        Log.Error($"[PlayerProgression] Server rejected DB remote admin revocation: {player.UserId}");
                    else
                        Log.Info($"[PlayerProgression] DB remote admin revoked: {player.UserId}");
                }
            }

            if (!ReferenceEquals(player.Group, state.Group) ||
                ReferenceEquals(localGroup, state.Group))
                state.Group = null;
        }

        private sealed class Applied
        {
            public UserGroup Group;
            public string Badge;
            public string Color;
            public string PreviousBadge;
            public string PreviousColor;
        }
    }
}
