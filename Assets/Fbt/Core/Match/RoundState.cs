using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum RoundEndReason : byte
    {
        None = 0,
        Elimination = 1,
        ZoneCapture = 2,
        TimeoutDraw = 3,
        MutualWipeDraw = 4,
        Forced = 5,
    }

    /// <summary>
    /// Authoritative match round, capture zone, team score, and shop zone state (round_system.lua &amp; holy_grail.lua).
    /// Serialized behind a single bool when disabled so bare sandbox simulations pay 1 byte.
    /// </summary>
    public sealed class RoundState
    {
        public const float RoundDuration = 120f;
        public const float DefaultBuyTime = 5f;
        public const int RoundGold = 2500;
        public const int RoundWinTarget = 12;
        public const float DefeatConfirmDuration = 7f;
        public const float DefaultZoneRadius = 1200f;
        public const float ZoneCaptureTime = 15f;
        public const int GrailGrantRound = 6;
        public const float GrailStatBonus = 25f;
        public const int GrailBoonCount = 4;
        public const float BaseShopRadius = 900f;
        public const float SecretShopRadius = 600f;
        /// <summary>Full-refund undo window (seconds) after buying a Base Shop item.</summary>
        public const float SellGraceDuration = 10f;

        public const int BoonStats = 1;
        public const int BoonAntiStun = 2;
        public const int BoonEmpoweredSeals = 3;
        public const int BoonMasterUpgrade = 4;

        public bool Enabled { get; internal set; }
        public bool Active { get; internal set; }
        public bool PendingNextRound { get; internal set; }
        public bool NoTimeLimit { get; set; }
        public bool UniversalShop { get; set; }

        public int RoundNumber { get; internal set; }
        /// <summary>Monotonic modulo-256 sequence incremented on StartMatch, Rematch, RestartRound, and ResetFirstRoundForMatchStart.</summary>
        public byte FreshMatchSeq { get; internal set; }
        public float Remaining { get; internal set; }
        public float BuyTimeDuration { get; set; }
        public float BuyTimeRemaining { get; internal set; }
        public bool InBuyPhase => Enabled && Active && BuyTimeRemaining > 0f;
        public RoundEndReason LastEndReason { get; internal set; }
        public sbyte LastRoundWinner { get; internal set; } = -1;
        public int Team0Score { get; internal set; }
        public int Team1Score { get; internal set; }
        public int MatchWinner { get; internal set; } = -1;

        public Vector2 Team0Spawn { get; internal set; } = new Vector2(-300f, 0f);
        public Vector2 Team1Spawn { get; internal set; } = new Vector2(300f, 0f);

        public bool HasCaptureZone { get; internal set; }
        public Vector2 ZoneCenter { get; internal set; }
        public float ZoneRadius { get; internal set; } = DefaultZoneRadius;
        public float ZoneProgress0 { get; internal set; }
        public float ZoneProgress1 { get; internal set; }
        public bool ZoneContested { get; internal set; }

        public bool HasSecretShop { get; internal set; }
        public Vector2 SecretShopPosition { get; internal set; }

        public bool Team0HadDeath { get; internal set; }
        public bool Team1HadDeath { get; internal set; }
        /// <summary>Remaining defeat-confirm seconds for team 0 (&lt; 0 when inactive).</summary>
        public float DefeatRemaining0 { get; internal set; } = -1f;
        /// <summary>Remaining defeat-confirm seconds for team 1 (&lt; 0 when inactive).</summary>
        public float DefeatRemaining1 { get; internal set; } = -1f;
        public BlackMarketState BlackMarket { get; } = new BlackMarketState();

        public bool MatchEnded => MatchWinner >= 0;

        public int ScoreOf(int team) => team == 0 ? Team0Score : team == 1 ? Team1Score : 0;
        public float ZoneProgressOf(int team) => team == 0 ? ZoneProgress0 : team == 1 ? ZoneProgress1 : 0f;
        public Vector2 SpawnOf(int team) => team == 1 ? Team1Spawn : Team0Spawn;

        /// <summary>Active defeat countdown for HUD display (returns -1 if none, else team 0 or 1 and remaining seconds).</summary>
        public bool TryGetActiveDefeatCountdown(out int team, out float remaining)
        {
            if (DefeatRemaining0 >= 0f && (DefeatRemaining1 < 0f || DefeatRemaining0 <= DefeatRemaining1))
            {
                team = 0;
                remaining = DefeatRemaining0;
                return true;
            }
            if (DefeatRemaining1 >= 0f)
            {
                team = 1;
                remaining = DefeatRemaining1;
                return true;
            }
            team = -1;
            remaining = 0f;
            return false;
        }

        internal void Reset()
        {
            Enabled = false;
            Active = false;
            PendingNextRound = false;
            NoTimeLimit = false;
            UniversalShop = false;
            RoundNumber = 0;
            Remaining = 0f;
            BuyTimeDuration = 0f;
            BuyTimeRemaining = 0f;
            LastEndReason = RoundEndReason.None;
            LastRoundWinner = -1;
            FreshMatchSeq = 0;
            Team0Score = 0;
            Team1Score = 0;
            MatchWinner = -1;
            HasCaptureZone = false;
            ZoneCenter = default;
            ZoneRadius = DefaultZoneRadius;
            ZoneProgress0 = 0f;
            ZoneProgress1 = 0f;
            ZoneContested = false;
            HasSecretShop = false;
            SecretShopPosition = default;
            Team0HadDeath = false;
            Team1HadDeath = false;
            DefeatRemaining0 = -1f;
            DefeatRemaining1 = -1f;
            BlackMarket.Reset();
        }

        internal void Write(BinaryWriter w)
        {
            w.Write(Enabled);
            if (!Enabled) return;
            byte flags = 0;
            if (Active) flags |= 1 << 0;
            if (PendingNextRound) flags |= 1 << 1;
            if (NoTimeLimit) flags |= 1 << 2;
            if (UniversalShop) flags |= 1 << 3;
            if (HasCaptureZone) flags |= 1 << 4;
            if (ZoneContested) flags |= 1 << 5;
            if (HasSecretShop) flags |= 1 << 6;
            w.Write(flags);
            byte deathFlags = 0;
            if (Team0HadDeath) deathFlags |= 1 << 0;
            if (Team1HadDeath) deathFlags |= 1 << 1;
            if (DefeatRemaining0 >= 0f) deathFlags |= 1 << 2;
            if (DefeatRemaining1 >= 0f) deathFlags |= 1 << 3;
            w.Write(deathFlags);
            w.Write((ushort)Math.Clamp(RoundNumber, 0, ushort.MaxValue));
            w.Write(Remaining);
            w.Write((byte)Math.Clamp(Team0Score, 0, 255));
            w.Write((byte)Math.Clamp(Team1Score, 0, 255));
            w.Write((sbyte)MatchWinner);
            w.Write(Team0Spawn.X); w.Write(Team0Spawn.Y);
            w.Write(Team1Spawn.X); w.Write(Team1Spawn.Y);
            if (HasCaptureZone)
            {
                w.Write(ZoneCenter.X); w.Write(ZoneCenter.Y);
                w.Write(ZoneRadius);
                w.Write(ZoneProgress0);
                w.Write(ZoneProgress1);
            }
            if (HasSecretShop)
            {
                w.Write(SecretShopPosition.X); w.Write(SecretShopPosition.Y);
            }
            if (DefeatRemaining0 >= 0f) w.Write(DefeatRemaining0);
            if (DefeatRemaining1 >= 0f) w.Write(DefeatRemaining1);
            BlackMarket.Write(w);
            w.Write(BuyTimeDuration);
            w.Write(BuyTimeRemaining);
            w.Write((byte)LastEndReason);
            w.Write(LastRoundWinner);
            w.Write(FreshMatchSeq);
        }

        internal void Read(BinaryReader r)
        {
            if (!r.ReadBoolean())
            {
                Reset();
                return;
            }
            Enabled = true;
            byte flags = r.ReadByte();
            Active = (flags & (1 << 0)) != 0;
            PendingNextRound = (flags & (1 << 1)) != 0;
            NoTimeLimit = (flags & (1 << 2)) != 0;
            UniversalShop = (flags & (1 << 3)) != 0;
            HasCaptureZone = (flags & (1 << 4)) != 0;
            ZoneContested = (flags & (1 << 5)) != 0;
            HasSecretShop = (flags & (1 << 6)) != 0;

            byte deathFlags = r.ReadByte();
            Team0HadDeath = (deathFlags & (1 << 0)) != 0;
            Team1HadDeath = (deathFlags & (1 << 1)) != 0;
            bool hasDefeat0 = (deathFlags & (1 << 2)) != 0;
            bool hasDefeat1 = (deathFlags & (1 << 3)) != 0;

            RoundNumber = r.ReadUInt16();
            Remaining = r.ReadSingle();
            Team0Score = r.ReadByte();
            Team1Score = r.ReadByte();
            MatchWinner = r.ReadSByte();
            Team0Spawn = new Vector2(r.ReadSingle(), r.ReadSingle());
            Team1Spawn = new Vector2(r.ReadSingle(), r.ReadSingle());

            if (HasCaptureZone)
            {
                ZoneCenter = new Vector2(r.ReadSingle(), r.ReadSingle());
                ZoneRadius = r.ReadSingle();
                ZoneProgress0 = r.ReadSingle();
                ZoneProgress1 = r.ReadSingle();
                if (!Simulation.IsFinite(ZoneCenter) || !(ZoneRadius > 0f && ZoneRadius <= 20000f)
                    || !(ZoneProgress0 >= 0f && ZoneProgress0 <= ZoneCaptureTime + 0.1f)
                    || !(ZoneProgress1 >= 0f && ZoneProgress1 <= ZoneCaptureTime + 0.1f))
                    throw new InvalidDataException("Bad round capture zone state.");
            }
            else
            {
                ZoneCenter = default;
                ZoneRadius = DefaultZoneRadius;
                ZoneProgress0 = ZoneProgress1 = 0f;
            }

            if (HasSecretShop)
            {
                SecretShopPosition = new Vector2(r.ReadSingle(), r.ReadSingle());
                if (!Simulation.IsFinite(SecretShopPosition))
                    throw new InvalidDataException("Bad secret shop position.");
            }
            else
            {
                SecretShopPosition = default;
            }

            DefeatRemaining0 = hasDefeat0 ? r.ReadSingle() : -1f;
            DefeatRemaining1 = hasDefeat1 ? r.ReadSingle() : -1f;
            BlackMarket.Read(r);
            BuyTimeDuration = r.ReadSingle();
            BuyTimeRemaining = r.ReadSingle();
            byte endReasonByte = r.ReadByte();
            sbyte lastWinner = r.ReadSByte();
            byte freshSeq = r.ReadByte();

            if (!(Remaining >= 0f && Remaining <= RoundDuration + 1f) || float.IsNaN(Remaining)
                || !(BuyTimeDuration >= 0f && BuyTimeDuration <= 60f) || float.IsNaN(BuyTimeDuration)
                || !(BuyTimeRemaining >= 0f && BuyTimeRemaining <= 60f) || float.IsNaN(BuyTimeRemaining)
                || endReasonByte > (byte)RoundEndReason.Forced
                || lastWinner < -1 || lastWinner > 1
                || MatchWinner < -1 || MatchWinner > 1
                || !Simulation.IsFinite(Team0Spawn) || !Simulation.IsFinite(Team1Spawn)
                || (hasDefeat0 && !(DefeatRemaining0 >= 0f && DefeatRemaining0 <= DefeatConfirmDuration + 0.1f))
                || (hasDefeat1 && !(DefeatRemaining1 >= 0f && DefeatRemaining1 <= DefeatConfirmDuration + 0.1f)))
                throw new InvalidDataException("Bad round state.");
            LastEndReason = (RoundEndReason)endReasonByte;
            LastRoundWinner = lastWinner;
            FreshMatchSeq = freshSeq;
        }
    }
}
