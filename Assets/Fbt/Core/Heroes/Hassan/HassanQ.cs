using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Hassan Q — Throwing Dirk («Бросок кинжала»): LVL 1 multi-charge (5 charges, 0.5 s inter-throw cooldown,
    /// 8 s charge restore) poisoned throwing dirk dealing light magical damage and applying stacking poison.
    /// Throwable while moving, perched on a wall, or mid-<see cref="HassanW"/> leap without breaking stealth on the
    /// first throw; pierces walls and buildings, switches to a left-hand close-range LVL 2 dirk shotgun during
    /// <see cref="HassanE"/> Cursed Transplant, and ricochets from hit enemies toward nearby foes under
    /// <see cref="HassanTalents.ShitCoatedKnives"/>.
    /// </summary>
    public sealed class HassanQ : Ability, IChargeAbility, IClashOutcomeListener
    {
        public const string Name = "hassan_q";
        public const byte VariantNormal = 0;
        public const byte VariantTransplantShotgun = 1;

        const byte VariantFlagAerial = 0x80;
        const byte VariantFlagWallFan = 0x40;
        const byte VariantFlagShotgun = 0x20;
        const float WallFanDefaultHeightUnits = 240f;
        const float LeapHeightBucketUnits = 40f;

        public static bool IsShotgunVariant(byte variant) =>
            variant == VariantTransplantShotgun
            || (variant & (VariantFlagAerial | VariantFlagShotgun)) == (VariantFlagAerial | VariantFlagShotgun);

        public static bool IsAerialVariant(byte variant) => (variant & VariantFlagAerial) != 0;

        public static byte EncodeWallFanVariant(int index, int count)
        {
            int slot = count > 1 ? Math.Clamp((int)MathF.Round((float)index / (count - 1) * 15f), 0, 15) : 7;
            return (byte)(VariantFlagAerial | VariantFlagWallFan | slot);
        }

        public static byte EncodeLeapVariant(float unitHeightUnits, int index, int count, bool shotgun)
        {
            int hBucket = Math.Clamp((int)MathF.Round(unitHeightUnits / LeapHeightBucketUnits), 1, 7);
            int lane = 0;
            if (count > 1)
            {
                float norm = (float)index / (count - 1) * 2f - 1f;
                lane = norm < -0.33f ? 1 : (norm > 0.33f ? 2 : 0);
            }
            return (byte)(VariantFlagAerial | (shotgun ? VariantFlagShotgun : 0) | (hBucket << 2) | lane);
        }

        public static bool TryDecodeAerialVariant(byte variant, out bool isWallFan, out float launchHeightUnits, out float fanNorm)
        {
            if ((variant & VariantFlagAerial) == 0)
            {
                isWallFan = false;
                launchHeightUnits = 0f;
                fanNorm = 0f;
                return false;
            }
            isWallFan = (variant & VariantFlagWallFan) != 0;
            if (isWallFan)
            {
                int slot = variant & 0x0F;
                fanNorm = (slot / 15f) * 2f - 1f;
                launchHeightUnits = WallFanDefaultHeightUnits;
            }
            else
            {
                int hBucket = (variant >> 2) & 0x07;
                launchHeightUnits = Math.Max(1, hBucket) * LeapHeightBucketUnits;
                int lane = variant & 0x03;
                fanNorm = lane == 1 ? -1f : (lane == 2 ? 1f : 0f);
            }
            return true;
        }

        const int MaxTrackedFlights = 96;
        const int MaxTrackedFanHits = 48;

        const byte FlagFromCloak = 1 << 0;
        const byte FlagDuringLeap = 1 << 1;
        const byte FlagFromTrap = 1 << 2;
        const byte FlagDirectionalCone = 1 << 3;

        struct DirkFlight
        {
            public int ProjectileId;
            public byte Flags;
            public byte FanVolleyId;
            public byte FanHitCap;
        }

        struct FanTargetHit
        {
            public byte VolleyId;
            public int TargetId;
            public byte Hits;
            public byte Cap;
        }

        // KV-backed tuning
        public float ChargeRestoreTime { get; private set; } = 8.0f;
        public int BaseMaxCharges { get; private set; } = 5;
        public int DirkCount { get; private set; } = 1;
        public int WallFanDirkCount { get; private set; } = 6;
        public int FanDirkCount { get; private set; } = 12;
        public int FanMaxHitsPerTarget { get; private set; } = 3;
        public float BaseRange { get; private set; } = 1250f;
        public float DirkSpeed { get; private set; } = 2700f;
        public float DirkRadius { get; private set; } = 50f;
        public float DirectAgiMult { get; private set; } = 0.65f;
        public float VolleyRepeatDamagePct { get; private set; } = 40f;
        public float PoisonAgiMult { get; private set; } = 0.90f;
        public float VolleyRepeatPoisonPct { get; private set; } = 25f;
        public float FlankBonusPoisonPct { get; private set; } = 30f;

        // Snapshot-serialized state
        ChargePool charges;
        bool hadShitKnivesCharges;
        byte nextFanVolleyId = 1;
        readonly List<DirkFlight> flights = new List<DirkFlight>(MaxTrackedFlights);
        readonly List<FanTargetHit> fanHits = new List<FanTargetHit>(MaxTrackedFanHits);

        public override int BaseCombatLevel => 0;
        public override bool HasCombatLevel => true;

        public override int EffectiveCombatLevel(Unit caster)
        {
            if (caster != null && !(HassanD.Of(caster)?.IsCloakEmpoweredForQ(caster) == true))
            {
                if (HassanW.Of(caster)?.IsWallPerched(caster) == true)
                    return Simulation.BoostCombatLevel(caster, 1);
                if (HassanE.Of(caster) is HassanE he && he.IsTransplantActive)
                    return Simulation.BoostCombatLevel(caster, 2);
            }
            return Simulation.BoostWeakCombatLevel(caster, BaseCombatLevel);
        }

        public override DamageKind DamageKind => DamageKind.Magical;
        public override bool AimOnHudClick => true;
        public override float RangeHint => BaseRange;

        public override float RangeHintFor(Unit caster)
        {
            if (caster != null
                && !(HassanD.Of(caster)?.IsCloakEmpoweredForQ(caster) == true)
                && !(HassanW.Of(caster)?.IsWallPerched(caster) == true)
                && HassanE.Of(caster) is HassanE he && he.IsTransplantActive)
            {
                return he.ShotgunRange;
            }
            return EffectiveRange(caster);
        }

        internal override bool PreservesMoveOnCast => true;
        internal override bool BreaksInvisibilityOnCast => false;
        internal override bool CancelsDashOnCast(Unit caster) => false;
        internal override bool TicksCooldownWhileDead => true;

        internal override bool HasSnapshotState =>
            charges.HasNonDefaultState(BaseMaxCharges) || hadShitKnivesCharges || flights.Count > 0 || fanHits.Count > 0 || nextFanVolleyId != 1;

        public static HassanQ FromData()
        {
            int maxCh = Math.Max(1, (int)HeroData.Value(Name, "max_charges", 5f));
            float interThrowCd = Math.Max(0f, HeroData.Value(Name, "custom_cooldown", 0.5f));
            float restore = Math.Max(0.5f, HeroData.Value(Name, "charge_restore_time", 8.0f));
            return new HassanQ
            {
                CastTime = HeroData.Value(Name, "custom_cast_time", 0.08f),
                Cooldown = interThrowCd,
                ChargeRestoreTime = restore,
                BaseMaxCharges = maxCh,
                DirkCount = Math.Max(1, (int)HeroData.Value(Name, "dirk_count", 1f)),
                WallFanDirkCount = Math.Clamp((int)HeroData.Value(Name, "wall_fan_dirk_count", 6f), 2, 16),
                FanDirkCount = Math.Clamp((int)HeroData.Value(Name, "fan_dirk_count", 12f), 6, 24),
                FanMaxHitsPerTarget = Math.Clamp((int)HeroData.Value(Name, "fan_max_hits_per_target", 3f), 1, 8),
                BaseRange = HeroData.Value(Name, "range", 1250f),
                DirkSpeed = HeroData.Value(Name, "speed", 2700f),
                DirkRadius = HeroData.Value(Name, "radius", 50f),
                DirectAgiMult = HeroData.Value(Name, "direct_agi_mult", 0.65f),
                VolleyRepeatDamagePct = Math.Clamp(HeroData.Value(Name, "volley_repeat_damage_pct", 40f), 0f, 100f),
                PoisonAgiMult = HeroData.Value(Name, "poison_agi_mult", 0.90f),
                VolleyRepeatPoisonPct = Math.Clamp(HeroData.Value(Name, "volley_repeat_poison_pct", 25f), 0f, 100f),
                FlankBonusPoisonPct = HeroData.Value(Name, "flank_bonus_poison_pct", 30f),
                charges = new ChargePool(maxCh, restore),
            };
        }

        public static HassanQ Of(Unit u) => u?.FindAbility<HassanQ>();

        public float EffectiveRange(Unit caster) =>
            BaseRange + (HassanTalents.Has(caster, HassanTalents.SwiftWrist) ? HassanTalents.SwiftWristRangeBonus : 0f);

        public int MaxChargesFor(Unit caster) =>
            BaseMaxCharges + (HassanTalents.Has(caster, HassanTalents.ShitCoatedKnives) ? HassanTalents.ShitKnivesExtraQCharges : 0);

        public float EffectiveChargeRestoreTime(Unit caster)
        {
            float baseTime = ChargeRestoreTime
                - (HassanTalents.Has(caster, HassanTalents.SwiftWrist) ? HassanTalents.SwiftWristCooldownReduction : 0f);
            float scaled = Math.Max(1.0f, baseTime);
            return caster != null ? scaled * caster.CooldownMultiplier : scaled;
        }

        public override bool IsReadyFor(Unit caster) =>
            charges.IsReady(MaxChargesFor(caster), CooldownRemaining) && CooldownRemaining <= 1e-4f;

        public override (int current, int max) SlotCounter(Unit caster) =>
            charges.SlotCounter(MaxChargesFor(caster));

        public override (float remaining, float total) ChargeCooldown =>
            charges.ChargeCooldown(BaseMaxCharges);

        public override void GetDisplayedCooldown(Simulation sim, Unit caster, out float remaining, out float total)
        {
            if (charges.Charges <= 0 && MaxChargesFor(caster) > 1)
            {
                total = EffectiveChargeRestoreTime(caster);
                remaining = Math.Max(CooldownRemaining, charges.RestoreRemaining);
                return;
            }
            if (CooldownRemaining > 1e-4f)
            {
                total = Math.Max(1e-3f, EffectiveCooldown(caster));
                remaining = CooldownRemaining;
                return;
            }
            total = EffectiveChargeRestoreTime(caster);
            remaining = 0f;
        }

        public float RefillCharges(Unit caster)
        {
            CooldownRemaining = 0f;
            return charges.Refill(MaxChargesFor(caster), BaseMaxCharges, EffectiveChargeRestoreTime(caster));
        }

        public void GrantCharge(Unit caster) =>
            charges.RestoreOne(MaxChargesFor(caster));

        public void RefundCooldownSeconds(Unit caster, float seconds)
        {
            if (!(seconds > 0f)) return;
            int maxCh = MaxChargesFor(caster);
            charges.Step(maxCh, BaseMaxCharges, EffectiveChargeRestoreTime(caster), seconds, wtf: false);
        }

        internal void OnTalentsChanged(Unit caster)
        {
            if (caster == null) return;
            bool hasNow = HassanTalents.Has(caster, HassanTalents.ShitCoatedKnives);
            int grant = hasNow && !hadShitKnivesCharges ? HassanTalents.ShitKnivesExtraQCharges : 0;
            hadShitKnivesCharges = hasNow;
            float unusedCd = 0f;
            charges.SyncTalents(MaxChargesFor(caster), BaseMaxCharges, EffectiveChargeRestoreTime(caster), ref unusedCd, grant);
        }

        static bool IsLeapingWithW(Unit caster) =>
            caster?.Dash is DashState d
            && d.AbilityIndex >= 0
            && d.AbilityIndex < caster.Abilities.Count
            && (caster.Abilities[d.AbilityIndex] is HassanW || caster.Abilities[d.AbilityIndex] is HassanWRecast);

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            !(HassanW.Of(caster) is HassanW hw && hw.IsWallPerched(caster) && hw.IsWallQExhausted(caster));

        public override bool CanUseInCurrentState(Simulation sim, Unit caster)
        {
            if (IsLeapingWithW(caster))
            {
                return caster.IsAlive
                    && !Simulation.IsEffectivelyStunned(caster)
                    && !caster.IsSilenced
                    && !caster.HasActionBlocker
                    && caster.Casting == null
                    && (sim == null || !sim.IsAbilityBlockedInDuel(caster, this))
                    && IsReadyFor(sim, caster)
                    && CanCast(sim, caster);
            }
            return base.CanUseInCurrentState(sim, caster);
        }

        internal override bool CanInterceptCast(Simulation sim, Unit caster) => IsLeapingWithW(caster);

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            handled = false;
            if (!IsLeapingWithW(caster)) return false;

            if (!caster.IsAlive
                || Simulation.IsEffectivelyStunned(caster)
                || caster.IsSilenced
                || caster.HasActionBlocker
                || caster.Casting != null
                || (sim != null && sim.IsAbilityBlockedInDuel(caster, this))
                || !IsReadyFor(sim, caster)
                || !CanCast(sim, caster))
            {
                return true;
            }

            ApplyCompleteCooldown(sim, caster);
            if (!HassanTalents.Has(caster, HassanTalents.ShitCoatedKnives))
                HassanD.Of(caster)?.DeductStealthForAction(sim, caster);
            Execute(sim, caster, target);
            handled = true;
            return true;
        }

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster)
        {
            SyncTalentState(caster);
            if (!charges.SpendCharge(MaxChargesFor(caster), EffectiveChargeRestoreTime(caster), sim.Wtf))
                CooldownRemaining = sim.Wtf ? 0f : EffectiveChargeRestoreTime(caster);
            else
                CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
        }

        protected internal override void PrepareCast(Simulation sim, Unit caster, CastTarget target)
        {
            if (caster == null || !caster.IsAlive) return;
            if (caster.MoveTarget == null && !IsLeapingWithW(caster))
            {
                Vector2 dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
                Simulation.Face(caster, dir, instant: true);
            }
        }

        // ── Firing & Trajectory ──────────────────────────────────────────────

        byte AllocateVolleyId()
        {
            byte vid = nextFanVolleyId;
            nextFanVolleyId = (byte)(nextFanVolleyId >= 254 ? 1 : nextFanVolleyId + 1);
            PruneFanHitsForVolley(vid);
            return vid;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (caster == null || !caster.IsAlive) return;

            var hd = HassanD.Of(caster);
            var hw = HassanW.Of(caster);
            bool cloakEmpowered = hd != null && hd.IsCloakEmpoweredForQ(caster);
            bool fromCloak = cloakEmpowered || caster.IsInvisible || caster.IsCamouflaged;
            bool onWall = hw != null && hw.IsWallPerched(caster);
            bool wallFan = onWall && !hw.IsWallQExhausted(caster);
            bool duringLeap = IsLeapingWithW(caster) || onWall;

            if (onWall)
                hw.MarkWallQUsed();

            if (cloakEmpowered)
                hd.ConsumeCloakEmpowerment(sim, caster);

            Vector2 origin = caster.Position;
            Vector2 launchDir = Simulation.SafeDirection(origin, target.Point, caster.Facing, out _);
            if (caster.MoveTarget == null && !IsLeapingWithW(caster))
                Simulation.Face(caster, launchDir, instant: true);

            byte baseFlags = 0;
            if (fromCloak) baseFlags |= FlagFromCloak;
            if (duringLeap) baseFlags |= FlagDuringLeap;

            if (cloakEmpowered)
            {
                FireCloakFan(sim, caster, launchDir, fromCloak, duringLeap);
                return;
            }

            float casterHeight = duringLeap ? sim.UnitHeight(caster) : 0f;

            if (!wallFan && HassanE.Of(caster) is HassanE he && he.IsTransplantActive)
            {
                int shotgunCount = Math.Max(1, he.EffectiveShotgunDirkCount(caster));
                float shotgunRange = Math.Max(100f, he.ShotgunRange);
                float shotgunSpeed = DirkSpeed * Math.Max(0.1f, he.ShotgunSpeedMult);
                float shotgunDur = shotgunRange / Math.Max(1f, shotgunSpeed) + 0.35f;
                int shotgunLvl = Simulation.BoostCombatLevel(caster, 2);
                float shotgunSpreadRad = he.ShotgunSpreadDeg * (MathF.PI / 180f);
                float shotgunCenter = (shotgunCount - 1) * 0.5f;
                byte shotgunCap = (byte)Math.Clamp(he.EffectiveShotgunMaxHitsPerTarget(caster), 1, 15);
                byte shotgunVolleyId = shotgunCount > 1 ? AllocateVolleyId() : (byte)0;
                byte shotgunFlags = shotgunVolleyId != 0 ? (byte)(baseFlags | FlagDirectionalCone) : baseFlags;

                for (int i = 0; i < shotgunCount; i++)
                {
                    float offsetIdx = i - shotgunCenter;
                    Vector2 dirI = shotgunCount > 1 ? Rotate(launchDir, offsetIdx * shotgunSpreadRad) : launchDir;

                    var pp = ProjectileParams.Linear(DirkRadius, shotgunLvl, destroyOnHit: true);
                    pp.CollideWithAttacks = true;
                    pp.StopOnTerrain = false;

                    var proj = sim.LaunchProjectile(caster, this, dirI, shotgunSpeed, shotgunRange, shotgunDur, pp, origin: origin);
                    proj.Variant = duringLeap && casterHeight > 20f
                        ? EncodeLeapVariant(casterHeight, i, shotgunCount, shotgun: true)
                        : VariantTransplantShotgun;
                    RecordFlight(new DirkFlight
                    {
                        ProjectileId = proj.Id,
                        Flags = shotgunFlags,
                        FanVolleyId = shotgunVolleyId,
                        FanHitCap = shotgunVolleyId != 0 ? shotgunCap : (byte)0,
                    });
                }

                EmitCue(sim, caster, HassanCues.TransplantShotgunThrow, origin);
                return;
            }

            float maxRange = EffectiveRange(caster);
            int lvl = wallFan
                ? Simulation.BoostCombatLevel(caster, 1)
                : Simulation.BoostWeakCombatLevel(caster, BaseCombatLevel);
            float projDur = maxRange / Math.Max(1f, DirkSpeed) + 0.35f;

            int count = wallFan ? Math.Max(2, WallFanDirkCount) : DirkCount;

            byte wallVolleyId = 0;
            byte defaultFanCap = (byte)Math.Clamp(FanMaxHitsPerTarget, 1, 15);
            if (wallFan && count > 1)
                wallVolleyId = AllocateVolleyId();
            byte dirkFlags = wallVolleyId != 0 ? (byte)(baseFlags | FlagDirectionalCone) : baseFlags;

            float spreadStepRad = (wallFan ? 7.5f : 7.0f) * (MathF.PI / 180f);
            float centerIdx = (count - 1) * 0.5f;

            for (int i = 0; i < count; i++)
            {
                float offsetIdx = i - centerIdx;
                Vector2 dirI = count > 1 ? Rotate(launchDir, offsetIdx * spreadStepRad) : launchDir;

                var pp = ProjectileParams.Linear(DirkRadius, lvl, destroyOnHit: true);
                pp.CollideWithAttacks = true;
                pp.StopOnTerrain = false;

                var proj = sim.LaunchProjectile(caster, this, dirI, DirkSpeed, maxRange, projDur, pp, origin: origin);
                proj.Variant = wallFan
                    ? EncodeWallFanVariant(i, count)
                    : (duringLeap && casterHeight > 20f
                        ? EncodeLeapVariant(casterHeight, i, count, shotgun: false)
                        : VariantNormal);
                RecordFlight(new DirkFlight
                {
                    ProjectileId = proj.Id,
                    Flags = dirkFlags,
                    FanVolleyId = wallVolleyId,
                    FanHitCap = wallVolleyId != 0 ? defaultFanCap : (byte)0,
                });
            }

            EmitCue(sim, caster, fromCloak ? HassanCues.ShadowThrowFlash : HassanCues.DirkThrow, origin);
        }

        /// <summary>
        /// Launches the 360° dirk fan (capped at <see cref="FanMaxHitsPerTarget"/> hits per target) without
        /// consuming a Q charge; called by empowered <see cref="HassanQ"/> casts and <see cref="HassanW"/> cloak dives.
        /// </summary>
        internal void FireCloakFan(Simulation sim, Unit caster, Vector2 launchDir, bool fromCloak, bool duringLeap)
        {
            if (sim == null || caster == null || !caster.IsAlive) return;

            float maxRange = EffectiveRange(caster);
            Vector2 origin = caster.Position;
            Vector2 baseDir = Simulation.SafeForwardOr(launchDir, caster.Facing);
            int lvl = Simulation.BoostWeakCombatLevel(caster, BaseCombatLevel);
            float projDur = maxRange / Math.Max(1f, DirkSpeed) + 0.35f;

            byte baseFlags = 0;
            if (fromCloak) baseFlags |= FlagFromCloak;
            if (duringLeap) baseFlags |= FlagDuringLeap;

            byte volleyId = AllocateVolleyId();
            byte fanCap = (byte)Math.Clamp(FanMaxHitsPerTarget, 1, 15);

            int fanCount = Math.Max(6, FanDirkCount);
            float angleStep = (MathF.PI * 2f) / fanCount;
            for (int i = 0; i < fanCount; i++)
            {
                Vector2 dirI = Rotate(baseDir, i * angleStep);
                var pp = ProjectileParams.Linear(DirkRadius, lvl, destroyOnHit: true);
                pp.CollideWithAttacks = true;
                pp.StopOnTerrain = false;

                var proj = sim.LaunchProjectile(caster, this, dirI, DirkSpeed, maxRange, projDur, pp, origin: origin);
                proj.Variant = VariantNormal;
                RecordFlight(new DirkFlight
                {
                    ProjectileId = proj.Id,
                    Flags = baseFlags,
                    FanVolleyId = volleyId,
                    FanHitCap = fanCap,
                });
            }

            EmitCue(sim, caster, HassanCues.DirkFanThrow, origin);
        }

        /// <summary>
        /// Fires a standard Q throwing dirk from an armed <see cref="HassanF"/> wall/tree/building knife trap
        /// without consuming Hassan's Q charges or requiring Hassan to be alive.
        /// </summary>
        internal void FireTrapDirk(Simulation sim, Unit caster, Vector2 origin, Vector2 aimDir)
        {
            if (sim == null || caster == null) return;

            Vector2 dir = Simulation.SafeForwardOr(aimDir, caster.Facing);
            float maxRange = EffectiveRange(caster);
            int lvl = Simulation.BoostCombatLevel(caster, 1);
            float projDur = maxRange / Math.Max(1f, DirkSpeed) + 0.35f;

            bool ambushVolley = HassanTalents.Has(caster, HassanTalents.AmbushWeb);
            int count = ambushVolley ? HassanTalents.AmbushWebTrapDirkCount : 1;
            byte volleyId = count > 1 ? AllocateVolleyId() : (byte)0;
            byte cap = count > 1 ? (byte)Math.Clamp(HassanTalents.AmbushWebTrapMaxHitsPerTarget, 1, 15) : (byte)0;
            byte trapFlags = volleyId != 0 ? (byte)(FlagFromTrap | FlagDirectionalCone) : FlagFromTrap;
            float spreadRad = HassanTalents.AmbushWebTrapSpreadDeg * (MathF.PI / 180f);
            float centerIdx = (count - 1) * 0.5f;

            for (int i = 0; i < count; i++)
            {
                Vector2 dirI = count > 1 ? Rotate(dir, (i - centerIdx) * spreadRad) : dir;
                var pp = ProjectileParams.Linear(DirkRadius, lvl, destroyOnHit: true);
                pp.CollideWithAttacks = true;
                pp.StopOnTerrain = false;

                var proj = sim.LaunchProjectile(caster, this, dirI, DirkSpeed, maxRange, projDur, pp, origin: origin);
                proj.Variant = VariantNormal;
                RecordFlight(new DirkFlight
                {
                    ProjectileId = proj.Id,
                    Flags = trapFlags,
                    FanVolleyId = volleyId,
                    FanHitCap = cap,
                });
            }
        }

        void RecordFlight(in DirkFlight entry)
        {
            if (flights.Count >= MaxTrackedFlights)
                flights.RemoveAt(0);
            flights.Add(entry);
        }

        int FindFlightIndex(int projectileId)
        {
            for (int i = 0; i < flights.Count; i++)
                if (flights[i].ProjectileId == projectileId)
                    return i;
            return -1;
        }

        public void OnClashOutcome(Simulation sim, Unit owner, Ability ownAbility, in ClashInfo info)
        {
            if (sim == null || owner == null || ownAbility != this || info.ViaDefense)
                return;
            if (info.Outcome != ClashOutcome.Tied && info.Outcome != ClashOutcome.Lost)
                return;

            var projs = sim.Projectiles;
            for (int i = 0; i < projs.Count; i++)
            {
                var p = projs[i];
                if (p.SourceId != owner.Id || p.Parried || p.PendingEnd != ProjectileEnd.Collide)
                    continue;
                int fIdx = FindFlightIndex(p.Id);
                if (fIdx < 0) continue;
                var f = flights[fIdx];
                if (f.FanVolleyId == 0) continue;

                if ((f.Flags & FlagDirectionalCone) != 0)
                {
                    // Narrow directional multi-dirk cone (Shotgun / Wall Fan / Trap Volley) clashes as one cohesive attack
                    // rather than trading 1 blade and sneaking sibling blades through an equal- or higher-LVL clash.
                    for (int s = 0; s < projs.Count; s++)
                    {
                        var sib = projs[s];
                        if (sib.SourceId != owner.Id || sib.Parried || sib.PendingEnd != null)
                            continue;
                        int sIdx = FindFlightIndex(sib.Id);
                        if (sIdx >= 0 && flights[sIdx].FanVolleyId == f.FanVolleyId && !projs[s].Ricocheted)
                            sib.PendingEnd = ProjectileEnd.Collide;
                    }
                }
                else if (info.OpponentId >= 0)
                {
                    byte cap = f.FanHitCap > 0 ? f.FanHitCap : (byte)Math.Clamp(FanMaxHitsPerTarget, 1, 15);
                    ExhaustFanHitQuota(f.FanVolleyId, info.OpponentId, cap);
                }
            }
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (sim == null || source == null || projectile == null || target == null)
                return 0f;
            int idx = FindFlightIndex(projectile.Id);
            int volleyHitNumber = 1;
            if (idx >= 0 && flights[idx].FanVolleyId != 0)
            {
                byte cap = flights[idx].FanHitCap > 0
                    ? flights[idx].FanHitCap
                    : (byte)Math.Clamp(FanMaxHitsPerTarget, 1, 15);
                if (!TryConsumeFanHitQuota(flights[idx].FanVolleyId, target.Id, cap, out volleyHitNumber))
                    return 0f;
            }
            float repeatDmgScale = volleyHitNumber > 1 ? VolleyRepeatDamagePct * 0.01f : 1f;
            return sim.EstimateHitDamage(source, target, DirectAgiMult * source.Agility * repeatDmgScale * projectile.DamageScale, magical: true);
        }

        public override bool IsProjectileHiddenFromEnemies(Simulation sim, Unit source, Projectile projectile, Vector2 position) =>
            projectile != null && !projectile.Parried && HassanT.IsPointInOwnerCloud(source, position);

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (source == null || target == null || !target.IsAlive) return;

            int idx = FindFlightIndex(projectile.Id);
            byte flags = idx >= 0 ? flights[idx].Flags : (byte)0;
            byte fanVolleyId = idx >= 0 ? flights[idx].FanVolleyId : (byte)0;
            byte fanCap = idx >= 0 && flights[idx].FanHitCap > 0
                ? flights[idx].FanHitCap
                : (byte)Math.Clamp(FanMaxHitsPerTarget, 1, 16);

            int volleyHitNumber = 1;
            if (fanVolleyId != 0 && !TryConsumeFanHitQuota(fanVolleyId, target.Id, fanCap, out volleyHitNumber))
                return;

            Vector2 incomingFrom = -Simulation.SafeForwardOr(projectile.Direction, target.Position - source.Position);
            Vector2 targetFwd = Simulation.SafeForward(target);
            // Outside target's frontal 120-degree sector (half-angle 60 deg => cos 60 = 0.5).
            bool isFlank = Vector2.Dot(targetFwd, incomingFrom) < 0.5f;

            float repeatDmgScale = volleyHitNumber > 1 ? VolleyRepeatDamagePct * 0.01f : 1f;
            sim.ApplyMagicalDamage(source, target, DirectAgiMult * source.Agility * repeatDmgScale * projectile.DamageScale);
            if (sim.WasHitIntercepted(source, target) || !target.IsAlive)
                return;

            float poisonMult = 1f;
            if ((flags & FlagFromCloak) != 0)
                poisonMult += (HassanD.Of(source)?.ShadowBonusPoisonPct ?? 30f) * 0.01f;
            if (isFlank)
                poisonMult += FlankBonusPoisonPct * 0.01f;

            float repeatPoisonScale = volleyHitNumber > 1 ? VolleyRepeatPoisonPct * 0.01f : 1f;
            int poisonStacks = volleyHitNumber > 1 ? 0 : 1;
            HassanD.ApplyPoison(sim, source, target, PoisonAgiMult * source.Agility * poisonMult * repeatPoisonScale * projectile.DamageScale, stacks: poisonStacks);

            if ((flags & FlagFromTrap) != 0 && HassanTalents.Has(source, HassanTalents.AmbushWeb))
            {
                if (HassanF.Of(source)?.TryConsumeTrapRootCooldown(target.Id) == true
                    && !target.IsComboProtected
                    && !target.IsComboAnchored
                    && !Simulation.IgnoresActiveStun(target)
                    && !ReactionCharmModifier.IsStunGuarded(target)
                    && !sim.IsSkillControlIntercepted(source, target, this))
                {
                    sim.ApplyModifier<RootModifier>(target, source, HassanTalents.AmbushWebRootDuration, isDirect: true);
                }
            }

            EmitCue(sim, source, isFlank ? HassanCues.DirkBackstabHit : HassanCues.DirkHit, target.Position);

            if (!projectile.Ricocheted && !projectile.Parried && HassanTalents.Has(source, HassanTalents.ShitCoatedKnives))
            {
                var nextTarget = FindNearestEnemy(sim, source, target.Position, HassanTalents.ShitKnivesRicochetRadius,
                    requirePoisoned: false, preferHero: true, excludeUnitId: target.Id);
                if (nextTarget != null)
                {
                    Vector2 ricDir = Simulation.SafeForwardOr(nextTarget.Position - target.Position, projectile.Direction);
                    float ricDist = HassanTalents.ShitKnivesRicochetRadius + 80f;
                    float ricSpeed = projectile.Speed > 1f ? projectile.Speed : DirkSpeed;
                    float ricDur = ricDist / Math.Max(1f, ricSpeed) + 0.25f;
                    var pp = ProjectileParams.Linear(DirkRadius, projectile.Params.Level, destroyOnHit: true);
                    pp.CollideWithAttacks = true;
                    pp.StopOnTerrain = false;

                    var ricProj = sim.LaunchProjectile(source, this, ricDir, ricSpeed, ricDist, ricDur, pp, origin: target.Position + ricDir * 12f);
                    if (ricProj != null)
                    {
                        ricProj.Ricocheted = true;
                        ricProj.DamageScale = projectile.DamageScale * HassanTalents.ShitKnivesRicochetScale;
                        ricProj.Variant = IsShotgunVariant(projectile.Variant) ? VariantTransplantShotgun : VariantNormal;
                        ricProj.hitTimes[target.Id] = 0f;
                        RecordFlight(new DirkFlight
                        {
                            ProjectileId = ricProj.Id,
                            Flags = (byte)(flags & ~FlagFromTrap),
                            FanVolleyId = fanVolleyId,
                            FanHitCap = fanVolleyId != 0 ? fanCap : (byte)0,
                        });
                    }
                }
            }
        }

        protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
        {
            int idx = FindFlightIndex(projectile.Id);
            if (idx >= 0) flights.RemoveAt(idx);
        }

        internal override void StepAlways(Simulation sim, Unit caster)
        {
            if (flights.Count > 0)
            {
                for (int i = flights.Count - 1; i >= 0; i--)
                {
                    int pid = flights[i].ProjectileId;
                    bool alive = false;
                    var projs = sim.Projectiles;
                    for (int p = 0; p < projs.Count; p++)
                    {
                        if (projs[p].Id == pid) { alive = true; break; }
                    }
                    if (!alive) flights.RemoveAt(i);
                }
            }
            if (fanHits.Count > 0)
            {
                for (int i = fanHits.Count - 1; i >= 0; i--)
                {
                    byte vid = fanHits[i].VolleyId;
                    bool anyFlight = false;
                    for (int f = 0; f < flights.Count; f++)
                    {
                        if (flights[f].FanVolleyId == vid) { anyFlight = true; break; }
                    }
                    if (!anyFlight) fanHits.RemoveAt(i);
                }
            }
        }

        bool TryConsumeFanHitQuota(byte volleyId, int targetId, byte cap, out int hitNumber)
        {
            int effectiveCap = Math.Clamp((int)cap, 1, 15);
            for (int i = 0; i < fanHits.Count; i++)
            {
                if (fanHits[i].VolleyId == volleyId && fanHits[i].TargetId == targetId)
                {
                    int limit = fanHits[i].Cap > 0 ? fanHits[i].Cap : effectiveCap;
                    if (fanHits[i].Hits >= limit)
                    {
                        hitNumber = 0;
                        return false;
                    }
                    var entry = fanHits[i];
                    entry.Hits++;
                    fanHits[i] = entry;
                    hitNumber = entry.Hits;
                    return true;
                }
            }
            if (fanHits.Count >= MaxTrackedFanHits)
                fanHits.RemoveAt(0);
            fanHits.Add(new FanTargetHit
            {
                VolleyId = volleyId,
                TargetId = targetId,
                Hits = 1,
                Cap = (byte)effectiveCap,
            });
            hitNumber = 1;
            return true;
        }

        void ExhaustFanHitQuota(byte volleyId, int targetId, byte cap)
        {
            byte effectiveCap = (byte)Math.Clamp((int)cap, 1, 15);
            for (int i = 0; i < fanHits.Count; i++)
            {
                if (fanHits[i].VolleyId == volleyId && fanHits[i].TargetId == targetId)
                {
                    var entry = fanHits[i];
                    entry.Cap = effectiveCap;
                    entry.Hits = effectiveCap;
                    fanHits[i] = entry;
                    return;
                }
            }
            if (fanHits.Count >= MaxTrackedFanHits)
                fanHits.RemoveAt(0);
            fanHits.Add(new FanTargetHit
            {
                VolleyId = volleyId,
                TargetId = targetId,
                Hits = effectiveCap,
                Cap = effectiveCap,
            });
        }

        void PruneFanHitsForVolley(byte volleyId)
        {
            for (int i = fanHits.Count - 1; i >= 0; i--)
                if (fanHits[i].VolleyId == volleyId)
                    fanHits.RemoveAt(i);
        }

        void SyncTalentState(Unit caster)
        {
            if (caster == null) return;
            bool hasNow = HassanTalents.Has(caster, HassanTalents.ShitCoatedKnives);
            if (hasNow != hadShitKnivesCharges)
                OnTalentsChanged(caster);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            SyncTalentState(caster);
            charges.Step(MaxChargesFor(caster), BaseMaxCharges, EffectiveChargeRestoreTime(caster), cdDt, sim.Wtf);
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            SyncTalentState(caster);
            if (CooldownRemaining > 0f)
                CooldownRemaining = Math.Max(0f, CooldownRemaining - dt);
            charges.Step(MaxChargesFor(caster), BaseMaxCharges, EffectiveChargeRestoreTime(caster), dt, sim.Wtf);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            flights.Clear();
            fanHits.Clear();
            nextFanVolleyId = 1;
            SyncTalentState(caster);
            RefillCharges(caster);
            CooldownRemaining = 0f;
        }

        static Unit FindNearestEnemy(Simulation sim, Unit caster, Vector2 center, float radius, bool requirePoisoned, bool preferHero, int excludeUnitId = -1)
        {
            if (sim == null || caster == null || !(radius > 0f)) return null;
            float r2 = radius * radius;
            Unit bestHero = null;
            float bestHeroD2 = float.PositiveInfinity;
            Unit bestOther = null;
            float bestOtherD2 = float.PositiveInfinity;

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!u.IsAlive || u.Id == excludeUnitId || u.Kind == UnitKind.Ward || u.Kind == UnitKind.Objective) continue;
                if (u.Kind == UnitKind.Master && u.MasterState != MasterState.Active) continue;
                if (!sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                if (requirePoisoned && HassanPoisonModifier.Of(u) == null) continue;

                float d2 = Vector2.DistanceSquared(center, u.Position);
                if (d2 > r2) continue;
                if (preferHero && u.Kind == UnitKind.Hero)
                {
                    if (d2 < bestHeroD2) { bestHeroD2 = d2; bestHero = u; }
                }
                else if (d2 < bestOtherD2)
                {
                    bestOtherD2 = d2;
                    bestOther = u;
                }
            }
            return bestHero ?? bestOther;
        }

        static Vector2 Rotate(Vector2 v, float radians)
        {
            float c = MathF.Cos(radians);
            float s = MathF.Sin(radians);
            return new Vector2(v.X * c - v.Y * s, v.X * s + v.Y * c);
        }

        // ── Snapshot Serialization ───────────────────────────────────────────

        internal override void ResetSnapshotState()
        {
            charges.Reset(BaseMaxCharges, ChargeRestoreTime);
            hadShitKnivesCharges = false;
            nextFanVolleyId = 1;
            flights.Clear();
            fanHits.Clear();
        }

        internal override void WriteState(BinaryWriter w)
        {
            charges.WriteState(w);
            w.Write(hadShitKnivesCharges);
            w.Write(nextFanVolleyId);
            byte count = (byte)Math.Clamp(flights.Count, 0, MaxTrackedFlights);
            w.Write(count);
            for (int i = 0; i < count; i++)
            {
                var f = flights[i];
                w.Write(f.ProjectileId);
                byte packedFlagsCap = (byte)((f.Flags & 0x0F) | (Math.Clamp((int)f.FanHitCap, 0, 15) << 4));
                w.Write(packedFlagsCap);
                w.Write(f.FanVolleyId);
            }
            byte hitCount = (byte)Math.Clamp(fanHits.Count, 0, MaxTrackedFanHits);
            w.Write(hitCount);
            for (int i = 0; i < hitCount; i++)
            {
                var h = fanHits[i];
                w.Write(h.VolleyId);
                w.Write((short)h.TargetId);
                byte packedHitsCap = (byte)((Math.Clamp((int)h.Hits, 1, 15) & 0x0F) | ((Math.Clamp((int)h.Cap, 1, 15) & 0x0F) << 4));
                w.Write(packedHitsCap);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            charges.ReadState(r, BaseMaxCharges + HassanTalents.ShitKnivesExtraQCharges + 4, "HassanQ");
            hadShitKnivesCharges = r.ReadBoolean();
            byte nextVid = r.ReadByte();
            if (nextVid == 0)
                throw new InvalidDataException("Bad HassanQ nextFanVolleyId.");
            nextFanVolleyId = nextVid;
            byte count = r.ReadByte();
            if (count > MaxTrackedFlights)
                throw new InvalidDataException("Bad HassanQ flight count.");
            flights.Clear();
            for (int i = 0; i < count; i++)
            {
                int pid = r.ReadInt32();
                byte packedFlagsCap = r.ReadByte();
                byte fanVid = r.ReadByte();
                byte flags = (byte)(packedFlagsCap & 0x0F);
                byte fanCap = (byte)((packedFlagsCap >> 4) & 0x0F);
                if (pid <= 0)
                    throw new InvalidDataException("Bad HassanQ flight entry.");
                flights.Add(new DirkFlight
                {
                    ProjectileId = pid,
                    Flags = flags,
                    FanVolleyId = fanVid,
                    FanHitCap = fanCap,
                });
            }
            byte hitCount = r.ReadByte();
            if (hitCount > MaxTrackedFanHits)
                throw new InvalidDataException("Bad HassanQ fan hit count.");
            fanHits.Clear();
            for (int i = 0; i < hitCount; i++)
            {
                byte vid = r.ReadByte();
                int tid = r.ReadInt16();
                byte packedHitsCap = r.ReadByte();
                byte hits = (byte)(packedHitsCap & 0x0F);
                byte cap = (byte)((packedHitsCap >> 4) & 0x0F);
                if (vid == 0 || tid < 0 || hits == 0 || cap == 0)
                    throw new InvalidDataException("Bad HassanQ fan hit entry.");
                fanHits.Add(new FanTargetHit { VolleyId = vid, TargetId = tid, Hits = hits, Cap = cap });
            }
        }
    }
}
