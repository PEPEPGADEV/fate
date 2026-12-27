using System.IO;
using System.Numerics;
using Fbt.Core;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public class DuelEventTests
    {
        static MapNavGrid cachedFuyukiNav;

        [OneTimeSetUp]
        public void LoadFuyukiNav()
        {
            TestData.EnsureNpcLoaded();
            cachedFuyukiNav = TestData.FuyukiNav();
        }

        static Simulation CreateMatchSim(int teamSize, out Unit[] team0, out Unit[] team1, out Unit[] masters0, out Unit[] masters1, bool useNav = true)
        {
            var sim = new Simulation(isAuthority: true, nav: useNav ? cachedFuyukiNav : null);
            team0 = new Unit[teamSize];
            team1 = new Unit[teamSize];
            masters0 = new Unit[teamSize];
            masters1 = new Unit[teamSize];

            string[] heroPool = { Loadouts.Ikki, Loadouts.Zenitsu, Loadouts.Vespa, Loadouts.LiShuwen };
            string[] masterPool = { Loadouts.Rin, Loadouts.Ilyasviel, Loadouts.Kiritsugu, Loadouts.Len };

            for (int i = 0; i < teamSize; i++)
            {
                team0[i] = sim.Spawn(0, new Vector2(-5300f + i * 80f, 630f), 1000f, 350f, heroPool[i % heroPool.Length]);
                masters0[i] = sim.SpawnMaster(team0[i], masterPool[i % masterPool.Length]);

                team1[i] = sim.Spawn(1, new Vector2(7280f - i * 80f, 4096f), 1000f, 350f, heroPool[(i + 1) % heroPool.Length]);
                masters1[i] = sim.SpawnMaster(team1[i], masterPool[(i + 1) % masterPool.Length]);
            }

            sim.StartMatch(
                team0Spawn: new Vector2(-5305f, 633f),
                team1Spawn: new Vector2(7286f, 4096f),
                startRoundImmediately: true,
                buyTime: RoundState.DefaultBuyTime,
                zoneActivationDelay: RoundState.DefaultZoneActivationDelay,
                zoneRngSeed: 12345u);
            return sim;
        }

        static void StepSeconds(Simulation sim, float seconds)
        {
            int ticks = TestTime.Ticks(seconds);
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        static void AdvanceToFight(Simulation sim, Unit volunteer0, Unit volunteer1)
        {
            if (volunteer0 != null) sim.Apply(volunteer0, Order.Move(MapNavGrid.DuelLobby0SealCenter));
            if (volunteer1 != null) sim.Apply(volunteer1, Order.Move(MapNavGrid.DuelLobby1SealCenter));
            StepSeconds(sim, sim.Rounds.Duel.SelectionRemaining + 0.05f);
            Assert.IsTrue(sim.Rounds.Duel.IsIntro, "Selection expiry must enter 5 s pre-duel Intro.");
            StepSeconds(sim, sim.Rounds.Duel.IntroRemaining + 0.05f);
            Assert.IsTrue(sim.Rounds.Duel.IsFighting, "Intro expiry must enter Fighting.");
        }

        [Test]
        public void Round8_Starts30sDuelSelection_BlocksAllPreFightActions_AndRuns5sIntroBeforeFight()
        {
            var sim = CreateMatchSim(2, out var t0, out var t1, out var m0, out _);

            // Advance naturally through rounds 1..7 to reach Round 8.
            for (int r = 1; r <= 7; r++)
            {
                Assert.AreEqual(r, sim.Rounds.RoundNumber);
                Assert.IsFalse(sim.Rounds.Duel.IsActive, $"Round {r} must not activate Duel.");
                sim.EndRound(r % 2);
                sim.Step();
            }

            Assert.AreEqual(DuelState.EventRound, sim.Rounds.RoundNumber);
            Assert.IsTrue(sim.Rounds.Duel.IsSelection, "Round 8 must enter Duel Selection phase.");
            Assert.IsTrue(sim.Rounds.EventBriefing.IsActive, "Round 8 must open the Event Briefing pause automatically.");
            Assert.AreEqual(RoundEventId.Round8Duel, sim.Rounds.EventBriefing.EventId);
            Assert.IsTrue(sim.IsEventBriefingPaused && sim.IsSimulationPaused);

            // Briefing pause must freeze simulation stepping and block movement orders until all players confirm.
            long tickBeforeBriefing = sim.Tick;
            float selBeforeBriefing = sim.Rounds.Duel.SelectionRemaining;
            Assert.IsFalse(sim.Apply(t0[1], Order.Move(MapNavGrid.DuelLobby0SealCenter)), "Orders must be blocked during briefing pause.");
            StepSeconds(sim, 2f);
            Assert.AreEqual(tickBeforeBriefing, sim.Tick, "Simulation tick must stay frozen while Event Briefing is active.");
            Assert.AreEqual(selBeforeBriefing, sim.Rounds.Duel.SelectionRemaining, 0.001f);

            // Confirming 3 of 4 heroes keeps pause active; 4th lifts it immediately.
            Assert.IsTrue(sim.AcknowledgeEventBriefing(t0[0]));
            Assert.IsTrue(sim.AcknowledgeEventBriefing(t0[1]));
            Assert.IsTrue(sim.AcknowledgeEventBriefing(t1[0]));
            Assert.IsTrue(sim.IsEventBriefingPaused, "Pause must remain active until all required players confirm.");
            Assert.IsTrue(sim.AcknowledgeEventBriefing(t1[1]));
            Assert.IsFalse(sim.IsEventBriefingPaused, "Pause must lift once every required player confirms.");

            Assert.IsTrue(sim.Rounds.InBuyPhase, "Duel Selection counts as Buy Phase.");
            Assert.AreEqual(45f, DuelState.SelectionDuration, 0.001f);
            Assert.AreEqual(DuelState.SelectionDuration, sim.Rounds.Duel.SelectionRemaining, 0.05f);

            // All heroes snapped into their expanded cave waiting rooms with full Base Shop access.
            for (int i = 0; i < 2; i++)
            {
                Assert.IsTrue(DuelState.IsInTeamLobby(0, t0[i].Position));
                Assert.IsTrue(DuelState.IsInTeamLobby(1, t1[i].Position));
                Assert.IsTrue(sim.IsPhysicallyInOwnBase(t0[i]));
                Assert.IsTrue(sim.IsInBaseShop(t0[i]));
                Assert.IsTrue(sim.IsInOwnBase(t1[i]));
                if (cachedFuyukiNav != null)
                {
                    Assert.AreEqual(MapNavGrid.ZoneDuelLobby0, cachedFuyukiNav.ZoneId(t0[i].Position.X, t0[i].Position.Y));
                    Assert.AreEqual(MapNavGrid.ZoneDuelLobby1, cachedFuyukiNav.ZoneId(t1[i].Position.X, t1[i].Position.Y));
                }
            }

            // Can purchase base-only items + relic inside waiting room.
            t0[1].Gold = 50000;
            Assert.IsTrue(sim.BuyShopItem(t0[1], ItemId.GuardCharm), "Waiting room must allow buying base-only items.");
            Assert.IsTrue(sim.BuyHeroRelic(t0[1]), "Waiting room must allow buying Hero Relic.");
            int guardSlot = t0[1].FindItemSlot(ItemId.GuardCharm);
            Assert.GreaterOrEqual(guardSlot, 0);

            // Skills, items, and Masters are ALL blocked in the waiting room before the duel!
            Assert.IsFalse(sim.Apply(t0[0], Order.Cast(0, t0[0].Position + new Vector2(200f, 0f))), "Hero skills blocked in waiting room.");
            Assert.IsFalse(sim.Apply(t0[1], Order.UseItem(guardSlot)), "Items blocked in waiting room.");
            Assert.IsFalse(sim.Apply(t0[0], Order.Cast(3, Vector2.Zero).WithMaster(true)), "Master seals blocked in waiting room.");
            Assert.IsFalse(sim.Apply(t0[0], Order.Cast(4, Vector2.Zero).WithMaster(true)), "Master F blocked in waiting room.");
            m0[0].MasterMana = m0[0].MasterMaxMana;
            Assert.IsFalse(sim.Apply(t0[0], Order.Cast(4, Vector2.Zero).WithMaster(true)));

            // Move Team 0 hero #1 onto Team 0's Entry Seal; leave Team 1 with nobody on their seal.
            Assert.IsTrue(sim.Apply(t0[1], Order.Move(MapNavGrid.DuelLobby0SealCenter)));
            StepSeconds(sim, 4f);
            Assert.AreEqual(t0[1].Id, sim.Rounds.Duel.Candidate0Id, "Hero standing on Team 0 seal must be selected candidate.");
            Assert.AreEqual(-1, sim.Rounds.Duel.Candidate1Id, "Empty Team 1 seal must show no candidate.");

            // Finish 30 s selection -> teleports duelists to arena and enters 5 s Intro!
            StepSeconds(sim, sim.Rounds.Duel.SelectionRemaining + 0.05f);
            Assert.IsTrue(sim.Rounds.Duel.IsIntro, "Must enter 5 s Intro delay after teleporting duelists.");
            Assert.AreEqual(DuelState.IntroDuration, sim.Rounds.Duel.IntroRemaining, 0.25f);
            Assert.AreEqual(t0[1].Id, sim.Rounds.Duel.Duelist0Id, "Volunteer on seal must enter Duel Arena.");
            Assert.IsTrue(sim.Rounds.Duel.Duelist1Id == t1[0].Id || sim.Rounds.Duel.Duelist1Id == t1[1].Id,
                "Team 1 with empty seal must pick a random team hero.");

            var duelist0 = sim.GetUnit(sim.Rounds.Duel.Duelist0Id);
            var duelist1 = sim.GetUnit(sim.Rounds.Duel.Duelist1Id);
            var bench0 = t0[0];
            if (cachedFuyukiNav != null)
            {
                Assert.AreEqual(MapNavGrid.ZoneDuel, cachedFuyukiNav.ZoneId(duelist0.Position.X, duelist0.Position.Y));
                Assert.AreEqual(MapNavGrid.ZoneDuel, cachedFuyukiNav.ZoneId(duelist1.Position.X, duelist1.Position.Y));
                Assert.AreEqual(MapNavGrid.ZoneDuelLobby0, cachedFuyukiNav.ZoneId(bench0.Position.X, bench0.Position.Y));
            }

            // During the 5 s Intro delay: movement, casts, items, and Masters remain locked!
            Assert.IsFalse(sim.Apply(duelist0, Order.Move(MapNavGrid.DuelArenaCenter)), "Movement locked during 5 s Intro.");
            Assert.IsFalse(sim.Apply(duelist0, Order.Cast(0, duelist1.Position)), "Hero skills locked during 5 s Intro.");
            Assert.IsFalse(sim.Apply(duelist0, Order.UseItem(guardSlot)), "Items locked during 5 s Intro.");
            Assert.IsFalse(sim.Apply(bench0, Order.Cast(3, Vector2.Zero).WithMaster(true)), "Allied Master locked during 5 s Intro.");

            // Finish 5 s Intro -> enter 1v1 Fight with 10 s capture circle delay!
            StepSeconds(sim, sim.Rounds.Duel.IntroRemaining + 0.05f);
            Assert.IsTrue(sim.Rounds.Duel.IsFighting);
            Assert.IsTrue(sim.IsBenchedInDuel(bench0));
            Assert.IsFalse(sim.IsInBaseShop(duelist0), "Duelist inside arena must not have Base Shop access.");
            Assert.AreEqual(DuelState.ZoneActivationDelay, sim.Rounds.ZoneActivationRemaining, 0.25f);
            Assert.AreEqual(DuelState.ZoneRadius, sim.Rounds.BaseZoneRadius, 0.01f);
        }

        [Test]
        public void DuelFight_CaptureZoneOpensAt10s_AndRewardsYellowTalentOnlyToWinningDuelist()
        {
            var sim = CreateMatchSim(2, out var t0, out var t1, out _, out _);
            sim.StartDuelEventRound(showBriefing: false);
            AdvanceToFight(sim, t0[0], t1[0]);

            int y0DuelistBefore = t0[0].YellowTalentCurrency;
            int y0BenchBefore = t0[1].YellowTalentCurrency;
            int y1DuelistBefore = t1[0].YellowTalentCurrency;
            int w1Before = t1[0].WhiteTalentCurrency;

            // Walk Team 0 duelist from far west spawn (-3260) to center capture circle; Team 1 duelist stays at far east spawn (+3260).
            sim.Apply(t0[0], Order.Move(MapNavGrid.DuelArenaCenter));
            StepSeconds(sim, 9.2f);
            Assert.IsFalse(sim.Rounds.IsCaptureZoneActive, "Duel capture circle must stay closed before 10 s.");

            StepSeconds(sim, 1.2f);
            Assert.IsTrue(sim.Rounds.IsCaptureZoneActive, "Duel capture circle must open after 10 s.");

            // Hold capture zone for 20 s to win Round 8 by ZoneCapture (stop right on round end before Round 9 auto-starts).
            int maxTicks = (int)((RoundState.ZoneCaptureTime + 6f) / Simulation.TickDt);
            for (int tick = 0; tick < maxTicks && sim.Rounds.Active; tick++)
                sim.Step();
            Assert.IsFalse(sim.Rounds.Active);
            Assert.AreEqual(RoundEndReason.ZoneCapture, sim.Rounds.LastEndReason);
            Assert.AreEqual(0, sim.Rounds.LastRoundWinner);
            Assert.AreEqual(1, sim.Rounds.Team0Score, "Winning Duel Round 8 awards +1 team round point.");
            Assert.AreEqual(y0DuelistBefore + 1, t0[0].YellowTalentCurrency, "Winning duelist must receive +1 yellow talent.");
            Assert.AreEqual(y0BenchBefore, t0[1].YellowTalentCurrency, "Benched teammate must NOT receive yellow talent.");
            Assert.AreEqual(y1DuelistBefore, t1[0].YellowTalentCurrency, "Losing duelist must NOT receive yellow talent.");
            Assert.AreEqual(w1Before + 1, t1[0].WhiteTalentCurrency, "Losing team receives normal lost-round white talent.");
            Assert.AreEqual(t0[0].Id, sim.Rounds.Duel.LastWinnerDuelistId);

            // Step into Round 9 -> restored normal Fuyuki arena, capture radius, and activation delay.
            sim.Step();
            Assert.AreEqual(9, sim.Rounds.RoundNumber);
            Assert.IsFalse(sim.Rounds.Duel.IsActive);
            Assert.AreEqual(RoundState.DefaultZoneRadius, sim.Rounds.BaseZoneRadius, 0.01f);
            Assert.AreEqual(RoundState.DefaultZoneActivationDelay, sim.Rounds.ZoneActivationDuration, 0.01f);
            if (cachedFuyukiNav != null)
            {
                Assert.AreEqual(MapNavGrid.ZoneArena, cachedFuyukiNav.ZoneId(t0[0].Position.X, t0[0].Position.Y));
                Assert.AreEqual(MapNavGrid.ZoneArena, cachedFuyukiNav.ZoneId(t0[1].Position.X, t0[1].Position.Y));
            }
        }

        [Test]
        public void DuelFight_DuelistEliminationEndsRoundDespiteAliveBenchedAllies()
        {
            var sim = CreateMatchSim(2, out var t0, out var t1, out _, out _);
            sim.StartDuelEventRound(showBriefing: false);
            AdvanceToFight(sim, t0[0], t1[0]);

            // Benched allies cannot be damaged by enemies or cast their own hero abilities.
            Assert.IsFalse(sim.CanAffect(t0[0], t1[1]), "Benched enemy hero must be untargetable/immune.");
            Assert.IsFalse(sim.Apply(t0[1], Order.Cast(0, t0[1].Position + new Vector2(100f, 0f))));

            int yBefore = t0[0].YellowTalentCurrency;
            sim.ApplyDamage(t0[0], t1[0], 99999f, bypassInvulnerability: true);
            Assert.IsFalse(t1[0].IsAlive);
            Assert.IsTrue(t1[1].IsAlive, "Benched ally remains alive in waiting room.");
            Assert.GreaterOrEqual(sim.Rounds.DefeatRemaining1, 0f, "Defeat timer must start when team's duelist dies.");

            StepSeconds(sim, RoundState.DefeatConfirmDuration + 0.2f);
            Assert.AreEqual(RoundEndReason.Elimination, sim.Rounds.LastEndReason);
            Assert.AreEqual(0, sim.Rounds.LastRoundWinner);
            Assert.AreEqual(yBefore + 1, t0[0].YellowTalentCurrency);
            Assert.AreEqual(0, t0[1].YellowTalentCurrency);
        }

        [Test]
        public void DuelFight_DuelistMasterSealsLocked_OwnFRAllowed_AlliedSealsRedirectFreeOneUse_And1sAllyLockout()
        {
            var sim = CreateMatchSim(3, out var t0, out var t1, out var m0, out var m1);
            // Give Duelist t0[0] Ilyasviel Master so we can verify own F (Blessing) IS allowed while Q/W/E/D are blocked!
            sim.SetMasterLoadout(m0[0], Loadouts.Ilyasviel, refill: true);
            m0[0].MasterMana = m0[0].MasterMaxMana;

            // Pre-duel state on Ally #1's Master (m0[1]): 0 mana + long normal CDs on Q/W/E/D.
            m0[1].MasterMana = 0;
            m0[1].Abilities[0].CooldownRemaining = 50f; // Q
            m0[1].Abilities[1].CooldownRemaining = 70f; // W
            m0[1].Abilities[2].CooldownRemaining = 100f; // E
            m0[1].Abilities[3].CooldownRemaining = 130f; // D

            sim.StartDuelEventRound(showBriefing: false);
            AdvanceToFight(sim, t0[0], t1[0]);
            Assert.AreEqual(t0[0].Id, sim.Rounds.Duel.Duelist0Id);

            // StartRound gave +1 mana; set m0[1] back to 0 to prove duel Q/W/E/D require 0 mana.
            m0[1].MasterMana = 0;
            float savedD = m0[1].Abilities[3].CooldownRemaining;
            Assert.Greater(savedD, 100f);

            // 1. Duelist's own Master (m0[0]): Q/W/E/D seals are locked, while F and R ARE allowed (without locking out allies)!
            Assert.IsTrue(sim.IsDuelistOwnMasterInDuel(m0[0]));
            Assert.IsTrue(sim.IsMasterAbilityLockedInDuel(m0[0], m0[0].Abilities[3]), "Duelist own Master D seal must be locked.");
            Assert.IsFalse(sim.IsMasterAbilityLockedInDuel(m0[0], m0[0].Abilities[4]), "Duelist own Master F ability must be allowed.");
            Assert.IsFalse(sim.Apply(t0[0], Order.Cast(3, Vector2.Zero).WithMaster(true)), "Duelist own Master D seal must be blocked.");
            Assert.IsTrue(sim.Apply(t0[0], Order.Cast(4, Vector2.Zero).WithMaster(true)), "Duelist own Master F must cast during duel!");
            // Own Master F must NOT trigger 1 s anti-overlap lockout on benched allies!
            Assert.AreEqual(0f, MasterCoreAbility.Of(m0[1]).DuelLockoutRemaining, 0.001f);
            Assert.AreEqual(0f, MasterCoreAbility.Of(m0[2]).DuelLockoutRemaining, 0.001f);
            StepSeconds(sim, 1.2f);
            Assert.IsNotNull(IlyasvielBlessingModifier.Of(t0[0]), "Duelist own Master F must buff the Duelist.");

            // Verify Duelist's own Master R (e.g., upgraded Len Sleep Orb R) ALSO casts and NEVER locks out allied Masters!
            sim.SetMasterLoadout(m1[0], Loadouts.Len, refill: true);
            m1[0].MasterUpgraded = true;
            m1[0].MasterMana = m1[0].MasterMaxMana;
            Assert.IsTrue(sim.Apply(t1[0], Order.Cast(4, Vector2.Zero).WithMaster(true)), "Enemy Duelist own Len F must cast.");
            Assert.AreEqual(0f, MasterCoreAbility.Of(m1[1]).DuelLockoutRemaining, 0.001f, "Duelist own Master F must not lock out allies.");
            Assert.AreEqual(0f, MasterCoreAbility.Of(m1[2]).DuelLockoutRemaining, 0.001f);
            int enemyOrbIdx = -1;
            for (int i = 0; i < m1[0].Abilities.Count; i++)
                if (m1[0].Abilities[i] is LenSleepOrb) { enemyOrbIdx = i; break; }
            Assert.GreaterOrEqual(enemyOrbIdx, 0);
            Assert.IsFalse(sim.IsMasterAbilityLockedInDuel(m1[0], m1[0].Abilities[enemyOrbIdx]), "Duelist own Master R must be allowed in Duel.");
            Assert.IsTrue(sim.Apply(t1[0], Order.Cast(enemyOrbIdx, t0[0].Position).WithMaster(true)), "Enemy Duelist own Len R must cast.");
            Assert.AreEqual(0f, MasterCoreAbility.Of(m1[1]).DuelLockoutRemaining, 0.001f, "Duelist own Master R must not lock out allies.");
            Assert.AreEqual(0f, MasterCoreAbility.Of(m1[2]).DuelLockoutRemaining, 0.001f);

            // Verify Duelist with Master Rin (Tohsaka) CANNOT use Rin's passive Zelretch's Sword during Duel!
            sim.SetMasterLoadout(m1[0], Loadouts.Rin, refill: true);
            int zelSlot = t1[0].FindItemSlot(ItemId.ZelretchSword);
            Assert.GreaterOrEqual(zelSlot, 0, "Master Rin grants Zelretch's Sword to her hero.");
            Assert.IsTrue(sim.IsItemLockedInDuel(t1[0], t1[0].Inventory[zelSlot]), "Rin's Zelretch's Sword must be locked during Duel.");
            t1[0].Abilities[0].CooldownRemaining = 10f;
            Assert.IsFalse(sim.Apply(t1[0], Order.UseItem(zelSlot)), "Duelist must NOT cast Rin's Zelretch's Sword during Duel.");
            Assert.Greater(t1[0].Abilities[0].CooldownRemaining, 9f);

            // 2. Ally #1 (t0[1]) casts D Protection with 0 mana & 130s pre-duel CD -> applies Protection to Duelist t0[0]!
            Assert.IsTrue(sim.Apply(t0[1], Order.Cast(3, Vector2.Zero).WithMaster(true)), "Ally Master D must cast free during duel.");
            Assert.IsNotNull(ProtectionModifier.Of(t0[0]), "Ally Master D must protect the Duelist.");
            Assert.IsNull(ProtectionModifier.Of(t0[1]), "Ally Master D must NOT target the benched ally.");
            Assert.AreEqual(0, m0[1].MasterMana, "Free duel seal must not change MasterMana.");
            Assert.AreEqual(savedD, m0[1].Abilities[3].CooldownRemaining, 0.01f, "Pre-duel normal CD must not be clobbered.");

            // 3. Ally #1's D is now exhausted (1 use per duel), cannot be used again.
            Assert.IsTrue(m0[1].Abilities[3].IsExhausted(sim, m0[1]));
            Assert.IsFalse(sim.Apply(t0[1], Order.Cast(3, Vector2.Zero).WithMaster(true)), "Used duel seal must not recast.");

            // 4. Anti-overlap 1 s lockout: Ally #2 (m0[2]) is locked on ALL active buttons (Q/W/E/D/F),
            //    while Ally #1 (caster), Duelist's own Master (m0[0]), and Enemy Team 1's allies are NOT locked!
            var core0 = MasterCoreAbility.Of(m0[0]);
            var core1 = MasterCoreAbility.Of(m0[1]);
            var core2 = MasterCoreAbility.Of(m0[2]);
            var enemyCore = MasterCoreAbility.Of(m1[1]);
            Assert.AreEqual(DuelState.AllyMasterLockoutDuration, core2.DuelLockoutRemaining, 0.05f);
            Assert.AreEqual(0f, core1.DuelLockoutRemaining, 0.001f);
            Assert.AreEqual(0f, core0.DuelLockoutRemaining, 0.001f);
            Assert.AreEqual(0f, enemyCore.DuelLockoutRemaining, 0.001f);

            Assert.IsFalse(sim.Apply(t0[2], Order.Cast(3, Vector2.Zero).WithMaster(true)), "Other ally D must be blocked during 1 s lockout.");
            Assert.IsFalse(sim.Apply(t0[2], Order.Cast(2, Vector2.Zero).WithMaster(true)), "Other ally E must be blocked during 1 s lockout.");
            Assert.IsFalse(sim.Apply(t0[2], Order.Cast(4, MapNavGrid.DuelArenaCenter).WithMaster(true)), "Other ally F must be blocked during 1 s lockout.");

            // Enemy ally CAN cast immediately without waiting for Team 0's lockout.
            Assert.IsTrue(sim.Apply(t1[1], Order.Cast(3, Vector2.Zero).WithMaster(true)), "Enemy ally must not be affected by Team 0 lockout.");
            Assert.IsNotNull(ProtectionModifier.Of(t1[0]));

            // Ally #1 (caster) CAN combo their own E Recovery Burst onto damaged Duelist t0[0] immediately!
            t0[0].Health = 400f;
            Assert.IsTrue(sim.Apply(t0[1], Order.Cast(2, Vector2.Zero).WithMaster(true)), "Casting ally must be able to press their own other seals.");
            Assert.Greater(t0[0].Health, 400f, "Ally Master E must heal the Duelist.");
            Assert.IsTrue(m0[1].Abilities[2].IsExhausted(sim, m0[1]));

            // 5. After 0.5 s Ally #2 is still locked; after 1.1 s Ally #2 can cast their own D seal!
            StepSeconds(sim, 0.5f);
            Assert.IsFalse(sim.Apply(t0[2], Order.Cast(3, Vector2.Zero).WithMaster(true)));
            StepSeconds(sim, 0.6f);
            Assert.AreEqual(0f, core2.DuelLockoutRemaining, 0.01f);
            Assert.IsTrue(sim.Apply(t0[2], Order.Cast(3, Vector2.Zero).WithMaster(true)), "Other ally must unlock after 1 s lockout.");
            Assert.IsNotNull(ProtectionModifier.Of(t0[0]));
            Assert.AreEqual(DuelState.AllyMasterLockoutDuration, core1.DuelLockoutRemaining, 0.05f);

            // 6. Short Teleport (W seal) from Ally #1 teleports Duelist t0[0] inside ZoneDuel and cannot escape into waiting room.
            StepSeconds(sim, 1.1f);
            var beforePos = t0[0].Position;
            Assert.IsTrue(sim.Apply(t0[1], Order.Cast(1, MapNavGrid.DuelLobby0Center).WithMaster(true)));
            Assert.Greater(Vector2.Distance(beforePos, t0[0].Position), 10f);
            if (cachedFuyukiNav != null)
                Assert.AreEqual(MapNavGrid.ZoneDuel, cachedFuyukiNav.ZoneId(t0[0].Position.X, t0[0].Position.Y),
                    "Teleport seal must never escape ZoneDuel into a waiting room.");

            // 7. End round -> normal CD preserved and duel masks cleared for Round 9.
            sim.EndRound(0, RoundEndReason.Forced);
            Assert.AreEqual(0, core1.DuelSealUsedMask);
            Assert.AreEqual(0f, core1.DuelLockoutRemaining);
            Assert.AreEqual(savedD, m0[1].Abilities[3].CooldownRemaining, 0.01f, "Normal pre-duel D CD must be preserved for Round 9.");
        }

        [Test]
        public void DuelMerchant_HorseMotivation_AndPerTeamAssassinOnceNoBuyout()
        {
            var sim = CreateMatchSim(2, out var t0, out var t1, out _, out _);
            sim.StartDuelEventRound(showBriefing: false);
            t0[0].Gold = 30000;
            t0[1].Gold = 30000;
            t1[0].Gold = 30000;
            t1[1].Gold = 30000;

            float baseStr0 = t0[0].Strength;
            float baseAgi0 = t0[0].Agility;
            float baseInt0 = t0[0].Intelligence;
            float baseMs0 = t0[0].CurrentMoveSpeed;
            float baseMs1 = t1[0].CurrentMoveSpeed;

            // 1. Horse Motivation (5 000 g, once per team).
            Assert.IsTrue(sim.BuyDuelOffer(t0[1], DuelMerchantOffer.HorseMotivation), "Team 0 must buy Horse Motivation for 5 000 g.");
            Assert.AreEqual(25000, t0[1].Gold);
            Assert.IsTrue(sim.Rounds.Duel.HasHorseBuff(0));
            Assert.IsFalse(sim.BuyDuelOffer(t0[0], DuelMerchantOffer.HorseMotivation), "Same team cannot buy Horse twice.");

            // 2. Trained Assassin: flat 5 000 g, once per team (no buyouts, no price escalation, no timer extension).
            Assert.IsFalse(sim.Rounds.Duel.HasAssassin(0));
            Assert.IsFalse(sim.Rounds.Duel.HasAssassin(1));
            Assert.IsTrue(sim.BuyDuelOffer(t0[0], DuelMerchantOffer.TrainedAssassin));
            Assert.AreEqual(25000, t0[0].Gold);
            Assert.IsTrue(sim.Rounds.Duel.HasAssassin(0));
            Assert.IsFalse(sim.BuyDuelOffer(t0[1], DuelMerchantOffer.TrainedAssassin), "Same team cannot buy Assassin twice.");

            // Move volunteers onto Entry Seals and step Selection down to 4.0 s.
            sim.Apply(t0[0], Order.Move(MapNavGrid.DuelLobby0SealCenter));
            sim.Apply(t1[0], Order.Move(MapNavGrid.DuelLobby1SealCenter));
            StepSeconds(sim, DuelState.SelectionDuration - 4.0f);
            float timerBeforeTeam1Buy = sim.Rounds.Duel.SelectionRemaining;

            // Team 1 buys its own Trained Assassin for flat 5 000 g without extending timer or cancelling Team 0's purchase.
            Assert.IsTrue(sim.BuyDuelOffer(t1[1], DuelMerchantOffer.TrainedAssassin));
            Assert.AreEqual(25000, t1[1].Gold);
            Assert.IsTrue(sim.Rounds.Duel.HasAssassin(0));
            Assert.IsTrue(sim.Rounds.Duel.HasAssassin(1));
            Assert.IsFalse(sim.BuyDuelOffer(t1[0], DuelMerchantOffer.TrainedAssassin), "Team 1 cannot buy Assassin twice.");
            Assert.AreEqual(timerBeforeTeam1Buy, sim.Rounds.Duel.SelectionRemaining, 0.01f,
                "Per-team Assassin purchase must not extend the selection timer.");

            // Finish Selection -> 5 s Intro -> Fighting!
            StepSeconds(sim, sim.Rounds.Duel.SelectionRemaining + 0.05f);
            Assert.IsTrue(sim.Rounds.Duel.IsIntro);
            // Pig Merchant is closed during Intro!
            Assert.IsFalse(sim.BuyDuelOffer(t1[0], DuelMerchantOffer.HorseMotivation));

            StepSeconds(sim, sim.Rounds.Duel.IntroRemaining + 0.05f);
            Assert.IsTrue(sim.Rounds.Duel.IsFighting);

            // Verify Team 0 duelist received Horse +15 all stats (full 60 s) AND BOTH duelists got knee-broken (-100 MS, 30 s)!
            var horseMod = DuelHorseMotivationModifier.Of(t0[0]);
            var kneeMod0 = DuelKneeBrokenModifier.Of(t0[0]);
            var kneeMod1 = DuelKneeBrokenModifier.Of(t1[0]);
            Assert.IsNotNull(horseMod, "Motivated duelist must have DuelHorseMotivationModifier.");
            Assert.AreEqual(DuelState.HorseBuffDuration, horseMod.Remaining, 0.25f);
            Assert.AreEqual(baseStr0 + 15f, t0[0].Strength, 0.01f);
            Assert.AreEqual(baseAgi0 + 15f, t0[0].Agility, 0.01f);
            Assert.AreEqual(baseInt0 + 15f, t0[0].Intelligence, 0.01f);

            Assert.IsNotNull(kneeMod0, "Team 0 duelist must be knee-broken when Team 1 bought Assassin.");
            Assert.AreEqual(DuelState.AssassinSlowDuration, kneeMod0.Remaining, 0.25f);
            Assert.AreEqual(System.MathF.Max(0f, baseMs0 - DuelState.AssassinSlowAmount), t0[0].CurrentMoveSpeed, 0.5f);

            Assert.IsNotNull(kneeMod1, "Team 1 duelist must also be knee-broken when Team 0 bought Assassin.");
            Assert.AreEqual(DuelState.AssassinSlowDuration, kneeMod1.Remaining, 0.25f);
            Assert.AreEqual(System.MathF.Max(0f, baseMs1 - DuelState.AssassinSlowAmount), t1[0].CurrentMoveSpeed, 0.5f);
        }

        [Test]
        public void DuelMerchant_TagInItem_3sAllyIntrusion_15sAllyOnlyCooldown_AndCleanupAfterRound8()
        {
            var sim = CreateMatchSim(3, out var t0, out var t1, out _, out _);
            sim.StartDuelEventRound(showBriefing: false);
            t0[0].Gold = 20000;
            t0[1].Gold = 20000;
            t0[2].Gold = 20000;
            t1[1].Gold = 20000;

            // Buy Tag-In items (7500 g each) for Duelist candidate t0[0], benched allies t0[1], t0[2], and enemy ally t1[1].
            Assert.IsTrue(sim.BuyDuelOffer(t0[0], DuelMerchantOffer.TagInItem));
            Assert.IsTrue(sim.BuyDuelOffer(t0[1], DuelMerchantOffer.TagInItem));
            Assert.IsTrue(sim.BuyDuelOffer(t0[2], DuelMerchantOffer.TagInItem));
            Assert.IsTrue(sim.BuyDuelOffer(t1[1], DuelMerchantOffer.TagInItem));
            Assert.AreEqual(12500, t0[1].Gold);

            int slot0 = t0[0].FindItemSlot(ItemId.DuelTagIn);
            int slot1 = t0[1].FindItemSlot(ItemId.DuelTagIn);
            int slot2 = t0[2].FindItemSlot(ItemId.DuelTagIn);
            int enemySlot = t1[1].FindItemSlot(ItemId.DuelTagIn);
            Assert.GreaterOrEqual(slot1, 0);

            // Blocked during Selection.
            Assert.IsFalse(sim.Apply(t0[1], Order.UseItem(slot1)), "Tag-In must be blocked during Selection.");

            AdvanceToFight(sim, t0[0], t1[0]);

            // Duelist cannot use Tag-In.
            Assert.IsFalse(sim.Apply(t0[0], Order.UseItem(slot0)), "Duelist cannot use Tag-In.");

            // Ally t0[1] uses Tag-In -> consumes item, teleports beside duelist t0[0] for 3 s, sets 15 s CD on ally t0[2] ONLY!
            Assert.IsTrue(sim.Apply(t0[1], Order.UseItem(slot1)), "Benched ally must activate Tag-In during Fighting.");
            Assert.AreEqual(-1, t0[1].FindItemSlot(ItemId.DuelTagIn), "Tag-In item must be consumed on use.");
            Assert.IsNotNull(DuelIntrusionModifier.Of(t0[1]), "Intruding ally must have 3 s DuelIntrusionModifier.");
            Assert.IsFalse(sim.IsBenchedInDuel(t0[1]), "Intruding ally must not be benched during 3 s.");
            if (cachedFuyukiNav != null)
                Assert.AreEqual(MapNavGrid.ZoneDuel, cachedFuyukiNav.ZoneId(t0[1].Position.X, t0[1].Position.Y));
            Assert.Less(Vector2.Distance(t0[1].Position, t0[0].Position), 350f, "Tag-In must teleport near team's duelist.");

            // Ally #2 (t0[2]) MUST be on 15 s cooldown, while Enemy ally (t1[1]) MUST NOT be on cooldown!
            Assert.AreEqual(DuelState.TagInTeamCooldown, t0[2].Inventory[slot2].CooldownRemaining, 0.1f);
            Assert.IsFalse(sim.Apply(t0[2], Order.UseItem(slot2)), "Allied Tag-In must be blocked by 15 s team cooldown.");
            Assert.AreEqual(0f, t1[1].Inventory[enemySlot].CooldownRemaining, 0.01f, "Enemy Tag-In must NOT receive cooldown.");
            Assert.IsTrue(sim.Apply(t1[1], Order.UseItem(enemySlot)), "Enemy ally must be able to Tag-In immediately.");

            // Intruding ally can fight (damage enemy duelist and be targeted by enemy duelist).
            Assert.IsTrue(sim.CanAffect(t0[1], t1[0]), "Intruding ally must be able to hit enemy duelist.");
            Assert.IsTrue(sim.CanAffect(t1[0], t0[1]), "Enemy duelist must be able to hit intruding ally.");

            // After 3.2 s, intruding allies snap cleanly back to their waiting rooms!
            StepSeconds(sim, DuelState.TagInDuration + 0.2f);
            Assert.IsNull(DuelIntrusionModifier.Of(t0[1]));
            Assert.IsTrue(sim.IsBenchedInDuel(t0[1]), "Returned ally must be benched again after 3 s.");
            Assert.IsTrue(DuelState.IsInTeamLobby(0, t0[1].Position));
            if (cachedFuyukiNav != null)
                Assert.AreEqual(MapNavGrid.ZoneDuelLobby0, cachedFuyukiNav.ZoneId(t0[1].Position.X, t0[1].Position.Y));

            // End Round 8 -> remaining Tag-In item on t0[2] is stripped!
            sim.EndRound(0, RoundEndReason.Forced);
            Assert.AreEqual(-1, t0[2].FindItemSlot(ItemId.DuelTagIn), "Unused Tag-In items must disappear after Round 8.");
        }

        [Test]
        public void DuelState_AndMasterDuelMasks_RoundTripThroughSnapshot()
        {
            var src = CreateMatchSim(3, out var t0, out var t1, out var m0, out _, useNav: false);
            src.StartDuelEventRound(showBriefing: false);
            t0[0].Gold = 30000;
            src.BuyDuelOffer(t0[0], DuelMerchantOffer.HorseMotivation);
            src.BuyDuelOffer(t0[0], DuelMerchantOffer.TrainedAssassin);
            src.Apply(t0[0], Order.Move(MapNavGrid.DuelLobby0SealCenter));
            StepSeconds(src, 2.5f);

            // Selection phase + Pig Merchant offers snapshot round-trip.
            var mirror = new Simulation(isAuthority: false);
            RoundTrip(src, mirror);
            Assert.AreEqual(DuelPhase.Selection, mirror.Rounds.Duel.Phase);
            Assert.AreEqual(src.Rounds.Duel.SelectionRemaining, mirror.Rounds.Duel.SelectionRemaining, 1e-4f);
            Assert.AreEqual(t0[0].Id, mirror.Rounds.Duel.Candidate0Id);
            Assert.IsTrue(mirror.Rounds.Duel.HorseBuff0);
            Assert.IsTrue(mirror.Rounds.Duel.AssassinBought0);
            Assert.IsFalse(mirror.Rounds.Duel.AssassinBought1);

            // Intro phase snapshot round-trip.
            StepSeconds(src, src.Rounds.Duel.SelectionRemaining + 0.05f);
            StepSeconds(src, 1.0f);
            RoundTrip(src, mirror);
            Assert.AreEqual(DuelPhase.Intro, mirror.Rounds.Duel.Phase);
            Assert.AreEqual(src.Rounds.Duel.IntroRemaining, mirror.Rounds.Duel.IntroRemaining, 1e-4f);

            // Fighting phase + used seal mask + 1 s ally lockout round-trip.
            StepSeconds(src, src.Rounds.Duel.IntroRemaining + 0.05f);
            Assert.IsTrue(src.Rounds.Duel.IsFighting);
            Assert.IsTrue(src.Apply(t0[1], Order.Cast(3, Vector2.Zero).WithMaster(true)));
            StepSeconds(src, 0.25f);

            RoundTrip(src, mirror);
            Assert.AreEqual(DuelPhase.Fighting, mirror.Rounds.Duel.Phase);
            Assert.AreEqual(src.Rounds.Duel.Duelist0Id, mirror.Rounds.Duel.Duelist0Id);
            Assert.AreEqual(src.Rounds.Duel.Duelist1Id, mirror.Rounds.Duel.Duelist1Id);
            var mirrorM1 = MasterCoreAbility.Of(mirror.GetUnit(m0[1].Id));
            var mirrorM2 = MasterCoreAbility.Of(mirror.GetUnit(m0[2].Id));
            Assert.AreEqual(MasterCoreAbility.Of(m0[1]).DuelSealUsedMask, mirrorM1.DuelSealUsedMask);
            Assert.AreEqual(MasterCoreAbility.Of(m0[2]).DuelLockoutRemaining, mirrorM2.DuelLockoutRemaining, 1e-4f);
        }

        [Test]
        public void DuelFight_LenSleepOrbWorks_ButLenSnowstormRRIsBlockedInDuel()
        {
            var sim = CreateMatchSim(2, out var t0, out var t1, out var m0, out _);
            sim.SetMasterLoadout(m0[1], Loadouts.Len, refill: true);
            m0[1].MasterUpgraded = true;
            m0[1].MasterMana = m0[1].MasterMaxMana;

            sim.StartDuelEventRound(showBriefing: false);
            AdvanceToFight(sim, t0[0], t1[0]);

            // Bring duelists within LenSleepOrb / LenSnowstorm cast range (1000 u).
            t0[0].Position = MapNavGrid.DuelArenaCenter + new Vector2(-300f, 0f);
            t1[0].Position = MapNavGrid.DuelArenaCenter + new Vector2(300f, 0f);

            // Summon allied Len cat in front of Duelist t0[0], fire Sleep Orb (R1) at enemy Duelist t1[0].
            Assert.IsTrue(sim.Apply(t0[1], Order.Cast(4, Vector2.Zero).WithMaster(true)), "Allied Len F must summon cat near Duelist.");
            var orb = LenSleepOrb.Of(m0[1]);
            Assert.IsNotNull(orb);
            int orbIdx = -1;
            for (int i = 0; i < m0[1].Abilities.Count; i++)
                if (m0[1].Abilities[i] == orb) { orbIdx = i; break; }
            Assert.GreaterOrEqual(orbIdx, 0);
            Assert.IsTrue(sim.Apply(t0[1], Order.Cast(orbIdx, t1[0].Position).WithMaster(true)), "Allied Len R1 Sleep Orb must work in Duel.");
            StepSeconds(sim, 2.0f);
            Assert.IsNotNull(LenSleepMarkModifier.Of(t1[0], m0[1]), "Sleep orb must mark enemy Duelist.");

            // R2 LenSnowstorm MUST NOT activate during Duel (ActiveForm stays LenSleepOrb and ExtraCanCast returns false)!
            Assert.AreSame(orb, sim.ActiveForm(m0[1], orbIdx), "Len R must NOT flip to Snowstorm R2 during Duel.");
            Assert.IsFalse(orb.Storm.CanUseInCurrentState(sim, m0[1]), "LenSnowstorm must be blocked during Duel.");
            Assert.IsFalse(orb.Storm.StormActive);

            // Allied Len's R sight debuff MUST target Team 0's Duelist t0[0] (NOT benched ally t0[1]),
            // cutting enemy Duelist t1[0]'s personal sight of t0[0] by 75% (1800 -> 450 u)!
            var sightDebuff = LenSleepSightModifier.Of(t1[0], m0[1]);
            Assert.IsNotNull(sightDebuff, "Allied Len R1 must apply LenSleepSightModifier to enemy Duelist.");
            Assert.AreEqual(t0[0].Id, sightDebuff.HiddenHeroId, "Allied Len R1 sight debuff must hide Team 0's Duelist, not the benched ally.");
            t0[0].Position = MapNavGrid.DuelArenaCenter + new Vector2(-350f, 0f);
            t1[0].Position = MapNavGrid.DuelArenaCenter + new Vector2(350f, 0f); // 700 u > 450 u reduced sight
            Assert.IsFalse(sim.IsVisibleTo(t0[0], t1[0]), "Enemy Duelist must NOT see Team 0's Duelist at 700 u under allied Len R sight cut.");
            t1[0].Position = MapNavGrid.DuelArenaCenter + new Vector2(50f, 0f); // 400 u < 450 u reduced sight
            Assert.IsTrue(sim.IsVisibleTo(t0[0], t1[0]), "Enemy Duelist must see Team 0's Duelist within 450 u.");
            if (cachedFuyukiNav != null)
            {
                Assert.AreEqual(MapNavGrid.ZoneDuel, cachedFuyukiNav.ZoneId(t0[0].Position.X, t0[0].Position.Y));
                Assert.AreEqual(MapNavGrid.ZoneDuel, cachedFuyukiNav.ZoneId(t1[0].Position.X, t1[0].Position.Y));
            }
        }

        [Test]
        public void DuelFight_ComboGBlockedForDuelistsAndTagInAllies_RestoredNextNormalRound()
        {
            var sim = CreateMatchSim(2, out var t0, out var t1, out _, out _);
            sim.SetHeroLoadout(t0[0], Loadouts.Hei, refill: true);
            sim.SetHeroLoadout(t0[1], Loadouts.Ikki, refill: true);
            sim.SetHeroLoadout(t1[0], Loadouts.Vespa, refill: true);
            t0[0].Gold = 50000;
            t0[1].Gold = 50000;
            t1[0].Gold = 50000;
            sim.BuyHeroRelic(t0[0]);
            sim.BuyHeroRelic(t0[1]);
            sim.BuyHeroRelic(t1[0]);

            sim.StartDuelEventRound(showBriefing: false);
            Assert.IsTrue(sim.BuyDuelOffer(t0[1], DuelMerchantOffer.TagInItem));
            int tagSlot = t0[1].FindItemSlot(ItemId.DuelTagIn);
            Assert.GreaterOrEqual(tagSlot, 0);

            AdvanceToFight(sim, t0[0], t1[0]);

            // Find G combo indices generically via Ability.IsCombo.
            int heiComboIdx = -1;
            for (int i = 0; i < t0[0].Abilities.Count; i++)
                if (t0[0].Abilities[i].IsCombo) { heiComboIdx = i; break; }
            int ikkiComboIdx = -1;
            for (int i = 0; i < t0[1].Abilities.Count; i++)
                if (t0[1].Abilities[i].IsCombo) { ikkiComboIdx = i; break; }
            int vespaComboIdx = -1;
            for (int i = 0; i < t1[0].Abilities.Count; i++)
                if (t1[0].Abilities[i].IsCombo) { vespaComboIdx = i; break; }
            Assert.GreaterOrEqual(heiComboIdx, 0);
            Assert.GreaterOrEqual(ikkiComboIdx, 0);
            Assert.GreaterOrEqual(vespaComboIdx, 0);

            // 1. Duelists CANNOT cast their G combo during Duel Fighting (neither Hei G nor standard G combos like Vespa G)!
            Assert.IsTrue(sim.IsAbilityBlockedInDuel(t0[0], t0[0].Abilities[heiComboIdx]));
            Assert.IsFalse(t0[0].Abilities[heiComboIdx].CanUseInCurrentState(sim, t0[0]), "Duelist Hei G must report unusable in Duel.");
            Assert.IsFalse(sim.Apply(t0[0], Order.Cast(heiComboIdx, t0[0].Position)), "Duelist Hei G must be rejected during Duel.");

            Assert.IsTrue(sim.IsAbilityBlockedInDuel(t1[0], t1[0].Abilities[vespaComboIdx]));
            Assert.IsFalse(t1[0].Abilities[vespaComboIdx].CanUseInCurrentState(sim, t1[0]), "Duelist Vespa G must report unusable in Duel.");
            Assert.IsFalse(sim.Apply(t1[0], Order.Cast(vespaComboIdx, t0[0].Position)), "Duelist Vespa G must be rejected during Duel.");

            // 2. Ally Ikki uses Tag-In -> enters arena for 3 s -> also CANNOT cast their G combo!
            Assert.IsTrue(sim.Apply(t0[1], Order.UseItem(tagSlot)));
            Assert.IsNotNull(DuelIntrusionModifier.Of(t0[1]));
            Assert.IsTrue(sim.IsAbilityBlockedInDuel(t0[1], t0[1].Abilities[ikkiComboIdx]));
            Assert.IsFalse(t0[1].Abilities[ikkiComboIdx].CanUseInCurrentState(sim, t0[1]), "Tag-In ally G must report unusable.");
            Assert.IsFalse(sim.Apply(t0[1], Order.Cast(ikkiComboIdx, t0[1].Position)), "Tag-In ally G cast must be rejected.");

            // 3. After Duel ends and next normal round starts, G combo is allowed again!
            sim.ApplyDamage(t0[0], t1[0], 99999f, bypassInvulnerability: true);
            StepSeconds(sim, RoundState.DefeatConfirmDuration + 0.2f);
            if (!sim.Rounds.Active) sim.StartRound();
            Assert.IsFalse(sim.Rounds.Duel.IsActive);
            Assert.IsFalse(sim.IsAbilityBlockedInDuel(t0[0], t0[0].Abilities[heiComboIdx]));
            Assert.IsTrue(t0[0].Abilities[heiComboIdx].CanUseInCurrentState(sim, t0[0]), "Hei G must work again in normal round Buy Phase.");
            Assert.IsTrue(sim.Apply(t0[0], Order.Cast(heiComboIdx, t0[0].Position)), "Hei G must cast cleanly after Duel ends.");
        }

        [Test]
        public void DuelFight_BenchedHeroesImmuneToProjectilesAndBillyFogVision_AndZenitsuGStaysInDuelEllipse()
        {
            var sim = CreateMatchSim(2, out var t0, out var t1, out _, out _);
            sim.SetHeroLoadout(t0[0], Loadouts.Vespa, refill: true);
            sim.SetHeroLoadout(t1[0], Loadouts.Zenitsu, refill: true);
            sim.SetHeroLoadout(t0[1], Loadouts.Billy, refill: true);

            sim.StartDuelEventRound(showBriefing: false);
            AdvanceToFight(sim, t0[0], t1[0]);

            // Move Team 0 Vespa right to the east edge of ZoneDuel (2368 u from Team 1's benched hero in Lobby 1)
            // and launch a 3000 u harpoon projectile straight toward benched t1[1]!
            t0[0].Position = new Vector2(MapNavGrid.DuelArenaCenter.X + MapNavGrid.DuelArenaWalkRadiusX - 150f, MapNavGrid.DuelArenaCenter.Y);
            t1[1].Position = new Vector2(MapNavGrid.DuelLobby1Center.X - MapNavGrid.DuelLobbyHalfSize + 150f, MapNavGrid.DuelArenaCenter.Y);
            float benchedHpBefore = t1[1].Health;
            var dir = Vector2.Normalize(t1[1].Position - t0[0].Position);
            sim.LaunchProjectile(t0[0], t0[0].Abilities[0], dir, 2400f, 3000f, 2f, ProjectileParams.Linear(80f, 3, destroyOnHit: true));
            StepSeconds(sim, 2.0f);
            Assert.AreEqual(MapNavGrid.ZoneDuel, cachedFuyukiNav.ZoneId(t0[0].Position.X, t0[0].Position.Y),
                "Arena hero must stay inside ZoneDuel.");
            Assert.AreEqual(benchedHpBefore, t1[1].Health, 1e-3f, "Benched hero must not be hit by arena projectiles.");

            // Zenitsu G-Q diagonal route in Duel must clip strictly inside the ZoneDuel ellipse (never corner void)!
            Assert.IsTrue(ZenitsuCombo.CalculateRouteForArena(sim, t1[0].Position, MapNavGrid.DuelArenaCenter, 0.78f, out var from, out var to));
            Assert.AreEqual(MapNavGrid.ZoneDuel, cachedFuyukiNav.ZoneId(from.X, from.Y), "Zenitsu G route start must lie inside elliptical ZoneDuel.");
            Assert.AreEqual(MapNavGrid.ZoneDuel, cachedFuyukiNav.ZoneId(to.X, to.Y), "Zenitsu G route end must lie inside elliptical ZoneDuel.");
        }

        [Test]
        public void DuelDirectBlackMarket_KiritsuguOnlyInSelection_FullPurpleAndRedTiers_ClosedDuringFight()
        {
            var sim = CreateMatchSim(2, out var t0, out var t1, out var m0, out var m1, useNav: false);
            // t0[0] has Master Rin (NO Duel Black Market access); t0[1] has Master Kiritsugu (access during Selection).
            sim.SetMasterLoadout(m0[0], Loadouts.Rin, refill: true);
            sim.SetMasterLoadout(m0[1], Loadouts.Kiritsugu, refill: true);
            m0[1].MasterUpgraded = false;

            sim.StartDuelEventRound(showBriefing: false);

            // Normal Black Market auction must NOT collide during Duel.
            Assert.IsFalse(sim.Rounds.BlackMarket.Open, "Normal BM auction must stay closed during Duel.");
            Assert.IsFalse(sim.IsDuelDirectBlackMarketOpen(t0[0]), "Non-Kiritsugu hero must NOT access Duel Black Market.");
            Assert.IsTrue(sim.IsDuelDirectBlackMarketOpen(t0[1]), "Kiritsugu hero in Selection must access Direct Black Market.");

            t0[0].Gold = 80000;
            t0[1].Gold = 80000;
            Assert.IsFalse(sim.BuyDuelBlackMarketItem(t0[0], ItemId.Squash), "Non-Kiritsugu cannot buy from Duel Black Market.");

            // Entire Black Market pool including all Purple (Contract, BlackMarketGuard, etc.) and Red (Strashilka, BigBob) tiers MUST be available!
            int expectedCatalogCount = 0;
            for (int t = 0; t < BlackMarketState.TierDefinitions.Count; t++)
                expectedCatalogCount += BlackMarketState.TierDefinitions[t].Items.Count;
            Assert.AreEqual(expectedCatalogCount, BlackMarketState.DuelDirectCatalog.Count);

            Assert.IsTrue(BlackMarketState.TryGetDuelDirectTier(ItemId.Strashilka, out var strashTier) && strashTier.Tier == BlackMarketTier.Red);
            Assert.IsTrue(BlackMarketState.TryGetDuelDirectTier(ItemId.BigBob, out var bobTier) && bobTier.Tier == BlackMarketTier.Red);
            Assert.IsTrue(BlackMarketState.TryGetDuelDirectTier(ItemId.Contract, out var contractTier) && contractTier.Tier == BlackMarketTier.Purple);
            Assert.IsTrue(BlackMarketState.TryGetDuelDirectTier(ItemId.BlackMarketGuard, out var guardTier) && guardTier.Tier == BlackMarketTier.Purple);

            int gold = t0[1].Gold;
            Assert.IsTrue(sim.BuyDuelBlackMarketItem(t0[1], ItemId.Strashilka), "Red tier Strashilka must be purchasable.");
            gold -= BlackMarketState.DuelDirectPrice(ItemId.Strashilka);
            Assert.AreEqual(gold, t0[1].Gold);
            Assert.GreaterOrEqual(t0[1].FindItemSlot(ItemId.Strashilka), 0);

            Assert.IsTrue(sim.BuyDuelBlackMarketItem(t0[1], ItemId.BigBob), "Red tier BigBob must be purchasable.");
            gold -= BlackMarketState.DuelDirectPrice(ItemId.BigBob);
            Assert.AreEqual(gold, t0[1].Gold);
            Assert.GreaterOrEqual(t0[1].FindItemSlot(ItemId.BigBob), 0);

            Assert.IsTrue(sim.BuyDuelBlackMarketItem(t0[1], ItemId.Contract), "Purple tier Contract must be purchasable.");
            gold -= BlackMarketState.DuelDirectPrice(ItemId.Contract);
            Assert.AreEqual(gold, t0[1].Gold);
            Assert.GreaterOrEqual(t0[1].FindItemSlot(ItemId.Contract), 0);

            Assert.IsFalse(t0[1].HasBlackMarketGuard);
            Assert.IsTrue(sim.BuyDuelBlackMarketItem(t0[1], ItemId.BlackMarketGuard), "Purple tier BlackMarketGuard must be purchasable.");
            gold -= BlackMarketState.DuelDirectPrice(ItemId.BlackMarketGuard);
            Assert.AreEqual(gold, t0[1].Gold);
            Assert.IsTrue(t0[1].HasBlackMarketGuard, "Buying BlackMarketGuard in Duel Direct shop must grant permanent modifier.");
            Assert.AreEqual(-1, t0[1].FindItemSlot(ItemId.BlackMarketGuard), "BlackMarketGuard must not occupy an inventory slot.");
            Assert.IsFalse(sim.BuyDuelBlackMarketItem(t0[1], ItemId.BlackMarketGuard), "BlackMarketGuard cannot be purchased twice.");

            // Purple item (Squash = 5000 base): full normal price (NO 50% discount)!
            int squashPrice = BlackMarketState.DuelDirectPrice(ItemId.Squash);
            Assert.AreEqual(5000, squashPrice);
            Assert.IsTrue(sim.BuyDuelBlackMarketItem(t0[1], ItemId.Squash));
            gold -= squashPrice;
            Assert.AreEqual(gold, t0[1].Gold);
            Assert.GreaterOrEqual(t0[1].FindItemSlot(ItemId.Squash), 0);

            // Once Selection ends (Intro & Fighting), Direct Black Market MUST close for EVERYONE (even benched Kiritsugu & UniversalShop)!
            sim.Rounds.UniversalShop = true;
            StepSeconds(sim, sim.Rounds.Duel.SelectionRemaining + 0.05f);
            Assert.IsTrue(sim.Rounds.Duel.IsIntro);
            Assert.IsFalse(sim.IsDuelDirectBlackMarketOpen(t0[1]), "Duel Black Market must close during Intro.");
            Assert.IsFalse(sim.BuyDuelBlackMarketItem(t0[1], ItemId.BlinkDagger));

            StepSeconds(sim, sim.Rounds.Duel.IntroRemaining + 0.05f);
            Assert.IsTrue(sim.Rounds.Duel.IsFighting);
            Assert.IsFalse(sim.IsDuelDirectBlackMarketOpen(t0[1]), "Duel Black Market must stay closed during Fighting even in UniversalShop.");
            Assert.IsFalse(sim.BuyDuelBlackMarketItem(t0[1], ItemId.BlinkDagger));
        }

        [Test]
        public void EventBriefing_HumanMask_DisconnectAutoUnblock_SkipTimer_AndSnapshotRoundTrip()
        {
            var src = CreateMatchSim(2, out var t0, out var t1, out _, out _, useNav: false);
            ulong twoHumans = (1UL << t0[0].Id) | (1UL << t1[0].Id);
            src.RequiredHumanHeroMask = twoHumans;

            src.StartDuelEventRound(showBriefing: true);
            Assert.IsTrue(src.IsEventBriefingPaused);
            Assert.AreEqual(twoHumans, src.Rounds.EventBriefing.RequiredMask, "Only connected human heroes should be required to confirm.");
            Assert.AreEqual(2, src.Rounds.EventBriefing.RequiredCount);
            Assert.AreEqual(0, src.Rounds.EventBriefing.AcknowledgedCount);

            // Snapshot sync while briefing pause is open.
            var mirror = new Simulation(isAuthority: false);
            RoundTrip(src, mirror);
            Assert.IsTrue(mirror.IsEventBriefingPaused);
            Assert.AreEqual(RoundEventId.Round8Duel, mirror.Rounds.EventBriefing.EventId);
            Assert.AreEqual(twoHumans, mirror.Rounds.EventBriefing.RequiredMask);
            Assert.AreEqual(0UL, mirror.Rounds.EventBriefing.AcknowledgedMask);
            Assert.AreEqual(src.Rounds.EventBriefing.OpenSeq, mirror.Rounds.EventBriefing.OpenSeq);

            // First human confirms; bot confirmation is ignored; still paused waiting for second human.
            Assert.IsTrue(src.AcknowledgeEventBriefing(t0[0]));
            Assert.IsFalse(src.AcknowledgeEventBriefing(t0[1]), "Bot not in RequiredMask must not change briefing state.");
            Assert.IsTrue(src.IsEventBriefingPaused);
            RoundTrip(src, mirror);
            Assert.IsTrue(mirror.Rounds.EventBriefing.HasAcknowledged(t0[0].Id));
            Assert.IsFalse(mirror.Rounds.EventBriefing.HasAcknowledged(t1[0].Id));

            // Second human disconnects -> SyncEventBriefingRequiredMask removes their bit and immediately lifts the pause.
            Assert.IsTrue(src.SyncEventBriefingRequiredMask(1UL << t0[0].Id));
            Assert.IsFalse(src.IsEventBriefingPaused, "Disconnecting the last unconfirmed player must unblock briefing pause.");
            RoundTrip(src, mirror);
            Assert.IsFalse(mirror.IsEventBriefingPaused);

            // F10 SkipDuelEventTimer steps cleanly through Briefing -> Selection -> Intro -> Fight -> Capture Zone open.
            src.StartDuelEventRound(showBriefing: true);
            Assert.IsTrue(src.IsEventBriefingPaused);
            Assert.IsTrue(src.SkipDuelEventTimer());
            Assert.IsFalse(src.IsEventBriefingPaused);
            Assert.IsTrue(src.Rounds.Duel.IsSelection);
            Assert.IsTrue(src.SkipDuelEventTimer());
            Assert.IsTrue(src.Rounds.Duel.IsIntro);
            Assert.IsTrue(src.SkipDuelEventTimer());
            Assert.IsTrue(src.Rounds.Duel.IsFighting);
            Assert.Greater(src.Rounds.ZoneActivationRemaining, 0f);
            Assert.IsTrue(src.SkipDuelEventTimer());
            Assert.AreEqual(0f, src.Rounds.ZoneActivationRemaining, 1e-4f);
        }

        [Test]
        public void DuelEvent_RepeatsOnRound16()
        {
            var sim = CreateMatchSim(2, out var t0, out var t1, out _, out _, useNav: false);
            // Jump directly into Round 15 end -> Round 16 should trigger the Duel Event identically to Round 8!
            sim.Rounds.RoundNumber = 15;
            sim.EndRound(0, RoundEndReason.Forced);
            sim.Step();

            Assert.AreEqual(DuelState.RepeatEventRound, sim.Rounds.RoundNumber);
            Assert.IsTrue(sim.Rounds.Duel.IsSelection, "Round 16 must trigger Duel Selection.");
            Assert.IsTrue(sim.Rounds.EventBriefing.IsActive, "Round 16 must open Event Briefing.");
            Assert.AreEqual(RoundEventId.Round8Duel, sim.Rounds.EventBriefing.EventId);
        }

        [Test]
        public void DuelMerchant_HorseDisrespect_AndAssassinUndispellableVision()
        {
            var sim = CreateMatchSim(2, out var t0, out var t1, out _, out _, useNav: false);
            sim.StartDuelEventRound(showBriefing: false);
            t0[0].Gold = 30000;
            t1[0].Gold = 30000;

            float baseStr1 = t1[0].Strength;
            float baseAgi1 = t1[0].Agility;
            float baseInt1 = t1[0].Intelligence;

            // Team 0 buys Horse Disrespect (5 000 g, once per team) AND Trained Assassin (5 000 g).
            Assert.IsTrue(sim.BuyDuelOffer(t0[0], DuelMerchantOffer.HorseDisrespect));
            Assert.AreEqual(25000, t0[0].Gold);
            Assert.IsTrue(sim.Rounds.Duel.HasHorseDisrespect(0));
            Assert.IsFalse(sim.BuyDuelOffer(t0[1], DuelMerchantOffer.HorseDisrespect), "Same team cannot buy Disrespect twice.");
            Assert.IsTrue(sim.BuyDuelOffer(t0[0], DuelMerchantOffer.TrainedAssassin));

            AdvanceToFight(sim, t0[0], t1[0]);

            // Enemy Duelist t1[0] must have -15 all stats AND knee-broken (-100 MS).
            var disMod = DuelHorseDisrespectModifier.Of(t1[0]);
            var kneeMod = DuelKneeBrokenModifier.Of(t1[0]);
            Assert.IsNotNull(disMod, "Enemy duelist must receive DuelHorseDisrespectModifier.");
            Assert.AreEqual(DuelState.HorseBuffDuration, disMod.Remaining, 0.25f);
            Assert.AreEqual(System.MathF.Max(0f, baseStr1 - 15f), t1[0].Strength, 0.01f);
            Assert.AreEqual(System.MathF.Max(0f, baseAgi1 - 15f), t1[0].Agility, 0.01f);
            Assert.AreEqual(System.MathF.Max(0f, baseInt1 - 15f), t1[0].Intelligence, 0.01f);

            Assert.IsNotNull(kneeMod, "Enemy duelist must receive DuelKneeBrokenModifier.");
            Assert.IsTrue(sim.HasModifierFogReveal(t1[0], viewerTeam: 0), "Assassin debuff must grant fog vision to enemy team.");
            Assert.IsTrue(sim.HasModifierTrueSightReveal(t1[0], viewerTeam: 0), "Assassin debuff must grant true sight to enemy team.");
            Assert.IsFalse(sim.HasModifierFogReveal(t1[0], viewerTeam: 1));

            // Both basic and strong dispels MUST NOT remove either debuff!
            sim.Dispel(t1[0], strong: false, buffs: true, debuffs: true);
            sim.Dispel(t1[0], strong: true, buffs: true, debuffs: true);
            Assert.IsNotNull(DuelKneeBrokenModifier.Of(t1[0]), "Assassin debuff must be undispellable.");
            Assert.IsNotNull(DuelHorseDisrespectModifier.Of(t1[0]), "Disrespect debuff must be undispellable.");
        }

        [Test]
        public void DuelMerchant_SquashRain_AndSquashSquad_TeamLimits_NoFriendlyFire_AndCleanup()
        {
            var sim = CreateMatchSim(2, out var t0, out var t1, out _, out _);
            sim.StartDuelEventRound(showBriefing: false);
            t0[0].Gold = 60000;
            t0[1].Gold = 60000;
            t1[0].Gold = 60000;

            // 1. Squash Rain: 8 500 g, max 1 per team (both teams can buy 1), non-overlapping.
            Assert.AreEqual(8500, DuelState.SquashRainCost);
            Assert.AreEqual(0.36f, DuelState.SquashRainSpawnInterval, 1e-4f);
            Assert.IsTrue(sim.BuyDuelOffer(t0[1], DuelMerchantOffer.SquashRain));
            Assert.AreEqual(51500, t0[1].Gold);
            Assert.IsFalse(sim.BuyDuelOffer(t0[0], DuelMerchantOffer.SquashRain), "Team 0 cannot buy Squash Rain twice.");
            Assert.IsTrue(sim.BuyDuelOffer(t1[0], DuelMerchantOffer.SquashRain), "Enemy Team 1 must be able to buy its own Squash Rain.");

            // 2. Squash Squad: 10 000 g, max 1 per team, passive team buff (no item in inventory, auto-spawns at duel start!).
            Assert.IsTrue(sim.BuyDuelOffer(t0[0], DuelMerchantOffer.SquashSquad));
            Assert.AreEqual(50000, t0[0].Gold);
            Assert.AreEqual(-1, t0[0].FindItemSlot(ItemId.DuelSquashSquad), "Squash Squad is an auto-buff, not an inventory item.");
            Assert.IsFalse(sim.BuyDuelOffer(t0[1], DuelMerchantOffer.SquashSquad), "Team 0 cannot buy Squash Squad twice.");
            Assert.IsTrue(sim.BuyDuelOffer(t1[0], DuelMerchantOffer.SquashSquad), "Enemy Team 1 must be able to buy its own Squash Squad.");

            int rainSlot0 = t0[1].FindItemSlot(ItemId.DuelSquashRain);
            Assert.GreaterOrEqual(rainSlot0, 0);

            // Blocked during Selection.
            Assert.IsFalse(sim.Apply(t0[1], Order.UseItem(rainSlot0)));

            AdvanceToFight(sim, t0[0], t1[0]);

            // Squash Squad auto-spawned 8 allied Squashes for Team 0 (and 8 for Team 1) around capture zone for 30 s right at fight start!
            int armedSquadCount0 = 0, armedSquadCount1 = 0;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.Loadout == Loadouts.Squash && u.IsAlive && SquashAbility.Of(u) is SquashAbility sq
                    && sq.Stage == SquashStage.Armed && !sq.FallingFromSky)
                {
                    if (u.Team == 0) armedSquadCount0++;
                    else if (u.Team == 1) armedSquadCount1++;
                    Assert.AreEqual(DuelState.SquashSquadDuration, sq.LifetimeRemaining, 0.35f);
                }
            }
            Assert.AreEqual(DuelState.SquashSquadCount, armedSquadCount0, "Team 0 Squash Squad must auto-spawn 8 allied squashes at duel start.");
            Assert.AreEqual(DuelState.SquashSquadCount, armedSquadCount1, "Team 1 Squash Squad must auto-spawn 8 allied squashes at duel start.");

            // Benched ally t0[1] pops Squash Rain -> immediate sky-falling squash (no Armed phase) for 15 s!
            float allyHpBefore = t0[0].Health;
            Assert.IsTrue(sim.Apply(t0[1], Order.UseItem(rainSlot0)), "Benched ally must activate Squash Rain during Fighting.");
            Assert.AreEqual(-1, t0[1].FindItemSlot(ItemId.DuelSquashRain), "Squash Rain must be consumed.");
            Assert.AreEqual(DuelState.SquashRainDuration, sim.Rounds.Duel.SquashRainRemaining0, 0.1f);

            int fallingSkyCount = 0;
            Unit firstSkySquash = null;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.Loadout == Loadouts.Squash && u.IsAlive && SquashAbility.Of(u) is SquashAbility sq && sq.FallingFromSky)
                {
                    fallingSkyCount++;
                    firstSkySquash = u;
                    Assert.AreEqual(SquashStage.Falling, sq.Stage, "Sky squash must start immediately in Falling stage (no Armed wait).");
                }
            }
            Assert.GreaterOrEqual(fallingSkyCount, 1, "Activating Squash Rain must spawn an immediate falling sky squash.");

            // Place allied duelist directly under the falling allied squash -> MUST NOT take friendly-fire damage!
            t0[0].Position = firstSkySquash.Position;
            StepSeconds(sim, DuelState.SquashRainFallDuration + 0.1f);
            Assert.AreEqual(allyHpBefore, t0[0].Health, 0.01f, "Allied Squash Rain must NEVER damage teammates.");

            // Verify multiple sky squashes are active at once and keep clean non-overlapping separation.
            var activeSkyPositions = new System.Collections.Generic.List<Vector2>();
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.Loadout == Loadouts.Squash && u.IsAlive && SquashAbility.Of(u)?.FallingFromSky == true)
                    activeSkyPositions.Add(u.Position);
            }
            Assert.GreaterOrEqual(activeSkyPositions.Count, 2, "Squash Rain (0.36 s interval) must keep multiple sky squashes falling simultaneously.");
            for (int a = 0; a < activeSkyPositions.Count; a++)
                for (int b = a + 1; b < activeSkyPositions.Count; b++)
                    Assert.GreaterOrEqual(Vector2.Distance(activeSkyPositions[a], activeSkyPositions[b]),
                        DuelState.SquashRainMinSeparation - 2f,
                        "Sky squashes in Squash Rain must not overlap one another.");

            // Round end strips remaining enemy Duel items cleanly!
            sim.EndRound(0, RoundEndReason.Forced);
            Assert.AreEqual(-1, t1[0].FindItemSlot(ItemId.DuelSquashRain));
        }

        [Test]
        public void DuelMerchant_Betting_Payout2x_DrawRefund_AndSnapshotRoundTrip()
        {
            var src = CreateMatchSim(2, out var t0, out var t1, out _, out _, useNav: false);
            src.StartDuelEventRound(showBriefing: false);
            t0[0].Gold = 10000;
            t0[1].Gold = 10000;
            t1[0].Gold = 10000;

            // Place & top up bet on Blue (Team 0), reject switching sides; Team 1 bets on Red (Team 1).
            Assert.IsTrue(src.PlaceDuelBet(t0[0], targetTeam: 0, amount: 2000));
            Assert.IsTrue(src.PlaceDuelBet(t0[0], targetTeam: 0, amount: 1000), "Topping up same side must succeed.");
            Assert.IsFalse(src.PlaceDuelBet(t0[0], targetTeam: 1, amount: 500), "Switching bet side after placing must be blocked.");
            Assert.IsTrue(src.PlaceDuelBet(t1[0], targetTeam: 1, amount: 4000));
            Assert.AreEqual(7000, t0[0].Gold);
            Assert.AreEqual(6000, t1[0].Gold);
            Assert.AreEqual(3000, src.Rounds.Duel.TotalBetOnTeam(0));
            Assert.AreEqual(4000, src.Rounds.Duel.TotalBetOnTeam(1));

            // Verify bets + new offer flags round-trip through Snapshot!
            t0[1].Gold = 60000;
            Assert.IsTrue(src.BuyDuelOffer(t0[1], DuelMerchantOffer.HorseDisrespect));
            Assert.IsTrue(src.BuyDuelOffer(t0[1], DuelMerchantOffer.SquashRain));
            Assert.IsTrue(src.BuyDuelOffer(t0[1], DuelMerchantOffer.SquashSquad));
            var mirror = new Simulation(isAuthority: false);
            RoundTrip(src, mirror);
            Assert.IsTrue(mirror.Rounds.Duel.HorseDisrespect0);
            Assert.IsTrue(mirror.Rounds.Duel.SquashRainBought0);
            Assert.IsTrue(mirror.Rounds.Duel.SquashSquadBought0);
            Assert.IsTrue(mirror.Rounds.Duel.TryGetBet(t0[0].Id, out sbyte mTeam, out int mAmt));
            Assert.AreEqual(0, mTeam);
            Assert.AreEqual(3000, mAmt);
            Assert.AreEqual(4000, mirror.Rounds.Duel.TotalBetOnTeam(1));

            // Advance to Fight -> betting is now closed.
            AdvanceToFight(src, t0[0], t1[0]);
            Assert.IsFalse(src.PlaceDuelBet(t0[1], targetTeam: 0, amount: 500), "Betting must close after Selection.");

            // Blue (Team 0) wins -> t0[0] receives 2× bet payout + round win bonus; t1[0] gets 0 payout!
            int gold0BeforeEnd = t0[0].Gold;
            int gold1BeforeEnd = t1[0].Gold;
            src.EndRound(0, RoundEndReason.Elimination);
            // Note: EndRound grants RoundWinGold to the winning team immediately, while base RoundGold arrives on StartRound.
            Assert.AreEqual(
                gold0BeforeEnd + 3000 * DuelState.BetPayoutMultiplier + src.ComputeGoldGain(t0[0], RoundState.RoundWinGold),
                t0[0].Gold,
                "Winning bettor must receive 2× payout plus RoundWinGold.");
            Assert.AreEqual(gold1BeforeEnd, t1[0].Gold, "Losing bettor must not get stake refunded or win gold.");
            Assert.AreEqual(0, src.Rounds.Duel.Bets.Count, "Bets must clear after round end.");

            // Draw scenario: refund 1× original stake!
            src.StartDuelEventRound(showBriefing: false);
            t0[0].Gold = 5000;
            Assert.IsTrue(src.PlaceDuelBet(t0[0], targetTeam: 0, amount: 2500));
            Assert.AreEqual(2500, t0[0].Gold);
            AdvanceToFight(src, t0[0], t1[0]);
            src.EndRound(-1, RoundEndReason.Forced);
            Assert.AreEqual(5000, t0[0].Gold, "Draw must refund 100% of staked gold.");
        }

        [Test]
        public void DuelMerchant_TomatoPack_BuyOnce10Charges_CosmeticThrowWithoutClashOrEffects_AndCleanup()
        {
            var sim = CreateMatchSim(2, out var t0, out var t1, out _, out _);
            sim.StartDuelEventRound(showBriefing: false);
            t0[1].Gold = 2000;
            t1[1].Gold = 2000;

            // Buy once per hero for 500 g -> 10 charges in 1 slot.
            Assert.IsTrue(sim.BuyDuelOffer(t0[1], DuelMerchantOffer.TomatoPack));
            Assert.AreEqual(1500, t0[1].Gold);
            Assert.IsTrue(sim.Rounds.Duel.HasBoughtTomato(t0[1].Id));
            int slot0 = t0[1].FindItemSlot(ItemId.DuelTomato);
            Assert.GreaterOrEqual(slot0, 0);
            Assert.AreEqual(DuelState.TomatoCharges, t0[1].Inventory[slot0].Charges);

            // Second buy by same hero is rejected, while another hero can still buy their own pack.
            Assert.IsFalse(sim.BuyDuelOffer(t0[1], DuelMerchantOffer.TomatoPack), "Same hero cannot buy Tomato pack twice.");
            Assert.IsTrue(sim.BuyDuelOffer(t1[1], DuelMerchantOffer.TomatoPack), "Other heroes may buy their own Tomato pack.");
            Assert.AreEqual(1500, t1[1].Gold);

            // Snapshot round-trip preserves TomatoBoughtMask.
            var mirror = new Simulation(isAuthority: false);
            RoundTrip(sim, mirror);
            Assert.IsTrue(mirror.Rounds.Duel.HasBoughtTomato(t0[1].Id));
            Assert.IsTrue(mirror.Rounds.Duel.HasBoughtTomato(t1[1].Id));
            Assert.IsFalse(mirror.Rounds.Duel.HasBoughtTomato(t0[0].Id));

            // Blocked during Selection (waiting room).
            Assert.IsFalse(sim.Apply(t0[1], Order.UseItem(slot0, MapNavGrid.DuelArenaCenter)),
                "Tomatoes must not be usable during Selection.");

            AdvanceToFight(sim, t0[0], t1[0]);
            Assert.IsTrue(sim.IsBenchedInDuel(t0[1]));

            // Throwing from the stands onto the enemy duelist must consume 1 charge, emit DuelCue,
            // spawn 0 projectiles, deal 0 damage, add 0 modifiers, and preserve invisibility.
            sim.ApplyModifier<InvisibleModifier>(t0[1], t0[1], 5f);
            float enemyHpBefore = t1[0].Health;
            int enemyModsBefore = t1[0].Modifiers.Count;
            int projCountBefore = sim.Projectiles.Count;
            int eventsBefore = sim.Events.Count;

            Assert.IsTrue(sim.Apply(t0[1], Order.UseItem(slot0, t1[0].Position)));
            Assert.AreEqual(DuelState.TomatoCharges - 1, t0[1].Inventory[slot0].Charges);
            Assert.Greater(t0[1].Inventory[slot0].CooldownRemaining, 0f);
            Assert.AreEqual(projCountBefore, sim.Projectiles.Count, "Tomato must not spawn any simulation projectile or clash.");
            Assert.AreEqual(enemyHpBefore, t1[0].Health, 0.001f, "Tomato must deal zero damage.");
            Assert.AreEqual(enemyModsBefore, t1[0].Modifiers.Count, "Tomato must apply zero modifiers.");
            Assert.IsTrue(t0[1].IsInvisible, "Cosmetic tomato throw must not break invisibility.");

            bool sawCue = false;
            for (int i = eventsBefore; i < sim.Events.Count; i++)
            {
                var ev = sim.Events[i];
                if (ev.Kind == SimEventKind.DuelCue && ev.SecondaryId == DuelState.CueTomatoThrow && ev.UnitId == t0[1].Id)
                {
                    sawCue = true;
                    Assert.IsTrue(MapNavGrid.IsInsideDuelArena(ev.Position.X, ev.Position.Y),
                        "Tomato impact must land inside the duel arena.");
                }
            }
            Assert.IsTrue(sawCue, "Tomato throw must emit CueTomatoThrow.");

            // Clicking outside the arena clamps target into the duel arena.
            StepSeconds(sim, DuelState.TomatoCooldown + 0.05f);
            int evBeforeClamp = sim.Events.Count;
            Assert.IsTrue(sim.Apply(t0[1], Order.UseItem(slot0, MapNavGrid.DuelLobby0Center)));
            Assert.AreEqual(DuelState.TomatoCharges - 2, t0[1].Inventory[slot0].Charges);
            bool sawClamped = false;
            for (int i = evBeforeClamp; i < sim.Events.Count; i++)
            {
                var ev = sim.Events[i];
                if (ev.Kind == SimEventKind.DuelCue && ev.SecondaryId == DuelState.CueTomatoThrow)
                {
                    sawClamped = true;
                    Assert.IsTrue(MapNavGrid.IsInsideDuelArena(ev.Position.X, ev.Position.Y));
                }
            }
            Assert.IsTrue(sawClamped);

            // Unused tomatoes strip cleanly when the duel ends.
            sim.EndRound(0, RoundEndReason.Elimination);
            Assert.AreEqual(-1, t0[1].FindItemSlot(ItemId.DuelTomato), "Unused tomatoes must disappear after duel.");
            Assert.AreEqual(-1, t1[1].FindItemSlot(ItemId.DuelTomato));
            Assert.IsFalse(sim.Rounds.Duel.HasBoughtTomato(t0[1].Id), "TomatoBoughtMask must reset after duel.");
        }

        [Test]
        public void EventBriefing_RemoteClient_UpdatesSameTickReadiness_AndNeverDeadlocksOnUnpauseOrPacketLoss()
        {
            var server = CreateMatchSim(1, out var t0, out var t1, out _, out _, useNav: false);
            var client = new ClientPrediction();
            double now = 1.0;

            void PushTickSnapshot()
            {
                now += Simulation.TickDt;
                Assert.IsTrue(client.OnSnapshot(WriteBytes(server), 0, t1[0].Id, now));
                if (client.ShouldAdvanceRemote)
                    client.Remote.Advance(now);
            }

            // Stream normal ticks before Round 8 so RemoteInterpolation has active jitter/render history.
            for (int i = 0; i < 8; i++)
            {
                server.Step();
                PushTickSnapshot();
            }
            Assert.IsFalse(client.World.IsEventBriefingPaused);

            // Jump to Round 8 Duel Event (opens Event Briefing on tick T while Remote.World lags behind T).
            server.Rounds.RoundNumber = DuelState.EventRound - 1;
            server.EndRound(0, RoundEndReason.Forced);
            server.Step();
            Assert.IsTrue(server.IsEventBriefingPaused);
            Assert.AreEqual(2, server.Rounds.EventBriefing.RequiredCount);
            Assert.AreEqual(0, server.Rounds.EventBriefing.AcknowledgedCount);

            long briefingTick = server.Tick;
            now += Simulation.TickDt;
            Assert.IsTrue(client.OnSnapshot(WriteBytes(server), 0, t1[0].Id, now));

            // Advance remote client frames until Remote.World reaches briefingTick and opens the modal.
            for (int f = 0; f < 10 && client.ShouldAdvanceRemote; f++)
            {
                now += Simulation.TickDt;
                client.Remote.Advance(now);
            }
            Assert.AreEqual(briefingTick, client.World.Tick);
            Assert.IsTrue(client.World.IsEventBriefingPaused, "Remote client must display Round 8 briefing.");
            Assert.AreEqual(0, client.World.Rounds.EventBriefing.AcknowledgedCount);
            Assert.IsFalse(client.ShouldAdvanceRemote, "Remote interpolation should rest while synced at briefing tick.");

            // Remote player clicks "Прочитал" -> same-tick authoritative update MUST show 1/2 immediately!
            Assert.IsTrue(server.AcknowledgeEventBriefing(t1[0]));
            Assert.AreEqual(briefingTick, server.Tick);
            Assert.IsTrue(client.ApplySameTickUpdate(WriteBytes(server), t1[0].Id));
            Assert.AreEqual(1, client.World.Rounds.EventBriefing.AcknowledgedCount, "Same-tick ack must update remote client from 0/2 to 1/2.");
            Assert.IsTrue(client.World.Rounds.EventBriefing.HasAcknowledged(t1[0].Id));
            Assert.IsTrue(client.World.IsEventBriefingPaused);

            // Host clicks "Прочитал" -> server lifts pause on same tick; simulate the same-tick clear packet arriving.
            Assert.IsTrue(server.AcknowledgeEventBriefing(t0[0]));
            Assert.IsFalse(server.IsEventBriefingPaused);
            Assert.IsTrue(client.ApplySameTickUpdate(WriteBytes(server), t1[0].Id));
            Assert.IsFalse(client.World.IsEventBriefingPaused, "Same-tick briefing clear must close modal on remote client.");
            Assert.IsTrue(client.ShouldAdvanceRemote, "Remote client must immediately resume advancing after briefing ends.");

            // Verify simulation resumes and remote world advances past briefingTick with no delay spike.
            now += 15.0; // Simulate 15 s reading gap without poisoning jitter window.
            for (int i = 0; i < 6; i++)
            {
                server.Step();
                PushTickSnapshot();
            }
            Assert.Greater(client.World.Tick, briefingTick, "Remote world must advance past Round 8 briefing tick.");

            // Now test Round 16 with simulated UDP LOSS of the same-tick briefing-clear packet (must NEVER deadlock!).
            server.Rounds.RoundNumber = DuelState.RepeatEventRound - 1;
            server.EndRound(0, RoundEndReason.Forced);
            server.Step();
            Assert.AreEqual(DuelState.RepeatEventRound, server.Rounds.RoundNumber);
            Assert.IsTrue(server.IsEventBriefingPaused);
            long round16Tick = server.Tick;

            now += Simulation.TickDt;
            Assert.IsTrue(client.OnSnapshot(WriteBytes(server), 0, t1[0].Id, now));
            for (int f = 0; f < 10 && client.ShouldAdvanceRemote; f++)
            {
                now += Simulation.TickDt;
                client.Remote.Advance(now);
            }
            Assert.IsTrue(client.World.IsEventBriefingPaused, "Round 16 briefing must open on remote client.");

            // Both players confirm on server, DROP the same-tick clear packet, and only deliver subsequent T+1..T+4 ticks!
            Assert.IsTrue(server.AcknowledgeEventBriefing(t0[0]));
            Assert.IsTrue(server.AcknowledgeEventBriefing(t1[0]));
            Assert.IsFalse(server.IsEventBriefingPaused);

            now += 20.0;
            for (int i = 0; i < 6; i++)
            {
                server.Step();
                PushTickSnapshot();
            }
            Assert.IsFalse(client.World.IsEventBriefingPaused, "Briefing must close even if the same-tick clear UDP packet was lost.");
            Assert.IsTrue(client.ShouldAdvanceRemote);
            Assert.Greater(client.World.Tick, round16Tick, "Remote client must never deadlock after Round 16 briefing ends.");
        }

        [Test]
        public void DuelArena_HasPillarsAndInteractiveProps_AndMetalBatCanSpawnAndLandPropsInDuelZone()
        {
            Assert.IsNotNull(cachedFuyukiNav, "Baked Fuyuki nav is required.");
            Assert.IsTrue(cachedFuyukiNav.IsLoaded);

            // 1. All 4 Duel Arena pillars must cut out walkability, dashability, and sight while staying inside ZoneDuel.
            Assert.AreEqual(4, MapNavGrid.DuelArenaPillarCenters.Length);
            for (int i = 0; i < MapNavGrid.DuelArenaPillarCenters.Length; i++)
            {
                var p = MapNavGrid.DuelArenaPillarCenters[i];
                Assert.AreEqual(MapNavGrid.ZoneDuel, cachedFuyukiNav.ZoneId(p.X, p.Y), $"Pillar {i} must lie in ZoneDuel.");
                Assert.IsFalse(cachedFuyukiNav.IsWalkablePoint(p.X, p.Y), $"Pillar {i} center must block walking.");
                Assert.IsFalse(cachedFuyukiNav.IsDashTraversablePoint(p.X, p.Y), $"Pillar {i} center must block ground dashes.");
                int idx = cachedFuyukiNav.CellIndex(p.X, p.Y);
                Assert.IsTrue(idx >= 0 && (cachedFuyukiNav.Flags[idx] & MapNavGrid.NavSightBlocked) != 0, $"Pillar {i} center must block sight.");
            }
            Assert.IsTrue(cachedFuyukiNav.IsWalkablePoint(MapNavGrid.DuelArenaCenter.X, MapNavGrid.DuelArenaCenter.Y),
                "Duel arena center must remain walkable.");
            Assert.IsTrue(cachedFuyukiNav.IsWalkablePoint(DuelState.ArenaSpawnOf(0).X, DuelState.ArenaSpawnOf(0).Y),
                "Team 0 duel spawn must remain walkable.");
            Assert.IsTrue(cachedFuyukiNav.IsWalkablePoint(DuelState.ArenaSpawnOf(1).X, DuelState.ArenaSpawnOf(1).Y),
                "Team 1 duel spawn must remain walkable.");

            // 2. Baked interactive props (benches, iron lanterns, crates/bins) must exist inside ZoneDuel.
            int duelBenches = 0, duelLamps = 0, duelClutter = 0;
            for (int i = 0; i < cachedFuyukiNav.PropCount; i++)
            {
                var pr = cachedFuyukiNav.Props[i];
                if (cachedFuyukiNav.ZoneId(pr.Position.X, pr.Position.Y) != MapNavGrid.ZoneDuel) continue;
                if (pr.Kind == MapPropKind.Bench) duelBenches++;
                else if (pr.Kind == MapPropKind.StreetLamp) duelLamps++;
                else if (MapPropDef.IsProceduralClutterKind(pr.Kind)) duelClutter++;
            }
            Assert.GreaterOrEqual(duelBenches, 4, "Duel arena must include interactive benches.");
            Assert.GreaterOrEqual(duelLamps, 4, "Duel arena must include interactive conductive lantern posts.");
            Assert.GreaterOrEqual(duelClutter, 4, "Duel arena must include clutter props beside the pillars.");

            static int SlotOf(Unit u, Ability target)
            {
                for (int i = 0; i < u.Abilities.Count; i++)
                    if (ReferenceEquals(u.Abilities[i], target)) return i;
                return -1;
            }

            // 3. Metal Bat W & LandMapProp inside ZoneDuel must keep props inside ZoneDuel (never teleporting to ZoneArena).
            var sim = new Simulation(isAuthority: true, nav: cachedFuyukiNav);
            var bat = sim.Spawn(0, MapNavGrid.DuelArenaCenter, 1200f, 350f, Loadouts.MetalBat);
            var hei = sim.Spawn(1, MapNavGrid.DuelArenaCenter + new Vector2(800f, 0f), 1200f, 350f, Loadouts.Hei);
            var w = MetalBatW.Of(bat);
            Assert.IsNotNull(w);
            int wSlot = SlotOf(bat, w);

            Assert.IsTrue(sim.Apply(bat, Order.Cast(wSlot, MapNavGrid.DuelArenaCenter + new Vector2(300f, 0f))));
            StepSeconds(sim, 0.35f);
            Assert.Greater(sim.DynamicProps.Count, 0, "Metal Bat W must spawn an airborne prop on the Duel arena.");
            var spawned = sim.DynamicProps[0];
            Assert.AreEqual(MapNavGrid.ZoneDuel, cachedFuyukiNav.ZoneId(spawned.Position.X, spawned.Position.Y),
                "Spawned Metal Bat prop must remain inside ZoneDuel, not teleport to ZoneArena.");
            Assert.Less(Vector2.Distance(bat.Position, spawned.Position), 400f);

            sim.LandMapProp(spawned.Id, MapNavGrid.DuelArenaCenter + new Vector2(500f, 0f), 0f);
            Assert.AreEqual(MapNavGrid.ZoneDuel, cachedFuyukiNav.ZoneId(spawned.Position.X, spawned.Position.Y),
                "Landed prop on the Duel arena must settle inside ZoneDuel.");

            // 4. Hei W can grapple onto a Duel arena pillar from the arena center.
            var heiW = HeiW.Of(hei);
            Assert.IsNotNull(heiW);
            hei.Position = MapNavGrid.DuelArenaCenter;
            int heiWSlot = SlotOf(hei, heiW);
            Assert.IsTrue(sim.Apply(hei, Order.Cast(heiWSlot, MapNavGrid.DuelArenaPillarCenters[0])),
                "Hei W must accept a Duel arena pillar as a valid grapple anchor from center.");
            StepSeconds(sim, 0.25f);
            Assert.AreNotEqual(HeiGrappleState.Idle, heiW.State, "Hei W must actively grapple toward the Duel pillar.");
        }

        [Test]
        public void DuelMerchant_BigBob_PerTeamOnce_HopsRepeatedlyTowardEnemy_PersistsWholeFight_AndCleansUp()
        {
            var sim = CreateMatchSim(2, out var t0, out var t1, out _, out _, useNav: false);
            sim.StartDuelEventRound(showBriefing: false);
            t0[0].Gold = 30000;
            t0[1].Gold = 30000;
            t1[0].Gold = 30000;

            // 1. Purchase: 12 500 g, max 1 per team, auto-buff (does NOT occupy an inventory slot!).
            Assert.IsTrue(sim.BuyDuelOffer(t0[1], DuelMerchantOffer.BigBob));
            Assert.AreEqual(17500, t0[1].Gold);
            Assert.IsTrue(sim.Rounds.Duel.HasBoughtBigBob(0));
            Assert.AreEqual(-1, t0[1].FindItemSlot(ItemId.DuelBigBob), "Big Bob is an auto-buff, not an inventory item.");
            Assert.IsFalse(sim.BuyDuelOffer(t0[0], DuelMerchantOffer.BigBob), "Team 0 cannot buy Big Bob twice.");
            Assert.IsTrue(sim.BuyDuelOffer(t1[0], DuelMerchantOffer.BigBob), "Enemy Team 1 must be able to buy its own Big Bob.");

            AdvanceToFight(sim, t0[0], t1[0]);

            // 2. Both Big Bobs auto-spawn at fight start, falling from the ceiling!
            Unit bob0 = null, bob1 = null;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.Loadout == Loadouts.Squash && u.IsAlive && SquashAbility.Of(u)?.IsBigBob == true)
                {
                    if (u.Team == 0) bob0 = u;
                    else if (u.Team == 1) bob1 = u;
                }
            }
            Assert.IsNotNull(bob0, "Team 0 Big Bob must auto-spawn at duel fight start.");
            Assert.IsNotNull(bob1, "Team 1 Big Bob must auto-spawn at duel fight start.");
            Assert.Less(Vector2.Distance(bob0.Position, t0[0].Position), 400f, "Team 0 Big Bob must spawn beside Team 0 duelist.");
            Assert.Less(Vector2.Distance(bob1.Position, t1[0].Position), 400f, "Team 1 Big Bob must spawn beside Team 1 duelist.");
            var bobAb = SquashAbility.Of(bob0);
            Assert.AreEqual(SquashStage.Falling, bobAb.Stage);
            Assert.IsTrue(bobAb.FallingFromSky);

            // Snapshot round-trip preserves BigBobBought flags and SquashAbility.IsBigBob.
            var mirror = CreateMatchSim(2, out _, out _, out _, out _, useNav: false);
            RoundTrip(sim, mirror);
            Assert.IsTrue(mirror.Rounds.Duel.HasBoughtBigBob(0));
            Assert.IsTrue(mirror.Rounds.Duel.HasBoughtBigBob(1));
            var mirrorBob = mirror.GetUnit(bob0.Id);
            Assert.IsNotNull(mirrorBob);
            Assert.IsTrue(SquashAbility.Of(mirrorBob)?.IsBigBob == true, "Snapshot must round-trip SquashAbility.IsBigBob.");

            // Place allied duelist under bob0 and keep enemy duelist 1600 u away (keep bob1 far away to isolate bob0).
            t0[0].Position = bob0.Position;
            t1[0].Position = bob0.Position + new Vector2(1600f, 0f);
            t0[0].Health = 5000f;
            t0[0].MaxHealth = 5000f;
            t1[0].Health = 5000f;
            t1[0].MaxHealth = 5000f;
            bob1.Health = 0f;
            float allyHpBefore = t0[0].Health;

            // 3. Initial sky slam hits ground without hurting allied duelist, and Bob DOES NOT vanish!
            StepSeconds(sim, DuelState.BigBobIntroFallDuration + DuelState.BigBobSlamHoldDuration + 0.10f);
            Assert.AreEqual(allyHpBefore, t0[0].Health, 0.01f, "Allied Big Bob must never damage teammates.");
            Assert.IsTrue(bob0.IsAlive, "Big Bob must remain alive after initial slam.");
            Assert.AreEqual(SquashStage.Armed, bobAb.Stage);

            // 4. First hop toward distant enemy (1600 u away -> hops BigBobHopRange = 650 u closer).
            float startDist = Vector2.Distance(bob0.Position, t1[0].Position);
            float hopCycle = DuelState.BigBobHopRestDuration + DuelState.BigBobPreLaunchDuration
                + DuelState.BigBobRiseDuration + DuelState.BigBobFallDuration + DuelState.BigBobSlamHoldDuration;
            StepSeconds(sim, hopCycle + 0.15f);
            Assert.IsTrue(bob0.IsAlive, "Big Bob must stay alive after first hop.");
            float afterHop1Dist = Vector2.Distance(bob0.Position, t1[0].Position);
            Assert.Less(afterHop1Dist, startDist - 400f, "Big Bob must hop substantially closer to enemy duelist.");

            // 5. Continues hopping until reaching and slamming the enemy duelist — and STILL does not vanish!
            StepSeconds(sim, hopCycle * 2.5f);
            Assert.IsTrue(bob0.IsAlive, "Big Bob must persist even after jumping onto the enemy duelist.");
            Assert.Less(t1[0].Health, 5000f, "Big Bob must damage the enemy duelist upon catching up.");

            // 6. Chases invisible enemies too and has no LVL (bypasses LVL 3 defense).
            Assert.AreEqual(0, ItemCatalog.CombatLevelOf(ItemId.DuelBigBob));
            t1[0].Position = bob0.Position + new Vector2(900f, 0f);
            t1[0].Health = 5000f;
            sim.ApplyModifier<InvisibleModifier>(t1[0], t1[0], 15f);
            sim.ApplyDefense(t1[0], t1[0], 3, 15f, 360f, ParryKind.None, persistent: true);
            float distInvisStart = Vector2.Distance(bob0.Position, t1[0].Position);
            StepSeconds(sim, hopCycle * 2.5f);
            Assert.IsTrue(bob0.IsAlive, "Big Bob must remain alive while chasing invisible enemy.");
            Assert.Less(Vector2.Distance(bob0.Position, t1[0].Position), distInvisStart - 400f,
                "Big Bob must hop toward even an invisible enemy.");
            Assert.Less(t1[0].Health, 5000f, "Big Bob (no LVL) must still hit an invisible enemy through LVL 3 defense.");

            // 7. Round end cleans up Big Bob cleanly.
            sim.EndRound(0, RoundEndReason.Forced);
            Assert.IsFalse(bob0.IsAlive, "Big Bob must be cleaned up when the duel round ends.");
        }

        [Test]
        public void InventoryAndProjectedBigBob_BlockedDuringDuelArena_OnlyMerchantBigBobAllowed()
        {
            var sim = CreateMatchSim(2, out var t0, out var t1, out _, out _, useNav: false);
            sim.StartDuelEventRound(showBriefing: false);
            t0[0].Gold = 30000;
            t0[1].Gold = 30000;

            // Give Team 0 duelist a regular Black Market BigBob, Team 1 duelist a Shirou-projected BigBob,
            // and Team 0 benched ally both Tag-In and a regular BigBob.
            Assert.IsTrue(sim.TryAddItem(t0[0], ItemId.BigBob));
            Assert.IsTrue(sim.GrantProjectedItem(t1[0], ItemId.BigBob));
            Assert.IsTrue(sim.TryAddItem(t0[1], ItemId.BigBob));
            Assert.IsTrue(sim.BuyDuelOffer(t0[1], DuelMerchantOffer.TagInItem));

            // Only Team 0 buys the Pig Merchant's Arena Big Bob.
            Assert.IsTrue(sim.BuyDuelOffer(t0[0], DuelMerchantOffer.BigBob));

            int bobSlot0 = t0[0].FindItemSlot(ItemId.BigBob);
            int bobSlot1 = t1[0].FindItemSlot(ItemId.BigBob);
            int allyBobSlot = t0[1].FindItemSlot(ItemId.BigBob);
            int tagInSlot = t0[1].FindItemSlot(ItemId.DuelTagIn);
            Assert.GreaterOrEqual(bobSlot0, 0);
            Assert.GreaterOrEqual(bobSlot1, 0);
            Assert.GreaterOrEqual(allyBobSlot, 0);
            Assert.GreaterOrEqual(tagInSlot, 0);

            Assert.IsTrue(sim.IsItemLockedInDuel(t0[0], t0[0].Inventory[bobSlot0]), "Regular BigBob must be locked during Duel Selection.");
            Assert.IsTrue(sim.IsItemLockedInDuel(t1[0], t1[0].Inventory[bobSlot1]), "Projected BigBob must also be locked during Duel.");

            AdvanceToFight(sim, t0[0], t1[0]);

            int CountActiveBigBobs()
            {
                int count = 0;
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var u = sim.Units[i];
                    if (u.Loadout == Loadouts.Squash && u.IsAlive && SquashAbility.Of(u)?.IsBigBob == true)
                        count++;
                }
                return count;
            }

            // Purchased Merchant Big Bob spawned normally (exactly 1 active).
            Assert.AreEqual(1, CountActiveBigBobs(), "Only the purchased Pig Merchant Big Bob should spawn at fight start.");

            // Both duelists (regular & projected) are blocked from casting ItemId.BigBob in the arena.
            Assert.IsTrue(sim.IsItemLockedInDuel(t0[0], t0[0].Inventory[bobSlot0]));
            Assert.IsTrue(sim.IsItemLockedInDuel(t1[0], t1[0].Inventory[bobSlot1]));
            Assert.IsFalse(sim.Apply(t0[0], Order.UseItem(bobSlot0, t0[0].Position + new Vector2(120f, 0f))),
                "Duelist must NOT cast Black Market BigBob in the arena.");
            Assert.IsFalse(sim.Apply(t1[0], Order.UseItem(bobSlot1, t1[0].Position + new Vector2(-120f, 0f))),
                "Duelist must NOT cast Shirou-projected BigBob in the arena.");

            // Tag-In intruding ally is also blocked from dropping ItemId.BigBob in the arena.
            Assert.IsTrue(sim.Apply(t0[1], Order.UseItem(tagInSlot)), "Benched ally Tag-In must succeed.");
            Assert.IsNotNull(DuelIntrusionModifier.Of(t0[1]));
            Assert.IsFalse(sim.Apply(t0[1], Order.UseItem(allyBobSlot, t0[1].Position + new Vector2(120f, 0f))),
                "Tag-In ally must NOT cast Black Market BigBob in the arena.");

            // Inventory items remain unconsumed and no extra Big Bobs were spawned.
            Assert.AreEqual(ItemId.BigBob, t0[0].Inventory[bobSlot0].Id);
            Assert.AreEqual(ItemId.BigBob, t1[0].Inventory[bobSlot1].Id);
            Assert.AreEqual(ItemId.BigBob, t0[1].Inventory[allyBobSlot].Id);
            Assert.AreEqual(1, CountActiveBigBobs(), "No extra Big Bobs may spawn from inventory items in the arena.");

            // Once Duel finishes and a regular round starts, inventory BigBob unlocks and casts normally again.
            sim.EndRound(0, RoundEndReason.Forced);
            sim.StartRound();
            sim.Rounds.BuyTimeRemaining = 0f;
            Assert.IsFalse(sim.Rounds.Duel.IsActive);
            Assert.IsFalse(sim.IsItemLockedInDuel(t0[0], t0[0].Inventory[bobSlot0]), "BigBob must unlock after Duel ends.");
            Assert.IsTrue(sim.Apply(t0[0], Order.UseItem(bobSlot0, t0[0].Position + new Vector2(120f, 0f))),
                "Saved BigBob must cast normally in the next regular round.");
        }

        [Test]
        public void Round10Mansion_SpawnsVisionDoorsAndTohnoLockedEyes()
        {
            var nav = TestData.FuyukiNav();
            var sim = new Simulation(nav: nav);
            sim.Rounds.Enabled = true;

            var shiki = sim.Spawn(0, Vector2.Zero, 2000f, 340f, Loadouts.TohnoShiki);
            var ally1 = sim.Spawn(0, new Vector2(100f, 0f), 2000f, 340f, Loadouts.Ikki);
            var ally2 = sim.Spawn(0, new Vector2(200f, 0f), 2000f, 340f, Loadouts.Vespa);
            var enemy1 = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 340f, Loadouts.Zenitsu);
            var enemy2 = sim.Spawn(1, new Vector2(500f, 0f), 2000f, 340f, Loadouts.LiShuwen);
            var enemy3 = sim.Spawn(1, new Vector2(600f, 0f), 2000f, 340f, Loadouts.Hei);

            var d = TohnoShikiD.Of(shiki);
            d.TohnoStacks = 50;
            d.NanayaBaseStacks = 50;
            d.EnterSchizoRoute(sim, shiki);

            sim.StartTohnoMansionEventRound(showBriefing: false);
            var ev = sim.Rounds.TohnoMansionEvent;
            Assert.IsTrue(ev.Active);
            Assert.IsFalse(sim.Rounds.HasCaptureZone, "Round 10 Mansion Event must have no capture zone.");
            Assert.AreEqual(TohnoMansionEventState.Phase1Duration, sim.Rounds.Remaining, 0.1f);

            // Tohno spawns near main entrance with locked Mystic Eyes ON (cannot toggle off).
            Vector2 expectedEntrance = MapNavGrid.MansionCenter + TohnoMansionEventState.EntranceSpawnLocal;
            Assert.Less(Vector2.Distance(shiki.Position, expectedEntrance), 220f, "Tohno must spawn at the main Mansion entrance.");
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki), "Tohno Mystic Eyes must be active from round start.");
            Assert.IsTrue(TohnoShikiCombo.IsLockedOn(shiki), "Tohno Mystic Eyes must be locked ON during Round 10.");
            var eyes = TohnoShikiCombo.Of(shiki);
            int eyesIdx = shiki.abilities.IndexOf(eyes);
            sim.Rounds.BuyTimeRemaining = 0f;
            Assert.IsFalse(sim.Apply(shiki, Order.Cast(eyesIdx, shiki.Position)), "Tohno must not be able to disable locked Mystic Eyes.");
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));

            // FFA: every pair of heroes spawns well separated across mansion rooms.
            Unit[] allHeroes = { shiki, ally1, ally2, enemy1, enemy2, enemy3 };
            for (int i = 0; i < allHeroes.Length; i++)
                for (int j = i + 1; j < allHeroes.Length; j++)
                    Assert.GreaterOrEqual(Vector2.Distance(allHeroes[i].Position, allHeroes[j].Position), 1600f,
                        "All FFA heroes must spawn separated across mansion rooms.");

            Assert.IsTrue(sim.IsFreeForAll, "Round 10 Mansion Event must run in FFA mode.");
            Assert.IsTrue(sim.AreHostile(shiki, ally1), "Former teammates must be hostile in Mansion FFA.");
            Assert.IsTrue(sim.AreHostile(ally1, ally2), "All non-self heroes must be hostile in Mansion FFA.");
            Assert.IsFalse(sim.AreAllies(shiki, ally1), "No teammates exist in Mansion FFA.");
            Assert.IsTrue(sim.AreAllies(shiki, shiki), "Self remains allied in Mansion FFA.");

            // Personal-only 600 u vision for other heroes & full eroding Mystic Eyes vision for Tohno; hidden out-of-sight allies.
            Assert.IsTrue(sim.IsVisionIsolated(ally1));
            Assert.IsTrue(sim.HidesOutOfSightAllies(ally1));
            Assert.AreEqual(TohnoMansionEventState.DefaultVisionCap, sim.GetUnitVision(ally1).MaxRadius, 1e-2f);
            Assert.AreEqual(TohnoMansionEventState.DefaultVisionCap, sim.GetUnitVision(enemy1).MaxRadius, 1e-2f);
            Assert.Greater(sim.GetUnitVision(shiki).MaxRadius, TohnoMansionEventState.DefaultVisionCap + 400f,
                "Trigger Tohno must keep his full Mystic Eyes vision (not capped to 600 u).");
            Assert.IsFalse(sim.IsVisibleTo(ally2, ally1), "Distant ally must be hidden outside personal 600 u vision.");
            Assert.IsTrue(sim.IsVisibleTo(ally1, ally1), "Self must always be visible.");

            // Closed door #0 blocks LoS until a hero steps near it; Tohno vision erodes at -6 u/s.
            Vector2 southSide = MapNavGrid.MansionCenter + new Vector2(0f, -2420f);
            Vector2 foyerSide = MapNavGrid.MansionCenter + new Vector2(0f, -1860f);
            shiki.Position = MapNavGrid.MansionCenter + new Vector2(0f, -2700f);
            SimTest.StepSeconds(sim, 2.2f);
            Assert.AreEqual(0u, ev.OpenDoorMask & 1u, "Door #0 must close when nobody is within trigger range.");
            Assert.IsFalse(nav.HasLineOfSight(southSide, foyerSide, ev.BlockedDoorSightMask), "Closed door #0 must block LoS.");

            float visBefore = sim.GetUnitVision(shiki).MaxRadius;
            SimTest.StepSeconds(sim, 10.0f);
            float visAfter = sim.GetUnitVision(shiki).MaxRadius;
            Assert.Less(visAfter, visBefore - 50f, "Tohno locked Mystic Eyes must erode vision at -6 u/s.");
            Assert.Greater(visAfter, visBefore - 70f, "Tohno erosion rate must match -6 u/s (not -12 u/s).");

            // Stepping up to door #0 opens it and restores LoS; bringing ally1 into 300 u makes ally1 visible.
            shiki.Position = MapNavGrid.MansionCenter + new Vector2(0f, -2144f);
            sim.Step();
            Assert.AreNotEqual(0u, ev.OpenDoorMask & 1u, "Stepping into door #0 must open it.");
            Assert.IsTrue(nav.HasLineOfSight(southSide, foyerSide, ev.BlockedDoorSightMask), "Open door #0 must allow LoS.");

            ally1.Position = shiki.Position + new Vector2(0f, 180f);
            Assert.IsTrue(sim.IsVisibleTo(ally1, shiki), "Ally inside personal vision with clear LoS must become visible.");
        }

        [Test]
        public void Round10Mansion_BeaconsFireShrinkSnapshotAndSatsujinkiEvolution()
        {
            var nav = TestData.FuyukiNav();
            var sim = new Simulation(nav: nav);
            sim.Rounds.Enabled = true;

            var shiki = sim.Spawn(0, Vector2.Zero, 2000f, 340f, Loadouts.TohnoShiki);
            var ally = sim.Spawn(0, new Vector2(100f, 0f), 2000f, 340f, Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 340f, Loadouts.Zenitsu);

            var d = TohnoShikiD.Of(shiki);
            d.TohnoStacks = 50;
            d.NanayaBaseStacks = 50;
            d.EnterSchizoRoute(sim, shiki);

            sim.StartTohnoMansionEventRound(showBriefing: false);
            sim.Rounds.BuyTimeRemaining = 0f;
            var ev = sim.Rounds.TohnoMansionEvent;

            // 1. Lighting Beacon 0 expands personal vision to 1300 u for 10 s, heals 35% max HP over 7 s (cancelled on damage),
            //    and reveals the nearest alive rival hero.
            Assert.IsFalse(ev.Beacons[0].Lit);
            ally.Health = ally.MaxHealth * 0.40f;
            float allyHpAtBeacon = ally.Health;
            ally.Position = ev.Beacons[0].Position;
            enemy.Position = ev.Beacons[0].Position + new Vector2(900f, 0f);
            shiki.Position = ev.Beacons[0].Position + new Vector2(2400f, 0f);
            sim.Step();
            Assert.IsTrue(ev.Beacons[0].Lit, "Walking onto a beacon must light it.");
            Assert.AreEqual(ally.Id, ev.Beacons[0].LitByUnitId);
            Assert.AreEqual(enemy.Id, ev.Beacons[0].RevealedTargetId, "FFA beacon must reveal the nearest alive rival hero.");
            var beaconMod = MansionBeaconVisionModifier.Of(ally);
            var healMod = MansionBeaconHealModifier.Of(ally);
            Assert.IsNotNull(beaconMod);
            Assert.IsNotNull(healMod, "Lighting a candelabra beacon must grant gradual 35% HP heal modifier.");
            Assert.AreEqual(TohnoMansionEventState.BeaconBuffDuration, beaconMod.Remaining, 0.25f);
            Assert.AreEqual(TohnoMansionEventState.BeaconHealDuration, healMod.Remaining, 0.25f);
            Assert.AreEqual(enemy.Id, beaconMod.NearestTargetId);
            float expectedBeaconVis = System.MathF.Min(Simulation.HeroVisionRange,
                TohnoMansionEventState.ComputeCurrentVisionCap(ev.Elapsed) + TohnoMansionEventState.BeaconVisionBonus);
            Assert.AreEqual(expectedBeaconVis, sim.GetUnitVision(ally).MaxRadius, 1e-2f,
                "Lit beacon buff must expand personal vision by +700 u.");
            var beaconClone = new Simulation(nav: nav);
            RoundTrip(sim, beaconClone);
            Assert.IsNotNull(MansionBeaconVisionModifier.Of(beaconClone.GetUnit(ally.Id)),
                "Active MansionBeaconVisionModifier must round-trip in snapshots.");
            Assert.IsNotNull(MansionBeaconHealModifier.Of(beaconClone.GetUnit(ally.Id)),
                "Active MansionBeaconHealModifier must round-trip in snapshots.");
            Assert.IsTrue(beaconClone.Rounds.TohnoMansionEvent.Beacons[0].Lit);
            Assert.AreEqual(enemy.Id, beaconClone.Rounds.TohnoMansionEvent.Beacons[0].RevealedTargetId);

            // Stepping 3.5 s heals roughly half of 35% max HP; taking damage cancels heal immediately while preserving vision buff!
            SimTest.StepSeconds(sim, 3.5f);
            float expectedHalfHeal = ally.MaxHealth * TohnoMansionEventState.BeaconHealFraction * 0.5f;
            Assert.AreEqual(allyHpAtBeacon + expectedHalfHeal, ally.Health, 25f, "Beacon must gradually restore ~17.5% max HP at half duration.");
            sim.ApplyDamage(enemy, ally, 50f, bypassInvulnerability: true);
            Assert.IsNull(MansionBeaconHealModifier.Of(ally), "Taking damage must immediately cancel candelabra gradual heal.");
            Assert.IsNotNull(MansionBeaconVisionModifier.Of(ally), "Taking damage must preserve candelabra vision buff.");
            float expectedBeaconVisAfter = System.MathF.Min(Simulation.HeroVisionRange,
                TohnoMansionEventState.ComputeCurrentVisionCap(ev.Elapsed) + TohnoMansionEventState.BeaconVisionBonus);
            Assert.AreEqual(expectedBeaconVisAfter, sim.GetUnitVision(ally).MaxRadius, 1e-2f);
            // Full uninterrupted heal on Beacon 1 restores exact 35% max HP over 7 s.
            enemy.Health = enemy.MaxHealth * 0.50f;
            float enemyHpStart = enemy.Health;
            enemy.Position = ev.Beacons[1].Position;
            SimTest.StepSeconds(sim, TohnoMansionEventState.BeaconHealDuration + 0.15f);
            Assert.AreEqual(enemyHpStart + enemy.MaxHealth * TohnoMansionEventState.BeaconHealFraction, enemy.Health, 10f,
                "Uninterrupted candelabra heal must restore 35% max HP over BeaconHealDuration.");
            Assert.IsNull(MansionBeaconHealModifier.Of(enemy));
            Assert.IsNotNull(MansionBeaconVisionModifier.Of(enemy), "10 s vision buff must outlast 7 s heal.");

            // 2. After 60 s Phase 1, fire begins (no timeout draw!), shrinks safe zone, and burns units outside.
            sim.Rounds.Remaining = 0.1f;
            SimTest.StepSeconds(sim, 0.25f);
            Assert.IsTrue(sim.Rounds.Active, "Reaching 0:00 in Mansion Event must start fire, not end round by timeout.");
            Assert.IsTrue(ev.FireActive, "Fire must activate at 1:00.");
            Assert.AreEqual(TohnoMansionEventState.SafeZoneDefaultRoomId, ev.SafeZoneRoomId,
                "Fire safe circle must always target the Grand Entrance Foyer (Room 0).");
            Assert.Less(Vector2.Distance(ev.SafeZoneCenter, MapNavGrid.MansionCenter + TohnoMansionEventState.SafeZoneLocalPos), 128f,
                "Fire safe circle center must always be anchored at the Grand Entrance Foyer medallion.");

            float startRadius = ev.SafeZoneRadius;
            // Keep all heroes inside safe center while fast-forwarding 35 s so nobody dies early, then verify shrink & outside burn.
            shiki.Position = ev.SafeZoneCenter;
            ally.Position = ev.SafeZoneCenter;
            enemy.Position = ev.SafeZoneCenter;
            SimTest.StepSeconds(sim, 35.0f);
            Assert.Less(ev.SafeZoneRadius, startRadius - 2500f, "Fire safe circle must shrink steadily.");
            ally.Position = ev.SafeZoneCenter;
            enemy.Position = ev.SafeZoneCenter + new Vector2(ev.SafeZoneRadius + 400f, 0f);
            float allyHpBefore = ally.Health;
            float enemyHpBefore = enemy.Health;
            SimTest.StepSeconds(sim, 1.2f);
            Assert.AreEqual(allyHpBefore, ally.Health, 1e-2f, "Hero inside safe circle must take no fire damage.");
            Assert.Less(enemy.Health, enemyHpBefore - 20f, "Hero outside safe circle must take fire burn damage.");

            // 3. Snapshot round-trip preserves full Mansion Event state.
            var clone = new Simulation(nav: nav);
            RoundTrip(sim, clone);
            var cev = clone.Rounds.TohnoMansionEvent;
            Assert.IsTrue(cev.Active && cev.FireActive);
            Assert.AreEqual(ev.SafeZoneRadius, cev.SafeZoneRadius, 1e-2f);
            Assert.AreEqual(ev.SafeZoneCenter.X, cev.SafeZoneCenter.X, 1e-2f);
            Assert.AreEqual(ev.OpenDoorMask, cev.OpenDoorMask);
            Assert.IsTrue(cev.Beacons[0].Lit);

            // 4. FFA Battle End & Post-Battle Satsujinki Roll:
            //    killing only Team 1 enemy leaves former teammate alive so FFA continues;
            //    killing former teammate too leaves only Tohno alive, rolling Satsujinki at 100% -> Victory Finale!
            // Guarantee 100% chance (20 base + 10*3.5=35 + 15 diff + 17.5 shards + 5 escape + 10 madness >= 100%).
            sim.Rounds.Team0Score = 0;
            sim.Rounds.Team1Score = 6;
            d.SchizoRoundsCount = 10;
            d.MemoryShardsCollected = 10;
            d.VoidMansionEscaped = true;
            d.NanayaBaseStacks = 90;
            int score0Before = sim.Rounds.Team0Score;
            int score1Before = sim.Rounds.Team1Score;
            int enemyWhiteBefore = enemy.WhiteTalentCurrency;
            sim.ApplyDamage(shiki, enemy, 9999f, bypassInvulnerability: true);
            SimTest.StepSeconds(sim, 0.2f);
            Assert.IsTrue(ev.Active && !ev.FinaleActive,
                "In FFA Mansion, killing only Team 1 enemies must NOT end the battle while a former teammate is still alive.");

            sim.ApplyDamage(shiki, ally, 9999f, bypassInvulnerability: true);
            SimTest.StepSeconds(sim, 0.1f);
            Assert.IsTrue(ev.Active && ev.FinaleActive && ev.FinaleIsVictory,
                "100% Satsujinki chance after Round 10 Mansion FFA must start the Tohno Intercept finale movie.");
            Assert.AreEqual(100f, ev.RolledChancePercent, 1e-2f);
            Assert.AreEqual(-1, ev.FinaleWinnerTeam, "Scoreless Mansion FFA finale must not assign a team winner.");
            Assert.AreEqual(RoundEndReason.MansionSurvived, ev.FinaleEndReason);
            var finaleClone = new Simulation(nav: nav);
            RoundTrip(sim, finaleClone);
            Assert.IsTrue(finaleClone.Rounds.TohnoMansionEvent.FinaleActive && finaleClone.Rounds.TohnoMansionEvent.FinaleIsVictory,
                "Active Mansion Finale movie state must round-trip in snapshots.");
            SimTest.StepSeconds(sim, ev.FinaleDuration + 0.1f);
            Assert.IsFalse(ev.Active);
            Assert.AreEqual(score0Before, sim.Rounds.Team0Score, "Mansion FFA must not award Team 0 a round point.");
            Assert.AreEqual(score1Before, sim.Rounds.Team1Score, "Mansion FFA must not award Team 1 a round point.");
            Assert.AreEqual(-1, sim.Rounds.LastRoundWinner);
            Assert.AreEqual(RoundEndReason.MansionSurvived, sim.Rounds.LastEndReason);
            Assert.AreEqual(enemyWhiteBefore, enemy.WhiteTalentCurrency, "Scoreless Mansion FFA must not grant lost-round white talents.");
            Assert.IsFalse(TohnoShikiCombo.IsLockedOn(shiki), "Mystic Eyes lock must clear after Round 10.");
            Assert.AreEqual(TohnoEvolution.Satsujinki, d.Evolution, "Surviving Round 10 Mansion FFA must evolve Tohno into Satsujinki.");
            Assert.IsTrue(d.IsSatsujinkiAwakening || d.PendingSatsujinkiAwakening,
                "Surviving Round 10 Mansion FFA must trigger Satsujinki awakening at Round 11 start.");

            // Stepping into Round 11 starts the 13.50 s accelerating Satsujinki awakening on Fuyuki (and round-trips cleanly).
            if (d.PendingSatsujinkiAwakening)
                SimTest.StepSeconds(sim, 0.1f);
            Assert.AreEqual(11, sim.Rounds.RoundNumber, "Round 11 must begin after Round 10 Mansion victory.");
            Assert.IsFalse(d.PendingSatsujinkiAwakening);
            Assert.IsTrue(d.IsSatsujinkiAwakening, "Satsujinki awakening must run automatically at Round 11 start.");
            var r11Clone = new Simulation(nav: nav);
            RoundTrip(sim, r11Clone);
            Assert.AreEqual(d.SatsujinkiAwakeningTicks, TohnoShikiD.Of(r11Clone.GetUnit(shiki.Id)).SatsujinkiAwakeningTicks);
        }

        [Test]
        public void Round8Duel_DisablesDraws_OnTimeoutAndMutualWipe()
        {
            var nav = TestData.FuyukiNav();
            var sim = new Simulation(nav: nav);
            sim.Rounds.Enabled = true;
            var h0 = sim.Spawn(0, Vector2.Zero, 2000f, 340f, Loadouts.Ikki);
            var h1 = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 340f, Loadouts.Zenitsu);

            // 1. Timeout with equal zone progress -> resolves by HP without Draw!
            sim.StartDuelEventRound(showBriefing: false);
            sim.SkipDuelEventTimer(); // Selection -> Intro
            sim.SkipDuelEventTimer(); // Intro -> Fighting
            h0.Health = 1800f;
            h1.Health = 1200f;
            sim.Rounds.Remaining = 0.05f;
            SimTest.StepSeconds(sim, 0.2f);
            Assert.AreEqual(0, sim.Rounds.LastRoundWinner, "Round 8 Duel timeout must never draw (higher HP duelist wins).");
            Assert.AreNotEqual(RoundEndReason.TimeoutDraw, sim.Rounds.LastEndReason);

            // 2. Mutual wipe -> resolves cleanly to a team (never -1 / MutualWipeDraw)!
            sim.StartDuelEventRound(showBriefing: false);
            sim.SkipDuelEventTimer();
            sim.SkipDuelEventTimer();
            h0.RoundDamageDealt = 900f;
            h1.RoundDamageDealt = 1500f;
            sim.ApplyDamage(h1, h0, 9999f, bypassInvulnerability: true);
            sim.ApplyDamage(h0, h1, 9999f, bypassInvulnerability: true);
            SimTest.StepSeconds(sim, RoundState.DefeatConfirmDuration + 0.2f);
            Assert.AreEqual(1, sim.Rounds.LastRoundWinner, "Round 8 Duel mutual wipe must never draw (higher round damage breaks tie).");
            Assert.AreNotEqual(RoundEndReason.MutualWipeDraw, sim.Rounds.LastEndReason);
        }

        [Test]
        public void Round10Mansion_PostBattleSatsujinkiRoll_KillsBoostChance_EyesExhaustDoesNotEnd_AndMultiTohnoVision()
        {
            var nav = TestData.FuyukiNav();

            // 1. Trigger Tohno gets a kill (+5%), another hero kills someone (+0% for Tohno), eyes hitting min vision does NOT end Mansion;
            //    Tohno dying while 2+ other heroes remain alive does NOT end Mansion early;
            //    once only 1 hero survives, post-battle roll runs with Tohno's accumulated chance -> Satsujinki (Intercept Finale)!
            var simRoll = new Simulation(nav: nav);
            simRoll.Rounds.Enabled = true;
            var shiki1 = simRoll.Spawn(0, Vector2.Zero, 2000f, 340f, Loadouts.TohnoShiki);
            var shiki2 = simRoll.Spawn(0, new Vector2(120f, 0f), 2000f, 340f, Loadouts.TohnoShiki);
            var ally = simRoll.Spawn(0, new Vector2(240f, 0f), 2000f, 340f, Loadouts.Ikki);
            var enemy = simRoll.Spawn(1, new Vector2(400f, 0f), 2000f, 340f, Loadouts.Zenitsu);
            var enemy2 = simRoll.Spawn(1, new Vector2(520f, 0f), 2000f, 340f, Loadouts.Vespa);
            var d1 = TohnoShikiD.Of(shiki1);
            d1.TohnoStacks = 50; d1.NanayaBaseStacks = 50; d1.EnterSchizoRoute(simRoll, shiki1);
            var d2 = TohnoShikiD.Of(shiki2);
            d2.TohnoStacks = 50; d2.NanayaBaseStacks = 50; d2.EnterSchizoRoute(simRoll, shiki2);

            simRoll.StartTohnoMansionEventRound(showBriefing: false);
            simRoll.Rounds.BuyTimeRemaining = 0f;
            var evRoll = simRoll.Rounds.TohnoMansionEvent;

            // Multi-Tohno fix: second schizo Tohno also keeps full Eyes vision (>600 u) and does NOT get ally paranoia illusions or heartbeat pings.
            Assert.Greater(simRoll.GetUnitVision(shiki2).MaxRadius, TohnoMansionEventState.DefaultVisionCap + 400f,
                "Second Schizo Tohno must keep full Mystic Eyes vision in Round 10 Mansion.");
            Assert.IsNull(evRoll.FindIllusionSlot(shiki2.Id), "Second Schizo Tohno must not receive ally paranoia illusion slots.");
            Assert.IsNull(evRoll.FindHeartbeatPingSlot(shiki1.Id), "Trigger Tohno must not be highlighted by Mansion heartbeat echoes.");
            Assert.IsNull(evRoll.FindHeartbeatPingSlot(shiki2.Id), "Second Schizo Tohno must not be highlighted by Mansion heartbeat echoes.");
            Assert.IsNotNull(evRoll.FindIllusionSlot(ally.Id));

            // Eyes hitting minimum vision no longer ends Mansion in defeat.
            var modEyes = TohnoMysticEyesModifier.Of(shiki1);
            Assert.IsNotNull(modEyes);
            modEyes.CurrentVisionRadius = modEyes.MinVisionRadius;
            SimTest.StepSeconds(simRoll, 0.2f);
            Assert.IsTrue(evRoll.Active && !evRoll.FinaleActive,
                "Mystic Eyes reaching minimum vision must NOT instantly end the Mansion Event.");

            // Neither ally kills nor Tohno kills alter the Satsujinki chance (20% base + 5% low eyes vision = 25%, no Mansion kill bonus).
            float chanceBefore = d1.ComputeTohnoMansionEventChance(simRoll, shiki1);
            Assert.AreEqual(25.0f, chanceBefore, 1e-4f);
            simRoll.ApplyDamage(ally, shiki2, 9999f, bypassInvulnerability: true);
            Assert.AreEqual(chanceBefore, d1.ComputeTohnoMansionEventChance(simRoll, shiki1), 1e-4f);

            simRoll.ApplyDamage(shiki1, enemy, 9999f, bypassInvulnerability: true);
            Assert.AreEqual(chanceBefore, d1.ComputeTohnoMansionEventChance(simRoll, shiki1), 1e-4f,
                "Mansion kills must no longer add bonus Satsujinki chance.");

            // Boost total chance to 100%, then kill Tohno while ally & enemy2 are BOTH still alive -> Mansion must NOT end early!
            simRoll.Rounds.Team0Score = 0;
            simRoll.Rounds.Team1Score = 6;
            d1.SchizoRoundsCount = 20;
            int score0Before = simRoll.Rounds.Team0Score;
            int score1Before = simRoll.Rounds.Team1Score;
            simRoll.ApplyDamage(ally, shiki1, 9999f, bypassInvulnerability: true);
            SimTest.StepSeconds(simRoll, 0.2f);
            Assert.IsTrue(evRoll.Active && !evRoll.FinaleActive,
                "Tohno dying must NOT end Round 10 Mansion FFA while 2+ other heroes are still alive.");

            // Once only 1 hero survives (ally kills enemy2), the battle ends and rolls Satsujinki -> Intercept Finale!
            simRoll.ApplyDamage(ally, enemy2, 9999f, bypassInvulnerability: true);
            SimTest.StepSeconds(simRoll, 0.1f);
            Assert.IsTrue(evRoll.Active && evRoll.FinaleActive && evRoll.FinaleIsVictory,
                "Even if Tohno died earlier in Mansion, once the last survivor remains a winning post-battle Satsujinki roll must play the Intercept finale movie.");
            Assert.AreEqual(-1, evRoll.FinaleWinnerTeam);
            Assert.AreEqual(RoundEndReason.MansionSurvived, evRoll.FinaleEndReason);
            SimTest.StepSeconds(simRoll, evRoll.FinaleDuration + 0.1f);
            Assert.IsFalse(evRoll.Active);
            Assert.AreEqual(score0Before, simRoll.Rounds.Team0Score);
            Assert.AreEqual(score1Before, simRoll.Rounds.Team1Score);
            Assert.AreEqual(TohnoEvolution.Satsujinki, d1.Evolution);

            // 2. Failed post-battle roll -> LastArc defeat finale -> PureNanaya without awakening!
            var simFail = new Simulation(nav: nav);
            simFail.Rounds.Enabled = true;
            var shikiF = simFail.Spawn(0, Vector2.Zero, 2000f, 340f, Loadouts.TohnoShiki);
            var enemyF = simFail.Spawn(1, new Vector2(400f, 0f), 2000f, 340f, Loadouts.Ikki);
            var dF = TohnoShikiD.Of(shikiF);
            dF.TohnoStacks = 50; dF.NanayaBaseStacks = 50; dF.EnterSchizoRoute(simFail, shikiF);

            simFail.StartTohnoMansionEventRound(showBriefing: false);
            simFail.Rounds.BuyTimeRemaining = 0f;
            var evFail = simFail.Rounds.TohnoMansionEvent;
            // Step a few ticks so Tick+1 (when CheckMansionFfaOutcome evaluates Roll) deterministically rolls >= 10%.
            // Compute exact Tick+1 roll using a temporary probe or advance until Roll on the next tick fails cleanly.
            static float PeekNextTickRollPct(Simulation s, Unit u)
            {
                uint h = unchecked((uint)(s.Tick + 1) * 2654435761u ^ (uint)u.Id * 2246822519u ^ (uint)1010 * 3266489917u);
                h = unchecked((h ^ (h >> 16)) * 2246822507u);
                h = unchecked((h ^ (h >> 13)) * 3266489909u);
                h ^= h >> 16;
                return (h >> 8) * (1f / 16777216f) * 100f;
            }
            int guard = 0;
            while (PeekNextTickRollPct(simFail, shikiF) < dF.ComputeTohnoMansionEventChance(simFail, shikiF) + 1f && guard++ < 60)
                simFail.Step();
            simFail.ApplyDamage(enemyF, shikiF, 9999f, bypassInvulnerability: true);
            simFail.Step();
            Assert.IsTrue(evFail.Active && evFail.FinaleActive && !evFail.FinaleIsVictory,
                "Failing the post-battle Satsujinki chance roll must play the Nanaya LastArc finale movie.");
            Assert.AreEqual(-1, evFail.FinaleWinnerTeam);
            Assert.AreEqual(RoundEndReason.MansionDefeat, evFail.FinaleEndReason);
            SimTest.StepSeconds(simFail, evFail.FinaleDuration + 0.1f);
            Assert.IsFalse(evFail.Active);
            Assert.AreEqual(0, simFail.Rounds.Team0Score);
            Assert.AreEqual(0, simFail.Rounds.Team1Score);
            Assert.AreEqual(TohnoEvolution.PureNanaya, dF.Evolution);
            Assert.IsFalse(dF.IsPureNanayaAwakening, "Round 10 failed Satsujinki roll must evolve into PureNanaya without sitting awakening.");
        }

        [Test]
        public void Round10Mansion_ContagiousIllusions_AllyQteAnd1v1Enemy()
        {
            var nav = TestData.FuyukiNav();

            // Team game (2v2): ally of Tohno receives PhantomNanaya QTE; failing stuns/damages ally without granting Tohno Nanaya stacks.
            var simTeam = new Simulation(nav: nav);
            simTeam.Rounds.Enabled = true;
            var shiki = simTeam.Spawn(0, Vector2.Zero, 2000f, 340f, Loadouts.TohnoShiki);
            var ally = simTeam.Spawn(0, new Vector2(120f, 0f), 2000f, 340f, Loadouts.Ikki);
            var enemy = simTeam.Spawn(1, new Vector2(400f, 0f), 2000f, 340f, Loadouts.Zenitsu);
            var enemy2 = simTeam.Spawn(1, new Vector2(520f, 0f), 2000f, 340f, Loadouts.Vespa);
            var d = TohnoShikiD.Of(shiki);
            d.TohnoStacks = 50;
            d.NanayaBaseStacks = 50;
            d.EnterSchizoRoute(simTeam, shiki);

            simTeam.StartTohnoMansionEventRound(showBriefing: false);
            simTeam.Rounds.BuyTimeRemaining = 0f;
            var ev = simTeam.Rounds.TohnoMansionEvent;

            var slot = ev.FindIllusionSlot(ally.Id);
            Assert.IsNotNull(slot, "Non-Tohno hero must have a Mansion illusion slot.");
            Assert.IsNull(ev.FindIllusionSlot(shiki.Id), "Trigger Tohno must never have a Mansion illusion slot.");
            Assert.IsNotNull(ev.FindIllusionSlot(enemy.Id), "FFA: all non-Tohno heroes must receive Mansion illusion slots.");
            Assert.IsNotNull(ev.FindIllusionSlot(enemy2.Id), "FFA: all non-Tohno heroes must receive Mansion illusion slots.");

            // Force PhantomNanaya QTE on ally and test wrong-key punishment without affecting Tohno's stacks.
            slot.Kind = MansionIllusionKind.PhantomNanaya;
            slot.Phase = MansionIllusionPhase.FieldQte;
            slot.Elapsed = 0.2f;
            slot.Duration = TohnoMansionEventState.IllusionPhantomQteWindow;
            slot.QteExpectedKey = QteKey.Q;
            slot.AnchorPos = ally.Position + new Vector2(180f, 0f);

            Assert.IsTrue(simTeam.TryGetLocalIllusionState(ally, out var illState) && illState.FieldQteActive);
            Assert.AreEqual(QteKey.Q, illState.FieldQteExpectedKey);

            int nanayaBefore = d.NanayaStacks(shiki);
            float allyHpBefore = ally.Health;
            // Inside 0.50 s misclick grace: wrong key is absorbed cleanly without failing.
            Assert.IsTrue(simTeam.Apply(ally, Order.QteInput(QteKey.W)), "Wrong key during grace must be absorbed cleanly.");
            Assert.AreEqual(MansionIllusionPhase.FieldQte, slot.Phase, "Wrong key during grace must not fail Mansion QTE.");
            Assert.AreEqual(allyHpBefore, ally.Health, 1e-3f);
            Assert.IsFalse(ally.IsStunned);

            // Past 0.50 s grace: wrong key punishes ally without affecting Tohno's stacks.
            slot.Elapsed = TohnoMansionEventState.IllusionPhantomWrongKeyGrace + 0.05f;
            Assert.IsTrue(simTeam.Apply(ally, Order.QteInput(QteKey.W)), "Wrong key input must be consumed by Mansion Field QTE.");
            Assert.AreEqual(QteJudge.WrongKey, slot.QteLastJudge);
            Assert.Less(ally.Health, allyHpBefore, "Failing Nanaya QTE must damage Tohno's ally.");
            Assert.IsTrue(ally.IsStunned, "Failing Nanaya QTE must briefly stun Tohno's ally.");
            Assert.AreEqual(nanayaBefore, d.NanayaStacks(shiki), "Ally QTE failure must NOT grant Nanaya stacks to Tohno.");

            // Phase 1 (before fire): TryStartMansionPhantomNanaya stays single QTE.
            SimTest.StepSeconds(simTeam, 1.2f);
            Assert.IsFalse(ally.IsStunned);
            Assert.IsFalse(ev.FireActive);
            Assert.IsTrue(simTeam.TryStartMansionPhantomNanaya(ev, ally, slot));
            Assert.IsFalse(slot.QteIsDouble, "Before Mansion fire starts, ally Phantom Nanaya QTE must stay single.");
            Assert.AreEqual(QteKey.None, slot.QteExpectedKey2);
            SimTest.StepSeconds(simTeam, TohnoMansionEventState.IllusionPhantomTelegraph + 0.05f);
            Assert.AreEqual(MansionIllusionPhase.FieldQte, slot.Phase);
            Assert.AreEqual(TohnoMansionEventState.IllusionPhantomQteWindow, slot.Duration, 1e-3f);

            // Phase 2 (after Mansion fire starts): ally Phantom Nanaya becomes Double QTE (2 distinct keys, opposite-side twin).
            slot.ClearActive(99f);
            simTeam.StartMansionFire();
            ally.Position = ev.SafeZoneCenter; // stay inside safe circle so fire DoT does not affect HP assertions
            Assert.IsTrue(ev.FireActive);
            Assert.IsTrue(simTeam.TryStartMansionPhantomNanaya(ev, ally, slot));
            Assert.IsTrue(slot.QteIsDouble, "Once Mansion fire starts, ally Phantom Nanaya QTE must become double.");
            var dk1 = slot.QteExpectedKey;
            var dk2 = slot.QteExpectedKey2;
            Assert.AreNotEqual(QteKey.None, dk1);
            Assert.AreNotEqual(QteKey.None, dk2);
            Assert.AreNotEqual(dk1, dk2, "Double Mansion QTE must require two distinct keys.");
            var secPos = slot.GetPhantomSecondaryPos(ally);
            Assert.AreEqual(ally.Position.X, (slot.AnchorPos.X + secPos.X) * 0.5f, 1e-2f);
            Assert.AreEqual(ally.Position.Y, (slot.AnchorPos.Y + secPos.Y) * 0.5f, 1e-2f);

            SimTest.StepSeconds(simTeam, TohnoMansionEventState.IllusionPhantomTelegraph + 0.10f);
            Assert.AreEqual(MansionIllusionPhase.FieldQte, slot.Phase);
            Assert.AreEqual(TohnoMansionEventState.IllusionPhantomDoubleQteWindow, slot.Duration, 1e-3f);
            Assert.IsTrue(simTeam.TryGetLocalIllusionState(ally, out var dualState));
            Assert.AreEqual(dk1, dualState.FieldQteExpectedKey);
            Assert.AreEqual(dk2, dualState.FieldQteExpectedKey2);
            Assert.IsTrue(dualState.FieldQteHasWorldAnchor2);
            Assert.IsFalse(dualState.FieldQteKey1Done);
            Assert.IsFalse(dualState.FieldQteKey2Done);

            // Reverse-order partial parry emits CueIllusionQtePartialWin, keeps QTE open, and round-trips cleanly.
            float allyHpWin = ally.Health;
            Assert.IsTrue(simTeam.Apply(ally, Order.QteInput(dk2)));
            Assert.IsTrue(slot.QteKey2Done);
            Assert.IsFalse(slot.QteKey1Done);
            Assert.AreEqual(MansionIllusionPhase.FieldQte, slot.Phase);
            bool sawPartialCue = false;
            for (int i = 0; i < simTeam.Events.Count; i++)
                if (simTeam.Events[i].Kind == SimEventKind.MansionCue
                    && simTeam.Events[i].UnitId == ally.Id
                    && simTeam.Events[i].SecondaryId == TohnoMansionEventState.CueIllusionQtePartialWin)
                    sawPartialCue = true;
            Assert.IsTrue(sawPartialCue, "First parry in burning-Mansion Double QTE must emit CueIllusionQtePartialWin.");

            SimTest.StepSeconds(simTeam, 0.10f);
            var cloneTeam = new Simulation(nav: nav);
            RoundTrip(simTeam, cloneTeam);
            var cloneSlot = cloneTeam.Rounds.TohnoMansionEvent.FindIllusionSlot(ally.Id);
            Assert.IsNotNull(cloneSlot);
            Assert.IsTrue(cloneSlot.QteIsDouble);
            Assert.AreEqual(dk1, cloneSlot.QteExpectedKey);
            Assert.AreEqual(dk2, cloneSlot.QteExpectedKey2);
            Assert.IsFalse(cloneSlot.QteKey1Done);
            Assert.IsTrue(cloneSlot.QteKey2Done);
            Assert.Greater(cloneSlot.QteParry2Age, 0.05f);

            // Duplicate press on already-parried key is absorbed; pressing remaining key completes Double QTE cleanly.
            Assert.IsTrue(simTeam.Apply(ally, Order.QteInput(dk2)));
            Assert.AreEqual(MansionIllusionPhase.FieldQte, slot.Phase);
            Assert.IsTrue(simTeam.Apply(ally, Order.QteInput(dk1)));
            Assert.AreEqual(MansionIllusionPhase.Aftermath, slot.Phase);
            Assert.IsTrue(slot.QteKey1Done && slot.QteKey2Done);
            Assert.AreEqual(allyHpWin, ally.Health, 1e-2f);
            Assert.IsFalse(ally.IsStunned);

            // Burning-Mansion Double QTE fail: wrong key inside grace forgiven, past grace deals 2x dmg & 2x stun (0 Nanaya stacks).
            slot.ClearActive(99f);
            ally.Position = ev.SafeZoneCenter; // stay inside safe circle so fire DoT does not affect HP delta
            ally.Health = ally.MaxHealth;
            Assert.IsTrue(simTeam.TryStartMansionPhantomNanaya(ev, ally, slot));
            Assert.IsTrue(slot.QteIsDouble);
            SimTest.StepSeconds(simTeam, TohnoMansionEventState.IllusionPhantomTelegraph + 0.15f);
            QteKey wrongDouble = QteKey.Q;
            foreach (var cand in new[] { QteKey.Q, QteKey.W, QteKey.E, QteKey.D, QteKey.F, QteKey.R, QteKey.T })
                if (cand != slot.QteExpectedKey && cand != slot.QteExpectedKey2) { wrongDouble = cand; break; }
            float hpBeforeDoubleFail = ally.Health;
            Assert.IsTrue(simTeam.Apply(ally, Order.QteInput(wrongDouble)));
            Assert.AreEqual(MansionIllusionPhase.FieldQte, slot.Phase, "Wrong key inside 0.50 s grace must not fail burning Double QTE.");
            Assert.AreEqual(hpBeforeDoubleFail, ally.Health, 1e-2f);

            slot.Elapsed = TohnoMansionEventState.IllusionPhantomWrongKeyGrace + 0.05f;
            Assert.IsTrue(simTeam.Apply(ally, Order.QteInput(wrongDouble)));
            Assert.AreEqual(QteJudge.WrongKey, slot.QteLastJudge);
            Assert.AreEqual(hpBeforeDoubleFail - TohnoMansionEventState.IllusionPhantomFailDamage * 2f, ally.Health, 1e-2f,
                "Failing burning-Mansion Double QTE must deal 2x non-lethal damage.");
            var doubleStun = ally.FindModifier<StunModifier>();
            Assert.IsNotNull(doubleStun);
            Assert.AreEqual(TohnoMansionEventState.IllusionPhantomFailStun * 2f, doubleStun.Remaining, 0.03f,
                "Failing burning-Mansion Double QTE must apply 2x stun duration.");
            Assert.AreEqual(nanayaBefore, d.NanayaStacks(shiki), "Burning Double QTE fail must still NOT grant Nanaya stacks to Tohno.");

            // 1v1 game in FFA: the rival hero receives a Mansion illusion slot, and BOTH heroes receive heartbeat slots.
            var sim1v1 = new Simulation(nav: nav);
            sim1v1.Rounds.Enabled = true;
            var shiki1 = sim1v1.Spawn(0, Vector2.Zero, 2000f, 340f, Loadouts.TohnoShiki);
            var enemy1 = sim1v1.Spawn(1, new Vector2(400f, 0f), 2000f, 340f, Loadouts.Ikki);
            var d1 = TohnoShikiD.Of(shiki1);
            d1.TohnoStacks = 50;
            d1.NanayaBaseStacks = 50;
            d1.EnterSchizoRoute(sim1v1, shiki1);

            sim1v1.StartTohnoMansionEventRound(showBriefing: false);
            sim1v1.Rounds.BuyTimeRemaining = 0f;
            Assert.IsNull(sim1v1.Rounds.TohnoMansionEvent.FindIllusionSlot(shiki1.Id),
                "Trigger Tohno must never receive Mansion illusion slots.");
            Assert.IsNotNull(sim1v1.Rounds.TohnoMansionEvent.FindIllusionSlot(enemy1.Id),
                "FFA: rival hero must receive a Mansion illusion slot in 1v1 too.");
            Assert.AreEqual(1, sim1v1.Rounds.TohnoMansionEvent.IllusionSlots.Count);
            Assert.AreEqual(1, sim1v1.Rounds.TohnoMansionEvent.HeartbeatPingSlots.Count,
                "FFA must give every alive non-Tohno hero a heartbeat ping slot while excluding Tohno.");
            Assert.IsNull(sim1v1.Rounds.TohnoMansionEvent.FindHeartbeatPingSlot(shiki1.Id),
                "Trigger Tohno must never be highlighted by heartbeat echoes.");
            Assert.IsNotNull(sim1v1.Rounds.TohnoMansionEvent.FindHeartbeatPingSlot(enemy1.Id));
        }

        [Test]
        public void Round10Mansion_AllyHeartbeatFogEcho_FreezesSnapshotWithoutRevealingLiveHero_AndRoundTrips()
        {
            var nav = TestData.FuyukiNav();
            var sim = new Simulation(nav: nav);
            sim.Rounds.Enabled = true;

            var shiki = sim.Spawn(0, Vector2.Zero, 2000f, 340f, Loadouts.TohnoShiki);
            var ally = sim.Spawn(0, new Vector2(120f, 0f), 2000f, 340f, Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 340f, Loadouts.Zenitsu);
            var d = TohnoShikiD.Of(shiki);
            d.TohnoStacks = 50;
            d.NanayaBaseStacks = 50;
            d.EnterSchizoRoute(sim, shiki);

            sim.StartTohnoMansionEventRound(showBriefing: false);
            sim.Rounds.BuyTimeRemaining = 0f;
            var ev = sim.Rounds.TohnoMansionEvent;

            Assert.IsNull(ev.FindHeartbeatPingSlot(shiki.Id), "Trigger Tohno must NOT receive a heartbeat ping slot.");
            var enemyHb = ev.FindHeartbeatPingSlot(enemy.Id);
            Assert.IsNotNull(enemyHb, "FFA: every alive non-Tohno hero (including Team 1 rivals) must receive a heartbeat ping slot.");
            Assert.IsFalse(enemyHb.Active);
            Assert.IsNull(RoundStartHasteModifier.Of(shiki), "Round-start haste must be stripped on Round 10 Mansion Event.");
            Assert.IsNull(RoundStartHasteModifier.Of(ally), "Round-start haste must be stripped on Round 10 Mansion Event.");
            Assert.IsNull(RoundStartHasteModifier.Of(enemy), "Round-start haste must be stripped on Round 10 Mansion Event.");
            Assert.IsNotNull(MansionEventHeroModifier.Of(shiki), "Tohno must receive +100 MS MansionEventHeroModifier.");
            Assert.IsNotNull(MansionEventHeroModifier.Of(ally), "Allies must receive +100 MS MansionEventHeroModifier.");
            Assert.IsNotNull(MansionEventHeroModifier.Of(enemy), "Enemies must receive +100 MS MansionEventHeroModifier.");
            Assert.AreEqual(ally.MoveSpeed + TohnoMansionEventState.HeroMoveSpeedBonus, ally.CurrentMoveSpeed, 0.5f,
                "Hero must receive +100 move speed during Tohno Mansion Event.");
            sim.Dispel(ally, strong: true);
            Assert.IsNotNull(MansionEventHeroModifier.Of(ally), "MansionEventHeroModifier must be undispellable.");
            var msClone = new Simulation(nav: nav);
            RoundTrip(sim, msClone);
            Assert.IsNotNull(MansionEventHeroModifier.Of(msClone.GetUnit(ally.Id)),
                "MansionEventHeroModifier must round-trip in snapshots.");
            Assert.AreEqual(ally.CurrentMoveSpeed, msClone.GetUnit(ally.Id).CurrentMoveSpeed, 0.5f);
            var hb = ev.FindHeartbeatPingSlot(ally.Id);
            Assert.IsNotNull(hb, "Tohno's ally must have a heartbeat fog ping slot.");
            Assert.IsFalse(hb.Active);

            // Keep ally and enemy far apart in Fog of War so enemy does not see ally.
            ally.Position = MapNavGrid.MansionCenter + TohnoMansionEventState.RoomAnchors[0].LocalPos;
            enemy.Position = MapNavGrid.MansionCenter + TohnoMansionEventState.RoomAnchors[3].LocalPos;
            Assert.IsFalse(sim.IsVisibleTo(ally, enemy), "Enemy must not see distant ally in Fog of War.");

            // Advance until the ally's heartbeat triggers and emits CueAllyHeartbeatPing.
            hb.Cooldown = 0.05f;
            Vector2 snapOrigin = ally.Position;
            SimTest.StepSeconds(sim, 0.12f);

            Assert.IsTrue(hb.Active, "Heartbeat ping must activate when cooldown elapses.");
            Assert.Less(Vector2.Distance(hb.Position, snapOrigin), 10f, "Heartbeat ping must freeze ally's position at trigger time.");

            bool foundCue = false;
            for (int i = 0; i < sim.Events.Count; i++)
            {
                var ce = sim.Events[i];
                if (ce.Kind == SimEventKind.MansionCue && ce.SecondaryId == TohnoMansionEventState.CueAllyHeartbeatPing && ce.UnitId == ally.Id)
                {
                    foundCue = true;
                    break;
                }
            }
            Assert.IsTrue(foundCue, "Triggering ally heartbeat ping must emit SimEventKind.MansionCue(CueAllyHeartbeatPing).");

            // Move the real ally far away while the echo is active: echo stays frozen ("he was here") and live ally stays hidden!
            ally.Position = snapOrigin + new Vector2(520f, 0f);
            SimTest.StepSeconds(sim, 0.25f);
            Assert.IsTrue(hb.Active);
            Assert.Less(Vector2.Distance(hb.Position, snapOrigin), 10f, "Active heartbeat echo must NOT follow the moving ally.");
            Assert.IsFalse(sim.IsVisibleTo(ally, enemy), "Active heartbeat echo must NOT reveal the live ally hero.");

            // Snapshot round-trip preserves active heartbeat ping state cleanly.
            var clone = new Simulation(nav: nav);
            RoundTrip(sim, clone);
            var cloneHb = clone.Rounds.TohnoMansionEvent.FindHeartbeatPingSlot(ally.Id);
            Assert.IsNotNull(cloneHb);
            Assert.IsTrue(cloneHb.Active);
            Assert.AreEqual(hb.Position.X, cloneHb.Position.X, 1e-2f);
            Assert.AreEqual(hb.Position.Y, cloneHb.Position.Y, 1e-2f);
            Assert.AreEqual(hb.Elapsed, cloneHb.Elapsed, 1e-3f);
            Assert.AreEqual(hb.Duration, cloneHb.Duration, 1e-3f);
            Assert.AreEqual(hb.PoseHint, cloneHb.PoseHint);

            // Stepping past duration cleanly clears the active echo and schedules the next cooldown.
            SimTest.StepSeconds(sim, TohnoMansionEventState.HeartbeatPingDuration + 0.1f);
            Assert.IsFalse(hb.Active, "Heartbeat echo must expire cleanly after HeartbeatPingDuration.");
            Assert.IsNull(ev.FindHeartbeatPingSlot(shiki.Id), "Trigger Tohno must remain excluded from heartbeat ping slots across ticks.");

            // Spawning a new Hero of either team mid-event (e.g. via F10 sandbox) must dynamically receive a heartbeat slot and trigger.
            var lateRival = sim.Spawn(1, MapNavGrid.MansionCenter + TohnoMansionEventState.RoomAnchors[1].LocalPos, 2000f, 340f, Loadouts.Vespa);
            SimTest.StepSeconds(sim, 0.05f);
            var lateHb = ev.FindHeartbeatPingSlot(lateRival.Id);
            Assert.IsNotNull(lateHb, "Any Hero spawned mid-event (e.g. F10) must dynamically get a heartbeat ping slot.");
            lateHb.Cooldown = 0.05f;
            SimTest.StepSeconds(sim, 0.12f);
            Assert.IsTrue(lateHb.Active, "Dynamically added FFA heartbeat slot must activate when its cooldown elapses.");
        }

        [Test]
        public void Round10Mansion_FfaCombat_FormerTeammatesFightParryInvisDustKillsAndSoloSandboxGuard()
        {
            var nav = TestData.FuyukiNav();
            var sim = new Simulation(nav: nav);
            sim.Rounds.Enabled = true;

            var shiki = sim.Spawn(0, Vector2.Zero, 2000f, 340f, Loadouts.TohnoShiki);
            var allyA = sim.Spawn(0, new Vector2(120f, 0f), 2000f, 340f, Loadouts.Ikki);
            var allyB = sim.Spawn(0, new Vector2(240f, 0f), 2000f, 340f, Loadouts.Vespa);
            var allyC = sim.Spawn(0, new Vector2(360f, 0f), 2000f, 340f, Loadouts.Billy);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 340f, Loadouts.Zenitsu);
            shiki.Gold = 5000;
            allyA.Gold = 5000;
            var d = TohnoShikiD.Of(shiki);
            d.TohnoStacks = 50;
            d.NanayaBaseStacks = 50;
            d.EnterSchizoRoute(sim, shiki);

            sim.StartTohnoMansionEventRound(showBriefing: false);
            sim.Rounds.BuyTimeRemaining = 0f;

            // 1. Gold & item transfers between former teammates are blocked during FFA.
            Assert.IsFalse(sim.TransferGold(shiki, allyA, 500), "Gold transfer between former teammates must be blocked in Mansion FFA.");
            allyA.inventory[0] = new ItemSlot { Id = ItemId.DanteClock, Charges = 1 };
            Assert.IsFalse(sim.CanTransferItem(allyA, 0, shiki, out _), "Item transfer between former teammates must be blocked in Mansion FFA.");

            // 2. Former teammates on Team 0 can hit each other with skills, projectiles, and parries; kill credits Kills & damage.
            Vector2 arenaSpot = MapNavGrid.MansionCenter + TohnoMansionEventState.SafeZoneLocalPos;
            allyA.Position = arenaSpot;
            allyB.Position = arenaSpot + new Vector2(180f, 0f);
            shiki.Position = arenaSpot + new Vector2(1200f, 0f);
            enemy.Position = arenaSpot + new Vector2(-1200f, 0f);
            Assert.IsTrue(sim.CanHitEnemy(allyA, allyB, isDirect: true), "Former teammates must be valid combat targets in FFA.");

            // Invisible former teammate is hidden without True Sight, and Dust from allyA reveals allyB to allyA ONLY.
            allyC.Position = arenaSpot + new Vector2(220f, 0f);
            sim.ApplyModifier<InvisibleModifier>(allyB, allyB, 5f, bypassInvulnerability: true);
            Assert.IsFalse(sim.IsVisibleTo(allyB, allyA), "Invisible former teammate must be hidden in Mansion FFA.");
            Assert.IsFalse(sim.IsVisibleTo(allyB, allyC), "Invisible former teammate must be hidden from other Team 0 heroes in Mansion FFA.");
            allyA.inventory[1] = new ItemSlot { Id = ItemId.DustOfAppearance, Charges = 1 };
            Assert.IsTrue(sim.Apply(allyA, Order.UseItem(1, allyA.Position)), "Dust of Appearance must cast in Mansion FFA.");
            Assert.IsTrue(sim.IsVisibleTo(allyB, allyA), "Dust cast by allyA must reveal invisible former teammate allyB to allyA.");
            Assert.IsFalse(sim.IsVisibleTo(allyB, allyC), "Dust cast by allyA must NOT share True Sight with former Team 0 teammate allyC in FFA.");
            allyB.modifiers.RemoveAll(m => m is InvisibleModifier || m is DustRevealModifier);

            // Parrying a former teammate's projectile reflects it back onto the original Team 0 caster!
            var projParams = new ProjectileParams { Radius = 70f, HitUnits = true, CollideWithAttacks = true, Level = 1 };
            var proj = sim.LaunchProjectile(allyA, null, new Vector2(1f, 0f), 1200f, 900f, 2f, projParams);
            Assert.IsTrue(sim.IsProjectileHostileTo(proj, allyB), "Projectile from Team 0 must be hostile to former Team 0 teammate in FFA.");
            Assert.IsTrue(sim.ParryProjectile(proj, allyB.Team, new Vector2(-1f, 0f), allyB));
            Assert.IsTrue(sim.IsProjectileHostileTo(proj, allyA), "Parried projectile must become hostile to original Team 0 shooter in FFA.");
            Assert.IsFalse(sim.IsProjectileHostileTo(proj, allyB), "Parried projectile must not be hostile to the parrier.");

            // Killing a former teammate credits Kills and RoundDamageDealt.
            ushort killsBefore = allyA.Kills;
            float dmgBefore = allyA.RoundDamageDealt;
            sim.ApplyDamage(allyA, allyB, 9999f, bypassInvulnerability: true);
            Assert.IsFalse(allyB.IsAlive);
            Assert.AreEqual(killsBefore + 1, allyA.Kills, "Killing a former teammate in Mansion FFA must credit a kill.");
            Assert.Greater(allyA.RoundDamageDealt, dmgBefore, "Damaging a former teammate in Mansion FFA must count toward round damage.");

            // 3. Solo F10 sandbox (only Tohno spawned, 0 rivals) must NOT immediately auto-win!
            var soloSim = new Simulation(nav: nav);
            soloSim.Rounds.Enabled = true;
            var soloShiki = soloSim.Spawn(0, Vector2.Zero, 2000f, 340f, Loadouts.TohnoShiki);
            var soloD = TohnoShikiD.Of(soloShiki);
            soloD.TohnoStacks = 50;
            soloD.NanayaBaseStacks = 50;
            soloD.EnterSchizoRoute(soloSim, soloShiki);
            soloSim.StartTohnoMansionEventRound(showBriefing: false);
            soloSim.Rounds.BuyTimeRemaining = 0f;
            SimTest.StepSeconds(soloSim, 2.0f);
            Assert.IsTrue(soloSim.Rounds.TohnoMansionEvent.Active && !soloSim.Rounds.TohnoMansionEvent.FinaleActive,
                "Solo sandbox Mansion Event with zero other heroes must not auto-end into victory finale.");
        }

        [Test]
        public void Round10Mansion_ForcedStartFromFreshOrEvolvedOrExhaustedTohno_DoesNotAutoEvolvePureNanaya()
        {
            var nav = TestData.FuyukiNav();
            var sim = new Simulation(nav: nav);
            sim.Rounds.Enabled = true;

            // Fresh Round-1 Tohno at 0/0 (SchizoRouteActive == false) launches Round 10 Mansion via F10.
            var shiki = sim.Spawn(0, Vector2.Zero, 2000f, 340f, Loadouts.TohnoShiki);
            sim.Spawn(1, new Vector2(400f, 0f), 2000f, 340f, Loadouts.Ikki);
            var d = TohnoShikiD.Of(shiki);
            var eyes = TohnoShikiCombo.Of(shiki);
            Assert.IsFalse(d.SchizoRouteActive);
            Assert.AreEqual(TohnoEvolution.None, d.Evolution);

            sim.StartTohnoMansionEventRound(showBriefing: false);
            sim.Rounds.BuyTimeRemaining = 0f;
            SimTest.StepSeconds(sim, 1.0f);

            Assert.IsTrue(sim.Rounds.TohnoMansionEvent.Active, "Mansion Event must remain active.");
            Assert.IsFalse(sim.Rounds.TohnoMansionEvent.FinaleActive, "Mansion Event must not immediately enter defeat finale.");
            Assert.AreEqual(TohnoEvolution.None, d.Evolution, "F10 Mansion start from 0/0 must NOT trigger Round-6 Pure Nanaya auto-evolution.");
            Assert.IsFalse(d.IsPureNanayaAwakening, "Pure Nanaya awakening cutscene must not start on Mansion launch.");
            Assert.IsTrue(d.SchizoRouteActive, "F10 Mansion start must place trigger Tohno onto Schizo Route.");
            Assert.IsTrue(TohnoShikiCombo.IsLockedOn(shiki), "Trigger Tohno must have Mystic Eyes locked ON.");

            // Re-launching from F10 after PureNanaya evolution + exhausted eyes must also reset cleanly without instant defeat.
            d.CompleteEvolution(sim, shiki, TohnoEvolution.PureNanaya, playAwakening: false);
            eyes.PermanentVisionRadius = eyes.MinVisionRadius;
            sim.StartTohnoMansionEventRound(showBriefing: false);
            sim.Rounds.BuyTimeRemaining = 0f;
            SimTest.StepSeconds(sim, 1.0f);

            Assert.IsTrue(sim.Rounds.TohnoMansionEvent.Active);
            Assert.IsFalse(sim.Rounds.TohnoMansionEvent.FinaleActive, "Exhausted eyes must be restored on F10 restart so finale doesn't instant-proc.");
            Assert.AreEqual(TohnoEvolution.None, d.Evolution);
            Assert.Greater(sim.GetUnitVision(shiki).MaxRadius, TohnoMansionEventState.DefaultVisionCap + 400f);
        }

        [Test]
        public void Round10TohnoMansion_BlocksAllHeroCombosAndAllMasterUsage()
        {
            var sim = new Simulation(isAuthority: true, nav: cachedFuyukiNav);
            var shiki = sim.Spawn(0, new Vector2(-5300f, 630f), 2000f, 340f, Loadouts.TohnoShiki);
            var rin = sim.SpawnMaster(shiki, Loadouts.Rin);
            rin.MasterUpgraded = true;
            var allyHei = sim.Spawn(0, new Vector2(-5220f, 630f), 2000f, 340f, Loadouts.Hei);
            var shiro = sim.SpawnMaster(allyHei, Loadouts.Shiro);
            shiro.MasterUpgraded = true;
            var enemyIkki = sim.Spawn(1, new Vector2(7280f, 4096f), 2000f, 340f, Loadouts.Ikki);
            var kiritsugu = sim.SpawnMaster(enemyIkki, Loadouts.Kiritsugu);
            var rohan = sim.Spawn(1, new Vector2(7200f, 4096f), 2000f, 340f, Loadouts.Rohan);
            var rohanRin = sim.SpawnMaster(rohan, Loadouts.Rin);
            rohanRin.MasterUpgraded = true;

            sim.StartMatch(
                team0Spawn: new Vector2(-5305f, 633f),
                team1Spawn: new Vector2(7286f, 4096f),
                startRoundImmediately: true,
                buyTime: 0f,
                zoneActivationDelay: RoundState.DefaultZoneActivationDelay,
                zoneRngSeed: 54321u);

            Assert.IsTrue(sim.GiveHeroRelic(allyHei));
            Assert.IsTrue(sim.GiveHeroRelic(enemyIkki));
            Assert.IsTrue(sim.GiveHeroRelic(rohan));
            sim.SyncZelretchSword(rin);
            sim.SyncZelretchSword(rohanRin);

            sim.StartTohnoMansionEventRound(showBriefing: false);
            Assert.IsTrue(sim.Rounds.InBuyPhase, "Mansion must start in the 5 s buy phase.");
            Assert.IsFalse(sim.Apply(rohan, Order.Cast(0, rohan.Position).WithMaster(true)),
                "Even Rohan's Master orders must wait until the 5 s Mansion buy phase finishes.");
            sim.Rounds.BuyTimeRemaining = 0f;
            Assert.IsTrue(sim.Rounds.TohnoMansionEvent.Active);

            // 1. Hero G combos are completely blocked for every hero, while Tohno's D stance toggle & F Mystic Eyes stay allowed.
            int heiComboIdx = SimTest.AbilityIndex<HeiCombo>(allyHei);
            int ikkiComboIdx = SimTest.AbilityIndex<IkkiCombo>(enemyIkki);
            int tohnoDIdx = SimTest.AbilityIndex<TohnoShikiD>(shiki);
            int tohnoEyesIdx = SimTest.AbilityIndex<TohnoShikiCombo>(shiki);

            Assert.IsTrue(sim.IsAbilityBlockedInDuel(allyHei, allyHei.Abilities[heiComboIdx]));
            Assert.IsTrue(sim.IsAbilityBlockedInDuel(enemyIkki, enemyIkki.Abilities[ikkiComboIdx]));
            Assert.IsFalse(allyHei.Abilities[heiComboIdx].CanUseInCurrentState(sim, allyHei));
            Assert.IsFalse(enemyIkki.Abilities[ikkiComboIdx].CanUseInCurrentState(sim, enemyIkki));
            Assert.IsFalse(sim.Apply(allyHei, Order.Cast(heiComboIdx, allyHei.Position)));
            Assert.IsFalse(sim.Apply(enemyIkki, Order.Cast(ikkiComboIdx, enemyIkki.Position)));
            Assert.IsFalse(sim.IsAbilityBlockedInDuel(shiki, shiki.Abilities[tohnoDIdx]), "Tohno stance swap D must remain usable.");
            Assert.IsFalse(sim.IsAbilityBlockedInDuel(shiki, shiki.Abilities[tohnoEyesIdx]), "Tohno Mystic Eyes F must not be flagged as a G combo.");

            // 2. All Masters (seals Q/W/E/D, active abilities F/R, Shirou Projection, direct/ForMaster orders, Master passive toggles, and Rin's ZelretchSword) are locked.
            Unit[] allMasters = { rin, shiro, kiritsugu };
            for (int m = 0; m < allMasters.Length; m++)
            {
                var master = allMasters[m];
                for (int a = 0; a < master.Abilities.Count; a++)
                {
                    var ab = sim.ActiveForm(master, a);
                    if (ab is MasterAbilityBase)
                    {
                        Assert.IsTrue(sim.IsMasterAbilityLockedInDuel(master, ab), $"{master.Loadout} ability {a} must be locked during Round 10 Mansion.");
                        Assert.IsFalse(ab.CanUseInCurrentState(sim, master), $"{master.Loadout} ability {a} must not be usable during Round 10 Mansion.");
                    }
                }
                Assert.IsFalse(sim.Apply(master, Order.Cast(0, shiki.Position)), $"Direct Master order on {master.Loadout} must be rejected.");
                Assert.IsFalse(MasterCore.Activate(sim, master, 5f, shiki.Position), $"MasterCore.Activate must refuse to manifest {master.Loadout} in Mansion.");
            }
            Assert.IsFalse(sim.Apply(shiki, Order.Cast(0, shiki.Position).WithMaster(true)), "ForMaster seal order must be rejected in Mansion.");
            Assert.IsFalse(sim.Apply(enemyIkki, Order.Cast(4, shiki.Position).WithMaster(true)), "ForMaster F order must be rejected in Mansion.");
            Assert.IsFalse(sim.ToggleMasterPassive(shiki), "Rin Master passive toggle must be blocked during Mansion.");
            Assert.IsFalse(sim.SelectMasterRoute(allyHei, (int)ShiroRoute.Fate), "Shirou route switch must be blocked during Mansion.");

            var proj = ShiroProjection.Of(shiro);
            Assert.IsNotNull(proj);
            Assert.IsFalse(proj.CanStartProjection(sim, shiro, ItemId.BlinkDagger, out _), "Shirou Projection must be blocked during Mansion.");

            int zelSlot = shiki.FindItemSlot(ItemId.ZelretchSword);
            Assert.GreaterOrEqual(zelSlot, 0, "Rin hero should carry non-projected ZelretchSword.");
            Assert.IsTrue(sim.IsItemLockedInDuel(shiki, shiki.Inventory[zelSlot]), "Rin's non-projected ZelretchSword must be locked during Mansion.");
            Assert.IsFalse(sim.Apply(shiki, Order.UseItem(zelSlot, shiki.Position)), "Using Rin's ZelretchSword must be rejected during Mansion.");

            // 2b. Kishibe Rohan is exempt from the Mansion Master lock: seals, Master abilities, passive toggles, activation, and ZelretchSword remain usable (G combo stays blocked).
            int rohanComboIdx = SimTest.AbilityIndex<RohanCombo>(rohan);
            Assert.IsTrue(sim.IsAbilityBlockedInDuel(rohan, rohan.Abilities[rohanComboIdx]), "Rohan's own G combo stays blocked in Mansion.");
            Assert.IsFalse(sim.IsMasterBlockedInMansionEvent(rohan), "Rohan must be exempt from Mansion Master block.");
            Assert.IsFalse(sim.IsMasterBlockedInMansionEvent(rohanRin), "Rohan's Master must be exempt from Mansion Master block.");
            Assert.IsFalse(sim.IsMasterAbilityLockedInDuel(rohanRin, rohanRin.Abilities[0]), "Rohan's Master seals must remain unlocked in Mansion.");
            Assert.IsTrue(sim.ToggleMasterPassive(rohan), "Rohan's Rin passive toggle must remain usable in Mansion.");
            int rohanZelSlot = rohan.FindItemSlot(ItemId.ZelretchSword);
            Assert.GreaterOrEqual(rohanZelSlot, 0);
            Assert.IsFalse(sim.IsItemLockedInDuel(rohan, rohan.Inventory[rohanZelSlot]), "Rohan's Rin ZelretchSword must remain unlocked in Mansion.");
            rohanRin.MasterMana = rohanRin.MasterMaxMana;
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(0, rohan.Position).WithMaster(true)),
                "Rohan must be able to issue ForMaster orders in Round 10 Mansion after buy phase.");
            Assert.IsTrue(MasterCore.Activate(sim, rohanRin, 5f, rohan.Position),
                "Rohan's Master must be able to activate/manifest inside Round 10 Mansion.");

            // 3. Ending the Round 10 Mansion Event unlocks combos, Masters, and Rin's ZelretchSword on Round 11.
            sim.Rounds.TohnoMansionEvent.EndActive();
            Assert.IsFalse(sim.IsAbilityBlockedInDuel(allyHei, allyHei.Abilities[heiComboIdx]));
            Assert.IsFalse(sim.IsMasterAbilityLockedInDuel(rin, rin.Abilities[0]));
            Assert.IsFalse(sim.IsItemLockedInDuel(shiki, shiki.Inventory[zelSlot]));
        }

        [Test]
        public void Round10TohnoMansion_NoDashPassesThroughMansionWalls()
        {
            var nav = cachedFuyukiNav;
            // Solid South Wing Cross Wall sits at ly ∈ [-1664, -1600] along lx = 2200 (between x=1664 and door at x=2816).
            float wallSouthY = MapNavGrid.MansionCenter.Y + MapNavGrid.MansionSouthWingWallY;
            Vector2 southSide = new Vector2(MapNavGrid.MansionCenter.X + 2200f, wallSouthY - 190f);
            Vector2 northSide = new Vector2(MapNavGrid.MansionCenter.X + 2200f, wallSouthY + 310f);
            Assert.IsTrue(nav.IsWalkablePoint(southSide.X, southSide.Y), "South test point must be walkable inside Mansion");
            Assert.IsTrue(nav.IsWalkablePoint(northSide.X, northSide.Y), "North test point must be walkable inside Mansion");
            Assert.IsFalse(nav.TraceDashSegment(southSide, northSide, out _), "Mansion interior wall must block TraceDashSegment");

            var sim = new Simulation(isAuthority: true, nav: nav);
            sim.Rounds.Enabled = true;

            var shiki = sim.Spawn(0, southSide, 2000f, 340f, Loadouts.TohnoShiki);
            var bruno = sim.Spawn(0, southSide + new Vector2(96f, 0f), 2000f, 340f, Loadouts.Bruno);
            var ricardo = sim.Spawn(1, southSide + new Vector2(192f, 0f), 2000f, 340f, Loadouts.Ricardo);
            var rohan = sim.Spawn(1, southSide + new Vector2(288f, 0f), 2000f, 340f, Loadouts.Rohan);
            var hei = sim.Spawn(0, southSide + new Vector2(-96f, 0f), 2000f, 340f, Loadouts.Hei);
            sim.StartMatch(southSide, southSide + new Vector2(192f, 0f), startRoundImmediately: true, buyTime: 0f);
            sim.StartTohnoMansionEventRound(showBriefing: false);
            sim.Rounds.BuyTimeRemaining = 0f;
            Assert.IsTrue(sim.Rounds.TohnoMansionEvent.Active);
            Assert.IsTrue(sim.AreDashesBlockedByBuildings(shiki));

            // 1. StartDash PassThroughAndSettle (Bruno E) is downgraded to Stop and halts south of the wall.
            bruno.Position = southSide;
            int brunoE = SimTest.AbilityIndex<BrunoE>(bruno);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(brunoE, northSide)));
            SimTest.StepSeconds(sim, 0.70f);
            Assert.Less(bruno.Position.Y, wallSouthY + 1f, "PassThroughAndSettle StartDash (Bruno E) must not cross a Mansion wall");

            // 2. Rohan's Eraser terrain bypass must NOT allow dashes to cross Mansion walls either.
            rohan.Position = southSide;
            rohan.TalentMask |= (ushort)(1 << RohanTalents.WriteStory);
            var story = RohanStoryAbility.Of(rohan);
            Assert.IsNotNull(story);
            Assert.IsTrue(story.HandleDrawStroke(sim, rohan, southSide, RohanStoryAbility.OpEraseStart));
            Assert.IsTrue(story.HandleDrawStroke(sim, rohan, northSide, RohanStoryAbility.OpEraseMove));
            Assert.IsTrue(story.HandleDrawStroke(sim, rohan, northSide, RohanStoryAbility.OpLift));
            var directDash = DashParams.Default(60f);
            directDash.Duration = 0.50f;
            directDash.TerrainMode = DashTerrainMode.Stop;
            sim.StartDash(rohan, null, northSide, 2000f, directDash);
            SimTest.StepSeconds(sim, 0.45f);
            Assert.Less(rohan.Position.Y, wallSouthY + 1f, "Dashes must not pass Mansion walls even over Rohan's Eraser stroke");

            // 3. TohnoShikiR custom leap must stop at Mansion walls instead of leaping over them.
            shiki.Position = southSide;
            int shikiR = SimTest.AbilityIndex<TohnoShikiR>(shiki);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(shikiR, northSide)));
            SimTest.StepSeconds(sim, 2.00f);
            Assert.Less(shiki.Position.Y, wallSouthY + 1f, "TohnoShikiR leap must not pass through Mansion walls");

            // 4. RicardoE custom PointDash must stop at Mansion walls.
            ricardo.Position = southSide;
            ricardo.TalentMask |= (ushort)(1 << RicardoTalents.BrushItOff);
            int ricardoE = SimTest.AbilityIndex<RicardoE>(ricardo);
            Assert.IsTrue(sim.Apply(ricardo, Order.Cast(ricardoE, northSide)));
            SimTest.StepSeconds(sim, 1.00f);
            Assert.Less(ricardo.Position.Y, wallSouthY + 1f, "RicardoE point dash must not pass through Mansion walls");

            // 5. HeiW airborne grapple/glide must stop at Mansion walls instead of gliding over them.
            hei.Position = southSide;
            var heiW = HeiW.Of(hei);
            Assert.IsNotNull(heiW);
            heiW.ResumeAirGlide(sim, hei, heightAboveGround: 220f, velXY: new Vector2(0f, 1400f), velZ: 120f,
                zoneHint: MapNavGrid.ZoneMansion, compHint: 0);
            SimTest.StepSeconds(sim, 0.80f);
            Assert.Less(hei.Position.Y, wallSouthY + 1f, "HeiW airborne glide must not pass through Mansion walls");
        }

        [Test]
        public void Round10Mansion_DisablesTohnoSchizophreniaVisionsAndStackTicks_AndRoundTrips()
        {
            var nav = TestData.FuyukiNav();
            var sim = new Simulation(nav: nav);
            sim.Rounds.Enabled = true;

            var shiki = sim.Spawn(0, Vector2.Zero, 2000f, 340f, Loadouts.TohnoShiki);
            var ally = sim.Spawn(0, new Vector2(120f, 0f), 2000f, 340f, Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 340f, Loadouts.Zenitsu);
            var d = TohnoShikiD.Of(shiki);

            // Enter 3rd route beforehand with high Nanaya stacks, active vision, buff modifier, and elapsed passive timer.
            sim.StartRound();
            sim.Rounds.BuyTimeRemaining = 0f;
            d.TohnoStacks = 55;
            d.NanayaBaseStacks = 85;
            d.EnterSchizoRoute(sim, shiki);
            d.SchizoPassiveNanayaElapsed = 12f;
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.Heartbeat, forceSandbox: true));
            Assert.IsTrue(d.Schizophrenia.IsActive);
            Assert.IsTrue(d.SchizoRouteActive);
            Assert.IsTrue(sim.TryGetResourceBar(shiki, out _));
            Assert.IsTrue(sim.TryGetLocalIllusionState(shiki, out _));

            // Reaching Round 10 Mansion Event immediately shuts off personal Schizophrenia, clears active vision/HUD/buff,
            // and leaves ally contagious illusion slots untouched.
            sim.StartTohnoMansionEventRound(showBriefing: false);
            sim.Rounds.BuyTimeRemaining = 0f;
            var ev = sim.Rounds.TohnoMansionEvent;
            Assert.IsTrue(ev.Active);
            Assert.IsTrue(d.MansionEventReached, "Entering Round 10 Mansion Event must set MansionEventReached.");
            Assert.IsFalse(d.Schizophrenia.AutoTriggersEnabled, "Schizophrenia auto-triggers must turn off on Mansion Event.");
            Assert.IsFalse(d.Schizophrenia.IsActive, "Any active Schizophrenia vision must clear on Mansion Event entry.");
            Assert.IsFalse(sim.TryGetResourceBar(shiki, out _), "Nanaya/Tohno personality bar must hide in Mansion Event.");
            Assert.IsFalse(sim.TryGetLocalIllusionState(shiki, out _), "Ambient Schizophrenia illusion state must turn off for Tohno in Mansion Event.");
            Assert.IsFalse(((ILocalIllusionAbility)d).TryGetLocalIllusionState(shiki, out _));
            Assert.AreEqual(0f, d.SchizoPassiveNanayaElapsed, 1e-4f);
            Assert.IsNotNull(ev.FindIllusionSlot(ally.Id), "Tohno's ally must still keep their Mansion contagious illusion slot.");

            int nanayaAtStart = d.NanayaStacks(shiki);
            int tohnoAtStart = d.TohnoStacks;
            float baseCdAtStart = d.EffectiveSchizoPassiveBaseCooldown;

            // Non-sandbox vision & BigBob triggers must be rejected during Mansion Event.
            Assert.IsFalse(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.PhantomNanaya, ignoreAloneCheck: true, forceSandbox: false));
            Assert.IsFalse(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.AnemiaAttack, ignoreAloneCheck: true, forceSandbox: false));
            Assert.IsFalse(d.Schizophrenia.TryStartInvisibleBigBob(sim, shiki, d, forceSandbox: false));

            // Step 25 s (past normal 3.5..6 s vision trigger CD, 1 s Mystic Eyes Tohno tick, and 15 s passive Tohno tick)
            // plus cast skills and deal damage: zero visions spawn and zero Nanaya/Tohno stacks tick.
            int qIdx = SimTest.AbilityIndex<TohnoShikiQ>(shiki);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(qIdx, shiki.Position + new Vector2(0f, 300f))));
            sim.ApplyDamage(shiki, enemy, 1500f, bypassInvulnerability: true);
            for (int i = 0; i < 50; i++)
            {
                SimTest.StepSeconds(sim, 0.5f);
                Assert.IsFalse(d.Schizophrenia.IsActive, $"No Schizophrenia vision may spawn during Mansion Event (t={(i + 1) * 0.5f:0.0} s).");
                Assert.IsFalse(d.Schizophrenia.HasActiveFakeSquashes);
                Assert.IsFalse(d.Schizophrenia.HasActiveBigBob);
            }
            Assert.AreEqual(nanayaAtStart, d.NanayaStacks(shiki), "Nanaya stacks must not tick during Mansion Event.");
            Assert.AreEqual(tohnoAtStart, d.TohnoStacks, "Tohno stacks must not tick during Mansion Event.");
            Assert.AreEqual(0f, d.SchizoPassiveNanayaElapsed, 1e-4f, "Passive Nanaya timer must stay at 0.");
            Assert.AreEqual(baseCdAtStart, d.EffectiveSchizoPassiveBaseCooldown, 1e-4f, "Damage in Mansion Event must not touch Schizo passive CD.");

            // Snapshot round-trip preserves MansionEventReached and suppressed client-side illusion/bar state.
            var clone = new Simulation(nav: nav);
            RoundTrip(sim, clone);
            var cloneShiki = clone.GetUnit(shiki.Id);
            var cloneD = TohnoShikiD.Of(cloneShiki);
            Assert.IsTrue(cloneD.MansionEventReached);
            Assert.IsFalse(clone.TryGetLocalIllusionState(cloneShiki, out _));
            Assert.IsFalse(clone.TryGetResourceBar(cloneShiki, out _));

            // Even if Mansion Event is force-ended without evolving (winner = -1) into a capture-zone round,
            // MansionEventReached keeps Schizophrenia and passive Nanaya ticks permanently disabled.
            sim.EndRound(-1, RoundEndReason.Forced);
            sim.StartRound();
            sim.Rounds.HasCaptureZone = true;
            sim.Rounds.ZoneCenter = Vector2.Zero;
            sim.Rounds.BuyTimeRemaining = 0f;
            sim.Rounds.ZoneActivationRemaining = 0f;
            Assert.IsTrue(sim.Rounds.IsCaptureZoneActive);
            Assert.AreEqual(TohnoEvolution.None, d.Evolution);
            SimTest.StepSeconds(sim, 15.0f);
            Assert.IsFalse(d.Schizophrenia.IsActive, "Schizophrenia must stay disabled even after Mansion Event exits.");
            Assert.AreEqual(nanayaAtStart, d.NanayaStacks(shiki), "Passive Nanaya timer must stay disabled after Mansion Event.");
            Assert.AreEqual(0f, d.SchizoPassiveNanayaElapsed, 1e-4f);
        }

        [Test]
        public void Round8Duel_VoidMirror_FindsAlliedVoidHero_ClearLobbyPlacement_AndDisappearsOnVoidEscapeHold()
        {
            var sim = new Simulation(isAuthority: true, nav: cachedFuyukiNav);
            var shiki = sim.Spawn(0, new Vector2(-5300f, 630f), 2000f, 340f, Loadouts.TohnoShiki);
            var allyA = sim.Spawn(0, new Vector2(-5220f, 630f), 2000f, 340f, Loadouts.Ikki);
            var allyB = sim.Spawn(0, new Vector2(-5140f, 630f), 2000f, 340f, Loadouts.Vespa);
            var enemy = sim.Spawn(1, new Vector2(7280f, 4096f), 2000f, 340f, Loadouts.Zenitsu);

            sim.StartMatch(
                team0Spawn: new Vector2(-5305f, 633f),
                team1Spawn: new Vector2(7286f, 4096f),
                startRoundImmediately: true,
                buyTime: 0f,
                zoneActivationDelay: RoundState.DefaultZoneActivationDelay,
                zoneRngSeed: 77777u);

            // Mirror stand positions in both lobbies must be walkable, clear of merchant/seal, and outside spawn ring.
            for (int team = 0; team < 2; team++)
            {
                var stand = MapNavGrid.DuelLobbyVoidMirrorStandCenter(team);
                Assert.AreEqual(MapNavGrid.DuelLobbyZone(team), cachedFuyukiNav.ZoneId(stand.X, stand.Y),
                    $"Team {team} mirror stand must lie inside its Duel Lobby zone.");
                cachedFuyukiNav.CellOf(stand.X, stand.Y, out int col, out int row);
                Assert.IsTrue(cachedFuyukiNav.IsCellTraversable(col, row),
                    $"Team {team} mirror stand must be walkable.");
                Assert.IsFalse(MapNavGrid.IsInsideDuelMerchantStall(team, stand.X, stand.Y),
                    $"Team {team} mirror stand must not overlap the Pig Merchant stall.");
                Assert.IsFalse(DuelState.IsOnTeamSeal(team, stand),
                    $"Team {team} mirror stand must not overlap the Entry Seal.");
                Assert.IsFalse(DuelState.IsNearTeamVoidMirror(team, DuelState.LobbySpawnOriginOf(team)),
                    $"Team {team} heroes must not spawn already inside the Void Mirror trigger ring.");
            }

            var d = TohnoShikiD.Of(shiki);
            d.TohnoStacks = 50;
            d.NanayaBaseStacks = 50;
            d.EnterSchizoRoute(sim, shiki);

            sim.StartDuelEventRound(showBriefing: false);
            Assert.IsTrue(d.VoidTrial.IsActive, "Schizo Tohno must enter Round 8 Void Mansion trial.");
            Assert.AreEqual(DuelState.VoidMirrorEnabled, sim.Rounds.Duel.IsVoidMirrorActive, "Void Mirror active flag must respect DuelState.VoidMirrorEnabled.");
            Assert.AreSame(shiki, sim.FindTeamVoidMansionHero(0, excludeUnitId: allyA.Id),
                "Allies must resolve Tohno as their team's active Void Mansion hero.");
            Assert.IsNull(sim.FindTeamVoidMansionHero(0, excludeUnitId: shiki.Id),
                "Tohno himself must be excluded when excludeUnitId matches him.");
            Assert.IsNull(sim.FindTeamVoidMansionHero(1, excludeUnitId: enemy.Id),
                "Enemies must never see the opposing team's Void Mansion hero.");

            // AFK/pacing decoy of Tohno must stand in Team 0's Duel waiting room while real Tohno is in Void Trial.
            Assert.GreaterOrEqual(d.VoidTrial.LobbyDecoyUnitId, 0, "Round 8 Void Trial must spawn an AFK lobby decoy for Tohno.");
            var decoy = sim.GetUnit(d.VoidTrial.LobbyDecoyUnitId);
            Assert.IsNotNull(decoy);
            Assert.IsTrue(decoy.IsAlive);
            Assert.AreEqual(UnitKind.Decoy, decoy.Kind);
            Assert.AreEqual(Loadouts.HeroDecoy, decoy.Loadout);
            Assert.AreEqual(shiki.Id, decoy.OwnerUnitId);
            Assert.IsTrue(DuelState.IsInTeamLobby(0, decoy.Position), "Tohno lobby decoy must spawn inside Team 0's Duel waiting room.");
            Assert.AreSame(shiki, sim.GetMasterTargetHero(decoy), "Lobby decoy must resolve to Tohno during Selection.");

            // Ally A walks up to the Void Mirror during Selection; decoy occasionally paces clear of Seal.
            var stand0 = MapNavGrid.DuelLobbyVoidMirrorStandCenter(0);
            var decoyStartPos = decoy.Position;
            Assert.IsTrue(sim.Apply(allyA, Order.Move(stand0)));
            Assert.IsTrue(sim.Apply(allyB, Order.Move(MapNavGrid.DuelLobby0SealCenter)));
            SimTest.StepSeconds(sim, 10.0f);
            Assert.IsTrue(DuelState.IsNearTeamVoidMirror(0, allyA.Position),
                "Ally A must be able to walk into the Void Mirror viewing ring during Selection.");
            Assert.IsTrue(DuelState.IsInTeamLobby(0, decoy.Position), "AFK lobby decoy must stay inside Team 0's Duel waiting room.");
            Assert.IsFalse(DuelState.IsOnTeamSeal(0, decoy.Position), "AFK lobby decoy must never step onto the Duel Entry Seal.");
            Assert.Less(Vector2.Distance(decoyStartPos, decoy.Position), 1f, "AFK lobby decoy must stand still in the waiting room.");

            // Start Duel (allyB fights enemy, allyA stays benched at the mirror).
            sim.SkipDuelEventTimer(); // Selection -> Intro
            Assert.AreEqual(DuelState.VoidMirrorEnabled, sim.Rounds.Duel.IsVoidMirrorActive);
            sim.SkipDuelEventTimer(); // Intro -> Fighting
            Assert.IsTrue(sim.Rounds.Duel.IsFighting);
            Assert.AreEqual(DuelState.VoidMirrorEnabled, sim.Rounds.Duel.IsVoidMirrorActive);
            Assert.AreEqual(allyB.Id, sim.Rounds.Duel.Duelist0Id);
            Assert.AreSame(shiki, sim.GetMasterTargetHero(decoy), "Lobby decoy must keep resolving to Tohno (not the active Duelist) during Fighting.");
            Assert.IsTrue(DuelState.IsNearTeamVoidMirror(0, allyA.Position),
                "Benched Ally A must remain standing near the mirror when Fighting starts.");

            // Snapshot sync exposes the exact same Void Mansion hero, door sequence, and lobby decoy to remote allies.
            var clone = new Simulation(isAuthority: false, nav: cachedFuyukiNav);
            RoundTrip(sim, clone);
            Assert.AreEqual(DuelState.VoidMirrorEnabled, clone.Rounds.Duel.IsVoidMirrorActive);
            var cloneShiki = clone.FindTeamVoidMansionHero(0, excludeUnitId: allyA.Id);
            Assert.IsNotNull(cloneShiki);
            Assert.AreEqual(shiki.Id, cloneShiki.Id);
            var cloneD = TohnoShikiD.Of(cloneShiki);
            Assert.AreEqual(decoy.Id, cloneD.VoidTrial.LobbyDecoyUnitId, "Snapshot must preserve LobbyDecoyUnitId.");
            var cloneDecoy = clone.GetUnit(decoy.Id);
            Assert.IsNotNull(cloneDecoy);
            Assert.IsTrue(cloneDecoy.IsAlive);
            Assert.AreSame(cloneShiki, clone.GetMasterTargetHero(cloneDecoy));
            var vt = (IVoidTrialAbility)cloneD;
            var doors = new VoidSequenceDoorViewState[24];
            Assert.Greater(vt.CopyVoidSequenceDoors(cloneShiki, doors), 0,
                "Remote client snapshot must preserve all Void Mansion sequence doors for the mirror map.");

            // Exiting Void Trial despawns the lobby decoy and snaps real Tohno smoothly onto the decoy's last lobby spot.
            var decoyPosBeforeExit = decoy.Position;
            d.VoidTrial.ExitImmediate(sim, shiki);
            Assert.AreEqual(-1, d.VoidTrial.LobbyDecoyUnitId);
            Assert.IsFalse(decoy.IsAlive, "Lobby decoy must despawn when Tohno returns from Void Trial.");
            Assert.LessOrEqual(Vector2.Distance(shiki.Position, decoyPosBeforeExit), 100f,
                "Returning Tohno should take over seamlessly near his lobby decoy's last position.");

            // Re-enter Void Trial to verify Duel finishes immediately into Round 9 with NO freeze for other players,
            // while Tohno keeps his 30 s escape countdown and an AFK pacing decoy stands on Fuyuki Team 0 base.
            Assert.IsTrue(d.VoidTrial.TryEnter(sim, shiki, d, forceSandbox: false));
            sim.ApplyDamage(allyB, enemy, 9999f, bypassInvulnerability: true);
            SimTest.StepSeconds(sim, RoundState.DefeatConfirmDuration + 0.15f);
            Assert.IsFalse(sim.Rounds.Duel.IsVoidEscapeHold, "Other players must NOT freeze in VoidEscapeHold after Duel finishes.");
            Assert.IsFalse(sim.Rounds.Duel.IsActive, "Duel must finish immediately into Round 9.");
            Assert.AreEqual(9, sim.Rounds.RoundNumber, "Round 9 must start immediately while Tohno finishes Void.");
            Assert.IsTrue(d.VoidTrial.IsActive && d.VoidTrial.EscapeCountdownActive, "Tohno must keep running Void Trial with 30 s countdown into Round 9.");
            Assert.GreaterOrEqual(d.VoidTrial.LobbyDecoyUnitId, 0, "An AFK base decoy must spawn on Fuyuki base during Round 9.");
            var baseDecoy = sim.GetUnit(d.VoidTrial.LobbyDecoyUnitId);
            Assert.IsNotNull(baseDecoy);
            Assert.IsTrue(baseDecoy.IsAlive);
            Assert.LessOrEqual(Vector2.Distance(baseDecoy.Position, sim.Rounds.SpawnOf(0)), RoundState.BaseShopRadius,
                "AFK base decoy must stand on Team 0's Fuyuki base.");
            Assert.IsTrue(sim.Apply(allyA, Order.Move(sim.Rounds.SpawnOf(0) + new Vector2(120f, 0f))),
                "Other players must be completely free to move in Round 9.");

            // Exiting Void Trial during Round 9 despawns the base decoy and snaps real Tohno smoothly onto base decoy's spot.
            var baseDecoyPos = baseDecoy.Position;
            d.VoidTrial.ExitImmediate(sim, shiki);
            Assert.IsFalse(baseDecoy.IsAlive, "Base decoy must despawn when Tohno returns from Void.");
            Assert.LessOrEqual(Vector2.Distance(shiki.Position, baseDecoyPos), 100f,
                "Returning Tohno must take over seamlessly at the AFK base decoy's position on Fuyuki.");
        }

        [Test]
        public void Round10Mansion_5sBuyPhasePause_AllowsBaseShopAndRelic_BlocksMovementCombatAndCrossRoomTransfer()
        {
            var nav = TestData.FuyukiNav();
            var sim = new Simulation(nav: nav);
            sim.Rounds.Enabled = true;

            var shiki = sim.Spawn(0, Vector2.Zero, 2000f, 340f, Loadouts.TohnoShiki);
            var ally = sim.Spawn(0, new Vector2(120f, 0f), 2000f, 340f, Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 340f, Loadouts.Zenitsu);
            var d = TohnoShikiD.Of(shiki);
            d.TohnoStacks = 50;
            d.NanayaBaseStacks = 50;
            d.EnterSchizoRoute(sim, shiki);

            sim.StartTohnoMansionEventRound(showBriefing: false);
            var ev = sim.Rounds.TohnoMansionEvent;
            Assert.IsTrue(ev.Active);
            Assert.IsTrue(sim.Rounds.InBuyPhase, "Round 10 Mansion Event must start with a 5 s Buy Phase pause.");
            Assert.AreEqual(TohnoMansionEventState.MansionBuyTimeDuration, sim.Rounds.BuyTimeRemaining, 0.05f);

            // Every hero in Mansion has Base Shop + Own Base access during the 5 s pause (1x pricing, base-only items, Hero Relic, stash).
            Assert.IsTrue(sim.IsPhysicallyInOwnBase(shiki));
            Assert.IsTrue(sim.IsInOwnBase(ally));
            Assert.IsTrue(sim.IsInBaseShop(enemy));

            ally.Gold = 50000;
            ItemId shareableBaseItem = ItemId.None;
            for (int i = 0; i < ItemCatalog.BaseShopItems.Length; i++)
            {
                var cand = ItemCatalog.BaseShopItems[i];
                if (ItemCatalog.IsShareable(cand) && ItemCatalog.Cost(cand) > 0)
                {
                    shareableBaseItem = cand;
                    break;
                }
            }
            Assert.AreNotEqual(ItemId.None, shareableBaseItem);
            int goldBefore = ally.Gold;
            Assert.IsTrue(sim.BuyShopItem(ally, shareableBaseItem), "Hero must be able to buy Base Shop items during Mansion 5 s pause.");
            Assert.AreEqual(goldBefore - sim.GetBaseShopBaseCost(ally, shareableBaseItem), ally.Gold,
                "Base Shop purchases during Mansion pause must use 1x base pricing (no 1.5x remote surcharge).");
            Assert.IsTrue(sim.BuyHeroRelic(ally), "Hero must be able to buy their Hero Relic during Mansion 5 s pause.");

            // Item transfers between former teammates are disabled during Mansion FFA Buy Phase (no allies).
            Assert.IsFalse(sim.CanTransferItem(ally, 0, shiki, out var transferReason, wholeStack: false));
            Assert.AreEqual(ItemTransferFailReason.InvalidUnit, transferReason);

            // Movement, attacks, and items stay frozen in place (never clamped toward Fuyuki spawn), and timers/eyes do not tick.
            Vector2 shikiSpawn = shiki.Position;
            Vector2 allySpawn = ally.Position;
            float eyesBefore = sim.GetUnitVision(shiki).MaxRadius;
            Assert.IsFalse(sim.Apply(shiki, Order.Move(shikiSpawn + new Vector2(300f, 0f))),
                "Movement must be blocked during Mansion 5 s Buy Phase pause.");
            Assert.IsFalse(sim.Apply(ally, Order.AttackMove(enemy.Position)),
                "AttackMove must be blocked during Mansion 5 s Buy Phase pause.");
            Assert.IsFalse(sim.Apply(ally, Order.UseItem(0, allySpawn)),
                "UseItem must be blocked during Mansion 5 s Buy Phase pause.");
            SimTest.StepSeconds(sim, 2.5f);
            Assert.AreEqual(shikiSpawn, shiki.Position);
            Assert.AreEqual(allySpawn, ally.Position);
            Assert.AreEqual(TohnoMansionEventState.Phase1Duration, sim.Rounds.Remaining, 1e-3f,
                "Phase 1 timer must not tick during Mansion Buy Phase pause.");
            Assert.AreEqual(eyesBefore, sim.GetUnitVision(shiki).MaxRadius, 1e-2f,
                "Tohno Mystic Eyes vision must not erode during Mansion Buy Phase pause.");

            // Once 5 s elapse, Buy Phase ends, Base Shop closes, and heroes can move freely in the Mansion.
            SimTest.StepSeconds(sim, 2.75f);
            Assert.IsFalse(sim.Rounds.InBuyPhase, "Mansion Buy Phase must end after 5 s.");
            Assert.IsFalse(sim.IsInBaseShop(ally), "Base Shop access must close immediately after Mansion Buy Phase.");
            Assert.IsTrue(sim.Apply(shiki, Order.Move(shikiSpawn + new Vector2(0f, 220f))),
                "Movement in the Mansion must unlock once the 5 s Buy Phase ends.");
        }

        [Test]
        public void CaptureZone_RestoresAfterRound10MansionEvent_AndRound8DuelVoidHold()
        {
            var nav = TestData.FuyukiNav();
            var sim = new Simulation(nav: nav);
            Vector2 s0 = new Vector2(-3800f, -600f);
            Vector2 s1 = new Vector2(3800f, 600f);
            var shiki = sim.Spawn(0, s0, 2000f, 340f, Loadouts.TohnoShiki);
            var ally = sim.Spawn(0, s0 + new Vector2(100f, 0f), 2000f, 340f, Loadouts.Ikki);
            var enemy = sim.Spawn(1, s1, 2000f, 340f, Loadouts.Zenitsu);
            sim.StartMatch(s0, s1, buyTime: 0f, zoneActivationDelay: 10f);
            Assert.IsTrue(sim.Rounds.HasCaptureZone, "Normal match must start with capture zone enabled.");

            // 1) Round 10 Tohno Mansion Event disables capture zone during Round 10, then Round 11 MUST restore it (including across mid-event snapshot).
            var d = TohnoShikiD.Of(shiki);
            d.TohnoStacks = 50;
            d.NanayaBaseStacks = 50;
            d.EnterSchizoRoute(sim, shiki);
            sim.StartTohnoMansionEventRound(showBriefing: false);
            Assert.IsTrue(sim.Rounds.TohnoMansionEvent.Active);
            Assert.IsFalse(sim.Rounds.HasCaptureZone, "Round 10 Mansion Event must hide capture zone.");

            var restored = new Simulation(nav: nav);
            restored.Rounds.ConfigureCaptureZone(s0, s1, fixedCenter: null, grid: null, nav: nav, activationDelay: 10f);
            RoundTrip(sim, restored);
            Assert.IsTrue(restored.Rounds.TohnoMansionEvent.Active);
            Assert.IsFalse(restored.Rounds.HasCaptureZone);

            restored.EndRound(0, RoundEndReason.Elimination);
            // Skip Mansion Finale movie if entered.
            if (restored.Rounds.TohnoMansionEvent.FinaleActive)
                Assert.IsTrue(restored.SkipTohnoMansionTimer());
            SimTest.StepSeconds(restored, 0.25f);
            Assert.AreEqual(11, restored.Rounds.RoundNumber);
            Assert.IsFalse(restored.Rounds.TohnoMansionEvent.Active);
            Assert.IsTrue(restored.Rounds.HasCaptureZone, "Round 11 after Tohno Mansion Event MUST restore HasCaptureZone.");
            Assert.AreEqual(10f, restored.Rounds.ZoneActivationDuration, 1e-3f);
            Assert.GreaterOrEqual(restored.Rounds.ZoneColumn, 0, "Round 11 must pick a valid capture-zone column.");
            SimTest.StepSeconds(restored, 10.25f);
            Assert.IsTrue(restored.Rounds.IsCaptureZoneActive, "Round 11 capture zone must activate after delay.");

            // 2) RestartRound during Round 10 Mansion Event must also restore HasCaptureZone cleanly.
            var sim2 = new Simulation(nav: nav);
            var shiki2 = sim2.Spawn(0, s0, 2000f, 340f, Loadouts.TohnoShiki);
            var ally2 = sim2.Spawn(0, s0 + new Vector2(100f, 0f), 2000f, 340f, Loadouts.Ikki);
            var enemy2 = sim2.Spawn(1, s1, 2000f, 340f, Loadouts.Zenitsu);
            sim2.StartMatch(s0, s1, buyTime: 0f, zoneActivationDelay: 10f);
            var d2 = TohnoShikiD.Of(shiki2);
            d2.TohnoStacks = 50;
            d2.NanayaBaseStacks = 50;
            d2.EnterSchizoRoute(sim2, shiki2);
            sim2.StartDuelEventRound(showBriefing: false);
            Assert.IsTrue(d2.VoidTrial.IsActive, "Schizo Tohno must enter Round 8 Void Trial.");
            Assert.IsTrue(sim2.SkipDuelEventTimer(), "Skip Duel Selection into Intro.");
            SimTest.StepSeconds(sim2, DuelState.IntroDuration + 0.1f);
            Assert.IsTrue(sim2.Rounds.Duel.IsFighting);

            // End Round 8 Duel while Tohno is in Void -> Round 9 MUST restore normal capture zone & activation delay.
            sim2.ApplyDamage(ally2, enemy2, enemy2.MaxHealth * 10f, bypassInvulnerability: true);
            SimTest.StepSeconds(sim2, RoundState.DefeatConfirmDuration + 0.25f);
            Assert.AreEqual(9, sim2.Rounds.RoundNumber);
            Assert.IsFalse(sim2.Rounds.Duel.IsActive);
            Assert.IsTrue(sim2.Rounds.HasCaptureZone, "Round 9 after Round 8 Duel + Void Trial MUST restore HasCaptureZone.");
            Assert.AreEqual(10f, sim2.Rounds.ZoneActivationDuration, 1e-3f);
            Assert.GreaterOrEqual(sim2.Rounds.ZoneColumn, 0);
        }

        [Test]
        public void MansionWinner_ReceivesNonTransferableNanatsuyoru_WhichSlicesBuildingAndSyncsSnapshot()
        {
            var nav = cachedFuyukiNav;
            Assert.IsTrue(nav != null && nav.IsLoaded, "fuyuki.nav must load.");

            var sim = new Simulation(nav: nav);
            var s0 = new Vector2(-1200f, 0f);
            var s1 = new Vector2(1200f, 0f);
            var shiki = sim.Spawn(0, s0, 2000f, 340f, Loadouts.TohnoShiki);
            var ikki = sim.Spawn(0, s0 + new Vector2(120f, 0f), 2000f, 340f, Loadouts.Ikki);
            var enemy = sim.Spawn(1, s1, 2000f, 340f, Loadouts.Zenitsu);
            sim.StartMatch(s0, s1, buyTime: 0f);

            sim.StartTohnoMansionEventRound(showBriefing: false);
            Assert.IsTrue(sim.SkipTohnoMansionTimer(), "Skip buy phase.");
            Assert.IsTrue(sim.Rounds.TohnoMansionEvent.Active);

            // Kill Shiki and Enemy so Ikki is the sole FFA survivor.
            sim.ApplyDamage(ikki, shiki, shiki.MaxHealth * 10f, bypassInvulnerability: true);
            sim.ApplyDamage(ikki, enemy, enemy.MaxHealth * 10f, bypassInvulnerability: true);
            SimTest.StepSeconds(sim, 0.25f);
            Assert.IsTrue(sim.Rounds.TohnoMansionEvent.FinaleActive, "Mansion finale must start with 1 survivor.");
            Assert.AreEqual(ikki.Id, sim.Rounds.TohnoMansionEvent.WinnerUnitId);

            // Snapshot during finale preserves WinnerUnitId.
            var restored = new Simulation(nav: nav);
            RoundTrip(sim, restored);
            Assert.AreEqual(ikki.Id, restored.Rounds.TohnoMansionEvent.WinnerUnitId);

            // Complete finale -> Ikki receives Nanatsuyoru.
            Assert.IsTrue(restored.SkipTohnoMansionTimer());
            SimTest.StepSeconds(restored, 0.25f);
            var ikkiR = restored.GetUnit(ikki.Id);
            int slot = ikkiR.FindItemSlot(ItemId.Nanatsuyoru);
            Assert.GreaterOrEqual(slot, 0, "Mansion FFA winner must receive ItemId.Nanatsuyoru.");
            Assert.IsFalse(ItemCatalog.IsShareable(ItemId.Nanatsuyoru));
            Assert.IsFalse(ItemCatalog.IsDroppable(ItemId.Nanatsuyoru));
            Assert.IsFalse(ItemCatalog.IsSellable(ItemId.Nanatsuyoru));

            // Transferring to ally must fail with NotShareable.
            var shikiR = restored.GetUnit(shiki.Id);
            Assert.IsFalse(restored.CanTransferItem(ikkiR, slot, shikiR, out var transferReason));
            Assert.AreEqual(ItemTransferFailReason.NotShareable, transferReason);

            // Find any sliceable ZoneArena building with valid opposite-side street exits and slice it with Nanatsuyoru.
            MapBuildingDef targetB = null;
            Vector2 standPos = default;
            for (int i = 0; i < nav.Buildings.Length; i++)
            {
                var b = nav.Buildings[i];
                if (!BuildingRiftGeometry.CanSliceBuildingDef(restored, b)) continue;
                if (b.TryFindNearestExit(b.Center + new Vector2(b.ApproxRadius + 120f, 0f), out var ex, out _)
                    && Vector2.DistanceSquared(ex, b.Center) > 16f
                    && BuildingRiftGeometry.TryComputeSlice(restored, b, b.Center, Vector2.Normalize(b.Center - ex),
                        ItemCatalog.NanatsuyoruRiftHalfWidth, out _, out _, out _, out _, relaxProbeTolerance: true))
                {
                    targetB = b;
                    standPos = ex;
                    break;
                }
            }
            Assert.IsNotNull(targetB, "Fuyuki must contain at least one sliceable ZoneArena building.");

            // End Round 11 buy phase (and skip any deferred Satsujinki awakening freeze) and move Ikki next to the building.
            restored.Rounds.BuyTimeRemaining = 0f;
            if (TohnoShikiD.Of(shikiR) is TohnoShikiD sd && sd.IsSatsujinkiAwakening)
                SimTest.StepSeconds(restored, 14.0f);
            ikkiR.Position = standPos;
            Assert.IsTrue(restored.UseItem(ikkiR, slot, targetB.Center), "Any hero with Nanatsuyoru must be able to slice a Fuyuki building.");
            // Turn & execute if pending turn.
            SimTest.StepSeconds(restored, 0.35f);

            var riftMod = BuildingRiftModifier.Of(ikkiR);
            Assert.IsNotNull(riftMod, "Nanatsuyoru cast must create a BuildingRiftModifier on the caster.");
            Assert.IsTrue(riftMod.HasBuildingRift(targetB.Id));
            Assert.Greater(ikkiR.Inventory[slot].CooldownRemaining, ItemCatalog.NanatsuyoruCooldown - 1f, "Nanatsuyoru must enter 15 s cooldown.");
            Assert.IsTrue(restored.HasActiveTerrainBypass(ikkiR), "Caster must gain private terrain bypass through the sliced building.");
            Assert.IsFalse(restored.HasActiveTerrainBypass(shikiR), "Other heroes must NOT gain terrain bypass from someone else's Nanatsuyoru rift.");

            // Snapshot round-trip preserves BuildingRiftModifier cleanly.
            var mirror = new Simulation(nav: nav);
            RoundTrip(restored, mirror);
            var mirrorMod = BuildingRiftModifier.Of(mirror.GetUnit(ikki.Id));
            Assert.IsNotNull(mirrorMod);
            Assert.IsTrue(mirrorMod.HasBuildingRift(targetB.Id));
        }

        [Test]
        public void MansionFfa_DeadSpectatorSeesWholeMansion_AndLivingVisionRecoversOverTime()
        {
            var nav = cachedFuyukiNav;
            Assert.IsTrue(nav != null && nav.IsLoaded);

            var sim = new Simulation(nav: nav);
            var s0 = new Vector2(-1200f, 0f);
            var s1 = new Vector2(1200f, 0f);
            var shiki = sim.Spawn(0, s0, 2000f, 340f, Loadouts.TohnoShiki);
            var heroA = sim.Spawn(0, s0 + new Vector2(100f, 0f), 2000f, 340f, Loadouts.Ikki);
            var heroB = sim.Spawn(1, s1, 2000f, 340f, Loadouts.Zenitsu);
            sim.StartMatch(s0, s1, buyTime: 0f);

            sim.StartTohnoMansionEventRound(showBriefing: false);
            Assert.IsTrue(sim.SkipTohnoMansionTimer(), "Skip buy phase.");

            float visAtStart = sim.GetUnitVision(heroA).MaxRadius;
            Assert.AreEqual(TohnoMansionEventState.DefaultVisionCap, visAtStart, 1e-2f);

            // Advance 30 s -> vision cap debuff must gradually recover for living non-trigger heroes.
            SimTest.StepSeconds(sim, 30f);
            float visAfter30s = sim.GetUnitVision(heroA).MaxRadius;
            Assert.Greater(visAfter30s, visAtStart + 150f, "Mansion FFA vision cap must gradually recover over time.");
            Assert.LessOrEqual(visAfter30s, Simulation.HeroVisionRange + 1e-2f);

            // Kill heroA -> dead spectator sees all living heroes across the entire mansion regardless of fog/walls.
            sim.ApplyDamage(heroB, heroA, heroA.MaxHealth * 10f, bypassInvulnerability: true);
            Assert.IsFalse(heroA.IsAlive);
            Assert.IsTrue(sim.IsDeadMansionSpectator(heroA));
            Assert.IsTrue(sim.HasSightFor(heroA, heroB.Position), "Dead Mansion FFA player must have sight of any point in the mansion.");
            Assert.IsTrue(sim.IsVisibleTo(heroB, heroA), "Dead Mansion FFA player must see living fighters across the mansion.");
            Assert.IsTrue(sim.IsVisibleTo(shiki, heroA), "Dead Mansion FFA player must see Tohno across the mansion.");
        }

        [Test]
        public void SatsujinkiAlly_OpensDuelistOwnMasterInDuel()
        {
            var sim = new Simulation();
            var s0 = new Vector2(-1200f, 0f);
            var s1 = new Vector2(1200f, 0f);
            var shiki = sim.Spawn(0, s0, 2000f, 340f, Loadouts.TohnoShiki);
            var ally = sim.Spawn(0, s0 + new Vector2(120f, 0f), 2000f, 340f, Loadouts.Ikki);
            var enemy = sim.Spawn(1, s1, 2000f, 340f, Loadouts.Zenitsu);
            var allyMaster = sim.SpawnMaster(ally, Loadouts.Rin);
            sim.SpawnMaster(shiki, Loadouts.Len);
            sim.SpawnMaster(enemy, Loadouts.Rin);
            sim.StartMatch(s0, s1, buyTime: 0f);

            var d = TohnoShikiD.Of(shiki);
            d.CompleteEvolution(sim, shiki, TohnoEvolution.Satsujinki, playAwakening: false, deferAwakeningToNextRound: false);
            Assert.IsTrue(TohnoShikiD.IsSatsujinki(shiki));
            Assert.IsFalse(d.SchizoRouteActive);

            // Enter Duel with ally as team 0 Duelist and Satsujinki on bench.
            sim.StartDuelEventRound(showBriefing: false);
            AdvanceToFight(sim, ally, enemy);
            Assert.IsTrue(sim.Rounds.Duel.IsFighting);
            Assert.AreEqual(ally.Id, sim.Rounds.Duel.DuelistOf(0));

            Assert.IsFalse(sim.IsDuelistOwnMasterInDuel(allyMaster),
                "When Satsujinki is on the team, the allied Duelist's own Master must remain open as a replacement Master.");
        }

        [Test]
        public void SharedBuildingRiftPool_SatsujinkiEyesAndNanatsuyoruShareSightPassageAndEjection()
        {
            var nav = cachedFuyukiNav;
            Assert.IsTrue(nav != null && nav.IsLoaded);

            var sim = new Simulation(nav: nav);
            var s0 = new Vector2(-1200f, 0f);
            var s1 = new Vector2(1200f, 0f);
            var shiki = sim.Spawn(0, s0, 2000f, 340f, Loadouts.TohnoShiki);
            var trophyHolder = sim.Spawn(1, s1, 2000f, 340f, Loadouts.Ikki);
            var bystander = sim.Spawn(1, s1 + new Vector2(120f, 0f), 2000f, 340f, Loadouts.Zenitsu);
            sim.StartMatch(s0, s1, buyTime: 0f);

            var d = TohnoShikiD.Of(shiki);
            var eyes = TohnoShikiCombo.Of(shiki);
            d.CompleteEvolution(sim, shiki, TohnoEvolution.Satsujinki, playAwakening: false, deferAwakeningToNextRound: false);
            Assert.IsTrue(sim.GiveNanatsuyoruForTesting(trophyHolder));
            int knifeSlot = trophyHolder.FindItemSlot(ItemId.Nanatsuyoru);
            Assert.GreaterOrEqual(knifeSlot, 0);

            // Pick 2 distinct sliceable ZoneArena buildings with valid opposite-side street exits.
            MapBuildingDef bKnife = null, bSaju = null;
            Vector2 standKnife = default, standSaju = default;
            for (int i = 0; i < nav.Buildings.Length && bSaju == null; i++)
            {
                var b = nav.Buildings[i];
                if (!BuildingRiftGeometry.CanSliceBuildingDef(sim, b)) continue;
                if (b.TryFindNearestExit(b.Center + new Vector2(b.ApproxRadius + 120f, 0f), out var ex, out _)
                    && Vector2.DistanceSquared(ex, b.Center) > 16f
                    && BuildingRiftGeometry.TryComputeSlice(sim, b, b.Center, Vector2.Normalize(b.Center - ex),
                        ItemCatalog.NanatsuyoruRiftHalfWidth, out _, out _, out _, out _, relaxProbeTolerance: true))
                {
                    if (bKnife == null) { bKnife = b; standKnife = ex; }
                    else { bSaju = b; standSaju = ex; }
                }
            }
            Assert.IsNotNull(bKnife);
            Assert.IsNotNull(bSaju);

            // 1. Trophy holder slices bKnife -> trophy holder & Satsujinki (with Eyes ON) both access it;
            //    Satsujinki with Eyes OFF and bystander do NOT.
            trophyHolder.Position = standKnife;
            Assert.IsTrue(sim.UseItem(trophyHolder, knifeSlot, bKnife.Center));
            SimTest.StepSeconds(sim, 0.35f);
            var knifeRiftMod = BuildingRiftModifier.Of(trophyHolder);
            Assert.IsNotNull(knifeRiftMod);
            Assert.AreEqual(1, knifeRiftMod.Rifts.Count);
            var knifeCutPos = knifeRiftMod.Rifts[0].CutOrigin;

            Assert.IsTrue(sim.HasSharedBuildingRift(bKnife.Id));
            Assert.IsTrue(sim.IsPointInTerrainBypass(trophyHolder, knifeCutPos), "Trophy holder must traverse own Nanatsuyoru rift.");
            Assert.IsFalse(sim.IsPointInTerrainBypass(bystander, knifeCutPos), "Bystander without Nanatsuyoru must NOT traverse building rifts.");
            Assert.IsFalse(sim.IsPointInTerrainBypass(shiki, knifeCutPos), "Satsujinki with Eyes OFF must NOT access Nanatsuyoru rift.");

            // Open Satsujinki's Mystic Eyes -> Satsujinki can now see & traverse trophy holder's Nanatsuyoru rift!
            eyes.Execute(sim, shiki, default);
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki));
            Assert.IsTrue(BuildingRiftGeometry.CanAccessBuildingRifts(shiki));
            Assert.IsTrue(sim.IsPointInTerrainBypass(shiki, knifeCutPos), "Satsujinki with Eyes ON must share Nanatsuyoru building rifts.");

            // 2. Satsujinki slices bSaju -> BOTH Satsujinki (Eyes ON) and trophy holder traverse bSaju; bystander does NOT.
            shiki.Position = standSaju;
            var sajuDir = Vector2.Normalize(bSaju.Center - standSaju);
            Assert.IsTrue(eyes.TrySliceBuilding(sim, shiki, bSaju.Center, sajuDir));
            Assert.AreEqual(1, eyes.BuildingRifts.Count);
            var sajuCutPos = eyes.BuildingRifts[0].CutOrigin;

            Assert.IsTrue(sim.HasSharedBuildingRift(bSaju.Id));
            Assert.IsTrue(sim.IsPointInTerrainBypass(shiki, sajuCutPos), "Satsujinki with Eyes ON must traverse own rift.");
            Assert.IsTrue(sim.IsPointInTerrainBypass(trophyHolder, sajuCutPos), "Nanatsuyoru holder must see and traverse Satsujinki's building rift.");
            Assert.IsFalse(sim.IsPointInTerrainBypass(bystander, sajuCutPos), "Bystander must NOT traverse Satsujinki's building rift.");

            // Even after Satsujinki closes Eyes, Nanatsuyoru holder keeps access to Satsujinki's still-open rift.
            eyes.PutGlassesOn(sim, shiki, startCooldown: false);
            Assert.IsFalse(sim.IsPointInTerrainBypass(shiki, sajuCutPos), "Closing Eyes revokes Satsujinki's rift access.");
            Assert.IsTrue(sim.IsPointInTerrainBypass(trophyHolder, sajuCutPos), "Nanatsuyoru holder keeps access to Satsujinki's open rift even if Satsujinki closes Eyes.");

            // 3. Standing inside Satsujinki's rift as trophyHolder when it expires safely ejects trophyHolder onto walkable terrain.
            trophyHolder.Position = sajuCutPos;
            SimTest.StepSeconds(sim, eyes.BuildingRiftDuration + 0.25f);
            Assert.AreEqual(0, eyes.BuildingRifts.Count);
            Assert.IsTrue(nav.IsWalkablePoint(trophyHolder.Position.X, trophyHolder.Position.Y),
                "Trophy holder inside Satsujinki's rift when it expires must be safely ejected onto walkable terrain.");

            // 4. Movement & repeated right-click spam through a sliced building must NEVER U-turn mid-corridor or snag on exit.
            var simMove = new Simulation(nav: nav);
            var mover = simMove.Spawn(0, standKnife, 2000f, 420f, Loadouts.Ikki);
            Assert.IsTrue(simMove.GiveNanatsuyoruForTesting(mover));
            int mSlot = mover.FindItemSlot(ItemId.Nanatsuyoru);
            Assert.IsTrue(simMove.UseItem(mover, mSlot, bKnife.Center));
            SimTest.StepSeconds(simMove, 0.35f);
            var mRift = BuildingRiftModifier.Of(mover).Rifts[0];

            // Stand on EntryA side, click past ExitB (offset diagonally so straight line clips building wall).
            var cutPerp = new Vector2(-mRift.CutDir.Y, mRift.CutDir.X);
            var farGoal = mRift.ExitB + mRift.CutDir * 220f + cutPerp * 140f;
            if (!nav.IsWalkablePoint(farGoal.X, farGoal.Y))
                farGoal = nav.NearestFree(mRift.ExitB + mRift.CutDir * 140f, MapNavGrid.ZoneArena);
            mover.Position = mRift.EntryA;

            Assert.IsTrue(simMove.IssueMove(mover, farGoal));
            // Walk ~65% through the building, then re-issue move to farGoal (simulating right-click spam mid-rift).
            float chord = Vector2.Distance(mRift.EntryA, mRift.ExitB);
            SimTest.StepSeconds(simMove, (chord * 0.65f) / 420f);
            float distToExitMid = Vector2.Distance(mover.Position, mRift.ExitB);
            Assert.IsTrue(simMove.IssueMove(mover, farGoal), "Re-clicking far side mid-rift must succeed.");
            Assert.IsTrue(mover.MoveTarget.HasValue);
            Assert.Less(Vector2.Distance(mover.MoveTarget.Value, mRift.ExitB), Vector2.Distance(mover.MoveTarget.Value, mRift.EntryA) + 1f,
                "Re-clicking far side past midpoint must keep heading to ExitB, NEVER U-turn back to EntryA.");

            // Continue stepping -> hero cleanly exits through ExitB and reaches farGoal.
            SimTest.StepSeconds(simMove, 2.0f);
            Assert.Less(Vector2.Distance(mover.Position, farGoal), 64f,
                "Hero walking through a building rift with repeated clicks must cleanly reach the far side.");
            Assert.Less(Vector2.Distance(mover.Position, mRift.ExitB), distToExitMid + 300f);
        }

        [Test]
        public void Round16_TriadDuel_StartsOnlyOn3v3OrLarger_AndFallsBackToClassicOn1v1And2v2()
        {
            // 1v1 on Round 16 -> Classic Duel
            var sim1 = CreateMatchSim(1, out var t0_1, out _, out _, out _, useNav: false);
            sim1.StartTriadDuelEventRound(showBriefing: true);
            Assert.AreEqual(DuelState.RepeatEventRound, sim1.Rounds.RoundNumber);
            Assert.IsTrue(sim1.Rounds.Duel.IsSelection);
            Assert.IsFalse(sim1.Rounds.Duel.IsTriad, "1v1 on Round 16 must fall back to Classic Duel.");
            Assert.AreEqual(RoundEventId.Round8Duel, sim1.Rounds.EventBriefing.EventId);

            // 2v2 on Round 16 -> Classic Duel
            var sim2 = CreateMatchSim(2, out var t0_2, out _, out _, out _, useNav: false);
            sim2.StartTriadDuelEventRound(showBriefing: true);
            Assert.IsFalse(sim2.Rounds.Duel.IsTriad, "2v2 on Round 16 must fall back to Classic Duel.");
            Assert.AreEqual(RoundEventId.Round8Duel, sim2.Rounds.EventBriefing.EventId);
            t0_2[0].Gold = 20000;
            Assert.IsTrue(sim2.AcknowledgeEventBriefing(t0_2[0]));
            Assert.IsTrue(sim2.BuyDuelOffer(t0_2[0], DuelMerchantOffer.HorseMotivation), "Classic Round 16 keeps Pig Merchant.");

            // 3v3 on Round 16 -> Triad Duel (clean: no Pig Merchant, no direct BM, Round16TriadDuel briefing)
            var sim3 = CreateMatchSim(3, out var t0_3, out var t1_3, out _, out _, useNav: false);
            sim3.StartTriadDuelEventRound(showBriefing: true);
            Assert.AreEqual(DuelState.RepeatEventRound, sim3.Rounds.RoundNumber);
            Assert.IsTrue(sim3.Rounds.Duel.IsTriadSelection, "3v3 on Round 16 must start Triad Duel.");
            Assert.AreEqual(RoundEventId.Round16TriadDuel, sim3.Rounds.EventBriefing.EventId);
            t0_3[0].Gold = 20000;
            Assert.IsFalse(sim3.BuyDuelOffer(t0_3[0], DuelMerchantOffer.HorseMotivation), "Pig Merchant offers must be disabled in Triad Duel.");
            Assert.IsFalse(sim3.PlaceDuelBet(t0_3[0], 0, 1000), "Pig Merchant bets must be disabled in Triad Duel.");
            Assert.IsFalse(sim3.IsDuelDirectBlackMarketOpen(t0_3[2]), "Direct Black Market must be disabled in Triad Duel.");
            Assert.IsTrue(sim3.IsInBaseShop(t0_3[0]), "Base Shop must remain open in Triad Selection waiting room.");
        }

        [Test]
        public void Round16_TriadDuel_RoleSelection_PreventsSteal_Unclaims_AndAutoFillsOnIntro()
        {
            var sim = CreateMatchSim(4, out var t0, out var t1, out _, out _, useNav: false);
            sim.StartTriadDuelEventRound(showBriefing: false);
            Assert.IsTrue(sim.Rounds.Duel.IsTriadSelection);

            // Claim Head, prevent steal by teammate, unclaim, then reclaim cleanly.
            Assert.IsTrue(sim.SelectTriadRole(t0[0], TriadRole.Head));
            Assert.AreEqual(t0[0].Id, sim.Rounds.Duel.TriadPilotOf(0, TriadRole.Head));
            Assert.IsFalse(sim.SelectTriadRole(t0[1], TriadRole.Head), "Teammate must not steal an already-claimed role.");
            Assert.IsTrue(sim.SelectTriadRole(t0[0], TriadRole.Head), "Clicking own claimed role unclaims it.");
            Assert.AreEqual(-1, sim.Rounds.Duel.TriadPilotOf(0, TriadRole.Head));
            Assert.IsTrue(sim.SelectTriadRole(t0[1], TriadRole.Head), "Unclaimed role can now be taken.");
            Assert.IsTrue(sim.SelectTriadRole(t0[2], TriadRole.Hands));

            // t0[0] stands on the Entry Seal without claiming a role -> guaranteed to get the remaining open Legs slot on Intro!
            sim.Apply(t0[0], Order.Move(MapNavGrid.DuelLobby0SealCenter));
            StepSeconds(sim, 3f);
            Assert.AreEqual(t0[0].Id, sim.Rounds.Duel.Candidate0Id);

            StepSeconds(sim, sim.Rounds.Duel.SelectionRemaining + 0.05f);
            Assert.IsTrue(sim.Rounds.Duel.IsIntro);
            Assert.AreEqual(t0[0].Id, sim.Rounds.Duel.Duelist0Id);
            Assert.AreEqual(t0[1].Id, sim.Rounds.Duel.TriadPilotOf(0, TriadRole.Head));
            Assert.AreEqual(t0[2].Id, sim.Rounds.Duel.TriadPilotOf(0, TriadRole.Hands));
            Assert.AreEqual(t0[0].Id, sim.Rounds.Duel.TriadPilotOf(0, TriadRole.Legs), "Unclaimed role must prioritize the volunteered Duelist hero.");
            Assert.AreEqual(TriadRole.None, sim.Rounds.Duel.GetTriadRole(t0[3]), "4th hero in 4v4 becomes Spectator.");

            // Team 1 claimed nothing -> all 3 roles auto-filled with 3 distinct team-1 heroes.
            int h1 = sim.Rounds.Duel.TriadPilotOf(1, TriadRole.Head);
            int ha1 = sim.Rounds.Duel.TriadPilotOf(1, TriadRole.Hands);
            int l1 = sim.Rounds.Duel.TriadPilotOf(1, TriadRole.Legs);
            Assert.GreaterOrEqual(h1, 0);
            Assert.GreaterOrEqual(ha1, 0);
            Assert.GreaterOrEqual(l1, 0);
            Assert.AreNotEqual(h1, ha1);
            Assert.AreNotEqual(h1, l1);
            Assert.AreNotEqual(ha1, l1);
            Assert.IsTrue(sim.Rounds.Duel.HasTriadCursor0 && sim.Rounds.Duel.HasTriadCursor1);
        }

        [Test]
        public void Round16_TriadDuel_SplitsControlAcrossHeadHandsLegs_AndBlocksSpectator()
        {
            var sim = CreateMatchSim(4, out var t0, out var t1, out var m0, out _, useNav: false);
            sim.StartTriadDuelEventRound(showBriefing: false);

            // Team 0: t0[0] (Ikki, Master Rin) enters as Duelist.
            // Assign roles so Duelist owner != Head AND != Hands (strictly tests cross-player redirection!).
            // t0[1] = Head, t0[2] = Hands, t0[0] = Legs, t0[3] = 4th Spectator.
            Assert.IsTrue(sim.SelectTriadRole(t0[1], TriadRole.Head));
            Assert.IsTrue(sim.SelectTriadRole(t0[2], TriadRole.Hands));
            Assert.IsTrue(sim.SelectTriadRole(t0[0], TriadRole.Legs));
            t0[0].Gold = 20000;
            Assert.IsTrue(sim.BuyShopItem(t0[0], ItemId.GuardCharm), "Duelist buys an active item in lobby.");
            int charmSlot = t0[0].FindItemSlot(ItemId.GuardCharm);
            Assert.GreaterOrEqual(charmSlot, 0);

            // Advance into Intro first: Hands may already stream cursor during Intro; others blocked.
            sim.Apply(t0[0], Order.Move(MapNavGrid.DuelLobby0SealCenter));
            sim.Apply(t1[0], Order.Move(MapNavGrid.DuelLobby1SealCenter));
            StepSeconds(sim, sim.Rounds.Duel.SelectionRemaining + 0.05f);
            Assert.IsTrue(sim.Rounds.Duel.IsIntro);

            var introAim = t0[0].Position + new Vector2(0f, 500f);
            Assert.IsTrue(sim.Apply(t0[2], Order.Aim(introAim, t1[0].Id)), "Hands can aim cursor during 5 s Intro.");
            Assert.AreEqual(introAim.X, sim.Rounds.Duel.TriadCursor0.X, 0.01f);
            var introCam = t0[0].Position + new Vector2(300f, -200f);
            Assert.IsTrue(sim.Apply(t0[1], Order.TriadCamera(introCam, 125, lockedOnHero: true)), "Head can stream shared camera during 5 s Intro.");
            Assert.IsTrue(sim.Rounds.Duel.HasTriadCamera0);
            Assert.AreEqual(introCam.X, sim.Rounds.Duel.TriadCamera0.X, 0.01f);
            Assert.AreEqual(125, sim.Rounds.Duel.TriadCameraZoom0);
            Assert.IsTrue(sim.Rounds.Duel.TriadCameraLocked0);
            Assert.IsFalse(sim.Apply(t0[0], Order.TriadCamera(introCam, 100, lockedOnHero: false)), "Legs cannot overwrite Head's shared camera during Intro.");
            Assert.IsFalse(sim.Apply(t0[1], Order.Cast(0, introAim)), "Head cannot cast during Intro.");
            Assert.IsFalse(sim.Apply(t0[0], Order.Move(introAim)), "Legs cannot click-move during Intro.");
            Assert.IsFalse(sim.Apply(t0[0], Order.MoveDirection(new Vector2(0f, 1f))), "Legs cannot directional-move during Intro.");

            StepSeconds(sim, sim.Rounds.Duel.IntroRemaining + 0.05f);
            Assert.IsTrue(sim.Rounds.Duel.IsTriadFighting);

            var duelist = t0[0];
            var enemy = t1[0];
            var head = t0[1];
            var hands = t0[2];
            var legs = t0[0];
            var spectator = t0[3];

            // 1. 4th Spectator is completely blocked.
            Assert.IsFalse(sim.Apply(spectator, Order.Move(duelist.Position + new Vector2(200f, 0f))));
            Assert.IsFalse(sim.Apply(spectator, Order.MoveDirection(new Vector2(1f, 0f))));
            Assert.IsFalse(sim.Apply(spectator, Order.Cast(0, enemy.Position)));
            Assert.IsFalse(sim.Apply(spectator, Order.UseItem(charmSlot, duelist.Position)));
            Assert.IsFalse(sim.Apply(spectator, Order.Aim(enemy.Position)));
            Assert.IsFalse(sim.Apply(spectator, Order.Cast(0, duelist.Position).WithMaster()));

            // 2. Role exclusions: Head cannot move/master; Hands cannot move hero/cast hero/use items; Legs cannot click-move/cast/item/master.
            Assert.IsFalse(sim.Apply(head, Order.Move(duelist.Position + new Vector2(200f, 0f))), "Head cannot move hero.");
            Assert.IsFalse(sim.Apply(head, Order.MoveDirection(new Vector2(1f, 0f))), "Head cannot directional-move hero.");
            Assert.IsFalse(sim.Apply(head, Order.Cast(0, duelist.Position).WithMaster()), "Head cannot control Master.");

            Assert.IsFalse(sim.Apply(hands, Order.Move(duelist.Position + new Vector2(200f, 0f))), "Hands cannot move hero.");
            Assert.IsFalse(sim.Apply(hands, Order.MoveDirection(new Vector2(1f, 0f))), "Hands cannot directional-move hero.");
            Assert.IsFalse(sim.Apply(hands, Order.Cast(0, enemy.Position)), "Hands cannot cast hero skills.");
            Assert.IsFalse(sim.Apply(hands, Order.UseItem(charmSlot, duelist.Position)), "Hands cannot use items (Head owns items).");

            Assert.IsFalse(sim.Apply(legs, Order.Move(duelist.Position + new Vector2(200f, 0f))), "Legs cannot click-to-move in Triad Duel.");
            Assert.IsFalse(sim.Apply(legs, Order.Cast(0, enemy.Position)), "Legs cannot cast hero skills.");
            Assert.IsFalse(sim.Apply(legs, Order.UseItem(charmSlot, duelist.Position)), "Legs cannot use items.");
            Assert.IsFalse(sim.Apply(legs, Order.Cast(0, duelist.Position).WithMaster()), "Legs cannot control Master.");
            Assert.IsFalse(sim.Apply(legs, Order.TriadCamera(enemy.Position, 80, lockedOnHero: false)), "Legs cannot overwrite Head's shared camera.");
            Assert.IsFalse(sim.Apply(spectator, Order.TriadCamera(enemy.Position, 80, lockedOnHero: false)), "Spectator cannot overwrite Head's shared camera.");
            Assert.IsFalse(sim.Apply(head, Order.TriadCamera(new Vector2(float.NaN, 0f), 100, lockedOnHero: false)), "Non-finite camera coordinates must be rejected.");
            var fightCam = duelist.Position + new Vector2(420f, -150f);
            Assert.IsTrue(sim.Apply(head, Order.TriadCamera(fightCam, 145, lockedOnHero: false)), "Head streams shared free camera during Fighting.");
            Assert.AreEqual(fightCam.X, sim.Rounds.Duel.TriadCamera0.X, 0.01f);
            Assert.AreEqual(fightCam.Y, sim.Rounds.Duel.TriadCamera0.Y, 0.01f);
            Assert.AreEqual(145, sim.Rounds.Duel.TriadCameraZoom0);
            Assert.IsFalse(sim.Rounds.Duel.TriadCameraLocked0);

            // 3. Head toggles IkkiQ CursorAim via right-click toggle (routed onto Duelist!), Hands aims NORTH,
            //    Head passes bogus SOUTH point -> spell STILL aims NORTH at Hands' authoritative cursor!
            Assert.IsFalse(sim.ToggleAbilityMode(legs, 0), "Legs cannot toggle hero ability mode.");
            Assert.IsFalse(sim.ToggleAbilityMode(hands, 0), "Hands cannot toggle hero ability mode.");
            Assert.IsTrue(sim.ToggleAbilityMode(head, 0), "Head toggles Duelist's IkkiQ CursorAim mode.");
            var handsAimNorth = duelist.Position + new Vector2(0f, 600f);
            var bogusHeadSouth = duelist.Position + new Vector2(0f, -600f);
            Assert.IsTrue(sim.Apply(hands, Order.Aim(handsAimNorth)));
            Assert.IsTrue(sim.Apply(head, Order.Cast(0, bogusHeadSouth)), "Head casts Q on Duelist.");
            Assert.IsNotNull(duelist.Casting, "Duelist must start casting Head's ability.");
            Assert.AreEqual(handsAimNorth.X, duelist.CastTarget.Point.X, 0.01f, "CastTarget must use Hands' cursor X.");
            Assert.AreEqual(handsAimNorth.Y, duelist.CastTarget.Point.Y, 0.01f, "CastTarget must use Hands' cursor Y.");
            Assert.Greater(duelist.FacingGoal.Y, 0.8f, "Head's cast must aim toward Hands' NORTH cursor, ignoring Head's bogus SOUTH point.");

            // 4. Legs directional WASD/arrow movement and Stop must NOT cancel Head's active cast or evict Head's buffered casts;
            //    Head's Stop cancels cast while keeping MoveTarget!
            Assert.IsTrue(sim.Apply(head, Order.Cast(1, handsAimNorth)), "Head buffers W during active Q cast.");
            for (int tick = 0; tick < 10; tick++)
                Assert.IsTrue(sim.Apply(legs, Order.MoveDirection(new Vector2(1f, 0f))), "Repeated directional moves must not cancel Head's cast.");
            Assert.IsNotNull(duelist.Casting, "Legs' directional Move must not cancel Head's active cast.");
            Assert.AreEqual(1, sim.QueuedCountForSlot(duelist, 1), "Continuous Legs WASD must never evict Head's buffered cast.");
            Assert.IsTrue(sim.Apply(legs, Order.Stop()), "Legs' Stop clears movement only.");
            Assert.IsNotNull(duelist.Casting, "Legs' Stop must never cancel Head's active cast.");
            Assert.AreEqual(1, sim.QueuedCountForSlot(duelist, 1), "Legs' Stop must preserve Head's buffered cast.");

            // Let cast + buffered W finish, then verify Legs moves Duelist cleanly via WASD/arrows, Head's Stop doesn't erase MoveTarget,
            // and AttackMove / distant AttackUnit never fall back to click-to-move.
            StepSeconds(sim, 2.2f);
            var startPos = duelist.Position;
            Assert.IsFalse(sim.Apply(legs, Order.AttackMove(startPos + new Vector2(0f, -600f))), "AttackMove on empty ground must not click-move in Triad.");
            Assert.IsFalse(duelist.MoveTarget.HasValue);
            Assert.IsFalse(sim.Apply(legs, Order.AttackUnit(enemy.Id, enemy.Position)), "Clicking an out-of-range enemy must not click-chase in Triad.");
            Assert.IsFalse(duelist.MoveTarget.HasValue);

            Assert.IsTrue(sim.Apply(legs, Order.MoveDirection(new Vector2(1f, 0f))));
            Assert.IsTrue(sim.Apply(head, Order.Stop()));
            Assert.IsTrue(duelist.MoveTarget.HasValue, "Head's Stop must preserve Legs' MoveTarget.");
            StepSeconds(sim, 0.4f);
            Assert.Greater(duelist.Position.X, startPos.X + 40f, "Legs' directional movement must move the Duelist.");
            Assert.IsTrue(sim.Apply(legs, Order.Stop()));
            Assert.IsFalse(duelist.MoveTarget.HasValue, "Releasing WASD (Stop) must immediately halt Legs movement.");

            // In-reach AttackUnit still triggers auto-attack without walking.
            enemy.Position = duelist.Position + new Vector2(Simulation.WardAttackRange * 0.6f, 0f);
            Assert.IsTrue(sim.Apply(legs, Order.AttackUnit(enemy.Id, enemy.Position)), "In-range RMB enemy attack must still work for Triad Legs.");
            Assert.AreEqual(enemy.Id, duelist.AttackWardId);
            Assert.IsTrue(sim.Apply(legs, Order.Stop()));

            // On real fuyuki.nav: directional WASD walks cleanly inside Duel Arena and never leaves ZoneDuel when pushed into arena walls.
            var navSim = CreateMatchSim(3, out var nt0, out var nt1, out _, out _, useNav: true);
            navSim.StartTriadDuelEventRound(showBriefing: false);
            Assert.IsTrue(navSim.SelectTriadRole(nt0[1], TriadRole.Head));
            Assert.IsTrue(navSim.SelectTriadRole(nt0[2], TriadRole.Hands));
            Assert.IsTrue(navSim.SelectTriadRole(nt0[0], TriadRole.Legs));
            AdvanceToFight(navSim, nt0[0], nt1[0]);
            var navDuelist = nt0[0];
            var navStart = navDuelist.Position;
            for (int t = 0; t < TestTime.Ticks(1.2); t++)
            {
                Assert.IsTrue(navSim.Apply(navDuelist, Order.MoveDirection(Vector2.Normalize(new Vector2(1f, 1f)))));
                navSim.Step();
            }
            Assert.Greater(Vector2.Distance(navStart, navDuelist.Position), 100f, "Legs directional move must walk cleanly on fuyuki.nav.");
            Assert.AreEqual(MapNavGrid.ZoneDuel, navSim.Nav.ZoneId(navDuelist.Position.X, navDuelist.Position.Y), "Legs directional move must stay inside Duel Arena nav bounds.");

            // 5. Head uses Duelist's active items (GuardCharm + BlinkDagger aimed at Hands' cursor); Hands controls the Duelist's ONE Master (all Q/W/E/D open with normal mana).
            Assert.IsTrue(sim.Apply(head, Order.UseItem(charmSlot, duelist.Position)), "Head uses Duelist's active item.");
            Assert.IsTrue(duelist.Inventory[charmSlot].IsEmpty || !duelist.Inventory[charmSlot].IsReady, "Duelist's item must be consumed/cooled down.");
            Assert.IsTrue(sim.TryAddItem(duelist, ItemId.BlinkDagger, preferMain: true));
            int blinkSlot = duelist.FindItemSlot(ItemId.BlinkDagger);
            Assert.GreaterOrEqual(blinkSlot, 0);
            var blinkBefore = duelist.Position;
            var handsBlinkEast = blinkBefore + new Vector2(500f, 0f);
            var bogusHeadWest = blinkBefore + new Vector2(-500f, 0f);
            Assert.IsTrue(sim.Apply(hands, Order.Aim(handsBlinkEast)));
            Assert.IsTrue(sim.Apply(head, Order.UseItem(blinkSlot, bogusHeadWest)), "Head uses point-targeted BlinkDagger toward Hands' scope.");
            Assert.Greater(duelist.Position.X, blinkBefore.X + 200f, "Head's point-targeted item must aim at Hands' authoritative scope cursor, ignoring Head's bogus point.");

            var duelistMaster = m0[0];
            var benchedMaster = m0[1];
            Assert.IsFalse(sim.IsDuelistOwnMasterInDuel(duelistMaster), "In Triad Duel, Duelist's own Master Q/W/E/D seals must NOT be locked.");
            Assert.IsFalse(sim.IsMasterAbilityLockedInDuel(duelistMaster, duelistMaster.Abilities[0]), "Duelist's own Master seal must be unlocked.");
            Assert.IsTrue(sim.IsMasterAbilityLockedInDuel(benchedMaster, benchedMaster.Abilities[0]), "Benched teammates' Masters must be locked (only 1 Master).");

            int manaBefore = duelistMaster.MasterMana;
            Assert.IsTrue(sim.Apply(hands, Order.Cast(0, duelist.Position).WithMaster()), "Hands casts Duelist's Master Q seal.");
            Assert.Less(duelistMaster.MasterMana, manaBefore, "Triad Master uses normal seal mana (not Classic Duel 0-mana 1-use seals).");
            Assert.Greater(duelistMaster.Abilities[0].CooldownRemaining, 0f, "Triad Master puts seal on normal cooldown.");
        }

        [Test]
        public void Round16_TriadDuel_RewardsOnlyArenaHero_AndRoundTripsSnapshotsAndAimPackets()
        {
            var sim = CreateMatchSim(4, out var t0, out var t1, out _, out _, useNav: false);
            sim.StartTriadDuelEventRound(showBriefing: false);
            Assert.IsTrue(sim.SelectTriadRole(t0[1], TriadRole.Head));
            Assert.IsTrue(sim.SelectTriadRole(t0[2], TriadRole.Hands));
            Assert.IsTrue(sim.SelectTriadRole(t0[0], TriadRole.Legs));
            AdvanceToFight(sim, t0[0], t1[0]);

            var cursorPt = new Vector2(1234.5f, -567.25f);
            Assert.IsTrue(sim.Apply(t0[2], Order.Aim(cursorPt, t1[0].Id)));
            var headCamPt = new Vector2(-812.5f, 430.25f);
            Assert.IsTrue(sim.Apply(t0[1], Order.TriadCamera(headCamPt, 135, lockedOnHero: true)));

            // 1. InputPacket round-trip preserves Order.Aim with TargetUnitId, Order.MoveDirection, and Order.TriadCamera!
            var moveDir = Vector2.Normalize(new Vector2(1f, -1f));
            var framesOut = new System.Collections.Generic.List<InputFrame>
            {
                new InputFrame(1, Order.Aim(cursorPt, t1[0].Id)),
                new InputFrame(2, Order.Aim(new Vector2(10f, 20f))),
                new InputFrame(3, Order.MoveDirection(moveDir)),
                new InputFrame(4, Order.TriadCamera(headCamPt, 135, lockedOnHero: true)),
            };
            byte[] wire = InputPacket.Write(framesOut);
            var framesIn = new System.Collections.Generic.List<InputFrame>();
            Assert.IsTrue(InputPacket.TryRead(wire, framesIn));
            Assert.AreEqual(4, framesIn.Count);
            Assert.AreEqual(OrderKind.Aim, framesIn[0].Order.Kind);
            Assert.AreEqual(t1[0].Id, framesIn[0].Order.TargetUnitId);
            Assert.AreEqual(cursorPt.X, framesIn[0].Order.Point.X, 1e-3f);
            Assert.AreEqual(-1, framesIn[1].Order.TargetUnitId);
            Assert.AreEqual(OrderKind.Move, framesIn[2].Order.Kind);
            Assert.IsTrue(framesIn[2].Order.IsDirectionalMove, "InputPacket must preserve Order.MoveDirection flag.");
            Assert.AreEqual(moveDir.X, framesIn[2].Order.Point.X, 1e-4f);
            Assert.AreEqual(moveDir.Y, framesIn[2].Order.Point.Y, 1e-4f);
            Assert.AreEqual(OrderKind.Aim, framesIn[3].Order.Kind);
            Assert.AreEqual(headCamPt.X, framesIn[3].Order.Point.X, 1e-3f);
            Assert.AreEqual(headCamPt.Y, framesIn[3].Order.Point.Y, 1e-3f);
            Assert.AreEqual(135, framesIn[3].Order.TriadCameraZoomPercent);
            Assert.IsTrue(framesIn[3].Order.TriadCameraLocked);

            // 2. Full Simulation snapshot round-trip preserves Triad mode, 6 pilots, cursors, hover targets, and Head camera state.
            var copy = new Simulation(isAuthority: false);
            RoundTrip(sim, copy);
            Assert.IsTrue(copy.Rounds.Duel.IsTriadFighting);
            Assert.AreEqual(t0[1].Id, copy.Rounds.Duel.TriadPilotOf(0, TriadRole.Head));
            Assert.AreEqual(t0[2].Id, copy.Rounds.Duel.TriadPilotOf(0, TriadRole.Hands));
            Assert.AreEqual(t0[0].Id, copy.Rounds.Duel.TriadPilotOf(0, TriadRole.Legs));
            Assert.IsTrue(copy.Rounds.Duel.HasTriadCursor0);
            Assert.AreEqual(cursorPt.X, copy.Rounds.Duel.TriadCursor0.X, 1e-3f);
            Assert.AreEqual(cursorPt.Y, copy.Rounds.Duel.TriadCursor0.Y, 1e-3f);
            Assert.AreEqual(t1[0].Id, copy.Rounds.Duel.TriadHoverTarget0Id);
            Assert.IsTrue(copy.Rounds.Duel.HasTriadCamera0);
            Assert.AreEqual(headCamPt.X, copy.Rounds.Duel.TriadCamera0.X, 1e-3f);
            Assert.AreEqual(headCamPt.Y, copy.Rounds.Duel.TriadCamera0.Y, 1e-3f);
            Assert.AreEqual(135, copy.Rounds.Duel.TriadCameraZoom0);
            Assert.IsTrue(copy.Rounds.Duel.TriadCameraLocked0);

            // 3. Winning Triad Duel grants +1 Yellow Talent ONLY to the winning hero that entered the arena (NOT to other pilots or spectators).
            int y0Before = t0[0].YellowTalentCurrency;
            int y1Before = t0[1].YellowTalentCurrency;
            int y2Before = t0[2].YellowTalentCurrency;
            int y3Before = t0[3].YellowTalentCurrency;
            int yEnemyBefore = t1[0].YellowTalentCurrency;

            sim.EndRound(0, RoundEndReason.Elimination);
            Assert.AreEqual(y0Before + 1, t0[0].YellowTalentCurrency, "Winning hero that entered the arena must receive +1 Yellow Talent.");
            Assert.AreEqual(y1Before, t0[1].YellowTalentCurrency, "Other Head pilot must NOT receive Yellow Talent.");
            Assert.AreEqual(y2Before, t0[2].YellowTalentCurrency, "Other Hands pilot must NOT receive Yellow Talent.");
            Assert.AreEqual(y3Before, t0[3].YellowTalentCurrency, "4th spectator must NOT receive Yellow Talent.");
            Assert.AreEqual(yEnemyBefore, t1[0].YellowTalentCurrency, "Losing arena hero must NOT receive Yellow Talent.");
        }

        [Test]
        public void EventBriefing_SkipVote_MajoritySwitchingDisconnectAndSnapshotRoundTrip()
        {
            // 2v2 (4 required humans): threshold is 3 (>50%).
            var sim = CreateMatchSim(2, out var t0, out var t1, out _, out _, useNav: false);
            sim.StartDuelEventRound(showBriefing: true);
            var b = sim.Rounds.EventBriefing;
            Assert.IsTrue(b.IsActive);
            Assert.AreEqual(4, b.RequiredCount);
            Assert.AreEqual(3, b.SkipVoteThreshold);

            // 2v2 tie (2 Skip + 2 Ready -> all 4 decided, skip < 3) must START the event, not skip!
            Assert.IsTrue(sim.VoteSkipEventBriefing(t0[0]));
            Assert.IsFalse(sim.VoteSkipEventBriefing(t0[0]), "Duplicate skip vote from same hero must be a no-op.");
            Assert.IsTrue(sim.VoteSkipEventBriefing(t0[1]));
            Assert.AreEqual(2, b.SkipVoteCount);
            Assert.AreEqual(0, b.AcknowledgedCount);
            Assert.AreEqual(2, b.DecidedCount);
            Assert.IsTrue(sim.IsEventBriefingPaused);

            // Snapshot round-trip preserves SkipVoteMask while briefing is open.
            var midMirror = new Simulation(isAuthority: false);
            RoundTrip(sim, midMirror);
            Assert.IsTrue(midMirror.IsEventBriefingPaused);
            Assert.AreEqual(2, midMirror.Rounds.EventBriefing.SkipVoteCount);
            Assert.IsTrue(midMirror.Rounds.EventBriefing.HasVotedSkip(t0[0].Id));
            Assert.IsTrue(midMirror.Rounds.EventBriefing.HasVotedSkip(t0[1].Id));
            Assert.IsFalse(midMirror.Rounds.EventBriefing.HasVotedSkip(t1[0].Id));

            // Player switches from Skip -> Ready -> back to Skip freely before resolution.
            Assert.IsTrue(sim.AcknowledgeEventBriefing(t0[1]));
            Assert.AreEqual(1, b.SkipVoteCount);
            Assert.AreEqual(1, b.AcknowledgedCount);
            Assert.IsTrue(sim.VoteSkipEventBriefing(t0[1]));
            Assert.AreEqual(2, b.SkipVoteCount);
            Assert.AreEqual(0, b.AcknowledgedCount);

            // Remaining 2 players click Ready -> 2 Skip vs 2 Ready (50% is NOT strict majority) -> event plays!
            Assert.IsTrue(sim.AcknowledgeEventBriefing(t1[0]));
            Assert.IsTrue(sim.IsEventBriefingPaused);
            Assert.IsTrue(sim.AcknowledgeEventBriefing(t1[1]));
            Assert.IsFalse(sim.IsEventBriefingPaused);
            Assert.IsTrue(sim.Rounds.Duel.IsSelection, "50% tie (2/4) must play the event, not skip it.");
            Assert.AreEqual(0, b.SkipSeq);

            // Disconnect auto-resolution: 2 of 4 vote Skip, 1 clicks Ready, 4th disconnects -> 2/3 (>50%) skips immediately!
            sim.StartDuelEventRound(showBriefing: true);
            Assert.IsTrue(sim.VoteSkipEventBriefing(t0[0]));
            Assert.IsTrue(sim.VoteSkipEventBriefing(t0[1]));
            Assert.IsTrue(sim.AcknowledgeEventBriefing(t1[0]));
            Assert.IsTrue(sim.IsEventBriefingPaused);

            ulong threeRemaining = (1UL << t0[0].Id) | (1UL << t0[1].Id) | (1UL << t1[0].Id);
            Assert.IsTrue(sim.SyncEventBriefingRequiredMask(threeRemaining));
            Assert.IsFalse(sim.IsEventBriefingPaused, "Disconnecting 4th player gives 2/3 strict majority -> immediate skip.");
            Assert.IsFalse(sim.Rounds.Duel.IsActive, "Skipped Duel must convert cleanly into a normal round.");
            Assert.AreEqual(RoundEventId.Round8Duel, b.LastSkippedEventId);
            Assert.AreEqual(1, b.SkipSeq);

            // Snapshot round-trip preserves SkipSeq & LastSkippedEventId after briefing closes.
            var afterMirror = new Simulation(isAuthority: false);
            RoundTrip(sim, afterMirror);
            Assert.IsFalse(afterMirror.IsEventBriefingPaused);
            Assert.AreEqual(1, afterMirror.Rounds.EventBriefing.SkipSeq);
            Assert.AreEqual(RoundEventId.Round8Duel, afterMirror.Rounds.EventBriefing.LastSkippedEventId);
        }

        [Test]
        public void EventBriefing_SkipVote_ConvertsAllFourEventsToNormalFuyukiRound()
        {
            var nav = TestData.FuyukiNav();

            // 1. Round 8 Duel (with Tohno in Void Trial!) -> skipped by 2/2 in 1v1: exits VoidTrial, returns heroes to Fuyuki bases, opens Black Market & Buy Phase.
            var simDuel = new Simulation(nav: nav);
            var shiki8 = simDuel.Spawn(0, new Vector2(-300f, 0f), 2000f, 340f, Loadouts.TohnoShiki);
            var enemy8 = simDuel.Spawn(1, new Vector2(300f, 0f), 2000f, 340f, Loadouts.Ikki);
            simDuel.StartMatch(new Vector2(-300f, 0f), new Vector2(300f, 0f), startRoundImmediately: true, buyTime: 5f);
            var d8 = TohnoShikiD.Of(shiki8);
            d8.TohnoStacks = 50; d8.NanayaBaseStacks = 50; d8.EnterSchizoRoute(simDuel, shiki8);
            simDuel.StartDuelEventRound(showBriefing: true);
            Assert.IsTrue(simDuel.IsEventBriefingPaused);
            Assert.IsTrue(d8.VoidTrial.IsActive, "Tohno on 3rd route enters Void Trial at Round 8 start.");
            Assert.IsFalse(simDuel.Rounds.BlackMarket.Open, "Duel resolves Black Market on start.");
            Assert.IsTrue(simDuel.VoteSkipEventBriefing(shiki8));
            Assert.IsTrue(simDuel.IsEventBriefingPaused, "1/2 in 1v1 must wait for opponent vote.");
            Assert.IsTrue(simDuel.VoteSkipEventBriefing(enemy8));
            Assert.IsFalse(simDuel.IsEventBriefingPaused);
            Assert.IsFalse(simDuel.Rounds.Duel.IsActive);
            Assert.IsFalse(d8.VoidTrial.IsActive, "Skipping Round 8 Duel must cleanly exit Tohno Void Trial.");
            Assert.AreEqual(DuelState.EventRound, simDuel.Rounds.RoundNumber);
            Assert.AreEqual(MapNavGrid.ZoneArena, nav.ZoneId(shiki8.Position.X, shiki8.Position.Y));
            Assert.AreEqual(MapNavGrid.ZoneArena, nav.ZoneId(enemy8.Position.X, enemy8.Position.Y));
            Assert.IsTrue(simDuel.Rounds.HasCaptureZone);
            Assert.IsTrue(simDuel.Rounds.InBuyPhase);
            Assert.AreEqual(5f, simDuel.Rounds.BuyTimeRemaining, 0.05f);
            Assert.IsTrue(simDuel.Rounds.BlackMarket.Open, "Skipping Duel must start the normal round Black Market auction.");
            Assert.IsNotNull(shiki8.FindModifier<RoundStartHasteModifier>());
            Assert.AreEqual(RoundEventId.Round8Duel, simDuel.Rounds.EventBriefing.LastSkippedEventId);

            // 2. Round 16 Triad Duel (3v3 -> needs 4/6 votes) -> converts cleanly to normal Fuyuki Round 16.
            var simTriad = CreateMatchSim(3, out var tr0, out var tr1, out _, out _, useNav: false);
            simTriad.Rounds.BuyTimeDuration = 5f;
            simTriad.StartTriadDuelEventRound(showBriefing: true);
            Assert.AreEqual(RoundEventId.Round16TriadDuel, simTriad.Rounds.EventBriefing.EventId);
            Assert.AreEqual(4, simTriad.Rounds.EventBriefing.SkipVoteThreshold);
            Assert.IsTrue(simTriad.VoteSkipEventBriefing(tr0[0]));
            Assert.IsTrue(simTriad.VoteSkipEventBriefing(tr0[1]));
            Assert.IsTrue(simTriad.VoteSkipEventBriefing(tr0[2]));
            Assert.IsTrue(simTriad.IsEventBriefingPaused, "3/6 is 50%, not strict majority.");
            Assert.IsTrue(simTriad.VoteSkipEventBriefing(tr1[0]));
            Assert.IsFalse(simTriad.IsEventBriefingPaused);
            Assert.IsFalse(simTriad.Rounds.Duel.IsActive);
            Assert.IsFalse(simTriad.Rounds.Duel.IsTriad);
            Assert.AreEqual(DuelState.RepeatEventRound, simTriad.Rounds.RoundNumber);
            Assert.IsTrue(simTriad.Rounds.HasCaptureZone);
            Assert.IsTrue(simTriad.Rounds.BlackMarket.Open);
            Assert.AreEqual(RoundEventId.Round16TriadDuel, simTriad.Rounds.EventBriefing.LastSkippedEventId);

            // 3. Round 12 Pepsiman Breach -> keeps normal capture zone & timer during event; skipping cleans up objective units & hero modifiers while keeping normal Fuyuki round intact.
            var simPepsi = CreateMatchSim(1, out var p0, out var p1, out _, out _, useNav: false);
            simPepsi.Rounds.BuyTimeDuration = 5f;
            simPepsi.StartPepsimanEventRound(showBriefing: true);
            Assert.IsTrue(simPepsi.Rounds.PepsimanRace.IsActive);
            Assert.IsFalse(simPepsi.Rounds.NoTimeLimit);
            Assert.IsTrue(simPepsi.Rounds.HasCaptureZone);
            Assert.IsTrue(simPepsi.VoteSkipEventBriefing(p0[0]));
            Assert.IsTrue(simPepsi.VoteSkipEventBriefing(p1[0]));
            Assert.IsFalse(simPepsi.IsEventBriefingPaused);
            Assert.IsFalse(simPepsi.Rounds.PepsimanRace.IsActive);
            Assert.IsFalse(simPepsi.Rounds.NoTimeLimit, "Skipping Pepsiman Race must restore normal round time limit.");
            Assert.IsTrue(simPepsi.Rounds.HasCaptureZone);
            Assert.AreEqual(RoundState.RoundDuration, simPepsi.Rounds.Remaining, 0.1f);
            Assert.AreEqual(5f, simPepsi.Rounds.BuyTimeRemaining, 0.05f);
            Assert.IsNull(PepsimanEventHeroModifier.Of(p0[0]));
            for (int i = 0; i < simPepsi.Units.Count; i++)
                if (simPepsi.Units[i].Kind == UnitKind.Objective)
                    Assert.IsFalse(simPepsi.Units[i].IsAlive, "All Pepsiman objective units must be cleared on skip.");
            Assert.AreEqual(RoundEventId.Round12Pepsiman, simPepsi.Rounds.EventBriefing.LastSkippedEventId);

            // 4a. Round 10 Tohno Mansion (100% Satsujinki chance) -> skipped to normal Fuyuki Round 10 AND immediately rolls Satsujinki awakening on Fuyuki!
            var simMansionWin = new Simulation(nav: nav);
            var shiki10W = simMansionWin.Spawn(0, new Vector2(-300f, 0f), 2000f, 340f, Loadouts.TohnoShiki);
            var enemy10W = simMansionWin.Spawn(1, new Vector2(300f, 0f), 2000f, 340f, Loadouts.Ikki);
            simMansionWin.StartMatch(new Vector2(-300f, 0f), new Vector2(300f, 0f), startRoundImmediately: true, buyTime: 5f);
            var d10W = TohnoShikiD.Of(shiki10W);
            d10W.TohnoStacks = 50; d10W.NanayaBaseStacks = 50; d10W.EnterSchizoRoute(simMansionWin, shiki10W);
            d10W.SchizoRoundsCount = 25; // guaranteed 100% Satsujinki chance
            simMansionWin.StartTohnoMansionEventRound(showBriefing: true);
            Assert.IsTrue(simMansionWin.Rounds.TohnoMansionEvent.Active);
            Assert.IsTrue(simMansionWin.VoteSkipEventBriefing(shiki10W));
            Assert.IsTrue(simMansionWin.VoteSkipEventBriefing(enemy10W));
            Assert.IsFalse(simMansionWin.IsEventBriefingPaused);
            Assert.IsFalse(simMansionWin.Rounds.TohnoMansionEvent.Active);
            Assert.IsFalse(simMansionWin.IsFreeForAll);
            Assert.AreEqual(TohnoMansionEventState.EventRound, simMansionWin.Rounds.RoundNumber);
            Assert.AreEqual(MapNavGrid.ZoneArena, nav.ZoneId(shiki10W.Position.X, shiki10W.Position.Y));
            Assert.AreEqual(MapNavGrid.ZoneArena, nav.ZoneId(enemy10W.Position.X, enemy10W.Position.Y));
            Assert.IsTrue(simMansionWin.Rounds.HasCaptureZone);
            Assert.AreEqual(RoundState.RoundDuration, simMansionWin.Rounds.Remaining, 0.1f);
            Assert.IsNull(MansionEventHeroModifier.Of(shiki10W));
            Assert.IsFalse(TohnoShikiCombo.IsLockedOn(shiki10W));
            Assert.AreEqual(TohnoEvolution.Satsujinki, d10W.Evolution, "100% chance Mansion skip must evolve Tohno into Satsujinki immediately.");
            Assert.IsTrue(d10W.IsSatsujinkiAwakening, "Skipped Mansion Satsujinki evolution must play awakening immediately on Fuyuki Round 10.");
            Assert.AreEqual(RoundEventId.Round10TohnoMansion, simMansionWin.Rounds.EventBriefing.LastSkippedEventId);
            Assert.AreEqual((sbyte)1, simMansionWin.Rounds.EventBriefing.LastSkipMansionOutcome);
            // Normal Round 10 now awards normal team round score!
            int scoreBefore = simMansionWin.Rounds.Team0Score;
            simMansionWin.EndRound(0, RoundEndReason.Elimination);
            Assert.AreEqual(scoreBefore + 1, simMansionWin.Rounds.Team0Score, "Skipped Mansion Round 10 must score as a normal round.");

            // 4b. Round 10 Tohno Mansion (failed roll -> Pure Nanaya immediately on Fuyuki).
            var simMansionLose = new Simulation(nav: nav);
            var shiki10L = simMansionLose.Spawn(0, new Vector2(-300f, 0f), 2000f, 340f, Loadouts.TohnoShiki);
            var enemy10L = simMansionLose.Spawn(1, new Vector2(300f, 0f), 2000f, 340f, Loadouts.Ikki);
            simMansionLose.StartMatch(new Vector2(-300f, 0f), new Vector2(300f, 0f), startRoundImmediately: true, buyTime: 5f);
            var d10L = TohnoShikiD.Of(shiki10L);
            d10L.TohnoStacks = 50; d10L.NanayaBaseStacks = 50; d10L.EnterSchizoRoute(simMansionLose, shiki10L);
            static float PeekCurrentTickRollPct(Simulation s, Unit u)
            {
                uint h = unchecked((uint)s.Tick * 2654435761u ^ (uint)u.Id * 2246822519u ^ (uint)1010 * 3266489917u);
                h = unchecked((h ^ (h >> 16)) * 2246822507u);
                h = unchecked((h ^ (h >> 13)) * 2246822509u);
                h ^= h >> 16;
                return (h >> 8) * (1f / 16777216f) * 100f;
            }
            // Advance ticks until the deterministic Roll(shiki10L, 1010) is >= 30% (> 20% base + 3.5% round chance).
            int guard = 0;
            while (PeekCurrentTickRollPct(simMansionLose, shiki10L) < 30f && guard++ < 60)
                simMansionLose.Step();
            simMansionLose.StartTohnoMansionEventRound(showBriefing: true);
            float expectedLoseChance = d10L.ComputeTohnoMansionEventChance(simMansionLose, shiki10L);
            Assert.AreEqual(23.5f, expectedLoseChance, 1e-4f);
            Assert.IsTrue(simMansionLose.VoteSkipEventBriefing(shiki10L));
            Assert.IsTrue(simMansionLose.VoteSkipEventBriefing(enemy10L));
            Assert.IsFalse(simMansionLose.Rounds.TohnoMansionEvent.Active);
            Assert.AreEqual(TohnoEvolution.PureNanaya, d10L.Evolution, "Failed Satsujinki roll on Mansion skip must evolve Tohno into Pure Nanaya.");
            Assert.IsFalse(d10L.IsPureNanayaAwakening);
            Assert.AreEqual((sbyte)0, simMansionLose.Rounds.EventBriefing.LastSkipMansionOutcome);
            var loseClone = new Simulation(isAuthority: false);
            RoundTrip(simMansionLose, loseClone);
            Assert.AreEqual((sbyte)0, loseClone.Rounds.EventBriefing.LastSkipMansionOutcome);
            Assert.AreEqual(expectedLoseChance, loseClone.Rounds.TohnoMansionEvent.RolledChancePercent, 1e-2f);
        }

        [Test]
        public void TriadDuel_Malfunctions_EscalateProcScrambleRepairAndRoundTrip()
        {
            // 1. Escalating chance curve starts at BaseChance, rises with elapsed time, and caps cleanly at MaxChance.
            float c0 = DuelState.ComputeTriadMalfunctionChance(0f);
            float c30 = DuelState.ComputeTriadMalfunctionChance(30f);
            float c90 = DuelState.ComputeTriadMalfunctionChance(90f);
            float c600 = DuelState.ComputeTriadMalfunctionChance(600f);
            Assert.AreEqual(DuelState.TriadMalfunctionBaseChance, c0, 1e-4f);
            Assert.Greater(c30, c0);
            Assert.Greater(c90, c30);
            Assert.AreEqual(DuelState.TriadMalfunctionMaxChance, c600, 1e-4f);

            // 2. Head concussion key scramble is a strict derangement on slots 0..6 and always leaves slot 7 (Repair Book G) fixed.
            for (byte seq = 1; seq <= 8; seq++)
            {
                for (int team = 0; team <= 1; team++)
                {
                    var seen = new System.Collections.Generic.HashSet<int>();
                    for (int s = 0; s < DuelState.TriadScrambleSkillCount; s++)
                    {
                        int key = DuelState.TriadHeadSkillKeyForSlot(team, seq, s);
                        Assert.GreaterOrEqual(key, 0);
                        Assert.Less(key, DuelState.TriadScrambleSkillCount);
                        Assert.AreNotEqual(s, key, $"Slot {s} must never map to itself when concussed (seq={seq}, team={team}).");
                        Assert.IsTrue(seen.Add(key), $"Scramble must be a bijection (seq={seq}, team={team}).");
                        Assert.AreEqual(s, DuelState.TriadHeadSkillSlotForKey(team, seq, key), "KeyForSlot and SlotForKey must be exact inverses.");
                    }
                    Assert.AreEqual(7, DuelState.TriadHeadSkillKeyForSlot(team, seq, 7), "Slot 7 (Repair Book G) must never scramble.");
                    Assert.AreEqual(7, DuelState.TriadHeadSkillSlotForKey(team, seq, 7), "Slot 7 (Repair Book G) must never scramble.");
                }
            }

            // 3. Damage procs malfunctions during Triad Fighting, enforces ICD, and only Head can repair them.
            var sim = CreateMatchSim(3, out var t0, out var t1, out _, out _, useNav: false);
            sim.StartTriadDuelEventRound(showBriefing: false);
            Assert.IsTrue(sim.SelectTriadRole(t0[0], TriadRole.Legs));
            Assert.IsTrue(sim.SelectTriadRole(t0[1], TriadRole.Head));
            Assert.IsTrue(sim.SelectTriadRole(t0[2], TriadRole.Hands));
            Assert.IsTrue(sim.SelectTriadRole(t1[0], TriadRole.Head));
            Assert.IsTrue(sim.SelectTriadRole(t1[1], TriadRole.Hands));
            Assert.IsTrue(sim.SelectTriadRole(t1[2], TriadRole.Legs));

            StepSeconds(sim, sim.Rounds.Duel.SelectionRemaining + 0.05f);
            int eventsBeforeFightStart = sim.Events.Count;
            StepSeconds(sim, sim.Rounds.Duel.IntroRemaining + 0.05f);
            Assert.IsTrue(sim.Rounds.Duel.IsTriadFighting);
            bool sawTriadFightStartCue = false;
            for (int i = eventsBeforeFightStart; i < sim.Events.Count; i++)
                if (sim.Events[i].Kind == SimEventKind.DuelCue
                    && sim.Events[i].SecondaryId == DuelState.CueFightStart
                    && sim.Events[i].AbilityIndex == 1)
                    sawTriadFightStartCue = true;
            Assert.IsTrue(sawTriadFightStartCue, "Triad fight start must emit CueFightStart flagged as Triad (AbilityIndex=1).");
            var d0 = sim.GetUnit(sim.Rounds.Duel.Duelist0Id);
            var d1 = sim.GetUnit(sim.Rounds.Duel.Duelist1Id);
            Assert.IsNotNull(d0);
            Assert.IsNotNull(d1);

            // Tiny sub-threshold damage must not trigger a malfunction even late in the fight.
            sim.Rounds.Duel.TriadFightElapsed = 120f;
            d0.MaxHealth = 5000f;
            d0.Health = 5000f;
            sim.ApplyDamage(d1, d0, 5f, bypassInvulnerability: true);
            Assert.AreEqual(TriadMalfunction.None, sim.Rounds.Duel.TriadMalfunctions0, "Damage below min threshold must not proc malfunctions.");

            // Trigger a first malfunction via hostile damage, then verify the full 30 s ICD blocks further procs even after repair.
            TriadMalfunction firstBroken = TriadMalfunction.None;
            for (int hit = 0; hit < 16 && firstBroken == TriadMalfunction.None; hit++)
            {
                d0.Health = d0.MaxHealth;
                sim.ApplyDamage(d1, d0, 120f, bypassInvulnerability: true);
                firstBroken = sim.Rounds.Duel.TriadMalfunctions0;
            }
            Assert.AreNotEqual(TriadMalfunction.None, firstBroken, "Sustained late-fight damage must trigger a Triad malfunction.");
            Assert.AreEqual(DuelState.TriadMalfunctionIcd, sim.Rounds.Duel.TriadMalfunctionCooldown0, 0.05f,
                "Proc must enforce the full malfunction ICD.");

            // Repairing immediately must NOT shorten the remaining 30 s ICD, and hits during the ICD must never proc again.
            Assert.IsTrue(sim.RepairTriadMalfunction(t0[1], firstBroken));
            Assert.Greater(sim.Rounds.Duel.TriadMalfunctionCooldown0, DuelState.TriadMalfunctionIcd - 0.5f,
                "Repairing must not shorten an active malfunction ICD.");
            StepSeconds(sim, DuelState.TriadMalfunctionIcd - 0.5f);
            for (int hit = 0; hit < 16; hit++)
            {
                d0.Health = d0.MaxHealth;
                sim.ApplyDamage(d1, d0, 120f, bypassInvulnerability: true);
            }
            Assert.AreEqual(TriadMalfunction.None, sim.Rounds.Duel.TriadMalfunctions0,
                "No malfunction may trigger before the 30 s ICD expires.");

            // Once the remaining ICD elapses, hostile damage can proc malfunctions again.
            StepSeconds(sim, 0.6f);
            Assert.AreEqual(0f, sim.Rounds.Duel.TriadMalfunctionCooldown0, 1e-4f);
            int procs = 0;
            for (int hit = 0; hit < 16 && sim.Rounds.Duel.TriadMalfunctions0 != TriadMalfunction.All; hit++)
            {
                d0.Health = d0.MaxHealth;
                sim.Rounds.Duel.TriadMalfunctionCooldown0 = 0f;
                var before = sim.Rounds.Duel.TriadMalfunctions0;
                sim.ApplyDamage(d1, d0, 120f, bypassInvulnerability: true);
                if (sim.Rounds.Duel.TriadMalfunctions0 != before)
                {
                    procs++;
                    Assert.AreEqual(DuelState.TriadMalfunctionIcd, sim.Rounds.Duel.TriadMalfunctionCooldown0, 0.05f,
                        "Each proc must apply the full malfunction ICD.");
                }
            }
            Assert.GreaterOrEqual(procs, 1, "Sustained late-fight damage after ICD expiry must trigger Triad malfunctions.");

            // Ensure HeadConcussed is also present to test ScrambleSeq + snapshot + Head-only repair.
            sim.TryTriggerTriadMalfunction(0, TriadMalfunction.HandsGunDamaged);
            sim.TryTriggerTriadMalfunction(0, TriadMalfunction.LegsControlsBroken);
            sim.TryTriggerTriadMalfunction(0, TriadMalfunction.HeadConcussed);
            Assert.AreEqual(TriadMalfunction.All, sim.Rounds.Duel.TriadMalfunctions0);
            Assert.GreaterOrEqual(sim.Rounds.Duel.TriadHeadScrambleSeq0, 1);

            // Snapshot round-trip preserves all Triad malfunction fields.
            var snap = new Simulation(isAuthority: false);
            RoundTrip(sim, snap);
            Assert.AreEqual(sim.Rounds.Duel.TriadFightElapsed, snap.Rounds.Duel.TriadFightElapsed, 0.05f);
            Assert.AreEqual(sim.Rounds.Duel.TriadMalfunctions0, snap.Rounds.Duel.TriadMalfunctions0);
            Assert.AreEqual(sim.Rounds.Duel.TriadHeadScrambleSeq0, snap.Rounds.Duel.TriadHeadScrambleSeq0);
            Assert.AreEqual(sim.Rounds.Duel.TriadMalfunctionRngState, snap.Rounds.Duel.TriadMalfunctionRngState);

            // Non-Head teammates and enemy Head cannot repair team 0's malfunctions.
            Assert.IsFalse(sim.RepairTriadMalfunction(t0[0], TriadMalfunction.HandsGunDamaged), "Legs must not be able to repair.");
            Assert.IsFalse(sim.RepairTriadMalfunction(t0[2], TriadMalfunction.HandsGunDamaged), "Hands must not be able to repair.");
            Assert.IsFalse(sim.RepairTriadMalfunction(t1[0], TriadMalfunction.HandsGunDamaged), "Enemy Head must not repair team 0.");
            Assert.IsFalse(sim.RepairTriadMalfunction(t0[1], TriadMalfunction.All), "Must repair a single malfunction flag at a time.");
            Assert.AreEqual(TriadMalfunction.All, sim.Rounds.Duel.TriadMalfunctions0);

            // Team 0 Head repairs each module cleanly, emitting CueTriadRepaired and granting post-repair grace ICD.
            int eventsBeforeRepair = sim.Events.Count;
            sim.Rounds.Duel.TriadMalfunctionCooldown0 = 0f;
            Assert.IsTrue(sim.RepairTriadMalfunction(t0[1], TriadMalfunction.HandsGunDamaged));
            Assert.IsFalse(sim.Rounds.Duel.HasTriadMalfunction(0, TriadMalfunction.HandsGunDamaged));
            Assert.IsTrue(sim.Rounds.Duel.HasTriadMalfunction(0, TriadMalfunction.LegsControlsBroken));
            Assert.IsTrue(sim.Rounds.Duel.HasTriadMalfunction(0, TriadMalfunction.HeadConcussed));
            Assert.GreaterOrEqual(sim.Rounds.Duel.TriadMalfunctionCooldown0, DuelState.TriadMalfunctionPostRepairGrace - 0.05f);

            bool sawRepairCue = false;
            for (int i = eventsBeforeRepair; i < sim.Events.Count; i++)
                if (sim.Events[i].Kind == SimEventKind.DuelCue && sim.Events[i].SecondaryId == DuelState.CueTriadRepaired)
                    sawRepairCue = true;
            Assert.IsTrue(sawRepairCue, "Repairing a malfunction must emit CueTriadRepaired.");

            Assert.IsFalse(sim.RepairTriadMalfunction(t0[1], TriadMalfunction.HandsGunDamaged), "Repairing an already-fixed module must return false.");
            Assert.IsTrue(sim.RepairTriadMalfunction(t0[1], TriadMalfunction.LegsControlsBroken));
            Assert.IsTrue(sim.RepairTriadMalfunction(t0[1], TriadMalfunction.HeadConcussed));
            Assert.AreEqual(TriadMalfunction.None, sim.Rounds.Duel.TriadMalfunctions0);
        }

        static byte[] WriteBytes(Simulation src)
        {
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                src.WriteState(w, includeHistory: false);
            return ms.ToArray();
        }

        static void RoundTrip(Simulation src, Simulation dst)
        {
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                src.WriteState(w);
            ms.Position = 0;
            using (var r = new BinaryReader(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                dst.ReadState(r);
        }
    }
}
