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
            SimTest.StepSeconds(sim, KiraCombo.Of(kira).CastTime + 0.08f);
            Assert.AreEqual(KiraBtdStage.Implanted, KiraCombo.Of(kira).Stage);
            var mirrorImplanted = SimTest.RoundTrip(sim);
            Assert.AreEqual(KiraBtdStage.Implanted, KiraCombo.Of(mirrorImplanted.GetUnit(kira.Id)).Stage);

            // Non-lethal damage (>= 5% host Max HP) records enemyA without triggering; lethal damage from enemyB triggers Cinematic -> FateLoop on both!
            sim.ApplyMagicalDamage(enemyA, ally, 260f);
            sim.Step();
            Assert.AreEqual(KiraBtdStage.Implanted, KiraCombo.Of(kira).Stage, "Non-lethal damage must NOT trigger Bites the Dust");
            sim.ApplyDamage(enemyB, ally, 9999f);
            sim.Step();
            Assert.AreEqual(KiraBtdStage.Cinematic, KiraCombo.Of(kira).Stage);
            Assert.Less(sim.GlobalTimeScale, 0.01f, "BTD cinematic must globally freeze combat time");
            Assert.IsTrue(kira.IsComboProtected, "Kira must be combo-protected during the BTD cinematic");
            var mirrorCinematic = SimTest.RoundTrip(sim);
            Assert.AreEqual(KiraBtdStage.Cinematic, KiraCombo.Of(mirrorCinematic.GetUnit(kira.Id)).Stage);
            Assert.AreEqual(enemyB.Id, KiraCombo.Of(mirrorCinematic.GetUnit(kira.Id)).TriggerAttackerId);

            SimTest.StepSeconds(sim, KiraCombo.Of(kira).CinematicDuration + 0.05f);
            Assert.AreEqual(KiraBtdStage.FateLoop, KiraCombo.Of(kira).Stage);
            Assert.IsTrue(KiraCombo.Of(kira).LocksStand, "Killer Queen Stand must stay locked throughout FateLoop until detonation");
            Assert.AreEqual(1f, sim.GlobalTimeScale, 1e-3f, "Global time must resume cleanly after BTD cinematic");
            Assert.IsNotNull(KiraFatedExplosionModifier.Of(enemyA), "Earlier host damager must be doomed");
            Assert.IsNotNull(KiraFatedExplosionModifier.Of(enemyB), "Host killer must be doomed");
            var mirrorFateLoop = SimTest.RoundTrip(sim);
            Assert.AreEqual(KiraBtdStage.FateLoop, KiraCombo.Of(mirrorFateLoop.GetUnit(kira.Id)).Stage);
            Assert.IsNotNull(KiraFatedExplosionModifier.Of(mirrorFateLoop.GetUnit(enemyA.Id)));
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
            // Coins must lie on the ground for at least 4.0 s before they can knock back enemies.
            SimTest.StepSeconds(sim, KiraD.DefaultCoinKnockbackDelay + 0.55f);
            Assert.AreEqual(2, KiraD.Of(kira).Mines.Count, "Both coins must be armed on the map");

            float hpBefore = enemy.Health;
            // Vector-detonate 1st coin at (300, 0) aimed at 0 rad (+X) straight toward the 2nd coin at (540, 0).
            Assert.IsTrue(sim.Apply(kira, Order.CastVector(dIdx, new Vector2(300f, 0f), 0f)));
            SimTest.StepSeconds(sim, 0.55f);

            // STRICT INVARIANT: Coin 2 must NEVER auto-detonate when enemy lands/flies over it — 100% manual D!
            Assert.AreEqual(1, KiraD.Of(kira).Mines.Count, "Coin 2 must NOT auto-detonate when enemy hits/flies over it");
            Assert.Greater(enemy.Position.X, 450f, "Vector detonation must push enemy along the aimed +X vector");

            // Now manually detonate Coin 2 via D within the manual chain window -> deals amplified (+15%) chain bonus damage!
            Assert.IsTrue(sim.Apply(kira, Order.CastVector(dIdx, new Vector2(540f, 0f), 0f)));
            SimTest.StepSeconds(sim, 0.55f);

            // Compare against a single-coin detonation without a 2nd mine to verify manual chain bonus damage.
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
            Assert.AreEqual(0, KiraD.Of(kira).Mines.Count, "Manual D must detonate the 2nd coin");
            Assert.Greater(enemy.Position.X, 750f, "2nd manual vector detonation must launch enemy further along +X");
            Assert.Greater(chainDamage, singleDamage * 2.05f, "2nd manual chain link must deal amplified (+15%) chain bonus damage");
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
            Assert.Greater(winRem, 2.5f);
            Assert.LessOrEqual(winRem, 3.05f);
            Assert.IsTrue(kiraT.HasTargetMark(kira, victim.Id, out float markRem));
            Assert.Greater(markRem, 2.5f);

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
            Assert.AreEqual(2, kiraD.Mines.Count, "Bubble mine must NOT auto-detonate when victim flies over it");
            // Manually press D on the bubble mine to finish the combo by hand!
            Assert.IsTrue(sim.Apply(kira, Order.CastVector(dIdx, bubblePos, MathF.PI * 0.5f)));
            StepAndCollect(0.25f);
            Assert.AreEqual(1, kiraD.Mines.Count, "Manual D must detonate the bubble mine");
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

            // Wait past WindowDuration (3.0 s) without EVER pressing D or T!
            SimTest.StepSeconds(simNoClick, 2.4f);
            Assert.IsTrue(tIdle.IsExecutionActive, "Execution charges must remain active within the 3.0 s window");
            SimTest.StepSeconds(simNoClick, 0.8f);
            Assert.IsFalse(tIdle.IsExecutionActive, "Unused charges must expire cleanly after 3.0 s window_duration");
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

            // ZERO cooldown between manual detonations + continuous escalating mid-air juggling!
            var simJuggle = new Simulation();
            var kiraJ = SpawnKira(simJuggle, 0, Vector2.Zero);
            var victimJ = SpawnEnemy(simJuggle, 1, new Vector2(200f, 0f));
            victimJ.MaxHealth = 4000f;
            victimJ.Health = 4000f;
            int dJ = SimTest.AbilityIndex<KiraD>(kiraJ);
            int tJ = SimTest.AbilityIndex<KiraT>(kiraJ);
            var kiraTJ = KiraT.Of(kiraJ);
            Assert.IsTrue(simJuggle.Apply(kiraJ, Order.Cast(tJ, victimJ.Position)));
            for (int i = 0; i < TestTime.Ticks(0.65f); i++)
            {
                simJuggle.Step();
                if (kiraTJ.IsExecutionActive) break;
            }
            SimTest.StepSeconds(simJuggle, kiraTJ.InitialArmDelay + 0.02f);
            Assert.IsTrue(kiraTJ.IsNextBlastArmed);

            // Rapidly chain Blast 1 -> Blast 2 -> Blast 3 with zero cooldown between blasts!
            Assert.IsTrue(simJuggle.Apply(kiraJ, Order.Cast(dJ, victimJ.Position + new Vector2(250f, 0f))));
            SimTest.StepSeconds(simJuggle, kiraTJ.ThumbClickWindup + 0.02f);
            Assert.AreEqual(1, kiraTJ.BlastsDone);
            Assert.IsTrue(kiraTJ.IsNextBlastArmed, "Blast 2 must be armed immediately with zero cooldown after Blast 1");

            // Let Blast 1 climb into mid-air, then immediately detonate Blast 2 -> must NOT snap to ground and must climb higher!
            SimTest.StepSeconds(simJuggle, 0.14f);
            float hBeforeB2 = simJuggle.UnitHeight(victimJ);
            Assert.Greater(hBeforeB2, 90f, "Victim should be airborne during Blast 1");
            Assert.IsTrue(simJuggle.Apply(kiraJ, Order.Cast(dJ, victimJ.Position + new Vector2(250f, 0f))));
            SimTest.StepSeconds(simJuggle, kiraTJ.ThumbClickWindup + 0.02f);
            Assert.AreEqual(2, kiraTJ.BlastsDone);
            Assert.IsTrue(kiraTJ.IsNextBlastArmed, "Blast 3 must be armed immediately with zero cooldown after Blast 2");
            Assert.IsNotNull(victimJ.Knockback);
            Assert.Greater(victimJ.Knockback.StartHeight, 80f, "Mid-air Blast 2 must preserve continuous StartHeight");
            Assert.Greater(simJuggle.UnitHeight(victimJ), 100f, "Mid-air Blast 2 must NOT snap victim back to ground");

            // Snapshot round-trip must preserve StartHeight accurately.
            var juggleMirror = SimTest.RoundTrip(simJuggle);
            var mirrorVictimJ = juggleMirror.GetUnit(victimJ.Id);
            Assert.IsNotNull(mirrorVictimJ.Knockback);
            Assert.AreEqual(victimJ.Knockback.StartHeight, mirrorVictimJ.Knockback.StartHeight, 1e-2f);

            float peakB2 = 0f;
            for (int i = 0; i < TestTime.Ticks(0.18f); i++)
            {
                simJuggle.Step();
                peakB2 = MathF.Max(peakB2, simJuggle.UnitHeight(victimJ));
            }
            Assert.Greater(peakB2, 230f, "Mid-air Blast 2 juggle must launch significantly higher than a ground Blast 1");

            Assert.IsTrue(simJuggle.Apply(kiraJ, Order.Cast(dJ, victimJ.Position + new Vector2(250f, 0f))));
            SimTest.StepSeconds(simJuggle, kiraTJ.ThumbClickWindup + 0.02f);
            Assert.IsFalse(kiraTJ.IsExecutionActive, "Execution must complete after Blast 3");
            Assert.IsNotNull(victimJ.Knockback, "Blast 3 must keep victim airborne in knockback");
            float peakB3 = 0f;
            for (int i = 0; i < TestTime.Ticks(0.35f); i++)
            {
                simJuggle.Step();
                peakB3 = MathF.Max(peakB3, simJuggle.UnitHeight(victimJ));
            }
            Assert.Greater(peakB3, peakB2 + 60f, "Mid-air Blast 3 juggle must rocket even higher than Blast 2");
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

                // Zero cooldown between manual detonations inside the tighter 3.0 s window.
                Assert.AreEqual(0f, kiraT.MinBlastInterval, 1e-4f, "KiraT must have zero cooldown between detonations");
                Assert.AreEqual(3.0f, kiraT.WindowDuration, 1e-4f, "KiraT detonation window must be 3.0 s");

                // Basic debuff dispel (e.g. W/E Master seals) clears KiraT First Bomb charges immediately!
                sim.Dispel(victim, strong: false, buffs: false, debuffs: true);
                Assert.IsFalse(kiraT.IsExecutionActive, "Basic dispel (W/E seals) must clear remaining KiraT First Bomb charges");
            }

            // Master W Seal (SealShortTeleport) and E Seal (SealRecoveryBurst) both dispel KiraT execution charges.
            {
                var simSeal = new Simulation();
                var kiraSeal = SpawnKira(simSeal, 0, Vector2.Zero);
                var victimSeal = SpawnEnemy(simSeal, 1, new Vector2(220f, 0f));
                var masterSeal = simSeal.SpawnMaster(victimSeal, Loadouts.Rin);

                int tSealIdx = SimTest.AbilityIndex<KiraT>(kiraSeal);
                int wSealIdx = SimTest.AbilityIndex<SealShortTeleport>(masterSeal);
                var kiraTSeal = KiraT.Of(kiraSeal);

                Assert.IsTrue(simSeal.Apply(kiraSeal, Order.Cast(tSealIdx, victimSeal.Position)));
                for (int i = 0; i < TestTime.Ticks(0.65f); i++)
                {
                    simSeal.Step();
                    if (kiraTSeal.IsExecutionActive) break;
                }
                Assert.IsTrue(kiraTSeal.IsExecutionActive);
                Assert.IsTrue(simSeal.Apply(masterSeal, Order.Cast(wSealIdx, victimSeal.Position + new Vector2(220f, 0f))));
                simSeal.Step();
                Assert.IsFalse(kiraTSeal.IsExecutionActive, "Master W Seal (basic debuff dispel) must clear KiraT execution charges");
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
        public void BitesTheDust_RewindsTeamfightToT0_DoomsAllHostDamagers_LocksStandUntilBlast_AndNoRefundOnMiss()
        {
            // 1. Pinned T0 rewind: non-lethal hits only record damagers; host death triggers Cinematic -> rewinds entire fight
            //    back to T0 (reviving slain teammates, restoring HP/positions/props/CDs), keeps Stand locked during FateLoop,
            //    and detonates every damager for MaxHP% pure damage + stun at the fated timestamp, then unlocks Stand!
            var sim = new Simulation();
            var kira = SpawnKira(sim, 0, Vector2.Zero);
            var allyHost = SpawnEnemy(sim, 0, new Vector2(-180f, 0f));
            var allySlain = SpawnEnemy(sim, 0, new Vector2(-280f, 120f));
            var enemyA = SpawnEnemy(sim, 1, new Vector2(480f, 0f));
            var enemyB = SpawnEnemy(sim, 1, new Vector2(540f, 160f));
            var enemyChip = SpawnEnemy(sim, 1, new Vector2(620f, -60f));
            var enemyInnocent = SpawnEnemy(sim, 1, new Vector2(720f, -180f));
            enemyA.MagicResistance = 0.50f;
            var prop = sim.SpawnRestingProp(MapPropKind.TrashBin, new Vector2(150f, 150f), 0f);

            int gIdx = SimTest.AbilityIndex<KiraCombo>(kira);
            int enemyQIdx = 0;
            var combo = KiraCombo.Of(kira);

            // Plant BTD on allyHost at T0 while everyone is alive and prop is intact.
            Assert.IsTrue(combo.SuppressesDefaultCastClip(kira), "BTD cast must suppress telegraph animation");
            Assert.IsTrue(combo.HidesCastBarFromEnemies, "BTD cast bar must stay hidden from enemies");
            Assert.IsTrue(sim.Apply(kira, Order.CastOn(gIdx, allyHost.Id, allyHost.Position)));
            SimTest.StepSeconds(sim, combo.CastTime + 0.08f);
            Assert.AreEqual(KiraBtdStage.Implanted, combo.Stage);
            Assert.IsTrue(combo.UsedThisRound, "G must consume its once-per-round usage immediately on implant");
            Assert.IsTrue(combo.LocksStand, "Killer Queen Stand must lock immediately on implant");
            Assert.Greater(combo.CooldownRemaining, combo.Cooldown - 5f, "Full cooldown must start immediately on implant");

            Vector2 enemyAT0Pos = enemyA.Position;
            float allyHostT0Hp = allyHost.Health;
            Assert.IsTrue(sim.IsMapPropAvailable(prop.Id));

            // Advance 5.0 s into the 10 s window: break prop, spend enemy cooldown, kill allySlain, have enemyA damage allyHost!
            SimTest.StepSeconds(sim, 2.0f);
            sim.BreakMapProp(prop.Id);
            Assert.IsFalse(sim.IsMapPropAvailable(prop.Id), "Prop broken in erased timeline");
            enemyA.Abilities[enemyQIdx].CooldownRemaining = 9.0f;
            enemyA.SnapPosition(new Vector2(260f, 140f), sim.Tick);
            sim.ApplyDamage(enemyA, allySlain, 9999f);
            Assert.IsFalse(allySlain.IsAlive, "Teammate slain during erased timeline");

            sim.ApplyDamage(enemyA, allyHost, 320f);
            sim.ApplyDamage(enemyChip, allyHost, 15f);
            sim.Step();
            Assert.AreEqual(KiraBtdStage.Implanted, combo.Stage, "Non-lethal damage must NOT trigger Bites the Dust");

            SimTest.StepSeconds(sim, 3.0f);
            long tickBeforeTrigger = sim.Tick;
            // Enemy B delivers lethal blow to allyHost -> triggers BTD Cinematic with BOTH enemyA and enemyB recorded!
            sim.ApplyDamage(enemyB, allyHost, 9999f);
            sim.Step();

            Assert.IsTrue(allyHost.IsAlive, "Host death must be prevented when BTD triggers");
            Assert.AreEqual(KiraBtdStage.Cinematic, combo.Stage, "Host death must enter 3D cinematic time-stop stage");
            Assert.AreEqual(enemyB.Id, combo.TriggerAttackerId, "Cinematic victim must be the killer");
            Assert.Less(sim.GlobalTimeScale, 0.01f, "BTD cinematic must freeze world time");
            Assert.IsTrue(kira.IsComboProtected && kira.IsComboAnchored, "Kira must be combo-protected and anchored during BTD cinematic");

            // Step through the full cinematic -> executes pinned T0 world rewind!
            SimTest.StepSeconds(sim, combo.CinematicDuration + 0.05f);

            Assert.Greater(sim.Tick, tickBeforeTrigger, "Simulation.Tick must stay strictly monotonic across World Rewind");
            Assert.AreEqual(1f, sim.GlobalTimeScale, 1e-3f, "Global time must restore to 1.0x after cinematic finishes");
            Assert.IsNull(KiraBtdTimeStopModifier.Of(kira), "BTD time-stop modifier must be cleared after cinematic");
            Assert.AreEqual(KiraBtdStage.FateLoop, combo.Stage, "KiraCombo must enter FateLoop after pinned T0 rewind");
            Assert.IsTrue(combo.LocksStand, "Killer Queen Stand must stay locked throughout FateLoop until detonation");
            Assert.IsFalse(combo.IsReadyFor(kira), "G must not be recastable during FateLoop");

            // Rewind restored full T0 combat state including slain teammate!
            Assert.IsTrue(allySlain.IsAlive, "Teammate slain after T0 must be revived by T0 world rewind");
            Assert.AreEqual(allyHostT0Hp, allyHost.Health, 1e-2f, "Host HP must rewind to T0");
            Assert.Less(Vector2.Distance(enemyAT0Pos, enemyA.Position), 5f, "Enemy position must rewind to T0");
            Assert.AreEqual(0f, enemyA.Abilities[enemyQIdx].CooldownRemaining, 1e-3f, "Enemy cooldown spent after T0 must rewind");
            Assert.IsTrue(sim.IsMapPropAvailable(prop.Id), "Broken map prop must be restored by T0 rewind");

            var fatedA = KiraFatedExplosionModifier.Of(enemyA);
            var fatedB = KiraFatedExplosionModifier.Of(enemyB);
            Assert.IsNotNull(fatedA, "Assister dealing >= 5% host Max HP must carry KiraFatedExplosionModifier");
            Assert.IsNotNull(fatedB, "Killer must carry KiraFatedExplosionModifier");
            Assert.IsNull(KiraFatedExplosionModifier.Of(enemyChip), "Stray chip damage (< 5% host Max HP) must NOT be doomed");
            Assert.IsNull(KiraFatedExplosionModifier.Of(enemyInnocent), "Enemy who never damaged host must NOT be doomed");
            Assert.GreaterOrEqual(fatedA.TotalLoopDuration, combo.MinFateLoopDuration - 0.05f);
            Assert.LessOrEqual(fatedA.TotalLoopDuration, combo.ImplantDuration + 0.05f);

            float enemyAHpBeforeBlast = enemyA.Health;
            float enemyBHpBeforeBlast = enemyB.Health;
            float expectedPureA = enemyA.MaxHealth * (combo.FatedAssistMaxHpPercent / 100f);
            float expectedPureB = enemyB.MaxHealth * (combo.FatedBlastMaxHpPercent / 100f);

            // Step through the FateLoop until the fated timestamp arrives -> killer takes full blast, assister takes reduced blast, and Stand unlocks!
            SimTest.StepSeconds(sim, fatedA.TotalLoopDuration + 0.15f);
            Assert.IsNull(KiraFatedExplosionModifier.Of(enemyA));
            Assert.IsNull(KiraFatedExplosionModifier.Of(enemyB));
            Assert.AreEqual(KiraBtdStage.None, combo.Stage, "BTD must return to None after detonation");
            Assert.IsFalse(combo.LocksStand, "Killer Queen Stand must unlock immediately after fated detonation");
            Assert.AreEqual(expectedPureA, enemyAHpBeforeBlast - enemyA.Health, 2.0f, "Fated assist blast must deal reduced pure MaxHP% ignoring magic resistance");
            Assert.AreEqual(expectedPureB, enemyBHpBeforeBlast - enemyB.Health, 2.0f, "Host killer must take full pure MaxHP% blast");
            Assert.IsTrue(enemyA.IsStunned && enemyB.IsStunned, "Fated blast must stun doomed enemies");

            // 2. Untriggered 10 s expiry: ZERO cooldown refund (full 500 s CD & UsedThisRound stay spent), Stand unlocks cleanly!
            {
                var simMiss = new Simulation();
                var k2 = SpawnKira(simMiss, 0, Vector2.Zero);
                var a2 = SpawnEnemy(simMiss, 0, new Vector2(-180f, 0f));
                var e2 = SpawnEnemy(simMiss, 1, new Vector2(360f, 0f));
                var c2 = KiraCombo.Of(k2);
                Assert.IsTrue(simMiss.Apply(k2, Order.CastOn(gIdx, a2.Id, a2.Position)));
                SimTest.StepSeconds(simMiss, c2.CastTime + 0.08f);
                Assert.AreEqual(KiraBtdStage.Implanted, c2.Stage);
                Assert.IsTrue(c2.LocksStand);

                // Non-lethal poke only — host survives the entire window.
                simMiss.ApplyDamage(e2, a2, 150f);
                SimTest.StepSeconds(simMiss, c2.ImplantDuration + 0.15f);
                Assert.AreEqual(KiraBtdStage.None, c2.Stage);
                Assert.IsFalse(c2.LocksStand, "Stand must unlock once untriggered implant window expires");
                Assert.IsTrue(c2.UsedThisRound, "Once-per-round usage must NOT be refunded on miss");
                Assert.Greater(c2.CooldownRemaining, c2.Cooldown - c2.ImplantDuration - 5f, "Full cooldown must NOT be refunded when host survives");
            }

            // 3. Killing Kira during FateLoop cancels all fated explosions, and zero talents alter KiraCombo!
            {
                var simDeath = new Simulation();
                var k3 = SpawnKira(simDeath, 0, Vector2.Zero);
                var kTalented = SpawnKira(simDeath, 0, new Vector2(-500f, 0f));
                kTalented.TalentMask = TalentCatalog.ValidMask;
                var cBase = KiraCombo.Of(k3);
                var cTal = KiraCombo.Of(kTalented);
                Assert.AreEqual(cBase.EffectiveCooldown(k3), cTal.EffectiveCooldown(kTalented), 1e-4f);
                Assert.AreEqual(cBase.CastTimeFor(k3), cTal.CastTimeFor(kTalented), 1e-4f);
                Assert.AreEqual(cBase.FatedBlastMaxHpPercent, cTal.FatedBlastMaxHpPercent, 1e-4f);
                Assert.AreEqual(cBase.FatedBlastStunDuration, cTal.FatedBlastStunDuration, 1e-4f);

                var e3 = SpawnEnemy(simDeath, 1, new Vector2(360f, 0f));
                Assert.IsTrue(simDeath.Apply(k3, Order.CastOn(gIdx, kTalented.Id, kTalented.Position)));
                SimTest.StepSeconds(simDeath, cBase.CastTime + 0.15f);
                simDeath.ApplyDamage(e3, kTalented, 9999f);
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
                SimTest.StepSeconds(simDeath, cBase.ImplantDuration + 0.2f);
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
                var kiraRWhiff = KiraR.Of(kiraWhiff);
                int rIdx = SimTest.AbilityIndex<KiraR>(kiraWhiff);
                Assert.IsTrue(simWhiff.Apply(kiraWhiff, Order.Cast(rIdx, new Vector2(600f, 0f))));
                float maxStandX = 0f;
                for (int i = 0; i < TestTime.Ticks(0.45f); i++)
                {
                    simWhiff.Step();
                    var standWhiff = KiraStandController.Of(kiraWhiff).GetActiveStand(simWhiff);
                    if (standWhiff != null && standWhiff.Position.X > maxStandX)
                        maxStandX = standWhiff.Position.X;
                }
                Assert.IsFalse(kiraRWhiff.IsBarraging, "Whiffed R must end right after Killer Queen's short rush instead of punching empty air");
                Assert.Greater(maxStandX, kiraRWhiff.EffectiveRushDistance(kiraWhiff) + 30f, "KiraR rush must travel its full EffectiveRushDistance beyond Stand leash_range");

                // Long-range R rush grabs near max reach beyond leash_range without yanking the victim backward or aborting the barrage.
                {
                    var simFar = new Simulation();
                    var kiraFar = SpawnKira(simFar, 0, Vector2.Zero);
                    var kiraRFar = KiraR.Of(kiraFar);
                    float farX = kiraRFar.EffectiveRushDistance(kiraFar) + 100f;
                    var victimFar = simFar.Spawn(1, new Vector2(farX, 0f), 2500f, 330f, Loadouts.MetalBat);
                    int rFarIdx = SimTest.AbilityIndex<KiraR>(kiraFar);
                    Assert.IsTrue(simFar.Apply(kiraFar, Order.Cast(rFarIdx, victimFar.Position)));
                    bool grabbedFar = false;
                    for (int i = 0; i < TestTime.Ticks(0.60f); i++)
                    {
                        simFar.Step();
                        if (KiraRushHoldModifier.Of(victimFar, kiraFar) != null)
                        {
                            grabbedFar = true;
                            Assert.GreaterOrEqual(kiraRFar.VictimPos.X, farX - 2f, "Long-range KiraR grab must not yank victim backward to Stand leash_range");
                            break;
                        }
                    }
                    Assert.IsTrue(grabbedFar, "KiraR must reach and grab an enemy at full EffectiveRushDistance without being clipped by Stand leash_range");
                    SimTest.StepSeconds(simFar, 1.45f);
                    Assert.IsFalse(kiraRFar.IsBarraging, "Long-range KiraR barrage must complete cleanly");
                    Assert.AreEqual(kiraRFar.AppliedContactStacks, KiraContactBombModifier.Of(victimFar)?.Stacks, "Long-range KiraR must finish and apply contact stacks");
                }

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
                Assert.AreEqual(KiraR.Of(kira).AppliedContactStacks, KiraContactBombModifier.Of(victim)?.Stacks, "KiraR finisher must plant AppliedContactStacks Contact Bomb stacks");
                Assert.AreEqual(1, KiraD.Of(kira).Mines.Count, "KiraR palm launch must NOT auto-detonate the pre-laid coin mine");
                // Manually detonate the coin via D after R knocks the victim onto it!
                int dIdxGrab = SimTest.AbilityIndex<KiraD>(kira);
                float hpBeforeManualCoin = victim.Health;
                Assert.IsTrue(simGrab.Apply(kira, Order.CastVector(dIdxGrab, new Vector2(520f, 0f), 0f)));
                SimTest.StepSeconds(simGrab, 0.25f);
                Assert.AreEqual(0, KiraD.Of(kira).Mines.Count, "Manual D must detonate the coin mine");
                Assert.Less(victim.Health, hpBeforeManualCoin - 60f, "Manual coin detonation after R launch must hit victim");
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
                SimTest.StepSeconds(simSelf, KiraCombo.Of(kira).CastTime + 0.08f);
                Assert.AreEqual(KiraBtdStage.Implanted, KiraCombo.Of(kira).Stage);
                Assert.AreEqual(kira.Id, KiraCombo.Of(kira).ImplantedHostId, "Self-aimed G at 100% HP must implant on Kira himself");
                Assert.IsNull(KiraBitesTheDustHostModifier.Of(master));

                // Enemy deals lethal 9999 damage -> Bites the Dust prevents Kira's death, plays cinematic, rewinds to T0, keeps Stand locked during FateLoop, and dooms enemy!
                simSelf.ApplyMagicalDamage(enemy, kira, 9999f);
                simSelf.Step();
                Assert.IsTrue(kira.IsAlive, "Self-implanted Bites the Dust must save Kira from lethal enemy damage");
                Assert.AreEqual(KiraBtdStage.Cinematic, KiraCombo.Of(kira).Stage);
                SimTest.StepSeconds(simSelf, KiraCombo.Of(kira).CinematicDuration + 0.05f);
                Assert.IsTrue(kira.IsAlive, "Kira must stay alive after cinematic world rewind");
                Assert.AreEqual(KiraBtdStage.FateLoop, KiraCombo.Of(kira).Stage);
                Assert.IsTrue(KiraCombo.Of(kira).LocksStand, "Killer Queen Stand must stay locked during FateLoop until detonation");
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

            // 2. KiraE drifting bubble collision uses LVL 1 (hits unshielded target, blocked by LVL 1 shield).
            {
                var sim = new Simulation();
                var kira = SpawnKira(sim, 0, Vector2.Zero);
                var victim = SpawnEnemy(sim, 1, new Vector2(260f, 0f));
                float hpBefore = victim.Health;
                Assert.IsTrue(sim.Apply(kira, Order.Cast(SimTest.AbilityIndex<KiraE>(kira), new Vector2(450f, 0f))));
                SimTest.StepSeconds(sim, 0.75f);
                Assert.Less(victim.Health, hpBefore, "KiraE drifting bubble (LVL 1) must damage an unshielded enemy");

                var sim2 = new Simulation();
                var kira2 = SpawnKira(sim2, 0, Vector2.Zero);
                var victim2 = SpawnEnemy(sim2, 1, new Vector2(260f, 0f));
                Simulation.Face(victim2, new Vector2(-1f, 0f), instant: true);
                sim2.ApplyDefense(victim2, victim2, level: 1, duration: 2.5f, angle: 360f, ParryKind.None);
                float hpBefore2 = victim2.Health;
                Assert.IsTrue(sim2.Apply(kira2, Order.Cast(SimTest.AbilityIndex<KiraE>(kira2), new Vector2(450f, 0f))));
                SimTest.StepSeconds(sim2, 0.75f);
                Assert.AreEqual(hpBefore2, victim2.Health, 1e-3f, "KiraE drifting bubble (LVL 1) must be blocked by a LVL 1 shield");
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

            // 4. KiraCombo rejects Masters (allied heroes only) and punishes the actual distant killer, NOT an idle nearby enemy!
            {
                var sim = new Simulation();
                var kira = SpawnKira(sim, 0, Vector2.Zero);
                var master = sim.SpawnMaster(kira, Loadouts.Kiritsugu);
                master.MasterState = MasterState.Active;
                master.Position = new Vector2(-140f, 0f);
                var allyHero = SpawnEnemy(sim, 0, new Vector2(-140f, 120f));
                var idleNear = SpawnEnemy(sim, 1, new Vector2(-220f, 120f));
                var distantAttacker = SpawnEnemy(sim, 1, new Vector2(900f, 0f));
                int gIdx = SimTest.AbilityIndex<KiraCombo>(kira);

                SimTest.StepSeconds(sim, 0.50f);
                Assert.IsFalse(KiraCombo.Of(kira).CanTarget(sim, kira, CastTarget.On(master)),
                    "KiraCombo must reject allied Masters as direct host targets (heroes only)");

                Assert.IsTrue(sim.Apply(kira, Order.CastOn(gIdx, allyHero.Id, allyHero.Position)));
                SimTest.StepSeconds(sim, KiraCombo.Of(kira).CastTime + 0.08f);
                Assert.AreEqual(KiraBtdStage.Implanted, KiraCombo.Of(kira).Stage);
                Assert.AreEqual(allyHero.Id, KiraCombo.Of(kira).ImplantedHostId);
                Assert.IsNull(KiraBitesTheDustHostModifier.Of(master), "Master must never receive Bites the Dust");

                // Distant attacker downs allyHost -> Bites the Dust triggers on distantAttacker, NOT idleNear!
                sim.ApplyDamage(distantAttacker, allyHero, 9999f);
                sim.Step();
                Assert.AreEqual(KiraBtdStage.Cinematic, KiraCombo.Of(kira).Stage);
                Assert.AreEqual(distantAttacker.Id, KiraCombo.Of(kira).TriggerAttackerId,
                    "BTD trigger must lock onto the actual attacker, not an idle nearby unit");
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
            SimTest.StepSeconds(sim, combo.CastTime + 0.08f);
            Assert.AreEqual(KiraBtdStage.Implanted, combo.Stage);

            // Move enemy across the arena so pre-rewind vs rewound positions differ significantly.
            Assert.IsTrue(sim.Apply(enemy, Order.Move(new Vector2(680f, 220f))));
            SimTest.StepSeconds(sim, 0.85f);
            Vector2 enemyPreTriggerPos = enemy.Position;

            bool sawCinematicStart = false;
            sim.ApplyDamage(enemy, kira, 9999f);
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
        public void Kira_IsPlayableHero_AndNotSandboxOnly()
        {
            Assert.IsFalse(Loadouts.IsSandboxOnly(Loadouts.Kira), "Kira must be playable in regular matches.");
            bool inPlayable = false;
            for (int i = 0; i < Loadouts.PlayableHeroes.Count; i++)
                if (Loadouts.PlayableHeroes[i] == Loadouts.Kira) { inPlayable = true; break; }
            Assert.IsTrue(inPlayable, "Kira must appear in Loadouts.PlayableHeroes.");
            bool inSandbox = false;
            for (int i = 0; i < Loadouts.SandboxHeroes.Count; i++)
                if (Loadouts.SandboxHeroes[i] == Loadouts.Kira) { inSandbox = true; break; }
            Assert.IsTrue(inSandbox, "Kira must remain selectable in Loadouts.SandboxHeroes.");
            Assert.AreEqual(ItemId.KiraRelic, ItemCatalog.RelicForHero(Loadouts.Kira));
        }

        [Test]
        public void KiraQ_TargetedPropTouch_StopsAtCarWithoutOvershooting_AndEnemyStillTakesPriority()
        {
            var sim = new Simulation();
            var kira = SpawnKira(sim, 0, Vector2.Zero);
            var car = sim.SpawnRestingProp(MapPropKind.Car, new Vector2(210f, 0f), 0f);

            int qIdx = SimTest.AbilityIndex<KiraQ>(kira);
            var kiraD = KiraD.Of(kira);
            var standCtrl = KiraStandController.Of(kira);

            // Click Q directly on the car at x=210 -> Killer Queen stops at the car's near edge and arms it without flying to x=445!
            Assert.IsTrue(sim.Apply(kira, Order.Cast(qIdx, new Vector2(215f, 10f))));
            SimTest.StepSeconds(sim, 0.35f);

            var stand = standCtrl.GetActiveStand(sim);
            Assert.IsNotNull(stand);
            Assert.AreEqual(1, kiraD.Mines.Count, "Targeted Q click on car must arm the car");
            Assert.AreEqual(KiraMineKind.Prop, kiraD.Mines[0].Kind);
            Assert.AreEqual(car.Id, kiraD.Mines[0].PropId);
            Assert.Less(stand.Position.X, 190f, "Killer Queen must stop at the car's near edge instead of overshooting past x=210");

            // Enemy standing near a second car takes priority when player clicks on the enemy.
            var car2 = sim.SpawnRestingProp(MapPropKind.Car, new Vector2(0f, 220f), 0f);
            var enemy = SpawnEnemy(sim, 1, new Vector2(0f, 235f));
            SimTest.StepSeconds(sim, KiraQ.Of(kira).Cooldown + 0.5f);
            Assert.IsTrue(sim.Apply(kira, Order.Cast(qIdx, enemy.Position)));
            SimTest.StepSeconds(sim, 0.35f);

            Assert.IsNotNull(KiraContactBombModifier.Of(enemy), "Enemy hero near cursor must keep combat priority over nearby prop");
            bool armedCar2 = false;
            for (int i = 0; i < kiraD.Mines.Count; i++)
                if (kiraD.Mines[i].Kind == KiraMineKind.Prop && kiraD.Mines[i].PropId == car2.Id) armedCar2 = true;
            Assert.IsFalse(armedCar2, "Hitting the enemy must not also arm the adjacent prop");

            // Adjacent props within MinMineSpacing (<225 u): arming one prop must NOT block Q from arming the neighbor!
            var propA = sim.SpawnRestingProp(MapPropKind.VendingMachine, new Vector2(-180f, 0f), 0f);
            var propB = sim.SpawnRestingProp(MapPropKind.VendingMachine, new Vector2(-180f, 100f), 0f);
            SimTest.StepSeconds(sim, KiraQ.Of(kira).Cooldown + 0.5f);
            Assert.IsTrue(sim.Apply(kira, Order.Cast(qIdx, propA.Position)));
            SimTest.StepSeconds(sim, 0.35f);
            bool armedA = false;
            for (int i = 0; i < kiraD.Mines.Count; i++)
                if (kiraD.Mines[i].Kind == KiraMineKind.Prop && kiraD.Mines[i].PropId == propA.Id) armedA = true;
            Assert.IsTrue(armedA, "Q must arm the first adjacent prop");

            SimTest.StepSeconds(sim, KiraQ.Of(kira).Cooldown + 0.5f);
            Assert.IsTrue(sim.Apply(kira, Order.Cast(qIdx, propB.Position)));
            SimTest.StepSeconds(sim, 0.35f);
            bool armedB = false;
            for (int i = 0; i < kiraD.Mines.Count; i++)
                if (kiraD.Mines[i].Kind == KiraMineKind.Prop && kiraD.Mines[i].PropId == propB.Id) armedB = true;
            Assert.IsTrue(armedB, "Q must arm a neighboring prop standing within MinMineSpacing of an already-mined prop");
        }

        [Test]
        public void KiraD_AltSelfCast_BlastJumpsForwardFromBehindCoin_AndPullsDistantEnemyTowardKira()
        {
            var sim = new Simulation();
            var kira = SpawnKira(sim, 0, Vector2.Zero);
            Simulation.Face(kira, Vector2.UnitX, instant: true);

            int wIdx = SimTest.AbilityIndex<KiraW>(kira);
            int dIdx = SimTest.AbilityIndex<KiraD>(kira);
            var kiraD = KiraD.Of(kira);

            // Drop an unarmed coin slightly BEHIND Kira (-80, 0) next to a melee enemy while Kira faces +X;
            // Alt+D (Order.Cast at kira.Position) must Blast Jump Kira FORWARD with 0 damage to both Kira and meleeEnemy,
            // start BlastJumpCooldownRemaining (snapshot-safe), and block chaining a second Blast Jump on CD!
            var meleeEnemy = SpawnEnemy(sim, 1, new Vector2(-60f, 40f));
            float meleeHpBefore = meleeEnemy.Health;
            Assert.IsTrue(kiraD.TryAddMine(sim, kira, KiraMineKind.Coin, new Vector2(-80f, 0f), 16f, armDelay: 0.25f) >= 0);
            float hpBefore = kira.Health;
            Assert.IsTrue(sim.Apply(kira, Order.Cast(dIdx, kira.Position)));
            SimTest.StepSeconds(sim, 0.35f);

            Assert.AreEqual(hpBefore, kira.Health, 1e-3f, "Alt+D Blast Jump must deal zero self-damage");
            Assert.AreEqual(meleeHpBefore, meleeEnemy.Health, 1e-3f, "Unarmed coin Blast Jump must deal zero damage to adjacent enemies");
            Assert.Greater(kira.Position.X, 180f, "Alt+D Blast Jump must propel Kira forward along facing even if coin is behind him");
            Assert.Greater(kiraD.BlastJumpCooldownRemaining, 1.0f, "Blast Jump must start its internal cooldown");

            var mirrorJumpCd = SimTest.RoundTrip(sim);
            Assert.AreEqual(kiraD.BlastJumpCooldownRemaining, KiraD.Of(mirrorJumpCd.GetUnit(kira.Id)).BlastJumpCooldownRemaining, 1e-2f,
                "BlastJumpCooldownRemaining must survive snapshot round-trip");

            // While Blast Jump is on CD, another unarmed coin near Kira cannot trigger a second Blast Jump.
            Assert.IsTrue(kiraD.TryAddMine(sim, kira, KiraMineKind.Coin, kira.Position + new Vector2(-40f, 0f), 16f, armDelay: 0.25f) >= 0);
            Assert.IsFalse(sim.Apply(kira, Order.Cast(dIdx, kira.Position)),
                "Unarmed coin Blast Jump must be rejected while BlastJumpCooldownRemaining > 0");
            kiraD.ResetSnapshotState();
            kiraD.BlastJumpCooldownRemaining = 5.5f;

            // Distant armed mine (>280u away) with enemy on it: Alt+D STILL detonates and pulls enemy TOWARD Kira even while Blast Jump is on CD.
            var enemy = SpawnEnemy(sim, 1, new Vector2(kira.Position.X + 520f, 0f));
            Assert.IsTrue(sim.Apply(kira, Order.Cast(wIdx, enemy.Position)));
            SimTest.StepSeconds(sim, KiraD.DefaultCoinKnockbackDelay + 0.65f);
            Assert.Greater(kiraD.BlastJumpCooldownRemaining, 0.1f, "Blast Jump must still be on CD during distant pull check");
            float enemyStartX = enemy.Position.X;

            Assert.IsTrue(sim.Apply(kira, Order.Cast(dIdx, kira.Position)));
            SimTest.StepSeconds(sim, 0.50f);

            Assert.Less(enemy.Position.X, enemyStartX - 180f, "Alt+D on a distant mine (>280u) must pull the blasted enemy toward Kira");
        }

        [Test]
        public void KiraD_MinedPropLaunchedByMetalBat_TracksFlight_DetonatesOnEnemyImpact_OrManualD_AndStaysArmedOnMiss()
        {
            // A. Allied Metal Bat launches a Kira-mined Car into an enemy -> stays armed in flight (and snapshot-safe),
            //    auto-detonates on enemy impact, applies HeatMark, and breaks the Car without resurrecting it.
            {
                var sim = new Simulation();
                var kira = SpawnKira(sim, 0, Vector2.Zero);
                var bat = sim.Spawn(0, new Vector2(80f, 0f), 2500f, 330f, Loadouts.MetalBat);
                var enemy = sim.Spawn(1, new Vector2(700f, 0f), 2500f, 330f, Loadouts.Vespa);
                var car = sim.SpawnRestingProp(MapPropKind.Car, new Vector2(180f, 0f), 0f);

                var kiraD = KiraD.Of(kira);
                Assert.GreaterOrEqual(kiraD.TryAddMine(sim, kira, KiraMineKind.Prop, car.Position, 22f, propId: car.Id), 0);

                var proj = MetalBatD.Of(bat).LaunchPropById(sim, bat, car.Id, Vector2.UnitX);
                Assert.IsNotNull(proj, "Metal Bat must launch the mined Car");

                // Mid-flight check + snapshot round-trip with TempIdBase (>= 1000) prop mine.
                SimTest.StepSeconds(sim, 0.12f);
                Assert.AreEqual(1, kiraD.Mines.Count, "Mined Car must stay armed while flying");
                Assert.Greater(kiraD.Mines[0].Position.X, 260f, "Mine position must track the flying Car");
                var mirror = SimTest.RoundTrip(sim);
                Assert.AreEqual(1, KiraD.Of(mirror.GetUnit(kira.Id)).Mines.Count, "Snapshot must round-trip temp-ID flying prop mines");

                float hpBeforeHit = enemy.Health;
                float expectedBombDmg = sim.EstimateHitDamage(kira, enemy, kiraD.EffectivePropDamageMultiplier(kira) * kira.Intelligence, magical: true);
                bool sawPropDetonatedCue = false;
                uint lastEv = 0;
                for (int t = 0; t < TestTime.Ticks(0.60f); t++)
                {
                    sim.Step();
                    for (int e = 0; e < sim.Events.Count; e++)
                    {
                        var ev = sim.Events[e];
                        if (ev.Id <= lastEv) continue;
                        lastEv = ev.Id;
                        if (ev.UnitId == kira.Id && ev.Kind == SimEventKind.AbilityCue && KiraD.UnpackCue(ev.SecondaryId) == KiraCue.PropDetonated)
                            sawPropDetonatedCue = true;
                    }
                }

                Assert.IsTrue(sawPropDetonatedCue, "Launching a mined Car into an enemy must auto-detonate Kira's bomb");
                Assert.AreEqual(0, kiraD.Mines.Count, "Detonated prop mine must be consumed");
                Assert.IsFalse(sim.IsMapPropIntact(car.Id), "Detonated Car must break and stay broken after projectile finish");
                Assert.IsNotNull(KiraHeatMarkModifier.Of(enemy), "Kira prop explosion must apply HeatMark to the struck enemy");
                Assert.Greater(hpBeforeHit - enemy.Health, expectedBombDmg, "Enemy must take combined prop hit + Kira bomb blast damage");
            }

            // B. Launched mined Car that misses stays armed at its new resting position for later manual D detonation.
            {
                var sim = new Simulation();
                var kira = SpawnKira(sim, 0, Vector2.Zero);
                var bat = sim.Spawn(0, new Vector2(80f, 0f), 2500f, 330f, Loadouts.MetalBat);
                var car = sim.SpawnRestingProp(MapPropKind.Car, new Vector2(180f, 0f), 0f);

                var kiraD = KiraD.Of(kira);
                int dIdx = SimTest.AbilityIndex<KiraD>(kira);
                Assert.GreaterOrEqual(kiraD.TryAddMine(sim, kira, KiraMineKind.Prop, car.Position, 22f, propId: car.Id), 0);

                Assert.IsNotNull(MetalBatD.Of(bat).LaunchPropById(sim, bat, car.Id, Vector2.UnitX));
                SimTest.StepSeconds(sim, 1.35f);

                Assert.IsTrue(sim.IsMapPropIntact(car.Id), "Missed Car must land intact");
                Assert.AreEqual(1, kiraD.Mines.Count, "Missed Car must remain armed at its new location");
                Assert.Greater(car.Position.X, 1000f, "Car must have traveled to its landing spot");
                Assert.Less(Vector2.Distance(kiraD.Mines[0].Position, car.Position), 5f, "Mine position must match landed Car");

                // Move Kira within MaxDetonateRange and spawn an enemy next to the landed Car -> manual D detonates it!
                kira.SnapPosition(car.Position - new Vector2(400f, 0f), sim.Tick);
                var enemy = sim.Spawn(1, car.Position + new Vector2(60f, 0f), 2500f, 330f, Loadouts.Vespa);
                float hpBefore = enemy.Health;
                float expectedBombDmg = sim.EstimateHitDamage(kira, enemy, kiraD.EffectivePropDamageMultiplier(kira) * kira.Intelligence, magical: true);
                Assert.IsTrue(sim.Apply(kira, Order.Cast(dIdx, car.Position)));
                SimTest.StepSeconds(sim, 0.15f);

                Assert.AreEqual(0, kiraD.Mines.Count);
                Assert.IsFalse(sim.IsMapPropIntact(car.Id));
                Assert.GreaterOrEqual(hpBefore - enemy.Health, expectedBombDmg - 1f, "Manual D must detonate the landed Car at its new spot");
                Assert.IsNotNull(KiraHeatMarkModifier.Of(enemy));
            }

            // C. Manual D mid-flight detonates at the Car's live flight position and cancels the projectile before it hits a distant enemy.
            {
                var sim = new Simulation();
                var kira = SpawnKira(sim, 0, Vector2.Zero);
                var bat = sim.Spawn(0, new Vector2(80f, 0f), 2500f, 330f, Loadouts.MetalBat);
                var sideEnemy = sim.Spawn(1, new Vector2(450f, 170f), 2500f, 330f, Loadouts.Vespa);
                var farEnemy = sim.Spawn(1, new Vector2(1150f, 0f), 2500f, 330f, Loadouts.Vespa);
                var car = sim.SpawnRestingProp(MapPropKind.Car, new Vector2(180f, 0f), 0f);

                var kiraD = KiraD.Of(kira);
                int dIdx = SimTest.AbilityIndex<KiraD>(kira);
                Assert.GreaterOrEqual(kiraD.TryAddMine(sim, kira, KiraMineKind.Prop, car.Position, 22f, propId: car.Id), 0);
                Assert.IsNotNull(MetalBatD.Of(bat).LaunchPropById(sim, bat, car.Id, Vector2.UnitX));

                // Step until Car reaches x ~ 450, then Kira detonates mid-flight!
                for (int t = 0; t < TestTime.Ticks(0.40f); t++)
                {
                    sim.Step();
                    if (kiraD.Mines.Count == 1 && kiraD.Mines[0].Position.X >= 420f)
                        break;
                }
                Assert.AreEqual(1, kiraD.Mines.Count);
                float sideHpBefore = sideEnemy.Health;
                float farHpBefore = farEnemy.Health;
                float expectedSideDmg = sim.EstimateHitDamage(kira, sideEnemy, kiraD.EffectivePropDamageMultiplier(kira) * kira.Intelligence, magical: true);
                Assert.IsTrue(sim.Apply(kira, Order.Cast(dIdx, kiraD.Mines[0].Position)));
                SimTest.StepSeconds(sim, 0.60f);

                Assert.AreEqual(0, kiraD.Mines.Count);
                Assert.IsFalse(sim.IsMapPropIntact(car.Id), "Mid-flight D detonation must break the Car");
                Assert.AreEqual(0, sim.Projectiles.Count, "Mid-flight D detonation must stop the flying Car projectile");
                Assert.GreaterOrEqual(sideHpBefore - sideEnemy.Health, expectedSideDmg - 1f, "Mid-flight D detonation must blast enemies near the live flight spot");
                Assert.AreEqual(farHpBefore, farEnemy.Health, 1e-3f, "Cancelled Car projectile must not keep flying to hit distant enemies");
            }
        }

        [Test]
        public void KiraD_MinedPropCarriedAndThrownByHei_StaysArmedDuringSpin_DetonatesOnImpact_AndExitsCleanlyOnManualD()
        {
            // A. Allied Hei tethers a Kira-mined Car, spins it, and throws it into an enemy -> bomb survives Airborne spin
            //    and auto-detonates on enemy impact without resurrecting the Car.
            {
                var sim = new Simulation();
                var kira = SpawnKira(sim, 0, new Vector2(-120f, 0f));
                var hei = sim.Spawn(0, Vector2.Zero, 2400f, 340f, Loadouts.Hei);
                var enemy = sim.Spawn(1, new Vector2(680f, 0f), 2500f, 330f, Loadouts.Vespa);
                var car = sim.SpawnRestingProp(MapPropKind.Car, new Vector2(260f, 0f), 0f);

                var kiraD = KiraD.Of(kira);
                Assert.GreaterOrEqual(kiraD.TryAddMine(sim, kira, KiraMineKind.Prop, car.Position, 22f, propId: car.Id), 0);

                var heiQ = HeiQ.Of(hei);
                ((IRightClickToggleAbility)heiQ).ToggleRightClickMode(sim, hei);
                int heiQIdx = SimTest.AbilityIndex<HeiQ>(hei);
                int heiQ2Idx = SimTest.AbilityIndex<HeiQRecast>(hei);

                Assert.IsTrue(sim.Apply(hei, Order.Cast(heiQIdx, car.Position)));
                SimTest.StepSeconds(sim, 0.35f);
                Assert.IsTrue(heiQ.HasActivePropTether, "Hei Q1 must tether the mined Car");

                Assert.IsTrue(sim.Apply(hei, Order.Cast(heiQ2Idx, enemy.Position)));
                SimTest.StepSeconds(sim, 0.35f);
                Assert.IsTrue(HeiW.Of(hei).TowSpinActive, "Hei Q2 must carry and spin the mined Car");
                Assert.AreEqual(1, kiraD.Mines.Count, "Mined Car must remain armed while Hei carries and spins it");

                float enemyHpBeforeThrow = enemy.Health;
                float expectedBombDmg = sim.EstimateHitDamage(kira, enemy, kiraD.EffectivePropDamageMultiplier(kira) * kira.Intelligence, magical: true);
                SimTest.StepSeconds(sim, 1.20f);

                Assert.AreEqual(0, kiraD.Mines.Count, "Hei-thrown mined Car must detonate on hitting the enemy");
                Assert.IsFalse(sim.IsMapPropIntact(car.Id), "Detonated Car must break and stay broken");
                Assert.IsNotNull(KiraHeatMarkModifier.Of(enemy), "Kira's bomb must hit the enemy struck by Hei's throw");
                Assert.Greater(enemyHpBeforeThrow - enemy.Health, expectedBombDmg, "Enemy must take combined Hei throw + Kira bomb damage");
            }

            // B. Manual D while enemy Hei is spinning a mined Car -> blows up mid-spin, damages Hei, and cleanly ends Hei's spin.
            {
                var sim = new Simulation();
                var kira = SpawnKira(sim, 0, new Vector2(-240f, 0f));
                var enemyHei = sim.Spawn(1, Vector2.Zero, 2400f, 340f, Loadouts.Hei);
                var car = sim.SpawnRestingProp(MapPropKind.Car, new Vector2(220f, 0f), 0f);

                var kiraD = KiraD.Of(kira);
                int dIdx = SimTest.AbilityIndex<KiraD>(kira);
                Assert.GreaterOrEqual(kiraD.TryAddMine(sim, kira, KiraMineKind.Prop, car.Position, 22f, propId: car.Id), 0);

                var heiQ = HeiQ.Of(enemyHei);
                ((IRightClickToggleAbility)heiQ).ToggleRightClickMode(sim, enemyHei);
                int heiQIdx = SimTest.AbilityIndex<HeiQ>(enemyHei);
                int heiQ2Idx = SimTest.AbilityIndex<HeiQRecast>(enemyHei);

                Assert.IsTrue(sim.Apply(enemyHei, Order.Cast(heiQIdx, car.Position)));
                SimTest.StepSeconds(sim, 0.35f);
                Assert.IsTrue(heiQ.HasActivePropTether);

                Assert.IsTrue(sim.Apply(enemyHei, Order.Cast(heiQ2Idx, kira.Position)));
                SimTest.StepSeconds(sim, 0.35f);
                Assert.IsTrue(HeiW.Of(enemyHei).TowSpinActive);
                Assert.AreEqual(1, kiraD.Mines.Count);

                float heiHpBefore = enemyHei.Health;
                float expectedHeiDmg = sim.EstimateHitDamage(kira, enemyHei, kiraD.EffectivePropDamageMultiplier(kira) * kira.Intelligence, magical: true);
                Assert.IsTrue(sim.Apply(kira, Order.Cast(dIdx, kiraD.Mines[0].Position)));
                SimTest.StepSeconds(sim, 0.20f);

                Assert.AreEqual(0, kiraD.Mines.Count);
                Assert.IsFalse(sim.IsMapPropIntact(car.Id));
                Assert.GreaterOrEqual(heiHpBefore - enemyHei.Health, expectedHeiDmg - 1f, "Manual D must detonate the spinning Car right on enemy Hei");
                Assert.IsFalse(HeiW.Of(enemyHei).IsTowing, "Hei must cleanly release tow when his carried prop explodes");
                Assert.IsFalse(HeiW.Of(enemyHei).TowSpinActive, "Hei must cleanly exit spin state without deadlock");
            }
        }

        [Test]
        public void KiraD_ExplosionsRootDuringFlightWithoutStun_WhileRAndTKeepStuns()
        {
            // 1. Mine detonation & contact bomb detonation via D apply ZERO stun, root during knockback flight
            //    (blocking walking & stopping dashes without cancelling flight), and allow non-dash skills (shields).
            {
                var sim = new Simulation();
                var kira = SpawnKira(sim, 0, Vector2.Zero);
                var enemy = sim.Spawn(1, new Vector2(280f, 0f), 2500f, 330f, Loadouts.Hei);
                var kiraD = KiraD.Of(kira);
                int dIdx = SimTest.AbilityIndex<KiraD>(kira);
                int heiEIdx = SimTest.AbilityIndex<HeiE>(enemy);

                Assert.GreaterOrEqual(kiraD.TryAddMine(sim, kira, KiraMineKind.Coin, new Vector2(280f, 0f), 16f, armDelay: 0f), 0);
                SimTest.StepSeconds(sim, KiraD.DefaultCoinKnockbackDelay);
                Assert.IsTrue(sim.Apply(kira, Order.CastVector(dIdx, new Vector2(280f, 0f), 0f)));
                sim.Step();

                Assert.IsFalse(enemy.IsStunned, "Kira D mine explosion must NOT stun");
                Assert.IsNotNull(enemy.Knockback, "Kira D mine explosion must launch enemy");
                Assert.IsTrue(enemy.IsRooted, "Kira D explosion flight must root enemy (blocks walking & dashes)");

                // Walking is forbidden while airborne from the explosion.
                Assert.IsFalse(sim.Apply(enemy, Order.Move(new Vector2(-200f, 400f))), "Walk order must be rejected while flying from Kira D");
                Assert.IsNull(enemy.MoveTarget);

                // Attempting a dash (Hei E, which clears Knockback before StartDash) must be stopped without cancelling explosion flight!
                Assert.IsTrue(sim.Apply(enemy, Order.Cast(heiEIdx, new Vector2(280f, 500f))));
                sim.Step();
                Assert.IsNull(enemy.Dash, "Dash cast mid-flight must be stopped by Kira D flight root");
                Assert.IsNotNull(enemy.Knockback, "Stopped mid-flight dash must NOT cancel Kira D explosion knockback");

                // Once flight ends, root must clear cleanly and enemy can move again.
                SimTest.StepSeconds(sim, kiraD.KnockbackDuration + 0.08f);
                Assert.IsNull(enemy.Knockback);
                Assert.IsFalse(enemy.IsRooted, "Flight root must end when explosion knockback finishes");
                Assert.IsTrue(sim.Apply(enemy, Order.Move(new Vector2(enemy.Position.X, 400f))), "Enemy must be able to walk again after landing");
            }

            // 2. Contact bomb detonation via D applies no stun, stops an active lower/equal-LVL dash, and leaves higher-LVL dash untouched.
            {
                var sim = new Simulation();
                var kira = SpawnKira(sim, 0, Vector2.Zero);
                var lowDasher = SpawnEnemy(sim, 1, new Vector2(260f, 0f));
                var kiraD = KiraD.Of(kira);
                int dIdx = SimTest.AbilityIndex<KiraD>(kira);
                kiraD.ApplyContactStacks(sim, kira, lowDasher, 1, 7.0f);

                // Start a LVL 1 dash on enemy (equal to Kira D LVL 1) -> D blast stops the dash and launches+roots without stunning.
                sim.StartDash(lowDasher, lowDasher.Abilities[0], new Vector2(260f, 600f), 1400f,
                    new DashParams { Duration = 0.5f, HitRadius = 60f, Level = 1 });
                Assert.IsNotNull(lowDasher.Dash);

                Assert.IsTrue(sim.Apply(kira, Order.CastVector(dIdx, lowDasher.Position, 0f)));
                sim.Step();
                Assert.IsFalse(lowDasher.IsStunned, "Kira D contact blast must NOT stun");
                Assert.IsNull(lowDasher.Dash, "Kira D contact blast must stop equal/lower-LVL active dash");
                Assert.IsTrue(lowDasher.IsRooted, "Kira D contact blast must root during flight");
                Assert.IsNotNull(lowDasher.Knockback);

                // Blinking out mid-flight cancels knockback and clears Kira D's flight root on the next tick!
                lowDasher.Knockback = null;
                lowDasher.LastBlinkTick = sim.Tick;
                sim.Step();
                Assert.IsFalse(lowDasher.IsRooted, "Ending knockback early (e.g. blink) must clear Kira D flight root");
            }

            // 3. Interrupt-safety: Kira D (LVL 1) must NOT stop/root/push an active higher-LVL (LVL 2) dash or Reaction-Charm stun-guarded enemy.
            {
                var sim = new Simulation();
                var kira = SpawnKira(sim, 0, Vector2.Zero);
                var highDasher = SpawnEnemy(sim, 1, new Vector2(260f, 0f));
                var kiraD = KiraD.Of(kira);
                int dIdx = SimTest.AbilityIndex<KiraD>(kira);
                kiraD.ApplyContactStacks(sim, kira, highDasher, 1, 7.0f);

                sim.StartDash(highDasher, highDasher.Abilities[0], new Vector2(260f, 600f), 1400f,
                    new DashParams { Duration = 0.5f, HitRadius = 60f, Level = 2 });
                Assert.IsTrue(sim.Apply(kira, Order.CastVector(dIdx, highDasher.Position, 0f)));
                sim.Step();
                Assert.IsNotNull(highDasher.Dash, "LVL 1 Kira D must NOT stop a higher-LVL (LVL 2) dash");
                Assert.IsFalse(highDasher.IsRooted, "LVL 1 Kira D must NOT root a higher-LVL dasher");
                Assert.IsNull(highDasher.Knockback);
            }

            // 4. Kira R finisher and Kira T blasts (triggered via D!) MUST keep their stuns intact.
            {
                var simR = new Simulation();
                var kira = SpawnKira(simR, 0, Vector2.Zero);
                var victimR = SpawnEnemy(simR, 1, new Vector2(210f, 0f));
                int rIdx = SimTest.AbilityIndex<KiraR>(kira);
                Assert.IsTrue(simR.Apply(kira, Order.Cast(rIdx, victimR.Position)));
                bool sawFinisherStun = false;
                for (int i = 0; i < TestTime.Ticks(1.75f); i++)
                {
                    simR.Step();
                    if (!KiraR.Of(kira).IsBarraging && victimR.Knockback != null && victimR.IsStunned)
                    {
                        sawFinisherStun = true;
                        break;
                    }
                }
                Assert.IsTrue(sawFinisherStun, "Kira R explosive palm finisher must still apply its separate stun");

                var simT = new Simulation();
                var kiraTUnit = SpawnKira(simT, 0, Vector2.Zero);
                var victimT = SpawnEnemy(simT, 1, new Vector2(210f, 0f));
                var kiraT = KiraT.Of(kiraTUnit);
                int tIdx = SimTest.AbilityIndex<KiraT>(kiraTUnit);
                int dIdx = SimTest.AbilityIndex<KiraD>(kiraTUnit);
                Assert.IsTrue(simT.Apply(kiraTUnit, Order.Cast(tIdx, victimT.Position)));
                for (int i = 0; i < TestTime.Ticks(0.65f); i++)
                {
                    simT.Step();
                    if (kiraT.IsExecutionActive) break;
                }
                Assert.IsTrue(kiraT.IsExecutionActive);
                SimTest.StepSeconds(simT, kiraT.GrabStunDuration + 0.15f);
                Assert.IsFalse(victimT.IsStunned, "Sanity: initial T grab stun expired before manual blast");

                // Detonate T blast via D -> MUST still apply T's blast stun!
                Assert.IsTrue(simT.Apply(kiraTUnit, Order.Cast(dIdx, victimT.Position + new Vector2(300f, 0f))));
                SimTest.StepSeconds(simT, kiraT.ThumbClickWindup + 0.04f);
                Assert.IsTrue(victimT.IsStunned, "Kira T manual explosion triggered via D must still stun");
            }
        }

        static MapNavGrid CreateVerticalWallGrid(float wallXMin, float wallXMax)
        {
            const int w = 64, h = 64;
            const float cell = 64f;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float wx = -2048f + (x + 0.5f) * cell;
                    bool wall = wx >= wallXMin && wx <= wallXMax;
                    flags[y * w + x] = wall ? (byte)0 : MapNavGrid.NavWalkable;
                    zones[y * w + x] = MapNavGrid.ZoneArena;
                }
            }
            return MapNavGrid.Create(w, h, cell, -2048f, -2048f, w, h, cell, flags, zones, heights);
        }

        [Test]
        public void KiraTalents_WhitesRespectHardInvariants_AndGrantStatsAndShield()
        {
            var sim = new Simulation();
            var kira = SpawnKira(sim, 0, Vector2.Zero);
            var kiraQ = KiraQ.Of(kira);
            var kiraW = KiraW.Of(kira);
            var kiraE = KiraE.Of(kira);
            var kiraD = KiraD.Of(kira);
            var kiraF = KiraF.Of(kira);
            var kiraR = KiraR.Of(kira);
            var kiraT = KiraT.Of(kira);
            var standCtrl = KiraStandController.Of(kira);

            float baseInt = kira.Intelligence;
            float baseMaxHp = kira.MaxHealth;
            float baseMs = kira.CurrentMoveSpeed;
            float baseQCd = kiraQ.EffectiveCooldown(kira);
            float baseWRestore = kiraW.EffectiveChargeRestoreTime(kira);
            float baseERestore = kiraE.EffectiveChargeRestoreTime(kira);
            float baseDCd = kiraD.EffectiveCooldown(kira);
            float baseFCd = kiraF.EffectiveCooldown(kira);
            float baseRCd = kiraR.EffectiveCooldown(kira);
            float baseTCd = kiraT.EffectiveCooldown(kira);
            float baseMineRad = kiraD.BlastRadius;
            float basePropRad = kiraD.EffectivePropBlastRadius(kira);
            int baseMaxMines = kiraD.EffectiveMaxMines(kira);
            float baseLeash = standCtrl.EffectiveLeashRange(kira);

            Assert.IsTrue(sim.AddTalentCurrency(kira, TalentTier.White, 8));
            for (int t = 0; t < 8; t++)
                Assert.IsTrue(sim.UnlockTalent(kira, t), $"Failed to unlock white talent {t}");

            // Hard user invariants: ZERO white CD/charge-restore reductions, ZERO white mine radius buffs.
            Assert.AreEqual(baseQCd, kiraQ.EffectiveCooldown(kira), 1e-3f);
            Assert.AreEqual(baseWRestore, kiraW.EffectiveChargeRestoreTime(kira), 1e-3f);
            Assert.AreEqual(baseERestore, kiraE.EffectiveChargeRestoreTime(kira), 1e-3f);
            Assert.AreEqual(baseDCd, kiraD.EffectiveCooldown(kira), 1e-3f);
            Assert.AreEqual(baseFCd, kiraF.EffectiveCooldown(kira), 1e-3f);
            Assert.AreEqual(baseRCd, kiraR.EffectiveCooldown(kira), 1e-3f);
            Assert.AreEqual(baseTCd, kiraT.EffectiveCooldown(kira), 1e-3f);
            Assert.AreEqual(baseMineRad, kiraD.BlastRadius, 1e-3f);
            Assert.AreEqual(basePropRad, kiraD.EffectivePropBlastRadius(kira), 1e-3f);

            // Positive white grants
            Assert.AreEqual(baseInt + KiraTalents.ColdCalculationBonusInt, kira.Intelligence, 1e-2f);
            Assert.AreEqual(baseMaxHp + KiraTalents.QuietLifeBonusHealth, kira.MaxHealth, 1e-2f);
            Assert.AreEqual(baseMs + KiraTalents.QuietLifeBonusMoveSpeed, kira.CurrentMoveSpeed, 1e-2f);
            Assert.AreEqual(kiraW.MaxCharges + KiraTalents.PocketChangeExtraCharges, kiraW.EffectiveMaxCharges(kira));
            Assert.AreEqual(baseMaxMines + KiraTalents.BlastJumpExtraMaxMines, kiraD.EffectiveMaxMines(kira));
            Assert.AreEqual(baseLeash + KiraTalents.RelentlessRushBonusLeash, standCtrl.EffectiveLeashRange(kira), 1e-2f);

            // White 4 (BlastJumpShield): Blast Jump grants LVL 1 360° DefenseModifier during flight.
            int dIdx = SimTest.AbilityIndex<KiraD>(kira);
            kiraD.TryAddMine(sim, kira, KiraMineKind.Coin, new Vector2(40f, 0f), 16f, armDelay: 0f);
            Assert.IsTrue(sim.Apply(kira, Order.CastVector(dIdx, new Vector2(40f, 0f), 0f)));
            sim.Step();
            Assert.IsNotNull(kira.Knockback, "Blast Jump must launch Kira");
            var defMod = kira.FindModifier<DefenseModifier>();
            Assert.IsNotNull(defMod, "BlastJumpShield must grant DefenseModifier on Blast Jump takeoff");
            Assert.AreEqual(KiraTalents.BlastJumpShieldLevel, defMod.Level);
            Assert.AreEqual(360f, defMod.Angle, 1e-2f);
        }

        [Test]
        public void KiraTalents_Yellows_Vacuum_DetonatorShow_StrayCatMath()
        {
            // 1. Yellow 9 (StrayCatVacuum): D-billiards launches vacuum shot; enemy LVL 1 projectile hitting coin explodes coin & gets blocked;
            //    normal vector D on hovering bubble STILL detonates normally (no hijack!).
            {
                var sim = new Simulation();
                var kira = SpawnKira(sim, 0, Vector2.Zero);
                var enemy = SpawnEnemy(sim, 1, new Vector2(420f, 0f));
                Assert.IsTrue(sim.AddTalentCurrency(kira, TalentTier.Yellow, 1));
                Assert.IsTrue(sim.UnlockTalent(kira, KiraTalents.StrayCatVacuum));

                var kiraD = KiraD.Of(kira);
                int dIdx = SimTest.AbilityIndex<KiraD>(kira);

                // Place coin at (150,0) and bubble at (390,0) (outside 225 spacing, inside 220+60 billiard reach), enemy far at (760,0).
                enemy.Position = new Vector2(760f, 0f);
                kiraD.TryAddMine(sim, kira, KiraMineKind.Coin, new Vector2(150f, 0f), 16f, armDelay: 0f);
                kiraD.TryAddMine(sim, kira, KiraMineKind.AirBubble, new Vector2(390f, 0f), 12f, armDelay: 0f);
                Assert.IsTrue(sim.Apply(kira, Order.CastVector(dIdx, new Vector2(150f, 0f), 0f)));
                sim.Step();
                Assert.AreEqual(1, kiraD.Mines.Count);
                Assert.IsTrue(kiraD.Mines[0].IsVacuumShot, "Bubble Billiards with StrayCatVacuum must launch bubble as Vacuum Shot");

                // Enemy LVL 1 projectile hitting Kira's coin detonates it and gets blocked!
                enemy.Position = new Vector2(420f, 0f);
                kiraD.ResetSnapshotState();
                float enemyHpBefore = enemy.Health;
                kiraD.TryAddMine(sim, kira, KiraMineKind.Coin, new Vector2(350f, 0f), 16f, armDelay: 0f);
                sim.LaunchProjectile(enemy, enemy.Abilities[0], new Vector2(-1f, 0f),
                    1200f, 600f, 1.0f, ProjectileParams.Linear(radius: 40f, level: 1), origin: new Vector2(420f, 0f));
                SimTest.StepSeconds(sim, 0.12f);
                Assert.AreEqual(0, kiraD.Mines.Count, "Shot-down coin must be consumed");
                Assert.Less(enemy.Health, enemyHpBefore, "StrayCatVacuum must detonate shot-down coin on enemies in radius");
                Assert.AreEqual(0, sim.Projectiles.Count, "StrayCatVacuum must destroy LVL 1 enemy projectile hitting a mine");

                // Normal vector D directly on a hovering bubble detonates it normally (no longer hijacked into vacuum launch).
                kiraD.TryAddMine(sim, kira, KiraMineKind.AirBubble, enemy.Position, 12f, armDelay: 0f);
                float hpBeforeVec = enemy.Health;
                kiraD.CooldownRemaining = 0f;
                Assert.IsTrue(sim.Apply(kira, Order.CastVector(dIdx, enemy.Position, 0f)));
                sim.Step();
                Assert.AreEqual(0, kiraD.Mines.Count, "Vector D directly on hovering bubble must detonate normally");
                Assert.Less(enemy.Health, hpBeforeVec);
            }

            // 2. Yellow 10 (DetonatorShow): R finisher wall-slam triggers secondary wall blast (NO CD reduction);
            //    T blast chains nearby mine and unlocks 4th blast!
            {
                var sim = new Simulation { Nav = CreateVerticalWallGrid(420f, 520f) };
                var kira = SpawnKira(sim, 0, new Vector2(120f, 0f));
                var enemy = SpawnEnemy(sim, 1, new Vector2(280f, 0f));
                enemy.MaxHealth = 4000f;
                enemy.Health = 4000f;
                Assert.IsTrue(sim.AddTalentCurrency(kira, TalentTier.Yellow, 1));
                Assert.IsTrue(sim.UnlockTalent(kira, KiraTalents.DetonatorShow));

                var kiraR = KiraR.Of(kira);
                int rIdx = SimTest.AbilityIndex<KiraR>(kira);
                bool sawWallBlastCue = false;
                Assert.IsTrue(sim.Apply(kira, Order.Cast(rIdx, enemy.Position)));
                for (int i = 0; i < TestTime.Ticks(2.2f); i++)
                {
                    sim.Step();
                    for (int e = 0; e < sim.Events.Count; e++)
                        if (sim.Events[e].Kind == SimEventKind.AbilityCue && KiraD.UnpackCue(sim.Events[e].SecondaryId) == KiraCue.WallBlast)
                            sawWallBlastCue = true;
                }
                Assert.IsTrue(sawWallBlastCue, "DetonatorShow R finisher slamming victim into a wall must trigger secondary WallBlast");
                Assert.Greater(kiraR.CooldownRemaining, 9.0f, "DetonatorShow must NOT reduce R cooldown on wall slam");

                // T chaining a mine unlocks 4th blast!
                var simT = new Simulation();
                var kira2 = SpawnKira(simT, 0, Vector2.Zero);
                var enemy2 = SpawnEnemy(simT, 1, new Vector2(210f, 0f));
                enemy2.MaxHealth = 5000f;
                enemy2.Health = 5000f;
                Assert.IsTrue(simT.AddTalentCurrency(kira2, TalentTier.Yellow, 1));
                Assert.IsTrue(simT.UnlockTalent(kira2, KiraTalents.DetonatorShow));

                var kiraT = KiraT.Of(kira2);
                var kiraD2 = KiraD.Of(kira2);
                int tIdx = SimTest.AbilityIndex<KiraT>(kira2);
                int dIdx = SimTest.AbilityIndex<KiraD>(kira2);

                Assert.IsTrue(simT.Apply(kira2, Order.Cast(tIdx, enemy2.Position)));
                SimTest.StepSeconds(simT, 0.75f);
                Assert.IsTrue(kiraT.IsExecutionActive);
                Assert.AreEqual(3, kiraT.EffectiveMaxBlasts);

                // Place coin right next to victim before 1st T blast -> T blast pops coin and unlocks 4th blast!
                kiraD2.TryAddMine(simT, kira2, KiraMineKind.Coin, enemy2.Position + new Vector2(60f, 0f), 16f, armDelay: 0f);
                Assert.IsTrue(simT.Apply(kira2, Order.Cast(dIdx, enemy2.Position + new Vector2(300f, 0f))));
                SimTest.StepSeconds(simT, kiraT.ThumbClickWindup + 0.06f);
                Assert.AreEqual(0, kiraD2.Mines.Count, "DetonatorShow T blast must chain-detonate nearby mines");
                Assert.IsTrue(kiraT.BonusFourthBlastUnlocked, "DetonatorShow T blast popping a mine must unlock 4th blast");
                Assert.AreEqual(4, kiraT.EffectiveMaxBlasts);
                Assert.AreEqual(3, kiraT.BlastsRemaining);
            }

            // 3. Yellow 11 (StrayCatMath): NO stealth/reveal buff; E passes through walls & curves; Alt+E grants LVL 2 Air Shield that counter-blasts!
            {
                var sim = new Simulation { Nav = CreateVerticalWallGrid(260f, 340f) };
                var kira = SpawnKira(sim, 0, new Vector2(100f, 0f));
                var enemy = SpawnEnemy(sim, 1, new Vector2(100f, 140f));
                var kiraE = KiraE.Of(kira);
                float baseReveal = kiraE.RevealRadius;

                Assert.IsTrue(sim.AddTalentCurrency(kira, TalentTier.Yellow, 1));
                Assert.IsTrue(sim.UnlockTalent(kira, KiraTalents.StrayCatMath));
                Assert.AreEqual(baseReveal, kiraE.RevealRadius, 1e-3f, "StrayCatMath must NOT change E RevealRadius (no stealth buff)");

                // Flying E bubble passes straight through the solid wall at X=[260..340] to land beyond X=420!
                int eIdx = SimTest.AbilityIndex<KiraE>(kira);
                Assert.IsTrue(sim.Apply(kira, Order.Cast(eIdx, new Vector2(520f, 0f))));
                SimTest.StepSeconds(sim, 1.0f);
                var kiraD = KiraD.Of(kira);
                Assert.AreEqual(1, kiraD.Mines.Count);
                Assert.Greater(kiraD.Mines[0].Position.X, 420f, "StrayCatMath E bubble must pass through solid walls");

                // Alt+E wraps Kira in a 2.5 s LVL 2 Air Shield on its own separate 15 s cooldown (does NOT spend E bubble charges and works at 0 E charges!).
                int chargesBeforeShield = kiraE.Charges;
                kiraE.CooldownRemaining = 0f;
                Assert.IsTrue(sim.Apply(kira, Order.CastOn(eIdx, kira.Id, kira.Position)));
                Assert.AreEqual(chargesBeforeShield, kiraE.Charges, "Alt+E Air Shield must NOT spend E bubble charges");
                Assert.AreEqual(KiraTalents.AirShieldCooldown, kiraE.AirShieldCooldownRemaining, 0.05f, "Alt+E Air Shield must start separate 15 s cooldown");

                // Snapshot round-trip preserves separate AirShieldCooldownRemaining.
                var shieldMirror = SimTest.RoundTrip(sim);
                Assert.AreEqual(kiraE.AirShieldCooldownRemaining, KiraE.Of(shieldMirror.GetUnit(kira.Id)).AirShieldCooldownRemaining, 1e-2f);

                // Repeat Alt+E while on 15 s CD must be rejected cleanly and NEVER fall back to tossing a bubble at Kira's feet.
                int minesBeforeRetry = kiraD.Mines.Count;
                Assert.IsFalse(sim.Apply(kira, Order.CastOn(eIdx, kira.Id, kira.Position)),
                    "Alt+E on separate 15 s CD must be rejected");
                Assert.AreEqual(minesBeforeRetry, kiraD.Mines.Count);
                Assert.AreEqual(0, kiraE.DriftingCount, "Rejected Alt+E must NOT fall back to casting an E bubble");

                // Normal E bubbles still fire normally while Air Shield is on its separate 15 s CD!
                Assert.IsTrue(sim.Apply(kira, Order.Cast(eIdx, new Vector2(520f, 120f))),
                    "Normal E bubble cast must remain independent of Air Shield 15 s CD");

                SimTest.StepSeconds(sim, 0.20f);
                Assert.IsNotNull(KiraAirShieldModifier.Of(kira));
                var def = kira.FindModifier<DefenseModifier>();
                Assert.IsNotNull(def);
                Assert.AreEqual(KiraTalents.AirShieldDefenseLevel, def.Level);

                float enemyHpBefore = enemy.Health;
                var res = sim.ResolveDefense(kira, 2, new Vector2(-1f, 0f), enemy.Position, canParry: false, out _, kira.Position,
                    blockedDamage: 120f, attackerAbility: enemy.Abilities[0], attacker: enemy);
                Assert.AreEqual(DefenseResult.Blocked, res);
                Assert.IsNull(KiraAirShieldModifier.Of(kira), "Air Shield must consume itself on counter-blast");
                Assert.Less(enemy.Health, enemyHpBefore, "Air Shield counter-blast must damage nearby attacker");
                Assert.IsNotNull(kira.Knockback, "Air Shield counter-blast must launch Kira in a self-leap");
            }
        }

        [Test]
        public void KiraTalents_RedAlreadyTouched_Chain_AllyBomb_PureThreeStack_Execute_AndSnapshotRoundTrip()
        {
            var sim = new Simulation();
            var kira = SpawnKira(sim, 0, Vector2.Zero);
            var ally = sim.Spawn(0, new Vector2(200f, 0f), 2000f, 320f, Loadouts.Hei);
            var enemy = SpawnEnemy(sim, 1, new Vector2(240f, 0f));
            enemy.MagicResistance = 0.60f;
            enemy.MaxHealth = 2000f;
            enemy.Health = 2000f;

            Assert.IsTrue(sim.AddTalentCurrency(kira, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(kira, KiraTalents.AlreadyTouched));

            var kiraD = KiraD.Of(kira);
            int qIdx = SimTest.AbilityIndex<KiraQ>(kira);
            int dIdx = SimTest.AbilityIndex<KiraD>(kira);
            Assert.AreEqual(kiraD.MaxMines + KiraTalents.AlreadyTouchedExtraMaxMines, kiraD.EffectiveMaxMines(kira));
            Assert.AreEqual(KiraTalents.AlreadyTouchedMinMineSpacing, kiraD.EffectiveMinMineSpacing(kira), 1e-2f);

            // 1. Q plants live bomb on ally; D detonates it with 0 damage to ally and real damage to nearby enemy.
            Assert.IsTrue(sim.Apply(kira, Order.CastOn(qIdx, ally.Id, ally.Position)));
            SimTest.StepSeconds(sim, 0.20f);
            Assert.IsNotNull(KiraAllyBombModifier.Of(ally, kira), "AlreadyTouched Q must plant KiraAllyBombModifier on ally");

            float allyHpBefore = ally.Health;
            float enemyHpBefore = enemy.Health;
            Assert.IsTrue(sim.Apply(kira, Order.Cast(dIdx, ally.Position)));
            sim.Step();
            Assert.IsNull(KiraAllyBombModifier.Of(ally, kira));
            Assert.AreEqual(allyHpBefore, ally.Health, 1e-2f, "Ally bomb must deal zero damage to the ally");
            Assert.Less(enemy.Health, enemyHpBefore, "Ally bomb detonation must damage nearby enemy");

            // 2. D detonation queues PendingMineChain cascade on adjacent mines + survives snapshot round-trip!
            kiraD.CooldownRemaining = 0f;
            kiraD.TryAddMine(sim, kira, KiraMineKind.Coin, new Vector2(-300f, 0f), 16f, armDelay: 0f);
            kiraD.TryAddMine(sim, kira, KiraMineKind.Coin, new Vector2(-420f, 0f), 16f, armDelay: 0f);
            Assert.IsTrue(sim.Apply(kira, Order.CastVector(dIdx, new Vector2(-300f, 0f), MathF.PI)));
            sim.Step();
            Assert.AreEqual(1, kiraD.Mines.Count, "Second mine waits 0.12 s in PendingMineChain before chain-exploding");

            var mirror = SimTest.RoundTrip(sim);
            SimTest.StepSeconds(sim, KiraTalents.AlreadyTouchedChainDelay + 0.05f);
            SimTest.StepSeconds(mirror, KiraTalents.AlreadyTouchedChainDelay + 0.05f);
            Assert.AreEqual(0, kiraD.Mines.Count, "PendingMineChain must detonate adjacent mine");
            Assert.AreEqual(0, KiraD.Of(mirror.GetUnit(kira.Id)).Mines.Count, "Snapshot round-trip must preserve PendingMineChain");

            // 3. Any 3 touches (e.g. R -> Q -> Q) reach 3 contact stacks; clicking D on a 3-stack enemy standing next to a coin
            //    detonates the Contact Bombs (not the coin), deals Pure damage across all 3 cascade blasts (bypassing 60% MR),
            //    and records them as Pure (not Magical) in DeathRecap under KiraD!
            enemy.Health = 2000f;
            enemy.Knockback = null;
            enemy.SnapPosition(new Vector2(220f, 0f), sim.Tick);
            kiraD.CooldownRemaining = 0f;
            kiraD.ApplyContactStacks(sim, kira, enemy, 1, 8.5f); // e.g. from R
            for (int hit = 0; hit < 2; hit++)
            {
                KiraQ.Of(kira).CooldownRemaining = 0f;
                Assert.IsTrue(sim.Apply(kira, Order.Cast(qIdx, enemy.Position)));
                SimTest.StepSeconds(sim, 0.35f);
            }
            Assert.AreEqual(3, KiraContactBombModifier.Of(enemy, kira)?.Stacks,
                "Q must be able to stack Contact Bomb up to 3 after R (R -> Q -> Q)");

            enemy.Health = 2000f;
            enemy.Position = new Vector2(220f, 0f);
            enemy.ClearDeathRecap();
            // Place a coin right beside the 3-stack enemy; clicking near enemy still prioritizes their 3-stack Contact Bomb!
            Assert.GreaterOrEqual(kiraD.TryAddMine(sim, kira, KiraMineKind.Coin, enemy.Position + new Vector2(22f, 0f), 16f, armDelay: 0f), 0);
            Assert.IsTrue(sim.Apply(kira, Order.CastVector(dIdx, enemy.Position + new Vector2(18f, 0f), 0f)));
            SimTest.StepSeconds(sim, kiraD.ContactCascadeInterval * 2f + 0.10f);
            float expectedTotalPure = 3f * kiraD.ContactDamageMultiplier * kira.Intelligence;
            Assert.AreEqual(2000f - expectedTotalPure, enemy.Health, 2.0f,
                "AlreadyTouched 3-stack contact detonation must deal full Pure damage across all 3 cascade blasts");
            enemy.FreezeDeathRecap(kira.Id, sim.Tick);
            Assert.AreEqual(expectedTotalPure, enemy.DeathRecap.TotalPureDamage, 2.0f,
                "All 3 cascade blasts must be recorded as Pure damage");
            Assert.AreEqual(0f, enemy.DeathRecap.TotalMagicalDamage, 1e-2f,
                "3-stack pure detonation must not record Magical damage");
            Assert.AreEqual(1, enemy.DeathRecap.Entries.Count,
                "All 3 cascade blasts must share the same KiraD Pure entry (not Unknown)");
            Assert.AreEqual(3, enemy.DeathRecap.Entries[0].Hits);
            Assert.AreEqual(DeathRecapSourceKind.HeroAbility, enemy.DeathRecap.Entries[0].SourceKind);
            Assert.AreEqual(dIdx, enemy.DeathRecap.Entries[0].SourceIndex);

            // 4. <15% max HP enemy hero is vaporized through Barrier AND IncomingDamageReduction!
            enemy.Position = new Vector2(240f, 0f);
            enemy.Health = enemy.MaxHealth * 0.10f;
            var bar = sim.ApplyModifier<MetalBatBarrierModifier>(enemy, enemy, 5f);
            bar.CurrentAmount = 500f;
            bar.MaxAmount = 500f;
            kiraD.CooldownRemaining = 0f;
            kiraD.TryAddMine(sim, kira, KiraMineKind.Coin, enemy.Position, 16f, armDelay: 0f);
            Assert.IsTrue(sim.Apply(kira, Order.CastVector(dIdx, enemy.Position, 0f)));
            sim.Step();
            Assert.IsFalse(enemy.IsAlive, "AlreadyTouched D blast must execute enemy hero below 15% max HP even through Barrier");
        }

        [Test]
        public void KiraCoin_KnockbackAndFlightRoot_RequireFourSecondsOnGround_RegardlessOfTalentsOrDetonationPath()
        {
            // 1. Fresh coin (< 4 s) deals damage & Heat Mark, does NOT knock back or root, does NOT stop dashes,
            //    still allows Kira's self Blast Jump, and GroundAge round-trips cleanly in snapshots.
            {
                var sim = new Simulation();
                var kira = SpawnKira(sim, 0, Vector2.Zero);
                var enemy = SpawnEnemy(sim, 1, new Vector2(280f, 0f));
                var kiraD = KiraD.Of(kira);
                int dIdx = SimTest.AbilityIndex<KiraD>(kira);

                Assert.GreaterOrEqual(kiraD.TryAddMine(sim, kira, KiraMineKind.Coin, new Vector2(280f, 0f), 16f, armDelay: 0f), 0);
                SimTest.StepSeconds(sim, 3.85f);
                Assert.IsFalse(KiraD.CanMineKnockback(kira, kiraD.Mines[0]), "Coin at 3.85 s must NOT be knockback-ready");

                var mirror = SimTest.RoundTrip(sim);
                Assert.AreEqual(kiraD.Mines[0].GroundAge, KiraD.Of(mirror.GetUnit(kira.Id)).Mines[0].GroundAge, 1e-3f,
                    "KiraMine.GroundAge must survive snapshot round-trip");

                sim.StartDash(enemy, enemy.Abilities[0], new Vector2(280f, 600f), 1200f,
                    new DashParams { Duration = 0.5f, HitRadius = 60f, Level = 1 });
                float hpBefore = enemy.Health;
                Assert.IsTrue(sim.Apply(kira, Order.CastVector(dIdx, new Vector2(280f, 0f), 0f)));
                sim.Step();

                Assert.Less(enemy.Health, hpBefore - 40f, "Fresh coin (< 4 s) must still deal explosion damage");
                Assert.IsNotNull(KiraHeatMarkModifier.Of(enemy), "Fresh coin must still apply Heat Mark");
                Assert.IsNull(enemy.Knockback, "Fresh coin (< 4 s) must NOT knock back enemy");
                Assert.IsFalse(enemy.IsRooted, "Fresh coin (< 4 s) must NOT apply flight root");
                Assert.IsNotNull(enemy.Dash, "Fresh coin (< 4 s) must NOT interrupt enemy dash");

                // Kira's own Blast Jump still works immediately on a fresh coin.
                kiraD.CooldownRemaining = 0f;
                Assert.GreaterOrEqual(kiraD.TryAddMine(sim, kira, KiraMineKind.Coin, new Vector2(30f, 0f), 16f, armDelay: 0f), 0);
                Assert.IsTrue(sim.Apply(kira, Order.CastVector(dIdx, new Vector2(30f, 0f), MathF.PI * 0.5f)));
                sim.Step();
                Assert.IsNotNull(kira.Knockback, "Kira self Blast Jump must still work on fresh (< 4 s) coins");
            }

            // 2. Even with PocketChange (0 s wall-ricochet arm), AlreadyTouched chain, StrayCatVacuum shot-down,
            //    and NoWeaknesses SHA DetonateMinesInRadius, a coin < 4 s on ground NEVER knocks back or roots.
            {
                var sim = new Simulation { Nav = CreateVerticalWallGrid(260f, 340f) };
                var kira = SpawnKira(sim, 0, new Vector2(100f, 0f));
                var enemy = SpawnEnemy(sim, 1, new Vector2(210f, 0f));
                Assert.IsTrue(sim.AddTalentCurrency(kira, TalentTier.White, 1));
                Assert.IsTrue(sim.UnlockTalent(kira, KiraTalents.PocketChange));
                Assert.IsTrue(sim.AddTalentCurrency(kira, TalentTier.Yellow, 1));
                Assert.IsTrue(sim.UnlockTalent(kira, KiraTalents.StrayCatVacuum));
                Assert.IsTrue(sim.AddTalentCurrency(kira, TalentTier.Red, 1));
                Assert.IsTrue(sim.UnlockTalent(kira, KiraTalents.AlreadyTouched));

                var kiraD = KiraD.Of(kira);
                int wIdx = SimTest.AbilityIndex<KiraW>(kira);
                int dIdx = SimTest.AbilityIndex<KiraD>(kira);

                // Wall-ricochet coin arms in 0 s via PocketChange -> still < 4 s on ground, so NO knockback/root!
                Assert.IsTrue(sim.Apply(kira, Order.Cast(wIdx, new Vector2(380f, 0f))));
                SimTest.StepSeconds(sim, 0.35f);
                Assert.AreEqual(1, kiraD.Mines.Count);
                Assert.AreEqual(0f, kiraD.Mines[0].ArmRemaining, 1e-4f, "PocketChange ricochet removes 0.30 s arm delay");
                enemy.Position = kiraD.Mines[0].Position;
                Assert.IsTrue(sim.Apply(kira, Order.CastVector(dIdx, enemy.Position, 0f)));
                sim.Step();
                Assert.IsNull(enemy.Knockback, "PocketChange ricochet must NOT bypass 4 s coin knockback delay");
                Assert.IsFalse(enemy.IsRooted);

                // AlreadyTouched chain detonation on a fresh coin -> deals damage from chained coin, NO knockback/root!
                // Place AirBubble outside enemy BlastRadius (340 > 220+hull) and fresh Coin within chain reach (220 <= 220+55).
                kiraD.CooldownRemaining = 0f;
                enemy.Position = new Vector2(-60f, 0f);
                float enemyHpBeforeChain = enemy.Health;
                Assert.GreaterOrEqual(kiraD.TryAddMine(sim, kira, KiraMineKind.AirBubble, new Vector2(-400f, 0f), 12f, armDelay: 0f), 0);
                Assert.GreaterOrEqual(kiraD.TryAddMine(sim, kira, KiraMineKind.Coin, new Vector2(-180f, 0f), 16f, armDelay: 0f), 0);
                Assert.IsTrue(sim.Apply(kira, Order.CastVector(dIdx, new Vector2(-400f, 0f), 0f)));
                SimTest.StepSeconds(sim, KiraTalents.AlreadyTouchedChainDelay + 0.05f);
                Assert.AreEqual(0, kiraD.Mines.Count);
                Assert.Less(enemy.Health, enemyHpBeforeChain - 40f, "Chained fresh coin must still deal explosion damage");
                Assert.IsNull(enemy.Knockback, "AlreadyTouched chain-detonated fresh coin must NOT knock back enemy");
                Assert.IsFalse(enemy.IsRooted);

                // DetonateMinesInRadius(applyKnockback: true) on a fresh coin -> NO knockback/root!
                Assert.GreaterOrEqual(kiraD.TryAddMine(sim, kira, KiraMineKind.Coin, enemy.Position, 16f, armDelay: 0f), 0);
                Assert.AreEqual(1, kiraD.DetonateMinesInRadius(sim, kira, enemy.Position, 120f, Vector2.UnitX, applyKnockback: true));
                Assert.IsNull(enemy.Knockback, "DetonateMinesInRadius on fresh coin must NOT knock back enemy");
                Assert.IsFalse(enemy.IsRooted);

                // StrayCatVacuum shot-down counter-blast on a fresh coin -> NO knockback/root!
                Assert.GreaterOrEqual(kiraD.TryAddMine(sim, kira, KiraMineKind.Coin, enemy.Position, 16f, armDelay: 0f), 0);
                sim.LaunchProjectile(enemy, enemy.Abilities[0], Vector2.UnitX,
                    1400f, 400f, 1.0f, ProjectileParams.Linear(radius: 40f, level: 1), origin: enemy.Position + new Vector2(-80f, 0f));
                SimTest.StepSeconds(sim, 0.12f);
                Assert.AreEqual(0, kiraD.Mines.Count);
                Assert.IsNull(enemy.Knockback, "StrayCatVacuum shot-down fresh coin must NOT knock back enemy");
                Assert.IsFalse(enemy.IsRooted);
            }

            // 3. Once a coin has lain on the ground for >= 4.0 s, manual D detonation knocks back and roots normally.
            {
                var sim = new Simulation();
                var kira = SpawnKira(sim, 0, Vector2.Zero);
                var enemy = SpawnEnemy(sim, 1, new Vector2(280f, 0f));
                var kiraD = KiraD.Of(kira);
                int dIdx = SimTest.AbilityIndex<KiraD>(kira);

                Assert.GreaterOrEqual(kiraD.TryAddMine(sim, kira, KiraMineKind.Coin, new Vector2(280f, 0f), 16f, armDelay: 0f), 0);
                SimTest.StepSeconds(sim, KiraD.DefaultCoinKnockbackDelay);
                Assert.IsTrue(KiraD.CanMineKnockback(kira, kiraD.Mines[0]), "Coin at 4.0 s must be knockback-ready");

                Assert.IsTrue(sim.Apply(kira, Order.CastVector(dIdx, new Vector2(280f, 0f), 0f)));
                sim.Step();
                Assert.IsNotNull(enemy.Knockback, "Coin >= 4.0 s on ground must knock back enemy");
                Assert.IsTrue(enemy.IsRooted, "Coin >= 4.0 s on ground must apply flight root");
            }
        }
    }
}
