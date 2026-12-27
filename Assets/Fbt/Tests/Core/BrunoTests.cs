using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class BrunoTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static Unit SpawnBruno(Simulation sim, int team, Vector2 pos) =>
            sim.Spawn(team, pos, 2000f, 330f, Loadouts.Bruno);

        static int AbilityIndex(Unit u, Ability ab)
        {
            for (int i = 0; i < u.Abilities.Count; i++)
                if (u.Abilities[i] == ab) return i;
            return -1;
        }

        static Unit SummonStandViaD(Simulation sim, Unit bruno, Vector2 targetPos)
        {
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(0, targetPos)), "Bruno D cast must start");
            int ticks = TestTime.Ticks(0.32f);
            for (int i = 0; i < ticks; i++) sim.Step();
            var ctrl = BrunoStandController.Of(bruno);
            Assert.IsNotNull(ctrl);
            var stand = ctrl.GetActiveStand(sim);
            Assert.IsNotNull(stand, "Sticky Fingers must be active after casting D");
            return stand;
        }

        static void EnterZipperUntilHidden(Simulation sim, Unit bruno, BrunoZipperPortal portal)
        {
            var d = BrunoD.Of(bruno);
            Assert.IsTrue(sim.Apply(bruno, Order.Interact(portal.Position)), "Interact on zipper must start");
            for (int i = 0; i < TestTime.Ticks(2.0f); i++)
            {
                sim.Step();
                if (d.Phase == BrunoZipperPhase.Hidden) break;
            }
            Assert.AreEqual(BrunoZipperPhase.Hidden, d.Phase, "Bruno must reach Hidden phase");
            // Step past MinHideDuration (0.20 s)
            for (int i = 0; i < TestTime.Ticks(0.24f); i++) sim.Step();
        }

        [Test]
        public void Stand_SharesHealth_Has30PercentMR_WhileBrunoHas10Percent()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(450f, 0f), 2000f, 330f, Loadouts.Ikki);

            Assert.AreEqual(0.10f, bruno.MagicResistance, 1e-4f, "Bruno must have 10% magic resistance");
            var stand = SummonStandViaD(sim, bruno, new Vector2(180f, 0f));
            Assert.AreEqual(0.30f, stand.MagicResistance, 1e-4f, "Sticky Fingers must have 30% magic resistance");
            Assert.AreEqual(2000f, stand.Health, 1e-3f);

            float dealtToStand = sim.ApplyMagicalDamage(enemy, stand, 200f);
            Assert.AreEqual(140f, dealtToStand, 1e-3f);
            Assert.AreEqual(1860f, bruno.Health, 1e-3f);
            Assert.AreEqual(1860f, stand.Health, 1e-3f);

            sim.Step();
            float dealtToBruno = sim.ApplyMagicalDamage(enemy, bruno, 200f);
            Assert.AreEqual(180f, dealtToBruno, 1e-3f);
            Assert.AreEqual(1680f, bruno.Health, 1e-3f);
            Assert.AreEqual(1680f, stand.Health, 1e-3f);

            sim.Step();
            sim.ApplyDamage(enemy, stand, 5000f);
            Assert.IsFalse(bruno.IsAlive, "Lethal damage on Stand must kill Bruno");
            Assert.IsFalse(stand.IsAlive, "Stand must dismiss when Bruno dies");
        }

        sealed class TestPiercingShot : Ability
        {
            public float RawDamage = 200f;
            public int HitsCount;

            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
            {
                var p = ProjectileParams.Linear(radius: 65f, level: 1, destroyOnHit: false);
                sim.LaunchProjectile(caster, this, target.Point - caster.Position, speed: 2400f, distance: 900f, duration: 1f, p);
            }

            protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
            {
                HitsCount++;
                sim.ApplyMagicalDamage(source, target, RawDamage);
            }
        }

        sealed class TestLinearDash : Ability
        {
            public float RawDamage = 200f;
            public int HitsCount;

            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
            {
                var p = new DashParams { Duration = 0.5f, HitRadius = 70f, Level = 1, StopOnHit = false };
                sim.StartDash(caster, this, target.Point, 2200f, p);
            }

            protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
            {
                HitsCount++;
                sim.ApplyMagicalDamage(caster, target, RawDamage);
            }
        }

        [Test]
        public void SharedHealth_MovingAttacks_HitOnlyFirstContacted()
        {
            var sim1 = new Simulation();
            var bruno1 = SpawnBruno(sim1, 0, Vector2.Zero);
            var stand1 = SummonStandViaD(sim1, bruno1, new Vector2(220f, 0f));
            var enemy1 = sim1.Spawn(1, new Vector2(450f, 0f), 2000f, 330f);
            var shot1 = enemy1.AddAbility(new TestPiercingShot());

            stand1.Position = new Vector2(160f, 0f);
            sim1.Apply(enemy1, Order.Cast(0, new Vector2(-300f, 0f)));
            for (int i = 0; i < TestTime.Ticks(0.45f); i++) sim1.Step();
            Assert.AreEqual(1, shot1.HitsCount);
            Assert.AreEqual(1860f, bruno1.Health, 1e-2f);

            var sim2 = new Simulation();
            var bruno2 = SpawnBruno(sim2, 0, Vector2.Zero);
            var stand2 = SummonStandViaD(sim2, bruno2, new Vector2(220f, 0f));
            var enemy2 = sim2.Spawn(1, new Vector2(-300f, 0f), 2000f, 330f);
            var shot2 = enemy2.AddAbility(new TestPiercingShot());

            stand2.Position = new Vector2(160f, 0f);
            sim2.Apply(enemy2, Order.Cast(0, new Vector2(450f, 0f)));
            for (int i = 0; i < TestTime.Ticks(0.45f); i++) sim2.Step();
            Assert.AreEqual(1, shot2.HitsCount);
            Assert.AreEqual(1820f, bruno2.Health, 1e-2f);

            var sim3 = new Simulation();
            var bruno3 = SpawnBruno(sim3, 0, Vector2.Zero);
            var stand3 = SummonStandViaD(sim3, bruno3, new Vector2(220f, 0f));
            var enemy3 = sim3.Spawn(1, new Vector2(420f, 0f), 2000f, 330f);
            var dash3 = enemy3.AddAbility(new TestLinearDash());

            stand3.Position = new Vector2(160f, 0f);
            sim3.Apply(enemy3, Order.Cast(0, new Vector2(-260f, 0f)));
            for (int i = 0; i < TestTime.Ticks(0.45f); i++) sim3.Step();
            Assert.AreEqual(1, dash3.HitsCount);
            Assert.AreEqual(1860f, bruno3.Health, 1e-2f);
        }

        [Test]
        public void SharedHealth_SimultaneousAoE_SplitsDamageHalfAndHalf_BothOrders()
        {
            var simA = new Simulation();
            var brunoA = SpawnBruno(simA, 0, Vector2.Zero);
            var standA = SummonStandViaD(simA, brunoA, new Vector2(140f, 0f));
            var enemyA = simA.Spawn(1, new Vector2(280f, 0f), 2000f, 330f, Loadouts.Ikki);

            simA.ApplyMagicalDamage(enemyA, brunoA, 200f);
            simA.ApplyMagicalDamage(enemyA, standA, 200f);
            Assert.AreEqual(1840f, brunoA.Health, 1e-2f);
            Assert.AreEqual(1840f, standA.Health, 1e-2f);
            Assert.AreEqual(160f, enemyA.RoundDamageDealt, 1e-2f);

            var simB = new Simulation();
            var brunoB = SpawnBruno(simB, 0, Vector2.Zero);
            var standB = SummonStandViaD(simB, brunoB, new Vector2(140f, 0f));
            var enemyB = simB.Spawn(1, new Vector2(280f, 0f), 2000f, 330f, Loadouts.Ikki);

            simB.ApplyMagicalDamage(enemyB, standB, 200f);
            simB.ApplyMagicalDamage(enemyB, brunoB, 200f);
            Assert.AreEqual(1840f, brunoB.Health, 1e-2f);
            Assert.AreEqual(1840f, standB.Health, 1e-2f);
            Assert.AreEqual(160f, enemyB.RoundDamageDealt, 1e-2f);
        }

        [Test]
        public void Stand_IndependentStun_BrunoMovesAndUsesItems_AndTeleportsSyncBoth()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 2000f, 330f, Loadouts.Ikki);
            var stand = SummonStandViaD(sim, bruno, new Vector2(180f, 0f));
            Assert.IsTrue(sim.TryAddItem(bruno, ItemId.BlinkDagger));

            sim.Wtf = true;
            sim.ApplyModifier<StunModifier>(stand, enemy, 2.0f);
            Assert.IsTrue(stand.IsStunned);
            Assert.IsFalse(bruno.IsStunned);

            Assert.IsFalse(sim.Apply(bruno, Order.Cast(0, new Vector2(200f, 100f))));
            Assert.IsTrue(sim.Apply(bruno, Order.Move(new Vector2(-400f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.4f); i++) sim.Step();
            Assert.Less(bruno.Position.X, -80f);

            int blinkSlot = bruno.FindItemSlot(ItemId.BlinkDagger);
            Assert.GreaterOrEqual(blinkSlot, 0);
            Assert.IsTrue(sim.Apply(bruno, Order.UseItem(blinkSlot, new Vector2(800f, 400f))));
            sim.Step();
            Assert.Greater(bruno.Position.X, 400f);
            Assert.LessOrEqual(Vector2.Distance(bruno.Position, stand.Position), 200f);
            Assert.IsTrue(stand.IsStunned);
        }

        [Test]
        public void Stand_LeashOver500_FliesBackWhenFree_RecallsAndResummonsAfterStun()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(350f, 0f), 2000f, 330f, Loadouts.Ikki);
            var stand = SummonStandViaD(sim, bruno, new Vector2(200f, 0f));
            var ctrl = BrunoStandController.Of(bruno);

            stand.Position = new Vector2(700f, 0f);
            sim.Step();
            Assert.IsTrue(ctrl.Returning);
            for (int i = 0; i < TestTime.Ticks(0.6f); i++) sim.Step();
            Assert.IsFalse(ctrl.Returning);
            Assert.Less(Vector2.Distance(stand.Position, BrunoStandController.FrontPositionOf(sim, bruno)), 40f);

            sim.ApplyModifier<StunModifier>(stand, enemy, 0.5f);
            var stunnedSpot = stand.Position;
            bruno.Position = new Vector2(-650f, 0f);
            sim.Step();
            Assert.IsTrue(ctrl.PendingRecallResummon);
            Assert.AreEqual(stunnedSpot.X, stand.Position.X, 1e-2f);

            bool sawRecalled = false;
            for (int i = 0; i < TestTime.Ticks(1.0f); i++)
            {
                sim.Step();
                if (!stand.IsAlive) sawRecalled = true;
            }
            Assert.IsTrue(sawRecalled);
            var resummoned = ctrl.GetActiveStand(sim);
            Assert.IsNotNull(resummoned);
            Assert.Less(Vector2.Distance(resummoned.Position, BrunoStandController.FrontPositionOf(sim, bruno)), 50f);
        }

        [Test]
        public void OpenZipperD_GroundOnly_MaxThreeEvictsOldest_AndRoundTripsSnapshot()
        {
            var sim = new Simulation();
            sim.Wtf = true;
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var d = BrunoD.Of(bruno);
            Assert.AreEqual(3, d.MaxZippers, "Base Open Zipper F max portals must be 3");
            Assert.AreEqual(0.50f, d.EnterDuration, 1e-3f, "Portal enter duration must be 0.50 s");
            Assert.AreEqual(210f, d.UppercutRadius, 1e-3f, "Exit W uppercut radius must be 210");
            Assert.AreEqual(200f, d.GrabRadius, 1e-3f, "Exit E grab radius must be 200");
            Assert.AreEqual((3, 3), d.SlotCounter(bruno));

            Assert.IsTrue(sim.Apply(bruno, Order.Cast(0, new Vector2(240f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.32f); i++) sim.Step();
            Assert.AreEqual(1, d.PortalCount);
            Assert.IsFalse(d.GetPortal(0).IsWall);
            int firstId = d.GetPortal(0).Id;

            // Even if CastVector is sent, portals must NEVER be placed on walls anymore.
            Assert.IsTrue(sim.Apply(bruno, Order.CastVector(0, new Vector2(0f, 360f), System.MathF.PI)));
            for (int i = 0; i < TestTime.Ticks(0.32f); i++) sim.Step();
            Assert.AreEqual(2, d.PortalCount);
            Assert.IsFalse(d.GetPortal(1).IsWall, "Wall portals are removed: CastVector must place a normal ground portal");
            int secondId = d.GetPortal(1).Id;

            Assert.IsTrue(sim.Apply(bruno, Order.Cast(0, new Vector2(-260f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.32f); i++) sim.Step();
            Assert.AreEqual(3, d.PortalCount, "3rd portal must coexist alongside first two");
            Assert.AreEqual((3, 3), d.SlotCounter(bruno));
            int thirdId = d.GetPortal(2).Id;

            // Snapshot round-trip with 3 active portals.
            var mirror = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true)) sim.WriteState(w, includeHistory: false);
                ms.Position = 0;
                using (var r = new BinaryReader(ms)) mirror.ReadState(r);
            }
            var mD = BrunoD.Of(mirror.GetUnit(bruno.Id));
            Assert.AreEqual(3, mD.PortalCount);
            Assert.AreEqual(firstId, mD.GetPortal(0).Id);
            Assert.AreEqual(secondId, mD.GetPortal(1).Id);
            Assert.AreEqual(thirdId, mD.GetPortal(2).Id);

            // Placing a 4th portal evicts only the oldest (firstId), keeping secondId, thirdId, and the new 4th.
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(0, new Vector2(0f, -360f))));
            for (int i = 0; i < TestTime.Ticks(0.32f); i++) sim.Step();
            Assert.AreEqual(3, d.PortalCount);
            Assert.AreEqual(secondId, d.GetPortal(0).Id);
            Assert.AreEqual(thirdId, d.GetPortal(1).Id);
            Assert.AreNotEqual(firstId, d.GetPortal(0).Id);
            Assert.AreNotEqual(firstId, d.GetPortal(1).Id);
            Assert.AreNotEqual(firstId, d.GetPortal(2).Id);
        }

        [Test]
        public void OpenZipperD_ChargesMatchMaxPortals_RechargeInterruptRefillAndSnapshot()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 330f);
            var d = BrunoD.Of(bruno);

            Assert.AreEqual(3, d.EffectiveMaxCharges(bruno));
            Assert.AreEqual(3, d.Charges);
            Assert.AreEqual((3, 3), d.SlotCounter(bruno));
            Assert.AreEqual((0f, 0f), d.ChargeCooldown);

            // Spend all 3 charges consecutively (0.26 s cast + 0.25 s inter-cast CD), spaced >= MinPortalSpacing apart.
            var spots = new[] { new Vector2(420f, 0f), new Vector2(-210f, 365f), new Vector2(-210f, -365f) };
            for (int n = 0; n < 3; n++)
            {
                Assert.IsTrue(sim.Apply(bruno, Order.Cast(0, spots[n])), $"Portal #{n + 1} must cast");
                for (int i = 0; i < TestTime.Ticks(0.60f); i++) sim.Step();
                Assert.AreEqual(2 - n, d.Charges, $"Charges remaining after portal #{n + 1}");
            }

            Assert.AreEqual(3, d.PortalCount);
            Assert.AreEqual(0, d.Charges);
            Assert.AreEqual((0, 3), d.SlotCounter(bruno));
            Assert.Greater(d.ChargeCooldown.remaining, 3.5f);
            Assert.AreEqual(6.0f, d.ChargeCooldown.total, 1e-3f);
            Assert.IsFalse(d.CanCast(sim, bruno), "Cannot cast F at 0 charges");
            Assert.IsFalse(sim.Apply(bruno, Order.Cast(0, new Vector2(210f, 365f))), "4th portal cast must fail at 0 charges");

            // Snapshot round-trip preserves cast charges and restore timer.
            var mirror = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true)) sim.WriteState(w, includeHistory: false);
                ms.Position = 0;
                using (var r = new BinaryReader(ms)) mirror.ReadState(r);
            }
            var mD = BrunoD.Of(mirror.GetUnit(bruno.Id));
            Assert.AreEqual(d.Charges, mD.Charges);
            Assert.AreEqual(d.ChargeRestoreRemaining, mD.ChargeRestoreRemaining, 1e-4f);

            // Wait for 1st charge to finish recharging -> Charges becomes 1 and next timer rolls over.
            float waitRem = d.ChargeRestoreRemaining + 0.08f;
            for (int i = 0; i < TestTime.Ticks(waitRem); i++) sim.Step();
            Assert.AreEqual(1, d.Charges);
            Assert.Greater(d.ChargeRestoreRemaining, 5.5f);

            // Cancel cast with Stop -> does NOT spend a charge.
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(0, new Vector2(210f, 365f))));
            for (int i = 0; i < TestTime.Ticks(0.08f); i++) sim.Step();
            Assert.IsTrue(sim.Apply(bruno, Order.Stop()));
            Assert.AreEqual(1, d.Charges, "Manual Stop during F windup must not spend a charge");

            // Stun interrupt mid-windup -> DOES spend a charge.
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(0, new Vector2(210f, 365f))));
            for (int i = 0; i < TestTime.Ticks(0.08f); i++) sim.Step();
            sim.ApplyModifier<StunModifier>(bruno, enemy, 0.4f);
            sim.Step();
            Assert.AreEqual(0, d.Charges, "Stun interrupting F cast windup must spend a charge");
            for (int i = 0; i < TestTime.Ticks(0.50f); i++) sim.Step();

            // RefillCharges (Zelretch's Sword) refills BOTH cast charges and enter charges, summing restored time.
            d.EnterCharges = 0;
            d.ReenterCooldownRemaining = 4.0f;
            float expectedRefill = d.ChargeRestoreRemaining + 2f * d.ChargeRestoreTime + 4.0f;
            float restored = d.RefillCharges(bruno);
            Assert.AreEqual(expectedRefill, restored, 0.05f);
            Assert.AreEqual(3, d.Charges);
            Assert.AreEqual(0f, d.ChargeRestoreRemaining, 1e-4f);
            Assert.AreEqual(1, d.EnterCharges);
            Assert.AreEqual(0f, d.ReenterCooldownRemaining, 1e-4f);

            // Dead Bruno keeps recharging F cast charges.
            d.Charges = 1;
            d.ChargeRestoreRemaining = 1.0f;
            sim.ApplyDamage(enemy, bruno, 9999f);
            Assert.IsFalse(bruno.IsAlive);
            for (int i = 0; i < TestTime.Ticks(1.1f); i++) sim.Step();
            Assert.AreEqual(2, d.Charges, "Cast charges must continue recharging while dead");
        }

        [Test]
        public void OpenZipperD_RejectsPlacementTooCloseToExistingPortal_WithoutSpendingCharge()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var d = BrunoD.Of(bruno);
            Assert.AreEqual(350f, d.MinPortalSpacing, 1e-3f);

            Assert.IsTrue(sim.Apply(bruno, Order.Cast(0, new Vector2(100f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.60f); i++) sim.Step();
            Assert.AreEqual(1, d.PortalCount);
            int chargesAfterFirst = d.Charges;

            // Cannot place on top of or within MinPortalSpacing (< 350 u) of an existing portal.
            Assert.IsFalse(sim.Apply(bruno, Order.Cast(0, new Vector2(100f, 0f))), "Exact overlap must be rejected");
            Assert.IsFalse(sim.Apply(bruno, Order.Cast(0, new Vector2(300f, 0f))), "200 u spacing must be rejected");
            Assert.IsFalse(sim.Apply(bruno, Order.Cast(0, new Vector2(440f, 0f))), "340 u spacing must be rejected");
            Assert.IsNull(bruno.Casting, "Rejected placement must not start cast");
            Assert.AreEqual(chargesAfterFirst, d.Charges, "Rejected placement must not spend a charge");
            Assert.AreEqual(1, d.PortalCount);

            // Placing at >= 350 u (360 u away) succeeds cleanly.
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(0, new Vector2(460f, 0f))), "360 u spacing must be allowed");
            for (int i = 0; i < TestTime.Ticks(0.32f); i++) sim.Step();
            Assert.AreEqual(2, d.PortalCount);
            Assert.AreEqual(chargesAfterFirst - 1, d.Charges);
        }

        [Test]
        public void OpenZipperD_ThreePortals_PairwiseLinks_PlacementAnchors_AndQSelection()
        {
            var sim = new Simulation();
            sim.Wtf = true;
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var d = BrunoD.Of(bruno);
            var q = BrunoQ.Of(bruno);

            // Chain: P0(0, 0) --1500-- P1(1500, 0) --1500-- P2(3000, 0). P0<->P1 and P1<->P2 link; P0<->P2 (3000 > 2000) do not.
            SummonStandViaD(sim, bruno, new Vector2(0f, 0f));
            bruno.Position = new Vector2(1400f, 0f);
            SummonStandViaD(sim, bruno, new Vector2(1500f, 0f));
            bruno.Position = new Vector2(2900f, 0f);
            SummonStandViaD(sim, bruno, new Vector2(3000f, 0f));
            Assert.AreEqual(3, d.PortalCount);

            var p0 = d.GetPortal(0);
            var p1 = d.GetPortal(1);
            var p2 = d.GetPortal(2);
            Assert.IsTrue(d.ArePortalsLinked());
            Assert.IsTrue(d.IsPortalLinked(p0.Id));
            Assert.IsTrue(d.IsPortalLinked(p1.Id));
            Assert.IsTrue(d.IsPortalLinked(p2.Id));
            Assert.IsTrue(d.CanTravelBetween(p0.Id, p1.Id));
            Assert.IsTrue(d.CanTravelBetween(p1.Id, p2.Id));
            Assert.IsFalse(d.CanTravelBetween(p0.Id, p2.Id), "Direct link cap is 2000 u (no transitive 3000 u chain)");

            // Placement link anchors at 3/3: P0 will be evicted, P1 & P2 survive!
            System.Span<PlacementLinkAnchor> anchors = stackalloc PlacementLinkAnchor[6];
            int count = d.GetPlacementLinkAnchors(bruno, anchors);
            Assert.AreEqual(3, count);
            Assert.IsTrue(anchors[0].WillEvict, "Oldest portal P0 must be marked WillEvict at 3/3");
            Assert.IsFalse(anchors[1].WillEvict);
            Assert.IsFalse(anchors[2].WillEvict);
            Assert.AreEqual(d.LinkMaxRange, anchors[1].LinkRadius, 1e-3f);

            // WouldExceedLinkRange ignores soon-to-be-evicted P0: (-600, 0) is 600 u from P0 but 2100 u from P1 -> unlinked!
            Assert.IsTrue(d.WouldExceedLinkRange(new Vector2(-600f, 0f)),
                "Spot only near soon-to-be-evicted P0 (>2000 u from surviving P1 & P2) must report unlinked");
            Assert.IsFalse(d.WouldExceedLinkRange(new Vector2(-100f, 0f)),
                "Spot 1600 u from surviving P1 must connect");
            Assert.IsFalse(d.WouldExceedLinkRange(new Vector2(4500f, 0f)),
                "Spot 1500 u from surviving P2 must connect");

            // BrunoQ standing near middle portal P1 can vector-resolve BOTH P0 and P2!
            bruno.Position = p1.Position + new Vector2(40f, 0f);
            Assert.IsTrue(q.CanVectorCast(bruno));
            Assert.IsTrue(q.TryResolvePortalPair(bruno, p0.Position, out var e0, out var x0));
            Assert.AreEqual(p1.Id, e0.Id);
            Assert.AreEqual(p0.Id, x0.Id);
            Assert.IsTrue(q.TryResolvePortalPair(bruno, p2.Position, out var e2, out var x2));
            Assert.AreEqual(p1.Id, e2.Id);
            Assert.AreEqual(p2.Id, x2.Id);

            // BrunoQ standing near P0 can vector-resolve P1, but NOT unlinked P2.
            bruno.Position = p0.Position + new Vector2(40f, 0f);
            Assert.IsTrue(q.TryResolvePortalPair(bruno, p1.Position, out var e01, out var x01));
            Assert.AreEqual(p0.Id, e01.Id);
            Assert.AreEqual(p1.Id, x01.Id);
            Assert.IsFalse(q.TryResolvePortalPair(bruno, p2.Position, out _, out _),
                "Unlinked P2 must not resolve as vector Q exit from P0");

            // Entering P1 lets Bruno aim-select either P0 or P2!
            bruno.Position = p1.Position;
            EnterZipperUntilHidden(sim, bruno, p1);
            Assert.IsTrue(sim.Apply(bruno, Order.Aim(p0.Position)));
            Assert.AreEqual(p0.Id, d.SelectedExitZipperId);
            Assert.IsTrue(sim.Apply(bruno, Order.Aim(p2.Position)));
            Assert.AreEqual(p2.Id, d.SelectedExitZipperId);

            // Exit at P2, wait out reenter CD, then place a 4th portal far away at (5600, 0): evicts P0, leaving P1(1500), P2(3000), P3(5600) -> P3 is isolated while P1<->P2 stay linked!
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(3, p2.Position)));
            for (int i = 0; i < TestTime.Ticks(0.60f); i++) sim.Step();
            bruno.Position = new Vector2(5500f, 0f);
            SummonStandViaD(sim, bruno, new Vector2(5600f, 0f));
            Assert.AreEqual(3, d.PortalCount);
            var p3 = d.GetPortal(2);
            Assert.IsTrue(d.IsPortalLinked(p1.Id));
            Assert.IsTrue(d.IsPortalLinked(p2.Id));
            Assert.IsFalse(d.IsPortalLinked(p3.Id), "Isolated 3rd portal > 2000 u from both others must report unlinked");
        }

        [Test]
        public void OpenZipperD_ReenterCooldown_And2000LinkCap_AndQExit()
        {
            var sim = new Simulation();
            sim.Wtf = true;
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var d = BrunoD.Of(bruno);
            Assert.AreEqual(7.0f, d.ReenterCooldown, 1e-3f);
            Assert.AreEqual(2000f, d.LinkMaxRange, 1e-3f);

            // Q/W/E exit slots must be hidden outside zipper!
            Assert.IsFalse(sim.IsSlotVisible(bruno, 3));
            Assert.IsFalse(sim.IsSlotVisible(bruno, 4));
            Assert.IsFalse(sim.IsSlotVisible(bruno, 5));

            // Place zipper 1 at (0, 0) and zipper 2 at (2300, 0) -> > 2000 u unlinked!
            SummonStandViaD(sim, bruno, new Vector2(60f, 0f));
            bruno.Position = new Vector2(2240f, 0f);
            SummonStandViaD(sim, bruno, new Vector2(2300f, 0f));
            Assert.AreEqual(2, d.PortalCount);
            Assert.IsFalse(d.ArePortalsLinked(), "Portals > 2000 u apart must not be linked");

            // Disable WTF before diving in so normal 7.0 s reenter cooldown is exercised.
            sim.Wtf = false;
            var z1 = d.GetPortal(0);
            var z2 = d.GetPortal(1);
            EnterZipperUntilHidden(sim, bruno, z2);

            // While hidden, Q/W/E exit slots become visible and reenter cooldown stays paused at full 7.0 s!
            Assert.IsTrue(sim.IsSlotVisible(bruno, 3));
            Assert.IsTrue(sim.IsSlotVisible(bruno, 4));
            Assert.IsTrue(sim.IsSlotVisible(bruno, 5));
            for (int i = 0; i < TestTime.Ticks(1.0f); i++) sim.Step();
            Assert.AreEqual(BrunoZipperPhase.Hidden, d.Phase);
            Assert.AreEqual(7.0f, d.ReenterCooldownRemaining, 1e-3f, "Portal reenter cooldown must stay paused while Hidden inside portal");

            // Aiming at unlinked z1 must NOT switch SelectedExitZipperId away from z2!
            Assert.IsTrue(sim.Apply(bruno, Order.Aim(z1.Position)));
            Assert.AreEqual(z2.Id, d.SelectedExitZipperId, "Unlinked portal > 2000 u cannot be selected as exit");

            // Press Q (index 3) to exit cleanly at z2!
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(3, z1.Position)));
            Assert.AreEqual(BrunoZipperPhase.Exiting, d.Phase);
            Assert.Less(Vector2.Distance(bruno.Position, z2.Position), 60f);

            // Finish exiting -> 7.0 s reenter cooldown starts!
            for (int i = 0; i < TestTime.Ticks(0.55f); i++) sim.Step();
            Assert.AreEqual(BrunoZipperPhase.None, d.Phase);
            Assert.Greater(d.ReenterCooldownRemaining, 6.5f, "7 s dive-in cooldown must be active after exiting");

            // Cannot re-enter while 7 s cooldown is running (even after 4 s)
            for (int i = 0; i < TestTime.Ticks(4.0f); i++) sim.Step();
            Assert.IsFalse(sim.Apply(bruno, Order.Interact(z2.Position)), "Must not re-enter before 7 s cooldown finishes");

            // After full 7 s cooldown elapses -> can re-enter!
            for (int i = 0; i < TestTime.Ticks(3.2f); i++) sim.Step();
            Assert.AreEqual(0f, d.ReenterCooldownRemaining, 1e-3f);
            Assert.IsTrue(sim.Apply(bruno, Order.Interact(z2.Position)), "Must re-enter once 7 s cooldown expires");
        }

        [Test]
        public void OpenZipperD_ExitW_UppercutKnocksUpAndStuns_RespectsWallFrontAndDefense()
        {
            var sim = new Simulation();
            sim.Wtf = true;
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(450f, 0f), 2000f, 330f, Loadouts.Ikki);
            var blockedEnemy = sim.Spawn(1, new Vector2(470f, 40f), 2000f, 330f, Loadouts.Ikki);
            var d = BrunoD.Of(bruno);

            // Place entry portal at (0, 0) and exit portal at (450, 0) (< 2000 u linked!)
            SummonStandViaD(sim, bruno, new Vector2(60f, 0f));
            bruno.Position = new Vector2(360f, 0f);
            SummonStandViaD(sim, bruno, new Vector2(450f, 0f));
            Assert.IsTrue(d.ArePortalsLinked());
            var z1 = d.GetPortal(0);
            var z2 = d.GetPortal(1);

            bruno.Position = z1.Position;
            EnterZipperUntilHidden(sim, bruno, z1);

            // Give blockedEnemy a LVL 2 shield facing the portal -> uppercut (LVL 1) must be blocked!
            sim.ApplyDefense(blockedEnemy, blockedEnemy, level: 2, angle: 360f, duration: 2.0f, parry: ParryKind.None);

            // Aim at z2 and press W (index 4)!
            Assert.IsTrue(sim.Apply(bruno, Order.Aim(z2.Position)));
            Assert.AreEqual(z2.Id, d.SelectedExitZipperId);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(4, z2.Position)));
            Assert.AreEqual(BrunoZipperPhase.UppercutWindup, d.Phase);
            Assert.IsFalse(bruno.IsHiddenFromMap);

            // Step through uppercut windup (0.28 s) -> impact!
            for (int i = 0; i < TestTime.Ticks(0.32f); i++) sim.Step();
            Assert.AreEqual(BrunoZipperPhase.Exiting, d.Phase);
            Assert.Less(enemy.Health, 2000f, "Uppercut W must damage enemy standing above exit portal");
            Assert.IsTrue(enemy.IsRooted, "Uppercut W knockup must root enemy (blocks walking & dashes)");
            Assert.IsFalse(enemy.IsStunned, "Uppercut W knockup must NOT stun enemy — only Bruno T stuns");
            Assert.IsNotNull(enemy.Knockback, "Uppercut W must knock enemy upward");
            Assert.GreaterOrEqual(enemy.Knockback.Height, 300f, "Uppercut knockup height must be high (~320 u)");
            Assert.GreaterOrEqual(enemy.Knockback.Duration, 1.0f, "Uppercut knockup must last >= 1.0 s");

            // Shielded enemy took zero damage / root / knockback!
            Assert.AreEqual(2000f, blockedEnemy.Health, 1e-3f, "LVL 2 defense must block LVL 1 W uppercut");
            Assert.IsFalse(blockedEnemy.IsRooted);
            Assert.IsFalse(blockedEnemy.IsStunned);
            Assert.IsNull(blockedEnemy.Knockback);
        }

        [Test]
        public void OpenZipperD_ExitWAndE_AimedDirectionVsCenterClick()
        {
            var sim = new Simulation();
            sim.Wtf = true;
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var d = BrunoD.Of(bruno);

            // Place single ground portal at (0, 0)
            SummonStandViaD(sim, bruno, new Vector2(20f, 0f));
            var z = d.GetPortal(0);

            // Enemy A sits 240 u to the right (+X); Enemy B sits 240 u to the left (-X).
            // Neither is within 185 u of center, so center click misses both, while clicking right hits ONLY Enemy A!
            var enemyRight = sim.Spawn(1, z.SurfacePosition + new Vector2(240f, 0f), 2000f, 330f, Loadouts.Ikki);
            var enemyLeft = sim.Spawn(1, z.SurfacePosition + new Vector2(-240f, 0f), 2000f, 330f, Loadouts.Ikki);

            // 1. Center click (within 55 u of portal center) -> ExitStrikePoint snaps dead-center!
            var centerPt = BrunoD.ComputeExitStrikeCenter(z, z.SurfacePosition + new Vector2(20f, -15f), true, d.UppercutMaxAimOffset, out _);
            Assert.Less(Vector2.Distance(centerPt, z.SurfacePosition), 1e-3f, "Click near portal center must snap to exact portal center");

            // 2. Aimed W click toward Enemy A (+X) -> shifts ExitStrikePoint right and hits ONLY Enemy A!
            bruno.Position = z.Position;
            EnterZipperUntilHidden(sim, bruno, z);
            var clickRight = z.SurfacePosition + new Vector2(180f, 0f);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(4, clickRight)));
            Assert.Less(Vector2.Distance(d.ExitStrikePoint, clickRight), 2f, "W strike center must match clicked offset");
            for (int i = 0; i < TestTime.Ticks(0.32f); i++) sim.Step();
            Assert.Less(enemyRight.Health, 2000f, "Aimed right uppercut must hit right enemy");
            Assert.AreEqual(2000f, enemyLeft.Health, 1e-3f, "Aimed right uppercut must NOT hit left enemy");

            // 3. Wait out 5s reenter CD, then aimed E click toward Enemy B (-X) -> grabs ONLY Enemy B!
            for (int i = 0; i < TestTime.Ticks(6.0f); i++) sim.Step();
            enemyRight.Health = 2000f;
            bruno.Position = z.Position;
            EnterZipperUntilHidden(sim, bruno, z);
            var clickLeft = z.SurfacePosition + new Vector2(-200f, 0f);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(5, clickLeft)));
            Assert.Less(Vector2.Distance(d.ExitStrikePoint, clickLeft), 2f, "E grab center must match clicked offset");
            for (int i = 0; i < TestTime.Ticks(0.28f); i++) sim.Step();
            Assert.AreEqual(BrunoZipperPhase.GrabPulling, d.Phase);
            Assert.AreEqual(enemyLeft.Id, d.GrabVictimId, "Aimed left grab must catch ONLY the left enemy");
        }

        [Test]
        public void OpenZipperD_ExitE_GrabsVictimAndPullsBothToEntryPortal_AndRoundTripsSnapshot()
        {
            var sim = new Simulation();
            sim.Wtf = true;
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var victim = sim.Spawn(1, new Vector2(850f, 0f), 2000f, 330f, Loadouts.Ikki);
            var d = BrunoD.Of(bruno);

            // Portal 1 (entry) at (0, 0), Portal 2 (exit) at (850, 0)
            SummonStandViaD(sim, bruno, new Vector2(40f, 0f));
            bruno.Position = new Vector2(720f, 0f);
            SummonStandViaD(sim, bruno, new Vector2(850f, 0f));
            var z1 = d.GetPortal(0);
            var z2 = d.GetPortal(1);

            bruno.Position = z1.Position;
            EnterZipperUntilHidden(sim, bruno, z1);

            // Aim at z2 where enemy stands, press E (index 5)!
            Assert.IsTrue(sim.Apply(bruno, Order.Aim(z2.Position)));
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(5, z2.Position)));
            Assert.AreEqual(BrunoZipperPhase.GrabWindup, d.Phase);

            // Step through GrabWindup (0.24 s) -> Sticky Fingers latches onto victim!
            for (int i = 0; i < TestTime.Ticks(0.28f); i++) sim.Step();
            Assert.AreEqual(BrunoZipperPhase.GrabPulling, d.Phase, "E must latch onto enemy over exit portal");
            Assert.AreEqual(victim.Id, d.GrabVictimId);
            Assert.IsNotNull(BrunoZipperGrabModifier.Of(victim, bruno));
            Assert.IsTrue(victim.IsStunned);

            // Snapshot round-trip mid-GrabPulling must preserve BrunoD and BrunoZipperGrabModifier cleanly!
            byte[] bytes;
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                sim.WriteState(w, includeHistory: false);
                bytes = ms.ToArray();
            }
            var mirror = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream(bytes))
            using (var r = new BinaryReader(ms))
                mirror.ReadState(r);
            var mD = BrunoD.Of(mirror.GetUnit(bruno.Id));
            Assert.AreEqual(BrunoZipperPhase.GrabPulling, mD.Phase);
            Assert.AreEqual(victim.Id, mD.GrabVictimId);
            Assert.IsNotNull(BrunoZipperGrabModifier.Of(mirror.GetUnit(victim.Id)));

            // Step through GrabPulling (0.36 s) -> GrabTransit (victim hidden inside zipper!)
            for (int i = 0; i < TestTime.Ticks(0.40f); i++) sim.Step();
            Assert.AreEqual(BrunoZipperPhase.GrabTransit, d.Phase);
            Assert.IsTrue(victim.IsHiddenFromMap, "Victim must vanish inside zipper during transit");
            Assert.IsTrue(bruno.IsHiddenFromMap);

            // Step through GrabTransit (0.22 s) -> BOTH victim and Bruno emerge at ENTRY portal z1!
            for (int i = 0; i < TestTime.Ticks(0.28f); i++) sim.Step();
            Assert.AreEqual(BrunoZipperPhase.Exiting, d.Phase);
            Assert.IsFalse(victim.IsHiddenFromMap);
            Assert.IsFalse(bruno.IsHiddenFromMap);
            Assert.Less(Vector2.Distance(bruno.Position, z1.Position), 90f, "Bruno must emerge back at entry portal z1");
            Assert.Less(Vector2.Distance(victim.Position, z1.Position), 160f, "Grabbed victim must be pulled all the way back to entry portal z1");
            Assert.Less(victim.Health, 2000f, "Grab pull arrival must deal damage");
            Assert.IsTrue(victim.IsStunned, "Victim must have brief landing stun");
        }

        [Test]
        public void OpenZipperD_ExitE_RespectsComboProtectionAndDispel()
        {
            var sim = new Simulation();
            sim.Wtf = true;
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 330f, Loadouts.Ikki);
            var d = BrunoD.Of(bruno);

            SummonStandViaD(sim, bruno, new Vector2(40f, 0f));
            bruno.Position = new Vector2(320f, 0f);
            SummonStandViaD(sim, bruno, new Vector2(400f, 0f));
            var z1 = d.GetPortal(0);
            var z2 = d.GetPortal(1);

            // 1. Reaction Charm active stun-guard -> E grab must whiff cleanly!
            var charm = sim.ApplyModifier<ReactionCharmModifier>(enemy, enemy, 4.0f);
            charm.StunGuardActive = true;
            bruno.Position = z1.Position;
            EnterZipperUntilHidden(sim, bruno, z1);
            sim.Apply(bruno, Order.Aim(z2.Position));
            sim.Apply(bruno, Order.Cast(5, z2.Position));
            for (int i = 0; i < TestTime.Ticks(0.32f); i++) sim.Step();
            Assert.AreEqual(BrunoZipperPhase.Exiting, d.Phase, "E must whiff against ReactionCharm stun-guard");
            Assert.AreEqual(-1, d.GrabVictimId);
            Assert.Less(Vector2.Distance(enemy.Position, z2.Position), 20f, "Guarded enemy must not be moved");

            // 2. Basic debuff dispel mid-GrabPulling releases victim immediately without teleporting to entry!
            for (int i = 0; i < TestTime.Ticks(6.0f); i++) sim.Step();
            enemy.Position = z2.Position;
            bruno.Position = z1.Position;
            EnterZipperUntilHidden(sim, bruno, z1);
            sim.Apply(bruno, Order.Aim(z2.Position));
            sim.Apply(bruno, Order.Cast(5, z2.Position));
            for (int i = 0; i < TestTime.Ticks(0.28f); i++) sim.Step();
            Assert.AreEqual(BrunoZipperPhase.GrabPulling, d.Phase);
            sim.Dispel(enemy, strong: false, buffs: false, debuffs: true);
            sim.Step();
            Assert.IsNull(BrunoZipperGrabModifier.Of(enemy), "Basic debuff dispel must remove BrunoZipperGrabModifier");
            Assert.AreEqual(BrunoZipperPhase.Exiting, d.Phase, "Dispelled victim must abort pull into emergence");
            Assert.Less(Vector2.Distance(enemy.Position, z2.Position), 60f, "Dispelled victim must stay near exit portal z2");
        }

        [Test]
        public void StandAutoAttack_WhenActiveStandAttacksInsteadOfBruno_AndRespectsStun()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(160f, 0f), 2000f, 330f, Loadouts.Ikki);
            var ctrl = BrunoStandController.Of(bruno);

            // 1. Stand inactive -> Bruno performs his own auto-attack!
            Assert.IsNull(ctrl.GetActiveStand(sim));
            sim.Apply(bruno, Order.AttackUnit(enemy.Id, enemy.Position));
            sim.Step();
            long brunoOwnAttackTick = bruno.LastAttackTick;
            Assert.GreaterOrEqual(brunoOwnAttackTick, 0, "Bruno must swing himself when Stand is inactive");
            for (int i = 0; i < TestTime.Ticks(0.45f); i++) sim.Step();
            Assert.Less(enemy.Health, 2000f, "Bruno basic attack must land damage at HeroAttackPoint");

            // Wait out basic attack cooldown and summon Sticky Fingers!
            for (int i = 0; i < TestTime.Ticks(1.3f); i++) sim.Step();
            SummonStandViaD(sim, bruno, new Vector2(80f, 0f));
            var stand = ctrl.GetActiveStand(sim);
            Assert.IsNotNull(stand);
            // Place enemy at 280 u (beyond Bruno's 200 u melee reach, inside Stand's 340 u auto-attack reach).
            enemy.Position = new Vector2(280f, 0f);
            float hpBeforeStandAtk = enemy.Health;
            long brunoTickBefore = bruno.LastAttackTick;

            // 2. Stand active -> Sticky Fingers attacks instead of Bruno!
            sim.Apply(bruno, Order.AttackUnit(enemy.Id, enemy.Position));
            sim.Step();
            Assert.AreEqual(brunoTickBefore, bruno.LastAttackTick, "Bruno must NOT swing himself while Stand is active");
            Assert.Greater(stand.LastAttackTick, brunoTickBefore, "Active Stand must perform the auto-attack swing");
            Assert.Greater(stand.AttackSwingRemaining, 0f, "Stand must hold AttackSwingRemaining so glide never cancels its punch clip");

            // Snapshot round-trip must preserve Stand's LastAttackTick & AttackSwingRemaining so client View triggers Sticky Fingers' attack clips!
            var mirror = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                    sim.WriteState(w);
                ms.Position = 0;
                using (var r = new BinaryReader(ms))
                    mirror.ReadState(r);
            }
            var mirrorStand = mirror.GetUnit(stand.Id);
            Assert.AreEqual(stand.LastAttackTick, mirrorStand.LastAttackTick, "Snapshot must replicate Stand LastAttackTick for attack clips");
            Assert.Greater(mirrorStand.AttackSwingRemaining, 0f, "Snapshot must replicate Stand AttackSwingRemaining");

            for (int i = 0; i < TestTime.Ticks(0.45f); i++) sim.Step();
            Assert.Less(enemy.Health, hpBeforeStandAtk, "Stand auto-attack must deal damage");
            Assert.LessOrEqual(Vector2.Distance(bruno.Position, stand.Position), ctrl.LeashRange + 1f, "Stand must stay inside 500 u leash");

            // 3. Stun Stand -> Stand cannot auto-attack and Bruno does not take over mid-active-Stand!
            for (int i = 0; i < TestTime.Ticks(1.3f); i++) sim.Step();
            sim.ApplyModifier<StunModifier>(stand, enemy, 1.5f);
            float hpWhileStunned = enemy.Health;
            long standTickWhileStunned = stand.LastAttackTick;
            long brunoTickWhileStunned = bruno.LastAttackTick;
            enemy.Position = new Vector2(150f, 0f);
            sim.Apply(bruno, Order.AttackUnit(enemy.Id, enemy.Position));
            for (int i = 0; i < TestTime.Ticks(0.6f); i++) sim.Step();
            Assert.AreEqual(standTickWhileStunned, stand.LastAttackTick, "Stunned Stand must not swing");
            Assert.AreEqual(brunoTickWhileStunned, bruno.LastAttackTick, "Bruno must not punch while active Stand is stunned");
            Assert.AreEqual(hpWhileStunned, enemy.Health, 1e-3f, "No auto-attack damage should land while Stand is stunned");
        }

        [Test]
        public void ZipperArmQ_HookPullAndOneSecondKnockup_SnapshotAndInterruptSafety()
        {
            var sim = new Simulation();
            sim.Wtf = true;
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(680f, 0f), 2000f, 330f, Loadouts.Zenitsu);
            var q = BrunoQ.Of(bruno);
            var d = BrunoD.Of(bruno);
            var ctrl = BrunoStandController.Of(bruno);
            Assert.IsNotNull(q);
            int qIdx = -1;
            for (int i = 0; i < bruno.Abilities.Count; i++)
                if (bruno.Abilities[i] == q) { qIdx = i; break; }
            Assert.AreEqual(6, qIdx);

            // 1. Cast Q with Stand inactive -> summons Sticky Fingers, fires arm projectile, hooks enemy, pulls fast, pops up for 1.0 s!
            Assert.IsNull(ctrl.GetActiveStand(sim));
            sim.Apply(bruno, Order.Cast(qIdx, enemy.Position));
            for (int i = 0; i < TestTime.Ticks(0.28f); i++) sim.Step();
            Assert.AreEqual(BrunoQPhase.Extending, q.Phase);
            Assert.IsNotNull(ctrl.GetActiveStand(sim), "Q must summon Sticky Fingers");

            // Snapshot round-trip during Extending!
            var mirror1 = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true)) sim.WriteState(w);
                ms.Position = 0;
                using (var r = new BinaryReader(ms)) mirror1.ReadState(r);
            }
            Assert.AreEqual(BrunoQPhase.Extending, BrunoQ.Of(mirror1.GetUnit(bruno.Id)).Phase);

            // Advance until hook hits enemy at 680 u (~0.28 s flight at 2100 u/s) -> Pulling phase!
            for (int i = 0; i < TestTime.Ticks(0.32f); i++)
            {
                sim.Step();
                if (q.Phase == BrunoQPhase.Pulling) break;
            }
            Assert.AreEqual(BrunoQPhase.Pulling, q.Phase, "Hook must connect and transition to Pulling");
            Assert.AreEqual(enemy.Id, q.VictimId);
            Assert.IsNotNull(BrunoZipperHookModifier.Of(enemy, bruno), "Hooked victim must receive dispellable BrunoZipperHookModifier");
            float hpAfterHit = enemy.Health;
            Assert.Less(hpAfterHit, 2000f, "Hook contact must deal initial damage");

            // Snapshot round-trip during Pulling!
            var mirror2 = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true)) sim.WriteState(w);
                ms.Position = 0;
                using (var r = new BinaryReader(ms)) mirror2.ReadState(r);
            }
            Assert.AreEqual(BrunoQPhase.Pulling, BrunoQ.Of(mirror2.GetUnit(bruno.Id)).Phase);
            Assert.IsNotNull(BrunoZipperHookModifier.Of(mirror2.GetUnit(enemy.Id)));

            // Advance through fast pull (~0.22 s at 2600 u/s) -> arrival knockup right in front of Stand for 1.0 s!
            for (int i = 0; i < TestTime.Ticks(0.35f); i++)
            {
                sim.Step();
                if (q.Phase == BrunoQPhase.None) break;
            }
            Assert.AreEqual(BrunoQPhase.None, q.Phase);
            Assert.IsNull(BrunoZipperHookModifier.Of(enemy));
            Assert.Less(enemy.Health, hpAfterHit, "Arrival launch must deal follow-up damage");
            Assert.Less(Vector2.Distance(enemy.Position, bruno.Position), 300f, "Pulled enemy must arrive right in front of Bruno/Stand");
            Assert.IsNotNull(enemy.Knockback, "Pulled enemy must be knocked up on arrival");
            Assert.GreaterOrEqual(enemy.Knockback.Duration, 0.99f, "Arrival knockup must last ~1.0 s");
            Assert.GreaterOrEqual(enemy.Knockback.Height, 290f, "Arrival knockup must visibly lift enemy");
            Assert.IsTrue(enemy.IsRooted, "Arrival knockup must root enemy for the air time");
            Assert.IsFalse(enemy.IsStunned, "Arrival knockup must NOT stun enemy — only Bruno T stuns");

            // 2. Interrupt-safety: ReactionCharm active stun-guard prevents pull & cleanly retracts arm!
            for (int i = 0; i < TestTime.Ticks(1.4f); i++) sim.Step();
            enemy.Position = new Vector2(520f, 0f);
            enemy.Health = 2000f;
            var charm = sim.ApplyModifier<ReactionCharmModifier>(enemy, enemy, 4.0f);
            charm.StunGuardActive = true;
            sim.Apply(bruno, Order.Cast(qIdx, enemy.Position));
            for (int i = 0; i < TestTime.Ticks(0.70f); i++) sim.Step();
            Assert.AreNotEqual(BrunoQPhase.Pulling, q.Phase, "ReactionCharm stun-guard must prevent pull");
            Assert.Greater(Vector2.Distance(enemy.Position, bruno.Position), 480f, "Guarded enemy must NOT be pulled");
            for (int i = 0; i < TestTime.Ticks(0.45f); i++) sim.Step();
            Assert.AreEqual(BrunoQPhase.None, q.Phase, "Arm must finish retracting");

            // 3. Interrupt-safety: Basic debuff Dispel mid-pull frees victim immediately & retracts!
            enemy.modifiers.Clear();
            enemy.Position = new Vector2(720f, 0f);
            sim.Apply(bruno, Order.Cast(qIdx, enemy.Position));
            for (int i = 0; i < TestTime.Ticks(0.75f); i++)
            {
                sim.Step();
                if (q.Phase == BrunoQPhase.Pulling) break;
            }
            Assert.AreEqual(BrunoQPhase.Pulling, q.Phase);
            sim.Dispel(enemy, strong: false, buffs: false, debuffs: true);
            sim.Step();
            Assert.AreEqual(BrunoQPhase.Retracting, q.Phase, "Basic debuff dispel mid-pull must abort pull into Retracting");
            Assert.AreEqual(-1, q.VictimId);
            for (int i = 0; i < TestTime.Ticks(0.45f); i++) sim.Step();
            Assert.AreEqual(BrunoQPhase.None, q.Phase);

            // 4. Slot override check: Q is BrunoQ outside zippers, and overrides to BrunoZipperExitQ while hidden inside a zipper!
            Assert.IsInstanceOf<BrunoQ>(sim.ActiveForm(bruno, qIdx));
            SummonStandViaD(sim, bruno, new Vector2(60f, 0f));
            var z1 = d.GetPortal(0);
            EnterZipperUntilHidden(sim, bruno, z1);
            Assert.IsInstanceOf<BrunoZipperExitQ>(sim.ActiveForm(bruno, qIdx), "Hidden inside zipper must override Q slot to BrunoZipperExitQ");
            sim.Apply(bruno, Order.Cast(qIdx, z1.Position));
            for (int i = 0; i < TestTime.Ticks(0.65f); i++) sim.Step();
            Assert.AreEqual(BrunoZipperPhase.None, d.Phase, "Casting Q slot while hidden must trigger plain exit");
            Assert.IsInstanceOf<BrunoQ>(sim.ActiveForm(bruno, qIdx), "Exiting zipper must restore BrunoQ on Q slot");
        }

        [Test]
        public void ZipperArmQ_PortalVectorCast_PullsEnemyAcrossLinkedPortals_SnapshotAndDispelSafety()
        {
            var sim = new Simulation();
            sim.Wtf = true;
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(1550f, 600f), 2000f, 330f, Loadouts.Zenitsu);
            var q = BrunoQ.Of(bruno);
            var d = BrunoD.Of(bruno);
            int qIdx = -1;
            for (int i = 0; i < bruno.Abilities.Count; i++)
                if (bruno.Abilities[i] == q) { qIdx = i; break; }
            Assert.AreEqual(6, qIdx);

            // Place Entry Portal A near Bruno at (90, 0) and linked Exit Portal B at (1550, 0) (distance 1460 <= 2000).
            SummonStandViaD(sim, bruno, new Vector2(90f, 0f));
            bruno.Position = new Vector2(1460f, 0f);
            SummonStandViaD(sim, bruno, new Vector2(1550f, 0f));
            bruno.Position = new Vector2(0f, 0f);
            for (int i = 0; i < TestTime.Ticks(0.15f); i++) sim.Step();

            Assert.AreEqual(2, d.PortalCount);
            Assert.IsTrue(d.ArePortalsLinked());
            var portalA = d.GetPortal(0);
            var portalB = d.GetPortal(1);

            // Reach & vector aim gating: active inside 450 u of Portal A, inactive far away, only engages on Portal B.
            Assert.IsTrue(q.CanVectorCast(bruno), "Bruno inside Portal A reach radius must unlock portal vector Q");
            Assert.IsTrue(q.ComputeVectorRoute(sim, bruno, portalB.Position, System.MathF.PI * 0.5f, out var hit1, out _, out var end2));
            Assert.Less(Vector2.Distance(hit1, portalB.SurfacePosition), 10f);
            Assert.Greater(end2.Y, portalB.Position.Y + 800f, "Vector route must shoot out of Portal B along +Y");
            Assert.IsFalse(q.ComputeVectorRoute(sim, bruno, new Vector2(600f, 0f), 0f, out _, out _, out _),
                "Cursor away from Portal B must not hijack normal Q");

            bruno.Position = new Vector2(-600f, 0f);
            Assert.IsFalse(q.CanVectorCast(bruno), "Bruno outside 450 u reach radius must not unlock portal vector Q");
            bruno.Position = new Vector2(0f, 0f);

            // 1. Cast portal-vector Q from Portal B straight toward +Y (enemy at (1550, 600))!
            Assert.IsTrue(sim.Apply(bruno, Order.CastVector(qIdx, portalB.Position, System.MathF.PI * 0.5f)));
            for (int i = 0; i < TestTime.Ticks(0.28f); i++) sim.Step();
            Assert.AreEqual(BrunoQPhase.Extending, q.Phase);
            Assert.IsTrue(q.ViaPortal, "Portal vector Q must launch in ViaPortal mode");
            Assert.AreEqual(portalA.Id, q.EntryPortalId);
            Assert.AreEqual(portalB.Id, q.ExitPortalId);

            // Snapshot round-trip during portal Extending!
            var mirror1 = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true)) sim.WriteState(w);
                ms.Position = 0;
                using (var r = new BinaryReader(ms)) mirror1.ReadState(r);
            }
            var mq1 = BrunoQ.Of(mirror1.GetUnit(bruno.Id));
            Assert.IsTrue(mq1.ViaPortal);
            Assert.AreEqual(portalB.Id, mq1.ExitPortalId);

            // Advance until hook hits enemy at (1550, 600) -> Pulling into Portal B -> PortalTransit!
            for (int i = 0; i < TestTime.Ticks(0.45f); i++)
            {
                sim.Step();
                if (q.Phase == BrunoQPhase.Pulling) break;
            }
            Assert.AreEqual(BrunoQPhase.Pulling, q.Phase, "Portal Q fist must connect on enemy along +Y vector");
            float hpAfterHit = enemy.Health;
            Assert.Less(hpAfterHit, 2000f);

            for (int i = 0; i < TestTime.Ticks(0.35f); i++)
            {
                sim.Step();
                if (q.Phase == BrunoQPhase.PortalTransit) break;
            }
            Assert.AreEqual(BrunoQPhase.PortalTransit, q.Phase, "Pulled enemy must enter PortalTransit upon reaching Portal B");

            // Snapshot round-trip during PortalTransit!
            var mirror2 = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true)) sim.WriteState(w);
                ms.Position = 0;
                using (var r = new BinaryReader(ms)) mirror2.ReadState(r);
            }
            Assert.AreEqual(BrunoQPhase.PortalTransit, BrunoQ.Of(mirror2.GetUnit(bruno.Id)).Phase);

            // Finish PortalTransit -> enemy teleports out of Portal A directly in front of Bruno/Stand and gets 1.0 s launch!
            for (int i = 0; i < TestTime.Ticks(0.30f); i++)
            {
                sim.Step();
                if (q.Phase == BrunoQPhase.None) break;
            }
            Assert.AreEqual(BrunoQPhase.None, q.Phase);
            Assert.Less(enemy.Health, hpAfterHit, "Portal exit arrival must deal follow-up damage");
            Assert.Less(Vector2.Distance(enemy.Position, bruno.Position), 320f, "Enemy must be pulled through portals right to Bruno/Stand");
            Assert.Greater(enemy.LastTeleportTick, 0, "Portal emergence must stamp LastTeleportTick to prevent cross-map visual slide");
            Assert.IsNotNull(enemy.Knockback, "Pulled enemy must be knocked up on emergence from Portal A");
            Assert.GreaterOrEqual(enemy.Knockback.Duration, 0.99f);
            Assert.IsTrue(enemy.IsRooted);
            Assert.IsFalse(enemy.IsStunned);

            // 2. Dispel safety during PortalTransit: dispelling enemy mid-transit keeps them at Portal B (never teleports to Bruno!).
            for (int i = 0; i < TestTime.Ticks(1.3f); i++) sim.Step();
            enemy.Position = new Vector2(1550f, 520f);
            enemy.Health = 2000f;
            Assert.IsTrue(sim.Apply(bruno, Order.CastVector(qIdx, portalB.Position, System.MathF.PI * 0.5f)));
            for (int i = 0; i < TestTime.Ticks(1.0f); i++)
            {
                sim.Step();
                if (q.Phase == BrunoQPhase.PortalTransit) break;
            }
            Assert.AreEqual(BrunoQPhase.PortalTransit, q.Phase);
            sim.Dispel(enemy, strong: false, buffs: false, debuffs: true);
            sim.Step();
            Assert.AreEqual(BrunoQPhase.None, q.Phase, "Dispel during PortalTransit must abort immediately");
            Assert.Greater(Vector2.Distance(enemy.Position, bruno.Position), 1300f, "Dispelled victim must remain safely at Portal B");
        }

        [Test]
        public void ZipperGlideW_DirectionalAutoLatch_RmbInteractSetting_MidDashKickAndReverse_SnapshotAndInterruptSafety()
        {
            var sim = new Simulation();
            sim.Wtf = true;
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(1050f, 0f), 2000f, 330f, Loadouts.Zenitsu);
            var q = BrunoQ.Of(bruno);
            var w = BrunoW.Of(bruno);
            var d = BrunoD.Of(bruno);
            Assert.IsNotNull(w);
            int qIdx = -1, wIdx = -1;
            for (int i = 0; i < bruno.Abilities.Count; i++)
            {
                if (bruno.Abilities[i] == q) qIdx = i;
                if (bruno.Abilities[i] == w) wIdx = i;
            }
            Assert.AreEqual(6, qIdx);
            Assert.AreEqual(7, wIdx);

            // W track and D portals use separate Settings toggles (Track vs Portal) so players can mix RMB and A-click independently!
            Assert.IsFalse(((IGroundZoneInteractAbility)w).UsesAttackMoveInteract(bruno));
            Assert.IsTrue(((IGroundZoneInteractAbility)w).UsesUserInteractSetting(bruno));
            Assert.AreEqual(GroundZoneInteractPreference.Track, ((IGroundZoneInteractAbility)w).UserInteractPreference(bruno));
            Assert.IsFalse(((IGroundZoneInteractAbility)d).UsesAttackMoveInteract(bruno));
            Assert.IsTrue(((IGroundZoneInteractAbility)d).UsesUserInteractSetting(bruno));
            Assert.AreEqual(GroundZoneInteractPreference.Portal, ((IGroundZoneInteractAbility)d).UserInteractPreference(bruno));
            Assert.IsFalse(w is IVectorBounceAbility, "W must use direct directional cast, not vector targeting");

            // 1. Plain directional cast W toward +X -> lays fixed-length 1050 u track from Bruno's current position and IMMEDIATELY latches & rides!
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(wIdx, new Vector2(800f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.30f); i++)
            {
                sim.Step();
                if (w.Phase == BrunoWPhase.Riding) break;
            }

            Assert.IsTrue(w.TrackActive, "W must spawn active zipper track");
            Assert.Less(Vector2.Distance(w.TrackStart, Vector2.Zero), 2f, "W track must start at Bruno's current position");
            Assert.AreEqual(1050f, Vector2.Distance(w.TrackStart, w.TrackEnd), 12f, "W track must have fixed length 1050 u");
            Assert.Greater(w.TrackRemaining, 9.5f, "W track must last 10 s");
            Assert.AreEqual(BrunoWPhase.Riding, w.Phase, "W must immediately latch and start riding on cast finish");
            Assert.IsTrue(w.TrackIsOpen, "Immediate initial ride must unzip (open) the track");
            Assert.IsTrue(w.RideForward);
            var rideKick = sim.ActiveForm(bruno, qIdx);
            var rideReverse = sim.ActiveForm(bruno, wIdx);
            Assert.IsInstanceOf<BrunoWRideKick>(rideKick, "Q must swap to RideKick mid-dash");
            Assert.IsInstanceOf<BrunoWRideReverse>(rideReverse, "W must swap to RideReverse mid-dash");
            Assert.IsTrue(rideKick.CanUseInCurrentState(sim, bruno), "Q RideKick must remain usable/lit on HUD during W dash");

            // Advance slightly along +X (past initial 0.10 s anti-double-tap grace) then press W mid-dash -> sharply reverses toward TrackStart!
            for (int i = 0; i < TestTime.Ticks(0.18f); i++) sim.Step();
            Assert.IsTrue(rideReverse.CanUseInCurrentState(sim, bruno), "W RideReverse must be usable/lit on HUD once reverse grace passes");
            float xBeforeReverse = bruno.Position.X;
            Assert.Greater(xBeforeReverse, 300f);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(wIdx, bruno.Position)), "W mid-dash must reverse immediately");
            Assert.IsFalse(rideReverse.CanUseInCurrentState(sim, bruno), "W RideReverse must dim during reverse cooldown");
            Assert.IsFalse(w.RideForward, "Reverse must flip RideForward");
            Assert.AreEqual(1, w.ReversesUsed);
            Assert.IsFalse(w.TrackIsOpen, "Reversing must toggle zipper open/closed state");

            // Snapshot round-trip during Riding!
            var mirror = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream())
            {
                using (var bw = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true)) sim.WriteState(bw);
                ms.Position = 0;
                using (var br = new BinaryReader(ms)) mirror.ReadState(br);
            }
            var mw = BrunoW.Of(mirror.GetUnit(bruno.Id));
            Assert.IsTrue(mw.TrackActive);
            Assert.AreEqual(1, mw.TrackRidesUsed);
            Assert.AreEqual(BrunoWPhase.Riding, mw.Phase);
            Assert.IsFalse(mw.RideForward);
            Assert.AreEqual(1, mw.ReversesUsed);

            // Step slightly back toward -X, place enemy behind Bruno at (x - 160, 0), and press Q mid-dash -> kicks immediately!
            for (int i = 0; i < TestTime.Ticks(0.08f); i++) sim.Step();
            Assert.Less(bruno.Position.X, xBeforeReverse - 80f, "Bruno must be dashing backward after W reverse");
            enemy.Position = new Vector2(bruno.Position.X - 160f, 0f);
            enemy.Health = 2000f;
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(qIdx, enemy.Position)), "Q mid-dash must trigger immediate forward kick");
            Assert.AreEqual(BrunoWPhase.Kicking, w.Phase);
            for (int i = 0; i < TestTime.Ticks(0.30f) && enemy.Health >= 2000f; i++) sim.Step();
            Assert.Less(enemy.Health, 2000f, "Mid-dash Q kick must damage enemy");
            Assert.IsFalse(enemy.IsStunned, "Kick knockup must NOT stun enemy — only knockup + root");
            Assert.IsTrue(enemy.IsRooted, "Kick knockup must root enemy (blocks walking & dashes)");
            Assert.IsNotNull(enemy.Knockback, "Mid-dash Q kick must launch enemy into air");
            Assert.GreaterOrEqual(enemy.Knockback.Height, 250f, "Kick must knock enemy high into the air");
            Assert.IsTrue(BrunoT.IsAirborneTarget(sim, enemy), "W/WQ kick launch must make enemy a valid BrunoT airborne target");
            for (int i = 0; i < TestTime.Ticks(0.25f); i++) sim.Step();
            Assert.AreEqual(BrunoWPhase.None, w.Phase);
            Assert.IsFalse(enemy.IsStunned, "Kick must never apply stun");
            Assert.IsTrue(enemy.IsRooted, "0.95 s kick root must remain active during air knockup");

            // 3. Reuse same track via Order.Interact (RMB by default, or A-click in Settings) after ride cooldown -> rides to far end, stops cleanly WITHOUT auto-kicking, and EXPIRES track (2-ride limit: cast + 1 ground ride)!
            for (int i = 0; i < TestTime.Ticks(1.05f); i++) sim.Step();
            Assert.IsTrue(w.TrackActive, "Track must still be standing after initial cast ride within its 10 s duration");
            Assert.AreEqual(1, w.TrackRidesUsed, "Initial cast ride must count as 1 ride");
            bruno.Position = w.TrackStart;
            enemy.modifiers.Clear();
            enemy.Knockback = null;
            enemy.Position = w.TrackEnd + new Vector2(120f, 0f);
            enemy.Health = 2000f;
            Assert.IsTrue(sim.Apply(bruno, Order.Interact(w.TrackStart + new Vector2(100f, 0f))), "Clicking W track must start 2nd ride");
            bool sawRide = false;
            bool sawKick = false;
            for (int i = 0; i < TestTime.Ticks(1.25f); i++)
            {
                sim.Step();
                if (w.Phase == BrunoWPhase.Riding) sawRide = true;
                if (w.Phase == BrunoWPhase.Kicking) sawKick = true;
                if (sawRide && w.Phase == BrunoWPhase.None) break;
            }
            Assert.IsTrue(sawRide, "Clicking W track must enter Riding phase");
            Assert.IsFalse(sawKick, "Reaching end of W track without pressing Q must NOT auto-kick");
            Assert.AreEqual(BrunoWPhase.None, w.Phase);
            Assert.IsFalse(w.TrackActive, "Track must disappear once Bruno completes the 2nd ride (cast + 1 ground ride)");
            Assert.AreEqual(0, w.TrackRidesUsed, "Expired track must reset TrackRidesUsed");
            Assert.Greater(w.RideCooldownRemaining, 0f, "Finishing W ride must start ride cooldown");
            Assert.AreEqual(2000f, enemy.Health, 1e-3f, "Passive ride end without Q must not damage enemy at far end");
            Assert.IsNull(enemy.Knockback, "Passive ride end without Q must not knock enemy back");
            Assert.IsFalse(enemy.IsStunned, "Passive ride end without Q must not stun enemy");
            for (int i = 0; i < TestTime.Ticks(1.05f); i++) sim.Step();
            Assert.IsFalse(sim.Apply(bruno, Order.Interact(w.TrackStart)), "Expired track must reject a 3rd ride");

            // 3b. Kicking off the 2nd ride immediately during Grabbing windup also consumes the 2nd ride and expires the track!
            bruno.Position = Vector2.Zero;
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(wIdx, new Vector2(800f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.30f); i++) { sim.Step(); if (w.Phase == BrunoWPhase.Riding) break; }
            for (int i = 0; i < TestTime.Ticks(1.0f); i++) { sim.Step(); if (w.Phase == BrunoWPhase.None) break; }
            for (int i = 0; i < TestTime.Ticks(1.05f); i++) sim.Step();
            Assert.IsTrue(w.TrackActive && w.TrackRidesUsed == 1);
            bruno.Position = w.TrackStart;
            Assert.IsTrue(sim.Apply(bruno, Order.Interact(w.TrackStart)));
            Assert.AreEqual(BrunoWPhase.Grabbing, w.Phase);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(qIdx, w.TrackEnd)), "Pressing Q during Grabbing on 2nd ride must kick immediately");
            Assert.AreEqual(BrunoWPhase.Kicking, w.Phase);
            Assert.IsFalse(w.TrackActive, "Kicking off during 2nd-ride Grabbing must still expire the track");
            for (int i = 0; i < TestTime.Ticks(0.50f); i++) { sim.Step(); if (w.Phase == BrunoWPhase.None) break; }

            // 4. Interrupt-safety: stunning Bruno mid-ride cancels ride WITHOUT kicking, and if it was the 2nd ride, expires the track!
            for (int i = 0; i < TestTime.Ticks(1.05f); i++) sim.Step();
            bruno.Position = Vector2.Zero;
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(wIdx, new Vector2(800f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.30f); i++) { sim.Step(); if (w.Phase == BrunoWPhase.Riding) break; }
            for (int i = 0; i < TestTime.Ticks(1.0f); i++) { sim.Step(); if (w.Phase == BrunoWPhase.None) break; }
            for (int i = 0; i < TestTime.Ticks(1.05f); i++) sim.Step();
            bruno.Position = w.TrackStart;
            Assert.IsTrue(sim.Apply(bruno, Order.Interact(w.TrackStart)));
            for (int i = 0; i < TestTime.Ticks(0.20f); i++)
            {
                sim.Step();
                if (w.Phase == BrunoWPhase.Riding) break;
            }
            Assert.AreEqual(BrunoWPhase.Riding, w.Phase);
            Assert.AreEqual(2, w.TrackRidesUsed);
            sim.ApplyModifier<StunModifier>(bruno, enemy, 0.8f);
            sim.Step();
            Assert.AreEqual(BrunoWPhase.None, w.Phase, "Stun mid-ride must cleanly cancel ride without kicking");
            Assert.IsFalse(w.TrackActive, "Getting stunned mid-2nd-ride must still expire the track");

            // 5. Slot override check: hidden inside F zipper still swaps W slot (BrunoW) -> BrunoZipperExitW!
            for (int i = 0; i < TestTime.Ticks(1.0f); i++) sim.Step();
            SummonStandViaD(sim, bruno, new Vector2(60f, 0f));
            var z1 = d.GetPortal(0);
            EnterZipperUntilHidden(sim, bruno, z1);
            Assert.IsInstanceOf<BrunoZipperExitW>(sim.ActiveForm(bruno, wIdx), "Hidden inside F zipper must override W slot to BrunoZipperExitW");
        }

        [Test]
        public void ZipperGlideW_KickKnockup_RespectsStunImmuneReactionCharmAndComboGuards()
        {
            static int IndexOfAbility(Unit u, Ability a)
            {
                for (int i = 0; i < u.Abilities.Count; i++)
                    if (u.Abilities[i] == a) return i;
                return -1;
            }

            static void StartRidingW(Simulation sim, Unit bruno, BrunoW w, int wIdx)
            {
                Assert.IsTrue(sim.Apply(bruno, Order.Cast(wIdx, new Vector2(900f, 0f))));
                for (int i = 0; i < TestTime.Ticks(0.30f); i++)
                {
                    sim.Step();
                    if (w.Phase == BrunoWPhase.Riding) break;
                }
                Assert.AreEqual(BrunoWPhase.Riding, w.Phase, "Precondition: Bruno must be riding W track");
            }

            // 1) Stun-immune cast (Billy R with Quickdraw): kick must NOT apply StunModifier or RootModifier or cancel the cast.
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var billy = sim.Spawn(1, new Vector2(180f, 0f), 2000f, 330f, Loadouts.Billy);
                Assert.IsTrue(sim.AddTalentCurrency(billy, TalentTier.Red, 1));
                Assert.IsTrue(sim.UnlockTalent(billy, BillyTalents.Quickdraw));
                var w = BrunoW.Of(bruno);
                int wIdx = IndexOfAbility(bruno, w);
                int qIdx = IndexOfAbility(bruno, BrunoQ.Of(bruno));
                var billyR = BillyR.Of(billy);
                int billyRIdx = IndexOfAbility(billy, billyR);

                StartRidingW(sim, bruno, w, wIdx);

                billy.Position = new Vector2(bruno.Position.X + 120f, 0f);
                Assert.IsTrue(sim.Apply(billy, Order.Cast(billyRIdx, bruno.Position)));
                Assert.AreSame(billyR, billy.Casting);

                Assert.IsTrue(sim.Apply(bruno, Order.Cast(qIdx, billy.Position)));
                for (int i = 0; i < TestTime.Ticks(0.10f); i++) sim.Step();

                Assert.IsFalse(billy.IsStunned, "W kick must NOT stun");
                Assert.IsFalse(billy.IsRooted, "W kick must NOT root a stun-immune cast");
            }

            // 2) Reaction Charm stun guard: kick damages but does NOT apply StunModifier or RootModifier.
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var enemy = sim.Spawn(1, new Vector2(200f, 0f), 2000f, 330f, Loadouts.Ikki);
                var charm = sim.ApplyModifier<ReactionCharmModifier>(enemy, enemy, 3.0f);
                charm.StunGuardActive = true;
                var w = BrunoW.Of(bruno);
                int wIdx = IndexOfAbility(bruno, w);
                int qIdx = IndexOfAbility(bruno, BrunoQ.Of(bruno));

                StartRidingW(sim, bruno, w, wIdx);
                enemy.Position = new Vector2(bruno.Position.X + 120f, 0f);

                Assert.IsTrue(sim.Apply(bruno, Order.Cast(qIdx, enemy.Position)));
                for (int i = 0; i < TestTime.Ticks(0.15f); i++) sim.Step();

                Assert.Less(enemy.Health, 2000f, "Kick must still deal damage through Reaction Charm");
                Assert.IsFalse(enemy.IsStunned, "W kick must NOT stun");
                Assert.IsFalse(enemy.IsRooted, "W kick root must NOT bypass Reaction Charm stun guard");
            }

            // 3) Combo-protected target: kick must NOT stun, root, or knock back.
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var enemy = sim.Spawn(1, new Vector2(200f, 0f), 2000f, 330f);
                var combo = enemy.AddAbility(new TestComboProtectedAbility());
                combo.Active = true;
                var w = BrunoW.Of(bruno);
                int wIdx = IndexOfAbility(bruno, w);
                int qIdx = IndexOfAbility(bruno, BrunoQ.Of(bruno));

                StartRidingW(sim, bruno, w, wIdx);
                enemy.Position = new Vector2(bruno.Position.X + 120f, 0f);

                Assert.IsTrue(sim.Apply(bruno, Order.Cast(qIdx, enemy.Position)));
                for (int i = 0; i < TestTime.Ticks(0.15f); i++) sim.Step();

                Assert.IsFalse(enemy.IsStunned, "W kick must NOT stun a combo-protected target");
                Assert.IsFalse(enemy.IsRooted, "W kick must NOT root a combo-protected target");
                Assert.IsNull(enemy.Knockback, "W kick must NOT knock back a combo-protected target");
            }
        }

        sealed class TestComboProtectedAbility : Ability
        {
            public override bool IsCombo => true;
            public bool Active;
            internal override bool IsComboProtectedActive(Unit caster) => Active;
            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) => Active = true;
        }

        [Test]
        public void ZipperGlideW_ClickModes_BuffersDuringCast_CoalescesQueue_PicksClosestOverlap_AndHonorsDirection()
        {
            // 1. ClientOrderQueue coalescing: Move->Interact, Interact->Interact, Interact->Stop.
            var queue = new ClientOrderQueue();
            queue.Enqueue(Order.Move(new Vector2(100f, 0f)));
            queue.Enqueue(Order.Interact(new Vector2(200f, 0f)));
            Assert.AreEqual(1, queue.PendingDiscreteCount, "Same-tick Interact must replace preceding Move");
            Assert.AreEqual(OrderKind.Interact, queue.DequeueTick().Kind);

            queue.Enqueue(Order.Interact(new Vector2(200f, 0f)));
            queue.Enqueue(Order.Interact(new Vector2(350f, 0f)));
            Assert.AreEqual(1, queue.PendingDiscreteCount, "Duplicate same-tick Interact clicks must coalesce");
            Assert.AreEqual(350f, queue.DequeueTick().Point.X, 1e-3f);

            queue.Enqueue(Order.Interact(new Vector2(200f, 0f)));
            queue.Enqueue(Order.Stop());
            Assert.AreEqual(1, queue.PendingDiscreteCount, "Same-tick Stop must cancel queued Interact");
            Assert.AreEqual(OrderKind.Stop, queue.DequeueTick().Kind);

            // 2. Setup Bruno with active W track [0..1050, y=0] and ready RideCooldown.
            var sim = new Simulation();
            sim.Wtf = true;
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var q = BrunoQ.Of(bruno);
            var w = BrunoW.Of(bruno);
            var d = BrunoD.Of(bruno);
            int qIdx = -1, wIdx = -1;
            for (int i = 0; i < bruno.Abilities.Count; i++)
            {
                if (bruno.Abilities[i] == q) qIdx = i;
                if (bruno.Abilities[i] == w) wIdx = i;
            }
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(wIdx, new Vector2(1050f, 0f))));
            for (int i = 0; i < TestTime.Ticks(1.9f); i++) sim.Step();
            Assert.IsTrue(w.TrackActive);
            Assert.AreEqual(BrunoWPhase.None, w.Phase);
            Assert.AreEqual(0f, w.RideCooldownRemaining, 1e-3f);

            // 3. Clicking W mid-cast (during non-moveable E windup) buffers Order.Interact, round-trips snapshot, and rides right after E finishes!
            var eAb = BrunoE.Of(bruno);
            int eIdx = AbilityIndex(bruno, eAb);
            bruno.Position = new Vector2(80f, 0f);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(eIdx, new Vector2(700f, 0f))));
            Assert.IsNotNull(bruno.Casting, "E cast windup must be active");
            Assert.IsTrue(sim.Apply(bruno, Order.Interact(new Vector2(680f, 0f))), "Interact click during non-moveable cast must buffer instead of being dropped");
            Assert.AreEqual(1, bruno.BufferedOrders.Count);
            Assert.AreEqual(OrderKind.Interact, bruno.BufferedOrders[0].Kind);

            var mirror = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream())
            {
                using (var bw = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true)) sim.WriteState(bw, includeHistory: false);
                ms.Position = 0;
                using (var br = new BinaryReader(ms)) mirror.ReadState(br);
            }
            Assert.AreEqual(OrderKind.Interact, mirror.GetUnit(bruno.Id).BufferedOrders[0].Kind, "Snapshot must round-trip buffered OrderKind.Interact");

            bool enteredGrabOrRide = false;
            for (int i = 0; i < TestTime.Ticks(0.95f); i++)
            {
                sim.Step();
                if (w.Phase == BrunoWPhase.Grabbing || w.Phase == BrunoWPhase.Riding) { enteredGrabOrRide = true; break; }
            }
            Assert.IsTrue(enteredGrabOrRide, "Buffered W Interact must trigger automatically once E finishes");
            for (int i = 0; i < TestTime.Ticks(1.8f); i++) sim.Step();

            // 4. Direction alternation after mid-ride WQ (incl. spam-click Approaching, Grabbing->Q, and post-tip-guard WQ):
            bruno.Position = Vector2.Zero;
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(wIdx, new Vector2(1050f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.32f); i++) sim.Step();
            Assert.AreEqual(BrunoWPhase.Riding, w.Phase);
            Assert.IsTrue(w.RideForward);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(qIdx, new Vector2(800f, 0f))), "Mid-ride WQ must kick");
            Assert.AreEqual(BrunoWPhase.Kicking, w.Phase);
            for (int i = 0; i < TestTime.Ticks(1.25f); i++) sim.Step();
            Assert.AreEqual(BrunoWPhase.None, w.Phase);
            Assert.IsTrue(w.TrackIsOpen, "Track must remain open after initial WQ");

            // Spam-clicking from outside GrabRange (Approaching) and cancelling must never clobber RideForward!
            bruno.Position = new Vector2(580f, 260f);
            Assert.IsTrue(sim.Apply(bruno, Order.Interact(new Vector2(950f, 0f))));
            Assert.IsTrue(sim.Apply(bruno, Order.Interact(new Vector2(950f, 0f))));
            Assert.AreEqual(BrunoWPhase.Approaching, w.Phase);
            Assert.IsTrue(w.RideForward, "Approaching clicks must not clobber previous RideForward");
            sim.Apply(bruno, Order.Move(new Vector2(580f, 280f)));

            // Place Bruno mid-track (t = 0.55) and click AHEAD near TrackEnd (t = 0.90) -> must alternate back End->Start and expire track on 2nd-ride Grabbing->Q!
            bruno.Position = new Vector2(580f, 0f);
            Assert.IsTrue(sim.Apply(bruno, Order.Interact(new Vector2(950f, 0f))));
            Assert.AreEqual(BrunoWPhase.Grabbing, w.Phase);
            Assert.IsFalse(w.RideForward, "Next ride after WQ must alternate back End->Start even when clicking ahead");
            Assert.IsFalse(w.TrackIsOpen, "BeginGrabbing must immediately sync TrackIsOpen with visual zipper state");
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(qIdx, Vector2.Zero)));
            Assert.AreEqual(BrunoWPhase.Kicking, w.Phase);
            Assert.IsFalse(w.TrackIsOpen, "Grabbing->Q must keep TrackIsOpen synced");
            Assert.IsFalse(w.TrackActive, "2nd ride (Grabbing->Q) must expire the W track");
            for (int i = 0; i < TestTime.Ticks(1.25f); i++) sim.Step();

            // Fresh track: after mid-ride reverse + Q kick (Ride #1 ends RideForward == false), mid-track ground ride alternates forward Start->End.
            bruno.Position = Vector2.Zero;
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(wIdx, new Vector2(1050f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.40f); i++) sim.Step();
            Assert.AreEqual(BrunoWPhase.Riding, w.Phase);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(wIdx, bruno.Position)), "Mid-ride W must reverse");
            Assert.IsFalse(w.RideForward);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(qIdx, Vector2.Zero)), "Mid-ride reverse WQ must kick");
            for (int i = 0; i < TestTime.Ticks(1.25f); i++) sim.Step();
            Assert.IsTrue(w.TrackActive);
            bruno.Position = new Vector2(520f, 0f);
            Assert.IsTrue(sim.Apply(bruno, Order.Interact(new Vector2(120f, 0f))));
            Assert.IsTrue(w.RideForward, "Next ride after reverse WQ must alternate forward Start->End");
            for (int i = 0; i < TestTime.Ticks(1.8f); i++) sim.Step();
            Assert.IsFalse(w.TrackActive, "Track must expire after completing 2nd ride");

            // Fresh track: tip guard at t<=0.15 always rides forward toward TrackEnd even after forward Ride #1.
            bruno.Position = Vector2.Zero;
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(wIdx, new Vector2(1050f, 0f))));
            for (int i = 0; i < TestTime.Ticks(1.9f); i++) sim.Step();
            Assert.IsTrue(w.TrackActive);
            bruno.Position = new Vector2(50f, 0f);
            Assert.IsTrue(sim.Apply(bruno, Order.Interact(new Vector2(20f, 0f))));
            Assert.IsTrue(w.RideForward, "At track tip (t<=0.15) must auto-ride forward toward TrackEnd");
            for (int i = 0; i < TestTime.Ticks(1.8f); i++) sim.Step();
            Assert.IsFalse(w.TrackActive, "Track must expire after completing 2nd ride");

            // 5. Overlapping F portal at (500, 100) + active W track along y=0: clicking closer to W picks W; closer to F picks F!
            bruno.Position = Vector2.Zero;
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(wIdx, new Vector2(1050f, 0f))));
            for (int i = 0; i < TestTime.Ticks(1.9f); i++) sim.Step();
            Assert.IsTrue(w.TrackActive);
            bruno.Position = new Vector2(500f, 260f);
            SummonStandViaD(sim, bruno, new Vector2(500f, 100f));
            Assert.AreEqual(1, d.PortalCount);

            // Click at (500, 10): 10 u from W track, 90 u from F portal (inside both radii!) -> must pick W!
            bruno.Position = new Vector2(500f, 320f);
            Assert.IsTrue(sim.Apply(bruno, Order.Interact(new Vector2(500f, 10f))));
            Assert.AreEqual(BrunoWPhase.Approaching, w.Phase, "Click closer to W track must pick W over overlapping F portal");
            Assert.AreEqual(BrunoZipperPhase.None, d.Phase);

            // Spam-clicking W again while Approaching keeps Approaching cleanly; then clicking closer to F switches cleanly to F!
            Assert.IsTrue(sim.Apply(bruno, Order.Interact(new Vector2(520f, 5f))));
            Assert.AreEqual(BrunoWPhase.Approaching, w.Phase);
            Assert.IsTrue(sim.Apply(bruno, Order.Interact(new Vector2(500f, 92f))));
            Assert.AreEqual(BrunoZipperPhase.Approaching, d.Phase, "Click closer to F portal must pick F over overlapping W track");
            Assert.AreEqual(BrunoWPhase.None, w.Phase, "Switching interact target to F must cancel W Approaching cleanly");

            // 6. Explicit AbilityIndex on Order.Interact overrides overlap distance (when Portals and W Track use different RMB/A-click settings) and round-trips InputPacket!
            int dIdx = AbilityIndex(bruno, d);
            // Point (500, 92) is 8 u from F portal and 92 u from W track (inside both radii): explicit wIdx must pick W, not F!
            Assert.IsTrue(sim.Apply(bruno, Order.Interact(new Vector2(500f, 92f), wIdx)));
            Assert.AreEqual(BrunoWPhase.Approaching, w.Phase, "Explicit wIdx Interact must pick W track even when closer to overlapping F portal");
            Assert.AreEqual(BrunoZipperPhase.None, d.Phase);
            // Point (500, 10) is 10 u from W track and 90 u from F portal (inside both radii): explicit dIdx must pick F, not W!
            Assert.IsTrue(sim.Apply(bruno, Order.Interact(new Vector2(500f, 10f), dIdx)));
            Assert.AreEqual(BrunoZipperPhase.Approaching, d.Phase, "Explicit dIdx Interact must pick F portal even when closer to overlapping W track");
            Assert.AreEqual(BrunoWPhase.None, w.Phase);

            var pktFrames = new[]
            {
                new InputFrame(10u, Order.Interact(new Vector2(500f, 10f))),
                new InputFrame(11u, Order.Interact(new Vector2(500f, 92f), wIdx)),
                new InputFrame(12u, Order.Interact(new Vector2(500f, 100f), Order.InteractAllyAbilityIndex)),
            };
            var pktBytes = InputPacket.Write(pktFrames);
            var decodedFrames = new System.Collections.Generic.List<InputFrame>();
            Assert.IsTrue(InputPacket.TryRead(pktBytes, decodedFrames));
            Assert.AreEqual(3, decodedFrames.Count);
            Assert.AreEqual(-1, decodedFrames[0].Order.AbilityIndex);
            Assert.AreEqual(wIdx, decodedFrames[1].Order.AbilityIndex);
            Assert.AreEqual(Order.InteractAllyAbilityIndex, decodedFrames[2].Order.AbilityIndex);
        }

        sealed class TestAoEKnockbackWallAbility : Ability
        {
            public int WallHitCount;
            public int UnitHitCount;
            internal override bool CollidesKnockbackWithUnits => true;
            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }
            protected internal override void OnKnockbackWallHit(Simulation sim, Unit caster, Unit target)
            {
                WallHitCount++;
                sim.ApplyMagicalDamage(caster, target, 100f);
            }
            protected internal override void OnKnockbackUnitHit(Simulation sim, Unit caster, Unit knocked, Unit hitUnit)
            {
                UnitHitCount++;
                sim.ApplyMagicalDamage(caster, hitUnit, 100f);
            }
        }

        [Test]
        public void Audit_SharedHealth_DebuffsBurnTremorAndZipperMarks_NeverDoubleStackOrDoubleTick()
        {
            // 1. Lei Heng AoE applying Burn + Tremor to both Bruno and Stand in one tick:
            //    must consolidate onto Bruno with 1x stacks (never 2x stacks or a duplicate Burn DoT on Stand).
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var stand = SummonStandViaD(sim, bruno, new Vector2(120f, 0f));
            var lh = sim.Spawn(1, new Vector2(220f, 0f), 2000f, 330f, Loadouts.LeiHeng);
            var lhd = LeiHengD.Of(lh);

            using (sim.BeginAbilityDamageScope(lh, 0))
            {
                lhd.ApplyBurn(sim, lh, bruno, 4);
                lhd.ApplyBurn(sim, lh, stand, 4);
                lhd.AddTremor(sim, lh, bruno, 3);
                lhd.AddTremor(sim, lh, stand, 3);
            }
            Assert.AreEqual(4, BurnModifier.Of(bruno)?.Stacks ?? 0, "Same-tick AoE Burn must stack once (4), not twice (8).");
            Assert.IsNull(BurnModifier.Of(stand), "Stand must not hold a separate Burn DoT timer.");
            Assert.AreEqual(3, TremorModifier.Of(bruno)?.Stacks ?? 0, "Same-tick AoE Tremor must stack once (3), not twice (6).");
            Assert.IsNull(TremorModifier.Of(stand), "Stand must not hold a separate Tremor pool.");

            // 2. Vespa AoE applying Tremor + Beesting Bleed to both Bruno and Stand: 1x stacks on Bruno, 0 on Stand.
            var vespa = sim.Spawn(1, new Vector2(260f, 0f), 2000f, 330f, Loadouts.Vespa);
            sim.AddTalentCurrency(vespa, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(vespa, VespaTalents.Beesting));
            bruno.modifiers.Clear();
            using (sim.BeginAbilityDamageScope(vespa, 0))
            {
                VespaD.ApplyTremor(sim, vespa, bruno, 2);
                VespaD.ApplyTremor(sim, vespa, stand, 2);
            }
            Assert.AreEqual(2, TremorModifier.Of(bruno)?.Stacks ?? 0);
            Assert.IsNull(TremorModifier.Of(stand));
            Assert.AreEqual(2, VespaBleedModifier.Of(bruno)?.Stacks ?? 0);
            Assert.IsNull(VespaBleedModifier.Of(stand));

            // 3. Mirror Bruno Yellow 3 Unzip your ass: same-tick AoE hitting both enemy Bruno and Stand applies 1 mark, not 2.
            var brunoEnemy = SpawnBruno(sim, 1, new Vector2(180f, 0f));
            sim.AddTalentCurrency(brunoEnemy, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(brunoEnemy, BrunoTalents.UnzipYourAss));
            using (sim.BeginAbilityDamageScope(brunoEnemy, 1))
            {
                BrunoZipperMarkModifier.ApplyMarks(sim, brunoEnemy, bruno, 1);
                BrunoZipperMarkModifier.ApplyMarks(sim, brunoEnemy, stand, 1);
            }
            Assert.AreEqual(1, BrunoZipperMarkModifier.TotalStacks(bruno), "Same-tick AoE must apply 1 Unzip mark, never 2.");
        }

        [Test]
        public void Audit_SharedHealth_VespaReturn_BillyR_BillyW_BillyQ_NeverExceedSoloDamage()
        {
            // 1. Vespa R2 Return from impaled Bruno flying through Stand must NOT double-hit Stand.
            var simV = new Simulation();
            var brunoV = SpawnBruno(simV, 0, Vector2.Zero);
            var standV = SummonStandViaD(simV, brunoV, new Vector2(140f, 0f));
            var vespa = simV.Spawn(1, new Vector2(460f, 0f), 2000f, 330f, Loadouts.Vespa);
            var vt = VespaT.Of(vespa);
            vt.ImpaleFromExternal(simV, vespa, brunoV, new Vector2(-1f, 0f));
            float hpBeforeV = brunoV.Health;
            vt.TriggerReturn(simV, vespa, withDamage: true);
            for (int i = 0; i < TestTime.Ticks(0.6f); i++) simV.Step();
            float soloVespaDmg = vespa.Agility * vt.ReturnDamageMultiplier;
            Assert.LessOrEqual(hpBeforeV - brunoV.Health, soloVespaDmg + 1.5f,
                "VespaT returning harpoon must not hit Sticky Fingers after direct return hit on Bruno.");

            // 2. Billy R Highnoon over both Bruno and Stand locks 1 mark and fires 1 shot (never 2).
            var simR = new Simulation();
            var brunoR = SpawnBruno(simR, 0, new Vector2(360f, 0f));
            var standR = SummonStandViaD(simR, brunoR, new Vector2(260f, 0f));
            var billyR = simR.Spawn(1, Vector2.Zero, 2000f, 330f, Loadouts.Billy);
            var hr = BillyR.Of(billyR);
            int rIdx = Loadouts.Slots(Loadouts.Billy)[5];
            Assert.IsTrue(simR.Apply(billyR, Order.Cast(rIdx, brunoR.Position)));
            for (int i = 0; i < TestTime.Ticks(0.75f); i++) simR.Step();
            Assert.AreEqual(1, hr.Marks.Count, "Highnoon must track a single mark for Bruno + Sticky Fingers.");
            Assert.AreEqual(brunoR.Id, hr.Marks[0].UnitId, "Highnoon mark must prefer Bruno when both Bruno and Stand are in cone.");
            float hpBeforeR = brunoR.Health;
            Assert.IsTrue(simR.Apply(billyR, Order.Cast(rIdx, brunoR.Position))); // Early release -> fire!
            for (int i = 0; i < TestTime.Ticks(0.45f); i++) simR.Step();
            Assert.Less(brunoR.Health, hpBeforeR, "Highnoon must deal damage to Bruno.");

            var simSoloR = new Simulation();
            var soloTarget = simSoloR.Spawn(0, new Vector2(360f, 0f), 2000f, 330f, Loadouts.Bruno);
            var billySoloR = simSoloR.Spawn(1, Vector2.Zero, 2000f, 330f, Loadouts.Billy);
            Assert.IsTrue(simSoloR.Apply(billySoloR, Order.Cast(rIdx, soloTarget.Position)));
            for (int i = 0; i < TestTime.Ticks(0.75f); i++) simSoloR.Step();
            Assert.IsTrue(simSoloR.Apply(billySoloR, Order.Cast(rIdx, soloTarget.Position)));
            for (int i = 0; i < TestTime.Ticks(0.45f); i++) simSoloR.Step();
            Assert.AreEqual(2000f - soloTarget.Health, hpBeforeR - brunoR.Health, 1.5f,
                "Highnoon against Bruno + Stand must deal at most solo damage (never 1.6x).");

            // 3. Billy Q (D-empowered auto-ricochet) hitting Bruno must NOT bounce onto his own Stand (must match solo damage).
            var simQ = new Simulation();
            var brunoQ = SpawnBruno(simQ, 0, new Vector2(300f, 0f));
            var standQ = SummonStandViaD(simQ, brunoQ, new Vector2(400f, 180f));
            var billyQ = simQ.Spawn(1, Vector2.Zero, 2000f, 330f, Loadouts.Billy);
            int dIdx = Loadouts.Slots(Loadouts.Billy)[3];
            int qIdx = Loadouts.Slots(Loadouts.Billy)[0];
            Assert.IsTrue(simQ.Apply(billyQ, Order.Cast(dIdx, Vector2.Zero)));
            float hpBeforeQ = brunoQ.Health;
            Assert.IsTrue(simQ.Apply(billyQ, Order.CastVector(qIdx, new Vector2(180f, 0f), 0f)));
            for (int i = 0; i < TestTime.Ticks(0.95f); i++) simQ.Step();
            float brunoStandDmgQ = hpBeforeQ - brunoQ.Health;

            var simSoloQ = new Simulation();
            var soloQ = simSoloQ.Spawn(0, new Vector2(300f, 0f), 2000f, 330f, Loadouts.Bruno);
            var billySoloQ = simSoloQ.Spawn(1, Vector2.Zero, 2000f, 330f, Loadouts.Billy);
            Assert.IsTrue(simSoloQ.Apply(billySoloQ, Order.Cast(dIdx, Vector2.Zero)));
            Assert.IsTrue(simSoloQ.Apply(billySoloQ, Order.CastVector(qIdx, new Vector2(180f, 0f), 0f)));
            for (int i = 0; i < TestTime.Ticks(0.95f); i++) simSoloQ.Step();
            float soloDmgQ = 2000f - soloQ.Health;
            Assert.Greater(soloDmgQ, 10f, "Setup check: Billy Q ricochet must hit solo target.");
            Assert.AreEqual(soloDmgQ, brunoStandDmgQ, 1.5f,
                "Billy Q D auto-ricochet must not chain from Bruno onto his own Sticky Fingers.");

            // 4. Billy W Shatter Shot MaxHits = 3 cap must apply across Bruno + Stand combined (never 6 pellets).
            var simW = new Simulation();
            var brunoW = SpawnBruno(simW, 0, new Vector2(340f, 0f));
            var standW = SummonStandViaD(simW, brunoW, new Vector2(280f, 20f));
            var billyW = simW.Spawn(1, Vector2.Zero, 2000f, 330f, Loadouts.Billy);
            var bw = BillyW.Of(billyW);
            int wIdx = Loadouts.Slots(Loadouts.Billy)[1];
            float hpBeforeW = brunoW.Health;
            Assert.IsTrue(simW.Apply(billyW, Order.Cast(wIdx, new Vector2(200f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.95f); i++) simW.Step();
            float max3PelletDmg = billyW.Agility * bw.PelletAgiMult * bw.MaxHits;
            Assert.LessOrEqual(hpBeforeW - brunoW.Health, max3PelletDmg + 2f,
                "Billy W Shatter Shot must cap at 3 pellets across Bruno + Sticky Fingers combined (never 6).");
        }

        [Test]
        public void Audit_SharedHealth_SelfFatePig_KnockbackPartnerSkip_AndStaggeredWallSlamDedup()
        {
            // 1. Friendly-fire / self FatePig exploding over Bruno + Stand splits 50/50 instead of 1.6x.
            var simPig = new Simulation();
            var brunoPig = SpawnBruno(simPig, 0, Vector2.Zero);
            var standPig = SummonStandViaD(simPig, brunoPig, new Vector2(60f, 0f));
            using (simPig.BeginDamageScope(-(int)ItemId.FatePig - 2))
            {
                simPig.ApplyMagicalDamage(brunoPig, brunoPig, 400f, isDirect: false);
                simPig.ApplyMagicalDamage(brunoPig, standPig, 400f, isDirect: false);
            }
            // 0.5*360 + 0.5*280 = 320 (never 360 + 280 = 640!).
            Assert.AreEqual(2000f - 320f, brunoPig.Health, 1.0f,
                "Self/friendly AoE (FatePig) hitting both Bruno and Stand must split 50/50 (320), never 1.6x (640).");

            // 2. Knockback unit collision must skip Bruno's own Stand (never self-bowl Bruno into Sticky Fingers).
            var simKb = new Simulation();
            var brunoKb = SpawnBruno(simKb, 0, Vector2.Zero);
            var standKb = SummonStandViaD(simKb, brunoKb, new Vector2(90f, 0f));
            var enemyKb = simKb.Spawn(1, new Vector2(-120f, 0f), 2000f, 330f);
            var kbAb = enemyKb.AddAbility(new TestAoEKnockbackWallAbility());

            simKb.ApplyKnockback(brunoKb, enemyKb, Vector2.UnitX, 260f, 0.25f, source: kbAb);
            for (int i = 0; i < TestTime.Ticks(0.35f); i++) simKb.Step();
            Assert.AreEqual(0, kbAb.UnitHitCount, "Knocked Bruno must never collide with his own Sticky Fingers.");
            Assert.AreEqual(2000f, brunoKb.Health, 1e-2f);

            // 3. Staggered-tick AoE knockback pushing both Stand and Bruno into a wall triggers wall slam ONCE (not 1.6x).
            const int gw = 32, gh = 32;
            const float gcell = 64f;
            var gflags = new byte[gw * gh];
            var gzones = new byte[gw * gh];
            var gheights = new float[gw * gh];
            for (int y = 0; y < gh; y++)
            {
                for (int x = 0; x < gw; x++)
                {
                    float wx = -1024f + (x + 0.5f) * gcell;
                    bool wall = wx >= 576f && wx <= 768f;
                    gflags[y * gw + x] = wall ? (byte)0 : MapNavGrid.NavWalkable;
                    gzones[y * gw + x] = MapNavGrid.ZoneArena;
                }
            }
            var nav = MapNavGrid.Create(gw, gh, gcell, -1024f, -1024f, gw, gh, gcell, gflags, gzones, gheights);
            var simW = new Simulation { Nav = nav };
            var brunoW = SpawnBruno(simW, 0, new Vector2(360f, 0f));
            var standW = SummonStandViaD(simW, brunoW, new Vector2(460f, 0f));
            var enemyW = simW.Spawn(1, new Vector2(240f, 0f), 2000f, 330f);
            var wallAb = enemyW.AddAbility(new TestAoEKnockbackWallAbility());

            // Launch both Bruno (x=360) and Stand (x=460) +320 u toward wall at x=576: Stand slams several ticks earlier than Bruno.
            simW.ApplyKnockback(brunoW, enemyW, Vector2.UnitX, 320f, 0.30f, source: wallAb);
            simW.ApplyKnockback(standW, enemyW, Vector2.UnitX, 320f, 0.30f, source: wallAb);
            for (int i = 0; i < TestTime.Ticks(0.45f); i++) simW.Step();

            Assert.AreEqual(1, wallAb.WallHitCount, "Same-cast AoE knockback pushing Stand and Bruno into a wall on staggered ticks must trigger wall-slam ONCE.");
            Assert.GreaterOrEqual(brunoW.Health, 1900f - 1e-2f, "Wall slam damage must never exceed 1x (<= 100, never 160).");
        }

        [Test]
        public void Stand_StunnedLeash_HoldsUpToMax1500ms_ThenRecallsAndResummons_AndRoundTripsSnapshot()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 2000f, 330f, Loadouts.Ikki);
            var stand = SummonStandViaD(sim, bruno, new Vector2(200f, 0f));
            var ctrl = BrunoStandController.Of(bruno);
            Assert.AreEqual(1.5f, ctrl.MaxStunnedLeashHold, 1e-3f);

            sim.ApplyModifier<StunModifier>(stand, enemy, 3.0f);
            var stunnedSpot = stand.Position;
            bruno.Position = new Vector2(-650f, 0f);

            for (int i = 0; i < TestTime.Ticks(0.70f); i++) sim.Step();
            Assert.IsTrue(stand.IsAlive, "Stunned Stand beyond leash must stay out before 1.5 s cap");
            Assert.IsTrue(ctrl.PendingRecallResummon);
            Assert.Greater(ctrl.StunnedLeashElapsed, 0.55f);
            Assert.Less(ctrl.StunnedLeashElapsed, 1.0f);
            Assert.AreEqual(stunnedSpot.X, stand.Position.X, 1e-2f);

            var mirror = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream())
            {
                using (var bw = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true)) sim.WriteState(bw, includeHistory: false);
                ms.Position = 0;
                using (var br = new BinaryReader(ms)) mirror.ReadState(br);
            }
            var mirrorCtrl = BrunoStandController.Of(mirror.GetUnit(bruno.Id));
            Assert.AreEqual(ctrl.StunnedLeashElapsed, mirrorCtrl.StunnedLeashElapsed, 1e-3f, "Snapshot must round-trip StunnedLeashElapsed");

            bool sawRecalled = false;
            for (int i = 0; i < TestTime.Ticks(0.95f); i++)
            {
                sim.Step();
                if (!stand.IsAlive) sawRecalled = true;
            }
            Assert.IsTrue(sawRecalled, "Stunned Stand beyond leash must recall at 1.5 s cap even while 3.0 s stun remains");

            for (int i = 0; i < TestTime.Ticks(0.35f); i++) sim.Step();
            var resummoned = ctrl.GetActiveStand(sim);
            Assert.IsNotNull(resummoned, "Stand must resummon in front of Bruno after 1.5 s stunned leash recall");
            Assert.IsFalse(resummoned.IsStunned, "Resummoned Stand must be free of the previous stun");
            Assert.Less(Vector2.Distance(resummoned.Position, BrunoStandController.FrontPositionOf(sim, bruno)), 50f);
        }

        [Test]
        public void Stand_MoveableCastsAndActiveSkills_AllowMoveInteractAndE_BlockOtherStandSkills_AndLockDuringT()
        {
            var sim = new Simulation { Wtf = true };
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(220f, 0f), 4000f, 330f);

            var q = BrunoQ.Of(bruno);
            var w = BrunoW.Of(bruno);
            var e = BrunoE.Of(bruno);
            var d = BrunoD.Of(bruno);
            var r = BrunoR.Of(bruno);
            var t = BrunoT.Of(bruno);
            var bar = BrunoStandBarrier.Of(bruno);
            int qIdx = AbilityIndex(bruno, q);
            int wIdx = AbilityIndex(bruno, w);
            int eIdx = AbilityIndex(bruno, e);
            int dIdx = AbilityIndex(bruno, d);
            int rIdx = AbilityIndex(bruno, r);
            int tIdx = AbilityIndex(bruno, t);
            int barIdx = AbilityIndex(bruno, bar);

            // 1. Move during F (BrunoD) cast windup without cancelling cast.
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(dIdx, new Vector2(180f, 160f))));
            Assert.AreSame(d, bruno.Casting);
            Assert.IsTrue(sim.Apply(bruno, Order.Move(new Vector2(-240f, 0f))));
            float startX = bruno.Position.X;
            for (int i = 0; i < TestTime.Ticks(0.32f); i++) sim.Step();
            Assert.Less(bruno.Position.X, startX - 40f, "Bruno must walk freely while Stand casts F");
            Assert.AreEqual(1, d.PortalCount, "Moving during F cast must not cancel portal placement");

            // 2. Move during Q cast windup without cancelling cast.
            bruno.Position = Vector2.Zero;
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(qIdx, new Vector2(0f, -450f))));
            Assert.AreSame(q, bruno.Casting);
            Assert.IsTrue(sim.Apply(bruno, Order.Move(new Vector2(-240f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.24f); i++) sim.Step();
            Assert.Less(bruno.Position.X, -30f, "Bruno must walk freely while Stand casts Q");
            Assert.AreNotEqual(BrunoQPhase.None, q.Phase, "Moving during Q cast must not cancel Zipper Arm");
            for (int i = 0; i < TestTime.Ticks(1.8f); i++) sim.Step();
            Assert.AreEqual(BrunoQPhase.None, q.Phase, "Q hook must finish retracting before laying W track");

            // 3. Lay W track first so we can test ground interaction during R.
            bruno.Position = new Vector2(0f, 0f);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(wIdx, new Vector2(0f, -900f))));
            for (int i = 0; i < TestTime.Ticks(1.9f); i++) sim.Step();
            Assert.IsTrue(w.TrackActive);
            bruno.Position = new Vector2(0f, 0f);
            enemy.Position = new Vector2(200f, 0f);

            // 4. Move during R cast windup -> R still executes and latches Barrage.
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(rIdx, enemy.Position)));
            Assert.AreSame(r, bruno.Casting);
            Assert.IsTrue(sim.Apply(bruno, Order.Move(new Vector2(0f, -180f))));
            for (int i = 0; i < TestTime.Ticks(0.45f) && r.Phase != BrunoRPhase.Barrage; i++) sim.Step();
            Assert.Less(bruno.Position.Y, -35f, "Bruno must move freely during R cast");
            Assert.AreEqual(BrunoRPhase.Barrage, r.Phase, "Stand must still latch R barrage while Bruno moves");

            // 5. While R Barrage is active: other Stand skills are blocked, Bruno moves freely, and E works while restoring R's owner shield!
            Assert.IsFalse(sim.Apply(bruno, Order.Cast(qIdx, enemy.Position)), "Q must be blocked while Stand is doing R");
            Assert.IsFalse(sim.Apply(bruno, Order.Cast(wIdx, enemy.Position)), "New W cast must be blocked while Stand is doing R");
            Assert.IsFalse(sim.Apply(bruno, Order.Cast(dIdx, new Vector2(80f, 80f))), "F must be blocked while Stand is doing R");
            Assert.IsFalse(sim.Apply(bruno, Order.Cast(barIdx, enemy.Position)), "D barrier must be blocked while Stand is doing R");

            Assert.IsTrue(sim.Apply(bruno, Order.Cast(eIdx, new Vector2(-120f, -180f))), "E must be usable while Stand executes R");
            for (int i = 0; i < TestTime.Ticks(0.58f); i++) sim.Step();
            Assert.AreEqual(BrunoRPhase.Barrage, r.Phase, "Using Bruno E must not abort Stand R barrage");
            Assert.IsFalse(e.IsDashing, "Bruno E dash should finish while R is still barraging");
            Assert.IsTrue(r.HasOwnerDefense(bruno), "Bruno R owner LVL 1 shield must be restored after Bruno E finishes");

            // 6. Interact with W track during R Barrage -> rides W without cancelling R!
            bruno.Position = new Vector2(0f, -200f);
            Assert.IsTrue(sim.Apply(bruno, Order.Interact(new Vector2(0f, -260f))), "Ground W track interact must work while Stand executes R");
            for (int i = 0; i < TestTime.Ticks(0.18f); i++) sim.Step();
            Assert.IsTrue(w.Phase == BrunoWPhase.Grabbing || w.Phase == BrunoWPhase.Riding, "Bruno must ride W track while Stand executes R");
            Assert.AreEqual(BrunoRPhase.Barrage, r.Phase, "Riding W must not abort Stand R barrage");

            // Wait for R finisher to pop enemy airborne, then verify Bruno T STILL locks Bruno's movement!
            for (int i = 0; i < TestTime.Ticks(1.5f); i++)
            {
                sim.Step();
                if (r.Phase == BrunoRPhase.None && w.Phase == BrunoWPhase.None) break;
            }
            bruno.Position = enemy.Position + new Vector2(-120f, 0f);
            sim.ApplyKnockback(enemy, bruno, Vector2.UnitX, 10f, 0.80f, 180f);
            sim.Step();
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(tIdx, enemy.Position)), "Bruno T must cast on airborne enemy");
            Assert.IsNull(bruno.Casting, "Bruno T has 0 s cast point and executes immediately");
            Assert.AreEqual(BrunoTPhase.SlamWindup, t.Phase);
            var tStartPos = bruno.Position;
            sim.Apply(bruno, Order.Move(bruno.Position + new Vector2(-400f, 0f)));
            for (int i = 0; i < TestTime.Ticks(0.20f); i++) sim.Step();
            Assert.AreEqual(tStartPos.X, bruno.Position.X, 1e-2f, "Bruno must NOT move while casting or executing T");
        }

        [Test]
        public void PortalHidden_BlocksWAndEWhileStandStunnedOrBusy_AllowsQ_UnlocksWAndEAfterRecall()
        {
            // Case A: Stand stunned within leash -> inside F portal, W & E blocked, Q allowed -> stun ends & Stand recalls -> W & E unlock!
            var simA = new Simulation { Wtf = true };
            var brunoA = SpawnBruno(simA, 0, Vector2.Zero);
            var enemyA = simA.Spawn(1, new Vector2(360f, 0f), 2000f, 330f, Loadouts.Ikki);
            var standA = SummonStandViaD(simA, brunoA, new Vector2(180f, 0f));
            var dA = BrunoD.Of(brunoA);
            var ctrlA = BrunoStandController.Of(brunoA);
            int wIdxA = AbilityIndex(brunoA, BrunoW.Of(brunoA));
            int eIdxA = AbilityIndex(brunoA, BrunoE.Of(brunoA));

            brunoA.Position = dA.GetPortal(0).Position;
            simA.ApplyModifier<StunModifier>(standA, enemyA, 0.85f);
            EnterZipperUntilHidden(simA, brunoA, dA.GetPortal(0));
            Assert.IsNotNull(ctrlA.GetActiveStand(simA), "Stunned Stand must stay outside while Bruno hides");
            Assert.IsTrue(dA.ExitQ.CanUseInCurrentState(simA, brunoA), "Plain Q exit must work without Stand");
            Assert.IsFalse(dA.ExitW.CanUseInCurrentState(simA, brunoA), "W exit must be blocked while Stand is stunned");
            Assert.IsFalse(dA.ExitE.CanUseInCurrentState(simA, brunoA), "E exit must be blocked while Stand is stunned");
            Assert.IsFalse(simA.Apply(brunoA, Order.Cast(wIdxA, dA.GetPortal(0).Position)));
            Assert.IsFalse(simA.Apply(brunoA, Order.Cast(eIdxA, dA.GetPortal(0).Position)));

            for (int i = 0; i < TestTime.Ticks(0.60f); i++) simA.Step();
            Assert.IsNull(ctrlA.GetActiveStand(simA), "Stand must recall once stun ends while Bruno sits in portal");
            Assert.AreEqual(BrunoZipperPhase.Hidden, dA.Phase);
            Assert.IsTrue(dA.ExitW.CanUseInCurrentState(simA, brunoA), "W exit must unlock once Stand recalls inside portal");
            Assert.IsTrue(dA.ExitE.CanUseInCurrentState(simA, brunoA), "E exit must unlock once Stand recalls inside portal");
            Assert.IsTrue(simA.Apply(brunoA, Order.Cast(wIdxA, dA.GetPortal(0).Position)), "W exit must execute after Stand recalls");
            Assert.AreEqual(BrunoZipperPhase.UppercutWindup, dA.Phase);

            // Case B: Stand stunned 3.0 s beyond 500 u leash while Bruno sits in F portal -> 1.5 s cap recalls Stand -> E exit unlocks!
            var simB = new Simulation { Wtf = true };
            var brunoB = SpawnBruno(simB, 0, Vector2.Zero);
            var enemyB = simB.Spawn(1, new Vector2(-650f, 0f), 2000f, 330f, Loadouts.Ikki);
            var standB = SummonStandViaD(simB, brunoB, new Vector2(180f, 0f));
            var dB = BrunoD.Of(brunoB);
            var ctrlB = BrunoStandController.Of(brunoB);
            int dIdxB = AbilityIndex(brunoB, dB);
            int eIdxB = AbilityIndex(brunoB, BrunoE.Of(brunoB));

            brunoB.Position = new Vector2(-600f, 0f);
            Assert.IsTrue(simB.Apply(brunoB, Order.Cast(dIdxB, new Vector2(-600f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.32f); i++) simB.Step();
            standB = ctrlB.GetActiveStand(simB);
            standB.Position = new Vector2(200f, 0f);
            simB.ApplyModifier<StunModifier>(standB, enemyB, 3.0f);
            EnterZipperUntilHidden(simB, brunoB, dB.GetPortal(dB.PortalCount - 1));
            Assert.IsFalse(dB.ExitE.CanUseInCurrentState(simB, brunoB));

            for (int i = 0; i < TestTime.Ticks(1.55f); i++) simB.Step();
            Assert.IsNull(ctrlB.GetActiveStand(simB), "Stunned Stand beyond leash must recall after 1.5 s while Bruno hides in portal");
            Assert.AreEqual(BrunoZipperPhase.Hidden, dB.Phase);
            Assert.IsTrue(dB.ExitE.CanUseInCurrentState(simB, brunoB), "E exit must unlock once Stand hits 1.5 s recall inside portal");
            Assert.IsTrue(simB.Apply(brunoB, Order.Cast(eIdxB, dB.GetPortal(dB.PortalCount - 1).Position)));
            Assert.AreEqual(BrunoZipperPhase.GrabWindup, dB.Phase);

            // Case C: Stand busy executing R barrage while Bruno enters F portal -> Stand finishes R & recalls -> W & E unlock!
            var simC = new Simulation { Wtf = true };
            var brunoC = SpawnBruno(simC, 0, Vector2.Zero);
            var enemyC = simC.Spawn(1, new Vector2(200f, 0f), 4000f, 330f, Loadouts.Ikki);
            var dC = BrunoD.Of(brunoC);
            var rC = BrunoR.Of(brunoC);
            var ctrlC = BrunoStandController.Of(brunoC);
            int dIdxC = AbilityIndex(brunoC, dC);
            int rIdxC = AbilityIndex(brunoC, rC);

            Assert.IsTrue(simC.Apply(brunoC, Order.Cast(dIdxC, new Vector2(-40f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.32f); i++) simC.Step();
            Assert.IsTrue(simC.Apply(brunoC, Order.Cast(rIdxC, enemyC.Position)));
            for (int i = 0; i < TestTime.Ticks(0.45f) && rC.Phase != BrunoRPhase.Barrage; i++) simC.Step();
            Assert.AreEqual(BrunoRPhase.Barrage, rC.Phase);

            EnterZipperUntilHidden(simC, brunoC, dC.GetPortal(0));
            Assert.AreEqual(BrunoRPhase.Barrage, rC.Phase, "Entering F portal must let Stand continue finishing R barrage");
            Assert.IsTrue(dC.ExitQ.CanUseInCurrentState(simC, brunoC), "Plain Q exit must work while Stand is busy with R");
            Assert.IsFalse(dC.ExitW.CanUseInCurrentState(simC, brunoC), "W exit must be blocked while Stand is busy with R");
            Assert.IsFalse(dC.ExitE.CanUseInCurrentState(simC, brunoC), "E exit must be blocked while Stand is busy with R");

            for (int i = 0; i < TestTime.Ticks(1.5f); i++) simC.Step();
            Assert.AreEqual(BrunoRPhase.None, rC.Phase, "R barrage must finish cleanly");
            Assert.IsNull(ctrlC.GetActiveStand(simC), "Stand must recall into portal right after finishing R");
            Assert.IsTrue(dC.ExitW.CanUseInCurrentState(simC, brunoC), "W exit must unlock after Stand finishes R and recalls");
            Assert.IsTrue(dC.ExitE.CanUseInCurrentState(simC, brunoC), "E exit must unlock after Stand finishes R and recalls");
        }

        [Test]
        public void ZipperGlideW_PostRideBlocksRegularQFor200ms_AllowsMidRideKick_AndRoundTripsSnapshot()
        {
            var sim = new Simulation { Wtf = true };
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var q = BrunoQ.Of(bruno);
            var w = BrunoW.Of(bruno);
            int qIdx = AbilityIndex(bruno, q);
            int wIdx = AbilityIndex(bruno, w);

            // 1. Cast W and ride cleanly to the end without pressing Q.
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(wIdx, new Vector2(1050f, 0f))));
            bool sawRiding = false;
            for (int i = 0; i < TestTime.Ticks(2.0f); i++)
            {
                sim.Step();
                if (w.Phase == BrunoWPhase.Riding) sawRiding = true;
                else if (sawRiding && w.Phase == BrunoWPhase.None) break;
            }
            Assert.IsTrue(sawRiding);
            Assert.AreEqual(BrunoWPhase.None, w.Phase);
            Assert.Greater(w.PostRideQLockoutRemaining, 0.14f, "Post-ride Q lockout must be active (~0.20 s)");

            // Snapshot must round-trip PostRideQLockoutRemaining.
            var mirror = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream())
            {
                using (var bw = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true)) sim.WriteState(bw, includeHistory: false);
                ms.Position = 0;
                using (var br = new BinaryReader(ms)) mirror.ReadState(br);
            }
            Assert.AreEqual(w.PostRideQLockoutRemaining, BrunoW.Of(mirror.GetUnit(bruno.Id)).PostRideQLockoutRemaining, 1e-3f);

            // Immediately pressing Q must be rejected and NOT buffered.
            Assert.IsFalse(sim.Apply(bruno, Order.Cast(qIdx, new Vector2(1500f, 0f))), "Regular Q must be blocked for 0.2 s after W ride");
            Assert.IsNull(bruno.Casting);
            Assert.AreEqual(0, bruno.BufferedOrders.Count, "Blocked post-ride Q must NOT buffer and fire late");

            // Step past 0.20 s lockout: Q must still not have auto-fired, and now pressing Q succeeds.
            for (int i = 0; i < TestTime.Ticks(0.24f); i++) sim.Step();
            Assert.IsNull(bruno.Casting);
            Assert.AreEqual(BrunoQPhase.None, q.Phase);
            Assert.AreEqual(0f, w.PostRideQLockoutRemaining, 1e-4f);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(qIdx, new Vector2(1500f, 0f))), "Q must work normally once 0.2 s lockout expires");
            for (int i = 0; i < TestTime.Ticks(1.2f); i++) sim.Step();

            // 2. Mid-ride Q must still immediately trigger WQ kick (unaffected by post-ride lockout).
            bruno.Position = Vector2.Zero;
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(wIdx, new Vector2(1050f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.34f); i++) sim.Step();
            Assert.AreEqual(BrunoWPhase.Riding, w.Phase);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(qIdx, new Vector2(1050f, 0f))), "Mid-ride WQ kick must still work immediately");
            Assert.AreEqual(BrunoWPhase.Kicking, w.Phase);
            Assert.AreEqual(0f, w.PostRideQLockoutRemaining, 1e-4f);
        }

        [Test]
        public void Knockups_NearWall_PreserveAirArcForBrunoT_WhileWallSlamKnockbacksStillTriggerWallHit()
        {
            const int gw = 64, gh = 64;
            const float gcell = 32f;
            var gflags = new byte[gw * gh];
            var gzones = new byte[gw * gh];
            var gheights = new float[gw * gh];
            for (int y = 0; y < gh; y++)
            {
                for (int x = 0; x < gw; x++)
                {
                    float wx = -1024f + (x + 0.5f) * gcell;
                    bool wall = wx >= 320f && wx <= 512f;
                    gflags[y * gw + x] = wall ? (byte)0 : MapNavGrid.NavWalkable;
                    gzones[y * gw + x] = MapNavGrid.ZoneArena;
                }
            }
            var nav = MapNavGrid.Create(gw, gh, gcell, -1024f, -1024f, gw, gh, gcell, gflags, gzones, gheights);
            var sim = new Simulation(isAuthority: true) { Nav = nav };

            var bruno = SpawnBruno(sim, 0, new Vector2(120f, 0f));
            var enemy = sim.Spawn(1, new Vector2(280f, 0f), 2000f, 330f);
            sim.Step();

            var q = BrunoQ.Of(bruno);
            var w = BrunoW.Of(bruno);
            var r = BrunoR.Of(bruno);
            var d = BrunoD.Of(bruno);
            var t = BrunoT.Of(bruno);
            int tIdx = AbilityIndex(bruno, t);
            Assert.IsTrue(q.PreservesAirArcOnWallHit && w.PreservesAirArcOnWallHit && r.PreservesAirArcOnWallHit
                && d.PreservesAirArcOnWallHit && d.ExitW.PreservesAirArcOnWallHit && d.ExitE.PreservesAirArcOnWallHit
                && t.ArrivederciForm.PreservesAirArcOnWallHit);

            // Launch enemy directly into the wall at x=320 with BrunoQ's knockup: horizontal motion clamps at the wall,
            // while the vertical arc stays alive for the full duration so Bruno T can catch them.
            sim.ApplyKnockback(enemy, bruno, Vector2.UnitX, q.KnockupDistance, q.KnockupDuration, q.KnockupHeight, isDirect: true, source: q);
            Assert.IsNotNull(enemy.Knockback);

            for (int i = 0; i < TestTime.Ticks(0.35f); i++) sim.Step();
            Assert.IsNotNull(enemy.Knockback, "Bruno knockup hitting a wall must NOT cancel the vertical arc");
            Assert.Less(enemy.Position.X, 320f, "Enemy must stay clamped on the walkable side of the wall");
            Assert.Greater(enemy.Knockback.CurrentHeight, 150f, "Vertical arc must remain high mid-flight");
            Assert.IsTrue(BrunoT.IsAirborneTarget(sim, enemy), "Bruno T must still recognize the wall-clamped target as airborne");

            // Snapshot mid-air round-trip preserves clamped Start/End and live arc.
            var mirror = new Simulation(isAuthority: false) { Nav = nav };
            using (var ms = new MemoryStream())
            {
                using (var bw = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true)) sim.WriteState(bw, includeHistory: false);
                ms.Position = 0;
                using (var br = new BinaryReader(ms)) mirror.ReadState(br);
            }
            var mirrorEnemy = mirror.GetUnit(enemy.Id);
            Assert.IsNotNull(mirrorEnemy.Knockback);
            Assert.AreEqual(enemy.Knockback.Start, mirrorEnemy.Knockback.Start);
            Assert.AreEqual(enemy.Knockback.End, mirrorEnemy.Knockback.End);
            Assert.AreEqual(enemy.Knockback.CurrentHeight, mirrorEnemy.Knockback.CurrentHeight, 1e-2f);

            // Bruno T can immediately grab the wall-clamped airborne target.
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(tIdx, enemy.Position)), "Bruno T must be able to grab an enemy knocked up against a wall");
            for (int i = 0; i < TestTime.Ticks(0.15f); i++) sim.Step();
            Assert.AreNotEqual(BrunoTPhase.None, t.Phase, "Bruno T must enter slam sequence on wall-clamped airborne enemy");

            // Non-Bruno wall-slam knockback (with height > 0) must still abort on wall hit and fire OnKnockbackWallHit.
            var wallSlamCaster = sim.Spawn(0, new Vector2(120f, 300f), 2000f, 330f);
            var wallSlamVictim = sim.Spawn(1, new Vector2(280f, 300f), 2000f, 330f);
            var wallAb = wallSlamCaster.AddAbility(new TestAoEKnockbackWallAbility());
            sim.ApplyKnockback(wallSlamVictim, wallSlamCaster, Vector2.UnitX, 240f, 0.80f, height: 220f, isDirect: true, source: wallAb);
            for (int i = 0; i < TestTime.Ticks(0.30f); i++) sim.Step();
            Assert.AreEqual(1, wallAb.WallHitCount, "Wall-slam abilities must still abort knockback and trigger OnKnockbackWallHit");
            Assert.IsNull(wallSlamVictim.Knockback, "Wall-slam victim knockback must end on wall hit");
        }

        [Test]
        public void ZipperGlideW_PassesSmallPropsLikeOtherDashes_StopsAtSolidWall_AndQPassesWalls()
        {
            const int gw = 80, gh = 64;
            const float gcell = 32f;
            var gflags = new byte[gw * gh];
            var gzones = new byte[gw * gh];
            var gheights = new float[gw * gh];
            for (int y = 0; y < gh; y++)
            {
                for (int x = 0; x < gw; x++)
                {
                    float wx = -1024f + (x + 0.5f) * gcell;
                    float wy = -1024f + (y + 0.5f) * gcell;
                    // Small street prop (lamp/bench) along +X at x=[224..288], y=[-32..32]: unwalkable, NavDashPassable.
                    bool smallProp = wx >= 224f && wx <= 288f && wy >= -32f && wy <= 32f;
                    // Solid building wall along -X at x=[-384..-192], y=[-256..256]: unwalkable, NOT dash-passable.
                    bool solidWall = wx >= -384f && wx <= -192f && wy >= -256f && wy <= 256f;
                    gflags[y * gw + x] = solidWall ? (byte)0 : (smallProp ? MapNavGrid.NavDashPassable : MapNavGrid.NavWalkable);
                    gzones[y * gw + x] = MapNavGrid.ZoneArena;
                }
            }
            var nav = MapNavGrid.Create(gw, gh, gcell, -1024f, -1024f, gw, gh, gcell, gflags, gzones, gheights);
            var sim = new Simulation(isAuthority: true) { Nav = nav, Wtf = true };

            var bruno = SpawnBruno(sim, 0, new Vector2(0f, 0f));
            var enemy = sim.Spawn(1, new Vector2(-560f, 0f), 2000f, 330f);
            var w = BrunoW.Of(bruno);
            var q = BrunoQ.Of(bruno);
            int wIdx = AbilityIndex(bruno, w);
            int qIdx = AbilityIndex(bruno, q);

            // 1. Cast W east (+X) through the small prop (lamp/bench) -> track crosses prop and Bruno dashes cleanly across it!
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(wIdx, new Vector2(1200f, 0f))));
            for (int i = 0; i < TestTime.Ticks(1.1f); i++) sim.Step();

            Assert.IsTrue(w.TrackActive);
            Assert.Greater(w.TrackEnd.X, 900f, "W track must pass through small dash-passable props (lamps, benches)");
            Assert.Greater(bruno.Position.X, 900f, "Bruno must glide across small props like other dashes");
            Assert.IsTrue(nav.IsWalkablePoint(bruno.Position.X, bruno.Position.Y));

            // 2. Return to origin and cast W west (-X) toward the solid building wall at x=[-384..-192] -> track stops at wall!
            bruno.Position = Vector2.Zero;
            w.CancelActive(sim, bruno);
            w.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(wIdx, new Vector2(-1200f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.9f); i++) sim.Step();

            Assert.Greater(w.TrackEnd.X, -210f, "W track must stop at solid building wall like other dashes");
            Assert.Greater(bruno.Position.X, -210f, "Bruno must not dash through solid buildings with W");

            // 3. Cast Q west (-X) straight through the solid building wall -> Q passes through wall and hits/pulls enemy!
            bruno.Position = Vector2.Zero;
            q.CooldownRemaining = 0f;
            float enemyHpBefore = enemy.Health;
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(qIdx, enemy.Position)));
            for (int i = 0; i < TestTime.Ticks(1.2f); i++) sim.Step();

            Assert.Less(enemy.Health, enemyHpBefore, "Bruno Q must pass through solid walls and hit enemy behind them");
            Assert.Greater(enemy.Position.X, -220f, "Bruno Q must pull enemy across wall toward Sticky Fingers");
        }

        [Test]
        public void MasterWSeal_AllowedOnQRTAndMineHolds_BlockedOnlyOnPortalGrabDE()
        {
            var sim = new Simulation(isAuthority: true) { Wtf = true };
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(200f, 0f), 3000f, 330f, Loadouts.Ikki);
            var enemyMaster = sim.SpawnMaster(enemy, Loadouts.Rin);
            Assert.IsNotNull(enemyMaster);

            void AssertEscapesWithWSeal<TMod>(string label) where TMod : Modifier, new()
            {
                enemy.Position = new Vector2(200f, 0f);
                SealShortTeleport.Of(enemyMaster).CooldownRemaining = 0f;
                var mod = sim.ApplyModifier<TMod>(enemy, bruno, 2.0f, isDirect: true);
                Assert.IsNotNull(mod, label);
                Assert.IsFalse(enemy.IsTeleportLocked, $"{label} must NOT block Master W seal");
                Assert.IsTrue(sim.Apply(enemy, Order.Cast(1, new Vector2(200f, 450f)).WithMaster()),
                    $"Master W seal must be castable during {label}");
                bool stillPresent = false;
                for (int i = 0; i < enemy.Modifiers.Count; i++)
                    if (enemy.Modifiers[i] is TMod) { stillPresent = true; break; }
                Assert.IsFalse(stillPresent, $"Master W seal must dispel {label}");
                Assert.Greater(Vector2.Distance(enemy.Position, new Vector2(200f, 0f)), 250f);
            }

            AssertEscapesWithWSeal<BrunoZipperHookModifier>("Bruno Q hook");
            AssertEscapesWithWSeal<BrunoRushHoldModifier>("Bruno R rush hold");
            AssertEscapesWithWSeal<BrunoSlamHoldModifier>("Bruno T slam hold");
            AssertEscapesWithWSeal<BrunoArrivederciHoldModifier>("Bruno Arrivederci hold");
            AssertEscapesWithWSeal<BrunoZipperMineModifier>("Bruno Yellow 4 Zipper Mine");

            // D -> E portal grab MUST remain teleport-locked (blocks Master W seal).
            enemy.Position = new Vector2(200f, 0f);
            SealShortTeleport.Of(enemyMaster).CooldownRemaining = 0f;
            var grab = sim.ApplyModifier<BrunoZipperGrabModifier>(enemy, bruno, 2.0f, isDirect: true);
            Assert.IsNotNull(grab);
            Assert.IsTrue(enemy.IsTeleportLocked, "Bruno D->E portal grab must still block teleports / Master W seal");
            Assert.IsFalse(sim.Apply(enemy, Order.Cast(1, new Vector2(200f, 450f)).WithMaster()),
                "Master W seal must remain blocked during Bruno D->E portal grab");
        }

        [Test]
        public void CaptureCombos_PassThroughStickyFingers_AndCaptureBrunoBehindIt()
        {
            static int IndexOf<T>(Unit u) where T : Ability
            {
                for (int i = 0; i < u.Abilities.Count; i++)
                    if (u.Abilities[i] is T) return i;
                return -1;
            }

            // Place Sticky Fingers directly in front of Bruno (Stand at X=200, Bruno at X=360)
            // so every capture combo contacts the Stand first, passes through it, and captures Bruno behind it.
            static (Simulation sim, Unit bruno, Unit stand) SetupStandInFrontOfBruno(Vector2 brunoPos, Vector2 standPos)
            {
                var sim = new Simulation(isAuthority: true) { Wtf = true };
                var bruno = SpawnBruno(sim, 0, brunoPos);
                var stand = SummonStandViaD(sim, bruno, standPos);
                stand.Position = standPos;
                var ctrl = BrunoStandController.Of(bruno);
                ctrl.AnchorPosition = standPos;
                ctrl.AnchorOverrideRemaining = 5f;
                return (sim, bruno, stand);
            }

            var brunoInLine = new Vector2(360f, 0f);
            var standFront = new Vector2(200f, 0f);
            var aimPoint = new Vector2(520f, 0f);

            // 1) Lei Heng G: passes through Sticky Fingers and captures Bruno behind it.
            {
                var (sim, bruno, stand) = SetupStandInFrontOfBruno(brunoInLine, standFront);
                var lei = sim.Spawn(1, Vector2.Zero, 3000f, 330f, Loadouts.LeiHeng);
                var combo = LeiHengCombo.Of(lei);
                int gIdx = IndexOf<LeiHengCombo>(lei);
                Assert.GreaterOrEqual(gIdx, 0);

                Assert.IsTrue(sim.Apply(lei, Order.Cast(gIdx, aimPoint)));
                bool captured = false;
                for (int i = 0; i < TestTime.Ticks(1.5f); i++)
                {
                    sim.Step();
                    Assert.AreNotEqual(stand.Id, combo.VictimId, "Lei Heng G must never lock onto Sticky Fingers");
                    if (combo.VictimId == bruno.Id) { captured = true; break; }
                }
                Assert.IsTrue(captured, "Lei Heng G must pass through Sticky Fingers and capture Bruno behind it");
            }

            // 2) Li Shuwen G: passes through Sticky Fingers (without stopping on it) and captures Bruno behind it.
            {
                var (sim, bruno, stand) = SetupStandInFrontOfBruno(brunoInLine, standFront);
                var li = sim.Spawn(1, Vector2.Zero, 3000f, 330f, Loadouts.LiShuwen);
                var combo = LiShuwenCombo.Of(li);
                int gIdx = IndexOf<LiShuwenCombo>(li);
                Assert.GreaterOrEqual(gIdx, 0);

                Assert.IsTrue(sim.Apply(li, Order.Cast(gIdx, aimPoint)));
                bool captured = false;
                for (int i = 0; i < TestTime.Ticks(1.5f); i++)
                {
                    sim.Step();
                    Assert.AreNotEqual(stand.Id, combo.VictimId, "Li Shuwen G must never lock onto Sticky Fingers");
                    if (combo.VictimId == bruno.Id) { captured = true; break; }
                }
                Assert.IsTrue(captured, "Li Shuwen G must pass through Sticky Fingers and capture Bruno behind it");
            }

            // 3) Vespa G: harpoon flies through Sticky Fingers and captures Bruno behind it.
            {
                var (sim, bruno, stand) = SetupStandInFrontOfBruno(brunoInLine, standFront);
                var vespa = sim.Spawn(1, Vector2.Zero, 3000f, 330f, Loadouts.Vespa);
                var combo = VespaCombo.Of(vespa);
                int gIdx = IndexOf<VespaCombo>(vespa);
                Assert.GreaterOrEqual(gIdx, 0);

                Assert.IsTrue(sim.Apply(vespa, Order.Cast(gIdx, aimPoint)));
                bool captured = false;
                for (int i = 0; i < TestTime.Ticks(1.5f); i++)
                {
                    sim.Step();
                    Assert.AreNotEqual(stand.Id, combo.VictimId, "Vespa G harpoon must never lock onto Sticky Fingers");
                    if (combo.VictimId == bruno.Id) { captured = true; break; }
                }
                Assert.IsTrue(captured, "Vespa G harpoon must pass through Sticky Fingers and capture Bruno behind it");
            }

            // 4) Ricardo G: passes through Sticky Fingers and grabs Bruno behind it.
            {
                var (sim, bruno, stand) = SetupStandInFrontOfBruno(brunoInLine, standFront);
                var ricardo = sim.Spawn(1, Vector2.Zero, 3000f, 330f, Loadouts.Ricardo);
                var combo = RicardoCombo.Of(ricardo);
                int gIdx = IndexOf<RicardoCombo>(ricardo);
                Assert.GreaterOrEqual(gIdx, 0);

                Assert.IsTrue(sim.Apply(ricardo, Order.Cast(gIdx, aimPoint)));
                bool captured = false;
                for (int i = 0; i < TestTime.Ticks(1.5f); i++)
                {
                    sim.Step();
                    Assert.AreNotEqual(stand.Id, combo.VictimId, "Ricardo G must never grab Sticky Fingers");
                    if (combo.VictimId == bruno.Id) { captured = true; break; }
                }
                Assert.IsTrue(captured, "Ricardo G must pass through Sticky Fingers and grab Bruno behind it");
            }

            // 5) Bruno mirror G: passes through enemy Sticky Fingers and captures enemy Bruno behind it.
            {
                var (sim, enemyBruno, enemyStand) = SetupStandInFrontOfBruno(brunoInLine, standFront);
                var bruno = SpawnBruno(sim, 1, Vector2.Zero);
                var combo = BrunoCombo.Of(bruno);
                int gIdx = IndexOf<BrunoCombo>(bruno);
                Assert.GreaterOrEqual(gIdx, 0);

                Assert.IsTrue(sim.Apply(bruno, Order.Cast(gIdx, aimPoint)));
                bool captured = false;
                for (int i = 0; i < TestTime.Ticks(1.5f); i++)
                {
                    sim.Step();
                    Assert.AreNotEqual(enemyStand.Id, combo.VictimId, "Bruno G must never lock onto enemy Sticky Fingers");
                    if (combo.VictimId == enemyBruno.Id) { captured = true; break; }
                }
                Assert.IsTrue(captured, "Bruno G must pass through enemy Sticky Fingers and capture enemy Bruno behind it");
            }

            // 6) Off-line Bruno with Stand on-line: hitting ONLY Sticky Fingers passes right through without capturing Bruno or the Stand.
            {
                var (sim, bruno, stand) = SetupStandInFrontOfBruno(new Vector2(200f, 320f), standFront);
                var lei = sim.Spawn(1, Vector2.Zero, 3000f, 330f, Loadouts.LeiHeng);
                var combo = LeiHengCombo.Of(lei);
                int gIdx = IndexOf<LeiHengCombo>(lei);
                Assert.GreaterOrEqual(gIdx, 0);

                Assert.IsTrue(sim.Apply(lei, Order.Cast(gIdx, aimPoint)));
                for (int i = 0; i < TestTime.Ticks(1.5f); i++)
                {
                    sim.Step();
                    Assert.AreNotEqual(bruno.Id, combo.VictimId, "Lei Heng G passing through Stand must not capture off-line Bruno");
                    Assert.AreNotEqual(stand.Id, combo.VictimId, "Lei Heng G must never capture Sticky Fingers");
                }
                Assert.AreEqual(bruno.MaxHealth, bruno.Health, 0.1f, "Passing through Stand must not chip Bruno's HP");
            }
        }

        [Test]
        public void ZipperPortal_RemoveZoneOrder_RemovesFromAnyRange_AndBlocksWhileInsidePortal()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var d = BrunoD.Of(bruno);
            int dIdx = AbilityIndex(bruno, d);
            Assert.GreaterOrEqual(dIdx, 0);

            // Place two portals, then walk far away (3500 u) and remove the first portal remotely.
            var p1Pos = new Vector2(260f, 0f);
            var p2Pos = new Vector2(-260f, 0f);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(dIdx, p1Pos)));
            for (int i = 0; i < TestTime.Ticks(0.55f); i++) sim.Step();
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(dIdx, p2Pos)));
            for (int i = 0; i < TestTime.Ticks(0.55f); i++) sim.Step();
            Assert.AreEqual(2, d.PortalCount);

            int p1Id = d.GetPortal(0).Id;
            int p2Id = d.GetPortal(1).Id;
            int chargesBefore = d.Charges;

            bruno.Position = new Vector2(3800f, 0f);
            Assert.IsTrue(sim.Apply(bruno, Order.Move(new Vector2(4200f, 0f))));
            Assert.IsTrue(bruno.MoveTarget.HasValue);

            // Missing all portals does nothing.
            Assert.IsFalse(sim.Apply(bruno, Order.RemoveZone(new Vector2(1500f, 1500f))));
            Assert.AreEqual(2, d.PortalCount);

            // Round-trip wire serialization of Order.RemoveZone through InputPacket.
            var removeOrder = Order.RemoveZone(p1Pos);
            var wire = InputPacket.Write(new[] { new InputFrame(42u, removeOrder) });
            var decoded = new System.Collections.Generic.List<InputFrame>();
            Assert.IsTrue(InputPacket.TryRead(wire, decoded));
            Assert.AreEqual(1, decoded.Count);
            Assert.AreEqual(OrderKind.RemoveZone, decoded[0].Order.Kind);
            Assert.AreEqual(p1Pos.X, decoded[0].Order.Point.X, 1e-3f);
            Assert.AreEqual(p1Pos.Y, decoded[0].Order.Point.Y, 1e-3f);

            // Removing p1 from 3500+ u succeeds without spending charges or cancelling movement.
            Assert.IsTrue(sim.Apply(bruno, decoded[0].Order));
            Assert.AreEqual(1, d.PortalCount);
            Assert.AreEqual(p2Id, d.GetPortal(0).Id);
            Assert.IsFalse(d.TryGetPortalById(p1Id, out _));
            Assert.AreEqual(chargesBefore, d.Charges, "Removing a portal must not spend or refund F charges");
            Assert.IsTrue(bruno.MoveTarget.HasValue, "Remote portal removal must not interrupt Bruno's movement");

            // Removing a portal while Approaching it cancels Approaching cleanly.
            bruno.Position = new Vector2(200f, 0f);
            Assert.IsTrue(sim.Apply(bruno, Order.Interact(p2Pos)));
            Assert.AreEqual(BrunoZipperPhase.Approaching, d.Phase);
            Assert.IsTrue(sim.Apply(bruno, Order.RemoveZone(p2Pos)));
            Assert.AreEqual(0, d.PortalCount);
            Assert.AreEqual(BrunoZipperPhase.None, d.Phase);

            // Place a fresh portal, enter it, and verify removal is blocked while Entering and while Hidden.
            sim.Wtf = true;
            sim.Step();
            bruno.Position = Vector2.Zero;
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(dIdx, p1Pos)));
            for (int i = 0; i < TestTime.Ticks(0.55f); i++) sim.Step();
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(dIdx, p2Pos)));
            for (int i = 0; i < TestTime.Ticks(0.55f); i++) sim.Step();
            Assert.AreEqual(2, d.PortalCount);

            bruno.Position = p1Pos;
            Assert.IsTrue(sim.Apply(bruno, Order.Interact(p1Pos)));
            Assert.AreEqual(BrunoZipperPhase.Entering, d.Phase);
            Assert.IsFalse(sim.Apply(bruno, Order.RemoveZone(p2Pos)), "Cannot remove portals while Entering a portal");
            Assert.AreEqual(2, d.PortalCount);

            for (int i = 0; i < TestTime.Ticks(1.0f) && d.Phase != BrunoZipperPhase.Hidden; i++) sim.Step();
            Assert.AreEqual(BrunoZipperPhase.Hidden, d.Phase);
            Assert.IsFalse(sim.Apply(bruno, Order.RemoveZone(p1Pos)), "Cannot remove entry portal while Hidden inside portal");
            Assert.IsFalse(sim.Apply(bruno, Order.RemoveZone(p2Pos)), "Cannot remove other portal while Hidden inside portal");
            Assert.AreEqual(2, d.PortalCount);
        }
    }
}
