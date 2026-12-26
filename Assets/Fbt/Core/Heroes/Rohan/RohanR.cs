using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Kishibe Rohan R («Safety Lock», rohan_r): non-targeted LVL 2 Heaven's Door Stand dash.
    /// Heaven's Door surges forward toward the cursor (within its leash) like a Stand Rush and slams into
    /// the first enemy contacted: dealing INT-scaled damage, inscribing Safety Lock (5.0 s), landing a
    /// light opening slam + 1.0 s stun, unleashing 5 rapid micro-knockback punches, and finishing with a
    /// stronger knockback blow. While Heaven's Door executes the inscription flurry, Rohan stands planted
    /// in a JoJo flex pose and cannot move.
    /// </summary>
    public sealed class RohanR : Ability
    {
        public const string Name = "rohan_r";
        public const int CueSlam = 0;
        public const int CueFinishBeat = 6;
        public const int CueDashStart = 7;
        public const int CueClash = 8;

        const float StandDashStartOffset = 36f;
        static readonly float[] FlurryBeatTimes = { 0.14f, 0.28f, 0.42f, 0.56f, 0.70f, 0.86f };

        public static int EncodeCue(int victimId, int cueBeat) => (victimId << 4) | (cueBeat & 0xF);

        public static void DecodeCue(int secondaryId, out int victimId, out int cueBeat)
        {
            victimId = secondaryId >> 4;
            cueBeat = secondaryId & 0xF;
        }

        public int CombatLevel { get; set; } = 2;
        public float DashDistance { get; private set; } = 440f;
        public float DashSpeed { get; private set; } = 1950f;
        public float HitRadius { get; private set; } = 95f;
        public float ForwardRadius { get; private set; } = 65f;
        public float CollisionRadius { get; private set; } = 85f;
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

        public bool IsDashing { get; private set; }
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
            float F(string key, float def) => Kv1.Float(values, key, def);
            float dashDist = values != null && values.ContainsKey("dash_distance")
                ? F("dash_distance", 440f)
                : F("cast_range", 440f);
            return new RohanR
            {
                CombatLevel = Math.Clamp((int)Kv1.Float(kv, "CombatLevel", 2f), 0, 5),
                CastTime = Math.Max(0.02f, F("custom_cast_time", 0.24f)),
                Cooldown = Math.Max(1.0f, F("custom_cooldown", 24.0f)),
                DashDistance = Math.Clamp(dashDist, 120f, 900f),
                DashSpeed = Math.Clamp(F("dash_speed", 1950f), 600f, 4500f),
                HitRadius = Math.Clamp(F("hit_radius", 95f), 40f, 220f),
                ForwardRadius = Math.Clamp(F("forward_radius", 65f), 0f, 180f),
                CollisionRadius = Math.Clamp(F("collision_radius", 85f), 40f, 200f),
                DamageMultiplier = Math.Max(0f, F("damage_multiplier", 2.00f)),
                StunDuration = Math.Max(0f, F("stun_duration", 1.00f)),
                KnockbackDistance = Math.Max(0f, F("knockback_distance", 55f)),
                KnockbackDuration = Math.Max(0f, F("knockback_duration", 0.10f)),
                KnockbackHeight = Math.Max(0f, F("knockback_height", 14f)),
                MicroKnockbackDistance = Math.Max(0f, F("micro_knockback_distance", 18f)),
                MicroKnockbackDuration = Math.Max(0f, F("micro_knockback_duration", 0.07f)),
                FinishKnockbackDistance = Math.Max(0f, F("finish_knockback_distance", 125f)),
                FinishKnockbackDuration = Math.Max(0f, F("finish_knockback_duration", 0.16f)),
                FinishKnockbackHeight = Math.Max(0f, F("finish_knockback_height", 28f)),
                LockDuration = Math.Max(0f, F("lock_duration", 5.0f)),
            };
        }

        public float EffectiveDashDistance(Unit caster) => DashDistance + RohanTalents.RangeBonusRW(caster);
        public float EffectiveDamageMultiplier(Unit caster) => DamageMultiplier + RohanTalents.DamageRIntBonusFor(caster);

        public override bool RequiresUnitTarget => false;
        public override float RangeHint => DashDistance + StandDashStartOffset;
        public override float RangeHintFor(Unit caster) => EffectiveDashDistance(caster) + StandDashStartOffset;
        public override bool AimOnHudClick => true;
        internal override bool AllowsMovementDuringCast => true;
        public override bool SuppressesDefaultCastClip(Unit caster) => caster != null && caster.MoveTarget.HasValue;
        public override DamageKind DamageKind => DamageKind.Magical;
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.DelayedCut;
        public override DamageKind DamageKindFor(Unit caster) => RohanCombo.RohanDamageKindFor(caster);
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);

        internal override bool BlocksActions(Unit caster) => IsFlexing;

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            !IsDashing && !IsFlexing && RohanStandController.Of(caster)?.IsStandStunned(sim) != true;

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target) =>
            caster != null && caster.IsAlive && RohanStandController.Of(caster)?.IsStandStunned(sim) != true;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            if (!caster.MoveTarget.HasValue && caster.Dash == null)
                Simulation.Face(caster, dir, instant: true);

            var standCtrl = RohanStandController.Of(caster);
            if (standCtrl != null)
            {
                var startPos = ComputeDashStartSpot(sim, caster, standCtrl, dir);
                float hold = Math.Max(0.32f, CastTimeFor(caster) + 0.18f);
                standCtrl.SummonOrCommandStand(
                    sim, caster, startPos, dir, RohanStandAction.RushToTarget,
                    actionDuration: hold, holdDuration: hold,
                    respectLeash: true, spawnAtOwner: true);
            }
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            if (!caster.MoveTarget.HasValue && caster.Dash == null)
                Simulation.Face(caster, dir, instant: true);

            var standCtrl = RohanStandController.Of(caster);
            if (standCtrl == null || standCtrl.IsStandStunned(sim))
            {
                CooldownRemaining = 0f;
                return;
            }

            var startPos = ComputeDashStartSpot(sim, caster, standCtrl, dir);
            float effectiveDist = Math.Min(
                EffectiveDashDistance(caster),
                Math.Max(80f, standCtrl.EffectiveLeashRange(caster) - StandDashStartOffset - 4f));
            float dashDur = effectiveDist / Math.Max(200f, DashSpeed);

            var stand = standCtrl.SummonOrCommandStand(
                sim, caster, startPos, dir, RohanStandAction.RushToTarget,
                actionDuration: dashDur + 0.16f, holdDuration: 0f,
                respectLeash: true, spawnAtOwner: true);
            if (stand == null || Simulation.IsEffectivelyStunned(stand))
                return;

            var standCore = RohanStandCore.Of(stand);
            if (standCore == null)
                return;

            // Snap Heaven's Door onto the launch spot directly ahead of Rohan so point-blank enemies are never skipped.
            if (Vector2.DistanceSquared(stand.Position, startPos) > 64f * 64f)
                stand.LastTeleportTick = sim.Tick;
            stand.Position = startPos;
            for (int h = 0; h < stand.history.Length; h++) stand.history[h] = startPos;
            stand.Knockback = null;
            stand.MoveTarget = null;
            Simulation.Face(stand, dir, instant: true);

            standCtrl.Returning = false;
            standCtrl.AnchorOverrideRemaining = 0f;
            standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, dashDur + 2.0f);

            int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            var rawDest = startPos + dir * effectiveDist;
            var dp = new DashParams
            {
                Duration = dashDur + 0.08f,
                HitRadius = HitRadius,
                ForwardRadius = ForwardRadius,
                FrontOnly = false,
                CollisionRadius = CollisionRadius,
                Level = lvl,
                LevelClampDelta = (sbyte)clampDelta,
                StopOnHit = true,
                KeepFacing = true,
                TerrainMode = DashTerrainMode.Stop,
            };

            ClearState();
            IsDashing = true;
            flurryDir = dir;

            sim.StartDash(stand, standCore, rawDest, DashSpeed, dp);
            EmitRCue(sim, caster, victimId: -1, startPos, CueDashStart);

            if (stand.Dash == null)
            {
                // Pressed right against a wall: check point-blank enemy directly in front of Heaven's Door before giving up.
                if (!TryPointBlankContact(sim, caster, stand, dir, lvl, clampDelta))
                {
                    ClearState();
                    if (standCore.Action == RohanStandAction.RushToTarget)
                        standCore.SetAction(RohanStandAction.Idle, 0f, default);
                }
            }
        }

        internal float EstimateStandDashHitDamage(Simulation sim, Unit owner, Unit stand, DashState dash, Unit target)
        {
            if (sim == null || owner == null || target == null) return 0f;
            float rawDmg = owner.Intelligence * EffectiveDamageMultiplier(owner);
            return sim.EstimateHitDamage(owner, target, rawDmg, magical: !RohanCombo.IsAwakened(owner));
        }

        internal void OnStandDashHit(Simulation sim, Unit owner, Unit stand, Unit target)
        {
            if (!IsDashing || sim == null || owner == null || !owner.IsAlive || stand == null || target == null || !target.IsAlive)
                return;
            if (target == owner || target == stand)
                return;
            if (stand.Dash?.Parried == true && sim.AreAllies(owner, target))
                return;
            if (!sim.CanHitEnemy(owner, target, isDirect: true))
                return;

            int ownerAbilityIdx = owner.abilities.IndexOf(this);
            int hitLevel = stand.Dash != null ? stand.Dash.Params.Level : EffectiveCombatLevel(owner);
            var ownerCast = sim.CurrentCast(owner, ownerAbilityIdx);
            using (sim.Acting(owner, this))
            {
                var prevHit = sim.PushActiveHit(HitVia.Dash, owner.Id, ownerAbilityIdx, hitLevel, ownerCast);
                try { ActivateOnTarget(sim, owner, stand, target); }
                finally { sim.activeHit = prevHit; }
            }
        }

        internal void OnStandDashFinish(Simulation sim, Unit owner, Unit stand, DashState dash, DashEnd reason)
        {
            if (!IsDashing) return;

            if (reason == DashEnd.Collide && owner != null && stand != null)
                EmitRCue(sim, owner, victimId: -1, stand.Position, CueClash);

            IsDashing = false;

            if (stand != null && stand.IsAlive && !Simulation.IsEffectivelyStunned(stand))
            {
                var core = RohanStandCore.Of(stand);
                if (core != null && core.Action == RohanStandAction.RushToTarget)
                    core.SetAction(RohanStandAction.Idle, 0f, default);
                var ctrl = RohanStandController.Of(owner);
                if (ctrl != null)
                    ctrl.AnchorOverrideRemaining = 0f;
            }
        }

        bool TryPointBlankContact(Simulation sim, Unit owner, Unit stand, Vector2 dir, int lvl, int clampDelta)
        {
            float reach = HitRadius + ForwardRadius + Simulation.HullRadius;
            float reachSq = reach * reach;
            Unit best = null;
            float bestDistSq = float.PositiveInfinity;

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == owner || u == stand || !u.IsTargetable || u.IsProtected || u.IsComboProtected) continue;
                if (!sim.CanHitEnemy(owner, u, isDirect: true)) continue;
                var seen = sim.SeenPosition(owner, u);
                float d2 = Vector2.DistanceSquared(stand.Position, seen);
                if (d2 > reachSq || d2 >= bestDistSq) continue;
                best = u;
                bestDistSq = d2;
            }
            if (best == null) return false;

            // Enforce LVL dash clash against active enemy dashes before defense/grab.
            if (best.Dash is DashState td && (td.Params.Level > 0 || td.Params.ClashesAtZeroLevel)
                && td.PendingEnd == null && best.IsAlive && !Simulation.IsEffectivelyStunned(best) && !best.IsHiddenFromMap)
            {
                int atkLvl = Simulation.BoostLevelAgainst(stand, best, lvl, clampDelta, minLevel: 1);
                int defLvl = Simulation.BoostLevelAgainst(best, stand, td.Params.Level, td.Params.LevelClampDelta,
                    minLevel: td.Params.ClashesAtZeroLevel ? 0 : 1);
                int ownAbilityIdx = owner != null ? owner.abilities.IndexOf(this) : -1;
                var ownCast = sim.CurrentCast(owner, ownAbilityIdx);
                if (defLvl >= atkLvl
                    && !sim.EvadesClash(owner, atkLvl, best, td.AbilityIndex, td.Cast, td.Clock.Id, defLvl)
                    && !sim.EvadesClash(best, defLvl, owner, ownAbilityIdx, ownCast, -1, atkLvl))
                {
                    bool equal = defLvl == atkLvl;
                    sim.QueueClashOutcome(owner, ownAbilityIdx, ownCast, equal ? ClashOutcome.Tied : ClashOutcome.Lost,
                        best, td.AbilityIndex, td.Cast, viaDefense: false);
                    sim.EmitEvent(stand.Id, equal ? SimEventKind.AttackClash : SimEventKind.DefensePierced);
                    if (equal && best.Dash == td)
                    {
                        var dashAb = td.AbilityIndex >= 0 && td.AbilityIndex < best.abilities.Count ? best.abilities[td.AbilityIndex] : null;
                        bool protectedDash = best.IsComboAnchored
                            || (dashAb != null && (dashAb.IsCombo || dashAb.IgnoresStunDuringDash(best, td) || dashAb.DeflectsClashingAttacks(best, td)));
                        if (!protectedDash)
                        {
                            if (!sim.KeepsUnbreakableDash(best, lost: false, -1, opponentIsCombo: IsComboFor(owner)))
                                sim.EndDash(best, DashEnd.Collide);
                            sim.EmitEvent(best.Id, SimEventKind.AttackClash);
                        }
                    }
                    sim.FlushClashOutcomes();
                    EmitRCue(sim, owner, victimId: -1, stand.Position, CueClash);
                    return false;
                }
            }

            var seenBest = sim.SeenPosition(owner, best);
            var strikeDir = Simulation.SafeDirection(owner.Position, seenBest, dir, out _);
            var def = sim.ResolveDefense(best, lvl, strikeDir, stand.Position, canParry: false, out _, seenBest,
                blockedDamage: EstimateStandDashHitDamage(sim, owner, stand, null, best),
                attackerAbility: this, attacker: owner, attackLevelClampDelta: clampDelta);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                return false;

            ActivateOnTarget(sim, owner, stand, best);
            return true;
        }

        void ActivateOnTarget(Simulation sim, Unit owner, Unit stand, Unit victim)
        {
            IsDashing = false;

            var seen = sim.SeenPosition(owner, victim);
            var dir = Simulation.SafeDirection(owner.Position, seen, flurryDir, out _);
            if (!owner.MoveTarget.HasValue && owner.Dash == null && owner.Casting == null)
                Simulation.Face(owner, dir, instant: true);
            Simulation.Face(stand, dir, instant: true);

            float rawDmg = owner.Intelligence * EffectiveDamageMultiplier(owner);
            float dealt = rawDmg > 0f ? RohanCombo.ApplyRohanDamage(sim, owner, victim, rawDmg, isDirect: true) : 0f;
            if (sim.WasHitCountered(owner, victim, dealt))
            {
                ResetStandRushPose(stand);
                return;
            }

            EmitRCue(sim, owner, victim.Id, victim.Position, CueSlam);
            if (!owner.IsAlive || !victim.IsAlive)
            {
                ResetStandRushPose(stand);
                return;
            }

            var lockHost = victim.SharesOwnerHealth ? (sim.HealthPoolUnit(victim) ?? victim) : victim;
            if (LockDuration > 0f && lockHost.IsAlive)
                RohanSafetyLockModifier.Apply(sim, lockHost, owner, owner.Id, LockDuration, isDirect: true);

            // The prohibition applies on hit. Only a successful stun starts the displacement flurry.
            if (StunDuration <= 0f || !Simulation.CanGrabEnemy(sim, owner, victim, EffectiveCombatLevel(owner)))
            {
                ResetStandRushPose(stand);
                return;
            }
            if (sim.IsAuthority && (sim.ApplyModifier<StunModifier>(victim, owner, StunDuration) == null
                || !Simulation.IsEffectivelyStunned(victim)))
            {
                ResetStandRushPose(stand);
                return;
            }
            if (KnockbackDistance > 0f && KnockbackDuration > 0f)
                sim.ApplyKnockback(victim, owner, dir, KnockbackDistance, KnockbackDuration,
                    height: KnockbackHeight, isDirect: true, source: this);

            // Stand slams lightly into the enemy and stays right in punching range for the 6-beat flurry!
            var standFollowPos = seen + dir * (KnockbackDistance - 58f);
            RohanStandController.Of(owner)?.SummonOrCommandStand(
                sim, owner, standFollowPos, dir, RohanStandAction.OpenBook,
                actionDuration: StunDuration, holdDuration: StunDuration, respectLeash: true);

            // Plant Rohan in place flexing while Heaven's Door inscribes Safety Lock.
            Simulation.Face(owner, dir, instant: true);
            FlexRemaining = StunDuration;
            FlurryVictimId = victim.Id;
            FlurryBeatsDone = 0;
            flurryDir = dir;
            owner.MoveTarget = null;
            owner.AttackWardId = -1;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (IsDashing)
            {
                var dStandCtrl = RohanStandController.Of(caster);
                var dStand = dStandCtrl?.GetActiveStand(sim);
                bool broken = caster == null || !caster.IsAlive || Simulation.IsEffectivelyStunned(caster)
                    || dStand == null || !dStand.IsAlive || Simulation.IsEffectivelyStunned(dStand)
                    || dStand.Knockback != null;
                if (broken)
                {
                    AbortDash(sim, caster);
                    return;
                }
                if (!caster.MoveTarget.HasValue && caster.Dash == null && caster.Casting == null)
                    Simulation.Face(caster, flurryDir, instant: true);
                dStandCtrl.ActiveRemaining = Math.Max(dStandCtrl.ActiveRemaining, 1.5f);
                if (dStand.Dash == null)
                {
                    IsDashing = false;
                    ResetStandRushPose(dStand);
                }
                return;
            }

            if (!IsFlexing) return;

            if (caster == null || !caster.IsAlive || Simulation.IsEffectivelyStunned(caster))
            {
                ClearState();
                return;
            }

            // If Heaven's Door is stunned or dismissed mid-inscription, Rohan drops the flex pose immediately.
            var standCtrl = RohanStandController.Of(caster);
            var stand = standCtrl?.GetActiveStand(sim);
            if ((sim.IsAuthority && stand == null) || (stand != null && Simulation.IsEffectivelyStunned(stand)))
            {
                ClearState();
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
                    ClearState();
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
                            ClearState();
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
                ClearState();
        }

        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt) => IsFlexing;

        internal override void OnEnemyDispelled(Simulation sim, Unit owner, Unit dispelledTarget, bool strong)
        {
            if (IsFlexing && FlurryVictimId == dispelledTarget.Id)
                ClearState();
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) => AbortDash(sim, caster);

        internal override void CancelActive(Simulation sim, Unit caster) => AbortDash(sim, caster);

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => AbortDash(sim, caster);

        void AbortDash(Simulation sim, Unit caster)
        {
            if (IsDashing && sim != null && caster != null)
            {
                var stand = RohanStandController.Of(caster)?.GetActiveStand(sim);
                if (stand != null)
                {
                    if (stand.Dash != null)
                        sim.EndDash(stand, DashEnd.Interrupted);
                    ResetStandRushPose(stand);
                }
            }
            ClearState();
        }

        static void ResetStandRushPose(Unit stand)
        {
            if (stand != null && stand.IsAlive && !Simulation.IsEffectivelyStunned(stand)
                && RohanStandCore.Of(stand) is RohanStandCore core
                && core.Action == RohanStandAction.RushToTarget)
                core.SetAction(RohanStandAction.Idle, 0f, default);
        }

        static Vector2 ComputeDashStartSpot(Simulation sim, Unit caster, RohanStandController ctrl, Vector2 dir)
        {
            var desired = caster.Position + dir * StandDashStartOffset;
            desired = ctrl.ClampToLeash(caster, desired);
            if (sim.Nav != null && sim.Nav.IsLoaded)
                desired = sim.ClampBlink(caster.Position, desired);
            return desired;
        }

        void ClearState()
        {
            IsDashing = false;
            FlexRemaining = 0f;
            FlurryVictimId = -1;
            FlurryBeatsDone = 0;
            flurryDir = Vector2.UnitX;
        }

        void EmitRCue(Simulation sim, Unit caster, int victimId, Vector2 pos, int cueBeat) =>
            EmitCue(sim, caster, EncodeCue(victimId, cueBeat), position: pos);

        internal override bool HasSnapshotState =>
            IsDashing || FlexRemaining > 0f || FlurryVictimId >= 0 || FlurryBeatsDone != 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(IsDashing);
            w.Write(FlexRemaining);
            w.Write(FlurryVictimId);
            w.Write((byte)FlurryBeatsDone);
            w.Write(flurryDir.X);
            w.Write(flurryDir.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            bool dashing = r.ReadBoolean();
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
            IsDashing = dashing;
            FlexRemaining = rem;
            FlurryVictimId = vid;
            FlurryBeatsDone = beats;
            flurryDir = Simulation.SafeForwardOr(new Vector2(dx, dy), Vector2.UnitX);
        }

        internal override void ResetSnapshotState() => ClearState();
    }
}
