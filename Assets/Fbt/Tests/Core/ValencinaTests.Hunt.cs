using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    /// <summary>T, Time to Hunt: the Game Target, its hunt and distraction rules.</summary>
    public sealed partial class ValencinaTests
    {
        const int T = 13;

        ValencinaT Hunt => ValencinaT.Of(v);

        void MarkPrey(Unit prey) => Assert.IsTrue(sim.Apply(v, Order.CastOn(T, prey.Id, prey.Position)));

        Unit SpawnOther(Vector2 at) => sim.Spawn(1, at, 5000f, 300f);

        [Test]
        public void T_MarksOneHero_ForTenSeconds_WithoutStoppingHer()
        {
            enemy.Position = new Vector2(1300f, 0f);
            var other = SpawnOther(new Vector2(0f, 600f));
            Assert.IsTrue(sim.Apply(v, Order.Move(new Vector2(0f, -900f))));
            MarkPrey(enemy);
            Assert.IsTrue(v.MoveTarget.HasValue, "An instant mark does not interrupt her walk.");
            Assert.IsTrue(Hunt.HasTargetMark(v, enemy.Id, out float remaining));
            Assert.AreEqual(10f, remaining, 0.05f);
            Assert.AreEqual(30f, Hunt.CooldownRemaining, 0.05f);

            Hunt.CooldownRemaining = 0f;
            MarkPrey(other);
            Assert.IsFalse(Hunt.HasTargetMark(v, enemy.Id, out _), "One prey at a time.");
            Assert.IsTrue(Hunt.HasTargetMark(v, other.Id, out _));
            Run(9.9);
            Assert.AreEqual(other.Id, Hunt.PreyId);
            Run(0.2);
            Assert.AreEqual(-1, Hunt.PreyId);
        }

        [Test]
        public void T_IsClosed_OnAnEmptyEyeBeforeTheOverheat()
        {
            LoseEyeTo(5);
            Press(D);
            sim.Step();
            Press(D);
            Until(() => d.Stage == ValencinaCervoStage.Open && d.BeatRemaining <= 0f);
            Assert.AreEqual(0, d.Eye);
            Assert.IsFalse(d.Overheated);
            Assert.IsFalse(sim.Apply(v, Order.CastOn(T, enemy.Id, enemy.Position)));
        }

        [Test]
        public void TheMark_EndsWithThePrey_TheDispel_TheOverheat_AndTheRound()
        {
            foreach (var (end, name) in new (System.Action, string)[]
            {
                (() => sim.ApplyDamage(null, enemy, 99999f), "death of the prey"),
                (() => sim.Dispel(enemy, strong: false), "dispel"),
                (() => LoseEyeTo(0), "overheat"),
                (() => Hunt.OnRoundReset(sim, v), "round"),
            })
            {
                SetUp();
                MarkPrey(enemy);
                sim.Step();
                Assert.AreEqual(enemy.Id, Hunt.PreyId);
                end();
                sim.Step();
                Assert.AreEqual(-1, Hunt.PreyId, name);
            }
            SetUp();
            LoseEyeTo(0);
            sim.Step();
            Assert.IsFalse(sim.Apply(v, Order.CastOn(T, enemy.Id, enemy.Position)), "No hunt while overheated.");
        }

        [Test]
        public void ThePrey_IsSeenThroughAWall()
        {
            const int w = 24, h = 24;
            var flags = new byte[w * h];
            System.Array.Fill(flags, MapNavGrid.NavWalkable);
            var zones = new byte[w * h];
            System.Array.Fill(zones, MapNavGrid.ZoneArena);
            for (int row = 0; row < h; row++) flags[row * w + 10] = MapNavGrid.NavSightBlocked;
            sim = new Simulation(isAuthority: true, nav: MapNavGrid.Create(w, h, 64f, 0f, 0f, w * 2, h * 2, 32f, flags, zones, new float[w * h * 4]));
            v = sim.Spawn(0, new Vector2(300f, 768f), 2000f, 310f, Loadouts.Valencina);
            enemy = sim.Spawn(1, new Vector2(450f, 768f), 5000f, 300f);
            var other = SpawnOther(new Vector2(1000f, 700f));
            MarkPrey(enemy);
            enemy.Position = new Vector2(1000f, 768f);
            Assert.IsTrue(sim.IsVisibleToTeam(enemy, v.Team));
            Assert.IsFalse(sim.IsVisibleToTeam(other, v.Team));
        }

        [TestCase(F)]
        [TestCase(D)]
        [TestCase(W)]
        public void HuntingDash_RunsThroughOthersUntouched_AndHitsThePrey(int index)
        {
            float preyAt = index == F ? 600f : 350f;
            enemy.Position = new Vector2(preyAt, 0f);
            var other = SpawnOther(new Vector2(150f, 0f));
            MarkPrey(enemy);
            Press(index);
            Until(() => v.Dash != null);
            Until(() => v.Dash == null);
            Assert.AreEqual(5000f, other.Health, "Not the prey.");
            Assert.Less(enemy.Health, 5000f);
            if (index == F) Assert.AreEqual(preyAt - 110f - Simulation.HullRadius, v.Position.X, 1f, "Only the prey stops the thrust.");
        }

        [Test]
        public void Clash_WithThePreyGivesOneMore_WithAnotherHeroCostsTheEye()
        {
            int Future(bool poked, out int eye)
            {
                SetUp();
                var other = SpawnOther(new Vector2(0f, 900f));
                MarkPrey(poked ? enemy : other);
                d.Future = 3;
                d.FutureDecayRemaining = d.FutureDecayDelay;
                Press(Q);
                Until(() => v.Casting != null && v.CastRemaining <= d.CounterBefore - 0.02f);
                PokeNow(1);
                eye = d.Eye;
                return d.Future;
            }
            Assert.AreEqual(6, Future(true, out int preyEye));
            Assert.AreEqual(30, preyEye);
            Assert.AreEqual(3, Future(false, out int otherEye), "A distraction gives no AF.");
            Assert.AreEqual(29, otherEye);
        }

        [Test]
        public void ReadingAnotherHero_IsNoDistraction_ButSheStaysOnThePrey()
        {
            var other = SpawnOther(new Vector2(0f, 400f));
            MarkPrey(other);
            Press(E, new Vector2(-100f, 0f));
            sim.Step();
            PokeNow(2);
            Run(0.5);
            Assert.AreEqual(30, d.Eye);
            Assert.AreEqual(2, d.Future);
            Assert.AreEqual(Vector2.Zero, v.Position, "No free pass at a hero it would run through.");
        }

        [Test]
        public void AHuntingThrust_IsPredictedRightAfterTheMark()
        {
            Unit other = null;
            var link = new SyncTests.Link(Ticks(0.1), (server, _) => other = server.Spawn(1, new Vector2(250f, 0f), 1000f, 300f, Loadouts.Proto),
                Loadouts.Valencina, new Vector2(600f, 0f));
            link.Idle(Ticks(0.5));
            link.Tick(Order.CastOn(T, link.ServerRemote.Id, link.ServerRemote.Position));
            link.Tick(Order.Cast(F, East));
            link.Idle(Ticks(1));
            Assert.Less(link.MaxCorrection, 0.01f);
            Assert.AreEqual(1000f, other.Health);
            Assert.AreEqual(link.ServerRemote.Id, ValencinaT.Of(link.Client.OwnUnit).PreyId);
            Assert.Greater(link.ServerUnit.Position.X, 400f);
        }
    }
}