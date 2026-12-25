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
        public const int QHit = 5;
        public const int QBrakeSlash = 6;

        // W — Feint Backstep + Iaido Decoy Clone
        public const int WSlash = 10;
        public const int WCloneStart = 11;
        public const int WCloneSlash = 12;
        public const int WSwap = 13;
        public const int WCloneSyncLunge = 14;

        // E — Iaido Stance (matches W decoy visually for mindgames; recasts or auto-intercepts into deadly lunge)
        public const int EIaidoStance = 20;
        public const int EIaidoDash = 24;
        public const int EIaidoHit = 25;
        public const int EProjectileSlice = 26;

        // D — Manslayer & Blade Deflect Parry
        public const int DActivate = 30;
        public const int DSkyProc = 31;
        public const int DParryStart = 32;
        public const int DParryHigh = 33;
        public const int DParryEvade = 34;
        public const int DParryLow = 35;
        public const int DParryPierced = 36;
        public const int DMikiri = 37;
        public const int DParryCounter = 38;
        public const int DPostureBreak = 39;

        // F — Hitokiri Pincers (AoE 2/3-phantom pull + stun)
        public const int FCloneSpawn = 40;
        public const int FCloneDash = 41;
        public const int FCloneHit = 42;

        // T — Domain of Silence (compact stealth slash dome + ambush emerge)
        public const int RStart = 50;
        public const int RStrike = 51;
        public const int RLastStrikeHit = 53;
        public const int RBroken = 54;

        // G — Shimatsuken: Hitokiri Verdict (FGO Standoff + NP)
        public const int GDashStart = 60;
        public const int GStandoffStart = 61;
        public const int GStandoffBluff = 68;
        public const int GCasterFlinch = 69;
        public const int GStandoffFlash = 55;
        public const int GSpringUp = 56;
        public const int GSlash1 = 62;
        public const int GSlash2 = 63;
        public const int GSlash3 = 64;
        public const int GPierce4 = 65;
        public const int GBloodFinisher = 66;
        public const int GFinisherWindup = 67;
        public const int GLaughOutro = 57;
        public const int GClashImpact = 58;
        public const int GVictimDeflect = 59;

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
        public const int DDeathblow = 87;
        public const int DParryPerfect = 88;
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

        public static bool IsHeroOrSharedStand(Unit unit) =>
            unit != null && (unit.Kind == UnitKind.Hero || unit.SharesOwnerHealth);

        public static Unit ResolveHeroOrUnit(Simulation sim, Unit unit) =>
            unit != null && unit.SharesOwnerHealth ? (sim?.GetHero(unit) ?? unit) : unit;

        public static int ResolveSharedHealthKey(Simulation sim, Unit unit) =>
            ResolveHeroOrUnit(sim, unit)?.Id ?? -1;

        public static void RemoveModifiers<T>(Unit unit) where T : Modifier
        {
            if (unit == null) return;
            for (int i = unit.modifiers.Count - 1; i >= 0; i--)
                if (unit.modifiers[i] is T) unit.modifiers.RemoveAt(i);
        }

        /// <summary>
        /// Red 13 (SteelRhythm): if <paramref name="target"/> carries Okada's crimson Deathblow mark, consumes it
        /// for bonus Pure Deathblow damage (no healing) and resets Q and W cooldowns.
        /// </summary>
        public static bool TryConsumeDeathblowProc(Simulation sim, Unit caster, Unit target, Ability source)
        {
            if (sim == null || !sim.IsAuthority || caster == null || target == null || !target.IsAlive) return false;
            if (!OkadaTalents.HasSteelRhythm(caster)) return false;
            var postureHost = ResolveHeroOrUnit(sim, target);
            if (postureHost == null || !postureHost.IsAlive) return false;
            var posture = OkadaPostureModifier.Of(postureHost, caster);
            if (posture == null || !posture.IsBroken) return false;

            postureHost.modifiers.Remove(posture);
            float missingHp = MathF.Max(0f, postureHost.MaxHealth - postureHost.Health);
            float bonusPure = caster.Agility * OkadaTalents.SteelRhythmDeathblowProcAgiMult
                + missingHp * OkadaTalents.SteelRhythmDeathblowProcMissingHpFraction;
            var okD = OkadaD.Of(caster);
            if (okD != null) okD.SuppressDamagePosture = true;
            try { sim.ApplyDamage(caster, postureHost, bonusPure, isDirect: false); }
            finally { if (okD != null) okD.SuppressDamagePosture = false; }
            ResetDeathblowCooldowns(caster);
            int abIdx = source != null ? caster.abilities.IndexOf(source) : -1;
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIdx, secondaryId: OkadaCues.DDeathblow, position: target.Position);
            return true;
        }

        public static void ResetDeathblowCooldowns(Unit caster)
        {
            if (caster == null) return;
            var q = OkadaQ.Of(caster);
            if (q != null) q.CooldownRemaining = 0f;
            var w = OkadaW.Of(caster);
            if (w != null) w.CooldownRemaining = 0f;
        }

        /// <summary>
        /// Reduces current cooldowns of selected Okada basic abilities by <paramref name="seconds"/>
        /// (also advances <see cref="OkadaW"/>'s charge timer when Red 12 <see cref="OkadaTalents.PhantomIaido"/> is active).
        /// </summary>
        public static void ReduceBasicCooldowns(Unit caster, float seconds, bool includeQ, bool includeW, bool includeE, bool includeF)
        {
            if (caster == null || seconds <= 0f) return;
            if (includeQ)
            {
                var q = OkadaQ.Of(caster);
                if (q != null && q.CooldownRemaining > 0f)
                    q.CooldownRemaining = MathF.Max(0f, q.CooldownRemaining - seconds);
            }
            if (includeW)
                OkadaW.Of(caster)?.ReduceCooldownBy(caster, seconds);
            if (includeE)
            {
                var e = OkadaE.Of(caster);
                if (e != null && e.CooldownRemaining > 0f)
                    e.CooldownRemaining = MathF.Max(0f, e.CooldownRemaining - seconds);
            }
            if (includeF)
            {
                var f = OkadaF.Of(caster);
                if (f != null && f.CooldownRemaining > 0f)
                    f.CooldownRemaining = MathF.Max(0f, f.CooldownRemaining - seconds);
            }
        }

        /// <summary>
        /// Yellow 10 (<see cref="OkadaTalents.SheathPoise"/>): consumes any stored iaido sheath charge buff on
        /// <paramref name="caster"/> and returns the damage multiplier (1.0 .. 1.40) for the current Q/W/F/R cast.
        /// </summary>
        public static float ConsumeSheathDamageMultiplier(Unit caster)
        {
            if (caster == null) return 1f;
            var mod = OkadaSheathChargeModifier.Of(caster);
            if (mod == null) return 1f;
            float frac = Math.Clamp(mod.ChargeFraction, 0f, 1f);
            caster.modifiers.Remove(mod);
            return 1f + frac * OkadaTalents.SheathPoiseCarryMaxDamageBonus;
        }

        /// <summary>
        /// Yellow 10 (<see cref="OkadaTalents.SheathPoise"/>): slices and destroys hostile non-combo projectiles
        /// up to <paramref name="maxLevel"/> intersecting the slash segment <paramref name="a"/> → <paramref name="b"/>.
        /// Respects runtime combat level boosts/caps and emits standard clash events.
        /// </summary>
        public static int SliceEnemyProjectilesAlongSegment(
            Simulation sim, Unit caster, Vector2 a, Vector2 b, float halfWidth, int maxLevel, Ability source)
        {
            if (sim == null || !sim.IsAuthority || caster == null || maxLevel <= 0) return 0;
            int sliced = 0;
            int abIdx = source != null ? caster.abilities.IndexOf(source) : -1;
            int baseSliceLvl = Simulation.BoostCombatLevel(caster, maxLevel, out int sliceClampDelta);
            var projs = sim.Projectiles;
            for (int i = projs.Count - 1; i >= 0; i--)
            {
                var p = projs[i];
                if (p == null || p.PendingEnd != null || !p.Params.HitUnits) continue;
                if (!p.Params.CollideWithAttacks && p.Params.Level <= 0) continue;
                if (!sim.IsProjectileHostileTo(p, caster)) continue;
                var srcUnit = sim.GetUnit(p.SourceId);
                if (p.SourceItem == ItemId.None && p.AbilityIndex >= 0
                    && srcUnit != null && p.AbilityIndex < srcUnit.abilities.Count
                    && srcUnit.abilities[p.AbilityIndex].IsComboFor(srcUnit))
                    continue;
                int projLvl = Simulation.EffectiveProjectileLevel(p, srcUnit, caster);
                int sliceLvl = Simulation.BoostLevelAgainst(caster, srcUnit, baseSliceLvl, sliceClampDelta, minLevel: 1, isItem: false);
                if (projLvl > sliceLvl) continue;
                float projRad = p.EffectiveCollisionRadius;
                bool hit = IsPointInLine(p.Position, a, b, halfWidth, projRad)
                    || (p.From != p.Position && IsPointInLine(p.From, a, b, halfWidth, projRad))
                    || (p.From != p.Position && IsPointInLine((p.From + p.Position) * 0.5f, a, b, halfWidth, projRad));
                if (!hit) continue;

                Vector2 hitPos = p.Position;
                sim.DestroyProjectile(p, silent: false, reason: ProjectileEnd.Blocked);
                sim.EmitEvent(p.SourceId, sliceLvl > projLvl ? SimEventKind.DefensePierced : SimEventKind.AttackClash, position: hitPos);
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIdx, secondaryId: OkadaCues.EProjectileSlice, position: hitPos);
                sliced++;
            }
            return sliced;
        }
    }
}
