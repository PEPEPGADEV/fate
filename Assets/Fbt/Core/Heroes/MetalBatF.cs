using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Metal Bat F (metal_bat_f — Savage Tornado):
    /// 0.26 s cast (accelerated by Fighting Spirit, preserves move orders), 25.0 s CD, mobile 2.4 s (+0.8 s w/ Yellow 3
    /// Hurricane Tornado) whirlwind spin granting +10% move speed (+17.5% &amp; move-speed slow immunity w/ Hurricane Tornado)
    /// and LVL 2 defense (LVL 3 w/ Hurricane Tornado) that is bypassed/pierced by unit-targeted skills, ticking every 0.30 s
    /// (380 u radius, 0.40 × STR, light inward pull on ticks 1..N-1, 0.65 s stun + 300 u outward bowling knockback on the
    /// final tick), deflecting non-targeted projectiles ONLY (never kicks street props). Cancels on Stop or casting Q, E, R, T, or G.
    /// </summary>
    public sealed class MetalBatF : Ability, IProjectileReflector
    {
        public const string Name = "metal_bat_f";
        public override bool IsDefensiveAbility(Unit caster) => true;
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.FlurryCounter;
        public const int CueSpinStart = 1;
        public const int CueSpinTick = 2;
        public const int CueSpinFinisher = 3;
        public const int CueSpinDeflect = 4;
        public const int CueSpinTickHit = 5;
        public const int CueSpinFinisherHit = 6;

        public int CombatLevel { get; set; } = 2;
        public int DeflectLevel { get; private set; } = 2;
        public float SpinDuration { get; private set; } = 2.4f;
        public float SpinTickInterval { get; private set; } = 0.30f;
        public float SpinRadius { get; private set; } = 380f;
        public float SpinMoveSpeedPct { get; private set; } = 10f;
        public float TickDamageMultiplier { get; private set; } = 0.30f;
        public float PullDistance { get; private set; } = 95f;
        public float PullDuration { get; private set; } = 0.16f;
        public float FinalStunDuration { get; private set; } = 0.65f;
        public float FinalKnockbackDistance { get; private set; } = 300f;
        public float FinalKnockbackDuration { get; private set; } = 0.26f;

        public bool IsSpinning { get; private set; }
        public float SpinRemaining { get; private set; }
        public float TickAccum { get; private set; }
        public int TicksDone { get; private set; }

        public static MetalBatF Of(Unit unit) => unit?.FindAbility<MetalBatF>();

        public static MetalBatF FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            return new MetalBatF
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 2f)),
                CastTime = Kv1.Float(v, "custom_cast_time", 0.26f),
                Cooldown = Kv1.Float(v, "custom_cooldown", 25.0f),
                DeflectLevel = Math.Clamp((int)Kv1.Float(v, "deflect_level", 2f), 1, 5),
                SpinDuration = Math.Max(0.3f, Kv1.Float(v, "spin_duration", 2.4f)),
                SpinTickInterval = Math.Max(0.05f, Kv1.Float(v, "spin_tick_interval", 0.30f)),
                SpinRadius = Math.Max(60f, Kv1.Float(v, "spin_radius", 380f)),
                SpinMoveSpeedPct = Math.Max(0f, Kv1.Float(v, "spin_move_speed_pct", 10f)),
                TickDamageMultiplier = Kv1.Float(v, "tick_damage_multiplier", 0.30f),
                PullDistance = Math.Max(0f, Kv1.Float(v, "pull_distance", 95f)),
                PullDuration = Math.Max(0.05f, Kv1.Float(v, "pull_duration", 0.16f)),
                FinalStunDuration = Math.Max(0f, Kv1.Float(v, "final_stun_duration", 0.65f)),
                FinalKnockbackDistance = Math.Max(0f, Kv1.Float(v, "final_knockback_distance", 300f)),
                FinalKnockbackDuration = Math.Max(0.05f, Kv1.Float(v, "final_knockback_duration", 0.26f)),
            };
        }

        public float EffectiveSpinDuration(Unit caster) =>
            SpinDuration + (MetalBatTalents.HasHurricaneTornado(caster) ? MetalBatTalents.HurricaneTornadoDurationBonus : 0f);

        public float EffectiveSpinMoveSpeedPct(Unit caster) =>
            SpinMoveSpeedPct + (MetalBatTalents.HasHurricaneTornado(caster) ? MetalBatTalents.HurricaneTornadoMoveSpeedBonusPct : 0f);

        public int EffectiveDeflectLevel(Unit caster) =>
            Simulation.BoostDefenseLevel(caster, DeflectLevel
                + (MetalBatTalents.HasHurricaneTornado(caster) ? MetalBatTalents.HurricaneTornadoDeflectLevelBonus : 0));

        protected override float MinCastTime => CastTime * MetalBatD.MinCastSpeedScale;
        public override float CastTimeFor(Unit caster) => CastTime * MetalBatD.CastTimeScaleFor(caster);
        public override float CastAnimationRateScale(Unit caster) => MetalBatD.CastSpeedMultiplierFor(caster);

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => SpinRadius;
        public override float AreaHint => SpinRadius;
        internal override bool PreservesMoveOnCast => true;
        internal override bool CollidesKnockbackWithUnits => true;
        internal override bool IgnoresMoveSpeedSlowsActive(Unit caster) =>
            IsSpinning && MetalBatTalents.HasHurricaneTornado(caster);

        protected internal override bool CanCast(Simulation sim, Unit caster) => !IsSpinning;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            float total = EffectiveSpinDuration(caster);
            if (IsSpinning && total > 0f)
            {
                remainingSeconds = SpinRemaining;
                return Math.Clamp(SpinRemaining / total, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        internal override bool BlocksOrder(Unit caster, Order order)
        {
            if (IsSpinning && order.Kind == OrderKind.Stop)
            {
                ClearSpinState();
                // Strip our active spin defense synchronously on Stop order as well.
                if (caster != null)
                {
                    int idx = caster.abilities.IndexOf(this);
                    for (int i = caster.modifiers.Count - 1; i >= 0; i--)
                        if (caster.modifiers[i] is DefenseModifier dm && dm.SourceAbility == idx)
                            caster.modifiers.RemoveAt(i);
                }
            }
            return false;
        }

        internal override void OnOwnerOtherCastStart(Simulation sim, Unit caster, Ability other)
        {
            if (IsSpinning && (other is MetalBatQ or MetalBatE or MetalBatR or MetalBatTUnbroken or MetalBatTCatch or MetalBatCombo))
                EndSpin(sim, caster);
        }

        static Vector2 SpinAimDirection(Unit caster)
        {
            if (caster.MoveTarget is Vector2 goal && Simulation.TryDirection(caster.Position, goal, out var mvDir, out _))
                return mvDir;
            return Simulation.SafeForward(caster);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            IsSpinning = true;
            SpinRemaining = EffectiveSpinDuration(caster);
            TickAccum = 0f;
            TicksDone = 0;

            int defLvl = EffectiveDeflectLevel(caster);
            sim.ApplyDefense(caster, caster, defLvl, SpinRemaining + 0.10f, 360f, ParryKind.None,
                source: this, persistent: false, projectilesOnly: false, bypassedByUnitTarget: true);

            var d = MetalBatD.Of(caster);
            d?.SyncSpiritAura(sim, caster);
            d?.BatEverythingInArc(sim, caster, this, SpinAimDirection(caster), SpinRadius, 360f,
                defLvl, includeMapProps: false, maxProps: 0, clickPoint: caster.MoveTarget, skipUnitTargetedEnemy: true);

            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this),
                position: caster.Position, secondaryId: CueSpinStart);
        }

        bool IProjectileReflector.TryReflectIncomingProjectile(Simulation sim, Unit owner, Projectile projectile, Vector2 contact, Vector2 targetPos)
        {
            if (!IsSpinning || owner == null || !owner.IsAlive || Simulation.IsEffectivelyStunned(owner))
                return false;
            if (projectile == null || projectile.PendingEnd != null || !sim.IsProjectileHostileTo(projectile, owner) || projectile.Speed <= 1e-4f)
                return false;
            if (projectile.LastBattedTick == sim.Tick)
                return false;
            // Unit-targeted tracking projectiles pierce Savage Tornado's defense.
            if (projectile.TargetUnitId >= 0)
                return false;

            int deflectLvl = EffectiveDeflectLevel(owner);
            var attacker = sim.EffectiveProjectileAttacker(projectile, sim.GetUnit(projectile.SourceId));
            int effAtkLvl = Simulation.EffectiveProjectileLevel(projectile, attacker, owner);
            int effDefLvl = Simulation.BoostLevelAgainst(owner, attacker, deflectLvl);
            if (effAtkLvl > effDefLvl)
                return false;

            var d = MetalBatD.Of(owner);
            if (d == null || !d.DeflectIncomingProjectile(sim, owner, projectile, contact, SpinAimDirection(owner),
                minSpeed: 2900f, speedMultiplier: 1.85f, emitDefaultCue: false, clickPoint: owner.MoveTarget))
                return false;

            sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, owner.abilities.IndexOf(this),
                position: contact, secondaryId: CueSpinDeflect);
            return true;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!IsSpinning) return;
            if (!caster.IsAlive || Simulation.IsEffectivelyStunned(caster))
            {
                EndSpin(sim, caster);
                return;
            }

            MetalBatD.Of(caster)?.BatEverythingInArc(sim, caster, this, SpinAimDirection(caster),
                SpinRadius, 360f, EffectiveDeflectLevel(caster), includeMapProps: false, maxProps: 0, clickPoint: caster.MoveTarget,
                skipUnitTargetedEnemy: true);

            SpinRemaining -= dt;
            TickAccum += dt;

            if (SpinRemaining <= 1e-4f)
            {
                DeliverSpinTick(sim, caster, isFinal: true);
                EndSpin(sim, caster);
                return;
            }

            while (TickAccum >= SpinTickInterval - 1e-5f)
            {
                TickAccum = Math.Max(0f, TickAccum - SpinTickInterval);
                DeliverSpinTick(sim, caster, isFinal: false);
                if (!IsSpinning) return;
            }
        }

        void DeliverSpinTick(Simulation sim, Unit caster, bool isFinal)
        {
            TicksDone++;
            int attackLvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            float rawDmg = MetalBatD.AttackPower(caster) * TickDamageMultiplier;
            var fallbackDir = Simulation.SafeForward(caster);
            var catchAbility = MetalBatTCatch.Of(caster);

            bool anyHit = false;
            Vector2 hitPos = caster.Position;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var enemy = units[i];
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                var seen = sim.SeenPosition(caster, enemy);
                var offset = seen - caster.Position;
                float dist = offset.Length();
                if (dist > SpinRadius + enemy.HullRadius) continue;

                var outDir = dist > 1e-4f ? offset / dist : fallbackDir;
                var def = sim.ResolveDefense(enemy, attackLvl, outDir, caster.Position, canParry: false, out _, seen,
                    blockedDamage: sim.EstimateHitDamage(caster, enemy, rawDmg, magical: true),
                    attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float preHp = enemy.Health;
                float dealt = sim.ApplyMagicalDamage(caster, enemy, rawDmg, isDirect: false);
                if (sim.WasHitCountered(caster, enemy, dealt)) continue;
                if (!anyHit) { anyHit = true; hitPos = seen; }

                if (isFinal && enemy.IsAlive && FinalStunDuration > 0f)
                    sim.ApplyModifier<StunModifier>(enemy, caster, FinalStunDuration, isDirect: false);

                if (sim.CanDisplaceAfterHit(caster, enemy, preHp, dealt))
                {
                    if (isFinal)
                    {
                        if (FinalKnockbackDistance > 0f && FinalKnockbackDuration > 0f)
                        {
                            sim.ApplyKnockback(enemy, caster, outDir, FinalKnockbackDistance, FinalKnockbackDuration,
                                isDirect: false, source: this);
                            catchAbility?.TrackHero(enemy.Id, enemy.Position, outDir);
                        }
                    }
                    else if (PullDistance > 0f && PullDuration > 0f && dist > 90f)
                    {
                        float pullDist = Math.Min(PullDistance, dist - 75f);
                        if (pullDist > 10f)
                            sim.ApplyKnockback(enemy, caster, -outDir, pullDist, PullDuration,
                                isDirect: false, source: null);
                    }
                }
            }

            int cueId = isFinal
                ? (anyHit ? CueSpinFinisherHit : CueSpinFinisher)
                : (anyHit ? CueSpinTickHit : CueSpinTick);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this),
                position: anyHit ? hitPos : caster.Position, secondaryId: cueId);
        }

        protected internal override void OnKnockbackWallHit(Simulation sim, Unit caster, Unit target) =>
            MetalBatD.Of(caster)?.HandleWallSlam(sim, caster, this, target);
        protected internal override void OnKnockbackUnitHit(Simulation sim, Unit caster, Unit knocked, Unit hitUnit) =>
            MetalBatD.Of(caster)?.HandleUnitCollision(sim, caster, this, knocked, hitUnit);
        protected internal override void OnKnockbackPropHit(Simulation sim, Unit caster, Unit knocked, int propId) =>
            MetalBatD.Of(caster)?.HandlePropCollision(sim, caster, this, knocked, propId);

        void ClearSpinState()
        {
            IsSpinning = false;
            SpinRemaining = 0f;
            TickAccum = 0f;
            TicksDone = 0;
        }

        void EndSpin(Simulation sim, Unit caster)
        {
            ClearSpinState();
            if (sim != null && caster != null) sim.RemoveDefense(caster, this);
            MetalBatD.Of(caster)?.SyncSpiritAura(sim, caster);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (Simulation.IsEffectivelyStunned(caster))
                EndSpin(sim, caster);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => EndSpin(sim, caster);

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (caster?.Casting == this) sim?.CancelCast(caster, startCooldown: false);
            EndSpin(sim, caster);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            CancelActive(sim, caster);
            ResetSnapshotState();
        }

        internal override bool HasSnapshotState =>
            IsSpinning || SpinRemaining > 0f || TickAccum > 0f || TicksDone != 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(IsSpinning);
            w.Write(SpinRemaining);
            w.Write(TickAccum);
            w.Write(TicksDone);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            IsSpinning = r.ReadBoolean();
            SpinRemaining = r.ReadSingle();
            TickAccum = r.ReadSingle();
            TicksDone = r.ReadInt32();
            if (!(SpinRemaining >= 0f && SpinRemaining <= 20f)
                || (!IsSpinning && SpinRemaining > 1e-4f)
                || !(TickAccum >= 0f && TickAccum <= 5f)
                || TicksDone < 0 || TicksDone > 100)
                throw new InvalidDataException("Bad MetalBatF snapshot state.");
        }

        internal override void ResetSnapshotState() => ClearSpinState();
    }
}
