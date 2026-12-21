using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    // The two red talents: Contrappunto (E inside a series) and Candela (full AF for a burning eye).
    public sealed partial class ValencinaTests
    {
        ValencinaE Read => v.FindAbility<ValencinaE>();

        static void Learn(Simulation world, Unit hero, int node)
        {
            Assert.IsTrue(TalentCatalog.TryGetNode(hero.Loadout, node, out var def));
            world.AddTalentCurrency(hero, def.Tier, 1);
            Assert.IsTrue(world.UnlockTalent(hero, node));
        }

        static ValencinaRhythmChain ChainOf(int skill) => skill switch
        {
            Q => ValencinaRhythmChain.Q, W => ValencinaRhythmChain.W, F => ValencinaRhythmChain.F, R => ValencinaRhythmChain.R, _ => ValencinaRhythmChain.Cervo,
        };

        bool Striking => v.Casting != null || v.Dash != null || d.Stage == ValencinaCervoStage.Windup;

        // ---- Candela ----

        [Test]
        public void Candela_HoldsTheFuture_AndBurnsTheEyeOnlyFromTheFirstHitOnAHero()
        {
            Learn(sim, v, ValencinaTalents.Candela);
            enemy.Position = new Vector2(2000f, 0f);
            Run(6);
            Assert.AreEqual((10, 30, false), (d.Future, d.Eye, d.Lit), "Full AF without a fight, and it costs nothing yet.");
            enemy.Position = new Vector2(200f, 0f);
            Press(Q);
            Until(() => d.Lit);
            enemy.Position = new Vector2(3000f, 0f);
            Run(6.1);
            Assert.AreEqual((10, 24), (d.Future, d.Eye), "Out of combat the eye burns on.");
            Until(() => d.Overheated, 30);
            Assert.AreEqual((0, false), (d.Future, d.Lit));
            Until(() => !d.Overheated, 20);
            Run(3);
            Assert.AreEqual((10, 30, false), (d.Future, d.Eye, d.Lit), "The next candle waits for its own first hit.");
        }

        [TestCase(false, 3, 5)]
        [TestCase(true, 5, 10)]
        public void Candela_AMissedPress_CostsMoreEye_AndNoFuture(bool candela, int eye, int future)
        {
            if (candela) Learn(sim, v, ValencinaTalents.Candela);
            OpenChain(Q);
            d.Future = 10;
            d.FutureDecayRemaining = 4f;
            d.PeakElapsed = 0f;
            Press(Q);
            Until(() => d.MissPending);
            int before = 0;
            for (int i = 0; i < Ticks(1) && d.MissPending; i++)
            {
                before = d.Eye;
                d.PeakElapsed = 0f;
                sim.Step();
            }
            Assert.AreEqual((eye, future), (before - d.Eye, d.Future));
        }

        [Test]
        public void Candela_LeavesWithTheTalent_AndWithTheRound()
        {
            Learn(sim, v, ValencinaTalents.Candela);
            Press(Q);
            Until(() => d.Lit);
            d.OnRoundReset(sim, v);
            Assert.IsFalse(d.Lit);
            Press(W);
            Until(() => d.Lit);
            Assert.IsTrue(sim.ResetTalents(v));
            Assert.IsFalse(d.Lit);
            Run(5.1);
            Assert.Less(d.Future, 10, "AF decays again.");
        }

        // ---- Contrappunto ----

        [TestCase(Q)]
        [TestCase(W)]
        [TestCase(F)]
        [TestCase(R)]
        [TestCase(D)]
        public void Contrappunto_AGoldenE_MakesTheNextStrike_AndAReadKeepsTheSeries(int skill)
        {
            Learn(sim, v, ValencinaTalents.Contrappunto);
            OpenChain(skill);
            int poise = d.Poise;
            PressGolden(E, enemy.Position);
            Assert.IsTrue(Striking, "The strike starts with the press.");
            Assert.AreEqual(ChainOf(skill), Read.Chain);
            Assert.IsFalse(d.MissPending);
            sim.Step();
            enemy.CastRemaining = 0f;
            PokeNow(2);
            Assert.AreEqual(2000f, v.Health, 0.01f, "Read.");
            Assert.IsFalse(Read.WindowOpen);
            Assert.AreEqual(30, d.Eye);
            Assert.AreEqual(0f, Read.CooldownRemaining, "A read inside a series gives E back.");
            Assert.IsTrue(Striking, "She strikes on: no free Coniglio in between.");
            Until(() => !Striking);
            Run(0.05);
            Assert.AreEqual(poise + d.PoisePerGolden + d.PoisePerClash, d.Poise, "A golden strike and a read.");
            Assert.AreEqual(skill != Q && skill != W, ChainOpen(skill), "The series goes on where it has another strike.");
            Run(0.4);
            Assert.AreEqual(30, d.Eye, "A used window is not a miss.");
        }

        [TestCase(Q)]
        [TestCase(W)]
        [TestCase(F)]
        [TestCase(R)]
        [TestCase(D)]
        public void Contrappunto_ThatReadsNothing_CostsTheEyeAndTheSeries(int skill)
        {
            Learn(sim, v, ValencinaTalents.Contrappunto);
            OpenChain(skill);
            PressGolden(E, enemy.Position);
            float health = enemy.Health;
            Until(() => !Read.WindowOpen);
            Run(0.02);
            Assert.AreEqual(27, d.Eye);
            Assert.IsFalse(Read.WindowOpen);
            Assert.Greater(Read.CooldownRemaining, 0f, "Nothing read: E keeps its cooldown.");
            Until(() => !Striking);
            Run(0.05);
            Assert.Less(enemy.Health, health, "The golden strike itself landed.");
            Assert.IsFalse(ChainOpen(skill));
            Assert.AreEqual((ValencinaRhythmChain.None, false), (d.Rhythm, d.CutPending));
        }

        // A slow strike outlives the 0.4 s: the read holds until it ends, then the series ends with it.
        [TestCase(F)]
        [TestCase(D)]
        public void Contrappunto_TheReadLastsTheWholeStrike(int skill)
        {
            Learn(sim, v, ValencinaTalents.Contrappunto);
            OpenChain(skill);
            PressGolden(E, enemy.Position);
            sim.Step();
            Read.WindowRemaining = 0.01f;
            sim.Step();
            Assert.IsTrue(Read.WindowOpen && Striking, "The read holds while she strikes.");
            float health = enemy.Health;
            Until(() => !Striking);
            Run(0.05);
            Assert.Less(enemy.Health, health);
            Assert.IsFalse(Read.WindowOpen);
            Assert.IsFalse(ChainOpen(skill));
            Assert.IsFalse(d.CutPending);
            Assert.AreEqual(ValencinaRhythmChain.None, d.Rhythm);
        }

        [TestCase(Q)]
        [TestCase(F)]
        [TestCase(D)]
        public void Contrappunto_OutsideTheZone_IsAnOrdinaryMiss_AndReadsNothing(int skill)
        {
            Learn(sim, v, ValencinaTalents.Contrappunto);
            OpenChain(skill);
            Press(E, enemy.Position);
            Until(() => d.MissPending);
            Assert.IsFalse(Read.WindowOpen);
            Assert.Greater(Read.CooldownRemaining, 0f);
            Until(() => !d.MissPending);
            Run(0.5);
            Assert.AreEqual(27, d.Eye, "One price.");
            Assert.IsFalse(ChainOpen(skill));
        }

        [Test]
        public void Contrappunto_OutsideASeries_EStandsAndReads_AndTheEvasionStays()
        {
            Learn(sim, v, ValencinaTalents.Contrappunto);
            PokeNow(0);
            Assert.AreEqual(2000f, v.Health, 0.01f, "Her passive evasion stays.");
            enemy.Abilities[0].CooldownRemaining = 0f;
            Press(E);
            sim.Step();
            Assert.AreEqual((true, ValencinaRhythmChain.None), (Read.WindowOpen, Read.Chain));
            PokeNow(2);
            Assert.AreEqual(2000f, v.Health, 0.01f);
            Assert.Greater(Read.CooldownRemaining, 0f, "Only a read inside a series gives E back.");
            Until(() => v.Dash != null); // the free Coniglio
        }

        [Test]
        public void Contrappunto_AnEPressedInsideTheStrike_IsDroppedWithTheOtherEarlyPresses()
        {
            Learn(sim, v, ValencinaTalents.Contrappunto);
            Press(F, enemy.Position);
            Until(() => v.Dash != null);
            Press(E, enemy.Position);
            Until(() => ChainOpen(F));
            Run(0.1);
            Assert.AreEqual((0f, false), (Read.CooldownRemaining, d.MissPending));
            Assert.IsTrue(ChainOpen(F));
        }

        // Dashes are judged before either hits: without the read of a clash the equal one would cancel her strike.
        [TestCase(false)]
        [TestCase(true)]
        public void Contrappunto_ReadsADashThatMeetsHers(bool reads)
        {
            if (reads) Learn(sim, v, ValencinaTalents.Contrappunto);
            OpenChain(Q);
            enemy.Position = v.Position + new Vector2(450f, 0f);
            var rush = enemy.AddAbility(new Rush { Level = 2 });
            PressGolden(reads ? E : Q, enemy.Position);
            Until(() => v.Dash != null);
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(enemy.Abilities.Count - 1, v.Position)));
            float health = enemy.Health;
            Run(0.3);
            Assert.AreEqual(2000f, v.Health);
            Assert.AreEqual(reads, rush.Ended != DashEnd.Collide, rush.Ended.ToString());
            Assert.AreEqual(reads, enemy.Health < health, "Her strike went through.");
            Assert.AreEqual(30, d.Eye);
        }

        sealed class Bolt : Ability
        {
            public int Level = 1;
            public ProjectileEnd? Ended;
            public override int BaseCombatLevel => Level;
            public override bool HasCombatLevel => true;
            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) =>
                sim.LaunchProjectile(caster, this, target.Point - caster.Position, 1500f, 1200f, 0.8f, ProjectileParams.Linear(64f, Level));
            protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target) => sim.ApplyDamage(source, target, 100f);
            protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason) => Ended = reason;
        }

        // Her strike meets a shot before the shot meets her body: the read must happen at that meeting.
        [TestCase(Q)]
        [TestCase(F)]
        [TestCase(D)]
        public void Contrappunto_ReadsAShotThatMeetsHerStrike(int skill)
        {
            Learn(sim, v, ValencinaTalents.Contrappunto);
            OpenChain(skill);
            enemy.Position = v.Position + new Vector2(700f, 0f);
            var bolt = enemy.AddAbility(new Bolt { Level = 1 });
            PressGolden(E, enemy.Position);
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(enemy.Abilities.Count - 1, v.Position)));
            Until(() => bolt.Ended != null);
            Run(0.05);
            Assert.AreEqual(2000f, v.Health, "Not hit.");
            Assert.AreEqual(30, d.Eye, "Read, not an empty E.");
            Assert.AreEqual(0f, Read.CooldownRemaining, "A read inside a series gives E back.");
        }

        // Whatever the strike of an E clashes with is read, even a dash above the LVL the eye reads.
        [Test]
        public void Contrappunto_AnythingTheStrikeClashesWith_IsRead()
        {
            Learn(sim, v, ValencinaTalents.Contrappunto);
            OpenChain(Q);
            enemy.Position = v.Position + new Vector2(450f, 0f);
            var rush = enemy.AddAbility(new Rush { Level = 3 });
            PressGolden(E, enemy.Position);
            Until(() => v.Dash != null);
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(enemy.Abilities.Count - 1, v.Position)));
            Until(() => rush.Ended != null);
            Assert.AreEqual(0f, Read.CooldownRemaining, "Read: E is back.");
            Assert.IsFalse(Read.WindowOpen);
        }

        // A shot her strike broke never reaches the window of the E after it: it is that read.
        [Test]
        public void Contrappunto_AShotTheLastStrikeBroke_IsReadByTheNextE()
        {
            Learn(sim, v, ValencinaTalents.Contrappunto);
            enemy.Position = v.Position + new Vector2(700f, 0f);
            var bolt = enemy.AddAbility(new Bolt { Level = 1 });
            Press(R, enemy.Position);
            Until(() => v.Dash != null);
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(enemy.Abilities.Count - 1, v.Position)));
            Until(() => bolt.Ended != null);
            Assert.AreEqual(2000f, v.Health, "Broken by her lunge.");
            Assert.Greater(d.ReadCredit, 0f);
            Until(() => ChainOpen(R));
            PressGolden(E, enemy.Position);
            Assert.AreEqual(0f, d.ReadCredit);
            Assert.AreEqual(0f, Read.CooldownRemaining, "Read at once: E is back.");
            Assert.AreEqual(30, d.Eye);
            Assert.IsFalse(Read.WindowOpen);
        }

        [Test]
        public void Contrappunto_IsPredictedThroughDelay()
        {
            // An enemy in sight but off her line: an empty read costs eye only in a fight.
            var link = new SyncTests.Link(Ticks(0.1), loadout: Loadouts.Valencina, remoteAt: new Vector2(0f, 1000f));
            Learn(link.Server, link.ServerUnit, ValencinaTalents.Contrappunto);
            link.Idle(Ticks(0.5));
            link.Tick(Order.Cast(D, East));
            LinkGolden(link, E, East);
            link.Idle(Ticks(1.5));
            Assert.Less(link.MaxCorrection, 0.01f);
            foreach (var unit in new[] { link.ServerUnit, link.Client.OwnUnit })
            {
                Assert.AreEqual((27, ValencinaCervoStage.None), (ValencinaD.Of(unit).Eye, ValencinaD.Of(unit).Stage));
                Assert.IsFalse(unit.FindAbility<ValencinaE>().WindowOpen);
                Assert.Greater(unit.Position.X, 480f, "The lunge and one step.");
            }
        }

        [Test]
        public void RedTalents_SurviveTheSnapshot()
        {
            sim = new Simulation();
            v = sim.Spawn(0, Vector2.Zero, 2000f, 310f, Loadouts.Valencina);
            enemy = sim.Spawn(1, new Vector2(200f, 0f), 5000f, 300f, Loadouts.Proto);
            d = ValencinaD.Of(v);
            Learn(sim, v, ValencinaTalents.Contrappunto);
            OpenChain(F);
            PressGolden(E, enemy.Position);
            sim.Step();
            Assert.AreEqual(ValencinaRhythmChain.F, Read.Chain);
            RoundTrip();
            Read.WindowRemaining = 0.01f;
            sim.Step();
            Assert.IsTrue(Read.WindowOpen && d.IsMakingStrike(v), "The read holds while she strikes.");
            RoundTrip();
            Run(2);
            Assert.IsTrue(sim.ResetTalents(v));
            Learn(sim, v, ValencinaTalents.Candela);
            Press(R, enemy.Position);
            Until(() => d.Lit);
            RoundTrip();
            d.ReadCredit = 1f;
            RoundTrip();
        }

        [Test]
        public void TheRelic_PaysForAYellowAndARedTalent()
        {
            Assert.IsTrue(sim.GiveHeroRelic(v));
            for (int i = 0; i < TalentCatalog.TotalCount; i++)
                Assert.AreEqual(i >= ValencinaTalents.Contrattempo, TalentCatalog.CanUnlock(sim, v, i), $"Node {i}");
            sim.AddTalentCurrency(v, TalentTier.White, 1);
            for (int i = 0; i < 8; i++) Assert.IsTrue(TalentCatalog.CanUnlock(sim, v, i), $"White {i}");
        }

        [Test]
        public void Candela_UnlitAtPeak_IsFalseImmediatelyAfterReadStateRoundTrip()
        {
            sim = new Simulation();
            v = sim.Spawn(0, Vector2.Zero, 2000f, 310f, Loadouts.Valencina);
            enemy = sim.Spawn(1, new Vector2(200f, 0f), 5000f, 300f, Loadouts.Proto);
            d = ValencinaD.Of(v);
            Learn(sim, v, ValencinaTalents.Candela);
            Assert.AreEqual(d.FutureMax, d.Future);
            Assert.IsTrue(d.HasCandle);
            Assert.IsFalse(d.Lit);
            Assert.IsFalse(d.AtPeak, "Unlit Candela must not be AtPeak on authority.");

            var bytes = Bytes(sim);
            var mirror = new Simulation(isAuthority: false);
            using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(bytes)))
                mirror.ReadState(r);

            var mirrorD = ValencinaD.Of(mirror.GetUnit(v.Id));
            Assert.AreEqual(d.FutureMax, mirrorD.Future);
            Assert.IsTrue(mirrorD.HasCandle, "Mirror must restore Candela flag immediately in ReadState.");
            Assert.IsFalse(mirrorD.Lit);
            Assert.IsFalse(mirrorD.AtPeak, "AtPeak with unlit Candela must stay false immediately after ReadState before Step().");
        }
    }
}
