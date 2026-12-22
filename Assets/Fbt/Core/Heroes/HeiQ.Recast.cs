using System;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Hei Q recast (hei_q_recast): yanks the wire-tethered enemy or electrified street prop directly toward Hei.
    /// </summary>
    public sealed class HeiQRecast : Ability, IRightClickToggleAbility
    {
        public const string Name = "hei_q_recast";
        public const byte VariantAirThrow = 1;
        public const byte VariantGroundThrow = 2;

        public static bool IsSpinThrowVariant(byte variant) =>
            variant == VariantAirThrow || variant == VariantGroundThrow;

        public int CombatLevel { get; set; } = 0;
        public float PullSpeed { get; set; } = 4800f;
        public float PullStopDistance { get; set; } = 125f;
        public float MaxPullDistance { get; set; } = 1100f;
        public float PullDamageAgiMult { get; set; } = 0.42f;
        public float PropPullSpeed { get; set; } = 3700f;
        public float PropHeavyAgiMult { get; set; } = 1.06f;
        public float PropLightAgiMult { get; set; } = 0.80f;
        public float PropHeavyStun { get; set; } = 0.55f;
        public float PropLightStun { get; set; } = 0.35f;
        public HeiQ Primary { get; internal set; }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => CombatLevel > 0 ? Simulation.BoostCombatLevel(caster, CombatLevel) : 0;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override bool AimOnHudClick => true;
        public override float RangeHint => HeiW.TowThrowMaxRange;
        public override float RangeHintFor(Unit caster) =>
            Primary != null && Primary.HasActiveDaggerTether ? HeiTalents.DaggerAirMoveMaxRange : HeiW.TowThrowMaxRange;
        public override float AreaHintFor(Unit caster) => HeiW.TowThrowImpactRadius;
        public override Vector2 ClampAreaCenter(Simulation sim, Unit caster, Vector2 point)
        {
            if (Primary != null && Primary.HasActiveDaggerTether)
                return ClampDaggerLaunchPoint(caster, point);
            return HeiW.Of(caster) is HeiW w ? w.PreviewAirThrowPoint(sim, caster, point) : point;
        }

        static Vector2 ClampDaggerLaunchPoint(Unit caster, Vector2 aimPt)
        {
            if (caster == null) return aimPt;
            if (!Simulation.IsFinite(aimPt))
                return caster.Position + Simulation.SafeForward(caster) * 320f;
            var delta = aimPt - caster.Position;
            float maxR = HeiTalents.DaggerAirMoveMaxRange;
            if (delta.LengthSquared() > maxR * maxR)
                return caster.Position + Vector2.Normalize(delta) * maxR;
            return aimPt;
        }

        bool TryLaunchTetheredDagger(Simulation sim, Unit caster, CastTarget target)
        {
            if (Primary == null || !Primary.HasValidDaggerTether(sim, caster))
                return false;

            Vector2 aimPt = ClampDaggerLaunchPoint(caster, target.Point);
            var net = HeiDaggerNetwork.Of(caster);
            if (net == null || !net.LaunchDaggerToAirHover(sim, caster, Primary.TetheredDaggerSeq, aimPt, out var startPos))
            {
                Primary.ClearTether(sim, caster);
                return true;
            }

            if (Simulation.TryDirection(caster.Position, aimPt, out var aimDir, out _))
                Simulation.Face(caster, aimDir, instant: true);
            Primary.ClearTether(sim, caster);
            int qIdx = caster.abilities.IndexOf(Primary);
            if (qIdx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, qIdx, position: startPos, secondaryId: HeiQ.CueDaggerAirLaunch);
            return true;
        }
        public override bool IsToggleOn(Unit caster) => Primary != null && !Primary.TargetsProps;

        bool IRightClickToggleAbility.CanRightClickToggle(Unit caster) =>
            Primary != null && ((IRightClickToggleAbility)Primary).CanRightClickToggle(caster);
        bool IRightClickToggleAbility.ToggleRightClickMode(Simulation sim, Unit caster) =>
            Primary != null && ((IRightClickToggleAbility)Primary).ToggleRightClickMode(sim, caster);

        public static HeiQRecast FromData()
        {
            var data = HeroData.Ability(Name);
            var v = Kv1.Block(data, "AbilityValues");
            return new HeiQRecast
            {
                CombatLevel = Math.Max(0, (int)Kv1.Float(data, "CombatLevel", 0f)),
                CastTime = Kv1.Float(v, "custom_cast_time", 0.10f),
                Cooldown = Kv1.Float(v, "custom_cooldown", 0f),
                PullSpeed = Math.Max(200f, Kv1.Float(v, "pull_speed", 4800f)),
                PullStopDistance = Math.Max(60f, Kv1.Float(v, "pull_stop_distance", 125f)),
                MaxPullDistance = Math.Max(100f, Kv1.Float(v, "max_pull_distance", 1100f)),
                PullDamageAgiMult = Math.Max(0f, Kv1.Float(v, "pull_damage_agi_mult", 0.42f)),
                PropPullSpeed = Math.Max(200f, Kv1.Float(v, "prop_pull_speed", 3700f)),
                PropHeavyAgiMult = Math.Max(0f, Kv1.Float(v, "prop_heavy_agi_mult", 1.06f)),
                PropLightAgiMult = Math.Max(0f, Kv1.Float(v, "prop_light_agi_mult", 0.80f)),
                PropHeavyStun = Math.Max(0f, Kv1.Float(v, "prop_heavy_stun", 0.55f)),
                PropLightStun = Math.Max(0f, Kv1.Float(v, "prop_light_stun", 0.35f)),
            };
        }

        public static HeiQRecast Of(Unit unit) => unit?.FindAbility<HeiQRecast>();

        public float RawPullDamage(Unit caster) => (caster?.Agility ?? 0f) * PullDamageAgiMult * HeiQ.EffectiveQDamageScale(caster);
        public float RawPropHeavyDamage(Unit caster) => (caster?.Agility ?? 0f) * PropHeavyAgiMult;
        public float RawPropLightDamage(Unit caster) => (caster?.Agility ?? 0f) * PropLightAgiMult;
        public float RawAirPropHeavyDamage(Unit caster) => RawPropHeavyDamage(caster) * HeiTalents.AirPropThrowDamageMultiplier;
        public float RawAirPropLightDamage(Unit caster) => RawPropLightDamage(caster) * HeiTalents.AirPropThrowDamageMultiplier;
        public float AirPropHeavyStun => PropHeavyStun + HeiTalents.AirPropThrowStunBonus;
        public float AirPropLightStun => PropLightStun + HeiTalents.AirPropThrowStunBonus;

        public override bool CanUseInCurrentState(Simulation sim, Unit caster)
        {
            if (caster == null || !caster.IsAlive || Simulation.IsEffectivelyStunned(caster) || caster.IsSilenced)
                return false;
            if (caster.HasModifierActionBlocker || !IsReady || !CanCast(sim, caster))
                return false;
            if (HeiW.Of(caster) is HeiW w && w.IsAirborne && !w.IsAirComboActive)
                return !HeiQ.HasNonGrappleActionBlocker(caster, w);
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
            if (!IsReady || !CanCast(sim, caster) || HeiQ.HasNonGrappleActionBlocker(caster, w))
                return false;

            caster.modifiers.RemoveAll(m => m is InvisibleModifier);
            if (TryLaunchTetheredDagger(sim, caster, target))
            {
                handled = true;
                return true;
            }
            var aimPt = target.Point;
            if (w.IsGroundPulling)
            {
                if (w.StartGroundSpinThrow(sim, caster, aimPt))
                {
                    handled = true;
                    return true;
                }
            }
            if (!w.IsTowing)
                w.TryStartTow(sim, caster);

            if (w.IsTowing)
            {
                // Pure ground-point aim ("обычный таргет"): never hijack clicks if cursor brushes the orbiting victim!
                if (w.StartTowSpinThrow(sim, caster, aimPt))
                {
                    handled = true;
                    return true;
                }
            }

            Execute(sim, caster, target);
            handled = true;
            return true;
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            Primary != null && Primary.IsRecastAvailable(sim, caster) && HeiW.Of(caster)?.TowSpinActive != true;

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target) =>
            Primary != null && Primary.IsRecastAvailable(sim, caster);

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Primary != null)
                return Primary.ActiveWindowFraction(sim, caster, out remainingSeconds);
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var target = Primary?.GetTetheredTarget(sim, caster);
            if (target != null && Simulation.TryDirection(caster.Position, target.Position, out var toTarget, out _))
                Simulation.Face(caster, toTarget, instant: true);
            else if (Primary != null && Primary.TetheredPropId >= 0
                && sim.TryGetMapPropInfo(Primary.TetheredPropId, out _, out var propPos, out _, out _)
                && Simulation.TryDirection(caster.Position, propPos, out var toProp, out _))
                Simulation.Face(caster, toProp, instant: true);
            else if (Primary != null && Primary.TetheredDaggerSeq > 0
                && HeiDaggerNetwork.Of(caster) is HeiDaggerNetwork net
                && net.TryGetDaggerBySeq(Primary.TetheredDaggerSeq, out var d)
                && Simulation.TryDirection(caster.Position, d.Position, out var toDagger, out _))
                Simulation.Face(caster, toDagger, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (Primary == null) return;
            if (TryLaunchTetheredDagger(sim, caster, target))
                return;
            var w = HeiW.Of(caster);
            if (w != null && w.StartGroundSpinThrow(sim, caster, target.Point))
                return;
            Primary.ClearTether(sim, caster);
        }

        internal void RipFromHeiWeb(Simulation sim, Unit caster, Unit victim)
        {
            if (!sim.IsAuthority || victim == null) return;
            bool ripped = false;
            for (int i = victim.modifiers.Count - 1; i >= 0; i--)
            {
                if (victim.modifiers[i] is HeiWebTrapModifier webTrap)
                {
                    ripped = true;
                    victim.modifiers.RemoveAt(i);
                    HeiF.Of(webTrap.Caster)?.AbortWeaveIfTargeting(sim, victim.Id);
                }
            }
            if (ripped && Primary != null)
            {
                int qIdx = caster.abilities.IndexOf(Primary);
                if (qIdx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, qIdx, position: victim.Position, secondaryId: HeiQ.CueWebRip);
            }
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (sim == null || projectile == null || projectile.MapPropId < 0) return 0f;
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            bool heavy = MapPropDef.IsHeavyPullableKind(sim.GetMapPropKind(projectile.MapPropId));
            float rawDmg = (attacker?.Agility ?? 0f) * (heavy ? PropHeavyAgiMult : PropLightAgiMult);
            if (projectile.Variant == VariantAirThrow)
                rawDmg *= HeiTalents.AirPropThrowDamageMultiplier;
            return sim.EstimateHitDamage(attacker, target, rawDmg, magical: true);
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (sim == null || source == null || projectile == null || target == null || projectile.MapPropId < 0)
                return;
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            if (attacker == null || target.Kind == UnitKind.Ward || !sim.CanAffect(attacker, target, isDirect: true))
                return;

            bool heavy = MapPropDef.IsHeavyPullableKind(sim.GetMapPropKind(projectile.MapPropId));
            float rawDmg = attacker.Agility * (heavy ? PropHeavyAgiMult : PropLightAgiMult);
            float stunDur = heavy ? PropHeavyStun : PropLightStun;
            if (projectile.Variant == VariantAirThrow)
            {
                rawDmg *= HeiTalents.AirPropThrowDamageMultiplier;
                stunDur += HeiTalents.AirPropThrowStunBonus;
            }
            float preHp = target.Health;
            float estDmg = sim.EstimateHitDamage(attacker, target, rawDmg, magical: true);
            float dealt = 0f;
            if (sim.IsAuthority && rawDmg > 0f)
            {
                var prevSource = sim.activeDamageSource;
                sim.activeDamageSource = DamageSourceKind.Ability;
                try { dealt = sim.ApplyMagicalDamage(attacker, target, rawDmg, isDirect: true); }
                finally { sim.activeDamageSource = prevSource; }
            }

            bool countered = rawDmg > 0f ? sim.WasHitCountered(attacker, target, dealt) : sim.IsCounterBlocked(attacker, target);
            if (countered) return;

            if (sim.IsAuthority && target.IsAlive && target.IsTargetable && stunDur > 0f)
                sim.ApplyModifier<StunModifier>(target, attacker, stunDur, isDirect: true);
            if (sim.CanDisplaceAfterHit(attacker, target, preHp, sim.IsAuthority ? dealt : estDmg))
                sim.ApplyKnockback(target, attacker, projectile.Direction, 140f, 0.18f, height: 24f, isDirect: true, source: this);

            var q = Primary ?? HeiQ.Of(source);
            if (q != null)
            {
                int qIdx = source.abilities.IndexOf(q);
                if (qIdx >= 0)
                    sim.EmitEvent(source.Id, SimEventKind.AbilityCue, qIdx, position: target.Position, secondaryId: HeiQ.CuePropImpact);
            }
        }

        protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
        {
            if (sim == null || projectile == null || projectile.MapPropId < 0)
                return;

            var q = Primary ?? HeiQ.Of(source);
            if (q != null && (q.PullingPropProjectileId == projectile.Id || q.PullingPropId == projectile.MapPropId))
            {
                q.PullingPropId = -1;
                q.PullingPropProjectileId = -1;
            }

            // Prop already destroyed/detonated mid-flight or on projectile hit: skip touchdown AoE, landing, and electrification.
            if (!sim.IsMapPropIntact(projectile.MapPropId))
                return;

            if (IsSpinThrowVariant(projectile.Variant) && source != null)
            {
                var attacker = sim.EffectiveProjectileAttacker(projectile, source);
                if (sim.IsAuthority && attacker != null)
                {
                    bool heavy = MapPropDef.IsHeavyPullableKind(sim.GetMapPropKind(projectile.MapPropId));
                    float rawDmg = attacker.Agility * (heavy ? PropHeavyAgiMult : PropLightAgiMult);
                    float stunDur = heavy ? PropHeavyStun : PropLightStun;
                    if (projectile.Variant == VariantAirThrow)
                    {
                        rawDmg *= HeiTalents.AirPropThrowDamageMultiplier;
                        stunDur += HeiTalents.AirPropThrowStunBonus;
                    }
                    float r2 = HeiW.TowThrowImpactRadius * HeiW.TowThrowImpactRadius;
                    var units = sim.Units;
                    for (int i = 0; i < units.Count; i++)
                    {
                        var target = units[i];
                        if (target == null || !target.IsAlive || !target.IsTargetable
                            || target.Kind == UnitKind.Ward)
                            continue;
                        if (projectile.hitTimes.ContainsKey(target.Id))
                            continue;
                        if (Vector2.DistanceSquared(projectile.Position, target.Position) > r2)
                            continue;
                        if (!sim.CanHitEnemy(attacker, target, isDirect: false))
                            continue;

                        float preHp = target.Health;
                        float dealt = 0f;
                        if (rawDmg > 0f)
                        {
                            var prevSource = sim.activeDamageSource;
                            sim.activeDamageSource = DamageSourceKind.Ability;
                            try { dealt = sim.ApplyMagicalDamage(attacker, target, rawDmg, isDirect: false); }
                            finally { sim.activeDamageSource = prevSource; }
                        }
                        if (rawDmg > 0f && sim.WasHitCountered(attacker, target, dealt)) continue;
                        var pushDir = Simulation.SafeDirection(projectile.Position, target.Position, projectile.Direction, out _);
                        if (target.IsAlive && target.IsTargetable && stunDur > 0f)
                            sim.ApplyModifier<StunModifier>(target, attacker, stunDur, isDirect: false);
                        if (sim.CanDisplaceAfterHit(attacker, target, preHp, dealt))
                        {
                            sim.ApplyKnockback(target, attacker, pushDir, 150f, 0.18f, height: 24f, isDirect: false, source: this);
                        }
                        if (sim.IsMapPropIntact(projectile.MapPropId))
                            sim.NotifyMapPropUnitImpact(projectile.MapPropId, target, projectile.Position, pushDir);
                    }
                }
                var w = HeiW.Of(source);
                int wIdx = w != null ? source.abilities.IndexOf(w) : -1;
                if (wIdx >= 0)
                    sim.EmitEvent(source.Id, SimEventKind.AbilityCue, wIdx, position: projectile.Position, secondaryId: HeiW.CueTowThrowImpact);

                if (!sim.IsMapPropIntact(projectile.MapPropId))
                    return;
            }

            float yaw = MathF.Atan2(projectile.Direction.Y, projectile.Direction.X);
            sim.LandMapProp(projectile.MapPropId, projectile.Position, yaw);

            if (q != null && source != null)
            {
                sim.ElectrifyMapProp(projectile.MapPropId, source, q.PropElectrifyDuration, q.PropShockRange,
                    q.RawPropShockDamage(source), q.PropShockStun,
                    shockSlowPercent: q.PropShockSlowPercent, shockSlowDuration: q.PropShockSlowDuration);
            }
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (caster?.Casting == this) sim?.CancelCast(caster, startCooldown: false);
        }
    }
}
