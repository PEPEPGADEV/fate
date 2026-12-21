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
        public void Loadout_IsPlayableHero_NotSandboxOnly()
        {
            Assert.IsTrue(Loadouts.PlayableHeroes.Contains(Loadouts.Hei));
            Assert.IsTrue(Loadouts.SandboxHeroes.Contains(Loadouts.Hei));
            Assert.IsFalse(Loadouts.IsSandboxOnly(Loadouts.Hei));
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
        public void Q_DealsImpactDamage_TicksMicroStunsOver07s_TethersAndRecastPullsEnemy()
        {
            var sim = new Simulation();
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var enemy = sim.Spawn(1, new Vector2(600f, 0f), 2000f, 300f, Loadouts.Proto);
            var q = HeiQ.Of(hei);
            Assert.IsNotNull(q);
            Assert.IsNotNull(q.Recast);

            Assert.IsTrue(sim.Apply(hei, Order.Cast(0, new Vector2(800f, 0f))));
            Run(sim, 0.25);
            Assert.Greater(sim.Projectiles.Count, 0, "dagger projectile should launch after cast time");
            Assert.GreaterOrEqual(q.ActiveProjectileId, 0);

            // Wait for impact (~0.27 s travel for 600 u at 2200 u/s).
            Run(sim, 0.30);
            Assert.AreEqual(0, sim.Projectiles.Count, "dagger should end on hitting target");
            Assert.AreEqual(-1, q.ActiveProjectileId);
            float hpAfterHit = enemy.Health;
            Assert.Less(hpAfterHit, 2000f, "Q impact must deal magical damage");
            Assert.IsTrue(q.HasActiveTether);
            Assert.AreEqual(enemy.Id, q.TetheredTargetId);
            Assert.IsNotNull(HeiWireTetherModifier.Of(enemy, hei));
            Assert.AreSame(q.Recast, sim.ActiveForm(hei, 0), "Q slot must swap to pull recast while tethered");

            // Track periodic electric shock slow & damage ticks over 0.78 s (no micro-stuns!).
            bool sawStun = false;
            float minMoveSpeed = enemy.CurrentMoveSpeed;
            int shockCues = 0;
            int seenEvents = sim.Events.Count;
            for (int t = 0; t < TestTime.Ticks(0.78); t++)
            {
                sim.Step();
                for (int e = seenEvents; e < sim.Events.Count; e++)
                    if (sim.Events[e].Kind == SimEventKind.AbilityCue && sim.Events[e].SecondaryId == HeiQ.CueShockTick)
                        shockCues++;
                seenEvents = sim.Events.Count;
                if (enemy.IsStunned) sawStun = true;
                if (enemy.CurrentMoveSpeed < minMoveSpeed) minMoveSpeed = enemy.CurrentMoveSpeed;
            }
            Assert.AreEqual(q.ShockTicks, shockCues, "all electric shock ticks must fire within 0.7 s");
            Assert.IsFalse(sawStun, "Q shock ticks must NOT micro-stun the enemy");
            Assert.LessOrEqual(minMoveSpeed, 300f * 0.66f, "Q shock ticks must slow the enemy by 35%");
            Assert.Less(enemy.Health, hpAfterHit, "shock ticks must deal additional damage");
            Assert.IsTrue(q.HasActiveTether, "tether must remain active after shocks for pull recast");

            // Trigger Q recast to reel in, spin, and throw the enemy to the clicked target point (Hei's feet).
            float distBeforePull = Vector2.Distance(hei.Position, enemy.Position);
            float hpBeforePull = enemy.Health;
            Assert.IsTrue(sim.Apply(hei, Order.Cast(0, Vector2.Zero)));
            Run(sim, 1.35);

            Assert.IsFalse(q.HasActiveTether, "recast pull must consume the tether");
            Assert.IsNull(HeiWireTetherModifier.Of(enemy, hei));
            Assert.AreSame(q, sim.ActiveForm(hei, 0));
            Assert.Less(enemy.Health, hpBeforePull, "pull recast must deal jolt damage");
            float distAfterPull = Vector2.Distance(hei.Position, enemy.Position);
            Assert.Less(distAfterPull, distBeforePull - 300f, "pull recast must yank and spin-throw the tethered enemy close to Hei");
            Assert.LessOrEqual(distAfterPull, 195f, "throwing at Hei's feet clamps cleanly to minimum throw distance (180 u)");
        }

        [Test]
        public void Q_TetherBreaksOnDispel()
        {
            var sim = new Simulation();
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var enemy = sim.Spawn(1, new Vector2(450f, 0f), 2000f, 300f, Loadouts.Proto);
            var q = HeiQ.Of(hei);

            Assert.IsTrue(sim.Apply(hei, Order.Cast(0, new Vector2(600f, 0f))));
            Run(sim, 0.50);
            Assert.IsTrue(q.HasActiveTether);

            sim.Dispel(enemy, strong: false, buffs: false, debuffs: true);
            Assert.IsNull(HeiWireTetherModifier.Of(enemy, hei));
            Assert.IsFalse(q.HasActiveTether, "dispelling wire tether must close Q recast immediately");
            Assert.AreSame(q, sim.ActiveForm(hei, 0));
        }

        [Test]
        public void E_DashesThenGrants450AmbushRing_AttackTeleportsBehindAndStrikes()
        {
            var sim = new Simulation();
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var enemy = sim.Spawn(1, new Vector2(800f, 0f), 2000f, 300f, Loadouts.Proto);
            Simulation.Face(enemy, Vector2.UnitX, instant: true);
            var e = HeiE.Of(hei);
            Assert.IsNotNull(e);
            Assert.AreEqual(0f, e.AmbientRangeHintFor(hei));

            // Cast E dash east toward the enemy.
            Assert.IsTrue(sim.Apply(hei, Order.Cast(2, new Vector2(800f, 0f))));
            Run(sim, 0.40);

            Assert.Greater(hei.Position.X, 450f, "E dash must cover forward distance");
            Assert.IsNotNull(HeiAmbushModifier.Of(hei), "ambush window must activate after E dash finishes");
            Assert.AreEqual(450f, e.AmbientRangeHintFor(hei), 0.1f, "caster-visible 450 u ambush ring must appear after dash");

            // Enemy is within 450 u (~280 u away); right-click attack teleports behind enemy's back and starts windup.
            float hpBefore = enemy.Health;
            Assert.IsTrue(sim.Apply(hei, Order.AttackUnit(enemy.Id, enemy.Position)));

            Assert.IsNull(HeiAmbushModifier.Of(hei), "backstab blink must consume the ambush window");
            Assert.AreEqual(0f, e.AmbientRangeHintFor(hei));
            // Enemy faces +X, so behind their back is -X from enemy.Position.
            Assert.Less(hei.Position.X, enemy.Position.X - 110f, "Hei must teleport well behind the enemy's facing direction");
            Assert.Greater(Vector2.Dot(hei.Facing, Vector2.Normalize(enemy.Position - hei.Position)), 0.9f, "Hei must face the enemy after backstab blink");
            Assert.IsTrue(e.IsBackstabWindingUp, "backstab strike must wind up before damage/effect lands");
            Assert.AreEqual(hpBefore, enemy.Health, "damage must wait for the strike windup to match attack_2 swing");
            Assert.Greater(hei.LockRemaining, 0f);

            // Mid-windup snapshot round-trip must preserve pending backstab state.
            Run(sim, 0.06);
            Assert.IsTrue(e.IsBackstabWindingUp);
            Assert.AreEqual(hpBefore, enemy.Health);
            var mirror = new Simulation(isAuthority: false);
            var snap = Snapshot(sim);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            Assert.AreEqual(e.PendingBackstabTargetId, HeiE.Of(mirror.GetUnit(hei.Id)).PendingBackstabTargetId);
            Assert.AreEqual(e.PendingBackstabRemaining, HeiE.Of(mirror.GetUnit(hei.Id)).PendingBackstabRemaining, 1e-4f);

            // Once windup finishes, damage and CueBackstabHit land together.
            Run(sim, 0.14);
            Assert.IsFalse(e.IsBackstabWindingUp);
            Assert.Less(enemy.Health, hpBefore, "backstab strike must deal magical damage at the end of windup");
        }

        [Test]
        public void E_Dash_StopsAtBuildingWall_WithAndWithoutShadowDouble()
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
                    bool wall = wx >= 128f && wx <= 320f && wy >= -512f && wy <= 512f;
                    flags[y * w + x] = wall ? MapNavGrid.NavSightBlocked : MapNavGrid.NavWalkable;
                    zones[y * w + x] = MapNavGrid.ZoneArena;
                }
            }
            var nav = MapNavGrid.Create(w, h, cell, -2048f, -2048f, w, h, cell, flags, zones, heights);
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var e = HeiE.Of(hei);

            Assert.IsTrue(sim.Apply(hei, Order.Cast(2, new Vector2(600f, 0f))));
            for (int t = 0; t < TestTime.Ticks(0.15) && hei.Dash == null; t++)
                sim.Step();

            Assert.IsNotNull(hei.Dash, "E cast must start dash");
            Assert.AreEqual(DashTerrainMode.Stop, hei.Dash.Params.TerrainMode,
                "default E dash without ShadowDouble must use DashTerrainMode.Stop");
            Assert.IsFalse(e.HasSecondDash);
            Assert.Greater(e.CooldownRemaining, 14.5f, "without ShadowDouble, E must immediately enter 15 s cooldown");

            Run(sim, 0.35);
            Assert.IsNull(hei.Dash);
            Assert.Less(hei.Position.X, 140f, "default E dash without ShadowDouble must stop before the solid building wall");
            Assert.IsTrue(nav.IsWalkablePoint(hei.Position.X, hei.Position.Y));

            // With ShadowDouble unlocked, both the 1st and 2nd ground E dashes must also stop at the wall.
            hei.Position = Vector2.Zero;
            e.CooldownRemaining = 0f;
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.ShadowDouble));

            Assert.IsTrue(sim.Apply(hei, Order.Cast(2, new Vector2(600f, 0f))));
            for (int t = 0; t < TestTime.Ticks(0.15) && hei.Dash == null; t++)
                sim.Step();

            Assert.IsNotNull(hei.Dash, "1st ShadowDouble E cast must start dash");
            Assert.AreEqual(DashTerrainMode.Stop, hei.Dash.Params.TerrainMode,
                "1st E dash with ShadowDouble must also use DashTerrainMode.Stop");
            Assert.IsTrue(e.HasSecondDash);

            Run(sim, 0.35);
            Assert.IsNull(hei.Dash);
            Assert.Less(hei.Position.X, 140f, "1st E dash with ShadowDouble must stop before the solid building wall");

            hei.Position = Vector2.Zero;
            Assert.IsTrue(sim.Apply(hei, Order.Cast(2, new Vector2(600f, 0f))));
            for (int t = 0; t < TestTime.Ticks(0.15) && hei.Dash == null; t++)
                sim.Step();

            Assert.IsNotNull(hei.Dash, "2nd ShadowDouble E cast must start dash");
            Assert.AreEqual(DashTerrainMode.Stop, hei.Dash.Params.TerrainMode,
                "2nd E dash with ShadowDouble must use DashTerrainMode.Stop");
            Run(sim, 0.35);
            Assert.Less(hei.Position.X, 140f, "2nd E dash with ShadowDouble must stop before the solid building wall");
        }

        [Test]
        public void E_BackstabWindup_CancelledByStun_DealsNoDamage()
        {
            var sim = new Simulation();
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var enemy = sim.Spawn(1, new Vector2(800f, 0f), 2000f, 300f, Loadouts.Proto);
            var e = HeiE.Of(hei);

            Assert.IsTrue(sim.Apply(hei, Order.Cast(2, new Vector2(800f, 0f))));
            Run(sim, 0.40);

            float hpBefore = enemy.Health;
            Assert.IsTrue(sim.Apply(hei, Order.AttackUnit(enemy.Id, enemy.Position)));
            Assert.IsTrue(e.IsBackstabWindingUp);

            Run(sim, 0.05);
            sim.ApplyModifier<StunModifier>(hei, enemy, 0.40f);
            Run(sim, 0.20);
            Assert.IsFalse(e.IsBackstabWindingUp);
            Assert.AreEqual(hpBefore, enemy.Health, "stunning Hei during backstab windup must cancel the strike");
        }

        [Test]
        public void E_AttackFromOutside450_ChasesAndTriggersBackstabOnEntry_BlockedByDimensionalLock()
        {
            var sim = new Simulation();
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var enemy = sim.Spawn(1, new Vector2(1050f, 0f), 2000f, 300f, Loadouts.Proto);
            Simulation.Face(enemy, -Vector2.UnitX, instant: true);

            // Dash east to ~520; enemy at 1050 is 530 u away (> 450 u).
            Assert.IsTrue(sim.Apply(hei, Order.Cast(2, new Vector2(1000f, 0f))));
            Run(sim, 0.40);
            Assert.IsNotNull(HeiAmbushModifier.Of(hei));

            // Block teleport temporarily and verify right-click does not blink while locked.
            sim.ApplyModifier<TestTeleportLockModifier>(hei, enemy, 0.10f);
            Assert.IsTrue(sim.Apply(hei, Order.AttackUnit(enemy.Id, enemy.Position)));
            Assert.IsNotNull(HeiAmbushModifier.Of(hei), "teleport-disabled Hei must not consume ambush blink");

            // Once Dimensional Lock expires and Hei runs into 450 u, ambush triggers automatically and lands after windup.
            float hpBefore = enemy.Health;
            Run(sim, 0.70);
            Assert.IsNull(HeiAmbushModifier.Of(hei), "chasing into 450 u must trigger the backstab blink");
            Assert.Less(enemy.Health, hpBefore);
            // Enemy faces -X, so behind their back is +X from enemy.Position.
            Assert.Greater(hei.Position.X, enemy.Position.X + 110f, "Hei must land well behind the enemy facing -X");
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
            Assert.AreEqual(1, w.Charges);

            Run(sim, 0.22);
            Assert.IsNull(hei.Casting);
            Assert.AreEqual(HeiGrappleState.Shooting, w.State);
            Assert.AreEqual(0, w.Charges);
            Assert.IsFalse(w.IsFromAirChain);
            Assert.GreaterOrEqual(w.ActiveShootDuration, 0.14f);

            // Wait for bite + latch into Pulling and verify real Newtonian acceleration (speed builds over time)!
            bool sawBite = false;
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
                if (w.IsWireBiting) sawBite = true;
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

            Assert.IsTrue(sawBite, "ground grapple must pass through a brief wire-bite tension beat before launching");
            Assert.Greater(initialPullSpeed, 480f, "ground takeoff must push off cleanly without dead-start");
            Assert.Greater(peakPullSpeed, initialPullSpeed + 800f, "Newtonian rope pull must visibly accelerate along the wire");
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
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.SkyReaper));
            var w = HeiW.Of(hei);
            Assert.AreEqual(2, w.Charges);

            // Launch straight north toward buildingA.
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, new Vector2(448f, 256f), 680f)));
            Run(sim, 0.56); // 0.2s castpoint + ~0.18s wire travel & bite + ~0.18s pulling north at high speed
            Assert.AreEqual(HeiGrappleState.Pulling, w.State);

            var preChainVelXY = w.VelXY;
            float preChainVelZ = w.VelZ;
            Assert.Greater(preChainVelXY.Y, 1300f, "must have built strong northward velocity");

            // Mid-air re-grapple east onto buildingB must have ZERO castpoint and preserve 100% live 3D velocity!
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, new Vector2(1152f, 512f), 780f)));
            Assert.IsNull(hei.Casting, "mid-air re-grapple must have NO castpoint and NO cast animation");
            Assert.AreEqual(HeiGrappleState.Shooting, w.State);
            Assert.IsTrue(w.IsFromAirChain);
            Assert.AreEqual(0, w.Charges);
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
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.SkyReaper));
            var w = HeiW.Of(hei);

            // Launch straight north toward buildingA.
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, new Vector2(448f, 256f), 680f)));
            Run(sim, 0.58);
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
            Run(server, 0.48);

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

        [Test]
        public void Snapshot_RoundTripsHeiQTetherAndHeiEAmbush()
        {
            var server = new Simulation(isAuthority: true);
            var hei = server.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var enemy = server.Spawn(1, new Vector2(550f, 0f), 2000f, 300f, Loadouts.Proto);

            // Land Q tether on enemy and dash E to gain ambush modifier.
            Assert.IsTrue(server.Apply(hei, Order.Cast(0, new Vector2(600f, 0f))));
            Run(server, 0.55);
            Assert.IsTrue(HeiQ.Of(hei).HasActiveTether);

            Assert.IsTrue(server.Apply(hei, Order.Cast(2, new Vector2(0f, 500f))));
            Run(server, 0.40);
            Assert.IsNotNull(HeiAmbushModifier.Of(hei));

            var mirror = new Simulation(isAuthority: false);
            var bytes = Snapshot(server);
            Restore(mirror, bytes);

            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            var mirrorHei = mirror.GetUnit(hei.Id);
            var mirrorEnemy = mirror.GetUnit(enemy.Id);
            Assert.AreEqual(HeiQ.Of(hei).TetheredTargetId, HeiQ.Of(mirrorHei).TetheredTargetId);
            Assert.AreEqual(HeiQ.Of(hei).RecastRemaining, HeiQ.Of(mirrorHei).RecastRemaining, 1e-4f);
            Assert.IsNotNull(HeiWireTetherModifier.Of(mirrorEnemy, mirrorHei));
            Assert.IsNotNull(HeiAmbushModifier.Of(mirrorHei));
            Assert.AreEqual(450f, HeiE.Of(mirrorHei).AmbientRangeHintFor(mirrorHei), 0.1f);
        }

        [Test]
        public void W_TowsQTetheredEnemyThroughAir_AndReleasesSafelyOnDetach_WithSnapshotRoundTrip()
        {
            var nav = CreateBuildingGrid();
            var server = new Simulation(isAuthority: true, nav: nav);
            var hei = server.Spawn(0, new Vector2(448f, -640f), 2000f, 330f, Loadouts.Hei);
            var enemy = server.Spawn(1, new Vector2(448f, -380f), 2000f, 300f, Loadouts.Proto);
            var q = HeiQ.Of(hei);
            var w = HeiW.Of(hei);

            // Land Q tether on enemy without pressing Q2 recast.
            Assert.IsTrue(server.Apply(hei, Order.Cast(0, enemy.Position)));
            Run(server, 0.45);
            Assert.IsTrue(q.HasActiveTether);

            // Cast W grapple north onto buildingA rooftop while enemy is tethered.
            Vector2 startEnemyPos = enemy.Position;
            Assert.IsTrue(server.Apply(hei, Order.CastVector(1, new Vector2(448f, 256f), 680f)));

            bool sawTow = false;
            bool sawTowInGlide = false;
            bool checkedSnapshot = false;
            float peakEnemyHeight = 0f;
            float maxEnemyNorth = startEnemyPos.Y;
            for (int t = 0; t < TestTime.Ticks(3.0); t++)
            {
                server.Step();
                if (enemy.Position.Y > maxEnemyNorth) maxEnemyNorth = enemy.Position.Y;
                if (w.IsTowing)
                {
                    sawTow = true;
                    if (w.State == HeiGrappleState.Gliding) sawTowInGlide = true;
                    Assert.AreEqual(enemy.Id, w.TowTargetId);
                    Assert.GreaterOrEqual(w.TowLength, 319f, "towed enemy must trail at a clean wire distance behind Hei");
                    Assert.IsTrue(HeiWireTetherModifier.Of(enemy, hei)?.IsTowed == true);
                    Assert.AreSame(q.Recast, server.ActiveForm(hei, 0), "Q2 recast must remain active while W is towing so Hei can mid-air whirl-throw");
                    float eh = server.UnitHeight(enemy);
                    if (eh > peakEnemyHeight) peakEnemyHeight = eh;

                    if (!checkedSnapshot && eh > 40f)
                    {
                        checkedSnapshot = true;
                        var mirror = new Simulation(isAuthority: false, nav: nav);
                        var bytes = Snapshot(server);
                        Restore(mirror, bytes);
                        CollectionAssert.AreEqual(bytes, Snapshot(mirror));
                        var mw = HeiW.Of(mirror.GetUnit(hei.Id));
                        Assert.AreEqual(w.TowTargetId, mw.TowTargetId);
                        Assert.AreEqual(w.TowZ, mw.TowZ, 1e-4f);
                        Assert.AreEqual(w.TowLength, mw.TowLength, 1e-4f);
                        Assert.IsTrue(HeiWireTetherModifier.Of(mirror.GetUnit(enemy.Id), mirror.GetUnit(hei.Id))?.IsTowed == true);
                    }
                }
                else if (sawTow && enemy.Knockback == null && w.State == HeiGrappleState.Idle)
                {
                    break;
                }
            }

            Assert.IsTrue(sawTow, "W pull must tow a Q-tethered enemy along behind Hei");
            Assert.IsTrue(sawTowInGlide, "towed enemy must continue flying behind Hei through Gliding until touchdown");
            Assert.IsTrue(checkedSnapshot, "towed enemy must lift into 3D air and round-trip through snapshots");
            Assert.Greater(peakEnemyHeight, 120f, "towed enemy should fly in 3D behind Hei during rooftop grapple");
            Assert.Greater(maxEnemyNorth, startEnemyPos.Y + 650f, "towed enemy must travel all the way through W glide with Hei");
            Assert.IsFalse(w.IsTowing);
            Assert.IsTrue(q.HasActiveTether, "completing a normal W landing must preserve the Q tether");
            Assert.IsTrue(nav.IsWalkablePoint(enemy.Position.X, enemy.Position.Y), "released enemy must settle onto walkable terrain");
        }

        [Test]
        public void W_DoubleStopInFlight_FastDropsAndEmitsSlamLand_WithSnapshotRoundTrip()
        {
            var nav = CreateBuildingGrid();
            var server = new Simulation(isAuthority: true, nav: nav);
            var hei = server.Spawn(0, new Vector2(448f, -640f), 2000f, 330f, Loadouts.Hei);
            var w = HeiW.Of(hei);

            // Launch up toward buildingA rooftop and wait until high airborne Pulling.
            Assert.IsTrue(server.Apply(hei, Order.CastVector(1, new Vector2(448f, 256f), 680f)));
            Run(server, 0.56);
            Assert.AreEqual(HeiGrappleState.Pulling, w.State);
            float heightBefore = server.UnitHeight(hei);
            Assert.Greater(heightBefore, 140f);

            // First S releases wire gently into Gliding (does NOT slam yet).
            Assert.IsTrue(server.Apply(hei, Order.Stop()));
            Assert.AreEqual(HeiGrappleState.Gliding, w.State);
            Run(server, 0.08);
            Assert.AreEqual(HeiGrappleState.Gliding, w.State);

            // Second S within DoubleStopWindow triggers rapid vertical fast-drop (Diving).
            int seenEvents = server.Events.Count;
            Assert.IsTrue(server.Apply(hei, Order.Stop()));
            Assert.AreEqual(HeiGrappleState.Diving, w.State);
            Assert.IsTrue(w.IsDiving);
            Assert.Less(w.VelZ, -2000f);

            bool sawFastDropCue = false;
            bool sawSlamLandCue = false;
            for (int e = seenEvents; e < server.Events.Count; e++)
                if (server.Events[e].Kind == SimEventKind.AbilityCue && server.Events[e].SecondaryId == HeiW.CueFastDrop)
                    sawFastDropCue = true;
            Assert.IsTrue(sawFastDropCue, "SS fast-drop must emit CueFastDrop");

            // Step tick-by-tick so we observe CueSlamLand on touchdown and round-trip Diving mid-plunge.
            bool checkedDiveSnapshot = false;
            for (int t = 0; t < TestTime.Ticks(0.45); t++)
            {
                server.Step();
                for (int e = 0; e < server.Events.Count; e++)
                    if (server.Events[e].Kind == SimEventKind.AbilityCue && server.Events[e].SecondaryId == HeiW.CueSlamLand)
                        sawSlamLandCue = true;

                if (!checkedDiveSnapshot && w.State == HeiGrappleState.Diving)
                {
                    checkedDiveSnapshot = true;
                    var mirror = new Simulation(isAuthority: false, nav: nav);
                    var bytes = Snapshot(server);
                    Restore(mirror, bytes);
                    CollectionAssert.AreEqual(bytes, Snapshot(mirror));
                    var mw = HeiW.Of(mirror.GetUnit(hei.Id));
                    Assert.AreEqual(HeiGrappleState.Diving, mw.State);
                    Assert.AreEqual(w.VelZ, mw.VelZ, 1e-4f);
                }

                if (w.State == HeiGrappleState.Idle) break;
            }
            Assert.IsTrue(checkedDiveSnapshot, "fast-drop should remain in Diving for at least one tick from rooftop height");

            Assert.AreEqual(HeiGrappleState.Idle, w.State, "fast-drop slam must land cleanly into Idle");
            Assert.IsTrue(sawSlamLandCue, "touchdown from SS fast-drop must emit CueSlamLand");
            Assert.IsTrue(nav.IsWalkablePoint(hei.Position.X, hei.Position.Y));

            // Verify SS slam stuns and deals light magical damage to enemies within SlamRadius, ignoring distant ones.
            var nearEnemy = server.Spawn(1, new Vector2(448f, -150f), 2000f, 300f, Loadouts.Proto);
            var farEnemy = server.Spawn(1, new Vector2(448f, -1200f), 2000f, 300f, Loadouts.Proto);
            var hei3 = server.Spawn(0, new Vector2(448f, -640f), 2000f, 330f, Loadouts.Hei);
            var w3 = HeiW.Of(hei3);
            Assert.IsTrue(server.Apply(hei3, Order.CastVector(1, new Vector2(448f, 256f), 680f)));
            for (int t = 0; t < TestTime.Ticks(1.0) && hei3.Position.Y < -240f; t++)
                server.Step();
            Assert.IsTrue(w3.IsAirborne);
            Assert.IsTrue(server.Apply(hei3, Order.Stop()));
            Assert.IsTrue(server.Apply(hei3, Order.Stop()));
            Assert.AreEqual(HeiGrappleState.Diving, w3.State);
            for (int t = 0; t < TestTime.Ticks(0.50) && w3.State != HeiGrappleState.Idle; t++)
                server.Step();
            Assert.AreEqual(HeiGrappleState.Idle, w3.State);
            Assert.Less(nearEnemy.Health, 2000f, "SS slam must deal magical damage to enemies in radius");
            Assert.IsTrue(nearEnemy.IsStunned, "SS slam must stun enemies in radius");
            Assert.AreEqual(2000f, farEnemy.Health, "SS slam must not damage enemies outside SlamRadius");
            Assert.IsFalse(farEnemy.IsStunned);

            // Also verify SS directly from auto-detached Gliding (single S arms, second S dives).
            var hei2 = server.Spawn(0, new Vector2(448f, -640f), 2000f, 330f, Loadouts.Hei);
            var w2 = HeiW.Of(hei2);
            Assert.IsTrue(server.Apply(hei2, Order.CastVector(1, new Vector2(448f, 256f), 680f)));
            for (int t = 0; t < TestTime.Ticks(1.2) && w2.State != HeiGrappleState.Gliding; t++)
                server.Step();
            Assert.AreEqual(HeiGrappleState.Gliding, w2.State);
            Assert.IsTrue(server.Apply(hei2, Order.Stop()));
            Assert.AreEqual(HeiGrappleState.Gliding, w2.State, "single S in Gliding must only arm double-stop window");
            Run(server, 0.08);
            Assert.IsTrue(server.Apply(hei2, Order.Stop()));
            Assert.AreEqual(HeiGrappleState.Diving, w2.State, "second S in Gliding must start fast-drop dive");
        }

        [Test]
        public void E_YellowShadowDoubleTalent_SpawnsOppositeSideCloneAndStrikesTwice_WithSnapshotRoundTrip()
        {
            var server = new Simulation(isAuthority: true);
            var hei = server.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var enemy = server.Spawn(1, new Vector2(800f, 0f), 2000f, 300f, Loadouts.Proto);
            Simulation.Face(enemy, Vector2.UnitX, instant: true);
            var e = HeiE.Of(hei);

            Assert.IsTrue(server.AddTalentCurrency(hei, TalentTier.Yellow, 1));
            Assert.IsTrue(server.UnlockTalent(hei, HeiTalents.ShadowDouble));
            Assert.IsTrue(HeiTalents.HasShadowDouble(hei));

            Assert.IsTrue(server.Apply(hei, Order.Cast(2, new Vector2(800f, 0f))));
            Run(server, 0.40);
            Assert.IsNotNull(HeiAmbushModifier.Of(hei));

            int seenEvents = server.Events.Count;
            float hpBefore = enemy.Health;
            Assert.IsTrue(server.Apply(hei, Order.AttackUnit(enemy.Id, enemy.Position)));

            Assert.IsTrue(e.IsBackstabWindingUp);
            Assert.IsTrue(e.PendingCloneActive, "yellow E talent must arm opposite-side shadow clone on backstab");

            // Hei is behind enemy (-X), so shadow clone must spawn on the exact opposite side (+X) across enemy!
            Vector2 heiFromEnemy = Vector2.Normalize(hei.Position - enemy.Position);
            Vector2 cloneFromEnemy = Vector2.Normalize(e.PendingClonePosition - enemy.Position);
            Assert.Less(Vector2.Dot(heiFromEnemy, cloneFromEnemy), -0.95f,
                "shadow clone must spawn directly opposite Hei across the target");

            bool sawCloneWindup = false;
            for (int i = seenEvents; i < server.Events.Count; i++)
                if (server.Events[i].Kind == SimEventKind.AbilityCue && server.Events[i].SecondaryId == HeiE.CueCloneWindup)
                    sawCloneWindup = true;
            Assert.IsTrue(sawCloneWindup, "CueCloneWindup must fire when shadow clone manifests");

            // Snapshot mid-windup must preserve PendingCloneActive and PendingClonePosition.
            Run(server, 0.05);
            var mirror = new Simulation(isAuthority: false);
            var bytes = Snapshot(server);
            Restore(mirror, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            var mirrorE = HeiE.Of(mirror.GetUnit(hei.Id));
            Assert.IsTrue(mirrorE.PendingCloneActive);
            Assert.AreEqual(e.PendingClonePosition, mirrorE.PendingClonePosition);

            // Complete windup: both Hei and the shadow clone strike from opposite sides.
            seenEvents = server.Events.Count;
            Run(server, 0.14);
            Assert.IsFalse(e.IsBackstabWindingUp);
            Assert.IsFalse(e.PendingCloneActive);

            bool sawCloneHit = false;
            for (int i = seenEvents; i < server.Events.Count; i++)
                if (server.Events[i].Kind == SimEventKind.AbilityCue && server.Events[i].SecondaryId == HeiE.CueCloneHit)
                    sawCloneHit = true;
            Assert.IsTrue(sawCloneHit, "CueCloneHit must fire when shadow clone finishes its strike");

            float dealt = hpBefore - enemy.Health;
            float singleStrike = server.EstimateHitDamage(hei, enemy, e.RawStrikeDamage(hei), magical: true);
            float expectedBoth = singleStrike + server.EstimateHitDamage(hei, enemy, e.RawCloneStrikeDamage(hei), magical: true);
            Assert.Greater(dealt, singleStrike * (1f + HeiTalents.ShadowDoubleDamageRatio * 0.8f), "shadow clone must deal additional damage alongside Hei's strike");
            Assert.AreEqual(expectedBoth, dealt, 1.0f, "total damage must match Hei + opposite-side clone strike");
        }

        [Test]
        public void R_Cast1s_ThenVanishesFromMap_SpawnsAoE350StrikesAndFinisherStun_ThenReappears()
        {
            var nav = CreateBuildingGrid();
            var server = new Simulation(isAuthority: true, nav: nav);
            var castPos = new Vector2(-400f, -400f);
            var hei = server.Spawn(0, castPos, 2000f, 330f, Loadouts.Hei);
            var nearEnemy = server.Spawn(1, castPos + new Vector2(180f, 0f), 2000f, 300f, Loadouts.Proto);
            var farEnemy = server.Spawn(1, castPos + new Vector2(450f, 0f), 2000f, 300f, Loadouts.Proto);

            var r = HeiR.Of(hei);
            Assert.IsNotNull(r);
            Assert.AreEqual(1.0f, r.CastTime, 1e-4f, "Hei R cast time must be 1.0 s");
            Assert.AreEqual(350f, r.Radius, 1e-4f, "Hei R AoE radius must be 350 u");

            int rIndex = hei.Abilities.ToList().IndexOf(r);
            Assert.AreEqual(5, rIndex, "Hei R must occupy ability index 5 (R slot)");
            Assert.AreEqual(5, Loadouts.Slots(Loadouts.Hei)[5]);

            Assert.IsTrue(server.Apply(hei, Order.Cast(rIndex, Vector2.Zero)));
            Assert.AreSame(r, hei.Casting);
            Assert.IsFalse(r.Vanished);
            Assert.IsFalse(hei.IsHiddenFromMap);

            // Halfway through the 1.0 s cast: still visible, not vanished, no damage dealt.
            Run(server, 0.50);
            Assert.AreSame(r, hei.Casting);
            Assert.IsFalse(r.Vanished);
            Assert.IsFalse(hei.IsHiddenFromMap);
            Assert.AreEqual(2000f, nearEnemy.Health);

            // Complete the 1.0 s cast: Hei vanishes from the map and becomes untargetable/invulnerable.
            Run(server, 0.55);
            Assert.IsNull(hei.Casting);
            Assert.IsTrue(r.Vanished, "Hei must vanish from the map right after 1.0 s cast");
            Assert.IsTrue(hei.IsHiddenFromMap);
            Assert.IsFalse(hei.IsTargetable);
            Assert.IsTrue(hei.IsProtected);
            Assert.IsFalse(hei.HasUnitCollision);
            Assert.IsFalse(server.IsVisibleToTeam(hei, nearEnemy.Team), "vanished Hei must be hidden from enemy vision");
            Assert.IsTrue(server.HasTeamSight(r.StormCenter, hei.Team), "Hei's team must retain vision over the 350 u storm");
            Assert.AreEqual(castPos, r.StormCenter);

            // While vanished: Hei ignores movement orders and cannot take damage from enemies.
            Assert.IsFalse(server.Apply(hei, Order.Move(castPos + new Vector2(300f, 0f))));
            float heiHpBefore = hei.Health;
            server.ApplyDamage(nearEnemy, hei, 500f, isDirect: true);
            Assert.AreEqual(heiHpBefore, hei.Health, "vanished Hei must be invulnerable to incoming damage");

            // Step through the storm, snapshot round-tripping mid-storm and counting all cues.
            int vanishCues = 0, strikeCues = 0, finisherCues = 0, reappearCues = 0;
            bool checkedSnapshot = false;
            bool sawFinisherStun = false;
            long lastEventTick = -1;
            for (int e = 0; e < server.Events.Count; e++)
            {
                var ev = server.Events[e];
                if (ev.Tick > lastEventTick) lastEventTick = ev.Tick;
                if (ev.Kind == SimEventKind.AbilityCue && ev.UnitId == hei.Id && ev.AbilityIndex == rIndex && ev.SecondaryId == HeiR.CueVanish)
                    vanishCues++;
            }

            for (int t = 0; t < TestTime.Ticks(2.0); t++)
            {
                server.Step();
                for (int e = 0; e < server.Events.Count; e++)
                {
                    var ev = server.Events[e];
                    if (ev.Tick != server.Tick) continue;
                    if (ev.Kind != SimEventKind.AbilityCue || ev.UnitId != hei.Id || ev.AbilityIndex != rIndex) continue;
                    if (ev.SecondaryId == HeiR.CueStrike) strikeCues++;
                    else if (ev.SecondaryId == HeiR.CueFinisher) finisherCues++;
                    else if (ev.SecondaryId == HeiR.CueReappear) reappearCues++;
                }

                if (finisherCues > 0 && nearEnemy.IsStunned)
                    sawFinisherStun = true;

                if (!checkedSnapshot && r.Vanished && r.StrikesFired >= 3)
                {
                    checkedSnapshot = true;
                    var mirror = new Simulation(isAuthority: false, nav: nav);
                    var bytes = Snapshot(server);
                    Restore(mirror, bytes);
                    CollectionAssert.AreEqual(bytes, Snapshot(mirror));
                    var mr = HeiR.Of(mirror.GetUnit(hei.Id));
                    Assert.IsTrue(mr.Vanished);
                    Assert.IsTrue(mirror.GetUnit(hei.Id).IsHiddenFromMap);
                    Assert.AreEqual(r.StormCenter, mr.StormCenter);
                    Assert.AreEqual(r.StormRemaining, mr.StormRemaining, 1e-4f);
                    Assert.AreEqual(r.StrikesFired, mr.StrikesFired);
                    Assert.AreEqual(r.StormSeed, mr.StormSeed);
                }

                if (!r.Vanished && reappearCues > 0) break;
            }

            Assert.AreEqual(1, vanishCues, "CueVanish must fire once on vanish");
            Assert.AreEqual(r.StrikeCount, strikeCues, "all rapid AoE 350 storm strikes must fire");
            Assert.AreEqual(1, finisherCues, "CueFinisher must fire once at storm climax");
            Assert.AreEqual(1, reappearCues, "CueReappear must fire when Hei returns to the map");
            Assert.IsTrue(checkedSnapshot, "mid-storm snapshot round-trip must execute");
            Assert.IsFalse(sawFinisherStun, "Hei R finisher must not stun enemies");

            // Damage check: near enemy ate all strikes + finisher; far enemy outside 350 u took zero damage.
            float expectedPerStrike = server.EstimateHitDamage(hei, nearEnemy, r.RawStrikeDamage(hei), magical: true);
            float expectedFinisher = server.EstimateHitDamage(hei, nearEnemy, r.RawFinisherDamage(hei), magical: true);
            float expectedTotal = expectedPerStrike * r.StrikeCount + expectedFinisher;
            Assert.AreEqual(expectedTotal, 2000f - nearEnemy.Health, 1.5f, "enemy inside 350 u must take full storm + finisher damage");
            Assert.AreEqual(2000f, farEnemy.Health, "enemy outside 350 u must take zero damage");
            Assert.IsFalse(farEnemy.IsStunned);

            // Hei is cleanly back on the map at castPos.
            Assert.IsFalse(r.Vanished);
            Assert.IsFalse(hei.IsHiddenFromMap);
            Assert.IsTrue(hei.IsTargetable);
            Assert.AreEqual(castPos.X, hei.Position.X, 1e-2f);
            Assert.AreEqual(castPos.Y, hei.Position.Y, 1e-2f);
        }

        [Test]
        public void R_InterruptedDuring1sCast_DoesNotVanishOrSpawnStrikes()
        {
            var sim = new Simulation();
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var enemy = sim.Spawn(1, new Vector2(200f, 0f), 2000f, 300f, Loadouts.Proto);
            var r = HeiR.Of(hei);
            int rIndex = hei.Abilities.ToList().IndexOf(r);

            Assert.IsTrue(sim.Apply(hei, Order.Cast(rIndex, Vector2.Zero)));
            Run(sim, 0.40);
            Assert.AreSame(r, hei.Casting);
            Assert.IsFalse(r.Vanished);

            sim.ApplyModifier<StunModifier>(hei, enemy, 0.50f);
            Run(sim, 1.80);

            Assert.IsNull(hei.Casting);
            Assert.IsFalse(r.Vanished, "stunning Hei during 1.0 s cast must prevent vanish");
            Assert.IsFalse(hei.IsHiddenFromMap);
            Assert.AreEqual(2000f, enemy.Health, "interrupted R must not spawn any strikes");
        }

        [Test]
        public void D_YellowFakeDeathTalent_BecomesActive_FakesDeathOnDamageAndLeapsAwayCamouflaged_WithSnapshotRoundTrip()
        {
            var server = new Simulation(isAuthority: true);
            var hei = server.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var enemy = server.Spawn(1, new Vector2(220f, 0f), 2000f, 300f, Loadouts.Proto);
            var d = HeiD.Of(hei);
            Assert.IsNotNull(d);

            // Without yellow talent, D is purely passive and cannot be cast.
            Assert.IsTrue(d.IsPassiveFor(hei));
            Assert.IsFalse(server.Apply(hei, Order.Cast(3, Vector2.Zero)));

            // Unlock Fake Death (Yellow 2): D becomes active on button D.
            Assert.IsTrue(server.AddTalentCurrency(hei, TalentTier.Yellow, 1));
            Assert.IsTrue(server.UnlockTalent(hei, HeiTalents.FakeDeath));
            Assert.IsTrue(HeiTalents.HasFakeDeath(hei));
            Assert.IsFalse(d.IsPassiveFor(hei));

            // Activate D to arm fake death.
            Assert.IsTrue(server.Apply(hei, Order.Cast(3, Vector2.Zero)));
            Assert.IsTrue(d.IsArmed);
            Assert.IsTrue(d.IsToggleOn(hei));

            // Snapshot mid-arm must preserve ArmedRemaining.
            Run(server, 0.25);
            var mirror = new Simulation(isAuthority: false);
            var snapArmed = Snapshot(server);
            Restore(mirror, snapArmed);
            CollectionAssert.AreEqual(snapArmed, Snapshot(mirror));
            Assert.AreEqual(d.ArmedRemaining, HeiD.Of(mirror.GetUnit(hei.Id)).ArmedRemaining, 1e-4f);

            // Enemy damages Hei (+ attempts a same-tick stun): damage & same-tick stun are intercepted,
            // FakeHeroKilled + CueFakeDeath emit, Hei enters chameleon camouflage & AppearsDeadToEnemies, and leaps away!
            float hpBefore = hei.Health;
            server.ApplyDamage(enemy, hei, 320f, isDirect: true);
            server.ApplyModifier<StunModifier>(hei, enemy, 1.0f, isDirect: true);

            Assert.AreEqual(hpBefore, hei.Health, "triggering enemy hit must be intercepted by Fake Death");
            Assert.IsFalse(hei.IsStunned, "same-tick stun on intercepted hit must be blocked");
            Assert.IsFalse(d.IsArmed, "Fake Death arm must be consumed on trigger");
            Assert.IsTrue(hei.IsCamouflaged && !hei.IsInvisible, "Fake Death must grant chameleon camouflage without invisibility");
            Assert.IsTrue(hei.AppearsDeadToEnemies, "enemies must see Hei as dead while disguised");
            var fakeMod = HeiFakeDeathModifier.Of(hei);
            Assert.IsNotNull(fakeMod);
            Assert.IsTrue(fakeMod.FakesDeathToEnemies);
            Assert.IsNotNull(hei.Dash, "Hei must leap away from death spot");

            bool sawFakeKill = false;
            bool sawFakeDeathCue = false;
            for (int i = 0; i < server.Events.Count; i++)
            {
                var ev = server.Events[i];
                if (ev.Kind == SimEventKind.FakeHeroKilled && ev.UnitId == hei.Id && ev.SecondaryId == enemy.Id)
                    sawFakeKill = true;
                if (ev.Kind == SimEventKind.AbilityCue && ev.UnitId == hei.Id && ev.SecondaryId == HeiD.CueFakeDeath)
                    sawFakeDeathCue = true;
            }
            Assert.IsTrue(sawFakeKill, "SimEventKind.FakeHeroKilled must emit with attacker hero id");
            Assert.IsTrue(sawFakeDeathCue, "HeiD.CueFakeDeath must emit at death location");

            // Snapshot mid-disguise must preserve FakeHeroKilled event and HeiFakeDeathModifier chameleon state.
            var snapFake = Snapshot(server);
            Restore(mirror, snapFake);
            CollectionAssert.AreEqual(snapFake, Snapshot(mirror));
            var mirrorHei = mirror.GetUnit(hei.Id);
            Assert.IsTrue(mirrorHei.IsCamouflaged && !mirrorHei.IsInvisible);
            Assert.IsTrue(mirrorHei.AppearsDeadToEnemies);

            // Complete leap: Hei jumped away from enemy (+X -> -X) and stays camouflaged.
            Run(server, 0.35);
            Assert.Less(hei.Position.X, -240f, "Hei must leap well away from the attacker's position");
            Assert.IsTrue(hei.IsCamouflaged && !hei.IsInvisible);
            Assert.IsTrue(hei.AppearsDeadToEnemies);

            // Normal movement and a non-damaging ability cast must preserve chameleon camouflage.
            Assert.IsTrue(server.Apply(hei, Order.Move(hei.Position + new Vector2(0f, 120f))));
            Run(server, 0.20);
            Assert.IsTrue(hei.IsCamouflaged && !hei.IsInvisible, "normal movement must not break chameleon");
            Assert.IsTrue(hei.AppearsDeadToEnemies);
            Assert.IsTrue(server.Apply(hei, Order.Cast(0, hei.Position + new Vector2(-500f, 0f))));
            Run(server, 0.35);
            Assert.IsTrue(hei.IsCamouflaged && !hei.IsInvisible, "non-damaging cast must not break chameleon");
            Assert.IsTrue(hei.AppearsDeadToEnemies);

            // Dealing positive damage breaks chameleon camouflage and ends fake death disguise.
            float dealt = server.ApplyMagicalDamage(hei, enemy, 80f, isDirect: true);
            Assert.Greater(dealt, 0f);
            Assert.IsFalse(hei.IsCamouflaged);
            Assert.IsFalse(hei.AppearsDeadToEnemies, "dealing damage must break chameleon and end fake death disguise");
            Assert.IsNull(HeiFakeDeathModifier.Of(hei));
        }

        [Test]
        public void R_RedContractorJudgmentTalent_AoECast08s_NoAntiStun_SpeedsUp30Pct_AndTargetedLock1Stack()
        {
            // 1) Base R: 1.0 s cast, no anti-stun, non-targeted only.
            var simBase = new Simulation(isAuthority: true);
            var heiBase = simBase.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var rBase = HeiR.Of(heiBase);
            Assert.AreEqual(1.0f, rBase.CastTimeFor(heiBase), 1e-4f);
            Assert.IsFalse(rBase.IgnoresStunDuringCast(heiBase));
            Assert.IsFalse(rBase.RequiresUnitTargetFor(heiBase));
            Assert.IsFalse(rBase.AllowsSelfTarget(heiBase));

            // 2) Red 1 R: strictly unit-targeted (self-cast runs the 0.8 s 30%-faster AoE storm with 23 s CD; cast is stun-interruptible).
            var sim = new Simulation(isAuthority: true);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var foe = sim.Spawn(1, new Vector2(200f, 0f), 2000f, 300f, Loadouts.Proto);
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.ContractorJudgment));
            var r = HeiR.Of(hei);
            Assert.AreEqual(0.8f, r.CastTimeFor(hei), 1e-4f, "Red 1 R must reduce cast time to 0.8 s");
            Assert.IsFalse(r.IgnoresStunDuringCast(hei), "Red 1 R must NOT grant anti-stun during cast");
            Assert.IsTrue(r.RequiresUnitTargetFor(hei));
            Assert.IsTrue(r.AllowsSelfTarget(hei));
            Assert.IsFalse(r.AllowsOptionalUnitTarget(hei));
            Assert.IsTrue(r.AimOnHudClickFor(hei));

            Assert.IsFalse(sim.Apply(hei, Order.Cast(5, Vector2.Zero)),
                "Red 1 R must reject untargeted ground casts");
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(5, hei.Id, hei.Position)),
                "Red 1 R targeted on self must trigger the AoE storm");
            Run(sim, 0.25);
            Assert.AreSame(r, hei.Casting);
            Assert.IsFalse(r.Vanished);

            // Applying stun mid-cast must interrupt Red 1 R (no anti-stun).
            sim.ApplyModifier<StunModifier>(hei, foe, 0.5f, isDirect: true);
            sim.Step();
            Assert.IsNull(hei.Casting, "Red 1 R cast must be interrupted by stun");
            Assert.IsFalse(r.Vanished, "Interrupted Red 1 R must not enter storm");

            // Wait out stun, reset CD, and verify uninterrupted 0.8 s cast completes and enters accelerated storm (~1.27 s vs 1.65 s).
            Run(sim, 0.6);
            r.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(5, hei.Id, hei.Position)));
            Run(sim, 0.25);
            Assert.AreSame(r, hei.Casting);
            sim.ApplyDamage(foe, hei, 100f, isDirect: true);
            Assert.AreSame(r, hei.Casting, "Damage alone must not cancel Red 1 R cast");
            Assert.IsFalse(r.Vanished, "Red 1 R must complete normally at 0.8 s rather than instant-popping on hit");

            Run(sim, 0.58);
            Assert.IsNull(hei.Casting);
            Assert.IsTrue(r.Vanished, "0.8 s Red 1 R cast must finish cleanly");
            Assert.AreEqual(23.0f, r.CooldownRemaining, 0.15f, "Non-targeted AoE Red 1 R must have lowered 23 s cooldown");
            Assert.Less(r.StormTotalDuration, rBase.EffectiveStormDuration / 1.25f, "Red 1 R storm must be 30% faster");

            int stormTicks = 0;
            while (r.Vanished && stormTicks < TestTime.Ticks(2.5)) { sim.Step(); stormTicks++; }
            Assert.IsFalse(r.Vanished);
            Assert.Less(stormTicks, TestTime.Ticks(1.40), "Accelerated Red 1 R must finish ~30% faster (~1.27 s)");

            // 3) Unit-targeted Red 1 R at 1 lightning (low HP, ally nearby, seen, day, first R) -> 7 magical strikes + finisher on moving target!
            var simLock = new Simulation(isAuthority: true);
            var hei3 = simLock.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var bystander = simLock.Spawn(1, new Vector2(140f, 0f), 2000f, 300f, Loadouts.Proto);
            var locked = simLock.Spawn(1, new Vector2(420f, 0f), 2000f, 300f, Loadouts.Proto);
            locked.Health = 900f; // < 50% HP (1 stack; bystander is 280 u away so NOT isolated)
            Assert.IsTrue(simLock.AddTalentCurrency(hei3, TalentTier.Red, 1));
            Assert.IsTrue(simLock.UnlockTalent(hei3, HeiTalents.ContractorJudgment));
            var r3 = HeiR.Of(hei3);

            Assert.AreEqual(1, r3.EvaluateLightningConditions(simLock, hei3, locked, out _));
            Assert.IsTrue(simLock.Apply(hei3, Order.CastOn(5, locked.Id, locked.Position)));
            Run(simLock, 0.85);
            Assert.IsTrue(r3.Vanished);
            Assert.AreEqual(locked.Id, r3.LockedTargetId);
            Assert.AreEqual(1, r3.StormLightningStacks);
            Assert.AreEqual(23.5f, r3.CooldownRemaining, 0.15f, "1-lightning targeted R must start 20 + 3.5 = 23.5 s cooldown");

            Assert.IsTrue(simLock.Apply(locked, Order.Move(new Vector2(1400f, 0f))));
            bool checkedSnapshot = false;
            for (int t = 0; t < TestTime.Ticks(1.8); t++)
            {
                simLock.Step();
                if (!checkedSnapshot && r3.Vanished && r3.StrikesFired >= 2)
                {
                    checkedSnapshot = true;
                    var mirror = new Simulation(isAuthority: false);
                    var bytes = Snapshot(simLock);
                    Restore(mirror, bytes);
                    CollectionAssert.AreEqual(bytes, Snapshot(mirror));
                    Assert.AreEqual(locked.Id, HeiR.Of(mirror.GetUnit(hei3.Id)).LockedTargetId);
                }
                if (!r3.Vanished) break;
            }

            Assert.IsTrue(checkedSnapshot);
            float expectedPerStrike = simLock.EstimateHitDamage(hei3, locked, r3.RawStrikeDamage(hei3), magical: true);
            float expectedFinisher = simLock.EstimateHitDamage(hei3, locked, r3.RawFinisherDamage(hei3), magical: true);
            Assert.AreEqual(expectedPerStrike * r3.StrikeCount + expectedFinisher, 900f - locked.Health, 1.5f,
                "1-lightning targeted R must deal 7 magical strikes + magical finisher on locked moving target");
            Assert.AreEqual(2000f, bystander.Health, "unit-targeted R must only strike the locked target");
        }

        [Test]
        public void Q_PrefersEnemyOverNearbyStuckDagger_WhileStillHookingIsolatedDagger()
        {
            var server = new Simulation(isAuthority: true);
            var hei = server.Spawn(0, new Vector2(0f, 0f), 2000f, 340f, Loadouts.Hei);
            // Plant a stuck dagger right in front of the enemy along the Q path (at x = 440, y = 20 vs enemy at x = 520, y = 0).
            var enemy = server.Spawn(1, new Vector2(0f, 1500f), 2000f, 300f, Loadouts.Proto);
            var q = HeiQ.Of(hei);
            var net = HeiDaggerNetwork.Of(hei);
            Assert.IsNotNull(q);
            Assert.IsNotNull(net);
            Assert.IsTrue(server.Apply(hei, Order.AttackMove(new Vector2(440f, 20f))));
            Run(server, 0.55);
            Assert.Greater(net.Daggers.Count, 0, "Dagger must be planted in front of enemy");

            // Place enemy right behind the planted dagger on Q's line of fire -> Q must pass over the dagger and tether the enemy!
            enemy.Position = new Vector2(520f, 0f);
            Assert.IsTrue(server.Apply(hei, Order.Stop()));
            int qIdx = hei.Abilities.ToList().IndexOf(q);
            Assert.IsTrue(server.Apply(hei, Order.Cast(qIdx, enemy.Position)));
            Run(server, 0.55);
            Assert.AreEqual(enemy.Id, q.TetheredTargetId, $"Hei Q must hook enemy (pos={enemy.Position}, hei={hei.Position}, dagger={net.Daggers[0].Position}, daggerSeq={q.TetheredDaggerSeq})");
            Assert.AreEqual(-1, q.TetheredDaggerSeq, "Hei Q must not tether the dagger when an enemy is on the cable line");

            // Now move enemy far away and cast Q at an isolated dagger -> must still hook and launch the dagger.
            enemy.Position = new Vector2(0f, 1500f);
            q.ClearTether(server, hei);
            server.Wtf = true;
            var daggerPos = net.Daggers[0].Position;
            Assert.IsTrue(server.Apply(hei, Order.Cast(qIdx, daggerPos)));
            Run(server, 0.55);
            Assert.Greater(q.TetheredDaggerSeq, 0, "Hei Q must still hook an isolated dagger when no enemy is on the path");
        }
    }
}
