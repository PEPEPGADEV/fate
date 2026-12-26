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
            Assert.IsInstanceOf<RyougiShikiF>(hero.Abilities[slots[4]]);
            Assert.IsInstanceOf<RyougiShikiR>(hero.Abilities[slots[5]]);
            Assert.IsInstanceOf<RyougiShikiT>(hero.Abilities[slots[6]]);
            Assert.IsInstanceOf<RyougiShikiG>(hero.Abilities[slots[7]]);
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
            // Miss: immediately jumps backwards before throwing mid-air, spawns NO knife.
            var sim = new Simulation();
            var shiki = SpawnRyougi(sim, 0, Vector2.Zero);
            int eIdx = SimTest.AbilityIndex<RyougiShikiE>(shiki);
            var eAb = RyougiShikiE.Of(shiki);
            var d = RyougiShikiD.Of(shiki);

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(eIdx, new Vector2(500f, 0f))));
            Assert.AreEqual(RyougiShikiEPhase.Backhop, eAb.Phase, "E must launch into Backhop immediately on cast");
            Assert.IsFalse(eAb.KnifeThrown, "E must begin jumping before throwing the knife");

            SimTest.StepSeconds(sim, 0.06f);
            Assert.Less(shiki.Position.X, -20f, "Ryougi must already be moving backwards before the throw");
            Assert.Greater(sim.UnitHeight(shiki), 15f, "Ryougi must already be airborne before the throw");
            Assert.IsFalse(eAb.KnifeThrown, "Knife must wait until mid-jump throw time");

            SimTest.StepSeconds(sim, 0.08f);
            Assert.IsTrue(eAb.KnifeThrown, "Ryougi must throw the knife mid-jump");
            Assert.AreEqual(RyougiShikiEPhase.Backhop, eAb.Phase, "Ryougi must still be finishing the backhop after throwing");
            Assert.IsNotNull(sim.ProjectileOf(shiki, eAb), "Thrown E knife must be in flight");

            SimTest.StepSeconds(sim, 0.7f);
            Assert.AreEqual(RyougiShikiEPhase.None, eAb.Phase, "E must finish cleanly back to None");
            Assert.AreEqual(0f, sim.UnitHeight(shiki), 1e-3f, "Caster height must return to 0 on touchdown");
            Assert.Less(shiki.Position.X, -180f, "E must hop Ryougi backwards away from the throw direction");
            Assert.AreEqual(0, d.Knives.Count, "Missed E must NOT spawn a ground knife");

            // Hit: hops back and throws mid-air, damages enemy, spawns 1 knife behind enemy.
            var sim2 = new Simulation();
            var shiki2 = SpawnRyougi(sim2, 0, Vector2.Zero);
            var enemy = sim2.Spawn(1, new Vector2(360f, 0f), 10000f, 300f, Loadouts.Proto);
            int eIdx2 = SimTest.AbilityIndex<RyougiShikiE>(shiki2);
            var d2 = RyougiShikiD.Of(shiki2);
            float hpBefore = enemy.Health;

            Assert.IsTrue(sim2.Apply(shiki2, Order.Cast(eIdx2, enemy.Position)));
            SimTest.StepSeconds(sim2, 0.8f);

            Assert.Less(shiki2.Position.X, -180f, "E must hop Ryougi backwards on hit too");
            Assert.Less(enemy.Health, hpBefore, "E knife must damage the enemy");
            Assert.AreEqual(1, d2.Knives.Count, "E must spawn a ground knife when it hits an enemy");
            Assert.Greater(d2.Knives[0].Position.X, enemy.Position.X, "E ground knife should land behind the hit target");

            // Interrupt safety: stunning mid-backhop before throw cancels the knife and descends cleanly.
            var sim3 = new Simulation();
            var shiki3 = SpawnRyougi(sim3, 0, Vector2.Zero);
            var stunner = sim3.Spawn(1, new Vector2(300f, 0f), 10000f, 300f, Loadouts.Proto);
            int eIdx3 = SimTest.AbilityIndex<RyougiShikiE>(shiki3);
            var eAb3 = RyougiShikiE.Of(shiki3);
            Assert.IsTrue(sim3.Apply(shiki3, Order.Cast(eIdx3, stunner.Position)));
            SimTest.StepSeconds(sim3, 0.05f);
            Assert.AreEqual(RyougiShikiEPhase.Backhop, eAb3.Phase);
            Assert.IsFalse(eAb3.KnifeThrown);

            sim3.ApplyModifier<StunModifier>(shiki3, stunner, 0.5f, isDirect: false);
            sim3.Step();
            Assert.AreEqual(RyougiShikiEPhase.FallingInterrupted, eAb3.Phase, "Stun mid-backhop must enter FallingInterrupted");
            Assert.IsNull(sim3.ProjectileOf(shiki3, eAb3), "Stun before throw time must cancel the unthrown knife");
            SimTest.StepSeconds(sim3, 0.25f);
            Assert.AreEqual(RyougiShikiEPhase.None, eAb3.Phase);
            Assert.AreEqual(0f, sim3.UnitHeight(shiki3), 1e-3f);

            // Rooted E still throws in place without hopping backwards.
            var sim4 = new Simulation();
            var shiki4 = SpawnRyougi(sim4, 0, Vector2.Zero);
            var enemy4 = sim4.Spawn(1, new Vector2(360f, 0f), 10000f, 300f, Loadouts.Proto);
            int eIdx4 = SimTest.AbilityIndex<RyougiShikiE>(shiki4);
            var eAb4 = RyougiShikiE.Of(shiki4);
            sim4.ApplyModifier<RootModifier>(shiki4, enemy4, 1.0f, isDirect: false);
            float hpBeforeRooted = enemy4.Health;
            Assert.IsTrue(sim4.Apply(shiki4, Order.Cast(eIdx4, enemy4.Position)));
            Assert.IsFalse(eAb4.IsHopping, "Rooted E must not backhop");
            SimTest.StepSeconds(sim4, 0.5f);
            Assert.AreEqual(0f, shiki4.Position.X, 1e-3f, "Rooted E must stay at cast position");
            Assert.Less(enemy4.Health, hpBeforeRooted, "Rooted E must still throw and damage enemy");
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
        public void D_VaultsOverTargetedEnemy_DropsKnifeUnderTarget_AndInterruptsCleanlyOnStun()
        {
            var sim = new Simulation();
            var shiki = SpawnRyougi(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(260f, 0f), 10000f, 300f, Loadouts.Proto);
            int dIdx = SimTest.AbilityIndex<RyougiShikiD>(shiki);
            var d = RyougiShikiD.Of(shiki);
            var w = RyougiShikiW.Of(shiki);

            Assert.IsFalse(d.IsPassive, "D must be actively castable");
            Assert.IsTrue(d.RequiresUnitTarget, "D must require a targeted unit");
            Assert.IsFalse(sim.Apply(shiki, Order.Cast(dIdx, enemy.Position)),
                "D must reject ground casts without a target unit");

            // Out-of-range enemy triggers chase (PendingCast) instead of vaulting from afar.
            var farEnemy = sim.Spawn(1, new Vector2(900f, 0f), 10000f, 300f, Loadouts.Proto);
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(dIdx, farEnemy.Id, farEnemy.Position)));
            Assert.AreEqual(dIdx, shiki.PendingCastAbilityIndex, "Out-of-range D must chase into CastRange");
            Assert.IsNull(shiki.Casting, "D must not start casting from 900u away");
            shiki.ClearPendingCast();
            shiki.MoveTarget = null;
            farEnemy.Position = new Vector2(3000f, 0f);

            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(dIdx, enemy.Id, enemy.Position)));

            float peakHeight = 0f;
            bool sawVaulting = false;
            for (int i = 0; i < TestTime.Ticks(1.0f); i++)
            {
                sim.Step();
                if (d.Phase == RyougiShikiDPhase.Vaulting)
                    sawVaulting = true;
                float h = sim.UnitHeight(shiki);
                if (h > peakHeight) peakHeight = h;
            }

            Assert.IsTrue(sawVaulting, "D must enter Vaulting phase");
            Assert.Greater(peakHeight, 60f, "D must lift Ryougi cleanly during the somersault vault");
            Assert.AreEqual(RyougiShikiDPhase.None, d.Phase, "D must finish cleanly back to None");
            Assert.AreEqual(0f, sim.UnitHeight(shiki), 1e-3f, "Caster height must return to 0 on landing");
            Assert.Greater(shiki.Position.X, enemy.Position.X + 80f, "D must land behind the targeted enemy");
            Assert.AreEqual(1, d.Knives.Count, "D must leave a ground knife underneath the enemy without self-picking it up");
            Assert.Less(Vector2.Distance(d.Knives[0].Position, enemy.Position), 40f,
                "Knife dropped by D must sit directly underneath the enemy");
            Assert.Greater(d.CooldownRemaining, 0f, "Active D must go on cooldown after vaulting");

            // Passive still works while D active is on cooldown: W onto the dropped knife resets W and slashes enemy.
            w.CooldownRemaining = 6f;
            float hpBefore = enemy.Health;
            Assert.IsTrue(sim.Apply(shiki, Order.Move(d.Knives[0].Position)));
            SimTest.StepSeconds(sim, 0.9f);
            Assert.AreEqual(0, d.Knives.Count, "Walking back onto D's knife must pick it up while D is on cooldown");
            Assert.AreEqual(0f, w.CooldownRemaining, 1e-4f, "Picking up D's knife must reset W cooldown");
            Assert.Less(enemy.Health, hpBefore, "Picking up D's knife next to the enemy must trigger passive pickup slash");

            // Interrupt safety: stunning mid-vault descends cleanly without hanging in midair.
            var sim2 = new Simulation();
            var shiki2 = SpawnRyougi(sim2, 0, Vector2.Zero);
            var enemy2 = sim2.Spawn(1, new Vector2(300f, 0f), 10000f, 300f, Loadouts.Proto);
            int dIdx2 = SimTest.AbilityIndex<RyougiShikiD>(shiki2);
            var d2 = RyougiShikiD.Of(shiki2);
            Assert.IsTrue(sim2.Apply(shiki2, Order.CastOn(dIdx2, enemy2.Id, enemy2.Position)));

            for (int i = 0; i < TestTime.Ticks(0.4f); i++)
            {
                sim2.Step();
                if (d2.Phase == RyougiShikiDPhase.Vaulting && sim2.UnitHeight(shiki2) > 40f) break;
            }
            Assert.AreEqual(RyougiShikiDPhase.Vaulting, d2.Phase);
            sim2.ApplyModifier<StunModifier>(shiki2, enemy2, 0.4f);
            sim2.Step();
            Assert.AreEqual(RyougiShikiDPhase.FallingInterrupted, d2.Phase, "Stun mid-vault must enter FallingInterrupted");

            SimTest.StepSeconds(sim2, 0.35f);
            Assert.AreEqual(RyougiShikiDPhase.None, d2.Phase);
            Assert.AreEqual(0f, sim2.UnitHeight(shiki2), 1e-3f, "Interrupted D vault must land back to height 0");
        }

        [Test]
        public void F_BoomerangCurvesLongRangeAroundAndIntoClickedTarget_NotBackToCaster_AndHandlesParry()
        {
            // Part A: long-range (1400u) boomerang sweeps wide right, wraps behind target, and hooks into clicked position even if Ryougi moves away.
            var sim = new Simulation();
            var shiki = SpawnRyougi(sim, 0, Vector2.Zero);
            var targetPos = new Vector2(1400f, 0f);
            var targetEnemy = sim.Spawn(1, targetPos, 10000f, 300f, Loadouts.Proto);
            var rightFlankEnemy = sim.Spawn(1, new Vector2(1040f, -310f), 10000f, 300f, Loadouts.Proto);
            var apexEnemy = sim.Spawn(1, new Vector2(1650f, 0f), 10000f, 300f, Loadouts.Proto);
            int fIdx = SimTest.AbilityIndex<RyougiShikiF>(shiki);
            var f = RyougiShikiF.Of(shiki);

            Assert.GreaterOrEqual(f.Range, 1400f, "F must have long cast range");

            float targetHp0 = targetEnemy.Health;
            float rightHp0 = rightFlankEnemy.Health;
            float apexHp0 = apexEnemy.Health;

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(fIdx, targetPos)));

            float minY = 0f;
            float maxY = 0f;
            float maxX = 0f;
            bool sawReturnVariant = false;
            bool sawArriveCue = false;
            Vector2 lastProjPos = default;
            var movedSpot = new Vector2(-400f, 300f);

            for (int i = 0; i < TestTime.Ticks(2.2f); i++)
            {
                if (i == TestTime.Ticks(0.30f))
                    shiki.Position = movedSpot;
                sim.Step();
                var p = sim.ProjectileOf(shiki, f);
                if (p != null)
                {
                    lastProjPos = p.Position;
                    if (p.Position.Y < minY) minY = p.Position.Y;
                    if (p.Position.Y > maxY) maxY = p.Position.Y;
                    if (p.Position.X > maxX) maxX = p.Position.X;
                    if (p.Variant == RyougiShikiF.VariantReturning) sawReturnVariant = true;
                }
                for (int e = 0; e < sim.Events.Count; e++)
                {
                    var ev = sim.Events[e];
                    if (ev.Kind == SimEventKind.AbilityCue && ev.UnitId == shiki.Id && ev.SecondaryId == RyougiShikiCues.FArrive)
                        sawArriveCue = true;
                }
            }

            Assert.Less(minY, -220f, "Long-range boomerang must curve wide around the right flank");
            Assert.Greater(maxX, targetPos.X + 150f, "Boomerang must wrap past the clicked target before hooking back");
            Assert.Greater(maxY, 80f, "Boomerang hook-in must curve around the far left side into the target");
            Assert.IsTrue(sawReturnVariant, "Boomerang must transition to VariantReturning after wrapping the apex");
            Assert.IsTrue(sawArriveCue, "Boomerang must arrive at the clicked position and emit FArrive");
            Assert.Less(Vector2.Distance(lastProjPos, targetPos), 45f,
                "Boomerang must finish at the clicked target position rather than returning to Ryougi");
            Assert.Greater(Vector2.Distance(lastProjPos, movedSpot), 1000f,
                "Boomerang must NOT return into Ryougi's position");
            Assert.IsNull(sim.ProjectileOf(shiki, f), "Boomerang projectile must terminate cleanly on arrival");

            Assert.Less(rightFlankEnemy.Health, rightHp0, "Outbound boomerang curve must damage enemies on the wide right flank");
            Assert.Less(targetEnemy.Health, targetHp0, "Hook-in boomerang must strike the clicked target position");
            float rightDmg = rightHp0 - rightFlankEnemy.Health;
            float targetDmg = targetHp0 - targetEnemy.Health;
            float apexDmg = apexHp0 - apexEnemy.Health;
            Assert.Greater(targetDmg, rightDmg, "Hook-in strike into target must deal higher damage than outbound sweep");
            Assert.Greater(apexDmg, rightDmg + targetDmg * 0.5f, "Enemy at turnaround apex must be hit on both segments");

            // Part B: parrying the boomerang detaches curve tracking and terminates within finite range.
            var sim2 = new Simulation();
            var shiki2 = SpawnRyougi(sim2, 0, Vector2.Zero);
            var parrier = sim2.Spawn(1, new Vector2(650f, -260f), 10000f, 300f, Loadouts.Proto);
            int fIdx2 = SimTest.AbilityIndex<RyougiShikiF>(shiki2);
            var f2 = RyougiShikiF.Of(shiki2);
            Assert.IsTrue(sim2.Apply(shiki2, Order.Cast(fIdx2, targetPos)));

            Projectile proj = null;
            for (int i = 0; i < TestTime.Ticks(0.5f); i++)
            {
                sim2.Step();
                proj = sim2.ProjectileOf(shiki2, f2);
                if (proj != null) break;
            }
            Assert.IsNotNull(proj);
            Assert.IsTrue(sim2.ParryProjectile(proj, parrier.Team, -proj.Direction, parrier));
            Assert.Less(proj.Distance - proj.Traveled, 2500f, "Parried boomerang must clamp its remaining linear travel distance");
            SimTest.StepSeconds(sim2, 1.5f);
            Assert.IsNull(sim2.ProjectileOf(shiki2, f2), "Parried boomerang must finish cleanly");
        }

        [Test]
        public void Snapshot_RoundTripsAllKnifeAndRState_AndRoundResetClearsCleanly()
        {
            var sim = new Simulation();
            var shiki = SpawnRyougi(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(240f, 0f), 10000f, 300f, Loadouts.Proto);
            sim.StartMatch(Vector2.Zero, new Vector2(240f, 0f), Vector2.Zero, buyTime: 0f);

            var d = RyougiShikiD.Of(shiki);
            var eAb = RyougiShikiE.Of(shiki);
            var f = RyougiShikiF.Of(shiki);
            var t = RyougiShikiT.Of(shiki);
            var r = RyougiShikiR.Of(shiki);
            int dIdx = SimTest.AbilityIndex<RyougiShikiD>(shiki);
            int eIdx = SimTest.AbilityIndex<RyougiShikiE>(shiki);
            int fIdx = SimTest.AbilityIndex<RyougiShikiF>(shiki);
            int tIdx = SimTest.AbilityIndex<RyougiShikiT>(shiki);
            int rIdx = SimTest.AbilityIndex<RyougiShikiR>(shiki);

            d.SpawnKnife(sim, shiki, new Vector2(360f, 120f), 1.2f, armDelay: 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(tIdx, shiki.Position)));
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(fIdx, new Vector2(650f, 0f))));
            SimTest.StepSeconds(sim, 0.25f);
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(dIdx, enemy.Id, enemy.Position)));
            SimTest.StepSeconds(sim, 0.20f);

            SimTest.RoundTrip(sim);
            var mirror = new Simulation(isAuthority: false);
            SimTest.Restore(mirror, SimTest.Snapshot(sim));
            var mShiki = mirror.GetUnit(shiki.Id);
            Assert.AreEqual(d.Knives.Count, RyougiShikiD.Of(mShiki).Knives.Count);
            Assert.AreEqual(d.Phase, RyougiShikiD.Of(mShiki).Phase);
            Assert.AreEqual(d.CasterHeight, RyougiShikiD.Of(mShiki).CasterHeight, 1e-3f);
            Assert.AreEqual(t.FallingKnives.Count, RyougiShikiT.Of(mShiki).FallingKnives.Count);
            Assert.IsNotNull(mirror.ProjectileOf(mShiki, RyougiShikiF.Of(mShiki)), "Boomerang projectile must round-trip in snapshots");

            // Verify E mid-backhop snapshot round-trip too.
            SimTest.StepSeconds(sim, 0.6f);
            shiki.Position = Vector2.Zero;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(eIdx, new Vector2(400f, 0f))));
            SimTest.StepSeconds(sim, 0.06f);
            Assert.AreEqual(RyougiShikiEPhase.Backhop, eAb.Phase);
            var mirrorE = new Simulation(isAuthority: false);
            SimTest.Restore(mirrorE, SimTest.Snapshot(sim));
            var mShikiE = mirrorE.GetUnit(shiki.Id);
            Assert.AreEqual(eAb.Phase, RyougiShikiE.Of(mShikiE).Phase);
            Assert.AreEqual(eAb.CasterHeight, RyougiShikiE.Of(mShikiE).CasterHeight, 1e-3f);
            Assert.AreEqual(eAb.IsHopping, RyougiShikiE.Of(mShikiE).IsHopping);
            Assert.AreEqual(eAb.KnifeThrown, RyougiShikiE.Of(mShikiE).KnifeThrown);

            // Also verify R snapshot + round reset clears D, E, F, T, and R cleanly.
            SimTest.StepSeconds(sim, 0.5f);
            shiki.Position = Vector2.Zero;
            enemy.Position = new Vector2(160f, 0f);
            Assert.IsTrue(sim.Apply(shiki, Order.CastOn(rIdx, enemy.Id, enemy.Position)));
            SimTest.StepSeconds(sim, 0.25f);
            SimTest.RoundTrip(sim);

            sim.EndRound(0, RoundEndReason.Forced);
            sim.Step();
            Assert.AreEqual(0, d.Knives.Count);
            Assert.AreEqual(RyougiShikiDPhase.None, d.Phase);
            Assert.AreEqual(RyougiShikiEPhase.None, eAb.Phase);
            Assert.AreEqual(0, t.FallingKnives.Count);
            Assert.AreEqual(RyougiShikiRPhase.None, r.Phase);
            Assert.IsNull(sim.ProjectileOf(shiki, f));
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

        [Test]
        public void G_BoundaryRealm_PullsIntoVoidArena_RoundTripsSnapshot_AndReturnsCleanly()
        {
            var sim = new Simulation();
            var startPos = new Vector2(120f, 80f);
            var enemyStart = new Vector2(460f, 120f);
            var shiki = SpawnRyougi(sim, 0, startPos);
            var enemy = sim.Spawn(1, enemyStart, 8000f, 350f, Loadouts.Proto);
            int gIdx = SimTest.AbilityIndex<RyougiShikiG>(shiki);
            var g = RyougiShikiG.Of(shiki);
            Assert.IsNotNull(g);

            Assert.IsTrue(sim.Apply(shiki, Order.Cast(gIdx, Vector2.Zero)));
            SimTest.StepSeconds(sim, g.CastTime + g.EntryDuration + 0.10f);

            Assert.AreEqual(RyougiShikiGStage.Preparing, g.Stage);
            Assert.IsTrue(g.IsInsideSpace);
            Assert.AreEqual(1, g.ParticipantCount);
            Assert.IsTrue(g.ContainsParticipant(enemy.Id));
            Assert.Less(Vector2.Distance(shiki.Position, MapNavGrid.VoidArenaCenter), MapNavGrid.VoidArenaWalkRadius);
            Assert.Less(Vector2.Distance(enemy.Position, MapNavGrid.VoidArenaCenter), MapNavGrid.VoidArenaWalkRadius);
            SimTest.RoundTrip(sim);

            SimTest.StepSeconds(sim, g.PrepareDuration + 0.15f);
            Assert.AreEqual(RyougiShikiGStage.Striking, g.Stage);
            SimTest.RoundTrip(sim);

            SimTest.StepSeconds(sim, g.StrikeDuration + g.ReturnDuration + 0.20f);
            Assert.AreEqual(RyougiShikiGStage.None, g.Stage);
            Assert.AreEqual(0, g.ParticipantCount);
            Assert.Less(Vector2.Distance(shiki.Position, startPos), 5f);
            Assert.Less(Vector2.Distance(enemy.Position, enemyStart), 5f);
        }
    }
}
