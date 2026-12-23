using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Nanaya Shiki Q (<c>nanaya_q</c>, Seomcho·Chilya): targeted homing LVL 2 dash that strikes the
    /// enemy for Agility-scaled magical damage, brief hitstun, and light pushback, then immediately
    /// flashes through the struck target in a non-hitting pass-through dash.
    /// </summary>
    public sealed class NanayaQ : Ability
    {
        public const string Name = "nanaya_q";
        public const int CueHit = 1;

        public int CombatLevel { get; set; } = 1;
        public float CastRange { get; private set; } = 650f;
        public float DashSpeedMsMult { get; private set; } = 8.2f;
        public float DashMinSpeed { get; private set; } = 2200f;
        public float DashMaxSpeed { get; private set; } = 3600f;
        public float DashMaxDistance { get; private set; } = 800f;
        public float DashMaxDuration { get; private set; } = 0.55f;
        public float DashHitRadius { get; private set; } = 100f;
        public float CollisionRadius { get; private set; } = 95f;
        public float DamageMultiplier { get; private set; } = 2.05f;
        public float StunDuration { get; private set; } = 0f;
        public float TargetPushDistance { get; private set; } = 55f;
        public float TargetPushDuration { get; private set; } = 0.08f;
        public float PassStartBeforeTarget { get; private set; } = 40f;
        public float PassThroughDistance { get; private set; } = 320f;
        public float PassThroughDuration { get; private set; } = 0.12f;
        public float PostQWindowDuration { get; private set; } = 3.50f;

        public bool PassThroughActive { get; private set; }
        public int HitTargetId { get; private set; } = -1;
        public Vector2 HitDir { get; private set; }
        public float PostQWindowRemaining { get; internal set; }

        public NanayaE2 FollowUpE2 { get; internal set; }

        public static NanayaQ Of(Unit unit) => unit?.FindAbility<NanayaQ>();

        public static NanayaQ FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            float minSpeed = Math.Max(200f, Kv1.Float(values, "dash_min_speed", 1800f));
            float maxSpeed = Math.Max(minSpeed, Kv1.Float(values, "dash_max_speed", 5500f));
            return new NanayaQ
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 1f)),
                CastTime = Math.Max(0.02f, Kv1.Float(values, "custom_cast_time", 0.20f)),
                Cooldown = Math.Max(0.5f, Kv1.Float(values, "custom_cooldown", 7.0f)),
                CastRange = Math.Max(50f, Kv1.Float(values, "cast_range", 750f)),
                DashSpeedMsMult = Math.Max(0.5f, Kv1.Float(values, "dash_speed_ms_mult", 10.0f)),
                DashMinSpeed = minSpeed,
                DashMaxSpeed = maxSpeed,
                DashMaxDistance = Math.Max(100f, Kv1.Float(values, "dash_max_distance", 900f)),
                DashMaxDuration = Math.Max(0.05f, Kv1.Float(values, "dash_max_duration", 0.70f)),
                DashHitRadius = Math.Max(20f, Kv1.Float(values, "dash_hit_radius", 100f)),
                CollisionRadius = Math.Max(20f, Kv1.Float(values, "collision_radius", 95f)),
                DamageMultiplier = Math.Max(0f, Kv1.Float(values, "damage_multiplier", 2.05f)),
                StunDuration = Math.Max(0f, Kv1.Float(values, "stun_duration", 0f)),
                TargetPushDistance = Math.Max(0f, Kv1.Float(values, "target_push_distance", 60f)),
                TargetPushDuration = Math.Max(0f, Kv1.Float(values, "target_push_duration", 0.08f)),
                PassStartBeforeTarget = Math.Max(0f, Kv1.Float(values, "pass_start_before_target", 45f)),
                PassThroughDistance = Math.Max(20f, Kv1.Float(values, "pass_through_distance", 480f)),
                PassThroughDuration = Math.Max(0.02f, Kv1.Float(values, "pass_through_duration", 0.08f)),
                PostQWindowDuration = Math.Clamp(Kv1.Float(values, "post_q_window_duration", 3.50f), 0.5f, 10f),
            };
        }

        public override bool RequiresUnitTarget => true;
        public override float UnitCastRange => CastRange;
        public override float RangeHint => CastRange;
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override Ability AltSlotAbility(Simulation sim, Unit caster) => caster?.FindAbility<TohnoShikiQ>();

        public float RawDamage(Unit caster) => (caster?.Agility ?? 0f) * DamageMultiplier;

        public float EffectiveDashSpeed(Unit caster) =>
            Math.Clamp((caster?.CurrentMoveSpeed ?? 340f) * DashSpeedMsMult * TohnoShikiD.NanayaDashSpeedMultiplier(caster), DashMinSpeed, DashMaxSpeed);

        internal void OpenPostQWindow(Unit caster)
        {
            if (caster != null && caster.IsAlive && TohnoShikiD.HasNanayaFollowUps(caster) && PostQWindowDuration > 0f)
                PostQWindowRemaining = PostQWindowDuration;
        }

        internal void ConsumePostQWindow() => PostQWindowRemaining = 0f;

        internal Ability OverridePostQSlot(Unit caster, Ability slot)
        {
            if (slot == null || !TohnoShikiD.HasNanayaFollowUps(caster))
                return null;
            if (FollowUpE2 != null && FollowUpE2.CastFrom == slot)
            {
                if (FollowUpE2.IsActive || caster.Casting == FollowUpE2)
                    return FollowUpE2;
                if (PostQWindowRemaining > 1e-4f && TohnoShikiD.IsNanayaStance(caster))
                    return FollowUpE2;
            }
            return null;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (PostQWindowRemaining > 0f)
            {
                if (caster == null || !caster.IsAlive || !TohnoShikiD.HasNanayaFollowUps(caster))
                    PostQWindowRemaining = 0f;
                else
                    PostQWindowRemaining = Math.Max(0f, PostQWindowRemaining - dt);
            }
        }

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            target.Unit != null && sim.CanHitEnemy(caster, target.Unit, isDirect: true);

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target) =>
            target.Unit != null
            && target.Unit.IsAlive
            && sim.CanHitEnemy(caster, target.Unit, isDirect: true)
            && Vector2.Distance(caster.Position, sim.SeenPosition(caster, target.Unit)) <= DashMaxDistance;

        internal override bool IsDirectDashHitFor(DashState dash, int targetId) =>
            !PassThroughActive && dash != null && dash.TargetUnitId == targetId;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var aimPoint = caster.CastTarget.Unit != null
                ? sim.SeenPosition(caster, caster.CastTarget.Unit)
                : caster.CastTarget.Point;
            var dir = Simulation.SafeDirection(caster.Position, aimPoint, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var victim = target.Unit;
            if (victim == null || !victim.IsAlive || !sim.CanHitEnemy(caster, victim, isDirect: true))
                return;

            var seen = sim.SeenPosition(caster, victim);
            var dir = Simulation.SafeDirection(caster.Position, seen, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            caster.MoveTarget = null;
            caster.Knockback = null;

            PassThroughActive = false;
            HitTargetId = -1;
            HitDir = dir;

            var dest = victim.Position;
            if (Vector2.DistanceSquared(caster.Position, dest) <= 1f)
                dest = caster.Position + dir * 2f;

            int level = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            var dp = new DashParams
            {
                Duration = DashMaxDuration,
                HitRadius = DashHitRadius,
                ForwardRadius = 40f,
                FrontOnly = false,
                CollisionRadius = CollisionRadius,
                Level = level,
                LevelClampDelta = (sbyte)Math.Clamp(clampDelta, sbyte.MinValue, sbyte.MaxValue),
                StopOnHit = true,
                TerrainMode = DashTerrainMode.Stop,
            };
            sim.StartDash(caster, this, dest, EffectiveDashSpeed(caster), dp);
            if (caster.Dash != null)
            {
                caster.Dash.TargetUnitId = victim.Id;
                caster.Dash.TargetBehind = false;
                caster.Dash.TargetStopDistance = 0f;
                caster.Dash.MaxTrackDistance = DashMaxDistance;
            }
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            PassThroughActive ? 0f : sim.EstimateHitDamage(caster, target, RawDamage(caster), magical: true);

        protected internal override void OnDashStep(Simulation sim, Unit caster, DashState dash, Vector2 fromPos, Vector2 toPos)
        {
            if (!PassThroughActive)
                TohnoShikiD.NotifyFakeGankDashStep(sim, caster, dash, fromPos, toPos);
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            HitTargetId = target.Id;
            HitDir = Simulation.SafeDirection(caster.Position, target.Position, caster.Facing, out _);

            bool isDirect = caster.Dash != null && caster.Dash.TargetUnitId == target.Id;
            float raw = RawDamage(caster);
            float dealt = sim.ApplyMagicalDamage(caster, target, raw, isDirect: isDirect);
            bool countered = raw > 0f && sim.WasHitCountered(caster, target, dealt);
            if (!countered && dealt > 0f)
                TohnoShikiD.OnTrueTohnoSkillDamage(sim, caster, target, this, dealt);
            if (target.IsAlive && !countered)
            {
                if (StunDuration > 0f)
                    sim.ApplyModifier<StunModifier>(target, caster, StunDuration, isDirect: isDirect);
                if (target.IsAlive && TargetPushDistance > 0f && TargetPushDuration > 0f)
                    sim.ApplyKnockback(target, caster, HitDir, TargetPushDistance, TargetPushDuration, isDirect: isDirect, source: this);
            }

            bool pierced = !countered && (raw <= 0f || dealt > 0f);
            if (pierced && caster.IsAlive && !caster.IsStunned)
                OpenPostQWindow(caster);

            int selfIdx = caster.abilities.IndexOf(this);
            if (selfIdx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: target.Position, secondaryId: CueHit);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (PassThroughActive)
            {
                bool finishedCleanly = caster.IsAlive && !caster.IsStunned
                    && PostQWindowRemaining > 1e-4f
                    && (reason == DashEnd.Completed || reason == DashEnd.Duration);
                ClearState();
                if (finishedCleanly)
                    OpenPostQWindow(caster);
                return;
            }

            if (reason == DashEnd.Hit && caster.IsAlive && !caster.IsStunned && !caster.IsRooted && !caster.IsAnchored)
            {
                if (dash != null)
                    TohnoShikiD.NotifyFakeGankDashStep(sim, caster, dash, dash.From, caster.Position);
                var dir = Simulation.SafeForwardOr(HitDir, caster.Facing);
                if (sim.GetUnit(HitTargetId) is Unit hitU && PassStartBeforeTarget > 0f)
                {
                    var anchorPos = hitU.Position - dir * PassStartBeforeTarget;
                    if (sim.Nav == null || !sim.Nav.IsLoaded || sim.Nav.TraceDashSegment(caster.Position, anchorPos, out _))
                        caster.Position = anchorPos;
                }

                Simulation.Face(caster, dir, instant: true);
                var dest = caster.Position + dir * PassThroughDistance;
                float speed = PassThroughDistance / Math.Max(0.02f, PassThroughDuration);
                var passParams = new DashParams
                {
                    Duration = PassThroughDuration + Simulation.TickDt,
                    NoUnitHits = true,
                    KeepFacing = true,
                    Level = 0,
                    TerrainMode = DashTerrainMode.Stop,
                };

                PassThroughActive = true;
                HitDir = dir;
                sim.StartDash(caster, this, dest, speed, passParams);
                if (caster.Dash == null)
                    ClearState();
                return;
            }

            ClearState();
        }

        void ClearState()
        {
            PassThroughActive = false;
            HitTargetId = -1;
            HitDir = default;
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) => ClearState();
        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            ClearState();
            PostQWindowRemaining = 0f;
        }
        internal override void CancelActive(Simulation sim, Unit caster) => ClearState();
        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();

        internal override bool HasSnapshotState =>
            PassThroughActive || HitTargetId != -1 || HitDir != default || PostQWindowRemaining > 0f;

        internal override void ResetSnapshotState()
        {
            ClearState();
            PostQWindowRemaining = 0f;
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(PassThroughActive);
            w.Write(HitTargetId);
            w.Write(HitDir.X);
            w.Write(HitDir.Y);
            w.Write(PostQWindowRemaining);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            bool passActive = r.ReadBoolean();
            int hitId = r.ReadInt32();
            var dir = new Vector2(r.ReadSingle(), r.ReadSingle());
            float postQWindow = r.ReadSingle();
            if ((hitId != -1 && sim.GetUnit(hitId) == null) || !Simulation.IsFinite(dir)
                || !float.IsFinite(postQWindow) || postQWindow < 0f || postQWindow > 20f)
                throw new InvalidDataException("Bad NanayaQ state.");
            PassThroughActive = passActive;
            HitTargetId = hitId;
            HitDir = dir;
            PostQWindowRemaining = postQWindow;
        }
    }
}
