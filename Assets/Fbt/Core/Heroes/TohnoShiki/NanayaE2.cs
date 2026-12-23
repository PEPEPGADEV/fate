using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Pure Nanaya post-Q E follow-up (<c>nanaya_e2</c>, ported 1-to-1 from WC3 <c>QY_F2</c> Phase 1 —
    /// 3 rapid melee strikes by Nanaya himself without the Phase 2 clone):
    /// <c>0.00s</c> cast lock &amp; <c>[12] spell_slam_three @ 2.0x</c> -> <c>0.26s</c> Strike 1 (+knockback) ->
    /// <c>0.46s</c> Afterimage 1 -> <c>0.60s</c> close gap &amp; <c>[13] spell_slam_four @ 2.0x</c> ->
    /// <c>0.70s</c> Strike 2 (+knockback) -> <c>0.82s</c> Afterimage 2 -> <c>0.92s</c> lunge &amp;
    /// <c>[14] spell_slam_five @ 2.0x</c> -> <c>1.02s</c> Strike 3 (+heavy knockback &amp; magenta slash) ->
    /// <c>1.10s</c> release.
    /// </summary>
    public sealed class NanayaE2 : Ability
    {
        public const string Name = "nanaya_e2";
        public const int CueStart = 1;
        public const int CueStrike1 = 2;
        public const int CueAfterimage1 = 3;
        public const int CueStep2 = 4;
        public const int CueStrike2 = 5;
        public const int CueAfterimage2 = 6;
        public const int CueStep3 = 7;
        public const int CueStrike3 = 8;

        public int CombatLevel { get; set; } = 2;
        public float CastRange { get; private set; } = 220f;
        public float CastLeashBonus { get; private set; } = 60f;
        public float CasterOffset { get; private set; } = 130f;
        public float Step3LungeDistance { get; private set; } = 125f;
        public float MaxFollowLeash { get; private set; } = 560f;

        public float InitialStunDuration { get; private set; } = 0.30f;
        public float Strike1DamageMult { get; private set; } = 1.15f;
        public float Strike2DamageMult { get; private set; } = 1.15f;
        public float Strike3DamageMult { get; private set; } = 1.35f;
        public float StrikeStunDuration { get; private set; } = 0.48f;
        public float Strike3StunDuration { get; private set; } = 0.35f;
        public float Knockback1Distance { get; private set; } = 180f;
        public float Knockback3Distance { get; private set; } = 340f;
        public float KnockbackDuration { get; private set; } = 0.24f;

        public float Strike1Time { get; private set; } = 0.26f;
        public float Afterimage1Time { get; private set; } = 0.46f;
        public float Step2Time { get; private set; } = 0.60f;
        public float Strike2Time { get; private set; } = 0.70f;
        public float Afterimage2Time { get; private set; } = 0.82f;
        public float Step3Time { get; private set; } = 0.92f;
        public float Strike3Time { get; private set; } = 1.02f;
        public float FinishTime { get; private set; } = 1.10f;

        public bool Active { get; internal set; }
        public float Timer { get; internal set; }
        public byte Stage { get; internal set; }
        public int TargetId { get; internal set; } = -1;
        public Vector2 StrikeDir { get; internal set; } = Vector2.UnitX;

        public bool IsActive => Active;

        public static NanayaE2 Of(Unit unit) => unit?.FindAbility<NanayaE2>();

        public static NanayaE2 FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new NanayaE2
            {
                CombatLevel = Math.Max(1, (int)MathF.Round(Kv1.Float(kv, "CombatLevel", 2f))),
                CastTime = Math.Max(0f, Kv1.Float(values, "custom_cast_time", 0.0f)),
                Cooldown = Math.Max(0f, Kv1.Float(values, "custom_cooldown", 0.5f)),
                CastRange = Math.Max(80f, Kv1.Float(values, "cast_range", 220f)),
                CastLeashBonus = Math.Max(0f, Kv1.Float(values, "cast_leash_bonus", 60f)),
                CasterOffset = Math.Max(40f, Kv1.Float(values, "caster_offset", 130f)),
                Step3LungeDistance = Math.Max(20f, Kv1.Float(values, "step3_lunge_distance", 125f)),
                InitialStunDuration = Math.Max(0f, Kv1.Float(values, "initial_stun_duration", 0.30f)),
                Strike1DamageMult = Math.Max(0f, Kv1.Float(values, "strike1_damage_mult", 1.15f)),
                Strike2DamageMult = Math.Max(0f, Kv1.Float(values, "strike2_damage_mult", 1.15f)),
                Strike3DamageMult = Math.Max(0f, Kv1.Float(values, "strike3_damage_mult", 1.35f)),
                StrikeStunDuration = Math.Max(0f, Kv1.Float(values, "strike_stun_duration", 0.48f)),
                Strike3StunDuration = Math.Max(0f, Kv1.Float(values, "strike3_stun_duration", 0.35f)),
                Knockback1Distance = Math.Max(0f, Kv1.Float(values, "knockback1_distance", 180f)),
                Knockback3Distance = Math.Max(0f, Kv1.Float(values, "knockback3_distance", 340f)),
                KnockbackDuration = Math.Max(0.06f, Kv1.Float(values, "knockback_duration", 0.24f)),
                Strike1Time = Math.Max(0.04f, Kv1.Float(values, "strike1_time", 0.26f)),
                Afterimage1Time = Math.Max(0.08f, Kv1.Float(values, "afterimage1_time", 0.46f)),
                Step2Time = Math.Max(0.12f, Kv1.Float(values, "step2_time", 0.60f)),
                Strike2Time = Math.Max(0.16f, Kv1.Float(values, "strike2_time", 0.70f)),
                Afterimage2Time = Math.Max(0.20f, Kv1.Float(values, "afterimage2_time", 0.82f)),
                Step3Time = Math.Max(0.24f, Kv1.Float(values, "step3_time", 0.92f)),
                Strike3Time = Math.Max(0.28f, Kv1.Float(values, "strike3_time", 1.02f)),
                FinishTime = Math.Max(0.32f, Kv1.Float(values, "finish_time", 1.10f)),
            };
        }

        public override bool RequiresUnitTarget => true;
        public override float UnitCastRange => CastRange;
        public override float RangeHint => CastRange;
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override bool SuppressesDefaultCastClip(Unit caster) => true;
        public override Ability AltSlotAbility(Simulation sim, Unit caster) =>
            TohnoShikiD.IsPureNanaya(caster) ? null : caster?.FindAbility<TohnoShikiE>();

        public float RawStrike1Damage(Unit caster) => (caster?.Agility ?? 0f) * Strike1DamageMult;
        public float RawStrike2Damage(Unit caster) => (caster?.Agility ?? 0f) * Strike2DamageMult;
        public float RawStrike3Damage(Unit caster) => (caster?.Agility ?? 0f) * Strike3DamageMult;
        public float RawTotalDamage(Unit caster) => RawStrike1Damage(caster) + RawStrike2Damage(caster) + RawStrike3Damage(caster);

        internal override bool BlocksActions(Unit caster) => Active;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            var nq = NanayaQ.Of(caster);
            if (nq != null && nq.PostQWindowRemaining > 1e-4f
                && TohnoShikiD.HasNanayaFollowUps(caster) && TohnoShikiD.IsNanayaStance(caster))
            {
                remainingSeconds = nq.PostQWindowRemaining;
                return Math.Clamp(nq.PostQWindowRemaining / Math.Max(0.1f, nq.PostQWindowDuration), 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        public override bool CanUseInCurrentState(Simulation sim, Unit caster)
        {
            if (caster == null || !caster.IsAlive
                || !TohnoShikiD.HasNanayaFollowUps(caster) || !TohnoShikiD.IsNanayaStance(caster))
                return false;
            var nq = NanayaQ.Of(caster);
            if (nq == null || nq.PostQWindowRemaining <= 1e-4f)
                return false;
            return base.CanUseInCurrentState(sim, caster);
        }

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            target.Unit != null && sim.CanHitEnemy(caster, target.Unit, isDirect: true);

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target) =>
            target.Unit != null
            && target.Unit.IsAlive
            && sim.CanHitEnemy(caster, target.Unit, isDirect: true)
            && Vector2.Distance(caster.Position, sim.SeenPosition(caster, target.Unit)) <= CastRange + CastLeashBonus;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var enemy = target.Unit;
            if (sim == null || caster == null || !caster.IsAlive
                || !TohnoShikiD.HasNanayaFollowUps(caster) || !TohnoShikiD.IsNanayaStance(caster))
                return;
            if (enemy == null || !enemy.IsAlive || !sim.CanHitEnemy(caster, enemy, isDirect: true))
                return;

            var seen = sim.SeenPosition(caster, enemy);
            if (Vector2.Distance(caster.Position, seen) > CastRange + CastLeashBonus)
                return;

            NanayaQ.Of(caster)?.ConsumePostQWindow();

            var dir = Simulation.SafeDirection(caster.Position, seen, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            caster.MoveTarget = null;
            caster.Knockback = null;

            int attackLvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            var def = sim.ResolveDefense(enemy, attackLvl, dir, caster.Position, canParry: false, out _, seen,
                blockedDamage: sim.EstimateHitDamage(caster, enemy, RawStrike1Damage(caster), magical: true),
                attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta, isUnitTargeted: true);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                return;

            if (sim.IsAuthority && InitialStunDuration > 0f)
            {
                if (sim.ApplyModifier<StunModifier>(enemy, caster, InitialStunDuration, isDirect: true) == null)
                    return;
            }

            if (!enemy.IsAlive || !caster.IsAlive || caster.IsStunned)
                return;

            Active = true;
            Timer = 0f;
            Stage = 0;
            TargetId = enemy.Id;
            StrikeDir = dir;

            EmitCue(sim, caster, CueStart, enemy.Position);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!Active)
                return;

            if (sim == null || caster == null || !caster.IsAlive || caster.IsStunned)
            {
                ResetActiveState();
                return;
            }

            var target = sim.GetUnit(TargetId);
            if (target == null || !target.IsAlive || target.IsHiddenFromMap || target.IsComboProtected
                || Vector2.Distance(caster.Position, target.Position) > MaxFollowLeash)
            {
                ResetActiveState();
                return;
            }

            StrikeDir = Simulation.SafeDirection(caster.Position, target.Position, StrikeDir, out _);
            Simulation.Face(caster, StrikeDir, instant: true);

            Timer += dt;

            if (Stage < 1 && Timer + 1e-5f >= Strike1Time)
            {
                Stage = 1;
                if (!DeliverStrike(sim, caster, target, RawStrike1Damage(caster), StrikeStunDuration, Knockback1Distance, CueStrike1))
                    return;
            }

            if (Stage < 2 && Timer + 1e-5f >= Step2Time)
            {
                Stage = 3;
                var preStepPos = caster.Position;
                SnapCasterInFrontOfTarget(sim, caster, target);
                // WC3 QY_F2 L132435-132449: reveal Afterimage 1 at the previous strike spot right as Nanaya steps forward.
                EmitCue(sim, caster, CueAfterimage1, preStepPos);
                EmitCue(sim, caster, CueStep2, caster.Position);
            }

            if (Stage < 4 && Timer + 1e-5f >= Strike2Time)
            {
                Stage = 4;
                if (!DeliverStrike(sim, caster, target, RawStrike2Damage(caster), StrikeStunDuration, Knockback1Distance, CueStrike2))
                    return;
            }

            if (Stage < 6 && Timer + 1e-5f >= Step3Time)
            {
                Stage = 6;
                var dir = Simulation.SafeDirection(caster.Position, target.Position, StrikeDir, out double dist);
                StrikeDir = dir;
                Simulation.Face(caster, dir, instant: true);
                var preLungePos = caster.Position;
                // WC3 L132454-L132476: reveal Afterimage 2 behind and lunge forward +125u.
                float advance = Math.Min(Step3LungeDistance, Math.Max(0f, (float)dist - CasterOffset * 0.85f));
                if (advance > 1f)
                {
                    var desired = caster.Position + dir * advance;
                    if (sim.Nav != null && sim.Nav.IsLoaded)
                    {
                        if (!sim.Nav.TraceDashSegment(caster.Position, desired, out var safe))
                            desired = safe;
                        desired = sim.SettleOnNav(desired);
                    }
                    caster.Position = desired;
                }
                EmitCue(sim, caster, CueAfterimage2, preLungePos);
                EmitCue(sim, caster, CueStep3, preLungePos);
            }

            if (Stage < 7 && Timer + 1e-5f >= Strike3Time)
            {
                Stage = 7;
                if (!DeliverStrike(sim, caster, target, RawStrike3Damage(caster), Strike3StunDuration, Knockback3Distance, CueStrike3))
                    return;
            }

            if (Timer + 1e-5f >= FinishTime)
                ResetActiveState();
        }

        bool DeliverStrike(Simulation sim, Unit caster, Unit target, float rawDamage, float stunDur, float kbDist, int cueId)
        {
            SnapCasterInFrontOfTarget(sim, caster, target);
            var dir = Simulation.SafeDirection(caster.Position, target.Position, StrikeDir, out _);
            StrikeDir = dir;
            Simulation.Face(caster, dir, instant: true);

            bool countered = false;
            if (sim.IsAuthority)
            {
                float dealt = sim.ApplyMagicalDamage(caster, target, rawDamage, isDirect: true);
                countered = rawDamage > 0f && sim.WasHitCountered(caster, target, dealt);
                if (!countered && dealt > 0f)
                    TohnoShikiD.OnTrueTohnoSkillDamage(sim, caster, target, this, dealt);
                if (!countered && target.IsAlive)
                {
                    if (stunDur > 0f)
                        sim.ApplyModifier<StunModifier>(target, caster, stunDur, isDirect: true);
                    if (target.IsAlive && kbDist > 0f && KnockbackDuration > 0f)
                        sim.ApplyKnockback(target, caster, dir, kbDist, KnockbackDuration, isDirect: true, source: this);
                }
            }

            EmitCue(sim, caster, cueId, target.Position);

            if (countered || !caster.IsAlive || caster.IsStunned || !target.IsAlive)
            {
                ResetActiveState();
                return false;
            }
            return true;
        }

        void SnapCasterInFrontOfTarget(Simulation sim, Unit caster, Unit target)
        {
            var sideDir = StrikeDir.LengthSquared() > 1e-6f
                ? -Vector2.Normalize(StrikeDir)
                : Simulation.SafeDirection(target.Position, caster.Position, -Vector2.UnitX, out _);
            var desired = target.Position + sideDir * CasterOffset;
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                if (!sim.Nav.TraceDashSegment(target.Position, desired, out var safe))
                    desired = safe;
                desired = sim.SettleOnNav(desired);
            }
            caster.Position = sim.ClampBlink(caster.Position, desired);
            var faceTarget = Simulation.SafeDirection(caster.Position, target.Position, StrikeDir, out _);
            Simulation.Face(caster, faceTarget, instant: true);
            StrikeDir = faceTarget;
        }

        void ResetActiveState()
        {
            Active = false;
            Timer = 0f;
            Stage = 0;
            TargetId = -1;
            StrikeDir = Vector2.UnitX;
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) => ResetActiveState();
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ResetActiveState();
        internal override void CancelActive(Simulation sim, Unit caster) => ResetActiveState();

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (displaced == owner && source != this && Active)
                ResetActiveState();
        }

        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetActiveState();

        internal override bool HasSnapshotState =>
            Active || TargetId != -1 || Timer != 0f || Stage != 0;

        internal override void ResetSnapshotState() => ResetActiveState();

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(Active);
            w.Write(Timer);
            w.Write(Stage);
            w.Write(TargetId);
            w.Write(StrikeDir.X);
            w.Write(StrikeDir.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            bool active = r.ReadBoolean();
            float timer = r.ReadSingle();
            byte stage = r.ReadByte();
            int targetId = r.ReadInt32();
            var dir = new Vector2(r.ReadSingle(), r.ReadSingle());

            if (!float.IsFinite(timer) || timer < 0f || timer > 10f
                || stage > 8
                || (targetId != -1 && sim.GetUnit(targetId) == null)
                || !Simulation.IsFinite(dir) || dir.LengthSquared() < 1e-6f)
            {
                throw new InvalidDataException("Bad NanayaE2 state.");
            }

            Active = active;
            Timer = timer;
            Stage = stage;
            TargetId = targetId;
            StrikeDir = Vector2.Normalize(dir);
        }
    }
}
