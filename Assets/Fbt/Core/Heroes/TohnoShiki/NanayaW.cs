using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum NanayaWPhase : byte
    {
        None = 0,
        Backflip = 1,
        StalkPause = 2,
        PassDash = 3,
    }

    /// <summary>
    /// Nanaya Shiki W (<c>nanaya_w</c>, Island Lord · Suwol): instant direct-only backflip
    /// jump that throws a LVL 1 knife forward mid-air (pierces buildings); on hit, teleports behind
    /// the target for a brief stalking pause, and surges through in a piercing pass-through dash
    /// (LVL 1 in Base/Satsujinki Nanaya stance, LVL 2 in Pure Nanaya).
    /// In Pure Nanaya and Satsujinki (<see cref="PassesBuildings"/>), both backflip and pass-through dash
    /// pass through buildings; in base form they stop on walls.
    /// </summary>
    public sealed class NanayaW : Ability
    {
        public const string Name = "nanaya_w";
        public const int CueBackflip = 1;
        public const int CueThrowKnife = 2;
        public const int CueTeleport = 3;
        public const int CuePassDash = 4;
        public const int CuePassHit = 5;
        public const int CueKnifeHit = 6;
        public const int CueKnifeMiss = 7;
        public const int CueBackflipLand = 8;
        public const int CuePassEnd = 9;

        public int CombatLevel { get; set; } = 1;
        public int PureNanayaCombatLevel { get; private set; } = 2;
        public float BackDistance { get; private set; } = 520f;
        public float BackSpeed { get; private set; } = 1400f;
        public float ThrowTriggerFraction { get; private set; } = 0.55f;
        public int KnifeLevel { get; private set; } = 1;
        public float KnifeRange { get; private set; } = 950f;
        public float KnifeSpeed { get; private set; } = 2000f;
        public float KnifeRadius { get; private set; } = 105f;
        public float KnifeCollisionRadius { get; private set; } = 75f;
        public float KnifeBackOffset { get; private set; } = 60f;
        public float KnifeStunDuration { get; private set; } = 0f;
        public float TeleportBehindDistance { get; private set; } = 135f;
        public float StalkPauseDuration { get; private set; } = 0.22f;
        public float PassDistance { get; private set; } = 580f;
        public float PassSpeedMsMult { get; private set; } = 6.5f;
        public float PassMinSpeed { get; private set; } = 1850f;
        public float PassMaxSpeed { get; private set; } = 3200f;
        public float PassHitRadius { get; private set; } = 135f;
        public float PassCollisionRadius { get; private set; } = 95f;
        public float PassDamageMultiplier { get; private set; } = 3.20f;
        public float PassStunDuration { get; private set; } = 0f;
        public float PostPassLock { get; private set; } = 0.12f;
        public float PostWWindowDuration { get; private set; } = 3.50f;

        public NanayaWPhase Phase { get; private set; }
        public bool KnifeThrown { get; private set; }
        public Vector2 AimDir { get; private set; } = Vector2.UnitX;
        public Vector2 BackStart { get; private set; }
        public Vector2 KnifeDir { get; private set; } = Vector2.UnitX;
        public float StalkTimer { get; private set; }
        public int StalkTargetId { get; private set; } = -1;
        public float PostWWindowRemaining { get; internal set; }

        public NanayaQ2 FollowUpQ2 { get; internal set; }

        public static NanayaW Of(Unit unit) => unit?.FindAbility<NanayaW>();
        public static bool PassesBuildings(Unit caster) => TohnoShikiD.HasPureNanayaPowers(caster);

        public static NanayaW FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            float passMinSpeed = Math.Max(200f, Kv1.Float(values, "pass_min_speed", 1850f));
            float passMaxSpeed = Math.Max(passMinSpeed, Kv1.Float(values, "pass_max_speed", 3200f));
            return new NanayaW
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 1f)),
                PureNanayaCombatLevel = Math.Max(1, (int)Kv1.Float(values, "pure_nanaya_combat_level", 2f)),
                CastTime = Math.Max(0f, Kv1.Float(values, "custom_cast_time", 0.0f)),
                Cooldown = Math.Max(0.5f, Kv1.Float(values, "custom_cooldown", 12.5f)),
                BackDistance = Math.Max(50f, Kv1.Float(values, "back_distance", 520f)),
                BackSpeed = Math.Max(200f, Kv1.Float(values, "back_speed", 1400f)),
                ThrowTriggerFraction = Math.Clamp(Kv1.Float(values, "throw_trigger_fraction", 0.55f), 0f, 1f),
                KnifeLevel = Math.Max(1, (int)Kv1.Float(values, "knife_level", 1f)),
                KnifeRange = Math.Max(100f, Kv1.Float(values, "knife_range", 950f)),
                KnifeSpeed = Math.Max(200f, Kv1.Float(values, "knife_speed", 2000f)),
                KnifeRadius = Math.Max(10f, Kv1.Float(values, "knife_radius", 105f)),
                KnifeCollisionRadius = Math.Max(10f, Kv1.Float(values, "knife_collision_radius", 75f)),
                KnifeBackOffset = Math.Max(0f, Kv1.Float(values, "knife_back_offset", 60f)),
                KnifeStunDuration = Math.Max(0f, Kv1.Float(values, "knife_stun_duration", 0f)),
                TeleportBehindDistance = Math.Max(0f, Kv1.Float(values, "teleport_behind_distance", 135f)),
                StalkPauseDuration = Math.Max(0f, Kv1.Float(values, "stalk_pause_duration", 0.22f)),
                PassDistance = Math.Max(50f, Kv1.Float(values, "pass_distance", 580f)),
                PassSpeedMsMult = Math.Max(0.5f, Kv1.Float(values, "pass_speed_ms_mult", 6.5f)),
                PassMinSpeed = passMinSpeed,
                PassMaxSpeed = passMaxSpeed,
                PassHitRadius = Math.Max(20f, Kv1.Float(values, "pass_hit_radius", 145f)),
                PassCollisionRadius = Math.Max(20f, Kv1.Float(values, "pass_collision_radius", 100f)),
                PassDamageMultiplier = Math.Max(0f, Kv1.Float(values, "pass_damage_mult", 3.20f)),
                PassStunDuration = Math.Max(0f, Kv1.Float(values, "pass_stun_duration", 0f)),
                PostPassLock = Math.Max(0f, Kv1.Float(values, "post_pass_lock", 0.12f)),
                PostWWindowDuration = Math.Clamp(Kv1.Float(values, "post_w_window_duration", 3.50f), 0.5f, 10f),
            };
        }

        public int RawCombatLevel(Unit caster) =>
            TohnoShikiD.IsPureNanaya(caster) ? PureNanayaCombatLevel : CombatLevel;

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, RawCombatLevel(caster));
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => KnifeRange;
        public override bool AimOnHudClick => true;
        public override Ability AltSlotAbility(Simulation sim, Unit caster) => caster?.FindAbility<TohnoShikiW>();

        public float RawPassDamage(Unit caster) => (caster?.Agility ?? 0f) * PassDamageMultiplier;

        public float EffectivePassSpeed(Unit caster) =>
            Math.Clamp((caster?.CurrentMoveSpeed ?? 340f) * PassSpeedMsMult * TohnoShikiD.NanayaDashSpeedMultiplier(caster), PassMinSpeed, PassMaxSpeed);

        internal override bool AffectsUnitHeight => true;
        internal override bool IsDirectOnlyActive(Unit caster) => Phase == NanayaWPhase.Backflip;

        internal override bool BlocksActions(Unit caster) => Phase == NanayaWPhase.StalkPause;

        internal void OpenPostWWindow(Unit caster)
        {
            if (caster != null && caster.IsAlive && TohnoShikiD.HasNanayaFollowUps(caster) && PostWWindowDuration > 0f)
                PostWWindowRemaining = PostWWindowDuration;
        }

        internal void ConsumePostWWindow() => PostWWindowRemaining = 0f;

        internal Ability OverridePostWSlot(Unit caster, Ability slot)
        {
            if (slot == null || !TohnoShikiD.HasNanayaFollowUps(caster))
                return null;
            if (FollowUpQ2 != null && FollowUpQ2.CastFrom == slot)
            {
                if (FollowUpQ2.IsActive || caster.Casting == FollowUpQ2)
                    return FollowUpQ2;
                if (PostWWindowRemaining > 1e-4f && TohnoShikiD.IsNanayaStance(caster))
                    return FollowUpQ2;
            }
            return null;
        }

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit)
        {
            // Pure Nanaya plays WC3 qiye1 [11] spell_slam_two, whose somersault height (+3.22 m) is baked into the clip
            // (WC3 QY_W applies 0 FlyHeight); only BaseTohno/Satsujinki use the procedural backflip lift.
            if (Phase == NanayaWPhase.Backflip && unit == owner && owner.Dash != null && BackDistance > 1f
                && !TohnoShikiD.IsPureNanaya(owner))
            {
                float u = Math.Clamp(Vector2.Distance(BackStart, owner.Position) / BackDistance, 0f, 1f);
                return Math.Max(0f, 95f * 4f * u * (1f - u));
            }
            return 0f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            caster.MoveTarget = null;
            caster.Knockback = null;

            Phase = NanayaWPhase.Backflip;
            AimDir = dir;
            BackStart = caster.Position;
            KnifeThrown = false;
            StalkTimer = 0f;
            StalkTargetId = -1;
            KnifeDir = dir;

            var dp = new DashParams
            {
                Duration = BackSpeed > 0f ? BackDistance / BackSpeed + Simulation.TickDt : 0.20f,
                NoUnitHits = true,
                KeepFacing = true,
                Level = 0,
                TerrainMode = PassesBuildings(caster) ? DashTerrainMode.PassThroughAndSettle : DashTerrainMode.Stop,
            };
            sim.StartDash(caster, this, caster.Position - dir * BackDistance, BackSpeed, dp);
            if (caster.Dash == null)
            {
                Phase = NanayaWPhase.None;
                return;
            }

            int selfIdx = caster.abilities.IndexOf(this);
            if (selfIdx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: caster.Position, secondaryId: CueBackflip);
        }

        protected internal override void OnDashStep(Simulation sim, Unit caster, DashState dash, Vector2 fromPos, Vector2 toPos)
        {
            if (Phase == NanayaWPhase.PassDash)
            {
                TohnoShikiD.NotifyFakeGankDashStep(sim, caster, dash, fromPos, toPos);
                return;
            }
            if (Phase != NanayaWPhase.Backflip || KnifeThrown)
                return;
            if (Vector2.Distance(BackStart, toPos) >= BackDistance * ThrowTriggerFraction)
                LaunchKnife(sim, caster);
        }

        void LaunchKnife(Simulation sim, Unit caster)
        {
            if (KnifeThrown) return;
            KnifeThrown = true;

            var dir = Simulation.SafeForwardOr(AimDir, caster.Facing);
            var desiredStart = caster.Position - dir * KnifeBackOffset;
            var startPos = (!PassesBuildings(caster) || sim.AreDashesBlockedByBuildings(caster)) && sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceDashSegment(caster.Position, desiredStart, out var safeStart)
                ? safeStart
                : desiredStart;

            int knifeLvl = Simulation.BoostCombatLevel(caster, KnifeLevel, out _);
            var pp = ProjectileParams.Linear(KnifeRadius, knifeLvl, destroyOnHit: true, dieWithSource: false);
            pp.CollisionRadius = KnifeCollisionRadius;
            pp.StopOnTerrain = false;

            float duration = KnifeSpeed > 0f ? KnifeRange / KnifeSpeed + Simulation.TickDt * 2f : 1f;
            sim.LaunchProjectile(caster, this, dir, KnifeSpeed, KnifeRange, duration, pp, origin: startPos);

            int selfIdx = caster.abilities.IndexOf(this);
            if (selfIdx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: caster.Position, secondaryId: CueThrowKnife);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (Phase == NanayaWPhase.Backflip)
            {
                bool finishedCleanly = caster.IsAlive && !caster.IsStunned
                    && (reason == DashEnd.Completed || reason == DashEnd.Duration);
                if (!KnifeThrown && finishedCleanly)
                {
                    LaunchKnife(sim, caster);
                }
                Phase = NanayaWPhase.None;
                if (finishedCleanly)
                {
                    int selfIdx = caster.abilities.IndexOf(this);
                    if (selfIdx >= 0)
                        sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: caster.Position, secondaryId: CueBackflipLand);
                }
            }
            else if (Phase == NanayaWPhase.PassDash)
            {
                bool finishedCleanly = (reason == DashEnd.Completed || reason == DashEnd.Duration)
                    && caster.IsAlive && !caster.IsStunned;
                if (finishedCleanly && PostPassLock > 0f)
                {
                    caster.LockRemaining = Math.Max(caster.LockRemaining, PostPassLock);
                }
                Phase = NanayaWPhase.None;
                StalkTargetId = -1;
                if (finishedCleanly)
                {
                    OpenPostWWindow(caster);
                    int selfIdx = caster.abilities.IndexOf(this);
                    if (selfIdx >= 0)
                        sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: caster.Position, secondaryId: CuePassEnd);
                }
            }
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target) => 0f;

        protected internal override void OnProjectileStep(Simulation sim, Unit source, Projectile projectile, Vector2 fromPos, Vector2 toPos)
        {
            TohnoShikiD.NotifyFakeGankProjectileStep(sim, source, projectile, fromPos, toPos);
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (source == null || target == null || !target.IsAlive)
                return;

            int selfIdx = source.abilities.IndexOf(this);

            if (projectile.Parried)
            {
                var attacker = sim.EffectiveProjectileAttacker(projectile, source);
                if (KnifeStunDuration > 0f)
                    sim.ApplyModifier<StunModifier>(target, attacker, KnifeStunDuration, isDirect: false);
                if (selfIdx >= 0)
                    sim.EmitEvent(source.Id, SimEventKind.AbilityCue, selfIdx, position: target.Position, secondaryId: CueKnifeHit);
                return;
            }

            if (!source.IsAlive || !source.IsSkillOpponent(target))
                return;

            TohnoShikiD.NotifySkillHit(sim, source, target, this);

            if (target.Kind != UnitKind.Ward && !target.IsProtected && !target.IsComboProtected)
                OpenPostWWindow(source);

            if (KnifeStunDuration > 0f)
                sim.ApplyModifier<StunModifier>(target, source, KnifeStunDuration, isDirect: false);

            if (selfIdx >= 0)
                sim.EmitEvent(source.Id, SimEventKind.AbilityCue, selfIdx, position: target.Position, secondaryId: CueKnifeHit);

            if (!CanTeleportFollowUp(source, target))
                return;

            if (source.Dash != null && source.Dash.AbilityIndex == selfIdx && Phase == NanayaWPhase.Backflip)
            {
                source.Dash = null;
                Phase = NanayaWPhase.None;
            }

            var travelDir = Simulation.SafeForwardOr(projectile.Direction, AimDir);
            var desiredBehind = target.Position + travelDir * TeleportBehindDistance;
            var behindPos = sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceDashSegment(target.Position, desiredBehind, out var safeBehind)
                ? safeBehind
                : desiredBehind;
            var finalBehind = sim.ClampBlink(source.Position, behindPos);

            var oldPos = source.Position;
            sim.DisplaceUnit(source, this);
            source.Position = finalBehind;
            source.MoveTarget = null;
            source.Knockback = null;
            sim.RecordBlink(source, oldPos);

            var toTarget = Simulation.SafeDirection(source.Position, target.Position, -travelDir, out _);
            Simulation.Face(source, toTarget, instant: true);

            Phase = NanayaWPhase.StalkPause;
            StalkTimer = 0f;
            StalkTargetId = target.Id;
            KnifeDir = toTarget;

            if (selfIdx >= 0)
                sim.EmitEvent(source.Id, SimEventKind.AbilityCue, selfIdx, position: oldPos, secondaryId: CueTeleport);
        }

        protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
        {
            if (source == null || projectile == null)
                return;
            if (reason != ProjectileEnd.Distance && reason != ProjectileEnd.Duration && reason != ProjectileEnd.Blocked)
                return;

            int selfIdx = source.abilities.IndexOf(this);
            if (selfIdx >= 0)
                sim.EmitEvent(source.Id, SimEventKind.AbilityCue, selfIdx, position: projectile.Position, secondaryId: CueKnifeMiss);
        }

        bool CanTeleportFollowUp(Unit source, Unit target)
        {
            if (!target.IsAlive || target.IsProtected || target.IsComboProtected || target.IsHiddenFromMap || target.Kind == UnitKind.Ward)
                return false;
            if (!source.IsAlive || source.IsStunned || source.IsComboAnchored || source.IsComboProtected
                || source.IsAnchored || source.IsTeleportLocked || source.Casting != null)
                return false;
            if (Phase == NanayaWPhase.StalkPause || Phase == NanayaWPhase.PassDash)
                return false;
            int selfIdx = source.abilities.IndexOf(this);
            if (source.Dash != null && (source.Dash.AbilityIndex != selfIdx || Phase != NanayaWPhase.Backflip))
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
            if (PostWWindowRemaining > 0f)
            {
                if (caster == null || !caster.IsAlive || !TohnoShikiD.HasNanayaFollowUps(caster))
                    PostWWindowRemaining = 0f;
                else
                    PostWWindowRemaining = Math.Max(0f, PostWWindowRemaining - dt);
            }

            if (Phase != NanayaWPhase.StalkPause)
                return;

            if (!caster.IsAlive || caster.IsStunned)
            {
                ClearActivePhase();
                return;
            }

            if (sim.GetUnit(StalkTargetId) is Unit t && t.IsAlive && !t.IsHiddenFromMap)
            {
                KnifeDir = Simulation.SafeDirection(caster.Position, t.Position, KnifeDir, out _);
                Simulation.Face(caster, KnifeDir, instant: true);
            }

            StalkTimer += dt;
            if (StalkTimer + 1e-5f < StalkPauseDuration)
                return;

            var dir = Simulation.SafeForwardOr(KnifeDir, caster.Facing);
            Simulation.Face(caster, dir, instant: true);
            float speed = EffectivePassSpeed(caster);
            int level = Simulation.BoostCombatLevel(caster, RawCombatLevel(caster), out int clampDelta);
            var dp = new DashParams
            {
                Duration = speed > 0f ? PassDistance / speed + Simulation.TickDt : 0.30f,
                HitRadius = PassHitRadius,
                ForwardRadius = 50f,
                FrontOnly = false,
                CollisionRadius = PassCollisionRadius,
                Level = level,
                LevelClampDelta = (sbyte)Math.Clamp(clampDelta, sbyte.MinValue, sbyte.MaxValue),
                StopOnHit = false,
                TerrainMode = PassesBuildings(caster) ? DashTerrainMode.PassThroughAndSettle : DashTerrainMode.Stop,
            };

            Phase = NanayaWPhase.PassDash;
            StalkTimer = 0f;
            sim.StartDash(caster, this, caster.Position + dir * PassDistance, speed, dp);
            if (caster.Dash == null)
            {
                ClearActivePhase();
                return;
            }

            int selfIdx = caster.abilities.IndexOf(this);
            if (selfIdx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: caster.Position, secondaryId: CuePassDash);
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            Phase == NanayaWPhase.PassDash
                ? sim.EstimateHitDamage(caster, target, RawPassDamage(caster), magical: true)
                : 0f;

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (Phase != NanayaWPhase.PassDash)
                return;

            float raw = RawPassDamage(caster);
            float dealt = sim.ApplyMagicalDamage(caster, target, raw);
            bool countered = raw > 0f && sim.WasHitCountered(caster, target, dealt);
            if (!countered && dealt > 0f)
                TohnoShikiD.OnTrueTohnoSkillDamage(sim, caster, target, this, dealt);
            if (target.IsAlive && PassStunDuration > 0f && !countered)
                sim.ApplyModifier<StunModifier>(target, caster, PassStunDuration);

            int selfIdx = caster.abilities.IndexOf(this);
            if (selfIdx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: target.Position, secondaryId: CuePassHit);
        }

        void ClearActivePhase()
        {
            Phase = NanayaWPhase.None;
            KnifeThrown = false;
            StalkTimer = 0f;
            StalkTargetId = -1;
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) => ClearActivePhase();
        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            ClearActivePhase();
            PostWWindowRemaining = 0f;
        }
        internal override void CancelActive(Simulation sim, Unit caster) => ClearActivePhase();

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (displaced == owner && source != this && Phase != NanayaWPhase.None)
                ClearActivePhase();
        }

        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();

        internal override bool HasSnapshotState =>
            Phase != NanayaWPhase.None
            || KnifeThrown
            || AimDir != Vector2.UnitX
            || BackStart != default
            || KnifeDir != Vector2.UnitX
            || StalkTimer != 0f
            || StalkTargetId != -1
            || PostWWindowRemaining > 0f;

        internal override void ResetSnapshotState()
        {
            Phase = NanayaWPhase.None;
            KnifeThrown = false;
            AimDir = Vector2.UnitX;
            BackStart = default;
            KnifeDir = Vector2.UnitX;
            StalkTimer = 0f;
            StalkTargetId = -1;
            PostWWindowRemaining = 0f;
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Phase);
            w.Write(KnifeThrown);
            w.Write(AimDir.X);
            w.Write(AimDir.Y);
            w.Write(BackStart.X);
            w.Write(BackStart.Y);
            w.Write(KnifeDir.X);
            w.Write(KnifeDir.Y);
            w.Write(StalkTimer);
            w.Write(StalkTargetId);
            w.Write(PostWWindowRemaining);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte phase = r.ReadByte();
            bool knifeThrown = r.ReadBoolean();
            var aimDir = new Vector2(r.ReadSingle(), r.ReadSingle());
            var backStart = new Vector2(r.ReadSingle(), r.ReadSingle());
            var knifeDir = new Vector2(r.ReadSingle(), r.ReadSingle());
            float stalkTimer = r.ReadSingle();
            int stalkTargetId = r.ReadInt32();
            float postWWindow = r.ReadSingle();

            if (phase > (byte)NanayaWPhase.PassDash
                || !Simulation.IsFinite(aimDir) || aimDir.LengthSquared() < 1e-6f
                || !Simulation.IsFinite(backStart)
                || !Simulation.IsFinite(knifeDir) || knifeDir.LengthSquared() < 1e-6f
                || !(stalkTimer >= 0f && stalkTimer <= 10f)
                || (stalkTargetId != -1 && sim.GetUnit(stalkTargetId) == null)
                || !float.IsFinite(postWWindow) || postWWindow < 0f || postWWindow > 20f)
            {
                throw new InvalidDataException("Bad NanayaW state.");
            }

            Phase = (NanayaWPhase)phase;
            KnifeThrown = knifeThrown;
            AimDir = Vector2.Normalize(aimDir);
            BackStart = backStart;
            KnifeDir = Vector2.Normalize(knifeDir);
            StalkTimer = stalkTimer;
            StalkTargetId = stalkTargetId;
            PostWWindowRemaining = postWWindow;
        }
    }
}
