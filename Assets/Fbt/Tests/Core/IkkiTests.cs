using System;
using System.IO;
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
        public void LoadData()
        {
            HeroData.Load(File.ReadAllText(DataDir + "ikki.kv.txt"));
            HeroData.Load(File.ReadAllText(DataDir + "ikki_abilities.kv.txt"));
        }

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

            Assert.AreEqual(2000f - 65f * 2.5f, front.Health, 1e-3f);
            Assert.AreEqual(2000f - 65f * 2.5f, side.Health, 1e-3f, "230 degrees reach the sides");
            Assert.AreEqual(2000f, behind.Health);
            Assert.AreEqual(2000f, far.Health);
            Assert.IsTrue(front.IsStunned);
            Assert.AreEqual(3.5f, q.CooldownRemaining, 1e-3f);
            Assert.AreEqual(0, ikki.LastExecuteAbility);
            Assert.AreEqual(sim.Tick, ikki.LastExecuteTick);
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
            Assert.AreEqual(1000f - 162.5f, remote.Health, 1e-3f);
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
            Assert.AreEqual(1000f - 162.5f, own.Health, 1e-3f);
            Assert.AreEqual(link.ServerUnit.Position.X, own.Position.X, 0.01f);
            Assert.AreEqual(link.ServerUnit.Position.Y, own.Position.Y, 0.01f, "the move ordered during the stun is not predicted through it");
            Assert.Greater(own.Position.X, 70f, "pushed away from the striker");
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
