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

        [Test]
        public void Awakened_DPerTargetCooldown_AllowsTwoImmediateRulesBeforeEightSecondLockout()
        {
            Assert.IsFalse(sim.Wtf);
            var book = RohanStandController.Of(rohan);
            var enemy2 = sim.Spawn(1, new Vector2(1500f, 0f), 2500f, 320f, Loadouts.Ikki);
            ArmAndAwaken();

            enemy.Position = new Vector2(550f, 0f);
            enemy2.Position = new Vector2(1500f, 0f);

            book.SetBookHandForTest(
                RohanBookCondition.ShowBack, RohanBookCondition.UseCounter, RohanBookCondition.UsePig,
                RohanBookEffect.Health, RohanBookEffect.Cooldowns, RohanBookEffect.Doubles,
                RohanBookPower.Ink, RohanBookPower.Ink, RohanBookPower.Ink);
            Assert.IsTrue(sim.PrepareCommandBook(rohan, 0, 0, 0));
            Assert.IsTrue(sim.PrepareCommandBook(rohan, 1, 1, 1));
            Assert.IsTrue(sim.SelectCommandBookSlot(rohan, 0));

            int dIdx = rohan.abilities.IndexOf(book);
            // Cast 1 onto enemy: inscribes rule 1 and does NOT lock enemy out yet.
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(dIdx, rohan.Position)));
            Step(book.CastTime + 0.06f);
            Assert.AreEqual(1, CountRules(enemy));
            Assert.AreEqual(0f, book.TargetCooldownRemaining(enemy.Id), 1e-4f,
                "First awakened D rule must leave 1 immediate follow-up cast available without per-target lockout.");
            Assert.IsTrue(book.HasAnyAreaTargetInRange(sim, rohan));

            // Snapshot round-trip between Cast 1 and Cast 2 preserves the 1-cast burst state.
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                    sim.WriteState(w);
                ms.Position = 0;
                var mirror = new Simulation(isAuthority: false);
                using (var r = new BinaryReader(ms))
                    mirror.ReadState(r);
                var mRohan = mirror.GetUnit(rohan.Id);
                var mBook = RohanStandController.Of(mRohan);
                Assert.AreEqual(0f, mBook.TargetCooldownRemaining(enemy.Id), 1e-4f);
                Assert.IsTrue(mBook.HasAnyAreaTargetInRange(mirror, mRohan));
            }

            // Bring enemy2 into range, wait only D's short 0.4s global CD, then cast 2 immediately.
            enemy2.Position = new Vector2(0f, 650f);
            Step(book.Cooldown + 0.05f);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(dIdx, rohan.Position)));
            Step(book.CastTime + 0.06f);

            Assert.AreEqual(2, CountRules(enemy), "Rohan must be able to throw 2 rules immediately on enemy without waiting 8 s.");
            Assert.AreEqual(1, CountRules(enemy2), "enemy2 received its 1st rule.");
            Assert.Greater(book.TargetCooldownRemaining(enemy.Id), book.PerTargetCooldown - 0.5f,
                "After 2nd awakened rule, enemy must enter full 8 s individual cooldown.");
            Assert.AreEqual(0f, book.TargetCooldownRemaining(enemy2.Id), 1e-4f,
                "enemy2 only received 1 rule so it must remain castable immediately.");

            // Cast 3: skips enemy (on CD), inscribes 2nd rule on enemy2 and puts enemy2 on CD too.
            Step(book.Cooldown + 0.05f);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(dIdx, rohan.Position)));
            Step(book.CastTime + 0.06f);
            Assert.AreEqual(2, CountRules(enemy));
            Assert.AreEqual(2, CountRules(enemy2));
            Assert.Greater(book.TargetCooldownRemaining(enemy2.Id), book.PerTargetCooldown - 0.5f);
            Assert.IsFalse(book.HasAnyAreaTargetInRange(sim, rohan));
            Assert.IsTrue(book.HasAnyAreaEnemyOnCooldownInRange(sim, rohan, out float minCd));
            Assert.Greater(minCd, 6f);

            // Prepare a fresh hand, wait for enemy's 8 s CD to expire -> can again throw 2 rules immediately!
            Step(book.TargetCooldownRemaining(enemy.Id) + 0.1f);
            Assert.AreEqual(0f, book.TargetCooldownRemaining(enemy.Id), 1e-4f);
            book.SetBookHandForTest(
                RohanBookCondition.ShowBack, RohanBookCondition.UseCounter, RohanBookCondition.UsePig,
                RohanBookEffect.Health, RohanBookEffect.Cooldowns, RohanBookEffect.Doubles,
                RohanBookPower.Ink, RohanBookPower.Ink, RohanBookPower.Ink);
            Assert.IsTrue(sim.PrepareCommandBook(rohan, 0, 0, 0));
            Assert.IsTrue(sim.PrepareCommandBook(rohan, 1, 1, 1));
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(dIdx, rohan.Position)));
            Step(book.CastTime + 0.06f);
            Assert.AreEqual(0f, book.TargetCooldownRemaining(enemy.Id), 1e-4f,
                "After 8 s CD expires, enemy must again allow 2 back-to-back rules.");
            Step(book.Cooldown + 0.05f);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(dIdx, rohan.Position)));
            Step(book.CastTime + 0.06f);
            Assert.Greater(book.TargetCooldownRemaining(enemy.Id), book.PerTargetCooldown - 0.5f);
        }

        [Test]
        public void Awakened_BeneficialArtD_AllowsTwoImmediateRulesOnSelfBeforeCooldown()
        {
            Assert.IsFalse(sim.Wtf);
            sim.Spawn(0, new Vector2(0f, 500f), 2000f, 320f, Loadouts.Ikki);
            Assert.IsTrue(TalentCatalog.TryGetNode(rohan.Loadout, RohanTalents.BeneficialArt, out var benNode));
            Assert.IsTrue(sim.AddTalentCurrency(rohan, benNode.Tier, benNode.Cost));
            Assert.IsTrue(sim.UnlockTalent(rohan, RohanTalents.BeneficialArt));

            var book = RohanStandController.Of(rohan);
            ArmAndAwaken();

            book.SetAllyBookHandForTest(
                RohanAllyCondition.UnderFire, RohanAllyCondition.TrumpCard, RohanAllyCondition.OnTheBrink,
                RohanAllyEffect.PlotArmor, RohanAllyEffect.Montage, RohanAllyEffect.SecondWind);
            Assert.IsTrue(sim.PrepareCommandBook(rohan, 0, 0, 0));
            Assert.IsTrue(sim.PrepareCommandBook(rohan, 1, 1, 1));
            int dIdx = rohan.abilities.IndexOf(book);

            // Cast 1 on self -> no lockout yet.
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(dIdx, rohan.Id, rohan.Position)));
            Step(book.CastTime + 0.06f);
            Assert.AreEqual(1, book.GetInscribedRules(rohan, rohan, out _, out _, out _, out _));
            Assert.AreEqual(0f, book.TargetCooldownRemaining(rohan.Id), 1e-4f);

            // Cast 2 on self immediately after 0.4s D CD -> 2 rules active, now 8s lockout starts.
            Step(book.Cooldown + 0.05f);
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(dIdx, rohan.Id, rohan.Position)));
            Step(book.CastTime + 0.06f);
            Assert.AreEqual(2, book.GetInscribedRules(rohan, rohan, out _, out _, out _, out _));
            Assert.Greater(book.TargetCooldownRemaining(rohan.Id), book.PerTargetCooldown - 0.5f);

            // Cast 3 on self is rejected by per-target cooldown.
            Step(book.Cooldown + 0.05f);
            Assert.IsFalse(sim.Apply(rohan, Order.CastOn(dIdx, rohan.Id, rohan.Position)));
        }

        [Test]
        public void RoundEnd_DoesNotTriggerDuringDeadDelayOrReviving_ForTimeoutZoneOvertimeOrDefeatTimer()
        {
            // 1. Round clock timeout while Rohan is in DeadDelay & post-TimeStop Reviving.
            {
                var s = new Simulation();
                var r = s.Spawn(0, Vector2.Zero, 2000f, 325f, Loadouts.Rohan);
                var e = s.Spawn(1, new Vector2(300f, 0f), 2500f, 320f, Loadouts.Ricardo);
                s.StartMatch(Vector2.Zero, new Vector2(300f, 0f), buyTime: 0f);
                s.GiveHeroRelic(r);
                s.Rounds.Remaining = 0.5f;
                var g = RohanCombo.Of(r);
                Assert.IsTrue(s.Apply(r, Order.Cast(r.abilities.IndexOf(g), r.Position)));
                s.ApplyDamage(e, r, r.MaxHealth * 5f, bypassInvulnerability: true);
                Assert.AreEqual(RohanComboStage.DeadDelay, g.Stage);

                // Step past DeadDelay + TimeStop + almost full Reviving (3.4 s total > 0.5 s remaining).
                for (int i = TestTime.Ticks(g.ReviveDelay + g.ReviveDuration - 0.15f); i > 0; i--)
                {
                    s.Step();
                    Assert.IsTrue(s.Rounds.Active, "Round must NOT end by timeout while Rohan is resurrecting.");
                    Assert.AreEqual(1, s.Rounds.RoundNumber);
                }

                // Finish revive -> awakened, then remaining 0.5 s ticks out and ends the round cleanly.
                for (int i = TestTime.Ticks(0.25f); i > 0; i--) s.Step();
                Assert.AreEqual(RohanComboStage.Awakened, g.Stage);
                Assert.IsTrue(s.Rounds.Active);
                for (int i = TestTime.Ticks(0.75f); i > 0; i--) s.Step();
                Assert.AreEqual(RoundEndReason.TimeoutDraw, s.Rounds.LastEndReason);
            }

            // 2. Capture zone almost captured (19.5 / 20.0 s) & enemy standing inside while Rohan resurrects.
            {
                var s = new Simulation();
                var r = s.Spawn(0, new Vector2(2000f, 0f), 2000f, 325f, Loadouts.Rohan);
                var e = s.Spawn(1, Vector2.Zero, 2500f, 320f, Loadouts.Ricardo);
                s.StartMatch(new Vector2(-500f, 0f), new Vector2(500f, 0f), captureZoneCenter: Vector2.Zero, zoneActivationDelay: 0f, buyTime: 0f);
                s.GiveHeroRelic(r);
                r.Position = new Vector2(2000f, 0f);
                e.Position = Vector2.Zero;
                s.Rounds.ZoneProgress1 = RoundState.ZoneCaptureTime - 0.3f;

                var g = RohanCombo.Of(r);
                Assert.IsTrue(s.Apply(r, Order.Cast(r.abilities.IndexOf(g), r.Position)));
                s.ApplyDamage(e, r, r.MaxHealth * 5f, bypassInvulnerability: true);

                for (int i = TestTime.Ticks(g.ReviveDelay + g.ReviveDuration - 0.10f); i > 0; i--)
                {
                    s.Step();
                    Assert.IsTrue(s.Rounds.Active, "Round must NOT end by zone capture while Rohan is resurrecting.");
                }
                for (int i = TestTime.Ticks(0.20f); i > 0; i--) s.Step();
                Assert.AreEqual(RohanComboStage.Awakened, g.Stage);
            }

            // 3. Enemy team already wiped with 0.3 s left on DefeatRemaining1 when Rohan dies with G armed.
            {
                var s = new Simulation();
                var r = s.Spawn(0, Vector2.Zero, 2000f, 325f, Loadouts.Rohan);
                var e = s.Spawn(1, new Vector2(300f, 0f), 2500f, 320f, Loadouts.Ricardo);
                s.StartMatch(Vector2.Zero, new Vector2(300f, 0f), buyTime: 0f);
                s.GiveHeroRelic(r);
                s.ApplyDamage(r, e, e.MaxHealth * 5f, bypassInvulnerability: true);
                Assert.Greater(s.Rounds.DefeatRemaining1, 0f);
                s.Rounds.DefeatRemaining1 = 0.3f;

                var g = RohanCombo.Of(r);
                Assert.IsTrue(s.Apply(r, Order.Cast(r.abilities.IndexOf(g), r.Position)));
                s.ApplyDamage(e, r, r.MaxHealth * 5f, bypassInvulnerability: true);
                Assert.AreEqual(RohanComboStage.DeadDelay, g.Stage);
                Assert.Less(s.Rounds.DefeatRemaining0, 0f, "Rohan's team must not arm defeat timer during DeadDelay.");

                for (int i = TestTime.Ticks(g.ReviveDelay + g.ReviveDuration - 0.10f); i > 0; i--)
                {
                    s.Step();
                    Assert.IsTrue(s.Rounds.Active, "Enemy defeat timer must pause while Rohan is resurrecting.");
                }
                for (int i = TestTime.Ticks(0.20f); i > 0; i--) s.Step();
                Assert.AreEqual(RohanComboStage.Awakened, g.Stage);
                // After revive completes, enemy's remaining 0.3 s finishes and Rohan's team wins.
                for (int i = TestTime.Ticks(0.50f); i > 0; i--) s.Step();
                Assert.AreEqual(0, s.Rounds.LastRoundWinner);
                Assert.AreEqual(RoundEndReason.Elimination, s.Rounds.LastEndReason);
            }

            // 4. Dante's Clock expiring during DeadDelay keeps RoundRevivePending synced and transitions into Reviving cleanly.
            {
                var s = new Simulation();
                var r = s.Spawn(0, Vector2.Zero, 2000f, 325f, Loadouts.Rohan);
                var e = s.Spawn(1, new Vector2(300f, 0f), 2500f, 320f, Loadouts.Ricardo);
                s.StartMatch(Vector2.Zero, new Vector2(300f, 0f), buyTime: 0f);
                s.GiveHeroRelic(r);
                Assert.IsTrue(s.TryAddItem(r, ItemId.DanteClock));
                Assert.IsTrue(s.Apply(r, Order.UseItem(r.FindItemSlot(ItemId.DanteClock))));
                var g = RohanCombo.Of(r);
                Assert.IsTrue(s.Apply(r, Order.Cast(r.abilities.IndexOf(g), r.Position)));
                s.ApplyDamage(e, r, r.MaxHealth * 5f, bypassInvulnerability: true);
                Assert.AreEqual(RohanComboStage.DeadDelay, g.Stage);
                Assert.IsTrue(r.RoundRevivePending);

                DanteClockModifier.Of(r).Remaining = 0.2f;
                for (int i = TestTime.Ticks(0.30f); i > 0; i--) s.Step();
                Assert.IsNull(DanteClockModifier.Of(r));
                Assert.IsTrue(r.IsAlive, "Dante's Clock revived Rohan early during DeadDelay.");
                Assert.IsTrue(r.RoundRevivePending, "SyncRoundRevivePending must keep RoundRevivePending true while DeadDelay is still active.");
                Assert.Less(s.Rounds.DefeatRemaining0, 0f);

                for (int i = TestTime.Ticks(g.ReviveDelay + g.ReviveDuration + 0.1f); i > 0; i--) s.Step();
                Assert.AreEqual(RohanComboStage.Awakened, g.Stage);
                Assert.IsFalse(r.RoundRevivePending);
            }

            // 5. Overtime return grace (1.5 s) does not expire and end the round while Rohan is resurrecting.
            {
                var s = new Simulation();
                var r = s.Spawn(0, Vector2.Zero, 2000f, 325f, Loadouts.Rohan);
                var e = s.Spawn(1, new Vector2(2000f, 0f), 2500f, 320f, Loadouts.Ricardo);
                s.StartMatch(new Vector2(-500f, 0f), new Vector2(500f, 0f), captureZoneCenter: Vector2.Zero, zoneActivationDelay: 0f, buyTime: 0f);
                s.GiveHeroRelic(r);
                r.Position = Vector2.Zero;
                e.Position = new Vector2(2000f, 0f);
                s.Rounds.Remaining = 0f;
                s.Rounds.OvertimeActive = true;
                s.Rounds.OvertimeGraceRemaining = 0.4f;

                var g = RohanCombo.Of(r);
                Assert.IsTrue(s.Apply(r, Order.Cast(r.abilities.IndexOf(g), r.Position)));
                s.ApplyDamage(e, r, r.MaxHealth * 5f, bypassInvulnerability: true);
                Assert.AreEqual(RohanComboStage.DeadDelay, g.Stage);

                for (int i = TestTime.Ticks(g.ReviveDelay + g.ReviveDuration - 0.10f); i > 0; i--)
                {
                    s.Step();
                    Assert.IsTrue(s.Rounds.Active, "Overtime grace must not end the round while Rohan is resurrecting.");
                }
                for (int i = TestTime.Ticks(0.20f); i > 0; i--) s.Step();
                Assert.AreEqual(RohanComboStage.Awakened, g.Stage);
                Assert.IsTrue(s.Rounds.Active);
            }
        }

        [Test]
        public void CrossInteractions_DanteClock_Illya_Len_WithRohan()
        {
            // 1. BeginRevive after early DanteClock revival cleanly cancels active RohanT (no art lingering in TimeStop).
            {
                var s = new Simulation();
                var r = s.Spawn(0, Vector2.Zero, 2000f, 325f, Loadouts.Rohan);
                var e = s.Spawn(1, new Vector2(300f, 0f), 2500f, 320f, Loadouts.Ricardo);
                s.GiveHeroRelic(r);
                Assert.IsTrue(s.TryAddItem(r, ItemId.DanteClock));
                int clockSlot = r.FindItemSlot(ItemId.DanteClock);
                Assert.GreaterOrEqual(clockSlot, 0);
                Assert.IsTrue(s.Apply(r, Order.UseItem(clockSlot)));
                var g = RohanCombo.Of(r);
                Assert.IsTrue(s.Apply(r, Order.Cast(r.abilities.IndexOf(g), r.Position)));
                s.ApplyDamage(e, r, r.MaxHealth * 5f, bypassInvulnerability: true);
                Assert.AreEqual(RohanComboStage.DeadDelay, g.Stage);

                DanteClockModifier.Of(r).Remaining = 0.2f;
                for (int i = TestTime.Ticks(0.30f); i > 0; i--) s.Step();
                Assert.IsTrue(r.IsAlive);

                var t = RohanT.Of(r);
                Assert.IsTrue(s.Apply(r, Order.Cast(r.abilities.IndexOf(t), e.Position)));
                for (int i = TestTime.Ticks(t.CastTime + 0.05f); i > 0; i--) s.Step();
                Assert.IsTrue(t.IsShowingArt, "RohanT must be active before G BeginRevive.");

                for (int i = TestTime.Ticks(g.ReviveDelay); i > 0; i--) s.Step();
                Assert.AreEqual(RohanComboStage.Reviving, g.Stage);
                Assert.IsFalse(t.IsShowingArt, "BeginRevive must cancel active RohanT instead of carrying it into TimeStop.");
            }

            // 2. Book D UseCounter triggers on DanteClock activation.
            {
                var s = new Simulation();
                var r = s.Spawn(0, Vector2.Zero, 2000f, 325f, Loadouts.Rohan);
                var e = s.Spawn(1, new Vector2(250f, 0f), 2500f, 320f, Loadouts.Ricardo);
                var book = RohanStandController.Of(r);
                book.SetBookHandForTest(
                    RohanBookCondition.UseCounter, RohanBookCondition.ShowBack, RohanBookCondition.UsePig,
                    RohanBookEffect.Doubles, RohanBookEffect.Health, RohanBookEffect.Cooldowns,
                    RohanBookPower.Ink, RohanBookPower.Ink, RohanBookPower.Ink);
                Assert.IsTrue(s.PrepareCommandBook(r, 0, 0, 0));
                Assert.IsTrue(s.Apply(r, Order.CastOn(r.abilities.IndexOf(book), e.Id, e.Position)));
                for (int i = TestTime.Ticks(book.CastTime + RohanBookData.ArmGraceSeconds + 0.10f); i > 0; i--) s.Step();

                Assert.IsTrue(s.TryAddItem(e, ItemId.DanteClock));
                Assert.IsTrue(s.Apply(e, Order.UseItem(0)));
                Assert.IsNotNull(Perception.Find(e, PerceptionEffect.Doubles), "UseCounter must trigger on Dante's Clock.");
            }

            // 3. Illya D-seal (ProtectionModifier) protects RohanStand from transferring lethal damage to Rohan.
            {
                var s = new Simulation();
                var r = s.Spawn(0, Vector2.Zero, 2000f, 325f, Loadouts.Rohan);
                var e = s.Spawn(1, new Vector2(250f, 0f), 2500f, 320f, Loadouts.Ricardo);
                var standCtrl = RohanStandController.Of(r);
                var stand = standCtrl.SummonOrCommandStand(s, r, new Vector2(80f, 0f), Vector2.UnitX, RohanStandAction.Idle, 0f, 5f);
                Assert.IsNotNull(stand);

                s.ApplyModifier<ProtectionModifier>(r, r, 3f, bypassInvulnerability: true);
                Assert.IsFalse(s.CanHitEnemy(e, stand, isDirect: false), "Protected Rohan's Stand must not be targetable by enemy attacks.");
                float hpBefore = r.Health;
                float dealt = s.ApplyDamage(e, stand, 600f);
                Assert.AreEqual(0f, dealt, 1e-3f);
                Assert.AreEqual(hpBefore, r.Health, 1e-3f);
            }

            // 4. RohanSafetyLockModifier blocks enemy Master / Summon harm (Len & Illya Heracles).
            {
                var s = new Simulation();
                var r = s.Spawn(0, Vector2.Zero, 2000f, 325f, Loadouts.Rohan);
                var e = s.Spawn(1, new Vector2(300f, 0f), 2500f, 320f, Loadouts.Ricardo);
                var lenMaster = s.SpawnMaster(e, Loadouts.Len);
                Assert.IsNotNull(lenMaster);
                RohanSafetyLockModifier.Apply(s, e, r, r.Id, 5f);

                Assert.IsTrue(s.IsHarmPrevented(lenMaster, r), "Safety Lock on enemy hero must prevent harm from their Master.");
                Assert.IsFalse(s.CanHitEnemy(lenMaster, r, isDirect: false));

                var storm = LenSnowstorm.Of(lenMaster);
                lenMaster.MasterUpgraded = true;
                s.ApplyModifier<LenSleepMarkModifier>(r, lenMaster, 3f, bypassInvulnerability: true);
                Assert.IsTrue(s.IsAbilityCastBlockedByModifiers(lenMaster, storm, new CastTarget(r.Position, r), out _),
                    "Safety Lock must block Master Len from casting Snowstorm onto protected Rohan.");
            }
        }

        [Test]
        public void ActivatedWhileBleeding_LethalBleedOnCastStillTriggersReviveAndAwakening()
        {
            sim.Rounds.Enabled = true;
            sim.Rounds.Active = true;
            sim.Rounds.BuyTimeRemaining = 0f;
            sim.Rounds.Remaining = 120f;
            Assert.IsTrue(sim.GiveHeroRelic(rohan));

            var vespa = sim.Spawn(1, new Vector2(400f, 0f), 2200f, 330f, Loadouts.Vespa);
            vespa.BaseAgility = 200f;
            rohan.Health = 50f;
            VespaD.ApplyBleed(sim, vespa, rohan, 10);
            Assert.IsNotNull(VespaBleedModifier.Of(rohan));

            int gIdx = rohan.abilities.IndexOf(combo);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(gIdx, rohan.Position)));

            Assert.IsFalse(rohan.IsAlive, "Lethal bleed proc on pressing G must kill Rohan.");
            Assert.AreEqual(RohanComboStage.DeadDelay, combo.Stage, "Dying to bleed triggered by G must enter DeadDelay.");
            Assert.IsTrue(rohan.RoundRevivePending, "RoundRevivePending must stay armed after lethal bleed on G cast.");
            Assert.Greater(combo.CooldownRemaining, 290f, "G cooldown must still start when lethal bleed triggers revive.");
            Assert.Less(sim.Rounds.DefeatRemaining0, 0f, "Round defeat timer must not arm while bleed-triggered G revive is pending.");

            Step(combo.ReviveDelay + combo.ReviveDuration + 0.15f);
            Assert.IsTrue(rohan.IsAlive, "Rohan must resurrect after dying to bleed while activating G.");
            Assert.AreEqual(RohanComboStage.Awakened, combo.Stage);
            Assert.AreEqual(rohan.MaxHealth * 0.5f, rohan.Health, 2f);
            Assert.IsNull(VespaBleedModifier.Of(rohan), "Bleed debuff must be cleared on death.");
        }

        [Test]
        public void ActivatedWhileBleeding_NonLethalOnG_ThenLethalBleedOnNextSkillStillRevives()
        {
            var vespa = sim.Spawn(1, new Vector2(400f, 0f), 2200f, 330f, Loadouts.Vespa);
            vespa.BaseAgility = 100f;
            VespaD.ApplyBleed(sim, vespa, rohan, 10);
            // Set HP so first bleed proc (on G) leaves Rohan alive, and second bleed proc (on Q) kills him.
            rohan.Health = 200f;

            int gIdx = rohan.abilities.IndexOf(combo);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(gIdx, rohan.Position)));
            Assert.IsTrue(rohan.IsAlive, "First bleed proc should leave Rohan alive.");
            Assert.AreEqual(RohanComboStage.Armed, combo.Stage);

            int qIdx = rohan.abilities.IndexOf(RohanQ.Of(rohan));
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(qIdx, vespa.Position)));
            Assert.IsFalse(rohan.IsAlive, "Second bleed proc on Q must kill Rohan.");
            Assert.AreEqual(RohanComboStage.DeadDelay, combo.Stage);

            Step(combo.ReviveDelay + combo.ReviveDuration + 0.15f);
            Assert.IsTrue(rohan.IsAlive);
            Assert.AreEqual(RohanComboStage.Awakened, combo.Stage);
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
