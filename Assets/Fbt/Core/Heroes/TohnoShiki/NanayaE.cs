using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum NanayaEPhase : byte
    {
        None = 0,
        Dash = 1,
        Wave1Delay = 2,
        Wave1Pause = 3,
        Wave2Slide = 4,
    }

    /// <summary>
    /// Nanaya Shiki E (<c>nanaya_e</c>, Seomcho·Paljeomchung): LVL 2 forward dash that stops on first
    /// enemy hit or full distance and immediately chains into a frontal LVL 1 sweeping slash (Wave 1)
    /// followed by an advancing LVL 2 8-hit sliding flurry (Wave 2) guarded by frontal block defenses.
    /// </summary>
    public sealed class NanayaE : Ability
    {
        public const string Name = "nanaya_e";
        public const int CueWave1 = 1;
        public const int CueWave2Start = 2;
        public const int CueWave2Tick = 3;
        public const int CueWave2Finish = 4;
        public const int CueHit = 5;

        public int CombatLevel { get; set; } = 2;
        public float DashSpeedMsMult { get; private set; } = 8.2f;
        public float DashMinSpeed { get; private set; } = 2200f;
        public float DashMaxSpeed { get; private set; } = 3500f;
        public float DashDistance { get; private set; } = 560f;
        public float DashMaxDuration { get; private set; } = 0.50f;
        public float DashHitRadius { get; private set; } = 125f;
        public float CollisionRadius { get; private set; } = 95f;
        public float Wave1Delay { get; private set; } = 0.04f;
        public int Wave1Level { get; private set; } = 1;
        public float Wave1ForwardOffset { get; private set; } = 95f;
        public float Wave1Radius { get; private set; } = 165f;
        public float Wave1DamageMult { get; private set; } = 1.10f;
        public float Wave1StunDuration { get; private set; } = 0.65f;
        public float Wave1PushDistance { get; private set; } = 150f;
        public float Wave1PushDuration { get; private set; } = 0.18f;
        public float Wave2StartDelay { get; private set; } = 0.24f;
        public float Wave2Duration { get; private set; } = 0.56f;
        public float Wave2SlideDistance { get; private set; } = 360f;
        public int Wave2HitCount { get; private set; } = 8;
        public float Wave2FirstHitDelay { get; private set; } = 0.02f;
        public float Wave2HitInterval { get; private set; } = 0.07f;
        public float Wave2ForwardOffset { get; private set; } = 120f;
        public float Wave2Radius { get; private set; } = 165f;
        public float Wave2DamagePerHitMult { get; private set; } = 0.28f;
        public float Wave2HitStunDuration { get; private set; } = 0.30f;
        public float Wave2FinalStunDuration { get; private set; } = 0.60f;
        public float Wave2PushDistance { get; private set; } = 42f;
        public float Wave2PushDuration { get; private set; } = 0.08f;
        public float DefenseAngle { get; private set; } = 180f;

        public NanayaEPhase Phase { get; private set; }
        public float Timer { get; private set; }
        public Vector2 Direction { get; private set; } = Vector2.UnitX;
        public int Wave2HitsDone { get; private set; }
        public float NextWave2HitAt { get; private set; }

        readonly List<int> stackHitIds = new List<int>(4);

        public static NanayaE Of(Unit unit) => unit?.FindAbility<NanayaE>();

        public static NanayaE FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            float minSpeed = Math.Max(200f, Kv1.Float(values, "dash_min_speed", 1800f));
            float maxSpeed = Math.Max(minSpeed, Kv1.Float(values, "dash_max_speed", 5000f));
            return new NanayaE
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 2f)),
                CastTime = Math.Max(0.02f, Kv1.Float(values, "custom_cast_time", 0.18f)),
                Cooldown = Math.Max(0.5f, Kv1.Float(values, "custom_cooldown", 12.0f)),
                DashSpeedMsMult = Math.Max(0.5f, Kv1.Float(values, "dash_speed_ms_mult", 10.0f)),
                DashMinSpeed = minSpeed,
                DashMaxSpeed = maxSpeed,
                DashDistance = Math.Max(50f, Kv1.Float(values, "dash_distance", 650f)),
                DashMaxDuration = Math.Max(0.05f, Kv1.Float(values, "dash_max_duration", 0.70f)),
                DashHitRadius = Math.Max(20f, Kv1.Float(values, "dash_hit_radius", 140f)),
                CollisionRadius = Math.Max(20f, Kv1.Float(values, "collision_radius", 100f)),
                Wave1Delay = Math.Max(0f, Kv1.Float(values, "wave1_delay", 0.04f)),
                Wave1Level = Math.Max(1, (int)Kv1.Float(values, "wave1_level", 1f)),
                Wave1ForwardOffset = Math.Max(0f, Kv1.Float(values, "wave1_forward_offset", 95f)),
                Wave1Radius = Math.Max(30f, Kv1.Float(values, "wave1_radius", 165f)),
                Wave1DamageMult = Math.Max(0f, Kv1.Float(values, "wave1_damage_mult", 1.10f)),
                Wave1StunDuration = Math.Max(0f, Kv1.Float(values, "wave1_stun_duration", 0.65f)),
                Wave1PushDistance = Math.Max(0f, Kv1.Float(values, "wave1_push_distance", 180f)),
                Wave1PushDuration = Math.Max(0f, Kv1.Float(values, "wave1_push_duration", 0.20f)),
                Wave2StartDelay = Math.Max(0.02f, Kv1.Float(values, "wave2_start_delay", 0.24f)),
                Wave2Duration = Math.Max(0.05f, Kv1.Float(values, "wave2_duration", 0.58f)),
                Wave2SlideDistance = Math.Max(0f, Kv1.Float(values, "wave2_slide_distance", 420f)),
                Wave2HitCount = Math.Max(1, (int)Kv1.Float(values, "wave2_hit_count", 8f)),
                Wave2FirstHitDelay = Math.Max(0f, Kv1.Float(values, "wave2_first_hit_delay", 0.02f)),
                Wave2HitInterval = Math.Max(0.01f, Kv1.Float(values, "wave2_hit_interval", 0.075f)),
                Wave2ForwardOffset = Math.Max(0f, Kv1.Float(values, "wave2_forward_offset", 120f)),
                Wave2Radius = Math.Max(30f, Kv1.Float(values, "wave2_radius", 165f)),
                Wave2DamagePerHitMult = Math.Max(0f, Kv1.Float(values, "wave2_damage_per_hit_mult", 0.28f)),
                Wave2HitStunDuration = Math.Max(0f, Kv1.Float(values, "wave2_hit_stun_duration", 0.30f)),
                Wave2FinalStunDuration = Math.Max(0f, Kv1.Float(values, "wave2_final_stun_duration", 0.60f)),
                Wave2PushDistance = Math.Max(0f, Kv1.Float(values, "wave2_push_distance", 48f)),
                Wave2PushDuration = Math.Max(0f, Kv1.Float(values, "wave2_push_duration", 0.08f)),
                DefenseAngle = Math.Clamp(Kv1.Float(values, "defense_angle", 180f), 30f, 360f),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        int waveLevel = -1; // of the wave that strikes now: the first one is weaker
        internal override int HitLevel(Unit caster) => waveLevel >= 0 ? waveLevel : EffectiveCombatLevel(caster);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => DashDistance;
        public override float AreaHint => Wave2Radius;
        public override bool AimOnHudClick => true;
        public override Ability AltSlotAbility(Simulation sim, Unit caster) => caster?.FindAbility<TohnoShikiE>();

        public float RawWave1Damage(Unit caster) => (caster?.Agility ?? 0f) * Wave1DamageMult;
        public float RawWave2HitDamage(Unit caster) => (caster?.Agility ?? 0f) * Wave2DamagePerHitMult;
        public float RawWave2TotalDamage(Unit caster) => RawWave2HitDamage(caster) * Wave2HitCount;

        public float EffectiveDashSpeed(Unit caster) =>
            Math.Clamp((caster?.CurrentMoveSpeed ?? 340f) * DashSpeedMsMult * TohnoShikiD.NanayaDashSpeedMultiplier(caster), DashMinSpeed, DashMaxSpeed);

        internal override bool BlocksActions(Unit caster) =>
            Phase == NanayaEPhase.Wave1Delay
            || Phase == NanayaEPhase.Wave1Pause
            || Phase == NanayaEPhase.Wave2Slide;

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

            Phase = NanayaEPhase.Dash;
            Direction = dir;
            Timer = 0f;
            Wave2HitsDone = 0;
            NextWave2HitAt = 0f;
            stackHitIds.Clear();

            int level = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            var dp = new DashParams
            {
                Duration = DashMaxDuration,
                HitRadius = DashHitRadius,
                ForwardRadius = 50f,
                FrontOnly = true,
                CollisionRadius = CollisionRadius,
                Level = level,
                LevelClampDelta = (sbyte)Math.Clamp(clampDelta, sbyte.MinValue, sbyte.MaxValue),
                StopOnHit = true,
                TerrainMode = DashTerrainMode.Stop,
            };
            sim.StartDash(caster, this, caster.Position + dir * DashDistance, EffectiveDashSpeed(caster), dp);
            if (caster.Dash == null)
                Phase = NanayaEPhase.None;
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, RawWave1Damage(caster), magical: true);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            // Dash contact ends the approach (StopOnHit) and transitions directly into Wave 1 + Wave 2.
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (Phase != NanayaEPhase.Dash)
                return;

            bool startsWave = (reason == DashEnd.Hit || reason == DashEnd.Completed || reason == DashEnd.Duration)
                && caster.IsAlive && !caster.IsStunned;
            if (!startsWave)
            {
                Phase = NanayaEPhase.None;
                return;
            }

            Direction = Simulation.SafeForwardOr(caster.Facing, Direction);
            Phase = NanayaEPhase.Wave1Delay;
            Timer = 0f;

            int defLvl = Simulation.BoostDefenseLevel(caster, Wave1Level);
            sim.ApplyDefense(caster, caster, defLvl, Wave2StartDelay + Simulation.TickDt, DefenseAngle, ParryKind.None, source: this);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (Phase == NanayaEPhase.None || Phase == NanayaEPhase.Dash)
                return;

            if (!caster.IsAlive || caster.IsStunned)
            {
                CancelFlurry(sim, caster);
                return;
            }

            Timer += dt;

            if (Phase == NanayaEPhase.Wave1Delay && Timer + 1e-5f >= Wave1Delay)
            {
                var center = caster.Position + Direction * Wave1ForwardOffset;
                ApplyWaveAreaHit(sim, caster, center, Wave1Radius, Wave1Level, RawWave1Damage(caster),
                    Wave1StunDuration, Wave1PushDistance, Wave1PushDuration);

                int selfIdx = caster.abilities.IndexOf(this);
                if (selfIdx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: center, secondaryId: CueWave1);

                if (!caster.IsAlive || caster.IsStunned)
                {
                    CancelFlurry(sim, caster);
                    return;
                }
                Phase = NanayaEPhase.Wave1Pause;
            }

            if (Phase == NanayaEPhase.Wave1Pause)
            {
                if (Timer + 1e-5f >= Wave2StartDelay)
                {
                    Phase = NanayaEPhase.Wave2Slide;
                    Timer = 0f;
                    Wave2HitsDone = 0;
                    NextWave2HitAt = Wave2FirstHitDelay;

                    int defLvl = Simulation.BoostDefenseLevel(caster, CombatLevel);
                    sim.ApplyDefense(caster, caster, defLvl, Wave2Duration + Simulation.TickDt, DefenseAngle, ParryKind.None, source: this);

                    int selfIdx = caster.abilities.IndexOf(this);
                    if (selfIdx >= 0)
                        sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: caster.Position, secondaryId: CueWave2Start);
                }
                return;
            }

            if (Phase == NanayaEPhase.Wave2Slide)
            {
                float stepDist = (Wave2SlideDistance / Math.Max(0.05f, Wave2Duration)) * dt;
                if (stepDist > 1e-4f && !caster.IsRooted && caster.Knockback == null)
                {
                    if (sim.Nav != null && sim.Nav.IsLoaded)
                        caster.Position = Simulation.SlideStep(sim.Nav, caster.Position, Direction, stepDist);
                    else
                        caster.Position += Direction * stepDist;
                }

                while (Wave2HitsDone < Wave2HitCount && Timer + 1e-5f >= NextWave2HitAt)
                {
                    Wave2HitsDone++;
                    NextWave2HitAt += Wave2HitInterval;
                    bool isFinal = Wave2HitsDone >= Wave2HitCount;

                    var center = caster.Position + Direction * Wave2ForwardOffset;
                    float stunDur = isFinal ? Wave2FinalStunDuration : Wave2HitStunDuration;
                    ApplyWaveAreaHit(sim, caster, center, Wave2Radius, CombatLevel, RawWave2HitDamage(caster),
                        stunDur, Wave2PushDistance, Wave2PushDuration);

                    int selfIdx = caster.abilities.IndexOf(this);
                    if (selfIdx >= 0)
                        sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: center,
                            secondaryId: isFinal ? CueWave2Finish : CueWave2Tick);

                    if (!caster.IsAlive || caster.IsStunned)
                    {
                        CancelFlurry(sim, caster);
                        return;
                    }
                }

                if (Timer + 1e-5f >= Wave2Duration)
                    CancelFlurry(sim, caster);
            }
        }

        void ApplyWaveAreaHit(Simulation sim, Unit caster, Vector2 center, float radius, int baseLevel,
            float rawDamage, float stunDuration, float pushDistance, float pushDuration)
        {
            int attackLvl = Simulation.BoostCombatLevel(caster, baseLevel, out int clampDelta);
            int prevWaveLevel = waveLevel;
            waveLevel = attackLvl;
            try
            {
                var units = sim.Units;
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (!sim.CanHitEnemy(caster, u, isDirect: false))
                        continue;

                    var seen = sim.SeenPosition(caster, u);
                    float maxDist = radius + u.ExtraHullRadius;
                    if (Vector2.DistanceSquared(center, seen) > maxDist * maxDist)
                        continue;

                    var def = sim.ResolveDefense(u, attackLvl, Direction, caster.Position, canParry: false, out _, seen,
                        blockedDamage: sim.EstimateHitDamage(caster, u, rawDamage, magical: true),
                        attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                    if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                        continue;

                    float dealt = sim.ApplyMagicalDamage(caster, u, rawDamage, isDirect: false);
                    int selfIdx = caster.abilities.IndexOf(this);
                    if (selfIdx >= 0)
                        sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: u.Position, secondaryId: CueHit);
                    bool countered = rawDamage > 0f && sim.WasHitCountered(caster, u, dealt);
                    if (!countered && !stackHitIds.Contains(u.Id))
                    {
                        stackHitIds.Add(u.Id);
                        TohnoShikiD.RecordNanayaSkillHit(sim, caster, u);
                    }
                    if (u.IsAlive && !countered)
                    {
                        if (stunDuration > 0f)
                            sim.ApplyModifier<StunModifier>(u, caster, stunDuration, isDirect: false);
                        if (u.IsAlive && pushDistance > 0f && pushDuration > 0f)
                            sim.ApplyKnockback(u, caster, Direction, pushDistance, pushDuration, isDirect: false, source: this);
                    }
                    if (!caster.IsAlive || caster.IsStunned || Phase == NanayaEPhase.None)
                    {
                        CancelFlurry(sim, caster);
                        return;
                    }
                }
            }
            finally { waveLevel = prevWaveLevel; }
        }

        void CancelFlurry(Simulation sim, Unit caster)
        {
            Phase = NanayaEPhase.None;
            Timer = 0f;
            Wave2HitsDone = 0;
            NextWave2HitAt = 0f;
            stackHitIds.Clear();
            if (sim != null && caster != null && caster.abilities.IndexOf(this) >= 0)
                sim.RemoveDefense(caster, this);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) => CancelFlurry(sim, caster);
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => CancelFlurry(sim, caster);
        internal override void CancelActive(Simulation sim, Unit caster) => CancelFlurry(sim, caster);

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (displaced == owner && source != this && Phase != NanayaEPhase.None)
                CancelFlurry(sim, owner);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            CancelFlurry(sim, caster);
            Direction = Vector2.UnitX;
        }

        internal override bool HasSnapshotState =>
            Phase != NanayaEPhase.None
            || Timer != 0f
            || Direction != Vector2.UnitX
            || Wave2HitsDone != 0
            || NextWave2HitAt != 0f
            || stackHitIds.Count > 0;

        internal override void ResetSnapshotState()
        {
            Phase = NanayaEPhase.None;
            Timer = 0f;
            Direction = Vector2.UnitX;
            Wave2HitsDone = 0;
            NextWave2HitAt = 0f;
            stackHitIds.Clear();
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Phase);
            w.Write(Timer);
            w.Write(Direction.X);
            w.Write(Direction.Y);
            w.Write((byte)Math.Clamp(Wave2HitsDone, 0, 255));
            w.Write(NextWave2HitAt);
            w.Write((byte)Math.Min(stackHitIds.Count, 64));
            for (int i = 0; i < Math.Min(stackHitIds.Count, 64); i++)
                w.Write(stackHitIds[i]);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte phase = r.ReadByte();
            float timer = r.ReadSingle();
            var dir = new Vector2(r.ReadSingle(), r.ReadSingle());
            int hitsDone = r.ReadByte();
            float nextHitAt = r.ReadSingle();
            int hitCount = r.ReadByte();

            if (phase > (byte)NanayaEPhase.Wave2Slide
                || !(timer >= 0f && timer <= 15f)
                || !Simulation.IsFinite(dir) || dir.LengthSquared() < 1e-6f
                || hitsDone > Math.Max(32, Wave2HitCount)
                || !(nextHitAt >= 0f && nextHitAt <= 15f)
                || hitCount > 64)
            {
                throw new InvalidDataException("Bad NanayaE state.");
            }

            stackHitIds.Clear();
            for (int i = 0; i < hitCount; i++)
            {
                int id = r.ReadInt32();
                if (id < 0 || sim.GetUnit(id) == null)
                    throw new InvalidDataException("Bad NanayaE stack hit id.");
                stackHitIds.Add(id);
            }

            Phase = (NanayaEPhase)phase;
            Timer = timer;
            Direction = Vector2.Normalize(dir);
            Wave2HitsDone = hitsDone;
            NextWave2HitAt = nextHitAt;
        }
    }
}
