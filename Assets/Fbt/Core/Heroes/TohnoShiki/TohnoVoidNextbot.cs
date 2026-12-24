using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Relentless 2D horror apparition ("Nextbot") predator for <see cref="TohnoVoidTrial"/>:
    /// awakens after a brief initial dread silence (<see cref="InitialSpawnDelay"/>), materializes in a distant
    /// room of the abandoned Tohno Mansion, and continuously glides/runs along A* corridors, doorways, and stairs
    /// while broadcasting its haunted echoing choir from its 3D world position.
    /// <list type="bullet">
    /// <item><b>Stalking</b>: steadily closes through hallways (<see cref="StalkSpeedNormal"/> u/s, slowed to
    /// <see cref="StalkSpeedCrouch"/> u/s when Shiki crouches silently).</item>
    /// <item><b>Chasing</b>: spotting Shiki down a corridor (<see cref="ChaseTriggerRadius"/> with line-of-sight or
    /// <see cref="BlindChaseRadius"/> close proximity) triggers an eerie surge to <see cref="ChaseSpeedBase"/>–<see cref="ChaseSpeedClose"/> u/s
    /// (faster than base walking, escapable via Sprint, corners, or non-Euclidean door warps).</item>
    /// <item><b>Jumpscare</b>: catching Shiki within <see cref="CatchRadius"/> slams the sinister 2D apparition into the
    /// camera for <see cref="JumpscareDuration"/> s, adds +<see cref="CatchNanayaPenalty"/> Nanaya stacks, forces
    /// glasses ON (<see cref="TohnoShikiCombo.VoidGlassesCooldown"/>), and vanishes for <see cref="PostCatchRespawnDelay"/> s
    /// before respawning in a distant room.</item>
    /// </list>
    /// </summary>
    internal sealed class TohnoVoidNextbot
    {
        public const float InitialSpawnDelay = 5.5f;
        public const float SpawnMinDistance = 1950f;
        public const float SpawnMaxPreferredDistance = 3600f;
        public const float StalkSpeedNormal = 290f;
        public const float StalkSpeedCrouch = 245f;
        public const float ChaseSpeedBase = 370f;
        public const float ChaseSpeedClose = 395f;
        public const float ChaseTriggerRadius = 1050f;
        public const float BlindChaseRadius = 420f;
        public const float LoseSightDuration = 2.60f;
        public const float CatchRadius = 135f;
        public const float JumpscareDuration = 0.72f;
        public const int CatchNanayaPenalty = 3;
        public const float PostCatchRespawnDelay = 12.0f;
        public const float SpotCueCooldownSeconds = 6.0f;
        public const float RepathInterval = 0.28f;
        public const float FarRelocateDistance = 4200f;
        public const float FarRelocateSeconds = 7.0f;

        readonly List<Vector2> pathScratch = new List<Vector2>(32);

        float respawnCooldown;
        float loseSightTimer;
        float repathCooldown;
        float spotCueCooldown;
        float farTimer;
        ushort spawnSeq;
        Vector2 cachedNextWaypoint;
        bool hasCachedWaypoint;

        public bool Active { get; internal set; }
        public VoidNextbotStage Stage { get; internal set; }
        public Vector2 Position { get; internal set; }
        public Vector2 Facing { get; internal set; } = Vector2.UnitX;
        public float ElevationY { get; internal set; }
        public float Speed { get; internal set; }
        public float JumpscareElapsed { get; internal set; }

        public void BeginTrial()
        {
            Reset();
            respawnCooldown = InitialSpawnDelay;
        }

        public void Reset()
        {
            Active = false;
            Stage = VoidNextbotStage.Stalking;
            Position = Vector2.Zero;
            Facing = Vector2.UnitX;
            ElevationY = 0f;
            Speed = 0f;
            JumpscareElapsed = 0f;
            respawnCooldown = 0f;
            loseSightTimer = 0f;
            repathCooldown = 0f;
            spotCueCooldown = 0f;
            farTimer = 0f;
            spawnSeq = 0;
            cachedNextWaypoint = Vector2.Zero;
            hasCachedWaypoint = false;
        }

        public void Step(Simulation sim, Unit caster, TohnoShikiD ownerD, bool usesMansion, bool isCrouching, float dt)
        {
            if (spotCueCooldown > 0f)
                spotCueCooldown = MathF.Max(0f, spotCueCooldown - dt);

            if (!Active)
            {
                if (!sim.IsAuthority) return;
                if (respawnCooldown > 0f)
                {
                    respawnCooldown = MathF.Max(0f, respawnCooldown - dt);
                    return;
                }
                if (!TrySpawnInRandomRoom(sim, caster, usesMansion))
                    respawnCooldown = 2.0f;
                return;
            }

            if (Stage == VoidNextbotStage.Jumpscare)
            {
                Speed = 0f;
                JumpscareElapsed += dt;
                if (JumpscareElapsed >= JumpscareDuration)
                {
                    Active = false;
                    Stage = VoidNextbotStage.Stalking;
                    JumpscareElapsed = 0f;
                    respawnCooldown = PostCatchRespawnDelay;
                    loseSightTimer = 0f;
                    farTimer = 0f;
                    hasCachedWaypoint = false;
                }
                return;
            }

            if (repathCooldown > 0f)
                repathCooldown = MathF.Max(0f, repathCooldown - dt);

            bool hasNav = sim.Nav != null && sim.Nav.IsLoaded;
            float casterY = hasNav ? sim.Nav.GroundHeight(caster.Position.X, caster.Position.Y) : 0f;
            bool sameFloor = !hasNav || MathF.Abs(casterY - ElevationY) <= TohnoVoidTrial.PhantomFloorTolerance;
            float distToCaster = Vector2.Distance(Position, caster.Position);

            if (sim.IsAuthority)
            {
                // Catch check before stepping if Shiki walked straight into it.
                if (sameFloor && distToCaster <= CatchRadius)
                {
                    TriggerCatch(sim, caster, ownerD);
                    return;
                }

                // Relocate to a distant room if Shiki warped far across the mansion.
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

                // Sight / proximity lock-on transitions between Stalking and Chasing.
                bool hasSight = sameFloor
                    && (distToCaster <= BlindChaseRadius
                        || (distToCaster <= ChaseTriggerRadius
                            && (!usesMansion || !hasNav || sim.Nav.LineFreeForPath(Position, caster.Position))));

                if (hasSight)
                {
                    loseSightTimer = 0f;
                    if (Stage != VoidNextbotStage.Chasing)
                    {
                        Stage = VoidNextbotStage.Chasing;
                        hasCachedWaypoint = false;
                        repathCooldown = 0f;
                        if (spotCueCooldown <= 0f)
                        {
                            spotCueCooldown = SpotCueCooldownSeconds;
                            ownerD?.EmitSchizoCue(sim, caster, TohnoShikiD.CueVoidNextbotSpot, Position);
                        }
                    }
                }
                else if (Stage == VoidNextbotStage.Chasing)
                {
                    loseSightTimer += dt;
                    if (loseSightTimer >= LoseSightDuration)
                    {
                        Stage = VoidNextbotStage.Stalking;
                        loseSightTimer = 0f;
                    }
                }
            }

            // Compute smooth movement speed.
            float moveSpeed;
            if (Stage == VoidNextbotStage.Chasing)
            {
                float closeBoost01 = 1f - Math.Clamp((distToCaster - CatchRadius) / 480f, 0f, 1f);
                moveSpeed = ChaseSpeedBase + (ChaseSpeedClose - ChaseSpeedBase) * closeBoost01;
            }
            else
            {
                moveSpeed = isCrouching ? StalkSpeedCrouch : StalkSpeedNormal;
            }
            Speed = moveSpeed;

            // Resolve next A* navigation waypoint toward Shiki.
            Vector2 targetWp = caster.Position;
            if (usesMansion && hasNav)
            {
                bool directSight = Stage == VoidNextbotStage.Chasing
                    && sameFloor
                    && distToCaster <= ChaseTriggerRadius
                    && sim.Nav.LineFreeForPath(Position, caster.Position);
                if (directSight)
                {
                    targetWp = caster.Position;
                    cachedNextWaypoint = caster.Position;
                    hasCachedWaypoint = true;
                }
                else if (sim.IsAuthority)
                {
                    if (!hasCachedWaypoint || repathCooldown <= 0f || Vector2.DistanceSquared(Position, cachedNextWaypoint) < 75f * 75f)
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
                else if (hasCachedWaypoint)
                {
                    targetWp = cachedNextWaypoint;
                }
            }

            Vector2 toWp = targetWp - Position;
            float wpLen = toWp.Length();
            if (wpLen < 6f)
            {
                toWp = caster.Position - Position;
                wpLen = toWp.Length();
            }

            if (wpLen > 1e-3f)
            {
                Vector2 dir = toWp / wpLen;
                Facing = dir;
                float stepDist = MathF.Min(wpLen, moveSpeed * dt);
                Vector2 rawNext = Position + dir * stepDist;
                Vector2 nextPos = ResolveClampedTarget(sim, rawNext, usesMansion, hasNav);
                float movedSq = Vector2.DistanceSquared(Position, nextPos);
                Position = nextPos;
                ElevationY = hasNav ? sim.Nav.GroundHeight(nextPos.X, nextPos.Y) : 0f;

                if (sim.IsAuthority && movedSq < (stepDist * 0.25f) * (stepDist * 0.25f))
                {
                    hasCachedWaypoint = false;
                    repathCooldown = 0f;
                }
            }

            // Catch check after stepping.
            if (sim.IsAuthority)
            {
                bool sameFloorAfter = !hasNav || MathF.Abs(casterY - ElevationY) <= TohnoVoidTrial.PhantomFloorTolerance;
                if (sameFloorAfter && Vector2.DistanceSquared(Position, caster.Position) <= CatchRadius * CatchRadius)
                    TriggerCatch(sim, caster, ownerD);
            }
        }

        void TriggerCatch(Simulation sim, Unit caster, TohnoShikiD ownerD)
        {
            Vector2 hitPos = Position;
            Stage = VoidNextbotStage.Jumpscare;
            Speed = 0f;
            JumpscareElapsed = 0f;
            loseSightTimer = 0f;
            farTimer = 0f;
            hasCachedWaypoint = false;
            ownerD?.ModifyNanayaStacks(caster, CatchNanayaPenalty);
            var combo = TohnoShikiCombo.Of(caster);
            if (combo != null)
                combo.PutGlassesOn(sim, caster, startCooldown: false, customCooldown: TohnoShikiCombo.VoidGlassesCooldown);
            ownerD?.EmitSchizoCue(sim, caster, TohnoShikiD.CueVoidNextbotCatch, hitPos);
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
            int salt = 2150 + spawnSeq * 19;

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
                float maxSq = SpawnMaxPreferredDistance * SpawnMaxPreferredDistance;
                for (int i = 0; i < pool.Length; i++)
                {
                    var room = TohnoVoidMansionData.RoomAnchors[pool[i]];
                    Vector2 cand = center + new Vector2(room.LocalX, room.LocalY);
                    float dSq = Vector2.DistanceSquared(cand, caster.Position);
                    if (dSq > bestDistSq) { bestDistSq = dSq; bestIdx = pool[i]; }
                    if (dSq >= minSq && dSq <= maxSq)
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
                Vector2 raw = caster.Position + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * 1140f;
                chosenPos = TohnoVoidMansionData.ClampInsideCircle(raw, center, maxR);
                if (Vector2.Distance(chosenPos, caster.Position) < 620f)
                    chosenPos = center - Vector2.Normalize(caster.Position - center + new Vector2(1f, 0f)) * (maxR * 0.80f);
                chosenY = 0f;
            }

            Vector2 toCaster = caster.Position - chosenPos;
            Active = true;
            Stage = VoidNextbotStage.Stalking;
            Position = chosenPos;
            ElevationY = chosenY;
            Facing = toCaster.LengthSquared() > 1e-4f ? Vector2.Normalize(toCaster) : Vector2.UnitX;
            Speed = StalkSpeedNormal;
            JumpscareElapsed = 0f;
            respawnCooldown = 0f;
            loseSightTimer = 0f;
            repathCooldown = 0f;
            farTimer = 0f;
            hasCachedWaypoint = false;
            return true;
        }

        public void Write(BinaryWriter w)
        {
            byte flags = (byte)((Active ? 1 : 0) | (hasCachedWaypoint ? 2 : 0) | (((byte)Stage & 3) << 2));
            w.Write(flags);
            w.Write(respawnCooldown);
            w.Write(spotCueCooldown);
            w.Write(spawnSeq);
            if (!Active) return;
            w.Write(Position.X); w.Write(Position.Y);
            w.Write(Facing.X); w.Write(Facing.Y);
            w.Write(ElevationY);
            w.Write(Speed);
            w.Write(JumpscareElapsed);
            w.Write(loseSightTimer);
            w.Write(repathCooldown);
            w.Write(farTimer);
            if (hasCachedWaypoint) { w.Write(cachedNextWaypoint.X); w.Write(cachedNextWaypoint.Y); }
        }

        public void Read(BinaryReader r)
        {
            byte flags = r.ReadByte();
            float rCd = r.ReadSingle();
            float sCd = r.ReadSingle();
            ushort seq = r.ReadUInt16();
            byte stageRaw = (byte)((flags >> 2) & 3);
            if (stageRaw > (byte)VoidNextbotStage.Jumpscare
                || !float.IsFinite(rCd) || rCd < 0f || rCd > 60f
                || !float.IsFinite(sCd) || sCd < 0f || sCd > 60f)
                throw new InvalidDataException("Bad TohnoVoidNextbot header.");
            Active = (flags & 1) != 0;
            hasCachedWaypoint = (flags & 2) != 0;
            Stage = (VoidNextbotStage)stageRaw;
            respawnCooldown = rCd;
            spotCueCooldown = sCd;
            spawnSeq = seq;
            if (!Active)
            {
                Stage = VoidNextbotStage.Stalking;
                Position = Vector2.Zero;
                Facing = Vector2.UnitX;
                ElevationY = 0f;
                Speed = 0f;
                JumpscareElapsed = 0f;
                loseSightTimer = 0f;
                repathCooldown = 0f;
                farTimer = 0f;
                cachedNextWaypoint = Vector2.Zero;
                return;
            }
            float px = r.ReadSingle(), py = r.ReadSingle();
            float fx = r.ReadSingle(), fy = r.ReadSingle();
            float elev = r.ReadSingle(), spd = r.ReadSingle(), jEl = r.ReadSingle();
            float lT = r.ReadSingle(), rpCd = r.ReadSingle(), fT = r.ReadSingle();
            if (!float.IsFinite(px) || !float.IsFinite(py)
                || !float.IsFinite(fx) || !float.IsFinite(fy)
                || !float.IsFinite(elev)
                || !float.IsFinite(spd) || spd < 0f || spd > 3000f
                || !float.IsFinite(jEl) || jEl < 0f || jEl > 30f
                || !float.IsFinite(lT) || lT < 0f || lT > 30f
                || !float.IsFinite(rpCd) || rpCd < 0f || rpCd > 30f
                || !float.IsFinite(fT) || fT < 0f || fT > 60f)
                throw new InvalidDataException("Bad TohnoVoidNextbot state.");
            Position = new Vector2(px, py);
            Facing = new Vector2(fx, fy);
            ElevationY = elev;
            Speed = spd;
            JumpscareElapsed = jEl;
            loseSightTimer = lT;
            repathCooldown = rpCd;
            farTimer = fT;
            if (hasCachedWaypoint)
            {
                float wx = r.ReadSingle(), wy = r.ReadSingle();
                if (!float.IsFinite(wx) || !float.IsFinite(wy))
                    throw new InvalidDataException("Bad TohnoVoidNextbot waypoint.");
                cachedNextWaypoint = new Vector2(wx, wy);
            }
            else cachedNextWaypoint = Vector2.Zero;
        }
    }
}
