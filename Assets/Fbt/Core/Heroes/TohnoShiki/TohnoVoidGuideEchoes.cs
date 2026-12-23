using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Benevolent Tohno guiding echo runner subsystem for <see cref="TohnoVoidTrial"/>:
    /// spawns spectral clones of Shiki himself that beckon and dash down A* paths toward the Mansion Key,
    /// nearest uncollected Memory Shards, or Exit so players orient themselves inside the dark estate.
    /// </summary>
    internal sealed class TohnoVoidGuideEchoes
    {
        public const int MaxEchoes = 3;
        public const int MaxPathPoints = 8;
        public const float EchoSpeed = 415f;
        public const float EchoLifetime = 4.9f;
        public const float BeckonPause = 0.28f;
        public const float SpawnIntervalMin = 4.2f;
        public const float SpawnIntervalMax = 7.4f;
        public const float DissolveRadius = 85f;
        public const float MinSpawnDistanceFromCaster = 460f;

        struct EchoSlot
        {
            public bool Active;
            public VoidGuideTargetKind TargetKind;
            public Vector2 Position;
            public Vector2 Facing;
            public float Speed;
            public float Phase;
            public float Age;
            public float Duration;
            public byte PathCount;
            public byte PathIndex;
        }

        readonly EchoSlot[] slots = new EchoSlot[MaxEchoes];
        readonly Vector2[] pathBuf = new Vector2[MaxEchoes * MaxPathPoints];
        readonly List<Vector2> pathScratch = new List<Vector2>(32);
        readonly List<Vector2> chainScratch = new List<Vector2>(64);
        float spawnCooldown;
        ushort spawnSeq;

        public void BeginTrial()
        {
            Reset();
            spawnCooldown = 0.65f;
        }

        public void Reset()
        {
            spawnCooldown = 0f;
            spawnSeq = 0;
            Array.Clear(slots, 0, slots.Length);
            Array.Clear(pathBuf, 0, pathBuf.Length);
        }

        public int Copy(Span<VoidGuideEchoViewState> buffer)
        {
            int n = Math.Min(MaxEchoes, buffer.Length);
            for (int i = 0; i < n; i++)
            {
                ref readonly var e = ref slots[i];
                buffer[i] = new VoidGuideEchoViewState(e.Active, e.Position, e.Facing, e.Speed, e.Phase, e.Age, e.Duration, e.TargetKind);
            }
            return n;
        }

        public bool TryGet(int index, out VoidGuideEchoViewState state)
        {
            if (index >= 0 && index < MaxEchoes)
            {
                ref readonly var e = ref slots[index];
                state = new VoidGuideEchoViewState(e.Active, e.Position, e.Facing, e.Speed, e.Phase, e.Age, e.Duration, e.TargetKind);
                return true;
            }
            state = default;
            return false;
        }

        public void Step(Simulation sim, Unit caster, TohnoVoidTrial trial, float dt)
        {
            bool checkNavHeight = sim.Nav != null && sim.Nav.IsLoaded;
            float casterY = checkNavHeight ? sim.Nav.GroundHeight(caster.Position.X, caster.Position.Y) : 0f;
            float dissolveRSq = DissolveRadius * DissolveRadius;
            int activeCount = 0;

            for (int i = 0; i < MaxEchoes; i++)
            {
                ref var e = ref slots[i];
                if (!e.Active) continue;

                e.Age += dt;
                if (e.Age >= e.Duration || e.PathIndex >= e.PathCount)
                {
                    e.Active = false;
                    continue;
                }

                if (e.Age > BeckonPause)
                {
                    int baseOff = i * MaxPathPoints;
                    float budget = e.Speed * dt;
                    while (budget > 1e-3f && e.PathIndex < e.PathCount)
                    {
                        Vector2 target = pathBuf[baseOff + e.PathIndex];
                        Vector2 toTarget = target - e.Position;
                        float dist = toTarget.Length();
                        if (dist <= budget || dist < 1e-3f)
                        {
                            e.Position = target;
                            budget -= dist;
                            e.PathIndex++;
                        }
                        else
                        {
                            Vector2 dir = toTarget / dist;
                            e.Position += dir * budget;
                            e.Facing = dir;
                            budget = 0f;
                        }
                    }
                    e.Phase += dt * (e.Speed / 335f);
                }

                if (e.PathIndex >= e.PathCount)
                {
                    e.Active = false;
                    continue;
                }

                if (sim.IsAuthority && e.Age > 0.35f && Vector2.DistanceSquared(caster.Position, e.Position) <= dissolveRSq)
                {
                    float echoY = checkNavHeight ? sim.Nav.GroundHeight(e.Position.X, e.Position.Y) : 0f;
                    if (!checkNavHeight || MathF.Abs(casterY - echoY) <= TohnoVoidTrial.PhantomFloorTolerance)
                    {
                        e.Active = false;
                        continue;
                    }
                }

                activeCount++;
            }

            if (!sim.IsAuthority || activeCount >= 1) return;

            spawnCooldown -= dt;
            if (spawnCooldown <= 0f)
            {
                TrySpawn(sim, caster, trial);
                spawnCooldown = SpawnIntervalMin + sim.Roll(caster, 1100 + spawnSeq) * (SpawnIntervalMax - SpawnIntervalMin);
            }
        }

        public bool TrySpawn(Simulation sim, Unit caster, TohnoVoidTrial trial)
        {
            if (sim == null || caster == null || trial == null || !trial.IsSearching) return false;
            int slot = -1;
            for (int i = 0; i < MaxEchoes; i++)
                if (!slots[i].Active) { slot = i; break; }
            if (slot < 0) return false;

            spawnSeq++;
            int saltBase = 1200 + spawnSeq * 7;

            Span<Vector2> nearPos = stackalloc Vector2[4];
            Span<float> nearDists = stackalloc float[4];
            int nearCount = 0;
            for (int i = 0; i < trial.ShardCount; i++)
            {
                if (!trial.TryGetShard(i, out var s) || s.Collected) continue;
                float dSq = Vector2.DistanceSquared(caster.Position, s.Position);
                if (dSq < 580f * 580f) continue;
                int insertAt = nearCount;
                for (int k = 0; k < nearCount; k++)
                    if (dSq < nearDists[k]) { insertAt = k; break; }
                if (insertAt < 4)
                {
                    int limit = Math.Min(nearCount, 3);
                    for (int k = limit; k > insertAt; k--)
                    {
                        nearPos[k] = nearPos[k - 1];
                        nearDists[k] = nearDists[k - 1];
                    }
                    nearPos[insertAt] = s.Position;
                    nearDists[insertAt] = dSq;
                    if (nearCount < 4) nearCount++;
                }
            }

            VoidGuideTargetKind targetKind;
            Vector2 targetPos;
            float pickRoll = sim.Roll(caster, saltBase);
            if (!trial.KeyCollected)
            {
                if (nearCount > 0 && pickRoll >= 0.50f)
                {
                    int pick = Math.Clamp((int)(sim.Roll(caster, saltBase + 1) * nearCount), 0, nearCount - 1);
                    targetKind = VoidGuideTargetKind.Shard;
                    targetPos = nearPos[pick];
                }
                else
                {
                    targetKind = VoidGuideTargetKind.Key;
                    targetPos = trial.KeyPosition;
                }
            }
            else if (nearCount > 0 && pickRoll >= 0.60f)
            {
                int pick = Math.Clamp((int)(sim.Roll(caster, saltBase + 1) * nearCount), 0, nearCount - 1);
                targetKind = VoidGuideTargetKind.Shard;
                targetPos = nearPos[pick];
            }
            else
            {
                targetKind = VoidGuideTargetKind.Exit;
                targetPos = trial.ExitPosition;
            }

            if (Vector2.DistanceSquared(caster.Position, targetPos) < 560f * 560f)
                return false;

            chainScratch.Clear();
            chainScratch.Add(caster.Position);
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                pathScratch.Clear();
                if (sim.TryFindNavPath(caster.Position, targetPos, pathScratch, out var firstTarget))
                {
                    AppendPoint(firstTarget);
                    for (int k = 0; k < pathScratch.Count; k++) AppendPoint(pathScratch[k]);
                }
                AppendPoint(targetPos);
            }
            else
            {
                chainScratch.Add(targetPos);
            }
            if (chainScratch.Count < 2) return false;

            float totalLen = 0f;
            for (int k = 1; k < chainScratch.Count; k++)
                totalLen += Vector2.Distance(chainScratch[k - 1], chainScratch[k]);
            if (totalLen < 560f) return false;

            // Always spawn far down the corridor/doorway (5.2..8.8 m ahead, never closer than 4.6 m to Shiki's face!).
            float desiredLead = 520f + sim.Roll(caster, saltBase + 2) * 360f;
            float leadDist = Math.Clamp(MathF.Min(totalLen * 0.68f, desiredLead), MinSpawnDistanceFromCaster, MathF.Max(MinSpawnDistanceFromCaster, totalLen - 140f));

            float walked = 0f;
            Vector2 spawnPos = chainScratch[0];
            int nextChainIdx = 1;
            for (int k = 1; k < chainScratch.Count; k++)
            {
                float segLen = Vector2.Distance(chainScratch[k - 1], chainScratch[k]);
                if (walked + segLen >= leadDist && segLen > 1e-3f)
                {
                    float frac = (leadDist - walked) / segLen;
                    spawnPos = Vector2.Lerp(chainScratch[k - 1], chainScratch[k], frac);
                    nextChainIdx = k;
                    break;
                }
                walked += segLen;
                spawnPos = chainScratch[k];
                nextChainIdx = k + 1;
            }
            if (Vector2.DistanceSquared(caster.Position, spawnPos) < MinSpawnDistanceFromCaster * MinSpawnDistanceFromCaster)
                return false;

            int baseOff = slot * MaxPathPoints;
            byte pCount = 0;
            for (int k = nextChainIdx; k < chainScratch.Count && pCount < MaxPathPoints; k++)
            {
                Vector2 wp = chainScratch[k];
                if (pCount == 0 && Vector2.DistanceSquared(spawnPos, wp) < 40f * 40f) continue;
                pathBuf[baseOff + pCount++] = wp;
            }
            if (pCount == 0)
            {
                pathBuf[baseOff] = targetPos;
                pCount = 1;
            }

            Vector2 dir = pathBuf[baseOff] - spawnPos;
            Vector2 facing = dir.LengthSquared() > 1e-4f ? Vector2.Normalize(dir) : Vector2.UnitX;

            slots[slot] = new EchoSlot
            {
                Active = true,
                TargetKind = targetKind,
                Position = spawnPos,
                Facing = facing,
                Speed = EchoSpeed + (sim.Roll(caster, saltBase + 3) - 0.5f) * 55f,
                Phase = sim.Roll(caster, saltBase + 4) * 2.0f,
                Age = 0f,
                Duration = EchoLifetime,
                PathCount = pCount,
                PathIndex = 0,
            };
            return true;
        }

        void AppendPoint(Vector2 pt)
        {
            if (chainScratch.Count > 0 && Vector2.DistanceSquared(chainScratch[chainScratch.Count - 1], pt) < 36f * 36f)
                return;
            chainScratch.Add(pt);
        }

        public void Write(BinaryWriter w)
        {
            w.Write(spawnCooldown);
            w.Write(spawnSeq);
            for (int i = 0; i < MaxEchoes; i++)
            {
                ref readonly var e = ref slots[i];
                w.Write(e.Active);
                if (!e.Active) continue;
                w.Write((byte)e.TargetKind);
                w.Write(e.Position.X);
                w.Write(e.Position.Y);
                w.Write(e.Facing.X);
                w.Write(e.Facing.Y);
                w.Write(e.Speed);
                w.Write(e.Phase);
                w.Write(e.Age);
                w.Write(e.Duration);
                w.Write(e.PathCount);
                w.Write(e.PathIndex);
                int baseOff = i * MaxPathPoints;
                for (int k = 0; k < e.PathCount; k++)
                {
                    w.Write(pathBuf[baseOff + k].X);
                    w.Write(pathBuf[baseOff + k].Y);
                }
            }
        }

        public void Read(BinaryReader r)
        {
            float gCd = r.ReadSingle();
            ushort gSeq = r.ReadUInt16();
            if (!float.IsFinite(gCd) || gCd < -5f || gCd > 60f)
                throw new InvalidDataException("Bad TohnoVoidGuideEchoes cooldown.");
            spawnCooldown = gCd;
            spawnSeq = gSeq;
            Array.Clear(slots, 0, slots.Length);
            Array.Clear(pathBuf, 0, pathBuf.Length);
            for (int i = 0; i < MaxEchoes; i++)
            {
                bool active = r.ReadBoolean();
                if (!active) continue;
                byte kindRaw = r.ReadByte();
                float gx = r.ReadSingle(), gy = r.ReadSingle();
                float gfx = r.ReadSingle(), gfy = r.ReadSingle();
                float gSpd = r.ReadSingle(), gPh = r.ReadSingle(), gAge = r.ReadSingle(), gDur = r.ReadSingle();
                byte gCnt = r.ReadByte(), gIdx = r.ReadByte();
                if (kindRaw > (byte)VoidGuideTargetKind.Exit
                    || !float.IsFinite(gx) || !float.IsFinite(gy)
                    || !float.IsFinite(gfx) || !float.IsFinite(gfy)
                    || !float.IsFinite(gSpd) || gSpd < 0f || gSpd > 2500f
                    || !float.IsFinite(gPh) || !float.IsFinite(gAge) || gAge < 0f || gAge > 60f
                    || !float.IsFinite(gDur) || gDur <= 0f || gDur > 60f
                    || gCnt > MaxPathPoints || gIdx > gCnt)
                    throw new InvalidDataException("Bad TohnoVoidGuideEchoes slot.");
                slots[i] = new EchoSlot
                {
                    Active = true,
                    TargetKind = (VoidGuideTargetKind)kindRaw,
                    Position = new Vector2(gx, gy),
                    Facing = new Vector2(gfx, gfy),
                    Speed = gSpd,
                    Phase = gPh,
                    Age = gAge,
                    Duration = gDur,
                    PathCount = gCnt,
                    PathIndex = gIdx,
                };
                int baseOff = i * MaxPathPoints;
                for (int k = 0; k < gCnt; k++)
                {
                    float px = r.ReadSingle(), py = r.ReadSingle();
                    if (!float.IsFinite(px) || !float.IsFinite(py))
                        throw new InvalidDataException("Bad TohnoVoidGuideEchoes path.");
                    pathBuf[baseOff + k] = new Vector2(px, py);
                }
            }
        }
    }
}
