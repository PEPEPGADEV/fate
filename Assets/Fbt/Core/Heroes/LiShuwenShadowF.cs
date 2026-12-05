using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum LiShuwenShadowFStage : byte
    {
        None = 0,
        Dashing = 1,
        Striking = 2,
    }

    /// <summary>
    /// Li Shuwen Red #1 (<see cref="LiShuwenTalents.LethalShadow"/>) active F:
    /// Instantly grants Li Shuwen 3 s invisibility while launching a shadow clone to the clicked point.
    /// On hitting an enemy, the clone strikes (Pure, LVL 1, x2 backstab, never breaking Li Shuwen's invisibility),
    /// severely shrinks the enemy's vision radius (3 s), slows them by 90% decaying back to normal over 1 s,
    /// and scrambles their active skill/item keybinds for 1.5 s.
    /// </summary>
    public sealed class LiShuwenShadowF : Ability
    {
        public const string Name = "li_shuwen_shadow_f";

        public const short CueLaunch = 1;
        public const short CueDissolve = 2;
        public const short CueHitBase = 100; // 100 + (victimId & 63)

        public int CombatLevel { get; private set; } = 1;
        public float CloneRange { get; private set; } = 850f;
        public float CloneSpeed { get; private set; } = 1560f;
        public float CloneHitRadius { get; private set; } = 65f;
        public float CloneForwardHitRadius { get; private set; } = 115f;
        public float StrikeDuration { get; private set; } = 0.24f;
        public float DamageMultiplier { get; private set; } = 2.0f;
        public float InvisDuration { get; private set; } = 3.0f;
        public float VisionReductionPercent { get; private set; } = 75f;
        public float VisionDuration { get; private set; } = 3.0f;
        public float SlowPercent { get; private set; } = 90f;
        public float SlowDuration { get; private set; } = 1.0f;
        public float ScrambleDuration { get; private set; } = 1.5f;
        public float MinEffectRangeFraction { get; private set; } = 0.25f;

        public LiShuwenShadowFStage Stage { get; private set; }
        public bool Active => Stage != LiShuwenShadowFStage.None;
        public Vector2 CloneStart { get; private set; }
        public Vector2 ClonePos { get; private set; }
        public Vector2 CloneTarget { get; private set; }
        public Vector2 CloneDir { get; private set; }
        public float Timer { get; private set; }
        public int HitTargetId { get; private set; } = -1;

        public static LiShuwenShadowF FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new LiShuwenShadowF
            {
                CastTime = Kv1.Float(values, "custom_cast_time", 0f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 18f),
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 1f)),
                CloneRange = Math.Max(100f, Kv1.Float(values, "clone_range", 850f)),
                CloneSpeed = Math.Max(400f, Kv1.Float(values, "clone_speed", 1560f)),
                CloneHitRadius = Math.Max(30f, Kv1.Float(values, "clone_hit_radius", 65f)),
                CloneForwardHitRadius = Math.Max(40f, Kv1.Float(values, "clone_forward_hit_radius", 115f)),
                StrikeDuration = Math.Max(0.05f, Kv1.Float(values, "strike_duration", 0.24f)),
                DamageMultiplier = Math.Max(0f, Kv1.Float(values, "damage_multiplier", 2.0f)),
                InvisDuration = Math.Max(0.1f, Kv1.Float(values, "invis_duration", 3.0f)),
                VisionReductionPercent = Math.Clamp(Kv1.Float(values, "vision_reduction_percent", 75f), 0f, 95f),
                VisionDuration = Math.Max(0.1f, Kv1.Float(values, "vision_duration", 3.0f)),
                SlowPercent = Math.Clamp(Kv1.Float(values, "slow_percent", 90f), 0f, 99f),
                SlowDuration = Math.Max(0.1f, Kv1.Float(values, "slow_duration", 1.0f)),
                ScrambleDuration = Math.Max(0.1f, Kv1.Float(values, "scramble_duration", 1.5f)),
                MinEffectRangeFraction = Math.Clamp(Kv1.Float(values, "min_effect_range_fraction", 0.25f), 0f, 0.95f),
            };
        }

        public static LiShuwenShadowF Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.LiShuwen && unit.Abilities.Count > 9 && unit.Abilities[9] is LiShuwenShadowF sf)
                return sf;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is LiShuwenShadowF found) return found;
            return null;
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => LiShuwenTalents.EffectiveSkillLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Pure;
        public override DamageKind DamageKindFor(Unit caster) => LiShuwenTalents.SkillDamageKind(caster);
        public override float RangeHint => CloneRange;
        public override float AreaHint => CloneHitRadius;
        public override bool AimOnHudClick => true;
        internal override bool PreservesMoveOnCast => true;

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            LiShuwenTalents.HasLethalShadow(caster);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var aimPoint = target.Point;
            Vector2 dir;
            float travel;
            if (Simulation.TryDirection(caster.Position, aimPoint, out var rawDir, out double dist) && dist >= 10.0)
            {
                dir = rawDir;
                travel = (float)Math.Min(dist, CloneRange);
            }
            else
            {
                dir = Simulation.SafeForward(caster);
                travel = CloneRange;
            }

            if (sim.IsAuthority && InvisDuration > 0f)
            {
                caster.modifiers.RemoveAll(m => m is InvisibleModifier);
                caster.modifiers.Add(new InvisibleModifier
                {
                    Parent = caster,
                    Caster = caster,
                    Remaining = InvisDuration,
                });
            }

            CloneStart = caster.Position;
            ClonePos = caster.Position;
            CloneTarget = caster.Position + dir * travel;
            CloneDir = dir;
            Stage = LiShuwenShadowFStage.Dashing;
            Timer = 0f;
            HitTargetId = -1;

            EmitCue(sim, caster, CueLaunch, ClonePos);
        }

        public float EffectiveCloneSpeed(Unit caster) =>
            CloneSpeed * (LiShuwenD.Of(caster)?.DestructionSpeedMultiplier(caster) ?? 1f);

        internal override void StepAlways(Simulation sim, Unit caster)
        {
            if (Stage == LiShuwenShadowFStage.None) return;
            float clock = caster.IsAlive ? caster.TimeScale : sim.GlobalTimeScale;
            float dt = Simulation.TickDt * clock;
            if (dt <= 0f) return;

            if (Stage == LiShuwenShadowFStage.Striking)
            {
                Timer -= dt;
                if (Timer <= 1e-4f) ClearClone();
                return;
            }

            // Stage == Dashing
            var prevPos = ClonePos;
            var toDest = CloneTarget - prevPos;
            float remDist = toDest.Length();
            float stepDist = EffectiveCloneSpeed(caster) * dt;
            bool arrived = remDist <= stepDist + 1e-3f;
            var desired = arrived ? CloneTarget : prevPos + CloneDir * stepDist;

            bool hitWall = false;
            if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceDashSegment(prevPos, desired, out var safe))
            {
                desired = safe;
                hitWall = true;
            }
            ClonePos = desired;

            var hit = FindClosestEnemyOnSegment(sim, caster, prevPos, ClonePos, out var hitSeen);
            if (hit != null)
            {
                Stage = LiShuwenShadowFStage.Striking;
                Timer = StrikeDuration;
                HitTargetId = hit.Id;
                ResolveCloneStrike(sim, caster, hit, hitSeen, CloneDir);
                return;
            }

            if (arrived || hitWall)
            {
                EmitCue(sim, caster, CueDissolve, ClonePos);
                ClearClone();
            }
        }

        Unit FindClosestEnemyOnSegment(Simulation sim, Unit caster, Vector2 a, Vector2 b, out Vector2 bestSeen)
        {
            var ab = b - a;
            float stepLen = ab.Length();
            var stepDir = stepLen > 1e-4f ? ab / stepLen : CloneDir;
            float forwardR = Math.Max(CloneHitRadius, CloneForwardHitRadius);

            Unit best = null;
            float bestEntry = float.MaxValue;
            float bestPerpSq = float.MaxValue;
            bestSeen = default;

            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var enemy = units[i];
                if (!enemy.IsAlive || !sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                var seen = sim.SeenPosition(caster, enemy);
                var toEnemy = seen - a;
                float along = Vector2.Dot(toEnemy, stepDir);
                var perp = toEnemy - stepDir * along;
                float perpSq = perp.LengthSquared();
                if (!Simulation.TryStepEllipseEntry(CloneHitRadius, forwardR, along, perpSq, stepLen, out float entry))
                    continue;
                float contactAlong = Math.Clamp(along - entry, 0f, stepLen);
                if (contactAlong < bestEntry - 1e-3f || (MathF.Abs(contactAlong - bestEntry) <= 1e-3f && perpSq < bestPerpSq))
                {
                    best = enemy;
                    bestEntry = contactAlong;
                    bestPerpSq = perpSq;
                    bestSeen = seen;
                }
            }
            return best;
        }

        void ResolveCloneStrike(Simulation sim, Unit caster, Unit enemy, Vector2 seen, Vector2 dir)
        {
            float rawDmg = caster.Agility * DamageMultiplier;
            var def = sim.ResolveDefense(enemy, EffectiveCombatLevel(caster), dir, ClonePos, canParry: false, out _, seen,
                blockedDamage: LiShuwenTalents.EstimateSkillDamage(sim, caster, enemy, rawDmg, ClonePos));
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return;

            float dealt = LiShuwenTalents.DealSkillDamage(sim, caster, enemy, rawDmg,
                isDirect: false, attackOrigin: ClonePos, breaksInvisibility: false);
            bool countered = sim.IsAuthority ? dealt <= 0f : LiShuwenF.Of(enemy)?.Stage == LiShuwenFStage.Stance;
            if (countered) return;

            if (sim.IsAuthority && enemy.IsAlive)
            {
                float traveled = Vector2.Distance(CloneStart, ClonePos);
                float rangeFrac = CloneRange > 1e-4f ? traveled / CloneRange : 1f;
                float effectScale = rangeFrac < MinEffectRangeFraction
                    ? 0f
                    : Math.Clamp(rangeFrac, MinEffectRangeFraction, 1f);
                if (effectScale > 0f)
                {
                    var blind = sim.ApplyModifier<LiShuwenShadowBlindModifier>(enemy, caster, VisionDuration, isDirect: false);
                    if (blind != null)
                    {
                        blind.TotalDuration = Math.Max(blind.TotalDuration, VisionDuration);
                        blind.VisionReductionPercent = VisionReductionPercent * effectScale;
                        blind.SlowDuration = SlowDuration;
                        blind.SlowRemaining = SlowDuration;
                        blind.MaxSlowPercent = SlowPercent * effectScale;
                    }
                }
                LiShuwenDisorientModifier.ApplyScramble(sim, caster, enemy, ScrambleDuration);
            }

            EmitCue(sim, caster, (short)(CueHitBase + (enemy.Id & 63)), enemy.Position);
        }

        void EmitCue(Simulation sim, Unit caster, short cue, Vector2 pos)
        {
            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: pos, secondaryId: cue);
        }

        void ClearClone()
        {
            Stage = LiShuwenShadowFStage.None;
            Timer = 0f;
            HitTargetId = -1;
        }

        internal override void CancelActive(Simulation sim, Unit caster) => ClearClone();

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            ClearClone();
            ResetSnapshotState();
        }

        internal override void ResetSnapshotState()
        {
            Stage = LiShuwenShadowFStage.None;
            CloneStart = default;
            ClonePos = default;
            CloneTarget = default;
            CloneDir = default;
            Timer = 0f;
            HitTargetId = -1;
        }

        internal override bool HasSnapshotState => Stage != LiShuwenShadowFStage.None;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(CloneStart.X);
            w.Write(CloneStart.Y);
            w.Write(ClonePos.X);
            w.Write(ClonePos.Y);
            w.Write(CloneTarget.X);
            w.Write(CloneTarget.Y);
            w.Write(CloneDir.X);
            w.Write(CloneDir.Y);
            w.Write(Timer);
            w.Write(HitTargetId);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte stage = r.ReadByte();
            float sx = r.ReadSingle(), sy = r.ReadSingle();
            float cx = r.ReadSingle(), cy = r.ReadSingle();
            float tx = r.ReadSingle(), ty = r.ReadSingle();
            float dx = r.ReadSingle(), dy = r.ReadSingle();
            Timer = r.ReadSingle();
            HitTargetId = r.ReadInt32();

            if (stage > (byte)LiShuwenShadowFStage.Striking
                || !float.IsFinite(sx) || !float.IsFinite(sy)
                || !float.IsFinite(cx) || !float.IsFinite(cy)
                || !float.IsFinite(tx) || !float.IsFinite(ty)
                || !float.IsFinite(dx) || !float.IsFinite(dy)
                || !(Timer >= 0f && Timer <= 30f)
                || HitTargetId < -1 || (HitTargetId >= 0 && sim.GetUnit(HitTargetId) == null))
                throw new InvalidDataException("Bad LiShuwenShadowF state.");

            Stage = (LiShuwenShadowFStage)stage;
            CloneStart = new Vector2(sx, sy);
            ClonePos = new Vector2(cx, cy);
            CloneTarget = new Vector2(tx, ty);
            var d = new Vector2(dx, dy);
            CloneDir = d.LengthSquared() > 1e-6f ? Vector2.Normalize(d) : default;
        }
    }

    /// <summary>
    /// Vision blind and decaying movement slow debuff applied by <see cref="LiShuwenShadowF"/>:
    /// shrinks vision radius for its full duration and applies a steep movement slow that decays linearly back to 0%.
    /// </summary>
    public sealed class LiShuwenShadowBlindModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = 3.0f;
        public float VisionReductionPercent { get; internal set; } = 75f;
        public float SlowRemaining { get; internal set; } = 1.0f;
        public float SlowDuration { get; internal set; } = 1.0f;
        public float MaxSlowPercent { get; internal set; } = 90f;

        public float CurrentSlowPercent =>
            SlowDuration > 1e-4f && SlowRemaining > 0f
                ? MaxSlowPercent * Math.Clamp(SlowRemaining / SlowDuration, 0f, 1f)
                : 0f;

        public override float VisionRadiusPercent => -VisionReductionPercent;
        public override float MoveSpeedPercent => -CurrentSlowPercent;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        public static LiShuwenShadowBlindModifier Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is LiShuwenShadowBlindModifier m) return m;
            return null;
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (SlowRemaining > 0f)
                SlowRemaining = Math.Max(0f, SlowRemaining - dt);
            return base.StepModifier(sim, unit, dt, ref syncTime);
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write(VisionReductionPercent);
            w.Write(SlowRemaining);
            w.Write(SlowDuration);
            w.Write(MaxSlowPercent);
        }

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            VisionReductionPercent = r.ReadSingle();
            SlowRemaining = r.ReadSingle();
            SlowDuration = r.ReadSingle();
            MaxSlowPercent = r.ReadSingle();
            if (!(TotalDuration > 0f && TotalDuration <= 60f)
                || !(VisionReductionPercent >= 0f && VisionReductionPercent <= 99f)
                || !(SlowRemaining >= 0f && SlowRemaining <= 60f)
                || !(SlowDuration >= 0f && SlowDuration <= 60f)
                || !(MaxSlowPercent >= 0f && MaxSlowPercent <= 100f))
                throw new InvalidDataException("Bad LiShuwenShadowBlind modifier.");
        }
    }
}
