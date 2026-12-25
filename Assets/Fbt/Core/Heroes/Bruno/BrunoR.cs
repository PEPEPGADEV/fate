using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum BrunoRPhase : byte
    {
        None = 0,
        Dashing = 1,
        Barrage = 2,
        FinisherWindup = 3,
    }

    /// <summary>
    /// Normal dispellable stun hold applied while Sticky Fingers delivers its short Stand Rush barrage (Bruno R).
    /// Respects all non-combo interrupt-safety rules: dispellable by basic/strong debuff dispels and released cleanly
    /// on displace, Stand stun, or owner stun.
    /// </summary>
    public sealed class BrunoRushHoldModifier : Modifier
    {
        public override bool Stuns => true;
        public override bool BlocksActions => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;
        internal override bool RemovedOnDisplace(Ability source) => !(source is BrunoR);
        internal override int DamageRecapAbilityIndex(Unit caster) =>
            caster != null && caster.FindAbility<BrunoR>() is Ability ab ? caster.abilities.IndexOf(ab) : -1;

        public static BrunoRushHoldModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is BrunoRushHoldModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        internal override void OnDispelled(Simulation sim, Unit target) =>
            BrunoD.SettleDispelledTarget(sim, target);
    }

    /// <summary>
    /// Bruno Bucciarati R — Ari Rush:
    /// Classic short Stand Rush. Sticky Fingers surges forward in a short LVL 2 Stand dash (within its leash)
    /// and activates on the first enemy contacted: unleashing a rapid ~1.74 s barrage of punches followed by
    /// a rising uppercut finisher that launches the target high into the air (opening directly into Bruno T).
    /// </summary>
    public sealed class BrunoR : Ability
    {
        public const string Name = "bruno_r";

        public const int CueDashStart = 1;
        public const int CueBarrageStart = 2;
        public const int CueBarrageHit = 3;
        public const int CueFinisherWindup = 4;
        public const int CueFinisherImpact = 5;
        public const int CueClash = 6;

        const float StandDashStartOffset = 36f;

        public int CombatLevel { get; set; } = 2;
        public int ShieldLevel { get; set; } = 1;
        public float DashDistance { get; set; } = 440f;
        public float DashSpeed { get; set; } = 1950f;
        public float HitRadius { get; set; } = 95f;
        public float ForwardRadius { get; set; } = 65f;
        public float CollisionRadius { get; set; } = 85f;
        public float BarrageDuration { get; set; } = 1.10f;
        public int BarrageHitCount { get; set; } = 12;
        public float BarrageHitDamageMultiplier { get; set; } = 0.225f;
        public float BarragePushPerHit { get; set; } = 26f;
        public float FinisherWindupDuration { get; set; } = 0.18f;
        public float FinisherDamageMultiplier { get; set; } = 1.35f;
        public float KnockupHeight { get; set; } = 330f;
        public float KnockupDistance { get; set; } = 120f;
        public float KnockupDuration { get; set; } = 0.95f;
        public float KnockupRootDuration { get; set; } = 0.95f;
        public float StandOffsetFromVictim { get; set; } = 72f;

        public BrunoRPhase Phase { get; internal set; }
        public int VictimId { get; internal set; } = -1;
        public float PhaseElapsed { get; internal set; }
        public int BarrageHitsDone { get; internal set; }
        public Vector2 RushDir { get; internal set; } = Vector2.UnitX;
        public Vector2 VictimPos { get; internal set; }

        public float TotalRushDuration => BarrageDuration + FinisherWindupDuration;

        public static BrunoR Of(Unit unit) => unit?.FindAbility<BrunoR>();

        public static BrunoR FromData()
        {
            var raw = HeroData.Ability(Name);
            var v = Kv1.Block(raw, "AbilityValues");
            float F(string key, float def) => Kv1.Float(v, key, def);
            float knockupRoot = v != null && v.ContainsKey("knockup_root_duration")
                ? F("knockup_root_duration", 0.95f)
                : F("knockup_stun_duration", 0.95f);
            return new BrunoR
            {
                CombatLevel = Math.Clamp((int)Kv1.Float(raw, "CombatLevel", F("combat_level", 2f)), 0, 5),
                ShieldLevel = Math.Clamp((int)F("shield_level", 1f), 0, 5),
                CastTime = Math.Max(0.02f, F("custom_cast_time", 0.16f)),
                Cooldown = Math.Max(1.0f, F("custom_cooldown", 22.0f)),
                DashDistance = Math.Clamp(F("dash_distance", 440f), 120f, 900f),
                DashSpeed = Math.Clamp(F("dash_speed", 1950f), 600f, 4500f),
                HitRadius = Math.Clamp(F("hit_radius", 95f), 40f, 220f),
                ForwardRadius = Math.Clamp(F("forward_radius", 65f), 0f, 180f),
                CollisionRadius = Math.Clamp(F("collision_radius", 85f), 40f, 200f),
                BarrageDuration = Math.Clamp(F("barrage_duration", 1.10f), 0.40f, 4.00f),
                BarrageHitCount = Math.Clamp((int)F("barrage_hit_count", 12f), 2, 32),
                BarrageHitDamageMultiplier = Math.Max(0f, F("barrage_hit_damage_multiplier", 0.225f)),
                BarragePushPerHit = Math.Clamp(F("barrage_push_per_hit", 26f), 0f, 100f),
                FinisherWindupDuration = Math.Clamp(F("finisher_windup_duration", 0.18f), 0.08f, 0.80f),
                FinisherDamageMultiplier = Math.Max(0f, F("finisher_damage_multiplier", 1.35f)),
                KnockupHeight = Math.Max(60f, F("knockup_height", 330f)),
                KnockupDistance = Math.Max(0f, F("knockup_distance", 120f)),
                KnockupDuration = Math.Clamp(F("knockup_duration", 0.95f), 0.20f, 2.50f),
                KnockupRootDuration = Math.Max(0f, knockupRoot),
                StandOffsetFromVictim = Math.Clamp(F("stand_offset_from_victim", 72f), 40f, 130f),
            };
        }

        public float EffectiveBarrageHitDamageMultiplier(Unit caster) =>
            BarrageHitDamageMultiplier * (BrunoTalents.HasRelentlessAri(caster) ? BrunoTalents.RelentlessAriRDamageMultiplier : 1f);

        public float EffectiveFinisherDamageMultiplier(Unit caster) =>
            FinisherDamageMultiplier * (BrunoTalents.HasRelentlessAri(caster) ? BrunoTalents.RelentlessAriRDamageMultiplier : 1f);

        public int EffectiveShieldLevel(Unit caster) => Simulation.BoostDefenseLevel(caster, ShieldLevel);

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

        internal bool HasOwnerDefense(Unit caster) => HasActiveCastDefense(caster);

        internal void RestoreOwnerShieldAfterSplit(Simulation sim, Unit caster)
        {
            if (Phase == BrunoRPhase.None || sim == null || !sim.IsAuthority || caster == null || !caster.IsAlive) return;
            int shieldLvl = EffectiveShieldLevel(caster);
            if (shieldLvl <= 0) return;
            float remDur = Phase switch
            {
                BrunoRPhase.Dashing => DashDistance / Math.Max(200f, DashSpeed) + 0.15f,
                BrunoRPhase.Barrage => Math.Max(0.15f, TotalRushDuration - PhaseElapsed + 0.20f),
                BrunoRPhase.FinisherWindup => Math.Max(0.15f, FinisherWindupDuration - PhaseElapsed + 0.20f),
                _ => 0f,
            };
            if (remDur > 0f)
                sim.ApplyDefense(caster, caster, shieldLvl, remDur, 360f, ParryKind.None, source: this);
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.FlurryCounter;
        public override float RangeHint => DashDistance + StandDashStartOffset;
        public override bool AimOnHudClick => true;
        internal override bool AllowsMovementDuringCast => true;
        internal override bool PreservesAirArcOnWallHit => true;
        public override bool SuppressesDefaultCastClip(Unit caster) => caster != null && caster.MoveTarget.HasValue;
        internal override bool IgnoresStunDuringCast(Unit caster) => HasActiveCastDefense(caster);

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Phase == BrunoRPhase.Barrage || Phase == BrunoRPhase.FinisherWindup)
            {
                float total = TotalRushDuration;
                float elapsed = Phase == BrunoRPhase.Barrage ? PhaseElapsed : BarrageDuration + PhaseElapsed;
                remainingSeconds = Math.Max(0f, total - elapsed);
                return total > 0f ? Math.Clamp(remainingSeconds / total, 0f, 1f) : -1f;
            }
            remainingSeconds = 0f;
            return -1f;
        }

        internal override bool BlocksTargetKnockback(Unit owner, Unit target) =>
            (Phase == BrunoRPhase.Barrage || Phase == BrunoRPhase.FinisherWindup)
            && target != null && target.Id == VictimId;

        protected internal override bool CanCast(Simulation sim, Unit caster)
        {
            if (Phase != BrunoRPhase.None) return false;
            var q = BrunoQ.Of(caster);
            if (q != null && q.Phase != BrunoQPhase.None) return false;
            var d = BrunoD.Of(caster);
            if (d != null && d.Phase != BrunoZipperPhase.None && d.Phase != BrunoZipperPhase.Approaching) return false;
            var w = BrunoW.Of(caster);
            if (w != null && w.Phase != BrunoWPhase.None && w.Phase != BrunoWPhase.Approaching) return false;
            if (BrunoE.Of(caster)?.IsDashing == true) return false;
            var t = BrunoT.Of(caster);
            if (t != null && t.Phase != BrunoTPhase.None) return false;
            var arr = BrunoTArrivederci.Of(caster);
            if (arr != null && arr.Phase != BrunoArrivederciPhase.None) return false;
            if (BrunoStandBarrier.IsHolding(caster)) return false;
            if (BrunoCombo.Of(caster)?.IsControllingStand == true) return false;
            var standCtrl = BrunoStandController.Of(caster);
            if (standCtrl != null && standCtrl.IsStandStunned(sim)) return false;
            return true;
        }

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target)
        {
            if (caster == null || !caster.IsAlive) return false;
            var standCtrl = BrunoStandController.Of(caster);
            return standCtrl == null || !standCtrl.IsStandStunned(sim);
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            if (!caster.MoveTarget.HasValue && caster.Dash == null)
                Simulation.Face(caster, dir, instant: true);

            var standCtrl = BrunoStandController.Of(caster);
            Unit stand = null;
            if (standCtrl != null)
            {
                var startPos = ComputeDashStartSpot(sim, caster, standCtrl, dir);
                float hold = Math.Max(0.32f, CastTimeFor(caster) + 0.18f);
                stand = standCtrl.SummonOrCommandStand(sim, caster, startPos, dir,
                    BrunoStandAction.RushDash, actionDuration: hold, holdDuration: hold);
            }
            ApplyShields(sim, caster, stand, CastTimeFor(caster) + 0.08f);
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster) =>
            ClearShields(sim, caster);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            if (!caster.MoveTarget.HasValue && caster.Dash == null)
                Simulation.Face(caster, dir, instant: true);

            var standCtrl = BrunoStandController.Of(caster);
            if (standCtrl == null || standCtrl.IsStandStunned(sim))
            {
                ClearShields(sim, caster);
                CooldownRemaining = 0f;
                return;
            }

            var startPos = ComputeDashStartSpot(sim, caster, standCtrl, dir);
            float dashDur = DashDistance / Math.Max(200f, DashSpeed);
            var stand = standCtrl.SummonOrCommandStand(sim, caster, startPos, dir,
                BrunoStandAction.RushDash, actionDuration: dashDur + 0.16f, holdDuration: 0f);
            if (stand == null || Simulation.IsEffectivelyStunned(stand))
            {
                ClearShields(sim, caster);
                return;
            }

            var standCore = BrunoStandCore.Of(stand);
            if (standCore == null)
            {
                ClearShields(sim, caster);
                return;
            }

            // Snap Sticky Fingers cleanly onto the launch spot directly ahead of Bruno so point-blank enemies are never skipped.
            if (Vector2.DistanceSquared(stand.Position, startPos) > 64f * 64f)
                stand.LastTeleportTick = sim.Tick;
            stand.Position = startPos;
            for (int h = 0; h < stand.history.Length; h++) stand.history[h] = startPos;
            stand.Knockback = null;
            stand.MoveTarget = null;
            Simulation.Face(stand, dir, instant: true);

            standCtrl.Returning = false;
            standCtrl.AnchorOverrideRemaining = 0f;
            standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, dashDur + 2.2f);

            int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            float effectiveDist = Math.Min(DashDistance, Math.Max(80f, standCtrl.LeashRange - StandDashStartOffset - 4f));
            var rawDest = startPos + dir * effectiveDist;
            var dp = new DashParams
            {
                Duration = effectiveDist / Math.Max(200f, DashSpeed) + 0.08f,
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

            Phase = BrunoRPhase.Dashing;
            VictimId = -1;
            PhaseElapsed = 0f;
            BarrageHitsDone = 0;
            RushDir = dir;
            VictimPos = startPos;

            ApplyShields(sim, caster, stand, dashDur + 0.15f);

            sim.StartDash(stand, standCore, rawDest, DashSpeed, dp);
            EmitCue(sim, caster, CueDashStart, startPos, -1);

            if (stand.Dash == null)
            {
                // Pressed right against a wall: check point-blank enemy directly in front of Sticky Fingers before giving up.
                if (!TryPointBlankContact(sim, caster, stand, dir, lvl, clampDelta))
                {
                    Finish(sim, caster);
                    if (standCore.Action == BrunoStandAction.RushDash)
                        standCore.SetAction(BrunoStandAction.Idle, 0f, default);
                }
            }
        }

        internal float EstimateStandDashHitDamage(Simulation sim, Unit owner, Unit stand, DashState dash, Unit target)
        {
            if (sim == null || owner == null || target == null) return 0f;
            float totalMult = EffectiveBarrageHitDamageMultiplier(owner) * Math.Max(1, BarrageHitCount) + EffectiveFinisherDamageMultiplier(owner);
            return sim.EstimateHitDamage(owner, target, owner.Agility * totalMult, magical: true);
        }

        internal void OnStandDashHit(Simulation sim, Unit owner, Unit stand, Unit target)
        {
            if (Phase != BrunoRPhase.Dashing || sim == null || owner == null || !owner.IsAlive || stand == null || target == null || !target.IsAlive)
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
            if (Phase != BrunoRPhase.Dashing) return;

            if (reason == DashEnd.Collide && owner != null && stand != null)
                EmitCue(sim, owner, CueClash, stand.Position, -1);

            Finish(sim, owner);

            if (stand != null && stand.IsAlive && !Simulation.IsEffectivelyStunned(stand))
            {
                var core = BrunoStandCore.Of(stand);
                if (core != null && core.Action == BrunoStandAction.RushDash)
                    core.SetAction(BrunoStandAction.Idle, 0f, default);
                var ctrl = BrunoStandController.Of(owner);
                if (ctrl != null)
                    ctrl.AnchorOverrideRemaining = 0f;
            }
        }

        internal static Unit TryFindPointBlankContact(
            Simulation sim,
            Unit owner,
            Unit stand,
            Ability attackerAbility,
            Vector2 dir,
            float reach,
            int lvl,
            int clampDelta,
            bool isCombo,
            Func<Unit, bool> isValidCandidate,
            Func<Unit, float> estimateBlockedDamage,
            out bool clashed)
        {
            clashed = false;
            float reachSq = reach * reach;
            Unit best = null;
            float bestDistSq = float.PositiveInfinity;

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == owner || u == stand || !isValidCandidate(u)) continue;
                if (!sim.CanHitEnemy(owner, u, isDirect: true)) continue;
                var seen = sim.SeenPosition(owner, u);
                float d2 = Vector2.DistanceSquared(stand.Position, seen);
                if (d2 > reachSq || d2 >= bestDistSq) continue;
                best = u;
                bestDistSq = d2;
            }
            if (best == null) return null;

            // Enforce LVL dash clash against active enemy dashes before defense/grab.
            if (best.Dash is DashState td && (td.Params.Level > 0 || td.Params.ClashesAtZeroLevel)
                && td.PendingEnd == null && best.IsAlive && !Simulation.IsEffectivelyStunned(best) && !best.IsHiddenFromMap)
            {
                int atkLvl = Simulation.BoostLevelAgainst(stand, best, lvl, clampDelta, minLevel: 1);
                int defLvl = Simulation.BoostLevelAgainst(best, stand, td.Params.Level, td.Params.LevelClampDelta, minLevel: td.Params.ClashesAtZeroLevel ? 0 : 1);
                int ownAbilityIdx = owner != null && attackerAbility != null ? owner.abilities.IndexOf(attackerAbility) : -1;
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
                        bool protectedDash = !isCombo && (best.IsComboAnchored
                            || (dashAb != null && (dashAb.IsCombo || dashAb.IgnoresStunDuringDash(best, td) || dashAb.DeflectsClashingAttacks(best, td))));
                        if (!protectedDash)
                        {
                            if (!sim.KeepsUnbreakableDash(best, lost: false, -1, opponentIsCombo: isCombo))
                                sim.EndDash(best, DashEnd.Collide);
                            sim.EmitEvent(best.Id, SimEventKind.AttackClash);
                        }
                    }
                    sim.FlushClashOutcomes();
                    clashed = true;
                    return null;
                }
            }

            var seenBest = sim.SeenPosition(owner, best);
            var strikeDir = Simulation.SafeDirection(owner.Position, seenBest, dir, out _);
            var def = sim.ResolveDefense(best, lvl, strikeDir, stand.Position, canParry: false, out _, seenBest,
                blockedDamage: estimateBlockedDamage(best),
                attackerAbility: attackerAbility, attacker: owner, attackLevelClampDelta: clampDelta);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                return null;

            return best;
        }

        bool TryPointBlankContact(Simulation sim, Unit owner, Unit stand, Vector2 dir, int lvl, int clampDelta)
        {
            var best = TryFindPointBlankContact(sim, owner, stand, this, dir,
                HitRadius + ForwardRadius + Simulation.HullRadius, lvl, clampDelta, isCombo: false,
                u => u.IsTargetable && !u.IsProtected && !u.IsComboProtected,
                target => EstimateStandDashHitDamage(sim, owner, stand, null, target),
                out bool clashed);
            if (clashed)
            {
                EmitCue(sim, owner, CueClash, stand.Position, -1);
                return false;
            }
            if (best == null) return false;

            ActivateOnTarget(sim, owner, stand, best);
            return Phase != BrunoRPhase.None;
        }

        void ActivateOnTarget(Simulation sim, Unit owner, Unit stand, Unit target)
        {
            var dir = Simulation.SafeDirection(owner.Position, target.Position, RushDir, out _);
            RushDir = dir;
            if (!owner.MoveTarget.HasValue && owner.Dash == null && owner.Casting == null)
                Simulation.Face(owner, dir, instant: true);
            Simulation.Face(stand, dir, instant: true);

            int lvl = Simulation.BoostCombatLevel(owner, CombatLevel, out int clampDelta);
            // Non-combo interrupt-safety audit: never hold/interrupt combos, stun-immune skills, Reaction Charm, or knockback-blocked targets.
            if (!CanHoldRushTarget(sim, owner, target, lvl, clampDelta))
            {
                if (sim.IsAuthority)
                {
                    float glanceDmg = owner.Agility * (EffectiveBarrageHitDamageMultiplier(owner) * 2f);
                    float dealtGlance = glanceDmg > 0f ? sim.ApplyMagicalDamage(owner, target, glanceDmg, isDirect: true) : 0f;
                    if (target.IsAlive && (glanceDmg <= 0f || !sim.WasHitCountered(owner, target, dealtGlance)))
                        BrunoZipperMarkModifier.ApplyMarks(sim, owner, target, 1);
                }
                EmitCue(sim, owner, CueBarrageHit, target.Position, target.Id);
                Finish(sim, owner);
                var core = BrunoStandCore.Of(stand);
                if (core != null && core.Action == BrunoStandAction.RushDash)
                    core.SetAction(BrunoStandAction.Idle, 0f, default);
                return;
            }

            if (sim.IsAuthority)
            {
                float firstDmg = owner.Agility * EffectiveBarrageHitDamageMultiplier(owner);
                float dealt = firstDmg > 0f ? sim.ApplyMagicalDamage(owner, target, firstDmg, isDirect: true) : 0f;
                if (!target.IsAlive)
                {
                    EmitCue(sim, owner, CueBarrageHit, target.Position, target.Id);
                    Finish(sim, owner);
                    var core = BrunoStandCore.Of(stand);
                    if (core != null && core.Action == BrunoStandAction.RushDash)
                        core.SetAction(BrunoStandAction.Idle, 0f, default);
                    return;
                }
                if (firstDmg > 0f && sim.WasHitCountered(owner, target, dealt))
                {
                    Finish(sim, owner);
                    var core = BrunoStandCore.Of(stand);
                    if (core != null && core.Action == BrunoStandAction.RushDash)
                        core.SetAction(BrunoStandAction.Idle, 0f, default);
                    return;
                }

                BrunoZipperMarkModifier.ApplyMarks(sim, owner, target, 1);

                float holdDur = TotalRushDuration + 0.25f;
                var hold = sim.ApplyModifier<BrunoRushHoldModifier>(target, owner, holdDur, isDirect: true);
                if (hold == null)
                {
                    EmitCue(sim, owner, CueBarrageHit, target.Position, target.Id);
                    Finish(sim, owner);
                    var core = BrunoStandCore.Of(stand);
                    if (core != null && core.Action == BrunoStandAction.RushDash)
                        core.SetAction(BrunoStandAction.Idle, 0f, default);
                    return;
                }
                sim.DisplaceUnit(target, this);
                target.MoveTarget = null;
                target.Knockback = null;
                target.AttackWardId = -1;
                target.AttackSwingRemaining = 0f;
            }
            else
            {
                target.MoveTarget = null;
                target.Knockback = null;
            }

            var initialVictimPos = sim.Nav != null && sim.Nav.IsLoaded ? sim.SettleOnNav(target.Position) : target.Position;
            VictimPos = initialVictimPos;
            target.Position = initialVictimPos;
            VictimId = target.Id;
            Phase = BrunoRPhase.Barrage;
            PhaseElapsed = 0f;
            BarrageHitsDone = 1;

            var standCtrl = BrunoStandController.Of(owner);
            if (standCtrl != null)
            {
                var spot = ComputeStandBarrageSpot(sim, VictimPos, dir);
                stand.Position = spot;
                standCtrl.Returning = false;
                standCtrl.AnchorPosition = spot;
                standCtrl.AnchorFacing = dir;
                standCtrl.AnchorOverrideRemaining = TotalRushDuration + 0.35f;
                standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, TotalRushDuration + 1.5f);
                Simulation.Face(stand, dir, instant: true);
                BrunoStandCore.Of(stand)?.SetAction(BrunoStandAction.RushBarrage, BarrageDuration + 0.25f, VictimPos);
            }

            // Push slightly forward on the opening hit too, advancing Sticky Fingers smoothly behind the victim.
            TryPushVictimForward(sim, owner, target, stand, standCtrl);

            ApplyShields(sim, owner, stand, BarrageDuration + FinisherWindupDuration + 0.20f);

            EmitCue(sim, owner, CueBarrageStart, VictimPos, target.Id);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (Phase == BrunoRPhase.None)
            {
                if (caster != null && caster.Casting == this && caster.IsAlive && sim.IsAuthority)
                    SyncActiveShields(sim, caster);
                return;
            }

            if (caster == null || !caster.IsAlive || Simulation.IsEffectivelyStunned(caster))
            {
                Abort(sim, caster, settleVictim: true);
                return;
            }

            var standCtrl = BrunoStandController.Of(caster);
            var stand = standCtrl?.GetActiveStand(sim);
            bool standBroken = stand == null || !stand.IsAlive
                || Simulation.IsEffectivelyStunned(stand)
                || stand.Knockback != null;
            if (standBroken)
            {
                Abort(sim, caster, settleVictim: true);
                return;
            }

            if (sim.IsAuthority)
                SyncActiveShields(sim, caster);

            PhaseElapsed += dt;

            if (Phase == BrunoRPhase.Dashing)
            {
                if (!caster.MoveTarget.HasValue && caster.Dash == null && caster.Casting == null)
                    Simulation.Face(caster, RushDir, instant: true);
                standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, 1.5f);

                if (stand.Dash == null)
                {
                    Finish(sim, caster);
                    var core = BrunoStandCore.Of(stand);
                    if (core != null && core.Action == BrunoStandAction.RushDash)
                        core.SetAction(BrunoStandAction.Idle, 0f, default);
                }
                return;
            }

            var victim = VictimId >= 0 ? sim.GetUnit(VictimId) : null;
            bool victimValid = victim != null && victim.IsAlive
                && !victim.IsProtected && !victim.IsComboProtected && !victim.IsAnchored
                && (!sim.IsAuthority || BrunoRushHoldModifier.Of(victim, caster) != null);

            if (!victimValid)
            {
                Abort(sim, caster, settleVictim: true);
                return;
            }

            // Allow full forward push travel beyond Stand leash while still aborting if Bruno was displaced far away.
            float maxLeash = standCtrl.LeashRange + BarragePushPerHit * Math.Max(1, BarrageHitCount) + 260f;
            if (Vector2.DistanceSquared(caster.Position, VictimPos) > maxLeash * maxLeash)
            {
                Abort(sim, caster, settleVictim: true);
                return;
            }

            // Smoothly slide victim toward each punch's pushed target position for crisp forward momentum.
            var toTarget = VictimPos - victim.Position;
            float hitStepSec = Math.Max(0.03f, (BarrageDuration / Math.Max(2, BarrageHitCount)) * 0.80f);
            float slideStep = Math.Max(380f, BarragePushPerHit / hitStepSec) * dt;
            if (toTarget.LengthSquared() <= slideStep * slideStep)
                victim.Position = VictimPos;
            else
                victim.Position += Vector2.Normalize(toTarget) * slideStep;
            victim.MoveTarget = null;
            victim.Knockback = null;
            if (!caster.MoveTarget.HasValue && caster.Dash == null && caster.Casting == null)
                Simulation.Face(caster, RushDir, instant: true);

            if (Phase == BrunoRPhase.Barrage)
            {
                StepBarrage(sim, caster, victim, stand, standCtrl);
                return;
            }

            if (Phase == BrunoRPhase.FinisherWindup)
            {
                KeepStandAnchored(sim, stand, standCtrl, BrunoStandAction.RushFinisher);
                if (PhaseElapsed >= FinisherWindupDuration)
                    ExecuteFinisher(sim, caster, victim, stand, standCtrl);
            }
        }

        void StepBarrage(Simulation sim, Unit caster, Unit victim, Unit stand, BrunoStandController standCtrl)
        {
            KeepStandAnchored(sim, stand, standCtrl, BrunoStandAction.RushBarrage);

            int totalHits = Math.Max(2, BarrageHitCount);
            while (BarrageHitsDone < totalHits)
            {
                float hitTime = (BarrageHitsDone / (float)totalHits) * BarrageDuration;
                if (PhaseElapsed < hitTime) break;
                BarrageHitsDone++;

                float hitMult = EffectiveBarrageHitDamageMultiplier(caster);
                if (sim.IsAuthority && victim.IsAlive && hitMult > 0f)
                    sim.ApplyMagicalDamage(caster, victim, caster.Agility * hitMult, isDirect: true);

                if (sim.IsAuthority && victim.IsAlive && (BarrageHitsDone == 4 || BarrageHitsDone == 7 || BarrageHitsDone == 10))
                    BrunoZipperMarkModifier.ApplyMarks(sim, caster, victim, 1);

                if (!victim.IsAlive)
                {
                    EmitCue(sim, caster, CueBarrageHit, VictimPos, victim.Id);
                    Abort(sim, caster, settleVictim: false);
                    return;
                }

                TryPushVictimForward(sim, caster, victim, stand, standCtrl);
                EmitCue(sim, caster, CueBarrageHit, VictimPos, victim.Id);
            }

            if (PhaseElapsed >= BarrageDuration)
            {
                Phase = BrunoRPhase.FinisherWindup;
                PhaseElapsed = 0f;

                standCtrl.AnchorOverrideRemaining = Math.Max(standCtrl.AnchorOverrideRemaining, FinisherWindupDuration + 0.42f);
                standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, FinisherWindupDuration + 1.2f);
                BrunoStandCore.Of(stand)?.SetAction(BrunoStandAction.RushFinisher, FinisherWindupDuration + 0.42f, VictimPos);

                EmitCue(sim, caster, CueFinisherWindup, VictimPos, victim.Id);
            }
        }

        void TryPushVictimForward(Simulation sim, Unit caster, Unit victim, Unit stand, BrunoStandController standCtrl)
        {
            if (BarragePushPerHit <= 0.5f || sim == null || victim == null || !victim.IsAlive) return;
            if (victim.IsComboProtected || victim.IsComboAnchored || victim.IsAnchored || Simulation.IgnoresActiveStun(victim))
                return;

            var from = VictimPos;
            var desired = from + RushDir * BarragePushPerHit;
            Vector2 nextPos;
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                nextPos = sim.Nav.TraceDashSegment(from, desired, out var safe) ? desired : safe;
                nextPos = sim.SettleOnNav(nextPos);
            }
            else
            {
                nextPos = desired;
            }

            // Only advance VictimPos and Sticky Fingers if the forward push actually succeeded (not pinned against a wall).
            if (Vector2.DistanceSquared(from, nextPos) <= 1f)
                return;

            VictimPos = nextPos;
            if (standCtrl != null && stand != null && !Simulation.IsEffectivelyStunned(stand))
            {
                standCtrl.Returning = false;
                standCtrl.AnchorPosition = ComputeStandBarrageSpot(sim, VictimPos, RushDir);
                standCtrl.AnchorFacing = RushDir;
                standCtrl.AnchorOverrideRemaining = Math.Max(standCtrl.AnchorOverrideRemaining, 0.35f);
            }
        }

        void ExecuteFinisher(Simulation sim, Unit caster, Unit victim, Unit stand, BrunoStandController standCtrl)
        {
            RemoveHoldModifier(victim, caster);
            int vid = victim.Id;
            var hitPos = VictimPos;
            var launchDir = RushDir;

            // Release our own knockback block BEFORE applying the knockup!
            Finish(sim, caster);

            if (sim.IsAuthority && victim.IsAlive)
            {
                var settled = sim.Nav != null && sim.Nav.IsLoaded
                    ? sim.FindClearSpace(victim, sim.SettleOnNav(hitPos))
                    : sim.FindClearSpace(victim, hitPos);
                victim.Position = settled;
                victim.MoveTarget = null;
                victim.Knockback = null;

                float finDmg = caster.Agility * EffectiveFinisherDamageMultiplier(caster);
                float dealt = finDmg > 0f ? sim.ApplyMagicalDamage(caster, victim, finDmg, isDirect: true) : 0f;

                if (victim.IsAlive && (finDmg <= 0f || !sim.WasHitCountered(caster, victim, dealt)))
                {
                    BrunoZipperMarkModifier.ApplyMarks(sim, caster, victim, 1);
                    if (!sim.IsKnockbackBlocked(victim, caster) && !victim.IsComboProtected && !victim.IsComboAnchored)
                    {
                        sim.ApplyKnockback(victim, caster, launchDir,
                            KnockupDistance, KnockupDuration,
                            height: KnockupHeight, isDirect: true, source: this);
                    }
                    if (KnockupRootDuration > 0f && !victim.IsComboProtected && !victim.IsComboAnchored
                        && !Simulation.IgnoresActiveStun(victim) && !ReactionCharmModifier.IsStunGuarded(victim))
                        sim.ApplyModifier<RootModifier>(victim, caster, KnockupRootDuration, isDirect: true);
                }
            }

            if (stand != null && standCtrl != null && !Simulation.IsEffectivelyStunned(stand))
            {
                // Keep Sticky Fingers anchored near the launched target through the knockup window so Bruno T can immediately follow up.
                float grace = KnockupDuration + 0.25f;
                standCtrl.LeashGraceRemaining = Math.Max(standCtrl.LeashGraceRemaining, grace);
                standCtrl.AnchorOverrideRemaining = Math.Max(standCtrl.AnchorOverrideRemaining, Math.Min(0.70f, KnockupDuration));
                standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, Math.Max(1.8f, grace + 0.5f));
            }

            EmitCue(sim, caster, CueFinisherImpact, hitPos, vid);
        }

        void KeepStandAnchored(Simulation sim, Unit stand, BrunoStandController standCtrl, BrunoStandAction action)
        {
            if (standCtrl == null || stand == null || Simulation.IsEffectivelyStunned(stand)) return;
            standCtrl.Returning = false;
            standCtrl.AnchorPosition = ComputeStandBarrageSpot(sim, VictimPos, RushDir);
            standCtrl.AnchorFacing = RushDir;
            standCtrl.AnchorOverrideRemaining = Math.Max(standCtrl.AnchorOverrideRemaining, 0.22f);
            standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, 1.4f);
            Simulation.Face(stand, RushDir, instant: true);
            var core = BrunoStandCore.Of(stand);
            if (core != null && core.Action != action)
                core.SetAction(action, 0.45f, VictimPos);
        }

        static Vector2 ComputeDashStartSpot(Simulation sim, Unit caster, BrunoStandController ctrl, Vector2 dir)
        {
            var desired = caster.Position + dir * StandDashStartOffset;
            desired = ctrl.ClampToLeash(caster, desired);
            if (sim.Nav != null && sim.Nav.IsLoaded)
                desired = sim.ClampBlink(caster.Position, desired);
            return desired;
        }

        Vector2 ComputeStandBarrageSpot(Simulation sim, Vector2 victimPos, Vector2 dir)
        {
            var desired = victimPos - dir * StandOffsetFromVictim;
            if (sim.Nav != null && sim.Nav.IsLoaded)
                desired = sim.ClampBlink(victimPos, desired);
            return desired;
        }

        static bool CanHoldRushTarget(Simulation sim, Unit caster, Unit target, int combatLevel, int clampDelta = 0) =>
            target != null && target.IsTargetable
            && target.Kind != UnitKind.Ward && target.Kind != UnitKind.Summon
            && Simulation.CanGrabEnemy(sim, caster, target, combatLevel, clampDelta);

        void Abort(Simulation sim, Unit caster, bool settleVictim)
        {
            var prevPhase = Phase;
            int vid = VictimId;
            Finish(sim, caster);

            if (caster != null && sim != null)
            {
                var standCtrl = BrunoStandController.Of(caster);
                if (standCtrl != null)
                {
                    var stand = standCtrl.GetActiveStand(sim);
                    if (stand != null)
                    {
                        if (prevPhase == BrunoRPhase.Dashing && stand.Dash != null)
                            sim.EndDash(stand, DashEnd.Interrupted);
                        var core = BrunoStandCore.Of(stand);
                        if (core != null && (core.Action == BrunoStandAction.RushDash
                            || core.Action == BrunoStandAction.RushBarrage
                            || core.Action == BrunoStandAction.RushFinisher))
                            core.SetAction(BrunoStandAction.Idle, 0f, default);
                    }
                    if (prevPhase != BrunoRPhase.None)
                        standCtrl.AnchorOverrideRemaining = 0f;
                }
            }

            if (vid >= 0 && sim != null)
            {
                var victim = sim.GetUnit(vid);
                if (victim != null)
                {
                    RemoveHoldModifier(victim, caster);
                    if (settleVictim && sim.IsAuthority && victim.IsAlive)
                    {
                        var settled = sim.Nav != null && sim.Nav.IsLoaded
                            ? sim.FindClearSpace(victim, sim.SettleOnNav(victim.Position))
                            : sim.FindClearSpace(victim, victim.Position);
                        victim.Position = settled;
                    }
                }
            }
        }

        void ApplyShields(Simulation sim, Unit caster, Unit stand, float duration)
        {
            if (sim == null || !sim.IsAuthority || caster == null || !caster.IsAlive || !(duration > 0f)) return;
            int shieldLvl = EffectiveShieldLevel(caster);
            if (shieldLvl <= 0) return;
            sim.ApplyDefense(caster, caster, shieldLvl, duration, 360f, ParryKind.None, source: this);
            if (stand != null && stand.IsAlive && !Simulation.IsEffectivelyStunned(stand)
                && BrunoStandCore.Of(stand) is BrunoStandCore standCore)
                sim.ApplyDefense(stand, caster, shieldLvl, duration, 360f, ParryKind.None, source: standCore);
        }

        void SyncActiveShields(Simulation sim, Unit caster)
        {
            if (sim == null || !sim.IsAuthority || caster == null) return;
            int shieldLvl = EffectiveShieldLevel(caster);
            sim.SyncAbilityDefense(caster, this, shieldLvl, 360f);
            var stand = BrunoStandController.Of(caster)?.GetActiveStand(sim);
            if (stand != null && BrunoStandCore.Of(stand) is BrunoStandCore standCore)
                sim.SyncAbilityDefense(stand, standCore, shieldLvl, 360f);
        }

        void ClearShields(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null) return;
            sim.RemoveDefense(caster, this);
            if (!BrunoStandBarrier.IsHolding(caster))
            {
                var stand = BrunoStandController.Of(caster)?.GetActiveStand(sim);
                if (stand != null && BrunoStandCore.Of(stand) is BrunoStandCore standCore)
                    sim.RemoveDefense(stand, standCore);
            }
        }

        void Finish(Simulation sim, Unit caster)
        {
            ClearShields(sim, caster);
            Phase = BrunoRPhase.None;
            VictimId = -1;
            PhaseElapsed = 0f;
            BarrageHitsDone = 0;
        }

        static void RemoveHoldModifier(Unit victim, Unit caster)
        {
            if (victim == null) return;
            for (int i = victim.modifiers.Count - 1; i >= 0; i--)
                if (victim.modifiers[i] is BrunoRushHoldModifier m && (caster == null || m.Caster == caster))
                    victim.modifiers.RemoveAt(i);
        }

        void EmitCue(Simulation sim, Unit caster, int cue, Vector2 pos, int victimId) =>
            base.EmitCue(sim, caster, (cue << 12) | (Math.Max(0, victimId) & 0xFFF), position: pos);

        public static void UnpackCue(int secondaryId, out int cue, out int victimId)
        {
            cue = (secondaryId >> 12) & 0x1F;
            victimId = secondaryId & 0xFFF;
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (Phase != BrunoRPhase.None) Abort(sim, caster, settleVictim: true);
            else ClearShields(sim, caster);
        }

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (Phase == BrunoRPhase.None || source == this) return;
            var stand = BrunoStandController.Of(owner)?.GetActiveStand(sim);
            bool displacedStand = stand != null && displaced == stand && source != BrunoStandCore.Of(stand);
            bool displacedOwnerExternally = displaced == owner && !(source is BrunoE) && !(source is BrunoW) && !(source is BrunoD);
            if (displacedOwnerExternally || displacedStand || (displaced != null && displaced.Id == VictimId))
                Abort(sim, owner, settleVictim: true);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => Abort(sim, caster, settleVictim: true);
        internal override void CancelActive(Simulation sim, Unit caster) => Abort(sim, caster, settleVictim: true);

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            if (Phase != BrunoRPhase.None)
                Abort(sim, caster, settleVictim: false);
            else
                ClearShields(sim, caster);
            CooldownRemaining = 0f;
        }

        internal override bool HasSnapshotState =>
            Phase != BrunoRPhase.None || VictimId >= 0;

        internal override void ResetSnapshotState()
        {
            Phase = BrunoRPhase.None;
            VictimId = -1;
            PhaseElapsed = 0f;
            BarrageHitsDone = 0;
            RushDir = Vector2.UnitX;
            VictimPos = default;
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Phase);
            w.Write(VictimId);
            if (Phase != BrunoRPhase.None)
            {
                w.Write(PhaseElapsed);
                w.Write((byte)BarrageHitsDone);
                w.Write(RushDir.X);
                w.Write(RushDir.Y);
                w.Write(VictimPos.X);
                w.Write(VictimPos.Y);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte phase = r.ReadByte();
            int vid = r.ReadInt32();
            if (phase > (byte)BrunoRPhase.FinisherWindup || vid < -1 || vid >= sim.Units.Count)
                throw new InvalidDataException("Bad BrunoR state.");

            float elapsed = 0f;
            int hits = 0;
            Vector2 dir = Vector2.UnitX, vpos = default;
            if (phase != (byte)BrunoRPhase.None)
            {
                elapsed = r.ReadSingle();
                hits = r.ReadByte();
                dir = new Vector2(r.ReadSingle(), r.ReadSingle());
                vpos = new Vector2(r.ReadSingle(), r.ReadSingle());
                if (!(elapsed >= 0f && elapsed <= 15f)
                    || hits > 64
                    || !Simulation.IsFinite(dir)
                    || !Simulation.IsFinite(vpos))
                    throw new InvalidDataException("Bad BrunoR active state.");
                dir = Simulation.SafeForwardOr(dir, Vector2.UnitX);
            }

            Phase = (BrunoRPhase)phase;
            VictimId = vid;
            PhaseElapsed = elapsed;
            BarrageHitsDone = hits;
            if (phase != (byte)BrunoRPhase.None)
            {
                RushDir = dir;
                VictimPos = vpos;
            }
        }
    }
}
