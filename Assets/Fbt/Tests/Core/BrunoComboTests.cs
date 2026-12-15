using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class BrunoComboTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static void StepSeconds(Simulation sim, float seconds)
        {
            int ticks = TestTime.Ticks(seconds);
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        [Test]
        public void FullSequence_StandDashAndBriefRush_LaunchesFarAway_ProgressesAllStages_AndEmitsAllCues()
        {
            var sim = new Simulation();
            var bruno = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Bruno);
            var enemy = sim.Spawn(1, new Vector2(360f, 0f), 5000f, 330f, Loadouts.MetalBat);

            var slots = Loadouts.Slots(Loadouts.Bruno);
            int gIndex = slots[7];
            Assert.AreEqual(2, gIndex, "Bruno G slot must map to BrunoCombo at ability index 2");

            var combo = BrunoCombo.Of(bruno);
            Assert.IsNotNull(combo);
            Assert.LessOrEqual(combo.RushTotalDuration, 1.50f + 1e-4f, "Stand rush before gang launch must be at most 1.5 s");
            float startHp = enemy.Health;

            Assert.IsTrue(sim.Apply(bruno, Order.Cast(gIndex, enemy.Position)), "G cast must start");

            var seenStages = new HashSet<BrunoComboStage>();
            var seenCues = new HashSet<int>();
            float peakHeight = 0f;
            float standRushMeasured = 0f;
            int rushHitCueCount = 0;
            uint lastEvId = 0;

            int maxTicks = TestTime.Ticks(13.0f);
            for (int i = 0; i < maxTicks; i++)
            {
                sim.Step();
                if (combo.Stage != BrunoComboStage.None) seenStages.Add(combo.Stage);
                if (combo.Stage == BrunoComboStage.StandRush) standRushMeasured += Simulation.TickDt;
                float h = sim.UnitHeight(enemy);
                if (h > peakHeight) peakHeight = h;

                for (int e = 0; e < sim.Events.Count; e++)
                {
                    var ev = sim.Events[e];
                    if (ev.Id <= lastEvId) continue;
                    lastEvId = ev.Id;
                    if (ev.UnitId == bruno.Id && ev.Kind == SimEventKind.AbilityCue && ev.AbilityIndex == gIndex)
                    {
                        seenCues.Add(ev.SecondaryId);
                        if (ev.SecondaryId == BrunoCombo.CueRushHit) rushHitCueCount++;
                    }
                }

                if (seenStages.Contains(BrunoComboStage.Outro) && combo.Stage == BrunoComboStage.None)
                    break;
            }

            Assert.AreEqual(BrunoComboStage.None, combo.Stage, "Combo must return to None after Outro");
            Assert.AreEqual(-1, combo.VictimId, "VictimId must clear after combo ends");
            Assert.That(standRushMeasured, Is.InRange(1.0f, 1.52f), "Stand rush must last briefly (<= 1.5 s) before gang launch");
            Assert.GreaterOrEqual(rushHitCueCount, combo.RushHitCount - 1, "Stand rush must emit barrage hit cues");
            Assert.Greater(peakHeight, 120f, "Victim must fly in a visible parabolic arc during Launching");
            Assert.Greater(Vector2.Distance(new Vector2(360f, 0f), enemy.Position), 750f, "Victim must be launched far away");
            Assert.Less(enemy.Health, startHp - 150f, "Stand rush + gang beatdown must deal substantial damage");

            Assert.IsTrue(seenStages.Contains(BrunoComboStage.StandDash));
            Assert.IsTrue(seenStages.Contains(BrunoComboStage.StandRush));
            Assert.IsTrue(seenStages.Contains(BrunoComboStage.Launching));
            Assert.IsTrue(seenStages.Contains(BrunoComboStage.Approach));
            Assert.IsTrue(seenStages.Contains(BrunoComboStage.DuoBeatdown));
            Assert.IsTrue(seenStages.Contains(BrunoComboStage.TrioBeatdown));
            Assert.IsTrue(seenStages.Contains(BrunoComboStage.Outro));

            Assert.IsTrue(seenCues.Contains(BrunoCombo.CueDashStart));
            Assert.IsTrue(seenCues.Contains(BrunoCombo.CueRushStart));
            Assert.IsTrue(seenCues.Contains(BrunoCombo.CueRushHit));
            Assert.IsTrue(seenCues.Contains(BrunoCombo.CueRushLaunchWindup));
            Assert.IsTrue(seenCues.Contains(BrunoCombo.CueLaunch));
            Assert.IsTrue(seenCues.Contains(BrunoCombo.CueVictimLand));
            Assert.IsTrue(seenCues.Contains(BrunoCombo.CueApproachStart));
            Assert.IsTrue(seenCues.Contains(BrunoCombo.CueStompMista));
            Assert.IsTrue(seenCues.Contains(BrunoCombo.CueStompNarancia));
            Assert.IsTrue(seenCues.Contains(BrunoCombo.CueAbbacchioJoin));
            Assert.IsTrue(seenCues.Contains(BrunoCombo.CueStompAbbacchio));
            Assert.IsTrue(seenCues.Contains(BrunoCombo.CueFinisher));
        }

        [Test]
        public void StandDash_MissesOpenAir_EndsCleanlyWithoutSpendingRoundUsage()
        {
            var sim = new Simulation();
            sim.Rounds.Enabled = true;
            var bruno = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Bruno);
            var enemy = sim.Spawn(1, new Vector2(-600f, 0f), 2000f, 330f, Loadouts.MetalBat);

            int gIndex = Loadouts.Slots(Loadouts.Bruno)[7];
            var combo = BrunoCombo.Of(bruno);
            Assert.IsTrue(combo.IsLocked(sim, bruno), "Bruno G combo must be locked without BrunoRelic in rounds mode");
            Assert.IsFalse(sim.Apply(bruno, Order.Cast(gIndex, new Vector2(800f, 0f))), "Bruno G combo must not cast without BrunoRelic in rounds mode");

            Assert.IsTrue(sim.GiveHeroRelic(bruno), "GiveHeroRelic must grant ItemId.BrunoRelic");
            Assert.IsFalse(combo.IsLocked(sim, bruno), "BrunoRelic must unlock Bruno G combo in rounds mode");
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(gIndex, new Vector2(800f, 0f))));

            bool sawDash = false;
            for (int i = 0; i < TestTime.Ticks(1.0f); i++)
            {
                sim.Step();
                if (combo.Stage == BrunoComboStage.StandDash) sawDash = true;
            }

            Assert.IsTrue(sawDash, "Stand must dash forward even when no enemy is in range");
            Assert.AreEqual(BrunoComboStage.None, combo.Stage, "Whiffed Stand dash must end cleanly");
            Assert.IsFalse(combo.UsedThisRound, "Whiffed Stand dash must not exhaust round usage");
            Assert.Greater(combo.CooldownRemaining, 1f, "Whiffed Stand dash must still consume cooldown");

            var stand = BrunoStandController.Of(bruno)?.GetActiveStand(sim);
            if (stand != null)
                Assert.IsFalse(BrunoStandCore.Of(stand).IsComboAction, "Stand must not stay stuck in a combo action after whiff");
        }

        [Test]
        public void StandDash_IgnoresWardsAndCatchesEnemyHeroBehind()
        {
            var sim = new Simulation();
            var bruno = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Bruno);
            var enemy = sim.Spawn(1, new Vector2(460f, 0f), 4000f, 330f, Loadouts.MetalBat);
            Assert.IsTrue(sim.TryAddItem(enemy, ItemId.WardObserver));
            Assert.IsTrue(sim.Apply(enemy, Order.UseItem(0, new Vector2(200f, 0f))));
            StepSeconds(sim, 0.45f);

            int gIndex = Loadouts.Slots(Loadouts.Bruno)[7];
            var combo = BrunoCombo.Of(bruno);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(gIndex, enemy.Position)));

            StepSeconds(sim, 0.55f);
            Assert.AreEqual(BrunoComboStage.StandRush, combo.Stage, "Stand dash must fly past enemy wards and latch onto the hero behind");
            Assert.AreEqual(enemy.Id, combo.VictimId, "Captured victim must be the enemy hero, not the ward");
        }

        [Test]
        public void StandDash_ClashesWithEqualLevelDash()
        {
            var sim = new Simulation();
            var bruno = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Bruno);
            var enemy = sim.Spawn(1, new Vector2(520f, 0f), 3000f, 330f, Loadouts.MetalBat);

            int gIndex = Loadouts.Slots(Loadouts.Bruno)[7];
            var combo = BrunoCombo.Of(bruno);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(gIndex, enemy.Position)));

            // Step to right when Bruno's Stand launches its LVL 4 dash, then pit an equal LVL 4 enemy dash head-on.
            StepSeconds(sim, 0.18f);
            Assert.AreEqual(BrunoComboStage.StandDash, combo.Stage);

            sim.StartDash(enemy, enemy.Abilities[0], Vector2.Zero, 2400f, new DashParams
            {
                Duration = 0.5f,
                HitRadius = 100f,
                CollisionRadius = 95f,
                Level = 4,
                StopOnHit = true,
            });

            bool sawClash = false;
            uint lastEvId = 0;
            for (int i = 0; i < TestTime.Ticks(0.45f); i++)
            {
                sim.Step();
                for (int e = 0; e < sim.Events.Count; e++)
                {
                    var ev = sim.Events[e];
                    if (ev.Id <= lastEvId) continue;
                    lastEvId = ev.Id;
                    if (ev.Kind == SimEventKind.AttackClash) sawClash = true;
                }
            }

            Assert.IsTrue(sawClash, "Equal LVL 4 enemy dash must clash with Bruno G Stand dash");
            Assert.AreEqual(BrunoComboStage.None, combo.Stage, "Clashed Stand dash must cancel cleanly without starting StandRush");
        }

        [Test]
        public void HigherLevelDefense_BlocksComboCleanly()
        {
            var sim = new Simulation();
            var bruno = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Bruno);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 2000f, 330f, Loadouts.MetalBat);

            var def = sim.ApplyDefense(enemy, enemy, level: 5, angle: 360f, duration: 2.0f, parry: ParryKind.None);
            Assert.IsNotNull(def);

            int gIndex = Loadouts.Slots(Loadouts.Bruno)[7];
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(gIndex, enemy.Position)));
            StepSeconds(sim, 0.55f);

            var combo = BrunoCombo.Of(bruno);
            Assert.AreEqual(BrunoComboStage.None, combo.Stage, "LVL 5 defense must block LVL 4 BrunoCombo Stand dash");
            Assert.AreEqual(300f, enemy.Position.X, 5f, "Blocked victim must not be launched");
        }

        [Test]
        public void StandRush_IsNonLethalSoGangBeatdownStillTriggers()
        {
            var sim = new Simulation();
            var bruno = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Bruno);
            var enemy = sim.Spawn(1, new Vector2(260f, 0f), 2000f, 330f, Loadouts.MetalBat);
            enemy.Health = 25f;

            int gIndex = Loadouts.Slots(Loadouts.Bruno)[7];
            var combo = BrunoCombo.Of(bruno);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(gIndex, enemy.Position)));

            bool reachedLaunching = false;
            bool reachedApproach = false;
            for (int i = 0; i < TestTime.Ticks(5.0f); i++)
            {
                sim.Step();
                if (combo.Stage == BrunoComboStage.Launching) reachedLaunching = true;
                if (combo.Stage == BrunoComboStage.Approach) reachedApproach = true;
            }

            Assert.IsTrue(reachedLaunching, "Non-lethal Stand rush must transition into Launching even against low-HP enemies");
            Assert.IsTrue(reachedApproach, "Non-lethal Launch must deliver low-HP victim to Passione gang");
        }

        [Test]
        public void Snapshot_RoundTripsStandRushAndBeatdownState()
        {
            var sim = new Simulation();
            var bruno = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Bruno);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 5000f, 330f, Loadouts.MetalBat);

            int gIndex = Loadouts.Slots(Loadouts.Bruno)[7];
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(gIndex, enemy.Position)));
            StepSeconds(sim, 0.85f); // Mid StandRush

            var src = BrunoCombo.Of(bruno);
            Assert.AreEqual(BrunoComboStage.StandRush, src.Stage, "Expected StandRush at 0.85s");
            AssertRoundTripMatches(sim, bruno.Id, src);

            StepSeconds(sim, 6.2f); // Mid TrioBeatdown
            Assert.AreEqual(BrunoComboStage.TrioBeatdown, src.Stage, "Expected TrioBeatdown after StandRush + Launch + Approach + Duo");
            AssertRoundTripMatches(sim, bruno.Id, src);
        }

        static void AssertRoundTripMatches(Simulation sim, int brunoId, BrunoCombo src)
        {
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

            var dst = BrunoCombo.Of(mirror.GetUnit(brunoId));
            Assert.IsNotNull(dst);
            Assert.AreEqual(src.Stage, dst.Stage);
            Assert.AreEqual(src.VictimId, dst.VictimId);
            Assert.AreEqual(src.StageElapsed, dst.StageElapsed, 1e-4f);
            Assert.AreEqual(src.LandPos.X, dst.LandPos.X, 1e-3f);
            Assert.AreEqual(src.LandPos.Y, dst.LandPos.Y, 1e-3f);
            Assert.AreEqual(src.LaunchDir.X, dst.LaunchDir.X, 1e-4f);
            Assert.AreEqual(src.LaunchDir.Y, dst.LaunchDir.Y, 1e-4f);
            Assert.AreEqual(src.NextKickIndex, dst.NextKickIndex);
            Assert.AreEqual(src.RushHitsDone, dst.RushHitsDone);
            Assert.AreEqual(src.LaunchWindupEmitted, dst.LaunchWindupEmitted);
        }

        [Test]
        public void OwnerKilledMidBeatdown_CompletesWithoutStickingVictim()
        {
            var sim = new Simulation();
            var bruno = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Bruno);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 5000f, 330f, Loadouts.MetalBat);

            int gIndex = Loadouts.Slots(Loadouts.Bruno)[7];
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(gIndex, enemy.Position)));
            StepSeconds(sim, 4.7f); // Inside DuoBeatdown (after StandDash + StandRush + Launching + Approach)

            var combo = BrunoCombo.Of(bruno);
            Assert.AreEqual(BrunoComboStage.DuoBeatdown, combo.Stage);

            // Kill Bruno mid-beatdown: StepWhileDead must advance gang to completion so victim is never permanently stuck.
            sim.ApplyDamage(enemy, bruno, 9999f, isDirect: true);
            Assert.IsFalse(bruno.IsAlive);

            StepSeconds(sim, 6.5f);
            Assert.AreEqual(BrunoComboStage.None, combo.Stage, "Combo must finish cleanly even if Bruno died mid-beatdown");
            Assert.IsFalse(combo.IsVictimHeld, "Victim hold must release after Outro");
        }

        [Test]
        public void CannotCastComboWhileHiddenInZipperOrStandStunned()
        {
            var sim = new Simulation();
            var bruno = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Bruno);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 2000f, 330f, Loadouts.Ikki);

            var d = BrunoD.Of(bruno);
            Assert.IsNotNull(d);
            d.Phase = BrunoZipperPhase.Hidden;

            int gIndex = Loadouts.Slots(Loadouts.Bruno)[7];
            Assert.IsFalse(sim.Apply(bruno, Order.Cast(gIndex, enemy.Position)), "G combo must not be castable while hidden inside a zipper");

            d.Phase = BrunoZipperPhase.None;
            var standCtrl = BrunoStandController.Of(bruno);
            var stand = standCtrl.SummonOrCommandStand(sim, bruno, new Vector2(100f, 0f), Vector2.UnitX, BrunoStandAction.Summon, 0.4f, 0f);
            Assert.IsNotNull(stand);
            sim.ApplyModifier<StunModifier>(stand, enemy, 2.0f, isDirect: true);

            Assert.IsFalse(sim.Apply(bruno, Order.Cast(gIndex, enemy.Position)), "G combo must not be castable while Sticky Fingers is stunned");
        }

        [Test]
        public void StandDash_SlowedByIkkiAura_KeepsComboDashPoseUntilEnd()
        {
            var sim = new Simulation();
            var bruno = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Bruno);
            var ikki = sim.Spawn(1, new Vector2(-500f, 0f), 2000f, 330f, Loadouts.Ikki);

            int gIndex = Loadouts.Slots(Loadouts.Bruno)[7];
            var combo = BrunoCombo.Of(bruno);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(gIndex, new Vector2(800f, 0f))));

            StepSeconds(sim, 0.85f);
            Assert.AreEqual(BrunoComboStage.StandDash, combo.Stage, "IkkiD slow aura must slow Bruno G Stand dash");
            var stand = BrunoStandController.Of(bruno)?.GetActiveStand(sim);
            Assert.IsNotNull(stand);
            Assert.AreEqual(BrunoStandAction.ComboDash, BrunoStandCore.Of(stand).Action,
                "Slowed Stand dash must keep ComboDash pose/anchor active until dash finishes");

            StepSeconds(sim, 2.5f);
            Assert.AreEqual(BrunoComboStage.None, combo.Stage, "Slowed whiffed Stand dash must still finish cleanly");
        }

        [Test]
        public void BrunoRelic_IsSoulbound_GrantsTalentCurrency_AndRoundTripsInSnapshot()
        {
            Assert.AreEqual(ItemId.BrunoRelic, ItemCatalog.RelicForHero(Loadouts.Bruno));
            Assert.IsTrue(ItemCatalog.IsRelic(ItemId.BrunoRelic));
            Assert.IsTrue(ItemCatalog.GrantsTalentCurrencyOnAcquire(ItemId.BrunoRelic));
            Assert.AreEqual(ItemCatalog.RelicCost, ItemCatalog.Cost(ItemId.BrunoRelic));
            Assert.IsFalse(ItemCatalog.IsSellable(ItemId.BrunoRelic));
            Assert.IsFalse(ItemCatalog.IsDroppable(ItemId.BrunoRelic));
            Assert.IsFalse(ItemCatalog.IsShareable(ItemId.BrunoRelic));

            var sim = new Simulation();
            sim.Rounds.Enabled = true;
            var bruno = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Bruno);

            Assert.IsTrue(sim.GiveHeroRelic(bruno));
            Assert.IsTrue(bruno.HasItem(ItemId.BrunoRelic));
            Assert.AreEqual(1, bruno.YellowTalentCurrency);
            Assert.AreEqual(1, bruno.RedTalentCurrency);
            Assert.IsFalse(sim.GiveHeroRelic(bruno), "Duplicate relic grant must be rejected");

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

            var mirrorBruno = mirror.GetUnit(bruno.Id);
            Assert.IsNotNull(mirrorBruno);
            Assert.IsTrue(mirrorBruno.HasItem(ItemId.BrunoRelic), "ItemId.BrunoRelic must round-trip cleanly in snapshots");
        }

        [Test]
        public void BrunoRelic_FullLifecycle_ShopTalentsComboRoundResetZelretchShiroAndSwap()
        {
            var sim = new Simulation();
            var bruno = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Bruno);
            var ally = sim.Spawn(0, new Vector2(120f, 0f), 2000f, 330f, Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(4000f, 0f), 4000f, 330f, Loadouts.MetalBat);
            var rin = sim.SpawnMaster(bruno, Loadouts.Rin);
            sim.StartMatch(Vector2.Zero, new Vector2(4000f, 0f), buyTime: 0f);

            int gIndex = Loadouts.Slots(Loadouts.Bruno)[7];
            var combo = BrunoCombo.Of(bruno);
            Assert.IsNotNull(combo);

            // 1. Without BrunoRelic in rounds mode: G is locked and cast is rejected (even under WTF).
            Assert.IsTrue(combo.IsLocked(sim, bruno), "G must be locked without BrunoRelic in rounds mode");
            Assert.IsFalse(sim.Apply(bruno, Order.Cast(gIndex, new Vector2(400f, 0f))));
            sim.Wtf = true;
            Assert.IsTrue(combo.IsLocked(sim, bruno), "G must stay locked without BrunoRelic even under WTF");
            Assert.IsFalse(sim.Apply(bruno, Order.Cast(gIndex, new Vector2(400f, 0f))));
            sim.Wtf = false;

            // 2. Base shop rules: blocked outside base, blocked with <10000 g, succeeds at base with 10000 g.
            bruno.Position = new Vector2(1400f, 0f);
            bruno.Gold = ItemCatalog.RelicCost + 5000;
            Assert.IsFalse(sim.BuyHeroRelic(bruno), "Relic cannot be bought outside Base Shop");

            bruno.Position = Vector2.Zero;
            bruno.Gold = ItemCatalog.RelicCost - 1;
            Assert.IsFalse(sim.BuyHeroRelic(bruno), "Relic cannot be bought with insufficient gold");

            bruno.Gold = ItemCatalog.RelicCost + 500;
            Assert.AreEqual(0, bruno.WhiteTalentCurrency);
            Assert.AreEqual(0, bruno.YellowTalentCurrency);
            Assert.AreEqual(0, bruno.RedTalentCurrency);

            Assert.IsTrue(sim.BuyHeroRelic(bruno), "Relic purchase at Base Shop must succeed");
            Assert.AreEqual(500, bruno.Gold);
            Assert.IsTrue(bruno.HasItem(ItemId.BrunoRelic));
            Assert.IsFalse(combo.IsLocked(sim, bruno), "BrunoRelic must unlock G");
            Assert.AreEqual(0, bruno.WhiteTalentCurrency);
            Assert.AreEqual(1, bruno.YellowTalentCurrency, "BrunoRelic must grant +1 Yellow talent currency");
            Assert.AreEqual(1, bruno.RedTalentCurrency, "BrunoRelic must grant +1 Red talent currency");
            Assert.IsTrue(sim.Events.Any(ev => ev.UnitId == bruno.Id
                && ev.Kind == SimEventKind.RelicAcquired && ev.AbilityIndex == (int)ItemId.BrunoRelic),
                "Buying BrunoRelic must emit RelicAcquired");

            // 3. Duplicate purchase / F10 grant / sell / discard / teammate transfer are all rejected.
            bruno.Gold = 25000;
            Assert.IsFalse(sim.BuyHeroRelic(bruno), "Cannot buy duplicate BrunoRelic");
            Assert.IsFalse(sim.GiveHeroRelic(bruno), "Cannot F10-grant duplicate BrunoRelic");
            int relicSlot = bruno.FindItemSlot(ItemId.BrunoRelic);
            Assert.GreaterOrEqual(relicSlot, 0);
            Assert.AreEqual(0, sim.GetSellRefund(bruno, relicSlot));
            Assert.IsFalse(sim.SellItem(bruno, relicSlot));
            Assert.IsFalse(sim.DiscardItem(bruno, relicSlot));
            Assert.IsFalse(sim.TransferItem(bruno, relicSlot, ally), "BrunoRelic must not be transferable to teammates");
            Assert.IsTrue(bruno.HasItem(ItemId.BrunoRelic));

            // 4. Talent currency granted by BrunoRelic unlocks Bruno Yellow + Red talents (and Red capstones remain mutually exclusive).
            Assert.IsTrue(sim.UnlockTalent(bruno, BrunoTalents.AreYouPrepared));
            Assert.IsTrue(sim.UnlockTalent(bruno, BrunoTalents.OldOpezdalMemories));
            Assert.AreEqual(0, bruno.YellowTalentCurrency);
            Assert.AreEqual(0, bruno.RedTalentCurrency);
            Assert.IsTrue(bruno.HasTalent(BrunoTalents.AreYouPrepared));
            Assert.IsTrue(bruno.HasTalent(BrunoTalents.OldOpezdalMemories));
            Assert.IsTrue(TalentCatalog.IsExcluded(Loadouts.Bruno, bruno.TalentMask, BrunoTalents.RandomBullshitGo));

            // 5. Casting G with BrunoRelic lands on enemy, spends round usage + cooldown, and blocks second cast in same round.
            enemy.Position = new Vector2(360f, 0f);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(gIndex, enemy.Position)));
            StepSeconds(sim, 0.55f);
            Assert.AreEqual(BrunoComboStage.StandRush, combo.Stage);
            Assert.IsTrue(combo.UsedThisRound, "Landing Bruno G in rounds mode must spend round usage");
            Assert.Greater(combo.CooldownRemaining, 100f);

            // Let full combo complete cleanly.
            StepSeconds(sim, 11.5f);
            Assert.AreEqual(BrunoComboStage.None, combo.Stage);
            Assert.IsTrue(combo.IsExhausted(sim, bruno), "Completed G must report IsExhausted in rounds mode");
            Assert.IsFalse(sim.Apply(bruno, Order.Cast(gIndex, enemy.Position)), "Exhausted G cannot cast again in the same round");

            // 6. Base Rin Zelretch does NOT reset G cooldown or UsedThisRound; Upgraded Rin Zelretch DOES reset both.
            int zelretchSlot = bruno.FindItemSlot(ItemId.ZelretchSword);
            Assert.GreaterOrEqual(zelretchSlot, 0);
            Assert.IsTrue(sim.Apply(bruno, Order.UseItem(zelretchSlot)));
            sim.Step();
            Assert.IsTrue(combo.UsedThisRound, "Base Rin Zelretch must not reset Bruno G UsedThisRound");
            Assert.Greater(combo.CooldownRemaining, 100f, "Base Rin Zelretch must not reset Bruno G cooldown");

            rin.MasterUpgraded = true;
            bruno.inventory[zelretchSlot].CooldownRemaining = 0f;
            bruno.ClearItemCooldowns();
            Assert.IsTrue(sim.Apply(bruno, Order.UseItem(zelretchSlot)));
            sim.Step();
            Assert.IsFalse(combo.UsedThisRound, "Upgraded Rin Zelretch must reset Bruno G UsedThisRound");
            Assert.AreEqual(0f, combo.CooldownRemaining, 1e-4f, "Upgraded Rin Zelretch must reset Bruno G cooldown");

            // 7. Re-mark UsedThisRound and transition to next round: relic & talents persist, UsedThisRound resets (CD persists across rounds by design).
            combo.UsedThisRound = true;
            combo.CooldownRemaining = 200f;
            sim.EndRound(0);
            sim.StartRound();
            Assert.GreaterOrEqual(sim.Rounds.RoundNumber, 2, "Match must advance to Round 2");
            Assert.IsTrue(bruno.HasItem(ItemId.BrunoRelic), "BrunoRelic must persist across rounds");
            Assert.IsFalse(combo.UsedThisRound, "Round transition must reset Bruno G UsedThisRound");
            Assert.AreEqual(200f, combo.CooldownRemaining, 1e-4f, "Combo cooldown persists across rounds");
            Assert.IsTrue(bruno.HasTalent(BrunoTalents.AreYouPrepared));
            Assert.IsTrue(bruno.HasTalent(BrunoTalents.OldOpezdalMemories));

            // 8. Loadout swap cleanly converts BrunoRelic <-> IkkiRelic.
            sim.SetHeroLoadout(bruno, Loadouts.Ikki);
            Assert.IsTrue(bruno.HasItem(ItemId.IkkiRelic));
            Assert.IsFalse(bruno.HasItem(ItemId.BrunoRelic));
            sim.SetHeroLoadout(bruno, Loadouts.Bruno);
            Assert.IsTrue(bruno.HasItem(ItemId.BrunoRelic));
            Assert.IsFalse(bruno.HasItem(ItemId.IkkiRelic));
        }

        [Test]
        public void BrunoRelic_MasterShiroProjection_GrantsRelicTalentsUnlocksCombo_AndRoundTripsProgress()
        {
            var sim = new Simulation();
            var bruno = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Bruno);
            var shiro = sim.SpawnMaster(bruno, Loadouts.Shiro);
            var enemy = sim.Spawn(1, new Vector2(4000f, 0f), 2000f, 330f, Loadouts.Ikki);
            sim.StartMatch(Vector2.Zero, new Vector2(4000f, 0f), buyTime: 0f);

            var proj = ShiroProjection.Of(shiro);
            Assert.IsNotNull(proj);
            int rSlot = -1;
            for (int i = 0; i < shiro.Abilities.Count; i++)
                if (shiro.Abilities[i] is MasterProvisionPassive) { rSlot = i; break; }
            Assert.GreaterOrEqual(rSlot, 0);

            // Advance to Round 6 so Shirou reaches 3 effective max seals (Stages 2 & 3 -> slot R becomes ShiroProjection).
            for (int r = 2; r <= 6; r++)
            {
                sim.EndRound(-1);
                sim.StartRound();
            }
            Assert.AreEqual(3, shiro.MasterMaxMana);
            Assert.IsTrue(proj.IsUnlocked(shiro));
            Assert.AreSame(proj, sim.ActiveForm(shiro, rSlot));

            Assert.IsTrue(proj.IsProjectableItem(bruno, ItemId.BrunoRelic), "Shirou must project BrunoRelic for Bruno");
            Assert.IsFalse(proj.IsProjectableItem(bruno, ItemId.IkkiRelic), "Shirou must not project another hero's relic for Bruno");
            Assert.IsFalse(proj.IsProjectableItem(enemy, ItemId.BrunoRelic), "Shirou must not project BrunoRelic for Ikki");
            Assert.AreEqual(proj.CostInSeals(ItemId.IkkiRelic, shiro), proj.CostInSeals(ItemId.BrunoRelic, shiro),
                "BrunoRelic seal cost must match other hero relics");

            int totalSeals = proj.CostInSeals(ItemId.BrunoRelic, shiro);
            Assert.Greater(totalSeals, 2);

            // Infuse partial progress (2 seals) and verify snapshot round-trip of projection progress for BrunoRelic (ID 37).
            int freeAtStart = proj.FreeProjections;
            int firstInfuse = System.Math.Max(2, freeAtStart);
            shiro.MasterMana = firstInfuse - freeAtStart;
            Assert.IsTrue(sim.Apply(bruno, Order.CastLine(rSlot, default, (int)ItemId.BrunoRelic).WithMaster(true)));
            StepSeconds(sim, firstInfuse + 0.3f);
            Assert.AreEqual(firstInfuse, proj.GetProgress(ItemId.BrunoRelic));

            byte[] snap;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                sim.WriteState(bw);
                snap = ms.ToArray();
            }
            var mirror = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream(snap))
            using (var br = new BinaryReader(ms))
                mirror.ReadState(br);
            var mirrorShiro = mirror.GetUnit(shiro.Id);
            Assert.AreEqual(firstInfuse, ShiroProjection.Of(mirrorShiro).GetProgress(ItemId.BrunoRelic),
                "Partial Shirou projection progress for BrunoRelic must survive snapshot round-trip");

            // Infuse remaining seals to complete projection -> grants BrunoRelic + talent currency + unlocks G.
            int yellowBefore = bruno.YellowTalentCurrency;
            int redBefore = bruno.RedTalentCurrency;
            int remaining = totalSeals - firstInfuse;
            shiro.MasterMana = remaining;
            Assert.IsTrue(sim.Apply(bruno, Order.CastLine(rSlot, default, (int)ItemId.BrunoRelic).WithMaster(true)));
            StepSeconds(sim, remaining + 0.5f);

            int slot = bruno.FindItemSlot(ItemId.BrunoRelic);
            Assert.GreaterOrEqual(slot, 0, "Completed Shirou projection must grant BrunoRelic");
            Assert.IsTrue(bruno.Inventory[slot].Projected);
            Assert.AreEqual(yellowBefore + 1, bruno.YellowTalentCurrency, "Projected BrunoRelic must grant +1 Yellow talent currency");
            Assert.AreEqual(redBefore + 1, bruno.RedTalentCurrency, "Projected BrunoRelic must grant +1 Red talent currency");
            Assert.IsFalse(BrunoCombo.Of(bruno).IsLocked(sim, bruno), "Projected BrunoRelic must unlock Bruno G");
            Assert.IsTrue(sim.Events.Any(ev => ev.UnitId == bruno.Id
                && ev.Kind == SimEventKind.RelicAcquired && ev.AbilityIndex == (int)ItemId.BrunoRelic));

            // After receiving projected relic: neither shop buy nor second projection can duplicate it or talent points.
            bruno.Gold = 25000;
            Assert.IsFalse(sim.BuyHeroRelic(bruno), "Cannot buy shop relic after receiving projected BrunoRelic");
            shiro.MasterMana = totalSeals;
            Assert.IsFalse(sim.Apply(bruno, Order.CastLine(rSlot, default, (int)ItemId.BrunoRelic).WithMaster(true)),
                "Cannot start a second Shirou projection of BrunoRelic once owned");
            Assert.AreEqual(yellowBefore + 1, bruno.YellowTalentCurrency);
            Assert.AreEqual(redBefore + 1, bruno.RedTalentCurrency);
        }
    }
}
