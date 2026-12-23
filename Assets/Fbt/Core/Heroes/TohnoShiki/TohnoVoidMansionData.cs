using System;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Static architectural &amp; topological data for Tohno Shiki's Abandoned Void Mansion trial:
    /// room anchors, solitary phantom lanes, flush fake-door wall mounts, and the exact 17-room
    /// connectivity graph across all 24 <see cref="MapNavGrid.MansionDoors"/>, 5 staircases, and 2 foyer
    /// archways so random barricaded doorways and non-Euclidean warped door pairs are mathematically
    /// guaranteed to preserve full reachability (zero softlocks).
    /// </summary>
    internal static class TohnoVoidMansionData
    {
        public readonly struct FakeDoorSpot
        {
            public readonly float LocalX;
            public readonly float LocalY;
            public readonly float ElevationY;
            /// <summary>Unity Y rotation in degrees so local +Z points inward from the solid wall into the room.</summary>
            public readonly float FacingYawDeg;

            public FakeDoorSpot(float lx, float ly, float elevY, float yawDeg)
            {
                LocalX = lx;
                LocalY = ly;
                ElevationY = elevY;
                FacingYawDeg = yawDeg;
            }
        }

        public readonly struct RoomPointDef
        {
            public readonly float LocalX;
            public readonly float LocalY;
            public readonly float ElevationY;

            public RoomPointDef(float lx, float ly, float elevY)
            {
                LocalX = lx;
                LocalY = ly;
                ElevationY = elevY;
            }
        }

        // 11 strictly room-scoped solitary Nanaya patrol lanes (one per distinct wing/room/floor).
        public static readonly (Vector2 A, Vector2 B, float FloorY)[] SolitaryPhantomLanes =
        {
            (new Vector2(-880f, -1120f), new Vector2(880f, -1120f), MapNavGrid.MansionGroundHeight),
            (new Vector2(-2320f, -1240f), new Vector2(-2320f, 340f), MapNavGrid.MansionGroundHeight),
            (new Vector2(2260f, -1240f), new Vector2(2260f, 340f), MapNavGrid.MansionGroundHeight),
            (new Vector2(-4780f, -1120f), new Vector2(-4780f, 420f), MapNavGrid.MansionGroundHeight),
            (new Vector2(4680f, -1120f), new Vector2(4680f, 420f), MapNavGrid.MansionGroundHeight),
            (new Vector2(-4560f, -2560f), new Vector2(-2280f, -2560f), MapNavGrid.MansionGroundHeight),
            (new Vector2(2120f, -2740f), new Vector2(3360f, -2740f), MapNavGrid.MansionGroundHeight),
            (new Vector2(-1120f, 1280f), new Vector2(1120f, 1280f), MapNavGrid.MansionUpperHeight),
            (new Vector2(-3620f, 2120f), new Vector2(-2760f, 2120f), MapNavGrid.MansionUpperHeight),
            (new Vector2(4360f, 2240f), new Vector2(5260f, 2240f), MapNavGrid.MansionUpperHeight),
            (new Vector2(-1320f, 2860f), new Vector2(1320f, 2860f), MapNavGrid.MansionGroundHeight),
        };

        // 16 verified flush interior solid-wall spots for random illusion Fake Doors (0 overlap with real doors/windows/props).
        public static readonly FakeDoorSpot[] FakeDoorSpots =
        {
            new FakeDoorSpot(-680f, -2108f, MapNavGrid.MansionGroundHeight, 0f),
            new FakeDoorSpot(680f, -2108f, MapNavGrid.MansionGroundHeight, 0f),
            new FakeDoorSpot(-1212f, -1760f, MapNavGrid.MansionGroundHeight, 90f),
            new FakeDoorSpot(1212f, -1760f, MapNavGrid.MansionGroundHeight, -90f),
            new FakeDoorSpot(-2080f, -1596f, MapNavGrid.MansionGroundHeight, 0f),
            new FakeDoorSpot(2080f, -1596f, MapNavGrid.MansionGroundHeight, 0f),
            new FakeDoorSpot(-3760f, -1668f, MapNavGrid.MansionGroundHeight, 180f),
            new FakeDoorSpot(2240f, -1668f, MapNavGrid.MansionGroundHeight, 180f),
            new FakeDoorSpot(-3900f, -384f, MapNavGrid.MansionGroundHeight, 90f),
            new FakeDoorSpot(3900f, -384f, MapNavGrid.MansionGroundHeight, -90f),
            new FakeDoorSpot(-2320f, 828f, MapNavGrid.MansionGroundHeight, 180f),
            new FakeDoorSpot(2320f, 828f, MapNavGrid.MansionGroundHeight, 180f),
            new FakeDoorSpot(-1120f, 1596f, MapNavGrid.MansionUpperHeight, 180f),
            new FakeDoorSpot(1120f, 1596f, MapNavGrid.MansionUpperHeight, 180f),
            new FakeDoorSpot(2500f, 3260f, MapNavGrid.MansionUpperHeight, 90f),
            new FakeDoorSpot(4820f, 1732f, MapNavGrid.MansionUpperHeight, 0f),
        };

        // First 15 anchors are strictly interior rooms of the 2-story dark mansion (used for random Void spawn).
        // Anchors 15..16 are exterior mansion courtyards eligible for Exit or Memory Shards, never spawn.
        public const int InteriorRoomCount = 15;
        public static readonly RoomPointDef[] RoomAnchors =
        {
            new RoomPointDef(-760f, -680f, MapNavGrid.MansionGroundHeight),    // 0: Grand Foyer West
            new RoomPointDef(760f, -680f, MapNavGrid.MansionGroundHeight),     // 1: Grand Foyer East
            new RoomPointDef(-2560f, -540f, MapNavGrid.MansionGroundHeight),   // 2: West Parlor
            new RoomPointDef(2560f, -540f, MapNavGrid.MansionGroundHeight),    // 3: East Grand Dining Hall
            new RoomPointDef(-4780f, -360f, MapNavGrid.MansionGroundHeight),   // 4: West Sunroom Conservatory
            new RoomPointDef(4720f, -360f, MapNavGrid.MansionGroundHeight),    // 5: East Great Library
            new RoomPointDef(-3700f, -2820f, MapNavGrid.MansionGroundHeight),  // 6: SW Grand Ballroom
            new RoomPointDef(2580f, -2820f, MapNavGrid.MansionGroundHeight),   // 7: SE Servants' Hall
            new RoomPointDef(4480f, -2260f, MapNavGrid.MansionGroundHeight),   // 8: SE Kohaku's Tatami Pavilion
            new RoomPointDef(-4420f, 1280f, MapNavGrid.MansionGroundHeight),   // 9: NW Ground Hallway
            new RoomPointDef(4420f, 1280f, MapNavGrid.MansionGroundHeight),    // 10: NE Ground Hallway
            new RoomPointDef(-3160f, 2240f, MapNavGrid.MansionUpperHeight),    // 11: 2F NW Akiha's Salon
            new RoomPointDef(-4820f, 2820f, MapNavGrid.MansionUpperHeight),    // 12: 2F NW Akiha's Study
            new RoomPointDef(3180f, 2240f, MapNavGrid.MansionUpperHeight),     // 13: 2F NE Guest Suite
            new RoomPointDef(4760f, 2320f, MapNavGrid.MansionUpperHeight),     // 14: 2F NE Shiki's Bedroom
            new RoomPointDef(0f, -2980f, MapNavGrid.MansionGroundHeight),      // 15: South Forecourt
            new RoomPointDef(0f, 2240f, MapNavGrid.MansionGroundHeight),       // 16: North Rose Garden
        };

        // Preferred iconic rooms for Aoko's Spectacles Respite Sanctuary (Shiki's Bedroom, Akiha's Salon, Conservatory, Library, Tatami).
        public static readonly int[] SanctuaryRoomCandidates = { 14, 11, 4, 5, 8, 12, 13 };

        // Room connectivity graph nodes (19 logical zones matching MapNavGrid.MansionRoomNames 0..18):
        // 0=Foyer, 1=SouthForecourt, 2=SWBallroom, 3=SEServants, 4=SETatami,
        // 5=WestParlor, 6=WestConservatory, 7=EastDining, 8=EastLibrary,
        // 9=NW1FHall, 10=NE1FHall, 11=2FNorthLanding, 12=2FNWVestibule, 13=2FNEVestibule,
        // 14=2FAkihaSalon, 15=2FAkihaStudy, 16=2FGuestSuite, 17=2FShikiBedroom, 18=NorthRoseGarden
        const int GraphNodeCount = MapNavGrid.MansionRoomCount;

        public struct SequenceDoorRecord
        {
            public byte DoorIndex;
            public byte DestDoorIndex;
            public sbyte DestExitSign;
            public sbyte RequiredStep;
            public byte DestRoomId;
            public bool Traversed;
        }

        // Mapping from RoomAnchors[0..16] to logical graph node 0..18.
        static readonly byte[] RoomAnchorToGraphNode =
        {
            0,  // 0: Grand Foyer West
            0,  // 1: Grand Foyer East
            5,  // 2: West Parlor
            7,  // 3: East Grand Dining Hall
            6,  // 4: West Sunroom Conservatory
            8,  // 5: East Great Library
            2,  // 6: SW Grand Ballroom
            3,  // 7: SE Servants' Hall
            4,  // 8: SE Kohaku's Tatami Pavilion
            9,  // 9: NW Ground Hallway
            10, // 10: NE Ground Hallway
            14, // 11: 2F NW Akiha's Salon
            15, // 12: 2F NW Akiha's Study
            16, // 13: 2F NE Guest Suite
            17, // 14: 2F NE Shiki's Bedroom
            1,  // 15: South Forecourt
            18, // 16: North Rose Garden
        };

        // Truly doorless permanent open edges (2 Foyer archways + 3 interior staircases).
        static readonly (byte A, byte B)[] DoorlessPermanentEdges =
        {
            (0, 5),   // Foyer <-> West Parlor archway
            (0, 7),   // Foyer <-> East Dining archway
            (0, 11),  // Foyer <-> 2F North Landing (Grand Staircase)
            (9, 12),  // NW 1F Hall <-> 2F NW Vestibule (West Wing Stairs)
            (10, 13), // NE 1F Hall <-> 2F NE Vestibule (East Wing Stairs)
        };

        public static byte MapAnchorToGraphNode(int roomAnchorIndex) =>
            roomAnchorIndex >= 0 && roomAnchorIndex < RoomAnchorToGraphNode.Length
                ? RoomAnchorToGraphNode[roomAnchorIndex]
                : (byte)0;

        /// <summary>
        /// Returns the world-space position of <see cref="MapNavGrid.MansionDoors"/>[<paramref name="doorIndex"/>]
        /// plus its primary passage axis vector (unit length).
        /// </summary>
        public static Vector2 GetDoorWorldCenter(int doorIndex, out Vector2 axis, out float elevationY)
        {
            var d = MapNavGrid.MansionDoors[doorIndex];
            axis = d.AxisIsX ? Vector2.UnitX : Vector2.UnitY;
            elevationY = d.ElevationY;
            return MapNavGrid.MansionCenter + new Vector2(d.LocalX, d.LocalY);
        }

        public static bool IsDoorSideWalkable(MapNavGrid nav, int doorIndex, sbyte sign)
        {
            Vector2 center = GetDoorWorldCenter(doorIndex, out var axis, out float elevY);
            const float clearance = 195f;
            Vector2 cand = center + axis * ((sign >= 0 ? 1f : -1f) * clearance);
            if (nav == null || !nav.IsLoaded) return true;
            return nav.IsWalkablePoint(cand.X, cand.Y)
                && nav.ZoneId(cand.X, cand.Y) == MapNavGrid.ZoneMansion
                && MathF.Abs(nav.GroundHeight(cand.X, cand.Y) - elevY) <= 120f;
        }

        /// <summary>
        /// Resolves a clean exit point stepped <paramref name="clearance"/> units into the room beside
        /// destination door <paramref name="destDoorIndex"/> along deterministic <paramref name="preferredSign"/>,
        /// returning the resolved exit direction and actual side sign (<c>+1</c> or <c>-1</c>).
        /// </summary>
        public static Vector2 ResolveDoorWarpExit(MapNavGrid nav, int destDoorIndex, sbyte preferredSign, out Vector2 exitDir, out sbyte resolvedSign)
        {
            Vector2 center = GetDoorWorldCenter(destDoorIndex, out var axis, out float elevY);
            sbyte sign = preferredSign >= 0 ? (sbyte)1 : (sbyte)-1;
            const float clearance = 195f;

            Vector2 candA = center + axis * (sign * clearance);
            Vector2 candB = center - axis * (sign * clearance);
            if (nav != null && nav.IsLoaded)
            {
                bool aOk = nav.IsWalkablePoint(candA.X, candA.Y)
                    && nav.ZoneId(candA.X, candA.Y) == MapNavGrid.ZoneMansion
                    && MathF.Abs(nav.GroundHeight(candA.X, candA.Y) - elevY) <= 120f;
                if (aOk)
                {
                    exitDir = axis * sign;
                    resolvedSign = sign;
                    return candA;
                }
                bool bOk = nav.IsWalkablePoint(candB.X, candB.Y)
                    && nav.ZoneId(candB.X, candB.Y) == MapNavGrid.ZoneMansion
                    && MathF.Abs(nav.GroundHeight(candB.X, candB.Y) - elevY) <= 120f;
                if (bOk)
                {
                    sbyte neg = (sbyte)-sign;
                    exitDir = axis * neg;
                    resolvedSign = neg;
                    return candB;
                }
                exitDir = axis * sign;
                resolvedSign = sign;
                return nav.NearestFree(candA, MapNavGrid.ZoneMansion);
            }

            exitDir = axis * sign;
            resolvedSign = sign;
            return candA;
        }

        public static void ShuffleIndices(Simulation sim, Unit caster, Span<int> indices, int saltBase)
        {
            for (int i = indices.Length - 1; i > 0; i--)
            {
                int j = Math.Clamp((int)(sim.Roll(caster, saltBase + i) * (i + 1)), 0, i);
                (indices[i], indices[j]) = (indices[j], indices[i]);
            }
        }

        /// <summary>
        /// Generates a single unified random directed transition sequence across almost all
        /// mansion doors (<c>18..20</c> of the 24 doors, keeping 4 normal bypass doors), assigning
        /// deterministic destination exit sides and <c>5..6</c> prerequisite-barricaded doors
        /// (including multi-step unlock chains) while proving via stack-only directed BFS that:
        /// <list type="number">
        /// <item><paramref name="startNode"/> reaches both <paramref name="keyNode"/> and <paramref name="exitNode"/> even with all barricaded doors still closed (zero mandatory lock softlocks).</item>
        /// <item>Every reachable room at every unlock stage can still reach <paramref name="keyNode"/> and <paramref name="exitNode"/> (zero dead-end traps).</item>
        /// <item>Every single barricaded door is topologically unlockable from <paramref name="startNode"/>.</item>
        /// </list>
        /// </summary>
        public static int GenerateDoorSequence(
            Simulation sim,
            Unit caster,
            MapNavGrid nav,
            byte startNode,
            byte keyNode,
            byte exitNode,
            Span<SequenceDoorRecord> output)
        {
            int totalDoors = MapNavGrid.MansionDoors.Length;
            Span<int> passable = stackalloc int[totalDoors];
            int passableCount = totalDoors;
            for (int d = 0; d < totalDoors; d++) passable[d] = d;
            if (passableCount < 4 || output.Length < 4) return 0;

            int maxTargetSeq = Math.Min(output.Length, Math.Max(4, passableCount - 4)); // keep 4 normal doors -> ~20 sequence doors
            Span<SequenceDoorRecord> candidate = stackalloc SequenceDoorRecord[output.Length];
            Span<int> perm = stackalloc int[totalDoors];
            Span<byte> ordered = stackalloc byte[totalDoors];
            Span<byte> roomInDeg = stackalloc byte[GraphNodeCount];

            for (int attempt = 0; attempt < 16; attempt++)
            {
                int saltBase = 1060 + attempt * 97;
                int normalReserve = Math.Min(passableCount - 4, 4 + (attempt >= 10 ? attempt - 9 : 0));
                int seqCount = Math.Min(maxTargetSeq, passableCount - normalReserve);
                if (seqCount < 4) seqCount = Math.Min(output.Length, passableCount);

                for (int i = 0; i < passableCount; i++) perm[i] = passable[i];
                ShuffleIndices(sim, caster, perm.Slice(0, passableCount), saltBase);

                // Pick normal unwarped bypass doors (prefer non-dead-end doors so 2F suites can still participate in sequence).
                uint normalMask = 0u;
                int chosenNormal = 0;
                for (int pass = 0; pass < 2 && chosenNormal < normalReserve; pass++)
                {
                    for (int i = 0; i < passableCount && chosenNormal < normalReserve; i++)
                    {
                        int d = perm[i];
                        if ((normalMask & (1u << d)) != 0) continue;
                        if (pass == 0 && (d == 20 || d == 21)) continue;
                        normalMask |= 1u << d;
                        chosenNormal++;
                    }
                }

                // Collect remaining doors as sequence doors.
                int poolCount = 0;
                Span<byte> seqPool = stackalloc byte[totalDoors];
                for (int i = 0; i < passableCount && poolCount < seqCount; i++)
                {
                    int d = perm[i];
                    if ((normalMask & (1u << d)) != 0) continue;
                    seqPool[poolCount++] = (byte)d;
                }
                if (poolCount < 4) continue;

                // Choose Step #1 from doors reachable from startNode without warps (so the player can begin right away).
                uint startFreeReach = ComputeUndirectedReach(startNode, normalMask);
                int firstIdx = 0;
                for (int i = 0; i < poolCount; i++)
                {
                    var sides = MapNavGrid.MansionDoorSideRooms[seqPool[i]];
                    if ((startFreeReach & (1u << sides.NegRoom)) != 0 || (startFreeReach & (1u << sides.PosRoom)) != 0)
                    {
                        firstIdx = i;
                        break;
                    }
                }

                uint usedPool = 1u << firstIdx;
                ordered[0] = seqPool[firstIdx];
                for (int k = 1; k < poolCount; k++)
                {
                    byte prevDoor = ordered[k - 1];
                    Vector2 prevPos = GetDoorWorldCenter(prevDoor, out _, out _);
                    var prevSides = MapNavGrid.MansionDoorSideRooms[prevDoor];

                    int bestPick = -1;
                    float bestScore = -1e9f;
                    for (int i = 0; i < poolCount; i++)
                    {
                        if ((usedPool & (1u << i)) != 0) continue;
                        byte d = seqPool[i];
                        Vector2 dPos = GetDoorWorldCenter(d, out _, out _);
                        float dist = Vector2.Distance(prevPos, dPos);
                        var dSides = MapNavGrid.MansionDoorSideRooms[d];
                        bool sharesRoom = dSides.NegRoom == prevSides.NegRoom || dSides.NegRoom == prevSides.PosRoom
                            || dSides.PosRoom == prevSides.NegRoom || dSides.PosRoom == prevSides.PosRoom;

                        float score = (dist >= 1500f ? 200f : (dist >= 900f ? 80f : 0f))
                            - (sharesRoom ? 120f : 0f)
                            + MathF.Min(dist, 4200f) * 0.02f
                            + sim.Roll(caster, saltBase + 30 + k * 5 + i) * 65f;
                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestPick = i;
                        }
                    }
                    if (bestPick < 0) break;
                    usedPool |= 1u << bestPick;
                    ordered[k] = seqPool[bestPick];
                }

                // Link ordered[k] -> ordered[(k+1) % poolCount] with deterministic exit sign & destination room.
                roomInDeg.Clear();
                uint importantMask = (1u << startNode) | (1u << keyNode) | (1u << exitNode);
                for (int k = 0; k < poolCount; k++)
                {
                    byte srcDoor = ordered[k];
                    byte dstDoor = ordered[(k + 1) % poolCount];
                    bool posOk = IsDoorSideWalkable(nav, dstDoor, +1);
                    bool negOk = IsDoorSideWalkable(nav, dstDoor, -1);

                    sbyte chosenSign;
                    if (posOk && !negOk) chosenSign = +1;
                    else if (negOk && !posOk) chosenSign = -1;
                    else if (dstDoor == 20) chosenSign = -1; // enter dead-end 2F Akiha Study (15)
                    else if (dstDoor == 21) chosenSign = +1; // enter dead-end 2F Shiki Bedroom (17)
                    else
                    {
                        byte rPos = MapNavGrid.GetMansionDoorSideRoom(dstDoor, +1);
                        byte rNeg = MapNavGrid.GetMansionDoorSideRoom(dstDoor, -1);
                        int scorePos = (roomInDeg[rPos] == 0 ? 12 : 0) + ((importantMask & (1u << rPos)) != 0 && roomInDeg[rPos] == 0 ? 20 : 0) - roomInDeg[rPos] * 3;
                        int scoreNeg = (roomInDeg[rNeg] == 0 ? 12 : 0) + ((importantMask & (1u << rNeg)) != 0 && roomInDeg[rNeg] == 0 ? 20 : 0) - roomInDeg[rNeg] * 3;
                        if (scorePos > scoreNeg) chosenSign = +1;
                        else if (scoreNeg > scorePos) chosenSign = -1;
                        else chosenSign = sim.Roll(caster, saltBase + 220 + k) >= 0.5f ? (sbyte)1 : (sbyte)-1;
                    }

                    ResolveDoorWarpExit(nav, dstDoor, chosenSign, out _, out sbyte actualSign);
                    byte destRoom = MapNavGrid.GetMansionDoorSideRoom(dstDoor, actualSign);
                    roomInDeg[destRoom]++;

                    candidate[k] = new SequenceDoorRecord
                    {
                        DoorIndex = srcDoor,
                        DestDoorIndex = dstDoor,
                        DestExitSign = actualSign,
                        RequiredStep = -1,
                        DestRoomId = destRoom,
                        Traversed = false,
                    };
                }

                // Verify unlocked base graph reaches start -> key -> exit without traps.
                if (!VerifySequenceGraph(startNode, keyNode, exitNode, normalMask, candidate.Slice(0, poolCount)))
                    continue;

                // Assign 4..6 prerequisite-locked doors (strictly acyclic DAG with RequiredStep < stepIdx, including 1-2 multi-step chains).
                int targetLocks = Math.Min(poolCount / 3, 5 + (int)(sim.Roll(caster, saltBase + 280) * 2f)); // 5..6 locked doors
                if (targetLocks < 4 && poolCount >= 8) targetLocks = 4;

                Span<int> lockCands = stackalloc int[poolCount];
                int lockCandCount = 0;
                for (int s = 2; s < poolCount; s++) lockCands[lockCandCount++] = s;
                ShuffleIndices(sim, caster, lockCands.Slice(0, lockCandCount), saltBase + 290);

                Span<int> lockedSteps = stackalloc int[targetLocks];
                int lockedCount = 0;
                Span<byte> reqUsage = stackalloc byte[poolCount];

                for (int c = 0; c < lockCandCount && lockedCount < targetLocks; c++)
                {
                    int stepIdx = lockCands[c];
                    // Prefer building a cascading chain on every 2nd lock when an earlier locked step exists.
                    int reqStep = -1;
                    bool wantChain = lockedCount == 1 || lockedCount == 3;
                    if (wantChain)
                    {
                        for (int l = 0; l < lockedCount; l++)
                        {
                            if (lockedSteps[l] < stepIdx)
                            {
                                reqStep = lockedSteps[l];
                                break;
                            }
                        }
                    }
                    if (reqStep < 0)
                    {
                        // Pick an earlier step (< stepIdx) with lowest prerequisite fanout so unlocks spread cleanly across the route.
                        int bestReq = 0;
                        float bestReqScore = -1e9f;
                        for (int r = 0; r < stepIdx; r++)
                        {
                            float sScore = -reqUsage[r] * 40f + sim.Roll(caster, saltBase + 340 + c * 7 + r) * 25f;
                            if (r == stepIdx - 1) sScore -= 12f; // slightly prefer non-adjacent unlocks so doors feel connected across wings
                            if (sScore > bestReqScore)
                            {
                                bestReqScore = sScore;
                                bestReq = r;
                            }
                        }
                        reqStep = bestReq;
                    }

                    candidate[stepIdx].RequiredStep = (sbyte)reqStep;
                    if (VerifySequenceGraph(startNode, keyNode, exitNode, normalMask, candidate.Slice(0, poolCount)))
                    {
                        lockedSteps[lockedCount++] = stepIdx;
                        reqUsage[reqStep]++;
                    }
                    else
                    {
                        candidate[stepIdx].RequiredStep = -1;
                    }
                }

                // Require at least 3 locked doors on early attempts; accept any valid >= 1 on late fallback attempts.
                if (lockedCount < 3 && attempt < 12) continue;

                for (int k = 0; k < poolCount; k++) output[k] = candidate[k];
                return poolCount;
            }

            return 0;
        }

        static uint ComputeUndirectedReach(byte fromNode, uint normalDoorMask)
        {
            uint visited = 1u << fromNode;
            Span<byte> queue = stackalloc byte[GraphNodeCount];
            int head = 0, tail = 0;
            queue[tail++] = fromNode;
            var doorEdges = MapNavGrid.MansionDoorSideRooms;
            while (head < tail)
            {
                byte cur = queue[head++];
                for (int i = 0; i < DoorlessPermanentEdges.Length; i++)
                {
                    var e = DoorlessPermanentEdges[i];
                    byte next = e.A == cur ? e.B : (e.B == cur ? e.A : (byte)255);
                    if (next < GraphNodeCount && (visited & (1u << next)) == 0)
                    {
                        visited |= 1u << next;
                        queue[tail++] = next;
                    }
                }
                for (int d = 0; d < doorEdges.Length; d++)
                {
                    if ((normalDoorMask & (1u << d)) == 0) continue;
                    var e = doorEdges[d];
                    byte next = e.NegRoom == cur ? e.PosRoom : (e.PosRoom == cur ? e.NegRoom : (byte)255);
                    if (next < GraphNodeCount && (visited & (1u << next)) == 0)
                    {
                        visited |= 1u << next;
                        queue[tail++] = next;
                    }
                }
            }
            return visited;
        }

        static uint ComputeDirectedReach(
            byte fromNode,
            uint normalDoorMask,
            ReadOnlySpan<SequenceDoorRecord> seq,
            uint unlockedSeqMask)
        {
            uint visited = 1u << fromNode;
            Span<byte> queue = stackalloc byte[GraphNodeCount];
            int head = 0, tail = 0;
            queue[tail++] = fromNode;
            var doorEdges = MapNavGrid.MansionDoorSideRooms;

            while (head < tail)
            {
                byte cur = queue[head++];
                for (int i = 0; i < DoorlessPermanentEdges.Length; i++)
                {
                    var e = DoorlessPermanentEdges[i];
                    byte next = e.A == cur ? e.B : (e.B == cur ? e.A : (byte)255);
                    if (next < GraphNodeCount && (visited & (1u << next)) == 0)
                    {
                        visited |= 1u << next;
                        queue[tail++] = next;
                    }
                }
                for (int d = 0; d < doorEdges.Length; d++)
                {
                    if ((normalDoorMask & (1u << d)) == 0) continue;
                    var e = doorEdges[d];
                    byte next = e.NegRoom == cur ? e.PosRoom : (e.PosRoom == cur ? e.NegRoom : (byte)255);
                    if (next < GraphNodeCount && (visited & (1u << next)) == 0)
                    {
                        visited |= 1u << next;
                        queue[tail++] = next;
                    }
                }
                for (int s = 0; s < seq.Length; s++)
                {
                    if ((unlockedSeqMask & (1u << s)) == 0) continue;
                    ref readonly var rec = ref seq[s];
                    var sides = doorEdges[rec.DoorIndex];
                    if (sides.NegRoom != cur && sides.PosRoom != cur) continue;
                    byte dest = rec.DestRoomId;
                    if (dest < GraphNodeCount && (visited & (1u << dest)) == 0)
                    {
                        visited |= 1u << dest;
                        queue[tail++] = dest;
                    }
                }
            }

            return visited;
        }

        /// <summary>
        /// Publicly testable verifier proving zero softlocks, A2 initial Key/Exit bypass reachability,
        /// zero dead-end room traps at every unlock stage, and full topological unlockability of every locked door.
        /// </summary>
        public static bool VerifySequenceGraph(
            byte startNode,
            byte keyNode,
            byte exitNode,
            uint normalDoorMask,
            ReadOnlySpan<SequenceDoorRecord> seq)
        {
            int n = seq.Length;
            if (n <= 0 || n > 24) return false;
            var doorEdges = MapNavGrid.MansionDoorSideRooms;

            // Validate acyclicity and indices first.
            for (int i = 0; i < n; i++)
            {
                if (seq[i].RequiredStep >= i || seq[i].RequiredStep < -1) return false;
            }

            uint goalMask = (1u << keyNode) | (1u << exitNode);
            uint traversedMask = 0u;
            uint allSeqMask = (1u << n) - 1u;

            for (int iter = 0; iter <= n; iter++)
            {
                uint unlockedMask = 0u;
                for (int i = 0; i < n; i++)
                {
                    sbyte req = seq[i].RequiredStep;
                    if (req < 0 || (traversedMask & (1u << req)) != 0)
                        unlockedMask |= 1u << i;
                }

                uint reachable = ComputeDirectedReach(startNode, normalDoorMask, seq, unlockedMask);
                if ((reachable & goalMask) != goalMask) return false;

                // Every reachable node at this unlock stage must still be able to reach both Key and Exit (zero traps!).
                for (byte u = 0; u < GraphNodeCount; u++)
                {
                    if ((reachable & (1u << u)) == 0) continue;
                    uint fromU = ComputeDirectedReach(u, normalDoorMask, seq, unlockedMask);
                    if ((fromU & goalMask) != goalMask) return false;
                }

                uint nextTraversed = traversedMask;
                for (int i = 0; i < n; i++)
                {
                    if ((unlockedMask & (1u << i)) == 0) continue;
                    var sides = doorEdges[seq[i].DoorIndex];
                    if ((reachable & (1u << sides.NegRoom)) != 0 || (reachable & (1u << sides.PosRoom)) != 0)
                        nextTraversed |= 1u << i;
                }

                if (nextTraversed == traversedMask) break;
                traversedMask = nextTraversed;
            }

            return (traversedMask & allSeqMask) == allSeqMask;
        }

        public static float PointToSegmentDistanceSquared(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.LengthSquared();
            if (lenSq < 1e-6f) return Vector2.DistanceSquared(p, a);
            float t = Math.Clamp(Vector2.Dot(p - a, ab) / lenSq, 0f, 1f);
            Vector2 proj = a + ab * t;
            return Vector2.DistanceSquared(p, proj);
        }

        public static float SegmentDistanceSquared(Vector2 a1, Vector2 b1, Vector2 a2, Vector2 b2)
        {
            if (SegmentsIntersect(a1, b1, a2, b2)) return 0f;
            float d1 = PointToSegmentDistanceSquared(a1, a2, b2);
            float d2 = PointToSegmentDistanceSquared(b1, a2, b2);
            float d3 = PointToSegmentDistanceSquared(a2, a1, b1);
            float d4 = PointToSegmentDistanceSquared(b2, a1, b1);
            return MathF.Min(MathF.Min(d1, d2), MathF.Min(d3, d4));
        }

        static bool SegmentsIntersect(Vector2 a1, Vector2 b1, Vector2 a2, Vector2 b2)
        {
            static float Cross(Vector2 u, Vector2 v) => u.X * v.Y - u.Y * v.X;
            Vector2 r = b1 - a1;
            Vector2 s = b2 - a2;
            float denom = Cross(r, s);
            if (MathF.Abs(denom) < 1e-6f) return false;
            Vector2 diff = a2 - a1;
            float t = Cross(diff, s) / denom;
            float u = Cross(diff, r) / denom;
            return t >= 0f && t <= 1f && u >= 0f && u <= 1f;
        }

        public static Vector2 ClampInsideCircle(Vector2 pt, Vector2 center, float maxRadius)
        {
            var d = pt - center;
            float lenSq = d.LengthSquared();
            if (lenSq <= maxRadius * maxRadius) return pt;
            return center + Vector2.Normalize(d) * maxRadius;
        }
    }
}
