using System.Linq;
using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    /// <summary>The beat between her skills, and the chains one skill drops for another.</summary>
    public sealed partial class ValencinaTests
    {
        void OpenChain(int skill)
        {
            Press(skill, enemy.Position);
            Until(() => ChainOpen(skill));
        }

        bool ChainOpen(int skill) => skill switch
        {
            Q => ValencinaQ.Of(v).RecastRemaining > 0f,
            W => Coniglio.RecastRemaining > 0f,
            F => Blast.RecastRemaining > 0f,
            R => Elefante.RecastRemaining > 0f,
            _ => d.Stage == ValencinaCervoStage.Open,
        };

        [TestCase(Q, W)]
        [TestCase(W, Q)]
        [TestCase(F, Q)]
        [TestCase(R, F)]
        [TestCase(D, Q)]
        [TestCase(Q, D)]
        [TestCase(W, D)]
        public void AnotherSkill_DropsTheOpenChain_MovingAndEDoNot(int chain, int other)
        {
            OpenChain(chain);
            Assert.IsTrue(sim.Apply(v, Order.Move(v.Position + new Vector2(0f, 300f))));
            Run(0.1);
            Assert.IsTrue(ChainOpen(chain), "Moving keeps the chain.");
            Press(E);
            sim.Step();
            Assert.IsTrue(v.FindAbility<ValencinaE>().WindowOpen, "E does not wait for the beat.");
            Run(0.42);
            Assert.IsTrue(ChainOpen(chain), "So does E.");
            Press(other, enemy.Position);
            sim.Step();
            Assert.IsFalse(ChainOpen(chain));
            Assert.AreEqual(ValencinaRhythmChain.None, d.Rhythm);
        }

        [TestCase(Q)]
        [TestCase(W)]
        [TestCase(F)]
        [TestCase(R)]
        [TestCase(D)]
        public void PressesBeforeTheScale_AreDropped_AndAnUnpressedSeriesJustCloses(int skill)
        {
            enemy.Position = new Vector2(300f, 0f);
            Press(skill, enemy.Position);
            sim.Step();
            for (int i = 0; i < 120 && !ChainOpen(skill); i++)
            {
                sim.Apply(v, Order.Cast(skill, enemy.Position));
                sim.Step();
            }
            Assert.IsTrue(ChainOpen(skill));
            Assert.AreEqual(0, v.BufferedOrderCount);
            int eye = d.Eye, future = d.Future;
            Until(() => !ChainOpen(skill));
            Assert.IsNull(v.Casting);
            Assert.AreEqual((eye, future, 0f), (d.Eye, d.Future, v.LockRemaining), "Not pressed = no price.");
        }

        [TestCase(0, 0.2f, 0)]
        [TestCase(9, 0.2f / 1.45f, 4)]
        public void APressInsideTheBeat_StrikesAtItsEnd_AsAMiss(int future, float beat, int left)
        {
            d.Future = future;
            d.FutureDecayRemaining = 4f;
            enemy.Position = new Vector2(0f, 900f); // nobody to hit: AF stays
            Press(D);
            Until(() => d.Stage == ValencinaCervoStage.Open);
            Press(D);
            int waited = 0;
            while (d.Stage == ValencinaCervoStage.Open && waited < 60) { sim.Step(); waited++; }
            Assert.AreEqual(beat, waited * Simulation.TickDt, 0.035f);
            Assert.IsFalse(d.PressGolden, "The beat ends before the zone.");
            Until(() => d.Stage == ValencinaCervoStage.Stance);
            Assert.AreEqual(0.4f, d.StageRemaining, 0.02f);
            Assert.AreEqual((27, left), (d.Eye, d.Future), "Half of AF, rounded down.");
            Until(() => d.Stage == ValencinaCervoStage.None);
            Assert.AreEqual(0f, d.StageRemaining);
        }

        // No scale in overheat: the old windows, the presses may wait in the queue, and nothing is a miss.
        [Test]
        public void InOverheat_MashingRunsTheWholeSeries_WithoutAPrice()
        {
            LoseEyeTo(0);
            Press(D);
            int hits = 0;
            for (int i = 0; i < Ticks(4) && d.Stage != ValencinaCervoStage.Stance; i++)
            {
                if (d.Stage == ValencinaCervoStage.Open) { hits = d.CervoHit; Press(D, enemy.Position); }
                sim.Step();
            }
            Assert.AreEqual(3, hits);
            Assert.AreEqual(0.35f, d.StageRemaining, 0.02f);
            Until(() => d.Stage == ValencinaCervoStage.None);
            OpenChain(Q);
            Run(2);
            Assert.IsTrue(ChainOpen(Q), "The window of 2.5 s.");
            Press(Q, enemy.Position);
            Until(() => v.Dash != null);
            Until(() => v.Dash == null);
            Assert.AreEqual(0f, v.LockRemaining);
        }

        [Test]
        public void Beat_LetsHerMove_AndHoldsTheNextSkill()
        {
            Press(Q);
            Until(() => ChainOpen(Q));
            Assert.IsTrue(sim.Apply(v, Order.Move(v.Position + new Vector2(0f, 300f))));
            Press(W);
            float y = v.Position.Y;
            Run(0.1);
            Assert.IsNull(v.Casting, "W waits.");
            Assert.Greater(v.Position.Y, y, "She walks meanwhile.");
            Run(0.15);
            Assert.IsInstanceOf<ValencinaW>(v.Casting);
        }

        // ---- Basic attack and the pace of AF ----

        [Test]
        public void BasicAttack_CutsTwice_Weakly_WithoutTremorOrBurn_AndBreakingOffGivesNoEarlyOne()
        {
            enemy.Position = new Vector2(120f, 0f);
            Assert.IsTrue(sim.Apply(v, Order.AttackUnit(enemy.Id, enemy.Position)));
            Run(0.32);
            float cut = v.Agility * 0.15f;
            Assert.AreEqual(5000f - cut, enemy.Health, 0.01f);
            Run(0.2);
            Assert.AreEqual(5000f - 2f * cut, enemy.Health, 0.01f);
            Assert.IsNull(TremorModifier.Of(enemy), "A plain cut sets no Tremor.");
            Assert.IsNull(BurnModifier.Of(enemy), "Nor Burn.");
            Run(1.2); // 1.72: the second swing has made its first cut at 1.78 at the earliest
            Assert.AreEqual(5000f - 2f * cut, enemy.Health, 0.01f);
            Run(0.12);
            Assert.AreEqual(5000f - 3f * cut, enemy.Health, 0.01f);

            // Off after the first cut: the pause still counts from it.
            Assert.IsTrue(sim.Apply(v, Order.Move(v.Position + new Vector2(0f, 20f))));
            sim.Step();
            Assert.IsTrue(sim.Apply(v, Order.AttackUnit(enemy.Id, enemy.Position)));
            Run(1);
            Assert.AreEqual(5000f - 3f * cut, enemy.Health, 0.01f);
        }

        [Test]
        public void Future_SpeedsUpHerWalkAndHerBasicAttacks()
        {
            float walk = v.CurrentMoveSpeed;
            d.Future = 10;
            Assert.AreEqual(walk + 250f, v.CurrentMoveSpeed, 0.01f);
            enemy.Position = new Vector2(120f, 0f);
            Assert.IsTrue(sim.Apply(v, Order.AttackUnit(enemy.Id, enemy.Position)));
            for (int i = Ticks(1.25); i > 0; i--)
            {
                d.FutureDecayRemaining = 4f;
                sim.Step();
            }
            Assert.AreEqual(3f, (5000f - enemy.Health) / (v.Agility * 0.15f), 0.01f, "One attack a second at ten AF: the second one has made its first cut.");
        }

        [Test]
        public void ReadSlash_DashesThroughTheTargetOnce_AndDetonates_WithTheFreePassUntouched()
        {
            enemy.Position = new Vector2(400f, 0f);
            poke.Level = 1;
            var read = v.FindAbility<ValencinaE>();
            Press(E);
            sim.Step();
            PokeNow(1);
            Assert.AreEqual(read.SlashWindow, read.SlashRemaining, 0.05f);
            Until(() => v.Dash != null);
            Assert.IsTrue(sim.Apply(v, Order.AttackUnit(enemy.Id, enemy.Position)), "A click inside the free pass waits.");
            Until(() => v.Dash == null);
            Assert.Greater(read.SlashRemaining, read.SlashWindow - 0.1f, "The free pass does not eat the window.");
            Assert.Greater(ValencinaW.Of(v).RecastRemaining, 0f);
            enemy.Position = v.Position + new Vector2(500f, 0f);
            enemy.modifiers.Clear();
            float before = enemy.Health;
            int eye = d.Eye, future = d.Future;
            Until(() => v.Dash != null);
            Assert.AreEqual(0f, read.SlashRemaining);
            Until(() => v.Dash == null);
            Assert.AreEqual(v.Agility * 1.2f, before - enemy.Health, 1f);
            Assert.Greater(v.Position.X, enemy.Position.X + 50f, "Behind the target.");
            Assert.IsNull(TremorModifier.Of(enemy), "The burst takes the new stack too.");
            Assert.AreEqual(1, BurnModifier.Of(enemy).Stacks);
            Assert.IsTrue(enemy.IsStunned);
            Assert.AreEqual((eye, future), (d.Eye, d.Future));
            Until(() => v.AttackSwingRemaining > 0f);
            Assert.IsNull(v.Dash, "The next one is an ordinary attack.");
        }

        // One cast has one outcome: the dash she has read is still flying when her free pass starts, and they must not clash.
        [TestCase(ValencinaD.Name, 1)]
        [TestCase(ValencinaW.Name, 1)]
        [TestCase(null, 2)]
        public void FreePass_IsNotCancelledByTheVeryDashItAnswers(string skill, int level)
        {
            if (skill != null) enemy = sim.Spawn(1, new Vector2(300f, 0f), 5000f, 310f, Loadouts.Valencina);
            else enemy.AddAbility(new Rush { Level = level });
            sim.Units[1].Position = skill != null ? new Vector2(5000f, 0f) : new Vector2(300f, 0f);
            enemy.Facing = enemy.FacingGoal = new Vector2(-1f, 0f);
            int index = skill == null ? enemy.Abilities.Count - 1 : skill == ValencinaD.Name ? D : W;
            float health = enemy.Health;
            typeof(ValencinaE).GetProperty(nameof(ValencinaE.Window)).SetValue(Read, 2f);
            Press(E);
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(index, v.Position)));
            Until(() => !Read.WindowOpen);
            Assert.IsNotNull(enemy.Dash, "The dash itself goes on.");
            Until(() => v.Dash != null, 0.1);
            Until(() => v.Dash == null);
            Assert.Greater(v.Position.Length(), 350f, "The whole pass.");
            if (skill == null) Assert.Less(enemy.Health, health, "Another Valencina meets the pass with her own strike, so only the dash is sure to cut.");
            Assert.AreEqual((2000f, 30), (v.Health, d.Eye));
            Assert.IsTrue(ChainOpen(W));
        }

        // Without it the window outlived the scale by the length of the slash, and a press there struck without a price.
        [TestCase(Q)]
        [TestCase(W)]
        [TestCase(F)]
        [TestCase(D)]
        public void ReadSlash_HoldsTheScaleTogetherWithTheWindow(int skill)
        {
            OpenChain(skill);
            Read.SlashRemaining = Read.SlashWindow;
            enemy.Position = v.Position + new Vector2(500f, 0f);
            Until(() => d.RhythmElapsed > 0.2f);
            Assert.IsTrue(sim.Apply(v, Order.AttackUnit(enemy.Id, enemy.Position)));
            Until(() => v.Dash != null, 0.1);
            float at = d.RhythmElapsed;
            Until(() => v.Dash == null);
            Assert.AreEqual(at, d.RhythmElapsed, 0.04f, "The needle has waited.");
            Assert.IsTrue(ChainOpen(skill));
            while (d.Rhythm != ValencinaRhythmChain.None) sim.Step();
            sim.Step();
            Assert.IsFalse(ChainOpen(skill), "They close together.");
        }
        /// <summary>Takes every hit on itself, like Li Shuwen's stance.</summary>
        sealed class Wall : Ability
        {
            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }
            internal override bool TryInterceptDamage(Simulation sim, Unit owner, Unit source, float amount) => true;
            internal override bool WillInterceptDamage(Simulation sim, Unit owner, Unit source, float expectedDamage = float.PositiveInfinity) => true;
        }

        // The mark of a cut is drawn by a cue of its own: none without damage, but the killing cut has one.
        [TestCase(false, false, true)]
        [TestCase(true, false, false)]
        [TestCase(false, true, true)]
        public void BasicCuts_MarkOnlyATargetThatTookDamage(bool walled, bool dying, bool marked)
        {
            int Seen(ValencinaCue cue) => sim.Events.Count(e => e.Kind == SimEventKind.AbilityCue && e.UnitId == v.Id
                && ValencinaD.DecodeCue(e.SecondaryId, out _, out _) == cue);
            if (walled) enemy.AddAbility(new Wall());
            enemy.Position = new Vector2(120f, 0f);
            if (dying) enemy.Health = 1f;
            Assert.IsTrue(sim.Apply(v, Order.AttackUnit(enemy.Id, enemy.Position)));
            Run(0.32);
            Assert.AreEqual((1, marked ? 1 : 0), (Seen(ValencinaCue.Slash1), Seen(ValencinaCue.SlashMark1)));

            SetUp();
            if (walled) enemy.AddAbility(new Wall());
            if (dying) enemy.Health = 1f;
            v.FindAbility<ValencinaE>().Succeed(sim);
            Assert.IsTrue(sim.Apply(v, Order.AttackUnit(enemy.Id, enemy.Position)));
            Run(0.3);
            Assert.AreEqual((1, marked ? 1 : 0), (Seen(ValencinaCue.ReadSlashHit), Seen(ValencinaCue.ReadSlashMark)));
            Assert.AreEqual(walled, enemy.Health == 5000f);
            Assert.AreEqual(marked && !dying, BurnModifier.Of(enemy) != null, "Nothing else comes through either.");
        }

        [Test]
        public void ReadSlash_HitsEveryoneInTheWay()
        {
            enemy.Position = new Vector2(500f, 0f);
            var near = SpawnOther(new Vector2(250f, 60f));
            var far = SpawnOther(new Vector2(350f, -60f));
            var aside = SpawnOther(new Vector2(300f, 500f));
            v.FindAbility<ValencinaE>().Succeed(sim);
            Assert.IsTrue(sim.Apply(v, Order.AttackUnit(enemy.Id, enemy.Position)));
            Run(0.4);
            float cut = v.Agility * 1.2f;
            Assert.AreEqual(5000f - cut, enemy.Health, 1f);
            Assert.AreEqual(5000f - cut, far.Health, 1f);
            Assert.AreEqual(5000f - cut, near.Health, 1f, "Nobody in the way is let through.");
            Assert.AreEqual(1, BurnModifier.Of(near)?.Stacks ?? 0);
            Assert.IsNull(TremorModifier.Of(near));
            Assert.AreEqual(5000f, aside.Health);
        }

        [TestCase(F)]
        [TestCase(D)]
        [TestCase(W)]
        public void Dashes_HitEveryoneInTheWay(int index)
        {
            float targetAt = index == F ? 600f : 350f;
            enemy.Position = new Vector2(targetAt, 0f);
            var other = SpawnOther(new Vector2(150f, 0f));
            Press(index);
            Until(() => v.Dash != null);
            Until(() => v.Dash == null);
            Assert.Less(other.Health, 5000f, "Nobody in the way is let through.");
            if (index == F) Assert.AreEqual(150f - 110f - Simulation.HullRadius, v.Position.X, 1f, "The first one met stops the thrust.");
            else Assert.Less(enemy.Health, 5000f);
        }

        [Test]
        public void AThrust_StopsInWhoeverIsFirst_AndIsPredicted()
        {
            Unit other = null;
            var link = new SyncTests.Link(Ticks(0.1), (server, _) => other = server.Spawn(1, new Vector2(250f, 0f), 1000f, 300f, Loadouts.Proto),
                Loadouts.Valencina, new Vector2(600f, 0f));
            link.Idle(Ticks(0.5));
            link.Tick(Order.Cast(F, East));
            link.Idle(Ticks(1));
            Assert.Less(link.MaxCorrection, 0.01f);
            Assert.Less(other.Health, 1000f, "The thrust stops in whoever is first.");
        }

        [Test]
        public void ReadSlash_IsPredictedThroughDelay()
        {
            var link = new SyncTests.Link(Ticks(0.1), loadout: Loadouts.Valencina, remoteAt: new Vector2(500f, 0f));
            link.Idle(Ticks(0.5));
            var read = link.ServerUnit.FindAbility<ValencinaE>();
            read.Succeed(link.Server);
            link.Idle(Ticks(0.5));
            link.Tick(Order.AttackUnit(link.ServerRemote.Id, link.ServerRemote.Position));
            link.Idle(Ticks(1));
            Assert.AreEqual(0f, read.SlashRemaining);
            Assert.AreEqual(1, BurnModifier.Of(link.ServerRemote)?.Stacks ?? 0);
            Assert.Less(link.MaxCorrection, 0.01f);
        }

        [Test]
        public void BasicAttack_IsPredictedThroughDelay()
        {
            var link = new SyncTests.Link(Ticks(0.1), loadout: Loadouts.Valencina, remoteAt: new Vector2(500f, 0f));
            link.Idle(Ticks(0.5));
            link.Tick(Order.AttackUnit(link.ServerRemote.Id, link.ServerRemote.Position));
            link.Idle(Ticks(3));
            Assert.Less(link.MaxCorrection, 0.01f);
            Assert.Less(link.ServerRemote.Health, link.ServerRemote.MaxHealth);
        }

        [Test]
        public void E_PassesThePressThatWaitsForTheBeat()
        {
            Press(W);
            Until(() => v.Dash != null);
            Press(Q);
            Press(E);
            Until(() => v.Dash == null);
            Run(0.05);
            Assert.IsTrue(v.FindAbility<ValencinaE>().WindowOpen);
            Assert.AreEqual(1, v.BufferedOrderCount, "Q still waits.");
        }

        [Test]
        public void Mashing_IsPredictedThroughDelay()
        {
            var link = new SyncTests.Link(Ticks(0.1), loadout: Loadouts.Valencina, remoteAt: new Vector2(500f, 0f));
            link.Idle(Ticks(0.5));
            var keys = new[] { F, F, Q, F, W, Q, D, D };
            for (int i = 0; i < Ticks(5); i++)
                link.Tick(i % 3 == 0 ? Order.Cast(keys[i / 3 % keys.Length], East) : Order.None);
            link.Idle(Ticks(1));
            Assert.Less(link.MaxCorrection, 0.01f);
            Assert.AreEqual(ValencinaD.Of(link.ServerUnit).Eye, ValencinaD.Of(link.Client.OwnUnit).Eye);
        }

        // ---- A free pass of E through an open chain: two zones on one scale ----

        void ReadInsideCervo()
        {
            Press(D);
            Until(() => d.Stage == ValencinaCervoStage.Open);
            Run(0.4); // the rest of the window is shorter than the free pass
            Press(E);
            sim.Step();
            PokeNow(2);
            Until(() => v.Dash != null);
            Assert.AreEqual(ValencinaRhythmChain.None, d.Rhythm, "No needle runs during the pass.");
            Until(() => v.Dash == null);
            Assert.AreEqual(ValencinaCervoStage.Open, d.Stage, "The window waits for the pass.");
            Assert.AreEqual(ValencinaRhythmChain.W, d.Rhythm);
            Assert.AreEqual(ValencinaRhythmChain.Cervo, d.RhythmSecond);
            d.Future = 0; // the scale at its own pace
        }

        // First hit of Cervo: its zone is 0.25-0.45, the one of the pass back 0.31-0.51.
        [TestCase(D, 0.30, true)]
        [TestCase(D, 0.50, false)]
        [TestCase(W, 0.25, false)]
        [TestCase(W, 0.37, true)]
        public void FreePassInsideCervo_LeavesTheChoice_EachKeyByItsOwnZone(int key, double pressAfter, bool golden)
        {
            ReadInsideCervo();
            Run(pressAfter);
            int eye = d.Eye;
            Press(key, enemy.Position);
            Run(0.6);
            Assert.AreEqual(golden ? eye : eye - d.MissEye, d.Eye, "Only a miss is paid for.");
            if (key == D) Assert.AreEqual(0f, Coniglio.RecastRemaining, "The hit drops the pass back.");
            else Assert.AreEqual(ValencinaCervoStage.None, d.Stage, "The pass back drops the series.");
        }

        [TestCase(F)]
        [TestCase(R)]
        [TestCase(Q)]
        public void FreePassInsideAnotherChain_KeepsItsZoneToo(int key)
        {
            OpenChain(key);
            var chain = d.Rhythm;
            Run(0.4);
            v.FindAbility<ValencinaW>().QueueCounter(sim, enemy);
            Until(() => v.Dash != null);
            Until(() => v.Dash == null);
            Assert.AreEqual(ValencinaRhythmChain.W, d.Rhythm);
            Assert.AreEqual(chain, d.RhythmSecond);
            Press(key, enemy.Position);
            Until(() => v.Dash != null);
            Assert.AreEqual(0f, Coniglio.RecastRemaining);
            Assert.AreEqual(ValencinaRhythmChain.None, d.RhythmSecond);
        }

        [TestCase(D)]
        [TestCase(W)]
        public void TheChoiceAfterAFreePass_IsJudgedByThePictureOfThePlayer(int key)
        {
            for (int press = Ticks(0.2); press <= Ticks(0.5); press++)
            {
                var link = new SyncTests.Link(Ticks(0.1), loadout: Loadouts.Valencina, remoteAt: new Vector2(700f, 0f));
                link.Idle(Ticks(0.5));
                link.Tick(Order.Cast(D, East));
                link.Idle(Ticks(0.6));
                ValencinaW.Of(link.ServerUnit).QueueCounter(link.Server, link.ServerRemote);
                var client = ValencinaD.Of(link.Client.OwnUnit);
                for (int i = 0; i < Ticks(2) && client.RhythmSecond == ValencinaRhythmChain.None; i++)
                {
                    link.Tick(Order.None);
                    client = ValencinaD.Of(link.Client.OwnUnit);
                }
                Assert.AreEqual(ValencinaRhythmChain.Cervo, client.RhythmSecond);
                link.Idle(press);
                int before = ValencinaD.Of(link.ServerUnit).Eye;
                link.Tick(Order.Cast(key, new Vector2(-1000f, 0f)));
                // What was on the screen when the press left.
                client = ValencinaD.Of(link.Client.OwnUnit);
                float into = client.RhythmElapsed - (client.Rhythm == (key == W ? ValencinaRhythmChain.W : ValencinaRhythmChain.Cervo) ? client.RhythmZoneStart : client.RhythmSecondStart);
                bool seenGolden = into >= -1e-3f && into <= client.RhythmZone + 1e-3f;
                link.Idle(Ticks(0.6));
                Assert.AreEqual(seenGolden ? before : before - ValencinaD.Of(link.ServerUnit).MissEye, ValencinaD.Of(link.ServerUnit).Eye, $"key {key}, press {press}");
            }
        }

        [Test]
        public void InStep_AtTenFuture_ExceedsDefaultMoveSpeedCap()
        {
            Learn(sim, v, ValencinaTalents.InStep);
            OpenChain(Q);
            d.Future = d.FutureMax;
            d.FutureDecayRemaining = d.FutureDecayDelay;
            PressGolden(Q, enemy.Position);
            Until(() => v.Dash != null);
            Assert.Greater(d.InStepRemaining, 0f);
            Assert.Greater(v.CurrentMoveSpeed, Unit.DefaultMoveSpeedCap, "10 AF + In Step must exceed the 550 default cap.");
            Assert.AreEqual(v.MoveSpeed + d.FutureMax * d.FutureMoveSpeed + ValencinaTalents.InStepSpeed, v.CurrentMoveSpeed, 0.01f);
        }

        [Test]
        public void Root_AbortsCervoLunge_BlocksCervoSteps_AndPreservesReadSlash()
        {
            // 1) Root during Cervo Lunge aborts Cervo instead of opening steps 1..3.
            Press(D);
            sim.Step();
            Assert.AreEqual(ValencinaCervoStage.Lunge, d.Stage);
            Assert.IsNotNull(v.Dash);
            sim.ApplyModifier<RootModifier>(v, enemy, 1f);
            sim.Step();
            Assert.IsNull(v.Dash);
            Assert.AreEqual(ValencinaCervoStage.None, d.Stage, "Rooting the lunge must abort Cervo.");

            // 2) Root during Cervo Open blocks forward steps on hits 1..3.
            SetUp();
            Press(D);
            Until(() => d.Stage == ValencinaCervoStage.Open && d.BeatRemaining <= 0f);
            var anchoredPos = v.Position;
            sim.ApplyModifier<RootModifier>(v, enemy, 2f);
            Press(D, enemy.Position);
            Until(() => d.Stage != ValencinaCervoStage.Windup);
            Assert.AreEqual(0f, Vector2.Distance(anchoredPos, v.Position), 0.01f, "Root must block Cervo's forward step.");

            // 3) Root blocks ReadSlash without burning SlashRemaining or triggering attack cooldown.
            SetUp();
            enemy.Position = new Vector2(400f, 0f);
            Read.Empower();
            sim.ApplyModifier<RootModifier>(v, enemy, 2f);
            Assert.IsFalse(Read.SlashReady(v), "Rooted Valencina cannot start ReadSlash.");
            sim.Apply(v, Order.AttackUnit(enemy.Id, enemy.Position));
            Run(0.1);
            Assert.IsNull(v.Dash, "Root must prevent the ReadSlash dash.");
            Assert.Greater(Read.SlashRemaining, 0f, "Rooted attack attempt must not burn ReadSlash.");
            Assert.AreEqual(0f, v.WardAttackCooldown, 1e-4f, "Rooted attack attempt out of melee range must not trigger attack cooldown.");
        }

        [Test]
        public void PassivesDisabled_GatesPassiveScalingsAndProcs()
        {
            Learn(sim, v, ValencinaTalents.InStep);
            Learn(sim, v, ValencinaTalents.Candela);
            d.Future = 10;
            d.FutureDecayRemaining = 0.2f;
            d.InStepRemaining = 1.5f;
            d.Poise = 20;
            d.PoiseCritPct = 100f;
            Read.CooldownRemaining = 5f;

            var brk = sim.ApplyModifier<KiritsuguBulletModifier>(v, enemy, 2f);
            Assert.IsNotNull(brk);
            Assert.IsTrue(v.ArePassivesDisabled);
            Assert.AreEqual(0f, ((IPassiveStatsAbility)d).MoveSpeedBonus(v), 1e-4f);
            Assert.AreEqual(0f, ((IPassiveStatsAbility)d).MoveSpeedCap(v), 1e-4f);
            Assert.AreEqual(1f, ((IBasicAttackOverride)d).BasicAttackRate(v), 1e-4f);
            Assert.AreEqual(1f, ValencinaD.CastRate(v), 1e-4f);

            ((IBasicAttackOverride)d).OnBasicHit(sim, v, enemy, 0, blocked: false);
            Assert.IsNull(TremorModifier.Of(enemy), "OnBasicHit must not apply Tremor while passives are disabled.");

            float cdBefore = Read.CooldownRemaining;
            Run(0.5);
            Assert.AreEqual(cdBefore - 0.5f, Read.CooldownRemaining, 0.05f, "AF cooldown acceleration must pause while broken.");
            Assert.Less(d.Future, 10, "Candela must not pin AF at 10 while broken.");
        }
    }
}
