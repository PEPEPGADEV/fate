using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum LeiHengComboStage : byte { None = 0, Rush = 1, FlurryPass = 2, FlurryPause = 3, ReIgnite = 4, AerialBlitz = 5, FinisherHold = 6 }

    /// <summary>
    /// Lei Heng G combo (lei_heng_combo — Savage Tigerslayer's Perfected Flurry of Blades [超絕猛虎殺擊亂斬]):
    /// Requires Lei Heng's personal relic and is once-per-round in round matches.
    /// 0.65 s anchored crouch windup igniting 1 golden Mang ring on his Podao, reloading a full Savage cylinder,
    /// and launching an LVL 3 rush up to 1400 u. Capturing an enemy Hero locks them in place through 5 rapid
    /// non-lethal zig-zag Savage slashes (clamping victim HP >= 1), pauses 360 u in front for a 0.55 s re-ignition
    /// crouch, and finishes with an airborne 6th-coin blitz cleaving for lethal damage + Tremor - Scorch detonation.
    /// </summary>
    public sealed class LeiHengCombo : Ability
    {
        public const string Name = "lei_heng_combo";
        const float ReIgniteStandOff = 820f;
        const float BlitzLandStandOff = 195f;
        const float BlitzArcHeight = 235f;
        const float DefaultPreyDuration = 6.5f;
        const float DefaultPreyAmpPct = 12f;
        // Exact reference 5-coin beat timings (Pause poise/crouch -> snappy Pass dash + frozen strike follow-through):
        //   Coin 1: Overhead Mang raise (0.30s)       -> Downward chop lunge + freeze (0.52s, dash 0..0.28)
        //   Coin 2: Low thruster coil (0.09s)         -> Left->Far Right pass-through + freeze (0.54s, dash 0..0.32)
        //   Coin 3: Predatory shoulder crouch (0.28s) -> Colossal crescent pass-through Right->Far Left + freeze (0.56s, dash 0..0.33)
        //   Coin 4: Low sprinter crouch (0.40s)       -> Rising jet pass-through Left->Far Right + freeze (0.56s, dash 0..0.33)
        //   Coin 5: Low coil (0.10s)                  -> Slash (0..0.16) -> deep point (0.16..0.42) -> cannon blast far away (0.42..0.68) -> skid freeze (0.68..1.0) (0.96s)
        static readonly float[] CoinPauseDurations = { 0.30f, 0.09f, 0.28f, 0.40f, 0.10f };
        static readonly float[] CoinPassDurations = { 0.52f, 0.54f, 0.56f, 0.56f, 0.96f };
        internal static readonly float[] CoinDashEndProgress = { 0.28f, 0.32f, 0.33f, 0.33f, 0.68f };
        static readonly float[] CoinHitProgress = { 0.22f, 0.11f, 0.17f, 0.16f, 0.50f };

        public int CombatLevel { get; set; } = 3;
        public float RushDistance { get; private set; } = 1400f;
        public float RushSpeed { get; private set; } = 4200f;
        public float HitRadius { get; private set; } = 125f;
        public float CollisionRadius { get; private set; } = 110f;
        public int PassCount { get; private set; } = 5;
        public float PassDuration { get; private set; } = 0.56f;
        public float PassPause { get; private set; } = 0.36f;
        public float PassOvershoot { get; private set; } = 540f;
        public float PassDamageMultiplier { get; private set; } = 1.45f;
        public float ReIgniteDuration { get; private set; } = 0.88f;
        public float BlitzDuration { get; private set; } = 0.56f;
        public float BlitzOvershoot { get; private set; } = 195f;
        public float FinisherDamageMultiplier { get; private set; } = 6.2f;
        public float FinisherHoldDuration { get; private set; } = 1.15f;
        public float FinisherKnockbackDistance { get; private set; } = 520f;
        public float FinisherKnockbackDuration { get; private set; } = 0.42f;
        public float FinisherKnockbackHeight { get; private set; } = 145f;
        public int PassBurnStacks { get; private set; } = 2;
        public int PassTremorStacks { get; private set; } = 1;
        public int FinisherBurnStacks { get; private set; } = 4;

        public LeiHengComboStage Stage { get; private set; } = LeiHengComboStage.None;
        public float StageRemaining { get; private set; }
        public float StageDuration { get; private set; }
        public int VictimId { get; private set; } = -1;
        public Vector2 VictimAnchor { get; private set; }
        public Vector2 RushDirection { get; private set; }
        public Vector2 StageStartPos { get; private set; }
        public Vector2 StageEndPos { get; private set; }
        public int PassIndex { get; private set; }
        public bool PassHitApplied { get; private set; }
        public byte OriginZone { get; private set; }
        public bool UsedThisRound { get; internal set; }
        public long LastPassTick { get; private set; } = -1;
        public long LastReIgniteTick { get; private set; } = -1;
        public long LastFinisherTick { get; private set; } = -1;
        public int LastFinisherVictimId { get; private set; } = -1;
        public bool LastFinisherLethal { get; private set; }
        public Vector2 LastFinisherPos { get; private set; }

        public bool Active => Stage != LeiHengComboStage.None;
        public bool Protected => Stage >= LeiHengComboStage.FlurryPass;
        public float StageProgress => StageDuration > 1e-4f ? Math.Clamp(1f - StageRemaining / StageDuration, 0f, 1f) : 1f;

        public static LeiHengCombo Of(Unit unit) => unit?.FindAbility<LeiHengCombo>();

        public static LeiHengCombo FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            return new LeiHengCombo
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 3f)),
                CastTime = Kv1.Float(v, "custom_cast_time", 0.72f),
                Cooldown = Kv1.Float(v, "custom_cooldown", 110.0f),
                RushDistance = Kv1.Float(v, "rush_distance", 1400f),
                RushSpeed = Kv1.Float(v, "rush_speed", 4200f),
                HitRadius = Kv1.Float(v, "hit_radius", 125f),
                CollisionRadius = Kv1.Float(v, "collision_radius", 110f),
                PassCount = Math.Clamp((int)Kv1.Float(v, "pass_count", 5f), 1, 12),
                PassDuration = Kv1.Float(v, "pass_duration", 0.56f),
                PassPause = Kv1.Float(v, "pass_pause", 0.36f),
                PassOvershoot = Kv1.Float(v, "pass_overshoot", 540f),
                PassDamageMultiplier = Kv1.Float(v, "pass_damage_multiplier", 1.45f),
                ReIgniteDuration = Kv1.Float(v, "reignite_duration", 0.88f),
                BlitzDuration = Kv1.Float(v, "blitz_duration", 0.56f),
                BlitzOvershoot = Kv1.Float(v, "blitz_overshoot", 195f),
                FinisherDamageMultiplier = Kv1.Float(v, "finisher_damage_multiplier", 6.2f),
                FinisherHoldDuration = Kv1.Float(v, "finisher_hold_duration", 1.15f),
                FinisherKnockbackDistance = Kv1.Float(v, "finisher_knockback_distance", 520f),
                FinisherKnockbackDuration = Kv1.Float(v, "finisher_knockback_duration", 0.42f),
                FinisherKnockbackHeight = Kv1.Float(v, "finisher_knockback_height", 145f),
                PassBurnStacks = Math.Max(0, (int)Kv1.Float(v, "pass_burn_stacks", 2f)),
                PassTremorStacks = Math.Max(0, (int)Kv1.Float(v, "pass_tremor_stacks", 1f)),
                FinisherBurnStacks = Math.Max(0, (int)Kv1.Float(v, "finisher_burn_stacks", 4f)),
            };
        }

        public override bool IsCombo => true;
        public override int BaseCombatLevel => CombatLevel;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => RushDistance;
        public override bool AimOnHudClick => true;
        internal override bool AffectsUnitHeight => true;
        internal override bool AllowsDashWhileComboAnchored => true;

        public override int EffectiveCombatLevel(Unit caster)
        {
            if (caster == null) return CombatLevel;
            int extBonus = caster.CombatLevelBonus - (MangModifier.Of(caster)?.CombatLevelBonus ?? 0);
            return CombatLevel >= 1 && CombatLevel <= 5 && extBonus != 0 ? Math.Clamp(CombatLevel + extBonus, 1, 5) : CombatLevel;
        }

        public override bool IsLocked(Simulation sim, Unit caster) =>
            sim != null && sim.Rounds.Enabled && (caster == null || !caster.HasItem(ItemId.LeiHengRelic));
        public override bool IsExhausted(Simulation sim, Unit caster) =>
            sim != null && sim.Rounds.Enabled && !sim.Wtf && UsedThisRound;
        internal override void ResetRoundUsage() => UsedThisRound = false;
        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            !Active && (!sim.Rounds.Enabled || (caster.HasItem(ItemId.LeiHengRelic) && (!UsedThisRound || sim.Wtf)));

        internal override bool BlocksActions(Unit caster) => Active;
        internal override bool BlocksOrder(Unit caster, Order order) => Active;
        internal override bool IsComboProtectedActive(Unit caster) => Protected;
        internal override bool GrantsFreePathingActive(Unit caster) => Protected;
        internal override bool IsComboAnchoredActive(Unit caster) => Active || (caster != null && caster.IsAlive && caster.Casting == this);
        internal override bool RevealsOwnerToEnemiesActive(Unit caster) => Active || (caster != null && caster.IsAlive && caster.Casting == this);
        internal override bool BlocksTargetKnockback(Unit owner, Unit target) =>
            Protected && Stage < LeiHengComboStage.FinisherHold && VictimId >= 0 && target != null && target.Id == VictimId;

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit)
        {
            if (unit != owner || Stage != LeiHengComboStage.AerialBlitz) return 0f;
            // Sleek ~38-deg forward parabolic leap arc (235 u apex across 625 u forward span, peaking at p=0.44).
            float t = MathF.Pow(StageProgress, 0.86f);
            return BlitzArcHeight * 4f * t * (1f - t);
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            RushDirection = dir;
            OriginZone = ResolveZone(sim, caster.Position);
            caster.Knockback = null;
            caster.MoveTarget = null;
            CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
            SyncComboMang(sim, caster, active: true);
            LeiHengD.Of(caster)?.LoadFullCylinder(caster, LeiHengAmmoKind.Savage);
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster) => EndCombo(sim, caster);
        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster) { }

        protected internal override void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false)
        {
            if (!startCooldown) CooldownRemaining = 0f;
            else if (beforeCastStart) CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (sim.Rounds.Enabled && !sim.Wtf) UsedThisRound = true;
            CooldownRemaining = sim.Wtf ? 0f : Math.Max(0f, EffectiveCooldown(caster) - CastTimeFor(caster));

            var fallback = RushDirection.LengthSquared() > 1e-6f ? RushDirection : caster.Facing;
            var dir = Simulation.SafeDirection(caster.Position, target.Point, fallback, out _);
            Simulation.Face(caster, dir, instant: true);
            RushDirection = dir;
            OriginZone = ResolveZone(sim, caster.Position);

            SyncComboMang(sim, caster, active: true);
            LeiHengD.Of(caster)?.LoadFullCylinder(caster, LeiHengAmmoKind.Savage);

            VictimId = -1;
            PassIndex = 0;
            PassHitApplied = false;
            float speed = Math.Max(1f, RushSpeed);
            float rushDur = RushDistance / speed + 0.1f;
            EnterStage(LeiHengComboStage.Rush, rushDur);

            var dp = new DashParams
            {
                Duration = rushDur, HitRadius = HitRadius, ForwardRadius = -1f, CollisionRadius = CollisionRadius,
                Level = EffectiveCombatLevel(caster), StopOnHit = false, TerrainMode = DashTerrainMode.Slide,
            };
            caster.Knockback = null;
            sim.StartDash(caster, this, caster.Position + dir * RushDistance, speed, dp);
            if (caster.Dash == null) EndCombo(sim, caster);
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, LeiHengD.AttackPower(caster) * (PassDamageMultiplier * 2.5f), magical: true);

        protected internal override void OnAttackBlockedByDefense(Simulation sim, Unit caster, Unit defender, float estimatedDamage, bool parried) =>
            LeiHengD.TryDealUnbreakableChip(sim, caster, defender, LeiHengD.AttackPower(caster) * (PassDamageMultiplier * 2.5f), LeiHengAmmoKind.Savage);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (Stage != LeiHengComboStage.Rush || VictimId >= 0) return;

            var d = LeiHengD.Of(caster);
            if (target == caster || target.Kind != UnitKind.Hero)
            {
                sim.ApplyMagicalDamage(caster, target, LeiHengD.AttackPower(caster) * (PassDamageMultiplier * 2.5f));
                if (target != caster)
                    sim.EmitEvent(caster.Id, SimEventKind.DashHit, caster.Dash?.AbilityIndex ?? caster.abilities.IndexOf(this),
                        position: target.Position, secondaryId: target.Id);
                if (target != caster && target.IsAlive)
                {
                    d?.ApplyBurn(sim, caster, target, PassBurnStacks);
                    d?.AddTremor(sim, caster, target, PassTremorStacks);
                }
                if (target == caster) EndCombo(sim, caster);
                return;
            }
            if (!target.IsAlive) { EndCombo(sim, caster); return; }

            sim.EmitEvent(caster.Id, SimEventKind.DashHit, caster.Dash?.AbilityIndex ?? caster.abilities.IndexOf(this),
                position: target.Position, secondaryId: target.Id);
            RushDirection = Simulation.SafeForwardOr(caster.Facing, RushDirection);
            VictimId = target.Id;
            VictimAnchor = target.Position;
            PassIndex = 0;
            PassHitApplied = false;

            if (caster.Dash != null) sim.EndDash(caster, DashEnd.Hit);
            caster.MoveTarget = null;
            caster.Knockback = null;
            ApplyComboHold(sim, caster, target);
            ApplyPreyToVictim(sim, caster, target);
            // Position cleanly in front of victim along -RushDirection for Coin 1's iconic 1H overhead Mang raise!
            caster.Position = ClampOnRay(sim, VictimAnchor, -RushDirection, 280f, OriginZone);
            Simulation.Face(caster, Simulation.SafeDirection(caster.Position, VictimAnchor, RushDirection, out _), instant: true);
            EnterCoinPause(sim, caster);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (Stage == LeiHengComboStage.Rush && VictimId < 0) EndCombo(sim, caster);
        }

        internal override void StepAlways(Simulation sim, Unit caster)
        {
            // Suspend Burn DoT & Tremor expiry while pinned so a 1 HP victim never dies before Coin 6 lands.
            if (Stage < LeiHengComboStage.FlurryPass || Stage > LeiHengComboStage.AerialBlitz || VictimId < 0) return;
            var victim = sim.GetUnit(VictimId);
            if (victim == null || !victim.IsAlive) return;
            if (LeiHengBurnModifier.Of(victim) is LeiHengBurnModifier burn)
            {
                burn.TickAccum = 0f;
                burn.Remaining = Math.Max(burn.Remaining, burn.TotalDuration);
            }
            if (TremorModifier.Of(victim) is TremorModifier tremor)
                tremor.Remaining = Math.Max(tremor.Remaining, tremor.TotalDuration);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!Active) return;
            if (!caster.IsAlive) { EndCombo(sim, caster); return; }

            if (Stage == LeiHengComboStage.Rush)
            {
                if (caster.Dash == null || caster.Dash.AbilityIndex != caster.abilities.IndexOf(this)) EndCombo(sim, caster);
                else StageRemaining = Math.Max(0f, StageRemaining - dt);
                return;
            }

            caster.MoveTarget = null;
            caster.Knockback = null;

            var victim = VictimId >= 0 ? sim.GetUnit(VictimId) : null;
            if (Stage < LeiHengComboStage.FinisherHold)
            {
                if (victim == null || !victim.IsAlive) { EndCombo(sim, caster); return; }
                VictimAnchor = victim.Position;
                KeepVictimHeld(sim, victim);
            }

            StageRemaining = Math.Max(0f, StageRemaining - dt);
            float progress = StageProgress;

            if (Stage == LeiHengComboStage.FlurryPass)
            {
                var axis = Simulation.SafeForwardOr(RushDirection, Vector2.UnitX);
                if (PassIndex == 4)
                {
                    // Coin 5: snap into deep slash (0..0.16) -> freeze deep point (0.16..0.42) -> cannon blast pass-through far away (0.42..0.68) -> freeze skid (0.68..1.0)!
                    var midPoint = ClampOnRay(sim, VictimAnchor, axis, 185f, OriginZone);
                    if (progress < 0.16f)
                        caster.Position = Vector2.Lerp(StageStartPos, midPoint, SmoothStep01(progress / 0.16f));
                    else if (progress < 0.42f)
                        caster.Position = midPoint;
                    else if (progress < 0.68f)
                        caster.Position = Vector2.Lerp(midPoint, StageEndPos, SmoothStep01((progress - 0.42f) / 0.26f));
                    else
                        caster.Position = StageEndPos;
                    Simulation.Face(caster, -axis, instant: true);
                }
                else
                {
                    float dashEnd = PassIndex < CoinDashEndProgress.Length ? CoinDashEndProgress[PassIndex] : 0.33f;
                    float moveU = progress < dashEnd ? SmoothStep01(progress / dashEnd) : 1f;
                    caster.Position = Vector2.Lerp(StageStartPos, StageEndPos, moveU);
                    var moveFace = PassIndex == 2 ? -axis : axis;
                    Simulation.Face(caster, Simulation.SafeDirection(StageStartPos, StageEndPos, moveFace, out _), instant: true);
                }
                float hitP = PassIndex < CoinHitProgress.Length ? CoinHitProgress[PassIndex] : 0.20f;
                if (!PassHitApplied && progress >= hitP)
                {
                    ApplyPassHit(sim, caster, victim);
                    if (!victim.IsAlive) { EndCombo(sim, caster); return; }
                }
            }
            else if (Stage == LeiHengComboStage.AerialBlitz)
            {
                // Explosive forward launch off the sprinter crouch sweeping across 6.25 m into the 1.95 m front-of-victim guillotine!
                float horizU = 1f - MathF.Pow(1f - progress, 1.32f);
                caster.Position = Vector2.Lerp(StageStartPos, StageEndPos, horizU);
                Simulation.Face(caster, Simulation.SafeDirection(caster.Position, VictimAnchor, RushDirection, out _), instant: true);
            }

            if (StageRemaining > 1e-4f) return;

            switch (Stage)
            {
                case LeiHengComboStage.FlurryPass:
                    caster.Position = StageEndPos;
                    if (!PassHitApplied)
                    {
                        ApplyPassHit(sim, caster, victim);
                        if (!victim.IsAlive) { EndCombo(sim, caster); return; }
                    }
                    PassIndex++;
                    Simulation.Face(caster, Simulation.SafeDirection(caster.Position, VictimAnchor, -Simulation.SafeForward(caster), out _), instant: true);
                    if (PassIndex < PassCount) EnterCoinPause(sim, caster);
                    else EnterReIgnite(sim, caster);
                    break;
                case LeiHengComboStage.FlurryPause:
                    LaunchFlurryPass(sim, caster);
                    break;
                case LeiHengComboStage.ReIgnite:
                    LaunchAerialBlitz(sim, caster);
                    break;
                case LeiHengComboStage.AerialBlitz:
                    caster.Position = StageEndPos;
                    Simulation.Face(caster, Simulation.SafeDirection(caster.Position, VictimAnchor, RushDirection, out _), instant: true);
                    // Transition to FinisherHold BEFORE ResolveFinisher so BlocksTargetKnockback is released for non-lethal knockback!
                    EnterStage(LeiHengComboStage.FinisherHold, FinisherHoldDuration);
                    ResolveFinisher(sim, caster, victim);
                    break;
                case LeiHengComboStage.FinisherHold:
                    EndCombo(sim, caster);
                    break;
            }
        }

        static float SmoothStep01(float t)
        {
            t = Math.Clamp(t, 0f, 1f);
            return t * t * (3f - 2f * t);
        }

        void EnterCoinPause(Simulation sim, Unit caster)
        {
            var axis = Simulation.SafeForwardOr(RushDirection, Vector2.UnitX);
            var desiredFace = (PassIndex == 2 || PassIndex == 4) ? -axis : axis;
            StageStartPos = StageEndPos = caster.Position;
            Simulation.Face(caster, Simulation.SafeDirection(caster.Position, VictimAnchor, desiredFace, out _), instant: true);
            float dur = PassIndex < CoinPauseDurations.Length ? CoinPauseDurations[PassIndex] : PassPause;
            EnterStage(LeiHengComboStage.FlurryPause, dur);
        }

        void LaunchFlurryPass(Simulation sim, Unit caster)
        {
            var axis = Simulation.SafeForwardOr(RushDirection, Vector2.UnitX);
            float farDist = Math.Max(340f, PassOvershoot);
            StageStartPos = caster.Position;
            Vector2 faceDir;
            switch (PassIndex)
            {
                case 0: // Coin 1: Grounded downward chop stepping close in front of victim (-axis * 125)
                    StageEndPos = ClampOnRay(sim, VictimAnchor, -axis, 125f, OriginZone);
                    faceDir = axis;
                    break;
                case 1: // Coin 2: Explosive pass-through dash Close Left -> Far Right (+axis * 540)
                    StageEndPos = ClampOnRay(sim, VictimAnchor, axis, farDist, OriginZone);
                    faceDir = axis;
                    break;
                case 2: // Coin 3: Colossal crescent pass-through Far Right -> Far Left (-axis * 480)
                    StageEndPos = ClampOnRay(sim, VictimAnchor, -axis, Math.Max(320f, farDist - 60f), OriginZone);
                    faceDir = -axis;
                    break;
                case 3: // Coin 4: Low rising jet-slash pass-through Far Left -> Far Right (+axis * 540)
                    StageEndPos = ClampOnRay(sim, VictimAnchor, axis, farDist, OriginZone);
                    faceDir = axis;
                    break;
                default: // Coin 5: Stepping slash -> frozen horizontal point -> crescent blast pass-through far away to ReIgnite (-axis * 740)
                {
                    var farNeg = ClampOnRay(sim, VictimAnchor, -axis, ReIgniteStandOff, OriginZone);
                    var farPos = ClampOnRay(sim, VictimAnchor, axis, ReIgniteStandOff, OriginZone);
                    float dNeg = Vector2.Distance(farNeg, VictimAnchor);
                    float dPos = Vector2.Distance(farPos, VictimAnchor);
                    StageEndPos = (dNeg >= 420f || dNeg >= dPos - 120f) ? farNeg : farPos;
                    faceDir = -axis;
                    break;
                }
            }
            PassHitApplied = false;
            Simulation.Face(caster, faceDir, instant: true);
            float dur = PassIndex < CoinPassDurations.Length ? CoinPassDurations[PassIndex] : PassDuration;
            EnterStage(LeiHengComboStage.FlurryPass, dur);
        }

        void EnterReIgnite(Simulation sim, Unit caster)
        {
            var crouchPos = caster.Position;
            if (Vector2.DistanceSquared(crouchPos, VictimAnchor) < 220f * 220f)
            {
                var axis = Simulation.SafeForwardOr(RushDirection, Vector2.UnitX);
                var neg = ClampOnRay(sim, VictimAnchor, -axis, ReIgniteStandOff, OriginZone);
                var pos = ClampOnRay(sim, VictimAnchor, axis, ReIgniteStandOff, OriginZone);
                crouchPos = Vector2.DistanceSquared(neg, VictimAnchor) >= Vector2.DistanceSquared(pos, VictimAnchor) ? neg : pos;
            }
            caster.Position = StageStartPos = StageEndPos = crouchPos;
            Simulation.Face(caster, Simulation.SafeDirection(crouchPos, VictimAnchor, RushDirection, out _), instant: true);
            LastReIgniteTick = sim.Tick;
            EnterStage(LeiHengComboStage.ReIgnite, ReIgniteDuration);
        }

        void LaunchAerialBlitz(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, VictimAnchor, RushDirection, out _);
            float standOff = Math.Clamp(BlitzOvershoot > 1e-3f ? BlitzOvershoot : BlitzLandStandOff, 155f, 240f);
            StageStartPos = caster.Position;
            // Land cleanly IN FRONT OF VictimAnchor (1.95 m) facing them so the overhead guillotine cleaves through without landing on top!
            StageEndPos = ClampOnRay(sim, VictimAnchor, -dir, standOff, OriginZone);
            Simulation.Face(caster, Simulation.SafeDirection(StageStartPos, VictimAnchor, dir, out _), instant: true);
            EnterStage(LeiHengComboStage.AerialBlitz, BlitzDuration);
        }

        void ApplyPassHit(Simulation sim, Unit caster, Unit victim)
        {
            PassHitApplied = true;
            LastPassTick = sim.Tick;
            if (victim == null || !victim.IsAlive) return;
            var d = LeiHengD.Of(caster);
            ApplyComboDamage(sim, caster, victim, LeiHengD.AttackPower(caster) * PassDamageMultiplier, lethal: false);
            if (victim.IsAlive)
            {
                d?.ApplyBurn(sim, caster, victim, PassBurnStacks);
                d?.AddTremor(sim, caster, victim, PassTremorStacks);
            }
        }

        void ResolveFinisher(Simulation sim, Unit caster, Unit victim)
        {
            ClearComboHold(sim, caster, victim);
            bool lethal = false;
            if (victim != null && victim.IsAlive)
            {
                var d = LeiHengD.Of(caster);
                float raw = LeiHengD.AttackPower(caster) * FinisherDamageMultiplier;
                float preHp = victim.Health;
                bool blockedByProtection = victim.IsProtected || victim.IsComboProtected;

                float expectedRaw = raw;
                if (d != null)
                {
                    int maxBurn = d.BurnMaxStacks + (LeiHengTalents.HasWhiteHeat(caster) ? LeiHengTalents.WhiteHeatBonusMaxStacks : 0);
                    int burnStacks = Math.Min(maxBurn, (LeiHengBurnModifier.Of(victim)?.Stacks ?? 0) + FinisherBurnStacks);
                    int tremorStacks = TremorModifier.Of(victim)?.Stacks ?? 0;
                    int combined = burnStacks + tremorStacks;
                    if (combined > 0)
                    {
                        float perStack = d.ScorchDamagePerStack + (LeiHengTalents.HasScorchedSteel(caster) ? LeiHengTalents.ScorchedSteelBonusPerStack : 0f);
                        expectedRaw += combined * perStack;
                    }
                }
                float expectedFinal = blockedByProtection ? 0f : sim.EstimateHitDamage(caster, victim, expectedRaw, magical: true);

                ApplyComboDamage(sim, caster, victim, raw, lethal: true);
                if (victim.IsAlive)
                {
                    d?.ApplyBurn(sim, caster, victim, FinisherBurnStacks);
                    d?.TriggerTremorBurst(sim, caster, victim, isScorch: true);
                }
                lethal = sim.IsAuthority
                    ? !victim.IsAlive
                    : (!blockedByProtection && !sim.SurvivedHit(caster, victim, preHp, expectedFinal));

                if (sim.IsAuthority && victim.IsAlive && !blockedByProtection && FinisherKnockbackDistance > 1f)
                {
                    var pushDir = Simulation.SafeDirection(caster.Position, victim.Position, caster.Facing, out _);
                    sim.ApplyKnockback(victim, caster, pushDir, FinisherKnockbackDistance, FinisherKnockbackDuration,
                        height: FinisherKnockbackHeight, source: this);
                }
            }
            LastFinisherTick = sim.Tick;
            LastFinisherVictimId = VictimId;
            LastFinisherLethal = lethal;
            LastFinisherPos = VictimAnchor;
        }

        void ApplyComboDamage(Simulation sim, Unit caster, Unit target, float rawAmount, bool lethal)
        {
            if (!sim.IsAuthority || target == null || !target.IsAlive || !(rawAmount > 0f)) return;
            if (target.IsProtected || target.IsComboProtected) return;

            sim.activeDamageAbilityCode = caster.abilities.IndexOf(this);
            try
            {
                if (!lethal && !sim.Dummy.IsInfiniteHpTarget(sim, target))
                {
                    float totalPool = target.Health + target.Barrier;
                    if (totalPool <= 1.001f) return;
                    float effScale = (1f - target.MagicResistance) * caster.OutgoingDamageMultiplier
                        * (1f - target.IncomingDamageReduction) * target.IncomingDamageMultiplier;
                    float maxFinal = Math.Max(0f, totalPool - 1.01f);
                    rawAmount = effScale > 1e-5f ? Math.Min(rawAmount, maxFinal / effScale) : 0f;
                }
                if (rawAmount > 0f)
                {
                    sim.ApplyMagicalDamage(caster, target, rawAmount, isDirect: true);
                    if (!lethal && target.IsAlive && target.Health < 1f) target.Health = 1f;
                }
            }
            finally { sim.activeDamageAbilityCode = int.MinValue; }
        }

        static void ApplyPreyToVictim(Simulation sim, Unit caster, Unit target)
        {
            if (!sim.IsAuthority || target == null || !target.IsAlive) return;
            float dur = DefaultPreyDuration + (LeiHengTalents.HasPredatorGaze(caster) ? LeiHengTalents.PredatorGazeBonusDuration : 0f);
            float amp = DefaultPreyAmpPct + (LeiHengTalents.HasPredatorGaze(caster) ? LeiHengTalents.PredatorGazeBonusAmpPct : 0f);
            var existing = LeiHengPreyModifier.Of(target);
            if (existing == null)
            {
                target.modifiers.Add(new LeiHengPreyModifier
                {
                    Parent = target, Caster = caster, DamageAmpPercent = amp, TotalDuration = dur, Remaining = dur,
                });
            }
            else
            {
                existing.Caster = caster;
                existing.DamageAmpPercent = Math.Max(existing.DamageAmpPercent, amp);
                existing.TotalDuration = Math.Max(existing.TotalDuration, dur);
                existing.Remaining = Math.Max(existing.Remaining, dur);
            }
        }

        static void ApplyComboHold(Simulation sim, Unit caster, Unit target)
        {
            if (!sim.IsAuthority || target == null || !target.IsAlive) return;
            if (target.Casting != null) sim.CancelCast(target, startCooldown: true);
            if (target.Dash != null) sim.EndDash(target, DashEnd.Stunned);
            target.Knockback = null;
            target.MoveTarget = null;
            target.modifiers.RemoveAll(m => m is VanishStepModifier v && !v.Hidden);

            var existing = LeiHengComboHoldModifier.Of(target);
            if (existing != null) { existing.Caster = caster; existing.Remaining = 10f; }
            else
            {
                target.modifiers.Add(new LeiHengComboHoldModifier { Parent = target, Caster = caster, Remaining = 10f });
                for (int i = 0; i < target.abilities.Count; i++)
                    target.abilities[i].OnOwnerStunned(sim, target, subTick: true);
            }
        }

        static void KeepVictimHeld(Simulation sim, Unit target)
        {
            if (!sim.IsAuthority || target == null || !target.IsAlive) return;
            target.MoveTarget = null;
            target.Knockback = null;
            if (LeiHengComboHoldModifier.Of(target) is LeiHengComboHoldModifier hold)
                hold.Remaining = Math.Max(hold.Remaining, 2f);
        }

        static void ClearComboHold(Simulation sim, Unit caster, Unit target)
        {
            if (sim == null || !sim.IsAuthority || target == null) return;
            target.modifiers.RemoveAll(m => m is LeiHengComboHoldModifier h && (caster == null || h.Caster == null || h.Caster == caster));
        }

        static void SyncComboMang(Simulation sim, Unit caster, bool active)
        {
            if (sim == null || !sim.IsAuthority || caster == null) return;
            var existing = MangModifier.Of(caster);
            if (active && caster.IsAlive)
            {
                if (existing == null) caster.modifiers.Add(new MangModifier { Parent = caster, Caster = caster, Remaining = 1f, Stacks = 1 });
                else existing.Stacks = Math.Max(1, existing.Stacks);
            }
            else if (existing != null) caster.modifiers.Remove(existing);
        }

        internal void EndCombo(Simulation sim, Unit caster)
        {
            var victim = VictimId >= 0 ? sim?.GetUnit(VictimId) : null;
            bool wasProtected = Protected;
            bool wasHoldingVictim = Protected && Stage < LeiHengComboStage.FinisherHold;
            byte settleZone = OriginZone;

            Stage = LeiHengComboStage.None;
            StageRemaining = StageDuration = 0f;
            VictimId = -1;
            PassIndex = 0;
            PassHitApplied = false;

            if (caster?.Dash is DashState d && d.AbilityIndex >= 0 && d.AbilityIndex < caster.Abilities.Count
                && caster.Abilities[d.AbilityIndex] == this)
                sim?.EndDash(caster, DashEnd.Interrupted);

            if (victim != null)
            {
                ClearComboHold(sim, caster, victim);
                if (wasHoldingVictim && sim != null && victim.IsAlive)
                {
                    if (sim.Nav != null && sim.Nav.IsLoaded) victim.Position = sim.Nav.NearestFree(victim.Position, settleZone);
                    sim.SettleUnit(victim);
                }
            }

            SyncComboMang(sim, caster, active: false);
            if (caster != null)
            {
                if (caster.Casting == this) caster.Casting = null;
                if (wasProtected && sim != null && caster.IsAlive)
                {
                    if (sim.Nav != null && sim.Nav.IsLoaded) caster.Position = sim.Nav.NearestFree(caster.Position, settleZone);
                    sim.SettleUnit(caster);
                }
            }
        }

        internal override void ForceEndCombo(Simulation sim, Unit caster)
        {
            if (caster?.Casting == this) sim.CancelCast(caster, startCooldown: false);
            else EndCombo(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit caster) => EndCombo(sim, caster);
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => EndCombo(sim, caster);

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            ForceEndCombo(sim, caster);
            LastPassTick = LastReIgniteTick = LastFinisherTick = -1;
            LastFinisherVictimId = -1;
            LastFinisherLethal = false;
            LastFinisherPos = default;
        }

        void EnterStage(LeiHengComboStage next, float duration)
        {
            Stage = next;
            StageDuration = Math.Max(0f, duration);
            StageRemaining = StageDuration;
        }

        static byte ResolveZone(Simulation sim, Vector2 pos)
        {
            if (sim?.Nav == null || !sim.Nav.IsLoaded) return MapNavGrid.ZoneArena;
            byte z = sim.Nav.ZoneId(pos.X, pos.Y);
            return z == MapNavGrid.ZoneOutside ? MapNavGrid.ZoneArena : z;
        }

        static Vector2 ClampOnRay(Simulation sim, Vector2 anchor, Vector2 dir, float maxDistance, byte zone)
        {
            var d = Simulation.SafeForwardOr(dir, Vector2.UnitX);
            var desired = anchor + d * maxDistance;
            if (sim?.Nav == null || !sim.Nav.IsLoaded || IsWalkableInZone(sim.Nav, desired, zone)) return desired;
            for (float dist = maxDistance - 24f; dist >= 64f; dist -= 24f)
            {
                var p = anchor + d * dist;
                if (IsWalkableInZone(sim.Nav, p, zone)) return p;
            }
            return !sim.Nav.TraceSegment(anchor, desired, out var safeEnd) ? safeEnd : anchor + d * Math.Min(maxDistance, 64f);
        }

        static bool IsWalkableInZone(MapNavGrid nav, Vector2 p, byte zone) =>
            nav.IsWalkablePoint(p.X, p.Y) && (zone == MapNavGrid.ZoneOutside || nav.ZoneId(p.X, p.Y) == zone);

        internal override bool HasSnapshotState =>
            Stage != LeiHengComboStage.None || StageRemaining != 0f || StageDuration != 0f
            || VictimId >= 0 || VictimAnchor != default || RushDirection != default
            || StageStartPos != default || StageEndPos != default
            || PassIndex != 0 || PassHitApplied || OriginZone != 0 || UsedThisRound
            || LastPassTick >= 0 || LastReIgniteTick >= 0 || LastFinisherTick >= 0
            || LastFinisherVictimId >= 0 || LastFinisherLethal || LastFinisherPos != default;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage); w.Write(StageRemaining); w.Write(StageDuration);
            w.Write(VictimId);
            w.Write(VictimAnchor.X); w.Write(VictimAnchor.Y);
            w.Write(RushDirection.X); w.Write(RushDirection.Y);
            w.Write(StageStartPos.X); w.Write(StageStartPos.Y);
            w.Write(StageEndPos.X); w.Write(StageEndPos.Y);
            w.Write(PassIndex); w.Write(PassHitApplied); w.Write(OriginZone); w.Write(UsedThisRound);
            w.Write(LastPassTick); w.Write(LastReIgniteTick); w.Write(LastFinisherTick);
            w.Write(LastFinisherVictimId); w.Write(LastFinisherLethal);
            w.Write(LastFinisherPos.X); w.Write(LastFinisherPos.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte stageByte = r.ReadByte();
            StageRemaining = r.ReadSingle(); StageDuration = r.ReadSingle();
            VictimId = r.ReadInt32();
            VictimAnchor = new Vector2(r.ReadSingle(), r.ReadSingle());
            RushDirection = new Vector2(r.ReadSingle(), r.ReadSingle());
            StageStartPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            StageEndPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            PassIndex = r.ReadInt32(); PassHitApplied = r.ReadBoolean();
            OriginZone = r.ReadByte(); UsedThisRound = r.ReadBoolean();
            LastPassTick = r.ReadInt64(); LastReIgniteTick = r.ReadInt64(); LastFinisherTick = r.ReadInt64();
            LastFinisherVictimId = r.ReadInt32(); LastFinisherLethal = r.ReadBoolean();
            LastFinisherPos = new Vector2(r.ReadSingle(), r.ReadSingle());

            if (stageByte > (byte)LeiHengComboStage.FinisherHold
                || !(StageRemaining >= 0f && StageRemaining <= 30f) || !(StageDuration >= 0f && StageDuration <= 30f)
                || VictimId < -1 || (VictimId >= 0 && sim.GetUnit(VictimId) == null)
                || !Simulation.IsFinite(VictimAnchor) || !Simulation.IsFinite(RushDirection)
                || !Simulation.IsFinite(StageStartPos) || !Simulation.IsFinite(StageEndPos)
                || PassIndex < 0 || PassIndex > 16
                || LastPassTick < -1 || LastPassTick > sim.Tick || LastReIgniteTick < -1 || LastReIgniteTick > sim.Tick
                || LastFinisherTick < -1 || LastFinisherTick > sim.Tick
                || LastFinisherVictimId < -1 || (LastFinisherVictimId >= 0 && sim.GetUnit(LastFinisherVictimId) == null)
                || !Simulation.IsFinite(LastFinisherPos))
                throw new InvalidDataException("Bad LeiHengCombo snapshot state.");

            Stage = (LeiHengComboStage)stageByte;
            if (RushDirection.LengthSquared() > 1e-6f) RushDirection = Vector2.Normalize(RushDirection);
        }

        internal override void ResetSnapshotState()
        {
            Stage = LeiHengComboStage.None; StageRemaining = StageDuration = 0f;
            VictimId = -1; VictimAnchor = RushDirection = StageStartPos = StageEndPos = default;
            PassIndex = 0; PassHitApplied = false; OriginZone = 0; UsedThisRound = false;
            LastPassTick = LastReIgniteTick = LastFinisherTick = -1;
            LastFinisherVictimId = -1; LastFinisherLethal = false; LastFinisherPos = default;
        }

        internal override void ValidateSnapshotState(Unit caster)
        {
            if (Active && !caster.IsAlive) throw new InvalidDataException("Active LeiHengCombo on dead caster.");
        }
    }
}
