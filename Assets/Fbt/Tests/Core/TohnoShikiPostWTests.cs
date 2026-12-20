using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class TohnoShikiPostWTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static Unit SpawnTohno(Simulation sim, int team, Vector2 pos) =>
            sim.Spawn(team, pos, 2000f, 340f, Loadouts.TohnoShiki);

        static void StepSeconds(Simulation sim, float seconds)
        {
            int ticks = TestTime.Ticks(seconds);
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        static Simulation CloneSnapshot(Simulation server)
        {
            byte[] bytes;
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                server.WriteState(w);
                bytes = ms.ToArray();
            }
            var clone = new Simulation();
            using (var ms = new MemoryStream(bytes))
            using (var r = new BinaryReader(ms))
                clone.ReadState(r);
            return clone;
        }

        static void EvolveToPureNanaya(Simulation sim, Unit shiki)
        {
            ((ISandboxPresetAbility)TohnoShikiD.Of(shiki)).ApplySandboxPreset(sim, shiki, 7);
        }

        static int CountCueThisTick(Simulation sim, int unitId, int abilityIndex, int secondaryId)
        {
            int count = 0;
            var events = sim.Events;
            long tick = sim.Tick;
            for (int i = 0; i < events.Count; i++)
            {
                var ev = events[i];
                if (ev.Tick == tick && ev.UnitId == unitId && ev.Kind == SimEventKind.AbilityCue
                    && ev.AbilityIndex == abilityIndex && ev.SecondaryId == secondaryId)
                    count++;
            }
            return count;
        }

        static int SlotIdx(Unit unit, Ability ab) =>
            unit.Abilities is System.Collections.Generic.IList<Ability> list ? list.IndexOf(ab) : -1;

        [Test]
        public void PostWWindow_OnlyOpensInPureNanaya_AndExpiresCleanly()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var nw = NanayaW.Of(shiki);

            // Base Nanaya stance: W backflip must NOT unlock Q2 or E2.
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[1], new Vector2(400f, 0f))));
            StepSeconds(sim, 0.50f);
            Assert.AreEqual(0f, nw.PostWWindowRemaining, 1e-4f, "Base Nanaya must not open post-W Q2/E2 window");
            Assert.IsInstanceOf<NanayaQ>(sim.ActiveForm(shiki, slots[0]));
            Assert.IsInstanceOf<NanayaE>(sim.ActiveForm(shiki, slots[2]));
            Assert.IsFalse(NanayaQ2.Of(shiki).CanUseInCurrentState(sim, shiki));
            Assert.IsFalse(NanayaE2.Of(shiki).CanUseInCurrentState(sim, shiki));

            // Pure Nanaya: W backflip opens 3.5s window swapping Q -> NanayaQ2 and E -> NanayaE2.
            EvolveToPureNanaya(sim, shiki);
            nw.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[1], new Vector2(400f, 0f))));
            StepSeconds(sim, 0.50f);
            Assert.Greater(nw.PostWWindowRemaining, 2.5f, "Pure Nanaya W finish must open post-W window");
            Assert.IsInstanceOf<NanayaQ2>(sim.ActiveForm(shiki, slots[0]));
            Assert.IsInstanceOf<NanayaE2>(sim.ActiveForm(shiki, slots[2]));
            Assert.IsTrue(NanayaQ2.Of(shiki).CanUseInCurrentState(sim, shiki));
            Assert.IsTrue(NanayaE2.Of(shiki).CanUseInCurrentState(sim, shiki));

            // Snapshot preserves PostWWindowRemaining.
            var snap = CloneSnapshot(sim);
            Assert.AreEqual(nw.PostWWindowRemaining, NanayaW.Of(snap.GetUnit(shiki.Id)).PostWWindowRemaining, 1e-4f);

            // Window expires cleanly back to NanayaQ / NanayaE.
            StepSeconds(sim, 3.60f);
            Assert.AreEqual(0f, nw.PostWWindowRemaining, 1e-4f);
            Assert.IsInstanceOf<NanayaQ>(sim.ActiveForm(shiki, slots[0]));
            Assert.IsInstanceOf<NanayaE>(sim.ActiveForm(shiki, slots[2]));
        }

        [Test]
        public void NanayaQ2_FullThreeHitAerialSequence_DealsAllThreeHits_SlamsAndRoundTripsSnapshot()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(360f, 0f), 3000f, 340f, Loadouts.Ikki);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            EvolveToPureNanaya(sim, shiki);

            var nw = NanayaW.Of(shiki);
            var q2 = NanayaQ2.Of(shiki);
            int q2Idx = SlotIdx(shiki, q2);
            nw.OpenPostWWindow(shiki);
            Assert.IsInstanceOf<NanayaQ2>(sim.ActiveForm(shiki, slots[0]));

            float hpBefore = enemy.Health;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[0], enemy.Position)));
            int windupCues = CountCueThisTick(sim, shiki.Id, q2Idx, NanayaQ2.CueCastWindup);
            int dashCues = 0, hit1Cues = 0, hit2Cues = 0, hit3Cues = 0, slamLandCues = 0, landPoseCues = 0;

            // Step through 0.18s cast windup -> dash -> Hit 1 -> Hit 2 launch -> Hit 3 slam -> recovery.
            bool sawAirFollow = false;
            bool sawAirHeight = false;
            bool sawSlamSnapshot = false;
            for (int i = 0; i < TestTime.Ticks(1.80f); i++)
            {
                sim.Step();
                windupCues += CountCueThisTick(sim, shiki.Id, q2Idx, NanayaQ2.CueCastWindup);
                dashCues += CountCueThisTick(sim, shiki.Id, q2Idx, NanayaQ2.CueDashStart);
                hit1Cues += CountCueThisTick(sim, shiki.Id, q2Idx, NanayaQ2.CueHit1);
                hit2Cues += CountCueThisTick(sim, shiki.Id, q2Idx, NanayaQ2.CueHit2);
                hit3Cues += CountCueThisTick(sim, shiki.Id, q2Idx, NanayaQ2.CueHit3);
                slamLandCues += CountCueThisTick(sim, shiki.Id, q2Idx, NanayaQ2.CueVictimSlamLand);
                landPoseCues += CountCueThisTick(sim, shiki.Id, q2Idx, NanayaQ2.CueLandPose);
                if (q2.Phase == NanayaQ2Phase.AirFollow)
                {
                    sawAirFollow = true;
                    if (sim.UnitHeight(enemy) > 200f)
                        sawAirHeight = true;
                }
                if (q2.Phase == NanayaQ2Phase.SlamRecover && !sawSlamSnapshot)
                {
                    sawSlamSnapshot = true;
                    var clone = CloneSnapshot(sim);
                    var cloneQ2 = NanayaQ2.Of(clone.GetUnit(shiki.Id));
                    Assert.AreEqual(NanayaQ2Phase.SlamRecover, cloneQ2.Phase);
                    Assert.AreEqual(q2.TargetId, cloneQ2.TargetId);
                    Assert.AreEqual(q2.VictimSlamStartHeight, cloneQ2.VictimSlamStartHeight, 1e-3f);
                }
            }

            Assert.IsTrue(sawAirFollow, "Q2 must enter AirFollow after Hit 2 launch");
            Assert.IsTrue(sawAirHeight, "Q2 Hit 2 must launch victim high into the air");
            Assert.IsTrue(sawSlamSnapshot, "Q2 must reach SlamRecover and round-trip snapshot cleanly");
            Assert.AreEqual(NanayaQ2Phase.None, q2.Phase, "Q2 must finish cleanly");
            Assert.AreEqual(0f, nw.PostWWindowRemaining, 1e-4f, "Casting Q2 must consume post-W window");

            Assert.GreaterOrEqual(windupCues, 1);
            Assert.GreaterOrEqual(dashCues, 1);
            Assert.GreaterOrEqual(hit1Cues, 1);
            Assert.GreaterOrEqual(hit2Cues, 1);
            Assert.GreaterOrEqual(hit3Cues, 1);
            Assert.GreaterOrEqual(slamLandCues, 1);
            Assert.GreaterOrEqual(landPoseCues, 1);
            Assert.Less(enemy.Health, hpBefore - 50f, "Q2 3-hit combo must deal significant total damage");
        }

        [Test]
        public void NanayaQ2_StunDuringCombo_CancelsCleanly()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(260f, 0f), 3000f, 340f, Loadouts.Ikki);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            EvolveToPureNanaya(sim, shiki);

            NanayaW.Of(shiki).OpenPostWWindow(shiki);
            var q2 = NanayaQ2.Of(shiki);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[0], enemy.Position)));
            StepSeconds(sim, 0.40f);
            Assert.IsTrue(q2.IsActive, "Q2 should be mid-combo after contacting enemy");

            sim.ApplyModifier<StunModifier>(shiki, enemy, 0.5f, isDirect: true);
            sim.Step();
            Assert.AreEqual(NanayaQ2Phase.None, q2.Phase, "Stun must immediately abort Q2");
        }

        [Test]
        public void NanayaE2_ThreeStrikesWithoutClone_ExecutesAllCuesAndRoundTripsSnapshot()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(150f, 0f), 3000f, 340f, Loadouts.Ikki);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            EvolveToPureNanaya(sim, shiki);

            var nw = NanayaW.Of(shiki);
            var e2 = NanayaE2.Of(shiki);
            int e2Idx = SlotIdx(shiki, e2);
            nw.OpenPostWWindow(shiki);
            Assert.IsInstanceOf<NanayaE2>(sim.ActiveForm(shiki, slots[2]));

            int initialUnitCount = sim.Units.Count;
            float hpBefore = enemy.Health;
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(slots[2], enemy.Id, enemy.Position)));
            Assert.IsTrue(e2.IsActive, "E2 must activate immediately on unit-target cast");
            Assert.AreEqual(0f, nw.PostWWindowRemaining, 1e-4f, "Casting E2 must consume post-W window");

            int startCues = CountCueThisTick(sim, shiki.Id, e2Idx, NanayaE2.CueStart);
            int s1Cues = 0, ai1Cues = 0, step2Cues = 0, s2Cues = 0, ai2Cues = 0, step3Cues = 0, s3Cues = 0;
            bool checkedSnapshot = false;
            for (int i = 0; i < TestTime.Ticks(1.30f); i++)
            {
                sim.Step();
                startCues += CountCueThisTick(sim, shiki.Id, e2Idx, NanayaE2.CueStart);
                s1Cues += CountCueThisTick(sim, shiki.Id, e2Idx, NanayaE2.CueStrike1);
                ai1Cues += CountCueThisTick(sim, shiki.Id, e2Idx, NanayaE2.CueAfterimage1);
                step2Cues += CountCueThisTick(sim, shiki.Id, e2Idx, NanayaE2.CueStep2);
                s2Cues += CountCueThisTick(sim, shiki.Id, e2Idx, NanayaE2.CueStrike2);
                ai2Cues += CountCueThisTick(sim, shiki.Id, e2Idx, NanayaE2.CueAfterimage2);
                step3Cues += CountCueThisTick(sim, shiki.Id, e2Idx, NanayaE2.CueStep3);
                s3Cues += CountCueThisTick(sim, shiki.Id, e2Idx, NanayaE2.CueStrike3);
                if (!checkedSnapshot && e2.Stage >= 3 && e2.IsActive)
                {
                    checkedSnapshot = true;
                    var clone = CloneSnapshot(sim);
                    var cloneE2 = NanayaE2.Of(clone.GetUnit(shiki.Id));
                    Assert.IsTrue(cloneE2.IsActive);
                    Assert.AreEqual(e2.Stage, cloneE2.Stage);
                    Assert.AreEqual(e2.TargetId, cloneE2.TargetId);
                }
            }

            Assert.IsTrue(checkedSnapshot, "E2 must progress past Step 2 and round-trip snapshot cleanly");
            Assert.IsFalse(e2.IsActive, "E2 must finish cleanly at 1.10s without Phase 2 clone");
            Assert.AreEqual(initialUnitCount, sim.Units.Count, "E2 must NOT spawn any clone unit");

            Assert.AreEqual(1, startCues);
            Assert.AreEqual(1, s1Cues);
            Assert.AreEqual(1, ai1Cues);
            Assert.AreEqual(1, step2Cues);
            Assert.AreEqual(1, s2Cues);
            Assert.AreEqual(1, ai2Cues);
            Assert.AreEqual(1, step3Cues);
            Assert.AreEqual(1, s3Cues);
            Assert.Less(enemy.Health, hpBefore - 60f, "E2 3-strike combo must deal significant damage");
            Assert.Greater(enemy.Position.X, 400f, "E2 strikes must knock victim forward");
        }

        [Test]
        public void NanayaE2_StunDuringStrikes_CancelsCleanly()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(150f, 0f), 3000f, 340f, Loadouts.Ikki);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            EvolveToPureNanaya(sim, shiki);

            NanayaW.Of(shiki).OpenPostWWindow(shiki);
            var e2 = NanayaE2.Of(shiki);
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(slots[2], enemy.Id, enemy.Position)));
            StepSeconds(sim, 0.35f);
            Assert.IsTrue(e2.IsActive);

            sim.ApplyModifier<StunModifier>(shiki, enemy, 0.5f, isDirect: true);
            sim.Step();
            Assert.IsFalse(e2.IsActive, "Stun must immediately cancel E2");
        }
    }
}
