using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>Event cue subtypes carried inside <see cref="SimEventKind.PepsimanCue"/>.</summary>
    public enum PepsimanCueKind : short
    {
        None = 0,
        BreachStart = 1,
        VendingDispense = 2,
        CanPickup = 3,
        PepsiDrink = 4,
        ColaMark = 5,
        AnomalyTackle = 6,
        BigCanMount = 9,
        BigCanRunOver = 10,
        BigCanExplode = 11,
        BigCanShrink = 12,
        BigCanGrow = 13,
        CanDrop = 14,
    }

    public struct PepsimanVendingSlot
    {
        public int UnitId;
        public Vector2 Position;
        public bool IsPepsi;
        public float CooldownRemaining;
    }

    public struct PepsimanGroundCan
    {
        public int Id;
        public ItemId ItemId;
        public Vector2 Position;
        public float Remaining;
        public int DropperUnitId;
        public float DropperLockoutRemaining;
    }

    public struct PepsimanThrowStat
    {
        public int UnitId;
        public ushort Count;
    }

    /// <summary>
    /// Authoritative Round 12 Pepsiman Containment Breach state serialized inside <see cref="RoundState"/>.
    /// Runs on top of a regular capture-zone / elimination round: one invulnerable neutral Pepsiman anomaly
    /// breaches at the active zone center after 10 s and hunts heroes while 4 Pepsi/Cola vending machines
    /// around the zone let players redirect his fury with Cola cans or appease him with Pepsi cans.
    /// </summary>
    public sealed class PepsimanRaceState
    {
        public const int EventRound = 12;
        public const int MinPlayersPerTeam = 2;
        /// <summary>When true, Round 12 automatically triggers Pepsiman Containment Breach in 2v2+ matches.</summary>
        public const bool AutoTriggerEnabled = true;

        public const float StartDelay = 30f;
        public const float BaseSpeed = 310f;
        public const float EnragedSpeed = 440f;
        public const float BaseTurnRateRad = 4.2f;
        public const float EnragedTurnRateRad = 6.0f;
        public const float TackleRadius = 95f;
        public const float TackleDamage = 200f;
        public const float EnragedTackleDamage = 320f;
        public const float TackleStunDuration = 0.55f;
        public const float TackleKnockbackDist = 260f;
        public const float TackleKnockbackDuration = 0.25f;
        public const float TacklePerUnitCooldown = 2.5f;
        public const float TackleRecoveryPause = 0.30f;
        public const float OrbitDistance = 240f;
        public const float ColaMarkDuration = 6f;
        public const float PepsiDrinkDuration = 1.8f;
        public const float PepsiIgnoreDuration = 5f;
        public const float VendingCooldown = 12f;
        public const float VendingInsideRadiusFactor = 0.56f;
        public const float VendingOutsideMargin = 420f;
        public const float CanThrowRange = 1000f;
        public const float CanThrowCooldown = 2f;
        public const float CanProjectileSpeed = 1450f;
        public const float GroundCanPickupRadius = 140f;
        public const float GroundCanLifetime = 45f;
        public const float CanDropDamageThreshold = 200f;
        public const float CanDropDamageWindow = 3f;
        public const float DroppedCanOwnerPickupLockout = 1.5f;
        public const float DroppedCanScatterRadius = 190f;
        public const float MvpCanThrowScoreBonus = 250f;

        public const int VendingCount = 4;
        public const int MaxGroundCans = 32;
        public const int MaxThrowStats = 32;
        public const int MaxTackleCooldowns = 32;
        public const int MaxIgnoredHeroes = 32;

        public static readonly Vector2 DefaultAnomalyCenter = new Vector2(1050f, 2250f);

        public bool IsActive { get; internal set; }
        public bool HasBreached { get; internal set; }
        public float StartDelayRemaining { get; internal set; }
        public float ElapsedEventSeconds { get; internal set; }

        public int AnomalyUnitId { get; internal set; } = -1;
        public Vector2 ArenaCenter { get; internal set; } = DefaultAnomalyCenter;
        public int ChaseTargetUnitId { get; internal set; } = -1;
        public bool IsEnraged { get; internal set; }
        public float DrinkRemaining { get; internal set; }
        public float TacklePauseRemaining { get; internal set; }
        public sbyte OrbitSign { get; internal set; } = 1;

        public bool IsDrinking => IsActive && DrinkRemaining > 1e-4f;

        public readonly PepsimanVendingSlot[] VendingMachines = new PepsimanVendingSlot[VendingCount];
        public readonly List<PepsimanGroundCan> GroundCans = new List<PepsimanGroundCan>(16);
        public readonly List<PepsimanThrowStat> ThrowStats = new List<PepsimanThrowStat>(12);
        public readonly List<BigCanHitCooldown> TackleCooldowns = new List<BigCanHitCooldown>(12);
        public readonly List<BigCanHitCooldown> IgnoredHeroes = new List<BigCanHitCooldown>(8);

        public sbyte LastWinnerTeam { get; internal set; } = -1;
        public int LastMvpUnitId { get; internal set; } = -1;

        internal int NextGroundCanId = 1;
        internal uint RngState = 0x5E951CA1u;

        internal uint NextRng()
        {
            uint x = RngState == 0u ? 0x5E951CA1u : RngState;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            RngState = x != 0u ? x : 0x5E951CA1u;
            return RngState;
        }

        internal float NextRngFloat() => (NextRng() & 0x00FFFFFFu) / 16777216f;

        public float EffectiveAnomalySpeed()
        {
            if (!IsActive || !HasBreached || IsDrinking || TacklePauseRemaining > 1e-4f) return 0f;
            return IsEnraged ? EnragedSpeed : BaseSpeed;
        }

        public ushort GetCansThrown(int heroUnitId)
        {
            for (int i = 0; i < ThrowStats.Count; i++)
                if (ThrowStats[i].UnitId == heroUnitId) return ThrowStats[i].Count;
            return 0;
        }

        internal void RecordCanThrown(int heroUnitId)
        {
            if (heroUnitId < 0) return;
            for (int i = 0; i < ThrowStats.Count; i++)
            {
                if (ThrowStats[i].UnitId == heroUnitId)
                {
                    var s = ThrowStats[i];
                    if (s.Count < ushort.MaxValue) s.Count++;
                    ThrowStats[i] = s;
                    return;
                }
            }
            if (ThrowStats.Count < MaxThrowStats)
                ThrowStats.Add(new PepsimanThrowStat { UnitId = heroUnitId, Count = 1 });
        }

        internal bool IsOnTackleCooldown(int unitId)
        {
            for (int i = 0; i < TackleCooldowns.Count; i++)
                if (TackleCooldowns[i].UnitId == unitId && TackleCooldowns[i].Remaining > 1e-4f) return true;
            return false;
        }

        internal void SetTackleCooldown(int unitId, float cd)
        {
            for (int i = 0; i < TackleCooldowns.Count; i++)
            {
                if (TackleCooldowns[i].UnitId == unitId)
                {
                    TackleCooldowns[i] = new BigCanHitCooldown { UnitId = unitId, Remaining = cd };
                    return;
                }
            }
            if (TackleCooldowns.Count < MaxTackleCooldowns)
                TackleCooldowns.Add(new BigCanHitCooldown { UnitId = unitId, Remaining = cd });
        }

        public bool IsHeroIgnored(int unitId) => GetHeroIgnoreRemaining(unitId) > 1e-4f;

        public float GetHeroIgnoreRemaining(int unitId)
        {
            if (!IsActive || unitId < 0) return 0f;
            for (int i = 0; i < IgnoredHeroes.Count; i++)
                if (IgnoredHeroes[i].UnitId == unitId && IgnoredHeroes[i].Remaining > 1e-4f)
                    return IgnoredHeroes[i].Remaining;
            return 0f;
        }

        internal void SetHeroIgnored(int unitId, float duration)
        {
            if (unitId < 0 || !(duration > 0f)) return;
            for (int i = 0; i < IgnoredHeroes.Count; i++)
            {
                if (IgnoredHeroes[i].UnitId == unitId)
                {
                    IgnoredHeroes[i] = new BigCanHitCooldown { UnitId = unitId, Remaining = duration };
                    return;
                }
            }
            if (IgnoredHeroes.Count < MaxIgnoredHeroes)
                IgnoredHeroes.Add(new BigCanHitCooldown { UnitId = unitId, Remaining = duration });
        }

        internal void ClearActive(bool keepLastResult)
        {
            IsActive = false;
            HasBreached = false;
            StartDelayRemaining = 0f;
            ElapsedEventSeconds = 0f;
            AnomalyUnitId = -1;
            ArenaCenter = DefaultAnomalyCenter;
            ChaseTargetUnitId = -1;
            IsEnraged = false;
            DrinkRemaining = 0f;
            TacklePauseRemaining = 0f;
            OrbitSign = 1;
            for (int i = 0; i < VendingCount; i++)
                VendingMachines[i] = new PepsimanVendingSlot { UnitId = -1 };
            GroundCans.Clear();
            ThrowStats.Clear();
            TackleCooldowns.Clear();
            IgnoredHeroes.Clear();
            if (!keepLastResult)
            {
                LastWinnerTeam = -1;
                LastMvpUnitId = -1;
            }
        }

        internal void Reset()
        {
            ClearActive(keepLastResult: false);
            NextGroundCanId = 1;
            RngState = 0x5E951CA1u;
        }

        internal bool HasSnapshotState => IsActive || LastWinnerTeam >= 0 || LastMvpUnitId >= 0;

        internal void Write(BinaryWriter w)
        {
            byte flags = 0;
            if (IsActive) flags |= 1 << 0;
            if (HasBreached) flags |= 1 << 1;
            if (IsEnraged) flags |= 1 << 2;
            w.Write(flags);
            w.Write(LastWinnerTeam);
            w.Write((short)LastMvpUnitId);
            if (!IsActive) return;

            w.Write(StartDelayRemaining);
            w.Write(ElapsedEventSeconds);
            w.Write((short)AnomalyUnitId);
            w.Write(ArenaCenter.X);
            w.Write(ArenaCenter.Y);
            w.Write((short)ChaseTargetUnitId);
            w.Write(DrinkRemaining);
            w.Write(TacklePauseRemaining);
            w.Write(OrbitSign);

            for (int i = 0; i < VendingCount; i++)
            {
                var vm = VendingMachines[i];
                w.Write((short)vm.UnitId);
                w.Write(vm.Position.X);
                w.Write(vm.Position.Y);
                w.Write(vm.IsPepsi);
                w.Write(vm.CooldownRemaining);
            }

            w.Write(NextGroundCanId);
            w.Write(RngState);
            byte gcCount = (byte)Math.Min(GroundCans.Count, MaxGroundCans);
            w.Write(gcCount);
            for (int i = 0; i < gcCount; i++)
            {
                var gc = GroundCans[i];
                w.Write(gc.Id);
                w.Write((byte)gc.ItemId);
                w.Write(gc.Position.X);
                w.Write(gc.Position.Y);
                w.Write(gc.Remaining);
                w.Write((short)gc.DropperUnitId);
                w.Write(gc.DropperLockoutRemaining);
            }

            byte tsCount = (byte)Math.Min(ThrowStats.Count, MaxThrowStats);
            w.Write(tsCount);
            for (int i = 0; i < tsCount; i++)
            {
                w.Write((short)ThrowStats[i].UnitId);
                w.Write(ThrowStats[i].Count);
            }

            byte tcCount = (byte)Math.Min(TackleCooldowns.Count, MaxTackleCooldowns);
            w.Write(tcCount);
            for (int i = 0; i < tcCount; i++)
            {
                w.Write((short)TackleCooldowns[i].UnitId);
                w.Write(TackleCooldowns[i].Remaining);
            }

            byte igCount = (byte)Math.Min(IgnoredHeroes.Count, MaxIgnoredHeroes);
            w.Write(igCount);
            for (int i = 0; i < igCount; i++)
            {
                w.Write((short)IgnoredHeroes[i].UnitId);
                w.Write(IgnoredHeroes[i].Remaining);
            }
        }

        internal void Read(BinaryReader r)
        {
            byte flags = r.ReadByte();
            if ((flags & ~0x07) != 0) throw new InvalidDataException("Bad pepsiman event flags.");
            bool active = (flags & (1 << 0)) != 0;
            bool breached = (flags & (1 << 1)) != 0;
            bool enraged = (flags & (1 << 2)) != 0;
            sbyte lastWinner = r.ReadSByte();
            int lastMvp = r.ReadInt16();
            if (lastWinner < -1 || lastWinner > 1 || lastMvp < -1)
                throw new InvalidDataException("Bad pepsiman last result.");

            if (!active)
            {
                ClearActive(keepLastResult: false);
                LastWinnerTeam = lastWinner;
                LastMvpUnitId = lastMvp;
                return;
            }

            IsActive = true;
            HasBreached = breached;
            IsEnraged = enraged;
            LastWinnerTeam = lastWinner;
            LastMvpUnitId = lastMvp;

            StartDelayRemaining = r.ReadSingle();
            ElapsedEventSeconds = r.ReadSingle();
            AnomalyUnitId = r.ReadInt16();
            ArenaCenter = new Vector2(r.ReadSingle(), r.ReadSingle());
            ChaseTargetUnitId = r.ReadInt16();
            DrinkRemaining = r.ReadSingle();
            TacklePauseRemaining = r.ReadSingle();
            OrbitSign = r.ReadSByte();

            if (!float.IsFinite(StartDelayRemaining) || StartDelayRemaining < 0f || StartDelayRemaining > StartDelay + 1f
                || !float.IsFinite(ElapsedEventSeconds) || ElapsedEventSeconds < 0f || ElapsedEventSeconds > 3600f
                || AnomalyUnitId < -1 || !Simulation.IsFinite(ArenaCenter) || ChaseTargetUnitId < -1
                || !float.IsFinite(DrinkRemaining) || DrinkRemaining < 0f || DrinkRemaining > PepsiDrinkDuration + 1f
                || !float.IsFinite(TacklePauseRemaining) || TacklePauseRemaining < 0f || TacklePauseRemaining > 5f
                || (OrbitSign != -1 && OrbitSign != 1))
                throw new InvalidDataException("Bad pepsiman anomaly state.");

            for (int i = 0; i < VendingCount; i++)
            {
                int uid = r.ReadInt16();
                var pos = new Vector2(r.ReadSingle(), r.ReadSingle());
                bool isPepsi = r.ReadBoolean();
                float cd = r.ReadSingle();
                if (!Simulation.IsFinite(pos) || !float.IsFinite(cd) || cd < 0f || cd > VendingCooldown + 1f)
                    throw new InvalidDataException("Bad pepsiman vending slot.");
                VendingMachines[i] = new PepsimanVendingSlot
                {
                    UnitId = uid,
                    Position = pos,
                    IsPepsi = isPepsi,
                    CooldownRemaining = cd,
                };
            }

            NextGroundCanId = r.ReadInt32();
            RngState = r.ReadUInt32();
            int gcCount = r.ReadByte();
            if (gcCount > MaxGroundCans) throw new InvalidDataException("Bad pepsiman ground can count.");
            GroundCans.Clear();
            for (int i = 0; i < gcCount; i++)
            {
                int id = r.ReadInt32();
                byte itemByte = r.ReadByte();
                var pos = new Vector2(r.ReadSingle(), r.ReadSingle());
                float rem = r.ReadSingle();
                int dropperId = r.ReadInt16();
                float lockout = r.ReadSingle();
                if (itemByte > (byte)ItemCatalog.MaxItemId || !Simulation.IsFinite(pos)
                    || !float.IsFinite(rem) || rem < 0f || rem > GroundCanLifetime + 1f
                    || dropperId < -1
                    || !float.IsFinite(lockout) || lockout < 0f || lockout > DroppedCanOwnerPickupLockout + 1f)
                    throw new InvalidDataException("Bad pepsiman ground can.");
                GroundCans.Add(new PepsimanGroundCan
                {
                    Id = id,
                    ItemId = (ItemId)itemByte,
                    Position = pos,
                    Remaining = rem,
                    DropperUnitId = dropperId,
                    DropperLockoutRemaining = lockout,
                });
            }

            int tsCount = r.ReadByte();
            if (tsCount > MaxThrowStats) throw new InvalidDataException("Bad pepsiman throw stat count.");
            ThrowStats.Clear();
            for (int i = 0; i < tsCount; i++)
            {
                int uid = r.ReadInt16();
                ushort cnt = r.ReadUInt16();
                if (uid < 0) throw new InvalidDataException("Bad pepsiman throw stat unit.");
                ThrowStats.Add(new PepsimanThrowStat { UnitId = uid, Count = cnt });
            }

            int tcCount = r.ReadByte();
            if (tcCount > MaxTackleCooldowns) throw new InvalidDataException("Bad pepsiman tackle cooldown count.");
            TackleCooldowns.Clear();
            for (int i = 0; i < tcCount; i++)
            {
                int uid = r.ReadInt16();
                float rem = r.ReadSingle();
                if (uid < 0 || !float.IsFinite(rem) || rem < 0f || rem > 60f)
                    throw new InvalidDataException("Bad pepsiman tackle cooldown entry.");
                TackleCooldowns.Add(new BigCanHitCooldown { UnitId = uid, Remaining = rem });
            }

            int igCount = r.ReadByte();
            if (igCount > MaxIgnoredHeroes) throw new InvalidDataException("Bad pepsiman ignored hero count.");
            IgnoredHeroes.Clear();
            for (int i = 0; i < igCount; i++)
            {
                int uid = r.ReadInt16();
                float rem = r.ReadSingle();
                if (uid < 0 || !float.IsFinite(rem) || rem < 0f || rem > PepsiIgnoreDuration + 1f)
                    throw new InvalidDataException("Bad pepsiman ignored hero entry.");
                IgnoredHeroes.Add(new BigCanHitCooldown { UnitId = uid, Remaining = rem });
            }
        }
    }
}
