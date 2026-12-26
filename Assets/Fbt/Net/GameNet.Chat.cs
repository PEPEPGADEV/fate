using System;
using System.Text;
using Fbt.Core;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Transporting;
using UnityEngine;

namespace Fbt.Net
{
    public enum ChatChannel : byte
    {
        Team = 0,
        All = 1,
        System = 2,
    }

    public enum ChatMessageKind : byte
    {
        PlayerText = 0,
        StatusPing = 1,
    }

    /// <summary>Reliable chat message or MOBA Alt+LMB status announcement relayed by the server.</summary>
    public struct ChatBroadcast : IBroadcast
    {
        public byte Channel;
        public byte Kind;
        public byte Team; // 0 = Blue, 1 = Red, 2 = Spectator
        public byte InMatch; // 0 = lobby/draft, 1 = live match
        public byte MatchEpoch;
        public int SenderSlotIndex;
        public int SenderUnitId;
        public string SenderName;
        public string HeroLoadout;
        public string Text;
    }

    /// <summary>Token-bucket anti-spam limiter for chat messages and Alt+LMB status pings.</summary>
    internal sealed class ChatRateLimiter
    {
        public const double MaxBurst = 6.0;
        public const double RefillPerSecond = 1.5;
        public const double MinIntervalSeconds = 0.12;

        double tokens = MaxBurst;
        double lastRefillTime = -1.0;
        double lastAcceptedTime = -10.0;

        public void Reset()
        {
            tokens = MaxBurst;
            lastRefillTime = -1.0;
            lastAcceptedTime = -10.0;
        }

        public bool TryConsume(double nowSeconds)
        {
            if (double.IsNaN(nowSeconds) || double.IsInfinity(nowSeconds)) return false;
            if (lastRefillTime < 0.0 || nowSeconds < lastRefillTime)
            {
                tokens = MaxBurst;
                lastRefillTime = nowSeconds;
                lastAcceptedTime = nowSeconds - MinIntervalSeconds - 1.0;
            }
            else
            {
                double dt = nowSeconds - lastRefillTime;
                tokens = Math.Min(MaxBurst, tokens + dt * RefillPerSecond);
                lastRefillTime = nowSeconds;
            }
            if (nowSeconds - lastAcceptedTime < MinIntervalSeconds || tokens < 1.0)
                return false;
            tokens -= 1.0;
            lastAcceptedTime = nowSeconds;
            return true;
        }
    }

    public sealed partial class GameNet
    {
        public const int MaxChatMessageLength = 180;

        /// <summary>Fires on clients (and local sandbox) when a chat message or status ping arrives.</summary>
        public event Action<ChatBroadcast> ChatMessageReceived;

        void RegisterChatBroadcasts()
        {
            network.ServerManager.RegisterBroadcast<ChatBroadcast>(OnChatServer);
            network.ClientManager.RegisterBroadcast<ChatBroadcast>(OnChatClient);
        }

        void UnregisterChatBroadcasts()
        {
            network.ServerManager.UnregisterBroadcast<ChatBroadcast>(OnChatServer);
            network.ClientManager.UnregisterBroadcast<ChatBroadcast>(OnChatClient);
        }

        internal static string SanitizeChatText(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            var sb = new StringBuilder(Math.Min(raw.Length, MaxChatMessageLength));
            bool prevSpace = true;
            for (int i = 0; i < raw.Length && sb.Length < MaxChatMessageLength; i++)
            {
                char c = raw[i];
                if (c == '\r' || c == '\n' || c == '\t') c = ' ';
                else if (char.IsControl(c) || IsHiddenFormatChar(c)) continue;

                if (char.IsWhiteSpace(c))
                {
                    if (prevSpace) continue;
                    sb.Append(' ');
                    prevSpace = true;
                }
                else
                {
                    sb.Append(c);
                    prevSpace = false;
                }
            }
            int end = sb.Length;
            while (end > 0 && sb[end - 1] == ' ') end--;
            if (end < sb.Length) sb.Length = end;
            return sb.ToString();
        }

        static bool IsHiddenFormatChar(char c) =>
            c == '\u200B' || c == '\u200C' || c == '\u200D' || c == '\u200E' || c == '\u200F'
            || (c >= '\u202A' && c <= '\u202E')
            || (c >= '\u2066' && c <= '\u2069')
            || c == '\uFEFF';

        internal static bool CanReceiveChatMessage(
            ChatChannel channel, byte senderTeam, int senderSlotIndex,
            byte recipientTeam, int recipientSlotIndex, bool isFreeForAll)
        {
            if (channel == ChatChannel.All || channel == ChatChannel.System)
                return true;
            if (senderTeam >= 2)
                return recipientTeam >= 2;
            if (isFreeForAll)
                return recipientSlotIndex == senderSlotIndex || recipientTeam >= 2;
            return recipientTeam == senderTeam || recipientTeam >= 2;
        }

        public bool SendChatMessage(string text, ChatChannel channel = ChatChannel.Team, ChatMessageKind kind = ChatMessageKind.PlayerText)
        {
            string clean = SanitizeChatText(text);
            if (clean.Length == 0) return false;
            if (channel != ChatChannel.Team && channel != ChatChannel.All)
                channel = ChatChannel.Team;
            if (kind > ChatMessageKind.StatusPing)
                kind = ChatMessageKind.PlayerText;

            if (soloSandboxSession)
            {
                if (server == null || CurrentLobbyPhase != LobbyPhase.InMatch) return false;
                var local = FindLocalHostPlayer();
                if (local == null || !local.ChatLimiter.TryConsume(NetNowSeconds)) return false;
                var senderUnit = CanRunSoloTest() ? ResolveSoloActionUnit(local) : (local.HomeUnit ?? local.Unit);
                byte team = senderUnit != null
                    ? (byte)Math.Clamp(senderUnit.Team, 0, 2)
                    : Math.Clamp(local.Team, (byte)0, (byte)2);
                ChatMessageReceived?.Invoke(new ChatBroadcast
                {
                    Channel = (byte)channel,
                    Kind = (byte)kind,
                    Team = team,
                    InMatch = 1,
                    MatchEpoch = serverMatchEpoch,
                    SenderSlotIndex = local.SlotIndex,
                    SenderUnitId = senderUnit != null ? senderUnit.Id : -1,
                    SenderName = SanitizePlayerName(local.PlayerName),
                    HeroLoadout = senderUnit != null ? (senderUnit.Loadout ?? "") : (local.HeroLoadout ?? ""),
                    Text = clean,
                });
                return true;
            }

            if (network == null || !network.ClientManager.Started || !IsClientAuthenticated)
                return false;

            bool inMatch = CurrentLobbyPhase == LobbyPhase.InMatch;
            if (inMatch && !hasClientMatchEpoch) return false;

            network.ClientManager.Broadcast(new ChatBroadcast
            {
                Channel = (byte)channel,
                Kind = (byte)kind,
                Team = 0,
                InMatch = (byte)(inMatch ? 1 : 0),
                MatchEpoch = inMatch ? clientMatchEpoch : (byte)0,
                SenderSlotIndex = OwnSlotIndex,
                SenderUnitId = Client != null ? Client.OwnUnitId : -1,
                SenderName = "",
                HeroLoadout = "",
                Text = clean,
            }, Channel.Reliable);
            pendingClientSocketFlush = true;
            return true;
        }

        internal void BroadcastSystemChat(string text)
        {
            string clean = SanitizeChatText(text);
            if (clean.Length == 0) return;

            bool inMatch = CurrentLobbyPhase == LobbyPhase.InMatch;
            var outgoing = new ChatBroadcast
            {
                Channel = (byte)ChatChannel.System,
                Kind = (byte)ChatMessageKind.StatusPing,
                Team = 2,
                InMatch = (byte)(inMatch ? 1 : 0),
                MatchEpoch = inMatch ? serverMatchEpoch : (byte)0,
                SenderSlotIndex = -1,
                SenderUnitId = -1,
                SenderName = "",
                HeroLoadout = "",
                Text = clean,
            };

            if (soloSandboxSession)
            {
                if (server == null || !inMatch) return;
                ChatMessageReceived?.Invoke(outgoing);
                return;
            }

            if (network == null || !network.ServerManager.Started) return;
            for (int i = 0; i < players.Count; i++)
            {
                var recipient = players[i];
                if (!IsRecipientReady(recipient)) continue;
                network.ServerManager.Broadcast(recipient.Connection, outgoing, channel: Channel.Reliable);
                pendingServerSocketFlush = true;
            }
        }

        internal void BroadcastEventSkippedSystemChat()
        {
            if (server == null) return;
            var briefing = server.Rounds.EventBriefing;
            string evName = briefing.LastSkippedEventId switch
            {
                RoundEventId.Round8Duel => "Пещерная дуэль 1×1",
                RoundEventId.Round16TriadDuel => "Триумвират 3 в 1",
                RoundEventId.Round12Pepsiman => "Забег Пепсименов",
                RoundEventId.Round10TohnoMansion => "Поместье Тоно",
                RoundEventId.AngraMainyu => "Призыв Ангра Майнью",
                _ => "Ивент",
            };
            string msg;
            if (briefing.LastSkippedEventId == RoundEventId.Round10TohnoMansion && briefing.LastSkipMansionOutcome >= 0)
            {
                string pct = server.Rounds.TohnoMansionEvent.RolledChancePercent.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
                string outcome = briefing.LastSkipMansionOutcome > 0 ? "Сацудзинки" : "Чистый Наная";
                msg = $"Ивент «{evName}» пропущен голосованием → обычный раунд (шанс {pct}%: {outcome}).";
            }
            else
            {
                msg = $"Ивент «{evName}» пропущен голосованием → обычный раунд Фуюки.";
            }
            BroadcastSystemChat(msg);
        }

        void OnChatServer(NetworkConnection conn, ChatBroadcast msg, Channel channel)
        {
            try
            {
                var player = FindPlayerByConnection(conn);
                if (player == null) return;

                bool inMatch = CurrentLobbyPhase == LobbyPhase.InMatch;
                if (inMatch)
                {
                    if (server == null || msg.InMatch != 1 || msg.MatchEpoch != serverMatchEpoch) return;
                }
                else
                {
                    if (msg.InMatch != 0) return;
                }

                if (msg.Channel != (byte)ChatChannel.Team && msg.Channel != (byte)ChatChannel.All) return;
                if (msg.Kind > (byte)ChatMessageKind.StatusPing) return;
                if (!player.ChatLimiter.TryConsume(NetNowSeconds)) return;

                string clean = SanitizeChatText(msg.Text);
                if (clean.Length == 0) return;

                var chatChannel = (ChatChannel)msg.Channel;
                var senderUnit = inMatch
                    ? (CanRunSoloTest() ? ResolveSoloActionUnit(player) : (player.HomeUnit ?? player.Unit))
                    : null;
                byte senderTeam = senderUnit != null && player.Team <= 1
                    ? (byte)Math.Clamp(senderUnit.Team, 0, 1)
                    : Math.Clamp(player.Team, (byte)0, (byte)2);

                // Never leak unconfirmed draft picks via All-chat during hero/master draft.
                bool allowLoadout = inMatch
                    || CurrentLobbyPhase == LobbyPhase.PreMatch
                    || chatChannel == ChatChannel.Team;
                string heroLoadout = !allowLoadout
                    ? ""
                    : senderUnit != null
                        ? (senderUnit.Loadout ?? "")
                        : (player.HeroLoadout ?? "");

                var outgoing = new ChatBroadcast
                {
                    Channel = (byte)chatChannel,
                    Kind = msg.Kind,
                    Team = senderTeam,
                    InMatch = (byte)(inMatch ? 1 : 0),
                    MatchEpoch = inMatch ? serverMatchEpoch : (byte)0,
                    SenderSlotIndex = player.SlotIndex,
                    SenderUnitId = senderUnit != null ? senderUnit.Id : -1,
                    SenderName = SanitizePlayerName(player.PlayerName),
                    HeroLoadout = heroLoadout,
                    Text = clean,
                };

                bool isFfa = inMatch && server != null && server.IsFreeForAll;
                for (int i = 0; i < players.Count; i++)
                {
                    var recipient = players[i];
                    if (!IsRecipientReady(recipient)) continue;
                    if (!CanReceiveChatMessage(chatChannel, senderTeam, player.SlotIndex, recipient.Team, recipient.SlotIndex, isFfa))
                        continue;
                    network.ServerManager.Broadcast(recipient.Connection, outgoing, channel: Channel.Reliable);
                    pendingServerSocketFlush = true;
                }
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        void OnChatClient(ChatBroadcast msg, Channel channel)
        {
            try
            {
                bool inMatch = CurrentLobbyPhase == LobbyPhase.InMatch;
                if (msg.InMatch == 1)
                {
                    if (!inMatch || !hasClientMatchEpoch || msg.MatchEpoch != clientMatchEpoch) return;
                }
                else
                {
                    if (inMatch) return;
                }

                if (msg.Channel > (byte)ChatChannel.System || msg.Kind > (byte)ChatMessageKind.StatusPing) return;
                string clean = SanitizeChatText(msg.Text);
                if (clean.Length == 0) return;

                msg.Text = clean;
                msg.SenderName = msg.Channel == (byte)ChatChannel.System
                    ? ""
                    : SanitizePlayerName(msg.SenderName);
                ChatMessageReceived?.Invoke(msg);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }
    }
}
