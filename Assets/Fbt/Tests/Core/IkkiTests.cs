using System;
using System.IO;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    public class IkkiTests
    {
        const string DataDir = "Assets/Data/Resources/npc/heroes/ikki/";

        Simulation sim;

        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void SetUp() => sim = new Simulation();

        void Run(double seconds) { for (int i = Ticks(seconds); i > 0; i--) sim.Step(); }

        Unit Ikki(int team, float x = 0f) => sim.Spawn(team, new Vector2(x, 0f), 2000f, 300f, Loadouts.Ikki);
        Unit Dummy(int team, float x, float y = 0f) => sim.Spawn(team, new Vector2(x, y), 2000f, 300f);

        [Test]
        public void Kv1_ReadsBlocksQuotesAndComments()
        {
            var kv = Kv1.Parse("\"Root\" { // c\n \"a\" \"1.5\" \"b\" { \"c\" \"{\" } }");
            var root = Kv1.Block(kv, "Root");
            Assert.AreEqual(1.5f, Kv1.Float(root, "a"));
            Assert.AreEqual("{", Kv1.Block(root, "b")["c"]);
        }

        [Test]
        public void Q_NumbersComeFromTheAddonKv()
        {
            var q = (IkkiQ)Ikki(0).Abilities[0];
            Assert.AreEqual(0.36f, q.CastTime, 1e-6f);
            Assert.AreEqual(3.5f, q.Cooldown, 1e-6f);
            Assert.AreEqual(260f, q.HitRadius);
            Assert.AreEqual(230f, q.HitAngle);
            Assert.AreEqual(1.86875f, q.DamageMultiplier, 1e-6f);
            Assert.AreEqual(0.625f, q.StunDuration, 1e-6f);
            Assert.AreEqual(65f, sim.GetUnit(0).Agility);
        }

        [Test]
        public void Q_HitsTheFrontSector_StunsAndPushesAlongFacing()
        {
            var ikki = Ikki(0);
            var front = Dummy(1, 200f);
            var side = Dummy(1, 0f, 150f);
            var behind = Dummy(1, -200f);
            var far = Dummy(1, 300f);
            var q = ikki.Abilities[0];

            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, Vector2.Zero)));
            Run(0.36 - 1.0 / Simulation.TickRate);
            Assert.AreEqual(2000f, front.Health, "nothing before the cast completes");
            Run(1.0 / Simulation.TickRate);

            Assert.AreEqual(2000f - 65f * 1.86875f, front.Health, 1e-3f);
            Assert.AreEqual(2000f - 65f * 1.86875f, side.Health, 1e-3f, "230 degrees reach the sides");
            Assert.AreEqual(2000f, behind.Health);
            Assert.AreEqual(2000f, far.Health);
            Assert.IsTrue(front.IsStunned);
            Assert.AreEqual(0.625f - Simulation.TickDt, front.MaxStunRemaining, 1e-4f);
            Assert.AreEqual(3.5f, q.CooldownRemaining, 1e-3f);
            Assert.AreEqual(0, ikki.LastExecuteAbility);
            Assert.AreEqual(sim.Tick, ikki.LastExecuteTick);
        }

        // Lag compensation: the target steps out of reach shortly before the strike. Ikki's player still drew it in
        // reach (they see it MaxRewindTicks late), so the server hits it; without a view lag it is a miss.
        [TestCase(true)]
        [TestCase(false)]
        public void Q_HitsTheTargetWhereTheAttackerSawIt(bool lagged)
        {
            var ikki = Ikki(0);
            var q = (IkkiQ)ikki.Abilities[0];
            var target = sim.Spawn(1, new Vector2(q.HitRadius - 1f, 0f), 2000f, 3000f);
            int lag = Simulation.MaxRewindTicks;
            int castTicks = (int)Math.Ceiling(q.CastTime * Simulation.TickRate - 1e-3);
            Assume.That(castTicks, Is.GreaterThan(lag / 2), "the step-out must fall inside the cast");
            // A view tick below 0 means "nothing drawn yet": start later than the rewind.
            Run(1);

            Assert.IsTrue(sim.Apply(ikki, new InputFrame(1, Order.Cast(0, Vector2.Zero), lagged ? sim.Tick + 1 - lag : -1)));
            for (int i = castTicks - lag / 2; i > 0; i--) sim.Step();
            sim.IssueMove(target, new Vector2(100000f, 0f));
            for (int i = 0; i < 2 * lag && ikki.LastExecuteTick < 0; i++) sim.Step();

            Assert.That(ikki.LastExecuteTick, Is.GreaterThanOrEqualTo(0), "Q struck");
            Assert.Greater(target.Position.X, q.HitRadius + Simulation.HullRadius, "out of reach on the server at the strike");
            if (lagged) Assert.Less(target.Health, target.MaxHealth, "hit where Ikki's player saw it");
            else Assert.AreEqual(target.MaxHealth, target.Health, "no view lag: a miss");
        }

        [Test]
        public void Q_KnockbackMovesThroughTheStunOnTheCastersClock()
        {
            var ikki = Ikki(0);
            ikki.TimeScale = 0.5f; // knockback runs on Ikki's clock: twice as long
            var front = Dummy(1, 200f);
            sim.Apply(ikki, Order.Cast(0, Vector2.Zero));
            Run(0.75); // the 0.36 s cast takes 0.72 s at half speed
            Assert.IsTrue(front.IsStunned);
            float x0 = front.Position.X;
            Run(0.16); // about half of the 75-unit push: the ticks give Ikki 0.5 s per real second
            Assert.AreEqual(75f * Ticks(0.16) * 0.5f / Simulation.TickRate / 0.16f, front.Position.X - x0, 1e-3f);
            Run(0.3);
            Assert.AreEqual(275f, front.Position.X, 1e-3f);
            Assert.IsNull(front.Knockback);
        }

        [Test]
        public void Q_GivesAFrontalDeflectDefenseAndAShortLock()
        {
            var ikki = Ikki(0);
            sim.Apply(ikki, Order.Cast(0, Vector2.Zero));
            Run(0.36);
            var d = (DefenseModifier)ikki.Modifiers[0];
            Assert.AreEqual(1, d.Level);
            Assert.AreEqual(230f, d.Angle);
            Assert.AreEqual(ParryKind.Deflect, d.Parry);
            Assert.IsFalse(sim.IssueMove(ikki, new Vector2(100f, 0f)), "post-cast lock");
            Run(IkkiQ.PostCastLock);
            sim.Step(); // 0.14 s is 8.4 ticks: the lock ends on the 9th
            Assert.IsTrue(sim.IssueMove(ikki, new Vector2(100f, 0f)));
            Run(0.2);
            Assert.AreEqual(0, ikki.Modifiers.Count, "defense lasts 0.2 s");
        }

        [Test]
        public void Defense_BlocksFrontalHitsOfItsLevel_PiercedByStronger()
        {
            var u = Dummy(0, 0f);
            sim.ApplyDefense(u, u, 1, 1f, 230f, ParryKind.Deflect);
            var incoming = new Vector2(-1f, 0f); // travelling toward -X: hits the front (+X facing)
            Assert.AreEqual(DefenseResult.Blocked, sim.ResolveDefense(u, 1, incoming, new Vector2(100f, 0f), false, out _));
            Assert.AreEqual(DefenseResult.Parried, sim.ResolveDefense(u, 1, incoming, new Vector2(100f, 30f), true, out var normal));
            // Deflect: the mirror sends it 90 degrees aside, toward the side it hit (+Y).
            var bounced = incoming - 2f * Vector2.Dot(incoming, normal) * normal;
            Assert.AreEqual(0f, bounced.X, 1e-4f);
            Assert.AreEqual(1f, bounced.Y, 1e-4f);
            Assert.AreEqual(DefenseResult.NoDefense, sim.ResolveDefense(u, 1, new Vector2(1f, 0f), new Vector2(-100f, 0f), false, out _), "from behind");
            Assert.AreEqual(DefenseResult.NoDefense, sim.ResolveDefense(u, 0, incoming, Vector2.Zero, false, out _), "LVL0 ignores defense");
            Assert.AreEqual(DefenseResult.Pierced, sim.ResolveDefense(u, 2, incoming, Vector2.Zero, false, out _));
            Assert.AreEqual(0, u.Modifiers.Count, "broken");
        }

        [Test]
        public void Facing_TurnsAtDotaTurnRate()
        {
            var u = Dummy(0, 0f); // faces +X, turn rate 0.6: 20 rad/s
            sim.IssueMove(u, new Vector2(-1000f, 0f));
            sim.Step();
            float turned = MathF.Atan2(u.Facing.Y, u.Facing.X);
            Assert.AreEqual(0.6f / 0.03f / Simulation.TickRate, MathF.Abs(turned), 1e-4f);
            Run(0.2);
            Assert.AreEqual(-1f, u.Facing.X, 1e-4f);
        }

        [Test]
        public void Snapshot_CarriesKnockbackDefenseAndCastEvents()
        {
            var ikki = Ikki(0);
            Dummy(1, 200f);
            sim.Apply(ikki, Order.Cast(0, Vector2.Zero));
            Run(0.36 + 0.05);
            var mirror = new Simulation(isAuthority: false);
            var bytes = Snapshot(sim);
            using (var r = new BinaryReader(new MemoryStream(bytes))) mirror.ReadState(r);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            Assert.IsNotNull(mirror.GetUnit(1).Knockback);
            Assert.IsInstanceOf<DefenseModifier>(mirror.GetUnit(0).Modifiers[0]);
        }

        // Two players over a 5-tick one-way delay: the own client predicts, the server decides.
        [Test]
        public void Q_OverNetwork_OwnStrikeShowsOnce_HitArrivesFromServer()
        {
            var link = new SyncTests.Link(delayTicks: 5, loadout: Loadouts.Ikki, remoteAt: new Vector2(200f, 0f));
            var casts = new System.Collections.Generic.HashSet<long>();
            var executes = new System.Collections.Generic.HashSet<long>();


            link.Tick(Order.Cast(0, new Vector2(200f, 0f)));
            Assert.IsNotNull(link.Client.OwnUnit.Casting, "own cast starts on the same tick");
            for (int i = Ticks(0.6); i > 0; i--)
            {
                link.Tick(Order.None);
                casts.Add(link.Client.OwnUnit.LastCastTick);
                executes.Add(link.Client.OwnUnit.LastExecuteTick);
            }

            // Cast in the connection's first round trip: each snapshot shifts the client timeline a tick, so the
            // event moves. The view takes a move inside the recast window as the same cast (UnitViews.IsNew).
            var q = link.Client.OwnUnit.Abilities[0];
            executes.Remove(-1);
            Assert.Greater(casts.Count, 1, "the timeline did shift");
            Assert.Less(Spread(casts), q.MinRecastTicks(1f), "clip plays once");
            Assert.Less(Spread(executes), q.MinRecastTicks(1f), "slash spawns once");
            var remote = link.ClientRemote;
            Assert.AreEqual(1000f - 65f * 1.86875f * (1f - remote.MagicResistance), remote.Health, 1e-3f);
            Assert.IsTrue(remote.IsStunned);
            Assert.AreEqual(275f, remote.Position.X, 0.01f, "pushed 75 along the facing");
            Assert.AreEqual(link.ServerRemote.Position.X, remote.Position.X, 0.01f);
        }

        [Test]
        public void Q_OverNetwork_RemoteStrikeStunsAndPushesOwnUnit()
        {
            var link = new SyncTests.Link(delayTicks: 5, loadout: Loadouts.Ikki, remoteAt: new Vector2(-200f, 0f));
            link.Idle(3);
            Assert.IsTrue(link.Server.Apply(link.ServerRemote, Order.Cast(0, Vector2.Zero)));
            var casts = new System.Collections.Generic.HashSet<long>();
            for (int i = Ticks(0.6); i > 0; i--)
            {
                link.Tick(Order.Move(new Vector2(0f, 1000f)));
                casts.Add(link.ClientRemote.LastCastTick);
            }

            casts.Remove(-1);
            Assert.AreEqual(1, casts.Count, "the remote cast shows once");
            var own = link.Client.OwnUnit;
            Assert.IsTrue(own.IsStunned, "the stun reaches the own client");
            Assert.AreEqual(1000f - 65f * 1.86875f * (1f - own.MagicResistance), own.Health, 1e-3f);
            Assert.AreEqual(link.ServerUnit.Position.X, own.Position.X, 0.01f);
            Assert.AreEqual(link.ServerUnit.Position.Y, own.Position.Y, 0.01f, "the move ordered during the stun is not predicted through it");
            Assert.Greater(own.Position.X, 70f, "pushed away from the striker");
        }

        // Turns a unit to face a direction within one tick (a 1-unit step there at a huge turn rate).
        void TurnTo(Unit u, Vector2 direction)
        {
            float rate = u.TurnRate;
            u.TurnRate = 1000f;
            sim.Apply(u, Order.Move(u.Position + Vector2.Normalize(direction)));
            sim.Step();
            u.TurnRate = rate;
        }

        const float WDamage = 65f * 2.2238125f;

        [Test]
        public void Cast_FreezesFacing_AnUnfinishedTurnStops()
        {
            var ikki = Ikki(0);
            sim.Apply(ikki, Order.Move(new Vector2(0f, 1000f))); // a 90 degree turn, several ticks at 0.6 rad / 0.03 s
            sim.Step();
            var atCast = ikki.Facing;
            Assert.Greater(Vector2.Dot(atCast, Vector2.UnitX), 0.1f, "still mid-turn");
            sim.Apply(ikki, Order.Cast(0, Vector2.Zero));
            Run(0.3);
            Assert.AreEqual(atCast.X, ikki.Facing.X, 1e-5f, "Q strikes where Ikki faced when cast");
            Assert.AreEqual(atCast.Y, ikki.Facing.Y, 1e-5f);
        }

        [Test]
        public void W_NumbersComeFromTheAddonKv()
        {
            var w = (IkkiW)Ikki(0).Abilities[1];
            Assert.AreEqual(IkkiW.StanceTime, w.CastTime, 1e-6f, "WC3 stance, not the KV's 0.35");
            Assert.AreEqual(18f, w.Cooldown);
            Assert.AreEqual(2551.5f, w.DashSpeed);
            Assert.AreEqual(650f, w.DashDistance);
            Assert.AreEqual((150f, 90f, 120f), (w.DashHitRadius, w.DashForwardRadius, w.CollisionRadius));
            Assert.AreEqual((260f, 230f, 2.2238125f, 0.5f), (w.HitRadius, w.HitAngle, w.DamageMultiplier, w.StunDuration), "end strike sector is Q's");
        }

        [Test]
        public void W_StanceDefends_DashStopsAtFirstEnemy_StrikesAround()
        {
            var ikki = Ikki(0);
            var first = Dummy(1, 400f);
            var beside = Dummy(1, 400f, 100f);
            var far = Dummy(1, 400f, 300f);

            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, Vector2.Zero)));
            var stance = (DefenseModifier)ikki.Modifiers[0];
            Assert.AreEqual((1, 180f, ParryKind.None, 1), (stance.Level, stance.Angle, stance.Parry, stance.SourceAbility));
            Run(IkkiW.StanceTime);
            Assert.IsNull(ikki.Casting);
            Assert.IsNotNull(ikki.Dash, "the stance ends into the dash");
            Assert.IsEmpty(ikki.Modifiers, "the stance defense ends with the cast");
            Run(0.3);

            Assert.IsNull(ikki.Dash);
            Assert.AreEqual(DashEnd.Hit, ikki.LastDashEnd);
            // Stops where the forward reach (90 + hull 24) touches the first target.
            Assert.AreEqual(400f - 90f - Simulation.HullRadius, ikki.Position.X, 0.01f);
            Assert.AreEqual(2000f - WDamage, first.Health, 1e-3f);
            Assert.AreEqual(2000f - WDamage, beside.Health, 1e-3f, "the strike around the stop point hits the next one");
            Assert.AreEqual(2000f, far.Health, "outside hit_radius");
            Assert.IsTrue(first.IsStunned && beside.IsStunned);
            Assert.Greater(first.Position.X, 400f + 70f, "pushed along the dash");
        }

        [Test]
        public void W_DashWithoutHit_RunsItsDistance_ThenLocks()
        {
            var ikki = Ikki(0);
            sim.Apply(ikki, Order.Cast(1, Vector2.Zero));
            Run(IkkiW.StanceTime);
            int ticks = 0;
            while (ikki.Dash != null) { sim.Step(); ticks++; }

            Assert.AreEqual(DashEnd.Completed, ikki.LastDashEnd);
            Assert.AreEqual(650f, ikki.Position.X, 0.01f);
            Assert.AreEqual(Ticks(650.0 / 2551.5) + 1, ticks, "650 / 2551.5 s, the last tick clipped");
            Assert.AreEqual(IkkiW.PostCastLock, ikki.LockRemaining, 1e-6f);
            Assert.IsTrue(sim.Apply(ikki, Order.Move(Vector2.Zero)), "recovery soft lock buffers order");
            Assert.IsNull(ikki.MoveTarget, "still locked during recovery");
            Assert.AreEqual(1, ikki.BufferedOrderCount);
        }

        [Test]
        public void W_StanceParry_DeflectsTheAttack_AndCountersOneLevelHigher()
        {
            var defender = Ikki(0);
            var attacker = Ikki(1, 700f);
            sim.AddTalentCurrency(defender, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(defender, IkkiTalents.BladeParry));
            // Isolate the parry window from D's automatic attack slow.
            IkkiD.Of(defender).Radius = IkkiD.Of(attacker).Radius = 0f;
            TurnTo(attacker, -Vector2.UnitX);
            sim.Apply(attacker, Order.Cast(1, Vector2.Zero));
            Run(0.3);
            sim.Apply(defender, Order.Cast(1, Vector2.Zero));

            for (int i = Ticks(0.34); i > 0 && defender.Casting != null; i--) sim.Step();
            Assert.IsNull(defender.Casting, "the parry completed the stance early");
            Assert.AreEqual(2, defender.Dash.Params.Level, "counter dash one LVL higher");
            Assert.IsTrue(attacker.Dash.Parried, "the attacking dash was deflected aside");
            Assert.AreEqual(sim.Tick, attacker.LastParriedTick);
            Assert.AreEqual(0f, Vector2.Dot(Vector2.Normalize(attacker.Dash.Destination - attacker.Position), Vector2.UnitX), 1e-3f, "turned 90 degrees");

            Run(0.3);
            Assert.AreEqual(2000f, defender.Health, "the blocked dash never hit");
            Assert.AreEqual(DashEnd.Collide, attacker.LastDashEnd, "the LVL2 counter cancels the LVL1 dash");
            Assert.AreEqual(2000f - WDamage * (1f - attacker.MagicResistance), attacker.Health, 1e-3f);
        }

        [Test]
        public void W_FullDistanceDash_EndsInAQShapedStrike_AndDefense()
        {
            var ikki = Ikki(0);
            var ahead = Dummy(1, 650f + 200f);
            sim.Apply(ikki, Order.Cast(1, Vector2.Zero));
            Run(IkkiW.StanceTime);
            while (ikki.Dash != null) sim.Step();

            Assert.AreEqual(DashEnd.Completed, ikki.LastDashEnd, "200 ahead of the end: beyond the dash's reach");
            Assert.AreEqual(2000f - WDamage, ahead.Health, 1e-3f, "Q's 260 sector at the stop point");
            Assert.IsTrue(ahead.IsStunned);
            Assert.AreEqual(0.5f, ahead.MaxStunRemaining, 1e-4f);
            var defense = (DefenseModifier)ikki.Modifiers.Single(m => m is DefenseModifier);
            Assert.AreEqual((1, 230f, ParryKind.None), (defense.Level, defense.Angle, defense.Parry), "W end defense blocks without parry by default");
            Assert.AreEqual(IkkiW.PostCastLock, ikki.LockRemaining, 1e-6f);
        }

        [Test]
        public void W_HeadOnDashesOfEqualLevel_CancelEachOther()
        {
            var a = Ikki(0);
            var b = Ikki(1, 800f);
            TurnTo(b, -Vector2.UnitX);
            sim.Apply(a, Order.Cast(1, Vector2.Zero));
            sim.Apply(b, Order.Cast(1, Vector2.Zero));
            // Both D passives slow the opposing W before contact.
            Run(1.7);

            Assert.AreEqual((DashEnd.Collide, DashEnd.Collide), (a.LastDashEnd, b.LastDashEnd));
            Assert.AreEqual((2000f, 2000f), (a.Health, b.Health));
            Assert.AreEqual(120f + Simulation.HullRadius + 1f, b.Position.X - a.Position.X, 1f, "stopped at contact");
            Assert.AreEqual(0f, a.LockRemaining, "no recovery lock after a clash");
        }

        [Test]
        public void W_StunDuringStance_DropsTheDefense()
        {
            var ikki = Ikki(0);
            sim.Apply(ikki, Order.Cast(1, Vector2.Zero));
            Run(0.1);
            sim.ApplyModifier<StunModifier>(ikki, null, 0.5f);
            sim.Step();
            Assert.IsNull(ikki.Casting);
            Assert.IsFalse(ikki.Modifiers.Any(m => m is DefenseModifier));
            Assert.AreEqual(18f, ikki.Abilities[1].CooldownRemaining, 0.02f);
        }

        [Test]
        public void W_Snapshot_CarriesTheDashAndItsEvents()
        {
            var ikki = Ikki(0);
            Dummy(1, 2000f);
            sim.Apply(ikki, Order.Cast(1, Vector2.Zero));
            Run(0.4);
            Assert.IsNotNull(ikki.Dash);
            var mirror = new Simulation(isAuthority: false);
            var bytes = Snapshot(sim);
            using (var r = new BinaryReader(new MemoryStream(bytes))) mirror.ReadState(r);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            for (int i = 0; i < 20; i++) { sim.Step(); mirror.Step(); }
            Assert.AreEqual(sim.GetUnit(0).Position, mirror.GetUnit(0).Position, "the mirror predicts the dash the same");
            Assert.AreEqual(DashEnd.Completed, mirror.GetUnit(0).LastDashEnd);
        }

        [Test]
        public void Wtf_NoCooldowns_EndsRunningOnes_TravelsInSnapshots()
        {
            var ikki = Ikki(0);
            sim.Apply(ikki, Order.Cast(0, Vector2.Zero));
            Run(0.5);
            Assert.Greater(ikki.Abilities[0].CooldownRemaining, 0f);

            sim.Wtf = true;
            Assert.AreEqual(0f, ikki.Abilities[0].CooldownRemaining, "turning it on ends running cooldowns");
            Run(0.2);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, Vector2.Zero)));
            Run(0.5);
            Assert.AreEqual(0f, ikki.Abilities[0].CooldownRemaining, "no cooldown starts");

            var mirror = new Simulation(isAuthority: false);
            using (var r = new BinaryReader(new MemoryStream(Snapshot(sim)))) mirror.ReadState(r);
            Assert.IsTrue(mirror.Wtf);
            Assert.AreEqual(Ticks(0.14), ikki.Abilities[0].MinRecastTicks(1f, wtf: true), 1,
                "the view's recast window drops the cooldown and takes Combat Boost + Cursed Shura shortest cast");
        }

        [Test]
        public void E_TurnsToTheCursor_GoesInvisible_MarkerSlowsAfterItsRange()
        {
            var ikki = Ikki(0);
            var e = (IkkiE)ikki.Abilities[2];
            Assert.AreEqual((1200f, 600f, 150f, 0.5f, 1f, 22f), (e.ProjectileSpeed, e.ProjectileDistance, e.SlowSpeed, e.SlowDuration, e.InvisibilityDuration, e.Cooldown));

            Assert.IsTrue(sim.Apply(ikki, Order.Cast(2, new Vector2(0f, 1000f))));
            Assert.AreEqual(Vector2.UnitY, ikki.Facing, "WC3 SetUnitFacing: instant");
            Assert.IsTrue(ikki.IsInvisible);
            Assert.AreEqual(22f, e.CooldownRemaining, 1e-3f);
            var p = sim.ProjectileOf(ikki, e);
            Run(0.5);
            Assert.AreEqual(600f, p.Position.Y, 1f);
            Run(0.25);
            Assert.AreEqual(600f + 150f * 0.25f, p.Position.Y, 1f, "slow_speed after projectile_distance");
            Run(0.25 + 1.0 / Simulation.TickRate);
            Assert.AreEqual(0, sim.Projectiles.Count, "gone after 600 + 150 * 0.5");
            Assert.IsFalse(ikki.IsInvisible);
            Assert.IsFalse(sim.Apply(ikki, Order.Cast(2, Vector2.Zero)), "E's slot is E again, on cooldown");
            Assert.IsFalse(sim.Apply(ikki, Order.Cast(3, Vector2.Zero)), "no recast without a marker");
        }

        [Test]
        public void EE_LandsOnTheMarker_DefendsDuringTheCast_StrikesAroundTheBlade()
        {
            var ikki = Ikki(0);
            Assert.AreEqual(1.3f, ((IkkiEE)ikki.Abilities[3]).StunDuration, 1e-6f);
            sim.Apply(ikki, Order.Cast(2, new Vector2(1000f, 0f)));
            Run(0.3);
            float x = sim.Projectiles[0].Position.X;
            var near = Dummy(1, x + IkkiEE.StrikeOffset + 230f);
            var far = Dummy(1, x + IkkiEE.StrikeOffset + 260f);
            var behind = Dummy(1, x - 100f);

            Assert.IsTrue(sim.Apply(ikki, Order.Cast(2, Vector2.Zero)), "through E's slot");
            Assert.AreEqual(3, ikki.LastCastAbility);
            Assert.AreEqual(x, ikki.Position.X, 1e-3f);
            Assert.AreEqual(0, sim.Projectiles.Count, "the marker is spent");
            Assert.IsFalse(ikki.IsInvisible, "a cast breaks invisibility");
            Assert.IsTrue(ikki.Modifiers.Any(m => m is DefenseModifier d && d.Angle == 180f && d.Parry == ParryKind.None));

            Run(IkkiEE.StrikeTime - 1.0 / Simulation.TickRate);
            Assert.AreEqual(2000f, near.Health);
            Run(1.0 / Simulation.TickRate);
            Assert.AreEqual(2000f - 65f * 3.176875f, near.Health, 1e-3f);
            Assert.IsTrue(near.IsStunned);
            Assert.AreEqual(1.3f - Simulation.TickDt, near.MaxStunRemaining, 1e-4f);
            Assert.AreEqual(2000f - 65f * 3.176875f, behind.Health, 1e-3f, "an area, not a sector");
            Assert.AreEqual(2000f, far.Health);
            Assert.IsFalse(ikki.Modifiers.Any(m => m is DefenseModifier));
            Assert.AreEqual(IkkiEE.PostCastLock, ikki.LockRemaining, 1e-4f);
        }

        [Test]
        public void EE_StrikeIsBlockedByAFrontalDefenseOfItsLevel()
        {
            var ikki = Ikki(0);
            var guard = sim.Spawn(1, new Vector2(600f, 0f), 2000f, 0f);
            sim.IssueMove(guard, new Vector2(0f, 0f)); // turn to face Ikki's strike
            sim.Apply(ikki, Order.Cast(2, new Vector2(1000f, 0f)));
            Run(0.3);
            sim.ApplyDefense(guard, guard, 1, 5f, 180f, ParryKind.None);
            sim.Apply(ikki, Order.Cast(2, Vector2.Zero));
            Run(IkkiEE.StrikeTime);
            Assert.AreEqual(2000f, guard.Health);
        }

        [Test]
        public void E_InvisibilityEndsOnDamage_MarkerDiesWithIkki_SnapshotCarriesIt()
        {
            var ikki = Ikki(0);
            var enemy = Dummy(1, -300f);
            sim.Apply(ikki, Order.Cast(2, new Vector2(1000f, 0f)));
            Run(0.2);

            var mirror = new Simulation(isAuthority: false);
            var bytes = Snapshot(sim);
            using (var r = new BinaryReader(new MemoryStream(bytes))) mirror.ReadState(r);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            Assert.IsTrue(mirror.GetUnit(0).IsInvisible);
            for (int i = 0; i < 20; i++) { sim.Step(); mirror.Step(); }
            Assert.AreEqual(sim.Projectiles[0].Position, mirror.Projectiles[0].Position, "the mirror predicts the flight the same");

            sim.ApplyDamage(ikki, enemy, 1f);
            Assert.IsFalse(ikki.IsInvisible);
            sim.ApplyDamage(enemy, ikki, 1e6f);
            Assert.AreEqual(0, sim.Projectiles.Count);
        }

        [Test]
        public void Slots_ShowWhatTheirKeyCastsNow()
        {
            var ikki = Ikki(0);
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 9, 4, 5, 10, 12 }, Loadouts.Slots(Loadouts.Ikki), "Q W E D F R T G; E's recast has no key");
            var e = (IkkiE)ikki.Abilities[2];
            Assert.AreSame(e, sim.ActiveForm(ikki, 2));
            sim.Apply(ikki, Order.Cast(2, new Vector2(1000f, 0f)));
            Assert.AreSame(e.Recast, sim.ActiveForm(ikki, 2), "while the marker flies");
            Run(0.1);
            sim.Apply(ikki, Order.Cast(2, Vector2.Zero));
            Assert.AreEqual(0, sim.Projectiles.Count);
            Assert.AreSame(e.Recast, sim.ActiveForm(ikki, 2), "during the recast's own cast, though the marker is spent");
            Run(1.0);
            Assert.AreSame(e, sim.ActiveForm(ikki, 2));
        }

        const int F = 4;

        // F's stance runs out: Ikki is under Combat Boost.
        Unit BoostedIkki()
        {
            var ikki = Ikki(0);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(F, Vector2.Zero)));
            Run(IkkiF.StanceTime);
            Assert.IsNotNull(CombatBoostModifier.Of(ikki));
            return ikki;
        }

        [Test]
        public void F_StanceThenBoost_AgilitySpeedAndLevel()
        {
            var ikki = Ikki(0);
            var f = (IkkiF)ikki.Abilities[F];
            Assert.AreEqual(60f, f.Cooldown);
            Assert.AreEqual(30f, f.Duration);
            sim.Apply(ikki, Order.Cast(F, Vector2.Zero));
            Run(IkkiF.StanceTime - 1.0 / Simulation.TickRate);
            Assert.IsNull(CombatBoostModifier.Of(ikki), "WC3 stance 1.5 s, not the KV's 2");
            Run(1.0 / Simulation.TickRate);
            Assert.AreEqual(65f + 30f, ikki.Agility);
            Assert.AreEqual(650f, ikki.CurrentMoveSpeed);
            Assert.AreEqual(300f, ikki.MoveSpeed, "the base stays");

            sim.Apply(ikki, Order.Cast(1, Vector2.Zero));
            Assert.AreEqual(2, ((DefenseModifier)ikki.Modifiers.First(m => m is DefenseModifier)).Level, "W's stance LVL 1 + 1");

            Run(30.0 + 1.0 / Simulation.TickRate);
            Assert.IsNull(CombatBoostModifier.Of(ikki));
            Assert.AreEqual(65f, ikki.Agility);
            Assert.AreEqual(300f, ikki.CurrentMoveSpeed);
        }

        [Test]
        public void F_StunDuringTheStanceGivesNoBoost()
        {
            var ikki = Ikki(0);
            sim.Apply(ikki, Order.Cast(F, Vector2.Zero));
            Run(1.0);
            sim.ApplyModifier<StunModifier>(ikki, ikki, 0.1f);
            Run(1.0);
            Assert.IsNull(CombatBoostModifier.Of(ikki));
            Assert.AreEqual(60f, ikki.Abilities[F].CooldownRemaining, 1.0, "the cooldown is paid");
        }

        [Test]
        public void F_BoostedQ_FasterCastShorterPause_MoreDamage()
        {
            var ikki = BoostedIkki();
            var front = Dummy(1, 200f);
            sim.Apply(ikki, Order.Cast(0, Vector2.Zero));
            int cast = (int)Math.Ceiling(0.24 * Simulation.TickRate - 1e-3); // the first tick at or past 0.24 s
            for (int i = 1; i < cast; i++) sim.Step();
            Assert.AreEqual(2000f, front.Health);
            sim.Step();
            Assert.AreEqual(2000f - 95f * 1.86875f, front.Health, 1e-3f, "WC3 strike at 0.24 with the agility bonus");
            Assert.AreEqual(IkkiQ.BoostedPostCastLock, ikki.LockRemaining, 1e-4f);
            Assert.AreEqual(2, ((DefenseModifier)ikki.Modifiers.First(m => m is DefenseModifier)).Level);
        }

        [Test]
        public void F_BoostedE2_StrikesAt018()
        {
            var ikki = BoostedIkki();
            sim.Apply(ikki, Order.Cast(2, new Vector2(1000f, 0f)));
            Run(0.3);
            var near = Dummy(1, sim.Projectiles[0].Position.X + IkkiEE.StrikeOffset);
            sim.Apply(ikki, Order.Cast(2, Vector2.Zero));
            int cast = (int)Math.Ceiling(IkkiEE.BoostedStrikeTime * Simulation.TickRate - 1e-3);
            for (int i = 1; i < cast; i++) sim.Step();
            Assert.AreEqual(2000f, near.Health);
            sim.Step();
            Assert.AreEqual(2000f - 95f * 3.176875f, near.Health, 1e-3f);
        }

        [Test]
        public void AttackMove_UnderBoost_BlinksUpToRange_OncePerCooldown_QHitResets()
        {
            var plain = Ikki(1, -2000f);
            Assert.IsTrue(sim.Apply(plain, Order.AttackMove(new Vector2(-1000f, 0f))));
            Assert.AreEqual(-2000f, plain.Position.X, "no boost: a move");
            Assert.AreEqual(new Vector2(-1000f, 0f), plain.MoveTarget);

            var ikki = BoostedIkki();
            Assert.IsTrue(sim.Apply(ikki, Order.AttackMove(new Vector2(0f, 1000f))));
            Assert.AreEqual(new Vector2(0f, 500f), ikki.Position, "teleport_range 500");
            Assert.AreEqual(Vector2.UnitY, ikki.Facing);
            Assert.AreEqual(sim.Tick, ikki.LastBlinkTick);
            Assert.AreEqual(Vector2.Zero, ikki.LastBlinkFrom);
            Assert.IsNull(ikki.MoveTarget);

            Assert.IsTrue(sim.Apply(ikki, Order.AttackMove(new Vector2(0f, 600f))));
            Assert.AreEqual(new Vector2(0f, 500f), ikki.Position, "on cooldown: a move");
            Run(7.9);
            sim.Apply(ikki, Order.AttackMove(ikki.Position + new Vector2(300f, 0f)));
            Assert.AreNotEqual(sim.Tick, ikki.LastBlinkTick, "8 s cooldown");
            Run(0.2);
            var at = ikki.Position;
            sim.Apply(ikki, Order.AttackMove(at + new Vector2(300f, 0f)));
            Assert.AreEqual(at + new Vector2(300f, 0f), ikki.Position, "a shorter blink lands on the point");

            sim.Apply(ikki, Order.AttackMove(at + new Vector2(600f, 0f)));
            Assert.AreEqual(at + new Vector2(300f, 0f), ikki.Position, "the blink just went on cooldown");
            Dummy(1, ikki.Position.X + 200f, ikki.Position.Y);
            sim.Apply(ikki, Order.Cast(0, Vector2.Zero));
            Run(0.5);
            var before = ikki.Position;
            sim.Apply(ikki, Order.AttackMove(before + new Vector2(0f, 400f)));
            Assert.AreEqual(before + new Vector2(0f, 400f), ikki.Position, "a Q hit makes the blink ready");
        }

        [Test]
        public void Boost_RoundTripsThroughASnapshot()
        {
            var ikki = BoostedIkki();
            sim.Apply(ikki, Order.AttackMove(new Vector2(300f, 0f)));
            var mirror = new Simulation(isAuthority: false);
            var bytes = Snapshot(sim);
            using (var r = new BinaryReader(new MemoryStream(bytes))) mirror.ReadState(r);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            var copy = mirror.GetUnit(0);
            Assert.AreEqual(95f, copy.Agility);
            Assert.IsFalse(CombatBoostModifier.Of(copy).BlinkReady);
        }

        [Test]
        public void IkkiEE_TeleportMarksLastTeleportTick()
        {
            var ikki = Ikki(0);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(2, new Vector2(300f, 0f))));
            for (int i = 0; i < 10; i++) sim.Step();
            Assert.Less(ikki.LastTeleportTick, 0);

            Assert.IsTrue(sim.Apply(ikki, Order.Cast(2, Vector2.Zero)));
            Assert.AreEqual(sim.Tick, ikki.LastTeleportTick);
        }

        [Test]
        public void Kill_DuringCast_EmitsCastCancelAndInvokesInterruptHook()
        {
            var ikki = Ikki(0);
            var killer = Dummy(1, 300f);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, new Vector2(300f, 0f))));
            sim.Step();
            Assert.IsNotNull(ikki.Casting);

            sim.ApplyDamage(killer, ikki, 99999f);
            Assert.IsFalse(ikki.IsAlive);
            Assert.IsNull(ikki.Casting);
            Assert.IsTrue(sim.Events.Any(e => e.UnitId == ikki.Id && e.Kind == SimEventKind.CastCancel && e.AbilityIndex == 0),
                "Lethal damage mid-cast must emit CastCancel for the interrupted ability.");
        }

        [Test]
        public void AttackMove_UnderBoost_BlinkBreaksInvisibility()
        {
            var ikki = BoostedIkki();
            sim.ApplyModifier<InvisibleModifier>(ikki, ikki, 5f);
            Assert.IsTrue(ikki.IsInvisible);

            Assert.IsTrue(sim.Apply(ikki, Order.AttackMove(new Vector2(300f, 0f))));
            Assert.AreEqual(new Vector2(300f, 0f), ikki.Position);
            Assert.IsFalse(ikki.IsInvisible, "Combat Boost blink must break invisibility");
        }

        [Test]
        public void G_MirrorMatch_PreservesBaseTimeScaleInsteadOfPinningSlowedScale()
        {
            var ikkiA = Ikki(0, -1000f);
            var ikkiB = Ikki(1, 1000f);
            var bystander = Dummy(1, 0f, 1000f);

            Assert.IsTrue(sim.Apply(ikkiA, Order.Cast(F, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(ikkiB, Order.Cast(F, Vector2.Zero)));
            Run(IkkiF.StanceTime + 0.05);

            // Drop Ikki A to 20% HP so its base G hits the 50% slow cap (0.5x global time).
            sim.ApplyDamage(ikkiB, ikkiA, ikkiA.Health - 400f);
            Assert.IsTrue(sim.Apply(ikkiA, Order.Cast(12, Vector2.Zero)));
            Run(0.1);
            Assert.IsTrue(sim.Apply(ikkiB, Order.Cast(12, Vector2.Zero)));

            // Ikki A's G completes while Ikki B is still finishing its cast under the global slow.
            Run(4.95);
            Assert.IsNotNull(IkkiComboTimeSlowModifier.Of(ikkiA));
            Assert.IsNotNull(ikkiB.Casting);
            Assert.Less(ikkiB.TimeScale, 0.55f, "Ikki B must be slowed by Ikki A's G before its own G completes");

            Run(1.0);
            var slowB = IkkiComboTimeSlowModifier.Of(ikkiB);
            Assert.IsNotNull(slowB);
            Assert.AreEqual(1f, slowB.PinnedScale, 1e-4f, "Mirror G must pin BaseTimeScale, not the slowed effective TimeScale");
            Assert.AreEqual(1f, ikkiB.TimeScale, 1e-4f);
            Assert.AreEqual(1f, ikkiA.TimeScale, 1e-4f);
            Assert.Less(bystander.TimeScale, 0.55f);
        }

        [Test]
        public void T_Hit1CounteredByCapoIIII_SuppressesStunAndSecondHit()
        {
            var ikki = Ikki(0, 0f);
            var lh = sim.Spawn(1, new Vector2(200f, 0f), 5000f, 300f, Loadouts.LeiHeng);
            sim.AddTalentCurrency(lh, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.CapoIIII));
            var lhD = LeiHengD.Of(lh);
            lhD.Ammo = 0;

            Assert.IsTrue(sim.Apply(ikki, Order.Cast(10, Vector2.Zero)));
            Run(1.72); // Inside HeavySlashStage.Swing (past reaction window, ~0.14 s before Strike)
            var t = IkkiT.Of(ikki);
            Assert.AreEqual(HeavySlashStage.Swing, t.Stage);

            int lhDSlot = lh.abilities.IndexOf(lhD);
            Assert.IsTrue(sim.Apply(lh, Order.Cast(lhDSlot, Vector2.Zero)));
            Assert.AreSame(lhD, lh.Casting);

            float hpBefore = lh.Health;
            Run(0.2);
            Assert.AreEqual(1, t.StrikeEvent);
            Assert.AreEqual(hpBefore, lh.Health, 1e-3f, "Capo IIII must intercept T Hit 1 damage");
            Assert.IsFalse(lh.IsStunned, "Countered T Hit 1 must not stun the defender");
            Assert.IsFalse(t.HasTargetMark(ikki, lh.Id, out _), "Countered T Hit 1 must not schedule Hit 2");
            CollectionAssert.DoesNotContain(t.FirstHitIds, lh.Id);

            Run(1.1);
            Assert.AreEqual(hpBefore, lh.Health, 1e-3f, "Countered T Hit 1 must not trigger Hit 2 damage");
            Assert.AreEqual(0, t.SecondHitEvent);
        }

        static long Spread(System.Collections.Generic.HashSet<long> ticks)
        {
            long min = long.MaxValue, max = long.MinValue;
            foreach (var t in ticks) { min = System.Math.Min(min, t); max = System.Math.Max(max, t); }
            return max - min;
        }

        static byte[] Snapshot(Simulation s)
        {
            var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms)) s.WriteState(w);
            return ms.ToArray();
        }
    }
}
