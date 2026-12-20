using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class RohanBeneficialArtTests
    {
        Simulation sim;
        Unit rohan;
        Unit ally;
        Unit enemy;
        RohanStandController d;

        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void SetUp()
        {
            sim = new Simulation();
            rohan = sim.Spawn(0, Vector2.Zero, 2000f, 325f, Loadouts.Rohan);
            ally = sim.Spawn(0, new Vector2(450f, 0f), 2000f, 325f, Loadouts.Ikki);
            enemy = sim.Spawn(1, new Vector2(1200f, 0f), 2500f, 320f, Loadouts.Ricardo);
            d = RohanStandController.Of(rohan);

            Unlock(RohanTalents.BeneficialArt);
        }

        void Unlock(int nodeIndex)
        {
            Assert.IsTrue(TalentCatalog.TryGetNode(rohan.Loadout, nodeIndex, out var node));
            Assert.IsTrue(sim.AddTalentCurrency(rohan, node.Tier, node.Cost));
            Assert.IsTrue(sim.UnlockTalent(rohan, nodeIndex));
        }

        void Step(float seconds)
        {
            int ticks = TestTime.Ticks(seconds) + 1;
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        void PrepareAndCastAllyRule(Unit target, RohanAllyCondition cond, RohanAllyEffect eff)
        {
            d.ClearTargetCooldowns();
            d.CooldownRemaining = 0f;
            d.SetAllyBookHandForTest(
                cond,
                cond == RohanAllyCondition.DiveIn ? RohanAllyCondition.DuelGaze : RohanAllyCondition.DiveIn,
                cond == RohanAllyCondition.TrumpCard ? RohanAllyCondition.SideBySide : RohanAllyCondition.TrumpCard,
                eff,
                eff == RohanAllyEffect.Montage ? RohanAllyEffect.SecondWind : RohanAllyEffect.Montage,
                eff == RohanAllyEffect.PlotArmor ? RohanAllyEffect.Protagonist : RohanAllyEffect.PlotArmor);
            Assert.IsTrue(d.TryPrepareBookCommand(sim, rohan, 0, 0, 0, 0));
            int dIdx = rohan.abilities.IndexOf(d);
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(dIdx, target.Id, target.Position)));
            Step(d.CastTime + 0.04f);
        }

        [Test]
        public void BeneficialArt_SwitchesBookToAllies_SharesTeamInspection_AndRejectsEnemies()
        {
            Assert.IsTrue(d.TargetsAllies(rohan));
            Assert.IsTrue(d.TryGetCommandBookState(sim, rohan, out var st));
            Assert.IsTrue(st.TargetsAllies);
            Assert.AreEqual(15.0f, RohanTalents.BeneficialArtDuration, 1e-3f);
            Assert.AreEqual(RohanTalents.BeneficialArtDuration, d.GetPowerDuration((byte)RohanBookPower.Ink, rohan), 1e-3f);

            // Team scouting: ally inherits enemy inspection from Rohan (and gold once Gold talent unlocked).
            Assert.IsTrue(ally.CanInspectEnemies, "BeneficialArt must share enemy inspection with allied heroes.");
            Assert.IsFalse(ally.CanSeeEnemyGold);
            Unlock(RohanTalents.SeeEnemyGold);
            Assert.IsTrue(ally.CanSeeEnemyGold, "BeneficialArt must share enemy gold vision when Rohan has SeeEnemyGold.");

            // Rejects enemy hero, allows both self and allied heroes even without G Awakening.
            d.SetAllyBookHandForTest(
                RohanAllyCondition.DiveIn, RohanAllyCondition.TrumpCard, RohanAllyCondition.DuelGaze,
                RohanAllyEffect.Montage, RohanAllyEffect.PlotArmor, RohanAllyEffect.SecondWind);
            Assert.IsTrue(d.TryPrepareBookCommand(sim, rohan, 0, 0, 0, 0));
            Assert.IsTrue(d.TryPrepareBookCommand(sim, rohan, 1, 1, 1, 1));
            int dIdx = rohan.abilities.IndexOf(d);
            Assert.IsFalse(sim.Apply(rohan, Order.CastOn(dIdx, enemy.Id, enemy.Position)), "Ally book must reject enemy heroes.");
            Assert.IsTrue(d.AllowsSelfTarget(rohan), "BeneficialArt must allow self-targeting without Awakening.");
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(dIdx, rohan.Id, rohan.Position)), "Ally book must allow casting on self.");
            Step(d.CastTime + 0.04f);
            Assert.IsNotNull(RohanAllyRuleModifier.Of(rohan, rohan), "Self-cast ally rule must be inscribed on Rohan.");
            d.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(dIdx, ally.Id, ally.Position)), "Ally book must target allied heroes.");
        }

        [Test]
        public void Condition_SideBySide_OnSelf_TriggersOnlyWhenNearAlliedHero()
        {
            // Keep ally far away: SideBySide on Rohan himself must NOT auto-trigger after 0.4 s grace.
            ally.Position = rohan.Position + new Vector2(1200f, 0f);
            PrepareAndCastAllyRule(rohan, RohanAllyCondition.SideBySide, RohanAllyEffect.Montage);

            Step(0.80f);
            Assert.IsNotNull(RohanAllyRuleModifier.Of(rohan, rohan),
                "SideBySide on Rohan himself must wait until an allied hero is within 380 u.");
            Assert.IsNull(RohanMontageModifier.Of(rohan, rohan));

            // Move ally within 380 u -> triggers immediately.
            ally.Position = rohan.Position + new Vector2(200f, 0f);
            Step(0.05f);
            Assert.IsNull(RohanAllyRuleModifier.Of(rohan, rohan),
                "SideBySide on Rohan himself must trigger once an allied hero enters 380 u.");
            Assert.IsNotNull(RohanMontageModifier.Of(rohan, rohan));
        }

        [Test]
        public void Condition_OnTheBrink_TriggersOnLowHp_OrRetreat()
        {
            // 1. Low HP (< 40%) triggers PlotArmor: strong dispel + 4.5x INT barrier + interrupt-safe repel push.
            enemy.Position = ally.Position + new Vector2(120f, 0f);
            sim.ApplyModifier<StunModifier>(ally, enemy, 2.0f);
            PrepareAndCastAllyRule(ally, RohanAllyCondition.OnTheBrink, RohanAllyEffect.PlotArmor);

            ally.Health = ally.MaxHealth * 0.35f;
            Step(0.05f);

            Assert.IsNull(RohanAllyRuleModifier.Of(ally, rohan), "Rule must be consumed on trigger.");
            Assert.IsFalse(Simulation.IsEffectivelyStunned(ally), "PlotArmor must strong-dispel debuffs.");
            var pa = RohanPlotArmorModifier.Of(ally, rohan);
            Assert.IsNotNull(pa, "PlotArmor barrier must be applied.");
            Assert.AreEqual(rohan.Intelligence * RohanTalents.PlotArmorBarrierIntMult, pa.Barrier, 1e-2f);
            Assert.IsNotNull(enemy.Knockback, "PlotArmor must repel nearby unshielded enemy within 250 u.");

            // 2. Retreat: facing away from enemy within 700 u for 0.8 s triggers OnTheBrink even at full HP.
            ally.Health = ally.MaxHealth;
            ally.Position = new Vector2(450f, 0f);
            enemy.Position = new Vector2(900f, 0f);
            enemy.Knockback = null;
            Simulation.Face(ally, -Vector2.UnitX, instant: true);
            PrepareAndCastAllyRule(ally, RohanAllyCondition.OnTheBrink, RohanAllyEffect.Montage);

            Step(0.45f);
            Assert.IsNotNull(RohanAllyRuleModifier.Of(ally, rohan), "Must not trigger before 0.8 s retreat.");
            Step(0.45f);
            Assert.IsNull(RohanAllyRuleModifier.Of(ally, rohan), "Must trigger after 0.8 s facing away from enemy.");
            Assert.IsNotNull(RohanMontageModifier.Of(ally, rohan));
        }

        [Test]
        public void PlotArmor_Repel_RespectsShieldsCombosAndStunGuards()
        {
            var shielded = sim.Spawn(1, ally.Position + new Vector2(140f, 0f), 2500f, 320f, Loadouts.Ikki);
            Simulation.Face(shielded, -Vector2.UnitX, instant: true);
            sim.ApplyDefense(shielded, shielded, 1, 2.0f, 180f, ParryKind.None);

            var comboEnemy = sim.Spawn(1, ally.Position + new Vector2(0f, 140f), 2500f, 320f, Loadouts.Ikki);
            sim.ApplyModifier<ReactionCharmModifier>(comboEnemy, comboEnemy, 2.0f).StunGuardActive = true;

            PrepareAndCastAllyRule(ally, RohanAllyCondition.OnTheBrink, RohanAllyEffect.PlotArmor);
            ally.Health = ally.MaxHealth * 0.30f;
            Step(0.05f);

            Assert.IsNull(shielded.Knockback, "PlotArmor repel must respect directional DefenseModifier shields.");
            Assert.IsNull(comboEnemy.Knockback, "PlotArmor repel must respect ReactionCharm stun guard.");
        }

        [Test]
        public void Condition_DiveIn_And_Protagonist_PlusOneLevelConsumedOnCombatSkill()
        {
            PrepareAndCastAllyRule(ally, RohanAllyCondition.DiveIn, RohanAllyEffect.Protagonist);
            float baseStr = ally.Strength;

            enemy.Position = ally.Position + new Vector2(260f, 0f);
            Step(0.05f);

            var pr = RohanProtagonistModifier.Of(ally, rohan);
            Assert.IsNotNull(pr);
            Assert.AreEqual(baseStr + RohanTalents.ProtagonistAllStatsBonus, ally.Strength, 1e-2f);
            Assert.IsTrue(pr.LevelChargeAvailable);
            Assert.AreEqual(1, pr.CombatLevelBonus);

            // Execute a combat skill on ally (Ikki Q slash) -> consumes the +1 LVL charge while keeping +15 stats.
            int qIdx = Loadouts.Slots(Loadouts.Ikki)[0];
            Assert.IsTrue(sim.Apply(ally, Order.Cast(qIdx, enemy.Position)));
            Step(0.40f);

            Assert.IsFalse(pr.LevelChargeAvailable, "+1 LVL charge must be consumed after one combat skill.");
            Assert.AreEqual(0, pr.CombatLevelBonus);
            Assert.AreEqual(baseStr + RohanTalents.ProtagonistAllStatsBonus, ally.Strength, 1e-2f,
                "+15 all stats must persist for the rest of the 6 s duration.");
        }

        [Test]
        public void Condition_TrumpCard_TriggersOnItemUse_AndHealsExtraWithPig()
        {
            ally.Health = 1000f;
            Assert.IsTrue(sim.TryAddItem(ally, ItemId.FatePig));
            int pigSlot = ally.FindItemSlot(ItemId.FatePig);
            Assert.GreaterOrEqual(pigSlot, 0);

            PrepareAndCastAllyRule(ally, RohanAllyCondition.TrumpCard, RohanAllyEffect.Montage);
            float baseMs = ally.CurrentMoveSpeed;
            ally.Abilities[0].CooldownRemaining = 6.0f;

            Assert.IsTrue(sim.UseItem(ally, pigSlot, ally.Position + Vector2.UnitX * 300f));
            Assert.IsNull(RohanAllyRuleModifier.Of(ally, rohan), "TrumpCard must trigger on item use.");
            Assert.AreEqual(1000f + rohan.Intelligence * RohanTalents.BeneficialArtPigBonusHealIntMult, ally.Health, 1e-2f,
                "Pig item must grant bonus 2.5x INT heal on TrumpCard.");

            var mt = RohanMontageModifier.Of(ally, rohan);
            Assert.IsNotNull(mt);
            Assert.AreEqual(baseMs + RohanTalents.MontageMoveSpeedBonus, ally.CurrentMoveSpeed, 1e-2f);

            Step(1.0f);
            // 1.6x cooldown rate -> ~1.6 s burned in 1.0 s (allow 0.1 s tolerance for extra step tick).
            Assert.Less(ally.Abilities[0].CooldownRemaining, 4.6f, "Montage must accelerate cooldown recovery by 1.6x.");
        }

        [Test]
        public void Condition_UnderFire_TriggersOn300Damage_AndAppliesSecondWindAndAuthorImmunity()
        {
            // 1. 300+ damage -> SecondWind (4x INT instant heal + 30% hero lifesteal)
            ally.Health = 1200f;
            PrepareAndCastAllyRule(ally, RohanAllyCondition.UnderFire, RohanAllyEffect.SecondWind);
            sim.ApplyDamage(enemy, ally, 150f);
            Assert.IsNotNull(RohanAllyRuleModifier.Of(ally, rohan), "150 damage must not trigger 300 threshold yet.");
            sim.ApplyDamage(enemy, ally, 200f);

            Assert.IsNull(RohanAllyRuleModifier.Of(ally, rohan), "Cumulative 350 damage must trigger UnderFire.");
            var sw = RohanSecondWindModifier.Of(ally, rohan);
            Assert.IsNotNull(sw);
            float hpAfterHeal = ally.Health;
            Assert.Greater(hpAfterHeal, 1200f - 350f + rohan.Intelligence * RohanTalents.SecondWindHealIntMult - 5f);

            // Lifesteal 30% of damage dealt to enemy hero.
            ally.Health = 1000f;
            float dealt = sim.ApplyDamage(ally, enemy, 200f);
            Assert.AreEqual(1000f + dealt * RohanTalents.SecondWindLifestealFraction, ally.Health, 1e-2f);

            // 2. CC trigger + AuthorImmunity: applies 4 s Safety Lock protecting ally on attacker within 700 u.
            enemy.Position = ally.Position + new Vector2(300f, 0f);
            PrepareAndCastAllyRule(ally, RohanAllyCondition.UnderFire, RohanAllyEffect.AuthorImmunity);
            sim.ApplyModifier<StunModifier>(ally, enemy, 0.5f);
            Step(0.05f);

            var lockMod = RohanSafetyLockModifier.Of(enemy, rohan, ally.Id);
            Assert.IsNotNull(lockMod, "AuthorImmunity must apply Safety Lock on attacker protecting the ally.");
            Assert.AreEqual(RohanTalents.AuthorImmunityLockDuration, lockMod.Remaining, 0.15f);

            // 3. AuthorImmunity fallback when no enemy within 700 u -> LVL 2 circular shield for 6 s.
            enemy.Position = ally.Position + new Vector2(1500f, 0f);
            PrepareAndCastAllyRule(ally, RohanAllyCondition.UnderFire, RohanAllyEffect.AuthorImmunity);
            sim.ApplyDamage(enemy, ally, 350f);
            bool hasLvl2Shield = false;
            for (int i = 0; i < ally.Modifiers.Count; i++)
                if (ally.Modifiers[i] is DefenseModifier def && def.Level >= 2 && def.Angle >= 360f)
                    hasLvl2Shield = true;
            Assert.IsTrue(hasLvl2Shield, "AuthorImmunity must grant LVL 2 circular shield fallback when no enemy is within 700 u.");
        }

        [Test]
        public void Condition_SideBySide_RespectsGrace_AndOffscreenSpawnsDecoyWithoutBreakingStands()
        {
            // Place ally right next to Rohan -> 0.4 s grace must prevent instant trigger.
            ally.Position = rohan.Position + new Vector2(200f, 0f);
            PrepareAndCastAllyRule(ally, RohanAllyCondition.SideBySide, RohanAllyEffect.Offscreen);

            var rule = RohanAllyRuleModifier.Of(ally, rohan);
            Assert.IsNotNull(rule);
            Assert.Greater(rule.ArmRemaining, 0.1f, "SideBySide must start with 0.4 s arm grace.");

            Step(0.50f);
            Assert.IsNull(RohanAllyRuleModifier.Of(ally, rohan), "SideBySide must trigger after 0.4 s grace when near Rohan.");

            var os = RohanOffscreenModifier.Of(ally, rohan);
            Assert.IsNotNull(os);
            Assert.IsTrue(ally.IsInvisible, "Offscreen must grant 2.5 s invisibility.");
            Assert.IsTrue(os.IgnoresMoveSpeedSlows, "Offscreen must grant slow immunity.");
            Assert.GreaterOrEqual(os.DecoyUnitId, 0, "Offscreen must spawn a HeroDecoy.");
            var decoy = sim.GetUnit(os.DecoyUnitId);
            Assert.IsNotNull(decoy);
            Assert.IsTrue(decoy.IsAlive);
            Assert.AreEqual(Loadouts.HeroDecoy, decoy.Loadout);
            Assert.IsNotNull(decoy.MoveTarget, "Offscreen decoy must run forward.");

            // After 2.5 s stealth/decoy expires while MS/slow immunity persists for 6 s.
            Step(2.6f);
            Assert.IsFalse(decoy.IsAlive, "Offscreen decoy must expire after 2.5 s.");
            Assert.IsNotNull(RohanOffscreenModifier.Of(ally, rohan), "Offscreen MS/slow immunity must last 6 s.");
        }

        [Test]
        public void Condition_DuelGaze_TriggersOmniscientScript_TrueSightAndVisibleDamageBonus()
        {
            enemy.Position = ally.Position + new Vector2(400f, 0f);
            Simulation.Face(ally, Vector2.UnitX, instant: true);
            PrepareAndCastAllyRule(ally, RohanAllyCondition.DuelGaze, RohanAllyEffect.OmniscientScript);

            Step(0.55f);
            Assert.IsNotNull(RohanAllyRuleModifier.Of(ally, rohan), "DuelGaze must not trigger before 1.0 s.");
            Step(0.55f);

            var om = RohanOmniscientModifier.Of(ally, rohan);
            Assert.IsNotNull(om, "DuelGaze must trigger OmniscientScript after 1.0 s.");
            Assert.AreEqual(RohanTalents.OmniscientTrueSightRadius, om.TrueSightAuraRadius, 1e-2f);
            Assert.AreEqual(1.15f, om.OutgoingDamageFactorAgainst(enemy), 1e-3f);
        }

        [Test]
        public void BeneficialArt_R_ReducesEnemyOutgoingDamageBy30Pct_And_W_AllyThrowGrantsBarrierAndRefundsCd()
        {
            // 1. R Safety Lock -> -30% outgoing damage (non-stacking even if two locks exist from same Rohan).
            float baseline = sim.ApplyDamage(enemy, ally, 100f);
            RohanSafetyLockModifier.Apply(sim, enemy, rohan, rohan.Id, 6.0f, isDirect: true);
            RohanSafetyLockModifier.Apply(sim, enemy, rohan, ally.Id, 4.0f, isDirect: false);
            float reduced = sim.ApplyDamage(enemy, rohan, 100f);
            // Enemy cannot harm protected Rohan/ally directly (PreventsHarmingUnit), so test damage vs a 3rd unit.
            var neutral = sim.Spawn(0, new Vector2(800f, 400f), 2000f, 320f, Loadouts.Ikki);
            float reducedVsOther = sim.ApplyDamage(enemy, neutral, 100f);
            Assert.AreEqual(0f, reduced, "Safety Lock must still block harming protected Rohan.");
            Assert.AreEqual(baseline * 0.70f, reducedVsOther, 1e-2f,
                "BeneficialArt must reduce Safety-Locked enemy's outgoing damage by exactly 30% (non-stacking).");

            // 2. W ally throw grants 3.0x INT barrier (3 s) and refunds 3 s of W cooldown.
            var w = RohanW.Of(rohan);
            int wIdx = rohan.abilities.IndexOf(w);
            ally.Position = rohan.Position + new Vector2(200f, 0f);
            Assert.IsTrue(sim.Apply(rohan, Order.CastUnitVector(wIdx, ally.Id, rohan.Position + new Vector2(400f, 0f), 0f)));
            Step(w.CastTime + 0.05f);

            var wb = RohanWAllyBarrierModifier.Of(ally, rohan);
            Assert.IsNotNull(wb, "W ally throw with BeneficialArt must grant a 3.0x INT barrier.");
            Assert.AreEqual(rohan.Intelligence * RohanTalents.BeneficialArtWAllyBarrierIntMult, wb.Barrier, 1e-2f);
            Assert.LessOrEqual(w.CooldownRemaining, w.Cooldown - RohanTalents.BeneficialArtWAllyCooldownRefund + 0.2f,
                "W ally throw with BeneficialArt must refund 3 s of W cooldown.");
        }

        [Test]
        public void BeneficialArt_Snapshot_RoundTripsAllyHandRulesAndBlessings()
        {
            PrepareAndCastAllyRule(ally, RohanAllyCondition.DuelGaze, RohanAllyEffect.PlotArmor);
            if (sim.ApplyModifier<RohanPlotArmorModifier>(ally, rohan, 6f) is RohanPlotArmorModifier pa)
            {
                pa.Barrier = 200f; pa.MaxBarrier = 300f; pa.TotalDuration = 6f;
            }
            sim.ApplyModifier<RohanProtagonistModifier>(ally, rohan, 6f);
            sim.ApplyModifier<RohanMontageModifier>(ally, rohan, 6f);
            sim.ApplyModifier<RohanSecondWindModifier>(ally, rohan, 6f);
            sim.ApplyModifier<RohanOffscreenModifier>(ally, rohan, 6f);
            sim.ApplyModifier<RohanOmniscientModifier>(ally, rohan, 6f);
            if (sim.ApplyModifier<RohanWAllyBarrierModifier>(ally, rohan, 3f) is RohanWAllyBarrierModifier wb)
            {
                wb.Barrier = 150f; wb.MaxBarrier = 250f; wb.TotalDuration = 3f;
            }

            byte[] bytes;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                sim.WriteState(bw);
                bytes = ms.ToArray();
            }

            var mirror = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream(bytes))
            using (var br = new BinaryReader(ms))
                mirror.ReadState(br);

            var mRohan = mirror.GetUnit(rohan.Id);
            var mAlly = mirror.GetUnit(ally.Id);
            var mD = RohanStandController.Of(mRohan);

            Assert.IsTrue(mD.TryGetCommandBookState(mirror, mRohan, out var st));
            Assert.IsTrue(st.TargetsAllies, "isAllyHand must survive snapshot round-trip.");
            Assert.IsNotNull(RohanAllyRuleModifier.Of(mAlly, mRohan));
            Assert.AreEqual(200f, RohanPlotArmorModifier.Of(mAlly, mRohan)?.Barrier ?? 0f, 1e-2f);
            Assert.AreEqual(150f, RohanWAllyBarrierModifier.Of(mAlly, mRohan)?.Barrier ?? 0f, 1e-2f);
            Assert.IsNotNull(RohanProtagonistModifier.Of(mAlly, mRohan));
            Assert.IsNotNull(RohanMontageModifier.Of(mAlly, mRohan));
            Assert.IsNotNull(RohanSecondWindModifier.Of(mAlly, mRohan));
            Assert.IsNotNull(RohanOffscreenModifier.Of(mAlly, mRohan));
            Assert.IsNotNull(RohanOmniscientModifier.Of(mAlly, mRohan));
        }
    }
}
