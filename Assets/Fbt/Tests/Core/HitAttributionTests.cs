using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    /// <summary>
    /// A hit that lands after its cast or dash is over still reaches <see cref="IIncomingHitInterceptor"/> with its real
    /// ability, LVL and cast, for every hero with delayed strikes.
    /// </summary>
    public sealed class HitAttributionTests
    {
        sealed class Recorder : Ability, IIncomingHitInterceptor
        {
            public readonly List<IncomingHit> Hits = new List<IncomingHit>();
            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }
            bool IIncomingHitInterceptor.InterceptHit(Simulation sim, Unit owner, in IncomingHit hit, ref float amount)
            {
                Hits.Add(hit);
                return false;
            }
        }

        /// <summary>Strikes 0.3 s after its cast, whatever the caster does meanwhile.</summary>
        sealed class LateStrike : Ability
        {
            float wait;
            int targetId;
            public int Level = 3;
            public override int BaseCombatLevel => Level;
            public override bool RequiresUnitTarget => true;
            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
            {
                wait = 0.3f;
                targetId = target.Unit.Id;
            }
            internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
            {
                if (wait <= 0f) return;
                wait -= dt;
                if (wait <= 0f) sim.ApplyDamage(caster, sim.GetUnit(targetId), 100f);
            }
        }

        sealed class LongCast : Ability
        {
            public override int BaseCombatLevel => 1;
            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }
        }

        Simulation sim;
        Unit dummy;
        Recorder recorder;

        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void SetUp()
        {
            sim = new Simulation();
            dummy = sim.Spawn(0, Vector2.Zero, 50000f, 300f);
            recorder = dummy.AddAbility(new Recorder());
        }

        void Run(double seconds)
        {
            for (int i = Ticks(seconds); i > 0; i--) sim.Step();
        }

        Unit CastAt(string loadout, int index, float distance, double seconds)
        {
            var enemy = sim.Spawn(1, new Vector2(distance, 0f), 5000f, 350f, loadout);
            enemy.Facing = enemy.FacingGoal = new Vector2(-1f, 0f);
            var order = enemy.Abilities[index].RequiresUnitTarget ? Order.CastOn(index, dummy.Id, dummy.Position) : Order.Cast(index, dummy.Position);
            Assert.IsTrue(sim.Apply(enemy, order));
            Run(seconds);
            return enemy;
        }

        string Levels => string.Join(",", recorder.Hits.Select(h => h.Level));

        [TestCase(Loadouts.LeiHeng, 5, 250f, "2,2,3")]
        [TestCase(Loadouts.LeiHeng, 6, 500f, "2")]
        [TestCase(Loadouts.LiShuwen, 3, 300f, "-1,-1,-1,-1,-1,-1")] // no LVL of its own
        [TestCase(Loadouts.Ikki, 1, 0f, "1")]
        [TestCase(Loadouts.Ikki, 10, 150f, "1,1")]
        public void DelayedHits_CarryTheirAbilityLevelAndCast(string loadout, int index, float distance, string levels)
        {
            // 0 = just past the dash: only the strike at its end reaches.
            if (distance == 0f) distance = HeroData.Value(IkkiW.Name, "dash_distance") + 150f;
            var enemy = CastAt(loadout, index, distance, 4);
            Assert.AreEqual(levels, Levels, $"Last dash ended by {enemy.LastDashEnd} at {enemy.Position}.");
            Assert.IsTrue(recorder.Hits.All(h => h.AbilityIndex == index), "Every hit names its ability.");
            Assert.AreEqual(1, recorder.Hits.Select(h => h.Cast).Distinct().Count(), "One cast, one identity.");
            Assert.AreEqual((int)enemy.LastCastTick, recorder.Hits[0].Cast.Tick);
            Assert.AreEqual(enemy.Abilities[index].RequiresUnitTarget, recorder.Hits[0].Targeted);
        }

        [TestCase(Loadouts.LeiHeng, 0, 250f, 1)]
        [TestCase(Loadouts.LiShuwen, 8, 100f, 3)]
        [TestCase(Loadouts.LiShuwen, 2, 250f, 2)]
        public void EveryHitOfASeries_KeepsItsLevel(string loadout, int index, float distance, int level)
        {
            CastAt(loadout, index, distance, 4);
            Assert.Greater(recorder.Hits.Count, 0);
            Assert.IsTrue(recorder.Hits.All(h => h.AbilityIndex == index && h.Level == level),
                string.Join(" ", recorder.Hits.Select(h => $"{h.AbilityIndex}:{h.Level}")));
        }

        [Test]
        public void ZenitsuFinisher_HasNoLevelOfItsOwn_AndCountsAsUnknown()
        {
            var zen = sim.Spawn(1, new Vector2(300f, 0f), 5000f, 350f, Loadouts.Zenitsu);
            Assert.IsTrue(sim.Apply(zen, Order.Cast(7, dummy.Position)));
            Run(2);
            Assert.IsTrue(sim.Apply(zen, Order.Cast(7, dummy.Position)));
            Run(2);
            Assert.AreEqual("7:1 1:-1", string.Join(" ", recorder.Hits.Select(h => $"{h.AbilityIndex}:{h.Level}")));
        }

        [Test]
        public void LateHit_IsNotCreditedToTheSkillStartedMeanwhile()
        {
            var enemy = sim.Spawn(1, new Vector2(200f, 0f), 2000f, 300f);
            enemy.AddAbility(new LateStrike());
            enemy.AddAbility(new LongCast { CastTime = 1f });
            Assert.IsTrue(sim.Apply(enemy, Order.CastOn(0, dummy.Id, dummy.Position)));
            int castTick = (int)enemy.LastCastTick;
            sim.Step();
            sim.Step();
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(1, dummy.Position)));
            Run(0.4);
            Assert.IsNotNull(enemy.Casting, "The other skill is still being cast.");
            var hit = recorder.Hits.Single();
            Assert.AreEqual(0, hit.AbilityIndex);
            Assert.AreEqual(3, hit.Level);
            Assert.AreEqual(castTick, hit.Cast.Tick);
            Assert.IsTrue(hit.Targeted);
        }

        [Test]
        public void LeiHengCounterSlashes_HaveTheirOwnLevel_NotOfTheReloadDefense()
        {
            var lei = sim.Spawn(1, new Vector2(200f, 0f), 5000f, 350f, Loadouts.LeiHeng);
            sim.AddTalentCurrency(lei, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(lei, LeiHengTalents.CapoIIII));
            LeiHengD.Of(lei).Ammo = 1;
            Assert.IsTrue(sim.Apply(lei, Order.Cast(4, dummy.Position)));
            sim.Step();
            sim.ApplyDamage(dummy, lei, 10f);
            Run(0.6);
            Assert.AreEqual("4:3 4:3", string.Join(" ", recorder.Hits.Select(h => $"{h.AbilityIndex}:{h.Level}")));
        }

        [Test]
        public void HitOutsideAnySkill_HasAnUnknownLevel()
        {
            var enemy = sim.Spawn(1, new Vector2(200f, 0f), 2000f, 300f);
            sim.ApplyDamage(enemy, dummy, 10f);
            Assert.AreEqual(-1, recorder.Hits.Single().AbilityIndex);
            Assert.AreEqual(IncomingHit.UnknownLevel, recorder.Hits.Single().Level);
        }
    }
}