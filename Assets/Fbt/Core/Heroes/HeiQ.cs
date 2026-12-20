using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Hei Q: launches an electrified steel cable in a straight line (passing through terrain/buildings). On hitting an
    /// enemy, deals magical damage, attaches a taut conductive steel cable tether for <see cref="TetherDuration"/>
    /// (3.0 s; +1.0 s with <see cref="HeiTalents.ShadowDouble"/>) that delivers periodic electric slows and damage over
    /// <see cref="ShockDuration"/> (0.70 s), blocks blinks/teleports, prevents moving away past the cable's slack
    /// radius, and opens recast <see cref="HeiQRecast"/> to yank the tethered enemy (ripping them free of
    /// <see cref="HeiF"/>'s steel web if trapped). With <see cref="HeiTalents.ShadowDouble"/>, gains 2 charges and +25%
    /// Q damage.
    /// </summary>
    public sealed class HeiQ : Ability, IChargeAbility, IRightClickToggleAbility, IPriorityAirPointAbility
    {
        public const string Name = "hei_q";
        public const byte VariantAirDaggerExtend = 1;

        public const int CueHitUnit = 1;
        public const int CueHitTerrain = 2;
        public const int CueShockTick = 3;
        public const int CuePull = 4;
        public const int CueWebRip = 5;
        public const int CueHitProp = 6;
        public const int CuePropPull = 7;
        public const int CuePropImpact = 8;
        public const int CueDaggerAirLaunch = 9;

        public int MaxCharges { get; private set; } = 1;
        public float Range { get; set; } = 1150f;
        public float Speed { get; set; } = 4400f;
        public float HitRadius { get; set; } = 65f;
        public float CollisionRadius { get; set; } = 55f;
        public int CombatLevel { get; set; } = 1;
        public float HitDamageAgiMult { get; set; } = 1.35f;
        public float ShockDuration { get; set; } = 0.70f;
        public int ShockTicks { get; set; } = 3;
        public float ShockSlowPercent { get; set; } = 35f;
        public float ShockSlowDuration { get; set; } = 0.45f;
        public float ShockTickAgiMult { get; set; } = 0.38f;
        public float TetherDuration { get; set; } = 3.0f;
        public float TetherBreakRange { get; set; } = 1450f;
        public float MinLeashRadius { get; set; } = 240f;
        public float PropElectrifyDuration { get; set; } = 6.0f;
        public float PropShockRange { get; set; } = 100f;
        public float PropShockAgiMult { get; set; } = 0.64f;
        public float PropShockStun { get; set; } = 0f;
        public float PropShockSlowPercent { get; set; } = 99f;
        public float PropShockSlowDuration { get; set; } = 0.45f;

        public HeiQRecast Recast { get; internal set; }

        public int Charges { get; private set; } = 1;
        public float ChargeRestoreRemaining { get; private set; }
        float lastChargeRestoreTotal = 10.0f;

        public int ActiveProjectileId { get; private set; } = -1;
        public int TetheredTargetId { get; internal set; } = -1;
        public int TetheredPropId { get; internal set; } = -1;
        public int TetheredDaggerSeq { get; internal set; } = -1;
        public int PullingPropId { get; internal set; } = -1;
        public int PullingPropProjectileId { get; internal set; } = -1;
        public float RecastRemaining { get; internal set; }
        public bool TargetsProps { get; private set; } = true;

        public bool HasActivePropTether => TetheredPropId >= 0 && RecastRemaining > 1e-4f;
        public bool HasActiveUnitTether => TetheredTargetId >= 0 && RecastRemaining > 1e-4f;
        public bool HasActiveDaggerTether => TetheredDaggerSeq > 0 && RecastRemaining > 1e-4f;
        public bool HasActiveTether => (TetheredTargetId >= 0 || TetheredPropId >= 0 || TetheredDaggerSeq > 0) && RecastRemaining > 1e-4f;

        public override bool EnablesProceduralMapClutter(Unit caster) => true;
        public override bool AimOnHudClick => true;
        public override float RangeHint => Range;
        public override float RangeHintFor(Unit caster) => EffectiveRange(caster);
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override bool IsToggleOn(Unit caster) => !TargetsProps;

        public override (int current, int max) SlotCounter(Unit caster)
        {
            int max = EffectiveMaxCharges(caster);
            return max > 1 ? (Charges, max) : (0, 0);
        }

        public override (float remaining, float total) ChargeCooldown =>
            ChargeRestoreRemaining > 0f ? (ChargeRestoreRemaining, lastChargeRestoreTotal) : (0f, 0f);

        bool IRightClickToggleAbility.CanRightClickToggle(Unit caster) => caster != null && caster.IsAlive;
        bool IRightClickToggleAbility.ToggleRightClickMode(Simulation sim, Unit caster)
        {
            TargetsProps = !TargetsProps;
            return true;
        }

        internal override bool HasSnapshotState =>
            ActiveProjectileId >= 0 || TetheredTargetId >= 0 || TetheredPropId >= 0 || TetheredDaggerSeq > 0
            || PullingPropId >= 0 || PullingPropProjectileId >= 0 || RecastRemaining > 1e-4f
            || !TargetsProps || Charges != MaxCharges || ChargeRestoreRemaining > 1e-4f;

        public static HeiQ FromData()
        {
            var data = HeroData.Ability(Name);
            var v = Kv1.Block(data, "AbilityValues");
            float cd = Kv1.Float(v, "custom_cooldown", 10.0f);
            return new HeiQ
            {
                CastTime = Kv1.Float(v, "custom_cast_time", 0.22f),
                Cooldown = cd,
                lastChargeRestoreTotal = Math.Max(0.5f, cd),
                Range = Kv1.Float(v, "range", 1150f),
                Speed = Kv1.Float(v, "speed", 4400f),
                HitRadius = Kv1.Float(v, "radius", 65f),
                CollisionRadius = Kv1.Float(v, "collision_radius", 55f),
                CombatLevel = Math.Max(1, (int)Kv1.Float(data, "CombatLevel", 1f)),
                HitDamageAgiMult = Kv1.Float(v, "hit_damage_agi_mult", 1.35f),
                ShockDuration = Math.Max(0.1f, Kv1.Float(v, "shock_duration", 0.70f)),
                ShockTicks = Math.Max(1, (int)Kv1.Float(v, "shock_ticks", 3f)),
                ShockSlowPercent = Math.Clamp(Kv1.Float(v, "shock_slow_pct", 35f), 0f, 100f),
                ShockSlowDuration = Math.Clamp(Kv1.Float(v, "shock_slow_duration", 0.45f), 0f, 10f),
                ShockTickAgiMult = Math.Max(0f, Kv1.Float(v, "shock_tick_agi_mult", 0.38f)),
                TetherDuration = Math.Max(0.5f, Kv1.Float(v, "tether_duration", 3.0f)),
                TetherBreakRange = Math.Max(200f, Kv1.Float(v, "tether_break_range", 1450f)),
                MinLeashRadius = Math.Max(120f, Kv1.Float(v, "min_leash_radius", 240f)),
                PropElectrifyDuration = Math.Max(0.5f, Kv1.Float(v, "prop_electrify_duration", 6.0f)),
                PropShockRange = Math.Max(0f, Kv1.Float(v, "prop_shock_range", 100f)),
                PropShockAgiMult = Math.Max(0f, Kv1.Float(v, "prop_shock_agi_mult", 0.64f)),
                PropShockStun = Math.Max(0f, Kv1.Float(v, "prop_shock_stun", 0f)),
                PropShockSlowPercent = Math.Clamp(Kv1.Float(v, "prop_shock_slow_pct", 99f), 0f, 99f),
                PropShockSlowDuration = Math.Max(0f, Kv1.Float(v, "prop_shock_slow_duration", 0.45f)),
            };
        }

        public static HeiQ Of(Unit unit) => unit?.FindAbility<HeiQ>();

        public int EffectiveMaxCharges(Unit caster) =>
            MaxCharges + (HeiTalents.HasShadowDouble(caster) ? HeiTalents.ShadowDoubleBonusQCharges : 0);

        public float EffectiveChargeRestoreTime(Unit caster) =>
            Math.Max(0.5f, EffectiveCooldown(caster));

        public static float EffectiveQDamageScale(Unit caster) =>
            HeiTalents.HasShadowDouble(caster) ? HeiTalents.ShadowDoubleQDamageMult : 1f;

        public float EffectiveTetherDuration(Unit caster) =>
            TetherDuration + (HeiTalents.HasShadowDouble(caster) ? HeiTalents.ShadowDoubleQTetherDurationBonus : 0f);

        public float EffectiveRange(Unit caster) =>
            Range + (HeiTalents.HasHighVoltageWire(caster) ? HeiTalents.HighVoltageQRangeBonus : 0f);

        public float EffectiveAirDaggerRange(Unit caster) =>
            EffectiveRange(caster) * HeiTalents.DaggerQAirTargetRangeMultiplier;

        public int GetPriorityAirPoints(Simulation sim, Unit caster, Span<Vector3> points)
        {
            if (sim == null || caster == null || points.Length == 0) return 0;
            var daggers = HeiDaggerNetwork.Of(caster)?.Daggers;
            if (daggers == null || daggers.Count == 0) return 0;
            float maxR = EffectiveAirDaggerRange(caster);
            float maxRSq = maxR * maxR;
            int count = 0;
            for (int i = 0; i < daggers.Count && count < points.Length; i++)
            {
                var d = daggers[i];
                if (!d.IsAirborneAnchor) continue;
                Vector2 pos = d.LaunchDuration > 1e-4f ? d.LaunchEnd : d.Position;
                if (Vector2.DistanceSquared(caster.Position, pos) > maxRSq) continue;
                float groundZ = sim.Nav != null && sim.Nav.IsLoaded ? sim.Nav.GroundHeight(pos.X, pos.Y) : 0f;
                points[count++] = new Vector3(pos.X, pos.Y, groundZ + MathF.Max(d.Height, HeiTalents.DaggerAirHoverHeight));
            }
            return count;
        }

        public float EffectiveShockSlowPercent(Unit caster) =>
            Math.Clamp(ShockSlowPercent + (HeiTalents.HasHighVoltageWire(caster) ? HeiTalents.HighVoltageQSlowBonus : 0f), 0f, 100f);

        public float RawHitDamage(Unit caster) => (caster?.Agility ?? 0f) * HitDamageAgiMult * EffectiveQDamageScale(caster);
        public float RawShockTickDamage(Unit caster) => (caster?.Agility ?? 0f) * ShockTickAgiMult * EffectiveQDamageScale(caster);
        public float RawPropShockDamage(Unit caster) => (caster?.Agility ?? 0f) * PropShockAgiMult;

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            EffectiveMaxCharges(caster) <= 1 || Charges > 0;

        void SpendChargeOrCooldown(Simulation sim, Unit caster)
        {
            int max = EffectiveMaxCharges(caster);
            if (max <= 1)
            {
                CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
                return;
            }
            float total = EffectiveChargeRestoreTime(caster);
            lastChargeRestoreTotal = total;
            CooldownRemaining = 0f;
            if (sim.Wtf)
            {
                Charges = max;
                ChargeRestoreRemaining = 0f;
                return;
            }
            if (Charges >= max) ChargeRestoreRemaining = total;
            Charges = Math.Max(0, Charges - 1);
        }

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster) =>
            SpendChargeOrCooldown(sim, caster);

        protected internal override void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false)
        {
            if (startCooldown) SpendChargeOrCooldown(sim, caster);
        }

        internal void OnTalentsChanged(Unit caster, int unlockedNode)
        {
            int max = EffectiveMaxCharges(caster);
            float total = EffectiveChargeRestoreTime(caster);
            lastChargeRestoreTotal = total;
            if (max <= 1)
            {
                if (Charges <= 0 && ChargeRestoreRemaining > 0f)
                    CooldownRemaining = Math.Max(CooldownRemaining, ChargeRestoreRemaining);
                if (CooldownRemaining > total) CooldownRemaining = total;
                Charges = MaxCharges;
                ChargeRestoreRemaining = 0f;
                return;
            }

            if (unlockedNode == HeiTalents.ShadowDouble)
            {
                if (CooldownRemaining > 0f)
                {
                    ChargeRestoreRemaining = Math.Min(total, CooldownRemaining);
                    CooldownRemaining = 0f;
                    Charges = Math.Min(max, HeiTalents.ShadowDoubleBonusQCharges);
                }
                else
                {
                    Charges = Math.Min(max, Charges + HeiTalents.ShadowDoubleBonusQCharges);
                }
            }
            else if (Charges > max)
            {
                Charges = max;
            }

            if (Charges >= max) ChargeRestoreRemaining = 0f;
            else if (ChargeRestoreRemaining <= 0f) ChargeRestoreRemaining = total;
            else if (ChargeRestoreRemaining > total) ChargeRestoreRemaining = total;
        }

        public float RefillCharges(Unit caster = null)
        {
            int max = EffectiveMaxCharges(caster);
            float total = EffectiveChargeRestoreTime(caster);
            lastChargeRestoreTotal = total;
            if (max <= 1)
            {
                Charges = MaxCharges;
                ChargeRestoreRemaining = 0f;
                return 0f;
            }
            int missing = Math.Max(0, max - Charges);
            float restored = missing > 0
                ? (ChargeRestoreRemaining > 0f ? ChargeRestoreRemaining : total) + Math.Max(0, missing - 1) * total
                : 0f;
            Charges = max;
            ChargeRestoreRemaining = 0f;
            return restored;
        }

        void StepCharges(Simulation sim, Unit caster, float cdDt)
        {
            int max = EffectiveMaxCharges(caster);
            float total = EffectiveChargeRestoreTime(caster);
            lastChargeRestoreTotal = total;
            if (max <= 1)
            {
                Charges = MaxCharges;
                ChargeRestoreRemaining = 0f;
                return;
            }
            if (sim.Wtf)
            {
                Charges = max;
                ChargeRestoreRemaining = 0f;
                return;
            }
            if (Charges >= max)
            {
                Charges = max;
                ChargeRestoreRemaining = 0f;
                return;
            }
            if (ChargeRestoreRemaining <= 0f) ChargeRestoreRemaining = total;
            ChargeRestoreRemaining -= cdDt;
            while (Charges < max && ChargeRestoreRemaining <= 1e-4f)
            {
                Charges++;
                if (Charges < max) ChargeRestoreRemaining += total;
                else ChargeRestoreRemaining = 0f;
            }
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt) =>
            StepCharges(sim, caster, Simulation.TickDt * caster.TimeScaleFor(TimeChannel.Cooldown));

        public Unit GetTetheredTarget(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null || !caster.IsAlive || TetheredTargetId < 0 || RecastRemaining <= 1e-4f)
                return null;
            var target = sim.GetUnit(TetheredTargetId);
            if (target == null || !target.IsAlive || !target.IsTargetable || !caster.IsSkillOpponent(target))
                return null;
            if (TetherBreakRange > 0f && Vector2.DistanceSquared(caster.Position, target.Position) > TetherBreakRange * TetherBreakRange)
                return null;
            if (sim.IsAuthority && HeiWireTetherModifier.Of(target, caster) == null)
                return null;
            return target;
        }

        public bool HasValidPropTether(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null || !caster.IsAlive || TetheredPropId < 0 || RecastRemaining <= 1e-4f)
                return false;
            if (!sim.IsMapPropAvailable(TetheredPropId))
                return false;
            if (!sim.TryGetMapPropInfo(TetheredPropId, out _, out var propPos, out _, out _))
                return false;
            if (TetherBreakRange > 0f && Vector2.DistanceSquared(caster.Position, propPos) > TetherBreakRange * TetherBreakRange)
                return false;
            return true;
        }

        public bool HasValidDaggerTether(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null || !caster.IsAlive || TetheredDaggerSeq <= 0 || RecastRemaining <= 1e-4f)
                return false;
            var net = HeiDaggerNetwork.Of(caster);
            if (net == null || !net.TryGetDaggerBySeq(TetheredDaggerSeq, out var d))
                return false;
            float maxBreak = MathF.Max(TetherBreakRange, EffectiveAirDaggerRange(caster) + 300f);
            if (maxBreak > 0f && Vector2.DistanceSquared(caster.Position, d.Position) > maxBreak * maxBreak)
                return false;
            return true;
        }

        public bool IsRecastAvailable(Simulation sim, Unit caster) =>
            Recast != null && HeiW.Of(caster)?.IsAirComboActive != true
            && (GetTetheredTarget(sim, caster) != null || HasValidPropTether(sim, caster) || HasValidDaggerTether(sim, caster));

        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            IsRecastAvailable(sim, caster) ? Recast : this;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            float tetherDur = EffectiveTetherDuration(caster);
            if (IsRecastAvailable(sim, caster) && tetherDur > 0f)
            {
                remainingSeconds = RecastRemaining;
                return Math.Clamp(RecastRemaining / tetherDur, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        public override bool HasTargetMark(Unit owner, int targetId, out float remainingSeconds)
        {
            if (TetheredTargetId == targetId && RecastRemaining > 1e-4f)
            {
                remainingSeconds = RecastRemaining;
                return true;
            }
            remainingSeconds = 0f;
            return false;
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target) =>
            sim.EstimateHitDamage(source, target, RawHitDamage(source) + RawShockTickDamage(source) * ShockTicks, magical: true);

        public override bool CanUseInCurrentState(Simulation sim, Unit caster)
        {
            if (caster == null || !caster.IsAlive || Simulation.IsEffectivelyStunned(caster) || caster.IsSilenced)
                return false;
            if (caster.HasModifierActionBlocker || !IsReady || !CanCast(sim, caster))
                return false;
            if (HeiW.Of(caster) is HeiW w && w.IsAirborne && !w.IsAirComboActive && !w.TowSpinActive)
                return !HasNonGrappleActionBlocker(caster, w);
            return base.CanUseInCurrentState(sim, caster);
        }

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            handled = false;
            if (sim == null || caster == null || !caster.IsAlive) return false;
            var w = HeiW.Of(caster);
            if (w != null && w.TowSpinActive)
            {
                handled = false;
                return true;
            }
            if (w == null || !w.IsAirborne || w.IsAirComboActive) return false;
            if (Simulation.IsEffectivelyStunned(caster) || caster.IsSilenced || caster.HasModifierActionBlocker)
                return false;
            if (!IsReady || !CanCast(sim, caster) || HasNonGrappleActionBlocker(caster, w))
                return false;

            caster.modifiers.RemoveAll(m => m is InvisibleModifier);
            ApplyCompleteCooldown(sim, caster);
            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
                sim.RecordCastExecute(caster, idx);
            Execute(sim, caster, target);
            handled = true;
            return true;
        }

        internal static bool HasNonGrappleActionBlocker(Unit caster, HeiW grapple)
        {
            for (int i = 0; i < caster.abilities.Count; i++)
            {
                var ab = caster.abilities[i];
                if (ab != grapple && ab.BlocksActions(caster)) return true;
            }
            return false;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            float normalRange = EffectiveRange(caster);
            float airMaxRange = EffectiveAirDaggerRange(caster);
            var aimPoint = target.Point;
            var dir = Simulation.SafeDirection(caster.Position, aimPoint, caster.Facing, out double aimDist);
            float launchRange = normalRange;
            byte variant = 0;

            if (HeiDaggerNetwork.Of(caster) is HeiDaggerNetwork net
                && !HasEnemyOnSegment(sim, caster, caster.Position, caster.Position + dir * normalRange, HitRadius + Simulation.HullRadius))
            {
                bool foundAir = net.TryFindAirborneDaggerNearPoint(aimPoint, 220f, out var airDagger);
                if (!foundAir && aimDist > normalRange - 80.0)
                    foundAir = net.TryFindAirborneDaggerOnRay(caster.Position, dir, normalRange - 80f, airMaxRange, 90f, out airDagger);
                if (foundAir)
                {
                    Vector2 airPos = airDagger.LaunchDuration > 1e-4f ? airDagger.LaunchEnd : airDagger.Position;
                    float airDist = Vector2.Distance(caster.Position, airPos);
                    if (airDist <= airMaxRange && !HasEnemyCloserToPoint(sim, caster, aimPoint, airPos))
                    {
                        if (Simulation.TryDirection(caster.Position, airPos, out var toAir, out _))
                            dir = toAir;
                        if (airDist > normalRange)
                        {
                            launchRange = MathF.Min(airMaxRange + 48f, airDist + 48f);
                            variant = VariantAirDaggerExtend;
                        }
                    }
                }
            }

            Simulation.Face(caster, dir, instant: true);

            float duration = Speed > 1e-3f ? launchRange / Speed + 0.12f : 0.6f;
            int level = EffectiveCombatLevel(caster);
            var p = ProjectileParams.Linear(HitRadius, level, destroyOnHit: true, dieWithSource: false);
            p.CollisionRadius = CollisionRadius;
            p.StopOnTerrain = false;
            p.StopOnProps = true;
            var proj = sim.LaunchProjectile(caster, this, dir, Speed, launchRange, duration, p);
            if (proj != null) proj.Variant = variant;
            ActiveProjectileId = proj?.Id ?? -1;
        }

        internal override bool ShouldStopProjectileOnProp(Simulation sim, Unit source, Projectile projectile, int propId, MapPropKind kind) =>
            !(projectile != null && projectile.Variant == VariantAirDaggerExtend && projectile.Traveled > EffectiveRange(source) + 1f)
            && TargetsProps && kind != MapPropKind.Manhole && (MapPropDef.IsPullableKind(kind) || MapPropDef.IsConductiveKind(kind));

        protected internal override bool OnProjectilePropHit(Simulation sim, Unit source, Projectile projectile, int propId, Vector2 hitPos, Vector2 hitNormal)
        {
            if (projectile != null && projectile.Id == ActiveProjectileId) ActiveProjectileId = -1;
            if (!TargetsProps) return false;
            if (sim == null || source == null) return false;
            if (!sim.TryGetMapPropInfo(propId, out var kind, out _, out _, out _))
                return false;

            sim.ElectrifyMapProp(propId, source, PropElectrifyDuration, PropShockRange, RawPropShockDamage(source), PropShockStun,
                shockSlowPercent: PropShockSlowPercent, shockSlowDuration: PropShockSlowDuration);

            if (MapPropDef.IsPullableKind(kind))
            {
                ClearUnitTetherOnly(sim, source);
                TetheredTargetId = -1;
                TetheredPropId = propId;
                TetheredDaggerSeq = -1;
                RecastRemaining = EffectiveTetherDuration(source);
            }

            int idx = source.abilities.IndexOf(this);
            if (idx >= 0)
                sim.EmitEvent(source.Id, SimEventKind.AbilityCue, idx, position: hitPos, secondaryId: CueHitProp);
            return false;
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (projectile != null && projectile.Id == ActiveProjectileId) ActiveProjectileId = -1;
            int idx = source.abilities.IndexOf(this);
            var hitPos = target != null ? target.Position : (projectile != null ? projectile.Position : source.Position);
            sim.EmitEvent(source.Id, SimEventKind.AbilityCue, idx, position: hitPos, secondaryId: CueHitUnit);

            if (target == null || !sim.CanAffect(source, target, isDirect: true))
                return;

            float preHp = target.Health;
            float rawHit = RawHitDamage(source);
            float estHit = sim.EstimateHitDamage(source, target, rawHit, magical: true);
            float dealt = 0f;
            if (sim.IsAuthority && rawHit > 0f)
            {
                var prevSource = sim.activeDamageSource;
                sim.activeDamageSource = DamageSourceKind.Ability;
                try { dealt = sim.ApplyMagicalDamage(source, target, rawHit, isDirect: true); }
                finally { sim.activeDamageSource = prevSource; }
            }

            if (sim.WasHitCountered(source, target, dealt) || !sim.SurvivedHit(source, target, preHp, estHit))
                return;
            if (target.Kind == UnitKind.Ward)
                return;

            // Replace any earlier tether held by this Hei (e.g. under WTF mode or switching from a prop).
            if (TetheredTargetId >= 0 && TetheredTargetId != target.Id)
                ClearTether(sim, source);
            TetheredPropId = -1;
            TetheredDaggerSeq = -1;

            float tetherDur = EffectiveTetherDuration(source);
            if (sim.IsAuthority)
            {
                var tether = sim.ApplyModifier<HeiWireTetherModifier>(target, source, tetherDur, isDirect: true);
                if (tether != null)
                {
                    int ticks = Math.Max(1, ShockTicks);
                    float interval = ShockDuration / ticks;
                    tether.TotalDuration = tetherDur;
                    tether.ShockDuration = ShockDuration;
                    tether.ShockTicksRemaining = ticks;
                    tether.ShockInterval = interval;
                    tether.ShockNextIn = interval;
                    tether.ShockTickAgiMult = ShockTickAgiMult * EffectiveQDamageScale(source);
                    tether.ShockSlowPercent = EffectiveShockSlowPercent(source);
                    tether.ShockSlowDuration = ShockSlowDuration;
                    tether.ShockSlowRemaining = ShockSlowDuration;
                    tether.BreakRange = TetherBreakRange;
                    tether.SourceAbilityIndex = idx;
                    float maxLeash = MathF.Max(MinLeashRadius, TetherBreakRange);
                    tether.LeashRadius = Math.Clamp(Vector2.Distance(source.Position, target.Position), MinLeashRadius, maxLeash);
                    tether.MinLeashRadius = MinLeashRadius;
                    tether.LastCasterPos = source.Position;
                    tether.LastVictimPos = target.Position;
                    tether.HasLastPositions = true;
                }
            }

            TetheredTargetId = target.Id;
            RecastRemaining = tetherDur;
        }

        protected internal override bool OnProjectileTerrainHit(Simulation sim, Unit source, Projectile projectile, Vector2 hitPos, Vector2 hitNormal)
        {
            if (projectile != null && projectile.Id == ActiveProjectileId) ActiveProjectileId = -1;
            int idx = source.abilities.IndexOf(this);
            sim.EmitEvent(source.Id, SimEventKind.AbilityCue, idx, position: hitPos, secondaryId: CueHitTerrain);
            return false;
        }

        protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
        {
            if (projectile != null && projectile.Id == ActiveProjectileId) ActiveProjectileId = -1;
        }

        void SyncPullingPropProjectile(Simulation sim)
        {
            if (PullingPropProjectileId < 0) return;
            bool alive = false;
            if (sim != null)
            {
                var projs = sim.Projectiles;
                for (int i = 0; i < projs.Count; i++)
                {
                    if (projs[i].Id == PullingPropProjectileId)
                    {
                        alive = true;
                        break;
                    }
                }
            }
            if (!alive)
            {
                PullingPropId = -1;
                PullingPropProjectileId = -1;
            }
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            StepCharges(sim, caster, cdDt);
            SyncPullingPropProjectile(sim);
            if (RecastRemaining <= 0f && TetheredTargetId < 0 && TetheredPropId < 0 && TetheredDaggerSeq <= 0) return;

            RecastRemaining = Math.Max(0f, RecastRemaining - dt);
            if (RecastRemaining <= 1e-4f)
            {
                ClearTether(sim, caster);
                return;
            }
            if (TetheredTargetId >= 0)
            {
                if (GetTetheredTarget(sim, caster) == null)
                    ClearTether(sim, caster);
            }
            else if (TetheredPropId >= 0)
            {
                if (!HasValidPropTether(sim, caster))
                    ClearTether(sim, caster);
            }
            else if (TetheredDaggerSeq > 0)
            {
                if (!HasValidDaggerTether(sim, caster))
                    ClearTether(sim, caster);
            }
        }

        protected internal override void OnProjectileStep(Simulation sim, Unit source, Projectile projectile, Vector2 fromPos, Vector2 toPos)
        {
            if (sim == null || source == null || !source.IsAlive || projectile == null
                || projectile.Id != ActiveProjectileId || projectile.PendingEnd != null || projectile.Parried)
                return;

            float normalRange = EffectiveRange(source);
            bool extendedAir = projectile.Variant == VariantAirDaggerExtend;
            bool pastNormalRange = extendedAir && projectile.Traveled > normalRange + 1f;
            if (extendedAir && projectile.Traveled >= normalRange - 1f)
            {
                var pr = projectile.Params;
                if (pr.HitUnits || pr.CollideWithAttacks || pr.StopOnProps)
                {
                    pr.HitUnits = false;
                    pr.CollideWithAttacks = false;
                    pr.StopOnProps = false;
                    projectile.Params = pr;
                }
            }

            if (HeiDaggerNetwork.Of(source) is HeiDaggerNetwork net
                && net.TryFindDaggerOnSegment(fromPos, toPos, pastNormalRange ? 76f : 58f, out var hitDagger, airborneOnly: pastNormalRange))
            {
                // Prefer hooking an enemy over a nearby dagger: if any valid enemy lies along the cable's
                // remaining normal-range path, let the projectile pass over the dagger and hit the enemy.
                if (!pastNormalRange)
                {
                    float remNormal = MathF.Max(0f, normalRange - projectile.Traveled);
                    var normalEnd = toPos + projectile.Direction * remNormal;
                    if (HasEnemyOnSegment(sim, source, fromPos, normalEnd, HitRadius + Simulation.HullRadius))
                        return;
                }

                projectile.PendingEnd = ProjectileEnd.Blocked;
                ActiveProjectileId = -1;
                ClearUnitTetherOnly(sim, source);
                TetheredTargetId = -1;
                TetheredPropId = -1;
                TetheredDaggerSeq = hitDagger.Seq;
                RecastRemaining = EffectiveTetherDuration(source);
                net.LaunchDaggerToAirHover(sim, source, hitDagger.Seq, hitDagger.Position, out var startPos);
                int qIdx = source.abilities.IndexOf(this);
                if (qIdx >= 0)
                {
                    sim.EmitEvent(source.Id, SimEventKind.AbilityCue, qIdx, position: startPos, secondaryId: CueHitProp);
                    sim.EmitEvent(source.Id, SimEventKind.AbilityCue, qIdx, position: startPos, secondaryId: CueDaggerAirLaunch);
                }
            }
        }

        static bool HasEnemyOnSegment(Simulation sim, Unit source, Vector2 from, Vector2 to, float hitRadius)
        {
            if (sim == null || source == null || hitRadius < 0f) return false;
            float hitSq = hitRadius * hitRadius;
            var seg = to - from;
            float lenSq = seg.LengthSquared();
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || u.Kind == UnitKind.Ward || !u.IsAlive || u.IsHiddenFromMap) continue;
                if (!sim.CanHitEnemy(source, u, isDirect: true)) continue;
                if (sim.IsCamouflagedFrom(u, source)) continue;
                var pos = sim.SeenPosition(source, u);
                float t = lenSq > 1e-6f ? Math.Clamp(Vector2.Dot(pos - from, seg) / lenSq, 0f, 1f) : 0f;
                if (Vector2.DistanceSquared(pos, from + seg * t) <= hitSq)
                    return true;
            }
            return false;
        }

        static bool HasEnemyCloserToPoint(Simulation sim, Unit source, Vector2 aimPoint, Vector2 daggerPos)
        {
            if (sim == null || source == null) return false;
            float daggerDistSq = Vector2.DistanceSquared(aimPoint, daggerPos);
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || u.Kind == UnitKind.Ward || !u.IsAlive || u.IsHiddenFromMap) continue;
                if (!sim.CanHitEnemy(source, u, isDirect: true)) continue;
                if (sim.IsCamouflagedFrom(u, source)) continue;
                var pos = sim.SeenPosition(source, u);
                if (Vector2.DistanceSquared(aimPoint, pos) < daggerDistSq)
                    return true;
            }
            return false;
        }

        internal override void FollowAfterDashes(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null || !caster.IsAlive)
                return;
            SyncPullingPropProjectile(sim);
            if (TetheredDaggerSeq > 0)
            {
                if (!HasValidDaggerTether(sim, caster))
                    ClearTether(sim, caster);
                return;
            }
            if (TetheredPropId >= 0)
            {
                if (!HasValidPropTether(sim, caster))
                    ClearTether(sim, caster);
                return;
            }
            if (!sim.IsAuthority || !HasActiveUnitTether)
                return;
            var victim = sim.GetUnit(TetheredTargetId);
            if (victim == null || !victim.IsAlive || !victim.IsTargetable || !caster.IsSkillOpponent(victim))
                return;
            var tether = HeiWireTetherModifier.Of(victim, caster);
            if (tether == null || tether.IsTowed)
                return;

            if (!Simulation.CanGrabEnemy(sim, caster, victim, EffectiveCombatLevel(caster), maintainingLeash: true))
            {
                tether.LastCasterPos = caster.Position;
                tether.LastVictimPos = victim.Position;
                tether.HasLastPositions = true;
                return;
            }

            float curDist = Vector2.Distance(caster.Position, victim.Position);
            if (tether.BreakRange > 0f && curDist > tether.BreakRange)
            {
                ClearTether(sim, caster);
                return;
            }

            if (victim.Knockback is KnockbackState wKb
                && wKb.ClockOwnerId == caster.Id
                && (uint)wKb.SourceAbilityIndex < (uint)caster.abilities.Count
                && caster.abilities[wKb.SourceAbilityIndex] is HeiW)
            {
                if (curDist > tether.LeashRadius)
                    tether.LeashRadius = tether.BreakRange > 0f
                        ? MathF.Min(tether.BreakRange, curDist)
                        : curDist;
                tether.LastCasterPos = caster.Position;
                tether.LastVictimPos = victim.Position;
                tether.HasLastPositions = true;
                return;
            }

            if (tether.HasLastPositions)
            {
                float distFromPrevVictim = Vector2.Distance(caster.Position, tether.LastVictimPos);
                if (distFromPrevVictim > tether.LeashRadius)
                    tether.LeashRadius = tether.BreakRange > 0f
                        ? MathF.Min(tether.BreakRange, distFromPrevVictim)
                        : distFromPrevVictim;
            }

            if (curDist > tether.LeashRadius + 0.5f && curDist > 1e-4f)
            {
                Vector2 preClampPos = victim.Position;
                Vector2 dir = (preClampPos - caster.Position) / curDist;
                Vector2 desired = caster.Position + dir * tether.LeashRadius;
                Vector2 safePos = desired;

                if (sim.Nav != null && sim.Nav.IsLoaded)
                {
                    Vector2 traceFrom = tether.HasLastPositions ? tether.LastVictimPos : caster.Position;
                    if (!sim.Nav.TraceSegment(traceFrom, desired, out var hit))
                        safePos = hit;
                    if (!sim.Nav.IsWalkablePoint(safePos.X, safePos.Y))
                        safePos = sim.FindClearSpace(victim, safePos);
                    if (tether.HasLastPositions
                        && Vector2.DistanceSquared(caster.Position, safePos) > Vector2.DistanceSquared(caster.Position, tether.LastVictimPos)
                        && Vector2.Distance(caster.Position, tether.LastVictimPos) <= tether.LeashRadius + 1f
                        && sim.Nav.IsWalkablePoint(tether.LastVictimPos.X, tether.LastVictimPos.Y))
                    {
                        safePos = tether.LastVictimPos;
                    }
                }

                victim.Position = safePos;
                if (victim.Dash is DashState dash)
                {
                    Vector2 dashVec = dash.Destination - safePos;
                    if (dashVec.LengthSquared() <= 1e-4f)
                        dashVec = preClampPos - dash.From;
                    if (dashVec.LengthSquared() > 1e-4f && Vector2.Dot(Vector2.Normalize(dashVec), dir) > 0.1f)
                        sim.EndDash(victim, DashEnd.Interrupted);
                }
                if (victim.Knockback is KnockbackState kb && Vector2.Dot(kb.End - kb.Start, dir) > 0f)
                    victim.Knockback = null;
            }
            else if (curDist < tether.LeashRadius)
            {
                tether.LeashRadius = MathF.Max(tether.MinLeashRadius, curDist);
            }

            tether.LastCasterPos = caster.Position;
            tether.LastVictimPos = victim.Position;
            tether.HasLastPositions = true;
        }

        internal void ClearTetherLocal()
        {
            TetheredTargetId = -1;
            TetheredPropId = -1;
            TetheredDaggerSeq = -1;
            RecastRemaining = 0f;
        }

        void ClearUnitTetherOnly(Simulation sim, Unit caster)
        {
            int targetId = TetheredTargetId;
            TetheredTargetId = -1;
            if (sim != null && sim.IsAuthority && targetId >= 0 && sim.GetUnit(targetId) is Unit target)
            {
                for (int i = target.modifiers.Count - 1; i >= 0; i--)
                    if (target.modifiers[i] is HeiWireTetherModifier m && m.Caster == caster)
                        target.modifiers.RemoveAt(i);
            }
        }

        internal void ClearTether(Simulation sim, Unit caster)
        {
            ClearUnitTetherOnly(sim, caster);
            ClearTetherLocal();
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            PullingPropId = -1;
            PullingPropProjectileId = -1;
            ClearTether(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            ActiveProjectileId = -1;
            PullingPropId = -1;
            PullingPropProjectileId = -1;
            ClearTether(sim, caster);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            CancelActive(sim, caster);
            Charges = EffectiveMaxCharges(caster);
            ChargeRestoreRemaining = 0f;
            lastChargeRestoreTotal = EffectiveChargeRestoreTime(caster);
        }

        internal override void WriteState(BinaryWriter w)
        {
            int maxAllowed = MaxCharges + HeiTalents.ShadowDoubleBonusQCharges;
            w.Write(ActiveProjectileId);
            w.Write(TetheredTargetId);
            w.Write(TetheredPropId);
            w.Write(TetheredDaggerSeq);
            w.Write(PullingPropId);
            w.Write(PullingPropProjectileId);
            w.Write(RecastRemaining);
            w.Write(TargetsProps);
            w.Write((byte)Math.Clamp(Charges, 0, maxAllowed));
            w.Write(ChargeRestoreRemaining);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            ActiveProjectileId = r.ReadInt32();
            TetheredTargetId = r.ReadInt32();
            TetheredPropId = r.ReadInt32();
            TetheredDaggerSeq = r.ReadInt32();
            PullingPropId = r.ReadInt32();
            PullingPropProjectileId = r.ReadInt32();
            RecastRemaining = r.ReadSingle();
            TargetsProps = r.ReadBoolean();
            int charges = r.ReadByte();
            float restoreRem = r.ReadSingle();
            int maxAllowed = MaxCharges + HeiTalents.ShadowDoubleBonusQCharges;
            if (ActiveProjectileId < -1 || TetheredTargetId < -1 || TetheredPropId < -1
                || TetheredDaggerSeq < -1
                || PullingPropId < -1 || PullingPropProjectileId < -1
                || !(RecastRemaining >= 0f && RecastRemaining <= 30f)
                || charges > maxAllowed
                || !(restoreRem >= 0f && restoreRem <= 120f))
                throw new InvalidDataException("Bad HeiQ snapshot state.");
            Charges = charges;
            ChargeRestoreRemaining = restoreRem;
            lastChargeRestoreTotal = EffectiveChargeRestoreTime(caster);
        }

        internal override void ResetSnapshotState()
        {
            ActiveProjectileId = -1;
            TetheredTargetId = -1;
            TetheredPropId = -1;
            TetheredDaggerSeq = -1;
            PullingPropId = -1;
            PullingPropProjectileId = -1;
            RecastRemaining = 0f;
            TargetsProps = true;
            Charges = MaxCharges;
            ChargeRestoreRemaining = 0f;
        }
    }
}
