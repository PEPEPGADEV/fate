using System.Linq;
using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    /// <summary>G, Disposal: five strikes on the rhythm scale, pressed through control too.</summary>
    public sealed partial class ValencinaTests
    {
        const int G = 14;

        ValencinaG Disposal => ValencinaG.Of(v);

        void OpenDisposal(float enemyAt = 500f)
        {
            enemy.Position = new Vector2(enemyAt, 0f);
            Disposal.OnOverheatEnd(sim);
            Assert.IsTrue(Disposal.Open);
        }

        // A strike has landed and the next one waits (0 = the series is over).
        void UntilStrike(int next) => Until(() => Disposal.NextStrike == next && v.Dash == null && v.Casting == null && (next > 0 || !Disposal.Running));

        void PlayDisposal(int strikes)
        {
            Press(G);
            for (int next = 2; next <= strikes; next++)
            {
                UntilStrike(next);
                PressGolden(G);
            }
            UntilStrike(strikes < 5 ? strikes + 1 : 0);
        }

        float Lost => 5000f - enemy.Health;

        [Test]
        public void G_OpensWithTheEndOfAnOverheat_AndIsSpentByItsStart()
        {
            enemy.Position = new Vector2(500f, 0f);
            Assert.IsFalse(sim.Apply(v, Order.Cast(G, East)), "Closed until she has overheated.");
            LoseEyeTo(0);
            sim.Step();
            Assert.IsTrue(d.Overheated);
            Assert.IsFalse(Disposal.Open);
            Until(() => !d.Overheated, 60);
            Assert.IsTrue(Disposal.Open);
            Press(G);
            Run(0.2);
            sim.ApplyModifier<StunModifier>(v, enemy, 0.1f);
            Run(0.3);
            Assert.IsTrue(Disposal.Open, "A stunned windup spends nothing.");
            Press(G);
            Until(() => v.Dash != null);
            Assert.IsFalse(Disposal.Open);
        }

        [Test]
        public void G_FiveStrikesReachTheTarget_TheFourthHoldsItUntilTheFifthEnds()
        {
            OpenDisposal();
            float health = enemy.Health;
            Press(G);
            for (int next = 2; next <= 5; next++)
            {
                UntilStrike(next);
                Assert.Less(enemy.Health, health, $"Strike {next - 1} must hit.");
                health = enemy.Health;
                Assert.IsTrue(enemy.IsStunned, $"Strike {next - 1} controls.");
                // The latest golden press: the target must not have left her reach, nor the fourth strike's hold.
                Until(() => d.RhythmElapsed > d.RhythmZoneStart + d.RhythmZone - 0.03f);
                Assert.AreEqual(next == 5, enemy.IsStunned, "Only the plunge holds through the whole scale.");
                Press(G);
            }
            float at = enemy.Position.X;
            Until(() => v.Dash != null);
            Assert.IsTrue(enemy.IsStunned, "Held until the last strike lands.");
            UntilStrike(0);
            Assert.Less(enemy.Health, health);
            Run(1.05);
            Assert.IsFalse(enemy.IsStunned, "The triple Burst stuns for a second at most.");
            Assert.AreEqual(400f, enemy.Position.X - at, 30f, "The last strike throws it away.");
            Assert.AreEqual(d.DrumMax, d.Drum, "The drum is full again.");
            Assert.IsFalse(Disposal.Open);
        }

        [Test]
        public void G_HoldEndsWithTheWindow_OrWithHerDeath()
        {
            OpenDisposal();
            PlayDisposal(4);
            Assert.IsTrue(enemy.IsStunned);
            UntilStrike(0);
            Assert.IsFalse(enemy.IsStunned, "The fifth was not pressed.");
            Assert.AreEqual(d.DrumMax, d.Drum);

            SetUp();
            OpenDisposal();
            PlayDisposal(4);
            sim.ApplyDamage(enemy, v, 99999f);
            sim.Step();
            Assert.IsFalse(v.IsAlive);
            Assert.IsFalse(enemy.IsStunned);
        }

        [Test]
        public void G_WindowIsTheScale_AndAPassAtNobodyLosesIt()
        {
            OpenDisposal();
            d.Future = 10;
            Press(G);
            UntilStrike(2);
            Assert.AreEqual(d.RhythmLength, Disposal.RecastRemaining, 0.05f);
            d.Future = 10;
            int ticks = 0;
            while (Disposal.Running && ticks < 600) { sim.Step(); ticks++; }
            Assert.AreEqual(d.RhythmLength / 1.5f, ticks / (float)Simulation.TickRate, 0.05f, "Ten AF run the scale half again as fast.");

            SetUp();
            OpenDisposal(3000f);
            d.Drum = 4;
            Press(G);
            UntilStrike(0);
            Assert.AreEqual(0, Disposal.NextStrike);
            Assert.AreEqual(4, d.Drum, "No reload after a miss.");
            Assert.IsFalse(Disposal.Open);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void G_PressedUnderControl_StrikesForHalf_AndTheNextOneInFull(bool silence)
        {
            d.Future = 0;
            OpenDisposal();
            void Control(float seconds)
            {
                if (silence) sim.ApplyModifier<KiritsuguBulletModifier>(v, enemy, seconds);
                else sim.ApplyModifier<StunModifier>(v, enemy, seconds);
            }
            Control(0.2f);
            Assert.IsFalse(sim.Apply(v, Order.Cast(G, East)), "The first press needs her free.");
            Run(0.3);
            d.Eye = d.EyeMax;
            Press(G);
            UntilStrike(2);
            float first = Lost;
            Control(0.45f);
            int eye = d.Eye;
            PressGolden(G);
            Assert.IsTrue(v.IsStunned || v.IsSilenced);
            UntilStrike(3);
            float second = Lost - first;
            Assert.AreEqual(eye, d.Eye, "Control costs the series damage only.");
            PressGolden(G);
            Assert.IsFalse(v.IsStunned || v.IsSilenced);
            float burnt = Lost;
            Until(() => v.Dash != null);
            burnt = Lost - burnt;
            UntilStrike(4);
            float third = Lost - first - second - burnt;
            Assert.AreEqual(first * 0.8f * 1.3f * 0.5f, second, 2f);
            Assert.AreEqual(first * 0.8f * 1.3f, third, 2f);
        }

        [Test]
        public void G_FliesThroughAMaster_WhoOpensNothing()
        {
            OpenDisposal(3000f);
            var master = sim.Spawn(1, new Vector2(300f, 0f), 5000f, 300f);
            master.Kind = UnitKind.Master;
            master.MasterState = MasterState.Active;
            Press(G);
            UntilStrike(0);
            Assert.Less(master.Health, 5000f);
            Assert.Greater(v.Position.X, 800f, "She did not stop.");
            Assert.IsFalse(Disposal.Open);
        }

        [Test]
        public void G_Kill_ResetsItOnce_AndMarksAnotherHero()
        {
            var other = sim.Spawn(1, new Vector2(0f, 900f), 5000f, 300f, Loadouts.Proto);
            OpenDisposal();
            enemy.Health = 1f;
            Press(G);
            UntilStrike(0);
            Assert.IsFalse(enemy.IsAlive);
            Assert.IsTrue(Disposal.Open);
            Assert.AreEqual(other.Id, Hunt.PreyId);
            Assert.AreEqual(d.DrumMax, d.Drum);

            other.Position = v.Position + new Vector2(300f, 0f);
            other.Health = 1f;
            Until(() => d.BeatRemaining <= 0f);
            Press(G, other.Position);
            UntilStrike(0);
            Assert.IsFalse(other.IsAlive);
            Assert.IsFalse(Disposal.Open, "A reset G does not reset again.");
        }

        [Test]
        public void G_IgnoresAKillByHerBurn()
        {
            var other = sim.Spawn(1, new Vector2(0f, 900f), 5000f, 300f, Loadouts.Proto);
            OpenDisposal();
            Press(G);
            Until(() => v.Dash != null);
            sim.activeDamageSource = DamageSourceKind.DamageOverTime;
            sim.ApplyDamage(v, other, 99999f);
            sim.activeDamageSource = DamageSourceKind.Ability;
            Assert.IsFalse(other.IsAlive);
            UntilStrike(2);
            Assert.IsFalse(Disposal.Open, "The Burn killed, not G.");
        }

        [Test]
        public void G_IsNotCancelledByAMoveUnderLen()
        {
            sim.SpawnMaster(v, Loadouts.Len);
            OpenDisposal();
            Press(G);
            UntilStrike(2);
            PressGolden(G);
            sim.Apply(v, Order.Move(new Vector2(0f, 500f)));
            UntilStrike(3);
        }

        [Test]
        public void G_PressInsideAStrike_IsDropped_UnderAStunToo_AndTheZoneIsStillThere()
        {
            OpenDisposal();
            Press(G);
            UntilStrike(2);
            PressGolden(G);
            Until(() => v.Dash != null);
            sim.ApplyModifier<StunModifier>(v, enemy, 1.5f);
            Press(G);
            UntilStrike(3);
            Assert.AreEqual(0, v.BufferedOrderCount);
            PressGolden(G);
            Assert.IsTrue(v.IsStunned);
            Assert.IsInstanceOf<ValencinaSeriesStrike>(v.Casting);
        }

        [Test]
        public void G_AMissedPress_Strikes_AndLosesTheRestOfG()
        {
            OpenDisposal();
            Press(G);
            UntilStrike(2);
            float health = enemy.Health;
            Until(() => d.RhythmElapsed > d.RhythmZoneStart + d.RhythmZone + 0.02f);
            Press(G);
            UntilStrike(0);
            Assert.Less(enemy.Health, health, "The strike still lands.");
            Assert.AreEqual((27, 0), (d.Eye, d.Future));
            Assert.Greater(v.LockRemaining, 0.3f);
            Assert.IsFalse(Disposal.Open);
        }

        // Both scales count at the first press: 100% only on a fresh peak.
        [TestCase(30, 10, 1f)]
        [TestCase(30, 0, 0.4f)]
        [TestCase(30, 5, 0.7f)]
        [TestCase(20, 10, 0.8f)]
        [TestCase(5, 10, 0.5f)]
        public void G_Damage_IsSetByEyeAndFutureAtTheFirstPress(int eye, int future, float share)
        {
            OpenDisposal();
            d.Eye = eye;
            d.Future = future;
            d.FutureDecayRemaining = 4f;
            Press(G);
            sim.Step();
            d.Eye = 12;
            d.Future = 3;
            UntilStrike(2);
            Assert.AreEqual(sim.EstimateHitDamage(v, enemy, v.Agility * share, magical: true), Lost, 0.5f);
        }

        [Test]
        public void G_Damage_GrowsOnAWoundedTarget_AndAddsUpToFive()
        {
            OpenDisposal();
            float all = Disposal.DamageMultiplier + v.abilities.OfType<ValencinaSeriesStrike>().Where(s => s.Series == Disposal).Sum(s => s.DamageMultiplier);
            Assert.AreEqual(5f, all, 1e-4f);
            enemy.Health = 2400f;
            Press(G);
            UntilStrike(2);
            Assert.AreEqual(sim.EstimateHitDamage(v, enemy, v.Agility * 0.4f * 1.5f, magical: true), 2400f - enemy.Health, 0.5f);
        }

        [Test]
        public void G_OnItsLastPointOfEye_OverheatsOnlyAfterTheSeries()
        {
            OpenDisposal();
            LoseEyeTo(1);
            Press(G);
            sim.Step();
            LoseEyeTo(0);
            Assert.IsInstanceOf<ValencinaG>(v.Casting);
            Assert.IsFalse(d.Overheated, "The draw is already G.");
            PlayDisposal(5);
            Run(0.1);
            Assert.IsTrue(d.Overheated);
        }

        [Test]
        public void G_Unused_WaitsThroughASecondOverheat()
        {
            OpenDisposal();
            LoseEyeTo(0);
            sim.Step();
            Assert.IsTrue(d.Overheated);
            Assert.IsFalse(sim.Apply(v, Order.Cast(G, East)));
            Until(() => !d.Overheated, 16);
            Assert.IsTrue(Disposal.Open);
            Press(G);
        }

        [Test]
        public void G_HoldsTheOverheatBack_UntilItEnds()
        {
            OpenDisposal();
            Press(G);
            UntilStrike(2);
            LoseEyeTo(0);
            Run(0.1);
            Assert.IsFalse(d.Overheated);
            UntilStrike(0);
            sim.Step();
            Assert.IsTrue(d.Overheated);
        }

        [Test]
        public void G_NeedsTheRelicInRounds_AndOneStartPerRound()
        {
            sim.StartMatch(Vector2.Zero, new Vector2(500f, 0f), buyTime: 0f);
            OpenDisposal();
            Assert.IsTrue(Disposal.IsLocked(sim, v));
            Assert.IsFalse(sim.Apply(v, Order.Cast(G, East)));
            Assert.IsTrue(sim.GiveHeroRelic(v));
            Assert.IsTrue(v.HasItem(ItemId.ValencinaRelic));
            Press(G);
            UntilStrike(2);
            UntilStrike(0);
            Disposal.OnOverheatEnd(sim);
            Assert.IsFalse(Disposal.Open, "A later overheat opens nothing.");
            Assert.IsTrue(Disposal.IsExhausted(sim, v));
            Disposal.OnRoundReset(sim, v);
            Assert.IsFalse(Disposal.UsedThisRound);
            Assert.IsFalse(Disposal.Open, "A new round waits for its own overheat.");
        }

        [Test]
        public void G_SurvivesTheSnapshot_AndPredicts()
        {
            // A real loadout instead of the fake poke: the mirror builds abilities by loadout.
            sim = new Simulation();
            v = sim.Spawn(0, Vector2.Zero, 2000f, 310f, Loadouts.Valencina);
            enemy = sim.Spawn(1, Vector2.Zero, 5000f, 300f, Loadouts.Proto);
            d = ValencinaD.Of(v);
            OpenDisposal();
            RoundTrip();
            PlayDisposal(4);
            RoundTrip();

            var link = new SyncTests.Link(Ticks(0.1), loadout: Loadouts.Valencina, remoteAt: new Vector2(500f, 0f));
            ValencinaG.Of(link.ServerUnit).Open = true;
            link.Idle(Ticks(0.5));
            link.Tick(Order.Cast(G, East));
            for (int i = 0; i < 4; i++) LinkGolden(link, G, East);
            link.Idle(Ticks(1.6));
            Assert.Less(link.MaxCorrection, 0.01f);
            var server = ValencinaG.Of(link.ServerUnit);
            var client = ValencinaG.Of(link.Client.OwnUnit);
            Assert.IsFalse(server.Running || client.Running);
            Assert.IsFalse(server.Open || client.Open);
            Assert.AreEqual(ValencinaD.Of(link.ServerUnit).Drum, ValencinaD.Of(link.Client.OwnUnit).Drum);
        }
    }
}
