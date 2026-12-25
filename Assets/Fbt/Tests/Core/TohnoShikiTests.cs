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
            Assert.AreEqual(10, slots[4], "F slot -> TohnoShikiCombo (Mystic Eyes by default)");
            Assert.AreEqual(4, slots[5], "R slot -> TohnoShikiR");
            Assert.AreEqual(19, slots[6], "T slot -> TrueTohnoT (hidden outside TrueTohno/Satsujinki)");
            Assert.AreEqual(17, slots[7], "G slot -> TrueTohnoCombo (hidden until evolution)");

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
            var ttg = TrueTohnoCombo.Of(shiki);
            var png = PureNanayaCombo.Of(shiki);
            var ttt = TrueTohnoT.Of(shiki);

            Assert.AreEqual(20, shiki.Abilities.Count, "Tohno Shiki loadout must have 20 abilities (incl. NanayaF + RouteQ/W + Q2/E2 + TrueTohnoCombo + PureNanayaCombo + TrueTohnoT)");
            Assert.IsNotNull(ttg);
            Assert.IsNotNull(png);
            Assert.IsNotNull(ttt);
            Assert.IsTrue(ttt.IsHiddenSlot(shiki), "TrueTohnoT must be hidden before TrueTohno evolution");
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
            Assert.IsFalse(tg.IsCombo, "Mystic Eyes is a regular F/D toggle, not a G combo");
            Assert.IsTrue(ttg.IsCombo);
            Assert.IsTrue(png.IsCombo);
            Assert.IsTrue(ng.IsCombo);
            Assert.IsTrue(sim.IsSlotVisible(shiki, slots[4]), "F slot (Mystic Eyes) must be visible on base Tohno");
            Assert.IsFalse(sim.IsSlotVisible(shiki, slots[7]), "G slot must be hidden before evolution in Tohno stance");

            Assert.AreSame(tq, nq.CastFrom);
            Assert.AreSame(tw, nw.CastFrom);
            Assert.AreSame(te, ne.CastFrom);
            Assert.AreSame(tr, nr.CastFrom);
            Assert.AreSame(tg, sf.CastFrom);
            Assert.AreSame(tg, nf.CastFrom);
            Assert.AreSame(ttg, ng.CastFrom);
            Assert.AreSame(ttg, png.CastFrom);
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
            Assert.IsNull(tg.AltSlotAbility(sim, shiki));
            Assert.IsNull(ng.AltSlotAbility(sim, shiki));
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
            Assert.Greater(nr.CooldownRemaining, nr.Cooldown * 0.5f);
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
            Assert.IsFalse(enemy.IsStunned, "Tohno Q must not stun enemies");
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

            Assert.AreEqual(2000f, enemy.Health, 1e-3f, "LVL 2 frontal defense must block LVL 2 Tohno Q dash");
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

            Assert.AreEqual(0.25f, shiki.MagicResistance, 1e-4f, "Tohno Shiki base magic resistance must be 25%");
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(1, new Vector2(200f, 0f))));
            int slashCues = 0, finalCues = 0;
            bool hadDefenseDuringFlurry = false;
            bool enemyWasStunned = false;
            int totalTicks = TestTime.Ticks(0.95f);
            for (int i = 0; i < totalTicks; i++)
            {
                sim.Step();
                if (w.Active && shiki.FindModifier<DefenseModifier>() != null) hadDefenseDuringFlurry = true;
                if (enemy.IsStunned) enemyWasStunned = true;
                slashCues += CountCueThisTick(sim, shiki.Id, 1, TohnoShikiW.CueSlash);
                finalCues += CountCueThisTick(sim, shiki.Id, 1, TohnoShikiW.CueFinalSlash);
            }

            Assert.IsTrue(hadDefenseDuringFlurry, "Tohno W must apply frontal DefenseModifier during flurry");
            Assert.IsTrue(enemyWasStunned, "Base Tohno W must stun enemies on hit");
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
        public void TohnoW_RespectsActiveDashLevel_Lvl3DashPiercesLvl2Flurry_AndDefaultLvl2WStopsLvl1Dash()
        {
            // 1) Incoming LVL 3 dash flies through default LVL 2 Tohno W's 275 u AoE without being cut/stunned and pierces W's LVL 2 frontal shield.
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var ikki = sim.Spawn(1, new Vector2(220f, 0f), 2000f, 340f, Loadouts.Ikki);
            var w = TohnoShikiW.Of(shiki);
            Assert.AreEqual(2, w.CombatLevel, "Tohno W must be LVL 2 by default");
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(1, new Vector2(220f, 0f))));
            StepSeconds(sim, 0.07f); // Inside W flurry, right before first slash tick
            Assert.IsTrue(w.Active);

            // Launch a LVL 3 Ikki dash straight into Tohno through W's active frontal hitbox.
            var ikkiW = ikki.FindAbility<IkkiW>();
            Assert.IsNotNull(ikkiW);
            sim.StartDash(ikki, ikkiW, new Vector2(-40f, 0f), 1400f, new DashParams
            {
                Duration = 0.35f,
                HitRadius = ikkiW.DashHitRadius,
                ForwardRadius = ikkiW.DashForwardRadius,
                FrontOnly = true,
                CollisionRadius = ikkiW.CollisionRadius,
                Level = 3,
                StopOnHit = true,
            });
            StepSeconds(sim, 0.30f);
            Assert.IsFalse(w.Active, "LVL 3 dash must pierce LVL 2 Tohno W shield and cancel the flurry");
            Assert.Less(shiki.Health, shiki.MaxHealth, "LVL 3 dash must hit Tohno");
            Assert.AreEqual(2000f, ikki.Health, 1e-3f, "LVL 2 Tohno W must not damage or stun an incoming LVL 3 dash");

            // 2) Default LVL 2 Tohno W beats a weaker LVL 1 dash.
            var sim2 = new Simulation();
            var s2 = SpawnTohno(sim2, 0, Vector2.Zero);
            var e2 = sim2.Spawn(1, new Vector2(180f, 0f), 2000f, 340f, Loadouts.Ikki);
            Assert.AreEqual(2, TohnoShikiW.Of(s2).CombatLevel, "Tohno W must be LVL 2 by default");
            Assert.IsTrue(sim2.Apply(s2, Order.Cast(1, new Vector2(180f, 0f))));
            StepSeconds(sim2, 0.07f);
            sim2.StartDash(e2, e2.FindAbility<IkkiW>(), new Vector2(400f, 0f), 600f, new DashParams
            {
                Duration = 0.40f,
                HitRadius = 80f,
                CollisionRadius = 80f,
                Level = 1,
            });
            StepSeconds(sim2, 0.15f);
            Assert.IsNull(e2.Dash, "LVL 2 Tohno W must stun and stop a weaker LVL 1 dash");
            Assert.Less(e2.Health, 2000f, "LVL 2 Tohno W must damage a weaker LVL 1 dash");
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
            Assert.IsFalse(enemy.IsStunned, "Tohno E must not stun during LaunchWindup");

            float peakEnemyH = 0f, peakShikiH = 0f;
            bool sawLaunch = false, sawLeap = false, sawSlam = false, sawGroundImpact = false, sawStun = false;
            int totalTicks = TestTime.Ticks(1.50f);
            for (int i = 0; i < totalTicks; i++)
            {
                sim.Step();
                if (enemy.IsStunned) sawStun = true;
                peakEnemyH = System.Math.Max(peakEnemyH, sim.UnitHeight(enemy));
                peakShikiH = System.Math.Max(peakShikiH, sim.UnitHeight(shiki));
                if (HasCue(sim, shiki.Id, 2, TohnoShikiE.CueLaunch)) sawLaunch = true;
                if (HasCue(sim, shiki.Id, 2, TohnoShikiE.CueAirLeap)) sawLeap = true;
                if (HasCue(sim, shiki.Id, 2, TohnoShikiE.CueSlam)) sawSlam = true;
                if (HasCue(sim, shiki.Id, 2, TohnoShikiE.CueGroundImpact)) sawGroundImpact = true;
            }

            Assert.IsFalse(sawStun, "Tohno E must not apply StunModifier on windup, launch, or slam");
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
            // Out-of-range enemy beyond RunUpRange must make Tohno walk in instead of starting cast immediately
            var simRange = new Simulation();
            var sRange = SpawnTohno(simRange, 0, Vector2.Zero);
            var farEnemy = simRange.Spawn(1, new Vector2(TohnoShikiE.Of(sRange).RunUpRange + 80f, 0f), 2000f, 340f);
            Assert.IsTrue(simRange.Apply(sRange, Order.CastOn(2, farEnemy.Id, farEnemy.Position)));
            simRange.Step();
            Assert.IsNull(sRange.Casting, "Tohno E must not cast from beyond RunUpRange");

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
            var enemy2 = sim.Spawn(1, new Vector2(470f, 30f), 2000f, 340f);
            var r = TohnoShikiR.Of(shiki);
            Assert.AreEqual(0, r.BaseCombatLevel, "Tohno R must have no combat level (LVL-less)");
            Assert.IsFalse(r.HasCombatLevel, "Tohno R must report HasCombatLevel == false");
            Assert.AreEqual(0, r.EffectiveCombatLevel(shiki));
            sim.ApplyDefense(enemy, enemy, level: 4, duration: 5.0f, angle: 360f, parry: ParryKind.None);
            float expectedTotal = r.RawTotalDamage(shiki) * (1f - enemy.MagicResistance);

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(4, new Vector2(700f, 0f))));
            Assert.AreEqual(TohnoRPhase.Windup, r.Phase);
            var slow = enemy.FindModifier<TohnoShikiRSlowModifier>();
            Assert.IsNotNull(slow, "Tohno R must slow nearby enemies on cast");
            Assert.AreEqual(80f, slow.SlowPercent, 1e-3f);

            float peakH = 0f;
            bool sawDirectOnly = false, sawHitLand = false, sawFinish = false, blinkedEnemy = false;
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
                // Move struck primary enemy far away mid-slashes: target-bound 17 cuts must still finish on them!
                if (!blinkedEnemy && slashTicks >= 3)
                {
                    blinkedEnemy = true;
                    enemy.Position = new Vector2(1400f, 600f);
                }
            }

            Assert.Greater(peakH, 100f, "Tohno R must leap through the air");
            Assert.IsTrue(sawDirectOnly, "Tohno R leap must grant IsDirectOnly immunity to non-targeted skills");
            Assert.IsTrue(sawHitLand && sawFinish);
            Assert.AreEqual(17, slashTicks, "Tohno R must deliver exactly 17 slashes");
            Assert.Greater(shiki.Position.X, 420f + 220f, "Shiki must flash through the struck enemy");
            Assert.AreEqual(2000f - expectedTotal, enemy.Health, 0.3f, "Primary enemy must take all 17 slashes even after moving/blinking away");
            Assert.AreEqual(2000f - expectedTotal, enemy2.Health, 0.3f, "Adjacent enemy standing next to primary must also take all 17 slashes");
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
        public void TohnoR_RemovesSlowWhenInterrupted_AndNanayaWPassLevelIsLvl1BaseSatsujinkiAndLvl2PureNanaya()
        {
            // 1) Interrupting Tohno R during Windup immediately removes TohnoShikiRSlowModifier from nearby enemies.
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(350f, 0f), 2000f, 340f);
            var r = TohnoShikiR.Of(shiki);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(4, new Vector2(700f, 0f))));
            Assert.AreEqual(TohnoRPhase.Windup, r.Phase);
            Assert.IsNotNull(enemy.FindModifier<TohnoShikiRSlowModifier>(), "Tohno R applies slow on cast");
            StepSeconds(sim, 0.15f);
            sim.ApplyModifier<StunModifier>(shiki, enemy, 0.50f);
            Assert.AreEqual(TohnoRPhase.None, r.Phase, "Stun must cancel Tohno R windup");
            Assert.IsNull(enemy.FindModifier<TohnoShikiRSlowModifier>(), "Interrupted Tohno R must immediately clear its slow");

            // 2) Nanaya W pass combat level: LVL 1 in Base and Satsujinki, LVL 2 in PureNanaya.
            var d = TohnoShikiD.Of(shiki);
            var nw = NanayaW.Of(shiki);
            Assert.AreEqual(1, nw.EffectiveCombatLevel(shiki), "Base Tohno Nanaya W must be LVL 1");
            d.CompleteEvolution(sim, shiki, TohnoEvolution.Satsujinki);
            Assert.AreEqual(1, nw.EffectiveCombatLevel(shiki), "Satsujinki Nanaya W must be LVL 1");

            var simPure = new Simulation();
            var pure = SpawnTohno(simPure, 0, Vector2.Zero);
            var dPure = TohnoShikiD.Of(pure);
            var nwPure = NanayaW.Of(pure);
            dPure.CompleteEvolution(simPure, pure, TohnoEvolution.PureNanaya);
            Assert.AreEqual(2, nwPure.EffectiveCombatLevel(pure), "Pure Nanaya W must be LVL 2");
        }

        [Test]
        public void TohnoR_LeapsAndFlashesThroughWalls_WhileStayingInStartZone()
        {
            // Grid: ZoneArena on rows 0..7 with a building wall at col 6..7 (rows 1..6, walkable corridor on rows 0 & 7
            // so both sides share one connected component), plus separate ZoneAotk on rows 12..15 across void.
            int w = 20, h = 16;
            float cell = 64f;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            for (int row = 0; row < h; row++)
            for (int c = 0; c < w; c++)
            {
                if (row <= 7)
                {
                    bool wall = (c == 6 || c == 7) && row >= 1 && row <= 6;
                    if (!wall)
                    {
                        flags[row * w + c] = MapNavGrid.NavWalkable;
                        zones[row * w + c] = MapNavGrid.ZoneArena;
                    }
                }
                else if (row >= 12)
                {
                    flags[row * w + c] = MapNavGrid.NavWalkable;
                    zones[row * w + c] = MapNavGrid.ZoneAotk;
                }
            }
            var nav = MapNavGrid.Create(w, h, cell, 0f, 0f, w, h, cell, flags, zones, new float[w * h]);

            // 1. Leap directly across the wall at col 6..7 and land on the far side.
            var sim = new Simulation(isAuthority: true, nav: nav);
            var startPos = nav.CellCenter(3, 3);
            var shiki = SpawnTohno(sim, 0, startPos);
            var r = TohnoShikiR.Of(shiki);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(4, nav.CellCenter(15, 3))));
            for (int i = 0; i < TestTime.Ticks(2.5f); i++) sim.Step();
            Assert.AreEqual(TohnoRPhase.None, r.Phase);
            Assert.Greater(shiki.Position.X, nav.CellCenter(8, 3).X, "Tohno R leap must pass through intermediate walls.");
            Assert.IsTrue(nav.IsTraversableInZone(shiki.Position.X, shiki.Position.Y, MapNavGrid.ZoneArena));

            // 2. Leap from ZoneArena toward ZoneAotk across void must settle back inside ZoneArena.
            var sim2 = new Simulation(isAuthority: true, nav: nav);
            var shiki2 = SpawnTohno(sim2, 0, nav.CellCenter(2, 6));
            Assert.IsTrue(sim2.Apply(shiki2, Order.Cast(4, nav.CellCenter(2, 14))));
            for (int i = 0; i < TestTime.Ticks(2.5f); i++) sim2.Step();
            Assert.AreEqual(MapNavGrid.ZoneArena, nav.ZoneId(shiki2.Position.X, shiki2.Position.Y),
                "Tohno R wall-pass must never escape the starting zone into another arena.");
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
            Assert.IsFalse(enemy.IsStunned, "Nanaya Q must not stun enemies");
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
            Assert.AreEqual(DamageKind.Pure, nr.DamageKind);
            Assert.Greater(nr.FinisherMissingHpPercent, 0f);
            float expectedKnife = nr.RawKnifeDamage(shiki) * (1f - enemy.MagicResistance);
            float expectedFinisherPure = nr.RawFinisherDamage(shiki) + expectedKnife * (nr.FinisherMissingHpPercent * 0.01f);
            float expectedTotal = expectedKnife + expectedFinisherPure;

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
            Assert.AreEqual(2000f - expectedTotal, enemy.Health, 0.5f, "Finisher must deal pure AGI damage + 25% of target's missing HP");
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
            StepSeconds(sR, 1.05f); // 0.66 windup + ~0.23 leap to hit enemy at 360 -> mid-Slashing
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

            // 5. Tohno F (Mystic Eyes) active mid-vision-decay + passive permanent loss after glasses-on
            var sG = new Simulation();
            var uG = SpawnTohno(sG, 0, Vector2.Zero);
            Assert.IsTrue(sG.Apply(uG, Order.Cast(slots[4], Vector2.Zero)));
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
            Assert.IsTrue(sG.Apply(uG, Order.Cast(slots[4], Vector2.Zero)));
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
            Assert.AreEqual(TohnoShikiD.DefaultBaseVisionRadius, baseVision, 1e-2f);

            // Press F -> removes glasses (regular F toggle, not combo-anchored)
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], Vector2.Zero)));
            StepSeconds(sim, 0.20f);
            Assert.IsFalse(shiki.IsComboAnchored, "Regular F Mystic Eyes cast must not grant false combo anchor");

            bool sawOffCue = false, sawOnCue = false;
            int castTicks = TestTime.Ticks(0.65f);
            for (int i = 0; i < castTicks; i++)
            {
                sim.Step();
                if (HasCue(sim, shiki.Id, gIdx, TohnoShikiCombo.CueGlassesOff)) sawOffCue = true;
            }

            Assert.IsTrue(sawOffCue, "Activating F must emit CueGlassesOff");
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki), "Mystic Eyes must be active after cast");
            Assert.IsTrue(sim.IsVisionIsolated(shiki), "Mystic Eyes must isolate Tohno's vision");
            Assert.IsTrue(g.IsToggleOn(shiki));
            Assert.AreEqual(20f, g.VisionDecayPerSecond, 1e-3f, "Base Mystic Eyes vision decay must be 20/s");
            Assert.AreEqual(25f, g.EffectiveOutgoingDamagePercent(shiki), 1e-3f, "Base Mystic Eyes must grant +25% outgoing damage");
            var activeMod = TohnoMysticEyesModifier.Of(shiki);
            Assert.IsNotNull(activeMod);
            Assert.AreEqual(25f, activeMod.OutgoingDamagePercent, 1e-3f, "Active base Mystic Eyes modifier must grant +25% outgoing damage");

            // Base Mystic Eyes +25% outgoing damage actually scales combat damage.
            var dummy = sim.Spawn(1, new Vector2(200f, 0f), 2000f, 340f);
            float baseRaw = 100f;
            float dealtWithEyes = sim.ApplyDamage(shiki, dummy, baseRaw);
            Assert.AreEqual(baseRaw * 1.25f, dealtWithEyes, 1e-2f, "Active base Mystic Eyes must increase dealt damage by +25%");
            dummy.Health = 0f;

            // Vision drops steadily every second at the slower permanent decay rate
            float visAtStart = sim.GetUnitVision(shiki).Radius;
            StepSeconds(sim, 2.0f);
            float visAt2s = sim.GetUnitVision(shiki).Radius;
            StepSeconds(sim, 4.0f);
            float visAt6s = sim.GetUnitVision(shiki).Radius;
            Assert.AreEqual(visAtStart - g.VisionDecayPerSecond * 2.0f, visAt2s, 4f, "Vision must decay at VisionDecayPerSecond after 2 s");
            Assert.AreEqual(visAt2s - g.VisionDecayPerSecond * 4.0f, visAt6s, 4f, "Vision must keep decaying linearly at 6 s");
            Assert.Greater(visAt6s, g.MinVisionRadius + 500f, "Slower permanent decay must not blind Tohno in 6 s");

            // Pressing F again puts glasses back on: ends isolation/buffs & starts cooldown, but KEEPS permanent vision loss
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], Vector2.Zero)));
            if (HasCue(sim, shiki.Id, gIdx, TohnoShikiCombo.CueGlassesOn)) sawOnCue = true;
            Assert.IsTrue(sawOnCue, "Deactivating F must emit CueGlassesOn");
            Assert.IsFalse(TohnoShikiCombo.IsActive(shiki), "Pressing F again must end Mystic Eyes");
            Assert.IsFalse(sim.IsVisionIsolated(shiki), "Putting glasses back on must end vision isolation");
            Assert.AreEqual(visAt6s, sim.GetUnitVision(shiki).Radius, 2f, "Reduced vision cap must persist permanently after putting glasses back on");
            Assert.Greater(g.CooldownRemaining, g.Cooldown * 0.9f, "Deactivating F must start full cooldown");

            var passiveMod = TohnoMysticEyesModifier.Of(shiki);
            Assert.IsNotNull(passiveMod);
            Assert.IsFalse(passiveMod.Active);
            Assert.AreEqual(0f, passiveMod.OutgoingDamagePercent, 1e-4f, "Damage buff must end when glasses are back on");
            Assert.AreEqual(0f, passiveMod.MoveSpeedPercent, 1e-4f, "Move speed buff must end when glasses are back on");

            // While glasses are on, vision stops decaying further
            StepSeconds(sim, 3.0f);
            Assert.AreEqual(visAt6s, sim.GetUnitVision(shiki).Radius, 2f, "Vision must not keep decaying while glasses are on");

            // Re-activating F resumes decaying from the already-lowered permanent vision cap
            sim.Wtf = true;
            g.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], Vector2.Zero)));
            StepSeconds(sim, 0.80f);
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));
            float visOnReopen = sim.GetUnitVision(shiki).Radius;
            Assert.LessOrEqual(visOnReopen, visAt6s + 1f, "Re-opening F must resume from permanent vision cap, never resetting to full");

            // Eventually clamps cleanly at MinVisionRadius (even after Mystic Eyes +1/s evolves Tohno into TrueTohno with slower 6/s decay)
            StepSeconds(sim, 310.0f);
            Assert.AreEqual(g.MinVisionRadius, sim.GetUnitVision(shiki).Radius, 1e-2f, "Vision must floor cleanly at MinVisionRadius");

            // Round reset puts glasses back on, restores a small chunk of lost vision, and keeps the remaining debuff across rounds
            g.OnRoundReset(sim, shiki);
            Assert.IsFalse(TohnoShikiCombo.IsActive(shiki), "Round reset must put glasses back on");
            Assert.IsFalse(sim.IsVisionIsolated(shiki), "Round reset must end vision isolation");
            var modAfterRound = TohnoMysticEyesModifier.Of(shiki);
            Assert.IsNotNull(modAfterRound, "Permanent vision debuff modifier must survive round reset when still below start cap");
            Assert.IsTrue(modAfterRound.SurvivesRoundReset, "TohnoMysticEyesModifier must survive round resets");
            Assert.AreEqual(g.MinVisionRadius + g.EffectiveRoundVisionRestore(shiki), sim.GetUnitVision(shiki).Radius, 1e-2f, "Round reset must partially restore vision by EffectiveRoundVisionRestore");

            // Fresh match / training reset restores full vision and clears the modifier
            sim.RestoreTrainingUnits();
            Assert.IsFalse(TohnoShikiCombo.IsActive(shiki));
            Assert.IsNull(TohnoMysticEyesModifier.Of(shiki));
            Assert.AreEqual(TohnoShikiD.DefaultBaseVisionRadius, sim.GetUnitVision(shiki).Radius, 1e-2f, "Training/fresh match reset must restore full vision");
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

            // Face +X toward enemy and activate F
            shiki.Facing = Vector2.UnitX;
            shiki.FacingGoal = Vector2.UnitX;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], Vector2.Zero)));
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
            Assert.IsTrue(sawSlice, "Active F must slice frontal enemy LVL 1 projectiles and emit CueSliceProjectile");
            Assert.IsFalse(pLvl1.HitEnemy, "Sliced LVL 1 projectile must never hit Tohno");
            Assert.AreEqual(0, sim.Projectiles.Count, "Sliced LVL 1 projectile must be destroyed");

            // 2. Frontal enemy LVL 2 projectile is NOT sliced on base Tohno
            var lvl2Params = lvl1Params;
            lvl2Params.Level = 2;
            var pLvl2 = sim.LaunchProjectile(enemy, null, -Vector2.UnitX, 1500f, 900f, 1.0f, lvl2Params);
            int slicesOnLvl2 = 0;
            for (int i = 0; i < TestTime.Ticks(0.45f); i++)
            {
                sim.Step();
                slicesOnLvl2 += CountCueThisTick(sim, shiki.Id, gIdx, TohnoShikiCombo.CueSliceProjectile);
            }
            Assert.AreEqual(0, slicesOnLvl2, "Base Tohno Eyes must NEVER slice LVL 2 projectiles");
            Assert.IsTrue(pLvl2.HitEnemy, "LVL 2 projectile must pass through and hit base Tohno");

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
            Assert.AreEqual(0, slicesOnRear, "Active Eyes must NOT slice LVL 1 projectiles coming from behind");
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
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], Vector2.Zero)));
            Assert.IsFalse(TohnoShikiCombo.IsActive(shiki));
            var pOff = sim.LaunchProjectile(enemy, null, -Vector2.UnitX, 1500f, 900f, 1.0f, lvl1Params);
            int slicesGlassesOn = 0;
            for (int i = 0; i < TestTime.Ticks(0.45f); i++)
            {
                sim.Step();
                slicesGlassesOn += CountCueThisTick(sim, shiki.Id, gIdx, TohnoShikiCombo.CueSliceProjectile);
            }
            Assert.AreEqual(0, slicesGlassesOn, "With glasses back on, Tohno must NOT slice projectiles");
            Assert.IsTrue(pOff.HitEnemy, "Frontal LVL 1 projectile must hit Tohno when Eyes are off");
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
            int ngIdx = SlotIdx(shiki, ng);

            // Base Tohno: Eyes stay on F in BOTH stances, and G stays hidden & uncastable in BOTH stances.
            Assert.IsInstanceOf<TohnoShikiCombo>(sim.ActiveForm(shiki, slots[4]));
            Assert.IsTrue(sim.IsSlotVisible(shiki, slots[4]));
            Assert.IsFalse(sim.IsSlotVisible(shiki, slots[7]), "G must be hidden in base Tohno stance");
            Assert.IsFalse(sim.Apply(shiki, Order.CastOn(slots[7], enemy.Id, enemy.Position)));

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(TohnoShikiD.IsNanayaStance(shiki));
            Assert.IsInstanceOf<TohnoShikiCombo>(sim.ActiveForm(shiki, slots[4]), "Mystic Eyes must remain on F in Nanaya stance");
            Assert.IsTrue(sim.IsSlotVisible(shiki, slots[4]));
            Assert.IsFalse(sim.IsSlotVisible(shiki, slots[7]), "G must stay hidden in base Nanaya stance before evolution");
            Assert.IsFalse(sim.Apply(shiki, Order.CastOn(slots[7], enemy.Id, enemy.Position)));

            // Direct NanayaCombo still locks D during cutscene and keeps independent cooldown from Eyes.
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(ngIdx, enemy.Id, enemy.Position)));
            StepSeconds(sim, 0.25f);
            Assert.AreEqual(NanayaComboStage.Act1Opener, ng.Stage);
            Assert.Greater(ng.CooldownRemaining, 300f);
            Assert.AreEqual(0f, tg.CooldownRemaining, 1e-4f, "Mystic Eyes cooldown must remain independent when glasses were not active");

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

            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(ngIdx, enemy.Id, enemy.Position)));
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
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(ngIdx, enemy.Id, enemy.Position)));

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
            Assert.IsTrue(simKill.Apply(s2, Order.CastOn(SlotIdx(s2, NanayaCombo.Of(s2)), lowEnemy.Id, lowEnemy.Position)));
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

            // Activate Tohno F (Mystic Eyes)
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], Vector2.Zero)));
            StepSeconds(sim, 0.85f);
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));

            // Swap to Nanaya stance: Mystic Eyes stays active (cannot dodge CD via D)
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));

            // Cast Nanaya G4: connecting turns off Mystic Eyes and puts Eyes on full cooldown
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(SlotIdx(shiki, ng), enemy.Id, enemy.Position)));
            StepSeconds(sim, 0.25f);
            Assert.AreEqual(NanayaComboStage.Act1Opener, ng.Stage);
            Assert.IsFalse(TohnoShikiCombo.IsActive(shiki), "G4 connect must put Mystic Eyes glasses back on");
            Assert.Greater(tg.CooldownRemaining, tg.EffectiveCooldown(shiki) * 0.8f, "Putting glasses back on during G4 must start Mystic Eyes cooldown");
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
            int ngIdx = SlotIdx(shiki, ng);

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(ngIdx, enemy.Id, enemy.Position)));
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
            Assert.IsTrue(simDeath.Apply(sD, Order.CastOn(SlotIdx(sD, NanayaCombo.Of(sD)), eD.Id, eD.Position)));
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
        public void Stacks_TohnoAndNanayaCasts_Passive15s_AndMysticEyesWork()
        {
            var sim = new Simulation { Wtf = true };
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy1 = sim.Spawn(1, new Vector2(180f, 0f), 10000f, 340f, Loadouts.Vespa);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var d = TohnoShikiD.Of(shiki);

            Assert.AreEqual(0, d.TohnoStacks);
            Assert.AreEqual(0, d.NanayaStacks(shiki));

            // Casting Tohno or Nanaya skills into empty air (no enemy in range/line) MUST NOT grant any stacks.
            enemy1.Position = new Vector2(0f, 3000f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[0], new Vector2(600f, 0f)))); // Tohno Q miss
            StepSeconds(sim, 0.7f);
            Assert.AreEqual(0, d.TohnoStacks, "Missing Tohno Q into empty air must not grant Tohno stacks");
            Assert.AreEqual(0, d.NanayaStacks(shiki));

            shiki.Position = Vector2.Zero;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero))); // swap to Nanaya stance
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[1], new Vector2(600f, 0f)))); // Nanaya W miss
            StepSeconds(sim, 0.9f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[2], new Vector2(600f, 0f)))); // Nanaya E miss
            StepSeconds(sim, 1.3f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[5], new Vector2(600f, 0f)))); // Nanaya R miss
            StepSeconds(sim, 1.0f);
            Assert.AreEqual(0, d.NanayaStacks(shiki), "Missing Nanaya W/E/R into empty air must not grant Nanaya stacks");
            Assert.AreEqual(0, d.TohnoStacks);

            // Hitting enemy1 with 3 distinct Nanaya skills (W, multi-hit E, R): each cast grants +1 Nanaya stack once (total 3), 0 Tohno.
            shiki.Position = Vector2.Zero;
            enemy1.Position = new Vector2(180f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[1], enemy1.Position))); // Nanaya W -> knife + pass hit
            StepSeconds(sim, 1.1f);
            Assert.AreEqual(1, d.NanayaStacks(shiki), "Hitting with Nanaya W must grant +1 Nanaya stack once");

            shiki.Position = Vector2.Zero;
            enemy1.Position = new Vector2(180f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[2], enemy1.Position))); // Nanaya E -> multi-hit wave1+wave2
            StepSeconds(sim, 1.3f);
            Assert.AreEqual(2, d.NanayaStacks(shiki), "Hitting with multi-hit Nanaya E must grant +1 Nanaya stack once per cast");

            shiki.Position = Vector2.Zero;
            enemy1.Position = new Vector2(220f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[5], enemy1.Position))); // Nanaya R -> knife + finisher
            StepSeconds(sim, 1.8f);
            Assert.AreEqual(3, d.NanayaStacks(shiki), "Each hitting Nanaya skill must grant +1 Nanaya stack once per cast");
            Assert.AreEqual(0, d.TohnoStacks, "Nanaya hits must not add Tohno stacks");

            // Swap back to Tohno stance and hit enemy1 with Tohno Q & multi-hit W: each grants +1 Tohno AND -1 Nanaya once per cast.
            shiki.Position = Vector2.Zero;
            enemy1.Position = new Vector2(180f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[0], enemy1.Position)));
            StepSeconds(sim, 0.6f);
            Assert.AreEqual(1, d.TohnoStacks, "Hitting Tohno Q must grant +1 Tohno stack");
            Assert.AreEqual(2, d.NanayaStacks(shiki), "Hitting Tohno Q must subtract 1 Nanaya stack");

            shiki.Position = Vector2.Zero;
            enemy1.Position = new Vector2(120f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[1], enemy1.Position)));
            StepSeconds(sim, 1.0f);
            Assert.AreEqual(2, d.TohnoStacks, "Multi-hit Tohno W must grant +1 Tohno stack once per cast");
            Assert.AreEqual(1, d.NanayaStacks(shiki), "Multi-hit Tohno W must subtract 1 Nanaya stack once per cast");

            // Tohno F (Mystic Eyes) grants +1 Tohno stack every 1.0 s while active (without subtracting Nanaya).
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], Vector2.Zero)));
            StepSeconds(sim, 0.85f); // finish 0.72 s cast
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));
            int beforeG = d.TohnoStacks;
            StepSeconds(sim, 3.2f);
            Assert.AreEqual(beforeG + 3, d.TohnoStacks, "Mystic Eyes must grant +1 Tohno stack per full second");
            Assert.AreEqual(1, d.NanayaStacks(shiki));

            // Putting glasses back on stops Eyes gain and clears partial timer.
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], Vector2.Zero)));
            Assert.IsFalse(TohnoShikiCombo.IsActive(shiki));
            Assert.AreEqual(0f, d.MysticEyesStackTimer, 1e-5f);

            // Passive +1 Tohno every 15 seconds while alive in combat/sandbox.
            d.PassiveTohnoStackTimer = 0f;
            int beforePassive = d.TohnoStacks;
            StepSeconds(sim, 14.5f);
            Assert.AreEqual(beforePassive, d.TohnoStacks, "No passive Tohno stack before 15 s");
            StepSeconds(sim, 0.8f);
            Assert.AreEqual(beforePassive + 1, d.TohnoStacks, "Must grant +1 passive Tohno stack every 15 s");
        }

        [Test]
        public void Stuns_RestrictedToTohnoW_TohnoE_NanayaR_AndNanayaE2Only()
        {
            var sim = new Simulation { Wtf = true };
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(110f, 0f), 10000f, 340f, Loadouts.Vespa);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var d = TohnoShikiD.Of(shiki);

            // Base Tohno W MUST stun.
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[1], enemy.Position)));
            StepSeconds(sim, 0.30f);
            Assert.IsTrue(enemy.IsStunned, "Base Tohno W must stun");
            StepSeconds(sim, 1.20f);
            Assert.IsFalse(enemy.IsStunned, "Base Tohno W stun must expire after flurry ends");

            // Base Tohno R must NOT stun (slows only).
            shiki.Position = Vector2.Zero;
            enemy.Position = new Vector2(260f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[5], enemy.Position)));
            StepSeconds(sim, 1.05f);
            Assert.IsFalse(enemy.IsStunned, "Tohno R must NOT stun");
            StepSeconds(sim, 1.0f);

            // Base Tohno E must NOT stun (launch/slam knockback only).
            shiki.Position = Vector2.Zero;
            enemy.Position = new Vector2(90f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(slots[2], enemy.Id, enemy.Position)));
            StepSeconds(sim, 0.40f);
            Assert.IsFalse(enemy.IsStunned, "Tohno E must NOT stun");
            StepSeconds(sim, 2.5f);
            Assert.IsFalse(enemy.IsStunned);

            // True Tohno W MUST also stun.
            d.CompleteEvolution(sim, shiki, TohnoEvolution.TrueTohno);
            shiki.Position = Vector2.Zero;
            enemy.Position = new Vector2(110f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[1], enemy.Position)));
            StepSeconds(sim, 0.30f);
            Assert.IsTrue(enemy.IsStunned, "True Tohno W must stun");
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

            // Killing an enemy with Tohno Q: Q hit grants +1 Tohno (-1 Nanaya clamped at 0), and kill grants +KillNanayaGain without removing Tohno.
            int killGain = d.KillNanayaGain;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[0], enemy.Position)));
            StepSeconds(sim, 0.5f);
            Assert.IsFalse(enemy.IsAlive);
            Assert.AreEqual(1, d.TohnoStacks, "Kill must NOT subtract Tohno stacks");
            Assert.AreEqual(killGain, d.NanayaStacks(shiki), "Hero kill must grant +KillNanayaGain Nanaya stacks");

            // Killing another enemy when Tohno has 25 stacks: Tohno stays 25, Nanaya rises killGain -> 2 * killGain.
            d.TohnoStacks = 25;
            var enemy2 = sim.Spawn(1, new Vector2(500f, 0f), 100f, 340f, Loadouts.Vespa);
            sim.ApplyDamage(shiki, enemy2, 500f);
            Assert.IsFalse(enemy2.IsAlive);
            Assert.AreEqual(25, d.TohnoStacks, "Hero kill must not penalize Tohno stacks");
            Assert.AreEqual(killGain * 2, d.NanayaStacks(shiki), "Second hero kill must add +KillNanayaGain Nanaya stacks");

            // Death no longer subtracts Nanaya stacks or changes Tohno stacks.
            sim.ForceKill(shiki);
            Assert.AreEqual(25, d.TohnoStacks, "Death must not change Tohno stacks");
            Assert.AreEqual(killGain * 2, d.NanayaStacks(shiki), "Death must no longer subtract Nanaya stacks");

            // Round reset preserves both stack pools (match-long persistence).
            shiki.Health = shiki.MaxHealth;
            d.ModifyNanayaStacks(shiki, 5);
            int expectedBase = killGain * 2 + 5;
            d.OnRoundReset(sim, shiki);
            Assert.AreEqual(25, d.TohnoStacks, "Tohno stacks must persist across rounds");
            Assert.AreEqual(expectedBase, d.NanayaStacks(shiki), "Nanaya stacks must persist across rounds");

            // Pairing Master Len adds permanent non-burnable +25 floor to Nanaya stacks.
            var len = sim.SpawnMaster(shiki, Loadouts.Len);
            Assert.AreEqual(25, d.NanayaFloor(shiki));
            Assert.AreEqual(expectedBase + 25, d.NanayaStacks(shiki), "Master Len must add +25 on top of base stacks");
            Assert.IsTrue(sim.TryGetSecondaryResourceBar(shiki, out var lenBar));
            Assert.AreEqual((float)(expectedBase + 25), lenBar.Value, 1e-4f);
            Assert.AreEqual(25f, lenBar.Threshold1, 1e-4f, "Master Len floor threshold must be exposed on Nanaya bar");

            // Cancelling a cast before completion via Master Len (Stop, Move, or another cast) must NEVER grant Tohno or Nanaya stacks.
            d.TohnoStacks = 10;
            d.NanayaBaseStacks = 0;
            d.PassiveTohnoStackTimer = 0f;
            var tq = TohnoShikiQ.Of(shiki);
            var tw = TohnoShikiW.Of(shiki);
            tq.CooldownRemaining = 0f;
            tw.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[0], new Vector2(400f, 0f))));
            Assert.IsNotNull(shiki.Casting);
            Assert.AreEqual(10, d.TohnoStacks, "Starting Tohno Q cast must not grant a stack before completion.");
            Assert.IsTrue(sim.Apply(shiki, Order.Stop()));
            Assert.IsNull(shiki.Casting);
            Assert.AreEqual(0f, tq.CooldownRemaining, 1e-4f, "Master Len stop-cancel keeps cooldown at 0.");
            Assert.AreEqual(10, d.TohnoStacks, "Master Len stop-cancel must not grant Tohno stacks.");

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[0], new Vector2(400f, 0f))));
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[1], new Vector2(400f, 0f)))); // Len cancels Q with W
            Assert.IsTrue(sim.Apply(shiki, Order.Move(new Vector2(50f, 0f))));           // Len cancels W with Move
            Assert.AreEqual(10, d.TohnoStacks, "Chaining Master Len cast cancels must not grant Tohno stacks.");
            Assert.AreEqual(0f, tq.CooldownRemaining, 1e-4f);
            Assert.AreEqual(0f, tw.CooldownRemaining, 1e-4f);

            // Same check in Nanaya stance: Len-cancelling Nanaya E / R must not grant Nanaya stacks.
            d.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(d.NanayaStance);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[2], new Vector2(400f, 0f)))); // Nanaya E (0.18 s cast)
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[5], new Vector2(400f, 0f)))); // Len cancels E with R (0.36 s cast)
            Assert.IsTrue(sim.Apply(shiki, Order.Stop()));
            Assert.AreEqual(25, d.NanayaStacks(shiki), "Master Len cast-cancel must not grant Nanaya stacks.");
            d.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero))); // back to Tohno stance

            // Hitting an enemy with Tohno W with Master Len increments Tohno and never drops Nanaya stacks below 25.
            d.TohnoStacks = 10;
            d.NanayaBaseStacks = 0;
            shiki.Position = Vector2.Zero;
            var enemyHit = sim.Spawn(1, new Vector2(120f, 0f), 5000f, 340f, Loadouts.Vespa);
            Assert.AreEqual(25, d.NanayaStacks(shiki), "Master Len +25 Nanaya bonus must be non-burnable");
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[1], enemyHit.Position)));
            StepSeconds(sim, 0.25f);
            Assert.AreEqual(11, d.TohnoStacks, "Hitting Tohno W must grant +1 Tohno stack.");
            Assert.AreEqual(25, d.NanayaStacks(shiki), "Tohno hit -1 penalty must never drop below Master Len +25 floor");
            sim.ForceKill(enemyHit);

            // Reaching Nanaya - Tohno >= 30 on a hitting Nanaya skill must defer Pure Nanaya awakening until the triggering skill finishes.
            var simDefer = new Simulation();
            var shikiDefer = SpawnTohno(simDefer, 0, Vector2.Zero);
            var targetDefer = simDefer.Spawn(1, new Vector2(220f, 0f), 5000f, 340f, Loadouts.Vespa);
            var dDefer = TohnoShikiD.Of(shikiDefer);
            dDefer.TohnoStacks = 0;
            dDefer.NanayaBaseStacks = dDefer.EvolutionStackDiff - 1;
            dDefer.NanayaStance = true;
            Assert.IsTrue(simDefer.Apply(shikiDefer, Order.Cast(slots[1], targetDefer.Position))); // Nanaya W backflip + knife hit -> pass dash
            StepSeconds(simDefer, 0.55f); // knife hits (~0.49 s) while stalk/pass is still active
            Assert.AreEqual(dDefer.EvolutionStackDiff, dDefer.NanayaStacks(shikiDefer));
            Assert.AreEqual(TohnoEvolution.None, dDefer.Evolution, "Pure Nanaya awakening must wait for the triggering Nanaya skill to finish.");
            StepSeconds(simDefer, 1.0f);
            Assert.AreEqual(TohnoEvolution.PureNanaya, dDefer.Evolution, "Pure Nanaya must awaken cleanly once the triggering skill ends.");
            Assert.IsTrue(dDefer.IsPureNanayaAwakening, "Pure Nanaya awakening sequence must start once free.");

            // Mystic Eyes (F) Tohno stack gain is capped at +25 across the entire match (persists across rounds & resets on rematch/training restore).
            StepSeconds(sim, 2.5f);
            d.TohnoStacks = 15;
            d.NanayaBaseStacks = 10; // 10 + 25 Len = 35 Nanaya (|diff| = 20 < 30 both before and after +25 Tohno)
            d.MysticEyesTohnoGained = 0;
            d.PassiveTohnoStackTimer = 0f;
            var eyes = TohnoShikiCombo.Of(shiki);
            eyes.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], Vector2.Zero)));
            StepSeconds(sim, 0.85f);
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));
            d.MysticEyesTohnoGained = d.MysticEyesTohnoCap - 2;
            int beforeCap = d.TohnoStacks;
            StepSeconds(sim, 5.2f);
            Assert.AreEqual(d.MysticEyesTohnoCap, d.MysticEyesTohnoGained, "Mystic Eyes must cap match-wide Tohno gain at MysticEyesTohnoCap.");
            Assert.AreEqual(beforeCap + 2, d.TohnoStacks, "Mystic Eyes must stop granting Tohno stacks once match cap (+25) is reached.");
            d.OnRoundReset(sim, shiki);
            Assert.AreEqual(d.MysticEyesTohnoCap, d.MysticEyesTohnoGained, "MysticEyesTohnoGained must persist across rounds.");

            // Reaching cap 100 with Master Len and dying preserves 100.
            d.ModifyNanayaStacks(shiki, 200);
            Assert.AreEqual(100, d.NanayaStacks(shiki));
            sim.ForceKill(shiki);
            Assert.AreEqual(100, d.NanayaStacks(shiki), "Dying at 100 cap must keep 100 Nanaya stacks");

            // Snapshot round-trip preserves TohnoStacks, NanayaBaseStacks, MysticEyesStackTimer, MysticEyesTohnoGained, PassiveTohnoStackTimer, and Master Len floor.
            shiki.Health = shiki.MaxHealth;
            d.TohnoStacks = 42;
            d.MysticEyesStackTimer = 0.65f;
            d.PassiveTohnoStackTimer = 7.25f;
            var clone = CloneSnapshot(sim);
            var shikiClone = clone.GetUnit(shiki.Id);
            var dClone = TohnoShikiD.Of(shikiClone);
            Assert.AreEqual(42, dClone.TohnoStacks);
            Assert.AreEqual(d.NanayaBaseStacks, dClone.NanayaBaseStacks);
            Assert.AreEqual(100, dClone.NanayaStacks(shikiClone));
            Assert.AreEqual(0.65f, dClone.MysticEyesStackTimer, 1e-4f);
            Assert.AreEqual(d.MysticEyesTohnoCap, dClone.MysticEyesTohnoGained);
            Assert.AreEqual(7.25f, dClone.PassiveTohnoStackTimer, 1e-4f);

            // RestoreTrainingUnits resets accumulated stacks & eyes cap to 0 while keeping Master Len's +25 floor intact.
            sim.RestoreTrainingUnits();
            Assert.AreEqual(0, d.TohnoStacks);
            Assert.AreEqual(0, d.NanayaBaseStacks);
            Assert.AreEqual(0, d.MysticEyesTohnoGained);
            Assert.AreEqual(25, d.NanayaStacks(shiki), "RestoreTrainingUnits must keep Master Len +25 bonus");

            // Switching Master away from Len removes the +25 bonus cleanly.
            sim.SetMasterLoadout(len, Loadouts.Rin);
            Assert.AreEqual(0, d.NanayaFloor(shiki));
            Assert.AreEqual(0, d.NanayaStacks(shiki));
        }

        [Test]
        public void StanceSwapD_SwapsWithoutCancellingLockSteppingOrGrantingBonusStacks()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(180f, 0f), 3000f, 340f);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var d = TohnoShikiD.Of(shiki);

            d.TohnoStacks = 30;
            d.NanayaBaseStacks = 30;

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[0], enemy.Position)));
            StepSeconds(sim, 0.35f);
            float lockBefore = shiki.LockRemaining;
            Vector2 beforePos = shiki.Position;
            int nanayaBeforeD = d.NanayaStacks(shiki);

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], beforePos + new Vector2(0f, 300f))));
            Assert.IsTrue(d.NanayaStance);
            Assert.AreEqual(lockBefore, shiki.LockRemaining, 1e-4f, "D must not cancel recovery lock");
            Assert.AreEqual(0f, Vector2.Distance(beforePos, shiki.Position), 1e-3f, "D must not blink-step");
            Assert.AreEqual(nanayaBeforeD, d.NanayaStacks(shiki), "D must not grant bonus Stance-Cancel stacks");
            Assert.IsNull(TohnoResonanceModifier.Of(shiki), "D must not grant TohnoResonanceModifier");
            Assert.AreEqual(d.Cooldown, d.CooldownRemaining, 1e-3f, "D must use normal full cooldown");
        }

        [Test]
        public void NoMindStates_NoAnemia_NoBloodlustLock_NoNanayaDomDashBonus()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(200f, 0f), 2000f, 340f, Loadouts.Vespa);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var d = TohnoShikiD.Of(shiki);
            var g = TohnoShikiCombo.Of(shiki);

            // Higher Tohno stacks below evolution diff threshold (40 vs 20): still LVL 1 slice, no Anemia after 6 s of Eyes.
            d.TohnoStacks = 40;
            d.NanayaBaseStacks = 20;
            Assert.AreEqual(1, g.EffectiveProjectileSliceMaxLevel(shiki));
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], Vector2.Zero)));
            StepSeconds(sim, 0.85f);
            StepSeconds(sim, 6.5f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], Vector2.Zero)));
            Assert.AreEqual(0f, shiki.Modifiers.Count > 0 ? shiki.Modifiers[0].IncomingDamageAmpPercent : 0f, 1e-4f,
                "Anemia is removed: putting glasses back on must never apply any overload debuff");

            // Higher Nanaya stacks below evolution diff threshold (even after +KillNanayaGain): no dash speed bonus, no 40% kill CD refund, no BloodlustLock.
            d.TohnoStacks = 25;
            d.NanayaBaseStacks = 40;
            d.NanayaStance = false;
            Assert.AreEqual(1f, TohnoShikiD.NanayaDashSpeedMultiplier(shiki), 1e-4f);

            var nq = NanayaQ.Of(shiki);
            nq.CooldownRemaining = 5.0f;
            sim.ApplyDamage(shiki, enemy, enemy.MaxHealth + 100f);
            Assert.AreEqual(5.0f, nq.CooldownRemaining, 1e-3f, "Base form kill must not refund 40% CD");
            Assert.IsFalse(d.NanayaStance, "Base form kill must not force Nanaya stance");
            Assert.IsTrue(d.CanUseInCurrentState(sim, shiki), "Base form kill must not lock D");
        }

        [Test]
        public void Evolution_AutoTriggersTrueTohnoAndPureNanaya_UpgradesEyesAndDeferredDamage_AndPersistsAcrossRounds()
        {
            // Path A: Tohno lead >= EvolutionStackDiff (30) -> instant TrueTohno (no QTE; D = upgraded Mystic Eyes, F = Death Fissure, G = TrueTohnoCombo, 50% deferred damage).
            var simA = new Simulation();
            var trueT = SpawnTohno(simA, 0, Vector2.Zero);
            var targetA = simA.Spawn(1, new Vector2(220f, 0f), 4000f, 340f, Loadouts.Vespa);
            var dA = TohnoShikiD.Of(trueT);
            var eyesA = TohnoShikiCombo.Of(trueT);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            Assert.IsTrue(simA.IsSlotVisible(trueT, slots[4]), "F slot (Mystic Eyes) must be visible before evolution");
            Assert.IsFalse(simA.IsSlotVisible(trueT, slots[7]), "G slot must be hidden before evolution");

            // Difference of 29 (e.g. 49 vs 20) must NOT evolve yet.
            dA.TohnoStacks = 20 + dA.EvolutionStackDiff - 1;
            dA.NanayaBaseStacks = 20;
            simA.Step();
            Assert.AreEqual(TohnoEvolution.None, dA.Evolution, "Lead of diff-1 must not trigger evolution");

            // Difference of 30 (50 vs 20) triggers instant TrueTohno without QTE.
            dA.TohnoStacks = 20 + dA.EvolutionStackDiff;
            simA.Step();
            Assert.IsFalse(dA.QteTrial.Active, "EvolutionStackDiff Tohno lead must evolve instantly without QTE");
            Assert.AreEqual(TohnoEvolution.TrueTohno, dA.Evolution);
            Assert.IsInstanceOf<SatsujinkiF>(simA.ActiveForm(trueT, slots[3]), "True Tohno must expose SatsujinkiF on D");
            Assert.IsInstanceOf<TohnoShikiCombo>(simA.ActiveForm(trueT, slots[4]), "True Tohno must keep Mystic Eyes on F");
            Assert.IsTrue(simA.IsSlotVisible(trueT, slots[7]), "True Tohno must unhide G slot");
            Assert.IsInstanceOf<TrueTohnoCombo>(simA.ActiveForm(trueT, slots[7]));

            // Upgraded True Tohno Eyes: LVL 2 slice, +25% MS, 0% bonus damage (base Eyes only), -12/s vision decay, 1 s put-on recast CD, 5 s re-open CD.
            Assert.AreEqual(2, eyesA.EffectiveProjectileSliceMaxLevel(trueT));
            Assert.IsFalse(eyesA.HasUnlimitedProjectileSlice(trueT));
            Assert.AreEqual(0f, eyesA.EffectiveOutgoingDamagePercent(trueT), 1e-3f, "True Tohno Eyes must not inherit base Eyes +25% damage bonus");
            Assert.AreEqual(25f, eyesA.EffectiveMoveSpeedPercent(trueT), 1e-3f);
            Assert.AreEqual(12f, eyesA.EffectiveVisionDecayPerSecond(trueT), 1e-3f);
            Assert.AreEqual(5.0f, eyesA.EffectiveCooldown(trueT), 1e-3f);
            Assert.AreEqual(1.0f, eyesA.EffectiveRecastCooldown(trueT), 1e-3f);

            trueT.Facing = Vector2.UnitX;
            trueT.FacingGoal = Vector2.UnitX;
            Assert.IsTrue(simA.Apply(trueT, Order.Cast(slots[4], Vector2.Zero)));
            StepSeconds(simA, 0.85f);
            Assert.IsTrue(TohnoShikiCombo.IsActive(trueT));
            var modA = TohnoMysticEyesModifier.Of(trueT);
            Assert.AreEqual(0f, modA.OutgoingDamagePercent, 1e-3f, "True Tohno active Eyes must grant 0% bonus outgoing damage");
            Assert.AreEqual(25f, modA.MoveSpeedPercent, 1e-3f, "True Tohno active Eyes must grant +25% move speed");
            Assert.Greater(eyesA.CooldownRemaining, 0.5f, "Turning Eyes on in True Tohno must apply 1 s put-on recast lockout");
            Assert.LessOrEqual(eyesA.CooldownRemaining, 1.05f, "True Tohno put-on lockout must be 1 s");
            Assert.IsFalse(simA.Apply(trueT, Order.Cast(slots[4], Vector2.Zero)), "Must not toggle Eyes off before 1 s recast CD elapses");

            // Slices frontal enemy LVL 1 and LVL 2 projectiles, does NOT slice LVL 3 projectile.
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
            var pLvl1 = simA.LaunchProjectile(targetA, null, -Vector2.UnitX, 1500f, 900f, 1.0f, lvl1Params);
            StepSeconds(simA, 0.35f);
            Assert.IsFalse(pLvl1.HitEnemy, "True Tohno Eyes must slice frontal LVL 1 projectiles");

            var lvl2Params = new ProjectileParams
            {
                Radius = 45f,
                ForwardRadius = 45f,
                Level = 2,
                CollideWithAttacks = true,
                HitUnits = true,
                DestroyOnHit = true,
                RehitDelay = -1f,
            };
            var pLvl2 = simA.LaunchProjectile(targetA, null, -Vector2.UnitX, 1500f, 900f, 1.0f, lvl2Params);
            StepSeconds(simA, 0.35f);
            Assert.IsFalse(pLvl2.HitEnemy, "True Tohno Eyes must slice frontal LVL 2 projectiles");

            var lvl3Params = new ProjectileParams
            {
                Radius = 45f,
                ForwardRadius = 45f,
                Level = 3,
                CollideWithAttacks = true,
                HitUnits = true,
                DestroyOnHit = true,
                RehitDelay = -1f,
            };
            var pLvl3 = simA.LaunchProjectile(targetA, null, -Vector2.UnitX, 1500f, 900f, 1.0f, lvl3Params);
            StepSeconds(simA, 0.35f);
            Assert.IsTrue(pLvl3.HitEnemy, "True Tohno Eyes must NOT slice LVL 3 projectiles (capped at LVL 2)");

            // Vision decays at TrueTohnoVisionDecayPerSecond (12/s) rate.
            float visBefore = simA.GetUnitVision(trueT).Radius;
            StepSeconds(simA, 2.0f);
            Assert.AreEqual(visBefore - eyesA.TrueTohnoVisionDecayPerSecond * 2.0f, simA.GetUnitVision(trueT).Radius, 3f, "True Tohno Eyes vision must decay at TrueTohnoVisionDecayPerSecond");

            // Wait out 5 s toggle CD -> turn Eyes off -> another 5 s CD before turning back on!
            StepSeconds(simA, 3.0f);
            Assert.IsTrue(simA.Apply(trueT, Order.Cast(slots[4], Vector2.Zero)));
            Assert.IsFalse(TohnoShikiCombo.IsActive(trueT));
            Assert.AreEqual(5.0f, eyesA.CooldownRemaining, 0.15f, "Turning Eyes off in True Tohno must set 5 s cooldown");
            Assert.IsFalse(simA.Apply(trueT, Order.Cast(slots[4], Vector2.Zero)), "Must not re-open Eyes before 5 s CD elapses");

            // Deferred damage stores 50% of dealt skill damage.
            Assert.AreEqual(50f, dA.DeferredStorePct, 1e-3f);
            float hpBeforeQ = targetA.Health;
            Assert.IsTrue(simA.Apply(trueT, Order.Cast(slots[0], targetA.Position)));
            StepSeconds(simA, 0.55f);
            float dealtQ = hpBeforeQ - targetA.Health;
            Assert.Greater(dealtQ, 50f);
            Assert.AreEqual(dealtQ * 0.50f, TohnoDeferredDamageModifier.TotalOn(targetA, trueT), 2.0f,
                "True Tohno skills must store 50% of dealt damage as deferred Death-Line wounds");

            // Persists across death & round reset, and hides evolution bars once evolved.
            Assert.IsFalse(simA.TryGetResourceBar(trueT, out _), "TrueTohno must hide primary evolution bar");
            Assert.IsFalse(simA.TryGetSecondaryResourceBar(trueT, out _), "TrueTohno must hide secondary evolution bar");
            simA.ForceKill(trueT);
            simA.Step();
            Assert.AreEqual(TohnoEvolution.TrueTohno, dA.Evolution);

            // Path B: Nanaya lead >= EvolutionStackDiff (30) -> instant PureNanaya (no QTE; permanently disables Tohno stance, exposes NanayaF on F & PureNanayaCombo on G, resets Q on kill).
            var simB = new Simulation();
            var pure = SpawnTohno(simB, 0, Vector2.Zero);
            var victim = simB.Spawn(1, new Vector2(200f, 0f), 1000f, 340f, Loadouts.Vespa);
            var dB = TohnoShikiD.Of(pure);

            // Difference of 29 (15 vs 44) must NOT evolve yet; Master Len floor (+25) alone (0 vs 25) also stays unevolved.
            dB.TohnoStacks = 15;
            dB.NanayaBaseStacks = 15 + dB.EvolutionStackDiff - 1;
            simB.Step();
            Assert.AreEqual(TohnoEvolution.None, dB.Evolution, "Nanaya lead of diff-1 must not trigger evolution");

            dB.NanayaBaseStacks = 15 + dB.EvolutionStackDiff;
            simB.Step();
            Assert.IsFalse(dB.QteTrial.Active, "EvolutionStackDiff Nanaya lead must evolve instantly without QTE");
            Assert.AreEqual(TohnoEvolution.PureNanaya, dB.Evolution);
            Assert.IsTrue(TohnoShikiD.IsNanayaStance(pure));
            Assert.IsTrue(dB.IsPassiveFor(pure), "PureNanaya must disable active D toggle");
            Assert.IsFalse(dB.CanUseInCurrentState(simB, pure));
            Assert.IsTrue(simB.IsSlotVisible(pure, slots[4]), "PureNanaya must expose NanayaF on F slot");
            Assert.IsInstanceOf<NanayaF>(simB.ActiveForm(pure, slots[4]));
            Assert.IsTrue(simB.IsSlotVisible(pure, slots[7]), "PureNanaya must unhide G slot");
            Assert.IsInstanceOf<PureNanayaCombo>(simB.ActiveForm(pure, slots[7]));
            Assert.IsFalse(simB.TryGetResourceBar(pure, out _), "PureNanaya must hide primary evolution bar");
            Assert.IsFalse(simB.TryGetSecondaryResourceBar(pure, out _), "PureNanaya must hide secondary evolution bar");

            NanayaQ.Of(pure).CooldownRemaining = 5f;
            simB.ApplyDamage(pure, victim, victim.MaxHealth + 100f);
            Assert.AreEqual(0f, NanayaQ.Of(pure).CooldownRemaining, 1e-4f, "PureNanaya kill must reset NanayaQ");

            // Snapshot round-trip preserves Evolution.
            var cloneB = CloneSnapshot(simB);
            Assert.AreEqual(TohnoEvolution.PureNanaya, TohnoShikiD.Of(cloneB.GetUnit(pure.Id)).Evolution);

            // Path C: Round 6 automatic evolution picks whichever form has more points (tie breaks by current stance).
            var simR = new Simulation();
            simR.Rounds.Enabled = true;
            var shikiTohnoLead = SpawnTohno(simR, 0, Vector2.Zero);
            var shikiNanayaLead = SpawnTohno(simR, 1, new Vector2(600f, 0f));
            var shikiTieNanaya = SpawnTohno(simR, 0, new Vector2(0f, 600f));
            var dTL = TohnoShikiD.Of(shikiTohnoLead);
            var dNL = TohnoShikiD.Of(shikiNanayaLead);
            var dTN = TohnoShikiD.Of(shikiTieNanaya);

            // Advance to Round 5 with small leads (< EvolutionStackDiff): none evolve yet.
            for (int r = 1; r <= dTL.AutoEvolutionRound - 1; r++)
            {
                if (simR.Rounds.Duel.IsActive) simR.EndRound(0, RoundEndReason.Forced);
                simR.StartRound();
                dTL.TohnoStacks = 22;
                dTL.NanayaBaseStacks = 14;
                dNL.TohnoStacks = 10;
                dNL.NanayaBaseStacks = 24;
                dTN.TohnoStacks = 18;
                dTN.NanayaBaseStacks = 18;
                dTN.NanayaStance = true;
                simR.Step();
                Assert.AreEqual(TohnoEvolution.None, dTL.Evolution, $"Round {r} must not auto-evolve below diff threshold");
                Assert.AreEqual(TohnoEvolution.None, dNL.Evolution, $"Round {r} must not auto-evolve below diff threshold");
                Assert.AreEqual(TohnoEvolution.None, dTN.Evolution, $"Round {r} must not auto-evolve on tie");
            }

            if (simR.Rounds.Duel.IsActive) simR.EndRound(0, RoundEndReason.Forced);
            // Entering AutoEvolutionRound auto-evolves all three immediately by higher score (tie -> PureNanaya).
            simR.StartRound();
            Assert.AreEqual(dTL.AutoEvolutionRound, simR.Rounds.RoundNumber);
            Assert.AreEqual(TohnoEvolution.TrueTohno, dTL.Evolution, "Round 6 must auto-evolve into TrueTohno when Tohno > Nanaya");
            Assert.AreEqual(TohnoEvolution.PureNanaya, dNL.Evolution, "Round 6 must auto-evolve into PureNanaya when Nanaya > Tohno");
            Assert.AreEqual(TohnoEvolution.PureNanaya, dTN.Evolution, "Round 6 tie must respect current Nanaya stance");
        }

        [Test]
        public void EvolvedCombos_NoCombatLevel_260sCooldown_5xDamage_AndPureNanayaAccumulatedCounterWithMissingHp()
        {
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);

            // 1) True Tohno G: no LVL, 260 s CD, 5 × AGI pure damage + deferred pop, ignores LVL shields.
            var simA = new Simulation();
            var trueT = SpawnTohno(simA, 0, Vector2.Zero);
            var targetA = simA.Spawn(1, new Vector2(140f, 0f), 10000f, 340f, Loadouts.Vespa);
            TohnoShikiD.Of(trueT).CompleteEvolution(simA, trueT, TohnoEvolution.TrueTohno);
            var ttg = TrueTohnoCombo.Of(trueT);

            Assert.AreEqual(0, ttg.BaseCombatLevel, "TrueTohnoCombo must have no LVL");
            Assert.IsFalse(ttg.HasCombatLevel);
            Assert.AreEqual(0, ttg.EffectiveCombatLevel(trueT));
            Assert.AreEqual(260f, ttg.Cooldown, 1e-3f);
            Assert.AreEqual(5.0f, ttg.DamageAgiMult, 1e-3f);

            // LVL 4 defense on enemy must NOT block no-LVL TrueTohnoCombo.
            var targetAMaster = simA.SpawnMaster(targetA, Loadouts.Rin);
            targetAMaster.MasterMana = targetAMaster.MasterMaxMana;
            simA.ApplyDefense(targetA, targetA, level: 4, duration: 3f, angle: 360f, ParryKind.None);
            float hpBeforeG = targetA.Health;
            Assert.IsTrue(simA.Apply(trueT, Order.CastOn(slots[7], targetA.Id, targetA.Position)));
            StepSeconds(simA, 0.20f);
            Assert.IsTrue(ttg.Active, "No-LVL TrueTohnoCombo must start regardless of enemy LVL defense");
            Assert.IsFalse(targetA.AreSealsRevoked || targetA.AreMasterAbilitiesRevoked,
                "Non-lethal TrueTohnoCombo must NOT lock the victim's Command Seals or Master abilities");
            StepSeconds(simA, 3.25f);
            Assert.AreEqual(TrueTohnoComboStage.PlungeAndKill, ttg.Stage);
            Assert.AreEqual(0u, ttg.PhaseFlags & TrueTohnoCombo.FlagPlungeExecute,
                "Non-execute TrueTohnoCombo must not flag plunge dissolve/execute");
            StepSeconds(simA, 1.10f);
            Assert.IsFalse(ttg.Active);
            Assert.IsTrue(targetA.IsAlive);
            Assert.AreEqual(trueT.Agility * 5f, hpBeforeG - targetA.Health, 1.0f,
                "TrueTohnoCombo above execute threshold must deal 5 × AGI pure damage");

            // Execute target (< 30% effective HP): locks Seals/Master, latches FlagPlungeExecute at 3.20 s (round-tripped in snapshot), and kills cleanly.
            Assert.AreEqual(30f, ttg.ExecuteHpPercent, 1e-3f);
            ttg.CooldownRemaining = 0f;
            targetA.Health = targetA.MaxHealth * 0.29f;
            Assert.IsTrue(simA.Apply(trueT, Order.CastOn(slots[7], targetA.Id, targetA.Position)));
            StepSeconds(simA, 0.20f);
            Assert.IsTrue(ttg.Active);
            Assert.IsTrue(targetA.AreSealsRevoked && targetA.AreMasterAbilitiesRevoked,
                "Lethal TrueTohnoCombo (execute threshold) must lock victim's Command Seals and Master abilities");
            Assert.IsFalse(simA.Apply(targetA, Order.Cast(Loadouts.Slots(Loadouts.Rin)[0], targetA.Position).WithMaster()),
                "Victim's Command Seal Q must be blocked during lethal TrueTohnoCombo");
            StepSeconds(simA, 3.25f);
            Assert.AreEqual(TrueTohnoComboStage.PlungeAndKill, ttg.Stage);
            Assert.AreNotEqual(0u, ttg.PhaseFlags & TrueTohnoCombo.FlagPlungeExecute,
                "Execute-threshold TrueTohnoCombo must set FlagPlungeExecute on entering PlungeAndKill");
            var ttgSnap = CloneSnapshot(simA);
            Assert.AreNotEqual(0u, TrueTohnoCombo.Of(ttgSnap.GetUnit(trueT.Id)).PhaseFlags & TrueTohnoCombo.FlagPlungeExecute,
                "Snapshot must preserve TrueTohnoCombo.FlagPlungeExecute");
            // Minor heal during the 1 s plunge aftermath must not contradict the latched execute dissolve.
            targetA.Health = targetA.MaxHealth * 0.36f;
            StepSeconds(simA, 1.10f);
            Assert.IsFalse(ttg.Active);
            Assert.IsFalse(targetA.IsAlive, "Latched FlagPlungeExecute must execute target on plunge completion");

            // Pure-damage lethal TrueTohnoCombo above 30% HP (e.g. squishy target whose HP <= 5 × AGI) must ALSO lock Seals.
            var squishyA = simA.Spawn(1, new Vector2(140f, 0f), 400f, 340f, Loadouts.Vespa);
            var squishyMaster = simA.SpawnMaster(squishyA, Loadouts.Rin);
            squishyMaster.MasterMana = squishyMaster.MasterMaxMana;
            ttg.CooldownRemaining = 0f;
            squishyA.Health = 350f; // 87.5% HP (> 30% execute threshold), but < 5 × AGI pure damage
            Assert.IsTrue(ttg.WillKillVictim(simA, trueT, squishyA));
            Assert.IsTrue(simA.Apply(trueT, Order.CastOn(slots[7], squishyA.Id, squishyA.Position)));
            StepSeconds(simA, 0.20f);
            Assert.IsTrue(squishyA.AreSealsRevoked && squishyA.AreMasterAbilitiesRevoked,
                "Lethal TrueTohnoCombo (enough pure damage to kill) must lock victim's Command Seals");
            StepSeconds(simA, 4.30f);
            Assert.IsFalse(squishyA.IsAlive);

            // 2) Pure Nanaya G: no LVL, 240 s CD, Ricardo-style 75 single / 150 accumulated counter,
            // 5 × AGI + 50% missing HP pure damage, NO instant execute, NO post-stun.
            var simB = new Simulation();
            var pure = SpawnTohno(simB, 0, Vector2.Zero);
            var attacker = simB.Spawn(1, new Vector2(220f, 0f), 10000f, 340f, Loadouts.Vespa);
            TohnoShikiD.Of(pure).CompleteEvolution(simB, pure, TohnoEvolution.PureNanaya);
            var png = PureNanayaCombo.Of(pure);

            Assert.AreEqual(0, png.BaseCombatLevel, "PureNanayaCombo must have no LVL");
            Assert.IsFalse(png.HasCombatLevel);
            Assert.AreEqual(0, png.EffectiveCombatLevel(pure));
            Assert.AreEqual(DamageKind.Pure, png.DamageKind, "PureNanayaCombo must deal Pure damage");
            Assert.AreEqual(240f, png.Cooldown, 1e-3f);
            Assert.AreEqual(5.0f, png.DamageAgiMult, 1e-3f);
            Assert.AreEqual(50f, png.MissingHpDamagePercent, 1e-3f);
            Assert.AreEqual(75f, png.CounterMinDamage, 1e-3f);
            Assert.AreEqual(150f, png.CounterAccumulatedDamage, 1e-3f);
            Assert.AreEqual(0f, png.PostStunDuration, 1e-3f);

            // Drop Nanaya HP to 40% (so missing HP is large) and drop enemy HP to 20% (2000 HP, survives non-lethal combo -> NO seal lock!).
            var attackerMaster = simB.SpawnMaster(attacker, Loadouts.Rin);
            attackerMaster.MasterMana = attackerMaster.MasterMaxMana;
            var pureMaster = simB.SpawnMaster(pure, Loadouts.Len);
            pureMaster.MasterMana = pureMaster.MasterMaxMana;
            pure.Health = pure.MaxHealth * 0.40f;
            attacker.Health = attacker.MaxHealth * 0.20f;
            simB.ApplyDefense(attacker, attacker, level: 4, duration: 5f, angle: 360f, ParryKind.None);

            Assert.IsTrue(simB.Apply(pure, Order.Cast(slots[7], Vector2.Zero)));
            Assert.IsTrue(png.IsStanceActive);

            // DoT must NOT accumulate or proc.
            using (simB.BeginDamageSourceScope(DamageSourceKind.DamageOverTime))
                simB.ApplyDamage(attacker, pure, 60f);
            Assert.IsTrue(png.IsStanceActive);
            Assert.AreEqual(0f, png.AccumulatedDamage, 1e-3f, "DoT must not accumulate on PureNanayaCombo");

            // Small direct hits (< 75) accumulate toward 150 without triggering early; snapshot preserves AccumulatedDamage.
            simB.ApplyDamage(attacker, pure, 60f);
            Assert.IsTrue(png.IsStanceActive);
            Assert.AreEqual(60f, png.AccumulatedDamage, 1e-2f);
            simB.ApplyDamage(attacker, pure, 60f);
            Assert.IsTrue(png.IsStanceActive);
            Assert.AreEqual(120f, png.AccumulatedDamage, 1e-2f);

            var snapClone = CloneSnapshot(simB);
            Assert.AreEqual(120f, PureNanayaCombo.Of(snapClone.GetUnit(pure.Id)).AccumulatedDamage, 1e-2f,
                "Snapshot must preserve PureNanayaCombo AccumulatedDamage");

            // Next 35 damage crosses 150 accumulated threshold -> negates hit, clears AccumulatedDamage, launches cutscene!
            float pureHpBeforeProc = pure.Health;
            float attackerHpBeforeProc = attacker.Health;
            float expectedMissingHp = pure.MaxHealth - pure.Health;
            simB.ApplyDamage(attacker, pure, 35f);
            Assert.IsTrue(png.IsCutsceneStage, "Crossing 150 accumulated damage must trigger PureNanayaCombo");
            Assert.AreEqual(0f, png.AccumulatedDamage, 1e-3f);
            Assert.AreEqual(pureHpBeforeProc, pure.Health, 1e-3f, "Decisive triggering hit must be negated");
            Assert.IsFalse(attacker.AreMasterAbilitiesRevoked || attacker.AreSealsRevoked,
                "Non-lethal PureNanayaCombo must NOT lock victim's Command Seals or Master abilities");
            Assert.IsTrue(pure.AreMasterAbilitiesRevoked && pure.AreSealsRevoked,
                "Caster in PureNanayaCombo cutscene must not be able to cast Master abilities or Command Seals");

            // Finish 2.72 s cutscene -> deals (5 × AGI + 50% missing HP) pure damage, NO execute on 20% HP enemy, NO post-stun.
            StepSeconds(simB, png.TotalDuration + 0.15f);
            Assert.IsFalse(png.Active);
            Assert.IsTrue(attacker.IsAlive, "PureNanayaCombo must NOT instant-execute a 20% HP enemy");
            Assert.IsFalse(attacker.IsStunned, "PureNanayaCombo must NOT leave a post-stun");
            float expectedPure = pure.Agility * 5f + expectedMissingHp * 0.50f;
            Assert.AreEqual(expectedPure, attackerHpBeforeProc - attacker.Health, 2.0f,
                "PureNanayaCombo must deal 5 × AGI + 50% missing HP pure damage");

            // Lethal PureNanayaCombo (victim HP <= combo pure damage): MUST lock victim's Command Seals & Master abilities!
            png.CooldownRemaining = 0f;
            attacker.Health = System.MathF.Max(50f, expectedPure - 50f);
            Assert.IsTrue(png.WillKillVictim(simB, pure, attacker));
            Assert.IsTrue(simB.Apply(pure, Order.Cast(slots[7], Vector2.Zero)));
            simB.ApplyDamage(attacker, pure, png.CounterMinDamage + 20f);
            Assert.IsTrue(png.IsCutsceneStage);
            Assert.IsTrue(attacker.AreMasterAbilitiesRevoked && attacker.AreSealsRevoked,
                "Lethal PureNanayaCombo must lock victim's Command Seals and Master abilities");
            Assert.IsFalse(simB.Apply(attacker, Order.Cast(Loadouts.Slots(Loadouts.Rin)[4], attacker.Position).WithMaster()),
                "Victim's Master F must be blocked during lethal PureNanayaCombo");
            Assert.IsFalse(simB.Apply(attacker, Order.Cast(Loadouts.Slots(Loadouts.Rin)[0], attacker.Position).WithMaster()),
                "Victim's Command Seal Q must be blocked during lethal PureNanayaCombo");
            StepSeconds(simB, png.TotalDuration + 0.15f);
            Assert.IsFalse(attacker.IsAlive, "Lethal PureNanayaCombo must kill victim");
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

            // Exact jo_fbt YY_F2 (A04D) flight parameters (impact stun and post-sky-drop slam stun both disabled).
            Assert.AreEqual(3, sf.CombatLevel);
            Assert.AreEqual(900f, sf.MaxRange, 1e-3f);
            Assert.AreEqual(0.28f, sf.DiveDuration, 1e-3f);
            Assert.AreEqual(420f, sf.PeakHeight, 1e-3f);
            Assert.AreEqual(0.24f, sf.LandingFreezeDuration, 1e-3f);
            Assert.AreEqual(0f, sf.ImpactStunDuration, 1e-3f);
            Assert.AreEqual(0f, sf.SlamStunDuration, 1e-3f);

            // Cannot cast SatsujinkiF before evolution; in Satsujinki, slot F exposes SatsujinkiF in Tohno stance and Mystic Eyes in Nanaya stance.
            Assert.IsInstanceOf<TohnoShikiCombo>(sim.ActiveForm(shiki, slots[4]));
            Assert.IsFalse(sf.CanUseInCurrentState(sim, shiki));
            d.CompleteEvolution(sim, shiki, TohnoEvolution.Satsujinki);
            Assert.AreEqual(TohnoEvolution.Satsujinki, d.Evolution);
            Assert.IsInstanceOf<SatsujinkiF>(sim.ActiveForm(shiki, slots[4]), "Satsujinki Tohno stance must expose Death Fissure on F");
            Assert.IsTrue(sf.CanUseInCurrentState(sim, shiki), "Satsujinki Tohno stance must be able to cast Death Fissure");
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsInstanceOf<TohnoShikiCombo>(sim.ActiveForm(shiki, slots[4]), "Satsujinki Nanaya stance must expose Mystic Eyes on F");
            Assert.IsFalse(sf.CanUseInCurrentState(sim, shiki), "Satsujinki Nanaya stance must not cast Death Fissure");
            d.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));

            ((ISandboxPresetAbility)d).ApplySandboxPreset(sim, shiki, 6);
            Assert.AreEqual(TohnoEvolution.TrueTohno, d.Evolution);
            Assert.IsInstanceOf<SatsujinkiF>(sim.ActiveForm(shiki, slots[3]), "True Tohno must expose Death Fissure on D");
            Assert.IsInstanceOf<TohnoShikiCombo>(sim.ActiveForm(shiki, slots[4]), "True Tohno must keep Mystic Eyes on F");

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], new Vector2(300f, 0f))));
            Assert.AreEqual(SatsujinkiFPhase.Windup, sf.Phase);
            Assert.IsTrue(sf.IsDirectOnlyActive(shiki), "jo_fbt YY_F2 'A009' grants AoE immunity from Windup start");

            // Step through Windup (0.42 s) into Ascent (elevated height).
            StepSeconds(sim, 0.60f);
            Assert.AreEqual(SatsujinkiFPhase.Ascent, sf.Phase);
            Assert.IsTrue(sf.IsDirectOnlyActive(shiki));
            Assert.Greater(sim.UnitHeight(shiki), 50f, "SatsujinkiF must rise into the air during Ascent");

            // Step through Dive (0.28 s) + Landing -> Impact arms delayed fissure without stunning enemies.
            StepSeconds(sim, 0.65f);
            Assert.IsTrue(sf.FissurePending, "Impact must arm 1.00 s delayed fissure");
            Assert.IsFalse(enemy.IsStunned, "SatsujinkiF landing must not stun enemies");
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

            // Step to end of 2.0 s banish -> enemy reappears high in the sky falling.
            StepSeconds(sim, 2.05f);
            Assert.IsFalse(enemy.IsHiddenFromMap, "Enemy must reappear for sky drop");
            Assert.Greater(sim.UnitHeight(enemy), 100f, "Reappeared enemy must drop from sky height");

            // Step past 0.50 s sky drop -> slam damage without post-landing stun!
            float hpBeforeSlam = enemy.Health;
            StepSeconds(sim, 0.65f);
            Assert.IsNull(TohnoVoidBanishModifier.Of(enemy));
            Assert.Less(enemy.Health, hpBeforeSlam, "Sky slam must deal heavy magical damage");
            Assert.IsFalse(enemy.IsStunned, "SatsujinkiF sky slam must not stun");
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

            ((ISandboxPresetAbility)d).ApplySandboxPreset(sim, shiki, 6);
            Assert.AreEqual(TohnoEvolution.TrueTohno, d.Evolution);

            // 1) LVL 3 SatsujinkiF fissure (on D in TrueTohno) must NOT banish an enemy inside an equal-LVL (LVL 3) or higher-LVL (LVL 4) dash.
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], new Vector2(300f, 0f))));
            StepSeconds(sim, 1.25f); // Land & arm 1.00 s delayed fissure
            Assert.IsTrue(sf.FissurePending);
            sim.Dispel(enemy, strong: true, buffs: false, debuffs: true);
            StepSeconds(sim, 0.85f); // Right before 1.00 s fissure erupts
            sim.StartDash(enemy, null, new Vector2(450f, 0f), 100f, new DashParams { Duration = 0.50f, Level = 3 });
            StepSeconds(sim, 0.25f); // Fissure erupts while enemy is in equal-LVL (LVL 3) dash
            Assert.IsFalse(sf.FissurePending);
            Assert.IsNull(TohnoVoidBanishModifier.Of(enemy), "SatsujinkiF LVL 3 fissure must not banish enemy in equal-LVL (LVL 3) dash");

            // 2) AoE stun during Windup does NOT interrupt (direct-only 'A009'), whereas direct stun during Ascent cleanly aborts & settles height to 0.
            sf.CooldownRemaining = 0f;
            shiki.Position = Vector2.Zero;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], new Vector2(700f, 0f))));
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
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], new Vector2(300f, 0f))));
            StepSeconds(sim, 1.25f);
            Assert.IsTrue(sf.FissurePending);
            sim.ForceKill(shiki);
            StepSeconds(sim, 1.15f);
            Assert.IsFalse(sf.FissurePending);
            Assert.IsNotNull(TohnoVoidBanishModifier.Of(enemy), "Pending fissure must still erupt & banish after caster dies");
        }

        [Test]
        public void SatsujinkiF_PassesThroughWalls_SettlesOnMidAirAbort_AndStopsInMansionEvent()
        {
            var nav = CreateThreeBuildingArena();
            var sim = new Simulation(nav: nav);
            var shiki = SpawnTohno(sim, 0, new Vector2(64f, 0f));
            var enemy = sim.Spawn(1, new Vector2(740f, 0f), 4000f, 340f, Loadouts.Vespa);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var d = TohnoShikiD.Of(shiki);
            var sf = SatsujinkiF.Of(shiki);

            // East building spans x = [256..512], y = [-128..128].
            Assert.IsFalse(nav.IsWalkablePoint(384f, 0f), "Sanity check: wall cell must block ground walking");
            Assert.IsTrue(nav.IsWalkablePoint(700f, 0f), "Sanity check: landing spot beyond wall must be walkable");

            // 1) True Tohno D passes cleanly through the wall and lands on the far side, arming the fissure without stunning.
            ((ISandboxPresetAbility)d).ApplySandboxPreset(sim, shiki, 6);
            Assert.AreEqual(TohnoEvolution.TrueTohno, d.Evolution);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], new Vector2(700f, 0f))));
            StepSeconds(sim, 1.50f);
            Assert.AreEqual(SatsujinkiFPhase.None, sf.Phase, "True Tohno D must finish full flight + landing freeze");
            Assert.Greater(shiki.Position.X, 650f, "True Tohno D flight must cross the building to reach the target point");
            Assert.IsTrue(nav.IsWalkablePoint(shiki.Position.X, shiki.Position.Y), "Landing position must be walkable");
            Assert.IsTrue(sf.FissurePending, "Landing past the wall must arm the delayed fissure on the far side");
            Assert.IsFalse(enemy.IsStunned, "Landing past the wall must not stun the enemy on the far side");

            // 2) Satsujinki F (Tohno stance) also passes through the wall, and direct stun while directly above the wall settles onto walkable ground.
            d.CompleteEvolution(sim, shiki, TohnoEvolution.Satsujinki, playAwakening: false);
            sf.CooldownRemaining = 0f;
            shiki.Position = new Vector2(64f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], new Vector2(700f, 0f))));
            Assert.AreEqual(SatsujinkiFPhase.Windup, sf.Phase);
            StepSeconds(sim, 0.85f); // Mid-ascent right over x in [256..512]
            Assert.AreEqual(SatsujinkiFPhase.Ascent, sf.Phase);
            Assert.Greater(shiki.Position.X, 256f, "Satsujinki F must enter airspace above the wall during Ascent");
            Assert.Less(shiki.Position.X, 512f, "Satsujinki F must be directly over the wall before stun");
            Assert.IsFalse(nav.IsWalkablePoint(shiki.Position.X, shiki.Position.Y), "Mid-ascent sample must be over blocked wall cells");
            sim.ApplyModifier<StunModifier>(shiki, enemy, 0.40f, isDirect: true);
            sim.Step();
            Assert.AreEqual(SatsujinkiFPhase.None, sf.Phase);
            Assert.AreEqual(0f, sim.UnitHeight(shiki), 1e-3f);
            Assert.IsTrue(nav.IsWalkablePoint(shiki.Position.X, shiki.Position.Y), "Mid-air abort over a wall must settle onto walkable ground");

            // 2b) Dying mid-Ascent directly above a wall must also settle onto walkable ground.
            sim.Dispel(shiki, strong: true, buffs: false, debuffs: true);
            sf.CooldownRemaining = 0f;
            shiki.Position = new Vector2(64f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], new Vector2(700f, 0f))));
            StepSeconds(sim, 0.85f);
            Assert.AreEqual(SatsujinkiFPhase.Ascent, sf.Phase);
            Assert.IsFalse(nav.IsWalkablePoint(shiki.Position.X, shiki.Position.Y));
            sim.ForceKill(shiki);
            Assert.AreEqual(SatsujinkiFPhase.None, sf.Phase);
            Assert.IsTrue(nav.IsWalkablePoint(shiki.Position.X, shiki.Position.Y), "Mid-air death over a wall must settle corpse onto walkable ground");
            shiki.Health = shiki.MaxHealth;

            // 3) During Round 10 Tohno Mansion Event, AreDashesBlockedByBuildings keeps SatsujinkiF blocked by walls.
            sim.Dispel(shiki, strong: true, buffs: false, debuffs: true);
            sim.Rounds.TohnoMansionEvent.Active = true;
            sf.CooldownRemaining = 0f;
            shiki.Position = new Vector2(64f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], new Vector2(700f, 0f))));
            StepSeconds(sim, 1.50f);
            Assert.Less(shiki.Position.X, 256f, "Mansion Event must keep SatsujinkiF blocked by mansion walls");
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

            // Direct QTE start launches PureNanaya QTE vs EnemyNanaya (12 two-way timing acts with repeated keys, no static Space Clash).
            d.TohnoStacks = System.Math.Max(0, d.MaxStacks - d.EvolutionStackDiff);
            d.NanayaBaseStacks = d.MaxStacks;
            Assert.IsTrue(d.StartQteTrial(sim, shiki, TohnoEvolution.PureNanaya, TohnoShikiD.ResolveQteOpponent(TohnoEvolution.PureNanaya), forceFromSandbox: true));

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
            d.TohnoStacks = System.Math.Max(0, d.MaxStacks - d.EvolutionStackDiff);
            d.NanayaBaseStacks = d.MaxStacks;
            Assert.IsTrue(d.StartQteTrial(sim, shiki, TohnoEvolution.PureNanaya, TohnoShikiD.ResolveQteOpponent(TohnoEvolution.PureNanaya), forceFromSandbox: true));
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

            // 2) TrueTohno route -> fights EnemyTohno (12-act Nanaya vs Tohno + interactive G4 climax, no Clash!).
            d.TohnoStacks = d.MaxStacks;
            d.NanayaBaseStacks = System.Math.Max(0, d.MaxStacks - d.EvolutionStackDiff);
            Assert.IsTrue(d.StartQteTrial(sim, shiki, TohnoEvolution.TrueTohno, TohnoShikiD.ResolveQteOpponent(TohnoEvolution.TrueTohno), forceFromSandbox: true));
            Assert.IsTrue(d.QteTrial.Active);
            Assert.AreEqual(TohnoEvolution.TrueTohno, d.QteTrial.TargetEvolution);
            Assert.AreEqual(TohnoQteOpponent.EnemyTohno, d.QteTrial.Opponent);
            Assert.IsFalse(TohnoQteTrial.UsesClashPhase(TohnoQteOpponent.EnemyTohno));
            Assert.AreEqual(12, d.QteTrial.CurrentTotalBeats);
            Assert.AreEqual(5, d.QteTrial.CurrentMaxMisses);
            Assert.AreEqual(12, CompleteQteTrialWithVictory(sim, shiki), "EnemyTohno route must resolve all 12 timing acts");
            Assert.AreEqual(TohnoEvolution.TrueTohno, d.Evolution);

            // 3) Satsujinki route -> fights EnemyBoth (Nanaya & Tohno 2v1)!
            d.Evolution = TohnoEvolution.None;
            d.TohnoStacks = d.MaxStacks;
            d.NanayaBaseStacks = d.MaxStacks;
            Assert.IsTrue(d.StartQteTrial(sim, shiki, TohnoEvolution.Satsujinki, TohnoShikiD.ResolveQteOpponent(TohnoEvolution.Satsujinki), forceFromSandbox: true));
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

            // Non-forced QTE cannot start while stunned; sandbox QTE aborts cleanly on round reset with zero leaks.
            sim.ApplyModifier<StunModifier>(shiki, enemy, 0.50f, isDirect: true);
            Assert.IsFalse(d.StartQteTrial(sim, shiki, TohnoEvolution.TrueTohno, TohnoQteOpponent.EnemyTohno, forceFromSandbox: false),
                "Non-forced QTE must not trigger while Tohno is stunned by an enemy");
            Assert.IsTrue(shiki.IsStunned);

            // Once stun expires cleanly, QTE can start and round reset mid-QTE clears hidden/protected state cleanly.
            StepSeconds(sim, 0.55f);
            Assert.IsTrue(d.StartQteTrial(sim, shiki, TohnoEvolution.TrueTohno, TohnoQteOpponent.EnemyTohno, forceFromSandbox: false));
            Assert.IsTrue(d.QteTrial.Active);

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
            var d = TohnoShikiD.Of(shiki);
            d.NanayaBaseStacks = System.Math.Max(0, d.MaxStacks - d.NanayaFloor(shiki));
            d.CompleteEvolution(sim, shiki, TohnoEvolution.PureNanaya, playAwakening: false);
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
            // Base Nanaya stance keeps Mystic Eyes on F and cannot cast NanayaF before PureNanaya.
            Assert.IsInstanceOf<TohnoShikiCombo>(sim.ActiveForm(shiki, slots[4]), "Base Nanaya stance must keep Mystic Eyes on F");
            Assert.IsFalse(NanayaF.Of(shiki).CanUseInCurrentState(sim, shiki), "Base Nanaya stance must not cast NanayaF");
            Assert.IsFalse(NanayaF.Of(shiki).ShouldHighlightBuildings(sim, shiki), "Base Nanaya stance must not highlight buildings");

            // Evolve to PureNanaya: F slot reveals NanayaF.
            EvolveToPureNanaya(sim, shiki);
            Assert.IsTrue(sim.IsSlotVisible(shiki, slots[4]), "NanayaF must be visible in PureNanaya form");
            var nf = sim.ActiveForm(shiki, slots[4]) as NanayaF;
            Assert.IsNotNull(nf);
            Assert.AreEqual(DamageKind.Pure, nf.DamageKind, "NanayaF must deal Pure damage");
            Assert.IsTrue(nf.ShouldHighlightBuildings(sim, shiki));

            // Clicking open ground fails CanTarget cleanly without cooldown.
            Assert.IsFalse(sim.Apply(shiki, Order.Cast(slots[4], new Vector2(0f, -600f))));
            Assert.AreEqual(NanayaFPhase.None, nf.Phase);
            Assert.AreEqual(0f, nf.CooldownRemaining, 1e-4f);

            // Cast F onto West building with 360 u roof height -> climbs and enters Planning.
            Assert.IsTrue(sim.Apply(shiki, Order.CastLine(slots[4], bWest.Center, 360f)));
            Assert.AreEqual(NanayaFPhase.Climbing, nf.Phase);
            Assert.IsFalse(shiki.IsDirectOnly, "Nanaya F must not grant AoE evasion (IsDirectOnly).");

            StepSeconds(sim, 0.50f);
            Assert.AreEqual(NanayaFPhase.Planning, nf.Phase);
            Assert.IsFalse(shiki.IsDirectOnly, "Nanaya F perch must not grant AoE evasion (IsDirectOnly).");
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
            float maxFinalStun = 0f;
            int steps = TestTime.Ticks(2.40f);
            for (int i = 0; i < steps; i++)
            {
                sim.Step();
                wallKickCues += CountCueThisTick(sim, shiki.Id, nfIdx, NanayaF.CueWallKick);
                int finalThisTick = CountCueThisTick(sim, shiki.Id, nfIdx, NanayaF.CueFinalStrike);
                hitCues += CountCueThisTick(sim, shiki.Id, nfIdx, NanayaF.CueSegmentHit) + finalThisTick;
                landCues += CountCueThisTick(sim, shiki.Id, nfIdx, NanayaF.CueLandFinish) + finalThisTick;
                if (finalThisTick > 0)
                    maxFinalStun = enemy.FindModifier<StunModifier>()?.Remaining ?? 0f;
            }
            Assert.AreEqual(NanayaFPhase.None, nf.Phase, "Chain must complete cleanly onto ground");
            Assert.AreEqual(0f, sim.UnitHeight(shiki), 1e-3f);
            Assert.IsTrue(nav.IsWalkablePoint(shiki.Position.X, shiki.Position.Y), "Landing spot must be walkable");
            Assert.Less(enemy.Health, hpBefore, "Enemy standing in the street between buildings must take damage");
            Assert.AreEqual(nf.FinalStunDuration, maxFinalStun, 0.06f, "F-W final dive must stun target for FinalStunDuration");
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

            // Climb West building -> not invisible mid-climb, invisible once perched in Planning.
            Assert.IsTrue(sim.Apply(shiki, Order.CastLine(slots[4], bWest.Center, 340f)));
            Assert.IsFalse(shiki.IsInvisible, "Climbing must not grant perch invisibility before latching");
            StepSeconds(sim, 0.50f);
            Assert.AreEqual(NanayaFPhase.Planning, nf.Phase);
            Assert.AreEqual(bWest.Id, nf.PerchBuildingId);
            Assert.IsTrue(shiki.IsInvisible, "Perched Nanaya in Planning must be invisible");

            // Indefinite perch: staying perched well past legacy 4 s timer keeps Planning & invisibility intact.
            StepSeconds(sim, 6.0f);
            Assert.AreEqual(NanayaFPhase.Planning, nf.Phase, "Perched Nanaya must stay perched indefinitely");
            Assert.IsTrue(shiki.IsInvisible);
            Assert.IsTrue(sim.Apply(shiki, Order.CastLine(slots[4], bEast.Center, 420f)));
            Assert.AreEqual(NanayaFPhase.Vaulting, nf.Phase);
            Assert.IsFalse(shiki.IsInvisible, "Vaulting between buildings must drop perch invisibility");
            Assert.AreEqual(1, nf.VaultsUsed);
            Assert.AreEqual(1, CountCueThisTick(sim, shiki.Id, nfIdx, NanayaF.CueVault));

            // Mid-vault snapshot round-trip preserves Vaulting state & VaultsUsed.
            StepSeconds(sim, 0.22f);
            Assert.Greater(sim.UnitHeight(shiki), 420f, "Mid-vault arc must clear both rooftops");
            var clone = CloneSnapshot(sim);
            var cloneNf = NanayaF.Of(clone.GetUnit(shiki.Id));
            Assert.AreEqual(NanayaFPhase.Vaulting, cloneNf.Phase);
            Assert.AreEqual(1, cloneNf.VaultsUsed);

            // Complete vault -> lands on East roof back in invisible Planning!
            StepSeconds(sim, 0.30f);
            Assert.AreEqual(NanayaFPhase.Planning, nf.Phase);
            Assert.AreEqual(bEast.Id, nf.PerchBuildingId);
            Assert.IsTrue(shiki.IsInvisible, "Landing on a new building must restore perch invisibility");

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
            // Indefinite perch: waiting several seconds does not auto-drop or auto-launch before Q/W.
            StepSeconds(sim, 5.0f);
            Assert.AreEqual(NanayaFPhase.Planning, nf.Phase);
            var eastKickPos = new Vector2(bEast.Min.X - 42f, 0f);
            var eastNormal = new Vector2(-1f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.CastVector(slots[0], eastKickPos, BuildingSurfacePacking.Pack(250f, true, eastNormal))));
            Assert.AreEqual(NanayaFPhase.Planning, nf.Phase);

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
            d.NanayaBaseStacks = 20;

            Assert.IsTrue(d.StartQteTrial(sim, shiki, TohnoEvolution.None, TohnoQteOpponent.TohnoLastArcMovie, forceFromSandbox: true));

            Assert.IsTrue(d.QteTrial.Active, "Must start the pure non-QTE Tohno Last Arc movie");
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
            StepSeconds(sim, TohnoQteTrial.PureMovieDuration + TohnoQteTrial.PureMovieOutroDuration - 4.4f);
            Assert.IsFalse(d.QteTrial.Active, "Pure movie must complete automatically after PureMovieDuration + Outro");
            Assert.AreEqual(TohnoEvolution.None, d.Evolution, "Pure movie must not alter hero evolution");
            Assert.AreEqual(42, d.TohnoStacks, "Pure movie must not alter Tohno stacks");
            Assert.LessOrEqual(Vector2.Distance(shiki.Position, startPos), 1f, "Must restore Tohno to pre-movie position");

            // Standalone Movie 2 (Tohno whirlwind intercept -> True Tohno G) must also run cleanly & round-trip snapshot.
            Assert.IsTrue(d.StartQteTrial(sim, shiki, TohnoEvolution.None, TohnoQteOpponent.TohnoInterceptMovie, forceFromSandbox: true));
            Assert.IsTrue(d.QteTrial.Active);
            Assert.AreEqual(TohnoQteOpponent.TohnoInterceptMovie, d.QteTrial.Opponent);
            Assert.AreEqual(0, d.QteTrial.CurrentTotalBeats);
            StepSeconds(sim, 4.0f);
            var clone2 = CloneSnapshot(sim);
            Assert.AreEqual(TohnoQteOpponent.TohnoInterceptMovie, TohnoShikiD.Of(clone2.GetUnit(shiki.Id)).QteTrial.Opponent);
            StepSeconds(sim, TohnoQteTrial.InterceptMovieDuration + TohnoQteTrial.PureMovieOutroDuration - 3.4f);
            Assert.IsFalse(d.QteTrial.Active, "Intercept movie must complete automatically after InterceptMovieDuration + Outro");
            Assert.AreEqual(TohnoEvolution.None, d.Evolution);

            // Movies are hidden from the F10 sandbox presets list (only the 7 core presets remain).
            var presetBuf = new SandboxPresetInfo[16];
            var sandbox = (ISandboxPresetAbility)d;
            Assert.AreEqual(7, sandbox.GetSandboxPresets(shiki, presetBuf));
        }

        [Test]
        public void NanayaKnives_PierceBuildings_AndNanayaF_PerchIsIndefiniteStealth()
        {
            var nav = CreateThreeBuildingArena();
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            // bWest spans X in [-640, -384], Y in [-128, +128].
            var bWest = nav.GetBuilding(0);

            // 1) Nanaya R knife thrown from ground pierces bWest and teleports Nanaya in front of enemy behind the building.
            var simR = new Simulation { Nav = nav };
            var shikiR = SpawnTohno(simR, 0, new Vector2(-740f, 0f));
            var enemyR = simR.Spawn(1, new Vector2(-260f, 0f), 4000f, 340f);
            Assert.IsTrue(simR.Apply(shikiR, Order.Cast(slots[3], Vector2.Zero)));
            var nr = NanayaR.Of(shikiR);
            Assert.IsTrue(simR.Apply(shikiR, Order.Cast(slots[5], enemyR.Position)));
            StepSeconds(simR, 0.70f);
            Assert.AreEqual(NanayaRPhase.Hold, nr.Phase, "NanayaR knife must pierce the building and trigger Hold");
            Assert.Greater(shikiR.Position.X, bWest.Max.X, "NanayaR must teleport to the enemy side of the building");
            Assert.IsTrue(nav.IsWalkablePoint(shikiR.Position.X, shikiR.Position.Y));
            Assert.Less(enemyR.Health, enemyR.MaxHealth);

            // 2) Base Nanaya W: knife pierces bWest and teleports behind enemy, but PassDash + Backflip stop on walls.
            var simW = new Simulation { Nav = nav };
            var shikiW = SpawnTohno(simW, 0, new Vector2(-740f, 0f));
            var enemyW = simW.Spawn(1, new Vector2(-260f, 0f), 4000f, 340f);
            Assert.IsTrue(simW.Apply(shikiW, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(simW.Apply(shikiW, Order.Cast(slots[1], enemyW.Position)));
            StepSeconds(simW, 1.20f);
            Assert.Less(enemyW.Health, enemyW.MaxHealth, "Base NanayaW knife must pierce the building and execute PassDash");
            Assert.Greater(shikiW.Position.X, bWest.Max.X, "Base NanayaW PassDash must stop at bWest rather than pass through");
            Assert.IsTrue(nav.IsWalkablePoint(shikiW.Position.X, shikiW.Position.Y));

            var simWBack = new Simulation { Nav = nav };
            var shikiWBack = SpawnTohno(simWBack, 0, new Vector2(bWest.Max.X + 48f, 0f));
            Assert.IsTrue(simWBack.Apply(shikiWBack, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(simWBack.Apply(shikiWBack, Order.Cast(slots[1], new Vector2(bWest.Max.X + 500f, 0f))));
            StepSeconds(simWBack, 0.70f);
            Assert.Greater(shikiWBack.Position.X, bWest.Max.X, "Base NanayaW Backflip must stop at bWest");
            Assert.IsTrue(nav.IsWalkablePoint(shikiWBack.Position.X, shikiWBack.Position.Y));

            // 2b) Pure Nanaya and Satsujinki W: both PassDash and Backflip pass through bWest and settle onto walkable ground.
            foreach (var evo in new[] { TohnoEvolution.PureNanaya, TohnoEvolution.Satsujinki })
            {
                var simWEvo = new Simulation { Nav = nav };
                var shikiWEvo = SpawnTohno(simWEvo, 0, new Vector2(-740f, 0f));
                var enemyWEvo = simWEvo.Spawn(1, new Vector2(-260f, 0f), 4000f, 340f);
                if (evo == TohnoEvolution.PureNanaya)
                {
                    EvolveToPureNanaya(simWEvo, shikiWEvo);
                }
                else
                {
                    TohnoShikiD.Of(shikiWEvo).CompleteEvolution(simWEvo, shikiWEvo, TohnoEvolution.Satsujinki);
                    Assert.IsTrue(simWEvo.Apply(shikiWEvo, Order.Cast(slots[3], Vector2.Zero)));
                }
                Assert.IsTrue(simWEvo.Apply(shikiWEvo, Order.Cast(slots[1], enemyWEvo.Position)));
                bool teleportedEastOfBuilding = false;
                for (int i = 0; i < TestTime.Ticks(1.20f); i++)
                {
                    simWEvo.Step();
                    if (shikiWEvo.Position.X > bWest.Max.X) teleportedEastOfBuilding = true;
                }
                Assert.Less(enemyWEvo.Health, enemyWEvo.MaxHealth, $"{evo} NanayaW knife must pierce the building and execute PassDash");
                Assert.IsTrue(teleportedEastOfBuilding, $"{evo} NanayaW must teleport across the building behind enemy");
                Assert.Less(shikiWEvo.Position.X, bWest.Min.X, $"{evo} NanayaW PassDash must pass through bWest to the far side");
                Assert.IsTrue(nav.IsWalkablePoint(shikiWEvo.Position.X, shikiWEvo.Position.Y));

                var simWBackEvo = new Simulation { Nav = nav };
                var shikiWBackEvo = SpawnTohno(simWBackEvo, 0, new Vector2(bWest.Max.X + 48f, 0f));
                if (evo == TohnoEvolution.PureNanaya)
                {
                    EvolveToPureNanaya(simWBackEvo, shikiWBackEvo);
                }
                else
                {
                    TohnoShikiD.Of(shikiWBackEvo).CompleteEvolution(simWBackEvo, shikiWBackEvo, TohnoEvolution.Satsujinki);
                    Assert.IsTrue(simWBackEvo.Apply(shikiWBackEvo, Order.Cast(slots[3], Vector2.Zero)));
                }
                Assert.IsTrue(simWBackEvo.Apply(shikiWBackEvo, Order.Cast(slots[1], new Vector2(bWest.Max.X + 500f, 0f))));
                StepSeconds(simWBackEvo, 0.70f);
                Assert.Less(shikiWBackEvo.Position.X, bWest.Min.X, $"{evo} NanayaW Backflip must pass through bWest");
                Assert.IsTrue(nav.IsWalkablePoint(shikiWBackEvo.Position.X, shikiWBackEvo.Position.Y));
            }

            // 3) Nanaya F perch lasts indefinitely in stealth (hidden without True Sight, revealed by Sentry Ward, clean snapshot past 30s).
            var simF = new Simulation { Nav = nav };
            var shikiF = SpawnTohno(simF, 0, new Vector2(-200f, 0f));
            var enemyF = simF.Spawn(1, new Vector2(-120f, 0f), 4000f, 340f);
            EvolveToPureNanaya(simF, shikiF);
            var nf = NanayaF.Of(shikiF);

            Assert.IsTrue(simF.Apply(shikiF, Order.CastLine(slots[4], bWest.Center, 320f)));
            StepSeconds(simF, 0.50f);
            Assert.AreEqual(NanayaFPhase.Planning, nf.Phase);
            Assert.IsTrue(shikiF.IsInvisible, "NanayaF Planning must grant invisibility");
            Assert.IsFalse(simF.IsVisibleTo(shikiF, enemyF), "Enemy without True Sight must not see perched Nanaya");

            // Wait 35 seconds: must remain perched, invisible, and survive snapshot round-trip cleanly.
            StepSeconds(simF, 35.0f);
            Assert.AreEqual(NanayaFPhase.Planning, nf.Phase, "NanayaF perch must remain active indefinitely");
            Assert.IsTrue(shikiF.IsInvisible);
            var cloneF = CloneSnapshot(simF);
            Assert.AreEqual(NanayaFPhase.Planning, NanayaF.Of(cloneF.GetUnit(shikiF.Id)).Phase);
            Assert.IsTrue(cloneF.GetUnit(shikiF.Id).IsInvisible);

            // Launching W drops perch invisibility.
            Assert.IsTrue(simF.Apply(shikiF, Order.Cast(slots[1], enemyF.Position)));
            Assert.AreEqual(NanayaFPhase.Dashing, nf.Phase);
            Assert.IsFalse(shikiF.IsInvisible, "Launching NanayaF dash must end perch invisibility");
        }

        [Test]
        public void PureNanayaAwakening_VisualOnly13_5s_ProtectionSnapshotDeferAndZeroBuffs()
        {
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);

            // 1) Auto-evolution at +30 Nanaya lead starts 810-tick (13.50 s) visual-only awakening:
            //    invulnerable, anchored, action-locked, excluded from capture zones, visible on map, zero heal/buffs.
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(180f, 0f), 3000f, 340f, Loadouts.Vespa);
            var d = TohnoShikiD.Of(shiki);

            shiki.Health = shiki.MaxHealth * 0.50f;
            float hpBefore = shiki.Health;
            d.NanayaBaseStacks = d.EvolutionStackDiff;
            sim.Step();

            Assert.AreEqual(TohnoEvolution.PureNanaya, d.Evolution);
            Assert.IsTrue(d.IsPureNanayaAwakening);
            Assert.IsTrue(d.IsPureNanayaAwakeningSeated);
            Assert.IsFalse(shiki.IsHiddenFromMap, "Sitting Nanaya must remain visible on Fuyuki map");
            Assert.IsTrue(shiki.IsComboProtected);
            Assert.IsTrue(shiki.IsComboAnchored);
            Assert.IsTrue(((ICaptureZoneExcludedAbility)d).IsExcludedFromCaptureZone(shiki));
            Assert.IsFalse(sim.Apply(shiki, Order.Move(new Vector2(300f, 0f))), "Move orders must be blocked during awakening");
            Assert.IsFalse(sim.Apply(shiki, Order.Cast(slots[0], enemy.Position)), "Casts must be blocked during awakening");
            Assert.AreEqual(hpBefore, shiki.Health, 1e-3f, "Visual-only awakening must NOT heal HP");
            Assert.AreEqual(0, shiki.Modifiers.Count, "Visual-only awakening must NOT grant any buff modifiers");

            // Enemy damage & stun must not pierce awakening protection.
            sim.ApplyDamage(enemy, shiki, 600f);
            sim.ApplyModifier<StunModifier>(shiki, enemy, 2.0f, isDirect: true);
            Assert.AreEqual(hpBefore, shiki.Health, 1e-3f);
            Assert.IsFalse(shiki.IsStunned);

            // Snapshot round-trip mid-awakening preserves exact PureNanayaAwakeningTicks.
            StepSeconds(sim, 2.50f);
            Assert.IsTrue(d.IsPureNanayaAwakeningSeated);
            var clone = CloneSnapshot(sim);
            var cloneD = TohnoShikiD.Of(clone.GetUnit(shiki.Id));
            Assert.AreEqual(d.PureNanayaAwakeningTicks, cloneD.PureNanayaAwakeningTicks);
            Assert.AreEqual(TohnoEvolution.PureNanaya, cloneD.Evolution);

            // Past 11.50 s (tick 690): standing reveal phase, still protected until 13.50 s (tick 810).
            StepSeconds(sim, 9.20f); // total ~11.70 s
            Assert.IsTrue(d.IsPureNanayaAwakening);
            Assert.IsFalse(d.IsPureNanayaAwakeningSeated, "Past 11.50 s hero must be in standing phase");
            Assert.IsTrue(shiki.IsComboProtected);

            // Finish 13.50 s: control restored, still zero buffs and unchanged HP.
            StepSeconds(sim, 2.00f); // total ~13.70 s
            Assert.IsFalse(d.IsPureNanayaAwakening);
            Assert.IsFalse(shiki.IsComboProtected);
            Assert.IsFalse(shiki.IsComboAnchored);
            Assert.AreEqual(hpBefore, shiki.Health, 1e-3f, "Awakening completion must NOT heal HP");
            Assert.AreEqual(0, shiki.Modifiers.Count, "Awakening completion must NOT grant any post-awakening buff");
            Assert.IsTrue(sim.Apply(shiki, Order.Move(new Vector2(300f, 0f))), "Hero must regain control at 13.50 s");

            // 2) Interrupt safety: reaching +30 stacks while stunned or mid-cast defers awakening until free.
            var sim2 = new Simulation();
            var shiki2 = SpawnTohno(sim2, 0, Vector2.Zero);
            var enemy2 = sim2.Spawn(1, new Vector2(180f, 0f), 3000f, 340f, Loadouts.Vespa);
            var d2 = TohnoShikiD.Of(shiki2);
            sim2.ApplyModifier<StunModifier>(shiki2, enemy2, 0.50f, isDirect: true);
            Assert.IsTrue(shiki2.IsStunned);
            d2.NanayaBaseStacks = d2.EvolutionStackDiff;
            sim2.Step();
            Assert.AreEqual(TohnoEvolution.None, d2.Evolution, "Auto-evolution must defer while stunned so it never breaks enemy CC");
            Assert.IsFalse(d2.IsPureNanayaAwakening);

            StepSeconds(sim2, 0.60f);
            Assert.AreEqual(TohnoEvolution.PureNanaya, d2.Evolution, "Deferred awakening must start once stun expires");
            Assert.IsTrue(d2.IsPureNanayaAwakening);

            // 3) F10 Sandbox preset 5 (Pure Nanaya) starts the visual awakening; OnRoundReset cancels in-progress awakening cleanly.
            var sim3 = new Simulation();
            var shiki3 = SpawnTohno(sim3, 0, Vector2.Zero);
            var d3 = TohnoShikiD.Of(shiki3);
            ((ISandboxPresetAbility)d3).ApplySandboxPreset(sim3, shiki3, 5);
            Assert.AreEqual(TohnoEvolution.PureNanaya, d3.Evolution);
            Assert.IsTrue(d3.IsPureNanayaAwakening, "Sandbox Pure Nanaya preset must play the QY_G awakening visual");
            d3.OnRoundReset(sim3, shiki3);
            Assert.IsFalse(d3.IsPureNanayaAwakening, "Round reset must cancel an in-progress awakening");
            Assert.AreEqual(TohnoEvolution.PureNanaya, d3.Evolution, "Round reset must preserve PureNanaya evolution");
        }

        [Test]
        public void SatsujinkiAwakening_VisualOnly13_5s_AcceleratingProcsProtectionSnapshotAndSandbox()
        {
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);

            // 1) Pure-math schedule invariants: strictly accelerating procs, virtual Nanaya stacks 50 -> 99,
            //    clean normal-world gaps between every pair of procs, and permanent Satsujinki lock at 12.00 s.
            var procs = SatsujinkiAwakeningSchedule.Procs;
            Assert.GreaterOrEqual(procs.Length, 10, "Satsujinki awakening must fire many accelerating procs.");
            Assert.AreEqual(50, procs[0].VirtualNanayaStacks);
            Assert.AreEqual(99, procs[procs.Length - 1].VirtualNanayaStacks);
            float prevGapStartInterval = float.MaxValue;
            for (int i = 0; i < procs.Length; i++)
            {
                float mid = procs[i].StartSec + procs[i].DurationSec * 0.5f;
                var inSample = SatsujinkiAwakeningSchedule.Sample(mid);
                Assert.IsTrue(inSample.Active && inSample.InProc && !inSample.IsFinalSnap);
                Assert.AreEqual(i, inSample.ProcIndex);
                Assert.AreEqual(procs[i].VirtualNanayaStacks, inSample.VirtualNanayaStacks);
                Assert.Greater(inSample.HeartbeatIntensity01, 0.4f);
                Assert.Greater(inSample.EyesIntensity01, 0.7f);
                Assert.Greater(inSample.SchizoDereal01, 0.3f);

                if (i > 0)
                {
                    Assert.Greater(procs[i].VirtualNanayaStacks, procs[i - 1].VirtualNanayaStacks, "Virtual Nanaya stacks must escalate across procs.");
                    float prevEnd = procs[i - 1].StartSec + procs[i - 1].DurationSec;
                    Assert.Greater(procs[i].StartSec - prevEnd, 0.12f, $"Gap before proc {i} must return cleanly to normal world vision.");
                    var gapSample = SatsujinkiAwakeningSchedule.Sample((prevEnd + procs[i].StartSec) * 0.5f);
                    Assert.IsFalse(gapSample.InProc);
                    Assert.AreEqual(0f, gapSample.EyesIntensity01, 1e-5f);
                    Assert.AreEqual(0f, gapSample.SchizoDereal01, 1e-5f);
                    Assert.AreEqual(0f, gapSample.HeartbeatIntensity01, 1e-5f);
                    Assert.IsFalse(gapSample.ShowSatsujinkiModel);
                    Assert.IsTrue(gapSample.BaseModelVisible);

                    if (i < procs.Length - 1)
                    {
                        float interval = procs[i].StartSec - procs[i - 1].StartSec;
                        Assert.LessOrEqual(interval, prevGapStartInterval + 1e-4f, "Proc intervals must accelerate.");
                        prevGapStartInterval = interval;
                    }
                }
            }
            var snapSample = SatsujinkiAwakeningSchedule.Sample(SatsujinkiAwakeningSchedule.FinalSnapSec + 0.1f);
            Assert.IsTrue(snapSample.Active && snapSample.IsFinalSnap && !snapSample.InProc);
            Assert.IsTrue(snapSample.ShowSatsujinkiModel && !snapSample.BaseModelVisible);
            Assert.AreEqual(0f, snapSample.EyesIntensity01, 1e-5f);
            Assert.AreEqual(0f, snapSample.SchizoDereal01, 1e-5f);

            // 2) Sandbox preset 4 (Satsujinki) starts 13.50 s visual-only awakening with full protection, zero heal/buffs,
            //    LocalIllusionState pulse/gap parity, snapshot round-trip, and clean unlock at 13.50 s.
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(180f, 0f), 3000f, 340f, Loadouts.Vespa);
            var d = TohnoShikiD.Of(shiki);

            shiki.Health = shiki.MaxHealth * 0.55f;
            float hpBefore = shiki.Health;
            ((ISandboxPresetAbility)d).ApplySandboxPreset(sim, shiki, 4);

            Assert.AreEqual(TohnoEvolution.Satsujinki, d.Evolution);
            Assert.IsTrue(d.IsSatsujinkiAwakening);
            Assert.IsFalse(d.IsSatsujinkiAwakeningFinalRevealed);
            Assert.IsFalse(shiki.IsHiddenFromMap);
            Assert.IsTrue(shiki.IsComboProtected);
            Assert.IsTrue(shiki.IsComboAnchored);
            Assert.IsTrue(((ICaptureZoneExcludedAbility)d).IsExcludedFromCaptureZone(shiki));
            Assert.IsFalse(sim.Apply(shiki, Order.Move(new Vector2(300f, 0f))));
            Assert.IsFalse(sim.Apply(shiki, Order.Cast(slots[0], enemy.Position)));
            Assert.AreEqual(hpBefore, shiki.Health, 1e-3f);
            Assert.AreEqual(0, shiki.Modifiers.Count);

            // Invulnerable to damage & stun during transition.
            sim.ApplyDamage(enemy, shiki, 500f);
            sim.ApplyModifier<StunModifier>(shiki, enemy, 1.5f, isDirect: true);
            Assert.AreEqual(hpBefore, shiki.Health, 1e-3f);
            Assert.IsFalse(shiki.IsStunned);

            // Inside Proc 0 (~0.80 s): LocalIllusionState exposes active heartbeat + schizo derealization + SnapAtmosphere.
            StepSeconds(sim, 0.80f);
            Assert.IsTrue(sim.TryGetLocalIllusionState(shiki, out var procState));
            Assert.IsTrue(procState.Active && procState.SnapAtmosphere);
            Assert.Greater(procState.HeartbeatIntensity01, 0.4f);
            Assert.Greater(procState.WorldDerealization01, 0.3f);
            Assert.IsFalse(procState.CameraFocusActive);

            // Snapshot round-trip preserves exact SatsujinkiAwakeningTicks.
            var clone = CloneSnapshot(sim);
            var cloneD = TohnoShikiD.Of(clone.GetUnit(shiki.Id));
            Assert.AreEqual(d.SatsujinkiAwakeningTicks, cloneD.SatsujinkiAwakeningTicks);
            Assert.AreEqual(TohnoEvolution.Satsujinki, cloneD.Evolution);

            // Gap between Proc 0 and Proc 1 (~1.60 s): snaps cleanly back to normal world vision (Active == false, 0 dereal).
            StepSeconds(sim, 0.80f);
            Assert.IsTrue(sim.TryGetLocalIllusionState(shiki, out var gapState));
            Assert.IsFalse(gapState.Active);
            Assert.IsTrue(gapState.SnapAtmosphere);
            Assert.AreEqual(0f, gapState.HeartbeatIntensity01, 1e-5f);
            Assert.AreEqual(0f, gapState.WorldDerealization01, 1e-5f);

            // Past 12.00 s final snap -> revealed, still protected until 13.50 s -> unlocked at 13.70 s.
            StepSeconds(sim, 10.60f); // total ~12.20 s
            Assert.IsTrue(d.IsSatsujinkiAwakening && d.IsSatsujinkiAwakeningFinalRevealed);
            Assert.IsTrue(shiki.IsComboProtected);

            StepSeconds(sim, 1.50f); // total ~13.70 s
            Assert.IsFalse(d.IsSatsujinkiAwakening);
            Assert.IsFalse(shiki.IsComboProtected);
            Assert.IsFalse(shiki.IsComboAnchored);
            Assert.AreEqual(hpBefore, shiki.Health, 1e-3f);
            Assert.IsTrue(sim.Apply(shiki, Order.Move(new Vector2(300f, 0f))));

            // OnRoundReset cancels an in-progress awakening when PendingSatsujinkiAwakening is false.
            ((ISandboxPresetAbility)d).ApplySandboxPreset(sim, shiki, 4);
            Assert.IsTrue(d.IsSatsujinkiAwakening);
            d.OnRoundReset(sim, shiki);
            Assert.IsFalse(d.IsSatsujinkiAwakening);
            Assert.AreEqual(TohnoEvolution.Satsujinki, d.Evolution);

            // In Solo Polygon (IsSoloSandbox), direct Satsujinki evolution never plays or defers the 13.5 s awakening staging;
            // 3rd Schizo route & Satsujinki F10 presets are hidden unless AllowSoloSecretShowcase is enabled.
            sim.IsSoloSandbox = true;
            var soloBuf = new SandboxPresetInfo[16];
            var extraBuf = new SandboxPresetInfo[20];
            if (Simulation.AllowSoloSecretShowcase)
            {
                Assert.AreEqual(7, ((ISandboxPresetAbility)d).GetSandboxPresets(shiki, soloBuf, isSoloSandbox: true));
                Assert.AreEqual(18, ((ISandboxPresetAbility)d).GetSandboxExtraPresets(shiki, extraBuf, isSoloSandbox: true));
                ((ISandboxPresetAbility)d).ApplySandboxPreset(sim, shiki, 0);
                d.TohnoStacks = 50;
                d.NanayaBaseStacks = 50;
                d.CheckAutoEvolution(sim, shiki);
                Assert.IsTrue(d.SchizoRouteActive, "50/50 must activate 3rd Schizo route in Solo Polygon while AllowSoloSecretShowcase is true.");
                ((ISandboxPresetAbility)d).ApplySandboxPreset(sim, shiki, 0);
                ((ISandboxPresetAbility)d).ApplySandboxPreset(sim, shiki, 3);
                Assert.IsTrue(d.SchizoRouteActive, "Preset 3 (50/50) works in Solo Polygon while AllowSoloSecretShowcase is true.");
                ((ISandboxPresetAbility)d).ApplySandboxPreset(sim, shiki, 4);
                Assert.AreEqual(TohnoEvolution.Satsujinki, d.Evolution, "Preset 4 (Satsujinki) works in Solo Polygon while AllowSoloSecretShowcase is true.");
                Assert.IsTrue(d.IsSatsujinkiAwakening, "Solo Polygon Satsujinki swap plays awakening staging while AllowSoloSecretShowcase is true.");

                d.CompleteEvolution(sim, shiki, TohnoEvolution.Satsujinki, deferAwakeningToNextRound: true);
                Assert.AreEqual(TohnoEvolution.Satsujinki, d.Evolution);
                Assert.IsTrue(d.PendingSatsujinkiAwakening, "Solo Polygon defers Satsujinki awakening while AllowSoloSecretShowcase is true.");
                d.OnRoundReset(sim, shiki);
                Assert.IsTrue(d.IsSatsujinkiAwakening);
            }
            else
            {
                Assert.AreEqual(5, ((ISandboxPresetAbility)d).GetSandboxPresets(shiki, soloBuf, isSoloSandbox: true));
                Assert.AreEqual(0, ((ISandboxPresetAbility)d).GetSandboxExtraPresets(shiki, extraBuf, isSoloSandbox: true));
                Assert.AreEqual(5, soloBuf[3].PresetId, "Solo Polygon preset 3 maps to Pure Nanaya (id 5).");
                Assert.AreEqual(6, soloBuf[4].PresetId, "Solo Polygon preset 4 maps to True Tohno (id 6).");

                ((ISandboxPresetAbility)d).ApplySandboxPreset(sim, shiki, 0);
                d.TohnoStacks = 50;
                d.NanayaBaseStacks = 50;
                d.CheckAutoEvolution(sim, shiki);
                Assert.IsFalse(d.SchizoRouteActive, "50/50 must not activate 3rd Schizo route in Solo Polygon.");
                ((ISandboxPresetAbility)d).ApplySandboxPreset(sim, shiki, 3);
                Assert.IsFalse(d.SchizoRouteActive, "Preset 3 (50/50) must be blocked in Solo Polygon.");
                ((ISandboxPresetAbility)d).ApplySandboxPreset(sim, shiki, 4);
                Assert.AreEqual(TohnoEvolution.None, d.Evolution, "Preset 4 (Satsujinki) must be blocked in Solo Polygon.");

                d.CompleteEvolution(sim, shiki, TohnoEvolution.Satsujinki, deferAwakeningToNextRound: true);
                Assert.AreEqual(TohnoEvolution.Satsujinki, d.Evolution);
                Assert.IsFalse(d.PendingSatsujinkiAwakening, "Solo Polygon must skip deferred Satsujinki awakening.");
                d.OnRoundReset(sim, shiki);
                Assert.IsFalse(d.IsSatsujinkiAwakening);
            }
        }

        [Test]
        public void SatsujinkiAwakening_ExecutesOwnMasterWithTrueTohnoG_PermanentlyKillsMasterAndRoundTrips()
        {
            var sim = new Simulation();
            sim.Rounds.Enabled = true;
            var shiki = SpawnTohno(sim, 0, new Vector2(0f, 0f));
            var master = sim.SpawnMaster(shiki, Loadouts.Rin);
            var enemy = sim.Spawn(1, new Vector2(900f, 0f), 3000f, 340f, Loadouts.Vespa);
            var d = TohnoShikiD.Of(shiki);
            var gCombo = TrueTohnoCombo.Of(shiki);

            sim.StartRound();
            sim.Rounds.BuyTimeRemaining = 0f;

            Assert.AreEqual(MasterState.Parked, master.MasterState);
            Assert.IsFalse(MasterCore.IsPermanentlyDead(master));

            // Trigger Satsujinki awakening (13.50 s) with paired Master alive.
            ((ISandboxPresetAbility)d).ApplySandboxPreset(sim, shiki, 4);
            Assert.IsTrue(d.IsSatsujinkiAwakening);

            // Step to 12.25 s (past 12.15 s Master materialization beat): Master manifests in front of Satsujinki, locked & invulnerable.
            StepSeconds(sim, 12.25f);
            Assert.IsTrue(d.IsSatsujinkiAwakening);
            Assert.AreEqual(MasterState.Active, master.MasterState, "Master must materialize in front of Satsujinki at 12.15 s.");
            Assert.IsTrue(MasterCore.IsExecutionLocked(master), "Materialized Master must be execution-locked and invulnerable.");
            Assert.IsTrue(master.IsComboProtected);
            float masterHpBefore = master.Health;
            sim.ApplyDamage(enemy, master, 500f);
            Assert.AreEqual(masterHpBefore, master.Health, 1e-3f, "Enemies must not damage execution-locked Master.");

            // Snapshot round-trip during confrontation preserves ExecutionLocked.
            var midClone = CloneSnapshot(sim);
            Assert.IsTrue(MasterCore.IsExecutionLocked(midClone.GetUnit(master.Id)));

            // Step past 13.50 s -> TrueTohnoCombo takes over immediately with FlagMasterExecution | FlagPlungeExecute and zero CD/round usage.
            StepSeconds(sim, 1.35f); // total ~13.60 s
            Assert.IsFalse(d.IsSatsujinkiAwakening);
            Assert.IsTrue(gCombo.Active && gCombo.IsMasterExecution, "TrueTohnoCombo must execute own Master right after Satsujinki awakening.");
            Assert.AreEqual(master.Id, gCombo.VictimId);
            Assert.IsTrue((gCombo.PhaseFlags & TrueTohnoCombo.FlagPlungeExecute) != 0);
            Assert.IsFalse(gCombo.UsedThisRound, "Scripted Master execution must not consume round usage of TrueTohnoCombo.");
            Assert.AreEqual(0f, gCombo.CooldownRemaining, 1e-4f, "Scripted Master execution must not put TrueTohnoCombo on cooldown.");
            Assert.IsTrue(shiki.IsComboProtected);
            Assert.IsTrue(master.IsComboProtected);

            // Snapshot round-trip mid TrueTohnoCombo Master execution preserves IsMasterExecution & VictimId.
            var execClone = CloneSnapshot(sim);
            var execCloneG = TrueTohnoCombo.Of(execClone.GetUnit(shiki.Id));
            Assert.IsTrue(execCloneG.Active && execCloneG.IsMasterExecution);
            Assert.AreEqual(master.Id, execCloneG.VictimId);

            // Step past 4.20 s execution -> Master dies permanently for the rest of the match; Satsujinki is free with G ready.
            StepSeconds(sim, 4.30f);
            Assert.IsFalse(gCombo.Active);
            Assert.IsFalse(shiki.IsComboProtected);
            Assert.IsFalse(gCombo.UsedThisRound);
            Assert.AreEqual(MasterState.Downed, master.MasterState);
            Assert.IsTrue(MasterCore.IsPermanentlyDead(master), "Master must be permanently dead after Satsujinki's G execution.");
            Assert.IsFalse(MasterCore.IsExecutionLocked(master));
            Assert.AreEqual(0, master.MasterMana, "Permanently dead Master must have 0 seals.");

            // Snapshot round-trip preserves permanent Master death.
            var deadClone = CloneSnapshot(sim);
            Assert.IsTrue(MasterCore.IsPermanentlyDead(deadClone.GetUnit(master.Id)));

            // Next round reset MUST NOT revive the permanently dead Master or restore seals.
            sim.StartRound();
            Assert.AreEqual(MasterState.Downed, master.MasterState, "Permanently dead Master must stay Downed across round resets.");
            Assert.IsTrue(MasterCore.IsPermanentlyDead(master));
            Assert.AreEqual(0, master.MasterMana, "Permanently dead Master must not gain seals on round reset.");
            Assert.IsFalse(MasterCore.Activate(sim, master, 5f, Vector2.Zero), "Permanently dead Master cannot be activated.");
            StepSeconds(sim, 95f);
            Assert.AreEqual(0, master.MasterMana, "Permanently dead Master must not regenerate seals over time.");

            // Sandbox preset 0 (Reset 0/0) cleanly revives Master for replay.
            ((ISandboxPresetAbility)d).ApplySandboxPreset(sim, shiki, 0);
            Assert.IsFalse(MasterCore.IsPermanentlyDead(master), "Sandbox Reset 0/0 must revive permanently dead Master.");
            Assert.AreEqual(MasterState.Parked, master.MasterState);
            Assert.AreEqual(master.MasterMaxMana, master.MasterMana);
        }

        [Test]
        public void EvolutionTalents_SixAutoNodes_AutoUnlockPerForm_BlockManualPurchase_AndRoundTrip()
        {
            var tree = TalentCatalog.TreeForHero(Loadouts.TohnoShiki);
            Assert.AreSame(TalentCatalog.TohnoShikiTree, tree);
            Assert.AreEqual(6, tree.Count, "Tohno Shiki tree must have exactly 6 nodes (4 Yellow + 2 Red, 0 White)");
            Assert.AreEqual(0, TalentCatalog.CountTierNodes(Loadouts.TohnoShiki, TalentTier.White));
            Assert.AreEqual(4, TalentCatalog.CountTierNodes(Loadouts.TohnoShiki, TalentTier.Yellow));
            Assert.AreEqual(2, TalentCatalog.CountTierNodes(Loadouts.TohnoShiki, TalentTier.Red));
            Assert.IsFalse(TalentCatalog.UsesManualCurrency(Loadouts.TohnoShiki));

            for (int i = 0; i < tree.Count; i++)
            {
                Assert.AreEqual(i, tree[i].Index);
                Assert.AreEqual(0, tree[i].Cost);
                Assert.IsTrue(tree[i].AutoUnlocked, $"Node {i} must be AutoUnlocked");
            }

            var sim = new Simulation();
            var s0 = new Vector2(-1200f, 0f);
            var s1 = new Vector2(1200f, 0f);
            var shiki = SpawnTohno(sim, 0, s0);
            var enemy = sim.Spawn(1, s1, 2000f, 340f, Loadouts.Ikki);
            sim.StartMatch(s0, s1, Vector2.Zero);

            // Base form (both Tohno & Nanaya base stances): dual variant 0, 0 unlocked, manual purchase blocked.
            Assert.AreEqual(TohnoShikiTalents.TreeVariantDual, TalentCatalog.ResolveTreeVariant(shiki));
            Assert.AreEqual(0, shiki.TalentMask);
            Assert.IsTrue(sim.AddTalentCurrency(shiki, TalentTier.Yellow, 4));
            Assert.IsTrue(sim.AddTalentCurrency(shiki, TalentTier.Red, 2));
            Assert.AreEqual(0, TalentCatalog.SpendableTalentCurrency(shiki));
            Assert.IsFalse(TalentCatalog.HasAnyUnlockable(sim, shiki));
            for (int i = 0; i < tree.Count; i++)
                Assert.IsFalse(sim.UnlockTalent(shiki, i), $"Manual unlock must fail for auto-unlocked node {i}");

            // Lost round & Holy Grail do not grant dead White/Yellow currency to Tohno Shiki.
            int whiteBefore = shiki.WhiteTalentCurrency;
            int yellowBefore = shiki.YellowTalentCurrency;
            sim.EndRound(1, RoundEndReason.Elimination);
            sim.Step();
            Assert.AreEqual(whiteBefore, shiki.WhiteTalentCurrency, "Lost round must not grant White currency to hero without White talents");
            sim.AddHolyGrailShards(shiki, 1);
            Assert.AreEqual(yellowBefore, shiki.YellowTalentCurrency, "Grail must not grant Yellow currency to auto-only talent hero");

            // Base stance toggle on D must NOT switch tree variant or auto-unlock anything.
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(TohnoShikiD.IsNanayaStance(shiki));
            Assert.AreEqual(TohnoShikiTalents.TreeVariantDual, TalentCatalog.ResolveTreeVariant(shiki));
            Assert.AreEqual(0, shiki.TalentMask);

            // Evolving into True Tohno auto-unlocks Tohno's 2 Yellow + 1 Red, switches to Glasses variant, excludes Nanaya side.
            var d = TohnoShikiD.Of(shiki);
            d.CompleteEvolution(sim, shiki, TohnoEvolution.TrueTohno);
            Assert.AreEqual(TohnoShikiTalents.TrueTohnoMask, shiki.TalentMask);
            Assert.AreEqual(TohnoShikiTalents.TreeVariantTrueTohno, TalentCatalog.ResolveTreeVariant(shiki));
            Assert.AreEqual(3, TalentCatalog.CountVisibleNodes(Loadouts.TohnoShiki, TohnoShikiTalents.TreeVariantTrueTohno));
            Assert.AreEqual(2, TalentCatalog.CountUnlocked(shiki.TalentMask, TalentTier.Yellow, Loadouts.TohnoShiki, TohnoShikiTalents.TreeVariantTrueTohno));
            Assert.AreEqual(1, TalentCatalog.CountUnlocked(shiki.TalentMask, TalentTier.Red, Loadouts.TohnoShiki, TohnoShikiTalents.TreeVariantTrueTohno));
            Assert.IsTrue(TalentCatalog.IsExcluded(Loadouts.TohnoShiki, shiki.TalentMask, TohnoShikiTalents.NanayaFollowUps));
            Assert.IsTrue(TalentCatalog.IsExcluded(Loadouts.TohnoShiki, shiki.TalentMask, TohnoShikiTalents.NanayaSensa));
            Assert.IsTrue(TalentCatalog.IsExcluded(Loadouts.TohnoShiki, shiki.TalentMask, TohnoShikiTalents.PureNanayaForm));

            // Snapshot round-trip preserves auto-unlocked TalentMask + TrueTohno evolution identically.
            var cloneTohno = CloneSnapshot(sim);
            var clonedTohnoUnit = cloneTohno.GetUnit(shiki.Id);
            Assert.AreEqual(TohnoShikiTalents.TrueTohnoMask, clonedTohnoUnit.TalentMask);
            Assert.AreEqual(TohnoShikiTalents.TreeVariantTrueTohno, TalentCatalog.ResolveTreeVariant(clonedTohnoUnit));

            // Sandbox Reset 0/0 clears evolution + TalentMask back to dual variant 0.
            ((ISandboxPresetAbility)d).ApplySandboxPreset(sim, shiki, 0);
            Assert.AreEqual(TohnoEvolution.None, d.Evolution);
            Assert.AreEqual(0, shiki.TalentMask);
            Assert.AreEqual(TohnoShikiTalents.TreeVariantDual, TalentCatalog.ResolveTreeVariant(shiki));

            // Evolving into Pure Nanaya auto-unlocks Nanaya's 2 Yellow + 1 Red, switches to Knife variant, excludes Tohno side.
            d.CompleteEvolution(sim, shiki, TohnoEvolution.PureNanaya, playAwakening: false);
            Assert.AreEqual(TohnoShikiTalents.PureNanayaMask, shiki.TalentMask);
            Assert.AreEqual(TohnoShikiTalents.TreeVariantPureNanaya, TalentCatalog.ResolveTreeVariant(shiki));
            Assert.AreEqual(3, TalentCatalog.CountVisibleNodes(Loadouts.TohnoShiki, TohnoShikiTalents.TreeVariantPureNanaya));
            Assert.AreEqual(2, TalentCatalog.CountUnlocked(shiki.TalentMask, TalentTier.Yellow, Loadouts.TohnoShiki, TohnoShikiTalents.TreeVariantPureNanaya));
            Assert.AreEqual(1, TalentCatalog.CountUnlocked(shiki.TalentMask, TalentTier.Red, Loadouts.TohnoShiki, TohnoShikiTalents.TreeVariantPureNanaya));
            Assert.IsTrue(TalentCatalog.IsExcluded(Loadouts.TohnoShiki, shiki.TalentMask, TohnoShikiTalents.DeathFissure));
            Assert.IsTrue(TalentCatalog.IsExcluded(Loadouts.TohnoShiki, shiki.TalentMask, TohnoShikiTalents.MysticEyesMastery));
            Assert.IsTrue(TalentCatalog.IsExcluded(Loadouts.TohnoShiki, shiki.TalentMask, TohnoShikiTalents.TrueTohnoForm));

            // Evolving into Satsujinki auto-unlocks 5/6 talents (all TrueTohno + PureNanaya except NanayaSensa) in TreeVariantSatsujinki.
            ((ISandboxPresetAbility)d).ApplySandboxPreset(sim, shiki, 0);
            d.CompleteEvolution(sim, shiki, TohnoEvolution.Satsujinki);
            Assert.AreEqual(TohnoShikiTalents.SatsujinkiMask, shiki.TalentMask);
            Assert.AreEqual(TohnoShikiTalents.TreeVariantSatsujinki, TalentCatalog.ResolveTreeVariant(shiki));
            Assert.AreEqual(6, TalentCatalog.CountVisibleNodes(Loadouts.TohnoShiki, TohnoShikiTalents.TreeVariantSatsujinki));
            Assert.AreEqual(3, TalentCatalog.CountUnlocked(shiki.TalentMask, TalentTier.Yellow, Loadouts.TohnoShiki, TohnoShikiTalents.TreeVariantSatsujinki));
            Assert.AreEqual(2, TalentCatalog.CountUnlocked(shiki.TalentMask, TalentTier.Red, Loadouts.TohnoShiki, TohnoShikiTalents.TreeVariantSatsujinki));
            Assert.IsTrue(TalentCatalog.IsExcluded(Loadouts.TohnoShiki, shiki.TalentMask, TohnoShikiTalents.NanayaSensa));
            Assert.IsFalse(TalentCatalog.IsExcluded(Loadouts.TohnoShiki, shiki.TalentMask, TohnoShikiTalents.DeathFissure));
            Assert.IsFalse(TalentCatalog.IsExcluded(Loadouts.TohnoShiki, shiki.TalentMask, TohnoShikiTalents.NanayaFollowUps));
            var cloneSaju = CloneSnapshot(sim);
            var clonedSajuUnit = cloneSaju.GetUnit(shiki.Id);
            Assert.AreEqual(TohnoShikiTalents.SatsujinkiMask, clonedSajuUnit.TalentMask);
            Assert.AreEqual(TohnoShikiTalents.TreeVariantSatsujinki, TalentCatalog.ResolveTreeVariant(clonedSajuUnit));

            // Switching hero loadout clears auto-unlocked mask with zero currency refund exploit.
            int yBeforeSwap = shiki.YellowTalentCurrency;
            int rBeforeSwap = shiki.RedTalentCurrency;
            sim.SetHeroLoadout(shiki, Loadouts.Ikki);
            Assert.AreEqual(0, shiki.TalentMask);
            Assert.AreEqual(yBeforeSwap, shiki.YellowTalentCurrency);
            Assert.AreEqual(rBeforeSwap, shiki.RedTalentCurrency);
            Assert.AreEqual(0, TalentCatalog.ResolveTreeVariant(shiki));
        }

        [Test]
        public void PureNanaya_QOpensE2_WOpensQ2_Independently_AndRoundTripsSnapshot()
        {
            var sim = new Simulation { Wtf = true };
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(220f, 0f), 10000f, 340f, Loadouts.Vespa);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var d = TohnoShikiD.Of(shiki);
            var nq = NanayaQ.Of(shiki);
            var nw = NanayaW.Of(shiki);
            var q2 = NanayaQ2.Of(shiki);
            var e2 = NanayaE2.Of(shiki);

            d.CompleteEvolution(sim, shiki, TohnoEvolution.PureNanaya, playAwakening: false);
            Assert.AreEqual(1, nq.CombatLevel, "Nanaya Q must be LVL 1");
            Assert.IsInstanceOf<NanayaQ>(sim.ActiveForm(shiki, slots[0]));
            Assert.IsInstanceOf<NanayaW>(sim.ActiveForm(shiki, slots[1]));
            Assert.IsInstanceOf<NanayaE>(sim.ActiveForm(shiki, slots[2]));

            // Blocked Q (enemy LVL 1 defense blocks LVL 1 NanayaQ) must NOT open E2!
            sim.ApplyDefense(enemy, enemy, level: 1, duration: 1.5f, angle: 360f, ParryKind.None);
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(slots[0], enemy.Id, enemy.Position)));
            StepSeconds(sim, 0.55f);
            Assert.AreEqual(0f, nq.PostQWindowRemaining, 1e-4f, "Blocked NanayaQ must NOT open E2 window");
            Assert.IsInstanceOf<NanayaE>(sim.ActiveForm(shiki, slots[2]), "Blocked NanayaQ must keep slot E as NanayaE");

            // Blocked W knife (enemy LVL 1 defense blocks LVL 1 knife) must NOT open Q2!
            shiki.Position = Vector2.Zero;
            enemy.Position = new Vector2(220f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[1], enemy.Position)));
            StepSeconds(sim, 0.70f);
            Assert.AreEqual(0f, nw.PostWWindowRemaining, 1e-4f, "Blocked NanayaW knife must NOT open Q2 window");
            Assert.IsInstanceOf<NanayaQ>(sim.ActiveForm(shiki, slots[0]), "Blocked NanayaW knife must keep slot Q as NanayaQ");

            // Missed W knife (aimed away from enemy) must NOT open Q2!
            StepSeconds(sim, 0.90f);
            shiki.Position = Vector2.Zero;
            enemy.Position = new Vector2(220f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[1], new Vector2(0f, 400f))));
            StepSeconds(sim, 0.70f);
            Assert.AreEqual(0f, nw.PostWWindowRemaining, 1e-4f, "Missed NanayaW knife must NOT open Q2 window");
            Assert.IsInstanceOf<NanayaQ>(sim.ActiveForm(shiki, slots[0]), "Missed NanayaW knife must keep slot Q as NanayaQ");

            // Reset positions, and verify pierced Q opens E2 on slot E only (slot Q stays NanayaQ).
            shiki.Position = Vector2.Zero;
            enemy.Position = new Vector2(220f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(slots[0], enemy.Id, enemy.Position)));
            StepSeconds(sim, 0.55f);
            Assert.Greater(nq.PostQWindowRemaining, 1f, "Q must open PostQWindow for E2");
            Assert.AreEqual(0f, nw.PostWWindowRemaining, 1e-4f, "Q must NOT open PostWWindow");
            Assert.IsInstanceOf<NanayaQ>(sim.ActiveForm(shiki, slots[0]), "Q must NOT swap slot Q to Q2");
            Assert.IsInstanceOf<NanayaE2>(sim.ActiveForm(shiki, slots[2]), "Q must swap slot E to E2");
            Assert.IsTrue(e2.CanUseInCurrentState(sim, shiki));
            Assert.IsFalse(q2.CanUseInCurrentState(sim, shiki));

            // Casting W (knife hits enemy) while E2 window is open opens Q2 on slot Q independently; both windows coexist.
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[1], enemy.Position)));
            StepSeconds(sim, 1.05f);
            Assert.Greater(nw.PostWWindowRemaining, 1f, "W knife hit must open PostWWindow for Q2");
            Assert.Greater(nq.PostQWindowRemaining, 0.5f, "W must keep existing PostQWindow active");
            Assert.IsInstanceOf<NanayaQ2>(sim.ActiveForm(shiki, slots[0]), "W knife hit must swap slot Q to Q2");
            Assert.IsInstanceOf<NanayaE2>(sim.ActiveForm(shiki, slots[2]), "Slot E must remain E2 from Q");

            // Snapshot round-trip preserves both windows.
            var clone = CloneSnapshot(sim);
            var clonedShiki = clone.GetUnit(shiki.Id);
            Assert.AreEqual(nq.PostQWindowRemaining, NanayaQ.Of(clonedShiki).PostQWindowRemaining, 1e-4f);
            Assert.AreEqual(nw.PostWWindowRemaining, NanayaW.Of(clonedShiki).PostWWindowRemaining, 1e-4f);
            Assert.IsInstanceOf<NanayaQ2>(clone.ActiveForm(clonedShiki, slots[0]));
            Assert.IsInstanceOf<NanayaE2>(clone.ActiveForm(clonedShiki, slots[2]));

            // Casting Q2 consumes W's window only, leaving E2 available from Q.
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[0], new Vector2(shiki.Position.X, shiki.Position.Y - 500f))));
            StepSeconds(sim, 0.25f);
            Assert.AreEqual(0f, nw.PostWWindowRemaining, 1e-4f, "Q2 must consume W's window");
            Assert.Greater(nq.PostQWindowRemaining, 0.2f, "Q2 must NOT consume Q's E2 window");
            Assert.IsInstanceOf<NanayaE2>(sim.ActiveForm(shiki, slots[2]), "E2 must remain open after Q2");

            // Casting E2 consumes Q's window.
            StepSeconds(sim, 0.50f);
            shiki.Position = Vector2.Zero;
            enemy.Position = new Vector2(140f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(slots[2], enemy.Id, enemy.Position)));
            Assert.AreEqual(0f, nq.PostQWindowRemaining, 1e-4f, "E2 must consume Q's window");
        }

        [Test]
        public void Satsujinki_OpensNanayaQ2AndE2_OnlyInNanayaStance_PreservesWindowAcrossSwap_AndLocksSwapDuringCast()
        {
            var sim = new Simulation { Wtf = true };
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(220f, 0f), 10000f, 340f, Loadouts.Vespa);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var d = TohnoShikiD.Of(shiki);
            var nq = NanayaQ.Of(shiki);
            var nw = NanayaW.Of(shiki);
            var q2 = NanayaQ2.Of(shiki);
            var e2 = NanayaE2.Of(shiki);

            d.CompleteEvolution(sim, shiki, TohnoEvolution.Satsujinki);
            Assert.IsTrue(TohnoShikiD.HasNanayaFollowUps(shiki));

            // Swap to Nanaya stance via D.
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(TohnoShikiD.IsNanayaStance(shiki));
            Assert.IsInstanceOf<NanayaQ>(sim.ActiveForm(shiki, slots[0]));
            Assert.IsInstanceOf<NanayaW>(sim.ActiveForm(shiki, slots[1]));
            Assert.IsInstanceOf<NanayaE>(sim.ActiveForm(shiki, slots[2]));

            // Pierced Q opens E2 on slot E; W knife hit opens Q2 on slot Q.
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(slots[0], enemy.Id, enemy.Position)));
            StepSeconds(sim, 0.55f);
            Assert.Greater(nq.PostQWindowRemaining, 1f);
            Assert.IsInstanceOf<NanayaE2>(sim.ActiveForm(shiki, slots[2]));

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[1], enemy.Position)));
            StepSeconds(sim, 1.05f);
            Assert.Greater(nw.PostWWindowRemaining, 1f);
            Assert.IsInstanceOf<NanayaQ2>(sim.ActiveForm(shiki, slots[0]));
            Assert.IsInstanceOf<NanayaE2>(sim.ActiveForm(shiki, slots[2]));

            // Swapping to Tohno stance via D must restore Tohno Q/E slots (never hijack Tohno stance) while keeping windows ticking.
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsFalse(TohnoShikiD.IsNanayaStance(shiki));
            Assert.IsInstanceOf<TohnoShikiQ>(sim.ActiveForm(shiki, slots[0]));
            Assert.IsInstanceOf<TohnoShikiE>(sim.ActiveForm(shiki, slots[2]));
            Assert.IsFalse(q2.CanUseInCurrentState(sim, shiki));
            Assert.IsFalse(e2.CanUseInCurrentState(sim, shiki));

            // Swapping back to Nanaya stance restores Q2 and E2 slots immediately.
            StepSeconds(sim, 0.25f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(TohnoShikiD.IsNanayaStance(shiki));
            Assert.IsInstanceOf<NanayaQ2>(sim.ActiveForm(shiki, slots[0]));
            Assert.IsInstanceOf<NanayaE2>(sim.ActiveForm(shiki, slots[2]));
            Assert.IsTrue(q2.CanUseInCurrentState(sim, shiki));
            Assert.IsTrue(e2.CanUseInCurrentState(sim, shiki));

            // Casting Q2 locks D stance swap during windup & active dash and consumes W's window.
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[0], new Vector2(shiki.Position.X, shiki.Position.Y - 500f))));
            Assert.IsFalse(d.CanUseInCurrentState(sim, shiki), "D stance swap must lock during Q2 cast");
            StepSeconds(sim, 0.25f);
            Assert.AreEqual(0f, nw.PostWWindowRemaining, 1e-4f);

            // Casting E2 locks D stance swap while active and consumes Q's window.
            StepSeconds(sim, 0.50f);
            shiki.Position = Vector2.Zero;
            enemy.Position = new Vector2(140f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(slots[2], enemy.Id, enemy.Position)));
            Assert.IsTrue(e2.IsActive);
            Assert.IsFalse(d.CanUseInCurrentState(sim, shiki), "D stance swap must lock during active E2");
            Assert.AreEqual(0f, nq.PostQWindowRemaining, 1e-4f);
        }

        [Test]
        public void MysticEyes_BaseGrantsTrueSightObstructed_TrueTohnoSeesAndTrueSightsThroughBuildings()
        {
            const int w = 24, h = 12;
            const float cell = 64f;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[w * h];
            for (int r = 0; r < h; r++)
            {
                for (int c = 0; c < w; c++)
                {
                    bool wall = c >= 10 && c <= 12 && r >= 2 && r <= 9;
                    flags[r * w + c] = wall ? MapNavGrid.NavSightBlocked : MapNavGrid.NavWalkable;
                    zones[r * w + c] = MapNavGrid.ZoneArena;
                }
            }

            var sim = new Simulation
            {
                Nav = MapNavGrid.Create(w, h, cell, 0f, 0f, w, h, cell, flags, zones, heights),
            };
            var shiki = SpawnTohno(sim, 0, new Vector2(320f, 384f));
            var openInvisible = sim.Spawn(1, new Vector2(540f, 384f), 2000f, 340f, Loadouts.Ikki);
            var behindWallVisible = sim.Spawn(1, new Vector2(1024f, 384f), 2000f, 340f, Loadouts.Ikki);
            var behindWallInvis = sim.Spawn(1, new Vector2(1024f, 448f), 2000f, 340f, Loadouts.Ikki);
            sim.ApplyModifier<InvisibleModifier>(openInvisible, openInvisible, 30f);
            sim.ApplyModifier<InvisibleModifier>(behindWallInvis, behindWallInvis, 30f);

            Assert.IsTrue(sim.Nav.HasLineOfSight(shiki.Position, openInvisible.Position), "Open enemy must have clear LOS");
            Assert.IsFalse(sim.Nav.HasLineOfSight(shiki.Position, behindWallVisible.Position), "Building wall must block LOS");

            // Glasses on: no True Sight, no sight through building.
            Assert.IsFalse(sim.HasTrueSightFor(openInvisible, shiki));
            Assert.IsFalse(sim.IsVisibleTo(openInvisible, shiki));
            Assert.IsFalse(sim.IsVisibleTo(behindWallVisible, shiki));

            // Base Mystic Eyes (F): grants True Sight within LOS, still blocked by buildings.
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], Vector2.Zero)));
            StepSeconds(sim, 0.85f);
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));
            Assert.IsFalse(sim.GetUnitVision(shiki).Unobstructed, "Base Mystic Eyes must remain obstructed by buildings");
            Assert.IsTrue(sim.HasTrueSightFor(openInvisible, shiki), "Base Mystic Eyes must grant True Sight on invisible enemies in LOS");
            Assert.IsTrue(sim.IsVisibleTo(openInvisible, shiki), "Invisible enemy in LOS must be visible to base Mystic Eyes");
            Assert.IsFalse(sim.HasSightFor(shiki, behindWallVisible.Position), "Base Mystic Eyes must not see through buildings");
            Assert.IsFalse(sim.IsVisibleTo(behindWallVisible, shiki));
            Assert.IsFalse(sim.HasTrueSightFor(behindWallInvis, shiki), "Base Mystic Eyes True Sight must respect building LOS");

            // Evolve to True Tohno while eyes stay open: upgraded Eyes see AND True Sight right through buildings!
            var d = TohnoShikiD.Of(shiki);
            d.CompleteEvolution(sim, shiki, TohnoEvolution.TrueTohno);
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));
            Assert.IsTrue(sim.GetUnitVision(shiki).Unobstructed, "True Tohno upgraded Mystic Eyes must grant unobstructed vision through buildings");
            Assert.IsTrue(sim.HasSightFor(shiki, behindWallVisible.Position), "True Tohno eyes must see behind buildings");
            Assert.IsTrue(sim.IsVisibleTo(behindWallVisible, shiki));
            Assert.IsTrue(sim.HasTrueSightFor(behindWallInvis, shiki), "True Tohno eyes must True Sight invisible enemies behind buildings");
            Assert.IsTrue(sim.IsVisibleTo(behindWallInvis, shiki));

            // Put glasses back on: unobstructed vision and True Sight both turn off cleanly.
            TohnoShikiCombo.Of(shiki).PutGlassesOn(sim, shiki, startCooldown: false);
            Assert.IsFalse(TohnoShikiCombo.IsActive(shiki));
            Assert.IsFalse(sim.GetUnitVision(shiki).Unobstructed);
            Assert.IsFalse(sim.HasTrueSightFor(openInvisible, shiki));
            Assert.IsFalse(sim.IsVisibleTo(behindWallVisible, shiki));
            Assert.IsFalse(sim.IsVisibleTo(behindWallInvis, shiki));
        }

        [Test]
        public void TohnoQ_Level2Base_Level3UnderMysticEyes()
        {
            var sim = new Simulation { Wtf = true };
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 2000f, 340f);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var q = TohnoShikiQ.Of(shiki);

            Assert.AreEqual(2, q.BaseCombatLevel);
            Assert.AreEqual(2, q.EffectiveCombatLevel(shiki), "Base Tohno Q must be LVL 2");

            // Glasses on: LVL 2 Q pierces LVL 1 frontal defense.
            Simulation.Face(enemy, new Vector2(-1f, 0f), instant: true);
            sim.ApplyDefense(enemy, enemy, level: 1, duration: 2.0f, angle: 180f, ParryKind.None);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[0], enemy.Position)));
            StepSeconds(sim, 0.45f);
            Assert.Less(enemy.Health, 2000f, "Base LVL 2 Tohno Q must pierce LVL 1 defense");

            // Base Tohno with Mystic Eyes open: Q stays LVL 2 (blocked by LVL 2 defense).
            shiki.Position = Vector2.Zero;
            enemy.Position = new Vector2(300f, 0f);
            enemy.Health = 2000f;
            enemy.modifiers.Clear();
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], Vector2.Zero)));
            StepSeconds(sim, 0.85f);
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));
            Assert.AreEqual(2, q.EffectiveCombatLevel(shiki), "Base Tohno Q must stay LVL 2 while Mystic Eyes are open");

            Simulation.Face(enemy, new Vector2(-1f, 0f), instant: true);
            sim.ApplyDefense(enemy, enemy, level: 2, duration: 2.0f, angle: 180f, ParryKind.None);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[0], enemy.Position)));
            StepSeconds(sim, 0.45f);
            Assert.AreEqual(2000f, enemy.Health, 1e-3f, "Base Tohno LVL 2 Q must be blocked by LVL 2 defense even with Eyes open");

            // Evolve to True Tohno with Mystic Eyes open: Q upgrades to LVL 3, piercing LVL 2 defense and blocked by LVL 3 defense,
            // and active Mystic Eyes immediately drop base +25% damage bonus to 0%.
            Assert.AreEqual(25f, TohnoMysticEyesModifier.Of(shiki).OutgoingDamagePercent, 1e-3f);
            TohnoShikiD.Of(shiki).CompleteEvolution(sim, shiki, TohnoEvolution.TrueTohno);
            Assert.AreEqual(0f, TohnoMysticEyesModifier.Of(shiki).OutgoingDamagePercent, 1e-3f, "Evolving to True Tohno with active Eyes must clear base +25% damage bonus");
            Assert.AreEqual(3, q.EffectiveCombatLevel(shiki), "True Tohno Q must be LVL 3 while Mystic Eyes are open");

            shiki.Position = Vector2.Zero;
            enemy.Position = new Vector2(300f, 0f);
            enemy.Health = 2000f;
            enemy.modifiers.Clear();
            Simulation.Face(enemy, new Vector2(-1f, 0f), instant: true);
            sim.ApplyDefense(enemy, enemy, level: 2, duration: 2.0f, angle: 180f, ParryKind.None);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[0], enemy.Position)));
            StepSeconds(sim, 0.45f);
            Assert.Less(enemy.Health, 2000f, "True Tohno Mystic Eyes LVL 3 Q must pierce LVL 2 defense");

            shiki.Position = Vector2.Zero;
            enemy.Position = new Vector2(300f, 0f);
            enemy.Health = 2000f;
            enemy.modifiers.Clear();
            Simulation.Face(enemy, new Vector2(-1f, 0f), instant: true);
            sim.ApplyDefense(enemy, enemy, level: 3, duration: 2.0f, angle: 180f, ParryKind.None);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[0], enemy.Position)));
            StepSeconds(sim, 0.45f);
            Assert.AreEqual(2000f, enemy.Health, 1e-3f, "LVL 3 frontal defense must block LVL 3 True Tohno Q");
        }

        [Test]
        public void TrueTohno_DeferredDamage_AllowsFullHealing_WhileRetainingStoredWounds()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(180f, 0f), 2000f, 340f, Loadouts.Ikki);
            TohnoShikiD.Of(shiki).CompleteEvolution(sim, shiki, TohnoEvolution.TrueTohno);

            // Deal 600 magical damage -> stores 300 deferred damage (50%): HP=1400, Deferred=300.
            float dealt = sim.ApplyMagicalDamage(shiki, enemy, 600f / (1f - enemy.MagicResistance));
            TohnoShikiD.OnTrueTohnoSkillDamage(sim, shiki, enemy, TohnoShikiQ.Of(shiki), dealt);
            float deferred = enemy.DeferredDamage;
            Assert.Greater(deferred, 250f, "True Tohno skill damage must accumulate deferred wounds");

            // Healing is NOT capped by deferred damage: target freely heals back to 100% MaxHealth.
            float healed = sim.Heal(enemy, 1500f);
            Assert.AreEqual(600f, healed, 1e-1f, "Target must be able to heal all missing health");
            Assert.AreEqual(enemy.MaxHealth, enemy.Health, 1e-2f, "Deferred damage must not cap incoming healing");

            // Stored deferred wounds remain intact on the target after healing and still detonate on R.
            Assert.AreEqual(deferred, enemy.DeferredDamage, 1e-2f, "Healing must not clear stored deferred wounds");
            float hpBeforeDetonate = enemy.Health;
            float rHitDealt = sim.ApplyMagicalDamage(shiki, enemy, 200f / (1f - enemy.MagicResistance));
            TohnoShikiD.OnTrueTohnoSkillDamage(sim, shiki, enemy, TohnoShikiR.Of(shiki), rHitDealt);
            Assert.Greater(hpBeforeDetonate - enemy.Health, rHitDealt + 50f, "Retained deferred wounds must still detonate after target healed to full HP");
        }

        [Test]
        public void Nanaya_NightKill_RefreshesAllNonComboAbilities_DaytimeOnlyPureNanayaQ()
        {
            var sim = new Simulation();
            sim.Rounds.Enabled = true;
            sim.Rounds.RoundNumber = 1; // Day (Round 1 -> (0)%4 == 0)
            Assert.IsFalse(sim.IsNight);

            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var d = TohnoShikiD.Of(shiki);
            d.CompleteEvolution(sim, shiki, TohnoEvolution.PureNanaya, playAwakening: false);

            var nq = NanayaQ.Of(shiki);
            var nw = NanayaW.Of(shiki);
            var ne = NanayaE.Of(shiki);
            var nr = NanayaR.Of(shiki);
            var nf = NanayaF.Of(shiki);
            var q2 = NanayaQ2.Of(shiki);
            var e2 = NanayaE2.Of(shiki);
            var pg = PureNanayaCombo.Of(shiki);

            void PutAllOnCd()
            {
                nq.CooldownRemaining = 5f;
                nw.CooldownRemaining = 10f;
                ne.CooldownRemaining = 11f;
                nr.CooldownRemaining = 25f;
                nf.CooldownRemaining = 18f;
                q2.CooldownRemaining = 0.5f;
                e2.CooldownRemaining = 0.5f;
                pg.CooldownRemaining = 200f;
            }

            // 1. Daytime kill in PureNanaya: only Q refreshes.
            PutAllOnCd();
            var victimDay = sim.Spawn(1, new Vector2(150f, 0f), 100f, 340f, Loadouts.Ikki);
            sim.ApplyDamage(shiki, victimDay, 500f);
            Assert.AreEqual(0f, nq.CooldownRemaining, 1e-4f, "Pure Nanaya daytime kill must still refresh Q");
            Assert.Greater(nw.CooldownRemaining, 9f, "Daytime kill must not refresh W");
            Assert.Greater(ne.CooldownRemaining, 10f, "Daytime kill must not refresh E");
            Assert.Greater(nr.CooldownRemaining, 20f, "Daytime kill must not refresh R");
            Assert.Greater(nf.CooldownRemaining, 15f, "Daytime kill must not refresh F");
            Assert.Greater(pg.CooldownRemaining, 190f, "G combo must never refresh");

            // 2. Nighttime kill in PureNanaya (Round 2 -> IsNight): ALL non-G Nanaya buttons refresh, G stays on CD!
            sim.Rounds.RoundNumber = 2;
            Assert.IsTrue(sim.IsNight);
            PutAllOnCd();
            var victimNight = sim.Spawn(1, new Vector2(150f, 0f), 100f, 340f, Loadouts.Ikki);
            sim.ApplyDamage(shiki, victimNight, 500f);
            Assert.AreEqual(0f, nq.CooldownRemaining, 1e-4f, "Night kill must refresh Q");
            Assert.AreEqual(0f, nw.CooldownRemaining, 1e-4f, "Night kill must refresh W");
            Assert.AreEqual(0f, ne.CooldownRemaining, 1e-4f, "Night kill must refresh E");
            Assert.AreEqual(0f, nr.CooldownRemaining, 1e-4f, "Night kill must refresh R");
            Assert.AreEqual(0f, nf.CooldownRemaining, 1e-4f, "Night kill must refresh F");
            Assert.AreEqual(0f, q2.CooldownRemaining, 1e-4f, "Night kill must refresh Q2");
            Assert.AreEqual(0f, e2.CooldownRemaining, 1e-4f, "Night kill must refresh E2");
            Assert.Greater(pg.CooldownRemaining, 190f, "Night kill must NEVER refresh G combo");

            // 3. Base Nanaya stance night kill refreshes Nanaya buttons + F (Mystic Eyes), not NanayaCombo G.
            var sim2 = new Simulation();
            sim2.Rounds.Enabled = true;
            sim2.Rounds.RoundNumber = 2;
            var baseShiki = SpawnTohno(sim2, 0, Vector2.Zero);
            TohnoShikiD.Of(baseShiki).NanayaStance = true;
            NanayaQ.Of(baseShiki).CooldownRemaining = 5f;
            NanayaW.Of(baseShiki).CooldownRemaining = 10f;
            NanayaE.Of(baseShiki).CooldownRemaining = 11f;
            NanayaR.Of(baseShiki).CooldownRemaining = 25f;
            TohnoShikiCombo.Of(baseShiki).CooldownRemaining = 50f;
            NanayaCombo.Of(baseShiki).CooldownRemaining = 250f;
            var v2 = sim2.Spawn(1, new Vector2(150f, 0f), 100f, 340f, Loadouts.Ikki);
            sim2.ApplyDamage(baseShiki, v2, 500f);
            Assert.AreEqual(0f, NanayaQ.Of(baseShiki).CooldownRemaining, 1e-4f);
            Assert.AreEqual(0f, NanayaW.Of(baseShiki).CooldownRemaining, 1e-4f);
            Assert.AreEqual(0f, NanayaE.Of(baseShiki).CooldownRemaining, 1e-4f);
            Assert.AreEqual(0f, NanayaR.Of(baseShiki).CooldownRemaining, 1e-4f);
            Assert.AreEqual(0f, TohnoShikiCombo.Of(baseShiki).CooldownRemaining, 1e-4f);
            Assert.Greater(NanayaCombo.Of(baseShiki).CooldownRemaining, 240f, "Base Nanaya G combo must never refresh");

            // 4. True Tohno night kill does NOT trigger Nanaya refresh.
            var sim3 = new Simulation();
            sim3.Rounds.Enabled = true;
            sim3.Rounds.RoundNumber = 2;
            var trueTohno = SpawnTohno(sim3, 0, Vector2.Zero);
            TohnoShikiD.Of(trueTohno).CompleteEvolution(sim3, trueTohno, TohnoEvolution.TrueTohno);
            TohnoShikiQ.Of(trueTohno).CooldownRemaining = 7f;
            TohnoShikiE.Of(trueTohno).CooldownRemaining = 11f;
            var v3 = sim3.Spawn(1, new Vector2(150f, 0f), 100f, 340f, Loadouts.Ikki);
            sim3.ApplyDamage(trueTohno, v3, 500f);
            Assert.Greater(TohnoShikiQ.Of(trueTohno).CooldownRemaining, 6f, "True Tohno must not get Nanaya night kill refresh");
            Assert.Greater(TohnoShikiE.Of(trueTohno).CooldownRemaining, 10f);
        }

        [Test]
        public void MysticEyes_BetweenRounds_RestoresVisionPartiallyAndClearsModifierAtFull()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var d = TohnoShikiD.Of(shiki);
            var eyes = TohnoShikiCombo.Of(shiki);

            // Base Tohno: 0 between-round restore (vision loss persists untouched across round resets).
            Assert.AreEqual(0f, eyes.EffectiveRoundVisionRestore(shiki), 1e-3f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], Vector2.Zero)));
            StepSeconds(sim, eyes.CastTime + 0.1f); // Eyes open
            float targetLoss = eyes.SatsujinkiRoundVisionRestore + eyes.TrueTohnoRoundVisionRestore - 8f;
            StepSeconds(sim, targetLoss / System.MathF.Max(1f, eyes.VisionDecayPerSecond));
            float baseLostVis = eyes.PermanentVisionRadius;
            Assert.Less(baseLostVis, eyes.StartVisionRadius - eyes.TrueTohnoRoundVisionRestore);

            eyes.OnRoundReset(sim, shiki);
            Assert.AreEqual(baseLostVis, eyes.PermanentVisionRadius, 1e-2f, "Base Tohno must not restore lost vision between rounds");
            Assert.IsNotNull(TohnoMysticEyesModifier.Of(shiki), "Vision debuff must remain when base Tohno restores 0");

            // Satsujinki: restores +25 per round.
            d.CompleteEvolution(sim, shiki, TohnoEvolution.Satsujinki);
            Assert.AreEqual(eyes.SatsujinkiRoundVisionRestore, eyes.EffectiveRoundVisionRestore(shiki), 1e-3f);
            eyes.OnRoundReset(sim, shiki);
            Assert.AreEqual(baseLostVis + eyes.SatsujinkiRoundVisionRestore, eyes.PermanentVisionRadius, 1e-2f,
                "Satsujinki must restore SatsujinkiRoundVisionRestore between rounds");

            // True Tohno: restores +75 per round and clears modifier once reaching StartVisionRadius.
            d.CompleteEvolution(sim, shiki, TohnoEvolution.TrueTohno);
            Assert.AreEqual(eyes.TrueTohnoRoundVisionRestore, eyes.EffectiveRoundVisionRestore(shiki), 1e-3f);
            eyes.OnRoundReset(sim, shiki);
            Assert.AreEqual(eyes.StartVisionRadius, eyes.PermanentVisionRadius, 1e-2f,
                "True Tohno +75 restore must reach StartVisionRadius cleanly");
            Assert.IsNull(TohnoMysticEyesModifier.Of(shiki), "Modifier must clear once between-round restore reaches full vision");
        }

        [Test]
        public void TohnoE_RangedRunUpDash_LaunchesAndSlams_RespectsDefenseStunAndSnapshot()
        {
            // 1. Ranged cast (460 u > melee 130 u, <= RunUpRange 600 u) runs up, launches, leaps, slams, and round-trips snapshot mid-dash.
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(460f, 0f), 2000f, 340f);
            var e = TohnoShikiE.Of(shiki);
            float expectedTotal = e.RawTotalDamage(shiki) * (1f - enemy.MagicResistance);

            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(2, enemy.Id, enemy.Position)));
            StepSeconds(sim, 0.14f); // Past 0.10 s cast -> inside homing LVL 2 run-up dash
            Assert.IsNotNull(shiki.Dash, "Ranged Tohno E must start run-up dash");
            Assert.AreEqual(enemy.Id, shiki.Dash.TargetUnitId);
            Assert.AreEqual(2, shiki.Dash.Params.Level);

            var clone = CloneSnapshot(sim);
            var cShiki = clone.GetUnit(shiki.Id);
            Assert.IsNotNull(cShiki.Dash, "Mid-run-up Tohno E dash must round-trip in snapshot");
            Assert.AreEqual(enemy.Id, cShiki.Dash.TargetUnitId);

            bool sawLaunch = false, sawLeap = false, sawSlam = false, sawGround = false;
            int ticks = TestTime.Ticks(1.50f);
            for (int i = 0; i < ticks; i++)
            {
                sim.Step();
                if (HasCue(sim, shiki.Id, 2, TohnoShikiE.CueLaunch)) sawLaunch = true;
                if (HasCue(sim, shiki.Id, 2, TohnoShikiE.CueAirLeap)) sawLeap = true;
                if (HasCue(sim, shiki.Id, 2, TohnoShikiE.CueSlam)) sawSlam = true;
                if (HasCue(sim, shiki.Id, 2, TohnoShikiE.CueGroundImpact)) sawGround = true;
            }
            Assert.IsTrue(sawLaunch && sawLeap && sawSlam && sawGround, "Ranged run-up Tohno E must complete full launch + aerial slam sequence");
            Assert.AreEqual(2000f - expectedTotal, enemy.Health, 0.15f);
            Assert.AreEqual(TohnoEPhase.None, e.Phase);
            Assert.AreEqual(0f, sim.UnitHeight(shiki), 1e-2f);

            // 2. Equal LVL 2 frontal defense blocks the run-up dash cleanly (no damage, no launch).
            var simDef = new Simulation();
            var sDef = SpawnTohno(simDef, 0, Vector2.Zero);
            var eDef = simDef.Spawn(1, new Vector2(420f, 0f), 2000f, 340f);
            Simulation.Face(eDef, new Vector2(-1f, 0f), instant: true);
            simDef.ApplyDefense(eDef, eDef, level: 2, duration: 2.0f, angle: 180f, ParryKind.None);
            Assert.IsTrue(simDef.Apply(sDef, Order.CastOn(2, eDef.Id, eDef.Position)));
            StepSeconds(simDef, 0.60f);
            Assert.AreEqual(2000f, eDef.Health, 1e-3f, "LVL 2 frontal shield must block Tohno E run-up dash");
            Assert.AreEqual(TohnoEPhase.None, TohnoShikiE.Of(sDef).Phase);

            // 3. Stun mid-run-up interrupts cleanly without launching.
            var simStun = new Simulation();
            var sStun = SpawnTohno(simStun, 0, Vector2.Zero);
            var eStun = simStun.Spawn(1, new Vector2(520f, 0f), 2000f, 340f);
            Assert.IsTrue(simStun.Apply(sStun, Order.CastOn(2, eStun.Id, eStun.Position)));
            StepSeconds(simStun, 0.14f);
            Assert.IsNotNull(sStun.Dash);
            simStun.ApplyModifier<StunModifier>(sStun, eStun, 0.6f);
            StepSeconds(simStun, 0.50f);
            Assert.IsNull(sStun.Dash);
            Assert.AreEqual(2000f, eStun.Health, 1e-3f, "Stunned run-up dash must not deal damage or launch");
            Assert.AreEqual(TohnoEPhase.None, TohnoShikiE.Of(sStun).Phase);
        }

        [Test]
        public void TrueTohnoT_VisibilityFullBlitz_DetonatesDeferredLaunchesAndRoundTripsSnapshot()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(360f, 0f), 4000f, 340f);
            var d = TohnoShikiD.Of(shiki);
            var t = TrueTohnoT.Of(shiki);
            int tIdx = SlotIdx(shiki, t);

            // Hidden and uncastable before evolution.
            Assert.IsTrue(t.IsHiddenSlot(shiki));
            Assert.IsFalse(sim.Apply(shiki, Order.Cast(tIdx, enemy.Position)));

            // Hidden and uncastable in PureNanaya.
            d.CompleteEvolution(sim, shiki, TohnoEvolution.PureNanaya);
            Assert.IsTrue(t.IsHiddenSlot(shiki));
            Assert.IsFalse(sim.Apply(shiki, Order.Cast(tIdx, enemy.Position)));

            // Visible and castable in TrueTohno.
            d.CompleteEvolution(sim, shiki, TohnoEvolution.TrueTohno);
            Assert.IsFalse(t.IsHiddenSlot(shiki));

            // Pre-seed deferred wounds on the enemy to verify Hit #7 bursts 65% of the pool.
            var preDef = sim.ApplyModifier<TohnoDeferredDamageModifier>(enemy, shiki, 9999f);
            preDef.StoredDamage = 400f;
            preDef.PeakDamage = 400f;
            preDef.DecayDelayRemaining = 5.0f;

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(tIdx, enemy.Position)));
            StepSeconds(sim, 0.08f);
            Assert.AreEqual(t, shiki.Casting);
            Assert.AreEqual(2, t.CombatLevel, "TrueTohnoT must be LVL 2");
            Assert.IsFalse(t.IsDirectOnlyActive(shiki), "TrueTohnoT must NOT have AoE-immunity (direct-only)");

            bool sawStartup = HasCue(sim, shiki.Id, tIdx, TrueTohnoT.CueStartupFlash);
            bool sawLunge = false, sawCoil = false, sawFinalLunge = false, sawFinalImpact = false, sawLaunch = false;
            long impactTick = -1, launchTick = -1;
            int zigZagCues = 0;
            bool checkedZigZagSnap = false, checkedCoilSnap = false;
            bool sawHighLaunchKb = false;
            float launchStartX = 0f, launchMidX = 0f;
            bool capturedMidLaunch = false;
            float hpBeforeImpact = 0f, defBeforeImpact = 0f, defAfterImpact = 0f;

            int totalTicks = TestTime.Ticks(2.80f);
            for (int i = 0; i < totalTicks; i++)
            {
                sim.Step();
                if (CountCueThisTick(sim, shiki.Id, tIdx, TrueTohnoT.CueLungeStart) > 0) sawLunge = true;
                zigZagCues += CountCueThisTick(sim, shiki.Id, tIdx, TrueTohnoT.CueZigZagSlash);
                if (CountCueThisTick(sim, shiki.Id, tIdx, TrueTohnoT.CueDeathLineCoil) > 0) sawCoil = true;
                if (CountCueThisTick(sim, shiki.Id, tIdx, TrueTohnoT.CueFinalLunge) > 0)
                {
                    sawFinalLunge = true;
                    hpBeforeImpact = enemy.Health;
                    defBeforeImpact = TohnoDeferredDamageModifier.TotalOn(enemy, shiki);
                }
                if (CountCueThisTick(sim, shiki.Id, tIdx, TrueTohnoT.CueFinalImpact) > 0)
                {
                    sawFinalImpact = true;
                    impactTick = sim.Tick;
                    defAfterImpact = TohnoDeferredDamageModifier.TotalOn(enemy, shiki);
                }
                if (CountCueThisTick(sim, shiki.Id, tIdx, TrueTohnoT.CueFinalLaunch) > 0)
                {
                    sawLaunch = true;
                    launchTick = sim.Tick;
                    launchStartX = enemy.Position.X;
                    if (enemy.Knockback != null && enemy.Knockback.Height >= 150f)
                        sawHighLaunchKb = true;
                }
                if (sawLaunch && !capturedMidLaunch && enemy.Knockback != null
                    && enemy.Knockback.Elapsed >= enemy.Knockback.Duration * 0.50f)
                {
                    capturedMidLaunch = true;
                    launchMidX = enemy.Position.X;
                }

                if (!checkedZigZagSnap && t.Phase == TrueTohnoTPhase.ZigZag && t.SlashesDone >= 2)
                {
                    checkedZigZagSnap = true;
                    var snap = CloneSnapshot(sim);
                    var st = TrueTohnoT.Of(snap.GetUnit(shiki.Id));
                    Assert.AreEqual(TrueTohnoTPhase.ZigZag, st.Phase);
                    Assert.AreEqual(t.SlashesDone, st.SlashesDone);
                    Assert.AreEqual(t.TargetId, st.TargetId);
                    Assert.AreEqual(t.ZigZagSide, st.ZigZagSide);
                }
                if (!checkedCoilSnap && t.Phase == TrueTohnoTPhase.DeathLineCoil)
                {
                    checkedCoilSnap = true;
                    var snap = CloneSnapshot(sim);
                    var st = TrueTohnoT.Of(snap.GetUnit(shiki.Id));
                    Assert.AreEqual(TrueTohnoTPhase.DeathLineCoil, st.Phase);
                    Assert.AreEqual(t.TargetId, st.TargetId);
                }
            }

            Assert.IsTrue(sawStartup && sawLunge && sawCoil && sawFinalLunge && sawFinalImpact && sawLaunch,
                $"Expected all TrueTohnoT cues (startup={sawStartup}, lunge={sawLunge}, coil={sawCoil}, finalLunge={sawFinalLunge}, impact={sawFinalImpact}, launch={sawLaunch})");
            Assert.AreEqual(t.ZigZagSlashCount, zigZagCues, "Must emit all 6 zig-zag slash cues");
            Assert.IsTrue(checkedZigZagSnap && checkedCoilSnap, "Must round-trip ZigZag and DeathLineCoil snapshots");
            int expectedHoldTicks = (int)System.MathF.Ceiling(t.ImpactHoldDuration * Simulation.TickRate);
            Assert.That(launchTick - impactTick, Is.InRange(expectedHoldTicks - 1, expectedHoldTicks + 1),
                $"Final launch must follow impact after brief ImpactHoldDuration ({t.ImpactHoldDuration:0.00}s)");
            Assert.IsTrue(sawHighLaunchKb, "Final impact hold must launch victim backward in a high arc");
            Assert.IsTrue(t.PreservesAirArcOnWallHit, "TrueTohnoT launch must preserve air arc on wall hit");
            Assert.IsTrue(capturedMidLaunch, "Must sample midpoint of TrueTohnoT launch arc");
            float firstHalfTravel = launchMidX - launchStartX;
            float secondHalfTravel = enemy.Position.X - launchMidX;
            Assert.Greater(firstHalfTravel, secondHalfTravel * 1.25f,
                $"TrueTohnoT launch must ease out smoothly into landing (firstHalf={firstHalfTravel:0.0}, secondHalf={secondHalfTravel:0.0})");
            Assert.AreEqual(TrueTohnoTPhase.None, t.Phase, "TrueTohnoT must return cleanly to None");
            Assert.Greater(enemy.Position.X, 600f, "Target must be launched backward away from Tohno");

            float directFinisherDmg = t.RawFinisherDamage(shiki) * (1f - enemy.MagicResistance);
            float actualImpactDrop = hpBeforeImpact - enemy.Health;
            Assert.Greater(actualImpactDrop, directFinisherDmg + defBeforeImpact * 0.55f,
                $"Hit #7 must deal finisher damage + 65% deferred burst (drop={actualImpactDrop:0.0}, direct={directFinisherDmg:0.0}, defBefore={defBeforeImpact:0.0})");
            Assert.Less(defAfterImpact, defBeforeImpact, "Deferred pool must decrease after 65% detonation");

            // Satsujinki also unlocks TrueTohnoT in both Tohno and Nanaya stances, locks D-swap mid-blitz, and executes the full blitz cleanly.
            var simSaju = new Simulation();
            var saju = SpawnTohno(simSaju, 0, Vector2.Zero);
            var sajuEnemy = simSaju.Spawn(1, new Vector2(360f, 0f), 4000f, 340f);
            var sajuD = TohnoShikiD.Of(saju);
            var sajuT = TrueTohnoT.Of(saju);
            int sajuDIdx = SlotIdx(saju, sajuD);
            int sajuTIdx = SlotIdx(saju, sajuT);

            sajuD.CompleteEvolution(simSaju, saju, TohnoEvolution.Satsujinki);
            Assert.IsFalse(sajuT.IsHiddenSlot(saju), "TrueTohnoT must be visible in Satsujinki Tohno stance");
            Assert.IsTrue(simSaju.Apply(saju, Order.Cast(sajuDIdx, saju.Position)), "Satsujinki can swap to Nanaya stance");
            Assert.IsTrue(sajuD.NanayaStance);
            Assert.IsFalse(sajuT.IsHiddenSlot(saju), "TrueTohnoT must stay visible in Satsujinki Nanaya stance");

            Assert.IsTrue(simSaju.Apply(saju, Order.Cast(sajuTIdx, sajuEnemy.Position)), "Satsujinki must cast TrueTohnoT");
            StepSeconds(simSaju, 0.08f);
            Assert.IsFalse(sajuD.CanUseInCurrentState(simSaju, saju), "D stance swap must lock during TrueTohnoT cast");
            StepSeconds(simSaju, 0.16f);
            Assert.IsTrue(sajuT.IsOurDash(saju) || sajuT.IsActive);
            Assert.IsFalse(sajuD.CanUseInCurrentState(simSaju, saju), "D stance swap must lock during TrueTohnoT dash/blitz");

            bool sajuSawImpact = false, sajuSawLaunch = false;
            int sajuZigZags = 0;
            int sajuTicks = TestTime.Ticks(3.00f);
            for (int i = 0; i < sajuTicks; i++)
            {
                simSaju.Step();
                sajuZigZags += CountCueThisTick(simSaju, saju.Id, sajuTIdx, TrueTohnoT.CueZigZagSlash);
                if (CountCueThisTick(simSaju, saju.Id, sajuTIdx, TrueTohnoT.CueFinalImpact) > 0) sajuSawImpact = true;
                if (CountCueThisTick(simSaju, saju.Id, sajuTIdx, TrueTohnoT.CueFinalLaunch) > 0) sajuSawLaunch = true;
            }
            Assert.AreEqual(sajuT.ZigZagSlashCount, sajuZigZags, "Satsujinki TrueTohnoT must land all 6 zig-zag slashes");
            Assert.IsTrue(sajuSawImpact && sajuSawLaunch, "Satsujinki TrueTohnoT must complete final impact and launch");
            Assert.AreEqual(TrueTohnoTPhase.None, sajuT.Phase);
            Assert.Greater(TohnoDeferredDamageModifier.TotalOn(sajuEnemy, saju), 0f, "Satsujinki TrueTohnoT must accumulate TrueTohno deferred damage");
            Assert.Greater(sajuEnemy.Position.X, 600f, "Satsujinki TrueTohnoT must launch victim backward");
        }

        [Test]
        public void TrueTohnoT_InterruptClashAndWhiffSafety()
        {
            // 1. Whiffing lunge applies miss recovery lock and never enters ZigZag.
            var simWhiff = new Simulation();
            var sWhiff = SpawnTohno(simWhiff, 0, Vector2.Zero);
            TohnoShikiD.Of(sWhiff).CompleteEvolution(simWhiff, sWhiff, TohnoEvolution.TrueTohno);
            var tWhiff = TrueTohnoT.Of(sWhiff);
            int tIdx = SlotIdx(sWhiff, tWhiff);
            Assert.IsTrue(simWhiff.Apply(sWhiff, Order.Cast(tIdx, new Vector2(680f, 0f))));
            StepSeconds(simWhiff, 0.52f);
            Assert.IsNull(sWhiff.Dash);
            Assert.AreEqual(TrueTohnoTPhase.None, tWhiff.Phase);
            Assert.Greater(sWhiff.Position.X, 550f);

            // 2. Equal LVL 2 frontal defense blocks the lunge cleanly (zero damage, no ZigZag).
            var simDef = new Simulation();
            var sDef = SpawnTohno(simDef, 0, Vector2.Zero);
            TohnoShikiD.Of(sDef).CompleteEvolution(simDef, sDef, TohnoEvolution.TrueTohno);
            var eDef = simDef.Spawn(1, new Vector2(320f, 0f), 2000f, 340f);
            Simulation.Face(eDef, new Vector2(-1f, 0f), instant: true);
            simDef.ApplyDefense(eDef, eDef, level: 2, duration: 2.0f, angle: 180f, ParryKind.None);
            Assert.IsTrue(simDef.Apply(sDef, Order.Cast(tIdx, eDef.Position)));
            StepSeconds(simDef, 0.80f);
            Assert.AreEqual(2000f, eDef.Health, 1e-3f, "LVL 2 frontal shield must block TrueTohnoT lunge");
            Assert.AreEqual(TrueTohnoTPhase.None, TrueTohnoT.Of(sDef).Phase);

            // 3. Triggered Reaction Charm (StunGuardActive) prevents grab/ZigZag lock (Hit #1 lands, but target is not stunned or locked).
            var simCharm = new Simulation();
            var sCharm = SpawnTohno(simCharm, 0, Vector2.Zero);
            TohnoShikiD.Of(sCharm).CompleteEvolution(simCharm, sCharm, TohnoEvolution.TrueTohno);
            var eCharm = simCharm.Spawn(1, new Vector2(320f, 0f), 2000f, 340f);
            var charm = simCharm.ApplyModifier<ReactionCharmModifier>(eCharm, eCharm, 4.0f);
            charm.CharmId = ItemId.Kawarimi;
            charm.Triggered = true;
            charm.TriggerDelayRemaining = 2.0f;
            charm.StunGuardActive = true;
            Assert.IsTrue(simCharm.Apply(sCharm, Order.Cast(tIdx, eCharm.Position)));
            StepSeconds(simCharm, 0.80f);
            Assert.AreEqual(TrueTohnoTPhase.None, TrueTohnoT.Of(sCharm).Phase, "Reaction Charm stun-guard must prevent ZigZag grab");
            Assert.IsFalse(eCharm.IsStunned, "Reaction Charm target must not be stunned");

            // 4. Stunning Tohno mid-ZigZag immediately aborts cleanly.
            var simStun = new Simulation();
            var sStun = SpawnTohno(simStun, 0, Vector2.Zero);
            TohnoShikiD.Of(sStun).CompleteEvolution(simStun, sStun, TohnoEvolution.TrueTohno);
            var eStun = simStun.Spawn(1, new Vector2(300f, 0f), 4000f, 340f);
            var ally = simStun.Spawn(1, new Vector2(300f, 200f), 2000f, 340f);
            var tStun = TrueTohnoT.Of(sStun);
            Assert.IsTrue(simStun.Apply(sStun, Order.Cast(tIdx, eStun.Position)));
            StepSeconds(simStun, 0.45f);
            Assert.AreEqual(TrueTohnoTPhase.ZigZag, tStun.Phase);
            float hpBeforeStun = eStun.Health;
            simStun.ApplyModifier<StunModifier>(sStun, ally, 0.6f);
            StepSeconds(simStun, 1.00f);
            Assert.AreEqual(TrueTohnoTPhase.None, tStun.Phase, "Stun must immediately abort ZigZag blitz");
            Assert.AreEqual(hpBeforeStun, eStun.Health, 1e-2f, "Aborted blitz must deal no further damage");

            // 5. Displacing victim out of BreakRange mid-DeathLineCoil aborts cleanly.
            var simDisp = new Simulation();
            var sDisp = SpawnTohno(simDisp, 0, Vector2.Zero);
            TohnoShikiD.Of(sDisp).CompleteEvolution(simDisp, sDisp, TohnoEvolution.TrueTohno);
            var eDisp = simDisp.Spawn(1, new Vector2(300f, 0f), 4000f, 340f);
            var tDisp = TrueTohnoT.Of(sDisp);
            Assert.IsTrue(simDisp.Apply(sDisp, Order.Cast(tIdx, eDisp.Position)));
            int waitTicks = TestTime.Ticks(1.80f);
            for (int i = 0; i < waitTicks && tDisp.Phase != TrueTohnoTPhase.DeathLineCoil; i++)
                simDisp.Step();
            Assert.AreEqual(TrueTohnoTPhase.DeathLineCoil, tDisp.Phase);
            eDisp.Position = new Vector2(1800f, 0f);
            simDisp.Step();
            Assert.AreEqual(TrueTohnoTPhase.None, tDisp.Phase, "Escaped/displaced victim beyond BreakRange must abort coil");
        }

        [Test]
        public void Satsujinki_CombinesTrueTohnoAndPureNanaya_StanceSwappedFAndIndependentGCombos()
        {
            var sim = new Simulation();
            sim.Rounds.Enabled = true;
            sim.Rounds.RoundNumber = 1; // Day
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(140f, 0f), 10000f, 340f, Loadouts.Vespa);
            sim.StartMatch(Vector2.Zero, new Vector2(140f, 0f), Vector2.Zero);
            sim.Rounds.BuyTimeRemaining = 0f;
            shiki.Position = Vector2.Zero;
            enemy.Position = new Vector2(140f, 0f);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var d = TohnoShikiD.Of(shiki);
            var tq = TohnoShikiQ.Of(shiki);
            var tw = TohnoShikiW.Of(shiki);
            var nq = NanayaQ.Of(shiki);
            var eyes = TohnoShikiCombo.Of(shiki);
            var sf = SatsujinkiF.Of(shiki);
            var nf = NanayaF.Of(shiki);
            var ttg = TrueTohnoCombo.Of(shiki);
            var png = PureNanayaCombo.Of(shiki);

            d.CompleteEvolution(sim, shiki, TohnoEvolution.Satsujinki);

            // 1. Tohno stance slots: F = Death Fissure, G = TrueTohnoCombo, T = TrueTohnoT; NanayaF remains hidden/unusable.
            Assert.IsTrue(sim.IsSlotVisible(shiki, slots[4]), "F slot must be visible in Satsujinki");
            Assert.IsTrue(sim.IsSlotVisible(shiki, slots[6]), "T slot must be visible in Satsujinki");
            Assert.IsTrue(sim.IsSlotVisible(shiki, slots[7]), "G slot must be visible in Satsujinki");
            Assert.IsInstanceOf<SatsujinkiF>(sim.ActiveForm(shiki, slots[4]));
            Assert.IsInstanceOf<TrueTohnoCombo>(sim.ActiveForm(shiki, slots[7]));
            Assert.AreSame(eyes, sf.AltSlotAbility(sim, shiki));
            Assert.AreSame(sf, eyes.AltSlotAbility(sim, shiki));
            Assert.AreSame(png, ttg.AltSlotAbility(sim, shiki));
            Assert.AreSame(ttg, png.AltSlotAbility(sim, shiki));
            Assert.IsFalse(nf.CanUseInCurrentState(sim, shiki), "Satsujinki must not unlock NanayaF (Sensa)");

            // 2. Pure Nanaya dash speed boost applies in Satsujinki.
            Assert.Greater(TohnoShikiD.NanayaDashSpeedMultiplier(shiki), 1f, "Satsujinki must inherit PureNanaya dash speed boost");

            // 3. Swap to Nanaya stance: F = upgraded Mystic Eyes, G = PureNanayaCombo, T = TrueTohnoT.
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(TohnoShikiD.IsNanayaStance(shiki));
            Assert.IsInstanceOf<TohnoShikiCombo>(sim.ActiveForm(shiki, slots[4]));
            Assert.IsInstanceOf<PureNanayaCombo>(sim.ActiveForm(shiki, slots[7]));
            Assert.IsInstanceOf<TrueTohnoT>(sim.ActiveForm(shiki, slots[6]));
            Assert.AreEqual(eyes.CastTime, eyes.CastTimeFor(shiki), 1e-4f);
            Assert.AreEqual(eyes.TrueTohnoToggleCooldown, eyes.EffectiveCooldown(shiki), 1e-3f);
            Assert.AreEqual(0f, eyes.EffectiveOutgoingDamagePercent(shiki), 1e-3f, "Satsujinki Eyes must not inherit base Eyes +25% damage bonus");
            Assert.AreEqual(eyes.TrueTohnoMoveSpeedPercent, eyes.EffectiveMoveSpeedPercent(shiki), 1e-3f);
            Assert.AreEqual(eyes.SatsujinkiVisionDecayPerSecond, eyes.EffectiveVisionDecayPerSecond(shiki), 1e-3f);
            Assert.IsTrue(eyes.HasUnlimitedProjectileSlice(shiki), "Satsujinki Eyes must slice projectiles of unlimited LVL");

            // 4. Nanaya skills accumulate Deferred Death-Line damage in Satsujinki.
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(slots[0], enemy.Id, enemy.Position)));
            StepSeconds(sim, 0.55f);
            float deferredAfterNanayaQ = TohnoDeferredDamageModifier.TotalOn(enemy, shiki);
            Assert.Greater(deferredAfterNanayaQ, 0f, "Satsujinki Nanaya Q must accumulate deferred Death-Line damage");

            // 5. Open upgraded Mystic Eyes on F in Nanaya stance, then swap to Tohno stance:
            // Eyes stay active with unobstructed vision, Tohno Q becomes LVL+1, and Tohno W stuns & pops deferred damage.
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], shiki.Position)));
            StepSeconds(sim, eyes.CastTimeFor(shiki) + 0.08f);
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki), "Satsujinki must activate Mystic Eyes on F in Nanaya stance");
            Assert.AreEqual(0f, TohnoMysticEyesModifier.Of(shiki).OutgoingDamagePercent, 1e-3f, "Satsujinki active Eyes must grant 0% bonus outgoing damage");
            Assert.IsTrue(sim.GetUnitVision(shiki).Unobstructed, "Satsujinki Mystic Eyes must grant unobstructed vision through buildings");

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsFalse(TohnoShikiD.IsNanayaStance(shiki));
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki), "Mystic Eyes must remain active after swapping to Tohno stance");
            Assert.AreEqual(tq.CombatLevel + 1, tq.RawCombatLevel(shiki), "Tohno Q must gain +1 LVL while Mystic Eyes are open");

            // Satsujinki Eyes slice arbitrarily high-LVL projectiles (e.g. LVL 5) in front.
            shiki.Facing = Vector2.UnitX;
            shiki.FacingGoal = Vector2.UnitX;
            var enemyProjPos = shiki.Position + new Vector2(350f, 0f);
            var lvl5Params = new ProjectileParams
            {
                Radius = 45f,
                ForwardRadius = 45f,
                Level = 5,
                CollideWithAttacks = true,
                HitUnits = true,
                DestroyOnHit = true,
                RehitDelay = -1f,
            };
            var pLvl5 = sim.LaunchProjectile(enemy, null, -Vector2.UnitX, 1500f, 900f, 1.0f, lvl5Params, origin: enemyProjPos);
            StepSeconds(sim, 0.30f);
            Assert.IsFalse(pLvl5.HitEnemy, "Satsujinki Eyes must slice frontal LVL 5 projectiles");

            enemy.Position = shiki.Position + new Vector2(100f, 0f);
            float storedBeforeW = TohnoDeferredDamageModifier.Of(enemy, shiki).StoredDamage;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[1], enemy.Position)));
            StepSeconds(sim, tw.CastTime + 0.25f);
            Assert.IsTrue(enemy.IsStunned, "Satsujinki Tohno W must apply TrueTohno stun");
            Assert.Less(TohnoDeferredDamageModifier.Of(enemy, shiki).StoredDamage, storedBeforeW,
                "Hits under open Mystic Eyes must pop stored deferred damage");
            StepSeconds(sim, 0.70f); // let W finish

            // 6. Kill resets: daytime kill resets Nanaya Q; nighttime kill resets all Nanaya skills (except G).
            sim.Rounds.RoundNumber = 1; // Day
            Assert.IsFalse(sim.IsNight);
            var fodderDay = sim.Spawn(1, new Vector2(300f, 0f), 10f, 340f, Loadouts.Vespa);
            nq.CooldownRemaining = 5f;
            NanayaE.Of(shiki).CooldownRemaining = 8f;
            sim.ApplyDamage(shiki, fodderDay, 500f);
            Assert.AreEqual(0f, nq.CooldownRemaining, 1e-4f, "Satsujinki daytime kill must reset Nanaya Q");
            Assert.Greater(NanayaE.Of(shiki).CooldownRemaining, 0f, "Daytime kill must not reset Nanaya E");

            sim.Rounds.RoundNumber = 2; // Night
            Assert.IsTrue(sim.IsNight);
            var fodderNight = sim.Spawn(1, new Vector2(300f, 0f), 10f, 340f, Loadouts.Vespa);
            nq.CooldownRemaining = 5f;
            NanayaE.Of(shiki).CooldownRemaining = 8f;
            sim.ApplyDamage(shiki, fodderNight, 500f);
            Assert.AreEqual(0f, nq.CooldownRemaining, 1e-4f);
            Assert.AreEqual(0f, NanayaE.Of(shiki).CooldownRemaining, 1e-4f, "Satsujinki night kill must refresh all Nanaya skills");

            // 7. Satsujinki linked G cooldowns & kill refund:
            //    casting either G puts BOTH G combos on cooldown; if the G combo kills an enemy hero,
            //    the OTHER G combo is refunded back to 0 CD (only if it had no CD before this cast!).
            enemy.Position = shiki.Position + new Vector2(130f, 0f);
            enemy.Health = enemy.MaxHealth;
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(slots[7], enemy.Id, enemy.Position)));
            StepSeconds(sim, 0.20f);
            Assert.IsTrue(ttg.Active);
            Assert.IsTrue(ttg.UsedThisRound);
            Assert.IsFalse(png.UsedThisRound, "Using Tohno G must not spend Nanaya G's round charge");
            Assert.Greater(ttg.CooldownRemaining, 100f);
            Assert.Greater(png.CooldownRemaining, 100f, "Pressing Tohno G on Satsujinki must also put Nanaya G on cooldown");
            Assert.AreNotEqual(0u, ttg.PhaseFlags & TrueTohnoCombo.FlagLinkedOtherGWasReady);

            // Snapshot preserves linked-G flag & UsedThisRound while combo is in flight.
            var snapMidTohnoG = CloneSnapshot(sim);
            var snapShikiMid = snapMidTohnoG.GetUnit(shiki.Id);
            Assert.AreNotEqual(0u, TrueTohnoCombo.Of(snapShikiMid).PhaseFlags & TrueTohnoCombo.FlagLinkedOtherGWasReady);
            Assert.IsTrue(TrueTohnoCombo.Of(snapShikiMid).UsedThisRound);
            Assert.IsFalse(PureNanayaCombo.Of(snapShikiMid).UsedThisRound);

            // Non-lethal finish: target survives -> Nanaya G STAYS on cooldown!
            StepSeconds(sim, 4.30f);
            Assert.IsFalse(ttg.Active);
            Assert.IsTrue(enemy.IsAlive);
            Assert.Greater(png.CooldownRemaining, 100f, "Non-lethal Tohno G must leave Nanaya G on cooldown");

            // 8. Lethal Tohno G while Nanaya G is ready -> refunds Nanaya G back to 0 CD so Satsujinki can chain Nanaya G!
            //    Then casting Nanaya G while Tohno G is ALREADY on CD -> killing does NOT reset Tohno G's existing CD!
            sim.StartRound();
            sim.Rounds.BuyTimeRemaining = 0f;
            ttg.CooldownRemaining = 0f;
            png.CooldownRemaining = 0f;
            d.CooldownRemaining = 0f;
            var killTarget1 = sim.Spawn(1, shiki.Position + new Vector2(130f, 0f), 1000f, 340f, Loadouts.Vespa);
            var killTarget2 = sim.Spawn(1, shiki.Position + new Vector2(180f, 0f), 1000f, 340f, Loadouts.Vespa);
            killTarget1.Health = 200f; // execute threshold -> lethal!
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(slots[7], killTarget1.Id, killTarget1.Position)));
            StepSeconds(sim, 0.20f);
            Assert.IsTrue(ttg.Active);
            Assert.Greater(png.CooldownRemaining, 100f, "Nanaya G goes on cooldown while Tohno G is running");
            StepSeconds(sim, 4.30f);
            Assert.IsFalse(killTarget1.IsAlive, "Lethal Tohno G must kill target");
            Assert.Greater(ttg.CooldownRemaining, 100f, "Tohno G itself stays on cooldown");
            Assert.AreEqual(0f, png.CooldownRemaining, 1e-4f,
                "Lethal Tohno G on Satsujinki must refund Nanaya G cooldown because Nanaya G had no CD before cast");

            // Swap to Nanaya stance and cast lethal PureNanayaCombo while Tohno G ALREADY has CD (>0):
            // killing with Nanaya G MUST NOT reset Tohno G's existing cooldown!
            d.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsFalse(png.IsExhausted(sim, shiki));
            float ttgCdBeforeNanayaG = ttg.CooldownRemaining;
            Assert.Greater(ttgCdBeforeNanayaG, 100f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[7], shiki.Position)),
                "Satsujinki must be able to cast refunded Nanaya G in the same round after lethal Tohno G");
            Assert.IsTrue(png.IsStanceActive);
            Assert.AreEqual(0u, png.PhaseFlags & PureNanayaCombo.FlagLinkedOtherGWasReady,
                "When Tohno G already has a cooldown, Nanaya G must not arm refund flag");
            killTarget2.Health = 120f; // lethal for PureNanayaCombo
            sim.ApplyDamage(killTarget2, shiki, png.CounterMinDamage + 25f);
            Assert.IsTrue(png.IsCutsceneStage);
            Assert.IsTrue(png.UsedThisRound);
            StepSeconds(sim, 3.00f);
            Assert.IsFalse(png.Active);
            Assert.IsFalse(killTarget2.IsAlive, "Lethal Nanaya G must kill second target");
            Assert.Greater(ttg.CooldownRemaining, 100f,
                "Killing with Nanaya G must NOT reset Tohno G when Tohno G was already on cooldown");

            // 9. Reverse direction: arming Nanaya G while Tohno G is ready puts Tohno G on CD;
            //    missing the counter keeps Tohno G on CD; killing with Nanaya G refunds Tohno G to 0 CD!
            sim.StartRound();
            sim.Rounds.BuyTimeRemaining = 0f;
            ttg.CooldownRemaining = 0f;
            png.CooldownRemaining = 0f;
            d.CooldownRemaining = 0f;

            // Interrupting TrueTohnoCombo during cast windup with startCooldown:true puts BOTH on cooldown (no kill -> stays on CD).
            Assert.IsFalse(TohnoShikiD.IsNanayaStance(shiki));
            enemy.Position = shiki.Position + new Vector2(130f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(slots[7], enemy.Id, enemy.Position)));
            Assert.AreSame(ttg, shiki.Casting);
            sim.CancelCast(shiki, startCooldown: true);
            Assert.AreEqual(ttg.Cooldown, ttg.CooldownRemaining, 1e-2f);
            Assert.AreEqual(png.Cooldown, png.CooldownRemaining, 1e-2f,
                "Interrupting Tohno G with cooldown must also put Nanaya G on cooldown");

            // Missed Nanaya G stance (no hit received) -> Tohno G stays on cooldown.
            ttg.CooldownRemaining = 0f;
            png.CooldownRemaining = 0f;
            d.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[7], shiki.Position)));
            Assert.IsTrue(png.IsStanceActive);
            Assert.AreEqual(ttg.Cooldown, ttg.CooldownRemaining, 1e-2f, "Pressing Nanaya G must put Tohno G on cooldown");
            StepSeconds(sim, png.StanceDuration + 0.10f);
            Assert.IsFalse(png.Active);
            Assert.Greater(ttg.CooldownRemaining, 100f, "Unprocced Nanaya G stance must leave Tohno G on cooldown");

            // Lethal Nanaya G while Tohno G is ready -> refunds Tohno G back to 0 CD!
            ttg.CooldownRemaining = 0f;
            png.CooldownRemaining = 0f;
            var killTarget3 = sim.Spawn(1, shiki.Position + new Vector2(180f, 0f), 1000f, 340f, Loadouts.Vespa);
            killTarget3.Health = 120f;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[7], shiki.Position)));
            Assert.IsTrue(png.IsStanceActive);
            Assert.AreEqual(ttg.Cooldown, ttg.CooldownRemaining, 1e-2f);
            sim.ApplyDamage(killTarget3, shiki, png.CounterMinDamage + 25f);
            Assert.IsTrue(png.IsCutsceneStage);
            StepSeconds(sim, 3.00f);
            Assert.IsFalse(killTarget3.IsAlive);
            Assert.AreEqual(0f, ttg.CooldownRemaining, 1e-4f,
                "Lethal Nanaya G on Satsujinki must refund Tohno G cooldown when Tohno G had no CD before cast");

            d.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsFalse(ttg.IsExhausted(sim, shiki));
            enemy.Position = shiki.Position + new Vector2(130f, 0f);
            enemy.Health = enemy.MaxHealth;
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(slots[7], enemy.Id, enemy.Position)),
                "Satsujinki must be able to cast Tohno G in the same round after Nanaya G");
            StepSeconds(sim, 4.50f);
            Assert.IsFalse(ttg.Active);
            Assert.IsTrue(ttg.UsedThisRound);

            // Upgraded Rin Zelretch Sword refreshes both independent G combos and sums both refunded cooldowns.
            var rin = sim.SpawnMaster(shiki, Loadouts.Rin);
            rin.MasterUpgraded = true;
            sim.SyncZelretchSword(rin);
            int zelSlot = shiki.FindItemSlot(ItemId.ZelretchSword);
            Assert.GreaterOrEqual(zelSlot, 0);
            for (int i = 0; i < shiki.Abilities.Count; i++)
                if (shiki.Abilities[i] != ttg && shiki.Abilities[i] != png)
                    shiki.Abilities[i].CooldownRemaining = 0f;
            float sumBeforeRefresh = ttg.CooldownRemaining + png.CooldownRemaining;
            Assert.Greater(ttg.CooldownRemaining, 100f);
            Assert.Greater(png.CooldownRemaining, 100f);
            Assert.IsTrue(sim.Apply(shiki, Order.UseItem(zelSlot)));
            Assert.AreEqual(0f, ttg.CooldownRemaining, 1e-4f);
            Assert.AreEqual(0f, png.CooldownRemaining, 1e-4f);
            Assert.IsFalse(ttg.UsedThisRound);
            Assert.IsFalse(png.UsedThisRound);
            Assert.AreEqual(sumBeforeRefresh, shiki.Inventory[zelSlot].CooldownRemaining, 1e-2f,
                "Upgraded Zelretch Sword must sum both independent Satsujinki G cooldowns");
        }

        [Test]
        public void Satsujinki_MysticEyes_BreaksBarriersWithPerTargetCooldown_AndConvertsInVisionHealingToDeferred()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy1 = sim.Spawn(1, new Vector2(200f, 0f), 3000f, 340f, Loadouts.Vespa);
            var enemy2 = sim.Spawn(1, new Vector2(260f, 0f), 3000f, 340f, Loadouts.Vespa);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var d = TohnoShikiD.Of(shiki);
            var eyes = TohnoShikiCombo.Of(shiki);
            int eyesIdx = SlotIdx(shiki, eyes);

            static MetalBatBarrierModifier GiveBarrier(Simulation s, Unit target, float amount)
            {
                var b = s.ApplyModifier<MetalBatBarrierModifier>(target, target, 10f);
                b.CurrentAmount = amount;
                b.MaxAmount = amount;
                return b;
            }

            // 1. True Tohno with Eyes open must NOT shatter barriers or kill enemy healing.
            d.CompleteEvolution(sim, shiki, TohnoEvolution.TrueTohno);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], shiki.Position))); // F = Eyes in TrueTohno
            StepSeconds(sim, eyes.CastTimeFor(shiki) + 0.08f);
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));

            GiveBarrier(sim, enemy1, 1200f);
            sim.ApplyDamage(shiki, enemy1, 200f);
            Assert.AreEqual(1000f, enemy1.Barrier, 1e-2f, "True Tohno Eyes must not shatter HP barriers");
            Assert.AreEqual(3000f, enemy1.Health, 1e-2f);

            enemy1.Health = 2000f;
            float ttHealed = sim.Heal(enemy1, 250f);
            Assert.AreEqual(250f, ttHealed, 1e-2f, "True Tohno Eyes must not kill enemy healing");
            Assert.AreEqual(2250f, enemy1.Health, 1e-2f);
            eyes.PutGlassesOn(sim, shiki, startCooldown: false, forceUnlock: true);
            eyes.CooldownRemaining = 0f;

            // 2. Satsujinki with Eyes OFF must NOT shatter barriers or kill healing.
            d.CompleteEvolution(sim, shiki, TohnoEvolution.Satsujinki);
            Assert.IsFalse(TohnoShikiCombo.IsActive(shiki));
            enemy1.modifiers.Clear();
            enemy1.Health = 2000f;
            GiveBarrier(sim, enemy1, 1200f);
            sim.ApplyDamage(shiki, enemy1, 200f);
            Assert.AreEqual(1000f, enemy1.Barrier, 1e-2f, "Satsujinki with Eyes off must not shatter barriers");
            Assert.AreEqual(200f, sim.Heal(enemy1, 200f), 1e-2f, "Satsujinki with Eyes off must not intercept healing");

            // 3. Open Satsujinki Mystic Eyes (via Nanaya stance F):
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero))); // swap to Nanaya
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], shiki.Position))); // F = Eyes
            StepSeconds(sim, eyes.CastTimeFor(shiki) + 0.08f);
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));

            // First hit shatters huge barrier regardless of strength and lands full hit on HP.
            enemy1.modifiers.Clear();
            enemy1.Health = 2500f;
            GiveBarrier(sim, enemy1, 1500f);
            sim.Step();
            sim.ApplyDamage(shiki, enemy1, 180f);
            Assert.AreEqual(0f, enemy1.Barrier, 1e-2f, "Satsujinki Eyes must shatter entire barrier on first hit");
            Assert.AreEqual(2320f, enemy1.Health, 1e-2f, "Hit damage must apply to HP after barrier shatters");
            Assert.IsTrue(HasCue(sim, shiki.Id, eyesIdx, TohnoShikiCombo.CueBarrierKill), "Must emit CueBarrierKill");
            Assert.Greater(eyes.BarrierKillCooldownFor(enemy1.Id), eyes.SatsujinkiBarrierKillCooldown * 0.8f);

            // Second barrier on same target during internal CD is NOT shattered.
            GiveBarrier(sim, enemy1, 900f);
            sim.ApplyDamage(shiki, enemy1, 150f);
            Assert.AreEqual(750f, enemy1.Barrier, 1e-2f, "Barrier kill must respect per-target internal CD");
            Assert.AreEqual(2320f, enemy1.Health, 1e-2f);

            // Independent per-target CD: enemy2's barrier shatters immediately.
            enemy2.Health = 2500f;
            GiveBarrier(sim, enemy2, 1400f);
            sim.ApplyDamage(shiki, enemy2, 120f);
            Assert.AreEqual(0f, enemy2.Barrier, 1e-2f, "Per-target barrier-kill CD must not block a different target");
            Assert.AreEqual(2380f, enemy2.Health, 1e-2f);

            // Snapshot round-trip preserves per-target barrier-kill cooldowns.
            var snap = CloneSnapshot(sim);
            var snapEyes = TohnoShikiCombo.Of(snap.GetUnit(shiki.Id));
            Assert.AreEqual(eyes.BarrierKillCooldownFor(enemy1.Id), snapEyes.BarrierKillCooldownFor(enemy1.Id), 1e-3f);
            Assert.AreEqual(eyes.BarrierKillCooldownFor(enemy2.Id), snapEyes.BarrierKillCooldownFor(enemy2.Id), 1e-3f);

            // After internal CD elapses, barrier kill triggers again on enemy1.
            StepSeconds(sim, eyes.SatsujinkiBarrierKillCooldown + 0.10f);
            Assert.AreEqual(0f, eyes.BarrierKillCooldownFor(enemy1.Id), 1e-4f);
            enemy1.modifiers.Clear();
            GiveBarrier(sim, enemy1, 1100f);
            sim.ApplyDamage(shiki, enemy1, 100f);
            Assert.AreEqual(0f, enemy1.Barrier, 1e-2f, "Barrier kill must work again after internal CD expires");

            // 4. Heal & regen conversion inside Satsujinki Mystic Eyes vision circle.
            // Full-HP enemy must not gain phantom deferred wounds.
            enemy2.modifiers.Clear();
            enemy2.Health = enemy2.MaxHealth;
            Assert.AreEqual(0f, sim.Heal(enemy2, 300f), 1e-4f);
            Assert.AreEqual(0f, TohnoDeferredDamageModifier.TotalOn(enemy2, shiki), 1e-4f,
                "Overheal at full HP must not create phantom deferred damage");

            // Wounded enemy inside vision: burst heal -> 0 HP healed, converted to StoredDamage.
            enemy2.Health = 1800f;
            float burstHealed = sim.Heal(enemy2, 320f);
            Assert.AreEqual(0f, burstHealed, 1e-4f, "Burst heal inside Satsujinki Eyes must restore 0 HP");
            Assert.AreEqual(1800f, enemy2.Health, 1e-2f);
            Assert.AreEqual(320f, TohnoDeferredDamageModifier.TotalOn(enemy2, shiki), 1e-2f,
                "Killed burst heal must convert directly into deferred Death-Line damage");

            // Continuous HoT/regen (TeterivBeerModifier) inside vision also converts into deferred damage.
            var beer = sim.ApplyModifier<TeterivBeerModifier>(enemy2, enemy2, 2.0f);
            beer.HealPerSecond = 100f;
            beer.TotalDuration = 2.0f;
            StepSeconds(sim, 1.0f);
            Assert.AreEqual(1800f, enemy2.Health, 1e-2f, "Regen inside Satsujinki Eyes must restore 0 HP");
            Assert.AreEqual(420f, TohnoDeferredDamageModifier.TotalOn(enemy2, shiki), 3.0f,
                "Regen ticks inside Satsujinki Eyes must accumulate into deferred Death-Line damage");

            // TrainingDummy bypassInterceptors path still heals cleanly.
            Assert.Greater(sim.Heal(enemy2, 100f, bypassInterceptors: true), 99f);
            Assert.AreEqual(1900f, enemy2.Health, 1e-2f);

            // Moving enemy outside Satsujinki's vision radius restores normal healing.
            float visR = sim.GetUnitVision(shiki).MaxRadius;
            enemy2.Position = shiki.Position + new Vector2(visR + 250f, 0f);
            float outsideHealed = sim.Heal(enemy2, 150f);
            Assert.AreEqual(150f, outsideHealed, 1e-2f, "Enemy outside Satsujinki vision circle must heal normally");
            Assert.AreEqual(2050f, enemy2.Health, 1e-2f);

            // Round reset clears barrier-kill cooldowns.
            eyes.OnRoundReset(sim, shiki);
            Assert.AreEqual(0f, eyes.BarrierKillCooldownFor(enemy1.Id), 1e-4f);
        }

        [Test]
        public void Satsujinki_BuildingRifts_OnlyFiveSkills_PrivateEyesPassageSnapshotAndRoundReset()
        {
            var nav = CreateThreeBuildingArena();
            var sim = new Simulation { Nav = nav };
            var shiki = SpawnTohno(sim, 0, new Vector2(140f, 0f));
            var enemy = sim.Spawn(1, new Vector2(140f, -420f), 2000f, 340f, Loadouts.Vespa);
            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var d = TohnoShikiD.Of(shiki);
            var eyes = TohnoShikiCombo.Of(shiki);
            var q = TohnoShikiQ.Of(shiki);
            var w = TohnoShikiW.Of(shiki);
            var tSkill = TrueTohnoT.Of(shiki);
            var nq = NanayaQ.Of(shiki);
            var nw = NanayaW.Of(shiki);
            var nq2 = NanayaQ2.Of(shiki);
            var ne = NanayaE.Of(shiki);
            int eyesIdx = SlotIdx(shiki, eyes);
            int tSlot = SlotIdx(shiki, tSkill);

            // East building occupies cols 28..31 (x in [256..512], y in [-128..128], center (384, 0)).
            var eastCenter = new Vector2(384f, 0f);
            Assert.IsFalse(nav.IsWalkablePoint(eastCenter.X, eastCenter.Y), "East building interior must be unwalkable in base nav");

            // 1. Base Tohno with Eyes open must NOT slice buildings on Q dash.
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], shiki.Position)));
            StepSeconds(sim, eyes.CastTime + 0.08f);
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[0], new Vector2(700f, 0f))));
            StepSeconds(sim, 0.55f);
            Assert.AreEqual(0, eyes.BuildingRifts.Count, "Base Tohno must not slice buildings");
            Assert.Less(shiki.Position.X, 260f, "Base Tohno Q must stop at the building wall");

            // 2. True Tohno even WITH Eyes ON must NOT slice buildings (Q, W, or T).
            eyes.PutGlassesOn(sim, shiki, startCooldown: false, forceUnlock: true);
            eyes.CooldownRemaining = 0f;
            q.CooldownRemaining = 0f;
            d.CompleteEvolution(sim, shiki, TohnoEvolution.TrueTohno);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], shiki.Position))); // F = Eyes in TrueTohno
            StepSeconds(sim, eyes.CastTimeFor(shiki) + 0.08f);
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));
            shiki.Position = new Vector2(140f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[0], new Vector2(700f, 0f))));
            StepSeconds(sim, 0.55f);
            Assert.AreEqual(0, eyes.BuildingRifts.Count, "True Tohno Q must not slice buildings");
            shiki.Position = new Vector2(205f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[1], new Vector2(400f, 0f))));
            StepSeconds(sim, 0.65f);
            Assert.AreEqual(0, eyes.BuildingRifts.Count, "True Tohno W must not slice buildings");
            shiki.Position = new Vector2(140f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(tSlot, new Vector2(700f, 0f))));
            StepSeconds(sim, 0.65f);
            Assert.AreEqual(0, eyes.BuildingRifts.Count, "True Tohno T must not slice buildings");

            // 3. Satsujinki with Eyes OFF must NOT slice buildings.
            eyes.PutGlassesOn(sim, shiki, startCooldown: false, forceUnlock: true);
            d.CompleteEvolution(sim, shiki, TohnoEvolution.Satsujinki);
            q.CooldownRemaining = 0f;
            w.CooldownRemaining = 0f;
            tSkill.CooldownRemaining = 0f;
            shiki.Position = new Vector2(140f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[0], new Vector2(700f, 0f))));
            StepSeconds(sim, 0.75f);
            Assert.AreEqual(0, eyes.BuildingRifts.Count, "Satsujinki with Eyes off must not slice buildings");
            Assert.Less(shiki.Position.X, 260f);

            // 4. Satsujinki with Eyes ON: Tohno Q slices East building and blasts straight through to the far side.
            eyes.CooldownRemaining = 0f;
            q.CooldownRemaining = 0f;
            d.CooldownRemaining = 0f;
            shiki.Position = new Vector2(140f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero))); // swap to Nanaya
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], shiki.Position))); // F = Eyes in Nanaya stance
            StepSeconds(sim, eyes.CastTimeFor(shiki) + 0.25f);
            d.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero))); // swap back to Tohno stance
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));

            bool sawRiftCue = false;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[0], new Vector2(720f, 0f))));
            int dashTicks = TestTime.Ticks(0.55f);
            for (int i = 0; i < dashTicks; i++)
            {
                sim.Step();
                if (CountCueThisTick(sim, shiki.Id, eyesIdx, TohnoShikiCombo.CueBuildingRift) > 0)
                    sawRiftCue = true;
            }
            Assert.IsTrue(sawRiftCue, "Slicing a building must emit CueBuildingRift");
            Assert.AreEqual(1, eyes.BuildingRifts.Count, "Satsujinki Tohno Q dash with Eyes must slice East building");
            Assert.Greater(shiki.Position.X, 512f, "Tohno Q dash must slice straight through the building onto the far street");
            Assert.Greater(eyes.BuildingRiftCooldownRemaining, 0f);

            // 5. Private visibility & passage: ONLY Satsujinki with Eyes open can pass/see; enemy is blocked.
            var riftApi = (IBuildingRiftAbility)eyes;
            Assert.IsTrue(riftApi.AreBuildingRiftsVisibleToOwner(shiki));
            Assert.IsTrue(sim.IsPointInTerrainBypass(shiki, eastCenter), "Satsujinki with Eyes open must traverse the cut slit");
            Assert.IsFalse(sim.IsPointInTerrainBypass(enemy, eastCenter), "Enemies must never traverse building rifts");

            Assert.IsTrue(sim.Apply(shiki, Order.Move(new Vector2(140f, 0f))));
            StepSeconds(sim, 1.50f);
            Assert.Less(shiki.Position.X, 240f, "Satsujinki with Eyes open must walk cleanly back through the cut building");

            // 6. Closing Eyes inside the rift safely ejects & hides; re-opening before expiry reveals the rift again.
            shiki.Position = eastCenter;
            shiki.MoveTarget = null;
            eyes.PutGlassesOn(sim, shiki, startCooldown: false, forceUnlock: true);
            Assert.IsFalse(TohnoShikiCombo.IsActive(shiki));
            Assert.IsFalse(riftApi.AreBuildingRiftsVisibleToOwner(shiki), "Rifts must be hidden while Eyes are off");
            Assert.IsFalse(sim.IsPointInTerrainBypass(shiki, eastCenter));
            Assert.IsTrue(nav.IsWalkablePoint(shiki.Position.X, shiki.Position.Y),
                "Closing Eyes inside a building rift must safely settle Satsujinki onto walkable ground");

            eyes.CooldownRemaining = 0f;
            d.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], shiki.Position)));
            StepSeconds(sim, eyes.CastTimeFor(shiki) + 0.25f);
            d.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));
            Assert.AreEqual(1, eyes.BuildingRifts.Count, "Active building rift must stay open until BuildingRiftDuration elapses");
            Assert.IsTrue(riftApi.AreBuildingRiftsVisibleToOwner(shiki));
            Assert.IsTrue(sim.IsPointInTerrainBypass(shiki, eastCenter));

            // 7. Standing inside the rift when BuildingRiftDuration expires closes the rift and safely ejects Satsujinki.
            shiki.Position = eastCenter;
            shiki.MoveTarget = null;
            float remBeforeExpire = eyes.BuildingRifts[0].Remaining;
            Assert.Greater(remBeforeExpire, 0.1f);
            StepSeconds(sim, remBeforeExpire + 0.15f);
            Assert.AreEqual(0, eyes.BuildingRifts.Count, "Building rift must close automatically after BuildingRiftDuration");
            Assert.IsFalse(riftApi.AreBuildingRiftsVisibleToOwner(shiki));
            Assert.IsFalse(sim.IsPointInTerrainBypass(shiki, eastCenter));
            Assert.IsTrue(nav.IsWalkablePoint(shiki.Position.X, shiki.Position.Y),
                "Expiring building rift must safely settle Satsujinki onto walkable ground");

            // 8. Verify exact 5-skill whitelist on Satsujinki:
            //    Allowed: Tohno Q (verified above), Tohno W, Nanaya Q2, Nanaya E, T (TrueTohnoT).
            //    Disallowed: Nanaya Q (Q1).
            void ResetRiftAndCds()
            {
                StepSeconds(sim, 0.35f);
                eyes.OnRoundReset(sim, shiki);
                d.CooldownRemaining = 0f;
                if (!TohnoShikiCombo.IsActive(shiki))
                {
                    if (!TohnoShikiD.IsNanayaStance(shiki))
                        Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
                    eyes.CooldownRemaining = 0f;
                    Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], shiki.Position)));
                    StepSeconds(sim, eyes.CastTimeFor(shiki) + 0.25f);
                }
                d.CooldownRemaining = 0f;
                q.CooldownRemaining = 0f; w.CooldownRemaining = 0f; tSkill.CooldownRemaining = 0f;
                nq.CooldownRemaining = 0f; nw.CooldownRemaining = 0f; nq2.CooldownRemaining = 0f; ne.CooldownRemaining = 0f;
            }

            // 8a. Tohno W slices West building.
            ResetRiftAndCds();
            if (TohnoShikiD.IsNanayaStance(shiki))
                Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            shiki.Position = new Vector2(-330f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[1], new Vector2(-560f, 0f))));
            StepSeconds(sim, 0.25f);
            Assert.AreEqual(1, eyes.BuildingRifts.Count, "Satsujinki Tohno W must slice a building");

            // 8a2. Tohno E run-up dash slices East building while Mystic Eyes are open.
            ResetRiftAndCds();
            if (TohnoShikiD.IsNanayaStance(shiki))
                Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            var te = TohnoShikiE.Of(shiki);
            te.CooldownRemaining = 0f;
            shiki.Position = new Vector2(140f, 0f);
            enemy.Position = new Vector2(580f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(slots[2], enemy.Id, enemy.Position)));
            StepSeconds(sim, 0.55f);
            Assert.AreEqual(1, eyes.BuildingRifts.Count, "Satsujinki Tohno E run-up must slice a building");
            StepSeconds(sim, 1.50f);
            enemy.Position = new Vector2(140f, -420f);
            enemy.Health = enemy.MaxHealth;

            // 8b. Nanaya Q (Q1) must NOT slice East building.
            ResetRiftAndCds();
            if (!TohnoShikiD.IsNanayaStance(shiki))
                Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            shiki.Position = new Vector2(140f, 0f);
            enemy.Position = new Vector2(580f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(slots[0], enemy.Id, enemy.Position)));
            StepSeconds(sim, 0.55f);
            Assert.AreEqual(0, eyes.BuildingRifts.Count, "Nanaya Q (Q1) must NOT slice buildings");
            enemy.Position = new Vector2(140f, -420f);
            nq.OnRoundReset(sim, shiki); // clear PostQWindow so slot E stays NanayaE

            // 8c. Nanaya Q2 (after Nanaya W opens Q2 slot) MUST slice East building.
            ResetRiftAndCds();
            if (!TohnoShikiD.IsNanayaStance(shiki))
                Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            shiki.Position = new Vector2(140f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[1], new Vector2(140f, 400f)))); // Nanaya W opens Q2 window
            StepSeconds(sim, 0.85f);
            Assert.IsInstanceOf<NanayaQ2>(sim.ActiveForm(shiki, slots[0]), "Nanaya W must unlock Q2 on slot Q");
            shiki.Position = new Vector2(140f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[0], new Vector2(720f, 0f))));
            StepSeconds(sim, 0.55f);
            Assert.AreEqual(1, eyes.BuildingRifts.Count, "Satsujinki Nanaya Q2 must slice a building");

            // 8d. Nanaya E MUST slice East building.
            ResetRiftAndCds();
            nq.OnRoundReset(sim, shiki);
            nw.OnRoundReset(sim, shiki);
            if (!TohnoShikiD.IsNanayaStance(shiki))
                Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero)));
            shiki.Position = new Vector2(140f, 0f);
            Assert.IsInstanceOf<NanayaE>(sim.ActiveForm(shiki, slots[2]), "Slot E must be NanayaE");
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[2], new Vector2(720f, 0f))));
            StepSeconds(sim, 0.55f);
            Assert.AreEqual(1, eyes.BuildingRifts.Count, "Satsujinki Nanaya E must slice a building");

            // 8e. T (TrueTohnoT) MUST slice East building + snapshot round-trip + round reset.
            ResetRiftAndCds();
            shiki.Position = new Vector2(140f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(tSlot, new Vector2(720f, 0f))));
            StepSeconds(sim, 0.55f);
            Assert.AreEqual(1, eyes.BuildingRifts.Count, "Satsujinki T must slice a building");

            var snap = CloneSnapshot(sim);
            var snapEyes = TohnoShikiCombo.Of(snap.GetUnit(shiki.Id));
            Assert.AreEqual(1, snapEyes.BuildingRifts.Count, "Building rifts must round-trip in snapshots");
            Assert.AreEqual(eyes.BuildingRifts[0].BuildingId, snapEyes.BuildingRifts[0].BuildingId);
            Assert.AreEqual(eyes.BuildingRifts[0].Duration, snapEyes.BuildingRifts[0].Duration, 1e-3f);
            Assert.AreEqual(eyes.BuildingRifts[0].Age, snapEyes.BuildingRifts[0].Age, 1e-3f);
            Assert.AreEqual(eyes.BuildingRiftCooldownRemaining, snapEyes.BuildingRiftCooldownRemaining, 1e-3f);

            eyes.OnRoundReset(sim, shiki);
            Assert.AreEqual(0, eyes.BuildingRifts.Count, "Round reset must clear sliced building rifts");
            Assert.AreEqual(0f, eyes.BuildingRiftCooldownRemaining, 1e-4f);

            // 8. Border-touching building (whose interior is flood-filled as IsExterior from the outer map edge)
            // must still slice cleanly between two walkable streets and allow both Q-dash and walking through it.
            const int BW = 32, BH = 32;
            const float BCell = 64f, BOx = -BW * 0.5f * BCell, BOy = -BH * 0.5f * BCell;
            var bFlags = new byte[BW * BH];
            var bZones = new byte[BW * BH];
            for (int r = 0; r < BH; r++)
            for (int c = 0; c < BW; c++)
            {
                int idx = r * BW + c;
                bool southBorder = r <= 2;
                bool borderHouse = c >= 14 && c <= 17 && r >= 3 && r <= 6; // touches south map edge at r=2!
                if (southBorder) { bFlags[idx] = 0; bZones[idx] = MapNavGrid.ZoneOutside; }
                else if (borderHouse) { bFlags[idx] = MapNavGrid.NavSightBlocked; bZones[idx] = MapNavGrid.ZoneOutside; }
                else { bFlags[idx] = MapNavGrid.NavWalkable; bZones[idx] = MapNavGrid.ZoneArena; }
            }
            var borderNav = MapNavGrid.Create(BW, BH, BCell, BOx, BOy, BW, BH, BCell, bFlags, bZones, new float[BW * BH]);
            var borderCenter = new Vector2(0f, BOy + 5f * BCell);
            Assert.IsTrue(borderNav.IsExterior(borderCenter.X, borderCenter.Y, MapNavGrid.ZoneArena),
                "Sanity: border-touching building interior must be marked IsExterior by MapNavGrid");

            var bSim = new Simulation { Nav = borderNav };
            var bShiki = SpawnTohno(bSim, 0, new Vector2(-240f, borderCenter.Y));
            TohnoShikiD.Of(bShiki).CompleteEvolution(bSim, bShiki, TohnoEvolution.Satsujinki);
            var bEyes = TohnoShikiCombo.Of(bShiki);
            var bSlots = Loadouts.Slots(Loadouts.TohnoShiki);
            Assert.IsTrue(bSim.Apply(bShiki, Order.Cast(bSlots[3], Vector2.Zero))); // swap to Nanaya
            Assert.IsTrue(bSim.Apply(bShiki, Order.Cast(bSlots[4], bShiki.Position))); // open Eyes
            StepSeconds(bSim, bEyes.CastTimeFor(bShiki) + 0.08f);
            Assert.IsTrue(bSim.Apply(bShiki, Order.Cast(bSlots[3], Vector2.Zero))); // swap back to Tohno
            Assert.IsTrue(TohnoShikiCombo.IsActive(bShiki));

            // Q dash West->East straight through border-touching building.
            Assert.IsTrue(bSim.Apply(bShiki, Order.Cast(bSlots[0], new Vector2(320f, borderCenter.Y))));
            StepSeconds(bSim, 0.55f);
            Assert.AreEqual(1, bEyes.BuildingRifts.Count, "Border-touching building must slice cleanly between walkable streets");
            Assert.Greater(bShiki.Position.X, 140f, "Q dash must blast straight through a border-touching building rift");

            // Walking back East->West through the border-touching building rift also succeeds.
            Assert.IsTrue(bSim.Apply(bShiki, Order.Move(new Vector2(-240f, borderCenter.Y))));
            StepSeconds(bSim, 1.80f);
            Assert.Less(bShiki.Position.X, -140f, "Walking back through a border-touching building rift must not be blocked by IsExterior");
        }

        [Test]
        public void MapBuildings_HollowShellSolidInterior_AndFuyukiKonbiniSatsujinkiSlice()
        {
            // 1. Hollow NavSightBlocked shell around flags==0 interior becomes solid in buildingIdByCell
            // without mutating interior NavSightBlocked flags, while a walkable courtyard inside an O-ring stays exterior.
            const int W = 24, H = 16;
            const float Cell = 64f, Ox = 0f, Oy = 0f;
            var flags = new byte[W * H];
            var zones = new byte[W * H];
            for (int r = 0; r < H; r++)
            for (int c = 0; c < W; c++)
            {
                int idx = r * W + c;
                flags[idx] = MapNavGrid.NavWalkable;
                zones[idx] = MapNavGrid.ZoneArena;

                bool inHollow = c >= 3 && c <= 7 && r >= 4 && r <= 8;
                bool onHollowWall = inHollow && (c == 3 || c == 7 || r == 4 || r == 8);
                if (inHollow)
                {
                    flags[idx] = onHollowWall ? MapNavGrid.NavSightBlocked : (byte)0;
                    zones[idx] = MapNavGrid.ZoneOutside;
                }

                bool inRing = c >= 14 && c <= 19 && r >= 4 && r <= 9;
                bool onRingWall = inRing && (c == 14 || c == 19 || r == 4 || r == 9);
                if (onRingWall)
                {
                    flags[idx] = MapNavGrid.NavSightBlocked;
                    zones[idx] = MapNavGrid.ZoneOutside;
                }
            }

            var nav = MapNavGrid.Create(W, H, Cell, Ox, Oy, W, H, Cell, flags, zones, new float[W * H]);
            int hollowId = nav.GetBuildingIdAtCell(3, 4);
            Assert.GreaterOrEqual(hollowId, 0);
            Assert.AreEqual(hollowId, nav.GetBuildingIdAtCell(5, 6), "Enclosed flags==0 interior must belong to the building footprint");
            Assert.AreEqual(0, nav.Flags[6 * W + 5] & MapNavGrid.NavSightBlocked, "Solid building cache must not alter NavSightBlocked LOS flags");

            int ringId = nav.GetBuildingIdAtCell(14, 4);
            Assert.GreaterOrEqual(ringId, 0);
            Assert.AreEqual(-1, nav.GetBuildingIdAtCell(16, 6), "Walkable courtyard inside O-ring building must remain outside buildingIdByCell");

            // 2. Real baked Fuyuki.nav: o_jp_konbini_18 (-2112, 1408) must be solid and sliceable from South->North
            // as well as all other cardinal street approaches (regression for split-stripe shopfront NavSightBlocked gap).
            var fuyuki = TestData.FuyukiNav();
            fuyuki.CellOf(-2112f, 1408f, out int kc, out int kr);
            int konbiniId = fuyuki.GetBuildingIdAtCell(kc, kr);
            Assert.GreaterOrEqual(konbiniId, 0, "Fuyuki o_jp_konbini_18 center must belong to a solid MapBuildingDef");

            var slots = Loadouts.Slots(Loadouts.TohnoShiki);
            var approaches = new (string label, Vector2 start, Vector2 dir)[]
            {
                ("konbini_18 South->North", new Vector2(-2112f, 1140f), new Vector2(0f, 1f)),
                ("konbini_18 North->South", new Vector2(-2112f, 1620f), new Vector2(0f, -1f)),
                ("konbini_18 West->East",   new Vector2(-2390f, 1408f), new Vector2(1f, 0f)),
                ("konbini_18 East->West",   new Vector2(-1840f, 1408f), new Vector2(-1f, 0f)),
                ("konbini_20 East->West",   new Vector2(3460f, 3008f),  new Vector2(-1f, 0f)),
                ("konbini_38 South->North", new Vector2(-4032f, 1800f), new Vector2(0f, 1f)),
            };

            foreach (var tc in approaches)
            {
                var sim = new Simulation { Nav = fuyuki, Wtf = true };
                var shiki = SpawnTohno(sim, 0, tc.start);
                TohnoShikiD.Of(shiki).CompleteEvolution(sim, shiki, TohnoEvolution.Satsujinki);
                var eyes = TohnoShikiCombo.Of(shiki);
                Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[3], Vector2.Zero))); // swap to Nanaya stance
                Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[4], shiki.Position))); // open Mystic Eyes
                StepSeconds(sim, eyes.CastTimeFor(shiki) + 0.08f);
                Assert.IsTrue(TohnoShikiCombo.IsActive(shiki), tc.label + ": Eyes must be open");

                Assert.IsTrue(sim.Apply(shiki, Order.Cast(slots[2], tc.start + tc.dir * 600f)), tc.label + ": Nanaya E cast");
                StepSeconds(sim, 0.55f);
                Assert.AreEqual(1, eyes.BuildingRifts.Count, tc.label + ": Satsujinki Nanaya E must slice konbini");
                float progress = Vector2.Dot(shiki.Position - tc.start, tc.dir);
                Assert.Greater(progress, 380f, tc.label + ": Satsujinki must dash clean through the sliced konbini");
            }
        }
    }
}
