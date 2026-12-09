using System;
using System.Collections.Generic;
using System.Linq;
using CSARCHsPlugins.API.Progression;
using Exiled.API.Extensions;
using Exiled.API.Features;
using Exiled.API.Features.Roles;
using Exiled.Events.EventArgs.Player;
using MEC;
using PlayerRoles;
using UnityEngine;

namespace CSARCHsPlugins.API.UI
{
    public class PlayerNameDisplay
    {
        private readonly PlayerNameDisplayConfig config;
        private readonly SqlPlayerProgress progress;
        private readonly RueHint nameHint = new RueHint("csarch_player_name");
        private readonly RueHint teamHint = new RueHint("csarch_team_status");
        private readonly string color;
        private readonly float refreshInterval;
        private CoroutineHandle loop;

        internal PlayerNameDisplay(PlayerNameDisplayConfig config, SqlPlayerProgress progress)
        {
            this.config = config;
            this.progress = progress;
            color = ColorUtility.TryParseHtmlString(config.Color, out Color parsed)
                ? "#" + ColorUtility.ToHtmlStringRGBA(parsed) : "#FFFFFF";
            float interval = config.RefreshInterval;
            refreshInterval = float.IsNaN(interval) || float.IsInfinity(interval)
                ? 0.25f : Math.Max(0.1f, interval);
        }

        public void Start()
        {
            if (!Timing.IsRunning(loop))
                loop = Timing.RunCoroutine(RefreshDisplays());
        }

        public void Stop()
        {
            if (Timing.IsRunning(loop))
                Timing.KillCoroutines(loop);

            nameHint.Clear();
            teamHint.Clear();
        }

        public void OnLeft(LeftEventArgs ev)
        {
            nameHint.Remove(ev.Player);
            teamHint.Remove(ev.Player);
        }

        private IEnumerator<float> RefreshDisplays()
        {
            while (true)
            {
                Player[] players = Player.List.Where(player =>
                    player.IsConnected && player.IsVerified && !player.IsNPC).ToArray();
                Player[] alive = players.Where(player => player.IsAlive).ToArray();
                TimeSpan elapsed = Round.IsStarted ? Round.ElapsedTime : TimeSpan.Zero;
                string roundTime = $"{(int)elapsed.TotalMinutes:00}:{elapsed.Seconds:00}";
                bool showTeam = config.ShowTeamStatus && Round.IsStarted && !Round.IsEnded;
                string foundation = showTeam
                    ? $"九尾狐人数 {alive.Count(player => player.Role.Type.IsNtf())}\n科学家人数 {alive.Count(player => player.Role.Type == RoleTypeId.Scientist)}"
                    : string.Empty;
                string chaos = showTeam
                    ? $"分裂者人数 {alive.Count(player => player.Role.Team == Team.ChaosInsurgency)}\nD级人数 {alive.Count(player => player.Role.Type == RoleTypeId.ClassD)}"
                    : string.Empty;
                string scps = showTeam
                    ? string.Join("\n", alive.Where(player => player.Role.Team == Team.SCPs)
                        .OrderBy(player => player.Role.Type).Select(FormatScp))
                    : string.Empty;

                foreach (Player player in players)
                {
                    string name = Escape(player.Nickname);
                    string role = player.Role.Type == RoleTypeId.None ? "未分配" : Escape(player.Role.Name);
                    string level = progress?.GetLevel(player.UserId) ?? "？";
                    nameHint.Set(player, $"<color={color}>{name}|Lv.{level}|本局已进行{roundTime}|{role}</color>",
                        RueHint.FromLegacyY(config.YPosition), config.XPosition);

                    string team = string.Empty;
                    if (showTeam && player.IsAlive)
                    {
                        switch (player.Role.Team)
                        {
                            case Team.FoundationForces:
                            case Team.Scientists:
                                team = foundation;
                                break;
                            case Team.ChaosInsurgency:
                            case Team.ClassD:
                                team = chaos;
                                break;
                            case Team.SCPs:
                                team = scps;
                                break;
                        }
                    }

                    teamHint.Set(player, team, Math.Max(0, Math.Min(1000, config.TeamStatusYPosition)));
                }

                yield return Timing.WaitForSeconds(refreshInterval);
            }
        }

        private static string FormatScp(Player player)
        {
            if (player.Role is Scp079Role computer)
                return $"SCP079 [访问等级{computer.Level}][电力:{computer.Energy:0}/{computer.MaxEnergy:0}]";

            string role = player.Role.Type.ToString().ToUpperInvariant();
            if (!role.StartsWith("SCP", StringComparison.Ordinal))
                role = Escape(player.Role.Name);
            return $"{role} [HP:{player.Health:0}][AHP:{player.HumeShield:0}]";
        }

        private static string Escape(string text) => (text ?? string.Empty)
            .Replace("<", "＜").Replace(">", "＞").Replace("\r", " ").Replace("\n", " ");
    }
}
