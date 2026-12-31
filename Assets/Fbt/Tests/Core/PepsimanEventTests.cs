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
            MasterSealsTests.LoadAllMasterAndHeroData();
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
            sim.Rounds.Team0Spawn = new Vector2(-5280f, 608f);
            sim.Rounds.Team1Spawn = new Vector2(7264f, 4128f);
            for (int i = 0; i < heroesPerTeam; i++)
            {
                var h0 = sim.Spawn(0, sim.Rounds.Team0Spawn + new Vector2(i * 90f, 0f), 2000f, 400f, Loadouts.Ikki);
                h0.Kind = UnitKind.Hero;
                var h1 = sim.Spawn(1, sim.Rounds.Team1Spawn + new Vector2(-i * 90f, 0f), 2000f, 400f, Loadouts.Ikki);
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
        public void Round12AutoTrigger_ActivatesIn2v2Plus_PreservesZoneCombosAndNormalMoveSpeed()
        {
            Assert.IsNotNull(cachedNav, "fuyuki.nav.bytes must load in test.");

            // 1v1 does not auto-trigger Round 12 event.
            var sim1v1 = CreateMatchSim(1, cachedNav);
            sim1v1.StartMatch(sim1v1.Rounds.Team0Spawn, sim1v1.Rounds.Team1Spawn, buyTime: 0f, zoneActivationDelay: 25f);
            sim1v1.Rounds.RoundNumber = 11;
            sim1v1.StartRound();
            Assert.AreEqual(12, sim1v1.Rounds.RoundNumber);
            Assert.IsFalse(sim1v1.Rounds.PepsimanRace.IsActive, "1v1 must NOT trigger Round 12 Pepsiman Containment Breach.");

            // 2v2 auto-triggers Round 12 event while keeping capture zone, time limit, and hero combos active!
            var sim2v2 = CreateMatchSim(2, cachedNav);
            sim2v2.StartMatch(sim2v2.Rounds.Team0Spawn, sim2v2.Rounds.Team1Spawn, buyTime: 0f, zoneActivationDelay: 25f);
            sim2v2.Rounds.RoundNumber = 11;
            sim2v2.StartRound();
            Assert.AreEqual(12, sim2v2.Rounds.RoundNumber);
            Assert.IsTrue(sim2v2.Rounds.PepsimanRace.IsActive, "2v2 Round 12 must auto-trigger Pepsiman Containment Breach.");
            Assert.AreEqual(RoundEventId.Round12Pepsiman, sim2v2.Rounds.EventBriefing.EventId);
            Assert.IsTrue(sim2v2.Rounds.HasCaptureZone, "Capture zone must stay enabled during Pepsiman Containment Breach.");
            Assert.IsFalse(sim2v2.Rounds.NoTimeLimit, "Normal round timer must stay enabled.");

            var race = sim2v2.Rounds.PepsimanRace;
            var anomaly = sim2v2.GetUnit(race.AnomalyUnitId);
            Assert.IsNotNull(anomaly);
            Assert.AreEqual(2, anomaly.Team, "Pepsiman anomaly must be neutral (hostile to both teams).");
            Assert.AreEqual(Loadouts.Pepsiman, anomaly.Loadout);
            Assert.IsTrue(cachedNav.IsWalkablePoint(anomaly.Position.X, anomaly.Position.Y));
            Assert.AreEqual(MapNavGrid.ZoneArena, cachedNav.ZoneId(anomaly.Position.X, anomaly.Position.Y));

            // 4 symmetrical vending machines (2 Pepsi + 2 Cola): 2 INSIDE the zone (1 Pepsi + 1 Cola) and 2 OUTSIDE (1 Pepsi + 1 Cola).
            float zoneRadius = sim2v2.Rounds.BaseZoneRadius;
            int pepsiCount = 0, colaCount = 0;
            int insidePepsi = 0, insideCola = 0, outsidePepsi = 0, outsideCola = 0;
            for (int i = 0; i < PepsimanRaceState.VendingCount; i++)
            {
                var slot = race.VendingMachines[i];
                if (slot.IsPepsi) pepsiCount++; else colaCount++;
                Assert.IsTrue(cachedNav.IsWalkablePoint(slot.Position.X, slot.Position.Y), $"Vending {i} not walkable.");
                Assert.AreEqual(MapNavGrid.ZoneArena, cachedNav.ZoneId(slot.Position.X, slot.Position.Y), $"Vending {i} outside Arena.");
                float distToCenter = Vector2.Distance(slot.Position, race.ArenaCenter);
                if (distToCenter < zoneRadius)
                {
                    if (slot.IsPepsi) insidePepsi++; else insideCola++;
                }
                else
                {
                    if (slot.IsPepsi) outsidePepsi++; else outsideCola++;
                }
            }
            Assert.AreEqual(2, pepsiCount);
            Assert.AreEqual(2, colaCount);
            Assert.AreEqual(1, insidePepsi, "Must place 1 Pepsi vending machine inside the capture zone.");
            Assert.AreEqual(1, insideCola, "Must place 1 Cola vending machine inside the capture zone.");
            Assert.AreEqual(1, outsidePepsi, "Must place 1 Pepsi vending machine outside the capture zone.");
            Assert.AreEqual(1, outsideCola, "Must place 1 Cola vending machine outside the capture zone.");
            Assert.AreEqual(1000f, ItemCatalog.CastRange(ItemId.PepsiCan), 0.1f);
            Assert.AreEqual(1000f, ItemCatalog.CastRange(ItemId.ColaCan), 0.1f);

            // Hero combos (G) must NOT be blocked, and after RoundStartMoveSpeedDuration expires there is no +200 MS bonus.
            AckAllBriefings(sim2v2);
            for (int i = 0; i < sim2v2.Units.Count; i++)
            {
                var u = sim2v2.Units[i];
                if (u.Kind != UnitKind.Hero) continue;
                for (int a = 0; a < u.Abilities.Count; a++)
                    if (u.Abilities[a].IsCombo)
                        Assert.IsFalse(sim2v2.IsAbilityBlockedInDuel(u, u.Abilities[a]), "Hero combos must stay enabled during Pepsiman Containment Breach.");
            }
            StepSeconds(sim2v2, RoundState.RoundStartMoveSpeedDuration + 0.5f);
            for (int i = 0; i < sim2v2.Units.Count; i++)
            {
                var u = sim2v2.Units[i];
                if (u.Kind != UnitKind.Hero) continue;
                Assert.AreEqual(u.MoveSpeed, u.CurrentMoveSpeed, 0.5f, "Event must NOT grant passive +200 move speed.");
            }
        }

        [Test]
        public void AnomalyBreach_HuntsAndTacklesHeroes_WithPerHeroCooldownAndComboSafety()
        {
            var sim = CreateMatchSim(2);
            sim.StartPepsimanEventRound(showBriefing: false);
            var race = sim.Rounds.PepsimanRace;
            var anomaly = sim.GetUnit(race.AnomalyUnitId);
            var h0 = sim.Units[0];
            var h1 = sim.Units[1];

            // Position h0 close to anomaly, h1 far away.
            h0.Position = anomaly.Position + new Vector2(360f, 0f);
            h1.Position = anomaly.Position + new Vector2(4000f, 0f);
            sim.Units[2].Position = anomaly.Position + new Vector2(-4000f, 0f);
            sim.Units[3].Position = anomaly.Position + new Vector2(-4500f, 0f);

            // During 30 s countdown Pepsiman stays underground and harmless, while vending machines are already live at 0 s!
            var pepsiVm = sim.GetUnit(race.VendingMachines[0].UnitId);
            sim.ApplyDamage(h0, pepsiVm, 50f);
            Assert.IsTrue(HasItem(h0, ItemId.PepsiCan), "Vending machines must be available from second 0 to set up cans.");
            Assert.IsFalse(sim.UseItem(h0, FindSlot(h0, ItemId.PepsiCan), anomaly.Position, anomaly.Id),
                "PepsiCan must not be throwable at Pepsiman before he emerges at 30 s.");

            StepSeconds(sim, 29.5f);
            Assert.IsFalse(race.HasBreached);
            Assert.AreEqual(h0.MaxHealth, h0.Health, 0.01f);

            // Breach fires at 30 s -> chases h0 at 310 speed and tackles for 200 pure + stun + knockback,
            // without knocking h0's Pepsi can out of inventory!
            StepSeconds(sim, 2.0f);
            Assert.IsTrue(race.HasBreached);
            Assert.AreEqual(h0.MaxHealth - PepsimanRaceState.TackleDamage, h0.Health, 0.5f,
                "Normal Pepsiman tackle must deal 200 pure damage.");
            Assert.IsTrue(HasItem(h0, ItemId.PepsiCan), "Pepsiman tackle damage must not knock Pepsi/Cola cans out of inventory.");
            Assert.AreEqual(0, race.GroundCans.Count, "Pepsiman tackle must not drop cans on the ground.");
            Assert.AreEqual(0f, PepsimanEventHeroModifier.Of(h0).RecentDamage, 1e-3f,
                "Pepsiman damage must not accumulate toward the can-drop threshold.");
            Assert.IsTrue(race.IsOnTackleCooldown(h0.Id), "Tackle must place 2.5 s per-hero cooldown.");

            // Another 1.0 s later (still inside 2.5 s cooldown): must NOT double-tackle h0.
            float hpAfterFirst = h0.Health;
            StepSeconds(sim, 1.0f);
            Assert.AreEqual(hpAfterFirst, h0.Health, 0.5f, "Per-hero tackle cooldown must prevent rapid re-tackles.");

            // Shielded hero (GuardCharm LVL 1) must not be stunned or knocked back by LVL 0 Pepsiman tackle!
            h1.Position = anomaly.Position + new Vector2(40f, 0f);
            Assert.IsTrue(sim.TryAddItem(h1, ItemId.GuardCharm));
            Assert.IsTrue(sim.UseItem(h1, FindSlot(h1, ItemId.GuardCharm)));
            Vector2 h1PosBefore = h1.Position;
            StepSeconds(sim, 0.5f);
            Assert.IsFalse(h1.IsStunned, "GuardCharm shield must block Pepsiman tackle stun.");
            Assert.AreEqual(h1PosBefore.X, h1.Position.X, 1f, "GuardCharm shield must block Pepsiman tackle knockback.");
        }

        [Test]
        public void ColaCanEnragesAnomaly_AndPepsiCanAppeasesAndClearsColaMark()
        {
            var sim = CreateMatchSim(2);
            sim.StartPepsimanEventRound(showBriefing: false);
            sim.SkipPepsimanStartDelay();
            StepSeconds(sim, 0.2f);
            var race = sim.Rounds.PepsimanRace;
            var anomaly = sim.GetUnit(race.AnomalyUnitId);

            var h0a = sim.Units[0]; // Team 0
            var h1a = sim.Units[1]; // Team 1
            var h0b = sim.Units[2]; // Team 0
            var h1b = sim.Units[3]; // Team 1

            // Hit Pepsi & Cola vending machines -> 12 s cooldown, 0 HP loss, dispenses cans.
            var pepsiVm = sim.GetUnit(race.VendingMachines[0].UnitId);
            var colaVm = sim.GetUnit(race.VendingMachines[1].UnitId);
            Assert.IsTrue(race.VendingMachines[0].IsPepsi);
            Assert.IsFalse(race.VendingMachines[1].IsPepsi);

            sim.ApplyDamage(h0a, colaVm, 50f);
            Assert.IsTrue(HasItem(h0a, ItemId.ColaCan));
            Assert.AreEqual(PepsimanRaceState.VendingCooldown, race.VendingMachines[1].CooldownRemaining, 0.05f);

            sim.ApplyDamage(h1b, pepsiVm, 50f);
            Assert.IsTrue(HasItem(h1b, ItemId.PepsiCan));

            // Place h0a closer to Pepsiman than h1a, then h0a throws Cola at h1a -> Pepsiman enrages onto h1a!
            h0a.Position = anomaly.Position + new Vector2(-300f, 0f);
            h1a.Position = anomaly.Position + new Vector2(360f, 0f);
            h0b.Position = anomaly.Position + new Vector2(-3000f, 0f);
            h1b.Position = anomaly.Position + new Vector2(400f, 250f);
            h0a.Facing = new Vector2(1f, 0f);

            int colaSlot = FindSlot(h0a, ItemId.ColaCan);
            Assert.IsTrue(sim.UseItem(h0a, colaSlot, h1a.Position, h1a.Id), "ColaCan must target enemy hero within 700 range.");
            StepSeconds(sim, 0.6f);

            Assert.IsNotNull(PepsimanColaMarkModifier.Of(h1a), "ColaCan hit must apply PepsimanColaMarkModifier.");
            Assert.IsTrue(race.IsEnraged, "Cola mark must trigger Pepsiman rage.");
            Assert.AreEqual(h1a.Id, race.ChaseTargetUnitId, "Enraged Pepsiman must prioritize the Cola-marked victim.");
            Assert.AreEqual(PepsimanRaceState.EnragedSpeed, race.EffectiveAnomalySpeed(), 1f);

            // Enraged tackle deals 320 pure damage to the Cola-marked victim!
            float h1aHpBefore = h1a.Health;
            StepSeconds(sim, 0.9f);
            Assert.AreEqual(h1aHpBefore - PepsimanRaceState.EnragedTackleDamage, h1a.Health, 0.5f,
                "Enraged tackle on Cola-marked target must deal 320 pure damage.");

            // h1a throws PepsiCan at Pepsiman -> pauses 1.8 s to drink, clears Cola mark on h1a, and ignores ONLY h1a for 5 s!
            Assert.IsTrue(sim.TryAddItem(h1a, ItemId.PepsiCan));
            h1a.Position = anomaly.Position + new Vector2(280f, 0f);
            h1a.Facing = new Vector2(-1f, 0f);
            StepSeconds(sim, 0.6f); // let tackle stun expire so h1a can throw PepsiCan
            Assert.IsTrue(sim.UseItem(h1a, FindSlot(h1a, ItemId.PepsiCan), anomaly.Position, anomaly.Id), "PepsiCan must target Pepsiman anomaly.");
            StepSeconds(sim, 0.35f);

            Assert.IsTrue(race.IsDrinking, "PepsiCan must make Pepsiman pause to drink.");
            Assert.IsNull(PepsimanColaMarkModifier.Of(h1a), "PepsiCan must clear Cola mark on the thrower.");
            Assert.IsTrue(race.IsHeroIgnored(h1a.Id), "Thrower of blue Pepsi can must be ignored by Pepsiman for 5 s.");
            Assert.IsFalse(race.IsHeroIgnored(h1b.Id), "Pepsi ignore must apply ONLY to the thrower, not their teammate.");
            Assert.AreEqual(0f, race.EffectiveAnomalySpeed(), 0.1f, "Pepsiman must stand still while drinking Pepsi.");

            // After 1.8 s drink finishes, Pepsiman completely ignores h1a even if h1a stands right next to him,
            // and chases h1b (teammate on the same team, who did NOT throw Pepsi)!
            h1a.Position = anomaly.Position + new Vector2(40f, 0f);
            h1b.Position = anomaly.Position + new Vector2(360f, 0f);
            h0a.Position = anomaly.Position + new Vector2(-3500f, 0f);
            h0b.Position = anomaly.Position + new Vector2(-3600f, 0f);
            float h1aHpDuringIgnore = h1a.Health;
            StepSeconds(sim, PepsimanRaceState.PepsiDrinkDuration + 0.5f);
            Assert.IsFalse(race.IsDrinking);
            Assert.IsTrue(race.IsHeroIgnored(h1a.Id));
            Assert.AreEqual(h1b.Id, race.ChaseTargetUnitId, "Pepsiman must ignore the Pepsi thrower and target other heroes (even thrower's teammate).");
            Assert.AreEqual(h1aHpDuringIgnore, h1a.Health, 0.01f, "Pepsiman must not tackle an ignored hero even at point-blank range.");

            // After full 5 s ignore expires, h1a becomes targetable again!
            StepSeconds(sim, PepsimanRaceState.PepsiIgnoreDuration + 0.2f);
            Assert.IsFalse(race.IsHeroIgnored(h1a.Id), "5 s Pepsi ignore must expire.");
        }

        [Test]
        public void NormalRoundWin_AwardsBigPepsiCanToMvp_AndCleansUpAnomalyAndCans()
        {
            var sim = CreateMatchSim(2, cachedNav);
            sim.StartMatch(sim.Rounds.Team0Spawn, sim.Rounds.Team1Spawn, buyTime: 0f, zoneActivationDelay: 5f);
            sim.StartPepsimanEventRound(showBriefing: false);
            sim.SkipPepsimanStartDelay();
            StepSeconds(sim, 0.2f);

            var h0a = sim.Units[0];
            var h0b = sim.Units[2];
            var h1a = sim.Units[1];
            var h1b = sim.Units[3];

            Assert.IsTrue(sim.TryAddItem(h0a, ItemId.PepsiCan));
            Assert.IsTrue(sim.TryAddItem(h0b, ItemId.ColaCan));

            // h0b deals more round damage than h0a -> h0b must be MVP on Team 0 win!
            sim.ApplyDamage(h0a, h1a, 200f);
            sim.ApplyDamage(h0b, h1b, 900f);

            // Capture zone activates after 5 s and Team 0 captures it to win Round 12 normally!
            StepSeconds(sim, 5.2f);
            Assert.IsTrue(sim.Rounds.IsCaptureZoneActive);
            h0a.Position = sim.Rounds.ZoneCenter;
            h0b.Position = sim.Rounds.ZoneCenter + new Vector2(120f, 0f);
            h1a.Position = sim.Rounds.Team1Spawn;
            h1b.Position = sim.Rounds.Team1Spawn;

            StepSeconds(sim, RoundState.ZoneCaptureTime + 0.5f);
            Assert.IsFalse(sim.Rounds.PepsimanRace.IsActive, "Event must clean up on normal round end.");
            Assert.AreEqual(RoundEndReason.ZoneCapture, sim.Rounds.LastEndReason);
            Assert.AreEqual(0, sim.Rounds.LastRoundWinner);
            Assert.AreEqual(1, sim.Rounds.Team0Score);
            Assert.AreEqual(13, sim.Rounds.RoundNumber);

            Assert.IsTrue(HasItem(h0b, ItemId.BigPepsiCan), "Top damage/can MVP on winning team must receive Big Pepsi Can.");
            Assert.IsFalse(HasItem(h0a, ItemId.BigPepsiCan));
            Assert.IsFalse(HasItem(h0a, ItemId.PepsiCan), "Event cans must be stripped after round ends.");
            Assert.IsFalse(HasItem(h0b, ItemId.ColaCan), "Event cans must be stripped after round ends.");
        }

        [Test]
        public void TeamEliminationDuringPepsimanEvent_TriggersDefeatCountdownAndEndsRound()
        {
            var sim = CreateMatchSim(2, cachedNav);
            sim.StartMatch(sim.Rounds.Team0Spawn, sim.Rounds.Team1Spawn, buyTime: 0f, zoneActivationDelay: 25f);
            sim.StartPepsimanEventRound(showBriefing: false);
            sim.SkipPepsimanStartDelay();
            StepSeconds(sim, 0.2f);

            var h0a = sim.Units[0];
            var h1a = sim.Units[1];
            var h0b = sim.Units[2];
            var h1b = sim.Units[3];
            var anomaly = sim.GetUnit(sim.Rounds.PepsimanRace.AnomalyUnitId);

            // Keep Team 0 away from anomaly so Pepsiman does not interrupt the defeat window.
            h0a.Position = sim.Rounds.Team0Spawn;
            h0b.Position = sim.Rounds.Team0Spawn + new Vector2(120f, 0f);
            h1a.Position = sim.Rounds.Team1Spawn;
            h1b.Position = sim.Rounds.Team1Spawn + new Vector2(-120f, 0f);

            Assert.IsTrue(sim.TryAddItem(h0a, ItemId.PepsiCan));

            // First kill leaves one enemy alive: no defeat countdown yet.
            sim.ApplyDamage(h0a, h1a, h1a.MaxHealth + 100f);
            Assert.IsFalse(h1a.IsAlive);
            Assert.Less(sim.Rounds.DefeatRemaining1, 0f, "Partial kills must not start defeat countdown.");

            // Final Team 1 kill (even via Pepsiman anomaly) wipes Team 1 and starts the defeat confirmation countdown.
            sim.ApplyDamage(anomaly, h1b, h1b.MaxHealth + 100f);
            Assert.IsFalse(h1b.IsAlive);
            Assert.Greater(sim.Rounds.DefeatRemaining1, 0f, "Team wipe during Pepsiman event must start defeat countdown.");

            // After the confirmation window, Round 12 ends by Elimination, awards Big Pepsi Can to MVP, and cleans up.
            StepSeconds(sim, RoundState.DefeatConfirmDuration + 0.5f);
            Assert.IsFalse(sim.Rounds.PepsimanRace.IsActive, "Pepsiman event must clean up after elimination round end.");
            Assert.AreEqual(RoundEndReason.Elimination, sim.Rounds.LastEndReason);
            Assert.AreEqual(0, sim.Rounds.LastRoundWinner);
            Assert.AreEqual(1, sim.Rounds.Team0Score);
            Assert.AreEqual(13, sim.Rounds.RoundNumber);
            Assert.IsTrue(HasItem(h0a, ItemId.BigPepsiCan), "Winning team MVP must receive Big Pepsi Can on elimination win.");
            Assert.IsFalse(HasItem(h0a, ItemId.PepsiCan), "Event cans must be stripped after elimination round end.");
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
            victim.Position = new Vector2(-3000f, -3000f);
            attacker.Position = new Vector2(-2000f, -3000f);

            // 1. Without cans in inventory, 250 damage drops nothing.
            sim.ApplyDamage(attacker, victim, 250f);
            Assert.AreEqual(0, race.GroundCans.Count, "Hero without cans must drop nothing.");

            // 2. Give 2 Pepsi + 1 Cola. Pepsiman's own damage (even >= threshold) must neither add to RecentDamage nor drop cans.
            Assert.IsTrue(sim.TryAddItem(victim, ItemId.PepsiCan));
            Assert.IsTrue(sim.TryAddItem(victim, ItemId.PepsiCan));
            Assert.IsTrue(sim.TryAddItem(victim, ItemId.ColaCan));
            Assert.AreEqual(3, CountEventCans(victim));

            var anomaly = sim.GetUnit(race.AnomalyUnitId);
            sim.ApplyDamage(anomaly, victim, PepsimanRaceState.EnragedTackleDamage);
            Assert.AreEqual(0, race.GroundCans.Count, "Pepsiman anomaly damage must never knock cans out of heroes.");
            Assert.AreEqual(3, CountEventCans(victim));
            Assert.AreEqual(0f, PepsimanEventHeroModifier.Of(victim).RecentDamage, 1e-3f,
                "Pepsiman anomaly damage must not count toward RecentDamage.");

            // 3. 120 dmg from enemy hero -> wait > 3 s -> 100 dmg: window expired, no drop!
            sim.ApplyDamage(attacker, victim, 120f);
            Assert.AreEqual(0, race.GroundCans.Count);
            StepSeconds(sim, 3.2f);
            sim.ApplyDamage(attacker, victim, 100f);
            Assert.AreEqual(0, race.GroundCans.Count, "Damage older than 3 s must expire from the sliding window.");

            // 4. Another 110 dmg 1 s later -> 210 within 3 s -> drops 1 random can on the ground!
            StepSeconds(sim, 1.0f);
            sim.ApplyDamage(attacker, victim, 110f);
            Assert.AreEqual(1, race.GroundCans.Count, "200+ damage within 3 s must drop a random can.");
            Assert.AreEqual(2, CountEventCans(victim));
            var dropped = race.GroundCans[0];
            Assert.AreEqual(victim.Id, dropped.DropperUnitId);
            Assert.Greater(dropped.DropperLockoutRemaining, 1f);

            // 4. Victim cannot immediately re-pickup during lockout; enemy can pick up immediately.
            victim.Position = dropped.Position;
            StepSeconds(sim, 0.2f);
            Assert.AreEqual(1, race.GroundCans.Count);

            attacker.Position = dropped.Position;
            StepSeconds(sim, 0.1f);
            Assert.AreEqual(0, race.GroundCans.Count);
            Assert.AreEqual(1, CountEventCans(attacker));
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
            Assert.AreEqual(3, vehicle.Abilities.Count);
            var vm = BigPepsiCanVehicleModifier.Of(vehicle);
            Assert.IsNotNull(vm);
            Assert.AreEqual(1200f, vehicle.MaxHealth, 0.01f);
            Assert.IsFalse(vm.IsSmall);
            Assert.AreEqual(0f, vehicle.MagicResistance, 0.001f);
            Assert.IsTrue(vehicle.HasFreePathing);

            sim.ApplyModifier<StunModifier>(enemy, vehicle, 2f);
            Assert.IsFalse(vehicle.IsStunned, "Big Pepsi Can must be stun-immune.");

            sim.Apply(driver, Order.Move(new Vector2(3000f, 0f)));
            StepSeconds(sim, 4.6f);
            Assert.AreEqual(BigPepsiCanVehicleModifier.MaxSpeed, vm.CurrentSpeed, 5f);
            Assert.Less(enemy.Health, enemy.MaxHealth);

            ally.Position = vehicle.Position + new Vector2(200f, 0f);
            enemy.Position = vehicle.Position + new Vector2(-200f, 0f);
            enemy.Health = 1800f;
            ally.Health = 1800f;
            driver.Health = 1800f;

            sim.Apply(driver, Order.Cast(0, vehicle.Position));
            Assert.IsFalse(vehicle.IsAlive);
            Assert.IsNull(BigPepsiCanDriverModifier.Of(driver));
            Assert.AreEqual(800f, driver.Health, 1f);
            Assert.AreEqual(800f, ally.Health, 1f);
            Assert.AreEqual(800f, enemy.Health, 1f);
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

            sim.Apply(driver, Order.Cast(1, vehicle.Position));
            Assert.IsTrue(vm.IsSmall);
            Assert.AreEqual(BigPepsiCanVehicleModifier.SizeToggleCooldown, vm.SizeToggleCooldownRemaining, 0.01f);

            StepSeconds(sim, 1.0f);
            sim.Apply(driver, Order.Cast(2, vehicle.Position));
            Assert.IsTrue(vm.IsSmall, "E must respect the 2 s shared cooldown with W.");

            StepSeconds(sim, 1.1f);
            sim.Apply(driver, Order.Cast(2, vehicle.Position));
            Assert.IsFalse(vm.IsSmall);

            StepSeconds(sim, 2.1f);
            sim.Apply(driver, Order.Cast(1, vehicle.Position));
            Assert.IsTrue(vm.IsSmall);

            enemy.Position = vehicle.Position + new Vector2(180f, 0f);
            enemy.Health = 1800f;
            driver.Health = 1800f;
            sim.Apply(driver, Order.Cast(0, vehicle.Position));
            Assert.IsFalse(vehicle.IsAlive);
            Assert.AreEqual(1300f, driver.Health, 1f);
            Assert.AreEqual(1300f, enemy.Health, 1f);
        }

        [Test]
        public void SnapshotRoundTrip_PreservesPepsimanAnomalyColaMarkAndBigPepsiCan()
        {
            var server = CreateMatchSim(2);
            server.StartPepsimanEventRound(showBriefing: false);
            server.SkipPepsimanStartDelay();
            StepSeconds(server, 0.4f);

            var h0 = server.Units[0];
            var h1 = server.Units[1];
            var h0b = server.Units[2];
            var anomaly = server.GetUnit(server.Rounds.PepsimanRace.AnomalyUnitId);
            h0b.Position = anomaly.Position + new Vector2(200f, 0f);
            h1.Position = anomaly.Position + new Vector2(520f, 0f);
            h0b.Facing = Vector2.UnitX;

            server.TryAddItem(h0b, ItemId.PepsiCan);
            server.TryAddItem(h0b, ItemId.ColaCan);
            server.UseItem(h0b, FindSlot(h0b, ItemId.ColaCan), h1.Position, h1.Id);
            StepSeconds(server, 0.35f);
            server.TryAddItem(h0, ItemId.PepsiCan);
            h0.Position = anomaly.Position + new Vector2(-200f, 0f);
            h0.Facing = Vector2.UnitX;
            server.UseItem(h0, FindSlot(h0, ItemId.PepsiCan), anomaly.Position, anomaly.Id);
            StepSeconds(server, 0.35f);

            server.ApplyDamage(h1, h0b, 220f); // creates dropped ground can with dropper lockout
            server.ApplyDamage(h1, h0b, 125f); // populates PepsimanEventHeroModifier.RecentDamage

            server.GiveBigPepsiCanForTesting(h0);
            server.UseItem(h0, FindSlot(h0, ItemId.BigPepsiCan));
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
            Assert.IsTrue(client.Rounds.PepsimanRace.HasBreached);
            Assert.AreEqual(server.Rounds.PepsimanRace.AnomalyUnitId, client.Rounds.PepsimanRace.AnomalyUnitId);
            Assert.IsTrue(client.Rounds.PepsimanRace.IsHeroIgnored(h0.Id), "Pepsi ignore list must round-trip in snapshots.");
            Assert.IsNotNull(PepsimanColaMarkModifier.Of(client.Units[1]), "PepsimanColaMarkModifier must round-trip in snapshots.");
            Assert.AreEqual(1, client.Rounds.PepsimanRace.GroundCans.Count);
            Assert.AreEqual(h0b.Id, client.Rounds.PepsimanRace.GroundCans[0].DropperUnitId);
            var cEventMod = PepsimanEventHeroModifier.Of(client.Units[2]);
            Assert.IsNotNull(cEventMod);
            Assert.AreEqual(125f, cEventMod.RecentDamage, 1e-2f);
            var cDriver = BigPepsiCanDriverModifier.Of(client.Units[0]);
            Assert.IsNotNull(cDriver);
            var cVehicle = BigPepsiCanVehicleModifier.Of(client.GetUnit(cDriver.VehicleUnitId));
            Assert.IsNotNull(cVehicle);
            Assert.IsTrue(cVehicle.IsSmall);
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

        static int FindSlot(Unit u, ItemId id)
        {
            for (int s = 0; s < u.Inventory.Length; s++)
                if (u.Inventory[s].Id == id) return s;
            return -1;
        }
    }
}
