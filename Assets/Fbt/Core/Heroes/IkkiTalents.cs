using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Ikki Kurogane talent node indices and synchronization hooks for <see cref="TalentCatalog"/>.
    /// </summary>
    public static class IkkiTalents
    {
        // White talents (0..7)
        /// <summary>+12 Agility (65 -> 77).</summary>
        public const int HonedTechnique = 0;
        /// <summary>+300 Max Health (2000 -> 2300).</summary>
        public const int SwordsmanVigor = 1;
        /// <summary>+40 Move Speed (including Shura: 650 -> 690 / 725 -> 765), +125 Shura blink range (500 -> 625), -2s blink CD (8 -> 6s).</summary>
        public const int ShuraStride = 2;
        /// <summary>+0.37375x Agi to Q damage (1.86875 -> 2.2425), -0.5s Q CD (3.5 -> 3.0s), +30 Q hit radius (260 -> 290).</summary>
        public const int KeenEdge = 3;
        /// <summary>-3s W CD (18 -> 15s), +125 W dash distance (650 -> 775), +0.37375x Agi to W damage (2.2238125 -> 2.5975625).</summary>
        public const int PiercingLunge = 4;
        /// <summary>-3s E CD (22 -> 19s), +0.5s E invisibility (1.0 -> 1.5s), +0.52325x Agi to E2 damage (3.176875 -> 3.700125).</summary>
        public const int ElusiveShadow = 5;
        /// <summary>-2.5s CD on all Book R dashes (10 -> 7.5s) and +100 range (Q/W: 550 -> 650, E: 800 -> 900).</summary>
        public const int MasterPages = 6;
        /// <summary>+150 D radius (750 -> 900), +0.25s D slow duration (1.0 -> 1.25s), -8s T CD (50 -> 42s).</summary>
        public const int FirstLevelEye = 7;

        public const float HonedTechniqueAgilityBonus = 12f;
        public const float SwordsmanVigorMaxHealthBonus = 300f;
        public const float ShuraStrideMoveSpeedBonus = 40f;
        public const float ShuraStrideBlinkRangeBonus = 125f;
        public const float ShuraStrideBlinkCdReduction = 2f;
        public const float KeenEdgeQDamageBonus = 0.37375f;
        public const float KeenEdgeQCooldownReduction = 0.5f;
        public const float KeenEdgeQRadiusBonus = 30f;
        public const float PiercingLungeWCooldownReduction = 3f;
        public const float PiercingLungeWDashBonus = 125f;
        public const float PiercingLungeWDamageBonus = 0.37375f;
        public const float ElusiveShadowECooldownReduction = 3f;
        public const float ElusiveShadowEInvisBonus = 0.5f;
        public const float ElusiveShadowE2DamageBonus = 0.52325f;
        public const float MasterPagesBookCdReduction = 2.5f;
        public const float MasterPagesBookRangeBonus = 100f;
        public const float FirstLevelEyeDRadiusBonus = 150f;
        public const float FirstLevelEyeDSlowDurationBonus = 0.25f;
        public const float FirstLevelEyeTCooldownReduction = 8f;

        public const float BurningShuraHpBurnPctPerStack = 0.001f;
        public const float BurningShuraLostHealthDamagePct = 5f;
        public const float BurningShuraMoveSpeedPenalty = 75f;
        public const float BurningShuraStatsGainPerStack = 0.25f;
        public const float BurningShuraMoveSpeedGainPerStack = 3f;
        public const float BurningShuraDashSpeedPctPerStack = 0.2f;
        public const float BurningShuraCastBonusStep = 0.05f;
        public const int BurningShuraCastBonusIntervalStacks = 10;

        public const float CursedShuraMoveSpeedBonus = 75f;
        public const float CursedShuraAllStatsBonus = 30f;
        public const float CursedShuraCastReduction = 0.1f;
        public const float CursedShuraStatsDrainPerStack = 1f;
        public const float CursedShuraMoveSpeedDrainPerStack = 3f;
        public const float CursedShuraDashSlowPctPerStack = 0.2f;
        public const float CursedShuraCastPenaltyStep = 0.05f;
        public const int CursedShuraCastPenaltyIntervalStacks = 10;

        public const float BookMasteryInvisibilityDuration = 1.5f;
        public const int BookMasteryBookWLevelBonus = 1;
        public const float BookMasteryBookWParryInvisDuration = 1.0f;
        public const float BookMasteryEmpoweredQDamageBonusPct = 25f;
        public const float BookMasteryEmpoweredQDuration = 2.0f;

        // Yellow talents (8..11)
        /// <summary>T charges a search radius up to 500 to teleport behind the nearest enemy at strike range; D becomes clickable (45s CD, 3s no-CD window, -0.5s/proc; passive CD 20s -> 15s).</summary>
        public const int PhantomStrike = 8;
        /// <summary>Q deals Pure damage (default Magical); parrying resets Q cooldown, adds deflect parry to W, T, and E2 (default block only), and redirects parried dashes/projectiles toward the nearest visible ally of the attacker.</summary>
        public const int BladeParry = 9;
        /// <summary>Unlocks F-F boost dash; Shura blink resets on W, E2, and T hits in addition to Q.</summary>
        public const int ShuraMastery = 10;
        /// <summary>Upgrades Book QWE: Book Q gets 1.5s invisibility and passes through walls; Book W gains +1 LVL and deflecting resets Book W CD + grants 1s invisibility; Book E gets 1.5s invisibility, lands behind the target, and empowers the next Q (+25% damage for 2s).</summary>
        public const int BookMastery = 11;

        // Red talents (12..13, mutually exclusive)
        /// <summary>Burning Shura («Пылающая Шура»): must be cast manually, lasts permanently once activated (not consumed by F-F/G, undispellable); starts at 550 base Shura MS (-75 vs normal Shura), every 1 s stacks HP burn (+0.1% MaxHP/s per stack; if a burn tick would kill Ikki, leaves Ikki at 1 HP and ends Shura instead of killing him) while empowering Ikki (+0.25 all stats, +3 move speed, +0.2% dash speed/s, and -0.05 s cast time per 10 s on non-combo non-instant skills); while active, all Ikki skills deal +5% of Ikki's missing HP as bonus damage and G allows healing with no extra G HP drain.</summary>
        public const int EternalShura = 12;
        /// <summary>Cursed Shura («Итто Расэцу»): must be cast manually (no round-start auto-cast), lasts permanently once activated (not consumed by F-F/G, undispellable); adds +30 all stats, +75 move speed (700), -0.1 s cast times while active, and raises G slow cap to 65% (no extra +1 LVL, no HP drain), applying undispellable -1 all stats, -3 move speed &amp; -0.2% dash speed/s (+0.05 s cast time per 10 s).</summary>
        public const int CursedShura = 13;

        public static bool Has(Unit unit, int index) =>
            unit != null && unit.Loadout == Loadouts.Ikki && unit.HasTalent(index);

        public static bool HasHonedTechnique(Unit unit) => Has(unit, HonedTechnique);
        public static bool HasSwordsmanVigor(Unit unit) => Has(unit, SwordsmanVigor);
        public static bool HasShuraStride(Unit unit) => Has(unit, ShuraStride);
        public static bool HasKeenEdge(Unit unit) => Has(unit, KeenEdge);
        public static bool HasPiercingLunge(Unit unit) => Has(unit, PiercingLunge);
        public static bool HasElusiveShadow(Unit unit) => Has(unit, ElusiveShadow);
        public static bool HasMasterPages(Unit unit) => Has(unit, MasterPages);
        public static bool HasFirstLevelEye(Unit unit) => Has(unit, FirstLevelEye);
        public static bool HasPhantomStrike(Unit unit) => Has(unit, PhantomStrike);
        public static bool HasBladeParry(Unit unit) => Has(unit, BladeParry);
        public static bool HasShuraMastery(Unit unit) => Has(unit, ShuraMastery);
        public static bool HasBookMastery(Unit unit) => Has(unit, BookMastery);
        public static bool HasEternalShura(Unit unit) => Has(unit, EternalShura);
        public static bool HasCursedShura(Unit unit) => Has(unit, CursedShura);
        public static bool HasPermanentShura(Unit unit) => HasEternalShura(unit) || HasCursedShura(unit);

        public static float BonusLostHealthDamage(Unit caster) =>
            caster != null && CombatBoostModifier.Of(caster) is CombatBoostModifier b && b.IsEternal
                ? Math.Max(0f, caster.MaxHealth - caster.Health) * (BurningShuraLostHealthDamagePct / 100f)
                : 0f;

        internal static float ScaleCooldown(Unit caster, float baseCooldown, float flatReduction) =>
            Math.Max(0f, baseCooldown - flatReduction) * (caster?.CooldownMultiplier ?? 1f);

        internal static void OnParry(Unit caster)
        {
            if (!HasBladeParry(caster) || caster == null || caster.abilities.Count == 0) return;
            if (caster.abilities[0] is IkkiQ q) q.CooldownRemaining = 0f;
        }

        internal static bool TryChooseParryRedirectTarget(Simulation sim, Unit defender, Unit attacker, Vector2 attackPosition, out Unit redirectTarget)
        {
            redirectTarget = null;
            if (!HasBladeParry(defender) || sim == null || attacker == null || !sim.AreHostile(defender, attacker))
                return false;
            var anchor = attacker.Position;
            float bestDistSq = float.PositiveInfinity;
            float bestImpactDistSq = float.PositiveInfinity;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == attacker || u == defender || !sim.AreHostile(defender, u) || u.Kind != UnitKind.Hero) continue;
                if (!u.IsAlive || !u.IsTargetable || u.IsProtected || u.IsComboProtected || u.IsHiddenFromMap) continue;
                if (!sim.IsVisibleTo(u, defender)) continue;
                float d2 = Vector2.DistanceSquared(anchor, u.Position);
                float imp2 = Vector2.DistanceSquared(attackPosition, u.Position);
                if (d2 < bestDistSq - 1e-3f || (MathF.Abs(d2 - bestDistSq) <= 1e-3f && imp2 < bestImpactDistSq))
                {
                    bestDistSq = d2;
                    bestImpactDistSq = imp2;
                    redirectTarget = u;
                }
            }
            return redirectTarget != null;
        }

        internal static void OnSkillHit(Unit caster, bool isQ)
        {
            if (caster == null) return;
            if (isQ || HasShuraMastery(caster))
                CombatBoostModifier.Of(caster)?.ResetBlink();
        }

        internal static void OnTalentsChanged(Simulation sim, Unit hero, int unlockedNodeIndex)
        {
            if (hero == null || hero.Loadout != Loadouts.Ikki) return;
            if (!HasBookMastery(hero))
                hero.modifiers.RemoveAll(m => m is IkkiBookEmpowerModifier);
            IkkiD.Of(hero)?.SyncTalents(hero, unlockedNodeIndex);
            IkkiF.Of(hero)?.SyncTalents(sim, hero, unlockedNodeIndex);
        }
    }

    /// <summary>
    /// Red 2 (<see cref="IkkiTalents.CursedShura"/>) stacking stat, speed, dash-speed &amp; cast-time drain debuff: -0.5 Strength,
    /// Agility, Intelligence, -3 move speed, -0.2% dash speed per stack, and +0.05 s cast time per 10 stacks on non-combo skills
    /// with non-zero cast time; applied once per second while Cursed Shura is active, undispellable (clears only on death/round end).
    /// </summary>
    public sealed class IkkiShuraDrainModifier : Modifier
    {
        public int Stacks { get; internal set; }

        public float StatDrain => Stacks * IkkiTalents.CursedShuraStatsDrainPerStack;
        public float DashSlowPercent => Stacks * IkkiTalents.CursedShuraDashSlowPctPerStack;
        public float CastTimePenalty =>
            (Stacks / IkkiTalents.CursedShuraCastPenaltyIntervalStacks) * IkkiTalents.CursedShuraCastPenaltyStep;

        public override bool InfiniteDuration => true;
        public override float StrengthBonus => -StatDrain;
        public override float AgilityBonus => -StatDrain;
        public override float IntelligenceBonus => -StatDrain;
        public override float MoveSpeedBonus => -Stacks * IkkiTalents.CursedShuraMoveSpeedDrainPerStack;
        public override float DashSpeedPercent => -DashSlowPercent;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public static IkkiShuraDrainModifier Of(Unit unit)
        {
            if (unit != null)
                foreach (var m in unit.modifiers)
                    if (m is IkkiShuraDrainModifier d) return d;
            return null;
        }

        internal override void Write(BinaryWriter w) => w.Write(Stacks);

        internal override void Read(BinaryReader r)
        {
            Stacks = r.ReadInt32();
            if (Stacks < 0 || Stacks > 10000)
                throw new InvalidDataException("Bad Ikki Shura drain modifier.");
        }
    }

    /// <summary>
    /// Yellow 4 (<see cref="IkkiTalents.BookMastery"/>) Book E follow-up buff: empowers Ikki's next Q within 2 s for +25% damage.
    /// </summary>
    public sealed class IkkiBookEmpowerModifier : Modifier
    {
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;

        public static IkkiBookEmpowerModifier Of(Unit unit)
        {
            if (unit != null)
                foreach (var m in unit.modifiers)
                    if (m is IkkiBookEmpowerModifier e) return e;
            return null;
        }
    }
}
