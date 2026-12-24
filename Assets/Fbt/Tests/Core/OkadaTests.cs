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
            sim.Spawn(team, pos, 1950f, 365f, Loadouts.Okada);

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

            // G combo -> Arming -> Stalking -> Executing
            enemyA.Position = new Vector2(1800f, 0f);
            enemyB.Position = new Vector2(1900f, 0f);
            okada.Position = Vector2.Zero;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(gIdx, okada.Position)));
            Assert.AreEqual(OkadaComboStage.Arming, OkadaCombo.Of(okada).Stage);
            var mG1 = SimTest.RoundTrip(sim);
            Assert.AreEqual(OkadaComboStage.Arming, OkadaCombo.Of(mG1.GetUnit(okada.Id)).Stage);

            SimTest.StepSeconds(sim, OkadaCombo.Of(okada).ActivationDelay + 0.05f);
            Assert.AreEqual(OkadaComboStage.Stalking, OkadaCombo.Of(okada).Stage);
            var mG2 = SimTest.RoundTrip(sim);
            Assert.AreEqual(OkadaComboStage.Stalking, OkadaCombo.Of(mG2.GetUnit(okada.Id)).Stage);

            enemyA.Position = new Vector2(250f, 0f);
            SimTest.StepSeconds(sim, 0.55f);
            Assert.AreEqual(OkadaComboStage.Executing, OkadaCombo.Of(okada).Stage);
            Assert.IsNotNull(enemyA.FindModifier<OkadaComboHoldModifier>());
            var mG3 = SimTest.RoundTrip(sim);
            Assert.AreEqual(OkadaComboStage.Executing, OkadaCombo.Of(mG3.GetUnit(okada.Id)).Stage);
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
            enemy.Position = new Vector2(320f, 0f);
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
            Assert.Greater(chargedSwapDmg, quickSwapDmg * 1.45f, "Charged W decoy swap must deal substantially more damage than an uncharged quick swap");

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
            Assert.IsTrue(enemy.IsStunned, "E Iaido auto-counter must stun intruding enemy");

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
            Assert.Greater(chargedDmg, quickDmg * 1.45f, "Charged E Iaido lunge must deal substantially more damage than an uncharged quick draw");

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
        public void OkadaG_TrueInvisIgnoresSentry_StalkSurvivesD_CancelsOnAttack_AndForceEndsEnemyCombo()
        {
            var sim = new Simulation();
            var okada = SpawnOkada(sim, 0, Vector2.Zero);
            var enemy = SpawnOkada(sim, 1, new Vector2(1600f, 0f));
            sim.StartMatch(Vector2.Zero, new Vector2(1600f, 0f), Vector2.Zero, startRoundImmediately: true, buyTime: 0f);
            sim.Step();

            int gIdx = SimTest.AbilityIndex<OkadaCombo>(okada);
            int dIdx = SimTest.AbilityIndex<OkadaD>(okada);

            Assert.IsTrue(OkadaCombo.Of(okada).IsLocked(sim, okada));
            Assert.IsFalse(sim.Apply(okada, Order.Cast(gIdx, okada.Position)));

            Assert.IsTrue(sim.GiveHeroRelic(okada));
            Assert.IsFalse(OkadaCombo.Of(okada).IsLocked(sim, okada));

            Assert.IsTrue(sim.TryAddItem(enemy, ItemId.WardSentry));
            int sentrySlot = enemy.FindItemSlot(ItemId.WardSentry);
            enemy.Position = new Vector2(80f, 0f);
            Assert.IsTrue(sim.UseItem(enemy, sentrySlot, new Vector2(50f, 0f)));
            SimTest.StepSeconds(sim, 0.25f);
            enemy.Position = new Vector2(1600f, 0f);

            Assert.IsTrue(sim.Apply(okada, Order.Cast(gIdx, okada.Position)));
            Assert.AreEqual(OkadaComboStage.Arming, OkadaCombo.Of(okada).Stage);
            Assert.IsTrue(okada.IgnoresTrueSight);
            Assert.IsFalse(sim.HasTrueSight(okada, 1), "Arming True Invisibility must ignore enemy Sentry Ward True Sight");
            Assert.IsFalse(sim.IsVisibleToTeam(okada, 1), "Arming True Invisibility must remain invisible to enemy team");

            SimTest.StepSeconds(sim, OkadaCombo.Of(okada).ActivationDelay + 0.05f);
            Assert.AreEqual(OkadaComboStage.Stalking, OkadaCombo.Of(okada).Stage);
            Assert.IsFalse(okada.IgnoresTrueSight);
            Assert.IsTrue(sim.HasTrueSight(okada, 1), "Stalking phase uses regular invisibility revealable by True Sight");

            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)));
            Assert.AreEqual(OkadaComboStage.Stalking, OkadaCombo.Of(okada).Stage);

            Assert.IsTrue(sim.GiveHeroRelic(enemy));
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(SimTest.AbilityIndex<OkadaCombo>(enemy), enemy.Position)));
            SimTest.StepSeconds(sim, 0.10f);
            Assert.AreEqual(OkadaComboStage.Arming, OkadaCombo.Of(enemy).Stage);

            float hpBefore = enemy.Health;
            enemy.Position = new Vector2(260f, 0f);
            SimTest.StepSeconds(sim, 0.55f);
            Assert.AreEqual(OkadaComboStage.Executing, OkadaCombo.Of(okada).Stage);
            Assert.AreEqual(OkadaComboStage.None, OkadaCombo.Of(enemy).Stage, "Okada G must force-end enemy active combo");
            Assert.IsNotNull(enemy.FindModifier<OkadaComboHoldModifier>());

            sim.Dispel(enemy, strong: true, buffs: false, debuffs: true);
            Assert.IsNotNull(enemy.FindModifier<OkadaComboHoldModifier>(), "Okada G hold stun must survive strong dispel");

            SimTest.StepSeconds(sim, OkadaCombo.Of(okada).ExecuteDuration);
            Assert.AreEqual(OkadaComboStage.None, OkadaCombo.Of(okada).Stage);
            Assert.Less(enemy.Health, hpBefore);
            Assert.IsTrue(OkadaCombo.Of(okada).UsedThisRound);
            Assert.IsTrue(OkadaCombo.Of(okada).IsExhausted(sim, okada));

            sim.EndRound(0, RoundEndReason.Forced);
            for (int i = 0; i < TestTime.Ticks(10f) && sim.Rounds.InBuyPhase; i++)
                sim.Step();
            sim.Step();
            Assert.IsFalse(OkadaCombo.Of(okada).UsedThisRound);
            OkadaCombo.Of(okada).CooldownRemaining = 0f;

            enemy.Position = new Vector2(1800f, 0f);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(gIdx, okada.Position)));
            SimTest.StepSeconds(sim, OkadaCombo.Of(okada).ActivationDelay + 0.05f);
            Assert.AreEqual(OkadaComboStage.Stalking, OkadaCombo.Of(okada).Stage);
            sim.Apply(okada, Order.AttackUnit(enemy.Id, enemy.Position));
            Assert.AreEqual(OkadaComboStage.None, OkadaCombo.Of(okada).Stage);
        }

        [Test]
        public void OkadaR_DomainOfSilence_CompactRadius_Stealth_BreakOnStunOrExit_EmergeFinisher_AndRed13Recast()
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

            // 3) Staying inside until completion emerges behind enemy, Strong Dispels, deals finisher damage + stun.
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
            Assert.Less(enemy.Health, enemyHpBeforeFull - 300f, "Completed Domain must deal periodic + finisher Pure damage");
            Assert.IsTrue(enemy.IsStunned, "Completed Domain finisher must stun enemies in AoE");

            // 4) Red 13 (Hitokiri of Tosa): recasting T mid-domain triggers immediate emerge finisher!
            SimTest.StepSeconds(sim, 1.0f);
            Assert.IsTrue(sim.AddTalentCurrency(okada, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(okada, OkadaTalents.HitokiriOfTosa));
            r.CooldownRemaining = 0f;
            okada.Position = Vector2.Zero;
            enemy.Position = new Vector2(220f, 0f);
            float enemyHpBeforeRecast = enemy.Health;

            Assert.IsTrue(sim.Apply(okada, Order.Cast(rIdx, okada.Position)));
            SimTest.StepSeconds(sim, r.CastTime + 0.05f);
            Assert.AreEqual(OkadaRStage.DomainActive, r.Stage);

            Assert.IsTrue(sim.Apply(okada, Order.Cast(rIdx, enemy.Position)), "Red 13 recast must intercept during DomainActive");
            Assert.AreEqual(OkadaRStage.None, r.Stage, "Red 13 recast must finish domain immediately");
            Assert.Less(enemy.Health, enemyHpBeforeRecast, "Red 13 early emerge must deal finisher damage");
            Assert.IsTrue(enemy.IsStunned, "Red 13 early emerge must stun");
        }

        [Test]
        public void OkadaD_Talents_SA2ResetsHealsReveals_SA3ContractorF_SA4GoldAndItemCdr_AndRed12ClonesWithoutD()
        {
            var sim = new Simulation();
            var okada = SpawnOkada(sim, 0, Vector2.Zero);
            var victim = SpawnEnemy(sim, 1, new Vector2(200f, 0f), hp: 50f);
            var distantEnemy = SpawnEnemy(sim, 1, new Vector2(1200f, 0f), hp: 2000f);

            Assert.IsTrue(sim.AddTalentCurrency(okada, TalentTier.Yellow, 4));
            Assert.IsTrue(sim.AddTalentCurrency(okada, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(okada, OkadaTalents.SkyOnThatDay));
            Assert.IsTrue(sim.UnlockTalent(okada, OkadaTalents.Contractor));
            Assert.IsTrue(sim.UnlockTalent(okada, OkadaTalents.MoneyMakerDream));
            Assert.IsTrue(sim.UnlockTalent(okada, OkadaTalents.SwordGenius));

            // SA4 Item CDR: -25% on item cooldowns.
            Assert.IsTrue(sim.TryAddItem(okada, ItemId.GuardCharm));
            int charmSlot = okada.FindItemSlot(ItemId.GuardCharm);
            Assert.Less(okada.ItemCooldownMultiplier, 0.80f);
            Assert.IsTrue(sim.Apply(okada, Order.UseItem(charmSlot, okada.Position)));
            Assert.AreEqual(ItemCatalog.GuardCharmCooldown * okada.ItemCooldownMultiplier, okada.Inventory[charmSlot].CooldownRemaining, 0.08f);

            // Red 12: Q spawns flanking clones even without Manslayer active; SA4 applies Root.
            Assert.IsNull(OkadaManslayerModifier.Of(okada));
            int qIdx = SimTest.AbilityIndex<OkadaQ>(okada);
            okada.Position = new Vector2(750f, 0f);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(qIdx, distantEnemy.Position)));
            SimTest.StepSeconds(sim, OkadaQ.Of(okada).CastTime + 0.05f);
            Assert.IsTrue(OkadaQ.Of(okada).ClonesActive, "Red 12 must summon Q clones even without Manslayer");
            SimTest.StepSeconds(sim, 0.40f);
            Assert.IsNotNull(distantEnemy.FindModifier<RootModifier>(), "SA4 must root enemies hit by Q");

            // SA3 Contractor: casting F Pincers grants Manslayer (2 s) and Red 12 spawns 3 phantoms.
            int fIdx = SimTest.AbilityIndex<OkadaF>(okada);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(fIdx, distantEnemy.Position)));
            SimTest.StepSeconds(sim, OkadaF.Of(okada).CastTime + 0.05f);
            Assert.IsNotNull(OkadaManslayerModifier.Of(okada), "SA3 Contractor must grant Manslayer when casting F Pincers");
            Assert.AreEqual(3, OkadaF.Of(okada).PhantomCount, "Red 12 must summon 3 F phantoms");
            OkadaCommon.RemoveModifiers<OkadaManslayerModifier>(okada);

            // SA2 + SA4 on enemy hero kill: Manslayer proc, Q/W/D CD reset, 25% heal, reveal distantEnemy, +50% bonus gold.
            okada.Position = Vector2.Zero;
            okada.Health = okada.MaxHealth * 0.5f;
            float hpBefore = okada.Health;
            int goldBefore = okada.Gold;
            OkadaD.Of(okada).CooldownRemaining = 20f;
            OkadaQ.Of(okada).CooldownRemaining = 6f;
            OkadaW.Of(okada).CooldownRemaining = 6f;

            sim.ApplyDamage(okada, victim, 500f);
            sim.Step();

            Assert.IsNotNull(OkadaManslayerModifier.Of(okada), "Killing an enemy hero must trigger passive Manslayer");
            Assert.AreEqual(0f, OkadaD.Of(okada).CooldownRemaining, 1e-3f, "SA2 must reset D CD");
            Assert.AreEqual(0f, OkadaQ.Of(okada).CooldownRemaining, 1e-3f, "SA2 must reset Q CD");
            Assert.AreEqual(0f, OkadaW.Of(okada).CooldownRemaining, 1e-3f, "SA2 must reset W CD");
            Assert.Greater(okada.Health, hpBefore + okada.MaxHealth * 0.20f, "SA2 must heal 25% Max HP");
            Assert.IsNotNull(distantEnemy.FindModifier<OkadaSkyVisionModifier>(), "SA2 must reveal enemies within 2000 u");
            Assert.Greater(okada.Gold, goldBefore, "SA4 must grant bonus kill gold");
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

            // G execution teleports must snap position and sync FacingGoal toward target.
            okada.Position = Vector2.Zero;
            enemy.Position = new Vector2(1800f, 0f);
            Simulation.Face(okada, Vector2.UnitY, instant: true);
            Assert.IsTrue(sim.Apply(okada, Order.Cast(gIdx, okada.Position)));
            SimTest.StepSeconds(sim, OkadaCombo.Of(okada).ActivationDelay + 0.05f);
            enemy.Position = new Vector2(200f, 0f);
            Simulation.Face(enemy, Vector2.UnitX, instant: true);
            prevTp = okada.LastTeleportTick;
            SimTest.StepSeconds(sim, 0.10f);
            Assert.AreEqual(OkadaComboStage.Executing, OkadaCombo.Of(okada).Stage);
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
            Assert.Greater(d.CooldownRemaining, 9.0f, "Whiffed parry must keep full 10 s cooldown");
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
            Assert.LessOrEqual(d.CooldownRemaining, 3.01f);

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

            // 3) Parrying a projectile (Billy Q) reflects it straight back toward the shooter (Parried).
            ikki.Position = new Vector2(1800f, 0f);
            SimTest.StepSeconds(sim, 0.5f);
            d.CooldownRemaining = 0f;
            okada.Position = Vector2.Zero;
            billy.Position = new Vector2(360f, 0f);
            float billyHpBefore = billy.Health;
            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)));
            int billyQIdx = SimTest.AbilityIndex<BillyQ>(billy);
            Assert.IsTrue(sim.Apply(billy, Order.Cast(billyQIdx, okada.Position)));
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
            SimTest.StepSeconds(sim, 0.45f);
            Assert.IsFalse(MetalBatF.Of(metalBat).IsSpinning, "Parrying close-range MetalBat F Tornado must interrupt its spin");
            Assert.AreEqual(okadaHpBeforeSpin, okada.Health, 1e-3f, "Interrupted Tornado must not hit Okada on subsequent ticks");

            // 5) Interrupt-safety: Guard Charm on melee attacker blocks parry stagger cleanly.
            SimTest.StepSeconds(sim, 0.5f);
            d.CooldownRemaining = 0f;
            okada.Position = Vector2.Zero;
            metalBat.Position = new Vector2(180f, 0f);
            Assert.IsTrue(sim.TryAddItem(metalBat, ItemId.GuardCharm));
            int charmSlot = metalBat.FindItemSlot(ItemId.GuardCharm);
            Assert.IsTrue(sim.Apply(metalBat, Order.UseItem(charmSlot, metalBat.Position)));
            Assert.IsTrue(sim.Apply(okada, Order.Cast(dIdx, okada.Position)));
            sim.ResolveDefense(okada, 2, -Vector2.UnitX, metalBat.Position, canParry: true, out _,
                blockedDamage: 100f, attackerAbility: MetalBatF.Of(metalBat), attacker: metalBat);
            Assert.IsFalse(metalBat.IsStunned, "Parry stagger must respect equal/higher-LVL non-bypassed defenses like Guard Charm");
        }
    }
}
