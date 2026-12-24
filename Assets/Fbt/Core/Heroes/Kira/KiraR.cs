using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum KiraRPhase : byte
    {
        None = 0,
        RushDash = 1,
        Barrage = 2,
        Finisher = 3,
    }

    /// <summary>
    /// Yoshikage Kira R — Killer Queen Stand Rush &amp; Explosive Palm Finisher:
    /// Killer Queen surges forward up to 440 u at 1950 u/s in a LVL 2 Stand rush (granting Kira a LVL 1 frontal 180° Stand guard).
    /// Whiffs end cleanly after the ~0.17 s rush without punching empty air. On enemy contact, grabbable heroes are locked ~82 u
    /// in front of Killer Queen with <see cref="KiraRushHoldModifier"/> and driven forward across 10 rapid Stand Rush punches
    /// along Kira's aimed cast direction, followed by a synced 0.22 s palm windup and an explosive palm finisher that plants
    /// 2 <see cref="KiraContactBombModifier"/> stacks + <see cref="KiraHeatMarkModifier"/>, stuns for 0.42 s, and blasts the victim
    /// 320 u straight along the aimed vector into Kira's W/E mines for pinball chains.
    /// </summary>
    public sealed class KiraR : Ability, IKiraStandDashOwner
    {
        public const string Name = "kira_r";
        const int CueDirFlag = 1 << 24;
        const float StandLaunchOffset = 42f;
        const float StandPinOffset = 88f;
        const float PointBlankReach = 125f;
        const float FinisherContactDuration = 8.5f;
        const float FinisherLaunchHeight = 105f;

        public int CombatLevel { get; set; } = 2;
        public float RushDistance { get; set; } = 440f;
        public float RushSpeed { get; set; } = 1950f;
        public float RushHitRadius { get; set; } = 95f;
        public float BarrageDuration { get; set; } = 0.90f;
        public int BarrageTicks { get; set; } = 10;
        public float BarragePushPerHit { get; set; } = 18f;
        public float FinisherWindupDuration { get; set; } = 0.22f;
        public float Reach { get; set; } = 255f;
        public float Width { get; set; } = 150f;
        public float TickDamageMultiplier { get; set; } = 0.14f;
        public float FinisherDamageMultiplier { get; set; } = 1.35f;
        public float FinisherKnockbackDistance { get; set; } = 320f;
        public float FinisherKnockbackDuration { get; set; } = 0.24f;
        public float FinisherStunDuration { get; set; } = 0.42f;
        public int AppliedContactStacks { get; set; } = 1;

        public KiraRPhase Phase { get; internal set; }
        public int VictimId { get; internal set; } = -1;
        public float PhaseElapsed { get; internal set; }
        public float BarrageRemaining { get; internal set; }
        public float BarrageElapsed { get; internal set; }
        public int TicksFired { get; internal set; }
        public Vector2 BarrageDirection { get; internal set; } = Vector2.UnitX;
        public Vector2 VictimPos { get; internal set; }
        Vector2 steerPoint;
        bool hasSteerPoint;
        int wallBlastVictimId = -1;

        public float EffectiveRushDistance(Unit caster) =>
            RushDistance + (caster != null && caster.HasTalent(KiraTalents.RelentlessRush) ? KiraTalents.RelentlessRushBonusRangeRT : 0f);

        public float EffectiveDamageScale(Unit caster) =>
            caster != null && caster.HasTalent(KiraTalents.RelentlessRush) ? KiraTalents.RelentlessRushRDamageMultiplier : 1f;

        public float EffectiveTickDamageMultiplier(Unit caster) => TickDamageMultiplier * EffectiveDamageScale(caster);
        public float EffectiveFinisherDamageMultiplier(Unit caster) => FinisherDamageMultiplier * EffectiveDamageScale(caster);

        public bool IsBarraging => Phase != KiraRPhase.None;
        public float TotalBarrageDuration => BarrageDuration + FinisherWindupDuration;

        public static int UnpackCueId(int secondaryId) => secondaryId & 0xFF;

        public static int PackDirectionalCue(int cueId, Vector2 dir)
        {
            var safe = Simulation.SafeForwardOr(dir, Vector2.UnitX);
            float ang = MathF.Atan2(safe.Y, safe.X);
            float norm = (ang + MathF.PI) / (2f * MathF.PI);
            int q = Math.Clamp((int)MathF.Round(norm * 65535f), 0, 65535);
            return (cueId & 0xFF) | (q << 8) | CueDirFlag;
        }

        public static bool TryUnpackCueDirection(int secondaryId, out Vector2 dir)
        {
            if ((secondaryId & CueDirFlag) == 0)
            {
                dir = default;
                return false;
            }
            int q = (secondaryId >> 8) & 0xFFFF;
            float ang = (q / 65535f) * (2f * MathF.PI) - MathF.PI;
            dir = Simulation.SafeForwardOr(new Vector2(MathF.Cos(ang), MathF.Sin(ang)), Vector2.UnitX);
            return true;
        }

        public static KiraR Of(Unit owner) => owner?.FindAbility<KiraR>();

        public static KiraR FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            float F(string key, float def) => Kv1.Float(v, key, def);
            return new KiraR
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 2f)),
                CastTime = Math.Max(0f, F("custom_cast_time", 0.16f)),
                Cooldown = Math.Max(0.5f, F("custom_cooldown", 20.0f)),
                RushDistance = Math.Clamp(F("rush_distance", 440f), 120f, 700f),
                RushSpeed = Math.Clamp(F("rush_speed", 1950f), 600f, 4500f),
                RushHitRadius = Math.Clamp(F("rush_hit_radius", 95f), 40f, 200f),
                BarrageDuration = Math.Clamp(F("barrage_duration", 0.90f), 0.15f, 5.0f),
                BarrageTicks = Math.Clamp((int)F("barrage_ticks", 10f), 2, 24),
                BarragePushPerHit = Math.Clamp(F("barrage_push_per_hit", 18f), 0f, 80f),
                FinisherWindupDuration = Math.Clamp(F("finisher_windup_duration", 0.22f), 0.08f, 0.80f),
                Reach = Math.Clamp(F("reach", 255f), 80f, 800f),
                Width = Math.Clamp(F("width", 150f), 40f, 500f),
                TickDamageMultiplier = Math.Max(0f, F("tick_damage_multiplier", 0.14f)),
                FinisherDamageMultiplier = Math.Max(0f, F("finisher_damage_multiplier", 1.35f)),
                FinisherKnockbackDistance = Math.Clamp(F("finisher_knockback_distance", 320f), 0f, 1500f),
                FinisherKnockbackDuration = Math.Clamp(F("finisher_knockback_duration", 0.24f), 0.05f, 3.0f),
                FinisherStunDuration = Math.Clamp(F("finisher_stun_duration", 0.42f), 0f, 4.0f),
                AppliedContactStacks = Math.Clamp((int)F("applied_contact_stacks", 1f), 1, KiraContactBombModifier.MaxStacks),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, Math.Max(2, CombatLevel));
        public override DamageKind DamageKind => DamageKind.Magical;
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.DelayedCut;
        public override float RangeHint => Math.Max(Reach, RushDistance + StandLaunchOffset);
        public override float RangeHintFor(Unit caster) => Math.Max(Reach, EffectiveRushDistance(caster) + StandLaunchOffset);
        public override bool AimOnHudClick => true;
        public override bool IsDefensiveAbility(Unit caster) => true;
        public override bool CanSteerActive(Unit caster) =>
            caster != null && caster.HasTalent(KiraTalents.DetonatorShow)
            && (Phase == KiraRPhase.Barrage || Phase == KiraRPhase.Finisher);

        protected internal override bool OnActiveAim(Simulation sim, Unit caster, Vector2 point)
        {
            if (!CanSteerActive(caster) || !Simulation.IsFinite(point))
                return false;
            steerPoint = point;
            hasSteerPoint = true;
            return true;
        }

        public override bool IsLocked(Simulation sim, Unit caster) =>
            KiraCombo.Of(caster)?.LocksStand == true;

        public override bool IsReadyFor(Unit caster) =>
            base.IsReadyFor(caster) && CanUseNow(caster?.ownerSim, caster);

        public override bool IsReadyFor(Simulation sim, Unit caster) =>
            base.IsReadyFor(sim, caster) && CanUseNow(sim ?? caster?.ownerSim, caster);

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            CanUseNow(sim, caster);

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target) =>
            caster != null && caster.IsAlive && CanUseNow(sim, caster);

        bool CanUseNow(Simulation sim, Unit caster)
        {
            if (IsBarraging) return false;
            if (KiraT.Of(caster)?.IsJuggling == true) return false;
            if (KiraCombo.Of(caster)?.LocksStand == true) return false;
            var standCtrl = KiraStandController.Of(caster);
            if (standCtrl != null && sim != null && standCtrl.IsStandStunned(sim)) return false;
            return true;
        }

        internal override bool BlocksActions(Unit caster) => IsBarraging;

        internal override bool BlocksTargetKnockback(Unit owner, Unit target) =>
            IsHoldingVictim(owner, target);

        public bool IsHoldingVictim(Unit owner, Unit target)
        {
            if ((Phase != KiraRPhase.Barrage && Phase != KiraRPhase.Finisher) || target == null || target.Id != VictimId)
                return false;
            if (!target.IsAlive || target.IsProtected || target.IsComboProtected)
                return false;
            var sim = owner?.ownerSim ?? target.ownerSim;
            if (sim != null && sim.IsAuthority && KiraRushHoldModifier.Of(target, owner) == null)
                return false;
            return true;
        }

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            float total = TotalBarrageDuration;
            if ((Phase == KiraRPhase.Barrage || Phase == KiraRPhase.Finisher) && total > 1e-4f)
            {
                remainingSeconds = Math.Max(0f, total - BarrageElapsed);
                return Math.Clamp(remainingSeconds / total, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            if (caster == null) return;
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, Simulation.SafeForward(caster), out double d);
            if (d >= 1.0)
                Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (sim == null || caster == null || !caster.IsAlive) return;
            if (!CanUseNow(sim, caster)) return;

            var fallback = Simulation.SafeForward(caster);
            var dir = Simulation.SafeDirection(caster.Position, target.Point, fallback, out double d);
            if (d < 1.0)
                dir = fallback;

            Simulation.Face(caster, dir, instant: true);
            caster.MoveTarget = null;

            var standCtrl = KiraStandController.Of(caster);
            if (standCtrl == null || standCtrl.IsStandLockedByBtd(caster) || standCtrl.IsStandStunned(sim))
            {
                CooldownRemaining = 0f;
                return;
            }

            var startPos = ComputeStandLaunchSpot(sim, caster, standCtrl, dir);
            float effectiveRushDist = EffectiveRushDistance(caster);
            float rushDur = Math.Max(0.10f, effectiveRushDist / Math.Max(200f, RushSpeed));

            var stand = standCtrl.CommandStand(
                sim,
                caster,
                startPos,
                dir,
                KiraStandAction.RushDash,
                holdDuration: rushDur + 0.16f,
                respectLeash: true);
            if (stand == null || !stand.IsAlive || Simulation.IsEffectivelyStunned(stand))
                return;

            var standCore = KiraStandCore.Of(stand);
            if (standCore == null)
                return;

            if (Vector2.DistanceSquared(stand.Position, startPos) > 64f * 64f)
                stand.LastTeleportTick = sim.Tick;
            stand.Position = startPos;
            for (int h = 0; h < stand.history.Length; h++) stand.history[h] = startPos;
            stand.Knockback = null;
            stand.MoveTarget = null;
            Simulation.Face(stand, dir, instant: true);

            standCtrl.Returning = false;
            standCtrl.AnchorOverrideRemaining = 0f;
            standCtrl.LeashGraceRemaining = Math.Max(standCtrl.LeashGraceRemaining, rushDur + 0.14f);
            standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, rushDur + TotalBarrageDuration + 1.6f);

            int rushLevel = Simulation.BoostCombatLevel(caster, Math.Max(2, CombatLevel), out int clampDelta);

            Phase = KiraRPhase.RushDash;
            VictimId = -1;
            VictimPos = startPos;
            PhaseElapsed = 0f;
            BarrageElapsed = 0f;
            BarrageRemaining = rushDur;
            TicksFired = 0;
            BarrageDirection = dir;
            hasSteerPoint = false;
            wallBlastVictimId = -1;

            ApplyFrontalGuard(sim, caster, rushDur + 0.14f);
            EmitCue(sim, caster, PackDirectionalCue(KiraCue.BarrageDashStart, dir), stand.Position);

            // Point-Blank Check before StartDash so hugging enemies (within 125 u in front of Kira/Killer Queen) never slip past.
            if (TryPointBlankContact(sim, caster, stand, dir, rushLevel, clampDelta))
                return;

            var rushEnd = startPos + dir * effectiveRushDist;
            var dp = new DashParams
            {
                Duration = rushDur + 0.08f,
                HitRadius = RushHitRadius,
                ForwardRadius = 45f,
                FrontOnly = false,
                CollisionRadius = Math.Min(RushHitRadius, 85f),
                Level = rushLevel,
                LevelClampDelta = (sbyte)clampDelta,
                StopOnHit = false,
                KeepFacing = true,
                TerrainMode = DashTerrainMode.Stop,
            };

            sim.StartDash(stand, standCore, rushEnd, RushSpeed, dp);

            if (stand.Dash == null && Phase == KiraRPhase.RushDash)
            {
                // Pressed flush against a wall: check point-blank once more before aborting cleanly.
                if (!TryPointBlankContact(sim, caster, stand, dir, rushLevel, clampDelta))
                    AbortBarrage(sim, caster, settleVictim: false);
            }
        }

        // ── IKiraStandDashOwner ──────────────────────────────────────────────

        public bool OwnsActiveStandDash(Unit owner, Unit stand) =>
            Phase == KiraRPhase.RushDash && owner != null && stand != null;

        public float EstimateStandDashDamage(Simulation sim, Unit owner, Unit stand, DashState dash, Unit target)
        {
            if (sim == null || owner == null || target == null) return 0f;
            float totalMult = EffectiveTickDamageMultiplier(owner) * Math.Max(1, BarrageTicks) + EffectiveFinisherDamageMultiplier(owner);
            return sim.EstimateHitDamage(owner, target, totalMult * owner.Intelligence, magical: true);
        }

        public void OnStandDashStep(Simulation sim, Unit owner, Unit stand, DashState dash, Vector2 fromPos, Vector2 toPos)
        {
            if (Phase != KiraRPhase.RushDash || owner == null) return;
            var ctrl = KiraStandController.Of(owner);
            if (ctrl != null)
                ctrl.ActiveRemaining = Math.Max(ctrl.ActiveRemaining, 1.5f);
        }

        public void OnStandDashHit(Simulation sim, Unit owner, Unit stand, Unit target)
        {
            if (Phase != KiraRPhase.RushDash || sim == null || owner == null || !owner.IsAlive || stand == null || target == null || !target.IsAlive)
                return;
            if (target == owner || target == stand || target.SharesOwnerHealth)
                return;
            if (target.Kind == UnitKind.Ward || target.Kind == UnitKind.Objective || target.Kind == UnitKind.Master)
                return;
            if (stand.Dash?.Parried == true && sim.AreAllies(owner, target))
                return;
            if (!sim.CanHitEnemy(owner, target, isDirect: true))
                return;

            // Prioritize Heroes: if a non-hero summon is in the rush lane while an enemy Hero is also reachable along the dash,
            // brush past the summon without wasting Killer Queen's lock-on rush.
            if (target.Kind != UnitKind.Hero && HasEnemyHeroInRushCorridor(sim, owner, stand))
            {
                if (sim.IsAuthority && EffectiveTickDamageMultiplier(owner) > 0f && !target.IsProtected && !target.IsComboProtected)
                {
                    using (sim.Acting(owner, this))
                    {
                        sim.ApplyMagicalDamage(owner, target, EffectiveTickDamageMultiplier(owner) * owner.Intelligence, isDirect: false);
                    }
                }
                return;
            }

            int rushLevel = Simulation.BoostCombatLevel(owner, Math.Max(2, CombatLevel), out int clampDelta);
            if (stand.Dash != null)
            {
                rushLevel = Math.Max(rushLevel, stand.Dash.Params.Level);
                clampDelta = stand.Dash.Params.LevelClampDelta;
            }

            InvokeWithActiveHitContext(sim, owner, rushLevel, () =>
                ResolveRushContact(sim, owner, stand, target, rushLevel, clampDelta));
        }

        public void OnStandDashFinish(Simulation sim, Unit owner, Unit stand, DashState dash, DashEnd reason)
        {
            if (Phase != KiraRPhase.RushDash || reason == DashEnd.Hit)
                return;

            if (reason == DashEnd.Collide && sim != null && owner != null && stand != null)
                EmitCue(sim, owner, PackDirectionalCue(KiraCue.BarrageClash, BarrageDirection), stand.Position);

            // Whiff / blocked / clashed: end KiraR immediately so Kira NEVER stands punching empty air for 0.80 s.
            AbortBarrage(sim, owner, settleVictim: false);
        }

        // ── Contact, Clash, Defense & Grab Safety Resolution ─────────────────

        void InvokeWithActiveHitContext(Simulation sim, Unit owner, int hitLevel, Action action)
        {
            int abilityIdx = owner.abilities.IndexOf(this);
            var ownerCast = sim.CurrentCast(owner, abilityIdx);
            using (sim.Acting(owner, this))
            {
                var prevHit = sim.PushActiveHit(HitVia.Dash, owner.Id, abilityIdx, hitLevel, ownerCast);
                try { action(); }
                finally { sim.activeHit = prevHit; }
            }
        }

        bool TryPointBlankContact(Simulation sim, Unit owner, Unit stand, Vector2 dir, int rushLevel, int clampDelta)
        {
            var best = FindBestPointBlankEnemy(sim, owner, stand, dir);
            if (best == null)
                return false;

            InvokeWithActiveHitContext(sim, owner, rushLevel, () =>
                ResolveRushContact(sim, owner, stand, best, rushLevel, clampDelta));
            return true;
        }

        Unit FindBestPointBlankEnemy(Simulation sim, Unit owner, Unit stand, Vector2 dir)
        {
            Unit bestHero = null;
            float bestHeroDistSq = float.PositiveInfinity;
            Unit bestOther = null;
            float bestOtherDistSq = float.PositiveInfinity;
            var perp = new Vector2(-dir.Y, dir.X);
            float maxLateral = Math.Max(RushHitRadius, Width * 0.5f);

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == owner || u == stand || !u.IsAlive || !u.IsTargetable || u.SharesOwnerHealth)
                    continue;
                if (u.Kind == UnitKind.Ward || u.Kind == UnitKind.Objective || u.Kind == UnitKind.Master)
                    continue;
                if (u.IsProtected || u.IsComboProtected)
                    continue;
                if (!sim.CanHitEnemy(owner, u, isDirect: true))
                    continue;

                var seen = sim.SeenPosition(owner, u);
                var relOwner = seen - owner.Position;
                float along = Vector2.Dot(relOwner, dir);
                if (along < -12f || along > PointBlankReach + StandLaunchOffset + u.HullRadius)
                    continue;

                float lateral = MathF.Abs(Vector2.Dot(relOwner, perp));
                if (lateral > maxLateral + u.HullRadius)
                    continue;

                float reach = PointBlankReach + u.HullRadius;
                float dOwnerSq = Vector2.DistanceSquared(owner.Position, seen);
                float dStandSq = Vector2.DistanceSquared(stand.Position, seen);
                float dSq = Math.Min(dOwnerSq, dStandSq);
                if (dSq > reach * reach)
                    continue;

                if (u.Kind == UnitKind.Hero)
                {
                    if (dSq < bestHeroDistSq)
                    {
                        bestHeroDistSq = dSq;
                        bestHero = u;
                    }
                }
                else if (dSq < bestOtherDistSq)
                {
                    bestOtherDistSq = dSq;
                    bestOther = u;
                }
            }

            return bestHero ?? bestOther;
        }

        bool HasEnemyHeroInRushCorridor(Simulation sim, Unit owner, Unit stand)
        {
            var from = stand.Position;
            var to = stand.Dash != null ? stand.Dash.Destination : from + BarrageDirection * EffectiveRushDistance(owner);
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == owner || u == stand || u.Kind != UnitKind.Hero || !u.IsAlive || !u.IsTargetable)
                    continue;
                if (u.IsProtected || u.IsComboProtected || !sim.CanHitEnemy(owner, u, isDirect: true))
                    continue;
                var seen = sim.SeenPosition(owner, u);
                if (Simulation.DistanceToSegment(seen, from, to) <= RushHitRadius + u.HullRadius + 28f)
                    return true;
            }
            return false;
        }

        void ResolveRushContact(Simulation sim, Unit owner, Unit stand, Unit target, int rushLevel, int clampDelta)
        {
            if (Phase != KiraRPhase.RushDash || target == null || !target.IsAlive)
                return;

            // Strictly preserve Kira's aimed cast direction so point-blank or slightly off-axis grabs
            // NEVER twist the barrage and final explosion sideways or backwards!
            var dir = Simulation.SafeForwardOr(BarrageDirection, Simulation.SafeForward(owner));
            BarrageDirection = dir;
            var shieldApproachDir = Simulation.SafeDirection(stand.Position, target.Position, dir, out _);

            // 1. Dash Clash Check (.agents/rules/core.md): resolve against active enemy dashes before defense/grab.
            if (target.Dash is DashState td && (td.Params.Level > 0 || td.Params.ClashesAtZeroLevel)
                && td.PendingEnd == null && target.IsAlive && !Simulation.IsEffectivelyStunned(target) && !target.IsHiddenFromMap)
            {
                int atkLvl = Simulation.BoostLevelAgainst(owner, target, rushLevel, clampDelta, minLevel: 1);
                int defLvl = Simulation.BoostLevelAgainst(target, owner, td.Params.Level, td.Params.LevelClampDelta,
                    minLevel: td.Params.ClashesAtZeroLevel ? 0 : 1);
                int ownAbilityIdx = owner.abilities.IndexOf(this);
                var ownCast = sim.CurrentCast(owner, ownAbilityIdx);

                if (defLvl >= atkLvl
                    && !sim.EvadesClash(owner, atkLvl, target, td.AbilityIndex, td.Cast, td.Clock.Id, defLvl)
                    && !sim.EvadesClash(target, defLvl, owner, ownAbilityIdx, ownCast, -1, atkLvl))
                {
                    bool equal = defLvl == atkLvl;
                    Phase = KiraRPhase.None;
                    if (stand.Dash != null)
                        sim.EndDash(stand, DashEnd.Collide);

                    sim.QueueClashOutcome(owner, ownAbilityIdx, ownCast, equal ? ClashOutcome.Tied : ClashOutcome.Lost,
                        target, td.AbilityIndex, td.Cast, viaDefense: false);
                    sim.EmitEvent(stand.Id, equal ? SimEventKind.AttackClash : SimEventKind.DefensePierced);

                    if (equal && target.Dash == td)
                    {
                        var dashAb = td.AbilityIndex >= 0 && td.AbilityIndex < target.abilities.Count ? target.abilities[td.AbilityIndex] : null;
                        bool protectedDash = target.IsComboAnchored
                            || (dashAb != null && (dashAb.IsCombo || dashAb.IgnoresStunDuringDash(target, td) || dashAb.DeflectsClashingAttacks(target, td)));
                        if (!protectedDash)
                        {
                            if (!sim.KeepsUnbreakableDash(target, lost: false, -1, opponentIsCombo: false))
                                sim.EndDash(target, DashEnd.Collide);
                            sim.EmitEvent(target.Id, SimEventKind.AttackClash);
                        }
                        if (sim.IsAuthority && EffectiveTickDamageMultiplier(owner) > 0f && !(dashAb != null && dashAb.DeflectsClashingAttacks(target, td)))
                            sim.ApplyMagicalDamage(owner, target, EffectiveTickDamageMultiplier(owner) * owner.Intelligence, isDirect: true);
                    }

                    sim.FlushClashOutcomes();
                    EmitCue(sim, owner, PackDirectionalCue(KiraCue.BarrageClash, dir), (stand.Position + target.Position) * 0.5f);
                    AbortBarrage(sim, owner, settleVictim: false);
                    return;
                }
            }

            // 2. Defense Check (shields / parries / reflects).
            float estBlocked = EstimateStandDashDamage(sim, owner, stand, stand.Dash, target);
            var def = sim.ResolveDefense(
                target,
                rushLevel,
                shieldApproachDir,
                stand.Position,
                canParry: true,
                out _,
                target.Position,
                blockedDamage: estBlocked,
                attackerAbility: this,
                attacker: owner,
                attackLevelClampDelta: clampDelta);
            if (def != DefenseResult.NoDefense && def != DefenseResult.Pierced)
            {
                Phase = KiraRPhase.None;
                if (stand.Dash != null)
                    sim.EndDash(stand, def == DefenseResult.Parried ? DashEnd.Parried : DashEnd.Blocked);
                AbortBarrage(sim, owner, settleVictim: false);
                return;
            }

            // 3. Full Non-Combo Grab Safety Audit (.agents/rules/core.md):
            // Never ForceEndHeroCombos; respect combos, stun-immune skills, Reaction Charm, anchors, knockback blocks, and interceptors.
            if (!CanGrabTarget(sim, owner, target, rushLevel, clampDelta))
            {
                ExecuteUngrabbablePalmFallback(sim, owner, stand, target, dir);
                return;
            }

            // 4. Case A — Grabbable Hero: lock into Killer Queen Stand Rush flurry + explosive palm finisher!
            ActivateGrabBarrage(sim, owner, stand, target, dir);
        }

        bool CanGrabTarget(Simulation sim, Unit caster, Unit target, int rushLevel, int clampDelta)
        {
            if (sim == null || caster == null || target == null || !target.IsAlive || !target.IsTargetable)
                return false;
            if (target.Kind != UnitKind.Hero)
                return false;
            if (!Simulation.CanGrabEnemy(sim, caster, target, rushLevel, clampDelta))
                return false;
            if (target.IsComboProtected || target.IsComboAnchored || target.IsAnchored || target.IsProtected)
                return false;
            if (target.Casting != null && (target.Casting.IsComboFor(target) || target.Casting.IgnoresStunDuringCast(target)))
                return false;
            if (Simulation.IgnoresActiveStun(target) || ReactionCharmModifier.IsStunGuarded(target))
                return false;
            if (sim.IsKnockbackBlocked(target, caster) || sim.IsSkillControlIntercepted(caster, target, this))
                return false;
            return true;
        }

        void ExecuteUngrabbablePalmFallback(Simulation sim, Unit owner, Unit stand, Unit target, Vector2 dir)
        {
            // Case B: Unstoppable / Stun-Immune / Reaction-Charm / Summon fallback.
            // NEVER apply KiraRushHoldModifier and NEVER cancel their cast, dash, or combo!
            Phase = KiraRPhase.None;
            if (stand.Dash != null)
                sim.EndDash(stand, DashEnd.Hit);

            Simulation.Face(owner, dir, instant: true);
            Simulation.Face(stand, dir, instant: true);

            var standCtrl = KiraStandController.Of(owner);
            if (standCtrl != null)
            {
                standCtrl.LeashGraceRemaining = Math.Max(standCtrl.LeashGraceRemaining, 0.38f);
                standCtrl.CommandStand(
                    sim,
                    owner,
                    stand.Position,
                    dir,
                    KiraStandAction.StandRushFinisher,
                    holdDuration: 0.34f,
                    respectLeash: false);
            }

            if (sim.IsAuthority && target.IsAlive)
            {
                float palmRaw = (EffectiveFinisherDamageMultiplier(owner) + EffectiveTickDamageMultiplier(owner) * 4f) * owner.Intelligence;
                float dealt = palmRaw > 0f ? sim.ApplyMagicalDamage(owner, target, palmRaw, isDirect: true) : 0f;
                if (target.IsAlive && !sim.WasHitCountered(owner, target, dealt) && !sim.WasHitIntercepted(owner, target))
                {
                    var kiraD = KiraD.Of(owner);
                    kiraD?.ApplyContactStacks(sim, owner, target, 1, FinisherContactDuration);
                    kiraD?.ApplyHeatMark(sim, owner, target, isChainLink: false);
                }
            }

            EmitCue(sim, owner, PackDirectionalCue(KiraCue.BarrageFinisher, dir), target.Position);
            FinishClean(sim, owner);
        }

        void ActivateGrabBarrage(Simulation sim, Unit owner, Unit stand, Unit target, Vector2 dir)
        {
            // Transition Phase before ending Stand dash so OnStandDashFinish does not treat DashEnd.Hit as a whiff.
            Phase = KiraRPhase.Barrage;
            if (stand.Dash != null)
                sim.EndDash(stand, DashEnd.Hit);

            float totalDur = TotalBarrageDuration;
            if (sim.IsAuthority)
            {
                var hold = sim.ApplyModifier<KiraRushHoldModifier>(target, owner, totalDur + 0.22f, isDirect: true);
                if (hold == null || !target.IsAlive || KiraRushHoldModifier.Of(target, owner) == null)
                {
                    ExecuteUngrabbablePalmFallback(sim, owner, stand, target, dir);
                    return;
                }

                if (target.Dash != null && !target.IsComboAnchored && !Simulation.IsRootImmuneDash(target, target.Dash))
                    sim.EndDash(target, DashEnd.Interrupted);
                if (target.Casting != null && !target.Casting.IsComboFor(target) && !target.Casting.IgnoresStunDuringCast(target))
                    sim.CancelCast(target, startCooldown: true);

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

            var standCtrl = KiraStandController.Of(owner);
            ComputePinnedPositions(sim, target.Position, dir, out var standSpot, out var pinnedVictimSpot);

            VictimId = target.Id;
            VictimPos = pinnedVictimSpot;
            PhaseElapsed = 0f;
            BarrageElapsed = 0f;
            BarrageRemaining = totalDur;
            TicksFired = 0;
            BarrageDirection = dir;
            hasSteerPoint = false;
            wallBlastVictimId = -1;

            Simulation.Face(owner, dir, instant: true);
            owner.MoveTarget = null;

            stand.Position = standSpot;
            Simulation.Face(stand, dir, instant: true);
            if (standCtrl != null)
            {
                standCtrl.Returning = false;
                standCtrl.AnchorPosition = standSpot;
                standCtrl.AnchorFacing = dir;
                standCtrl.AnchorOverrideRemaining = totalDur + 0.30f;
                standCtrl.LeashGraceRemaining = Math.Max(standCtrl.LeashGraceRemaining, totalDur + 0.38f);
                standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, totalDur + 1.8f);
            }
            KiraStandCore.Of(stand)?.SetAction(KiraStandAction.StandRushBarrage, BarrageDuration + 0.16f, pinnedVictimSpot);

            ApplyFrontalGuard(sim, owner, totalDur + 0.14f);

            EmitCue(sim, owner, PackDirectionalCue(KiraCue.BarrageGrabHit, dir), pinnedVictimSpot);
            EmitCue(sim, owner, PackDirectionalCue(KiraCue.BarrageStart, dir), pinnedVictimSpot);
        }

        // ── Per-Tick Barrage Flurry & Finisher Stepping ──────────────────────

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (Phase == KiraRPhase.None)
                return;

            if (caster == null || !caster.IsAlive || Simulation.IsEffectivelyStunned(caster)
                || caster.IsSilenced || KiraCombo.Of(caster)?.LocksStand == true)
            {
                AbortBarrage(sim, caster, settleVictim: true);
                return;
            }

            var standCtrl = KiraStandController.Of(caster);
            var stand = standCtrl?.GetActiveStand(sim);
            if (stand == null || !stand.IsAlive || Simulation.IsEffectivelyStunned(stand) || stand.Knockback != null)
            {
                AbortBarrage(sim, caster, settleVictim: true);
                return;
            }

            if (sim.IsAuthority)
                sim.SyncAbilityDefense(caster, this, Simulation.BoostDefenseLevel(caster, 1), 180f);

            var dir = Simulation.SafeForwardOr(BarrageDirection, Simulation.SafeForward(caster));
            if ((Phase == KiraRPhase.Barrage || Phase == KiraRPhase.Finisher)
                && hasSteerPoint && caster.HasTalent(KiraTalents.DetonatorShow))
            {
                var delta = steerPoint - VictimPos;
                if (delta.LengthSquared() < 36f * 36f)
                    delta = steerPoint - caster.Position;
                if (delta.LengthSquared() >= 16f)
                {
                    var desired = Vector2.Normalize(delta);
                    float maxRad = (KiraTalents.DetonatorShowRSteerDegPerSec * (MathF.PI / 180f)) * dt;
                    float cross = dir.X * desired.Y - dir.Y * desired.X;
                    float dot = Math.Clamp(Vector2.Dot(dir, desired), -1f, 1f);
                    float ang = MathF.Atan2(cross, dot);
                    if (MathF.Abs(ang) <= maxRad)
                    {
                        dir = desired;
                    }
                    else
                    {
                        float step = MathF.Sign(ang) * maxRad;
                        float c = MathF.Cos(step);
                        float s = MathF.Sin(step);
                        dir = Simulation.SafeForwardOr(new Vector2(dir.X * c - dir.Y * s, dir.X * s + dir.Y * c), dir);
                    }
                }
            }
            BarrageDirection = dir;
            Simulation.Face(caster, dir, instant: true);
            caster.MoveTarget = null;

            PhaseElapsed += dt;

            if (Phase == KiraRPhase.RushDash)
            {
                BarrageRemaining = Math.Max(0f, BarrageRemaining - dt);
                standCtrl.LeashGraceRemaining = Math.Max(standCtrl.LeashGraceRemaining, 0.12f);
                standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, 1.5f);
                if (stand.Dash == null)
                    AbortBarrage(sim, caster, settleVictim: false);
                return;
            }

            // Active Hold & Barrage / Finisher Windup: immediately release if hold was dispelled or victim became invalid.
            var victim = VictimId >= 0 ? sim.GetUnit(VictimId) : null;
            bool holdIntact = victim != null && victim.IsAlive
                && !victim.IsProtected && !victim.IsComboProtected && !victim.IsAnchored
                && (!sim.IsAuthority || KiraRushHoldModifier.Of(victim, caster) != null);
            if (!holdIntact)
            {
                AbortBarrage(sim, caster, settleVictim: true);
                return;
            }

            float baseReach = Math.Max(
                standCtrl.EffectiveLeashRange(caster),
                EffectiveRushDistance(caster) + StandLaunchOffset + RushHitRadius);
            float maxHoldDist = baseReach
                + BarragePushPerHit * Math.Max(1, BarrageTicks)
                + StandPinOffset + 240f;
            if (Vector2.DistanceSquared(caster.Position, VictimPos) > maxHoldDist * maxHoldDist)
            {
                AbortBarrage(sim, caster, settleVictim: true);
                return;
            }

            // Smoothly drive victim forward toward each punch's pushed target position for crisp Stand Rush momentum.
            var toPin = VictimPos - victim.Position;
            float hitStepSec = Math.Max(0.03f, (BarrageDuration / Math.Max(2, BarrageTicks)) * 0.78f);
            float maxSlide = Math.Max(520f, BarragePushPerHit / hitStepSec) * dt;
            if (toPin.LengthSquared() <= maxSlide * maxSlide)
                victim.Position = VictimPos;
            else
                victim.Position += Vector2.Normalize(toPin) * maxSlide;
            victim.MoveTarget = null;
            victim.Knockback = null;

            var standSpot = ComputeStandBarrageSpot(sim, VictimPos, dir);
            KeepStandPinned(stand, standCtrl, standSpot, dir,
                Phase == KiraRPhase.Finisher ? KiraStandAction.StandRushFinisher : KiraStandAction.StandRushBarrage);

            BarrageElapsed += dt;
            BarrageRemaining = Math.Max(0f, TotalBarrageDuration - BarrageElapsed);

            if (Phase == KiraRPhase.Barrage)
            {
                int totalTicks = Math.Max(2, BarrageTicks);
                while (TicksFired < totalTicks)
                {
                    float tickAt = (TicksFired / (float)totalTicks) * BarrageDuration;
                    if (BarrageElapsed + 1e-4f < tickAt)
                        break;

                    TicksFired++;
                    if (!DeliverFlurryTick(sim, caster, stand, standCtrl, victim, dir))
                        return;
                }

                if (BarrageElapsed + 1e-4f >= BarrageDuration)
                {
                    Phase = KiraRPhase.Finisher;
                    PhaseElapsed = 0f;
                    float windup = Math.Max(0.08f, FinisherWindupDuration);
                    standCtrl.AnchorOverrideRemaining = Math.Max(standCtrl.AnchorOverrideRemaining, windup + 0.38f);
                    standCtrl.LeashGraceRemaining = Math.Max(standCtrl.LeashGraceRemaining, windup + 0.44f);
                    standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, windup + 1.6f);
                    KiraStandCore.Of(stand)?.SetAction(KiraStandAction.StandRushFinisher, windup + 0.36f, VictimPos);
                    EmitCue(sim, caster, PackDirectionalCue(KiraCue.BarrageFinisherWindup, dir), VictimPos);
                }
                return;
            }

            if (Phase == KiraRPhase.Finisher && PhaseElapsed + 1e-4f >= FinisherWindupDuration)
            {
                ExecuteExplosivePalmFinisher(sim, caster, stand, standCtrl, victim, dir);
            }
        }

        bool DeliverFlurryTick(
            Simulation sim,
            Unit caster,
            Unit stand,
            KiraStandController standCtrl,
            Unit victim,
            Vector2 dir)
        {
            if (sim.IsAuthority)
            {
                int attackLvl = EffectiveCombatLevel(caster);
                float rawDmg = EffectiveTickDamageMultiplier(caster) * caster.Intelligence;

                using (sim.Acting(caster, this))
                {
                    if (victim != null && victim.IsAlive && rawDmg > 0f)
                    {
                        float dealt = sim.ApplyMagicalDamage(caster, victim, rawDmg, isDirect: true);
                        if (!victim.IsAlive || sim.WasHitCountered(caster, victim, dealt) || sim.WasHitIntercepted(caster, victim))
                        {
                            EmitCue(sim, caster, PackDirectionalCue(KiraCue.BarrageTick, dir), VictimPos);
                            AbortBarrage(sim, caster, settleVictim: false);
                            return false;
                        }
                    }

                    // Splash flurry punches onto any secondary enemies standing inside the punch cone without grabbing them.
                    ApplySecondaryConeSplash(sim, caster, stand.Position, dir, attackLvl, rawDmg);
                }

                if (!caster.IsAlive || Simulation.IsEffectivelyStunned(caster) || caster.IsSilenced)
                {
                    AbortBarrage(sim, caster, settleVictim: true);
                    return false;
                }
            }

            TryPushVictimForward(sim, caster, victim, stand, standCtrl, dir);
            EmitCue(sim, caster, PackDirectionalCue(KiraCue.BarrageTick, dir), VictimPos);
            return true;
        }

        void TryPushVictimForward(
            Simulation sim,
            Unit caster,
            Unit victim,
            Unit stand,
            KiraStandController standCtrl,
            Vector2 dir)
        {
            if (BarragePushPerHit <= 0.5f || sim == null || victim == null || !victim.IsAlive) return;
            // Do NOT call sim.IsKnockbackBlocked(victim, caster) here: KiraR.BlocksTargetKnockback returns true
            // for our own held victim to block external knockbacks (CanGrabTarget already verified no external blocker).
            if (victim.IsComboProtected || victim.IsComboAnchored || victim.IsAnchored
                || Simulation.IgnoresActiveStun(victim))
                return;

            var from = VictimPos;
            var desired = from + dir * BarragePushPerHit;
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

            if (Vector2.DistanceSquared(from, nextPos) <= 1f)
                return;

            VictimPos = nextPos;
            if (standCtrl != null && stand != null && !Simulation.IsEffectivelyStunned(stand))
            {
                standCtrl.Returning = false;
                standCtrl.AnchorPosition = ComputeStandBarrageSpot(sim, VictimPos, dir);
                standCtrl.AnchorFacing = dir;
                standCtrl.AnchorOverrideRemaining = Math.Max(standCtrl.AnchorOverrideRemaining, 0.35f);
                standCtrl.LeashGraceRemaining = Math.Max(standCtrl.LeashGraceRemaining, 0.42f);
            }
        }

        void ExecuteExplosivePalmFinisher(
            Simulation sim,
            Unit caster,
            Unit stand,
            KiraStandController standCtrl,
            Unit victim,
            Vector2 dir)
        {
            var hitPos = VictimPos;
            int primaryVictimId = victim != null ? victim.Id : VictimId;
            RemoveHoldModifier(victim, caster);

            // Release our own knockback block & active state BEFORE applying the explosive palm knockback!
            FinishClean(sim, caster);

            if (stand != null && standCtrl != null && !Simulation.IsEffectivelyStunned(stand))
            {
                standCtrl.LeashGraceRemaining = Math.Max(standCtrl.LeashGraceRemaining, 0.42f);
                standCtrl.AnchorOverrideRemaining = Math.Max(standCtrl.AnchorOverrideRemaining, 0.30f);
                standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, 1.6f);
                KiraStandCore.Of(stand)?.SetAction(KiraStandAction.StandRushFinisher, 0.34f, hitPos);
            }

            EmitCue(sim, caster, PackDirectionalCue(KiraCue.BarrageFinisher, dir), hitPos);

            if (!sim.IsAuthority)
                return;

            int attackLvl = EffectiveCombatLevel(caster);
            float finisherRaw = EffectiveFinisherDamageMultiplier(caster) * caster.Intelligence;
            var kiraD = KiraD.Of(caster);
            KiraF.Of(caster)?.NotifyKiraExplosionNearSha(sim, caster, hitPos);

            using (sim.Acting(caster, this))
            {
                if (victim != null && victim.IsAlive)
                {
                    var settled = sim.Nav != null && sim.Nav.IsLoaded
                        ? sim.FindClearSpace(victim, sim.SettleOnNav(hitPos))
                        : sim.FindClearSpace(victim, hitPos);
                    victim.Position = settled;
                    victim.MoveTarget = null;
                    victim.Knockback = null;

                    float dealt = finisherRaw > 0f ? sim.ApplyMagicalDamage(caster, victim, finisherRaw, isDirect: true) : 0f;
                    if (victim.IsAlive && !sim.WasHitCountered(caster, victim, dealt) && !sim.WasHitIntercepted(caster, victim))
                    {
                        kiraD?.ApplyContactStacks(sim, caster, victim, AppliedContactStacks, FinisherContactDuration);
                        kiraD?.ApplyHeatMark(sim, caster, victim, isChainLink: false);

                        if (FinisherStunDuration > 0f
                            && !victim.IsComboProtected && !victim.IsComboAnchored
                            && !Simulation.IgnoresActiveStun(victim) && !ReactionCharmModifier.IsStunGuarded(victim))
                        {
                            sim.ApplyModifier<StunModifier>(victim, caster, FinisherStunDuration, isDirect: true);
                        }

                        if (victim.IsAlive && FinisherKnockbackDistance > 0f
                            && !sim.IsKnockbackBlocked(victim, caster)
                            && !victim.IsComboProtected && !victim.IsComboAnchored && !victim.IsAnchored)
                        {
                            float kbDur = Math.Max(0.10f, FinisherKnockbackDuration);
                            sim.ApplyKnockback(
                                victim,
                                caster,
                                dir,
                                FinisherKnockbackDistance,
                                kbDur,
                                height: FinisherLaunchHeight,
                                isDirect: true,
                                source: this);
                            if (victim.Knockback != null)
                            {
                                kiraD?.RegisterExternalPinballFlight(victim.Id, dir);
                                if (caster.HasTalent(KiraTalents.DetonatorShow))
                                    wallBlastVictimId = victim.Id;
                            }
                        }
                    }
                }

                if (stand != null)
                    ApplySecondaryConeSplash(sim, caster, stand.Position, dir, attackLvl, finisherRaw * 0.65f, primaryVictimId);
            }
        }

        void ApplySecondaryConeSplash(Simulation sim, Unit caster, Vector2 origin, Vector2 dir, int attackLvl, float rawDmg, int excludeVictimId = -1)
        {
            if (!(rawDmg > 0f)) return;
            int skipId = excludeVictimId >= 0 ? excludeVictimId : VictimId;
            float halfWidth = Width * 0.5f;
            var perp = new Vector2(-dir.Y, dir.X);

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (enemy.Id == skipId || !enemy.IsAlive || enemy.IsHiddenFromMap || enemy.SharesOwnerHealth)
                    continue;
                if (enemy.Kind == UnitKind.Ward || enemy.Kind == UnitKind.Objective)
                    continue;
                if (enemy.IsProtected || enemy.IsComboProtected)
                    continue;
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false))
                    continue;

                var rel = enemy.Position - origin;
                float along = Vector2.Dot(rel, dir);
                if (along < -enemy.HullRadius * 0.5f || along > Reach + enemy.HullRadius)
                    continue;
                float lateral = MathF.Abs(Vector2.Dot(rel, perp));
                if (lateral > halfWidth + enemy.HullRadius)
                    continue;

                float estBlocked = sim.EstimateHitDamage(caster, enemy, rawDmg, magical: true);
                var def = sim.ResolveDefense(
                    enemy,
                    attackLvl,
                    dir,
                    origin,
                    canParry: false,
                    out _,
                    enemy.Position,
                    blockedDamage: estBlocked,
                    attackerAbility: this,
                    attacker: caster);
                if (def != DefenseResult.NoDefense && def != DefenseResult.Pierced)
                    continue;

                sim.ApplyMagicalDamage(caster, enemy, rawDmg, isDirect: false);
            }
        }

        // ── Geometry & Lifecycle Helpers ─────────────────────────────────────

        static Vector2 ComputeStandLaunchSpot(Simulation sim, Unit caster, KiraStandController ctrl, Vector2 dir)
        {
            var desired = caster.Position + dir * StandLaunchOffset;
            desired = ctrl.ClampToLeash(caster, desired);
            if (sim.Nav != null && sim.Nav.IsLoaded)
                desired = sim.ClampBlink(caster.Position, desired);
            return desired;
        }

        static Vector2 ComputeStandBarrageSpot(Simulation sim, Vector2 victimPos, Vector2 dir)
        {
            var desired = victimPos - dir * StandPinOffset;
            if (sim.Nav != null && sim.Nav.IsLoaded)
                desired = sim.ClampBlink(victimPos, desired);
            return desired;
        }

        static void ComputePinnedPositions(
            Simulation sim,
            Vector2 rawTargetPos,
            Vector2 dir,
            out Vector2 standSpot,
            out Vector2 victimSpot)
        {
            bool navLoaded = sim.Nav != null && sim.Nav.IsLoaded;
            var settledTarget = navLoaded ? sim.SettleOnNav(rawTargetPos) : rawTargetPos;

            var desiredStand = settledTarget - dir * StandPinOffset;
            standSpot = navLoaded ? sim.ClampBlink(settledTarget, desiredStand) : desiredStand;

            var desiredVictim = standSpot + dir * StandPinOffset;
            if (navLoaded)
            {
                victimSpot = sim.Nav.TraceDashSegment(standSpot, desiredVictim, out var safePin) ? desiredVictim : safePin;
                victimSpot = sim.SettleOnNav(victimSpot);
                // If VictimPos stopped against a wall closer than StandPinOffset, step Killer Queen back so the ~88 u punch gap stays clean.
                if (Vector2.DistanceSquared(standSpot, victimSpot) < (StandPinOffset - 12f) * (StandPinOffset - 12f))
                    standSpot = sim.ClampBlink(victimSpot, victimSpot - dir * StandPinOffset);
            }
            else
            {
                victimSpot = desiredVictim;
            }
        }

        static void KeepStandPinned(Unit stand, KiraStandController standCtrl, Vector2 standSpot, Vector2 dir, KiraStandAction action)
        {
            if (standCtrl == null || stand == null || Simulation.IsEffectivelyStunned(stand)) return;
            standCtrl.Returning = false;
            standCtrl.AnchorPosition = standSpot;
            standCtrl.AnchorFacing = dir;
            standCtrl.AnchorOverrideRemaining = Math.Max(standCtrl.AnchorOverrideRemaining, 0.22f);
            standCtrl.LeashGraceRemaining = Math.Max(standCtrl.LeashGraceRemaining, 0.25f);
            standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, 1.4f);
            Simulation.Face(stand, dir, instant: true);
            var core = KiraStandCore.Of(stand);
            if (core != null && core.Action != action)
                core.SetAction(action, 0.35f, standSpot + dir * StandPinOffset);
        }

        void ApplyFrontalGuard(Simulation sim, Unit caster, float duration)
        {
            if (sim == null || !sim.IsAuthority || caster == null || !caster.IsAlive || !(duration > 0f))
                return;
            int guardLvl = Simulation.BoostDefenseLevel(caster, 1);
            if (guardLvl > 0)
                sim.ApplyDefense(caster, caster, guardLvl, duration, 180f, ParryKind.None, source: this);
        }

        static void RemoveHoldModifier(Unit victim, Unit caster)
        {
            if (victim == null) return;
            for (int i = victim.modifiers.Count - 1; i >= 0; i--)
            {
                if (victim.modifiers[i] is KiraRushHoldModifier m && (caster == null || m.Caster == caster))
                    victim.modifiers.RemoveAt(i);
            }
        }

        protected internal override void OnKnockbackWallHit(Simulation sim, Unit caster, Unit target)
        {
            if (sim == null || !sim.IsAuthority || caster == null || !caster.IsAlive || target == null || !target.IsAlive)
                return;
            if (target.Id != wallBlastVictimId || !caster.HasTalent(KiraTalents.DetonatorShow))
                return;
            wallBlastVictimId = -1;

            var blastPos = target.Position;
            int attackLvl = EffectiveCombatLevel(caster);
            float rawDmg = KiraTalents.DetonatorShowRWallDamageMult * caster.Intelligence;
            float rad = KiraTalents.DetonatorShowRWallRadius;
            var kiraD = KiraD.Of(caster);

            EmitCue(sim, caster, KiraCue.WallBlast, blastPos);
            using (sim.Acting(caster, this))
            {
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var enemy = sim.Units[i];
                    if (!sim.CanHitEnemy(caster, enemy, isDirect: false) || enemy.IsProtected || enemy.IsComboProtected)
                        continue;
                    float reach = rad + enemy.HullRadius;
                    if (Vector2.DistanceSquared(blastPos, enemy.Position) > reach * reach) continue;

                    var hitDir = Simulation.SafeDirection(blastPos, enemy.Position, Simulation.SafeForward(caster), out _);
                    var def = sim.ResolveDefense(
                        enemy, attackLvl, hitDir, blastPos, canParry: false, out _, enemy.Position,
                        blockedDamage: sim.EstimateHitDamage(caster, enemy, rawDmg, magical: true),
                        attackerAbility: this, attacker: caster);
                    if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                    float dealt = sim.ApplyMagicalDamage(caster, enemy, rawDmg, isDirect: false);
                    if (sim.WasHitCountered(caster, enemy, dealt) || sim.WasHitIntercepted(caster, enemy)) continue;

                    kiraD?.ApplyHeatMark(sim, caster, enemy);
                    if (enemy.IsAlive && KiraTalents.DetonatorShowRWallStun > 0f
                        && KiraD.CanInterruptOrPushEnemy(sim, caster, enemy, attackLvl, this))
                    {
                        sim.ApplyModifier<StunModifier>(enemy, caster, KiraTalents.DetonatorShowRWallStun, isDirect: false);
                    }
                }
            }
            KiraF.Of(caster)?.NotifyKiraExplosionNearSha(sim, caster, blastPos);
        }

        void FinishClean(Simulation sim, Unit caster)
        {
            Phase = KiraRPhase.None;
            VictimId = -1;
            PhaseElapsed = 0f;
            BarrageRemaining = 0f;
            BarrageElapsed = 0f;
            TicksFired = 0;
            hasSteerPoint = false;
            if (sim != null && caster != null)
                sim.RemoveDefense(caster, this);
        }

        void AbortBarrage(Simulation sim, Unit caster, bool settleVictim)
        {
            var prevPhase = Phase;
            int vid = VictimId;
            FinishClean(sim, caster);

            if (sim != null && caster != null)
            {
                var standCtrl = KiraStandController.Of(caster);
                if (standCtrl != null)
                {
                    var stand = standCtrl.GetActiveStand(sim);
                    if (stand != null)
                    {
                        if (prevPhase == KiraRPhase.RushDash && stand.Dash != null)
                            sim.EndDash(stand, DashEnd.Interrupted);
                        var core = KiraStandCore.Of(stand);
                        if (core != null && (core.Action == KiraStandAction.RushDash
                            || core.Action == KiraStandAction.StandRushBarrage
                            || core.Action == KiraStandAction.StandRushFinisher))
                        {
                            core.SetAction(KiraStandAction.Idle, 0f, default);
                        }
                    }
                    if (prevPhase != KiraRPhase.None)
                    {
                        standCtrl.AnchorOverrideRemaining = 0f;
                        standCtrl.LeashGraceRemaining = 0f;
                    }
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

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            if (sim != null && caster != null)
                sim.RemoveDefense(caster, this);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) =>
            AbortBarrage(sim, caster, settleVictim: true);

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            wallBlastVictimId = -1;
            AbortBarrage(sim, caster, settleVictim: true);
        }

        internal override void CancelActive(Simulation sim, Unit caster) =>
            AbortBarrage(sim, caster, settleVictim: true);

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (Phase == KiraRPhase.None || source == this) return;
            var stand = KiraStandController.Of(owner)?.GetActiveStand(sim);
            bool displacedStand = stand != null && displaced == stand && source != KiraStandCore.Of(stand);
            bool displacedOwnerExternally = displaced == owner && !(source is KiraD);
            if (displacedOwnerExternally || displacedStand || (displaced != null && displaced.Id == VictimId))
                AbortBarrage(sim, owner, settleVictim: true);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            wallBlastVictimId = -1;
            AbortBarrage(sim, caster, settleVictim: false);
            CooldownRemaining = 0f;
        }

        // ── Snapshot Serialization ───────────────────────────────────────────

        internal override bool HasSnapshotState =>
            Phase != KiraRPhase.None
            || VictimId >= 0
            || PhaseElapsed > 0f
            || BarrageRemaining > 0f
            || BarrageElapsed > 0f
            || TicksFired > 0
            || hasSteerPoint
            || wallBlastVictimId >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Phase);
            w.Write(VictimId);
            w.Write(PhaseElapsed);
            w.Write(BarrageRemaining);
            w.Write(BarrageElapsed);
            w.Write((byte)Math.Clamp(TicksFired, 0, 64));
            Simulation.Write(w, BarrageDirection);
            Simulation.Write(w, VictimPos);
            w.Write(hasSteerPoint);
            if (hasSteerPoint) Simulation.Write(w, steerPoint);
            w.Write(wallBlastVictimId);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte phase = r.ReadByte();
            int victimId = r.ReadInt32();
            float phaseEl = r.ReadSingle();
            float rem = r.ReadSingle();
            float el = r.ReadSingle();
            int fired = r.ReadByte();
            var dir = Simulation.ReadFiniteVector(r, "KiraR direction");
            var vpos = Simulation.ReadFiniteVector(r, "KiraR victim pos");
            bool nextHasSteer = r.ReadBoolean();
            Vector2 nextSteer = nextHasSteer ? Simulation.ReadFiniteVector(r, "KiraR steer") : default;
            int nextWallId = r.ReadInt32();

            if (phase > (byte)KiraRPhase.Finisher
                || victimId < -1 || victimId >= sim.Units.Count
                || nextWallId < -1 || nextWallId >= sim.Units.Count
                || !float.IsFinite(phaseEl) || phaseEl < 0f || phaseEl > 15f
                || !float.IsFinite(rem) || rem < 0f || rem > 15f
                || !float.IsFinite(el) || el < 0f || el > 15f
                || fired > 64)
            {
                throw new InvalidDataException("Bad KiraR state.");
            }

            Phase = (KiraRPhase)phase;
            VictimId = victimId;
            PhaseElapsed = phaseEl;
            BarrageRemaining = rem;
            BarrageElapsed = el;
            TicksFired = fired;
            BarrageDirection = MathF.Abs(dir.LengthSquared() - 1f) < 1e-3f
                ? dir
                : Simulation.SafeForwardOr(dir, Vector2.UnitX);
            VictimPos = vpos;
            hasSteerPoint = nextHasSteer;
            steerPoint = nextSteer;
            wallBlastVictimId = nextWallId;
        }

        internal override void ResetSnapshotState()
        {
            Phase = KiraRPhase.None;
            VictimId = -1;
            PhaseElapsed = 0f;
            BarrageRemaining = 0f;
            BarrageElapsed = 0f;
            TicksFired = 0;
            BarrageDirection = Vector2.UnitX;
            VictimPos = default;
            hasSteerPoint = false;
            steerPoint = default;
            wallBlastVictimId = -1;
        }
    }
}
