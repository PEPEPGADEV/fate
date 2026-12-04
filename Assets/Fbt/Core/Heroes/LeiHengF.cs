using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Lei Heng F (lei_heng_f — Unrelenting Spirit: Chachihu):
    /// 0.32 s cast, 24 s cooldown. Immediately loads a full cylinder of Crimson Savage Tigermark Rounds,
    /// grants +30 Inner Strength, empowers Lei Heng with <see cref="LeiHengOverdriveModifier"/> (+95 move speed
    /// and Unbreakable focus for 6.5 s), and marks the targeted or nearest enemy within 1600 u with
    /// non-dispellable <see cref="LeiHengPreyModifier"/> (true-sight reveal, +12% incoming damage amp, and Unbreakable chip).
    /// </summary>
    public sealed class LeiHengF : Ability
    {
        public const string Name = "lei_heng_f";

        public float Duration { get; private set; } = 6.5f;
        public float BonusMoveSpeed { get; private set; } = 95f;
        public float PreyRadius { get; private set; } = 1600f;
        public float PreyDamageAmpPct { get; private set; } = 12f;
        public float InnerStrengthGain { get; private set; } = 30f;

        public int MarkedPreyId { get; internal set; } = -1;

        public static LeiHengF Of(Unit unit)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is LeiHengF found) return found;
            return null;
        }

        public static LeiHengF FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new LeiHengF
            {
                CastTime = Kv1.Float(values, "custom_cast_time", 0.32f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 24.0f),
                Duration = Kv1.Float(values, "duration", 6.5f),
                BonusMoveSpeed = Kv1.Float(values, "bonus_move_speed", 95f),
                PreyRadius = Kv1.Float(values, "prey_radius", 1600f),
                PreyDamageAmpPct = Kv1.Float(values, "prey_damage_amp_pct", 12f),
                InnerStrengthGain = Kv1.Float(values, "inner_strength_gain", 30f),
            };
        }

        public override float RangeHint => PreyRadius;
        public override bool AllowsOptionalUnitTarget(Unit caster) => true;
        public override bool AllowsPointTarget(Unit caster) => true;

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target)
        {
            if (target.Unit == null) return true;
            return sim.CanHitEnemy(caster, target.Unit, isDirect: true)
                && sim.IsVisibleToTeam(target.Unit, caster.Team);
        }

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (LeiHengOverdriveModifier.Of(caster) is LeiHengOverdriveModifier overdrive
                && overdrive.Remaining > 0f && overdrive.TotalDuration > 0f)
            {
                remainingSeconds = overdrive.Remaining;
                return Math.Clamp(overdrive.Remaining / overdrive.TotalDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        internal override bool RevealsTargetWithTrueSight(Unit owner, Unit target) =>
            LeiHengPreyModifier.HasFrom(target, owner);

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var aim = caster.CastTarget.Unit != null
                ? sim.SeenPosition(caster, caster.CastTarget.Unit)
                : caster.CastTarget.Point;
            if (Simulation.TryDirection(caster.Position, aim, out var dir, out _))
                Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var d = LeiHengD.Of(caster);
            d?.LoadFullCylinder(caster, LeiHengAmmoKind.Savage);
            d?.GainInnerStrength(sim, caster, InnerStrengthGain);

            if (!sim.IsAuthority || !caster.IsAlive) return;

            if (Duration > 0f)
            {
                var overdrive = sim.ApplyModifier<LeiHengOverdriveModifier>(caster, caster, Duration, isDirect: true);
                if (overdrive != null)
                {
                    overdrive.BonusMoveSpeed = BonusMoveSpeed;
                    overdrive.TotalDuration = Duration;
                    overdrive.Remaining = Math.Max(overdrive.Remaining, Duration);
                }
            }

            var prey = FindPreyTarget(sim, caster, target);
            ClearOwnPreyMarksExcept(sim, caster, prey);
            if (prey != null)
            {
                bool gaze = LeiHengTalents.HasPredatorGaze(caster);
                float preyDuration = Duration + (gaze ? LeiHengTalents.PredatorGazeBonusDuration : 0f);
                float preyAmp = PreyDamageAmpPct + (gaze ? LeiHengTalents.PredatorGazeBonusAmpPct : 0f);
                var mod = sim.ApplyModifier<LeiHengPreyModifier>(prey, caster, preyDuration, isDirect: true);
                if (mod != null)
                {
                    mod.DamageAmpPercent = preyAmp;
                    mod.TotalDuration = preyDuration;
                    mod.Remaining = Math.Max(mod.Remaining, preyDuration);
                    MarkedPreyId = prey.Id;
                }
            }
        }

        Unit FindPreyTarget(Simulation sim, Unit caster, CastTarget target)
        {
            float maxRadiusSq = PreyRadius * PreyRadius;

            if (target.Unit != null && sim.CanHitEnemy(caster, target.Unit, isDirect: true))
            {
                var seenTarget = sim.SeenPosition(caster, target.Unit);
                if (Vector2.DistanceSquared(caster.Position, seenTarget) <= maxRadiusSq)
                    return target.Unit;
            }

            Unit bestHero = null;
            float bestHeroDistSq = float.PositiveInfinity;
            Unit bestFallback = null;
            float bestFallbackDistSq = float.PositiveInfinity;

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!sim.CanHitEnemy(caster, u, isDirect: true)) continue;
                var seen = sim.SeenPosition(caster, u);
                if (Vector2.DistanceSquared(caster.Position, seen) > maxRadiusSq) continue;

                float aimDistSq = Vector2.DistanceSquared(target.Point, seen);
                if (u.Kind == UnitKind.Hero)
                {
                    if (aimDistSq < bestHeroDistSq)
                    {
                        bestHeroDistSq = aimDistSq;
                        bestHero = u;
                    }
                }
                else if (aimDistSq < bestFallbackDistSq)
                {
                    bestFallbackDistSq = aimDistSq;
                    bestFallback = u;
                }
            }

            return bestHero ?? bestFallback;
        }

        static void ClearOwnPreyMarksExcept(Simulation sim, Unit caster, Unit keep)
        {
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == keep) continue;
                u.modifiers.RemoveAll(m => m is LeiHengPreyModifier p && p.Caster == caster);
            }
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (MarkedPreyId < 0) return;
            var marked = sim.GetUnit(MarkedPreyId);
            if (marked == null || !LeiHengPreyModifier.HasFrom(marked, caster))
                MarkedPreyId = -1;
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (caster?.Casting == this)
                sim?.CancelCast(caster, startCooldown: false);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            MarkedPreyId = -1;
            if (sim.IsAuthority)
            {
                caster.modifiers.RemoveAll(m => m is LeiHengOverdriveModifier);
                ClearOwnPreyMarksExcept(sim, caster, keep: null);
            }
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            CancelActive(sim, caster);
            MarkedPreyId = -1;
            if (sim.IsAuthority)
            {
                caster.modifiers.RemoveAll(m => m is LeiHengOverdriveModifier);
                ClearOwnPreyMarksExcept(sim, caster, keep: null);
            }
        }

        internal override bool HasSnapshotState => MarkedPreyId >= 0;

        internal override void WriteState(BinaryWriter w) => w.Write(MarkedPreyId);

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            MarkedPreyId = r.ReadInt32();
            if (MarkedPreyId < -1 || (MarkedPreyId >= 0 && sim.GetUnit(MarkedPreyId) == null))
                throw new InvalidDataException("Bad LeiHengF snapshot state.");
        }

        internal override void ResetSnapshotState() => MarkedPreyId = -1;
    }
}
