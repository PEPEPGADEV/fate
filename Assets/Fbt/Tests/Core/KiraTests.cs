using System;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class KiraTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static Unit SpawnKira(Simulation sim, int team, Vector2 pos) =>
            sim.Spawn(team, pos, 2000f, 315f, Loadouts.Kira);

        static Unit SpawnEnemy(Simulation sim, int team, Vector2 pos) =>
            sim.Spawn(team, pos, 2500f, 330f, Loadouts.Ikki);

        [Test]
        public void Snapshot_RoundTripsFullKiraState()
        {
            var sim = new Simulation();
            var kira = SpawnKira(sim, 0, Vector2.Zero);
            var ally = SpawnEnemy(sim, 0, new Vector2(-220f, 0f));
            var enemyA = SpawnEnemy(sim, 1, new Vector2(220f, 0f));
            var enemyB = SpawnEnemy(sim, 1, new Vector2(620f, 180f));

            int wIdx = SimTest.AbilityIndex<KiraW>(kira);
            int eIdx = SimTest.AbilityIndex<KiraE>(kira);
            int fIdx = SimTest.AbilityIndex<KiraF>(kira);
            int tIdx = SimTest.AbilityIndex<KiraT>(kira);
            int gIdx = SimTest.AbilityIndex<KiraCombo>(kira);

            // Round-trip mid-flight coin & drifting bubble views before they settle into mines.
            Assert.IsTrue(sim.Apply(kira, Order.Cast(wIdx, new Vector2(420f, 80f))));
            Assert.IsTrue(sim.Apply(kira, Order.Cast(eIdx, new Vector2(320f, -180f))));
            SimTest.StepSeconds(sim, 0.16f);
            Span<KiraCoinFlightView> flightBuf = stackalloc KiraCoinFlightView[4];
            Span<KiraDriftingBubbleView> bubbleBuf = stackalloc KiraDriftingBubbleView[4];
            Assert.AreEqual(1, KiraW.Of(kira).CopyActiveFlights(flightBuf));
            Assert.AreEqual(1, KiraE.Of(kira).CopyDriftingBubbles(bubbleBuf));
            var mirrorFlight = SimTest.RoundTrip(sim);
            Assert.AreEqual(1, KiraW.Of(mirrorFlight.GetUnit(kira.Id)).ActiveFlightCount);
            Assert.AreEqual(1, KiraE.Of(mirrorFlight.GetUnit(kira.Id)).DriftingCount);

            SimTest.StepSeconds(sim, 0.85f);
            KiraD.Of(kira).ApplyContactStacks(sim, kira, enemyB, 2, 7.0f);
            Assert.AreEqual(2, KiraContactBombModifier.Of(enemyB)?.Stacks);
            Assert.GreaterOrEqual(KiraD.Of(kira).Mines.Count, 2);

            // Deploy Sheer Heart Attack.
            Assert.IsTrue(sim.Apply(kira, Order.Cast(fIdx, new Vector2(180f, 0f))));
            SimTest.StepSeconds(sim, 0.35f);
            Assert.IsNotNull(KiraF.Of(kira).GetActiveSha(sim));

            // Start KiraT juggle on enemyA and round-trip mid-juggle.
            Assert.IsTrue(sim.Apply(kira, Order.Cast(tIdx, enemyA.Position)));
            for (int i = 0; i < TestTime.Ticks(0.65f); i++)
            {
                sim.Step();
                if (KiraT.Of(kira).IsJuggling) break;
            }
            Assert.IsTrue(KiraT.Of(kira).IsJuggling);

            var mirrorJuggle = SimTest.RoundTrip(sim);
            var mirrorKira = mirrorJuggle.GetUnit(kira.Id);
            Assert.AreEqual(KiraD.Of(kira).Mines.Count, KiraD.Of(mirrorKira).Mines.Count);
            Assert.IsTrue(KiraT.Of(mirrorKira).IsJuggling);
            Assert.IsNotNull(KiraF.Of(mirrorKira).GetActiveSha(mirrorJuggle));

            // Let KiraT finish via manual T/D clicks (also testing snapshot round-trip during Clicking phase),
            // then round-trip KiraCombo in Implanted and FateLoop stages.
            SimTest.StepSeconds(sim, 0.32f);
            Assert.IsTrue(sim.Apply(kira, Order.Cast(tIdx, new Vector2(400f, 0f))));
            var mirrorClicking = SimTest.RoundTrip(sim);
            Assert.AreEqual(KiraSuperPhase.Clicking, KiraT.Of(mirrorClicking.GetUnit(kira.Id)).Phase);
            SimTest.StepSeconds(sim, 0.78f);
            Assert.IsTrue(sim.Apply(kira, Order.Cast(SimTest.AbilityIndex<KiraD>(kira), new Vector2(400f, 0f))));
            SimTest.StepSeconds(sim, 0.78f);
            Assert.IsTrue(sim.Apply(kira, Order.Cast(tIdx, new Vector2(400f, 0f))));
            SimTest.StepSeconds(sim, 0.25f);
            Assert.IsFalse(KiraT.Of(kira).IsJuggling);

            Assert.IsTrue(sim.Apply(kira, Order.CastOn(gIdx, ally.Id, ally.Position)));
            SimTest.StepSeconds(sim, 0.35f);
            Assert.AreEqual(KiraBtdStage.Implanted, KiraCombo.Of(kira).Stage);
            var mirrorImplanted = SimTest.RoundTrip(sim);
            Assert.AreEqual(KiraBtdStage.Implanted, KiraCombo.Of(mirrorImplanted.GetUnit(kira.Id)).Stage);

            // Trigger Bites the Dust -> Cinematic (global time stop) -> round-trip mid-cinematic -> FateLoop -> round-trip again.
            sim.ApplyMagicalDamage(enemyB, ally, 240f);
            sim.Step();
            Assert.AreEqual(KiraBtdStage.Cinematic, KiraCombo.Of(kira).Stage);
            Assert.Less(sim.GlobalTimeScale, 0.01f, "BTD cinematic must globally freeze combat time");
            Assert.IsTrue(kira.IsComboProtected, "Kira must be combo-protected during the BTD cinematic");
            var mirrorCinematic = SimTest.RoundTrip(sim);
            Assert.AreEqual(KiraBtdStage.Cinematic, KiraCombo.Of(mirrorCinematic.GetUnit(kira.Id)).Stage);
            Assert.AreEqual(enemyB.Id, KiraCombo.Of(mirrorCinematic.GetUnit(kira.Id)).TriggerAttackerId);

            SimTest.StepSeconds(sim, KiraCombo.Of(kira).CinematicDuration + 0.05f);
            Assert.AreEqual(KiraBtdStage.FateLoop, KiraCombo.Of(kira).Stage);
            Assert.AreEqual(1f, sim.GlobalTimeScale, 1e-3f, "Global time must resume cleanly after BTD cinematic");
            Assert.IsNotNull(KiraFatedExplosionModifier.Of(enemyB));
            var mirrorFateLoop = SimTest.RoundTrip(sim);
            Assert.AreEqual(KiraBtdStage.FateLoop, KiraCombo.Of(mirrorFateLoop.GetUnit(kira.Id)).Stage);
            Assert.IsNotNull(KiraFatedExplosionModifier.Of(mirrorFateLoop.GetUnit(enemyB.Id)));
        }

        [Test]
        public void VectorDetonator_PushesEnemyIntoPinballChain_AndBlastJumpsKira()
        {
            var sim = new Simulation();
            var kira = SpawnKira(sim, 0, Vector2.Zero);
            var enemy = SpawnEnemy(sim, 1, new Vector2(310f, 0f));

            int wIdx = SimTest.AbilityIndex<KiraW>(kira);
            int dIdx = SimTest.AbilityIndex<KiraD>(kira);

            // Toss 1st coin right next to enemy (300, 0) and 2nd coin along +X pinball track (540, 0).
            Assert.IsTrue(sim.Apply(kira, Order.Cast(wIdx, new Vector2(300f, 0f))));
            SimTest.StepSeconds(sim, 0.50f);
            Assert.IsTrue(sim.Apply(kira, Order.Cast(wIdx, new Vector2(540f, 0f))));
            SimTest.StepSeconds(sim, 0.55f);
            Assert.AreEqual(2, KiraD.Of(kira).Mines.Count, "Both coins must be armed on the map");

            float hpBefore = enemy.Health;
            // Vector-detonate 1st coin at (300, 0) aimed at 0 rad (+X) straight toward the 2nd coin at (540, 0).
            Assert.IsTrue(sim.Apply(kira, Order.CastVector(dIdx, new Vector2(300f, 0f), 0f)));
            SimTest.StepSeconds(sim, 0.55f);

            // Compare against a single-coin detonation without a 2nd pinball mine to verify chain bonus damage.
            var simSingle = new Simulation();
            var kiraSingle = SpawnKira(simSingle, 0, Vector2.Zero);
            var enemySingle = SpawnEnemy(simSingle, 1, new Vector2(310f, 0f));
            Assert.IsTrue(simSingle.Apply(kiraSingle, Order.Cast(wIdx, new Vector2(300f, 0f))));
            SimTest.StepSeconds(simSingle, 0.55f);
            float singleBefore = enemySingle.Health;
            Assert.IsTrue(simSingle.Apply(kiraSingle, Order.CastVector(dIdx, new Vector2(300f, 0f), 0f)));
            SimTest.StepSeconds(simSingle, 0.55f);
            float singleDamage = singleBefore - enemySingle.Health;

            float chainDamage = hpBefore - enemy.Health;
            Assert.AreEqual(0, KiraD.Of(kira).Mines.Count, "Flying enemy must collide with and detonate the 2nd mine");
            Assert.Greater(enemy.Position.X, 450f, "Vector detonation must push enemy along the aimed +X vector");
            Assert.Greater(chainDamage, singleDamage * 2.05f, "2nd pinball link must deal amplified (+15%) chain bonus damage");
            Assert.IsNotNull(KiraHeatMarkModifier.Of(enemy), "KiraHeatMarkModifier must mark exploded enemy");
            Assert.IsNull(enemy.FindModifier<BurnModifier>(), "Kira explosions must apply ZERO BurnModifier");

            // Self Blast Jump: toss a coin under Kira's feet and vector-detonate toward +Y without self-damage.
            SimTest.StepSeconds(sim, 0.30f);
            Vector2 kiraBeforeJump = kira.Position;
            Assert.IsTrue(sim.Apply(kira, Order.Cast(wIdx, kiraBeforeJump + new Vector2(20f, 0f))));
            SimTest.StepSeconds(sim, 0.45f);
            float kiraHpBeforeJump = kira.Health;
            Assert.IsTrue(sim.Apply(kira, Order.CastVector(dIdx, kiraBeforeJump + new Vector2(20f, 0f), MathF.PI * 0.5f)));
            SimTest.StepSeconds(sim, 0.35f);

            Assert.AreEqual(kiraHpBeforeJump, kira.Health, 1e-3f, "Self Blast Jump must deal zero self-damage");
            Assert.Greater(kira.Position.Y - kiraBeforeJump.Y, 180f, "Self Blast Jump must propel Kira along the vector");
        }

        [Test]
        public void SuperT_ThreeManualLaunchExplosions_NeverAutoDetonates_AndHighlightsD()
        {
            var sim = new Simulation();
            var kira = SpawnKira(sim, 0, Vector2.Zero);
            var victim = SpawnEnemy(sim, 1, new Vector2(220f, 0f));

            int wIdx = SimTest.AbilityIndex<KiraW>(kira);
            int eIdx = SimTest.AbilityIndex<KiraE>(kira);
            int dIdx = SimTest.AbilityIndex<KiraD>(kira);
            int tIdx = SimTest.AbilityIndex<KiraT>(kira);
            var kiraD = KiraD.Of(kira);
            var kiraT = KiraT.Of(kira);

            // Lay a coin off to the side (-Y) so it stays untouched, and later a bubble along the final +Y launch lane.
            Vector2 sideCoinPos = new Vector2(-180f, -240f);
            Assert.IsTrue(sim.Apply(kira, Order.Cast(wIdx, sideCoinPos)));
            SimTest.StepSeconds(sim, 0.50f);
            Assert.AreEqual(1, kiraD.Mines.Count);
            int sideCoinId = kiraD.Mines[0].Id;

            // Cast KiraT on victim -> opening lunge brands victim with 3 manual First Bomb charges (NO auto-explosion!).
            Assert.IsTrue(sim.Apply(kira, Order.Cast(tIdx, victim.Position)));
            for (int i = 0; i < TestTime.Ticks(0.65f); i++)
            {
                sim.Step();
                if (kiraT.IsExecutionActive) break;
            }
            Assert.IsTrue(kiraT.IsExecutionActive, "KiraT lunge must enter manual Execution state");
            Assert.IsFalse(kiraT.BlocksActions(kira), "Kira must stay free to move while Execution charges are armed");

            // Verify unmistakable HUD visibility on BOTH D and T!
            Assert.IsTrue(kiraD.IsSlotHighlighted(sim, kira), "D slot MUST glow/highlight during KiraT");
            Assert.IsTrue(kiraT.IsSlotHighlighted(sim, kira), "T slot MUST glow/highlight during KiraT");
            Assert.IsTrue(kiraD.IsToggleOn(kira), "D slot MUST show active toggle glow");
            Assert.IsTrue(kiraD.CanUseInCurrentState(sim, kira), "D slot MUST NOT be greyed out during KiraT");
            Assert.IsFalse(kiraD.CanVectorCast(kira), "D must fire immediately on single click during KiraT without vector drag");
            Assert.IsFalse(kiraD.AimOnHudClickFor(kira), "D must not require extra aim click during KiraT");
            Assert.AreEqual((3, 3), kiraD.SlotCounter(kira), "D slot counter must display 3/3 charges");
            Assert.AreEqual((3, 3), kiraT.SlotCounter(kira), "T slot counter must display 3/3 charges");
            Assert.Greater(kiraD.ActiveWindowFraction(sim, kira, out float winRem), 0.90f);
            Assert.Greater(winRem, 4.5f);
            Assert.IsTrue(kiraT.HasTargetMark(kira, victim.Id, out float markRem));
            Assert.Greater(markRem, 4.5f);

            int clickCount = 0;
            int blast12Count = 0;
            int finisherCount = 0;
            int seenEvents = sim.Events.Count;

            void CollectEvents()
            {
                for (int e = seenEvents; e < sim.Events.Count; e++)
                {
                    var ev = sim.Events[e];
                    if (ev.UnitId != kira.Id || ev.AbilityIndex != tIdx || ev.Kind != SimEventKind.AbilityCue)
                        continue;
                    int cueId = KiraT.UnpackCueId(ev.SecondaryId);
                    if (cueId == KiraCue.SuperThumbClick) clickCount++;
                    else if (cueId == KiraCue.SuperJuggleBlast) blast12Count++;
                    else if (cueId == KiraCue.SuperVectorFinisher) finisherCount++;
                }
                seenEvents = sim.Events.Count;
            }

            void StepAndCollect(float sec)
            {
                CollectEvents();
                int ticks = TestTime.Ticks(sec);
                for (int i = 0; i < ticks; i++)
                {
                    sim.Step();
                    CollectEvents();
                }
            }

            // Wait past InitialArmDelay -> D displayed cooldown drops to 0 and ZERO blasts have fired automatically!
            StepAndCollect(kiraT.InitialArmDelay + 0.05f);
            Assert.IsTrue(kiraT.IsNextBlastArmed);
            kiraD.GetDisplayedCooldown(sim, kira, out float dCdRem, out _);
            Assert.AreEqual(0f, dCdRem, 1e-4f, "D displayed cooldown must be 0 when next manual blast is armed");
            Assert.AreEqual(0, clickCount + blast12Count + finisherCount, "ZERO blasts may fire before manual D/T press");

            // Kira can also walk freely while holding armed charges!
            Assert.IsTrue(sim.Apply(kira, Order.Move(new Vector2(0f, 120f))));

            // BLAST 1: manually press D aimed straight along +Y -> enemy MUST physically fly along +Y!
            Vector2 posBeforeB1 = victim.Position;
            float hpBeforeB1 = victim.Health;
            Assert.IsTrue(sim.Apply(kira, Order.Cast(dIdx, posBeforeB1 + new Vector2(0f, 350f))));
            Assert.AreEqual(KiraSuperPhase.Clicking, kiraT.Phase);
            StepAndCollect(kiraT.ThumbClickWindup + 0.04f);
            Assert.AreEqual(1, clickCount);
            Assert.AreEqual(1, blast12Count);
            Assert.AreEqual(1, kiraT.BlastsDone);
            Assert.AreEqual((2, 3), kiraD.SlotCounter(kira), "D slot counter must tick down to 2/3 after Blast 1");
            Assert.IsNotNull(victim.Knockback, "Blast 1 MUST physically launch the enemy with knockback!");
            float dmg1 = hpBeforeB1 - victim.Health;
            Assert.Greater(dmg1, 35f, "Blast 1 must deal escalating First Bomb damage");

            // Snapshot round-trip mid-execution must preserve phase, blasts done, and window timer!
            var mirror = SimTest.RoundTrip(sim);
            var mirrorT = KiraT.Of(mirror.GetUnit(kira.Id));
            Assert.IsTrue(mirrorT.IsExecutionActive);
            Assert.AreEqual(1, mirrorT.BlastsDone);
            Assert.AreEqual(kiraT.WindowRemaining, mirrorT.WindowRemaining, 1e-2f);

            // Step through Blast 1 flight -> verify visible +Y physical displacement & airborne arc!
            bool sawAirborneB1 = false;
            for (int i = 0; i < TestTime.Ticks(0.45f); i++)
            {
                sim.Step();
                if (sim.UnitHeight(victim) > 80f) sawAirborneB1 = true;
                CollectEvents();
            }
            Assert.IsTrue(sawAirborneB1, "Blast 1 launch must arc visibly into the air");
            Assert.Greater(victim.Position.Y - posBeforeB1.Y, 180f, "Blast 1 must physically launch enemy along aimed +Y");
            Assert.Greater(kira.Position.Y, 20f, "Kira must stay free to move while clicking D");

            // BLAST 2: manually press D aimed straight along +X (different direction!) -> enemy MUST fly +X!
            StepAndCollect(0.15f);
            Assert.IsTrue(kiraT.IsNextBlastArmed);
            Vector2 posBeforeB2 = victim.Position;
            float hpBeforeB2 = victim.Health;
            Assert.IsTrue(sim.Apply(kira, Order.Cast(dIdx, posBeforeB2 + new Vector2(360f, 0f))));
            StepAndCollect(kiraT.ThumbClickWindup + 0.04f);
            Assert.AreEqual(2, clickCount);
            Assert.AreEqual(2, blast12Count);
            Assert.AreEqual(2, kiraT.BlastsDone);
            Assert.AreEqual((1, 3), kiraD.SlotCounter(kira), "D slot counter must tick down to 1/3 after Blast 2");
            Assert.IsNotNull(victim.Knockback, "Blast 2 MUST physically launch the enemy with knockback!");
            float dmg2 = hpBeforeB2 - victim.Health;
            Assert.Greater(dmg2, dmg1, "Blast 2 must deal higher First Bomb damage than Blast 1");
            StepAndCollect(0.50f);
            Assert.Greater(victim.Position.X - posBeforeB2.X, 220f, "Blast 2 must physically launch enemy along aimed +X");

            // Plant a bubble mine directly along +Y from victim's new landing spot to verify Blast 3 pinball launch!
            Vector2 bubblePos = victim.Position + new Vector2(0f, 240f);
            Assert.IsTrue(sim.Apply(kira, Order.Cast(eIdx, bubblePos)));
            StepAndCollect(1.45f);
            Assert.AreEqual(2, kiraD.Mines.Count);

            // BLAST 3: press T aimed straight into the bubble along +Y -> massive launch + pinball mine detonation!
            Vector2 posBeforeB3 = victim.Position;
            float hpBeforeB3 = victim.Health;
            Assert.IsTrue(sim.Apply(kira, Order.Cast(tIdx, bubblePos + new Vector2(0f, 200f))));
            StepAndCollect(kiraT.ThumbClickWindup + 0.04f);
            Assert.AreEqual(3, clickCount, "Exactly 3 manual thumb-clicks must fire");
            Assert.AreEqual(2, blast12Count);
            Assert.AreEqual(1, finisherCount, "Blast 3 is the directional climax finisher");
            Assert.IsFalse(kiraT.IsExecutionActive);
            Assert.IsFalse(kiraD.IsSlotHighlighted(sim, kira), "D highlight must clear once all 3 charges are spent");
            Assert.IsNotNull(victim.Knockback, "Blast 3 MUST physically launch the enemy!");
            float dmg3 = hpBeforeB3 - victim.Health;
            Assert.Greater(dmg3, dmg2, "Blast 3 must deal peak climax damage higher than Blast 2");

            StepAndCollect(0.55f);
            Assert.Greater(victim.Position.Y - posBeforeB3.Y, 180f, "Blast 3 must launch victim along aimed +Y");
            Assert.AreEqual(1, kiraD.Mines.Count, "Aimed 3rd-blast flight must slam victim into the bubble mine via pinball");
            Assert.AreEqual(sideCoinId, kiraD.Mines[0].Id, "Off-axis coin mine must remain untouched");

            // STRICT INVARIANT: ZERO AUTOMATIC EXPLOSIONS if the player NEVER presses D or T!
            var simNoClick = new Simulation();
            var kiraIdle = SpawnKira(simNoClick, 0, Vector2.Zero);
            var victimIdle = SpawnEnemy(simNoClick, 1, new Vector2(220f, 0f));
            var tIdle = KiraT.Of(kiraIdle);
            int tIdxIdle = SimTest.AbilityIndex<KiraT>(kiraIdle);
            Assert.IsTrue(simNoClick.Apply(kiraIdle, Order.Cast(tIdxIdle, victimIdle.Position)));
            for (int i = 0; i < TestTime.Ticks(0.65f); i++)
            {
                simNoClick.Step();
                if (tIdle.IsExecutionActive) break;
            }
            Assert.IsTrue(tIdle.IsExecutionActive);
            float hpAfterGrab = victimIdle.Health;
            int evBeforeWait = simNoClick.Events.Count;

            // Wait well past WindowDuration (5.0 s) without EVER pressing D or T!
            SimTest.StepSeconds(simNoClick, 6.0f);
            Assert.IsFalse(tIdle.IsExecutionActive, "Unused charges must expire cleanly after window_duration");
            Assert.AreEqual(0, tIdle.BlastsDone, "ZERO automatic blasts may fire when player never presses D/T");
            Assert.AreEqual(hpAfterGrab, victimIdle.Health, 1e-3f, "Victim must take ZERO automatic blast damage");
            for (int e = evBeforeWait; e < simNoClick.Events.Count; e++)
            {
                var ev = simNoClick.Events[e];
                if (ev.UnitId == kiraIdle.Id && ev.AbilityIndex == tIdxIdle && ev.Kind == SimEventKind.AbilityCue)
                {
                    int cue = KiraT.UnpackCueId(ev.SecondaryId);
                    Assert.AreNotEqual(KiraCue.SuperJuggleBlast, cue, "No auto SuperJuggleBlast cue may emit");
                    Assert.AreNotEqual(KiraCue.SuperVectorFinisher, cue, "No auto SuperVectorFinisher cue may emit");
                }
            }
        }

        [Test]
        public void SuperT_RespectsInterruptAndComboSafetyChecklist()
        {
            int tIdx;

            // 1. Cannot grab an anchored combo caster (Ikki G cast), Reaction-Charm stun-guarded enemy, or LVL 3 frontal shield.
            {
                var sim = new Simulation();
                var kira = SpawnKira(sim, 0, Vector2.Zero);
                var anchored = SpawnEnemy(sim, 1, new Vector2(200f, 0f));
                tIdx = SimTest.AbilityIndex<KiraT>(kira);

                sim.GiveHeroRelic(anchored);
                var boost = sim.ApplyModifier<CombatBoostModifier>(anchored, anchored, 10.0f);
                boost.SourceAbility = SimTest.AbilityIndex<IkkiF>(anchored);
                Assert.IsTrue(sim.Apply(anchored, Order.Cast(SimTest.AbilityIndex<IkkiCombo>(anchored), anchored.Position)));
                SimTest.StepSeconds(sim, 0.25f);
                Assert.IsTrue(anchored.IsComboAnchored);

                Assert.IsTrue(sim.Apply(kira, Order.Cast(tIdx, anchored.Position)));
                SimTest.StepSeconds(sim, 0.50f);
                Assert.IsFalse(KiraT.Of(kira).IsExecutionActive, "KiraT must not grab a combo-anchored enemy");
            }
            {
                var sim = new Simulation();
                var kira = SpawnKira(sim, 0, Vector2.Zero);
                var charmGuarded = SpawnEnemy(sim, 1, new Vector2(200f, 0f));
                tIdx = SimTest.AbilityIndex<KiraT>(kira);

                var charm = sim.ApplyModifier<ReactionCharmModifier>(charmGuarded, charmGuarded, 3.0f);
                charm.CharmId = ItemId.Kawarimi;
                charm.StunGuardActive = true;
                Assert.IsTrue(sim.Apply(kira, Order.Cast(tIdx, charmGuarded.Position)));
                SimTest.StepSeconds(sim, 0.50f);
                Assert.IsFalse(KiraT.Of(kira).IsExecutionActive, "KiraT must not grab a ReactionCharm stun-guarded enemy");
            }
            {
                var sim = new Simulation();
                var kira = SpawnKira(sim, 0, Vector2.Zero);
                var shielded = SpawnEnemy(sim, 1, new Vector2(200f, 0f));
                Simulation.Face(shielded, new Vector2(-1f, 0f), instant: true);
                tIdx = SimTest.AbilityIndex<KiraT>(kira);

                sim.ApplyDefense(shielded, shielded, level: 3, duration: 3.0f, angle: 180f, ParryKind.None);
                Assert.IsTrue(sim.Apply(kira, Order.Cast(tIdx, shielded.Position)));
                SimTest.StepSeconds(sim, 0.40f);
                Assert.IsFalse(KiraT.Of(kira).IsExecutionActive, "KiraT (LVL 2) must be blocked by a LVL 3 shield");
            }

            // 2. Kira does NOT gain false self-invulnerability during KiraT: stunning Kira blocks manual D/T detonation
            //    and cancels any in-progress 0.10 s thumb-click windup without firing a blast!
            {
                var sim = new Simulation();
                var kira = SpawnKira(sim, 0, Vector2.Zero);
                var victim = SpawnEnemy(sim, 1, new Vector2(200f, 0f));
                var enemyHelper = SpawnEnemy(sim, 1, new Vector2(0f, 250f));
                tIdx = SimTest.AbilityIndex<KiraT>(kira);
                int dIdx = SimTest.AbilityIndex<KiraD>(kira);
                var kiraT = KiraT.Of(kira);
                var kiraD = KiraD.Of(kira);

                Assert.IsTrue(sim.Apply(kira, Order.Cast(tIdx, victim.Position)));
                for (int i = 0; i < TestTime.Ticks(0.65f); i++)
                {
                    sim.Step();
                    if (kiraT.IsExecutionActive) break;
                }
                Assert.IsTrue(kiraT.IsExecutionActive);
                Assert.IsFalse(kira.IsComboAnchored, "KiraT must not grant IsComboAnchored");
                SimTest.StepSeconds(sim, kiraT.InitialArmDelay + 0.04f);

                // Start a manual click, then stun Kira mid-windup -> click MUST cancel with 0 blasts fired!
                Assert.IsTrue(sim.Apply(kira, Order.Cast(dIdx, victim.Position + new Vector2(200f, 0f))));
                Assert.AreEqual(KiraSuperPhase.Clicking, kiraT.Phase);
                sim.ApplyModifier<StunModifier>(kira, enemyHelper, 1.0f);
                sim.Step();
                Assert.AreEqual(KiraSuperPhase.Armed, kiraT.Phase, "Stunning Kira mid-click must cancel thumb-click windup");
                Assert.AreEqual(0, kiraT.BlastsDone, "Stunned Kira must not detonate");
                Assert.IsFalse(kiraD.CanUseInCurrentState(sim, kira), "D must show unusable while Kira is stunned");
                Assert.IsFalse(kiraT.CanUseInCurrentState(sim, kira), "T must show unusable while Kira is stunned");
                Assert.IsFalse(sim.Apply(kira, Order.Cast(dIdx, victim.Position + new Vector2(200f, 0f))),
                    "Pressing D while stunned must be rejected");
                SimTest.StepSeconds(sim, 0.30f);
                Assert.AreEqual(0, kiraT.BlastsDone, "No blast may detonate while Kira remains stunned");
            }
        }

        [Test]
        public void SheerHeartAttack_TargetsHeatMarkedEnemy_AndTelegraphs()
        {
            var sim = new Simulation();
            var kira = SpawnKira(sim, 0, Vector2.Zero);
            var closerUnmarked = SpawnEnemy(sim, 1, new Vector2(260f, 120f));
            var fartherHeatMarked = SpawnEnemy(sim, 1, new Vector2(520f, 0f));

            KiraD.Of(kira).ApplyHeatMark(sim, kira, fartherHeatMarked, isChainLink: false);
            Assert.IsNotNull(KiraHeatMarkModifier.Of(fartherHeatMarked));
            Assert.IsNull(fartherHeatMarked.FindModifier<BurnModifier>(), "Heat Mark must never use BurnModifier");

            int fIdx = SimTest.AbilityIndex<KiraF>(kira);
            Assert.IsTrue(sim.Apply(kira, Order.Cast(fIdx, new Vector2(100f, 0f))));
            SimTest.StepSeconds(sim, 0.25f);

            var kiraF = KiraF.Of(kira);
            var shaUnit = kiraF.GetActiveSha(sim);
            Assert.IsNotNull(shaUnit, "Sheer Heart Attack summon must deploy");
            var shaAb = SheerHeartAttackAbility.Of(shaUnit);
            Assert.IsNotNull(shaAb);

            sim.Step();
            Assert.AreEqual(fartherHeatMarked.Id, shaAb.TargetUnitId, "SHA must prioritize Tier-3 Heat-Marked enemy over closer unmarked enemy");

            // Step until SHA enters Windup telegraph and locks onto its pounce target.
            bool sawTelegraph = false;
            bool sawPounceAirborne = false;
            float hpAtTelegraphStart = fartherHeatMarked.Health;
            for (int i = 0; i < TestTime.Ticks(2.5f); i++)
            {
                sim.Step();
                if (shaAb.IsTelegraphing)
                {
                    sawTelegraph = true;
                    hpAtTelegraphStart = fartherHeatMarked.Health;
                    break;
                }
            }
            Assert.IsTrue(sawTelegraph, "SHA must enter its Windup -> Pounce -> Fuse telegraph before exploding");
            Assert.AreEqual(ShaStage.Windup, shaAb.Stage);
            Assert.Greater(shaAb.TelegraphRemaining, 0.70f);

            // Halfway through the Windup, no blast damage has landed yet.
            SimTest.StepSeconds(sim, 0.22f);
            Assert.IsTrue(shaAb.IsTelegraphing);
            Assert.AreEqual(hpAtTelegraphStart, fartherHeatMarked.Health, 1e-3f, "Telegraph window must give enemy fair reaction time before blast");

            // Step through airborne Pouncing + Fuse -> confirm airborne height and detonation!
            for (int i = 0; i < TestTime.Ticks(0.90f); i++)
            {
                sim.Step();
                if (shaAb.Stage == ShaStage.Pouncing && sim.UnitHeight(shaUnit) > 90f)
                    sawPounceAirborne = true;
            }
            Assert.IsTrue(sawPounceAirborne, "SHA must visibly leap airborne during its pounce");
            Assert.IsFalse(shaAb.IsTelegraphing);
            Assert.Less(fartherHeatMarked.Health, hpAtTelegraphStart - 80f, "SHA explosion must damage marked target after pounce + fuse");
            Assert.Greater(shaAb.RearmRemaining, 1.5f);
        }

        [Test]
        public void BitesTheDust_RewindsWorld_PreservesMonotonicTick_AndCancelsOnRecallOrDeath()
        {
            // 1. Full rewind: HP, positions, broken props, and enemy cooldowns rewind ~4.0 s while Tick stays monotonic,
            //    and KiraFatedExplosionModifier replays echo blasts + final fated blast.
            var sim = new Simulation();
            var kira = SpawnKira(sim, 0, Vector2.Zero);
            var ally = SpawnEnemy(sim, 0, new Vector2(-180f, 0f));
            var enemy = SpawnEnemy(sim, 1, new Vector2(480f, 0f));
            var prop = sim.SpawnRestingProp(MapPropKind.TrashBin, new Vector2(150f, 150f), 0f);

            int gIdx = SimTest.AbilityIndex<KiraCombo>(kira);
            int enemyQIdx = 0;

            // Record initial checkpoints at t = 0..0.5 s while ally & enemy are at full HP and prop is intact.
            SimTest.StepSeconds(sim, 0.55f);
            Vector2 enemyEarlyPos = enemy.Position;
            float allyEarlyHp = ally.Health;
            Assert.IsTrue(sim.IsMapPropAvailable(prop.Id));

            // Advance 2.0 s into the window: break the map prop, spend enemy Q cooldown, move enemy, and record a Kira explosion on enemy!
            SimTest.StepSeconds(sim, 1.60f);
            sim.BreakMapProp(prop.Id);
            Assert.IsFalse(sim.IsMapPropAvailable(prop.Id), "Prop broken in the timeline about to be erased");
            enemy.Abilities[enemyQIdx].CooldownRemaining = 9.0f;
            enemy.SnapPosition(new Vector2(260f, 140f), sim.Tick);
            sim.ApplyMagicalDamage(kira, enemy, 180f);
            KiraD.Of(kira).RecordExplosionForBtd(sim, kira, enemy);

            // Implant Bites the Dust on ally, step to ~4.0 s from the early checkpoint, then have enemy damage ally!
            Assert.IsTrue(sim.Apply(kira, Order.CastOn(gIdx, ally.Id, ally.Position)));
            SimTest.StepSeconds(sim, 1.85f);
            Assert.AreEqual(KiraBtdStage.Implanted, KiraCombo.Of(kira).Stage);

            long tickBeforeTrigger = sim.Tick;
            sim.ApplyMagicalDamage(enemy, ally, 350f);
            sim.Step();

            Assert.AreEqual(KiraBtdStage.Cinematic, KiraCombo.Of(kira).Stage, "Triggering BTD must enter the 3D cinematic time-stop stage first");
            Assert.Less(sim.GlobalTimeScale, 0.01f, "BTD cinematic must freeze world time");
            Assert.IsTrue(kira.IsComboProtected && kira.IsComboAnchored, "Kira must be combo-protected and anchored during BTD cinematic");

            // Step through the full cinematic duration -> executes world rewind back to the PRE-CINEMATIC T-4s checkpoint!
            SimTest.StepSeconds(sim, KiraCombo.Of(kira).CinematicDuration + 0.05f);

            Assert.Greater(sim.Tick, tickBeforeTrigger, "Simulation.Tick must stay strictly monotonic across World Rewind");
            Assert.AreEqual(1f, sim.GlobalTimeScale, 1e-3f, "Global time must restore to 1.0x after cinematic finishes");
            Assert.IsNull(KiraBtdTimeStopModifier.Of(kira), "BTD time-stop modifier must be cleared after cinematic");
            Assert.AreEqual(KiraBtdStage.FateLoop, KiraCombo.Of(kira).Stage, "KiraCombo must enter FateLoop after cinematic world rewind");
            Assert.AreEqual(allyEarlyHp, ally.Health, 1e-2f, "Ally HP must rewind back to the ~T-4s pre-cinematic checkpoint");
            Assert.Less(Vector2.Distance(enemyEarlyPos, enemy.Position), 5f, "Enemy position must rewind to ~T-4s");
            Assert.AreEqual(0f, enemy.Abilities[enemyQIdx].CooldownRemaining, 1e-3f, "Enemy cooldown spent during erased timeline must rewind");
            Assert.IsTrue(sim.IsMapPropAvailable(prop.Id), "Broken map prop must be restored by world rewind");

            var fated = KiraFatedExplosionModifier.Of(enemy);
            Assert.IsNotNull(fated, "Triggering enemy must carry KiraFatedExplosionModifier");
            Assert.GreaterOrEqual(fated.EchoCount, 1, "Explosion from erased timeline must be baked as an echo timestamp");

            float enemyHpPostRewind = enemy.Health;
            // Step past the echo timestamp (< 4.0 s) and verify the echo blast damages enemy before the final 4.0 s blast.
            SimTest.StepSeconds(sim, fated.EchoAt0 + 0.15f);
            float enemyHpAfterEcho = enemy.Health;
            Assert.Less(enemyHpAfterEcho, enemyHpPostRewind - 20f, "Echo blast must replay damage at its recorded relative timestamp");

            // Step through the remainder of the 4.0 s FateLoop -> final fated blast detonates!
            SimTest.StepSeconds(sim, 4.2f - (fated.EchoAt0 + 0.15f));
            Assert.IsNull(KiraFatedExplosionModifier.Of(enemy));
            Assert.Less(enemy.Health, enemyHpAfterEcho - 120f, "Final fated explosion must detonate at 4.0 s");

            // 2. Manual recall during FateLoop (Josuke counterplay) cancels KiraFatedExplosionModifier!
            {
                var simRecall = new Simulation();
                var k2 = SpawnKira(simRecall, 0, Vector2.Zero);
                var a2 = SpawnEnemy(simRecall, 0, new Vector2(-180f, 0f));
                var e2 = SpawnEnemy(simRecall, 1, new Vector2(360f, 0f));
                SimTest.StepSeconds(simRecall, 1.2f);
                Assert.IsTrue(simRecall.Apply(k2, Order.CastOn(gIdx, a2.Id, a2.Position)));
                SimTest.StepSeconds(simRecall, 0.5f);
                simRecall.ApplyMagicalDamage(e2, a2, 220f);
                simRecall.Step();
                Assert.AreEqual(KiraBtdStage.Cinematic, KiraCombo.Of(k2).Stage);
                SimTest.StepSeconds(simRecall, KiraCombo.Of(k2).CinematicDuration + 0.05f);
                Assert.AreEqual(KiraBtdStage.FateLoop, KiraCombo.Of(k2).Stage);
                Assert.IsNotNull(KiraFatedExplosionModifier.Of(e2));

                SimTest.StepSeconds(simRecall, 0.30f);
                float e2HpBeforeRecall = e2.Health;
                Assert.IsTrue(simRecall.Apply(k2, Order.Cast(gIdx, k2.Position)), "Recasting G during FateLoop must recall Killer Queen");
                simRecall.Step();
                Assert.AreEqual(KiraBtdStage.None, KiraCombo.Of(k2).Stage);
                Assert.IsNull(KiraFatedExplosionModifier.Of(e2), "Recalling Killer Queen must cancel KiraFatedExplosionModifier");
                Assert.Greater(KiraCombo.Of(k2).CooldownRemaining, 400f, "500 s combo CD stays spent after breaking FateLoop");
                SimTest.StepSeconds(simRecall, 4.0f);
                Assert.AreEqual(e2HpBeforeRecall, e2.Health, 1e-3f, "Cancelled fated explosion must deal zero damage");
            }

            // 3. Killing Kira during FateLoop cancels KiraFatedExplosionModifier, and zero talents alter KiraCombo!
            {
                var simDeath = new Simulation();
                var k3 = SpawnKira(simDeath, 0, Vector2.Zero);
                var kTalented = SpawnKira(simDeath, 0, new Vector2(-500f, 0f));
                kTalented.TalentMask = TalentCatalog.ValidMask;
                var cBase = KiraCombo.Of(k3);
                var cTal = KiraCombo.Of(kTalented);
                Assert.AreEqual(cBase.EffectiveCooldown(k3), cTal.EffectiveCooldown(kTalented), 1e-4f);
                Assert.AreEqual(cBase.CastTimeFor(k3), cTal.CastTimeFor(kTalented), 1e-4f);
                Assert.AreEqual(cBase.FatedBlastDamageMultiplier, cTal.FatedBlastDamageMultiplier, 1e-4f);
                Assert.AreEqual(cBase.EchoDamageMultiplier, cTal.EchoDamageMultiplier, 1e-4f);

                var e3 = SpawnEnemy(simDeath, 1, new Vector2(360f, 0f));
                SimTest.StepSeconds(simDeath, 1.2f);
                Assert.IsTrue(simDeath.Apply(k3, Order.CastOn(gIdx, kTalented.Id, kTalented.Position)));
                SimTest.StepSeconds(simDeath, 0.5f);
                simDeath.ApplyMagicalDamage(e3, kTalented, 220f);
                simDeath.Step();
                Assert.AreEqual(KiraBtdStage.Cinematic, cBase.Stage);
                SimTest.StepSeconds(simDeath, cBase.CinematicDuration + 0.05f);
                Assert.AreEqual(KiraBtdStage.FateLoop, cBase.Stage);
                Assert.IsNotNull(KiraFatedExplosionModifier.Of(e3));

                float e3Hp = e3.Health;
                simDeath.ApplyDamage(e3, k3, 9999f);
                Assert.IsFalse(k3.IsAlive);
                simDeath.Step();
                Assert.AreEqual(KiraBtdStage.None, cBase.Stage);
                Assert.IsNull(KiraFatedExplosionModifier.Of(e3), "Killing Kira must cancel fated explosions immediately");
                SimTest.StepSeconds(simDeath, 4.0f);
                Assert.AreEqual(e3Hp, e3.Health, 1e-3f);
            }
        }

        [Test]
        public void StandLungeQ_NeverDashesHero_AndStandRushR_GrabsVictimIntoMines()
        {
            // 1. KiraQ sends Killer Queen lunging forward while Kira himself never dashes and keeps his move order.
            {
                var sim = new Simulation();
                var kira = SpawnKira(sim, 0, Vector2.Zero);
                var enemy = SpawnEnemy(sim, 1, new Vector2(280f, 0f));
                int qIdx = SimTest.AbilityIndex<KiraQ>(kira);

                Assert.IsTrue(sim.Apply(kira, Order.Move(new Vector2(0f, 350f))));
                sim.Step();
                Assert.IsTrue(kira.MoveTarget.HasValue);

                Assert.IsTrue(sim.Apply(kira, Order.Cast(qIdx, enemy.Position)));
                for (int i = 0; i < TestTime.Ticks(0.75f); i++)
                {
                    sim.Step();
                    Assert.IsNull(kira.Dash, "Kira himself must NEVER dash on Q");
                }
                Assert.Greater(kira.Position.Y, 35f, "Kira must continue walking freely along +Y during Q");
                Assert.AreEqual(1, KiraContactBombModifier.Of(enemy)?.Stacks, "Killer Queen Stand lunge must plant Contact Bomb on enemy");
            }

            // 2. KiraR rushes Killer Queen forward, grabs victim with KiraRushHoldModifier, plants 2 stacks,
            //    and launches victim into a pre-laid W coin mine — while whiffing R ends cleanly without 0.8s empty-air punching!
            {
                var simWhiff = new Simulation();
                var kiraWhiff = SpawnKira(simWhiff, 0, Vector2.Zero);
                int rIdx = SimTest.AbilityIndex<KiraR>(kiraWhiff);
                Assert.IsTrue(simWhiff.Apply(kiraWhiff, Order.Cast(rIdx, new Vector2(300f, 0f))));
                SimTest.StepSeconds(simWhiff, 0.36f);
                Assert.IsFalse(KiraR.Of(kiraWhiff).IsBarraging, "Whiffed R must end right after Killer Queen's short rush instead of punching empty air");

                var simGrab = new Simulation();
                var kira = SpawnKira(simGrab, 0, Vector2.Zero);
                var victim = SpawnEnemy(simGrab, 1, new Vector2(240f, 0f));
                int wIdx = SimTest.AbilityIndex<KiraW>(kira);
                rIdx = SimTest.AbilityIndex<KiraR>(kira);

                // Pre-lay a coin mine along +X at (520, 0) to catch Killer Queen's forward-driving rush + explosive palm launch!
                Assert.IsTrue(simGrab.Apply(kira, Order.Cast(wIdx, new Vector2(520f, 0f))));
                SimTest.StepSeconds(simGrab, 0.65f);
                Assert.AreEqual(1, KiraD.Of(kira).Mines.Count);

                float victimStartX = victim.Position.X;
                Assert.IsTrue(simGrab.Apply(kira, Order.Cast(rIdx, victim.Position)));
                bool sawHold = false;
                bool sawWindupCue = false;
                bool sawFinisherCue = false;
                Vector2 finisherCueDir = default;
                int seenEv = simGrab.Events.Count;
                for (int i = 0; i < TestTime.Ticks(0.95f); i++)
                {
                    simGrab.Step();
                    if (KiraRushHoldModifier.Of(victim, kira) != null)
                    {
                        sawHold = true;
                        break;
                    }
                }
                Assert.IsTrue(sawHold, "KiraR must grab and pin victim in KiraRushHoldModifier during Stand Rush flurry");
                var mirrorR = SimTest.RoundTrip(simGrab);
                Assert.IsTrue(KiraR.Of(mirrorR.GetUnit(kira.Id)).IsBarraging);

                // Step tick-by-tick so SimEvent cues (which clear each tick) are captured across barrage push, windup & finisher!
                void CollectRCues()
                {
                    for (int e = 0; e < simGrab.Events.Count; e++)
                    {
                        var ev = simGrab.Events[e];
                        if (ev.UnitId != kira.Id || ev.AbilityIndex != rIdx || ev.Kind != SimEventKind.AbilityCue) continue;
                        int cueId = KiraR.UnpackCueId(ev.SecondaryId);
                        if (cueId == KiraCue.BarrageFinisherWindup) sawWindupCue = true;
                        if (cueId == KiraCue.BarrageFinisher)
                        {
                            sawFinisherCue = true;
                            KiraR.TryUnpackCueDirection(ev.SecondaryId, out finisherCueDir);
                        }
                    }
                }
                CollectRCues();
                for (int i = 0; i < TestTime.Ticks(0.85f); i++) { simGrab.Step(); CollectRCues(); }
                Assert.Greater(victim.Position.X, victimStartX + 95f, "KiraR barrage must visibly drive victim forward with punch momentum");

                for (int i = 0; i < TestTime.Ticks(0.90f); i++) { simGrab.Step(); CollectRCues(); }
                Assert.IsFalse(KiraR.Of(kira).IsBarraging);
                Assert.IsTrue(sawWindupCue, "KiraR must emit BarrageFinisherWindup before explosive palm detonation");
                Assert.IsTrue(sawFinisherCue, "KiraR must emit BarrageFinisher cue");
                Assert.Greater(finisherCueDir.X, 0.98f, "BarrageFinisher cue must pack exact aimed +X launch direction");
                Assert.AreEqual(2, KiraContactBombModifier.Of(victim)?.Stacks, "KiraR finisher must plant 2 Contact Bomb stacks");
                Assert.AreEqual(0, KiraD.Of(kira).Mines.Count, "KiraR palm launch must knock victim straight into the pre-laid coin mine");
            }

            // 2b. KiraR preserves aimed cast direction on point-blank off-axis grabs (never twists sideways/backwards)
            //     and KiraT ignores cursor jitter within deadzone around victim position!
            {
                var simDir = new Simulation();
                var kira = SpawnKira(simDir, 0, Vector2.Zero);
                var offAxis = SpawnEnemy(simDir, 1, new Vector2(30f, 82f));
                int rIdxDir = SimTest.AbilityIndex<KiraR>(kira);
                Assert.IsTrue(simDir.Apply(kira, Order.Cast(rIdxDir, new Vector2(400f, 0f))));
                SimTest.StepSeconds(simDir, 0.30f);
                var rDir = KiraR.Of(kira);
                Assert.IsTrue(rDir.IsBarraging, "Point-blank off-axis enemy inside rush lane should be grabbed");
                Assert.Greater(rDir.BarrageDirection.X, 0.98f, "KiraR must preserve aimed +X cast direction instead of snapping sideways toward off-axis enemy");
                Assert.Less(MathF.Abs(rDir.BarrageDirection.Y), 0.05f, "KiraR must not twist sideways on point-blank contact");

                var simT = new Simulation();
                var kt = SpawnKira(simT, 0, Vector2.Zero);
                var vt = SpawnEnemy(simT, 1, new Vector2(220f, 0f));
                int tIdxJitter = SimTest.AbilityIndex<KiraT>(kt);
                Assert.IsTrue(simT.Apply(kt, Order.Cast(tIdxJitter, vt.Position)));
                for (int i = 0; i < TestTime.Ticks(0.65f); i++)
                {
                    simT.Step();
                    if (KiraT.Of(kt).IsExecutionActive) break;
                }
                var tAb = KiraT.Of(kt);
                Assert.IsTrue(tAb.IsExecutionActive);
                // Hovering/jittering cursor 18 u behind the victim center must NOT flip AimedLaunchDirection backwards!
                Assert.IsTrue(simT.Apply(kt, Order.Aim(vt.Position + new Vector2(-18f, 12f))));
                Assert.Greater(tAb.AimedLaunchDirection.X, 0.95f, "KiraT aim deadzone must prevent micro cursor jitter on victim from flipping launch direction");
                // Pulling cursor clearly away (> 60 u) must still steer 360° immediately.
                Assert.IsTrue(simT.Apply(kt, Order.Aim(vt.Position + new Vector2(0f, 180f))));
                Assert.Greater(tAb.AimedLaunchDirection.Y, 0.95f, "Pulling cursor outside deadzone must steer KiraT launch cleanly");
            }

            // 3. KiraCombo allows unconditional Self-Implant at 100% HP and prevents lethal damage on trigger!
            {
                var simSelf = new Simulation();
                var kira = SpawnKira(simSelf, 0, Vector2.Zero);
                var master = simSelf.Spawn(0, new Vector2(-900f, 0f), 1600f, 280f, Loadouts.Kiritsugu);
                var enemy = SpawnEnemy(simSelf, 1, new Vector2(320f, 0f));
                int gIdx = SimTest.AbilityIndex<KiraCombo>(kira);

                SimTest.StepSeconds(simSelf, 0.60f);
                // Aiming at empty space / near Kira at 100% HP implants on Kira himself (never hijacked by off-screen Master).
                Assert.IsTrue(simSelf.Apply(kira, Order.Cast(gIdx, new Vector2(120f, 0f))));
                SimTest.StepSeconds(simSelf, 0.35f);
                Assert.AreEqual(KiraBtdStage.Implanted, KiraCombo.Of(kira).Stage);
                Assert.AreEqual(kira.Id, KiraCombo.Of(kira).ImplantedHostId, "Self-aimed G at 100% HP must implant on Kira himself");
                Assert.IsNull(KiraBitesTheDustHostModifier.Of(master));

                // Enemy deals lethal 9999 damage -> Bites the Dust prevents Kira's death, plays cinematic, rewinds 4s, unlocks Stand, and dooms enemy!
                simSelf.ApplyMagicalDamage(enemy, kira, 9999f);
                simSelf.Step();
                Assert.IsTrue(kira.IsAlive, "Self-implanted Bites the Dust must save Kira from lethal enemy damage");
                Assert.AreEqual(KiraBtdStage.Cinematic, KiraCombo.Of(kira).Stage);
                SimTest.StepSeconds(simSelf, KiraCombo.Of(kira).CinematicDuration + 0.05f);
                Assert.IsTrue(kira.IsAlive, "Kira must stay alive after cinematic world rewind");
                Assert.AreEqual(KiraBtdStage.FateLoop, KiraCombo.Of(kira).Stage);
                Assert.IsFalse(KiraCombo.Of(kira).LocksStand, "Killer Queen Stand must unlock immediately during FateLoop");
                Assert.IsNotNull(KiraFatedExplosionModifier.Of(enemy));
            }
        }

        [Test]
        public void CoreP0Fixes_RNoDoubleSplash_ELvl2Impact_DRespectsFoW_ComboMasterTrigger()
        {
            // 1. KiraR finisher must NOT double-hit the grabbed primary victim via ApplySecondaryConeSplash!
            {
                var sim = new Simulation();
                var kira = SpawnKira(sim, 0, Vector2.Zero);
                var primary = SpawnEnemy(sim, 1, new Vector2(210f, 0f));
                var bystander = SpawnEnemy(sim, 1, new Vector2(260f, 45f));
                var kiraR = KiraR.Of(kira);
                int rIdx = SimTest.AbilityIndex<KiraR>(kira);

                float pBefore = primary.Health;
                float bBefore = bystander.Health;
                Assert.IsTrue(sim.Apply(kira, Order.Cast(rIdx, primary.Position)));
                SimTest.StepSeconds(sim, 1.75f);
                Assert.IsFalse(kiraR.IsBarraging);

                float pDmg = pBefore - primary.Health;
                float bDmg = bBefore - bystander.Health;
                // Expected total primary damage: 10 ticks * 0.14 * INT + 1.10 * INT = 2.50 * INT (mitigated by MR).
                // Double-splash bug would add another +0.605 * INT (~3.105 * INT).
                float mrScale = 1f - primary.MagicResistance;
                float expectedPrimary = kira.Intelligence * (kiraR.BarrageTicks * kiraR.TickDamageMultiplier + kiraR.FinisherDamageMultiplier) * mrScale;
                Assert.AreEqual(expectedPrimary, pDmg, 6.0f, "Primary R victim must NOT be double-hit by secondary cone splash");
                Assert.Greater(bDmg, 10f, "Bystander in finisher cone must still take secondary splash damage");
            }

            // 2. KiraE drifting bubble collision uses LVL 2 (pierces LVL 1 shield, blocked by LVL 2 shield).
            {
                var sim = new Simulation();
                var kira = SpawnKira(sim, 0, Vector2.Zero);
                var victim = SpawnEnemy(sim, 1, new Vector2(260f, 0f));
                Simulation.Face(victim, new Vector2(-1f, 0f), instant: true);
                sim.ApplyDefense(victim, victim, level: 1, duration: 2.5f, angle: 360f, ParryKind.None);
                float hpBefore = victim.Health;
                Assert.IsTrue(sim.Apply(kira, Order.Cast(SimTest.AbilityIndex<KiraE>(kira), new Vector2(450f, 0f))));
                SimTest.StepSeconds(sim, 0.75f);
                Assert.Less(victim.Health, hpBefore, "KiraE drifting bubble (LVL 2) must pierce a LVL 1 shield");

                var sim2 = new Simulation();
                var kira2 = SpawnKira(sim2, 0, Vector2.Zero);
                var victim2 = SpawnEnemy(sim2, 1, new Vector2(260f, 0f));
                Simulation.Face(victim2, new Vector2(-1f, 0f), instant: true);
                sim2.ApplyDefense(victim2, victim2, level: 2, duration: 2.5f, angle: 360f, ParryKind.None);
                float hpBefore2 = victim2.Health;
                Assert.IsTrue(sim2.Apply(kira2, Order.Cast(SimTest.AbilityIndex<KiraE>(kira2), new Vector2(450f, 0f))));
                SimTest.StepSeconds(sim2, 0.75f);
                Assert.AreEqual(hpBefore2, victim2.Health, 1e-3f, "KiraE drifting bubble (LVL 2) must be blocked by a LVL 2 shield");
            }

            // 3. KiraD must NEVER leak/target an enemy hidden behind Fog of War!
            {
                var flags = new byte[16];
                var zones = new byte[16];
                var heights = new float[16];
                for (int i = 0; i < 16; i++) { flags[i] = MapNavGrid.NavWalkable; zones[i] = MapNavGrid.ZoneArena; }
                var nav = MapNavGrid.Create(4, 4, 2000f, -4000f, -4000f, 4, 4, 2000f, flags, zones, heights);
                var sim = new Simulation { Nav = nav };
                var kira = SpawnKira(sim, 0, Vector2.Zero);
                var farEnemy = SpawnEnemy(sim, 1, new Vector2(2600f, 0f));
                KiraD.Of(kira).ApplyContactStacks(sim, kira, farEnemy, 1, 7.0f);
                Assert.IsFalse(sim.IsVisibleTo(farEnemy, kira), "Sanity: distant enemy must be hidden in FoW");
                Assert.IsFalse(KiraD.Of(kira).HasValidDetonationAnchor(sim, kira),
                    "KiraD must not report a valid anchor for a contact-bombed enemy hidden in FoW");
            }

            // 4. KiraCombo implanted on Master must punish the actual distant attacker, NOT an idle nearby enemy!
            {
                var sim = new Simulation();
                var kira = SpawnKira(sim, 0, Vector2.Zero);
                var master = sim.SpawnMaster(kira, Loadouts.Kiritsugu);
                master.MasterState = MasterState.Active;
                master.Position = new Vector2(-140f, 0f);
                var idleNear = SpawnEnemy(sim, 1, new Vector2(-220f, 0f));
                var distantAttacker = SpawnEnemy(sim, 1, new Vector2(900f, 0f));
                int gIdx = SimTest.AbilityIndex<KiraCombo>(kira);

                SimTest.StepSeconds(sim, 0.50f);
                Assert.IsTrue(sim.Apply(kira, Order.CastOn(gIdx, master.Id, master.Position)));
                SimTest.StepSeconds(sim, 0.35f);
                Assert.AreEqual(KiraBtdStage.Implanted, KiraCombo.Of(kira).Stage);
                Assert.AreEqual(master.Id, KiraCombo.Of(kira).ImplantedHostId);

                // Distant attacker deals 80 damage to Master -> Bites the Dust triggers on distantAttacker, NOT idleNear!
                sim.ApplyMagicalDamage(distantAttacker, master, 80f);
                sim.Step();
                Assert.AreEqual(KiraBtdStage.Cinematic, KiraCombo.Of(kira).Stage);
                Assert.AreEqual(distantAttacker.Id, KiraCombo.Of(kira).TriggerAttackerId,
                    "Master BTD trigger must lock onto the actual attacker, not an idle nearby unit");
                SimTest.StepSeconds(sim, KiraCombo.Of(kira).CinematicDuration + 0.05f);
                Assert.IsNotNull(KiraFatedExplosionModifier.Of(distantAttacker));
                Assert.IsNull(KiraFatedExplosionModifier.Of(idleNear));
            }
        }

        [Test]
        public void BitesTheDust_CinematicStage_RoundTripsAndEmitsRewindTrails()
        {
            var sim = new Simulation();
            var kira = SpawnKira(sim, 0, Vector2.Zero);
            var enemy = SpawnEnemy(sim, 1, new Vector2(360f, 0f));
            int gIdx = SimTest.AbilityIndex<KiraCombo>(kira);
            var combo = KiraCombo.Of(kira);

            SimTest.StepSeconds(sim, 0.80f);
            Assert.IsTrue(sim.Apply(kira, Order.CastOn(gIdx, kira.Id, kira.Position)));
            SimTest.StepSeconds(sim, 0.40f);
            Assert.AreEqual(KiraBtdStage.Implanted, combo.Stage);

            // Move enemy across the arena so pre-rewind vs rewound positions differ significantly.
            Assert.IsTrue(sim.Apply(enemy, Order.Move(new Vector2(680f, 220f))));
            SimTest.StepSeconds(sim, 0.85f);
            Vector2 enemyPreTriggerPos = enemy.Position;

            bool sawCinematicStart = false;
            sim.ApplyMagicalDamage(enemy, kira, 260f);
            sim.Step();
            foreach (var ev in sim.Events)
            {
                if (ev.Kind == SimEventKind.AbilityCue && ev.UnitId == kira.Id && ev.SecondaryId == KiraCue.BtdCinematicStart)
                    sawCinematicStart = true;
            }
            Assert.IsTrue(sawCinematicStart, "Entering BTD Cinematic must emit KiraCue.BtdCinematicStart");
            Assert.AreEqual(KiraBtdStage.Cinematic, combo.Stage);
            Assert.IsTrue(kira.IsComboProtected, "Kira must be combo-protected during BTD Cinematic");
            Assert.Less(sim.GlobalTimeScale, 0.01f, "Global time must freeze during BTD Cinematic");

            // Regular stuns/damage mid-cinematic must NEVER break the synchronized cinema.
            SimTest.StepSeconds(sim, 1.50f);
            sim.ApplyModifier<StunModifier>(kira, enemy, 2.0f);
            sim.ApplyMagicalDamage(enemy, kira, 5000f);
            sim.Step();
            Assert.IsTrue(kira.IsAlive);
            Assert.AreEqual(KiraBtdStage.Cinematic, combo.Stage);

            // Full state snapshot round-trip mid-cinematic!
            byte[] snap;
            using (var ms = new System.IO.MemoryStream())
            {
                using (var w = new System.IO.BinaryWriter(ms)) sim.WriteState(w);
                snap = ms.ToArray();
            }
            var clone = new Simulation();
            using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(snap))) clone.ReadState(r);
            var cloneKira = clone.GetUnit(kira.Id);
            var cloneCombo = KiraCombo.Of(cloneKira);
            Assert.AreEqual(KiraBtdStage.Cinematic, cloneCombo.Stage);
            Assert.AreEqual(combo.TriggerAttackerId, cloneCombo.TriggerAttackerId);
            Assert.AreEqual(combo.CinematicElapsed, cloneCombo.CinematicElapsed, 1e-3f);
            Assert.IsNotNull(KiraBtdTimeStopModifier.Of(cloneKira));
            Assert.Less(clone.GlobalTimeScale, 0.01f);

            // ForceEndCombo mid-cinematic on clone (e.g. round reset) must cleanly remove time-stop & restore 1.0x time!
            cloneCombo.ForceEndCombo(clone, cloneKira);
            Assert.AreEqual(KiraBtdStage.None, cloneCombo.Stage);
            Assert.IsNull(KiraBtdTimeStopModifier.Of(cloneKira));
            Assert.AreEqual(1f, clone.GlobalTimeScale, 1e-3f);

            // Finish cinematic on authoritative server sim -> verify world rewind + RewindTrail cues carrying pre-rewind position!
            bool sawEnemyTrail = false;
            Vector2 trailOldPos = default;
            int steps = TestTime.Ticks(combo.CinematicDuration - combo.CinematicElapsed + 0.12f);
            for (int i = 0; i < steps; i++)
            {
                sim.Step();
                foreach (var ev in sim.Events)
                {
                    if (ev.Kind == SimEventKind.AbilityCue
                        && ev.UnitId == kira.Id
                        && KiraCue.TryUnpackRewindTrail(ev.SecondaryId, out int uid)
                        && uid == enemy.Id)
                    {
                        sawEnemyTrail = true;
                        trailOldPos = ev.Position;
                    }
                }
            }
            Assert.AreEqual(KiraBtdStage.FateLoop, combo.Stage);
            Assert.AreEqual(1f, sim.GlobalTimeScale, 1e-3f);
            Assert.IsTrue(sawEnemyTrail, "Finishing BTD Cinematic must emit packed BtdRewindTrail cue for rewound units");
            Assert.Less(Vector2.Distance(enemyPreTriggerPos, trailOldPos), 25f, "RewindTrail cue must carry the unit's erased pre-rewind position");
        }

        [Test]
        public void Kira_IsSandboxOnly_NotInPlayableHeroes()
        {
            Assert.IsTrue(Loadouts.IsSandboxOnly(Loadouts.Kira), "Kira must be gated as sandbox-only.");
            bool inPlayable = false;
            for (int i = 0; i < Loadouts.PlayableHeroes.Count; i++)
                if (Loadouts.PlayableHeroes[i] == Loadouts.Kira) { inPlayable = true; break; }
            Assert.IsFalse(inPlayable, "Kira must not appear in Loadouts.PlayableHeroes.");
            bool inSandbox = false;
            for (int i = 0; i < Loadouts.SandboxHeroes.Count; i++)
                if (Loadouts.SandboxHeroes[i] == Loadouts.Kira) { inSandbox = true; break; }
            Assert.IsTrue(inSandbox, "Kira must remain selectable in Loadouts.SandboxHeroes.");
            Assert.AreEqual(ItemId.KiraRelic, ItemCatalog.RelicForHero(Loadouts.Kira));
        }
    }
}
