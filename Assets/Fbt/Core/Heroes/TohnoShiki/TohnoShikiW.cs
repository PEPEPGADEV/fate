using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Tohno Shiki W (<c>tohno_shiki_w</c>): rapid 7-slash frontal knife flurry with slight forward drift
    /// and a frontal LVL 1 <see cref="DefenseModifier"/> block active for the duration of the flurry.
    /// </summary>
    public sealed class TohnoShikiW : Ability
    {
        public const string Name = "tohno_shiki_w";
        public const int CueSlash = 1;
        public const int CueFinalSlash = 2;
        public const int CueHit = 3;

        public int CombatLevel { get; set; } = 1;
        public float FlurryDuration { get; private set; } = 0.72f;
        public int SlashCount { get; private set; } = 7;
        public float FirstSlashDelay { get; private set; } = 0.02f;
        public float SlashInterval { get; private set; } = 0.10f;
        public float HitForwardOffset { get; private set; } = 115f;
        public float HitRadius { get; private set; } = 160f;
        public float ForwardStepSpeed { get; private set; } = 90f;
        public float DamagePerHitMult { get; private set; } = 0.38f;
        public float HitStunDuration { get; private set; } = 0.22f;
        public float FinalStunDuration { get; private set; } = 0.45f;
        public float HitPushDistance { get; private set; } = 14f;
        public float HitPushDuration { get; private set; } = 0.08f;
        public float DefenseAngle { get; private set; } = 180f;

        public bool Active { get; internal set; }
        public float Elapsed { get; internal set; }
        public int SlashesDone { get; internal set; }
        public float NextSlashAt { get; internal set; }
        public Vector2 Direction { get; internal set; } = Vector2.UnitX;

        readonly List<int> stackHitIds = new List<int>(4);

        public static TohnoShikiW Of(Unit unit) => unit?.FindAbility<TohnoShikiW>();

        public static TohnoShikiW FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new TohnoShikiW
            {
                CombatLevel = Math.Max(1, (int)MathF.Round(Kv1.Float(kv, "CombatLevel", 1f))),
                CastTime = Math.Max(0.02f, Kv1.Float(values, "custom_cast_time", 0.06f)),
                Cooldown = Math.Max(0.5f, Kv1.Float(values, "custom_cooldown", 9.0f)),
                FlurryDuration = Math.Max(0.05f, Kv1.Float(values, "flurry_duration", 0.72f)),
                SlashCount = Math.Clamp((int)MathF.Round(Kv1.Float(values, "slash_count", 7f)), 1, 50),
                FirstSlashDelay = Math.Max(0f, Kv1.Float(values, "first_slash_delay", 0.02f)),
                SlashInterval = Math.Max(0.01f, Kv1.Float(values, "slash_interval", 0.10f)),
                HitForwardOffset = Math.Max(0f, Kv1.Float(values, "hit_forward_offset", 115f)),
                HitRadius = Math.Max(40f, Kv1.Float(values, "hit_radius", 160f)),
                ForwardStepSpeed = Math.Max(0f, Kv1.Float(values, "forward_step_speed", 90f)),
                DamagePerHitMult = Math.Max(0f, Kv1.Float(values, "damage_per_hit_mult", 0.38f)),
                HitStunDuration = Math.Max(0f, Kv1.Float(values, "hit_stun_duration", 0.22f)),
                FinalStunDuration = Math.Max(0f, Kv1.Float(values, "final_stun_duration", 0.45f)),
                HitPushDistance = Math.Max(0f, Kv1.Float(values, "hit_push_distance", 14f)),
                HitPushDuration = Math.Max(0f, Kv1.Float(values, "hit_push_duration", 0.08f)),
                DefenseAngle = Math.Clamp(Kv1.Float(values, "defense_angle", 180f), 1f, 360f),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public int EffectiveDefenseLevel(Unit caster) => Simulation.BoostDefenseLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => HitForwardOffset + HitRadius;
        public override float AreaHint => HitRadius;
        public override bool AimOnHudClick => true;
        public override Ability AltSlotAbility(Simulation sim, Unit caster) => caster?.FindAbility<NanayaW>();

        public float RawDamagePerHit(Unit caster) => (caster?.Agility ?? 0f) * DamagePerHitMult;
        public float RawTotalDamage(Unit caster) => RawDamagePerHit(caster) * SlashCount;

        internal override bool BlocksActions(Unit caster) => Active;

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

            Active = true;
            Elapsed = 0f;
            SlashesDone = 0;
            NextSlashAt = FirstSlashDelay;
            Direction = dir;
            stackHitIds.Clear();

            int defLvl = EffectiveDefenseLevel(caster);
            if (defLvl > 0 && DefenseAngle > 0f && FlurryDuration > 0f)
                sim.ApplyDefense(caster, caster, defLvl, FlurryDuration, DefenseAngle, ParryKind.None, source: this);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!Active) return;

            if (!caster.IsAlive || caster.IsStunned)
            {
                EndFlurry(sim, caster);
                return;
            }

            Elapsed += dt;

            var dir = Simulation.SafeForwardOr(Direction, caster.Facing);
            Direction = dir;

            if (ForwardStepSpeed > 0f && !caster.IsRooted && caster.Knockback == null && dt > 0f)
            {
                var desired = caster.Position + dir * (ForwardStepSpeed * dt);
                if (sim.Nav != null && sim.Nav.IsLoaded)
                    caster.Position = sim.Nav.TraceSegment(caster.Position, desired, out var safe) ? desired : safe;
                else
                    caster.Position = sim.ClampBlink(caster.Position, desired);
            }

            int attackLvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            float raw = RawDamagePerHit(caster);

            while (SlashesDone < SlashCount && Elapsed + 1e-5f >= NextSlashAt)
            {
                SlashesDone++;
                NextSlashAt += SlashInterval;
                bool isFinal = SlashesDone >= SlashCount;
                float stunDur = isFinal ? FinalStunDuration : HitStunDuration;
                var center = caster.Position + dir * HitForwardOffset;

                var units = sim.Units;
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (!sim.CanHitEnemy(caster, u, isDirect: false)) continue;

                    var seen = sim.SeenPosition(caster, u);
                    if (Vector2.Distance(center, seen) > HitRadius + u.ExtraHullRadius) continue;

                    var def = sim.ResolveDefense(u, attackLvl, dir, caster.Position, canParry: false, out _, seen,
                        blockedDamage: sim.EstimateHitDamage(caster, u, raw, magical: true),
                        attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                    if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                    int preTohno = TohnoShikiD.Of(caster)?.TohnoStacks ?? 0;
                    bool wasAlive = u.IsAlive;
                    float dealt = sim.ApplyMagicalDamage(caster, u, raw, isDirect: false);
                    EmitCue(sim, caster, CueHit, u.Position);
                    bool countered = raw > 0f && sim.WasHitCountered(caster, u, dealt);
                    if (!countered && !stackHitIds.Contains(u.Id))
                    {
                        stackHitIds.Add(u.Id);
                        TohnoShikiD.RecordTohnoSkillHit(sim, caster, u, preTohno, killedByHit: wasAlive && !u.IsAlive);
                    }
                    if (u.IsAlive && !countered)
                    {
                        if (stunDur > 0f)
                            sim.ApplyModifier<StunModifier>(u, caster, stunDur, isDirect: false);
                        if (u.IsAlive && HitPushDistance > 0f && HitPushDuration > 0f)
                            sim.ApplyKnockback(u, caster, dir, HitPushDistance, HitPushDuration, isDirect: false, source: this);
                    }

                    if (!Active || !caster.IsAlive || caster.IsStunned)
                    {
                        EndFlurry(sim, caster);
                        return;
                    }
                }

                EmitCue(sim, caster, isFinal ? CueFinalSlash : CueSlash, center);
            }

            if (Elapsed >= FlurryDuration - 1e-5f)
                EndFlurry(sim, caster);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) => EndFlurry(sim, caster);

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => EndFlurry(sim, caster);

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (Active && displaced == owner && source != this)
                EndFlurry(sim, owner);
        }

        internal override void CancelActive(Simulation sim, Unit caster) => EndFlurry(sim, caster);

        internal override void OnRoundReset(Simulation sim, Unit caster) => EndFlurry(sim, caster);

        void EndFlurry(Simulation sim, Unit caster)
        {
            bool wasActive = Active;
            ResetState();
            if (wasActive && sim != null && caster != null)
                sim.RemoveDefense(caster, this);
        }

        void ResetState()
        {
            Active = false;
            Elapsed = 0f;
            SlashesDone = 0;
            NextSlashAt = 0f;
            Direction = Vector2.UnitX;
            stackHitIds.Clear();
        }

        void EmitCue(Simulation sim, Unit caster, int cueId, Vector2 pos)
        {
            int selfIdx = caster.abilities.IndexOf(this);
            if (selfIdx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: pos, secondaryId: cueId);
        }

        internal override bool HasSnapshotState => Active;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(Active);
            w.Write(Elapsed);
            w.Write(SlashesDone);
            w.Write(NextSlashAt);
            w.Write(Direction.X);
            w.Write(Direction.Y);
            w.Write((byte)Math.Min(stackHitIds.Count, 64));
            for (int i = 0; i < Math.Min(stackHitIds.Count, 64); i++)
                w.Write(stackHitIds[i]);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            bool active = r.ReadBoolean();
            float elapsed = r.ReadSingle();
            int slashesDone = r.ReadInt32();
            float nextSlashAt = r.ReadSingle();
            var dir = new Vector2(r.ReadSingle(), r.ReadSingle());
            int hitCount = r.ReadByte();
            if (!float.IsFinite(elapsed) || elapsed < 0f || elapsed > 60f
                || slashesDone < 0 || slashesDone > 100
                || !float.IsFinite(nextSlashAt) || nextSlashAt < 0f || nextSlashAt > 60f
                || !Simulation.IsFinite(dir) || dir.LengthSquared() <= 1e-6f
                || hitCount > 64)
                throw new InvalidDataException("Bad TohnoShikiW state.");

            stackHitIds.Clear();
            for (int i = 0; i < hitCount; i++)
            {
                int id = r.ReadInt32();
                if (id < 0 || sim.GetUnit(id) == null)
                    throw new InvalidDataException("Bad TohnoShikiW stack hit id.");
                stackHitIds.Add(id);
            }

            Active = active;
            Elapsed = elapsed;
            SlashesDone = slashesDone;
            NextSlashAt = nextSlashAt;
            Direction = Vector2.Normalize(dir);
        }

        internal override void ResetSnapshotState() => ResetState();

        internal override void ValidateSnapshotState(Unit caster)
        {
            if (!Active) return;
            if (!float.IsFinite(Elapsed) || Elapsed < 0f || Elapsed > 60f
                || SlashesDone < 0 || SlashesDone > 100
                || !float.IsFinite(NextSlashAt) || NextSlashAt < 0f || NextSlashAt > 60f
                || !Simulation.IsFinite(Direction) || Direction.LengthSquared() <= 1e-6f)
                throw new InvalidDataException("Bad TohnoShikiW state.");
        }
    }
}
