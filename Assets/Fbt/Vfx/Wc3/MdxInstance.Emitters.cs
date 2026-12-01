using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Vfx
{
    public sealed partial class MdxInstance
    {
        [ThreadStatic] static int[] scratchSortOrder;
        [ThreadStatic] static float[] scratchSortDist;

        struct LiveParticle
        {
            public Vector3 Position;
            public Vector3 Velocity;
            public float Gravity;
            public float Age;
            public float MaxLife;
            public float SpawnScale;
            public float SpawnUx;
            public float SpawnUy;
        }

        struct RibbonSegment
        {
            public Vector3 Top;
            public Vector3 Bottom;
            public float VerticalVelocity;
            public float Age;
            public float SpawnScale;
            public int StripId;
        }

        sealed class Pre2State
        {
            public readonly List<LiveParticle> Particles = new List<LiveParticle>();
            public float EmissionAccum;
        }

        sealed class RibbState
        {
            public readonly List<RibbonSegment> Segments = new List<RibbonSegment>();
            public float EmissionAccum;
            public Vector3 PrevTop;
            public Vector3 PrevBottom;
            public Vector3 LiveTop;
            public Vector3 LiveBottom;
            public bool HasPrevEdge;
            public bool HasLiveHead;
            public int NextStripId;
        }

        Pre2State[] pre2States;
        RibbState[] ribbStates;

        void InitEmitters()
        {
            pre2States = Definition.ParticleEmitters2.Length > 0 ? new Pre2State[Definition.ParticleEmitters2.Length] : Array.Empty<Pre2State>();
            for (int i = 0; i < pre2States.Length; i++) pre2States[i] = new Pre2State();
            ribbStates = Definition.RibbonEmitters.Length > 0 ? new RibbState[Definition.RibbonEmitters.Length] : Array.Empty<RibbState>();
            for (int i = 0; i < ribbStates.Length; i++) ribbStates[i] = new RibbState();
        }

        void ResetEmitters()
        {
            for (int i = 0; i < pre2States.Length; i++) { pre2States[i].Particles.Clear(); pre2States[i].EmissionAccum = 0f; }
            for (int i = 0; i < ribbStates.Length; i++)
            {
                ribbStates[i].Segments.Clear();
                ribbStates[i].EmissionAccum = 0f;
                ribbStates[i].HasPrevEdge = ribbStates[i].HasLiveHead = false;
                ribbStates[i].NextStripId = 0;
            }
        }

        void RefreshLiveRibbonHeads()
        {
            if (ribbStates == null) return;
            var ribbDefs = Definition.RibbonEmitters;
            for (int r = 0; r < ribbStates.Length; r++)
            {
                var st = ribbStates[r];
                if (!st.HasLiveHead) continue;
                var def = ribbDefs[r];
                Matrix4x4 emitterMat = GetNodeMatrix(def.Node.ObjectId, nodeWorldMatrices);
                float above = EvalFloat(def.HeightAboveTrack, def.HeightAbove), below = EvalFloat(def.HeightBelowTrack, def.HeightBelow);
                Vector3 pivot = def.Node.PivotPoint;
                st.LiveBottom = Vector3.Transform(new Vector3(pivot.X, pivot.Y - below, pivot.Z), emitterMat);
                st.LiveTop = Vector3.Transform(new Vector3(pivot.X, pivot.Y + above, pivot.Z), emitterMat);
            }
        }

        int CountLiveEmitterItems()
        {
            int total = 0;
            for (int i = 0; i < pre2States.Length; i++) total += pre2States[i].Particles.Count;
            for (int i = 0; i < ribbStates.Length; i++)
            {
                var st = ribbStates[i];
                var segs = st.Segments;
                int segCount = segs.Count;
                int stripQuads = 0;
                for (int s = 0; s + 1 < segCount; s++)
                {
                    if (segs[s].StripId == segs[s + 1].StripId) stripQuads++;
                }
                if (stripQuads > 0) total += stripQuads;
                else if (st.HasLiveHead && segCount > 0 && segs[segCount - 1].StripId == st.NextStripId) total += 1;
            }
            return total;
        }

        void StepExistingParticlesAndRibbons(float dt)
        {
            for (int e = 0; e < pre2States.Length; e++)
            {
                var list = pre2States[e].Particles;
                int write = 0;
                for (int i = 0; i < list.Count; i++)
                {
                    var p = list[i];
                    p.Age += dt;
                    if (p.Age >= p.MaxLife) continue;
                    p.Velocity.Z -= p.Gravity * dt;
                    p.Position += p.Velocity * dt;
                    list[write++] = p;
                }
                if (write < list.Count) list.RemoveRange(write, list.Count - write);
            }

            var ribbDefs = Definition.RibbonEmitters;
            for (int r = 0; r < ribbStates.Length; r++)
            {
                var def = ribbDefs[r];
                var segs = ribbStates[r].Segments;
                int write = 0;
                for (int i = 0; i < segs.Count; i++)
                {
                    var seg = segs[i];
                    seg.Age += dt;
                    if (seg.Age >= def.LifeSpan) continue;
                    if (def.Gravity != 0f)
                    {
                        seg.VerticalVelocity -= def.Gravity * seg.SpawnScale * dt;
                        float dz = seg.VerticalVelocity * dt;
                        seg.Top.Z += dz;
                        seg.Bottom.Z += dz;
                    }
                    segs[write++] = seg;
                }
                if (write < segs.Count) segs.RemoveRange(write, segs.Count - write);
            }
        }

        void EmitNewParticlesAndRibbons(
            bool wasDoneBeforeStep, bool firstStepOfSeq, int prevSeq, float prevFrame, bool seqWrappedOrChanged, float activeDt)
        {
            bool canEmit = !wasDoneBeforeStep && activeDt > 0f && (!InEndCap
                || (Definition.DeathSequenceIndex >= 0 && ActiveSequenceIndex == Definition.DeathSequenceIndex)
                || ((uint)ActiveSequenceIndex < (uint)Definition.Sequences.Count && Definition.Sequences[ActiveSequenceIndex].NonLooping));

            var pre2Defs = Definition.ParticleEmitters2;
            for (int e = 0; e < pre2Defs.Length; e++)
            {
                var def = pre2Defs[e];
                if (!canEmit || def.LifeSpan <= 1e-6f || (!def.EmitsHead && !def.EmitsTail)) continue;

                var st = pre2States[e];
                Matrix4x4 emitterMat = GetNodeMatrix(def.Node.ObjectId, nodeWorldMatrices);
                if (def.Squirt && def.EmissionRateTrack != null)
                {
                    AccumulateSquirtBursts(def, st, firstStepOfSeq, prevSeq, prevFrame, seqWrappedOrChanged);
                }
                else if (EvalFloatForStep(def.VisibilityTrack, prevSeq, prevFrame, 1f) > 0f)
                {
                    float rate = EvalFloat(def.EmissionRateTrack, def.EmissionRate);
                    if (rate > 0f) st.EmissionAccum += rate * activeDt;
                }

                while (st.EmissionAccum >= 1f)
                {
                    st.EmissionAccum -= 1f;
                    if (st.Particles.Count < 4096) st.Particles.Add(SpawnParticle(def, in emitterMat));
                }
            }

            var ribbDefs = Definition.RibbonEmitters;
            for (int r = 0; r < ribbDefs.Length; r++)
            {
                var def = ribbDefs[r];
                var st = ribbStates[r];
                float vis = canEmit ? EvalFloatForStep(def.VisibilityTrack, prevSeq, prevFrame, 1f) : 0f;
                if (!canEmit || vis <= 0f || def.LifeSpan <= 1e-6f || def.EmissionRate <= 0)
                {
                    if (st.HasPrevEdge)
                    {
                        int closedStrip = st.NextStripId;
                        int last = st.Segments.Count - 1;
                        if (last >= 0 && st.Segments[last].StripId == closedStrip
                            && (last == 0 || st.Segments[last - 1].StripId != closedStrip))
                        {
                            st.Segments.RemoveAt(last);
                        }
                        st.NextStripId++;
                    }
                    st.HasPrevEdge = false;
                    st.HasLiveHead = false;
                    continue;
                }

                Matrix4x4 emitterMat = GetNodeMatrix(def.Node.ObjectId, nodeWorldMatrices);
                float above = EvalFloat(def.HeightAboveTrack, def.HeightAbove);
                float below = EvalFloat(def.HeightBelowTrack, def.HeightBelow);
                Vector3 pivot = def.Node.PivotPoint;
                Vector3 currBottom = Vector3.Transform(new Vector3(pivot.X, pivot.Y - below, pivot.Z), emitterMat);
                Vector3 currTop = Vector3.Transform(new Vector3(pivot.X, pivot.Y + above, pivot.Z), emitterMat);
                float spawnScale = ExtractMatrixScale(in emitterMat);
                st.LiveTop = currTop;
                st.LiveBottom = currBottom;
                st.HasLiveHead = true;

                int stripId = st.NextStripId;
                int segCount = st.Segments.Count;
                if (!st.HasPrevEdge || segCount == 0 || st.Segments[segCount - 1].StripId != stripId)
                {
                    st.Segments.Add(new RibbonSegment { Top = currTop, Bottom = currBottom, SpawnScale = spawnScale, StripId = stripId });
                    st.PrevTop = currTop;
                    st.PrevBottom = currBottom;
                    st.HasPrevEdge = true;
                    st.EmissionAccum = (st.EmissionAccum + def.EmissionRate * activeDt) % 1f;
                    continue;
                }

                bool moved = Vector3.DistanceSquared(st.PrevTop, currTop) > 1e-6f || Vector3.DistanceSquared(st.PrevBottom, currBottom) > 1e-6f;
                if (!moved && def.Gravity == 0f && (segCount == 1 || st.Segments[segCount - 2].StripId != stripId))
                    st.Segments[segCount - 1] = new RibbonSegment { Top = currTop, Bottom = currBottom, SpawnScale = spawnScale, StripId = stripId };

                st.EmissionAccum += def.EmissionRate * activeDt;
                int emitCount = (int)st.EmissionAccum;
                if (emitCount <= 0) continue;
                st.EmissionAccum -= emitCount;
                if (!moved && def.Gravity == 0f) continue;

                int actualCount = Math.Min(emitCount, 64);
                for (int k = 0; k < actualCount; k++)
                {
                    float frac = (k + 1f) / actualCount;
                    st.Segments.Add(new RibbonSegment
                    {
                        Top = k == actualCount - 1 ? currTop : Vector3.Lerp(st.PrevTop, currTop, frac),
                        Bottom = k == actualCount - 1 ? currBottom : Vector3.Lerp(st.PrevBottom, currBottom, frac),
                        Age = (1f - frac) * activeDt,
                        SpawnScale = spawnScale,
                        StripId = stripId,
                    });
                }
                st.PrevTop = currTop;
                st.PrevBottom = currBottom;
            }
        }

        float EvalFloatForStep(MdxTrack<float> track, int prevSeq, float prevFrame, float fallback)
        {
            float curr = EvalFloat(track, fallback);
            if (curr > 0f || track == null) return curr;
            if ((uint)track.GlobalSeqId < (uint)Definition.GlobalSequences.Count)
            {
                int gid = track.GlobalSeqId;
                if (MdxTrackEvaluator.TryEvalFloatAt(track, prevGlobalSeqFrames[gid], 0, Definition.GlobalSequences[gid], out float prevG))
                    return prevG;
                return curr;
            }
            if (prevSeq == ActiveSequenceIndex && (uint)prevSeq < (uint)Definition.Sequences.Count)
            {
                var seq = Definition.Sequences[prevSeq];
                if (MdxTrackEvaluator.TryEvalFloatAt(track, prevFrame, seq.StartFrame, seq.EndFrame, out float prevVal))
                    return prevVal;
            }
            return curr;
        }

        void AccumulateSquirtBursts(MdxParticleEmitter2 def, Pre2State st, bool firstStepOfSeq, int prevSeq, float prevFrame, bool seqWrappedOrChanged)
        {
            var rateTrack = def.EmissionRateTrack;
            if ((uint)rateTrack.GlobalSeqId < (uint)Definition.GlobalSequences.Count)
            {
                int gid = rateTrack.GlobalSeqId;
                int dur = Definition.GlobalSequences[gid];
                float prevG = prevGlobalSeqFrames[gid], currG = globalSeqFrames[gid];
                int wraps = globalSeqWrapCounts[gid];
                if (wraps > 0)
                {
                    CollectSquirtRange(def, st, 0, dur, prevG, dur, firstStepOfSeq);
                    for (int w = 1; w < wraps; w++)
                        CollectSquirtRange(def, st, 0, dur, 0f, dur, true);
                    CollectSquirtRange(def, st, 0, dur, 0f, currG, true);
                }
                else
                {
                    CollectSquirtRange(def, st, 0, dur, prevG, currG, firstStepOfSeq);
                }
                return;
            }
            if ((uint)ActiveSequenceIndex >= (uint)Definition.Sequences.Count) return;

            if (seqWrappedOrChanged && (uint)prevSeq < (uint)Definition.Sequences.Count)
            {
                var oldSeq = Definition.Sequences[prevSeq];
                CollectSquirtRange(def, st, oldSeq.StartFrame, oldSeq.EndFrame, prevFrame, oldSeq.EndFrame, firstStepOfSeq);
                var curSeq = Definition.Sequences[ActiveSequenceIndex];
                CollectSquirtRange(def, st, curSeq.StartFrame, curSeq.EndFrame, curSeq.StartFrame, ActiveFrame, true);
            }
            else
            {
                var seq = Definition.Sequences[ActiveSequenceIndex];
                CollectSquirtRange(def, st, seq.StartFrame, seq.EndFrame, prevFrame, ActiveFrame, firstStepOfSeq);
            }
        }

        void CollectSquirtRange(MdxParticleEmitter2 def, Pre2State st, int seqStart, int seqEnd, float windowStart, float windowEnd, bool inclusiveStart)
        {
            var keys = def.EmissionRateTrack.Keys;
            int rateGid = def.EmissionRateTrack.GlobalSeqId;
            for (int i = 0; i < keys.Length; i++)
            {
                int kf = keys[i].Frame;
                if (kf < seqStart) continue;
                if (kf > seqEnd || kf > windowEnd) break;
                if (!(inclusiveStart ? kf >= windowStart : kf > windowStart) || keys[i].Value <= 0f) continue;

                float vis = 1f;
                if (def.VisibilityTrack != null)
                {
                    if (def.VisibilityTrack.GlobalSeqId != rateGid)
                        vis = EvalFloat(def.VisibilityTrack, 1f);
                    else if (MdxTrackEvaluator.TryEvalFloatAt(def.VisibilityTrack, kf, seqStart, seqEnd, out float vAtKey))
                        vis = vAtKey;
                }
                if (vis > 0f) st.EmissionAccum += keys[i].Value;
            }
        }

        LiveParticle SpawnParticle(MdxParticleEmitter2 def, in Matrix4x4 emitterMat)
        {
            float width = EvalFloat(def.WidthTrack, def.Width) * 0.5f;
            float length = EvalFloat(def.LengthTrack, def.Length) * 0.5f;
            float speed = EvalFloat(def.SpeedTrack, def.Speed);
            float variation = EvalFloat(def.VariationTrack, def.Variation);
            float latRad = EvalFloat(def.LatitudeTrack, def.Latitude) * (MathF.PI / 180f);
            float gravity = EvalFloat(def.GravityTrack, def.Gravity);
            if (variation > 0f) speed *= 1f + random.Between(-variation, variation);

            Vector3 p = def.Node.PivotPoint;
            var localPos = new Vector3(
                p.X + (width != 0f ? random.Between(-width, width) : 0f),
                p.Y + (length != 0f ? random.Between(-length, length) : 0f),
                p.Z);

            Vector3 localVel;
            if ((def.Node.Flags & MdxNodeFlags.LineEmitter) != 0)
            {
                float angle = latRad != 0f ? random.Between(-latRad, latRad) : 0f;
                localVel = new Vector3(0f, speed * MathF.Sin(angle), speed * MathF.Cos(angle));
            }
            else
            {
                float polar = latRad != 0f ? random.Between(0f, latRad) : 0f;
                float azimuth = random.Between(0f, 2f * MathF.PI);
                float sinP = MathF.Sin(polar), cosP = MathF.Cos(polar);
                localVel = new Vector3(speed * sinP * MathF.Cos(azimuth), speed * sinP * MathF.Sin(azimuth), speed * cosP);
            }

            if ((def.Node.Flags & MdxNodeFlags.ModelSpace) != 0)
            {
                return new LiveParticle
                {
                    Position = localPos, Velocity = localVel, Gravity = gravity, MaxLife = def.LifeSpan,
                    SpawnScale = 1f, SpawnUx = 1f, SpawnUy = 0f,
                };
            }
            float spawnScale = ExtractMatrixScale(in emitterMat);
            NormalizeXy(emitterMat.M11, emitterMat.M12, 1f, 0f, out float ux, out float uy);
            return new LiveParticle
            {
                Position = Vector3.Transform(localPos, emitterMat),
                Velocity = Vector3.TransformNormal(localVel, emitterMat),
                Gravity = gravity * spawnScale,
                MaxLife = def.LifeSpan,
                SpawnScale = spawnScale,
                SpawnUx = ux,
                SpawnUy = uy,
            };
        }

        void FillParticleEmitters(
            in RenderView camera, Vector3 negCamForward, Vector3 camRight, Vector3 camUp,
            Matrix4x4[] nodeMats, float effectAlpha, ref Wc3Vertex[] vertices, ref int vertexCount,
            List<Wc3DrawCommand> draws, int firstDrawIndex)
        {
            var pre2Defs = Definition.ParticleEmitters2;
            var textures = Definition.Textures;

            for (int e = 0; e < pre2Defs.Length; e++)
            {
                var particles = pre2States[e].Particles;
                if (particles.Count == 0) continue;
                var def = pre2Defs[e];
                if ((uint)def.TextureId >= (uint)textures.Count) continue;
                var tex = textures[def.TextureId];
                if (string.IsNullOrEmpty(tex.NormalizedStem)) continue;

                MdxFilterMode filterMode = def.FilterMode switch
                {
                    0 => MdxFilterMode.Blend,
                    1 => MdxFilterMode.AddAlpha, // WC3 PRE2 Additive uses SRC_ALPHA, ONE so Alpha[0..2] fades particles out.
                    2 => MdxFilterMode.Modulate,
                    3 => MdxFilterMode.Modulate2x,
                    4 => MdxFilterMode.AlphaKey,
                    _ => MdxFilterMode.Blend,
                };
                MdxShadingFlags shading = MdxShadingFlags.TwoSided | MdxShadingFlags.Unshaded | MdxShadingFlags.NoDepthSet;
                if ((def.Node.Flags & MdxNodeFlags.Unfogged) != 0) shading |= MdxShadingFlags.Unfogged;

                bool modelSpace = (def.Node.Flags & MdxNodeFlags.ModelSpace) != 0;
                Matrix4x4 emitterMat = modelSpace ? GetNodeMatrix(def.Node.ObjectId, nodeMats) : Matrix4x4.Identity;
                float modelScale = modelSpace ? ExtractMatrixScale(in emitterMat) : 1f;

                int count = particles.Count;
                bool sortFarZ = (def.Node.Flags & MdxNodeFlags.SortPrimsFarZ) != 0
                    && (filterMode == MdxFilterMode.Blend || filterMode == MdxFilterMode.AlphaKey || filterMode == MdxFilterMode.Modulate2x)
                    && count > 1;
                if (sortFarZ) SortParticlesBackToFront(particles, count, modelSpace, in emitterMat, camera.Location);

                int quadsPerParticle = (def.EmitsHead ? 1 : 0) + (def.EmitsTail ? 1 : 0);
                EnsureVertexCapacity(ref vertices, vertexCount + count * quadsPerParticle * 6);
                int startVert = vertexCount, dst = startVert;
                int cols = Math.Max(1, def.Columns), rows = Math.Max(1, def.Rows);
                bool xyQuad = (def.Node.Flags & MdxNodeFlags.XYQuad) != 0;
                bool isModulate = filterMode == MdxFilterMode.Modulate || filterMode == MdxFilterMode.Modulate2x;

                for (int idx = 0; idx < count; idx++)
                {
                    var p = particles[sortFarZ ? scratchSortOrder[idx] : idx];
                    EvaluateParticleSegment(def, p.Age / p.MaxLife, out bool firstHalf, out float segT, out float pScale, out Vector3 rgb, out float pAlpha);
                    float finalAlpha = (isModulate ? 1f : pAlpha) * Tint.W * effectAlpha;
                    if (finalAlpha <= 0.0005f) continue;

                    var vColor = new Vector4(rgb.X * Tint.X, rgb.Y * Tint.Y, rgb.Z * Tint.Z, Math.Clamp(finalAlpha, 0f, 1f));
                    Vector3 worldPos = modelSpace ? Vector3.Transform(p.Position, emitterMat) : p.Position;
                    Vector3 worldVel = modelSpace ? Vector3.TransformNormal(p.Velocity, emitterMat) : p.Velocity;
                    float worldScale = pScale * (modelSpace ? modelScale : p.SpawnScale);

                    if (def.EmitsTail)
                    {
                        ComputeFlipbookUv(firstHalf ? def.TailUvAnim : def.TailDecayUvAnim, segT, cols, rows, out float u0, out float v0, out float u1, out float v1);
                        Vector3 toCam = camera.Location - worldPos;
                        if (toCam.LengthSquared() < 1e-12f) toCam = negCamForward;
                        Vector3 side = Vector3.Cross(worldVel, toCam);
                        if (side.LengthSquared() < 1e-12f) side = Vector3.Cross(worldVel, camUp);
                        side = PMath.SafeNormalize(side, camRight) * worldScale;
                        Vector3 tailOffset = -worldVel * def.TailLength;
                        EmitQuad(ref vertices, ref dst, worldPos + side, worldPos - side, worldPos + side + tailOffset, worldPos - side + tailOffset,
                            PMath.SafeNormalize(toCam, negCamForward), u0, v0, u1, v1, vColor);
                    }

                    if (def.EmitsHead)
                    {
                        ComputeFlipbookUv(firstHalf ? def.LifeSpanUvAnim : def.DecayUvAnim, segT, cols, rows, out float u0, out float v0, out float u1, out float v1);
                        if (xyQuad)
                        {
                            if (modelSpace)
                            {
                                NormalizeXy(p.Velocity.X, p.Velocity.Y, 1f, 0f, out float ux, out float uy);
                                float c = ux * pScale, s = uy * pScale;
                                Vector3 nrm = PMath.SafeNormalize(Vector3.TransformNormal(Vector3.UnitZ, emitterMat), Vector3.UnitZ);
                                EmitQuad(ref vertices, ref dst,
                                    Vector3.Transform(p.Position + new Vector3(-c - s, -s + c, 0f), emitterMat),
                                    Vector3.Transform(p.Position + new Vector3(-c + s, -s - c, 0f), emitterMat),
                                    Vector3.Transform(p.Position + new Vector3(c - s, s + c, 0f), emitterMat),
                                    Vector3.Transform(p.Position + new Vector3(c + s, s - c, 0f), emitterMat),
                                    nrm, u0, v0, u1, v1, vColor);
                            }
                            else
                            {
                                NormalizeXy(worldVel.X, worldVel.Y, p.SpawnUx, p.SpawnUy, out float ux, out float uy);
                                float c = ux * worldScale, s = uy * worldScale;
                                EmitQuad(ref vertices, ref dst,
                                    worldPos + new Vector3(-c - s, -s + c, 0f), worldPos + new Vector3(-c + s, -s - c, 0f),
                                    worldPos + new Vector3(c - s, s + c, 0f), worldPos + new Vector3(c + s, s - c, 0f),
                                    Vector3.UnitZ, u0, v0, u1, v1, vColor);
                            }
                        }
                        else
                        {
                            Vector3 r = camRight * worldScale, u = camUp * worldScale;
                            EmitQuad(ref vertices, ref dst, worldPos - r + u, worldPos - r - u, worldPos + r + u, worldPos + r - u,
                                negCamForward, u0, v0, u1, v1, vColor);
                        }
                    }
                }

                vertexCount = dst;
                AppendDraw(draws, firstDrawIndex, new Wc3DrawCommand
                {
                    TexturePath = tex.NormalizedStem, TextureFlags = tex.Flags, FilterMode = filterMode,
                    Shading = shading, PriorityPlane = def.PriorityPlane, VertexStart = startVert, VertexCount = dst - startVert,
                });
            }
        }

        void FillRibbonEmitters(float effectAlpha, ref Wc3Vertex[] vertices, ref int vertexCount, List<Wc3DrawCommand> draws, int firstDrawIndex)
        {
            var ribbDefs = Definition.RibbonEmitters;
            var materials = Definition.Materials;
            var textures = Definition.Textures;

            for (int r = 0; r < ribbDefs.Length; r++)
            {
                var st = ribbStates[r];
                var segs = st.Segments;
                int segCount = segs.Count;
                var def = ribbDefs[r];
                if (segCount == 0 || (uint)def.MaterialId >= (uint)materials.Length) continue;

                bool hasTransientHead = st.HasLiveHead && segs[segCount - 1].StripId == st.NextStripId && (
                    Vector3.DistanceSquared(st.LiveTop, segs[segCount - 1].Top) > 1e-8f ||
                    Vector3.DistanceSquared(st.LiveBottom, segs[segCount - 1].Bottom) > 1e-8f);
                int quadCount = hasTransientHead ? 1 : 0;
                for (int i = 0; i + 1 < segCount; i++)
                {
                    if (segs[i].StripId == segs[i + 1].StripId) quadCount++;
                }
                if (quadCount < 1) continue;

                float ribbAlpha = def.AlphaTrack != null ? EvalFloat(def.AlphaTrack, def.Alpha) : def.Alpha;
                if (ribbAlpha <= 0.001f) continue;

                Vector3 ribbColor = TryEvalVec3(def.ColorTrack, out var animCol) ? animCol : def.Color;
                int cols = Math.Max(1, def.Columns), rows = Math.Max(1, def.Rows);
                int slot = Math.Clamp(EvalInt(def.TextureSlotTrack, def.TextureSlot), 0, cols * rows - 1);
                float cellW = 1f / cols, cellH = 1f / rows;
                float uBase = (slot % cols) * cellW, v0 = (slot / cols) * cellH, v1 = v0 + cellH;
                float invLife = def.LifeSpan > 1e-6f ? 1f / def.LifeSpan : 0f;
                var mat = materials[def.MaterialId];

                for (int lIdx = 0; lIdx < mat.Layers.Length; lIdx++)
                {
                    var layer = mat.Layers[lIdx];
                    float layerAlpha = layer.AlphaTrack != null ? EvalFloat(layer.AlphaTrack, layer.Alpha) : layer.Alpha;
                    float alpha = ribbAlpha * layerAlpha * Tint.W * effectAlpha;
                    if (alpha <= 0.001f) continue;

                    int texId = layer.TextureIdTrack != null ? EvalInt(layer.TextureIdTrack, layer.TextureId) : layer.TextureId;
                    if ((uint)texId >= (uint)textures.Count) continue;
                    var tex = textures[texId];
                    if (string.IsNullOrEmpty(tex.NormalizedStem)) continue;

                    bool hasUvAnim = TryBuildUvTransform(layer.TVertexAnimId, out var uvMat);
                    var vColor = new Vector4(ribbColor.X * Tint.X, ribbColor.Y * Tint.Y, ribbColor.Z * Tint.Z, Math.Clamp(alpha, 0f, 1f));
                    EnsureVertexCapacity(ref vertices, vertexCount + quadCount * 6);
                    int startVert = vertexCount, dst = startVert;

                    for (int i = 0; i + 1 < segCount; i++)
                    {
                        if (segs[i].StripId != segs[i + 1].StripId) continue;
                        EmitRibbonQuad(ref vertices, ref dst, segs[i].Top, segs[i].Bottom, segs[i + 1].Top, segs[i + 1].Bottom,
                            uBase + Math.Clamp(segs[i].Age * invLife, 0f, 1f) * cellW,
                            uBase + Math.Clamp(segs[i + 1].Age * invLife, 0f, 1f) * cellW,
                            v0, v1, hasUvAnim, in uvMat, vColor);
                    }
                    if (hasTransientHead)
                    {
                        var lastSeg = segs[segCount - 1];
                        EmitRibbonQuad(ref vertices, ref dst, lastSeg.Top, lastSeg.Bottom, st.LiveTop, st.LiveBottom,
                            uBase + Math.Clamp(lastSeg.Age * invLife, 0f, 1f) * cellW, uBase,
                            v0, v1, hasUvAnim, in uvMat, vColor);
                    }
                    vertexCount = dst;
                    AppendDraw(draws, firstDrawIndex, new Wc3DrawCommand
                    {
                        TexturePath = tex.NormalizedStem, TextureFlags = tex.Flags, FilterMode = layer.FilterMode,
                        Shading = layer.Shading | MdxShadingFlags.TwoSided, FadeOpaque = NeedsOpaqueFade(layer.FilterMode, alpha),
                        PriorityPlane = mat.PriorityPlane, VertexStart = startVert, VertexCount = dst - startVert,
                    });
                }
            }
        }

        static void EmitRibbonQuad(
            ref Wc3Vertex[] vertices, ref int dst, Vector3 s0Top, Vector3 s0Bot, Vector3 s1Top, Vector3 s1Bot,
            float uLeft, float uRight, float v0, float v1, bool hasUvAnim, in Matrix4x4 uvMat, Vector4 vColor)
        {
            Vector3 nrm = PMath.SafeNormalize(Vector3.Cross(s1Top - s0Top, s0Top - s0Bot), Vector3.UnitZ);
            if (hasUvAnim)
            {
                EmitQuadUv(ref vertices, ref dst, s0Top, s0Bot, s1Top, s1Bot, nrm,
                    TransformUv(new Vector2(uLeft, v0), in uvMat), TransformUv(new Vector2(uLeft, v1), in uvMat),
                    TransformUv(new Vector2(uRight, v0), in uvMat), TransformUv(new Vector2(uRight, v1), in uvMat), vColor);
            }
            else
            {
                EmitQuad(ref vertices, ref dst, s0Top, s0Bot, s1Top, s1Bot, nrm, uLeft, v0, uRight, v1, vColor);
            }
        }

        void ExpandEmitterBounds(ref Vector3 min, ref Vector3 max, ref bool any)
        {
            var pre2Defs = Definition.ParticleEmitters2;
            for (int e = 0; e < pre2Defs.Length; e++)
            {
                var list = pre2States[e].Particles;
                if (list.Count == 0) continue;
                var def = pre2Defs[e];
                bool modelSpace = (def.Node.Flags & MdxNodeFlags.ModelSpace) != 0;
                Matrix4x4 emitterMat = modelSpace ? GetNodeMatrix(def.Node.ObjectId, nodeWorldMatrices) : Matrix4x4.Identity;
                float modelScale = modelSpace ? ExtractMatrixScale(in emitterMat) : 1f;
                float maxScale = MathF.Max(MathF.Abs(def.Scale0), MathF.Max(MathF.Abs(def.Scale1), MathF.Abs(def.Scale2)));
                for (int i = 0; i < list.Count; i++)
                {
                    var p = list[i];
                    float worldRadius = maxScale * (modelSpace ? modelScale : p.SpawnScale);
                    Vector3 headPos = modelSpace ? Vector3.Transform(p.Position, emitterMat) : p.Position;
                    ExpandPoint(headPos, worldRadius, ref min, ref max, ref any);
                    if (def.EmitsTail)
                    {
                        Vector3 worldVel = modelSpace ? Vector3.TransformNormal(p.Velocity, emitterMat) : p.Velocity;
                        ExpandPoint(headPos - worldVel * def.TailLength, worldRadius, ref min, ref max, ref any);
                    }
                }
            }
            for (int r = 0; r < ribbStates.Length; r++)
            {
                var st = ribbStates[r];
                var segs = st.Segments;
                if (segs.Count < 2 && !(segs.Count == 1 && st.HasLiveHead)) continue;
                for (int i = 0; i < segs.Count; i++)
                {
                    ExpandPoint(segs[i].Top, 0f, ref min, ref max, ref any);
                    ExpandPoint(segs[i].Bottom, 0f, ref min, ref max, ref any);
                }
                if (st.HasLiveHead)
                {
                    ExpandPoint(st.LiveTop, 0f, ref min, ref max, ref any);
                    ExpandPoint(st.LiveBottom, 0f, ref min, ref max, ref any);
                }
            }
        }

        static void EvaluateParticleSegment(
            MdxParticleEmitter2 def, float normAge, out bool firstHalf, out float segT, out float scale, out Vector3 rgb, out float alpha)
        {
            float g = Math.Clamp(normAge, 0f, 1f), mid = def.Time;
            if (mid <= 1e-6f) { firstHalf = false; segT = g; }
            else if (mid >= 1f - 1e-6f) { firstHalf = true; segT = g; }
            else if (g < mid) { firstHalf = true; segT = g / mid; }
            else { firstHalf = false; segT = (g - mid) / (1f - mid); }

            if (firstHalf)
            {
                scale = def.Scale0 + (def.Scale1 - def.Scale0) * segT;
                rgb = Vector3.Lerp(def.SegColor0, def.SegColor1, segT);
                alpha = (def.Alpha0 + (def.Alpha1 - def.Alpha0) * segT) * (1f / 255f);
            }
            else
            {
                scale = def.Scale1 + (def.Scale2 - def.Scale1) * segT;
                rgb = Vector3.Lerp(def.SegColor1, def.SegColor2, segT);
                alpha = (def.Alpha1 + (def.Alpha2 - def.Alpha1) * segT) * (1f / 255f);
            }
        }

        static void ComputeFlipbookUv(in MdxUvAnim anim, float segT, int cols, int rows, out float u0, out float v0, out float u1, out float v1)
        {
            int repeat = Math.Max(1, anim.Repeat);
            float t = repeat > 1 && segT < 1f ? (segT * repeat) % 1f : segT;
            int span = anim.End - anim.Start;
            int stepCount = Math.Abs(span) + 1;
            int idx = t >= 1f ? stepCount - 1 : (int)MathF.Floor(Math.Max(0f, t) * stepCount);
            int rawCell = anim.Start + (span >= 0 ? idx : -idx);
            int cell = Math.Clamp(rawCell, 0, Math.Max(0, cols * rows - 1));
            float cw = 1f / cols, ch = 1f / rows;
            u0 = (cell % cols) * cw; u1 = u0 + cw;
            v0 = (cell / cols) * ch; v1 = v0 + ch;
        }

        static void EmitQuad(
            ref Wc3Vertex[] vertices, ref int dst, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
            Vector3 normal, float u0, float v0, float u1, float v1, Vector4 color) =>
            EmitQuadUv(ref vertices, ref dst, p0, p1, p2, p3, normal,
                new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v0), new Vector2(u1, v1), color);

        static void EmitQuadUv(
            ref Wc3Vertex[] vertices, ref int dst, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
            Vector3 normal, Vector2 uvTL, Vector2 uvBL, Vector2 uvTR, Vector2 uvBR, Vector4 color)
        {
            var vTL = new Wc3Vertex { Position = p0, Normal = normal, Uv = uvTL, Color = color };
            var vBL = new Wc3Vertex { Position = p1, Normal = normal, Uv = uvBL, Color = color };
            var vTR = new Wc3Vertex { Position = p2, Normal = normal, Uv = uvTR, Color = color };
            var vBR = new Wc3Vertex { Position = p3, Normal = normal, Uv = uvBR, Color = color };
            // Reversed winding (0, 2, 1) and (2, 3, 1) for Unity reflection (x, z, y).
            vertices[dst++] = vTL; vertices[dst++] = vTR; vertices[dst++] = vBL;
            vertices[dst++] = vTR; vertices[dst++] = vBR; vertices[dst++] = vBL;
        }

        static void NormalizeXy(float x, float y, float fbX, float fbY, out float ux, out float uy)
        {
            float lenSq = x * x + y * y;
            if (lenSq > 1e-12f) { float inv = 1f / MathF.Sqrt(lenSq); ux = x * inv; uy = y * inv; }
            else { ux = fbX; uy = fbY; }
        }

        static void SortParticlesBackToFront(List<LiveParticle> list, int count, bool modelSpace, in Matrix4x4 emitterMat, Vector3 camPos)
        {
            if (scratchSortOrder == null || scratchSortOrder.Length < count)
            {
                int cap = Math.Max(count, 128);
                scratchSortOrder = new int[cap];
                scratchSortDist = new float[cap];
            }
            for (int i = 0; i < count; i++)
            {
                scratchSortOrder[i] = i;
                Vector3 wp = modelSpace ? Vector3.Transform(list[i].Position, emitterMat) : list[i].Position;
                scratchSortDist[i] = Vector3.DistanceSquared(wp, camPos);
            }
            for (int i = 1; i < count; i++)
            {
                int keyIdx = scratchSortOrder[i];
                float keyDist = scratchSortDist[keyIdx];
                int j = i - 1;
                while (j >= 0 && scratchSortDist[scratchSortOrder[j]] < keyDist)
                {
                    scratchSortOrder[j + 1] = scratchSortOrder[j];
                    j--;
                }
                scratchSortOrder[j + 1] = keyIdx;
            }
        }

        Matrix4x4 GetNodeMatrix(int objectId, Matrix4x4[] nodeMats)
        {
            var nodes = Definition.NodesById;
            return (uint)objectId < (uint)nodes.Length && nodes[objectId] != null && (uint)objectId < (uint)nodeMats.Length
                ? nodeMats[objectId]
                : instanceMatrix;
        }

        static float ExtractMatrixScale(in Matrix4x4 m) =>
            (new Vector3(m.M11, m.M12, m.M13).Length() + new Vector3(m.M21, m.M22, m.M23).Length() + new Vector3(m.M31, m.M32, m.M33).Length()) * (1f / 3f);
    }
}
