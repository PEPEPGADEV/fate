using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Metal Bat E (metal_bat_e — Alley-Oop Charge):
    /// 0.24 s cast (accelerated by Fighting Spirit), 11.25 s CD, LVL 2 dash (900 u, +200 u w/ White 4 Reckless Charge,
    /// 2200 u/s, Stop on wall). Rams/bats own &amp; allied projectiles (at most once per projectile per dash) and at most 1
    /// street/airborne object (2 w/ Red 2 Technicality) TOTAL across the entire dash, deals 1.45 × STR +
    /// 320 u (+70 u w/ Tempered Bat) bowling knockback without direct hitstun (aimed toward clicked point with Pro Athlete). With Reckless Charge,
    /// grants a 10% MaxHP barrier for 2.5 s on enemy hero hit or object launch during E.
    /// </summary>
    public sealed class MetalBatE : Ability
    {
        public const string Name = "metal_bat_e";
        public const int CueDashStart = 1;
        public const int MaxPropsPerDash = 1;
        const int MaxTrackedDashProjectiles = 32;

        readonly List<int> battedProjIdsThisDash = new List<int>(8);

        public int CombatLevel { get; set; } = 2;
        public float DashDistance { get; private set; } = 900f;
        public float DashSpeed { get; private set; } = 2200f;
        public float HitRadius { get; private set; } = 125f;
        public float CollisionRadius { get; private set; } = 105f;
        public float DamageMultiplier { get; private set; } = 1.09f;
        public float KnockbackDistance { get; private set; } = 320f;
        public float KnockbackDuration { get; private set; } = 0.28f;
        public float KnockbackStunDuration { get; private set; } = 0f;
        public float RamBatRadius { get; private set; } = 120f;
        public float RamBatAngle { get; private set; } = 140f;

        public byte PropsLaunchedThisDash { get; private set; }
        public Vector2 DashAimPoint { get; private set; }
        uint activeDashCastGroup;

        public static MetalBatE Of(Unit unit) => unit?.FindAbility<MetalBatE>();

        public static MetalBatE FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            return new MetalBatE
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 2f)),
                CastTime = Kv1.Float(v, "custom_cast_time", 0.24f),
                Cooldown = Kv1.Float(v, "custom_cooldown", 11.25f),
                DashDistance = Math.Max(100f, Kv1.Float(v, "dash_distance", 900f)),
                DashSpeed = Math.Max(200f, Kv1.Float(v, "dash_speed", 2200f)),
                HitRadius = Math.Max(20f, Kv1.Float(v, "hit_radius", 125f)),
                CollisionRadius = Math.Max(20f, Kv1.Float(v, "collision_radius", 105f)),
                DamageMultiplier = Kv1.Float(v, "damage_multiplier", 1.09f),
                KnockbackDistance = Math.Max(0f, Kv1.Float(v, "knockback_distance", 320f)),
                KnockbackDuration = Math.Max(0.05f, Kv1.Float(v, "knockback_duration", 0.28f)),
                KnockbackStunDuration = Math.Max(0f, Kv1.Float(v, "knockback_stun_duration", 0f)),
                RamBatRadius = Math.Max(30f, Kv1.Float(v, "ram_bat_radius", 120f)),
                RamBatAngle = Math.Clamp(Kv1.Float(v, "ram_bat_angle", 140f), 30f, 360f),
            };
        }

        public int EffectiveMaxPropsPerDash(Unit caster) =>
            MaxPropsPerDash + (MetalBatTalents.HasTechnicality(caster) ? MetalBatTalents.TechnicalityBonusProps : 0);
        public float EffectiveDashDistance(Unit caster) =>
            DashDistance + (MetalBatTalents.HasRecklessCharge(caster) ? MetalBatTalents.RecklessChargeEDashBonus : 0f);
        public float EffectiveKnockbackDistance(Unit caster) =>
            KnockbackDistance + (MetalBatTalents.HasTemperedBat(caster) ? MetalBatTalents.TemperedBatKnockbackBonus : 0f);

        protected override float MinCastTime => CastTime * MetalBatD.MinCastSpeedScale;
        public override float CastTimeFor(Unit caster) => CastTime * MetalBatD.CastTimeScaleFor(caster);
        public override float CastAnimationRateScale(Unit caster) => MetalBatD.CastSpeedMultiplierFor(caster);

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.DashSlash;
        public override float RangeHint => DashDistance;
        public override float RangeHintFor(Unit caster) => EffectiveDashDistance(caster);
        public override bool AimOnHudClick => true;
        internal override bool CancelsDashOnOrder(Unit caster) => false;
        internal override bool CancelsDashOnCast(Unit caster) => true;
        internal override bool CollidesKnockbackWithUnits => true;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            PropsLaunchedThisDash = 0;
            DashAimPoint = target.Point;
            battedProjIdsThisDash.Clear();
            activeDashCastGroup = MetalBatD.Of(caster)?.BeginCastKnockbackGroup() ?? 0;

            float dist = EffectiveDashDistance(caster);
            float speed = Math.Max(1f, DashSpeed);
            int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);

            var dp = new DashParams
            {
                Duration = dist / speed + 0.1f,
                HitRadius = HitRadius,
                ForwardRadius = -1f,
                CollisionRadius = CollisionRadius,
                Level = lvl,
                LevelClampDelta = (sbyte)clampDelta,
                StopOnHit = false,
                TerrainMode = DashTerrainMode.Stop,
            };
            caster.Knockback = null;
            sim.StartDash(caster, this, caster.Position + dir * dist, speed, dp);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this),
                position: caster.Position, secondaryId: CueDashStart);
        }

        internal override void FollowAfterDashes(Simulation sim, Unit caster)
        {
            if (!caster.IsAlive || caster.Dash is not DashState dash) return;
            if (dash.AbilityIndex != caster.abilities.IndexOf(this)) return;
            int maxProps = EffectiveMaxPropsPerDash(caster);
            int remainingPropBudget = Math.Max(0, maxProps - PropsLaunchedThisDash);
            var d = MetalBatD.Of(caster);
            if (d == null) return;
            d.BatOwnAllyAndPropsInArcWithCounts(sim, caster, this, Simulation.SafeForward(caster),
                RamBatRadius, RamBatAngle, maxProps: remainingPropBudget, clickPoint: DashAimPoint,
                trackedProjIds: battedProjIdsThisDash, out int launched, castGroup: activeDashCastGroup);
            if (launched > 0)
            {
                PropsLaunchedThisDash = (byte)Math.Min(maxProps, PropsLaunchedThisDash + launched);
                GrantRecklessBarrier(sim, caster);
            }
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            PropsLaunchedThisDash = 0;
            DashAimPoint = default;
            battedProjIdsThisDash.Clear();
            activeDashCastGroup = 0;
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, MetalBatD.AttackPower(caster) * DamageMultiplier, magical: true);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            float raw = MetalBatD.AttackPower(caster) * DamageMultiplier;
            float preHp = target.Health;
            float dealt = sim.ApplyMagicalDamage(caster, target, raw);
            if (sim.WasHitCountered(caster, target, dealt)) return;

            sim.EmitEvent(caster.Id, SimEventKind.DashHit, caster.Dash?.AbilityIndex ?? caster.abilities.IndexOf(this),
                position: target.Position, secondaryId: target.Id);

            if (target.Kind == UnitKind.Hero)
                GrantRecklessBarrier(sim, caster);

            float kbDist = EffectiveKnockbackDistance(caster);
            var kbDir = MetalBatD.ResolveAimedLaunchDir(caster, target.Position, DashAimPoint, Simulation.SafeForward(caster));
            bool canDisplace = sim.CanDisplaceAfterHit(caster, target, preHp, dealt);
            if (target.IsAlive && canDisplace && KnockbackStunDuration > 0f)
                sim.ApplyModifier<StunModifier>(target, caster, KnockbackStunDuration);
            if (kbDist > 0f && KnockbackDuration > 0f && canDisplace)
            {
                var d = MetalBatD.Of(caster);
                bool alreadyWallSlammedBySameDash = d != null && activeDashCastGroup != 0
                    && d.HasCastKnockback(target.Id, activeDashCastGroup) && target.Knockback == null;
                if (!alreadyWallSlammedBySameDash)
                {
                    sim.ApplyKnockback(target, caster, kbDir, kbDist, KnockbackDuration, source: this);
                    d?.MarkCastKnockback(target.Id, activeDashCastGroup);
                    MetalBatTCatch.Of(caster)?.TrackHero(target.Id, target.Position, kbDir);
                }
            }
        }

        static void GrantRecklessBarrier(Simulation sim, Unit caster)
        {
            if (!sim.IsAuthority || caster == null || !caster.IsAlive || !MetalBatTalents.HasRecklessCharge(caster)) return;
            float amount = caster.MaxHealth * MetalBatTalents.RecklessChargeBarrierPct;
            var mod = sim.ApplyModifier<MetalBatBarrierModifier>(caster, caster, MetalBatTalents.RecklessChargeBarrierDuration, isDirect: true);
            if (mod != null)
            {
                mod.CurrentAmount = Math.Max(mod.CurrentAmount, amount);
                mod.MaxAmount = Math.Max(mod.MaxAmount, amount);
                mod.TotalDuration = MetalBatTalents.RecklessChargeBarrierDuration;
            }
        }

        protected internal override void OnKnockbackWallHit(Simulation sim, Unit caster, Unit target) =>
            MetalBatD.Of(caster)?.HandleWallSlam(sim, caster, this, target);
        protected internal override void OnKnockbackUnitHit(Simulation sim, Unit caster, Unit knocked, Unit hitUnit) =>
            MetalBatD.Of(caster)?.HandleUnitCollision(sim, caster, this, knocked, hitUnit);
        protected internal override void OnKnockbackPropHit(Simulation sim, Unit caster, Unit knocked, int propId) =>
            MetalBatD.Of(caster)?.HandlePropCollision(sim, caster, this, knocked, propId);

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (caster?.Casting == this) sim?.CancelCast(caster, startCooldown: false);
            PropsLaunchedThisDash = 0;
            DashAimPoint = default;
            battedProjIdsThisDash.Clear();
            activeDashCastGroup = 0;
        }

        internal override void OnRoundReset(Simulation sim, Unit caster) => CancelActive(sim, caster);

        internal override bool HasSnapshotState =>
            PropsLaunchedThisDash != 0 || DashAimPoint != default || battedProjIdsThisDash.Count > 0 || activeDashCastGroup != 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(PropsLaunchedThisDash);
            w.Write(DashAimPoint.X);
            w.Write(DashAimPoint.Y);
            w.Write(activeDashCastGroup);
            byte count = (byte)Math.Min(battedProjIdsThisDash.Count, MaxTrackedDashProjectiles);
            w.Write(count);
            for (int i = 0; i < count; i++) w.Write(battedProjIdsThisDash[i]);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            PropsLaunchedThisDash = r.ReadByte();
            var pt = new Vector2(r.ReadSingle(), r.ReadSingle());
            uint dashGroup = r.ReadUInt32();
            byte count = r.ReadByte();
            if (PropsLaunchedThisDash > 16 || !Simulation.IsFinite(pt) || count > MaxTrackedDashProjectiles)
                throw new InvalidDataException("Bad MetalBatE snapshot state.");
            battedProjIdsThisDash.Clear();
            for (int i = 0; i < count; i++)
            {
                int pid = r.ReadInt32();
                if (pid < 1) throw new InvalidDataException("Bad MetalBatE tracked projectile id.");
                battedProjIdsThisDash.Add(pid);
            }
            DashAimPoint = pt;
            activeDashCastGroup = dashGroup;
        }

        internal override void ResetSnapshotState()
        {
            PropsLaunchedThisDash = 0;
            DashAimPoint = default;
            battedProjIdsThisDash.Clear();
            activeDashCastGroup = 0;
        }
    }
}
