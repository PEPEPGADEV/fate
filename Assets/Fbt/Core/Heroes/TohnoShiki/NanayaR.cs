using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum NanayaRPhase : byte
    {
        None = 0,
        KnifeFlight = 1,
        Hold = 2,
    }

    /// <summary>
    /// Nanaya Shiki R (<c>nanaya_r</c>, Sumcho·Palcheon / Gekisha·Nanaya 30-stack finisher):
    /// winds up for 0.36 s and throws a fast LVL 1 knife forward while locked in place.
    /// On hitting an enemy, deals initial magical damage and stuns them for 1.50 s, flashes directly
    /// in front of the target for a 0.94 s dramatic hold, then delivers a decisive LVL 2 pure neck-cut
    /// strike (AGI-scaled + 16% of the target's missing HP) and steps back 165 u with a brief 0.14 s recovery lock.
    /// </summary>
    public sealed class NanayaR : Ability
    {
        public const string Name = "nanaya_r";
        public const int CueThrowKnife = 1;
        public const int CueKnifeHit = 2;
        public const int CueTeleportHold = 3;
        public const int CueFinisher = 4;
        public const int CueKnifeMiss = 5;

        public int CombatLevel { get; set; } = 2;
        public int KnifeLevel { get; private set; } = 1;
        public float KnifeForwardOffset { get; private set; } = 65f;
        public float KnifeRange { get; private set; } = 1000f;
        public float KnifeSpeedMsMult { get; private set; } = 7.6f;
        public float KnifeMinSpeed { get; private set; } = 2400f;
        public float KnifeMaxSpeed { get; private set; } = 3400f;
        public float KnifeMaxDuration { get; private set; } = 1.00f;
        public float KnifeRadius { get; private set; } = 100f;
        public float KnifeCollisionRadius { get; private set; } = 75f;
        public float KnifeDamageMult { get; private set; } = 0.65f;
        public float KnifeStunDuration { get; private set; } = 1.50f;
        public float TeleportFrontDistance { get; private set; } = 46f;
        public float HoldHeightOffset { get; private set; } = 0f;
        public float HoldDuration { get; private set; } = 0.94f;
        public float HoldMaxBreakDistance { get; private set; } = 320f;
        public float FinisherDamageMult { get; private set; } = 2.35f;
        public float FinisherMissingHpPercent { get; private set; } = 16f;
        public float FinisherStunDuration { get; private set; } = 0.40f;
        public float FinisherBackDistance { get; private set; } = 165f;
        public float PostFinisherLock { get; private set; } = 0.14f;

        public NanayaRPhase Phase { get; private set; }
        public int ActiveKnifeProjectileId { get; private set; } = -1;
        public float HoldTimer { get; private set; }
        public int HoldTargetId { get; private set; } = -1;
        public Vector2 ApproachDir { get; private set; } = Vector2.UnitX;

        public static NanayaR Of(Unit unit) => unit?.FindAbility<NanayaR>();

        public static NanayaR FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            float minSpeed = Math.Max(400f, Kv1.Float(values, "knife_min_speed", 2400f));
            float maxSpeed = Math.Max(minSpeed, Kv1.Float(values, "knife_max_speed", 3400f));
            return new NanayaR
            {
                CombatLevel = Math.Max(1, (int)MathF.Round(Kv1.Float(kv, "CombatLevel", 2f))),
                CastTime = Math.Max(0.02f, Kv1.Float(values, "custom_cast_time", 0.36f)),
                Cooldown = Math.Max(0.5f, Kv1.Float(values, "custom_cooldown", 20.0f)),
                KnifeLevel = Math.Max(1, (int)MathF.Round(Kv1.Float(values, "knife_level", 1f))),
                KnifeForwardOffset = Math.Max(0f, Kv1.Float(values, "knife_forward_offset", 65f)),
                KnifeRange = Math.Max(100f, Kv1.Float(values, "knife_range", 1000f)),
                KnifeSpeedMsMult = Math.Max(0.5f, Kv1.Float(values, "knife_speed_ms_mult", 7.6f)),
                KnifeMinSpeed = minSpeed,
                KnifeMaxSpeed = maxSpeed,
                KnifeMaxDuration = Math.Max(0.10f, Kv1.Float(values, "knife_max_duration", 1.00f)),
                KnifeRadius = Math.Max(15f, Kv1.Float(values, "knife_radius", 100f)),
                KnifeCollisionRadius = Math.Max(15f, Kv1.Float(values, "knife_collision_radius", 75f)),
                KnifeDamageMult = Math.Max(0f, Kv1.Float(values, "knife_damage_mult", 0.65f)),
                KnifeStunDuration = Math.Max(0f, Kv1.Float(values, "knife_stun_duration", 1.50f)),
                TeleportFrontDistance = Math.Max(20f, Kv1.Float(values, "teleport_front_distance", 46f)),
                HoldHeightOffset = Math.Max(0f, Kv1.Float(values, "hold_height_offset", 0f)),
                HoldDuration = Math.Max(0.05f, Kv1.Float(values, "hold_duration", 0.94f)),
                HoldMaxBreakDistance = Math.Max(80f, Kv1.Float(values, "hold_max_break_distance", 320f)),
                FinisherDamageMult = Math.Max(0f, Kv1.Float(values, "finisher_damage_mult", 2.35f)),
                FinisherMissingHpPercent = Math.Max(0f, Kv1.Float(values, "finisher_missing_hp_percent", 16f)),
                FinisherStunDuration = Math.Max(0f, Kv1.Float(values, "finisher_stun_duration", 0.40f)),
                FinisherBackDistance = Math.Max(40f, Kv1.Float(values, "finisher_back_distance", 165f)),
                PostFinisherLock = Math.Max(0f, Kv1.Float(values, "post_finisher_lock", 0.14f)),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Pure;
        public override float RangeHint => KnifeRange;
        public override bool AimOnHudClick => true;
        public override Ability AltSlotAbility(Simulation sim, Unit caster) => caster?.FindAbility<TohnoShikiR>();

        public float RawKnifeDamage(Unit caster) => (caster?.Agility ?? 0f) * KnifeDamageMult;
        public float RawFinisherDamage(Unit caster) => (caster?.Agility ?? 0f) * FinisherDamageMult;
        public float RawFinisherMissingHpDamage(Unit target) =>
            target != null ? Math.Max(0f, target.MaxHealth - target.Health) * (FinisherMissingHpPercent * 0.01f) : 0f;
        public float RawFinisherTotalDamage(Unit caster, Unit target) =>
            RawFinisherDamage(caster) + RawFinisherMissingHpDamage(target);
        public float RawTotalDamage(Unit caster) => RawKnifeDamage(caster) + RawFinisherDamage(caster);

        public float EffectiveKnifeSpeed(Unit caster) =>
            Math.Clamp((caster?.CurrentMoveSpeed ?? 340f) * KnifeSpeedMsMult, KnifeMinSpeed, KnifeMaxSpeed);

        internal override bool AffectsUnitHeight => true;
        internal override bool BlocksActions(Unit caster) => Phase != NanayaRPhase.None;

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit)
        {
            if (Phase != NanayaRPhase.Hold || unit != owner || sim == null)
                return 0f;
            var target = sim.GetUnit(HoldTargetId);
            if (target == null || target == owner || !target.IsAlive)
                return 0f;
            float h = target.Knockback?.CurrentHeight ?? 0f;
            var mods = target.Modifiers;
            for (int i = 0; i < mods.Count; i++)
            {
                if (mods[i].VerticalOffset > h)
                    h = mods[i].VerticalOffset;
            }
            return h + HoldHeightOffset;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            caster.MoveTarget = null;
            caster.Knockback = null;

            bool fromHighPerch = NanayaF.Of(caster)?.Phase == NanayaFPhase.Planning;
            var desiredStart = caster.Position + dir * KnifeForwardOffset;
            var startPos = !fromHighPerch && sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceDashSegment(caster.Position, desiredStart, out var safeStart)
                ? safeStart
                : desiredStart;

            int knifeLvl = Simulation.BoostCombatLevel(caster, KnifeLevel, out _);
            var pp = ProjectileParams.Linear(KnifeRadius, knifeLvl, destroyOnHit: true, dieWithSource: false);
            pp.CollisionRadius = KnifeCollisionRadius;
            // Nanaya's knife always pierces buildings and walls cleanly.
            pp.StopOnTerrain = false;

            float speed = EffectiveKnifeSpeed(caster);
            float flightDuration = Math.Min(KnifeMaxDuration, KnifeRange / Math.Max(1f, speed) + Simulation.TickDt * 2f);
            var proj = sim.LaunchProjectile(caster, this, dir, speed, KnifeRange, flightDuration, pp, origin: startPos);

            ApproachDir = dir;
            HoldTimer = 0f;
            HoldTargetId = -1;
            if (proj != null)
            {
                Phase = NanayaRPhase.KnifeFlight;
                ActiveKnifeProjectileId = proj.Id;
            }
            else
            {
                Phase = NanayaRPhase.None;
                ActiveKnifeProjectileId = -1;
            }

            EmitCue(sim, caster, CueThrowKnife, caster.Position);
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target) =>
            sim.EstimateHitDamage(source, target, RawKnifeDamage(source), magical: true);

        protected internal override void OnProjectileStep(Simulation sim, Unit source, Projectile projectile, Vector2 fromPos, Vector2 toPos)
        {
            TohnoShikiD.NotifyFakeGankProjectileStep(sim, source, projectile, fromPos, toPos);
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (source == null || target == null || !target.IsAlive)
                return;

            bool trackedKnife = Phase == NanayaRPhase.KnifeFlight && projectile != null && projectile.Id == ActiveKnifeProjectileId;

            if (projectile != null && projectile.Parried)
            {
                if (trackedKnife) ClearActiveState();
                var attacker = sim.EffectiveProjectileAttacker(projectile, source);
                float rawParried = RawKnifeDamage(attacker);
                float dealtParried = sim.ApplyMagicalDamage(attacker, target, rawParried, isDirect: false);
                if (target.IsAlive && KnifeStunDuration > 0f && (rawParried <= 0f || !sim.WasHitCountered(attacker, target, dealtParried)))
                    sim.ApplyModifier<StunModifier>(target, attacker, KnifeStunDuration, isDirect: false);
                EmitCue(sim, source, CueKnifeHit, target.Position);
                return;
            }

            if (!source.IsAlive || target == source || target.Team == source.Team)
            {
                if (trackedKnife) ClearActiveState();
                return;
            }

            float raw = RawKnifeDamage(source);
            float dealt = sim.ApplyMagicalDamage(source, target, raw, isDirect: false);
            bool countered = raw > 0f && sim.WasHitCountered(source, target, dealt);
            if (!countered && dealt > 0f)
                TohnoShikiD.OnTrueTohnoSkillDamage(sim, source, target, this, dealt);
            if (target.IsAlive && KnifeStunDuration > 0f && !countered)
                sim.ApplyModifier<StunModifier>(target, source, KnifeStunDuration, isDirect: false);

            EmitCue(sim, source, CueKnifeHit, target.Position);

            if (!trackedKnife || countered || !CanStartHold(source, target))
            {
                if (trackedKnife) ClearActiveState();
                return;
            }

            // If thrown from a NanayaF wall/roof perch, cleanly release F onto its short cancel cooldown as R teleports down.
            NanayaF.Of(source)?.CancelForFollowUp(sim, source, applyCancelCooldown: true);

            var travelDir = Simulation.SafeForwardOr(projectile.Direction, ApproachDir);
            var desiredFront = target.Position - travelDir * TeleportFrontDistance;
            var frontPos = ResolveSafeTeleportPos(sim, source.Position, target.Position, desiredFront);

            var oldPos = source.Position;
            sim.DisplaceUnit(source, this);
            source.Position = frontPos;
            source.MoveTarget = null;
            source.Knockback = null;
            sim.RecordBlink(source, oldPos);

            var toTarget = Simulation.SafeDirection(source.Position, target.Position, travelDir, out _);
            Simulation.Face(source, toTarget, instant: true);

            Phase = NanayaRPhase.Hold;
            ActiveKnifeProjectileId = -1;
            HoldTimer = 0f;
            HoldTargetId = target.Id;
            ApproachDir = toTarget;

            EmitCue(sim, source, CueTeleportHold, oldPos);
        }

        protected internal override bool OnProjectileParried(Simulation sim, Unit source, Projectile projectile, Unit parrier)
        {
            if (Phase == NanayaRPhase.KnifeFlight && projectile != null && projectile.Id == ActiveKnifeProjectileId)
                ClearActiveState();
            return false;
        }

        protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
        {
            if (source == null || projectile == null)
                return;

            bool trackedKnife = Phase == NanayaRPhase.KnifeFlight && projectile.Id == ActiveKnifeProjectileId;
            if (trackedKnife && reason != ProjectileEnd.Hit)
                ClearActiveState();

            if (reason == ProjectileEnd.Distance || reason == ProjectileEnd.Duration || reason == ProjectileEnd.Blocked)
                EmitCue(sim, source, CueKnifeMiss, projectile.Position);
        }

        bool CanStartHold(Unit source, Unit target)
        {
            if (!target.IsAlive || target.IsProtected || target.IsComboProtected || target.IsComboAnchored
                || target.IsHiddenFromMap || target.Kind == UnitKind.Ward)
                return false;
            if (!source.IsAlive || source.IsStunned || source.IsComboAnchored || source.IsComboProtected
                || source.IsAnchored || source.IsTeleportLocked || source.Casting != null || source.Dash != null)
                return false;
            if (source.HasModifierActionBlocker)
                return false;
            for (int i = 0; i < source.abilities.Count; i++)
            {
                var ab = source.abilities[i];
                if (ab != this && ab.BlocksActions(source))
                    return false;
            }
            return true;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (Phase == NanayaRPhase.None)
                return;

            if (!caster.IsAlive || caster.IsStunned || caster.IsHiddenFromMap)
            {
                ClearActiveState();
                return;
            }

            if (Phase == NanayaRPhase.KnifeFlight)
            {
                if (!HasActiveProjectile(sim, ActiveKnifeProjectileId))
                    ClearActiveState();
                return;
            }

            if (Phase == NanayaRPhase.Hold)
                StepHold(sim, caster, dt);
        }

        void StepHold(Simulation sim, Unit caster, float dt)
        {
            var target = sim.GetUnit(HoldTargetId);
            if (target == null || !target.IsAlive || target.IsHiddenFromMap || target.IsProtected || target.IsComboProtected)
            {
                ClearActiveState();
                return;
            }

            float dist = Vector2.Distance(caster.Position, target.Position);
            if (dist > HoldMaxBreakDistance + target.ExtraHullRadius)
            {
                ClearActiveState();
                return;
            }

            var toTarget = Simulation.SafeDirection(caster.Position, target.Position, ApproachDir, out _);
            ApproachDir = toTarget;
            Simulation.Face(caster, toTarget, instant: true);

            HoldTimer += dt;
            if (HoldTimer + 1e-5f < HoldDuration)
                return;

            ExecuteFinisher(sim, caster, target, toTarget);
        }

        void ExecuteFinisher(Simulation sim, Unit caster, Unit target, Vector2 toTarget)
        {
            var targetPos = target.Position;
            int attackLvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            float raw = RawFinisherTotalDamage(caster, target);

            if (sim.CanHitEnemy(caster, target, isDirect: true))
            {
                var def = sim.ResolveDefense(target, attackLvl, toTarget, caster.Position, canParry: false, out _, targetPos,
                    blockedDamage: sim.EstimateHitDamage(caster, target, raw, magical: false),
                    attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                if (def != DefenseResult.Blocked && def != DefenseResult.Parried)
                {
                    float dealt = sim.ApplyDamage(caster, target, raw, isDirect: true);
                    bool countered = raw > 0f && sim.WasHitCountered(caster, target, dealt);
                    if (!countered && dealt > 0f)
                        TohnoShikiD.OnTrueTohnoSkillDamage(sim, caster, target, this, dealt);
                    if (target.IsAlive && FinisherStunDuration > 0f && !countered)
                        sim.ApplyModifier<StunModifier>(target, caster, FinisherStunDuration, isDirect: true);
                }
            }

            if (caster.IsAlive && !caster.IsStunned && !caster.IsRooted && !caster.IsAnchored && !caster.IsTeleportLocked)
            {
                var desiredBack = targetPos - toTarget * FinisherBackDistance;
                var backPos = ResolveSafeTeleportPos(sim, caster.Position, targetPos, desiredBack);
                var oldPos = caster.Position;
                caster.Position = backPos;
                caster.MoveTarget = null;
                caster.Knockback = null;
                sim.RecordBlink(caster, oldPos);
                Simulation.Face(caster, toTarget, instant: true);
            }

            if (caster.IsAlive && !caster.IsStunned && PostFinisherLock > 0f)
                caster.LockRemaining = Math.Max(caster.LockRemaining, PostFinisherLock);

            ClearActiveState();
            EmitCue(sim, caster, CueFinisher, targetPos);
        }

        static Vector2 ResolveSafeTeleportPos(Simulation sim, Vector2 casterPos, Vector2 anchorPos, Vector2 desired)
        {
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                var pos = sim.Nav.TraceDashSegment(anchorPos, desired, out var safe) ? desired : safe;
                return sim.Nav.IsWalkablePoint(pos.X, pos.Y) ? pos : sim.Nav.SettleDashPosition(pos, anchorPos);
            }
            return sim.ClampBlink(casterPos, desired);
        }

        static bool HasActiveProjectile(Simulation sim, int projectileId)
        {
            if (projectileId < 0 || sim == null) return false;
            var projs = sim.Projectiles;
            for (int i = 0; i < projs.Count; i++)
            {
                if (projs[i].Id == projectileId && !projs[i].Parried)
                    return true;
            }
            return false;
        }

        void ClearActiveState()
        {
            Phase = NanayaRPhase.None;
            ActiveKnifeProjectileId = -1;
            HoldTimer = 0f;
            HoldTargetId = -1;
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) => ClearActiveState();
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ClearActiveState();
        internal override void CancelActive(Simulation sim, Unit caster) => ClearActiveState();

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (displaced == owner && source != this && Phase != NanayaRPhase.None)
                ClearActiveState();
        }

        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();

        internal override bool HasSnapshotState =>
            Phase != NanayaRPhase.None
            || ActiveKnifeProjectileId != -1
            || HoldTimer != 0f
            || HoldTargetId != -1
            || ApproachDir != Vector2.UnitX;

        internal override void ResetSnapshotState()
        {
            Phase = NanayaRPhase.None;
            ActiveKnifeProjectileId = -1;
            HoldTimer = 0f;
            HoldTargetId = -1;
            ApproachDir = Vector2.UnitX;
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Phase);
            w.Write(ActiveKnifeProjectileId);
            w.Write(HoldTimer);
            w.Write(HoldTargetId);
            w.Write(ApproachDir.X);
            w.Write(ApproachDir.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte phaseRaw = r.ReadByte();
            int projId = r.ReadInt32();
            float holdTimer = r.ReadSingle();
            int holdTargetId = r.ReadInt32();
            var dir = new Vector2(r.ReadSingle(), r.ReadSingle());

            if (phaseRaw > (byte)NanayaRPhase.Hold
                || projId < -1
                || !float.IsFinite(holdTimer) || holdTimer < 0f || holdTimer > 10f
                || (holdTargetId != -1 && sim.GetUnit(holdTargetId) == null)
                || !Simulation.IsFinite(dir) || dir.LengthSquared() <= 1e-6f)
            {
                throw new InvalidDataException("Bad NanayaR state.");
            }

            Phase = (NanayaRPhase)phaseRaw;
            ActiveKnifeProjectileId = projId;
            HoldTimer = holdTimer;
            HoldTargetId = holdTargetId;
            ApproachDir = Vector2.Normalize(dir);
        }

        internal override void ValidateSnapshotState(Unit caster)
        {
            if ((byte)Phase > (byte)NanayaRPhase.Hold
                || ActiveKnifeProjectileId < -1
                || !float.IsFinite(HoldTimer) || HoldTimer < 0f || HoldTimer > 10f
                || !Simulation.IsFinite(ApproachDir) || ApproachDir.LengthSquared() <= 1e-6f)
            {
                throw new InvalidDataException("Bad NanayaR state.");
            }
        }
    }
}
