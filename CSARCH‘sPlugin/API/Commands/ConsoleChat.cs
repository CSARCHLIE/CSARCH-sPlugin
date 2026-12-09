using Exiled.API.Features;
using ExiledPlayer = Exiled.API.Features.Player;
using MEC;
using PlayerRoles;
using Exiled.Events.EventArgs.Player;
using System;
using CSARCHsPlugins.API.UI;
using System.Collections.Generic;
using System.Linq;
using CommandSystem;
using UnityEngine;

namespace CSARCHsPlugins.API.Commands
{
    public static class ConsoleChat
    {
        private static readonly RueHint ChatHint = new RueHint("csarch_console_chat");
        private const int MaxMessageLength = 200;
        private const int HistoryLimit = 256;

        private static int maxMessages = 6;
        private static float messageLifetime = 6f;
        private static float updateInterval = 0.2f;

        private static float hintX = 0f;
        private static float hintY = 250f;

        public enum ChatType
        {
            Global,
            Team,
            Admin
        }

        private sealed class ChatMessage
        {
            public string SenderName;
            public string Message;
            public ChatType Type;
            public PlayerRoles.Team SenderTeam;
            public float TimeSent;
            public HashSet<ExiledPlayer> Recipients;
        }

        private static readonly LinkedList<ChatMessage> Messages = new LinkedList<ChatMessage>();
        private static readonly HashSet<ExiledPlayer> PlayerFeeds = new HashSet<ExiledPlayer>();
        private static readonly Dictionary<ExiledPlayer, float> NextMessageAt =
            new Dictionary<ExiledPlayer, float>();

        private static CoroutineHandle updateCoroutine;
        private static bool isRunning;

        public static void Configure(ConsoleChatConfig config)
        {
            if (config == null)
                return;

            maxMessages = Math.Min(HistoryLimit, Math.Max(1, config.MaxMessages));
            messageLifetime = IsFinite(config.MessageLifetime) ? Math.Max(0.1f, config.MessageLifetime) : 6f;
            updateInterval = IsFinite(config.UpdateInterval) ? Math.Max(0.05f, config.UpdateInterval) : 0.2f;
            hintX = IsFinite(config.HintX) ? config.HintX : 0f;
            hintY = IsFinite(config.HintY) ? config.HintY : 250f;
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        public static void Start()
        {
            if (isRunning)
                return;

            isRunning = true;
            InitExistingPlayers();
            updateCoroutine = Timing.RunCoroutine(UpdateLoop());
        }

        public static void OnVerified(VerifiedEventArgs ev)
        {
            if (ev?.Player != null)
                InitForPlayer(ev.Player);
        }

        public static void OnLeft(LeftEventArgs ev)
        {
            if (ev?.Player != null)
                RemovePlayer(ev.Player);
        }

        public static void InitExistingPlayers()
        {
            foreach (ExiledPlayer player in ExiledPlayer.List)
                InitForPlayer(player);
        }

        // =====================================================
        // Initialize player feed
        // Call when player is verified / joins.
        // =====================================================

        public static void InitForPlayer(ExiledPlayer player)
        {
            if (!isRunning || player == null || !player.IsConnected || !player.IsVerified || player.IsNPC)
                return;

            PlayerFeeds.Add(player);
        }

        public static void SendMessage(
            ExiledPlayer sender,
            ChatType type,
            string message)
        {
            TrySendMessage(sender, type, message, out _);
        }

        internal static bool TrySendMessage(ExiledPlayer sender, ChatType type, string message, out string response)
        {
            if (!isRunning || sender == null || !sender.IsConnected || !sender.IsVerified || sender.IsNPC)
            {
                response = "聊天功能未启用，或玩家尚未验证。";
                return false;
            }

            message = message?.Trim();
            if (string.IsNullOrEmpty(message) || message.Length > MaxMessageLength || message.Any(char.IsControl))
            {
                response = $"请输入 1 至 {MaxMessageLength} 个字符的单行消息。";
                return false;
            }

            float now = Time.realtimeSinceStartup;
            if (NextMessageAt.TryGetValue(sender, out float next) && now < next)
            {
                response = "发送过快，请稍后再试。";
                return false;
            }

            PlayerRoles.Team senderTeam = sender.Role.Team;
            HashSet<ExiledPlayer> recipients = null;
            if (type == ChatType.Team || type == ChatType.Admin)
            {
                recipients = new HashSet<ExiledPlayer>(ExiledPlayer.List.Where(player =>
                    player.IsConnected && player.IsVerified && !player.IsNPC &&
                    (type == ChatType.Team ? player.Role.Team == senderTeam : player.RemoteAdminAccess)));
                if (recipients.Count == 0)
                {
                    response = "当前没有在线接收者。";
                    return false;
                }
            }
            else if (type != ChatType.Global)
            {
                response = "未知聊天频道。";
                return false;
            }

            NextMessageAt[sender] = now + 1f;
            ChatMessage chatMessage = new ChatMessage
            {
                SenderName = sender.Nickname,
                Message = message,
                Type = type,
                SenderTeam = senderTeam,
                TimeSent = now,
                Recipients = recipients
            };

            while (Messages.Count >= HistoryLimit)
                Messages.RemoveFirst();
            Messages.AddLast(chatMessage);
            LogMessage(chatMessage);
            response = "消息已发送。";
            return true;
        }

        // =====================================================
        // Convenience methods
        // =====================================================

        public static void Global(ExiledPlayer sender, string message)
        {
            SendMessage(sender, ChatType.Global, message);
        }

        public static void Team(ExiledPlayer sender, string message)
        {
            SendMessage(sender, ChatType.Team, message);
        }

        public static void Admin(ExiledPlayer sender, string message)
        {
            SendMessage(sender, ChatType.Admin, message);
        }

        // =====================================================
        // Access control
        // =====================================================

        private static bool HaveAccess(
            ExiledPlayer receiver,
            ChatMessage message)
        {
            if (receiver == null || !receiver.IsConnected)
                return false;

            if (message.Recipients != null && !message.Recipients.Contains(receiver))
                return false;

            switch (message.Type)
            {
                case ChatType.Global:
                    return true;

                case ChatType.Team:
                    return receiver.Role.Team == message.SenderTeam;

                case ChatType.Admin:
                    return receiver.RemoteAdminAccess;

                default:
                    return false;
            }
        }

        // =====================================================
        // Update loop
        // =====================================================

        private static IEnumerator<float> UpdateLoop()
        {
            while (isRunning)
            {
                RemoveExpiredMessages();
                RemoveDisconnectedPlayers();
                InitExistingPlayers();
                foreach (ExiledPlayer player in PlayerFeeds)
                    ChatHint.Set(player, BuildPlayerText(player), RueHint.FromLegacyY(hintY), hintX, "left");

                yield return Timing.WaitForSeconds(updateInterval);
            }

        }

        // =====================================================
        // Build feed
        // =====================================================

        private static string BuildPlayerText(ExiledPlayer player)
        {
            List<ChatMessage> visibleMessages = Messages
                .Where(message => HaveAccess(player, message))
                .Reverse()
                .Take(maxMessages)
                .Reverse()
                .ToList();

            if (visibleMessages.Count == 0)
                return string.Empty;

            return string.Join(
                "\n",
                visibleMessages.Select(FormatMessage)
            );
        }

        private static string FormatMessage(ChatMessage message)
        {
            string channel;
            string color;

            switch (message.Type)
            {
                case ChatType.Global:
                    channel = "CC";
                    color = "#55BFFF";
                    break;

                case ChatType.Team:
                    channel = "BC";
                    color = GetTeamColor(message.SenderTeam);
                    break;

                case ChatType.Admin:
                    channel = "AC";
                    color = "#FF9F43";
                    break;

                default:
                    channel = "?";
                    color = "white";
                    break;
            }

            return
                $"<color={color}>[{channel}]</color> " +
                $"<color={color}>{Escape(message.SenderName)}</color>: " +
                $"{Escape(message.Message)}";
        }

        // =====================================================
        // Message expiration
        // =====================================================

        private static bool IsExpired(ChatMessage message)
        {
            return Time.realtimeSinceStartup - message.TimeSent >= messageLifetime;
        }

        private static void RemoveExpiredMessages()
        {
            LinkedListNode<ChatMessage> node = Messages.First;

            while (node != null)
            {
                LinkedListNode<ChatMessage> next = node.Next;

                if (IsExpired(node.Value))
                    Messages.Remove(node);

                node = next;
            }
        }

        // =====================================================
        // Disconnect cleanup
        // =====================================================

        private static void RemoveDisconnectedPlayers()
        {
            List<ExiledPlayer> disconnected = PlayerFeeds
                .Where(player => !player.IsConnected)
                .ToList();

            foreach (ExiledPlayer player in disconnected)
                RemovePlayer(player);
        }

        public static void RemovePlayer(ExiledPlayer player)
        {
            if (player == null)
                return;

            NextMessageAt.Remove(player);
            PlayerFeeds.Remove(player);
            ChatHint.Remove(player);
        }

        // =====================================================
        // Helpers
        // =====================================================

        private static string GetTeamColor(PlayerRoles.Team team)
        {
            switch (team)
            {
                case PlayerRoles.Team.SCPs:
                    return "red";

                case PlayerRoles.Team.ChaosInsurgency:
                    return "green";

                case PlayerRoles.Team.Scientists:
                    return "yellow";

                case PlayerRoles.Team.ClassD:
                    return "orange";

                case PlayerRoles.Team.FoundationForces:
                    return "#4EFAFF";

                case PlayerRoles.Team.Dead:
                    return "white";

                default:
                    return "white";
            }
        }

        private static string Escape(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            return text.Replace("<", "＜").Replace(">", "＞").Replace("\r", " ").Replace("\n", " ");
        }

        private static void LogMessage(ChatMessage message)
        {
            string type = message.Type.ToString();

            Log.Info(
                $"[ConsoleChat][{type}] " +
                $"{message.SenderName}: {message.Message}"
            );
        }

        // =====================================================
        // Plugin shutdown
        // =====================================================

        public static void Clear()
        {
            if (Timing.IsRunning(updateCoroutine))
                Timing.KillCoroutines(updateCoroutine);

            isRunning = false;

            ChatHint.Clear();
            PlayerFeeds.Clear();
            ResetMessages();
        }

        public static void ResetMessages()
        {
            Messages.Clear();
            NextMessageAt.Clear();
        }
    }

    public abstract class ConsoleChatCommand : ICommand
    {
        public abstract string Command { get; }
        public string[] Aliases { get; } = Array.Empty<string>();
        public abstract string Description { get; }
        protected abstract ConsoleChat.ChatType Channel { get; }

        public bool Execute(ArraySegment<string> arguments, ICommandSender sender, out string response)
        {
            ExiledPlayer player = sender is CommandSender commandSender ? ExiledPlayer.Get(commandSender) : null;
            return ConsoleChat.TrySendMessage(player, Channel, string.Join(" ", arguments), out response);
        }
    }

    [CommandHandler(typeof(ClientCommandHandler))]
    public sealed class GlobalChatCommand : ConsoleChatCommand
    {
        public override string Command => "cc";
        public override string Description => "发送全服消息";
        protected override ConsoleChat.ChatType Channel => ConsoleChat.ChatType.Global;
    }

    [CommandHandler(typeof(ClientCommandHandler))]
    public sealed class TeamChatCommand : ConsoleChatCommand
    {
        public override string Command => "bc";
        public override string Description => "发送阵营消息";
        protected override ConsoleChat.ChatType Channel => ConsoleChat.ChatType.Team;
    }

    [CommandHandler(typeof(ClientCommandHandler))]
    public sealed class AdminChatCommand : ConsoleChatCommand
    {
        public override string Command => "ac";
        public override string Description => "联系在线管理员";
        protected override ConsoleChat.ChatType Channel => ConsoleChat.ChatType.Admin;
    }
}
