using System;

namespace Fbt.Core
{
    /// <summary>
    /// Kishibe Rohan's talent node indices, tuning constants, and talent-change hooks matching
    /// <see cref="TalentCatalog.RohanTree"/>.
    /// </summary>
    public static class RohanTalents
    {
        // White manga panels (0..7)
        public const int VitalityAndSpeed = 0;     // +100 HP, +30 move speed
        public const int Intelligence = 1;         // +10 INT
        public const int RippedPageDuration = 2;   // +2 s to ripped page disable duration
        public const int RippedPageSlow = 3;       // -5% move speed per active ripped page
        public const int RangeRW = 4;              // +100 cast/leash range on R and W
        public const int MeleeQStun = 5;           // +0.2 s stun on regular melee Q
        public const int DamageER = 6;             // +INT scaling on E (incl. Paper Stack) and R
        public const int SeeEnemyGold = 7;         // Reveals enemy gold even outside vision

        // Yellow featured panels (8..10) + Fountain Pen (11)
        public const int Zeal = 8;                 // F heals 4x INT + one-time LVL 2 defense dash (1500) to inspired ally
        public const int ImmortalArt = 9;          // T +200 range, 35% MS & dash slow in cone (even facing away), book-face rips page, 300 u Ikki-style repel
        public const int ManuscriptDetonation = 10;// E Paper Stack +1 max stack, -2 s CD; Q sheets pierce & detonate stacks (and knockback into stacks) in 320 AoE + chain detonation
        public const int WriteStory = 11;          // Fountain pen: drawing mode with LMB 6 s ink walls & RMB thick eraser paths

        // Red climax panels (12..13, mutually exclusive)
        public const int BeneficialArt = 12;       // Pig: «Искусство во благо» — reworks D into 6x7 ally blessings + R -30% dmg + W ally shield/CD + team scouting
        public const int HarmfulArt = 13;          // Rooster: D debuffs 10 -> 15 s, page rip damage 10% -> 15% max HP, cumulative round-long ripped page debuff (3..8)

        // White tuning
        public const float BonusHealth = 100f;
        public const float BonusMoveSpeed = 30f;
        public const float BonusIntelligence = 10f;
        public const float RippedPageDurationBonus = 2.0f;
        public const float RippedPageSlowPerPage = 5f;
        public const float BonusRangeRW = 100f;
        public const float MeleeQStunDuration = 0.2f;
        public const float DamageEIntBonus = 0.60f;            // +0.6 x INT on unit-targeted E (equivalent to +2% max HP on 2000 HP hero at 68 INT)
        public const float DamagePaperStackIntBonus = 0.20f;   // +0.2 x INT per Paper Stack sheet (1.0 -> 1.2 x INT; 3x knockback: 3.0 -> 3.6 x INT)
        public const float DamageManuscriptIntBonus = 0.44f;   // +0.44 x INT on Manuscript Detonation AoE (2.2 -> 2.64 x INT)
        public const float DamageRIntBonus = 0.40f;            // +0.4 x INT on R (2.0 -> 2.4 x INT)

        // Yellow «Zeal» tuning
        public const float ZealHealIntMultiplier = 4.0f;
        public const float ZealDashRange = 2000f;
        public const float ZealDashSpeed = 2800f;
        public const float ZealDashMinDuration = 0.10f;
        public const float ZealDashStopDistance = 64f;
        public const int ZealDashDefenseLevel = 2;

        // Yellow «Immortal Art» tuning
        public const float ImmortalArtRangeBonus = 200f;
        public const float ImmortalArtSlowPercent = 35f;
        public const float ImmortalArtSlowLinger = 0.08f;
        public const float ImmortalArtPushRadius = 300f;
        public const float ImmortalArtPushInterval = 0.10f;
        public const float ImmortalArtPushDistance = 60f;
        public const float ImmortalArtPushDuration = 0.15f;

        // Yellow «Manuscript Detonation» («Взрыв рукописи») tuning
        public const int ManuscriptBonusMaxStacks = 1;
        public const float ManuscriptCooldownReduction = 4.0f;
        public const float ManuscriptDurationBonus = 10.0f;
        public const float ManuscriptExplosionRadius = 320f;
        public const float ManuscriptDamageMultiplier = 2.2f;
        public const int ManuscriptMarkStacks = 2;
        public const float ManuscriptKnockbackDistance = 180f;
        public const float ManuscriptKnockbackDuration = 0.16f;
        public const float ManuscriptKnockbackHeight = 24f;
        public const float ManuscriptChainDelay = 0.14f;

        // Yellow «Write Story» tuning
        public const float StoryMaxInk = 150f;
        public const float StoryInkRegenPerSec = 3.75f;
        public const float StoryInkRegenDelay = 0.55f;
        public const float StoryWallDuration = 6.0f;
        public const float StoryEraserDuration = 6.0f;
        public const float StoryMaxInsideObstacleDuration = 4.0f;
        public const int StoryWallShieldLevel = 1;
        public const float StoryWallBreachRadius = 110f;
        public const float StoryCanvasRadius = 1000f;
        public const float StoryWallHalfWidth = 24f;
        public const float StoryEraserHalfWidth = 96f;
        public const float StoryWallInkPer100 = 10f;
        public const float StoryWallStartInk = 12f;
        public const float StoryEraserInkPer100 = 12f;
        public const float StoryEraserStartInk = 3.5f;

        // Red «Beneficial Art» («Искусство во благо») tuning
        public const float BeneficialArtDuration = 15.0f;
        public const float BeneficialArtHitDamageThreshold = 300f;
        public const float BeneficialArtLowHpFraction = 0.40f;
        public const float BeneficialArtRetreatRange = 700f;
        public const float BeneficialArtRetreatSeconds = 0.8f;
        public const float BeneficialArtEngageDistance = 325f;
        public const float BeneficialArtPigBonusHealIntMult = 2.5f;
        public const float BeneficialArtRegroupDistance = 380f;
        public const float BeneficialArtRegroupGrace = 0.4f;
        public const float BeneficialArtDuelRange = 650f;
        public const float BeneficialArtDuelSeconds = 1.0f;

        public const float PlotArmorBarrierIntMult = 4.5f;
        public const float PlotArmorPushRadius = 250f;
        public const float PlotArmorPushDistance = 200f;
        public const float PlotArmorPushDuration = 0.16f;
        public const float ProtagonistAllStatsBonus = 15f;
        public const int ProtagonistLevelBonus = 1;
        public const float MontageCooldownRate = 1.6f;
        public const float MontageMoveSpeedBonus = 40f;
        public const float SecondWindHealIntMult = 4.0f;
        public const float SecondWindLifestealFraction = 0.30f;
        public const float AuthorImmunitySearchRadius = 700f;
        public const float AuthorImmunityLockDuration = 4.0f;
        public const int AuthorImmunityFallbackShieldLevel = 2;
        public const float OffscreenStealthDuration = 2.5f;
        public const float OffscreenMoveSpeedPercent = 25f;
        public const float OffscreenDecoyMoveDistance = 900f;
        public const float OmniscientTrueSightRadius = 750f;
        public const float OmniscientVisibleDamagePercent = 15f;

        public const float BeneficialArtSafetyLockDamageReductionPercent = 30f;
        public const float BeneficialArtWAllyBarrierIntMult = 3.0f;
        public const float BeneficialArtWAllyBarrierDuration = 3.0f;
        public const float BeneficialArtWAllyCooldownRefund = 3.0f;

        // Red «Harmful Art» («Искусство во вред») tuning
        public const float HarmfulArtBookDurationBonus = 5.0f;     // D debuffs: 10 s -> 15 s
        public const float HarmfulArtPageMaxHealthPercent = 13f;   // Page rip damage: 10% -> 13% target max HP
        public const float HarmfulArtVisionReduction = 200f;       // 3+ stacks: -200 vision radius
        public const float HarmfulArtCooldownIncreasePercent = 20f;// 4+ stacks: +20% ability cooldowns
        public const float HarmfulArtDamageReductionPercent = 20f; // 4+ stacks: -20% all outgoing damage
        public const float HarmfulArtMagicResistReduction = 0.20f; // 5+ stacks: -20% magic resistance (+ healing disabled)
        public const float HarmfulArtCastSlowPercent = 30f;        // 6+ stacks: -30% cast-point speed
        public const int HarmfulArtLevelReduction = 1;             // 6+ stacks: -1 to all combat & defense levels
        public const float HarmfulArtLockedMoveSpeed = 100f;       // 7+ stacks: hard-capped move speed at 100
        public const int HarmfulArtKillStacks = 8;                 // 8 stacks: guaranteed execution

        static bool Has(Unit u, int node) => u != null && u.Loadout == Loadouts.Rohan && u.HasTalent(node);

        public static bool HasVitalityAndSpeed(Unit u) => Has(u, VitalityAndSpeed);
        public static bool HasIntelligence(Unit u) => Has(u, Intelligence);
        public static bool HasRippedPageDuration(Unit u) => Has(u, RippedPageDuration);
        public static bool HasRippedPageSlow(Unit u) => Has(u, RippedPageSlow);
        public static bool HasRangeRW(Unit u) => Has(u, RangeRW);
        public static bool HasMeleeQStun(Unit u) => Has(u, MeleeQStun);
        public static bool HasDamageER(Unit u) => Has(u, DamageER);
        public static bool HasSeeEnemyGold(Unit u) => Has(u, SeeEnemyGold);
        public static bool HasZeal(Unit u) => Has(u, Zeal);
        public static bool HasImmortalArt(Unit u) => Has(u, ImmortalArt);
        public static bool HasManuscriptDetonation(Unit u) => Has(u, ManuscriptDetonation);
        public static bool HasWriteStory(Unit u) => Has(u, WriteStory);
        public static bool HasBeneficialArt(Unit u) => Has(u, BeneficialArt);
        public static bool HasHarmfulArt(Unit u) => Has(u, HarmfulArt);

        public static int CountAlliedHeroes(Simulation sim, Unit hero)
        {
            if (sim == null || hero == null) return 0;
            int count = 0;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                // Permanent match-wide talent gate: check match team roster rather than temporary round FFA.
                if (u != hero && u.Kind == UnitKind.Hero && u.Team == hero.Team)
                    count++;
            }
            return count;
        }

        public static bool CanUnlockBeneficialArt(Simulation sim, Unit hero) =>
            sim == null || CountAlliedHeroes(sim, hero) > 0;

        public static float RippedPageDurationFor(Unit caster, float baseDuration) =>
            HasRippedPageDuration(caster) ? baseDuration + RippedPageDurationBonus : baseDuration;

        public static float RangeBonusRW(Unit caster) =>
            HasRangeRW(caster) ? BonusRangeRW : 0f;

        public static float DamageEIntBonusFor(Unit caster) =>
            HasDamageER(caster) ? DamageEIntBonus : 0f;

        public static float PaperStackIntBonusFor(Unit caster) =>
            HasDamageER(caster) ? DamagePaperStackIntBonus : 0f;

        public static float ManuscriptIntBonusFor(Unit caster) =>
            HasDamageER(caster) ? DamageManuscriptIntBonus : 0f;

        public static float DamageRIntBonusFor(Unit caster) =>
            HasDamageER(caster) ? DamageRIntBonus : 0f;

        internal static void RecordRippedPage(Simulation sim, Unit caster, Unit victim, Ability source)
        {
            if (sim == null || !sim.IsAuthority || caster == null || victim == null) return;
            if (!HasHarmfulArt(caster)) return;
            var heroVictim = victim.SharesOwnerHealth ? sim.HealthPoolUnit(victim) : victim;
            if (heroVictim == null || heroVictim.Kind != UnitKind.Hero) return;

            var mod = RohanHarmfulArtModifier.Of(heroVictim, caster);
            if (mod == null)
            {
                mod = new RohanHarmfulArtModifier
                {
                    Parent = heroVictim,
                    Caster = caster,
                    Remaining = 1f,
                    Stacks = 0,
                };
                heroVictim.modifiers.Add(mod);
            }
            if (mod.Stacks < HarmfulArtKillStacks)
                mod.Stacks++;

            if (mod.Stacks >= HarmfulArtKillStacks)
            {
                int sourceIdx = source != null ? caster.abilities.IndexOf(source) : -1;
                if (sourceIdx < 0 && RohanE.Of(caster) is RohanE e)
                    sourceIdx = caster.abilities.IndexOf(e);
                sim.ExecuteGuaranteedKill(caster, heroVictim, sourceIdx);
            }
        }

        internal static void ClearHarmfulArtFrom(Simulation sim, Unit caster)
        {
            if (sim == null || !sim.IsAuthority || caster == null) return;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                for (int m = u.modifiers.Count - 1; m >= 0; m--)
                    if (u.modifiers[m] is RohanHarmfulArtModifier h && h.Caster == caster)
                        u.modifiers.RemoveAt(m);
            }
        }

        internal static void OnTalentsChanged(Simulation sim, Unit hero, int unlockedNode)
        {
            if (sim == null || hero == null || hero.Loadout != Loadouts.Rohan) return;

            // Keep active Stand's shared max health in sync with VitalityAndSpeed / Intelligence changes.
            var standCtrl = RohanStandController.Of(hero);
            var stand = standCtrl?.GetActiveStand(sim);
            if (stand != null && stand.IsAlive)
            {
                stand.BaseMaxHealth = hero.MaxHealth;
                stand.Health = Math.Min(stand.BaseMaxHealth, hero.Health);
            }

            if (!HasZeal(hero))
                RohanF.Of(hero)?.ClearZealRecast();

            if (!HasImmortalArt(hero))
                RohanT.ClearArtSlowFrom(sim, hero);

            if (!HasManuscriptDetonation(hero))
                RohanPaperStack.Of(hero)?.OnManuscriptDetonationRemoved();

            if (!HasHarmfulArt(hero))
                ClearHarmfulArtFrom(sim, hero);

            if (unlockedNode == BeneficialArt || unlockedNode < 0)
                standCtrl?.OnBeneficialModeChanged(sim, hero);

            var story = RohanStoryAbility.Of(hero);
            if (story != null)
            {
                if (HasWriteStory(hero) && unlockedNode == WriteStory)
                    story.OnTalentUnlocked();
                else if (!HasWriteStory(hero))
                    story.OnTalentRemoved(sim, hero);
            }
        }
    }
}
