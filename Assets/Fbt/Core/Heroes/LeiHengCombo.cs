using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum LeiHengComboStage : byte { None = 0, Rush = 1, FlurryPass = 2, FlurryPause = 3, ReIgnite = 4, AerialBlitz = 5, FinisherHold = 6 }

    /// <summary>
    /// Lei Heng G combo (lei_heng_combo — Savage Tigerslayer's Perfected Flurry of Blades [超絕猛虎殺擊亂斬]):
    /// Requires Lei Heng's personal relic and is once-per-round in round matches.
    /// 0.72 s anchored crouch windup igniting 1 golden Mang ring on his Podao, reloading a full Savage cylinder,
    /// and launching an LVL 3 rush up to 1400 u. Capturing an enemy Hero or active Master pins them and any nearby
    /// enemy Heroes/Masters entering the combo AoE at any moment through 5 rapid non-lethal Savage slashes,
    /// pauses for a re-ignition crouch, and finishes with an airborne Tanglecleaver 6th-coin blitz cleaving the AoE
    /// for lethal damage + Tremor - Scorch detonation.
    /// </summary>
    public sealed partial class LeiHengCombo : Ability
    {
        public const string Name = "lei_heng_combo";
        public const int CuePassBase = -100;
        public const int CueReIgnite = -2;
        public const int CueFinisherNonLethal = -3;
        public const int CueFinisherLethal = -4;
        const float ReIgniteStandOff = 820f;
        const float BlitzLandStandOff = 195f;
        const float BlitzArcHeight = 340f;
        const float BlitzApexProgress = 0.62f;
        const float DefaultPreyDuration = 6.5f;
        // 5-coin beat timings (Pause poise/crouch -> snappy Pass dash + strike follow-through):
        //   Coin 1: Overhead Mang raise (0.30s)       -> Downward chop lunge + freeze (0.52s, dash 0..0.28)
        //   Coin 2: Low thruster coil (0.09s)         -> Left->Far Right pass-through + freeze (0.54s, dash 0..0.32)
        //   Coin 3: Predatory shoulder crouch (0.28s) -> Colossal crescent pass-through Right->Far Left + freeze (0.56s, dash 0..0.33)
        //   Coin 4: Low sprinter crouch (0.40s)       -> Rising jet pass-through Left->Far Right + freeze (0.56s, dash 0..0.33)
        //   Coin 5: Deep coiled windup (0.28s)        -> Wide sweeping pass-through slash Right->Far ReIgnite + follow-through (0.64s, dash 0..0.42)
        static readonly float[] CoinPauseDurations = { 0.30f, 0.09f, 0.28f, 0.40f, 0.28f };
        static readonly float[] CoinPassDurations = { 0.52f, 0.54f, 0.56f, 0.56f, 0.64f };
        internal static readonly float[] CoinDashEndProgress = { 0.28f, 0.32f, 0.33f, 0.33f, 0.42f };
        static readonly float[] CoinHitProgress = { 0.22f, 0.11f, 0.17f, 0.16f, 0.18f };
        readonly List<Unit> scratchTargets = new List<Unit>(8);

        public int CombatLevel { get; set; } = 3;
        public float RushDistance { get; private set; } = 1400f;
        public float RushSpeed { get; private set; } = 4200f;
        public float HitRadius { get; private set; } = 125f;
        public float CollisionRadius { get; private set; } = 110f;
        public int PassCount { get; private set; } = 5;
        public float PassDuration { get; private set; } = 0.56f;
        public float PassPause { get; private set; } = 0.36f;
        public float PassOvershoot { get; private set; } = 540f;
        public float ComboLineHalfWidth { get; private set; } = 150f;
        public float FinisherAoeRadius { get; private set; } = 280f;
        public float PassDamageMultiplier { get; private set; } = 1.10f;
        public float ReIgniteDuration { get; private set; } = 1.20f;
        public float BlitzDuration { get; private set; } = 0.34f;
        public float BlitzOvershoot { get; private set; } = 195f;
        public float FinisherDamageMultiplier { get; private set; } = 4.60f;
        public float FinisherHoldDuration { get; private set; } = 1.15f;
        public float FinisherKnockbackDistance { get; private set; } = 520f;
        public float FinisherKnockbackDuration { get; private set; } = 0.42f;
        public float FinisherKnockbackHeight { get; private set; } = 200f;
        public float FinisherStunDuration { get; private set; } = 0.30f;
        public int PassBurnStacks { get; private set; } = 2;
        public int PassTremorStacks { get; private set; } = 1;
        public int FinisherBurnStacks { get; private set; } = 4;
        public int FinisherTremorStacks { get; private set; } = 1;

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
        public int DeferredOverheatRounds { get; private set; }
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
                Cooldown = Kv1.Float(v, "custom_cooldown", 350.0f),
                RushDistance = Kv1.Float(v, "rush_distance", 1400f),
                RushSpeed = Kv1.Float(v, "rush_speed", 4200f),
                HitRadius = Kv1.Float(v, "hit_radius", 125f),
                CollisionRadius = Kv1.Float(v, "collision_radius", 110f),
                PassCount = Math.Clamp((int)Kv1.Float(v, "pass_count", 5f), 1, 12),
                PassDuration = Kv1.Float(v, "pass_duration", 0.56f),
                PassPause = Kv1.Float(v, "pass_pause", 0.36f),
                PassOvershoot = Kv1.Float(v, "pass_overshoot", 540f),
                ComboLineHalfWidth = Kv1.Float(v, "combo_line_half_width", Kv1.Float(v, "combo_aoe_radius", 150f)),
                FinisherAoeRadius = Kv1.Float(v, "finisher_aoe_radius", 280f),
                PassDamageMultiplier = Kv1.Float(v, "pass_damage_multiplier", 1.10f),
                ReIgniteDuration = Kv1.Float(v, "reignite_duration", 1.20f),
                BlitzDuration = Kv1.Float(v, "blitz_duration", 0.34f),
                BlitzOvershoot = Kv1.Float(v, "blitz_overshoot", 195f),
                FinisherDamageMultiplier = Kv1.Float(v, "finisher_damage_multiplier", 4.60f),
                FinisherHoldDuration = Kv1.Float(v, "finisher_hold_duration", 1.15f),
                FinisherKnockbackDistance = Kv1.Float(v, "finisher_knockback_distance", 520f),
                FinisherKnockbackDuration = Kv1.Float(v, "finisher_knockback_duration", 0.42f),
                FinisherKnockbackHeight = Kv1.Float(v, "finisher_knockback_height", 200f),
                FinisherStunDuration = Math.Max(0f, Kv1.Float(v, "finisher_stun_duration", 0.30f)),
                PassBurnStacks = Math.Max(0, (int)Kv1.Float(v, "pass_burn_stacks", 2f)),
                PassTremorStacks = Math.Max(0, (int)Kv1.Float(v, "pass_tremor_stacks", 1f)),
                FinisherBurnStacks = Math.Max(0, (int)Kv1.Float(v, "finisher_burn_stacks", 4f)),
                FinisherTremorStacks = Math.Max(0, (int)Kv1.Float(v, "finisher_tremor_stacks", 1f)),
            };
        }

        public override bool IsCombo => true;
        public override int BaseCombatLevel => CombatLevel;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => RushDistance;
        public override bool AimOnHudClick => true;
        internal override bool AffectsUnitHeight => true;
        internal override bool AllowsDashWhileComboAnchored => true;

        public override int EffectiveCombatLevel(Unit caster) => ComputeRushLevel(caster, out _);

        int ComputeRushLevel(Unit caster, out int clampDelta)
        {
            if (caster != null && CombatLevel >= 1 && CombatLevel <= 5)
            {
                int extBonus = caster.CombatLevelBonus - (MangModifier.Of(caster)?.CombatLevelBonus ?? 0);
                if (extBonus != 0)
                {
                    int raw = CombatLevel + extBonus;
                    int clamped = Math.Clamp(raw, 1, 5);
                    clampDelta = raw - clamped;
                    return clamped;
                }
            }
            clampDelta = 0;
            return CombatLevel;
        }

        public override bool IsLocked(Simulation sim, Unit caster) =>
            sim != null && sim.Rounds.Enabled && (caster == null || !caster.HasItem(ItemId.LeiHengRelic));
        public override bool IsExhausted(Simulation sim, Unit caster) =>
            sim != null && sim.Rounds.Enabled && !sim.Wtf && UsedThisRound;
        internal override void ResetRoundUsage() => UsedThisRound = false;
        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            !Active && (!sim.Rounds.Enabled || (caster.HasItem(ItemId.LeiHengRelic) && (!UsedThisRound || sim.Wtf)));

        internal override bool BlocksActions(Unit caster) => Active;
        internal override bool BlocksOrder(Unit caster, Order order) =>
            Active || (caster != null && caster.IsAlive && caster.Casting == this);
        internal override bool AllowsOrderBuffering(Unit caster) =>
            !Active && caster?.Casting != this;
        internal override bool IsComboProtectedActive(Unit caster) => Protected;
        internal override bool GrantsFreePathingActive(Unit caster) => Protected;
        internal override bool IsComboAnchoredActive(Unit caster) => Active || (caster != null && caster.IsAlive && caster.Casting == this);
        internal override bool RevealsOwnerToEnemiesActive(Unit caster) => Active || (caster != null && caster.IsAlive && caster.Casting == this);
        internal override bool BlocksTargetKnockback(Unit owner, Unit target) =>
            Protected && Stage < LeiHengComboStage.FinisherHold && target != null
            && (target.Id == VictimId || HasComboHoldFrom(target, owner));

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit)
        {
            if (unit != owner || Stage != LeiHengComboStage.AerialBlitz) return 0f;
            // Sharp diagonal launch up to 340 u at p=0.62, then even sharper accelerating meteor slam into the earth!
            float p = StageProgress;
            if (p < BlitzApexProgress)
            {
                float u1 = p / BlitzApexProgress;
                return BlitzArcHeight * (1f - MathF.Pow(1f - u1, 1.85f));
            }
            float u2 = (p - BlitzApexProgress) / (1f - BlitzApexProgress);
            return BlitzArcHeight * (1f - MathF.Pow(u2, 2.35f));
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            RushDirection = dir;
            OriginZone = ResolveZone(sim, caster.Position);
            DeferredOverheatRounds = 0;
            LastFinisherVictimId = -1;
            LastFinisherLethal = false;
            LastFinisherPos = default;
            caster.Knockback = null;
            caster.MoveTarget = null;
            CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
            SyncComboMang(sim, caster, active: true);
            LeiHengD.Of(caster)?.LoadFullCylinder(sim, caster, LeiHengAmmoKind.Savage);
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
            LeiHengD.Of(caster)?.LoadFullCylinder(sim, caster, LeiHengAmmoKind.Savage);

            VictimId = -1;
            PassIndex = 0;
            PassHitApplied = false;
            DeferredOverheatRounds = 0;
            LastFinisherVictimId = -1;
            LastFinisherLethal = false;
            LastFinisherPos = default;
            float speed = Math.Max(1f, RushSpeed);
            float rushDur = RushDistance / speed + 0.1f;
            EnterStage(LeiHengComboStage.Rush, rushDur);

            int rushLevel = ComputeRushLevel(caster, out int clampDelta);
            var dp = new DashParams
            {
                Duration = rushDur, HitRadius = HitRadius, ForwardRadius = -1f, CollisionRadius = CollisionRadius,
                Level = rushLevel, LevelClampDelta = (sbyte)clampDelta, StopOnHit = false, TerrainMode = DashTerrainMode.Slide,
            };
            caster.Knockback = null;
            sim.StartDash(caster, this, caster.Position + dir * RushDistance, speed, dp);
            if (caster.Dash == null) EndCombo(sim, caster);
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, LeiHengD.AttackPower(caster) * (PassDamageMultiplier * 2.5f), magical: true);

        protected internal override void OnAttackBlockedByDefense(Simulation sim, Unit caster, Unit defender, float estimatedDamage, bool parried) =>
            LeiHengF.Of(caster)?.NotifySkillCombat(sim, caster, defender);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (Stage != LeiHengComboStage.Rush || VictimId >= 0) return;

            var d = LeiHengD.Of(caster);
            bool capturableKind = target != caster && (target.Kind == UnitKind.Hero || target.Kind == UnitKind.Master);
            if (!capturableKind)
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
            if (!IsVictimAliveForCombo(target)) { EndCombo(sim, caster); return; }

            sim.EmitEvent(caster.Id, SimEventKind.DashHit, caster.Dash?.AbilityIndex ?? caster.abilities.IndexOf(this),
                position: target.Position, secondaryId: target.Id);
            RushDirection = Simulation.SafeForwardOr(caster.Facing, RushDirection);
            VictimId = target.Id;
            VictimAnchor = target.Position;
            PassIndex = 0;
            PassHitApplied = false;

            var impactPos = caster.Position;
            if (caster.Dash != null) sim.EndDash(caster, DashEnd.Hit);
            caster.MoveTarget = null;
            caster.Knockback = null;
            ApplyComboHold(sim, caster, target);
            ApplyPreyToVictim(sim, caster, target);
            CaptureEnemiesOnLine(sim, caster, impactPos, VictimAnchor);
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
            // Suspend Burn DoT & Tremor expiry on every pinned victim so nobody dies before Coin 6 lands.
            if (Stage < LeiHengComboStage.FlurryPass || Stage > LeiHengComboStage.AerialBlitz || VictimId < 0) return;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsVictimAliveForCombo(u) || (u.Id != VictimId && !HasComboHoldFrom(u, caster))) continue;
                if (LeiHengBurnModifier.Of(u) is LeiHengBurnModifier burn)
                {
                    burn.TickAccum = 0f;
                    burn.Remaining = Math.Max(burn.Remaining, burn.TotalDuration);
                }
                if (TremorModifier.Of(u) is TremorModifier tremor)
                    tremor.Remaining = Math.Max(tremor.Remaining, tremor.TotalDuration);
            }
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
                if (!IsVictimAliveForCombo(victim))
                {
                    victim = FindLivingHeldVictim(sim, caster);
                    if (victim == null) { EndCombo(sim, caster); return; }
                    VictimId = victim.Id;
                }
                VictimAnchor = victim.Position;
                KeepAllVictimsHeld(sim, caster);
            }

            StageRemaining = Math.Max(0f, StageRemaining - dt);
            float progress = StageProgress;

            if (Stage == LeiHengComboStage.FlurryPass)
            {
                var axis = Simulation.SafeForwardOr(RushDirection, Vector2.UnitX);
                float dashEnd = PassIndex < CoinDashEndProgress.Length ? CoinDashEndProgress[PassIndex] : 0.33f;
                float moveU = progress < dashEnd ? SmoothStep01(progress / dashEnd) : 1f;
                var prevPos = caster.Position;
                caster.Position = Vector2.Lerp(StageStartPos, StageEndPos, moveU);
                if (Vector2.DistanceSquared(prevPos, caster.Position) > 1e-4f)
                    CaptureEnemiesOnLine(sim, caster, prevPos, caster.Position);
                var moveFace = (PassIndex == 2 || PassIndex == 4) ? -axis : axis;
                Simulation.Face(caster, Simulation.SafeDirection(StageStartPos, StageEndPos, moveFace, out _), instant: true);

                float hitP = PassIndex < CoinHitProgress.Length ? CoinHitProgress[PassIndex] : 0.20f;
                if (!PassHitApplied && progress >= hitP)
                {
                    ApplyPassHit(sim, caster);
                    if (!HasAnyLivingVictim(sim, caster)) { EndCombo(sim, caster); return; }
                }
            }
            else if (Stage == LeiHengComboStage.AerialBlitz)
            {
                // Explosive diagonal shot toward victim (0..80% span by p=0.62) -> steep accelerating vertical-diagonal plunge!
                float horizU;
                if (progress < BlitzApexProgress)
                    horizU = 0.80f * MathF.Pow(progress / BlitzApexProgress, 0.72f);
                else
                    horizU = 0.80f + 0.20f * MathF.Pow((progress - BlitzApexProgress) / (1f - BlitzApexProgress), 1.35f);
                caster.Position = Vector2.Lerp(StageStartPos, StageEndPos, Math.Clamp(horizU, 0f, 1f));
                Simulation.Face(caster, Simulation.SafeDirection(caster.Position, VictimAnchor, RushDirection, out _), instant: true);
            }

            if (StageRemaining > 1e-4f) return;

            switch (Stage)
            {
                case LeiHengComboStage.FlurryPass:
                    caster.Position = StageEndPos;
                    if (!PassHitApplied)
                    {
                        ApplyPassHit(sim, caster);
                        if (!HasAnyLivingVictim(sim, caster)) { EndCombo(sim, caster); return; }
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
                    ResolveFinisher(sim, caster);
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

        void ComputePassGeometry(Simulation sim, int passIndex, out Vector2 endPos, out Vector2 faceDir)
        {
            var axis = Simulation.SafeForwardOr(RushDirection, Vector2.UnitX);
            float farDist = Math.Max(340f, PassOvershoot);
            switch (passIndex)
            {
                case 0: // Coin 1: Grounded downward chop stepping close in front of victim (-axis * 125)
                    endPos = ClampOnRay(sim, VictimAnchor, -axis, 125f, OriginZone);
                    faceDir = axis;
                    break;
                case 1: // Coin 2: Explosive pass-through dash Close Left -> Far Right (+axis * 540)
                    endPos = ClampOnRay(sim, VictimAnchor, axis, farDist, OriginZone);
                    faceDir = axis;
                    break;
                case 2: // Coin 3: Colossal crescent pass-through Far Right -> Far Left (-axis * 480)
                    endPos = ClampOnRay(sim, VictimAnchor, -axis, Math.Max(320f, farDist - 60f), OriginZone);
                    faceDir = -axis;
                    break;
                case 3: // Coin 4: Low rising jet-slash pass-through Far Left -> Far Right (+axis * 540)
                    endPos = ClampOnRay(sim, VictimAnchor, axis, farDist, OriginZone);
                    faceDir = axis;
                    break;
                default: // Coin 5: Stepping slash -> crescent blast pass-through far away to ReIgnite (-axis * 820)
                {
                    var farNeg = ClampOnRay(sim, VictimAnchor, -axis, ReIgniteStandOff, OriginZone);
                    var farPos = ClampOnRay(sim, VictimAnchor, axis, ReIgniteStandOff, OriginZone);
                    float dNeg = Vector2.Distance(farNeg, VictimAnchor);
                    float dPos = Vector2.Distance(farPos, VictimAnchor);
                    endPos = (dNeg >= 420f || dNeg >= dPos - 120f) ? farNeg : farPos;
                    faceDir = -axis;
                    break;
                }
            }
        }

        public bool TryGetActivePassLine(Simulation sim, Unit caster, out Vector2 start, out Vector2 end)
        {
            if (caster == null || (Stage != LeiHengComboStage.FlurryPass && Stage != LeiHengComboStage.FlurryPause))
            {
                start = end = default;
                return false;
            }
            var axis = Simulation.SafeForwardOr(RushDirection, Vector2.UnitX);
            start = Stage == LeiHengComboStage.FlurryPass ? StageStartPos : caster.Position;
            if (PassIndex == 0)
            {
                // Coin 1 steps forward and cleaves downward straight across VictimAnchor.
                end = ClampOnRay(sim, VictimAnchor, axis, 125f, OriginZone);
                return true;
            }
            if (Stage == LeiHengComboStage.FlurryPass)
                end = StageEndPos;
            else
                ComputePassGeometry(sim, PassIndex, out end, out _);
            return true;
        }

        void LaunchFlurryPass(Simulation sim, Unit caster)
        {
            StageStartPos = caster.Position;
            ComputePassGeometry(sim, PassIndex, out var endPos, out var faceDir);
            StageEndPos = endPos;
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
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this),
                position: caster.Position, secondaryId: CueReIgnite);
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

        public static bool HasComboHoldFrom(Unit target, Unit caster)
        {
            if (target == null) return false;
            foreach (var m in target.modifiers)
                if (m is LeiHengComboHoldModifier h && (caster == null || h.Caster == null || h.Caster == caster))
                    return true;
            return false;
        }

        static bool IsVictimAliveForCombo(Unit victim) =>
            victim != null && victim.IsAlive
            && (victim.Kind != UnitKind.Master || victim.MasterState == MasterState.Active || victim.MasterState == MasterState.LenLastStand);

        Unit FindLivingHeldVictim(Simulation sim, Unit caster)
        {
            if (sim == null) return null;
            Unit best = null;
            float bestD2 = float.MaxValue;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsVictimAliveForCombo(u) || !HasComboHoldFrom(u, caster)) continue;
                float d2 = Vector2.DistanceSquared(u.Position, VictimAnchor);
                if (d2 < bestD2) { bestD2 = d2; best = u; }
            }
            return best;
        }

        bool HasAnyLivingVictim(Simulation sim, Unit caster)
        {
            var primary = VictimId >= 0 ? sim?.GetUnit(VictimId) : null;
            return IsVictimAliveForCombo(primary) || FindLivingHeldVictim(sim, caster) != null;
        }

        void CaptureEnemiesOnLine(Simulation sim, Unit caster, Vector2 segA, Vector2 segB)
        {
            if (sim == null || !sim.IsAuthority || caster == null) return;
            float halfW = Math.Max(1f, ComboLineHalfWidth);
            int abIdx = caster.abilities.IndexOf(this);
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == caster || (u.Kind != UnitKind.Hero && u.Kind != UnitKind.Master)) continue;
                if (!IsVictimAliveForCombo(u) || !sim.CanHitEnemy(caster, u) || u.IsProtected || HasComboHoldFrom(u, caster)) continue;
                if (Simulation.DistanceToSegment(u.Position, segA, segB) > halfW) continue;
                ApplyComboHold(sim, caster, u);
                sim.EmitEvent(caster.Id, SimEventKind.DashHit, abIdx, position: u.Position, secondaryId: u.Id);
            }
        }

        void KeepAllVictimsHeld(Simulation sim, Unit caster)
        {
            if (sim == null || !sim.IsAuthority) return;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (IsVictimAliveForCombo(u) && (u.Id == VictimId || HasComboHoldFrom(u, caster)))
                    KeepVictimHeld(sim, u);
            }
        }

        void ApplyPassHit(Simulation sim, Unit caster)
        {
            PassHitApplied = true;
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this),
                position: VictimAnchor, secondaryId: CuePassBase - PassIndex);
            if (!TryGetActivePassLine(sim, caster, out var segA, out var segB))
                segA = segB = VictimAnchor;
            CaptureEnemiesOnLine(sim, caster, segA, segB);

            var d = LeiHengD.Of(caster);
            if (d != null && d.ConsumeOneRound(sim, caster, deferOverheat: true) != LeiHengAmmoKind.None
                && LeiHengTalents.HasTiantuiStar(caster))
                DeferredOverheatRounds = Math.Min(30, DeferredOverheatRounds + 1);
            float raw = LeiHengD.AttackPower(caster) * PassDamageMultiplier;
            float halfW = Math.Max(1f, ComboLineHalfWidth);
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == caster || !IsVictimAliveForCombo(u)) continue;
                bool pinned = u.Id == VictimId || HasComboHoldFrom(u, caster);
                if (!pinned && (!sim.CanHitEnemy(caster, u) || u.IsProtected || Simulation.DistanceToSegment(u.Position, segA, segB) > halfW))
                    continue;
                bool nonLethal = u.Kind == UnitKind.Hero || u.Kind == UnitKind.Master;
                ApplyComboDamage(sim, caster, u, raw, lethal: !nonLethal);
                if (IsVictimAliveForCombo(u))
                {
                    d?.ApplyBurn(sim, caster, u, PassBurnStacks);
                    d?.AddTremor(sim, caster, u, PassTremorStacks);
                }
            }
        }

        void ResolveFinisher(Simulation sim, Unit caster)
        {
            scratchTargets.Clear();
            float r2 = FinisherAoeRadius * FinisherAoeRadius;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == caster || !IsVictimAliveForCombo(u)) continue;
                if (u.Id == VictimId || HasComboHoldFrom(u, caster)
                    || (sim.CanHitEnemy(caster, u) && Vector2.DistanceSquared(u.Position, VictimAnchor) <= r2))
                    scratchTargets.Add(u);
            }

            ClearAllComboHolds(sim, caster);

            var d = LeiHengD.Of(caster);
            int spentFinisher = d != null ? d.ConsumeAllRounds(sim, caster, out _, deferOverheat: true) : 0;
            if (spentFinisher > 0 && LeiHengTalents.HasTiantuiStar(caster))
                DeferredOverheatRounds = Math.Min(30, DeferredOverheatRounds + spentFinisher);
            float raw = LeiHengD.AttackPower(caster) * FinisherDamageMultiplier;
            int abIdx = caster.abilities.IndexOf(this);
            bool anyLethal = false;

            for (int i = 0; i < scratchTargets.Count; i++)
            {
                var t = scratchTargets[i];
                if (!IsVictimAliveForCombo(t)) continue;
                float preHp = t.Health;
                bool blockedByProtection = t.IsProtected || t.IsComboProtected;

                float expectedRaw = raw;
                if (d != null)
                {
                    int burnStacks = Math.Min(d.BurnMaxStacks, (LeiHengBurnModifier.Of(t)?.Stacks ?? 0) + FinisherBurnStacks);
                    if (burnStacks > 0)
                        expectedRaw += burnStacks * d.ScorchDamagePerBurn;
                }
                float expectedFinal = blockedByProtection ? 0f : sim.EstimateHitDamage(caster, t, expectedRaw, magical: true);

                ApplyComboDamage(sim, caster, t, raw, lethal: true);
                if (IsVictimAliveForCombo(t))
                {
                    if (FinisherTremorStacks > 0)
                        d?.AddTremor(sim, caster, t, FinisherTremorStacks);
                    d?.ApplyBurn(sim, caster, t, FinisherBurnStacks);
                    if (!blockedByProtection && FinisherStunDuration > 0f)
                        sim.ApplyModifier<StunModifier>(t, caster, FinisherStunDuration);
                    d?.TriggerTremorBurst(sim, caster, t, isScorch: true);
                }
                bool targetLethal = sim.IsAuthority
                    ? (!t.IsAlive || (t.Kind == UnitKind.Master && t.MasterState == MasterState.Downed))
                    : (!blockedByProtection && !sim.SurvivedHit(caster, t, preHp, expectedFinal));
                if (targetLethal)
                {
                    anyLethal = true;
                    if (t.Kind == UnitKind.Hero || t.Kind == UnitKind.Master)
                        sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIdx, position: t.Position, secondaryId: t.Id);
                }
                else if (sim.IsAuthority && IsVictimAliveForCombo(t) && !blockedByProtection && (FinisherKnockbackDistance > 1f || FinisherKnockbackHeight > 1f))
                {
                    var pushDir = Simulation.SafeDirection(caster.Position, t.Position, caster.Facing, out _);
                    sim.ApplyKnockback(t, caster, pushDir, FinisherKnockbackDistance, FinisherKnockbackDuration,
                        height: FinisherKnockbackHeight, source: this);
                }
            }
            scratchTargets.Clear();

            if (DeferredOverheatRounds > 0)
            {
                d?.AddOverheatStacks(sim, caster, DeferredOverheatRounds);
                DeferredOverheatRounds = 0;
            }

            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIdx, position: VictimAnchor,
                secondaryId: anyLethal ? CueFinisherLethal : CueFinisherNonLethal);
            LastFinisherVictimId = VictimId;
            LastFinisherLethal = anyLethal;
            LastFinisherPos = VictimAnchor;
        }
    }
}
