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
    }
}
