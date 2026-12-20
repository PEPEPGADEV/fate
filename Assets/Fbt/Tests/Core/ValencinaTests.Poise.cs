using System.IO;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    /// <summary>Poise and its crits, Scorch on her own Bursts, and what holds AF from decaying.</summary>
    public sealed partial class ValencinaTests
    {
        int CritCues => sim.Events.Count(e => e.Kind == SimEventKind.AbilityCue && e.UnitId == v.Id
            && ValencinaD.DecodeCue(e.SecondaryId, out _, out _) == ValencinaCue.Crit);

        // ---- Poise ----

        [TestCase(0.30, 0)]
        [TestCase(0.45, 2)]
        public void Poise_GrowsByGoldenStrikes(double pressAfter, int expected)
        {
            Press(Q);
            Until(() => ValencinaQ.Of(v).RecastRemaining > 0f);
            Assert.AreEqual(0, d.Poise, "A plain strike gives none.");
            Run(pressAfter);
            Press(Q);
            Until(() => v.Dash != null);
            Assert.AreEqual(expected, d.Poise);
        }

        // ---- The streak of golden presses ----

        [TestCase(0.45, 10, 5)]
        [TestCase(0.30, 10, 0)]
        [TestCase(0.58, 10, 0)]
        [TestCase(0.45, 0, 5)]
        public void Streak_GrowsByAGoldenPress_AndEndsByAMiss(double pressAfter, int drum, int expected)
        {
            sim.Spawn(1, new Vector2(150f, 60f), 5000f, 300f);
            Press(Q);
            Until(() => ValencinaQ.Of(v).RecastRemaining > 0f);
            d.Drum = drum;
            d.Streak = 4;
            d.StreakRemaining = d.PoiseDecayDelay;
            Run(pressAfter);
            Press(Q);
            Until(() => v.Dash != null);
            Assert.AreEqual(expected, d.Streak);
            Until(() => v.Dash == null);
            Assert.AreEqual(expected, d.Streak, "Counted by presses, not by the enemies hit.");
        }

        [Test]
        public void Streak_EndsOutOfCombat_AndSurvivesTheSnapshot()
        {
            d.Streak = 3;
            d.StreakRemaining = d.PoiseDecayDelay;
            Assert.IsTrue(d.HasSnapshotState);
            var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream)) d.WriteState(w);
            d.ResetSnapshotState();
            Assert.AreEqual(0, d.Streak);
            d.ReadState(new BinaryReader(new MemoryStream(stream.ToArray())), sim, v);
            Assert.AreEqual(3, d.Streak);
            Run(d.PoiseDecayDelay - 0.1f);
            Assert.AreEqual(3, d.Streak);
            Run(0.2f);
            Assert.AreEqual(0, d.Streak);
        }

        [TestCase(0, 2)]
        [TestCase(1, 2)]
        [TestCase(3, 0)]
        public void Poise_GrowsByWonAndTiedClashes_NotByLostOnes(int level, int expected)
        {
            Press(Q);
            Until(() => v.Casting != null && v.CastRemaining <= d.CounterBefore - 0.02f);
            PokeNow(level);
            Assert.AreEqual(expected, d.Poise);
        }

        [Test]
        public void Poise_GrowsByARead_AndStopsAtTheMaximum()
        {
            d.Poise = d.PoiseMax - 1;
            Press(E);
            sim.Step();
            PokeNow(2);
            Assert.AreEqual(d.PoiseMax, d.Poise);
        }

        [TestCase(0f, 1f, 11, 0)]
        [TestCase(100f, 1.3f, 5, 2)]
        public void Crit_IsOneRollForAllTargets_AndTakesHalfOfThePoise(float chance, float scale, int left, int cues)
        {
            var other = sim.Spawn(1, new Vector2(150f, 60f), 5000f, 300f);
            d.PoiseCritPct = chance;
            d.Poise = 11;
            d.PoiseDecayRemaining = d.PoiseDecayDelay;
            Press(Q);
            Until(() => enemy.Health < 5000f);
            float expected = sim.EstimateHitDamage(v, enemy, v.Agility * 1.1f * scale, magical: true);
            Assert.AreEqual(expected, 5000f - enemy.Health, 1f);
            Assert.AreEqual(expected, 5000f - other.Health, 1f);
            Assert.AreEqual(left, d.Poise, "The lost half is rounded up and taken once.");
            Assert.AreEqual(cues, CritCues);
        }

        [Test]
        public void CritChance_FollowsTheStacks()
        {
            d.PoiseCritPct = 5f;
            d.Poise = 10;
            Assert.AreEqual(0.5f, d.CritChance, 1e-4f);
            int crits = 0;
            const int rolls = 4000;
            for (int i = 0; i < rolls; i++)
            {
                if (sim.Roll(v, 1) < d.CritChance) crits++;
                sim.Step();
                d.Poise = 10;
            }
            Assert.AreEqual(0.5f, crits / (float)rolls, 0.04f);
        }

        [Test]
        public void Poise_SurvivesTheSnapshot_AndRejectsBadState()
        {
            sim = new Simulation();
            v = sim.Spawn(0, Vector2.Zero, 2000f, 310f, Loadouts.Valencina);
            d = ValencinaD.Of(v);
            d.Poise = 7;
            d.PoiseDecayRemaining = 3f;
            Assert.IsTrue(d.HasSnapshotState);
            var mirror = new Simulation(isAuthority: false);
            using (var r = new BinaryReader(new MemoryStream(Bytes(sim)))) mirror.ReadState(r);
            var read = ValencinaD.Of(mirror.GetUnit(v.Id));
            Assert.AreEqual(7, read.Poise);
            Assert.AreEqual(3f, read.PoiseDecayRemaining);

            d.Poise = d.PoiseMax + 1;
            var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream)) d.WriteState(w);
            Assert.Throws<InvalidDataException>(() => d.ReadState(new BinaryReader(new MemoryStream(stream.ToArray())), sim, v));

            d.OnRoundReset(sim, v);
            Assert.AreEqual(0, d.Poise);
            Assert.IsFalse(d.HasSnapshotState);
        }

        [Test]
        public void Poise_IsPredicted_AndACritComesFromTheServer()
        {
            var link = new SyncTests.Link(Ticks(0.1), loadout: Loadouts.Valencina, remoteAt: new Vector2(300f, 0f));
            var server = ValencinaD.Of(link.ServerUnit);
            server.PoiseCritPct = 0f;
            link.Idle(Ticks(0.5));
            link.Tick(Order.Cast(Q, East));
            LinkGolden(link, Q, East);
            link.Idle(Ticks(0.5));
            Assert.AreEqual(2, server.Poise);
            Assert.AreEqual(2, ValencinaD.Of(link.Client.OwnUnit).Poise);

            server.PoiseCritPct = 100f;
            link.Tick(Order.Cast(W, link.ServerRemote.Position)); // Q2 has passed behind the target
            link.Idle(Ticks(1));
            Assert.Less(server.Poise, 2);
            Assert.AreEqual(server.Poise, ValencinaD.Of(link.Client.OwnUnit).Poise);
            Assert.Less(link.MaxCorrection, 0.01f);
        }

        // ---- What holds AF and Poise ----

        [TestCase(false)]
        [TestCase(true)]
        public void AnyDamage_DealtOrTaken_RestartsTheDecayDelay_AndGivesNoStacks(bool taken)
        {
            d.Future = 5;
            d.Poise = 5;
            d.FutureDecayRemaining = d.FutureDecayDelay;
            d.PoiseDecayRemaining = d.PoiseDecayDelay;
            Run(3.5);
            sim.activeDamageSource = DamageSourceKind.DamageOverTime;
            if (taken) sim.ApplyDamage(enemy, v, 10f);
            else sim.ApplyDamage(v, enemy, 10f);
            sim.activeDamageSource = DamageSourceKind.Ability;
            Run(3.9);
            Assert.AreEqual((5, 5), (d.Future, d.Poise));
            Run(0.2);
            Assert.AreEqual((4, 4), (d.Future, d.Poise));
            Run(1);
            Assert.AreEqual((3, 3), (d.Future, d.Poise));
        }

        [Test]
        public void HerBurn_HoldsTheFuture_UntilItsLastTick()
        {
            d.Future = 5;
            d.FutureDecayRemaining = d.FutureDecayDelay;
            StatusEffects.ApplyBurn(sim, v, enemy, 1, d.Burn);
            int ticks = 0;
            while (d.Future == 5 && ticks < Ticks(20)) { sim.Step(); ticks++; }
            Assert.That(ticks / (float)Simulation.TickRate, Is.InRange(8.4f, 9.1f), "5 s of Burn and then the delay itself.");
        }

        // ---- Scorch ----

        [TestCase(1, 2)]
        [TestCase(4, 2)]
        [TestCase(5, 3)]
        public void Scorch_OfASplitBurst_DealsItsWholeDamage_AndOneBonusBurn(int tremor, int parts)
        {
            float Lose(bool scorch, out int burn)
            {
                SetUp();
                StatusEffects.ApplyBurn(sim, v, enemy, 4, d.Burn);
                StatusEffects.AddTremor(sim, v, enemy, tremor, d.Tremor);
                d.StartBursts(sim, v, enemy, d, parts, 0.3f, scorch);
                // Every part is over, and no Burn tick has seen the bonus stack yet when the parts are this short.
                int bonusTicks = 0;
                for (int i = 0; i < Ticks(1.4); i++)
                {
                    float health = enemy.Health;
                    int before = BurnModifier.Of(enemy).Stacks;
                    sim.Step();
                    if (before > 4 && enemy.Health < health) bonusTicks++;
                }
                burn = BurnModifier.Of(enemy).Stacks;
                // The bonus stack adds half a second of one Burn stack per tick.
                return 5000f - enemy.Health - bonusTicks * sim.EstimateHitDamage(v, enemy, 6f * 0.5f, magical: true);
            }
            float plain = Lose(false, out int plainBurn), scorched = Lose(true, out int scorchedBurn);
            Assert.AreEqual(4, plainBurn);
            Assert.AreEqual(5, scorchedBurn);
            Assert.AreEqual(sim.EstimateHitDamage(v, enemy, 4 * 12f, magical: true), scorched - plain, 1.5f);
        }

        [Test]
        public void Scorch_BelongsToTheReturnOfConiglio_CervoAndDisposal_Only()
        {
            ValencinaPass Strike(ValencinaSeries series, int number) =>
                v.abilities.OfType<ValencinaSeriesStrike>().Single(s => s.Series == series && s.Number == number);
            Assert.IsTrue(v.FindAbility<ValencinaWRecast>().Scorch);
            Assert.IsTrue(d.CervoScorch);
            Assert.IsTrue(Strike(Disposal, 5).Scorch);
            Assert.IsFalse(Strike(Blast, 3).Scorch);
            Assert.IsFalse(Strike(Elefante, 4).Scorch);

            StatusEffects.ApplyBurn(sim, v, enemy, 3, d.Burn);
            Press(W);
            Until(() => Coniglio.RecastRemaining > 0f);
            Press(W, enemy.Position);
            Until(() => enemy.IsStunned);
            Assert.AreEqual(4, BurnModifier.Of(enemy).Stacks, "A plain press spends no round: the stack is Scorch's.");
        }

        [Test]
        public void KillByTheScorchOfDisposal_AfterTheSeries_IsItsKill()
        {
            StatusEffects.ApplyBurn(sim, v, enemy, 10, d.Burn);
            StatusEffects.AddTremor(sim, v, enemy, 3, d.Tremor);
            enemy.Health = 10f;
            Assert.IsFalse(Disposal.Open);
            var last = v.abilities.OfType<ValencinaSeriesStrike>().Single(s => s.Series == Disposal && s.Number == 5);
            d.StartBursts(sim, v, enemy, last, 3, 0.3f, scorch: true);
            Assert.IsFalse(enemy.IsAlive);
            Assert.IsTrue(Disposal.Open);
        }
    }
}
