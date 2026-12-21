using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Tohno Shiki G combo (<c>tohno_shiki_combo</c>, Mystic Eyes of Death Perception):
    /// removes his Mystic Eye Killer glasses after a short combo-anchored cast, revealing Lines of Death
    /// across the world. While glasses are off, Tohno gains bonus outgoing damage and movement speed,
    /// automatically slices incoming enemy LVL 1 projectiles in a frontal arc before they hit him, and
    /// permanently erodes his vision radius every second for the rest of the match. Pressing G again puts his
    /// glasses back on, ending the buffs and vision isolation while keeping the accumulated vision loss.
    /// </summary>
    public sealed class TohnoShikiCombo : Ability, ISpatialBarrierAbility
    {
        public const string Name = "tohno_shiki_combo";
        public const int CueGlassesOff = 1;
        public const int CueGlassesOn = 2;
        public const int CueSliceProjectile = 3;

        public float SatsujinkiCastTime { get; private set; } = 0.26f;
        public float RecastCooldown { get; private set; } = 1.0f;
        public float TrueTohnoToggleCooldown { get; private set; } = 5.0f;
        public float StartVisionRadius { get; private set; } = TohnoShikiD.DefaultBaseVisionRadius;
        public float VisionDecayPerSecond { get; private set; } = 25f;
        public float SatsujinkiVisionDecayPerSecond { get; private set; } = 18f;
        public float TrueTohnoVisionDecayPerSecond { get; private set; } = 12f;
        public float MinVisionRadius { get; private set; } = 180f;
        public float RoundVisionRestore { get; private set; } = 25f;
        public float OutgoingDamagePercent { get; private set; } = 0f;
        public float MoveSpeedPercent { get; private set; } = 12f;
        public float TrueTohnoMoveSpeedPercent { get; private set; } = 25f;
        public float ProjectileSliceRange { get; private set; } = 240f;
        public float ProjectileSliceAngle { get; private set; } = 150f;
        public float TohnoDomSliceAngleBonus { get; private set; } = 30f;
        public int ProjectileSliceMaxLevel { get; private set; } = 1;
        public int TrueTohnoSliceMaxLevel { get; private set; } = 1;

        /// <summary>Accumulated permanent vision cap for the entire match (persists across rounds; resets on fresh match / rematch / training reset).</summary>
        public float PermanentVisionRadius { get; private set; } = TohnoShikiD.DefaultBaseVisionRadius;

        public static TohnoShikiCombo Of(Unit unit) => unit?.FindAbility<TohnoShikiCombo>();

        public static bool IsActive(Unit unit) =>
            TohnoMysticEyesModifier.Of(unit) is TohnoMysticEyesModifier mod && mod.Active;

        public static TohnoShikiCombo FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            float startVis = Math.Max(200f, Kv1.Float(values, "start_vision_radius", TohnoShikiD.DefaultBaseVisionRadius));
            float minVis = Math.Clamp(Kv1.Float(values, "min_vision_radius", 180f), 80f, startVis);
            return new TohnoShikiCombo
            {
                CastTime = Math.Max(0.05f, Kv1.Float(values, "custom_cast_time", 0.72f)),
                SatsujinkiCastTime = Math.Max(0.05f, Kv1.Float(values, "satsujinki_cast_time", 0.26f)),
                Cooldown = Math.Max(1.0f, Kv1.Float(values, "custom_cooldown", 60.0f)),
                RecastCooldown = Math.Max(0.1f, Kv1.Float(values, "recast_cooldown", 1.0f)),
                TrueTohnoToggleCooldown = Math.Max(0.1f, Kv1.Float(values, "true_tohno_toggle_cooldown", 5.0f)),
                StartVisionRadius = startVis,
                VisionDecayPerSecond = Math.Max(1f, Kv1.Float(values, "vision_decay_per_second", 25f)),
                SatsujinkiVisionDecayPerSecond = Math.Max(1f, Kv1.Float(values, "satsujinki_vision_decay_per_second", 18f)),
                TrueTohnoVisionDecayPerSecond = Math.Max(1f, Kv1.Float(values, "true_tohno_vision_decay_per_second", 12f)),
                MinVisionRadius = minVis,
                RoundVisionRestore = Math.Max(0f, Kv1.Float(values, "round_vision_restore", 25f)),
                OutgoingDamagePercent = Math.Max(0f, Kv1.Float(values, "outgoing_damage_percent", 0f)),
                MoveSpeedPercent = Math.Max(0f, Kv1.Float(values, "move_speed_percent", 12f)),
                TrueTohnoMoveSpeedPercent = Math.Max(0f, Kv1.Float(values, "true_tohno_move_speed_percent", 25f)),
                ProjectileSliceRange = Math.Max(60f, Kv1.Float(values, "projectile_slice_range", 240f)),
                ProjectileSliceAngle = Math.Clamp(Kv1.Float(values, "projectile_slice_angle", 150f), 30f, 360f),
                TohnoDomSliceAngleBonus = Math.Clamp(Kv1.Float(values, "tohno_dom_slice_angle_bonus", 30f), 0f, 180f),
                ProjectileSliceMaxLevel = Math.Max(1, (int)MathF.Round(Kv1.Float(values, "projectile_slice_max_level", 1f))),
                TrueTohnoSliceMaxLevel = Math.Max(1, (int)MathF.Round(Kv1.Float(values, "true_tohno_slice_max_level", Kv1.Float(values, "tohno_dom_slice_max_level", 1f)))),
                PermanentVisionRadius = startVis,
            };
        }

        public override bool IsCombo => false;
        public override float CastTimeFor(Unit caster) =>
            TohnoShikiD.IsSatsujinki(caster) ? SatsujinkiCastTime : CastTime;
        public override float EffectiveCooldown(Unit caster)
        {
            float baseCd = TohnoShikiD.IsTrueTohno(caster) ? TrueTohnoToggleCooldown : Cooldown;
            return caster != null ? baseCd * caster.CooldownMultiplier : baseCd;
        }
        public float EffectiveRecastCooldown(Unit caster) => RecastCooldown;
        public float EffectiveMoveSpeedPercent(Unit caster) =>
            TohnoShikiD.IsTrueTohno(caster) ? TrueTohnoMoveSpeedPercent : MoveSpeedPercent;
        public float EffectiveVisionDecayPerSecond(Unit caster)
        {
            if (TohnoShikiD.IsTrueTohno(caster)) return TrueTohnoVisionDecayPerSecond;
            if (TohnoShikiD.IsSatsujinki(caster)) return SatsujinkiVisionDecayPerSecond;
            return VisionDecayPerSecond;
        }
        public int EffectiveProjectileSliceMaxLevel(Unit caster)
        {
            var d = TohnoShikiD.Of(caster);
            if (d != null && (d.Evolution == TohnoEvolution.TrueTohno || d.Evolution == TohnoEvolution.Satsujinki))
                return Math.Max(ProjectileSliceMaxLevel, TrueTohnoSliceMaxLevel);
            return ProjectileSliceMaxLevel;
        }
        public float EffectiveProjectileSliceAngle(Unit caster)
        {
            var d = TohnoShikiD.Of(caster);
            bool boosted = d != null && (d.Evolution == TohnoEvolution.Satsujinki || d.Evolution == TohnoEvolution.TrueTohno);
            return Math.Clamp(ProjectileSliceAngle + (boosted ? TohnoDomSliceAngleBonus : 0f), 30f, 360f);
        }
        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            !TohnoShikiD.IsPureNanaya(caster) || TohnoShikiD.IsVoidTrialActive(caster);
        public override Ability AltSlotAbility(Simulation sim, Unit caster) => null;
        public override bool IsToggleOn(Unit caster) => IsActive(caster);
        internal override bool GrantsTrueSightInVision(Unit owner) => IsActive(owner);
        internal override bool TryModifyVision(Unit owner, float baseRadius, out VisionProfile profile)
        {
            if (IsActive(owner) && TohnoShikiD.IsTrueTohno(owner))
            {
                profile = VisionProfile.Circle(baseRadius, unobstructed: true);
                return true;
            }
            profile = default;
            return false;
        }
        internal override bool HasSnapshotState => true;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(PermanentVisionRadius);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            float permVis = r.ReadSingle();
            if (!float.IsFinite(permVis) || permVis < 0f || permVis > 10000f)
                throw new InvalidDataException("Bad TohnoShikiCombo state.");
            PermanentVisionRadius = Math.Clamp(permVis, MinVisionRadius, StartVisionRadius);
        }

        internal override void ResetSnapshotState() => PermanentVisionRadius = StartVisionRadius;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (TohnoMysticEyesModifier.Of(caster) is TohnoMysticEyesModifier mod && mod.Active)
            {
                float span = Math.Max(1f, mod.StartVisionRadius - mod.MinVisionRadius);
                float left = Math.Max(0f, mod.CurrentVisionRadius - mod.MinVisionRadius);
                remainingSeconds = mod.VisionDecayPerSecond > 0.01f ? left / mod.VisionDecayPerSecond : 0f;
                return Math.Clamp(left / span, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            if (!IsActive(caster))
            {
                handled = false;
                return false;
            }

            if (caster == null || !caster.IsAlive || caster.IsStunned || caster.HasModifierActionBlocker
                || !IsReadyFor(sim, caster))
            {
                handled = false;
                return true;
            }

            bool inVoid = TohnoShikiD.IsVoidTrialActive(caster);
            PutGlassesOn(sim, caster, startCooldown: !inVoid);
            handled = true;
            return true;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (caster == null || !caster.IsAlive) return;
            bool inVoid = TohnoShikiD.IsVoidTrialActive(caster);

            if (IsActive(caster))
            {
                PutGlassesOn(sim, caster, startCooldown: !inVoid);
                return;
            }

            // Override default full cooldown with toggle lockout (1 s for both base & True Tohno) before glasses can be put back on.
            CooldownRemaining = sim.Wtf ? 0f : (inVoid ? 0.35f : RecastCooldown);

            float startCur = Math.Clamp(PermanentVisionRadius, MinVisionRadius, StartVisionRadius);
            var mod = TohnoMysticEyesModifier.Of(caster)
                ?? sim.ApplyModifier<TohnoMysticEyesModifier>(caster, caster, 9999f, bypassInvulnerability: inVoid);
            if (mod != null)
            {
                mod.Active = true;
                mod.StartVisionRadius = StartVisionRadius;
                mod.VisionDecayPerSecond = EffectiveVisionDecayPerSecond(caster);
                mod.MinVisionRadius = MinVisionRadius;
                mod.CurrentVisionRadius = startCur;
                mod.OutgoingDamagePct = OutgoingDamagePercent;
                mod.MoveSpeedPct = EffectiveMoveSpeedPercent(caster);
            }

            EmitCue(sim, caster, CueGlassesOff, caster.Position);
        }

        internal void PutGlassesOn(Simulation sim, Unit caster, bool startCooldown)
        {
            if (caster == null) return;
            var mod = TohnoMysticEyesModifier.Of(caster);
            bool wasActive = mod != null && mod.Active;
            if (mod != null)
            {
                PermanentVisionRadius = Math.Clamp(mod.CurrentVisionRadius, MinVisionRadius, StartVisionRadius);
                mod.CurrentVisionRadius = PermanentVisionRadius;
                mod.Active = false;
                if (PermanentVisionRadius >= StartVisionRadius - 0.5f)
                    caster.modifiers.Remove(mod);
            }
            if (TohnoShikiD.Of(caster) is TohnoShikiD stance)
                stance.OnMysticEyesEnded();
            if (startCooldown)
                ApplyCompleteCooldown(sim, caster);
            if (wasActive && sim != null)
                EmitCue(sim, caster, CueGlassesOn, caster.Position);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (caster == null || !caster.IsAlive) return;
            var mod = TohnoMysticEyesModifier.Of(caster);
            if (mod != null && mod.Active)
            {
                mod.VisionDecayPerSecond = EffectiveVisionDecayPerSecond(caster);
                mod.MoveSpeedPct = EffectiveMoveSpeedPercent(caster);
                if (TrueTohnoCombo.Of(caster)?.Active != true && !TohnoShikiD.IsVoidTrialActive(caster))
                    mod.StepVision(dt);
                PermanentVisionRadius = mod.CurrentVisionRadius;
            }
            else if (PermanentVisionRadius < StartVisionRadius - 0.5f && mod == null && sim.IsAuthority)
            {
                // Restore passive permanent vision cap if the modifier was cleared outside round reset.
                var restored = sim.ApplyModifier<TohnoMysticEyesModifier>(caster, caster, 9999f);
                if (restored != null)
                {
                    restored.Active = false;
                    restored.StartVisionRadius = StartVisionRadius;
                    restored.VisionDecayPerSecond = EffectiveVisionDecayPerSecond(caster);
                    restored.MinVisionRadius = MinVisionRadius;
                    restored.CurrentVisionRadius = PermanentVisionRadius;
                    restored.OutgoingDamagePct = OutgoingDamagePercent;
                    restored.MoveSpeedPct = EffectiveMoveSpeedPercent(caster);
                }
            }
        }

        void ISpatialBarrierAbility.ResolveSpatialBarrier(Simulation sim, Unit owner)
        {
            if (sim == null || owner == null || !owner.IsAlive) return;
            if (!IsActive(owner)) return;
            if (owner.IsStunned || owner.HasModifierActionBlocker || owner.IsHiddenFromMap || owner.IsHiddenByItem) return;

            var facingDir = owner.Facing.LengthSquared() > 1e-6f ? Vector2.Normalize(owner.Facing) : Vector2.UnitX;
            float sliceAngle = EffectiveProjectileSliceAngle(owner);
            int maxSliceLevel = EffectiveProjectileSliceMaxLevel(owner);
            float halfRad = sliceAngle * 0.5f * (MathF.PI / 180f);
            float cosHalf = MathF.Cos(halfRad);
            int selfIdx = owner.abilities.IndexOf(this);

            for (int i = 0; i < sim.Projectiles.Count; i++)
            {
                var p = sim.Projectiles[i];
                if (p.PendingEnd != null || p.Team == owner.Team) continue;
                if (!p.Params.HitUnits || !p.Params.CollideWithAttacks || p.Params.Level <= 0) continue;
                if (p.Params.BypassInvulnerability) continue;

                var source = sim.GetUnit(p.SourceId);
                if (source != null && p.SourceItem == ItemId.None
                    && p.AbilityIndex >= 0 && p.AbilityIndex < source.abilities.Count
                    && source.abilities[p.AbilityIndex].IsCombo)
                    continue;

                var attacker = sim.EffectiveProjectileAttacker(p, source);
                int effProjLvl = Simulation.BoostLevelAgainst(attacker, owner, p.Params.Level, 0,
                    minLevel: 1, isItem: p.SourceItem != ItemId.None);
                if (effProjLvl > maxSliceLevel) continue;

                // Evaluate the tick travel segment [p.From, p.Position] so fast LVL 1 projectiles never tunnel past.
                Vector2 seg = p.Position - p.From;
                float segLenSq = seg.LengthSquared();
                float t = segLenSq > 1e-6f
                    ? Math.Clamp(Vector2.Dot(owner.Position - p.From, seg) / segLenSq, 0f, 1f)
                    : 1f;
                Vector2 closest = p.From + seg * t;

                float reach = ProjectileSliceRange + MathF.Min(40f, p.Params.Radius * 0.5f);
                Vector2 toCut = closest - owner.Position;
                float distSq = toCut.LengthSquared();
                if (distSq > reach * reach) continue;

                // Require the projectile intercept point (or its approach origin if sweeping through center) to be in front.
                if (distSq > 1e-4f)
                {
                    float dist = MathF.Sqrt(distSq);
                    if (Vector2.Dot(facingDir, toCut / dist) < cosHalf) continue;
                }
                else
                {
                    Vector2 fromOffset = p.From - owner.Position;
                    float fromLenSq = fromOffset.LengthSquared();
                    if (fromLenSq <= 1e-4f || Vector2.Dot(facingDir, fromOffset / MathF.Sqrt(fromLenSq)) < cosHalf)
                        continue;
                }

                // Place the cut cue cleanly on the incoming segment in front of Tohno.
                Vector2 cutPos = closest;
                if (distSq < 55f * 55f && segLenSq > 1e-4f)
                {
                    Vector2 backDir = -Vector2.Normalize(seg);
                    cutPos = owner.Position + backDir * MathF.Min(70f, ProjectileSliceRange * 0.45f);
                }

                p.Position = cutPos;
                p.PendingEnd = ProjectileEnd.Blocked;
                if (selfIdx >= 0)
                    sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, selfIdx, position: cutPos, secondaryId: CueSliceProjectile);
            }
        }

        internal override void ForceEndCombo(Simulation sim, Unit caster)
        {
            if (caster == null) return;
            if (caster.Casting == this) sim.CancelCast(caster, startCooldown: false);
            PutGlassesOn(sim, caster, startCooldown: false);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            if (caster == null) return;
            if (caster.Casting == this) sim.CancelCast(caster, startCooldown: false);
            PutGlassesOn(sim, caster, startCooldown: false);
            if (RoundVisionRestore > 0f && PermanentVisionRadius < StartVisionRadius - 0.5f)
            {
                PermanentVisionRadius = Math.Min(StartVisionRadius, PermanentVisionRadius + RoundVisionRestore);
                var mod = TohnoMysticEyesModifier.Of(caster);
                if (mod != null)
                {
                    mod.CurrentVisionRadius = PermanentVisionRadius;
                    if (PermanentVisionRadius >= StartVisionRadius - 0.5f)
                        caster.modifiers.Remove(mod);
                }
            }
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            if (caster == null) return;
            var mod = TohnoMysticEyesModifier.Of(caster);
            if (mod == null) return;
            PermanentVisionRadius = Math.Clamp(mod.CurrentVisionRadius, MinVisionRadius, StartVisionRadius);
            mod.CurrentVisionRadius = PermanentVisionRadius;
            mod.Active = false;
            if (PermanentVisionRadius >= StartVisionRadius - 0.5f)
                caster.modifiers.Remove(mod);
        }

    }

    /// <summary>
    /// Mystic Eyes of Death Perception state from <see cref="TohnoShikiCombo"/>:
    /// while <see cref="Active"/> is true (glasses off), isolates Tohno's vision, continuously shrinks his
    /// permanent vision cap every second, and grants bonus outgoing damage and movement speed.
    /// When glasses are put back on (<see cref="Active"/> = false), buffs and vision isolation end,
    /// while the reduced <see cref="VisionRadiusCap"/> persists permanently for the rest of the match.
    /// Must be registered append-only in <see cref="ModifierTypes"/>.
    /// </summary>
    public sealed class TohnoMysticEyesModifier : Modifier
    {
        public bool Active { get; internal set; } = true;
        public float Elapsed { get; internal set; }
        public float StartVisionRadius { get; internal set; } = TohnoShikiD.DefaultBaseVisionRadius;
        public float VisionDecayPerSecond { get; internal set; } = 25f;
        public float MinVisionRadius { get; internal set; } = 180f;
        public float CurrentVisionRadius { get; internal set; } = TohnoShikiD.DefaultBaseVisionRadius;
        public float OutgoingDamagePct { get; internal set; } = 0f;
        public float MoveSpeedPct { get; internal set; } = 12f;

        public static TohnoMysticEyesModifier Of(Unit unit) => unit?.FindModifier<TohnoMysticEyesModifier>();

        /// <summary>0 = fresh full vision, 1 = vision collapsed to <see cref="MinVisionRadius"/>.</summary>
        public float VisionStrain01
        {
            get
            {
                float span = StartVisionRadius - MinVisionRadius;
                if (span <= 1f) return 1f;
                return Math.Clamp((StartVisionRadius - CurrentVisionRadius) / span, 0f, 1f);
            }
        }

        public override bool InfiniteDuration => true;
        public override bool SurvivesDeath => true;
        public override bool SurvivesRoundReset => true;
        public override bool IsolatesOwnerVision => Active;
        public override float VisionRadiusCap => Active || CurrentVisionRadius < StartVisionRadius - 0.5f ? CurrentVisionRadius : -1f;
        public override float OutgoingDamagePercent => Active ? OutgoingDamagePct : 0f;
        public override float MoveSpeedPercent => Active ? MoveSpeedPct : 0f;
        internal override bool RemovedOnCasterLoadoutChange => true;

        internal void StepVision(float dt)
        {
            Elapsed += dt;
            CurrentVisionRadius = Math.Max(MinVisionRadius, CurrentVisionRadius - dt * VisionDecayPerSecond);
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(Active);
            w.Write(Elapsed);
            w.Write(StartVisionRadius);
            w.Write(VisionDecayPerSecond);
            w.Write(MinVisionRadius);
            w.Write(CurrentVisionRadius);
            w.Write(OutgoingDamagePct);
            w.Write(MoveSpeedPct);
        }

        internal override void Read(BinaryReader r)
        {
            bool active = r.ReadBoolean();
            float elapsed = r.ReadSingle();
            float startVis = r.ReadSingle();
            float decay = r.ReadSingle();
            float minVis = r.ReadSingle();
            float curVis = r.ReadSingle();
            float dmgPct = r.ReadSingle();
            float msPct = r.ReadSingle();

            if (!float.IsFinite(elapsed) || elapsed < 0f || elapsed > 3600f
                || !float.IsFinite(startVis) || startVis < 50f || startVis > 10000f
                || !float.IsFinite(decay) || decay < 0f || decay > 5000f
                || !float.IsFinite(minVis) || minVis < 0f || minVis > startVis
                || !float.IsFinite(curVis) || curVis < 0f || curVis > startVis + 1f
                || !float.IsFinite(dmgPct) || dmgPct < 0f || dmgPct > 500f
                || !float.IsFinite(msPct) || msPct < 0f || msPct > 500f)
            {
                throw new InvalidDataException("Bad TohnoMysticEyesModifier.");
            }

            Active = active;
            Elapsed = elapsed;
            StartVisionRadius = startVis;
            VisionDecayPerSecond = decay;
            MinVisionRadius = minVis;
            CurrentVisionRadius = curVis;
            OutgoingDamagePct = dmgPct;
            MoveSpeedPct = msPct;
        }
    }
}
