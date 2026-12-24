using System;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Cue IDs emitted via <see cref="Ability.EmitCue"/> (<see cref="SimEventKind.AbilityCue"/>)
    /// so <c>OkadaLoadoutView</c> drives VFX, clone trails, and audio on the single <see cref="SimEvent"/> pipeline.
    /// </summary>
    public static class OkadaCues
    {
        // Q — Reduced Earth (non-target reverse blink-pierce)
        public const int QBlink = 1;
        public const int QPierce = 2;
        public const int QClonePierceLeft = 3;
        public const int QClonePierceRight = 4;
        public const int QHit = 5;

        // W — Feint Backstep + Iaido Decoy Clone
        public const int WSlash = 10;
        public const int WCloneStart = 11;
        public const int WCloneSlash = 12;
        public const int WSwap = 13;

        // E — Iaido Stance (matches W decoy visually for mindgames; recasts or auto-intercepts into deadly lunge)
        public const int EIaidoStance = 20;
        public const int EIaidoDash = 24;
        public const int EIaidoHit = 25;

        // D — Manslayer & Blade Deflect Parry
        public const int DActivate = 30;
        public const int DSkyProc = 31;
        public const int DParryStart = 32;
        public const int DParryHigh = 33;
        public const int DParryEvade = 34;
        public const int DParryLow = 35;
        public const int DParryPierced = 36;

        // F — Hitokiri Pincers (AoE 2/3-phantom pull + stun)
        public const int FCloneSpawn = 40;
        public const int FCloneDash = 41;
        public const int FCloneHit = 42;

        // T — Domain of Silence (compact stealth slash dome + ambush emerge)
        public const int RStart = 50;
        public const int RStrike = 51;
        public const int RLastStrikeHit = 53;
        public const int RBroken = 54;

        // G — Shimatsuken: Calm
        public const int GArmStart = 60;
        public const int GStalkReady = 61;
        public const int GSlash1 = 62;
        public const int GSlash2 = 63;
        public const int GSlash3 = 64;
        public const int GPierce4 = 65;
        public const int GBloodFinisher = 66;
        public const int GFinisherWindup = 67;

        // R — Hybrid Shimatsuken (parry-stolen mimicry)
        public const int ShimatsukenSteal = 70;
        public const int ShimatsukenDashStart = 72;
        public const int ShimatsukenDashSlash = 73;
        public const int ShimatsukenDashEnd = 74;
        public const int ShimatsukenWindCast = 75;
        public const int ShimatsukenWindHit = 76;
        public const int ShimatsukenAmbushBlink = 77;
        public const int ShimatsukenAmbushStrike = 78;
        public const int ShimatsukenCrossLeap = 79;
        public const int ShimatsukenCrossCleaver = 80;
        public const int ShimatsukenCrossClone = 81;
        public const int ShimatsukenFlurry1 = 82;
        public const int ShimatsukenFlurry2 = 83;
        public const int ShimatsukenDelayedMark = 84;
        public const int ShimatsukenDelayedDetonate = 85;
        public const int ShimatsukenDelayedBoom = 86;
    }

    /// <summary>Shared planar geometry and damage-scaling helpers for Okada Izo abilities.</summary>
    public static class OkadaCommon
    {
        public static Vector2 SafeDir(Vector2 delta, Vector2 fallback)
        {
            float lenSq = delta.LengthSquared();
            if (lenSq > 1e-6f) return delta / MathF.Sqrt(lenSq);
            float fbSq = fallback.LengthSquared();
            return fbSq > 1e-6f ? fallback / MathF.Sqrt(fbSq) : Vector2.UnitX;
        }

        internal static Vector2 ReadFiniteDir(System.IO.BinaryReader r)
        {
            float x = r.ReadSingle(), y = r.ReadSingle();
            if (!float.IsFinite(x) || !float.IsFinite(y))
                throw new System.IO.InvalidDataException("Bad Okada direction.");
            var v = new Vector2(x, y);
            return v.LengthSquared() > 1e-6f ? v : Vector2.UnitX;
        }

        public static Vector2 RightOf(Vector2 dir) => new Vector2(dir.Y, -dir.X);

        /// <summary>Capsule/line overlap test matching Dota FindUnitsInLine (segment a->b with half-width + target hull).</summary>
        public static bool IsPointInLine(Vector2 point, Vector2 a, Vector2 b, float width, float hullRadius)
        {
            var ab = b - a;
            float lenSq = ab.LengthSquared();
            float t = lenSq > 1e-6f ? Math.Clamp(Vector2.Dot(point - a, ab) / lenSq, 0f, 1f) : 0f;
            var closest = a + ab * t;
            float reach = width + hullRadius;
            return Vector2.DistanceSquared(point, closest) <= reach * reach;
        }

        public static bool HasManslayer(Unit caster) =>
            caster != null && caster.FindModifier<OkadaManslayerModifier>() != null;

        public static void RemoveModifiers<T>(Unit unit) where T : Modifier
        {
            if (unit == null) return;
            for (int i = unit.modifiers.Count - 1; i >= 0; i--)
                if (unit.modifiers[i] is T) unit.modifiers.RemoveAt(i);
        }

        /// <summary>With Red 13 (Hitokiri of Tosa), deals bonus damage to stunned or rooted targets (synergizes with W/E/F/T).</summary>
        public static float ApplyPreyBonus(Unit caster, Unit target, float rawDamage)
        {
            if (rawDamage <= 0f) return 0f;
            if (target != null && OkadaTalents.HasHitokiriOfTosa(caster) && (target.IsStunned || target.IsRooted))
                return rawDamage * (1f + OkadaTalents.HitokiriPreyDamageAmpFraction);
            return rawDamage;
        }
    }
}
