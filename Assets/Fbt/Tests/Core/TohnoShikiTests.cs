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
            Assert.AreEqual(5, slots[4], "F slot -> SatsujinkiF (hidden until Satsujinki)");
            Assert.AreEqual(4, slots[5], "R slot -> TohnoShikiR");
            Assert.AreEqual(10, slots[7], "G slot -> TohnoShikiCombo");

            var tq = TohnoShikiQ.Of(shiki);
            var tw = TohnoShikiW.Of(shiki);
            var te = TohnoShikiE.Of(shiki);
            var td = TohnoShikiD.Of(shiki);
            var tr = TohnoShikiR.Of(shiki);
            var sf = SatsujinkiF.Of(shiki);
            var nq = NanayaQ.Of(shiki);
            var nw = NanayaW.Of(shiki);
            var ne = NanayaE.Of(shiki);
            var nr = NanayaR.Of(shiki);
            var tg = TohnoShikiCombo.Of(shiki);
            var ng = NanayaCombo.Of(shiki);
            var nf = NanayaF.Of(shiki);

            Assert.AreEqual(19, shiki.Abilities.Count, "Tohno Shiki loadout must have 19 abilities (incl. NanayaF + RouteQ/W + Q2/E2 + TrueTohnoCombo + PureNanayaCombo)");
            Assert.IsNotNull(TrueTohnoCombo.Of(shiki));
            Assert.IsNotNull(PureNanayaCombo.Of(shiki));
            Assert.IsNotNull(NanayaQ2.Of(shiki));
            Assert.IsNotNull(NanayaE2.Of(shiki));
            Assert.IsNotNull(tq);
            Assert.IsNotNull(tw);
            Assert.IsNotNull(te);
            Assert.IsNotNull(td);
            Assert.IsNotNull(tr);
            Assert.IsNotNull(sf);
            Assert.IsNotNull(nq);
            Assert.IsNotNull(nw);
            Assert.IsNotNull(ne);
            Assert.IsNotNull(nr);
            Assert.IsNotNull(tg);
            Assert.IsNotNull(ng);
            Assert.IsNotNull(nf);
            Assert.IsNotNull(nf.RouteQ);
            Assert.IsNotNull(nf.RouteW);
            Assert.IsTrue(tg.IsCombo);
            Assert.IsTrue(ng.IsCombo);
            Assert.IsFalse(sim.IsSlotVisible(shiki, slots[4]), "SatsujinkiF slot must be hidden before evolving to Satsujinki");

            Assert.AreSame(tq, nq.CastFrom);
            Assert.AreSame(tw, nw.CastFrom);
            Assert.AreSame(te, ne.CastFrom);
            Assert.AreSame(tr, nr.CastFrom);
            Assert.AreSame(tg, ng.CastFrom);
            Assert.AreSame(sf, nf.CastFrom);
            Assert.AreSame(tq, nf.RouteQ.CastFrom);
            Assert.AreSame(tw, nf.RouteW.CastFrom);
            Assert.AreSame(nq, tq.AltSlotAbility(sim, shiki));
            Assert.AreSame(tq, nq.AltSlotAbility(sim, shiki));
            Assert.AreSame(nw, tw.AltSlotAbility(sim, shiki));
            Assert.AreSame(ne, te.AltSlotAbility(sim, shiki));
            Assert.AreSame(nr, tr.AltSlotAbility(sim, shiki));
            Assert.AreSame(tr, nr.AltSlotAbility(sim, shiki));
            Assert.IsNull(sf.AltSlotAbility(sim, shiki), "SatsujinkiF and PureNanaya-only NanayaF are mutually exclusive evolutions");
            Assert.IsNull(nf.AltSlotAbility(sim, shiki));
            Assert.AreSame(ng, tg.AltSlotAbility(sim, shiki));
            Assert.AreSame(tg, ng.AltSlotAbility(sim, shiki));
        }

        [Test]
        public void D_SwapsQWER_AndPreservesIndependentCooldowns()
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
            Assert.IsInstanceOf<TohnoShikiR>(sim.ActiveForm(shiki, slots[5]));
            Assert.IsTrue(sim.IsSlotVisible(shiki, slots[5]), "Tohno R must be visible in Tohno stance");

            // Issue move, then press D — instant toggle must not interrupt movement
            Assert.IsTrue(sim.Apply(shiki, Order.Move(new Vector2(600f, 0f))));
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(TohnoShikiD.IsNanayaStance(shiki));
            Assert.IsTrue(shiki.MoveTarget.HasValue, "Instant stance swap must not cancel move order");

            Assert.IsInstanceOf<NanayaQ>(sim.ActiveForm(shiki, slots[0]));
            Assert.IsInstanceOf<NanayaW>(sim.ActiveForm(shiki, slots[1]));
            Assert.IsInstanceOf<NanayaE>(sim.ActiveForm(shiki, slots[2]));
            Assert.IsInstanceOf<NanayaR>(sim.ActiveForm(shiki, slots[5]));
            Assert.IsTrue(sim.IsSlotVisible(shiki, slots[5]), "Nanaya R must be visible in Nanaya stance");

            // Cast Nanaya Q -> Nanaya Q enters CD, Tohno Q remains ready
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(slots[0], enemy.Id, enemy.Position)));
            StepSeconds(sim, 0.55f); // Past 0.20 s cast + 0.50 s D cooldown
            var nq = NanayaQ.Of(shiki);
            var tq = TohnoShikiQ.Of(shiki);
            Assert.Greater(nq.CooldownRemaining, 1.0f);
            Assert.AreEqual(0f, tq.CooldownRemaining, 1e-4f);

            // Cast Nanaya R -> Nanaya R enters CD, Tohno R remains independently ready
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[5], new Vector2(0f, 600f))));
            StepSeconds(sim, 0.90f);
            var nr = NanayaR.Of(shiki);
            var tr = TohnoShikiR.Of(shiki);
            Assert.Greater(nr.CooldownRemaining, 20.0f);
            Assert.AreEqual(0f, tr.CooldownRemaining, 1e-4f);

            // Swap back to Tohno stance: Tohno Q & R are ready while Nanaya Q & R keep cooling down
            float nqCdBefore = nq.CooldownRemaining;
            float nrCdBefore = nr.CooldownRemaining;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsFalse(TohnoShikiD.IsNanayaStance(shiki));
            Assert.IsTrue(sim.IsSlotVisible(shiki, slots[5]));
            Assert.IsInstanceOf<TohnoShikiR>(sim.ActiveForm(shiki, slots[5]));
            StepSeconds(sim, 1.0f);
            Assert.Less(nq.CooldownRemaining, nqCdBefore - 0.8f, "Swapped-out Nanaya Q cooldown must keep ticking");
            Assert.Less(nr.CooldownRemaining, nrCdBefore - 0.8f, "Swapped-out Nanaya R cooldown must keep ticking");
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
            var enemy = sim.Spawn(1, new Vector2(115f, 0f), 2000f, 340f);
            var e = TohnoShikiE.Of(shiki);
            Assert.LessOrEqual(e.CastRange, 140f, "Tohno E must remain a point-blank melee cast range (WC3 YY_D = 200 * 0.65 = 130)");
            float expectedTotal = e.RawTotalDamage(shiki) * (1f - enemy.MagicResistance);

            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(2, enemy.Id, enemy.Position)));
            StepSeconds(sim, 0.14f); // Past 0.10 s cast -> inside delayed LaunchWindup before launch damage lands
            Assert.AreEqual(TohnoEPhase.LaunchWindup, e.Phase, "Tohno E must enter LaunchWindup after its 0.10 s cast");
            Assert.AreEqual(2000f, enemy.Health, 1e-3f, "Launch damage must not land immediately on cast end");

            float peakEnemyH = 0f, peakShikiH = 0f;
            bool sawLaunch = false, sawLeap = false, sawSlam = false, sawGroundImpact = false;
            int totalTicks = TestTime.Ticks(1.50f);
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
            // Out-of-range enemy at 185 u must make Tohno walk in instead of starting cast immediately
            var simRange = new Simulation();
            var sRange = SpawnTohno(simRange, 0, Vector2.Zero);
            var farEnemy = simRange.Spawn(1, new Vector2(185f, 0f), 2000f, 340f);
            Assert.IsTrue(simRange.Apply(sRange, Order.CastOn(2, farEnemy.Id, farEnemy.Position)));
            simRange.Step();
            Assert.IsNull(sRange.Casting, "Tohno E must not cast from 185 u away");

            // Blocked by equal LVL 2 shield -> no damage, no launch
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(115f, 0f), 2000f, 340f);
            Simulation.Face(enemy, new Vector2(-1f, 0f), instant: true);
            sim.ApplyDefense(enemy, enemy, level: 2, duration: 2.0f, angle: 180f, ParryKind.None);

            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(2, enemy.Id, enemy.Position)));
            StepSeconds(sim, 0.50f);
            Assert.AreEqual(2000f, enemy.Health, 1e-3f);
            Assert.AreEqual(TohnoEPhase.None, TohnoShikiE.Of(shiki).Phase);

            // Stunned mid-air -> transitions to non-blocking interrupted fall and lands cleanly
            var sim2 = new Simulation();
            var s2 = SpawnTohno(sim2, 0, Vector2.Zero);
            var e2 = sim2.Spawn(1, new Vector2(115f, 0f), 2000f, 340f);
            var ally3 = sim2.Spawn(1, new Vector2(500f, 0f), 2000f, 340f);
            var te2 = TohnoShikiE.Of(s2);

            Assert.IsTrue(sim2.Apply(s2, Order.CastOn(2, e2.Id, e2.Position)));
            StepSeconds(sim2, 0.74f); // Into AirWindup (0.10 cast + 0.26 launch windup + 0.34 peak wait = 0.70 s)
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

            bool sawBackflipDirectOnly = false, sawThrow = false, sawKnifeHit = false, sawKnifeMiss = false, sawTeleport = false, sawPassDash = false;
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
                if (HasCue(sim, shiki.Id, nwIdx, NanayaW.CueKnifeHit)) sawKnifeHit = true;
                if (HasCue(sim, shiki.Id, nwIdx, NanayaW.CueKnifeMiss)) sawKnifeMiss = true;
                if (HasCue(sim, shiki.Id, nwIdx, NanayaW.CueTeleport)) sawTeleport = true;
                if (HasCue(sim, shiki.Id, nwIdx, NanayaW.CuePassDash)) sawPassDash = true;
            }

            Assert.Less(minShikiX, -380f, "Nanaya W must leap backward away from aim point");
            Assert.Greater(peakBackflipH, 40f, "Nanaya W backflip somersault must arc cleanly off the ground");
            Assert.IsTrue(sawBackflipDirectOnly, "Nanaya W backflip must grant IsDirectOnly");
            Assert.IsTrue(sawThrow, "Nanaya W must throw knife during backflip");
            Assert.IsTrue(sawKnifeHit, "Knife hit must emit CueKnifeHit at victim position");
            Assert.IsFalse(sawKnifeMiss, "Knife hit must not emit CueKnifeMiss");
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
        public void NanayaR_ThrowsKnife_TeleportsInFront_Holds094s_FinishesAndStepsBack()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(520f, 0f), 2000f, 340f);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var nr = NanayaR.Of(shiki);
            int nrIdx = SlotIdx(shiki, nr);
            float expectedKnife = nr.RawKnifeDamage(shiki) * (1f - enemy.MagicResistance);
            float expectedTotal = nr.RawTotalDamage(shiki) * (1f - enemy.MagicResistance);

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[5], new Vector2(700f, 0f))));

            // 0.36 s cast windup -> knife flies while caster is locked in KnifeFlight
            bool sawThrow = false, sawKnifeHit = false, sawTeleportHold = false, sawFinisher = false;
            int windupTicks = TestTime.Ticks(0.40f);
            for (int i = 0; i < windupTicks; i++)
            {
                sim.Step();
                if (HasCue(sim, shiki.Id, nrIdx, NanayaR.CueThrowKnife)) sawThrow = true;
            }
            Assert.IsTrue(sawThrow, "Cast completion must emit CueThrowKnife");
            Assert.AreEqual(NanayaRPhase.KnifeFlight, nr.Phase, "Caster must be locked in KnifeFlight while knife travels");
            sim.Apply(shiki, Order.Move(new Vector2(-200f, 0f)));
            sim.Step();
            Assert.AreEqual(0f, shiki.Position.X, 1e-3f, "Caster must remain locked in place during KnifeFlight");

            // Advance to knife impact + teleport into Hold
            int hitTicks = TestTime.Ticks(0.40f);
            for (int i = 0; i < hitTicks; i++)
            {
                sim.Step();
                if (HasCue(sim, shiki.Id, nrIdx, NanayaR.CueKnifeHit)) sawKnifeHit = true;
                if (HasCue(sim, shiki.Id, nrIdx, NanayaR.CueTeleportHold)) sawTeleportHold = true;
                if (nr.Phase == NanayaRPhase.Hold) break;
            }

            Assert.IsTrue(sawKnifeHit && sawTeleportHold, "Knife hit must emit CueKnifeHit and CueTeleportHold");
            Assert.AreEqual(NanayaRPhase.Hold, nr.Phase, "Knife hit must transition caster into 0.94 s Hold");
            Assert.AreEqual(enemy.Position.X - nr.TeleportFrontDistance, shiki.Position.X, 4f, "Caster must stand directly in front of target on approach side");
            Assert.AreEqual(2000f - expectedKnife, enemy.Health, 0.2f, "Knife hit must deal initial magical damage before finisher");
            Assert.IsTrue(enemy.IsStunned, "Knife hit must stun target for 1.50 s");

            // Halfway through 0.94 s hold: finisher must NOT have landed yet
            StepSeconds(sim, 0.50f);
            Assert.AreEqual(NanayaRPhase.Hold, nr.Phase);
            Assert.AreEqual(2000f - expectedKnife, enemy.Health, 0.2f);

            // Complete 0.94 s hold -> finisher lands, steps back 165 u, applies 0.14 s recovery lock
            int finTicks = TestTime.Ticks(0.55f);
            for (int i = 0; i < finTicks; i++)
            {
                sim.Step();
                if (HasCue(sim, shiki.Id, nrIdx, NanayaR.CueFinisher))
                {
                    sawFinisher = true;
                    break;
                }
            }

            Assert.IsTrue(sawFinisher, "Hold completion must emit CueFinisher");
            Assert.AreEqual(NanayaRPhase.None, nr.Phase);
            Assert.AreEqual(2000f - expectedTotal, enemy.Health, 0.3f, "Finisher must deal full Agility-scaled magical damage");
            Assert.AreEqual(enemy.Position.X - nr.FinisherBackDistance, shiki.Position.X, 5f, "Finisher must step Nanaya back 165 u along approach axis");
            Assert.GreaterOrEqual(shiki.LockRemaining, nr.PostFinisherLock - Simulation.TickDt * 2f, "Finisher must apply post-recovery lock");
        }

        [Test]
        public void NanayaR_MissBlockedParriedAndInterruptedHold_CleanlyUnlocksAndRespectsDefenses()
        {
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);

            // 1. Miss unlocks caster cleanly and emits CueKnifeMiss
            var simMiss = new Simulation();
            var sMiss = SpawnTohno(simMiss, 0, Vector2.Zero);
            var nrMiss = NanayaR.Of(sMiss);
            int nrMissIdx = SlotIdx(sMiss, nrMiss);
            Assert.IsTrue(simMiss.Apply(sMiss, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(simMiss.Apply(sMiss, Order.Cast(slots[5], new Vector2(800f, 0f))));
            bool sawMiss = false;
            int missTicks = TestTime.Ticks(1.10f);
            for (int i = 0; i < missTicks; i++)
            {
                simMiss.Step();
                if (HasCue(simMiss, sMiss.Id, nrMissIdx, NanayaR.CueKnifeMiss)) sawMiss = true;
            }
            Assert.IsTrue(sawMiss, "Missed knife must emit CueKnifeMiss");
            Assert.AreEqual(NanayaRPhase.None, nrMiss.Phase, "Missed knife must unlock caster");

            // 2. Blocked by LVL 2 frontal defense -> no damage, no teleport, unlocks cleanly
            var simBlock = new Simulation();
            var sBlock = SpawnTohno(simBlock, 0, Vector2.Zero);
            var eBlock = simBlock.Spawn(1, new Vector2(360f, 0f), 2000f, 340f);
            Simulation.Face(eBlock, new Vector2(-1f, 0f), instant: true);
            simBlock.ApplyDefense(eBlock, eBlock, level: 2, duration: 2.0f, angle: 180f, ParryKind.None);
            Assert.IsTrue(simBlock.Apply(sBlock, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(simBlock.Apply(sBlock, Order.Cast(slots[5], eBlock.Position)));
            StepSeconds(simBlock, 0.85f);
            Assert.AreEqual(2000f, eBlock.Health, 1e-3f, "LVL 2 shield must block LVL 1 knife");
            Assert.AreEqual(0f, sBlock.Position.X, 1e-2f, "Blocked knife must not teleport Nanaya");
            Assert.AreEqual(NanayaRPhase.None, NanayaR.Of(sBlock).Phase);

            // 3. Parried knife unlocks Nanaya immediately (never stays frozen while reflected knife flies back)
            var simParry = new Simulation();
            var sParry = SpawnTohno(simParry, 0, Vector2.Zero);
            var eParry = simParry.Spawn(1, new Vector2(320f, 0f), 2000f, 340f);
            Simulation.Face(eParry, new Vector2(-1f, 0f), instant: true);
            simParry.ApplyDefense(eParry, eParry, level: 2, duration: 2.0f, angle: 180f, ParryKind.Reflect);
            Assert.IsTrue(simParry.Apply(sParry, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(simParry.Apply(sParry, Order.Cast(slots[5], eParry.Position)));
            StepSeconds(simParry, 0.50f);
            Assert.AreEqual(NanayaRPhase.None, NanayaR.Of(sParry).Phase, "Parried knife must unlock Nanaya immediately");

            // 4. Stun on Nanaya during Hold aborts finisher
            var simStun = new Simulation();
            var sStun = SpawnTohno(simStun, 0, Vector2.Zero);
            var eStun = simStun.Spawn(1, new Vector2(360f, 0f), 2000f, 340f);
            var ally = simStun.Spawn(1, new Vector2(600f, 0f), 2000f, 340f);
            var nrStun = NanayaR.Of(sStun);
            Assert.IsTrue(simStun.Apply(sStun, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(simStun.Apply(sStun, Order.Cast(slots[5], eStun.Position)));
            StepSeconds(simStun, 0.75f);
            Assert.AreEqual(NanayaRPhase.Hold, nrStun.Phase);
            float hpAfterKnife = eStun.Health;
            simStun.ApplyModifier<StunModifier>(sStun, ally, 0.6f);
            StepSeconds(simStun, 0.90f);
            Assert.AreEqual(NanayaRPhase.None, nrStun.Phase);
            Assert.AreEqual(hpAfterKnife, eStun.Health, 1e-2f, "Stunned hold must never fire finisher");

            // 5. Target blinking out of hold reach aborts finisher cleanly
            var simBlink = new Simulation();
            var sBlink = SpawnTohno(simBlink, 0, Vector2.Zero);
            var eBlink = simBlink.Spawn(1, new Vector2(360f, 0f), 2000f, 340f);
            var nrBlink = NanayaR.Of(sBlink);
            Assert.IsTrue(simBlink.Apply(sBlink, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(simBlink.Apply(sBlink, Order.Cast(slots[5], eBlink.Position)));
            StepSeconds(simBlink, 0.75f);
            Assert.AreEqual(NanayaRPhase.Hold, nrBlink.Phase);
            float hpAfterKnifeBlink = eBlink.Health;
            eBlink.Position = new Vector2(1500f, 0f);
            StepSeconds(simBlink, 0.90f);
            Assert.AreEqual(NanayaRPhase.None, nrBlink.Phase);
            Assert.AreEqual(hpAfterKnifeBlink, eBlink.Health, 1e-2f, "Distant target must break hold without dealing finisher damage");
        }

        [Test]
        public void SnapshotRoundTrip_MidExecutionAcrossStancesMatchesAuthoritativeServer()
        {
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);

            // 1. Tohno E mid-AirWindup
            var sE = new Simulation();
            var uE = SpawnTohno(sE, 0, Vector2.Zero);
            var tE = sE.Spawn(1, new Vector2(115f, 0f), 2000f, 340f);
            Assert.IsTrue(sE.Apply(uE, Order.CastOn(slots[2], tE.Id, tE.Position)));
            StepSeconds(sE, 0.74f);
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

            // 4. Nanaya R mid-Hold
            var sNR = new Simulation();
            var uNR = SpawnTohno(sNR, 0, Vector2.Zero);
            var tNR = sNR.Spawn(1, new Vector2(360f, 0f), 2000f, 340f);
            Assert.IsTrue(sNR.Apply(uNR, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(sNR.Apply(uNR, Order.Cast(slots[5], tNR.Position)));
            StepSeconds(sNR, 0.75f);
            Assert.AreEqual(NanayaRPhase.Hold, NanayaR.Of(uNR).Phase);
            var cNR = CloneSnapshot(sNR);
            Assert.AreEqual(NanayaRPhase.Hold, NanayaR.Of(cNR.Units[0]).Phase);
            StepSeconds(sNR, 0.90f);
            StepSeconds(cNR, 0.90f);
            Assert.AreEqual(sNR.Units[0].Position.X, cNR.Units[0].Position.X, 1e-2f);
            Assert.AreEqual(sNR.Units[1].Health, cNR.Units[1].Health, 1e-2f);

            // 5. Tohno G Combo (Mystic Eyes) active mid-vision-decay + passive permanent loss after glasses-on
            var sG = new Simulation();
            var uG = SpawnTohno(sG, 0, Vector2.Zero);
            Assert.IsTrue(sG.Apply(uG, Order.Cast(slots[7], Vector2.Zero)));
            StepSeconds(sG, 3.5f);
            var modG = TohnoMysticEyesModifier.Of(uG);
            Assert.IsNotNull(modG);
            Assert.IsTrue(modG.Active);
            var cG = CloneSnapshot(sG);
            var modGClone = TohnoMysticEyesModifier.Of(cG.Units[0]);
            Assert.IsNotNull(modGClone);
            Assert.IsTrue(modGClone.Active);
            Assert.AreEqual(modG.CurrentVisionRadius, modGClone.CurrentVisionRadius, 1e-2f);
            Assert.AreEqual(TohnoShikiCombo.Of(uG).PermanentVisionRadius,
                TohnoShikiCombo.Of(cG.Units[0]).PermanentVisionRadius, 1e-2f);
            StepSeconds(sG, 2.0f);
            StepSeconds(cG, 2.0f);
            Assert.AreEqual(TohnoMysticEyesModifier.Of(uG).CurrentVisionRadius,
                TohnoMysticEyesModifier.Of(cG.Units[0]).CurrentVisionRadius, 1e-2f);

            // Put glasses back on and verify permanent vision loss snapshot round-trip
            Assert.IsTrue(sG.Apply(uG, Order.Cast(slots[7], Vector2.Zero)));
            var cGOff = CloneSnapshot(sG);
            Assert.IsFalse(TohnoShikiCombo.IsActive(cGOff.Units[0]));
            Assert.AreEqual(sG.GetUnitVision(uG).Radius, cGOff.GetUnitVision(cGOff.Units[0]).Radius, 1e-2f);
        }

        [Test]
        public void TohnoG_RemovesGlasses_PermanentlyShrinksVision_AndTogglesBackOnWithG()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var g = TohnoShikiCombo.Of(shiki);
            int gIdx = SlotIdx(shiki, g);

            float baseVision = sim.GetUnitVision(shiki).Radius;
            Assert.AreEqual(Simulation.HeroVisionRange, baseVision, 1e-2f);

            // Press G -> combo-anchored cast removes glasses
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[7], Vector2.Zero)));
            StepSeconds(sim, 0.20f);
            Assert.IsTrue(shiki.IsComboAnchored, "Tohno G cast must be combo-anchored");

            bool sawOffCue = false, sawOnCue = false;
            int castTicks = TestTime.Ticks(0.65f);
            for (int i = 0; i < castTicks; i++)
            {
                sim.Step();
                if (HasCue(sim, shiki.Id, gIdx, TohnoShikiCombo.CueGlassesOff)) sawOffCue = true;
            }

            Assert.IsTrue(sawOffCue, "Activating G must emit CueGlassesOff");
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki), "Mystic Eyes must be active after cast");
            Assert.IsTrue(sim.IsVisionIsolated(shiki), "Mystic Eyes must isolate Tohno's vision");
            Assert.IsTrue(g.IsToggleOn(shiki));

            // Vision drops steadily every second at the slower permanent decay rate
            float visAtStart = sim.GetUnitVision(shiki).Radius;
            StepSeconds(sim, 2.0f);
            float visAt2s = sim.GetUnitVision(shiki).Radius;
            StepSeconds(sim, 4.0f);
            float visAt6s = sim.GetUnitVision(shiki).Radius;
            Assert.AreEqual(visAtStart - g.VisionDecayPerSecond * 2.0f, visAt2s, 4f, "Vision must decay at VisionDecayPerSecond after 2 s");
            Assert.AreEqual(visAt2s - g.VisionDecayPerSecond * 4.0f, visAt6s, 4f, "Vision must keep decaying linearly at 6 s");
            Assert.Greater(visAt6s, g.MinVisionRadius + 500f, "Slower permanent decay must not blind Tohno in 6 s");

            // Pressing G again puts glasses back on: ends isolation/buffs & starts cooldown, but KEEPS permanent vision loss
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[7], Vector2.Zero)));
            if (HasCue(sim, shiki.Id, gIdx, TohnoShikiCombo.CueGlassesOn)) sawOnCue = true;
            Assert.IsTrue(sawOnCue, "Deactivating G must emit CueGlassesOn");
            Assert.IsFalse(TohnoShikiCombo.IsActive(shiki), "Pressing G again must end Mystic Eyes");
            Assert.IsFalse(sim.IsVisionIsolated(shiki), "Putting glasses back on must end vision isolation");
            Assert.AreEqual(visAt6s, sim.GetUnitVision(shiki).Radius, 2f, "Reduced vision cap must persist permanently after putting glasses back on");
            Assert.Greater(g.CooldownRemaining, g.Cooldown * 0.9f, "Deactivating G must start full combo cooldown");

            var passiveMod = TohnoMysticEyesModifier.Of(shiki);
            Assert.IsNotNull(passiveMod);
            Assert.IsFalse(passiveMod.Active);
            Assert.AreEqual(0f, passiveMod.OutgoingDamagePercent, 1e-4f, "Damage buff must end when glasses are back on");
            Assert.AreEqual(0f, passiveMod.MoveSpeedPercent, 1e-4f, "Move speed buff must end when glasses are back on");

            // While glasses are on, vision stops decaying further
            StepSeconds(sim, 3.0f);
            Assert.AreEqual(visAt6s, sim.GetUnitVision(shiki).Radius, 2f, "Vision must not keep decaying while glasses are on");

            // Re-activating G resumes decaying from the already-lowered permanent vision cap
            sim.Wtf = true;
            g.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[7], Vector2.Zero)));
            StepSeconds(sim, 0.80f);
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));
            float visOnReopen = sim.GetUnitVision(shiki).Radius;
            Assert.LessOrEqual(visOnReopen, visAt6s + 1f, "Re-opening G must resume from permanent vision cap, never resetting to full");

            // Eventually clamps cleanly at MinVisionRadius
            StepSeconds(sim, 80.0f);
            Assert.AreEqual(g.MinVisionRadius, sim.GetUnitVision(shiki).Radius, 1e-2f, "Vision must floor cleanly at MinVisionRadius");

            // Round reset puts glasses back on but KEEPS the permanent vision debuff for the entire match
            g.OnRoundReset(sim, shiki);
            Assert.IsFalse(TohnoShikiCombo.IsActive(shiki), "Round reset must put glasses back on");
            Assert.IsFalse(sim.IsVisionIsolated(shiki), "Round reset must end vision isolation");
            var modAfterRound = TohnoMysticEyesModifier.Of(shiki);
            Assert.IsNotNull(modAfterRound, "Permanent vision debuff modifier must survive round reset");
            Assert.IsTrue(modAfterRound.SurvivesRoundReset, "TohnoMysticEyesModifier must survive round resets");
            Assert.AreEqual(g.MinVisionRadius, sim.GetUnitVision(shiki).Radius, 1e-2f, "Vision loss must persist across rounds for the whole match");

            // Fresh match / training reset restores full vision and clears the modifier
            sim.RestoreTrainingUnits();
            Assert.IsFalse(TohnoShikiCombo.IsActive(shiki));
            Assert.IsNull(TohnoMysticEyesModifier.Of(shiki));
            Assert.AreEqual(Simulation.HeroVisionRange, sim.GetUnitVision(shiki).Radius, 1e-2f, "Training/fresh match reset must restore full vision");
        }

        [Test]
        public void TohnoG_SlicesFrontalLevel1Projectiles_IgnoresLevel2RearStunnedAndGlassesOn()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = SpawnTohno(sim, 1, new Vector2(420f, 0f));
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var g = TohnoShikiCombo.Of(shiki);
            int gIdx = SlotIdx(shiki, g);

            // Face +X toward enemy and activate G
            shiki.Facing = Vector2.UnitX;
            shiki.FacingGoal = Vector2.UnitX;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[7], Vector2.Zero)));
            StepSeconds(sim, 0.85f);
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));
            shiki.Facing = Vector2.UnitX;
            shiki.FacingGoal = Vector2.UnitX;

            // 1. Frontal enemy LVL 1 projectile is sliced before reaching Tohno
            var lvl1Params = new ProjectileParams
            {
                Radius = 45f,
                ForwardRadius = 45f,
                Level = 1,
                CollideWithAttacks = true,
                HitUnits = true,
                DestroyOnHit = true,
                RehitDelay = -1f,
            };
            var pLvl1 = sim.LaunchProjectile(enemy, null, -Vector2.UnitX, 1500f, 900f, 1.0f, lvl1Params);
            bool sawSlice = false;
            for (int i = 0; i < TestTime.Ticks(0.50f); i++)
            {
                sim.Step();
                if (HasCue(sim, shiki.Id, gIdx, TohnoShikiCombo.CueSliceProjectile)) sawSlice = true;
            }
            Assert.IsTrue(sawSlice, "Active G must slice frontal enemy LVL 1 projectiles and emit CueSliceProjectile");
            Assert.IsFalse(pLvl1.HitEnemy, "Sliced LVL 1 projectile must never hit Tohno");
            Assert.AreEqual(0, sim.Projectiles.Count, "Sliced LVL 1 projectile must be destroyed");

            // 2. Frontal enemy LVL 2 projectile is NOT sliced
            var lvl2Params = lvl1Params;
            lvl2Params.Level = 2;
            var pLvl2 = sim.LaunchProjectile(enemy, null, -Vector2.UnitX, 1500f, 900f, 1.0f, lvl2Params);
            int slicesOnLvl2 = 0;
            for (int i = 0; i < TestTime.Ticks(0.45f); i++)
            {
                sim.Step();
                slicesOnLvl2 += CountCueThisTick(sim, shiki.Id, gIdx, TohnoShikiCombo.CueSliceProjectile);
            }
            Assert.AreEqual(0, slicesOnLvl2, "Active G must NEVER slice LVL 2 projectiles");
            Assert.IsTrue(pLvl2.HitEnemy, "LVL 2 projectile must pass through and hit Tohno");

            // 3. Enemy LVL 1 projectile from BEHIND Tohno is NOT sliced
            enemy.Position = new Vector2(-420f, 0f);
            shiki.Facing = Vector2.UnitX;
            shiki.FacingGoal = Vector2.UnitX;
            var pRear = sim.LaunchProjectile(enemy, null, Vector2.UnitX, 1500f, 900f, 1.0f, lvl1Params);
            int slicesOnRear = 0;
            for (int i = 0; i < TestTime.Ticks(0.45f); i++)
            {
                sim.Step();
                slicesOnRear += CountCueThisTick(sim, shiki.Id, gIdx, TohnoShikiCombo.CueSliceProjectile);
            }
            Assert.AreEqual(0, slicesOnRear, "Active G must NOT slice LVL 1 projectiles coming from behind");
            Assert.IsTrue(pRear.HitEnemy, "Rear LVL 1 projectile must hit Tohno");

            // 4. Stunned Tohno does NOT slice frontal LVL 1 projectiles
            enemy.Position = new Vector2(420f, 0f);
            shiki.Facing = Vector2.UnitX;
            shiki.FacingGoal = Vector2.UnitX;
            sim.ApplyModifier<StunModifier>(shiki, enemy, 1.0f);
            Assert.IsTrue(shiki.IsStunned, "StunModifier must stun Tohno");
            var pStunned = sim.LaunchProjectile(enemy, null, -Vector2.UnitX, 1500f, 900f, 1.0f, lvl1Params);
            int slicesWhileStunned = 0;
            for (int i = 0; i < TestTime.Ticks(0.45f); i++)
            {
                sim.Step();
                slicesWhileStunned += CountCueThisTick(sim, shiki.Id, gIdx, TohnoShikiCombo.CueSliceProjectile);
            }
            Assert.AreEqual(0, slicesWhileStunned, "Stunned Tohno must NOT slice projectiles");
            Assert.IsTrue(pStunned.HitEnemy, "Frontal LVL 1 projectile must hit stunned Tohno");

            // 5. After stun expires and glasses go back on, frontal LVL 1 projectile is NOT sliced
            StepSeconds(sim, 1.1f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[7], Vector2.Zero)));
            Assert.IsFalse(TohnoShikiCombo.IsActive(shiki));
            var pOff = sim.LaunchProjectile(enemy, null, -Vector2.UnitX, 1500f, 900f, 1.0f, lvl1Params);
            int slicesGlassesOn = 0;
            for (int i = 0; i < TestTime.Ticks(0.45f); i++)
            {
                sim.Step();
                slicesGlassesOn += CountCueThisTick(sim, shiki.Id, gIdx, TohnoShikiCombo.CueSliceProjectile);
            }
            Assert.AreEqual(0, slicesGlassesOn, "With glasses back on, Tohno must NOT slice projectiles");
            Assert.IsTrue(pOff.HitEnemy, "Frontal LVL 1 projectile must hit Tohno when G is off");
        }

        [Test]
        public void NanayaG4_StanceSwapRoutesGSlot_LocksDDuringCombo_AndPreservesIndependentCooldowns()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(180f, 0f), 3000f, 340f);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var tg = TohnoShikiCombo.Of(shiki);
            var ng = NanayaCombo.Of(shiki);

            Assert.IsInstanceOf<TohnoShikiCombo>(sim.ActiveForm(shiki, slots[7]));
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(TohnoShikiD.IsNanayaStance(shiki));
            Assert.IsInstanceOf<NanayaCombo>(sim.ActiveForm(shiki, slots[7]));

            // Start Nanaya G4 on nearby enemy
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(slots[7], enemy.Id, enemy.Position)));
            StepSeconds(sim, 0.25f);
            Assert.AreEqual(NanayaComboStage.Act1Opener, ng.Stage);
            Assert.Greater(ng.CooldownRemaining, 300f);
            Assert.AreEqual(0f, tg.CooldownRemaining, 1e-4f, "Tohno G cooldown must remain independent when glasses were not active");

            // Stance swap D is locked during active G4 cutscene
            StepSeconds(sim, 0.60f); // past D's 0.5s cooldown
            Assert.IsFalse(TohnoShikiD.Of(shiki).CanUseInCurrentState(sim, shiki));
            Assert.IsFalse(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)), "D must not swap stance during Nanaya G4");
            Assert.IsTrue(TohnoShikiD.IsNanayaStance(shiki));
        }

        [Test]
        public void NanayaG4_BlockedByLevel4Defense_DoesNotStartOrConsumeRoundUsage()
        {
            var sim = new Simulation();
            sim.Rounds.Enabled = true;
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(180f, 0f), 3000f, 340f);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var ng = NanayaCombo.Of(shiki);
            int ngIdx = SlotIdx(shiki, ng);

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Simulation.Face(enemy, -Vector2.UnitX, instant: true);
            sim.ApplyDefense(enemy, enemy, level: 4, duration: 2.0f, angle: 180f, ParryKind.None);

            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(slots[7], enemy.Id, enemy.Position)));
            bool sawBlocked = false;
            for (int i = 0; i < TestTime.Ticks(0.40f); i++)
            {
                sim.Step();
                if (HasCue(sim, shiki.Id, ngIdx, NanayaCombo.CueBlocked)) sawBlocked = true;
            }

            Assert.IsTrue(sawBlocked, "LVL 4 frontal defense must block Nanaya G4 grab and emit CueBlocked");
            Assert.AreEqual(NanayaComboStage.None, ng.Stage);
            Assert.IsFalse(ng.UsedThisRound, "Blocked G4 grab must not consume once-per-round usage");
            Assert.AreEqual(3000f, enemy.Health, 1e-2f);
        }

        [Test]
        public void NanayaG4_FullExact23sTimeline_NonLethalUntilImpact_ExactHeightArc_AndPostStun()
        {
            var sim = new Simulation();
            sim.Rounds.Enabled = true;
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(180f, 0f), 4000f, 340f);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var ng = NanayaCombo.Of(shiki);
            int ngIdx = SlotIdx(shiki, ng);

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(slots[7], enemy.Id, enemy.Position)));

            bool sawOpener = false, sawSolo = false, sawOrbit = false, sawLeap = false, sawAerial = false, sawExec = false;
            bool sawCrossCue = false, sawLaunchCue = false, sawPeakCue = false, sawFinalSlashCue = false, sawGroundImpactCue = false, sawEndCue = false;
            int cloneSpawns = 0, soloStrikes = 0, orbitTicks = 0, aerialTicks = 0;
            float maxHeight = 0f;
            float expectedTotal = shiki.Agility * ng.TotalAgiMult * (1f - enemy.MagicResistance);

            int totalTicks = TestTime.Ticks(ng.TotalDuration + 0.50f);
            for (int i = 0; i < totalTicks; i++)
            {
                sim.Step();
                switch (ng.Stage)
                {
                    case NanayaComboStage.Act1Opener: sawOpener = true; break;
                    case NanayaComboStage.Act1SoloSlashes: sawSolo = true; break;
                    case NanayaComboStage.Act1DualOrbit: sawOrbit = true; break;
                    case NanayaComboStage.Act1LeapAndCross: sawLeap = true; break;
                    case NanayaComboStage.Act2AerialBarrage: sawAerial = true; break;
                    case NanayaComboStage.Act2Execution: sawExec = true; break;
                }
                cloneSpawns += CountCueThisTick(sim, shiki.Id, ngIdx, NanayaCombo.CueCloneSpawn);
                soloStrikes += CountCueThisTick(sim, shiki.Id, ngIdx, NanayaCombo.CueSoloStrike);
                orbitTicks += CountCueThisTick(sim, shiki.Id, ngIdx, NanayaCombo.CueOrbitTick);
                aerialTicks += CountCueThisTick(sim, shiki.Id, ngIdx, NanayaCombo.CueAerialTick);
                if (HasCue(sim, shiki.Id, ngIdx, NanayaCombo.CueCrossSlash)) sawCrossCue = true;
                if (HasCue(sim, shiki.Id, ngIdx, NanayaCombo.CueAct1BloodLaunch)) sawLaunchCue = true;
                if (HasCue(sim, shiki.Id, ngIdx, NanayaCombo.CueAct2Peak)) sawPeakCue = true;
                if (HasCue(sim, shiki.Id, ngIdx, NanayaCombo.CueFinalSlash)) sawFinalSlashCue = true;
                if (HasCue(sim, shiki.Id, ngIdx, NanayaCombo.CueGroundImpact)) sawGroundImpactCue = true;
                if (HasCue(sim, shiki.Id, ngIdx, NanayaCombo.CueEnd)) sawEndCue = true;
                float h = sim.UnitHeight(enemy);
                if (h > maxHeight) maxHeight = h;
                if (ng.IsCutsceneStage)
                    Assert.IsTrue(shiki.IsComboProtected && shiki.IsComboAnchored);
            }

            Assert.IsTrue(sawOpener && sawSolo && sawOrbit && sawLeap && sawAerial && sawExec, "All 6 G4 stages must execute");
            Assert.AreEqual(NanayaCombo.SoloCount, cloneSpawns, "Must emit 8 solo clone spawns");
            Assert.AreEqual(NanayaCombo.SoloCount, soloStrikes, "Must emit 8 solo strikes");
            Assert.AreEqual(NanayaCombo.OrbitTickCount, orbitTicks, "Must emit 20 orbit ticks");
            Assert.AreEqual(NanayaCombo.AerialTickCount, aerialTicks, "Must emit 20 aerial ticks");
            Assert.IsTrue(sawCrossCue && sawLaunchCue && sawPeakCue && sawFinalSlashCue && sawGroundImpactCue && sawEndCue,
                "Cross, Act1BloodLaunch, Act2Peak, FinalSlash, GroundImpact, and End cues must emit");
            Assert.AreEqual(ng.PeakHeight, maxHeight, 5.0f, "Exact Ctf_Pak curve must peak at 1750 * Wc3ToSim (1137.5 u)");
            Assert.AreEqual(0f, sim.UnitHeight(enemy), 1e-2f, "Victim must return to ground after G4");
            Assert.AreEqual(NanayaComboStage.None, ng.Stage);
            Assert.IsFalse(shiki.IsComboProtected || shiki.IsComboAnchored, "Combo locks must clear after 23.0 s");
            Assert.Greater(shiki.Position.X, enemy.Position.X + 100f,
                "Caster must remain +200 WC3 u (+130 sim u) behind victim after 23.0 s instead of snapping back");
            Assert.IsTrue(enemy.IsStunned, "Surviving victim must retain 2.0 s post-stun after 23.0 s end");
            Assert.IsTrue(ng.UsedThisRound);
            Assert.AreEqual(4000f - expectedTotal, enemy.Health, 1.0f, "Full G4 must deal exact AGI-scaled magical total damage");

            // Non-lethal before 22.10 s impact, lethal at 22.10 s while staying in Act2Execution until 23.00 s
            var simKill = new Simulation();
            var s2 = SpawnTohno(simKill, 0, Vector2.Zero);
            var lowEnemy = simKill.Spawn(1, new Vector2(180f, 0f), 120f, 340f);
            Assert.IsTrue(simKill.Apply(s2, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(simKill.Apply(s2, Order.CastOn(slots[7], lowEnemy.Id, lowEnemy.Position)));
            var ng2 = NanayaCombo.Of(s2);
            bool diedBeforeImpact = false;
            bool stayedAfterLethalImpact = false;
            for (int i = 0; i < TestTime.Ticks(ng2.TotalDuration + 0.50f); i++)
            {
                simKill.Step();
                if (ng2.IsCutsceneStage && (ng2.PhaseFlags & NanayaCombo.FlagGroundImpact) == 0 && !lowEnemy.IsAlive)
                    diedBeforeImpact = true;
                if (ng2.Stage == NanayaComboStage.Act2Execution && (ng2.PhaseFlags & NanayaCombo.FlagGroundImpact) != 0 && !lowEnemy.IsAlive)
                    stayedAfterLethalImpact = true;
            }
            Assert.IsFalse(diedBeforeImpact, "All hits before 22.10 s ground impact must be non-lethal");
            Assert.IsFalse(lowEnemy.IsAlive, "22.10 s ground impact must be lethal");
            Assert.IsTrue(stayedAfterLethalImpact, "Must remain in Act2Execution until 23.00 s after lethal impact");

            // Round reset clears UsedThisRound
            ng.OnRoundReset(sim, shiki);
            Assert.IsFalse(ng.UsedThisRound);
            Assert.IsFalse(ng.Active);
        }

        [Test]
        public void NanayaG4_TurnsOffActiveMysticEyesOnConnect_AndStartsTohnoGCooldown()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(180f, 0f), 3000f, 340f);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var tg = TohnoShikiCombo.Of(shiki);
            var ng = NanayaCombo.Of(shiki);

            // Activate Tohno G (Mystic Eyes)
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[7], Vector2.Zero)));
            StepSeconds(sim, 0.85f);
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));

            // Swap to Nanaya stance: Mystic Eyes stays active (cannot dodge CD via D)
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));

            // Cast Nanaya G4: connecting turns off Mystic Eyes and puts Tohno G on full cooldown
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(slots[7], enemy.Id, enemy.Position)));
            StepSeconds(sim, 0.25f);
            Assert.AreEqual(NanayaComboStage.Act1Opener, ng.Stage);
            Assert.IsFalse(TohnoShikiCombo.IsActive(shiki), "G4 connect must put Mystic Eyes glasses back on");
            Assert.Greater(tg.CooldownRemaining, 50f, "Putting glasses back on during G4 must start Tohno G cooldown");
        }

        [Test]
        public void NanayaG4_SnapshotRoundTripMidCombo_AndOwnerDeathReleasesVictim()
        {
            var sim = new Simulation();
            sim.Rounds.Enabled = true;
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(180f, 0f), 4000f, 340f);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var ng = NanayaCombo.Of(shiki);

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(slots[7], enemy.Id, enemy.Position)));
            StepSeconds(sim, 9.5f); // mid Act1DualOrbit
            Assert.AreEqual(NanayaComboStage.Act1DualOrbit, ng.Stage);

            var clone = CloneSnapshot(sim);
            var ngClone = NanayaCombo.Of(clone.Units[0]);
            Assert.AreEqual(ng.Stage, ngClone.Stage);
            Assert.AreEqual(ng.VictimId, ngClone.VictimId);
            Assert.AreEqual(ng.StageElapsed, ngClone.StageElapsed, 1e-4f);
            Assert.AreEqual(ng.TotalElapsed, ngClone.TotalElapsed, 1e-4f);
            Assert.AreEqual(ng.HitsDone, ngClone.HitsDone);
            Assert.AreEqual(ng.CloneSpawnIndex, ngClone.CloneSpawnIndex);
            Assert.AreEqual(ng.OrbitTicksDone, ngClone.OrbitTicksDone);
            Assert.AreEqual(ng.AerialTicksDone, ngClone.AerialTicksDone);
            Assert.AreEqual(ng.PhaseFlags, ngClone.PhaseFlags);
            Assert.AreEqual(ng.UsedThisRound, ngClone.UsedThisRound);

            // Step both in lockstep to completion
            StepSeconds(sim, 14.5f);
            StepSeconds(clone, 14.5f);
            Assert.AreEqual(NanayaComboStage.None, ng.Stage);
            Assert.AreEqual(NanayaComboStage.None, ngClone.Stage);
            Assert.AreEqual(sim.Units[1].Health, clone.Units[1].Health, 1e-1f);

            // Owner death mid-combo releases victim cleanly
            var simDeath = new Simulation();
            var sD = SpawnTohno(simDeath, 0, Vector2.Zero);
            var eD = simDeath.Spawn(1, new Vector2(180f, 0f), 4000f, 340f);
            Assert.IsTrue(simDeath.Apply(sD, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(simDeath.Apply(sD, Order.CastOn(slots[7], eD.Id, eD.Position)));
            StepSeconds(simDeath, 17.5f); // mid Act2AerialBarrage
            var ngD = NanayaCombo.Of(sD);
            Assert.AreEqual(NanayaComboStage.Act2AerialBarrage, ngD.Stage);
            Assert.IsTrue(eD.IsStunned);

            sD.Health = 0f;
            StepSeconds(simDeath, 0.1f);
            Assert.AreEqual(NanayaComboStage.None, ngD.Stage, "Owner death must end G4 cleanly");
            Assert.IsFalse(eD.IsStunned, "Owner death must remove G4 stun from victim");
            Assert.AreEqual(0f, simDeath.UnitHeight(eD), 1e-2f, "Owner death must ground victim");
        }

        [Test]
        public void Stacks_TohnoSkills_GainOnePerEnemyPerCast_AndMysticEyesGainsOnePerSecond()
        {
            var sim = new Simulation { Wtf = true };
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy1 = sim.Spawn(1, new Vector2(180f, 0f), 10000f, 340f, Loadouts.Vespa);
            var enemy2 = sim.Spawn(1, new Vector2(210f, 45f), 10000f, 340f, Loadouts.Vespa);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var d = TohnoShikiD.Of(shiki);

            Assert.AreEqual(0, d.TohnoStacks);
            Assert.AreEqual(0, d.NanayaStacks(shiki));

            // Tohno Q hitting 2 enemies awards +2 Tohno stacks (+1 per enemy).
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[0], enemy1.Position)));
            StepSeconds(sim, 0.6f);
            Assert.AreEqual(2, d.TohnoStacks, "Tohno Q hitting 2 enemies must grant +2 Tohno stacks");

            // Move enemy2 away so remaining tests isolate single-target multi-hit deduplication.
            enemy2.Position = new Vector2(2500f, 0f);
            shiki.Position = Vector2.Zero;
            enemy1.Position = new Vector2(110f, 0f);
            enemy1.Health = enemy1.MaxHealth;

            // Tohno W (7 slashes) hitting 1 enemy must grant only +1 Tohno stack.
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[1], enemy1.Position)));
            StepSeconds(sim, 1.0f);
            Assert.AreEqual(3, d.TohnoStacks, "Tohno W 7-slash flurry must grant +1 per enemy per cast");

            // Tohno E (launch + air slam) hitting 1 enemy must grant only +1 Tohno stack.
            shiki.Position = Vector2.Zero;
            enemy1.Position = new Vector2(90f, 0f);
            enemy1.Health = enemy1.MaxHealth;
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(slots[2], enemy1.Id, enemy1.Position)));
            StepSeconds(sim, 1.8f);
            Assert.AreEqual(4, d.TohnoStacks, "Tohno E launch+slam must grant +1 per enemy per cast");

            // Tohno R (leap + 17 slashes) hitting 1 enemy must grant only +1 Tohno stack.
            shiki.Position = Vector2.Zero;
            enemy1.Position = new Vector2(280f, 0f);
            enemy1.Health = enemy1.MaxHealth;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[5], enemy1.Position)));
            StepSeconds(sim, 1.8f);
            Assert.AreEqual(5, d.TohnoStacks, "Tohno R 17-slash flurry must grant +1 per enemy per cast");

            // Tohno G (Mystic Eyes) grants +1 Tohno stack every 1.0 s while active.
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[7], Vector2.Zero)));
            StepSeconds(sim, 0.85f); // finish 0.72 s cast
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));
            int beforeG = d.TohnoStacks;
            StepSeconds(sim, 3.2f);
            Assert.AreEqual(beforeG + 3, d.TohnoStacks, "Mystic Eyes must grant +1 Tohno stack per full second");

            // Putting glasses back on stops gain and clears partial timer.
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[7], Vector2.Zero)));
            Assert.IsFalse(TohnoShikiCombo.IsActive(shiki));
            Assert.AreEqual(0f, d.MysticEyesStackTimer, 1e-5f);
            int afterGlassesOn = d.TohnoStacks;
            StepSeconds(sim, 2.0f);
            Assert.AreEqual(afterGlassesOn, d.TohnoStacks, "No Tohno stacks gained after putting glasses back on");
            Assert.AreEqual(0, d.NanayaStacks(shiki), "Tohno skills must not add Nanaya stacks");
        }

        [Test]
        public void Stacks_NanayaSkills_GainOnePerEnemyPerCast()
        {
            var sim = new Simulation { Wtf = true };
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy1 = sim.Spawn(1, new Vector2(220f, 0f), 10000f, 340f, Loadouts.Vespa);
            var enemy2 = sim.Spawn(1, new Vector2(2600f, 0f), 10000f, 340f, Loadouts.Vespa);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var d = TohnoShikiD.Of(shiki);

            // Switch to Nanaya stance.
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(d.NanayaStance);

            // Nanaya Q hitting 1 enemy -> +1 Nanaya.
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(slots[0], enemy1.Id, enemy1.Position)));
            StepSeconds(sim, 0.8f);
            Assert.AreEqual(1, d.NanayaStacks(shiki), "Nanaya Q must grant +1 Nanaya stack");

            // Nanaya W knife hits enemy1, teleports behind enemy1, pass-through hits enemy1 AND enemy2 -> +2 total (not +3).
            shiki.Position = Vector2.Zero;
            enemy1.Position = new Vector2(360f, 0f);
            enemy2.Position = new Vector2(120f, 144f);
            enemy1.Health = enemy1.MaxHealth;
            enemy2.Health = enemy2.MaxHealth;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[1], new Vector2(600f, 0f))));
            StepSeconds(sim, 1.9f);
            Assert.AreEqual(3, d.NanayaStacks(shiki), "Nanaya W knife+pass hitting 2 enemies must grant +1 per unique enemy");

            // Move enemy2 away.
            enemy2.Position = new Vector2(2600f, 0f);
            shiki.Position = Vector2.Zero;
            enemy1.Position = new Vector2(180f, 0f);
            enemy1.Health = enemy1.MaxHealth;

            // Nanaya E (wave1 + 8 wave2 slashes) hitting 1 enemy -> +1 Nanaya (not +9).
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[2], enemy1.Position)));
            StepSeconds(sim, 1.5f);
            Assert.AreEqual(4, d.NanayaStacks(shiki), "Nanaya E wave1+8 slashes must grant +1 per enemy per cast");

            // Nanaya R (knife + finisher) hitting 1 enemy -> +1 Nanaya (not +2).
            shiki.Position = Vector2.Zero;
            enemy1.Position = new Vector2(260f, 0f);
            enemy1.Health = enemy1.MaxHealth;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[5], enemy1.Position)));
            StepSeconds(sim, 2.2f);
            Assert.AreEqual(5, d.NanayaStacks(shiki), "Nanaya R knife+finisher must grant +1 per enemy per cast");

            // Nanaya G4 (35+ hits) hitting 1 enemy -> +1 Nanaya (not +35).
            shiki.Position = Vector2.Zero;
            enemy1.Position = new Vector2(160f, 0f);
            enemy1.Health = enemy1.MaxHealth;
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(slots[7], enemy1.Id, enemy1.Position)));
            StepSeconds(sim, 24.0f);
            Assert.AreEqual(6, d.NanayaStacks(shiki), "Nanaya G4 execution must grant +1 per enemy per cast");
            Assert.AreEqual(0, d.TohnoStacks, "Nanaya skills must not add Tohno stacks");
        }

        [Test]
        public void Stacks_KillsDeaths_MasterLenFloor_Cap100_RoundPersistence_AndSnapshot()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(160f, 0f), 50f, 340f, Loadouts.Vespa);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var d = TohnoShikiD.Of(shiki);

            // Dual resource bars expose Tohno (primary) and Nanaya (secondary) with cap 100.
            Assert.IsTrue(sim.TryGetResourceBar(shiki, out var primaryBar));
            Assert.IsTrue(sim.TryGetSecondaryResourceBar(shiki, out var secondaryBar));
            Assert.AreEqual(ResourceBarStyle.Tohno, primaryBar.Style);
            Assert.AreEqual(100f, primaryBar.Max, 1e-4f);
            Assert.AreEqual(ResourceBarStyle.Nanaya, secondaryBar.Style);
            Assert.AreEqual(100f, secondaryBar.Max, 1e-4f);
            Assert.AreEqual(0f, secondaryBar.Threshold1, 1e-4f);

            // Killing an enemy with Tohno Q at 0 Tohno stacks: +1 hit then -15 kill -> 0 Tohno, +15 Nanaya.
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[0], enemy.Position)));
            StepSeconds(sim, 0.5f);
            Assert.IsFalse(enemy.IsAlive);
            Assert.AreEqual(0, d.TohnoStacks, "Kill at 0 Tohno stacks must stay at 0 (hit +1 before kill -15)");
            Assert.AreEqual(15, d.NanayaStacks(shiki), "Hero kill must grant +15 Nanaya stacks");

            // Killing another enemy when Tohno has 20 stacks: 20 -> 5 Tohno, 15 -> 30 Nanaya.
            d.TohnoStacks = 20;
            var enemy2 = sim.Spawn(1, new Vector2(500f, 0f), 100f, 340f, Loadouts.Vespa);
            sim.ApplyDamage(shiki, enemy2, 500f);
            Assert.IsFalse(enemy2.IsAlive);
            Assert.AreEqual(5, d.TohnoStacks, "Hero kill must subtract 15 Tohno stacks");
            Assert.AreEqual(30, d.NanayaStacks(shiki), "Second hero kill must add +15 Nanaya stacks");

            // Death subtracts 15 Nanaya stacks without changing Tohno stacks.
            sim.ForceKill(shiki);
            Assert.AreEqual(5, d.TohnoStacks, "Death must not change Tohno stacks");
            Assert.AreEqual(15, d.NanayaStacks(shiki), "Death must subtract 15 Nanaya stacks");

            // Round reset preserves both stack pools (match-long persistence).
            shiki.Health = shiki.MaxHealth;
            d.OnRoundReset(sim, shiki);
            Assert.AreEqual(5, d.TohnoStacks, "Tohno stacks must persist across rounds");
            Assert.AreEqual(15, d.NanayaStacks(shiki), "Nanaya stacks must persist across rounds");

            // Pairing Master Len adds permanent non-burnable +25 floor to Nanaya stacks.
            var len = sim.SpawnMaster(shiki, Loadouts.Len);
            Assert.AreEqual(25, d.NanayaFloor(shiki));
            Assert.AreEqual(40, d.NanayaStacks(shiki), "Master Len must add +25 on top of base 15");
            Assert.IsTrue(sim.TryGetSecondaryResourceBar(shiki, out var lenBar));
            Assert.AreEqual(40f, lenBar.Value, 1e-4f);
            Assert.AreEqual(25f, lenBar.Threshold1, 1e-4f, "Master Len floor threshold must be exposed on Nanaya bar");

            // Dying repeatedly with Master Len never drops Nanaya stacks below 25.
            sim.ForceKill(shiki);
            Assert.AreEqual(25, d.NanayaStacks(shiki));
            shiki.Health = shiki.MaxHealth;
            sim.ForceKill(shiki);
            Assert.AreEqual(25, d.NanayaStacks(shiki), "Master Len +25 Nanaya bonus must be non-burnable");

            // Reaching cap 100 with Master Len and then dying drops cleanly to 85 (no hidden overcap).
            shiki.Health = shiki.MaxHealth;
            d.ModifyNanayaStacks(shiki, 200);
            Assert.AreEqual(100, d.NanayaStacks(shiki));
            sim.ForceKill(shiki);
            Assert.AreEqual(85, d.NanayaStacks(shiki), "Dying at 100 cap with Master Len must drop to 85");

            // Snapshot round-trip preserves TohnoStacks, NanayaBaseStacks, MysticEyesStackTimer, and Master Len floor.
            shiki.Health = shiki.MaxHealth;
            d.TohnoStacks = 42;
            d.MysticEyesStackTimer = 0.65f;
            var clone = CloneSnapshot(sim);
            var shikiClone = clone.GetUnit(shiki.Id);
            var dClone = TohnoShikiD.Of(shikiClone);
            Assert.AreEqual(42, dClone.TohnoStacks);
            Assert.AreEqual(d.NanayaBaseStacks, dClone.NanayaBaseStacks);
            Assert.AreEqual(85, dClone.NanayaStacks(shikiClone));
            Assert.AreEqual(0.65f, dClone.MysticEyesStackTimer, 1e-4f);

            // RestoreTrainingUnits resets accumulated stacks to 0 while keeping Master Len's +25 floor intact.
            sim.RestoreTrainingUnits();
            Assert.AreEqual(0, d.TohnoStacks);
            Assert.AreEqual(0, d.NanayaBaseStacks);
            Assert.AreEqual(25, d.NanayaStacks(shiki), "RestoreTrainingUnits must keep Master Len +25 bonus");

            // Switching Master away from Len removes the +25 bonus cleanly.
            sim.SetMasterLoadout(len, Loadouts.Rin);
            Assert.AreEqual(0, d.NanayaFloor(shiki));
            Assert.AreEqual(0, d.NanayaStacks(shiki));
        }

        [Test]
        public void StanceCancel_CancelsLockStepsAndTriggersBalanceResonance()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(180f, 0f), 3000f, 340f);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var d = TohnoShikiD.Of(shiki);

            // Set Balance state (both >= 20, |diff| <= 15).
            d.TohnoStacks = 30;
            d.NanayaBaseStacks = 30;
            Assert.AreEqual(TohnoMindState.Balance, d.GetMindState(shiki));

            // Cast Tohno Q into enemy to arm Stance-Cancel window and create PostAttackLock.
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[0], enemy.Position)));
            StepSeconds(sim, 0.35f);
            Assert.Greater(d.StanceCancelWindow, 0f, "Hitting an enemy with Tohno Q must arm Stance-Cancel window");

            Vector2 beforePos = shiki.Position;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], beforePos + new Vector2(0f, 300f))));
            Assert.IsTrue(d.NanayaStance);
            Assert.AreEqual(0f, shiki.LockRemaining, 1e-4f, "Stance-Cancel must clear recovery lock");
            Assert.Greater(Vector2.Distance(beforePos, shiki.Position), 120f, "Balance Stance-Cancel must step toward cursor");
            Assert.AreEqual(32, d.NanayaStacks(shiki), "Stance-Cancel into Nanaya must grant +2 Nanaya stacks");
            Assert.IsNotNull(TohnoResonanceModifier.Of(shiki), "Balance Stance-Cancel must grant TohnoResonanceModifier");
            Assert.LessOrEqual(d.CooldownRemaining, d.BalanceStanceCancelCooldown + 1e-3f);
        }

        [Test]
        public void MindStates_TohnoAnemiaAndNanayaBloodlustLockWork()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(200f, 0f), 2000f, 340f, Loadouts.Vespa);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var d = TohnoShikiD.Of(shiki);
            var g = TohnoShikiCombo.Of(shiki);

            // Tohno Dominant (60 vs 10): G slice rises to LVL 2 and > 6 s triggers Anemia on glasses-on.
            d.TohnoStacks = 60;
            d.NanayaBaseStacks = 10;
            Assert.AreEqual(TohnoMindState.TohnoDominant, d.GetMindState(shiki));
            Assert.AreEqual(2, g.EffectiveProjectileSliceMaxLevel(shiki));

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[7], Vector2.Zero)));
            StepSeconds(sim, 0.85f);
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));
            StepSeconds(sim, 6.2f);
            Assert.IsTrue(d.AnemiaArmed, "Holding Mystic Eyes past 6 s in TohnoDominant must arm Anemia");

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[7], Vector2.Zero)));
            Assert.IsFalse(TohnoShikiCombo.IsActive(shiki));
            Assert.IsNotNull(TohnoAnemiaModifier.Of(shiki), "Putting glasses back on after prolonged G must apply TohnoAnemiaModifier");

            // Nanaya Dominant (10 vs 55): faster dash speed + kill CD refund + BloodlustLock.
            d.TohnoStacks = 10;
            d.NanayaBaseStacks = 55;
            d.NanayaStance = false;
            Assert.AreEqual(TohnoMindState.NanayaDominant, d.GetMindState(shiki));
            Assert.Greater(TohnoShikiD.NanayaDashSpeedMultiplier(shiki), 1.10f);

            var nq = NanayaQ.Of(shiki);
            nq.CooldownRemaining = 5.0f;
            sim.ApplyDamage(shiki, enemy, enemy.MaxHealth + 100f);
            Assert.Less(nq.CooldownRemaining, 3.2f, "NanayaDominant hero kill must refund NanayaQ cooldown by 40%");
            Assert.IsTrue(d.NanayaStance, "NanayaDominant kill must force Nanaya stance");
            Assert.Greater(d.BloodlustLockRemaining, 3.0f);
            Assert.IsFalse(d.CanUseInCurrentState(sim, shiki), "BloodlustLock must block switching back to Tohno");
        }

        [Test]
        public void Evolution_AutoTriggersSatsujinkiAndPureNanaya_AndPersistsAcrossRounds()
        {
            // Path A: 100 Tohno -> Satsujinki (keeps both stances, fast G; F slot stays hidden — Death Fissure belongs to TrueTohno).
            var simA = new Simulation();
            var saju = SpawnTohno(simA, 0, Vector2.Zero);
            var dA = TohnoShikiD.Of(saju);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            Assert.IsFalse(simA.IsSlotVisible(saju, slots[4]), "F slot must be hidden before evolution");
            dA.TohnoStacks = 100;
            simA.Step();
            Assert.IsTrue(dA.QteTrial.Active, "100 Tohno stacks must launch the isolated QTE trial");
            Assert.AreEqual(TohnoEvolution.Satsujinki, dA.QteTrial.TargetEvolution);
            CompleteQteTrialWithVictory(simA, saju);
            Assert.AreEqual(TohnoEvolution.Satsujinki, dA.Evolution);
            Assert.IsFalse(simA.IsSlotVisible(saju, slots[4]), "Satsujinki must no longer expose slot F");
            Assert.IsFalse(simA.Apply(saju, Order.Cast(slots[4], new Vector2(300f, 0f))), "Satsujinki must not be able to cast F");
            Assert.Less(TohnoShikiCombo.Of(saju).CastTimeFor(saju), 0.35f, "Satsujinki G cast must be fast");

            // Satsujinki keeps BOTH stances, while NanayaF remains exclusive to PureNanaya (so F hides in Satsujinki Nanaya stance).
            Assert.IsTrue(simA.Apply(saju, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(dA.NanayaStance);
            Assert.IsFalse(simA.IsSlotVisible(saju, slots[4]), "Satsujinki Nanaya stance must hide slot F");
            Assert.IsNotInstanceOf<NanayaF>(simA.ActiveForm(saju, slots[4]), "Satsujinki Nanaya stance must not expose PureNanaya-only NanayaF");
            Assert.IsFalse(NanayaF.Of(saju).CanUseInCurrentState(simA, saju), "Satsujinki must not be able to use PureNanaya-only NanayaF");
            Assert.IsFalse(NanayaF.Of(saju).ShouldHighlightBuildings(simA, saju));

            // Persists across death & round reset.
            simA.ForceKill(saju);
            simA.Step();
            Assert.AreEqual(TohnoEvolution.Satsujinki, dA.Evolution);

            // Path B: 100 Nanaya -> PureNanaya (permanently disables Tohno stance, hides F, resets Q on kill).
            var simB = new Simulation();
            var pure = SpawnTohno(simB, 0, Vector2.Zero);
            var victim = simB.Spawn(1, new Vector2(200f, 0f), 1000f, 340f, Loadouts.Vespa);
            var dB = TohnoShikiD.Of(pure);
            dB.NanayaBaseStacks = 100;
            simB.Step();
            Assert.IsTrue(dB.QteTrial.Active, "100 Nanaya stacks must launch the isolated QTE trial");
            Assert.AreEqual(TohnoEvolution.PureNanaya, dB.QteTrial.TargetEvolution);
            CompleteQteTrialWithVictory(simB, pure);
            Assert.AreEqual(TohnoEvolution.PureNanaya, dB.Evolution);
            Assert.IsTrue(TohnoShikiD.IsNanayaStance(pure));
            Assert.IsTrue(dB.IsPassiveFor(pure), "PureNanaya must disable active D toggle");
            Assert.IsFalse(dB.CanUseInCurrentState(simB, pure));
            Assert.IsTrue(simB.IsSlotVisible(pure, slots[4]), "PureNanaya must expose NanayaF on F slot");
            Assert.IsInstanceOf<NanayaF>(simB.ActiveForm(pure, slots[4]));

            NanayaQ.Of(pure).CooldownRemaining = 5f;
            simB.ApplyDamage(pure, victim, victim.MaxHealth + 100f);
            Assert.AreEqual(0f, NanayaQ.Of(pure).CooldownRemaining, 1e-4f, "PureNanaya kill must reset NanayaQ");

            // Snapshot round-trip preserves Evolution.
            var cloneB = CloneSnapshot(simB);
            Assert.AreEqual(TohnoEvolution.PureNanaya, TohnoShikiD.Of(cloneB.GetUnit(pure.Id)).Evolution);
        }

        [Test]
        public void SatsujinkiF_DeathFissureBanishesDropsAndRespectsComboProtection()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 4000f, 340f, Loadouts.Vespa);
            var protectedEnemy = sim.Spawn(1, new Vector2(430f, 30f), 4000f, 340f, Loadouts.Vespa);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var d = TohnoShikiD.Of(shiki);
            var sf = SatsujinkiF.Of(shiki);

            // Exact jo_fbt YY_F2 (A04D) parity parameters.
            Assert.AreEqual(3, sf.CombatLevel);
            Assert.AreEqual(900f, sf.MaxRange, 1e-3f);
            Assert.AreEqual(0.28f, sf.DiveDuration, 1e-3f);
            Assert.AreEqual(420f, sf.PeakHeight, 1e-3f);
            Assert.AreEqual(0.24f, sf.LandingFreezeDuration, 1e-3f);
            Assert.AreEqual(1.50f, sf.ImpactStunDuration, 1e-3f);
            Assert.AreEqual(2.00f, sf.SlamStunDuration, 1e-3f);

            // Cannot cast before TrueTohno evolution (nor in Satsujinki).
            Assert.IsFalse(sim.Apply(shiki, Order.Cast(slots[4], new Vector2(300f, 0f))));
            ((ISandboxPresetAbility)d).ApplySandboxPreset(sim, shiki, 6);
            Assert.AreEqual(TohnoEvolution.Satsujinki, d.Evolution);
            Assert.IsFalse(sim.Apply(shiki, Order.Cast(slots[4], new Vector2(300f, 0f))), "Satsujinki must not cast TrueTohno F");

            ((ISandboxPresetAbility)d).ApplySandboxPreset(sim, shiki, 8);
            Assert.AreEqual(TohnoEvolution.TrueTohno, d.Evolution);

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], new Vector2(300f, 0f))));
            Assert.AreEqual(SatsujinkiFPhase.Windup, sf.Phase);
            Assert.IsTrue(sf.IsDirectOnlyActive(shiki), "jo_fbt YY_F2 'A009' grants AoE immunity from Windup start");

            // Step through Windup (0.42 s) into Ascent (elevated height).
            StepSeconds(sim, 0.60f);
            Assert.AreEqual(SatsujinkiFPhase.Ascent, sf.Phase);
            Assert.IsTrue(sf.IsDirectOnlyActive(shiki));
            Assert.Greater(sim.UnitHeight(shiki), 50f, "SatsujinkiF must rise into the air during Ascent");

            // Step through Dive (0.28 s) + Landing -> Impact stuns enemy (1.50 s) and arms delayed fissure.
            StepSeconds(sim, 0.65f);
            Assert.IsTrue(sf.FissurePending, "Impact must arm 1.00 s delayed fissure");
            Assert.IsTrue(enemy.IsStunned, "Impact must stun enemy inside 400 u");
            Assert.IsFalse(sf.IsDirectOnlyActive(shiki), "AoE immunity ('A009') must end on landing");

            // Grant active ReactionCharm stun-guard right before delayed fissure erupts (testing fissure's own guard).
            var rc = sim.ApplyModifier<ReactionCharmModifier>(protectedEnemy, protectedEnemy, 10f);
            rc.CharmId = (ItemId)1;
            rc.Triggered = true;
            rc.TriggerDelayRemaining = 2.0f;
            rc.StunGuardActive = true;

            // Step past 1.00 s delayed fissure eruption -> enemy banished, ReactionCharm enemy NOT banished!
            StepSeconds(sim, 1.10f);
            Assert.IsFalse(sf.FissurePending);
            var banish = TohnoVoidBanishModifier.Of(enemy);
            Assert.IsNotNull(banish, "Delayed fissure must banish enemy into the void");
            Assert.IsTrue(enemy.IsHiddenFromMap, "Banished enemy must be hidden from map");
            Assert.IsNull(TohnoVoidBanishModifier.Of(protectedEnemy), "SatsujinkiF must respect ReactionCharm stun guard");

            // Snapshot round-trip mid-banish must preserve TohnoVoidBanishModifier cleanly.
            var clone = CloneSnapshot(sim);
            var clonedBanish = TohnoVoidBanishModifier.Of(clone.GetUnit(enemy.Id));
            Assert.IsNotNull(clonedBanish);
            Assert.AreEqual(TohnoVoidBanishModifier.StageBanished, clonedBanish.Stage);

            // Step to end of 5.0 s banish -> enemy reappears high in the sky falling.
            StepSeconds(sim, 5.05f);
            Assert.IsFalse(enemy.IsHiddenFromMap, "Enemy must reappear for sky drop");
            Assert.Greater(sim.UnitHeight(enemy), 100f, "Reappeared enemy must drop from sky height");

            // Step past 0.50 s sky drop -> slam damage + 2.00 s stun!
            float hpBeforeSlam = enemy.Health;
            StepSeconds(sim, 0.65f);
            Assert.IsNull(TohnoVoidBanishModifier.Of(enemy));
            Assert.Less(enemy.Health, hpBeforeSlam, "Sky slam must deal heavy magical damage");
            Assert.IsTrue(enemy.IsStunned, "Sky slam must apply 2.00 s post-landing stun");
        }

        [Test]
        public void SatsujinkiF_InterruptSafety_Lvl4DashImmunityDirectStunAbortAndCasterDeathFissure()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 4000f, 340f, Loadouts.Vespa);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var d = TohnoShikiD.Of(shiki);
            var sf = SatsujinkiF.Of(shiki);

            ((ISandboxPresetAbility)d).ApplySandboxPreset(sim, shiki, 8);
            Assert.AreEqual(TohnoEvolution.TrueTohno, d.Evolution);

            // 1) LVL 3 SatsujinkiF fissure must NOT banish an enemy inside a higher-LVL (LVL 4) dash.
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], new Vector2(300f, 0f))));
            StepSeconds(sim, 1.25f); // Land & arm 1.00 s delayed fissure
            Assert.IsTrue(sf.FissurePending);
            sim.Dispel(enemy, strong: true, buffs: false, debuffs: true);
            StepSeconds(sim, 0.85f); // Right before 1.00 s fissure erupts
            sim.StartDash(enemy, null, new Vector2(450f, 0f), 100f, new DashParams { Duration = 0.50f, Level = 4 });
            StepSeconds(sim, 0.25f); // Fissure erupts while enemy is in LVL 4 dash
            Assert.IsFalse(sf.FissurePending);
            Assert.IsNull(TohnoVoidBanishModifier.Of(enemy), "SatsujinkiF LVL 3 fissure must not banish enemy in LVL 4 dash");

            // 2) AoE stun during Windup does NOT interrupt (direct-only 'A009'), whereas direct stun during Ascent cleanly aborts & settles height to 0.
            sf.CooldownRemaining = 0f;
            shiki.Position = Vector2.Zero;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], new Vector2(700f, 0f))));
            StepSeconds(sim, 0.15f); // In Windup
            Assert.AreEqual(SatsujinkiFPhase.Windup, sf.Phase);
            sim.ApplyModifier<StunModifier>(shiki, enemy, 0.40f, isDirect: false);
            sim.Step();
            Assert.AreEqual(SatsujinkiFPhase.Windup, sf.Phase, "AoE stun during Windup must not interrupt SatsujinkiF");

            StepSeconds(sim, 0.45f); // In Ascent
            Assert.AreEqual(SatsujinkiFPhase.Ascent, sf.Phase);
            Assert.Greater(sim.UnitHeight(shiki), 50f);
            sim.ApplyModifier<StunModifier>(shiki, enemy, 0.40f, isDirect: true);
            sim.Step();
            Assert.AreEqual(SatsujinkiFPhase.None, sf.Phase, "Direct stun during Ascent must cleanly abort SatsujinkiF");
            Assert.AreEqual(0f, sim.UnitHeight(shiki), 1e-3f, "Aborted SatsujinkiF must settle CasterHeight to 0");

            // 3) If Satsujinki dies after landing while the fissure is pending, the fissure still erupts and slams the victim.
            sim.Dispel(shiki, strong: true, buffs: false, debuffs: true);
            sf.CooldownRemaining = 0f;
            shiki.Position = Vector2.Zero;
            enemy.Position = new Vector2(400f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], new Vector2(300f, 0f))));
            StepSeconds(sim, 1.25f);
            Assert.IsTrue(sf.FissurePending);
            sim.ForceKill(shiki);
            StepSeconds(sim, 1.15f);
            Assert.IsFalse(sf.FissurePending);
            Assert.IsNotNull(TohnoVoidBanishModifier.Of(enemy), "Pending fissure must still erupt & banish after caster dies");
        }

        static int CompleteQteTrialWithVictory(Simulation sim, Unit shiki)
        {
            var d = TohnoShikiD.Of(shiki);
            var trial = d.QteTrial;
            int safetyTicks = TestTime.Ticks(35f);
            int maxHits = trial.HitsLanded;
            for (int t = 0; t < safetyTicks && trial.Active; t++)
            {
                if (TohnoQteTrial.IsTimingBeat(trial.Phase)
                    && !trial.PromptResolved
                    && TohnoQteTrial.TryGetBeatSpec(trial.Opponent, trial.Phase, out var beat))
                {
                    float progress = trial.CurrentWindowProgress;
                    if (progress >= beat.SweetSpotCenter - 0.02f)
                        Assert.IsTrue(sim.Apply(shiki, Order.QteInput(beat.Key)));
                }
                else if (trial.Phase == TohnoQtePhase.Clash && (t % 3 == 0))
                {
                    Assert.IsTrue(sim.Apply(shiki, Order.QteInput(QteKey.Space)));
                }
                if (trial.HitsLanded > maxHits) maxHits = trial.HitsLanded;
                sim.Step();
            }
            Assert.IsFalse(trial.Active, "QTE trial must complete within 35 simulated seconds");
            return maxHits;
        }

        [Test]
        public void QteTrial_FullVictory_IsolatesFromFuyuki_RoundTripsSnapshot_AndEvolves()
        {
            var sim = new Simulation();
            var startPos = new Vector2(320f, -180f);
            var shiki = SpawnTohno(sim, 0, startPos);
            var enemy = sim.Spawn(1, startPos + new Vector2(120f, 0f), 2000f, 340f, Loadouts.Vespa);
            var d = TohnoShikiD.Of(shiki);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);

            // 100 Nanaya stacks -> PureNanaya route vs EnemyNanaya (12 two-way timing acts with repeated keys, no static Space Clash).
            d.NanayaBaseStacks = 100;
            sim.Step();

            Assert.IsTrue(d.QteTrial.Active);
            Assert.AreEqual(TohnoEvolution.PureNanaya, d.QteTrial.TargetEvolution);
            Assert.AreEqual(TohnoQteOpponent.EnemyNanaya, d.QteTrial.Opponent);
            Assert.AreEqual(TohnoQtePhase.Intro, d.QteTrial.Phase);
            Assert.IsFalse(TohnoQteTrial.UsesClashPhase(TohnoQteOpponent.EnemyNanaya));
            Assert.AreEqual(12, d.QteTrial.CurrentTotalBeats);
            Assert.AreEqual(5, d.QteTrial.CurrentMaxMisses);
            Assert.AreEqual(TohnoEvolution.None, d.Evolution, "Evolution must not apply before QTE finishes");

            // Complete Fuyuki isolation while inside Mindscape arena.
            Assert.IsTrue(shiki.IsHiddenFromMap);
            Assert.IsTrue(shiki.IsComboProtected);
            Assert.IsTrue(shiki.IsComboAnchored);
            Assert.IsFalse(shiki.IsTargetable);
            Assert.IsTrue(((ICaptureZoneExcludedAbility)d).IsExcludedFromCaptureZone(shiki));
            float hpBefore = shiki.Health;
            sim.ApplyDamage(enemy, shiki, 500f);
            Assert.AreEqual(hpBefore, shiki.Health, 1e-3f, "Enemies must not damage Tohno while inside QTE arena");
            sim.ApplyModifier<StunModifier>(shiki, enemy, 2f, isDirect: true);
            Assert.IsFalse(shiki.IsStunned, "Enemy stuns must not pierce QTE Mindscape isolation");
            Assert.IsFalse(sim.Apply(shiki, Order.Cast(slots[0], Vector2.Zero)), "Normal casts must be blocked during QTE");

            // Step into Beat1 sweet spot (0.28 + 0.72 * 0.76 = 0.827 s) and hit Perfect [Q], then round-trip snapshot mid-trial!
            StepSeconds(sim, TohnoQteTrial.NanayaIntroDuration + 0.83f);
            Assert.AreEqual(TohnoQtePhase.Beat1, d.QteTrial.Phase);
            Assert.AreEqual(QtePromptRole.Defense, d.QteTrial.BuildHudState(d.QteFailStackPenalty).PromptRole);
            Assert.IsTrue(sim.Apply(shiki, Order.QteInput(QteKey.Q)));
            Assert.IsTrue(d.QteTrial.PromptResolved);
            Assert.AreEqual(QteJudge.Perfect, d.QteTrial.LastJudge);
            Assert.AreEqual(1, d.QteTrial.PerfectCount);

            var clone = CloneSnapshot(sim);
            var clonedD = TohnoShikiD.Of(clone.GetUnit(shiki.Id));
            Assert.IsTrue(clonedD.QteTrial.Active);
            Assert.AreEqual(TohnoQtePhase.Beat1, clonedD.QteTrial.Phase);
            Assert.AreEqual(TohnoQteOpponent.EnemyNanaya, clonedD.QteTrial.Opponent);
            Assert.AreEqual(QteJudge.Perfect, clonedD.QteTrial.LastJudge);
            Assert.AreEqual(d.QteTrial.JudgeSeq, clonedD.QteTrial.JudgeSeq);
            Assert.AreEqual(startPos.X, clonedD.QteTrial.ReturnPosition.X, 1e-2f);
            Assert.AreEqual(startPos.Y, clonedD.QteTrial.ReturnPosition.Y, 1e-2f);

            // Step into Beat2 (repeated [Q] Defense chain), hit [Q], then confirm Beat3 is [W] Offense!
            StepSeconds(sim, 0.62f);
            Assert.AreEqual(TohnoQtePhase.Beat2, d.QteTrial.Phase);
            Assert.AreEqual(QtePromptRole.Defense, d.QteTrial.BuildHudState(d.QteFailStackPenalty).PromptRole);
            StepSeconds(sim, 0.66f);
            Assert.IsTrue(sim.Apply(shiki, Order.QteInput(QteKey.Q)));
            StepSeconds(sim, 0.60f);
            Assert.AreEqual(TohnoQtePhase.Beat3, d.QteTrial.Phase);
            Assert.AreEqual(QtePromptRole.Offense, d.QteTrial.BuildHudState(d.QteFailStackPenalty).PromptRole);

            int totalHits = CompleteQteTrialWithVictory(sim, shiki);
            Assert.IsFalse(d.QteTrial.Active);
            Assert.IsFalse(shiki.IsHiddenFromMap);
            Assert.AreEqual(TohnoEvolution.PureNanaya, d.Evolution);
            Assert.AreEqual(12, totalHits, "All 12 Nanaya timing acts must resolve as hits without a Clash phase");
            Assert.AreEqual(startPos.X, shiki.Position.X, 1e-1f);
            Assert.AreEqual(startPos.Y, shiki.Position.Y, 1e-1f);
        }

        [Test]
        public void QteTrial_Failure_RollsBackStacksAndRoutesAllThreeOpponents()
        {
            var sim = new Simulation();
            var startPos = new Vector2(-240f, 150f);
            var shiki = SpawnTohno(sim, 0, startPos);
            var d = TohnoShikiD.Of(shiki);

            // 1) PureNanaya route (vs EnemyNanaya): late-press Miss is reachable, and missing 5 beats exits via OutroFail with -25 stack rollback.
            d.NanayaBaseStacks = 100;
            sim.Step();
            Assert.IsTrue(d.QteTrial.Active);
            Assert.AreEqual(TohnoEvolution.PureNanaya, d.QteTrial.TargetEvolution);
            Assert.AreEqual(TohnoQteOpponent.EnemyNanaya, d.QteTrial.Opponent);

            // Press right at progress ~0.975 (past SweetSpot + GoodHalfWidth = 0.96) -> must honestly judge as late Miss!
            Assert.IsTrue(TohnoQteTrial.TryGetBeatSpec(TohnoQteOpponent.EnemyNanaya, TohnoQtePhase.Beat1, out var beat1));
            float latePressElapsed = beat1.WindowStart + (beat1.WindowEnd - beat1.WindowStart) * 0.975f;
            StepSeconds(sim, TohnoQteTrial.NanayaIntroDuration + latePressElapsed);
            Assert.AreEqual(TohnoQtePhase.Beat1, d.QteTrial.Phase);
            Assert.IsTrue(sim.Apply(shiki, Order.QteInput(QteKey.Q)));
            Assert.AreEqual(QteJudge.Miss, d.QteTrial.LastJudge, "Late press past SweetSpot+GoodHalfWidth must register as Miss");
            Assert.AreEqual(1, d.QteTrial.MissCount);

            StepSeconds(sim, 14.0f);
            Assert.IsFalse(d.QteTrial.Active, "Failing 5 timing acts on Nanaya route must exit QTE via OutroFail");
            Assert.IsFalse(shiki.IsHiddenFromMap);
            Assert.AreEqual(TohnoEvolution.None, d.Evolution, "Failed QTE must not grant evolution");
            Assert.AreEqual(100 - d.QteFailStackPenalty, d.NanayaStacks(shiki), "Failed QTE must roll back stacks by QteFailStackPenalty");
            Assert.AreEqual(startPos.X, shiki.Position.X, 1e-1f);
            Assert.AreEqual(startPos.Y, shiki.Position.Y, 1e-1f);

            // 2) TrueTohno route (preset 11) -> fights EnemyTohno (12-act Nanaya vs Tohno + interactive G4 climax, no Clash!).
            ((ISandboxPresetAbility)d).ApplySandboxPreset(sim, shiki, 11);
            Assert.IsTrue(d.QteTrial.Active);
            Assert.AreEqual(TohnoEvolution.TrueTohno, d.QteTrial.TargetEvolution);
            Assert.AreEqual(TohnoQteOpponent.EnemyTohno, d.QteTrial.Opponent);
            Assert.IsFalse(TohnoQteTrial.UsesClashPhase(TohnoQteOpponent.EnemyTohno));
            Assert.AreEqual(12, d.QteTrial.CurrentTotalBeats);
            Assert.AreEqual(5, d.QteTrial.CurrentMaxMisses);
            Assert.AreEqual(12, CompleteQteTrialWithVictory(sim, shiki), "EnemyTohno route must resolve all 12 timing acts");
            Assert.AreEqual(TohnoEvolution.TrueTohno, d.Evolution);

            // 3) Satsujinki route (preset 10) -> fights EnemyBoth (Nanaya & Tohno 2v1)!
            ((ISandboxPresetAbility)d).ApplySandboxPreset(sim, shiki, 10);
            Assert.IsTrue(d.QteTrial.Active);
            Assert.AreEqual(TohnoEvolution.Satsujinki, d.QteTrial.TargetEvolution);
            Assert.AreEqual(TohnoQteOpponent.EnemyBoth, d.QteTrial.Opponent);
            var clone = CloneSnapshot(sim);
            Assert.AreEqual(TohnoQteOpponent.EnemyBoth, TohnoShikiD.Of(clone.GetUnit(shiki.Id)).QteTrial.Opponent);
            CompleteQteTrialWithVictory(sim, shiki);
            Assert.AreEqual(TohnoEvolution.Satsujinki, d.Evolution);
        }

        [Test]
        public void QteTrial_InterruptSafety_DefersDuringEnemyStunAndAbortsCleanlyOnRoundReset()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(180f, 0f), 2000f, 340f, Loadouts.Vespa);
            var d = TohnoShikiD.Of(shiki);

            // Stun Tohno BEFORE he reaches 100 stacks: hitting 100 must NOT pull him out of enemy CC!
            sim.ApplyModifier<StunModifier>(shiki, enemy, 0.50f, isDirect: true);
            d.TohnoStacks = 100;
            sim.Step();
            Assert.IsFalse(d.QteTrial.Active, "QTE must not trigger while Tohno is stunned by an enemy");
            Assert.IsTrue(shiki.IsStunned);

            // Once stun expires cleanly, QTE triggers automatically.
            StepSeconds(sim, 0.55f);
            Assert.IsTrue(d.QteTrial.Active, "QTE must trigger cleanly once enemy stun finishes");

            // Round reset mid-QTE must cleanly clear hidden/protected state with zero leaks.
            d.OnRoundReset(sim, shiki);
            Assert.IsFalse(d.QteTrial.Active);
            Assert.IsFalse(shiki.IsHiddenFromMap);
            Assert.IsFalse(shiki.IsComboProtected);
            Assert.IsFalse(shiki.IsComboAnchored);
        }

        [Test]
        public void QteTrial_InputPacket_RoundTripsQteInputOrder()
        {
            var src = new System.Collections.Generic.List<InputFrame>
            {
                new InputFrame(42u, Order.QteInput(QteKey.R)),
                new InputFrame(43u, Order.QteInput(QteKey.Space)),
            };
            byte[] bytes = InputPacket.Write(src);
            var dst = new System.Collections.Generic.List<InputFrame>();
            Assert.IsTrue(InputPacket.TryRead(bytes, dst));
            Assert.AreEqual(2, dst.Count);
            Assert.AreEqual(OrderKind.QteInput, dst[0].Order.Kind);
            Assert.AreEqual((int)QteKey.R, dst[0].Order.AbilityIndex);
            Assert.AreEqual(OrderKind.QteInput, dst[1].Order.Kind);
            Assert.AreEqual((int)QteKey.Space, dst[1].Order.AbilityIndex);
        }

        // 48x48 walkable arena (cell=64, origin=(-1536,-1536)) with 3 distinct 4x4 buildings flanking a central street.
        static MapNavGrid CreateThreeBuildingArena()
        {
            const int W = 48;
            const int H = 48;
            const float Cell = 64f;
            const float Ox = -W * 0.5f * Cell;
            const float Oy = -H * 0.5f * Cell;
            var flags = new byte[W * H];
            var zones = new byte[W * H];
            var heights = new float[W * H];
            for (int r = 0; r < H; r++)
            for (int c = 0; c < W; c++)
            {
                int idx = r * W + c;
                bool b0 = c >= 14 && c <= 17 && r >= 22 && r <= 25; // West building (~ -512, 0)
                bool b1 = c >= 28 && c <= 31 && r >= 22 && r <= 25; // East building (~ +384, 0)
                bool b2 = c >= 21 && c <= 24 && r >= 30 && r <= 33; // North building (~ -64, +512)
                if (b0 || b1 || b2)
                {
                    flags[idx] = MapNavGrid.NavSightBlocked;
                    zones[idx] = MapNavGrid.ZoneOutside;
                }
                else
                {
                    flags[idx] = MapNavGrid.NavWalkable;
                    zones[idx] = MapNavGrid.ZoneArena;
                }
            }
            return MapNavGrid.Create(W, H, Cell, Ox, Oy, W, H, Cell, flags, zones, heights);
        }

        static void EvolveToPureNanaya(Simulation sim, Unit shiki)
        {
            ((ISandboxPresetAbility)TohnoShikiD.Of(shiki)).ApplySandboxPreset(sim, shiki, 7);
        }

        [Test]
        public void NanayaF_ClimbPlanWallChainAndExecute_SlicesAlleywayEnemyWithEscalatingBounces()
        {
            var nav = CreateThreeBuildingArena();
            var sim = new Simulation { Nav = nav };
            Assert.AreEqual(3, nav.BuildingCount);
            var bWest = nav.GetBuilding(0);
            var bEast = nav.GetBuilding(1);
            var bNorth = nav.GetBuilding(2);

            var shiki = SpawnTohno(sim, 0, new Vector2(-200f, 0f));
            var enemy = sim.Spawn(1, new Vector2(-64f, 0f), 4000f, 340f);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);

            // Base Nanaya stance (pre-evolution): F slot is hidden and NanayaF cannot be cast or highlight buildings.
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsFalse(sim.IsSlotVisible(shiki, slots[4]), "F slot must be hidden in base Nanaya stance before PureNanaya");
            Assert.IsFalse(sim.Apply(shiki, Order.CastLine(slots[4], bWest.Center, 360f)), "Base Nanaya stance must not cast NanayaF");
            Assert.IsFalse(NanayaF.Of(shiki).ShouldHighlightBuildings(sim, shiki), "Base Nanaya stance must not highlight buildings");

            // Evolve to PureNanaya: F slot reveals NanayaF.
            EvolveToPureNanaya(sim, shiki);
            Assert.IsTrue(sim.IsSlotVisible(shiki, slots[4]), "NanayaF must be visible in PureNanaya form");
            var nf = sim.ActiveForm(shiki, slots[4]) as NanayaF;
            Assert.IsNotNull(nf);
            Assert.IsTrue(nf.ShouldHighlightBuildings(sim, shiki));

            // Clicking open ground fails CanTarget cleanly without cooldown.
            Assert.IsFalse(sim.Apply(shiki, Order.Cast(slots[4], new Vector2(0f, -600f))));
            Assert.AreEqual(NanayaFPhase.None, nf.Phase);
            Assert.AreEqual(0f, nf.CooldownRemaining, 1e-4f);

            // Cast F onto West building with 360 u roof height -> climbs and enters Planning.
            Assert.IsTrue(sim.Apply(shiki, Order.CastLine(slots[4], bWest.Center, 360f)));
            Assert.AreEqual(NanayaFPhase.Climbing, nf.Phase);
            Assert.IsTrue(shiki.IsDirectOnly);

            StepSeconds(sim, 0.50f);
            Assert.AreEqual(NanayaFPhase.Planning, nf.Phase);
            Assert.Greater(sim.UnitHeight(shiki), 250f, "Nanaya must perch elevated on the roof");
            Assert.AreEqual(1, nf.Nodes.Count);
            Assert.IsInstanceOf<NanayaFRouteOrder>(sim.ActiveForm(shiki, slots[0]));
            Assert.IsInstanceOf<NanayaFRouteOrder>(sim.ActiveForm(shiki, slots[1]));

            // Cannot bounce onto the exact same building twice in a row.
            Assert.IsFalse(nf.IsNextBounceBuildingValid(sim, shiki, bWest.Id, out _));
            Assert.IsFalse(sim.Apply(shiki, Order.CastLine(slots[0], bWest.Center, 300f)));
            Assert.AreEqual(1, nf.Nodes.Count, "Same building click must not add a bounce node");

            // Q -> East building (bounce 1, crosses enemy in the street!)
            Assert.IsTrue(sim.Apply(shiki, Order.CastLine(slots[0], bEast.Center, 320f)));
            Assert.AreEqual(2, nf.Nodes.Count);
            Assert.AreEqual(1, nf.WallBouncesPlanned);

            // Q -> North building (bounce 2)
            Assert.IsTrue(sim.Apply(shiki, Order.CastLine(slots[0], bNorth.Center, 300f)));
            Assert.AreEqual(3, nf.Nodes.Count);
            Assert.AreEqual(2, nf.WallBouncesPlanned);

            // W -> final dive back south across the enemy to (0, -320)!
            float hpBefore = enemy.Health;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[1], new Vector2(-64f, -320f))));
            Assert.AreEqual(NanayaFPhase.Dashing, nf.Phase);
            Assert.AreEqual(4, nf.Nodes.Count);
            Assert.Greater(nf.CooldownRemaining, nf.Cooldown * 0.9f, "Launching chain must start full cooldown");

            int nfIdx = SlotIdx(shiki, nf);
            int wallKickCues = 0;
            int hitCues = 0;
            int landCues = 0;
            int steps = TestTime.Ticks(2.40f);
            for (int i = 0; i < steps; i++)
            {
                sim.Step();
                wallKickCues += CountCueThisTick(sim, shiki.Id, nfIdx, NanayaF.CueWallKick);
                hitCues += CountCueThisTick(sim, shiki.Id, nfIdx, NanayaF.CueSegmentHit)
                    + CountCueThisTick(sim, shiki.Id, nfIdx, NanayaF.CueFinalStrike);
                landCues += CountCueThisTick(sim, shiki.Id, nfIdx, NanayaF.CueLandFinish)
                    + CountCueThisTick(sim, shiki.Id, nfIdx, NanayaF.CueFinalStrike);
            }
            Assert.AreEqual(NanayaFPhase.None, nf.Phase, "Chain must complete cleanly onto ground");
            Assert.AreEqual(0f, sim.UnitHeight(shiki), 1e-3f);
            Assert.IsTrue(nav.IsWalkablePoint(shiki.Position.X, shiki.Position.Y), "Landing spot must be walkable");
            Assert.Less(enemy.Health, hpBefore, "Enemy standing in the street between buildings must take damage");
            Assert.AreEqual(2, wallKickCues, "Two wall-kick rebounds (East & North) must each emit CueWallKick");
            Assert.GreaterOrEqual(hitCues, 2, "Alleyway enemy must be sliced across both crossings");
            Assert.AreEqual(1, landCues, "Final landing must emit CueLandFinish");
        }

        [Test]
        public void NanayaF_CancelAndStunInterrupt_SettleSafelyToWalkableGroundWithCancelCooldown()
        {
            var nav = CreateThreeBuildingArena();
            var sim = new Simulation { Nav = nav };
            var bWest = nav.GetBuilding(0);

            var shiki = SpawnTohno(sim, 0, new Vector2(-200f, 0f));
            var enemy = sim.Spawn(1, new Vector2(-100f, 0f), 2000f, 340f);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            EvolveToPureNanaya(sim, shiki);
            var nf = NanayaF.Of(shiki);

            // Climb and then press Stop to cancel -> drops onto walkable ground with CancelCooldown.
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], bWest.Center)));
            StepSeconds(sim, 0.50f);
            Assert.AreEqual(NanayaFPhase.Planning, nf.Phase);

            Assert.IsTrue(sim.Apply(shiki, Order.Stop()));
            Assert.AreEqual(NanayaFPhase.None, nf.Phase);
            Assert.AreEqual(0f, sim.UnitHeight(shiki), 1e-3f);
            Assert.IsTrue(nav.IsWalkablePoint(shiki.Position.X, shiki.Position.Y));
            Assert.AreEqual(nf.CancelCooldown, nf.CooldownRemaining, 0.05f, "Cancel must apply short cancel cooldown");

            // Reset CD, climb again, and get hit by a direct stun -> aborts cleanly to walkable ground.
            nf.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], bWest.Center)));
            StepSeconds(sim, 0.50f);
            Assert.AreEqual(NanayaFPhase.Planning, nf.Phase);

            sim.ApplyModifier<StunModifier>(shiki, enemy, 0.80f, isDirect: true);
            sim.Step();
            Assert.AreEqual(NanayaFPhase.None, nf.Phase, "Direct stun on roof must abort planning cleanly");
            Assert.AreEqual(0f, sim.UnitHeight(shiki), 1e-3f);
            Assert.IsTrue(nav.IsWalkablePoint(shiki.Position.X, shiki.Position.Y));
        }

        [Test]
        public void NanayaF_SnapshotRoundTrip_PreservesPlannedNodesAndHeight()
        {
            var nav = CreateThreeBuildingArena();
            var sim = new Simulation { Nav = nav };
            var bWest = nav.GetBuilding(0);
            var bEast = nav.GetBuilding(1);

            var shiki = SpawnTohno(sim, 0, new Vector2(-200f, 0f));
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            EvolveToPureNanaya(sim, shiki);
            var nf = NanayaF.Of(shiki);

            Assert.IsTrue(sim.Apply(shiki, Order.CastLine(slots[4], bWest.Center, 340f)));
            StepSeconds(sim, 0.50f);
            Assert.IsTrue(sim.Apply(shiki, Order.CastLine(slots[0], bEast.Center, 280f)));
            Assert.AreEqual(2, nf.Nodes.Count);

            var clone = CloneSnapshot(sim);
            var cloneNf = NanayaF.Of(clone.GetUnit(shiki.Id));
            Assert.AreEqual(NanayaFPhase.Planning, cloneNf.Phase);
            Assert.AreEqual(2, cloneNf.Nodes.Count);
            Assert.AreEqual(nf.PerchBuildingId, cloneNf.PerchBuildingId);
            Assert.AreEqual(nf.PerchHeight, cloneNf.PerchHeight, 1e-3f);
            Assert.AreEqual(nf.Nodes[1].BuildingId, cloneNf.Nodes[1].BuildingId);
            Assert.AreEqual(nf.Nodes[1].Height, cloneNf.Nodes[1].Height, 1e-3f);
        }

        [Test]
        public void NanayaF_LiveWallToWallVault_JumpsAcrossBuildingsAndResetsPlanWindow()
        {
            var nav = CreateThreeBuildingArena();
            var sim = new Simulation { Nav = nav };
            var bWest = nav.GetBuilding(0);
            var bEast = nav.GetBuilding(1);
            var bNorth = nav.GetBuilding(2);

            var shiki = SpawnTohno(sim, 0, new Vector2(-200f, 0f));
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            EvolveToPureNanaya(sim, shiki);
            var nf = NanayaF.Of(shiki);
            int nfIdx = SlotIdx(shiki, nf);

            // Climb West building.
            Assert.IsTrue(sim.Apply(shiki, Order.CastLine(slots[4], bWest.Center, 340f)));
            StepSeconds(sim, 0.50f);
            Assert.AreEqual(NanayaFPhase.Planning, nf.Phase);
            Assert.AreEqual(bWest.Id, nf.PerchBuildingId);

            // Let half of planning timer elapse, then press F onto East building to vault live!
            StepSeconds(sim, 1.50f);
            Assert.Greater(nf.Timer, 1.0f);
            Assert.IsTrue(sim.Apply(shiki, Order.CastLine(slots[4], bEast.Center, 420f)));
            Assert.AreEqual(NanayaFPhase.Vaulting, nf.Phase);
            Assert.AreEqual(1, nf.VaultsUsed);
            Assert.AreEqual(1, CountCueThisTick(sim, shiki.Id, nfIdx, NanayaF.CueVault));

            // Mid-vault snapshot round-trip preserves Vaulting state & VaultsUsed.
            StepSeconds(sim, 0.22f);
            Assert.Greater(sim.UnitHeight(shiki), 420f, "Mid-vault arc must clear both rooftops");
            var clone = CloneSnapshot(sim);
            var cloneNf = NanayaF.Of(clone.GetUnit(shiki.Id));
            Assert.AreEqual(NanayaFPhase.Vaulting, cloneNf.Phase);
            Assert.AreEqual(1, cloneNf.VaultsUsed);

            // Complete vault -> lands on East roof with refreshed planning timer!
            StepSeconds(sim, 0.30f);
            Assert.AreEqual(NanayaFPhase.Planning, nf.Phase);
            Assert.AreEqual(bEast.Id, nf.PerchBuildingId);
            Assert.Less(nf.Timer, 0.30f, "Landing on a new building must refresh the planning window");

            // Second live vault onto North building -> succeeds and updates PerchBuildingId.
            Assert.IsTrue(sim.Apply(shiki, Order.CastLine(slots[4], bNorth.Center, 360f)));
            Assert.AreEqual(NanayaFPhase.Vaulting, nf.Phase);
            Assert.AreEqual(2, nf.VaultsUsed);
            StepSeconds(sim, 0.65f);
            Assert.AreEqual(NanayaFPhase.Planning, nf.Phase);
            Assert.AreEqual(bNorth.Id, nf.PerchBuildingId);
        }

        [Test]
        public void NanayaF_BuildingSurfacePacking_RoundTripsRoofAndWallClingNormalsLosslessly()
        {
            // Roof perch (no normal)
            float packedRoof = BuildingSurfacePacking.Pack(385f, isWallCling: false, Vector2.Zero);
            var roofTarget = new CastTarget(Vector2.Zero, null, packedRoof, isVector: true);
            Assert.IsTrue(BuildingSurfacePacking.TryUnpack(roofTarget, out float rh, out bool rCling, out var rn, out bool rHasN));
            Assert.AreEqual(385f, rh, 1e-3f);
            Assert.IsFalse(rCling);
            Assert.IsFalse(rHasN);
            Assert.AreEqual(Vector2.Zero, rn);

            // Tall angled facade wall-cling (like Fuyuki #12 o_jp_office_4)
            var angled = Vector2.Normalize(new Vector2(-0.71f, -0.71f));
            float packedWall = BuildingSurfacePacking.Pack(268f, isWallCling: true, angled);
            var wallTarget = new CastTarget(Vector2.Zero, null, packedWall, isVector: true);
            Assert.IsTrue(BuildingSurfacePacking.TryUnpack(wallTarget, out float wh, out bool wCling, out var wn, out bool wHasN));
            Assert.AreEqual(268f, wh, 1e-3f);
            Assert.IsTrue(wCling);
            Assert.IsTrue(wHasN);
            Assert.Less(Vector2.Distance(angled, wn), 0.015f, "Packed normal must preserve angled facade within 1 degree");

            // Legacy Order.CastLine (isVector = false) compatibility
            var legacyTarget = new CastTarget(Vector2.Zero, null, 410f, isVector: false);
            Assert.IsTrue(BuildingSurfacePacking.TryUnpack(legacyTarget, out float lh, out bool lCling, out _, out bool lHasN));
            Assert.AreEqual(410f, lh, 1e-3f);
            Assert.IsFalse(lCling);
            Assert.IsFalse(lHasN);
        }

        [Test]
        public void NanayaF_ExteriorWallClingAndWallKickNormals_KeepPositionOutsideBuildingAndRoundTripSnapshot()
        {
            var nav = CreateThreeBuildingArena();
            var sim = new Simulation { Nav = nav };
            var bWest = nav.GetBuilding(0);
            var bEast = nav.GetBuilding(1);
            var bNorth = nav.GetBuilding(2);

            var shiki = SpawnTohno(sim, 0, new Vector2(-180f, 0f));
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            EvolveToPureNanaya(sim, shiki);
            var nf = NanayaF.Of(shiki);

            // Climb onto West building's exterior east-facing wall (42u strictly OUTSIDE bWest.Max.X).
            var westClingPos = new Vector2(bWest.Max.X + 42f, 0f);
            var westNormal = new Vector2(1f, 0f);
            float westPacked = BuildingSurfacePacking.Pack(270f, isWallCling: true, westNormal);
            Assert.IsTrue(sim.Apply(shiki, Order.CastVector(slots[4], westClingPos, westPacked)));
            Assert.AreEqual(NanayaFPhase.Climbing, nf.Phase);
            Assert.IsTrue(nf.PerchIsWallCling);
            Assert.AreEqual(westClingPos.X, nf.PerchPos.X, 1e-2f, "Wall-cling perch must stay strictly outside building edge");
            Assert.AreEqual(270f, nf.PerchHeight, 1e-2f);
            Assert.Less(Vector2.Distance(westNormal, nf.PerchNormal), 0.02f);

            StepSeconds(sim, 0.50f);
            Assert.AreEqual(NanayaFPhase.Planning, nf.Phase);
            Assert.Greater(Vector2.Dot(shiki.Facing, westNormal), 0.95f, "Wall-cling must face outward into street upon latching");
            Assert.AreEqual(1, nf.Nodes.Count);
            Assert.IsTrue(nf.Nodes[0].IsWallCling);
            Assert.Less(Vector2.Distance(westNormal, nf.Nodes[0].Normal), 0.02f);

            // Add Q exterior wall-kick on East building (42u outside bEast.Min.X) with angled outward normal.
            var eastKickPos = new Vector2(bEast.Min.X - 42f, 10f);
            var eastNormal = Vector2.Normalize(new Vector2(-0.85f, -0.52f));
            float eastPacked = BuildingSurfacePacking.Pack(245f, isWallCling: true, eastNormal);
            Assert.IsTrue(sim.Apply(shiki, Order.CastVector(slots[0], eastKickPos, eastPacked)));
            Assert.AreEqual(2, nf.Nodes.Count);
            Assert.AreEqual(eastKickPos.X, nf.Nodes[1].Pos.X, 1e-2f, "Wall-kick node must stay outside building facade");
            Assert.AreEqual(245f, nf.Nodes[1].Height, 1e-2f);
            Assert.IsTrue(nf.Nodes[1].IsWallCling);
            Assert.Less(Vector2.Distance(eastNormal, nf.Nodes[1].Normal), 0.02f);

            // Verify hero-agnostic IWallChainPreviewAbility exposes per-node normals cleanly.
            System.Span<Vector3> previewNormals = stackalloc Vector3[4];
            int nCount = ((IWallChainPreviewAbility)nf).GetWallChainNodeNormals(shiki, previewNormals);
            Assert.AreEqual(2, nCount);
            Assert.AreEqual(1f, previewNormals[0].Z, 1e-3f);
            Assert.AreEqual(1f, previewNormals[1].Z, 1e-3f);
            Assert.Less(Vector2.Distance(eastNormal, new Vector2(previewNormals[1].X, previewNormals[1].Y)), 0.02f);

            // Snapshot round-trip during Planning preserves wall-cling flags & normals.
            var planClone = CloneSnapshot(sim);
            var planCloneNf = NanayaF.Of(planClone.GetUnit(shiki.Id));
            Assert.IsTrue(planCloneNf.PerchIsWallCling);
            Assert.Less(Vector2.Distance(nf.PerchNormal, planCloneNf.PerchNormal), 1e-4f);
            Assert.AreEqual(2, planCloneNf.Nodes.Count);
            Assert.IsTrue(planCloneNf.Nodes[1].IsWallCling);
            Assert.Less(Vector2.Distance(nf.Nodes[1].Normal, planCloneNf.Nodes[1].Normal), 1e-4f);

            // Launch W chain and step until WallKickPause on East wall -> verify CurrentWallKickNormal + snapshot!
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[1], new Vector2(0f, -320f))));
            bool sawWallKickPause = false;
            for (int i = 0; i < TestTime.Ticks(1.5f); i++)
            {
                sim.Step();
                if (nf.Phase == NanayaFPhase.WallKickPause)
                {
                    sawWallKickPause = true;
                    Assert.Less(Vector2.Distance(eastNormal, nf.CurrentWallKickNormal), 0.02f);
                    var kickClone = CloneSnapshot(sim);
                    var kickCloneNf = NanayaF.Of(kickClone.GetUnit(shiki.Id));
                    Assert.AreEqual(NanayaFPhase.WallKickPause, kickCloneNf.Phase);
                    Assert.Less(Vector2.Distance(nf.CurrentWallKickNormal, kickCloneNf.CurrentWallKickNormal), 1e-4f);
                    break;
                }
            }
            Assert.IsTrue(sawWallKickPause, "Must enter WallKickPause at East exterior wall");

            // Finish chain -> cleanly grounded and wall-cling/normal state reset.
            StepSeconds(sim, 1.5f);
            Assert.AreEqual(NanayaFPhase.None, nf.Phase);
            Assert.IsFalse(nf.PerchIsWallCling);
            Assert.AreEqual(Vector2.Zero, nf.PerchNormal);
            Assert.AreEqual(Vector2.Zero, nf.CurrentWallKickNormal);
            Assert.AreEqual(0f, sim.UnitHeight(shiki), 1e-3f);
            Assert.IsTrue(nav.IsWalkablePoint(shiki.Position.X, shiki.Position.Y));

            // Live F->F vault from a Roof-Perch (bWest) onto an Exterior Wall-Cling (bNorth south facade).
            nf.CooldownRemaining = 0f;
            shiki.Position = new Vector2(-180f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.CastVector(slots[4], bWest.Center, BuildingSurfacePacking.Pack(340f, isWallCling: false, Vector2.Zero))));
            StepSeconds(sim, 0.50f);
            Assert.AreEqual(NanayaFPhase.Planning, nf.Phase);
            Assert.IsFalse(nf.PerchIsWallCling);

            var northClingPos = new Vector2(-64f, bNorth.Min.Y - 42f);
            var northNormal = new Vector2(0f, -1f);
            Assert.IsTrue(sim.Apply(shiki, Order.CastVector(slots[4], northClingPos, BuildingSurfacePacking.Pack(280f, isWallCling: true, northNormal))));
            Assert.AreEqual(NanayaFPhase.Vaulting, nf.Phase);
            StepSeconds(sim, 0.65f);
            Assert.AreEqual(NanayaFPhase.Planning, nf.Phase);
            Assert.IsTrue(nf.PerchIsWallCling);
            Assert.AreEqual(bNorth.Id, nf.PerchBuildingId);
            Assert.Less(Vector2.Distance(northNormal, nf.PerchNormal), 0.02f);

            // Cancel from wall-cling drops cleanly to walkable ground.
            Assert.IsTrue(sim.Apply(shiki, Order.Stop()));
            Assert.AreEqual(NanayaFPhase.None, nf.Phase);
            Assert.IsFalse(nf.PerchIsWallCling);
            Assert.IsTrue(nav.IsWalkablePoint(shiki.Position.X, shiki.Position.Y));
        }

        [Test]
        public void NanayaF_ForwardHitTiming_TriggersNearContactNotEarly()
        {
            var nav = CreateThreeBuildingArena();
            var sim = new Simulation { Nav = nav };
            var bWest = nav.GetBuilding(0);
            var bEast = nav.GetBuilding(1);

            var shiki = SpawnTohno(sim, 0, new Vector2(-200f, 0f));
            var enemy = sim.Spawn(1, new Vector2(0f, 0f), 4000f, 340f);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            EvolveToPureNanaya(sim, shiki);
            var nf = NanayaF.Of(shiki);
            int nfIdx = SlotIdx(shiki, nf);

            Assert.GreaterOrEqual(nf.ClimbRange, 1000f);
            Assert.GreaterOrEqual(nf.VaultRange, 1600f);
            Assert.GreaterOrEqual(nf.BounceRange, 1500f);
            Assert.Less(nf.FinalDiveRange, nf.BounceRange);
            Assert.LessOrEqual(nf.DashHitForwardRadius, 55f);

            Assert.IsTrue(sim.Apply(shiki, Order.CastLine(slots[4], bWest.Center, 320f)));
            StepSeconds(sim, 0.50f);
            Assert.AreEqual(NanayaFPhase.Planning, nf.Phase);
            Assert.IsTrue(sim.Apply(shiki, Order.CastLine(slots[0], bEast.Center, 260f)));
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[1], new Vector2(0f, -320f))));

            float distAtHit = -1f;
            for (int i = 0; i < TestTime.Ticks(1.0f); i++)
            {
                sim.Step();
                if (CountCueThisTick(sim, shiki.Id, nfIdx, NanayaF.CueSegmentHit) > 0)
                {
                    distAtHit = Vector2.Distance(shiki.Position, enemy.Position);
                    break;
                }
            }
            Assert.GreaterOrEqual(distAtHit, 0f, "F-W dash must hit enemy standing on the street");
            Assert.LessOrEqual(distAtHit, 95f, "Hit must trigger near real body contact, not ~170u early");
        }

        [Test]
        public void NanayaF_FinalDive_HitShortensLandingNearTarget()
        {
            var nav = CreateThreeBuildingArena();
            var sim = new Simulation { Nav = nav };
            var bWest = nav.GetBuilding(0);

            var shiki = SpawnTohno(sim, 0, new Vector2(-200f, 0f));
            var enemy = sim.Spawn(1, new Vector2(0f, 0f), 4000f, 340f);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            EvolveToPureNanaya(sim, shiki);
            var nf = NanayaF.Of(shiki);

            // Climb onto West building, then launch direct F-W far past the enemy (1000u beyond enemy).
            Assert.IsTrue(sim.Apply(shiki, Order.CastLine(slots[4], bWest.Center, 320f)));
            StepSeconds(sim, 0.50f);
            Assert.AreEqual(NanayaFPhase.Planning, nf.Phase);

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[1], new Vector2(1000f, 0f))));
            Assert.AreEqual(NanayaFPhase.Dashing, nf.Phase);

            StepSeconds(sim, 1.2f);
            Assert.AreEqual(NanayaFPhase.None, nf.Phase, "Shortened final dive must finish cleanly");
            Assert.Less(enemy.Health, enemy.MaxHealth, "Final dive must hit the enemy");

            float distFromVictim = Vector2.Distance(shiki.Position, enemy.Position);
            Assert.LessOrEqual(distFromVictim, nf.PassThroughAfterHit + 65f,
                "F-W final dive must finish near the hit enemy instead of overshooting to the far click");
            Assert.GreaterOrEqual(distFromVictim, 80f,
                "F-W final dive must still pass cleanly through the enemy");
        }

        [Test]
        public void NanayaF_FinalDive_HomesOntoEnemyNearLineAndTracksMovement()
        {
            var nav = CreateThreeBuildingArena();
            var sim = new Simulation { Nav = nav };
            var bWest = nav.GetBuilding(0);

            var shiki = SpawnTohno(sim, 0, new Vector2(-200f, 0f));
            // Enemy stands 220u off-axis from the aimed horizontal W line (outside raw 135u hit radius, inside 280u homing corridor).
            var enemy = sim.Spawn(1, new Vector2(180f, 220f), 4000f, 340f);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            EvolveToPureNanaya(sim, shiki);
            var nf = NanayaF.Of(shiki);

            Assert.IsTrue(sim.Apply(shiki, Order.CastLine(slots[4], bWest.Center, 320f)));
            StepSeconds(sim, 0.50f);
            Assert.AreEqual(NanayaFPhase.Planning, nf.Phase);

            // Launch F-W straight East (y = 0) while enemy sidesteps further North (y = 220 -> 340).
            Assert.IsTrue(sim.Apply(enemy, Order.Move(new Vector2(180f, 520f))));
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[1], new Vector2(900f, 0f))));
            Assert.AreEqual(NanayaFPhase.Dashing, nf.Phase);
            Assert.AreEqual(enemy.Id, nf.HomingTargetId, "Enemy within homing corridor of F-W line must be locked");

            // Snapshot round-trip preserves HomingTargetId cleanly.
            var clone = CloneSnapshot(sim);
            Assert.AreEqual(enemy.Id, NanayaF.Of(clone.GetUnit(shiki.Id)).HomingTargetId);

            StepSeconds(sim, 1.2f);
            Assert.AreEqual(NanayaFPhase.None, nf.Phase);
            Assert.Less(enemy.Health, enemy.MaxHealth, "Homing F-W must curve onto and hit the sidestepping enemy");
            Assert.LessOrEqual(Vector2.Distance(shiki.Position, enemy.Position), nf.PassThroughAfterHit + 80f,
                "Homing F-W must finish cleanly near the hit enemy");
        }

        [Test]
        public void NanayaF_FinalDive_DoesNotHomeOntoInvisibleEnemy()
        {
            var nav = CreateThreeBuildingArena();
            var sim = new Simulation { Nav = nav };
            var bWest = nav.GetBuilding(0);

            var shiki = SpawnTohno(sim, 0, new Vector2(-200f, 0f));
            var enemy = sim.Spawn(1, new Vector2(180f, 220f), 4000f, 340f);
            sim.ApplyModifier<InvisibleModifier>(enemy, enemy, 5f);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            EvolveToPureNanaya(sim, shiki);
            var nf = NanayaF.Of(shiki);

            Assert.IsTrue(sim.Apply(shiki, Order.CastLine(slots[4], bWest.Center, 320f)));
            StepSeconds(sim, 0.50f);
            Assert.AreEqual(NanayaFPhase.Planning, nf.Phase);

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[1], new Vector2(900f, 0f))));
            Assert.AreEqual(-1, nf.HomingTargetId, "F-W must never home onto invisible enemies");

            StepSeconds(sim, 1.2f);
            Assert.AreEqual(enemy.MaxHealth, enemy.Health, "Straight un-homed dive must miss invisible off-axis enemy");
        }

        [Test]
        public void NanayaF_MultiBounceHit_RecordsExactStrikeMetadataAndRoundTripsSnapshot()
        {
            var nav = CreateThreeBuildingArena();
            var sim = new Simulation { Nav = nav };
            var bWest = nav.GetBuilding(0);
            var bEast = nav.GetBuilding(1);

            var shiki = SpawnTohno(sim, 0, new Vector2(-200f, 0f));
            var enemy = sim.Spawn(1, new Vector2(-64f, 0f), 8000f, 340f);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            EvolveToPureNanaya(sim, shiki);
            var nf = NanayaF.Of(shiki);
            int nfIdx = SlotIdx(shiki, nf);

            Assert.IsTrue(sim.Apply(shiki, Order.CastLine(slots[4], bWest.Center, 320f)));
            StepSeconds(sim, 0.50f);

            // Ping-pong Q: West -> East -> West, then W final dive onto enemy.
            Assert.IsTrue(sim.Apply(shiki, Order.CastLine(slots[0], bEast.Center, 260f)));
            Assert.IsTrue(sim.Apply(shiki, Order.CastLine(slots[0], bWest.Center, 260f)));
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[1], enemy.Position)));

            bool sawPassStrike = false;
            bool sawFinalStrike = false;
            for (int i = 0; i < TestTime.Ticks(2.2f); i++)
            {
                sim.Step();
                if (!sawPassStrike && CountCueThisTick(sim, shiki.Id, nfIdx, NanayaF.CueSegmentHit) > 0)
                {
                    sawPassStrike = true;
                    Assert.IsFalse(nf.LastStrikeIsFinal);
                    Assert.Greater(nf.LastStrikeDir.LengthSquared(), 0.9f, "Pass-through strike must record exact segment direction");
                    Assert.Greater(nf.LastStrikeDir.X, 0.5f, "First West->East pass must record +X strike direction");

                    var midClone = CloneSnapshot(sim);
                    var midNf = NanayaF.Of(midClone.GetUnit(shiki.Id));
                    Assert.Less(Vector2.Distance(nf.LastStrikeDir, midNf.LastStrikeDir), 1e-4f);
                    Assert.AreEqual(nf.LastStrikeBounceIndex, midNf.LastStrikeBounceIndex);
                }
                if (!sawFinalStrike && CountCueThisTick(sim, shiki.Id, nfIdx, NanayaF.CueFinalStrike) > 0)
                {
                    sawFinalStrike = true;
                    Assert.AreEqual(NanayaFPhase.None, nf.Phase, "Final strike ends NanayaF immediately");
                    Assert.IsTrue(nf.LastStrikeIsFinal, "LastStrike metadata must survive FinalStrike ResetState() for View");
                    Assert.Greater(nf.LastStrikeDir.LengthSquared(), 0.9f);
                    Assert.GreaterOrEqual(nf.LastStrikeBounceIndex, 2);

                    var finalClone = CloneSnapshot(sim);
                    var finalNf = NanayaF.Of(finalClone.GetUnit(shiki.Id));
                    Assert.IsTrue(finalNf.LastStrikeIsFinal);
                    Assert.Less(Vector2.Distance(nf.LastStrikeDir, finalNf.LastStrikeDir), 1e-4f);
                    Assert.AreEqual(nf.LastStrikeBounceIndex, finalNf.LastStrikeBounceIndex);
                    break;
                }
            }
            Assert.IsTrue(sawPassStrike, "Multi-bounce chain must slice enemy on pass-through");
            Assert.IsTrue(sawFinalStrike, "Multi-bounce chain must finish with FinalStrike");
        }

        [Test]
        public void NanayaF_WOnBuildingNode_FallsBackOutwardIntoStreetAndExposesFinalDiveRange()
        {
            var nav = CreateThreeBuildingArena();
            var sim = new Simulation { Nav = nav };
            var bWest = nav.GetBuilding(0);
            var bEast = nav.GetBuilding(1);

            var shiki = SpawnTohno(sim, 0, new Vector2(-200f, 0f));
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            EvolveToPureNanaya(sim, shiki);
            var nf = NanayaF.Of(shiki);

            Assert.AreEqual(nf.FinalDiveRange, ((IWallChainPreviewAbility)nf).WallChainFinalDiveRange(shiki), 1e-3f);
            Assert.Less(nf.FinalDiveRange, nf.BounceRange);

            Assert.IsTrue(sim.Apply(shiki, Order.CastLine(slots[4], bWest.Center, 320f)));
            StepSeconds(sim, 0.50f);
            // Let most of PlanDuration elapse, then add a Q bounce -> must keep >= 1.25s planning grace.
            StepSeconds(sim, nf.PlanDuration - 0.35f);
            var eastKickPos = new Vector2(bEast.Min.X - 42f, 0f);
            var eastNormal = new Vector2(-1f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.CastVector(slots[0], eastKickPos, BuildingSurfacePacking.Pack(250f, true, eastNormal))));
            Assert.GreaterOrEqual(nf.PlanDuration - nf.Timer, 1.20f, "Adding a Q bounce must grant short planning grace");

            // Press W while cursor is still on bEast -> final landing must project outward into street along eastNormal (-X).
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[1], bEast.Center)));
            Assert.AreEqual(NanayaFPhase.Dashing, nf.Phase);
            Assert.AreEqual(3, nf.Nodes.Count);
            var finalNode = nf.Nodes[2];
            Assert.IsFalse(finalNode.IsWall);
            Assert.GreaterOrEqual(Vector2.Distance(eastKickPos, finalNode.Pos), NanayaF.MinSegmentLength,
                "Fallback W dive from wall node must project out into the street rather than flopping at the baseboard");
            Assert.Less(finalNode.Pos.X, eastKickPos.X - 40f, "Outward fallback dive must follow the wall's -X normal into the street");
        }

        [Test]
        public void NanayaF_MultiBouncePinball_PlungesOntoOffAxisEnemyReboundsToWallAndAbortsOnBlock()
        {
            var nav = CreateThreeBuildingArena();
            var sim = new Simulation { Nav = nav };
            var bWest = nav.GetBuilding(0);
            var bEast = nav.GetBuilding(1);

            // Enemy sits 180u OFF-AXIS South of the straight bWest<->bEast line (outside DashHitRadius=135u).
            var shiki = SpawnTohno(sim, 0, new Vector2(-200f, 0f));
            var enemy = sim.Spawn(1, new Vector2(-64f, -180f), 12000f, 340f);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            EvolveToPureNanaya(sim, shiki);
            var nf = NanayaF.Of(shiki);
            int nfIdx = SlotIdx(shiki, nf);

            Assert.IsTrue(sim.Apply(shiki, Order.CastLine(slots[4], bWest.Center, 320f)));
            StepSeconds(sim, 0.50f);
            Assert.IsTrue(sim.IsVisibleTo(enemy, shiki), "Perched Nanaya must see street below without own roof FoW blinding");

            Assert.IsTrue(sim.Apply(shiki, Order.CastLine(slots[0], bEast.Center, 260f)));
            Assert.IsTrue(sim.Apply(shiki, Order.CastLine(slots[0], bWest.Center, 260f)));
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[1], enemy.Position)));

            Assert.IsTrue(nf.IsCurrentSegmentStrikePlunge, "Beat 1 must lock onto off-axis corridor enemy");
            Assert.IsFalse(nf.CurrentSegmentToWall);
            Assert.AreEqual(enemy.Id, nf.HomingTargetId);

            // Snapshot round-trip mid-Beat 1 plunge.
            var beat1Clone = CloneSnapshot(sim);
            var beat1Nf = NanayaF.Of(beat1Clone.GetUnit(shiki.Id));
            Assert.IsTrue(beat1Nf.IsCurrentSegmentStrikePlunge);
            Assert.IsFalse(beat1Nf.CurrentSegmentToWall);
            Assert.AreEqual(enemy.Id, beat1Nf.HomingTargetId);

            int segHits = 0;
            int wallKicks = 0;
            bool checkedBeat2Snapshot = false;
            bool sawFinal = false;

            for (int i = 0; i < TestTime.Ticks(3.0f); i++)
            {
                sim.Step();
                if (CountCueThisTick(sim, shiki.Id, nfIdx, NanayaF.CueSegmentHit) > 0)
                {
                    segHits++;
                    Assert.LessOrEqual(Vector2.Distance(shiki.Position, enemy.Position), 85f,
                        "Beat 1 plunge must physically strike the off-axis enemy instead of flying past");
                    Assert.Less(nf.LastStrikeDir.Y, -0.10f, "Strike direction must point South toward the off-axis enemy");
                    var expectedDir = Vector2.Normalize(enemy.Position - nf.LastStrikeFromPos);
                    Assert.Greater(Vector2.Dot(nf.LastStrikeDir, expectedDir), 0.99f,
                        "LastStrikeDir must align strictly along Wall -> Off-Axis Enemy plunge vector");
                    Assert.AreEqual(NanayaFPhase.Dashing, nf.Phase);
                    Assert.IsFalse(nf.IsCurrentSegmentStrikePlunge, "Must transition immediately into Beat 2 wall rebound");
                    Assert.IsTrue(nf.CurrentSegmentToWall);

                    if (!checkedBeat2Snapshot)
                    {
                        checkedBeat2Snapshot = true;
                        var beat2Clone = CloneSnapshot(sim);
                        var beat2Nf = NanayaF.Of(beat2Clone.GetUnit(shiki.Id));
                        Assert.IsFalse(beat2Nf.IsCurrentSegmentStrikePlunge);
                        Assert.IsTrue(beat2Nf.CurrentSegmentToWall);
                    }
                }
                if (CountCueThisTick(sim, shiki.Id, nfIdx, NanayaF.CueWallKick) > 0)
                    wallKicks++;
                if (CountCueThisTick(sim, shiki.Id, nfIdx, NanayaF.CueFinalStrike) > 0)
                {
                    sawFinal = true;
                    break;
                }
            }

            Assert.AreEqual(2, segHits, "Both West->East and East->West bounces must pinball onto the off-axis enemy");
            Assert.AreEqual(2, wallKicks, "Each pinball hit must rebound cleanly up onto the next wall");
            Assert.IsTrue(sawFinal, "Final W dive must finish the chain even after repeated bounce hits");

            // Interrupt/block safety: LVL 3 defensive shield blocks Beat 1 and must abort cleanly to ground (no wall rebound).
            var sim2 = new Simulation { Nav = nav };
            var shiki2 = SpawnTohno(sim2, 0, new Vector2(-200f, 0f));
            var blocker = sim2.Spawn(1, new Vector2(-64f, -150f), 8000f, 340f);
            EvolveToPureNanaya(sim2, shiki2);
            var nf2 = NanayaF.Of(shiki2);
            Assert.IsTrue(sim2.Apply(shiki2, Order.CastLine(slots[4], bWest.Center, 320f)));
            StepSeconds(sim2, 0.50f);
            Assert.IsTrue(sim2.Apply(shiki2, Order.CastLine(slots[0], bEast.Center, 260f)));
            Simulation.Face(blocker, new Vector2(-1f, 0f), instant: true);
            sim2.ApplyDefense(blocker, blocker, level: 3, duration: 2.0f, angle: 360f, ParryKind.None);
            Assert.IsTrue(sim2.Apply(shiki2, Order.Cast(slots[1], blocker.Position)));
            Assert.IsTrue(nf2.IsCurrentSegmentStrikePlunge);
            StepSeconds(sim2, 0.60f);
            Assert.AreEqual(NanayaFPhase.None, nf2.Phase, "Blocked Beat 1 plunge must abort cleanly without rebounding onto Wall B");
            Assert.AreEqual(0f, nf2.CasterHeight, 1e-3f);
            Assert.AreEqual(0, nf2.BouncesCompleted);
        }

        [Test]
        public void TohnoLastArcMovie_RunsWithoutQtePrompts_RoundTripsSnapshotAndPreservesEvolution()
        {
            var sim = new Simulation();
            var startPos = new Vector2(180f, -90f);
            var shiki = SpawnTohno(sim, 0, startPos);
            var d = TohnoShikiD.Of(shiki);
            d.TohnoStacks = 42;

            ((ISandboxPresetAbility)d).ApplySandboxPreset(sim, shiki, 12);

            Assert.IsTrue(d.QteTrial.Active, "Preset 12 must start the pure non-QTE Tohno Last Arc movie");
            Assert.AreEqual(TohnoQteOpponent.TohnoLastArcMovie, d.QteTrial.Opponent);
            Assert.AreEqual(TohnoEvolution.None, d.QteTrial.TargetEvolution);
            Assert.AreEqual(TohnoQtePhase.Intro, d.QteTrial.Phase);
            Assert.AreEqual(0, d.QteTrial.CurrentTotalBeats, "Pure movie must expose 0 QTE beats");
            Assert.IsFalse(d.QteTrial.IsBulletTimeActive);

            Assert.IsTrue(((IQteTrialAbility)d).TryGetQteTrialState(shiki, out var hudState));
            Assert.AreEqual(0, hudState.TotalBeats);
            Assert.AreEqual(QtePromptKind.None, hudState.PromptKind);

            // QTE key presses must be ignored cleanly during pure movie playback.
            Assert.IsFalse(((IQteTrialAbility)d).TryHandleQteInput(sim, shiki, QteKey.Q));
            Assert.AreEqual(0, d.QteTrial.MissCount);

            // Mid-movie snapshot round-trip parity.
            StepSeconds(sim, 5.0f);
            Assert.IsTrue(d.QteTrial.Active);
            var clone = CloneSnapshot(sim);
            var cloneD = TohnoShikiD.Of(clone.GetUnit(shiki.Id));
            Assert.IsTrue(cloneD.QteTrial.Active);
            Assert.AreEqual(TohnoQteOpponent.TohnoLastArcMovie, cloneD.QteTrial.Opponent);
            Assert.AreEqual(d.QteTrial.PhaseElapsed, cloneD.QteTrial.PhaseElapsed, 1e-3f);

            // Auto-finishes through OutroWin and restores position without mutating stacks or evolution.
            StepSeconds(sim, 8.2f);
            Assert.IsFalse(d.QteTrial.Active, "Pure movie must complete automatically after PureMovieDuration + Outro");
            Assert.AreEqual(TohnoEvolution.None, d.Evolution, "Pure movie must not alter hero evolution");
            Assert.AreEqual(42, d.TohnoStacks, "Pure movie must not alter Tohno stacks");
            Assert.LessOrEqual(Vector2.Distance(shiki.Position, startPos), 1f, "Must restore Tohno to pre-movie position");
        }
    }
}
