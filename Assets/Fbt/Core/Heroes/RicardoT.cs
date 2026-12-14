using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Ricardo T (ricardo_t — My Hair Coupons / «Мои купоны на стрижку!!»): standalone LVL 3
    /// 0.75 s shielded ground slam (360° LVL 1 defense, LVL 2 at 10 stacks; stun-immune while shield holds)
    /// smashing all enemies within 460 u for heavy magical damage, stun, outward push, and 3 bleed stacks.
    /// Empowered targets (Mark of Vengeance or 10 passive stacks) take bonus damage and extended stun.
    /// Also provides a free unstoppable in-place counter-slam entry point for <see cref="RicardoF"/> at 10 stacks.
    /// </summary>
    public sealed class RicardoT : Ability
    {
        public const string Name = "ricardo_t";

        public const int CueWindupStart = 1;
        public const int CueGather1 = 2;
        public const int CueGather2 = 3;
        public const int CueImpact = 4;
        public const int CueCounterSlamStart = 5;

        public const float CounterSlamDelay = 0.26f;

        public int CombatLevel { get; set; } = 3;
        public int DefenseLevel { get; private set; } = 1;
        public int FullStacksDefenseLevel { get; private set; } = 2;
        public float AoeRadius { get; private set; } = 460f;
        public float DamageMultiplier { get; private set; } = 3.68f;
        public float MarkedBonusDamageMultiplier { get; private set; } = 1.28f;
        public float PushDistance { get; private set; } = 180f;
        public float PushDuration { get; private set; } = 0.28f;
        public float StunDuration { get; private set; } = 0.30f;
        public float MarkedStunDuration { get; private set; } = 1.00f;
        public float RecoveryDuration { get; private set; } = 0.45f;

        public float WindupElapsed { get; private set; }
        public float RecoveryRemaining { get; private set; }
        public byte GatherMask { get; private set; }
        public float CounterSlamRemaining { get; private set; }
        public int CounterTargetId { get; private set; } = -1;
        public float CounterExtraStun { get; private set; }

        public bool CounterSlamActive => CounterSlamRemaining > 1e-4f;
        public bool Active => RecoveryRemaining > 1e-4f || CounterSlamActive;
        internal bool IsCounterLocking(int unitId) => CounterSlamActive && CounterTargetId == unitId;

        public static RicardoT Of(Unit unit) => unit?.FindAbility<RicardoT>();

        public static RicardoT FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            return new RicardoT
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 3f)),
                DefenseLevel = Math.Clamp((int)Kv1.Float(v, "defense_level", 1f), 1, 5),
                FullStacksDefenseLevel = Math.Clamp((int)Kv1.Float(v, "full_stacks_defense_level", 2f), 1, 5),
                CastTime = Math.Max(0.2f, Kv1.Float(v, "custom_cast_time", 0.75f)),
                Cooldown = Math.Max(1f, Kv1.Float(v, "custom_cooldown", 30.0f)),
                AoeRadius = Math.Max(150f, Kv1.Float(v, "aoe_radius", 460f)),
                DamageMultiplier = Math.Max(0f, Kv1.Float(v, "damage_multiplier", 3.68f)),
                MarkedBonusDamageMultiplier = Math.Max(0f, Kv1.Float(v, "marked_bonus_damage_multiplier", 1.28f)),
                PushDistance = Math.Max(0f, Kv1.Float(v, "push_distance", 180f)),
                PushDuration = Math.Max(0.05f, Kv1.Float(v, "push_duration", 0.28f)),
                StunDuration = Math.Max(0f, Kv1.Float(v, "stun_duration", 0.30f)),
                MarkedStunDuration = Math.Max(0f, Kv1.Float(v, "marked_stun_duration", 1.00f)),
                RecoveryDuration = Math.Max(0.05f, Kv1.Float(v, "recovery_duration", 0.45f)),
            };
        }

        public int BaseDefenseLevelFor(Unit caster) =>
            RicardoD.Of(caster)?.IsFullStacks == true ? FullStacksDefenseLevel : DefenseLevel;

        public int EffectiveDefenseLevel(Unit caster) =>
            Simulation.BoostDefenseLevel(caster, BaseDefenseLevelFor(caster));

        bool HasActiveCastDefense(Unit caster)
        {
            if (caster == null) return false;
            int idx = caster.abilities.IndexOf(this);
            if (idx < 0) return false;
            for (int i = 0; i < caster.modifiers.Count; i++)
                if (caster.modifiers[i] is DefenseModifier d && !d.Persistent && d.SourceAbility == idx)
                    return true;
            return false;
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float AreaHint => AoeRadius;
        public override float RangeHint => AoeRadius;

        protected internal override bool CanCast(Simulation sim, Unit caster) => !Active;
        internal override bool BlocksActions(Unit caster) => Active;
        internal override bool BlocksOrder(Unit caster, Order order) => Active || (caster != null && caster.Casting == this);
        internal override bool IgnoresStunDuringCast(Unit caster) => HasActiveCastDefense(caster);
        internal override bool IgnoresStunDuringActive(Unit caster) => CounterSlamActive;
        internal override bool IsComboProtectedActive(Unit caster) => CounterSlamActive;
        internal override bool BlocksTargetKnockback(Unit owner, Unit target) =>
            target != null && IsCounterLocking(target.Id) && RicardoGrabHoldModifier.Of(target, owner) != null;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            WindupElapsed = 0f;
            GatherMask = 0;
            caster.MoveTarget = null;
            caster.Knockback = null;
            if (sim.IsAuthority)
                sim.ApplyDefense(caster, caster, EffectiveDefenseLevel(caster), CastTimeFor(caster) + 0.05f, 360f, ParryKind.None, source: this);

            EmitCue(sim, caster, CueWindupStart, caster.Position);
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            if (sim.IsAuthority) sim.RemoveDefense(caster, this);
            WindupElapsed = 0f;
            GatherMask = 0;
        }

        /// <summary>
        /// Invoked by <see cref="RicardoF"/> on a 10-stack counter: fires a fast unstoppable ground slam
        /// in place (never teleports Ricardo) without touching T's cooldown.
        /// </summary>
        internal void ExecuteFreeCounterSlam(Simulation sim, Unit caster, Unit primaryTarget, bool extendStun, float extraStun, bool lockTarget = false)
        {
            if (sim == null || caster == null || !caster.IsAlive) return;

            caster.MoveTarget = null;
            caster.Knockback = null;
            WindupElapsed = 0f;
            GatherMask = 0;
            RecoveryRemaining = 0f;

            if (primaryTarget != null && primaryTarget.IsAlive)
            {
                var dir = Simulation.SafeDirection(caster.Position, primaryTarget.Position, caster.Facing, out _);
                Simulation.Face(caster, dir, instant: true);
            }

            CounterSlamRemaining = CounterSlamDelay;
            CounterTargetId = lockTarget && primaryTarget != null ? primaryTarget.Id : -1;
            CounterExtraStun = extendStun && extraStun > 0f && CounterTargetId >= 0 ? extraStun : 0f;

            EmitCue(sim, caster, CueCounterSlamStart, caster.Position);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (CounterSlamRemaining > 0f)
            {
                if (!caster.IsAlive)
                {
                    if (CounterTargetId >= 0) RicardoF.ReleaseCounterLock(sim.GetUnit(CounterTargetId), caster);
                    ResetCounterSlam();
                    return;
                }
                if (CounterTargetId >= 0)
                {
                    var target = sim.GetUnit(CounterTargetId);
                    if (target != null && target.IsAlive && Simulation.TryDirection(caster.Position, target.Position, out var faceDir, out _))
                        Simulation.Face(caster, faceDir, instant: true);
                }
                CounterSlamRemaining = Math.Max(0f, CounterSlamRemaining - dt);
                if (CounterSlamRemaining <= 1e-4f)
                {
                    int bonusId = CounterTargetId;
                    float bonusStun = CounterExtraStun;
                    ResetCounterSlam();
                    if (bonusId >= 0) RicardoF.ReleaseCounterLock(sim.GetUnit(bonusId), caster);
                    ExecuteSlam(sim, caster, bonusId, bonusStun);
                }
                return;
            }

            if (caster.Casting == this && caster.IsAlive)
            {
                if (sim.IsAuthority)
                    sim.SyncAbilityDefense(caster, this, EffectiveDefenseLevel(caster), 360f);
                WindupElapsed += dt;
                if ((GatherMask & 1) == 0 && WindupElapsed >= 0.33f)
                {
                    GatherMask |= 1;
                    EmitCue(sim, caster, CueGather1, caster.Position);
                }
                if ((GatherMask & 2) == 0 && WindupElapsed >= 0.54f)
                {
                    GatherMask |= 2;
                    EmitCue(sim, caster, CueGather2, caster.Position);
                }
            }
            if (RecoveryRemaining > 0f)
            {
                RecoveryRemaining = Math.Max(0f, RecoveryRemaining - dt);
                if (!caster.IsAlive || Simulation.HasUndispellableStun(caster))
                    RecoveryRemaining = 0f;
            }
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (sim.IsAuthority) sim.RemoveDefense(caster, this);
            WindupElapsed = 0f;
            GatherMask = 0;
            ExecuteSlam(sim, caster, bonusTargetId: -1, bonusExtraStun: 0f);
        }

        void ExecuteSlam(Simulation sim, Unit caster, int bonusTargetId, float bonusExtraStun)
        {
            RecoveryRemaining = RecoveryDuration;
            EmitCue(sim, caster, CueImpact, caster.Position);

            if (!sim.IsAuthority) return;

            var d = RicardoD.Of(caster);
            bool fullStacksAtImpact = d != null && d.IsFullStacks;
            float radSq = AoeRadius * AoeRadius;
            int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            var units = sim.Units;

            for (int i = 0; i < units.Count; i++)
            {
                var enemy = units[i];
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                var seen = sim.SeenPosition(caster, enemy);
                if (Vector2.DistanceSquared(caster.Position, seen) > radSq) continue;

                var pushDir = Simulation.SafeDirection(caster.Position, seen, caster.Facing, out _);
                bool previewEmp = fullStacksAtImpact || (d != null && d.IsEmpoweredTarget(caster, enemy));
                bool previewMark = d != null && d.HasMark(caster, enemy);
                float rawEst = caster.Strength * (DamageMultiplier + (previewEmp ? MarkedBonusDamageMultiplier : 0f));
                float estDmg = d != null ? d.ScaleSkillDamage(caster, enemy, rawEst, previewMark) : rawEst;

                var def = sim.ResolveDefense(enemy, lvl, pushDir, caster.Position, canParry: false, out _, seen,
                    blockedDamage: sim.EstimateHitDamage(caster, enemy, estDmg, magical: true),
                    attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                bool hadMark = false;
                bool empowered = d != null && d.TryConsumeEmpowered(sim, caster, enemy, out hadMark);
                if (fullStacksAtImpact) empowered = true;

                float raw = caster.Strength * (DamageMultiplier + (empowered ? MarkedBonusDamageMultiplier : 0f));
                float dmg = d != null ? d.ScaleSkillDamage(caster, enemy, raw, hadMark) : raw;
                float preHp = enemy.Health;
                float dealt = sim.ApplyMagicalDamage(caster, enemy, dmg, isDirect: false);
                bool lethalSaved = dealt <= 0f && enemy.IsAlive && preHp <= 1.001f && !sim.IsCounterBlocked(caster, enemy);
                if (!lethalSaved && sim.WasHitCountered(caster, enemy, dealt)) continue;

                if (enemy.IsAlive)
                {
                    float stun = (empowered ? MarkedStunDuration : StunDuration)
                        + (enemy.Id == bonusTargetId ? bonusExtraStun : 0f);
                    if (stun > 0f)
                        sim.ApplyModifier<StunModifier>(enemy, caster, stun, isDirect: false);
                    d?.ApplyBleed(sim, caster, enemy, 3, hadMark);
                }
                if (PushDistance > 0f && sim.CanDisplaceAfterHit(caster, enemy, preHp, dealt))
                    sim.ApplyKnockback(enemy, caster, pushDir, PushDistance, PushDuration, height: 45f, isDirect: false, source: this);
            }
        }

        void ResetCounterSlam()
        {
            CounterSlamRemaining = 0f;
            CounterTargetId = -1;
            CounterExtraStun = 0f;
        }

        void EmitCue(Simulation sim, Unit caster, int cue, Vector2 pos)
        {
            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0) sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: pos, secondaryId: cue);
        }

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (CounterSlamActive && displaced != null && displaced.Id == CounterTargetId && source != this)
            {
                RicardoF.ReleaseCounterLock(displaced, owner);
                CounterTargetId = -1;
                CounterExtraStun = 0f;
            }
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (CounterTargetId >= 0) RicardoF.ReleaseCounterLock(sim?.GetUnit(CounterTargetId), caster);
            if (sim != null && sim.IsAuthority && caster != null) sim.RemoveDefense(caster, this);
            ResetSnapshotState();
        }

        internal override void OnOwnerKilled(Simulation sim, Unit owner) => CancelActive(sim, owner);
        internal override void OnRoundReset(Simulation sim, Unit caster) => CancelActive(sim, caster);

        internal override bool HasSnapshotState =>
            WindupElapsed > 0f || RecoveryRemaining > 0f || GatherMask != 0
            || CounterSlamRemaining > 0f || CounterTargetId >= 0 || CounterExtraStun > 0f;

        internal override void ResetSnapshotState()
        {
            WindupElapsed = 0f;
            RecoveryRemaining = 0f;
            GatherMask = 0;
            ResetCounterSlam();
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(WindupElapsed);
            w.Write(RecoveryRemaining);
            w.Write(GatherMask);
            w.Write(CounterSlamRemaining);
            w.Write(CounterTargetId);
            w.Write(CounterExtraStun);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            WindupElapsed = r.ReadSingle();
            RecoveryRemaining = r.ReadSingle();
            GatherMask = r.ReadByte();
            CounterSlamRemaining = r.ReadSingle();
            CounterTargetId = r.ReadInt32();
            CounterExtraStun = r.ReadSingle();
            if (!(WindupElapsed >= 0f && WindupElapsed <= 10f)
                || !(RecoveryRemaining >= 0f && RecoveryRemaining <= 10f)
                || !(CounterSlamRemaining >= 0f && CounterSlamRemaining <= 10f)
                || CounterTargetId < -1
                || !(CounterExtraStun >= 0f && CounterExtraStun <= 10f))
                throw new InvalidDataException("Bad Ricardo T state.");
        }
    }
}
