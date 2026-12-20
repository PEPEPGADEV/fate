using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Kishibe Rohan R («Safety Lock», rohan_r): unit-targeted LVL 1 Heaven's Door strike.
    /// Heaven's Door launches from Rohan, lands a light opening slam + 1.0 s stun, unleashes 5 rapid micro-knockback
    /// punches while inscribing Safety Lock (6.0 s), and finishes with a stronger knockback blow.
    /// While Heaven's Door executes the inscription, Rohan stands planted in a JoJo flex pose and cannot move.
    /// </summary>
    public sealed class RohanR : Ability
    {
        public const string Name = "rohan_r";
        public const int CueSlam = 0;
        public const int CueFinishBeat = 6;
        static readonly float[] FlurryBeatTimes = { 0.14f, 0.28f, 0.42f, 0.56f, 0.70f, 0.86f };

        public static int EncodeCue(int victimId, int cueBeat) => (victimId << 4) | (cueBeat & 0xF);

        public static void DecodeCue(int secondaryId, out int victimId, out int cueBeat)
        {
            victimId = secondaryId >> 4;
            cueBeat = secondaryId & 0xF;
        }

        public int CombatLevel { get; set; } = 1;
        public float CastRange { get; private set; } = 400f;
        public float LeashRange { get; private set; } = 600f;
        public float DamageMultiplier { get; private set; } = 2.00f;
        public float StunDuration { get; private set; } = 1.00f;
        public float KnockbackDistance { get; private set; } = 55f;
        public float KnockbackDuration { get; private set; } = 0.10f;
        public float KnockbackHeight { get; private set; } = 14f;
        public float MicroKnockbackDistance { get; private set; } = 18f;
        public float MicroKnockbackDuration { get; private set; } = 0.07f;
        public float FinishKnockbackDistance { get; private set; } = 125f;
        public float FinishKnockbackDuration { get; private set; } = 0.16f;
        public float FinishKnockbackHeight { get; private set; } = 28f;
        public float LockDuration { get; private set; } = 5.0f;

        public float FlexRemaining { get; private set; }
        public bool IsFlexing => FlexRemaining > 0f;
        public int FlurryVictimId { get; private set; } = -1;
        public int FlurryBeatsDone { get; private set; }
        Vector2 flurryDir = Vector2.UnitX;

        public static RohanR Of(Unit u) => u?.FindAbility<RohanR>();

        public static RohanR FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new RohanR
            {
                CombatLevel = Math.Max(0, (int)Kv1.Float(kv, "CombatLevel", 1f)),
                CastTime = Kv1.Float(values, "custom_cast_time", 0.24f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 24.0f),
                CastRange = Kv1.Float(values, "cast_range", 400f),
                LeashRange = Kv1.Float(values, "leash_range", 600f),
                DamageMultiplier = Kv1.Float(values, "damage_multiplier", 2.00f),
                StunDuration = Kv1.Float(values, "stun_duration", 1.00f),
                KnockbackDistance = Kv1.Float(values, "knockback_distance", 55f),
                KnockbackDuration = Kv1.Float(values, "knockback_duration", 0.10f),
                KnockbackHeight = Kv1.Float(values, "knockback_height", 14f),
                MicroKnockbackDistance = Kv1.Float(values, "micro_knockback_distance", 18f),
                MicroKnockbackDuration = Kv1.Float(values, "micro_knockback_duration", 0.07f),
                FinishKnockbackDistance = Kv1.Float(values, "finish_knockback_distance", 125f),
                FinishKnockbackDuration = Kv1.Float(values, "finish_knockback_duration", 0.16f),
                FinishKnockbackHeight = Kv1.Float(values, "finish_knockback_height", 28f),
                LockDuration = Kv1.Float(values, "lock_duration", 5.0f),
            };
        }

        public float EffectiveCastRange(Unit caster) => CastRange + RohanTalents.RangeBonusRW(caster);
        public float EffectiveLeashRange(Unit caster) => LeashRange + RohanTalents.RangeBonusRW(caster);
        public float EffectiveDamageMultiplier(Unit caster) => DamageMultiplier * RohanTalents.DamageMultiplierER(caster);

        public override bool RequiresUnitTarget => true;
        public override float UnitCastRange => CastRange;
        public override float UnitCastRangeFor(Unit caster) => EffectiveCastRange(caster);
        public override float RangeHint => CastRange;
        public override float RangeHintFor(Unit caster) => EffectiveCastRange(caster);
        public override bool AimOnHudClick => true;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override DamageKind DamageKindFor(Unit caster) => RohanCombo.RohanDamageKindFor(caster);
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);

        internal override bool BlocksActions(Unit caster) => IsFlexing;

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            RohanStandController.Of(caster)?.IsStandStunned(sim) != true;

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            RohanStandController.Of(caster)?.IsStandStunned(sim) != true
            && sim.CanHitEnemy(caster, target.Unit, isDirect: true)
            && sim.IsVisibleTo(target.Unit, caster)
            && !sim.IsCamouflagedFrom(target.Unit, caster);

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target)
        {
            if (RohanStandController.Of(caster)?.IsStandStunned(sim) == true || target.Unit == null)
                return false;
            float leash = EffectiveLeashRange(caster);
            return sim.CanHitEnemy(caster, target.Unit, isDirect: true)
                && sim.IsVisibleTo(target.Unit, caster)
                && !sim.IsCamouflagedFrom(target.Unit, caster)
                && Vector2.DistanceSquared(caster.Position, sim.SeenPosition(caster, target.Unit)) <= leash * leash;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var target = caster.CastTarget.Unit;
            if (target == null) return;
            var seen = sim.SeenPosition(caster, target);
            var dir = Simulation.SafeDirection(caster.Position, seen, caster.Facing, out double dist);
            Simulation.Face(caster, dir, instant: true);

            // Launch Heaven's Door from Rohan's side straight into the target during cast windup!
            var impactPos = dist > 56.0 ? seen - dir * 56f : caster.Position + dir * 70f;
            RohanStandController.Of(caster)?.SummonOrCommandStand(
                sim, caster, impactPos, dir, RohanStandAction.RushToTarget,
                actionDuration: CastTime + 0.06f, holdDuration: CastTime + 0.10f,
                respectLeash: true, spawnAtOwner: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var victim = target.Unit;
            if (victim == null || !sim.CanHitEnemy(caster, victim, isDirect: true)) return;
            if (RohanStandController.Of(caster)?.IsStandStunned(sim) == true) return;
            var seen = sim.SeenPosition(caster, victim);
            float leash = EffectiveLeashRange(caster);
            if (Vector2.DistanceSquared(caster.Position, seen) > leash * leash) return;

            var dir = Simulation.SafeDirection(caster.Position, seen, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            float rawDmg = caster.Intelligence * EffectiveDamageMultiplier(caster);
            float estDmg = sim.EstimateHitDamage(caster, victim, rawDmg, magical: !RohanCombo.IsAwakened(caster));
            var defense = sim.ResolveDefense(
                victim, EffectiveCombatLevel(caster), dir, caster.Position,
                canParry: false, out _, seen, blockedDamage: estDmg,
                attackerAbility: this, attacker: caster, isUnitTargeted: true);
            if (defense == DefenseResult.Blocked || defense == DefenseResult.Parried)
            {
                RohanStandController.Of(caster)?.SummonOrCommandStand(
                    sim, caster, seen - dir * 68f, dir, RohanStandAction.OpenBook,
                    actionDuration: 0.30f, holdDuration: 0.30f, respectLeash: true);
                return;
            }

            float dealt = rawDmg > 0f ? RohanCombo.ApplyRohanDamage(sim, caster, victim, rawDmg, isDirect: true) : 0f;
            if (sim.WasHitCountered(caster, victim, dealt)) return;

            EmitRCue(sim, caster, victim.Id, victim.Position, CueSlam);
            if (!caster.IsAlive || !victim.IsAlive) return;

            var lockHost = victim.SharesOwnerHealth ? (sim.GetHero(victim) ?? victim) : victim;
            if (LockDuration > 0f && lockHost.IsAlive)
                RohanSafetyLockModifier.Apply(sim, lockHost, caster, caster.Id, LockDuration, isDirect: true);

            // The prohibition applies on hit. Only a successful stun starts the displacement sequence.
            if (StunDuration <= 0f || !Simulation.CanGrabEnemy(sim, caster, victim, EffectiveCombatLevel(caster)))
                return;
            if (sim.IsAuthority && (sim.ApplyModifier<StunModifier>(victim, caster, StunDuration) == null
                || !Simulation.IsEffectivelyStunned(victim)))
                return;
            if (KnockbackDistance > 0f && KnockbackDuration > 0f)
                sim.ApplyKnockback(victim, caster, dir, KnockbackDistance, KnockbackDuration,
                    height: KnockbackHeight, isDirect: true, source: this);

            // Stand slams lightly into the enemy and stays right in punching range for the 6-beat flurry!
            var standFollowPos = seen + dir * (KnockbackDistance - 58f);
            RohanStandController.Of(caster)?.SummonOrCommandStand(
                sim, caster, standFollowPos, dir, RohanStandAction.OpenBook,
                actionDuration: StunDuration, holdDuration: StunDuration, respectLeash: true);

            // Plant Rohan in place flexing while Heaven's Door inscribes Safety Lock.
            FlexRemaining = StunDuration;
            FlurryVictimId = victim.Id;
            FlurryBeatsDone = 0;
            flurryDir = dir;
            caster.MoveTarget = null;
            caster.AttackWardId = -1;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!IsFlexing) return;

            if (caster == null || !caster.IsAlive || Simulation.IsEffectivelyStunned(caster))
            {
                ClearFlexState();
                return;
            }

            // If Heaven's Door is stunned or dismissed mid-inscription, Rohan drops the flex pose immediately.
            var standCtrl = RohanStandController.Of(caster);
            var stand = standCtrl?.GetActiveStand(sim);
            if ((sim.IsAuthority && stand == null) || (stand != null && Simulation.IsEffectivelyStunned(stand)))
            {
                ClearFlexState();
                return;
            }

            FlexRemaining = Math.Max(0f, FlexRemaining - dt);
            float elapsed = Math.Max(0f, StunDuration - FlexRemaining);

            if (FlurryVictimId >= 0 && FlurryBeatsDone < FlurryBeatTimes.Length)
            {
                var victim = sim.GetUnit(FlurryVictimId);
                bool victimInvalid = victim == null || !victim.IsAlive || victim.IsHiddenFromMap
                    || !sim.CanHitEnemy(caster, victim, isDirect: true)
                    || (stand != null && Vector2.DistanceSquared(stand.Position, victim.Position) > 320f * 320f)
                    || (sim.IsAuthority && FlexRemaining > Simulation.TickDt * 2f && !Simulation.IsEffectivelyStunned(victim));
                if (victimInvalid)
                {
                    ClearFlexState();
                    return;
                }
                else
                {
                    while (FlurryBeatsDone < FlurryBeatTimes.Length && elapsed >= FlurryBeatTimes[FlurryBeatsDone])
                    {
                        var defense = sim.ResolveDefense(victim, EffectiveCombatLevel(caster), flurryDir,
                            stand?.Position ?? caster.Position, canParry: false, out _, victim.Position,
                            attackerAbility: this, attacker: caster);
                        if (defense == DefenseResult.Blocked || defense == DefenseResult.Parried
                            || !Simulation.CanGrabEnemy(sim, caster, victim, EffectiveCombatLevel(caster)))
                        {
                            ClearFlexState();
                            return;
                        }
                        int beatIdx = FlurryBeatsDone++;
                        bool isFinisher = beatIdx == FlurryBeatTimes.Length - 1;
                        int cueBeat = beatIdx + 1; // 1..5 micro-punches, 6 = finisher

                        if (isFinisher)
                        {
                            if (FinishKnockbackDistance > 0f && FinishKnockbackDuration > 0f)
                                sim.ApplyKnockback(victim, caster, flurryDir, FinishKnockbackDistance, FinishKnockbackDuration,
                                    height: FinishKnockbackHeight, isDirect: true, source: this);
                        }
                        else
                        {
                            if (MicroKnockbackDistance > 0f && MicroKnockbackDuration > 0f)
                                sim.ApplyKnockback(victim, caster, flurryDir, MicroKnockbackDistance, MicroKnockbackDuration,
                                    height: 0f, isDirect: true, source: this);

                            // Keep Heaven's Door tracking right in punching range as each micro-punch nudges the victim back!
                            if (standCtrl != null)
                            {
                                var followPos = victim.Position + flurryDir * (MicroKnockbackDistance - 52f);
                                standCtrl.AnchorPosition = standCtrl.ClampToLeash(caster, followPos);
                                standCtrl.AnchorFacing = flurryDir;
                            }
                        }

                        EmitRCue(sim, caster, victim.Id, victim.Position, cueBeat);
                    }
                }
            }

            if (FlexRemaining <= Simulation.Epsilon)
                ClearFlexState();
        }

        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt) => IsFlexing;

        internal override void OnEnemyDispelled(Simulation sim, Unit owner, Unit dispelledTarget, bool strong)
        {
            if (IsFlexing && FlurryVictimId == dispelledTarget.Id)
                ClearFlexState();
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) => ClearFlexState();

        internal override void CancelActive(Simulation sim, Unit caster) => ClearFlexState();

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ClearFlexState();

        void ClearFlexState()
        {
            FlexRemaining = 0f;
            FlurryVictimId = -1;
            FlurryBeatsDone = 0;
            flurryDir = Vector2.UnitX;
        }

        void EmitRCue(Simulation sim, Unit caster, int victimId, Vector2 pos, int cueBeat)
        {
            int idx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: pos, secondaryId: EncodeCue(victimId, cueBeat));
        }

        internal override bool HasSnapshotState => FlexRemaining > 0f || FlurryVictimId >= 0 || FlurryBeatsDone != 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(FlexRemaining);
            w.Write(FlurryVictimId);
            w.Write((byte)FlurryBeatsDone);
            w.Write(flurryDir.X);
            w.Write(flurryDir.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            float rem = r.ReadSingle();
            int vid = r.ReadInt32();
            byte beats = r.ReadByte();
            float dx = r.ReadSingle();
            float dy = r.ReadSingle();
            if (!(rem >= 0f) || float.IsInfinity(rem)
                || vid < -1 || vid >= sim.Units.Count
                || beats > FlurryBeatTimes.Length
                || !float.IsFinite(dx) || !float.IsFinite(dy))
                throw new InvalidDataException("Bad RohanR state.");
            FlexRemaining = rem;
            FlurryVictimId = vid;
            FlurryBeatsDone = beats;
            flurryDir = Simulation.SafeForwardOr(new Vector2(dx, dy), Vector2.UnitX);
        }

        internal override void ResetSnapshotState() => ClearFlexState();
    }
}
