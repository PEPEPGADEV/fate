using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    // The white and the yellow talents.
    public sealed partial class ValencinaTests
    {
        /// <summary>Damage of the golden Colpo di Punta on the still enemy.</summary>
        float GoldenPierce()
        {
            float health = enemy.Health;
            PressGolden(Q, enemy.Position);
            Until(() => v.Dash != null);
            Until(() => v.Dash == null);
            return health - enemy.Health;
        }

        float PierceDamage(float scale) => sim.EstimateHitDamage(v, enemy, v.Agility * 1.5f * 1.3f * scale, magical: true);

        void HoldStreak(int streak)
        {
            d.Streak = streak;
            d.StreakRemaining = d.PoiseDecayDelay;
        }

        // ---- White ----

        [TestCase(false, 100f, 4)]
        [TestCase(true, 100f, 5)]
        [TestCase(true, 0f, 4)]
        public void Casing_AGoldenCritPutsARoundBack(bool learned, float chance, int drum)
        {
            if (learned) Learn(sim, v, ValencinaTalents.Casing);
            d.PoiseCritPct = chance;
            d.Poise = 10;
            OpenChain(Q);
            d.Drum = 5;
            GoldenPierce();
            Assert.AreEqual(drum, d.Drum);
        }

        [Test]
        public void Casing_APlainCritGivesNothing()
        {
            Learn(sim, v, ValencinaTalents.Casing);
            d.PoiseCritPct = 100f;
            d.Poise = 10;
            d.PoiseDecayRemaining = d.PoiseDecayDelay;
            d.Drum = 5;
            OpenChain(Q);
            Assert.AreEqual((5, 5), (d.Drum, d.Poise), "The spin was a crit.");
        }

        [TestCase(false, 0)]
        [TestCase(true, 4)]
        public void CoolHead_ALostClashGivesPoise(bool learned, int poise)
        {
            if (learned) Learn(sim, v, ValencinaTalents.CoolHead);
            Press(Q);
            Until(() => v.Casting != null && v.CastRemaining <= d.CounterBefore - 0.02f);
            PokeNow(3);
            Assert.AreEqual((27, poise), (d.Eye, d.Poise));
        }

        [TestCase(10, 1.12f)]
        [TestCase(7, 1f)]
        public void RedLine_StrikesHarderOnlyAtThePeak(int future, float scale)
        {
            Learn(sim, v, ValencinaTalents.RedLine);
            OpenChain(Q);
            d.Future = future;
            d.FutureDecayRemaining = d.FutureDecayDelay;
            Assert.AreEqual(PierceDamage(scale), GoldenPierce(), 0.5f);
        }

        [Test]
        public void RedLine_WithCandela_WaitsForTheEyeToBurn()
        {
            Learn(sim, v, ValencinaTalents.RedLine);
            Learn(sim, v, ValencinaTalents.Candela);
            Press(Q);
            Until(() => enemy.Health < 5000f);
            Assert.AreEqual(sim.EstimateHitDamage(v, enemy, v.Agility * 1.1f, magical: true), 5000f - enemy.Health, 0.5f, "The hit that lights it is an ordinary one.");
            Until(() => ChainOpen(Q));
            Assert.AreEqual(PierceDamage(1.12f), GoldenPierce(), 0.5f);
        }

        [Test]
        public void InStep_AGoldenStrikeSpeedsUpHerWalk_ForAWhile()
        {
            Learn(sim, v, ValencinaTalents.InStep);
            OpenChain(Q);
            Assert.AreEqual(0f, d.InStepRemaining, "The spin is no golden strike.");
            GoldenPierce();
            Assert.AreEqual(310f + d.Future * d.FutureMoveSpeed + 60f, v.CurrentMoveSpeed, 0.01f);
            Run(1.5);
            Assert.AreEqual(310f + d.Future * d.FutureMoveSpeed, v.CurrentMoveSpeed, 0.01f);
        }

        [TestCase(D, false)]
        [TestCase(D, true)]
        [TestCase(R, false)]
        [TestCase(R, true)]
        public void NoBow_ASeriesOnTheBeat_LeavesNoStance(int skill, bool learned)
        {
            if (learned) Learn(sim, v, ValencinaTalents.NoBow);
            OpenChain(skill);
            for (int i = 0; i < 3; i++)
            {
                PressGolden(skill, enemy.Position);
                Until(() => Striking);
                Until(() => !Striking);
            }
            float stance = skill == D ? d.StageRemaining : v.LockRemaining;
            Assert.AreEqual(learned ? 0f : 0.35f, stance, 0.02f);
            sim.Step();
            sim.Step();
            Assert.AreEqual(learned, d.Stage == ValencinaCervoStage.None && Simulation.CanAct(v));
        }

        [TestCase(false, 1f)]
        [TestCase(true, 1.3f)]
        public void Duelist_TheFirstGoldenHitAfterAWonClash_IsACrit(bool learned, float scale)
        {
            if (learned) Learn(sim, v, ValencinaTalents.Duelist);
            Press(Q);
            Until(() => v.Casting != null && v.CastRemaining <= d.CounterBefore - 0.02f);
            PokeNow(0);
            Assert.AreEqual(learned ? enemy.Id : -1, d.DuelTargetId);
            Until(() => ChainOpen(Q));
            Assert.AreEqual(learned ? enemy.Id : -1, d.DuelTargetId, "A plain hit leaves it waiting.");
            Assert.AreEqual(PierceDamage(scale), GoldenPierce(), 0.5f);
            Assert.AreEqual(-1, d.DuelTargetId);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Duelist_CritsOnlyTheDuelTarget_WhicheverTheStrikeMeetsFirst(bool nearIsDuel)
        {
            Learn(sim, v, ValencinaTalents.Duelist);
            OpenChain(Q);
            var near = sim.Spawn(1, v.Position + (enemy.Position - v.Position) * 0.5f, 5000f, 300f);
            d.DuelTargetId = nearIsDuel ? near.Id : enemy.Id;
            d.DuelRemaining = 3f;
            float nearHealth = near.Health;
            float farDealt = GoldenPierce();
            float Expected(Unit u, bool duel) => sim.EstimateHitDamage(v, u, v.Agility * 1.5f * 1.3f * (duel ? 1.3f : 1f), magical: true);
            Assert.AreEqual(Expected(near, nearIsDuel), nearHealth - near.Health, 0.5f, "near");
            Assert.AreEqual(Expected(enemy, !nearIsDuel), farDealt, 0.5f, "far");
        }

        [Test]
        public void Duelist_IsAboutOneEnemy_AndPassesInThreeSeconds()
        {
            Learn(sim, v, ValencinaTalents.Duelist);
            var loser = sim.Spawn(1, new Vector2(0f, 3000f), 5000f, 300f);
            d.DuelTargetId = loser.Id;
            d.DuelRemaining = 3f;
            OpenChain(Q);
            Assert.AreEqual(PierceDamage(1f), GoldenPierce(), 0.5f);
            Assert.AreEqual(loser.Id, d.DuelTargetId);
            Run(3);
            Assert.AreEqual(-1, d.DuelTargetId);
        }

        [TestCase(false, 4)]
        [TestCase(true, 5)]
        public void BorrowedBeat_ASlippedSkillPutsARoundBack(bool learned, int drum)
        {
            if (learned) Learn(sim, v, ValencinaTalents.BorrowedBeat);
            Press(D, enemy.Position);
            Until(() => d.Stage == ValencinaCervoStage.Lunge);
            Press(D, enemy.Position);
            d.Drum = 4;
            PokeNow(1);
            Assert.AreEqual((1, drum), (d.Slips, d.Drum));
        }

        [TestCase(false, 0)]
        [TestCase(true, 2)]
        public void DeepCut_ATornMarkLeavesBurn(bool learned, int more)
        {
            if (learned) Learn(sim, v, ValencinaTalents.DeepCut);
            OpenChain(D);
            for (int i = 0; i < 2; i++)
            {
                PressGolden(D, enemy.Position);
                Until(() => Striking);
                Until(() => !Striking);
            }
            OpenMark();
            int burn = BurnModifier.Of(enemy).Stacks;
            PressGolden(D, enemy.Position);
            Until(() => Cues(ValencinaCue.Tear) > 0);
            // One of the golden round itself and one of the first Scorch.
            Assert.GreaterOrEqual(BurnModifier.Of(enemy).Stacks, burn + 1 + more);
            Assert.Less(BurnModifier.Of(enemy).Stacks, burn + 3 + more);
        }

        // ---- Fuoco a Volonta ----

        [Test]
        public void Fuoco_EveryFourthGoldenHitOnAHero_EmpowersTheBasicAttack()
        {
            Learn(sim, v, ValencinaTalents.Fuoco);
            OpenChain(Q);
            Assert.AreEqual(0, d.FuocoHits, "The spin is not golden.");
            d.FuocoHits = 2;
            GoldenPierce();
            Assert.AreEqual((3, 0f), (d.FuocoHits, Read.SlashRemaining));
            enemy.Position = new Vector2(3000f, 3000f);
            Until(() => ValencinaQ.Of(v).CooldownRemaining <= 0f, 12);
            OpenChain(Q);
            GoldenPierce();
            Assert.AreEqual(3, d.FuocoHits, "The air does not count, and the count waits.");
            Until(() => ValencinaQ.Of(v).CooldownRemaining <= 0f, 12);
            enemy.Position = v.Position + new Vector2(200f, 0f);
            OpenChain(Q);
            GoldenPierce();
            Assert.AreEqual(0, d.FuocoHits);
            Assert.AreEqual(Read.SlashWindow, Read.SlashRemaining, 0.05f);
            enemy.Position = v.Position + new Vector2(500f, 0f);
            Assert.IsTrue(sim.Apply(v, Order.AttackUnit(enemy.Id, enemy.Position)));
            Until(() => Cues(ValencinaCue.ReadSlashHit) > 0);
        }

        // ---- Preda Segnata ----

        [TestCase(true, 2)]
        [TestCase(false, 4)]
        public void Preda_OpensThePreyFaster_AndTheRestSlower(bool prey, int needed)
        {
            Learn(sim, v, ValencinaTalents.Preda);
            if (prey) ValencinaT.Of(v).Mark(enemy, 60f);
            for (int cut = 1; cut <= needed; cut++)
            {
                PlayQ(golden: true);
                Assert.AreEqual((cut, needed, cut == needed), (Mark.Cuts, Mark.Needed, Mark.IsOpen));
            }
        }

        [Test]
        public void Preda_AHeroWithThreeCutsWhoBecomesPrey_OpensAtTheNextOne()
        {
            Learn(sim, v, ValencinaTalents.Preda);
            OpenMark(1);
            Mark.Needed = ValencinaTalents.PredaOtherCuts;
            Mark.Cuts = 3;
            ValencinaT.Of(v).Mark(enemy, 60f);
            PlayQ(golden: true);
            Assert.AreEqual((2, 2, true), (Mark.Cuts, Mark.Needed, Mark.IsOpen));
            ValencinaT.Of(v).DropMark();
            sim.Step();
            Assert.IsTrue(Mark.IsOpen, "The end of the hunt does not close it.");
        }

        [Test]
        public void Preda_AGoldenSeriesOpensAndTearsThePreyByItself()
        {
            Learn(sim, v, ValencinaTalents.Preda);
            ValencinaT.Of(v).Mark(enemy, 60f);
            OpenChain(D);
            for (int i = 0; i < 3; i++)
            {
                PressGolden(D, enemy.Position);
                Until(() => Striking);
                Until(() => !Striking);
            }
            Assert.AreEqual((1, 1), (Cues(ValencinaCue.Incision), Cues(ValencinaCue.Tear)));
        }

        // ---- Contrattempo ----

        [TestCase(2, false)]
        [TestCase(3, true)]
        [TestCase(4, false)]
        [TestCase(7, true)]
        public void Contrattempo_EveryFourthScaleOfAStreakRunsBackwards_AndItsStrikeHitsTwice(int streak, bool turned)
        {
            Learn(sim, v, ValencinaTalents.Contrattempo);
            Press(Q);
            Until(() => v.Casting != null);
            HoldStreak(streak);
            Until(() => ChainOpen(Q));
            Assert.IsTrue(RhythmScaleState.TryGet(v, out var scale));
            Assert.AreEqual((turned, turned), (d.RhythmReversed, scale.Reversed));
            Assert.AreEqual(turned ? ValencinaTalents.ContrattempoZoneStart : ValencinaQ.Of(v).RecastZoneStart, scale.ZoneStart, 1e-4f);
            int tremor = TremorModifier.Of(enemy).Stacks;
            Assert.AreEqual(PierceDamage(turned ? 1.5f : 1f), GoldenPierce(), 0.5f);
            Assert.AreEqual((streak + 1, false), (d.Streak, d.RhythmReversed));
            Assert.AreEqual(tremor + 1, TremorModifier.Of(enemy).Stacks, "The second hit is bare damage.");
        }

        // The learnt rhythm of Coniglio (0.31) is too early on a backward scale.
        [Test]
        public void Contrattempo_AHabitualPressMisses()
        {
            Learn(sim, v, ValencinaTalents.Contrattempo);
            Press(W);
            Until(() => v.Dash != null);
            HoldStreak(3);
            Until(() => d.Rhythm == ValencinaRhythmChain.W);
            Until(() => d.RhythmElapsed >= ValencinaW.Of(v).RecastZoneStart + 0.05f);
            Press(W);
            Until(() => d.MissPending);
            Assert.AreEqual(0, d.Streak);
        }

        [TestCase(D)]
        [TestCase(R)]
        public void Contrattempo_CountsThroughASeries(int skill)
        {
            Learn(sim, v, ValencinaTalents.Contrattempo);
            OpenChain(skill);
            for (int i = 0; i < 3; i++)
            {
                Assert.IsFalse(d.RhythmReversed);
                PressGolden(skill, enemy.Position);
                Until(() => Striking);
                Until(() => !Striking);
            }
            Until(() => v.LockRemaining <= 0f && d.Stage == ValencinaCervoStage.None);
            enemy.Position = v.Position + new Vector2(200f, 0f);
            OpenChain(Q);
            Assert.IsTrue(d.RhythmReversed, "The streak goes over from skill to skill.");
        }

        [Test]
        public void Contrattempo_IsPredictedThroughDelay()
        {
            var link = new SyncTests.Link(Ticks(0.1), loadout: Loadouts.Valencina, remoteAt: new Vector2(3000f, 0f));
            Learn(link.Server, link.ServerUnit, ValencinaTalents.Contrattempo);
            var server = ValencinaD.Of(link.ServerUnit);
            server.Streak = 3;
            server.StreakRemaining = server.PoiseDecayDelay;
            link.Idle(Ticks(0.5));
            link.Tick(Order.Cast(Q, East));
            bool turned = false;
            for (int i = 0; i < Ticks(1) && !turned; i++)
            {
                link.Tick(Order.None);
                turned = ValencinaD.Of(link.Client.OwnUnit).RhythmReversed;
            }
            Assert.IsTrue(turned, "The client turns the scale by itself.");
            LinkGolden(link, Q, East);
            link.Idle(Ticks(1));
            Assert.Less(link.MaxCorrection, 0.01f);
            foreach (var unit in new[] { link.ServerUnit, link.Client.OwnUnit })
                Assert.AreEqual((30, 4), (ValencinaD.Of(unit).Eye, ValencinaD.Of(unit).Streak));
        }

        // ---- La Spada di Palermo ----

        [Test]
        public void Spada_AGoldenHitHealsOnce_WhoeverElseItHits()
        {
            Learn(sim, v, ValencinaTalents.Spada);
            var other = sim.Spawn(1, new Vector2(260f, 0f), 5000f, 300f);
            OpenChain(Q);
            v.Health = 1000f;
            GoldenPierce();
            Assert.Less(other.Health, 5000f);
            Assert.AreEqual(1000f + v.MaxHealth * 0.015f, v.Health, 0.01f);
            enemy.Position = other.Position = new Vector2(3000f, 3000f);
            Until(() => ValencinaQ.Of(v).CooldownRemaining <= 0f, 12);
            float health = v.Health;
            OpenChain(Q);
            GoldenPierce();
            Assert.AreEqual(health, v.Health, 0.01f, "Cutting the air heals nothing.");
        }

        [Test]
        public void Spada_BurstsOfHerSkillsRaiseTheirDamage_UpToThree_ForFourSeconds()
        {
            Learn(sim, v, ValencinaTalents.Spada);
            OpenChain(D);
            for (int i = 0; i < 3; i++)
            {
                PressGolden(D, enemy.Position);
                Until(() => Striking);
                Until(() => !Striking);
            }
            Until(() => d.SpadaStacks == 2); // the double Burst
            Until(() => d.Stage == ValencinaCervoStage.None);
            Assert.AreEqual(1.16f, d.RawDamage(v, 1f, new ValencinaD.Strike { Scale = 1f }) / v.Agility, 1e-3f);
            Run(4.1);
            Assert.AreEqual(0, d.SpadaStacks);
        }

        // ---- Snapshot ----

        [Test]
        public void WhiteAndYellowTalents_SurviveTheSnapshot_AndLeaveWithTheTalents()
        {
            sim = new Simulation();
            v = sim.Spawn(0, Vector2.Zero, 2000f, 310f, Loadouts.Valencina);
            enemy = sim.Spawn(1, new Vector2(200f, 0f), 5000f, 300f, Loadouts.Proto);
            d = ValencinaD.Of(v);
            foreach (int node in new[] { ValencinaTalents.InStep, ValencinaTalents.Duelist, ValencinaTalents.Contrattempo, ValencinaTalents.Spada, ValencinaTalents.Fuoco }) Learn(sim, v, node);
            Press(F, enemy.Position);
            Until(() => v.Dash != null);
            HoldStreak(3);
            Until(() => ChainOpen(F));
            d.DuelTargetId = enemy.Id;
            d.DuelRemaining = 2f;
            d.SpadaStacks = 2;
            d.SpadaRemaining = 3f;
            d.FuocoHits = 3;
            Assert.IsTrue(d.RhythmReversed);
            RoundTrip();
            PressGolden(F, enemy.Position);
            sim.Step();
            Assert.IsTrue(d.PressDoubled);
            RoundTrip();
            Until(() => v.Dash != null);
            Assert.Greater(d.InStepRemaining, 0f);
            RoundTrip();
            Assert.IsTrue(sim.ResetTalents(v));
            Assert.AreEqual((0f, 0, -1, 0), (d.InStepRemaining, d.SpadaStacks, d.DuelTargetId, d.FuocoHits));
        }
    }
}
