using System;
using System.IO;
using System.Numerics;
using Fbt.Core;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class PepsimanEventTests
    {
        static MapNavGrid cachedNav;

        [OneTimeSetUp]
        public void OneTimeSetup()
        {
            string navPath = Path.Combine(TestContext.CurrentContext.TestDirectory, "..", "..", "Assets", "Data", "Resources", "Maps", "fuyuki.nav.bytes");
            if (!File.Exists(navPath))
                navPath = Path.Combine(Directory.GetCurrentDirectory(), "Assets", "Data", "Resources", "Maps", "fuyuki.nav.bytes");
            if (File.Exists(navPath))
            {
                cachedNav = new MapNavGrid();
                Assert.IsTrue(cachedNav.TryLoadBytes(File.ReadAllBytes(navPath), out string err), err);
            }
        }

        static Simulation CreateMatchSim(int heroesPerTeam, MapNavGrid nav = null)
        {
            var sim = new Simulation(isAuthority: true, nav: nav);
            sim.Rounds.Enabled = true;
            sim.Rounds.Team0Spawn = PepsimanRaceState.DefaultTeam0Start;
            sim.Rounds.Team1Spawn = PepsimanRaceState.DefaultTeam1Start;
            for (int i = 0; i < heroesPerTeam; i++)
            {
                var h0 = sim.Spawn(0, sim.Rounds.Team0Spawn + new Vector2(i * 90f, 0f), 2000f, 400f, Loadouts.Proto);
                h0.Kind = UnitKind.Hero;
                var h1 = sim.Spawn(1, sim.Rounds.Team1Spawn + new Vector2(-i * 90f, 0f), 2000f, 400f, Loadouts.Proto);
                h1.Kind = UnitKind.Hero;
            }
            return sim;
        }

        static void StepSeconds(Simulation sim, float seconds)
        {
            int ticks = TestTime.Ticks(seconds);
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        static void AckAllBriefings(Simulation sim)
        {
            if (!sim.IsEventBriefingPaused) return;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.Kind == UnitKind.Hero && sim.Rounds.EventBriefing.IsRequired(u.Id))
                    sim.AcknowledgeEventBriefing(u);
            }
        }

        [Test]
        public void FuyukiNav_RoutesAndVendingMachines_AreWalkableBalancedAndOffPath()
        {
            Assert.IsNotNull(cachedNav, "fuyuki.nav.bytes must load in test.");
            var race = new PepsimanRaceState();
            race.EnsureRoutes(cachedNav);

            Assert.Greater(race.Route0.Count, 4);
            Assert.Greater(race.Route1.Count, 4);
            float ratioDiff = MathF.Abs(race.Route0Length - race.Route1Length) / MathF.Max(race.Route0Length, race.Route1Length);
            Assert.Less(ratioDiff, 0.05f, $"Routes must be equal length within 5%: L0={race.Route0Length:0}, L1={race.Route1Length:0}");

            int pepsiCount = 0, colaCount = 0;
            for (int i = 0; i < PepsimanRaceState.DefaultVendingSpecs.Length; i++)
            {
                var spec = PepsimanRaceState.DefaultVendingSpecs[i];
                if (spec.IsPepsi) pepsiCount++; else colaCount++;
                Assert.IsTrue(cachedNav.IsWalkablePoint(spec.Position.X, spec.Position.Y), $"Vending {i} at {spec.Position} not walkable.");
                Assert.AreEqual(MapNavGrid.ZoneArena, cachedNav.ZoneId(spec.Position.X, spec.Position.Y), $"Vending {i} outside Arena.");

                float minDist0 = MinDistToPolyline(spec.Position, race.Route0);
                float minDist1 = MinDistToPolyline(spec.Position, race.Route1);
                float nearest = MathF.Min(minDist0, minDist1);
                Assert.GreaterOrEqual(nearest, 200f, $"Vending {i} sits directly on a Pepsiman route ({nearest:0} u).");
                Assert.LessOrEqual(nearest, 1300f, $"Vending {i} is too far from Pepsiman routes ({nearest:0} u).");

                var props = cachedNav.Props;
                for (int p = 0; p < props.Length; p++)
                {
                    float propClear = Vector2.Distance(spec.Position, props[p].Position) - props[p].SpatialExtent;
                    float minClear = props[p].Kind == MapPropKind.Tree ? 380f : 180f;
                    Assert.GreaterOrEqual(propClear, minClear, $"Vending {i} overlaps prop {props[p].Kind} ({propClear:0} u).");
                }
            }
            Assert.AreEqual(4, pepsiCount);
            Assert.AreEqual(4, colaCount);
        }

        static float MinDistToPolyline(Vector2 pt, System.Collections.Generic.IReadOnlyList<Vector2> poly)
        {
            float best = float.MaxValue;
            if (poly.Count == 1) return Vector2.Distance(pt, poly[0]);
            for (int i = 0; i + 1 < poly.Count; i++)
            {
                Vector2 a = poly[i], b = poly[i + 1];
                Vector2 ab = b - a;
                float lenSq = ab.LengthSquared();
                float t = lenSq > 1e-6f ? Math.Clamp(Vector2.Dot(pt - a, ab) / lenSq, 0f, 1f) : 0f;
                float d = Vector2.Distance(pt, a + ab * t);
                if (d < best) best = d;
            }
            return best;
        }

        [Test]
        public void Round12AutoTrigger_IsDisabled_WhileManualEventStartStillWorks()
        {
            var sim1v1 = CreateMatchSim(1);
            sim1v1.Rounds.RoundNumber = 11;
            sim1v1.StartRound();
            Assert.AreEqual(12, sim1v1.Rounds.RoundNumber);
            Assert.IsFalse(sim1v1.Rounds.PepsimanRace.IsActive, "1v1 must NOT trigger Round 12 Pepsiman Race.");

            var sim2v2 = CreateMatchSim(2);
            sim2v2.Rounds.RoundNumber = 11;
            sim2v2.StartRound();
            Assert.AreEqual(12, sim2v2.Rounds.RoundNumber);
            Assert.IsFalse(sim2v2.Rounds.PepsimanRace.IsActive, "Round 12 auto-trigger is disabled; 2v2 Round 12 must run as a normal round.");
            Assert.IsFalse(sim2v2.Rounds.EventBriefing.IsActive);

            // Manual launch (F10 / tests) still enters Round 12 Pepsiman Race cleanly.
            sim2v2.StartPepsimanEventRound(showBriefing: true);
            Assert.AreEqual(12, sim2v2.Rounds.RoundNumber);
            Assert.IsTrue(sim2v2.Rounds.PepsimanRace.IsActive, "Manual StartPepsimanEventRound must still activate Pepsiman Race.");
            Assert.AreEqual(RoundEventId.Round12Pepsiman, sim2v2.Rounds.EventBriefing.EventId);
            Assert.IsFalse(sim2v2.Rounds.HasCaptureZone, "Capture zones must be disabled during Pepsiman Race.");
            Assert.AreEqual(PepsimanRaceState.StartDelay, sim2v2.Rounds.PepsimanRace.StartDelayRemaining, 0.01f);

            // All hero combos must be blocked for the entire duration of the Pepsiman Race.
            for (int i = 0; i < sim2v2.Units.Count; i++)
            {
                var u = sim2v2.Units[i];
                if (u.Kind != UnitKind.Hero) continue;
                for (int a = 0; a < u.Abilities.Count; a++)
                    if (u.Abilities[a].IsCombo)
                        Assert.IsTrue(sim2v2.IsAbilityBlockedInDuel(u, u.Abilities[a]), "Hero combos must be blocked during Pepsiman Race.");
            }
        }

        [Test]
        public void ZeroCansAndEqualNetCans_FinishSimultaneouslyAsExactDraw()
        {
            var sim = CreateMatchSim(2);
            sim.StartPepsimanEventRound(showBriefing: false);
            var race = sim.Rounds.PepsimanRace;

            // Verify 10 s start delay keeps Pepsimen stationary.
            StepSeconds(sim, 9.5f);
            Assert.IsFalse(race.HasStartedRunning);
            Assert.AreEqual(0f, race.Progress0, 1e-4f);
            Assert.AreEqual(0f, race.Progress1, 1e-4f);

            StepSeconds(sim, 0.7f);
            Assert.IsTrue(race.HasStartedRunning);

            // At 60 s the 90 s race must still be active (~66.7% progress), then finish by 91 s as exact draw!
            StepSeconds(sim, 60f);
            Assert.IsTrue(sim.Rounds.PepsimanRace.IsActive, "90 s base race must still be running at 60 s.");
            StepSeconds(sim, 31f);
            Assert.IsFalse(sim.Rounds.PepsimanRace.IsActive);
            Assert.AreEqual(13, sim.Rounds.RoundNumber);
            Assert.AreEqual(RoundEndReason.PepsimanDraw, sim.Rounds.LastEndReason);
            Assert.AreEqual(-1, sim.Rounds.LastRoundWinner);
            Assert.AreEqual(0, sim.Rounds.Team0Score);
            Assert.AreEqual(0, sim.Rounds.Team1Score);
            for (int i = 0; i < sim.Units.Count; i++)
                if (sim.Units[i].Kind == UnitKind.Hero)
                    Assert.IsFalse(HasItem(sim.Units[i], ItemId.BigPepsiCan), "Draw must NOT award Big Pepsi Can.");

            // Now test equal net cans: Team 0 gets +1 Pepsi AND +1 Cola (net 0) vs Team 1 net 0 -> still exact draw!
            sim.StartPepsimanEventRound(showBriefing: false);
            sim.SkipPepsimanStartDelay();
            StepSeconds(sim, 1f);
            var h0 = sim.Units[0];
            var h1 = sim.Units[1];
            Assert.IsTrue(sim.TryAddItem(h0, ItemId.PepsiCan));
            Assert.IsTrue(sim.TryAddItem(h1, ItemId.ColaCan));
            int slotP = FindSlot(h0, ItemId.PepsiCan);
            int slotC = FindSlot(h1, ItemId.ColaCan);
            var runner0 = sim.GetUnit(sim.Rounds.PepsimanRace.Runner0Id);
            h0.Position = runner0.Position + new Vector2(100f, 0f);
            h1.Position = runner0.Position + new Vector2(-100f, 0f);
            Assert.IsTrue(sim.UseItem(h0, slotP, runner0.Position, runner0.Id));
            StepSeconds(sim, 5f); // let Pepsi expire before Cola hits (tests non-overlapping symmetry!)
            h1.Position = runner0.Position + new Vector2(-100f, 0f);
            Assert.IsTrue(sim.UseItem(h1, slotC, runner0.Position, runner0.Id));
            StepSeconds(sim, 91f);
            Assert.AreEqual(RoundEndReason.PepsimanDraw, sim.Rounds.LastEndReason, "+1 Pepsi and +1 Cola on same runner must cancel out to exact draw.");
        }

        [Test]
        public void VendingMachines_DispenseWith15sCooldown_DropWhenFull_AndAwardBigPepsiCanToMvp()
        {
            var sim = CreateMatchSim(2);
            sim.StartPepsimanEventRound(showBriefing: false);
            var race = sim.Rounds.PepsimanRace;

            var h0a = sim.Units[0];
            var h0b = sim.Units[2];
            var pepsiVm = sim.GetUnit(race.VendingMachines[0].UnitId);
            Assert.IsTrue(race.VendingMachines[0].IsPepsi);

            // Hit Pepsi machine -> dispenses PepsiCan straight to attacker's inventory, starts 15 s CD, takes 0 HP loss.
            float vmHpBefore = pepsiVm.Health;
            sim.ApplyDamage(h0a, pepsiVm, 50f);
            Assert.AreEqual(vmHpBefore, pepsiVm.Health, 0.01f);
            Assert.IsTrue(HasItem(h0a, ItemId.PepsiCan));
            Assert.AreEqual(PepsimanRaceState.VendingCooldown, race.VendingMachines[0].CooldownRemaining, 0.05f);

            // Second hit during 15 s CD gives nothing.
            sim.ApplyDamage(h0b, pepsiVm, 50f);
            Assert.IsFalse(HasItem(h0b, ItemId.PepsiCan));

            // Wait 15 s, fill h0b's 6 main slots, hit machine -> drops on ground!
            StepSeconds(sim, 15.2f);
            for (int s = 0; s < ItemCatalog.MainSlotCount; s++)
                sim.TryAddItem(h0b, ItemId.GuardCharm);
            sim.ApplyDamage(h0b, pepsiVm, 50f);
            Assert.AreEqual(1, race.GroundCans.Count, "Full inventory must drop can on the ground.");

            // Walk h0a onto ground can -> automatically picks it up!
            h0a.Position = race.GroundCans[0].Position;
            StepSeconds(sim, 0.1f);
            Assert.AreEqual(0, race.GroundCans.Count);

            // Throw both Pepsi cans at Team 0 Pepsiman -> respects 500 throw range & 2 s throw cooldown, h0a becomes MVP (2 throws) and Team 0 wins!
            Assert.AreEqual(500f, PepsimanRaceState.CanThrowRange, 1e-3f);
            Assert.AreEqual(2f, PepsimanRaceState.CanThrowCooldown, 1e-3f);
            Assert.AreEqual(500f, ItemCatalog.CastRange(ItemId.PepsiCan), 1e-3f);
            Assert.AreEqual(2f, ItemCatalog.BaseCooldown(ItemId.PepsiCan), 1e-3f);

            var runner0 = sim.GetUnit(race.Runner0Id);
            int slot = FindSlot(h0a, ItemId.PepsiCan);

            // Beyond 500 range: hero chases until <= 500 before throwing (does not throw immediately from 650 u).
            h0a.Position = runner0.Position + new Vector2(-650f, 0f);
            h0a.Facing = new Vector2(1f, 0f);
            Assert.IsTrue(sim.UseItem(h0a, slot, runner0.Position, runner0.Id));
            Assert.IsFalse(HasPepsimanCanProjectile(sim, ItemId.PepsiCan), "Can must not launch beyond 500 throw range.");
            h0a.ClearPendingItem();
            h0a.MoveTarget = null;

            h0a.Position = runner0.Position + new Vector2(-480f, 0f);
            h0a.Facing = new Vector2(1f, 0f);
            Assert.IsTrue(sim.UseItem(h0a, slot, runner0.Position, runner0.Id));
            Assert.IsTrue(HasPepsimanCanProjectile(sim, ItemId.PepsiCan), "Pepsi can must fly as an unblockable projectile within 500 range.");

            // Second throw during 2 s cooldown (including shared cooldown on ColaCan) must be blocked.
            Assert.IsTrue(sim.TryAddItem(h0a, ItemId.ColaCan));
            int colaSlot = FindSlot(h0a, ItemId.ColaCan);
            var runner1 = sim.GetUnit(race.Runner1Id);
            StepSeconds(sim, 0.8f);
            h0a.Position = runner0.Position + new Vector2(-250f, 0f);
            h0a.Facing = new Vector2(1f, 0f);
            Assert.IsFalse(sim.UseItem(h0a, slot, runner0.Position, runner0.Id), "Second Pepsi throw must be blocked during 2 s cooldown.");
            h0a.Position = runner1.Position + new Vector2(-250f, 0f);
            h0a.Facing = new Vector2(1f, 0f);
            Assert.IsFalse(sim.UseItem(h0a, colaSlot, runner1.Position, runner1.Id), "Cola throw must share the 2 s can throw cooldown.");

            // After full 2 s cooldown expires, second Pepsi throw succeeds.
            StepSeconds(sim, 1.3f);
            h0a.Position = runner0.Position + new Vector2(-250f, 0f);
            h0a.Facing = new Vector2(1f, 0f);
            Assert.IsTrue(sim.UseItem(h0a, slot, runner0.Position, runner0.Id));
            StepSeconds(sim, 0.3f);
            Assert.AreEqual(2, race.GetCansThrown(h0a.Id));
            Assert.Greater(race.PepsiRemaining0, 5.2f, "Stacking cans must extend buff duration.");

            StepSeconds(sim, 90f);
            Assert.AreEqual(RoundEndReason.PepsimanWin, sim.Rounds.LastEndReason);
            Assert.AreEqual(0, sim.Rounds.LastRoundWinner);
            Assert.AreEqual(1, sim.Rounds.Team0Score);
            Assert.IsTrue(HasItem(h0a, ItemId.BigPepsiCan), "Top can-thrower on winning team must receive Big Pepsi Can.");
            Assert.IsFalse(HasItem(h0b, ItemId.BigPepsiCan));
            Assert.IsFalse(HasItem(h0a, ItemId.PepsiCan), "Race cans must be stripped after round ends.");
            Assert.IsTrue(ItemCatalog.IsShareable(ItemId.BigPepsiCan), "Big Pepsi Can must be transferable.");
        }

        [Test]
        public void TeamWipeOver10Seconds_AcceleratesBothPepsimen3x_WithoutEndingRoundEarly()
        {
            var sim = CreateMatchSim(2);
            sim.StartPepsimanEventRound(showBriefing: false);
            sim.SkipPepsimanStartDelay();
            StepSeconds(sim, 0.2f);
            var race = sim.Rounds.PepsimanRace;

            // Kill all Team 1 heroes.
            for (int i = 0; i < sim.Units.Count; i++)
                if (sim.Units[i].Kind == UnitKind.Hero && sim.Units[i].Team == 1)
                    sim.ApplyDamage(sim.Units[0], sim.Units[i], 99999f);

            // After 8 s (past normal 7 s defeat timer): round MUST still be active, not yet x3.
            StepSeconds(sim, 8f);
            Assert.IsTrue(sim.Rounds.Active);
            Assert.IsTrue(race.IsActive);
            Assert.IsFalse(race.WipeFastForwardActive);

            // After > 10 s dead: BOTH Pepsimen accelerate x3!
            StepSeconds(sim, 2.5f);
            Assert.IsTrue(race.WipeFastForwardActive);
            Assert.AreEqual(PepsimanRaceState.BaseSpeed * 3f, race.EffectiveSpeedOf(0), 0.1f);
            Assert.AreEqual(PepsimanRaceState.BaseSpeed * 3f, race.EffectiveSpeedOf(1), 0.1f);
        }

        [Test]
        public void BigPepsiCanVehicle_PhysicsRunOverStunImmunityAndExplosion()
        {
            var sim = CreateMatchSim(2);
            var driver = sim.Units[0];
            var ally = sim.Units[2];
            var enemy = sim.Units[1];
            driver.Position = Vector2.Zero;
            ally.Position = new Vector2(200f, 0f);
            enemy.Position = new Vector2(1200f, 0f);
            driver.Facing = Vector2.UnitX;

            Assert.IsTrue(sim.GiveBigPepsiCanForTesting(driver));
            int slot = FindSlot(driver, ItemId.BigPepsiCan);
            Assert.IsTrue(sim.UseItem(driver, slot));

            var dm = BigPepsiCanDriverModifier.Of(driver);
            Assert.IsNotNull(dm);
            Assert.IsTrue(driver.IsHiddenFromMap && driver.IsProtected && !driver.IsTargetable);
            var vehicle = sim.GetUnit(dm.VehicleUnitId);
            Assert.IsNotNull(vehicle);
            Assert.AreSame(vehicle, sim.GetDrivenVehicle(driver));
            Assert.AreEqual(3, vehicle.Abilities.Count, "Big Pepsi Can must expose Q/W/E vehicle skills.");
            var vm = BigPepsiCanVehicleModifier.Of(vehicle);
            Assert.IsNotNull(vm);
            Assert.AreEqual(1200f, vehicle.MaxHealth, 0.01f);
            Assert.IsFalse(vm.IsSmall, "Big Pepsi Can must start in standard enlarged form.");
            Assert.AreEqual(0f, vehicle.MagicResistance, 0.001f);
            Assert.IsTrue(vehicle.HasFreePathing);

            // Stun immunity check.
            sim.ApplyModifier<StunModifier>(enemy, vehicle, 2f);
            Assert.IsFalse(vehicle.IsStunned, "Big Pepsi Can must be stun-immune.");

            // Steer straight ahead for 4.6 s -> accelerates 220 -> 750 and runs over enemy once (3 s CD)!
            sim.Apply(driver, Order.Move(new Vector2(3000f, 0f)));
            StepSeconds(sim, 4.6f);
            Assert.AreEqual(BigPepsiCanVehicleModifier.MaxSpeed, vm.CurrentSpeed, 5f);
            Assert.Less(enemy.Health, enemy.MaxHealth, "Enemy in path must take speed/2 pure run-over damage.");

            // Turn 90 degrees north -> takes ~0.5 s and slows down heavily while drifting!
            Vector2 turnGoal = vehicle.Position + new Vector2(0f, 1500f);
            sim.Apply(driver, Order.Move(turnGoal));
            StepSeconds(sim, 0.25f);
            Assert.Less(vm.CurrentSpeed, BigPepsiCanVehicleModifier.MaxSpeed - 120f, "Sharp turn must drift-slow the Big Pepsi Can heavily.");
            Assert.Less(vehicle.Facing.Y, 0.85f, "90 deg turn must take ~0.5 s (not instant).");
            StepSeconds(sim, 0.30f);
            Assert.Greater(vehicle.Facing.Y, 0.95f, "90 deg turn should finish by ~0.5 s.");
            Assert.Less(vm.CurrentSpeed, BigPepsiCanVehicleModifier.MaxSpeed - 250f, "Full 90 deg turn should shed substantial speed.");

            // Position ally & enemy within 500 u and press Q -> explodes for 1000 pure to ALL (enemy, ally, AND driver)!
            ally.Position = vehicle.Position + new Vector2(200f, 0f);
            enemy.Position = vehicle.Position + new Vector2(-200f, 0f);
            enemy.Health = 1800f;
            ally.Health = 1800f;
            driver.Health = 1800f;

            sim.Apply(driver, Order.Cast(0, vehicle.Position));
            Assert.IsFalse(vehicle.IsAlive);
            Assert.IsNull(BigPepsiCanDriverModifier.Of(driver));
            Assert.AreEqual(800f, driver.Health, 1f, "Explosion must deal 1000 pure damage to driver.");
            Assert.AreEqual(800f, ally.Health, 1f, "Explosion must deal 1000 pure damage to allies (like DoomShroom).");
            Assert.AreEqual(800f, enemy.Health, 1f, "Explosion must deal 1000 pure damage to enemies.");
        }

        [Test]
        public void BigPepsiCan_ShrinkAndGrowSkills_HaveShared2sCooldownAndHalveDamage()
        {
            var sim = CreateMatchSim(2);
            var driver = sim.Units[0];
            var enemy = sim.Units[1];
            driver.Position = Vector2.Zero;
            enemy.Position = new Vector2(200f, 0f);
            driver.Facing = Vector2.UnitX;

            Assert.IsTrue(sim.GiveBigPepsiCanForTesting(driver));
            Assert.IsTrue(sim.UseItem(driver, FindSlot(driver, ItemId.BigPepsiCan)));
            var vehicle = sim.GetDrivenVehicle(driver);
            var vm = BigPepsiCanVehicleModifier.Of(vehicle);
            Assert.IsNotNull(vm);
            Assert.IsFalse(vm.IsSmall);

            // Pressing E while already enlarged must NOT trigger cooldown.
            sim.Apply(driver, Order.Cast(2, vehicle.Position));
            Assert.IsFalse(vm.IsSmall);
            Assert.AreEqual(0f, vm.SizeToggleCooldownRemaining, 1e-4f);

            // Press W -> shrinks to 0.5x with 2 s shared CD on both W and E.
            sim.Apply(driver, Order.Cast(1, vehicle.Position));
            Assert.IsTrue(vm.IsSmall);
            Assert.AreEqual(BigPepsiCanVehicleModifier.SmallHullRadius, vehicle.HullRadius, 0.1f);
            Assert.AreEqual(BigPepsiCanVehicleModifier.SizeToggleCooldown, vm.SizeToggleCooldownRemaining, 0.01f);
            Assert.AreEqual(BigPepsiCanVehicleModifier.SizeToggleCooldown, vehicle.Abilities[1].CooldownRemaining, 0.01f);
            Assert.AreEqual(BigPepsiCanVehicleModifier.SizeToggleCooldown, vehicle.Abilities[2].CooldownRemaining, 0.01f);

            // Press E during shared 2 s CD -> ignored!
            StepSeconds(sim, 1.0f);
            sim.Apply(driver, Order.Cast(2, vehicle.Position));
            Assert.IsTrue(vm.IsSmall, "E must respect the 2 s shared cooldown with W.");

            // After shared 2 s CD expires, E restores giant form and triggers 2 s CD again.
            StepSeconds(sim, 1.1f);
            sim.Apply(driver, Order.Cast(2, vehicle.Position));
            Assert.IsFalse(vm.IsSmall);
            Assert.AreEqual(BigPepsiCanVehicleModifier.VehicleHullRadius, vehicle.HullRadius, 0.1f);
            Assert.AreEqual(BigPepsiCanVehicleModifier.SizeToggleCooldown, vm.SizeToggleCooldownRemaining, 0.01f);

            // Wait 2.1 s, shrink with W again, verify faster acceleration and halved 500 pure explosion damage!
            StepSeconds(sim, 2.1f);
            sim.Apply(driver, Order.Cast(1, vehicle.Position));
            Assert.IsTrue(vm.IsSmall);
            sim.Apply(driver, Order.Move(new Vector2(3000f, 0f)));
            StepSeconds(sim, 2.7f);
            Assert.AreEqual(BigPepsiCanVehicleModifier.MaxSpeed, vm.CurrentSpeed, 5f, "Shrunk can must accelerate faster to top speed.");

            enemy.Position = vehicle.Position + new Vector2(180f, 0f);
            enemy.Health = 1800f;
            driver.Health = 1800f;
            sim.Apply(driver, Order.Cast(0, vehicle.Position));
            Assert.IsFalse(vehicle.IsAlive);
            Assert.AreEqual(1300f, driver.Health, 1f, "Shrunk explosion must deal half (500 pure) damage to driver.");
            Assert.AreEqual(1300f, enemy.Health, 1f, "Shrunk explosion must deal half (500 pure) damage to enemy.");
        }

        [Test]
        public void EventHeroes_ReceivePlus200MoveSpeed_AndLoseItAfterEvent()
        {
            var sim = CreateMatchSim(2);
            sim.StartPepsimanEventRound(showBriefing: false);
            sim.SkipPepsimanStartDelay();

            // Wait out the 15 s RoundStartHasteModifier so only the Pepsiman event +200 remains.
            StepSeconds(sim, RoundState.RoundStartMoveSpeedDuration + 0.5f);

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.Kind != UnitKind.Hero) continue;
                Assert.IsNotNull(PepsimanEventHeroModifier.Of(u), "Every hero must have PepsimanEventHeroModifier during event.");
                Assert.AreEqual(u.MoveSpeed + PepsimanRaceState.HeroMoveSpeedBonus, u.CurrentMoveSpeed, 0.1f,
                    "Every hero must receive +200 move speed (not clamped by default 550 cap).");
            }

            // Finish the event (draw after remaining ~75 s) -> buff removed, base 400 speed restored.
            StepSeconds(sim, 76f);
            Assert.IsFalse(sim.Rounds.PepsimanRace.IsActive);
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.Kind != UnitKind.Hero) continue;
                Assert.IsNull(PepsimanEventHeroModifier.Of(u), "PepsimanEventHeroModifier must be removed when event ends.");
            }
        }

        [Test]
        public void HeroDamage200Within3Seconds_DropsRandomCanFromInventory_AndSkipsWhenEmpty()
        {
            var sim = CreateMatchSim(2);
            sim.StartPepsimanEventRound(showBriefing: false);
            sim.SkipPepsimanStartDelay();
            StepSeconds(sim, 0.2f);
            var race = sim.Rounds.PepsimanRace;

            var victim = sim.Units[0];
            var attacker = sim.Units[1];
            victim.Position = new Vector2(1000f, 1000f);
            attacker.Position = new Vector2(2000f, 1000f);

            // 1. Without cans in inventory, 250 damage drops nothing.
            sim.ApplyDamage(attacker, victim, 250f);
            Assert.AreEqual(0, race.GroundCans.Count, "Hero without cans must drop nothing.");

            // 2. Give 2 Pepsi + 1 Cola (in inventory). 120 dmg -> wait > 3 s -> 100 dmg: window expired, no drop!
            Assert.IsTrue(sim.TryAddItem(victim, ItemId.PepsiCan));
            Assert.IsTrue(sim.TryAddItem(victim, ItemId.PepsiCan));
            Assert.IsTrue(sim.TryAddItem(victim, ItemId.ColaCan));
            Assert.AreEqual(3, CountEventCans(victim));

            sim.ApplyDamage(attacker, victim, 120f);
            Assert.AreEqual(0, race.GroundCans.Count);
            StepSeconds(sim, 3.2f);
            sim.ApplyDamage(attacker, victim, 100f);
            Assert.AreEqual(0, race.GroundCans.Count, "Damage older than 3 s must expire from the sliding window.");

            // 3. Another 110 dmg 1 s later -> 210 within 3 s -> drops 1 random can on the ground!
            StepSeconds(sim, 1.0f);
            sim.ApplyDamage(attacker, victim, 110f);
            Assert.AreEqual(1, race.GroundCans.Count, "200+ damage within 3 s must drop a random can.");
            Assert.AreEqual(2, CountEventCans(victim), "Dropped can must be removed from hero inventory.");
            var dropped = race.GroundCans[0];
            Assert.IsTrue(ItemCatalog.IsPepsimanEventCan(dropped.ItemId));
            Assert.AreEqual(victim.Id, dropped.DropperUnitId);
            Assert.Greater(dropped.DropperLockoutRemaining, 1f);

            // 4. Victim standing on top of own dropped can cannot immediately vacuum it back during lockout,
            //    while enemy hero can pick it up immediately.
            victim.Position = dropped.Position;
            StepSeconds(sim, 0.2f);
            Assert.AreEqual(1, race.GroundCans.Count, "Dropper must not immediately re-pickup own dropped can.");

            attacker.Position = dropped.Position;
            StepSeconds(sim, 0.1f);
            Assert.AreEqual(0, race.GroundCans.Count, "Enemy hero must be able to pick up dropped can immediately.");
            Assert.AreEqual(1, CountEventCans(attacker));

            // 5. Drop another can and verify dropper CAN pick it up after the lockout expires.
            attacker.Position = new Vector2(3000f, 3000f);
            sim.ApplyDamage(attacker, victim, 220f);
            Assert.AreEqual(1, race.GroundCans.Count);
            Assert.AreEqual(1, CountEventCans(victim));
            victim.Position = race.GroundCans[0].Position;
            StepSeconds(sim, PepsimanRaceState.DroppedCanOwnerPickupLockout + 0.2f);
            Assert.AreEqual(0, race.GroundCans.Count, "Dropper should be able to pick up the can once lockout expires.");
            Assert.AreEqual(2, CountEventCans(victim));
        }

        [Test]
        public void SnapshotRoundTrip_PreservesPepsimanRaceAndMountedBigPepsiCan()
        {
            var server = CreateMatchSim(2);
            server.StartPepsimanEventRound(showBriefing: false);
            server.SkipPepsimanStartDelay();
            StepSeconds(server, 2f);

            var h0 = server.Units[0];
            var h1 = server.Units[1];
            var h0b = server.Units[2];
            h0b.Position = new Vector2(1500f, 1500f);
            h1.Position = new Vector2(2500f, 1500f);
            server.TryAddItem(h0b, ItemId.PepsiCan);
            server.ApplyDamage(h1, h0b, 220f); // creates dropped ground can with dropper lockout
            server.ApplyDamage(h1, h0b, 125f); // populates PepsimanEventHeroModifier.RecentDamage

            server.GiveBigPepsiCanForTesting(h0);
            int slot = FindSlot(h0, ItemId.BigPepsiCan);
            server.UseItem(h0, slot);
            server.Apply(h0, Order.Cast(1, h0.Position));
            server.Apply(h0, Order.Move(new Vector2(2000f, 2000f)));
            StepSeconds(server, 0.2f);

            byte[] bytes;
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                server.WriteState(w);
                bytes = ms.ToArray();
            }

            var client = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream(bytes))
            using (var r = new BinaryReader(ms))
                client.ReadState(r);

            Assert.IsTrue(client.Rounds.PepsimanRace.IsActive);
            Assert.AreEqual(server.Rounds.PepsimanRace.Progress0, client.Rounds.PepsimanRace.Progress0, 1e-3f);
            Assert.AreEqual(server.Rounds.PepsimanRace.Runner0Id, client.Rounds.PepsimanRace.Runner0Id);
            Assert.AreEqual(server.Rounds.PepsimanRace.GroundCans.Count, client.Rounds.PepsimanRace.GroundCans.Count);
            Assert.AreEqual(1, client.Rounds.PepsimanRace.GroundCans.Count);
            Assert.AreEqual(h0b.Id, client.Rounds.PepsimanRace.GroundCans[0].DropperUnitId);
            Assert.AreEqual(server.Rounds.PepsimanRace.GroundCans[0].DropperLockoutRemaining,
                client.Rounds.PepsimanRace.GroundCans[0].DropperLockoutRemaining, 1e-3f);
            var cEventMod = PepsimanEventHeroModifier.Of(client.Units[2]);
            Assert.IsNotNull(cEventMod);
            Assert.AreEqual(125f, cEventMod.RecentDamage, 1e-2f);
            var cDriver = BigPepsiCanDriverModifier.Of(client.Units[0]);
            Assert.IsNotNull(cDriver);
            var cVehicle = BigPepsiCanVehicleModifier.Of(client.GetUnit(cDriver.VehicleUnitId));
            Assert.IsNotNull(cVehicle);
            var sVehicle = BigPepsiCanVehicleModifier.Of(server.GetUnit(BigPepsiCanDriverModifier.Of(h0).VehicleUnitId));
            Assert.AreEqual(sVehicle.CurrentSpeed, cVehicle.CurrentSpeed, 1e-3f);
            Assert.AreEqual(sVehicle.IsSmall, cVehicle.IsSmall);
            Assert.AreEqual(sVehicle.SizeToggleCooldownRemaining, cVehicle.SizeToggleCooldownRemaining, 1e-3f);
        }

        [Test]
        public void CaptureZones_AreDisabledDuringPepsimanRace_AndRestoredInRounds13Through15()
        {
            var sim = new Simulation(isAuthority: true, nav: cachedNav);
            Vector2 s0 = PepsimanRaceState.DefaultTeam0Start;
            Vector2 s1 = PepsimanRaceState.DefaultTeam1Start;
            for (int i = 0; i < 2; i++)
            {
                var h0 = sim.Spawn(0, s0 + new Vector2(i * 90f, 0f), 2000f, 400f, Loadouts.Proto);
                h0.Kind = UnitKind.Hero;
                var h1 = sim.Spawn(1, s1 + new Vector2(-i * 90f, 0f), 2000f, 400f, Loadouts.Proto);
                h1.Kind = UnitKind.Hero;
            }
            sim.StartMatch(s0, s1, buyTime: 0f, zoneActivationDelay: 10f);
            Assert.IsTrue(sim.Rounds.HasCaptureZone, "Normal Round 1 must have capture zone enabled.");

            // Trigger Round 12 Pepsiman Race explicitly (auto-trigger is disabled in normal matches).
            sim.StartPepsimanEventRound(showBriefing: true);
            AckAllBriefings(sim);
            Assert.AreEqual(12, sim.Rounds.RoundNumber);
            Assert.IsTrue(sim.Rounds.PepsimanRace.IsActive);
            Assert.IsFalse(sim.Rounds.HasCaptureZone, "Capture zone must be disabled during Round 12 Pepsiman Race.");

            // Snapshot round-trip mid-Pepsiman Race must also preserve saved capture-zone configuration.
            byte[] snap;
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                sim.WriteState(w);
                snap = ms.ToArray();
            }
            var restored = new Simulation(isAuthority: true, nav: cachedNav);
            restored.Rounds.ConfigureCaptureZone(s0, s1, fixedCenter: null, grid: null, nav: cachedNav, activationDelay: 10f);
            using (var ms = new MemoryStream(snap))
            using (var r = new BinaryReader(ms))
                restored.ReadState(r);

            restored.SkipPepsimanStartDelay();
            StepSeconds(restored, 91f);
            Assert.IsFalse(restored.Rounds.PepsimanRace.IsActive);
            Assert.AreEqual(13, restored.Rounds.RoundNumber);
            Assert.IsTrue(restored.Rounds.HasCaptureZone, "Round 13 after Pepsiman Race MUST restore HasCaptureZone.");
            Assert.AreEqual(10f, restored.Rounds.ZoneActivationDuration, 1e-3f);
            Assert.IsFalse(restored.Rounds.NoTimeLimit, "Normal round time limit must be restored in Round 13.");

            // Verify capture zone activates after 10 s and can win Round 13 -> Round 14 -> Round 15 all still have capture zones!
            StepSeconds(restored, 10.2f);
            Assert.IsTrue(restored.Rounds.IsCaptureZoneActive, "Round 13 capture zone must become active after activation delay.");
            restored.Units[0].Position = restored.Rounds.ZoneCenter;
            StepSeconds(restored, RoundState.ZoneCaptureTime + 0.5f);
            Assert.AreEqual(14, restored.Rounds.RoundNumber, "Round 13 must be winnable via capture zone.");
            Assert.IsTrue(restored.Rounds.HasCaptureZone, "Round 14 must keep capture zone enabled.");

            restored.EndRound(0, RoundEndReason.Elimination);
            StepSeconds(restored, 0.1f);
            Assert.AreEqual(15, restored.Rounds.RoundNumber);
            Assert.IsTrue(restored.Rounds.HasCaptureZone, "Round 15 before Round 16 Duel must also keep capture zone enabled.");
        }

        static int CountEventCans(Unit u)
        {
            int count = 0;
            for (int s = 0; s < u.Inventory.Length; s++)
                if (ItemCatalog.IsPepsimanEventCan(u.Inventory[s].Id))
                    count += Math.Max(1, (int)u.Inventory[s].Charges);
            return count;
        }

        static bool HasItem(Unit u, ItemId id) => FindSlot(u, id) >= 0;

        static bool HasPepsimanCanProjectile(Simulation sim, ItemId id)
        {
            for (int i = 0; i < sim.Projectiles.Count; i++)
                if (sim.Projectiles[i].SourceItem == id) return true;
            return false;
        }

        static int FindSlot(Unit u, ItemId id)
        {
            for (int s = 0; s < u.Inventory.Length; s++)
                if (u.Inventory[s].Id == id) return s;
            return -1;
        }
    }
}
