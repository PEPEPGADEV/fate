using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    // A separate stun lets an interruption release just this grab, even if another stun overlaps it.
    public sealed class RohanPunchHoldModifier : Modifier
    {
        public override bool Stuns => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;
        internal override bool RemovedOnCasterLoadoutChange => true;
        internal override int DamageRecapAbilityIndex(Unit caster) =>
            caster != null && (RohanQ.Of(caster)?.Melee is Ability melee ? caster.abilities.IndexOf(melee)
                : RohanQ.Of(caster) is Ability q ? caster.abilities.IndexOf(q) : -1) is int idx ? idx : -1;

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            // The punch follows Rohan's clock, the leap follows the dash clock. Neither runs on the victim's clock.
            if (Caster == null || !Caster.IsAlive || RohanQ.Of(Caster)?.Melee is not RohanMeleeQ melee)
                return true;
            Remaining = melee.HoldRemaining(Caster, unit);
            return Remaining <= 0f;
        }
    }

    public sealed class RohanMeleeQ : Ability, ISlotHighlightAbility
    {
        public const string Name = "rohan_q_melee";
        public const int CueSlash = 1;
        public const int CuePunch = 2;
        public const int CueJump = 3;

        enum Stage : byte { Idle, Windup, EmpoweredWindup, Slashes, Punch, Jump }
        Stage stage;
        int victimId = -1;
        int hitsLeft;
        float remaining;

        public bool IsActive => stage is Stage.Slashes or Stage.Punch or Stage.Jump;
        public bool IsEmpowered => stage is Stage.EmpoweredWindup or Stage.Punch or Stage.Jump;
        public bool IsJumping => stage == Stage.Jump;
        public int EmpoweredVictimId => IsEmpowered ? victimId : -1;
        public int CompletedStrokes => stage == Stage.Slashes ? HitCount - hitsLeft : 0;
        public float PhaseRemaining => remaining;
        public int CombatLevel { get; private set; }
        public int HitCount { get; private set; }
        public float HitInterval { get; private set; }
        public float DamageMultiplier { get; private set; }
        public float KnockbackDistance { get; private set; }
        public float KnockbackDuration { get; private set; }
        public float PunchMultiplier { get; private set; }
        public float PunchDuration { get; private set; }
        public float JumpDuration { get; private set; }
        public float JumpHeight { get; private set; }

        public static RohanMeleeQ FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new RohanMeleeQ
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f),
                CastTime = Kv1.Float(values, "custom_cast_time", 0.12f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 5f),
                HitCount = Math.Clamp((int)Kv1.Float(values, "hit_count", 3f), 1, byte.MaxValue),
                HitInterval = Math.Max(Simulation.TickDt, Kv1.Float(values, "hit_interval", 0.14f)),
                DamageMultiplier = Kv1.Float(values, "damage_multiplier", 0.65f),
                KnockbackDistance = Kv1.Float(values, "knockback_distance", 170f),
                KnockbackDuration = Kv1.Float(values, "knockback_duration", 0.14f),
                PunchMultiplier = Kv1.Float(values, "punch_multiplier", 1.35f),
                PunchDuration = Kv1.Float(values, "punch_duration", 0.45f),
                JumpDuration = Math.Max(Simulation.TickDt, Kv1.Float(values, "jump_duration", 0.3f)),
                JumpHeight = Kv1.Float(values, "jump_height", 100f),
            };
        }

        public override DamageKind DamageKind => DamageKind.Magical;
        public override DamageKind DamageKindFor(Unit caster) => RohanCombo.RohanDamageKindFor(caster);
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public float RegularCooldown(Unit caster) => base.EffectiveCooldown(caster);
        public override float EffectiveCooldown(Unit caster) => IsEmpoweredFor(caster) ? 0f : base.EffectiveCooldown(caster);
        public override bool IsReadyFor(Unit caster) => IsReady || IsEmpoweredFor(caster);
        public override float CooldownRemainingFor(Unit caster) => IsEmpoweredFor(caster) ? 0f : CooldownRemaining;
        public override bool CanBypassCooldown(Unit caster) => IsEmpoweredFor(caster);
        public override float RangeHint => CastFrom is RohanQ q ? (IsEmpowered ? q.EmpoweredRange : q.MeleeRange) : 0f;
        public override float RangeHintFor(Unit caster) =>
            CastFrom is RohanQ q && IsEmpoweredFor(caster) ? q.EmpoweredRange : RangeHint;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (CastFrom is RohanQ q)
                return q.ActiveWindowFraction(sim, caster, out remainingSeconds);
            remainingSeconds = 0f;
            return -1f;
        }

        public bool IsSlotHighlighted(Simulation sim, Unit caster) =>
            CastFrom is RohanQ q && q.IsSlotHighlighted(sim, caster);

        public bool IsEmpoweredFor(Unit caster)
        {
            if (stage != Stage.Idle) return IsEmpowered;
            if (caster?.ownerSim == null || CastFrom is not RohanQ q) return false;
            return RohanE.Of(caster)?.RipFromMelee == true
                || q.IsEmpowered(caster, q.FindMeleeTarget(caster.ownerSim, caster));
        }

        public override Ability AltSlotAbility(Simulation sim, Unit caster) => CastFrom;
        public override bool ShowsDualCooldownSlot(Simulation sim, Unit caster) => CastFrom != null;
        internal override bool BlocksActions(Unit caster) => IsActive;
        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt) => IsActive && !IsJumping;

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            target.Unit == null && !target.IsVector && !IsActive
            && CastFrom is RohanQ q && q.ActiveForm(sim, caster) == this;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var q = (RohanQ)CastFrom;
            var victim = q.FindMeleeTarget(sim, caster);
            if (victim == null) return;
            victimId = victim.Id;
            stage = q.IsEmpowered(caster, victim) ? Stage.EmpoweredWindup : Stage.Windup;
            Face(caster, victim);
        }

        static Vector2 Face(Unit caster, Unit victim)
        {
            var dir = Simulation.SafeDirection(caster.Position, victim.Position, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            return dir;
        }

        bool InReach(Simulation sim, Unit caster, Unit victim) =>
            caster.IsAlive && !Simulation.IsEffectivelyStunned(caster)
            && sim.CanHitEnemy(caster, victim)
            && Vector2.DistanceSquared(caster.Position, victim.Position) <= RangeHint * RangeHint
            && (stage != Stage.EmpoweredWindup || ((RohanQ)CastFrom).IsEmpowered(caster, victim))
            && sim.IsVisibleTo(victim, caster) && !sim.IsCamouflagedFrom(victim, caster);

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target) =>
            InReach(sim, caster, sim.GetUnit(victimId));

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster) => ResetSnapshotState();

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster)
        {
            if (!IsEmpowered) base.ApplyCompleteCooldown(sim, caster);
        }

        protected internal override void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false)
        {
            if (!IsEmpowered && !(beforeCastStart && IsEmpoweredFor(caster)))
                base.ApplyInterruptCooldown(sim, caster, startCooldown, beforeCastStart);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var victim = sim.GetUnit(victimId);
            if (!InReach(sim, caster, victim))
            {
                ResetSnapshotState();
                return;
            }
            if (IsEmpowered)
            {
                Punch(sim, caster, victim);
                return;
            }
            stage = Stage.Slashes;
            hitsLeft = HitCount;
            Slash(sim, caster, victim);
        }

        bool Strike(Simulation sim, Unit caster, Unit victim, Vector2 dir, float multiplier)
        {
            float damage = caster.Intelligence * multiplier;
            var defense = sim.ResolveDefense(victim, EffectiveCombatLevel(caster), dir, caster.Position,
                canParry: false, out _, blockedDamage: sim.EstimateHitDamage(caster, victim, damage, magical: !RohanCombo.IsAwakened(caster)),
                attackerAbility: this, attacker: caster);
            if (defense is DefenseResult.Blocked or DefenseResult.Parried) return false;
            float dealt = RohanCombo.ApplyRohanDamage(sim, caster, victim, damage, isDirect: false);
            return !sim.WasHitCountered(caster, victim, dealt) && InReach(sim, caster, victim);
        }

        void Slash(Simulation sim, Unit caster, Unit victim)
        {
            var dir = Face(caster, victim);
            bool firstSlash = hitsLeft == HitCount;
            // Include the stroke even when the last hit immediately resets the ability.
            Cue(sim, caster, victim, CueSlash | (CompletedStrokes << 8));
            if (!Strike(sim, caster, victim, dir, DamageMultiplier) || !IsActive)
            {
                ResetSnapshotState();
                return;
            }
            if (firstSlash && sim.IsAuthority && victim.IsAlive && RohanTalents.HasMeleeQStun(caster)
                && Simulation.CanGrabEnemy(sim, caster, victim, EffectiveCombatLevel(caster)))
                sim.ApplyModifier<StunModifier>(victim, caster, RohanTalents.MeleeQStunDuration);
            if (--hitsLeft > 0)
            {
                remaining += HitInterval;
                return;
            }
            ResetSnapshotState();
            if (Simulation.CanGrabEnemy(sim, caster, victim, EffectiveCombatLevel(caster)))
                sim.ApplyKnockback(victim, caster, dir, KnockbackDistance, KnockbackDuration, isDirect: false, source: this);
        }

        void Punch(Simulation sim, Unit caster, Unit victim)
        {
            var dir = Face(caster, victim);
            Cue(sim, caster, victim, CuePunch);
            if (!Strike(sim, caster, victim, dir, PunchMultiplier) || !IsEmpowered || caster.IsRooted
                || !Simulation.CanGrabEnemy(sim, caster, victim, EffectiveCombatLevel(caster)))
            {
                ResetSnapshotState();
                return;
            }
            stage = Stage.Punch;
            remaining = PunchDuration;
            if (!sim.IsAuthority) return;

            float holdTime = PunchDuration + JumpDuration;
            var hold = sim.ApplyModifier<RohanPunchHoldModifier>(victim, caster, holdTime, isDirect: false);
            if (hold == null || !IsActive || !Simulation.IsEffectivelyStunned(victim))
            {
                if (hold != null) victim.modifiers.Remove(hold);
                CancelActive(sim, caster);
                return;
            }
            victim.modifiers.Remove(RohanPaperMarkModifier.Of(victim, caster));
        }

        internal float HoldRemaining(Unit caster, Unit victim)
        {
            if (victim.Id != victimId) return 0f;
            if (stage == Stage.Punch) return remaining + JumpDuration;
            if (!IsJumping || !OwnDash(caster)) return 0f;
            // Dash completion runs after both units have stepped. Keep the hold until OnDashFinish.
            return Math.Max(Simulation.TickDt, JumpDuration - caster.Dash.Elapsed);
        }

        static RohanPunchHoldModifier Hold(Unit caster, Unit victim)
        {
            if (victim != null)
                for (int i = 0; i < victim.modifiers.Count; i++)
                    if (victim.modifiers[i] is RohanPunchHoldModifier hold && hold.Caster == caster) return hold;
            return null;
        }

        bool CanContinueHold(Simulation sim, Unit caster, Unit victim) =>
            !caster.IsRooted && Simulation.CanGrabEnemy(sim, caster, victim, EffectiveCombatLevel(caster))
            && (!sim.IsAuthority || (Hold(caster, victim) != null && Simulation.IsEffectivelyStunned(victim)));

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!IsActive) return;
            var victim = sim.GetUnit(victimId);
            if (!InReach(sim, caster, victim) || (IsEmpowered && !CanContinueHold(sim, caster, victim)))
            {
                CancelActive(sim, caster);
                return;
            }
            if (IsJumping)
            {
                if (!OwnDash(caster)) CancelActive(sim, caster);
                return;
            }
            var dir = Face(caster, victim);
            remaining -= dt;
            if (remaining > Simulation.Epsilon) return;
            if (stage == Stage.Slashes)
            {
                Slash(sim, caster, victim);
                return;
            }

            stage = Stage.Jump;
            remaining = 0f;
            float distance = Vector2.Distance(caster.Position, victim.Position);
            // Even when the hulls overlap, keep a real hop with a short forward landing.
            float travel = Math.Max(distance - Simulation.HullRadius * 2f, Math.Max(distance * 0.5f, Simulation.HullRadius));
            var dash = DashParams.Default(Simulation.HullRadius);
            dash.NoUnitHits = true;
            dash.Level = EffectiveCombatLevel(caster);
            dash.Duration = JumpDuration;
            sim.StartDash(caster, this, caster.Position + dir * travel, travel / JumpDuration, dash);
            if (!OwnDash(caster))
            {
                CancelActive(sim, caster);
                return;
            }
            Cue(sim, caster, victim, CueJump);
        }

        bool OwnDash(Unit caster) =>
            caster.Dash != null && caster.Dash.AbilityIndex == caster.abilities.IndexOf(this);

        internal override bool AffectsUnitHeight => true;
        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit)
        {
            if (owner != unit || !IsJumping || !OwnDash(owner)) return 0f;
            float t = Math.Clamp(owner.Dash.Elapsed / JumpDuration, 0f, 1f);
            return 4f * JumpHeight * t * (1f - t);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (!IsJumping) return;
            var victim = sim.GetUnit(victimId);
            var rip = RohanE.Of(caster);
            bool landed = reason == DashEnd.Completed && !dash.HitTerrain && rip != null
                && InReach(sim, caster, victim) && CanContinueHold(sim, caster, victim)
                && Vector2.DistanceSquared(caster.Position, victim.Position) <= rip.CastRange * rip.CastRange;
            CancelActive(sim, caster);
            if (landed) rip.BeginRip(sim, caster, victim, this);
        }

        void Cue(Simulation sim, Unit caster, Unit victim, int cue) =>
            EmitCue(sim, caster, cue, position: victim?.Position);

        internal override void OnEnemyDispelled(Simulation sim, Unit owner, Unit dispelledTarget, bool strong)
        {
            if (IsEmpowered && dispelledTarget.Id == victimId) CancelActive(sim, owner);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) => CancelActive(sim, caster);
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => CancelActive(sim, caster);

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (IsActive && source != this && (owner == displaced || (IsEmpowered && displaced?.Id == victimId)))
                CancelActive(sim, owner);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (stage == Stage.Idle) return;
            bool endHop = IsJumping && OwnDash(caster);
            if (IsEmpowered && sim.IsAuthority)
            {
                var victim = sim.GetUnit(victimId);
                var hold = Hold(caster, victim);
                if (hold != null) victim.modifiers.Remove(hold);
            }
            ResetSnapshotState();
            if (endHop) sim.EndDash(caster, DashEnd.Interrupted);
        }

        internal override bool HasSnapshotState => stage != Stage.Idle;
        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)stage);
            w.Write(victimId);
            w.Write((byte)hitsLeft);
            w.Write(remaining);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            stage = (Stage)r.ReadByte();
            victimId = r.ReadInt32();
            hitsLeft = r.ReadByte();
            remaining = r.ReadSingle();
            float maxRemaining = stage == Stage.Punch ? PunchDuration : stage == Stage.Slashes ? HitInterval : 0f;
            if (stage == Stage.Idle || stage > Stage.Jump || victimId < 0 || victimId >= sim.Units.Count
                || victimId == caster.Id || !(remaining >= 0f && remaining <= maxRemaining + Simulation.Epsilon)
                || (stage == Stage.Slashes ? hitsLeft <= 0 || hitsLeft >= HitCount : hitsLeft != 0))
                throw new InvalidDataException("Invalid melee Q state.");
        }

        internal override void ResetSnapshotState()
        {
            stage = Stage.Idle;
            victimId = -1;
            hitsLeft = 0;
            remaining = 0f;
        }
    }
}
