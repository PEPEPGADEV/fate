using System.Collections.Generic;
using System.IO;
using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class CombatSystemsTests
    {
        Simulation sim;

        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void SetUp() => sim = new Simulation();

        void Run(double seconds)
        {
            for (int i = 0; i < Ticks(seconds); i++) sim.Step();
        }

        static byte[] Snapshot(Simulation world)
        {
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms)) world.WriteState(w);
            return ms.ToArray();
        }

        static Simulation MirrorOf(Simulation world)
        {
            var m = new Simulation(isAuthority: false);
            using var ms = new MemoryStream(Snapshot(world));
            using var r = new BinaryReader(ms);
            m.ReadState(r);
            return m;
        }

        // ── 1. Stop Order ────────────────────────────────────────────────────

        [Test]
        public void Stop_HaltsMovement_CancelsMeleeSwing_AndClearsBufferedOrders()
        {
            var hero = sim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(120f, 0f), 2000f, 350f, Loadouts.Ikki);

            Assert.IsTrue(sim.Apply(hero, Order.Move(new Vector2(800f, 0f))));
            Run(0.1);
            Assert.IsTrue(hero.MoveTarget.HasValue);

            Assert.IsTrue(sim.Apply(hero, Order.Stop()));
            Assert.IsFalse(hero.MoveTarget.HasValue);
            var stoppedAt = hero.Position;
            Run(0.2);
            Assert.AreEqual(stoppedAt, hero.Position, "unit stays still after Stop");

            // Melee swing cancelled before landing.
            Assert.IsTrue(sim.Apply(hero, Order.AttackUnit(enemy.Id, enemy.Position)));
            Run(0.1);
            Assert.Greater(hero.AttackSwingRemaining, 0f);
            Assert.IsTrue(sim.Apply(hero, Order.Stop()));
            Assert.AreEqual(0f, hero.AttackSwingRemaining);
            Assert.AreEqual(-1, hero.AttackWardId);
            Run(0.5);
            Assert.AreEqual(2000f, enemy.Health, "cancelled melee swing deals no damage");
        }

        [Test]
        public void Stop_CancelsCancelableCast_ButKeepsBlockModeCastAndClearsBuffer()
        {
            var ikki = sim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Ikki);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, new Vector2(200f, 0f))));
            Assert.IsTrue(sim.Apply(ikki, Order.Move(new Vector2(0f, 500f))));
            Assert.AreEqual(1, ikki.BufferedOrderCount);

            Assert.IsTrue(sim.Apply(ikki, Order.Stop()));
            Assert.IsNotNull(ikki.Casting, "block-mode Ikki Q cast is not cancelled by Stop");
            Assert.AreEqual(0, ikki.BufferedOrderCount, "Stop clears buffered orders");

            // Cancelable cast (Zenitsu F) is cancelled by Stop.
            var zen = sim.Spawn(1, new Vector2(800f, 0f), 2000f, 350f, Loadouts.Zenitsu);
            sim.AddTalentCurrency(zen, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(zen, ZenitsuTalents.RicochetFlash));
            Assert.IsTrue(sim.Apply(zen, Order.Cast(4, new Vector2(900f, 0f))));
            Assert.IsInstanceOf<ZenitsuF>(zen.Casting);
            Assert.IsTrue(sim.Apply(zen, Order.Stop()));
            Assert.IsNull(zen.Casting, "cancel-mode cast cancels on Stop");
        }

        [Test]
        public void Stop_RoundTripsThroughInputPacket()
        {
            var frames = new List<InputFrame>
            {
                new InputFrame(1, Order.Stop(), 10.0),
                new InputFrame(2, Order.Stop().WithMaster(), 11.0),
            };
            var bytes = InputPacket.Write(frames);
            var decoded = new List<InputFrame>();
            Assert.IsTrue(InputPacket.TryRead(bytes, decoded));
            Assert.AreEqual(2, decoded.Count);
            Assert.AreEqual(OrderKind.Stop, decoded[0].Order.Kind);
            Assert.IsFalse(decoded[0].Order.ForMaster);
            Assert.AreEqual(OrderKind.Stop, decoded[1].Order.Kind);
            Assert.IsTrue(decoded[1].Order.ForMaster);
        }

        [Test]
        public void NoCancelOrder_RoundTripsThroughInputPacket_AndRejectsInvalidStopFlag()
        {
            var frames = new List<InputFrame>
            {
                new InputFrame(1, Order.Move(new Vector2(100f, 200f)).WithNoCancel(), 10.0),
                new InputFrame(2, Order.AttackMove(new Vector2(300f, -50f)).WithMaster().WithNoCancel(), 11.0),
                new InputFrame(3, Order.Cast(0, new Vector2(400f, 0f)).WithNoCancel(), 12.0),
                new InputFrame(4, Order.Stop().WithNoCancel(), 13.0),
            };
            Assert.IsFalse(frames[3].Order.NoCancel, "Stop never carries NoCancel");

            var bytes = InputPacket.Write(frames);
            var decoded = new List<InputFrame>();
            Assert.IsTrue(InputPacket.TryRead(bytes, decoded));
            Assert.AreEqual(4, decoded.Count);
            Assert.IsTrue(decoded[0].Order.NoCancel);
            Assert.IsFalse(decoded[0].Order.ForMaster);
            Assert.IsTrue(decoded[1].Order.NoCancel);
            Assert.IsTrue(decoded[1].Order.ForMaster);
            Assert.IsTrue(decoded[2].Order.NoCancel);
            Assert.IsFalse(decoded[3].Order.NoCancel);

            // Wire validation rejects malformed Stop + NoCancel.
            var malformed = InputPacket.Write(new List<InputFrame> { new InputFrame(5, Order.Stop(), 14.0) });
            malformed[1 + 4] |= 0x40;
            Assert.IsFalse(InputPacket.TryRead(malformed, decoded));
        }

        [Test]
        public void NoCancelOrder_DoesNotCancelLenCastZenitsuFOrBookW_WhileStopStillCancels()
        {
            // 1. Master Len cast: NoCancel Move/AttackMove/Cast buffers instead of cancelling; Stop cancels with 0 CD.
            var ikki = sim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Ikki);
            sim.SpawnMaster(ikki, Loadouts.Len);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, new Vector2(200f, 0f))));
            Assert.AreSame(ikki.Abilities[0], ikki.Casting);

            Assert.IsTrue(sim.Apply(ikki, Order.Move(new Vector2(0f, 500f)).WithNoCancel()));
            Assert.AreSame(ikki.Abilities[0], ikki.Casting, "NoCancel Move must not cancel Master Len cast");
            Assert.AreEqual(1, ikki.BufferedOrderCount);

            Assert.IsTrue(sim.Apply(ikki, Order.Cast(2, new Vector2(300f, 0f)).WithNoCancel()));
            Assert.AreSame(ikki.Abilities[0], ikki.Casting, "NoCancel Cast must not cancel Master Len cast");
            Assert.AreEqual(2, ikki.BufferedOrderCount);

            Assert.IsTrue(sim.Apply(ikki, Order.Stop()));
            Assert.IsNull(ikki.Casting, "Stop still cancels Master Len cast");
            Assert.AreEqual(0f, ikki.Abilities[0].CooldownRemaining, "Len cancel keeps 0 cooldown");

            // 2. Zenitsu F charge: NoCancel Move/AttackMove/other Cast (E = index 3) neither cancels nor buffers stale orders; Stop still cancels.
            var zen = sim.Spawn(1, new Vector2(800f, 0f), 2000f, 350f, Loadouts.Zenitsu);
            sim.AddTalentCurrency(zen, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(zen, ZenitsuTalents.RicochetFlash));
            Assert.IsTrue(sim.Apply(zen, Order.Cast(4, new Vector2(900f, 0f))));
            Assert.IsInstanceOf<ZenitsuF>(zen.Casting);

            Assert.IsFalse(sim.Apply(zen, Order.Move(new Vector2(0f, 500f)).WithNoCancel()));
            Assert.IsFalse(sim.Apply(zen, Order.AttackMove(new Vector2(0f, 500f)).WithNoCancel()));
            Assert.IsFalse(sim.Apply(zen, Order.Cast(3, new Vector2(900f, 100f)).WithNoCancel()));
            Assert.IsInstanceOf<ZenitsuF>(zen.Casting, "NoCancel orders must not cancel Zenitsu F");
            Assert.AreEqual(0, zen.BufferedOrderCount, "Accidental clicks during Zenitsu F must not queue stale orders");

            Assert.IsTrue(sim.Apply(zen, Order.Stop()));
            Assert.IsNull(zen.Casting, "Stop still cancels Zenitsu F");

            // 3. Ikki Book W dash: NoCancel Move/Cast does not cancel dash (buffers instead); Stop cancels dash.
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(5, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, new Vector2(400f, 0f))));
            Assert.IsNotNull(ikki.Dash);
            Assert.IsTrue(sim.Apply(ikki, Order.Move(new Vector2(0f, 500f)).WithNoCancel()));
            Assert.IsNotNull(ikki.Dash, "NoCancel Move must not cancel Book W dash");
            Assert.AreEqual(1, ikki.BufferedOrderCount);
            Assert.IsTrue(sim.Apply(ikki, Order.Stop()));
            Assert.IsNull(ikki.Dash, "Stop still cancels Book W dash");
        }

        // ── 2. Unified 2-Slot Order Buffer ───────────────────────────────────

        [Test]
        public void OrderBuffer_BuffersTwoNewestOrdersDuringCast_ReplaysFifo_AndRoundTripsSnapshot()
        {
            var ikki = sim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Ikki);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, new Vector2(200f, 0f))));
            Assert.IsNotNull(ikki.Casting);

            // Queue 3 orders: oldest dropped, newest 2 kept (Cast E, then Move North).
            Assert.IsTrue(sim.Apply(ikki, Order.Move(new Vector2(-500f, 0f))));
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(2, new Vector2(300f, 0f))));
            Assert.IsTrue(sim.Apply(ikki, Order.Move(new Vector2(0f, 500f))));
            Assert.AreEqual(2, ikki.BufferedOrderCount);
            Assert.AreEqual(1, sim.QueuedCountForSlot(ikki, 2));

            var mirror = MirrorOf(sim);
            var mIkki = mirror.GetUnit(ikki.Id);
            Assert.AreEqual(2, mIkki.BufferedOrderCount);
            Assert.AreEqual(1, mirror.QueuedCountForSlot(mIkki, 2));

            // Wait through Q cast + post-cast lock; E fires immediately, then Move replays next tick.
            Run(0.8);
            Assert.AreEqual(0, ikki.BufferedOrderCount);
            Assert.IsNotNull(sim.ProjectileOf(ikki, ikki.Abilities[2]), "first buffered cast (E) replayed");
            Assert.Greater(ikki.Position.Y, 10f, "second buffered order (Move North) replayed after E");
        }

        [Test]
        public void OrderBuffer_ClearsOnStun()
        {
            var ikki = sim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Ikki);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, new Vector2(200f, 0f))));
            Assert.IsTrue(sim.Apply(ikki, Order.Move(new Vector2(0f, 500f))));
            Assert.AreEqual(1, ikki.BufferedOrderCount);

            sim.ApplyModifier<StunModifier>(ikki, null, 0.5f, isDirect: true);
            Run(0.05);
            Assert.AreEqual(0, ikki.BufferedOrderCount);
        }

        // ── 3. Hull Separation & FindClearSpace ──────────────────────────────

        [Test]
        public void HullCollision_WalkingHeroDoesNotOverlapAnotherHero()
        {
            var a = sim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Ikki);
            var b = sim.Spawn(1, new Vector2(120f, 0f), 2000f, 350f, Loadouts.Ikki);

            Assert.IsTrue(sim.Apply(a, Order.Move(new Vector2(300f, 0f))));
            Run(0.6);

            float dist = Vector2.Distance(a.Position, b.Position);
            Assert.GreaterOrEqual(dist, Simulation.HullRadius * 2f - 0.5f,
                "walking hero must not penetrate stationary hero's hull");
        }

        [Test]
        public void HullCollision_HeadOnWalkingHeroSlidesAroundStationaryHero()
        {
            var a = sim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Ikki);
            var b = sim.Spawn(1, new Vector2(120f, 0f), 2000f, 350f, Loadouts.Ikki);

            var pastGoal = new Vector2(300f, 0f);
            Assert.IsTrue(sim.Apply(a, Order.Move(pastGoal)));
            for (int i = 0; i < TestTime.Ticks(2.5) && a.MoveTarget.HasValue; i++)
            {
                sim.Step();
                Assert.GreaterOrEqual(Vector2.Distance(a.Position, b.Position), Simulation.HullRadius * 2f - 0.5f);
            }
            Assert.IsNull(a.MoveTarget);
            Assert.LessOrEqual(Vector2.Distance(a.Position, pastGoal), 2f, "dead-center blocked walker must slide tangentially around stationary unit");

            // Clicking directly onto b's occupied position stops cleanly beside b without vibrating.
            var a2 = sim.Spawn(0, new Vector2(0f, 200f), 2000f, 350f, Loadouts.Ikki);
            var b2 = sim.Spawn(1, new Vector2(120f, 200f), 2000f, 350f, Loadouts.Ikki);
            Assert.IsTrue(sim.Apply(a2, Order.Move(b2.Position)));
            for (int i = 0; i < TestTime.Ticks(1.5) && a2.MoveTarget.HasValue; i++) sim.Step();
            Assert.IsNull(a2.MoveTarget);
            Assert.GreaterOrEqual(Vector2.Distance(a2.Position, b2.Position), Simulation.HullRadius * 2f - 0.5f);
        }

        [Test]
        public void FindClearSpace_SettlesTeleportAndDashEndOutOfUnitHull_ButKeepsFreeSpots()
        {
            var a = sim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Ikki);
            var b = sim.Spawn(1, new Vector2(300f, 0f), 2000f, 350f, Loadouts.Ikki);

            var free = sim.FindClearSpace(a, new Vector2(100f, 0f));
            Assert.AreEqual(new Vector2(100f, 0f), free, "unoccupied spot stays exact");

            Assert.IsTrue(MasterCore.TryTeleportHero(sim, a, b.Position));
            Assert.GreaterOrEqual(Vector2.Distance(a.Position, b.Position), Simulation.HullRadius * 2f - 0.5f,
                "teleport onto an occupied spot settles outside the other unit's hull");
        }

        [Test]
        public void PerUnitHullRadius_BillyLargerHitbox_ExtendsProjectileAndDashHitReach()
        {
            var shooter = sim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Ikki);
            var billy = sim.Spawn(1, new Vector2(300f, 70f), 2000f, 330f, Loadouts.Billy);
            var standard = sim.Spawn(1, new Vector2(300f, -70f), 2000f, 350f, Loadouts.Ikki);
            IkkiD.Of(standard).Radius = 0f;

            Assert.AreEqual(40f, billy.HullRadius, 1e-3f);
            Assert.AreEqual(Simulation.HullRadius, standard.HullRadius, 1e-3f);

            // A linear projectile of radius 40 along +X (Y=0) passes at lateral distance 70:
            // hits Billy (40 + 40 = 80 >= 70) and misses a standard hero (40 + 24 = 64 < 70).
            var hitBilly = false;
            var hitStandard = false;
            var p = sim.LaunchProjectile(shooter, null, Vector2.UnitX, 1800f, 600f, 1f,
                ProjectileParams.Linear(radius: 40f, level: 1, destroyOnHit: false));
            for (int i = 0; i < 30; i++)
            {
                sim.Step();
                if (p.HitEnemy && Vector2.Distance(billy.Position, p.Position) <= 120f) hitBilly = true;
            }
            Assert.IsTrue(p.HitEnemy, "projectile passing at y=70 must clip Billy's 40u hull");
            Assert.IsTrue(hitBilly);

            // Same test strictly against standard hero only at y=-70 -> must miss.
            var sim2 = new Simulation();
            var s2 = sim2.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Ikki);
            var std2 = sim2.Spawn(1, new Vector2(300f, -70f), 2000f, 350f, Loadouts.Ikki);
            IkkiD.Of(std2).Radius = 0f;
            var p2 = sim2.LaunchProjectile(s2, null, Vector2.UnitX, 1800f, 600f, 1f,
                ProjectileParams.Linear(radius: 40f, level: 1, destroyOnHit: false));
            for (int i = 0; i < 30; i++) sim2.Step();
            Assert.IsFalse(p2.HitEnemy || hitStandard, "same projectile at y=-70 must miss standard 24u hull");
        }

        // ── 4. TargetingPolicy (CanAffect) ───────────────────────────────────

        [Test]
        public void TargetingPolicy_EnforcesDirectOnlyAndComboProtectionAcrossDamageModifiersAndKnockback()
        {
            var ikki = sim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(150f, 0f), 2000f, 350f, Loadouts.Ikki);

            // Ikki Book W retreat dash sets IsDirectOnly.
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(5, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(1, new Vector2(800f, 0f))));
            Assert.IsTrue(enemy.IsDirectOnly);

            Assert.IsFalse(sim.CanAffect(ikki, enemy, isDirect: false));
            Assert.IsTrue(sim.CanAffect(ikki, enemy, isDirect: true));

            Assert.AreEqual(0f, sim.ApplyDamage(ikki, enemy, 100f, isDirect: false));
            Assert.IsNull(sim.ApplyModifier<StunModifier>(enemy, ikki, 1f, isDirect: false));
            sim.ApplyKnockback(enemy, ikki, Vector2.UnitX, 200f, 0.2f, isDirect: false);
            Assert.IsNull(enemy.Knockback, "non-direct knockback is blocked by IsDirectOnly");

            // Direct hit lands.
            Assert.AreEqual(100f, sim.ApplyDamage(ikki, enemy, 100f, isDirect: true), 0.01f);
            Assert.IsNotNull(sim.ApplyModifier<StunModifier>(enemy, ikki, 0.5f, isDirect: true));
        }

        // ── 5. Per-Channel Clocks (TimeChannel) ──────────────────────────────

        [Test]
        public void TimeChannels_ScaleCastCooldownAndProjectileIndependently_AndRoundTripSnapshot()
        {
            var a = sim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Ikki);
            var b = sim.Spawn(0, new Vector2(0f, 200f), 2000f, 350f, Loadouts.Ikki);

            a.SetChannelMultiplier(TimeChannel.Cast, 0.5f);
            a.SetChannelMultiplier(TimeChannel.Cooldown, 2f);
            a.SetChannelMultiplier(TimeChannel.Projectile, 0.5f);

            var mirror = MirrorOf(sim);
            var mA = mirror.GetUnit(a.Id);
            Assert.AreEqual(0.5f, mA.GetChannelMultiplier(TimeChannel.Cast), 1e-5f);
            Assert.AreEqual(2f, mA.GetChannelMultiplier(TimeChannel.Cooldown), 1e-5f);
            Assert.AreEqual(0.5f, mA.GetChannelMultiplier(TimeChannel.Projectile), 1e-5f);
            Assert.AreEqual(1f, mA.GetChannelMultiplier(TimeChannel.Dash), 1e-5f);

            // Cast channel 0.5x slows Ikki Q cast to 2x duration.
            Assert.IsTrue(sim.Apply(a, Order.Cast(0, Vector2.UnitX)));
            Assert.IsTrue(sim.Apply(b, Order.Cast(0, Vector2.UnitX)));
            Run(a.Abilities[0].CastTime + 0.05);
            Assert.IsNull(b.Casting, "normal-speed cast finished");
            Assert.IsNotNull(a.Casting, "0.5x Cast channel is still casting");

            // Cooldown channel 2x ticks cooldown twice as fast.
            a.Abilities[1].CooldownRemaining = 4f;
            b.Abilities[1].CooldownRemaining = 4f;
            Run(1.0);
            Assert.AreEqual(2f, a.Abilities[1].CooldownRemaining, 0.05f);
            Assert.AreEqual(3f, b.Abilities[1].CooldownRemaining, 0.05f);

            // Projectile channel 0.5x halves projectile travel distance.
            var pa = sim.LaunchProjectile(a, a.Abilities[2], Vector2.UnitX, 600f, 1200f, 2f);
            var pb = sim.LaunchProjectile(b, b.Abilities[2], Vector2.UnitX, 600f, 1200f, 2f);
            Run(0.5);
            Assert.AreEqual(pb.Traveled * 0.5f, pa.Traveled, 1f);

            a.ClearAllChannelMultipliers();
            Assert.AreEqual(1f, a.GetChannelMultiplier(TimeChannel.Cast));
        }

        // ── 6. Item Sell (10 s Grace + 50% Half-Price) & Discard ────────────

        [Test]
        public void Items_RefundFullPriceWithinGraceWindow_HalfPriceAfter10s_AndEnforceBaseAndSoulbound()
        {
            var s0 = Vector2.Zero;
            var s1 = new Vector2(4000f, 0f);
            var hero = sim.Spawn(0, s0, 2000f, 4000f, Loadouts.Ikki);
            sim.Spawn(1, s1, 2000f, 300f, Loadouts.Zenitsu);
            sim.StartMatch(s0, s1, buyTime: 5f);
            hero.Gold = 5000;

            int brickCost = ItemCatalog.Cost(ItemId.PigBrickPoint);
            Assert.IsTrue(sim.BuyShopItem(hero, ItemId.PigBrickPoint));
            Assert.AreEqual(5000 - brickCost, hero.Gold);
            Assert.AreEqual(brickCost, sim.GetSellRefund(hero, 0));
            Assert.AreEqual(RoundState.SellGraceDuration, hero.Inventory[0].RefundRemaining, 0.01f);
            Assert.AreEqual(ItemCatalog.PigBrickCharges, hero.Inventory[0].RefundCharges);

            // Snapshot preserves RefundRemaining and RefundCharges.
            var mirror = MirrorOf(sim);
            Assert.AreEqual(RoundState.SellGraceDuration, mirror.GetUnit(hero.Id).Inventory[0].RefundRemaining, 0.01f);
            Assert.AreEqual(ItemCatalog.PigBrickCharges, mirror.GetUnit(hero.Id).Inventory[0].RefundCharges);

            // Sell within grace -> 100% gold returned.
            Assert.IsTrue(sim.SellItem(hero, 0));
            Assert.AreEqual(5000, hero.Gold);
            Assert.IsTrue(hero.Inventory[0].IsEmpty);

            // Buy again, wait > 10 s -> grace expires, item sells on base for 50% of cost.
            Assert.IsTrue(sim.BuyShopItem(hero, ItemId.PigBrickPoint));
            Run(RoundState.SellGraceDuration + 0.5);
            Assert.AreEqual(0f, hero.Inventory[0].RefundRemaining);
            Assert.AreEqual(0, hero.Inventory[0].RefundCharges);
            Assert.AreEqual(brickCost / 2, sim.GetSellRefund(hero, 0));
            Assert.IsTrue(sim.SellItem(hero, 0));
            Assert.AreEqual(5000 - brickCost + brickCost / 2, hero.Gold);
            Assert.IsTrue(hero.Inventory[0].IsEmpty);

            // Away from base -> cannot sell main or stash items, but DiscardItem still frees main slot.
            hero.Gold = 5000;
            Assert.IsTrue(sim.BuyShopItem(hero, ItemId.GuardCharm));
            Assert.IsTrue(sim.TryAddItem(hero, ItemId.WardObserver, preferMain: false));
            hero.Position = new Vector2(2000f, 0f);
            Assert.IsFalse(sim.IsInBaseShop(hero));
            Assert.AreEqual(0, sim.GetSellRefund(hero, 0));
            Assert.IsFalse(sim.SellItem(hero, 0));
            Assert.AreEqual(0, sim.GetSellRefund(hero, ItemCatalog.MainSlotCount));
            Assert.IsFalse(sim.SellItem(hero, ItemCatalog.MainSlotCount));
            Assert.IsTrue(sim.DiscardItem(hero, 0));
            Assert.IsTrue(hero.Inventory[0].IsEmpty);
            Assert.IsFalse(sim.DiscardItem(hero, ItemCatalog.MainSlotCount), "cannot discard stash item away from base");

            // Back at base -> stash item can be sold for 50%.
            hero.Position = s0;
            int goldBeforeStashSell = hero.Gold;
            Assert.AreEqual(ItemCatalog.Cost(ItemId.WardObserver) / 2, sim.GetSellRefund(hero, ItemCatalog.MainSlotCount));
            Assert.IsTrue(sim.SellItem(hero, ItemCatalog.MainSlotCount));
            Assert.AreEqual(goldBeforeStashSell + ItemCatalog.Cost(ItemId.WardObserver) / 2, hero.Gold);
            Assert.IsTrue(hero.Inventory[ItemCatalog.MainSlotCount].IsEmpty);

            // Soulbound relic cannot be sold or discarded.
            Assert.IsTrue(sim.GiveHeroRelic(hero));
            int relicSlot = hero.FindItemSlot(ItemId.IkkiRelic);
            Assert.GreaterOrEqual(relicSlot, 0);
            Assert.AreEqual(0, sim.GetSellRefund(hero, relicSlot));
            Assert.IsFalse(sim.SellItem(hero, relicSlot));
            Assert.IsFalse(sim.DiscardItem(hero, relicSlot));
        }

        [Test]
        public void Items_StackableGraceAndHalfPrice_SingleAndWholeStack_PartialBricks_AndBlackMarket()
        {
            var s0 = Vector2.Zero;
            var s1 = new Vector2(4000f, 0f);
            var hero = sim.Spawn(0, s0, 2000f, 350f, Loadouts.Ikki);
            sim.Spawn(1, s1, 2000f, 300f, Loadouts.Zenitsu);
            sim.StartMatch(s0, s1, buyTime: 0f);
            hero.Gold = 20000;

            // 1. Stackable wards bought within 10 s grace refund 100% per grace charge (1-by-1 or whole stack).
            int wardCost = ItemCatalog.Cost(ItemId.WardObserver);
            Assert.IsTrue(sim.BuyShopItem(hero, ItemId.WardObserver));
            Assert.IsTrue(sim.BuyShopItem(hero, ItemId.WardObserver));
            Assert.AreEqual(2, hero.Inventory[0].Charges);
            Assert.AreEqual(2, hero.Inventory[0].RefundCharges);
            Assert.AreEqual(wardCost, sim.GetSellRefund(hero, 0, wholeStack: false));
            Assert.AreEqual(wardCost * 2, sim.GetSellRefund(hero, 0, wholeStack: true));

            Assert.IsTrue(sim.SellItem(hero, 0, wholeStack: false));
            Assert.AreEqual(1, hero.Inventory[0].Charges, "selling stacked ward refunds 1 charge");
            Assert.AreEqual(1, hero.Inventory[0].RefundCharges);
            Assert.AreEqual(20000 - wardCost, hero.Gold);
            Assert.IsTrue(sim.SellItem(hero, 0, wholeStack: false));
            Assert.IsTrue(hero.Inventory[0].IsEmpty);
            Assert.AreEqual(20000, hero.Gold);

            // 2. Using Guard Charm clears 100% grace immediately, dropping refund to 50%.
            int charmCost = ItemCatalog.Cost(ItemId.GuardCharm);
            Assert.IsTrue(sim.BuyShopItem(hero, ItemId.GuardCharm));
            int charmSlot = hero.FindItemSlot(ItemId.GuardCharm);
            Assert.AreEqual(charmCost, sim.GetSellRefund(hero, charmSlot));
            Assert.IsTrue(sim.Apply(hero, Order.UseItem(charmSlot)));
            Assert.AreEqual(charmCost / 2, sim.GetSellRefund(hero, charmSlot), "used item drops from 100% grace to 50%");
            Assert.IsTrue(sim.SellItem(hero, charmSlot));
            Assert.AreEqual(20000 - charmCost + charmCost / 2, hero.Gold);

            // 3. Mixed stack anti-exploit: 1 old/Black-Market ward (no grace) + 1 newly bought ward (grace)
            //    refunds exact 100% + 50% whether sold 1-by-1 or as a whole stack, and round-trips snapshots.
            Assert.IsTrue(sim.GiveBlackMarketLot(hero, ItemId.WardObserver));
            Assert.IsTrue(sim.BuyShopItem(hero, ItemId.WardObserver));
            int mixedSlot = hero.FindItemSlot(ItemId.WardObserver);
            Assert.AreEqual(2, hero.Inventory[mixedSlot].Charges);
            Assert.AreEqual(1, hero.Inventory[mixedSlot].RefundCharges);
            Assert.AreEqual(wardCost, sim.GetSellRefund(hero, mixedSlot, wholeStack: false));
            Assert.AreEqual(wardCost + wardCost / 2, sim.GetSellRefund(hero, mixedSlot, wholeStack: true));

            var mirror = MirrorOf(sim);
            Assert.AreEqual(1, mirror.GetUnit(hero.Id).Inventory[mixedSlot].RefundCharges);
            Assert.AreEqual(wardCost + wardCost / 2, mirror.GetSellRefund(mirror.GetUnit(hero.Id), mixedSlot, wholeStack: true));

            int goldBeforeMixed = hero.Gold;
            Assert.IsTrue(sim.SellItem(hero, mixedSlot, wholeStack: false));
            Assert.AreEqual(goldBeforeMixed + wardCost, hero.Gold);
            Assert.AreEqual(1, hero.Inventory[mixedSlot].Charges);
            Assert.AreEqual(0, hero.Inventory[mixedSlot].RefundCharges);
            Assert.AreEqual(0f, hero.Inventory[mixedSlot].RefundRemaining);
            Assert.AreEqual(wardCost / 2, sim.GetSellRefund(hero, mixedSlot, wholeStack: false));
            Assert.IsTrue(sim.SellItem(hero, mixedSlot, wholeStack: false));
            Assert.AreEqual(goldBeforeMixed + wardCost + wardCost / 2, hero.Gold);
            Assert.IsTrue(hero.Inventory[mixedSlot].IsEmpty);

            // 4. Teteriv Beer stack after 10 s grace: sell 1 pc then sell whole remaining stack.
            int beerCost = ItemCatalog.Cost(ItemId.TeterivBeer);
            Assert.IsTrue(sim.BuyShopItem(hero, ItemId.TeterivBeer));
            Assert.IsTrue(sim.BuyShopItem(hero, ItemId.TeterivBeer));
            Assert.IsTrue(sim.BuyShopItem(hero, ItemId.TeterivBeer));
            int beerSlot = hero.FindItemSlot(ItemId.TeterivBeer);
            Assert.AreEqual(3, hero.Inventory[beerSlot].Charges);
            Run(RoundState.SellGraceDuration + 0.5);
            Assert.AreEqual(beerCost / 2, sim.GetSellRefund(hero, beerSlot, wholeStack: false));
            Assert.AreEqual((beerCost / 2) * 3, sim.GetSellRefund(hero, beerSlot, wholeStack: true));
            int goldBeforeBeerSell = hero.Gold;
            Assert.IsTrue(sim.SellItem(hero, beerSlot, wholeStack: false));
            Assert.AreEqual(2, hero.Inventory[beerSlot].Charges);
            Assert.AreEqual(goldBeforeBeerSell + beerCost / 2, hero.Gold);
            Assert.IsTrue(sim.SellItem(hero, beerSlot, wholeStack: true));
            Assert.IsTrue(hero.Inventory[beerSlot].IsEmpty);
            Assert.AreEqual(goldBeforeBeerSell + (beerCost / 2) * 3, hero.Gold);

            // 5. Stackable multi-charge PigBrickPoint (600g / 6 charges) & PigBrick (1000g / 6 charges) stack like TeterivBeer
            //    and sell per pack (6 charges) or proportionally for partial remainders with zero gold exploit.
            Assert.IsTrue(sim.TryAddItem(hero, ItemId.PigBrickPoint));
            int brickSlot = hero.FindItemSlot(ItemId.PigBrickPoint);
            Assert.AreEqual(6, hero.Inventory[brickSlot].Charges);
            Assert.AreEqual(300, sim.GetSellRefund(hero, brickSlot));
            hero.inventory[brickSlot].Charges = 3;
            Assert.AreEqual(150, sim.GetSellRefund(hero, brickSlot));
            hero.inventory[brickSlot].Charges = 1;
            Assert.AreEqual(50, sim.GetSellRefund(hero, brickSlot));
            Assert.IsTrue(sim.SellItem(hero, brickSlot));
            Assert.IsTrue(hero.Inventory[brickSlot].IsEmpty);

            // Buying multiple PigBrick / PigBrickPoint stacks in 1 slot (6 -> 12 -> 18) with exact grace + half-price pack refunds.
            hero.Gold = 50000;
            Assert.IsTrue(sim.BuyShopItem(hero, ItemId.PigBrick));
            Assert.IsTrue(sim.BuyShopItem(hero, ItemId.PigBrick));
            Assert.IsTrue(sim.BuyShopItem(hero, ItemId.PigBrick));
            int pbSlot = hero.FindItemSlot(ItemId.PigBrick);
            Assert.AreEqual(18, hero.Inventory[pbSlot].Charges, "3 PigBrick purchases must stack into 18 charges in one slot");
            Assert.AreEqual(18, hero.Inventory[pbSlot].RefundCharges);
            Assert.AreEqual(1000, sim.GetSellRefund(hero, pbSlot, wholeStack: false), "Grace sell 1 pack (6 charges) = exact 1000g");
            Assert.AreEqual(3000, sim.GetSellRefund(hero, pbSlot, wholeStack: true), "Grace sell whole stack (18 charges) = exact 3000g");

            int goldBeforePb = hero.Gold;
            Assert.IsTrue(sim.SellItem(hero, pbSlot, wholeStack: false));
            Assert.AreEqual(12, hero.Inventory[pbSlot].Charges);
            Assert.AreEqual(12, hero.Inventory[pbSlot].RefundCharges);
            Assert.AreEqual(goldBeforePb + 1000, hero.Gold);

            // Post-grace partial stack (9 charges = 1 pack + 3 leftover) merges with a fresh grace pack (9 + 6 = 15) cleanly.
            Run(RoundState.SellGraceDuration + 0.5);
            hero.inventory[pbSlot].Charges = 9;
            Assert.AreEqual(500, sim.GetSellRefund(hero, pbSlot, wholeStack: false));
            Assert.AreEqual(750, sim.GetSellRefund(hero, pbSlot, wholeStack: true));
            Assert.IsTrue(sim.BuyShopItem(hero, ItemId.PigBrick));
            Assert.AreEqual(15, hero.Inventory[pbSlot].Charges);
            Assert.AreEqual(6, hero.Inventory[pbSlot].RefundCharges);
            Assert.AreEqual(1000, sim.GetSellRefund(hero, pbSlot, wholeStack: false), "Grace pack sells first for 1000g");
            Assert.AreEqual(1750, sim.GetSellRefund(hero, pbSlot, wholeStack: true), "Whole mixed stack = 1000g grace + 750g half-price");
            Assert.IsTrue(sim.SellItem(hero, pbSlot, wholeStack: false));
            Assert.AreEqual(9, hero.Inventory[pbSlot].Charges);
            Assert.AreEqual(0, hero.Inventory[pbSlot].RefundCharges);
            Assert.AreEqual(750, sim.GetSellRefund(hero, pbSlot, wholeStack: true));
            Assert.IsTrue(sim.SellItem(hero, pbSlot, wholeStack: true));
            Assert.IsTrue(hero.Inventory[pbSlot].IsEmpty);

            // FatePig stacks unbounded too (1 -> 2 -> 3), consumes 1 charge on use, and sells 1-by-1 or whole stack at 50%.
            Assert.IsTrue(sim.GiveBlackMarketLot(hero, ItemId.FatePig));
            Assert.IsTrue(sim.GiveBlackMarketLot(hero, ItemId.FatePig));
            Assert.IsTrue(sim.GiveBlackMarketLot(hero, ItemId.FatePig));
            int fpSlot = hero.FindItemSlot(ItemId.FatePig);
            Assert.AreEqual(3, hero.Inventory[fpSlot].Charges, "FatePig must stack in one slot");
            int fpHalf = ItemCatalog.Cost(ItemId.FatePig) / 2;
            Assert.AreEqual(fpHalf, sim.GetSellRefund(hero, fpSlot, wholeStack: false));
            Assert.AreEqual(fpHalf * 3, sim.GetSellRefund(hero, fpSlot, wholeStack: true));
            Assert.IsTrue(sim.SellItem(hero, fpSlot, wholeStack: false));
            Assert.AreEqual(2, hero.Inventory[fpSlot].Charges);
            Assert.IsTrue(sim.SellItem(hero, fpSlot, wholeStack: true));
            Assert.IsTrue(hero.Inventory[fpSlot].IsEmpty);

            // 6. Black Market exclusives (DanteClock / Strashilka) sell for 50% on base with no grace.
            Assert.IsTrue(sim.GiveBlackMarketLot(hero, ItemId.DanteClock));
            int danteSlot = hero.FindItemSlot(ItemId.DanteClock);
            Assert.AreEqual(ItemCatalog.Cost(ItemId.DanteClock) / 2, sim.GetSellRefund(hero, danteSlot));
            int goldBeforeDante = hero.Gold;
            Assert.IsTrue(sim.SellItem(hero, danteSlot));
            Assert.AreEqual(goldBeforeDante + ItemCatalog.Cost(ItemId.DanteClock) / 2, hero.Gold);
            Assert.IsTrue(hero.Inventory[danteSlot].IsEmpty);
        }
    }
}
