using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Fbt.Vfx;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;
using Vector2 = System.Numerics.Vector2;
using Vector3 = System.Numerics.Vector3;

namespace Fbt.Core.Tests
{
    public sealed class MatchEconomyTests
    {
        const string HeroRoot = "Assets/Data/Resources/npc/heroes/";
        const string MasterRoot = "Assets/Data/Resources/npc/masters/";
        const string ItemRoot = "Assets/Data/Resources/npc/items/";
        const string VfxRoot = "Assets/Art/Vfx/Resources/vfx/";

        Simulation sim;

        [OneTimeSetUp]
        public static void LoadAllMatchData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void SetUp() => sim = new Simulation();

        void Run(double seconds)
        {
            for (int i = Ticks(seconds); i > 0; i--) sim.Step();
        }

        static byte[] Snapshot(Simulation s)
        {
            var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms)) s.WriteState(w);
            return ms.ToArray();
        }

        static void Restore(Simulation s, byte[] bytes)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes))) s.ReadState(r);
        }

        (Unit hero, Unit master) SpawnPair(int team, Vector2 pos, string heroLoadout, string masterLoadout, float speed = 300f, float maxHp = 2000f)
        {
            var hero = sim.Spawn(team, pos, maxHp, speed, heroLoadout);
            var master = sim.SpawnMaster(hero, masterLoadout);
            return (hero, master);
        }

        void WalkTo(Unit u, Vector2 target)
        {
            float dist = Vector2.Distance(u.Position, target);
            sim.IssueMove(u, target);
            Run(dist / System.Math.Max(100f, u.CurrentMoveSpeed) + 0.15);
        }

        [Test]
        public void RoundStart_GrantsGold_ResetsOncePerRound_AndRevivesDeadHeroes()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (ikki, _) = SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (zen, _) = SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Rin);

            sim.StartMatch(s0, s1, Vector2.Zero);
            Assert.IsTrue(sim.Rounds.Enabled);
            Assert.IsTrue(sim.Rounds.Active);
            Assert.AreEqual(1, sim.Rounds.RoundNumber);
            Assert.AreEqual(RoundState.RoundDuration, sim.Rounds.Remaining, 0.01f);
            Assert.AreEqual(3125, ikki.Gold, "Kiritsugu grants +25% gold (2500 -> 3125)");
            Assert.AreEqual(RoundState.RoundGold, zen.Gold);

            // Once-per-round: Ikki F can be cast once in round 1, then locks until round 2.
            var ikkiF = IkkiF.Of(ikki);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, Vector2.Zero)));
            Run(1.6);
            Assert.IsTrue(ikkiF.Used);
            Assert.IsTrue(ikkiF.IsExhausted(sim, ikki));
            Assert.IsFalse(sim.Apply(ikki, Order.Cast(4, Vector2.Zero)), "Ikki F is once per round");

            // Kill Zenitsu, then end round -> next round revives Zenitsu and resets once-per-round.
            sim.ApplyDamage(ikki, zen, 9999f);
            Assert.IsFalse(zen.IsAlive);
            sim.EndRound(0);
            sim.Step(); // PendingNextRound -> StartRound

            Assert.AreEqual(2, sim.Rounds.RoundNumber);
            Assert.AreEqual(1, sim.Rounds.Team0Score);
            Assert.AreEqual(0, sim.Rounds.Team1Score);
            Assert.IsTrue(zen.IsAlive);
            Assert.AreEqual(zen.MaxHealth, zen.Health, 0.01f);
            Assert.AreEqual(
                sim.ComputeGoldGain(ikki, RoundState.RoundGold) * 2 + sim.ComputeGoldGain(ikki, RoundState.RoundWinGold),
                ikki.Gold,
                "Winning team earns RoundWinGold (+25% with Kiritsugu) in addition to round gold");
            Assert.AreEqual(RoundState.RoundGold * 2, zen.Gold, "Losing team receives only base round gold");
            Assert.IsFalse(ikkiF.Used);
            Assert.IsFalse(ikkiF.IsExhausted(sim, ikki));

            // Draw awards no win bonus to either team; Team 1 win awards RoundWinGold to Team 1 (even if dead on round end).
            int ikkiBeforeDraw = ikki.Gold;
            int zenBeforeDraw = zen.Gold;
            sim.EndRound(-1, RoundEndReason.TimeoutDraw);
            sim.Step();
            Assert.AreEqual(ikkiBeforeDraw + sim.ComputeGoldGain(ikki, RoundState.RoundGold), ikki.Gold, "Draw must not grant win bonus");
            Assert.AreEqual(zenBeforeDraw + RoundState.RoundGold, zen.Gold, "Draw must not grant win bonus");

            int ikkiBeforeLoss = ikki.Gold;
            int zenBeforeWin = zen.Gold;
            sim.ApplyDamage(ikki, zen, 9999f);
            Assert.IsFalse(zen.IsAlive);
            sim.EndRound(1, RoundEndReason.ZoneCapture);
            sim.Step();
            Assert.AreEqual(ikkiBeforeLoss + sim.ComputeGoldGain(ikki, RoundState.RoundGold), ikki.Gold, "Loser gets no win bonus");
            Assert.AreEqual(zenBeforeWin + RoundState.RoundWinGold + RoundState.RoundGold, zen.Gold, "Winning team hero gets RoundWinGold even if dead when round ended");
        }

        [Test]
        public void DefeatConfirmation_WaitsSevenSeconds_CancelsOnRevivePending_DrawsOnMutualWipeAndTimeout()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (ikki, _) = SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (zen, _) = SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Rin);
            sim.StartMatch(s0, s1, Vector2.Zero);

            // Kill team 1 -> 7s defeat confirmation timer starts.
            sim.ApplyDamage(ikki, zen, 9999f);
            Assert.AreEqual(RoundState.DefeatConfirmDuration, sim.Rounds.DefeatRemaining1, 0.01f);
            Assert.IsTrue(sim.Rounds.TryGetActiveDefeatCountdown(out int losing, out float rem));
            Assert.AreEqual(1, losing);
            Assert.AreEqual(7f, rem, 0.05f);

            // Revive pending cancels defeat timer.
            zen.RoundRevivePending = true;
            sim.Step();
            Assert.Less(sim.Rounds.DefeatRemaining1, 0f);
            zen.RoundRevivePending = false;

            // Fresh round: kill team 1 and let 7s expire -> team 0 wins.
            sim.RestartRound();
            sim.ApplyDamage(ikki, zen, 9999f);
            Run(6.5);
            Assert.AreEqual(0, sim.Rounds.Team0Score, "Still inside 7s confirm window");
            Run(0.7);
            Assert.AreEqual(1, sim.Rounds.Team0Score, "Team 0 awarded win after 7s");
            Assert.AreEqual(2, sim.Rounds.RoundNumber);

            // Mutual wipe -> draw (no score increment).
            sim.ApplyDamage(ikki, zen, 9999f);
            Run(1.0);
            sim.ApplyDamage(zen, ikki, 9999f);
            Run(6.5);
            Assert.AreEqual(1, sim.Rounds.Team0Score);
            Assert.AreEqual(0, sim.Rounds.Team1Score);
            Assert.AreEqual(3, sim.Rounds.RoundNumber);

            // Timeout (120s) -> draw.
            Run(120.2);
            Assert.AreEqual(1, sim.Rounds.Team0Score);
            Assert.AreEqual(0, sim.Rounds.Team1Score);
            Assert.AreEqual(4, sim.Rounds.RoundNumber);

            // Win target 12 ends match.
            for (int i = 0; i < 11; i++) sim.AddRoundWin(0);
            Assert.IsTrue(sim.Rounds.MatchEnded);
            Assert.AreEqual(0, sim.Rounds.MatchWinner);
            Assert.IsFalse(sim.Rounds.Active);
        }

        [Test]
        public void DefeatConfirmation_PausesRoundTimer_WhenKillOccursInFinalFiveSeconds()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (ikki, _) = SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (zen, _) = SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Rin);
            sim.StartMatch(s0, s1, Vector2.Zero);

            // Kill Team 1 with only 4 s remaining on the round clock -> round clock pauses during 7 s defeat confirm.
            Run(116.0);
            Assert.AreEqual(4f, sim.Rounds.Remaining, 0.1f);
            sim.ApplyDamage(ikki, zen, 9999f);
            Assert.AreEqual(RoundState.DefeatConfirmDuration, sim.Rounds.DefeatRemaining1, 0.05f);

            Run(5.0);
            Assert.AreEqual(1, sim.Rounds.RoundNumber, "Round must not time out while defeat confirmation is running");
            Assert.AreEqual(4f, sim.Rounds.Remaining, 0.15f, "Round clock stays paused during defeat confirmation");
            Assert.AreEqual(2f, sim.Rounds.DefeatRemaining1, 0.15f);

            Run(2.2);
            Assert.AreEqual(RoundEndReason.Elimination, sim.Rounds.LastEndReason);
            Assert.AreEqual(0, sim.Rounds.LastRoundWinner);
            Assert.AreEqual(1, sim.Rounds.Team0Score);
            Assert.AreEqual(2, sim.Rounds.RoundNumber);

            // Mutual wipe with 3 s left on round clock still resolves as MutualWipeDraw after 7 s.
            Run(117.0);
            sim.ApplyDamage(ikki, zen, 9999f);
            Run(1.0);
            sim.ApplyDamage(zen, ikki, 9999f);
            Run(6.5);
            Assert.AreEqual(RoundEndReason.MutualWipeDraw, sim.Rounds.LastEndReason);
            Assert.AreEqual(-1, sim.Rounds.LastRoundWinner);
            Assert.AreEqual(1, sim.Rounds.Team0Score);
            Assert.AreEqual(0, sim.Rounds.Team1Score);
            Assert.AreEqual(3, sim.Rounds.RoundNumber);
        }

        [Test]
        public void RoundTimeout_AwardsZoneProgressLeader_AndDrawsOnTie()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (ikki, _) = SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Kiritsugu, speed: 4000f);
            var (zen, _) = SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Rin, speed: 4000f);
            sim.StartMatch(s0, s1, Vector2.Zero);

            // Round 1: Team 0 builds 6 s capture progress vs Team 1's 2 s, then time runs out -> Team 0 wins via TimeoutZone.
            Run(RoundState.DefaultZoneActivationDelay + 0.1);
            ikki.Position = Vector2.Zero;
            Run(6.0);
            ikki.Position = s0;
            zen.Position = Vector2.Zero;
            Run(2.0);
            zen.Position = s1;
            Assert.Greater(sim.Rounds.ZoneProgress0, sim.Rounds.ZoneProgress1 + 3f);

            Run(RoundState.RoundDuration - RoundState.DefaultZoneActivationDelay - 7.5);
            Assert.AreEqual(RoundEndReason.TimeoutZone, sim.Rounds.LastEndReason);
            Assert.AreEqual(0, sim.Rounds.LastRoundWinner);
            Assert.AreEqual(1, sim.Rounds.Team0Score);
            Assert.AreEqual(0, sim.Rounds.Team1Score);
            Assert.AreEqual(2, sim.Rounds.RoundNumber);

            var snap = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, snap);
            Assert.AreEqual(RoundEndReason.TimeoutZone, mirror.Rounds.LastEndReason);
            Assert.AreEqual(0, mirror.Rounds.LastRoundWinner);

            // Round 2: equal non-zero capture progress (4 s vs 4 s) -> TimeoutDraw.
            Run(RoundState.DefaultZoneActivationDelay + 0.1);
            ikki.Position = Vector2.Zero;
            Run(4.0);
            ikki.Position = s0;
            zen.Position = Vector2.Zero;
            Run(4.0);
            zen.Position = s1;
            Assert.AreEqual(sim.Rounds.ZoneProgress0, sim.Rounds.ZoneProgress1, 0.05f);

            Run(RoundState.RoundDuration - RoundState.DefaultZoneActivationDelay - 7.5);
            Assert.AreEqual(RoundEndReason.TimeoutDraw, sim.Rounds.LastEndReason);
            Assert.AreEqual(-1, sim.Rounds.LastRoundWinner);
            Assert.AreEqual(1, sim.Rounds.Team0Score);
            Assert.AreEqual(0, sim.Rounds.Team1Score);
            Assert.AreEqual(3, sim.Rounds.RoundNumber);
        }

        [Test]
        public void ZoneOvertime_HoldsForContestOrTrailingTeam_RampsFivePercentPerSecond_AndUsesReturnGraceWick()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (ikki, _) = SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Kiritsugu, maxHp: 5000f);
            var (zen, _) = SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Rin, maxHp: 5000f);
            sim.StartMatch(s0, s1, Vector2.Zero);

            // Round 1: Team 0 builds 5 s capture progress vs Team 1's 2 s, then both contest when clock hits 0.
            Run(RoundState.DefaultZoneActivationDelay + 0.1);
            ikki.Position = Vector2.Zero;
            Run(5.0);
            ikki.Position = s0;
            zen.Position = Vector2.Zero;
            Run(2.0);
            ikki.Position = Vector2.Zero;

            Run(RoundState.RoundDuration - RoundState.DefaultZoneActivationDelay - 7.1);
            Assert.IsTrue(sim.Rounds.Active, "Round must stay active during zone contest overtime");
            Assert.AreEqual(1, sim.Rounds.RoundNumber);
            Assert.IsTrue(sim.Rounds.OvertimeActive);
            Assert.AreEqual(0f, sim.Rounds.Remaining, 0.01f);
            Assert.AreEqual(RoundState.OvertimeGraceDuration, sim.Rounds.OvertimeGraceRemaining, 0.05f);
            Assert.AreEqual(1.0f, sim.Rounds.OvertimeDamageMultiplier, 1e-4f);
            Assert.AreEqual(100f, sim.ApplyDamage(ikki, zen, 100f), 0.05f);

            // After 1.0 s of overtime -> +5% damage (1.05x).
            Run(1.0);
            Assert.AreEqual(1.05f, sim.Rounds.OvertimeDamageMultiplier, 1e-4f);
            Assert.AreEqual(5, sim.Rounds.OvertimeDamageBonusPercent);
            Assert.AreEqual(105f, sim.ApplyDamage(ikki, zen, 100f), 0.05f);

            // Leader (Team 0) leaves zone while trailing Team 1 stays inside -> overtime MUST continue and Team 1 gains progress!
            ikki.Position = s0;
            float p1BeforeLeaderLeft = sim.Rounds.ZoneProgress1;
            Run(2.0);
            Assert.IsTrue(sim.Rounds.Active, "Leader leaving zone cannot force instant victory while trailing team is inside");
            Assert.IsTrue(sim.Rounds.OvertimeActive);
            Assert.AreEqual(RoundState.OvertimeGraceDuration, sim.Rounds.OvertimeGraceRemaining, 0.05f);
            Assert.Greater(sim.Rounds.ZoneProgress1, p1BeforeLeaderLeft + 1.8f);
            Assert.AreEqual(1.15f, sim.Rounds.OvertimeDamageMultiplier, 1e-4f);
            Assert.AreEqual(15, sim.Rounds.OvertimeDamageBonusPercent);
            Assert.AreEqual(115f, sim.ApplyDamage(ikki, zen, 100f), 0.05f);
            Assert.AreEqual(115f, sim.EstimateHitDamage(ikki, zen, 100f, magical: false), 0.05f);

            // Trailing Team 1 steps out for 2.0 s (< 3.5 s grace wick) -> wick burns, then refills on return!
            zen.Position = s1;
            Run(2.0);
            Assert.IsTrue(sim.Rounds.Active, "3.5 s return grace keeps overtime alive after brief knockback/exit");
            Assert.IsTrue(sim.Rounds.IsOvertimeGraceBurning);
            Assert.AreEqual(RoundState.OvertimeGraceDuration - 2.0f, sim.Rounds.OvertimeGraceRemaining, 0.1f);

            var snap = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            Assert.IsTrue(mirror.Rounds.OvertimeActive);
            Assert.AreEqual(sim.Rounds.OvertimeElapsed, mirror.Rounds.OvertimeElapsed, 1e-4f);
            Assert.AreEqual(sim.Rounds.OvertimeGraceRemaining, mirror.Rounds.OvertimeGraceRemaining, 1e-4f);

            zen.Position = Vector2.Zero;
            sim.Step();
            Assert.AreEqual(RoundState.OvertimeGraceDuration, sim.Rounds.OvertimeGraceRemaining, 0.05f, "Returning to zone refills 3.5 s grace");
            Assert.IsFalse(sim.Rounds.IsOvertimeGraceBurning);

            // Trailing Team 1 stays outside for > 3.5 s -> grace expires and Team 0 (still ahead 5 s vs ~4 s) wins via TimeoutZone.
            zen.Position = s1;
            Run(RoundState.OvertimeGraceDuration + 0.15);
            Assert.AreEqual(RoundEndReason.TimeoutZone, sim.Rounds.LastEndReason);
            Assert.AreEqual(0, sim.Rounds.LastRoundWinner);
            Assert.AreEqual(1, sim.Rounds.Team0Score);
            Assert.IsFalse(sim.Rounds.OvertimeActive);
            Assert.AreEqual(0f, sim.Rounds.OvertimeElapsed, 1e-4f);
            Assert.AreEqual(0f, sim.Rounds.OvertimeGraceRemaining, 1e-4f);

            // Round 2: Team 0 leads (4 s vs 0 s) and hides outside; Team 1 enters zone 1 s before 0:00 -> overtime triggers,
            // Team 1 overtakes past 4 s, then 3.5 s later Team 1 wins via TimeoutZone!
            sim.Step(); // PendingNextRound -> Round 2
            Assert.AreEqual(2, sim.Rounds.RoundNumber);
            Run(RoundState.DefaultZoneActivationDelay + 0.1);
            ikki.Position = Vector2.Zero;
            Run(4.0);
            ikki.Position = s0;
            Run(RoundState.RoundDuration - RoundState.DefaultZoneActivationDelay - 5.1);
            zen.Position = Vector2.Zero;
            Run(1.0);
            Assert.AreEqual(2, sim.Rounds.RoundNumber);
            Assert.IsTrue(sim.Rounds.Active, "Trailing team alone in zone at 0:00 must trigger overtime");
            Assert.IsTrue(sim.Rounds.OvertimeActive);

            // Wait for Team 1 to surpass 4 s (3 s more) + 3.5 s grace -> Team 1 wins!
            Run(3.0 + RoundState.OvertimeGraceDuration + 0.3);
            Assert.AreEqual(RoundEndReason.TimeoutZone, sim.Rounds.LastEndReason);
            Assert.AreEqual(1, sim.Rounds.LastRoundWinner);
            Assert.AreEqual(1, sim.Rounds.Team1Score);
            Assert.AreEqual(3, sim.Rounds.RoundNumber);

            // Round 3: Team 0 leads in zone (5 s vs 0 s), enters overtime, but Team 1 kills Team 0 -> Team 1 wins Elimination after 7 s.
            Run(RoundState.DefaultZoneActivationDelay + 0.1);
            ikki.Position = Vector2.Zero;
            Run(5.0);
            zen.Position = Vector2.Zero;
            Run(RoundState.RoundDuration - RoundState.DefaultZoneActivationDelay - 4.0);
            Assert.IsTrue(sim.Rounds.OvertimeActive);

            sim.ApplyDamage(zen, ikki, 99999f);
            Assert.AreEqual(RoundState.DefeatConfirmDuration, sim.Rounds.DefeatRemaining0, 0.05f);
            Run(7.2);
            Assert.AreEqual(RoundEndReason.Elimination, sim.Rounds.LastEndReason);
            Assert.AreEqual(1, sim.Rounds.LastRoundWinner);
            Assert.AreEqual(2, sim.Rounds.Team1Score);
            Assert.AreEqual(4, sim.Rounds.RoundNumber);
            Assert.IsFalse(sim.Rounds.OvertimeActive);
        }

        [Test]
        public void ZoneOvertime_PreZeroRecentContestTriggersEntryBuffer_AndLateOvertimeGraceTapers()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (ikki, _) = SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Kiritsugu, maxHp: 5000f);
            var (zen, _) = SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Rin, maxHp: 5000f);
            sim.StartMatch(s0, s1, Vector2.Zero);

            // Round 1: Team 0 builds a lead (5 s vs 0 s); Team 1 contests until 1.0 s before 0:00, then is knocked out.
            Run(RoundState.DefaultZoneActivationDelay + 0.1);
            ikki.Position = Vector2.Zero;
            Run(5.0);
            ikki.Position = s0;
            Run(RoundState.RoundDuration - RoundState.DefaultZoneActivationDelay - 7.1);
            zen.Position = Vector2.Zero;
            Run(1.0); // clock ~1.0 s left, entry buffer armed at 3.0 s
            zen.Position = s1;
            Run(0.5); // clock ~0.5 s left, entry buffer ~2.5 s -> verify snapshot round-trips
            Assert.IsFalse(sim.Rounds.OvertimeActive);
            Assert.AreEqual(RoundState.OvertimeEntryBufferDuration - 0.5f, sim.Rounds.OvertimeEntryGraceRemaining, 0.15f);
            var preSnap = Snapshot(sim);
            var preMirror = new Simulation(isAuthority: false);
            Restore(preMirror, preSnap);
            CollectionAssert.AreEqual(preSnap, Snapshot(preMirror));
            Assert.AreEqual(sim.Rounds.OvertimeEntryGraceRemaining, preMirror.Rounds.OvertimeEntryGraceRemaining, 1e-4f);

            // Clock hits 0:00 while Team 1 is outside -> overtime MUST still start with ~2.0 s remaining on the burning wick!
            Run(0.6);
            Assert.IsTrue(sim.Rounds.Active, "Recent zone contest before 0:00 must trigger overtime instead of instant timeout");
            Assert.IsTrue(sim.Rounds.OvertimeActive);
            Assert.IsTrue(sim.Rounds.IsOvertimeGraceBurning);
            Assert.AreEqual(0f, sim.Rounds.OvertimeEntryGraceRemaining, 1e-4f);
            Assert.AreEqual(RoundState.OvertimeEntryBufferDuration - 1.1f, sim.Rounds.OvertimeGraceRemaining, 0.2f);

            // Team 1 re-enters within the entry wick -> refills to full 3.5 s, then both contest into late overtime (40 s).
            zen.Position = Vector2.Zero;
            ikki.Position = Vector2.Zero;
            sim.Step();
            Assert.AreEqual(RoundState.OvertimeGraceDuration, sim.Rounds.OvertimeGraceRemaining, 0.05f);
            Assert.IsFalse(sim.Rounds.IsOvertimeGraceBurning);

            // Advance 30 s into overtime (midway through 20..40 s taper) -> max grace halfway between 3.5 s and 1.75 s.
            Run(30.0);
            Assert.IsTrue(sim.Rounds.OvertimeActive);
            float expectedMid = 0.5f * (RoundState.OvertimeGraceDuration + RoundState.OvertimeMinGraceDuration);
            Assert.AreEqual(expectedMid, sim.Rounds.OvertimeMaxGraceDuration, 0.05f);
            Assert.AreEqual(expectedMid, sim.Rounds.OvertimeGraceRemaining, 0.05f);

            // Advance past 40 s of overtime -> max grace clamps to OvertimeMinGraceDuration (1.75 s).
            Run(12.0);
            Assert.AreEqual(RoundState.OvertimeMinGraceDuration, sim.Rounds.OvertimeMaxGraceDuration, 0.02f);
            Assert.AreEqual(RoundState.OvertimeMinGraceDuration, sim.Rounds.OvertimeGraceRemaining, 0.05f);

            // Leaving zone at 42 s expires after ~1.75 s (well before base 3.5 s).
            zen.Position = s1;
            Run(1.0);
            Assert.IsTrue(sim.Rounds.Active);
            Assert.IsTrue(sim.Rounds.OvertimeActive);
            Run(0.95);
            Assert.AreEqual(RoundEndReason.TimeoutZone, sim.Rounds.LastEndReason);
            Assert.AreEqual(0, sim.Rounds.LastRoundWinner);
            Assert.IsFalse(sim.Rounds.OvertimeActive);
        }

        [Test]
        public void CaptureZone_CountsGroundCombosAndHighNonComboLaunches_ButExcludesSkyFlightCombos()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (li, _) = SpawnPair(0, Vector2.Zero, Loadouts.LiShuwen, Loadouts.Kiritsugu, maxHp: 50000f);
            var (zen, _) = SpawnPair(1, new Vector2(120f, 0f), Loadouts.Zenitsu, Loadouts.Rin, maxHp: 50000f);
            sim.StartMatch(s0, s1, Vector2.Zero);

            Run(RoundState.DefaultZoneActivationDelay + 0.1);
            Assert.IsTrue(sim.Rounds.IsCaptureZoneActive);
            Assert.IsTrue(sim.Rounds.ZoneContested);

            // Li Shuwen ground G combo (IsComboProtected = true, height 0) MUST still contest the zone.
            Assert.IsTrue(sim.GiveHeroRelic(li));
            Assert.IsTrue(sim.Apply(li, Order.Cast(8, zen.Position))); // LiShuwenCombo (slot G)
            Run(1.5);
            Assert.IsTrue(li.IsComboProtected, "Li Shuwen should be in protected ground combo");
            float p1Before = sim.Rounds.ZoneProgress1;
            Run(1.0);
            Assert.IsTrue(sim.Rounds.ZoneContested, "Ground combo hero must still contest the capture zone");
            Assert.AreEqual(p1Before, sim.Rounds.ZoneProgress1, 0.05f, "Victim must not gain capture progress during Li Shuwen ground combo");

            // Non-combo high launch (e.g. knockup/Zenitsu E/R > 500 u) MUST still count in the zone.
            sim.ForceEndHeroCombos(li);
            li.Position = Vector2.Zero;
            zen.Position = s1;
            sim.ApplyKnockback(li, zen, Vector2.UnitX, 10f, 2.0f, height: 800f);
            Run(0.6);
            Assert.Greater(sim.UnitHeight(li), RoundState.ZoneMaxHeight);
            Assert.IsFalse(li.IsComboProtected);
            float p0HighStart = sim.Rounds.ZoneProgress0;
            Run(0.5);
            Assert.Greater(sim.Rounds.ZoneProgress0, p0HighStart + 0.4f, "Non-combo high launch (> 500 u) must still count in zone");

            // Sky-flying combo (Zenitsu G flight) MUST NOT contest the zone.
            Run(1.0);
            li.Position = Vector2.Zero;
            zen.Position = new Vector2(120f, 0f);
            Assert.IsTrue(sim.GiveHeroRelic(zen));
            Assert.IsTrue(sim.Apply(zen, Order.Cast(9, Vector2.Zero)));
            Run(8.5); // past Charging (3s) + Overcharge (1.5s) + Teleport (0.3s) + Cinematic (3s) -> Flight (4123 u)
            Assert.IsTrue(zen.IsComboProtected);
            Assert.Greater(sim.UnitHeight(zen), RoundState.ZoneMaxHeight);
            float p0BeforeSky = sim.Rounds.ZoneProgress0;
            Run(1.0);
            Assert.IsFalse(sim.Rounds.ZoneContested, "Sky-flying combo must not contest capture zone");
            Assert.Greater(sim.Rounds.ZoneProgress0, p0BeforeSky + 0.8f);
        }

        [Test]
        public void ZoneOvertime_ShrinksSmoothlyAfterTenSeconds_ByFivePercentPerSecond_DownToMinusSeventyFivePercent()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (ikki, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Kiritsugu, maxHp: 5000f);
            var (zen, _) = SpawnPair(1, new Vector2(100f, 0f), Loadouts.Zenitsu, Loadouts.Rin, maxHp: 5000f);
            sim.StartMatch(s0, s1, Vector2.Zero);

            // Enter overtime contested at center.
            Run(RoundState.RoundDuration);
            Assert.IsTrue(sim.Rounds.OvertimeActive);
            Assert.AreEqual(RoundState.DefaultZoneRadius, sim.Rounds.ZoneRadius, 0.01f);

            // First 10 s of overtime: zone stays at 100% (1200 u).
            Run(10.0);
            Assert.AreEqual(1.0f, sim.Rounds.OvertimeZoneScale, 1e-3f);
            Assert.AreEqual(RoundState.DefaultZoneRadius, sim.Rounds.ZoneRadius, 0.5f);

            // 10.5 s (half-second check for smooth continuous shrink, not 1 s steps): -2.5% -> 1170 u.
            Run(0.5);
            Assert.AreEqual(0.975f, sim.Rounds.OvertimeZoneScale, 0.005f, "Zone radius must shrink continuously rather than in 1 s jumps");
            Assert.AreEqual(RoundState.DefaultZoneRadius * 0.975f, sim.Rounds.ZoneRadius, 6f);

            // 15.0 s (5 s into shrink): -25% -> 1050 u; verify snapshot round-trips!
            Run(4.5);
            Assert.AreEqual(0.75f, sim.Rounds.OvertimeZoneScale, 0.005f);
            Assert.AreEqual(RoundState.DefaultZoneRadius * 0.75f, sim.Rounds.ZoneRadius, 6f);
            var snap = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            Assert.AreEqual(sim.Rounds.ZoneRadius, mirror.Rounds.ZoneRadius, 1e-3f);

            // 25.0 s (15 s into shrink) and 30.0 s: clamped at -75% (25% size = 350 u).
            Run(10.0);
            Assert.AreEqual(0.25f, sim.Rounds.OvertimeZoneScale, 1e-4f);
            Assert.AreEqual(RoundState.DefaultZoneRadius * 0.25f, sim.Rounds.ZoneRadius, 0.5f);
            Run(5.0);
            Assert.AreEqual(0.25f, sim.Rounds.OvertimeZoneScale, 1e-4f);
            Assert.AreEqual(RoundState.DefaultZoneRadius * 0.25f, sim.Rounds.ZoneRadius, 0.5f);

            // Hero pushed to 400 u (inside original 1400 u, outside shrunk 350 u) leaves zone -> current grace expires -> Team 0 wins!
            zen.Position = new Vector2(400f, 0f);
            Run(sim.Rounds.OvertimeMaxGraceDuration + 0.15);
            Assert.AreEqual(RoundEndReason.TimeoutZone, sim.Rounds.LastEndReason);
            Assert.AreEqual(0, sim.Rounds.LastRoundWinner);
            sim.Step(); // Next round restores full 1400 u radius.
            Assert.AreEqual(RoundState.DefaultZoneRadius, sim.Rounds.ZoneRadius, 0.01f);
        }

        [Test]
        public void CaptureZone_ScalesBaseRadiusWithTeamSize_3v3_4v4_5v5_AndPreservesAcrossDuel()
        {
            Assert.AreEqual(1400f, RoundState.DefaultZoneRadius, 0.01f);
            Assert.AreEqual(1400f, RoundState.ComputeZoneRadiusForTeamSize(1), 0.01f);
            Assert.AreEqual(1400f, RoundState.ComputeZoneRadiusForTeamSize(2), 0.01f);
            Assert.AreEqual(1400f * 1.15f, RoundState.ComputeZoneRadiusForTeamSize(3), 0.01f);
            Assert.AreEqual(1400f * 1.30f, RoundState.ComputeZoneRadiusForTeamSize(4), 0.01f);
            Assert.AreEqual(1400f * 1.45f, RoundState.ComputeZoneRadiusForTeamSize(5), 0.01f);

            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            for (int i = 0; i < 3; i++)
            {
                SpawnPair(0, s0 + new Vector2(0f, i * 60f), Loadouts.Ikki, Loadouts.Kiritsugu);
                SpawnPair(1, s1 + new Vector2(0f, i * 60f), Loadouts.Zenitsu, Loadouts.Rin);
            }
            sim.StartMatch(s0, s1, Vector2.Zero);
            Assert.AreEqual(1400f * 1.15f, sim.Rounds.BaseZoneRadius, 0.01f, "3v3 normal round must widen zone by +15% (1610 u).");

            // Add 4th hero to each team before next round -> 4v4 (+30% = 1820 u).
            SpawnPair(0, s0 + new Vector2(0f, 240f), Loadouts.Vespa, Loadouts.Ilyasviel);
            SpawnPair(1, s1 + new Vector2(0f, 240f), Loadouts.LiShuwen, Loadouts.Len);
            sim.StartRound();
            Assert.AreEqual(1400f * 1.30f, sim.Rounds.BaseZoneRadius, 0.01f, "4v4 normal round must widen zone by +30% (1820 u).");

            // Duel round overrides to 700 u, then next normal round restores 4v4 scaled radius (1820 u).
            sim.StartDuelEventRound(showBriefing: false);
            Assert.AreEqual(DuelState.ZoneRadius, sim.Rounds.BaseZoneRadius, 0.01f);
            sim.EndRound(0, RoundEndReason.Forced);
            sim.Step();
            Assert.AreEqual(1400f * 1.30f, sim.Rounds.BaseZoneRadius, 0.01f);
        }

        [Test]
        public void CaptureZone_ActivatesAfterDelay_WinsAtTwentySeconds_FreezesContested_IgnoresComboProtected_AndNoDecay()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (ikki, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Kiritsugu, speed: 4000f, maxHp: 50000f);
            var (zen, _) = SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Rin, speed: 4000f, maxHp: 50000f);
            sim.StartMatch(s0, s1, Vector2.Zero);

            // Inactive for DefaultZoneActivationDelay (25s): standing inside grants 0 progress and 0 contest seconds.
            Assert.IsFalse(sim.Rounds.IsCaptureZoneActive);
            Assert.AreEqual(RoundState.DefaultZoneActivationDelay, sim.Rounds.ZoneActivationRemaining, 0.01f);
            Run(RoundState.DefaultZoneActivationDelay - 0.5);
            Assert.IsFalse(sim.Rounds.IsCaptureZoneActive);
            Assert.AreEqual(0f, sim.Rounds.ZoneProgress0, 0.001f);
            Assert.AreEqual(0f, ikki.ZoneContestSeconds, 0.001f);

            // Cross activation threshold -> zone activates and Team 0 stands in zone for 8s.
            Run(0.6);
            Assert.IsTrue(sim.Rounds.IsCaptureZoneActive);
            Run(8.0);
            Assert.AreEqual(8f, sim.Rounds.ZoneProgress0, 0.15f);
            Assert.IsFalse(sim.Rounds.ZoneContested);

            // Leave zone -> progress does not decay.
            WalkTo(ikki, s0);
            float progressAfterLeave = sim.Rounds.ZoneProgress0;
            Run(2.0);
            Assert.AreEqual(progressAfterLeave, sim.Rounds.ZoneProgress0, 0.05f, "Capture progress must not decay");

            // Both teams inside -> contested, neither gains progress.
            sim.IssueMove(ikki, new Vector2(-100f, 0f));
            sim.IssueMove(zen, new Vector2(100f, 0f));
            Run(1.0);
            float p0BeforeContest = sim.Rounds.ZoneProgress0;
            float p1BeforeContest = sim.Rounds.ZoneProgress1;
            Run(2.0);
            Assert.IsTrue(sim.Rounds.ZoneContested);
            Assert.AreEqual(p0BeforeContest, sim.Rounds.ZoneProgress0, 0.05f);
            Assert.AreEqual(p1BeforeContest, sim.Rounds.ZoneProgress1, 0.05f);

            // Zenitsu enters protected combo flight -> cannot contest, Team 0 finishes 20s capture and wins!
            Assert.IsTrue(sim.GiveHeroRelic(zen));
            Assert.IsTrue(sim.Apply(zen, Order.Cast(9, Vector2.Zero))); // Zenitsu G combo
            Run(3.5); // charge (3s) + launch into sky -> IsComboProtected
            Assert.IsTrue(zen.IsComboProtected);
            Run(13.0);

            Assert.AreEqual(1, sim.Rounds.Team0Score);
            Assert.AreEqual(2, sim.Rounds.RoundNumber);
            Assert.AreEqual(0f, sim.Rounds.ZoneProgress0, 0.01f);
            Assert.IsFalse(sim.Rounds.IsCaptureZoneActive, "New round resets capture zone activation delay");
            Assert.Greater(sim.Rounds.ZoneActivationRemaining, RoundState.DefaultZoneActivationDelay - 3f);
        }

        [Test]
        public void RoundEnd_ForcesCombosToEnd_TeleportsToSpawn_AndRestoresFullHp()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (ikki, _) = SpawnPair(0, new Vector2(400f, 400f), Loadouts.Ikki, Loadouts.Kiritsugu);
            var (zen, _) = SpawnPair(1, new Vector2(700f, 400f), Loadouts.Zenitsu, Loadouts.Rin);
            sim.StartMatch(s0, s1, Vector2.Zero);

            Assert.IsTrue(sim.GiveHeroRelic(ikki));
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, Vector2.Zero))); // F
            Run(1.6);
            // Drop Ikki to 20% HP so Ikki G time slow is strong, then activate G combo.
            sim.ApplyDamage(zen, ikki, ikki.MaxHealth * 0.8f);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(12, Vector2.Zero))); // G combo
            Run(5.2);
            Assert.Less(sim.GlobalTimeScale, 0.99f, "Ikki G time slow is active");

            sim.EndRound(0);
            Assert.AreEqual(1f, sim.GlobalTimeScale, 0.001f, "Combo force-ended on round end");
            Assert.IsNull(IkkiComboTimeSlowModifier.Of(ikki));
            Assert.Less(Vector2.Distance(ikki.Position, s0), 5f, "Returned to team spawn");
            Assert.AreEqual(ikki.MaxHealth, ikki.Health, 1e-3f, "Living hero restored to full HP on round end");
        }

        [Test]
        public void RoundStart_RestoresFullHealth_AndGrantsFifteenSecondHastePausedDuringBuyPhase()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (ikki, kiri) = SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Kiritsugu, speed: 300f, maxHp: 2000f);
            var (zen, rin) = SpawnPair(1, s1, Loadouts.Ikki, Loadouts.Rin, speed: 350f, maxHp: 2000f);

            // Pre-round chip damage on living heroes is healed to full on Round 1 start.
            sim.ApplyDamage(zen, ikki, 1500f);
            sim.ApplyDamage(ikki, zen, 700f);
            sim.StartMatch(s0, s1, Vector2.Zero, buyTime: RoundState.DefaultBuyTime);

            Assert.AreEqual(ikki.MaxHealth, ikki.Health, 1e-3f, "Round 1 start restores full HP");
            Assert.AreEqual(zen.MaxHealth, zen.Health, 1e-3f, "Round 1 start restores full HP");
            Assert.AreEqual(300f + RoundState.RoundStartMoveSpeedBonus, ikki.CurrentMoveSpeed, 1e-3f);
            Assert.AreEqual(350f + RoundState.RoundStartMoveSpeedBonus, zen.CurrentMoveSpeed, 1e-3f);
            Assert.IsNull(RoundStartHasteModifier.Of(kiri), "Masters do not receive hero round-start haste");
            Assert.IsNull(RoundStartHasteModifier.Of(rin));

            // Countdown pauses during Buy Phase while speed boost is active and undispellable.
            Run(3.0);
            Assert.IsTrue(sim.Rounds.InBuyPhase);
            var ikkiHaste = RoundStartHasteModifier.Of(ikki);
            Assert.IsNotNull(ikkiHaste);
            Assert.AreEqual(RoundState.RoundStartMoveSpeedDuration, ikkiHaste.Remaining, 1e-3f);
            sim.Dispel(ikki, strong: true, buffs: true, debuffs: true);
            Assert.IsNotNull(RoundStartHasteModifier.Of(ikki), "Round-start haste must be undispellable");

            // Snapshot round-trips RoundStartHasteModifier bit-identically.
            var bytes = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            Assert.AreEqual(ikki.CurrentMoveSpeed, mirror.GetUnit(ikki.Id).CurrentMoveSpeed, 1e-3f);

            // Exit remaining 2 s of Buy Phase -> full 15 s haste countdown runs, then expires cleanly.
            Run(2.1);
            Assert.IsFalse(sim.Rounds.InBuyPhase);
            Assert.AreEqual(300f + RoundState.RoundStartMoveSpeedBonus, ikki.CurrentMoveSpeed, 1e-3f);
            Run(14.5);
            Assert.IsNotNull(RoundStartHasteModifier.Of(ikki), "Haste should still be active at 14.6 s");
            Run(0.6);
            Assert.IsNull(RoundStartHasteModifier.Of(ikki), "Haste expires after 15 s");
            Assert.AreEqual(300f, ikki.CurrentMoveSpeed, 1e-3f);
            Assert.AreEqual(350f, zen.CurrentMoveSpeed, 1e-3f);

            // Round 2: surviving damaged hero + dead hero both enter at full HP with fresh 10 s haste.
            sim.ApplyDamage(zen, ikki, 1900f);
            sim.ApplyDamage(ikki, zen, 9999f);
            Assert.IsTrue(ikki.IsAlive && ikki.Health < 200f);
            Assert.IsFalse(zen.IsAlive);
            sim.EndRound(0);
            sim.Step();

            Assert.AreEqual(2, sim.Rounds.RoundNumber);
            Assert.AreEqual(ikki.MaxHealth, ikki.Health, 1e-3f, "Surviving damaged hero starts Round 2 at full HP");
            Assert.AreEqual(zen.MaxHealth, zen.Health, 1e-3f, "Revived hero starts Round 2 at full HP");
            Assert.AreEqual(RoundState.RoundStartMoveSpeedDuration, RoundStartHasteModifier.Of(ikki).Remaining, 1e-3f);
            Assert.AreEqual(RoundState.RoundStartMoveSpeedDuration, RoundStartHasteModifier.Of(zen).Remaining, 1e-3f);
        }

        [Test]
        public void HolyGrail_RoundSixGrantsShards_KiritsuguGetsTwo_AndAllFourBoonsWorkOnce()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (ikki, kiri) = SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (zen, rin) = SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Rin);
            sim.StartMatch(s0, s1, Vector2.Zero);

            for (int r = 2; r <= 6; r++)
            {
                sim.EndRound(-1);
                sim.Step();
            }
            Assert.AreEqual(6, sim.Rounds.RoundNumber);
            Assert.AreEqual(2, ikki.GrailShards, "Kiritsugu grants 2 Holy Grail shards at round 6");
            Assert.AreEqual(1, zen.GrailShards, "Other masters grant 1 Holy Grail shard at round 6");

            // Give Ikki 1 more shard so we can test all 3 boons (2 from Kiritsugu + 1 = 3).
            sim.AddHolyGrailShards(ikki, 1);
            float baseStr = ikki.BaseStrength, baseAgi = ikki.BaseAgility, baseInt = ikki.BaseIntelligence;

            // Boon 1: all stats bonus.
            Assert.IsTrue(sim.SpendHolyGrailShard(ikki, RoundState.BoonStats));
            Assert.AreEqual(baseStr + RoundState.GrailStatBonus, ikki.BaseStrength, 0.01f);
            Assert.AreEqual(baseAgi + RoundState.GrailStatBonus, ikki.BaseAgility, 0.01f);
            Assert.AreEqual(baseInt + RoundState.GrailStatBonus, ikki.BaseIntelligence, 0.01f);
            Assert.IsFalse(sim.SpendHolyGrailShard(ikki, RoundState.BoonStats), "Each boon can only be taken once");

            // Boon 2: Empowered Seals.
            Assert.IsTrue(sim.SpendHolyGrailShard(ikki, RoundState.BoonEmpoweredSeals));
            Assert.IsTrue(kiri.MasterEmpowered);

            // Boon 3: Master Upgrade.
            Assert.IsTrue(sim.SpendHolyGrailShard(ikki, RoundState.BoonMasterUpgrade));
            Assert.IsTrue(kiri.MasterUpgraded);
            Assert.AreEqual(0, ikki.GrailShards);
            Assert.IsFalse(sim.SpendHolyGrailShard(zen, RoundState.GrailBoonCount + 1), "Out-of-range boon id is rejected");
        }

        [Test]
        public void HeroRelic_RequiresBaseShopAndGold_UnlocksAbilitiesAndOverridesStats()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (ikki, _) = SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Kiritsugu, speed: 4000f);
            var (zen, _) = SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Rin, speed: 4000f);
            sim.StartMatch(s0, s1, Vector2.Zero);

            // Relic locks Ikki G and Zenitsu G during matches (Zenitsu F is unlocked by Yellow 4 talent).
            Assert.IsTrue(IkkiCombo.Of(ikki).IsLocked(sim, ikki));
            Assert.IsTrue(ZenitsuF.Of(zen).IsHiddenSlot(zen));
            Assert.IsTrue(ZenitsuCombo.Of(zen).IsLocked(sim, zen));
            Assert.IsFalse(sim.Apply(zen, Order.Cast(4, Vector2.Zero)), "Zenitsu F hidden/locked without Yellow 4 talent");
            Assert.IsFalse(sim.Apply(zen, Order.Cast(9, Vector2.Zero)), "Zenitsu G locked without relic");

            // Ikki F without relic has base duration/agility and does not swap to F-F.
            var ikkiF = IkkiF.Of(ikki);
            float baseDur = ikkiF.Duration;
            float baseAgi = ikkiF.BonusAgility;
            Assert.AreEqual(baseDur, ikkiF.EffectiveDuration(ikki), 0.01f);
            Assert.AreEqual(baseAgi, ikkiF.EffectiveBonusAgility(ikki), 0.01f);

            // Cannot buy outside Base Shop or without 10000 gold.
            WalkTo(ikki, Vector2.Zero);
            Assert.IsFalse(sim.IsInBaseShop(ikki));
            ikki.Gold = 10000;
            Assert.IsFalse(sim.BuyHeroRelic(ikki), "Outside Base Shop");
            WalkTo(ikki, s0);
            Assert.IsTrue(sim.IsInBaseShop(ikki));
            ikki.Gold = 9999;
            Assert.IsFalse(sim.BuyHeroRelic(ikki), "Not enough gold");

            // Buy relic at Base Shop.
            ikki.Gold = 10000;
            Assert.IsTrue(sim.BuyHeroRelic(ikki));
            Assert.AreEqual(0, ikki.Gold);
            Assert.IsTrue(ikki.HasItem(ItemId.IkkiRelic));
            Assert.IsFalse(IkkiCombo.Of(ikki).IsLocked(sim, ikki));
            Assert.AreEqual(30f, ikkiF.EffectiveDuration(ikki), 0.01f);
            Assert.AreEqual(15f, ikkiF.EffectiveBonusAgility(ikki), 0.01f);
            Assert.IsFalse(sim.BuyHeroRelic(ikki), "Cannot buy duplicate relic");

            // Relic unlocks G combo and boosts F stats/duration (F-F is unlocked by Yellow 3 ShuraMastery).
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, Vector2.Zero)));
            Run(1.6);
            Assert.IsInstanceOf<IkkiF>(sim.ActiveForm(ikki, 4));
            Assert.IsTrue(IkkiCombo.Of(ikki).CanUseInCurrentState(sim, ikki));

            // Zenitsu relic unlocks G combo only (F and mark charge gain moved to Zenitsu talents).
            Assert.AreEqual(0f, ZenitsuD.Of(zen).EffectiveMarkChargeGain(zen), 0.01f);
            Assert.IsTrue(sim.IsInBaseShop(zen));
            zen.Gold = 10000;
            Assert.IsTrue(sim.BuyHeroRelic(zen));
            Assert.IsTrue(ZenitsuF.Of(zen).IsHiddenSlot(zen));
            Assert.IsFalse(ZenitsuCombo.Of(zen).IsLocked(sim, zen));
            Assert.AreEqual(0f, ZenitsuD.Of(zen).EffectiveMarkChargeGain(zen), 0.01f);
        }

        [Test]
        public void ZelretchSword_AutoSyncsWithRin_RefreshesBaseAndUpgradedCooldowns()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (ikki, rin) = SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Rin);
            SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Kiritsugu);
            sim.StartMatch(s0, s1, Vector2.Zero);

            int swordSlot = ikki.FindItemSlot(ItemId.ZelretchSword);
            Assert.GreaterOrEqual(swordSlot, 0, "Rin automatically grants Zelretch Sword");

            // Switching master removes and restores the sword.
            sim.SetMasterLoadout(rin, Loadouts.Kiritsugu);
            Assert.IsFalse(ikki.HasItem(ItemId.ZelretchSword));
            sim.SetMasterLoadout(rin, Loadouts.Rin);
            swordSlot = ikki.FindItemSlot(ItemId.ZelretchSword);
            Assert.GreaterOrEqual(swordSlot, 0);

            // Base Rin: cast Q, F, G (with relic), and GuardCharm so all have real cooldowns.
            Assert.IsTrue(sim.GiveHeroRelic(ikki));
            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.GuardCharm, preferMain: true));
            int itemSlot = ikki.FindItemSlot(ItemId.GuardCharm);

            Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, Vector2.Zero))); // F (once per round)
            Run(1.6);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(12, Vector2.Zero))); // G combo (puts G on long CD)
            Run(5.2);
            sim.ForceEndHeroCombos(ikki);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, new Vector2(-1900f, 0f)))); // Q
            Run(0.7);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(itemSlot))); // GuardCharm (20s CD)

            float comboCdBefore = IkkiCombo.Of(ikki).CooldownRemaining;
            Assert.Greater(comboCdBefore, 10f);
            Assert.Greater(ikki.Abilities[0].CooldownRemaining, 0.5f);
            Assert.Greater(ikki.Inventory[itemSlot].CooldownRemaining, 10f);

            // Base sword refreshes Q and GuardCharm, leaves G and F.Used untouched, sets sword CD to 180s.
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(swordSlot)));
            Assert.AreEqual(0f, ikki.Abilities[0].CooldownRemaining, 0.001f);
            Assert.AreEqual(0f, ikki.Inventory[itemSlot].CooldownRemaining, 0.001f);
            Assert.AreEqual(comboCdBefore, IkkiCombo.Of(ikki).CooldownRemaining, 0.1f, "Base sword does not refresh combo");
            Assert.IsTrue(IkkiF.Of(ikki).Used, "Base sword does not reset once_per_round");
            Assert.AreEqual(180f, ikki.Inventory[swordSlot].CooldownRemaining, 0.05f);

            // Upgraded Rin: refreshes combo + once_per_round, CD = sum of refreshed CDs (or 5s when empty).
            rin.MasterUpgraded = true;
            sim.Wtf = true;
            sim.Wtf = false; // resets all CDs + F.Used
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, Vector2.Zero))); // F
            Run(1.6);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(12, Vector2.Zero))); // G
            Run(5.2);
            sim.ForceEndHeroCombos(ikki);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, new Vector2(-1900f, 0f)))); // Q
            Run(0.5);

            float expectedSum = 0f;
            for (int i = 0; i < ikki.Abilities.Count; i++) expectedSum += ikki.Abilities[i].CooldownRemaining;
            Assert.Greater(expectedSum, 10f);

            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(swordSlot)));
            Assert.AreEqual(0f, ikki.Abilities[0].CooldownRemaining, 0.001f);
            Assert.AreEqual(0f, IkkiCombo.Of(ikki).CooldownRemaining, 0.001f);
            Assert.IsFalse(IkkiF.Of(ikki).Used, "Upgraded Rin sword resets once_per_round");
            Assert.AreEqual(expectedSum, ikki.Inventory[swordSlot].CooldownRemaining, 0.1f, "CD = sum of refreshed CDs");

            // Upgraded Rin passive toggle: disabling combo refresh skips G while still refreshing Q and using sum-of-CDs formula.
            Assert.IsTrue(sim.ToggleMasterPassive(ikki));
            Assert.IsTrue(MasterProvisionPassive.Of(rin).DisableZelretchComboRefresh);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, Snapshot(sim));
            Assert.IsTrue(MasterProvisionPassive.Of(mirror.GetUnit(rin.Id)).DisableZelretchComboRefresh, "Rin toggle must survive snapshot round-trip");

            sim.Wtf = true;
            sim.Wtf = false;
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, Vector2.Zero))); // F
            Run(1.6);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(12, Vector2.Zero))); // G
            Run(5.2);
            sim.ForceEndHeroCombos(ikki);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, new Vector2(-1900f, 0f)))); // Q
            Run(0.5);

            float gCdBeforeToggle = IkkiCombo.Of(ikki).CooldownRemaining;
            float qCdBeforeToggle = ikki.Abilities[0].CooldownRemaining;
            float expectedNonComboSum = 0f;
            for (int i = 0; i < ikki.Abilities.Count; i++)
                if (!ikki.Abilities[i].IsCombo) expectedNonComboSum += ikki.Abilities[i].CooldownRemaining;
            Assert.Greater(gCdBeforeToggle, 100f);
            Assert.Greater(qCdBeforeToggle, 0.5f);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(swordSlot)));
            Assert.AreEqual(0f, ikki.Abilities[0].CooldownRemaining, 0.001f);
            Assert.AreEqual(gCdBeforeToggle, IkkiCombo.Of(ikki).CooldownRemaining, 0.1f, "Toggled-off Rin passive must NOT refresh combo CD");
            Assert.IsFalse(IkkiF.Of(ikki).Used, "Non-combo once_per_round still resets");
            Assert.AreEqual(expectedNonComboSum, ikki.Inventory[swordSlot].CooldownRemaining, 0.1f, "Zelretch CD must equal non-combo sum only");

            // Empty refresh -> 5s CD.
            sim.Wtf = true;
            sim.Wtf = false;
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(swordSlot)));
            Assert.AreEqual(5f, ikki.Inventory[swordSlot].CooldownRemaining, 0.05f);

            // Upgraded Zelretch accounts for ALL missing VespaW charges (not only the single active recharge timer)
            // and ZenitsuD Red 1 retaliationCooldown reset via ResetRoundUsageCooldown.
            sim = new Simulation();
            var (vespa, rinV) = SpawnPair(0, s0, Loadouts.Vespa, Loadouts.Rin);
            var (zen, rinZ) = SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Rin);
            sim.StartMatch(s0, s1, Vector2.Zero);
            rinV.MasterUpgraded = true;
            rinZ.MasterUpgraded = true;

            var vw = VespaW.Of(vespa);
            for (int c = 0; c < 3; c++)
            {
                Assert.IsTrue(sim.Apply(vespa, Order.Cast(2, vespa.Position + new Vector2(100f, 0f))));
                Run(0.55);
            }
            Assert.AreEqual(0, vw.Charges);
            int vSword = vespa.FindItemSlot(ItemId.ZelretchSword);
            float expectedWRestored = vw.ChargeRestoreRemaining + 2f * vw.ChargeRestoreTime;
            Assert.IsTrue(sim.Apply(vespa, Order.UseItem(vSword)));
            Assert.AreEqual(3, vw.Charges);
            Assert.AreEqual(expectedWRestored, vespa.Inventory[vSword].CooldownRemaining, 0.25f,
                "Zelretch CD must bill all restored VespaW charges, not just 1 recharge timer");

            Assert.IsTrue(sim.AddTalentCurrency(zen, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(zen, ZenitsuTalents.ThunderRetaliation));
            var zd = ZenitsuD.Of(zen);
            zd.StoredCharge = zd.EffectiveMaxCharge(zen);
            sim.ApplyDamage(vespa, zen, 100f); // triggers 30s retaliationCooldown
            Assert.Greater(zd.ChargeCooldown.remaining, 28f);
            int zSword = zen.FindItemSlot(ItemId.ZelretchSword);
            float retBefore = zd.ChargeCooldown.remaining;
            Assert.IsTrue(sim.Apply(zen, Order.UseItem(zSword)));
            Assert.AreEqual(0f, zd.ChargeCooldown.remaining, 1e-4f);
            Assert.AreEqual(retBefore, zen.Inventory[zSword].CooldownRemaining, 0.25f,
                "Zelretch CD must include ZenitsuD retaliationCooldown reset");
        }

        [Test]
        public void InventoryStash_TransferAndSwapRequireBaseShop()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (ikki, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Kiritsugu, speed: 4000f);
            SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Rin);
            sim.StartMatch(s0, s1, Vector2.Zero);

            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.IkkiRelic, preferMain: true)); // slot 0
            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.GuardCharm, preferMain: false)); // stash slot 6
            Assert.AreEqual(ItemId.GuardCharm, ikki.Inventory[6].Id);

            // Outside base shop: main-to-main swap works, stash ops fail.
            Assert.IsFalse(sim.IsInBaseShop(ikki));
            Assert.IsTrue(sim.SwapItemSlots(ikki, 0, 1));
            Assert.AreEqual(ItemId.IkkiRelic, ikki.Inventory[1].Id);
            Assert.IsFalse(sim.TransferStashToInventory(ikki));
            Assert.IsFalse(sim.SwapItemSlots(ikki, 1, 6));

            // Inside base shop: transfer and stash swap work.
            WalkTo(ikki, s0);
            Assert.IsTrue(sim.IsInBaseShop(ikki));
            Assert.IsTrue(sim.TransferStashToInventory(ikki));
            Assert.AreEqual(ItemId.GuardCharm, ikki.Inventory[0].Id);
            Assert.IsTrue(ikki.Inventory[6].IsEmpty);
            Assert.IsTrue(sim.SwapItemSlots(ikki, 0, 6));
            Assert.AreEqual(ItemId.GuardCharm, ikki.Inventory[6].Id);
        }

        [Test]
        public void SnapshotAndInputPacket_RoundTripMatchEconomyAndUseItem()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (ikki, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Rin);
            var (zen, _) = SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Kiritsugu);
            sim.StartMatch(s0, s1, Vector2.Zero);

            sim.AddHolyGrailShards(ikki, 2);
            Assert.IsTrue(sim.SpendHolyGrailShard(ikki, RoundState.BoonEmpoweredSeals));
            Assert.IsTrue(sim.GiveHeroRelic(ikki));
            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.GuardCharm, preferMain: true));
            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.GuardCharm, preferMain: false));
            int guardSlot = ikki.FindItemSlot(ItemId.GuardCharm);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(guardSlot)));
            Run(1.0);
            sim.ApplyDamage(ikki, zen, 9999f);
            Run(1.0);

            var bytes = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));

            Assert.IsTrue(mirror.Rounds.Enabled);
            Assert.AreEqual(sim.Rounds.RoundNumber, mirror.Rounds.RoundNumber);
            Assert.AreEqual(sim.Rounds.ZoneProgress0, mirror.Rounds.ZoneProgress0, 0.001f);
            Assert.AreEqual(sim.Rounds.DefeatRemaining1, mirror.Rounds.DefeatRemaining1, 0.001f);
            var mIkki = mirror.GetUnit(ikki.Id);
            Assert.AreEqual(ikki.Gold, mIkki.Gold);
            Assert.AreEqual(ikki.GrailShards, mIkki.GrailShards);
            Assert.AreEqual(ikki.GrailBoonsMask, mIkki.GrailBoonsMask);
            Assert.IsTrue(mIkki.HasGrailBoon(RoundState.BoonEmpoweredSeals));
            Assert.IsTrue(mIkki.HasItem(ItemId.IkkiRelic));
            Assert.IsTrue(mIkki.HasItem(ItemId.ZelretchSword));
            Assert.AreEqual(ItemId.GuardCharm, mIkki.Inventory[6].Id);

            // InputPacket preserves OrderKind.UseItem.
            var frames = new List<InputFrame> { new InputFrame(7, Order.UseItem(3), 12.5) };
            var packet = InputPacket.Write(frames);
            var decoded = new List<InputFrame>();
            Assert.IsTrue(InputPacket.TryRead(packet, decoded));
            Assert.AreEqual(1, decoded.Count);
            Assert.AreEqual(OrderKind.UseItem, decoded[0].Order.Kind);
            Assert.AreEqual(3, decoded[0].Order.AbilityIndex);
        }

        [Test]
        public void RefresherVfx_LoadsAndStepsWithZeroUnsupportedClasses()
        {
            const string path = "particles/items2_fx/refresher.vpcf";
            VfxClosureAuditHelper.AssertClosureTexturesAndFields(path, System.Array.Empty<string>());
            var system = new Fbt.Vfx.ParticleSystem(VfxClosureAuditHelper.GetDefinition(path), 42);
            system.SetControlPoint(0, ControlPoint.At(new Vector3(0f, 0f, 100f)));
            int maxParticles = 0;
            for (int i = 0; i < 60; i++)
            {
                system.Step(Simulation.TickDt);
                maxParticles = System.Math.Max(maxParticles, CountFiniteParticles(system));
            }
            Assert.Greater(maxParticles, 0, "refresher.vpcf + C_INIT_CreateSpiralSphere must emit live finite particles");
        }

        [Test]
        public void RoundTransition_ClearsProjectilesDelayedSealsIkkiTAndTemporaryModifiers()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (ikki, rin) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Rin);
            var (zen, _) = SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Kiritsugu);
            sim.StartMatch(s0, s1, Vector2.Zero, buyTime: 5f);
            Run(5.2); // Leave Round 1 Buy-Time

            // Kill enemy hero, step near the end of the 7s defeat confirmation window, then launch active projectiles/stances/seals/buffs.
            sim.ApplyDamage(ikki, zen, 9999f);
            Run(6.5);
            Assert.IsFalse(sim.Rounds.PendingNextRound, "Still inside 7s defeat confirmation window");

            Assert.IsTrue(sim.Apply(ikki, Order.Cast(2, new Vector2(800f, 0f))));
            Run(0.1);
            Assert.Greater(sim.Projectiles.Count, 0);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(10, Vector2.Zero)));
            Run(0.1);
            Assert.AreNotEqual(HeavySlashStage.None, IkkiT.Of(ikki).Stage);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, s0).WithMaster()));
            Assert.Greater(SealDelayedTeleport.Of(rin).PendingRemaining, 0f);
            sim.ApplyModifier<CombatBoostModifier>(ikki, ikki, 10f);

            // Cross the 7s defeat confirmation threshold -> EndRound + StartRound(Round 2) fire and immediately clean up all transient combat state!
            Run(0.5);
            Assert.AreEqual(2, sim.Rounds.RoundNumber);
            Assert.IsTrue(sim.Rounds.InBuyPhase);
            Assert.AreEqual(0, sim.Projectiles.Count, "EndRound/StartRound must clear active projectiles");
            Assert.AreEqual(0f, SealDelayedTeleport.Of(rin).PendingRemaining, 1e-4f, "EndRound/StartRound must cancel delayed Seal Q teleport");
            Assert.AreEqual(HeavySlashStage.None, IkkiT.Of(ikki).Stage, "EndRound/StartRound must cancel persistent IkkiT stance");
            Assert.IsNull(CombatBoostModifier.Of(ikki), "EndRound/StartRound must strip temporary combat modifiers");
        }

        [Test]
        public void RestartRound_InRound1_SnapsLivingHeroesEndsCombosClearsModifiersAndHealsFull()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (zen, rin) = SpawnPair(0, s0, Loadouts.Zenitsu, Loadouts.Rin);
            var (ikki, _) = SpawnPair(1, s1, Loadouts.Ikki, Loadouts.Kiritsugu);
            sim.StartMatch(s0, s1, Vector2.Zero, buyTime: 0f);

            zen.Position = new Vector2(-200f, 300f);
            zen.Health = 700f;
            rin.MasterUpgraded = true;
            var rinField = RinBoundedField.Of(rin);
            Assert.IsTrue(sim.Apply(zen, Order.Cast(4, zen.Position + new Vector2(100f, 0f)).WithMaster()));
            Run(rinField.CastTime + 0.05);
            Assert.IsTrue(rinField.FieldActive);
            sim.ApplyModifier<StunModifier>(zen, ikki, 4f);

            sim.RestartRound();

            Assert.AreEqual(1, sim.Rounds.RoundNumber);
            Assert.AreEqual(zen.MaxHealth, zen.Health, 1e-3f);
            Assert.Less(Vector2.Distance(zen.Position, s0), 1f, "Living hero must snap back to team spawn on RestartRound");
            Assert.IsFalse(zen.IsStunned, "RestartRound in Round 1 must strip temporary stun/combat modifiers");
            Assert.AreEqual(MasterState.Parked, rin.MasterState);
            Assert.IsFalse(rinField.FieldActive, "RinBoundedField.OnRoundStarted/CancelActive must clear active field");
        }

        [Test]
        public void MatchStats_TrackAssistsZoneContestSnapshotAndRematchReset()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (ikki, _) = SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Kiritsugu, maxHp: 5000f);
            var (vespa, _) = SpawnPair(0, s0 + new Vector2(120f, 0f), Loadouts.Vespa, Loadouts.Rin, maxHp: 5000f);
            var (zen, _) = SpawnPair(1, Vector2.Zero, Loadouts.Zenitsu, Loadouts.Kiritsugu, maxHp: 2000f);
            var (li, _) = SpawnPair(1, s1, Loadouts.LiShuwen, Loadouts.Len, maxHp: 2000f);
            sim.StartMatch(s0, s1, Vector2.Zero, buyTime: 2f, zoneActivationDelay: 0f);

            // Buy phase does not accrue zone contest time even if placed at center.
            zen.Position = Vector2.Zero;
            Run(1.0);
            Assert.AreEqual(0f, zen.ZoneContestSeconds, 1e-4f, "Buy phase must not accrue zone contest time");

            // Exit buy phase; Zenitsu stands in capture zone for 3s alone, then Ikki contests with him for 2s.
            Run(1.2);
            zen.Position = Vector2.Zero;
            Run(3.0);
            Assert.AreEqual(3.0f, zen.ZoneContestSeconds, 0.25f);
            Assert.AreEqual(0f, ikki.ZoneContestSeconds, 1e-4f);

            ikki.Position = new Vector2(-100f, 0f);
            Run(2.0);
            Assert.IsTrue(sim.Rounds.ZoneContested);
            Assert.AreEqual(5.0f, zen.ZoneContestSeconds, 0.35f, "Contested zone time continues accruing for both heroes inside");
            Assert.AreEqual(2.0f, ikki.ZoneContestSeconds, 0.25f);

            // Assist inside window: Vespa damages Zenitsu, Ikki finishes him within 15s -> Ikki 1 kill, Vespa 1 assist.
            sim.ApplyDamage(vespa, zen, 600f);
            Run(1.0);
            sim.ApplyDamage(ikki, zen, 3000f);
            Assert.IsFalse(zen.IsAlive);
            Assert.AreEqual(1, ikki.Kills);
            Assert.AreEqual(1, vespa.Assists);
            Assert.AreEqual(1, zen.Deaths);

            // Stale damage outside AssistWindowSeconds does not grant an assist.
            sim.ApplyDamage(vespa, li, 200f);
            Run(Simulation.AssistWindowSeconds + 0.5f);
            sim.ApplyDamage(ikki, li, 3000f);
            Assert.AreEqual(2, ikki.Kills);
            Assert.AreEqual(1, vespa.Assists, "Damage older than AssistWindowSeconds must not grant an assist");

            // Snapshot round-trips Assists and ZoneContestSeconds bit-for-bit.
            var bytes = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            Assert.AreEqual(vespa.Assists, mirror.GetUnit(vespa.Id).Assists);
            Assert.AreEqual(zen.ZoneContestSeconds, mirror.GetUnit(zen.Id).ZoneContestSeconds, 1e-4f);

            // Rematch clears all accumulated match telemetry.
            sim.Rematch();
            Assert.AreEqual(0, ikki.Kills);
            Assert.AreEqual(0, vespa.Assists);
            Assert.AreEqual(0, zen.Deaths);
            Assert.AreEqual(0f, ikki.TotalDamageDealt, 1e-4f);
            Assert.AreEqual(0f, zen.ZoneContestSeconds, 1e-4f);
        }

        [Test]
        public void MatchAwards_PicksCockHandsAndAuraDiffWinnersWithTieBreakers()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (ikki, _) = SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Kiritsugu, maxHp: 5000f);
            var (vespa, _) = SpawnPair(0, s0 + new Vector2(100f, 0f), Loadouts.Vespa, Loadouts.Rin, maxHp: 5000f);
            var (zen, _) = SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Len, maxHp: 5000f);
            sim.StartMatch(s0, s1, Vector2.Zero, buyTime: 0f);

            // Ikki: 3/0/1 -> KDA = 4.0 (deathless); Vespa: 4/1/0 -> KDA = 4.0 (1 death) but highest damage;
            // Zenitsu: longest zone contest.
            ikki.Kills = 3; ikki.Deaths = 0; ikki.Assists = 1; ikki.TotalDamageDealt = 9000f; ikki.ZoneContestSeconds = 12f;
            vespa.Kills = 4; vespa.Deaths = 1; vespa.Assists = 0; vespa.TotalDamageDealt = 18500f; vespa.ZoneContestSeconds = 8f;
            zen.Kills = 1; zen.Deaths = 4; zen.Assists = 2; zen.TotalDamageDealt = 11200f; zen.ZoneContestSeconds = 41.5f;

            var summary = MatchAwards.Evaluate(sim);
            Assert.IsTrue(summary.HasAnyStats);
            Assert.IsTrue(summary.CockDiff.Valid);
            Assert.AreEqual(ikki.Id, summary.CockDiff.UnitId, "Deathless 3/0/1 (KDA 4.0) must beat 4/1/0 (KDA 4.0)");
            Assert.AreEqual(4f, summary.CockDiff.KdaRatio, 1e-4f);

            Assert.IsTrue(summary.HandsDiff.Valid);
            Assert.AreEqual(vespa.Id, summary.HandsDiff.UnitId, "Highest total damage wins Hands diff");
            Assert.AreEqual(18500f, summary.HandsDiff.TotalDamageDealt, 1e-3f);

            Assert.IsTrue(summary.AuraDiff.Valid);
            Assert.AreEqual(zen.Id, summary.AuraDiff.UnitId, "Longest zone contest wins aura diff");
            Assert.AreEqual(41.5f, summary.AuraDiff.ZoneContestSeconds, 1e-3f);
        }

        static int CountFiniteParticles(Fbt.Vfx.ParticleSystem sys)
        {
            var pos = sys.Particles.Vectors(Field.Position);
            int total = sys.Particles.Count;
            for (int i = 0; i < sys.Particles.Count; i++)
            {
                var p = pos[i];
                Assert.IsTrue(float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z));
            }
            for (int c = 0; c < sys.Children.Count; c++)
                total += CountFiniteParticles(sys.Children[c]);
            return total;
        }
    }
}
