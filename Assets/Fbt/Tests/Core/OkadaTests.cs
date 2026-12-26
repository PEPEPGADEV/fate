using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class OkadaTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static Unit SpawnOkada(Simulation sim, int team, Vector2 pos) =>
            sim.Spawn(team, pos, 1950f, 345f, Loadouts.Okada);

        static Unit SpawnEnemy(Simulation sim, int team, Vector2 pos, float hp = 5000f) =>
            sim.Spawn(team, pos, hp, 330f, Loadouts.Proto);

        [Test]
        public void Snapshot_RoundTripsFullOkadaState()
        {
            var sim = new Simulation();
            var okada = SpawnOkada(sim, 0, Vector2.Zero);
            var enemyA = SpawnEnemy(sim, 1, new Vector2(300f, 0f), hp: 20000f);
            var enemyB = SpawnEnemy(sim, 1, new Vector2(520f, 120f), hp: 20000f);

            int qIdx = SimTest.AbilityIndex<OkadaQ>(okada);
            int wIdx = SimTest.AbilityIndex<OkadaW>(okada);
            int eIdx = SimTest.AbilityIndex<OkadaE>(okada);
            int dIdx = SimTest.AbilityIndex<OkadaD>(okada);
            int fIdx = SimTest.AbilityIndex<OkadaF>(okada);
            int rIdx = SimTest.AbilityIndex<OkadaR>(okada);
            int gIdx = SimTest.AbilityIndex<OkadaCombo>(okada);

            // D Manslayer + stationary parry stance
            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)));
            Assert.IsNotNull(OkadaManslayerModifier.Of(okada));
            var mD = SimTest.RoundTrip(sim);
            Assert.IsNotNull(OkadaManslayerModifier.Of(mD.GetUnit(okada.Id)));
            SimTest.StepSeconds(sim, OkadaD.Of(okada).ParryDuration + 0.05f);

            // Q non-targeted reverse blink-dash under Manslayer -> active dash + flanking clones
            Assert.IsTrue(sim.Apply(okada, Order.Cast(qIdx, enemyA.Position)));
            SimTest.StepSeconds(sim, OkadaQ.Of(okada).CastTime + 0.04f);
            Assert.IsTrue(OkadaQ.Of(okada).DashActive);
            Assert.IsTrue(OkadaQ.Of(okada).ClonesActive);
            var mQ = SimTest.RoundTrip(sim);
            Assert.IsTrue(OkadaQ.Of(mQ.GetUnit(okada.Id)).DashActive);
            Assert.IsTrue(OkadaQ.Of(mQ.GetUnit(okada.Id)).ClonesActive);
            SimTest.StepSeconds(sim, 0.55f);

            // W Moon Feint under Manslayer -> single active iaido decoy (1:1 mindgame with E)
            okada.Position = Vector2.Zero;
            enemyA.Position = new Vector2(900f, 0f);
            enemyB.Position = new Vector2(1000f, 0f);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(wIdx, new Vector2(300f, 0f))));
            SimTest.StepSeconds(sim, OkadaW.Of(okada).CastTime + 0.05f);
            Assert.IsTrue(OkadaW.Of(okada).DecoyActive);
            var mW = SimTest.RoundTrip(sim);
            Assert.IsTrue(OkadaW.Of(mW.GetUnit(okada.Id)).DecoyActive);
            SimTest.StepSeconds(sim, OkadaW.Of(okada).CloneDuration + 0.10f);

            // E Iaido Stance -> StanceActive + OkadaIaidoStanceModifier
            okada.Position = Vector2.Zero;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(eIdx, new Vector2(400f, 0f))));
            SimTest.StepSeconds(sim, OkadaE.Of(okada).CastTime + 0.05f);
            Assert.IsTrue(OkadaE.Of(okada).StanceActive);
            Assert.IsNotNull(okada.FindModifier<OkadaIaidoStanceModifier>());
            var mE = SimTest.RoundTrip(sim);
            Assert.IsTrue(OkadaE.Of(mE.GetUnit(okada.Id)).StanceActive);
            Assert.IsNotNull(mE.GetUnit(okada.Id).FindModifier<OkadaIaidoStanceModifier>());
            OkadaE.Of(okada).CancelActive(sim, okada);

            // F Hitokiri Pincers under Manslayer -> 3 phantoms Charging then Dashing
            OkadaD.Of(okada).GrantManslayer(sim, okada, 5f);
            okada.Position = Vector2.Zero;
            enemyA.Position = new Vector2(260f, 0f);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(fIdx, enemyA.Position)));
            SimTest.StepSeconds(sim, OkadaF.Of(okada).CastTime + 0.05f);
            Assert.AreEqual(OkadaFCloneStage.Charging, OkadaF.Of(okada).CloneStage);
            Assert.AreEqual(3, OkadaF.Of(okada).PhantomCount);
            var mF1 = SimTest.RoundTrip(sim);
            Assert.AreEqual(OkadaFCloneStage.Charging, OkadaF.Of(mF1.GetUnit(okada.Id)).CloneStage);
            Assert.AreEqual(3, OkadaF.Of(mF1.GetUnit(okada.Id)).PhantomCount);

            SimTest.StepSeconds(sim, OkadaF.Of(okada).ClonesDelay + 0.02f);
            Assert.AreEqual(OkadaFCloneStage.Dashing, OkadaF.Of(okada).CloneStage);
            var mF2 = SimTest.RoundTrip(sim);
            Assert.AreEqual(OkadaFCloneStage.Dashing, OkadaF.Of(mF2.GetUnit(okada.Id)).CloneStage);
            SimTest.StepSeconds(sim, 0.40f);

            // T Domain of Silence -> DomainActive + invisibility buff
            OkadaD.Of(okada).GrantManslayer(sim, okada, 5f);
            okada.Position = Vector2.Zero;
            enemyA.Position = new Vector2(220f, 0f);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(rIdx, okada.Position)));
            SimTest.StepSeconds(sim, OkadaR.Of(okada).CastTime + 0.05f);
            Assert.AreEqual(OkadaRStage.DomainActive, OkadaR.Of(okada).Stage);
            Assert.IsNotNull(okada.FindModifier<OkadaUltProtectModifier>());
            Assert.IsTrue(okada.IsInvisible);
            var mR = SimTest.RoundTrip(sim);
            Assert.AreEqual(OkadaRStage.DomainActive, OkadaR.Of(mR.GetUnit(okada.Id)).Stage);
            Assert.IsNotNull(mR.GetUnit(okada.Id).FindModifier<OkadaUltProtectModifier>());
            SimTest.StepSeconds(sim, 2.2f);

            // G combo -> Dashing -> StandoffWait -> StandoffFlash -> Executing
            enemyA.Position = new Vector2(360f, 0f);
            enemyB.Position = new Vector2(1900f, 0f);
            okada.Position = Vector2.Zero;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(gIdx, enemyA.Position)));
            SimTest.StepSeconds(sim, OkadaCombo.Of(okada).CastTime + 0.02f);
            Assert.AreEqual(OkadaComboStage.Dashing, OkadaCombo.Of(okada).Stage);
            var mG1 = SimTest.RoundTrip(sim);
            Assert.AreEqual(OkadaComboStage.Dashing, OkadaCombo.Of(mG1.GetUnit(okada.Id)).Stage);

            SimTest.StepSeconds(sim, 0.25f);
            Assert.AreEqual(OkadaComboStage.StandoffWait, OkadaCombo.Of(okada).Stage);
            Assert.IsNotNull(enemyA.FindModifier<OkadaComboHoldModifier>());
            var mG2 = SimTest.RoundTrip(sim);
            Assert.AreEqual(OkadaComboStage.StandoffWait, OkadaCombo.Of(mG2.GetUnit(okada.Id)).Stage);
            Assert.AreEqual(enemyA.Id, OkadaCombo.Of(mG2.GetUnit(okada.Id)).TargetId);
            Assert.IsNotNull(mG2.GetUnit(enemyA.Id).FindModifier<OkadaComboHoldModifier>());

            // Wait past entry grace, bluff once, then trigger victim false-start -> Executing
            SimTest.StepSeconds(sim, OkadaCombo.Of(okada).InputGrace + 0.05f);
            Assert.IsTrue(sim.Apply(okada, Order.QteInput(QteKey.W)));
            Assert.AreEqual(1, OkadaCombo.Of(okada).BluffsUsed);
            Assert.IsTrue(sim.Apply(enemyA, Order.QteInput(QteKey.Space)));
            Assert.AreEqual(OkadaComboStage.Executing, OkadaCombo.Of(okada).Stage);
            Assert.AreEqual(StandoffDuelOutcome.VictimFalseStart, OkadaCombo.Of(okada).Outcome);
            var mG3 = SimTest.RoundTrip(sim);
            Assert.AreEqual(OkadaComboStage.Executing, OkadaCombo.Of(mG3.GetUnit(okada.Id)).Stage);
            Assert.AreEqual(StandoffDuelOutcome.VictimFalseStart, OkadaCombo.Of(mG3.GetUnit(okada.Id)).Outcome);
            Assert.IsNotNull(mG3.GetUnit(enemyA.Id).FindModifier<OkadaComboHoldModifier>());
        }

        [Test]
        public void OkadaQWEF_ReworkedMechanics_QReturnAndDeepPass_WDecoy_EIaidoStance_FPincers()
        {
            var sim = new Simulation();
            var okada = SpawnOkada(sim, 0, Vector2.Zero);
            var enemy = SpawnEnemy(sim, 1, new Vector2(1500f, 0f), hp: 10000f);

            int qIdx = SimTest.AbilityIndex<OkadaQ>(okada);
            int wIdx = SimTest.AbilityIndex<OkadaW>(okada);
            int eIdx = SimTest.AbilityIndex<OkadaE>(okada);
            int fIdx = SimTest.AbilityIndex<OkadaF>(okada);
            var q = OkadaQ.Of(okada);
            var w = OkadaW.Of(okada);
            var e = OkadaE.Of(okada);
            var f = OkadaF.Of(okada);

            // 1a) Q whiff: blinks behind clicked point (600, 0) and returns all the way back to start origin (0, 0)!
            Assert.IsTrue(sim.Apply(okada, Order.Cast(qIdx, new Vector2(600f, 0f))));
            SimTest.StepSeconds(sim, q.CastTime + 0.03f);
            Assert.Greater(okada.Position.X, 900f, "Q must blink well behind targeted point");
            SimTest.StepSeconds(sim, 0.55f);
            Assert.IsFalse(q.DashActive);
            Assert.Less(Vector2.Distance(okada.Position, Vector2.Zero), 40f, "Whiffed Q must return all the way back to start origin");

            // 1b) Q hit: passes cleanly through enemy at (600, 0) and travels noticeably further past them (~360 u)!
            q.CooldownRemaining = 0f;
            okada.Position = Vector2.Zero;
            enemy.Position = new Vector2(600f, 0f);
            float enemyHpBeforeQ = enemy.Health;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(qIdx, enemy.Position)));
            SimTest.StepSeconds(sim, q.CastTime + 0.55f);
            Assert.IsFalse(q.DashActive);
            Assert.Less(enemy.Health, enemyHpBeforeQ, "Q reverse dash must damage hit enemy");
            Assert.Less(okada.Position.X, enemy.Position.X - 280f, "Q hit must travel noticeably past the enemy (~360 u)");
            Assert.Greater(okada.Position.X, enemy.Position.X - 460f, "Q hit must still stop ahead of origin after passing through");

            // 2a) W Moon Feint: crescent slash + backstep plants decoy; enemy walking into trigger radius gets sliced & rooted.
            okada.Position = Vector2.Zero;
            enemy.Position = new Vector2(285f, 0f); // inside 290 u crescent slash, outside 280 u decoy trigger ring
            float hpBeforeW = enemy.Health;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(wIdx, enemy.Position)));
            SimTest.StepSeconds(sim, w.CastTime + 0.05f);
            Assert.IsTrue(w.DecoyActive, "W must plant stationary iaido decoy at cast origin");
            Assert.Less(enemy.Health, hpBeforeW, "W crescent slash must damage enemy in front");
            Assert.IsTrue(w.SlotBadgeText(okada).StartsWith("×"), "W decoy badge must display live charge multiplier");
            SimTest.StepSeconds(sim, 0.35f);
            Assert.Less(okada.Position.X, -150f, "W must backstep Okada away from cursor");

            float hpBeforeTrap = enemy.Health;
            enemy.Position = w.DecoyPos + new Vector2(80f, 0f);
            SimTest.StepSeconds(sim, 0.15f);
            Assert.IsFalse(w.DecoyActive, "Proximity enemy must spring and consume W decoy");
            Assert.Less(enemy.Health, hpBeforeTrap, "Decoy trap must deal slash damage");
            Assert.IsTrue(enemy.IsRooted, "Decoy trap must root enemy");

            // 2b) W manual recast swaps Okada back to decoy immediately; longer-charged decoy deals more damage!
            SimTest.StepSeconds(sim, 0.8f);
            w.CooldownRemaining = 0f;
            okada.Position = Vector2.Zero;
            enemy.Position = new Vector2(900f, 0f);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(wIdx, new Vector2(300f, 0f))));
            SimTest.StepSeconds(sim, w.CastTime + 0.10f);
            Assert.IsTrue(w.DecoyActive);
            Vector2 decoyPos = w.DecoyPos;

            enemy.Position = decoyPos + new Vector2(220f, 0f);
            float hpBeforeQuickSwap = enemy.Health;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(wIdx, enemy.Position)));
            SimTest.StepSeconds(sim, 0.05f);
            Assert.IsFalse(w.DecoyActive);
            Assert.AreEqual(decoyPos.X, okada.Position.X, 15f, "W swap recast must blink back to decoy");
            float quickSwapDmg = hpBeforeQuickSwap - enemy.Health;
            Assert.Greater(quickSwapDmg, 0f, "W quick swap recast must hit enemy along lunge");

            SimTest.StepSeconds(sim, 0.8f);
            w.CooldownRemaining = 0f;
            okada.Position = Vector2.Zero;
            enemy.Position = new Vector2(900f, 0f);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(wIdx, new Vector2(300f, 0f))));
            SimTest.StepSeconds(sim, w.CastTime + 2.00f);
            Assert.IsTrue(w.DecoyActive);
            Assert.Greater(w.DecoyChargeFraction, 0.70f, "Holding W decoy must build charge fraction");

            enemy.Position = w.DecoyPos + new Vector2(220f, 0f);
            float hpBeforeChargedSwap = enemy.Health;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(wIdx, enemy.Position)));
            SimTest.StepSeconds(sim, 0.05f);
            float chargedSwapDmg = hpBeforeChargedSwap - enemy.Health;
            Assert.Greater(chargedSwapDmg, quickSwapDmg * 1.25f, "Charged W decoy swap must deal substantially more damage than an uncharged quick swap");

            // 3a) E Iaido Stance: matches W decoy radius (280 u), cancels on Move at 50% CD.
            SimTest.StepSeconds(sim, 0.8f);
            okada.Position = Vector2.Zero;
            enemy.Position = new Vector2(900f, 0f);
            Assert.AreEqual(w.CloneTriggerRadius, e.TriggerRadius, 1e-2f, "E Iaido Stance and W decoy must share identical trigger ring radius for mindgames");
            Assert.IsTrue(sim.Apply(okada, Order.Cast(eIdx, new Vector2(400f, 0f))));
            SimTest.StepSeconds(sim, e.CastTime + 0.05f);
            Assert.IsTrue(e.StanceActive);
            Assert.IsTrue(e.SlotBadgeText(okada).StartsWith("×"), "E Iaido badge must display live charge multiplier");
            Assert.IsNotNull(okada.FindModifier<OkadaIaidoStanceModifier>());

            Assert.IsTrue(sim.Apply(okada, Order.Move(new Vector2(-200f, 0f))));
            Assert.IsFalse(e.StanceActive, "Moving out of E Iaido Stance must cancel it cleanly");
            Assert.IsNull(okada.FindModifier<OkadaIaidoStanceModifier>());
            Assert.AreEqual(e.Cooldown * 0.5f, e.CooldownRemaining, 0.25f, "Cancelling E stance must refund 50% cooldown");

            // 3b) E Iaido Stance auto-counter: enemy stepping inside 280 u triggers automatic piercing lunge + stun!
            e.CooldownRemaining = 0f;
            okada.Position = Vector2.Zero;
            enemy.Position = new Vector2(900f, 0f);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(eIdx, new Vector2(400f, 0f))));
            SimTest.StepSeconds(sim, e.CastTime + e.StanceArmDelay + 0.05f);
            Assert.IsTrue(e.StanceActive);

            float hpBeforeCounter = enemy.Health;
            enemy.Position = new Vector2(200f, 0f);
            SimTest.StepSeconds(sim, 0.35f);
            Assert.IsFalse(e.StanceActive);
            Assert.Less(enemy.Health, hpBeforeCounter, "E Iaido auto-counter must lunge through intruding enemy");
            Assert.Greater(okada.Position.X, enemy.Position.X + 200f, "E Iaido lunge must pass cleanly through enemy");
            Assert.IsTrue(enemy.IsRooted, "E Iaido auto-counter must root intruding enemy");
            Assert.IsFalse(enemy.IsStunned, "E Iaido auto-counter must never stun in any variation");

            // 3c) E Iaido Stance manual recast (0 s cast): longer charge deals noticeably more damage than quick draw!
            SimTest.StepSeconds(sim, 0.9f);
            e.CooldownRemaining = 0f;
            okada.Position = Vector2.Zero;
            enemy.Position = new Vector2(400f, 0f);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(eIdx, enemy.Position)));
            SimTest.StepSeconds(sim, e.CastTime + 0.05f);
            Assert.IsTrue(e.StanceActive);

            float hpBeforeQuickE = enemy.Health;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(eIdx, enemy.Position)));
            SimTest.StepSeconds(sim, 0.35f);
            float quickDmg = hpBeforeQuickE - enemy.Health;
            Assert.Greater(quickDmg, 0f, "E Iaido quick recast lunge must hit enemy");
            Assert.IsTrue(enemy.IsRooted, "E Iaido manual recast lunge must root hit enemy");

            SimTest.StepSeconds(sim, 0.9f);
            e.CooldownRemaining = 0f;
            okada.Position = Vector2.Zero;
            enemy.Position = new Vector2(400f, 0f);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(eIdx, enemy.Position)));
            SimTest.StepSeconds(sim, e.CastTime + 1.85f);
            Assert.IsTrue(e.StanceActive);
            Assert.Greater(e.ChargeFraction, 0.70f, "Holding E stance must build charge fraction");

            float hpBeforeChargedE = enemy.Health;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(eIdx, enemy.Position)));
            SimTest.StepSeconds(sim, 0.35f);
            float chargedDmg = hpBeforeChargedE - enemy.Health;
            Assert.Greater(chargedDmg, quickDmg * 1.25f, "Charged E Iaido lunge must deal substantially more damage than an uncharged quick draw");

            // 4) F Hitokiri Pincers: 2 phantoms without D, pulls enemy inward + damages + stuns!
            SimTest.StepSeconds(sim, 0.9f);
            okada.Position = Vector2.Zero;
            Vector2 pincerCenter = new Vector2(380f, 0f);
            enemy.Position = pincerCenter + new Vector2(220f, 0f);
            float distBeforeF = Vector2.Distance(enemy.Position, pincerCenter);
            float hpBeforeF = enemy.Health;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(fIdx, pincerCenter)));
            SimTest.StepSeconds(sim, f.CastTime + 0.05f);
            Assert.AreEqual(OkadaFCloneStage.Charging, f.CloneStage);
            Assert.AreEqual(2, f.PhantomCount, "Without Manslayer/SwordGenius, F must summon 2 opposing phantoms");
            SimTest.StepSeconds(sim, f.ClonesDelay + f.ClonesDashTime + 0.05f);
            Assert.AreEqual(OkadaFCloneStage.None, f.CloneStage);
            Assert.Less(enemy.Health, hpBeforeF, "F pincers snap must deal heavy damage");
            Assert.Less(Vector2.Distance(enemy.Position, pincerCenter), distBeforeF - 60f, "F pincers must pull enemies inward toward center");
            Assert.IsTrue(enemy.IsStunned, "F pincers snap must stun caught enemies");
        }

        [Test]
        public void OkadaG_StandoffDuel_RelicGate_BluffFalseStart_ReactionOutcomes_AndCleanCleanup()
        {
            var sim = new Simulation();
            var okada = SpawnOkada(sim, 0, Vector2.Zero);
            var enemy = SpawnOkada(sim, 1, new Vector2(360f, 0f));
            enemy.MaxHealth = 20000f;
            enemy.Health = 20000f;
            sim.StartMatch(Vector2.Zero, new Vector2(360f, 0f), Vector2.Zero, startRoundImmediately: true, buyTime: 0f);
            sim.Step();

            int gIdx = SimTest.AbilityIndex<OkadaCombo>(okada);
            var g = OkadaCombo.Of(okada);

            // 1) Relic gate in round matches
            Assert.IsTrue(g.IsLocked(sim, okada));
            Assert.IsFalse(sim.Apply(okada, Order.Cast(gIdx, enemy.Position)));
            Assert.IsTrue(sim.GiveHeroRelic(okada));
            Assert.IsFalse(g.IsLocked(sim, okada));

            // 2) Capturing enemy in dash force-ends enemy active combo, applies undispellable hold,
            //    and victim premature press (false start) triggers empowered full FGO execution + Manslayer.
            var enemyAlly = SpawnEnemy(sim, 0, new Vector2(560f, 0f), hp: 20000f);
            Assert.IsTrue(sim.GiveHeroRelic(enemy));
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(SimTest.AbilityIndex<OkadaCombo>(enemy), enemyAlly.Position)));
            SimTest.StepSeconds(sim, OkadaCombo.Of(enemy).CastTime + 0.20f);
            Assert.AreEqual(OkadaComboStage.StandoffWait, OkadaCombo.Of(enemy).Stage, "Enemy Okada should be in active standoff combo");

            okada.Position = Vector2.Zero;
            enemy.Position = new Vector2(320f, 0f);
            float hpBeforeFalseStart = enemy.Health;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(gIdx, enemy.Position)));
            SimTest.StepSeconds(sim, g.CastTime + 0.25f);
            Assert.AreEqual(OkadaComboStage.StandoffWait, g.Stage);
            Assert.AreEqual(OkadaComboStage.None, OkadaCombo.Of(enemy).Stage, "Okada G capture must force-end enemy combo");
            Assert.IsNull(enemyAlly.FindModifier<OkadaComboHoldModifier>(), "Force-ending enemy Okada combo must release their captive");
            Assert.IsNotNull(enemy.FindModifier<OkadaComboHoldModifier>());

            sim.Dispel(enemy, strong: true, buffs: false, debuffs: true);
            Assert.IsNotNull(enemy.FindModifier<OkadaComboHoldModifier>(), "Okada G hold must survive strong dispel");

            // Entry grace blocks premature misclicks
            Assert.IsTrue(sim.Apply(enemy, Order.QteInput(QteKey.Space)));
            Assert.AreEqual(OkadaComboStage.StandoffWait, g.Stage, "Entry grace must protect against accidental buffered clicks");

            // After grace: bluff increments BluffSeq, then victim flinch -> VictimFalseStart
            SimTest.StepSeconds(sim, g.InputGrace + 0.05f);
            Assert.IsTrue(sim.Apply(okada, Order.QteInput(QteKey.W)));
            Assert.AreEqual(1, g.BluffsUsed);
            Assert.AreEqual(1, g.BluffSeq);

            Assert.IsTrue(sim.Apply(enemy, Order.QteInput(QteKey.Space)));
            Assert.AreEqual(OkadaComboStage.Executing, g.Stage);
            Assert.AreEqual(StandoffDuelOutcome.VictimFalseStart, g.Outcome);

            SimTest.StepSeconds(sim, g.ExecuteDuration + 0.05f);
            Assert.AreEqual(OkadaComboStage.None, g.Stage);
            float falseStartDamage = hpBeforeFalseStart - enemy.Health;
            Assert.Greater(falseStartDamage, 0f);
            Assert.IsNotNull(OkadaManslayerModifier.Of(okada), "Full FGO finisher must activate Manslayer");
            Assert.IsNull(enemy.FindModifier<OkadaComboHoldModifier>(), "Hold modifier must clear after execution");
            Assert.IsTrue(g.UsedThisRound);
            Assert.IsTrue(g.IsExhausted(sim, okada));

            // 3) Next round: Clash (within tolerance) vs VictimWon (deflect frees victim immediately & steals into R)
            sim.EndRound(0, RoundEndReason.Forced);
            for (int i = 0; i < TestTime.Ticks(10f) && sim.Rounds.InBuyPhase; i++)
                sim.Step();
            sim.Step();
            Assert.IsFalse(g.UsedThisRound);
            g.CooldownRemaining = 0f;

            enemy.MaxHealth = 20000f;
            enemy.Health = 20000f;
            okada.Position = Vector2.Zero;
            enemy.Position = new Vector2(320f, 0f);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(gIdx, enemy.Position)));
            SimTest.StepSeconds(sim, g.CastTime + 0.25f);
            Assert.AreEqual(OkadaComboStage.StandoffWait, g.Stage);

            // Step right into StandoffFlash
            SimTest.StepSeconds(sim, g.FlashDelay + 0.03f);
            Assert.AreEqual(OkadaComboStage.StandoffFlash, g.Stage);

            // Victim reacts faster than caster -> VictimWon: immediate hold release + graze damage + stolen skill in R!
            float hpBeforeDeflect = enemy.Health;
            Assert.IsTrue(sim.Apply(enemy, Order.QteInput(QteKey.Space)));
            SimTest.StepSeconds(sim, 0.14f);
            Assert.IsTrue(sim.Apply(okada, Order.QteInput(QteKey.Space)));
            Assert.AreEqual(OkadaComboStage.Executing, g.Stage);
            Assert.AreEqual(StandoffDuelOutcome.VictimWon, g.Outcome);
            Assert.IsNull(enemy.FindModifier<OkadaComboHoldModifier>(), "VictimWon must release victim hold immediately");
            Assert.IsTrue(OkadaShimatsuken.Of(okada).HasStolenMove, "VictimWon must auto-steal an active enemy skill into R");
            float deflectDamage = hpBeforeDeflect - enemy.Health;
            Assert.Greater(deflectDamage, 0f);
            Assert.Less(deflectDamage, falseStartDamage * 0.50f, "VictimWon graze must deal far less damage than full FGO finisher");

            SimTest.StepSeconds(sim, g.DeflectDuration + 0.05f);
            Assert.AreEqual(OkadaComboStage.None, g.Stage);
        }

        [Test]
        public void OkadaCombo_MasterEscapeBlocked_DSealDodgesDamage_AndLagFalseStart()
        {
            var sim = new Simulation();
            var okada = SpawnOkada(sim, 0, Vector2.Zero);
            var enemy = SpawnEnemy(sim, 1, new Vector2(320f, 0f), hp: 20000f);
            var enemyMaster = sim.SpawnMaster(enemy, Loadouts.Rin);
            enemyMaster.MasterMana = 7;
            int gIdx = SimTest.AbilityIndex<OkadaCombo>(okada);
            var g = OkadaCombo.Of(okada);

            // Capture enemy into standoff
            Assert.IsTrue(sim.Apply(okada, Order.Cast(gIdx, enemy.Position)));
            SimTest.StepSeconds(sim, g.CastTime + 0.25f);
            Assert.AreEqual(OkadaComboStage.StandoffWait, g.Stage);
            Assert.IsNotNull(enemy.FindModifier<OkadaComboHoldModifier>());
            Vector2 heldPos = enemy.Position;

            // Master Q (Delayed Teleport) & Master W (Short Teleport) cannot escape OkadaComboHoldModifier
            Assert.IsFalse(sim.Apply(enemy, Order.Cast(0, heldPos + new Vector2(500f, 0f)).WithMaster()), "Master Q seal must not cast while stunned in Okada G");
            Assert.IsFalse(sim.Apply(enemy, Order.Cast(1, heldPos + new Vector2(500f, 0f)).WithMaster()), "Master W seal must not escape anchored Okada G hold");

            // Master E (Recovery Burst) cannot dispel hold or interrupt Okada
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(2, enemy.Position).WithMaster()));
            SimTest.StepSeconds(sim, 0.05f);
            Assert.AreEqual(OkadaComboStage.StandoffWait, g.Stage, "Master E recovery burst must not cancel Okada G");
            Assert.IsNotNull(enemy.FindModifier<OkadaComboHoldModifier>(), "Master E dispel must not remove Okada G hold");
            Assert.Less(Vector2.Distance(heldPos, enemy.Position), 5f, "Enemy must remain anchored in place");

            // Lag-compensated pre-flash press during StandoffFlash must trigger VictimFalseStart, NOT a 0 ms god reaction
            for (int i = 0; i < TestTime.Ticks(g.FlashMaxDelay + 0.2f) && g.Stage == OkadaComboStage.StandoffWait; i++)
                sim.Step();
            sim.Step(); // ~16.7 ms into StandoffFlash
            Assert.AreEqual(OkadaComboStage.StandoffFlash, g.Stage);
            long preFlashViewTick = sim.Tick - 9; // pressed ~150 ms ago (before flash started on victim's screen)
            Assert.IsTrue(sim.Apply(enemy, new InputFrame(1, Order.QteInput(QteKey.Space), preFlashViewTick)));
            Assert.AreEqual(OkadaComboStage.Executing, g.Stage);
            Assert.AreEqual(StandoffDuelOutcome.VictimFalseStart, g.Outcome, "Pre-flash lag-compensated input must be judged as VictimFalseStart");

            // Pop Master D Seal (SealProtection) right before the blitz + impale hits: damage must be dodged while hold stays intact!
            enemyMaster.MasterMana = 7;
            float hpBeforeDSeal = enemy.Health;
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(3, enemy.Position).WithMaster()), "Master D seal must be castable during Okada G");
            var prot = enemy.FindModifier<ProtectionModifier>();
            Assert.IsNotNull(prot, "Master D seal must apply ProtectionModifier");
            Assert.IsNotNull(enemy.FindModifier<OkadaComboHoldModifier>(), "Master D seal must not release Okada G hold");

            // Step across Beat 2 (blitz at 0.42 s) and Beat 3b (impale at 1.17 s) while D Seal protection is active
            prot.Remaining = 2.0f;
            SimTest.StepSeconds(sim, 1.30f);
            Assert.AreEqual(hpBeforeDSeal, enemy.Health, 0.01f, "Master D seal (ProtectionModifier) must dodge Okada G damage");
            Assert.IsNotNull(enemy.FindModifier<OkadaComboHoldModifier>(), "Victim must stay held in combo while D seal dodges damage");

            // Once D seal expires, remaining rip ticks deal damage normally
            prot.Remaining = 0.01f;
            SimTest.StepSeconds(sim, g.ExecuteDuration);
            Assert.Less(enemy.Health, hpBeforeDSeal, "Damage after D seal expires must still land");
            Assert.AreEqual(OkadaComboStage.None, g.Stage);

            // Wrong-button punish during StandoffFlash: victim pressing wrong key (Q instead of Space) -> instant CasterWon!
            g.CooldownRemaining = 0f;
            okada.Position = Vector2.Zero;
            enemy.Position = new Vector2(320f, 0f);
            enemy.Health = 20000f;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(gIdx, enemy.Position)));
            SimTest.StepSeconds(sim, g.CastTime + 0.25f);
            Assert.AreEqual(OkadaComboStage.StandoffWait, g.Stage);
            for (int i = 0; i < TestTime.Ticks(g.FlashMaxDelay + 0.2f) && g.Stage == OkadaComboStage.StandoffWait; i++)
                sim.Step();
            sim.Step();
            Assert.AreEqual(OkadaComboStage.StandoffFlash, g.Stage);
            Assert.IsTrue(sim.Apply(enemy, new InputFrame(2, Order.QteInput(QteKey.Q), sim.Tick)));
            Assert.AreEqual(OkadaComboStage.Executing, g.Stage);
            Assert.AreEqual(StandoffDuelOutcome.CasterWon, g.Outcome, "Wrong button pressed by victim during flash must immediately punish with CasterWon");
            SimTest.StepSeconds(sim, g.ExecuteDuration + 0.05f);
            Assert.AreEqual(OkadaComboStage.None, g.Stage);

            // Caster double early mistake before flash -> blows draw (VictimWon)!
            g.CooldownRemaining = 0f;
            okada.Position = Vector2.Zero;
            enemy.Position = new Vector2(320f, 0f);
            enemy.Health = 20000f;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(gIdx, enemy.Position)));
            SimTest.StepSeconds(sim, g.CastTime + 0.25f);
            SimTest.StepSeconds(sim, g.InputGrace + 0.05f);
            Assert.AreEqual(OkadaComboStage.StandoffWait, g.Stage);
            Assert.IsTrue(sim.Apply(okada, Order.QteInput(QteKey.Space)));
            Assert.IsTrue(g.CasterEarlyFlinch, "1st caster mistake must flag CasterEarlyFlinch");
            Assert.AreEqual(g.MaxBluffs, g.BluffsUsed, "1st caster mistake must burn all remaining bluffs");
            Assert.AreEqual(OkadaComboStage.StandoffWait, g.Stage);
            Assert.IsTrue(sim.Apply(okada, Order.QteInput(QteKey.Space)));
            Assert.AreEqual(OkadaComboStage.Executing, g.Stage);
            Assert.AreEqual(StandoffDuelOutcome.VictimWon, g.Outcome, "2nd caster mistake before flash must self-punish into VictimWon");
        }

        [Test]
        public void OkadaR_DomainOfSilence_CompactRadius_Stealth_BreakOnStunOrExit_AndEmergeFinisher()
        {
            var sim = new Simulation();
            var okada = SpawnOkada(sim, 0, Vector2.Zero);
            var enemy = SpawnEnemy(sim, 1, new Vector2(240f, 0f), hp: 20000f);
            int rIdx = SimTest.AbilityIndex<OkadaR>(okada);
            var r = OkadaR.Of(okada);

            Assert.LessOrEqual(r.DomainRadius, 400f, "Domain of Silence must be compact (~380 u)");

            // 1) Stun mid-domain interrupts T without finisher or Strong Dispel.
            Assert.IsTrue(sim.Apply(okada, Order.Cast(rIdx, okada.Position)));
            SimTest.StepSeconds(sim, r.CastTime + 0.05f);
            Assert.AreEqual(OkadaRStage.DomainActive, r.Stage);
            Assert.IsNotNull(okada.FindModifier<OkadaUltProtectModifier>());
            Assert.IsTrue(okada.IsInvisible, "Okada must enter invisibility inside Domain of Silence");

            sim.ApplyModifier<RootModifier>(okada, enemy, 5f, isDirect: true);
            float enemyHpBeforeStun = enemy.Health;
            sim.ApplyModifier<StunModifier>(okada, enemy, 0.5f, isDirect: true);
            sim.Step();
            Assert.AreEqual(OkadaRStage.None, r.Stage, "External stun must break Domain of Silence immediately");
            Assert.IsNull(okada.FindModifier<OkadaUltProtectModifier>());
            Assert.IsNotNull(okada.FindModifier<RootModifier>(), "Interrupted Domain must not grant Strong Dispel");
            Assert.AreEqual(enemyHpBeforeStun, enemy.Health, 1e-3f, "Interrupted Domain must not trigger emerge finisher");
            Assert.IsFalse(enemy.IsStunned);

            // 2) Leaving the domain radius breaks T immediately without finisher or Strong Dispel.
            SimTest.StepSeconds(sim, 0.6f);
            sim.Dispel(okada, strong: true, buffs: false, debuffs: true);
            r.CooldownRemaining = 0f;
            okada.Position = Vector2.Zero;
            enemy.Position = new Vector2(240f, 0f);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(rIdx, okada.Position)));
            SimTest.StepSeconds(sim, r.CastTime + 0.05f);
            Assert.AreEqual(OkadaRStage.DomainActive, r.Stage);

            float enemyHpBeforeExit = enemy.Health;
            okada.Position = new Vector2(r.EffectiveDomainRadius(okada) + 80f, 0f);
            sim.Step();
            Assert.AreEqual(OkadaRStage.None, r.Stage, "Leaving Domain radius must end Domain immediately");
            Assert.IsNull(okada.FindModifier<OkadaUltProtectModifier>());
            Assert.AreEqual(enemyHpBeforeExit, enemy.Health, 1e-3f, "Leaving Domain must not trigger finisher");
            Assert.IsFalse(enemy.IsStunned);

            // 3) Casting G breaks active T immediately (no finisher, no Strong Dispel, no stealth leak into Standoff),
            //    while an uncastable G press (on cooldown) leaves T intact.
            r.CooldownRemaining = 0f;
            int gIdx = SimTest.AbilityIndex<OkadaCombo>(okada);
            var g = OkadaCombo.Of(okada);
            okada.Position = Vector2.Zero;
            enemy.Position = new Vector2(240f, 0f);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(rIdx, okada.Position)));
            SimTest.StepSeconds(sim, r.CastTime + 0.05f);
            Assert.AreEqual(OkadaRStage.DomainActive, r.Stage);

            g.CooldownRemaining = 10f;
            Assert.IsFalse(sim.Apply(okada, Order.Cast(gIdx, enemy.Position)));
            Assert.AreEqual(OkadaRStage.DomainActive, r.Stage, "Uncastable G press must not break active Domain");
            Assert.IsNotNull(okada.FindModifier<OkadaUltProtectModifier>());

            g.CooldownRemaining = 0f;
            sim.ApplyModifier<OkadaDomainSlowModifier>(okada, enemy, 5f, isDirect: true);
            float enemyHpBeforeG = enemy.Health;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(gIdx, enemy.Position)));
            Assert.AreEqual(OkadaRStage.None, r.Stage, "Starting G cast must immediately break Domain of Silence");
            Assert.IsNull(okada.FindModifier<OkadaUltProtectModifier>(), "Breaking T via G must immediately clear stealth/DR");
            Assert.IsFalse(okada.IsInvisible);
            Assert.IsNotNull(okada.FindModifier<OkadaDomainSlowModifier>(), "Breaking T via G must not grant Strong Dispel");
            Assert.AreEqual(enemyHpBeforeG, enemy.Health, 1e-3f, "Breaking T via G must not trigger emerge finisher");

            SimTest.StepSeconds(sim, g.CastTime + 0.25f);
            Assert.AreEqual(OkadaComboStage.StandoffWait, g.Stage, "G must still capture target cleanly after breaking T");
            Assert.AreEqual(OkadaRStage.None, r.Stage);
            Assert.IsNull(okada.FindModifier<OkadaUltProtectModifier>());
            g.ForceEndCombo(sim, okada);
            sim.Dispel(okada, strong: true, buffs: false, debuffs: true);
            g.CooldownRemaining = 0f;

            // 4) Staying inside until completion emerges behind enemy, Strong Dispels, deals finisher damage + stun.
            r.CooldownRemaining = 0f;
            okada.Position = Vector2.Zero;
            enemy.Position = new Vector2(240f, 0f);
            Simulation.Face(enemy, -Vector2.UnitX, instant: true);
            float enemyHpBeforeFull = enemy.Health;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(rIdx, okada.Position)));
            SimTest.StepSeconds(sim, r.CastTime + 0.05f);
            sim.ApplyModifier<RootModifier>(okada, enemy, 10f, isDirect: true);
            SimTest.StepSeconds(sim, r.DomainDuration + 0.15f);
            Assert.AreEqual(OkadaRStage.None, r.Stage);
            Assert.IsNull(okada.FindModifier<OkadaUltProtectModifier>());
            Assert.IsNull(okada.FindModifier<RootModifier>(), "Completed Domain must Strong Dispel debuffs on emerge");
            Assert.Greater(okada.Position.X, enemy.Position.X, "Completed Domain must emerge behind nearest enemy");
            Assert.Less(enemy.Health, enemyHpBeforeFull - okada.Agility * (r.LastStrikeAgiMult + r.StrikeAgiMult * 3f), "Completed Domain must deal periodic + finisher Pure damage");
            Assert.IsTrue(enemy.IsStunned, "Completed Domain finisher must stun enemies in AoE");
        }

        [Test]
        public void OkadaYellowTalents_GeniusEye_CompressedStep_SheathPoise_SkyOnThatDay_AndSnapshot()
        {
            var sim = new Simulation();
            var okada = SpawnOkada(sim, 0, Vector2.Zero);
            var billy = sim.Spawn(1, new Vector2(450f, 0f), 12000f, 320f, Loadouts.Billy);
            var distantEnemy = SpawnEnemy(sim, 1, new Vector2(1400f, 0f), hp: 8000f);

            Assert.IsTrue(sim.AddTalentCurrency(okada, TalentTier.Yellow, 4));
            Assert.IsTrue(sim.UnlockTalent(okada, OkadaTalents.GeniusEye));
            Assert.IsTrue(sim.UnlockTalent(okada, OkadaTalents.CompressedStep));
            Assert.IsTrue(sim.UnlockTalent(okada, OkadaTalents.SheathPoise));
            Assert.IsTrue(sim.UnlockTalent(okada, OkadaTalents.SkyOnThatDay));

            int qIdx = SimTest.AbilityIndex<OkadaQ>(okada);
            int eIdx = SimTest.AbilityIndex<OkadaE>(okada);
            int dIdx = SimTest.AbilityIndex<OkadaD>(okada);
            int fIdx = SimTest.AbilityIndex<OkadaF>(okada);
            int shimIdx = SimTest.AbilityIndex<OkadaShimatsuken>(okada);
            int rIdx = SimTest.AbilityIndex<OkadaR>(okada);
            var q = OkadaQ.Of(okada);
            var e = OkadaE.Of(okada);
            var d = OkadaD.Of(okada);
            var f = OkadaF.Of(okada);
            var shim = OkadaShimatsuken.Of(okada);
            var r = OkadaR.Of(okada);

            // 1) Yellow 8 (GeniusEye): passive sight-copy sits in a separate reserve behind D-parried skills!
            int billyQIdx = SimTest.AbilityIndex<BillyQ>(billy);
            Assert.IsFalse(shim.HasStolenMove);
            Assert.IsTrue(sim.Apply(billy, Order.Cast(billyQIdx, new Vector2(450f, 400f))));
            Assert.IsTrue(shim.HasStolenMove, "GeniusEye must passively sight-copy nearby enemy cast into empty R");
            Assert.IsTrue(shim.IsActiveStolenObserved, "Sight-copied move must carry ObservedCopy trait");
            Assert.AreEqual(1, shim.StolenLevel, "Passive sight-copy must be LVL 1");
            Assert.AreEqual(OkadaStolenTraits.None, shim.StolenTraits & OkadaStolenTraits.ParryMastered, "Sight-copy must not grant ParryMastered");
            Assert.Greater(shim.ObserveCooldownRemaining, OkadaTalents.GeniusEyeObserveCooldown - 0.5f, "Passive sight-copy must start observe cooldown");
            var observedFormBeforeParry = shim.StolenForm;

            // D-parry while holding an observed skill pushes the observed skill into Reserve and loads the parried skill into active R!
            SimTest.StepSeconds(sim, 0.30f);
            billy.Position = new Vector2(340f, 0f);
            billy.Abilities[billyQIdx].CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)));
            Assert.IsTrue(sim.Apply(billy, Order.Cast(billyQIdx, okada.Position)));
            SimTest.StepSeconds(sim, 0.40f);
            Assert.IsTrue(shim.HasStolenMove);
            Assert.IsTrue(shim.HasObservedReserve, "Parrying while holding a sight-copied move must preserve it in the separate reserve slot");
            Assert.AreEqual(observedFormBeforeParry, shim.ObservedForm);
            Assert.AreEqual((2, 2), shim.SlotCounter(okada), "R slot counter must show 2 when both parried and reserve moves are ready");
            Assert.AreNotEqual(OkadaStolenTraits.None, shim.StolenTraits & OkadaStolenTraits.ManslayerEmpowered, "Parry steal under GeniusEye must always be Manslayer-empowered");
            Assert.AreNotEqual(OkadaStolenTraits.None, shim.StolenTraits & OkadaStolenTraits.ParryMastered, "Parry steal under GeniusEye must grant ParryMastered");

            var snapObs = SimTest.RoundTrip(sim);
            var snapShim = OkadaShimatsuken.Of(snapObs.GetUnit(okada.Id));
            Assert.AreEqual(shim.ObserveCooldownRemaining, snapShim.ObserveCooldownRemaining, 1e-3f);
            Assert.IsTrue(snapShim.HasObservedReserve, "Observed reserve must round-trip across snapshots");
            Assert.AreEqual(observedFormBeforeParry, snapShim.ObservedForm);

            // Casting the D-parried move consumes it and automatically drops the reserved observed move back into active R!
            Assert.IsTrue(sim.Apply(okada, Order.Cast(shimIdx, billy.Position)));
            SimTest.StepSeconds(sim, shim.CastTimeFor(okada) + 0.05f);
            Assert.IsTrue(shim.HasStolenMove, "Reserved observed move must drop into active R right after spending the parried move");
            Assert.IsTrue(shim.IsActiveStolenObserved, "Promoted move must be the reserved LVL-1 observed move");
            Assert.AreEqual(observedFormBeforeParry, shim.StolenForm);
            Assert.IsFalse(shim.HasObservedReserve, "Reserve must clear after promoting into active R");
            // Casting that promoted observed move leaves R empty (no extra recast!)
            SimTest.StepSeconds(sim, shim.StolenCooldown + 0.05f);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(shimIdx, billy.Position)));
            SimTest.StepSeconds(sim, shim.CastTimeFor(okada) + 0.05f);
            Assert.IsFalse(shim.HasStolenMove, "Spending the promoted observed move must leave R empty");

            // 2) Yellow 9 (CompressedStep): Q mid-dash brake recast stays on far side + circle slash + root, and snaps charging F!
            SimTest.StepSeconds(sim, 0.8f);
            OkadaCommon.RemoveModifiers<OkadaManslayerModifier>(okada);
            okada.Position = Vector2.Zero;
            billy.Position = new Vector2(700f, 0f);
            q.CooldownRemaining = 0f;
            f.CooldownRemaining = 0f;

            Assert.IsTrue(sim.Apply(okada, Order.Cast(fIdx, new Vector2(450f, 0f))));
            SimTest.StepSeconds(sim, f.CastTime + 0.03f);
            Assert.AreEqual(OkadaFCloneStage.Charging, f.CloneStage);

            Assert.IsTrue(sim.Apply(okada, Order.Cast(qIdx, new Vector2(450f, 0f))));
            SimTest.StepSeconds(sim, q.CastTime + 0.04f);
            Assert.IsTrue(q.DashActive);
            // Press Q again mid-dash to brake right on far side with circle slash!
            Assert.IsTrue(sim.Apply(okada, Order.Cast(qIdx, billy.Position)), "CompressedStep must allow mid-dash Q brake recast");
            Assert.IsFalse(q.DashActive, "Q brake recast must end Q dash immediately");
            Assert.Greater(okada.Position.X, 450f, "Q brake recast must let Okada stay on the far side instead of returning to origin");
            Assert.AreEqual(OkadaFCloneStage.Dashing, f.CloneStage, "Q passing through/braking on charging F must snap F immediately");
            Assert.IsNotNull(OkadaManslayerModifier.Of(okada), "Snapping F with CompressedStep must grant 2.5 s Manslayer");

            // 3) Yellow 10 (SheathPoise): 50% faster E charge, carry buff on E cancel (round-trips!), projectile slice & Pure E (NO stun)!
            SimTest.StepSeconds(sim, 0.6f);
            OkadaCommon.RemoveModifiers<OkadaManslayerModifier>(okada);
            okada.Position = Vector2.Zero;
            billy.Position = new Vector2(1200f, 0f);
            e.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(eIdx, new Vector2(400f, 0f))));
            SimTest.StepSeconds(sim, e.CastTime + 1.65f);
            Assert.IsTrue(e.StanceActive);
            Assert.GreaterOrEqual(e.ChargeFractionFor(okada), 0.98f, "SheathPoise must charge E 50% faster (~1.6 s to full)");

            // Cancel E by moving -> stores OkadaSheathChargeModifier for 1.5 s!
            Assert.IsTrue(sim.Apply(okada, Order.Move(new Vector2(-100f, 0f))));
            var sheathMod = OkadaSheathChargeModifier.Of(okada);
            Assert.IsNotNull(sheathMod, "Cancelling charged E under SheathPoise must retain sheath charge buff");
            Assert.GreaterOrEqual(sheathMod.ChargeFraction, 0.98f);
            var snapSheath = SimTest.RoundTrip(sim);
            Assert.IsNotNull(OkadaSheathChargeModifier.Of(snapSheath.GetUnit(okada.Id)));

            // Consumed on Q cast -> boosts Q damage & removes buff!
            q.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(qIdx, new Vector2(300f, 0f))));
            SimTest.StepSeconds(sim, q.CastTime + 0.03f);
            Assert.IsNull(OkadaSheathChargeModifier.Of(okada), "Casting Q must consume stored SheathPoise charge");
            Assert.Greater(q.DashDamageMult, 1f + OkadaTalents.SheathPoiseCarryMaxDamageBonus * 0.85f, "Consumed full sheath charge must boost Q damage up to +25%");

            // Full-charge E lunge slices hostile LVL 1 projectile and deals bonus Magical damage with ZERO stun!
            SimTest.StepSeconds(sim, 0.5f);
            e.CooldownRemaining = 0f;
            okada.Position = Vector2.Zero;
            billy.Position = new Vector2(400f, 0f);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(eIdx, billy.Position)));
            SimTest.StepSeconds(sim, e.CastTime + 1.65f);
            Assert.AreEqual(DamageKind.Magical, e.DamageKindFor(okada), "100% charged E under SheathPoise stays Magical with +15% bonus damage");
            billy.Abilities[billyQIdx].CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(billy, Order.Cast(billyQIdx, okada.Position)));
            SimTest.StepSeconds(sim, billy.Abilities[billyQIdx].CastTimeFor(billy) + 0.03f);
            Assert.Greater(sim.Projectiles.Count, 0, "Billy projectile must be in flight before E slices it");
            Assert.IsTrue(sim.Apply(okada, Order.Cast(eIdx, billy.Position)));
            SimTest.StepSeconds(sim, 0.25f);
            Assert.AreEqual(0, sim.Projectiles.Count, "Charged E lunge under SheathPoise must slice hostile projectiles");
            Assert.IsTrue(billy.IsRooted, "Charged E lunge must root target");
            Assert.IsFalse(billy.IsStunned, "Charged E lunge under SheathPoise must NEVER stun");

            // 4) Yellow 11 (SkyOnThatDay): T early recast + Blood Thread, Manslayer damage extension, and passive kill haste + reveal (NO CD reset, NO heal)!
            SimTest.StepSeconds(sim, 0.9f);
            r.CooldownRemaining = 0f;
            okada.Position = Vector2.Zero;
            billy.Position = new Vector2(220f, 0f);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(rIdx, okada.Position)));
            SimTest.StepSeconds(sim, r.CastTime + 0.55f);
            Assert.AreEqual(OkadaRStage.DomainActive, r.Stage);
            Assert.IsTrue(r.CanEarlyEmerge(okada), "SkyOnThatDay must allow T early recast after 0.45 s");
            // Move billy outside domain radius (+180 u past edge) after ≥2 hits -> Blood Thread still reaches him!
            billy.Position = new Vector2(r.EffectiveDomainRadius(okada) + 180f, 0f);
            float billyHpBeforeEarlyT = billy.Health;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(rIdx, billy.Position)), "Recasting T under SkyOnThatDay must trigger early emerge");
            Assert.AreEqual(OkadaRStage.None, r.Stage);
            Assert.Less(billy.Health, billyHpBeforeEarlyT - okada.Agility * r.LastStrikeAgiMult * OkadaTalents.SkyDomainMinFinisherScale * 0.9f, "Blood Thread must let early T emerge hit enemies who stepped slightly outside after ≥2 ticks");

            // Manslayer sustained by hero damage under SkyOnThatDay:
            OkadaCommon.RemoveModifiers<OkadaManslayerModifier>(okada);
            d.GrantManslayer(sim, okada, 2.0f);
            var ms = OkadaManslayerModifier.Of(okada);
            Assert.IsNotNull(ms);
            float remBeforeHit = ms.Remaining;
            sim.ApplyDamage(okada, billy, 150f, isDirect: true);
            Assert.Greater(ms.Remaining, remBeforeHit + 0.4f, "Dealing hero damage under SkyOnThatDay must extend active Manslayer");

            // Passive kill proc: +25% haste + reveal within 2000 u, NO CD reset, NO heal!
            OkadaCommon.RemoveModifiers<OkadaManslayerModifier>(okada);
            okada.Position = Vector2.Zero;
            var victim = SpawnEnemy(sim, 1, new Vector2(580f, 0f), hp: 50f); // Within 350 + 300 = 650 u passive radius!
            var allyKiller = SpawnEnemy(sim, 0, new Vector2(600f, 0f), hp: 5000f);
            okada.Health = okada.MaxHealth * 0.5f;
            float hpBeforeKill = okada.Health;
            d.CooldownRemaining = 9f;
            q.CooldownRemaining = 6f;
            sim.ApplyDamage(allyKiller, victim, 500f); // Allied hero kills victim at 580 u -> triggers nearby passive at +300 radius!
            sim.Step();
            var passiveMs = OkadaManslayerModifier.Of(okada);
            Assert.IsNotNull(passiveMs, "SkyOnThatDay +300 u passive radius must trigger Manslayer at 580 u");
            Assert.Greater(passiveMs.HasteRemaining, 3.0f, "SkyOnThatDay passive proc must grant 4 s haste burst");
            Assert.AreEqual(OkadaTalents.SkyHastePercent, passiveMs.MoveSpeedPercent, 1e-3f);
            Assert.IsNotNull(distantEnemy.FindModifier<OkadaSkyVisionModifier>(), "SkyOnThatDay passive proc must reveal enemies within 2000 u");
            Assert.AreEqual(hpBeforeKill, okada.Health, 1e-3f, "SkyOnThatDay must NOT heal Okada");
            Assert.Greater(d.CooldownRemaining, 8f, "SkyOnThatDay must NOT reset D cooldown");
            Assert.Greater(q.CooldownRemaining, 5f, "SkyOnThatDay must NOT reset Q cooldown");
        }

        [Test]
        public void OkadaRed13_SteelRhythm_InfiniteParryChain_ShrinkingWindow_NoHeal_Mikiri_PostureDeathblow_AndSnapshot()
        {
            var sim = new Simulation();
            var okada = SpawnOkada(sim, 0, Vector2.Zero);
            var metalBat = sim.Spawn(1, new Vector2(360f, 0f), 8000f, 320f, Loadouts.MetalBat);
            var billy = sim.Spawn(1, new Vector2(1800f, 0f), 8000f, 320f, Loadouts.Billy);

            Assert.IsTrue(sim.AddTalentCurrency(okada, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(okada, OkadaTalents.SteelRhythm));

            int dIdx = SimTest.AbilityIndex<OkadaD>(okada);
            int qIdx = SimTest.AbilityIndex<OkadaQ>(okada);
            int wIdx = SimTest.AbilityIndex<OkadaW>(okada);
            int shimIdx = SimTest.AbilityIndex<OkadaShimatsuken>(okada);
            var d = OkadaD.Of(okada);
            var q = OkadaQ.Of(okada);
            var w = OkadaW.Of(okada);
            var shim = OkadaShimatsuken.Of(okada);

            // Damage Okada beforehand to verify ZERO healing from parries or Deathblow!
            okada.Health = okada.MaxHealth * 0.5f;
            float okadaHpStart = okada.Health;

            // 1) Parry Cancel: pressing D mid-Q dash cancels Q dash immediately into parry stance!
            Assert.IsTrue(sim.Apply(okada, Order.Cast(qIdx, new Vector2(600f, 0f))));
            SimTest.StepSeconds(sim, q.CastTime + 0.03f);
            Assert.IsNotNull(okada.Dash);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)), "Red 13 must allow parry-canceling active Q dash into D");
            Assert.IsNull(okada.Dash, "Parry cancel must interrupt Q dash");
            Assert.IsTrue(d.IsParryActive);
            float win0 = d.ParryTotalDuration;
            Assert.AreEqual(d.ParryDuration, win0, 1e-3f, "First parry in streak must use full base window");

            // Let stance whiff cleanly so streak stays 0 and reset CD for Mikiri test
            SimTest.StepSeconds(sim, win0 + 0.05f);
            d.CooldownRemaining = 0f;
            okada.Position = Vector2.Zero;
            metalBat.Position = new Vector2(320f, 0f);

            // 2) Mikiri Counter on MetalBat E dash: resets D CD to 0, roots MetalBat, builds 70 Posture, NO heal!
            int mbEIdx = SimTest.AbilityIndex<MetalBatE>(metalBat);
            Assert.IsTrue(sim.Apply(metalBat, Order.Cast(mbEIdx, new Vector2(-400f, 0f))));
            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)));
            SimTest.StepSeconds(sim, metalBat.Abilities[mbEIdx].CastTimeFor(metalBat) + 0.25f);

            Assert.AreEqual(0f, d.CooldownRemaining, 1e-3f, "Steel Rhythm deflect must immediately reset D CD to 0");
            Assert.AreEqual(1, d.ParryStreak);
            Assert.Less(okada.Health, okadaHpStart, "Regular parry (> 0.10 s) must let 50% chip damage through and NOT heal Okada");
            float okadaHpAfterChip = okada.Health;
            Assert.IsTrue(metalBat.IsRooted, "Mikiri dash deflect must root the enemy");
            var posture = OkadaPostureModifier.Of(metalBat, okada);
            Assert.IsNotNull(posture);
            Assert.AreEqual(OkadaTalents.SteelRhythmPostureMikiri, posture.Posture, 1e-2f);
            Assert.IsFalse(posture.IsBroken);

            // 3) Second consecutive parry: window shrinks, idle parry level stays LVL 2 (LVL 3 is strictly Perfect Parry <= 0.10 s)!
            float win1 = d.EffectiveParryDuration(okada);
            Assert.Less(win1, win0 - 0.05f, "Each consecutive deflect must narrow the parry window");
            Assert.AreEqual(2, d.EffectiveParryLevel(okada), "Idle parry level stays LVL 2; LVL 3 is gated behind the 0.10 s Perfect Parry window");

            // Snapshot round-trip of streak + enemy Posture modifier
            var snap1 = SimTest.RoundTrip(sim);
            Assert.AreEqual(1, OkadaD.Of(snap1.GetUnit(okada.Id)).ParryStreak);
            Assert.AreEqual(OkadaTalents.SteelRhythmPostureMikiri, OkadaPostureModifier.Of(snap1.GetUnit(metalBat.Id)).Posture, 1e-2f);

            // 4) Second parry (melee attack at LVL 3 within 0.10 s Perfect Parry window!) blocks 100% damage and boosts Posture (55 + 56 >= 100) -> instant Deathblow!
            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)));
            Assert.AreEqual(win1, d.ParryTotalDuration, 1e-3f);
            Assert.IsTrue(d.IsInPerfectParryWindow(okada), "Fresh SteelRhythm parry must open the 0.10 s Perfect Parry window");
            Assert.AreEqual(3, d.EffectiveParryLevel(okada), "Perfect Parry window must upgrade D defense to LVL 3");
            int evStartPerfect = sim.Events.Count;
            var mbRes = sim.ResolveDefense(okada, 3, -Vector2.UnitX, metalBat.Position, canParry: true, out _,
                blockedDamage: 120f, attackerAbility: MetalBatF.Of(metalBat), attacker: metalBat);
            Assert.AreEqual(DefenseResult.Blocked, mbRes, "Perfect Parry (<= 0.10 s) must block/deflect LVL 3 melee attacks without piercing");
            Assert.IsTrue(d.LastParryWasPerfect, "Deflecting inside 0.10 s must flag LastParryWasPerfect");
            Assert.AreEqual(okadaHpAfterChip, okada.Health, 1e-3f, "Perfect Parry must block 100% of parried attack damage");
            bool emittedPerfectCue = false;
            for (int i = evStartPerfect; i < sim.Events.Count; i++)
            {
                if (sim.Events[i].Kind == SimEventKind.AbilityCue
                    && sim.Events[i].UnitId == okada.Id
                    && sim.Events[i].SecondaryId == OkadaCues.DParryPerfect)
                    emittedPerfectCue = true;
            }
            Assert.IsTrue(emittedPerfectCue, "Perfect Parry must emit OkadaCues.DParryPerfect for golden PERFECT callout");
            Assert.AreEqual(2, d.ParryStreak);
            Assert.IsTrue(posture.IsBroken, "Mikiri (55) + boosted Perfect Melee Parry (56) must immediately break enemy posture into Deathblow");
            Assert.IsTrue(metalBat.IsStunned, "Posture break must stun target");
            Assert.AreEqual("КАЗНЬ", shim.SlotBadgeText(okada), "Broken target in range must arm R Deathblow");
            Assert.AreEqual(okadaHpAfterChip, okada.Health, 1e-3f, "Posture break must NOT heal Okada");

            // 5) Press R to execute Deathblow: deals Pure damage, consumes mark, resets Q & W CDs, NO heal!
            q.CooldownRemaining = 7f;
            w.CooldownRemaining = 9f;
            float mbHpBeforeDeathblow = metalBat.Health;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(shimIdx, metalBat.Position)));
            SimTest.StepSeconds(sim, shim.CastTimeFor(okada) + 0.05f);

            Assert.Less(metalBat.Health, mbHpBeforeDeathblow - okada.Agility * OkadaTalents.SteelRhythmDeathblowActiveAgiMult * 0.9f, "R Deathblow must deal heavy Pure damage");
            Assert.IsNull(OkadaPostureModifier.Of(metalBat, okada), "Deathblow must consume the Posture mark");
            Assert.AreEqual(0f, q.CooldownRemaining, 1e-3f, "Deathblow must reset Q CD");
            Assert.AreEqual(0f, w.CooldownRemaining, 1e-3f, "Deathblow must reset W CD");
            Assert.AreEqual(okadaHpAfterChip, okada.Health, 1e-3f, "Deathblow must NOT heal Okada");

            // 6) Verify reflected projectile speedup on projectile deflect
            metalBat.Position = new Vector2(1800f, 500f);
            SimTest.StepSeconds(sim, 0.25f);
            okada.Position = Vector2.Zero;
            billy.Position = new Vector2(360f, 0f);
            Simulation.Face(billy, -Vector2.UnitX, instant: true);
            float billyHpBefore = billy.Health;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)));
            int billyQIdx = SimTest.AbilityIndex<BillyQ>(billy);
            Assert.IsTrue(sim.Apply(billy, Order.Cast(billyQIdx, new Vector2(-400f, 0f))));
            SimTest.StepSeconds(sim, 0.45f);
            Assert.Less(billy.Health, billyHpBefore, "Reflected boosted projectile must hit Billy");
            Assert.IsNotNull(OkadaPostureModifier.Of(billy, okada), "Parrying projectile must apply Posture to shooter");

            // 7) Dealing direct damage to an enemy hero also builds Posture (and Deathblow does NOT re-apply Posture!)
            float billyPostureBeforeHit = OkadaPostureModifier.Of(billy, okada).Posture;
            sim.ApplyDamage(okada, billy, 300f, isDirect: true);
            Assert.Greater(OkadaPostureModifier.Of(billy, okada).Posture, billyPostureBeforeHit + 10f,
                "Dealing damage to an enemy hero must also build Sekiro Posture");
        }

        [Test]
        public void OkadaRed13_PerfectParry_DeflectsLvl3OnlyWithin010sWindow_EmitsCue_AndPiercesAfterWindow()
        {
            var sim = new Simulation();
            var okada = SpawnOkada(sim, 0, Vector2.Zero);
            var metalBat = sim.Spawn(1, new Vector2(300f, 0f), 8000f, 320f, Loadouts.MetalBat);
            int dIdx = SimTest.AbilityIndex<OkadaD>(okada);
            var d = OkadaD.Of(okada);
            var shim = OkadaShimatsuken.Of(okada);

            // 1) Without SteelRhythm: Perfect Parry (<= 0.10 s) blocks 100% LVL 2 damage, regular (> 0.10 s) takes 50% chip, and LVL 3 still pierces!
            float baseHp = okada.Health;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)));
            Assert.IsTrue(d.IsInPerfectParryWindow(okada), "Base D opens 0.10 s Perfect Parry window for 100% damage block");
            Assert.AreEqual(2, d.EffectiveParryLevel(okada), "Without SteelRhythm, Perfect Parry stays LVL 2");
            var basePerfectLvl2 = sim.ResolveDefense(okada, 2, -Vector2.UnitX, metalBat.Position, canParry: true, out _,
                blockedDamage: 200f, attackerAbility: MetalBatF.Of(metalBat), attacker: metalBat);
            Assert.AreEqual(DefenseResult.Blocked, basePerfectLvl2);
            Assert.AreEqual(baseHp, okada.Health, 1e-2f, "Base Perfect Parry must block 100% of parried attack damage");

            SimTest.StepSeconds(sim, 0.25f);
            d.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)));
            SimTest.StepSeconds(sim, 0.14f);
            Assert.IsFalse(d.IsInPerfectParryWindow(okada));
            var baseLateLvl2 = sim.ResolveDefense(okada, 2, -Vector2.UnitX, metalBat.Position, canParry: true, out _,
                blockedDamage: 200f, attackerAbility: MetalBatF.Of(metalBat), attacker: metalBat);
            Assert.AreEqual(DefenseResult.Blocked, baseLateLvl2);
            Assert.AreEqual(baseHp - 100f, okada.Health, 1e-2f, "Regular parry (> 0.10 s) must let 50% chip damage through");

            SimTest.StepSeconds(sim, 0.25f);
            d.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)));
            var noTalentRes = sim.ResolveDefense(okada, 3, -Vector2.UnitX, metalBat.Position, canParry: true, out _,
                blockedDamage: 100f, attackerAbility: MetalBatF.Of(metalBat), attacker: metalBat);
            Assert.AreEqual(DefenseResult.Pierced, noTalentRes, "Without SteelRhythm, LVL 3 must pierce D parry immediately");
            d.CooldownRemaining = 0f;

            // 2) Unlock SteelRhythm: Perfect Parry blocks 100% LVL 3 damage AND deals boosted Posture (35 * 1.6 = 56)!
            Assert.IsTrue(sim.AddTalentCurrency(okada, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(okada, OkadaTalents.SteelRhythm));
            float srHpBeforePerfect = okada.Health;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)));
            SimTest.StepSeconds(sim, 0.08f);
            Assert.IsTrue(d.IsInPerfectParryWindow(okada), "At 0.08 s elapsed, Perfect Parry window must still be active");
            Assert.AreEqual(3, d.EffectiveParryLevel(okada));
            int evBefore = sim.Events.Count;
            var perfectRes = sim.ResolveDefense(okada, 3, -Vector2.UnitX, metalBat.Position, canParry: true, out _,
                blockedDamage: 120f, attackerAbility: MetalBatF.Of(metalBat), attacker: metalBat);
            Assert.AreEqual(DefenseResult.Blocked, perfectRes, "SteelRhythm Perfect Parry at 0.08 s must deflect LVL 3 even on first parry");
            Assert.IsTrue(d.LastParryWasPerfect);
            Assert.AreEqual(srHpBeforePerfect, okada.Health, 1e-2f, "SteelRhythm Perfect Parry must block 100% damage");
            var srPosture = OkadaPostureModifier.Of(metalBat, okada);
            Assert.IsNotNull(srPosture);
            float perfectPosture = srPosture.Posture;
            float expectedPerfectBase = OkadaTalents.SteelRhythmPostureMelee * OkadaTalents.SteelRhythmPerfectPostureMult;
            Assert.GreaterOrEqual(perfectPosture, expectedPerfectBase - 1e-2f,
                "Perfect Parry must build boosted Posture (+60%)");
            Assert.AreEqual(3, shim.StolenLevel, "Perfect Parry of LVL 3 must store LVL 3 in R");
            bool gotPerfectCue = false;
            for (int i = evBefore; i < sim.Events.Count; i++)
                if (sim.Events[i].Kind == SimEventKind.AbilityCue && sim.Events[i].SecondaryId == OkadaCues.DParryPerfect)
                    gotPerfectCue = true;
            Assert.IsTrue(gotPerfectCue, "Perfect Parry must emit DParryPerfect cue");

            // Snapshot round-trip preserves LastParryWasPerfect
            var snap = SimTest.RoundTrip(sim);
            Assert.IsTrue(OkadaD.Of(snap.GetUnit(okada.Id)).LastParryWasPerfect);

            // 3) After 0.10 s window (at 0.14 s elapsed), LVL 2 still parries (NOT Perfect), lets 50% chip through, and gives regular Posture!
            SimTest.StepSeconds(sim, 0.20f);
            metalBat.modifiers.RemoveAll(m => m is OkadaPostureModifier);
            float srHpBeforeLate = okada.Health;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)));
            SimTest.StepSeconds(sim, 0.14f);
            Assert.IsFalse(d.IsInPerfectParryWindow(okada), "After 0.10 s, Perfect Parry window must expire");
            Assert.AreEqual(2, d.EffectiveParryLevel(okada), "After 0.10 s, defense level must drop back to LVL 2");
            int evLate = sim.Events.Count;
            var lateLvl2Res = sim.ResolveDefense(okada, 2, -Vector2.UnitX, metalBat.Position, canParry: true, out _,
                blockedDamage: 100f, attackerAbility: MetalBatF.Of(metalBat), attacker: metalBat);
            Assert.AreEqual(DefenseResult.Blocked, lateLvl2Res, "After 0.10 s, LVL 2 attacks must still be parried");
            Assert.IsFalse(d.LastParryWasPerfect, "Late parry (> 0.10 s) must not count as Perfect Parry");
            Assert.AreEqual(srHpBeforeLate - 50f, okada.Health, 1e-2f, "Late SteelRhythm parry must let 50% chip damage through");
            float latePosture = OkadaPostureModifier.Of(metalBat, okada).Posture;
            Assert.AreEqual(expectedPerfectBase - OkadaTalents.SteelRhythmPostureMelee, perfectPosture - latePosture, 0.1f,
                "Perfect Parry must grant +60% more Posture than a regular parry");
            bool gotLatePerfectCue = false;
            for (int i = evLate; i < sim.Events.Count; i++)
                if (sim.Events[i].Kind == SimEventKind.AbilityCue && sim.Events[i].SecondaryId == OkadaCues.DParryPerfect)
                    gotLatePerfectCue = true;
            Assert.IsFalse(gotLatePerfectCue, "Late parry (> 0.10 s) must not emit DParryPerfect cue");

            // 4) ...and a LVL 3 attack after 0.10 s PIERCES the stance!
            SimTest.StepSeconds(sim, 0.20f);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)));
            SimTest.StepSeconds(sim, 0.14f);
            var lateLvl3Res = sim.ResolveDefense(okada, 3, -Vector2.UnitX, metalBat.Position, canParry: true, out _,
                blockedDamage: 120f, attackerAbility: MetalBatF.Of(metalBat), attacker: metalBat);
            Assert.AreEqual(DefenseResult.Pierced, lateLvl3Res, "After 0.10 s window, LVL 3 must pierce Okada D even with SteelRhythm");
        }

        [Test]
        public void OkadaRed12_PhantomIaido_ThreeClones_TwoCharges_AltWSwapToCursor_SyncEAndT_DiminishingReturns_AndSnapshot()
        {
            var sim = new Simulation();
            var okada = SpawnOkada(sim, 0, Vector2.Zero);
            var enemy = SpawnEnemy(sim, 1, new Vector2(1500f, 0f), hp: 20000f);

            Assert.IsTrue(sim.AddTalentCurrency(okada, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(okada, OkadaTalents.PhantomIaido));

            int qIdx = SimTest.AbilityIndex<OkadaQ>(okada);
            int wIdx = SimTest.AbilityIndex<OkadaW>(okada);
            int eIdx = SimTest.AbilityIndex<OkadaE>(okada);
            int rIdx = SimTest.AbilityIndex<OkadaR>(okada);
            var w = OkadaW.Of(okada);
            var q = OkadaQ.Of(okada);
            var e = OkadaE.Of(okada);
            var r = OkadaR.Of(okada);

            Assert.AreEqual(2, w.Charges, "Unlocking PhantomIaido must grant 2 W charges");

            // 1) Plant 3 simultaneous clones via W #1, W #2, and Q (origin clone)!
            Assert.IsTrue(sim.Apply(okada, Order.Cast(wIdx, new Vector2(200f, 0f))));
            SimTest.StepSeconds(sim, w.CastTime + 0.45f);
            Assert.AreEqual(1, w.DecoyCount);
            Assert.AreEqual(1, w.Charges);
            Vector2 clone0Pos = w.GetDecoy(0).Position;

            okada.Position = new Vector2(400f, 200f);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(wIdx, new Vector2(600f, 200f))));
            SimTest.StepSeconds(sim, w.CastTime + 0.45f);
            Assert.AreEqual(2, w.DecoyCount);
            Assert.AreEqual(0, w.Charges);
            Vector2 clone1Pos = w.GetDecoy(1).Position;

            okada.Position = new Vector2(-300f, 250f);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(qIdx, new Vector2(100f, 250f))));
            SimTest.StepSeconds(sim, q.CastTime + 0.55f);
            Assert.AreEqual(3, w.DecoyCount, "Q under PhantomIaido must plant a 3rd iaido decoy at start origin");

            // Snapshot round-trip of 3 persistent decoys + charges!
            var snap = SimTest.RoundTrip(sim);
            var snapW = OkadaW.Of(snap.GetUnit(okada.Id));
            Assert.AreEqual(3, snapW.DecoyCount);
            Assert.AreEqual(0, snapW.Charges);

            // 2a) Smart W swap WITHOUT Alt: when at 0 W charges, normal Order.Cast(wIdx, cursorPos) swaps to nearest clone!
            Vector2 okadaBeforeSwap = okada.Position;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(wIdx, clone1Pos + new Vector2(60f, 0f))));
            Assert.Less(Vector2.Distance(okada.Position, clone1Pos), 25f, "0-charge W must blink Okada to the clone nearest cursor without Alt");
            Assert.AreEqual(3, w.DecoyCount, "W swap must preserve clone count by leaving a clone at Okada's previous position");
            Assert.Less(Vector2.Distance(w.GetDecoy(1).Position, okadaBeforeSwap), 25f, "Swapped clone must stand at Okada's old position");
            Assert.Greater(w.SwapCooldownRemaining, OkadaTalents.PhantomIaidoSwapCooldown - 0.5f, "W swap must go on PhantomIaido swap cooldown");
            Assert.AreEqual(0, w.Charges, "W swap must not touch W charge pool");

            // 2b) Smart W cursor-hover swap WITH charges available: hovering directly on clone0 swaps WITHOUT spending a charge!
            SimTest.StepSeconds(sim, OkadaTalents.PhantomIaidoSwapCooldown + 0.1f);
            w.RefillCharges(okada);
            Assert.AreEqual(2, w.Charges);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(wIdx, clone0Pos + new Vector2(20f, 0f))));
            Assert.Less(Vector2.Distance(okada.Position, clone0Pos), 25f, "Pressing W on a hovered clone must swap to it even with W charges available");
            Assert.AreEqual(2, w.Charges, "Hover-swap W must NOT spend a W charge");

            // 3) E entry sidesteps Okada and plants a clone at origin; E lunge triggers ALL clones to lunge synchronously!
            okada.Position = new Vector2(0f, 0f);
            enemy.Position = new Vector2(360f, 0f);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(eIdx, enemy.Position)));
            SimTest.StepSeconds(sim, e.CastTime + 0.05f);
            Assert.IsTrue(e.StanceActive);
            Assert.Greater(Vector2.Distance(okada.Position, Vector2.Zero), 100f, "E entry under PhantomIaido must sidestep Okada away from planted decoy");

            float enemyHpBeforeSync = enemy.Health;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(eIdx, enemy.Position)));
            SimTest.StepSeconds(sim, 0.30f);
            Assert.AreEqual(0, w.DecoyCount, "E lunge must consume active decoys into synchronized lunges");
            Assert.Less(enemy.Health, enemyHpBeforeSync - okada.Agility * (e.AgiMultiplier + w.CloneAgiMultiplier) * 0.65f, "Synchronized E + clone lunges must damage enemy");

            // 4) T Domain of Silence pauses decoy expiry inside domain, lunges decoys on emerge, and leaves a fresh decoy!
            okada.Position = Vector2.Zero;
            enemy.Position = new Vector2(340f, 0f); // Inside 380 u T domain, outside 280 u decoy proximity trigger!
            w.RefillCharges(okada);
            w.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(wIdx, new Vector2(100f, 0f))));
            SimTest.StepSeconds(sim, w.CastTime + 0.30f);
            Assert.AreEqual(1, w.DecoyCount);
            float remBeforeT = w.GetDecoy(0).Remaining;

            okada.Position = Vector2.Zero;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(rIdx, okada.Position)));
            SimTest.StepSeconds(sim, r.CastTime + 0.03f);
            Assert.AreEqual(OkadaRStage.DomainActive, r.Stage);
            float remAtDomainStart = w.GetDecoy(0).Remaining;
            SimTest.StepSeconds(sim, 0.60f);
            Assert.AreEqual(remAtDomainStart, w.GetDecoy(0).Remaining, 1e-3f, "Decoy inside active T domain must pause expiry");

            SimTest.StepSeconds(sim, r.DomainDuration - 0.60f + 0.06f);
            Assert.AreEqual(OkadaRStage.None, r.Stage);
            Assert.AreEqual(1, w.DecoyCount, "Completing T under PhantomIaido must leave a fresh decoy at emerge position");
            float hpBeforeFreshTrap = enemy.Health;
            SimTest.StepSeconds(sim, w.CloneArmDelay + 0.08f);
            Assert.Less(enemy.Health, hpBeforeFreshTrap, "Fresh emerge decoy behind stunned enemy must arm and spring its trap");
        }

        [Test]
        public void InterruptSafety_RegularSkillsRespectComboProtectionAndHigherDefense()
        {
            var sim = new Simulation();
            var okada = SpawnOkada(sim, 0, Vector2.Zero);
            var allyDummy = SpawnEnemy(sim, 0, new Vector2(650f, 0f), hp: 20000f);
            var enemy = sim.Spawn(1, new Vector2(480f, 0f), 5000f, 320f, Loadouts.LeiHeng);

            int wIdx = SimTest.AbilityIndex<OkadaW>(okada);
            int fIdx = SimTest.AbilityIndex<OkadaF>(okada);

            // Put enemy into an active combo-protected state: F pincers must NOT stun/pull them.
            int lhG = SimTest.AbilityIndex<LeiHengCombo>(enemy);
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(lhG, allyDummy.Position)));
            for (int i = 0; i < TestTime.Ticks(1.5f) && !enemy.IsComboProtected; i++)
                sim.Step();
            Assert.IsTrue(enemy.IsComboProtected, "Lei Heng combo should enter combo-protected state on hit");

            Assert.IsTrue(sim.Apply(okada, Order.Cast(fIdx, enemy.Position)));
            SimTest.StepSeconds(sim, OkadaF.Of(okada).CastTime + OkadaF.Of(okada).ClonesDelay + OkadaF.Of(okada).ClonesDashTime + 0.05f);
            Assert.IsFalse(enemy.IsStunned, "Regular F pincers must never stun a combo-protected hero");

            // Higher-LVL shield blocks W crescent slash cleanly.
            var enemy2 = SpawnEnemy(sim, 1, new Vector2(220f, 200f), hp: 5000f);
            okada.Position = new Vector2(0f, 200f);
            var shield = sim.ApplyModifier<DefenseModifier>(enemy2, enemy2, 2f);
            shield.Level = 2;
            shield.Angle = 360f;
            float hpBefore = enemy2.Health;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(wIdx, enemy2.Position)));
            SimTest.StepSeconds(sim, 0.35f);
            Assert.AreEqual(hpBefore, enemy2.Health, 1e-3f, "Higher-LVL shield must block W crescent slash cleanly");
        }

        [Test]
        public void FacingAndTeleportSnap_KeepFacingGoalSyncedAcrossAllSkills()
        {
            var sim = new Simulation();
            var okada = SpawnOkada(sim, 0, Vector2.Zero);
            var enemy = SpawnEnemy(sim, 1, new Vector2(300f, 0f), hp: 30000f);

            int qIdx = SimTest.AbilityIndex<OkadaQ>(okada);
            int wIdx = SimTest.AbilityIndex<OkadaW>(okada);
            int rIdx = SimTest.AbilityIndex<OkadaR>(okada);
            int gIdx = SimTest.AbilityIndex<OkadaCombo>(okada);

            // Q blinks behind target point (+X) and must face back (-X) with FacingGoal synced.
            long prevTp = okada.LastTeleportTick;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(qIdx, enemy.Position)));
            SimTest.StepSeconds(sim, OkadaQ.Of(okada).CastTime + 0.03f);
            Assert.Greater(okada.LastTeleportTick, prevTp, "Okada Q blink must stamp LastTeleportTick");
            Assert.Less(okada.Facing.X, -0.9f, "Okada Q must face back toward origin after blinking behind point");
            Assert.AreEqual(okada.Facing.X, okada.FacingGoal.X, 1e-3f, "Okada Q must sync FacingGoal so Turn never spins him away");
            Assert.AreEqual(okada.Facing.Y, okada.FacingGoal.Y, 1e-3f);
            SimTest.StepSeconds(sim, 0.50f);

            // W swap blink snaps position to decoy and syncs FacingGoal toward cursor.
            okada.Position = Vector2.Zero;
            Simulation.Face(okada, Vector2.UnitX, instant: true);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(wIdx, new Vector2(0f, 300f))));
            SimTest.StepSeconds(sim, OkadaW.Of(okada).CastTime + 0.30f);
            prevTp = okada.LastTeleportTick;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(wIdx, new Vector2(0f, 500f))));
            SimTest.StepSeconds(sim, 0.05f);
            Assert.Greater(okada.LastTeleportTick, prevTp, "W decoy swap must stamp LastTeleportTick");
            Assert.Greater(okada.Facing.Y, 0.9f, "W decoy swap must face cursor direction");
            Assert.AreEqual(okada.Facing.X, okada.FacingGoal.X, 1e-3f);
            Assert.AreEqual(okada.Facing.Y, okada.FacingGoal.Y, 1e-3f);

            // T Domain of Silence emerge stamps LastTeleportTick and faces enemy with FacingGoal synced.
            okada.Position = Vector2.Zero;
            enemy.Position = new Vector2(240f, 0f);
            Simulation.Face(enemy, -Vector2.UnitX, instant: true);
            prevTp = okada.LastTeleportTick;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(rIdx, okada.Position)));
            SimTest.StepSeconds(sim, OkadaR.Of(okada).CastTime + OkadaR.Of(okada).DomainDuration + 0.15f);
            Assert.Greater(okada.LastTeleportTick, prevTp, "Okada T domain emerge must stamp LastTeleportTick");
            Vector2 expectedR = Vector2.Normalize(enemy.Position - okada.Position);
            Assert.Greater(Vector2.Dot(okada.Facing, expectedR), 0.95f, "Okada T emerge must face target");
            Assert.Greater(Vector2.Dot(okada.FacingGoal, expectedR), 0.95f, "Okada T emerge must sync FacingGoal");

            // G dash capture + standoff + execution teleports must snap position and sync FacingGoal toward target.
            okada.Position = Vector2.Zero;
            enemy.Position = new Vector2(360f, 0f);
            Simulation.Face(okada, Vector2.UnitY, instant: true);
            Simulation.Face(enemy, Vector2.UnitX, instant: true);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(gIdx, enemy.Position)));
            SimTest.StepSeconds(sim, OkadaCombo.Of(okada).CastTime + 0.25f);
            Assert.AreEqual(OkadaComboStage.StandoffWait, OkadaCombo.Of(okada).Stage);
            SimTest.StepSeconds(sim, OkadaCombo.Of(okada).InputGrace + 0.05f);
            prevTp = okada.LastTeleportTick;
            Assert.IsTrue(sim.Apply(enemy, Order.QteInput(QteKey.Space)));
            Assert.AreEqual(OkadaComboStage.Executing, OkadaCombo.Of(okada).Stage);
            SimTest.StepSeconds(sim, 0.50f);
            Assert.Greater(okada.LastTeleportTick, prevTp, "Okada G teleports must stamp LastTeleportTick");
            Vector2 expectedG = Vector2.Normalize(enemy.Position - okada.Position);
            Assert.Greater(Vector2.Dot(okada.Facing, expectedG), 0.95f, "Okada G must face victim");
            Assert.Greater(Vector2.Dot(okada.FacingGoal, expectedG), 0.95f, "Okada G must sync FacingGoal");
        }

        [Test]
        public void OkadaD_ParryStealsIntoShimatsukenR_AccurateClassificationAcrossAllHeroes()
        {
            var sim = new Simulation();
            var okada = SpawnOkada(sim, 0, Vector2.Zero);
            var billy = sim.Spawn(1, new Vector2(420f, 0f), 5000f, 320f, Loadouts.Billy);
            var enemyOkada = SpawnOkada(sim, 1, new Vector2(360f, 180f));
            var metalBat = sim.Spawn(1, new Vector2(900f, 1200f), 5000f, 320f, Loadouts.MetalBat);
            var rohan = sim.Spawn(1, new Vector2(1100f, 1200f), 5000f, 320f, Loadouts.Rohan);
            var kira = sim.Spawn(1, new Vector2(1300f, 1200f), 5000f, 320f, Loadouts.Kira);
            var li = sim.Spawn(1, new Vector2(1500f, 1200f), 5000f, 320f, Loadouts.LiShuwen);

            int dIdx = SimTest.AbilityIndex<OkadaD>(okada);
            int shimIdx = SimTest.AbilityIndex<OkadaShimatsuken>(okada);
            var shim = OkadaShimatsuken.Of(okada);
            var d = OkadaD.Of(okada);

            Assert.IsNotNull(shim, "Okada must have OkadaShimatsuken wired on R");
            Assert.AreEqual(shimIdx, Loadouts.Slots(Loadouts.Okada)[5], "R slot (index 5) must point to OkadaShimatsuken");
            Assert.AreEqual(SimTest.AbilityIndex<OkadaR>(okada), Loadouts.Slots(Loadouts.Okada)[6], "T slot (index 6) must hold OkadaR");

            // 0) Empty R cannot be cast until an enemy skill is stolen; whiffed D holds 10 s CD.
            Assert.IsFalse(sim.Apply(okada, Order.Cast(shimIdx, billy.Position)));
            Assert.IsTrue(sim.Apply(okada, Order.Move(new Vector2(400f, 0f))));
            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)));
            Assert.IsNull(okada.MoveTarget, "Entering D parry stance must stop movement immediately");
            Assert.IsFalse(sim.Apply(okada, Order.Move(new Vector2(400f, 0f))));
            SimTest.StepSeconds(sim, d.ParryDuration + 0.05f);
            Assert.Greater(d.CooldownRemaining, d.Cooldown - 1.0f, "Whiffed parry must keep full cooldown");
            d.CooldownRemaining = 0f;

            // 1) Billy Q projectile -> WindBlade ("ВОЛН"), D CD = 3 s, R CD reset.
            shim.CooldownRemaining = 1f;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)));
            int billyQIdx = SimTest.AbilityIndex<BillyQ>(billy);
            Assert.IsTrue(sim.Apply(billy, Order.Cast(billyQIdx, okada.Position)));
            SimTest.StepSeconds(sim, 0.45f);
            Assert.IsTrue(shim.HasStolenMove);
            Assert.AreEqual(OkadaShimatsukenForm.WindBlade, shim.StolenForm);
            Assert.AreEqual("ВОЛН", shim.SlotBadgeText(okada));
            Assert.AreEqual(0f, shim.CooldownRemaining, 1e-3f);
            Assert.LessOrEqual(d.CooldownRemaining, d.ParrySuccessCooldown + 0.01f);

            // Cast stolen WindBlade -> hits enemy and sets 1 s CD.
            float billyHp = billy.Health;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(shimIdx, billy.Position)));
            SimTest.StepSeconds(sim, 0.55f);
            Assert.IsFalse(shim.HasStolenMove);
            Assert.Less(billy.Health, billyHp);

            // 2) MetalBat F Savage Tornado -> MUST steal FlurryCounter ("ВИХР"), NOT CrossCleaver!
            d.CooldownRemaining = 0f;
            okada.Position = Vector2.Zero;
            metalBat.Position = new Vector2(180f, 0f);
            int mbFIdx = SimTest.AbilityIndex<MetalBatF>(metalBat);
            Assert.IsTrue(sim.Apply(metalBat, Order.Cast(mbFIdx, okada.Position)));
            SimTest.StepSeconds(sim, MetalBatF.Of(metalBat).CastTime + 0.05f);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)));
            SimTest.StepSeconds(sim, 0.35f);
            Assert.IsTrue(shim.HasStolenMove, "Parrying MetalBat F Tornado must steal");
            Assert.AreEqual(OkadaShimatsukenForm.FlurryCounter, shim.StolenForm, "MetalBat F Tornado MUST classify as FlurryCounter (ВИХР), not CrossCleaver!");
            Assert.AreEqual("ВИХР", shim.SlotBadgeText(okada));
            MetalBatF.Of(metalBat).CancelActive(sim, metalBat);
            metalBat.Position = new Vector2(1800f, 0f);

            // 3) Rohan R Heaven's Door -> MUST steal DelayedCut ("ЗАР"), NOT FlurryCounter!
            d.CooldownRemaining = 0f;
            shim.CancelActive(sim, okada);
            okada.Position = Vector2.Zero;
            rohan.Position = new Vector2(220f, 0f);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)));
            var rohanR = rohan.FindAbility<RohanR>();
            sim.ResolveDefense(okada, 2, Vector2.UnitX, rohan.Position, canParry: true, out _,
                blockedDamage: 100f, attackerAbility: rohanR, attacker: rohan);
            Assert.IsTrue(shim.HasStolenMove, "Parrying Rohan R must steal");
            Assert.AreEqual(OkadaShimatsukenForm.DelayedCut, shim.StolenForm, "Rohan R MUST classify as DelayedCut (ЗАР), not FlurryCounter!");
            Assert.AreEqual("ЗАР", shim.SlotBadgeText(okada));

            // Execute stolen DelayedCut + recast detonation
            enemyOkada.Position = new Vector2(260f, 0f);
            float enemyHpBefore = enemyOkada.Health;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(shimIdx, enemyOkada.Position)));
            SimTest.StepSeconds(sim, 0.25f);
            Assert.IsTrue(shim.CanDetonateDelayedCut);
            Assert.AreEqual("ВЗР!", shim.SlotBadgeText(okada));
            float hpAfterMark = enemyOkada.Health;
            Assert.Less(hpAfterMark, enemyHpBefore);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(shimIdx, enemyOkada.Position)));
            SimTest.StepSeconds(sim, 0.15f);
            Assert.Less(enemyOkada.Health, hpAfterMark);
            Assert.IsTrue(enemyOkada.IsStunned);

            // 4) LVL-3 attack pierces LVL-2 parry and must NOT steal.
            SimTest.StepSeconds(sim, 0.8f);
            d.CooldownRemaining = 0f;
            okada.Position = Vector2.Zero;
            enemyOkada.Position = new Vector2(200f, 0f);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)));
            var defRes = sim.ResolveDefense(okada, 3, Vector2.UnitX, enemyOkada.Position, canParry: true, out _,
                blockedDamage: 100f, attackerAbility: OkadaCombo.Of(enemyOkada), attacker: enemyOkada);
            Assert.AreEqual(DefenseResult.Pierced, defRes);
            Assert.IsFalse(shim.HasStolenMove);

            // 5) Kira Q Stand dash -> DelayedCut resolving Kira + KiraQ!
            SimTest.StepSeconds(sim, 0.35f);
            d.CooldownRemaining = 0f;
            okada.Position = Vector2.Zero;
            kira.Position = new Vector2(260f, 0f);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)));
            int kiraQIdx = SimTest.AbilityIndex<KiraQ>(kira);
            Assert.IsTrue(sim.Apply(kira, Order.Cast(kiraQIdx, okada.Position)));
            SimTest.StepSeconds(sim, 0.45f);
            Assert.AreEqual(OkadaShimatsukenForm.DelayedCut, shim.StolenForm);
            Assert.IsTrue(shim.TryResolveStolenSource(sim, out var kiraOwner, out var kiraAb));
            Assert.AreEqual(kira.Id, kiraOwner.Id);
            Assert.IsInstanceOf<KiraQ>(kiraAb);

            // 6) Li Shuwen R (LVL-0 unit-targeted) -> ShadowAmbush ("ТЕНЬ") + blink-behind execution!
            SimTest.StepSeconds(sim, 0.35f);
            d.CooldownRemaining = 0f;
            shim.CancelActive(sim, okada);
            kira.Position = new Vector2(1800f, 0f);
            li.Position = new Vector2(110f, 0f);
            okada.Position = Vector2.Zero;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)));
            int liRIdx = SimTest.AbilityIndex<LiShuwenR>(li);
            Assert.IsTrue(sim.Apply(li, Order.CastOn(liRIdx, okada.Id, okada.Position)));
            SimTest.StepSeconds(sim, li.Abilities[liRIdx].CastTimeFor(li) + 0.08f);
            Assert.AreEqual(OkadaShimatsukenForm.ShadowAmbush, shim.StolenForm);
            Assert.AreEqual("ТЕНЬ", shim.SlotBadgeText(okada));

            float liHpBefore = li.Health;
            li.Position = new Vector2(450f, 0f);
            Simulation.Face(li, -Vector2.UnitX, instant: true);
            Assert.IsTrue(sim.Apply(okada, Order.CastOn(shimIdx, li.Id, li.Position)));
            SimTest.StepSeconds(sim, shim.CastTimeFor(okada) + 0.05f);
            Assert.Greater(okada.Position.X, li.Position.X);
            Assert.Less(li.Health, liHpBefore);
            Assert.IsTrue(li.IsStunned);

            // 7) Okada F Pincers -> CrossCleaver ("ПРЫЖ") + parabolic UnitHeight leap execution!
            SimTest.StepSeconds(sim, 1.1f);
            d.CooldownRemaining = 0f;
            shim.CancelActive(sim, okada);
            okada.Position = Vector2.Zero;
            enemyOkada.Position = new Vector2(220f, 0f);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)));
            sim.ResolveDefense(okada, 2, Vector2.UnitX, enemyOkada.Position, canParry: true, out _,
                blockedDamage: 100f, attackerAbility: OkadaF.Of(enemyOkada), attacker: enemyOkada);
            Assert.AreEqual(OkadaShimatsukenForm.CrossCleaver, shim.StolenForm);
            Assert.AreEqual("ПРЫЖ", shim.SlotBadgeText(okada));

            li.Position = new Vector2(560f, 0f);
            float liHpBeforeLeap = li.Health;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(shimIdx, li.Position)));
            SimTest.StepSeconds(sim, 0.25f);
            Assert.Greater(sim.UnitHeight(okada), 100f);
            SimTest.StepSeconds(sim, 0.45f);
            Assert.Less(li.Health, liHpBeforeLeap);
        }

        [Test]
        public void OkadaD_ParryInterruptsDashes_ReflectsProjectiles_AndSafelyStaggersCloseMeleeChannels()
        {
            var sim = new Simulation();
            var okada = SpawnOkada(sim, 0, Vector2.Zero);
            var metalBat = sim.Spawn(1, new Vector2(360f, 0f), 5000f, 320f, Loadouts.MetalBat);
            var ikki = sim.Spawn(1, new Vector2(1800f, 0f), 5000f, 320f, Loadouts.Ikki);
            var billy = sim.Spawn(1, new Vector2(1800f, 400f), 5000f, 320f, Loadouts.Billy);

            int dIdx = SimTest.AbilityIndex<OkadaD>(okada);
            var d = OkadaD.Of(okada);

            // 1) Parrying an enemy dash (MetalBat E) MUST stop/interrupt it at contact (DashEnd.Blocked),
            //    not deflect it sideways with ParryDash so it keeps flying.
            int mbEIdx = SimTest.AbilityIndex<MetalBatE>(metalBat);
            Assert.IsTrue(sim.Apply(metalBat, Order.Cast(mbEIdx, new Vector2(-400f, 0f))));
            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)));
            SimTest.StepSeconds(sim, metalBat.Abilities[mbEIdx].CastTimeFor(metalBat) + 0.30f);
            Assert.IsNull(metalBat.Dash, "Parried enemy dash must terminate on contact");
            Assert.AreEqual(DashEnd.Blocked, metalBat.LastDashEnd, "Okada D must stop dashes with DashEnd.Blocked instead of deflecting them onward");
            Assert.Greater(metalBat.Position.X, -10f, "Stopped dash must not fly past Okada");

            // 2) Parrying Ikki W dash stops it with DashEnd.Blocked so Ikki's end-of-dash cone strike does NOT execute.
            metalBat.Position = new Vector2(1800f, -400f);
            SimTest.StepSeconds(sim, 0.5f);
            d.CooldownRemaining = 0f;
            okada.Position = Vector2.Zero;
            ikki.Position = new Vector2(280f, 0f);
            Simulation.Face(ikki, -Vector2.UnitX, instant: true);
            int ikkiWIdx = SimTest.AbilityIndex<IkkiW>(ikki);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(ikkiWIdx, new Vector2(-200f, 0f))));
            SimTest.StepSeconds(sim, IkkiW.StanceTime - 0.05f);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)));
            SimTest.StepSeconds(sim, 0.25f);
            Assert.IsNull(ikki.Dash, "Parried Ikki W dash must stop on contact");
            Assert.AreEqual(DashEnd.Blocked, ikki.LastDashEnd);
            Assert.IsNull(ikki.FindModifier<DefenseModifier>(), "Interrupted Ikki W must not execute its end-of-dash strike/shield");

            // 3) Parrying a projectile (Billy Q fired through Okada) reflects it straight back toward the shooter (Parried).
            ikki.Position = new Vector2(1800f, 0f);
            SimTest.StepSeconds(sim, 0.5f);
            d.CooldownRemaining = 0f;
            okada.Position = Vector2.Zero;
            billy.Position = new Vector2(360f, 0f);
            Simulation.Face(billy, -Vector2.UnitX, instant: true);
            float billyHpBefore = billy.Health;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)));
            int billyQIdx = SimTest.AbilityIndex<BillyQ>(billy);
            Assert.IsTrue(sim.Apply(billy, Order.Cast(billyQIdx, new Vector2(-500f, 0f))));
            SimTest.StepSeconds(sim, 0.55f);
            Assert.Less(billy.Health, billyHpBefore, "ParryKind.ReflectProjectiles must reflect linear projectiles back at the shooter");

            // 4) Parrying close-range melee channel (MetalBat F Savage Tornado) safely staggers and interrupts the spin
            //    so Tick 2 never hits Okada.
            billy.Position = new Vector2(1800f, 400f);
            SimTest.StepSeconds(sim, 0.5f);
            d.CooldownRemaining = 0f;
            okada.Position = Vector2.Zero;
            metalBat.Position = new Vector2(180f, 0f);
            float okadaHpBeforeSpin = okada.Health;
            int mbFIdx = SimTest.AbilityIndex<MetalBatF>(metalBat);
            Assert.IsTrue(sim.Apply(metalBat, Order.Cast(mbFIdx, okada.Position)));
            SimTest.StepSeconds(sim, MetalBatF.Of(metalBat).CastTime + 0.05f);
            Assert.IsTrue(MetalBatF.Of(metalBat).IsSpinning);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)));
            SimTest.StepSeconds(sim, 0.25f);
            Assert.IsFalse(MetalBatF.Of(metalBat).IsSpinning, "Parrying close-range MetalBat F Tornado must interrupt its spin");
            float okadaHpAfterParry = okada.Health;
            SimTest.StepSeconds(sim, 0.45f);
            Assert.AreEqual(okadaHpAfterParry, okada.Health, 1e-3f, "Interrupted Tornado must not hit Okada on subsequent ticks");

            // 5) Interrupt-safety: equal/higher-LVL non-bypassed defense on melee attacker blocks parry stagger cleanly.
            SimTest.StepSeconds(sim, 0.5f);
            d.CooldownRemaining = 0f;
            okada.Position = Vector2.Zero;
            metalBat.Position = new Vector2(180f, 0f);
            sim.ApplyDefense(metalBat, metalBat, level: 2, duration: 2f, angle: 360f, ParryKind.None);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)));
            sim.ResolveDefense(okada, 2, -Vector2.UnitX, metalBat.Position, canParry: true, out _,
                blockedDamage: 100f, attackerAbility: MetalBatF.Of(metalBat), attacker: metalBat);
            Assert.IsFalse(metalBat.IsStunned, "Parry stagger must respect equal/higher-LVL non-bypassed defenses");
        }

        [Test]
        public void OkadaBaseEFullChargeAutoLunge_BaseD10sPassive_AndAllEightWhiteTalents_WithSnapshot()
        {
            var sim = new Simulation();
            var okada = SpawnOkada(sim, 0, Vector2.Zero);
            var enemy = SpawnEnemy(sim, 1, new Vector2(450f, 0f), hp: 20000f);
            var billy = sim.Spawn(1, new Vector2(1800f, 0f), 20000f, 320f, Loadouts.Billy);

            int qIdx = SimTest.AbilityIndex<OkadaQ>(okada);
            int wIdx = SimTest.AbilityIndex<OkadaW>(okada);
            int eIdx = SimTest.AbilityIndex<OkadaE>(okada);
            int dIdx = SimTest.AbilityIndex<OkadaD>(okada);
            int fIdx = SimTest.AbilityIndex<OkadaF>(okada);
            int rIdx = SimTest.AbilityIndex<OkadaR>(okada);
            int shimIdx = SimTest.AbilityIndex<OkadaShimatsuken>(okada);
            var q = OkadaQ.Of(okada);
            var w = OkadaW.Of(okada);
            var e = OkadaE.Of(okada);
            var d = OkadaD.Of(okada);
            var f = OkadaF.Of(okada);
            var r = OkadaR.Of(okada);
            var shim = OkadaShimatsuken.Of(okada);

            // Base 1) E full-charge auto-lunge without talent when unstunned (enemy at 450 u > 280 u trigger ring, within 620 u lunge).
            float hpBeforeAutoE = enemy.Health;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(eIdx, enemy.Position)));
            SimTest.StepSeconds(sim, e.CastTime + e.StanceDuration + 0.30f);
            Assert.IsFalse(e.StanceActive);
            Assert.Less(enemy.Health, hpBeforeAutoE - okada.Agility * e.AgiMultiplier * 0.9f, "Unstunned E at full charge must automatically lunge forward");
            Assert.Greater(okada.Position.X, 400f, "Auto-lunge E must dash forward along stance facing");

            // Base 1b) Stunned E must cancel cleanly without auto-lunging.
            SimTest.StepSeconds(sim, 0.9f);
            e.CooldownRemaining = 0f;
            okada.Position = Vector2.Zero;
            enemy.Position = new Vector2(450f, 0f);
            float hpBeforeStunE = enemy.Health;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(eIdx, enemy.Position)));
            SimTest.StepSeconds(sim, e.CastTime + 0.30f);
            sim.ApplyModifier<StunModifier>(okada, enemy, 0.6f, isDirect: true);
            SimTest.StepSeconds(sim, 0.7f);
            Assert.IsFalse(e.StanceActive);
            Assert.AreEqual(hpBeforeStunE, enemy.Health, 1e-3f, "Stunned E must not auto-lunge");
            Assert.Less(okada.Position.X, 50f);

            // Base 2) D passive kill buff lasts 10.0 s by default.
            OkadaCommon.RemoveModifiers<OkadaManslayerModifier>(okada);
            var fodder = SpawnEnemy(sim, 1, new Vector2(200f, 0f), hp: 50f);
            sim.ApplyDamage(okada, fodder, 200f);
            sim.Step();
            var passiveMs = OkadaManslayerModifier.Of(okada);
            Assert.IsNotNull(passiveMs);
            Assert.Greater(passiveMs.Remaining, 9.5f, "Base D kill Manslayer must last 10 s");
            OkadaCommon.RemoveModifiers<OkadaManslayerModifier>(okada);

            // Unlock all 8 White talents
            Assert.IsTrue(sim.AddTalentCurrency(okada, TalentTier.White, 8));
            for (int node = 0; node < 8; node++)
                Assert.IsTrue(sim.UnlockTalent(okada, node), $"Failed to unlock white node {node}");

            // White 0 (HitokiriBlood): +5 AGI & +12 MS, doubled (+10 AGI, +24 MS) under Manslayer.
            Assert.AreEqual(68f + OkadaTalents.HitokiriBloodBaseAgi, okada.Agility, 1e-2f);
            Assert.AreEqual(345f + OkadaTalents.HitokiriBloodBaseMs, okada.CurrentMoveSpeed, 1e-2f);
            d.GrantManslayer(sim, okada, 3f);
            Assert.AreEqual(68f + OkadaTalents.HitokiriBloodBaseAgi * 2f, okada.Agility, 1e-2f);
            Assert.AreEqual(345f + OkadaTalents.HitokiriBloodBaseMs * 2f, okada.CurrentMoveSpeed, 1e-2f);
            OkadaCommon.RemoveModifiers<OkadaManslayerModifier>(okada);

            // White 1 (CompressedStride): +120 Q range + hitting hero trims W & E CD by 1.5 s once per cast.
            Assert.AreEqual(q.CastRange + OkadaTalents.CompressedStrideBonusQRange, q.EffectiveCastRange(okada), 1e-2f);
            okada.Position = Vector2.Zero;
            enemy.Position = new Vector2(400f, 0f);
            q.CooldownRemaining = 0f;
            w.CooldownRemaining = 8f;
            e.CooldownRemaining = 8f;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(qIdx, enemy.Position)));
            SimTest.StepSeconds(sim, q.CastTime + 0.40f);
            Assert.Less(w.CooldownRemaining, 8f - OkadaTalents.CompressedStrideWECooldownReduction - 0.2f, "Q hero hit under CompressedStride must trim W CD");
            Assert.Less(e.CooldownRemaining, 8f - OkadaTalents.CompressedStrideWECooldownReduction - 0.2f, "Q hero hit under CompressedStride must trim E CD");

            // White 2 (PhantomGlint): decoy starts at 30% charge, +0.8 s duration, W2 swap grants +25% MS (round-trips!).
            okada.Position = Vector2.Zero;
            enemy.Position = new Vector2(950f, 0f);
            w.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(wIdx, new Vector2(300f, 0f))));
            SimTest.StepSeconds(sim, w.CastTime + 0.03f);
            Assert.IsTrue(w.DecoyActive);
            Assert.GreaterOrEqual(w.ComputeChargeFraction(okada, w.GetDecoy(0)), 0.30f, "W decoy under PhantomGlint must start at >=30% charge");
            Assert.Greater(w.DecoyRemaining, w.CloneDuration + 0.6f, "W decoy under PhantomGlint must last +0.8 s longer");
            Assert.IsTrue(sim.Apply(okada, Order.Cast(wIdx, enemy.Position)));
            SimTest.StepSeconds(sim, 0.03f);
            Assert.IsNotNull(okada.FindModifier<OkadaSwapHasteModifier>(), "W swap under PhantomGlint must grant +25% MS buff");
            var snapW2 = SimTest.RoundTrip(sim);
            Assert.IsNotNull(snapW2.GetUnit(okada.Id).FindModifier<OkadaSwapHasteModifier>());

            // White 3 (ThroatNoose): +100 F range, faster 0.30 s delay, -10% MR debuff (round-trips!).
            Assert.AreEqual(f.Range + OkadaTalents.ThroatNooseBonusFRange, f.EffectiveRange(okada), 1e-2f);
            Assert.AreEqual(f.ClonesDelay - OkadaTalents.ThroatNooseDelayReduction, f.EffectiveClonesDelay(okada), 1e-3f);
            okada.Position = Vector2.Zero;
            enemy.Position = new Vector2(400f, 0f);
            float baseMr = enemy.MagicResistance;
            f.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(fIdx, enemy.Position)));
            SimTest.StepSeconds(sim, f.CastTime + f.EffectiveClonesDelay(okada) + f.ClonesDashTime + 0.04f);
            Assert.IsNotNull(enemy.FindModifier<OkadaPincerShredModifier>(), "F hit under ThroatNoose must apply -10% MR shred");
            Assert.AreEqual(baseMr - 0.10f, enemy.MagicResistance, 1e-3f);
            var snapF = SimTest.RoundTrip(sim);
            Assert.IsNotNull(snapF.GetUnit(enemy.Id).FindModifier<OkadaPincerShredModifier>());

            // White 4 (ColdSheath): +100 E dash dist, 75% cancel refund, +0.5x AGI auto-counter bonus.
            SimTest.StepSeconds(sim, 0.7f);
            Assert.AreEqual(e.DashDistance + OkadaTalents.ColdSheathBonusEDashDist, e.EffectiveDashDistance(okada, false), 1e-2f);
            Assert.AreEqual(e.AgiMultiplier + OkadaTalents.ColdSheathCounterBonusAgiMult, e.EffectiveCounterAgiMultiplier(okada), 1e-3f);
            e.CooldownRemaining = 0f;
            okada.Position = Vector2.Zero;
            enemy.Position = new Vector2(950f, 0f);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(eIdx, enemy.Position)));
            SimTest.StepSeconds(sim, e.CastTime + 0.05f);
            Assert.IsTrue(sim.Apply(okada, Order.Move(new Vector2(-100f, 0f))));
            Assert.AreEqual(e.Cooldown * (1f - OkadaTalents.ColdSheathCancelRefundFraction), e.CooldownRemaining, 0.2f, "Cancelling E under ColdSheath must refund 65% cooldown");

            // White 5 (DuelistNerves) + White 6 (BladeMirror): D active 6 s, parry trims Q/W/E/F by 1.5 s (whiff CD stays 10 s);
            // stolen R has +15% range, +15% dmg, and grants/extends Manslayer by 2 s.
            Assert.AreEqual(d.Cooldown, d.EffectiveCooldown(okada), 1e-3f, "DuelistNerves must NOT reduce D whiff cooldown");
            Assert.AreEqual(d.ActiveDuration + OkadaTalents.DuelistNervesActiveDurationBonus, d.EffectiveActiveDuration(okada), 1e-3f);
            okada.Position = Vector2.Zero;
            billy.Position = new Vector2(360f, 0f);
            d.CooldownRemaining = 0f;
            q.CooldownRemaining = 7f;
            w.CooldownRemaining = 7f;
            e.CooldownRemaining = 7f;
            f.CooldownRemaining = 7f;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)));
            int billyQIdx = SimTest.AbilityIndex<BillyQ>(billy);
            Assert.IsTrue(sim.Apply(billy, Order.Cast(billyQIdx, okada.Position)));
            SimTest.StepSeconds(sim, 0.40f);
            Assert.IsTrue(shim.HasStolenMove);
            Assert.Less(q.CooldownRemaining, 7f - OkadaTalents.DuelistNervesParryCdr - 0.2f, "Successful D parry under DuelistNerves must trim Q CD");
            Assert.Less(w.CooldownRemaining, 7f - OkadaTalents.DuelistNervesParryCdr - 0.2f);
            Assert.Less(e.CooldownRemaining, 7f - OkadaTalents.DuelistNervesParryCdr - 0.2f);
            Assert.Less(f.CooldownRemaining, 7f - OkadaTalents.DuelistNervesParryCdr - 0.2f);
            Assert.AreEqual(shim.StolenRange * 1.15f, shim.EffectiveStolenRange(okada), 1e-1f);
            Assert.AreEqual(1f + OkadaTalents.BladeMirrorDamageBonus, shim.EffectiveStolenDamageMultiplier(okada), 1e-3f);

            OkadaCommon.RemoveModifiers<OkadaManslayerModifier>(okada);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(shimIdx, billy.Position)));
            SimTest.StepSeconds(sim, shim.CastTimeFor(okada) + 0.05f);
            var rMs = OkadaManslayerModifier.Of(okada);
            Assert.IsNotNull(rMs, "Casting stolen R under BladeMirror must grant 2.0 s Manslayer");
            Assert.Greater(rMs.Remaining, 1.5f);

            // White 7 (SilenceBorder): +70 T radius (380 -> 450) + domain slashes slow enemies 25% for 0.5 s (round-trips!).
            Assert.AreEqual(r.DomainRadius + OkadaTalents.SilenceBorderBonusRadius, r.EffectiveDomainRadius(okada), 1e-2f);
            okada.Position = Vector2.Zero;
            enemy.Position = new Vector2(0f, 420f); // Outside base 380 u, inside boosted 450 u (and off the +X WindBlade line)
            r.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(rIdx, okada.Position)));
            SimTest.StepSeconds(sim, r.CastTime + 0.25f);
            Assert.AreEqual(OkadaRStage.DomainActive, r.Stage);
            Assert.IsNotNull(enemy.FindModifier<OkadaDomainSlowModifier>(), "T domain slash under SilenceBorder must slow enemies within 450 u");
            var snapT = SimTest.RoundTrip(sim);
            Assert.IsNotNull(snapT.GetUnit(enemy.Id).FindModifier<OkadaDomainSlowModifier>());
        }

        [Test]
        public void OkadaManslayer_WorksAsUniqueResource_ForIllyaF_CraftBeer_AndDanteClock()
        {
            var sim = new Simulation();
            var okada = SpawnOkada(sim, 0, Vector2.Zero);
            var enemy = SpawnEnemy(sim, 1, new Vector2(200f, 0f), hp: 5000f);
            int dIdx = SimTest.AbilityIndex<OkadaD>(okada);
            var d = OkadaD.Of(okada);

            // 1) Illya F (+50% ResourceGainPercent) scales Manslayer active duration (4.5 -> 6.75 s) and kill passive (10 -> 15 s)
            var illyaBuff = sim.ApplyModifier<IlyasvielBlessingModifier>(okada, okada, 25f, bypassInvulnerability: true);
            illyaBuff.GainPct = 50f;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)));
            var ms = OkadaManslayerModifier.Of(okada);
            Assert.IsNotNull(ms);
            Assert.AreEqual(d.ActiveDuration * 1.5f, ms.Remaining, 0.05f, "Illya F must scale active Manslayer duration by ResourceGainMultiplier");

            SimTest.StepSeconds(sim, d.ParryDuration + 0.05f);
            OkadaCommon.RemoveModifiers<OkadaManslayerModifier>(okada);
            sim.ApplyDamage(okada, enemy, enemy.Health + 500f, isDirect: true);
            ms = OkadaManslayerModifier.Of(okada);
            Assert.IsNotNull(ms);
            Assert.AreEqual(d.PassiveDuration * 1.5f, ms.Remaining, 0.05f, "Illya F must scale passive kill Manslayer duration");

            // 2) Craft Beer refills 25% of Okada's 10 s Manslayer cap (+2.5 s) whether inactive or already active
            okada.modifiers.Remove(illyaBuff);
            OkadaCommon.RemoveModifiers<OkadaManslayerModifier>(okada);
            Assert.IsTrue(sim.TryAddItem(okada, ItemId.CraftBeer));
            int beerSlot = okada.FindItemSlot(ItemId.CraftBeer);
            Assert.IsTrue(sim.Apply(okada, Order.UseItem(beerSlot)));
            ms = OkadaManslayerModifier.Of(okada);
            Assert.IsNotNull(ms, "Craft Beer must activate Manslayer when inactive");
            Assert.AreEqual(d.ManslayerResourceMaxDuration(okada) * ItemCatalog.CraftBeerRefillFraction, ms.Remaining, 0.05f);

            // 3) Dante's Clock captures current Manslayer remaining and restores it when Clock finishes (including after expiry/death)
            d.GrantManslayer(sim, okada, 8.0f, scaleByResourceGain: false);
            float expectedSaved = OkadaManslayerModifier.Of(okada).Remaining;
            Assert.IsTrue(sim.TryAddItem(okada, ItemId.DanteClock));
            int clockSlot = okada.FindItemSlot(ItemId.DanteClock);
            Assert.IsTrue(sim.Apply(okada, Order.UseItem(clockSlot)));
            SimTest.StepSeconds(sim, 1.0f);
            OkadaCommon.RemoveModifiers<OkadaManslayerModifier>(okada);
            Assert.IsNull(OkadaManslayerModifier.Of(okada));
            SimTest.StepSeconds(sim, ItemCatalog.DanteClockDuration - 1.0f + 0.02f);
            ms = OkadaManslayerModifier.Of(okada);
            Assert.IsNotNull(ms, "Dante's Clock must restore saved Manslayer duration");
            Assert.AreEqual(expectedSaved, ms.Remaining, 0.10f);
        }

        [Test]
        public void OkadaClashes_NoDoubleResolve_WBackstepNoClash_SheathPoiseSlicesLvl2_AndInterruptSafety()
        {
            var sim = new Simulation();
            var okada = SpawnOkada(sim, 0, Vector2.Zero);
            var billy = sim.Spawn(1, new Vector2(450f, 0f), 8000f, 320f, Loadouts.Billy);
            var metalBat = sim.Spawn(1, new Vector2(1800f, 0f), 8000f, 320f, Loadouts.MetalBat);

            int qIdx = SimTest.AbilityIndex<OkadaQ>(okada);
            int wIdx = SimTest.AbilityIndex<OkadaW>(okada);
            int eIdx = SimTest.AbilityIndex<OkadaE>(okada);
            int fIdx = SimTest.AbilityIndex<OkadaF>(okada);

            // 1) W evasive backstep (Level 0) must NOT falsely clash & destroy enemy LVL 1 projectiles
            int billyQIdx = SimTest.AbilityIndex<BillyQ>(billy);
            Assert.IsTrue(sim.Apply(billy, Order.Cast(billyQIdx, new Vector2(-500f, 0f))));
            SimTest.StepSeconds(sim, billy.Abilities[billyQIdx].CastTimeFor(billy) + 0.02f);
            Assert.Greater(sim.Projectiles.Count, 0);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(wIdx, new Vector2(450f, 0f))));
            SimTest.StepSeconds(sim, OkadaW.Of(okada).CastTime + 0.02f);
            Assert.IsNotNull(okada.Dash);
            Assert.AreEqual(0, okada.Dash.Params.Level, "W evasive backstep must be Level 0 so it never falsely clashes attacks");

            // 2) Q dash hitting enemy with persistent LVL 0/1 defense or higher shield emits single DefensePierced (no double ResolveDefense)
            SimTest.StepSeconds(sim, 0.6f);
            okada.Position = Vector2.Zero;
            billy.Position = new Vector2(360f, 0f);
            OkadaE.Of(okada).CooldownRemaining = 0f;
            sim.ApplyDefense(billy, billy, level: 1, duration: 2f, angle: 360f, ParryKind.None, persistent: true);
            int evStart = sim.Events.Count;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(eIdx, billy.Position)));
            SimTest.StepSeconds(sim, OkadaE.Of(okada).CastTime + 0.02f);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(eIdx, billy.Position)));
            SimTest.StepSeconds(sim, 0.30f);
            int piercedCount = 0;
            for (int i = evStart; i < sim.Events.Count; i++)
                if (sim.Events[i].Kind == SimEventKind.DefensePierced && sim.Events[i].UnitId == billy.Id)
                    piercedCount++;
            Assert.AreEqual(1, piercedCount, "E dash piercing persistent LVL 1 defense must emit DefensePierced exactly once (no double ResolveDefense)");

            // 3) Yellow 10 SheathPoise: 100%-charged E cleanly slices enemy LVL 2 projectile BEFORE ResolveAttackClashes cancels E!
            SimTest.StepSeconds(sim, 0.6f);
            Assert.IsTrue(sim.AddTalentCurrency(okada, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(okada, OkadaTalents.SheathPoise));
            okada.Position = Vector2.Zero;
            billy.Position = new Vector2(560f, 0f);
            OkadaE.Of(okada).CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(eIdx, billy.Position)));
            SimTest.StepSeconds(sim, OkadaE.Of(okada).CastTime + 1.65f);
            Assert.GreaterOrEqual(OkadaE.Of(okada).ChargeFractionFor(okada), 0.98f);
            var pp2 = ProjectileParams.Linear(radius: 90f, level: 2, destroyOnHit: true);
            sim.LaunchProjectile(billy, billy.Abilities[billyQIdx], -Vector2.UnitX, 1400f, 900f, 1.0f, pp2, origin: new Vector2(300f, 0f));
            Assert.IsTrue(sim.Apply(okada, Order.Cast(eIdx, billy.Position)));
            SimTest.StepSeconds(sim, 0.28f);
            Assert.AreNotEqual(DashEnd.Collide, okada.LastDashEnd, "Full-charge SheathPoise E must slice LVL 2 projectile without losing E dash to a clash");
            Assert.Greater(okada.Position.X, 450f, "Okada E must complete its lunge through the sliced LVL 2 projectile");

            // 4) F Pincers pull must respect ReactionCharmModifier (no raw SnapPosition pull through CC immunity)
            SimTest.StepSeconds(sim, 0.5f);
            okada.Position = Vector2.Zero;
            billy.Position = new Vector2(520f, 0f);
            Vector2 billyBeforeF = billy.Position;
            var charm = sim.ApplyModifier<ReactionCharmModifier>(billy, billy, 3f);
            charm.StunGuardActive = true;
            OkadaF.Of(okada).CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(fIdx, new Vector2(360f, 0f))));
            SimTest.StepSeconds(sim, OkadaF.Of(okada).CastTime + OkadaF.Of(okada).ClonesDelay + OkadaF.Of(okada).ClonesDashTime + 0.05f);
            Assert.Less(Vector2.Distance(billy.Position, billyBeforeF), 5f, "F pull must respect ReactionCharmModifier");

            // 5) W LVL 1 proximity trap root must NOT cancel an enemy's active LVL 2 dash
            SimTest.StepSeconds(sim, 0.6f);
            okada.Position = new Vector2(-400f, 0f);
            billy.Position = new Vector2(1800f, 0f);
            metalBat.Position = new Vector2(460f, 0f); // Outside 280 u trigger radius so MetalBat enters LVL 2 dash first
            OkadaW.Of(okada).CooldownRemaining = 0f;
            OkadaW.Of(okada).PlantDecoy(sim, okada, Vector2.Zero, Vector2.UnitX, manslayer: false, armDelay: 0f);
            int mbEIdx = SimTest.AbilityIndex<MetalBatE>(metalBat);
            Assert.IsTrue(sim.Apply(metalBat, Order.Cast(mbEIdx, new Vector2(-500f, 0f))));
            SimTest.StepSeconds(sim, metalBat.Abilities[mbEIdx].CastTimeFor(metalBat) + 0.25f);
            Assert.IsFalse(OkadaW.Of(okada).DecoyActive, "MetalBat dashing through decoy must spring the trap");
            Assert.IsFalse(metalBat.IsRooted, "LVL 1 W trap must not root/cancel an active LVL 2 dash");
        }

        [Test]
        public void OkadaStandsAndStealing_StandTraps_SharedDiminishingReturns_SingleDelayedMark_DeathblowProc_AndGeniusEyeFoW()
        {
            var sim = new Simulation();
            var okada = SpawnOkada(sim, 0, Vector2.Zero);
            var bruno = sim.Spawn(1, new Vector2(350f, 0f), 8000f, 320f, Loadouts.Bruno);
            var billy = sim.Spawn(1, new Vector2(1800f, 0f), 8000f, 320f, Loadouts.Billy);

            // Summon Bruno's Stand right next to Okada while Bruno stays further back
            int brunoQIdx = SimTest.AbilityIndex<BrunoQ>(bruno);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(brunoQIdx, new Vector2(350f, 400f))));
            SimTest.StepSeconds(sim, 0.25f);
            var stand = BrunoStandController.Of(bruno).GetActiveStand(sim);
            Assert.IsNotNull(stand, "Bruno Stand must be active");

            // 1) E Iaido Stance auto-counter triggers on an enemy Stand entering 280 u and damages Bruno's shared HP
            okada.Position = Vector2.Zero;
            bruno.Position = new Vector2(600f, 0f);
            int eIdx = SimTest.AbilityIndex<OkadaE>(okada);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(eIdx, new Vector2(300f, 0f))));
            SimTest.StepSeconds(sim, OkadaE.Of(okada).CastTime + OkadaE.Of(okada).StanceArmDelay + 0.03f);
            Assert.IsTrue(OkadaE.Of(okada).StanceActive);
            float brunoHpBeforeE = bruno.Health;
            stand.Position = new Vector2(180f, 0f);
            SimTest.StepSeconds(sim, 0.25f);
            Assert.IsFalse(OkadaE.Of(okada).StanceActive, "E auto-counter must trigger on an intruding Stand");
            Assert.Less(bruno.Health, brunoHpBeforeE, "E hitting Stand must damage owner Bruno via shared HP");

            // 2) Shimatsuken DelayedCut hitting BOTH Bruno and Stand places only ONE mark on Bruno (no double detonation)
            SimTest.StepSeconds(sim, 0.6f);
            okada.Position = Vector2.Zero;
            bruno.Position = new Vector2(200f, 0f);
            stand.Position = new Vector2(260f, 0f);
            var shim = OkadaShimatsuken.Of(okada);
            int shimIdx = SimTest.AbilityIndex<OkadaShimatsuken>(okada);
            shim.ApplySandboxPreset(sim, okada, (int)OkadaShimatsukenForm.DelayedCut);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(shimIdx, bruno.Position)));
            SimTest.StepSeconds(sim, shim.CastTimeFor(okada) + 0.05f);
            Assert.IsNotNull(bruno.FindModifier<OkadaDelayedCutModifier>(), "DelayedCut must mark Bruno");
            Assert.IsNull(stand.FindModifier<OkadaDelayedCutModifier>(), "DelayedCut must NOT double-mark the Stand");

            // 3) Red 13 SteelRhythm: hitting Stand procs Deathblow from owner Hero's Broken Posture!
            Assert.IsTrue(sim.AddTalentCurrency(okada, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(okada, OkadaTalents.SteelRhythm));
            var posture = sim.ApplyModifier<OkadaPostureModifier>(bruno, okada, 3.5f, isDirect: false);
            posture.Posture = 100f;
            posture.IsBroken = true;
            float brunoHpBeforeProc = bruno.Health;
            Assert.IsTrue(OkadaCommon.TryConsumeDeathblowProc(sim, okada, stand, OkadaQ.Of(okada)), "Hitting Stand must consume owner's Broken Posture for Deathblow");
            Assert.IsNull(OkadaPostureModifier.Of(bruno, okada));
            Assert.Less(bruno.Health, brunoHpBeforeProc - okada.Agility * OkadaTalents.SteelRhythmDeathblowProcAgiMult * 0.9f);

            // 4) Yellow 8 GeniusEye: classifies BillyQ as WindBlade (not CrossCleaver) AND ignores unrevealed invisible casters!
            Assert.IsTrue(sim.AddTalentCurrency(okada, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(okada, OkadaTalents.GeniusEye));
            shim.CancelActive(sim, okada);
            shim.ResetSnapshotState();
            okada.Position = Vector2.Zero;
            billy.Position = new Vector2(360f, 0f);
            int billyQIdx = SimTest.AbilityIndex<BillyQ>(billy);
            sim.ApplyModifier<OkadaUltProtectModifier>(billy, billy, 3f); // Uncancelable invisibility stays hidden during cast
            Assert.IsTrue(sim.Apply(billy, Order.Cast(billyQIdx, new Vector2(360f, 400f))));
            Assert.IsFalse(shim.HasStolenMove, "GeniusEye must NOT sight-copy casts from unseen invisible enemies");

            billy.modifiers.RemoveAll(m => m is OkadaUltProtectModifier);
            SimTest.StepSeconds(sim, 0.35f);
            billy.Abilities[billyQIdx].CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(billy, Order.Cast(billyQIdx, new Vector2(360f, 400f))));
            Assert.IsTrue(shim.HasStolenMove, "GeniusEye must sight-copy visible enemy casts");
            Assert.AreEqual(OkadaShimatsukenForm.WindBlade, shim.StolenForm, "GeniusEye observing BillyQ must classify it as WindBlade");
        }

        [Test]
        public void Okada_IsPlayableHero_AndNotSandboxOnly()
        {
            Assert.IsFalse(Loadouts.IsSandboxOnly(Loadouts.Okada), "Okada must be playable in regular matches.");
            bool inPlayable = false;
            for (int i = 0; i < Loadouts.PlayableHeroes.Count; i++)
                if (Loadouts.PlayableHeroes[i] == Loadouts.Okada) { inPlayable = true; break; }
            Assert.IsTrue(inPlayable, "Okada must appear in Loadouts.PlayableHeroes.");
            bool inSandbox = false;
            for (int i = 0; i < Loadouts.SandboxHeroes.Count; i++)
                if (Loadouts.SandboxHeroes[i] == Loadouts.Okada) { inSandbox = true; break; }
            Assert.IsTrue(inSandbox, "Okada must remain selectable in Loadouts.SandboxHeroes.");
        }
    }
}
