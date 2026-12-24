using System;
using Fbt.Core;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Transporting;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace Fbt.Net
{
    public enum MapPingKind : byte
    {
        Normal = 0,
        Danger = 1,
        OnMyWay = 2,
        Assist = 3,
        Missing = 4,
    }

    /// <summary>Team-only map/world ping relayed reliably by the server (works while dead or paused).</summary>
    public struct MapPingBroadcast : IBroadcast
    {
        public byte Kind;
        public float SimX;
        public float SimY;
        public int SenderUnitId;
        public int TargetUnitId;
        public byte Team;
        public byte MatchEpoch;
    }

    /// <summary>Token-bucket anti-spam limiter for player map pings.</summary>
    internal sealed class MapPingRateLimiter
    {
        public const double MaxBurst = 4.0;
        public const double RefillPerSecond = 1.0;
        public const double MinIntervalSeconds = 0.15;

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
        const float MaxPingCoord = 25000f;

        /// <summary>Fires on clients (and local sandbox) when an authorized teammate or spectator-visible ping arrives.</summary>
        public event Action<MapPingBroadcast> MapPingReceived;

        void RegisterPingBroadcasts()
        {
            network.ServerManager.RegisterBroadcast<MapPingBroadcast>(OnMapPingServer);
            network.ClientManager.RegisterBroadcast<MapPingBroadcast>(OnMapPingClient);
        }

        void UnregisterPingBroadcasts()
        {
            network.ServerManager.UnregisterBroadcast<MapPingBroadcast>(OnMapPingServer);
            network.ClientManager.UnregisterBroadcast<MapPingBroadcast>(OnMapPingClient);
        }

        public bool SendMapPing(MapPingKind kind, Vec2 simPos, int targetUnitId = -1)
        {
            if (kind > MapPingKind.Missing || !float.IsFinite(simPos.X) || !float.IsFinite(simPos.Y))
                return false;
            float x = Math.Clamp(simPos.X, -MaxPingCoord, MaxPingCoord);
            float y = Math.Clamp(simPos.Y, -MaxPingCoord, MaxPingCoord);

            if (soloSandboxSession)
            {
                if (server == null || CurrentLobbyPhase != LobbyPhase.InMatch) return false;
                var local = FindLocalHostPlayer();
                if (local == null || !local.PingLimiter.TryConsume(NetNowSeconds)) return false;
                var senderUnit = CanRunSoloTest() ? ResolveSoloActionUnit(local) : (local.HomeUnit ?? local.Unit);
                if (senderUnit == null) return false;
                int safeTarget = SanitizePingTarget(server, senderUnit, targetUnitId);
                MapPingReceived?.Invoke(new MapPingBroadcast
                {
                    Kind = (byte)kind,
                    SimX = x,
                    SimY = y,
                    SenderUnitId = senderUnit.Id,
                    TargetUnitId = safeTarget,
                    Team = (byte)Math.Clamp(senderUnit.Team, 0, 2),
                    MatchEpoch = serverMatchEpoch,
                });
                return true;
            }

            if (Client == null || Client.OwnUnitId < 0 || !hasClientMatchEpoch || CurrentLobbyPhase != LobbyPhase.InMatch || !IsClientAuthenticated)
                return false;

            network.ClientManager.Broadcast(new MapPingBroadcast
            {
                Kind = (byte)kind,
                SimX = x,
                SimY = y,
                SenderUnitId = Client.OwnUnitId,
                TargetUnitId = targetUnitId,
                Team = 0,
                MatchEpoch = clientMatchEpoch,
            }, Channel.Reliable);
            pendingClientSocketFlush = true;
            return true;
        }

        internal static int SanitizePingTarget(Simulation sim, Unit sender, int targetUnitId)
        {
            if (sim == null || sender == null || targetUnitId < 0) return -1;
            var target = sim.GetUnit(targetUnitId);
            if (target == null) return -1;
            if (!sim.AreAllies(target, sender) && (target.IsHiddenFromMap || sim.IsCamouflagedFrom(target, sender) || !sim.IsVisibleTo(target, sender)))
                return -1;
            return target.Id;
        }

        void OnMapPingServer(NetworkConnection conn, MapPingBroadcast msg, Channel channel)
        {
            try
            {
                if (server == null || CurrentLobbyPhase != LobbyPhase.InMatch || msg.MatchEpoch != serverMatchEpoch) return;
                var player = FindPlayerByConnection(conn);
                if (player == null || player.Team > 1 || (player.HomeUnit == null && player.Unit == null)) return;
                if (msg.Kind > (byte)MapPingKind.Missing || !float.IsFinite(msg.SimX) || !float.IsFinite(msg.SimY)) return;
                if (!player.PingLimiter.TryConsume(NetNowSeconds)) return;

                var senderUnit = CanRunSoloTest() ? ResolveSoloActionUnit(player) : (player.HomeUnit ?? player.Unit);
                if (senderUnit == null) return;
                byte senderTeam = (byte)Math.Clamp(senderUnit.Team, 0, 1);
                var outgoing = new MapPingBroadcast
                {
                    Kind = msg.Kind,
                    SimX = Math.Clamp(msg.SimX, -MaxPingCoord, MaxPingCoord),
                    SimY = Math.Clamp(msg.SimY, -MaxPingCoord, MaxPingCoord),
                    SenderUnitId = senderUnit.Id,
                    TargetUnitId = SanitizePingTarget(server, senderUnit, msg.TargetUnitId),
                    Team = senderTeam,
                    MatchEpoch = serverMatchEpoch,
                };

                for (int i = 0; i < players.Count; i++)
                {
                    var recipient = players[i];
                    if (!IsRecipientReady(recipient)) continue;
                    // Team-only privacy (and sender+spectator only during FFA): never leak pings to enemies.
                    bool allowPing = server.IsFreeForAll
                        ? (recipient == player || recipient.Team == 2)
                        : (recipient.Team == senderTeam || recipient.Team == 2);
                    if (!allowPing) continue;
                    network.ServerManager.Broadcast(recipient.Connection, outgoing, channel: Channel.Reliable);
                    pendingServerSocketFlush = true;
                }
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        void OnMapPingClient(MapPingBroadcast msg, Channel channel)
        {
            try
            {
                if (CurrentLobbyPhase != LobbyPhase.InMatch || !hasClientMatchEpoch || msg.MatchEpoch != clientMatchEpoch) return;
                if (msg.Kind > (byte)MapPingKind.Missing || !float.IsFinite(msg.SimX) || !float.IsFinite(msg.SimY)) return;
                MapPingReceived?.Invoke(msg);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }
    }
}
