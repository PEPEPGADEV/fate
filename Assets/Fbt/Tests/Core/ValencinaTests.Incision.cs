using System.Linq;
using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    /// <summary>The Incision: opened by golden hits on one hero, torn by the last hit of D or R.</summary>
    public sealed partial class ValencinaTests
    {
        ValencinaIncisionModifier Mark => ValencinaIncisionModifier.Of(enemy, v);

        int Cues(ValencinaCue cue) => sim.Events.Count(e => e.Kind == SimEventKind.AbilityCue && e.UnitId == v.Id
            && ValencinaD.DecodeCue(e.SecondaryId, out _, out _) == cue);

        void OpenMark(int cuts = 3)
        {
            var mark = sim.ApplyModifier<ValencinaIncisionModifier>(enemy, v, d.IncisionDuration);
            mark.Needed = d.IncisionCuts;
            mark.Cuts = cuts;
        }

        /// <summary>Q, then its golden or late pass back through the target.</summary>
        void PlayQ(bool golden)
        {
            Until(() => ValencinaQ.Of(v).CooldownRemaining <= 0f && v.LockRemaining <= 0f, 12);
            enemy.Position = v.Position + new Vector2(150f, 0f);
            Press(Q, enemy.Position);
            Until(() => ValencinaQ.Of(v).RecastRemaining > 0f);
            if (golden) PressGolden(Q, enemy.Position);
            else { Run(0.3); Press(Q, enemy.Position); }
            Until(() => v.Dash != null);
            Until(() => v.Dash == null);
        }

        [TestCase(2, true, true)]
        [TestCase(1, true, false)]
        [TestCase(2, false, false)]
        public void Incision_IsOpenedByGoldenHitsOnly(int before, bool golden, bool opens)
        {
            OpenMark(before);
            PlayQ(golden);
            Assert.AreEqual(golden ? before + 1 : before, Mark.Cuts, "The spin itself is never golden.");
            Assert.AreEqual(opens, Mark.IsOpen);
            if (opens) Assert.LessOrEqual(Mark.Remaining, d.IncisionDuration, "An open mark has its own, shorter time.");
            Assert.AreEqual(opens ? 1 : 0, Cues(ValencinaCue.Incision));
        }

        [Test]
        public void Incision_DoesNotCareAboutTremorAndBurn()
        {
            StatusEffects.AddTremor(sim, v, enemy, 10, d.Tremor);
            StatusEffects.ApplyBurn(sim, v, enemy, 12, d.Burn, source: d);
            PlayQ(golden: false);
            Assert.IsNull(Mark);
            PlayQ(golden: true);
            sim.DetonateTremorBurst(v, enemy, false, false, 1f, out _);
            Assert.AreEqual(1, Mark.Cuts);
        }

        [Test]
        public void Incision_IsNotRenewed_AndRunsOutOrIsDispelled()
        {
            sim = new Simulation();
            v = sim.Spawn(0, Vector2.Zero, 2000f, 310f, Loadouts.Valencina);
            d = ValencinaD.Of(v);
            d.PoiseCritPct = 0f;
            // A real loadout instead of the fake poke: the mirror builds abilities by loadout.
            enemy = sim.Spawn(1, new Vector2(200f, 0f), 5000f, 300f, Loadouts.Proto);
            OpenMark(1);
            RoundTrip();
            OpenMark();
            RoundTrip();
            PlayQ(golden: true);
            Assert.AreEqual(3, Mark.Cuts);
            Assert.Less(Mark.Remaining, d.IncisionDuration - 0.4f, "A golden hit does not prolong an open mark.");
            sim.Dispel(enemy, strong: false);
            Assert.IsNull(Mark);
            OpenMark();
            Run(d.IncisionDuration + 0.1);
            Assert.IsNull(Mark);
        }
        /// <summary>Damage of the last golden hit of the skill, from the press to the end of the blow.</summary>
        float LastHit(int skill, bool marked, bool weakened = false)
        {
            SetUp();
            enemy.Position = new Vector2(skill == R ? 500f : 200f, 0f);
            Press(skill, enemy.Position);
            for (int strike = 2; strike <= (skill == R ? 4 : 3); strike++)
            {
                if (skill == R) Until(() => Elefante.NextStrike == strike);
                else Until(() => d.Stage == ValencinaCervoStage.Open && d.CervoHit == strike - 1);
                PressGolden(skill, enemy.Position);
            }
            if (skill == D) Until(() => d.Stage == ValencinaCervoStage.Open && d.CervoHit == 3);
            else Until(() => v.Dash != null);
            if (marked) OpenMark();
            float health = enemy.Health;
            if (skill == D) PressGolden(D, enemy.Position);
            if (weakened) { if (skill == D) d.WeakenNextStrike(); else v.Dash.ClashDamageScale = d.LostClashScale; }
            Until(() => skill == D ? d.Stage == ValencinaCervoStage.Stance : v.Dash == null);
            return health - enemy.Health;
        }

        [TestCase(D)]
        [TestCase(R)]
        public void Incision_IsTornOnceByTheLastHit(int skill)
        {
            float plain = LastHit(skill, marked: false);
            Assert.IsFalse(Mark.IsOpen, "Golden hits of one skill never open its own mark, the last one does not count.");
            Assert.AreEqual(2, Mark.Cuts);
            float torn = LastHit(skill, marked: true);
            Assert.AreEqual(v.Agility * d.IncisionDamageMultiplier * (1f + d.GoldenDamagePct * 0.01f), torn - plain, 0.5f);
            Assert.IsNull(Mark);
            Assert.AreEqual(1, Cues(ValencinaCue.Tear));
        }

        [Test]
        public void Incision_TornByAKillingHit_IsShownOnce()
        {
            float plain = LastHit(D, marked: false);
            SetUp();
            for (int hit = 1; hit <= 3; hit++)
            {
                if (hit == 1) Press(D);
                Until(() => d.Stage == ValencinaCervoStage.Open && d.CervoHit == hit);
                if (hit == 3) { OpenMark(); enemy.Health = plain + 20f; } // dies only of the torn mark
                PressGolden(D, enemy.Position);
            }
            Until(() => d.Stage == ValencinaCervoStage.Stance);
            Assert.IsFalse(enemy.IsAlive);
            Assert.IsNull(Mark);
            Assert.AreEqual(1, Cues(ValencinaCue.Tear));
        }

        // Bruno and his Stand share health and statuses: two bodies, one mark.
        [Test]
        public void Incision_OfAHeroWithAStand_IsTornOnce()
        {
            sim = new Simulation();
            v = sim.Spawn(0, Vector2.Zero, 2000f, 310f, Loadouts.Valencina);
            d = ValencinaD.Of(v);
            d.PoiseCritPct = 0f;
            enemy = sim.Spawn(1, new Vector2(600f, 0f), 5000f, 300f, Loadouts.Bruno);
            var stand = BrunoStandController.Of(enemy).SummonOrCommandStand(sim, enemy, new Vector2(160f, 0f), -Vector2.UnitX, BrunoStandAction.Idle, 0f, 10f);
            Press(Q, stand.Position);
            Until(() => ValencinaQ.Of(v).RecastRemaining > 0f);
            PressGolden(Q, stand.Position);
            Until(() => Mark != null);
            Assert.AreEqual(1, Mark.Cuts, "A hit on the Stand cuts the hero.");
            Assert.IsNull(ValencinaIncisionModifier.Of(stand, v));

            Run(1.5);
            enemy.modifiers.Clear();
            enemy.Position = stand.Position = v.Position + new Vector2(150f, 0f);
            Press(D, enemy.Position);
            for (int hit = 1; hit <= 3; hit++)
            {
                Until(() => d.Stage == ValencinaCervoStage.Open && d.CervoHit == hit);
                if (hit == 3) OpenMark();
                PressGolden(D, enemy.Position);
            }
            Until(() => d.Stage == ValencinaCervoStage.Stance);
            Assert.IsNull(Mark);
            Assert.AreEqual(1, Cues(ValencinaCue.Tear));
        }

        [Test]
        public void Incision_IsSeenAndTornThroughDelay()
        {
            var link = new SyncTests.Link(Ticks(0.1), loadout: Loadouts.Valencina, remoteAt: new Vector2(200f, 0f));
            link.Idle(Ticks(0.5));
            var server = ValencinaD.Of(link.ServerUnit);
            server.PoiseCritPct = 0f;
            link.ServerRemote.Health = link.ServerRemote.MaxHealth;
            ValencinaD.Of(link.ServerRemote).LoseEye(link.Server, link.ServerRemote, 25); // she must not evade the hits
            var mark = link.Server.ApplyModifier<ValencinaIncisionModifier>(link.ServerRemote, link.ServerUnit, 6f);
            mark.Cuts = mark.Needed;
            link.Idle(Ticks(0.3));
            var seen = ValencinaIncisionModifier.Of(link.ClientRemote, link.Client.OwnUnit);
            Assert.IsNotNull(seen);
            Assert.AreEqual(mark.TotalDuration, seen.TotalDuration);
            link.Tick(Order.Cast(D, link.ServerRemote.Position));
            for (int hit = 1; hit <= 3; hit++) LinkGolden(link, D, link.ServerRemote.Position);
            int torn = 0;
            for (int i = 0; i < Ticks(0.6); i++)
            {
                link.Tick(Order.None);
                torn = System.Math.Max(torn, link.Client.World.Events.Count(e => e.UnitId == link.ServerUnit.Id && e.Kind == SimEventKind.AbilityCue
                    && ValencinaD.DecodeCue(e.SecondaryId, out _, out _) == ValencinaCue.Tear));
            }
            Assert.AreEqual(1, torn);
            Assert.IsNull(ValencinaIncisionModifier.Of(link.ServerRemote, link.ServerUnit));
            Assert.IsNull(ValencinaIncisionModifier.Of(link.ClientRemote, link.Client.OwnUnit));
        }

        [TestCase(D)]
        [TestCase(R)]
        public void Incision_SurvivesALastHitWeakenedByALostClash(int skill)
        {
            float plain = LastHit(skill, marked: false, weakened: true);
            Assert.AreEqual(plain, LastHit(skill, marked: true, weakened: true), 0.5f);
            Assert.IsNotNull(Mark);
            Assert.AreEqual(0, Cues(ValencinaCue.Tear));
        }
    }
}