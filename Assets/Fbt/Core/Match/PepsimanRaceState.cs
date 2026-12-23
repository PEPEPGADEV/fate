using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>Event cue subtypes carried inside <see cref="SimEventKind.PepsimanCue"/>.</summary>
    public enum PepsimanCueKind : short
    {
        None = 0,
        RaceStart = 1,
        VendingDispense = 2,
        CanPickup = 3,
        PepsiHit = 4,
        ColaHit = 5,
        RaceWin = 6,
        RaceDraw = 7,
        WipeFastForward = 8,
        BigCanMount = 9,
        BigCanRunOver = 10,
        BigCanExplode = 11,
        BigCanShrink = 12,
        BigCanGrow = 13,
        CanDrop = 14,
    }

    public struct PepsimanVendingSlot
    {
        public int UnitId;
        public Vector2 Position;
        public bool IsPepsi;
        public float CooldownRemaining;
    }

    public struct PepsimanGroundCan
    {
        public int Id;
        public ItemId ItemId;
        public Vector2 Position;
        public float Remaining;
        public int DropperUnitId;
        public float DropperLockoutRemaining;
    }

    public struct PepsimanThrowStat
    {
        public int UnitId;
        public ushort Count;
    }

    /// <summary>
    /// Authoritative Round 12 Pepsiman Race state serialized inside <see cref="RoundState"/>.
    /// Two invulnerable Pepsimen race from their team bases along equal-length routes across Fuyuki
    /// to target Pepsi vending machines on the opposing half while players farm 8 vending machines
    /// (4 Pepsi + 4 Cola) to speed up their own Pepsiman (+200) or slow the enemy's (-200).
    /// </summary>
    public sealed class PepsimanRaceState
    {
        public const int EventRound = 12;
        public const int MinPlayersPerTeam = 2;
        /// <summary>When false, Round 12 runs as a regular round (event stays launchable manually via F10 / tests).</summary>
        public const bool AutoTriggerEnabled = false;
        public const float StartDelay = 10f;
        public const float BaseRaceDuration = 90f;
        public const float CanonicalLength = 22500f;
        public const float BaseSpeed = CanonicalLength / BaseRaceDuration; // 250 canonical u/s (~90 s without cans)
        public const float CanSpeedDelta = 200f;
        public const float CanBuffDuration = 4f;
        public const float VendingCooldown = 15f;
        public const float WipeTriggerSeconds = 10f;
        public const float WipeSpeedMultiplier = 3f;
        public const float CanThrowRange = 500f;
        public const float CanThrowCooldown = 2f;
        public const float CanProjectileSpeed = 1350f;
        public const float VictoryDuration = 4.2f;
        public const float GroundCanPickupRadius = 140f;
        public const float GroundCanLifetime = 45f;
        public const float HeroMoveSpeedBonus = 200f;
        public const float HeroMoveSpeedCap = 1000f;
        public const float CanDropDamageThreshold = 200f;
        public const float CanDropDamageWindow = 3f;
        public const float DroppedCanOwnerPickupLockout = 1.5f;
        public const float DroppedCanScatterRadius = 190f;
        public const int VendingCount = 8;
        public const int MaxGroundCans = 32;
        public const int MaxThrowStats = 32;

        // Verified flat dry tree-free & prop-free open-space Fuyuki coordinates (walkable 5x5, dh <= 4 u, route diff 0.53%).
        public static readonly Vector2 DefaultTeam0Start = new Vector2(-5280f, 608f);
        public static readonly Vector2 DefaultTeam0Goal = new Vector2(6864f, -160f);
        public static readonly Vector2 DefaultTeam1Start = new Vector2(7264f, 4128f);
        public static readonly Vector2 DefaultTeam1Goal = new Vector2(-4816f, 4720f);

        public readonly struct VendingSpec
        {
            public readonly Vector2 Position;
            public readonly bool IsPepsi;
            public VendingSpec(float x, float y, bool isPepsi) { Position = new Vector2(x, y); IsPepsi = isPepsi; }
        }

        // 8 verified flat dry tree-free (>=444 u from trees) & prop-free (>=225 u) spots near both routes: 4 Pepsi + 4 Cola.
        public static readonly VendingSpec[] DefaultVendingSpecs =
        {
            // South corridor (near Team 0 route)
            new VendingSpec(-3072f, 1408f, isPepsi: true),
            new VendingSpec(-1134f, 216f, isPepsi: false),
            new VendingSpec(1924f, 2044f, isPepsi: true),
            new VendingSpec(4192f, -256f, isPepsi: false),
            // North corridor (near Team 1 route)
            new VendingSpec(4000f, 3600f, isPepsi: true),
            new VendingSpec(2964f, 5872f, isPepsi: false),
            new VendingSpec(-1332f, 4152f, isPepsi: true),
            new VendingSpec(-2440f, 4148f, isPepsi: false),
        };

        public bool IsActive { get; internal set; }
        public bool HasStartedRunning { get; internal set; }
        public float StartDelayRemaining { get; internal set; }
        public float ElapsedRaceSeconds { get; internal set; }

        public int Runner0Id { get; internal set; } = -1;
        public int Runner1Id { get; internal set; } = -1;
        public int TargetMachine0Id { get; internal set; } = -1;
        public int TargetMachine1Id { get; internal set; } = -1;

        public float Progress0 { get; internal set; }
        public float Progress1 { get; internal set; }
        public float PepsiRemaining0 { get; internal set; }
        public float ColaRemaining0 { get; internal set; }
        public float PepsiRemaining1 { get; internal set; }
        public float ColaRemaining1 { get; internal set; }

        public float Team0AllDeadSeconds { get; internal set; }
        public float Team1AllDeadSeconds { get; internal set; }
        public bool WipeFastForwardActive { get; internal set; }
        public sbyte VictoryTeam { get; internal set; } = -1;
        public float VictoryRemaining { get; internal set; }
        public bool IsVictoryCelebration => IsActive && (VictoryTeam == 0 || VictoryTeam == 1);

        public Vector2 Start0Pos { get; internal set; } = DefaultTeam0Start;
        public Vector2 Target0Pos { get; internal set; } = DefaultTeam0Goal;
        public Vector2 Start1Pos { get; internal set; } = DefaultTeam1Start;
        public Vector2 Target1Pos { get; internal set; } = DefaultTeam1Goal;

        public readonly PepsimanVendingSlot[] VendingMachines = new PepsimanVendingSlot[VendingCount];
        public readonly List<PepsimanGroundCan> GroundCans = new List<PepsimanGroundCan>(16);
        public readonly List<PepsimanThrowStat> ThrowStats = new List<PepsimanThrowStat>(12);

        public sbyte LastWinnerTeam { get; internal set; } = -1;
        public int LastMvpUnitId { get; internal set; } = -1;

        internal bool SavedHasCaptureZone;
        internal bool SavedNoTimeLimit;
        internal float SavedZoneActivationDuration;
        internal Vector2 SavedZoneCenter;

        internal int NextGroundCanId = 1;
        internal uint RngState = 0x5E951CA1u;

        internal uint NextRng()
        {
            uint x = RngState == 0u ? 0x5E951CA1u : RngState;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            RngState = x != 0u ? x : 0x5E951CA1u;
            return RngState;
        }

        internal float NextRngFloat() => (NextRng() & 0x00FFFFFFu) / 16777216f;

        // Runtime-cached nav polylines (deterministically rebuilt from Start/Target + MapNavGrid).
        internal readonly List<Vector2> Route0 = new List<Vector2>(64);
        internal readonly List<Vector2> Route1 = new List<Vector2>(64);
        internal float Route0Length;
        internal float Route1Length;
        internal bool RoutesBuilt;

        public IReadOnlyList<Vector2> GetRoute(int team) => team == 0 ? Route0 : Route1;
        public float ProgressRatio(int team) => Math.Clamp((team == 0 ? Progress0 : Progress1) / CanonicalLength, 0f, 1f);
        public int RunnerOf(int team) => team == 0 ? Runner0Id : team == 1 ? Runner1Id : -1;
        public int TargetMachineOf(int team) => team == 0 ? TargetMachine0Id : team == 1 ? TargetMachine1Id : -1;
        public float PepsiRemainingOf(int team) => team == 0 ? PepsiRemaining0 : PepsiRemaining1;
        public float ColaRemainingOf(int team) => team == 0 ? ColaRemaining0 : ColaRemaining1;

        public float EffectiveSpeedOf(int team)
        {
            if (!IsActive || !HasStartedRunning || IsVictoryCelebration) return 0f;
            float p = team == 0 ? PepsiRemaining0 : PepsiRemaining1;
            float c = team == 0 ? ColaRemaining0 : ColaRemaining1;
            float speed = BaseSpeed + (p > 0f ? CanSpeedDelta : 0f) - (c > 0f ? CanSpeedDelta : 0f);
            if (WipeFastForwardActive) speed *= WipeSpeedMultiplier;
            return MathF.Max(1f, speed);
        }

        public ushort GetCansThrown(int heroUnitId)
        {
            for (int i = 0; i < ThrowStats.Count; i++)
                if (ThrowStats[i].UnitId == heroUnitId) return ThrowStats[i].Count;
            return 0;
        }

        internal void RecordCanThrown(int heroUnitId)
        {
            if (heroUnitId < 0) return;
            for (int i = 0; i < ThrowStats.Count; i++)
            {
                if (ThrowStats[i].UnitId == heroUnitId)
                {
                    var s = ThrowStats[i];
                    if (s.Count < ushort.MaxValue) s.Count++;
                    ThrowStats[i] = s;
                    return;
                }
            }
            if (ThrowStats.Count < MaxThrowStats)
                ThrowStats.Add(new PepsimanThrowStat { UnitId = heroUnitId, Count = 1 });
        }

        internal void ClearActive(bool keepLastResult)
        {
            IsActive = false;
            HasStartedRunning = false;
            StartDelayRemaining = 0f;
            ElapsedRaceSeconds = 0f;
            Runner0Id = Runner1Id = -1;
            TargetMachine0Id = TargetMachine1Id = -1;
            Progress0 = Progress1 = 0f;
            PepsiRemaining0 = ColaRemaining0 = 0f;
            PepsiRemaining1 = ColaRemaining1 = 0f;
            Team0AllDeadSeconds = Team1AllDeadSeconds = 0f;
            WipeFastForwardActive = false;
            VictoryTeam = -1;
            VictoryRemaining = 0f;
            for (int i = 0; i < VendingCount; i++)
                VendingMachines[i] = new PepsimanVendingSlot { UnitId = -1 };
            GroundCans.Clear();
            ThrowStats.Clear();
            Route0.Clear();
            Route1.Clear();
            Route0Length = Route1Length = 0f;
            RoutesBuilt = false;
            SavedHasCaptureZone = false;
            SavedNoTimeLimit = false;
            SavedZoneActivationDuration = 0f;
            SavedZoneCenter = default;
            if (!keepLastResult)
            {
                LastWinnerTeam = -1;
                LastMvpUnitId = -1;
            }
        }

        internal void Reset()
        {
            ClearActive(keepLastResult: false);
            Start0Pos = DefaultTeam0Start;
            Target0Pos = DefaultTeam0Goal;
            Start1Pos = DefaultTeam1Start;
            Target1Pos = DefaultTeam1Goal;
            NextGroundCanId = 1;
            RngState = 0x5E951CA1u;
        }

        internal bool HasSnapshotState => IsActive || LastWinnerTeam >= 0 || LastMvpUnitId >= 0;

        public void EnsureRoutes(MapNavGrid nav)
        {
            if (RoutesBuilt && Route0.Count >= 2 && Route1.Count >= 2) return;
            BuildRoute(nav, Start0Pos, Target0Pos, Route0, out Route0Length);
            BuildRoute(nav, Start1Pos, Target1Pos, Route1, out Route1Length);
            RoutesBuilt = true;
        }

        static void BuildRoute(MapNavGrid nav, Vector2 start, Vector2 goal, List<Vector2> output, out float totalLength)
        {
            output.Clear();
            output.Add(start);
            if (nav != null && nav.IsLoaded)
            {
                var path = new List<Vector2>(64);
                var pf = new NavPathfinder();
                if (pf.FindPath(nav, start, goal, path, out var first))
                {
                    if (Vector2.DistanceSquared(output[output.Count - 1], first) > 1f)
                        output.Add(first);
                    for (int i = 0; i < path.Count; i++)
                    {
                        if (Vector2.DistanceSquared(output[output.Count - 1], path[i]) > 1f)
                            output.Add(path[i]);
                    }
                }
            }
            if (Vector2.DistanceSquared(output[output.Count - 1], goal) > 1f)
                output.Add(goal);
            if (output.Count < 2)
                output.Add(goal);

            totalLength = 0f;
            for (int i = 1; i < output.Count; i++)
                totalLength += Vector2.Distance(output[i - 1], output[i]);
        }

        public Vector2 SampleRoutePosition(int team, out Vector2 facing)
        {
            var route = team == 0 ? Route0 : Route1;
            float totalLen = team == 0 ? Route0Length : Route1Length;
            float ratio = ProgressRatio(team);
            if (route.Count < 2 || totalLen <= 1e-3f)
            {
                Vector2 s = team == 0 ? Start0Pos : Start1Pos;
                Vector2 g = team == 0 ? Target0Pos : Target1Pos;
                Vector2 diff = g - s;
                facing = diff.LengthSquared() > 1e-4f ? Vector2.Normalize(diff) : Vector2.UnitX;
                return Vector2.Lerp(s, g, ratio);
            }

            float targetDist = ratio * totalLen;
            float acc = 0f;
            for (int i = 1; i < route.Count; i++)
            {
                Vector2 a = route[i - 1];
                Vector2 b = route[i];
                float seg = Vector2.Distance(a, b);
                if (seg <= 1e-4f) continue;
                if (acc + seg >= targetDist || i == route.Count - 1)
                {
                    float u = Math.Clamp((targetDist - acc) / seg, 0f, 1f);
                    facing = Vector2.Normalize(b - a);
                    return Vector2.Lerp(a, b, u);
                }
                acc += seg;
            }
            Vector2 last = route[route.Count - 1];
            Vector2 prev = route[route.Count - 2];
            facing = Vector2.DistanceSquared(last, prev) > 1e-4f ? Vector2.Normalize(last - prev) : Vector2.UnitX;
            return last;
        }

        internal void Write(BinaryWriter w)
        {
            byte flags = 0;
            if (IsActive) flags |= 1 << 0;
            if (HasStartedRunning) flags |= 1 << 1;
            if (WipeFastForwardActive) flags |= 1 << 2;
            if (IsActive && SavedHasCaptureZone) flags |= 1 << 3;
            if (IsActive && SavedNoTimeLimit) flags |= 1 << 4;
            w.Write(flags);
            w.Write(LastWinnerTeam);
            w.Write((short)LastMvpUnitId);
            if (!IsActive) return;

            if (SavedHasCaptureZone)
            {
                w.Write(SavedZoneActivationDuration);
                w.Write(SavedZoneCenter.X);
                w.Write(SavedZoneCenter.Y);
            }

            w.Write(StartDelayRemaining);
            w.Write(ElapsedRaceSeconds);
            w.Write(VictoryTeam);
            w.Write(VictoryRemaining);
            w.Write((short)Runner0Id);
            w.Write((short)Runner1Id);
            w.Write((short)TargetMachine0Id);
            w.Write((short)TargetMachine1Id);
            w.Write(Progress0);
            w.Write(Progress1);
            w.Write(PepsiRemaining0);
            w.Write(ColaRemaining0);
            w.Write(PepsiRemaining1);
            w.Write(ColaRemaining1);
            w.Write(Team0AllDeadSeconds);
            w.Write(Team1AllDeadSeconds);
            w.Write(Start0Pos.X); w.Write(Start0Pos.Y);
            w.Write(Target0Pos.X); w.Write(Target0Pos.Y);
            w.Write(Start1Pos.X); w.Write(Start1Pos.Y);
            w.Write(Target1Pos.X); w.Write(Target1Pos.Y);

            for (int i = 0; i < VendingCount; i++)
            {
                var vm = VendingMachines[i];
                w.Write((short)vm.UnitId);
                w.Write(vm.Position.X);
                w.Write(vm.Position.Y);
                w.Write(vm.IsPepsi);
                w.Write(vm.CooldownRemaining);
            }

            w.Write(NextGroundCanId);
            w.Write(RngState);
            byte gcCount = (byte)Math.Min(GroundCans.Count, MaxGroundCans);
            w.Write(gcCount);
            for (int i = 0; i < gcCount; i++)
            {
                var gc = GroundCans[i];
                w.Write(gc.Id);
                w.Write((byte)gc.ItemId);
                w.Write(gc.Position.X);
                w.Write(gc.Position.Y);
                w.Write(gc.Remaining);
                w.Write((short)gc.DropperUnitId);
                w.Write(gc.DropperLockoutRemaining);
            }

            byte tsCount = (byte)Math.Min(ThrowStats.Count, MaxThrowStats);
            w.Write(tsCount);
            for (int i = 0; i < tsCount; i++)
            {
                w.Write((short)ThrowStats[i].UnitId);
                w.Write(ThrowStats[i].Count);
            }
        }

        internal void Read(BinaryReader r)
        {
            byte flags = r.ReadByte();
            if ((flags & ~0x1F) != 0) throw new InvalidDataException("Bad pepsiman race flags.");
            bool active = (flags & (1 << 0)) != 0;
            bool running = (flags & (1 << 1)) != 0;
            bool ff = (flags & (1 << 2)) != 0;
            bool savedHasCap = (flags & (1 << 3)) != 0;
            bool savedNoLimit = (flags & (1 << 4)) != 0;
            sbyte lastWinner = r.ReadSByte();
            int lastMvp = r.ReadInt16();
            if (lastWinner < -1 || lastWinner > 1 || lastMvp < -1)
                throw new InvalidDataException("Bad pepsiman last result.");

            if (!active)
            {
                ClearActive(keepLastResult: false);
                LastWinnerTeam = lastWinner;
                LastMvpUnitId = lastMvp;
                return;
            }

            Vector2 prevS0 = Start0Pos, prevT0 = Target0Pos, prevS1 = Start1Pos, prevT1 = Target1Pos;
            IsActive = true;
            HasStartedRunning = running;
            WipeFastForwardActive = ff;
            SavedHasCaptureZone = savedHasCap;
            SavedNoTimeLimit = savedNoLimit;
            LastWinnerTeam = lastWinner;
            LastMvpUnitId = lastMvp;

            if (savedHasCap)
            {
                SavedZoneActivationDuration = r.ReadSingle();
                SavedZoneCenter = new Vector2(r.ReadSingle(), r.ReadSingle());
                if (!(SavedZoneActivationDuration >= 0f && SavedZoneActivationDuration <= RoundState.RoundDuration + 1f)
                    || float.IsNaN(SavedZoneActivationDuration) || !Simulation.IsFinite(SavedZoneCenter))
                    throw new InvalidDataException("Bad pepsiman saved capture zone state.");
            }
            else
            {
                SavedZoneActivationDuration = 0f;
                SavedZoneCenter = default;
            }

            StartDelayRemaining = r.ReadSingle();
            ElapsedRaceSeconds = r.ReadSingle();
            VictoryTeam = r.ReadSByte();
            VictoryRemaining = r.ReadSingle();
            if (VictoryTeam < -1 || VictoryTeam > 1 || !float.IsFinite(VictoryRemaining) || VictoryRemaining < 0f || VictoryRemaining > 30f)
                throw new InvalidDataException("Bad pepsiman victory state.");
            Runner0Id = r.ReadInt16();
            Runner1Id = r.ReadInt16();
            TargetMachine0Id = r.ReadInt16();
            TargetMachine1Id = r.ReadInt16();
            Progress0 = r.ReadSingle();
            Progress1 = r.ReadSingle();
            PepsiRemaining0 = r.ReadSingle();
            ColaRemaining0 = r.ReadSingle();
            PepsiRemaining1 = r.ReadSingle();
            ColaRemaining1 = r.ReadSingle();
            Team0AllDeadSeconds = r.ReadSingle();
            Team1AllDeadSeconds = r.ReadSingle();
            Start0Pos = new Vector2(r.ReadSingle(), r.ReadSingle());
            Target0Pos = new Vector2(r.ReadSingle(), r.ReadSingle());
            Start1Pos = new Vector2(r.ReadSingle(), r.ReadSingle());
            Target1Pos = new Vector2(r.ReadSingle(), r.ReadSingle());

            if (!(StartDelayRemaining >= 0f && StartDelayRemaining <= StartDelay + 1f) || float.IsNaN(StartDelayRemaining)
                || !(ElapsedRaceSeconds >= 0f && ElapsedRaceSeconds <= 3600f) || float.IsNaN(ElapsedRaceSeconds)
                || !(Progress0 >= 0f && Progress0 <= CanonicalLength + 100f) || float.IsNaN(Progress0)
                || !(Progress1 >= 0f && Progress1 <= CanonicalLength + 100f) || float.IsNaN(Progress1)
                || !(PepsiRemaining0 >= 0f && PepsiRemaining0 <= 600f) || float.IsNaN(PepsiRemaining0)
                || !(ColaRemaining0 >= 0f && ColaRemaining0 <= 600f) || float.IsNaN(ColaRemaining0)
                || !(PepsiRemaining1 >= 0f && PepsiRemaining1 <= 600f) || float.IsNaN(PepsiRemaining1)
                || !(ColaRemaining1 >= 0f && ColaRemaining1 <= 600f) || float.IsNaN(ColaRemaining1)
                || !(Team0AllDeadSeconds >= 0f && Team0AllDeadSeconds <= 3600f) || float.IsNaN(Team0AllDeadSeconds)
                || !(Team1AllDeadSeconds >= 0f && Team1AllDeadSeconds <= 3600f) || float.IsNaN(Team1AllDeadSeconds)
                || !Simulation.IsFinite(Start0Pos) || !Simulation.IsFinite(Target0Pos)
                || !Simulation.IsFinite(Start1Pos) || !Simulation.IsFinite(Target1Pos))
                throw new InvalidDataException("Bad pepsiman race state.");

            if (prevS0 != Start0Pos || prevT0 != Target0Pos || prevS1 != Start1Pos || prevT1 != Target1Pos)
                RoutesBuilt = false;

            for (int i = 0; i < VendingCount; i++)
            {
                int uid = r.ReadInt16();
                var pos = new Vector2(r.ReadSingle(), r.ReadSingle());
                bool isPepsi = r.ReadBoolean();
                float cd = r.ReadSingle();
                if (!Simulation.IsFinite(pos) || !(cd >= 0f && cd <= VendingCooldown + 1f) || float.IsNaN(cd))
                    throw new InvalidDataException("Bad pepsiman vending slot.");
                VendingMachines[i] = new PepsimanVendingSlot
                {
                    UnitId = uid,
                    Position = pos,
                    IsPepsi = isPepsi,
                    CooldownRemaining = cd,
                };
            }

            NextGroundCanId = r.ReadInt32();
            RngState = r.ReadUInt32();
            int gcCount = r.ReadByte();
            if (gcCount > MaxGroundCans) throw new InvalidDataException("Bad pepsiman ground can count.");
            GroundCans.Clear();
            for (int i = 0; i < gcCount; i++)
            {
                int id = r.ReadInt32();
                byte itemByte = r.ReadByte();
                var pos = new Vector2(r.ReadSingle(), r.ReadSingle());
                float rem = r.ReadSingle();
                int dropperId = r.ReadInt16();
                float lockout = r.ReadSingle();
                if (itemByte > (byte)ItemCatalog.MaxItemId || !Simulation.IsFinite(pos)
                    || !(rem >= 0f && rem <= GroundCanLifetime + 1f) || float.IsNaN(rem)
                    || dropperId < -1
                    || !(lockout >= 0f && lockout <= DroppedCanOwnerPickupLockout + 1f) || float.IsNaN(lockout))
                    throw new InvalidDataException("Bad pepsiman ground can.");
                GroundCans.Add(new PepsimanGroundCan
                {
                    Id = id,
                    ItemId = (ItemId)itemByte,
                    Position = pos,
                    Remaining = rem,
                    DropperUnitId = dropperId,
                    DropperLockoutRemaining = lockout,
                });
            }

            int tsCount = r.ReadByte();
            if (tsCount > MaxThrowStats) throw new InvalidDataException("Bad pepsiman throw stat count.");
            ThrowStats.Clear();
            for (int i = 0; i < tsCount; i++)
            {
                int uid = r.ReadInt16();
                ushort cnt = r.ReadUInt16();
                if (uid < 0) throw new InvalidDataException("Bad pepsiman throw stat unit.");
                ThrowStats.Add(new PepsimanThrowStat { UnitId = uid, Count = cnt });
            }
        }
    }
}
