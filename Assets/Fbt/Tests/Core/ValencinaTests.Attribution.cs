using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    /// <summary>Delayed enemy strikes against her precognition, and what a stun or a death leaves of her chains.</summary>
    public sealed partial class ValencinaTests
    {
        Unit Spawn(string loadout, float x) => sim.Spawn(1, new Vector2(x, 0f), 5000f, 350f, loadout);

        [Test]
        public void LiShuwenR_HasNoLevel_AndIsNotEvaded()
        {
            var li = Spawn(Loadouts.LiShuwen, 300f);
            Assert.IsTrue(sim.Apply(li, Order.CastOn(3, v.Id, v.Position)));
            Until(() => v.Health < v.MaxHealth);
            Assert.AreEqual(29, d.Eye, "One cast costs the eye once.");
            float first = v.Health;
            Run(1.5);
            Assert.Less(v.Health, first, "The later strikes land too.");
            Assert.AreEqual(29, d.Eye);
        }

        [Test]
        public void LiShuwenR_HasNoLevel_AndIsNotReadByE()
        {
            var li = Spawn(Loadouts.LiShuwen, 300f);
            Assert.IsTrue(sim.Apply(li, Order.CastOn(3, v.Id, v.Position)));
            Until(() => li.LastExecuteTick >= 0);
            Press(E);
            Run(1.5);
            Assert.Less(v.Health, v.MaxHealth);
        }

        // Hit 1 and 2 are LVL 2, hit 3 is LVL 3: above the read even when it is the first contact.
        [TestCase(false, true)]
        [TestCase(true, false)]
        public void LeiHengE_IsReadByTheLevelOfTheHitThatLands(bool onlyThird, bool read)
        {
            var lei = Spawn(Loadouts.LeiHeng, 260f);
            if (onlyThird) v.Position = new Vector2(0f, 3000f);
            Assert.IsTrue(sim.Apply(lei, Order.Cast(5, Vector2.Zero)));
            var e = LeiHengE.Of(lei);
            if (onlyThird)
            {
                Until(() => e.Stage == LeiHengEStage.Hit3Coil);
                v.Position = lei.Position + Simulation.SafeForward(lei) * 150f;
            }
            else Until(() => e.Stage == LeiHengEStage.None && lei.CastRemaining <= 0.1f);
            Press(E);
            Run(0.6);
            if (read) Assert.AreEqual(v.MaxHealth, v.Health);
            else Assert.Less(v.Health, v.MaxHealth);
        }

        [Test]
        public void LeiHengRLanding_IsNotAWeakPoke()
        {
            var lei = Spawn(Loadouts.LeiHeng, 500f);
            Assert.IsTrue(sim.Apply(lei, Order.Cast(6, Vector2.Zero)));
            Run(2);
            Assert.Less(v.Health, v.MaxHealth);
        }

        [TestCase(Q, false)]
        [TestCase(W, false)]
        [TestCase(F, false)]
        [TestCase(D, false)]
        [TestCase(R, true)]
        public void AStun_DropsTheOpenFollowUp_ExceptOfR(int skill, bool keeps)
        {
            OpenChain(skill);
            sim.ApplyModifier<StunModifier>(v, enemy, 0.2f);
            sim.Step();
            Assert.AreEqual(keeps, ChainOpen(skill));
            Assert.AreEqual(keeps, d.Rhythm != ValencinaRhythmChain.None);
        }

        [Test]
        public void DeathInAGoldenPass_LeavesNoStrikeFlags()
        {
            var pass = Coniglio.Recast;
            pass.Golden = true;
            sim.ApplyDamage(enemy, v, 100000f);
            Assert.IsFalse(v.IsAlive);
            Assert.IsFalse(pass.Golden);
        }

        [Test]
        public void RoundReset_InsideCervoWithABurntEye_RaisesNoOverheat()
        {
            Press(D);
            sim.Step();
            d.Eye = 0;
            int before = sim.Events.Count;
            d.OnRoundReset(sim, v);
            Assert.IsFalse(d.Overheated);
            Assert.AreEqual(before, sim.Events.Count, "No overheat cue.");
        }

        // A counter stance stuns him out of the skill; a read does not, but the reader is neither launched nor marked.
        [TestCase(false)]
        [TestCase(true)]
        public void ZenitsuR_NeitherLaunchesNorMarks_ACounterOrHerRead(bool herself)
        {
            enemy.Position = new Vector2(0f, 4000f);
            v.Position = herself ? Vector2.Zero : new Vector2(0f, -4000f);
            var zen = Spawn(Loadouts.Zenitsu, 500f);
            Unit target = v;
            if (!herself)
            {
                target = sim.Spawn(0, Vector2.Zero, 5000f, 350f, Loadouts.LiShuwen);
                sim.AddTalentCurrency(target, TalentTier.Red, 1);
                sim.UnlockTalent(target, LiShuwenTalents.GrandmasterFlow);
            }
            Assert.IsTrue(sim.Apply(zen, Order.Cast(7, target.Position)));
            Run(3);
            Assert.IsTrue(sim.Apply(target, Order.Cast(herself ? E : 4, zen.Position)));
            if (zen.Casting != null) sim.Apply(zen, Order.Cast(7, target.Position));
            Run(0.4);
            Assert.AreEqual(target.MaxHealth, target.Health, "The hit was answered.");
            Assert.Less(ZenitsuR.Of(zen).LastAirTick, 0);
            Assert.IsFalse(ZenitsuD.Of(zen).HasMark(target.Id));
        }
    }
}