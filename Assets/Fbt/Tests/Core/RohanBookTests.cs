using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class RohanBookTests
    {
        Simulation sim;
        Unit rohan;
        Unit enemy;
        RohanStandController book;

        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void SetUp()
        {
            sim = new Simulation { Wtf = true };
            rohan = sim.Spawn(0, Vector2.Zero, 1950f, 325f, Loadouts.Rohan);
            enemy = sim.Spawn(1, new Vector2(700f, 0f), 2500f, 320f, Loadouts.Ikki);
            book = RohanStandController.Of(rohan);
        }

        void Step(float seconds)
        {
            for (int i = TestTime.Ticks(seconds); i > 0; i--) sim.Step();
        }

        void Inscribe(RohanBookCondition condition, RohanBookEffect effect, RohanBookPower power = RohanBookPower.Masterpiece,
            bool waitForArm = true)
        {
            book.SetBookHandForTest(
                condition, condition == RohanBookCondition.UseCounter ? RohanBookCondition.ShowBack : RohanBookCondition.UseCounter,
                condition == RohanBookCondition.UsePig ? RohanBookCondition.WatchRohan : RohanBookCondition.UsePig,
                effect, effect == RohanBookEffect.Doubles ? RohanBookEffect.Health : RohanBookEffect.Doubles,
                effect == RohanBookEffect.Circles ? RohanBookEffect.Health : RohanBookEffect.Circles,
                power, power == RohanBookPower.Draft ? RohanBookPower.Sketch : RohanBookPower.Draft,
                power == RohanBookPower.Ink ? RohanBookPower.Sketch : RohanBookPower.Ink);
            Assert.IsTrue(sim.PrepareCommandBook(rohan, 0, 0, 0));
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(rohan.abilities.IndexOf(book), enemy.Id, enemy.Position)));
            Step(book.CastTime + 0.06f);
            if (waitForArm) Step(RohanBookData.ArmGraceSeconds);
        }

        [Test]
        public void NormalCooldown_IsPerTargetAndDoesNotConsumeBlockedSlot()
        {
            sim.Wtf = false;
            var other = sim.Spawn(1, new Vector2(650f, 0f), 2500f, 320f, Loadouts.Ikki);
            book.SetBookHandForTest(
                RohanBookCondition.UsePig, RohanBookCondition.UseCounter, RohanBookCondition.FleeFromRohan,
                RohanBookEffect.Health, RohanBookEffect.Inventory, RohanBookEffect.Doubles,
                RohanBookPower.Ink, RohanBookPower.Draft, RohanBookPower.Sketch);
            Assert.IsTrue(sim.PrepareCommandBook(rohan, 0, 0, 0));
            Assert.IsTrue(sim.PrepareCommandBook(rohan, 1, 1, 1));
            Assert.IsTrue(sim.SelectCommandBookSlot(rohan, 1));
            int index = rohan.abilities.IndexOf(book);
            var first = Order.CastOn(index, enemy.Id, enemy.Position);
            Assert.IsTrue(sim.Apply(rohan, first));
            Step(book.CastTime + book.Cooldown + 0.05f);
            Assert.AreEqual(RohanBookCondition.UseCounter, RohanWrittenRuleModifier.Of(enemy, rohan).Condition);
            Assert.IsTrue(book.IsReady);
            Assert.Greater(book.TargetCooldownRemaining(enemy.Id), 0f);
            Assert.IsFalse(sim.Apply(rohan, first));
            Assert.AreEqual(2, book.ReadyRuleCount);
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(index, other.Id, other.Position)));
            Step(book.CastTime + 0.05f);
            Assert.AreEqual(RohanBookCondition.FleeFromRohan, RohanWrittenRuleModifier.Of(other, rohan).Condition);
            Assert.IsNotNull(RohanWrittenRuleModifier.Of(enemy, rohan));
            Step(book.TargetCooldownRemaining(enemy.Id) + 0.05f);
            Assert.IsTrue(sim.Apply(rohan, first));
            Step(book.CastTime + 0.05f);
            Assert.AreEqual(RohanBookCondition.UsePig, RohanWrittenRuleModifier.Of(enemy, rohan).Condition);
            Assert.IsNotNull(RohanWrittenRuleModifier.Of(other, rohan));
        }

        [Test]
        public void Hand_OffersTeamWordsOnlyWithTwoOpposingHeroes()
        {
            sim.SpawnMaster(enemy, Loadouts.Rin);
            sim.Spawn(rohan.Team, Vector2.UnitY * 300f, 2500f, 320f, Loadouts.Ikki);
            bool dealtAlly = false;
            bool dealtFire = false;
            bool dealtCircles = false;
            for (int opponents = 1; opponents <= 2; opponents++)
            {
                if (opponents == 2) sim.Spawn(enemy.Team, Vector2.UnitX * 500f, 2500f, 320f, Loadouts.Ikki);
                for (int draw = 0; draw < 32; draw++)
                {
                    book.OnRoundReset(sim, rohan);
                    Assert.IsTrue(book.TryGetCommandBookState(sim, rohan, out var state));
                    CollectionAssert.AllItemsAreUnique(new[] { state.Cond0, state.Cond1, state.Cond2 });
                    CollectionAssert.AllItemsAreUnique(new[] { state.Eff0, state.Eff1, state.Eff2 });
                    for (int i = 0; i < RohanBookData.HandSize; i++)
                    {
                        dealtAlly |= (RohanBookCondition)state.GetCondId(i) == RohanBookCondition.ApproachAlly;
                        dealtFire |= (RohanBookEffect)state.GetEffId(i) == RohanBookEffect.FriendlyFire;
                        dealtCircles |= (RohanBookEffect)state.GetEffId(i) == RohanBookEffect.Circles;
                    }
                    sim.Step();
                }
                Assert.AreEqual(opponents == 2, dealtAlly);
                Assert.AreEqual(opponents == 2, dealtFire);
                Assert.AreEqual(opponents == 2, dealtCircles);
            }
        }

        [Test]
        public void CounterRule_IgnoresOrdinaryCasts_AndTriggeredEffectCannotBePurged()
        {
            enemy = sim.Spawn(1, Vector2.UnitY * 700f, 2400f, 330f, Loadouts.Ricardo);
            Inscribe(RohanBookCondition.UseCounter, RohanBookEffect.Cooldowns);
            sim.NotifyCastObservers(enemy, enemy.Abilities[0]);
            Assert.IsNotNull(RohanWrittenRuleModifier.Of(enemy, rohan));
            var counter = RicardoF.Of(enemy);
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(enemy.abilities.IndexOf(counter), enemy.Position)));
            Assert.IsNull(RohanWrittenRuleModifier.Of(enemy, rohan));
            Assert.IsNotNull(Perception.Find(enemy, PerceptionEffect.Cooldowns));
            sim.Dispel(enemy, strong: true, buffs: false, debuffs: true);
            Assert.IsNotNull(Perception.Find(enemy, PerceptionEffect.Cooldowns), "Triggered page effects must be undispellable.");
        }

        [TestCase(ItemId.TohsakaTokiomi)]
        [TestCase(ItemId.Kawarimi)]
        [TestCase(ItemId.Bat)]
        public void CounterRule_AcceptsShopCounters(ItemId item)
        {
            Inscribe(RohanBookCondition.UseCounter, RohanBookEffect.Sounds);
            Assert.IsTrue(sim.TryAddItem(enemy, item));
            Assert.IsTrue(sim.Apply(enemy, Order.UseItem(0, enemy.Position)));
            Step(0.1f);
            Assert.Less(enemy.Health, enemy.MaxHealth);
            Assert.IsFalse(ReactionCharmModifier.Of(enemy).Triggered, "The violation cannot trigger its own cleanse.");
            Assert.IsNull(RohanWrittenRuleModifier.Of(enemy, rohan));
            Assert.IsNotNull(Perception.Find(enemy, PerceptionEffect.Sounds));
        }

        [TestCase(ItemId.PigBrick)]
        [TestCase(ItemId.PigBrickPoint)]
        [TestCase(ItemId.FatePig)]
        [TestCase(ItemId.MegaPigShroom)]
        public void PigRule_DoesNotRememberItemsUsedDuringGrace(ItemId item)
        {
            Inscribe(RohanBookCondition.UsePig, RohanBookEffect.Health, waitForArm: false);
            Step(1.3f);
            sim.NotifyItemUsed(enemy, item);
            Step(0.3f);
            Assert.IsNotNull(RohanWrittenRuleModifier.Of(enemy, rohan));
            Assert.AreEqual(enemy.MaxHealth, enemy.Health);
            sim.NotifyItemUsed(enemy, ItemId.Bat);
            Assert.IsNotNull(RohanWrittenRuleModifier.Of(enemy, rohan));
            sim.NotifyItemUsed(enemy, item);
            Assert.IsNull(RohanWrittenRuleModifier.Of(enemy, rohan));
            Assert.IsNotNull(Perception.Find(enemy, PerceptionEffect.Health));
        }

        [Test]
        public void ShowBack_RequiresAContinuousSecondAfterGrace_AndChecksOtherEnemies()
        {
            Simulation.Face(enemy, Vector2.UnitX, instant: true);
            Inscribe(RohanBookCondition.ShowBack, RohanBookEffect.Cursors, waitForArm: false);
            Step(2.2f);
            Assert.IsNotNull(RohanWrittenRuleModifier.Of(enemy, rohan));
            Simulation.Face(enemy, Vector2.UnitY, instant: true);
            Step(0.25f);
            var observer = sim.Spawn(rohan.Team, enemy.Position - Vector2.UnitY * 300f, 2500f, 320f, Loadouts.Ikki);
            Simulation.Face(observer, Vector2.UnitY, instant: true);
            Step(0.9f);
            Assert.IsNotNull(RohanWrittenRuleModifier.Of(enemy, rohan));
            Step(0.15f);
            Assert.IsNull(RohanWrittenRuleModifier.Of(enemy, rohan));
            Assert.IsNotNull(Perception.Find(enemy, PerceptionEffect.Cursors));
            Assert.IsNull(Perception.Find(rohan, PerceptionEffect.Cursors));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Gaze_LookingAwayRestartsFullTimer_ForHeroAndStand(bool stand)
        {
            enemy.Position = Vector2.UnitX * 300f;
            Simulation.Face(enemy, -Vector2.UnitX, instant: true);
            Inscribe(RohanBookCondition.WatchRohan, RohanBookEffect.Health);
            Step(1.2f);
            Assert.IsNotNull(RohanWrittenRuleModifier.Of(enemy, rohan));
            Simulation.Face(enemy, -Vector2.UnitY, instant: true);
            if (stand)
                Assert.IsNotNull(book.SummonOrCommandStand(sim, rohan, enemy.Position + Vector2.UnitY * 300f,
                    -Vector2.UnitY, RohanStandAction.Summon, 3f, 3f));
            Step(0.25f);
            Simulation.Face(enemy, stand ? Vector2.UnitY : -Vector2.UnitX, instant: true);
            Step(1.4f);
            Assert.IsNotNull(RohanWrittenRuleModifier.Of(enemy, rohan));
            Step(0.15f);
            Assert.IsNull(RohanWrittenRuleModifier.Of(enemy, rohan));
            Assert.IsNotNull(Perception.Find(enemy, PerceptionEffect.Health));
        }

        [Test]
        public void PigUse_TriggersAfterItemUse()
        {
            enemy.Position = new Vector2(450f, 0f);
            Assert.IsTrue(sim.TryAddItem(enemy, ItemId.PigBrick));
            Inscribe(RohanBookCondition.UsePig, RohanBookEffect.Inventory);
            Assert.IsTrue(sim.Apply(enemy, Order.UseItem(0, rohan.Position, rohan.Id)));
            Step(0.25f);
            Assert.IsNull(RohanWrittenRuleModifier.Of(enemy, rohan));
            Assert.IsNotNull(Perception.Find(enemy, PerceptionEffect.Inventory));
            Assert.IsTrue(enemy.Inventory[0].IsEmpty);
            int slot = enemy.FindItemSlot(ItemId.PigBrick);
            Assert.Greater(slot, 0);
            Assert.Less(slot, ItemCatalog.MainSlotCount);
        }

        [Test]
        public void Flee_OnlyTriggersPastThreshold_AndDoesNotMoveTarget()
        {
            Inscribe(RohanBookCondition.FleeFromRohan, RohanBookEffect.Sounds);
            enemy.Position = new Vector2(800f, 0f);
            sim.Step();
            Assert.IsNotNull(RohanWrittenRuleModifier.Of(enemy, rohan));
            enemy.Position += Vector2.UnitX;
            sim.Step();
            Assert.IsNull(RohanWrittenRuleModifier.Of(enemy, rohan));
            Assert.IsNotNull(Perception.Find(enemy, PerceptionEffect.Sounds));
            Assert.IsNull(enemy.Knockback);
        }

        [Test]
        public void TriggeredEffects_CoexistAndExpireIndependently()
        {
            sim.Wtf = false;
            enemy.Position = Vector2.UnitX * 500f;
            var ally = sim.Spawn(enemy.Team, enemy.Position + Vector2.UnitY * 300f, 2500f, 320f, Loadouts.Ikki);
            Simulation.Face(enemy, -Vector2.UnitX, instant: true);
            book.SetBookHandForTest(
                RohanBookCondition.FleeFromRohan, RohanBookCondition.ApproachAlly, RohanBookCondition.WatchRohan,
                RohanBookEffect.Health, RohanBookEffect.Cursors, RohanBookEffect.FriendlyFire,
                RohanBookPower.Sketch, RohanBookPower.Draft, RohanBookPower.Masterpiece);
            Assert.IsTrue(sim.PrepareCommandBook(rohan, 0, 0, 0));
            Assert.IsTrue(sim.PrepareCommandBook(rohan, 1, 1, 1));
            int index = rohan.abilities.IndexOf(book);
            float rip = enemy.MaxHealth * 0.10f * (1f - enemy.MagicResistance);
            for (int i = 0; i < 3; i++)
            {
                book.ClearTargetCooldowns();
                Step(0.05f);
                Assert.IsTrue(sim.Apply(rohan, Order.CastOn(index, enemy.Id, enemy.Position)));
                if (i == 0)
                {
                    // Arm inside 700, then step beyond 800 after grace.
                    Step(book.CastTime + RohanBookData.ArmGraceSeconds);
                    enemy.Position = Vector2.UnitX * 850f;
                    Step(0.1f);
                    enemy.Position = Vector2.UnitX * 500f;
                }
                else
                {
                    Step(book.CastTime + RohanBookData.ArmGraceSeconds + (i == 2 ? 1.6f : 0.1f));
                }
                Assert.IsNull(RohanWrittenRuleModifier.Of(enemy, rohan));
                Assert.AreEqual(enemy.MaxHealth - (i + 1) * rip, enemy.Health, 0.01f);
                Assert.AreEqual(index, enemy.LastDamageAbilityCode);
            }
            Assert.AreEqual(ally.MaxHealth, ally.Health);
            Assert.IsNull(enemy.FindModifier<RohanRippedPageModifier>());
            Assert.IsFalse(enemy.IsStunned);
            Assert.IsNull(enemy.Knockback);
            Assert.IsNotNull(Perception.Find(enemy, PerceptionEffect.Health));
            Assert.IsNotNull(Perception.Find(enemy, PerceptionEffect.Cursors));
            Assert.IsTrue(enemy.HitsAllies());
            Step(enemy.FindModifier<RohanHealthModifier>().Remaining + 0.1f);
            Assert.IsNull(Perception.Find(enemy, PerceptionEffect.Health));
            Assert.IsNotNull(Perception.Find(enemy, PerceptionEffect.Cursors));
            Assert.IsTrue(enemy.HitsAllies());
            sim.Dispel(enemy, strong: true, buffs: false, debuffs: true);
            Assert.IsNotNull(enemy.FindModifier<RohanCommandDebuffModifier>());
            Assert.IsTrue(enemy.HitsAllies());
        }

        [TestCase(0)]
        [TestCase(2)]
        public void DashTrigger_DoesNotInterrupt(int level)
        {
            Inscribe(RohanBookCondition.FleeFromRohan, RohanBookEffect.Sounds);
            enemy.Position = Vector2.UnitX * 850f;
            sim.StartDash(enemy, null, Vector2.Zero, 500f, new DashParams { Level = level, Duration = 1f });
            sim.Step();
            Assert.IsNull(RohanWrittenRuleModifier.Of(enemy, rohan));
            Assert.IsNotNull(Perception.Find(enemy, PerceptionEffect.Sounds));
            Assert.IsNotNull(enemy.Dash);
            Assert.IsFalse(enemy.IsRooted);
        }

        [TestCase(RohanBookEffect.Cursors, PerceptionEffect.Cursors, RohanBookPower.Sketch)]
        [TestCase(RohanBookEffect.Health, PerceptionEffect.Health, RohanBookPower.Draft)]
        [TestCase(RohanBookEffect.FriendlyFire, PerceptionEffect.FriendlyFire, RohanBookPower.Ink)]
        [TestCase(RohanBookEffect.Inventory, PerceptionEffect.Inventory, RohanBookPower.Masterpiece)]
        [TestCase(RohanBookEffect.Doubles, PerceptionEffect.Doubles, RohanBookPower.Sketch)]
        [TestCase(RohanBookEffect.Cooldowns, PerceptionEffect.Cooldowns, RohanBookPower.Draft)]
        [TestCase(RohanBookEffect.Circles, PerceptionEffect.Circles, RohanBookPower.Ink)]
        [TestCase(RohanBookEffect.Sounds, PerceptionEffect.Sounds, RohanBookPower.Masterpiece)]
        public void ApproachAlly_OnlyAffectsInscribedHeroForFifteenSeconds(
            RohanBookEffect effect, PerceptionEffect expected, RohanBookPower power)
        {
            const float duration = RohanBookData.FixedDuration;
            var ally = sim.Spawn(enemy.Team, new Vector2(200f, 0f), 2500f, 320f, Loadouts.Ikki);
            Inscribe(RohanBookCondition.ApproachAlly, effect, power);
            sim.Step();
            Assert.IsNotNull(RohanWrittenRuleModifier.Of(enemy, rohan));
            enemy.Position -= Vector2.UnitX;
            sim.Step();
            Assert.IsNull(RohanWrittenRuleModifier.Of(enemy, rohan));
            Assert.IsNull(enemy.Knockback);
            Assert.IsFalse(enemy.IsRooted);
            Assert.IsNull(Perception.Find(ally, expected));
            Assert.IsNull(Perception.Find(rohan, expected));
            var active = enemy.FindModifier<RohanCommandDebuffModifier>();
            Assert.IsNotNull(active);
            Assert.AreEqual(expected, active.Effect);
            Assert.AreEqual(duration, active.TotalDuration);
            Assert.AreEqual(duration, book.GetPowerDuration((byte)power));
            Step(duration - 0.1f);
            Assert.IsNotNull(Perception.Find(enemy, expected));
            Step(0.2f);
            Assert.IsNull(Perception.Find(enemy, expected));
        }

        [TestCase("expiry")]
        [TestCase("loadout")]
        [TestCase("death")]
        public void ShuffledInventory_RestoresOrderWithoutRefundingUsedCharges(string end)
        {
            var items = new[] { ItemId.PigBrick, ItemId.VanishStep, ItemId.DustOfAppearance,
                ItemId.GuardCharm, ItemId.WardObserver, ItemId.TeterivBeer };
            foreach (var item in items) Assert.IsTrue(sim.TryAddItem(enemy, item));
            Assert.IsTrue(sim.TryAddItem(enemy, ItemId.FatePig, preferMain: false));
            var before = enemy.Inventory.ToArray();
            sim.Spawn(enemy.Team, enemy.Position + Vector2.UnitY * 300f, 2500f, 320f, Loadouts.Ikki);
            enemy.Position = new Vector2(450f, 0f);
            Inscribe(RohanBookCondition.ApproachAlly, RohanBookEffect.Inventory, RohanBookPower.Sketch);
            for (int i = 0; i < items.Length; i++)
                Assert.AreNotEqual(before[i].Id, enemy.Inventory[i].Id);
            for (int i = items.Length; i < before.Length; i++)
                Assert.AreEqual(before[i], enemy.Inventory[i]);

            // Manual swaps on main slots are blocked while scrambled, and dispel cannot remove the effect.
            Assert.IsFalse(sim.SwapItemSlots(enemy, 0, 1));
            sim.Dispel(enemy, strong: true, buffs: false, debuffs: true);
            Assert.IsNotNull(enemy.FindModifier<RohanInventoryModifier>());

            // A second inscription must not apply a second permutation with only one undo.
            var shuffled = enemy.Inventory.ToArray();
            Inscribe(RohanBookCondition.ApproachAlly, RohanBookEffect.Inventory, RohanBookPower.Sketch);
            CollectionAssert.AreEqual(shuffled, enemy.Inventory.ToArray());
            int slot = enemy.FindItemSlot(ItemId.PigBrick);
            Assert.IsTrue(sim.Apply(enemy, Order.UseItem(slot, rohan.Position, rohan.Id)));
            Step(0.25f);
            Assert.AreEqual(before[0].Charges - 1, enemy.Inventory[slot].Charges);
            if (end == "expiry") Step(15f);
            else if (end == "loadout") sim.SetHeroLoadout(enemy, Loadouts.Ikki);
            else sim.ApplyDamage(rohan, enemy, enemy.MaxHealth * 2f);

            Assert.IsNull(enemy.FindModifier<RohanInventoryModifier>());
            before[0].Charges--;
            CollectionAssert.AreEqual(before, enemy.Inventory.ToArray());
        }

        [Test]
        public void DelayedClient_SeesOwnShuffledSlotsAndReplicatedEffectSeed()
        {
            var link = new SyncTests.Link(TestTime.Ticks(0.05), loadout: Loadouts.Rohan,
                remoteAt: Vector2.UnitY * 400f);
            var owner = link.ServerRemote;
            var victim = link.ServerUnit;
            var d = RohanStandController.Of(owner);
            Assert.IsTrue(link.Server.TryAddItem(victim, ItemId.PigBrick));
            d.SetBookHandForTest(
                RohanBookCondition.FleeFromRohan, RohanBookCondition.UseCounter, RohanBookCondition.UsePig,
                RohanBookEffect.Inventory, RohanBookEffect.Cooldowns, RohanBookEffect.Health,
                RohanBookPower.Sketch, RohanBookPower.Draft, RohanBookPower.Ink);

            Assert.IsTrue(link.Server.PrepareCommandBook(owner, 0, 0, 0));
            Assert.IsTrue(link.Server.Apply(owner, Order.CastOn(owner.abilities.IndexOf(d), victim.Id, victim.Position)));
            link.Idle(TestTime.Ticks(d.CastTime + RohanBookData.ArmGraceSeconds + 0.1f));
            victim.Position = owner.Position + Vector2.UnitY * 850f;
            link.Idle(TestTime.Ticks(0.4f));
            var active = Perception.Find(victim, PerceptionEffect.Inventory);
            Assert.IsNotNull(active);
            Assert.AreEqual(active.Seed, Perception.Find(link.Client.OwnUnit, PerceptionEffect.Inventory)?.Seed);
            Assert.IsNull(Perception.Find(link.ClientRemote, PerceptionEffect.Inventory));
            Assert.Greater(victim.FindItemSlot(ItemId.PigBrick), 0);
            CollectionAssert.AreEqual(victim.Inventory.ToArray(), link.Client.OwnUnit.Inventory.ToArray());
            link.Server.Dispel(victim, strong: true, buffs: false, debuffs: true);
            link.Idle(TestTime.Ticks(0.2f));
            Assert.IsNotNull(Perception.Find(link.Client.OwnUnit, PerceptionEffect.Inventory), "Inventory effect must be undispellable.");
            link.Idle(TestTime.Ticks(15.2f));
            Assert.IsNull(Perception.Find(link.Client.OwnUnit, PerceptionEffect.Inventory));
            Assert.AreEqual(ItemId.PigBrick, link.Client.OwnUnit.Inventory[0].Id);
        }

        [Test]
        public void FriendlyFire_OnlyAffectsCastersSkills_NotBasicAttacksItemsOrProtection()
        {
            var ally = sim.Spawn(enemy.Team, enemy.Position + Vector2.UnitX * 150f, 2500f, 320f, Loadouts.Ikki);
            var guarded = sim.Spawn(enemy.Team, ally.Position + Vector2.UnitY * 55f, 2500f, 320f, Loadouts.Ikki);
            Assert.IsFalse(sim.CanHitEnemy(enemy, ally));
            Inscribe(RohanBookCondition.ApproachAlly, RohanBookEffect.FriendlyFire);
            sim.ApplyModifier<ProtectionModifier>(guarded, guarded, 3f);
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(0, ally.Position)));
            Step(1f);
            Assert.Less(ally.Health, ally.MaxHealth);
            Assert.AreEqual(guarded.MaxHealth, guarded.Health);
            Assert.IsTrue(sim.CanHitEnemy(enemy, ally));
            Assert.IsTrue(sim.CanHitEnemy(enemy, rohan));
            Assert.IsFalse(sim.CanHitEnemy(ally, enemy));
            Assert.IsFalse(sim.CanHitEnemy(enemy, enemy));
            Assert.IsFalse(sim.IsValidAttackTarget(enemy, ally));
            Assert.IsTrue(sim.TryAddItem(enemy, ItemId.PigBrick));
            Assert.IsFalse(sim.UseItem(enemy, 0, ally.Position, ally.Id));
            sim.Dispel(enemy, strong: true, buffs: false, debuffs: true);
            Assert.IsTrue(sim.CanHitEnemy(enemy, ally), "FriendlyFire must be undispellable.");
            Step(15.2f);
            Assert.IsFalse(sim.CanHitEnemy(enemy, ally));
        }

        [Test]
        public void FriendlyFire_DashStopsOnAllyInItsPath()
        {
            var ally = sim.Spawn(enemy.Team, enemy.Position + Vector2.UnitX * 325f, 2500f, 320f, Loadouts.Ikki);
            Inscribe(RohanBookCondition.ApproachAlly, RohanBookEffect.FriendlyFire);
            float contact = ally.Position.X;
            Simulation.Face(enemy, Vector2.UnitX, instant: true);
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(1, ally.Position)));
            Step(IkkiW.StanceTime + 0.6f);
            Assert.Less(ally.Health, ally.MaxHealth);
            Assert.Less(enemy.Position.X, contact);
        }

        [Test]
        public void FriendlyFire_ProjectileHitsAllyButSkipsOwnSharedHealthStand()
        {
            enemy = sim.Spawn(1, new Vector2(0f, 500f), 1950f, 325f, Loadouts.Rohan);
            Inscribe(RohanBookCondition.FleeFromRohan, RohanBookEffect.FriendlyFire);
            enemy.Position = new Vector2(0f, 850f);
            Step(0.1f);
            var ally = sim.Spawn(enemy.Team, enemy.Position + Vector2.UnitX * 525f, 2500f, 320f, Loadouts.Ikki);
            float hpAfterRip = enemy.Health;
            var stand = RohanStandController.Of(enemy).SummonOrCommandStand(sim, enemy,
                enemy.Position + Vector2.UnitX * 150f, Vector2.UnitX, RohanStandAction.Summon, 1f, 1f);
            Assert.IsNotNull(stand);
            var sheet = RohanQ.Of(enemy);
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(enemy.abilities.IndexOf(sheet), ally.Position)));
            Assert.IsFalse(sim.CanHitEnemy(enemy, stand));
            Assert.IsFalse(sim.CanHitEnemy(stand, enemy));
            Step(sheet.CastTime + sheet.Range / sheet.Speed + 0.1f);
            Assert.Less(ally.Health, ally.MaxHealth);
            Assert.IsNotNull(RohanPaperMarkModifier.Of(ally, enemy));
            Assert.AreEqual(hpAfterRip, enemy.Health);
        }

        [Test]
        public void FriendlyFire_ComboPushesAllyWithoutInterruptingCaster()
        {
            var ally = sim.Spawn(enemy.Team, enemy.Position + Vector2.UnitX * 150f, 2500f, 320f, Loadouts.Ikki);
            Inscribe(RohanBookCondition.ApproachAlly, RohanBookEffect.FriendlyFire);
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(4, enemy.Position)));
            Step(IkkiF.StanceTime + 0.05f);
            var combo = IkkiCombo.Of(enemy);
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(enemy.abilities.IndexOf(combo), enemy.Position)));
            Assert.AreSame(combo, enemy.Casting);
            Assert.IsTrue(enemy.IsComboAnchored);
            Assert.IsNotNull(ally.Knockback);
            Assert.IsNull(enemy.Knockback);
        }

        [Test]
        public void RuleSlot_RecordedAcrossCycleAndSnapshot()
        {
            var other = sim.Spawn(1, new Vector2(650f, 0f), 2500f, 320f, Loadouts.Ikki);
            book.SetBookHandForTest(
                RohanBookCondition.UsePig, RohanBookCondition.UseCounter, RohanBookCondition.FleeFromRohan,
                RohanBookEffect.Health, RohanBookEffect.Inventory, RohanBookEffect.Doubles,
                RohanBookPower.Ink, RohanBookPower.Draft, RohanBookPower.Sketch);
            Assert.IsTrue(sim.PrepareCommandBook(rohan, 0, 0, 0));
            Assert.IsTrue(sim.PrepareCommandBook(rohan, 1, 1, 1));
            Assert.AreEqual(0, book.ActiveRuleSlotIndex);

            // Cycle I -> II -> III -> I (same call as Alt+D)
            Assert.IsTrue(sim.SelectCommandBookSlot(rohan, -1));
            Assert.AreEqual(1, book.ActiveRuleSlotIndex);
            Assert.IsTrue(sim.SelectCommandBookSlot(rohan, -1));
            Assert.AreEqual(2, book.ActiveRuleSlotIndex);
            Assert.IsTrue(sim.SelectCommandBookSlot(rohan, -1));
            Assert.AreEqual(0, book.ActiveRuleSlotIndex);

            // Cycle to slot II and inscribe onto enemy
            Assert.IsTrue(sim.SelectCommandBookSlot(rohan, -1));
            Assert.AreEqual(1, book.ActiveRuleSlotIndex);
            int dIndex = rohan.abilities.IndexOf(book);
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(dIndex, enemy.Id, enemy.Position)));
            Step(book.CastTime + 0.05f);

            var modEnemy = RohanWrittenRuleModifier.Of(enemy, rohan);
            Assert.IsNotNull(modEnemy);
            Assert.AreEqual(2, modEnemy.RuleSlot);
            Assert.AreEqual(1, book.GetInscribedRuleSlot(rohan, enemy));
            Assert.AreEqual(2, book.ActiveRuleSlotIndex); // auto-advanced to slot III

            // Inscribe slot III onto other enemy
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(dIndex, other.Id, other.Position)));
            Step(book.CastTime + 0.05f);
            Assert.AreEqual(3, RohanWrittenRuleModifier.Of(other, rohan).RuleSlot);
            Assert.AreEqual(2, book.GetInscribedRuleSlot(rohan, other));

            // Snapshot round-trip preserves RuleSlot and cross-simulation owner lookup works by unit id
            var mirror = new Simulation(isAuthority: false);
            using (var ms = new System.IO.MemoryStream())
            {
                using (var w = new System.IO.BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                    sim.WriteState(w);
                ms.Position = 0;
                using (var r = new System.IO.BinaryReader(ms))
                    mirror.ReadState(r);
            }
            var mirrorEnemy = mirror.GetUnit(enemy.Id);
            var mirrorOther = mirror.GetUnit(other.Id);
            Assert.AreEqual(2, RohanWrittenRuleModifier.Of(mirrorEnemy).RuleSlot);
            Assert.AreEqual(3, RohanWrittenRuleModifier.Of(mirrorOther).RuleSlot);
            Assert.AreEqual(1, book.GetInscribedRuleSlot(rohan, mirrorEnemy));
            Assert.AreEqual(2, book.GetInscribedRuleSlot(rohan, mirrorOther));
            Assert.IsTrue(((ICommandBookAbility)book).TryGetInscribedRule(rohan, mirrorEnemy, out int s1, out byte c1, out byte e1));
            Assert.AreEqual(1, s1);
            Assert.AreEqual((byte)RohanWrittenRuleModifier.Of(mirrorEnemy).Condition, c1);
            Assert.AreEqual((byte)RohanWrittenRuleModifier.Of(mirrorEnemy).Effect, e1);
            Assert.IsTrue(((ICommandBookAbility)book).TryGetInscribedRule(rohan, mirrorOther, out int s2, out byte c2, out byte e2));
            Assert.AreEqual(2, s2);
            Assert.AreEqual((byte)RohanWrittenRuleModifier.Of(mirrorOther).Condition, c2);
            Assert.AreEqual((byte)RohanWrittenRuleModifier.Of(mirrorOther).Effect, e2);
        }

        [Test]
        public void PageTrigger_DoesNotProcEnemyCounterStanceOrReactionCharm()
        {
            enemy = sim.Spawn(1, new Vector2(500f, 0f), 2500f, 320f, Loadouts.Ricardo);
            Assert.IsTrue(sim.TryAddItem(enemy, ItemId.TohsakaTokiomi));
            Inscribe(RohanBookCondition.FleeFromRohan, RohanBookEffect.Cursors);

            // Arm ReactionCharm + Ricardo F counter stance, then violate FleeFromRohan.
            Assert.IsTrue(sim.Apply(enemy, Order.UseItem(0, enemy.Position)));
            var ricardoF = RicardoF.Of(enemy);
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(enemy.abilities.IndexOf(ricardoF), enemy.Position)));
            Step(0.05f);
            Assert.IsNotNull(ReactionCharmModifier.Of(enemy));
            Assert.IsTrue(ricardoF.Guarding);

            enemy.Position = new Vector2(850f, 0f);
            Step(0.1f);
            Assert.IsNull(RohanWrittenRuleModifier.Of(enemy, rohan));
            Assert.IsNotNull(Perception.Find(enemy, PerceptionEffect.Cursors), "Debuff must remain active.");
            Assert.IsFalse(ReactionCharmModifier.Of(enemy).Triggered, "Page damage must not trigger ReactionCharm.");
            Assert.IsTrue(ricardoF.Guarding, "Page damage must not proc Ricardo F counter.");
            Assert.AreEqual(Vector2.Zero, rohan.Position);
            Assert.Less(enemy.Health, enemy.MaxHealth);
        }

        [Test]
        public void FleeRule_RequiresEnteringArmRadiusBeforeLeaving()
        {
            enemy.Position = new Vector2(900f, 0f);
            Inscribe(RohanBookCondition.FleeFromRohan, RohanBookEffect.Health);
            Step(0.2f);
            Assert.IsNotNull(RohanWrittenRuleModifier.Of(enemy, rohan), "Must not trigger when inscribed beyond FleeArmDistance.");
            Assert.IsFalse(RohanWrittenRuleModifier.Of(enemy, rohan).FleeArmed);

            // Stepping to 750 (still > 700) does not arm it.
            enemy.Position = new Vector2(750f, 0f);
            Step(0.1f);
            enemy.Position = new Vector2(900f, 0f);
            Step(0.1f);
            Assert.IsNotNull(RohanWrittenRuleModifier.Of(enemy, rohan));

            // Stepping inside 700 arms it; leaving > 800 triggers it.
            enemy.Position = new Vector2(690f, 0f);
            Step(0.05f);
            Assert.IsTrue(RohanWrittenRuleModifier.Of(enemy, rohan).FleeArmed);
            enemy.Position = new Vector2(810f, 0f);
            Step(0.05f);
            Assert.IsNull(RohanWrittenRuleModifier.Of(enemy, rohan));
            Assert.IsNotNull(Perception.Find(enemy, PerceptionEffect.Health));
        }

        [Test]
        public void Rules_DisableOnRohanDeath_PauseWhileStunned_AndRespectFacingMaxDistance()
        {
            // 1. Gaze/ShowBack ignore targets beyond 600 u (from both Rohan and Stand).
            enemy.Position = new Vector2(650f, 0f);
            Simulation.Face(enemy, -Vector2.UnitX, instant: true);
            Inscribe(RohanBookCondition.WatchRohan, RohanBookEffect.Doubles);
            enemy.Position = new Vector2(1200f, 0f);
            Step(2.0f);
            Assert.IsNotNull(RohanWrittenRuleModifier.Of(enemy, rohan), "Gaze beyond 600 must not trigger.");

            // 2. Within 600 u, stun pauses facing accumulation.
            enemy.Position = new Vector2(400f, 0f);
            Step(1.0f);
            Assert.IsNotNull(RohanWrittenRuleModifier.Of(enemy, rohan));
            sim.ApplyModifier<StunModifier>(enemy, rohan, 1.0f);
            Step(0.8f);
            Assert.IsNotNull(RohanWrittenRuleModifier.Of(enemy, rohan), "Gaze must pause while stunned.");

            // 3. Rules are removed when Rohan dies.
            sim.ApplyDamage(enemy, rohan, rohan.MaxHealth * 2f);
            Step(0.05f);
            Assert.IsNull(RohanWrittenRuleModifier.Of(enemy, rohan), "Rules must disable on Rohan death.");
        }

        [Test]
        public void UseCounter_TriggersOnDefensiveSkillsAndGuardCharm_AndFriendlyFireExemptsOwnMaster()
        {
            enemy = sim.Spawn(1, new Vector2(400f, 0f), 2500f, 320f, Loadouts.MetalBat);
            var ownMaster = sim.SpawnMaster(enemy, Loadouts.Rin);
            Assert.IsTrue(sim.TryAddItem(enemy, ItemId.WardObserver));
            int wardSlot = enemy.FindItemSlot(ItemId.WardObserver);
            Assert.GreaterOrEqual(wardSlot, 0);
            Assert.IsTrue(sim.Apply(enemy, Order.UseItem(wardSlot, enemy.Position)));
            Step(0.1f);
            Unit ownWard = null;
            for (int i = 0; i < sim.Units.Count; i++)
                if (sim.Units[i].Kind == UnitKind.Ward && sim.Units[i].Team == enemy.Team) { ownWard = sim.Units[i]; break; }
            Assert.IsNotNull(ownWard);

            Inscribe(RohanBookCondition.UseCounter, RohanBookEffect.FriendlyFire);
            var spin = MetalBatF.Of(enemy);
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(enemy.abilities.IndexOf(spin), enemy.Position)));
            Assert.IsNull(RohanWrittenRuleModifier.Of(enemy, rohan));
            Assert.IsTrue(enemy.HitsAllies());

            // FriendlyFire must not mark own Master or own team's Ward as skill opponents.
            Assert.IsFalse(enemy.IsSkillOpponent(ownMaster), "Own Master must be exempt from FriendlyFire.");
            Assert.IsFalse(enemy.IsSkillOpponent(ownWard), "Own team's Ward must be exempt from FriendlyFire.");

            // GuardCharm also triggers UseCounter.
            var enemy2 = sim.Spawn(1, new Vector2(450f, 0f), 2500f, 320f, Loadouts.Ikki);
            enemy = enemy2;
            Assert.IsTrue(sim.TryAddItem(enemy2, ItemId.GuardCharm));
            Inscribe(RohanBookCondition.UseCounter, RohanBookEffect.Health);
            Assert.IsTrue(sim.Apply(enemy2, Order.UseItem(0, enemy2.Position)));
            Assert.IsNull(RohanWrittenRuleModifier.Of(enemy2, rohan));
            Assert.IsNotNull(Perception.Find(enemy2, PerceptionEffect.Health));
        }

        [Test]
        public void FleeFromRohan_DoesNotTriggerFromRohanOwnThrowOrKnockback()
        {
            enemy.Position = new Vector2(400f, 0f);
            Inscribe(RohanBookCondition.FleeFromRohan, RohanBookEffect.Health);
            Assert.IsTrue(RohanWrittenRuleModifier.Of(enemy, rohan).FleeArmed);

            // Throw enemy past 800 u with Rohan W -> must disarm rather than falsely trigger FleeFromRohan.
            int wSlot = Loadouts.Slots(Loadouts.Rohan)[1];
            Assert.IsTrue(sim.Apply(rohan, Order.CastUnitVector(wSlot, enemy.Id, new Vector2(900f, 0f), 0f)));
            Step(RohanW.Of(rohan).CastTime + RohanW.Of(rohan).GrabHoldDuration + 0.6f);

            Assert.Greater(enemy.Position.X, 820f);
            Assert.IsNotNull(RohanWrittenRuleModifier.Of(enemy, rohan), "Rohan's own throw must not trigger FleeFromRohan.");
            Assert.IsNull(Perception.Find(enemy, PerceptionEffect.Health));
            Assert.IsFalse(RohanWrittenRuleModifier.Of(enemy, rohan).FleeArmed, "Hostile throw past arm radius must disarm FleeFromRohan.");
        }

        [Test]
        public void ShowBack_RequiresRohanWithin1500Units()
        {
            Inscribe(RohanBookCondition.ShowBack, RohanBookEffect.Cursors);
            var observer = sim.Spawn(rohan.Team, enemy.Position - Vector2.UnitY * 300f, 2500f, 320f, Loadouts.Ikki);
            Simulation.Face(enemy, Vector2.UnitY, instant: true);
            Simulation.Face(observer, Vector2.UnitY, instant: true);

            // Move Rohan beyond 1500 u -> ShowBack must not accumulate or trigger even though enemy shows back to observer.
            rohan.Position = enemy.Position + new Vector2(-1800f, 0f);
            Step(2.0f);
            Assert.IsNotNull(RohanWrittenRuleModifier.Of(enemy, rohan),
                "ShowBack must not trigger while Rohan is further than 1500 u away.");

            // Move Rohan within 1500 u -> ShowBack triggers after 1.0 s.
            rohan.Position = enemy.Position + new Vector2(-1400f, 0f);
            Step(1.1f);
            Assert.IsNull(RohanWrittenRuleModifier.Of(enemy, rohan),
                "ShowBack must trigger once Rohan is within 1500 u.");
            Assert.IsNotNull(Perception.Find(enemy, PerceptionEffect.Cursors));
        }

        [Test]
        public void PseudoRandomHand_ReducesConsecutiveRepeats()
        {
            // Add a second opponent so all 6 conditions and 8 effects are in the pool.
            sim.Spawn(1, new Vector2(500f, 300f), 2500f, 320f, Loadouts.Ikki);

            var book = RohanStandController.Of(rohan);
            book.OnRoundReset(sim, rohan);
            Assert.IsTrue(book.TryGetCommandBookState(sim, rohan, out var prev));

            int condRepeats = 0;
            int effRepeats = 0;
            int seenCondMask = 0;
            int seenEffMask = 0;
            const int hands = 60;

            for (int h = 0; h < hands; h++)
            {
                book.OnRoundReset(sim, rohan);
                Assert.IsTrue(book.TryGetCommandBookState(sim, rohan, out var cur));

                for (int i = 0; i < 3; i++)
                {
                    byte c = cur.GetCondId(i);
                    byte e = cur.GetEffId(i);
                    seenCondMask |= 1 << c;
                    seenEffMask |= 1 << e;
                    for (int j = 0; j < 3; j++)
                    {
                        if (c == prev.GetCondId(j)) condRepeats++;
                        if (e == prev.GetEffId(j)) effRepeats++;
                    }
                }
                prev = cur;
            }

            // Uniform expectation for 3-of-6 is 1.50/hand (90 total) and 3-of-8 is 1.125/hand (67.5 total).
            // With 4x lower weight on previous-hand words, repeats must be substantially below uniform.
            Assert.Less(condRepeats, 68, $"Expected pseudo-random condition repeats well below uniform 90, got {condRepeats}.");
            Assert.Less(effRepeats, 45, $"Expected pseudo-random effect repeats well below uniform 67.5, got {effRepeats}.");
            // All 6 conditions and 8 effects must remain reachable.
            for (int c = 1; c <= RohanBookData.ConditionCount; c++)
                Assert.AreNotEqual(0, seenCondMask & (1 << c), $"Condition {c} never dealt.");
            for (int e = 1; e <= RohanBookData.EffectCount; e++)
                Assert.AreNotEqual(0, seenEffMask & (1 << e), $"Effect {e} never dealt.");
        }
    }
}
