using System;

namespace Fbt.Core
{
    public enum MatchAwardKind : byte
    {
        CockDiff = 0,
        HandsDiff = 1,
        AuraDiff = 2,
    }

    public readonly struct MatchAwardWinner
    {
        public readonly MatchAwardKind Kind;
        public readonly int UnitId;
        public readonly int Team;
        public readonly string HeroLoadout;
        public readonly ushort Kills;
        public readonly ushort Deaths;
        public readonly ushort Assists;
        public readonly float KdaRatio;
        public readonly float TotalDamageDealt;
        public readonly float ZoneContestSeconds;
        public readonly bool Valid;

        public MatchAwardWinner(
            MatchAwardKind kind,
            int unitId,
            int team,
            string heroLoadout,
            ushort kills,
            ushort deaths,
            ushort assists,
            float totalDamageDealt,
            float zoneContestSeconds,
            bool valid = true)
        {
            Kind = kind;
            UnitId = unitId;
            Team = team;
            HeroLoadout = heroLoadout ?? "";
            Kills = kills;
            Deaths = deaths;
            Assists = assists;
            KdaRatio = MatchAwards.ComputeKda(kills, deaths, assists);
            TotalDamageDealt = totalDamageDealt;
            ZoneContestSeconds = zoneContestSeconds;
            Valid = valid;
        }
    }

    public readonly struct MatchAwardSummary
    {
        public readonly MatchAwardWinner CockDiff;
        public readonly MatchAwardWinner HandsDiff;
        public readonly MatchAwardWinner AuraDiff;
        public readonly bool HasAnyStats;

        public MatchAwardSummary(
            MatchAwardWinner cockDiff,
            MatchAwardWinner handsDiff,
            MatchAwardWinner auraDiff,
            bool hasAnyStats)
        {
            CockDiff = cockDiff;
            HandsDiff = handsDiff;
            AuraDiff = auraDiff;
            HasAnyStats = hasAnyStats;
        }
    }

    /// <summary>
    /// Deterministic end-of-match podium award resolver across all round heroes:
    /// Cock diff (best KDA), Hands diff (highest total damage dealt), and aura diff (longest capture-zone presence).
    /// </summary>
    public static class MatchAwards
    {
        const float TieEpsilon = 1e-4f;

        public static float ComputeKda(ushort kills, ushort deaths, ushort assists) =>
            (kills + assists) / (float)Math.Max(1, (int)deaths);

        public static MatchAwardSummary Evaluate(Simulation sim)
        {
            if (sim == null) return default;

            int winnerTeam = sim.Rounds.Enabled ? sim.Rounds.MatchWinner : -1;
            Unit bestCock = null;
            Unit bestHands = null;
            Unit bestAura = null;
            bool hasAnyStats = false;

            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!Simulation.IsRoundHero(u)) continue;

                if (u.Kills > 0 || u.Deaths > 0 || u.Assists > 0
                    || u.TotalDamageDealt > 0f || u.ZoneContestSeconds > 0f)
                    hasAnyStats = true;

                if (bestCock == null || IsBetterCockDiff(u, bestCock, winnerTeam))
                    bestCock = u;
                if (bestHands == null || IsBetterHandsDiff(u, bestHands, winnerTeam))
                    bestHands = u;
                if (bestAura == null || IsBetterAuraDiff(u, bestAura, winnerTeam))
                    bestAura = u;
            }

            return new MatchAwardSummary(
                MakeWinner(MatchAwardKind.CockDiff, bestCock),
                MakeWinner(MatchAwardKind.HandsDiff, bestHands),
                MakeWinner(MatchAwardKind.AuraDiff, bestAura),
                hasAnyStats);
        }

        static MatchAwardWinner MakeWinner(MatchAwardKind kind, Unit u) =>
            u == null
                ? default
                : new MatchAwardWinner(
                    kind,
                    u.Id,
                    u.Team,
                    u.Loadout,
                    u.Kills,
                    u.Deaths,
                    u.Assists,
                    u.TotalDamageDealt,
                    u.ZoneContestSeconds);

        static bool IsBetterCockDiff(Unit a, Unit b, int winnerTeam)
        {
            float ka = ComputeKda(a.Kills, a.Deaths, a.Assists);
            float kb = ComputeKda(b.Kills, b.Deaths, b.Assists);
            if (MathF.Abs(ka - kb) > TieEpsilon) return ka > kb;
            if (a.Deaths != b.Deaths) return a.Deaths < b.Deaths;
            if (a.Kills != b.Kills) return a.Kills > b.Kills;
            if (a.Assists != b.Assists) return a.Assists > b.Assists;
            if (MathF.Abs(a.TotalDamageDealt - b.TotalDamageDealt) > TieEpsilon)
                return a.TotalDamageDealt > b.TotalDamageDealt;
            return PreferByTeamThenId(a, b, winnerTeam);
        }

        static bool IsBetterHandsDiff(Unit a, Unit b, int winnerTeam)
        {
            if (MathF.Abs(a.TotalDamageDealt - b.TotalDamageDealt) > TieEpsilon)
                return a.TotalDamageDealt > b.TotalDamageDealt;
            if (a.Kills != b.Kills) return a.Kills > b.Kills;
            if (a.Deaths != b.Deaths) return a.Deaths < b.Deaths;
            return PreferByTeamThenId(a, b, winnerTeam);
        }

        static bool IsBetterAuraDiff(Unit a, Unit b, int winnerTeam)
        {
            if (MathF.Abs(a.ZoneContestSeconds - b.ZoneContestSeconds) > TieEpsilon)
                return a.ZoneContestSeconds > b.ZoneContestSeconds;
            if (MathF.Abs(a.TotalDamageDealt - b.TotalDamageDealt) > TieEpsilon)
                return a.TotalDamageDealt > b.TotalDamageDealt;
            if (a.Deaths != b.Deaths) return a.Deaths < b.Deaths;
            return PreferByTeamThenId(a, b, winnerTeam);
        }

        static bool PreferByTeamThenId(Unit a, Unit b, int winnerTeam)
        {
            if (winnerTeam >= 0 && a.Team != b.Team)
                return a.Team == winnerTeam;
            return a.Id < b.Id;
        }
    }
}
