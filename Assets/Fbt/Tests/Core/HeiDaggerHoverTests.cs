using System;
using System.IO;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class HeiDaggerHoverTests
    {
        [OneTimeSetUp]
        public static void LoadData() => TestData.EnsureNpcLoaded();

        static void Run(Simulation sim, double seconds)
        {
            int ticks = TestTime.Ticks(seconds);
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        static MapNavGrid CreateOpenArenaGrid(MapPropDef[] props = null)
        {
            const int w = 64, h = 64;
            const float cell = 64f;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[w * h];
            for (int i = 0; i < w * h; i++)
            {
                flags[i] = MapNavGrid.NavWalkable;
                zones[i] = MapNavGrid.ZoneArena;
            }
            var grid = MapNavGrid.Create(w, h, cell, -2048f, -2048f, w, h, cell, flags, zones, heights);
            if (props != null) grid.SetProps(props);
            return grid;
        }

        static byte[] Snapshot(Simulation sim)
        {
            using var ms = new MemoryStream();
            using var w = new BinaryWriter(ms);
            sim.WriteState(w);
            return ms.ToArray();
        }

        static void Restore(Simulation sim, byte[] data)
        {
            using var ms = new MemoryStream(data);
            using var r = new BinaryReader(ms);
            sim.ReadState(r);
        }

        [Test]
        public void YellowR_WithoutRed1_WalksInto450RangeAndCastsLockedStorm()
        {
            var sim = new Simulation(isAuthority: true, nav: CreateOpenArenaGrid());
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var foe = sim.Spawn(1, new Vector2(780f, 0f), 3000f, 300f, Loadouts.Proto);
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.PhantomStorm));

            var r = HeiR.Of(hei);
            int rIdx = hei.Abilities.ToList().IndexOf(r);
            Assert.AreEqual(0f, r.OptionalUnitTargetRangeFor(hei), 1e-3f, "Yellow R must accept clicks beyond 450 u so Simulation can walk Hei in");
            Assert.AreEqual(450f, r.UnitCastRangeFor(hei), 1e-3f);

            // Click enemy at 780 u (> 450 u): must queue PendingCast and walk Hei east instead of casting AoE R in place.
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, foe.Id, foe.Position)));
            Assert.IsTrue(hei.HasPendingCast, "Out-of-range Yellow R click must queue PendingCast walk-in");
            Assert.IsNull(hei.Casting, "Hei must NOT immediately cast stationary R at 780 u");
            Assert.IsTrue(hei.MoveTarget.HasValue);

            // Step until Hei closes within 450 u (~330 u at 330 u/s ≈ 1.0 s).
            bool startedCast = false;
            float distAtCastStart = 0f;
            int maxTicks = TestTime.Ticks(2.0);
            for (int t = 0; t < maxTicks; t++)
            {
                sim.Step();
                if (hei.Casting == r)
                {
                    startedCast = true;
                    distAtCastStart = Vector2.Distance(hei.Position, foe.Position);
                    break;
                }
            }
            Assert.IsTrue(startedCast, "Hei must automatically start casting Yellow R upon reaching 450 u");
            Assert.LessOrEqual(distAtCastStart, 455f, "Yellow R must begin once inside 450 u cast range");
            Assert.IsFalse(hei.HasPendingCast);
            Assert.AreEqual(HeiTalents.PhantomStormCastTime, hei.CastRemaining, 0.05f);

            // Complete 0.8 s cast -> must lock storm onto foe.
            Run(sim, 0.85);
            Assert.IsTrue(r.Vanished);
            Assert.AreEqual(foe.Id, r.LockedTargetId, "Auto-walked Yellow R must lock onto the clicked enemy");
        }

        [Test]
        public void DaggerThrow_PreservesMoveAndPendingCast_AndMoveDoesNotCancelThrow()
        {
            var sim = new Simulation(isAuthority: true, nav: CreateOpenArenaGrid());
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var net = HeiDaggerNetwork.Of(hei);
            Assert.AreEqual(HeiTalents.DaggerBaseMaxCharges, net.Charges);

            // 1) Start walking east, then A-click north-east to throw a dagger: MoveTarget must NOT be cleared!
            Assert.IsTrue(sim.Apply(hei, Order.Move(new Vector2(900f, 0f))));
            Run(sim, 0.15);
            float xBeforeThrow = hei.Position.X;
            Assert.IsTrue(hei.MoveTarget.HasValue);

            Assert.IsTrue(sim.Apply(hei, Order.AttackMove(new Vector2(220f, 260f))));
            Assert.IsTrue(net.PendingGroundThrow, "A-click must arm dagger throw");
            Assert.IsTrue(hei.MoveTarget.HasValue, "Throwing a dagger must NOT cancel active MoveTarget");

            // 2) Issue another Move order mid-windup: must NOT cancel PendingGroundThrow!
            Run(sim, 0.05);
            Assert.IsTrue(sim.Apply(hei, Order.Move(new Vector2(950f, 40f))));
            Assert.IsTrue(net.PendingGroundThrow, "New Move order must NOT cancel pending dagger throw");

            // 3) Finish windup + flight -> dagger plants AND Hei kept moving east the whole time.
            Run(sim, 0.45);
            Assert.AreEqual(HeiTalents.DaggerBaseMaxCharges - 1, net.Charges);
            Assert.AreEqual(1, net.Daggers.Count, "Dagger must launch and plant while Hei keeps walking");
            Assert.Greater(hei.Position.X, xBeforeThrow + 120f, "Hei must continue walking smoothly through the throw");

            // 4) PendingCast (walking in for Yellow R) is ALSO preserved when throwing a dagger on the move.
            var foe = sim.Spawn(1, new Vector2(1200f, 0f), 3000f, 300f, Loadouts.Proto);
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.PhantomStorm));
            int rIdx = hei.Abilities.ToList().IndexOf(HeiR.Of(hei));

            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, foe.Id, foe.Position)));
            Assert.IsTrue(hei.HasPendingCast);
            Assert.IsTrue(sim.Apply(hei, Order.AttackMove(new Vector2(400f, -220f))));
            Assert.IsTrue(net.PendingGroundThrow);
            Assert.IsTrue(hei.HasPendingCast, "Throwing a dagger must NOT clear PendingCast");
        }

        [Test]
        public void DaggerNetwork_SurgesHei_WithoutDamageOrBreakingInvis()
        {
            var sim = new Simulation(isAuthority: true, nav: CreateOpenArenaGrid());
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var net = HeiDaggerNetwork.Of(hei);
            int netIdx = hei.Abilities.ToList().IndexOf(net);

            // Plant two linked daggers at (260, -180) and (260, +180) so their electric wire crosses (260, 0).
            Assert.IsTrue(sim.Apply(hei, Order.AttackMove(new Vector2(260f, -180f))));
            Run(sim, 0.65);
            Assert.IsTrue(sim.Apply(hei, Order.AttackMove(new Vector2(260f, 180f))));
            Run(sim, 0.65);
            Assert.AreEqual(2, net.Daggers.Count);

            // Grant invisibility and walk Hei straight across the wire at (260, 0).
            sim.ApplyModifier<InvisibleModifier>(hei, hei, 5.0f, isDirect: true);
            float hpBefore = hei.Health;
            Assert.IsTrue(sim.Apply(hei, Order.Move(new Vector2(450f, 0f))));

            bool sawSurgeCue = false;
            HeiShadowExitHasteModifier surge = null;
            int maxTicks = TestTime.Ticks(1.5);
            for (int t = 0; t < maxTicks; t++)
            {
                sim.Step();
                for (int e = 0; e < sim.Events.Count; e++)
                {
                    var ev = sim.Events[e];
                    if (ev.Kind == SimEventKind.AbilityCue && ev.UnitId == hei.Id
                        && ev.AbilityIndex == netIdx && ev.SecondaryId == HeiDaggerNetwork.CueDaggerSelfSurge)
                        sawSurgeCue = true;
                }
                surge = hei.Modifiers.OfType<HeiShadowExitHasteModifier>().FirstOrDefault();
                if (surge != null) break;
            }

            Assert.IsNotNull(surge, "Crossing own dagger wire must grant Hei the electric surge haste modifier");
            Assert.AreEqual(HeiShadowExitHasteModifier.SourceElectricSurge, surge.SourceKind);
            Assert.AreEqual(HeiTalents.ElectricPropSurgeMoveSpeed, surge.MoveSpeedAbsolute, 1e-3f);
            Assert.AreEqual(HeiTalents.ElectricPropSurgeDuration, surge.TotalDuration, 1e-3f);
            Assert.IsTrue(sawSurgeCue, "Dagger self-surge must emit CueDaggerSelfSurge");
            Assert.AreEqual(hpBefore, hei.Health, 1e-3f, "Own dagger network must never damage Hei");
            Assert.IsFalse(hei.IsStunned, "Own dagger network must never stun Hei");
            Assert.IsTrue(hei.IsInvisible, "Dagger network self-surge must preserve invisibility");
        }

        [Test]
        public void HeiQ_HooksPlantedDagger_Q2LaunchesToHover_AndHeiWGrapplesOpenAirDagger()
        {
            var nav = CreateOpenArenaGrid();
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var q = HeiQ.Of(hei);
            var w = HeiW.Of(hei);
            var net = HeiDaggerNetwork.Of(hei);
            int qIdx = hei.Abilities.ToList().IndexOf(q);
            int wIdx = hei.Abilities.ToList().IndexOf(w);

            // Confirm open arena has ZERO walls or props so W fails before any floating dagger exists.
            Assert.IsFalse(sim.Apply(hei, Order.Cast(wIdx, new Vector2(460f, 0f))),
                "In a completely empty open arena, W must have no anchor before a dagger is launched");

            // 1) Plant a dagger at (260, 0).
            Assert.IsTrue(sim.Apply(hei, Order.AttackMove(new Vector2(260f, 0f))));
            Run(sim, 0.55);
            Assert.AreEqual(1, net.Daggers.Count);
            int daggerSeq = net.Daggers[0].Seq;

            // 2) Cast Q1 through the planted dagger -> immediately lifts dagger into air hover AND opens Q2 recast to move it!
            Assert.IsTrue(q.TargetsProps);
            Assert.IsTrue(sim.Apply(hei, Order.Cast(qIdx, new Vector2(400f, 0f))));
            Run(sim, 0.30);
            Assert.IsTrue(q.HasActiveDaggerTether, "Q1 must snag Hei's planted dagger");
            Assert.AreEqual(daggerSeq, q.TetheredDaggerSeq);
            Assert.AreSame(q.Recast, sim.ActiveForm(hei, qIdx));
            Assert.IsTrue(net.Daggers[0].IsAirborneAnchor, "Q1 hit on dagger must immediately lift it into air hover without needing Q2");
            Assert.Greater(net.Daggers[0].Height, 80f, "Q1-lifted dagger must already be rising/hovering in the air");

            // 3) Cast Q2 toward (480, 0) -> repositions the already-lifted dagger across the air to (480, 0) + CueDaggerAirLaunch!
            bool sawLaunchCue = false;
            bool sawHoverCue = false;
            int netIdx = hei.Abilities.ToList().IndexOf(net);
            Assert.IsTrue(sim.Apply(hei, Order.Cast(qIdx, new Vector2(480f, 0f))));

            // Wait through Q2 0.10 s cast + first half of ballistic climb.
            int climbTicks = TestTime.Ticks(0.22);
            for (int t = 0; t < climbTicks; t++)
            {
                sim.Step();
                for (int e = 0; e < sim.Events.Count; e++)
                {
                    var ev = sim.Events[e];
                    if (ev.Kind == SimEventKind.AbilityCue && ev.UnitId == hei.Id && ev.AbilityIndex == qIdx && ev.SecondaryId == HeiQ.CueDaggerAirLaunch)
                        sawLaunchCue = true;
                    if (ev.Kind == SimEventKind.AbilityCue && ev.UnitId == hei.Id && ev.AbilityIndex == netIdx && ev.SecondaryId == HeiDaggerNetwork.CueDaggerAirHover)
                        sawHoverCue = true;
                }
            }
            Assert.IsTrue(sawLaunchCue, "Q2 dagger launch must emit CueDaggerAirLaunch");
            Assert.IsFalse(q.HasActiveDaggerTether, "Q2 launch must clear dagger tether");
            Assert.AreEqual(1, net.Daggers.Count);
            Assert.Greater(net.Daggers[0].Height, 80f, "Launched dagger must climb into the air");
            Assert.IsTrue(net.Daggers[0].IsAirborneAnchor);

            // Snapshot round-trip mid-launch.
            var midLaunchSnap = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false, nav: nav);
            Restore(mirror, midLaunchSnap);
            var mirrorDagger = HeiDaggerNetwork.Of(mirror.GetUnit(hei.Id)).Daggers[0];
            Assert.AreEqual(net.Daggers[0].Height, mirrorDagger.Height, 1e-3f);
            Assert.AreEqual(net.Daggers[0].LaunchDuration, mirrorDagger.LaunchDuration, 1e-3f);

            // Finish climb -> reaches hover lock at 380 u for 3.2 s + CueDaggerAirHover.
            int settleTicks = TestTime.Ticks(0.40);
            for (int t = 0; t < settleTicks; t++)
            {
                sim.Step();
                for (int e = 0; e < sim.Events.Count; e++)
                {
                    var ev = sim.Events[e];
                    if (ev.Kind == SimEventKind.AbilityCue && ev.UnitId == hei.Id && ev.AbilityIndex == netIdx && ev.SecondaryId == HeiDaggerNetwork.CueDaggerAirHover)
                        sawHoverCue = true;
                }
            }
            Assert.IsTrue(sawHoverCue, "Reaching hover apex must emit CueDaggerAirHover");
            var hovered = net.Daggers[0];
            Assert.AreEqual(480f, hovered.Position.X, 2f);
            Assert.AreEqual(HeiTalents.DaggerAirHoverHeight, hovered.Height, 1e-2f);
            Assert.Greater(hovered.HoverRemaining, 2.5f);

            // Snapshot round-trip while hovering.
            Restore(mirror, Snapshot(sim));
            var mirrorHover = HeiDaggerNetwork.Of(mirror.GetUnit(hei.Id)).Daggers[0];
            Assert.AreEqual(hovered.Height, mirrorHover.Height, 1e-3f);
            Assert.AreEqual(hovered.HoverRemaining, mirrorHover.HoverRemaining, 1e-3f);

            // 4) Priority air anchor API reports the floating dagger, W has 1700 range, and grappling a dagger costs 0 W charges!
            Assert.AreEqual(1700f, w.MaxRange, 1e-3f, "HeiW MaxRange must be increased to 1700");
            Span<Vector3> anchors = stackalloc Vector3[4];
            int anchorCount = w.GetPriorityAirAnchors(sim, hei, anchors);
            Assert.AreEqual(1, anchorCount);
            Assert.AreEqual(480f, anchors[0].X, 2f);
            Assert.AreEqual(HeiTalents.DaggerAirHoverHeight, anchors[0].Z, 1e-2f);

            int chargesBefore = w.Charges;
            Assert.AreEqual(1, chargesBefore);
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(wIdx, new Vector2(480f, 0f), HeiTalents.DaggerAirHoverHeight)),
                "HeiW must grapple directly onto the hovering airborne dagger with zero buildings nearby");
            Assert.AreEqual(chargesBefore, w.Charges, "Grappling onto a hovering dagger must NOT spend a W charge");
            float maxHeight = 0f;
            bool sawAirborneFlight = false;
            int flightTicks = TestTime.Ticks(0.75);
            for (int t = 0; t < flightTicks; t++)
            {
                sim.Step();
                float h = sim.UnitHeight(hei);
                if (h > maxHeight) maxHeight = h;
                if (w.IsAirborne && h > 80f)
                {
                    sawAirborneFlight = true;
                    Assert.IsFalse(w.IsGroundPulling, "380 u hovering dagger must NOT trigger low-anchor ground pull");
                }
            }
            Assert.IsTrue(sawAirborneFlight, "Grappling onto the 380 u hovering dagger must launch Hei into full 3D airborne flight");
            Assert.Greater(maxHeight, 120f, "Hei must gain real altitude swinging toward the floating dagger");
            Assert.AreEqual(chargesBefore, w.Charges, "W charge must remain unspent throughout air-dagger flight");

            // 5) After hover expires (~3.2 s + fall), dagger falls smoothly back to ground Height == 0.
            Run(sim, 4.0);
            Assert.AreEqual(1, net.Daggers.Count, "Dagger must survive hover + fall cleanly");
            Assert.AreEqual(0f, net.Daggers[0].Height, 1e-3f, "Dagger must settle back onto the ground after hover ends");
            Assert.IsFalse(net.Daggers[0].IsAirborneAnchor);
        }

        [Test]
        public void HeiW_AtZeroCharges_CanStillGrappleHoveringDaggerForFree_ButRejectsWalls()
        {
            const int gw = 64, gh = 64;
            const float cell = 64f;
            var flags = new byte[gw * gh];
            var zones = new byte[gw * gh];
            var heights = new float[gw * gh];
            for (int y = 0; y < gh; y++)
            {
                for (int x = 0; x < gw; x++)
                {
                    float wx = -2048f + (x + 0.5f) * cell;
                    float wy = -2048f + (y + 0.5f) * cell;
                    bool wall = wx >= 384f && wx <= 576f && wy >= -256f && wy <= 256f;
                    flags[y * gw + x] = wall ? MapNavGrid.NavSightBlocked : MapNavGrid.NavWalkable;
                    zones[y * gw + x] = MapNavGrid.ZoneArena;
                }
            }
            var nav = MapNavGrid.Create(gw, gh, cell, -2048f, -2048f, gw, gh, cell, flags, zones, heights);
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var q = HeiQ.Of(hei);
            var w = HeiW.Of(hei);
            int qIdx = hei.Abilities.ToList().IndexOf(q);
            int wIdx = hei.Abilities.ToList().IndexOf(w);

            // Spend the single base W charge grappling the east wall, then settle back to idle at 0 charges.
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(wIdx, new Vector2(384f, 0f), 320f)));
            Run(sim, 2.2);
            Assert.AreEqual(0, w.Charges);
            Assert.IsTrue(w.OnlyPriorityAirAnchors(sim, hei));
            hei.Position = new Vector2(-120f, 0f);
            Assert.IsFalse(sim.Apply(hei, Order.CastVector(wIdx, new Vector2(384f, 0f), 320f)),
                "At 0 W charges, grappling a normal wall must be rejected");

            // Plant dagger, hook with Q1, launch with Q2 to (-120, 420) hover.
            Assert.IsTrue(sim.Apply(hei, Order.AttackMove(new Vector2(-120f, 220f))));
            Run(sim, 0.55);
            Assert.IsTrue(sim.Apply(hei, Order.Cast(qIdx, new Vector2(-120f, 260f))));
            Run(sim, 0.30);
            Assert.IsTrue(q.HasActiveDaggerTether);
            Assert.IsTrue(sim.Apply(hei, Order.Cast(qIdx, new Vector2(-120f, 440f))));
            Run(sim, 0.45);

            Assert.IsTrue(w.CanUseInCurrentState(sim, hei), "Hovering dagger in range must allow free W even at 0 charges");
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(wIdx, new Vector2(-120f, 440f), HeiTalents.DaggerAirHoverHeight)),
                "W at 0 charges must grapple directly onto the hovering dagger");
            Run(sim, 0.45);
            Assert.IsTrue(w.IsAirborne);
            Assert.AreEqual(0, w.Charges);
        }

        [Test]
        public void HeiQ_RightClickToggle_IgnoresStreetProps_ButStillHooksPlantedDaggers()
        {
            var nav = CreateOpenArenaGrid();
            nav.SetProps(new[] { new MapPropDef(0, MapPropKind.StreetLamp, new Vector2(180f, 0f), 0f, 0f, 26f, 26f, 26f, 340f) });
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var q = HeiQ.Of(hei);
            var net = HeiDaggerNetwork.Of(hei);
            int qIdx = hei.Abilities.ToList().IndexOf(q);

            // Plant a dagger behind the StreetLamp at (340, 0).
            Assert.IsTrue(sim.Apply(hei, Order.AttackMove(new Vector2(340f, 0f))));
            Run(sim, 0.55);
            Assert.AreEqual(1, net.Daggers.Count);
            int daggerSeq = net.Daggers[0].Seq;

            // Toggle Q to Heroes + Daggers mode (TargetsProps == false -> ignores StreetLamp, still hooks planted dagger!).
            Assert.IsTrue(sim.ToggleAbilityMode(hei, qIdx));
            Assert.IsFalse(q.TargetsProps);

            Assert.IsTrue(sim.Apply(hei, Order.Cast(qIdx, new Vector2(460f, 0f))));
            Run(sim, 0.35);
            Assert.IsFalse(q.HasActivePropTether, "RMB-toggled Q must pass right past the StreetLamp");
            Assert.IsTrue(q.HasActiveDaggerTether, "RMB-toggled Q must STILL hook Hei's planted dagger");
            Assert.AreEqual(daggerSeq, q.TetheredDaggerSeq);
        }

        [Test]
        public void HeiF_ConsumingPlantedDagger_ExtendsRange25Percent_AndDeals25PercentMoreDamage()
        {
            // 1) Baseline F cast at 860 u (beyond base 760 u range) misses; baseline F at 500 u deals normal damage.
            var nav = CreateOpenArenaGrid();
            var simBase = new Simulation(isAuthority: true, nav: nav);
            var heiBase = simBase.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var foeBase = simBase.Spawn(1, new Vector2(500f, 0f), 4000f, 300f, Loadouts.Proto);
            int fBaseIdx = heiBase.Abilities.ToList().IndexOf(HeiF.Of(heiBase));
            Assert.IsTrue(simBase.Apply(heiBase, Order.Cast(fBaseIdx, foeBase.Position)));
            Run(simBase, 1.4);
            float baseDamage = 4000f - foeBase.Health;
            Assert.Greater(baseDamage, 100f);

            var simMiss = new Simulation(isAuthority: true, nav: nav);
            var heiMiss = simMiss.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var foeMiss = simMiss.Spawn(1, new Vector2(880f, 0f), 4000f, 300f, Loadouts.Proto);
            int fMissIdx = heiMiss.Abilities.ToList().IndexOf(HeiF.Of(heiMiss));
            Assert.IsTrue(simMiss.Apply(heiMiss, Order.Cast(fMissIdx, foeMiss.Position)));
            Run(simMiss, 1.2);
            Assert.AreEqual(4000f, foeMiss.Health, 1e-2f, "Without eating a dagger, base 760 u F must NOT reach 880 u");

            // 2) With a planted dagger at (320, 0), F eats it -> extends range +25% (950 u), hits foe at 880 u, deals +25% damage!
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var foe = sim.Spawn(1, new Vector2(880f, 0f), 4000f, 300f, Loadouts.Proto);
            var f = HeiF.Of(hei);
            var net = HeiDaggerNetwork.Of(hei);
            int fIdx = hei.Abilities.ToList().IndexOf(f);
            int netIdx = hei.Abilities.ToList().IndexOf(net);

            Assert.IsTrue(sim.Apply(hei, Order.AttackMove(new Vector2(320f, 0f))));
            Run(sim, 0.55);
            Assert.AreEqual(1, net.Daggers.Count);

            bool sawConsumeCue = false;
            bool verifiedWeaveSnapshot = false;
            Assert.IsTrue(sim.Apply(hei, Order.Cast(fIdx, foe.Position)));
            for (int t = 0; t < TestTime.Ticks(1.6); t++)
            {
                sim.Step();
                for (int e = 0; e < sim.Events.Count; e++)
                {
                    var ev = sim.Events[e];
                    if (ev.Tick == sim.Tick && ev.Kind == SimEventKind.AbilityCue && ev.UnitId == hei.Id
                        && ev.AbilityIndex == netIdx && ev.SecondaryId == HeiDaggerNetwork.CueDaggerConsume)
                        sawConsumeCue = true;
                }
                if (f.Weaving && !verifiedWeaveSnapshot)
                {
                    Assert.IsTrue(f.WeaveDaggerBoosted);
                    var mirror = new Simulation(isAuthority: false, nav: nav);
                    Restore(mirror, Snapshot(sim));
                    Assert.IsTrue(HeiF.Of(mirror.GetUnit(hei.Id)).WeaveDaggerBoosted);
                    verifiedWeaveSnapshot = true;
                }
            }

            Assert.IsTrue(sawConsumeCue, "F passing over Hei's dagger must consume it and emit CueDaggerConsume");
            Assert.AreEqual(0, net.Daggers.Count, "Consumed dagger must be removed from the ground");
            Assert.IsTrue(verifiedWeaveSnapshot, "Extended F must hit enemy at 880 u and start boosted weave");
            float boostedDamage = 4000f - foe.Health;
            Assert.AreEqual(baseDamage * 1.25f, boostedDamage, 1.5f, "Dagger-fed F must deal +25% total damage");
        }

        [Test]
        public void HeiT_ConsumingPlantedDagger_ExtendsLunge50Percent_AndDeals25PercentMoreDamage()
        {
            var nav = CreateOpenArenaGrid();
            // 1) Baseline T lunge (420 u) misses foe at 590 u; hits foe at 340 u for baseline damage.
            var simBase = new Simulation(isAuthority: true, nav: nav);
            var heiBase = simBase.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var foeBase = simBase.Spawn(1, new Vector2(340f, 0f), 4000f, 300f, Loadouts.Proto);
            int tBaseIdx = heiBase.Abilities.ToList().IndexOf(HeiT.Of(heiBase));
            Assert.IsTrue(simBase.Apply(heiBase, Order.Cast(tBaseIdx, foeBase.Position)));
            Run(simBase, 1.0);
            float baseDamage = 4000f - foeBase.Health;
            Assert.Greater(baseDamage, 150f);

            var simMiss = new Simulation(isAuthority: true, nav: nav);
            var heiMiss = simMiss.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var foeMiss = simMiss.Spawn(1, new Vector2(590f, 0f), 4000f, 300f, Loadouts.Proto);
            int tMissIdx = heiMiss.Abilities.ToList().IndexOf(HeiT.Of(heiMiss));
            Assert.IsTrue(simMiss.Apply(heiMiss, Order.Cast(tMissIdx, foeMiss.Position)));
            Run(simMiss, 1.0);
            Assert.AreEqual(4000f, foeMiss.Health, 1e-2f, "Without eating a dagger, 420 u T lunge must NOT reach 590 u");

            // 2) With a planted dagger at (240, 0), T eats it -> extends lunge +50% (630 u), grabs foe at 590 u, deals +25% damage!
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var foe = sim.Spawn(1, new Vector2(590f, 0f), 4000f, 300f, Loadouts.Proto);
            var tAb = HeiT.Of(hei);
            var net = HeiDaggerNetwork.Of(hei);
            int tIdx = hei.Abilities.ToList().IndexOf(tAb);
            int netIdx = hei.Abilities.ToList().IndexOf(net);

            Assert.IsTrue(sim.Apply(hei, Order.AttackMove(new Vector2(240f, 0f))));
            Run(sim, 0.55);
            Assert.AreEqual(1, net.Daggers.Count);

            bool sawConsumeCue = false;
            bool verifiedHoldSnapshot = false;
            Assert.IsTrue(sim.Apply(hei, Order.Cast(tIdx, foe.Position)));
            for (int tick = 0; tick < TestTime.Ticks(1.2); tick++)
            {
                sim.Step();
                for (int e = 0; e < sim.Events.Count; e++)
                {
                    var ev = sim.Events[e];
                    if (ev.Tick == sim.Tick && ev.Kind == SimEventKind.AbilityCue && ev.UnitId == hei.Id
                        && ev.AbilityIndex == netIdx && ev.SecondaryId == HeiDaggerNetwork.CueDaggerConsume)
                        sawConsumeCue = true;
                }
                if (tAb.Holding && !verifiedHoldSnapshot)
                {
                    Assert.IsTrue(tAb.DaggerBoosted);
                    var mirror = new Simulation(isAuthority: false, nav: nav);
                    Restore(mirror, Snapshot(sim));
                    Assert.IsTrue(HeiT.Of(mirror.GetUnit(hei.Id)).DaggerBoosted);
                    verifiedHoldSnapshot = true;
                }
            }

            Assert.IsTrue(sawConsumeCue, "T lunge over Hei's dagger must consume it and emit CueDaggerConsume");
            Assert.AreEqual(0, net.Daggers.Count, "Consumed dagger must be removed");
            Assert.IsTrue(verifiedHoldSnapshot, "Extended 630 u T lunge must grab enemy at 590 u and round-trip DaggerBoosted");
            float boostedDamage = 4000f - foe.Health;
            Assert.Greater(boostedDamage, baseDamage * 1.24f, "Dagger-fed T must deal at least +25% total damage");
        }

        [Test]
        public void ElectricSurge_ExtendsActiveEAmbushInvisibilityAndSecondDash_WithIcdCapAndSnapshotSync()
        {
            var props = new[]
            {
                new MapPropDef(0, MapPropKind.StreetLamp, new Vector2(980f, 0f), 0f, 0f, 48f, 48f, 48f, 390f),
            };
            var nav = CreateOpenArenaGrid(props);
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.ShadowDouble));

            var e = HeiE.Of(hei);
            int eIdx = hei.Abilities.ToList().IndexOf(e);

            // Plant a dagger near the far lamp so both prop & dagger shock sources overlap well outside the 520 u E dash.
            hei.Position = new Vector2(520f, 0f);
            Assert.IsTrue(sim.Apply(hei, Order.AttackMove(new Vector2(920f, 0f))));
            Run(sim, 0.45);
            Assert.AreEqual(1, HeiDaggerNetwork.Of(hei).Daggers.Count);

            // Cast E from (0, 0) east (dash lands at ~520 u, well short of lamp at 980 u & dagger at 920 u).
            hei.Position = Vector2.Zero;
            Assert.IsTrue(sim.Apply(hei, Order.Cast(eIdx, new Vector2(460f, 0f))));
            Run(sim, 0.45);
            Assert.IsNull(hei.Dash);

            var ambush = HeiAmbushModifier.Of(hei);
            var invis = hei.Modifiers.OfType<InvisibleModifier>().FirstOrDefault();
            Assert.IsNotNull(ambush);
            Assert.IsNotNull(invis);
            Assert.IsTrue(e.HasSecondDash);
            Assert.AreEqual(HeiTalents.ElectricPropSurgeExtendEMaxTotal, e.AmbushExtendBudget, 1e-3f);

            float ambushBefore = ambush.Remaining;
            float invisBefore = invis.Remaining;
            float secondBefore = e.SecondDashRemaining;

            // Step into the planted dagger + lamp under E -> electrifies lamp AND surges Hei once (+1.0 s, NOT +2.0 s double-proc!).
            hei.Position = new Vector2(940f, 0f);
            Run(sim, 0.10);

            Assert.IsTrue(sim.IsPropElectrified(0), "Running under E next to StreetLamp with ShadowDouble must electrify it");
            Assert.Greater(ambush.Remaining, ambushBefore + 0.75f, "Electric surge must extend active HeiAmbushModifier by ~1.0 s");
            Assert.Less(ambush.Remaining, ambushBefore + 1.15f, "Simultaneous prop + dagger shock must NOT double-extend E within ICD");
            Assert.Greater(invis.Remaining, invisBefore + 0.75f, "Electric surge must extend active E invisibility by ~1.0 s");
            Assert.Greater(e.SecondDashRemaining, secondBefore + 0.75f, "Electric surge must also extend 2nd E dash window by ~1.0 s");
            Assert.AreEqual(HeiTalents.ElectricPropSurgeExtendEMaxTotal - HeiTalents.ElectricPropSurgeExtendEDuration,
                e.AmbushExtendBudget, 1e-3f);

            // Snapshot round-trip preserves E extension budget/cooldown cleanly!
            var mirror = new Simulation(isAuthority: false, nav: nav);
            var snap = Snapshot(sim);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            var mirrorE = HeiE.Of(mirror.GetUnit(hei.Id));
            Assert.AreEqual(e.AmbushExtendBudget, mirrorE.AmbushExtendBudget, 1e-4f);
            Assert.AreEqual(e.AmbushExtendCooldown, mirrorE.AmbushExtendCooldown, 1e-4f);

            // Standing by the dagger & lamp exhausts the +4.0 s per-E extension cap rather than granting infinite stealth.
            Run(sim, 5.5);
            Assert.AreEqual(0f, e.AmbushExtendBudget, 1e-3f, "Extension budget must cap at +4.0 s per E cast");

            Run(sim, 4.5);
            Assert.IsNull(HeiAmbushModifier.Of(hei), "E ambush must eventually expire after exhausting extension budget");
            Assert.IsFalse(e.HasSnapshotState, "Idle HeiE must have HasSnapshotState == false after E expires");
        }

        [Test]
        public void HeiF_ConsumingMultipleDaggersIncludingNearTip_RefreshesFlightDurationAndDistance()
        {
            var nav = CreateOpenArenaGrid();
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var foe = sim.Spawn(1, new Vector2(1380f, 0f), 4000f, 300f, Loadouts.Proto);
            var f = HeiF.Of(hei);
            var net = HeiDaggerNetwork.Of(hei);
            int fIdx = hei.Abilities.ToList().IndexOf(f);

            // Place 2 daggers along F's path: one at 460 u and one near F's 760 u base tip (720 u).
            Assert.IsTrue(sim.Apply(hei, Order.AttackMove(new Vector2(460f, 0f))));
            Run(sim, 0.60);
            Assert.IsTrue(sim.Apply(hei, Order.AttackMove(new Vector2(720f, 0f))));
            Run(sim, 0.60);
            Assert.AreEqual(2, net.Daggers.Count);

            hei.Position = Vector2.Zero;
            float baseRange = f.EffectiveRange(hei);
            float baseDur = baseRange / f.EffectiveSpeed(hei) + 0.1f;

            Assert.IsTrue(sim.Apply(hei, Order.Cast(fIdx, foe.Position)));
            float maxObservedDur = 0f;
            float maxObservedDist = 0f;
            for (int t = 0; t < TestTime.Ticks(1.5); t++)
            {
                sim.Step();
                var proj = sim.ProjectileOf(hei, f);
                if (proj != null)
                {
                    if (proj.Duration > maxObservedDur) maxObservedDur = proj.Duration;
                    if (proj.Distance > maxObservedDist) maxObservedDist = proj.Distance;
                }
            }

            Assert.AreEqual(0, net.Daggers.Count, "F flying through a trail of two daggers must pick up BOTH daggers");
            Assert.Greater(maxObservedDur, baseDur + 0.25f, "Refreshing flight along both daggers must extend F projectile duration");
            Assert.AreEqual(720f + baseRange, maxObservedDist, 35f,
                "Second dagger at 720 u must refresh remaining F range to full baseRange from 720 u (~1480 u)");
            Assert.Less(foe.Health, 4000f, "Chained-trail F must reach and strike the enemy at 1380 u");
        }

        [Test]
        public void HeiQ_ExtendedRangeOnAirborneDagger_HitsDaggerWithoutHittingFarEnemy_AndAirWDaggerHasPlus20PctRange()
        {
            var nav = CreateOpenArenaGrid();
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var q = HeiQ.Of(hei);
            var net = HeiDaggerNetwork.Of(hei);
            int qIdx = hei.Abilities.ToList().IndexOf(q);

            // Plant a dagger at (1500, 0) and lift it into the air with Q1 from nearby (before spawning farEnemy).
            hei.Position = new Vector2(1250f, 0f);
            Assert.IsTrue(sim.Apply(hei, Order.AttackMove(new Vector2(1500f, 0f))));
            Run(sim, 0.50);
            Assert.AreEqual(1, net.Daggers.Count);
            Assert.AreEqual(1500f, net.Daggers[0].Position.X, 15f);
            int airSeq = net.Daggers[0].Seq;

            Assert.IsTrue(sim.Apply(hei, Order.Cast(qIdx, new Vector2(1500f, 0f))));
            Run(sim, 0.45);
            Assert.IsTrue(net.Daggers[0].IsAirborneAnchor, "Q1 must lift the dagger straight into hover");
            q.ClearTether(sim, hei);
            q.CooldownRemaining = 0f;

            // Now spawn farEnemy at (1300, 0) (> 1150 u normal Q1 range, 200 u away from the 1500 u dagger)
            // and cast Q1 from (0, 0) onto the airborne dagger at (1500, 0).
            var farEnemy = sim.Spawn(1, new Vector2(1300f, 0f), 3000f, 300f, Loadouts.Proto);
            hei.Position = Vector2.Zero;
            float foeHpBefore = farEnemy.Health;
            Assert.IsTrue(sim.Apply(hei, Order.Cast(qIdx, new Vector2(1500f, 0f))));
            Run(sim, 0.65);

            Assert.AreEqual(foeHpBefore, farEnemy.Health, 1e-3f, "Extended Q1 beyond 1150 u must NOT damage enemies past normal range");
            Assert.IsTrue(q.HasActiveDaggerTether, "Clicking Q on an airborne dagger at 1500 u must hook it at extended range");
            Assert.AreEqual(airSeq, q.TetheredDaggerSeq);
            Assert.AreEqual(HeiTalents.DaggerAirMoveMaxRange, q.Recast.RangeHintFor(hei), 1e-3f);

            // Now test airborne W single dagger throw +55% range (760 -> 1178 u base).
            var w = HeiW.Of(hei);
            int wIdx = hei.Abilities.ToList().IndexOf(w);
            hei.Position = new Vector2(1000f, 0f);
            Assert.IsTrue(sim.Apply(hei, Order.Cast(wIdx, new Vector2(1500f, 0f))));
            for (int t = 0; t < TestTime.Ticks(0.6); t++)
            {
                sim.Step();
                if (w.IsAirborne && sim.UnitHeight(hei) > 40f) break;
            }
            Assert.IsTrue(w.IsAirborne);
            Assert.AreEqual(net.EffectiveRange(hei) * HeiTalents.DaggerAirThrowRangeMultiplier, net.GroundAttackRange(hei), 1e-2f,
                "Airborne W GroundAttackRange must apply DaggerAirThrowRangeMultiplier (+55% over ground range)");

            Vector2 throwOrigin = hei.Position;
            Vector2 farAim = throwOrigin + new Vector2(0f, 1500f);
            Assert.IsTrue(sim.Apply(hei, Order.AttackMove(farAim)));
            Run(sim, 0.55);
            Assert.AreEqual(2, net.Daggers.Count, "Airborne W A+LMB must throw and plant a dagger");
            float thrownDist = Vector2.Distance(throwOrigin, net.Daggers[1].Position);
            Assert.Greater(thrownDist, net.EffectiveRange(hei) + 380f,
                "Airborne W dagger throw must travel ~+55% farther (1178 u) than grounded 760 u cap");
        }

        [Test]
        public void HeiW_TakingEnemyDamageMidFlight_InterruptsIntoStunFall_RoundTripsSnapshot_AndHeiIsPlayable()
        {
            Assert.IsTrue(Loadouts.PlayableHeroes.Contains(Loadouts.Hei), "Hei must be in Loadouts.PlayableHeroes");
            Assert.IsFalse(Loadouts.IsSandboxOnly(Loadouts.Hei), "Hei must no longer be sandbox-only");

            var nav = CreateOpenArenaGrid();
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var foe = sim.Spawn(1, new Vector2(400f, 300f), 3000f, 300f, Loadouts.Proto);
            var q = HeiQ.Of(hei);
            var w = HeiW.Of(hei);
            int qIdx = hei.Abilities.ToList().IndexOf(q);
            int wIdx = hei.Abilities.ToList().IndexOf(w);

            // Plant & Q1-lift a dagger at (650, 0) so Hei can swing airborne in open arena.
            Assert.IsTrue(sim.Apply(hei, Order.AttackMove(new Vector2(650f, 0f))));
            Run(sim, 0.55);
            Assert.IsTrue(sim.Apply(hei, Order.Cast(qIdx, new Vector2(650f, 0f))));
            Run(sim, 0.45);
            q.ClearTether(sim, hei);

            Assert.IsTrue(sim.Apply(hei, Order.Cast(wIdx, new Vector2(650f, 0f))));
            for (int t = 0; t < TestTime.Ticks(0.7); t++)
            {
                sim.Step();
                if (w.State == HeiGrappleState.Pulling && sim.UnitHeight(hei) > 90f) break;
            }
            Assert.AreEqual(HeiGrappleState.Pulling, w.State);
            float heightBeforeHit = sim.UnitHeight(hei);
            Assert.Greater(heightBeforeHit, 90f);

            // Enemy deals damage while Hei is airborne in W -> wire breaks, enters StunFall, Hei is stunned & falls smoothly!
            sim.ApplyDamage(foe, hei, 120f, isDirect: true);
            Assert.AreEqual(HeiGrappleState.StunFall, w.State, "Damage during airborne W must interrupt into StunFall");
            Assert.IsFalse(w.IsWireAttached, "Wire must detach immediately on W damage interrupt");
            Assert.IsTrue(hei.IsStunned, "Hei must be stunned when knocked out of W");
            Assert.Greater(sim.UnitHeight(hei), 80f, "Hei must fall smoothly from current height rather than snapping to ground");

            // Snapshot round-trip during StunFall succeeds cleanly!
            var mirror = new Simulation(isAuthority: false, nav: nav);
            var snap = Snapshot(sim);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            Assert.AreEqual(HeiGrappleState.StunFall, HeiW.Of(mirror.GetUnit(hei.Id)).State);

            // Gravity drops Hei cleanly onto the ground, ending StunFall cleanly.
            Run(sim, 0.80);
            Assert.AreEqual(HeiGrappleState.Idle, w.State, "StunFall must settle cleanly back to Idle on touchdown");
            Assert.AreEqual(0f, sim.UnitHeight(hei), 1e-2f);
        }

        [Test]
        public void HeiR_BasicDispel_CancelsTargetedYellowR_AndActiveRed1ShadowBurst_WithoutBreakingIdleShadowOrGroundR()
        {
            var nav = CreateOpenArenaGrid();
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var foe = sim.Spawn(1, new Vector2(260f, 0f), 4000f, 320f, Loadouts.Proto);
            var r = HeiR.Of(hei);
            int rIdx = hei.Abilities.ToList().IndexOf(r);

            // 1) Non-targeted ground R: basic dispel on nearby enemy must NOT cancel ground AoE R.
            Assert.IsTrue(sim.Apply(hei, Order.Cast(rIdx, hei.Position)));
            Run(sim, 1.08);
            Assert.IsTrue(r.Vanished);
            Assert.AreEqual(-1, r.LockedTargetId);
            sim.Dispel(foe, strong: false, buffs: false, debuffs: true);
            Assert.IsTrue(r.Vanished, "Basic dispel must NOT cancel non-targeted ground AoE R");
            Run(sim, 2.0);
            Assert.IsFalse(r.Vanished);

            // 2) Yellow 3 targeted R: basic dispel on locked target immediately cancels Vanished & remaining strikes!
            HeiDaggerNetwork.Of(hei).OnRoundReset(sim, hei);
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.PhantomStorm));
            r.CooldownRemaining = 0f;
            foe.Health = foe.MaxHealth;
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, foe.Id, foe.Position)));
            Run(sim, 0.90); // past 0.8s cast + first strike
            Assert.IsTrue(r.Vanished);
            Assert.AreEqual(foe.Id, r.LockedTargetId);
            int strikesBefore = r.StrikesFired;
            float hpBeforeDispel = foe.Health;
            sim.Dispel(foe, strong: false, buffs: false, debuffs: true);
            Assert.IsFalse(r.Vanished, "Basic dispel on locked target must immediately cancel targeted Yellow 3 R");
            Assert.IsFalse(hei.IsHiddenFromMap, "Hei must immediately reappear when targeted R is dispelled");
            Assert.Less(strikesBefore, r.StrikeCount, "Dispel must interrupt before all strikes finish");
            Run(sim, 1.50);
            Assert.AreEqual(hpBeforeDispel, foe.Health, 1e-2f, "Dispelled targeted R must deal zero further strike or finisher damage");
            Assert.IsFalse(foe.IsStunned, "Dispelled targeted R must not fire the finisher stun");

            // 3) Red 1 ShadowActive (not striking yet) survives basic dispel, while ShadowBursting (striking) is cancelled by basic dispel!
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.ShadowInfiltration));
            r.CooldownRemaining = 0f;
            foe.Position = new Vector2(1800f, 0f);
            hei.Position = new Vector2(-1200f, 0f);
            sim.Spawn(0, new Vector2(1000f, 0f), 2000f, 300f, Loadouts.Proto); // ally spots foe (800 u) while Hei stays unseen in fog
            Assert.IsFalse(sim.IsVisibleToAnyEnemy(hei));
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, foe.Id, foe.Position)));
            Run(sim, 0.62);
            Assert.IsTrue(r.ShadowActive, "Hei must be hidden inside enemy shadow");

            sim.Dispel(foe, strong: false, buffs: false, debuffs: true);
            Assert.IsTrue(r.ShadowActive, "Basic dispel must NOT break Red 1 ShadowActive before Hei starts striking");

            // Trigger Red 1 exit strikes (ShadowBursting) -> basic dispel immediately cancels burst & prevents 100% of accumulated damage!
            foe.Health = foe.MaxHealth;
            Assert.IsTrue(sim.Apply(hei, Order.Cast(rIdx, foe.Position + new Vector2(-300f, 0f))));
            Assert.IsTrue(r.ShadowBursting);
            Run(sim, 0.25); // burst strikes fire visually and accumulate hits without dealing HP damage yet
            Assert.GreaterOrEqual(r.StrikesFired, 1, "Red 1 burst must fire at least one strike before dispel");
            Assert.AreEqual(foe.MaxHealth, foe.Health, 1e-2f, "Red 1 burst strikes must NOT deal HP damage before shadow exit");
            sim.Dispel(foe, strong: false, buffs: false, debuffs: true);
            Assert.IsFalse(r.ShadowBursting, "Basic dispel while Red 1 is striking must immediately cancel ShadowBursting");
            Assert.IsFalse(hei.IsHiddenFromMap, "Hei must emerge on the map immediately when Red 1 burst is dispelled");
            Assert.IsNull(hei.Dash, "Dispelled Red 1 burst must NOT trigger the explosive exit dash");
            Assert.IsNull(HeiShadowExitHasteModifier.Of(hei), "Dispelled Red 1 burst must NOT grant exit 700 MS haste");
            Run(sim, 1.20);
            Assert.AreEqual(foe.MaxHealth, foe.Health, 1e-2f, "Dispelled Red 1 burst must prevent 100% of accumulated strike and exit damage");
        }

        [Test]
        public void HeiCombo_ElectrifiedProp_AppliesHeavySlowWithoutStun_AndRoundTripsSnapshot()
        {
            var nav = CreateOpenArenaGrid();
            nav.SetProps(new[]
            {
                new MapPropDef(0, MapPropKind.StreetLamp, new Vector2(400f, 0f), 0f, 0f, 48f, 48f, 48f, 390f),
            });
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, new Vector2(-400f, 0f), 2000f, 330f, Loadouts.Hei);
            var foe = sim.Spawn(1, new Vector2(460f, 0f), 2000f, 300f, Loadouts.Proto);
            Assert.IsTrue(sim.GiveHeroRelic(hei));

            var combo = HeiCombo.Of(hei);
            Assert.AreEqual(900f, combo.EnemyVisionCap, 1e-3f);
            Assert.AreEqual(0f, combo.PropShockStun, 1e-3f);
            Assert.AreEqual(80f, combo.PropShockSlowPercent, 1e-3f);
            Assert.AreEqual(0.85f, combo.PropShockSlowDuration, 1e-3f);

            int gIdx = hei.Abilities.ToList().IndexOf(combo);
            Assert.IsTrue(sim.Apply(hei, Order.Cast(gIdx, Vector2.Zero)));
            Run(sim, 0.50);

            Assert.IsFalse(foe.IsStunned, "G blackout electrified prop must NOT micro-stun");
            var slow = HeiComboPropSlowModifier.Of(foe);
            Assert.IsNotNull(slow, "G blackout electrified prop must apply HeiComboPropSlowModifier");
            Assert.AreEqual(80f, slow.SlowPercent, 1e-3f);
            Assert.AreEqual(60f, foe.CurrentMoveSpeed, 1e-2f, "80% slow must drop 300 MS down to 60 MS");

            var mirror = new Simulation(isAuthority: false, nav: nav);
            var snap = Snapshot(sim);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            var mirroredSlow = HeiComboPropSlowModifier.Of(mirror.GetUnit(foe.Id));
            Assert.IsNotNull(mirroredSlow);
            Assert.AreEqual(80f, mirroredSlow.SlowPercent, 1e-3f);

            sim.Dispel(foe, strong: false, buffs: false, debuffs: true);
            Assert.IsNull(HeiComboPropSlowModifier.Of(foe), "G prop slow debuff must be dispellable by basic dispel");
        }
    }
}
