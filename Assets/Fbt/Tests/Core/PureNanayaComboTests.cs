using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class PureNanayaComboTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static Unit SpawnTohno(Simulation sim, int team, Vector2 pos) =>
            sim.Spawn(team, pos, 2000f, 340f, Loadouts.TohnoShiki);

        static void EvolvePureNanaya(Simulation sim, Unit shiki)
        {
            var d = TohnoShikiD.Of(shiki);
            ((ISandboxPresetAbility)d).ApplySandboxPreset(sim, shiki, 7);
            Assert.AreEqual(TohnoEvolution.PureNanaya, d.Evolution);
        }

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

        static bool HasCue(Simulation sim, int unitId, int abilityIndex, int secondaryId)
        {
            var events = sim.Events;
            for (int i = 0; i < events.Count; i++)
            {
                var ev = events[i];
                if (ev.UnitId == unitId && ev.Kind == SimEventKind.AbilityCue
                    && ev.AbilityIndex == abilityIndex && ev.SecondaryId == secondaryId)
                    return true;
            }
            return false;
        }

        [Test]
        public void PureNanaya_SlotRemapping_GIsCounterCombo_BaseStanceUnchanged()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var d = TohnoShikiD.Of(shiki);
            var ng = NanayaCombo.Of(shiki);
            var png = PureNanayaCombo.Of(shiki);

            Assert.IsNotNull(png);
            Assert.IsFalse(png.CanCast(sim, shiki), "PureNanayaCombo must not be castable before PureNanaya evolution");

            // Regular Nanaya stance keeps NanayaCombo (G4) on G slot.
            Assert.IsTrue(d.Toggle(sim, shiki));
            Assert.AreSame(ng, sim.ActiveForm(shiki, slots[7]));

            // Evolving into PureNanaya switches G slot to PureNanayaCombo.
            EvolvePureNanaya(sim, shiki);
            Assert.AreSame(png, sim.ActiveForm(shiki, slots[7]), "G slot must resolve to PureNanayaCombo in PureNanaya");
            Assert.IsNull(png.AltSlotAbility(sim, shiki), "PureNanaya G must not show a dead Tohno alt-pip");
            Assert.IsFalse(ng.CanCast(sim, shiki), "Base NanayaCombo must not be castable in PureNanaya");
            Assert.IsTrue(png.IsComboFor(shiki));
            Assert.IsTrue(png.IsCounterAbility(shiki));

            // Duel blocks G combo.
            sim.ApplyModifier<DuelIntrusionModifier>(shiki, shiki, 10f);
            Assert.IsTrue(sim.IsAbilityBlockedInDuel(shiki, png));
        }

        [Test]
        public void Stance_FreeMovement_NoFalseInvulnerability_ExpiresAndFiltersLowOrDotHits()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(220f, 0f), 2000f, 340f, Loadouts.Ikki);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var png = PureNanayaCombo.Of(shiki);
            int pngIdx = shiki.abilities.IndexOf(png);

            EvolvePureNanaya(sim, shiki);

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[7], Vector2.Zero)));
            sim.Step();

            Assert.AreEqual(PureNanayaComboStage.Stance, png.Stage);
            Assert.IsTrue(HasCue(sim, shiki.Id, pngIdx, PureNanayaCombo.CueStanceStart));
            Assert.IsFalse(shiki.IsComboProtected, "Counter stance must not grant false combo protection");
            Assert.IsFalse(shiki.IsComboAnchored, "Counter stance must not falsely combo-anchor caster");
            Assert.IsFalse(png.BlocksActions(shiki), "Caster must retain free movement/actions during 1.0s stance");
            Assert.IsFalse(png.HidesHud(shiki), "HUD must stay visible during counter stance");

            // Caster can move freely during stance.
            Assert.IsTrue(sim.Apply(shiki, Order.Move(new Vector2(0f, 300f))));
            StepSeconds(sim, 0.25f);
            Assert.Greater(shiki.Position.Y, 40f, "Caster must walk normally while counter stance is active");

            // Sub-threshold hit (< 75) and DoT must NOT trigger the counter.
            float hpBefore = shiki.Health;
            sim.ApplyDamage(enemy, shiki, 40f, isDirect: true);
            Assert.AreEqual(PureNanayaComboStage.Stance, png.Stage, "Hit below counter_min_damage must not trigger counter");
            Assert.Less(shiki.Health, hpBefore);

            using (sim.BeginDamageSourceScope(DamageSourceKind.DamageOverTime))
                sim.ApplyDamage(enemy, shiki, 120f, isDirect: true);
            Assert.AreEqual(PureNanayaComboStage.Stance, png.Stage, "DamageOverTime must not trigger counter");

            // Stance expires cleanly at 1.00 s without consuming UsedThisRound.
            StepSeconds(sim, 0.85f);
            Assert.AreEqual(PureNanayaComboStage.None, png.Stage);
            Assert.IsFalse(png.UsedThisRound, "Whiffed counter stance must not set UsedThisRound");
        }

        [Test]
        public void CounterProc_FullTimeline_HighHpDealsMagicalDamageAndPostStun_MovesPastVictim()
        {
            var sim = new Simulation();
            sim.Rounds.Enabled = true;
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(260f, 0f), 2000f, 340f, Loadouts.Ikki);
            enemy.MagicResistance = 0.20f;
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var png = PureNanayaCombo.Of(shiki);
            int pngIdx = shiki.abilities.IndexOf(png);

            EvolvePureNanaya(sim, shiki);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[7], Vector2.Zero)));
            sim.Step();
            Assert.AreEqual(PureNanayaComboStage.Stance, png.Stage);

            // Enemy lands a 150 dmg hit + same-tick stun: counter must negate damage AND block same-tick stun.
            float shikiHpBefore = shiki.Health;
            float dealt = sim.ApplyDamage(enemy, shiki, 150f, isDirect: true);
            var sameTickStun = sim.ApplyModifier<StunModifier>(shiki, enemy, 1.5f, isDirect: true);

            Assert.AreEqual(0f, dealt, 1e-4f, "Counter proc must negate incoming damage");
            Assert.AreEqual(shikiHpBefore, shiki.Health, 1e-3f);
            Assert.IsNull(sameTickStun, "Same-tick stun from countered hit must be blocked");
            Assert.AreEqual(PureNanayaComboStage.Opener, png.Stage);
            Assert.AreEqual(enemy.Id, png.VictimId);
            Assert.IsFalse(png.HidesHud(shiki), "HUD must stay visible during PureNanayaCombo");
            Assert.IsTrue(shiki.IsComboProtected);
            Assert.IsTrue(HasCue(sim, shiki.Id, pngIdx, PureNanayaCombo.CueStart));

            bool sawThrowSetup = false, sawAerial = false, sawNeckSnap = false, sawFlash = false, sawLand = false, sawEnd = false;
            int maxTicks = TestTime.Ticks(3.2f);
            for (int t = 0; t < maxTicks; t++)
            {
                sim.Step();
                if (HasCue(sim, shiki.Id, pngIdx, PureNanayaCombo.CueThrowSetup)) sawThrowSetup = true;
                if (HasCue(sim, shiki.Id, pngIdx, PureNanayaCombo.CueAerialCatch)) sawAerial = true;
                if (HasCue(sim, shiki.Id, pngIdx, PureNanayaCombo.CueNeckSnap)) sawNeckSnap = true;
                if (HasCue(sim, shiki.Id, pngIdx, PureNanayaCombo.CueFlashSfx)) sawFlash = true;
                if (HasCue(sim, shiki.Id, pngIdx, PureNanayaCombo.CueLand)) sawLand = true;
                if (HasCue(sim, shiki.Id, pngIdx, PureNanayaCombo.CueEnd))
                {
                    sawEnd = true;
                    break;
                }
            }

            Assert.IsTrue(sawThrowSetup, "Missing CueThrowSetup at 0.82 s");
            Assert.IsTrue(sawAerial, "Missing CueAerialCatch at 1.04 s");
            Assert.IsTrue(sawNeckSnap, "Missing CueNeckSnap at 1.72 s");
            Assert.IsTrue(sawFlash, "Missing CueFlashSfx at 2.02 s");
            Assert.IsTrue(sawLand, "Missing CueLand at 2.12 s");
            Assert.IsTrue(sawEnd, "Missing CueEnd at 2.72 s");
            Assert.AreEqual(PureNanayaComboStage.None, png.Stage);
            Assert.IsFalse(png.HidesHud(shiki));
            Assert.IsTrue(png.UsedThisRound);
            Assert.IsTrue(png.IsExhausted(sim, shiki));

            // Above 40% HP: survives with expected magical damage (11 * AGI * 0.80 MR) and 2.0 s post-stun.
            Assert.IsTrue(enemy.IsAlive);
            float expectedNet = shiki.Agility * png.DamageAgiMult * (1f - enemy.MagicResistance);
            Assert.AreEqual(2000f - expectedNet, enemy.Health, 1.5f);
            var postStun = enemy.FindModifier<StunModifier>();
            Assert.IsNotNull(postStun, "Victim must receive 2.0 s stun after surviving finisher");
            Assert.AreEqual(png.PostStunDuration, postStun.Remaining, 0.05f);

            // Caster landed +200 WC3 u (= +130 sim u) past victim along +X.
            Assert.Greater(shiki.Position.X, enemy.Position.X + 100f, "Caster must land past victim (+130 sim u)");
        }

        [Test]
        public void CounterProc_BelowExecuteThreshold_InstantlyKillsTarget_AndRoundResetAllowsRepeat()
        {
            var sim = new Simulation();
            sim.Rounds.Enabled = true;
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(200f, 0f), 2000f, 340f, Loadouts.Ikki);
            enemy.Health = 780f; // 39% <= 40% execute threshold
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var png = PureNanayaCombo.Of(shiki);

            EvolvePureNanaya(sim, shiki);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[7], Vector2.Zero)));
            sim.Step();

            sim.ApplyDamage(enemy, shiki, 120f, isDirect: true);
            Assert.AreEqual(PureNanayaComboStage.Opener, png.Stage);

            StepSeconds(sim, 2.85f);
            Assert.IsFalse(enemy.IsAlive, "Target at <= 40% HP must be executed at finisher");
            Assert.AreEqual(PureNanayaComboStage.None, png.Stage);

            // Round reset clears UsedThisRound and allows a clean 2nd execution.
            png.OnRoundReset(sim, shiki);
            png.CooldownRemaining = 0f;
            Assert.IsFalse(png.UsedThisRound);
            Assert.IsTrue(png.CanCast(sim, shiki));
        }

        [Test]
        public void InterruptSafety_BlocksGrabAgainstLvl4DefenseAndComboProtectedAttacker()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(180f, 0f), 2000f, 340f, Loadouts.Ikki);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var png = PureNanayaCombo.Of(shiki);
            int pngIdx = shiki.abilities.IndexOf(png);

            EvolvePureNanaya(sim, shiki);

            // 1. LVL 4 frontal defense blocks the grab, emits CueBlocked, and still negates incoming damage.
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[7], Vector2.Zero)));
            sim.Step();
            Simulation.Face(enemy, new Vector2(-1f, 0f), instant: true);
            sim.ApplyDefense(enemy, enemy, level: 4, duration: 2.0f, angle: 180f, parry: ParryKind.None);

            float hpBefore = shiki.Health;
            float dealt = sim.ApplyDamage(enemy, shiki, 120f, isDirect: true);
            Assert.AreEqual(0f, dealt, 1e-4f);
            Assert.AreEqual(hpBefore, shiki.Health, 1e-3f);
            Assert.AreEqual(PureNanayaComboStage.None, png.Stage);
            Assert.IsFalse(png.UsedThisRound);
            Assert.IsTrue(HasCue(sim, shiki.Id, pngIdx, PureNanayaCombo.CueBlocked));

            // 2. Protected / untargetable attacker cannot be counter-grabbed.
            enemy.modifiers.Clear();
            png.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[7], Vector2.Zero)));
            sim.Step();
            sim.ApplyModifier<ProtectionModifier>(enemy, enemy, 2.0f);
            float dealtProtected = sim.ApplyDamage(enemy, shiki, 120f, isDirect: true);
            Assert.Greater(dealtProtected, 0f, "Protected/untargetable attacker must not be grabbed by counter");
            Assert.AreEqual(PureNanayaComboStage.Stance, png.Stage);
        }

        [Test]
        public void SnapshotRoundTrip_PreservesMidCutsceneStateIdentically()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, new Vector2(100f, 50f));
            var enemy = sim.Spawn(1, new Vector2(320f, 50f), 2000f, 340f, Loadouts.Ikki);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var png = PureNanayaCombo.Of(shiki);

            EvolvePureNanaya(sim, shiki);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[7], Vector2.Zero)));
            sim.Step();
            sim.ApplyDamage(enemy, shiki, 120f, isDirect: true);
            StepSeconds(sim, 1.25f); // Mid AerialHold

            Assert.AreEqual(PureNanayaComboStage.AerialHold, png.Stage);

            var copy = CloneSnapshot(sim);
            var copyShiki = copy.GetUnit(shiki.Id);
            var copyPng = PureNanayaCombo.Of(copyShiki);

            Assert.AreEqual(png.Stage, copyPng.Stage);
            Assert.AreEqual(png.VictimId, copyPng.VictimId);
            Assert.AreEqual(png.StageTicks, copyPng.StageTicks);
            Assert.AreEqual(png.TotalTicks, copyPng.TotalTicks);
            Assert.AreEqual(png.PhaseFlags, copyPng.PhaseFlags);
            Assert.AreEqual(png.CasterAnchorPos, copyPng.CasterAnchorPos);
            Assert.AreEqual(png.VictimPos, copyPng.VictimPos);
            Assert.AreEqual(png.LandingPos, copyPng.LandingPos);
            Assert.AreEqual(png.FacingDir, copyPng.FacingDir);
        }
    }
}
