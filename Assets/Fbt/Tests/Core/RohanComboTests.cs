using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class RohanComboTests
    {
        Simulation sim;
        Unit rohan;
        Unit enemy;
        RohanCombo combo;

        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void SetUp()
        {
            sim = new Simulation();
            rohan = sim.Spawn(0, Vector2.Zero, 2000f, 325f, Loadouts.Rohan);
            enemy = sim.Spawn(1, new Vector2(220f, 0f), 2500f, 320f, Loadouts.Ricardo);
            enemy.BaseMagicResistance = 0.50f;
            combo = RohanCombo.Of(rohan);
        }

        void Step(float seconds)
        {
            for (int i = TestTime.Ticks(seconds); i > 0; i--) sim.Step();
        }

        void ArmAndAwaken()
        {
            int gIdx = rohan.abilities.IndexOf(combo);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(gIdx, rohan.Position)));
            Assert.AreEqual(RohanComboStage.Armed, combo.Stage);
            sim.ApplyDamage(enemy, rohan, rohan.MaxHealth * 5f, bypassInvulnerability: true);
            Assert.IsFalse(rohan.IsAlive);
            Assert.AreEqual(RohanComboStage.DeadDelay, combo.Stage);
            Step(combo.ReviveDelay + combo.ReviveDuration + 0.10f);
            Assert.IsTrue(rohan.IsAlive);
            Assert.AreEqual(RohanComboStage.Awakened, combo.Stage);
        }

        [Test]
        public void SilentActivation_NoCueNoMoveStop_ExpiresHarmlesslyIfNotKilled()
        {
            int gIdx = rohan.abilities.IndexOf(combo);
            Assert.IsTrue(sim.Apply(rohan, Order.Move(new Vector2(600f, 0f))));
            sim.Step();
            Assert.IsNotNull(rohan.MoveTarget);

            int eventsBefore = sim.Events.Count;
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(gIdx, rohan.Position)));

            Assert.AreEqual(RohanComboStage.Armed, combo.Stage);
            Assert.AreEqual(300f, combo.CooldownRemaining, 0.05f);
            Assert.IsNotNull(rohan.MoveTarget, "Arming G must not stop Rohan's movement.");
            Assert.Less(combo.ActiveWindowFraction(sim, rohan, out _), 0f, "Armed window must not show HUD indication.");

            for (int i = eventsBefore; i < sim.Events.Count; i++)
                Assert.AreNotEqual(SimEventKind.AbilityCue, sim.Events[i].Kind, "Arming G must emit no AbilityCue.");

            Step(combo.ArmWindow + 0.15f);
            Assert.AreEqual(RohanComboStage.None, combo.Stage);
            Assert.IsFalse(RohanCombo.IsAwakened(rohan));
            Assert.Greater(combo.CooldownRemaining, 290f);
        }

        [Test]
        public void KilledWithinWindow_DelaysRevive_PausesRoundDefeat_Restores50PctHp_AndPushesTo600()
        {
            sim.Rounds.Enabled = true;
            sim.Rounds.Active = true;
            sim.Rounds.BuyTimeRemaining = 0f;
            sim.Rounds.Remaining = 120f;
            Assert.IsTrue(sim.GiveHeroRelic(rohan), "GiveHeroRelic must grant ItemId.RohanRelic.");

            var farEnemy = sim.Spawn(1, new Vector2(750f, 0f), 2500f, 320f, Loadouts.Ikki);
            var closeEnemy = sim.Spawn(1, new Vector2(0f, 120f), 2500f, 320f, Loadouts.Ikki);
            int gIdx = rohan.abilities.IndexOf(combo);

            Assert.IsTrue(sim.Apply(rohan, Order.Cast(gIdx, rohan.Position)));
            Step(1.2f);
            Assert.AreEqual(RohanComboStage.Armed, combo.Stage);

            sim.ApplyDamage(enemy, rohan, rohan.MaxHealth * 5f, bypassInvulnerability: true);
            Assert.IsFalse(rohan.IsAlive);
            Assert.AreEqual(RohanComboStage.DeadDelay, combo.Stage);
            Assert.IsTrue(rohan.RoundRevivePending);
            Assert.Less(sim.Rounds.DefeatRemaining0, 0f, "Round defeat timer must not arm while Rohan G revive is pending.");

            Step(1.2f);
            Assert.IsFalse(rohan.IsAlive, "Rohan must remain dead until 1.5 s delay completes.");
            Assert.AreEqual(RohanComboStage.DeadDelay, combo.Stage);

            // Cross the 1.5 s delay into Reviving.
            Step(0.45f);
            Assert.IsTrue(rohan.IsAlive);
            Assert.AreEqual(RohanComboStage.Reviving, combo.Stage);
            Assert.IsTrue(rohan.IsComboProtected);
            Assert.IsTrue(rohan.IsComboAnchored);
            float midHp = rohan.Health;
            Assert.Greater(midHp, 1f);
            Assert.Less(midHp, rohan.MaxHealth * 0.5f);

            // Invulnerable while standing up.
            float dealtDuringRevive = sim.ApplyDamage(enemy, rohan, 9999f);
            Assert.AreEqual(0f, dealtDuringRevive);

            // Finish standing up and let knockbacks settle.
            Step(combo.ReviveDuration + 0.20f);
            Assert.AreEqual(RohanComboStage.Awakened, combo.Stage);
            Assert.IsFalse(rohan.IsComboProtected);
            Assert.AreEqual(rohan.MaxHealth * 0.5f, rohan.Health, 2f);

            float d1 = Vector2.Distance(rohan.Position, enemy.Position);
            float d2 = Vector2.Distance(rohan.Position, closeEnemy.Position);
            float dFar = Vector2.Distance(rohan.Position, farEnemy.Position);
            Assert.GreaterOrEqual(d1, 585f, "Enemy inside 600 must be pushed out to ~600.");
            Assert.GreaterOrEqual(d2, 585f, "Close enemy inside 600 must be pushed out to ~600.");
            Assert.AreEqual(750f, dFar, 5f, "Enemy beyond 600 must not be pushed.");
        }

        [Test]
        public void Awakened_GrantsPlus1Level_PureDamage_AndResetsAllCooldownsExceptGAndF()
        {
            var q = RohanQ.Of(rohan);
            var w = RohanW.Of(rohan);
            var e = RohanE.Of(rohan);
            var r = RohanR.Of(rohan);
            var f = RohanF.Of(rohan);
            var t = RohanT.Of(rohan);
            var d = RohanStandController.Of(rohan);

            q.CooldownRemaining = 2f;
            q.Melee.CooldownRemaining = 5f;
            w.CooldownRemaining = 11f;
            e.CooldownRemaining = 12f;
            e.PaperStack.CooldownRemaining = 10f;
            r.CooldownRemaining = 24f;
            f.CooldownRemaining = 18f;
            t.CooldownRemaining = 20f;
            d.CooldownRemaining = 0.4f;

            float baseSpeed = rohan.CurrentMoveSpeed;
            ArmAndAwaken();

            Assert.AreEqual(baseSpeed + 100f, rohan.CurrentMoveSpeed, 0.5f, "Awakened Rohan must gain +100 move speed.");

            // Cooldowns reset on all skills except G and F.
            Assert.AreEqual(0f, q.CooldownRemaining);
            Assert.AreEqual(0f, q.Melee.CooldownRemaining);
            Assert.AreEqual(0f, w.CooldownRemaining);
            Assert.AreEqual(0f, e.CooldownRemaining);
            Assert.AreEqual(0f, e.PaperStack.CooldownRemaining);
            Assert.AreEqual(0f, r.CooldownRemaining);
            Assert.AreEqual(0f, t.CooldownRemaining);
            Assert.AreEqual(0f, d.CooldownRemaining);
            Assert.Greater(f.CooldownRemaining, 10f, "F cooldown must NOT be reset.");
            Assert.Greater(combo.CooldownRemaining, 290f, "G cooldown must NOT be reset.");

            // +1 Combat Level on all skills.
            Assert.AreEqual(2, q.EffectiveCombatLevel(rohan));
            Assert.AreEqual(2, q.Melee.EffectiveCombatLevel(rohan));
            Assert.AreEqual(2, w.EffectiveCombatLevel(rohan));
            Assert.AreEqual(2, e.EffectiveCombatLevel(rohan));
            Assert.AreEqual(2, e.PaperStack.EffectiveCombatLevel(rohan));
            Assert.AreEqual(2, r.EffectiveCombatLevel(rohan));
            Assert.AreEqual(DamageKind.Pure, q.DamageKindFor(rohan));
            Assert.AreEqual(DamageKind.Pure, w.DamageKindFor(rohan));
            Assert.AreEqual(DamageKind.Pure, e.DamageKindFor(rohan));
            Assert.AreEqual(DamageKind.Pure, r.DamageKindFor(rohan));

            // Pure damage ignores enemy's 50% MagicResistance on Q sheet.
            enemy.Position = new Vector2(500f, 0f);
            float hpBefore = enemy.Health;
            float expectedPure = rohan.Intelligence * q.DamageMultiplier;
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(rohan.abilities.IndexOf(q), enemy.Position)));
            Step(q.CastTime + 0.50f);
            Assert.AreEqual(expectedPure, hpBefore - enemy.Health, 0.5f, "Awakened Q must deal unmitigated pure damage.");

            // Dispel must not remove Awakened; round reset must clear it.
            sim.Dispel(rohan, strong: true, buffs: true, debuffs: true);
            Assert.IsTrue(RohanCombo.IsAwakened(rohan));

            combo.OnRoundReset(sim, rohan);
            Assert.IsFalse(RohanCombo.IsAwakened(rohan));
            Assert.AreEqual(baseSpeed, rohan.CurrentMoveSpeed, 0.5f);
            Assert.AreEqual(1, q.EffectiveCombatLevel(rohan));
            Assert.AreEqual(DamageKind.Magical, q.DamageKindFor(rohan));
        }

        [Test]
        public void Awakened_TWorks360DegreesAroundRohan()
        {
            var t = RohanT.Of(rohan);
            // Place enemy directly BEHIND Rohan (Rohan faces +X, enemy is at -X facing +X toward Rohan).
            enemy.Position = new Vector2(-420f, 0f);
            enemy.Facing = Vector2.UnitX;

            // Before awakening: enemy behind Rohan is outside the 150-degree frontal cone.
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(rohan.abilities.IndexOf(t), new Vector2(400f, 0f))));
            Step(t.CastTime + t.GazeRequired + 0.30f);
            Assert.IsNull(RohanArtBookModifier.Of(enemy, rohan), "Base T must not hit enemies behind Rohan.");

            // Reset T and awaken.
            t.CancelActive(sim, rohan);
            float baseSpeed = rohan.CurrentMoveSpeed;
            ArmAndAwaken();

            Assert.AreEqual(baseSpeed + 100f, rohan.CurrentMoveSpeed, 0.5f, "Awakened Rohan must gain +100 move speed.");
            enemy.Position = new Vector2(-420f, 0f);
            enemy.Facing = Vector2.UnitX;

            Assert.AreEqual(360f, t.EffectiveConeAngle(rohan));
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(rohan.abilities.IndexOf(t), new Vector2(400f, 0f))));
            Step(t.CastTime + t.GazeRequired + 0.25f);
            Assert.IsNotNull(RohanArtBookModifier.Of(enemy, rohan), "Awakened T must work 360 degrees around Rohan.");
        }

        [Test]
        public void Awakened_DAppliesToAllIn1000_AndAllowsTwoSimultaneousRulesPerUnit()
        {
            sim.Wtf = true;
            var book = RohanStandController.Of(rohan);
            var enemy2 = sim.Spawn(1, new Vector2(0f, 800f), 2500f, 320f, Loadouts.Ricardo);
            var enemyOut = sim.Spawn(1, new Vector2(1150f, 0f), 2500f, 320f, Loadouts.Ikki);

            float baseSpeed = rohan.CurrentMoveSpeed;
            ArmAndAwaken();

            Assert.AreEqual(baseSpeed + 100f, rohan.CurrentMoveSpeed, 0.5f, "Awakened Rohan must gain +100 move speed.");
            enemy.Position = new Vector2(650f, 0f);
            enemy2.Position = new Vector2(0f, 800f);
            enemyOut.Position = new Vector2(1150f, 0f);

            book.SetBookHandForTest(
                RohanBookCondition.ShowBack, RohanBookCondition.UseCounter, RohanBookCondition.UsePig,
                RohanBookEffect.Health, RohanBookEffect.Cooldowns, RohanBookEffect.Doubles,
                RohanBookPower.Ink, RohanBookPower.Ink, RohanBookPower.Ink);
            Assert.IsTrue(sim.PrepareCommandBook(rohan, 0, 0, 0));
            Assert.IsTrue(sim.PrepareCommandBook(rohan, 1, 1, 1));
            Assert.IsTrue(sim.SelectCommandBookSlot(rohan, 0));

            int dIdx = rohan.abilities.IndexOf(book);
            // Cast 1: AoE D inscribes Slot 0 (ShowBack -> Health) onto BOTH enemy and enemy2 (within 1000), not enemyOut (1150).
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(dIdx, rohan.Position)));
            Step(book.CastTime + 0.06f);

            Assert.AreEqual(1, CountRules(enemy));
            Assert.AreEqual(1, CountRules(enemy2));
            Assert.AreEqual(0, CountRules(enemyOut));

            // Cast 2: AoE D inscribes Slot 1 (UseCounter -> Cooldowns) onto BOTH enemies without removing Slot 0!
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(dIdx, rohan.Position)));
            Step(book.CastTime + 0.06f);

            Assert.AreEqual(2, CountRules(enemy));
            Assert.AreEqual(2, CountRules(enemy2));
            Assert.AreEqual(2, book.GetInscribedRules(rohan, enemy2, out byte c1, out byte e1, out byte c2, out byte e2));
            Assert.AreEqual((byte)RohanBookCondition.ShowBack, c1);
            Assert.AreEqual((byte)RohanBookCondition.UseCounter, c2);

            // Wait for arm grace, then have enemy2 (Ricardo) use counter (F) — second rule must trigger with PURE page damage!
            Step(RohanBookData.ArmGraceSeconds + 0.05f);
            enemy2.BaseMagicResistance = 0.50f;
            float hpBefore = enemy2.Health;
            var ricardoCounter = RicardoF.Of(enemy2);
            Assert.IsTrue(sim.Apply(enemy2, Order.Cast(enemy2.abilities.IndexOf(ricardoCounter), enemy2.Position)));

            Assert.AreEqual(1, CountRules(enemy2), "Only the triggered UseCounter rule should be consumed; ShowBack remains.");
            Assert.IsNotNull(Perception.Find(enemy2, PerceptionEffect.Cooldowns));
            float expectedPurePage = enemy2.MaxHealth * RohanE.Of(rohan).MaxHealthPercent * 0.01f;
            Assert.AreEqual(expectedPurePage, hpBefore - enemy2.Health, 0.5f, "Awakened D rule damage must be pure.");

            // Cast 3 onto enemy (already has 2 rules) -> caps at 2 by evicting oldest rule.
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(dIdx, rohan.Position)));
            Step(book.CastTime + 0.06f);
            Assert.AreEqual(2, CountRules(enemy));
        }

        [Test]
        public void Snapshot_RoundTripsRohanComboStagesAndTwoRules()
        {
            sim.Wtf = true;
            float baseSpeed = rohan.CurrentMoveSpeed;
            ArmAndAwaken();

            Assert.AreEqual(baseSpeed + 100f, rohan.CurrentMoveSpeed, 0.5f, "Awakened Rohan must gain +100 move speed.");
            enemy.Position = new Vector2(500f, 0f);
            var book = RohanStandController.Of(rohan);
            book.SetBookHandForTest(
                RohanBookCondition.ShowBack, RohanBookCondition.UseCounter, RohanBookCondition.UsePig,
                RohanBookEffect.Health, RohanBookEffect.Cooldowns, RohanBookEffect.Doubles,
                RohanBookPower.Ink, RohanBookPower.Ink, RohanBookPower.Ink);
            Assert.IsTrue(sim.PrepareCommandBook(rohan, 0, 0, 0));
            Assert.IsTrue(sim.PrepareCommandBook(rohan, 1, 1, 1));
            int dIdx = rohan.abilities.IndexOf(book);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(dIdx, rohan.Position)));
            Step(book.CastTime + 0.06f);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(dIdx, rohan.Position)));
            Step(book.CastTime + 0.06f);

            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                sim.WriteState(w);

            ms.Position = 0;
            var mirror = new Simulation(isAuthority: false);
            using (var r = new BinaryReader(ms))
                mirror.ReadState(r);

            var mirrorRohan = mirror.GetUnit(rohan.Id);
            var mirrorEnemy = mirror.GetUnit(enemy.Id);
            Assert.AreEqual(RohanComboStage.Awakened, RohanCombo.Of(mirrorRohan).Stage);
            Assert.IsTrue(RohanCombo.IsAwakened(mirrorRohan));
            Assert.AreEqual(100f, RohanComboAwakenedModifier.Of(mirrorRohan).MoveSpeedBonusValue, 0.01f);
            Assert.AreEqual(2, CountRules(mirrorEnemy));
        }

        [Test]
        public void ReviveStart_StopsGlobalTimeFor1Second_ThenResumesAndPushesEnemies()
        {
            int gIdx = rohan.abilities.IndexOf(combo);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(gIdx, rohan.Position)));
            sim.ApplyDamage(enemy, rohan, rohan.MaxHealth * 5f, bypassInvulnerability: true);
            Assert.IsFalse(rohan.IsAlive);

            Step(combo.ReviveDelay + 0.05f);

            // Now inside the 1.0 s global time stop.
            Assert.AreEqual(RohanComboStage.Reviving, combo.Stage);
            Assert.IsTrue(combo.IsTimeStopped(rohan));
            Assert.IsNotNull(RohanComboTimeStopModifier.Of(rohan));
            Assert.LessOrEqual(sim.GlobalTimeScale, 0.001f, "Global time must be stopped during Daga Kotowaru.");
            Assert.AreEqual(1f, rohan.TimeScale, 0.01f, "Rohan's own clock must keep running at 1.0x.");
            Assert.LessOrEqual(enemy.TimeScale, 0.001f, "Enemy time must be frozen during the 1.0 s stop.");

            // Command enemy to walk away while frozen; enemy must stay frozen during the 1.0 s stop.
            Assert.IsTrue(sim.Apply(enemy, Order.Move(new Vector2(220f, 800f))));

            // Snapshot round-trip during active time stop.
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                    sim.WriteState(w);
                ms.Position = 0;
                var mirror = new Simulation(isAuthority: false);
                using (var r = new BinaryReader(ms))
                    mirror.ReadState(r);
                var mr = mirror.GetUnit(rohan.Id);
                Assert.IsNotNull(RohanComboTimeStopModifier.Of(mr));
                Assert.IsTrue(RohanCombo.Of(mr).IsTimeStopped(mr));
            }

            Vector2 frozenPos = enemy.Position;
            Step(0.75f);
            Assert.Less(Vector2.Distance(frozenPos, enemy.Position), 2f, "Enemy must stay frozen throughout the 1.0 s time stop.");
            Assert.LessOrEqual(sim.GlobalTimeScale, 0.001f);

            // Cross the 1.0 s boundary: time resumes and knockback fires.
            Step(0.35f);
            Assert.IsFalse(combo.IsTimeStopped(rohan));
            Assert.IsNull(RohanComboTimeStopModifier.Of(rohan));
            Assert.AreEqual(1f, sim.GlobalTimeScale, 0.01f, "Global time must resume cleanly after 1.0 s.");
            Assert.AreEqual(1f, enemy.TimeScale, 0.01f);

            // Finish reviving and verify enemy was pushed out to ~600 u once time resumed.
            Step(combo.ReviveDuration);
            Assert.AreEqual(RohanComboStage.Awakened, combo.Stage);
            Assert.GreaterOrEqual(Vector2.Distance(rohan.Position, enemy.Position), 585f);
        }

        [Test]
        public void Awakened_WithBeneficialArt_DisablesEnemyAoED_AllowsSelfTargetBook_ResetsF_AndCastsAoEInspiration()
        {
            var allyNear = sim.Spawn(0, new Vector2(0f, 900f), 2000f, 320f, Loadouts.Ikki);
            var allyFar = sim.Spawn(0, new Vector2(0f, 1450f), 2000f, 320f, Loadouts.Ricardo);
            Assert.IsTrue(TalentCatalog.TryGetNode(rohan.Loadout, RohanTalents.Zeal, out var zealNode));
            Assert.IsTrue(sim.AddTalentCurrency(rohan, zealNode.Tier, zealNode.Cost));
            Assert.IsTrue(sim.UnlockTalent(rohan, RohanTalents.Zeal));
            Assert.IsTrue(TalentCatalog.TryGetNode(rohan.Loadout, RohanTalents.BeneficialArt, out var benNode));
            Assert.IsTrue(sim.AddTalentCurrency(rohan, benNode.Tier, benNode.Cost));
            Assert.IsTrue(sim.UnlockTalent(rohan, RohanTalents.BeneficialArt));

            var f = RohanF.Of(rohan);
            var d = RohanStandController.Of(rohan);
            f.CooldownRemaining = 18f;

            ArmAndAwaken();

            // With BeneficialArt, F cooldown IS reset, and D switches off enemy-AoE in favor of self+ally 1600 range.
            Assert.AreEqual(0f, f.CooldownRemaining, "With BeneficialArt, awakening must also reset F cooldown.");
            Assert.IsFalse(d.CastsAroundOwner(rohan), "With BeneficialArt, awakened D must not use enemy AoE mode.");
            Assert.IsTrue(d.RequiresUnitTargetFor(rohan));
            Assert.IsTrue(d.AllowsSelfTarget(rohan), "With BeneficialArt, awakened D must allow casting on self.");
            Assert.AreEqual(RohanCombo.BeneficialBookCastRange, d.UnitCastRangeFor(rohan), 0.1f);
            Assert.AreEqual(2, d.MaxRulesPerTarget(rohan));

            // F becomes AoE 1200 Inspiration on Rohan + all allies within 1200 (incl. Zeal heal & Zeal dash recast).
            Assert.IsTrue(f.IsAreaInspiration(rohan));
            Assert.IsFalse(f.RequiresUnitTargetFor(rohan));
            Assert.AreEqual(RohanCombo.BeneficialInspirationRadius, f.AreaHintFor(rohan), 0.1f);

            rohan.Health = 800f;
            allyNear.Health = 800f;
            allyFar.Health = 800f;
            sim.ApplyModifier<RohanThrowSlowModifier>(allyNear, enemy, 5f);

            int fIdx = rohan.abilities.IndexOf(f);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(fIdx, rohan.Position)));
            Step(f.CastTime + 0.06f);

            Assert.IsNotNull(RohanInspirationModifier.Of(rohan, rohan), "AoE F must buff Rohan himself.");
            Assert.IsNotNull(RohanInspirationModifier.Of(allyNear, rohan), "AoE F must buff allies within 1200.");
            Assert.IsNull(RohanInspirationModifier.Of(allyFar, rohan), "AoE F must not reach allies beyond 1200.");
            Assert.IsFalse(HasModifier<RohanThrowSlowModifier>(allyNear), "AoE F must dispel debuffs on nearby allies.");
            Assert.Greater(rohan.Health, 800f + 100f, "AoE F with Zeal must heal Rohan.");
            Assert.Greater(allyNear.Health, 800f + 100f, "AoE F with Zeal must heal nearby allies.");
            Assert.AreEqual(800f, allyFar.Health, 0.1f, "Out-of-range ally must not be healed.");
            Assert.IsTrue(f.ZealRecastReady, "AoE F with Zeal must unlock Zeal dash recast to an inspired ally.");
            Assert.AreEqual(allyNear.Id, f.ZealTargetId);
        }

        [Test]
        public void RohanRelic_IsPlayable_Soulbound_UnlocksG_GrantsTalentCurrency_AndWorksWithShiroProjection()
        {
            Assert.IsFalse(Loadouts.IsSandboxOnly(Loadouts.Rohan), "Rohan must no longer be sandbox-only.");
            bool inPlayable = false;
            for (int i = 0; i < Loadouts.PlayableHeroes.Count; i++)
                if (Loadouts.PlayableHeroes[i] == Loadouts.Rohan) { inPlayable = true; break; }
            Assert.IsTrue(inPlayable, "Rohan must be included in Loadouts.PlayableHeroes.");

            Assert.AreEqual(ItemId.RohanRelic, ItemCatalog.RelicForHero(Loadouts.Rohan));
            Assert.IsTrue(ItemCatalog.IsRelic(ItemId.RohanRelic));
            Assert.IsTrue(ItemCatalog.GrantsTalentCurrencyOnAcquire(ItemId.RohanRelic));
            Assert.AreEqual(ItemCatalog.RelicCost, ItemCatalog.Cost(ItemId.RohanRelic));
            Assert.IsFalse(ItemCatalog.IsSellable(ItemId.RohanRelic));
            Assert.IsFalse(ItemCatalog.IsDroppable(ItemId.RohanRelic));
            Assert.IsFalse(ItemCatalog.IsShareable(ItemId.RohanRelic));

            var s = new Simulation();
            s.Rounds.Enabled = true;
            var rHero = s.Spawn(0, Vector2.Zero, 2000f, 325f, Loadouts.Rohan);
            var shiro = s.SpawnMaster(rHero, Loadouts.Shiro);
            var opp = s.Spawn(1, new Vector2(600f, 0f), 2000f, 320f, Loadouts.Ikki);
            var g = RohanCombo.Of(rHero);
            int gIdx = rHero.abilities.IndexOf(g);

            Assert.IsTrue(g.IsLocked(s, rHero), "Rohan G must be locked in rounds mode without RohanRelic.");
            Assert.IsFalse(s.Apply(rHero, Order.Cast(gIdx, rHero.Position)));

            var proj = ShiroProjection.Of(shiro);
            Assert.IsNotNull(proj);
            Assert.IsTrue(proj.IsProjectableItem(rHero, ItemId.RohanRelic));
            Assert.IsFalse(proj.IsProjectableItem(opp, ItemId.RohanRelic));
            Assert.AreEqual(proj.CostInSeals(ItemId.IkkiRelic, shiro), proj.CostInSeals(ItemId.RohanRelic, shiro));

            Assert.IsTrue(s.GiveHeroRelic(rHero));
            Assert.IsTrue(rHero.HasItem(ItemId.RohanRelic));
            Assert.IsFalse(g.IsLocked(s, rHero), "RohanRelic must unlock Rohan G in rounds mode.");
            Assert.AreEqual(1, rHero.YellowTalentCurrency);
            Assert.AreEqual(1, rHero.RedTalentCurrency);
            Assert.IsFalse(s.GiveHeroRelic(rHero), "Duplicate RohanRelic grant must be rejected.");

            // Snapshot round-trip
            byte[] bytes;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                s.WriteState(bw);
                bytes = ms.ToArray();
            }
            var mirror = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream(bytes))
            using (var br = new BinaryReader(ms))
                mirror.ReadState(br);
            Assert.IsTrue(mirror.GetUnit(rHero.Id).HasItem(ItemId.RohanRelic),
                "ItemId.RohanRelic must round-trip cleanly in snapshots.");

            // Loadout swap converts RohanRelic <-> IkkiRelic cleanly.
            s.SetHeroLoadout(rHero, Loadouts.Ikki);
            Assert.IsTrue(rHero.HasItem(ItemId.IkkiRelic));
            Assert.IsFalse(rHero.HasItem(ItemId.RohanRelic));
            s.SetHeroLoadout(rHero, Loadouts.Rohan);
            Assert.IsTrue(rHero.HasItem(ItemId.RohanRelic));
            Assert.IsFalse(rHero.HasItem(ItemId.IkkiRelic));
        }

        static bool HasModifier<T>(Unit u) where T : Modifier
        {
            for (int i = 0; i < u.Modifiers.Count; i++)
                if (u.Modifiers[i] is T) return true;
            return false;
        }

        int CountRules(Unit u)
        {
            int n = 0;
            for (int i = 0; i < u.Modifiers.Count; i++)
                if (u.Modifiers[i] is RohanWrittenRuleModifier m && m.Caster?.Id == rohan.Id)
                    n++;
            return n;
        }
    }
}
