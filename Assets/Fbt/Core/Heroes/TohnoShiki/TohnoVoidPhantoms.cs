using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Solitary walking Nanaya Shiki phantoms inside <see cref="TohnoVoidTrial"/>:
    /// strictly separated across distinct wings/corridors (never clumping or spawning in Shiki's face),
    /// walking calmly along one-way corridor lanes and vanishing cleanly once they pass out of sight
    /// or finish their lane before respawning elsewhere after a breathing pause. Contact grants
    /// +<see cref="NanayaStackGain"/> Nanaya stacks without knocking Mystic Eyes off.
    /// All state is deterministic and round-tripped symmetrically in snapshots.
    /// </summary>
    internal sealed class TohnoVoidPhantoms
    {
        public const int MaxPhantoms = 8;
        public const int MaxConcurrentActive = 2;
        public const int NanayaStackGain = 3;
        public const float HitRadius = 115f;
        public const float CrouchHitRadius = 52f;
        public const float FloorTolerance = 140f;
        public const float MinStartClearance = 850f;
        public const float MinSpawnClearance = 680f;
        public const float MinSeparation = 1300f;
        public const float SeenRadius = 1150f;
        public const float OutOfSightRadius = 1520f;
        public const float RespawnMinDelay = 4.0f;
        public const float RespawnMaxDelay = 7.0f;
        public const float MinWalkSpeed = 280f;
        public const float MaxWalkSpeed = 355f;

        struct PhantomSlot
        {
            public bool Active;
            public bool HasPassedNear;
            public Vector2 Position;
            public Vector2 Facing;
            public Vector2 PatrolA;
            public Vector2 PatrolB;
            public float Speed;
            public float Phase;
            public float FloorY;
            public float Age;
            public float Duration;
        }

        readonly PhantomSlot[] slots = new PhantomSlot[MaxPhantoms];
        float spawnCooldown;
        ushort spawnSeq;

        public int Count { get; private set; }
        public int HitCount { get; private set; }

        public void BeginTrial()
        {
            Count = 0;
            HitCount = 0;
            spawnCooldown = 3.5f;
            spawnSeq = 0;
            Array.Clear(slots, 0, slots.Length);
        }

        public void Reset()
        {
            Count = 0;
            HitCount = 0;
            spawnCooldown = 0f;
            spawnSeq = 0;
            Array.Clear(slots, 0, slots.Length);
        }

        public int Copy(Span<VoidPhantomViewState> buffer)
        {
            if (Count <= 0 || buffer.Length <= 0) return 0;
            int n = Math.Min(Count, buffer.Length);
            for (int i = 0; i < n; i++)
            {
                ref readonly var p = ref slots[i];
                buffer[i] = new VoidPhantomViewState(
                    p.Active, p.Position, p.Facing, p.Speed, p.Phase, p.Age, p.Duration);
            }
            return n;
        }

        public bool TryGet(int index, out VoidPhantomViewState state)
        {
            if (index >= 0 && index < Count)
            {
                ref readonly var p = ref slots[index];
                state = new VoidPhantomViewState(
                    p.Active, p.Position, p.Facing, p.Speed, p.Phase, p.Age, p.Duration);
                return true;
            }
            state = default;
            return false;
        }

        public bool TryGetPatrol(int index, out Vector2 a, out Vector2 b, out float floorY)
        {
            if (index >= 0 && index < Count)
            {
                ref readonly var p = ref slots[index];
                a = p.PatrolA;
                b = p.PatrolB;
                floorY = p.FloorY;
                return true;
            }
            a = default;
            b = default;
            floorY = 0f;
            return false;
        }

        public void Step(Simulation sim, Unit caster, TohnoShikiD ownerD, bool usesMansion, bool isCrouching, float dt)
        {
            bool checkNavHeight = sim.Nav != null && sim.Nav.IsLoaded;
            float casterY = checkNavHeight ? sim.Nav.GroundHeight(caster.Position.X, caster.Position.Y) : 0f;
            float effectiveHitR = isCrouching ? CrouchHitRadius : HitRadius;
            float hitRSq = effectiveHitR * effectiveHitR;
            float seenRSq = SeenRadius * SeenRadius;
            float outOfSightRSq = OutOfSightRadius * OutOfSightRadius;
            int activeCount = 0;

            for (int i = 0; i < Count; i++)
            {
                ref var p = ref slots[i];
                if (!p.Active) continue;

                p.Age += dt;
                Vector2 toEnd = p.PatrolB - p.Position;
                float rem = toEnd.Length();
                float stepDist = p.Speed * dt;
                if (rem <= stepDist || rem < 1e-3f)
                {
                    p.Position = p.PatrolB;
                    if (sim.IsAuthority)
                    {
                        DeactivateSlot(ref p, sim, caster);
                        continue;
                    }
                }
                else
                {
                    Vector2 dir = toEnd / rem;
                    p.Facing = dir;
                    p.Position += dir * stepDist;
                }
                p.Phase += dt * (p.Speed / 315f);

                if (sim.IsAuthority)
                {
                    bool sameFloor = !checkNavHeight || MathF.Abs(casterY - p.FloorY) <= FloorTolerance;
                    float distSq = Vector2.DistanceSquared(caster.Position, p.Position);

                    if (sameFloor && distSq <= hitRSq)
                    {
                        HitCount++;
                        ownerD?.ModifyNanayaStacks(caster, NanayaStackGain);
                        ownerD?.EmitSchizoCue(sim, caster, TohnoShikiD.CueVoidPhantomHit, p.Position);
                        DeactivateSlot(ref p, sim, caster);
                        continue;
                    }

                    if (sameFloor && distSq <= seenRSq)
                        p.HasPassedNear = true;

                    bool leftSight = p.HasPassedNear && (!sameFloor || distSq >= outOfSightRSq);
                    if (leftSight || p.Age >= p.Duration)
                    {
                        DeactivateSlot(ref p, sim, caster);
                        continue;
                    }
                }

                activeCount++;
            }

            if (sim.IsAuthority && activeCount < MaxConcurrentActive)
            {
                spawnCooldown -= dt;
                if (spawnCooldown <= 0f)
                {
                    if (TrySpawn(sim, caster, casterY, usesMansion))
                        spawnCooldown = RespawnMinDelay + sim.Roll(caster, 1410 + spawnSeq) * (RespawnMaxDelay - RespawnMinDelay);
                    else
                        spawnCooldown = 1.6f;
                }
            }
        }

        void DeactivateSlot(ref PhantomSlot p, Simulation sim, Unit caster)
        {
            p.Active = false;
            p.HasPassedNear = false;
            float delay = RespawnMinDelay + sim.Roll(caster, 1430 + (++spawnSeq)) * (RespawnMaxDelay - RespawnMinDelay);
            if (spawnCooldown < delay * 0.55f) spawnCooldown = delay * 0.55f;
        }

        public void GenerateInitialMansion(Simulation sim, Unit caster, Vector2 start)
        {
            Count = 0;
            Array.Clear(slots, 0, slots.Length);
            var nav = sim.Nav;
            var center = MapNavGrid.MansionCenter;

            Span<int> order = stackalloc int[TohnoVoidMansionData.SolitaryPhantomLanes.Length];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            TohnoVoidMansionData.ShuffleIndices(sim, caster, order, saltBase: 910);

            // Start calmly with 1 solitary walking phantom well away from Shiki; a 2nd may wander in later after cooldown.
            for (int i = 0; i < order.Length && Count < 1; i++)
            {
                var lane = TohnoVoidMansionData.SolitaryPhantomLanes[order[i]];
                Vector2 a = center + lane.A;
                Vector2 b = center + lane.B;
                if (nav != null && nav.IsLoaded)
                {
                    a = nav.NearestFree(a, MapNavGrid.ZoneMansion);
                    b = nav.NearestFree(b, MapNavGrid.ZoneMansion);
                }
                if (Vector2.DistanceSquared(a, b) < 260f * 260f) continue;

                float dStartSq = TohnoVoidMansionData.PointToSegmentDistanceSquared(start, a, b);
                if (dStartSq < MinStartClearance * MinStartClearance) continue;

                if (sim.Roll(caster, 935 + i) >= 0.5f) (a, b) = (b, a);
                Vector2 dir = Vector2.Normalize(b - a);
                float speed = MinWalkSpeed + sim.Roll(caster, 922 + i) * (MaxWalkSpeed - MinWalkSpeed);
                float floorY = nav != null && nav.IsLoaded ? nav.GroundHeight(a.X, a.Y) : lane.FloorY;
                float duration = MathF.Max(2.2f, Vector2.Distance(a, b) / speed + 0.35f);

                slots[Count++] = new PhantomSlot
                {
                    Active = true,
                    HasPassedNear = false,
                    Position = a,
                    Facing = dir,
                    PatrolA = a,
                    PatrolB = b,
                    Speed = speed,
                    Phase = sim.Roll(caster, 932 + i),
                    FloorY = floorY,
                    Age = 0f,
                    Duration = duration,
                };
            }
        }

        public void GenerateInitialFallbackCircle(Simulation sim, Unit caster, Vector2 start, float startAngle)
        {
            Count = 0;
            Array.Clear(slots, 0, slots.Length);
            var center = MapNavGrid.VoidArenaCenter;
            float maxSafeR = MapNavGrid.VoidArenaWalkRadius - 190f;

            float angA = startAngle + MathF.PI * 0.85f;
            float angB = angA + 1.15f;
            Vector2 a = TohnoVoidMansionData.ClampInsideCircle(
                center + new Vector2(MathF.Cos(angA), MathF.Sin(angA)) * 840f, center, maxSafeR);
            Vector2 b = TohnoVoidMansionData.ClampInsideCircle(
                center + new Vector2(MathF.Cos(angB), MathF.Sin(angB)) * 840f, center, maxSafeR);
            Vector2 dir = Vector2.Normalize(b - a);
            float speed = 315f;
            float duration = MathF.Max(2.2f, Vector2.Distance(a, b) / speed + 0.35f);

            slots[Count++] = new PhantomSlot
            {
                Active = true,
                HasPassedNear = false,
                Position = a,
                Facing = dir,
                PatrolA = a,
                PatrolB = b,
                Speed = speed,
                Phase = 0f,
                FloorY = 0f,
                Age = 0f,
                Duration = duration,
            };
        }

        public bool TrySpawn(Simulation sim, Unit caster, float casterY, bool usesMansion)
        {
            int slot = -1;
            int activeCount = 0;
            for (int i = 0; i < Count; i++)
            {
                if (slots[i].Active) activeCount++;
                else if (slot < 0) slot = i;
            }
            if (activeCount >= MaxConcurrentActive) return false;
            if (slot < 0)
            {
                if (Count >= MaxPhantoms) return false;
                slot = Count++;
            }

            spawnSeq++;
            int salt = 1500 + spawnSeq * 17;

            if (usesMansion && sim.Nav != null && sim.Nav.IsLoaded)
            {
                var nav = sim.Nav;
                var center = MapNavGrid.MansionCenter;
                Span<int> order = stackalloc int[TohnoVoidMansionData.SolitaryPhantomLanes.Length];
                for (int i = 0; i < order.Length; i++) order[i] = i;
                TohnoVoidMansionData.ShuffleIndices(sim, caster, order, saltBase: salt);

                int bestIdx = -1;
                float bestScore = float.MaxValue;
                Vector2 bestA = default, bestB = default;
                float bestFloorY = 0f;

                for (int i = 0; i < order.Length; i++)
                {
                    var lane = TohnoVoidMansionData.SolitaryPhantomLanes[order[i]];
                    Vector2 a = nav.NearestFree(center + lane.A, MapNavGrid.ZoneMansion);
                    Vector2 b = nav.NearestFree(center + lane.B, MapNavGrid.ZoneMansion);
                    if (Vector2.DistanceSquared(a, b) < 260f * 260f) continue;

                    float floorY = nav.GroundHeight(a.X, a.Y);
                    bool sameFloor = MathF.Abs(casterY - floorY) <= FloorTolerance;
                    if (!IsSeparatedFromActive(a, b, floorY, slot)) continue;

                    float dSeg = MathF.Sqrt(TohnoVoidMansionData.PointToSegmentDistanceSquared(caster.Position, a, b));
                    if (sameFloor && dSeg < MinSpawnClearance) continue;

                    // Prefer corridors at atmospheric mid-distance (~1150 u), never directly in Shiki's face.
                    float score = MathF.Abs(dSeg - 1150f) + (sameFloor ? 0f : 600f);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestIdx = i;
                        bestA = a;
                        bestB = b;
                        bestFloorY = floorY;
                    }
                }

                if (bestIdx < 0) return false;
                if (sim.Roll(caster, salt + 3) >= 0.5f) (bestA, bestB) = (bestB, bestA);
                if (Vector2.DistanceSquared(bestA, caster.Position) < MinSpawnClearance * MinSpawnClearance
                    && Vector2.DistanceSquared(bestB, caster.Position) > Vector2.DistanceSquared(bestA, caster.Position))
                {
                    (bestA, bestB) = (bestB, bestA);
                }

                Vector2 dir = Vector2.Normalize(bestB - bestA);
                float speed = MinWalkSpeed + sim.Roll(caster, salt + 5) * (MaxWalkSpeed - MinWalkSpeed);
                float duration = MathF.Max(2.2f, Vector2.Distance(bestA, bestB) / speed + 0.35f);

                slots[slot] = new PhantomSlot
                {
                    Active = true,
                    HasPassedNear = false,
                    Position = bestA,
                    Facing = dir,
                    PatrolA = bestA,
                    PatrolB = bestB,
                    Speed = speed,
                    Phase = sim.Roll(caster, salt + 7),
                    FloorY = bestFloorY,
                    Age = 0f,
                    Duration = duration,
                };
                return true;
            }

            // Fallback Void circle walking chord.
            var c = MapNavGrid.VoidArenaCenter;
            float maxSafeR = MapNavGrid.VoidArenaWalkRadius - 190f;
            float ang = sim.Roll(caster, salt + 1) * MathF.PI * 2f;
            Vector2 fa = TohnoVoidMansionData.ClampInsideCircle(c + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * 840f, c, maxSafeR);
            Vector2 fb = TohnoVoidMansionData.ClampInsideCircle(c + new Vector2(MathF.Cos(ang + 1.15f), MathF.Sin(ang + 1.15f)) * 840f, c, maxSafeR);
            if (Vector2.DistanceSquared(fa, caster.Position) < MinSpawnClearance * MinSpawnClearance)
                (fa, fb) = (fb, fa);
            if (!IsSeparatedFromActive(fa, fb, 0f, slot)) return false;

            Vector2 fdir = Vector2.Normalize(fb - fa);
            float fspeed = MinWalkSpeed + sim.Roll(caster, salt + 5) * (MaxWalkSpeed - MinWalkSpeed);
            slots[slot] = new PhantomSlot
            {
                Active = true,
                HasPassedNear = false,
                Position = fa,
                Facing = fdir,
                PatrolA = fa,
                PatrolB = fb,
                Speed = fspeed,
                Phase = sim.Roll(caster, salt + 7),
                FloorY = 0f,
                Age = 0f,
                Duration = MathF.Max(2.2f, Vector2.Distance(fa, fb) / fspeed + 0.35f),
            };
            return true;
        }

        bool IsSeparatedFromActive(Vector2 a, Vector2 b, float floorY, int ignoreSlot)
        {
            float minSepSq = MinSeparation * MinSeparation;
            for (int i = 0; i < Count; i++)
            {
                if (i == ignoreSlot || !slots[i].Active) continue;
                if (MathF.Abs(slots[i].FloorY - floorY) > FloorTolerance) continue;
                if (TohnoVoidMansionData.SegmentDistanceSquared(a, b, slots[i].PatrolA, slots[i].PatrolB) < minSepSq)
                    return false;
            }
            return true;
        }

        public void Write(BinaryWriter w)
        {
            w.Write(HitCount);
            w.Write(spawnCooldown);
            w.Write(spawnSeq);
            w.Write((byte)Math.Clamp(Count, 0, MaxPhantoms));
            for (int i = 0; i < Count && i < MaxPhantoms; i++)
            {
                ref readonly var p = ref slots[i];
                byte flags = (byte)((p.Active ? 1 : 0) | (p.HasPassedNear ? 2 : 0));
                w.Write(flags);
                w.Write(p.Position.X); w.Write(p.Position.Y);
                w.Write(p.Facing.X); w.Write(p.Facing.Y);
                w.Write(p.PatrolA.X); w.Write(p.PatrolA.Y);
                w.Write(p.PatrolB.X); w.Write(p.PatrolB.Y);
                w.Write(p.Speed);
                w.Write(p.Phase);
                w.Write(p.FloorY);
                w.Write(p.Age);
                w.Write(p.Duration);
            }
        }

        public void Read(BinaryReader r)
        {
            int hitCount = r.ReadInt32();
            float cd = r.ReadSingle();
            ushort seq = r.ReadUInt16();
            int phCount = r.ReadByte();
            if (hitCount < 0 || !float.IsFinite(cd) || cd < 0f || cd > 600f || phCount > MaxPhantoms)
                throw new InvalidDataException("Bad TohnoVoidPhantoms header.");
            HitCount = hitCount;
            spawnCooldown = cd;
            spawnSeq = seq;
            Count = phCount;
            Array.Clear(slots, 0, slots.Length);
            for (int i = 0; i < phCount; i++)
            {
                byte flags = r.ReadByte();
                float px = r.ReadSingle(), py = r.ReadSingle();
                float fx = r.ReadSingle(), fy = r.ReadSingle();
                float ax = r.ReadSingle(), ay = r.ReadSingle();
                float bx = r.ReadSingle(), by = r.ReadSingle();
                float spd = r.ReadSingle();
                float ph = r.ReadSingle();
                float flY = r.ReadSingle();
                float age = r.ReadSingle();
                float dur = r.ReadSingle();
                if (!float.IsFinite(px) || !float.IsFinite(py)
                    || !float.IsFinite(fx) || !float.IsFinite(fy)
                    || !float.IsFinite(ax) || !float.IsFinite(ay)
                    || !float.IsFinite(bx) || !float.IsFinite(by)
                    || !float.IsFinite(spd) || spd < 0f || spd > 3000f
                    || !float.IsFinite(ph) || !float.IsFinite(flY)
                    || !float.IsFinite(age) || age < 0f || age > 600f
                    || !float.IsFinite(dur) || dur < 0f || dur > 600f)
                    throw new InvalidDataException("Bad TohnoVoidPhantoms slot.");
                slots[i] = new PhantomSlot
                {
                    Active = (flags & 1) != 0,
                    HasPassedNear = (flags & 2) != 0,
                    Position = new Vector2(px, py),
                    Facing = new Vector2(fx, fy),
                    PatrolA = new Vector2(ax, ay),
                    PatrolB = new Vector2(bx, by),
                    Speed = spd,
                    Phase = ph,
                    FloorY = flY,
                    Age = age,
                    Duration = dur,
                };
            }
        }
    }
}
