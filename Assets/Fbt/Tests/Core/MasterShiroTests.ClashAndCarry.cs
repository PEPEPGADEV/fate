using System;
using System.IO;
using System.Numerics;
using Fbt.Core;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed partial class MasterShiroTests
    {
        [Test]
        public void CloseFastDash_OrbitSwordsNeverBackstab_AndTipStaysOnFrontSurface()
        {
            var (sim, hero, master, barrage, _, fSlot, _) = SpawnShiro(Loadouts.Vespa);
            var enemy = sim.Spawn(1, new Vector2(420f, 100f), 3000f, 300f, Loadouts.Zenitsu);
            sim.Rounds.UniversalShop = true;
            ShiroEvolution.Sync(sim, master);

            Assert.IsTrue(sim.Apply(hero, Order.CastOn(fSlot, hero.Id, hero.Position).WithMaster(true)));
            StepSeconds(sim, 1.05f);
            Assert.AreEqual(4, ShiroSwordOrbitModifier.Of(hero).Swords);

            var dashDir = Vector2.Normalize(new Vector2(-450f, -120f) - enemy.Position);
            var dp = DashParams.Default(60f);
            dp.Duration = 0.9f;
            dp.Level = 3;
            sim.StartDash(enemy, enemy.Abilities[0], new Vector2(-450f, -120f), 2600f, dp);

            int maxLatched = 0;
            int ticks = (int)MathF.Ceiling(0.55f * Simulation.TickRate);
            for (int t = 0; t < ticks; t++)
            {
                sim.Step();
                if (barrage.LatchedSwords.Count > maxLatched) maxLatched = barrage.LatchedSwords.Count;
                for (int i = 0; i < barrage.LatchedSwords.Count; i++)
                {
                    var ls = barrage.LatchedSwords[i];
                    var pushDir = new Vector2(MathF.Cos(ls.PushAngle), MathF.Sin(ls.PushAngle));
                    Assert.LessOrEqual(Vector2.Dot(pushDir, dashDir), 0.35f,
                        "Orbit sword must never flip behind a close fast dasher and backstab along its dash vector");
                    var right = new Vector2(-pushDir.Y, pushDir.X);
                    float lat = MathF.Abs(Vector2.Dot(new Vector2(ls.OffsetX, ls.OffsetY), right));
                    Assert.LessOrEqual(lat, 22.5f, "Latched sword tip must remain within the hero hull width");
                }
            }
            Assert.GreaterOrEqual(maxLatched, 2, "Orbit swords must intercept and latch onto a close fast LVL 3 dash");
            Assert.IsNull(enemy.Dash, "Slowed close fast dash must spend its momentum in real time instead of stretching 20x");
            int clashLatched = 0;
            for (int i = 0; i < barrage.LatchedSwords.Count; i++) if (barrage.LatchedSwords[i].AttackId >= 0) clashLatched++;
            Assert.AreEqual(0, clashLatched, "Clash-latched swords must detach cleanly once the dash finishes");
            StepSeconds(sim, 0.30f);
            Assert.AreEqual(0, barrage.LatchedSwords.Count, "Any follow-up carry sword after dash end must also finish cleanly");
        }

        [Test]
        public void ClashLatch_UsesExactContactSurface_NoSidewaysTeleport_AndCueAtTip()
        {
            var (sim, hero, master, barrage, _, _, _) = SpawnShiro(Loadouts.Vespa);
            var enemy = sim.Spawn(1, new Vector2(600f, 0f), 3000f, 300f, Loadouts.Vespa);
            sim.Rounds.UniversalShop = true;
            ShiroEvolution.Sync(sim, master);

            // Large LVL 3 projectile (CollisionRadius = 80, e.g. PigBrick) moving along -X.
            var pp = ProjectileParams.Linear(64f, level: 3, destroyOnHit: true);
            pp.CollisionRadius = 80f;
            var enemyProj = sim.LaunchProjectile(enemy, enemy.Abilities[0], new Vector2(-1f, 0f), 900f, 1600f, 3f, pp, origin: new Vector2(600f, 0f));

            // Launch two center-lane Stage 7 swords straight along +X (y = 0).
            var swP = ProjectileParams.Linear(barrage.SwordRadius, level: 1, destroyOnHit: true);
            swP.ForwardRadius = barrage.SwordForwardRadius;
            swP.CollisionRadius = barrage.OrbitInterceptCollisionRadius;
            sim.LaunchProjectile(master, barrage, new Vector2(1f, 0f), 2400f, 1400f, 1.5f, swP, origin: new Vector2(100f, 0f));
            sim.LaunchProjectile(master, barrage, new Vector2(1f, 0f), 2400f, 1400f, 1.5f, swP, origin: new Vector2(10f, 0f));

            Vector2? firstCuePos = null;
            Vector2? enemyProjAtCue = null;
            int ticks = (int)MathF.Ceiling(0.35f * Simulation.TickRate);
            for (int t = 0; t < ticks; t++)
            {
                sim.Step();
                if (!firstCuePos.HasValue)
                {
                    for (int e = 0; e < sim.Events.Count; e++)
                    {
                        var ev = sim.Events[e];
                        if (ev.UnitId == master.Id && ev.Kind == SimEventKind.AbilityCue && ev.SecondaryId == ShiroSwordBarrage.CueSwordClashLatch)
                        {
                            firstCuePos = ev.Position;
                            enemyProjAtCue = enemyProj.Position;
                            break;
                        }
                    }
                }
            }

            Assert.AreEqual(2, barrage.LatchedSwords.Count);
            // Both center-lane swords must stay on y = 0 without artificial ±18..34 u sideways teleport.
            Assert.AreEqual(0f, barrage.LatchedSwords[0].OffsetY, 1f);
            Assert.AreEqual(0f, barrage.LatchedSwords[1].OffsetY, 1f);
            // Surface radius reflects the real projectile front surface (clamped 54 u for R=80) rather than clipping deep into core.
            Assert.Less(barrage.LatchedSwords[0].OffsetX, -48f);
            Assert.IsTrue(firstCuePos.HasValue, "Clash latch must emit CueSwordClashLatch");
            float cueOffsetX = firstCuePos.Value.X - enemyProjAtCue.Value.X;
            Assert.Less(MathF.Abs(cueOffsetX - (-54f)), 24f, "CueSwordClashLatch must spawn at the tip contact surface, not far behind at losing.From");
        }

        [Test]
        public void PointF_CarriesEnemyOnFrontTipSurface_AndSnapshotRoundTripsAimLane()
        {
            var (sim, hero, master, barrage, _, fSlot, _) = SpawnShiro(Loadouts.Vespa);
            var enemy = sim.Spawn(1, new Vector2(460f, 0f), 3000f, 300f, Loadouts.Zenitsu);
            sim.Rounds.UniversalShop = true;
            ShiroEvolution.Sync(sim, master);

            float xBefore = enemy.Position.X;
            Assert.IsTrue(sim.Apply(hero, Order.Cast(fSlot, new Vector2(800f, 0f)).WithMaster(true)));
            StepSeconds(sim, barrage.CastTime + 0.38f);
            Assert.AreEqual(2, barrage.LatchedSwords.Count, "Center pair of Point F swords must latch for carry");
            for (int i = 0; i < barrage.LatchedSwords.Count; i++)
            {
                var ls = barrage.LatchedSwords[i];
                Assert.AreEqual(-1, ls.AttackId);
                Assert.Less(ls.OffsetX, -8f, "Carry tip must anchor on the front surface of the enemy");
                Assert.LessOrEqual(MathF.Abs(ls.OffsetY), 22.1f);
            }

            StepSeconds(sim, 0.30f);
            Assert.Greater(enemy.Position.X, xBefore + 300f, "Point F must carry enemy ~360 u forward along blade flight");
            Assert.AreEqual(0, barrage.LatchedSwords.Count);

            // Verify snapshot round-trip while orbit swords are materializing & intercepting with AimLane set.
            barrage.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(hero, Order.CastOn(fSlot, hero.Id, hero.Position).WithMaster(true)));
            StepSeconds(sim, 1.05f);
            var pp = ProjectileParams.Linear(50f, level: 3, destroyOnHit: true);
            sim.LaunchProjectile(enemy, enemy.Abilities[0], new Vector2(-1f, 0f), 700f, 1400f, 3f, pp, origin: new Vector2(780f, 0f));
            StepSeconds(sim, 0.10f); // 1st sword flying (interceptor) + 2nd sword materializing (AimLane = +14)
            Assert.GreaterOrEqual(barrage.MaterializingSwords.Count, 1);

            byte[] bytes;
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms)) sim.WriteState(w);
                bytes = ms.ToArray();
            }
            var mirror = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream(bytes))
            using (var r = new BinaryReader(ms))
                mirror.ReadState(r);

            var mBarrage = ShiroSwordBarrage.Of(mirror.GetUnit(master.Id));
            Assert.AreEqual(barrage.MaterializingSwords.Count, mBarrage.MaterializingSwords.Count);
            Assert.AreEqual(barrage.MaterializingSwords[0].AimLane, mBarrage.MaterializingSwords[0].AimLane);
        }

        [Test]
        public void FourLatchedSwords_BurnDashMomentumInRealTime_NeverStretchDashInto20sLoop()
        {
            var (sim, hero, master, barrage, _, fSlot, _) = SpawnShiro(Loadouts.LiShuwen);
            var enemy = sim.Spawn(1, new Vector2(640f, 0f), 3000f, 300f, Loadouts.Zenitsu);
            sim.Rounds.UniversalShop = true;
            ShiroEvolution.Sync(sim, master);

            Assert.IsTrue(sim.Apply(hero, Order.CastOn(fSlot, hero.Id, hero.Position).WithMaster(true)));
            StepSeconds(sim, 1.05f);
            Assert.AreEqual(4, ShiroSwordOrbitModifier.Of(hero).Swords);

            // Standard 0.50 s linear LVL 5 dash (1200 u @ 2400 u/s, default Duration = 1.0 s like Zenitsu Q).
            var dp = DashParams.Default(60f);
            dp.Level = 5;
            float startX = enemy.Position.X;
            sim.StartDash(enemy, enemy.Abilities[0], new Vector2(startX - 1200f, 0f), 2400f, dp);

            int maxLatched = 0;
            float dashEndedAt = -1f;
            int ticks = (int)MathF.Ceiling(0.95f * Simulation.TickRate);
            for (int t = 0; t < ticks; t++)
            {
                sim.Step();
                if (barrage.LatchedSwords.Count > maxLatched) maxLatched = barrage.LatchedSwords.Count;
                if (dashEndedAt < 0f && enemy.Dash == null) dashEndedAt = (t + 1) * Simulation.TickDt;
            }

            Assert.GreaterOrEqual(maxLatched, 3, "Stage 7 orbit swords must latch and brake the LVL 5 dash");
            Assert.Greater(dashEndedAt, 0f, "Slowed LVL 5 dash must end in real time instead of stretching 20x");
            Assert.LessOrEqual(dashEndedAt, 0.70f, "0.50 s dash must spend its momentum near its normal duration");
            Assert.AreEqual(0, barrage.LatchedSwords.Count, "Latched swords must shatter once the dash finishes");
            Assert.Greater(enemy.Position.X, hero.Position.X + 40f, "Braked dash must be halted short of the hero");
            Assert.Less(enemy.Position.X, startX + 260f, "Braking pushback must not drag the dasher endlessly backward across the map");
        }

        [Test]
        public void LongDurationAttack_LatchedSwordsExpireAfterMaxDuration_AndRestoreClockMultiplier_AndRoundTripElapsed()
        {
            var (sim, hero, master, barrage, _, _, _) = SpawnShiro(Loadouts.Vespa);
            var enemy = sim.Spawn(1, new Vector2(600f, 0f), 3000f, 300f, Loadouts.Vespa);
            sim.Rounds.UniversalShop = true;
            ShiroEvolution.Sync(sim, master);

            // Very long LVL 3 projectile (Distance = 5000, Duration = 5 s).
            var pp = ProjectileParams.Linear(64f, level: 3, destroyOnHit: true);
            pp.CollisionRadius = 80f;
            var enemyProj = sim.LaunchProjectile(enemy, enemy.Abilities[0], new Vector2(-1f, 0f), 800f, 5000f, 5.0f, pp, origin: new Vector2(600f, 0f));

            var swP = ProjectileParams.Linear(barrage.SwordRadius, level: 1, destroyOnHit: true);
            swP.ForwardRadius = barrage.SwordForwardRadius;
            swP.CollisionRadius = barrage.OrbitInterceptCollisionRadius;
            sim.LaunchProjectile(master, barrage, new Vector2(1f, 0f), 2400f, 1400f, 1.5f, swP, origin: new Vector2(100f, 0f));

            StepSeconds(sim, 0.30f);
            Assert.AreEqual(1, barrage.LatchedSwords.Count);
            Assert.Greater(barrage.LatchedSwords[0].Elapsed, 0.05f);
            Assert.Less(enemyProj.Clock.Multiplier, 0.80f);

            // Snapshot round-trip preserves ShiroLatchedSword.Elapsed.
            byte[] bytes;
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms)) sim.WriteState(w);
                bytes = ms.ToArray();
            }
            var mirror = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream(bytes))
            using (var r = new BinaryReader(ms))
                mirror.ReadState(r);
            var mBarrage = ShiroSwordBarrage.Of(mirror.GetUnit(master.Id));
            Assert.AreEqual(1, mBarrage.LatchedSwords.Count);
            Assert.AreEqual(barrage.LatchedSwords[0].Elapsed, mBarrage.LatchedSwords[0].Elapsed, 1e-4f);

            // Past MaxClashLatchDuration (0.85 s), the latched sword expires and restores Clock.Multiplier to 1.0.
            StepSeconds(sim, ShiroSwordBarrage.MaxClashLatchDuration + 0.15f);
            Assert.AreEqual(0, barrage.LatchedSwords.Count, "Latched clash sword must expire after MaxClashLatchDuration");
            Assert.AreEqual(1f, enemyProj.Clock.Multiplier, 1e-4f, "Expiring clash swords must restore AttackClock.Multiplier to 1.0");
        }

        [Test]
        public void EarlyMasterUpgrade_LiftsManaPenaltyImmediately_WithoutSkippingStages4To7_OrUnlockingOrbit()
        {
            var sim = new Simulation();
            var hero = sim.Spawn(0, new Vector2(-300f, 0f), 2000f, 300f, Loadouts.Ikki);
            var master = sim.SpawnMaster(hero, Loadouts.Shiro);
            var barrage = ShiroSwordBarrage.Of(master);
            sim.StartMatch(new Vector2(-300f, 0f), new Vector2(300f, 0f), startRoundImmediately: true);

            Assert.AreEqual(2, master.MasterMaxMana);
            Assert.IsTrue(ShiroEvolutionModifier.Of(hero).HasMaxSealPenalty);

            // Buy Master Upgrade at Round 1 -> IMMEDIATELY lifts -1 max seal penalty (2 -> 3), naturally unlocking Stages 2 & 3 (3 max seals),
            // while STILL NOT skipping Stage 4 (25 spent), Stage 5 (4 max seals), Stage 6 (5 max seals), or Stage 7!
            sim.AddHolyGrailShards(hero, 1);
            Assert.IsTrue(sim.SpendHolyGrailShard(hero, RoundState.BoonMasterUpgrade));
            Assert.IsTrue(master.MasterUpgraded);
            Assert.AreEqual(3, master.MasterMaxMana, "Master Upgrade at R1 must immediately lift -1 max seal penalty (2 -> 3)");
            Assert.IsFalse(ShiroEvolutionModifier.Of(hero).HasMaxSealPenalty);
            Assert.IsFalse(ShiroEvolutionModifier.Of(master).HasMaxSealPenalty);
            Assert.IsTrue(ShiroEvolution.HasStage(master, 1));
            Assert.IsTrue(ShiroEvolution.HasStage(master, 2), "3 max seals naturally satisfies Stage 2");
            Assert.IsTrue(ShiroEvolution.HasStage(master, 3), "3 max seals naturally satisfies Stage 3");
            for (int s = 4; s <= 7; s++)
                Assert.IsFalse(ShiroEvolution.HasStage(master, s), $"Stage {s} must stay locked at R1 until prior stages are closed");
            Assert.IsFalse(ShiroEvolution.HasAllStages(master));
            Assert.IsFalse(ShiroEvolution.UsesSwords(master), "Early Master Upgrade must NOT grant swords before Stage 4");
            Assert.AreEqual(1, barrage.EffectiveCombatLevel(master));
            Assert.AreEqual(1, ShiroEvolution.SwordCount(master));
            Assert.IsFalse(barrage.AllowsOptionalUnitTarget(master), "Early Master Upgrade must NOT unlock orbit or homing before Stage 5/7");

            // Turning MasterUpgraded off in sandbox drops max seals back down (3 -> 2) and clamps current mana cleanly.
            master.MasterMana = 3;
            master.MasterUpgraded = false;
            ShiroEvolution.Sync(sim, master);
            Assert.AreEqual(2, master.MasterMaxMana);
            Assert.AreEqual(2, master.MasterMana);
            Assert.IsTrue(ShiroEvolutionModifier.Of(hero).HasMaxSealPenalty);
            Assert.IsFalse(ShiroEvolution.HasStage(master, 2));
            master.MasterUpgraded = true;
            ShiroEvolution.Sync(sim, master);
            Assert.AreEqual(3, master.MasterMaxMana);
            Assert.IsFalse(ShiroEvolutionModifier.Of(hero).HasMaxSealPenalty);

            // Round 6: raw 4 -> upgraded 4 seals; without 25 spent seals, Stage 4/5/6/7 and orbit stay locked.
            for (int r = 2; r <= 6; r++) { sim.EndRound(-1); sim.StartRound(); }
            Assert.AreEqual(4, master.MasterMaxMana, "Upgraded Shirou at R6 has full raw 4 max seals");
            Assert.IsFalse(ShiroEvolution.HasStage(master, 4));
            Assert.IsFalse(ShiroEvolution.HasStage(master, 5), "Stage 5 must stay locked until Stage 4 (25 spent seals)");
            Assert.IsFalse(barrage.AllowsOptionalUnitTarget(master));

            // Spending 25 seals at R6 unlocks Stages 4 & 5 + upgraded orbit (2 swords), while Stage 6 & 7 wait for 5 max seals at R11.
            master.MasterMana = 25;
            SpendSeals(sim, master, 25);
            Assert.IsTrue(ShiroEvolution.HasStage(master, 4));
            Assert.IsTrue(ShiroEvolution.HasStage(master, 5));
            Assert.AreEqual(2, ShiroEvolution.SwordCount(master));
            Assert.IsTrue(barrage.AllowsOptionalUnitTarget(master));
            Assert.IsFalse(ShiroEvolution.HasStage(master, 6));
            Assert.IsFalse(ShiroEvolution.HasStage(master, 7));
            Assert.IsFalse(ShiroEvolution.HasAllStages(master));

            // Round 11: raw 5 -> upgraded 5 seals -> Stage 6 & Stage 7 activate together (4 swords, all stages)!
            for (int r = 7; r <= 11; r++) { sim.EndRound(-1); sim.StartRound(); }
            Assert.AreEqual(5, master.MasterMaxMana);
            Assert.IsTrue(ShiroEvolution.HasStage(master, 6));
            Assert.IsTrue(ShiroEvolution.HasStage(master, 7));
            Assert.IsTrue(ShiroEvolution.HasAllStages(master));
            Assert.AreEqual(4, ShiroEvolution.SwordCount(master));

            // Round 16: raw 6 -> upgraded 6 seals (cap), and Round 17 keeps 6/6 mana without clamping.
            for (int r = 12; r <= 16; r++) { sim.EndRound(-1); sim.StartRound(); }
            Assert.AreEqual(6, master.MasterMaxMana);
            master.MasterMana = 6;
            sim.EndRound(-1);
            sim.StartRound();
            Assert.AreEqual(6, master.MasterMaxMana);
            Assert.AreEqual(6, master.MasterMana);
        }

        [Test]
        public void UpgradedOrbit_CanTargetAllyHero_FacesAlly_InterceptsThreats_AndRoundTripsAnchorUnitId()
        {
            var (sim, hero, master, barrage, _, fSlot, _) = SpawnShiro(Loadouts.Ikki);
            var ally = sim.Spawn(0, new Vector2(450f, 150f), 2000f, 300f, Loadouts.Vespa);
            var enemy = sim.Spawn(1, new Vector2(1050f, 150f), 3000f, 300f, Loadouts.Zenitsu);
            hero.Facing = new Vector2(0f, -1f);

            // Stage 5 WITHOUT upgrade: ally orbit must be rejected.
            AdvanceToEffectiveSeals(sim, master, 4);
            master.MasterMana = 25;
            SpendSeals(sim, master, 25);
            Assert.IsFalse(barrage.IsValidTarget(sim, master, CastTarget.On(ally)), "Non-upgraded Shirou cannot grant orbit to ally");

            // Upgrade Shirou at Stage 5: ally beyond Range (> 1200 u) rejected, ally within Range accepted.
            master.MasterUpgraded = true;
            ShiroEvolution.Sync(sim, master);
            ally.Position = new Vector2(1300f, 0f);
            Assert.IsFalse(barrage.IsValidTarget(sim, master, CastTarget.On(ally)), "Ally beyond F range must be rejected");
            ally.Position = new Vector2(450f, 150f);
            Assert.IsTrue(barrage.IsValidTarget(sim, master, CastTarget.On(ally)), "Upgraded Stage 5+ Shirou must allow ally hero orbit");

            // Cast F on ally -> Shirou faces ally and grants orbit to ally (not own hero), emitting CueSelfOrbit at ally position.
            Assert.IsTrue(sim.Apply(hero, Order.CastOn(fSlot, ally.Id, ally.Position).WithMaster(true)));
            Assert.AreEqual(ally.Id, barrage.AimTargetUnitId);
            var expectedDir = Vector2.Normalize(ally.Position - hero.Position);
            Assert.Greater(Vector2.Dot(master.Facing, expectedDir), 0.95f, "Shirou must face toward the targeted ally hero");

            bool sawCueAtAlly = false;
            int castTicks = (int)MathF.Ceiling(1.05f * Simulation.TickRate);
            for (int t = 0; t < castTicks; t++)
            {
                sim.Step();
                for (int e = 0; e < sim.Events.Count; e++)
                {
                    var ev = sim.Events[e];
                    if (ev.UnitId == master.Id && ev.Kind == SimEventKind.AbilityCue && ev.SecondaryId == ShiroSwordBarrage.CueSelfOrbit
                        && Vector2.Distance(ev.Position, ally.Position) < 1f)
                        sawCueAtAlly = true;
                }
            }
            Assert.IsTrue(sawCueAtAlly, "CueSelfOrbit must be emitted at the ally hero's position");
            Assert.IsNull(ShiroSwordOrbitModifier.Of(hero), "Ally orbit cast must not apply orbit to own hero");
            var allyOrbit = ShiroSwordOrbitModifier.Of(ally);
            Assert.IsNotNull(allyOrbit, "Ally hero must receive ShiroSwordOrbitModifier");
            Assert.AreEqual(2, allyOrbit.Swords);
            Assert.AreEqual(master.Id, allyOrbit.MasterUnitId);

            // Enemy fires LVL 1 projectile toward ally -> ally orbit materializes sword anchored on ally, round-trips AnchorUnitId, and intercepts!
            var incoming = sim.LaunchProjectile(enemy, enemy.Abilities[0], new Vector2(-1f, 0f), 850f, 1400f, 3f,
                ProjectileParams.Linear(48f, level: 1, destroyOnHit: true), origin: enemy.Position);
            sim.Step();
            Assert.AreEqual(1, barrage.MaterializingSwords.Count, "Ally orbit must begin materializing interceptor sword");
            Assert.AreEqual(ally.Id, barrage.MaterializingSwords[0].AnchorUnitId, "Materializing orbit sword must anchor on the ally hero");

            byte[] bytes;
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms)) sim.WriteState(w);
                bytes = ms.ToArray();
            }
            var mirror = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream(bytes))
            using (var r = new BinaryReader(ms))
                mirror.ReadState(r);
            var mBarrage = ShiroSwordBarrage.Of(mirror.GetUnit(master.Id));
            Assert.AreEqual(1, mBarrage.MaterializingSwords.Count);
            Assert.AreEqual(ally.Id, mBarrage.MaterializingSwords[0].AnchorUnitId, "Snapshot must preserve MaterializingSword.AnchorUnitId");

            float allyHpBefore = ally.Health;
            StepSeconds(sim, 0.55f);
            bool incomingAlive = false;
            for (int i = 0; i < sim.Projectiles.Count; i++)
                if (sim.Projectiles[i] == incoming) { incomingAlive = true; break; }
            Assert.IsFalse(incomingAlive, "Ally orbit must intercept and destroy incoming enemy LVL 1 projectile");
            Assert.AreEqual(allyHpBefore, ally.Health, 1e-3f);

            // Enemy dashes (LVL 1) through ally -> ally orbit spends 2nd sword and cancels enemy dash short of ally!
            var dp = DashParams.Default(60f);
            dp.Level = 1;
            sim.StartDash(enemy, enemy.Abilities[0], ally.Position - new Vector2(500f, 0f), 1100f, dp);
            StepSeconds(sim, 0.55f);
            Assert.IsNull(enemy.Dash, "Ally orbit must intercept and cancel enemy LVL 1 dash");
            Assert.AreEqual(0, allyOrbit.Swords, "Ally orbit must spend its 2nd sword to stop enemy dash");
            Assert.Greater(enemy.Position.X, ally.Position.X + 40f, "Intercepted dash must be stopped before reaching ally");

            // If ally dies during the 1 s cast, Execute aborts without granting orbit or emitting CueSelfOrbit.
            StepSeconds(sim, 1.0f);
            barrage.CooldownRemaining = 0f;
            ally.modifiers.Clear();
            Assert.IsTrue(sim.Apply(hero, Order.CastOn(fSlot, ally.Id, ally.Position).WithMaster(true)));
            StepSeconds(sim, 0.5f);
            ally.Health = 0f;
            bool sawAbortedCue = false;
            int remTicks = (int)MathF.Ceiling(0.6f * Simulation.TickRate);
            for (int t = 0; t < remTicks; t++)
            {
                sim.Step();
                for (int e = 0; e < sim.Events.Count; e++)
                {
                    var ev = sim.Events[e];
                    if (ev.UnitId == master.Id && ev.Kind == SimEventKind.AbilityCue && ev.SecondaryId == ShiroSwordBarrage.CueSelfOrbit)
                        sawAbortedCue = true;
                }
            }
            Assert.IsFalse(sawAbortedCue, "Aborted ally orbit cast must not emit CueSelfOrbit");
            Assert.IsNull(ShiroSwordOrbitModifier.Of(ally));
            Assert.IsNull(ShiroSwordOrbitModifier.Of(hero), "Aborted ally orbit cast must not fall back to own hero");
        }

        [Test]
        public void EnemyHomingCast_CancelsWithoutCooldownAndParksShiro_WhenTargetTurnsInvisibleOrLeavesVision()
        {
            var (sim, hero, master, barrage, _, fSlot, _) = SpawnShiro(Loadouts.Ikki);
            const int w = 96, h = 96;
            const float cell = 64f;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            Array.Fill(flags, MapNavGrid.NavWalkable);
            Array.Fill(zones, MapNavGrid.ZoneArena);
            sim.Nav = MapNavGrid.Create(w, h, cell, -3072f, -3072f, w, h, cell, flags, zones, new float[w * h]);

            var enemy = sim.Spawn(1, new Vector2(450f, 0f), 3000f, 300f, Loadouts.Zenitsu);
            sim.Rounds.UniversalShop = true;
            ShiroEvolution.Sync(sim, master);
            Assert.IsTrue(ShiroEvolution.HasStage(master, 7));
            Assert.IsTrue(sim.IsVisibleToTeam(enemy, hero.Team));

            // 1) Target turns invisible mid-cast -> cancels immediately without cooldown, parks Shirou, spawns zero swords.
            Assert.IsTrue(sim.Apply(hero, Order.CastOn(fSlot, enemy.Id, enemy.Position).WithMaster(true)));
            Assert.AreSame(barrage, master.Casting);
            Assert.AreEqual(ShiroCastMode.EnemyHoming, barrage.ActiveMode);
            Assert.AreEqual(MasterState.Active, master.MasterState);
            Assert.Greater(barrage.CooldownRemaining, 0f);

            StepSeconds(sim, 0.40f);
            Assert.AreSame(barrage, master.Casting);

            sim.ApplyModifier<InvisibleModifier>(enemy, enemy, 2f);
            Assert.IsFalse(sim.IsVisibleToTeam(enemy, hero.Team));
            sim.Step();

            Assert.IsNull(master.Casting, "EnemyHoming cast must cancel immediately when target turns invisible");
            Assert.AreEqual(0f, barrage.CooldownRemaining, 1e-4f, "Cancelled EnemyHoming cast must refund cooldown");
            Assert.AreEqual(ShiroCastMode.Point, barrage.ActiveMode);
            Assert.AreEqual(-1, barrage.AimTargetUnitId);
            Assert.AreEqual(-1, barrage.PendingHomingTargetId, "Cancelled cast must not queue homing swords");
            Assert.AreEqual(0, barrage.PendingHomingTotal);
            Assert.AreEqual(0, barrage.MaterializingSwords.Count, "Cancelled cast must not fall through to Point-Shot swords");
            Assert.AreEqual(0, sim.Projectiles.Count);

            StepSeconds(sim, 0.05f);
            Assert.AreEqual(MasterState.Parked, master.MasterState, "Shirou must park immediately after aborted EnemyHoming cast");
            StepSeconds(sim, 1.0f);
            Assert.AreEqual(-1, barrage.PendingHomingTargetId);
            Assert.AreEqual(0, sim.Projectiles.Count);

            // 2) Target moves out of team vision range mid-cast -> cancels immediately without cooldown, parks Shirou, spawns zero swords.
            enemy.modifiers.Clear();
            enemy.Position = new Vector2(450f, 0f);
            Assert.IsTrue(sim.IsVisibleToTeam(enemy, hero.Team));
            Assert.IsTrue(barrage.IsReady);

            Assert.IsTrue(sim.Apply(hero, Order.CastOn(fSlot, enemy.Id, enemy.Position).WithMaster(true)));
            StepSeconds(sim, 0.40f);
            Assert.AreSame(barrage, master.Casting);

            enemy.Position = new Vector2(2400f, 0f); // beyond HeroVisionRange (1800 u) and MasterVisionRange (1200 u)
            Assert.IsFalse(sim.IsVisibleToTeam(enemy, hero.Team));
            sim.Step();

            Assert.IsNull(master.Casting, "EnemyHoming cast must cancel immediately when target leaves vision");
            Assert.AreEqual(0f, barrage.CooldownRemaining, 1e-4f, "Cancelled EnemyHoming cast must refund cooldown");
            Assert.AreEqual(-1, barrage.PendingHomingTargetId);
            Assert.AreEqual(0, barrage.MaterializingSwords.Count);
            Assert.AreEqual(0, sim.Projectiles.Count);

            StepSeconds(sim, 0.05f);
            Assert.AreEqual(MasterState.Parked, master.MasterState, "Shirou must park immediately when target leaves vision");
            StepSeconds(sim, 1.0f);
            Assert.AreEqual(-1, barrage.PendingHomingTargetId);
            Assert.AreEqual(0, sim.Projectiles.Count);

            // 3) Point-cast F is NOT cancelled when an enemy turns invisible mid-cast.
            enemy.Position = new Vector2(450f, 0f);
            Assert.IsTrue(sim.Apply(hero, Order.Cast(fSlot, enemy.Position).WithMaster(true)));
            StepSeconds(sim, 0.40f);
            sim.ApplyModifier<InvisibleModifier>(enemy, enemy, 2f);
            StepSeconds(sim, 0.70f);
            Assert.AreEqual(4, sim.Projectiles.Count, "Point-Shot F must still complete when an enemy turns invisible");
        }

        [Test]
        public void Projection_PerStageDiscount_StacksWithStage5Discount_AcrossStages3To7()
        {
            var (sim, hero, master, _, proj, _, _) = SpawnShiro(Loadouts.Ikki);

            Assert.AreEqual(5, ShiroEvolution.StageDiscountPercent);
            Assert.AreEqual(25, ShiroEvolution.Stage5DiscountPercent);
            Assert.AreEqual(1, ShiroEvolution.StageCount(master));
            Assert.AreEqual(5, proj.DiscountPercent(master));

            // Stage 3: 3 * 5% = 15%
            AdvanceToEffectiveSeals(sim, master, 3);
            Assert.AreEqual(3, ShiroEvolution.StageCount(master));
            Assert.AreEqual(15, proj.DiscountPercent(master));
            Assert.AreEqual(5, proj.CostInSeals(ItemId.GuardCharm, master), "ceil(5 * 0.85) = 5");
            Assert.AreEqual(9, proj.CostInSeals(ItemId.IkkiRelic, master), "ceil(10 * 0.85) = 9");
            Assert.AreEqual(17, proj.CostInSeals(ItemId.ZelretchSword, master), "ceil(20 * 0.85) = 17");

            // Stage 4: 4 * 5% = 20%
            master.MasterMana = 20;
            SpendSeals(sim, master, 20);
            Assert.AreEqual(4, ShiroEvolution.StageCount(master));
            Assert.AreEqual(20, proj.DiscountPercent(master));
            Assert.AreEqual(4, proj.CostInSeals(ItemId.GuardCharm, master), "ceil(5 * 0.80) = 4");
            Assert.AreEqual(8, proj.CostInSeals(ItemId.IkkiRelic, master), "ceil(10 * 0.80) = 8");
            Assert.AreEqual(16, proj.CostInSeals(ItemId.ZelretchSword, master), "ceil(20 * 0.80) = 16");

            // Stage 5: 5 * 5% + 25% = 50%
            AdvanceToEffectiveSeals(sim, master, 4);
            Assert.AreEqual(5, ShiroEvolution.StageCount(master));
            Assert.AreEqual(50, proj.DiscountPercent(master));
            Assert.AreEqual(3, proj.CostInSeals(ItemId.GuardCharm, master), "ceil(5 * 0.50) = 3");
            Assert.AreEqual(5, proj.CostInSeals(ItemId.IkkiRelic, master), "ceil(10 * 0.50) = 5");
            Assert.AreEqual(10, proj.CostInSeals(ItemId.ZelretchSword, master), "ceil(20 * 0.50) = 10");

            // Stage 6: 6 * 5% + 25% = 55%
            AdvanceToEffectiveSeals(sim, master, 5);
            Assert.AreEqual(6, ShiroEvolution.StageCount(master));
            Assert.AreEqual(55, proj.DiscountPercent(master));
            Assert.AreEqual(3, proj.CostInSeals(ItemId.GuardCharm, master), "ceil(5 * 0.45) = 3");
            Assert.AreEqual(5, proj.CostInSeals(ItemId.IkkiRelic, master), "ceil(10 * 0.45) = 5");
            Assert.AreEqual(9, proj.CostInSeals(ItemId.ZelretchSword, master), "ceil(20 * 0.45) = 9");

            // Stage 7: 7 * 5% + 25% = 60%
            sim.AddHolyGrailShards(hero, 1);
            Assert.IsTrue(sim.SpendHolyGrailShard(hero, RoundState.BoonMasterUpgrade));
            Assert.AreEqual(7, ShiroEvolution.StageCount(master));
            Assert.AreEqual(60, proj.DiscountPercent(master));
            Assert.AreEqual(2, proj.CostInSeals(ItemId.GuardCharm, master), "ceil(5 * 0.40) = 2");
            Assert.AreEqual(4, proj.CostInSeals(ItemId.IkkiRelic, master), "ceil(10 * 0.40) = 4");
            Assert.AreEqual(8, proj.CostInSeals(ItemId.ZelretchSword, master), "ceil(20 * 0.40) = 8");
        }

        [Test]
        public void Projection_FreeProjections_GrantPerRoundFromStage3_CapAt3_SpendBeforeSeals_WorkAtZeroMana_AndRoundTrip()
        {
            var sim = new Simulation();
            var hero = sim.Spawn(0, new Vector2(-300f, 0f), 2000f, 300f, Loadouts.Ikki);
            var master = sim.SpawnMaster(hero, Loadouts.Shiro);
            var proj = ShiroProjection.Of(master);
            int rSlot = -1;
            for (int i = 0; i < master.Abilities.Count; i++)
                if (master.Abilities[i] is MasterProvisionPassive) { rSlot = i; break; }

            sim.StartMatch(new Vector2(-300f, 0f), new Vector2(300f, 0f), startRoundImmediately: true);

            Assert.AreEqual(3, proj.MaxFreeProjections);
            Assert.IsTrue(proj.IsUnlocked(master), "Projection unlocks from Stage 1 (Round 1)");
            Assert.AreEqual(1, proj.FreeProjections, "Round 1 grants +1 free projection immediately");
            Assert.AreEqual((1, 3), proj.SlotCounter(master));

            // Rounds 2..4: stacks +1/round up to cap 3, staying capped through Round 6 (Stage 3)
            sim.EndRound(-1); sim.StartRound();
            Assert.AreEqual(2, proj.FreeProjections);
            sim.EndRound(-1); sim.StartRound();
            Assert.AreEqual(3, proj.FreeProjections);
            sim.EndRound(-1); sim.StartRound();
            Assert.AreEqual(3, proj.FreeProjections, "Free projections must cap at MaxFreeProjections (3)");
            Assert.AreEqual((3, 3), proj.SlotCounter(master));

            // Advance to Round 6 (Stage 3) so GuardCharm cost is 5 seals for the spend-order check below.
            sim.EndRound(-1); sim.StartRound();
            sim.EndRound(-1); sim.StartRound();
            Assert.IsTrue(ShiroEvolution.HasStage(master, 3));
            Assert.AreEqual(3, proj.FreeProjections);

            // Snapshot round-trip preserves FreeProjections
            byte[] bytes;
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms)) sim.WriteState(w);
                bytes = ms.ToArray();
            }
            var mirror = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream(bytes))
            using (var r = new BinaryReader(ms))
                mirror.ReadState(r);
            Assert.AreEqual(3, ShiroProjection.Of(mirror.GetUnit(master.Id)).FreeProjections);

            // Works with 0 MasterMana: projects DustOfAppearance (1000g -> 1 seal) using 1 free projection without spending real seals
            master.MasterMana = 0;
            int spentBefore = ShiroEvolution.TotalManaSpent(master);
            Assert.IsTrue(proj.CanStartProjection(sim, master, ItemId.DustOfAppearance, out _));
            Assert.AreEqual(1, proj.PlannedSeals(sim, master, ItemId.DustOfAppearance));
            Assert.IsTrue(sim.Apply(hero, Order.CastLine(rSlot, default, (int)ItemId.DustOfAppearance).WithMaster(true)));
            StepSeconds(sim, 1.1f);
            Assert.AreEqual(2, proj.FreeProjections, "1 free projection spent");
            Assert.AreEqual(0, master.MasterMana);
            Assert.AreEqual(spentBefore, ShiroEvolution.TotalManaSpent(master), "Free projection must not increment real spent seals");
            Assert.GreaterOrEqual(hero.FindItemSlot(ItemId.DustOfAppearance), 0);

            // Spends FreeProjections FIRST before real Command Seals: GuardCharm (5 seals at Stage 3) with 2 free + 3 real seals
            master.MasterMana = 3;
            Assert.AreEqual(5, proj.CostInSeals(ItemId.GuardCharm, master));
            Assert.AreEqual(5, proj.PlannedSeals(sim, master, ItemId.GuardCharm));
            Assert.IsTrue(sim.Apply(hero, Order.CastLine(rSlot, default, (int)ItemId.GuardCharm).WithMaster(true)));
            StepSeconds(sim, 2.2f);
            Assert.AreEqual(0, proj.FreeProjections, "First 2 seals must consume FreeProjections first");
            Assert.AreEqual(3, master.MasterMana, "Real Command Seals must remain untouched while FreeProjections are spent");
            Assert.AreEqual(2, proj.GetProgress(ItemId.GuardCharm));
            Assert.AreEqual(spentBefore, ShiroEvolution.TotalManaSpent(master));

            StepSeconds(sim, 3.1f);
            Assert.AreEqual(0, proj.FreeProjections);
            Assert.AreEqual(0, master.MasterMana, "Remaining 3 seals spend real Command Seals");
            Assert.AreEqual(spentBefore + 3, ShiroEvolution.TotalManaSpent(master));
            Assert.GreaterOrEqual(hero.FindItemSlot(ItemId.GuardCharm), 0);
            Assert.AreEqual((0, 0), proj.SlotCounter(master));

            // Rematch starts Round 1 fresh with +1 free projection immediately.
            sim.Rematch();
            Assert.AreEqual(1, proj.FreeProjections);
        }

        [Test]
        public void Projection_BlackMarketExclusives_Cost75PercentMore_WhileBaseShopAndRelicStayUnchanged()
        {
            var (sim, hero, master, _, proj, _, _) = SpawnShiro(Loadouts.Ikki);

            Assert.AreEqual(75, proj.BlackMarketCostBonusPercent);

            // EffectiveGoldCost: Black Market exclusives get +75%, others unchanged
            Assert.AreEqual(5250, proj.EffectiveGoldCost(ItemId.BlinkDagger));
            Assert.AreEqual(10500, proj.EffectiveGoldCost(ItemId.FatePig));
            Assert.AreEqual(17500, proj.EffectiveGoldCost(ItemId.DanteClock));
            Assert.AreEqual(10500, proj.EffectiveGoldCost(ItemId.BlackMarketGuard));
            Assert.AreEqual(8750, proj.EffectiveGoldCost(ItemId.Squash));
            Assert.AreEqual(21875, proj.EffectiveGoldCost(ItemId.Strashilka));
            Assert.AreEqual(17500, proj.EffectiveGoldCost(ItemId.BigBob));
            Assert.AreEqual(5000, proj.EffectiveGoldCost(ItemId.GuardCharm));
            Assert.AreEqual(2500, proj.EffectiveGoldCost(ItemId.WardObserver));
            Assert.AreEqual(750, proj.EffectiveGoldCost(ItemId.WardSentry));
            Assert.AreEqual(500, proj.EffectiveGoldCost(ItemId.DustOfAppearance));
            Assert.AreEqual(10500, proj.EffectiveGoldCost(ItemId.Contract));
            Assert.AreEqual(10000, proj.EffectiveGoldCost(ItemId.IkkiRelic));
            Assert.AreEqual(20000, proj.EffectiveGoldCost(ItemId.ZelretchSword));

            // Undiscounted (caster == null) base seal costs
            Assert.AreEqual(6, proj.CostInSeals(ItemId.BlinkDagger), "5250g -> 6 base seals");
            Assert.AreEqual(11, proj.CostInSeals(ItemId.FatePig), "10500g -> 11 base seals");
            Assert.AreEqual(18, proj.CostInSeals(ItemId.DanteClock), "17500g -> 18 base seals");
            Assert.AreEqual(11, proj.CostInSeals(ItemId.BlackMarketGuard), "10500g -> 11 base seals");
            Assert.AreEqual(9, proj.CostInSeals(ItemId.Squash), "8750g -> 9 base seals");
            Assert.AreEqual(22, proj.CostInSeals(ItemId.Strashilka), "21875g -> 22 base seals");
            Assert.AreEqual(18, proj.CostInSeals(ItemId.BigBob), "17500g -> 18 base seals");
            Assert.AreEqual(5, proj.CostInSeals(ItemId.GuardCharm));
            Assert.AreEqual(10, proj.CostInSeals(ItemId.IkkiRelic));
            Assert.AreEqual(20, proj.CostInSeals(ItemId.ZelretchSword));

            // Stage 3 (15% discount)
            AdvanceToEffectiveSeals(sim, master, 3);
            Assert.AreEqual(6, proj.CostInSeals(ItemId.BlinkDagger, master), "ceil(6 * 0.85) = 6");
            Assert.AreEqual(16, proj.CostInSeals(ItemId.DanteClock, master), "ceil(18 * 0.85) = 16");
            Assert.AreEqual(19, proj.CostInSeals(ItemId.Strashilka, master), "ceil(22 * 0.85) = 19");

            // Stage 5 (50% discount)
            master.MasterMana = 20;
            SpendSeals(sim, master, 20);
            AdvanceToEffectiveSeals(sim, master, 4);
            Assert.AreEqual(3, proj.CostInSeals(ItemId.BlinkDagger, master), "ceil(6 * 0.50) = 3");
            Assert.AreEqual(9, proj.CostInSeals(ItemId.DanteClock, master), "ceil(18 * 0.50) = 9");
            Assert.AreEqual(11, proj.CostInSeals(ItemId.Strashilka, master), "ceil(22 * 0.50) = 11");

            // Stage 7 (60% discount)
            AdvanceToEffectiveSeals(sim, master, 5);
            sim.AddHolyGrailShards(hero, 1);
            Assert.IsTrue(sim.SpendHolyGrailShard(hero, RoundState.BoonMasterUpgrade));
            Assert.AreEqual(3, proj.CostInSeals(ItemId.BlinkDagger, master), "ceil(6 * 0.40) = 3");
            Assert.AreEqual(8, proj.CostInSeals(ItemId.DanteClock, master), "ceil(18 * 0.40) = 8");
            Assert.AreEqual(9, proj.CostInSeals(ItemId.Strashilka, master), "ceil(22 * 0.40) = 9");
        }
    }
}
