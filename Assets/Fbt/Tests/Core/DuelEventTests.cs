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

            // Blue (Team 0) wins -> t0[0] receives 2× (6000 gold -> 7000 + 6000 + round gold); t1[0] gets 0 payout!
            int gold0BeforeEnd = t0[0].Gold;
            int gold1BeforeEnd = t1[0].Gold;
            src.EndRound(0, RoundEndReason.Elimination);
            // Note: EndRound does not add round gold until StartRound; verify exact 2× payout!
            Assert.AreEqual(gold0BeforeEnd + 3000 * DuelState.BetPayoutMultiplier, t0[0].Gold, "Winning bettor must receive 2× payout.");
            Assert.AreEqual(gold1BeforeEnd, t1[0].Gold, "Losing bettor must not get stake refunded.");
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
