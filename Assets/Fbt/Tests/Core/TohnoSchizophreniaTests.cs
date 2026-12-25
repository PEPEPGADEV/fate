using System;
using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class TohnoSchizophreniaTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static Unit SpawnTohno(Simulation sim, int team, Vector2 pos) =>
            sim.Spawn(team, pos, 2000f, 340f, Loadouts.TohnoShiki);

        static void StepSeconds(Simulation sim, float seconds) => SimTest.StepSeconds(sim, seconds);

        static void SetNanayaStacks(Unit shiki, int stacks)
        {
            var d = TohnoShikiD.Of(shiki);
            d.TohnoStacks = stacks;
            d.NanayaBaseStacks = stacks;
        }

        [Test]
        public void Below50Stacks_NeverTriggersSchizophrenia()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var d = TohnoShikiD.Of(shiki);
            SetNanayaStacks(shiki, 49);

            StepSeconds(sim, 25f);
            Assert.IsFalse(d.Schizophrenia.IsActive, "Schizophrenia must stay dormant below 50 Nanaya stacks.");
        }

        [Test]
        public void SchizoRoute_Requires50TohnoAnd50NanayaBeforeRound6_ActivatesSchizophrenia_AndTimeoutBreaksTieToPureNanaya()
        {
            // 1. 45 Tohno / 60 Nanaya (< 50 Tohno even after +1 passive Tohno) does NOT open Schizophrenic Route and keeps Schizophrenia dormant.
            var sim1 = new Simulation();
            var shiki1 = SpawnTohno(sim1, 0, Vector2.Zero);
            var d1 = TohnoShikiD.Of(shiki1);
            d1.TohnoStacks = 45;
            d1.NanayaBaseStacks = 60;
            StepSeconds(sim1, 25f);
            Assert.IsFalse(d1.SchizoRouteActive, "Below 50 Tohno must not open Schizophrenic Route.");
            Assert.IsFalse(d1.Schizophrenia.AutoTriggersEnabled);
            Assert.IsFalse(d1.Schizophrenia.IsActive, "Schizophrenia must stay dormant outside Schizophrenic Route.");

            // 2. Reaching 50 Tohno & 50 Nanaya before Round 6 opens Schizophrenic Route, enables Schizophrenia,
            //    skips Round 6 auto-evolution, and lets Nanaya reach 80/90 without triggering Pure Nanaya evolution.
            var sim2 = new Simulation();
            sim2.Rounds.Enabled = true;
            var shiki2 = SpawnTohno(sim2, 0, Vector2.Zero);
            sim2.Spawn(1, new Vector2(800f, 0f), 2000f, 340f, Loadouts.Ikki);
            var d2 = TohnoShikiD.Of(shiki2);
            var eyes2 = TohnoShikiCombo.Of(shiki2);
            var slots2 = Loadouts.Slots(Loadouts.TohnoShiki);
            sim2.StartRound(); // Round 1
            Assert.Less(eyes2.SchizoVisionDecayPerSecond, eyes2.VisionDecayPerSecond, "Schizophrenic Route must slow Mystic Eyes vision decay vs base.");
            Assert.LessOrEqual(eyes2.TrueTohnoVisionDecayPerSecond, eyes2.SchizoVisionDecayPerSecond, "True Tohno vision decay must not exceed Schizophrenic Route.");
            Assert.Less(eyes2.SatsujinkiVisionDecayPerSecond, eyes2.TrueTohnoVisionDecayPerSecond, "Satsujinki must decay vision slower than True Tohno.");
            Assert.AreEqual(eyes2.VisionDecayPerSecond, eyes2.EffectiveVisionDecayPerSecond(shiki2), 1e-3f, "Base unevolved Tohno must use base VisionDecayPerSecond.");
            Assert.IsTrue(sim2.Apply(shiki2, Order.Cast(slots2[4], Vector2.Zero)));
            StepSeconds(sim2, eyes2.CastTime + 0.1f);
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki2));
            Assert.AreEqual(eyes2.VisionDecayPerSecond, TohnoMysticEyesModifier.Of(shiki2).VisionDecayPerSecond, 1e-3f);

            d2.TohnoStacks = 50;
            d2.NanayaBaseStacks = 50;
            sim2.Step();
            if (TohnoShikiD.SchizoRouteAutoEntryEnabled)
            {
                Assert.IsTrue(d2.SchizoRouteActive, "50 Tohno & 50 Nanaya before Round 6 must activate Schizophrenic Route.");
            }
            else
            {
                Assert.IsFalse(d2.SchizoRouteActive, "50/50 must not activate Schizophrenic Route while SchizoRouteAutoEntryEnabled is false.");
                Assert.IsFalse(d2.Schizophrenia.AutoTriggersEnabled, "Schizophrenia must stay dormant while auto-entry is disabled.");
                Assert.AreEqual(0f, d2.ComputeTohnoMansionEventChance(sim2, shiki2), 1e-4f, "Round 10 Mansion chance must stay 0% without Schizophrenic Route.");
                d2.EnterSchizoRoute(sim2, shiki2);
                Assert.IsTrue(d2.SchizoRouteActive);
            }
            Assert.AreEqual(eyes2.SchizoVisionDecayPerSecond, eyes2.EffectiveVisionDecayPerSecond(shiki2), 1e-3f, "Schizophrenic Route must lower Mystic Eyes decay to SchizoVisionDecayPerSecond.");
            Assert.AreEqual(eyes2.SchizoVisionDecayPerSecond, TohnoMysticEyesModifier.Of(shiki2).VisionDecayPerSecond, 1e-3f, "Entering Schizophrenic Route with active Eyes must immediately lower decay rate.");
            float visOnSchizo = sim2.GetUnitVision(shiki2).Radius;
            StepSeconds(sim2, 2.0f);
            Assert.AreEqual(visOnSchizo - eyes2.SchizoVisionDecayPerSecond * 2.0f, sim2.GetUnitVision(shiki2).Radius, 3f, "Mystic Eyes must decay at SchizoVisionDecayPerSecond on Schizophrenic Route.");
            Assert.IsTrue(d2.Schizophrenia.AutoTriggersEnabled, "Schizophrenic Route must enable Schizophrenia visions.");
            Assert.IsTrue(sim2.TryGetResourceBar(shiki2, out var schizoBar));
            Assert.AreEqual(ResourceBarStyle.Nanaya, schizoBar.Style, "Schizophrenic Route must show Nanaya as the primary resource bar.");
            Assert.AreEqual(50f, schizoBar.Value, 1e-3f);
            Assert.IsTrue(sim2.TryGetSecondaryResourceBar(shiki2, out var bloodlustBar), "Schizophrenic Route must expose the Bloodlust secondary bar instead of Tohno.");
            Assert.AreEqual(ResourceBarStyle.Bloodlust, bloodlustBar.Style, "Schizophrenic Route must replace the Tohno bar with Bloodlust.");
            Assert.AreEqual(0f, bloodlustBar.Value, 1e-3f);
            Assert.AreEqual(0f, bloodlustBar.Reserve, 1e-3f);
            Assert.AreEqual(d2.CurrentSchizoDamageThreshold(), bloodlustBar.Max, 1e-3f);

            // Non-owner viewers must see fake pre-evolution Tohno / Nanaya bars instead of MadnessTick / Bloodlust
            // (seeded at 50/50 on entry + 2 Tohno from the 2 s of active Mystic Eyes above -> 52 / 50).
            Assert.IsTrue(sim2.TryGetResourceBar(shiki2, out var disguisePrimary, isOwnerViewer: false));
            Assert.AreEqual(ResourceBarStyle.Tohno, disguisePrimary.Style, "Non-owner viewers must see fake Tohno bar during Schizophrenic Route.");
            Assert.AreEqual(52f, disguisePrimary.Value, 1e-3f);
            Assert.IsTrue(sim2.TryGetSecondaryResourceBar(shiki2, out var disguiseSecondary, isOwnerViewer: false));
            Assert.AreEqual(ResourceBarStyle.Nanaya, disguiseSecondary.Style, "Non-owner viewers must see fake Nanaya bar during Schizophrenic Route.");
            Assert.AreEqual(50f, disguiseSecondary.Value, 1e-3f);
            // Fake disguise stacks keep accumulating like normal unevolved Tohno while clamping gap below EvolutionStackDiff.
            d2.DisguiseStacks.Apply(40, 0, d2.NanayaFloor(shiki2), d2.MaxStacks, d2.EvolutionStackDiff - 2);
            Assert.Less(Math.Abs(d2.DisguiseStacks.Tohno - d2.DisguiseStacks.Nanaya(d2.NanayaFloor(shiki2), d2.MaxStacks)), d2.EvolutionStackDiff,
                "Fake disguise bars must never exceed EvolutionStackDiff.");
            var cloneDisguise = SimTest.RoundTrip(sim2);
            Assert.AreEqual(d2.DisguiseStacks.Tohno, TohnoShikiD.Of(cloneDisguise.GetUnit(shiki2.Id)).DisguiseStacks.Tohno);
            Assert.AreEqual(d2.DisguiseStacks.NanayaBase, TohnoShikiD.Of(cloneDisguise.GetUnit(shiki2.Id)).DisguiseStacks.NanayaBase);

            // Advance through Round 9 (ending Round 8 Duel cleanly) and push Nanaya to 90 (diff = 40 >= 30) -> must stay on Schizophrenic Route (no Pure Nanaya overwrite).
            for (int r = 2; r < d2.AutoEvolutionRound; r++)
            {
                if (sim2.Rounds.Duel.IsActive) sim2.EndRound(0, RoundEndReason.Forced);
                sim2.StartRound();
            }
            if (d2.VoidTrial.IsActive) d2.VoidTrial.ExitImmediate(sim2, shiki2);
            Assert.AreEqual(TohnoEvolution.None, d2.Evolution, "Schizophrenic Route must stay unevolved through Round 9.");
            d2.NanayaBaseStacks = 90;
            sim2.Step();
            Assert.AreEqual(TohnoEvolution.None, d2.Evolution, "Schizophrenic Route must allow 90 Nanaya without premature Pure Nanaya evolution.");

            // Open-arena Schizophrenia triggers naturally on Round 9, and turns off on forced evolution.
            bool triggered = false;
            for (int i = 0; i < 60 && !triggered; i++)
            {
                StepSeconds(sim2, 0.25f);
                if (d2.Schizophrenia.IsActive) triggered = true;
            }
            Assert.IsTrue(triggered, "Schizophrenia should trigger naturally while on Schizophrenic Route.");
            d2.CompleteEvolution(sim2, shiki2, TohnoEvolution.PureNanaya);
            Assert.IsFalse(d2.SchizoRouteActive);
            Assert.IsFalse(d2.Schizophrenia.IsActive, "Evolution must immediately disable active Schizophrenia.");
            Assert.IsFalse(sim2.TryGetSecondaryResourceBar(shiki2, out _), "Evolution must hide the Bloodlust bar.");

            // 3. Failing to reach 50/50 before Round 6 (even at 45/45 in Tohno stance!) resolves to Pure Nanaya on Round 6.
            var sim3 = new Simulation();
            sim3.Rounds.Enabled = true;
            var shiki3 = SpawnTohno(sim3, 0, Vector2.Zero);
            var d3 = TohnoShikiD.Of(shiki3);
            for (int r = 1; r < d3.AutoEvolutionRound; r++)
            {
                if (sim3.Rounds.Duel.IsActive) sim3.EndRound(0, RoundEndReason.Forced);
                sim3.StartRound();
                d3.TohnoStacks = 45;
                d3.NanayaBaseStacks = 45;
                d3.NanayaStance = false;
                sim3.Step();
            }
            if (sim3.Rounds.Duel.IsActive) sim3.EndRound(0, RoundEndReason.Forced);
            sim3.StartRound(); // AutoEvolutionRound (Round 10)
            Assert.IsFalse(d3.SchizoRouteActive, "Missing 50/50 before Round 6 must NOT enter Schizophrenic Route.");
            Assert.AreEqual(TohnoEvolution.PureNanaya, d3.Evolution, "Missing 50/50 by Round 6 on tie must lead into Pure Nanaya.");

            // 4. Inside Schizophrenic Route, Nanaya stacks are ONLY added by Schizophrenia visions/Void (no skill/kill/death changes).
            var sim4 = new Simulation();
            var shiki4 = SpawnTohno(sim4, 0, Vector2.Zero);
            var enemy4 = sim4.Spawn(1, new Vector2(500f, 0f), 2000f, 340f, Loadouts.Ikki);
            var d4 = TohnoShikiD.Of(shiki4);
            d4.TohnoStacks = 50;
            d4.NanayaBaseStacks = 50;
            sim4.Step();
            if (!TohnoShikiD.SchizoRouteAutoEntryEnabled)
            {
                Assert.IsFalse(d4.SchizoRouteActive);
                d4.EnterSchizoRoute(sim4, shiki4);
            }
            Assert.IsTrue(d4.SchizoRouteActive);

            int qIdx4 = SimTest.AbilityIndex<TohnoShikiQ>(shiki4);
            int nanayaRIdx4 = SimTest.AbilityIndex<NanayaR>(shiki4);
            Assert.IsTrue(sim4.Apply(shiki4, Order.Cast(qIdx4, new Vector2(300f, 0f))));
            StepSeconds(sim4, 0.45f);
            Assert.AreEqual(50, d4.NanayaStacks(shiki4), "Tohno skills must not subtract Nanaya stacks in Schizophrenic Route.");

            d4.NanayaStance = true;
            Assert.IsTrue(sim4.Apply(shiki4, Order.Cast(nanayaRIdx4, new Vector2(300f, 0f))));
            StepSeconds(sim4, 0.35f);
            Assert.AreEqual(50, d4.NanayaStacks(shiki4), "Nanaya skills must not add Nanaya stacks in Schizophrenic Route.");

            sim4.ApplyDamage(shiki4, enemy4, enemy4.MaxHealth * 2f);
            Assert.IsFalse(enemy4.IsAlive);
            Assert.AreEqual(50, d4.NanayaStacks(shiki4), "Hero kills must not add Nanaya stacks in Schizophrenic Route.");

            var killer4 = sim4.Spawn(1, new Vector2(500f, 0f), 2000f, 340f, Loadouts.Ikki);
            sim4.ApplyDamage(killer4, shiki4, shiki4.MaxHealth * 2f);
            Assert.IsFalse(shiki4.IsAlive);
            Assert.AreEqual(50, d4.NanayaStacks(shiki4), "Dying must not subtract Nanaya stacks in Schizophrenic Route.");
        }

        [Test]
        public void Chairs_ProximityAdds1StackPerSecAndEndsAfter10Stacks()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            // Spawn a temporary prop right next to Tohno so proximity triggers even without fuyuki.nav loaded.
            sim.SpawnAirborneProp(shiki, MapPropKind.Bench, new Vector2(80f, 0f), 0f, 0.05f, 0f, 0);
            var d = TohnoShikiD.Of(shiki);
            SetNanayaStacks(shiki, 55);

            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.Chairs, forceSandbox: true));
            Assert.IsTrue(((ILocalIllusionAbility)d).TryGetLocalIllusionState(shiki, out var st));
            Assert.IsTrue(st.ReplacePropsWithChairs);
            Assert.AreEqual(d.Schizophrenia.ChairProximityRadius, st.ChairDangerRadius, 1e-3f);

            StepSeconds(sim, 3.2f);
            Assert.AreEqual(58, d.NanayaStacks(shiki), "Standing next to a chair-prop should grant +1 Nanaya stack per second.");
            Assert.AreEqual(TohnoSchizoKind.Chairs, d.Schizophrenia.ActiveKind);
            Assert.IsTrue(((ILocalIllusionAbility)d).TryGetLocalIllusionState(shiki, out var midSt));
            Assert.IsTrue(midSt.HasNearestChair, "Chairs must report nearest dangerous chair for crimson highlight/thread.");
            Assert.AreEqual(80f, midSt.NearestChairPos.X, 1e-2f);
            Assert.IsTrue(midSt.HasDeathLinesTarget);

            // Stepping right past the max chair stack enters brief Aftermath climax before ending.
            int chairMax = d.Schizophrenia.ChairMaxStacks;
            StepSeconds(sim, (chairMax - 3) * d.Schizophrenia.ChairStackInterval + 0.05f);
            Assert.AreEqual(55 + chairMax, d.NanayaStacks(shiki), "Chairs vision should grant exactly ChairMaxStacks total.");
            Assert.AreEqual(TohnoSchizoKind.Chairs, d.Schizophrenia.ActiveKind, "Reaching ChairMaxStacks must enter brief Aftermath climax.");
            Assert.AreEqual(TohnoSchizoSubPhase.Aftermath, d.Schizophrenia.SubPhase);

            StepSeconds(sim, 0.7f);
            Assert.AreEqual(TohnoSchizoKind.None, d.Schizophrenia.ActiveKind, "Objects must revert back after ChairMaxStacks Aftermath.");
        }

        [Test]
        public void SchizoRouteAmbient_ExposedBetweenVisions_AndChairsCombatPauseExposed()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(180f, 0f), 2000f, 340f, Loadouts.Ikki);
            sim.SpawnAirborneProp(shiki, MapPropKind.Bench, new Vector2(80f, 0f), 0f, 0.05f, 0f, 0);
            var d = TohnoShikiD.Of(shiki);

            // Before entering 3rd route, ambient madness must NOT be exposed.
            Assert.IsFalse(((ILocalIllusionAbility)d).TryGetLocalIllusionState(shiki, out _));

            // Enter 3rd route (50/50 before R6) and raise Nanaya stacks to 80 (madness 0.60) with no active vision.
            sim.Rounds.Enabled = true;
            sim.StartRound();
            d.TohnoStacks = 50;
            d.NanayaBaseStacks = 50;
            sim.Step();
            if (!TohnoShikiD.SchizoRouteAutoEntryEnabled)
            {
                Assert.IsFalse(d.SchizoRouteActive);
                d.EnterSchizoRoute(sim, shiki);
            }
            Assert.IsTrue(d.SchizoRouteActive);
            d.ModifyNanayaStacks(shiki, 30);

            Assert.IsTrue(((ILocalIllusionAbility)d).TryGetLocalIllusionState(shiki, out var amb));
            Assert.IsFalse(amb.Active, "Ambient 3rd-route state must keep Active=false so vision-only HUD/input callers ignore it.");
            Assert.IsTrue(amb.SchizoRouteAmbient);
            Assert.AreEqual(0.60f, amb.MadnessLevel01, 1e-2f);

            // Starting Chairs and entering combat continues ticking cleanly (all visions work in combat).
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.Chairs, forceSandbox: true));
            sim.ApplyDamage(enemy, shiki, 10f);
            sim.Step();
            Assert.IsTrue(((ILocalIllusionAbility)d).TryGetLocalIllusionState(shiki, out var combatChairs));
            Assert.IsTrue(combatChairs.Active);
            Assert.IsFalse(combatChairs.ChairsCombatPaused, "Chairs must continue running in combat.");
        }

        [Test]
        public void Chairs_ProximityToBuildingChairAddsStacksEvenWithoutProps()
        {
            var nav = TestData.FuyukiNav();
            Assert.Greater(nav.Buildings.Length, 0, "Fuyuki nav must contain buildings.");
            // Pick a walkable exit point right next to a Fuyuki building wall that is far from all street props.
            Vector2 nearBuildingOnly = default;
            bool found = false;
            for (int bi = 0; bi < nav.Buildings.Length && !found; bi++)
            {
                var b = nav.Buildings[bi];
                if (b.Zone != MapNavGrid.ZoneArena || b.ExitPoints == null) continue;
                for (int ei = 0; ei < b.ExitPoints.Length; ei++)
                {
                    var pt = b.ExitPoints[ei];
                    if (b.DistanceToEdgeSq(pt, nav.Cell * 0.5f, out _) > 180f * 180f) continue;
                    bool nearProp = false;
                    for (int pi = 0; pi < nav.PropCount; pi++)
                    {
                        var pr = nav.Props[pi];
                        if (Vector2.DistanceSquared(pt, pr.Position) <= 450f * 450f) { nearProp = true; break; }
                    }
                    if (!nearProp) { nearBuildingOnly = pt; found = true; break; }
                }
            }
            Assert.IsTrue(found, "Expected a walkable Fuyuki building wall spot isolated from street props.");

            var sim = new Simulation(nav: nav);
            var shiki = SpawnTohno(sim, 0, nearBuildingOnly);
            var d = TohnoShikiD.Of(shiki);
            SetNanayaStacks(shiki, 55);

            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.Chairs, forceSandbox: true));
            StepSeconds(sim, 2.2f);
            Assert.AreEqual(57, d.NanayaStacks(shiki), "Standing next to a building-sized chair should add +1 Nanaya stack/sec.");
        }

        [Test]
        public void PhantomNanaya_QteSuccessSubtracts3_WrongKeyAndTimeoutDealDamageAndStun()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 340f, Loadouts.Ikki);
            var d = TohnoShikiD.Of(shiki);
            SetNanayaStacks(shiki, 60);

            // Success path: even while recently damaged in combat!
            shiki.LastDamagedTick = sim.Tick;
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.PhantomNanaya, ignoreAloneCheck: true));
            StepSeconds(sim, d.Schizophrenia.PhantomTelegraphDuration + 0.15f);
            Assert.AreEqual(TohnoSchizoSubPhase.FieldQte, d.Schizophrenia.SubPhase);

            Assert.IsTrue(((ILocalIllusionAbility)d).TryGetLocalIllusionState(shiki, out var qteSt));
            Assert.IsTrue(qteSt.CameraFocusActive, "Phantom Nanaya ambush must engage dramatic camera focus.");
            Assert.IsTrue(qteSt.FieldQteBlocksSkillKeys, "Phantom Nanaya QTE must intercept combat keys.");
            Assert.Greater(qteSt.DeathLinesIntensity01, 0.5f);

            var expected = d.Schizophrenia.QteExpectedKey;
            Assert.IsTrue(expected == QteKey.Q || expected == QteKey.W || expected == QteKey.E
                || expected == QteKey.D || expected == QteKey.F || expected == QteKey.R || expected == QteKey.T,
                $"Expected combat key from Q/W/E/D/F/R/T, got {expected}.");

            float hpBeforeSuccess = shiki.Health;
            Assert.IsTrue(sim.Apply(shiki, Order.QteInput(expected)));
            Assert.AreEqual(60, d.NanayaStacks(shiki), "Passing Phantom Nanaya QTE must not subtract Nanaya stacks.");
            Assert.AreEqual(hpBeforeSuccess, shiki.Health, 1e-3f, "Parrying Phantom Nanaya must deal zero damage.");
            Assert.IsFalse(shiki.IsStunned, "Parrying Phantom Nanaya must not stun Tohno.");
            Assert.AreEqual(TohnoSchizoSubPhase.Aftermath, d.Schizophrenia.SubPhase);

            // Wrong combat key path: immediately fails, adds +3 stacks, deals PhantomFailDamage and stuns!
            StepSeconds(sim, 0.85f);
            SetNanayaStacks(shiki, 60);
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.PhantomNanaya, ignoreAloneCheck: true));
            StepSeconds(sim, d.Schizophrenia.PhantomTelegraphDuration + 0.15f);
            Assert.AreEqual(TohnoSchizoSubPhase.FieldQte, d.Schizophrenia.SubPhase);

            var wrongKey = d.Schizophrenia.QteExpectedKey == QteKey.Q ? QteKey.W : QteKey.Q;
            float hpBeforeWrong = shiki.Health;
            // Inside the 0.50 s anti-misclick grace window: wrong key is cleanly absorbed without failing.
            Assert.IsTrue(sim.Apply(shiki, Order.QteInput(wrongKey)));
            Assert.AreEqual(TohnoSchizoSubPhase.FieldQte, d.Schizophrenia.SubPhase, "Wrong key during misclick grace must not fail QTE.");
            Assert.AreEqual(60, d.NanayaStacks(shiki));
            Assert.AreEqual(hpBeforeWrong, shiki.Health, 1e-3f);
            Assert.IsFalse(shiki.IsStunned);

            // Past grace window: wrong combat key punishes immediately.
            StepSeconds(sim, d.Schizophrenia.PhantomWrongKeyGraceDuration);
            Assert.IsTrue(sim.Apply(shiki, Order.QteInput(wrongKey)));
            Assert.AreEqual(63, d.NanayaStacks(shiki), "Wrong combat key after grace must fail Phantom Nanaya QTE and add 3 stacks.");
            Assert.AreEqual(hpBeforeWrong - d.Schizophrenia.PhantomFailDamage, shiki.Health, 1e-2f, "Wrong key must trigger Nanaya slash damage.");
            Assert.IsTrue(shiki.IsStunned, "Wrong key must apply Nanaya slash stun.");
            Assert.AreEqual(TohnoSchizoSubPhase.Aftermath, d.Schizophrenia.SubPhase);

            // Timeout path: also fails, adds +3 stacks, deals damage and stuns.
            StepSeconds(sim, 1.0f);
            Assert.IsFalse(shiki.IsStunned);
            SetNanayaStacks(shiki, 60);
            float hpBeforeTimeout = shiki.Health;
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.PhantomNanaya, ignoreAloneCheck: true));
            StepSeconds(sim, d.Schizophrenia.PhantomTelegraphDuration + d.Schizophrenia.PhantomQteWindow + 0.1f);
            Assert.AreEqual(63, d.NanayaStacks(shiki), "Timing out Phantom Nanaya QTE must add 3 Nanaya stacks.");
            Assert.AreEqual(hpBeforeTimeout - d.Schizophrenia.PhantomFailDamage, shiki.Health, 1e-2f, "Timeout must deal Nanaya slash damage.");
            Assert.IsTrue(shiki.IsStunned, "Timeout must apply Nanaya slash stun.");
            Assert.IsNotNull(enemy);
        }

        [Test]
        public void PhantomNanaya_At75PlusStacks_RequiresTwoDistinctKeys_AndDoublesFailDamageAndStunWithoutDoublingStacks()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, new Vector2(120f, -80f));
            var d = TohnoShikiD.Of(shiki);
            int thresh = d.Schizophrenia.PhantomDoubleMinNanayaStacks;

            // 1. Just below threshold: remains single QTE.
            SetNanayaStacks(shiki, thresh - 1);
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.PhantomNanaya, ignoreAloneCheck: true));
            Assert.IsFalse(d.Schizophrenia.QteIsDouble, "Below double threshold must remain single Phantom Nanaya QTE.");
            Assert.AreEqual(QteKey.None, d.Schizophrenia.QteExpectedKey2);
            d.Schizophrenia.Reset(sim: sim, caster: shiki);

            // 2. At threshold (75+): spawns opposite-side second Nanaya with two distinct keys, passes in reverse order, round-trips snapshot mid-QTE.
            SetNanayaStacks(shiki, thresh);
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.PhantomNanaya, ignoreAloneCheck: true));
            Assert.IsTrue(d.Schizophrenia.QteIsDouble, "At/above 75 stacks Phantom Nanaya QTE must be double.");
            var k1 = d.Schizophrenia.QteExpectedKey;
            var k2 = d.Schizophrenia.QteExpectedKey2;
            Assert.AreNotEqual(QteKey.None, k1);
            Assert.AreNotEqual(QteKey.None, k2);
            Assert.AreNotEqual(k1, k2, "Double Phantom Nanaya QTE must require two distinct keys.");

            var pos1 = d.Schizophrenia.AnchorPos;
            var pos2 = d.Schizophrenia.GetPhantomSecondaryPos(shiki);
            Assert.AreEqual(shiki.Position.X, (pos1.X + pos2.X) * 0.5f, 1e-2f, "Second Nanaya must spawn on exact opposite side (X).");
            Assert.AreEqual(shiki.Position.Y, (pos1.Y + pos2.Y) * 0.5f, 1e-2f, "Second Nanaya must spawn on exact opposite side (Y).");

            StepSeconds(sim, d.Schizophrenia.PhantomTelegraphDuration + 0.15f);
            Assert.AreEqual(TohnoSchizoSubPhase.FieldQte, d.Schizophrenia.SubPhase);
            Assert.IsTrue(((ILocalIllusionAbility)d).TryGetLocalIllusionState(shiki, out var dualSt));
            Assert.AreEqual(k1, dualSt.FieldQteExpectedKey);
            Assert.AreEqual(k2, dualSt.FieldQteExpectedKey2);
            Assert.IsTrue(dualSt.FieldQteHasWorldAnchor2);
            Assert.IsFalse(dualSt.FieldQteKey1Done);
            Assert.IsFalse(dualSt.FieldQteKey2Done);

            // Press key 2 first -> partial parry, QTE stays open for key 1.
            float hpBeforeWin = shiki.Health;
            Assert.IsTrue(sim.Apply(shiki, Order.QteInput(k2)));
            Assert.IsTrue(d.Schizophrenia.QteKey2Done);
            Assert.IsFalse(d.Schizophrenia.QteKey1Done);
            Assert.AreEqual(TohnoSchizoSubPhase.FieldQte, d.Schizophrenia.SubPhase, "Pressing only 1 of 2 keys must keep Double QTE open.");
            bool sawPartialCue = false;
            for (int i = 0; i < sim.Events.Count; i++)
                if (sim.Events[i].Kind == SimEventKind.AbilityCue && sim.Events[i].SecondaryId == TohnoShikiD.CueSchizoQtePartialWin)
                    sawPartialCue = true;
            Assert.IsTrue(sawPartialCue, "First parry in Double QTE must emit CueSchizoQtePartialWin.");

            // Snapshot round-trip mid-partial-parry must preserve all dual QTE fields cleanly.
            StepSeconds(sim, 0.10f);
            var restored = SimTest.RoundTrip(sim);
            var rShiki = restored.GetUnit(shiki.Id);
            var rD = TohnoShikiD.Of(rShiki);
            Assert.IsTrue(rD.Schizophrenia.QteIsDouble);
            Assert.AreEqual(k1, rD.Schizophrenia.QteExpectedKey);
            Assert.AreEqual(k2, rD.Schizophrenia.QteExpectedKey2);
            Assert.IsFalse(rD.Schizophrenia.QteKey1Done);
            Assert.IsTrue(rD.Schizophrenia.QteKey2Done);
            Assert.Greater(rD.Schizophrenia.SecondaryAccum, 0.05f);

            // Duplicate press of already-parried k2 must be absorbed cleanly without failing.
            Assert.IsTrue(sim.Apply(shiki, Order.QteInput(k2)));
            Assert.AreEqual(TohnoSchizoSubPhase.FieldQte, d.Schizophrenia.SubPhase);

            // Press remaining key 1 -> completes Double QTE cleanly with zero penalty.
            Assert.IsTrue(sim.Apply(shiki, Order.QteInput(k1)));
            Assert.AreEqual(TohnoSchizoSubPhase.Aftermath, d.Schizophrenia.SubPhase);
            Assert.IsTrue(d.Schizophrenia.QteKey1Done && d.Schizophrenia.QteKey2Done);
            Assert.AreEqual(thresh, d.NanayaStacks(shiki));
            Assert.AreEqual(hpBeforeWin, shiki.Health, 1e-3f);
            Assert.IsFalse(shiki.IsStunned);

            // 3. Wrong key fail on Double QTE: 2x damage, 2x stun, but 1x Nanaya stacks!
            StepSeconds(sim, d.Schizophrenia.PhantomAftermathDuration + 0.1f);
            SetNanayaStacks(shiki, thresh);
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.PhantomNanaya, ignoreAloneCheck: true));
            StepSeconds(sim, d.Schizophrenia.PhantomTelegraphDuration + 0.15f);
            QteKey wrong = QteKey.Q;
            foreach (var cand in new[] { QteKey.Q, QteKey.W, QteKey.E, QteKey.D, QteKey.F, QteKey.R, QteKey.T })
                if (cand != d.Schizophrenia.QteExpectedKey && cand != d.Schizophrenia.QteExpectedKey2) { wrong = cand; break; }
            float hpBeforeWrong = shiki.Health;
            // Inside 0.50 s misclick grace: wrong key on Double QTE is forgiven without failing.
            Assert.IsTrue(sim.Apply(shiki, Order.QteInput(wrong)));
            Assert.AreEqual(TohnoSchizoSubPhase.FieldQte, d.Schizophrenia.SubPhase, "Wrong key during Double QTE misclick grace must not fail.");
            Assert.AreEqual(hpBeforeWrong, shiki.Health, 1e-3f);
            Assert.IsFalse(shiki.IsStunned);

            // Past grace window: wrong key fails with 2x damage & 2x stun, 1x stacks.
            StepSeconds(sim, d.Schizophrenia.PhantomWrongKeyGraceDuration);
            Assert.IsTrue(sim.Apply(shiki, Order.QteInput(wrong)));
            Assert.AreEqual(thresh + d.Schizophrenia.PhantomPenaltyStacks, d.NanayaStacks(shiki),
                "Double QTE failure must NOT double Nanaya stack penalty.");
            Assert.AreEqual(hpBeforeWrong - d.Schizophrenia.PhantomFailDamage * 2f, shiki.Health, 1e-2f,
                "Double QTE wrong-key failure must deal 2x fail damage.");
            var stunWrong = shiki.FindModifier<StunModifier>();
            Assert.IsNotNull(stunWrong, "Double QTE wrong-key failure must stun.");
            Assert.AreEqual(d.Schizophrenia.PhantomFailStunDuration * 2f, stunWrong.Remaining, 0.03f,
                "Double QTE wrong-key failure must apply 2x stun duration.");

            // 4. Timeout after parrying only 1 of 2 keys: still full 2x damage & 2x stun, 1x Nanaya stacks!
            StepSeconds(sim, d.Schizophrenia.PhantomFailStunDuration * 2f + 0.25f);
            Assert.IsFalse(shiki.IsStunned);
            SetNanayaStacks(shiki, thresh + 5);
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.PhantomNanaya, ignoreAloneCheck: true));
            StepSeconds(sim, d.Schizophrenia.PhantomTelegraphDuration + 0.15f);
            Assert.IsTrue(sim.Apply(shiki, Order.QteInput(d.Schizophrenia.QteExpectedKey)));
            float hpBeforeTimeout = shiki.Health;
            StepSeconds(sim, d.Schizophrenia.PhantomDoubleQteWindow + 0.1f);
            Assert.AreEqual(thresh + 5 + d.Schizophrenia.PhantomPenaltyStacks, d.NanayaStacks(shiki),
                "Double QTE timeout must NOT double Nanaya stack penalty.");
            Assert.AreEqual(hpBeforeTimeout - d.Schizophrenia.PhantomFailDamage * 2f, shiki.Health, 1e-2f,
                "Double QTE timeout must deal 2x fail damage.");
            var stunTimeout = shiki.FindModifier<StunModifier>();
            Assert.IsNotNull(stunTimeout, "Double QTE timeout must stun.");
            Assert.Greater(stunTimeout.Remaining, d.Schizophrenia.PhantomFailStunDuration * 1.5f,
                "Double QTE timeout must apply 2x stun duration.");
        }

        [Test]
        public void Heartbeat_StandingStillAloneCalmsAndRemovesStacks_CrowdedDoesNot()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var ally = sim.Spawn(0, new Vector2(200f, 0f), 2000f, 340f, Loadouts.Ikki);
            var d = TohnoShikiD.Of(shiki);
            SetNanayaStacks(shiki, 60);

            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.Heartbeat, forceSandbox: true));
            StepSeconds(sim, 2.0f);
            Assert.AreEqual(0f, d.Schizophrenia.Accumulator, 1e-3f, "Standing near an ally must not calm Heartbeat.");
            Assert.IsTrue(((ILocalIllusionAbility)d).TryGetLocalIllusionState(shiki, out var st));
            Assert.Greater(st.AudioMuffle01, 0.8f, "Audio should be heavily muffled while Heartbeat is active.");

            // Move ally far away so Tohno is isolated and standing still.
            ally.Position = new Vector2(1500f, 0f);
            StepSeconds(sim, d.Schizophrenia.HeartbeatCalmDuration + 0.25f);
            Assert.AreEqual(60, d.NanayaStacks(shiki), "Calming Heartbeat while isolated and still must dispel cleanly without subtracting Nanaya stacks.");
            Assert.AreEqual(TohnoSchizoKind.None, d.Schizophrenia.ActiveKind);
        }

        [Test]
        public void FakeGank_IgnoreRewardsMinus3_HittingPhantomBaitsForPlus4_MissingOrUtilityDoesNot()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            sim.Spawn(1, new Vector2(1600f, 0f), 2000f, 340f, Loadouts.Ikki);
            var d = TohnoShikiD.Of(shiki);
            int qIdx = shiki.abilities.IndexOf(TohnoShikiQ.Of(shiki));
            int wIdx = shiki.abilities.IndexOf(TohnoShikiW.Of(shiki));
            int eyesIdx = shiki.abilities.IndexOf(TohnoShikiCombo.Of(shiki));
            int nanayaRIdx = shiki.abilities.IndexOf(NanayaR.Of(shiki));
            SetNanayaStacks(shiki, 60);

            // 1. Ignore path -> dispels cleanly with 0 stack change.
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.FakeGank, forceSandbox: true));
            Assert.IsTrue(((ILocalIllusionAbility)d).TryGetLocalIllusionState(shiki, out var st));
            Assert.IsTrue(st.HasPhantomMinimap, "Fake Gank must publish a phantom enemy blip on minimap.");
            Assert.IsTrue(st.HasPhantomUnit, "Fake Gank must publish a phantom enemy overhead HP bar target.");
            Assert.GreaterOrEqual(st.PhantomMimicUnitId, 0, "Fake Gank must mimic a live enemy unit for its HP bar.");

            StepSeconds(sim, 4.5f);
            Assert.AreEqual(60, d.NanayaStacks(shiki), "Ignoring Fake Gank until dissolve must not subtract Nanaya stacks.");

            // 2. Simply casting a skill away from the phantom (or toggling Mystic Eyes) must NOT bait Fake Gank.
            StepSeconds(sim, 1.0f);
            SetNanayaStacks(shiki, 60);
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.FakeGank, forceSandbox: true));
            StepSeconds(sim, 0.25f);
            var toPhantom = Vector2.Normalize(d.Schizophrenia.AnchorPos - shiki.Position);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(qIdx, shiki.Position - toPhantom * 350f)));
            Assert.IsFalse(d.Schizophrenia.FakeGankBaited, "Merely starting a skill cast must not bait Fake Gank.");
            StepSeconds(sim, 0.55f);
            Assert.AreEqual(TohnoSchizoKind.FakeGank, d.Schizophrenia.ActiveKind);
            Assert.IsFalse(d.Schizophrenia.FakeGankBaited, "Dashing/cleaving away from the phantom must not bait Fake Gank.");
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(eyesIdx, shiki.Position)));
            StepSeconds(sim, 0.20f);
            Assert.IsFalse(d.Schizophrenia.FakeGankBaited, "Opening Mystic Eyes must not bait Fake Gank.");
            TohnoShikiCombo.Of(shiki).PutGlassesOn(sim, shiki, startCooldown: false);
            TohnoShikiCombo.Of(shiki).ResetSnapshotState();

            // 3. Hitting the phantom with Tohno Q (dash/cleave) -> +4 bait stacks (no skill-cast Nanaya delta in Schizo route).
            d.Schizophrenia.Reset(sim: sim, caster: shiki, resetRoundFlags: false);
            shiki.Position = Vector2.Zero;
            TohnoShikiQ.Of(shiki).CooldownRemaining = 0f;
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.FakeGank, forceSandbox: true));
            for (int t = 0; t < 180 && Vector2.Distance(shiki.Position, d.Schizophrenia.AnchorPos) > 420f; t++)
                sim.Step();
            SetNanayaStacks(shiki, 60);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(qIdx, d.Schizophrenia.AnchorPos)));
            Assert.IsFalse(d.Schizophrenia.FakeGankBaited, "Cast windup alone must not bait Fake Gank before the attack lands.");
            StepSeconds(sim, 0.50f);
            Assert.IsTrue(d.Schizophrenia.FakeGankBaited, "Connecting Tohno Q into the phantom must register as baited.");
            Assert.AreEqual(TohnoSchizoSubPhase.Aftermath, d.Schizophrenia.SubPhase);
            Assert.AreEqual(60 + d.Schizophrenia.FakeGankBaitPenaltyStacks, d.NanayaStacks(shiki), "Hitting Fake Gank in Schizo route must add only the +4 bait penalty.");

            // 4a. Projectile miss (Nanaya R away) must NOT bait Fake Gank.
            d.Schizophrenia.Reset(sim: sim, caster: shiki, resetRoundFlags: false);
            shiki.Position = Vector2.Zero;
            d.NanayaStance = true;
            NanayaR.Of(shiki).CooldownRemaining = 0f;
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.FakeGank, forceSandbox: true));
            for (int t = 0; t < 150 && Vector2.Distance(shiki.Position, d.Schizophrenia.AnchorPos) > 750f; t++)
                sim.Step();
            var toPhantomR = Vector2.Normalize(d.Schizophrenia.AnchorPos - shiki.Position);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(nanayaRIdx, shiki.Position - toPhantomR * 500f)));
            StepSeconds(sim, 0.55f);
            Assert.IsFalse(d.Schizophrenia.FakeGankBaited, "Throwing Nanaya R away from the phantom must not bait Fake Gank.");

            // 4b. Projectile hit (Nanaya R at phantom) MUST bait (+4 only, no skill-cast Nanaya delta in Schizo route).
            d.Schizophrenia.Reset(sim: sim, caster: shiki, resetRoundFlags: false);
            shiki.Position = Vector2.Zero;
            NanayaR.Of(shiki).CooldownRemaining = 0f;
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.FakeGank, forceSandbox: true));
            for (int t = 0; t < 150 && Vector2.Distance(shiki.Position, d.Schizophrenia.AnchorPos) > 700f; t++)
                sim.Step();
            SetNanayaStacks(shiki, 60);
            Assert.AreEqual(TohnoSchizoSubPhase.Active, d.Schizophrenia.SubPhase);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(nanayaRIdx, d.Schizophrenia.AnchorPos)));
            StepSeconds(sim, 0.70f);
            Assert.IsTrue(d.Schizophrenia.FakeGankBaited, "Connecting Nanaya R knife into the phantom must bait Fake Gank.");
            Assert.AreEqual(60 + d.Schizophrenia.FakeGankBaitPenaltyStacks, d.NanayaStacks(shiki), "Hitting Fake Gank with Nanaya R in Schizo route must add only the +4 bait penalty.");

            // 5. Close AoE test (Tohno W): hitting the approaching phantom baits Fake Gank.
            d.Schizophrenia.Reset(sim: sim, caster: shiki, resetRoundFlags: false);
            shiki.Position = Vector2.Zero;
            d.NanayaStance = false;
            TohnoShikiW.Of(shiki).CooldownRemaining = 0f;
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.FakeGank, forceSandbox: true));
            for (int t = 0; t < 240 && Vector2.Distance(shiki.Position, d.Schizophrenia.AnchorPos) > 220f; t++)
                sim.Step();
            SetNanayaStacks(shiki, 60);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(wIdx, d.Schizophrenia.AnchorPos)));
            StepSeconds(sim, 0.40f);
            Assert.IsTrue(d.Schizophrenia.FakeGankBaited, "Connecting Tohno W slashes into the phantom must bait Fake Gank.");
            Assert.AreEqual(60 + d.Schizophrenia.FakeGankBaitPenaltyStacks, d.NanayaStacks(shiki), "Hitting Fake Gank with Tohno W in Schizo route must add only the +4 bait penalty.");

            // On Fuyuki nav: Fake Gank spawns on a walkable point (never inside buildings) and navigates without clipping into walls.
            var nav = TestData.FuyukiNav();
            var navSim = new Simulation(nav: nav);
            var streetPos = nav.NearestFree(new Vector2(-1450f, -150f), MapNavGrid.ZoneArena);
            var shikiNav = SpawnTohno(navSim, 0, streetPos);
            navSim.Spawn(1, nav.NearestFree(new Vector2(1800f, 0f), MapNavGrid.ZoneArena), 2000f, 340f, Loadouts.Ikki);
            var dNav = TohnoShikiD.Of(shikiNav);
            SetNanayaStacks(shikiNav, 60);
            Assert.IsTrue(dNav.Schizophrenia.TryStartVision(navSim, shikiNav, dNav, TohnoSchizoKind.FakeGank, forceSandbox: true));
            Assert.IsTrue(nav.IsWalkablePoint(dNav.Schizophrenia.AnchorPos.X, dNav.Schizophrenia.AnchorPos.Y),
                "Fake Gank spawn on Fuyuki must be walkable.");
            bool enteredTelegraph = false;
            for (int t = 0; t < 360 && dNav.Schizophrenia.ActiveKind == TohnoSchizoKind.FakeGank; t++)
            {
                navSim.Step();
                if (dNav.Schizophrenia.SubPhase == TohnoSchizoSubPhase.Active)
                    Assert.IsTrue(nav.IsWalkablePoint(dNav.Schizophrenia.AnchorPos.X, dNav.Schizophrenia.AnchorPos.Y),
                        "Fake Gank approach must stay on walkable nav terrain and never phase through buildings.");
                if (dNav.Schizophrenia.SubPhase == TohnoSchizoSubPhase.Telegraph)
                    enteredTelegraph = true;
            }
            Assert.IsTrue(enteredTelegraph, "Fake Gank on Fuyuki nav must reach clear line-of-sight engage telegraph.");
        }

        [Test]
        public void AllyParanoia_DisguisesAllyHostileAndRewardsSteppingAway()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var ally = sim.Spawn(0, new Vector2(250f, 0f), 2000f, 340f, Loadouts.Ikki);
            var d = TohnoShikiD.Of(shiki);
            SetNanayaStacks(shiki, 60);

            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.AllyParanoia, forceSandbox: true));
            Assert.IsTrue(((ILocalIllusionAbility)d).TryGetLocalIllusionState(shiki, out var st));
            Assert.AreEqual(ally.Id, st.HostileDisguiseUnitId);
            Assert.IsTrue(st.CursorPullActive, "Ally Paranoia must pull Tohno's cursor toward the disguised ally.");
            Assert.Greater(st.DeathLinesIntensity01, 0.5f, "Ally Paranoia must intensify screen Lines of Death.");
            Assert.IsTrue(st.HasDeathLinesTarget, "Ally Paranoia must anchor Lines of Death onto the disguised ally.");

            StepSeconds(sim, d.Schizophrenia.AllyParanoiaTickInterval + 0.1f);
            Assert.AreEqual(61, d.NanayaStacks(shiki), "Staying close to disguised ally should add +1 stack.");

            // Move away past safe radius and hold for calm duration.
            ally.Position = new Vector2(900f, 0f);
            StepSeconds(sim, d.Schizophrenia.AllyParanoiaCalmNeed + 0.2f);
            Assert.AreEqual(61, d.NanayaStacks(shiki), "Breaking distance from ally must dispel paranoia without subtracting Nanaya stacks.");
            Assert.AreEqual(TohnoSchizoKind.None, d.Schizophrenia.ActiveKind);
        }

        [Test]
        public void SnapshotRoundTrip_PreservesSchizophreniaStateExactly()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, new Vector2(120f, -80f));
            sim.Spawn(1, new Vector2(1800f, 0f), 2000f, 340f, Loadouts.Ikki);
            var d = TohnoShikiD.Of(shiki);
            SetNanayaStacks(shiki, 72);

            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.FakeGank, forceSandbox: true));
            StepSeconds(sim, 0.35f);

            var clone = SimTest.RoundTrip(sim);
            var cd = TohnoShikiD.Of(clone.GetUnit(shiki.Id));

            Assert.AreEqual(d.Schizophrenia.ActiveKind, cd.Schizophrenia.ActiveKind);
            Assert.AreEqual(d.Schizophrenia.SubPhase, cd.Schizophrenia.SubPhase);
            Assert.AreEqual(d.Schizophrenia.TargetUnitId, cd.Schizophrenia.TargetUnitId);
            Assert.AreEqual(d.Schizophrenia.FakeGankInSight, cd.Schizophrenia.FakeGankInSight);
            Assert.AreEqual(d.Schizophrenia.FakeGankFacing.X, cd.Schizophrenia.FakeGankFacing.X, 1e-4f);
            Assert.AreEqual(d.Schizophrenia.FakeGankFacing.Y, cd.Schizophrenia.FakeGankFacing.Y, 1e-4f);
            Assert.AreEqual(d.Schizophrenia.Elapsed, cd.Schizophrenia.Elapsed, 1e-4f);
            Assert.AreEqual(d.Schizophrenia.Duration, cd.Schizophrenia.Duration, 1e-4f);
        }

        [Test]
        public void SkillObsession_GraceForgivesClicks_PostGraceBlocksAndPenalizes_ResistRewards_DamageAborts_AndSnapshotRoundTrips()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(900f, 0f), 2000f, 340f, Loadouts.Ikki);
            var d = TohnoShikiD.Of(shiki);
            int dIndex = SimTest.AbilityIndex<TohnoShikiD>(shiki);
            int qIndex = SimTest.AbilityIndex<TohnoShikiQ>(shiki);
            SetNanayaStacks(shiki, 60);

            // 1. Start vision -> Telegraph (1.0 s anti-misclick grace): icons replaced with D immediately, clicks forgiven.
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.SkillObsession, forceSandbox: true));
            Assert.AreEqual(TohnoSchizoKind.SkillObsession, d.Schizophrenia.ActiveKind);
            Assert.AreEqual(TohnoSchizoSubPhase.Telegraph, d.Schizophrenia.SubPhase);

            Assert.IsTrue(((ILocalIllusionAbility)d).TryGetLocalIllusionState(shiki, out var graceIll));
            Assert.AreEqual(dIndex, graceIll.ReplaceSkillIconsAbilityIndex, "All skill icons must be replaced by D during grace.");
            Assert.IsTrue(graceIll.SkillPressGraceActive);
            Assert.IsFalse(graceIll.ForbidSkillPressActive);

            // Snapshot round-trip during grace preserves SkillObsession state.
            var snapClone = SimTest.RoundTrip(sim);
            var cloneD = TohnoShikiD.Of(snapClone.GetUnit(shiki.Id));
            Assert.AreEqual(TohnoSchizoKind.SkillObsession, cloneD.Schizophrenia.ActiveKind);
            Assert.AreEqual(TohnoSchizoSubPhase.Telegraph, cloneD.Schizophrenia.SubPhase);

            // Clicking D during the 1.0 s grace must work normally without punishing or cancelling the event.
            bool stanceBefore = d.NanayaStance;
            StepSeconds(sim, d.Schizophrenia.SkillObsessionGraceDuration * 0.45f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(dIndex, shiki.Position)));
            Assert.AreNotEqual(stanceBefore, d.NanayaStance, "D toggle inside 1 s grace must execute normally.");
            Assert.AreEqual(60, d.NanayaStacks(shiki), "Clicking inside 1 s grace must not add penalty stacks.");
            Assert.AreEqual(TohnoSchizoKind.SkillObsession, d.Schizophrenia.ActiveKind);

            // 2. Advance past the 1.0 s grace into Active (forbidden window): pressing a skill is intercepted and penalizes.
            StepSeconds(sim, d.Schizophrenia.SkillObsessionGraceDuration * 0.65f);
            Assert.AreEqual(TohnoSchizoSubPhase.Active, d.Schizophrenia.SubPhase);
            Assert.IsTrue(((ILocalIllusionAbility)d).TryGetLocalIllusionState(shiki, out var forbidIll));
            Assert.AreEqual(dIndex, forbidIll.ReplaceSkillIconsAbilityIndex);
            Assert.IsFalse(forbidIll.SkillPressGraceActive);
            Assert.IsTrue(forbidIll.ForbidSkillPressActive);

            var q = TohnoShikiQ.Of(shiki);
            int beforeFailStacks = d.NanayaStacks(shiki);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(qIndex, new Vector2(400f, 0f))));
            Assert.IsNull(shiki.Dash, "Intercepted skill during forbidden window must not cast.");
            Assert.AreEqual(0f, q.CooldownRemaining, 1e-4f, "Intercepted skill must not consume cooldown.");
            Assert.AreEqual(beforeFailStacks + d.Schizophrenia.SkillObsessionPenaltyStacks, d.NanayaStacks(shiki),
                "Pressing a skill after grace must add penalty Nanaya stacks.");
            Assert.AreEqual(TohnoSchizoSubPhase.Aftermath, d.Schizophrenia.SubPhase);

            StepSeconds(sim, 0.70f);
            Assert.AreEqual(TohnoSchizoKind.None, d.Schizophrenia.ActiveKind);

            // 2b. Using an item during grace succeeds without penalty; using an item after grace is intercepted and penalizes.
            Assert.IsTrue(sim.TryAddItem(shiki, ItemId.GuardCharm, preferMain: true));
            int itemSlot = shiki.FindItemSlot(ItemId.GuardCharm);
            Assert.GreaterOrEqual(itemSlot, 0);
            SetNanayaStacks(shiki, 60);
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.SkillObsession, forceSandbox: true));
            StepSeconds(sim, d.Schizophrenia.SkillObsessionGraceDuration + 0.25f);
            Assert.AreEqual(TohnoSchizoSubPhase.Active, d.Schizophrenia.SubPhase);

            int chargesBefore = shiki.Inventory[itemSlot].Charges;
            int stacksBeforeItemFail = d.NanayaStacks(shiki);
            Assert.IsTrue(sim.Apply(shiki, Order.UseItem(itemSlot, shiki.Position)));
            Assert.AreEqual(chargesBefore, shiki.Inventory[itemSlot].Charges, "Intercepted item during forbidden window must not be consumed.");
            Assert.AreEqual(0f, shiki.Inventory[itemSlot].CooldownRemaining, 1e-4f, "Intercepted item must not enter cooldown.");
            Assert.AreEqual(stacksBeforeItemFail + d.Schizophrenia.SkillObsessionPenaltyStacks, d.NanayaStacks(shiki),
                "Pressing an item after grace must add penalty Nanaya stacks.");
            Assert.AreEqual(TohnoSchizoSubPhase.Aftermath, d.Schizophrenia.SubPhase);

            StepSeconds(sim, 0.70f);
            Assert.AreEqual(TohnoSchizoKind.None, d.Schizophrenia.ActiveKind);

            // Using an item inside the 1.0 s grace must still execute normally without penalizing.
            SetNanayaStacks(shiki, 60);
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.SkillObsession, forceSandbox: true));
            StepSeconds(sim, d.Schizophrenia.SkillObsessionGraceDuration * 0.4f);
            Assert.IsTrue(sim.Apply(shiki, Order.UseItem(itemSlot, shiki.Position)));
            Assert.AreEqual(60, d.NanayaStacks(shiki), "Using an item during 1 s grace must not add penalty stacks.");
            Assert.AreEqual(TohnoSchizoKind.SkillObsession, d.Schizophrenia.ActiveKind);
            d.Schizophrenia.Reset(sim: sim, caster: shiki);

            // 3. Resisting for full Active duration dispels cleanly without subtracting Nanaya stacks and clears icon disguise.
            SetNanayaStacks(shiki, 65);
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.SkillObsession, forceSandbox: true));
            StepSeconds(sim, d.Schizophrenia.SkillObsessionGraceDuration + d.Schizophrenia.SkillObsessionActiveDuration + 0.10f);
            Assert.AreEqual(65, d.NanayaStacks(shiki),
                "Resisting until the end must not subtract Nanaya stacks.");
            Assert.AreEqual(TohnoSchizoSubPhase.Aftermath, d.Schizophrenia.SubPhase);
            Assert.IsTrue(((ILocalIllusionAbility)d).TryGetLocalIllusionState(shiki, out var afterIll));
            Assert.AreEqual(-1, afterIll.ReplaceSkillIconsAbilityIndex, "Icons must restore in Aftermath.");

            StepSeconds(sim, 0.55f);
            Assert.AreEqual(TohnoSchizoKind.None, d.Schizophrenia.ActiveKind);

            // 4. Taking enemy damage during Active does NOT abort SkillObsession (all visions stay active in combat).
            SetNanayaStacks(shiki, 65);
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.SkillObsession, forceSandbox: true));
            StepSeconds(sim, d.Schizophrenia.SkillObsessionGraceDuration + 0.25f);
            Assert.AreEqual(TohnoSchizoSubPhase.Active, d.Schizophrenia.SubPhase);
            sim.ApplyDamage(enemy, shiki, 50f);
            StepSeconds(sim, 0.05f);
            Assert.AreEqual(TohnoSchizoKind.SkillObsession, d.Schizophrenia.ActiveKind, "Taking damage must not abort SkillObsession.");
        }

        [Test]
        public void MirrorControls_Requires80Stacks_Warns1s_InvertsMoveAndAttackMove_DamageAborts_AndSnapshotRoundTrips()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, new Vector2(100f, 50f));
            var enemy = sim.Spawn(1, new Vector2(1400f, 50f), 2000f, 340f, Loadouts.Ikki);
            var d = TohnoShikiD.Of(shiki);

            // 1. Below 80 Nanaya stacks -> non-sandbox trigger must be rejected.
            SetNanayaStacks(shiki, d.Schizophrenia.MirrorControlsMinNanayaStacks - 1);
            Assert.IsFalse(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.MirrorControls, forceSandbox: false),
                "MirrorControls must require >= 80 Nanaya stacks outside sandbox.");

            // 2. At >= 80 Nanaya stacks -> starts in 1.0 s Telegraph warning (movement NOT inverted yet).
            SetNanayaStacks(shiki, d.Schizophrenia.MirrorControlsMinNanayaStacks);
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.MirrorControls, forceSandbox: false));
            Assert.AreEqual(TohnoSchizoKind.MirrorControls, d.Schizophrenia.ActiveKind);
            Assert.AreEqual(TohnoSchizoSubPhase.Telegraph, d.Schizophrenia.SubPhase);

            Assert.IsTrue(((ILocalIllusionAbility)d).TryGetLocalIllusionState(shiki, out var warnIll));
            Assert.IsTrue(warnIll.MirrorMoveWarnActive);
            Assert.IsFalse(warnIll.MirrorMoveActive);
            Assert.Greater(warnIll.ChromaticShift01, 0.1f);

            var forwardTarget = shiki.Position + new Vector2(400f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.Move(forwardTarget)));
            Assert.IsTrue(shiki.MoveTarget.HasValue);
            Assert.Greater(shiki.MoveTarget.Value.X, shiki.Position.X, "Movement during 1 s warning must NOT be inverted yet.");

            // 3. After 1.0 s warning -> Active (3.5 s): Move and ground AttackMove reflect across hero position.
            StepSeconds(sim, d.Schizophrenia.MirrorControlsWarnDuration + 0.05f);
            Assert.AreEqual(TohnoSchizoSubPhase.Active, d.Schizophrenia.SubPhase);
            Assert.IsTrue(((ILocalIllusionAbility)d).TryGetLocalIllusionState(shiki, out var activeIll));
            Assert.IsFalse(activeIll.MirrorMoveWarnActive);
            Assert.IsTrue(activeIll.MirrorMoveActive);
            Assert.GreaterOrEqual(activeIll.ChromaticShift01, 0.99f);

            // Snapshot round-trip preserves MirrorControls Active state.
            var clone = SimTest.RoundTrip(sim);
            var cloneD = TohnoShikiD.Of(clone.GetUnit(shiki.Id));
            Assert.AreEqual(TohnoSchizoKind.MirrorControls, cloneD.Schizophrenia.ActiveKind);
            Assert.AreEqual(TohnoSchizoSubPhase.Active, cloneD.Schizophrenia.SubPhase);

            var posBeforeMove = shiki.Position;
            var clickEast = posBeforeMove + new Vector2(300f, 120f);
            Assert.IsTrue(sim.Apply(shiki, Order.Move(clickEast)));
            Assert.IsTrue(shiki.MoveTarget.HasValue);
            Assert.AreEqual(posBeforeMove.X - 300f, shiki.MoveTarget.Value.X, 1e-2f, "RMB move X must reflect across caster position.");
            Assert.AreEqual(posBeforeMove.Y - 120f, shiki.MoveTarget.Value.Y, 1e-2f, "RMB move Y must reflect across caster position.");

            var clickNorth = shiki.Position + new Vector2(0f, 250f);
            Assert.IsTrue(sim.Apply(shiki, Order.AttackMove(clickNorth)));
            Assert.IsTrue(shiki.MoveTarget.HasValue);
            Assert.Less(shiki.MoveTarget.Value.Y, shiki.Position.Y, "Ground AttackMove must also reflect during MirrorControls.");

            // 3b. Directional skill casts (TohnoShikiQ dash, NanayaR knife) & point items (BlinkDagger) also reflect 180 deg!
            int qIdx = SimTest.AbilityIndex<TohnoShikiQ>(shiki);
            var qStartPos = shiki.Position;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(qIdx, qStartPos + new Vector2(450f, 0f))));
            StepSeconds(sim, 0.70f);
            Assert.Less(shiki.Position.X, qStartPos.X - 80f, "Point-targeted TohnoShikiQ aimed East must dash West during MirrorControls.");

            d.NanayaStance = true;
            int rIdx = SimTest.AbilityIndex<TohnoShikiR>(shiki);
            var rStartPos = shiki.Position;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(rIdx, rStartPos + new Vector2(450f, 0f))));
            StepSeconds(sim, NanayaR.Of(shiki).CastTime + 0.05f);
            bool foundWestKnife = false;
            for (int pi = 0; pi < sim.Projectiles.Count; pi++)
                if (sim.Projectiles[pi].SourceId == shiki.Id && sim.Projectiles[pi].Direction.X < -0.5f)
                { foundWestKnife = true; break; }
            Assert.IsTrue(foundWestKnife, "Directional NanayaR aimed East must fire West during MirrorControls.");
            StepSeconds(sim, 0.50f);
            d.NanayaStance = false;

            Assert.IsTrue(sim.TryAddItem(shiki, ItemId.BlinkDagger, preferMain: true));
            int blinkSlot = shiki.FindItemSlot(ItemId.BlinkDagger);
            var blinkStartPos = shiki.Position;
            Assert.IsTrue(sim.Apply(shiki, Order.UseItem(blinkSlot, blinkStartPos + new Vector2(500f, 0f))));
            Assert.Less(shiki.Position.X, blinkStartPos.X - 100f, "Point-targeted BlinkDagger aimed East must blink West during MirrorControls.");

            // 4. Finishes cleanly with zero Nanaya stack change after 3.5 s + aftermath.
            int stacksBeforeEnd = d.NanayaStacks(shiki);
            StepSeconds(sim, d.Schizophrenia.MirrorControlsActiveDuration + 0.50f);
            Assert.AreEqual(TohnoSchizoKind.None, d.Schizophrenia.ActiveKind);
            Assert.AreEqual(stacksBeforeEnd, d.NanayaStacks(shiki), "MirrorControls must not add or subtract stacks by itself.");

            // 5. Taking enemy damage during Active does NOT abort MirrorControls (all visions run in combat).
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.MirrorControls, forceSandbox: true));
            StepSeconds(sim, d.Schizophrenia.MirrorControlsWarnDuration + 0.20f);
            Assert.AreEqual(TohnoSchizoSubPhase.Active, d.Schizophrenia.SubPhase);
            sim.ApplyDamage(enemy, shiki, 50f);
            StepSeconds(sim, 0.05f);
            Assert.AreEqual(TohnoSchizoKind.MirrorControls, d.Schizophrenia.ActiveKind, "Taking damage must not abort MirrorControls.");
        }

        [Test]
        public void RoundCameraFlip_SilhouetteGaze_MansionFlashback_CombatProc_AndBigBobAt60()
        {
            var nav = TestData.FuyukiNav();
            var sim = new Simulation(nav: nav);
            sim.Rounds.Enabled = true;
            var shiki = SpawnTohno(sim, 0, new Vector2(100f, 50f));
            var enemy = sim.Spawn(1, new Vector2(520f, 50f), 2000f, 340f, Loadouts.Ikki);
            var d = TohnoShikiD.Of(shiki);
            sim.StartRound();
            Assert.AreEqual(60, d.Schizophrenia.BigBobMinNanayaStacks, "Invisible Big Bob must always start from 60 Nanaya stacks.");

            // 1. Visions proc even in combat once on Schizophrenic Route (50/50).
            d.TohnoStacks = 50;
            d.NanayaBaseStacks = 50;
            sim.Step();
            if (!TohnoShikiD.SchizoRouteAutoEntryEnabled)
            {
                Assert.IsFalse(d.SchizoRouteActive);
                d.EnterSchizoRoute(sim, shiki);
            }
            Assert.IsTrue(d.SchizoRouteActive);
            sim.ApplyDamage(enemy, shiki, 25f);
            StepSeconds(sim, 7.0f);
            Assert.IsTrue(d.Schizophrenia.IsActive || d.Schizophrenia.HasActiveFakeSquashes,
                "Schizophrenia visions must be able to proc even while taking damage in combat.");
            d.Schizophrenia.Reset(sim: sim, caster: shiki, resetRoundFlags: false);

            // 2. Full-round 180-deg orbital map flip: skips rounds <6, intermission (!Active), and event rounds (8/10/12/16);
            //    triggers once per match (guaranteed by Round 9), persists in ambient + active visions, suppressed in MansionFlashback,
            //    round-trips via snapshot, and never re-triggers on later rounds.
            sim.Rounds.Active = false;
            sim.Rounds.RoundNumber = 9;
            Assert.IsFalse(d.Schizophrenia.TryRollRoundCameraFlip(sim, shiki, d), "Intermission (Rounds.Active == false) must never consume the round flip.");
            Assert.IsFalse(d.Schizophrenia.RoundFlipUsedInMatch);

            sim.Rounds.Active = true;
            int[] blockedRounds = PepsimanRaceState.AutoTriggerEnabled ? new[] { 5, 8, 10, 12, 16 } : new[] { 5, 8, 10, 16 };
            foreach (int r in blockedRounds)
            {
                sim.Rounds.RoundNumber = r;
                Assert.IsFalse(d.Schizophrenia.TryRollRoundCameraFlip(sim, shiki, d), $"Round {r} must not roll the Fuyuki 180-deg map flip.");
            }
            Assert.IsFalse(d.Schizophrenia.RoundFlipUsedInMatch);

            sim.Rounds.RoundNumber = d.Schizophrenia.RoundCameraFlipGuaranteeRound;
            Assert.IsTrue(d.Schizophrenia.TryRollRoundCameraFlip(sim, shiki, d), "Guarantee round must activate the full-round 180-deg flip.");
            Assert.IsTrue(d.Schizophrenia.RoundCameraFlipped);
            Assert.IsTrue(d.Schizophrenia.RoundFlipUsedInMatch);
            Assert.IsTrue(((ILocalIllusionAbility)d).TryGetLocalIllusionState(shiki, out var ambFlipSt));
            Assert.IsFalse(ambFlipSt.Active, "Full-round flip works even when no short vision is active.");
            Assert.AreEqual(180f, ambFlipSt.CameraOrbitYawDegrees, 1e-2f);

            var flipClone = SimTest.RoundTrip(sim);
            var cloneSchizo = TohnoShikiD.Of(flipClone.GetUnit(shiki.Id)).Schizophrenia;
            Assert.IsTrue(cloneSchizo.RoundCameraFlipped);
            Assert.IsTrue(cloneSchizo.RoundFlipUsedInMatch);

            // 3. SilhouetteGaze: coexists with RoundCameraFlipped (still 180 deg), ramps silhouette + pulls camera; CameraLookAway clears without penalty.
            SetNanayaStacks(shiki, 65);
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.SilhouetteGaze, forceSandbox: true));
            StepSeconds(sim, d.Schizophrenia.SilhouetteGazeGraceDuration + d.Schizophrenia.SilhouetteGazeTickInterval + 0.1f);
            Assert.AreEqual(66, d.NanayaStacks(shiki), "Staring at hero silhouettes must add +1 Nanaya stack.");
            Assert.IsTrue(((ILocalIllusionAbility)d).TryGetLocalIllusionState(shiki, out var silSt));
            Assert.AreEqual(180f, silSt.CameraOrbitYawDegrees, 1e-2f, "Full-round 180-deg flip must persist while regular Fuyuki visions run.");
            Assert.Greater(silSt.SilhouetteBlend01, 0.9f);
            Assert.IsTrue(silSt.CameraPullActive);

            Assert.IsTrue(sim.Apply(shiki, Order.QteInput(QteKey.CameraLookAway)));
            Assert.IsTrue(d.Schizophrenia.SilhouetteCamAway);
            var silClone = SimTest.RoundTrip(sim);
            Assert.IsTrue(TohnoShikiD.Of(silClone.GetUnit(shiki.Id)).Schizophrenia.SilhouetteCamAway);

            StepSeconds(sim, d.Schizophrenia.SilhouetteGazeAwayNeed + 0.15f);
            Assert.AreEqual(TohnoSchizoSubPhase.Aftermath, d.Schizophrenia.SubPhase, "Holding camera away must resolve SilhouetteGaze cleanly.");
            Assert.AreEqual(66, d.NanayaStacks(shiki));
            StepSeconds(sim, 0.6f);
            Assert.AreEqual(TohnoSchizoKind.None, d.Schizophrenia.ActiveKind);
            Assert.IsTrue(d.Schizophrenia.RoundCameraFlipped, "Ending a regular vision must not clear the full-round flip.");

            // 4. MansionFlashback: visual teleport into dark Mansion without minimap while real Tohno stays on Fuyuki; suppresses orbital yaw to 0 deg during flashback!
            var realStartPos = shiki.Position;
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.MansionFlashback, forceSandbox: true));
            Assert.IsTrue(((ILocalIllusionAbility)d).TryGetLocalIllusionState(shiki, out var mfSt));
            Assert.IsTrue(mfSt.MansionFlashbackActive);
            Assert.IsTrue(mfSt.HideMinimap);
            Assert.AreEqual(0f, mfSt.CameraOrbitYawDegrees, 1e-2f, "MansionFlashback must temporarily suppress Fuyuki 180-deg flip.");
            Assert.IsTrue(MapNavGrid.IsInsideMansionBounds(mfSt.MansionVisualPos.X, mfSt.MansionVisualPos.Y, 64f));
            Assert.AreEqual(realStartPos.X, shiki.Position.X, 1e-2f, "Real Tohno must stay on Fuyuki during MansionFlashback.");
            Assert.AreEqual(realStartPos.Y, shiki.Position.Y, 1e-2f);

            var mfClone = SimTest.RoundTrip(sim);
            Assert.AreEqual(TohnoSchizoKind.MansionFlashback, TohnoShikiD.Of(mfClone.GetUnit(shiki.Id)).Schizophrenia.ActiveKind);
            StepSeconds(sim, 6.0f);
            Assert.AreEqual(TohnoSchizoKind.None, d.Schizophrenia.ActiveKind);

            // 5. Next round reset clears RoundCameraFlipped while keeping RoundFlipUsedInMatch == true (once per match).
            sim.Rounds.RoundNumber = 11;
            d.OnRoundReset(sim, shiki);
            Assert.IsFalse(d.Schizophrenia.RoundCameraFlipped, "Next round must restore normal orientation and not re-roll once used in match.");
            Assert.IsTrue(d.Schizophrenia.RoundFlipUsedInMatch, "RoundFlipUsedInMatch must persist across round resets.");
        }

        [Test]
        public void FakeSquashes_PrivateVisibility_RealDamageAndStunOnlyToTohno_AndSnapshotRoundTrip()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var ally = sim.Spawn(0, new Vector2(1800f, 0f), 2000f, 340f, Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(-1800f, 0f), 2000f, 340f, Loadouts.Ikki);
            var d = TohnoShikiD.Of(shiki);
            SetNanayaStacks(shiki, 60);

            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.FakeSquashes, forceSandbox: true));
            // Silent Fog-of-War planting: does NOT hijack ActiveKind or flash crimson illusion state!
            Assert.AreEqual(TohnoSchizoKind.None, d.Schizophrenia.ActiveKind, "FoW fake squashes must plant silently without locking ActiveKind.");
            Assert.IsTrue(d.Schizophrenia.HasActiveFakeSquashes);

            var squashes = new System.Collections.Generic.List<Unit>();
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.IsAlive && u.Loadout == Loadouts.Squash && SquashAbility.Of(u)?.PrivateTargetUnitId == shiki.Id && !SquashAbility.Of(u).IsBigBob)
                    squashes.Add(u);
            }
            Assert.AreEqual(d.Schizophrenia.FakeSquashCount, squashes.Count, "Expected FakeSquashCount private squashes.");

            // Strictly private & Mystic-Eyes-only visibility: hidden while glasses are ON, revealed ONLY to Tohno when Mystic Eyes open!
            var sq0 = squashes[0];
            Assert.IsFalse(sim.IsVisibleTo(sq0, shiki), "Fake squashes must stay hidden while Tohno wears glasses.");
            int fIndex = Loadouts.Slots(Loadouts.TohnoShiki)[4];
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(fIndex, Vector2.Zero)));
            StepSeconds(sim, TohnoShikiCombo.Of(shiki).CastTime + 0.10f);
            Assert.IsTrue(sim.IsVisibleTo(sq0, shiki), "Tohno must see his own hallucination squashes when Mystic Eyes are open and in sight.");
            Assert.IsFalse(sim.IsVisibleTo(sq0, ally), "Allies must never see Tohno's hallucination squashes.");
            Assert.IsFalse(sim.IsVisibleTo(sq0, enemy), "Enemies must never see Tohno's hallucination squashes.");
            Assert.IsFalse(sim.IsVisibleTo(sq0, null), "Spectators must not see Tohno's hallucination squashes.");
            Assert.IsFalse(sim.IsVisibleToTeam(sq0, shiki.Team), "Hallucination squash must not be team-visible.");
            Assert.IsFalse(sim.IsVisibleToTeam(sq0, enemy.Team), "Hallucination squash must not be enemy-team-visible.");
            TohnoShikiCombo.Of(shiki).PutGlassesOn(sim, shiki, startCooldown: false);
            Assert.IsFalse(sim.IsVisibleTo(sq0, shiki), "Putting glasses back on must immediately hide fake squashes again.");

            // Snapshot round-trip preserves HasActiveFakeSquashes & SquashAbility.PrivateTargetUnitId.
            var clone = SimTest.RoundTrip(sim);
            var cd = TohnoShikiD.Of(clone.GetUnit(shiki.Id));
            var cSq0 = clone.GetUnit(sq0.Id);
            Assert.IsTrue(cd.Schizophrenia.HasActiveFakeSquashes);
            Assert.IsTrue(SquashAbility.Of(cSq0)?.IsPrivateHallucination == true);
            Assert.IsFalse(SquashAbility.Of(cSq0).IsInvisibleStalker);
            Assert.AreEqual(shiki.Id, SquashAbility.Of(cSq0).PrivateTargetUnitId);

            // Allies and enemies standing directly on the hallucination squash NEVER trigger it.
            ally.Position = sq0.Position;
            enemy.Position = sq0.Position;
            StepSeconds(sim, 0.30f);
            Assert.AreEqual(SquashStage.Armed, SquashAbility.Of(sq0).Stage, "Non-Tohno heroes must not trigger fake squashes.");

            // Tohno walks onto sq0 with glasses ON (while ally and enemy are right beside him):
            // ONLY Tohno takes real Squash direct damage + pancake flatten stun, with zero sound/VFX events emitted!
            uint seenSqEv = sim.Events.Count > 0 ? sim.Events[^1].Id : 0u;
            shiki.Position = sq0.Position + new Vector2(25f, 0f);
            float shikiHpBefore = shiki.Health;
            float allyHpBefore = ally.Health;
            float enemyHpBefore = enemy.Health;
            int stacksBeforeHit = d.NanayaStacks(shiki);
            float squashCycle = ItemCatalog.SquashLookDuration + ItemCatalog.SquashPreLaunchDuration
                + ItemCatalog.SquashRiseDuration + ItemCatalog.SquashFallDuration + 0.35f;
            int cycleTicks = (int)System.MathF.Ceiling(squashCycle * Simulation.TickRate);
            for (int t = 0; t < cycleTicks; t++)
            {
                sim.Step();
                for (int ei = 0; ei < sim.Events.Count; ei++)
                {
                    var ev = sim.Events[ei];
                    if (ev.Id > seenSqEv && ev.UnitId == sq0.Id && ev.Kind == SimEventKind.ItemEffect && ev.AbilityIndex == (int)ItemId.Squash)
                        Assert.Fail($"Fake squash must emit zero sound/VFX events while glasses are ON (got secondaryId={ev.SecondaryId}).");
                }
            }

            float expectedDmg = ItemCatalog.SquashDirectDamage * (1f - shiki.MagicResistance);
            Assert.AreEqual(shikiHpBefore - expectedDmg, shiki.Health, 1.0f, "Fake squash direct hit must deal real Squash damage to Tohno.");
            Assert.IsNotNull(SquashFlattenedModifier.Of(shiki), "Direct hit must apply real SquashFlattenedModifier pancake stun to Tohno.");
            Assert.IsTrue(shiki.IsStunned, "Tohno must be stunned by the fake squash.");
            Assert.AreEqual(stacksBeforeHit + d.Schizophrenia.FakeSquashHitPenaltyStacks, d.NanayaStacks(shiki), "Getting hit by a fake squash adds penalty Nanaya stacks.");
            Assert.AreEqual(allyHpBefore, ally.Health, 1e-3f, "Allies must take zero damage from Tohno's fake squash.");
            Assert.IsFalse(ally.IsStunned, "Allies must not be stunned by Tohno's fake squash.");
            Assert.AreEqual(enemyHpBefore, enemy.Health, 1e-3f, "Enemies must take zero damage from Tohno's fake squash.");
            Assert.IsFalse(enemy.IsStunned, "Enemies must not be stunned by Tohno's fake squash.");

            // Wait out stun, heal Tohno, open Mystic Eyes, bait sq1 -> emits revealed sound/VFX events, dodge out of impact range -> 0 dmg, 0 stun, -dodge reward stacks.
            StepSeconds(sim, ItemCatalog.SquashDirectStunDuration + 0.25f);
            Assert.IsFalse(shiki.IsStunned);
            shiki.Health = shiki.MaxHealth;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(fIndex, Vector2.Zero)));
            StepSeconds(sim, TohnoShikiCombo.Of(shiki).CastTime + 0.10f);
            var sq1 = squashes[1];
            uint seenBeforeSq1 = sim.Events.Count > 0 ? sim.Events[^1].Id : 0u;
            shiki.Position = sq1.Position + new Vector2(40f, 0f);
            bool sawRevealedSq1Event = false;
            for (int t = 0; t < 20; t++)
            {
                sim.Step();
                for (int ei = 0; ei < sim.Events.Count; ei++)
                {
                    var ev = sim.Events[ei];
                    if (ev.Id > seenBeforeSq1 && ev.UnitId == sq1.Id && ev.Kind == SimEventKind.ItemEffect && ev.AbilityIndex == (int)ItemId.Squash)
                    {
                        SquashAbility.UnpackEventSecondary(ev.SecondaryId, out _, out int evPriv, out bool evBob, out bool evRev);
                        Assert.AreEqual(shiki.Id, evPriv);
                        Assert.IsFalse(evBob);
                        Assert.IsTrue(evRev, "Fake squash events while Mystic Eyes are open must carry stalkerRevealed=true.");
                        sawRevealedSq1Event = true;
                    }
                }
            }
            Assert.IsTrue(sawRevealedSq1Event, "Fake squash must emit sound/VFX events when triggered with Mystic Eyes open.");
            Assert.AreEqual(SquashStage.Looking, SquashAbility.Of(sq1).Stage, "Fake squash must lock onto Tohno.");
            shiki.Position = sq1.Position + new Vector2(ItemCatalog.SquashMaxJumpRange + ItemCatalog.SquashImpactRadius + 250f, 0f);
            int stacksBeforeDodge = d.NanayaStacks(shiki);
            StepSeconds(sim, squashCycle);
            Assert.AreEqual(shiki.MaxHealth, shiki.Health, 1e-3f, "Dodged fake squash must deal zero damage.");
            Assert.IsFalse(shiki.IsStunned, "Dodged fake squash must not stun.");
            Assert.AreEqual(stacksBeforeDodge, d.NanayaStacks(shiki), "Dodging a triggered fake squash must not subtract Nanaya stacks.");

            // Evolution immediately cleans up all remaining hallucination squashes.
            d.CompleteEvolution(sim, shiki, TohnoEvolution.PureNanaya);
            Assert.IsFalse(sim.HasActiveHallucinationSquash(shiki.Id), "Evolving must clear all active hallucination squashes.");
        }

        [Test]
        public void FakeSquashes_OnFuyukiNav_SpawnsStrictlyInsideFogOfWar()
        {
            var nav = TestData.FuyukiNav();
            var sim = new Simulation(nav: nav);
            var startPos = nav.NearestFree(Vector2.Zero, MapNavGrid.ZoneArena);
            var shiki = SpawnTohno(sim, 0, startPos);
            var d = TohnoShikiD.Of(shiki);
            SetNanayaStacks(shiki, 60);

            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.FakeSquashes, forceSandbox: true));
            int count = 0;
            Unit firstSq = null;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!u.IsAlive || u.Loadout != Loadouts.Squash) continue;
                var sq = SquashAbility.Of(u);
                if (sq == null || sq.PrivateTargetUnitId != shiki.Id || sq.IsBigBob) continue;
                count++;
                if (firstSq == null) firstSq = u;
                Assert.IsTrue(nav.IsWalkablePoint(u.Position.X, u.Position.Y), "FoW fake squash must spawn on walkable tile.");
                Assert.AreEqual(MapNavGrid.ZoneArena, nav.ZoneId(u.Position.X, u.Position.Y), "FoW fake squash must spawn in Tohno's zone.");
                Assert.IsFalse(sim.HasSightFor(shiki, u.Position), "Fake squashes must NEVER pop into existence inside Tohno's current sight.");
                Assert.IsFalse(sim.IsVisibleTo(u, shiki), "Fake squashes must start hidden in Fog of War until Tohno stumbles upon them.");
            }
            Assert.GreaterOrEqual(count, 1, "Expected at least one FoW fake squash spawned on Fuyuki.");

            // Walking up to the hidden squash keeps it invisible while glasses are ON, and reveals it once Mystic Eyes open!
            Vector2 viewPos = firstSq.Position;
            for (int dir = 0; dir < 16; dir++)
            {
                float ang = dir * (System.MathF.PI * 2f / 16f);
                var cand = firstSq.Position + new Vector2(System.MathF.Cos(ang), System.MathF.Sin(ang)) * 180f;
                if (nav.IsWalkablePoint(cand.X, cand.Y) && nav.HasLineOfSight(cand, firstSq.Position))
                {
                    viewPos = cand;
                    break;
                }
            }
            shiki.Position = viewPos;
            Assert.IsFalse(sim.IsVisibleTo(firstSq, shiki), "FoW fake squash must remain hidden while glasses are ON.");
            int fIndex = Loadouts.Slots(Loadouts.TohnoShiki)[4];
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(fIndex, Vector2.Zero)));
            StepSeconds(sim, TohnoShikiCombo.Of(shiki).CastTime + 0.10f);
            Assert.IsTrue(sim.IsVisibleTo(firstSq, shiki), "Opening Mystic Eyes near the FoW fake squash must reveal it to Tohno.");
        }

        [Test]
        public void InvisibleBigBob_TriggersEveryRoundAt75Stacks_StalksAndHitsOnlyTohno_AndSnapshotRoundTrips()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var ally = sim.Spawn(0, new Vector2(120f, 0f), 2000f, 340f, Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(-120f, 0f), 2000f, 340f, Loadouts.Ikki);
            var d = TohnoShikiD.Of(shiki);

            // Outside Schizophrenic Route (< 50 Tohno so AutoTriggersEnabled stays false), Big Bob must stay dormant even at 75+ Nanaya stacks.
            {
                var simOff = new Simulation();
                var shikiOff = SpawnTohno(simOff, 0, Vector2.Zero);
                var dOff = TohnoShikiD.Of(shikiOff);
                dOff.TohnoStacks = 48;
                dOff.NanayaBaseStacks = dOff.Schizophrenia.BigBobMinNanayaStacks;
                StepSeconds(simOff, dOff.Schizophrenia.BigBobSpawnDelay + 2.0f);
                Assert.IsFalse(simOff.HasActiveHallucinationSquash(shikiOff.Id, bigBobOnly: true), "Invisible Big Bob must stay dormant outside Schizophrenic Route.");
            }

            // Below 75 stacks -> never spawns Invisible Big Bob even when enabled.
            // Keep unrelated random visions suppressed so this test exercises only Big Bob deterministically.
            d.Schizophrenia.AutoTriggersEnabled = true;
            d.Schizophrenia.NextTriggerCooldown = 200f;
            d.Schizophrenia.CombatPhantomCooldown = 200f;
            SetNanayaStacks(shiki, d.Schizophrenia.BigBobMinNanayaStacks - 1);
            StepSeconds(sim, d.Schizophrenia.BigBobSpawnDelay + 2.0f);
            Assert.IsFalse(sim.HasActiveHallucinationSquash(shiki.Id, bigBobOnly: true), "Invisible Big Bob must stay dormant below 75 stacks.");

            // Reach 75 stacks -> spawns once for this round after delay!
            SetNanayaStacks(shiki, d.Schizophrenia.BigBobMinNanayaStacks);
            bool sawBigBobSpawnCue = false;
            int spawnTicks = TestTime.Ticks(d.Schizophrenia.BigBobSpawnDelay + 0.35f);
            for (int t = 0; t < spawnTicks; t++)
            {
                sim.Step();
                for (int ei = 0; ei < sim.Events.Count; ei++)
                    if (sim.Events[ei].Kind == SimEventKind.AbilityCue && sim.Events[ei].UnitId == shiki.Id
                        && sim.Events[ei].SecondaryId == TohnoShikiD.CueSchizoBigBobSpawn)
                        sawBigBobSpawnCue = true;
            }
            Assert.IsTrue(d.Schizophrenia.BigBobSpawnedThisRound);
            Assert.IsTrue(d.Schizophrenia.HasActiveBigBob);
            Assert.IsTrue(sawBigBobSpawnCue, "Spawning Invisible Big Bob on Fuyuki must emit CueSchizoBigBobSpawn for local arrival audiovisuals.");
            Assert.AreEqual(1, sim.CountActiveHallucinationSquashes(shiki.Id, bigBobOnly: true), "Exactly one Invisible Big Bob should spawn per round.");

            Unit bob = null;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.IsAlive && u.Loadout == Loadouts.Squash && SquashAbility.Of(u)?.IsInvisibleStalker == true)
                { bob = u; break; }
            }
            Assert.IsNotNull(bob);
            var bobAb = SquashAbility.Of(bob);
            Assert.AreEqual(shiki.Id, bobAb.PrivateTargetUnitId);
            Assert.IsTrue(bobAb.IsBigBob && bobAb.IsPrivateHallucination && bobAb.IsInvisibleStalker);
            // Glasses ON -> invisible (not even visible right beside Tohno) and emits zero sound/VFX ItemEffect events.
            var origBobPos = bob.Position;
            bob.Position = shiki.Position + new Vector2(180f, 0f);
            Assert.IsFalse(Simulation.RevealsInvisibleStalkers(shiki), "Invisible Big Bob must stay hidden while glasses are ON.");
            Assert.IsFalse(sim.IsVisibleTo(bob, shiki), "Invisible Big Bob must not be visible in Core/minimap/View while glasses are ON.");
            int fIndex = Loadouts.Slots(Loadouts.TohnoShiki)[4];
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(fIndex, Vector2.Zero)));
            StepSeconds(sim, TohnoShikiCombo.Of(shiki).CastTime + 0.10f);
            Assert.IsTrue(Simulation.RevealsInvisibleStalkers(shiki), "Opening Mystic Eyes must reveal Invisible Big Bob to Tohno.");
            Assert.IsTrue(sim.IsVisibleTo(bob, shiki), "Opening Mystic Eyes must make nearby Invisible Big Bob visible to Tohno.");
            Assert.IsFalse(sim.IsVisibleTo(bob, ally), "Allies must never see Tohno's Invisible Big Bob even with Mystic Eyes open.");
            Assert.IsFalse(sim.IsVisibleTo(bob, enemy), "Enemies must never see Tohno's Invisible Big Bob even with Mystic Eyes open.");
            // Verify packed event flags (privateTargetUnitId + isBigBob + stalkerRevealed) survive Int16 snapshot wire round-trip.
            int packedEv = SquashAbility.PackEventSecondary(3, shiki.Id, isBigBob: true, stalkerRevealed: true);
            SquashAbility.UnpackEventSecondary((short)packedEv, out int uKind, out int uPriv, out bool uBob, out bool uRev);
            Assert.AreEqual(3, uKind);
            Assert.AreEqual(shiki.Id, uPriv);
            Assert.IsTrue(uBob);
            Assert.IsTrue(uRev);
            TohnoShikiCombo.Of(shiki).PutGlassesOn(sim, shiki, startCooldown: false);
            Assert.IsFalse(Simulation.RevealsInvisibleStalkers(shiki), "Putting glasses back on must hide Invisible Big Bob again.");
            Assert.IsFalse(sim.IsVisibleTo(bob, shiki), "Putting glasses back on must immediately hide Invisible Big Bob again.");
            bob.Position = origBobPos;

            // Snapshot round-trip preserves BigBobSpawnedThisRound, HasActiveBigBob, and IsInvisibleStalker.
            var clone = SimTest.RoundTrip(sim);
            var cd = TohnoShikiD.Of(clone.GetUnit(shiki.Id));
            Assert.IsTrue(cd.Schizophrenia.BigBobSpawnedThisRound);
            Assert.IsTrue(cd.Schizophrenia.HasActiveBigBob);
            Assert.IsTrue(SquashAbility.Of(clone.GetUnit(bob.Id))?.IsInvisibleStalker == true);

            // Big Bob hops toward Tohno silently while glasses are ON (zero ItemId.Squash audio/VFX events on any tick) and crushes ONLY Tohno!
            uint seenBobEv = sim.Events.Count > 0 ? sim.Events[^1].Id : 0u;
            float distBefore = Vector2.Distance(bob.Position, shiki.Position);
            int hopTicks = (int)System.MathF.Ceiling((DuelState.BigBobIntroFallDuration + DuelState.BigBobSlamHoldDuration
                + DuelState.BigBobHopRestDuration + DuelState.BigBobPreLaunchDuration
                + DuelState.BigBobRiseDuration + DuelState.BigBobFallDuration + 0.25f) * Simulation.TickRate);
            for (int t = 0; t < hopTicks; t++)
            {
                sim.Step();
                for (int ei = 0; ei < sim.Events.Count; ei++)
                {
                    var ev = sim.Events[ei];
                    if (ev.Id > seenBobEv && ev.UnitId == bob.Id && ev.Kind == SimEventKind.ItemEffect && ev.AbilityIndex == (int)ItemId.Squash)
                        Assert.Fail($"Invisible Big Bob must emit zero sound/VFX events while glasses are ON (got secondaryId={ev.SecondaryId}).");
                }
            }
            float distAfter = Vector2.Distance(bob.Position, shiki.Position);
            Assert.Less(distAfter, distBefore, "Invisible Big Bob must hop closer toward Tohno.");
            float expectedStalkerHop = DuelState.BigBobHopRange * SquashAbility.InvisibleStalkerHopRangeMultiplier;
            Assert.AreEqual(expectedStalkerHop, bobAb.EffectiveBigBobHopRange, 1e-3f,
                "Fuyuki Schizophrenia Invisible Big Bob must use the 35%-slower hop range.");
            Assert.AreEqual(expectedStalkerHop, distBefore - distAfter, 2.0f,
                "Invisible Big Bob's single hop on open ground must be 35% shorter/slower than regular Big Bob.");

            // Place Tohno, ally, and enemy right next to Big Bob for its next slam (glasses still ON -> real damage & stun, still zero sound/VFX events).
            shiki.Position = bob.Position + new Vector2(40f, 0f);
            ally.Position = shiki.Position;
            enemy.Position = shiki.Position;
            float shikiHp = shiki.Health;
            float allyHp = ally.Health;
            float enemyHp = enemy.Health;
            for (int step = 0; step < 300 && shiki.Health >= shikiHp - 1f; step++)
            {
                sim.Step();
                for (int ei = 0; ei < sim.Events.Count; ei++)
                {
                    var ev = sim.Events[ei];
                    if (ev.Id > seenBobEv && ev.UnitId == bob.Id && ev.Kind == SimEventKind.ItemEffect && ev.AbilityIndex == (int)ItemId.Squash)
                        Assert.Fail($"Non-lethal Big Bob slam with glasses ON must not emit Big Bob sound/VFX events (got secondaryId={ev.SecondaryId}).");
                }
            }

            float expectedBobDmg = DuelState.BigBobDirectDamage * (1f - shiki.MagicResistance);
            Assert.AreEqual(shikiHp - expectedBobDmg, shiki.Health, 1.0f, "Invisible Big Bob direct slam must deal real Big Bob damage to Tohno.");
            Assert.IsNotNull(SquashFlattenedModifier.Of(shiki), "Invisible Big Bob direct slam must flatten & stun Tohno.");
            Assert.AreEqual(allyHp, ally.Health, 1e-3f, "Allies must take zero damage from Tohno's Invisible Big Bob.");
            Assert.IsFalse(ally.IsStunned);
            Assert.AreEqual(enemyHp, enemy.Health, 1e-3f, "Enemies must take zero damage from Tohno's Invisible Big Bob.");
            Assert.IsFalse(enemy.IsStunned);

            // Now open Mystic Eyes and confirm Big Bob DOES emit revealed ItemId.Squash audio/VFX events that survive Int16 snapshot round-trip.
            shiki.Health = shiki.MaxHealth;
            shiki.modifiers.RemoveAll(m => m is SquashFlattenedModifier || m is StunModifier);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(fIndex, Vector2.Zero)));
            StepSeconds(sim, TohnoShikiCombo.Of(shiki).CastTime + 0.10f);
            Assert.IsTrue(Simulation.RevealsInvisibleStalkers(shiki), "Mystic Eyes must be active before checking revealed Big Bob events.");
            uint seenEvBeforeEyesOpen = sim.Events.Count > 0 ? sim.Events[^1].Id : 0u;
            bool sawRevealedBobEvent = false;
            for (int step = 0; step < 300 && !sawRevealedBobEvent; step++)
            {
                sim.Step();
                for (int ei = 0; ei < sim.Events.Count; ei++)
                {
                    var ev = sim.Events[ei];
                    if (ev.Id > seenEvBeforeEyesOpen && ev.UnitId == bob.Id && ev.Kind == SimEventKind.ItemEffect && ev.AbilityIndex == (int)ItemId.Squash)
                    {
                        var cloneWithEvents = SimTest.RoundTrip(sim);
                        bool matchedInClone = false;
                        for (int ci = 0; ci < cloneWithEvents.Events.Count; ci++)
                        {
                            var cev = cloneWithEvents.Events[ci];
                            if (cev.Id != ev.Id) continue;
                            SquashAbility.UnpackEventSecondary(cev.SecondaryId, out _, out int evPriv, out bool evBob, out bool evRev);
                            Assert.AreEqual(shiki.Id, evPriv);
                            Assert.IsTrue(evBob);
                            Assert.IsTrue(evRev, "Events emitted while Mystic Eyes are open must carry stalkerRevealed=true through snapshot round-trip.");
                            matchedInClone = true;
                        }
                        Assert.IsTrue(matchedInClone, "Revealed Big Bob event must survive snapshot round-trip.");
                        sawRevealedBobEvent = true;
                        break;
                    }
                }
            }
            Assert.IsTrue(sawRevealedBobEvent, "Invisible Big Bob must emit sound/VFX events while Mystic Eyes are open.");

            // Next round (OnRoundReset): clears old Big Bob and spawns a fresh one again at 75+ stacks!
            shiki.Health = shiki.MaxHealth;
            d.OnRoundReset(sim, shiki);
            d.Schizophrenia.NextTriggerCooldown = 200f;
            d.Schizophrenia.CombatPhantomCooldown = 200f;
            Assert.IsFalse(d.Schizophrenia.BigBobSpawnedThisRound, "New round must reset BigBobSpawnedThisRound.");
            Assert.IsFalse(sim.HasActiveHallucinationSquash(shiki.Id, bigBobOnly: true), "Round reset must clear previous round's Big Bob.");
            StepSeconds(sim, d.Schizophrenia.BigBobSpawnDelay + 0.35f);
            Assert.IsTrue(sim.HasActiveHallucinationSquash(shiki.Id, bigBobOnly: true), "New round at 75+ stacks must spawn a fresh Invisible Big Bob.");

            // Evolution permanently stops Big Bob.
            d.CompleteEvolution(sim, shiki, TohnoEvolution.PureNanaya);
            Assert.IsFalse(sim.HasActiveHallucinationSquash(shiki.Id, bigBobOnly: true), "Evolution must despawn Invisible Big Bob.");

            // On Fuyuki nav, non-sandbox Invisible Big Bob spawns at its classic Fog-of-War stalking distance (not on Tohno's face).
            var nav = TestData.FuyukiNav();
            var navSim = new Simulation(nav: nav);
            var shikiNav = SpawnTohno(navSim, 0, nav.NearestFree(Vector2.Zero, MapNavGrid.ZoneArena));
            var dNav = TohnoShikiD.Of(shikiNav);
            dNav.TohnoStacks = 60;
            dNav.NanayaBaseStacks = 60;
            dNav.EnterSchizoRoute(navSim, shikiNav);
            dNav.Schizophrenia.NextTriggerCooldown = 200f;
            dNav.Schizophrenia.FakeSquashAmbientCooldown = 200f;
            StepSeconds(navSim, dNav.Schizophrenia.BigBobSpawnDelay + 0.35f);
            Unit navBob = null;
            for (int i = 0; i < navSim.Units.Count; i++)
                if (navSim.Units[i].IsAlive && navSim.Units[i].Loadout == Loadouts.Squash && SquashAbility.Of(navSim.Units[i])?.IsBigBob == true)
                { navBob = navSim.Units[i]; break; }
            Assert.IsNotNull(navBob);
            float navDist = Vector2.Distance(shikiNav.Position, navBob.Position);
            Assert.GreaterOrEqual(navDist, 500f, "Invisible Big Bob on Fuyuki must not spawn right on top of Tohno.");
            Assert.LessOrEqual(navDist, dNav.Schizophrenia.BigBobSpawnMaxDist + 200f,
                "Invisible Big Bob on Fuyuki must spawn within its reverted 1350–1950 stalker range.");
        }

        [Test]
        public void FakeSquashes_OuterSplashStuns_AndRespectsReactionCharmAndComboProtection()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var d = TohnoShikiD.Of(shiki);
            SetNanayaStacks(shiki, 60);

            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.FakeSquashes, forceSandbox: true));
            Unit sq0 = null, sq1 = null;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.IsAlive && u.Loadout == Loadouts.Squash && SquashAbility.Of(u)?.PrivateTargetUnitId == shiki.Id && !SquashAbility.Of(u).IsBigBob)
                {
                    if (sq0 == null) sq0 = u;
                    else if (sq1 == null) { sq1 = u; break; }
                }
            }
            Assert.IsNotNull(sq0);
            Assert.IsNotNull(sq1);

            // Outer-ring splash: let sq0 lock & jump, then move Tohno into the outer splash ring (between DirectRadius and ImpactRadius).
            shiki.Position = sq0.Position + new Vector2(30f, 0f);
            StepSeconds(sim, ItemCatalog.SquashLookDuration + ItemCatalog.SquashPreLaunchDuration + 0.15f);
            Assert.AreEqual(SquashStage.Rising, SquashAbility.Of(sq0).Stage);
            float outerDist = (ItemCatalog.SquashDirectRadius + ItemCatalog.SquashImpactRadius) * 0.5f;
            shiki.Position = SquashAbility.Of(sq0).LandPosition + new Vector2(outerDist, 0f);
            float hpBeforeSplash = shiki.Health;
            StepSeconds(sim, ItemCatalog.SquashRiseDuration + ItemCatalog.SquashFallDuration + 0.20f);

            float expectedSplash = ItemCatalog.SquashDamage * (1f - shiki.MagicResistance);
            Assert.AreEqual(hpBeforeSplash - expectedSplash, shiki.Health, 1.0f, "Outer splash must deal regular Squash splash damage.");
            Assert.IsTrue(shiki.IsStunned, "Outer splash must apply StunModifier to Tohno.");
            Assert.IsNull(SquashFlattenedModifier.Of(shiki), "Outer splash must apply normal stun, not pancake flatten.");

            // Wait out stun, then test interrupt-safety: Reaction Charm guards stun on fake squash slam.
            StepSeconds(sim, ItemCatalog.SquashStunDuration + 0.25f);
            Assert.IsFalse(shiki.IsStunned);
            shiki.Health = shiki.MaxHealth;
            shiki.Position = sq1.Position + new Vector2(20f, 0f);
            StepSeconds(sim, ItemCatalog.SquashLookDuration + ItemCatalog.SquashPreLaunchDuration + 0.10f);
            Assert.AreEqual(SquashStage.Rising, SquashAbility.Of(sq1).Stage);
            // Pop Kawarimi reaction charm before impact: ReactionCharmModifier.IsStunGuarded must block the squash stun!
            var charm = sim.ApplyModifier<ReactionCharmModifier>(shiki, shiki, ItemCatalog.ReactionCharmDuration);
            Assert.IsNotNull(charm);
            charm.CharmId = ItemId.Kawarimi;
            charm.DamageThreshold = ItemCatalog.ReactionCharmThreshold;
            StepSeconds(sim, ItemCatalog.SquashRiseDuration + ItemCatalog.SquashFallDuration + 0.20f);
            Assert.IsFalse(shiki.IsStunned, "Fake squash must respect ReactionCharmModifier stun guard.");
            Assert.IsNull(SquashFlattenedModifier.Of(shiki), "Reaction charm must prevent pancake flatten lock.");
        }

        [Test]
        public void SandboxExtraPresets_TriggersAllVisionsAndBigBobAndStopsCleanly()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            sim.Spawn(1, new Vector2(300f, 0f), 2000f, 340f, Loadouts.Ikki);
            var d = TohnoShikiD.Of(shiki);
            var preset = (ISandboxPresetAbility)d;

            var buf = new SandboxPresetInfo[20];
            int count = preset.GetSandboxExtraPresets(shiki, buf);
            Assert.AreEqual(18, count, "Should expose all 16 schizophrenia choices (incl. Round Flip, FoW Squashes, HostileAllies, Big Bob), Stop, and Round 8 Void Trial.");
            for (int i = 0; i < 16; i++)
                Assert.IsTrue(buf[i].IsChoice, $"Vision preset {i} should be exposed as a dropdown choice.");
            Assert.IsFalse(buf[16].IsChoice, "Stop button should be a direct action button.");
            Assert.IsFalse(buf[17].IsChoice, "Round 8 Void button should be a direct action button.");

            for (int i = 0; i < 5; i++)
            {
                preset.ApplySandboxExtraPreset(sim, shiki, i);
                Assert.AreEqual((TohnoSchizoKind)(i + 1), d.Schizophrenia.ActiveKind, $"Extra preset {i} should start {(TohnoSchizoKind)(i + 1)}.");
            }

            preset.ApplySandboxExtraPreset(sim, shiki, 5);
            Assert.IsTrue(sim.HasActiveHallucinationSquash(shiki.Id, regularOnly: true), "Preset 5 must spawn private FoW squashes.");

            preset.ApplySandboxExtraPreset(sim, shiki, 6);
            Assert.AreEqual(TohnoSchizoKind.SkillObsession, d.Schizophrenia.ActiveKind, "Preset 6 must start SkillObsession.");

            preset.ApplySandboxExtraPreset(sim, shiki, 7);
            Assert.AreEqual(TohnoSchizoKind.MirrorControls, d.Schizophrenia.ActiveKind, "Preset 7 must start MirrorControls.");
            Assert.GreaterOrEqual(d.NanayaStacks(shiki), d.Schizophrenia.MirrorControlsMinNanayaStacks);

            preset.ApplySandboxExtraPreset(sim, shiki, 8);
            Assert.IsTrue(d.Schizophrenia.RoundCameraFlipped, "Preset 8 must toggle full-round 180-deg map flip ON.");
            preset.ApplySandboxExtraPreset(sim, shiki, 8);
            Assert.IsFalse(d.Schizophrenia.RoundCameraFlipped, "Clicking preset 8 again must toggle full-round 180-deg map flip OFF.");
            preset.ApplySandboxExtraPreset(sim, shiki, 8);
            Assert.IsTrue(d.Schizophrenia.RoundCameraFlipped, "Re-enabling preset 8 so Stop button clears it.");

            preset.ApplySandboxExtraPreset(sim, shiki, 9);
            Assert.AreEqual(TohnoSchizoKind.SilhouetteGaze, d.Schizophrenia.ActiveKind, "Preset 9 must start SilhouetteGaze.");

            preset.ApplySandboxExtraPreset(sim, shiki, 10);
            Assert.AreEqual(TohnoSchizoKind.MansionFlashback, d.Schizophrenia.ActiveKind, "Preset 10 must start MansionFlashback.");

            preset.ApplySandboxExtraPreset(sim, shiki, 11);
            Assert.AreEqual(TohnoSchizoKind.BloodEclipse, d.Schizophrenia.ActiveKind, "Preset 11 must start BloodEclipse.");
            Assert.GreaterOrEqual(d.NanayaStacks(shiki), d.Schizophrenia.BloodEclipseMinNanayaStacks);

            preset.ApplySandboxExtraPreset(sim, shiki, 12);
            Assert.AreEqual(TohnoSchizoKind.AnemiaAttack, d.Schizophrenia.ActiveKind, "Preset 12 must start AnemiaAttack.");

            preset.ApplySandboxExtraPreset(sim, shiki, 13);
            Assert.AreEqual(TohnoSchizoKind.StreetBlackout, d.Schizophrenia.ActiveKind, "Preset 13 must start StreetBlackout.");
            Assert.GreaterOrEqual(d.NanayaStacks(shiki), d.Schizophrenia.StreetBlackoutMinNanayaStacks);

            preset.ApplySandboxExtraPreset(sim, shiki, 14);
            Assert.AreEqual(TohnoSchizoKind.HostileAllies, d.Schizophrenia.ActiveKind, "Preset 14 must start HostileAllies.");
            Assert.GreaterOrEqual(d.NanayaStacks(shiki), d.Schizophrenia.HostileAlliesMinNanayaStacks);

            preset.ApplySandboxExtraPreset(sim, shiki, 15);
            Assert.IsTrue(sim.HasActiveHallucinationSquash(shiki.Id, bigBobOnly: true), "Preset 15 must spawn Invisible Big Bob.");
            Assert.GreaterOrEqual(d.NanayaStacks(shiki), d.Schizophrenia.BigBobMinNanayaStacks);

            preset.ApplySandboxExtraPreset(sim, shiki, 16);
            Assert.AreEqual(TohnoSchizoKind.None, d.Schizophrenia.ActiveKind, "Stop button must end Schizophrenia cleanly.");
            Assert.IsFalse(d.Schizophrenia.RoundCameraFlipped, "Stop button must clear full-round 180-deg map flip.");
            Assert.IsFalse(sim.HasActiveHallucinationSquash(shiki.Id), "Stop button must clear all fake squashes and Invisible Big Bob.");

            preset.ApplySandboxExtraPreset(sim, shiki, 17);
            Assert.IsTrue(d.VoidTrial.IsActive, "Extra preset 17 should enter Round 8 Void Trial.");
            preset.ApplySandboxExtraPreset(sim, shiki, 17);
            Assert.IsFalse(d.VoidTrial.IsActive, "Clicking preset 17 again should exit Void Trial cleanly.");
        }

        [Test]
        public void BloodEclipse_AndAnemiaAttack_GlassesOffSlicesAnemia_AndSnapshotRoundTrips()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var d = TohnoShikiD.Of(shiki);
            var combo = TohnoShikiCombo.Of(shiki);
            var ill = (ILocalIllusionAbility)d;

            d.TohnoStacks = 70;
            d.NanayaBaseStacks = 70;
            d.EnterSchizoRoute(sim, shiki);

            // 1. Ambient 3rd-route Fuyuki derealization is active even with glasses ON (and reports GlassesOffActive == false).
            Assert.IsTrue(ill.TryGetLocalIllusionState(shiki, out var amb));
            Assert.IsFalse(amb.Active);
            Assert.IsTrue(amb.SchizoRouteAmbient);
            Assert.Greater(amb.WorldDerealization01, 0.45f);
            Assert.IsFalse(amb.GlassesOffActive);

            // 2. BloodEclipse ramps through Telegraph -> Active -> Aftermath and sets BloodEclipseActive.
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.BloodEclipse, ignoreAloneCheck: true));
            StepSeconds(sim, 0.7f);
            Assert.AreEqual(TohnoSchizoKind.BloodEclipse, d.Schizophrenia.ActiveKind);
            Assert.AreEqual(TohnoSchizoSubPhase.Active, d.Schizophrenia.SubPhase);
            Assert.IsTrue(ill.TryGetLocalIllusionState(shiki, out var ecSt));
            Assert.IsTrue(ecSt.BloodEclipseActive);
            Assert.GreaterOrEqual(ecSt.BloodEclipse01, 0.99f);
            Assert.AreEqual(LocalIllusionHint.BloodEclipse, ecSt.Hint);

            // Snapshot round-trip during BloodEclipse.
            using (var ms = new System.IO.MemoryStream())
            {
                using (var bw = new System.IO.BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                    sim.WriteState(bw);
                ms.Position = 0;
                var clone = new Simulation();
                using (var br = new System.IO.BinaryReader(ms))
                    clone.ReadState(br);
                var cloneD = TohnoShikiD.Of(clone.GetUnit(shiki.Id));
                Assert.AreEqual(TohnoSchizoKind.BloodEclipse, cloneD.Schizophrenia.ActiveKind);
            }

            // 3. AnemiaAttack ticks +1 Nanaya in glasses, then is sliced immediately when glasses come OFF (Mystic Eyes active).
            d.Schizophrenia.Reset(sim: sim, caster: shiki, resetRoundFlags: false);
            int beforeStacks = d.NanayaStacks(shiki);
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.AnemiaAttack, ignoreAloneCheck: true));
            StepSeconds(sim, d.Schizophrenia.AnemiaGraceDuration + d.Schizophrenia.AnemiaTickInterval + 0.1f);
            Assert.AreEqual(beforeStacks + 1, d.NanayaStacks(shiki), "Enduring AnemiaAttack in glasses should tick +1 Nanaya.");
            Assert.IsTrue(ill.TryGetLocalIllusionState(shiki, out var anSt));
            Assert.Greater(anSt.AnemiaIntensity01, 0.5f);
            Assert.AreEqual(LocalIllusionHint.AnemiaAttack, anSt.Hint);

            // Snapshot round-trip during AnemiaAttack.
            using (var ms = new System.IO.MemoryStream())
            {
                using (var bw = new System.IO.BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                    sim.WriteState(bw);
                ms.Position = 0;
                var clone = new Simulation();
                using (var br = new System.IO.BinaryReader(ms))
                    clone.ReadState(br);
                var cloneD = TohnoShikiD.Of(clone.GetUnit(shiki.Id));
                Assert.AreEqual(TohnoSchizoKind.AnemiaAttack, cloneD.Schizophrenia.ActiveKind);
            }

            // Taking glasses OFF slices AnemiaAttack cleanly with no further Nanaya stacks.
            int midStacks = d.NanayaStacks(shiki);
            combo.Execute(sim, shiki, default);
            StepSeconds(sim, 0.1f);
            Assert.AreEqual(TohnoSchizoSubPhase.Aftermath, d.Schizophrenia.SubPhase, "Removing glasses must slice AnemiaAttack immediately.");
            StepSeconds(sim, 0.6f);
            Assert.AreEqual(TohnoSchizoKind.None, d.Schizophrenia.ActiveKind);
            Assert.AreEqual(midStacks, d.NanayaStacks(shiki), "Slicing AnemiaAttack by removing glasses must prevent further Nanaya gain.");

            // AnemiaAttack also starts while glasses are OFF (Mystic Eyes active): requires putting glasses ON to cure!
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki), "Glasses should still be OFF after slicing the first AnemiaAttack.");
            int beforeEyesOffAnemia = d.NanayaStacks(shiki);
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.AnemiaAttack, ignoreAloneCheck: true, forceSandbox: false));
            Assert.IsTrue(d.Schizophrenia.AnemiaStartedWithEyesOn);
            StepSeconds(sim, d.Schizophrenia.AnemiaGraceDuration + d.Schizophrenia.AnemiaTickInterval + 0.1f);
            Assert.AreEqual(beforeEyesOffAnemia + 1, d.NanayaStacks(shiki), "Enduring AnemiaAttack with glasses OFF must tick +1 Nanaya.");
            Assert.IsTrue(ill.TryGetLocalIllusionState(shiki, out var anOffSt));
            Assert.Greater(anOffSt.AnemiaIntensity01, 0.5f);
            Assert.AreEqual(LocalIllusionHint.AnemiaPutGlassesOn, anOffSt.Hint);

            // Snapshot round-trip preserves AnemiaStartedWithEyesOn.
            using (var ms = new System.IO.MemoryStream())
            {
                using (var bw = new System.IO.BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                    sim.WriteState(bw);
                ms.Position = 0;
                var clone = new Simulation();
                using (var br = new System.IO.BinaryReader(ms))
                    clone.ReadState(br);
                var cloneD = TohnoShikiD.Of(clone.GetUnit(shiki.Id));
                Assert.AreEqual(TohnoSchizoKind.AnemiaAttack, cloneD.Schizophrenia.ActiveKind);
                Assert.IsTrue(cloneD.Schizophrenia.AnemiaStartedWithEyesOn);
            }

            // Putting glasses back ON cures eyes-off AnemiaAttack immediately with no further Nanaya gain.
            int midEyesOffStacks = d.NanayaStacks(shiki);
            combo.PutGlassesOn(sim, shiki, startCooldown: false);
            StepSeconds(sim, 0.1f);
            Assert.AreEqual(TohnoSchizoSubPhase.Aftermath, d.Schizophrenia.SubPhase, "Putting glasses ON must cure eyes-off AnemiaAttack immediately.");
            StepSeconds(sim, 0.6f);
            Assert.AreEqual(TohnoSchizoKind.None, d.Schizophrenia.ActiveKind);
            Assert.AreEqual(midEyesOffStacks, d.NanayaStacks(shiki));

            // 4. StreetBlackout (65+): stand under last safe lamp (0 penalty), slice with D (0 penalty), or expire (+2 penalty) + snapshot round-trip.
            combo.PutGlassesOn(sim, shiki, startCooldown: false);
            d.Schizophrenia.StopInvisibleBigBob(sim, shiki);
            sim.ClearHallucinationSquashesFor(shiki.Id);
            int blackoutStartStacks = d.NanayaStacks(shiki);
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.StreetBlackout, ignoreAloneCheck: true));
            Assert.IsTrue(d.Schizophrenia.BlackoutGlassesArmed);
            StepSeconds(sim, d.Schizophrenia.StreetBlackoutWarnDuration + 0.1f);
            Assert.AreEqual(TohnoSchizoSubPhase.Active, d.Schizophrenia.SubPhase);
            Assert.IsTrue(ill.TryGetLocalIllusionState(shiki, out var boSt));
            Assert.IsTrue(boSt.StreetBlackoutActive);
            Assert.AreEqual(LocalIllusionHint.StreetBlackout, boSt.Hint);
            Assert.GreaterOrEqual(boSt.StreetBlackout01, 0.99f);
            var boClone = SimTest.RoundTrip(sim);
            var boCloneSchizo = TohnoShikiD.Of(boClone.GetUnit(shiki.Id)).Schizophrenia;
            Assert.AreEqual(TohnoSchizoKind.StreetBlackout, boCloneSchizo.ActiveKind);
            Assert.IsTrue(boCloneSchizo.BlackoutGlassesArmed);

            // Counterplay A: stand under the last burning streetlamp for HoldNeed -> resolves with 0 stacks.
            shiki.Position = boSt.StreetBlackoutLampPos;
            StepSeconds(sim, d.Schizophrenia.StreetBlackoutHoldNeed + 0.15f);
            Assert.AreEqual(TohnoSchizoSubPhase.Aftermath, d.Schizophrenia.SubPhase, "Holding under safe lamp must resolve StreetBlackout.");
            Assert.AreEqual(blackoutStartStacks, d.NanayaStacks(shiki));
            StepSeconds(sim, 0.65f);
            Assert.AreEqual(TohnoSchizoKind.None, d.Schizophrenia.ActiveKind);

            // Counterplay B: removing glasses (D) slices StreetBlackout immediately with 0 stacks.
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.StreetBlackout, ignoreAloneCheck: true));
            StepSeconds(sim, d.Schizophrenia.StreetBlackoutWarnDuration + 0.1f);
            combo.Execute(sim, shiki, default);
            StepSeconds(sim, 0.1f);
            Assert.AreEqual(TohnoSchizoSubPhase.Aftermath, d.Schizophrenia.SubPhase, "Taking glasses OFF must slice StreetBlackout immediately.");
            Assert.AreEqual(blackoutStartStacks, d.NanayaStacks(shiki));
            StepSeconds(sim, 0.65f);
            Assert.AreEqual(TohnoSchizoKind.None, d.Schizophrenia.ActiveKind);

            // Failure: ignoring StreetBlackout until expiry adds StreetBlackoutPenaltyStacks (+2 Nanaya).
            combo.PutGlassesOn(sim, shiki, startCooldown: false);
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.StreetBlackout, ignoreAloneCheck: true));
            StepSeconds(sim, d.Schizophrenia.StreetBlackoutWarnDuration + d.Schizophrenia.StreetBlackoutDuration + 0.2f);
            Assert.AreEqual(blackoutStartStacks + d.Schizophrenia.StreetBlackoutPenaltyStacks, d.NanayaStacks(shiki), "Ignoring StreetBlackout until timeout must add penalty stacks.");
        }

        [Test]
        public void Round8VoidTrial_TriggersOnRound8_RequiresMysticEyesForTrail_AndEscapesToDuelLobby()
        {
            var nav = TestData.FuyukiNav();
            Assert.AreEqual(MapNavGrid.ZoneVoid, nav.ZoneId(MapNavGrid.VoidArenaCenter.X, MapNavGrid.VoidArenaCenter.Y),
                "Fuyuki nav must stamp procedural ZoneVoid.");

            // 1. Without Schizophrenic Route, Round 8 Duel skips Void Trial and goes straight to Duel Lobby 0.
            var simNormal = new Simulation(nav: nav);
            simNormal.Rounds.Enabled = true;
            var normalShiki = SpawnTohno(simNormal, 0, Vector2.Zero);
            simNormal.Spawn(1, new Vector2(400f, 0f), 2000f, 340f, Loadouts.Ikki);
            simNormal.StartDuelEventRound(showBriefing: false);
            Assert.IsFalse(TohnoShikiD.Of(normalShiki).VoidTrial.IsActive, "Non-schizo Tohno must skip Round 8 Void Trial.");
            Assert.AreEqual(MapNavGrid.ZoneDuelLobby0, nav.ZoneId(normalShiki.Position.X, normalShiki.Position.Y));

            // 2. On Schizophrenic Route, Round 8 automatically enters the Abandoned Tohno Mansion Void Trial!
            var sim = new Simulation(nav: nav);
            sim.Rounds.Enabled = true;
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 340f, Loadouts.Ikki);
            var d = TohnoShikiD.Of(shiki);
            var combo = TohnoShikiCombo.Of(shiki);
            var vt = (IVoidTrialAbility)d;

            d.TohnoStacks = 50;
            d.NanayaBaseStacks = 50;
            d.EnterSchizoRoute(sim, shiki);
            sim.StartDuelEventRound(showBriefing: false);

            Assert.IsTrue(d.VoidTrial.IsActive, "Schizophrenic Route Tohno must enter Round 8 Void Trial automatically.");
            Assert.IsTrue(d.VoidTrial.UsesMansion, "Void Trial on Fuyuki nav must route through Tohno Mansion.");
            Assert.AreEqual(MapNavGrid.ZoneMansion, nav.ZoneId(shiki.Position.X, shiki.Position.Y), "Tohno must be transported into ZoneMansion.");
            Assert.GreaterOrEqual(d.VoidTrial.WaypointCount, 3, "Mansion Void Trial must build a multi-waypoint navigable route.");
            Assert.AreEqual(TohnoVoidTrial.MaxMemoryShards, d.VoidTrial.ShardCount, "Void Mansion must spawn 10 Memory Shards in random rooms.");
            Assert.GreaterOrEqual(d.VoidTrial.FakeDoorCount, 5, "Void Mansion must spawn random Fake Doors.");
            Assert.AreEqual(MapNavGrid.ZoneDuelLobby1, nav.ZoneId(enemy.Position.X, enemy.Position.Y), "Enemy hero should still be in Duel Lobby 1.");
            Assert.IsTrue(shiki.IsHiddenFromMap, "Tohno must be isolated/hidden from outside units during Void Trial.");

            // With glasses ON inside Void, vision is tightly capped to 500 u and footprints stay hidden.
            Assert.AreEqual(TohnoVoidTrial.VoidGlassesOnVisionRadius, sim.GetUnitVision(shiki).Radius, 1e-2f,
                "Glasses-ON vision in Void must be 500 u.");
            Assert.IsTrue(vt.TryGetVoidTrialState(shiki, out var stOff));
            Assert.IsFalse(stOff.RevealTrail, "Footprints must stay hidden while glasses are ON.");

            // Bumping a Fake Door marks it Triggered cleanly.
            Assert.IsTrue(d.VoidTrial.TryGetFakeDoor(0, out var fdBefore));
            Assert.IsFalse(fdBefore.Triggered);
            shiki.Position = fdBefore.Position;
            StepSeconds(sim, 0.05f);
            Assert.IsTrue(d.VoidTrial.TryGetFakeDoor(0, out var fdAfter));
            Assert.IsTrue(fdAfter.Triggered, "Walking into a Fake Door must trigger its bump feedback.");

            // Combat Q must be blocked inside Void, while Mystic Eyes work even during Duel pre-fight.
            int eyesIndex = Loadouts.Slots(Loadouts.TohnoShiki)[stOff.ToggleSlotIndex];
            Assert.IsFalse(sim.Apply(shiki, Order.Cast(0, shiki.Position + new Vector2(200f, 0f))), "Combat Q must be blocked in Void Trial.");
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(eyesIndex, Vector2.Zero)), "Mystic Eyes toggle must work inside Round 8 Void Trial.");
            StepSeconds(sim, combo.CastTime + 0.1f);
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki), "Mystic Eyes must activate after cast.");
            Assert.Greater(sim.GetUnitVision(shiki).Radius, TohnoVoidTrial.VoidGlassesOnVisionRadius + 500f, "Mystic Eyes must lift the 500 u glasses-ON cap.");
            Assert.IsTrue(vt.TryGetVoidTrialState(shiki, out var stOn));
            Assert.IsTrue(stOn.RevealTrail, "Footprints and Exit must become visible once Mystic Eyes are active.");

            // Mystic Eyes must erode permanent vision inside Round 8 Void at EffectiveVisionDecayPerSecond.
            float permBefore = combo.PermanentVisionRadius;
            float expectedDecay = combo.EffectiveVisionDecayPerSecond(shiki) * 2.0f;
            StepSeconds(sim, 2.0f);
            Assert.AreEqual(permBefore - expectedDecay, combo.PermanentVisionRadius, 2.0f,
                "Mystic Eyes must erode permanent vision inside Round 8 Void.");

            // Collecting Memory Shards increments MemoryShardsCollected (+2.5% Round 10 chance each).
            Assert.IsTrue(d.VoidTrial.TryGetShard(0, out var sh0));
            shiki.Position = sh0.Position;
            StepSeconds(sim, 0.05f);
            Assert.AreEqual(1, d.MemoryShardsCollected, "Picking up a Memory Shard must increment match-persistent MemoryShardsCollected.");
            Assert.AreEqual(1, d.VoidTrial.ShardsCollectedThisTrial);

            // Walking to the Exit WITHOUT the Mansion Key must NOT escape!
            shiki.Position = d.VoidTrial.ExitPosition;
            StepSeconds(sim, 0.1f);
            Assert.AreEqual(TohnoVoidTrialPhase.Searching, d.VoidTrial.Phase, "Exit must stay locked until the Mansion Key is collected.");
            Assert.Greater(d.VoidTrial.ExitLockedNoticeRemaining, 0f);

            // Pick up the Mansion Key -> holding at Exit turns the key in the lock (1.4 s) and escapes cleanly to Duel Lobby 0!
            shiki.Position = d.VoidTrial.KeyPosition;
            StepSeconds(sim, 0.05f);
            Assert.IsTrue(d.VoidTrial.KeyCollected, "Walking onto the Mansion Key must collect it.");

            shiki.Position = d.VoidTrial.ExitPosition;
            StepSeconds(sim, 0.45f);
            Assert.AreEqual(TohnoVoidTrialPhase.Searching, d.VoidTrial.Phase, "Exit lock must require holding for 1.4 s unlock channel.");
            Assert.Greater(d.VoidTrial.ExitUnlockProgress01, 0.2f, "Exit lock progress must advance while holding at Exit with Key.");

            StepSeconds(sim, TohnoVoidTrial.ExitUnlockDuration);
            Assert.AreEqual(TohnoVoidTrialPhase.Escaped, d.VoidTrial.Phase, "Exit must unlock once 1.4 s key-turn finishes.");

            StepSeconds(sim, TohnoVoidTrial.FinishFadeDuration + 0.1f);
            Assert.IsFalse(d.VoidTrial.IsActive, "Void Trial must end cleanly after escape transition.");
            Assert.AreEqual(MapNavGrid.ZoneDuelLobby0, nav.ZoneId(shiki.Position.X, shiki.Position.Y),
                "Escaping Round 8 Void while Duel is active should return Tohno to Duel Lobby 0.");
            Assert.IsFalse(TohnoShikiCombo.IsActive(shiki), "Glasses should be back on without penalty upon exiting Void.");
            Assert.AreEqual(0f, combo.CooldownRemaining, 1e-4f, "Exiting Void must not impose a 60 s cooldown on Mystic Eyes.");
            Assert.AreEqual(1, d.MemoryShardsCollected, "Collected Memory Shards must persist after escaping Void.");
        }

        [Test]
        public void Round8VoidTrial_SnapshotRoundTripsFullTrailState()
        {
            var nav = TestData.FuyukiNav();
            var sim = new Simulation(nav: nav);
            var shiki = SpawnTohno(sim, 0, new Vector2(100f, 100f));
            var d = TohnoShikiD.Of(shiki);
            d.TohnoStacks = 50;
            d.NanayaBaseStacks = 50;
            d.EnterSchizoRoute(sim, shiki);

            Assert.IsTrue(d.VoidTrial.TryEnter(sim, shiki, d, forceSandbox: true));
            StepSeconds(sim, 0.5f);

            var clone = SimTest.RoundTrip(sim);
            var cd = TohnoShikiD.Of(clone.GetUnit(shiki.Id));

            Assert.AreEqual(d.SchizoRouteActive, cd.SchizoRouteActive);
            Assert.AreEqual(d.MemoryShardsCollected, cd.MemoryShardsCollected);
            Assert.AreEqual(d.VoidTrial.Phase, cd.VoidTrial.Phase);
            Assert.AreEqual(d.VoidTrial.Elapsed, cd.VoidTrial.Elapsed, 1e-4f);
            Assert.AreEqual(d.VoidTrial.Duration, cd.VoidTrial.Duration, 1e-4f);
            Assert.AreEqual(d.VoidTrial.WaypointCount, cd.VoidTrial.WaypointCount);
            Assert.AreEqual(d.VoidTrial.KeyWaypointIndex, cd.VoidTrial.KeyWaypointIndex);
            Assert.AreEqual(d.VoidTrial.ExitPosition, cd.VoidTrial.ExitPosition);
            Assert.AreEqual(d.VoidTrial.KeyPosition, cd.VoidTrial.KeyPosition);
            Assert.AreEqual(d.VoidTrial.KeyCollected, cd.VoidTrial.KeyCollected);
            Assert.AreEqual(d.VoidTrial.FakeDoorCount, cd.VoidTrial.FakeDoorCount);
            Assert.AreEqual(d.VoidTrial.ShardCount, cd.VoidTrial.ShardCount);
            for (int i = 0; i < d.VoidTrial.WaypointCount; i++)
                Assert.AreEqual(d.VoidTrial.GetWaypoint(i), cd.VoidTrial.GetWaypoint(i));
            Assert.AreEqual(d.VoidTrial.PhantomCount, cd.VoidTrial.PhantomCount);
            Assert.AreEqual(d.VoidTrial.PhantomsHitCount, cd.VoidTrial.PhantomsHitCount);
            for (int i = 0; i < d.VoidTrial.PhantomCount; i++)
            {
                Assert.IsTrue(d.VoidTrial.TryGetPhantom(i, out var p0));
                Assert.IsTrue(cd.VoidTrial.TryGetPhantom(i, out var p1));
                Assert.AreEqual(p0.Active, p1.Active);
                Assert.AreEqual(p0.Position.X, p1.Position.X, 1e-3f);
                Assert.AreEqual(p0.Position.Y, p1.Position.Y, 1e-3f);
            }
            for (int i = 0; i < d.VoidTrial.FakeDoorCount; i++)
            {
                Assert.IsTrue(d.VoidTrial.TryGetFakeDoor(i, out var fd0));
                Assert.IsTrue(cd.VoidTrial.TryGetFakeDoor(i, out var fd1));
                Assert.AreEqual(fd0.Position, fd1.Position);
                Assert.AreEqual(fd0.FacingYawDeg, fd1.FacingYawDeg, 1e-3f);
                Assert.AreEqual(fd0.Triggered, fd1.Triggered);
            }
            for (int i = 0; i < d.VoidTrial.ShardCount; i++)
            {
                Assert.IsTrue(d.VoidTrial.TryGetShard(i, out var s0));
                Assert.IsTrue(cd.VoidTrial.TryGetShard(i, out var s1));
                Assert.AreEqual(s0.Position, s1.Position);
                Assert.AreEqual(s0.Collected, s1.Collected);
            }
        }

        [Test]
        public void Round8VoidTrial_RunningNanayaPhantoms_StayStrictlySeparate_AndGrantThreeNanayaStacksEach()
        {
            var nav = TestData.FuyukiNav();
            var sim = new Simulation(nav: nav);
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var d = TohnoShikiD.Of(shiki);

            Assert.IsTrue(d.VoidTrial.TryEnter(sim, shiki, d, forceSandbox: true));
            Assert.AreEqual(1, d.VoidTrial.PhantomCount, "Mansion Void Trial must start calmly with 1 solitary walking Nanaya phantom.");
            float initY = nav.GroundHeight(shiki.Position.X, shiki.Position.Y);
            Assert.IsTrue(d.VoidTrial.TrySpawnFleetingPhantom(sim, shiki, initY), "A second solitary walking phantom must be able to spawn in another wing.");
            Assert.AreEqual(2, d.VoidTrial.PhantomCount);

            // Every pair of phantoms on the same floor must stay strictly separated (>= PhantomMinSeparation) so clones never run together.
            float minSepSq = TohnoVoidTrial.PhantomMinSeparation * TohnoVoidTrial.PhantomMinSeparation;
            for (int a = 0; a < d.VoidTrial.PhantomCount; a++)
            {
                Assert.IsTrue(d.VoidTrial.TryGetPhantomPatrol(a, out var a1, out var b1, out float f1));
                for (int b = a + 1; b < d.VoidTrial.PhantomCount; b++)
                {
                    Assert.IsTrue(d.VoidTrial.TryGetPhantomPatrol(b, out var a2, out var b2, out float f2));
                    if (System.MathF.Abs(f1 - f2) < TohnoVoidTrial.PhantomFloorTolerance)
                    {
                        float segDistSq = TohnoVoidTrial.SegmentDistanceSquared(a1, b1, a2, b2);
                        Assert.GreaterOrEqual(segDistSq, minSepSq - 1f,
                            $"Same-floor phantoms {a} and {b} must remain separated (dist={System.MathF.Sqrt(segDistSq):0}u < {TohnoVoidTrial.PhantomMinSeparation:0}u).");
                    }
                }
            }

            Assert.IsTrue(d.VoidTrial.TryGetPhantom(0, out var before0));
            Assert.IsTrue(before0.Active);
            StepSeconds(sim, 0.4f);
            Assert.IsTrue(d.VoidTrial.TryGetPhantom(0, out var after0));
            Assert.Greater(Vector2.Distance(before0.Position, after0.Position), 60f, "Nanaya phantom must sprint along its one-way path.");

            // Running into phantom #0 grants +3 Nanaya stacks and consumes that phantom (no double-proc).
            int stacks0 = d.NanayaStacks(shiki);
            shiki.Position = after0.Position;
            StepSeconds(sim, 0.05f);
            Assert.AreEqual(stacks0 + TohnoVoidTrial.PhantomNanayaStackGain, d.NanayaStacks(shiki), "Colliding with first Nanaya phantom must grant +3 Nanaya stacks.");
            Assert.AreEqual(1, d.VoidTrial.PhantomsHitCount);
            Assert.IsTrue(d.VoidTrial.TryGetPhantom(0, out var consumed0));
            Assert.IsFalse(consumed0.Active, "Consumed Nanaya phantom must vanish after hit.");

            // Stepping again on the same spot must NOT grant extra stacks.
            StepSeconds(sim, 0.1f);
            Assert.AreEqual(stacks0 + TohnoVoidTrial.PhantomNanayaStackGain, d.NanayaStacks(shiki));

            // Running into phantom #1 grants another +3 Nanaya stacks (+6 total).
            Assert.IsTrue(d.VoidTrial.TryGetPhantom(1, out var p1));
            Assert.IsTrue(p1.Active);
            shiki.Position = p1.Position;
            StepSeconds(sim, 0.05f);
            Assert.AreEqual(stacks0 + TohnoVoidTrial.PhantomNanayaStackGain * 2, d.NanayaStacks(shiki), "Colliding with second Nanaya phantom must grant another +3 Nanaya stacks.");
            Assert.AreEqual(2, d.VoidTrial.PhantomsHitCount);

            // After vanishing, a fresh solitary walking Nanaya apparition respawns elsewhere and vanishes cleanly at end of its one-way walk (no ping-pong!).
            int respawnedSlot = -1;
            int maxPollSteps = (int)((TohnoVoidTrial.PhantomRespawnMaxDelay + 1.5f) / 0.25f);
            for (int step = 0; step < maxPollSteps && respawnedSlot < 0; step++)
            {
                StepSeconds(sim, 0.25f);
                for (int i = 0; i < d.VoidTrial.PhantomCount; i++)
                {
                    if (d.VoidTrial.TryGetPhantom(i, out var rp) && rp.Active) { respawnedSlot = i; break; }
                }
            }
            Assert.GreaterOrEqual(respawnedSlot, 0, "A fresh solitary walking Nanaya apparition must respawn elsewhere after previous ones vanish.");
            Assert.IsTrue(d.VoidTrial.TryGetPhantom(respawnedSlot, out var rpStart));
            bool vanishedOrReplaced = false;
            float prevAge = rpStart.Age;
            for (int k = 0; k < 65; k++)
            {
                StepSeconds(sim, 0.1f);
                Assert.IsTrue(d.VoidTrial.TryGetPhantom(respawnedSlot, out var rpCur));
                if (!rpCur.Active || rpCur.Age < prevAge)
                {
                    vanishedOrReplaced = true;
                    break;
                }
                Assert.Greater(Vector2.Dot(rpCur.Facing, rpStart.Facing), 0.95f,
                    "One-way walking Nanaya apparition must never reverse direction.");
                prevAge = rpCur.Age;
            }
            Assert.IsTrue(vanishedOrReplaced,
                "One-way walking Nanaya apparition must vanish after finishing its walk instead of ping-ponging.");

            // VoidTrialViewState publishes live VisionFraction01 for the minimalist Mystic Eyes bar.
            Assert.IsTrue(((IVoidTrialAbility)d).TryGetVoidTrialState(shiki, out var vs0));
            Assert.AreEqual(1f, vs0.VisionFraction01, 1e-3f);
            int eyesIdx = shiki.abilities.IndexOf(TohnoShikiCombo.Of(shiki));
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(eyesIdx, shiki.Position)));
            StepSeconds(sim, 5.0f);
            Assert.IsTrue(((IVoidTrialAbility)d).TryGetVoidTrialState(shiki, out var vs1));
            Assert.Less(vs1.VisionFraction01, 0.98f, "VoidTrialViewState.VisionFraction01 must drop as Mystic Eyes burn down.");
        }

        [Test]
        public void Round10TohnoMansionEvent_ChanceFormulaAndStubTrigger_RequiresSchizoRoute()
        {
            var nav = TestData.FuyukiNav();
            var sim = new Simulation(nav: nav);
            sim.Rounds.Enabled = true;
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 340f, Loadouts.Ikki);
            var d = TohnoShikiD.Of(shiki);

            // 1. Without Schizophrenic Route: chance is strictly 0% even with 6-round deficit, shards, escape, 90 Nanaya, & low vision.
            sim.Rounds.Team0Score = 0;
            sim.Rounds.Team1Score = 6;
            d.NanayaBaseStacks = 90;
            d.MemoryShardsCollected = 10;
            d.VoidMansionEscaped = true;
            var eyes = TohnoShikiCombo.Of(shiki);
            eyes.PermanentVisionRadius = 600f;
            Assert.AreEqual(0f, d.ComputeTohnoMansionEventChance(sim, shiki), 1e-4f,
                "Round 10 Mansion Event chance must be 0% without Schizophrenic Route.");

            // 2. Activate Schizophrenic Route -> verify exact 6-factor chance math, boundaries, & snapshot sync.
            d.TohnoStacks = 50;
            d.NanayaBaseStacks = 50;
            d.MemoryShardsCollected = 0;
            eyes.PermanentVisionRadius = eyes.StartVisionRadius;
            sim.Rounds.Team0Score = 3;
            sim.Rounds.Team1Score = 3;
            d.EnterSchizoRoute(sim, shiki);

            var ch0 = d.ComputeTohnoMansionEventChanceBreakdown(sim, shiki);
            Assert.AreEqual(20.0f, ch0.BaseChancePct, 1e-4f);
            Assert.AreEqual(20.0f, ch0.TotalChancePct, 1e-4f);
            Assert.AreEqual(0f, ch0.RoundDiffPct, 1e-4f);
            Assert.AreEqual(0f, ch0.SchizoRoundsPct, 1e-4f);
            Assert.AreEqual(0f, ch0.ShardPct, 1e-4f);
            Assert.AreEqual(0f, ch0.VoidEscapePct, 1e-4f);
            Assert.AreEqual(0f, ch0.MadnessPct, 1e-4f);
            Assert.AreEqual(0f, ch0.LowVisionPct, 1e-4f);

            // Leading 6-0 -> 0% round diff bonus (only enemy lead raises chance).
            sim.Rounds.Team0Score = 6;
            sim.Rounds.Team1Score = 0;
            Assert.AreEqual(0f, d.ComputeTohnoMansionEventChanceBreakdown(sim, shiki).RoundDiffPct, 1e-4f);

            // Trailing 0-4 -> 20% base + 4 * 2.5% = 30%; trailing 0-8 -> capped at 6 * 2.5% = 15% (+20% base = 35%).
            sim.Rounds.Team0Score = 0;
            sim.Rounds.Team1Score = 4;
            Assert.AreEqual(10.0f, d.ComputeTohnoMansionEventChanceBreakdown(sim, shiki).RoundDiffPct, 1e-4f);
            Assert.AreEqual(30.0f, d.ComputeTohnoMansionEventChance(sim, shiki), 1e-4f);
            sim.Rounds.Team1Score = 8;
            var chTrail = d.ComputeTohnoMansionEventChanceBreakdown(sim, shiki);
            Assert.AreEqual(35.0f, chTrail.TotalChancePct, 1e-4f);
            Assert.AreEqual(15.0f, chTrail.RoundDiffPct, 1e-4f);

            // Rounds spent in 3rd route: +3.5% per round (4 rounds -> +14%, running total 49%).
            d.SchizoRoundsCount = 4;
            var chRounds = d.ComputeTohnoMansionEventChanceBreakdown(sim, shiki);
            Assert.AreEqual(14.0f, chRounds.SchizoRoundsPct, 1e-4f);
            Assert.AreEqual(49.0f, chRounds.TotalChancePct, 1e-4f);

            // Memory shards: 10 * 1.75% = +17.5% (capped at 10; running total 66.5%).
            d.MemoryShardsCollected = 10;
            var chShards = d.ComputeTohnoMansionEventChanceBreakdown(sim, shiki);
            Assert.AreEqual(17.5f, chShards.ShardPct, 1e-4f);
            Assert.AreEqual(66.5f, chShards.TotalChancePct, 1e-4f);

            // Void Mansion escape (requires key -> Exit): +5% once (running total 71.5%).
            d.MarkVoidMansionEscaped(sim, shiki);
            var chEsc = d.ComputeTohnoMansionEventChanceBreakdown(sim, shiki);
            Assert.AreEqual(5.0f, chEsc.VoidEscapePct, 1e-4f);
            Assert.AreEqual(71.5f, chEsc.TotalChancePct, 1e-4f);

            // Brink of Madness: 79 -> +0%, 80 -> +5%, 89 -> +5%, 90 -> +10% (running total 81.5%).
            d.NanayaBaseStacks = 79;
            Assert.AreEqual(0f, d.ComputeTohnoMansionEventChanceBreakdown(sim, shiki).MadnessPct, 1e-4f);
            d.NanayaBaseStacks = 80;
            Assert.AreEqual(5.0f, d.ComputeTohnoMansionEventChanceBreakdown(sim, shiki).MadnessPct, 1e-4f);
            d.NanayaBaseStacks = 89;
            Assert.AreEqual(5.0f, d.ComputeTohnoMansionEventChanceBreakdown(sim, shiki).MadnessPct, 1e-4f);
            d.NanayaBaseStacks = 90;
            var chMad = d.ComputeTohnoMansionEventChanceBreakdown(sim, shiki);
            Assert.AreEqual(10.0f, chMad.MadnessPct, 1e-4f);
            Assert.AreEqual(81.5f, chMad.TotalChancePct, 1e-4f);

            // Low Mystic Eyes vision: 900 -> +0%, <900 -> +5% (running total 86.5%).
            eyes.PermanentVisionRadius = 900f;
            Assert.AreEqual(0f, d.ComputeTohnoMansionEventChanceBreakdown(sim, shiki).LowVisionPct, 1e-4f);
            eyes.PermanentVisionRadius = 899f;
            var chVis = d.ComputeTohnoMansionEventChanceBreakdown(sim, shiki);
            Assert.AreEqual(5.0f, chVis.LowVisionPct, 1e-4f);
            Assert.AreEqual(86.5f, chVis.TotalChancePct, 1e-4f);

            var preRoundTrip = SimTest.RoundTrip(sim);
            var cloneShiki = preRoundTrip.GetUnit(shiki.Id);
            var cloneD = TohnoShikiD.Of(cloneShiki);
            var cloneChance = cloneD.ComputeTohnoMansionEventChanceBreakdown(preRoundTrip, cloneShiki);
            Assert.IsTrue(cloneD.VoidMansionEscaped, "VoidMansionEscaped must survive snapshot round-trip.");
            Assert.AreEqual(20.0f, cloneChance.BaseChancePct, 1e-4f);
            Assert.AreEqual(14.0f, cloneChance.SchizoRoundsPct, 1e-4f);
            Assert.AreEqual(17.5f, cloneChance.ShardPct, 1e-4f);
            Assert.AreEqual(5.0f, cloneChance.VoidEscapePct, 1e-4f);
            Assert.AreEqual(5.0f, cloneChance.LowVisionPct, 1e-4f);
            Assert.AreEqual(86.5f, cloneChance.TotalChancePct, 1e-4f);

            // 3. Round 10 Mansion Event stub starts cleanly, teleports heroes into ZoneMansion, opens briefing, and round-trips snapshots.
            sim.StartTohnoMansionEventRound(showBriefing: true);
            Assert.IsTrue(sim.Rounds.TohnoMansionEvent.Active, "Round 10 Mansion Event stub must activate.");
            Assert.AreEqual(TohnoMansionEventState.EventRound, sim.Rounds.RoundNumber);
            Assert.AreEqual(RoundEventId.Round10TohnoMansion, sim.Rounds.EventBriefing.EventId);
            Assert.AreEqual(MapNavGrid.ZoneMansion, nav.ZoneId(shiki.Position.X, shiki.Position.Y));
            Assert.AreEqual(MapNavGrid.ZoneMansion, nav.ZoneId(enemy.Position.X, enemy.Position.Y));

            var clone = SimTest.RoundTrip(sim);
            Assert.IsTrue(clone.Rounds.TohnoMansionEvent.Active);
            Assert.AreEqual(RoundEventId.Round10TohnoMansion, clone.Rounds.EventBriefing.EventId);

            sim.EndRound(0);
            Assert.IsFalse(sim.Rounds.TohnoMansionEvent.Active, "Ending Round 10 must deactivate TohnoMansionEvent cleanly.");
        }

        [Test]
        public void VoidTrial_FirstPersonMoveFacing_PreservesLookFacingAndSlidesAlongWalls()
        {
            var nav = TestData.FuyukiNav();
            var sim = new Simulation(nav: nav);
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var d = TohnoShikiD.Of(shiki);
            SetNanayaStacks(shiki, 60);

            Assert.IsTrue(d.VoidTrial.TryEnter(sim, shiki, d, forceSandbox: true));
            Assert.IsTrue(sim.IsInVoidTrial(shiki));

            // Pick a guaranteed walkable strafe direction perpendicular to look yaw.
            var startPos = shiki.Position;
            Vector2 strafeDir = Vector2.Zero;
            float lookYaw = 0f;
            Vector2[] candidates = { new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f) };
            foreach (var cand in candidates)
            {
                if (nav.TraceSegment(startPos, startPos + cand * 120f, out _))
                {
                    strafeDir = cand;
                    lookYaw = System.MathF.Atan2(cand.X, -cand.Y); // 90 deg from strafe direction
                    break;
                }
            }
            Assert.Greater(strafeDir.LengthSquared(), 0.5f, "Void spawn should have open corridor space.");

            var expectedLook = new Vector2(System.MathF.Cos(lookYaw), System.MathF.Sin(lookYaw));
            Assert.IsTrue(sim.Apply(shiki, Order.MoveFacing(startPos + strafeDir * 180f, lookYaw)));
            StepSeconds(sim, 0.25f);

            float movedAlongStrafe = Vector2.Dot(shiki.Position - startPos, strafeDir);
            Assert.Greater(movedAlongStrafe, 40f, "Direct FPS MoveFacing must advance smoothly inside Void Mansion.");
            Assert.Greater(Vector2.Dot(shiki.Facing, expectedLook), 0.98f,
                "Strafing in Void first-person must preserve look facing instead of turning toward movement.");
            Assert.AreEqual(MapNavGrid.ZoneMansion, nav.ZoneId(shiki.Position.X, shiki.Position.Y));

            // StandFacing stops movement immediately and rotates facing without needing A* pathing.
            float newYaw = lookYaw + System.MathF.PI * 0.5f;
            var expectedNewLook = new Vector2(System.MathF.Cos(newYaw), System.MathF.Sin(newYaw));
            Assert.IsTrue(sim.Apply(shiki, Order.StandFacing(newYaw).WithNoCancel()));
            Assert.IsFalse(shiki.MoveTarget.HasValue, "StandFacing must halt MoveTarget immediately.");
            Assert.Greater(Vector2.Dot(shiki.Facing, expectedNewLook), 0.98f, "StandFacing must update facing immediately.");
        }

        [Test]
        public void VoidTrial_BlocksAllExtraneousSkillsMasterItemsAndEconomy()
        {
            var nav = TestData.FuyukiNav();
            var sim = new Simulation(nav: nav);
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var master = sim.SpawnMaster(shiki, Loadouts.Rin);
            var d = TohnoShikiD.Of(shiki);
            SetNanayaStacks(shiki, 60);
            shiki.Gold = 20000;
            shiki.SetTalentCurrency(TalentTier.Yellow, 5);
            var shopItem = ItemCatalog.BaseShopItems[0];
            sim.TryAddItem(shiki, shopItem, preferMain: true);

            Assert.IsTrue(d.VoidTrial.TryEnter(sim, shiki, d, forceSandbox: true));

            int qIdx = shiki.abilities.IndexOf(TohnoShikiQ.Of(shiki));
            int wIdx = shiki.abilities.IndexOf(TohnoShikiW.Of(shiki));
            int eyesIdx = shiki.abilities.IndexOf(TohnoShikiCombo.Of(shiki));

            // All non-Mystic-Eyes skills, Master orders, items, stops, attacks, economy & talents are blocked.
            Assert.IsFalse(sim.Apply(shiki, Order.Cast(qIdx, shiki.Position + new Vector2(200f, 0f))), "Q must be blocked in Void.");
            Assert.IsFalse(sim.Apply(shiki, Order.Cast(wIdx, shiki.Position + new Vector2(200f, 0f))), "W must be blocked in Void.");
            Assert.IsFalse(sim.Apply(shiki, Order.Cast(0, shiki.Position).WithMaster(true)), "Master cast must be blocked in Void.");
            Assert.IsFalse(sim.Apply(shiki, Order.Move(shiki.Position + new Vector2(100f, 0f)).WithMaster(true)), "Master move must be blocked in Void.");
            Assert.IsFalse(sim.Apply(shiki, Order.UseItem(0, shiki.Position)), "Items must be blocked in Void.");
            Assert.IsFalse(sim.Apply(shiki, Order.AttackMove(shiki.Position + new Vector2(100f, 0f))), "AttackMove must be blocked in Void.");
            Assert.IsFalse(sim.Apply(shiki, Order.Stop()), "Stop must be blocked in Void.");
            Assert.IsFalse(sim.Apply(shiki, Order.Interact(shiki.Position)), "Interact must be blocked in Void.");
            Assert.IsFalse(sim.Apply(shiki, Order.WeaponSwitch(0)), "WeaponSwitch must be blocked in Void.");
            Assert.IsFalse(sim.Apply(shiki, Order.QteInput(QteKey.Q)), "QTE input must be blocked in Void.");
            Assert.IsFalse(sim.BuyShopItem(shiki, shopItem), "Shop buy must be blocked in Void.");
            Assert.IsFalse(sim.UnlockTalent(shiki, 0), "Talent unlock must be blocked in Void.");
            Assert.IsFalse(sim.SelectMasterRoute(master, 1), "Master route select must be blocked in Void.");

            // Mystic Eyes toggle still works cleanly.
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(eyesIdx, shiki.Position)), "Mystic Eyes must remain usable in Void.");
        }

        [Test]
        public void VoidTrial_RandomInteriorRoomSpawn_AndGuidingTohnoEchoesLeadHarmlessly()
        {
            var nav = TestData.FuyukiNav();
            var distinctSpawns = new System.Collections.Generic.HashSet<int>();
            for (int seed = 1; seed <= 12; seed++)
            {
                var sim = new Simulation(nav: nav);
                for (int s = 0; s < seed * 7; s++) sim.Step();
                var shiki = SpawnTohno(sim, 0, Vector2.Zero);
                var d = TohnoShikiD.Of(shiki);
                SetNanayaStacks(shiki, 60);

                Assert.IsTrue(d.VoidTrial.TryEnter(sim, shiki, d, forceSandbox: true));
                Assert.AreEqual(MapNavGrid.ZoneMansion, nav.ZoneId(shiki.Position.X, shiki.Position.Y));
                // Spawn must be an interior room (never South Forecourt y < -2900 or North Rose Garden |x| < 500 & y > 1800).
                var rel = shiki.Position - MapNavGrid.MansionCenter;
                Assert.IsFalse(rel.Y < -2880f && System.MathF.Abs(rel.X) < 1200f, "Spawn must be an interior room, not South Forecourt.");
                Assert.IsFalse(rel.Y > 1800f && System.MathF.Abs(rel.X) < 800f, "Spawn must be an interior room, not North Rose Garden.");
                distinctSpawns.Add(((int)System.MathF.Round(rel.X / 500f) * 31) ^ (int)System.MathF.Round(rel.Y / 500f));
            }
            Assert.GreaterOrEqual(distinctSpawns.Count, 3, "Void spawn should vary across random mansion rooms.");

            // Verify guiding Tohno echoes spawn, move toward Key/Shard/Exit, round-trip snapshots, and never add Nanaya stacks.
            var sim2 = new Simulation(nav: nav);
            var shiki2 = SpawnTohno(sim2, 0, Vector2.Zero);
            var d2 = TohnoShikiD.Of(shiki2);
            SetNanayaStacks(shiki2, 60);
            Assert.IsTrue(d2.VoidTrial.TryEnter(sim2, shiki2, d2, forceSandbox: true));

            StepSeconds(sim2, 1.0f);
            var echoBuf = new VoidGuideEchoViewState[TohnoVoidTrial.MaxGuideEchoes];
            int copied = ((IVoidTrialAbility)d2).CopyVoidGuideEchoes(shiki2, echoBuf);
            Assert.AreEqual(TohnoVoidTrial.MaxGuideEchoes, copied);

            int activeIdx = -1;
            for (int i = 0; i < copied; i++)
                if (echoBuf[i].Active) { activeIdx = i; break; }
            Assert.GreaterOrEqual(activeIdx, 0, "A guiding Tohno echo should spawn shortly after entering the Void.");
            var pos0 = echoBuf[activeIdx].Position;
            Assert.IsTrue(echoBuf[activeIdx].TargetKind == VoidGuideTargetKind.Key || echoBuf[activeIdx].TargetKind == VoidGuideTargetKind.Shard,
                "Before Key pickup, guiding Tohno echoes must lead toward Key or Memory Shards.");

            StepSeconds(sim2, 0.5f);
            ((IVoidTrialAbility)d2).CopyVoidGuideEchoes(shiki2, echoBuf);
            Assert.IsTrue(echoBuf[activeIdx].Active);
            Assert.Greater(Vector2.Distance(pos0, echoBuf[activeIdx].Position), 80f, "Guiding Tohno echo must sprint along its path.");

            // Snapshot round-trip preserves active guiding echoes faithfully.
            var clone = SimTest.RoundTrip(sim2);
            var cloneD = TohnoShikiD.Of(clone.GetUnit(shiki2.Id));
            Assert.IsTrue(cloneD.VoidTrial.TryGetGuideEcho(activeIdx, out var cloneEcho));
            Assert.IsTrue(cloneEcho.Active);
            Assert.AreEqual(echoBuf[activeIdx].TargetKind, cloneEcho.TargetKind);
            Assert.AreEqual(echoBuf[activeIdx].Position.X, cloneEcho.Position.X, 1e-2f);

            // Walking right into a guiding Tohno echo dissolves it harmlessly with ZERO Nanaya stack gain.
            int stacksBefore = d2.NanayaStacks(shiki2);
            shiki2.Position = echoBuf[activeIdx].Position;
            StepSeconds(sim2, 0.10f);
            Assert.AreEqual(stacksBefore, d2.NanayaStacks(shiki2), "Guiding Tohno echo must never add Nanaya stacks.");
            Assert.IsTrue(d2.VoidTrial.TryGetGuideEcho(activeIdx, out var afterTouch));
            Assert.IsFalse(afterTouch.Active, "Guiding Tohno echo should dissolve softly when Shiki catches up to it.");
        }

        [Test]
        public void VoidTrial_MysticEyesFiveSecondCooldown_AndStrashilkaStalkEscapeAndJumpscare()
        {
            var nav = TestData.FuyukiNav();
            var sim = new Simulation(nav: nav);
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var d = TohnoShikiD.Of(shiki);
            var combo = TohnoShikiCombo.Of(shiki);
            int eyesIdx = shiki.abilities.IndexOf(combo);
            SetNanayaStacks(shiki, 60);

            Assert.IsTrue(d.VoidTrial.TryEnter(sim, shiki, d, forceSandbox: true));

            // 1. Turning Mystic Eyes ON in Void is instant (never cancelled by WASD MoveFacing!), and OFF enforces a 5.0 s cooldown.
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(eyesIdx, shiki.Position)));
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki), "Mystic Eyes must open instantaneously inside Void without cast freeze.");
            Assert.IsTrue(sim.Apply(shiki, Order.MoveFacing(shiki.Position + new Vector2(120f, 0f), 0f).WithNoCancel()));
            StepSeconds(sim, 0.45f);
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki), "WASD MoveFacing must never cancel Mystic Eyes in Void.");

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(eyesIdx, shiki.Position)));
            Assert.IsFalse(TohnoShikiCombo.IsActive(shiki), "Pressing again must put glasses back on.");
            Assert.AreEqual(TohnoShikiCombo.VoidGlassesCooldown, combo.CooldownRemaining, 1e-2f,
                "Putting glasses ON in Void must enforce a 5.0 s cooldown.");
            Assert.IsTrue(((IVoidTrialAbility)d).TryGetVoidTrialState(shiki, out var cdState));
            Assert.AreEqual(TohnoShikiCombo.VoidGlassesCooldown, cdState.EyesCooldownRemaining, 0.1f);
            Assert.IsFalse(sim.Apply(shiki, Order.Cast(eyesIdx, shiki.Position)),
                "Mystic Eyes must stay locked during the 5 s Void cooldown.");

            StepSeconds(sim, 5.1f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(eyesIdx, shiki.Position)),
                "Mystic Eyes must become usable again once the 5 s Void cooldown finishes.");
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));

            // 2. Strashilka stalking encounter spawns cleanly, round-trips snapshots, respects grace window, creeps when ignored, and triggers jumpscare when stared at.
            float casterY = nav.GroundHeight(shiki.Position.X, shiki.Position.Y);
            Assert.IsTrue(d.VoidTrial.TrySpawnStrashilka(sim, shiki, casterY, d), "Strashilka must find a valid doorway/corridor ambush spot.");
            Assert.AreEqual(VoidStrashilkaPhase.Stalking, d.VoidTrial.StrashilkaPhase);

            var clone = SimTest.RoundTrip(sim);
            var cloneD = TohnoShikiD.Of(clone.GetUnit(shiki.Id));
            Assert.AreEqual(VoidStrashilkaPhase.Stalking, cloneD.VoidTrial.StrashilkaPhase);
            Assert.AreEqual(d.VoidTrial.StrashilkaPosition.X, cloneD.VoidTrial.StrashilkaPosition.X, 1e-2f);

            // Turning back after the grace window lets Strashilka silently creep closer in the dark.
            Simulation.Face(shiki, shiki.Position - d.VoidTrial.StrashilkaPosition, instant: true);
            float distBeforeCreep = Vector2.Distance(shiki.Position, d.VoidTrial.StrashilkaPosition);
            StepSeconds(sim, TohnoVoidTrial.StrashilkaGraceSeconds + 0.50f);
            if (d.VoidTrial.StrashilkaPhase == VoidStrashilkaPhase.Stalking)
                Assert.Less(Vector2.Distance(shiki.Position, d.VoidTrial.StrashilkaPosition), distBeforeCreep - 10f,
                    "Looking away without retreating must allow Strashilka to creep closer.");

            // Staring straight at Strashilka with Mystic Eyes ON triggers Jumpscare (+4 Nanaya stacks + forces glasses ON with 5 s CD!).
            int stacksBeforeScare = d.NanayaStacks(shiki);
            Simulation.Face(shiki, d.VoidTrial.StrashilkaPosition - shiki.Position, instant: true);
            StepSeconds(sim, TohnoVoidTrial.StrashilkaStareTriggerSeconds + 0.15f);
            Assert.AreEqual(VoidStrashilkaPhase.Jumpscare, d.VoidTrial.StrashilkaPhase,
                "Staring at Strashilka with Mystic Eyes ON must trigger the jumpscare lunge.");
            Assert.AreEqual(stacksBeforeScare + TohnoVoidTrial.StrashilkaNanayaStackPenalty, d.NanayaStacks(shiki),
                "Strashilka jumpscare must add +4 Nanaya stacks.");
            Assert.IsFalse(TohnoShikiCombo.IsActive(shiki), "Strashilka jumpscare must knock Mystic Eyes OFF.");
            Assert.Greater(combo.CooldownRemaining, 4.5f, "Strashilka jumpscare must put Mystic Eyes on 5 s cooldown.");

            // After jumpscare finishes, Strashilka clears back to Inactive.
            StepSeconds(sim, TohnoVoidTrial.StrashilkaJumpscareDuration + 0.1f);
            Assert.AreEqual(VoidStrashilkaPhase.Inactive, d.VoidTrial.StrashilkaPhase);
        }

        [Test]
        public void VoidTrial_SurvivalStance_DecoysSanctuaryBarricadesAndNonEuclideanDoors()
        {
            var nav = TestData.FuyukiNav();
            var sim = new Simulation(nav: nav);
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var d = TohnoShikiD.Of(shiki);
            var combo = TohnoShikiCombo.Of(shiki);
            var vt = (IVoidTrialAbility)d;
            int eyesIdx = shiki.abilities.IndexOf(combo);
            SetNanayaStacks(shiki, 60);

            Assert.IsTrue(d.VoidTrial.TryEnter(sim, shiki, d, forceSandbox: true));

            // 1. Unified random Door Sequence graph (~20 of 24 doors, deterministic destinations, barricaded prerequisite locks, zero traps).
            Span<VoidSequenceDoorViewState> seqBuf = stackalloc VoidSequenceDoorViewState[TohnoVoidTrial.MaxSequenceDoors];
            int seqCnt = vt.CopyVoidSequenceDoors(shiki, seqBuf);
            Assert.GreaterOrEqual(seqCnt, 16, "Mansion Void must redirect almost all doors into a unified random transition sequence.");
            uint seqDoorMask = 0u;
            int lockedIdx = -1;
            int openIdx = -1;
            int lockedTotal = 0;
            for (int i = 0; i < seqCnt; i++)
            {
                ref readonly var step = ref seqBuf[i];
                Assert.AreEqual(i, step.StepIndex);
                Assert.IsFalse((seqDoorMask & (1u << step.DoorIndex)) != 0, "Sequence doors must be distinct.");
                seqDoorMask |= 1u << step.DoorIndex;
                Assert.AreEqual(seqBuf[(i + 1) % seqCnt].DoorIndex, step.DestDoorIndex, "Sequence step k must link deterministically to step k+1.");
                Assert.IsTrue(step.DestExitSign == 1 || step.DestExitSign == -1);
                Assert.AreEqual(MapNavGrid.GetMansionDoorSideRoom(step.DestDoorIndex, step.DestExitSign), step.DestRoomId);
                if (!step.IsUnlocked)
                {
                    lockedTotal++;
                    Assert.GreaterOrEqual(step.RequiredStep, 0);
                    Assert.Less(step.RequiredStep, i, "Unlock prerequisite must be strictly earlier in the sequence (acyclic DAG).");
                    if (lockedIdx < 0) lockedIdx = i;
                }
                else if (openIdx < 0)
                {
                    openIdx = i;
                }
            }
            Assert.GreaterOrEqual(lockedTotal, 3, "Door sequence must barricade several doors behind prerequisite doors.");
            Assert.GreaterOrEqual(lockedIdx, 0);
            Assert.GreaterOrEqual(openIdx, 0);

            // 2a. Locked sequence door physically blocks crossing and refuses to warp until its prerequisite door is traversed.
            ref readonly var lockedStep = ref seqBuf[lockedIdx];
            Vector2 lockedCenter = TohnoVoidMansionData.GetDoorWorldCenter(lockedStep.DoorIndex, out var lockAxis, out _);
            ushort warpBeforeLockBump = d.VoidTrial.WarpSeq;
            shiki.Position = lockedCenter + lockAxis * 12f;
            StepSeconds(sim, 0.05f);
            float lockedPushAxis = System.MathF.Abs(Vector2.Dot(shiki.Position - lockedCenter, lockAxis));
            Assert.GreaterOrEqual(lockedPushAxis, TohnoVoidTrial.BarricadeBlockHalfDepth - 1f,
                "Locked sequence door must physically push Shiki out of the doorway.");
            Assert.AreEqual(warpBeforeLockBump, d.VoidTrial.WarpSeq, "Locked sequence door must not warp before its prerequisite is passed.");

            // 2b. Traverse prerequisite chain to unlock lockedStep (walking through each prerequisite door warps deterministically!).
            var chain = new System.Collections.Generic.List<int>();
            int curReq = lockedStep.RequiredStep;
            while (curReq >= 0)
            {
                chain.Add(curReq);
                curReq = seqBuf[curReq].RequiredStep;
            }
            chain.Reverse();
            for (int c = 0; c < chain.Count; c++)
            {
                int stepToPass = chain[c];
                Assert.IsTrue(d.VoidTrial.TryGetSequenceStep(stepToPass, out var stBefore));
                Assert.IsTrue(stBefore.IsUnlocked, $"Prerequisite step #{stepToPass + 1} must be unlocked in chain order.");
                Vector2 srcDoorPos = TohnoVoidMansionData.GetDoorWorldCenter(stBefore.DoorIndex, out _, out _);
                Vector2 expectedDestPos = TohnoVoidMansionData.ResolveDoorWarpExit(nav, stBefore.DestDoorIndex, stBefore.DestExitSign, out _, out _);
                ushort warpSeqBefore = d.VoidTrial.WarpSeq;
                shiki.Position = srcDoorPos;
                StepSeconds(sim, 0.05f);
                Assert.AreEqual(warpSeqBefore + 1, d.VoidTrial.WarpSeq, "Stepping into an unlocked sequence door must increment WarpSeq.");
                Assert.Less(Vector2.Distance(shiki.Position, expectedDestPos), 48f, "Sequence door must deposit Shiki at its deterministic fixed room side.");
                Assert.IsTrue(d.VoidTrial.TryGetSequenceStep(stepToPass, out var stAfter) && stAfter.Traversed);
                StepSeconds(sim, TohnoVoidTrial.WarpedDoorExitImmunity + 0.1f);
            }

            // 2c. Once prerequisite is passed, the previously locked door unlocks and warps deterministically to its fixed destination!
            Assert.IsTrue(d.VoidTrial.TryGetSequenceStep(lockedIdx, out var unlockedNow));
            Assert.IsTrue(unlockedNow.IsUnlocked, "Locked door must unlock immediately once its prerequisite door has been traversed.");
            Vector2 unlockedDoorPos = TohnoVoidMansionData.GetDoorWorldCenter(unlockedNow.DoorIndex, out _, out _);
            Vector2 unlockedExpectedDest = TohnoVoidMansionData.ResolveDoorWarpExit(nav, unlockedNow.DestDoorIndex, unlockedNow.DestExitSign, out _, out _);
            ushort warpBeforeUnlocked = d.VoidTrial.WarpSeq;
            shiki.Position = unlockedDoorPos;
            StepSeconds(sim, 0.05f);
            Assert.AreEqual(warpBeforeUnlocked + 1, d.VoidTrial.WarpSeq, "Newly unlocked sequence door must warp when crossed.");
            Assert.Less(Vector2.Distance(shiki.Position, unlockedExpectedDest), 48f, "Newly unlocked sequence door must land at its deterministic destination.");

            // Repeating the same sequence door must always land at the exact same fixed destination (never random).
            StepSeconds(sim, TohnoVoidTrial.WarpedDoorExitImmunity + 0.1f);
            shiki.Position = unlockedDoorPos;
            StepSeconds(sim, 0.05f);
            Assert.Less(Vector2.Distance(shiki.Position, unlockedExpectedDest), 48f, "Re-entering the same sequence door must consistently lead to the exact same destination.");

            // 3. Decoy Crimson Shard: +3 Nanaya stacks & knocks Mystic Eyes OFF onto 5 s cooldown.
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(eyesIdx, shiki.Position)));
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));
            Span<VoidDecoyShardViewState> decBuf = stackalloc VoidDecoyShardViewState[TohnoVoidTrial.MaxDecoyShards];
            int decCnt = vt.CopyVoidDecoyShards(shiki, decBuf);
            Assert.GreaterOrEqual(decCnt, 1, "Mansion Void must spawn 1..2 cursed Decoy Crimson Shards.");
            int stacksBeforeDecoy = d.NanayaStacks(shiki);
            shiki.Position = decBuf[0].Position;
            StepSeconds(sim, 0.05f);
            Assert.AreEqual(stacksBeforeDecoy + TohnoVoidTrial.DecoyShardNanayaStackGain, d.NanayaStacks(shiki));
            Assert.IsFalse(TohnoShikiCombo.IsActive(shiki), "Decoy shard trap must knock Mystic Eyes OFF.");
            Assert.Greater(combo.CooldownRemaining, 4.5f, "Decoy shard trap must impose 5 s Mystic Eyes cooldown.");

            // 4. Aoko's Spectacles Sanctuary restores +120 vision radius and clears active Eyes cooldown!
            Assert.IsTrue(d.VoidTrial.SanctuaryActive, "Mansion Void must spawn Aoko's Spectacles Sanctuary.");
            combo.PermanentVisionRadius = combo.StartVisionRadius - 250f;
            float visBeforeSanct = combo.PermanentVisionRadius;
            shiki.Position = d.VoidTrial.SanctuaryPosition;
            StepSeconds(sim, 0.05f);
            Assert.IsFalse(d.VoidTrial.SanctuaryActive, "Sanctuary must be consumed on pickup.");
            Assert.AreEqual(visBeforeSanct + TohnoVoidTrial.SanctuaryVisionRestore, combo.PermanentVisionRadius, 1.5f);
            Assert.AreEqual(0f, combo.CooldownRemaining, 1e-3f, "Sanctuary must clear active 5 s Mystic Eyes cooldown.");

            // 5. Crouch & Sprint stamina + extra Eyes decay + full snapshot round-trip.
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(eyesIdx, shiki.Position)));
            Assert.IsTrue(sim.Apply(shiki, Order.MoveFacing(shiki.Position + new Vector2(800f, 0f), 0f, sprint: true).WithNoCancel()));
            StepSeconds(sim, 1.0f);
            Assert.IsTrue(d.VoidTrial.IsSprinting, "Sprint order while moving must activate IsSprinting.");
            Assert.Less(d.VoidTrial.SprintStamina01, 0.85f, "Sprinting must consume stamina.");
            Assert.Greater(d.VoidTrial.MoveSpeedDelta, 100f);

            var clone = SimTest.RoundTrip(sim);
            var cd = TohnoShikiD.Of(clone.GetUnit(shiki.Id));
            Assert.AreEqual(d.VoidTrial.IsSprinting, cd.VoidTrial.IsSprinting);
            Assert.AreEqual(d.VoidTrial.SprintStamina, cd.VoidTrial.SprintStamina, 1e-3f);
            Assert.AreEqual(d.VoidTrial.SequenceDoorCount, cd.VoidTrial.SequenceDoorCount);
            Assert.AreEqual(d.VoidTrial.LastTraversedSequenceStep, cd.VoidTrial.LastTraversedSequenceStep);
            for (int i = 0; i < d.VoidTrial.SequenceDoorCount; i++)
            {
                Assert.IsTrue(d.VoidTrial.TryGetSequenceStep(i, out var s0));
                Assert.IsTrue(cd.VoidTrial.TryGetSequenceStep(i, out var s1));
                Assert.AreEqual(s0.DoorIndex, s1.DoorIndex);
                Assert.AreEqual(s0.DestDoorIndex, s1.DestDoorIndex);
                Assert.AreEqual(s0.DestExitSign, s1.DestExitSign);
                Assert.AreEqual(s0.RequiredStep, s1.RequiredStep);
                Assert.AreEqual(s0.Traversed, s1.Traversed);
                Assert.AreEqual(s0.IsUnlocked, s1.IsUnlocked);
                Assert.AreEqual(s0.DestRoomId, s1.DestRoomId);
            }
            Assert.AreEqual(d.VoidTrial.WarpSeq, cd.VoidTrial.WarpSeq);
            Assert.AreEqual(d.VoidTrial.DecoyShardCount, cd.VoidTrial.DecoyShardCount);
            Assert.AreEqual(d.VoidTrial.SanctuaryActive, cd.VoidTrial.SanctuaryActive);

            Assert.IsTrue(sim.Apply(shiki, Order.StandFacing(0f, crouch: true).WithNoCancel()));
            StepSeconds(sim, 0.1f);
            Assert.IsTrue(d.VoidTrial.IsCrouching, "StandFacing with crouch must engage IsCrouching.");
            Assert.Less(d.VoidTrial.MoveSpeedDelta, -100f);

            // 6. Multi-seed anti-softlock & A2 invariant audit across 24 distinct generated layouts.
            Span<TohnoVoidMansionData.SequenceDoorRecord> verifyRecs = stackalloc TohnoVoidMansionData.SequenceDoorRecord[TohnoVoidTrial.MaxSequenceDoors];
            Span<VoidSequenceDoorViewState> seedSeq = stackalloc VoidSequenceDoorViewState[TohnoVoidTrial.MaxSequenceDoors];
            for (int seed = 0; seed < 24; seed++)
            {
                var simSeed = new Simulation(nav: nav);
                simSeed.Step(); // advance tick
                for (int t = 0; t < seed * 7; t++) simSeed.Step();
                var uSeed = SpawnTohno(simSeed, 0, Vector2.Zero);
                var dSeed = TohnoShikiD.Of(uSeed);
                var vtSeed = (IVoidTrialAbility)dSeed;
                Assert.IsTrue(dSeed.VoidTrial.TryEnter(simSeed, uSeed, dSeed, forceSandbox: true), $"Seed {seed} enter failed.");

                int sCnt = vtSeed.CopyVoidSequenceDoors(uSeed, seedSeq);
                Assert.GreaterOrEqual(sCnt, 16, $"Seed {seed}: expected >=16 sequence doors.");

                uint usedMask = 0u;
                int seedLocked = 0;
                for (int i = 0; i < sCnt; i++)
                {
                    usedMask |= 1u << seedSeq[i].DoorIndex;
                    if (!seedSeq[i].IsUnlocked) seedLocked++;
                    verifyRecs[i] = new TohnoVoidMansionData.SequenceDoorRecord
                    {
                        DoorIndex = seedSeq[i].DoorIndex,
                        DestDoorIndex = seedSeq[i].DestDoorIndex,
                        DestExitSign = seedSeq[i].DestExitSign,
                        RequiredStep = seedSeq[i].RequiredStep,
                        DestRoomId = seedSeq[i].DestRoomId,
                        Traversed = false,
                    };
                }
                Assert.GreaterOrEqual(seedLocked, 3, $"Seed {seed}: expected >=3 barricaded prerequisite doors.");
                uint normalMask = ((1u << MapNavGrid.MansionDoors.Length) - 1u) & ~usedMask;

                byte startNode = ResolveNearestMansionNode(dSeed.VoidTrial.StartPosition);
                byte keyNode = ResolveNearestMansionNode(dSeed.VoidTrial.KeyPosition);
                byte exitNode = ResolveNearestMansionNode(dSeed.VoidTrial.ExitPosition);
                Assert.IsTrue(
                    TohnoVoidMansionData.VerifySequenceGraph(startNode, keyNode, exitNode, normalMask, verifyRecs.Slice(0, sCnt)),
                    $"Seed {seed}: generated door sequence must satisfy initial Key/Exit bypass reachability, zero room traps, and full lock unlockability.");
            }
        }

        static byte ResolveNearestMansionNode(Vector2 worldPos)
        {
            int bestAnchor = 0;
            float bestDistSq = float.MaxValue;
            for (int i = 0; i < TohnoVoidMansionData.RoomAnchors.Length; i++)
            {
                var a = TohnoVoidMansionData.RoomAnchors[i];
                var p = MapNavGrid.MansionCenter + new Vector2(a.LocalX, a.LocalY);
                float dSq = Vector2.DistanceSquared(worldPos, p);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestAnchor = i;
                }
            }
            return TohnoVoidMansionData.MapAnchorToGraphNode(bestAnchor);
        }

        [Test]
        public void VoidTrial_SquashStalker_WakesAtSixtyStacks_HopsTowardShiki_CrushesAndRoundTrips()
        {
            var nav = TestData.FuyukiNav();
            var sim = new Simulation(nav: nav);
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var d = TohnoShikiD.Of(shiki);
            var combo = TohnoShikiCombo.Of(shiki);
            var vt = (IVoidTrialAbility)d;

            // Below 60 Nanaya stacks: Squash Stalker stays dormant inside Void Mansion.
            SetNanayaStacks(shiki, 50);
            Assert.IsTrue(d.VoidTrial.TryEnter(sim, shiki, d, forceSandbox: true));
            StepSeconds(sim, 0.4f);
            Assert.IsFalse(d.VoidTrial.SquashActive, "Void Squash stalker must stay dormant below 60 Nanaya stacks.");

            // Crossing 60 Nanaya stacks awakens Squash Stalker in a random distant room!
            SetNanayaStacks(shiki, TohnoVoidSquashStalker.MinNanayaStacks);
            StepSeconds(sim, 0.25f);
            Assert.IsTrue(d.VoidTrial.SquashActive, "Void Squash stalker must awaken once Shiki reaches 60+ Nanaya stacks.");
            float startDist = Vector2.Distance(shiki.Position, d.VoidTrial.SquashPosition);
            Assert.Greater(startDist, 800f, "Void Squash stalker must spawn in a distant room, not on Shiki's face.");

            // Stepping lets Squash hop forward along A* toward Shiki and round-trip cleanly through snapshots.
            Vector2 pos0 = d.VoidTrial.SquashPosition;
            StepSeconds(sim, 1.6f);
            Assert.Greater(Vector2.Distance(pos0, d.VoidTrial.SquashPosition), 80f, "Void Squash stalker must hop toward Shiki.");

            // Closing within strike range enters Looking ("Hmm?!") -> PreLaunch -> Slamming -> Slammed when Shiki dodges!
            Vector2 sqPos = d.VoidTrial.SquashPosition;
            shiki.Position = nav.NearestFree(sqPos + new Vector2(220f, 0f), MapNavGrid.ZoneMansion);
            StepSeconds(sim, 0.25f);
            bool sawLooking = d.VoidTrial.SquashStage == VoidSquashStage.Looking;
            for (int t = 0; t < 20 && !sawLooking; t++)
            {
                StepSeconds(sim, 0.10f);
                if (d.VoidTrial.SquashStage == VoidSquashStage.Looking) sawLooking = true;
            }
            Assert.IsTrue(sawLooking, "Void Squash must enter Looking ('Hmm?!') strike telegraph when close to Shiki.");

            var clone = SimTest.RoundTrip(sim);
            var cd = TohnoShikiD.Of(clone.GetUnit(shiki.Id));
            Assert.IsTrue(cd.VoidTrial.SquashActive);
            Assert.AreEqual(d.VoidTrial.SquashStage, cd.VoidTrial.SquashStage, "VoidSquashStage must round-trip cleanly.");
            Assert.AreEqual(d.VoidTrial.SquashPosition.X, cd.VoidTrial.SquashPosition.X, 1e-2f);
            Assert.AreEqual(d.VoidTrial.SquashPosition.Y, cd.VoidTrial.SquashPosition.Y, 1e-2f);

            // Wait past track window and dodge away -> Squash misses into Slammed recovery instead of hitting!
            int stacksBeforeDodge = d.NanayaStacks(shiki);
            StepSeconds(sim, TohnoVoidSquashStalker.LookingTrackWindow + 0.08f);
            shiki.Position = nav.NearestFree(sqPos + new Vector2(680f, 0f), MapNavGrid.ZoneMansion);
            StepSeconds(sim, TohnoVoidSquashStalker.LookingDuration + TohnoVoidSquashStalker.PreLaunchDuration + TohnoVoidSquashStalker.SlammingDuration);
            Assert.AreEqual(stacksBeforeDodge, d.NanayaStacks(shiki), "Dodging Squash's locked slam must avoid the +3 Nanaya penalty.");
            Assert.AreEqual(VoidSquashStage.Slammed, d.VoidTrial.SquashStage, "Missed Squash slam must enter Slammed recovery.");

            // Recover from Slammed, then stay inside the slam zone -> direct crush adds +3 stacks, knocks Eyes OFF & relocates Squash!
            StepSeconds(sim, TohnoVoidSquashStalker.SlammedDuration + 0.15f);
            int eyesIdx = shiki.abilities.IndexOf(combo);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(eyesIdx, shiki.Position)));
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));
            int stacksBeforeCrush = d.NanayaStacks(shiki);
            int phantomHitsBeforeCrush = d.VoidTrial.PhantomsHitCount;
            shiki.Position = d.VoidTrial.SquashPosition;
            StepSeconds(sim, TohnoVoidSquashStalker.LookingDuration + TohnoVoidSquashStalker.PreLaunchDuration + TohnoVoidSquashStalker.SlammingDuration + 0.40f);
            int extraPhantomStacks = (d.VoidTrial.PhantomsHitCount - phantomHitsBeforeCrush) * TohnoVoidTrial.PhantomNanayaStackGain;
            Assert.AreEqual(stacksBeforeCrush + TohnoVoidSquashStalker.CrushNanayaPenalty + extraPhantomStacks, d.NanayaStacks(shiki),
                "Void Squash crush must add +3 Nanaya stacks.");
            Assert.IsFalse(TohnoShikiCombo.IsActive(shiki), "Void Squash crush must knock Mystic Eyes OFF.");
            Assert.Greater(combo.CooldownRemaining, 4.0f, "Void Squash crush must put Mystic Eyes on 5 s cooldown.");
            Assert.IsFalse(d.VoidTrial.SquashActive, "Void Squash must temporarily vanish/relocate after crushing Shiki.");
            Assert.IsTrue(vt.TryGetVoidTrialState(shiki, out var afterSt) && !afterSt.SquashActive);
        }

        [Test]
        public void VoidTrial_Nextbot_SpawnsDistant_ChasesOnSight_CatchesAndRoundTrips()
        {
            var nav = TestData.FuyukiNav();
            var sim = new Simulation(nav: nav);
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var d = TohnoShikiD.Of(shiki);
            var combo = TohnoShikiCombo.Of(shiki);
            var vt = (IVoidTrialAbility)d;

            SetNanayaStacks(shiki, 50);
            Assert.IsTrue(d.VoidTrial.TryEnter(sim, shiki, d, forceSandbox: true));
            StepSeconds(sim, 0.5f);
            Assert.IsFalse(d.VoidTrial.NextbotActive, "Void Nextbot must stay dormant during initial dread delay.");

            // Advances past InitialSpawnDelay -> spawns in a distant mansion room and glides along A* toward Shiki.
            StepSeconds(sim, TohnoVoidNextbot.InitialSpawnDelay + 0.25f);
            Assert.IsTrue(d.VoidTrial.NextbotActive, "Void Nextbot must spawn after InitialSpawnDelay.");
            Assert.AreEqual(VoidNextbotStage.Stalking, d.VoidTrial.NextbotStage);
            float startDist = Vector2.Distance(shiki.Position, d.VoidTrial.NextbotPosition);
            Assert.Greater(startDist, 800f, "Void Nextbot must spawn in a distant room, not on Shiki's face.");

            Vector2 pos0 = d.VoidTrial.NextbotPosition;
            StepSeconds(sim, 1.0f);
            Assert.Greater(Vector2.Distance(pos0, d.VoidTrial.NextbotPosition), 120f, "Void Nextbot must glide continuously along corridors.");

            // Closing into direct sight switches to Chasing and round-trips symmetrically in snapshots.
            Vector2 nbPos = d.VoidTrial.NextbotPosition;
            shiki.Position = nav.NearestFree(nbPos + new Vector2(320f, 0f), MapNavGrid.ZoneMansion);
            StepSeconds(sim, 0.15f);
            Assert.AreEqual(VoidNextbotStage.Chasing, d.VoidTrial.NextbotStage, "Void Nextbot must enter Chasing when Shiki is close/in sight.");
            Assert.IsTrue(vt.TryGetVoidTrialState(shiki, out var chaseSt) && chaseSt.NextbotActive && chaseSt.NextbotStage == VoidNextbotStage.Chasing);
            Assert.GreaterOrEqual(chaseSt.NextbotSpeed, TohnoVoidNextbot.ChaseSpeedBase - 1f);

            var clone = SimTest.RoundTrip(sim);
            var cd = TohnoShikiD.Of(clone.GetUnit(shiki.Id));
            Assert.IsTrue(cd.VoidTrial.NextbotActive);
            Assert.AreEqual(d.VoidTrial.NextbotStage, cd.VoidTrial.NextbotStage, "VoidNextbotStage must round-trip cleanly.");
            Assert.AreEqual(d.VoidTrial.NextbotPosition.X, cd.VoidTrial.NextbotPosition.X, 1e-2f);
            Assert.AreEqual(d.VoidTrial.NextbotPosition.Y, cd.VoidTrial.NextbotPosition.Y, 1e-2f);

            // Catching Shiki triggers Jumpscare, adds +3 Nanaya stacks, puts Glasses ON (5 s CD), then vanishes into cooldown.
            int eyesIdx = shiki.abilities.IndexOf(combo);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(eyesIdx, shiki.Position)));
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));
            int stacksBeforeCatch = d.NanayaStacks(shiki);
            int phantomHitsBefore = d.VoidTrial.PhantomsHitCount;
            shiki.Position = d.VoidTrial.NextbotPosition;
            StepSeconds(sim, 0.10f);
            int extraPhantomStacks = (d.VoidTrial.PhantomsHitCount - phantomHitsBefore) * TohnoVoidTrial.PhantomNanayaStackGain;
            Assert.AreEqual(VoidNextbotStage.Jumpscare, d.VoidTrial.NextbotStage, "Catching Shiki must enter Jumpscare stage.");
            Assert.AreEqual(stacksBeforeCatch + TohnoVoidNextbot.CatchNanayaPenalty + extraPhantomStacks, d.NanayaStacks(shiki),
                "Void Nextbot catch must add +3 Nanaya stacks.");
            Assert.IsFalse(TohnoShikiCombo.IsActive(shiki), "Void Nextbot catch must knock Mystic Eyes OFF.");
            Assert.Greater(combo.CooldownRemaining, 4.0f, "Void Nextbot catch must put Mystic Eyes on 5 s cooldown.");

            StepSeconds(sim, TohnoVoidNextbot.JumpscareDuration + 0.10f);
            Assert.IsFalse(d.VoidTrial.NextbotActive, "Void Nextbot must vanish into respawn cooldown after Jumpscare finishes.");
        }

        [Test]
        public void VoidTrial_NanayaPhantom_WalksCalmlyWithoutChasing_RespectsCrouchHitbox_AndRoundTripsSnapshot()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var d = TohnoShikiD.Of(shiki);
            var combo = TohnoShikiCombo.Of(shiki);
            int eyesIdx = shiki.abilities.IndexOf(combo);

            Assert.IsTrue(d.VoidTrial.TryEnter(sim, shiki, d, forceSandbox: true));
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(eyesIdx, shiki.Position)));
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));

            Assert.IsTrue(d.VoidTrial.TryGetPhantom(0, out var p0) && p0.Active);
            Vector2 side = new Vector2(-p0.Facing.Y, p0.Facing.X);

            // 1. Standing 350 u to the side must NOT cause the phantom to turn, chase, or accelerate.
            shiki.Position = p0.Position + side * 350f;
            StepSeconds(sim, 0.45f);
            Assert.IsTrue(d.VoidTrial.TryGetPhantom(0, out var pAfter) && pAfter.Active);
            Assert.Greater(Vector2.Dot(pAfter.Facing, p0.Facing), 0.98f, "Walking Nanaya phantom must never turn or chase Shiki.");
            Assert.AreEqual(p0.Speed, pAfter.Speed, 1e-2f, "Walking Nanaya phantom must maintain steady walk speed.");

            // 2. Snapshot round-trip preserves walking phantom state symmetrically.
            var clone = SimTest.RoundTrip(sim);
            var cd = TohnoShikiD.Of(clone.GetUnit(shiki.Id));
            Assert.IsTrue(cd.VoidTrial.TryGetPhantom(0, out var pClone) && pClone.Active);
            Assert.AreEqual(pAfter.Position.X, pClone.Position.X, 1e-2f);
            Assert.AreEqual(pAfter.Position.Y, pClone.Position.Y, 1e-2f);
            Assert.AreEqual(pAfter.Speed, pClone.Speed, 1e-2f);

            // 3. Crouching at 85 u (> CrouchHitRadius 52 u, < HitRadius 115 u) slips past cleanly; uncrouching collides (+3 Nanaya, keeps Eyes ON!).
            int stacksBefore = d.NanayaStacks(shiki);
            shiki.Position = pAfter.Position + side * 85f;
            Assert.IsTrue(sim.Apply(shiki, Order.StandFacing(0f, crouch: true).WithNoCancel()));
            StepSeconds(sim, 0.05f);
            Assert.AreEqual(stacksBefore, d.NanayaStacks(shiki), "Crouching outside 52 u must avoid phantom contact.");

            Assert.IsTrue(d.VoidTrial.TryGetPhantom(0, out var pHitPos) && pHitPos.Active);
            shiki.Position = pHitPos.Position;
            Assert.IsTrue(sim.Apply(shiki, Order.StandFacing(0f, crouch: false).WithNoCancel()));
            StepSeconds(sim, 0.05f);
            Assert.AreEqual(stacksBefore + TohnoVoidTrial.PhantomNanayaStackGain, d.NanayaStacks(shiki),
                "Phantom contact must grant +3 Nanaya stacks.");
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki),
                "Walking phantom contact must NOT knock Mystic Eyes off.");
        }

        [Test]
        public void Round8VoidTrial_LastsUpTo2MinWithDuel_AndGrants30sEscapeHoldAfterDuelEnds()
        {
            var nav = TestData.FuyukiNav();
            var sim = new Simulation(nav: nav);
            sim.Rounds.Enabled = true;

            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var ally = sim.Spawn(0, new Vector2(120f, 0f), 2000f, 340f, Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 340f, Loadouts.Zenitsu);
            var d = TohnoShikiD.Of(shiki);
            var vt = (IVoidTrialAbility)d;

            d.TohnoStacks = 50;
            d.NanayaBaseStacks = 50;
            d.EnterSchizoRoute(sim, shiki);

            sim.StartDuelEventRound(showBriefing: false);
            Assert.IsTrue(d.VoidTrial.IsActive, "Schizo Tohno must enter Round 8 Void Trial.");
            Assert.AreEqual(TohnoVoidTrial.MaxRound8Duration, d.VoidTrial.Duration, 1e-2f,
                "Round 8 Void Trial must last up to 2 minutes alongside the Duel.");

            // In 2v2+, ally enters the 1v1 Duel while Tohno stays in Void.
            sim.SkipDuelEventTimer(); // Selection -> Intro
            sim.SkipDuelEventTimer(); // Intro -> Fighting
            Assert.IsTrue(sim.Rounds.Duel.IsFighting);
            Assert.IsTrue(d.VoidTrial.IsActive && !d.VoidTrial.EscapeCountdownActive);

            // Duel finishes (ally kills enemy + 7 s defeat confirm) -> Round 9 starts immediately with NO freeze,
            // while Tohno keeps his 30 s Void escape countdown and an AFK decoy stands on Team 0's Fuyuki base!
            sim.ApplyDamage(ally, enemy, 9999f, bypassInvulnerability: true);
            StepSeconds(sim, RoundState.DefeatConfirmDuration + 0.1f);
            Assert.IsTrue(sim.Rounds.Active, "Round 9 must start immediately without freezing other players.");
            Assert.IsFalse(sim.Rounds.Duel.IsVoidEscapeHold, "Must not freeze other players in VoidEscapeHold.");
            Assert.AreEqual(0, sim.Rounds.LastRoundWinner, "Duel winner must be awarded immediately when Duel ends.");
            Assert.AreEqual(1, sim.Rounds.Team0Score);
            Assert.AreEqual(9, sim.Rounds.RoundNumber, "Round 9 must start immediately while Tohno finishes Void.");
            Assert.IsTrue(d.VoidTrial.IsActive && d.VoidTrial.EscapeCountdownActive, "Void Trial must activate 30 s escape countdown once Duel ends.");
            Assert.AreEqual(DuelState.VoidEscapeHoldDuration, d.VoidTrial.EscapeDuration, 1e-2f);
            Assert.IsTrue(vt.TryGetVoidTrialState(shiki, out var escState) && escState.EscapeCountdownActive);
            Assert.GreaterOrEqual(d.VoidTrial.LobbyDecoyUnitId, 0, "AFK base decoy must spawn on Fuyuki base during Round 9.");
            var baseDecoy = sim.GetUnit(d.VoidTrial.LobbyDecoyUnitId);
            Assert.IsNotNull(baseDecoy);
            Assert.IsTrue(baseDecoy.IsAlive);

            // Snapshot round-trip preserves EscapeCountdownActive and base decoy.
            var clone = new Simulation(nav: nav);
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                    sim.WriteState(w);
                ms.Position = 0;
                using (var r = new BinaryReader(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                    clone.ReadState(r);
            }
            Assert.IsFalse(clone.Rounds.Duel.IsVoidEscapeHold);
            Assert.AreEqual(9, clone.Rounds.RoundNumber);
            Assert.IsTrue(TohnoShikiD.Of(clone.GetUnit(shiki.Id)).VoidTrial.EscapeCountdownActive);
            Assert.AreEqual(baseDecoy.Id, TohnoShikiD.Of(clone.GetUnit(shiki.Id)).VoidTrial.LobbyDecoyUnitId);

            // Escaping within the 30 s window despawns the AFK base decoy and returns Tohno seamlessly to Fuyuki base!
            var baseDecoyPos = baseDecoy.Position;
            shiki.Position = d.VoidTrial.KeyPosition;
            StepSeconds(sim, 0.05f);
            Assert.IsTrue(d.VoidTrial.KeyCollected);
            shiki.Position = d.VoidTrial.ExitPosition;
            StepSeconds(sim, TohnoVoidTrial.ExitUnlockDuration + TohnoVoidTrial.FinishFadeDuration + 0.25f);
            Assert.IsFalse(d.VoidTrial.IsActive);
            Assert.IsFalse(baseDecoy.IsAlive, "Base decoy must despawn when Tohno escapes Void.");
            Assert.LessOrEqual(Vector2.Distance(shiki.Position, baseDecoyPos), 120f,
                "Escaped Tohno must land seamlessly at his AFK base decoy's position on Fuyuki.");
            Assert.AreEqual(9, sim.Rounds.RoundNumber);
        }

        [Test]
        public void SchizoRoute_PassiveNanayaTimer_ZoneGatingScalingKillDamageAndSnapshot()
        {
            var sim = new Simulation(isAuthority: true);
            var shiki = SpawnTohno(sim, 0, new Vector2(-2000f, 0f));
            var enemy = sim.Spawn(1, new Vector2(2000f, 0f), 5000f, 340f, Loadouts.Ikki);

            sim.StartMatch(
                team0Spawn: new Vector2(-2000f, 0f),
                team1Spawn: new Vector2(2000f, 0f),
                captureZoneCenter: Vector2.Zero,
                startRoundImmediately: true,
                buyTime: 5f,
                zoneActivationDelay: 10f);

            var d = TohnoShikiD.Of(shiki);
            d.TohnoStacks = 50;
            d.NanayaBaseStacks = 50;
            d.EnterSchizoRoute(sim, shiki);
            // Suppress random visions / ambient squashes / Big Bob so the test isolates the passive Nanaya timer.
            d.Schizophrenia.NextTriggerCooldown = 999f;
            d.Schizophrenia.FakeSquashAmbientCooldown = 999f;
            d.Schizophrenia.BigBobSpawnedThisRound = true;

            Assert.AreEqual(d.SchizoPassiveBaseInterval, d.EffectiveSchizoPassiveBaseCooldown, 1e-4f);
            Assert.AreEqual(0, d.SchizoRoundsCount);
            Assert.AreEqual(d.SchizoPassiveBaseInterval, d.CurrentSchizoPassiveInterval(shiki), 1e-4f);

            // 1. Timer MUST NOT tick during Buy Phase, but MUST start ticking right after Buy Phase even before capture zone activates.
            Assert.IsTrue(sim.Rounds.InBuyPhase);
            Assert.IsFalse(sim.Rounds.IsCaptureZoneActive);
            StepSeconds(sim, 4.0f);
            Assert.AreEqual(0f, d.SchizoPassiveNanayaElapsed, 1e-4f, "Timer must stay at 0 during Buy Phase.");

            sim.Rounds.BuyTimeRemaining = 0f;
            Assert.IsFalse(sim.Rounds.InBuyPhase);
            Assert.IsFalse(sim.Rounds.IsCaptureZoneActive, "Capture zone should still be in pre-activation delay.");
            StepSeconds(sim, 4.0f);
            Assert.AreEqual(4.0f, d.SchizoPassiveNanayaElapsed, 0.2f, "Timer must tick immediately after Buy Phase without waiting for capture zone.");
            Assert.IsTrue(sim.TryGetResourceBar(shiki, out var tickBar) && tickBar.Style == ResourceBarStyle.Nanaya);
            Assert.AreEqual(d.SchizoPassiveBaseInterval, tickBar.StepTick, 1e-3f, "Schizo Nanaya bar must expose passive tick interval.");
            Assert.AreEqual(d.SchizoPassiveBaseInterval - 4.0f, tickBar.CooldownRemaining, 0.25f, "Schizo Nanaya bar must expose remaining seconds until +1 tick.");
            Assert.AreEqual(TohnoShikiD.MadnessTier1Stacks, tickBar.Threshold2, 1e-3f);
            Assert.AreEqual(TohnoShikiD.MadnessTier2Stacks, tickBar.Threshold3, 1e-3f);

            // Reset timer and activate capture zone (keep Tohno outside capture circle).
            d.SchizoPassiveNanayaElapsed = 0f;
            sim.Rounds.ZoneActivationRemaining = 0f;
            Assert.IsTrue(sim.Rounds.IsCaptureZoneActive);
            shiki.Position = sim.Rounds.ZoneCenter + new Vector2(sim.Rounds.ZoneRadius + 400f, 0f);
            enemy.Position = sim.Rounds.ZoneCenter + new Vector2(-(sim.Rounds.ZoneRadius + 400f), 0f);

            // 2. Outside capture zone: ticks at 1.0x speed -> +1 Nanaya after 35 s base CD.
            int stacksBefore = d.NanayaStacks(shiki);
            StepSeconds(sim, d.SchizoPassiveBaseInterval * 0.5f);
            Assert.AreEqual(stacksBefore, d.NanayaStacks(shiki));
            Assert.AreEqual(d.SchizoPassiveBaseInterval * 0.5f, d.SchizoPassiveNanayaElapsed, 0.25f);
            StepSeconds(sim, d.SchizoPassiveBaseInterval * 0.5f + 0.1f);
            Assert.AreEqual(stacksBefore + 1, d.NanayaStacks(shiki), "Must grant +1 Nanaya after full interval outside zone.");

            // 3. Inside capture circle: ticks at full 1.0x speed (same as outside the circle).
            d.SchizoPassiveNanayaElapsed = 0f;
            shiki.Position = sim.Rounds.ZoneCenter;
            enemy.Position = sim.Rounds.ZoneCenter; // contest zone so round doesn't end on zone capture
            int stacksInZoneBefore = d.NanayaStacks(shiki);
            float curInterval = d.CurrentSchizoPassiveInterval(shiki);
            StepSeconds(sim, curInterval * 0.5f);
            Assert.AreEqual(stacksInZoneBefore, d.NanayaStacks(shiki));
            Assert.AreEqual(curInterval * 0.5f, d.SchizoPassiveNanayaElapsed, 0.25f, "Standing inside capture zone must keep full 1.0x passive timer speed.");

            // 4. Nanaya stacks above 50 reduce effective interval by -5 s per 10 stacks; Schizo rounds reduce by -5 s per round (floor 5 s).
            d.NanayaBaseStacks = 70; // +20 above 50 -> -10 s
            Assert.AreEqual(d.SchizoPassiveBaseInterval - 2f * d.SchizoPassivePer10NanayaReduction, d.CurrentSchizoPassiveInterval(shiki), 1e-4f);

            // Advancing to a new round increments SchizoRoundsCount once; restarting the same round must NOT double-count.
            // Accumulated passive Nanaya timer progress must persist across rounds.
            float elapsedBeforeReset = d.SchizoPassiveNanayaElapsed;
            Assert.Greater(elapsedBeforeReset, 1f);
            int sameRound = sim.Rounds.RoundNumber;
            d.OnRoundReset(sim, shiki);
            Assert.AreEqual(0, d.SchizoRoundsCount, "Same-round reset must not increment SchizoRoundsCount.");
            Assert.AreEqual(elapsedBeforeReset, d.SchizoPassiveNanayaElapsed, 1e-4f, "Same-round reset must preserve passive Nanaya elapsed progress.");
            sim.Rounds.RoundNumber = sameRound + 1;
            d.OnRoundReset(sim, shiki);
            Assert.AreEqual(1, d.SchizoRoundsCount);
            Assert.AreEqual(elapsedBeforeReset, d.SchizoPassiveNanayaElapsed, 1e-4f, "Advancing to a new round must preserve passive Nanaya elapsed progress.");
            Assert.AreEqual(0f, d.SchizoRoundDamageAccum, 1e-4f);
            Assert.AreEqual(d.SchizoPassiveDamageBase + d.SchizoPassiveDamagePerRound, d.CurrentSchizoDamageThreshold(), 1e-4f);
            Assert.AreEqual(
                d.SchizoPassiveBaseInterval - d.SchizoPassiveRoundReduction - 2f * d.SchizoPassivePer10NanayaReduction,
                d.CurrentSchizoPassiveInterval(shiki), 1e-4f);

            // 5. BOTH round damage threshold (+5 s) AND hero kill (+5 s) can be completed independently in the SAME round (+10 s total, capped at 90 s).
            float thresh1 = d.CurrentSchizoDamageThreshold(); // 1200
            sim.ApplyDamage(shiki, enemy, thresh1 - 100f, bypassInvulnerability: true);
            Assert.AreEqual(d.SchizoPassiveBaseInterval, d.EffectiveSchizoPassiveBaseCooldown, 1e-4f, "Below damage threshold must not bump base CD yet.");
            Assert.IsFalse(d.SchizoRoundDamageBonusGranted);
            Assert.IsFalse(d.SchizoRoundKillBonusGranted);
            Assert.IsTrue(sim.TryGetSecondaryResourceBar(shiki, out var blPartial) && blPartial.Style == ResourceBarStyle.Bloodlust);
            Assert.AreEqual(thresh1 - 100f, blPartial.Value, 1f);
            Assert.AreEqual(thresh1, blPartial.Max, 1e-3f);
            Assert.AreEqual(0f, blPartial.Reserve, 1e-3f, "Bloodlust bar must report mask 0 below threshold with no kill.");
            sim.ApplyDamage(shiki, enemy, 150f, bypassInvulnerability: true);
            Assert.IsTrue(d.SchizoRoundDamageBonusGranted, "Crossing round damage threshold must grant the damage +5 s bonus.");
            Assert.IsFalse(d.SchizoRoundKillBonusGranted, "Damage threshold alone must not mark the kill bonus.");
            Assert.IsTrue(sim.TryGetSecondaryResourceBar(shiki, out var blDoneDmg) && blDoneDmg.Style == ResourceBarStyle.Bloodlust);
            Assert.AreEqual(1f, blDoneDmg.Reserve, 1e-3f, "Bloodlust bar must report mask 1 (damage only).");
            Assert.AreEqual(thresh1, blDoneDmg.Value, 1e-3f);
            Assert.AreEqual(d.SchizoPassiveBaseInterval + d.SchizoPassiveDamageBonusCd, d.EffectiveSchizoPassiveBaseCooldown, 1e-4f,
                "Crossing round damage threshold must raise base CD by +5 s.");

            // Killing enemy hero in the SAME round MUST ALSO grant the kill +5 s bonus (both conditions completable per round -> +10 s total; no direct +10 Nanaya).
            int stacksBeforeKill = d.NanayaStacks(shiki);
            sim.ApplyDamage(shiki, enemy, 99999f, bypassInvulnerability: true);
            Assert.IsFalse(enemy.IsAlive);
            Assert.AreEqual(stacksBeforeKill, d.NanayaStacks(shiki), "Kill in Schizo route must not directly grant Nanaya stacks.");
            Assert.IsTrue(d.SchizoRoundKillBonusGranted, "Kill in the same round after damage bonus MUST also grant the kill +5 s bonus.");
            Assert.IsTrue(d.SchizoRoundCdBonusGranted, "Completing both damage and kill in a round must mark both bonuses granted.");
            Assert.IsTrue(sim.TryGetSecondaryResourceBar(shiki, out var blDoneBoth) && blDoneBoth.Style == ResourceBarStyle.Bloodlust);
            Assert.AreEqual(3f, blDoneBoth.Reserve, 1e-3f, "Bloodlust bar must report mask 3 when both damage and kill are completed.");
            float afterBothCd = d.SchizoPassiveBaseInterval + d.SchizoPassiveDamageBonusCd + d.SchizoPassiveKillBonusCd;
            Assert.AreEqual(afterBothCd, d.EffectiveSchizoPassiveBaseCooldown, 1e-4f,
                "Completing both damage and kill in the same round must raise base CD by +10 s total.");

            // Second kill in the same round must NOT grant another +5 s.
            var extraVictim = sim.Spawn(1, new Vector2(2150f, 0f), 400f, 340f, Loadouts.Ikki);
            sim.ApplyDamage(shiki, extraVictim, 999f, bypassInvulnerability: true);
            Assert.AreEqual(afterBothCd, d.EffectiveSchizoPassiveBaseCooldown, 1e-4f, "Second kill in the same round must not grant an extra +5 s.");

            // Next round resets both flags; killing enemy first grants +5 s (mask 2) AND crossing damage threshold still grants +5 s (mask 3)!
            sim.Rounds.RoundNumber++;
            d.OnRoundReset(sim, shiki);
            Assert.IsFalse(d.SchizoRoundDamageBonusGranted);
            Assert.IsFalse(d.SchizoRoundKillBonusGranted);
            Assert.IsTrue(sim.TryGetSecondaryResourceBar(shiki, out var blReset) && blReset.Style == ResourceBarStyle.Bloodlust);
            Assert.AreEqual(0f, blReset.Value, 1e-3f, "New round must reset Bloodlust damage progress.");
            Assert.AreEqual(0f, blReset.Reserve, 1e-3f, "New round must reset Bloodlust mask.");
            var enemy2 = sim.Spawn(1, new Vector2(2000f, 0f), 500f, 340f, Loadouts.Ikki);
            var enemy3 = sim.Spawn(1, new Vector2(2100f, 0f), 5000f, 340f, Loadouts.Ikki);
            sim.ApplyDamage(shiki, enemy2, 600f, bypassInvulnerability: true); // below damage threshold, kills enemy2
            Assert.IsFalse(enemy2.IsAlive);
            Assert.IsTrue(d.SchizoRoundKillBonusGranted, "Hero kill must grant the kill +5 s CD bonus.");
            Assert.IsFalse(d.SchizoRoundDamageBonusGranted, "Kill below threshold must leave damage bonus open.");
            Assert.IsTrue(sim.TryGetSecondaryResourceBar(shiki, out var blDoneKill) && blDoneKill.Style == ResourceBarStyle.Bloodlust);
            Assert.AreEqual(2f, blDoneKill.Reserve, 1e-3f, "Bloodlust bar must report mask 2 (kill only).");
            float afterKillCd = afterBothCd + d.SchizoPassiveKillBonusCd;
            Assert.AreEqual(afterKillCd, d.EffectiveSchizoPassiveBaseCooldown, 1e-4f);
            sim.ApplyDamage(shiki, enemy3, d.CurrentSchizoDamageThreshold() * 2f, bypassInvulnerability: true);
            Assert.IsTrue(d.SchizoRoundDamageBonusGranted, "Damage threshold after kill in the same round MUST also grant +5 s.");
            Assert.AreEqual(afterKillCd + d.SchizoPassiveDamageBonusCd, d.EffectiveSchizoPassiveBaseCooldown, 1e-4f);

            // 5b. Passive Nanaya timer MUST keep ticking even when Tohno is DEAD (everywhere except Void and Mansion)!
            // Spawn a live teammate so Team 0 defeat timer does not reset the round while Tohno stays dead.
            var allyAlive = sim.Spawn(0, sim.Rounds.ZoneCenter, 5000f, 340f, Loadouts.Ikki);
            enemy3.Position = sim.Rounds.ZoneCenter; // keep zone contested so round stays active
            shiki.Health = 0f;
            Assert.IsFalse(shiki.IsAlive);
            d.SchizoPassiveBaseCooldown = d.SchizoPassiveBaseInterval;
            d.SchizoRoundsCount = 0;
            d.NanayaBaseStacks = 50;
            d.SchizoPassiveNanayaElapsed = 0f;
            Assert.IsTrue(sim.TryGetResourceBar(shiki, out var deadBar) && deadBar.Style == ResourceBarStyle.Nanaya && deadBar.TickRunning,
                "HUD resource bar must report TickRunning=true while Tohno is dead during an active round.");
            int stacksWhileDeadBefore = d.NanayaStacks(shiki);
            float halfBase = d.SchizoPassiveBaseInterval * 0.5f;
            StepSeconds(sim, halfBase);
            Assert.IsFalse(shiki.IsAlive, "Tohno must still be dead during the dead-stacking check.");
            Assert.AreEqual(halfBase, d.SchizoPassiveNanayaElapsed, 0.3f, "Passive Nanaya timer must advance while Tohno is dead.");
            StepSeconds(sim, halfBase + 0.2f);
            Assert.AreEqual(stacksWhileDeadBefore + 1, d.NanayaStacks(shiki), "Tohno must gain +1 Nanaya stack while dead after base CD.");
            Assert.IsNotNull(allyAlive);
            shiki.Health = shiki.MaxHealth;

            // Base CD caps cleanly at 90 s.
            d.AddSchizoPassiveBaseCooldown(200f);
            Assert.AreEqual(d.SchizoPassiveMaxBaseInterval, d.EffectiveSchizoPassiveBaseCooldown, 1e-4f);

            // Min effective CD floors cleanly at 5 s.
            d.SchizoPassiveBaseCooldown = d.SchizoPassiveBaseInterval;
            d.SchizoRoundsCount = 20;
            Assert.AreEqual(d.SchizoPassiveMinInterval, d.CurrentSchizoPassiveInterval(shiki), 1e-4f);

            // 6. Snapshot round-trip preserves all passive timer fields including both damage & kill bonus flags.
            d.SchizoPassiveBaseCooldown = 75f;
            d.SchizoPassiveNanayaElapsed = 12.5f;
            d.SchizoRoundsCount = 3;
            d.SchizoRoundDamageAccum = 420f;
            d.SchizoRoundDamageBonusGranted = true;
            d.SchizoRoundKillBonusGranted = false;
            var clone = new Simulation();
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                    sim.WriteState(w);
                ms.Position = 0;
                using (var r = new BinaryReader(ms))
                    clone.ReadState(r);
            }
            var dClone = TohnoShikiD.Of(clone.GetUnit(shiki.Id));
            Assert.AreEqual(75f, dClone.SchizoPassiveBaseCooldown, 1e-4f);
            Assert.AreEqual(12.5f, dClone.SchizoPassiveNanayaElapsed, 1e-4f);
            Assert.AreEqual(3, dClone.SchizoRoundsCount);
            Assert.AreEqual(420f, dClone.SchizoRoundDamageAccum, 1e-4f);
            Assert.IsTrue(dClone.SchizoRoundDamageBonusGranted);
            Assert.IsFalse(dClone.SchizoRoundKillBonusGranted);
        }

        [Test]
        public void EventCooldown_ReducesBy1_5PerSchizoRound_CappedAt15()
        {
            var sim = new Simulation();
            var shiki = sim.Spawn(0, Vector2.Zero, 1000f, 340f, Loadouts.TohnoShiki);
            var d = TohnoShikiD.Of(shiki);
            var s = d.Schizophrenia;
            d.TohnoStacks = 50;
            d.NanayaBaseStacks = 50;
            d.EnterSchizoRoute(sim, shiki);

            Assert.AreEqual(1.5f, s.CooldownRoundReduction, 1e-4f);
            Assert.AreEqual(15.0f, s.CooldownRoundReductionCap, 1e-4f);

            // 50 stacks: 40 s base -> -1.5 s per Schizo round, capped at -15 s (25 s at 10+ rounds).
            s.ComputeEventCooldownRange(50, 0, false, out float min0, out float max0);
            Assert.AreEqual(40.0f, min0, 1e-4f);
            Assert.AreEqual(40.0f, max0, 1e-4f);

            s.ComputeEventCooldownRange(50, 1, false, out float min1, out _);
            Assert.AreEqual(38.5f, min1, 1e-4f);

            s.ComputeEventCooldownRange(50, 10, false, out float min10, out _);
            Assert.AreEqual(25.0f, min10, 1e-4f);

            s.ComputeEventCooldownRange(50, 14, false, out float min14, out _);
            Assert.AreEqual(25.0f, min14, 1e-4f, "Round reduction must cap at -15 s.");

            // 95+ stacks: 23.2 s stack-scaled -> 8.2 s at 10+ rounds (capped at -15 s).
            s.ComputeEventCooldownRange(95, 0, false, out float hi0, out _);
            Assert.AreEqual(23.2f, hi0, 1e-4f);

            s.ComputeEventCooldownRange(95, 10, false, out float hi10, out _);
            Assert.AreEqual(8.2f, hi10, 1e-4f);

            s.ComputeEventCooldownRange(95, 14, false, out float hi14, out _);
            Assert.AreEqual(8.2f, hi14, 1e-4f);

            // Live vision end applies SchizoRoundsCount to NextTriggerCooldown.
            d.SchizoRoundsCount = 4; // -6 s
            Assert.IsTrue(s.TryStartVision(sim, shiki, d, TohnoSchizoKind.MansionFlashback, forceSandbox: true));
            for (int i = 0; i < 600 && s.ActiveKind != TohnoSchizoKind.None; i++)
                sim.Step();
            Assert.AreEqual(TohnoSchizoKind.None, s.ActiveKind);
            Assert.AreEqual(34.0f, s.NextTriggerCooldown, 1e-4f);
        }

        [Test]
        public void SchizoRoute_MaxNanayaStacks_AutoEvolvesPureNanaya_DefersDuringStun_AndResetsVisionDebuff()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 340f, Loadouts.Ikki);
            var d = TohnoShikiD.Of(shiki);
            var eyes = TohnoShikiCombo.Of(shiki);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);

            // Enter Schizo route and erode Mystic Eyes vision significantly.
            d.TohnoStacks = 50;
            d.NanayaBaseStacks = 50;
            d.EnterSchizoRoute(sim, shiki);
            d.Schizophrenia.NextTriggerCooldown = 999f;
            d.Schizophrenia.FakeSquashAmbientCooldown = 999f;
            d.Schizophrenia.BigBobSpawnedThisRound = true;

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], Vector2.Zero)));
            StepSeconds(sim, eyes.CastTime + 5.0f);
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));
            Assert.Less(eyes.PermanentVisionRadius, eyes.StartVisionRadius - 30f,
                "Mystic Eyes must erode PermanentVisionRadius before evolution.");

            // Put glasses back on so reduced PermanentVisionRadius persists passively, then apply stun and push to MaxStacks (100).
            eyes.PutGlassesOn(sim, shiki, startCooldown: false);
            Assert.IsNotNull(TohnoMysticEyesModifier.Of(shiki), "Passive eroded vision modifier must remain while glasses are on.");
            sim.ApplyModifier<StunModifier>(shiki, enemy, 0.50f);
            d.ModifyNanayaStacks(shiki, d.MaxStacks - d.NanayaStacks(shiki));
            Assert.AreEqual(d.MaxStacks, d.NanayaStacks(shiki));
            StepSeconds(sim, 0.15f);
            Assert.AreEqual(TohnoEvolution.None, d.Evolution,
                "Hitting 100 Nanaya stacks while stunned must defer Pure Nanaya awakening without interrupting CC.");
            Assert.IsTrue(d.SchizoRouteActive);

            // Once stun ends, Pure Nanaya auto-evolves with 13.5 s awakening, ends Schizo route, and clears vision debuff.
            StepSeconds(sim, 0.50f);
            Assert.AreEqual(TohnoEvolution.PureNanaya, d.Evolution,
                "Hitting 100 Nanaya stacks in Schizo route must fail the route into Pure Nanaya.");
            Assert.IsTrue(d.IsPureNanayaAwakening, "100-stack Schizo failure in a round must play Pure Nanaya awakening.");
            Assert.IsFalse(d.SchizoRouteActive);
            Assert.AreEqual(0f, d.ComputeTohnoMansionEventChanceBreakdown(sim, shiki).TotalChancePct, 1e-4f);
            Assert.IsNull(TohnoMysticEyesModifier.Of(shiki), "Evolving to Pure Nanaya must remove the Mystic Eyes vision debuff modifier.");
            Assert.AreEqual(eyes.StartVisionRadius, eyes.PermanentVisionRadius, 1e-3f,
                "Evolving to Pure Nanaya must restore PermanentVisionRadius to StartVisionRadius.");
            Assert.AreEqual(d.BaseVisionRadius, sim.GetUnitVision(shiki).Radius, 1f);

            // Any non-Schizo Pure Nanaya evolution must also clear accumulated Mystic Eyes vision debuff.
            var sim2 = new Simulation();
            var shiki2 = SpawnTohno(sim2, 0, Vector2.Zero);
            var d2 = TohnoShikiD.Of(shiki2);
            var eyes2 = TohnoShikiCombo.Of(shiki2);
            eyes2.PermanentVisionRadius = eyes2.StartVisionRadius - 600f;
            StepSeconds(sim2, 0.1f);
            Assert.IsNotNull(TohnoMysticEyesModifier.Of(shiki2));
            d2.ModifyNanayaStacks(shiki2, d2.EvolutionStackDiff);
            d2.CheckAutoEvolution(sim2, shiki2);
            Assert.AreEqual(TohnoEvolution.PureNanaya, d2.Evolution);
            Assert.IsNull(TohnoMysticEyesModifier.Of(shiki2));
            Assert.AreEqual(eyes2.StartVisionRadius, eyes2.PermanentVisionRadius, 1e-3f);
            Assert.AreEqual(d2.BaseVisionRadius, sim2.GetUnitVision(shiki2).Radius, 1f);
        }

        [Test]
        public void SchizoRoute_MaxNanayaStacksInVoidTrial_AbortsVoidEarly_AndEvolvesPureNanayaWithRestoredVision()
        {
            var nav = TestData.FuyukiNav();
            var sim = new Simulation(nav: nav);
            sim.Rounds.Enabled = true;

            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var ally = sim.Spawn(0, new Vector2(120f, 0f), 2000f, 340f, Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 340f, Loadouts.Zenitsu);
            var d = TohnoShikiD.Of(shiki);
            var eyes = TohnoShikiCombo.Of(shiki);

            d.TohnoStacks = 50;
            d.NanayaBaseStacks = 50;
            d.EnterSchizoRoute(sim, shiki);
            eyes.PermanentVisionRadius = 900f;

            sim.StartDuelEventRound(showBriefing: false);
            Assert.IsTrue(d.VoidTrial.IsActive);
            Assert.AreEqual(TohnoVoidTrialPhase.Searching, d.VoidTrial.Phase);

            // Push Nanaya to MaxStacks (100) while searching inside Void Mansion -> immediate early abort.
            d.ModifyNanayaStacks(shiki, d.MaxStacks - d.NanayaStacks(shiki));
            sim.Step();
            Assert.AreEqual(TohnoVoidTrialPhase.Failed, d.VoidTrial.Phase,
                "Hitting 100 Nanaya stacks inside Void Trial must abort the trial immediately.");

            // After fade completes, Tohno leaves Void into Duel Lobby and immediately evolves to Pure Nanaya with full vision.
            StepSeconds(sim, TohnoVoidTrial.FinishFadeDuration + 0.15f);
            Assert.IsFalse(d.VoidTrial.IsActive);
            Assert.AreEqual(TohnoEvolution.PureNanaya, d.Evolution);
            Assert.IsFalse(d.IsPureNanayaAwakening, "Returning to Duel Lobby must not freeze Tohno in 13.5 s awakening.");
            Assert.IsFalse(d.SchizoRouteActive);
            Assert.IsNull(TohnoMysticEyesModifier.Of(shiki));
            Assert.AreEqual(eyes.StartVisionRadius, eyes.PermanentVisionRadius, 1e-3f);
            Assert.IsNotNull(ally);
            Assert.IsNotNull(enemy);
        }

        [Test]
        public void SchizoRoute_Round10AlwaysTriggersMansionEvent_EvenAtMinimumBaseChance()
        {
            var nav = TestData.FuyukiNav();
            var sim = new Simulation(nav: nav);
            sim.Rounds.Enabled = true;

            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            sim.Spawn(1, new Vector2(400f, 0f), 2000f, 340f, Loadouts.Ikki);
            var d = TohnoShikiD.Of(shiki);

            d.TohnoStacks = 50;
            d.NanayaBaseStacks = 50;
            d.EnterSchizoRoute(sim, shiki);
            Assert.AreEqual(20.0f, d.ComputeTohnoMansionEventChance(sim, shiki), 1e-4f);

            // Advance into Round 10 naturally -> Mansion Event MUST always trigger regardless of low 20% base Satsujinki chance!
            sim.Rounds.RoundNumber = TohnoMansionEventState.EventRound - 1;
            sim.StartRound();
            Assert.AreEqual(TohnoMansionEventState.EventRound, sim.Rounds.RoundNumber);
            Assert.IsTrue(sim.Rounds.TohnoMansionEvent.Active,
                "Round 10 Mansion Event must ALWAYS trigger when Tohno is on the Schizophrenic route.");
            Assert.AreEqual(shiki.Id, sim.Rounds.TohnoMansionEvent.TriggerUnitId);
        }

        [Test]
        public void SchizoRoute_AuditFixes_RestartClearsMansionLock_ZoneSnowAndDuelBlockVisions_QteGraceAndVoidPhantomsRead()
        {
            var nav = TestData.FuyukiNav();

            // 1. RestartRound and Forced draw during Round 10 Mansion must clear MansionEventReached & unlock Mystic Eyes (no softlock).
            var simMansion = new Simulation(nav: nav);
            simMansion.Rounds.Enabled = true;
            var shikiM = SpawnTohno(simMansion, 0, Vector2.Zero);
            simMansion.Spawn(1, new Vector2(400f, 0f), 2000f, 340f, Loadouts.Ikki);
            var dM = TohnoShikiD.Of(shikiM);
            dM.TohnoStacks = 50;
            dM.NanayaBaseStacks = 50;
            dM.EnterSchizoRoute(simMansion, shikiM);
            simMansion.StartTohnoMansionEventRound(showBriefing: false);
            Assert.IsTrue(dM.MansionEventReached);
            Assert.IsTrue(TohnoShikiCombo.IsLockedOn(shikiM));

            simMansion.EndRound(-1, RoundEndReason.Forced);
            Assert.IsTrue(dM.MansionEventReached, "Forced end of Round 10 Mansion preserves MansionEventReached for subsequent rounds.");
            Assert.IsFalse(TohnoShikiCombo.IsLockedOn(shikiM), "Ending Round 10 Mansion must unlock Mystic Eyes.");

            // Re-enter Mansion and test RestartRound() onto a non-Round-10 round -> must clear MansionEventReached & unlock Mystic Eyes (no softlock).
            simMansion.StartTohnoMansionEventRound(showBriefing: false);
            Assert.IsTrue(dM.MansionEventReached);
            Assert.IsTrue(TohnoShikiCombo.IsLockedOn(shikiM));

            simMansion.Rounds.RoundNumber = TohnoMansionEventState.EventRound - 1;
            simMansion.RestartRound();
            Assert.IsFalse(simMansion.Rounds.TohnoMansionEvent.Active);
            Assert.IsFalse(dM.MansionEventReached, "RestartRound during Mansion must clear MansionEventReached.");
            Assert.IsFalse(TohnoShikiCombo.IsLockedOn(shikiM), "RestartRound during Round 10 Mansion must unlock Mystic Eyes.");

            // 2. Double-QTE EndActiveVision cleanup, 0.12 s QTE grace exposure, ZoneSnow isolation, and Duel fight vision block.
            var simVis = new Simulation(nav: nav);
            simVis.Rounds.Enabled = true;
            var shikiV = SpawnTohno(simVis, 0, Vector2.Zero);
            simVis.Spawn(1, new Vector2(400f, 0f), 2000f, 340f, Loadouts.Ikki);
            var dV = TohnoShikiD.Of(shikiV);
            dV.TohnoStacks = 78;
            dV.NanayaBaseStacks = 78;
            dV.EnterSchizoRoute(simVis, shikiV);
            simVis.StartRound();
            simVis.Rounds.BuyTimeRemaining = 0f;

            Assert.IsTrue(dV.Schizophrenia.TryStartVision(simVis, shikiV, dV, TohnoSchizoKind.PhantomNanaya, ignoreAloneCheck: true));
            Assert.IsTrue(dV.Schizophrenia.QteIsDouble);
            Assert.AreNotEqual(QteKey.None, dV.Schizophrenia.QteExpectedKey2);
            // Advance into the 0.12 s pre-FieldQte grace window -> FieldQteActive must be true with BlocksSkillKeys == false.
            dV.Schizophrenia.Elapsed = dV.Schizophrenia.Duration - 0.06f;
            Assert.IsTrue(simVis.TryGetLocalIllusionState(shikiV, out var graceState));
            Assert.IsTrue(graceState.FieldQteActive, "0.12 s QTE grace must expose FieldQteActive so PlayerInput accepts early parry.");
            Assert.IsFalse(graceState.FieldQteBlocksSkillKeys, "0.12 s QTE grace must not hijack unrelated skill keys.");
            Assert.Less(graceState.FieldQteProgress, 0.01f);

            // Moving Tohno into ZoneSnow must end the active vision cleanly (resetting double-QTE fields) and refuse new visions.
            shikiV.Position = nav.NearestFree(MapNavGrid.SnowArenaCenter, MapNavGrid.ZoneSnow);
            simVis.Step();
            Assert.AreEqual(TohnoSchizoKind.None, dV.Schizophrenia.ActiveKind, "Entering ZoneSnow must end active Schizophrenia vision.");
            Assert.AreEqual(QteKey.None, dV.Schizophrenia.QteExpectedKey2, "EndActiveVision must clear QteExpectedKey2.");
            Assert.IsFalse(dV.Schizophrenia.QteIsDouble, "EndActiveVision must clear QteIsDouble.");
            Assert.IsFalse(dV.Schizophrenia.TryStartVision(simVis, shikiV, dV, TohnoSchizoKind.Heartbeat, ignoreAloneCheck: true),
                "ZoneSnow must block new Schizophrenia visions.");

            // 3. TohnoVoidPhantoms.Read must reject malformed snapshots; F10 preset 0 & 1v1 SkipDuelEventTimer must exit VoidTrial.
            using (var ms = new System.IO.MemoryStream())
            using (var w = new System.IO.BinaryWriter(ms))
            {
                w.Write(-5); // invalid negative HitCount
                w.Write(1.0f);
                w.Write((ushort)0);
                w.Write((byte)0);
                ms.Position = 0;
                using var r = new System.IO.BinaryReader(ms);
                var phantoms = new TohnoVoidPhantoms();
                Assert.Throws<System.IO.InvalidDataException>(() => phantoms.Read(r));
            }
            using (var ms2 = new System.IO.MemoryStream())
            using (var w2 = new System.IO.BinaryWriter(ms2))
            {
                w2.Write(0);
                w2.Write(1.0f);
                w2.Write((ushort)0);
                w2.Write((byte)1);
                w2.Write((byte)1);
                w2.Write(float.NaN); w2.Write(0f);
                w2.Write(1f); w2.Write(0f);
                w2.Write(0f); w2.Write(0f);
                w2.Write(0f); w2.Write(0f);
                w2.Write(100f); w2.Write(0f); w2.Write(0f); w2.Write(0f); w2.Write(5f);
                ms2.Position = 0;
                using var r2 = new System.IO.BinaryReader(ms2);
                var phantoms2 = new TohnoVoidPhantoms();
                Assert.Throws<System.IO.InvalidDataException>(() => phantoms2.Read(r2));
            }

            // 1v1 Round 8 Duel: SkipDuelEventTimer() exits Void so Duel advances to Intro, and F10 preset 0 exits Void cleanly.
            var simDuel = new Simulation(nav: nav);
            simDuel.Rounds.Enabled = true;
            var shikiD = SpawnTohno(simDuel, 0, Vector2.Zero);
            simDuel.Spawn(1, new Vector2(400f, 0f), 2000f, 340f, Loadouts.Ikki);
            var dD = TohnoShikiD.Of(shikiD);
            dD.TohnoStacks = 50;
            dD.NanayaBaseStacks = 50;
            dD.EnterSchizoRoute(simDuel, shikiD);
            simDuel.StartDuelEventRound(showBriefing: false);
            Assert.IsTrue(dD.VoidTrial.IsActive);
            Assert.IsTrue(simDuel.SkipDuelEventTimer(), "SkipDuelEventTimer must advance 1v1 Round 8 Duel even when Tohno is in Void.");
            Assert.IsFalse(dD.VoidTrial.IsActive);
            Assert.IsTrue(simDuel.Rounds.Duel.IsIntro);
            simDuel.SkipDuelEventTimer(); // Intro -> Fighting
            Assert.IsTrue(simDuel.Rounds.Duel.IsFighting);
            Assert.IsFalse(dD.Schizophrenia.TryStartVision(simDuel, shikiD, dD, TohnoSchizoKind.Heartbeat, ignoreAloneCheck: true),
                "Active 1v1 Duel fight must block Schizophrenia visions.");

            Assert.IsTrue(dD.VoidTrial.TryEnter(simDuel, shikiD, dD, forceSandbox: true));
            ((ISandboxPresetAbility)dD).ApplySandboxPreset(simDuel, shikiD, 0);
            Assert.IsFalse(dD.VoidTrial.IsActive, "F10 Reset 0/0 preset must exit active VoidTrial cleanly.");
        }

        [Test]
        public void SchizoRoute_OpensAlliedDuelistMasterSealsInDuel()
        {
            var sim = new Simulation(nav: TestData.FuyukiNav());
            sim.Rounds.Enabled = true;
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var ally = sim.Spawn(0, new Vector2(150f, 0f), 2000f, 340f, Loadouts.Ikki);
            var allyMaster = sim.SpawnMaster(ally, Loadouts.Rin);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 340f, Loadouts.Vespa);
            var enemyMaster = sim.SpawnMaster(enemy, Loadouts.Rin);
            var d = TohnoShikiD.Of(shiki);
            d.TohnoStacks = 50;
            d.NanayaBaseStacks = 50;
            d.EnterSchizoRoute(sim, shiki);

            sim.StartDuelEventRound(showBriefing: false);
            ally.Position = MapNavGrid.DuelLobby0SealCenter;
            enemy.Position = MapNavGrid.DuelLobby1SealCenter;
            sim.SkipDuelEventTimer();
            sim.SkipDuelEventTimer();
            Assert.IsTrue(sim.Rounds.Duel.IsFighting);
            Assert.AreEqual(ally.Id, sim.Rounds.Duel.Duelist0Id);

            Assert.IsFalse(sim.IsDuelistOwnMasterInDuel(allyMaster), "Schizo Tohno's allied Duelist Master must act as a replacement Master.");
            Assert.IsFalse(sim.IsMasterAbilityLockedInDuel(allyMaster, allyMaster.Abilities[3]), "Allied Duelist Master D seal must be open.");
            Assert.IsTrue(sim.IsMasterAbilityLockedInDuel(enemyMaster, enemyMaster.Abilities[3]), "Enemy Duelist Master seals stay locked.");
        }

        [Test]
        public void HostileAllies_EnablesFriendlyFireAndDisguise_RespectsGuards_AndSnapshotRoundTrips()
        {
            // 1. Live trigger requires at least one living ally hero (never wastes a roll in 1v1).
            var simSolo = new Simulation();
            var soloShiki = SpawnTohno(simSolo, 0, Vector2.Zero);
            simSolo.Spawn(1, new Vector2(400f, 0f), 2000f, 340f, Loadouts.Ikki);
            var soloD = TohnoShikiD.Of(soloShiki);
            SetNanayaStacks(soloShiki, 60);
            Assert.IsFalse(soloD.Schizophrenia.TryStartVision(simSolo, soloShiki, soloD, TohnoSchizoKind.HostileAllies, ignoreAloneCheck: true, forceSandbox: false),
                "HostileAllies must not auto-trigger without a living allied hero.");

            // 2. With allies present, HostileAllies enables friendly fire & marks all allies (not self, own Master, or Wards) as hostile.
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var ownMaster = sim.SpawnMaster(shiki, Loadouts.Rin);
            var ally1 = sim.Spawn(0, new Vector2(180f, 0f), 3000f, 340f, Loadouts.Ikki);
            var ally2 = sim.Spawn(0, new Vector2(650f, 0f), 3000f, 340f, Loadouts.Vespa);
            var allyWard = sim.Spawn(0, new Vector2(120f, 80f), 2f, 0f, Loadouts.WardObserver);
            allyWard.Kind = UnitKind.Ward;
            allyWard.OwnerUnitId = ally1.Id;
            var enemy = sim.Spawn(1, new Vector2(900f, 0f), 3000f, 340f, Loadouts.LeiHeng);

            var d = TohnoShikiD.Of(shiki);
            d.TohnoStacks = 60;
            d.NanayaBaseStacks = 60;
            d.EnterSchizoRoute(sim, shiki);
            Assert.IsFalse(shiki.HitsAllies());
            Assert.IsFalse(shiki.IsSkillOpponent(ally1));

            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.HostileAllies, ignoreAloneCheck: true, forceSandbox: false));
            Assert.AreEqual(TohnoSchizoKind.HostileAllies, d.Schizophrenia.ActiveKind);
            Assert.AreEqual(TohnoSchizoSubPhase.Telegraph, d.Schizophrenia.SubPhase, "HostileAllies must open with anti-misclick grace Telegraph.");
            Assert.IsFalse(shiki.HitsAllies(), "During anti-misclick grace Telegraph, friendly fire must stay OFF.");
            Assert.IsFalse(shiki.IsSkillOpponent(ally1), "During grace, ally must not yet be hit as opponent.");

            var ill = (ILocalIllusionAbility)d;
            Assert.IsTrue(ill.TryGetLocalIllusionState(shiki, out var warnSt));
            Assert.IsTrue(warnSt.Active);
            Assert.IsTrue(warnSt.AllAlliesHostile, "Allies must already appear disguised as enemies during grace warning.");
            Assert.IsTrue(warnSt.HostileAlliesWarnActive);
            Assert.Greater(warnSt.HostileAllySilhouetteFlicker01, 0f);
            Assert.AreEqual(LocalIllusionHint.HostileAllies, warnSt.Hint);
            Assert.IsTrue(warnSt.IsUnitDisguisedAsHostile(shiki, ally1));

            // Casting Tohno Q directly onto ally1 during anti-misclick grace must deal 0 damage and 0 Nanaya penalty.
            float hpDuringGrace = ally1.Health;
            int stacksDuringGrace = d.NanayaStacks(shiki);
            int graceQIdx = SimTest.AbilityIndex<TohnoShikiQ>(shiki);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(graceQIdx, ally1.Position)));
            StepSeconds(sim, 0.55f);
            Assert.AreEqual(hpDuringGrace, ally1.Health, 1e-3f, "Skills cast during anti-misclick grace must NOT damage allies.");
            Assert.AreEqual(stacksDuringGrace, d.NanayaStacks(shiki));

            // Step past the remaining grace telegraph into Active friendly-fire phase.
            StepSeconds(sim, MathF.Max(0.05f, d.Schizophrenia.Duration - d.Schizophrenia.Elapsed) + 0.05f);
            shiki.abilities[graceQIdx].CooldownRemaining = 0f;
            shiki.Position = Vector2.Zero;
            ally1.Position = new Vector2(180f, 0f);
            Assert.AreEqual(TohnoSchizoSubPhase.Active, d.Schizophrenia.SubPhase);
            Assert.IsTrue(shiki.HitsAllies(), "HostileAllies must enable Perception.HitsAllies after grace expires.");
            Assert.IsTrue(shiki.IsSkillOpponent(ally1));
            Assert.IsTrue(shiki.IsSkillOpponent(ally2));
            Assert.IsFalse(shiki.IsSkillOpponent(shiki), "Must never treat self as opponent.");
            Assert.IsFalse(shiki.IsSkillOpponent(ownMaster), "Must never treat own Master as opponent.");
            Assert.IsFalse(shiki.IsSkillOpponent(allyWard), "Must never treat allied Wards as opponents.");

            Assert.IsTrue(ill.TryGetLocalIllusionState(shiki, out var st));
            Assert.IsTrue(st.Active);
            Assert.IsTrue(st.AllAlliesHostile);
            Assert.IsFalse(st.HostileAlliesWarnActive);
            Assert.Greater(st.HostileAllySilhouetteFlicker01, 0f);
            Assert.AreEqual(LocalIllusionHint.HostileAllies, st.Hint);
            Assert.IsTrue(st.IsUnitDisguisedAsHostile(shiki, ally1));
            Assert.IsTrue(st.IsUnitDisguisedAsHostile(shiki, ally2));
            Assert.IsFalse(st.IsUnitDisguisedAsHostile(shiki, shiki));
            Assert.IsFalse(st.IsUnitDisguisedAsHostile(shiki, ownMaster));
            Assert.IsFalse(st.IsUnitDisguisedAsHostile(shiki, allyWard));
            Assert.IsFalse(st.IsUnitDisguisedAsHostile(shiki, enemy));

            // 3. Basic attack, Tohno Q, Nanaya W knife, and offensive item (PigBrick) all hit and damage ally1.
            float hpBeforeBasic = ally1.Health;
            int stacksBefore = d.NanayaStacks(shiki);
            Assert.IsTrue(sim.Apply(shiki, Order.AttackUnit(ally1.Id, ally1.Position)));
            StepSeconds(sim, 0.55f);
            Assert.Less(ally1.Health, hpBeforeBasic, "Basic attacks must damage allied hero during HostileAllies.");
            Assert.AreEqual(stacksBefore + 1, d.NanayaStacks(shiki), "Damaging an ally during HostileAllies must grant +1 Nanaya stack.");
            Assert.AreEqual(0f, d.SchizoRoundDamageAccum, 1e-4f, "Damaging an ally must not charge Bloodlust enemy-damage cooldown bonus.");

            // Tohno Q dash/slash hits ally1.
            shiki.Position = Vector2.Zero;
            ally1.Position = new Vector2(220f, 0f);
            float hpBeforeQ = ally1.Health;
            int qIdx = SimTest.AbilityIndex<TohnoShikiQ>(shiki);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(qIdx, ally1.Position)));
            StepSeconds(sim, 0.55f);
            Assert.Less(ally1.Health, hpBeforeQ, "Tohno Q must damage allied hero during HostileAllies.");

            // Nanaya W knife projectile hits ally1, teleports behind, and completes pass-dash slash.
            d.NanayaStance = true;
            shiki.Position = Vector2.Zero;
            ally1.Position = new Vector2(300f, 0f);
            float hpBeforeNanayaW = ally1.Health;
            int nanayaWIdx = SimTest.AbilityIndex<NanayaW>(shiki);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(nanayaWIdx, ally1.Position)));
            StepSeconds(sim, 1.15f);
            Assert.Less(ally1.Health, hpBeforeNanayaW, "Nanaya W thrown knife + pass-dash must hit allied hero during HostileAllies.");

            // Offensive item (PigBrick) can target and damage ally1.
            shiki.Position = Vector2.Zero;
            ally1.Position = new Vector2(280f, 0f);
            Assert.IsTrue(sim.TryAddItem(shiki, ItemId.PigBrick));
            int brickSlot = shiki.FindItemSlot(ItemId.PigBrick);
            Assert.GreaterOrEqual(brickSlot, 0);
            float hpBeforeBrick = ally1.Health;
            Assert.IsTrue(sim.Apply(shiki, Order.UseItem(brickSlot, ally1.Position, ally1.Id)));
            StepSeconds(sim, 0.60f);
            Assert.Less(ally1.Health, hpBeforeBrick, "PigBrick must hit allied hero during HostileAllies.");

            // 4. Interrupt-safety: ally's Reaction Charm still triggers on friendly-fire damage, and protected ally is immune.
            var charm = sim.ApplyModifier<ReactionCharmModifier>(ally2, ally2, 5f);
            Assert.IsNotNull(charm);
            charm.CharmId = ItemId.Kawarimi;
            shiki.Position = new Vector2(480f, 0f);
            ally2.Position = new Vector2(600f, 0f);
            sim.ApplyDamage(shiki, ally2, 400f, isDirect: true);
            Assert.IsTrue(charm.Triggered, "Ally's Reaction Charm must still trigger on friendly-fire damage.");

            var prot = sim.ApplyModifier<ProtectionModifier>(ally2, ally2, 2f);
            Assert.IsNotNull(prot);
            float hpProtected = ally2.Health;
            Assert.IsFalse(sim.CanHitEnemy(shiki, ally2, isDirect: true), "Protected ally must remain immune during HostileAllies.");
            ally2.modifiers.Remove(prot);
            Assert.AreEqual(hpProtected, ally2.Health, 1e-3f);

            // 5. Snapshot round-trip preserves active HostileAllies state cleanly.
            byte[] snap;
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                sim.WriteState(w);
                snap = ms.ToArray();
            }
            var clone = new Simulation();
            using (var ms = new MemoryStream(snap))
            using (var r = new BinaryReader(ms))
                clone.ReadState(r);
            var cloneShiki = clone.GetUnit(shiki.Id);
            var cloneAlly1 = clone.GetUnit(ally1.Id);
            var cloneD = TohnoShikiD.Of(cloneShiki);
            Assert.AreEqual(TohnoSchizoKind.HostileAllies, cloneD.Schizophrenia.ActiveKind);
            Assert.AreEqual(TohnoSchizoSubPhase.Active, cloneD.Schizophrenia.SubPhase);
            Assert.IsTrue(cloneShiki.HitsAllies());
            Assert.IsTrue(cloneShiki.IsSkillOpponent(cloneAlly1));

            // 6. Expiry transitions to Aftermath (immediately disabling friendly fire & pending auto-attack) and then None.
            Assert.IsTrue(sim.Apply(shiki, Order.AttackUnit(ally1.Id, ally1.Position)));
            float remainingActive = MathF.Max(0.05f, d.Schizophrenia.Duration - d.Schizophrenia.Elapsed);
            StepSeconds(sim, remainingActive + 0.05f);
            Assert.AreEqual(TohnoSchizoKind.HostileAllies, d.Schizophrenia.ActiveKind);
            Assert.AreEqual(TohnoSchizoSubPhase.Aftermath, d.Schizophrenia.SubPhase);
            Assert.IsFalse(shiki.HitsAllies(), "Friendly fire must stop immediately on Aftermath.");
            Assert.IsFalse(shiki.IsSkillOpponent(ally1));
            Assert.AreEqual(-1, shiki.AttackWardId, "Pending basic attack on ally must cancel as soon as HostileAllies ends.");
            Assert.IsTrue(ill.TryGetLocalIllusionState(shiki, out var afterSt));
            Assert.IsFalse(afterSt.AllAlliesHostile);
            Assert.Greater(afterSt.HostileAllySilhouetteFlicker01, 0f, "Aftermath should smoothly fade crimson flicker.");

            StepSeconds(sim, d.Schizophrenia.HostileAlliesAftermathDuration + 0.1f);
            Assert.AreEqual(TohnoSchizoKind.None, d.Schizophrenia.ActiveKind);
        }

        [Test]
        public void SchizoRoute_AuditRegressionGuards_MansionDanteRevive_HostileCharm_SkillObsession_AndZones()
        {
            var nav = TestData.FuyukiNav();

            // 1. Round 10 Mansion + DanteClock revive re-locks Mystic Eyes without refilling decayed vision.
            var simM = new Simulation(nav: nav);
            simM.Rounds.Enabled = true;
            var mShiki = SpawnTohno(simM, 0, Vector2.Zero);
            var mEnemy = simM.Spawn(1, new Vector2(400f, 0f), 2000f, 340f, Loadouts.Ikki);
            var mD = TohnoShikiD.Of(mShiki);
            mD.TohnoStacks = 50; mD.NanayaBaseStacks = 50; mD.EnterSchizoRoute(simM, mShiki);
            simM.StartTohnoMansionEventRound(showBriefing: false);
            simM.Rounds.BuyTimeRemaining = 0f;

            var mCombo = TohnoShikiCombo.Of(mShiki);
            var mEyes = TohnoMysticEyesModifier.Of(mShiki);
            Assert.IsNotNull(mEyes);
            Assert.IsTrue(mEyes.LockedOn);
            Assert.IsTrue(simM.TryAddItem(mShiki, ItemId.DanteClock, preferMain: true));
            int clockSlot = mShiki.FindItemSlot(ItemId.DanteClock);
            Assert.IsTrue(simM.Apply(mShiki, Order.UseItem(clockSlot, mShiki.Position)));
            StepSeconds(simM, 2.0f);
            float visionBeforeDeath = mEyes.CurrentVisionRadius;
            Assert.Less(visionBeforeDeath, mCombo.StartVisionRadius - 5f);

            simM.ApplyDamage(mEnemy, mShiki, 9999f, bypassInvulnerability: true);
            Assert.IsFalse(mShiki.IsAlive);
            Assert.IsTrue(mShiki.RoundRevivePending);
            StepSeconds(simM, ItemCatalog.DanteClockDuration + 0.2f);
            Assert.IsTrue(mShiki.IsAlive, "DanteClock must revive Tohno inside Round 10 Mansion.");
            Assert.IsTrue(simM.Rounds.TohnoMansionEvent.Active && !simM.Rounds.TohnoMansionEvent.FinaleActive);
            Assert.IsTrue(TohnoShikiCombo.IsLockedOn(mShiki), "Revived Tohno must automatically re-lock Mystic Eyes in Round 10 Mansion.");
            var mEyesAfter = TohnoMysticEyesModifier.Of(mShiki);
            Assert.IsNotNull(mEyesAfter);
            Assert.LessOrEqual(mEyesAfter.CurrentVisionRadius, visionBeforeDeath + 1f, "Re-locking Mystic Eyes on revive must not refill decayed vision.");
            float visAfterRevive = mEyesAfter.CurrentVisionRadius;
            StepSeconds(simM, 1.0f);
            Assert.Less(mEyesAfter.CurrentVisionRadius, visAfterRevive - 2f, "Re-locked Mystic Eyes must continue decaying.");

            // 2. HostileAllies: ReactionCharms (TohsakaTokiomi & Bat) retaliate against friendly-fire Tohno,
            //    allied Masters/Decoys are excluded, and camouflaged allies remain hittable by AoE.
            var simH = new Simulation(nav: nav);
            var hShiki = SpawnTohno(simH, 0, Vector2.Zero);
            var hAlly = simH.Spawn(0, new Vector2(200f, 0f), 3000f, 340f, Loadouts.Ikki);
            var hAllyMaster = simH.SpawnOrReuseCompanion(hAlly, UnitKind.Master, Loadouts.Len, 1000f, 340f);
            hAllyMaster.MasterState = MasterState.Active;
            var hAllyDecoy = simH.SpawnOrReuseCompanion(hAlly, UnitKind.Decoy, Loadouts.HeroDecoy, 1000f, 340f);
            var hD = TohnoShikiD.Of(hShiki);
            hD.TohnoStacks = 60; hD.NanayaBaseStacks = 60; hD.EnterSchizoRoute(simH, hShiki);
            Assert.IsTrue(hD.Schizophrenia.TryStartVision(simH, hShiki, hD, TohnoSchizoKind.HostileAllies, ignoreAloneCheck: true, forceSandbox: false));
            StepSeconds(simH, hD.Schizophrenia.HostileAlliesGraceDuration + 0.15f);
            Assert.IsTrue(hShiki.HitsAllies());
            Assert.IsFalse(hShiki.IsSkillOpponent(hAllyMaster), "Allied Master must not be a HostileAllies opponent.");
            Assert.IsFalse(hShiki.IsSkillOpponent(hAllyDecoy), "Allied Decoy must not be a HostileAllies opponent.");
            Assert.IsTrue(((ILocalIllusionAbility)hD).TryGetLocalIllusionState(hShiki, out var hSt));
            Assert.IsFalse(hSt.IsUnitDisguisedAsHostile(hShiki, hAllyMaster));
            Assert.IsFalse(hSt.IsUnitDisguisedAsHostile(hShiki, hAllyDecoy));

            // Camouflaged ally must still be hittable by AoE during HostileAllies.
            hAlly.modifiers.Add(new HeiFakeDeathModifier { Parent = hAlly, Caster = hAlly, Remaining = 5f });
            Assert.IsFalse(simH.IsCamouflagedFrom(hAlly, hShiki), "Same-team camouflaged ally must not be camouflaged from teammate.");
            Assert.IsTrue(simH.CanHitEnemy(hShiki, hAlly, isDirect: false), "HostileAllies AoE must hit camouflaged teammate.");

            // TohsakaTokiomi charm on ally stuns friendly-fire Tohno.
            var tokiCharm = simH.ApplyModifier<ReactionCharmModifier>(hAlly, hAlly, 3f);
            tokiCharm.CharmId = ItemId.TohsakaTokiomi;
            simH.ApplyDamage(hShiki, hAlly, 200f, isDirect: true);
            Assert.IsTrue(tokiCharm.Triggered);
            StepSeconds(simH, tokiCharm.TriggerDelayRemaining + 0.1f);
            Assert.IsTrue(hShiki.IsStunned, "TohsakaTokiomi charm must stun friendly-fire Tohno.");
            simH.Dispel(hShiki, strong: true, buffs: false, debuffs: true);

            // Bat charm on ally teleports behind friendly-fire Tohno.
            hShiki.Position = Vector2.Zero;
            Simulation.Face(hShiki, Vector2.UnitX, instant: true);
            hAlly.Position = new Vector2(300f, 0f);
            var batCharm = simH.ApplyModifier<ReactionCharmModifier>(hAlly, hAlly, 3f);
            batCharm.CharmId = ItemId.Bat;
            simH.ApplyDamage(hShiki, hAlly, 200f, isDirect: true);
            Assert.IsTrue(batCharm.Triggered);
            StepSeconds(simH, batCharm.TriggerDelayRemaining + 0.1f);
            Assert.Less(hAlly.Position.X, 0f, "Bat charm must teleport ally behind friendly-fire Tohno.");

            // 3. SkillObsession ignores spells on cooldown and passive items.
            hD.Schizophrenia.Reset(sim: simH, caster: hShiki);
            Assert.IsTrue(simH.TryAddItem(hShiki, ItemId.BlackMarketGuard, preferMain: true));
            int passiveSlot = hShiki.FindItemSlot(ItemId.BlackMarketGuard);
            var q = TohnoShikiQ.Of(hShiki);
            int qIndex = Loadouts.Slots(Loadouts.TohnoShiki)[0];
            q.CooldownRemaining = 5f;
            Assert.IsTrue(hD.Schizophrenia.TryStartVision(simH, hShiki, hD, TohnoSchizoKind.SkillObsession, forceSandbox: true));
            StepSeconds(simH, hD.Schizophrenia.SkillObsessionGraceDuration + 0.2f);
            Assert.AreEqual(TohnoSchizoSubPhase.Active, hD.Schizophrenia.SubPhase);
            int stacksBefore = hD.NanayaStacks(hShiki);
            simH.Apply(hShiki, Order.Cast(qIndex, new Vector2(200f, 0f)));
            simH.Apply(hShiki, Order.UseItem(passiveSlot, hShiki.Position));
            Assert.AreEqual(stacksBefore, hD.NanayaStacks(hShiki), "SkillObsession must not penalize on-cooldown spells or passive items.");
            Assert.AreEqual(TohnoSchizoSubPhase.Active, hD.Schizophrenia.SubPhase);

            // 4. RestoreTrainingUnits returns heroes from ZoneMansion and ZoneVoid back to ZoneArena,
            //    and SatsujinkiF banish does not kidnap victim into another zone.
            var simZ = new Simulation(nav: nav);
            var zHero = SpawnTohno(simZ, 0, Vector2.Zero);
            var zVictim = simZ.Spawn(1, new Vector2(200f, 0f), 3000f, 340f, Loadouts.Vespa);
            zHero.Position = nav.NearestFree(MapNavGrid.MansionCenter, MapNavGrid.ZoneMansion);
            Assert.AreEqual(MapNavGrid.ZoneMansion, nav.ZoneId(zHero.Position.X, zHero.Position.Y));
            simZ.RestoreTrainingUnits();
            Assert.AreEqual(MapNavGrid.ZoneArena, nav.ZoneId(zHero.Position.X, zHero.Position.Y), "RestoreTrainingUnits must return hero from ZoneMansion.");
            zHero.Position = nav.NearestFree(MapNavGrid.VoidArenaCenter, MapNavGrid.ZoneVoid);
            Assert.AreEqual(MapNavGrid.ZoneVoid, nav.ZoneId(zHero.Position.X, zHero.Position.Y));
            simZ.RestoreTrainingUnits();
            Assert.AreEqual(MapNavGrid.ZoneArena, nav.ZoneId(zHero.Position.X, zHero.Position.Y), "RestoreTrainingUnits must return hero from ZoneVoid.");

            var arenaPos = nav.NearestFree(Vector2.Zero, MapNavGrid.ZoneArena);
            zVictim.Position = arenaPos;
            var banish = simZ.ApplyModifier<TohnoVoidBanishModifier>(zVictim, zHero, 1.5f, isDirect: false);
            banish.Stage = TohnoVoidBanishModifier.StageBanished;
            banish.BanishDuration = 0.9f;
            banish.DropDuration = 0.6f;
            banish.DropPos = arenaPos;
            zHero.Position = nav.NearestFree(MapNavGrid.MansionCenter, MapNavGrid.ZoneMansion);
            StepSeconds(simZ, 1.0f);
            Assert.AreEqual(MapNavGrid.ZoneArena, nav.ZoneId(zVictim.Position.X, zVictim.Position.Y),
                "Banished victim must land in original ZoneArena when caster moved to another zone.");
        }
    }
}
