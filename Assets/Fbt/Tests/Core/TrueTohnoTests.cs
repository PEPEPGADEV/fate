using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class TrueTohnoTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static Unit SpawnTohno(Simulation sim, int team, Vector2 pos) =>
            sim.Spawn(team, pos, 2000f, 340f, Loadouts.TohnoShiki);

        static void EvolveTrueTohno(Simulation sim, Unit shiki)
        {
            var d = TohnoShikiD.Of(shiki);
            ((ISandboxPresetAbility)d).ApplySandboxPreset(sim, shiki, 8);
            Assert.AreEqual(TohnoEvolution.TrueTohno, d.Evolution);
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

        static bool HasCue(Simulation sim, int unitId, int abilityIndex, int secondaryId, int fromIndex = 0)
        {
            var events = sim.Events;
            for (int i = fromIndex; i < events.Count; i++)
            {
                var ev = events[i];
                if (ev.UnitId == unitId && ev.Kind == SimEventKind.AbilityCue
                    && ev.AbilityIndex == abilityIndex && ev.SecondaryId == secondaryId)
                    return true;
            }
            return false;
        }

        [Test]
        public void TrueTohno_SlotRemapping_DEyes_FFissure_GFatalStrike_AndDuelRules()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(180f, 0f), 2000f, 340f, Loadouts.Ikki);

            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var d = TohnoShikiD.Of(shiki);
            var sf = SatsujinkiF.Of(shiki);
            var eyes = TohnoShikiCombo.Of(shiki);
            var ttg = TrueTohnoCombo.Of(shiki);

            // Switch to Nanaya stance first to verify TrueTohno evolution forces Tohno stance cleanly.
            Assert.IsTrue(d.Toggle(sim, shiki));
            Assert.IsTrue(d.NanayaStance);
            EvolveTrueTohno(sim, shiki);

            Assert.IsFalse(d.NanayaStance, "TrueTohno must force Tohno stance");
            Assert.IsTrue(d.IsPassiveFor(shiki), "Base TohnoShikiD stance toggle must be disabled in TrueTohno");
            Assert.IsFalse(d.CanUseInCurrentState(sim, shiki), "D stance swap must be disabled in TrueTohno");
            Assert.IsFalse(d.Toggle(sim, shiki), "D.Toggle must fail in TrueTohno");

            // Slot D shows Mystic Eyes (active, non-combo on D); slot F shows Death Fissure (SatsujinkiF); slot G shows TrueTohnoCombo (combo on G).
            Assert.AreSame(eyes, sim.ActiveForm(shiki, slots[3]), "D slot must resolve to Mystic Eyes");
            Assert.IsFalse(eyes.IsPassiveFor(shiki), "Mystic Eyes on D must be active/castable");
            Assert.IsTrue(sim.IsSlotVisible(shiki, slots[4]), "F slot must be visible in TrueTohno");
            Assert.AreSame(sf, sim.ActiveForm(shiki, slots[4]), "F slot must resolve to Death Fissure (SatsujinkiF)");
            Assert.AreSame(ttg, sim.ActiveForm(shiki, slots[7]), "G slot must resolve to TrueTohnoCombo");
            Assert.IsFalse(eyes.IsComboFor(shiki), "Mystic Eyes moved to D must NOT count as a G combo");
            Assert.IsTrue(ttg.IsComboFor(shiki), "TrueTohnoCombo on G must count as a G combo");
            Assert.IsNull(TohnoShikiQ.Of(shiki).AltSlotAbility(sim, shiki), "No dead Nanaya alt-pip on Q in TrueTohno");
            Assert.IsNull(eyes.AltSlotAbility(sim, shiki), "No dead Nanaya alt-pip on D Eyes in TrueTohno");
            Assert.IsNull(ttg.AltSlotAbility(sim, shiki), "No alt-pip on TrueTohnoCombo");

            // Duel rules: D (Mystic Eyes) and F (Death Fissure) must remain usable, G (TrueTohnoCombo) must be blocked.
            sim.ApplyModifier<DuelIntrusionModifier>(shiki, shiki, 10f);
            Assert.IsFalse(sim.IsAbilityBlockedInDuel(shiki, eyes), "Mystic Eyes on D must be usable in Duel");
            Assert.IsFalse(sim.IsAbilityBlockedInDuel(shiki, sf), "Death Fissure on F must be usable in Duel");
            Assert.IsTrue(sim.IsAbilityBlockedInDuel(shiki, ttg), "TrueTohnoCombo on G must be blocked in Duel");
            shiki.modifiers.RemoveAll(m => m is DuelIntrusionModifier);

            // Casting Mystic Eyes on D must NOT falsely grant combo-anchor immunity.
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.AreSame(eyes, shiki.Casting);
            Assert.IsFalse(shiki.IsComboAnchored, "Mystic Eyes cast on D must NOT be combo-anchored");

            // Wait for Mystic Eyes to complete and verify non-combo cooldown refresh respects IsComboFor.
            StepSeconds(sim, eyes.CastTimeFor(shiki) + 0.05f);
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki), "Pressing D must activate Mystic Eyes");
            Assert.AreEqual(2, eyes.EffectiveProjectileSliceMaxLevel(shiki), "TrueTohno Mystic Eyes gets upgraded LVL 2 projectile slice");
            Assert.AreEqual(180f, eyes.EffectiveProjectileSliceAngle(shiki), 0.1f);

            // Putting glasses back on via D in TrueTohno must NOT trigger Tohno Anemia even after >6s.
            StepSeconds(sim, 6.5f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsFalse(TohnoShikiCombo.IsActive(shiki));
            Assert.IsNull(TohnoAnemiaModifier.Of(shiki), "TrueTohno must not suffer post-Mystic-Eyes anemia");
            Assert.Greater(eyes.CooldownRemaining, 1f);

            // Non-upgraded Zelretch Sword refreshes non-combo D (Mystic Eyes), NOT combo G (TrueTohnoCombo).
            ttg.CooldownRemaining = 120f;
            sim.SpawnMaster(shiki, Loadouts.Rin);
            int zSlot = shiki.FindItemSlot(ItemId.ZelretchSword);
            Assert.GreaterOrEqual(zSlot, 0);
            Assert.IsTrue(sim.Apply(shiki, Order.UseItem(zSlot)));
            Assert.AreEqual(0f, eyes.CooldownRemaining, 1e-3f, "Zelretch non-combo refresh must reset Mystic Eyes on D");
            Assert.Greater(ttg.CooldownRemaining, 100f, "Zelretch non-combo refresh must NOT reset TrueTohnoCombo on G");
            Assert.IsNotNull(enemy);
        }

        [Test]
        public void TrueTohno_DeferredDamage_AccumulatesGraduallyDetonatesOnROrEyes_DecaysAndRoundTrips()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(180f, 0f), 4000f, 340f, Loadouts.Ikki);
            EvolveTrueTohno(sim, shiki);

            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var d = TohnoShikiD.Of(shiki);
            int dIdx = slots[3];

            // 1) Hit with Q (Eyes OFF): deals normal damage and stores 30% as StoredDamage without detonating.
            float hpBeforeQ = enemy.Health;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[0], enemy.Position)));
            StepSeconds(sim, 0.55f);
            float qDealt = hpBeforeQ - enemy.Health;
            Assert.Greater(qDealt, 10f, "Q must deal normal damage");

            var mod = TohnoDeferredDamageModifier.Of(enemy, shiki);
            Assert.IsNotNull(mod, "TrueTohno Q hit must apply TohnoDeferredDamageModifier");
            Assert.AreEqual(qDealt * (d.DeferredStorePct * 0.01f), mod.StoredDamage, 1.0f);
            Assert.AreEqual(mod.TotalDeferredDamage, enemy.DeferredDamage, 1e-3f, "Unit.DeferredDamage must expose neutral deferred total for HP bars");
            Assert.AreEqual(0f, mod.PendingDamage, 1e-3f);
            Assert.IsTrue(mod.TryGetOverheadBadge(out string prefix, out int badgeVal, out int badgeMax));
            Assert.AreEqual("ЛИНИИ", prefix);
            Assert.Greater(badgeVal, 0);
            Assert.AreEqual(0, badgeMax);
            Assert.IsFalse(HasCue(sim, shiki.Id, dIdx, TohnoShikiD.CueDeferredPop), "Q without Eyes must not detonate deferred damage");

            // 2) Stack a larger reserve so gradual detonation clearly consumes only a chunk per hit.
            mod.StoredDamage = 400f;
            mod.PeakDamage = 400f;
            mod.DecayDelayRemaining = d.DeferredDecayDelay;
            TohnoShikiQ.Of(shiki).CooldownRemaining = 0f;

            // Snapshot round-trip check.
            var snap = CloneSnapshot(sim);
            var snapEnemy = snap.GetUnit(enemy.Id);
            var snapMod = TohnoDeferredDamageModifier.Of(snapEnemy, snap.GetUnit(shiki.Id));
            Assert.IsNotNull(snapMod);
            Assert.AreEqual(400f, snapMod.StoredDamage, 1e-3f);
            Assert.AreEqual(400f, snapMod.PeakDamage, 1e-3f);
            Assert.AreEqual(400f, snapEnemy.DeferredDamage, 1e-3f);

            // 3) Activate Mystic Eyes on D and land Q: must gradually consume part of StoredDamage (NOT 100%).
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            StepSeconds(sim, TohnoShikiCombo.Of(shiki).CastTimeFor(shiki) + 0.05f);
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));

            enemy.Position = shiki.Position + new Vector2(140f, 0f);
            float hpBeforeEyesQ = enemy.Health;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[0], enemy.Position)));
            StepSeconds(sim, 0.35f);

            float eyesQTotalDealt = hpBeforeEyesQ - enemy.Health;
            Assert.Greater(eyesQTotalDealt, qDealt * 1.4f, "Q under Mystic Eyes must deal base + detonated deferred chunk");
            Assert.IsTrue(HasCue(sim, shiki.Id, dIdx, TohnoShikiD.CueDeferredPop), "Mystic Eyes hit must emit CueDeferredPop");
            Assert.Greater(mod.StoredDamage, 50f, "Gradual detonation must NOT dump all 400 deferred damage in a single Q");
            Assert.Less(mod.StoredDamage, 390f, "Gradual detonation must consume a chunk of StoredDamage");

            // Pending wounds from the Q hit settle into StoredDamage after SettleDelay (and wait out 1.0s Eyes recast CD).
            StepSeconds(sim, d.DeferredSettleDelay + 0.10f);
            Assert.AreEqual(0f, mod.PendingDamage, 1e-3f, "Pending deferred damage must settle into StoredDamage");
            StepSeconds(sim, 0.40f);

            // 4) Close Mystic Eyes via D and land R (17-Split): R must trigger gradual detonation even with Eyes OFF.
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsFalse(TohnoShikiCombo.IsActive(shiki));
            mod.StoredDamage = 300f;
            mod.PeakDamage = 300f;
            mod.DecayDelayRemaining = d.DeferredDecayDelay;
            enemy.Position = shiki.Position + new Vector2(220f, 0f);
            float storedBeforeR = mod.StoredDamage;

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[5], enemy.Position)));
            StepSeconds(sim, 2.2f);
            Assert.Less(mod.StoredDamage, storedBeforeR - 80f, "TohnoShikiR must gradually drain stored deferred damage across slashes with Eyes OFF");

            // 5) Decay after DecayDelay with no hits.
            mod.StoredDamage = 20f;
            mod.PendingDamage = 0f;
            mod.PeakDamage = 200f;
            mod.DecayDelayRemaining = d.DeferredDecayDelay;
            StepSeconds(sim, d.DeferredDecayDelay + 2.5f);
            Assert.IsNull(TohnoDeferredDamageModifier.Of(enemy, shiki), "Deferred damage must decay away after inactivity");
        }

        [Test]
        public void TrueTohnoG_ExecuteThresholdWithDeferredDamage_Full420sExecutionAndPauseVisionDecay()
        {
            var sim = new Simulation();
            sim.Rounds.Enabled = true;
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(160f, 0f), 2000f, 340f, Loadouts.Ikki);
            EvolveTrueTohno(sim, shiki);

            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var eyes = TohnoShikiCombo.Of(shiki);
            var ttg = TrueTohnoCombo.Of(shiki);
            int gSlot = slots[7];

            // 45% HP (900 / 2000) with 0 deferred damage -> above 35% execute threshold (700), so G does NOT highlight yet.
            enemy.Health = 900f;
            Assert.IsFalse(TrueTohnoCombo.IsExecuteThresholdMet(shiki, enemy, ttg.ExecuteHpPercent));
            Assert.IsFalse(((ISlotHighlightAbility)ttg).IsSlotHighlighted(sim, shiki));

            // Add 250 deferred damage -> effective HP = 650 < 700 (35%) -> execute-ready!
            var defMod = sim.ApplyModifier<TohnoDeferredDamageModifier>(enemy, shiki, 9999f);
            defMod.StoredDamage = 250f;
            defMod.PeakDamage = 250f;
            defMod.DecayDelayRemaining = 5f;
            Assert.IsTrue(TrueTohnoCombo.IsExecuteThresholdMet(shiki, enemy, ttg.ExecuteHpPercent));
            Assert.IsTrue(((ISlotHighlightAbility)ttg).IsSlotHighlighted(sim, shiki), "G slot must highlight when visible enemy is in execute range");
            Assert.IsTrue(defMod.TryGetOverheadBadge(out string badgePrefix, out _, out _));
            Assert.AreEqual("КАЗНЬ", badgePrefix, "Overhead badge must switch to КАЗНЬ when enemy enters execute threshold");

            // Open Mystic Eyes on D first to verify vision decay pauses during the 4.20 s G cutscene.
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            StepSeconds(sim, eyes.CastTimeFor(shiki) + 0.05f);
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));
            float visionBeforeG = TohnoMysticEyesModifier.Of(shiki).CurrentVisionRadius;

            // Cast TrueTohnoCombo (G) on enemy.
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(gSlot, enemy.Id, enemy.Position)));
            StepSeconds(sim, ttg.CastTime + 0.05f);

            Assert.IsTrue(ttg.Active, "TrueTohnoCombo must start after cast time");
            Assert.AreEqual(TrueTohnoComboStage.Opener, ttg.Stage);
            Assert.IsTrue(shiki.IsComboProtected);
            Assert.IsTrue(shiki.IsComboAnchored);
            Assert.IsFalse(ttg.HidesHud(shiki), "HUD must stay visible during TrueTohnoCombo");
            Assert.IsTrue(enemy.IsStunned);

            // Advance into RushAndSlash1 & Slash #1 (1.25 s) and verify snapshot round-trip.
            StepSeconds(sim, 1.25f);
            Assert.AreEqual(TrueTohnoComboStage.RushAndSlash1, ttg.Stage);
            Assert.AreNotEqual(0u, ttg.PhaseFlags & TrueTohnoCombo.FlagSlash1);
            var midSnap = CloneSnapshot(sim);
            var midTtg = TrueTohnoCombo.Of(midSnap.GetUnit(shiki.Id));
            Assert.AreEqual(TrueTohnoComboStage.RushAndSlash1, midTtg.Stage);
            Assert.AreEqual(enemy.Id, midTtg.VictimId);

            // Advance through Slash2 (1.84), CloseupRaise (2.30), Glint (2.60), Plunge (3.20) -> 3.50 s.
            StepSeconds(sim, 2.25f);
            Assert.AreEqual(TrueTohnoComboStage.PlungeAndKill, ttg.Stage);
            Assert.IsTrue(enemy.IsAlive, "Victim must stay alive until the 4.20 s execution finish");

            // Vision decay must stay paused during the G cutscene!
            float visionDuringG = TohnoMysticEyesModifier.Of(shiki).CurrentVisionRadius;
            Assert.AreEqual(visionBeforeG, visionDuringG, 5f, "Mystic Eyes permanent vision decay must pause during TrueTohnoCombo");

            // Finish at 4.20 s: instant kill!
            StepSeconds(sim, 0.90f);
            Assert.IsFalse(ttg.Active, "TrueTohnoCombo must end cleanly at 4.20 s");
            Assert.IsFalse(enemy.IsAlive, "TrueTohnoCombo must instantly kill victim at 4.20 s");
            Assert.IsTrue(ttg.UsedThisRound, "TrueTohnoCombo must mark UsedThisRound in round matches");
            Assert.IsTrue(ttg.IsExhausted(sim, shiki));
        }

        [Test]
        public void TrueTohnoG_AboveThreshold_CanCast_DealsPureBurst_DetonatesFullDeferredPool_AndFreezesDecay()
        {
            var sim = new Simulation();
            sim.Rounds.Enabled = true;
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(160f, 0f), 2000f, 340f, Loadouts.Ikki);
            EvolveTrueTohno(sim, shiki);

            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var ttg = TrueTohnoCombo.Of(shiki);
            int dIdx = slots[3];
            int gSlot = slots[7];

            // Enemy at 100% HP (2000 / 2000) with 300 stored + 60 pending deferred wounds and only 1.0 s before decay starts.
            var defMod = sim.ApplyModifier<TohnoDeferredDamageModifier>(enemy, shiki, 9999f);
            defMod.StoredDamage = 300f;
            defMod.PendingDamage = 60f;
            defMod.PeakDamage = 360f;
            defMod.SettleDelay = 0.28f;
            defMod.SettleRemaining = 0.28f;
            defMod.DecayDelay = 5.0f;
            defMod.DecayDelayRemaining = 1.0f;
            defMod.DecayPctPerSec = 6.0f;

            Assert.IsFalse(TrueTohnoCombo.IsExecuteThresholdMet(shiki, enemy, ttg.ExecuteHpPercent));
            Assert.IsFalse(((ISlotHighlightAbility)ttg).IsSlotHighlighted(sim, shiki));
            Assert.IsTrue(defMod.TryGetOverheadBadge(out string badgePrefix, out _, out _));
            Assert.AreEqual("ЛИНИИ", badgePrefix);

            // Casting G above 35% HP must succeed!
            float hpBefore = enemy.Health;
            float expectedPure = ttg.RawDamage(shiki);
            Assert.Greater(expectedPure, 500f, "TrueTohnoCombo must deal heavy pure burst above execute threshold");
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(gSlot, enemy.Id, enemy.Position)));

            bool sawDeferredPop = false;
            int totalTicks = TestTime.Ticks(ttg.CastTime + ttg.TotalDuration + 0.25f);
            for (int i = 0; i < totalTicks; i++)
            {
                sim.Step();
                if (HasCue(sim, shiki.Id, dIdx, TohnoShikiD.CueDeferredPop))
                    sawDeferredPop = true;
            }

            Assert.IsFalse(ttg.Active, "TrueTohnoCombo must finish cleanly at 4.20 s");
            Assert.IsTrue(ttg.UsedThisRound, "Non-execute TrueTohnoCombo must consume the round charge");
            Assert.IsTrue(enemy.IsAlive, "Enemy at 2000 HP must survive non-execute burst");
            float dealt = hpBefore - enemy.Health;
            Assert.AreEqual(expectedPure + 360f, dealt, 1.5f,
                "Non-execute G must deal full Pure burst + 100% of deferred pool with zero decay during the 4.20 s cutscene");
            Assert.AreEqual(0f, enemy.DeferredDamage, 1e-3f, "G must empty the target's deferred damage pool");
            Assert.IsNull(TohnoDeferredDamageModifier.Of(enemy, shiki), "G must remove the detonated deferred modifier");
            Assert.IsTrue(sawDeferredPop, "Detonating a non-empty deferred pool on G must emit CueDeferredPop");

            // Second cast on a full-HP target with 0 deferred damage deals pure burst alone and does not emit CueDeferredPop.
            ttg.OnRoundReset(sim, shiki);
            ttg.CooldownRemaining = 0f;
            enemy.Health = enemy.MaxHealth;
            enemy.Position = shiki.Position + new Vector2(150f, 0f);
            float hpBefore2 = enemy.Health;
            int evStart2 = sim.Events.Count;
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(gSlot, enemy.Id, enemy.Position)));

            bool sawPop2 = false;
            for (int i = 0; i < totalTicks; i++)
            {
                sim.Step();
                if (HasCue(sim, shiki.Id, dIdx, TohnoShikiD.CueDeferredPop, evStart2))
                    sawPop2 = true;
            }
            Assert.IsTrue(enemy.IsAlive);
            Assert.AreEqual(expectedPure, hpBefore2 - enemy.Health, 1.5f, "G without deferred pool must deal exact Pure damage");
            Assert.IsFalse(sawPop2, "G without deferred pool must not emit CueDeferredPop");
        }

        [Test]
        public void TrueTohnoG_RespectsLevel4Defense_AndInterruptCleanupAllowsRepeatCast()
        {
            var sim = new Simulation();
            sim.Rounds.Enabled = true;
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(160f, 0f), 2000f, 340f, Loadouts.Ikki);
            EvolveTrueTohno(sim, shiki);

            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var ttg = TrueTohnoCombo.Of(shiki);
            int gSlot = slots[7];
            int ttgIdx = shiki.Abilities is System.Collections.Generic.IList<Ability> list ? list.IndexOf(ttg) : -1;

            enemy.Health = 400f; // 20% HP (< 35%)
            Simulation.Face(enemy, new Vector2(-1f, 0f), instant: true);
            sim.ApplyDefense(enemy, enemy, level: 4, duration: 2.0f, angle: 360f, parry: ParryKind.None);

            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(gSlot, enemy.Id, enemy.Position)));
            StepSeconds(sim, ttg.CastTime + 0.05f);
            Assert.IsFalse(ttg.Active, "LVL 4 defense must block TrueTohnoCombo");
            Assert.IsTrue(HasCue(sim, shiki.Id, ttgIdx, TrueTohnoCombo.CueBlocked));
            Assert.IsTrue(enemy.IsAlive);

            // Reset cooldown & remove shield, start combo, then interrupt via round reset and confirm repeat cast works.
            ttg.CooldownRemaining = 0f;
            enemy.modifiers.RemoveAll(m => m is DefenseModifier);
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(gSlot, enemy.Id, enemy.Position)));
            StepSeconds(sim, ttg.CastTime + 0.50f);
            Assert.IsTrue(ttg.Active);

            ttg.OnRoundReset(sim, shiki);
            Assert.IsFalse(ttg.Active);
            Assert.IsFalse(ttg.UsedThisRound);
            Assert.IsFalse(enemy.IsStunned, "Interrupted TrueTohnoCombo must clear victim stun");

            // Repeat cast works cleanly.
            ttg.CooldownRemaining = 0f;
            enemy.Position = shiki.Position + new Vector2(150f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(gSlot, enemy.Id, enemy.Position)));
            StepSeconds(sim, ttg.CastTime + 0.05f);
            Assert.IsTrue(ttg.Active, "Repeat cast of TrueTohnoCombo after cleanup must succeed");
        }

        [Test]
        public void TrueTohnoF_SmoothFlightWithoutTeleports_DropsEnemyBesideMovedTohno_AndAppliesDeferredDamage()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(950f, 0f), 5000f, 340f, Loadouts.Ikki);
            EvolveTrueTohno(sim, shiki);

            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var sf = SatsujinkiF.Of(shiki);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], new Vector2(900f, 0f))));

            // Step through Windup, Ascent, and Dive measuring max single-tick horizontal & vertical deltas.
            float maxHorizStep = 0f;
            float maxHeightStep = 0f;
            float peakHeight = 0f;
            Vector2 prevPos = shiki.Position;
            float prevH = sim.UnitHeight(shiki);
            bool sawDive = false;

            for (int tick = 0; tick < TestTime.Ticks(1.50f); tick++)
            {
                sim.Step();
                if (sf.Phase == SatsujinkiFPhase.Dive) sawDive = true;
                float h = sim.UnitHeight(shiki);
                peakHeight = System.MathF.Max(peakHeight, h);
                float dh = Vector2.Distance(shiki.Position, prevPos);
                float dv = System.MathF.Abs(h - prevH);
                maxHorizStep = System.MathF.Max(maxHorizStep, dh);
                maxHeightStep = System.MathF.Max(maxHeightStep, dv);
                prevPos = shiki.Position;
                prevH = h;
            }

            Assert.IsTrue(sawDive, "F-F must progress smoothly through Dive");
            Assert.Greater(peakHeight, 380f, "F-F must reach full parabolic apex height");
            Assert.Less(maxHorizStep, 35f, $"F-F flight must be smooth without teleports (max horizontal step was {maxHorizStep:F1} u/tick)");
            Assert.Less(maxHeightStep, 45f, $"F-F vertical motion must be smooth without sudden snaps (max vertical step was {maxHeightStep:F1} u/tick)");
            Assert.IsTrue(sf.FissurePending, "Impact must arm delayed fissure");

            // Step until fissure banishes enemy, then move Tohno far away across the map.
            StepSeconds(sim, 1.10f);
            var banish = TohnoVoidBanishModifier.Of(enemy);
            Assert.IsNotNull(banish, "Delayed fissure must banish enemy");

            var movedPos = new Vector2(-1200f, 650f);
            shiki.Position = movedPos;
            Simulation.Face(shiki, new Vector2(0f, 1f), instant: true);

            // Wait for 5.0 s banish to end and 0.50 s sky drop to land -> enemy MUST land right beside moved Tohno!
            StepSeconds(sim, 5.05f);
            Assert.AreEqual(TohnoVoidBanishModifier.StageFalling, banish.Stage);
            float distAtReappear = Vector2.Distance(enemy.Position, shiki.Position);
            Assert.LessOrEqual(distAtReappear, 160f, $"Enemy must reappear right beside moved Tohno (dist={distAtReappear:F1} u)");

            StepSeconds(sim, 0.65f);
            Assert.IsNull(TohnoVoidBanishModifier.Of(enemy));
            Assert.LessOrEqual(Vector2.Distance(enemy.Position, shiki.Position), 170f, "Enemy must land right beside Tohno");
            Assert.Greater(enemy.DeferredDamage, 10f, "True Tohno F-F sky slam must accumulate deferred Death-Line damage");
        }
    }
}
