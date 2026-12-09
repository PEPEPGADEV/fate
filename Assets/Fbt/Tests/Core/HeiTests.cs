using System.IO;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class HeiTests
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
            var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms)) sim.WriteState(w);
            return ms.ToArray();
        }

        static void Restore(Simulation sim, byte[] bytes)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes))) sim.ReadState(r);
        }

        static MapNavGrid CreateBuildingGrid()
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
                    bool buildingA = wx >= 320f && wx <= 576f && wy >= 128f && wy <= 448f;
                    bool buildingB = wx >= 1024f && wx <= 1280f && wy >= 384f && wy <= 640f;
                    bool blocked = buildingA || buildingB;
                    flags[y * w + x] = blocked ? MapNavGrid.NavSightBlocked : MapNavGrid.NavWalkable;
                    zones[y * w + x] = MapNavGrid.ZoneArena;
                }
            }
            return MapNavGrid.Create(w, h, cell, -2048f, -2048f, w, h, cell, flags, zones, heights);
        }

        [Test]
        public void Loadout_IsSandboxOnly_NotInPlayableHeroes()
        {
            Assert.IsFalse(Loadouts.PlayableHeroes.Contains(Loadouts.Hei));
            Assert.IsTrue(Loadouts.SandboxHeroes.Contains(Loadouts.Hei));
            Assert.IsTrue(Loadouts.IsSandboxOnly(Loadouts.Hei));
            Assert.AreEqual(Loadouts.HeiHero, Loadouts.HeroKey(Loadouts.Hei));
            Assert.IsTrue(Loadouts.IsKnownLoadout(Loadouts.Hei));
        }

        [Test]
        public void Passive_HidesHealthFromEnemies_UnlessPassivesDisabled()
        {
            var sim = new Simulation();
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 2000f, 300f, Loadouts.Ikki);

            Assert.IsTrue(hei.HidesHealthFromEnemies);
            Assert.IsFalse(enemy.HidesHealthFromEnemies);

            sim.ApplyModifier<KiritsuguBulletModifier>(hei, enemy, 1f);
            Assert.IsFalse(hei.HidesHealthFromEnemies, "passive break temporarily disables enemy health concealment");
        }

        [Test]
        public void Q_ThrowsElectricDagger_StopsOnHit_DealsNoDamage()
        {
            var sim = new Simulation();
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var enemy = sim.Spawn(1, new Vector2(450f, 0f), 2000f, 300f, Loadouts.Proto);
            var q = HeiQ.Of(hei);
            Assert.IsNotNull(q);

            Assert.IsTrue(sim.Apply(hei, Order.Cast(0, new Vector2(800f, 0f))));
            Run(sim, 0.25);
            Assert.Greater(sim.Projectiles.Count, 0, "dagger projectile should launch after cast time");
            Assert.GreaterOrEqual(q.ActiveProjectileId, 0);

            Run(sim, 0.35);
            Assert.AreEqual(0, sim.Projectiles.Count, "dagger should end on hitting target");
            Assert.AreEqual(-1, q.ActiveProjectileId);
            Assert.AreEqual(2000f, enemy.Health, 0.01f, "prototype dagger deals no damage on hit yet");
            Assert.IsFalse(enemy.IsStunned, "prototype dagger applies no stun on hit yet");
        }

        [Test]
        public void W_Has02sGroundCastpoint_AcceleratesTowardAnchor_DetachesIntoBallisticGlide_AndSlidesOnLanding()
        {
            var nav = CreateBuildingGrid();
            var sim = new Simulation(nav: nav);
            var hei = sim.Spawn(0, new Vector2(448f, -640f), 2000f, 330f, Loadouts.Hei);
            var w = HeiW.Of(hei);
            Assert.IsNotNull(w);
            Assert.AreEqual(0.2f, w.CastTime, 0.01f, "ground W castpoint must be 0.2s");

            var anchor = new Vector2(448f, 256f); // 896u straight north
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, anchor, 680f)));
            Assert.AreSame(w, hei.Casting, "ground W must enter 0.2s castpoint");
            Assert.AreEqual(HeiGrappleState.Idle, w.State, "wire must not fire before 0.2s castpoint completes");
            Assert.AreEqual(3, w.Charges);

            Run(sim, 0.22);
            Assert.IsNull(hei.Casting);
            Assert.AreEqual(HeiGrappleState.Shooting, w.State);
            Assert.AreEqual(2, w.Charges);
            Assert.IsFalse(w.IsFromAirChain);
            Assert.GreaterOrEqual(w.ActiveShootDuration, 0.05f);

            // Wait for latch into Pulling and verify real Newtonian acceleration (speed builds over time)!
            float initialPullSpeed = 0f;
            float peakPullSpeed = 0f;
            bool detachedToGlide = false;
            float detachSpeed = 0f;
            float peakHeight = 0f;
            bool sawSliding = false;
            Vector2 slideStartPos = default;

            for (int t = 0; t < TestTime.Ticks(3.0); t++)
            {
                sim.Step();
                if (w.State == HeiGrappleState.Pulling)
                {
                    float spd = w.VelXY.Length();
                    if (initialPullSpeed <= 0f) initialPullSpeed = spd;
                    if (spd > peakPullSpeed) peakPullSpeed = spd;
                }
                else if (!detachedToGlide && w.State == HeiGrappleState.Gliding)
                {
                    detachedToGlide = true;
                    detachSpeed = w.VelXY.Length();
                }
                else if (!sawSliding && w.State == HeiGrappleState.Sliding)
                {
                    sawSliding = true;
                    slideStartPos = hei.Position;
                }
                float h = sim.UnitHeight(hei);
                if (h > peakHeight) peakHeight = h;
                if (sawSliding && w.State == HeiGrappleState.Idle) break;
            }

            Assert.Greater(initialPullSpeed, 850f, "snap-pull must burst cleanly off the ground");
            Assert.Greater(peakPullSpeed, initialPullSpeed + 350f, "Newtonian rope pull must visibly accelerate along the wire");
            Assert.IsTrue(detachedToGlide, "reaching anchor must automatically detach into ballistic Gliding");
            Assert.Greater(detachSpeed, 1500f, "detach must carry high slingshot speed into ballistic glide");
            Assert.Greater(peakHeight, 180f, "rooftop grapple should lift Hei cleanly in 3D");
            Assert.IsTrue(sawSliding, "landing from ballistic glide must enter grounded Sliding inertia");
            Assert.Greater(Vector2.Distance(slideStartPos, hei.Position), 75f);
            Assert.AreEqual(HeiGrappleState.Idle, w.State);
            Assert.IsTrue(nav.IsWalkablePoint(hei.Position.X, hei.Position.Y));
        }

        [Test]
        public void W_FliesStraightThroughInteriorBuildingWithoutStopping()
        {
            var nav = CreateBuildingGrid();
            var sim = new Simulation(nav: nav);
            // Direct pull from south of buildingA straight toward its roof & over it crosses blocked cells smoothly.
            var hei = sim.Spawn(0, new Vector2(448f, -380f), 2000f, 330f, Loadouts.Hei);
            var w = HeiW.Of(hei);

            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, new Vector2(448f, 384f), 620f)));
            Run(sim, 0.35);

            bool crossedBlocked = false;
            for (int t = 0; t < TestTime.Ticks(1.5); t++)
            {
                sim.Step();
                if (w.IsAirborne && !nav.IsWalkablePoint(hei.Position.X, hei.Position.Y))
                {
                    crossedBlocked = true;
                    break;
                }
            }
            Assert.IsTrue(crossedBlocked, "direct grapple pull/glide must pass straight over/through interior building cells");
        }

        [Test]
        public void W_MidAirReGrapple_HasZeroCastpoint_PreservesVelocityAndCurvesByInertia()
        {
            var nav = CreateBuildingGrid();
            var sim = new Simulation(nav: nav);
            var hei = sim.Spawn(0, new Vector2(448f, -720f), 2000f, 330f, Loadouts.Hei);
            var w = HeiW.Of(hei);

            // Launch straight north toward buildingA.
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, new Vector2(448f, 256f), 680f)));
            Run(sim, 0.40); // 0.2s castpoint + ~0.065s shoot + ~0.135s snap-pulling north at high speed
            Assert.AreEqual(HeiGrappleState.Pulling, w.State);

            var preChainVelXY = w.VelXY;
            float preChainVelZ = w.VelZ;
            Assert.Greater(preChainVelXY.Y, 1300f, "must have built strong northward velocity");

            // Mid-air re-grapple east onto buildingB must have ZERO castpoint and preserve 100% live 3D velocity!
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, new Vector2(1152f, 512f), 780f)));
            Assert.IsNull(hei.Casting, "mid-air re-grapple must have NO castpoint and NO cast animation");
            Assert.AreEqual(HeiGrappleState.Shooting, w.State);
            Assert.IsTrue(w.IsFromAirChain);
            Assert.AreEqual(1, w.Charges);
            Assert.AreEqual(preChainVelXY.X, w.VelXY.X, 1e-2f, "mid-air chain must not snap horizontal velocity");
            Assert.AreEqual(preChainVelXY.Y, w.VelXY.Y, 1e-2f, "mid-air chain must not snap horizontal velocity");
            Assert.AreEqual(preChainVelZ, w.VelZ, 1e-2f, "mid-air chain must not snap vertical velocity");

            // After latching east, Newtonian pull accelerates eastward while preserving smooth northward inertia!
            Run(sim, 0.10);
            Assert.AreEqual(HeiGrappleState.Pulling, w.State);
            float eastEarly = w.VelXY.X;
            Assert.Greater(w.VelXY.Y, 500f, "northward inertia must curve smoothly rather than snapping sideways");
            Run(sim, 0.16);
            Assert.Greater(w.VelXY.X, eastEarly + 350f, "rope tension must accelerate Hei smoothly toward the eastern anchor");

            // Manual open-air W releases wire immediately into Gliding.
            Assert.IsTrue(sim.Apply(hei, Order.Cast(1, new Vector2(-1200f, -1200f))));
            Assert.AreEqual(HeiGrappleState.Gliding, w.State);
        }

        [Test]
        public void W_GlideAllowsSmoothRmbAirSteering_WhilePreservingMomentum()
        {
            var nav = CreateBuildingGrid();
            var sim = new Simulation(nav: nav);
            var hei = sim.Spawn(0, new Vector2(448f, -640f), 2000f, 330f, Loadouts.Hei);
            var w = HeiW.Of(hei);

            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, new Vector2(448f, 256f), 680f)));
            // Wait until auto-detach into Gliding (flying straight north).
            for (int t = 0; t < TestTime.Ticks(1.2) && w.State != HeiGrappleState.Gliding; t++)
                sim.Step();
            Assert.AreEqual(HeiGrappleState.Gliding, w.State);
            float preSteerSpeed = w.VelXY.Length();
            Assert.Greater(w.VelXY.Y, 1000f);

            // Right-click east in mid-air: must steer flight heading smoothly eastward without losing speed!
            var eastPoint = new Vector2(hei.Position.X + 1400f, hei.Position.Y);
            Assert.IsTrue(sim.Apply(hei, Order.Move(eastPoint)));
            Assert.IsTrue(w.HasGlideSteer);

            Run(sim, 0.30);
            Assert.AreEqual(HeiGrappleState.Gliding, w.State);
            Assert.Greater(w.VelXY.X, 1100f, "RMB movement order during Gliding must steer flight smoothly toward click");
            Assert.Greater(w.VelXY.Length(), preSteerSpeed * 0.80f, "air steering must preserve flight speed");
        }

        [Test]
        public void W_FliesAcrossInteriorExteriorCanal_InsideArenaBounds()
        {
            // Build a grid with an unwalkable river channel connected to the north border (so IsExterior == true!),
            // with walkable banks on BOTH sides — exactly like Fuyuki's central canal!
            const int gw = 64, gh = 64;
            const float cell = 64f;
            var flags = new byte[gw * gh];
            var zones = new byte[gw * gh];
            var heights = new float[gw * gh];
            for (int y = 0; y < gh; y++)
            {
                float wy = -2048f + (y + 0.5f) * cell;
                for (int x = 0; x < gw; x++)
                {
                    float wx = -2048f + (x + 0.5f) * cell;
                    bool canal = wx >= -128f && wx <= 128f && wy >= -640f; // touches north border!
                    bool westBuilding = wx >= -704f && wx <= -448f && wy >= -128f && wy <= 256f;
                    bool blocked = canal || westBuilding;
                    flags[y * gw + x] = blocked ? MapNavGrid.NavSightBlocked : MapNavGrid.NavWalkable;
                    zones[y * gw + x] = blocked ? MapNavGrid.ZoneOutside : MapNavGrid.ZoneArena;
                }
            }
            var nav = MapNavGrid.Create(gw, gh, cell, -2048f, -2048f, gw, gh, cell, flags, zones, heights);
            Assert.IsTrue(nav.IsExterior(0f, 64f, MapNavGrid.ZoneArena), "canal touching map border is marked IsExterior");

            var sim = new Simulation(nav: nav);
            var hei = sim.Spawn(0, new Vector2(384f, 64f), 2000f, 330f, Loadouts.Hei);
            var w = HeiW.Of(hei);

            // Grapple from east bank across the IsExterior canal onto westBuilding!
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, new Vector2(-512f, 64f), 620f)));
            Run(sim, 0.90);
            Assert.Less(hei.Position.X, -200f, "Hei W must fly cleanly across interior canals even when IsExterior is true");
        }

        [Test]
        public void W_BackwardMidAirReGrapple_FacesNewAnchorAndCarvesTightUWhipWithoutDeadStop()
        {
            var nav = CreateBuildingGrid();
            var sim = new Simulation(nav: nav);
            var hei = sim.Spawn(0, new Vector2(448f, -720f), 2000f, 330f, Loadouts.Hei);
            var w = HeiW.Of(hei);

            // Launch straight north toward buildingA.
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, new Vector2(448f, 256f), 680f)));
            Run(sim, 0.42);
            Assert.AreEqual(HeiGrappleState.Pulling, w.State);
            Assert.Greater(w.VelXY.Y, 1300f);

            // Re-grapple 180 deg straight SOUTH behind Hei!
            var rearAnchor = new Vector2(448f, -720f);
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, rearAnchor, 520f)));
            Assert.AreEqual(HeiGrappleState.Shooting, w.State);
            Assert.Less(hei.Facing.Y, -0.7f, "mid-air re-grapple must immediately turn Hei toward the rear anchor so wire throws from his hand");

            float minSpeedDuringTurn = float.PositiveInfinity;
            bool reversedSouth = false;
            for (int t = 0; t < TestTime.Ticks(0.55); t++)
            {
                sim.Step();
                if (w.State == HeiGrappleState.Pulling)
                {
                    float spd = w.VelXY.Length();
                    if (spd < minSpeedDuringTurn) minSpeedDuringTurn = spd;
                    if (w.VelXY.Y < -900f) { reversedSouth = true; break; }
                }
            }

            Assert.IsTrue(reversedSouth, "taut cable arrest must rapidly reverse flight back toward the rear anchor");
            Assert.Greater(minSpeedDuringTurn, 240f, "180 deg reversal must carve a tight U-whip instead of dead-stopping at (0,0)");
        }

        [Test]
        public void W_RejectsOpenGroundWithoutObstacle_OnLoadedNavGrid()
        {
            var nav = CreateBuildingGrid();
            var sim = new Simulation(nav: nav);
            var hei = sim.Spawn(0, new Vector2(-1200f, -1200f), 2000f, 330f, Loadouts.Hei);
            var w = HeiW.Of(hei);

            Assert.IsFalse(sim.Apply(hei, Order.Cast(1, new Vector2(-900f, -1200f))));
            Assert.AreEqual(HeiGrappleState.Idle, w.State);
            Assert.AreEqual(w.MaxCharges, w.Charges);
        }

        [Test]
        public void Snapshot_RoundTripsHeiQAndMidPullHeiW()
        {
            var nav = CreateBuildingGrid();
            var server = new Simulation(isAuthority: true, nav: nav);
            var hei = server.Spawn(0, new Vector2(448f, -640f), 2000f, 330f, Loadouts.Hei);
            Assert.IsTrue(server.Apply(hei, Order.CastVector(1, new Vector2(448f, 256f), 680f)));
            Run(server, 0.36);

            var mirror = new Simulation(isAuthority: false, nav: nav);
            var bytes = Snapshot(server);
            Restore(mirror, bytes);

            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            var sw = HeiW.Of(hei);
            var mw = HeiW.Of(mirror.GetUnit(0));
            Assert.AreEqual(HeiGrappleState.Pulling, sw.State);
            Assert.AreEqual(sw.State, mw.State);
            Assert.AreEqual(sw.Charges, mw.Charges);
            Assert.AreEqual(sw.AnchorXY, mw.AnchorXY);
            Assert.AreEqual(sw.AnchorZ, mw.AnchorZ, 1e-4f);
            Assert.AreEqual(sw.VelXY, mw.VelXY);
            Assert.AreEqual(sw.VelZ, mw.VelZ, 1e-4f);
            Assert.AreEqual(sw.CurZ, mw.CurZ, 1e-4f);
            Assert.AreEqual(sw.WireTension, mw.WireTension, 1e-4f);
            Assert.AreEqual(sw.ActiveShootDuration, mw.ActiveShootDuration, 1e-4f);
            Assert.AreEqual(sw.IsFromAirChain, mw.IsFromAirChain);
        }
    }
}
