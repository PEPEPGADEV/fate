using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class LiShuwenTTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static Unit SpawnLiShuwen(Simulation sim, int team, float x, float y)
        {
            var kv = HeroData.Hero(Loadouts.LiShuwenHero);
            return sim.Spawn(team, new Vector2(x, y), Kv1.Float(kv, "StatusHealth"), Kv1.Float(kv, "MovementSpeed"), Loadouts.LiShuwen);
        }

        [Test]
        public void T_WalkStance_SlowsSpeed_ReducesDamage_BlocksNormalStunAndKnockback_AndExpiresWithCooldown()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var enemy = sim.Spawn(1, new Vector2(900f, 0f), 10000f, 300f, Loadouts.Proto);
            var t = LiShuwenT.Of(li);
            Assert.IsNotNull(t);
            Assert.AreEqual(8, Loadouts.Slots(Loadouts.LiShuwen)[6], "LiShuwen T must occupy slot T (index 6)");

            Assert.IsTrue(sim.Apply(li, Order.Cast(8, Vector2.Zero)));
            Assert.AreEqual(LiShuwenTStage.Walk, t.Stage);
            Assert.AreEqual(0f, t.CooldownRemaining, 1e-4f, "Cooldown starts when walk ends or punch fires");
            Assert.AreEqual(t.WalkMoveSpeed, li.CurrentMoveSpeed, 1e-3f);
            Assert.AreEqual(t.DamageReduction, li.IncomingDamageReduction, 1e-4f);
            Assert.Greater(t.ActiveWindowFraction(sim, li, out float rem), 0.9f);
            Assert.Greater(rem, 2.5f);

            // Incoming damage is reduced by 35%; normal stuns and knockbacks are blocked.
            float hpBefore = li.Health;
            float dealt = sim.ApplyDamage(enemy, li, 100f);
            Assert.AreEqual(65f, dealt, 0.5f);
            Assert.AreEqual(hpBefore - 65f, li.Health, 0.5f);

            Assert.IsNull(sim.ApplyModifier<StunModifier>(li, enemy, 2.0f));
            Assert.IsFalse(li.IsStunned);
            sim.ApplyKnockback(li, enemy, -Vector2.UnitX, 400f, 0.3f);
            Assert.IsNull(li.Knockback);

            // Let walk expire naturally -> exits stance and starts cooldown.
            for (int i = 0; i < TestTime.Ticks(t.WalkDuration + 0.1f); i++) sim.Step();
            Assert.AreEqual(LiShuwenTStage.None, t.Stage);
            Assert.IsNull(LiShuwenTStanceModifier.Of(li));
            Assert.Greater(t.CooldownRemaining, 15f);
        }

        [Test]
        public void T_AutoTriggersOnProximity_Delivers4EscalatingTicks_Applies4ShredStacks_PiercesLvl2Block_AndHitsConeBehind()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var front = sim.Spawn(1, new Vector2(210f, 0f), 10000f, 300f, Loadouts.Proto);
            var behind = sim.Spawn(1, new Vector2(540f, 30f), 10000f, 300f, Loadouts.Proto);
            var outside = sim.Spawn(1, new Vector2(400f, 450f), 10000f, 300f, Loadouts.Proto);
            Simulation.Face(front, -Vector2.UnitX, instant: true);

            // Give front enemy a LVL 2 frontal shield -> T (LVL 2) must shatter LVL <= 2 blocks.
            var shield = sim.ApplyDefense(front, front, level: 2, duration: 5f, angle: 180f, ParryKind.None);
            Assert.IsNotNull(shield);

            var t = LiShuwenT.Of(li);
            Assert.IsTrue(sim.Apply(li, Order.Cast(8, new Vector2(210f, 0f))));
            Assert.IsTrue(sim.Apply(li, Order.Move(new Vector2(210f, 0f))));

            // Walk until proximity auto-triggers Charge.
            for (int i = 0; i < TestTime.Ticks(1.0f) && t.Stage == LiShuwenTStage.Walk; i++) sim.Step();
            Assert.AreEqual(LiShuwenTStage.Charge, t.Stage, "Approaching within trigger_radius must auto-trigger Charge");
            Assert.AreEqual(front.Id, t.PrimaryTargetId);
            Assert.Greater(t.CooldownRemaining, 15f);

            // Step through Charge (0.50s) -> Burst (4 ticks) -> Recovery.
            bool sawFlashCue = false;
            int burstTickCues = 0;
            bool sawFinalCue = false;
            float prevFrontHp = front.Health;
            int damageDrops = 0;
            for (int i = 0; i < TestTime.Ticks(1.2f); i++)
            {
                sim.Step();
                if (front.Health < prevFrontHp - 1e-3f)
                {
                    damageDrops++;
                    prevFrontHp = front.Health;
                }
                for (int e = 0; e < sim.Events.Count; e++)
                {
                    var ev = sim.Events[e];
                    if (ev.Tick != sim.Tick || ev.UnitId != li.Id || ev.Kind != SimEventKind.AbilityCue) continue;
                    if (ev.SecondaryId == LiShuwenT.CueCrimsonFlash) sawFlashCue = true;
                    else if (ev.SecondaryId >= LiShuwenT.CueBurstTickBase && ev.SecondaryId < LiShuwenT.CueBurstFinal) burstTickCues++;
                    else if (ev.SecondaryId == LiShuwenT.CueBurstFinal) sawFinalCue = true;
                }
            }

            Assert.AreEqual(LiShuwenTStage.None, t.Stage);
            Assert.IsTrue(sawFlashCue, "Must emit crimson flash cue during Charge");
            Assert.AreEqual(3, burstTickCues, "Must emit 3 intermediate burst tick cues");
            Assert.IsTrue(sawFinalCue, "Must emit final burst explosion cue");
            Assert.AreEqual(4, damageDrops, "Front target must receive 4 separate damage ticks");
            Assert.IsNull(front.FindModifier<DefenseModifier>(), "LVL 2 shield must be shattered by T");

            var shred = LiShuwenShredModifier.Of(front);
            Assert.IsNotNull(shred);
            Assert.AreEqual(4, shred.Stacks, "4 ticks must apply 4 LiShuwenD shred stacks");

            Assert.Less(behind.Health, 10000f, "Enemy behind primary target inside shockwave cone must be hit");
            Assert.AreEqual(10000f, outside.Health, 1e-3f, "Enemy outside cone must be untouched");
            Assert.Greater(front.Position.X, 450f, "Final tick must knock enemies far backward along StrikeDir");
        }

        [Test]
        public void T_ManualRecastTriggersPunch_AndLvl3ShieldBlocksIt()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var blocker = sim.Spawn(1, new Vector2(200f, 0f), 10000f, 300f, Loadouts.Proto);
            Simulation.Face(blocker, -Vector2.UnitX, instant: true);
            sim.ApplyDefense(blocker, blocker, level: 3, duration: 5f, angle: 180f, ParryKind.None);

            var t = LiShuwenT.Of(li);
            Assert.IsTrue(sim.Apply(li, Order.Cast(8, Vector2.Zero)));
            sim.Step();
            Assert.AreEqual(LiShuwenTStage.Walk, t.Stage);

            // Second press of T manually triggers Charge toward nearby enemy.
            Assert.IsTrue(sim.Apply(li, Order.Cast(8, new Vector2(200f, 0f))));
            Assert.AreEqual(LiShuwenTStage.Charge, t.Stage);

            for (int i = 0; i < TestTime.Ticks(1.2f); i++) sim.Step();
            Assert.AreEqual(10000f, blocker.Health, 1e-3f, "LVL 3 shield must still block LVL 2 One-Inch Punch");
        }

        [Test]
        public void T_SnapshotRoundTrip_PreservesStageModifierAndCueEvents()
        {
            var server = new Simulation();
            var li = SpawnLiShuwen(server, 0, 0f, 0f);
            var enemy = server.Spawn(1, new Vector2(120f, 0f), 10000f, 300f, Loadouts.Proto);
            var t = LiShuwenT.Of(li);

            Assert.IsTrue(server.Apply(li, Order.Cast(8, enemy.Position)));
            server.Step(); // Walk -> FollowAfterDashes triggers Charge + CueChargeStart
            Assert.AreEqual(LiShuwenTStage.Charge, t.Stage);

            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                server.WriteState(w);
            ms.Position = 0;

            var copy = new Simulation();
            using (var r = new BinaryReader(ms))
                copy.ReadState(r);

            var liCopy = copy.GetUnit(li.Id);
            var tCopy = LiShuwenT.Of(liCopy);
            Assert.AreEqual(t.Stage, tCopy.Stage);
            Assert.AreEqual(t.Timer, tCopy.Timer, 1e-4f);
            Assert.AreEqual(t.PrimaryTargetId, tCopy.PrimaryTargetId);
            Assert.IsNotNull(LiShuwenTStanceModifier.Of(liCopy));
            bool foundCue = false;
            for (int i = 0; i < copy.Events.Count; i++)
                if (copy.Events[i].Kind == SimEventKind.AbilityCue && copy.Events[i].SecondaryId == LiShuwenT.CueChargeStart)
                    foundCue = true;
            Assert.IsTrue(foundCue, "AbilityCue SimEvent must survive snapshot serialization");
        }

        [Test]
        public void T_WalkPreservesMoveTarget_UsableInHud_NoAutoAttackOnEnemyClick_CancelsImmediatelyOnOtherCast_AndClosesToChest()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var enemy = sim.Spawn(1, new Vector2(220f, 0f), 10000f, 300f, Loadouts.Proto);
            var t = LiShuwenT.Of(li);

            // Moving before pressing T must NOT stop Li Shuwen dead.
            Assert.IsTrue(sim.Apply(li, Order.Move(new Vector2(400f, 0f))));
            Assert.IsTrue(sim.Apply(li, Order.Cast(8, new Vector2(400f, 0f))));
            Assert.AreEqual(LiShuwenTStage.Walk, t.Stage);
            Assert.IsTrue(li.MoveTarget.HasValue, "Pressing T while moving must preserve MoveTarget");
            Assert.IsTrue(t.CanUseInCurrentState(sim, li), "T slot must remain usable in HUD during Walk for manual recast");
            Assert.IsFalse(t.IsToggleOn(li), "T must not emit a duplicate toggle buff icon alongside LiShuwenTStanceModifier");
            Assert.IsTrue(li.IsDisarmed, "Walk stance must suppress auto-attacks");

            // Right-clicking enemy hero during Walk must walk toward them without swinging auto-attack.
            Assert.IsTrue(sim.Apply(li, Order.AttackUnit(enemy.Id, enemy.Position)));
            Assert.AreEqual(-1, li.AttackWardId, "Disarmed Walk must not enter AttackWardId auto-attack chase");
            Assert.IsTrue(li.MoveTarget.HasValue, "Right-clicking enemy during Walk must still walk toward them");

            // Approach until Charge triggers, then verify Charge closes smoothly to chest-contact distance (~88 u).
            for (int i = 0; i < TestTime.Ticks(1.2f) && t.Stage == LiShuwenTStage.Walk; i++) sim.Step();
            Assert.AreEqual(LiShuwenTStage.Charge, t.Stage);
            Assert.AreEqual(0f, enemy.Health - 10000f, 1e-3f, "No auto-attack damage should occur before burst");
            for (int i = 0; i < TestTime.Ticks(t.ChargeFlashDelay + 0.04f); i++) sim.Step();
            float distAtFlash = Vector2.Distance(li.Position, enemy.Position);
            Assert.LessOrEqual(distAtFlash, 92f, "Charge must close smoothly to chest-contact distance (~88 u)");
            Assert.GreaterOrEqual(distAtFlash, 84f, "Charge must not clip inside enemy hull");

            // Test synchronous cancel when casting another skill (even instant F) during Walk.
            var sim2 = new Simulation();
            var li2 = SpawnLiShuwen(sim2, 0, 0f, 0f);
            sim2.AddTalentCurrency(li2, TalentTier.Red, 1);
            sim2.UnlockTalent(li2, LiShuwenTalents.GrandmasterFlow);
            var t2 = LiShuwenT.Of(li2);
            Assert.IsTrue(sim2.Apply(li2, Order.Cast(8, Vector2.Zero)));
            Assert.AreEqual(LiShuwenTStage.Walk, t2.Stage);
            Assert.IsTrue(sim2.Apply(li2, Order.Cast(4, Vector2.Zero))); // LiShuwenF (0 cast time)
            Assert.AreEqual(LiShuwenTStage.None, t2.Stage, "Casting another skill during Walk must cancel Walk synchronously");
            Assert.IsNull(LiShuwenTStanceModifier.Of(li2));
            Assert.Greater(t2.CooldownRemaining, 15f);
        }
    }
}
