using System.IO;
using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    public sealed class ZenitsuTests
    {
        const string Data = "Assets/Data/Resources/npc/heroes/";
        static readonly Vector2 East = new Vector2(2000f, 0f);
        Simulation sim;
        Unit zenitsu;
        ZenitsuQ Q => (ZenitsuQ)zenitsu.Abilities[0];
        ZenitsuW W => (ZenitsuW)zenitsu.Abilities[2];
        ZenitsuE E => (ZenitsuE)zenitsu.Abilities[3];

        [Test]
        public void HalfE_HitsAllEnemiesWithMagicalDamageAndMinimumStun()
        {
            var first = sim.Spawn(1, new Vector2(360f, 0f), 2000f, 300f, Loadouts.Zenitsu);
            var second = sim.Spawn(1, new Vector2(840f, 0f), 2000f, 300f, Loadouts.Zenitsu);
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(3, East)));
            Run(1.155);
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(3, -East)));
            Run(0.45);
            Assert.AreEqual(1919.84375f, first.Health, 0.25f);
            Assert.AreEqual(1919.84375f, second.Health, 0.25f);
            Assert.IsTrue(first.IsStunned && second.IsStunned);
            Assert.AreEqual(0f, E.AirRemaining);
            Assert.IsTrue(ZenitsuD.Of(zenitsu).Finishing);
        }

        [Test]
        public void UnchargedE_StillStunsForMinimumDuration()
        {
            var target = sim.Spawn(1, new Vector2(160f, 0f), 2000f, 300f);
            sim.Apply(zenitsu, Order.Cast(3, East));
            sim.Apply(zenitsu, Order.Cast(3, East));
            Run(0.1);
            Assert.IsTrue(target.IsStunned);
            Assert.LessOrEqual(target.MaxStunRemaining, E.MinStunDuration + 0.01f);
            Assert.AreEqual(2000f - zenitsu.Agility * E.MinDamageMultiplier, target.Health, 0.01f);
            Assert.IsFalse(ZenitsuD.Of(zenitsu).HasMark(target.Id));
        }

        void FinishEDash()
        {
            for (int i = Ticks(2); i > 0 && zenitsu.Dash != null; i--) sim.Step();
            Assert.IsNull(zenitsu.Dash);
        }

        [Test]
        public void FullE_DragsOnlyFirstEnemy_LiftsPair_AndBurstsAtLanding()
        {
            var first = sim.Spawn(1, new Vector2(350f, 0f), 2000f, 300f);
            var second = sim.Spawn(1, new Vector2(700f, 0f), 2000f, 300f);
            sim.Apply(zenitsu, Order.Cast(3, East));
            Run(2.31);
            Run(0.1);
            Assert.AreEqual(1850.375f, first.Health, 0.01f);
            Assert.AreEqual(zenitsu.Position, first.Position);
            FinishEDash();
            Assert.IsTrue(E.Airborne);
            Assert.IsFalse(zenitsu.IsDirectOnly);
            Assert.AreEqual(new Vector2(1200f, 0f), first.Position);
            Assert.AreEqual(2000f, second.Health);
            Assert.IsFalse(sim.Apply(zenitsu, Order.Move(East)));
            Assert.IsFalse(sim.Apply(zenitsu, Order.Cast(0, East)));
            Run(ZenitsuE.RiseDuration);
            Assert.AreEqual(800f, ZenitsuE.HeightOf(sim, zenitsu), 2f);
            Assert.AreEqual(600f, ZenitsuE.HeightOf(sim, first), 2f);
            Run(0.7);
            Assert.AreEqual(1850.375f, first.Health, 0.01f);
            for (int i = Ticks(1.0); i > 0 && E.Airborne; i--) sim.Step();
            Assert.AreEqual(1700.75f, first.Health, 0.01f);
            Assert.AreEqual(0f, ZenitsuE.HeightOf(sim, zenitsu));
            Assert.AreEqual(0f, ZenitsuE.HeightOf(sim, first));
            Assert.IsFalse(E.Airborne || ZenitsuD.Of(zenitsu).Finishing);
            Assert.AreEqual(sim.Tick, E.LastLandTick);
            Assert.AreEqual(sim.Tick, ZenitsuD.Of(zenitsu).LastBurstTick);
        }

        [Test]
        public void FullE_DoesNotPullTargetBackwardsBeforeCatchingUp()
        {
            var target = sim.Spawn(1, new Vector2(350f, 80f), 2000f, 300f);
            sim.Apply(zenitsu, Order.Cast(3, East));
            Run(2.31);
            float previousX = target.Position.X;
            bool sawPreCatchHit = false;
            for (int i = Ticks(2); i > 0 && zenitsu.Dash != null; i--)
            {
                sim.Step();
                Assert.GreaterOrEqual(target.Position.X, previousX, "drag must never pull a hit enemy backwards");
                if (E.OwnTarget && zenitsu.Position.X < 350f)
                {
                    sawPreCatchHit = true;
                    Assert.AreEqual(new Vector2(350f, 80f), target.Position);
                }
                previousX = target.Position.X;
            }
            Assert.IsTrue(sawPreCatchHit, "expected contact ahead of caster within hit_radius");
            Assert.IsTrue(E.Airborne);
            Assert.AreEqual(new Vector2(1200f, 0f), target.Position);
        }

        [Test]
        public void FullE_RemoteInterpolationBlendsHeightBetweenSnapshots()
        {
            var target = sim.Spawn(1, new Vector2(350f, 0f), 2000f, 300f);
            sim.Apply(zenitsu, Order.Cast(3, East));
            Run(2.31);
            FinishEDash();

            var interp = new RemoteInterpolation();
            var heights = new System.Collections.Generic.Dictionary<long, float>();
            double start = sim.Tick * (double)Simulation.TickDt;
            for (int i = 0; i < Ticks(0.2); i++)
            {
                sim.Step();
                if (sim.Tick % SnapshotChunks.TicksPerSnapshot != 0) continue;
                heights[sim.Tick] = ZenitsuE.HeightOf(sim, target);
                interp.Record(sim, ownUnitId: zenitsu.Id, sim.Tick * (double)Simulation.TickDt);
            }
            // Advance into the middle of the rise where consecutive 30 Hz snapshots have distinct heights.
            interp.Advance(start + 0.10);
            long t0 = (long)System.Math.Floor(interp.RenderTick / SnapshotChunks.TicksPerSnapshot) * SnapshotChunks.TicksPerSnapshot;
            long t1 = t0 + SnapshotChunks.TicksPerSnapshot;
            Assert.IsTrue(heights.ContainsKey(t0) && heights.ContainsKey(t1));
            Assert.IsTrue(interp.TryGetHeight(target.Id, out float drawn));
            Assert.Greater(drawn, heights[t0] + 1f);
            Assert.Less(drawn, heights[t1] - 1f);
        }

        [Test]
        public void FullE_VisualSmoothingBlendsHeightBetweenTicks()
        {
            var target = sim.Spawn(1, new Vector2(350f, 0f), 2000f, 300f);
            var smoothing = new VisualSmoothing();
            sim.Apply(zenitsu, Order.Cast(3, East));
            Run(2.31);
            FinishEDash();
            Run(0.05);
            smoothing.OnTick(sim);
            float h0Caster = ZenitsuE.HeightOf(sim, zenitsu);
            float h0Target = ZenitsuE.HeightOf(sim, target);
            sim.Step();
            smoothing.OnTick(sim);
            float h1Caster = ZenitsuE.HeightOf(sim, zenitsu);
            float h1Target = ZenitsuE.HeightOf(sim, target);
            Assert.Greater(h1Caster, h0Caster);
            Assert.IsTrue(smoothing.TryGetHeight(zenitsu.Id, 0.5f, out float midCaster));
            Assert.IsTrue(smoothing.TryGetHeight(target.Id, 0.5f, out float midTarget));
            Assert.AreEqual((h0Caster + h1Caster) * 0.5f, midCaster, 0.01f);
            Assert.AreEqual((h0Target + h1Target) * 0.5f, midTarget, 0.01f);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FullE_ExternalStunDropsPairWithoutLandingDamage(bool duringFlight)
        {
            var target = sim.Spawn(1, new Vector2(350f, 0f), 2000f, 300f);
            sim.Apply(zenitsu, Order.Cast(3, East));
            Run(2.31);
            if (duringFlight) { FinishEDash(); Run(0.4); }
            else Run(0.1);
            sim.ApplyModifier<StunModifier>(zenitsu, target, Simulation.TickDt / 3f);
            Assert.IsFalse(sim.Apply(zenitsu, Order.Move(East)));
            if (duringFlight)
            {
                Assert.IsTrue(E.Interrupted);
                Run(0.1);
                Assert.Greater(ZenitsuE.HeightOf(sim, zenitsu), 0f);
                Assert.IsFalse(sim.Apply(zenitsu, Order.Move(East)));
            }
            Run(1);
            Assert.AreEqual(1850.375f, target.Health, 0.01f);
            Assert.AreEqual(0f, ZenitsuE.HeightOf(sim, target));
            Assert.IsFalse(E.Airborne || ZenitsuD.Of(zenitsu).Finishing);
            Assert.AreEqual(-1, ZenitsuD.Of(zenitsu).LastBurstTick);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FullE_NewerTargetMotionIsNeverPulledBack(bool duringFlight)
        {
            var target = sim.Spawn(1, new Vector2(350f, 0f), 2000f, 300f);
            sim.Apply(zenitsu, Order.Cast(3, East));
            Run(2.31);
            if (duringFlight) { FinishEDash(); Run(0.3); }
            else Run(0.1);
            sim.ApplyKnockback(target, zenitsu, Vector2.UnitY, 500f, 0.1f);
            Run(2);
            Assert.AreEqual(500f, target.Position.Y, 0.01f);
            Assert.AreEqual(duringFlight ? 1764.875f : 1850.375f, target.Health, 0.01f);
            Assert.IsFalse(E.Airborne || E.OwnTarget);
        }

        [Test]
        public void FullE_ReserveDragAndFlightReplayThroughDelayedSnapshots()
        {
            var link = new SyncTests.Link(Ticks(0.1), loadout: Loadouts.Zenitsu, remoteAt: new Vector2(400f, 0f));
            link.Tick(Order.Cast(1, East));
            for (int i = Ticks(0.65); i > 0; i--) link.Tick(Order.None);
            link.Tick(Order.Cast(3, East));
            for (int i = Ticks(0.45); i > 0; i--) link.Tick(Order.None);
            Assert.IsTrue(ZenitsuE.Of(link.Client.OwnUnit).Airborne);
            for (int i = Ticks(1.5); i > 0; i--) link.Tick(Order.None);
            Assert.AreEqual(775.5625f, link.ServerRemote.Health, 0.02f);
            Assert.AreEqual(link.ServerRemote.Health, link.ClientRemote.Health);
            Assert.AreEqual(link.ServerRemote.Position, link.ClientRemote.Position);
            Assert.AreEqual(0f, link.MaxCorrection, 0.02f);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FullE_MissOrLethalFirstHitDoesNotStartFlight(bool lethalHit)
        {
            var victim = sim.Spawn(1, new Vector2(350f, lethalHit ? 0f : 400f), 100f, 300f);
            var next = sim.Spawn(1, new Vector2(700f, lethalHit ? 0f : 400f), 2000f, 300f);
            sim.Apply(zenitsu, Order.Cast(3, East));
            Run(2.31);
            FinishEDash();
            Assert.AreEqual(!lethalHit, victim.IsAlive);
            Assert.AreEqual(2000f, next.Health);
            Assert.IsFalse(E.Airborne || E.OwnTarget || ZenitsuD.Of(zenitsu).Finishing);
            Assert.AreEqual(0f, zenitsu.LockRemaining);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FullE_DeathReleasesBothParticipantsWithoutBurst(bool casterDies)
        {
            var target = sim.Spawn(1, new Vector2(350f, 0f), 2000f, 300f);
            sim.Apply(zenitsu, Order.Cast(3, East));
            Run(2.31);
            FinishEDash();
            Run(0.4);
            sim.ApplyDamage(casterDies ? target : zenitsu, casterDies ? zenitsu : target, 10000f);
            sim.Step();
            Assert.AreEqual(0f, ZenitsuE.HeightOf(sim, zenitsu));
            Assert.AreEqual(0f, ZenitsuE.HeightOf(sim, target));
            Assert.IsFalse(E.Airborne || E.OwnTarget || ZenitsuD.Of(zenitsu).Finishing);
            Assert.AreEqual(-1, ZenitsuD.Of(zenitsu).LastBurstTick);
        }

        [Test]
        public void FullE_CasterDisplacementReleasesControlAndSurvivesSnapshotDuringNewCast()
        {
            var target = sim.Spawn(1, new Vector2(350f, 0f), 2000f, 300f);
            sim.Apply(zenitsu, Order.Cast(3, East));
            Run(2.31);
            FinishEDash();
            Run(0.3);
            sim.ApplyKnockback(zenitsu, target, Vector2.UnitY, 100f, 0.1f);
            Assert.IsFalse(E.Airborne || ZenitsuD.Of(zenitsu).Finishing);
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(0, East)));
            using (var stream = new MemoryStream())
            {
                var writer = new BinaryWriter(stream);
                sim.WriteState(writer);
                stream.Position = 0;
                var restored = new Simulation();
                restored.ReadState(new BinaryReader(stream));
                Run(2);
                for (int i = Ticks(2); i > 0; i--) restored.Step();
                Assert.AreEqual(zenitsu.Position, restored.GetUnit(zenitsu.Id).Position);
                Assert.AreEqual(target.Health, restored.GetUnit(target.Id).Health);
            }
            Assert.AreEqual(1850.375f, target.Health, 0.01f);
            Assert.AreEqual(0f, ZenitsuE.HeightOf(sim, target));
        }

        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void SetUp()
        {
            sim = new Simulation();
            zenitsu = sim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Zenitsu);
        }

        void Run(double seconds)
        {
            for (int i = Ticks(seconds); i > 0; i--) sim.Step();
        }

        [Test]
        public void HalfCharge_LocksAimAndHitsMultipleEnemiesOnce_WithMagicalDamage()
        {
            var first = sim.Spawn(1, new Vector2(360f, 0f), 2000f, 300f, Loadouts.Ikki);
            var second = sim.Spawn(1, new Vector2(840f, 0f), 2000f, 350f, Loadouts.Zenitsu);
            var ally = sim.Spawn(0, new Vector2(400f, 0f), 2000f, 300f);
            var behind = sim.Spawn(1, new Vector2(-50f, 0f), 2000f, 300f);

            // New abilities preserve Q/W/D indexes and physical keys.
            CollectionAssert.AreEqual(new[] { 0, 2, 3, 1, 4, 7, 8, 9 }, Loadouts.Slots(Loadouts.Zenitsu));
            Assert.AreEqual(11, zenitsu.Abilities.Count);
            Assert.AreEqual(57f, zenitsu.Agility);
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(0, East)));
            Assert.IsTrue(sim.Apply(zenitsu, Order.Move(-East)));
            Assert.IsNull(zenitsu.MoveTarget, "charging Q buffers move instead of moving");
            Assert.IsTrue(sim.Apply(zenitsu, Order.Stop()));
            Assert.AreEqual(0, zenitsu.BufferedOrderCount);
            Run(1.5);
            Assert.AreSame(Q, zenitsu.Casting);
            Assert.AreEqual(0f, Q.CooldownRemaining);
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(0, -East)));
            Assert.AreEqual(3050f, zenitsu.Dash.Speed, 0.03f);
            Assert.AreEqual(1, zenitsu.Dash.Params.Level);
            Assert.AreEqual(20f, Q.CooldownRemaining);
            Assert.IsFalse(zenitsu.IsDirectOnly);
            // Ikki's D slows the first second of this dash, even though the charge is already over.
            bool firstStunned = false;
            for (int i = Ticks(1.3); i > 0; i--)
            {
                sim.Step();
                if (first.IsStunned) firstStunned = true;
            }
            Assert.AreEqual(1200f, zenitsu.Position.X, 0.02f);
            Assert.AreEqual(1919.84375f, first.Health, 0.25f);
            Assert.AreEqual(1919.84375f, second.Health, 0.25f);
            Assert.IsFalse(firstStunned || second.IsStunned);
            Assert.AreEqual(2000f, ally.Health);
            Assert.AreEqual(2000f, behind.Health);
            // Wait out the order buffer before checking normal cooldown rejection.
            Run(ZenitsuD.FinisherDelay);
            Assert.IsFalse(sim.Apply(zenitsu, Order.Cast(0, East)));
        }

        [Test]
        public void NoCharge_CoversFullDistanceWithoutOneSecondClip_AndDoesNotStun()
        {
            var enemy = sim.Spawn(1, new Vector2(250f, 0f), 2000f, 300f);
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(0, East)));
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(0, East)));
            Assert.AreEqual(700f, zenitsu.Dash.Speed);
            Assert.AreEqual(1, zenitsu.Dash.Params.Level);
            Run(1.05);
            Assert.IsNotNull(zenitsu.Dash, "minimum-charge Q must not clip at 1.0 s");
            Run(0.75);
            Assert.IsNull(zenitsu.Dash);
            Assert.AreEqual(DashEnd.Completed, zenitsu.LastDashEnd);
            Assert.AreEqual(Q.Distance, zenitsu.Position.X, 0.02f);
            Assert.AreEqual(2000f - zenitsu.Agility * Q.MinDamageMultiplier, enemy.Health, 0.01f);
            Assert.IsFalse(enemy.IsStunned);
        }

        [Test]
        public void NoChargeE_CoversFullDistanceWithoutOneSecondClip()
        {
            var enemy = sim.Spawn(1, new Vector2(1150f, 0f), 2000f, 300f);
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(3, East)));
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(3, East)));
            Assert.AreEqual(700f, zenitsu.Dash.Speed);
            Assert.AreEqual(1, zenitsu.Dash.Params.Level);
            Run(1.05);
            Assert.IsNotNull(zenitsu.Dash, "minimum-charge E must not clip at 1.0 s");
            Run(0.68);
            Assert.IsNull(zenitsu.Dash);
            Assert.AreEqual(DashEnd.Completed, zenitsu.LastDashEnd);
            Assert.AreEqual(E.Distance, zenitsu.Position.X, 0.02f);
            Assert.AreEqual(2000f - zenitsu.Agility * E.MinDamageMultiplier, enemy.Health, 0.01f);
            Assert.IsTrue(enemy.IsStunned);
        }

        [Test]
        public void FullCharge_ReleasesAutomatically_WithPureDamageAndTemporaryProtection()
        {
            sim.AddTalentCurrency(zenitsu, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(zenitsu, ZenitsuTalents.LightningForm));
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 300f, Loadouts.Ikki);
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(0, East)));
            Run(3.0 - Simulation.TickDt);
            Assert.AreSame(Q, zenitsu.Casting);
            sim.Step();
            Assert.IsNull(zenitsu.Casting);
            Assert.AreEqual(5400f, zenitsu.Dash.Speed);
            Assert.AreEqual(2, zenitsu.Dash.Params.Level);
            Assert.IsFalse(zenitsu.IsDirectOnly);
            Run(1.1);
            Assert.AreEqual(2000f - zenitsu.Agility * Q.MaxDamageMultiplier, enemy.Health, 0.01f);
            Assert.IsFalse(enemy.IsStunned);
            Assert.IsFalse(zenitsu.IsDirectOnly);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void FullCharge_ClashesOnlyWithLevelTwoAndUp(int level)
        {
            var enemy = sim.Spawn(1, new Vector2(700f, 180f), 2000f, 300f);
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(0, East)));
            Run(3);
            var p = DashParams.Default(200f);
            p.Level = level;
            sim.StartDash(enemy, null, new Vector2(-1000f, 180f), 3000f, p);
            Run(0.3);
            Assert.AreEqual(level >= 2 ? DashEnd.Collide : DashEnd.Completed, zenitsu.LastDashEnd);
            Assert.AreEqual(level != 2, enemy.Dash != null);
            Assert.AreEqual(2000f, zenitsu.Health);
        }

        [Test]
        public void StunDuringCharge_RejectsRelease_RefundsChargeAndSkipsCooldown()
        {
            var enemy = sim.Spawn(1, East, 2000f, 300f);
            var d = ZenitsuD.Of(zenitsu);
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(0, East)));
            Run(0.5);
            sim.ApplyModifier<StunModifier>(zenitsu, enemy, 0.5f);
            Assert.IsFalse(sim.Apply(zenitsu, Order.Cast(0, East)));
            sim.Step();
            Assert.IsNull(zenitsu.Casting);
            Assert.IsNull(zenitsu.Dash);
            Assert.AreEqual(0f, Q.CooldownRemaining, "Zenitsu hero trait: interrupted cast must not go on cooldown.");
            Assert.AreEqual(0.5f, d.StoredCharge, 0.05f);
        }

        [Test]
        public void StoredCharge_GrantsFiveMoveSpeedPerFullChargePoint()
        {
            var d = ZenitsuD.Of(zenitsu);
            float baseMs = zenitsu.CurrentMoveSpeed;
            d.StoredCharge = 0.9f;
            Assert.AreEqual(baseMs, zenitsu.CurrentMoveSpeed, 0.01f, "Fractional charge below 1 does not grant a full stack.");
            d.StoredCharge = 4.2f;
            Assert.AreEqual(baseMs + 20f, zenitsu.CurrentMoveSpeed, 0.01f, "4 full stacks grant +20 MS.");
            d.StoredCharge = 10f;
            Assert.AreEqual(baseMs + 50f, zenitsu.CurrentMoveSpeed, 0.01f, "10 full stacks grant +50 MS.");
        }

        [Test]
        public void ChargeAndRelease_ResimulateThroughDelayedSnapshots()
        {
            var link = new SyncTests.Link(Ticks(0.1), loadout: Loadouts.Zenitsu);
            link.Tick(Order.Cast(0, East));
            for (int i = Ticks(1.5) - 1; i > 0; i--) link.Tick(Order.None);
            Assert.IsInstanceOf<ZenitsuQ>(link.Client.OwnUnit.Casting);
            link.Tick(Order.Cast(0, -East));
            for (int i = Ticks(1); i > 0; i--) link.Tick(Order.None);
            Assert.AreEqual(1200f, link.ServerUnit.Position.X, 0.02f);
            Assert.AreEqual(link.ServerUnit.Position, link.Client.OwnUnit.Position);
            Assert.AreEqual(0f, link.MaxCorrection, 0.02f);
        }

        [Test]
        public void HalfW_FixesAimAndStepSize_DamagesEachTargetOnceWithLegBonus()
        {
            var aim = new Vector2(1200f, 0f);
            var first = sim.Spawn(1, new Vector2(150f, 240f), 2000f, 350f, Loadouts.Zenitsu);
            var last = sim.Spawn(1, new Vector2(555f, -72f), 2000f, 350f, Loadouts.Zenitsu);
            var route = new Vector2[W.JumpCount(0.5f)];
            W.Route(zenitsu.Position, aim, zenitsu.Facing, route);
            CollectionAssert.AreEqual(new[] { new Vector2(200f, 320f), new Vector2(400f, -320f), new Vector2(600f, 0f) }, route);

            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(2, aim)));
            Run(1.5);
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(2, -aim)));
            Assert.AreEqual(1, zenitsu.Dash.Params.Level);
            Assert.AreEqual(route[0], zenitsu.Dash.Destination);
            Assert.IsFalse(zenitsu.IsDirectOnly);
            Run(0.48);
            Assert.AreEqual(route[2], zenitsu.Position);
            Assert.AreEqual(DashEnd.Completed, zenitsu.LastDashEnd);
            Assert.AreEqual(1948.7f, first.Health, 0.02f, "the overlap with the second leg cannot hit again");
            Assert.AreEqual(1931.6f, last.Health, 0.02f);
            Assert.IsTrue(ZenitsuD.Of(zenitsu).Finishing);
            CollectionAssert.AreEquivalent(new[] { first.Id, last.Id }, ZenitsuD.Of(zenitsu).MarkedTargets);
        }

        [Test]
        public void FullW_UsesDAndResolvesTheRealPathAcrossMultipleTurnsInATick()
        {
            sim.AddTalentCurrency(zenitsu, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(zenitsu, ZenitsuTalents.LightningForm));
            var aim = new Vector2(1200f, 0f);
            var first = sim.Spawn(1, new Vector2(200f, 320f), 2000f, 350f, Loadouts.Zenitsu);
            var last = sim.Spawn(1, new Vector2(1160f, 64f), 2000f, 350f, Loadouts.Zenitsu);
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(1, aim)));
            Run(0.4);
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(2, aim)));
            var reserve = ZenitsuD.Of(zenitsu);
            Assert.AreEqual(0f, reserve.StoredCharge);
            Assert.IsNull(zenitsu.Casting);
            Assert.IsFalse(zenitsu.IsDirectOnly);

            zenitsu.TimeScale = 60f;
            sim.Step();
            zenitsu.TimeScale = 1f;
            Assert.AreEqual(aim, zenitsu.Position);
            Assert.AreEqual(Vector2.Normalize(new Vector2(200f, -320f)), zenitsu.Facing);
            Assert.AreEqual(1905.95f, first.Health, 0.01f);
            Assert.AreEqual(1848.95f, last.Health, 0.01f);
            Assert.IsFalse(zenitsu.IsDirectOnly);
            Assert.IsTrue(reserve.Finishing);
            Run(ZenitsuD.FinisherDelay);
            Assert.AreEqual(1820.45f, first.Health, 0.01f);
            Assert.AreEqual(1763.45f, last.Health, 0.01f);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void FullW_ClashesOnTheBendOnlyWithEqualOrHigherLevel(int level)
        {
            var aim = new Vector2(1200f, 0f);
            var enemy = sim.Spawn(1, new Vector2(200f, 390f), 2000f, 300f);
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(2, aim)));
            Run(3);
            var p = DashParams.Default(120f);
            p.Level = level;
            sim.StartDash(enemy, null, enemy.Position + Vector2.UnitX * 100f, 10f, p);
            zenitsu.TimeScale = 60f;
            sim.Step();

            Assert.AreEqual(level >= 2 ? DashEnd.Collide : DashEnd.Completed, zenitsu.LastDashEnd);
            if (level >= 2)
            {
                Assert.Greater(zenitsu.Position.Y, 200f);
                Assert.AreEqual(2000f, enemy.Health);
                Assert.IsFalse(ZenitsuD.Of(zenitsu).Finishing);
            }
            Assert.AreEqual(level != 2, enemy.Dash != null);
        }

        [Test]
        public void W_ClampsItsRoute_AndInterruptionReturnsReserve()
        {
            var near = new Vector2[W.MaxJumps];
            W.Route(Vector2.Zero, Vector2.Zero, Vector2.UnitY, near);
            Assert.AreEqual(new Vector2(0f, 300f), near[near.Length - 1]);
            W.Route(Vector2.Zero, new Vector2(float.MaxValue, 0f), Vector2.UnitY, near);
            Assert.AreEqual(new Vector2(2000f, 0f), near[near.Length - 1]);
            var enemy = sim.Spawn(1, East, 2000f, 300f);
            var reserve = ZenitsuD.Of(zenitsu);
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(2, East)));
            Run(1);
            sim.ApplyModifier<StunModifier>(zenitsu, enemy, 0.2f);
            sim.Step();
            Assert.AreEqual(1f, reserve.StoredCharge, 0.001f);
            Assert.AreEqual(0f, W.CooldownRemaining, "Zenitsu hero trait: interrupted W must not go on cooldown.");
            Assert.IsNull(zenitsu.Dash);
        }

        [Test]
        public void ParriedW_ReflectsTheRemainingWaypoints()
        {
            var aim = new Vector2(1200f, 0f);
            var enemy = sim.Spawn(1, new Vector2(170f, 272f), 2000f, 300f);
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(2, aim)));
            Run(3);
            sim.ApplyDefense(enemy, enemy, 3, 2f, 360f, ParryKind.Reflect);
            for (int i = 0; i < 6 && zenitsu.Dash?.Parried != true; i++) sim.Step();
            Assert.IsTrue(zenitsu.Dash?.Parried == true);
            Assert.AreEqual(enemy.Id, zenitsu.Dash.IgnoreId);
            Assert.AreEqual(2000f, enemy.Health);

            var first = zenitsu.Dash.Destination;
            var normal = Vector2.Normalize(new Vector2(200f, 320f));
            var offset = new Vector2(400f, -320f) - zenitsu.Position;
            var second = zenitsu.Position + offset - normal * (2f * Vector2.Dot(offset, normal));
            for (int i = 0; i < 6 && zenitsu.Dash?.Destination == first; i++) sim.Step();
            Assert.IsNotNull(zenitsu.Dash);
            Assert.AreEqual(0f, Vector2.Distance(second, zenitsu.Dash.Destination), 0.02f);
        }

        [Test]
        public void W_RouteAndMarksReplayThroughDelayedSnapshots()
        {
            var aim = new Vector2(1200f, 0f);
            var link = new SyncTests.Link(Ticks(0.1), loadout: Loadouts.Zenitsu, remoteAt: new Vector2(200f, 320f));
            link.Tick(Order.Cast(1, aim));
            for (int i = Ticks(0.5); i > 0; i--) link.Tick(Order.None);
            link.Tick(Order.Cast(2, aim));
            for (int i = Ticks(1.5); i > 0; i--) link.Tick(Order.None);
            Assert.AreEqual(aim, link.ServerUnit.Position);
            Assert.AreEqual(link.ServerUnit.Position, link.Client.OwnUnit.Position);
            Assert.AreEqual(840.4890625f, link.ServerRemote.Health, 0.02f);
            Assert.AreEqual(link.ServerRemote.Health, link.ClientRemote.Health);
            Assert.AreEqual(0f, link.MaxCorrection, 0.02f);
        }

        [Test]
        public void D_RefillsOnlyOnCompletion_AndPaysForImmediateFullQ()
        {
            var d = ZenitsuD.Of(zenitsu);
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(1, East)));
            Run(0.4 - Simulation.TickDt);
            Assert.AreEqual(0f, d.StoredCharge);
            Assert.IsFalse(d.Used);
            sim.Step();
            Assert.AreEqual(3f, d.StoredCharge);
            Assert.IsTrue(d.Used);
            Assert.IsFalse(sim.Apply(zenitsu, Order.Cast(1, East)));

            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(0, East)));
            Assert.IsNull(zenitsu.Casting);
            Assert.IsTrue(ZenitsuQ.IsFullDash(zenitsu));
            Assert.AreEqual(0f, d.StoredCharge);
            Run(0.3);

            sim.Wtf = true;
            for (int i = 0; i < 4; i++)
            {
                Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(1, East)));
                Run(0.4);
            }
            Assert.AreEqual(10f, d.StoredCharge);
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(0, East)));
            Assert.AreEqual(7f, d.StoredCharge);
        }

        [Test]
        public void StunCancelsActiveD_AndInterruptedQStoresItsPartialCharge()
        {
            var enemy = sim.Spawn(1, East, 2000f, 300f);
            var d = ZenitsuD.Of(zenitsu);
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(1, East)));
            sim.ApplyModifier<StunModifier>(zenitsu, enemy, 0.2f);
            Run(0.25);
            Assert.IsFalse(d.Used);
            Assert.AreEqual(0f, d.StoredCharge);

            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(0, East)));
            Run(1.2);
            sim.ApplyModifier<StunModifier>(zenitsu, enemy, 0.2f);
            Run(0.25);
            Assert.AreEqual(1.2f, d.StoredCharge, 0.001f);
            sim.Wtf = true;
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(0, East)));
            Assert.AreEqual(1.8f, zenitsu.CastRemaining, 0.001f);
            Assert.AreEqual(0f, d.StoredCharge);
            sim.ApplyModifier<StunModifier>(zenitsu, enemy, 0.2f);
            sim.Step();
            Assert.AreEqual(1.2f, d.StoredCharge, 0.001f, "already committed reserve is refunded once");
        }

        [TestCase(0.9, false)]
        [TestCase(1.0, true)]
        public void MarksRequireOneCharge(double seconds, bool expected)
        {
            var enemy = sim.Spawn(1, new Vector2(350f, 0f), 2000f, 300f);
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(0, East)));
            Run(seconds);
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(0, East)));
            Run(0.2);
            Assert.Less(enemy.Health, 2000f);
            Assert.AreEqual(expected, ZenitsuD.Of(zenitsu).HasMark(enemy.Id));
        }

        [Test]
        public void CompletedDash_BurstsEveryMark_AndReplaysOnlyTheLastOrder()
        {
            sim.AddTalentCurrency(zenitsu, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(zenitsu, ZenitsuTalents.LightningForm));
            var d = ZenitsuD.Of(zenitsu);
            var first = sim.Spawn(1, new Vector2(350f, 0f), 2000f, 350f, Loadouts.Zenitsu);
            var second = sim.Spawn(1, new Vector2(850f, 0f), 2000f, 350f, Loadouts.Zenitsu);
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(1, Vector2.Zero)));
            Run(0.4);
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(0, East)));
            for (int i = Ticks(0.3); !d.Finishing && i > 0; i--) sim.Step();
            Assert.IsTrue(d.Used && d.Finishing);
            Assert.IsTrue(d.HasMark(first.Id) && d.HasMark(second.Id));
            Assert.AreEqual(2000f - zenitsu.Agility * Q.MaxDamageMultiplier, first.Health, 0.001f);
            Assert.AreEqual(2000f - zenitsu.Agility * Q.MaxDamageMultiplier, second.Health, 0.001f);

            Assert.IsTrue(sim.Apply(zenitsu, Order.Move(-East)));
            Assert.IsTrue(sim.Apply(zenitsu, Order.Move(East)));
            Assert.IsNull(zenitsu.MoveTarget);
            Assert.AreEqual(2, zenitsu.BufferedOrderCount);
            float hpBeforeBurst = first.Health;
            zenitsu.BaseAgility = 100f;
            Run(ZenitsuD.FinisherDelay - Simulation.TickDt);
            Assert.AreEqual(hpBeforeBurst, first.Health, 0.001f);
            sim.Step();
            Assert.AreEqual(hpBeforeBurst - 100f * d.DamageMultiplier * (1f - first.MagicResistance), first.Health, 0.001f);
            Assert.AreEqual(hpBeforeBurst - 100f * d.DamageMultiplier * (1f - second.MagicResistance), second.Health, 0.001f);
            Assert.IsFalse(first.IsStunned || second.IsStunned);
            Assert.IsFalse(d.Finishing || d.HasMark(first.Id) || d.HasMark(second.Id));
            CollectionAssert.AreEqual(new[] { first.Id, second.Id }, d.BurstTargets);
            Assert.AreEqual(-East, zenitsu.MoveTarget, "first buffered order replays on release tick");
            sim.Step();
            Assert.AreEqual(East, zenitsu.MoveTarget, "second buffered order replays next tick");
            Assert.AreEqual(0f, d.StoredCharge, "the base finisher adds no reserve without the relic");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BrokenDashOrInterruptedFinisher_ClearsMarksWithoutBurst(bool duringFinisher)
        {
            var d = ZenitsuD.Of(zenitsu);
            var enemy = sim.Spawn(1, new Vector2(350f, 0f), 2000f, 300f);
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(0, East)));
            Run(3);
            Run(duringFinisher ? 0.24 : 0.1);
            Assert.AreEqual(duringFinisher, d.Finishing);
            Assert.IsTrue(d.HasMark(enemy.Id));
            sim.ApplyModifier<StunModifier>(zenitsu, enemy, duringFinisher ? Simulation.TickDt / 3f : 0.25f);
            Run(1);
            Assert.IsFalse(d.Finishing || d.HasMark(enemy.Id));
            Assert.AreEqual(2000f - zenitsu.Agility * Q.MaxDamageMultiplier * (1f - enemy.MagicResistance), enemy.Health, 0.001f);
            Assert.AreEqual(-1, d.LastBurstTick);
        }

        [Test]
        public void BasicDispel_RemovesZenitsuDMarkAndClearsFinisher()
        {
            var d = ZenitsuD.Of(zenitsu);
            var enemy = sim.Spawn(1, new Vector2(350f, 0f), 2000f, 300f);
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(0, East)));
            Run(3);
            Run(0.24);
            Assert.IsTrue(d.Finishing && d.HasMark(enemy.Id));
            sim.Dispel(enemy, strong: false, buffs: false, debuffs: true);
            Assert.IsFalse(d.Finishing || d.HasMark(enemy.Id));
            Assert.AreEqual(0f, zenitsu.LockRemaining);
            Run(1);
            Assert.AreEqual(-1, d.LastBurstTick);
        }

        [Test]
        public void ReserveAndFinisher_ResimulateThroughDelayedSnapshots()
        {
            var link = new SyncTests.Link(Ticks(0.1), loadout: Loadouts.Zenitsu, remoteAt: new Vector2(450f, 0f));
            link.Tick(Order.Cast(1, East));
            for (int i = Ticks(0.65); i > 0; i--) link.Tick(Order.None);
            Assert.AreEqual(3f, ZenitsuD.Of(link.Client.OwnUnit).StoredCharge);
            link.Tick(Order.Cast(0, East));
            for (int i = Ticks(0.35); i > 0; i--) link.Tick(Order.None);
            Assert.IsTrue(ZenitsuD.Of(link.Client.OwnUnit).Finishing);
            link.Tick(Order.Move(East));
            for (int i = Ticks(1); i > 0; i--) link.Tick(Order.None);
            Assert.AreEqual(812.96875f, link.ServerRemote.Health, 0.001f);
            Assert.AreEqual(link.ServerRemote.Health, link.ClientRemote.Health);
            Assert.Greater(link.ServerUnit.Position.X, 1200f);
            Assert.AreEqual(0f, link.MaxCorrection, 0.02f);
        }

        [Test]
        public void RoundReset_ClearsStoredChargeUsedAndFinisher()
        {
            var s0 = new Vector2(-1000f, 0f);
            var s1 = new Vector2(1000f, 0f);
            var roundSim = new Simulation();
            var zen = roundSim.Spawn(0, s0, 2000f, 350f, Loadouts.Zenitsu);
            roundSim.Spawn(1, s1, 2000f, 350f, Loadouts.Ikki);
            roundSim.StartMatch(s0, s1, Vector2.Zero);

            var d = ZenitsuD.Of(zen);
            Assert.IsTrue(roundSim.Apply(zen, Order.Cast(1, East)));
            for (int i = Ticks(0.45); i > 0; i--) roundSim.Step();
            Assert.AreEqual(3f, d.StoredCharge, 1e-4f);
            Assert.IsTrue(d.Used);

            roundSim.RestartRound();
            Assert.AreEqual(0f, d.StoredCharge, 1e-4f, "RestartRound must clear Zenitsu D stored charge");
            Assert.IsFalse(d.Used, "RestartRound must reset once-per-round Zenitsu D usage");
            Assert.IsFalse(d.Finishing);

            // Also verify normal EndRound -> StartRound transition resets stored charge.
            Assert.IsTrue(roundSim.Apply(zen, Order.Cast(1, East)));
            for (int i = Ticks(0.45); i > 0; i--) roundSim.Step();
            Assert.AreEqual(3f, d.StoredCharge, 1e-4f);
            roundSim.EndRound(0);
            roundSim.StartRound();
            Assert.AreEqual(0f, d.StoredCharge, 1e-4f, "New round must clear Zenitsu D stored charge");
            Assert.IsFalse(d.Used);
        }

        [Test]
        public void FullE_CounteredByCapoIIII_SuppressesStunDragLiftAndMark()
        {
            var lh = sim.Spawn(1, new Vector2(200f, 0f), 5000f, 300f, Loadouts.LeiHeng);
            sim.AddTalentCurrency(lh, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.CapoIIII));
            var lhD = LeiHengD.Of(lh);
            lhD.Ammo = 0;

            int lhDSlot = lh.abilities.IndexOf(lhD);
            Assert.IsTrue(sim.Apply(lh, Order.Cast(lhDSlot, Vector2.Zero)));
            sim.Step();
            Assert.AreSame(lhD, lh.Casting);

            var d = ZenitsuD.Of(zenitsu);
            d.StoredCharge = 3.9f;
            float hpBefore = lh.Health;
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(3, East)));
            FinishEDash();

            Assert.AreEqual(hpBefore, lh.Health, 1e-3f, "Capo IIII must intercept Full E dash damage");
            Assert.IsFalse(lh.IsStunned, "Countered Zenitsu dash must not stun defender");
            Assert.IsFalse(E.OwnTarget, "Countered Full E must not drag defender");
            Assert.IsFalse(E.Airborne, "Countered Full E must not lift defender");
            Assert.IsFalse(d.HasMark(lh.Id), "Countered Zenitsu dash must not apply D mark");
            Assert.Less(lh.Position.X, 300f, "Defender must not be dragged to dash end");
        }
    }
}
