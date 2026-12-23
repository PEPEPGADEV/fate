using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum RicardoEStage : byte
    {
        None = 0,
        PointDash = 1,
        BehindDash = 2,
        Strike1 = 3,
        Strike2 = 4,
    }

    /// <summary>
    /// Ricardo E (ricardo_e — Watch Your Back / «Береги спину»): LVL 2 unit-targeted dash directly behind
    /// an enemy hero for an instant backstab strike with stun and Bleed. When empowered (Mark or 10 stacks),
    /// follows up with a heavy second knockback punch that deals bonus wall-slam damage and stun on wall impact.
    /// With Yellow 3 "Brush it Off", may also be ground-targeted for a fast wall-crossing dash on an 8 s cooldown.
    /// </summary>
    public sealed class RicardoE : Ability
    {
        public const string Name = "ricardo_e";

        public const int CuePointDash = 1;
        public const int CueBehindDash = 2;
        public const int CueStrike2Start = 3;
        public const int CueHit1Base = 100; // 100 + (victimId & 63)
        public const int CueHit2Base = 200; // 200 + (victimId & 63)

        const float Strike1BaseRecovery = 0.24f;
        const float Strike2Recovery = 0.22f;

        public int CombatLevel { get; set; } = 2;
        public float CastRange { get; private set; } = 620f;
        public float BehindOffset { get; private set; } = 95f;
        public float DashSpeed { get; private set; } = 2400f;
        public float DashMaxDuration { get; private set; } = 0.35f;
        public float Hit1DamageMultiplier { get; private set; } = 1.48f;
        public float Hit2DamageMultiplier { get; private set; } = 1.48f;
        public float Hit1Stun { get; private set; } = 0f;
        public float Hit2Stun { get; private set; } = 0f;
        public float Hit2Delay { get; private set; } = 0.28f;
        public float Hit2PushDistance { get; private set; } = 430f;
        public float Hit2PushDuration { get; private set; } = 0.30f;
        public float WallSlamDamageMultiplier { get; private set; } = 1.26f;
        public float WallSlamStun { get; private set; } = 0.85f;
        public float PointDashDistance { get; private set; } = 560f;
        public float PointDashSpeed { get; private set; } = 2100f;

        public RicardoEStage Stage { get; private set; }
        public int TargetUnitId { get; private set; } = -1;
        public float Elapsed { get; private set; }
        public float StageDuration { get; private set; }
        public Vector2 AttackDir { get; private set; } = Vector2.UnitX;
        public bool Empowered { get; private set; }
        public bool EmpoweredHadMark { get; private set; }
        public bool ForcedEmpowered { get; private set; }
        public bool ForcedHadMark { get; private set; }
        public bool IsCounterStrike { get; private set; }
        public float CounterExtraStun { get; private set; }
        bool lastKnockbackWasCounter;
        byte startZone;
        ushort startComponent;

        public bool Active => Stage != RicardoEStage.None;
        bool CounterDeliveryActive => IsCounterStrike
            && (Stage == RicardoEStage.BehindDash || (Stage == RicardoEStage.Strike1 && Empowered));
        internal bool IsCounterLocking(int unitId) => CounterDeliveryActive && TargetUnitId == unitId;

        public static RicardoE Of(Unit unit) => unit?.FindAbility<RicardoE>();

        public static RicardoE FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            return new RicardoE
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 2f)),
                CastTime = Math.Max(0.02f, Kv1.Float(v, "custom_cast_time", 0.10f)),
                Cooldown = Math.Max(1f, Kv1.Float(v, "custom_cooldown", 14.0f)),
                CastRange = Math.Max(150f, Kv1.Float(v, "cast_range", 620f)),
                BehindOffset = Math.Max(40f, Kv1.Float(v, "behind_offset", 95f)),
                DashSpeed = Math.Max(600f, Kv1.Float(v, "dash_speed", 2400f)),
                DashMaxDuration = Math.Max(0.12f, Kv1.Float(v, "dash_max_duration", 0.35f)),
                Hit1DamageMultiplier = Math.Max(0f, Kv1.Float(v, "hit1_damage_multiplier", 1.48f)),
                Hit2DamageMultiplier = Math.Max(0f, Kv1.Float(v, "hit2_damage_multiplier", 1.48f)),
                Hit1Stun = Math.Max(0f, Kv1.Float(v, "hit1_stun", 0f)),
                Hit2Stun = Math.Max(0f, Kv1.Float(v, "hit2_stun", 0f)),
                Hit2Delay = Math.Max(0.08f, Kv1.Float(v, "hit2_delay", 0.28f)),
                Hit2PushDistance = Math.Max(0f, Kv1.Float(v, "hit2_push_distance", 430f)),
                Hit2PushDuration = Math.Max(0.05f, Kv1.Float(v, "hit2_push_duration", 0.30f)),
                WallSlamDamageMultiplier = Math.Max(0f, Kv1.Float(v, "wall_slam_damage_multiplier", 1.26f)),
                WallSlamStun = Math.Max(0f, Kv1.Float(v, "wall_slam_stun", 0.85f)),
                PointDashDistance = Math.Max(120f, Kv1.Float(v, "point_dash_distance", 560f)),
                PointDashSpeed = Math.Max(500f, Kv1.Float(v, "point_dash_speed", 2100f)),
            };
        }

        public static int EncodeHitCue(int hitNumber, int victimUnitId) =>
            (hitNumber == 2 ? CueHit2Base : CueHit1Base) + (victimUnitId & 63);

        public static bool TryDecodeHitCue(int secondaryId, out int hitNumber, out int victimUnitId)
        {
            if (secondaryId >= CueHit2Base && secondaryId < CueHit2Base + 64)
            {
                hitNumber = 2; victimUnitId = secondaryId - CueHit2Base; return true;
            }
            if (secondaryId >= CueHit1Base && secondaryId < CueHit1Base + 64)
            {
                hitNumber = 1; victimUnitId = secondaryId - CueHit1Base; return true;
            }
            hitNumber = 0; victimUnitId = -1; return false;
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override bool RequiresUnitTarget => true;
        public override bool AllowsPointTarget(Unit caster) => RicardoTalents.HasBrushItOff(caster);
        public override float UnitCastRange => CastRange;
        public override float RangeHint => CastRange;
        public override bool AimOnHudClick => true;

        protected internal override bool CanCast(Simulation sim, Unit caster) => !Active;
        internal override bool BlocksActions(Unit caster) => Active;
        internal override bool BlocksOrder(Unit caster, Order order) => Active;
        internal override bool IsComboProtectedActive(Unit caster) => CounterDeliveryActive;
        internal override bool IgnoresStunDuringActive(Unit caster) => CounterDeliveryActive;
        internal override bool BlocksTargetKnockback(Unit owner, Unit target) =>
            target != null && IsCounterLocking(target.Id) && RicardoGrabHoldModifier.Of(target, owner) != null;
        internal override bool GrantsFreePathingActive(Unit caster) =>
            Stage == RicardoEStage.PointDash || Stage == RicardoEStage.BehindDash;
        internal override bool IsComboAnchoredActive(Unit caster) => CounterDeliveryActive;

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target)
        {
            if (caster.Casting == this) return true;
            if (target.Unit == null) return AllowsPointTarget(caster);
            return sim.CanHitEnemy(caster, target.Unit, isDirect: true)
                && sim.IsVisibleToTeam(target.Unit, caster.Team);
        }

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target)
        {
            if (target.Unit == null) return AllowsPointTarget(caster);
            float leash = CastRange + 250f;
            return sim.CanHitEnemy(caster, target.Unit, isDirect: true)
                && sim.IsVisibleToTeam(target.Unit, caster.Team)
                && Vector2.DistanceSquared(caster.Position, sim.SeenPosition(caster, target.Unit)) <= leash * leash;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var victim = caster.CastTarget.Unit;
            var aim = victim != null ? sim.SeenPosition(caster, victim) : caster.CastTarget.Point;
            var dir = Simulation.SafeDirection(caster.Position, aim, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var victim = target.Unit;
            if (victim == null)
            {
                if (!AllowsPointTarget(caster)) { CooldownRemaining = 0f; return; }
                CooldownRemaining = sim.Wtf ? 0f : RicardoTalents.BrushItOffPointDashCooldown * caster.CooldownMultiplier;
                StartPointDash(sim, caster, target.Point);
                return;
            }
            if (!sim.CanHitEnemy(caster, victim, isDirect: true)) { CooldownRemaining = 0f; return; }
            StartBehindDash(sim, caster, victim, forcedEmpowered: false, forcedHadMark: false, extraStun: 0f, isCounter: false);
        }

        /// <summary>Free counter-strike entry point invoked by <see cref="RicardoF"/> at 5–9 stacks (does not touch E cooldown).</summary>
        internal void ExecuteFreeCounterStrike(Simulation sim, Unit caster, Unit target, bool extendStun, float extraStun)
        {
            if (sim == null || caster == null || !caster.IsAlive || target == null || !target.IsAlive) return;
            if (!sim.CanHitEnemy(caster, target, isDirect: true)) return;
            if (caster.Casting != null) sim.CancelCast(caster, startCooldown: false);
            if (caster.Dash != null) sim.EndDash(caster, DashEnd.Interrupted);
            StartBehindDash(sim, caster, target,
                forcedEmpowered: extendStun,
                forcedHadMark: extendStun,
                extraStun: Math.Max(0f, extraStun),
                isCounter: true);
        }

        void StartPointDash(Simulation sim, Unit caster, Vector2 aimPoint)
        {
            var dir = Simulation.SafeDirection(caster.Position, aimPoint, caster.Facing, out _);
            BeginStage(sim, caster, RicardoEStage.PointDash, -1, dir,
                PointDashSpeed > 1e-3f ? PointDashDistance / PointDashSpeed : 0.25f, false, false, false, 0f);
            EmitCue(sim, caster, CuePointDash, caster.Position);
        }

        void StartBehindDash(Simulation sim, Unit caster, Unit victim, bool forcedEmpowered, bool forcedHadMark, float extraStun, bool isCounter)
        {
            var dir = Simulation.SafeDirection(caster.Position, victim.Position, caster.Facing, out double dist);
            float maxDur = isCounter && DashSpeed > 1e-3f
                ? Math.Clamp(((float)dist + BehindOffset + 80f) / DashSpeed + 0.08f, DashMaxDuration, 0.75f)
                : DashMaxDuration;
            BeginStage(sim, caster, RicardoEStage.BehindDash, victim.Id, dir, maxDur, forcedEmpowered, forcedHadMark, isCounter, extraStun);
            EmitCue(sim, caster, CueBehindDash, caster.Position);
        }

        void BeginStage(Simulation sim, Unit caster, RicardoEStage stage, int targetId, Vector2 dir,
            float duration, bool forcedEmpowered, bool forcedHadMark, bool isCounter, float extraStun)
        {
            Simulation.Face(caster, dir, instant: true);
            CaptureStartZone(sim, caster.Position);
            Stage = stage;
            TargetUnitId = targetId;
            Elapsed = 0f;
            StageDuration = duration;
            AttackDir = dir;
            Empowered = false;
            EmpoweredHadMark = false;
            ForcedEmpowered = forcedEmpowered;
            ForcedHadMark = forcedHadMark;
            IsCounterStrike = isCounter;
            CounterExtraStun = Math.Max(0f, extraStun);
            caster.MoveTarget = null;
            caster.Knockback = null;
        }

        void CaptureStartZone(Simulation sim, Vector2 pos)
        {
            startZone = MapNavGrid.ZoneOutside;
            startComponent = 0;
            if (sim.Nav == null || !sim.Nav.IsLoaded) return;
            byte z = sim.Nav.ZoneId(pos.X, pos.Y);
            if (z == MapNavGrid.ZoneOutside)
            {
                var free = sim.Nav.NearestFree(pos, MapNavGrid.ZoneOutside);
                z = sim.Nav.ZoneId(free.X, free.Y);
                startComponent = sim.Nav.ComponentId(free.X, free.Y);
            }
            else
            {
                startComponent = sim.Nav.ComponentId(pos.X, pos.Y);
            }
            startZone = z;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!Active) return;
            if (!caster.IsAlive || (caster.IsStunned && !CounterDeliveryActive)) { End(sim, caster); return; }

            Elapsed += dt;
            switch (Stage)
            {
                case RicardoEStage.PointDash: StepPointDash(sim, caster, dt); break;
                case RicardoEStage.BehindDash: StepBehindDash(sim, caster, dt); break;
                case RicardoEStage.Strike1: StepStrike1(sim, caster); break;
                case RicardoEStage.Strike2:
                    Simulation.Face(caster, AttackDir, instant: true);
                    if (Elapsed >= StageDuration) End(sim, caster);
                    break;
            }
        }

        void StepPointDash(Simulation sim, Unit caster, float dt)
        {
            var prevPos = caster.Position;
            float stepDt = Math.Min(dt, Math.Max(0f, StageDuration - (Elapsed - dt)));
            var desired = prevPos + AttackDir * (PointDashSpeed * stepDt);
            bool hitBoundary = false;
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                if (sim.AreDashesBlockedByBuildings(caster))
                {
                    if (!sim.Nav.TraceDashSegment(prevPos, desired, out var wallSafe))
                    {
                        caster.Position = wallSafe;
                        hitBoundary = true;
                    }
                    else
                    {
                        caster.Position = desired;
                    }
                }
                else
                {
                    sim.GetArenaBounds(prevPos, out var min, out var max);
                    var clamped = Vector2.Clamp(desired, min, max);
                    hitBoundary = Vector2.DistanceSquared(clamped, desired) > 1e-3f;
                    caster.Position = clamped;
                }
            }
            else
            {
                caster.Position = desired;
            }

            Simulation.Face(caster, AttackDir, instant: true);

            var hitEnemy = FindPointDashEnemy(sim, caster, prevPos, caster.Position);
            if (hitEnemy != null)
            {
                CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
                StartBehindDash(sim, caster, hitEnemy, forcedEmpowered: false, forcedHadMark: false, extraStun: 0f, isCounter: false);
                return;
            }

            if (hitBoundary || Elapsed >= StageDuration)
                End(sim, caster);
        }

        Unit FindPointDashEnemy(Simulation sim, Unit caster, Vector2 segStart, Vector2 segEnd)
        {
            Unit first = null;
            float bestAlong = float.PositiveInfinity;
            float bestDist = float.PositiveInfinity;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == caster || u.Kind == UnitKind.Ward || !sim.CanHitEnemy(caster, u, isDirect: true))
                    continue;
                var seen = sim.SeenPosition(caster, u);
                float along = Vector2.Dot(seen - segStart, AttackDir);
                if (along < -u.HullRadius) continue;
                float catchRadius = Math.Max(105f, caster.HullRadius + u.HullRadius + 25f);
                float d = Simulation.DistanceToSegment(seen, segStart, segEnd);
                if (d > catchRadius) continue;
                if (along < bestAlong - 1e-3f || (MathF.Abs(along - bestAlong) <= 1e-3f && d < bestDist))
                {
                    bestAlong = along;
                    bestDist = d;
                    first = u;
                }
            }
            return first;
        }

        void StepBehindDash(Simulation sim, Unit caster, float dt)
        {
            var victim = sim.GetUnit(TargetUnitId);
            if (victim == null || !victim.IsAlive || !sim.CanAffect(caster, victim, isDirect: true))
            {
                End(sim, caster);
                return;
            }

            var behindPos = ResolveBehindSpot(sim, caster, victim, -Simulation.SafeForward(victim), BehindOffset);
            var toBehind = behindPos - caster.Position;
            float dist = toBehind.Length();
            float step = DashSpeed * dt;

            bool blockedByBuildings = sim.AreDashesBlockedByBuildings(caster) && sim.Nav != null && sim.Nav.IsLoaded;
            if (dist > Math.Max(45f, step) && Elapsed < StageDuration)
            {
                var moveDir = toBehind / dist;
                var nextPos = caster.Position + moveDir * step;
                if (blockedByBuildings)
                {
                    if (!sim.Nav.TraceDashSegment(caster.Position, nextPos, out var wallSafe))
                    {
                        caster.Position = wallSafe;
                        End(sim, caster);
                        return;
                    }
                }
                else if (sim.Nav != null && sim.Nav.IsLoaded)
                {
                    sim.GetArenaBounds(caster.Position, out var min, out var max);
                    nextPos = Vector2.Clamp(nextPos, min, max);
                }
                caster.Position = nextPos;
                Simulation.Face(caster, moveDir, instant: true);
                return;
            }

            if (dist > Math.Max(45f, step) && Vector2.Distance(caster.Position, victim.Position) > BehindOffset + 220f)
            {
                End(sim, caster);
                return;
            }

            if (blockedByBuildings && !sim.Nav.TraceDashSegment(caster.Position, behindPos, out var safeBehind))
            {
                caster.Position = safeBehind;
                if (Vector2.Distance(caster.Position, victim.Position) > BehindOffset + 120f
                    || !sim.Nav.TraceDashSegment(caster.Position, victim.Position, out _))
                {
                    End(sim, caster);
                    return;
                }
            }
            else
            {
                caster.Position = behindPos;
            }
            ArriveAndStrike1(sim, caster, victim);
        }

        float CounterDamageScale(Unit caster) =>
            IsCounterStrike ? (RicardoF.Of(caster)?.CounterEDamageScale ?? 0.75f) : 1f;

        void ArriveAndStrike1(Simulation sim, Unit caster, Unit victim)
        {
            var faceDir = Simulation.SafeDirection(caster.Position, victim.Position, caster.Facing, out _);
            AttackDir = faceDir;
            Simulation.Face(caster, faceDir, instant: true);

            var d = RicardoD.Of(caster);
            float dmgScale = CounterDamageScale(caster);
            bool previewEmp = ForcedEmpowered || (d != null && d.IsEmpoweredTarget(caster, victim));
            bool previewMarked = ForcedHadMark || (d != null && d.HasMark(caster, victim));
            float estRaw = caster.Strength * (Hit1DamageMultiplier + (previewEmp ? Hit2DamageMultiplier : 0f)) * dmgScale;
            float estScaled = d != null ? d.ScaleSkillDamage(caster, victim, estRaw, previewMarked) : estRaw;

            int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            var def = sim.ResolveDefense(victim, lvl, faceDir, caster.Position, canParry: false, out _,
                blockedDamage: sim.EstimateHitDamage(caster, victim, estScaled, magical: true),
                attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta, isUnitTargeted: true);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
            {
                End(sim, caster);
                return;
            }

            if (ForcedEmpowered)
            {
                Empowered = true;
                EmpoweredHadMark = ForcedHadMark || (d != null && d.HasMark(caster, victim));
            }
            else if (d != null && d.TryConsumeEmpowered(sim, caster, victim, out bool hadMark))
            {
                Empowered = true;
                EmpoweredHadMark = hadMark;
            }
            else
            {
                Empowered = false;
                EmpoweredHadMark = false;
            }

            if (!Empowered && IsCounterStrike)
                RicardoF.ReleaseCounterLock(victim, caster);

            EmitCue(sim, caster, EncodeHitCue(1, victim.Id), victim.Position);
            float raw1 = caster.Strength * Hit1DamageMultiplier * dmgScale;
            float dmg1 = d != null ? d.ScaleSkillDamage(caster, victim, raw1, EmpoweredHadMark) : raw1;
            float preHp = victim.Health;
            float dealt = sim.ApplyMagicalDamage(caster, victim, dmg1, isDirect: true);
            bool lethalSaved = dealt <= 0f && victim.IsAlive && preHp <= 1.001f && !sim.IsCounterBlocked(caster, victim);
            bool countered = !lethalSaved && sim.WasHitCountered(caster, victim, dealt);

            if (!countered && victim.IsAlive)
            {
                float stun1 = Hit1Stun + (!Empowered ? CounterExtraStun : 0f);
                if (stun1 > 0f) sim.ApplyModifier<StunModifier>(victim, caster, stun1, isDirect: true);
                d?.ApplyBleed(sim, caster, victim, 2, EmpoweredHadMark);
            }

            Stage = RicardoEStage.Strike1;
            Elapsed = 0f;
            if (Empowered && !countered && victim.IsAlive)
            {
                StageDuration = Hit2Delay;
            }
            else
            {
                if (IsCounterStrike) RicardoF.ReleaseCounterLock(victim, caster);
                Empowered = false;
                StageDuration = Strike1BaseRecovery;
            }
        }

        void StepStrike1(Simulation sim, Unit caster)
        {
            var victim = sim.GetUnit(TargetUnitId);
            if (victim != null && victim.IsAlive)
            {
                AttackDir = Simulation.SafeDirection(caster.Position, victim.Position, AttackDir, out _);
                Simulation.Face(caster, AttackDir, instant: true);
            }
            if (Elapsed < StageDuration) return;
            if (!Empowered || victim == null || !victim.IsAlive
                || !sim.CanHitEnemy(caster, victim, isDirect: true)
                || Vector2.Distance(caster.Position, victim.Position) > 420f)
            {
                End(sim, caster);
                return;
            }

            var seen = sim.SeenPosition(caster, victim);
            var dirFromCaster = Simulation.SafeDirection(caster.Position, seen, AttackDir, out _);
            AttackDir = dirFromCaster;
            Simulation.Face(caster, dirFromCaster, instant: true);

            var d = RicardoD.Of(caster);
            float raw2 = caster.Strength * Hit2DamageMultiplier * CounterDamageScale(caster);
            float dmg2 = d != null ? d.ScaleSkillDamage(caster, victim, raw2, EmpoweredHadMark) : raw2;

            int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            var def = sim.ResolveDefense(victim, lvl, dirFromCaster, caster.Position, canParry: false, out _, seen,
                blockedDamage: sim.EstimateHitDamage(caster, victim, dmg2, magical: true),
                attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta, isUnitTargeted: true);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
            {
                End(sim, caster);
                return;
            }

            if (IsCounterStrike)
                RicardoF.ReleaseCounterLock(victim, caster);

            EmitCue(sim, caster, CueStrike2Start, caster.Position);
            EmitCue(sim, caster, EncodeHitCue(2, victim.Id), seen);

            float preHp = victim.Health;
            float dealt = sim.ApplyMagicalDamage(caster, victim, dmg2, isDirect: true);
            bool lethalSaved = dealt <= 0f && victim.IsAlive && preHp <= 1.001f && !sim.IsCounterBlocked(caster, victim);
            if (lethalSaved || !sim.WasHitCountered(caster, victim, dealt))
            {
                if (victim.IsAlive)
                {
                    float stun2 = Hit2Stun + CounterExtraStun;
                    if (stun2 > 0f) sim.ApplyModifier<StunModifier>(victim, caster, stun2, isDirect: true);
                    d?.ApplyBleed(sim, caster, victim, 2, EmpoweredHadMark);
                }
                if (Hit2PushDistance > 0f && Hit2PushDuration > 0f && sim.CanDisplaceAfterHit(caster, victim, preHp, dealt))
                {
                    lastKnockbackWasCounter = IsCounterStrike;
                    sim.ApplyKnockback(victim, caster, dirFromCaster, Hit2PushDistance, Hit2PushDuration,
                        height: 38f, isDirect: true, source: this);
                }
            }

            Stage = RicardoEStage.Strike2;
            Elapsed = 0f;
            StageDuration = Strike2Recovery;
        }

        protected internal override void OnKnockbackWallHit(Simulation sim, Unit caster, Unit target)
        {
            float wallMult = WallSlamDamageMultiplier * (lastKnockbackWasCounter ? (RicardoF.Of(caster)?.CounterEDamageScale ?? 0.75f) : 1f);
            RicardoD.Of(caster)?.ApplyWallSlamBonus(sim, caster, target, wallMult, WallSlamStun, EmpoweredHadMark);
        }

        static Vector2 ResolveBehindSpot(Simulation sim, Unit caster, Unit victim, Vector2 behindDir, float offset)
        {
            var desired = victim.Position + behindDir * offset;
            if (sim.Nav == null || !sim.Nav.IsLoaded)
                return sim.FindClearSpace(caster, desired);

            byte vZone = sim.Nav.ZoneId(victim.Position.X, victim.Position.Y);
            ushort vComp = sim.Nav.ComponentId(victim.Position.X, victim.Position.Y);
            if (vZone != MapNavGrid.ZoneOutside
                && sim.Nav.IsTraversableInZone(desired.X, desired.Y, vZone)
                && (vComp == 0 || sim.Nav.ComponentId(desired.X, desired.Y) == vComp)
                && sim.Nav.TraceDashSegment(victim.Position, desired, out _))
                return sim.FindClearSpace(caster, desired);

            if (!sim.Nav.TraceDashSegment(victim.Position, desired, out var edge)
                && Vector2.DistanceSquared(victim.Position, edge) >= 48f * 48f
                && (vZone == MapNavGrid.ZoneOutside || sim.Nav.IsTraversableInZone(edge.X, edge.Y, vZone)))
                return sim.FindClearSpace(caster, edge);

            float baseAngle = MathF.Atan2(behindDir.Y, behindDir.X);
            ReadOnlySpan<float> radii = stackalloc float[] { offset, Math.Min(offset, 75f) };
            for (int r = 0; r < radii.Length; r++)
            {
                for (int s = 1; s <= 10; s++)
                {
                    int signed = s % 2 == 1 ? (s + 1) / 2 : -s / 2;
                    float a = baseAngle + signed * (MathF.PI / 6f);
                    var cand = victim.Position + new Vector2(MathF.Cos(a) * radii[r], MathF.Sin(a) * radii[r]);
                    if (vZone != MapNavGrid.ZoneOutside
                        && (!sim.Nav.IsTraversableInZone(cand.X, cand.Y, vZone)
                            || (vComp != 0 && sim.Nav.ComponentId(cand.X, cand.Y) != vComp)))
                        continue;
                    if (sim.Nav.TraceDashSegment(victim.Position, cand, out _))
                        return sim.FindClearSpace(caster, cand);
                }
            }
            return sim.FindClearSpace(caster, sim.SettleOnNav(desired, vZone, vComp));
        }

        void ClearActiveFields()
        {
            Stage = RicardoEStage.None;
            TargetUnitId = -1;
            Elapsed = 0f;
            StageDuration = 0f;
            Empowered = false;
            ForcedEmpowered = false;
            ForcedHadMark = false;
            IsCounterStrike = false;
            CounterExtraStun = 0f;
            startZone = MapNavGrid.ZoneOutside;
            startComponent = 0;
        }

        void End(Simulation sim, Unit caster)
        {
            if (IsCounterStrike && TargetUnitId >= 0)
                RicardoF.ReleaseCounterLock(sim?.GetUnit(TargetUnitId), caster);
            bool wasFreePathing = Stage == RicardoEStage.PointDash || Stage == RicardoEStage.BehindDash;
            byte z = startZone;
            ushort c = startComponent;
            ClearActiveFields();
            // Preserve EmpoweredHadMark for in-flight Hit 2 OnKnockbackWallHit.

            if (caster == null || !caster.IsAlive) return;
            if (sim?.Nav != null && sim.Nav.IsLoaded)
            {
                if (wasFreePathing)
                    caster.Position = sim.FindClearSpace(caster, sim.SettleOnNav(caster.Position, z, c));
                else if (!sim.Nav.IsWalkablePoint(caster.Position.X, caster.Position.Y))
                    caster.Position = sim.FindClearSpace(caster, sim.SettleOnNav(caster.Position));
                else
                    sim.SettleUnit(caster);
            }
            else
            {
                sim?.SettleUnit(caster);
            }
        }

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (!IsCounterStrike || displaced == null || displaced.Id != TargetUnitId || source == this) return;
            if (Stage == RicardoEStage.BehindDash)
            {
                RicardoF.ReleaseCounterLock(displaced, owner);
                End(sim, owner);
            }
            else if (Stage == RicardoEStage.Strike1 && Empowered)
            {
                RicardoF.ReleaseCounterLock(displaced, owner);
                Empowered = false;
                StageDuration = Math.Min(StageDuration, Elapsed + Strike1BaseRecovery);
            }
        }

        internal override void OnOwnerStunned(Simulation sim, Unit owner, bool subTick) { if (Active && !CounterDeliveryActive) End(sim, owner); }
        internal override void OnOwnerKilled(Simulation sim, Unit owner) => End(sim, owner);
        internal override void CancelActive(Simulation sim, Unit caster) { if (Active) End(sim, caster); }
        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();

        internal override bool HasSnapshotState => Stage != RicardoEStage.None || EmpoweredHadMark || lastKnockbackWasCounter;

        internal override void ResetSnapshotState()
        {
            ClearActiveFields();
            AttackDir = Vector2.UnitX;
            EmpoweredHadMark = false;
            lastKnockbackWasCounter = false;
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(TargetUnitId);
            w.Write(Elapsed);
            w.Write(StageDuration);
            w.Write(AttackDir.X);
            w.Write(AttackDir.Y);
            w.Write(Empowered);
            w.Write(EmpoweredHadMark);
            w.Write(ForcedEmpowered);
            w.Write(ForcedHadMark);
            w.Write(IsCounterStrike);
            w.Write(lastKnockbackWasCounter);
            w.Write(CounterExtraStun);
            w.Write(startZone);
            w.Write(startComponent);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            Stage = (RicardoEStage)r.ReadByte();
            TargetUnitId = r.ReadInt32();
            Elapsed = r.ReadSingle();
            StageDuration = r.ReadSingle();
            AttackDir = new Vector2(r.ReadSingle(), r.ReadSingle());
            Empowered = r.ReadBoolean();
            EmpoweredHadMark = r.ReadBoolean();
            ForcedEmpowered = r.ReadBoolean();
            ForcedHadMark = r.ReadBoolean();
            IsCounterStrike = r.ReadBoolean();
            lastKnockbackWasCounter = r.ReadBoolean();
            CounterExtraStun = r.ReadSingle();
            startZone = r.ReadByte();
            startComponent = r.ReadUInt16();
            if ((byte)Stage > (byte)RicardoEStage.Strike2
                || !(Elapsed >= 0f && Elapsed <= 10f)
                || !(StageDuration >= 0f && StageDuration <= 10f)
                || !(CounterExtraStun >= 0f && CounterExtraStun <= 10f)
                || !Simulation.IsFinite(AttackDir))
                throw new InvalidDataException("Bad Ricardo E state.");
        }
    }
}
