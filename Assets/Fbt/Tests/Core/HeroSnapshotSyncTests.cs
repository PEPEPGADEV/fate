using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class HeroSnapshotSyncTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static IEnumerable<string> AllHeroes() => Loadouts.SandboxHeroes;

        [TestCaseSource(nameof(AllHeroes))]
        public void Hero_SpawnsCastsActiveSlotsRoundTripsSnapshotsAndResetsCleanly(string loadout)
        {
            var sim = new Simulation();
            var kv = HeroData.Hero(Loadouts.HeroKey(loadout));
            Assert.IsNotNull(kv, $"Missing KV hero data for {loadout}.");

            var hero = sim.Spawn(0, new Vector2(-200f, 0f), Kv1.Float(kv, "StatusHealth"), Kv1.Float(kv, "MovementSpeed"), loadout);
            var dummy = sim.Spawn(1, new Vector2(200f, 0f), 20000f, 300f, Loadouts.Proto);
            sim.StartMatch(new Vector2(-200f, 0f), new Vector2(200f, 0f), Vector2.Zero, buyTime: 0f);

            SimTest.RoundTrip(sim);

            var slots = Loadouts.Slots(loadout);
            for (int s = 0; s < slots.Count; s++)
            {
                int idx = slots[s];
                if (idx < 0 || idx >= hero.Abilities.Count) continue;
                var ab = hero.Abilities[idx];
                if (ab == null || ab.IsPassive) continue;

                // Try unit-targeted or point-targeted cast and verify mid-cast snapshot parity.
                bool cast = ab.RequiresUnitTargetFor(hero)
                    ? sim.Apply(hero, Order.CastOn(idx, dummy.Id, dummy.Position))
                    : sim.Apply(hero, Order.Cast(idx, dummy.Position));
                if (cast)
                {
                    sim.Step();
                    SimTest.RoundTrip(sim);
                    sim.Step();
                    sim.Step();
                    SimTest.RoundTrip(sim);
                }

                // Reset cooldowns & state cleanly between slot probes via round reset.
                sim.EndRound(0, RoundEndReason.Forced);
                sim.Step();
                SimTest.RoundTrip(sim);
            }
        }

        [Test]
        public void TrueTohnoCombo_EveryTickAcrossStageTransitions_RoundTripsSnapshotCleanly()
        {
            var sim = new Simulation();
            var shiki = sim.Spawn(0, Vector2.Zero, 2000f, 340f, Loadouts.TohnoShiki);
            var victim = sim.Spawn(1, new Vector2(150f, 0f), 20000f, 300f, Loadouts.Proto);
            var d = TohnoShikiD.Of(shiki);
            var ttg = TrueTohnoCombo.Of(shiki);
            Assert.IsNotNull(d);
            Assert.IsNotNull(ttg);

            d.CompleteEvolution(sim, shiki, TohnoEvolution.TrueTohno);
            int gIdx = SimTest.AbilityIndex<TrueTohnoCombo>(shiki);
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(gIdx, victim.Id, victim.Position)));

            var mirror = new Simulation(isAuthority: false);
            int totalTicks = TestTime.Ticks(ttg.CastTimeFor(shiki) + ttg.TotalDuration + 0.25);
            bool sawPlunge = false;
            for (int t = 0; t < totalTicks; t++)
            {
                sim.Step();
                if (ttg.Stage == TrueTohnoComboStage.PlungeAndKill) sawPlunge = true;
                Assert.GreaterOrEqual(ttg.StageElapsed, 0f, $"StageElapsed underflowed at tick {t}");
                var bytes = SimTest.Snapshot(sim);
                Assert.DoesNotThrow(() => SimTest.Restore(mirror, bytes),
                    $"TrueTohnoCombo snapshot failed at tick {t} (stage={ttg.Stage}, elapsed={ttg.StageElapsed})");
            }
            Assert.IsTrue(sawPlunge, "TrueTohnoCombo must traverse all stage transitions through PlungeAndKill");
        }

        [Test]
        public void BillyR_ChannelMarkIntervals_RoundTripsSnapshotEveryTick()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 2000f, 320f, Loadouts.Billy);
            sim.Spawn(1, new Vector2(400f, 0f), 5000f, 300f, Loadouts.Proto);
            var r = BillyR.Of(billy);
            Assert.IsNotNull(r);

            int rIdx = SimTest.AbilityIndex<BillyR>(billy);
            Assert.IsTrue(sim.Apply(billy, Order.Cast(rIdx, new Vector2(500f, 0f))));

            var mirror = new Simulation(isAuthority: false);
            int ticks = TestTime.Ticks(r.CastTimeFor(billy) + r.ChannelDuration + 0.1);
            for (int t = 0; t < ticks; t++)
            {
                sim.Step();
                Assert.GreaterOrEqual(r.MarkAccum, 0f, $"MarkAccum underflowed at tick {t}");
                var bytes = SimTest.Snapshot(sim);
                Assert.DoesNotThrow(() => SimTest.Restore(mirror, bytes),
                    $"BillyR snapshot failed at tick {t} (markAccum={r.MarkAccum})");
            }
        }
    }
}
