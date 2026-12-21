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
        public void Q_PassesThroughSolidBuildingWall_AndHas14sCooldown()
        {
            var nav = CreateGrid(addWall: true);
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, new Vector2(-120f, 0f), 2000f, 330f, Loadouts.Hei);
            var foe = sim.Spawn(1, new Vector2(520f, 0f), 3000f, 300f, Loadouts.Proto);
            var q = HeiQ.Of(hei);

            Assert.AreEqual(40f, hei.HullRadius, 1e-3f, "Hei HullRadius must be 40 (matching Billy)");
            Assert.AreEqual(14.0f, q.Cooldown, 1e-3f, "Q base cooldown must be 14 s");
            Assert.IsFalse(nav.TraceDashSegment(hei.Position, foe.Position, out _), "solid building wall must sit between Hei and foe");

            Assert.IsTrue(sim.Apply(hei, Order.Cast(0, foe.Position)));
            Run(sim, 0.25);
            Assert.AreEqual(14.0f, q.CooldownRemaining, 0.15f, "Q must enter 14 s cooldown on execute");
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
            Run(sim, 14.0);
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

        // W has no LVL of its own, its slam has: without it an evader would take the slam for an unreadable hit.
        [Test]
        public void W_SlamIsReadAsItsOwnLevel()
        {
            var sim = new Simulation(isAuthority: true, nav: CreateGrid(addWall: true));
            var hei = sim.Spawn(0, new Vector2(-420f, 0f), 2000f, 330f, Loadouts.Hei);
            var victim = sim.Spawn(1, new Vector2(-120f, 0f), 4000f, 300f, Loadouts.Valencina);
            var eye = ValencinaD.Of(victim);
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, new Vector2(192f, 0f), 320f)));
            for (int t = 0; t < TestTime.Ticks(0.8) && hei.Position.X < -160f; t++) sim.Step();
            Assert.IsTrue(sim.Apply(hei, Order.Stop()));
            Assert.IsTrue(sim.Apply(hei, Order.Stop()));
            Run(sim, 0.55);
            Assert.AreEqual(eye.EyeMax - eye.GrazeEye, eye.Eye, "LVL 1 only grazes a clear eye.");
            Assert.AreEqual(sim.EstimateHitDamage(hei, victim, hei.Agility * 2.75f, magical: true) * 0.5f, 4000f - victim.Health, 1.5f);
            Assert.IsFalse(victim.IsStunned);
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
            Assert.AreEqual(2.75f, wSlam.SlamDamageAgiMult, 1e-4f, "SS slam multiplier must match 2.75");

            Assert.IsTrue(simSlam.Apply(heiSlam, Order.CastVector(1, new Vector2(192f, 0f), 320f)));
            for (int t = 0; t < TestTime.Ticks(0.8) && heiSlam.Position.X < -160f; t++)
                simSlam.Step();
            Assert.IsTrue(wSlam.IsAirborne);
            Assert.IsTrue(simSlam.Apply(heiSlam, Order.Stop()));
            Assert.IsTrue(simSlam.Apply(heiSlam, Order.Stop()));
            Run(simSlam, 0.55);

            float expectedSS = simSlam.EstimateHitDamage(heiSlam, victimSlam, heiSlam.Agility * 2.75f, magical: true);
            Assert.AreEqual(expectedSS, 4000f - victimSlam.Health, 1.5f, "normal SS slam must deal 3.45 x AGI");

            // 2) Red 2 SkyReaper deals 4 * 0.94 + 1.96 AGI to primary victim, and 1.96 AGI (<= primary slam!) to bystander.
            var simRed2 = new Simulation(isAuthority: true, nav: nav);
            var hei = simRed2.Spawn(0, new Vector2(-420f, 0f), 2000f, 330f, Loadouts.Hei);
            var primary = simRed2.Spawn(1, new Vector2(-120f, 0f), 4000f, 300f, Loadouts.Proto);
            var bystander = simRed2.Spawn(1, new Vector2(-120f, 2000f), 4000f, 300f, Loadouts.Proto);
            Assert.IsTrue(simRed2.AddTalentCurrency(hei, TalentTier.Red, 1));
            Assert.IsTrue(simRed2.UnlockTalent(hei, HeiTalents.SkyReaper));
            var w = HeiW.Of(hei);

            Assert.AreEqual(0.78f, HeiTalents.SkyReaperSlashAgiMult, 1e-4f);
            Assert.AreEqual(1.58f, HeiTalents.SkyReaperSlamVictimAgiMult, 1e-4f);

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

            float expectedSlash = simRed2.EstimateHitDamage(hei, primary, hei.Agility * 0.78f, magical: true);
            float expectedPrimarySlam = simRed2.EstimateHitDamage(hei, primary, hei.Agility * 1.58f, magical: true);
            float expectedBystanderSlam = simRed2.EstimateHitDamage(hei, bystander, hei.Agility * 1.58f, magical: true);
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
            Assert.Greater(oneDaggerTDamage, 180f);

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
            Assert.Greater(oneDaggerFDamage, 180f);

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
            Assert.IsTrue(simC.ToggleAbilityMode(heiC, 0));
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
        public void R_RefillsAllDaggers_AndScattersSixLinkedDaggers_OnAoERed1_AndTargetedAt3PlusLightnings()
        {
            var nav = CreateGrid();
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var foe = sim.Spawn(1, new Vector2(300f, 0f), 4000f, 300f, Loadouts.Proto);
            var foeAlly = sim.Spawn(1, new Vector2(420f, 0f), 4000f, 300f, Loadouts.Proto);
            var r = HeiR.Of(hei);
            var net = HeiDaggerNetwork.Of(hei);
            int rIdx = hei.Abilities.ToList().IndexOf(r);

            // 1) WITHOUT Red 1: AoE R refills all 4 base dagger charges, but does NOT scatter the dagger ring!
            net.Charges = 0;
            net.ChargeRestoreRemaining = 6.5f;
            Assert.IsTrue(sim.Apply(hei, Order.Cast(rIdx, Vector2.Zero)));
            Run(sim, 1.30);
            Assert.AreEqual(HeiTalents.DaggerBaseMaxCharges, net.Charges, "executing R must still refill all 4 base dagger charges without Red 1");
            Assert.AreEqual(0, net.Daggers.Count, "AoE R WITHOUT Red 1 must NOT scatter the dagger ring");

            // 2) WITH Red 1 (without Yellow 4): Self-targeted AoE R scatters 4 linked perimeter daggers (= max dagger charges)!
            Run(sim, 1.80);
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.ContractorJudgment));
            hei.Position = Vector2.Zero;
            r.CooldownRemaining = 0f;
            Assert.IsFalse(sim.Apply(hei, Order.Cast(rIdx, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, hei.Id, Vector2.Zero)));
            Run(sim, 1.10);
            Assert.AreEqual(HeiTalents.DaggerBaseMaxCharges, net.Daggers.Count,
                "AoE R WITH Red 1 must plant ring daggers equal to max dagger charges (4 without Yellow 4)");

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
            Assert.AreEqual(4, HeiDaggerNetwork.Of(mirror.GetUnit(hei.Id)).Daggers.Count);

            // 3) WITH Red 1: Targeted R at 2 lightnings (< 3) does NOT scatter daggers!
            Run(sim, 1.80);
            net.OnRoundReset(sim, hei);
            hei.Position = Vector2.Zero;
            foe.Position = new Vector2(300f, 0f);
            foe.Health = foe.MaxHealth * 0.40f; // Cond 1: < 50% HP
            foeAlly.Position = new Vector2(420f, 0f); // NOT isolated
            sim.ApplyModifier<InvisibleModifier>(hei, hei, 3.0f, isDirect: true); // Cond 3: unseen = 2 stacks
            r.CooldownRemaining = 0f;
            Assert.AreEqual(2, r.EvaluateLightningConditions(sim, hei, foe, out _));
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, foe.Id, foe.Position)));
            Run(sim, 1.10);
            Assert.IsTrue(r.IsSingleTargetLock);
            Assert.AreEqual(2, r.StormLightningStacks);
            Assert.AreEqual(0, net.Daggers.Count, "targeted Red 1 R at < 3 lightnings must NOT scatter the dagger ring");

            // 4) WITH Red 1: Targeted R at 3 lightnings scatters 4 daggers (or 6 with Yellow 4 DaggerNetwork)!
            Run(sim, 1.80);
            net.OnRoundReset(sim, hei);
            hei.Position = Vector2.Zero;
            foe.Position = new Vector2(300f, 0f);
            foe.Health = foe.MaxHealth * 0.40f;
            sim.ApplyModifier<InvisibleModifier>(hei, hei, 3.0f, isDirect: true);
            r.CooldownRemaining = 0f;
            Assert.AreEqual(3, r.EvaluateLightningConditions(sim, hei, foe, out _));
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, foe.Id, foe.Position)));
            Run(sim, 1.10);
            Assert.IsTrue(r.IsSingleTargetLock);
            Assert.AreEqual(3, r.StormLightningStacks);
            Assert.AreEqual(4, net.Daggers.Count, "targeted Red 1 R at 3+ lightnings without Yellow 4 must scatter 4 daggers around target");
            for (int i = 0; i < net.Daggers.Count; i++)
                Assert.AreEqual(HeiTalents.AoERDaggerRingRadius, Vector2.Distance(foe.Position, net.Daggers[i].Position), 20f);

            // Unlock Yellow 4 (max 6 daggers) -> AoE Red 1 R now scatters 6 daggers!
            Run(sim, 1.80);
            net.OnRoundReset(sim, hei);
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.DaggerNetwork));
            hei.Position = Vector2.Zero;
            r.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, hei.Id, Vector2.Zero)));
            Run(sim, 1.10);
            Assert.AreEqual(6, net.Daggers.Count, "With Yellow 4 (6 max daggers), Red 1 R must scatter 6 daggers");
        }

        [Test]
        public void Red1_R_CastableFromAirborneW_BothTargetedAndAoE_PreservesHeightAndEnforcesRange()
        {
            var nav = CreateGrid(addWall: true);
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, new Vector2(-420f, 0f), 2000f, 330f, Loadouts.Hei);
            var foe = sim.Spawn(1, new Vector2(-100f, 220f), 4000f, 300f, Loadouts.Proto);
            var farFoe = sim.Spawn(1, new Vector2(-1200f, 0f), 4000f, 300f, Loadouts.Proto);

            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.ContractorJudgment));

            var r = HeiR.Of(hei);
            var w = HeiW.Of(hei);
            var net = HeiDaggerNetwork.Of(hei);
            int rIdx = hei.Abilities.ToList().IndexOf(r);
            net.Charges = 0;

            // Launch W into airborne flight.
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, new Vector2(192f, 0f), 320f)));
            for (int t = 0; t < TestTime.Ticks(0.7); t++)
            {
                sim.Step();
                if (w.State == HeiGrappleState.Pulling && sim.UnitHeight(hei) > 40f) break;
            }
            Assert.IsTrue(w.IsAirborne);
            Assert.IsTrue(r.CanCastRFromW(hei));
            Assert.IsTrue(r.CanUseInCurrentState(sim, hei));

            // Non-targeted and self-targeted R while airborne in W must be REJECTED without dropping W (airborne W -> R is enemy-only!).
            Assert.IsTrue(r.RequiresUnitTargetFor(hei));
            Assert.IsFalse(r.AllowsSelfTarget(hei));
            Assert.IsFalse(r.AllowsOptionalUnitTarget(hei));
            Assert.IsFalse(sim.Apply(hei, Order.Cast(rIdx, hei.Position)),
                "Airborne W -> non-targeted R must be rejected without cancelling W");
            Assert.IsFalse(sim.Apply(hei, Order.CastOn(rIdx, hei.Id, hei.Position)),
                "Airborne W -> self-targeted R must be rejected without cancelling W");
            Assert.IsTrue(w.IsAirborne);

            // Out-of-range enemy (< 4 stacks) while airborne in W must reject cleanly without cancelling W!
            Assert.Less(r.EvaluateLightningConditions(sim, hei, farFoe, out _), 4);
            Assert.IsFalse(sim.Apply(hei, Order.CastOn(rIdx, farFoe.Id, farFoe.Position)),
                "Airborne W -> targeted R beyond 450 u with < 4 lightnings must be rejected without dropping W");
            Assert.IsTrue(w.IsAirborne);

            // In-range enemy within 450 u while airborne in W cancels W, preserves mid-air height across 0.8 s windup, and vanishes onto foe!
            float heightBeforeR = sim.UnitHeight(hei);
            Assert.Greater(heightBeforeR, 40f);
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, foe.Id, foe.Position)));
            Assert.AreSame(r, hei.Casting);
            Assert.IsTrue(r.CastFromW, "R cast from airborne W must flag CastFromW");
            Assert.IsTrue(r.CastIsTargeted);
            Assert.AreEqual(HeiGrappleState.Idle, w.State, "casting R from W must cleanly cancel W");
            Assert.AreEqual(heightBeforeR, sim.UnitHeight(hei), 1e-2f, "airborne R cast must preserve mid-air height during windup");

            // Snapshot round-trip during mid-air R windup preserves CastFromW and CastAirHeight cleanly!
            var castMirror = new Simulation(isAuthority: false, nav: nav);
            var castSnap = Snapshot(sim);
            Restore(castMirror, castSnap);
            CollectionAssert.AreEqual(castSnap, Snapshot(castMirror));
            Assert.IsTrue(HeiR.Of(castMirror.GetUnit(hei.Id)).CastFromW);
            Assert.AreEqual(r.CastAirHeight, HeiR.Of(castMirror.GetUnit(hei.Id)).CastAirHeight, 1e-3f);

            Run(sim, 0.85);
            Assert.IsTrue(r.Vanished);
            Assert.AreEqual(foe.Id, r.LockedTargetId);
            Assert.AreEqual(net.EffectiveMaxCharges(hei), net.Charges, "airborne Red 1 R execute must refill all dagger charges");

            Run(sim, 1.50);
            Assert.IsFalse(r.Vanished);

            // W's 0.2 s cast windup and post-landing Sliding must NOT count as airborne W!
            r.CooldownRemaining = 0f;
            hei.Position = new Vector2(-420f, 0f);
            w.RefillCharges(hei);
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, new Vector2(192f, 0f), 320f)));
            Assert.AreSame(w, hei.Casting);
            Assert.IsFalse(r.CanCastRFromW(hei), "W cast windup must NOT trigger airborne W cast");

            for (int t = 0; t < TestTime.Ticks(2.5); t++)
            {
                sim.Step();
                if (w.State == HeiGrappleState.Sliding) break;
            }
            Assert.AreEqual(HeiGrappleState.Sliding, w.State);
            Assert.IsFalse(r.CanCastRFromW(hei), "Post-W Sliding must NOT trigger airborne W cast");

            // Low-anchor W pull (IsGroundPulling) must ALSO allow targeted R cleanly without getting blocked!
            r.CooldownRemaining = 0f;
            w.CancelActive(sim, hei);
            w.RefillCharges(hei);
            hei.Position = new Vector2(-420f, 0f);
            foe.Position = new Vector2(-120f, 0f);
            foe.Health = foe.MaxHealth;
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, new Vector2(192f, 0f), 95f))); // Low anchor (< 210 u) -> IsGroundPulling
            for (int t = 0; t < TestTime.Ticks(0.7); t++)
            {
                sim.Step();
                if (w.IsGroundPulling) break;
            }
            Assert.IsTrue(w.IsGroundPulling, "Low anchor grapple must enter ground-pull state");
            Assert.IsTrue(r.CanCastRFromW(hei), "Low-anchor W pull must allow targeted R instead of dead-zoning it");
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, foe.Id, foe.Position)),
                "Targeted R during low-anchor W pull must cancel W and start casting immediately");
            Assert.AreSame(r, hei.Casting);
            Assert.IsFalse(r.CastFromW, "Low-anchor ground pull R cast must settle on ground instead of floating");
        }

        [Test]
        public void Red1_R_TwoLightnings_DeliversSevenPureStrikesPlusFinisherInOneSingleImpact_WithSnapshotRoundTrip()
        {
            var nav = CreateGrid();
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var target = sim.Spawn(1, new Vector2(300f, 0f), 4000f, 300f, Loadouts.Proto);
            target.BaseMagicResistance = 0.50f; // High MR (50%) proves 7 strikes deal PURE damage while finisher stays magical!
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.ContractorJudgment));

            var r = HeiR.Of(hei);
            int rIdx = hei.Abilities.ToList().IndexOf(r);

            // 2 lightnings: isolated (no ally) + unseen (targeted Red 1 R keeps stealth throughout cast windup!).
            sim.ApplyModifier<InvisibleModifier>(hei, hei, 3.0f, isDirect: true);
            Assert.AreEqual(2, r.EvaluateLightningConditions(sim, hei, target, out byte condMask));
            Assert.AreNotEqual(0, condMask & HeiR.CondIsolated);
            Assert.AreNotEqual(0, condMask & HeiR.CondUnseen);

            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, target.Id, target.Position)));
            Assert.IsTrue(hei.IsInvisible, "Targeted Red 1 R must preserve invisibility on cast start.");
            Assert.AreEqual(2, r.CastLightningStacks, "Condition 3 (unseen) must be captured on targeted R cast start.");

            // Halfway through the 0.8 s windup Hei must STILL remain invisible to enemies without True Sight.
            for (int t = 0; t < TestTime.Ticks(0.40); t++) sim.Step();
            Assert.AreSame(r, hei.Casting);
            Assert.IsTrue(hei.IsInvisible, "Targeted Red 1 R must keep invisibility throughout cast windup.");
            Assert.IsFalse(sim.IsVisibleTo(hei, target), "Enemy without True Sight must not see Hei during targeted R cast.");

            bool checkedMidBurstSnap = false;
            int damageTicks = 0;
            float prevHp = target.Health;
            float burstDrop = 0f;

            for (int t = 0; t < TestTime.Ticks(2.30); t++)
            {
                sim.Step();

                if (!checkedMidBurstSnap && r.Vanished && r.AccumulatedStrikes >= 3)
                {
                    checkedMidBurstSnap = true;
                    var mirror = new Simulation(isAuthority: false, nav: nav);
                    var snap = Snapshot(sim);
                    Restore(mirror, snap);
                    CollectionAssert.AreEqual(snap, Snapshot(mirror));
                    Assert.AreEqual(r.AccumulatedStrikes, HeiR.Of(mirror.GetUnit(hei.Id)).AccumulatedStrikes);
                    Assert.AreEqual(2, HeiR.Of(mirror.GetUnit(hei.Id)).StormLightningStacks);
                }

                if (r.Vanished && !r.FinisherFired)
                {
                    Assert.AreEqual(4000f, target.Health, 1e-3f, "target must take ZERO HP damage while 2-lightning strikes accumulate");
                }

                if (target.Health < prevHp - 1e-3f)
                {
                    damageTicks++;
                    burstDrop = prevHp - target.Health;
                    prevHp = target.Health;
                }

                if (checkedMidBurstSnap && !r.Vanished) break;
            }

            Assert.IsTrue(checkedMidBurstSnap, "must verify mid-storm snapshot round-trip with accumulated strikes");
            Assert.AreEqual(1, damageTicks, "ALL 7 pure strikes + finisher must land in ONE SINGLE impact tick");

            float expectedPureStrikes = r.StrikeCount * r.RawStrikeDamage(hei); // 100% PURE (ignores 50% MR!)
            float expectedMagicalFinisher = r.RawFinisherDamage(hei) * (1f - target.MagicResistance); // 50% MR applies
            Assert.AreEqual(expectedPureStrikes + expectedMagicalFinisher, burstDrop, 1.5f,
                "2-lightning single impact must deal 7 PURE strikes + magical finisher");
            Assert.AreEqual(27.0f - 1.27f, r.CooldownRemaining, 0.35f, "2-lightning targeted R must have 20 + 7 = 27 s cooldown");
        }

        [Test]
        public void Red1_R_FiveLightnings_ElectrifiesWithin750_PullsAllElectrifiedWithin1500_AndFliesLinearlyOnce()
        {
            var props = new[]
            {
                new MapPropDef(0, MapPropKind.Car, new Vector2(640f, 100f), 0f, 0f, 85f, 85f, 85f, 140f),            // ~648 u <= 750 u (auto-electrified & pulled!)
                new MapPropDef(1, MapPropKind.StreetLamp, new Vector2(-950f, 120f), 0f, 0f, 40f, 40f, 40f, 420f),    // ~958 u > 750 u, NOT electrified -> ignored
                new MapPropDef(2, MapPropKind.StreetLamp, new Vector2(-1320f, -150f), 0f, 0f, 40f, 40f, 40f, 420f),  // ~1328 u <= 1500 u, pre-electrified -> pulled!
                new MapPropDef(3, MapPropKind.Bench, new Vector2(300f, -80f), 0f, 0f, 60f, 60f, 60f, 90f),           // non-conductive within 750 u -> ignored
                new MapPropDef(4, MapPropKind.Manhole, new Vector2(1750f, 0f), 0f, 0f, 45f, 45f, 45f, 12f),          // > 1500 u even if electrified -> ignored
            };
            var nav = CreateGrid(props: props);
            var sim = new Simulation(isAuthority: true, nav: nav);
            sim.StartMatch(new Vector2(-2400f, 0f), new Vector2(2400f, 0f), Vector2.Zero, startRoundImmediately: true, buyTime: 0f);
            sim.Rounds.RoundNumber = 2; // Night (Cond 4)!

            var hei = sim.Spawn(0, new Vector2(-260f, 0f), 2000f, 330f, Loadouts.Hei);
            var host = sim.Spawn(1, Vector2.Zero, 6000f, 300f, Loadouts.Proto);
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.ContractorJudgment));

            var r = HeiR.Of(hei);
            int rIdx = hei.Abilities.ToList().IndexOf(r);

            // First targeted R cast marks host so Condition 5 ("R already cast on this enemy this round") is active!
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, host.Id, host.Position)));
            Run(sim, 2.60);
            Assert.IsFalse(r.Vanished, "priming targeted R storm must have completed");
            Assert.IsTrue(r.HasTargetedEnemyBefore(host.Id));

            // Set up all 5 conditions: <50% HP + isolated + unseen (invis) + night (Round 2) + Cond 5!
            r.CooldownRemaining = 0f;
            hei.Position = new Vector2(-1800f, 0f); // cross-map cast via Cond 4+ global range!
            host.Position = Vector2.Zero;
            host.Health = host.MaxHealth * 0.40f;
            sim.ApplyModifier<InvisibleModifier>(hei, hei, 3.0f, isDirect: true);
            Assert.AreEqual(5, r.EvaluateLightningConditions(sim, hei, host, out _));

            // Pre-electrify prop #2 (1328 u) and out-of-range prop #4 (1750 u); leave #0 (648 u) and #1 (958 u) un-electrified.
            sim.ElectrifyMapProp(2, hei, HeiTalents.DaggerPropElectrifyDuration, 155f, 30f, 0f);
            sim.ElectrifyMapProp(4, hei, HeiTalents.DaggerPropElectrifyDuration, 155f, 30f, 0f);

            // Cast 5-lightning targeted R from 1800 u away -> sinks into host's shadow for up to 10 s (CD deferred until release)!
            Vector2 launchOrigin = host.Position;
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, host.Id, host.Position)));
            Run(sim, 0.85);
            Assert.IsTrue(r.ShadowActive, "5-lightning targeted R must enter enemy shadow after 0.8 s cast");
            Assert.IsFalse(r.Vanished);
            Assert.AreEqual(host.Id, r.ShadowHostId);
            Assert.AreEqual(5, r.ShadowLightningStacks);
            Assert.AreEqual(HeiTalents.RedR5ShadowMaxDuration, r.ShadowTotalDuration, 1e-3f);
            Assert.AreEqual(0f, r.CooldownRemaining, 1e-3f, "Cooldown must remain 0 while waiting inside host's shadow");
            Assert.IsTrue(hei.IsHiddenFromMap);

            // Snapshot round-trip preserves active shadow infiltration state identically.
            var shadowMirror = new Simulation(isAuthority: false, nav: nav);
            var shadowSnap = Snapshot(sim);
            Restore(shadowMirror, shadowSnap);
            CollectionAssert.AreEqual(shadowSnap, Snapshot(shadowMirror));
            var mirrorR = HeiR.Of(shadowMirror.GetUnit(hei.Id));
            Assert.IsTrue(mirrorR.ShadowActive);
            Assert.AreEqual(host.Id, mirrorR.ShadowHostId);
            Assert.AreEqual(5, mirrorR.ShadowLightningStacks);

            // Recast R (one-button, no targeting required) -> unleashes 5-lightning storm, starts 37.5 s CD, electrifies & pulls props!
            Assert.IsTrue(sim.Apply(hei, Order.Cast(rIdx, Vector2.Zero)));
            Assert.IsFalse(r.ShadowActive);
            Assert.IsTrue(r.Vanished);
            Assert.AreEqual(5, r.StormLightningStacks);
            Assert.AreEqual(37.5f, r.CooldownRemaining, 0.25f, "5-lightning targeted R must have 20 + 17.5 = 37.5 s cooldown on release");

            Assert.IsTrue(sim.IsPropElectrified(0), "Car within 750 u must be electrified by 5-lightning R");
            Assert.IsFalse(sim.IsPropElectrified(1), "Un-electrified StreetLamp beyond 750 u must NOT be electrified");
            Assert.IsTrue(sim.IsPropElectrified(2), "Pre-electrified StreetLamp within 1500 u must stay electrified");
            Assert.IsFalse(sim.IsPropElectrified(3), "Non-conductive Bench must NOT be electrified or launched");

            Assert.AreEqual(DynamicPropState.InFlight, sim.FindDynamicProp(0)?.State, "Car within 750 u must launch");
            Assert.IsNull(sim.FindDynamicProp(1), "Un-electrified StreetLamp beyond 750 u must NOT launch");
            Assert.AreEqual(DynamicPropState.InFlight, sim.FindDynamicProp(2)?.State, "Pre-electrified StreetLamp within 1500 u must launch");
            Assert.IsNull(sim.FindDynamicProp(3), "Bench must remain untouched");
            Assert.IsNull(sim.FindDynamicProp(4), "Out-of-range Manhole (> 1500 u) must remain untouched");

            int launchedPropProjectiles = 0;
            for (int i = 0; i < sim.Projectiles.Count; i++)
            {
                var p = sim.Projectiles[i];
                if (p.MapPropId == 0 || p.MapPropId == 2)
                {
                    Assert.AreEqual(-1, p.TargetUnitId, "Launched conductive props must fly linearly once");
                    launchedPropProjectiles++;
                }
            }
            Assert.AreEqual(2, launchedPropProjectiles);

            Run(sim, 1.80);
            Assert.AreEqual(DynamicPropState.Resting, sim.FindDynamicProp(0)?.State);
            Assert.AreEqual(DynamicPropState.Resting, sim.FindDynamicProp(2)?.State);
            Assert.Less(Vector2.Distance(sim.FindDynamicProp(0).Position, launchOrigin), 120f);
            Assert.Less(Vector2.Distance(sim.FindDynamicProp(2).Position, launchOrigin), 120f);
            Assert.IsTrue(sim.IsPropElectrified(0));
            Assert.IsTrue(sim.IsPropElectrified(2));
        }

        [Test]
        public void Red1_R_FourAndFiveLightnings_ShadowInfiltration_AutoRelease_Follow_Dispel_AndHostDeath()
        {
            var nav = CreateGrid();
            var sim = new Simulation(isAuthority: true, nav: nav);
            sim.StartMatch(new Vector2(-2400f, 0f), new Vector2(2400f, 0f), Vector2.Zero, startRoundImmediately: true, buyTime: 0f);
            sim.Rounds.RoundNumber = 2; // Night (Cond 4)

            var hei = sim.Spawn(0, new Vector2(-1200f, 0f), 2000f, 330f, Loadouts.Hei);
            var host = sim.Spawn(1, new Vector2(300f, 0f), 6000f, 300f, Loadouts.Proto);
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.ContractorJudgment));

            var r = HeiR.Of(hei);
            int rIdx = hei.Abilities.ToList().IndexOf(r);

            // 1) 4-lightning cast: <50% HP + isolated + unseen (invis) + night -> enters shadow for up to 5.0 s, tracks host, blocks Move, auto-releases at 5.0 s!
            host.Health = host.MaxHealth * 0.40f;
            sim.ApplyModifier<InvisibleModifier>(hei, hei, 3.0f, isDirect: true);
            Assert.AreEqual(4, r.EvaluateLightningConditions(sim, hei, host, out _));
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, host.Id, host.Position)));
            Run(sim, 0.85);
            Assert.IsTrue(r.ShadowActive);
            Assert.AreEqual(HeiTalents.RedR4ShadowMaxDuration, r.ShadowTotalDuration, 1e-3f);
            Assert.AreEqual(0f, r.CooldownRemaining, 1e-3f);
            Assert.IsFalse(sim.Apply(hei, Order.Move(new Vector2(0f, 500f))), "Move orders must be blocked while inside host's shadow");

            // Host moves away -> Hei follows inside shadow via FollowAfterDashes.
            Assert.IsTrue(sim.Apply(host, Order.Move(new Vector2(600f, 200f))));
            Run(sim, 0.60);
            Assert.IsTrue(r.ShadowActive);
            Assert.Less(Vector2.Distance(hei.Position, host.Position), 5f, "Hei must follow host while riding in their shadow");

            // Wait out remaining 5.0 s shadow window -> auto-releases 4-lightning storm and starts 34.0 s cooldown!
            float hpBeforeAutoRelease = host.Health;
            Run(sim, 4.55);
            Assert.IsFalse(r.ShadowActive, "Shadow infiltration must auto-release when 5.0 s timer expires");
            Assert.IsTrue(r.Vanished, "Auto-release must launch the 4-lightning storm");
            Assert.AreEqual(4, r.StormLightningStacks);
            Assert.AreEqual(34.0f, r.CooldownRemaining, 0.35f, "Auto-release at 4 stacks must start 34.0 s cooldown");
            Run(sim, 1.60);
            Assert.IsFalse(r.Vanished);
            Assert.Less(host.Health, hpBeforeAutoRelease);
            Assert.AreEqual(4, HeiRMarkModifier.Of(host, hei)?.Stacks);

            // 2) 5-lightning cast (Cond 5 now active): 10.0 s max shadow -> enemy Dispel ejects Hei cleanly with CueDispelBroken and 37.5 s CD!
            r.CooldownRemaining = 0f;
            host.Health = host.MaxHealth * 0.40f;
            sim.ApplyModifier<InvisibleModifier>(hei, hei, 3.0f, isDirect: true);
            Assert.AreEqual(5, r.EvaluateLightningConditions(sim, hei, host, out _));
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, host.Id, host.Position)));
            Run(sim, 0.85);
            Assert.IsTrue(r.ShadowActive);
            Assert.AreEqual(HeiTalents.RedR5ShadowMaxDuration, r.ShadowTotalDuration, 1e-3f);

            int eventsBeforeDispel = sim.Events.Count;
            sim.Dispel(host, strong: false);
            Assert.IsFalse(r.ShadowActive, "Dispel on host must eject Hei from shadow");
            Assert.IsFalse(r.Vanished, "Dispel ejection must NOT unleash the storm");
            Assert.AreEqual(37.5f, r.CooldownRemaining, 0.1f, "Dispel ejection at 5 stacks must start 37.5 s cooldown");
            bool sawDispelCue = false;
            for (int i = eventsBeforeDispel; i < sim.Events.Count; i++)
                if (sim.Events[i].Kind == SimEventKind.AbilityCue && sim.Events[i].UnitId == hei.Id && sim.Events[i].SecondaryId == HeiR.CueDispelBroken)
                    sawDispelCue = true;
            Assert.IsTrue(sawDispelCue, "Dispel ejection must emit CueDispelBroken");

            // 3) Host death while inside shadow -> BreakShadow ejects Hei with CueShadowBroken and starts cooldown.
            Run(sim, 0.20); // wait out ReappearLock (0.12 s) from dispel ejection
            r.CooldownRemaining = 0f;
            host.Health = host.MaxHealth * 0.40f;
            Assert.AreEqual(4, r.EvaluateLightningConditions(sim, hei, host, out _)); // unseen off, Cond 5 on = 4 stacks
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, host.Id, host.Position)));
            Assert.AreSame(r, hei.Casting);
            Run(sim, 0.85);
            Assert.IsTrue(r.ShadowActive);

            int eventsBeforeKill = sim.Events.Count;
            sim.ApplyDamage(hei, host, host.Health + 100f);
            sim.Step();
            Assert.IsFalse(r.ShadowActive, "Host death must end shadow infiltration");
            Assert.IsFalse(r.Vanished);
            Assert.AreEqual(34.0f, r.CooldownRemaining, 0.25f, "Host death break at 4 stacks must start 34.0 s cooldown");
            bool sawBrokenCue = false;
            for (int i = eventsBeforeKill; i < sim.Events.Count; i++)
                if (sim.Events[i].Kind == SimEventKind.AbilityCue && sim.Events[i].UnitId == hei.Id && sim.Events[i].SecondaryId == HeiR.CueShadowBroken)
                    sawBrokenCue = true;
            Assert.IsTrue(sawBrokenCue, "Host death must emit CueShadowBroken");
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
            Assert.AreEqual(5.0f, HeiTalents.RedR5PropElectrifyDuration, 1e-4f, "Red 1 R prop electrification must last 5.0 s");
            Assert.AreEqual(0f, q.PropShockStun, 1e-4f, "Q electrified props must not micro-stun");
            Assert.AreEqual(0f, HeiTalents.DaggerPropElectrifyStun, 1e-4f, "Dagger electrified props must not micro-stun");
            Assert.AreEqual(0f, HeiTalents.ShadowDoubleElectrifyStun, 1e-4f, "E ShadowDouble electrified props must not micro-stun");
            Assert.AreEqual(0f, HeiTalents.RedR5PropShockStun, 1e-4f, "Red 1 R electrified props must not micro-stun");

            // Enemy standing near an electrified prop takes shock damage without any StunModifier.
            var victim = sim.Spawn(1, new Vector2(320f, 140f), 3000f, 300f, Loadouts.Proto);

            // Throw dagger away from Car to check 7.0 s dagger lifetime independently.
            Assert.IsTrue(sim.Apply(hei, Order.AttackMove(new Vector2(-300f, 0f))));
            Run(sim, 0.35);
            Assert.AreEqual(1, net.Daggers.Count, "Dagger must plant");
            Run(sim, 6.40);
            Assert.AreEqual(1, net.Daggers.Count, "Dagger must still be alive before 7.0 s");
            Run(sim, 0.80);
            Assert.AreEqual(0, net.Daggers.Count, "Dagger must expire after 7.0 s");

            // Enable prop targeting on Q, then electrify Car via Q -> lasts 6.0 s and shocks nearby enemy with 99% slow (no micro-stun).
            int qIdx = hei.Abilities.ToList().IndexOf(q);
            Assert.IsTrue(sim.ToggleAbilityMode(hei, qIdx));
            float victimHpBefore = victim.Health;
            Assert.IsTrue(sim.Apply(hei, Order.Cast(qIdx, new Vector2(320f, 0f))));
            bool sawShockStun = false;
            bool saw99Slow = false;
            for (int tick = 0; tick < TestTime.Ticks(0.40); tick++)
            {
                sim.Step();
                if (victim.IsStunned) sawShockStun = true;
                var slow = ElectrifiedPropSlowModifier.Of(victim);
                if (slow != null && slow.SlowPercent >= 98.9f && victim.CurrentMoveSpeed <= 5f)
                    saw99Slow = true;
            }
            Assert.IsTrue(sim.IsPropElectrified(0), "Car must be electrified by Q");
            Assert.IsTrue(sim.TryGetElectrifiedProp(0, out var ep));
            Assert.AreEqual(99f, ep.ShockSlowPercent, 1e-3f);
            Assert.AreEqual(0.45f, ep.ShockSlowDuration, 1e-3f);
            Assert.Less(victim.Health, victimHpBefore, "Electrified Car must still deal shock damage to nearby enemy");
            Assert.IsFalse(sawShockStun, "Electrified Car shock must not micro-stun nearby enemy");
            Assert.IsTrue(saw99Slow, "Electrified Car shock must apply 99% movement slow instead of micro-stun");

            // Snapshot round-trip preserves electrified prop slow fields & active debuff.
            var mirror = new Simulation(isAuthority: false, nav: nav);
            using (var ms = new System.IO.MemoryStream())
            {
                using (var w = new System.IO.BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true)) sim.WriteState(w);
                ms.Position = 0;
                using (var r = new System.IO.BinaryReader(ms)) mirror.ReadState(r);
            }
            Assert.IsTrue(mirror.TryGetElectrifiedProp(0, out var mirrorEp));
            Assert.AreEqual(99f, mirrorEp.ShockSlowPercent, 1e-3f);
            Assert.AreEqual(0.45f, mirrorEp.ShockSlowDuration, 1e-3f);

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

            // 3) Q tether also allows Master W seal escape (dispels tether and teleports cleanly).
            SealShortTeleport.Of(victimMaster).CooldownRemaining = 0f;
            hei.Position = new Vector2(-300f, 0f);
            victim.Position = new Vector2(100f, 0f);
            Assert.IsTrue(sim.Apply(hei, Order.Cast(qIdx, victim.Position)));
            Run(sim, 0.45);
            Assert.IsNotNull(HeiWireTetherModifier.Of(victim));
            Assert.IsFalse(victim.IsTeleportLocked, "Hei Q tether must NOT block teleports / Master W seal");
            Assert.IsTrue(sim.Apply(victim, Order.Cast(1, new Vector2(100f, 450f)).WithMaster()), "Master W seal must be castable during Q tether");
            Assert.IsNull(HeiWireTetherModifier.Of(victim), "Master W seal must dispel Hei Q tether");
            Assert.Greater(Vector2.Distance(victim.Position, new Vector2(100f, 0f)), 250f);
        }

        [Test]
        public void HeiE_CastableFromAirborneW_StaysAirborneAndResumesGlide_GrantsAmbushAndRoundTripsSnapshot()
        {
            var nav = CreateGrid(addWall: true);
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, new Vector2(-420f, 0f), 2000f, 330f, Loadouts.Hei);
            var w = HeiW.Of(hei);
            var e = HeiE.Of(hei);
            int eIdx = hei.Abilities.ToList().IndexOf(e);

            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, new Vector2(192f, 0f), 320f)));
            for (int t = 0; t < TestTime.Ticks(0.7); t++)
            {
                sim.Step();
                if (w.State == HeiGrappleState.Pulling && sim.UnitHeight(hei) > 85f) break;
            }
            Assert.IsTrue(w.IsAirborne);
            Assert.IsTrue(HeiE.CanCastFromW(hei));
            Assert.IsTrue(e.CanUseInCurrentState(sim, hei));

            float airH = sim.UnitHeight(hei);
            Assert.Greater(airH, 85f);
            Assert.IsTrue(sim.Apply(hei, Order.Cast(eIdx, new Vector2(600f, 0f))));
            Assert.AreSame(e, hei.Casting);
            Assert.AreEqual(HeiGrappleState.Idle, w.State, "airborne E must cleanly hand off from W");
            Assert.AreEqual(airH, e.LaunchHeight, 1e-2f);
            Assert.AreEqual(airH, sim.UnitHeight(hei), 1e-2f);

            var mirror = new Simulation(isAuthority: false, nav: nav);
            var snap = Snapshot(sim);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            Assert.AreEqual(airH, HeiE.Of(mirror.GetUnit(hei.Id)).LaunchHeight, 1e-2f);

            // Mid-dash: Hei MUST stay at full airborne height (never dropping to ground during E)!
            Run(sim, 0.16);
            Assert.IsNotNull(hei.Dash, "airborne E must start mid-air shadow dash");
            Assert.IsTrue(hei.IsInvisible);
            Assert.AreEqual(airH, sim.UnitHeight(hei), 1e-2f, "airborne E must NOT drop to the ground during dash");

            // Right after dash finishes: Hei resumes airborne W gliding at height with ambush active!
            for (int t = 0; t < TestTime.Ticks(0.45) && hei.Dash != null; t++)
                sim.Step();
            Assert.IsNull(hei.Dash);
            Assert.AreEqual(HeiGrappleState.Gliding, w.State, "airborne E must seamlessly resume W air gliding instead of dropping to ground");
            Assert.Greater(sim.UnitHeight(hei), airH * 0.85f, "Hei must stay airborne right after airborne E completes");
            Assert.IsNotNull(HeiAmbushModifier.Of(hei), "airborne E must grant ambush window on completion");
            Assert.IsTrue(hei.IsInvisible, "resuming W glide after airborne E must preserve E invisibility");

            // Eventually gliding naturally lands safely on walkable terrain.
            Run(sim, 1.50);
            Assert.AreEqual(0f, sim.UnitHeight(hei), 1e-2f);
            Assert.IsTrue(nav.IsWalkablePoint(hei.Position.X, hei.Position.Y), "post-E glide must land on walkable terrain");
        }

        [Test]
        public void Yellow3_AirVolley_AirborneW_T_WindupPlunges_ExpandingWaveShocks3xAndElectrifies2000_AndTurnsOffLightsAtNight()
        {
            var props = new[]
            {
                new MapPropDef(0, MapPropKind.Car, new Vector2(1500f, 0f), 0f, 0f, 85f, 85f, 85f, 140f),          // ~1800 u <= 2000 u -> electrified by passing wave
                new MapPropDef(1, MapPropKind.StreetLamp, new Vector2(-1950f, 1850f), 0f, 0f, 40f, 40f, 40f, 420f), // > 2000 u -> ignored
                new MapPropDef(2, MapPropKind.Bench, new Vector2(-200f, 120f), 0f, 0f, 60f, 60f, 60f, 90f),        // non-conductive -> ignored
            };
            var nav = CreateGrid(addWall: true, props: props);
            var sim = new Simulation(isAuthority: true, nav: nav);
            sim.StartMatch(new Vector2(-2400f, 0f), new Vector2(2400f, 0f), Vector2.Zero, startRoundImmediately: true, buyTime: 0f);
            sim.Rounds.RoundNumber = 1; // Day/Sunset first

            var hei = sim.Spawn(0, new Vector2(-380f, 0f), 2000f, 330f, Loadouts.Hei);
            var foe = sim.Spawn(1, new Vector2(-220f, 60f), 4000f, 300f, Loadouts.Proto);
            var waveFoe = sim.Spawn(1, new Vector2(680f, 0f), 4000f, 300f, Loadouts.Proto); // ~950 u away: outside 320 u slam, swept by wave!
            var w = HeiW.Of(hei);
            var t = HeiT.Of(hei);
            var tAir = HeiTAirDrop.Of(hei);
            int tIdx = hei.Abilities.ToList().IndexOf(t);
            Assert.IsNotNull(tAir);
            Assert.AreEqual(3.50f, tAir.SlamDamageAgiMult, 1e-4f, "Airborne T close-range slam multiplier must be 3.50x AGI");

            // Launch W into airborne flight WITHOUT Yellow 3 -> T is rejected.
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, new Vector2(192f, 0f), 320f)));
            for (int i = 0; i < TestTime.Ticks(0.7); i++)
            {
                sim.Step();
                if (w.State == HeiGrappleState.Pulling && sim.UnitHeight(hei) > 50f) break;
            }
            Assert.IsTrue(w.IsAirborne);
            Assert.IsFalse(sim.Apply(hei, Order.Cast(tIdx, hei.Position)), "Airborne W + T must be blocked without Yellow 3");

            // Unlock Yellow 3 AirVolley -> T swaps to separate HeiTAirDrop skill!
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.AirVolley));
            Assert.AreSame(tAir, t.ActiveForm(sim, hei));
            Assert.AreSame(tAir, t.AltSlotAbility(sim, hei));

            // 1) Daytime plunge: starts with brief mid-air windup -> slams -> expanding wave progressively electrifies props & multi-shocks enemies!
            foe.Position = hei.Position + new Vector2(60f, 0f);
            waveFoe.Position = hei.Position + new Vector2(920f, 0f);
            float hpBefore = foe.Health;
            float waveFoeHpBefore = waveFoe.Health;
            Assert.IsTrue(sim.Apply(hei, Order.Cast(tIdx, hei.Position)));
            Assert.IsTrue(w.AirTDropActive);
            Assert.IsTrue(w.IsAirTDropWindup, "Airborne T must briefly wind up in mid-air before plunging");
            Assert.AreEqual(HeiGrappleState.Diving, w.State);
            Assert.AreEqual(30.0f, tAir.CooldownRemaining, 0.1f, "Airborne T must use its own 30 s cooldown");
            Assert.AreEqual(0f, t.CooldownRemaining, 1e-4f, "Ground T cooldown must stay independent");

            // Step until touchdown: wave starts at 0 u -> far prop #0 (~1800 u) and waveFoe (~920 u) are NOT hit yet!
            bool sawPlunge = false;
            bool landed = false;
            for (int i = 0; i < TestTime.Ticks(0.90); i++)
            {
                sim.Step();
                if (w.IsAirTDropPlunging) sawPlunge = true;
                if (tAir.WaveActive)
                {
                    landed = true;
                    break;
                }
            }
            Assert.IsTrue(sawPlunge, "Windup must transition into downward plunge");
            Assert.IsTrue(landed, "Plunge must land and launch the expanding electric wave");
            Assert.AreEqual(HeiGrappleState.Idle, w.State);
            Assert.IsFalse(w.AirTDropActive);
            Assert.Less(foe.Health, hpBefore, "Airborne T slam must damage nearby enemy immediately on touchdown");
            Assert.AreEqual(sim.EstimateHitDamage(hei, foe, hei.Agility * HeiTalents.AirTDropSlamAgiMult, magical: true), hpBefore - foe.Health, 0.5f,
                "Airborne T close-range slam must deal 3.50x AGI magical damage on touchdown");
            Assert.IsTrue(foe.IsStunned, "Airborne T slam must stun nearby enemy immediately on touchdown");
            Assert.AreEqual(waveFoeHpBefore, waveFoe.Health, 1e-3f, "Mid-range enemy must NOT take wave damage before the wave reaches them");
            Assert.IsFalse(sim.IsPropElectrified(0), "Far conductive prop (~1800 u) must NOT be electrified before the wave sweeps over it");
            Assert.IsFalse(sim.AreNightLightsDisabled, "Daytime plunge must NOT trigger night lights-out");

            // Step the wave across the arena: track waveFoe shock hits & verify mid-wave snapshot round-trip!
            int waveFoeDamageTicks = 0;
            float prevWaveFoeHp = waveFoe.Health;
            bool checkedMidWaveSnap = false;
            for (int i = 0; i < TestTime.Ticks(1.50); i++)
            {
                sim.Step();
                if (waveFoe.Health < prevWaveFoeHp - 1e-3f)
                {
                    waveFoeDamageTicks++;
                    prevWaveFoeHp = waveFoe.Health;
                    if (!checkedMidWaveSnap && tAir.WaveActive)
                    {
                        checkedMidWaveSnap = true;
                        var waveMirror = new Simulation(isAuthority: false, nav: nav);
                        var waveSnap = Snapshot(sim);
                        Restore(waveMirror, waveSnap);
                        CollectionAssert.AreEqual(waveSnap, Snapshot(waveMirror));
                        Assert.IsTrue(HeiTAirDrop.Of(waveMirror.GetUnit(hei.Id)).WaveActive);
                    }
                }
            }

            Assert.IsTrue(checkedMidWaveSnap, "Mid-wave snapshot round-trip must preserve active wave & multi-shock targets");
            Assert.AreEqual(HeiTalents.AirTDropWaveShockHits, waveFoeDamageTicks,
                "Expanding electric wave must shock an enemy it passes through 3 distinct times");
            Assert.IsFalse(waveFoe.IsStunned, "Wave shocks outside 320 u slam must slow, not stun");
            Assert.IsFalse(tAir.WaveActive, "Wave must complete after reaching 2000 u");
            Assert.IsTrue(sim.IsPropElectrified(0), "Conductive prop within 2000 u must be electrified once the wave passes");
            Assert.IsFalse(sim.IsPropElectrified(1), "Conductive prop beyond 2000 u must NOT be electrified");
            Assert.IsFalse(sim.IsPropElectrified(2), "Non-conductive prop must NOT be electrified");

            // 2) Nighttime plunge (Round 2): ALSO extinguishes arena night lights + round-trips snapshot + clears on OnRoundReset!
            sim.Rounds.RoundNumber = 2;
            Assert.IsTrue(sim.IsNight);
            tAir.CooldownRemaining = 0f;
            w.RefillCharges(hei);
            hei.Position = new Vector2(-380f, 0f);
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, new Vector2(192f, 0f), 320f)));
            for (int i = 0; i < TestTime.Ticks(0.7); i++)
            {
                sim.Step();
                if (w.State == HeiGrappleState.Pulling && sim.UnitHeight(hei) > 50f) break;
            }
            Assert.IsTrue(sim.Apply(hei, Order.Cast(tIdx, hei.Position)));
            Run(sim, 0.85);
            Assert.IsTrue(sim.AreNightLightsDisabled, "Nighttime plunge must shut off arena lighting");
            Assert.Greater(tAir.LightsOutRemaining, 10f);

            var mirror = new Simulation(isAuthority: false, nav: nav);
            var snap = Snapshot(sim);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            Assert.IsTrue(mirror.AreNightLightsDisabled);
            Assert.AreEqual(tAir.LightsOutRemaining, HeiTAirDrop.Of(mirror.GetUnit(hei.Id)).LightsOutRemaining, 1e-2f);

            tAir.OnRoundReset(sim, hei);
            Assert.IsFalse(sim.AreNightLightsDisabled, "Round reset must clear lights-out state");
            Assert.IsFalse(tAir.WaveActive, "Round reset must clear any active electric wave");
        }

        [Test]
        public void Yellow2_FakeDeath_DaggersAndFPierceBuildings_AndDaggersGrantTeamVision_WhileYellow4SpeedsRecharge()
        {
            var nav = CreateGrid(addWall: true); // Sight-blocking building wall at x in [128, 320], y in [-512, 512]
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, new Vector2(-80f, 0f), 2000f, 330f, Loadouts.Hei);
            var enemy = sim.Spawn(1, new Vector2(540f, 0f), 4000f, 300f, Loadouts.Proto);
            var net = HeiDaggerNetwork.Of(hei);
            var f = HeiF.Of(hei);
            int fIdx = hei.Abilities.ToList().IndexOf(f);

            // Solid wall blocks sight between Hei (-80, 0) and enemy (540, 0).
            Assert.IsFalse(sim.IsVisibleTo(enemy, hei), "Wall must block Hei's sight of enemy behind it");

            // Yellow 4 (DaggerNetwork) speeds dagger recharge to 3.0 s, but does NOT grant wall-piercing or dagger vision!
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Yellow, 2));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.DaggerNetwork));
            Assert.AreEqual(6.0f, net.EffectiveChargeRestoreTime(hei), 1e-3f, "Yellow 4 dagger recharge must be 6.0 s");

            Assert.IsTrue(sim.Apply(hei, Order.AttackMove(new Vector2(540f, 0f))));
            Run(sim, 0.45);
            Assert.AreEqual(1, net.Daggers.Count);
            Assert.Less(net.Daggers[0].Position.X, 160f, "Without Yellow 2 (FakeDeath), dagger must stop on the building wall");
            Assert.IsFalse(sim.IsVisibleTo(enemy, hei), "Without Yellow 2 (FakeDeath), planted dagger must NOT grant vision");

            float foeHp0 = enemy.Health;
            Assert.IsTrue(sim.Apply(hei, Order.Cast(fIdx, enemy.Position)));
            Run(sim, 0.65);
            Assert.AreEqual(foeHp0, enemy.Health, 1e-3f, "Without Yellow 2 (FakeDeath), ground F must stop on the building wall");

            // Unlock Yellow 2 (FakeDeath): thrown daggers pierce buildings & grant vision, and ground F pierces walls!
            net.OnRoundReset(sim, hei);
            f.CooldownRemaining = 0f;
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.FakeDeath));

            // 1) Dagger pierces the building wall to plant at (480, 120) behind the wall AND reveals enemy behind the wall!
            Assert.IsTrue(sim.Apply(hei, Order.AttackMove(new Vector2(480f, 120f))));
            Run(sim, 0.45);
            Assert.AreEqual(1, net.Daggers.Count);
            Assert.Greater(net.Daggers[0].Position.X, 400f, "With Yellow 2 (FakeDeath), dagger must pierce the building wall");
            Assert.IsTrue(sim.HasTeamSight(enemy.Position, hei.Team), "With Yellow 2 (FakeDeath), planted dagger must grant team vision");
            Assert.IsTrue(sim.IsVisibleTo(enemy, hei), "With Yellow 2 (FakeDeath), planted dagger must reveal enemy behind wall");

            // 2) Ground F pierces the building wall and hits + webs enemy on the far side!
            float foeHp1 = enemy.Health;
            Assert.IsTrue(sim.Apply(hei, Order.Cast(fIdx, enemy.Position)));
            Run(sim, 0.85);
            Assert.Less(enemy.Health, foeHp1, "With Yellow 2 (FakeDeath), ground F must pierce the wall and hit enemy behind it");
            Assert.IsNotNull(HeiWebTrapModifier.Of(enemy), "With Yellow 2 (FakeDeath), wall-piercing F must weave steel web on enemy");
        }

        [Test]
        public void Red1_R_TargetedCastPreservesInvisibility_WhileNonTargetedAoEStillBreaksStealth()
        {
            var nav = CreateGrid();
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var target = sim.Spawn(1, new Vector2(300f, 0f), 4000f, 300f, Loadouts.Proto);
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.ContractorJudgment));

            var r = HeiR.Of(hei);
            int rIdx = hei.Abilities.ToList().IndexOf(r);

            // 1) Targeted R keeps invisibility during cast windup AND even if cast is cancelled before completion.
            sim.ApplyModifier<InvisibleModifier>(hei, hei, 5.0f, isDirect: true);
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, target.Id, target.Position)));
            Assert.IsTrue(r.CastIsTargeted);
            Assert.IsTrue(hei.IsInvisible, "Targeted Red 1 R cast start must preserve invisibility.");
            Run(sim, 0.40);
            Assert.AreSame(r, hei.Casting);
            Assert.IsTrue(hei.IsInvisible, "Targeted Red 1 R must keep invisibility mid-cast.");
            Assert.IsFalse(sim.IsVisibleTo(hei, target), "Enemy without True Sight must not see invisible Hei casting targeted R.");

            sim.CancelCast(hei, startCooldown: false);
            Assert.IsNull(hei.Casting);
            Assert.IsTrue(hei.IsInvisible, "Aborting targeted Red 1 R before execution must leave Hei invisible.");

            // 2) Completing targeted R breaks invisibility only upon Execute (when storm starts).
            r.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, target.Id, target.Position)));
            Assert.IsTrue(hei.IsInvisible);
            Run(sim, 0.85);
            Assert.IsTrue(r.Vanished, "Targeted R should execute after 0.8 s windup.");
            Assert.IsFalse(hei.IsInvisible, "Stealth strips once R executes into the storm.");

            // 3) Self-targeted AoE R (with Red 1) still strips invisibility immediately on cast start (and untargeted ground cast is rejected).
            Run(sim, 2.0);
            r.CooldownRemaining = 0f;
            sim.ApplyModifier<InvisibleModifier>(hei, hei, 5.0f, isDirect: true);
            Assert.IsFalse(sim.Apply(hei, Order.Cast(rIdx, hei.Position)));
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, hei.Id, hei.Position)));
            Assert.IsFalse(r.CastIsTargeted);
            Assert.IsFalse(hei.IsInvisible, "Self-targeted AoE R must still break invisibility on cast start.");
        }

        [Test]
        public void Red1R_RingDaggersAndPulledProps_StillGrant600MsElectricSurge_WhileRGrantsNoDirectHaste()
        {
            var props = new[]
            {
                new MapPropDef(0, MapPropKind.StreetLamp, new Vector2(360f, 0f), 0f, 0f, 32f, 32f, 32f, 390f),
            };
            var nav = CreateGrid(addWall: false, props: props);
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var foe = sim.Spawn(1, new Vector2(220f, 0f), 3000f, 300f, Loadouts.Proto);
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.ContractorJudgment));

            var r = HeiR.Of(hei);
            var net = HeiDaggerNetwork.Of(hei);
            int rIdx = hei.Abilities.ToList().IndexOf(r);

            // 1) Self-targeted AoE R scatters 4 ring daggers (= base max charges) and does NOT directly grant haste at center,
            //    but stepping onto a scattered dagger grants the 600 MS electric surge!
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, hei.Id, hei.Position)));
            Run(sim, 2.30);
            Assert.IsFalse(r.Vanished);
            Assert.AreEqual(HeiTalents.DaggerBaseMaxCharges, net.Daggers.Count, "AoE Red 1 R must plant 4 ring daggers without Yellow 4");
            Assert.IsNull(HeiShadowExitHasteModifier.Of(hei), "Finishing R at center must not grant direct R haste");

            var ringPos = net.Daggers[0].Position;
            hei.Position = ringPos;
            Run(sim, 0.15);
            Assert.IsNotNull(HeiShadowExitHasteModifier.Of(hei), "Touching R-scattered daggers must grant electric surge");
            Assert.AreEqual(600f, hei.CurrentMoveSpeed, 1e-2f, "Electric surge must grant 600 MS");
        }

        [Test]
        public void HeiR_CastWindup_IsInterruptedByStun_BothBaseAndRed1()
        {
            var sim = new Simulation(isAuthority: true, nav: CreateGrid());
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var foe = sim.Spawn(1, new Vector2(260f, 0f), 3000f, 300f, Loadouts.Proto);
            var r = HeiR.Of(hei);
            int rIdx = hei.Abilities.ToList().IndexOf(r);

            // 1) Base R cast windup (1.0 s) interrupted by stun -> cancels cast and starts 36 s cooldown.
            Assert.IsTrue(sim.Apply(hei, Order.Cast(rIdx, hei.Position)));
            Run(sim, 0.30);
            Assert.AreSame(r, hei.Casting);
            Assert.IsNotNull(sim.ApplyModifier<StunModifier>(hei, foe, 0.5f, isDirect: true));
            sim.Step();
            Assert.IsNull(hei.Casting, "Base HeiR cast must be interrupted by stun");
            Assert.IsFalse(r.Vanished);
            Assert.Greater(r.CooldownRemaining, 35.0f, "Stun-interrupted base R must go on cooldown");

            // 2) Red 1 targeted R cast windup (0.8 s) interrupted by stun -> cancels cast and starts cooldown.
            Run(sim, 0.60);
            r.CooldownRemaining = 0f;
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.ContractorJudgment));
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, foe.Id, foe.Position)));
            Run(sim, 0.25);
            Assert.AreSame(r, hei.Casting);
            Assert.IsNotNull(sim.ApplyModifier<StunModifier>(hei, foe, 0.5f, isDirect: true));
            sim.Step();
            Assert.IsNull(hei.Casting, "Red 1 HeiR cast must be interrupted by stun");
            Assert.IsFalse(r.Vanished);
            Assert.IsFalse(r.ShadowActive);
            Assert.Greater(r.CooldownRemaining, 19.0f, "Stun-interrupted Red 1 R must go on cooldown");
        }
    }
}
