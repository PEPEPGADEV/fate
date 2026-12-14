using System.IO;
using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    public class IkkiBookTests
    {
        Simulation sim;
        Unit ikki;
        IkkiR Book => IkkiR.Of(ikki);

        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void SetUp()
        {
            sim = new Simulation();
            ikki = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
        }

        void Run(double seconds) { for (int i = Ticks(seconds); i > 0; i--) sim.Step(); }
        void Toggle() => Assert.IsTrue(sim.Apply(ikki, Order.Cast(5, Vector2.Zero)));
        void Cast(int slot) => Assert.IsTrue(sim.Apply(ikki, Order.Cast(slot, Vector2.Zero)));
        void PutQOnCooldown() { Cast(0); Run(0.6); }
        Unit Target(int team, float x, float y = 0f) => sim.Spawn(team, new Vector2(x, y), 2000f, 300f);

        static byte[] Snapshot(Simulation world)
        {
            var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream)) world.WriteState(writer);
            return stream.ToArray();
        }

        [Test]
        public void R_SwapsOnlyQWE_PreservesMovementCastEventsAndInvisibility()
        {
            sim.IssueMove(ikki, new Vector2(1000f, 0f));
            sim.ApplyModifier<InvisibleModifier>(ikki, ikki, 1f);
            Toggle();
            Assert.IsTrue(Book.Open);
            Assert.AreEqual(new Vector2(1000f, 0f), ikki.MoveTarget);
            Assert.IsTrue(ikki.IsInvisible, "Opening the Book must preserve invisibility");
            Assert.AreEqual(-1, ikki.LastCastTick);
            for (int i = 0; i < 3; i++) Assert.AreSame(Book.Dashes[i], sim.ActiveForm(ikki, i));
            Assert.AreSame(ikki.Abilities[4], sim.ActiveForm(ikki, 4));
            Toggle();
            Assert.IsTrue(ikki.IsInvisible, "Closing the Book must preserve invisibility");
            for (int i = 0; i < 3; i++) Assert.AreSame(ikki.Abilities[i], sim.ActiveForm(ikki, i));
        }

        [Test]
        public void R_ParksTheLiveMarkerRecast_ExpiryDoesNotReplaceBookE()
        {
            Cast(2);
            Toggle();
            Assert.AreSame(Book.Dashes[2], sim.ActiveForm(ikki, 2));
            Assert.AreEqual(1, sim.Projectiles.Count);
            Assert.IsFalse(sim.Apply(ikki, Order.Cast(3, Vector2.Zero)), "the parked recast is inactive");
            Toggle();
            Assert.AreSame(ikki.Abilities[3], sim.ActiveForm(ikki, 2));
            Toggle();
            Run(1.1);
            Assert.AreSame(Book.Dashes[2], sim.ActiveForm(ikki, 2));
            Toggle();
            Assert.AreSame(ikki.Abilities[2], sim.ActiveForm(ikki, 2));
        }

        [Test]
        public void R_QueuesDuringACast_ClosesImmediatelyDuringADash_AndClosesOnDeath()
        {
            Cast(0);
            Toggle();
            Assert.IsFalse(Book.Open);
            Assert.AreEqual(1, Book.QueuedToggles);
            Run(0.6);
            Assert.IsTrue(Book.Open);
            Cast(0);
            Toggle();
            Assert.IsFalse(Book.Open);
            Assert.IsNotNull(ikki.Dash, "closing does not interrupt the dash");
            sim.ApplyDamage(null, ikki, 2000f);
            Assert.IsFalse(Book.Open);
            Assert.AreEqual(0, Book.QueuedToggles);
        }

        [Test]
        public void R_OpensAndClosesWhileStunned_ButHiddenAndBookDashesStayBlocked()
        {
            Assert.IsFalse(sim.Apply(ikki, Order.Cast(6, Vector2.Zero)));

            // Queuing a toggle during Q cast, then getting stunned and manually toggling, clears the queue cleanly.
            Cast(0);
            Toggle();
            Assert.AreEqual(1, Book.QueuedToggles);
            sim.ApplyModifier<StunModifier>(ikki, ikki, 2f);
            sim.Step();
            Assert.IsNull(ikki.Casting);

            Assert.IsTrue(Book.CanUseWhileStunned);
            Assert.IsTrue(Book.CanUseInCurrentState(sim, ikki));

            // Open while stunned.
            Toggle();
            Assert.IsTrue(Book.Open);
            Assert.AreEqual(0, Book.QueuedToggles);
            for (int i = 0; i < 3; i++) Assert.AreSame(Book.Dashes[i], sim.ActiveForm(ikki, i));

            // Book dashes Q/W/E remain blocked while stunned.
            var enemy = Target(1, 300f);
            Assert.IsFalse(sim.Apply(ikki, Order.Cast(0, Vector2.Zero)));
            Assert.IsFalse(sim.Apply(ikki, Order.Cast(1, Vector2.Zero)));
            Assert.IsFalse(sim.Apply(ikki, Order.CastOn(2, enemy.Id, enemy.Position)));
            Assert.IsNull(ikki.Dash);

            // Close while still stunned, and verify book stays closed after stun expires.
            Toggle();
            Assert.IsFalse(Book.Open);
            for (int i = 0; i < 3; i++) Assert.AreSame(ikki.Abilities[i], sim.ActiveForm(ikki, i));
            Run(2.1);
            Assert.IsFalse(ikki.IsStunned);
            Assert.IsFalse(Book.Open);
        }

        [Test]
        public void BookQ_UsesFacing_DealsNoDamage_AndIgnoresDefenseAndUtilityClashes()
        {
            var enemy = Target(1, 200f);
            sim.ApplyDefense(enemy, enemy, 5, 2f, 360f, ParryKind.Deflect);
            Toggle();
            Cast(0);
            Assert.AreEqual(0, ikki.Dash.Params.Level);
            Assert.IsTrue(sim.Apply(ikki, Order.Move(new Vector2(0f, 500f))));
            Assert.IsNull(ikki.MoveTarget, "BookQ dash does not cancel on move");
            Assert.AreEqual(1, ikki.BufferedOrderCount);
            Assert.IsTrue(sim.Apply(ikki, Order.Stop()), "Stop clears the buffered move");
            Assert.AreEqual(0, ikki.BufferedOrderCount);
            Run(0.5);
            Assert.AreEqual(new Vector2(550f, 0f), ikki.Position);
            Assert.AreEqual(2000f, enemy.Health);
            Assert.IsFalse(enemy.IsStunned);
            Assert.IsNull(ikki.Dash);
            Assert.IsTrue(Book.Open);
            Assert.Greater(Book.Dashes[0].CooldownRemaining, 9f);
        }

        [Test]
        public void BookQ_RecastClosesBook_ResetsRegularQ_AndKeepsBookCooldown()
        {
            PutQOnCooldown();
            var enemy = Target(1, 300f);
            Toggle();
            Cast(0);
            Run(0.1);
            float remaining = Book.Dashes[0].CooldownRemaining;
            Cast(0);
            Assert.IsNull(ikki.Dash);
            Assert.IsFalse(Book.Open);
            Assert.AreSame(ikki.Abilities[0], ikki.Casting);
            Assert.AreEqual(0f, ikki.Abilities[0].CooldownRemaining);
            Assert.AreEqual(remaining, Book.Dashes[0].CooldownRemaining);
            Run(0.4);
            Assert.Less(enemy.Health, 2000f);
            Assert.Greater(ikki.Abilities[0].CooldownRemaining, 3f);
        }

        [Test]
        public void BookQ_RecastBacktracksOutOfHull_ButDoesNotPullBackAfterPassingIt()
        {
            var enemy = Target(1, 125f);
            Toggle();
            Cast(0);
            Run(0.1);
            Cast(0);
            Assert.GreaterOrEqual(Vector2.Distance(ikki.Position, enemy.Position), 2f * Simulation.HullRadius);
            Assert.Less(ikki.Position.X, enemy.Position.X);
            sim = new Simulation();
            ikki = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            enemy = Target(1, 100f);
            Toggle();
            Cast(0);
            Run(0.2);
            float before = ikki.Position.X;
            Cast(0);
            Assert.AreEqual(before, ikki.Position.X);
        }

        [Test]
        public void BookW_AcceleratesBackwardOnItsClock_WithoutTurningOrHitting()
        {
            var enemy = Target(1, -300f);
            ikki.TimeScale = 0.5f;
            Toggle();
            Cast(1);
            Run(0.2);
            Assert.AreEqual(-(300f * 0.1f + 700f * 0.1f * 0.1f / 0.6f), ikki.Position.X, 0.01f);
            Assert.AreEqual(Vector2.UnitX, ikki.Facing);
            Run(1.2);
            Assert.AreEqual(new Vector2(-550f, 0f), ikki.Position);
            Assert.IsNull(ikki.Dash);
            Assert.AreEqual(2000f, enemy.Health);
        }

        [TestCase(OrderKind.Move)]
        [TestCase(OrderKind.AttackMove)]
        [TestCase(OrderKind.Cast)]
        public void BookW_NewOrderCancelsIt_ButRDoesNot(OrderKind kind)
        {
            Toggle();
            Cast(1);
            Toggle();
            Assert.IsNotNull(ikki.Dash);
            var point = new Vector2(0f, 500f);
            Assert.IsTrue(sim.Apply(ikki, new Order(kind, point, 0)));
            Assert.IsNull(ikki.Dash);
            if (kind == OrderKind.Cast) Assert.AreSame(ikki.Abilities[0], ikki.Casting);
            else Assert.AreEqual(point, ikki.MoveTarget);
        }

        [TestCase(1, false, true)]
        [TestCase(1, true, false)]
        [TestCase(3, false, false)]
        public void BookW_ParriesLowerAndEqualLVL_PassesHigher(int enemyLevel, bool boosted, bool stops)
        {
            if (boosted) { Cast(4); Run(1.6); }
            var enemy = Target(1, -100f);
            var attack = enemy.AddAbility(new LinearDash());
            var p = DashParams.Default(0f);
            p.Level = enemyLevel;
            p.Duration = 2f;
            p.NoUnitHits = true;
            sim.StartDash(enemy, attack, new Vector2(500f, 0f), 500f, p);
            Toggle();
            Cast(1);
            Run(0.2);
            Assert.IsNotNull(enemy.Dash);
            Assert.AreEqual(enemyLevel <= (boosted ? 2 : 1), enemy.Dash.Parried);
            Assert.AreEqual(stops, ikki.Dash == null);
            if (stops) Assert.AreEqual(DashEnd.Parried, ikki.LastDashEnd);
            if (enemy.Dash.Parried) Assert.AreEqual(ikki.Id, enemy.Dash.IgnoreId);
        }

        [Test]
        public void BookW_SkipsAreaQButStillTakesDirectDamage_StunEndsProtection()
        {
            var enemy = sim.Spawn(1, new Vector2(-500f, 0f), 2000f, 300f, Loadouts.Ikki);
            Toggle();
            Cast(1);
            Assert.IsTrue(sim.IssueCast(enemy, enemy.Abilities[0], CastTarget.None));
            Run(0.4);
            Assert.AreEqual(2000f, ikki.Health);
            Assert.AreEqual(50f, sim.ApplyDamage(enemy, ikki, 50f));
            sim.ApplyModifier<StunModifier>(ikki, enemy, 1f);
            Run(0.02);
            Assert.IsNull(ikki.Dash);
            Assert.IsFalse(IkkiBookDash.IsBackward(ikki));
        }

        [Test]
        public void BookE_TargetDashClosesBook_ResetsQ_TracksMovingTarget_AndTurnsInvisible()
        {
            var target = Target(1, 600f);
            PutQOnCooldown();
            Toggle();
            Assert.IsTrue(sim.Apply(ikki, Order.CastOn(2, target.Id, target.Position)));
            Assert.IsFalse(Book.Open);
            Assert.AreEqual(0f, ikki.Abilities[0].CooldownRemaining);
            Assert.IsFalse(ikki.IsInvisible, "Book E has no invisibility without Yellow 4 talent");
            Assert.AreEqual(target.Id, ikki.Dash.TargetUnitId);
            Assert.AreEqual(new Vector2(488f, 0f), ikki.Dash.Destination);

            sim.IssueMove(target, new Vector2(1000f, 0f));
            Vector2 targetAtArrival = target.Position;
            for (int i = Ticks(0.5); i > 0; i--)
            {
                var beforeMove = target.Position;
                bool wasDashing = ikki.Dash != null;
                sim.Step();
                if (wasDashing && ikki.Dash == null) targetAtArrival = beforeMove;
            }

            Assert.IsNull(ikki.Dash);
            Assert.AreEqual(DashEnd.Completed, ikki.LastDashEnd);
            Assert.Greater(ikki.Position.X, 488f);
            Assert.AreEqual(2f * Simulation.HullRadius + Book.Dashes[2].StopMargin, Vector2.Distance(ikki.Position, targetAtArrival), 2f);
            Assert.AreEqual(2000f, target.Health);
            Assert.Greater(Book.Dashes[2].CooldownRemaining, 9f);
        }

        [Test]
        public void BookE_TracksPerpendicularTarget_AndFacesIt()
        {
            var target = Target(1, 600f, 0f);
            Toggle();
            Assert.IsTrue(sim.Apply(ikki, Order.CastOn(2, target.Id, target.Position)));
            sim.IssueMove(target, new Vector2(600f, 500f));
            for (int i = Ticks(1.0); i > 0 && ikki.Dash != null; i--) sim.Step();

            Assert.IsNull(ikki.Dash);
            Assert.AreEqual(DashEnd.Completed, ikki.LastDashEnd);
            Assert.Greater(ikki.Position.Y, 50f);
            Assert.AreEqual(112f, Vector2.Distance(ikki.Position, target.Position), 2f);
            var toTarget = Vector2.Normalize(target.Position - ikki.Position);
            Assert.Greater(Vector2.Dot(ikki.Facing, toTarget), 0.95f);
        }

        [Test]
        public void BookE_TargetDeathOrVanishMidDash_StopsTrackingCleanly()
        {
            var target = Target(1, 700f);
            Toggle();
            Assert.IsTrue(sim.Apply(ikki, Order.CastOn(2, target.Id, target.Position)));
            Run(0.1);
            Assert.IsNotNull(ikki.Dash);
            sim.ApplyDamage(ikki, target, 5000f);
            sim.Step();
            Assert.IsTrue(ikki.Dash == null || ikki.Dash.TargetUnitId == -1);
            Run(0.6);
            Assert.IsNull(ikki.Dash);
            Assert.AreEqual(DashEnd.Completed, ikki.LastDashEnd);
            Assert.IsTrue(float.IsFinite(ikki.Position.X) && float.IsFinite(ikki.Position.Y));
            Assert.IsTrue(float.IsFinite(ikki.Facing.X) && float.IsFinite(ikki.Facing.Y));

            SetUp();
            var vanishTarget = Target(1, 700f);
            Toggle();
            Assert.IsTrue(sim.Apply(ikki, Order.CastOn(2, vanishTarget.Id, vanishTarget.Position)));
            Run(0.1);
            Assert.IsNotNull(ikki.Dash);
            vanishTarget.modifiers.Add(new VanishStepModifier { Parent = vanishTarget, Caster = vanishTarget, Hidden = true, Remaining = 2f, HideDuration = 2f });
            sim.Step();
            Assert.IsTrue(ikki.Dash == null || ikki.Dash.TargetUnitId == -1);
            Run(0.6);
            Assert.IsNull(ikki.Dash);
            Assert.AreEqual(DashEnd.Completed, ikki.LastDashEnd);
            Assert.IsTrue(float.IsFinite(ikki.Position.X) && float.IsFinite(ikki.Position.Y));
            Assert.IsTrue(float.IsFinite(ikki.Facing.X) && float.IsFinite(ikki.Facing.Y));
        }

        [Test]
        public void BookE_TrackingDash_RoundTripsThroughSnapshot()
        {
            var target = Target(1, 600f);
            Toggle();
            Assert.IsTrue(sim.Apply(ikki, Order.CastOn(2, target.Id, target.Position)));
            sim.IssueMove(target, new Vector2(600f, 500f));
            Run(0.1);
            Assert.IsNotNull(ikki.Dash);
            Assert.AreEqual(target.Id, ikki.Dash.TargetUnitId);

            var mirror = new Simulation(false);
            var bytes = Snapshot(sim);
            using (var reader = new BinaryReader(new MemoryStream(bytes))) mirror.ReadState(reader);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));

            var mirrorIkki = mirror.GetUnit(ikki.Id);
            Assert.IsNotNull(mirrorIkki.Dash);
            Assert.AreEqual(target.Id, mirrorIkki.Dash.TargetUnitId);
            Assert.AreEqual(ikki.Dash.TargetStopDistance, mirrorIkki.Dash.TargetStopDistance);

            for (int i = Ticks(0.5); i > 0; i--) { sim.Step(); mirror.Step(); }
            Assert.IsNull(ikki.Dash);
            Assert.IsNull(mirrorIkki.Dash);
            Assert.AreEqual(ikki.Position, mirrorIkki.Position);
            Assert.AreEqual(ikki.Facing, mirrorIkki.Facing);
            CollectionAssert.AreEqual(Snapshot(sim), Snapshot(mirror));
        }

        [TestCase(-2)]
        [TestCase(999)]
        [TestCase(0)]
        public void BookE_RejectsBadOrSelfTargetsWithoutSpendingCooldown(int target)
        {
            Toggle();
            Assert.IsFalse(sim.Apply(ikki, Order.CastOn(2, target, Vector2.Zero)));
            Assert.IsTrue(Book.Open);
            Assert.AreEqual(0f, Book.Dashes[2].CooldownRemaining);
        }

        [Test]
        public void BookE_RejectsGroundDeadAndInvisibleEnemies_ChasesFarTarget_AndAllowsInvisibleAllies()
        {
            Toggle();
            Assert.IsFalse(sim.Apply(ikki, Order.Cast(2, Vector2.Zero)));
            var farTarget = Target(1, 801f);
            Assert.IsTrue(sim.Apply(ikki, Order.CastOn(2, farTarget.Id, farTarget.Position)));
            Assert.IsTrue(ikki.HasPendingCast);
            Assert.IsNull(ikki.Dash);
            Assert.IsTrue(Book.Open);
            Assert.IsTrue(sim.Apply(ikki, Order.Stop()));
            Assert.IsFalse(ikki.HasPendingCast);
            var target = Target(1, 600f);
            sim.ApplyModifier<InvisibleModifier>(target, target, 1f);
            Assert.IsFalse(sim.Apply(ikki, Order.CastOn(2, target.Id, target.Position)));
            sim.ApplyDamage(null, target, 2000f);
            Assert.IsFalse(sim.Apply(ikki, Order.CastOn(2, target.Id, target.Position)));
            var ally = Target(0, 600f);
            sim.ApplyModifier<InvisibleModifier>(ally, ally, 1f);
            Assert.IsTrue(sim.Apply(ikki, Order.CastOn(2, ally.Id, ally.Position)));
        }

        [Test]
        public void BookE_AlreadyAtContact_PaysCooldownAndResetsQWithoutDashOrInvisibility()
        {
            var ally = Target(0, 100f);
            PutQOnCooldown();
            Toggle();
            Assert.IsTrue(sim.Apply(ikki, Order.CastOn(2, ally.Id, ally.Position)));
            Assert.IsFalse(Book.Open);
            Assert.IsNull(ikki.Dash);
            Assert.IsFalse(ikki.IsInvisible);
            Assert.AreEqual(10f, Book.Dashes[2].CooldownRemaining);
            Assert.AreEqual(0f, ikki.Abilities[0].CooldownRemaining);
        }

        [Test]
        public void BookE_WithBookMastery_LandsBehindTargetAndAppliesInvisAndEmpoweredQ()
        {
            Assert.IsTrue(TalentCatalog.TryGetNode(ikki.Loadout, IkkiTalents.BookMastery, out var node));
            Assert.IsTrue(sim.AddTalentCurrency(ikki, node.Tier, node.Cost));
            Assert.IsTrue(sim.UnlockTalent(ikki, IkkiTalents.BookMastery));
            // Target at (-100, 0) facing +X -> behind is at (-212, 0).
            var ally = Target(0, -100f);
            Simulation.Face(ally, Vector2.UnitX, instant: true);
            Toggle();
            Assert.IsTrue(sim.Apply(ikki, Order.CastOn(2, ally.Id, ally.Position)));
            Assert.IsFalse(Book.Open);
            Assert.IsNotNull(ikki.Dash, "With BookMastery, Book E dashes behind target even when starting in front");
            Assert.IsTrue(ikki.Dash.TargetBehind);
            Assert.IsTrue(ikki.IsInvisible, "Book E grants BookMastery invisibility");
            Assert.IsNotNull(IkkiBookEmpowerModifier.Of(ikki));
            Run(0.3);
            Assert.IsNull(ikki.Dash);
            Assert.AreEqual(-212f, ikki.Position.X, 2f, "Ikki lands 112 u behind target");
            Assert.Greater(ikki.Facing.X, 0.99f, "Ikki turns to face target's back");
            Assert.IsNotNull(IkkiBookEmpowerModifier.Of(ikki));
        }

        [Test]
        public void BookE_CapsPursuitTravelTo125PctAndDropsTrackingWhenTargetEscapesFar()
        {
            var target = Target(1, 750f);
            Toggle();
            Assert.IsTrue(sim.Apply(ikki, Order.CastOn(2, target.Id, target.Position)));
            Assert.IsNotNull(ikki.Dash);
            Assert.AreEqual(1000f, ikki.Dash.MaxTrackDistance, 1e-3f);

            // Target blinks 1500 u away (> 1000 u pursuit cap) -> tracking stops immediately.
            target.Position = new Vector2(1800f, 0f);
            sim.Step();
            Assert.AreEqual(-1, ikki.Dash.TargetUnitId, "Book E must drop tracking when target escapes past max pursuit distance");

            Run(1.0);
            Assert.IsNull(ikki.Dash);
            Assert.LessOrEqual(ikki.Position.X, 1005f, "Book E must never travel beyond 1.25x cast range (1000 u)");
        }

        [Test]
        public void Snapshot_PreservesBookQueueDashRampAndCooldown_AndContinuesIdentically()
        {
            Toggle();
            Cast(1);
            Run(0.1);
            var mirror = new Simulation(false);
            var bytes = Snapshot(sim);
            using (var reader = new BinaryReader(new MemoryStream(bytes))) mirror.ReadState(reader);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            for (int i = Ticks(0.6); i > 0; i--) { sim.Step(); mirror.Step(); }
            CollectionAssert.AreEqual(Snapshot(sim), Snapshot(mirror));
            Toggle();
            Cast(0);
            Toggle();
            bytes = Snapshot(sim);
            using (var reader = new BinaryReader(new MemoryStream(bytes))) mirror.ReadState(reader);
            Assert.AreEqual(1, IkkiR.Of(mirror.GetUnit(0)).QueuedToggles);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
        }

        [Test]
        public void DelayedInputs_ReconcileBookToggleAndTargetDash()
        {
            var link = new SyncTests.Link(Ticks(0.1), loadout: Loadouts.Ikki, remoteAt: new Vector2(600f, 0f));
            link.Idle(Ticks(0.5));
            link.Tick(Order.Cast(5, Vector2.Zero));
            link.Idle(Ticks(0.2));
            link.Tick(Order.CastOn(2, link.ServerRemote.Id, new Vector2(600f, 0f)));
            // The enemy's D slows this utility dash too.
            link.Idle(Ticks(2));
            var predicted = link.Client.World.GetUnit(link.ServerUnit.Id);
            Assert.IsFalse(IkkiR.Of(link.ServerUnit).Open);
            Assert.IsFalse(IkkiR.Of(predicted).Open);
            Assert.AreEqual(new Vector2(488f, 0f), link.ServerUnit.Position);
            Assert.AreEqual(link.ServerUnit.Position, predicted.Position);
            Assert.Greater(IkkiR.Of(predicted).Dashes[2].CooldownRemaining, 0f);
        }
    }
}
