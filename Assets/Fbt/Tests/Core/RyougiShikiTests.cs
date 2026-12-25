using System;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class RyougiShikiTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static Unit SpawnRyougi(Simulation sim, int team, Vector2 pos)
        {
            var kv = HeroData.Hero(Loadouts.RyougiShikiHero);
            return sim.Spawn(team, pos, Kv1.Float(kv, "StatusHealth"), Kv1.Float(kv, "MovementSpeed"), Loadouts.RyougiShiki);
        }

        [Test]
        public void Loadout_IsSandboxOnlyWithExpectedSlotsAndWireId()
        {
            Assert.IsTrue(Loadouts.SandboxHeroes.Contains(Loadouts.RyougiShiki));
            Assert.IsFalse(Loadouts.PlayableHeroes.Contains(Loadouts.RyougiShiki));
            Assert.IsTrue(Loadouts.IsSandboxOnly(Loadouts.RyougiShiki));
            Assert.AreEqual(Loadouts.RyougiShikiHero, Loadouts.HeroKey(Loadouts.RyougiShiki));

            byte wire = Loadouts.WireIdOf(Loadouts.RyougiShiki);
            Assert.AreNotEqual(Loadouts.WireIdCustomString, wire);
            Assert.AreEqual(Loadouts.RyougiShiki, Loadouts.FromWireId(wire));

            var sim = new Simulation();
            var hero = SpawnRyougi(sim, 0, Vector2.Zero);
            var slots = Loadouts.Slots(Loadouts.RyougiShiki);
            Assert.AreEqual(8, slots.Count);
            Assert.IsInstanceOf<RyougiShikiQ>(hero.Abilities[slots[0]]);
            Assert.IsInstanceOf<RyougiShikiW>(hero.Abilities[slots[1]]);
            Assert.IsInstanceOf<RyougiShikiE>(hero.Abilities[slots[2]]);
            Assert.IsInstanceOf<RyougiShikiD>(hero.Abilities[slots[3]]);
            Assert.AreEqual(-1, slots[4], "F slot is empty for now");
            Assert.IsInstanceOf<RyougiShikiR>(hero.Abilities[slots[5]]);
            Assert.IsInstanceOf<RyougiShikiT>(hero.Abilities[slots[6]]);
            Assert.AreEqual(-1, slots[7], "G slot is empty for now");
        }

        [Test]
        public void Q_DoesNotRicochetOrSpawnKnifeOnUnits_RicochetsOffGroundKnifeAndTerrainToSpawnKnife()
        {
            // Part A: throwing straight through an enemy unit deals damage, does NOT ricochet, and spawns NO knife.
            var sim = new Simulation();
            var shiki = SpawnRyougi(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 10000f, 300f, Loadouts.Proto);
            int qIdx = SimTest.AbilityIndex<RyougiShikiQ>(shiki);
            var d = RyougiShikiD.Of(shiki);
            float hpBefore = enemy.Health;
            var q1 = RyougiShikiQ.Of(shiki);
            Assert.IsTrue(q1.PredictFromAim(sim, shiki, enemy.Position, out var plainPred));
            Assert.IsFalse(plainPred.WillSpawnKnife, "Unricocheted Q aim prediction must report WillSpawnKnife=false");

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(qIdx, enemy.Position)));
            SimTest.StepSeconds(sim, 1.0f);

            Assert.Less(enemy.Health, hpBefore, "Q must damage the enemy it pierces");
            Assert.AreEqual(0, d.Knives.Count, "Q must NOT spawn a ground knife when it never ricocheted");

            // Part B: throwing Q at an existing ground knife ricochets off it toward a nearby enemy and spawns a new ground knife.
            var sim2 = new Simulation();
            var shiki2 = SpawnRyougi(sim2, 0, Vector2.Zero);
            var enemy2 = sim2.Spawn(1, new Vector2(350f, 260f), 10000f, 300f, Loadouts.Proto);
            int qIdx2 = SimTest.AbilityIndex<RyougiShikiQ>(shiki2);
            var d2 = RyougiShikiD.Of(shiki2);
            var q2 = RyougiShikiQ.Of(shiki2);

            d2.SpawnKnife(sim2, shiki2, new Vector2(350f, 0f), 0f, armDelay: 0f);
            Assert.AreEqual(1, d2.Knives.Count);

            float hpBefore2 = enemy2.Health;
            Assert.IsTrue(q2.PredictFromAim(sim2, shiki2, new Vector2(350f, 0f), out var knifePred));
            Assert.IsTrue(knifePred.WillSpawnKnife, "Q aimed at a ground knife must predict a landing spot");
            Assert.IsTrue(sim2.Apply(shiki2, Order.Cast(qIdx2, new Vector2(350f, 0f))));

            bool sawRicocheted = false;
            bool sawFlightPred = false;
            Vector2 flightLanding = default;
            int ticks = TestTime.Ticks(1.2f);
            for (int i = 0; i < ticks; i++)
            {
                sim2.Step();
                var p = sim2.ProjectileOf(shiki2, q2);
                if (p != null && p.Ricocheted)
                {
                    sawRicocheted = true;
                    if (!sawFlightPred && q2.PredictFromProjectile(sim2, shiki2, p, out var fp) && fp.WillSpawnKnife)
                    {
                        sawFlightPred = true;
                        flightLanding = fp.LandingPoint;
                    }
                }
            }

            Assert.IsTrue(sawRicocheted, "Q must ricochet off Ryougi's ground knife");
            Assert.IsTrue(sawFlightPred, "In-flight ricocheted Q must predict its landing spot");
            Assert.Less(enemy2.Health, hpBefore2, "Ricocheted Q must redirect toward and hit the nearby enemy");
            Assert.AreEqual(2, d2.Knives.Count, "Ricocheted Q must spawn a second ground knife on finish");
            Assert.Less(Vector2.Distance(knifePred.LandingPoint, d2.Knives[1].Position), 30f,
                "Pre-throw Q landing prediction must match actual spawned ground knife");
            Assert.Less(Vector2.Distance(flightLanding, d2.Knives[1].Position), 30f,
                "In-flight Q landing prediction must match actual spawned ground knife");

            // Part C: throwing Q into solid terrain on Fuyuki nav ricochets and spawns a ground knife.
            var nav = TestData.FuyukiNav();
            Assert.IsTrue(FindWalkableSpotNearWall(nav, out var origin, out var wallPoint),
                "Expected a walkable spot facing a solid wall on Fuyuki nav");

            var sim3 = new Simulation { Nav = nav };
            var shiki3 = SpawnRyougi(sim3, 0, origin);
            int qIdx3 = SimTest.AbilityIndex<RyougiShikiQ>(shiki3);
            var d3 = RyougiShikiD.Of(shiki3);
            var q3 = RyougiShikiQ.Of(shiki3);

            Assert.IsTrue(q3.PredictFromAim(sim3, shiki3, wallPoint, out var wallPred));
            Assert.IsTrue(wallPred.WillSpawnKnife, "Q aimed at solid Fuyuki wall must predict a landing spot");

            Assert.IsTrue(sim3.Apply(shiki3, Order.Cast(qIdx3, wallPoint)));
            bool wallRicocheted = false;
            for (int i = 0; i < TestTime.Ticks(1.2f); i++)
            {
                sim3.Step();
                var p = sim3.ProjectileOf(shiki3, q3);
                if (p != null && p.Ricocheted) wallRicocheted = true;
            }

            Assert.IsTrue(wallRicocheted, "Q must ricochet off solid terrain");
            Assert.GreaterOrEqual(d3.Knives.Count, 1, "Q must spawn a ground knife after a terrain ricochet");
            Assert.Less(Vector2.Distance(wallPred.LandingPoint, d3.Knives[0].Position), 40f,
                "Wall-ricochet Q prediction must match actual spawned ground knife");
        }

        static bool FindWalkableSpotNearWall(MapNavGrid nav, out Vector2 origin, out Vector2 wallPoint)
        {
            var dirs = new[] { Vector2.UnitX, -Vector2.UnitX, Vector2.UnitY, -Vector2.UnitY };
            for (float x = -3000f; x <= 3000f; x += 256f)
            for (float y = -3000f; y <= 3000f; y += 256f)
            {
                if (!nav.IsWalkablePoint(x, y)) continue;
                var o = new Vector2(x, y);
                for (int d = 0; d < dirs.Length; d++)
                {
                    var probe = o + dirs[d] * 420f;
                    if (!nav.TraceDashSegment(o, probe, out var hit) && Vector2.Distance(o, hit) >= 140f)
                    {
                        origin = o;
                        wallPoint = probe;
                        return true;
                    }
                }
            }
            origin = default;
            wallPoint = default;
            return false;
        }

        [Test]
        public void W_RequiresKnifeOrEnemy_DamagesPath_AndResetsCooldownOnKnifePickup()
        {
            var sim = new Simulation();
            var shiki = SpawnRyougi(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 10000f, 300f, Loadouts.Proto);
            int wIdx = SimTest.AbilityIndex<RyougiShikiW>(shiki);
            var w = RyougiShikiW.Of(shiki);
            var d = RyougiShikiD.Of(shiki);

            // Empty ground with no knife or enemy near cursor is rejected.
            Assert.IsFalse(sim.Apply(shiki, Order.Cast(wIdx, new Vector2(0f, 450f))),
                "W must reject empty ground with neither knife nor enemy");

            // Dash onto an enemy: deals damage and goes on cooldown.
            float hpBefore = enemy.Health;
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(wIdx, enemy.Id, enemy.Position)));
            SimTest.StepSeconds(sim, 0.5f);
            Assert.Less(enemy.Health, hpBefore, "W dash must damage enemies along its path");
            Assert.Greater(w.CooldownRemaining, 0f, "W must stay on cooldown when no knife was picked up");

            // Walking onto a ground knife triggers pickup slash and resets W cooldown.
            d.SpawnKnife(sim, shiki, shiki.Position + new Vector2(180f, 0f), 0f, armDelay: 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.Move(shiki.Position + new Vector2(180f, 0f))));
            SimTest.StepSeconds(sim, 0.8f);
            Assert.AreEqual(0, d.Knives.Count, "Walking over a knife must pick it up");
            Assert.AreEqual(0f, w.CooldownRemaining, 1e-4f, "Picking up a knife must immediately reset W cooldown");

            // Dash through enemy onto a knife behind them: damages enemy with path + pickup slash and refreshes W.
            shiki.Position = Vector2.Zero;
            enemy.Position = new Vector2(240f, 0f);
            var knifePos = new Vector2(460f, 0f);
            d.SpawnKnife(sim, shiki, knifePos, 0f, armDelay: 0f);

            float hpBeforeCombo = enemy.Health;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(wIdx, knifePos)));
            SimTest.StepSeconds(sim, 0.5f);

            Assert.Less(enemy.Health, hpBeforeCombo, "W through enemy onto knife must damage the enemy");
            Assert.AreEqual(0, d.Knives.Count, "Dashing onto a knife must pick it up");
            Assert.AreEqual(0f, w.CooldownRemaining, 1e-4f, "Dashing onto a knife must immediately reset W cooldown");
        }

        [Test]
        public void E_BackhopsCaster_AndSpawnsKnifeOnlyOnEnemyHit()
        {
            // Miss: hops back, spawns NO knife.
            var sim = new Simulation();
            var shiki = SpawnRyougi(sim, 0, Vector2.Zero);
            int eIdx = SimTest.AbilityIndex<RyougiShikiE>(shiki);
            var d = RyougiShikiD.Of(shiki);

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(eIdx, new Vector2(500f, 0f))));
            SimTest.StepSeconds(sim, 0.8f);

            Assert.Less(shiki.Position.X, -100f, "E must hop Ryougi backwards away from the throw direction");
            Assert.AreEqual(0, d.Knives.Count, "Missed E must NOT spawn a ground knife");

            // Hit: hops back, damages enemy, spawns 1 knife behind enemy.
            var sim2 = new Simulation();
            var shiki2 = SpawnRyougi(sim2, 0, Vector2.Zero);
            var enemy = sim2.Spawn(1, new Vector2(360f, 0f), 10000f, 300f, Loadouts.Proto);
            int eIdx2 = SimTest.AbilityIndex<RyougiShikiE>(shiki2);
            var d2 = RyougiShikiD.Of(shiki2);
            float hpBefore = enemy.Health;

            Assert.IsTrue(sim2.Apply(shiki2, Order.Cast(eIdx2, enemy.Position)));
            SimTest.StepSeconds(sim2, 0.8f);

            Assert.Less(shiki2.Position.X, -100f, "E must hop Ryougi backwards on hit too");
            Assert.Less(enemy.Health, hpBefore, "E knife must damage the enemy");
            Assert.AreEqual(1, d2.Knives.Count, "E must spawn a ground knife when it hits an enemy");
            Assert.Greater(d2.Knives[0].Position.X, enemy.Position.X, "E ground knife should land behind the hit target");
        }

        [Test]
        public void T_PreservesMovement_LandsDirectlyOnRyougiToRefreshW_OrSticksWhenEscapedDuringLock()
        {
            // Part A: moving while T is airborne -> knife tracks Ryougi, lands directly on her, resets W.
            var sim = new Simulation();
            var shiki = SpawnRyougi(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(360f, 0f), 10000f, 300f, Loadouts.Proto);
            int tIdx = SimTest.AbilityIndex<RyougiShikiT>(shiki);
            var t = RyougiShikiT.Of(shiki);
            var w = RyougiShikiW.Of(shiki);
            var d = RyougiShikiD.Of(shiki);
            w.CooldownRemaining = 6f;

            Assert.IsTrue(sim.Apply(shiki, Order.Move(new Vector2(360f, 0f))));
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(tIdx, shiki.Position)));
            Assert.IsTrue(shiki.MoveTarget.HasValue, "T must not interrupt movement");
            Assert.AreEqual(1, t.FallingKnives.Count);

            float hpBefore = enemy.Health;
            SimTest.StepSeconds(sim, t.FallDelay + 0.15f);

            Assert.AreEqual(0, t.FallingKnives.Count);
            Assert.AreEqual(0f, w.CooldownRemaining, 1e-4f, "T landing directly on Ryougi must pick up and reset W");
            Assert.Less(enemy.Health, hpBefore, "T landing on Ryougi next to an enemy must trigger D pickup slash");
            Assert.AreEqual(0, d.Knives.Count, "Caught T knife is immediately consumed on arrival");

            // Part B: escaping out of pickup radius during lock window leaves the knife planted on the ground.
            var sim2 = new Simulation();
            var shiki2 = SpawnRyougi(sim2, 0, Vector2.Zero);
            int tIdx2 = SimTest.AbilityIndex<RyougiShikiT>(shiki2);
            var t2 = RyougiShikiT.Of(shiki2);
            var d2 = RyougiShikiD.Of(shiki2);

            Assert.IsTrue(sim2.Apply(shiki2, Order.Cast(tIdx2, Vector2.Zero)));
            SimTest.StepSeconds(sim2, t2.FallDelay - t2.LockWindow * 0.4f);
            Assert.AreEqual(1, t2.FallingKnives.Count);
            Assert.IsTrue(t2.FallingKnives[0].Locked, "T should lock final plunge spot during its lock window");

            shiki2.Position = new Vector2(400f, 0f);
            SimTest.StepSeconds(sim2, t2.LockWindow + 0.15f);

            Assert.AreEqual(1, d2.Knives.Count, "When Ryougi dashes out during the lock window, T leaves a knife on the ground");
        }

        [Test]
        public void R_ExecutesThreeThrusts_FourthLaunchAndBackVault_MidAirKnifeThrow_AndRespectsInterruptGuards()
        {
            var sim = new Simulation();
            var shiki = SpawnRyougi(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(160f, 0f), 10000f, 300f, Loadouts.Proto);
            int rIdx = SimTest.AbilityIndex<RyougiShikiR>(shiki);
            var r = RyougiShikiR.Of(shiki);
            var d = RyougiShikiD.Of(shiki);

            Assert.IsTrue(r.RequiresUnitTarget, "R must require a unit target");
            Assert.IsFalse(sim.Apply(shiki, Order.Cast(rIdx, enemy.Position)),
                "R must reject ground-point casts without a unit target");

            // Distant target triggers chase (PendingCast) instead of striking from afar.
            var farEnemy = sim.Spawn(1, new Vector2(560f, 0f), 10000f, 300f, Loadouts.Proto);
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(rIdx, farEnemy.Id, farEnemy.Position)));
            Assert.AreEqual(rIdx, shiki.PendingCastAbilityIndex, "Out-of-range R cast must chase into melee range");
            Assert.IsNull(shiki.Casting, "R must not start casting from 560u away");
            shiki.ClearPendingCast();
            shiki.MoveTarget = null;
            farEnemy.Position = new Vector2(2000f, 0f);

            float startHp = enemy.Health;
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(rIdx, enemy.Id, enemy.Position)));

            bool sawLaunchAir = false;
            bool sawVaultAir = false;
            bool sawKnifeThrown = false;
            float vaultStartX = 0f;
            float minVaultX = float.PositiveInfinity;

            for (int i = 0; i < TestTime.Ticks(2.5f); i++)
            {
                sim.Step();
                if (enemy.Knockback != null && enemy.Knockback.Height > 10f)
                    sawLaunchAir = true;
                if (r.Phase == RyougiShikiRPhase.AirVault)
                {
                    if (!sawVaultAir) vaultStartX = shiki.Position.X;
                    sawVaultAir = true;
                    if (shiki.Position.X < minVaultX) minVaultX = shiki.Position.X;
                    Assert.Greater(sim.UnitHeight(shiki), 0f, "Ryougi must be elevated while vaulting off the enemy");
                }
                if (r.KnifeThrown) sawKnifeThrown = true;
            }

            Assert.IsTrue(sawLaunchAir, "4th strike of R must launch the enemy into the air");
            Assert.IsTrue(sawVaultAir, "Ryougi must vault backwards in mid-air off the launched enemy");
            Assert.Less(minVaultX, vaultStartX - 100f, "R air vault must carry Ryougi backwards away from the enemy");
            Assert.IsTrue(sawKnifeThrown, "Ryougi must throw a knife mid-air during the vault");
            Assert.Less(enemy.Health, startHp, "R sequence must damage the enemy");
            Assert.AreEqual(RyougiShikiRPhase.None, r.Phase, "R must return cleanly to None after landing");
            Assert.AreEqual(0f, sim.UnitHeight(shiki), 1e-3f, "Caster height must return to 0 after landing");
            Assert.GreaterOrEqual(d.Knives.Count, 1, "Mid-air R knife hitting the enemy must leave a ground knife");

            // Interrupt safety: stunning Ryougi mid-AirVault aborts the throw and descends cleanly to ground.
            var sim2 = new Simulation();
            var shiki2 = SpawnRyougi(sim2, 0, Vector2.Zero);
            var enemy2 = sim2.Spawn(1, new Vector2(160f, 0f), 10000f, 300f, Loadouts.Proto);
            int rIdx2 = SimTest.AbilityIndex<RyougiShikiR>(shiki2);
            var r2 = RyougiShikiR.Of(shiki2);
            Assert.IsTrue(sim2.Apply(shiki2, Order.CastOn(rIdx2, enemy2.Id, enemy2.Position)));

            for (int i = 0; i < TestTime.Ticks(1.6f); i++)
            {
                sim2.Step();
                if (r2.Phase == RyougiShikiRPhase.AirVault) break;
            }
            Assert.AreEqual(RyougiShikiRPhase.AirVault, r2.Phase);
            sim2.ApplyModifier<StunModifier>(shiki2, enemy2, 0.4f);
            sim2.Step();
            Assert.AreEqual(RyougiShikiRPhase.FallingInterrupted, r2.Phase, "Stun during AirVault must enter smooth descent");

            SimTest.StepSeconds(sim2, 0.4f);
            Assert.AreEqual(RyougiShikiRPhase.None, r2.Phase);
            Assert.AreEqual(0f, sim2.UnitHeight(shiki2), 1e-3f, "Interrupted vault must not hang in the air");
        }

        [Test]
        public void Snapshot_RoundTripsAllKnifeAndRState_AndRoundResetClearsCleanly()
        {
            var sim = new Simulation();
            var shiki = SpawnRyougi(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(180f, 0f), 10000f, 300f, Loadouts.Proto);
            sim.StartMatch(Vector2.Zero, new Vector2(180f, 0f), Vector2.Zero, buyTime: 0f);

            var d = RyougiShikiD.Of(shiki);
            var t = RyougiShikiT.Of(shiki);
            var r = RyougiShikiR.Of(shiki);
            int tIdx = SimTest.AbilityIndex<RyougiShikiT>(shiki);
            int rIdx = SimTest.AbilityIndex<RyougiShikiR>(shiki);

            d.SpawnKnife(sim, shiki, new Vector2(360f, 120f), 1.2f, armDelay: 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(tIdx, shiki.Position)));
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(rIdx, enemy.Id, enemy.Position)));
            SimTest.StepSeconds(sim, 0.25f);

            SimTest.RoundTrip(sim);
            var mirror = new Simulation(isAuthority: false);
            SimTest.Restore(mirror, SimTest.Snapshot(sim));
            var mShiki = mirror.GetUnit(shiki.Id);
            Assert.AreEqual(d.Knives.Count, RyougiShikiD.Of(mShiki).Knives.Count);
            Assert.AreEqual(t.FallingKnives.Count, RyougiShikiT.Of(mShiki).FallingKnives.Count);
            Assert.AreEqual(r.Phase, RyougiShikiR.Of(mShiki).Phase);

            sim.EndRound(0, RoundEndReason.Forced);
            sim.Step();
            Assert.AreEqual(0, d.Knives.Count);
            Assert.AreEqual(0, t.FallingKnives.Count);
            Assert.AreEqual(RyougiShikiRPhase.None, r.Phase);
            SimTest.RoundTrip(sim);
        }

        sealed class StubChromaticModifier : Modifier
        {
            public int Cuts;
            public int Mask;
            public float Flash;
            public float Weight = 1f;
            public bool KeepOnDeath;

            public override bool SurvivesDeath => KeepOnDeath;
            public override float ChromaticScreenWeight => Weight;

            public override bool TryGetChromaticDrain(out int cutCount, out int hueMask, out float severFlash)
            {
                cutCount = Cuts;
                hueMask = Mask;
                severFlash = Flash;
                return Cuts > 0;
            }
        }

        [Test]
        public void ChromaticDrainPipeline_ReportsGradualColorSeverToGrayAndBlack()
        {
            var sim = new Simulation();
            var target = sim.Spawn(1, Vector2.Zero, 5000f, 350f, Loadouts.Proto);
            Assert.IsFalse(target.TryGetChromaticDrain(out _, out _, out _));

            var mod = new StubChromaticModifier { Parent = target, Caster = target, Remaining = 10f, Cuts = 5, Mask = 0b0000011111, Flash = 0.6f, Weight = 1f };
            target.modifiers.Add(mod);
            Assert.IsTrue(target.TryGetChromaticDrain(out int cuts, out int mask, out float flash));
            Assert.AreEqual(5, cuts);
            Assert.AreEqual(0b0000011111, mask);
            Assert.AreEqual(0.6f, flash, 1e-4f);

            mod.Cuts = 10;
            mod.Mask = 0x3FF;
            mod.KeepOnDeath = true;
            mod.Weight = 0.5f;
            Assert.IsTrue(target.TryGetScreenChromaticDrain(out int blackCuts, out int blackMask, out _, out float weight));
            Assert.AreEqual(10, blackCuts);
            Assert.AreEqual(0x3FF, blackMask);
            Assert.AreEqual(0.5f, weight, 1e-4f);
        }
    }
}
