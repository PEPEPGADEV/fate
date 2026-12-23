using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Relentless Void Mansion Squash Stalker (Кабачок / Big Bob horror analogue) for <see cref="TohnoVoidTrial"/>:
    /// awakens once Tohno has at least <see cref="MinNanayaStacks"/> (60) Nanaya stacks, spawns in a random distant
    /// mansion room, and stalks along A* corridors, doorways, and stairs with deliberate heavy hops.
    /// Closing into strike range triggers the iconic PvZ/Big Bob <see cref="VoidSquashStage.Looking"/> ("Hmm?!")
    /// head-cock lock-on, followed by <see cref="VoidSquashStage.PreLaunch"/> coil and a dodgeable high-arc
    /// <see cref="VoidSquashStage.Slamming"/> crush leap (pancaking into <see cref="VoidSquashStage.Slammed"/>
    /// floorboards on a miss, or shattering Shiki's Mystic Eyes + adding +3 Nanaya stacks on a direct crush).
    /// </summary>
    internal sealed class TohnoVoidSquashStalker
    {
        public const int MinNanayaStacks = 60;
        public const float SpawnMinDistance = 1750f;
        public const float HopDuration = 0.46f;
        public const float PauseDurationNormal = 0.86f;
        public const float PauseDurationCrouch = 1.18f;
        public const float HopDistanceNormal = 265f;
        public const float HopDistanceCrouch = 185f;
        public const float StrikeTriggerRadius = 430f;
        public const float BlindStrikeRadius = 240f;
        public const float LookingDuration = 0.62f;
        public const float LookingTrackWindow = 0.26f;
        public const float PreLaunchDuration = 0.34f;
        public const float SlammingDuration = 0.52f;
        public const float SlammedDuration = 0.95f;
        public const float CrushHitRadius = 145f;
        public const int CrushNanayaPenalty = 3;
        public const float PostHitRespawnDelay = 8.0f;
        public const float HmmInterval = 7.8f;
        public const float HmmMaxDistance = 1850f;
        public const float RepathInterval = 0.45f;
        public const float FarRelocateDistance = 3900f;
        public const float FarRelocateSeconds = 6.5f;

        readonly List<Vector2> pathScratch = new List<Vector2>(32);

        bool hopping;
        float phaseTimer;
        float phaseDuration;
        Vector2 hopStart;
        Vector2 hopEnd;
        float hopStartElevY;
        float hopEndElevY;
        float respawnCooldown;
        float hmmCooldown;
        float repathCooldown;
        float farTimer;
        ushort spawnSeq;
        Vector2 cachedNextWaypoint;
        bool hasCachedWaypoint;

        public bool Active { get; internal set; }
        public VoidSquashStage Stage { get; internal set; }
        public bool IsStriking => Active && (Stage == VoidSquashStage.Looking || Stage == VoidSquashStage.PreLaunch || Stage == VoidSquashStage.Slamming);
        public float StageProgress01 { get; internal set; }
        public Vector2 Position { get; internal set; }
        public Vector2 Facing { get; internal set; } = Vector2.UnitX;
        public float ElevationY { get; internal set; }
        public float Hop01 { get; internal set; }
        public float Anticipation01 { get; internal set; }
        public float SlamPulse01 { get; internal set; }

        public void BeginTrial(Simulation sim, Unit caster, TohnoShikiD ownerD, bool usesMansion)
        {
            Reset();
            if (sim != null && sim.IsAuthority && caster != null && ownerD != null
                && ownerD.NanayaStacks(caster) >= MinNanayaStacks)
            {
                TrySpawnInRandomRoom(sim, caster, usesMansion);
            }
        }

        public void Reset()
        {
            Active = false;
            Stage = VoidSquashStage.Stalking;
            StageProgress01 = 0f;
            Position = Vector2.Zero;
            Facing = Vector2.UnitX;
            ElevationY = 0f;
            Hop01 = 0f;
            Anticipation01 = 0f;
            SlamPulse01 = 0f;
            hopping = false;
            phaseTimer = 0f;
            phaseDuration = PauseDurationNormal;
            hopStart = Vector2.Zero;
            hopEnd = Vector2.Zero;
            hopStartElevY = 0f;
            hopEndElevY = 0f;
            respawnCooldown = 0f;
            hmmCooldown = 2.0f;
            repathCooldown = 0f;
            farTimer = 0f;
            spawnSeq = 0;
            cachedNextWaypoint = Vector2.Zero;
            hasCachedWaypoint = false;
        }

        public void Step(Simulation sim, Unit caster, TohnoShikiD ownerD, bool usesMansion, bool isCrouching, float dt)
        {
            if (SlamPulse01 > 0f)
                SlamPulse01 = MathF.Max(0f, SlamPulse01 - dt * 2.2f);

            if (!Active)
            {
                if (!sim.IsAuthority || ownerD == null || ownerD.NanayaStacks(caster) < MinNanayaStacks)
                    return;
                if (respawnCooldown > 0f)
                {
                    respawnCooldown = MathF.Max(0f, respawnCooldown - dt);
                    return;
                }
                if (!TrySpawnInRandomRoom(sim, caster, usesMansion))
                    respawnCooldown = 2.0f;
                return;
            }

            if (hmmCooldown > 0f) hmmCooldown = MathF.Max(0f, hmmCooldown - dt);
            if (repathCooldown > 0f) repathCooldown = MathF.Max(0f, repathCooldown - dt);

            bool hasNav = sim.Nav != null && sim.Nav.IsLoaded;

            switch (Stage)
            {
                case VoidSquashStage.Looking:
                {
                    phaseTimer += dt;
                    StageProgress01 = Math.Clamp(phaseDuration > 1e-4f ? phaseTimer / phaseDuration : 1f, 0f, 1f);
                    Hop01 = 0f;
                    Anticipation01 = 0f;

                    // Track Shiki briefly during the first beat of "Hmm?!", then commit to hopEnd so Shiki can dodge!
                    if (phaseTimer <= LookingTrackWindow)
                    {
                        Vector2 toCaster = caster.Position - Position;
                        if (toCaster.LengthSquared() > 1e-3f)
                            Facing = Vector2.Normalize(toCaster);
                        hopEnd = ResolveClampedTarget(sim, caster.Position, usesMansion, hasNav);
                        hopEndElevY = hasNav ? sim.Nav.GroundHeight(hopEnd.X, hopEnd.Y) : 0f;
                    }

                    if (phaseTimer >= phaseDuration)
                    {
                        Stage = VoidSquashStage.PreLaunch;
                        StageProgress01 = 0f;
                        phaseTimer = 0f;
                        phaseDuration = PreLaunchDuration;
                    }
                    return;
                }

                case VoidSquashStage.PreLaunch:
                {
                    phaseTimer += dt;
                    float u = Math.Clamp(phaseDuration > 1e-4f ? phaseTimer / phaseDuration : 1f, 0f, 1f);
                    StageProgress01 = u;
                    Hop01 = 0f;
                    Anticipation01 = u;

                    if (u >= 1f)
                    {
                        hopStart = Position;
                        hopStartElevY = ElevationY;
                        Stage = VoidSquashStage.Slamming;
                        StageProgress01 = 0f;
                        hopping = true;
                        phaseTimer = 0f;
                        phaseDuration = SlammingDuration;
                        Anticipation01 = 0f;
                    }
                    return;
                }

                case VoidSquashStage.Slamming:
                {
                    phaseTimer += dt;
                    float u = Math.Clamp(phaseDuration > 1e-4f ? phaseTimer / phaseDuration : 1f, 0f, 1f);
                    StageProgress01 = u;
                    // Smooth ease-out horizontal travel with soaring parabolic drop into the floorboards!
                    float hEase = 1f - (1f - u) * (1f - u);
                    Position = Vector2.Lerp(hopStart, hopEnd, hEase);
                    ElevationY = hopStartElevY + (hopEndElevY - hopStartElevY) * hEase;
                    Hop01 = MathF.Sin(u * MathF.PI);
                    Anticipation01 = 0f;

                    if (u >= 1f)
                    {
                        hopping = false;
                        Hop01 = 0f;
                        SlamPulse01 = 1.0f;

                        if (sim.IsAuthority && TryResolveCrushHit(sim, caster, ownerD, hasNav))
                            return;

                        if (sim.IsAuthority)
                            ownerD?.EmitSchizoCue(sim, caster, TohnoShikiD.CueVoidSquashSlam, Position);

                        Stage = VoidSquashStage.Slammed;
                        StageProgress01 = 0f;
                        phaseTimer = 0f;
                        phaseDuration = SlammedDuration;
                        hmmCooldown = MathF.Max(hmmCooldown, 2.2f);
                    }
                    return;
                }

                case VoidSquashStage.Slammed:
                {
                    phaseTimer += dt;
                    float u = Math.Clamp(phaseDuration > 1e-4f ? phaseTimer / phaseDuration : 1f, 0f, 1f);
                    StageProgress01 = u;
                    Hop01 = 0f;
                    Anticipation01 = 0f;

                    if (u >= 1f)
                    {
                        Stage = VoidSquashStage.Stalking;
                        StageProgress01 = 0f;
                        phaseTimer = 0f;
                        phaseDuration = isCrouching ? PauseDurationCrouch : PauseDurationNormal;
                        hasCachedWaypoint = false;
                    }
                    return;
                }
            }

            // Stage == Stalking: deliberate A* corridor hops toward Shiki.
            if (hopping)
            {
                phaseTimer += dt;
                float u = Math.Clamp(phaseDuration > 1e-4f ? phaseTimer / phaseDuration : 1f, 0f, 1f);
                StageProgress01 = u;
                Position = Vector2.Lerp(hopStart, hopEnd, u);
                ElevationY = hopStartElevY + (hopEndElevY - hopStartElevY) * u;
                Hop01 = MathF.Sin(u * MathF.PI);
                Anticipation01 = 0f;

                if (u >= 1f)
                {
                    hopping = false;
                    Hop01 = 0f;
                    SlamPulse01 = 0.72f;
                    phaseTimer = 0f;
                    phaseDuration = isCrouching ? PauseDurationCrouch : PauseDurationNormal;

                    if (sim.IsAuthority)
                    {
                        ownerD?.EmitSchizoCue(sim, caster, TohnoShikiD.CueVoidSquashHop, Position);
                        if (TryResolveCrushHit(sim, caster, ownerD, hasNav))
                            return;
                        if (ShouldStartLookingStrike(sim, caster, usesMansion, hasNav))
                        {
                            BeginLookingStrike(sim, caster, ownerD, usesMansion, hasNav);
                            return;
                        }
                    }
                }
                return;
            }

            // Grounded anticipation squish before the next hop.
            phaseTimer += dt;
            float pauseU = Math.Clamp(phaseDuration > 1e-4f ? phaseTimer / phaseDuration : 1f, 0f, 1f);
            StageProgress01 = pauseU;
            Hop01 = 0f;
            Anticipation01 = pauseU > 0.58f ? Math.Clamp((pauseU - 0.58f) / 0.42f, 0f, 1f) : 0f;

            if (!sim.IsAuthority) return;

            if (ShouldStartLookingStrike(sim, caster, usesMansion, hasNav))
            {
                BeginLookingStrike(sim, caster, ownerD, usesMansion, hasNav);
                return;
            }

            float distToCaster = Vector2.Distance(Position, caster.Position);
            if (usesMansion && distToCaster > FarRelocateDistance)
            {
                farTimer += dt;
                if (farTimer >= FarRelocateSeconds)
                {
                    farTimer = 0f;
                    TrySpawnInRandomRoom(sim, caster, usesMansion);
                    return;
                }
            }
            else
            {
                farTimer = 0f;
            }

            if (hmmCooldown <= 0f && distToCaster <= HmmMaxDistance && distToCaster > StrikeTriggerRadius && pauseU >= 0.45f)
            {
                hmmCooldown = HmmInterval + sim.Roll(caster, 1840 + spawnSeq) * 2.4f;
                ownerD?.EmitSchizoCue(sim, caster, TohnoShikiD.CueVoidSquashHmm, Position);
            }

            if (phaseTimer < phaseDuration) return;

            // Compute next A* hop destination toward Shiki.
            Vector2 targetWp = caster.Position;
            if (usesMansion && hasNav)
            {
                if (!hasCachedWaypoint || repathCooldown <= 0f || Vector2.DistanceSquared(Position, cachedNextWaypoint) < 90f * 90f)
                {
                    pathScratch.Clear();
                    if (sim.TryFindNavPath(Position, caster.Position, pathScratch, out var firstTarget))
                    {
                        cachedNextWaypoint = firstTarget;
                        hasCachedWaypoint = true;
                    }
                    else
                    {
                        cachedNextWaypoint = caster.Position;
                        hasCachedWaypoint = false;
                    }
                    repathCooldown = RepathInterval;
                }
                targetWp = cachedNextWaypoint;
            }

            Vector2 toWp = targetWp - Position;
            float wpLen = toWp.Length();
            if (wpLen < 8f)
            {
                toWp = caster.Position - Position;
                wpLen = toWp.Length();
            }
            Vector2 dir = wpLen > 1e-3f ? (toWp / wpLen) : Facing;
            if (dir.LengthSquared() < 1e-4f) dir = Vector2.UnitX;
            Facing = dir;
            float hopDist = MathF.Min(wpLen, isCrouching ? HopDistanceCrouch : HopDistanceNormal);
            Vector2 nextPos = ResolveClampedTarget(sim, wpLen > 1e-3f ? (Position + dir * hopDist) : Position, usesMansion, hasNav);

            hopStart = Position;
            hopEnd = nextPos;
            hopStartElevY = ElevationY;
            hopEndElevY = hasNav ? sim.Nav.GroundHeight(nextPos.X, nextPos.Y) : 0f;
            hopping = true;
            phaseTimer = 0f;
            phaseDuration = HopDuration;
            Anticipation01 = 0f;
        }

        bool ShouldStartLookingStrike(Simulation sim, Unit caster, bool usesMansion, bool hasNav)
        {
            float casterY = hasNav ? sim.Nav.GroundHeight(caster.Position.X, caster.Position.Y) : 0f;
            bool sameFloor = !hasNav || MathF.Abs(casterY - ElevationY) <= TohnoVoidTrial.PhantomFloorTolerance;
            if (!sameFloor) return false;
            float dSq = Vector2.DistanceSquared(Position, caster.Position);
            if (dSq > StrikeTriggerRadius * StrikeTriggerRadius) return false;
            if (dSq <= BlindStrikeRadius * BlindStrikeRadius) return true;
            return !usesMansion || !hasNav || sim.Nav.LineFreeForPath(Position, caster.Position);
        }

        void BeginLookingStrike(Simulation sim, Unit caster, TohnoShikiD ownerD, bool usesMansion, bool hasNav)
        {
            Stage = VoidSquashStage.Looking;
            StageProgress01 = 0f;
            hopping = false;
            Hop01 = 0f;
            Anticipation01 = 0f;
            phaseTimer = 0f;
            phaseDuration = LookingDuration;
            Vector2 toCaster = caster.Position - Position;
            if (toCaster.LengthSquared() > 1e-3f)
                Facing = Vector2.Normalize(toCaster);
            hopStart = Position;
            hopStartElevY = ElevationY;
            hopEnd = ResolveClampedTarget(sim, caster.Position, usesMansion, hasNav);
            hopEndElevY = hasNav ? sim.Nav.GroundHeight(hopEnd.X, hopEnd.Y) : 0f;
            hmmCooldown = HmmInterval;
            ownerD?.EmitSchizoCue(sim, caster, TohnoShikiD.CueVoidSquashHmm, Position);
        }

        bool TryResolveCrushHit(Simulation sim, Unit caster, TohnoShikiD ownerD, bool hasNav)
        {
            float casterY = hasNav ? sim.Nav.GroundHeight(caster.Position.X, caster.Position.Y) : 0f;
            bool sameFloor = !hasNav || MathF.Abs(casterY - ElevationY) <= TohnoVoidTrial.PhantomFloorTolerance;
            if (!sameFloor || Vector2.DistanceSquared(Position, caster.Position) > CrushHitRadius * CrushHitRadius)
                return false;

            Vector2 hitPos = Position;
            ownerD?.ModifyNanayaStacks(caster, CrushNanayaPenalty);
            var combo = TohnoShikiCombo.Of(caster);
            if (combo != null)
                combo.PutGlassesOn(sim, caster, startCooldown: false, customCooldown: TohnoShikiCombo.VoidGlassesCooldown);
            ownerD?.EmitSchizoCue(sim, caster, TohnoShikiD.CueVoidSquashHit, hitPos);
            Active = false;
            Stage = VoidSquashStage.Stalking;
            StageProgress01 = 0f;
            respawnCooldown = PostHitRespawnDelay;
            farTimer = 0f;
            return true;
        }

        static Vector2 ResolveClampedTarget(Simulation sim, Vector2 rawPos, bool usesMansion, bool hasNav)
        {
            if (hasNav)
            {
                byte zone = usesMansion ? MapNavGrid.ZoneMansion : MapNavGrid.ZoneVoid;
                if (!sim.Nav.IsWalkablePoint(rawPos.X, rawPos.Y) || sim.Nav.ZoneId(rawPos.X, rawPos.Y) != zone)
                    return sim.Nav.NearestFree(rawPos, zone);
                return rawPos;
            }
            return usesMansion
                ? rawPos
                : TohnoVoidMansionData.ClampInsideCircle(rawPos, MapNavGrid.VoidArenaCenter, MapNavGrid.VoidArenaWalkRadius - 140f);
        }

        internal bool TrySpawnInRandomRoom(Simulation sim, Unit caster, bool usesMansion)
        {
            if (sim == null || caster == null) return false;
            spawnSeq++;
            int salt = 1800 + spawnSeq * 13;

            Vector2 chosenPos;
            float chosenY = 0f;
            var nav = sim.Nav;
            bool hasNav = nav != null && nav.IsLoaded;

            if (usesMansion && hasNav)
            {
                var center = MapNavGrid.MansionCenter;
                Span<int> pool = stackalloc int[TohnoVoidMansionData.InteriorRoomCount];
                for (int i = 0; i < pool.Length; i++) pool[i] = i;
                TohnoVoidMansionData.ShuffleIndices(sim, caster, pool, salt);

                int bestIdx = pool[0];
                float bestDistSq = -1f;
                int pickedIdx = -1;
                float minSq = SpawnMinDistance * SpawnMinDistance;
                for (int i = 0; i < pool.Length; i++)
                {
                    var room = TohnoVoidMansionData.RoomAnchors[pool[i]];
                    Vector2 cand = center + new Vector2(room.LocalX, room.LocalY);
                    float dSq = Vector2.DistanceSquared(cand, caster.Position);
                    if (dSq > bestDistSq) { bestDistSq = dSq; bestIdx = pool[i]; }
                    if (dSq >= minSq && dSq <= 3400f * 3400f)
                    {
                        pickedIdx = pool[i];
                        break;
                    }
                }
                if (pickedIdx < 0) pickedIdx = bestIdx;
                var picked = TohnoVoidMansionData.RoomAnchors[pickedIdx];
                chosenPos = nav.NearestFree(center + new Vector2(picked.LocalX, picked.LocalY), MapNavGrid.ZoneMansion);
                chosenY = nav.GroundHeight(chosenPos.X, chosenPos.Y);
            }
            else
            {
                var center = MapNavGrid.VoidArenaCenter;
                float maxR = MapNavGrid.VoidArenaWalkRadius - 180f;
                float ang = sim.Roll(caster, salt) * MathF.PI * 2f;
                Vector2 raw = caster.Position + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * 1080f;
                chosenPos = TohnoVoidMansionData.ClampInsideCircle(raw, center, maxR);
                if (Vector2.Distance(chosenPos, caster.Position) < 550f)
                    chosenPos = center - Vector2.Normalize(caster.Position - center + new Vector2(1f, 0f)) * (maxR * 0.78f);
                chosenY = 0f;
            }

            Vector2 toCaster = caster.Position - chosenPos;
            Active = true;
            Stage = VoidSquashStage.Stalking;
            StageProgress01 = 0f;
            Position = chosenPos;
            ElevationY = chosenY;
            Facing = toCaster.LengthSquared() > 1e-4f ? Vector2.Normalize(toCaster) : Vector2.UnitX;
            Hop01 = 0f;
            Anticipation01 = 0f;
            SlamPulse01 = 0f;
            hopping = false;
            phaseTimer = 0f;
            phaseDuration = PauseDurationNormal + 0.4f;
            hopStart = chosenPos;
            hopEnd = chosenPos;
            hopStartElevY = chosenY;
            hopEndElevY = chosenY;
            hmmCooldown = 1.8f;
            repathCooldown = 0f;
            farTimer = 0f;
            hasCachedWaypoint = false;
            return true;
        }

        public void Write(BinaryWriter w)
        {
            byte flags = (byte)((Active ? 1 : 0) | (hopping ? 2 : 0) | (hasCachedWaypoint ? 4 : 0) | (((byte)Stage & 7) << 3));
            w.Write(flags);
            w.Write(respawnCooldown);
            w.Write(spawnSeq);
            if (!Active) return;
            w.Write(StageProgress01);
            w.Write(Position.X); w.Write(Position.Y);
            w.Write(Facing.X); w.Write(Facing.Y);
            w.Write(ElevationY);
            w.Write(Hop01);
            w.Write(Anticipation01);
            w.Write(SlamPulse01);
            w.Write(phaseTimer);
            w.Write(phaseDuration);
            w.Write(hopStart.X); w.Write(hopStart.Y);
            w.Write(hopEnd.X); w.Write(hopEnd.Y);
            w.Write(hopStartElevY);
            w.Write(hopEndElevY);
            w.Write(hmmCooldown);
            w.Write(repathCooldown);
            w.Write(farTimer);
            if (hasCachedWaypoint) { w.Write(cachedNextWaypoint.X); w.Write(cachedNextWaypoint.Y); }
        }

        public void Read(BinaryReader r)
        {
            byte flags = r.ReadByte();
            float rCd = r.ReadSingle();
            ushort seq = r.ReadUInt16();
            byte stageRaw = (byte)((flags >> 3) & 7);
            if (stageRaw > (byte)VoidSquashStage.Slammed || !float.IsFinite(rCd) || rCd < 0f || rCd > 60f)
                throw new InvalidDataException("Bad TohnoVoidSquashStalker cooldown.");
            Active = (flags & 1) != 0;
            hopping = (flags & 2) != 0;
            hasCachedWaypoint = (flags & 4) != 0;
            Stage = (VoidSquashStage)stageRaw;
            respawnCooldown = rCd;
            spawnSeq = seq;
            if (!Active)
            {
                Stage = VoidSquashStage.Stalking;
                StageProgress01 = 0f;
                Position = Vector2.Zero;
                Facing = Vector2.UnitX;
                ElevationY = 0f;
                Hop01 = 0f;
                Anticipation01 = 0f;
                SlamPulse01 = 0f;
                return;
            }
            float stProg = r.ReadSingle();
            float px = r.ReadSingle(), py = r.ReadSingle();
            float fx = r.ReadSingle(), fy = r.ReadSingle();
            float elev = r.ReadSingle(), hop = r.ReadSingle(), ant = r.ReadSingle(), slam = r.ReadSingle();
            float pT = r.ReadSingle(), pD = r.ReadSingle();
            float sx = r.ReadSingle(), sy = r.ReadSingle(), ex = r.ReadSingle(), ey = r.ReadSingle();
            float sElev = r.ReadSingle(), eElev = r.ReadSingle();
            float hCd = r.ReadSingle(), rpCd = r.ReadSingle(), fT = r.ReadSingle();
            if (!float.IsFinite(stProg) || stProg < 0f || stProg > 1.5f
                || !float.IsFinite(px) || !float.IsFinite(py) || !float.IsFinite(fx) || !float.IsFinite(fy)
                || !float.IsFinite(elev) || !float.IsFinite(hop) || hop < 0f || hop > 1.5f
                || !float.IsFinite(ant) || ant < 0f || ant > 1.5f
                || !float.IsFinite(slam) || slam < 0f || slam > 1.5f
                || !float.IsFinite(pT) || pT < 0f || pT > 30f
                || !float.IsFinite(pD) || pD <= 0f || pD > 30f
                || !float.IsFinite(sx) || !float.IsFinite(sy) || !float.IsFinite(ex) || !float.IsFinite(ey)
                || !float.IsFinite(sElev) || !float.IsFinite(eElev)
                || !float.IsFinite(hCd) || hCd < 0f || hCd > 30f
                || !float.IsFinite(rpCd) || rpCd < 0f || rpCd > 30f
                || !float.IsFinite(fT) || fT < 0f || fT > 60f)
                throw new InvalidDataException("Bad TohnoVoidSquashStalker state.");
            StageProgress01 = stProg;
            Position = new Vector2(px, py);
            Facing = new Vector2(fx, fy);
            ElevationY = elev;
            Hop01 = hop;
            Anticipation01 = ant;
            SlamPulse01 = slam;
            phaseTimer = pT;
            phaseDuration = pD;
            hopStart = new Vector2(sx, sy);
            hopEnd = new Vector2(ex, ey);
            hopStartElevY = sElev;
            hopEndElevY = eElev;
            hmmCooldown = hCd;
            repathCooldown = rpCd;
            farTimer = fT;
            if (hasCachedWaypoint)
            {
                float wx = r.ReadSingle(), wy = r.ReadSingle();
                if (!float.IsFinite(wx) || !float.IsFinite(wy))
                    throw new InvalidDataException("Bad TohnoVoidSquashStalker waypoint.");
                cachedNextWaypoint = new Vector2(wx, wy);
            }
            else cachedNextWaypoint = Vector2.Zero;
        }
    }
}
