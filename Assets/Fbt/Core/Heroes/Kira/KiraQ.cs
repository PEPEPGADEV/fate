using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Yoshikage Kira Q (kira_q — First Bomb: Transmutation Touch):
    /// Kira stays in full movement control while commanding Killer Queen (<see cref="Loadouts.KiraStand"/>)
    /// to execute a fast LVL 1 Stand lunge forward. Killer Queen plants <see cref="KiraContactBombModifier"/>
    /// on the first touched enemy (up to <see cref="MaxStacksFromQ"/> = 2), kicks hovering Stray Cat air bubbles
    /// forward (or into Vacuum Shots with <see cref="KiraTalents.StrayCatVacuum"/>), stealthily arms the nearest
    /// intact street prop on miss, or plants a live <see cref="KiraAllyBombModifier"/> on an allied Hero / Master
    /// when targeted with <see cref="KiraTalents.AlreadyTouched"/>.
    /// </summary>
    public sealed class KiraQ : Ability, IKiraStandDashOwner
    {
        public const string Name = "kira_q";
        public const int MaxStacksFromQ = 3;
        public const float StandSpawnOffset = 65f;
        public const float StandHoldDuration = 0.42f;
        public const float BubbleKickDetectRadius = 110f;
        public const float BubbleKickRadius = BubbleKickDetectRadius;
        public const float PropCursorSnapRadius = 75f;

        public int CombatLevel { get; set; } = 1;
        public float DashDistance { get; set; } = 380f;
        public float DashSpeed { get; set; } = 2250f;
        public float HitRadius { get; set; } = 88f;
        public float PropMineRadius { get; set; } = 175f;
        public float DamageMultiplier { get; set; } = 1.05f;
        public float ContactDuration { get; set; } = 8.5f;
        public int MaxContactStacks { get; set; } = MaxStacksFromQ;
        public float PropMineDuration { get; set; } = 22.0f;
        public float PropRevealRadius { get; set; } = 250f;
        public float BubbleKickSpeed { get; set; } = 1550f;
        public float BubbleKickDistance { get; set; } = 950f;

        bool activeStandDash;
        bool touchedEnemy;
        bool kickedBubble;
        int targetedPropId = -1;
        Vector2 lungeDir = Vector2.UnitX;

        public bool IsStandLunging => activeStandDash;

        public static KiraQ Of(Unit owner) => owner?.FindAbility<KiraQ>();

        public static KiraQ FromData()
        {
            var q = new KiraQ
            {
                CombatLevel = 1,
                CastTime = 0.14f,
                Cooldown = 6.0f,
            };
            if (HeroData.HasAbility(Name))
            {
                var kv = HeroData.Ability(Name);
                var v = Kv1.Block(kv, "AbilityValues");
                q.CombatLevel = Math.Clamp((int)Kv1.Float(kv, "CombatLevel", 1f), 0, 5);
                q.CastTime = Math.Max(0f, Kv1.Float(v, "custom_cast_time", 0.14f));
                q.Cooldown = Math.Max(0.25f, Kv1.Float(v, "custom_cooldown", 6.0f));
                q.DashDistance = Math.Max(60f, Kv1.Float(v, "dash_distance", 380f));
                q.DashSpeed = Math.Max(2250f, Kv1.Float(v, "dash_speed", 2250f));
                q.HitRadius = Math.Max(24f, Kv1.Float(v, "hit_radius", 88f));
                q.PropMineRadius = Math.Max(40f, Kv1.Float(v, "prop_mine_radius", 175f));
                q.DamageMultiplier = Kv1.Float(v, "damage_multiplier", 1.05f);
                q.ContactDuration = Math.Max(0.5f, Kv1.Float(v, "contact_duration", 8.5f));
                q.MaxContactStacks = Math.Clamp((int)Kv1.Float(v, "max_contact_stacks", MaxStacksFromQ), 1, KiraContactBombModifier.MaxStacks);
                q.PropMineDuration = Math.Max(1f, Kv1.Float(v, "prop_mine_duration", 22.0f));
                q.PropRevealRadius = Math.Max(50f, Kv1.Float(v, "prop_reveal_radius", 250f));
                q.BubbleKickSpeed = Math.Max(300f, Kv1.Float(v, "bubble_kick_speed", 1550f));
                q.BubbleKickDistance = Math.Max(200f, Kv1.Float(v, "bubble_kick_distance", 950f));
            }
            return q;
        }

        public float EffectiveDashDistance(Unit caster) =>
            DashDistance + (caster != null && caster.HasTalent(KiraTalents.Demolitionist) ? KiraTalents.DemolitionistBonusQRange : 0f);

        public float EffectiveDamageMultiplier(Unit caster) =>
            DamageMultiplier + (caster != null && caster.HasTalent(KiraTalents.Demolitionist) ? KiraTalents.DemolitionistBonusQIntScale : 0f);

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostWeakCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.DelayedCut;
        public override float RangeHint => DashDistance;
        public override float RangeHintFor(Unit caster) => EffectiveDashDistance(caster);
        public override bool AimOnHudClick => true;
        public override bool AllowsOptionalUnitTarget(Unit caster) => caster != null && caster.HasTalent(KiraTalents.AlreadyTouched);
        public override bool AllowsPointTarget(Unit caster) => true;
        public override bool PrefersAllyTarget(Unit caster) => caster != null && caster.HasTalent(KiraTalents.AlreadyTouched);
        public override float UnitCastRangeFor(Unit caster) =>
            caster != null && caster.HasTalent(KiraTalents.AlreadyTouched)
                ? EffectiveDashDistance(caster) + StandSpawnOffset + 80f
                : 0f;
        internal override bool AllowsMovementDuringCast => true;
        internal override bool PreservesMoveOnCast => true;
        public override bool SuppressesDefaultCastClip(Unit caster) => caster != null && caster.MoveTarget.HasValue;

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target)
        {
            if (target.Unit == null) return true;
            return IsValidAllyBombCarrier(caster, target.Unit);
        }

        static bool IsValidAllyBombCarrier(Unit caster, Unit candidate) =>
            caster != null
            && caster.HasTalent(KiraTalents.AlreadyTouched)
            && candidate != null
            && candidate != caster
            && candidate.IsAlive
            && caster.IsAlly(candidate)
            && !candidate.SharesOwnerHealth
            && (candidate.Kind == UnitKind.Hero
                || (candidate.Kind == UnitKind.Master && candidate.OwnerUnitId == caster.Id && candidate.IsTargetable));

        static bool IsStandBlocked(Simulation sim, Unit caster)
        {
            if (caster == null) return true;
            if (KiraCombo.Of(caster)?.LocksStand == true) return true;
            var ctrl = KiraStandController.Of(caster);
            var evalSim = sim ?? caster.ownerSim;
            return ctrl != null && evalSim != null && ctrl.IsStandStunned(evalSim);
        }

        public override bool IsLocked(Simulation sim, Unit caster) =>
            IsStandBlocked(sim, caster);

        public override bool IsReadyFor(Unit caster) =>
            IsReady && !IsStandBlocked(caster?.ownerSim, caster);

        public override bool IsReadyFor(Simulation sim, Unit caster) =>
            IsReady && !IsStandBlocked(sim, caster);

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            !IsStandBlocked(sim, caster);

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target) =>
            caster != null && caster.IsAlive && !IsStandBlocked(sim, caster);

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            if (caster == null) return;
            if (!caster.MoveTarget.HasValue && caster.Dash == null
                && Simulation.TryDirection(caster.Position, caster.CastTarget.Point, out var dir, out _))
            {
                Simulation.Face(caster, dir, instant: true);
            }
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (sim == null || caster == null || !caster.IsAlive || IsStandBlocked(sim, caster))
                return;

            var ctrl = KiraStandController.Of(caster);
            if (ctrl == null) return;

            var fallbackFwd = Simulation.SafeForward(caster);
            var dir = Simulation.SafeDirection(caster.Position, target.Point, fallbackFwd, out double aimDist);
            if (aimDist < 1.0)
                dir = fallbackFwd;
            dir = Simulation.SafeForwardOr(dir, Vector2.UnitX);

            if (!caster.MoveTarget.HasValue && caster.Dash == null)
                Simulation.Face(caster, dir, instant: true);

            // Clean up any overlapping Stand lunge (e.g. under Wtf rapid-fire mode) before launching a new one.
            var prevStand = ctrl.GetActiveStand(sim);
            if (activeStandDash && prevStand?.Dash != null)
            {
                activeStandDash = false;
                sim.EndDash(prevStand, DashEnd.Interrupted);
            }

            float maxFromStart = Math.Max(60f, ctrl.EffectiveLeashRange(caster) - StandSpawnOffset - 6f);
            float effectiveLungeDist = Math.Min(EffectiveDashDistance(caster), maxFromStart);

            // Red 13 (AlreadyTouched): clicking an allied Hero or Kira's own Master plants a live First Bomb on them (zero ally damage).
            if (caster.HasTalent(KiraTalents.AlreadyTouched))
            {
                var allyTarget = ResolveTargetedAllyCarrier(sim, caster, target, StandSpawnOffset + effectiveLungeDist + 80f);
                if (allyTarget != null)
                {
                    PlantAllyLiveBomb(sim, caster, ctrl, allyTarget);
                    return;
                }
            }

            // Targeted Prop Touch: if the player clicked directly on an intact unmined street prop (car, bench, bin, etc.)
            // with no visible enemy hero at the cursor, lunge straight to that prop's near edge and stop cleanly on it
            // instead of overshooting 380u past the prop.
            bool hasTargetedProp = TryFindTargetedIntactProp(
                sim, caster, ctrl, target.Point, effectiveLungeDist,
                out int foundPropId, out var foundPropPos, out float foundPropExtent);

            float desiredSpawnOffset = StandSpawnOffset;
            float stopDistFromOwner = StandSpawnOffset + effectiveLungeDist;
            if (hasTargetedProp)
            {
                dir = Simulation.SafeDirection(caster.Position, foundPropPos, dir, out double ownerToPropDist);
                stopDistFromOwner = Math.Max(0f, (float)ownerToPropDist - (foundPropExtent + 22f));
                desiredSpawnOffset = Math.Min(StandSpawnOffset, Math.Max(18f, stopDistFromOwner));
                if (!caster.MoveTarget.HasValue && caster.Dash == null)
                    Simulation.Face(caster, dir, instant: true);
            }

            var desiredStart = ctrl.ClampToLeash(caster, caster.Position + dir * desiredSpawnOffset);
            if (sim.Nav != null && sim.Nav.IsLoaded)
                desiredStart = sim.ClampBlink(caster.Position, desiredStart);

            var stand = ctrl.CommandStand(
                sim,
                caster,
                desiredStart,
                dir,
                KiraStandAction.TouchStrike,
                holdDuration: StandHoldDuration,
                respectLeash: true);
            if (stand == null || Simulation.IsEffectivelyStunned(stand))
                return;

            var standCore = KiraStandCore.Of(stand);
            if (standCore == null) return;

            // Snap Killer Queen cleanly onto the launch spot beside Kira so lunges always project straight forward from Kira.
            if (Vector2.DistanceSquared(stand.Position, desiredStart) > 64f * 64f)
                stand.LastTeleportTick = sim.Tick;
            stand.Position = desiredStart;
            for (int h = 0; h < stand.history.Length; h++) stand.history[h] = desiredStart;
            stand.Knockback = null;
            stand.MoveTarget = null;
            Simulation.Face(stand, dir, instant: true);

            var standTarget = hasTargetedProp
                ? ctrl.ClampToLeash(caster, caster.Position + dir * Math.Min(stopDistFromOwner, StandSpawnOffset + effectiveLungeDist))
                : ctrl.ClampToLeash(caster, desiredStart + dir * effectiveLungeDist);
            float travelDist = Vector2.Distance(desiredStart, standTarget);
            float dashSpeed = Math.Max(200f, DashSpeed);
            float dashDur = hasTargetedProp
                ? Math.Max(0.06f, travelDist / dashSpeed)
                : Math.Max(0.10f, effectiveLungeDist / dashSpeed);

            ctrl.Returning = false;
            ctrl.AnchorPosition = standTarget;
            ctrl.AnchorFacing = dir;
            ctrl.AnchorOverrideRemaining = Math.Max(StandHoldDuration, dashDur + 0.22f);
            ctrl.ActiveRemaining = Math.Max(ctrl.ActiveRemaining, dashDur + 1.8f);
            standCore.SetAction(KiraStandAction.TouchStrike, Math.Max(StandHoldDuration, dashDur + 0.22f), standTarget);

            activeStandDash = true;
            touchedEnemy = false;
            kickedBubble = false;
            targetedPropId = hasTargetedProp ? foundPropId : -1;
            lungeDir = dir;

            EmitCue(sim, caster, KiraCue.TouchLungeStart, stand.Position);
            TryKickBubbleAlongSegment(sim, caster, caster.Position, stand.Position);

            int effLvl = Simulation.BoostWeakCombatLevel(caster, CombatLevel, out int clampDelta);

            // Already standing right beside the clicked car/prop: touch and arm immediately in place without flying past.
            if (hasTargetedProp && travelDist <= 28f)
            {
                ResolvePointBlankFallback(sim, caster, ctrl, stand, standCore, dir, effLvl, clampDelta);
                return;
            }

            var dp = new DashParams
            {
                Duration = dashDur + 0.08f,
                HitRadius = HitRadius,
                ForwardRadius = -1f,
                CollisionRadius = HitRadius,
                Level = effLvl,
                LevelClampDelta = (sbyte)clampDelta,
                StopOnHit = false,
                KeepFacing = true,
                TerrainMode = DashTerrainMode.Stop,
            };

            sim.StartDash(stand, standCore, standTarget, dashSpeed, dp);

            // Point-blank fallback: if Killer Queen could not start a dash (e.g. flush against a wall or already at target),
            // immediately resolve point-blank enemy touch / bubble kick / prop arm around stand.Position so Q never fizzles!
            if (stand.Dash == null)
            {
                ResolvePointBlankFallback(sim, caster, ctrl, stand, standCore, dir, effLvl, clampDelta);
            }
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!activeStandDash) return;
            var stand = KiraStandController.Of(caster)?.GetActiveStand(sim);
            if (stand == null || stand.Dash == null)
                ResetLungeState();
        }

        // ── IKiraStandDashOwner ─────────────────────────────────────────────

        public bool OwnsActiveStandDash(Unit owner, Unit stand) =>
            activeStandDash && stand != null;

        public float EstimateStandDashDamage(Simulation sim, Unit owner, Unit stand, DashState dash, Unit target) =>
            sim != null && owner != null && target != null
                ? sim.EstimateHitDamage(owner, target, EffectiveDamageMultiplier(owner) * owner.Intelligence, magical: true)
                : 0f;

        public void OnStandDashStep(Simulation sim, Unit owner, Unit stand, DashState dash, Vector2 fromPos, Vector2 toPos)
        {
            if (!activeStandDash || sim == null || owner == null) return;
            TryKickBubbleAlongSegment(sim, owner, fromPos, toPos);
        }

        public void OnStandDashHit(Simulation sim, Unit owner, Unit stand, Unit target)
        {
            if (!activeStandDash || touchedEnemy || sim == null || owner == null || !owner.IsAlive || stand == null || target == null || !target.IsAlive)
                return;
            if (target == owner || target == stand)
                return;
            if (stand.Dash?.Parried == true && sim.AreAllies(owner, target))
                return;
            if (!sim.CanHitEnemy(owner, target, isDirect: true))
                return;

            int effLvl = stand.Dash != null
                ? stand.Dash.Params.Level
                : Simulation.BoostWeakCombatLevel(owner, CombatLevel, out _);
            int clampDelta = stand.Dash != null ? stand.Dash.Params.LevelClampDelta : 0;

            // If invoked outside SimulationDash.ResolveDashHits, explicitly check DefenseModifier first.
            if (stand.Dash == null)
            {
                var seen = sim.SeenPosition(owner, target);
                var strikeDir = Simulation.SafeDirection(stand.Position, seen, lungeDir, out _);
                var def = sim.ResolveDefense(
                    target,
                    effLvl,
                    strikeDir,
                    stand.Position,
                    canParry: false,
                    out _,
                    seen,
                    blockedDamage: EstimateStandDashDamage(sim, owner, stand, null, target),
                    attackerAbility: this,
                    attacker: owner,
                    attackLevelClampDelta: clampDelta);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                    return;
            }

            ApplyTouchOnTarget(sim, owner, stand, target, effLvl);

            if (stand.Dash != null)
                sim.EndDash(stand, DashEnd.Hit);
        }

        public void OnStandDashFinish(Simulation sim, Unit owner, Unit stand, DashState dash, DashEnd reason)
        {
            if (!activeStandDash) return;

            if (sim != null && owner != null && owner.IsAlive && stand != null)
            {
                var endPos = stand.Position;
                if (reason != DashEnd.Stunned && reason != DashEnd.Interrupted)
                    TryKickBubbleAlongSegment(sim, owner, dash != null ? dash.From : endPos, endPos);

                bool blockedOrInterrupted = reason == DashEnd.Stunned
                    || reason == DashEnd.Blocked
                    || reason == DashEnd.Parried
                    || reason == DashEnd.Collide
                    || reason == DashEnd.Interrupted;

                if (!touchedEnemy && !kickedBubble && !blockedOrInterrupted)
                {
                    var fromPos = dash != null ? dash.From : owner.Position;
                    bool armed = (targetedPropId >= 0 && TryArmSpecificProp(sim, owner, targetedPropId, fromPos, endPos))
                        || TryArmNearestIntactProp(sim, owner, fromPos, endPos);
                    if (!armed)
                        EmitCue(sim, owner, KiraCue.TouchWhiff, endPos);
                }

                if (stand.IsAlive && !Simulation.IsEffectivelyStunned(stand) && KiraStandController.Of(owner) is KiraStandController ctrl)
                {
                    var holdSpot = ctrl.ClampToLeash(owner, endPos);
                    ctrl.AnchorPosition = holdSpot;
                    ctrl.AnchorFacing = lungeDir;
                    ctrl.AnchorOverrideRemaining = 0.20f;
                    KiraStandCore.Of(stand)?.SetAction(KiraStandAction.TouchStrike, 0.22f, holdSpot);
                }
            }

            ResetLungeState();
        }

        // ── Shared Touch / Point-Blank / Bubble / Prop Resolution ───────────

        void ResolvePointBlankFallback(
            Simulation sim,
            Unit owner,
            KiraStandController ctrl,
            Unit stand,
            KiraStandCore standCore,
            Vector2 dir,
            int effLvl,
            int clampDelta)
        {
            var standPos = stand.Position;
            bool clashed = false;
            var pointBlankEnemy = FindPointBlankEnemy(sim, owner, stand, dir, effLvl, clampDelta, out clashed);
            if (pointBlankEnemy != null)
            {
                ApplyTouchOnTarget(sim, owner, stand, pointBlankEnemy, effLvl);
            }
            else if (!clashed)
            {
                TryKickBubbleAlongSegment(sim, owner, owner.Position, standPos);
                bool armed = kickedBubble
                    || (targetedPropId >= 0 && TryArmSpecificProp(sim, owner, targetedPropId, owner.Position, standPos))
                    || TryArmNearestIntactProp(sim, owner, owner.Position, standPos);
                if (!armed)
                    EmitCue(sim, owner, KiraCue.TouchWhiff, standPos);
            }

            var holdSpot = ctrl.ClampToLeash(owner, standPos);
            ctrl.AnchorPosition = holdSpot;
            ctrl.AnchorFacing = dir;
            ctrl.AnchorOverrideRemaining = 0.22f;
            standCore.SetAction(KiraStandAction.TouchStrike, 0.24f, holdSpot);
            ResetLungeState();
        }

        Unit FindPointBlankEnemy(
            Simulation sim,
            Unit owner,
            Unit stand,
            Vector2 dir,
            int effLvl,
            int clampDelta,
            out bool clashed)
        {
            clashed = false;
            Unit best = null;
            float bestDistSq = float.PositiveInfinity;

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == null || u == owner || u == stand || !u.IsAlive || !u.IsTargetable || u.IsProtected || u.IsComboProtected)
                    continue;
                if (!sim.CanHitEnemy(owner, u, isDirect: true))
                    continue;

                var seen = sim.SeenPosition(owner, u);
                float reach = HitRadius + u.HullRadius;
                float d2 = Vector2.DistanceSquared(stand.Position, seen);
                if (d2 > reach * reach || d2 >= bestDistSq)
                    continue;

                best = u;
                bestDistSq = d2;
            }

            if (best == null) return null;

            // Respect active enemy attacking dashes (LVL clash parity; never cancel combo/stun-immune/deflecting dashes).
            if (best.Dash is DashState td && (td.Params.Level > 0 || td.Params.ClashesAtZeroLevel)
                && td.PendingEnd == null && !Simulation.IsEffectivelyStunned(best) && !best.IsHiddenFromMap)
            {
                int atkLvl = Simulation.BoostLevelAgainst(stand, best, effLvl, clampDelta, minLevel: 1);
                int defLvl = Simulation.BoostLevelAgainst(best, stand, td.Params.Level, td.Params.LevelClampDelta, minLevel: td.Params.ClashesAtZeroLevel ? 0 : 1);
                if (defLvl >= atkLvl)
                {
                    bool equal = defLvl == atkLvl;
                    sim.EmitEvent(stand.Id, equal ? SimEventKind.AttackClash : SimEventKind.DefensePierced);
                    if (equal && best.Dash == td)
                    {
                        var dashAb = td.AbilityIndex >= 0 && td.AbilityIndex < best.abilities.Count ? best.abilities[td.AbilityIndex] : null;
                        bool protectedDash = best.IsComboAnchored
                            || (dashAb != null && (dashAb.IsCombo || dashAb.IgnoresStunDuringDash(best, td) || dashAb.DeflectsClashingAttacks(best, td)));
                        if (!protectedDash && !sim.KeepsUnbreakableDash(best, lost: false, -1, opponentIsCombo: false))
                        {
                            sim.EndDash(best, DashEnd.Collide);
                            sim.EmitEvent(best.Id, SimEventKind.AttackClash);
                        }
                    }
                    clashed = true;
                    return null;
                }
            }

            var seenBest = sim.SeenPosition(owner, best);
            var strikeDir = Simulation.SafeDirection(stand.Position, seenBest, dir, out _);
            var def = sim.ResolveDefense(
                best,
                effLvl,
                strikeDir,
                stand.Position,
                canParry: false,
                out _,
                seenBest,
                blockedDamage: EstimateStandDashDamage(sim, owner, stand, null, best),
                attackerAbility: this,
                attacker: owner,
                attackLevelClampDelta: clampDelta);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
            {
                clashed = true;
                return null;
            }

            return best;
        }

        void ApplyTouchOnTarget(Simulation sim, Unit owner, Unit stand, Unit target, int hitLevel)
        {
            touchedEnemy = true;

            // If Killer Queen touched an enemy's shared-health Stand, transfer the planted First Bomb onto its owner hero
            // while dealing magic damage through the touched target (which shares health with the owner).
            var bombVictim = target.SharesOwnerHealth && sim.HealthPoolUnit(target) is Unit standOwner && standOwner.IsAlive && sim.CanHitEnemy(owner, standOwner)
                ? standOwner
                : target;

            EmitCue(sim, owner, KiraCue.TouchPlant, target.Position);

            if (!sim.IsAuthority) return;

            int ownerAbilityIdx = owner.abilities.IndexOf(this);
            var ownerCast = sim.CurrentCast(owner, ownerAbilityIdx);
            using (sim.Acting(owner, this))
            {
                var prevHit = sim.PushActiveHit(HitVia.Dash, owner.Id, ownerAbilityIdx, hitLevel, ownerCast);
                try
                {
                    float raw = EffectiveDamageMultiplier(owner) * owner.Intelligence;
                    float dealt = sim.ApplyMagicalDamage(owner, target, raw, isDirect: true);
                    if (sim.WasHitCountered(owner, target, dealt) || sim.WasHitIntercepted(owner, target))
                        return;

                    if (bombVictim.IsAlive && KiraD.Of(owner) is KiraD d)
                    {
                        int stackCap = Math.Clamp(MaxContactStacks, 1, KiraContactBombModifier.MaxStacks);
                        var existing = KiraContactBombModifier.Of(bombVictim, owner);
                        int prevStacks = existing != null ? existing.Stacks : 0;
                        int desiredStacks = Math.Max(prevStacks, Math.Min(stackCap, prevStacks + 1));
                        int deltaStacks = desiredStacks - prevStacks;

                        if (deltaStacks > 0 || existing == null)
                        {
                            d.ApplyContactStacks(sim, owner, bombVictim, Math.Max(1, deltaStacks), ContactDuration);
                            if (KiraContactBombModifier.Of(bombVictim, owner) is KiraContactBombModifier mod && mod.Stacks > desiredStacks)
                                mod.Stacks = desiredStacks;
                        }
                        else
                        {
                            existing.Remaining = Math.Max(existing.Remaining, ContactDuration);
                        }

                        d.ApplyHeatMark(sim, owner, bombVictim, isChainLink: false);
                    }
                }
                finally
                {
                    sim.activeHit = prevHit;
                }
            }
        }

        void TryKickBubbleAlongSegment(Simulation sim, Unit owner, Vector2 fromPos, Vector2 toPos)
        {
            if (kickedBubble) return;
            var d = KiraD.Of(owner);
            if (d == null || d.Mines.Count == 0) return;

            int bestMineId = -1;
            Vector2 bestMinePos = default;
            float bestDist = float.PositiveInfinity;

            for (int i = 0; i < d.Mines.Count; i++)
            {
                var m = d.Mines[i];
                if (m.Kind != KiraMineKind.AirBubble || m.IsLaunchedProjectile) continue;
                float segDist = Simulation.DistanceToSegment(m.Position, fromPos, toPos);
                if (segDist <= BubbleKickRadius && segDist < bestDist)
                {
                    bestDist = segDist;
                    bestMineId = m.Id;
                    bestMinePos = m.Position;
                }
            }

            bool vacuum = owner.HasTalent(KiraTalents.StrayCatVacuum);
            float kickSpd = vacuum ? KiraTalents.VacuumShotSpeed : BubbleKickSpeed;
            float kickDist = vacuum ? KiraTalents.VacuumShotDistance : BubbleKickDistance;
            if (bestMineId >= 0 && d.LaunchHoveringBubble(sim, owner, bestMineId, lungeDir, kickSpd, vacuumMode: vacuum, maxDistance: kickDist))
            {
                kickedBubble = true;
                EmitCue(sim, owner, vacuum ? KiraD.PackDirectionalCue(KiraCue.BubbleVacuumLaunch, lungeDir) : KiraCue.BubbleKicked, bestMinePos);
            }
        }

        Unit ResolveTargetedAllyCarrier(Simulation sim, Unit caster, CastTarget target, float maxReach)
        {
            if (target.Unit != null && IsValidAllyBombCarrier(caster, target.Unit))
            {
                if (Vector2.DistanceSquared(caster.Position, target.Unit.Position) <= maxReach * maxReach)
                    return target.Unit;
                return null;
            }
            if (sim == null || !Simulation.IsFinite(target.Point)) return null;

            // Never hijack a combat lunge aimed directly at a visible enemy hero.
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == null || u == caster || !u.IsAlive || !u.IsTargetable || u.IsProtected || u.IsComboProtected) continue;
                if (!sim.CanHitEnemy(caster, u, isDirect: true) || !sim.IsVisibleTo(u, caster)) continue;
                float enemySnap = HitRadius + u.HullRadius + 24f;
                if (Vector2.DistanceSquared(target.Point, sim.SeenPosition(caster, u)) <= enemySnap * enemySnap)
                    return null;
            }

            Unit best = null;
            float bestAimSq = float.PositiveInfinity;
            float maxReachSq = maxReach * maxReach;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!IsValidAllyBombCarrier(caster, u)) continue;
                if (Vector2.DistanceSquared(caster.Position, u.Position) > maxReachSq) continue;
                float snap = u.HullRadius + 65f;
                float aimSq = Vector2.DistanceSquared(target.Point, u.Position);
                if (aimSq <= snap * snap && aimSq < bestAimSq)
                {
                    bestAimSq = aimSq;
                    best = u;
                }
            }
            return best;
        }

        void PlantAllyLiveBomb(Simulation sim, Unit caster, KiraStandController ctrl, Unit ally)
        {
            var dir = Simulation.SafeDirection(caster.Position, ally.Position, Simulation.SafeForward(caster), out _);
            if (!caster.MoveTarget.HasValue && caster.Dash == null)
                Simulation.Face(caster, dir, instant: true);

            var touchSpot = ctrl.ClampToLeash(caster, ally.Position - dir * Math.Min(48f, ally.HullRadius + 16f));
            if (sim.Nav != null && sim.Nav.IsLoaded)
                touchSpot = sim.ClampBlink(caster.Position, touchSpot);

            ctrl.CommandStand(sim, caster, touchSpot, dir, KiraStandAction.TouchStrike, holdDuration: StandHoldDuration, respectLeash: true);
            if (sim.IsAuthority)
                sim.ApplyModifier<KiraAllyBombModifier>(ally, caster, KiraTalents.AlreadyTouchedAllyBombDuration, isDirect: false);
            EmitCue(sim, caster, KiraCue.AllyBombPlant, ally.Position);
        }

        static float ResolvePropExtent(Simulation sim, int propId, float fallbackRadius)
        {
            if (sim?.Nav != null && propId >= 0 && propId < sim.Nav.PropCount)
                return MathF.Max(fallbackRadius, sim.Nav.Props[propId].SpatialExtent);
            return fallbackRadius;
        }

        bool TryFindTargetedIntactProp(
            Simulation sim,
            Unit owner,
            KiraStandController ctrl,
            Vector2 aimPoint,
            float maxLungeDist,
            out int propId,
            out Vector2 propPos,
            out float propExtent)
        {
            propId = -1;
            propPos = default;
            propExtent = 0f;

            var d = KiraD.Of(owner);
            if (d == null || sim == null || !Simulation.IsFinite(aimPoint)) return false;

            // Never hijack a combat cast aimed directly at a visible enemy hero.
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == null || u == owner || !u.IsAlive || !u.IsTargetable || u.IsProtected || u.IsComboProtected)
                    continue;
                if (!sim.CanHitEnemy(owner, u, isDirect: true) || !sim.IsVisibleTo(u, owner))
                    continue;
                float enemySnap = HitRadius + u.HullRadius + 24f;
                if (Vector2.DistanceSquared(aimPoint, sim.SeenPosition(owner, u)) <= enemySnap * enemySnap)
                    return false;
            }

            float maxReachBase = Math.Min(StandSpawnOffset + maxLungeDist, ctrl.EffectiveLeashRange(owner));
            float bestEdgeDist = float.PositiveInfinity;
            float bestAimDistSq = float.PositiveInfinity;
            int bestId = -1;
            Vector2 bestPos = default;
            float bestExt = 0f;

            void ConsiderProp(int id)
            {
                if (!sim.IsMapPropAvailable(id)) return;
                if (!sim.TryGetMapPropInfo(id, out _, out var pPos, out float pRad, out bool isAirborne) || isAirborne)
                    return;

                float ext = ResolvePropExtent(sim, id, pRad);
                float cursorSnap = ext + PropCursorSnapRadius;
                float aimDistSq = Vector2.DistanceSquared(aimPoint, pPos);
                if (aimDistSq > cursorSnap * cursorSnap)
                    return;

                float edgeDist = MathF.Max(0f, MathF.Sqrt(aimDistSq) - ext);
                if (edgeDist > bestEdgeDist + 1e-3f)
                    return;
                if (MathF.Abs(edgeDist - bestEdgeDist) <= 1e-3f && aimDistSq >= bestAimDistSq)
                    return;

                float maxOwnerDist = maxReachBase + ext + 45f;
                if (Vector2.DistanceSquared(owner.Position, pPos) > maxOwnerDist * maxOwnerDist)
                    return;

                if (IsPropAlreadyMined(d, id))
                    return;

                bestEdgeDist = edgeDist;
                bestAimDistSq = aimDistSq;
                bestId = id;
                bestPos = pPos;
                bestExt = ext;
            }

            if (sim.Nav != null && sim.Nav.PropCount > 0)
            {
                var props = sim.Nav.Props;
                foreach (int idx in sim.Nav.QueryPropsInRadius(aimPoint, PropCursorSnapRadius + 24f))
                    ConsiderProp(props[idx].Id);
            }

            for (int i = 0; i < sim.DynamicProps.Count; i++)
            {
                var dp = sim.DynamicProps[i];
                if (dp != null)
                    ConsiderProp(dp.Id);
            }

            if (bestId < 0) return false;
            propId = bestId;
            propPos = bestPos;
            propExtent = bestExt;
            return true;
        }

        bool TryArmSpecificProp(Simulation sim, Unit owner, int propId, Vector2 fromPos, Vector2 standPos)
        {
            var d = KiraD.Of(owner);
            if (d == null || sim == null || propId < 0 || !sim.IsMapPropAvailable(propId))
                return false;
            if (!sim.TryGetMapPropInfo(propId, out _, out var propPos, out float propRad, out bool isAirborne) || isAirborne)
                return false;

            float ext = ResolvePropExtent(sim, propId, propRad);
            float maxReach = PropMineRadius + ext;
            float maxReachSq = maxReach * maxReach;
            bool inTouchRange = Vector2.DistanceSquared(standPos, propPos) <= maxReachSq
                || Vector2.DistanceSquared(owner.Position, propPos) <= maxReachSq
                || Simulation.DistanceToSegment(propPos, fromPos, standPos) <= maxReach;
            if (!inTouchRange)
            {
                // Adjacent solid props (e.g. a car or vending machine standing right beside the clicked prop)
                // can stop Killer Queen's ground dash slightly short. Allow arming the clicked prop if it is
                // still within Q lunge reach and not behind a sight-blocking building wall.
                var ctrl = KiraStandController.Of(owner);
                float maxFromStart = ctrl != null
                    ? Math.Max(60f, ctrl.EffectiveLeashRange(owner) - StandSpawnOffset - 6f)
                    : EffectiveDashDistance(owner);
                float maxLungeReach = StandSpawnOffset + Math.Min(EffectiveDashDistance(owner), maxFromStart) + ext + 45f;
                bool clearSight = sim.Nav == null || !sim.Nav.IsLoaded || sim.Nav.HasLineOfSight(owner.Position, propPos);
                if (!clearSight || Vector2.DistanceSquared(owner.Position, propPos) > maxLungeReach * maxLungeReach)
                    return false;
            }

            if (IsPropAlreadyMined(d, propId))
                return false;

            if (d.TryAddMine(sim, owner, KiraMineKind.Prop, propPos, PropMineDuration, armDelay: 0f, propId: propId) >= 0)
            {
                EmitCue(sim, owner, KiraCue.PropArmed, propPos);
                return true;
            }
            return false;
        }

        bool TryArmNearestIntactProp(Simulation sim, Unit owner, Vector2 fromPos, Vector2 standPos)
        {
            var d = KiraD.Of(owner);
            if (d == null || sim == null) return false;

            int bestPropId = -1;
            Vector2 bestPropPos = default;
            float bestScore = float.PositiveInfinity;

            void ConsiderProp(int propId)
            {
                if (!sim.IsMapPropAvailable(propId)) return;
                if (!sim.TryGetMapPropInfo(propId, out _, out var propPos, out float propRad, out bool isAirborne) || isAirborne)
                    return;

                float ext = ResolvePropExtent(sim, propId, propRad);
                float maxReach = PropMineRadius + ext;
                float standDist = Vector2.Distance(standPos, propPos);
                float segDist = Simulation.DistanceToSegment(propPos, fromPos, standPos);
                float ownerDist = Vector2.Distance(owner.Position, propPos);
                if (standDist > maxReach && segDist > maxReach && ownerDist > maxReach)
                    return;

                // Prefer props closest to Killer Queen's touch point / lunge path (by edge distance), falling back to props right next to Kira.
                float score;
                if (standDist <= maxReach)
                    score = MathF.Max(0f, standDist - ext);
                else if (segDist <= maxReach)
                    score = maxReach + MathF.Max(0f, segDist - ext);
                else
                    score = maxReach * 2f + MathF.Max(0f, ownerDist - ext);
                if (score >= bestScore) return;
                if (IsPropAlreadyMined(d, propId)) return;

                bestScore = score;
                bestPropId = propId;
                bestPropPos = propPos;
            }

            if (sim.Nav != null && sim.Nav.PropCount > 0)
            {
                var props = sim.Nav.Props;
                float queryRad = PropMineRadius + 64f;
                foreach (int idx in sim.Nav.QueryPropsInRadius(standPos, queryRad))
                    ConsiderProp(props[idx].Id);
                if (Vector2.DistanceSquared(fromPos, standPos) > 96f * 96f)
                {
                    var midPos = (fromPos + standPos) * 0.5f;
                    foreach (int idx in sim.Nav.QueryPropsInRadius(midPos, queryRad))
                        ConsiderProp(props[idx].Id);
                }
                if (Vector2.DistanceSquared(standPos, owner.Position) > 32f * 32f)
                {
                    foreach (int idx in sim.Nav.QueryPropsInRadius(owner.Position, queryRad))
                        ConsiderProp(props[idx].Id);
                }
            }

            for (int i = 0; i < sim.DynamicProps.Count; i++)
            {
                var dp = sim.DynamicProps[i];
                if (dp != null)
                    ConsiderProp(dp.Id);
            }

            if (bestPropId >= 0 && d.TryAddMine(sim, owner, KiraMineKind.Prop, bestPropPos, PropMineDuration, armDelay: 0f, propId: bestPropId) >= 0)
            {
                EmitCue(sim, owner, KiraCue.PropArmed, bestPropPos);
                return true;
            }
            return false;
        }

        static bool IsPropAlreadyMined(KiraD d, int propId)
        {
            for (int i = 0; i < d.Mines.Count; i++)
                if (d.Mines[i].Kind == KiraMineKind.Prop && d.Mines[i].PropId == propId)
                    return true;
            return false;
        }

        void ResetLungeState()
        {
            activeStandDash = false;
            touchedEnemy = false;
            kickedBubble = false;
            targetedPropId = -1;
            lungeDir = Vector2.UnitX;
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (activeStandDash && sim != null && KiraStandController.Of(caster)?.GetActiveStand(sim) is Unit stand && stand.Dash != null)
            {
                activeStandDash = false;
                sim.EndDash(stand, DashEnd.Interrupted);
            }
            ResetLungeState();
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => CancelActive(sim, caster);
        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();

        internal override bool HasSnapshotState =>
            activeStandDash || touchedEnemy || kickedBubble || targetedPropId >= 0 || lungeDir != Vector2.UnitX;

        internal override void WriteState(BinaryWriter w)
        {
            byte flags = 0;
            if (activeStandDash) flags |= 1 << 0;
            if (touchedEnemy) flags |= 1 << 1;
            if (kickedBubble) flags |= 1 << 2;
            if (targetedPropId >= 0) flags |= 1 << 3;
            w.Write(flags);
            w.Write(lungeDir.X);
            w.Write(lungeDir.Y);
            if (targetedPropId >= 0)
                w.Write(targetedPropId);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte flags = r.ReadByte();
            float dx = r.ReadSingle();
            float dy = r.ReadSingle();
            if ((flags & ~0x0F) != 0 || !float.IsFinite(dx) || !float.IsFinite(dy))
                throw new InvalidDataException("Bad KiraQ state.");
            int propId = (flags & (1 << 3)) != 0 ? r.ReadInt32() : -1;
            if ((flags & (1 << 3)) != 0 && propId < 0)
                throw new InvalidDataException("Bad KiraQ prop id.");
            activeStandDash = (flags & (1 << 0)) != 0;
            touchedEnemy = (flags & (1 << 1)) != 0;
            kickedBubble = (flags & (1 << 2)) != 0;
            targetedPropId = propId;
            var rawDir = new Vector2(dx, dy);
            lungeDir = MathF.Abs(rawDir.LengthSquared() - 1f) < 1e-3f
                ? rawDir
                : Simulation.SafeForwardOr(rawDir, Vector2.UnitX);
        }

        internal override void ResetSnapshotState() => ResetLungeState();
    }
}
