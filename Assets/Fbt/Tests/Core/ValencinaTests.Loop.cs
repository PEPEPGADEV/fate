using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    /// <summary>Her round: AF grows by strikes and clashes, its peak burns the eye, an empty eye overheats, the exit opens the second lap.</summary>
    public sealed partial class ValencinaTests
    {
        [TestCase(20, 3)]
        [TestCase(19, 2)]
        public void Future_GrowsByTheFirstAndTheGoldenStrikes_OncePerStrike_FasterWithAClearEye(int eye, int expected)
        {
            SpawnOther(new Vector2(150f, 60f));
            LoseEyeTo(eye);
            OpenChain(Q);
            Assert.AreEqual(1, d.Future, "Two heroes hit, one strike.");
            PressGolden(Q);
            Until(() => v.Dash != null);
            Until(() => v.Dash == null);
            Assert.AreEqual(expected, d.Future);
        }

        [Test]
        public void Future_IsNotGivenForAnEmptySwing_AMaster_OrABasicAttack()
        {
            enemy.Position = new Vector2(0f, 900f);
            var master = sim.Spawn(1, new Vector2(200f, 0f), 5000f, 300f);
            master.Kind = UnitKind.Master;
            master.MasterState = MasterState.Active;
            OpenChain(Q);
            Assert.Less(master.Health, 5000f);
            Assert.AreEqual(0, d.Future);
            PressGolden(Q);
            Until(() => v.Dash != null);
            Until(() => v.Dash == null);
            Assert.AreEqual(0, d.Future);
            Assert.AreEqual(2, d.Poise, "Gold is gold, the strike only found no hero.");

            SetUp();
            enemy.Position = new Vector2(120f, 0f);
            Assert.IsTrue(sim.Apply(v, Order.AttackUnit(enemy.Id, enemy.Position)));
            Run(1);
            Assert.Less(enemy.Health, 5000f);
            Assert.AreEqual(0, d.Future);
        }

        [Test]
        public void Peak_BurnsTheEyeEverySecond_AndAClashThereIsFree()
        {
            d.Future = 9;
            d.FutureDecayRemaining = 4f;
            Run(2);
            Assert.AreEqual(30, d.Eye, "Below the peak the eye holds.");
            d.Future = 10;
            d.FutureDecayRemaining = 4f;
            Run(0.9);
            Assert.AreEqual(30, d.Eye);
            Run(0.2);
            Assert.AreEqual(29, d.Eye);
            Press(Q);
            Until(() => v.Casting != null && v.CastRemaining <= d.CounterBefore - 0.02f);
            PokeNow(1);
            Assert.AreEqual((29, 10), (d.Eye, d.Future));
            d.FutureDecayRemaining = 4f;
            Run(2.5);
            Assert.AreEqual(27, d.Eye, "2.7 s later: two more.");
            d.Future = 9;
            Run(1.5);
            Assert.AreEqual(27, d.Eye, "Off the peak the fire is out.");
        }

        [Test]
        public void Peak_IsPredicted_DownIntoTheOverheat()
        {
            var link = new SyncTests.Link(Ticks(0.1), loadout: Loadouts.Valencina, remoteAt: new Vector2(3000f, 0f));
            link.Idle(Ticks(0.5));
            var server = ValencinaD.Of(link.ServerUnit);
            server.Eye = 2;
            server.Future = 10;
            server.FutureDecayRemaining = 4f;
            link.Idle(Ticks(1.5));
            Assert.AreEqual((1, 1), (server.Eye, ValencinaD.Of(link.Client.OwnUnit).Eye));
            link.Tick(Order.Move(new Vector2(0f, 5000f)));
            link.Idle(Ticks(1.5));
            Assert.IsTrue(server.Overheated && ValencinaD.Of(link.Client.OwnUnit).Overheated);
            Assert.Less(link.MaxCorrection, 0.01f, "She slows down on the same tick for both.");
        }

        // ---- A missed press and control ----

        [TestCase(false, 30)]
        [TestCase(true, 27)]
        public void AMissedPress_StunnedBeforeTheStrike_CostsNothing_AndInsideItDoes(bool striking, int eye)
        {
            OpenChain(Q);
            Until(() => d.BeatRemaining <= 0f);
            Press(Q);
            if (striking) Until(() => v.Dash != null);
            sim.ApplyModifier<StunModifier>(v, enemy, 0.2f);
            Run(0.3);
            Assert.AreEqual(eye, d.Eye);
            Assert.AreEqual(striking ? 0 : 1, d.Future);
            Assert.IsFalse(d.MissPending);
        }

        // ---- Overheat ----

        [Test]
        public void EmptyEye_Overheats_FifteenSeconds_AndTheExitStartsTheSecondLap()
        {
            d.Future = 3;
            d.Drum = 4;
            LoseEyeTo(0);
            Assert.IsTrue(d.Overheated);
            Assert.AreEqual(0, d.Future);
            Assert.AreEqual(10f, d.Heat);
            Assert.IsFalse(sim.Apply(v, Order.Cast(E, East)), "No E in overheat.");
            PokeNow(0);
            Assert.Less(v.Health, 2000f, "No precognition in overheat.");
            Run(7.4);
            Assert.AreEqual(5f, d.Heat, 0.1f, "Half cold; a taken hit delays nothing.");
            Run(7.4);
            Assert.IsTrue(d.Overheated);
            Run(0.3);
            Assert.IsFalse(d.Overheated);
            Assert.AreEqual((30, 0, 10, true), (d.Eye, d.Future, d.Drum, Disposal.Open));
        }

        [Test]
        public void OverheatedStrike_IsHalfOfItself_ButALostClashTakesNothingMore_AndCoolsHer()
        {
            LoseEyeTo(0);
            Press(Q);
            Until(() => v.Casting != null && v.CastRemaining <= d.CounterBefore - 0.02f);
            float before = d.ExitProgress;
            PokeNow(2);
            Assert.AreEqual(before + 3f, d.ExitProgress, 0.1f, "A lost clash cools her as well.");
            Run(0.2);
            Assert.AreEqual(sim.EstimateHitDamage(v, enemy, v.Agility * 1.1f * 0.5f, magical: true), 5000f - enemy.Health, 0.5f);
            Assert.AreEqual((10, 0), (d.Drum, d.Future));
            Assert.IsNull(BurnModifier.Of(enemy));
        }

        // A shot goes off without a round, so the thrust keeps its reach and its push; nothing burns or scorches.
        [Test]
        public void InOverheat_ShotsCostNoRound_AndNothingBurnsOrScorches()
        {
            d.Drum = 0;
            LoseEyeTo(0);
            enemy.Position = new Vector2(400f, 0f);
            Press(F);
            Until(() => Blast.RecastRemaining > 0f);
            Assert.AreEqual(sim.EstimateHitDamage(v, enemy, v.Agility * 1f * 0.5f, magical: true), 5000f - enemy.Health, 0.5f);
            Run(0.2);
            Assert.AreEqual(550f, enemy.Position.X, 1f);
            Assert.AreEqual(0, d.Drum);
            Assert.IsNull(BurnModifier.Of(enemy));

            StatusEffects.ApplyBurn(sim, v, enemy, 3, d.Burn);
            OpenChain(W);
            Press(W, enemy.Position);
            Until(() => enemy.IsStunned);
            Assert.AreEqual(3, BurnModifier.Of(enemy).Stacks, "Scorch would have added one.");
        }

        // Before the fight she cannot burn the eye on purpose (misses, empty reads) and come in with a fresh eye and G open.
        [Test]
        public void OwnMistakes_CostEyeOnlyInAFight()
        {
            enemy.Position = new Vector2(0f, 3000f);
            var w = ValencinaW.Of(v);
            for (int i = 0; i < 2; i++)
            {
                Press(E);
                Run(0.6);
                Press(W, East);
                Until(() => w.RecastRemaining > 0f);
                Run(0.05);
                Press(W, East); // before the zone: a miss
                Run(0.8);
                Assert.AreEqual(i == 0 ? 30 : 24, d.Eye, i == 0 ? "Alone she pays nothing." : "In sight of an enemy: read 3 + press 3.");
                Assert.IsFalse(d.Overheated);
                v.Position = Vector2.Zero;
                foreach (var a in v.abilities) a.CooldownRemaining = 0f;
                enemy.Position = new Vector2(0f, 1000f);
            }
        }

        [Test]
        public void W2_RunsTowardTheCursor()
        {
            enemy.Position = new Vector2(0f, 3000f);
            var w = ValencinaW.Of(v);
            Press(W, East);
            Until(() => w.RecastRemaining > 0f);
            float x = v.Position.X;
            Press(W, new Vector2(x + 1000f, 0f)); // straight on, away from the way back
            Run(0.6);
            Assert.Greater(v.Position.X, x + 300f);
        }
    }
}
