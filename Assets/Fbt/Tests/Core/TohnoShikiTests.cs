using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class TohnoShikiTests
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

        static int SlotIdx(Unit unit, Ability ab) => unit.Abilities is System.Collections.Generic.IList<Ability> list ? list.IndexOf(ab) : -1;

        [Test]
        public void Loadout_WiresAllSlotsAndStanceLinks()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);

            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            Assert.AreEqual(0, slots[0], "Q slot -> TohnoShikiQ");
            Assert.AreEqual(1, slots[1], "W slot -> TohnoShikiW");
            Assert.AreEqual(2, slots[2], "E slot -> TohnoShikiE");
            Assert.AreEqual(3, slots[3], "D slot -> TohnoShikiD");
            Assert.AreEqual(-1, slots[4], "F slot empty");
            Assert.AreEqual(4, slots[5], "R slot -> TohnoShikiR");

            var tq = TohnoShikiQ.Of(shiki);
            var tw = TohnoShikiW.Of(shiki);
            var te = TohnoShikiE.Of(shiki);
            var td = TohnoShikiD.Of(shiki);
            var tr = TohnoShikiR.Of(shiki);
            var nq = NanayaQ.Of(shiki);
            var nw = NanayaW.Of(shiki);
            var ne = NanayaE.Of(shiki);

            Assert.IsNotNull(tq);
            Assert.IsNotNull(tw);
            Assert.IsNotNull(te);
            Assert.IsNotNull(td);
            Assert.IsNotNull(tr);
            Assert.IsNotNull(nq);
            Assert.IsNotNull(nw);
            Assert.IsNotNull(ne);

            Assert.AreSame(tq, nq.CastFrom);
            Assert.AreSame(tw, nw.CastFrom);
            Assert.AreSame(te, ne.CastFrom);
            Assert.AreSame(nq, tq.AltSlotAbility(sim, shiki));
            Assert.AreSame(tq, nq.AltSlotAbility(sim, shiki));
            Assert.AreSame(nw, tw.AltSlotAbility(sim, shiki));
            Assert.AreSame(ne, te.AltSlotAbility(sim, shiki));
        }

        [Test]
        public void D_SwapsQWERHidesR_AndPreservesIndependentCooldowns()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 340f);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);

            // Default Tohno stance
            Assert.IsFalse(TohnoShikiD.IsNanayaStance(shiki));
            Assert.IsInstanceOf<TohnoShikiQ>(sim.ActiveForm(shiki, slots[0]));
            Assert.IsInstanceOf<TohnoShikiW>(sim.ActiveForm(shiki, slots[1]));
            Assert.IsInstanceOf<TohnoShikiE>(sim.ActiveForm(shiki, slots[2]));
            Assert.IsTrue(sim.IsSlotVisible(shiki, slots[5]), "Tohno R must be visible in Tohno stance");

            // Issue move, then press D — instant toggle must not interrupt movement
            Assert.IsTrue(sim.Apply(shiki, Order.Move(new Vector2(600f, 0f))));
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(TohnoShikiD.IsNanayaStance(shiki));
            Assert.IsTrue(shiki.MoveTarget.HasValue, "Instant stance swap must not cancel move order");

            Assert.IsInstanceOf<NanayaQ>(sim.ActiveForm(shiki, slots[0]));
            Assert.IsInstanceOf<NanayaW>(sim.ActiveForm(shiki, slots[1]));
            Assert.IsInstanceOf<NanayaE>(sim.ActiveForm(shiki, slots[2]));
            Assert.IsFalse(sim.IsSlotVisible(shiki, slots[5]), "R slot must be hidden in Nanaya stance");
            Assert.IsFalse(sim.Apply(shiki, Order.Cast(slots[5], enemy.Position)), "Tohno R must not be castable in Nanaya stance");

            // Cast Nanaya Q -> Nanaya Q enters CD, Tohno Q remains ready
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(slots[0], enemy.Id, enemy.Position)));
            StepSeconds(sim, 0.55f); // Past 0.20 s cast + 0.50 s D cooldown
            var nq = NanayaQ.Of(shiki);
            var tq = TohnoShikiQ.Of(shiki);
            Assert.Greater(nq.CooldownRemaining, 1.0f);
            Assert.AreEqual(0f, tq.CooldownRemaining, 1e-4f);

            // Swap back to Tohno stance: Tohno Q is ready while Nanaya Q keeps cooling down
            float nqCdBefore = nq.CooldownRemaining;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsFalse(TohnoShikiD.IsNanayaStance(shiki));
            Assert.IsTrue(sim.IsSlotVisible(shiki, slots[5]));
            StepSeconds(sim, 1.0f);
            Assert.Less(nq.CooldownRemaining, nqCdBefore - 0.8f, "Swapped-out Nanaya Q cooldown must keep ticking");
        }

        [Test]
        public void Q_DashesForward_StopsOnEnemy_DealsDamageStunKnockbackAndSlashCue()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(360f, 0f), 2000f, 340f);
            var q = TohnoShikiQ.Of(shiki);
            float expectedDamage = q.RawDamage(shiki) * (1f - enemy.MagicResistance);

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(0, new Vector2(600f, 0f))));
            bool sawSlashCue = false;
            int totalTicks = TestTime.Ticks(0.60f);
            for (int i = 0; i < totalTicks; i++)
            {
                sim.Step();
                if (HasCue(sim, shiki.Id, 0, TohnoShikiQ.CueSlash)) sawSlashCue = true;
            }

            Assert.IsTrue(sawSlashCue, "Q must emit CueSlash when hitting the enemy");
            Assert.AreEqual(2000f - expectedDamage, enemy.Health, 1e-2f, "Enemy must take exact Agility-scaled Q magical damage");
            Assert.Greater(enemy.Position.X, 420f, "Enemy must be knocked forward along the dash direction");
            Assert.Less(shiki.Position.X, 400f, "StopOnHit dash must stop near contact instead of running full 650 u");
            Assert.IsTrue(enemy.IsStunned, "Hit enemy must still be stunned within 0.55 s stun window");
        }

        [Test]
        public void Q_ReachingMaxDistance_SlashesEnemyInFrontArc()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(760f, 0f), 2000f, 340f);
            var q = TohnoShikiQ.Of(shiki);
            float expectedDamage = q.RawDamage(shiki) * (1f - enemy.MagicResistance);

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(0, new Vector2(760f, 0f))));
            bool sawSlashCue = false;
            int totalTicks = TestTime.Ticks(0.65f);
            for (int i = 0; i < totalTicks; i++)
            {
                sim.Step();
                if (HasCue(sim, shiki.Id, 0, TohnoShikiQ.CueSlash)) sawSlashCue = true;
            }

            Assert.IsTrue(sawSlashCue, "Q must emit CueSlash at the end of a completed dash");
            Assert.AreEqual(q.DashDistance, shiki.Position.X, 5f);
            Assert.AreEqual(2000f - expectedDamage, enemy.Health, 1e-2f, "End-of-dash slash must hit enemies in front arc");
        }

        [Test]
        public void Q_BlockedByHigherLevelDefense_DealsNoDamageAndDoesNotFreeSlash()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(360f, 0f), 2000f, 340f);
            Simulation.Face(enemy, new Vector2(-1f, 0f), instant: true);
            sim.ApplyDefense(enemy, enemy, level: 2, duration: 2.0f, angle: 180f, ParryKind.None);

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(0, new Vector2(600f, 0f))));
            bool sawSlashCue = false;
            int totalTicks = TestTime.Ticks(0.60f);
            for (int i = 0; i < totalTicks; i++)
            {
                sim.Step();
                if (HasCue(sim, shiki.Id, 0, TohnoShikiQ.CueSlash)) sawSlashCue = true;
            }

            Assert.AreEqual(2000f, enemy.Health, 1e-3f, "LVL 2 frontal defense must block LVL 1 Tohno Q dash");
            Assert.IsFalse(sawSlashCue, "Blocked dash must not fire end-of-dash slash");
        }

        [Test]
        public void Q_StunDuringDash_InterruptsWithoutSlashing()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(520f, 0f), 2000f, 340f);

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(0, new Vector2(650f, 0f))));
            StepSeconds(sim, 0.22f);
            Assert.IsNotNull(shiki.Dash, "Shiki must be mid-dash");

            sim.ApplyModifier<StunModifier>(shiki, enemy, 0.8f);
            bool sawSlashCue = false;
            int totalTicks = TestTime.Ticks(0.35f);
            for (int i = 0; i < totalTicks; i++)
            {
                sim.Step();
                if (HasCue(sim, shiki.Id, 0, TohnoShikiQ.CueSlash)) sawSlashCue = true;
            }

            Assert.IsNull(shiki.Dash);
            Assert.IsFalse(sawSlashCue, "Stunned dash must not emit CueSlash");
            Assert.AreEqual(2000f, enemy.Health, 1e-3f);
        }

        [Test]
        public void TohnoW_DealsSevenFrontalSlashes_BlocksLvl1_AndCancelsOnStun()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(180f, 0f), 2000f, 340f);
            var w = TohnoShikiW.Of(shiki);
            float expectedTotal = w.RawTotalDamage(shiki) * (1f - enemy.MagicResistance);

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(1, new Vector2(200f, 0f))));
            int slashCues = 0, finalCues = 0;
            bool hadDefenseDuringFlurry = false;
            int totalTicks = TestTime.Ticks(0.95f);
            for (int i = 0; i < totalTicks; i++)
            {
                sim.Step();
                if (w.Active && shiki.FindModifier<DefenseModifier>() != null) hadDefenseDuringFlurry = true;
                slashCues += CountCueThisTick(sim, shiki.Id, 1, TohnoShikiW.CueSlash);
                finalCues += CountCueThisTick(sim, shiki.Id, 1, TohnoShikiW.CueFinalSlash);
            }

            Assert.IsTrue(hadDefenseDuringFlurry, "Tohno W must apply frontal DefenseModifier during flurry");
            Assert.IsFalse(w.Active, "Tohno W must finish cleanly after FlurryDuration");
            Assert.AreEqual(6, slashCues, "Tohno W must emit 6 regular slash cues");
            Assert.AreEqual(1, finalCues, "Tohno W must emit 1 final slash cue");
            Assert.AreEqual(2000f - expectedTotal, enemy.Health, 0.2f, "Enemy must take full 7-hit flurry damage");
            Assert.IsNull(shiki.FindModifier<DefenseModifier>(), "DefenseModifier must expire/clear after flurry ends");

            // Stun cancellation check
            var sim2 = new Simulation();
            var s2 = SpawnTohno(sim2, 0, Vector2.Zero);
            var e2 = sim2.Spawn(1, new Vector2(180f, 0f), 2000f, 340f);
            var w2 = TohnoShikiW.Of(s2);
            Assert.IsTrue(sim2.Apply(s2, Order.Cast(1, new Vector2(200f, 0f))));
            StepSeconds(sim2, 0.25f);
            Assert.IsTrue(w2.Active);
            sim2.ApplyModifier<StunModifier>(s2, e2, 0.8f);
            sim2.Step();
            Assert.IsFalse(w2.Active, "Stun must immediately cancel Tohno W");
            Assert.IsNull(s2.FindModifier<DefenseModifier>(), "Stun cancel must immediately strip Tohno W frontal block");
        }

        [Test]
        public void TohnoE_TargetedLaunchAndAerialSlam_HitsTwiceAndReturnsToGround()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(170f, 0f), 2000f, 340f);
            var e = TohnoShikiE.Of(shiki);
            Assert.LessOrEqual(e.CastRange, 200f, "Tohno E must remain a tight melee cast range (WC3 YY_D = 200)");
            float expectedTotal = e.RawTotalDamage(shiki) * (1f - enemy.MagicResistance);

            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(2, enemy.Id, enemy.Position)));
            float peakEnemyH = 0f, peakShikiH = 0f;
            bool sawLaunch = false, sawLeap = false, sawSlam = false, sawGroundImpact = false;
            int totalTicks = TestTime.Ticks(1.30f);
            for (int i = 0; i < totalTicks; i++)
            {
                sim.Step();
                peakEnemyH = System.Math.Max(peakEnemyH, sim.UnitHeight(enemy));
                peakShikiH = System.Math.Max(peakShikiH, sim.UnitHeight(shiki));
                if (HasCue(sim, shiki.Id, 2, TohnoShikiE.CueLaunch)) sawLaunch = true;
                if (HasCue(sim, shiki.Id, 2, TohnoShikiE.CueAirLeap)) sawLeap = true;
                if (HasCue(sim, shiki.Id, 2, TohnoShikiE.CueSlam)) sawSlam = true;
                if (HasCue(sim, shiki.Id, 2, TohnoShikiE.CueGroundImpact)) sawGroundImpact = true;
            }

            Assert.IsTrue(sawLaunch && sawLeap && sawSlam && sawGroundImpact, "Tohno E must emit Launch, AirLeap, Slam, and GroundImpact cues");
            Assert.Greater(peakEnemyH, 160f, "Enemy must be launched into the air");
            Assert.Greater(peakShikiH, 95f, "Shiki must leap up to the target's apex");
            Assert.AreEqual(2000f - expectedTotal, enemy.Health, 0.1f, "Enemy must take both launch and slam damage");
            Assert.AreEqual(TohnoEPhase.None, e.Phase);
            Assert.AreEqual(0f, sim.UnitHeight(shiki), 1e-2f, "Shiki must land back on the ground");
            Assert.AreEqual(0f, sim.UnitHeight(enemy), 1e-2f, "Enemy must be slammed back to the ground");
        }

        [Test]
        public void TohnoE_RespectsEqualDefenseAndMidAirStunSafety()
        {
            // Out-of-range enemy at 320 u must make Tohno walk in instead of starting cast immediately
            var simRange = new Simulation();
            var sRange = SpawnTohno(simRange, 0, Vector2.Zero);
            var farEnemy = simRange.Spawn(1, new Vector2(320f, 0f), 2000f, 340f);
            Assert.IsTrue(simRange.Apply(sRange, Order.CastOn(2, farEnemy.Id, farEnemy.Position)));
            simRange.Step();
            Assert.IsNull(sRange.Casting, "Tohno E must not cast from 320 u away");

            // Blocked by equal LVL 2 shield -> no damage, no launch
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(170f, 0f), 2000f, 340f);
            Simulation.Face(enemy, new Vector2(-1f, 0f), instant: true);
            sim.ApplyDefense(enemy, enemy, level: 2, duration: 2.0f, angle: 180f, ParryKind.None);

            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(2, enemy.Id, enemy.Position)));
            StepSeconds(sim, 0.50f);
            Assert.AreEqual(2000f, enemy.Health, 1e-3f);
            Assert.AreEqual(TohnoEPhase.None, TohnoShikiE.Of(shiki).Phase);

            // Stunned mid-air -> transitions to non-blocking interrupted fall and lands cleanly
            var sim2 = new Simulation();
            var s2 = SpawnTohno(sim2, 0, Vector2.Zero);
            var e2 = sim2.Spawn(1, new Vector2(170f, 0f), 2000f, 340f);
            var ally3 = sim2.Spawn(1, new Vector2(500f, 0f), 2000f, 340f);
            var te2 = TohnoShikiE.Of(s2);

            Assert.IsTrue(sim2.Apply(s2, Order.CastOn(2, e2.Id, e2.Position)));
            StepSeconds(sim2, 0.56f); // Into AirWindup (0.16 cast + 0.34 peak wait = 0.50 s)
            Assert.AreEqual(TohnoEPhase.AirWindup, te2.Phase);
            Assert.Greater(sim2.UnitHeight(s2), 95f);

            sim2.ApplyModifier<StunModifier>(s2, ally3, 0.6f);
            sim2.Step();
            Assert.AreEqual(TohnoEPhase.Falling, te2.Phase);
            Assert.IsTrue(te2.InterruptedFall);
            StepSeconds(sim2, 0.35f);
            Assert.AreEqual(TohnoEPhase.None, te2.Phase);
            Assert.AreEqual(0f, sim2.UnitHeight(s2), 1e-2f, "Interrupted mid-air caster must smoothly drop to ground");
        }

        [Test]
        public void TohnoR_SlowsNearby_LeapsAndDelivers17Slashes()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(420f, 0f), 2000f, 340f);
            var r = TohnoShikiR.Of(shiki);
            float expectedTotal = r.RawTotalDamage(shiki) * (1f - enemy.MagicResistance);

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(4, new Vector2(700f, 0f))));
            Assert.AreEqual(TohnoRPhase.Windup, r.Phase);
            var slow = enemy.FindModifier<TohnoShikiRSlowModifier>();
            Assert.IsNotNull(slow, "Tohno R must slow nearby enemies on cast");
            Assert.AreEqual(80f, slow.SlowPercent, 1e-3f);

            float peakH = 0f;
            bool sawDirectOnly = false, sawHitLand = false, sawFinish = false;
            int slashTicks = 0;
            int totalTicks = TestTime.Ticks(2.40f);
            for (int i = 0; i < totalTicks; i++)
            {
                sim.Step();
                peakH = System.Math.Max(peakH, sim.UnitHeight(shiki));
                if (r.Phase == TohnoRPhase.Leaping && shiki.IsDirectOnly) sawDirectOnly = true;
                if (HasCue(sim, shiki.Id, 4, TohnoShikiR.CueHitLand)) sawHitLand = true;
                if (HasCue(sim, shiki.Id, 4, TohnoShikiR.CueFinish)) sawFinish = true;
                slashTicks += CountCueThisTick(sim, shiki.Id, 4, TohnoShikiR.CueSlashTick);
            }

            Assert.Greater(peakH, 100f, "Tohno R must leap through the air");
            Assert.IsTrue(sawDirectOnly, "Tohno R leap must grant IsDirectOnly immunity to non-targeted skills");
            Assert.IsTrue(sawHitLand && sawFinish);
            Assert.AreEqual(17, slashTicks, "Tohno R must deliver exactly 17 slashes");
            Assert.Greater(shiki.Position.X, enemy.Position.X + 220f, "Shiki must flash through the struck enemy");
            Assert.AreEqual(2000f - expectedTotal, enemy.Health, 0.3f, "Enemy must take full 17-slash magical damage");
            Assert.AreEqual(TohnoRPhase.None, r.Phase);
        }

        [Test]
        public void TohnoR_Misses_EntersMissRecoveryAndLands()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var r = TohnoShikiR.Of(shiki);

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(4, new Vector2(750f, 0f))));
            bool sawMiss = false;
            int totalTicks = TestTime.Ticks(3.10f);
            for (int i = 0; i < totalTicks; i++)
            {
                sim.Step();
                if (HasCue(sim, shiki.Id, 4, TohnoShikiR.CueMissLand)) sawMiss = true;
            }

            Assert.IsTrue(sawMiss, "Empty leap must emit CueMissLand");
            Assert.AreEqual(750f, shiki.Position.X, 10f);
            Assert.AreEqual(TohnoRPhase.None, r.Phase);
            Assert.AreEqual(0f, sim.UnitHeight(shiki), 1e-2f);
        }

        [Test]
        public void NanayaQ_TargetedHomingDash_StrikesAndPassesThroughBehindTarget()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(450f, 0f), 2000f, 340f);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var nq = NanayaQ.Of(shiki);
            float expectedDmg = nq.RawDamage(shiki) * (1f - enemy.MagicResistance);

            // Switch to Nanaya stance and cast targeted Q
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(slots[0], enemy.Id, enemy.Position)));

            bool sawHitCue = false;
            int nqIdx = SlotIdx(shiki, nq);
            int totalTicks = TestTime.Ticks(0.75f);
            for (int i = 0; i < totalTicks; i++)
            {
                sim.Step();
                if (HasCue(sim, shiki.Id, nqIdx, NanayaQ.CueHit)) sawHitCue = true;
            }

            Assert.IsTrue(sawHitCue, "Nanaya Q must emit CueHit");
            Assert.AreEqual(2000f - expectedDmg, enemy.Health, 0.1f);
            Assert.Greater(shiki.Position.X, enemy.Position.X + 180f, "Nanaya Q must pass straight through behind target");
            Assert.IsTrue(enemy.IsStunned, "Struck enemy must be stunned");
            Assert.IsFalse(nq.PassThroughActive);
        }

        [Test]
        public void NanayaW_BackflipsThrowsKnife_TeleportsBehindAndPiercesMultipleEnemies()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy1 = sim.Spawn(1, new Vector2(360f, 0f), 2000f, 340f);
            // Offset outside LVL 1 knife hit reach (105 + 24 hull = 129 u) but inside LVL 2 pass-through reach (135 + 24 = 159 u).
            var enemy2 = sim.Spawn(1, new Vector2(120f, 144f), 2000f, 340f);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var nw = NanayaW.Of(shiki);
            int nwIdx = SlotIdx(shiki, nw);
            float expectedDmg = nw.RawPassDamage(shiki) * (1f - enemy1.MagicResistance);

            // Switch to Nanaya stance and cast W aiming right (+X) -> backflips left (-X), throws knife right (+X)
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[1], new Vector2(600f, 0f))));

            bool sawBackflipDirectOnly = false, sawThrow = false, sawTeleport = false, sawPassDash = false;
            float minShikiX = 0f;
            float peakBackflipH = 0f;
            int totalTicks = TestTime.Ticks(1.90f);
            for (int i = 0; i < totalTicks; i++)
            {
                sim.Step();
                if (shiki.Position.X < minShikiX) minShikiX = shiki.Position.X;
                if (nw.Phase == NanayaWPhase.Backflip)
                {
                    if (shiki.IsDirectOnly) sawBackflipDirectOnly = true;
                    peakBackflipH = System.Math.Max(peakBackflipH, sim.UnitHeight(shiki));
                }
                if (HasCue(sim, shiki.Id, nwIdx, NanayaW.CueThrowKnife)) sawThrow = true;
                if (HasCue(sim, shiki.Id, nwIdx, NanayaW.CueTeleport)) sawTeleport = true;
                if (HasCue(sim, shiki.Id, nwIdx, NanayaW.CuePassDash)) sawPassDash = true;
            }

            Assert.Less(minShikiX, -380f, "Nanaya W must leap backward away from aim point");
            Assert.Greater(peakBackflipH, 40f, "Nanaya W backflip somersault must arc cleanly off the ground");
            Assert.IsTrue(sawBackflipDirectOnly, "Nanaya W backflip must grant IsDirectOnly");
            Assert.IsTrue(sawThrow, "Nanaya W must throw knife during backflip");
            Assert.IsTrue(sawTeleport, "Knife hit must teleport Nanaya behind struck enemy");
            Assert.IsTrue(sawPassDash, "Nanaya W must launch pass-through dash after stalk pause");
            // Knife hits enemy1 at X=450, teleports behind to X=600, then dashes left through BOTH enemy1 and enemy2!
            Assert.AreEqual(2000f - expectedDmg, enemy1.Health, 0.2f, "Primary knife target must take full pass-through damage");
            Assert.AreEqual(2000f - expectedDmg, enemy2.Health, 0.2f, "Second enemy in return path must also be pierced");
            Assert.AreEqual(NanayaWPhase.None, nw.Phase);

            // Verify blocked knife does NOT teleport Nanaya
            var sim2 = new Simulation();
            var s2 = SpawnTohno(sim2, 0, Vector2.Zero);
            var e2 = sim2.Spawn(1, new Vector2(360f, 0f), 2000f, 340f);
            Simulation.Face(e2, new Vector2(-1f, 0f), instant: true);
            sim2.ApplyDefense(e2, e2, level: 2, duration: 2.0f, angle: 180f, ParryKind.None);
            Assert.IsTrue(sim2.Apply(s2, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(sim2.Apply(s2, Order.Cast(slots[1], new Vector2(600f, 0f))));
            StepSeconds(sim2, 1.30f);
            Assert.Less(s2.Position.X, -420f, "Blocked knife must not teleport Nanaya");
            Assert.AreEqual(2000f, e2.Health, 1e-3f);
        }

        [Test]
        public void NanayaE_DashPlusWave1AndWave2SlidingFlurry_HitsAndTriggersAtMaxDistance()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(360f, 0f), 2000f, 340f);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var ne = NanayaE.Of(shiki);
            int neIdx = SlotIdx(shiki, ne);
            float expectedTotal = (ne.RawWave1Damage(shiki) + ne.RawWave2TotalDamage(shiki)) * (1f - enemy.MagicResistance);

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[2], new Vector2(650f, 0f))));

            bool sawWave1 = false, sawWave2Start = false, sawWave2Finish = false, sawLvl2Defense = false;
            int wave2Ticks = 0;
            int totalTicks = TestTime.Ticks(1.50f);
            for (int i = 0; i < totalTicks; i++)
            {
                sim.Step();
                if (ne.Phase == NanayaEPhase.Wave2Slide && shiki.FindModifier<DefenseModifier>()?.Level >= 2)
                    sawLvl2Defense = true;
                if (HasCue(sim, shiki.Id, neIdx, NanayaE.CueWave1)) sawWave1 = true;
                if (HasCue(sim, shiki.Id, neIdx, NanayaE.CueWave2Start)) sawWave2Start = true;
                if (HasCue(sim, shiki.Id, neIdx, NanayaE.CueWave2Finish)) sawWave2Finish = true;
                wave2Ticks += CountCueThisTick(sim, shiki.Id, neIdx, NanayaE.CueWave2Tick);
            }

            Assert.IsTrue(sawWave1 && sawWave2Start && sawWave2Finish, "Nanaya E must run Wave 1 + Wave 2 start & finish");
            Assert.AreEqual(7, wave2Ticks, "Wave 2 must emit 7 intermediate cues + 1 finish cue = 8 hits");
            Assert.IsTrue(sawLvl2Defense, "Wave 2 slide must grant LVL 2 frontal defense");
            Assert.Greater(shiki.Position.X, 480f, "Shiki must slide forward during Wave 2");
            Assert.AreEqual(2000f - expectedTotal, enemy.Health, 0.5f, "Enemy must take Wave 1 + all 8 Wave 2 hits");
            Assert.AreEqual(NanayaEPhase.None, ne.Phase);
            Assert.IsNull(shiki.FindModifier<DefenseModifier>());

            // Also triggers Wave 1 + Wave 2 when reaching full dash distance without dash contact
            var sim2 = new Simulation();
            var s2 = SpawnTohno(sim2, 0, Vector2.Zero);
            var ne2 = NanayaE.Of(s2);
            int ne2Idx = SlotIdx(s2, ne2);
            Assert.IsTrue(sim2.Apply(s2, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(sim2.Apply(s2, Order.Cast(slots[2], new Vector2(650f, 0f))));
            bool sawEmptyWave2 = false;
            int t2 = TestTime.Ticks(1.50f);
            for (int i = 0; i < t2; i++)
            {
                sim2.Step();
                if (HasCue(sim2, s2.Id, ne2Idx, NanayaE.CueWave2Finish)) sawEmptyWave2 = true;
            }
            Assert.IsTrue(sawEmptyWave2, "Nanaya E must still run Wave 1 + Wave 2 after reaching full dash distance");
            Assert.Greater(s2.Position.X, 880f, "560 dash + 360 slide must advance past 880 u");
        }

        [Test]
        public void SnapshotRoundTrip_MidExecutionAcrossStancesMatchesAuthoritativeServer()
        {
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);

            // 1. Tohno E mid-AirWindup
            var sE = new Simulation();
            var uE = SpawnTohno(sE, 0, Vector2.Zero);
            var tE = sE.Spawn(1, new Vector2(170f, 0f), 2000f, 340f);
            Assert.IsTrue(sE.Apply(uE, Order.CastOn(slots[2], tE.Id, tE.Position)));
            StepSeconds(sE, 0.56f);
            Assert.AreEqual(TohnoEPhase.AirWindup, TohnoShikiE.Of(uE).Phase);
            var cE = CloneSnapshot(sE);
            StepSeconds(sE, 0.70f);
            StepSeconds(cE, 0.70f);
            Assert.AreEqual(sE.Units[0].Position.X, cE.Units[0].Position.X, 1e-2f);
            Assert.AreEqual(sE.Units[1].Health, cE.Units[1].Health, 1e-2f);

            // 2. Tohno R mid-Slashing + TohnoShikiRSlowModifier active
            var sR = new Simulation();
            var uR = SpawnTohno(sR, 0, Vector2.Zero);
            var tR = sR.Spawn(1, new Vector2(360f, 0f), 2000f, 340f);
            Assert.IsTrue(sR.Apply(uR, Order.Cast(slots[5], new Vector2(700f, 0f))));
            StepSeconds(sR, 1.15f); // 0.66 windup + ~0.34 leap to hit enemy at 360 -> mid-Slashing
            Assert.AreEqual(TohnoRPhase.Slashing, TohnoShikiR.Of(uR).Phase);
            var cR = CloneSnapshot(sR);
            StepSeconds(sR, 0.70f);
            StepSeconds(cR, 0.70f);
            Assert.AreEqual(sR.Units[1].Health, cR.Units[1].Health, 1e-2f);
            Assert.AreEqual(sR.Units[0].Position.X, cR.Units[0].Position.X, 1e-2f);

            // 3. Nanaya stance + Nanaya E mid-Wave2Slide
            var sN = new Simulation();
            var uN = SpawnTohno(sN, 0, Vector2.Zero);
            var tN = sN.Spawn(1, new Vector2(340f, 0f), 2000f, 340f);
            Assert.IsTrue(sN.Apply(uN, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(sN.Apply(uN, Order.Cast(slots[2], new Vector2(650f, 0f))));
            StepSeconds(sN, 0.72f);
            Assert.IsTrue(TohnoShikiD.IsNanayaStance(uN));
            Assert.AreEqual(NanayaEPhase.Wave2Slide, NanayaE.Of(uN).Phase);
            var cN = CloneSnapshot(sN);
            Assert.IsTrue(TohnoShikiD.IsNanayaStance(cN.Units[0]));
            StepSeconds(sN, 0.70f);
            StepSeconds(cN, 0.70f);
            Assert.AreEqual(sN.Units[0].Position.X, cN.Units[0].Position.X, 1e-2f);
            Assert.AreEqual(sN.Units[1].Health, cN.Units[1].Health, 1e-2f);
        }
    }
}
