using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Vfx
{
    public sealed partial class MdxInstance
    {
        const float DefaultRibbonMaxJumpDistance = 320f;

        [ThreadStatic] static ulong[] scratchSortKeys;
        [ThreadStatic] static Vector3[] scratchSortWorldPos;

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

        sealed class Pre2State
        {
            public readonly List<LiveParticle> Particles = new List<LiveParticle>();
            public float EmissionAccum;
        }

        Pre2State[] pre2States;
        Wc3RibbonStrip[] ribbStrips;

        /// <summary>Coordinate-space unit conversion factor (e.g. Wc3UnitScale = 0.65f); scales everything uniformly including PRE2 HEAD quads.</summary>
        public float UnitScale
        {
            get => unitScale;
            set
            {
                if (unitScale == value) return;
                unitScale = value;
                MarkTransformDirty();
            }
        }

        /// <summary>Breaks all active MDX ribbon strips without bridging across a teleport or blink.</summary>
        public void BreakRibbons()
        {
            if (ribbStrips == null) return;
            var ribbDefs = Definition.RibbonEmitters;
            for (int r = 0; r < ribbStrips.Length; r++)
                ribbStrips[r].BreakStrip(0f, ribbDefs[r].LifeSpan, commitLiveHead: false);
        }

        void InitEmitters()
        {
            pre2States = Definition.ParticleEmitters2.Length > 0 ? new Pre2State[Definition.ParticleEmitters2.Length] : Array.Empty<Pre2State>();
            for (int i = 0; i < pre2States.Length; i++) pre2States[i] = new Pre2State();
            ribbStrips = Definition.RibbonEmitters.Length > 0 ? new Wc3RibbonStrip[Definition.RibbonEmitters.Length] : Array.Empty<Wc3RibbonStrip>();
            for (int i = 0; i < ribbStrips.Length; i++) ribbStrips[i] = new Wc3RibbonStrip();
        }

        void ResetEmitters()
        {
            for (int i = 0; i < pre2States.Length; i++) { pre2States[i].Particles.Clear(); pre2States[i].EmissionAccum = 0f; }
            for (int i = 0; i < ribbStrips.Length; i++) ribbStrips[i].Reset();
        }

        void RefreshLiveRibbonHeads() => RefreshLiveRibbonHeads(nodeWorldMatrices);

        void RefreshLiveRibbonHeads(Matrix4x4[] nodeMats)
        {
            if (ribbStrips == null) return;
            var ribbDefs = Definition.RibbonEmitters;
            for (int r = 0; r < ribbStrips.Length; r++)
            {
                var strip = ribbStrips[r];
                if (!strip.HasLiveHead) continue;
                var def = ribbDefs[r];
                ComputeRibbonEdge(def, nodeMats, out var bottom, out var top, out _);
                strip.RefreshLiveHead(bottom, top);
            }
        }

        void ComputeRibbonEdge(MdxRibbonEmitter def, Matrix4x4[] nodeMats, out Vector3 bottom, out Vector3 top, out float spawnScale)
        {
            Matrix4x4 emitterMat = GetNodeMatrix(def.Node.ObjectId, nodeMats);
            float above = EvalFloat(def.HeightAboveTrack, def.HeightAbove);
            float below = EvalFloat(def.HeightBelowTrack, def.HeightBelow);
            Vector3 pivot = def.Node.PivotPoint;
            bottom = Vector3.Transform(new Vector3(pivot.X, pivot.Y - below, pivot.Z), emitterMat);
            top = Vector3.Transform(new Vector3(pivot.X, pivot.Y + above, pivot.Z), emitterMat);
            spawnScale = ExtractMatrixScale(GetNodeModelMatrix(def.Node.ObjectId, nodeModelMatrices)) * (scale * unitScale);
        }

        int CountLiveEmitterItems()
        {
            int total = 0;
            for (int i = 0; i < pre2States.Length; i++) total += pre2States[i].Particles.Count;
            for (int i = 0; i < ribbStrips.Length; i++) total += ribbStrips[i].CountLiveQuads();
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
            for (int r = 0; r < ribbStrips.Length; r++)
                ribbStrips[r].AgeSegments(dt, ribbDefs[r].LifeSpan, ribbDefs[r].Gravity);
        }

        void EmitNewParticlesAndRibbons(
            bool wasDoneBeforeStep, bool firstStepOfSeq, int prevSeq, float prevFrame, bool seqWrappedOrChanged, float activeDt)
        {
            bool canEmit = !wasDoneBeforeStep && activeDt > 0f && (!InEndCap
                || (Definition.DeathSequenceIndex >= 0 && ActiveSequenceIndex == Definition.DeathSequenceIndex)
                || ((uint)ActiveSequenceIndex < (uint)Definition.Sequences.Count && Definition.Sequences[ActiveSequenceIndex].NonLooping));

            var pre2Defs = Definition.ParticleEmitters2;
            if (!SuppressParticles)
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
                    float rate = EvalFloatForStep(def.EmissionRateTrack, prevSeq, prevFrame, def.EmissionRate);
                    if (rate > 0f) st.EmissionAccum += rate * activeDt;
                }

                if (st.EmissionAccum >= 1f)
                {
                    int toSpawn = (int)MathF.Floor(st.EmissionAccum);
                    st.EmissionAccum -= toSpawn;
                    int room = 4096 - st.Particles.Count;
                    int count = Math.Min(toSpawn, room);
                    if (count > 0) SpawnParticles(def, st.Particles, in emitterMat, count);
                }
            }

            var ribbDefs = Definition.RibbonEmitters;
            for (int r = 0; r < ribbDefs.Length; r++)
            {
                var def = ribbDefs[r];
                var strip = ribbStrips[r];
                bool emit = canEmit
                    && EvalFloatForStep(def.VisibilityTrack, prevSeq, prevFrame, 1f) > 0f
                    && (def.AlphaTrack == null || EvalFloatForStep(def.AlphaTrack, prevSeq, prevFrame, 0f) > 0f);
                Vector3 currBottom = Vector3.Zero, currTop = Vector3.Zero;
                float spawnScale = 1f;
                if (emit && def.LifeSpan > 1e-6f && def.EmissionRate > 0)
                    ComputeRibbonEdge(def, nodeWorldMatrices, out currBottom, out currTop, out spawnScale);
                strip.Emit(activeDt, currBottom, currTop, emit, def.LifeSpan, def.EmissionRate,
                    def.Gravity, spawnScale, DefaultRibbonMaxJumpDistance, captureFastSwing: false);
            }
        }

        float EvalFloatForStep(MdxTrack<float> track, int prevSeq, float prevFrame, float fallback)
        {
            float curr = EvalFloat(track, fallback);
            if (curr > 0f || track == null) return curr;
            if ((uint)track.GlobalSeqId < (uint)Definition.GlobalSequences.Count)
            {
                int gid = track.GlobalSeqId;
                if (MdxTrackEvaluator.TryEvalFloatAt(track, prevGlobalSeqFrames[gid], 0, Definition.GlobalSequences[gid], out float prevG, isGlobal: true))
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
                    else if (MdxTrackEvaluator.TryEvalFloatAt(def.VisibilityTrack, kf, seqStart, seqEnd, out float vAtKey, isGlobal: rateGid >= 0))
                        vis = vAtKey;
                }
                if (vis > 0f) st.EmissionAccum += keys[i].Value;
            }
        }

        void SpawnParticles(MdxParticleEmitter2 def, List<LiveParticle> into, in Matrix4x4 emitterMat, int count)
        {
            float length = EvalFloat(def.LengthTrack, def.Length) * 0.5f;
            float width = EvalFloat(def.WidthTrack, def.Width) * 0.5f;
            float baseSpeed = EvalFloat(def.SpeedTrack, def.Speed);
            float variation = EvalFloat(def.VariationTrack, def.Variation);
            float latRad = EvalFloat(def.LatitudeTrack, def.Latitude) * (MathF.PI / 180f);
            float gravity = EvalFloat(def.GravityTrack, def.Gravity);

            Vector3 p = def.Node.PivotPoint;
            bool lineEmitter = (def.Node.Flags & MdxNodeFlags.LineEmitter) != 0;
            bool modelSpace = ForceModelSpace || (def.Node.Flags & MdxNodeFlags.ModelSpace) != 0;
            Vector3 nodeScale = GetNodeModelScale(def.Node.ObjectId, nodeModelScales);
            float instScale = scale * unitScale;
            float tailSpawnScale = MathF.Abs(nodeScale.X) * instScale;
            float worldGravity = modelSpace ? gravity : gravity * MathF.Abs(nodeScale.Z) * instScale;
            float ux = 1f, uy = 0f;
            if (!modelSpace) NormalizeXy(emitterMat.M11, emitterMat.M12, 1f, 0f, out ux, out uy);

            int needed = into.Count + count;
            if (into.Capacity < needed) into.Capacity = Math.Max(needed, Math.Max(into.Capacity * 2, 16));

            for (int i = 0; i < count; i++)
            {
                float speed = variation > 0f ? baseSpeed * (1f + random.Between(-variation, variation)) : baseSpeed;
                var localPos = new Vector3(
                    p.X + (length != 0f ? random.Between(-length, length) : 0f),
                    p.Y + (width != 0f ? random.Between(-width, width) : 0f),
                    p.Z);

                // War3.exe / mdx-m3-viewer: Rz(pi/2) * Ry(a) * (lineEmitter ? I : Rx(b)) * (0, 0, 1), a, b ~ Uniform(-lat, +lat).
                Vector3 localVel;
                float a = latRad != 0f ? random.Between(-latRad, latRad) : 0f;
                if (lineEmitter)
                {
                    localVel = new Vector3(0f, speed * MathF.Sin(a), speed * MathF.Cos(a));
                }
                else
                {
                    float b = latRad != 0f ? random.Between(-latRad, latRad) : 0f;
                    float cosB = MathF.Cos(b);
                    localVel = new Vector3(speed * MathF.Sin(b), speed * MathF.Sin(a) * cosB, speed * MathF.Cos(a) * cosB);
                }

                if (modelSpace)
                {
                    // ModelSpace particles integrate in unscaled local node space; Fill() transforms p.Position by emitterMat (nodeScale * scale * unitScale) once.
                    into.Add(new LiveParticle
                    {
                        Position = localPos, Velocity = localVel, Gravity = gravity,
                        MaxLife = def.LifeSpan, SpawnScale = tailSpawnScale, SpawnUx = 1f, SpawnUy = 0f,
                    });
                }
                else
                {
                    into.Add(new LiveParticle
                    {
                        Position = Vector3.Transform(localPos, emitterMat),
                        Velocity = Vector3.TransformNormal(localVel, emitterMat),
                        Gravity = worldGravity,
                        MaxLife = def.LifeSpan,
                        SpawnScale = tailSpawnScale,
                        SpawnUx = ux,
                        SpawnUy = uy,
                    });
                }
            }
        }

        void FillParticleEmitters(
            in RenderView camera, Vector3 negCamForward, Vector3 camRight, Vector3 camUp,
            Matrix4x4[] nodeMats, float effectAlpha, ref Wc3Vertex[] vertices, ref int vertexCount,
            List<Wc3DrawCommand> draws, int firstDrawIndex, bool indexedQuads)
        {
            if (SuppressParticles) return;
            var pre2Defs = Definition.ParticleEmitters2;
            var textures = Definition.Textures;
            int vertsPerQuad = indexedQuads ? 4 : 6;

            for (int e = 0; e < pre2Defs.Length; e++)
            {
                var particles = pre2States[e].Particles;
                if (particles.Count == 0) continue;
                var def = pre2Defs[e];
                if ((uint)def.TextureId >= (uint)textures.Count) continue;
                var tex = textures[def.TextureId];
                if (string.IsNullOrEmpty(tex.NormalizedStem)) continue;

                MdxFilterMode filterMode = MdxDefinition.MapPre2FilterMode(def.FilterMode);
                MdxShadingFlags shading = MdxDefinition.MapPre2Shading(def.Node.Flags);

                bool modelSpace = ForceModelSpace || (def.Node.Flags & MdxNodeFlags.ModelSpace) != 0;
                Matrix4x4 emitterMat = modelSpace ? GetNodeMatrix(def.Node.ObjectId, nodeMats) : Matrix4x4.Identity;

                int count = particles.Count;
                bool sortFarZ = (def.Node.Flags & MdxNodeFlags.SortPrimsFarZ) != 0
                    && (filterMode == MdxFilterMode.Blend || filterMode == MdxFilterMode.AlphaKey || filterMode == MdxFilterMode.Modulate2x)
                    && count > 1;
                if (sortFarZ) SortParticlesBackToFront(particles, count, modelSpace, in emitterMat, camera.Location);

                int vertsPerParticle = (def.EmitsHead && def.EmitsTail ? 2 : 1) * vertsPerQuad;
                EnsureVertexCapacity(ref vertices, vertexCount + count * vertsPerParticle);
                int startVert = vertexCount, dst = startVert;
                int cols = Math.Max(1, def.Columns), rows = Math.Max(1, def.Rows);
                bool xyQuad = (def.Node.Flags & MdxNodeFlags.XYQuad) != 0;
                bool isModulate = filterMode == MdxFilterMode.Modulate || filterMode == MdxFilterMode.Modulate2x;

                Vector3 modelEx = Vector3.UnitX, modelEy = Vector3.UnitY, modelNrm = Vector3.UnitZ;
                if (xyQuad && modelSpace && def.EmitsHead)
                {
                    modelEx = PMath.SafeNormalize(new Vector3(emitterMat.M11, emitterMat.M12, emitterMat.M13), Vector3.UnitX);
                    modelEy = PMath.SafeNormalize(new Vector3(emitterMat.M21, emitterMat.M22, emitterMat.M23), Vector3.UnitY);
                    modelNrm = PMath.SafeNormalize(Vector3.Cross(modelEx, modelEy), Vector3.UnitZ);
                }

                for (int idx = 0; idx < count; idx++)
                {
                    int pIdx = sortFarZ ? (int)(uint)scratchSortKeys[idx] : idx;
                    var p = particles[pIdx];
                    EvaluateParticleSegment(def, p.Age / p.MaxLife, out bool firstHalf, out float segT, out float pScale, out Vector3 rgb, out float pAlpha);
                    float finalAlpha = (isModulate ? 1f : pAlpha) * Tint.W * effectAlpha;
                    if (finalAlpha <= 0.0005f) continue;

                    var vColor = new Vector4(rgb.X * Tint.X, rgb.Y * Tint.Y, rgb.Z * Tint.Z, Math.Clamp(finalAlpha, 0f, 1f));
                    Vector3 worldPos = modelSpace
                        ? (sortFarZ ? scratchSortWorldPos[pIdx] : Vector3.Transform(p.Position, emitterMat))
                        : p.Position;
                    Vector3 worldVel = modelSpace ? Vector3.TransformNormal(p.Velocity, emitterMat) : p.Velocity;

                    if (def.EmitsHead)
                    {
                        // HEAD quad size uses unscaled segment scale in WC3 world units (pScale * unitScale), independent of SetUnitScale / KGSC.
                        float headScale = pScale * unitScale;
                        ComputeFlipbookUv(firstHalf ? def.LifeSpanUvAnim : def.DecayUvAnim, segT, cols, rows, out float u0, out float v0, out float u1, out float v1);
                        if (xyQuad)
                        {
                            if (modelSpace)
                            {
                                NormalizeXy(p.Velocity.X, p.Velocity.Y, 1f, 0f, out float ux, out float uy);
                                float c = ux * headScale, s = uy * headScale;
                                Vector3 dx = modelEx * c + modelEy * s, dy = -modelEx * s + modelEy * c;
                                EmitQuad(ref vertices, ref dst,
                                    worldPos + dx + dy, worldPos - dx + dy, worldPos + dx - dy, worldPos - dx - dy,
                                    modelNrm, u0, v0, u1, v1, vColor, indexedQuads);
                            }
                            else
                            {
                                NormalizeXy(worldVel.X, worldVel.Y, p.SpawnUx, p.SpawnUy, out float ux, out float uy);
                                float c = ux * headScale, s = uy * headScale;
                                EmitQuad(ref vertices, ref dst,
                                    worldPos + new Vector3(c - s, s + c, 0f), worldPos + new Vector3(-c - s, -s + c, 0f),
                                    worldPos + new Vector3(c + s, s - c, 0f), worldPos + new Vector3(-c + s, -s - c, 0f),
                                    Vector3.UnitZ, u0, v0, u1, v1, vColor, indexedQuads);
                            }
                        }
                        else
                        {
                            Vector3 r = camRight * headScale, u = camUp * headScale;
                            EmitQuad(ref vertices, ref dst, worldPos - r + u, worldPos - r - u, worldPos + r + u, worldPos + r - u,
                                negCamForward, u0, v0, u1, v1, vColor, indexedQuads);
                        }
                    }

                    if (def.EmitsTail)
                    {
                        // War3.exe / war3-model: normal = cross(u_cameraZ, normalize(end - start)) (unnormalized, foreshortening
                        // tails moving along the view ray); tailDir x negCamForward keeps clockwise front-face winding in Unity.
                        float tailScale = pScale * p.SpawnScale;
                        ComputeFlipbookUv(firstHalf ? def.TailUvAnim : def.TailDecayUvAnim, segT, cols, rows, out float u0, out float v0, out float u1, out float v1);
                        Vector3 tailOffset = -worldVel * def.TailLength;
                        Vector3 tailDir = PMath.SafeNormalize(-tailOffset, Vector3.Zero);
                        Vector3 side = Vector3.Cross(tailDir, negCamForward) * tailScale;
                        EmitQuad(ref vertices, ref dst, worldPos + side, worldPos - side, worldPos + side + tailOffset, worldPos - side + tailOffset,
                            negCamForward, u0, v0, u1, v1, vColor, indexedQuads);
                    }
                }

                vertexCount = dst;
                AppendDraw(draws, firstDrawIndex, new Wc3DrawCommand
                {
                    TexturePath = tex.NormalizedStem, TextureFlags = tex.Flags, FilterMode = filterMode,
                    Shading = shading, IsEmitter = true, IsIndexedQuads = indexedQuads,
                    PriorityPlane = def.PriorityPlane, VertexStart = startVert, VertexCount = dst - startVert,
                });
            }
        }

        void FillRibbonEmitters(Matrix4x4[] nodeMats, float effectAlpha, ref Wc3Vertex[] vertices, ref int vertexCount, List<Wc3DrawCommand> draws, int firstDrawIndex, bool indexedQuads)
        {
            var ribbDefs = Definition.RibbonEmitters;
            var materials = Definition.Materials;
            var textures = Definition.Textures;
            if (Definition.HasBillboardedNodes && !ReferenceEquals(nodeMats, nodeWorldMatrices))
                RefreshLiveRibbonHeads(nodeMats);

            for (int r = 0; r < ribbDefs.Length; r++)
            {
                var strip = ribbStrips[r];
                var def = ribbDefs[r];
                if ((uint)def.MaterialId >= (uint)materials.Length || !strip.HasRenderableQuads(def.LifeSpan)) continue;

                float ribbAlpha = def.AlphaTrack != null ? EvalFloat(def.AlphaTrack, 0f) : def.Alpha;
                Vector3 ribbColor = TryEvalVec3(def.ColorTrack, out var animCol) ? animCol : def.Color;
                int cols = Math.Max(1, def.Columns), rows = Math.Max(1, def.Rows);
                int slot = Math.Clamp(EvalInt(def.TextureSlotTrack, def.TextureSlot), 0, cols * rows - 1);
                float cellW = 1f / cols, cellH = 1f / rows;
                float uBase = (slot % cols) * cellW, v0 = (slot / cols) * cellH, v1 = v0 + cellH;
                var mat = materials[def.MaterialId];
                var rgb = new Vector3(ribbColor.X * Tint.X, ribbColor.Y * Tint.Y, ribbColor.Z * Tint.Z);

                for (int lIdx = 0; lIdx < mat.Layers.Length; lIdx++)
                {
                    var layer = mat.Layers[lIdx];
                    bool isModulate = layer.FilterMode == MdxFilterMode.Modulate || layer.FilterMode == MdxFilterMode.Modulate2x;
                    float layerAlpha = layer.AlphaTrack != null ? EvalFloat(layer.AlphaTrack, layer.Alpha) : layer.Alpha;
                    if (layerAlpha <= 0.001f) continue;
                    float alpha = (isModulate ? 1f : ribbAlpha * layerAlpha) * Tint.W * effectAlpha;
                    if (alpha <= 0.001f) continue;

                    int texId = layer.TextureIdTrack != null ? EvalInt(layer.TextureIdTrack, layer.TextureId) : layer.TextureId;
                    if ((uint)texId >= (uint)textures.Count) continue;
                    var tex = textures[texId];
                    if (string.IsNullOrEmpty(tex.NormalizedStem)) continue;

                    bool hasUvAnim = TryBuildUvTransform(layer.TVertexAnimId, out var uvMat);
                    int startVert = vertexCount;
                    int emitted = strip.FillGeometry(
                        def.LifeSpan, uBase, cellW, v0, v1, rgb, Math.Clamp(alpha, 0f, 1f),
                        useCurvedArcs: false,
                        hasUvAnim, in uvMat, ref vertices, ref vertexCount, indexedQuads);
                    if (emitted <= 0) continue;

                    AppendDraw(draws, firstDrawIndex, new Wc3DrawCommand
                    {
                        TexturePath = tex.NormalizedStem, TextureFlags = tex.Flags, FilterMode = layer.FilterMode,
                        Shading = layer.Shading | MdxShadingFlags.TwoSided, IsEmitter = true, IsIndexedQuads = indexedQuads,
                        PriorityPlane = mat.PriorityPlane, VertexStart = startVert, VertexCount = emitted,
                    });
                }
            }
        }

        void ExpandEmitterBounds(ref Vector3 min, ref Vector3 max, ref bool any)
        {
            var pre2Defs = Definition.ParticleEmitters2;
            if (!SuppressParticles)
            for (int e = 0; e < pre2Defs.Length; e++)
            {
                var list = pre2States[e].Particles;
                if (list.Count == 0) continue;
                var def = pre2Defs[e];
                bool modelSpace = ForceModelSpace || (def.Node.Flags & MdxNodeFlags.ModelSpace) != 0;
                Matrix4x4 emitterMat = modelSpace ? GetNodeMatrix(def.Node.ObjectId, nodeWorldMatrices) : Matrix4x4.Identity;
                float maxScale = MathF.Max(MathF.Abs(def.Scale0), MathF.Max(MathF.Abs(def.Scale1), MathF.Abs(def.Scale2)));
                float headRadius = maxScale * MathF.Abs(unitScale);
                for (int i = 0; i < list.Count; i++)
                {
                    var p = list[i];
                    Vector3 headPos = modelSpace ? Vector3.Transform(p.Position, emitterMat) : p.Position;
                    if (def.EmitsHead) ExpandPoint(headPos, headRadius, ref min, ref max, ref any);
                    if (def.EmitsTail)
                    {
                        float tailRadius = maxScale * MathF.Abs(p.SpawnScale);
                        ExpandPoint(headPos, tailRadius, ref min, ref max, ref any);
                        Vector3 worldVel = modelSpace ? Vector3.TransformNormal(p.Velocity, emitterMat) : p.Velocity;
                        ExpandPoint(headPos - worldVel * def.TailLength, tailRadius, ref min, ref max, ref any);
                    }
                }
            }
            for (int r = 0; r < ribbStrips.Length; r++)
                ribbStrips[r].ExpandBounds(ref min, ref max, ref any);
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
            Vector3 normal, float u0, float v0, float u1, float v1, Vector4 color, bool indexedQuads) =>
            EmitQuadUv(ref vertices, ref dst, p0, p1, p2, p3, normal,
                new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v0), new Vector2(u1, v1), color, indexedQuads);

        static void EmitQuadUv(
            ref Wc3Vertex[] vertices, ref int dst, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
            Vector3 normal, Vector2 uvTL, Vector2 uvBL, Vector2 uvTR, Vector2 uvBR, Vector4 color, bool indexedQuads)
        {
            var vTL = new Wc3Vertex { Position = p0, Normal = normal, Uv = uvTL, Color = color };
            var vBL = new Wc3Vertex { Position = p1, Normal = normal, Uv = uvBL, Color = color };
            var vTR = new Wc3Vertex { Position = p2, Normal = normal, Uv = uvTR, Color = color };
            var vBR = new Wc3Vertex { Position = p3, Normal = normal, Uv = uvBR, Color = color };
            if (indexedQuads)
            {
                // Indexed quad order [TL, TR, BL, BR] pairs with quadIndexBuffer (0,1,2, 2,1,3).
                vertices[dst++] = vTL; vertices[dst++] = vTR; vertices[dst++] = vBL; vertices[dst++] = vBR;
                return;
            }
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
            if (scratchSortKeys == null || scratchSortKeys.Length < count)
            {
                int cap = Math.Max(count, 128);
                scratchSortKeys = new ulong[cap];
                scratchSortWorldPos = new Vector3[cap];
            }
            var keys = scratchSortKeys;
            var worldPositions = scratchSortWorldPos;
            float cx = camPos.X, cy = camPos.Y, cz = camPos.Z;
            for (int i = 0; i < count; i++)
            {
                Vector3 wp = modelSpace ? Vector3.Transform(list[i].Position, emitterMat) : list[i].Position;
                if (modelSpace) worldPositions[i] = wp;
                float dx = wp.X - cx, dy = wp.Y - cy, dz = wp.Z - cz;
                float d = dx * dx + dy * dy + dz * dz;
                if (!(d >= 0f)) d = 0f;
                keys[i] = ((ulong)~(uint)BitConverter.SingleToInt32Bits(d) << 32) | (uint)i;
            }
            Array.Sort(keys, 0, count);
        }

        Matrix4x4 GetNodeMatrix(int objectId, Matrix4x4[] nodeMats)
        {
            var nodes = Definition.NodesById;
            return (uint)objectId < (uint)nodes.Length && nodes[objectId] != null && (uint)objectId < (uint)nodeMats.Length
                ? nodeMats[objectId]
                : instanceMatrix;
        }

        Vector3 GetNodeModelScale(int objectId, Vector3[] modelScales)
        {
            var nodes = Definition.NodesById;
            return (uint)objectId < (uint)nodes.Length && nodes[objectId] != null && (uint)objectId < (uint)modelScales.Length
                ? modelScales[objectId]
                : Vector3.One;
        }

        Matrix4x4 GetNodeModelMatrix(int objectId, Matrix4x4[] modelMats)
        {
            var nodes = Definition.NodesById;
            return (uint)objectId < (uint)nodes.Length && nodes[objectId] != null && (uint)objectId < (uint)modelMats.Length
                ? modelMats[objectId]
                : Matrix4x4.Identity;
        }

        static float ExtractMatrixScale(in Matrix4x4 m) =>
            (new Vector3(m.M11, m.M12, m.M13).Length() + new Vector3(m.M21, m.M22, m.M23).Length() + new Vector3(m.M31, m.M32, m.M33).Length()) * (1f / 3f);
    }
}
