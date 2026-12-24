using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum TohnoRPhase : byte
    {
        None = 0,
        Windup = 1,
        Leaping = 2,
        Slashing = 3,
        MissRecovery = 4,
    }

    /// <summary>
    /// Tohno Shiki R (<c>tohno_shiki_r</c>, 17·Split): slows nearby enemies on cast, crouches through a brief
    /// windup, leaps forward in a high LVL-less arc, and upon contacting an enemy flashes through them and
    /// delivers 17 rapid magical cuts centered on the impact point. Unavailable in Nanaya stance.
    /// </summary>
    public sealed class TohnoShikiR : Ability
    {
        public const string Name = "tohno_shiki_r";
        public const int CueWindup = 1;
        public const int CueLeap = 2;
        public const int CueHitLand = 3;
        public const int CueSlashTick = 4;
        public const int CueFinish = 5;
        public const int CueMissLand = 6;
        public const int MaxSlashedTargets = 16;

        public int CombatLevel { get; set; } = 0;
        public float SlowRadius { get; private set; } = 700f;
        public float SlowPct { get; private set; } = 80f;
        public float SlowDuration { get; private set; } = 1.50f;
        public float WindupDuration { get; private set; } = 0.66f;
        public float LeapDistance { get; private set; } = 750f;
        public float LeapDuration { get; private set; } = 1.10f;
        public float LeapHeight { get; private set; } = 255f;
        public float HitRadius { get; private set; } = 200f;
        public float CollisionRadius { get; private set; } = 120f;
        public float ThroughDistance { get; private set; } = 400f;
        public int SlashCount { get; private set; } = 17;
        public float SlashInterval { get; private set; } = 0.02f;
        public float SlashRadius { get; private set; } = 300f;
        public float DamagePerSlashMult { get; private set; } = 0.30f;
        public float InitialStunDuration { get; private set; } = 0f;
        public float SlashStunDuration { get; private set; } = 0f;
        public float MissRecoveryLock { get; private set; } = 0.44f;

        public TohnoRPhase Phase { get; internal set; }
        public float Timer { get; internal set; }
        public Vector2 Direction { get; internal set; } = Vector2.UnitX;
        public Vector2 LeapStart { get; internal set; }
        public Vector2 LeapEnd { get; internal set; }
        public Vector2 ImpactCenter { get; internal set; }
        public int SlashesDone { get; internal set; }
        public float NextSlashAt { get; internal set; }

        readonly List<int> slashedTargetIds = new List<int>(4);
        public IReadOnlyList<int> SlashedTargetIds => slashedTargetIds;

        public static TohnoShikiR Of(Unit unit) => unit?.FindAbility<TohnoShikiR>();

        public static TohnoShikiR FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new TohnoShikiR
            {
                CombatLevel = Math.Max(0, (int)MathF.Round(Kv1.Float(kv, "CombatLevel", 0f))),
                CastTime = Math.Max(0f, Kv1.Float(values, "custom_cast_time", 0.0f)),
                Cooldown = Math.Max(0.5f, Kv1.Float(values, "custom_cooldown", 25.0f)),
                SlowRadius = Math.Max(0f, Kv1.Float(values, "slow_radius", 700f)),
                SlowPct = Math.Clamp(Kv1.Float(values, "slow_pct", 80f), 0f, 100f),
                SlowDuration = Math.Max(0f, Kv1.Float(values, "slow_duration", 1.50f)),
                WindupDuration = Math.Max(0f, Kv1.Float(values, "windup_duration", 0.66f)),
                LeapDistance = Math.Max(50f, Kv1.Float(values, "leap_distance", 750f)),
                LeapDuration = Math.Max(0.05f, Kv1.Float(values, "leap_duration", 1.10f)),
                LeapHeight = Math.Max(0f, Kv1.Float(values, "leap_height", 255f)),
                HitRadius = Math.Max(30f, Kv1.Float(values, "hit_radius", 200f)),
                CollisionRadius = Math.Max(20f, Kv1.Float(values, "collision_radius", 120f)),
                ThroughDistance = Math.Max(0f, Kv1.Float(values, "through_distance", 400f)),
                SlashCount = Math.Clamp((int)MathF.Round(Kv1.Float(values, "slash_count", 17f)), 1, 60),
                SlashInterval = Math.Max(0.005f, Kv1.Float(values, "slash_interval", 0.02f)),
                SlashRadius = Math.Max(50f, Kv1.Float(values, "slash_radius", 300f)),
                DamagePerSlashMult = Math.Max(0f, Kv1.Float(values, "damage_per_slash_mult", 0.30f)),
                InitialStunDuration = Math.Max(0f, Kv1.Float(values, "initial_stun_duration", 0f)),
                SlashStunDuration = Math.Max(0f, Kv1.Float(values, "slash_stun_duration", 0f)),
                MissRecoveryLock = Math.Max(0f, Kv1.Float(values, "miss_recovery_lock", 0.44f)),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) =>
            CombatLevel > 0 ? Simulation.BoostCombatLevel(caster, CombatLevel) : 0;
        public override DamageKind DamageKind => DamageKind.Magical;
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.FlurryCounter;
        public override float RangeHint => LeapDistance;
        public override float AreaHint => SlashRadius;
        public override bool AimOnHudClick => true;
        public override Ability AltSlotAbility(Simulation sim, Unit caster) =>
            TohnoShikiD.IsTrueTohno(caster) ? null : caster?.FindAbility<NanayaR>();

        public float RawDamagePerSlash(Unit caster) => (caster?.Agility ?? 0f) * DamagePerSlashMult;
        public float RawTotalDamage(Unit caster) => RawDamagePerSlash(caster) * SlashCount;

        protected internal override bool CanCast(Simulation sim, Unit caster) => !TohnoShikiD.IsNanayaStance(caster);

        internal override bool AffectsUnitHeight => true;
        internal override bool IsDirectOnlyActive(Unit caster) => Phase == TohnoRPhase.Leaping;
        internal override bool BlocksActions(Unit caster) => Phase != TohnoRPhase.None;

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit)
        {
            if (Phase == TohnoRPhase.Leaping && unit == owner)
            {
                float dur = Math.Max(Simulation.TickDt, LeapDuration);
                float u = Math.Clamp(Timer / dur, 0f, 1f);
                return Math.Max(0f, LeapHeight * 4f * u * (1f - u));
            }
            return 0f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            caster.MoveTarget = null;
            caster.Knockback = null;

            if (SlowRadius > 0f && SlowPct > 0f && SlowDuration > 0f)
            {
                var units = sim.Units;
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (!sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                    var seen = sim.SeenPosition(caster, u);
                    if (Vector2.Distance(caster.Position, seen) > SlowRadius + u.ExtraHullRadius) continue;

                    var slow = sim.ApplyModifier<TohnoShikiRSlowModifier>(u, caster, SlowDuration, isDirect: false);
                    if (slow != null)
                    {
                        slow.SlowPercent = SlowPct;
                        slow.TotalDuration = SlowDuration;
                    }
                }
            }

            Phase = TohnoRPhase.Windup;
            Timer = 0f;
            Direction = dir;
            LeapStart = caster.Position;
            LeapEnd = caster.Position + dir * LeapDistance;
            ImpactCenter = default;
            SlashesDone = 0;
            NextSlashAt = 0f;
            slashedTargetIds.Clear();
            EmitCue(sim, caster, CueWindup, caster.Position);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (Phase == TohnoRPhase.None) return;

            if (!caster.IsAlive || caster.IsStunned)
            {
                CancelLeapAndReset(sim, caster);
                return;
            }

            switch (Phase)
            {
                case TohnoRPhase.Windup:
                    StepWindup(sim, caster, dt);
                    break;
                case TohnoRPhase.Leaping:
                    StepLeaping(sim, caster, dt);
                    break;
                case TohnoRPhase.Slashing:
                    StepSlashing(sim, caster, dt);
                    break;
                case TohnoRPhase.MissRecovery:
                    StepMissRecovery(dt);
                    break;
            }
        }

        void StepWindup(Simulation sim, Unit caster, float dt)
        {
            Timer += dt;
            if (Timer < WindupDuration - 1e-5f) return;

            if (caster.IsRooted)
            {
                ClearSlows(sim, caster);
                ResetState();
                return;
            }

            var dir = Simulation.SafeForwardOr(Direction, caster.Facing);
            Direction = dir;
            Simulation.Face(caster, dir, instant: true);
            Phase = TohnoRPhase.Leaping;
            Timer = 0f;
            LeapStart = caster.Position;
            LeapEnd = caster.Position + dir * LeapDistance;
            EmitCue(sim, caster, CueLeap, caster.Position);
        }

        void StepLeaping(Simulation sim, Unit caster, float dt)
        {
            if (caster.IsRooted)
            {
                CancelLeapAndReset(sim, caster);
                return;
            }

            var prevPos = caster.Position;
            var dir = Simulation.SafeForwardOr(Direction, caster.Facing);
            Direction = dir;

            Timer += dt;
            float dur = Math.Max(Simulation.TickDt, LeapDuration);
            float u = Math.Clamp(Timer / dur, 0f, 1f);
            var desired = Vector2.Lerp(LeapStart, LeapEnd, u);

            bool blockedByWall = false;
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                if (sim.AreDashesBlockedByBuildings(caster) && !sim.Nav.TraceDashSegment(prevPos, desired, out var wallSafe))
                {
                    caster.Position = wallSafe;
                    blockedByWall = true;
                }
                else
                {
                    caster.Position = desired;
                }
            }
            else
            {
                caster.Position = sim.ClampBlink(prevPos, desired);
            }

            int clampDelta = 0;
            int baseAtkLvl = CombatLevel > 0 ? Simulation.BoostCombatLevel(caster, CombatLevel, out clampDelta) : 0;

            // Pass 1: resolve LVL clashes against active enemy dashes when CombatLevel > 0.
            if (CombatLevel > 0 && TryResolveDashClash(sim, caster, prevPos, caster.Position, dir, baseAtkLvl, clampDelta))
                return;

            TohnoShikiD.NotifyFakeGankSegmentHit(sim, caster, prevPos, caster.Position, HitRadius);

            // Pass 2: find earliest live enemy contacted along (prevPos -> caster.Position).
            Unit hitTarget = FindFirstHitTarget(sim, caster, prevPos, caster.Position);
            if (hitTarget != null)
            {
                if (CombatLevel > 0)
                {
                    var seen = sim.SeenPosition(caster, hitTarget);
                    float estSingle = sim.EstimateHitDamage(caster, hitTarget, RawDamagePerSlash(caster), magical: true);
                    var def = sim.ResolveDefense(hitTarget, baseAtkLvl, dir, prevPos, canParry: false, out _, seen,
                        blockedDamage: estSingle, attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                    if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                    {
                        caster.Position = SettleInLeapZone(sim, caster.Position, LeapStart);
                        ClearSlows(sim, caster);
                        ResetState();
                        return;
                    }
                }

                ImpactCenter = hitTarget.Position;
                slashedTargetIds.Clear();
                slashedTargetIds.Add(hitTarget.Id);
                var captureUnits = sim.Units;
                for (int i = 0; i < captureUnits.Count && slashedTargetIds.Count < MaxSlashedTargets; i++)
                {
                    var other = captureUnits[i];
                    if (other == hitTarget || !sim.CanHitEnemy(caster, other, isDirect: false)) continue;
                    var uSeen = sim.SeenPosition(caster, other);
                    if (Vector2.Distance(ImpactCenter, uSeen) <= SlashRadius + other.ExtraHullRadius)
                        slashedTargetIds.Add(other.Id);
                }

                caster.Position = ResolveThroughLanding(sim, caster, hitTarget.Position, dir);
                sim.RecordBlink(caster, prevPos);

                if (InitialStunDuration > 0f && hitTarget.IsAlive)
                    sim.ApplyModifier<StunModifier>(hitTarget, caster, InitialStunDuration, isDirect: false);

                if (!caster.IsAlive || caster.IsStunned)
                {
                    ClearSlows(sim, caster);
                    ResetState();
                    return;
                }

                Phase = TohnoRPhase.Slashing;
                Timer = 0f;
                SlashesDone = 0;
                NextSlashAt = 0f;
                EmitCue(sim, caster, CueHitLand, ImpactCenter);
                return;
            }

            if (blockedByWall || u >= 1f - 1e-5f)
            {
                caster.Position = blockedByWall && sim.Nav != null && sim.Nav.IsLoaded
                    ? sim.Nav.SettleDashPosition(caster.Position, prevPos)
                    : SettleInLeapZone(sim, caster.Position, LeapStart);
                if (MissRecoveryLock > 0f)
                {
                    Phase = TohnoRPhase.MissRecovery;
                    Timer = 0f;
                }
                else
                {
                    ResetState();
                }
                EmitCue(sim, caster, CueMissLand, caster.Position);
            }
        }

        bool TryResolveDashClash(Simulation sim, Unit caster, Vector2 prevPos, Vector2 curPos, Vector2 dir,
            int baseAtkLvl, int clampDelta)
        {
            var delta = curPos - prevPos;
            float lenSq = delta.LengthSquared();

            Unit clashEnemy = null;
            float bestT = float.PositiveInfinity;
            float bestDist = float.PositiveInfinity;

            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var e = units[i];
                if (e == caster || !caster.IsSkillOpponent(e) || !e.IsAlive || e.IsProtected || e.IsHiddenFromMap)
                    continue;
                if (Simulation.IsEffectivelyStunned(e))
                    continue;
                if (e.Dash is not DashState td || td.PendingEnd != null)
                    continue;
                if (td.Params.Level <= 0 && !td.Params.ClashesAtZeroLevel)
                    continue;

                float clashReach = Math.Max(HitRadius + e.ExtraHullRadius,
                    Math.Max(CollisionRadius, td.Params.CollisionRadius) + Simulation.HullRadius + 1f);
                float dist = Simulation.DistanceToSegment(e.Position, prevPos, curPos);
                if (dist > clashReach) continue;

                float t = SegmentProgress(e.Position, prevPos, delta, lenSq);
                if (t < bestT - 1e-4f
                    || (MathF.Abs(t - bestT) <= 1e-4f && (dist < bestDist - 1e-4f || (MathF.Abs(dist - bestDist) <= 1e-4f && (clashEnemy == null || e.Id < clashEnemy.Id)))))
                {
                    clashEnemy = e;
                    bestT = t;
                    bestDist = dist;
                }
            }

            if (clashEnemy == null || clashEnemy.Dash is not DashState enemyDash)
                return false;

            Ability dashAb = enemyDash.AbilityIndex >= 0 && enemyDash.AbilityIndex < clashEnemy.abilities.Count
                ? clashEnemy.abilities[enemyDash.AbilityIndex]
                : null;
            bool enemyIsCombo = clashEnemy.IsComboProtected
                || clashEnemy.IsComboAnchored
                || (dashAb != null && (dashAb.IsCombo || dashAb.AllowsDashWhileComboAnchored));
            bool enemyDeflects = dashAb != null && dashAb.DeflectsClashingAttacks(clashEnemy, enemyDash);
            bool enemyUnstoppable = dashAb != null && dashAb.IgnoresStunDuringDash(clashEnemy, enemyDash);

            int atkLvl = Simulation.BoostLevelAgainst(caster, clashEnemy, baseAtkLvl, clampDelta, minLevel: 1);
            int defLvl = Simulation.BoostLevelAgainst(clashEnemy, caster, enemyDash.Params.Level, enemyDash.Params.LevelClampDelta,
                minLevel: enemyDash.Params.ClashesAtZeroLevel ? 0 : 1);

            // Combos and higher-LVL dashes defeat our leap cleanly without cancelling the enemy dash.
            if (enemyIsCombo || defLvl > atkLvl)
            {
                caster.Position = SettleInLeapZone(sim, caster.Position, LeapStart);
                sim.EmitEvent(caster.Id, defLvl == atkLvl ? SimEventKind.AttackClash : SimEventKind.DefensePierced);
                ClearSlows(sim, caster);
                ResetState();
                return true;
            }

            // Deflecting dashes parry equal/lower-LVL clashes and are never cancelled by higher-LVL clashes.
            if (enemyDeflects)
            {
                if (defLvl >= atkLvl)
                {
                    caster.Position = SettleInLeapZone(sim, caster.Position, LeapStart);
                    sim.EmitEvent(clashEnemy.Id, SimEventKind.DefenseParried);
                    using (sim.BeginAbilityDamageScope(clashEnemy, enemyDash.AbilityIndex))
                        dashAb.OnDefenseParried(sim, clashEnemy, dir);
                    ClearSlows(sim, caster);
                    ResetState();
                    return true;
                }
                return false;
            }

            // Equal-LVL clash: end our leap cleanly; only cancel enemy dash if it is not unstoppable.
            if (defLvl == atkLvl)
            {
                caster.Position = SettleInLeapZone(sim, caster.Position, LeapStart);
                sim.EmitEvent(caster.Id, SimEventKind.AttackClash);
                if (!enemyUnstoppable && clashEnemy.Dash == enemyDash)
                {
                    sim.EndDash(clashEnemy, DashEnd.Collide);
                    sim.EmitEvent(clashEnemy.Id, SimEventKind.AttackClash);
                }
                ClearSlows(sim, caster);
                ResetState();
                return true;
            }

            // Higher LVL than a regular enemy dash: pierce non-unstoppable enemy dash and proceed to hit.
            if (!enemyUnstoppable && clashEnemy.Dash == enemyDash)
            {
                sim.EndDash(clashEnemy, DashEnd.Collide);
                sim.EmitEvent(clashEnemy.Id, SimEventKind.DefensePierced);
            }
            return false;
        }

        Unit FindFirstHitTarget(Simulation sim, Unit caster, Vector2 prevPos, Vector2 curPos)
        {
            var delta = curPos - prevPos;
            float lenSq = delta.LengthSquared();

            Unit best = null;
            float bestT = float.PositiveInfinity;
            float bestDist = float.PositiveInfinity;

            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!sim.CanHitEnemy(caster, u, isDirect: false)) continue;

                var seen = sim.SeenPosition(caster, u);
                float dist = Simulation.DistanceToSegment(seen, prevPos, curPos);
                if (dist > HitRadius + u.ExtraHullRadius) continue;

                float t = SegmentProgress(seen, prevPos, delta, lenSq);
                if (t < bestT - 1e-4f
                    || (MathF.Abs(t - bestT) <= 1e-4f && (dist < bestDist - 1e-4f || (MathF.Abs(dist - bestDist) <= 1e-4f && (best == null || u.Id < best.Id)))))
                {
                    best = u;
                    bestT = t;
                    bestDist = dist;
                }
            }
            return best;
        }

        void StepSlashing(Simulation sim, Unit caster, float dt)
        {
            Timer += dt;

            int clampDelta = 0;
            int attackLvl = CombatLevel > 0 ? Simulation.BoostCombatLevel(caster, CombatLevel, out clampDelta) : 0;
            float raw = RawDamagePerSlash(caster);
            var dir = Simulation.SafeForwardOr(Direction, caster.Facing);

            while (SlashesDone < SlashCount && Timer + 1e-5f >= NextSlashAt)
            {
                SlashesDone++;
                NextSlashAt += SlashInterval;

                for (int i = 0; i < slashedTargetIds.Count; i++)
                {
                    var u = sim.GetUnit(slashedTargetIds[i]);
                    if (u == null || !sim.CanHitEnemy(caster, u, isDirect: true)) continue;

                    if (i == 0)
                        ImpactCenter = u.Position;

                    if (CombatLevel > 0)
                    {
                        var seen = sim.SeenPosition(caster, u);
                        var def = sim.ResolveDefense(u, attackLvl, dir, ImpactCenter, canParry: false, out _, seen,
                            blockedDamage: sim.EstimateHitDamage(caster, u, raw, magical: true),
                            attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                        if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;
                    }

                    float dealt = sim.ApplyMagicalDamage(caster, u, raw, isDirect: true);
                    bool countered = raw > 0f && sim.WasHitCountered(caster, u, dealt);
                    if (!countered && dealt > 0f)
                        TohnoShikiD.OnTrueTohnoSkillDamage(sim, caster, u, this, dealt);
                    if (u.IsAlive && SlashStunDuration > 0f && !countered)
                        sim.ApplyModifier<StunModifier>(u, caster, SlashStunDuration, isDirect: true);

                    if (!caster.IsAlive || caster.IsStunned)
                    {
                        ClearSlows(sim, caster);
                        ResetState();
                        return;
                    }
                }

                TohnoShikiD.NotifyFakeGankCircleHit(sim, caster, ImpactCenter, SlashRadius);
                EmitCue(sim, caster, CueSlashTick, ImpactCenter);
            }

            if (SlashesDone >= SlashCount)
            {
                EmitCue(sim, caster, CueFinish, ImpactCenter);
                ResetState();
            }
        }

        void StepMissRecovery(float dt)
        {
            Timer += dt;
            if (Timer >= MissRecoveryLock - 1e-5f)
                ResetState();
        }

        Vector2 ResolveThroughLanding(Simulation sim, Unit caster, Vector2 targetPos, Vector2 dir)
        {
            var desiredLand = targetPos + dir * ThroughDistance;
            if (sim.AreDashesBlockedByBuildings(caster) && sim.Nav != null && sim.Nav.IsLoaded)
            {
                var safeLand = sim.Nav.TraceDashSegment(targetPos, desiredLand, out var wallLand) ? desiredLand : wallLand;
                return sim.Nav.SettleDashPosition(safeLand, targetPos);
            }
            return SettleInLeapZone(sim, desiredLand, LeapStart);
        }

        static Vector2 SettleInLeapZone(Simulation sim, Vector2 pos, Vector2 leapStart)
        {
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                byte startZone = sim.Nav.ZoneId(leapStart.X, leapStart.Y);
                ushort startComponent = startZone != MapNavGrid.ZoneOutside ? sim.Nav.ComponentId(leapStart.X, leapStart.Y) : (ushort)0;
                return sim.SettleOnNav(pos, startZone, startComponent);
            }
            return sim.ClampBlink(leapStart, pos);
        }

        static float SegmentProgress(Vector2 point, Vector2 from, Vector2 delta, float lenSq) =>
            lenSq <= 1e-6f ? 0f : Math.Clamp(Vector2.Dot(point - from, delta) / lenSq, 0f, 1f);

        void ClearSlows(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null || !sim.IsAuthority) return;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                for (int m = u.modifiers.Count - 1; m >= 0; m--)
                    if (u.modifiers[m] is TohnoShikiRSlowModifier slow && slow.Caster == caster)
                        u.modifiers.RemoveAt(m);
            }
        }

        void CancelLeapAndReset(Simulation sim, Unit caster)
        {
            if (Phase != TohnoRPhase.None && Phase != TohnoRPhase.MissRecovery)
                ClearSlows(sim, caster);
            if (Phase == TohnoRPhase.Leaping && caster != null && sim != null
                && sim.Nav != null && sim.Nav.IsLoaded)
            {
                caster.Position = SettleInLeapZone(sim, caster.Position, LeapStart);
            }
            ResetState();
        }

        void ResetState()
        {
            Phase = TohnoRPhase.None;
            Timer = 0f;
            Direction = Vector2.UnitX;
            LeapStart = default;
            LeapEnd = default;
            ImpactCenter = default;
            SlashesDone = 0;
            NextSlashAt = 0f;
            slashedTargetIds.Clear();
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) => CancelLeapAndReset(sim, caster);

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            if (Phase != TohnoRPhase.None && Phase != TohnoRPhase.MissRecovery)
                ClearSlows(sim, caster);
            ResetState();
        }

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (Phase != TohnoRPhase.None && displaced == owner && source != this)
            {
                if (Phase != TohnoRPhase.MissRecovery)
                    ClearSlows(sim, owner);
                ResetState();
            }
        }

        internal override void CancelActive(Simulation sim, Unit caster) => CancelLeapAndReset(sim, caster);

        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetState();

        internal override bool HasSnapshotState => Phase != TohnoRPhase.None || slashedTargetIds.Count > 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Phase);
            w.Write(Timer);
            w.Write(Direction.X);
            w.Write(Direction.Y);
            w.Write(LeapStart.X);
            w.Write(LeapStart.Y);
            w.Write(LeapEnd.X);
            w.Write(LeapEnd.Y);
            w.Write(ImpactCenter.X);
            w.Write(ImpactCenter.Y);
            w.Write(SlashesDone);
            w.Write(NextSlashAt);
            int targetCount = Math.Min(slashedTargetIds.Count, MaxSlashedTargets);
            w.Write((byte)targetCount);
            for (int i = 0; i < targetCount; i++)
                w.Write(slashedTargetIds[i]);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte phaseRaw = r.ReadByte();
            float timer = r.ReadSingle();
            var dir = new Vector2(r.ReadSingle(), r.ReadSingle());
            var leapStart = new Vector2(r.ReadSingle(), r.ReadSingle());
            var leapEnd = new Vector2(r.ReadSingle(), r.ReadSingle());
            var impactCenter = new Vector2(r.ReadSingle(), r.ReadSingle());
            int slashesDone = r.ReadInt32();
            float nextSlashAt = r.ReadSingle();
            byte targetCount = r.ReadByte();

            if (phaseRaw > (byte)TohnoRPhase.MissRecovery
                || !float.IsFinite(timer) || timer < 0f || timer > 60f
                || !Simulation.IsFinite(dir) || dir.LengthSquared() <= 1e-6f
                || !Simulation.IsFinite(leapStart)
                || !Simulation.IsFinite(leapEnd)
                || !Simulation.IsFinite(impactCenter)
                || slashesDone < 0 || slashesDone > 100
                || !float.IsFinite(nextSlashAt) || nextSlashAt < 0f || nextSlashAt > 60f
                || targetCount > MaxSlashedTargets)
                throw new InvalidDataException("Bad TohnoShikiR state.");

            slashedTargetIds.Clear();
            for (int i = 0; i < targetCount; i++)
            {
                int id = r.ReadInt32();
                if (id < 0 || sim.GetUnit(id) == null)
                    throw new InvalidDataException("Bad TohnoShikiR target id.");
                slashedTargetIds.Add(id);
            }

            Phase = (TohnoRPhase)phaseRaw;
            Timer = timer;
            Direction = Vector2.Normalize(dir);
            LeapStart = leapStart;
            LeapEnd = leapEnd;
            ImpactCenter = impactCenter;
            SlashesDone = slashesDone;
            NextSlashAt = nextSlashAt;
        }

        internal override void ResetSnapshotState() => ResetState();

        internal override void ValidateSnapshotState(Unit caster)
        {
            if ((byte)Phase > (byte)TohnoRPhase.MissRecovery || slashedTargetIds.Count > MaxSlashedTargets)
                throw new InvalidDataException("Bad TohnoShikiR phase.");
            if (Phase == TohnoRPhase.None) return;
            if (!float.IsFinite(Timer) || Timer < 0f || Timer > 60f
                || !Simulation.IsFinite(Direction) || Direction.LengthSquared() <= 1e-6f
                || !Simulation.IsFinite(LeapStart)
                || !Simulation.IsFinite(LeapEnd)
                || !Simulation.IsFinite(ImpactCenter)
                || SlashesDone < 0 || SlashesDone > 100
                || !float.IsFinite(NextSlashAt) || NextSlashAt < 0f || NextSlashAt > 60f)
                throw new InvalidDataException("Bad TohnoShikiR state.");
        }
    }

    /// <summary>
    /// Dispellable movement-speed slow applied by <see cref="TohnoShikiR"/> (17·Split) perceived-time aura.
    /// Must be registered append-only in <see cref="ModifierTypes"/>.
    /// </summary>
    public sealed class TohnoShikiRSlowModifier : Modifier
    {
        public float SlowPercent { get; internal set; } = 80f;
        public float TotalDuration { get; internal set; } = 1.50f;

        public static TohnoShikiRSlowModifier Of(Unit unit) => unit?.FindModifier<TohnoShikiRSlowModifier>();

        public override float MoveSpeedPercent => -SlowPercent;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;
        internal override bool RemovedOnCasterLoadoutChange => true;

        internal override void Write(BinaryWriter w)
        {
            w.Write(SlowPercent);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            float slowPct = r.ReadSingle();
            float totalDur = r.ReadSingle();
            if (!float.IsFinite(slowPct) || slowPct < 0f || slowPct > 100f
                || !float.IsFinite(totalDur) || !(totalDur > 0f && totalDur <= 30f))
                throw new InvalidDataException("Bad TohnoShikiRSlowModifier.");
            SlowPercent = slowPct;
            TotalDuration = totalDur;
        }
    }
}
