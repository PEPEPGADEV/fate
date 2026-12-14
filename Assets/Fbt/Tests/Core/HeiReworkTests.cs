using System.IO;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class HeiReworkTests
    {
        [OneTimeSetUp]
        public static void LoadData() => TestData.EnsureNpcLoaded();

        static void Run(Simulation sim, double seconds)
        {
            for (int i = TestTime.Ticks(seconds); i > 0; i--)
                sim.Step();
        }

        static byte[] Snapshot(Simulation sim)
        {
            using var ms = new MemoryStream();
            using var w = new BinaryWriter(ms);
            sim.WriteState(w);
            return ms.ToArray();
        }

        static void Restore(Simulation sim, byte[] bytes)
        {
            using var ms = new MemoryStream(bytes);
            using var r = new BinaryReader(ms);
            sim.ReadState(r);
        }

        static MapNavGrid CreateGrid(bool addWall = false, MapPropDef[] props = null)
        {
            const int w = 64, h = 64;
            const float cell = 64f;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[w * h];
            for (int y = 0; y < h; y++)
            {
                float wy = -2048f + (y + 0.5f) * cell;
                for (int x = 0; x < w; x++)
                {
                    float wx = -2048f + (x + 0.5f) * cell;
                    bool wall = addWall && wx >= 128f && wx <= 320f && wy >= -512f && wy <= 512f;
                    flags[y * w + x] = wall ? MapNavGrid.NavSightBlocked : MapNavGrid.NavWalkable;
                    zones[y * w + x] = MapNavGrid.ZoneArena;
                }
            }
            var grid = MapNavGrid.Create(w, h, cell, -2048f, -2048f, w, h, cell, flags, zones, heights);
            if (props != null) grid.SetProps(props);
            return grid;
        }

        [Test]
        public void Q_PassesThroughSolidBuildingWall_AndHas10sCooldown()
        {
            var nav = CreateGrid(addWall: true);
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, new Vector2(-120f, 0f), 2000f, 330f, Loadouts.Hei);
            var foe = sim.Spawn(1, new Vector2(520f, 0f), 3000f, 300f, Loadouts.Proto);
            var q = HeiQ.Of(hei);

            Assert.AreEqual(10.0f, q.Cooldown, 1e-3f, "Q base cooldown must be 10 s");
            Assert.IsFalse(nav.TraceDashSegment(hei.Position, foe.Position, out _), "solid building wall must sit between Hei and foe");

            Assert.IsTrue(sim.Apply(hei, Order.Cast(0, foe.Position)));
            Run(sim, 0.25);
            Assert.AreEqual(10.0f, q.CooldownRemaining, 0.15f, "Q must enter 10 s cooldown on execute");
            Run(sim, 0.30);

            Assert.Less(foe.Health, 3000f, "Q cable must pass straight through the solid building wall and hit enemy behind it");
            Assert.IsTrue(q.HasActiveUnitTether, "Q passing through wall must tether enemy");
            Assert.AreEqual(foe.Id, q.TetheredTargetId);
        }

        [Test]
        public void Yellow1_ShadowDouble_GrantsTwoQCharges_DamageAndTetherBuff_WithSnapshotRoundTrip()
        {
            // 1) Baseline Q hit + shock damage & 3.0 s tether duration without ShadowDouble.
            var simBase = new Simulation(isAuthority: true, nav: CreateGrid());
            var heiBase = simBase.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var foeBase = simBase.Spawn(1, new Vector2(450f, 0f), 4000f, 300f, Loadouts.Proto);
            var qBase = HeiQ.Of(heiBase);
            Assert.AreEqual(1, qBase.EffectiveMaxCharges(heiBase));
            Assert.AreEqual((0, 0), qBase.SlotCounter(heiBase));
            Assert.IsFalse(qBase.HasSnapshotState, "idle Q without ShadowDouble must keep HasSnapshotState == false");

            Assert.IsTrue(simBase.Apply(heiBase, Order.Cast(0, foeBase.Position)));
            Run(simBase, 1.25); // hit + all 3 shock ticks
            float baseDamage = 4000f - foeBase.Health;
            Assert.Greater(baseDamage, 100f);

            // 2) Cast Q on cooldown, then unlock Yellow 1 ShadowDouble mid-CD -> immediate +1 charge & CD migrates to ChargeRestoreRemaining.
            var sim = new Simulation(isAuthority: true, nav: CreateGrid());
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var foe = sim.Spawn(1, new Vector2(450f, 0f), 4000f, 300f, Loadouts.Proto);
            var q = HeiQ.Of(hei);

            Assert.IsTrue(sim.Apply(hei, Order.Cast(0, new Vector2(0f, 600f)))); // miss north to put Q on 10 s CD
            Run(sim, 0.35);
            Assert.Greater(q.CooldownRemaining, 9.0f);

            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.ShadowDouble));
            Assert.AreEqual(2, q.EffectiveMaxCharges(hei));
            Assert.AreEqual(1, q.Charges, "unlocking ShadowDouble while Q is on CD must immediately grant +1 usable charge");
            Assert.AreEqual(0f, q.CooldownRemaining, 1e-4f, "running Q CD must convert into ChargeRestoreRemaining");
            Assert.Greater(q.ChargeRestoreRemaining, 9.0f);
            Assert.AreEqual((1, 2), q.SlotCounter(hei));
            Assert.AreEqual(4.0f, q.EffectiveTetherDuration(hei), 1e-3f);
            Assert.AreEqual(qBase.Recast.RawPullDamage(heiBase) * HeiTalents.ShadowDoubleQDamageMult, q.Recast.RawPullDamage(hei), 1e-2f);

            // Snapshot round-trip preserves 2-charge Q state identically.
            var mirror = new Simulation(isAuthority: false, nav: CreateGrid());
            var snap = Snapshot(sim);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            var mq = HeiQ.Of(mirror.GetUnit(hei.Id));
            Assert.AreEqual(q.Charges, mq.Charges);
            Assert.AreEqual(q.ChargeRestoreRemaining, mq.ChargeRestoreRemaining, 1e-4f);

            // Wait for charge restore to tick back to 2/2, then cast Q at foe and verify +25% damage & 4.0 s tether.
            Run(sim, 10.0);
            Assert.AreEqual(2, q.Charges);
            Assert.AreEqual(0f, q.ChargeRestoreRemaining, 1e-4f);

            Assert.IsTrue(sim.Apply(hei, Order.Cast(0, foe.Position)));
            Run(sim, 1.25);
            Assert.AreEqual(1, q.Charges, "casting Q with 2 charges must spend 1 charge and leave 1 ready");
            Assert.Greater(q.ChargeRestoreRemaining, 8.0f);
            float buffedDamage = 4000f - foe.Health;
            Assert.AreEqual(baseDamage * HeiTalents.ShadowDoubleQDamageMult, buffedDamage, 1.5f,
                "ShadowDouble must buff Q hit + shock tick damage by +25%");

            // Tether must remain active past base 3.0 s (up to 4.0 s) and expire cleanly past 4.0 s.
            Run(sim, 2.30); // ~3.25 s after hit (> 3.0 s base, < 4.0 s buffed)
            Assert.IsTrue(q.HasActiveUnitTether, "ShadowDouble Q tether must last 4.0 s (+1.0 s over 3.0 s base)");
            Run(sim, 1.00);
            Assert.IsFalse(q.HasActiveUnitTether, "ShadowDouble Q tether must expire after 4.0 s");
        }

        [Test]
        public void W_Red2DamageDoubled_AndSSSlamTripled_Red2BystanderDoesNotExceedPrimary()
        {
            var nav = CreateGrid(addWall: true);

            // 1) Normal SS slam deals exact 3.45 x AGI magical damage.
            var simSlam = new Simulation(isAuthority: true, nav: nav);
            var heiSlam = simSlam.Spawn(0, new Vector2(-420f, 0f), 2000f, 330f, Loadouts.Hei);
            var victimSlam = simSlam.Spawn(1, new Vector2(-120f, 0f), 4000f, 300f, Loadouts.Proto);
            var wSlam = HeiW.Of(heiSlam);
            Assert.AreEqual(3.45f, wSlam.SlamDamageAgiMult, 1e-4f, "SS slam multiplier must be tripled (3.45)");

            Assert.IsTrue(simSlam.Apply(heiSlam, Order.CastVector(1, new Vector2(192f, 0f), 320f)));
            for (int t = 0; t < TestTime.Ticks(0.8) && heiSlam.Position.X < -160f; t++)
                simSlam.Step();
            Assert.IsTrue(wSlam.IsAirborne);
            Assert.IsTrue(simSlam.Apply(heiSlam, Order.Stop()));
            Assert.IsTrue(simSlam.Apply(heiSlam, Order.Stop()));
            Run(simSlam, 0.55);

            float expectedSS = simSlam.EstimateHitDamage(heiSlam, victimSlam, heiSlam.Agility * 3.45f, magical: true);
            Assert.AreEqual(expectedSS, 4000f - victimSlam.Health, 1.5f, "normal SS slam must deal 3.45 x AGI");

            // 2) Red 2 SkyReaper deals 4 * 0.94 + 1.96 AGI to primary victim, and 1.96 AGI (<= primary slam!) to bystander.
            var simRed2 = new Simulation(isAuthority: true, nav: nav);
            var hei = simRed2.Spawn(0, new Vector2(-420f, 0f), 2000f, 330f, Loadouts.Hei);
            var primary = simRed2.Spawn(1, new Vector2(-120f, 0f), 4000f, 300f, Loadouts.Proto);
            var bystander = simRed2.Spawn(1, new Vector2(-120f, 2000f), 4000f, 300f, Loadouts.Proto);
            Assert.IsTrue(simRed2.AddTalentCurrency(hei, TalentTier.Red, 1));
            Assert.IsTrue(simRed2.UnlockTalent(hei, HeiTalents.SkyReaper));
            var w = HeiW.Of(hei);

            Assert.AreEqual(0.94f, HeiTalents.SkyReaperSlashAgiMult, 1e-4f);
            Assert.AreEqual(1.96f, HeiTalents.SkyReaperSlamVictimAgiMult, 1e-4f);

            Assert.IsTrue(simRed2.Apply(hei, Order.CastVector(1, new Vector2(192f, 0f), 280f)));
            bool movedBystander = false;
            for (int t = 0; t < TestTime.Ticks(2.8); t++)
            {
                simRed2.Step();
                if (!movedBystander && w.State == HeiGrappleState.AirSlamDive)
                {
                    bystander.Position = w.AirComboTargetXY + new Vector2(0f, 120f);
                    movedBystander = true;
                }
                if (movedBystander && w.State == HeiGrappleState.Idle) break;
            }
            Assert.IsTrue(movedBystander);

            float expectedSlash = simRed2.EstimateHitDamage(hei, primary, hei.Agility * 0.94f, magical: true);
            float expectedPrimarySlam = simRed2.EstimateHitDamage(hei, primary, hei.Agility * 1.96f, magical: true);
            float expectedBystanderSlam = simRed2.EstimateHitDamage(hei, bystander, hei.Agility * 1.96f, magical: true);
            Assert.AreEqual(expectedSlash * 4f + expectedPrimarySlam, 4000f - primary.Health, 2.0f,
                "Red 2 SkyReaper primary victim must take doubled 4 x 0.94 + 1.96 AGI damage");
            Assert.AreEqual(expectedBystanderSlam, 4000f - bystander.Health, 1.5f,
                "Red 2 slam bystander must take 1.96 x AGI, never exceeding primary victim's slam damage");
        }

        [Test]
        public void W_ResolveFallbackAnchor_PicksHighestElevationAnchorWithinSearchRadius()
        {
            var props = new[]
            {
                new MapPropDef(0, MapPropKind.Bench, new Vector2(400f, 0f), 0f, 0f, 68f, 68f, 68f, 78f),
                new MapPropDef(1, MapPropKind.StreetLamp, new Vector2(510f, 0f), 0f, 0f, 48f, 48f, 48f, 390f),
                new MapPropDef(2, MapPropKind.StreetLamp, new Vector2(540f, 600f), 0f, 0f, 48f, 48f, 48f, 390f),
                new MapPropDef(3, MapPropKind.StreetLamp, new Vector2(640f, 600f), 0f, 0f, 48f, 48f, 48f, 390f),
                new MapPropDef(4, MapPropKind.Bench, new Vector2(64f, 0f), 0f, 0f, 68f, 68f, 68f, 78f),
            };
            var nav = CreateGrid(addWall: true, props: props); // wall starts at x = 128
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, new Vector2(-200f, 0f), 2000f, 330f, Loadouts.Hei);
            var w = HeiW.Of(hei);

            // 1) Click right on Bench #0 (78 u) with taller StreetLamp #1 (390 u) 110 u away (inside 160 u search radius) -> picks StreetLamp!
            Assert.IsTrue(w.ResolveFallbackAnchor(sim, hei, new Vector2(400f, 0f), out var xy1, out float z1));
            Assert.AreEqual(510f, xy1.X, 1e-2f, "must pick higher-elevation StreetLamp over closer low Bench");
            Assert.AreEqual(390f, z1, 1e-2f);

            // 2) Click right on Bench #4 at (64, 0) (78 u) with solid building wall at x >= 128 (~320 u) within 160 u -> picks wall!
            Assert.IsTrue(w.ResolveFallbackAnchor(sim, hei, new Vector2(64f, 0f), out _, out float z2));
            Assert.GreaterOrEqual(z2, 319f, "must pick higher-elevation building wall (320 u) over closer Bench (78 u)");

            // 3) Equal elevation tie-break: two StreetLamps (390 u each) at (540, 600) and (640, 600); click at (560, 600) picks closer (540, 600)!
            Assert.IsTrue(w.ResolveFallbackAnchor(sim, hei, new Vector2(560f, 600f), out var xy3, out float z3));
            Assert.AreEqual(540f, xy3.X, 1e-2f, "equal-elevation anchors must tie-break by closest horizontal distance");
            Assert.AreEqual(390f, z3, 1e-2f);
        }

        [Test]
        public void F_And_T_ChainMultipleTrailDaggers_DoNotStackPiledDaggers_AndCapDamageBoostToOneDagger()
        {
            var nav = CreateGrid();

            // Helper: plant a dagger precisely at targetX by moving Hei within throw range.
            static void PlantAt(Simulation sim, Unit hei, HeiDaggerNetwork net, float x)
            {
                var prevPos = hei.Position;
                hei.Position = new Vector2(x - 180f, 0f);
                net.RefillCharges(hei);
                Assert.IsTrue(sim.Apply(hei, Order.AttackMove(new Vector2(x, 0f))));
                Run(sim, 0.45);
                hei.Position = prevPos;
            }

            // 1) Baseline 1-dagger T damage (1 dagger at 200 u, foe at 450 u) vs 3-dagger trail T (350, 700, 1050 u -> foe at 1380 u).
            var simT1 = new Simulation(isAuthority: true, nav: nav);
            var heiT1 = simT1.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var foeT1 = simT1.Spawn(1, new Vector2(450f, 0f), 4000f, 300f, Loadouts.Proto);
            var t1 = HeiT.Of(heiT1);
            int t1Idx = heiT1.Abilities.ToList().IndexOf(t1);
            PlantAt(simT1, heiT1, HeiDaggerNetwork.Of(heiT1), 200f);
            Assert.IsTrue(simT1.Apply(heiT1, Order.Cast(t1Idx, foeT1.Position)));
            Run(simT1, 1.00);
            float oneDaggerTDamage = 4000f - foeT1.Health;
            Assert.Greater(oneDaggerTDamage, 200f);

            var simTTrail = new Simulation(isAuthority: true, nav: nav);
            var heiTT = simTTrail.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var foeTT = simTTrail.Spawn(1, new Vector2(1380f, 0f), 4000f, 300f, Loadouts.Proto);
            var tTrail = HeiT.Of(heiTT);
            var netTT = HeiDaggerNetwork.Of(heiTT);
            int tTrailIdx = heiTT.Abilities.ToList().IndexOf(tTrail);
            PlantAt(simTTrail, heiTT, netTT, 350f);
            PlantAt(simTTrail, heiTT, netTT, 700f);
            PlantAt(simTTrail, heiTT, netTT, 1050f);
            Assert.AreEqual(3, netTT.Daggers.Count);

            Assert.IsTrue(simTTrail.Apply(heiTT, Order.Cast(tTrailIdx, foeTT.Position)));
            Run(simTTrail, 1.40);
            Assert.AreEqual(0, netTT.Daggers.Count, "T dashing along a 3-dagger trail must pick up ALL 3 daggers");
            float threeDaggerTDamage = 4000f - foeTT.Health;
            Assert.AreEqual(oneDaggerTDamage, threeDaggerTDamage, 1.5f,
                "Picking up 3 daggers on T must still buff damage strictly ONCE (+25%), never stacking");

            // 2) Anti-exploit: piling 3 daggers in ONE spot at 200 u must NOT stack T range past 200 + 420 = 620 u!
            var simTPile = new Simulation(isAuthority: true, nav: nav);
            var heiTP = simTPile.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var foeTP = simTPile.Spawn(1, new Vector2(820f, 0f), 4000f, 300f, Loadouts.Proto);
            var netTP = HeiDaggerNetwork.Of(heiTP);
            int tPileIdx = heiTP.Abilities.ToList().IndexOf(HeiT.Of(heiTP));
            PlantAt(simTPile, heiTP, netTP, 200f);
            PlantAt(simTPile, heiTP, netTP, 200f);
            PlantAt(simTPile, heiTP, netTP, 200f);
            Assert.AreEqual(3, netTP.Daggers.Count);

            Assert.IsTrue(simTPile.Apply(heiTP, Order.Cast(tPileIdx, foeTP.Position)));
            Run(simTPile, 0.80);
            Assert.AreEqual(0, netTP.Daggers.Count, "T passing over a pile of 3 daggers picks them all up");
            Assert.AreEqual(620f, heiTP.Position.X, 25f, "3 piled daggers at 200 u must refresh T once to ~620 u, never stacking");
            Assert.AreEqual(4000f, foeTP.Health, 1e-2f, "Piled daggers at 200 u must NOT allow T to reach foe at 820 u");

            // 3) Tip pickup for T: a dagger at 480 u (past 420 u base end, within 105 u hit radius) must refresh T before Arrived ends it!
            var simTTip = new Simulation(isAuthority: true, nav: nav);
            var heiTTip = simTTip.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var netTTip = HeiDaggerNetwork.Of(heiTTip);
            int tTipIdx = heiTTip.Abilities.ToList().IndexOf(HeiT.Of(heiTTip));
            PlantAt(simTTip, heiTTip, netTTip, 480f);
            Assert.IsTrue(simTTip.Apply(heiTTip, Order.Cast(tTipIdx, new Vector2(900f, 0f))));
            Run(simTTip, 0.80);
            Assert.AreEqual(0, netTTip.Daggers.Count, "T reaching 420 u tip must consume dagger at 480 u before finishing");
            Assert.AreEqual(900f, heiTTip.Position.X, 25f, "Tip dagger at 480 u must refresh T to ~900 u");

            // 4) Baseline 1-dagger F damage vs 3-dagger trail F (600, 1200, 1800 -> foe at 2350 u) & piled-dagger anti-exploit (3 at 200 u -> cannot reach 1150 u).
            var simF1 = new Simulation(isAuthority: true, nav: nav);
            var heiF1 = simF1.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var foeF1 = simF1.Spawn(1, new Vector2(520f, 0f), 4000f, 300f, Loadouts.Proto);
            int f1Idx = heiF1.Abilities.ToList().IndexOf(HeiF.Of(heiF1));
            PlantAt(simF1, heiF1, HeiDaggerNetwork.Of(heiF1), 240f);
            Assert.IsTrue(simF1.Apply(heiF1, Order.Cast(f1Idx, foeF1.Position)));
            Run(simF1, 1.40);
            float oneDaggerFDamage = 4000f - foeF1.Health;
            Assert.Greater(oneDaggerFDamage, 200f);

            var simFTrail = new Simulation(isAuthority: true, nav: nav);
            var heiFT = simFTrail.Spawn(0, new Vector2(-1200f, 0f), 2000f, 330f, Loadouts.Hei);
            var foeFT = simFTrail.Spawn(1, new Vector2(1150f, 0f), 4000f, 300f, Loadouts.Proto);
            var netFT = HeiDaggerNetwork.Of(heiFT);
            int fTrailIdx = heiFT.Abilities.ToList().IndexOf(HeiF.Of(heiFT));
            PlantAt(simFTrail, heiFT, netFT, -600f);
            PlantAt(simFTrail, heiFT, netFT, 0f);
            PlantAt(simFTrail, heiFT, netFT, 600f);
            Assert.AreEqual(3, netFT.Daggers.Count);

            Assert.IsTrue(simFTrail.Apply(heiFT, Order.Cast(fTrailIdx, foeFT.Position)));
            Run(simFTrail, 2.20);
            Assert.AreEqual(0, netFT.Daggers.Count, "F flying along a 3-dagger trail must pick up ALL 3 daggers");
            float threeDaggerFDamage = 4000f - foeFT.Health;
            Assert.AreEqual(oneDaggerFDamage, threeDaggerFDamage, 1.5f,
                "Picking up 3 daggers on F must still buff damage strictly ONCE (+25%), never stacking");

            var simFPile = new Simulation(isAuthority: true, nav: nav);
            var heiFP = simFPile.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var foeFP = simFPile.Spawn(1, new Vector2(1150f, 0f), 4000f, 300f, Loadouts.Proto);
            var netFP = HeiDaggerNetwork.Of(heiFP);
            int fPileIdx = heiFP.Abilities.ToList().IndexOf(HeiF.Of(heiFP));
            PlantAt(simFPile, heiFP, netFP, 200f);
            PlantAt(simFPile, heiFP, netFP, 200f);
            PlantAt(simFPile, heiFP, netFP, 200f);
            Assert.AreEqual(3, netFP.Daggers.Count);

            Assert.IsTrue(simFPile.Apply(heiFP, Order.Cast(fPileIdx, foeFP.Position)));
            Run(simFPile, 1.30);
            Assert.AreEqual(0, netFP.Daggers.Count, "F passing over a pile of 3 daggers picks them all up");
            Assert.AreEqual(4000f, foeFP.Health, 1e-2f, "3 piled daggers at 200 u must cap F at ~960 u and NOT reach foe at 1150 u");
        }

        [Test]
        public void QTether_SurvivesNormalAndSSWLanding_ForBothUnitAndProp_AndQ2WorksAfterLanding()
        {
            var props = new[]
            {
                new MapPropDef(0, MapPropKind.Car, new Vector2(-120f, 0f), 0f, 0f, 70f, 70f, 70f, 140f),
            };
            var nav = CreateGrid(addWall: true, props: props);

            // A) Enemy unit Q tether survives normal W landing AND Q2 throws immediately afterward!
            var simA = new Simulation(isAuthority: true, nav: nav);
            var heiA = simA.Spawn(0, new Vector2(-420f, 0f), 2000f, 330f, Loadouts.Hei);
            var foeA = simA.Spawn(1, new Vector2(-220f, -180f), 4000f, 300f, Loadouts.Proto);
            var qA = HeiQ.Of(heiA);
            var wA = HeiW.Of(heiA);
            Assert.IsTrue(simA.Apply(heiA, Order.Cast(0, foeA.Position)));
            Run(simA, 0.40);
            Assert.IsTrue(qA.HasActiveUnitTether);

            Assert.IsTrue(simA.Apply(heiA, Order.CastVector(1, new Vector2(192f, 0f), 360f)));
            for (int t = 0; t < TestTime.Ticks(2.5); t++)
            {
                simA.Step();
                if (!wA.IsAirborne && wA.State != HeiGrappleState.Idle) break;
                if (t > TestTime.Ticks(0.6) && wA.State == HeiGrappleState.Idle) break;
            }
            Assert.IsFalse(wA.IsAirborne, "Hei must have landed");
            Assert.IsTrue(qA.HasActiveUnitTether, "Q unit tether must survive normal W landing");
            Assert.GreaterOrEqual(qA.RecastRemaining, 0.90f, "Q tether must keep >= 1.0 s grace on W touchdown");
            Assert.AreSame(qA.Recast, simA.ActiveForm(heiA, 0));

            // Cast Q2 immediately after touchdown -> reels in and throws foeA!
            var throwTarget = heiA.Position + new Vector2(-380f, 0f);
            float hpBeforeQ2 = foeA.Health;
            Assert.IsTrue(simA.Apply(heiA, Order.Cast(0, throwTarget)), "Q2 must be castable immediately after W landing");
            Run(simA, 1.25);
            Assert.Less(foeA.Health, hpBeforeQ2, "Q2 after W landing must execute spin-throw and damage victim");

            // B) Enemy unit Q tether survives SS fast-drop slam landing!
            var simB = new Simulation(isAuthority: true, nav: nav);
            var heiB = simB.Spawn(0, new Vector2(-420f, 0f), 2000f, 330f, Loadouts.Hei);
            var foeB = simB.Spawn(1, new Vector2(-220f, -180f), 4000f, 300f, Loadouts.Proto);
            var qB = HeiQ.Of(heiB);
            var wB = HeiW.Of(heiB);
            Assert.IsTrue(simB.Apply(heiB, Order.Cast(0, foeB.Position)));
            Run(simB, 0.40);
            Assert.IsTrue(simB.Apply(heiB, Order.CastVector(1, new Vector2(192f, 0f), 360f)));
            Run(simB, 0.55);
            Assert.IsTrue(wB.IsAirborne && wB.IsTowing);
            Assert.IsTrue(simB.Apply(heiB, Order.Stop()));
            Assert.IsTrue(simB.Apply(heiB, Order.Stop()));
            Assert.AreEqual(HeiGrappleState.Diving, wB.State);
            for (int t = 0; t < TestTime.Ticks(0.6) && wB.State != HeiGrappleState.Idle; t++)
                simB.Step();
            Assert.AreEqual(HeiGrappleState.Idle, wB.State);
            Assert.IsTrue(qB.HasActiveUnitTether, "Q unit tether must survive SS fast-drop landing");

            // C) Prop Q tether survives normal W landing (lands calmly on ground instead of launching away) & Q2 throws it!
            var simC = new Simulation(isAuthority: true, nav: nav);
            var heiC = simC.Spawn(0, new Vector2(-380f, 0f), 2000f, 330f, Loadouts.Hei);
            var qC = HeiQ.Of(heiC);
            var wC = HeiW.Of(heiC);
            Assert.IsTrue(simC.Apply(heiC, Order.Cast(0, new Vector2(-120f, 0f))));
            Run(simC, 0.40);
            Assert.IsTrue(qC.HasActivePropTether);
            Assert.IsTrue(simC.Apply(heiC, Order.CastVector(1, new Vector2(192f, 0f), 360f)));
            for (int t = 0; t < TestTime.Ticks(2.5); t++)
            {
                simC.Step();
                if (!wC.IsAirborne && wC.State != HeiGrappleState.Idle) break;
                if (t > TestTime.Ticks(0.6) && wC.State == HeiGrappleState.Idle) break;
            }
            Assert.IsTrue(qC.HasActivePropTether, "Q prop tether must survive normal W landing");
            Assert.AreEqual(DynamicPropState.Resting, simC.FindDynamicProp(0).State, "tethered prop must land calmly on ground");
            Assert.IsTrue(simC.Apply(heiC, Order.Cast(0, heiC.Position + new Vector2(-340f, 0f))),
                "Q2 must throw the tethered prop cleanly after W landing");
        }

        [Test]
        public void QTether_TicksDownAndExpiresDuringNormalWFlight_WhileAirQ2SpinStillCompletes()
        {
            var nav = CreateGrid(addWall: true);

            // 1) Normal airborne W tow must NOT freeze Q tether at 0.35 s: it ticks down to 0 and releases the enemy.
            var sim = new Simulation(isAuthority: true, nav: nav) { Wtf = true };
            var hei = sim.Spawn(0, new Vector2(-420f, 0f), 2000f, 330f, Loadouts.Hei);
            var foe = sim.Spawn(1, new Vector2(-220f, -140f), 4000f, 300f, Loadouts.Proto);
            var q = HeiQ.Of(hei);
            var w = HeiW.Of(hei);

            Assert.IsTrue(sim.Apply(hei, Order.Cast(0, foe.Position)));
            Run(sim, 0.40);
            Assert.IsTrue(q.HasActiveUnitTether);

            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, new Vector2(192f, 0f), 420f)));
            Run(sim, 0.35);
            Assert.IsTrue(w.IsAirborne && w.IsTowing, "Hei must be airborne towing enemy");

            bool sawBelowOldFloor = false;
            bool expiredWhileAirborne = false;
            for (int t = 0; t < TestTime.Ticks(3.5); t++)
            {
                if (w.State == HeiGrappleState.Gliding && sim.UnitHeight(hei) < 260f)
                    sim.Apply(hei, Order.CastVector(1, new Vector2(192f, 0f), 420f));
                sim.Step();
                if (w.IsTowing && q.RecastRemaining > 0f && q.RecastRemaining < 0.30f)
                    sawBelowOldFloor = true;
                if (w.IsAirborne && !w.IsTowing && !q.HasActiveUnitTether)
                {
                    expiredWhileAirborne = true;
                    break;
                }
            }
            Assert.IsTrue(sawBelowOldFloor, "Q tether timer must tick below 0.30 s during normal W flight instead of freezing at 0.35 s");
            Assert.IsTrue(expiredWhileAirborne, "Q tether must naturally expire and release tow during extended W flight");
            Assert.IsNull(HeiWireTetherModifier.Of(foe, hei), "HeiWireTetherModifier must be gone once Q tether expires in W");

            // 2) Pressing air Q2 spin-throw near expiry must still complete the full spin and damage the victim.
            var sim2 = new Simulation(isAuthority: true, nav: nav) { Wtf = true };
            var hei2 = sim2.Spawn(0, new Vector2(-420f, 0f), 2000f, 330f, Loadouts.Hei);
            var foe2 = sim2.Spawn(1, new Vector2(-220f, -140f), 4000f, 300f, Loadouts.Proto);
            var q2 = HeiQ.Of(hei2);
            var w2 = HeiW.Of(hei2);

            Assert.IsTrue(sim2.Apply(hei2, Order.Cast(0, foe2.Position)));
            Run(sim2, 0.40);
            Assert.IsTrue(sim2.Apply(hei2, Order.CastVector(1, new Vector2(192f, 0f), 420f)));
            for (int t = 0; t < TestTime.Ticks(3.0); t++)
            {
                if (w2.State == HeiGrappleState.Gliding && sim2.UnitHeight(hei2) < 260f)
                    sim2.Apply(hei2, Order.CastVector(1, new Vector2(192f, 0f), 420f));
                sim2.Step();
                if (w2.IsAirborne && w2.IsTowing && q2.RecastRemaining <= 0.12f)
                    break;
            }
            Assert.IsTrue(w2.IsAirborne && w2.IsTowing && q2.RecastRemaining <= 0.15f && q2.RecastRemaining > 0.01f,
                $"Expected near-expiry airborne tow, got rem={q2.RecastRemaining:F3}");

            float hpBeforeSpin = foe2.Health;
            Assert.IsTrue(sim2.Apply(hei2, Order.Cast(0, hei2.Position + new Vector2(-380f, 0f))),
                "Air Q2 spin-throw must start cleanly near expiry");
            Assert.IsTrue(w2.TowSpinActive, "Air Q2 must enter TowSpinActive");
            Run(sim2, 1.25);
            Assert.Less(foe2.Health, hpBeforeSpin, "Air Q2 spin-throw started near expiry must complete instead of aborting mid-whirl");
        }

        [Test]
        public void D_FakeDeath_CastableWhileStunnedAndDuringStunFall_InterceptsNextHitAndDispelsStun()
        {
            var nav = CreateGrid(addWall: true);
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, new Vector2(-420f, 0f), 2000f, 330f, Loadouts.Hei);
            var foe = sim.Spawn(1, new Vector2(-200f, 0f), 3000f, 300f, Loadouts.Proto);
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.FakeDeath));

            var d = HeiD.Of(hei);
            int dIdx = hei.Abilities.ToList().IndexOf(d);
            Assert.IsTrue(d.CanUseWhileStunned);

            // 1) Stun Hei -> D is usable while stunned, arms cleanly, starts CD, and intercepts the next hit + dispels stun!
            sim.ApplyModifier<StunModifier>(hei, foe, 2.0f, isDirect: true);
            Assert.IsTrue(hei.IsStunned);
            Assert.IsTrue(d.CanUseInCurrentState(sim, hei), "FakeDeath D must report usable while stunned");
            Assert.IsTrue(sim.Apply(hei, Order.Cast(dIdx, Vector2.Zero)), "FakeDeath D must be castable while stunned");
            Assert.IsTrue(d.IsArmed);
            Assert.Greater(d.CooldownRemaining, 140f);

            float hpBefore = hei.Health;
            float dealt = sim.ApplyDamage(foe, hei, 250f, isDirect: true);
            Assert.AreEqual(0f, dealt, "armed FakeDeath must intercept enemy damage while stunned");
            Assert.AreEqual(hpBefore, hei.Health, 1e-3f);
            Assert.IsFalse(hei.IsStunned, "FakeDeath trigger must dispel stun");
            Assert.IsTrue(hei.IsCamouflaged && hei.AppearsDeadToEnemies);
            Assert.IsNotNull(hei.Dash, "FakeDeath must leap Hei away after escaping stun");

            // 2) Also verify D is castable during W StunFall (after being damaged out of W flight)!
            Run(sim, 0.50);
            d.CooldownRemaining = 0f;
            hei.modifiers.RemoveAll(m => m is HeiFakeDeathModifier);
            var w = HeiW.Of(hei);
            hei.Position = new Vector2(-420f, 0f);
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, new Vector2(192f, 0f), 360f)));
            for (int t = 0; t < TestTime.Ticks(0.7); t++)
            {
                sim.Step();
                if (w.State == HeiGrappleState.Pulling && sim.UnitHeight(hei) > 60f) break;
            }
            sim.ApplyDamage(foe, hei, 80f, isDirect: true);
            Assert.AreEqual(HeiGrappleState.StunFall, w.State);
            Assert.IsTrue(hei.IsStunned);

            Assert.IsTrue(sim.Apply(hei, Order.Cast(dIdx, Vector2.Zero)), "FakeDeath D must be castable during W StunFall");
            Assert.IsTrue(d.IsArmed);
            float hpInFall = hei.Health;
            Assert.AreEqual(0f, sim.ApplyDamage(foe, hei, 180f, isDirect: true));
            Assert.AreEqual(hpInFall, hei.Health, 1e-3f);
            Assert.AreEqual(HeiGrappleState.Idle, w.State, "FakeDeath escape must cancel StunFall");
            Assert.IsFalse(hei.IsStunned);

            // 3) Silence must still block FakeDeath D.
            Run(sim, 0.45);
            d.CooldownRemaining = 0f;
            hei.modifiers.RemoveAll(m => m is HeiFakeDeathModifier);
            sim.ApplyModifier<KiritsuguBulletModifier>(hei, foe, 2.0f, isDirect: true);
            Assert.IsTrue(hei.IsSilenced);
            Assert.IsFalse(d.CanUseInCurrentState(sim, hei));
            Assert.IsFalse(sim.Apply(hei, Order.Cast(dIdx, Vector2.Zero)));
        }

        [Test]
        public void Daggers_ElectrifyConductiveProps_InFlightOnPlantAndViaWire_IgnoringNonConductive()
        {
            var props = new[]
            {
                new MapPropDef(0, MapPropKind.Car, new Vector2(220f, 0f), 0f, 0f, 75f, 75f, 75f, 140f),
                new MapPropDef(1, MapPropKind.StreetLamp, new Vector2(560f, 0f), 0f, 0f, 40f, 40f, 40f, 390f),
                new MapPropDef(2, MapPropKind.Bench, new Vector2(560f, 40f), 0f, 0f, 65f, 65f, 65f, 78f),
                new MapPropDef(3, MapPropKind.Hydrant, new Vector2(250f, 420f), 0f, 0f, 32f, 32f, 32f, 95f),
            };
            var nav = CreateGrid(props: props);
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var foe = sim.Spawn(1, new Vector2(560f, 80f), 4000f, 300f, Loadouts.Proto);
            var net = HeiDaggerNetwork.Of(hei);

            // 1) Throw dagger past Car (#0 at 220,0) to plant near StreetLamp (#1 at 560,0) and Bench (#2 at 560,40):
            //    Car is electrified in flight, StreetLamp on plant, Bench (non-conductive) is NOT electrified!
            Assert.IsTrue(sim.Apply(hei, Order.AttackMove(new Vector2(520f, 0f))));
            Run(sim, 0.50);
            Assert.IsTrue(sim.IsPropElectrified(0), "dagger flying through Car must electrify it");
            Assert.IsTrue(sim.IsPropElectrified(1), "dagger planting near StreetLamp must electrify it");
            Assert.IsFalse(sim.IsPropElectrified(2), "wooden Bench is non-conductive and must NOT be electrified");
            Assert.Less(foe.Health, 4000f, "dagger-electrified StreetLamp must shock nearby enemy");

            // 2) Plant 2 daggers on opposite sides of Hydrant (#3 at 250,420) so only the wire crosses it -> electrifies Hydrant!
            hei.Position = new Vector2(0f, 420f);
            Assert.IsTrue(sim.Apply(hei, Order.AttackMove(new Vector2(40f, 420f))));
            Run(sim, 0.45);
            Assert.IsFalse(sim.IsPropElectrified(3), "single dagger 210 u away must not reach Hydrant yet");
            Assert.IsTrue(sim.Apply(hei, Order.AttackMove(new Vector2(460f, 420f))));
            Run(sim, 0.45);
            Assert.IsTrue(sim.IsPropElectrified(3), "electric wire stretching between two planted daggers must electrify Hydrant");
        }

        [Test]
        public void R_RefillsAllDaggers_AndScattersSixLinkedDaggersOnlyWithRed1_AcrossAoETargetedAndShadow()
        {
            var nav = CreateGrid();
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var foe = sim.Spawn(1, new Vector2(300f, 0f), 4000f, 300f, Loadouts.Proto);
            var r = HeiR.Of(hei);
            var net = HeiDaggerNetwork.Of(hei);
            int rIdx = hei.Abilities.ToList().IndexOf(r);

            // 1) WITHOUT Red 1: AoE R refills all 3 dagger charges, but does NOT scatter the 6-dagger ring!
            net.Charges = 0;
            net.ChargeRestoreRemaining = 6.5f;
            Assert.IsTrue(sim.Apply(hei, Order.Cast(rIdx, Vector2.Zero)));
            Run(sim, 1.30);
            Assert.AreEqual(3, net.Charges, "executing R must still refill all dagger charges without Red 1");
            Assert.AreEqual(0, net.Daggers.Count, "AoE R WITHOUT Red 1 must NOT scatter the 6-dagger ring");

            // 2) WITHOUT Red 1 + WITH Yellow 3: targeted R refills charges, but does NOT scatter the 6-dagger ring!
            Run(sim, 1.80);
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.PhantomStorm));
            r.CooldownRemaining = 0f;
            net.Charges = 0;
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, foe.Id, foe.Position)));
            Run(sim, 1.10);
            Assert.IsTrue(r.IsSingleTargetLock);
            Assert.AreEqual(3, net.Charges);
            Assert.AreEqual(0, net.Daggers.Count, "targeted Yellow 3 R WITHOUT Red 1 must NOT scatter the 6-dagger ring");

            // 3) WITH Red 1: AoE R scatters 6 linked perimeter daggers (with snapshot round-trip)!
            Run(sim, 1.80);
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.ShadowInfiltration));
            hei.Position = Vector2.Zero;
            r.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(hei, Order.Cast(rIdx, Vector2.Zero)));
            Run(sim, 1.10);
            Assert.AreEqual(HeiTalents.AoERDaggerRingCount, net.Daggers.Count,
                "AoE R WITH Red 1 must plant all 6 ring daggers even without Yellow 4");

            for (int i = 0; i < net.Daggers.Count; i++)
            {
                float distFromCenter = Vector2.Distance(Vector2.Zero, net.Daggers[i].Position);
                Assert.AreEqual(HeiTalents.AoERDaggerRingRadius, distFromCenter, 18f,
                    $"ring dagger #{i} must plant on the 330 u perimeter");
                int next = (i + 1) % net.Daggers.Count;
                int skip = (i + 2) % net.Daggers.Count;
                Assert.IsTrue(net.CanLinkDaggers(sim, net.Daggers[i].Position, net.Daggers[next].Position));
                Assert.IsFalse(net.CanLinkDaggers(sim, net.Daggers[i].Position, net.Daggers[skip].Position));
            }

            var mirror = new Simulation(isAuthority: false, nav: nav);
            var snap = Snapshot(sim);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            Assert.AreEqual(6, HeiDaggerNetwork.Of(mirror.GetUnit(hei.Id)).Daggers.Count);

            // 4) WITH Red 1 + Yellow 3: targeted R (within 450 u) ALSO scatters 6 ring daggers around the target!
            Run(sim, 1.80);
            net.OnRoundReset(sim, hei);
            hei.Position = Vector2.Zero;
            foe.Position = new Vector2(300f, 0f);
            foe.Health = foe.MaxHealth;
            r.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, foe.Id, foe.Position)));
            Run(sim, 1.10);
            Assert.IsTrue(r.IsSingleTargetLock);
            Assert.AreEqual(6, net.Daggers.Count, "targeted R WITH Red 1 must ALSO scatter the 6-dagger ring around target");
            for (int i = 0; i < net.Daggers.Count; i++)
                Assert.AreEqual(HeiTalents.AoERDaggerRingRadius, Vector2.Distance(foe.Position, net.Daggers[i].Position), 20f);

            // 5) WITH Red 1: Shadow R burst recast ALSO scatters 6 ring daggers around the host!
            Run(sim, 1.80);
            net.OnRoundReset(sim, hei);
            hei.Position = Vector2.Zero;
            foe.Position = new Vector2(760f, 0f);
            foe.Health = foe.MaxHealth;
            r.CooldownRemaining = 0f;
            sim.ApplyModifier<InvisibleModifier>(hei, hei, 3.0f, isDirect: true);
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, foe.Id, foe.Position)));
            Run(sim, 0.65);
            Assert.IsTrue(r.ShadowActive);
            Assert.AreEqual(0, net.Daggers.Count, "entering shadow stealthily must not scatter daggers prematurely");
            Assert.IsTrue(sim.Apply(hei, Order.Cast(rIdx, foe.Position + new Vector2(-300f, 0f))));
            Run(sim, 0.30);
            Assert.AreEqual(6, net.Daggers.Count, "Red 1 shadow burst recast must scatter the 6-dagger ring around host");
            for (int i = 0; i < net.Daggers.Count; i++)
                Assert.AreEqual(HeiTalents.AoERDaggerRingRadius, Vector2.Distance(foe.Position, net.Daggers[i].Position), 20f);
        }

        [Test]
        public void Red1_R_CastableFromAirborneW_EvenWhenVisibleAndWithYellow3_AlwaysEntersShadowAndRefillsDaggers()
        {
            var nav = CreateGrid(addWall: true);
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, new Vector2(-420f, 0f), 2000f, 330f, Loadouts.Hei);
            var foe = sim.Spawn(1, new Vector2(-100f, 220f), 4000f, 300f, Loadouts.Proto);

            // Unlock BOTH Yellow 3 (PhantomStorm) and Red 1 (ShadowInfiltration).
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.PhantomStorm));
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.ShadowInfiltration));

            var r = HeiR.Of(hei);
            var w = HeiW.Of(hei);
            var net = HeiDaggerNetwork.Of(hei);
            int rIdx = hei.Abilities.ToList().IndexOf(r);
            net.Charges = 0;

            // Launch W into airborne flight while foe openly sees Hei AND is within 450 u!
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, new Vector2(192f, 0f), 320f)));
            for (int t = 0; t < TestTime.Ticks(0.7); t++)
            {
                sim.Step();
                if (w.State == HeiGrappleState.Pulling && sim.UnitHeight(hei) > 40f) break;
            }
            Assert.IsTrue(w.IsAirborne);
            Assert.IsTrue(sim.IsVisibleToAnyEnemy(hei), "foe must openly see Hei flying in W");
            Assert.Less(Vector2.Distance(hei.Position, foe.Position), 450f, "foe must be inside Yellow 3's 450 u lock radius");
            Assert.IsTrue(r.CanShadowEnterFromW(hei));
            Assert.IsTrue(r.CanUseInCurrentState(sim, hei));
            Assert.IsTrue(r.ShouldRouteToShadowInfiltration(sim, hei, foe));

            // Pressing R (ground click!) while airborne in W must bypass visibility & Yellow 3 lock, cancel W,
            // stay airborne during the mid-air dissolve (never snapping to ground!), refill daggers, and enter shadow!
            float heightBeforeR = sim.UnitHeight(hei);
            Assert.Greater(heightBeforeR, 40f);
            Assert.IsTrue(sim.Apply(hei, Order.Cast(rIdx, foe.Position + new Vector2(30f, 0f))));
            Assert.IsTrue(r.ShadowEntering, "Red 1 R from airborne W must ALWAYS enter shadow infiltration");
            Assert.IsTrue(r.ShadowFromW, "ShadowEntering from airborne W must flag ShadowFromW immediately");
            Assert.AreEqual(foe.Id, r.ShadowHostId);
            Assert.AreEqual(HeiGrappleState.Idle, w.State, "entering shadow from W must cleanly cancel W");
            Assert.AreEqual(heightBeforeR, sim.UnitHeight(hei), 1e-2f,
                "entering shadow from airborne W must preserve exact mid-air height instead of teleporting to ground");
            Assert.AreEqual(net.EffectiveMaxCharges(hei), net.Charges, "entering Red 1 shadow must refill all dagger charges");

            Run(sim, 0.25);
            Assert.IsTrue(r.ShadowEntering);
            Assert.Greater(sim.UnitHeight(hei), heightBeforeR, "mid-air shadow dissolve must hover/lift smoothly in air");

            // Snapshot round-trip during mid-air ShadowEntering preserves ShadowEnterHeight cleanly!
            var enterMirror = new Simulation(isAuthority: false, nav: nav);
            var enterSnap = Snapshot(sim);
            Restore(enterMirror, enterSnap);
            CollectionAssert.AreEqual(enterSnap, Snapshot(enterMirror));
            Assert.AreEqual(r.ShadowEnterHeight, HeiR.Of(enterMirror.GetUnit(hei.Id)).ShadowEnterHeight, 1e-3f);

            Run(sim, 0.35);
            Assert.IsTrue(r.ShadowActive);
            Assert.IsTrue(r.ShadowFromW, "Shadow entered from W must record ShadowFromW");
            Assert.AreEqual(foe.Id, r.ShadowHostId);
            Assert.LessOrEqual(r.ShadowRemaining, HeiTalents.ShadowFromWMaxDuration + 0.05f,
                "Shadow entered from W must be capped at 5 seconds max");
            Assert.Greater(r.ShadowRemaining, HeiTalents.ShadowFromWMaxDuration - 0.25f);

            // Snapshot round-trip preserves ShadowFromW and ShadowChargeElapsed cleanly.
            Run(sim, 1.00);
            var mirror = new Simulation(isAuthority: false, nav: nav);
            var snap = Snapshot(sim);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            var mR = HeiR.Of(mirror.GetUnit(hei.Id));
            Assert.IsTrue(mR.ShadowActive && mR.ShadowFromW);
            Assert.AreEqual(r.ShadowChargeElapsed, mR.ShadowChargeElapsed, 1e-4f);

            // W-entered shadow must expire automatically after 5 seconds!
            Run(sim, 4.10);
            Assert.IsFalse(r.ShadowActive, "W-entered shadow must expire after 5 seconds max");

            // W's 0.2 s cast windup and post-landing Sliding must NOT trigger airborne W-shadow!
            r.CooldownRemaining = 0f;
            hei.Position = new Vector2(-420f, 0f);
            w.RefillCharges(hei);
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, new Vector2(192f, 0f), 320f)));
            Assert.AreSame(w, hei.Casting, "W must be in its 0.2 s cast windup");
            Assert.IsFalse(r.CanShadowEnterFromW(hei), "W cast windup must NOT trigger airborne W-shadow");

            for (int t = 0; t < TestTime.Ticks(2.5); t++)
            {
                sim.Step();
                if (w.State == HeiGrappleState.Sliding) break;
            }
            Assert.AreEqual(HeiGrappleState.Sliding, w.State, "Hei must reach post-W Sliding state");
            Assert.IsFalse(r.CanShadowEnterFromW(hei), "Post-W Sliding must NOT trigger airborne W-shadow");
        }

        [Test]
        public void Red1_R_ShadowBurst_DeliversAllAccumulatedDamageInOneSingleTickAtExit_WithMidBurstSnapshotRoundTrip()
        {
            var nav = CreateGrid();
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var host = sim.Spawn(1, new Vector2(620f, 0f), 4000f, 300f, Loadouts.Proto);
            var sideFoe = sim.Spawn(1, new Vector2(720f, 0f), 4000f, 300f, Loadouts.Proto);
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.ShadowInfiltration));

            var r = HeiR.Of(hei);
            var net = HeiDaggerNetwork.Of(hei);
            int rIdx = hei.Abilities.ToList().IndexOf(r);

            sim.ApplyModifier<InvisibleModifier>(hei, hei, 3.0f, isDirect: true);
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, host.Id, host.Position)));
            Run(sim, 0.60);
            Assert.IsTrue(r.ShadowActive);

            // Spend daggers before exit recast to confirm ShadowActive -> ShadowBursting also refills charges.
            net.Charges = 0;
            Assert.IsTrue(sim.Apply(hei, Order.Cast(rIdx, host.Position + new Vector2(-300f, 0f))));
            Assert.IsTrue(r.ShadowBursting);
            Assert.AreEqual(net.EffectiveMaxCharges(hei), net.Charges, "Red 1 burst exit recast must refill all dagger charges");

            bool checkedMidBurstSnap = false;
            bool movedSideFoeOut = false;
            int hostDamageTicks = 0;
            float prevHostHp = host.Health;
            float hostBurstDrop = 0f;
            float sideBurstDrop = 0f;
            float prevSideHp = sideFoe.Health;

            for (int t = 0; t < TestTime.Ticks(1.30); t++)
            {
                sim.Step();

                // After 2 strikes, move sideFoe out of ShadowExitOriginRadius so they only took 2 accumulated strikes (no exit AoE!).
                if (!movedSideFoeOut && r.ShadowBursting && r.StrikesFired == 2)
                {
                    sideFoe.Position = new Vector2(1400f, 0f);
                    movedSideFoeOut = true;
                }

                if (!checkedMidBurstSnap && r.ShadowBursting && r.StrikesFired >= 3)
                {
                    checkedMidBurstSnap = true;
                    var mirror = new Simulation(isAuthority: false, nav: nav);
                    var snap = Snapshot(sim);
                    Restore(mirror, snap);
                    CollectionAssert.AreEqual(snap, Snapshot(mirror));
                    Assert.IsTrue(HeiR.Of(mirror.GetUnit(hei.Id)).ShadowBursting);
                }

                if (r.ShadowBursting)
                {
                    Assert.AreEqual(4000f, host.Health, 1e-3f, "host must take ZERO HP damage while Red 1 strikes accumulate");
                    Assert.AreEqual(4000f, sideFoe.Health, 1e-3f, "side enemy must take ZERO HP damage while Red 1 strikes accumulate");
                }

                if (host.Health < prevHostHp - 1e-3f)
                {
                    hostDamageTicks++;
                    hostBurstDrop = prevHostHp - host.Health;
                    prevHostHp = host.Health;
                }
                if (sideFoe.Health < prevSideHp - 1e-3f)
                {
                    sideBurstDrop = prevSideHp - sideFoe.Health;
                    prevSideHp = sideFoe.Health;
                }

                if (!r.ShadowBursting && hei.Dash == null) break;
            }

            Assert.IsTrue(checkedMidBurstSnap, "must verify mid-burst snapshot round-trip with accumulated hits");
            Assert.IsTrue(movedSideFoeOut);
            Assert.AreEqual(1, hostDamageTicks, "ALL Red 1 accumulated strike + exit damage must land in ONE SINGLE tick on exit");

            float expectedHostRaw = HeiTalents.ShadowExitStrikeCount * r.RawShadowExitStrikeDamage(hei) + r.RawShadowExitDamage(hei);
            float expectedHostDmg = sim.EstimateHitDamage(hei, host, expectedHostRaw, magical: true);
            Assert.AreEqual(expectedHostDmg, hostBurstDrop, 1.5f,
                "single-tick exit burst must deliver exact 5 accumulated strikes + exit AoE damage");

            float expectedSideRaw = 2 * r.RawShadowExitStrikeDamage(hei);
            float expectedSideDmg = sim.EstimateHitDamage(hei, sideFoe, expectedSideRaw, magical: true);
            Assert.AreEqual(expectedSideDmg, sideBurstDrop, 1.5f,
                "enemy hit by 2 strikes who left origin radius must take exact 2 accumulated strikes on exit");
            Assert.IsFalse(sideFoe.IsStunned, "enemy outside origin radius on exit must NOT be stunned by origin burst");
        }

        [Test]
        public void Red1_R_ShadowCharge_AutoElectrifiesWithin450_PullsElectrifiedInRadius_AndFliesLinearlyOnce()
        {
            var props = new[]
            {
                new MapPropDef(0, MapPropKind.Car, new Vector2(380f, 100f), 0f, 0f, 85f, 85f, 85f, 140f),            // ~393 u <= 450 u (auto-electrified)
                new MapPropDef(1, MapPropKind.StreetLamp, new Vector2(-950f, 120f), 0f, 0f, 40f, 40f, 40f, 420f),     // ~958 u > 450 u, NOT electrified -> ignored
                new MapPropDef(2, MapPropKind.StreetLamp, new Vector2(-1400f, -150f), 0f, 0f, 40f, 40f, 40f, 420f),   // ~1408 u > 450 u, pre-electrified -> pulled!
                new MapPropDef(3, MapPropKind.Bench, new Vector2(300f, -80f), 0f, 0f, 60f, 60f, 60f, 90f),            // non-conductive within 450 u -> ignored
                new MapPropDef(4, MapPropKind.Manhole, new Vector2(2350f, 0f), 0f, 0f, 45f, 45f, 45f, 12f),           // > 2000 u even if electrified -> ignored
            };
            var nav = CreateGrid(props: props);
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, new Vector2(-600f, 0f), 2000f, 330f, Loadouts.Hei);
            var host = sim.Spawn(1, Vector2.Zero, 6000f, 300f, Loadouts.Proto);
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.ShadowInfiltration));

            var r = HeiR.Of(hei);
            int rIdx = hei.Abilities.ToList().IndexOf(r);

            // Enter shadow cleanly while unseen -> outer search ring is immediately constant at 2000 u!
            sim.ApplyModifier<InvisibleModifier>(hei, hei, 3.0f, isDirect: true);
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, host.Id, host.Position)));
            Run(sim, 0.60);
            Assert.IsTrue(r.ShadowActive);
            Assert.AreEqual(HeiTalents.ShadowChargeMaxRadius, r.CurrentShadowChargeRadius, 1e-2f,
                "Shadow outer search radius must be constant at 2000 u immediately upon entering shadow");

            // Pre-electrify prop #2 (1408 u) and out-of-range prop #4 (2350 u); leave #0 (393 u) and #1 (958 u) un-electrified.
            sim.ElectrifyMapProp(2, hei, HeiTalents.DaggerPropElectrifyDuration, 155f, 30f, 0.2f);
            sim.ElectrifyMapProp(4, hei, HeiTalents.DaggerPropElectrifyDuration, 155f, 30f, 0.2f);

            // Recast R to start exit strikes:
            // #0 (within 450 u) auto-electrifies & launches; #2 (pre-electrified within 2000 u) launches;
            // #1 (un-electrified > 450 u), #3 (non-conductive), and #4 (> 2000 u) stay untouched!
            Vector2 launchOrigin = host.Position;
            Assert.IsTrue(sim.Apply(hei, Order.Cast(rIdx, new Vector2(-300f, 0f))));
            Assert.IsTrue(r.ShadowBursting);

            Assert.IsTrue(sim.IsPropElectrified(0), "Car within 450 u must be auto-electrified");
            Assert.IsFalse(sim.IsPropElectrified(1), "Un-electrified StreetLamp beyond 450 u must NOT be auto-electrified");
            Assert.IsTrue(sim.IsPropElectrified(2), "Pre-electrified StreetLamp within 2000 u must stay electrified");
            Assert.IsFalse(sim.IsPropElectrified(3), "Non-conductive Bench must NOT be electrified or launched");

            Assert.AreEqual(DynamicPropState.InFlight, sim.FindDynamicProp(0)?.State, "Car within 450 u must launch");
            Assert.IsNull(sim.FindDynamicProp(1), "Un-electrified StreetLamp beyond 450 u must NOT launch");
            Assert.AreEqual(DynamicPropState.InFlight, sim.FindDynamicProp(2)?.State, "Pre-electrified StreetLamp within 2000 u must launch");
            Assert.IsNull(sim.FindDynamicProp(3), "Bench must remain untouched");
            Assert.IsNull(sim.FindDynamicProp(4), "Out-of-range Manhole must remain untouched");

            int launchedPropProjectiles = 0;
            for (int i = 0; i < sim.Projectiles.Count; i++)
            {
                var p = sim.Projectiles[i];
                if (p.MapPropId == 0 || p.MapPropId == 2)
                {
                    Assert.AreEqual(-1, p.TargetUnitId, "Launched conductive props must fly linearly once, NEVER homing/following host");
                    launchedPropProjectiles++;
                }
            }
            Assert.AreEqual(2, launchedPropProjectiles);

            // Relocate host far away immediately after recast -> props must fly straight to original launchOrigin and NOT follow host!
            Vector2 escapePos = new Vector2(0f, 1200f);
            host.Position = escapePos;
            Run(sim, 1.60);

            var landed0 = sim.FindDynamicProp(0);
            var landed2 = sim.FindDynamicProp(2);
            Assert.AreEqual(DynamicPropState.Resting, landed0?.State, "Car must land cleanly after single linear flight");
            Assert.AreEqual(DynamicPropState.Resting, landed2?.State, "StreetLamp must land cleanly after single linear flight");
            Assert.Less(Vector2.Distance(landed0.Position, launchOrigin), 60f, "Car must land at host's original launch position, not follow escape");
            Assert.Less(Vector2.Distance(landed2.Position, launchOrigin), 60f, "StreetLamp must land at host's original launch position, not follow escape");
            Assert.Greater(Vector2.Distance(landed0.Position, escapePos), 900f);
            Assert.Greater(Vector2.Distance(landed2.Position, escapePos), 900f);
            Assert.IsTrue(sim.IsPropElectrified(0), "Car must stay electrified after landing");
            Assert.IsTrue(sim.IsPropElectrified(2), "StreetLamp must stay electrified after landing");
        }

        [Test]
        public void Hei_DaggersLast7Seconds_RedRPropElectrify5s_AndOtherPropElectrify6s()
        {
            var props = new[]
            {
                new MapPropDef(0, MapPropKind.Car, new Vector2(320f, 0f), 0f, 0f, 85f, 85f, 85f, 140f),
            };
            var nav = CreateGrid(props: props);
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);

            var net = HeiDaggerNetwork.Of(hei);
            var q = HeiQ.Of(hei);
            Assert.AreEqual(7.0f, net.Lifetime, 1e-4f, "Planted daggers must last 7.0 s");
            Assert.AreEqual(6.0f, q.PropElectrifyDuration, 1e-4f, "Q prop electrification must last 6.0 s");
            Assert.AreEqual(6.0f, HeiTalents.DaggerPropElectrifyDuration, 1e-4f, "Dagger prop electrification must last 6.0 s");
            Assert.AreEqual(6.0f, HeiTalents.ShadowDoubleElectrifyDuration, 1e-4f, "E ShadowDouble prop electrification must last 6.0 s");
            Assert.AreEqual(5.0f, HeiTalents.ShadowPropElectrifyDuration, 1e-4f, "Red 1 R prop electrification must last 5.0 s");

            // Throw dagger away from Car to check 7.0 s dagger lifetime independently.
            Assert.IsTrue(sim.Apply(hei, Order.AttackMove(new Vector2(-300f, 0f))));
            Run(sim, 0.35);
            Assert.AreEqual(1, net.Daggers.Count, "Dagger must plant");
            Run(sim, 6.40);
            Assert.AreEqual(1, net.Daggers.Count, "Dagger must still be alive before 7.0 s");
            Run(sim, 0.80);
            Assert.AreEqual(0, net.Daggers.Count, "Dagger must expire after 7.0 s");

            // Electrify Car via Q -> lasts 6.0 s.
            int qIdx = hei.Abilities.ToList().IndexOf(q);
            Assert.IsTrue(sim.Apply(hei, Order.Cast(qIdx, new Vector2(320f, 0f))));
            Run(sim, 0.40);
            Assert.IsTrue(sim.IsPropElectrified(0), "Car must be electrified by Q");
            Run(sim, 5.50);
            Assert.IsTrue(sim.IsPropElectrified(0), "Car must still be electrified before 6.0 s");
            Run(sim, 0.80);
            Assert.IsFalse(sim.IsPropElectrified(0), "Car Q electrification must expire after 6.0 s");
        }

        [Test]
        public void F_And_Red2W_AllowMasterWSealEscape_WhileQStillLocksTeleport()
        {
            var nav = CreateGrid(addWall: true);
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, new Vector2(-320f, 0f), 2000f, 330f, Loadouts.Hei);
            var victim = sim.Spawn(1, new Vector2(40f, 0f), 4000f, 320f, Loadouts.Ikki);
            var victimMaster = sim.SpawnMaster(victim, Loadouts.Rin);
            victimMaster.MasterMana = 10;

            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.SkyReaper));

            var f = HeiF.Of(hei);
            var w = HeiW.Of(hei);
            var q = HeiQ.Of(hei);
            int fIdx = hei.Abilities.ToList().IndexOf(f);
            int wIdx = hei.Abilities.ToList().IndexOf(w);
            int qIdx = hei.Abilities.ToList().IndexOf(q);

            // 1) Locked in Hei F -> victim is NOT teleport-locked and escapes via Master W seal!
            Assert.IsTrue(sim.Apply(hei, Order.Cast(fIdx, victim.Position)));
            for (int t = 0; t < TestTime.Ticks(1.2) && (HeiWebTrapModifier.Of(victim) == null || !HeiWebTrapModifier.Of(victim).IsLocked); t++)
                sim.Step();
            Assert.IsNotNull(HeiWebTrapModifier.Of(victim));
            Assert.IsFalse(victim.IsTeleportLocked, "Hei F web must not block Master W seal");

            var fEscape = new Vector2(40f, 450f);
            Assert.IsTrue(sim.Apply(victim, Order.Cast(1, fEscape).WithMaster()), "Master W seal must be castable while trapped in Hei F");
            Assert.IsNull(HeiWebTrapModifier.Of(victim), "Master W seal must clear Hei F web");
            Assert.Greater(Vector2.Distance(victim.Position, new Vector2(40f, 0f)), 250f);

            // 2) Caught in Red 2 W air combo -> victim is NOT teleport-locked and escapes via Master W seal!
            SealShortTeleport.Of(victimMaster).CooldownRemaining = 0f;
            hei.Position = new Vector2(-360f, 0f);
            victim.Position = new Vector2(-120f, 0f);
            // Wall at x in [320, 448], y in [-384, 384] -> grapple across victim at (-120, 0) to trigger SkyReaper grab.
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(wIdx, new Vector2(320f, 0f), 260f)));
            for (int t = 0; t < TestTime.Ticks(1.5) && !w.IsAirComboActive; t++)
                sim.Step();
            Assert.IsTrue(w.IsAirComboActive, "Red 2 W must grab victim into air combo");
            Assert.IsNotNull(HeiAirComboModifier.Of(victim));
            Assert.IsFalse(victim.IsTeleportLocked, "Red 2 W air combo must not block Master W seal");

            Vector2 grabbedPos = victim.Position;
            var wEscape = grabbedPos + new Vector2(0f, -450f);
            Assert.IsTrue(sim.Apply(victim, Order.Cast(1, wEscape).WithMaster()), "Master W seal must be castable during Red 2 W air combo");
            Assert.IsFalse(w.IsAirComboActive, "Master W seal escape must abort Hei Red 2 W air combo");
            Assert.IsNull(HeiAirComboModifier.Of(victim), "Master W seal escape must clear HeiAirComboModifier");
            Assert.Greater(Vector2.Distance(victim.Position, grabbedPos), 250f);

            // 3) Q tether STILL blocks Master W seal.
            SealShortTeleport.Of(victimMaster).CooldownRemaining = 0f;
            hei.Position = new Vector2(-300f, 0f);
            victim.Position = new Vector2(100f, 0f);
            Assert.IsTrue(sim.Apply(hei, Order.Cast(qIdx, victim.Position)));
            Run(sim, 0.45);
            Assert.IsNotNull(HeiWireTetherModifier.Of(victim));
            Assert.IsTrue(victim.IsTeleportLocked, "Hei Q tether must still block teleports");
            Assert.IsFalse(sim.Apply(victim, Order.Cast(1, new Vector2(100f, 450f)).WithMaster()), "Master W seal must remain blocked during Q tether");
        }
    }
}
