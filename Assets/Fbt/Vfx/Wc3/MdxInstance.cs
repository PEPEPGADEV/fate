using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Vfx
{
    public sealed partial class MdxInstance
    {
        const MdxNodeFlags BillboardMask = MdxNodeFlags.Billboarded | MdxNodeFlags.BillboardedLockX
            | MdxNodeFlags.BillboardedLockY | MdxNodeFlags.BillboardedLockZ;

        readonly struct NormalMatrix3x3
        {
            public readonly Vector3 R0, R1, R2;
            public NormalMatrix3x3(in Matrix4x4 m)
            {
                var a0 = new Vector3(m.M11, m.M12, m.M13);
                var a1 = new Vector3(m.M21, m.M22, m.M23);
                var a2 = new Vector3(m.M31, m.M32, m.M33);
                var c0 = Vector3.Cross(a1, a2);
                var c1 = Vector3.Cross(a2, a0);
                var c2 = Vector3.Cross(a0, a1);
                float det = Vector3.Dot(a0, c0);
                if (MathF.Abs(det) <= 1e-12f)
                {
                    R0 = a0; R1 = a1; R2 = a2;
                }
                else
                {
                    float invDet = 1f / det;
                    R0 = c0 * invDet; R1 = c1 * invDet; R2 = c2 * invDet;
                }
            }
            public Vector3 Transform(Vector3 n) => R0 * n.X + R1 * n.Y + R2 * n.Z;
        }

        [ThreadStatic] static Matrix4x4[] scratchNodeMatrices;
        [ThreadStatic] static Matrix4x4[] scratchModelMatrices;
        [ThreadStatic] static Vector3[] scratchNodeScales;
        [ThreadStatic] static Matrix4x4[] scratchNodeRotations;
        [ThreadStatic] static Vector3[] scratchPositions;
        [ThreadStatic] static Vector3[] scratchNormals;
        [ThreadStatic] static NormalMatrix3x3[] scratchNodeNormMats;
        [ThreadStatic] static int[] scratchNodeNormGen;
        [ThreadStatic] static int nodeNormGen;

        readonly ParticleRandom random;
        readonly float[] globalSeqFrames;
        readonly float[] prevGlobalSeqFrames;
        readonly int[] globalSeqWrapCounts;
        readonly Matrix4x4[] nodeModelMatrices;
        readonly Vector3[] nodeModelScales;
        readonly Matrix4x4[] nodeModelRotations;
        readonly Matrix4x4[] nodeWorldMatrices;

        ControlPoint controlPoint;
        Matrix4x4 instanceMatrix;
        Matrix4x4 instanceRot = Matrix4x4.Identity;
        Matrix4x4 invInstanceRot = Matrix4x4.Identity;
        float scale = 1f, unitScale = 1f;
        bool sequenceDone;
        bool seqStepStarted;
        bool stoppedLoopingWithoutDeath;
        bool instanceMatrixDirty;
        bool nodesDirty;
        bool boundsDirty;
        bool hasLastCamera;
        bool nodesEvaluatedWithCamera;
        Vector3 lastNegCamForward;
        Vector3 lastCamRight;
        Vector3 lastCamUp;
        Vector3 evalNegCamForward;
        Vector3 evalCamRight;
        Vector3 evalCamUp;
        Vector3 boundsMin;
        Vector3 boundsMax;
        bool hasBounds;

        public MdxDefinition Definition { get; }
        public float Age { get; private set; }
        public bool InEndCap { get; private set; }
        public bool IsFinished { get; private set; }
        public int ActiveSequenceIndex { get; private set; }
        public string ActiveSequenceName =>
            (uint)ActiveSequenceIndex < (uint)Definition.Sequences.Count
                ? Definition.Sequences[ActiveSequenceIndex].Name : string.Empty;
        public float ActiveFrame { get; private set; }

        public float Scale
        {
            get => scale;
            set
            {
                if (scale == value) return;
                scale = value;
                MarkTransformDirty();
            }
        }

        public Vector4 Tint { get; set; } = Vector4.One;
        public float HueShift { get; set; }
        public bool ForceModelSpace { get; set; }
        /// <summary>When true, suppresses PRE2 particle emission while keeping geosets and ribbons intact.</summary>
        public bool SuppressParticles { get; set; }
        public Vector3 BoundsMin { get { EnsureBounds(); return boundsMin; } }
        public Vector3 BoundsMax { get { EnsureBounds(); return boundsMax; } }
        public bool HasBounds { get { EnsureBounds(); return hasBounds; } }
        public int LiveParticleCount => CountLiveEmitterItems();

        public MdxInstance(MdxDefinition definition, int seed)
        {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            random = new ParticleRandom(seed);
            int glbsCount = definition.GlobalSequences.Count;
            globalSeqFrames = glbsCount > 0 ? new float[glbsCount] : Array.Empty<float>();
            prevGlobalSeqFrames = glbsCount > 0 ? new float[glbsCount] : Array.Empty<float>();
            globalSeqWrapCounts = glbsCount > 0 ? new int[glbsCount] : Array.Empty<int>();
            int nodeSlots = definition.NodesById.Length;
            nodeModelMatrices = nodeSlots > 0 ? new Matrix4x4[nodeSlots] : Array.Empty<Matrix4x4>();
            nodeModelScales = nodeSlots > 0 ? new Vector3[nodeSlots] : Array.Empty<Vector3>();
            nodeModelRotations = nodeSlots > 0 ? new Matrix4x4[nodeSlots] : Array.Empty<Matrix4x4>();
            nodeWorldMatrices = nodeSlots > 0 ? new Matrix4x4[nodeSlots] : Array.Empty<Matrix4x4>();
            InitEmitters();
            Reset(seed);
        }

        public void Reset(int seed)
        {
            random.Reset(seed);
            Age = 0f;
            InEndCap = IsFinished = sequenceDone = seqStepStarted = stoppedLoopingWithoutDeath = hasLastCamera = nodesEvaluatedWithCamera = false;
            scale = unitScale = 1f;
            Tint = Vector4.One; HueShift = 0f; ForceModelSpace = false; SuppressParticles = false;
            controlPoint = ControlPoint.At(Vector3.Zero);
            instanceMatrixDirty = nodesDirty = boundsDirty = true;

            for (int i = 0; i < globalSeqFrames.Length; i++)
            {
                globalSeqFrames[i] = 0f;
                prevGlobalSeqFrames[i] = 0f;
                globalSeqWrapCounts[i] = 0;
            }
            ResetEmitters();

            int initialSeq = Definition.BirthSequenceIndex >= 0 ? Definition.BirthSequenceIndex
                : Definition.StandSequenceIndex >= 0 ? Definition.StandSequenceIndex
                : Definition.Sequences.Count > 0 ? 0 : -1;

            if (initialSeq >= 0)
            {
                ActiveSequenceIndex = initialSeq;
                ActiveFrame = Definition.Sequences[initialSeq].StartFrame;
            }
            else
            {
                ActiveSequenceIndex = -1;
                ActiveFrame = 0f;
                sequenceDone = Definition.GlobalSequences.Count == 0
                    && Definition.ParticleEmitter2Count == 0
                    && Definition.RibbonEmitterCount == 0
                    && Definition.GeosetCount == 0;
            }
        }

        void MarkTransformDirty()
        {
            instanceMatrixDirty = nodesDirty = boundsDirty = true;
            nodesEvaluatedWithCamera = false;
        }

        void EnsureInstanceMatrix()
        {
            if (!instanceMatrixDirty) return;
            instanceMatrixDirty = false;
            RebuildInstanceMatrix();
        }

        void EnsureNodes()
        {
            if (!nodesDirty && !instanceMatrixDirty) return;
            EnsureInstanceMatrix();
            EvaluateNodes();
        }

        void EnsureBounds()
        {
            if (!boundsDirty && !nodesDirty && !instanceMatrixDirty) return;
            EnsureNodes();
            UpdateBounds();
        }

        public void SetTransform(in ControlPoint cp)
        {
            controlPoint = cp;
            MarkTransformDirty();
        }

        public void SetPosition(Vector3 sourcePosition)
        {
            controlPoint.Position = sourcePosition;
            MarkTransformDirty();
        }

        public void SetTransformDeferred(in ControlPoint cp)
        {
            controlPoint = cp;
            MarkTransformDirty();
        }

        public void SetPositionDeferred(Vector3 sourcePosition)
        {
            controlPoint.Position = sourcePosition;
            MarkTransformDirty();
        }

        public void SetCamera(in RenderView camera)
        {
            BuildCameraBasis(in camera, out var negFwd, out var right, out var up);
            if (hasLastCamera && negFwd == lastNegCamForward && right == lastCamRight && up == lastCamUp)
                return;
            lastNegCamForward = negFwd;
            lastCamRight = right;
            lastCamUp = up;
            hasLastCamera = true;
            if (Definition.HasBillboardedNodes)
            {
                nodesDirty = boundsDirty = true;
                nodesEvaluatedWithCamera = false;
            }
        }

        public void SetSequence(int sequenceIndex)
        {
            stoppedLoopingWithoutDeath = false;
            if ((uint)sequenceIndex < (uint)Definition.Sequences.Count)
            {
                ActiveSequenceIndex = sequenceIndex;
                ActiveFrame = Definition.Sequences[sequenceIndex].StartFrame;
                sequenceDone = seqStepStarted = false;
            }
            else
            {
                ActiveSequenceIndex = -1;
                ActiveFrame = 0f;
                sequenceDone = true;
                seqStepStarted = false;
            }
            nodesDirty = boundsDirty = true;
            nodesEvaluatedWithCamera = false;
        }

        public void EndCap()
        {
            if (InEndCap) return;
            InEndCap = true;

            int deathIdx = Definition.DeathSequenceIndex;
            if (deathIdx >= 0)
            {
                if (ActiveSequenceIndex != deathIdx) SetSequence(deathIdx);
                return;
            }

            if ((uint)ActiveSequenceIndex < (uint)Definition.Sequences.Count)
            {
                if (!Definition.Sequences[ActiveSequenceIndex].NonLooping)
                {
                    sequenceDone = stoppedLoopingWithoutDeath = true;
                    if (LiveParticleCount == 0) IsFinished = true;
                }
            }
            else
            {
                sequenceDone = stoppedLoopingWithoutDeath = true;
                if (LiveParticleCount == 0) IsFinished = true;
            }
        }

        public void Step(float dt)
        {
            if (IsFinished || dt <= 0f) return;

            Age += dt;
            float deltaMs = dt * 1000f;
            StepExistingParticlesAndRibbons(dt);

            bool wasDoneBeforeStep = sequenceDone;
            bool firstStepOfSeq = !seqStepStarted;
            int prevSeq = ActiveSequenceIndex;
            float prevFrame = ActiveFrame;
            float activeEmissionDt = wasDoneBeforeStep ? 0f : dt;
            bool seqWrappedOrChanged = false;

            for (int i = 0; i < globalSeqFrames.Length; i++)
            {
                prevGlobalSeqFrames[i] = globalSeqFrames[i];
                int dur = Definition.GlobalSequences[i];
                if (dur > 0)
                {
                    float next = globalSeqFrames[i] + deltaMs;
                    globalSeqWrapCounts[i] = next >= dur ? (int)(next / dur) : 0;
                    globalSeqFrames[i] = next >= dur ? next % dur : next;
                }
                else { globalSeqWrapCounts[i] = 0; globalSeqFrames[i] = 0f; }
            }

            if (!sequenceDone) seqStepStarted = true;
            if (!sequenceDone && (uint)ActiveSequenceIndex < (uint)Definition.Sequences.Count)
            {
                var seq = Definition.Sequences[ActiveSequenceIndex];
                float nextFrame = ActiveFrame + deltaMs;

                if (nextFrame >= seq.EndFrame)
                {
                    if (ActiveSequenceIndex == Definition.BirthSequenceIndex && !InEndCap && Definition.StandSequenceIndex >= 0)
                    {
                        float overflowMs = nextFrame - seq.EndFrame;
                        ActiveSequenceIndex = Definition.StandSequenceIndex;
                        var stand = Definition.Sequences[ActiveSequenceIndex];
                        int standDur = stand.EndFrame - stand.StartFrame;
                        if (!stand.NonLooping && standDur > 0)
                            ActiveFrame = stand.StartFrame + (overflowMs % standDur);
                        else if (stand.NonLooping && overflowMs >= standDur)
                        {
                            ActiveFrame = stand.EndFrame;
                            if (Definition.DeathSequenceIndex < 0) sequenceDone = true;
                        }
                        else
                            ActiveFrame = stand.StartFrame + Math.Min(overflowMs, Math.Max(0, standDur));

                        seqWrappedOrChanged = true;
                    }
                    else if (!seq.NonLooping && !InEndCap)
                    {
                        int dur = seq.EndFrame - seq.StartFrame;
                        ActiveFrame = dur > 0 ? seq.StartFrame + ((nextFrame - seq.StartFrame) % dur) : seq.StartFrame;
                        seqWrappedOrChanged = true;
                    }
                    else
                    {
                        bool holdForDeath = !InEndCap && Definition.DeathSequenceIndex >= 0 && ActiveSequenceIndex != Definition.DeathSequenceIndex;
                        if (holdForDeath)
                        {
                            // Non-looping Birth/Stand model with no looping Stand (e.g. WC3 projectile TX_paomo1.mdx):
                            // hold the end-frame pose alive until EndCap -> Death so continuous PE2 and ribbon trails stay attached.
                            ActiveFrame = seq.EndFrame;
                        }
                        else
                        {
                            activeEmissionDt = Math.Clamp(Math.Max(0f, seq.EndFrame - prevFrame) / 1000f, 0f, dt);
                            ActiveFrame = seq.EndFrame;
                            sequenceDone = true;
                        }
                    }
                }
                else ActiveFrame = nextFrame;
            }

            EnsureInstanceMatrix();
            EvaluateNodes();
            EmitNewParticlesAndRibbons(wasDoneBeforeStep, firstStepOfSeq, prevSeq, prevFrame, seqWrappedOrChanged, activeEmissionDt);
            UpdateBounds();

            bool canAutoFinish = InEndCap || (Definition.Sequences.Count > 0 && sequenceDone)
                || (Definition.Sequences.Count == 0 && Definition.GlobalSequences.Count == 0 && Definition.GeosetCount == 0);
            if (canAutoFinish && sequenceDone && LiveParticleCount == 0)
                IsFinished = true;
        }

        public void Fill(
            in RenderView camera,
            float effectAlpha,
            ref Wc3Vertex[] vertices,
            ref int vertexCount,
            List<Wc3DrawCommand> draws,
            bool indexedQuads = false,
            bool indexedGeosets = false,
            bool skipUnshadedNormals = false)
        {
            if (IsFinished || effectAlpha <= 0.001f || Tint.W <= 0.001f) return;

            BuildCameraBasis(in camera, out var negCamForward, out var camRight, out var camUp);
            if (nodesDirty || instanceMatrixDirty)
            {
                hasLastCamera = true;
                lastNegCamForward = negCamForward;
                lastCamRight = camRight;
                lastCamUp = camUp;
                EnsureNodes();
            }
            else
            {
                hasLastCamera = true;
                lastNegCamForward = negCamForward;
                lastCamRight = camRight;
                lastCamUp = camUp;
            }

            bool sameCamera = nodesEvaluatedWithCamera
                && negCamForward == evalNegCamForward && camRight == evalCamRight && camUp == evalCamUp;
            Matrix4x4[] nodeMats = nodeWorldMatrices;
            if (Definition.HasBillboardedNodes && nodeWorldMatrices.Length > 0 && !sameCamera)
            {
                int len = nodeWorldMatrices.Length;
                if (scratchNodeMatrices == null || scratchNodeMatrices.Length < len)
                    scratchNodeMatrices = new Matrix4x4[Math.Max(len, 32)];
                if (scratchModelMatrices == null || scratchModelMatrices.Length < len)
                    scratchModelMatrices = new Matrix4x4[Math.Max(len, 32)];
                if (scratchNodeScales == null || scratchNodeScales.Length < len)
                    scratchNodeScales = new Vector3[Math.Max(len, 32)];
                if (scratchNodeRotations == null || scratchNodeRotations.Length < len)
                    scratchNodeRotations = new Matrix4x4[Math.Max(len, 32)];
                EvaluateNodesWithCamera(scratchNodeMatrices, scratchModelMatrices, scratchNodeScales, scratchNodeRotations,
                    negCamForward, camRight, camUp, reuseNonBillboard: true);
                nodeMats = scratchNodeMatrices;
            }

            int firstDrawIndex = draws.Count;
            if (!stoppedLoopingWithoutDeath)
                FillGeosets(nodeMats, effectAlpha, ref vertices, ref vertexCount, draws, firstDrawIndex, indexedGeosets, skipUnshadedNormals);
            FillParticleEmitters(in camera, negCamForward, camRight, camUp, nodeMats, effectAlpha, ref vertices, ref vertexCount, draws, firstDrawIndex, indexedQuads);
            FillRibbonEmitters(nodeMats, effectAlpha, ref vertices, ref vertexCount, draws, firstDrawIndex, indexedQuads);
        }

        void FillGeosets(
            Matrix4x4[] nodeMats, float effectAlpha, ref Wc3Vertex[] vertices, ref int vertexCount,
            List<Wc3DrawCommand> draws, int firstDrawIndex, bool indexedGeosets, bool skipUnshadedNormals)
        {
            var geosets = Definition.Geosets;
            if (geosets.Length == 0) return;
            var materials = Definition.Materials;
            var textures = Definition.Textures;
            int normGen = 0;
            NormalMatrix3x3 instNorm = default;
            bool normContextReady = false;

            for (int gIdx = 0; gIdx < geosets.Length; gIdx++)
            {
                var geoset = geosets[gIdx];
                if (geoset.Faces.Length < 3 || geoset.Vertices.Length == 0 || (uint)geoset.MaterialId >= (uint)materials.Length) continue;

                var ga = gIdx < Definition.GeosetAnimsByGeoset.Length ? Definition.GeosetAnimsByGeoset[gIdx] : null;
                float geosetAlpha = ga == null ? 1f : ga.AlphaTrack != null ? EvalFloat(ga.AlphaTrack, ga.Alpha) : ga.Alpha;
                if (geosetAlpha <= 0.001f) continue;

                Vector3 geosetColor = Vector3.One;
                if (ga != null && ((ga.Flags & 2) != 0 || ga.ColorTrack != null))
                {
                    Vector3 fallbackColor = (ga.Flags & 2) != 0 ? ga.Color : Vector3.One;
                    geosetColor = ga.ColorTrack != null && TryEvalVec3(ga.ColorTrack, out var animColor) ? animColor : fallbackColor;
                }

                var mat = materials[geoset.MaterialId];
                bool skinnedPos = false;
                bool skinnedNorms = false;
                int vLen = geoset.Vertices.Length;
                int triVertCount = (geoset.Faces.Length / 3) * 3;
                bool useIndexed = indexedGeosets && vLen < triVertCount;

                for (int lIdx = 0; lIdx < mat.Layers.Length; lIdx++)
                {
                    var layer = mat.Layers[lIdx];
                    float layerAlpha = layer.AlphaTrack != null ? EvalFloat(layer.AlphaTrack, layer.Alpha) : layer.Alpha;
                    if (layerAlpha <= 0.001f) continue;
                    bool isModulate = layer.FilterMode == MdxFilterMode.Modulate || layer.FilterMode == MdxFilterMode.Modulate2x;
                    float combinedAlpha = geosetAlpha * layerAlpha;
                    if (layer.FilterMode == MdxFilterMode.None && combinedAlpha <= 0.01f) continue;
                    float alpha = (isModulate ? 1f : combinedAlpha) * Tint.W * effectAlpha;
                    if (alpha <= 0.001f) continue;

                    int texId = layer.TextureIdTrack != null ? EvalInt(layer.TextureIdTrack, layer.TextureId) : layer.TextureId;
                    if ((uint)texId >= (uint)textures.Count) continue;
                    var tex = textures[texId];
                    // shortcut: ReplaceableId team-color/team-glow procedural textures without an Image path are skipped; FBT duel VFX use explicit textures.
                    if (string.IsNullOrEmpty(tex.NormalizedStem)) continue;

                    bool needNormals = !skipUnshadedNormals || (layer.Shading & MdxShadingFlags.Unshaded) == 0;
                    if (needNormals && !normContextReady)
                    {
                        normGen = ++nodeNormGen;
                        if (normGen == 0)
                        {
                            if (scratchNodeNormGen != null) Array.Clear(scratchNodeNormGen, 0, scratchNodeNormGen.Length);
                            normGen = nodeNormGen = 1;
                        }
                        if (nodeMats.Length > 0 && (scratchNodeNormMats == null || scratchNodeNormMats.Length < nodeMats.Length))
                        {
                            int cap = Math.Max(nodeMats.Length, 32);
                            scratchNodeNormMats = new NormalMatrix3x3[cap];
                            scratchNodeNormGen = new int[cap];
                        }
                        instNorm = new NormalMatrix3x3(in instanceMatrix);
                        normContextReady = true;
                    }
                    if (!skinnedPos)
                    {
                        if (needNormals)
                        {
                            SkinGeoset(geoset, nodeMats, in instNorm, normGen, vLen);
                            skinnedNorms = true;
                        }
                        else
                        {
                            SkinGeosetPositionsOnly(geoset, nodeMats, vLen);
                        }
                        skinnedPos = true;
                    }
                    else if (needNormals && !skinnedNorms)
                    {
                        SkinGeosetNormalsOnly(geoset, nodeMats, in instNorm, normGen, vLen);
                        skinnedNorms = true;
                    }

                    bool hasUvAnim = TryBuildUvTransform(layer.TVertexAnimId, out var uvMat);
                    var uvSet = geoset.UvSets.Length > 0
                        ? geoset.UvSets[(uint)layer.CoordId < (uint)geoset.UvSets.Length ? layer.CoordId : 0]
                        : Array.Empty<Vector2>();
                    var vColor = new Vector4(geosetColor.X * Tint.X, geosetColor.Y * Tint.Y, geosetColor.Z * Tint.Z, Math.Clamp(alpha, 0f, 1f));

                    if (useIndexed)
                    {
                        EnsureVertexCapacity(ref vertices, vertexCount + vLen);
                        int startVert = vertexCount, dst = startVert;
                        var posArr = scratchPositions;
                        if (!needNormals)
                        {
                            if (!hasUvAnim && uvSet.Length >= vLen)
                            {
                                for (int v = 0; v < vLen; v++)
                                {
                                    ref var dstV = ref vertices[dst++];
                                    dstV.Position = posArr[v];
                                    dstV.Normal = Vector3.UnitZ;
                                    dstV.Uv = uvSet[v];
                                    dstV.Color = vColor;
                                }
                            }
                            else
                            {
                                for (int v = 0; v < vLen; v++)
                                {
                                    ref var dstV = ref vertices[dst++];
                                    dstV.Position = posArr[v];
                                    dstV.Normal = Vector3.UnitZ;
                                    Vector2 uv = (uint)v < (uint)uvSet.Length ? uvSet[v] : Vector2.Zero;
                                    dstV.Uv = hasUvAnim ? TransformUv(uv, in uvMat) : uv;
                                    dstV.Color = vColor;
                                }
                            }
                        }
                        else
                        {
                            var nrmArr = scratchNormals;
                            for (int v = 0; v < vLen; v++)
                            {
                                ref var dstV = ref vertices[dst++];
                                dstV.Position = posArr[v];
                                dstV.Normal = nrmArr[v];
                                Vector2 uv = (uint)v < (uint)uvSet.Length ? uvSet[v] : Vector2.Zero;
                                dstV.Uv = hasUvAnim ? TransformUv(uv, in uvMat) : uv;
                                dstV.Color = vColor;
                            }
                        }
                        vertexCount = dst;
                        AppendDraw(draws, firstDrawIndex, new Wc3DrawCommand
                        {
                            TexturePath = tex.NormalizedStem, TextureFlags = tex.Flags, FilterMode = layer.FilterMode,
                            Shading = layer.Shading, IsEmitter = false, GeosetIndex = gIdx, IndexCount = triVertCount,
                            PriorityPlane = mat.PriorityPlane, VertexStart = startVert, VertexCount = vLen,
                        });
                    }
                    else
                    {
                        EnsureVertexCapacity(ref vertices, vertexCount + triVertCount);
                        int startVert = vertexCount, dst = startVert;
                        var faces = geoset.Faces;

                        // Reverse (i0, i1, i2) -> (i0, i2, i1) unconditionally: Source->Unity (x, z, y) reflects 3D handedness while
                        // Unity Cull Back (CW front) reverses OpenGL/D3D8 CCW front-face convention identically for det > 0 and det < 0.
                        for (int f = 0; f + 2 < faces.Length; f += 3)
                        {
                            WriteGeosetVertex(ref vertices[dst++], faces[f], uvSet, hasUvAnim, in uvMat, vColor, needNormals);
                            WriteGeosetVertex(ref vertices[dst++], faces[f + 2], uvSet, hasUvAnim, in uvMat, vColor, needNormals);
                            WriteGeosetVertex(ref vertices[dst++], faces[f + 1], uvSet, hasUvAnim, in uvMat, vColor, needNormals);
                        }
                        vertexCount = dst;
                        AppendDraw(draws, firstDrawIndex, new Wc3DrawCommand
                        {
                            TexturePath = tex.NormalizedStem, TextureFlags = tex.Flags, FilterMode = layer.FilterMode,
                            Shading = layer.Shading, IsEmitter = false,
                            PriorityPlane = mat.PriorityPlane, VertexStart = startVert, VertexCount = dst - startVert,
                        });
                    }
                }
            }
        }

        static void WriteGeosetVertex(ref Wc3Vertex dst, int srcIdx, Vector2[] uvSet, bool hasUvAnim, in Matrix4x4 uvMat, Vector4 color, bool needNormals)
        {
            dst.Position = scratchPositions[srcIdx];
            dst.Normal = needNormals ? scratchNormals[srcIdx] : Vector3.UnitZ;
            Vector2 uv = (uint)srcIdx < (uint)uvSet.Length ? uvSet[srcIdx] : Vector2.Zero;
            if (hasUvAnim) uv = TransformUv(uv, in uvMat);
            dst.Uv = uv;
            dst.Color = color;
        }

        static Vector2 TransformUv(Vector2 uv, in Matrix4x4 uvMat) =>
            new Vector2(uvMat.M11 * uv.X + uvMat.M21 * uv.Y + uvMat.M41, uvMat.M12 * uv.X + uvMat.M22 * uv.Y + uvMat.M42);

        void SkinGeosetPositionsOnly(MdxGeoset geoset, Matrix4x4[] nodeMats, int vLen)
        {
            if (scratchPositions == null || scratchPositions.Length < vLen)
            {
                int cap = Math.Max(vLen, 128);
                scratchPositions = new Vector3[cap];
                scratchNormals = new Vector3[cap];
            }
            var srcVerts = geoset.Vertices;
            var vGroups = geoset.VertexGroup;
            var groups = geoset.Groups;
            var dstPos = scratchPositions;

            for (int v = 0; v < vLen; v++)
            {
                Vector3 p = srcVerts[v];
                int gIdx = (uint)v < (uint)vGroups.Length ? vGroups[v] : -1;
                int[] bones = (uint)gIdx < (uint)groups.Length ? groups[gIdx] : null;

                if (bones == null || bones.Length == 0)
                {
                    dstPos[v] = Vector3.Transform(p, instanceMatrix);
                }
                else if (bones.Length == 1)
                {
                    dstPos[v] = Vector3.Transform(p, GetNodeMatrix(bones[0], nodeMats));
                }
                else
                {
                    Vector3 sumP = Vector3.Zero;
                    for (int j = 0; j < bones.Length; j++)
                        sumP += Vector3.Transform(p, GetNodeMatrix(bones[j], nodeMats));
                    dstPos[v] = sumP * (1f / bones.Length);
                }
            }
        }

        void SkinGeosetNormalsOnly(MdxGeoset geoset, Matrix4x4[] nodeMats, in NormalMatrix3x3 instNorm, int normGen, int vLen)
        {
            var srcNorms = geoset.Normals;
            var vGroups = geoset.VertexGroup;
            var groups = geoset.Groups;
            var dstNrm = scratchNormals;

            for (int v = 0; v < vLen; v++)
            {
                Vector3 n = (uint)v < (uint)srcNorms.Length ? srcNorms[v] : Vector3.UnitZ;
                int gIdx = (uint)v < (uint)vGroups.Length ? vGroups[v] : -1;
                int[] bones = (uint)gIdx < (uint)groups.Length ? groups[gIdx] : null;

                if (bones == null || bones.Length == 0)
                {
                    dstNrm[v] = PMath.SafeNormalize(instNorm.Transform(n), Vector3.UnitZ);
                }
                else if (bones.Length == 1)
                {
                    var nm = GetNodeNormalMatrix(bones[0], nodeMats, in instNorm, normGen);
                    dstNrm[v] = PMath.SafeNormalize(nm.Transform(n), Vector3.UnitZ);
                }
                else
                {
                    Vector3 sumN = Vector3.Zero;
                    for (int j = 0; j < bones.Length; j++)
                        sumN += GetNodeNormalMatrix(bones[j], nodeMats, in instNorm, normGen).Transform(n);
                    dstNrm[v] = PMath.SafeNormalize(sumN, Vector3.UnitZ);
                }
            }
        }

        void SkinGeoset(MdxGeoset geoset, Matrix4x4[] nodeMats, in NormalMatrix3x3 instNorm, int normGen, int vLen)
        {
            if (scratchPositions == null || scratchPositions.Length < vLen)
            {
                int cap = Math.Max(vLen, 128);
                scratchPositions = new Vector3[cap];
                scratchNormals = new Vector3[cap];
            }
            var srcVerts = geoset.Vertices;
            var srcNorms = geoset.Normals;
            var vGroups = geoset.VertexGroup;
            var groups = geoset.Groups;

            for (int v = 0; v < vLen; v++)
            {
                Vector3 p = srcVerts[v];
                Vector3 n = (uint)v < (uint)srcNorms.Length ? srcNorms[v] : Vector3.UnitZ;
                int gIdx = (uint)v < (uint)vGroups.Length ? vGroups[v] : -1;
                int[] bones = (uint)gIdx < (uint)groups.Length ? groups[gIdx] : null;

                if (bones == null || bones.Length == 0)
                {
                    scratchPositions[v] = Vector3.Transform(p, instanceMatrix);
                    scratchNormals[v] = PMath.SafeNormalize(instNorm.Transform(n), Vector3.UnitZ);
                }
                else if (bones.Length == 1)
                {
                    int b0 = bones[0];
                    Matrix4x4 bm = GetNodeMatrix(b0, nodeMats);
                    var nm = GetNodeNormalMatrix(b0, nodeMats, in instNorm, normGen);
                    scratchPositions[v] = Vector3.Transform(p, bm);
                    scratchNormals[v] = PMath.SafeNormalize(nm.Transform(n), Vector3.UnitZ);
                }
                else
                {
                    Vector3 sumP = Vector3.Zero, sumN = Vector3.Zero;
                    for (int j = 0; j < bones.Length; j++)
                    {
                        int bj = bones[j];
                        Matrix4x4 bm = GetNodeMatrix(bj, nodeMats);
                        var nm = GetNodeNormalMatrix(bj, nodeMats, in instNorm, normGen);
                        sumP += Vector3.Transform(p, bm);
                        sumN += nm.Transform(n);
                    }
                    scratchPositions[v] = sumP * (1f / bones.Length);
                    scratchNormals[v] = PMath.SafeNormalize(sumN, Vector3.UnitZ);
                }
            }
        }

        NormalMatrix3x3 GetNodeNormalMatrix(int objectId, Matrix4x4[] nodeMats, in NormalMatrix3x3 instNorm, int normGen)
        {
            var nodes = Definition.NodesById;
            if ((uint)objectId < (uint)nodes.Length && nodes[objectId] != null && (uint)objectId < (uint)nodeMats.Length)
            {
                if (scratchNodeNormGen[objectId] != normGen)
                {
                    scratchNodeNormMats[objectId] = new NormalMatrix3x3(in nodeMats[objectId]);
                    scratchNodeNormGen[objectId] = normGen;
                }
                return scratchNodeNormMats[objectId];
            }
            return instNorm;
        }

        bool TryBuildUvTransform(int tVertexAnimId, out Matrix4x4 uvMat)
        {
            if ((uint)tVertexAnimId >= (uint)Definition.TextureAnims.Length) { uvMat = Matrix4x4.Identity; return false; }
            var anim = Definition.TextureAnims[tVertexAnimId];
            bool hasT = TryEvalVec3(anim.Translation, out var t);
            bool hasR = TryEvalQuat(anim.Rotation, out var r);
            bool hasS = TryEvalVec3(anim.Scaling, out var s);
            if (!hasT && !hasR && !hasS) { uvMat = Matrix4x4.Identity; return false; }
            if (!hasR && !hasS)
            {
                uvMat = Matrix4x4.CreateTranslation(t);
                return true;
            }
            var center = new Vector3(0.5f, 0.5f, 0f);
            uvMat = Matrix4x4.CreateTranslation((hasT ? t : Vector3.Zero) - center)
                * Matrix4x4.CreateFromQuaternion(hasR ? r : Quaternion.Identity)
                * Matrix4x4.CreateScale(hasS ? s : Vector3.One)
                * Matrix4x4.CreateTranslation(center);
            return true;
        }

        void RebuildInstanceMatrix()
        {
            Vector3 rf = PMath.SafeNormalize(controlPoint.Forward, Vector3.UnitX);
            Vector3 rl = PMath.SafeNormalize(controlPoint.Left, Vector3.UnitY);
            Vector3 ru = PMath.SafeNormalize(controlPoint.Up, Vector3.UnitZ);
            if (Vector3.Dot(rf, Vector3.Cross(rl, ru)) < 0f) rl = -rl;
            instanceRot = new Matrix4x4(rf.X, rf.Y, rf.Z, 0f, rl.X, rl.Y, rl.Z, 0f, ru.X, ru.Y, ru.Z, 0f, 0f, 0f, 0f, 1f);
            invInstanceRot = Matrix4x4.Transpose(instanceRot);
            float instScale = scale * unitScale;
            Vector3 f = controlPoint.Forward * instScale, l = controlPoint.Left * instScale, u = controlPoint.Up * instScale, p = controlPoint.Position;
            instanceMatrix = new Matrix4x4(f.X, f.Y, f.Z, 0f, l.X, l.Y, l.Z, 0f, u.X, u.Y, u.Z, 0f, p.X, p.Y, p.Z, 1f);
        }

        void EvaluateNodes()
        {
            nodesDirty = false;
            if (Definition.HasBillboardedNodes && hasLastCamera && nodeWorldMatrices.Length > 0)
            {
                EvaluateNodesWithCamera(nodeWorldMatrices, nodeModelMatrices, nodeModelScales, nodeModelRotations,
                    lastNegCamForward, lastCamRight, lastCamUp, reuseNonBillboard: false);
                evalNegCamForward = lastNegCamForward;
                evalCamRight = lastCamRight;
                evalCamUp = lastCamUp;
                nodesEvaluatedWithCamera = true;
                RefreshLiveRibbonHeads();
                return;
            }
            nodesEvaluatedWithCamera = false;
            var order = Definition.NodeEvalOrder;
            var nodes = Definition.NodesById;
            for (int i = 0; i < order.Length; i++)
            {
                int id = order[i];
                var node = nodes[id];
                bool hasParent = (uint)node.ParentId < (uint)nodes.Length && nodes[node.ParentId] != null;
                Matrix4x4 parentModel = hasParent ? nodeModelMatrices[node.ParentId] : Matrix4x4.Identity;
                Vector3 parentScale = hasParent ? nodeModelScales[node.ParentId] : Vector3.One;
                Matrix4x4 parentRot = hasParent ? nodeModelRotations[node.ParentId] : Matrix4x4.Identity;
                Vector3 parentPivot = hasParent ? nodes[node.ParentId].PivotPoint : Vector3.Zero;
                Matrix4x4 effParentModel = ApplyInheritFlags(node.Flags, in parentModel, parentScale, in parentRot, parentPivot, node.PivotPoint, out var effScale, out var effRot);
                bool lockX = (node.Flags & MdxNodeFlags.BillboardedLockX) != 0;
                Matrix4x4 localMat = ComputeLocalNodeMatrix(node, lockX, out var localScale, out var localRot);
                Matrix4x4 modelMat = localMat * effParentModel;
                nodeModelMatrices[id] = modelMat;
                nodeModelScales[id] = localScale * effScale;
                nodeModelRotations[id] = localRot * effRot;
                nodeWorldMatrices[id] = modelMat * instanceMatrix;
            }
            RefreshLiveRibbonHeads();
        }

        void EvaluateNodesWithCamera(
            Matrix4x4[] dstWorld, Matrix4x4[] dstModel, Vector3[] dstScales, Matrix4x4[] dstRots,
            Vector3 negCamForward, Vector3 camRight, Vector3 camUp, bool reuseNonBillboard)
        {
            var camRot = new Matrix4x4(
                negCamForward.X, negCamForward.Y, negCamForward.Z, 0f,
                camRight.X, camRight.Y, camRight.Z, 0f,
                camUp.X, camUp.Y, camUp.Z, 0f,
                0f, 0f, 0f, 1f);
            bool hasInvInstance = Matrix4x4.Invert(instanceMatrix, out var invInstance);

            var order = Definition.NodeEvalOrder;
            var nodes = Definition.NodesById;
            var bbAffected = reuseNonBillboard ? Definition.NodeBillboardAffected : null;
            for (int i = 0; i < order.Length; i++)
            {
                int id = order[i];
                if (bbAffected != null && (uint)id < (uint)bbAffected.Length && !bbAffected[id])
                {
                    dstModel[id] = nodeModelMatrices[id];
                    dstScales[id] = nodeModelScales[id];
                    dstRots[id] = nodeModelRotations[id];
                    dstWorld[id] = nodeWorldMatrices[id];
                    continue;
                }
                var node = nodes[id];
                bool hasParent = (uint)node.ParentId < (uint)nodes.Length && nodes[node.ParentId] != null;
                Matrix4x4 parentModel = hasParent ? dstModel[node.ParentId] : Matrix4x4.Identity;
                Vector3 parentScale = hasParent ? dstScales[node.ParentId] : Vector3.One;
                Matrix4x4 parentRot = hasParent ? dstRots[node.ParentId] : Matrix4x4.Identity;
                Vector3 parentPivot = hasParent ? nodes[node.ParentId].PivotPoint : Vector3.Zero;
                Matrix4x4 effParentModel = ApplyInheritFlags(node.Flags, in parentModel, parentScale, in parentRot, parentPivot, node.PivotPoint, out var effScale, out var effRot);
                bool lockX = (node.Flags & MdxNodeFlags.BillboardedLockX) != 0;
                Matrix4x4 localMat = ComputeLocalNodeMatrix(node, lockX, out var localScale, out var localRot);
                Matrix4x4 modelMat = localMat * effParentModel;
                Matrix4x4 effParentWorld = effParentModel * instanceMatrix;
                Matrix4x4 m = localMat * effParentWorld;
                Vector3 curScale = localScale * effScale;
                Matrix4x4 curRot = localRot * effRot;

                if ((node.Flags & (MdxNodeFlags.BillboardedLockX | MdxNodeFlags.BillboardedLockY | MdxNodeFlags.BillboardedLockZ)) != 0)
                {
                    Vector3 worldPivot = Vector3.Transform(node.PivotPoint, m);
                    Vector3 localAxis = lockX ? Vector3.UnitX : (node.Flags & MdxNodeFlags.BillboardedLockY) != 0 ? Vector3.UnitY : Vector3.UnitZ;
                    Vector3 worldAxis = PMath.SafeNormalize(Vector3.TransformNormal(localAxis, m), Vector3.Zero);
                    if (worldAxis.LengthSquared() > 1e-12f)
                    {
                        // WC3 LockX negates local Z and rotates local +Y around +X toward negCamForward; LockY/LockZ rotate local +X toward negCamForward.
                        Vector3 rawFrom = Vector3.TransformNormal(lockX ? Vector3.UnitY : Vector3.UnitX, m);
                        Vector3 fromDir = PMath.SafeNormalize(rawFrom - Vector3.Dot(rawFrom, worldAxis) * worldAxis, Vector3.Zero);
                        Vector3 proj = negCamForward - Vector3.Dot(negCamForward, worldAxis) * worldAxis;
                        if (fromDir.LengthSquared() > 1e-12f && proj.LengthSquared() > 1e-12f)
                        {
                            Vector3 targetDir = Vector3.Normalize(proj);
                            float cos = Math.Clamp(Vector3.Dot(fromDir, targetDir), -1f, 1f);
                            float sin = Vector3.Dot(worldAxis, Vector3.Cross(fromDir, targetDir));
                            Matrix4x4 rotQ = Matrix4x4.CreateFromQuaternion(Quaternion.CreateFromAxisAngle(worldAxis, MathF.Atan2(sin, cos)));
                            m *= Matrix4x4.CreateTranslation(-worldPivot) * rotQ * Matrix4x4.CreateTranslation(worldPivot);
                            curRot = curRot * instanceRot * rotQ * invInstanceRot;
                        }
                    }
                    dstModel[id] = hasInvInstance ? m * invInstance : modelMat;
                }
                else if ((node.Flags & MdxNodeFlags.Billboarded) != 0)
                {
                    Vector3 worldPivot = Vector3.Transform(node.PivotPoint, m);
                    Matrix4x4 invParentRot = Matrix4x4.Transpose(effRot * instanceRot);
                    m *= Matrix4x4.CreateTranslation(-worldPivot) * invParentRot * camRot * Matrix4x4.CreateTranslation(worldPivot);
                    curRot = localRot * camRot * invInstanceRot;
                    dstModel[id] = hasInvInstance ? m * invInstance : modelMat;
                }
                else
                {
                    dstModel[id] = modelMat;
                }
                dstScales[id] = curScale;
                dstRots[id] = curRot;
                dstWorld[id] = m;
            }
        }

        Matrix4x4 ComputeLocalNodeMatrix(MdxNode node, bool lockXFlipZ, out Vector3 scaleVec, out Matrix4x4 rotMat)
        {
            bool hasT = TryEvalVec3(node.Translation, out var t);
            bool hasR = TryEvalQuat(node.Rotation, out var r);
            bool hasS = TryEvalVec3(node.Scaling, out var s);
            scaleVec = hasS ? s : Vector3.One;
            if (lockXFlipZ) scaleVec.Z = -scaleVec.Z;
            rotMat = hasR ? Matrix4x4.CreateFromQuaternion(r) : Matrix4x4.Identity;
            if (!hasT && !hasR && !hasS && !lockXFlipZ) return Matrix4x4.Identity;
            if (!hasR && !hasS && !lockXFlipZ) return Matrix4x4.CreateTranslation(t);
            Vector3 p = node.PivotPoint;
            return Matrix4x4.CreateTranslation(-p)
                * Matrix4x4.CreateScale(scaleVec)
                * rotMat
                * Matrix4x4.CreateTranslation(p + (hasT ? t : Vector3.Zero));
        }

        static Matrix4x4 ApplyInheritFlags(
            MdxNodeFlags flags,
            in Matrix4x4 parentMat,
            Vector3 parentScale,
            in Matrix4x4 parentRot,
            Vector3 parentPivot,
            Vector3 childPivot,
            out Vector3 effScaleVec,
            out Matrix4x4 effRotMat)
        {
            const MdxNodeFlags Mask = MdxNodeFlags.DontInheritTranslation | MdxNodeFlags.DontInheritRotation | MdxNodeFlags.DontInheritScaling;
            if ((flags & Mask) == 0)
            {
                effScaleVec = parentScale;
                effRotMat = parentRot;
                return parentMat;
            }

            effScaleVec = (flags & MdxNodeFlags.DontInheritScaling) != 0 ? Vector3.One : parentScale;
            effRotMat = (flags & MdxNodeFlags.DontInheritRotation) != 0 ? Matrix4x4.Identity : parentRot;
            Matrix4x4 effBasis = Matrix4x4.CreateScale(effScaleVec) * effRotMat;
            Vector3 targetChildPivot = (flags & MdxNodeFlags.DontInheritTranslation) != 0
                ? parentPivot + Vector3.TransformNormal(childPivot - parentPivot, effBasis)
                : Vector3.Transform(childPivot, parentMat);

            return Matrix4x4.CreateTranslation(-childPivot) * effBasis * Matrix4x4.CreateTranslation(targetChildPivot);
        }

        void UpdateBounds()
        {
            Vector3 min = new Vector3(float.MaxValue), max = new Vector3(float.MinValue);
            bool any = false;

            if (HasValidExtent(Definition.MinimumExtent, Definition.MaximumExtent))
                ExpandTransformedBox(Definition.MinimumExtent, Definition.MaximumExtent, in instanceMatrix, ref min, ref max, ref any);

            if ((uint)ActiveSequenceIndex < (uint)Definition.Sequences.Count)
            {
                var seq = Definition.Sequences[ActiveSequenceIndex];
                if (HasValidExtent(seq.MinimumExtent, seq.MaximumExtent))
                    ExpandTransformedBox(seq.MinimumExtent, seq.MaximumExtent, in instanceMatrix, ref min, ref max, ref any);
            }

            if (!stoppedLoopingWithoutDeath)
            {
                var geosets = Definition.Geosets;
                var nodes = Definition.NodesById;
                for (int i = 0; i < geosets.Length; i++)
                {
                    var g = geosets[i];
                    if (g.HasVertexBounds)
                    {
                        var bones = g.UniqueBones;
                        if (bones.Length == 0) ExpandTransformedBox(g.VertexMin, g.VertexMax, in instanceMatrix, ref min, ref max, ref any);
                        for (int b = 0; b < bones.Length; b++)
                        {
                            int boneId = bones[b];
                            Matrix4x4 bm = GetNodeMatrix(boneId, nodeWorldMatrices);
                            var node = (uint)boneId < (uint)nodes.Length ? nodes[boneId] : null;
                            if (node != null && (node.Flags & BillboardMask) != 0)
                            {
                                Vector3 piv = node.PivotPoint;
                                var far = new Vector3(
                                    MathF.Max(MathF.Abs(g.VertexMin.X - piv.X), MathF.Abs(g.VertexMax.X - piv.X)),
                                    MathF.Max(MathF.Abs(g.VertexMin.Y - piv.Y), MathF.Abs(g.VertexMax.Y - piv.Y)),
                                    MathF.Max(MathF.Abs(g.VertexMin.Z - piv.Z), MathF.Abs(g.VertexMax.Z - piv.Z)));
                                ExpandPoint(Vector3.Transform(piv, bm), far.Length() * ExtractMaxAxisScale(in bm), ref min, ref max, ref any);
                            }
                            else ExpandTransformedBox(g.VertexMin, g.VertexMax, in bm, ref min, ref max, ref any);
                        }
                    }
                    else if (HasValidExtent(g.MinimumExtent, g.MaximumExtent))
                        ExpandTransformedBox(g.MinimumExtent, g.MaximumExtent, in instanceMatrix, ref min, ref max, ref any);
                }
            }

            ExpandEmitterBounds(ref min, ref max, ref any);

            boundsDirty = false;
            if (!any) { boundsMin = boundsMax = Vector3.Zero; hasBounds = false; return; }
            if (max.X - min.X < 1f) { min.X -= 0.5f; max.X += 0.5f; }
            if (max.Y - min.Y < 1f) { min.Y -= 0.5f; max.Y += 0.5f; }
            if (max.Z - min.Z < 1f) { min.Z -= 0.5f; max.Z += 0.5f; }
            boundsMin = min;
            boundsMax = max;
            hasBounds = true;
        }

        static float ExtractMaxAxisScale(in Matrix4x4 m)
        {
            float sx = new Vector3(m.M11, m.M12, m.M13).LengthSquared();
            float sy = new Vector3(m.M21, m.M22, m.M23).LengthSquared();
            float sz = new Vector3(m.M31, m.M32, m.M33).LengthSquared();
            return MathF.Sqrt(MathF.Max(sx, MathF.Max(sy, sz)));
        }

        static bool HasValidExtent(Vector3 min, Vector3 max) =>
            (min != Vector3.Zero || max != Vector3.Zero)
            && ValidAxis(min.X, max.X) && ValidAxis(min.Y, max.Y) && ValidAxis(min.Z, max.Z);
        static bool ValidAxis(float a, float b) => float.IsFinite(a) && float.IsFinite(b) && a <= b && MathF.Abs(a) < 1e7f && MathF.Abs(b) < 1e7f;

        static void ExpandTransformedBox(Vector3 bMin, Vector3 bMax, in Matrix4x4 m, ref Vector3 min, ref Vector3 max, ref bool any)
        {
            for (int c = 0; c < 8; c++)
            {
                var corner = new Vector3((c & 1) == 0 ? bMin.X : bMax.X, (c & 2) == 0 ? bMin.Y : bMax.Y, (c & 4) == 0 ? bMin.Z : bMax.Z);
                Vector3 wp = Vector3.Transform(corner, m);
                min = Vector3.Min(min, wp);
                max = Vector3.Max(max, wp);
            }
            any = true;
        }

        static void ExpandPoint(Vector3 p, float radius, ref Vector3 min, ref Vector3 max, ref bool any)
        {
            var r = new Vector3(MathF.Abs(radius));
            min = Vector3.Min(min, p - r);
            max = Vector3.Max(max, p + r);
            any = true;
        }

        int EvalInt(MdxTrack<int> track, int fallback) =>
            MdxTrackEvaluator.TryEvalInt(track, ActiveSequenceIndex, ActiveFrame, Definition.Sequences, Definition.GlobalSequences, globalSeqFrames, out int v) ? v : fallback;
        float EvalFloat(MdxTrack<float> track, float fallback) =>
            MdxTrackEvaluator.TryEvalFloat(track, ActiveSequenceIndex, ActiveFrame, Definition.Sequences, Definition.GlobalSequences, globalSeqFrames, out float v) ? v : fallback;
        bool TryEvalVec3(MdxTrack<Vector3> track, out Vector3 v) =>
            MdxTrackEvaluator.TryEvalVector3(track, ActiveSequenceIndex, ActiveFrame, Definition.Sequences, Definition.GlobalSequences, globalSeqFrames, out v);
        bool TryEvalQuat(MdxTrack<Quaternion> track, out Quaternion q) =>
            MdxTrackEvaluator.TryEvalQuaternion(track, ActiveSequenceIndex, ActiveFrame, Definition.Sequences, Definition.GlobalSequences, globalSeqFrames, out q);

        static void BuildCameraBasis(in RenderView camera, out Vector3 negForward, out Vector3 right, out Vector3 up)
        {
            negForward = camera.Forward.LengthSquared() > 1e-12f ? Vector3.Normalize(-camera.Forward) : Vector3.UnitX;
            up = camera.Up.LengthSquared() > 1e-12f ? Vector3.Normalize(camera.Up) : Vector3.UnitZ;
            right = camera.Right.LengthSquared() > 1e-12f ? Vector3.Normalize(camera.Right) : PMath.SafeNormalize(Vector3.Cross(-negForward, up), Vector3.UnitY);
        }

        static void EnsureVertexCapacity(ref Wc3Vertex[] vertices, int needed)
        {
            if (vertices != null && vertices.Length >= needed) return;
            int cap = vertices == null || vertices.Length == 0 ? 256 : vertices.Length * 2;
            while (cap < needed) cap *= 2;
            Array.Resize(ref vertices, cap);
        }

        static void AppendDraw(List<Wc3DrawCommand> draws, int firstDrawIndex, in Wc3DrawCommand cmd)
        {
            if (cmd.VertexCount <= 0) return;
            if (draws.Count > firstDrawIndex)
            {
                var prev = draws[draws.Count - 1];
                if (prev.VertexStart + prev.VertexCount == cmd.VertexStart
                    && prev.IndexCount == 0 && cmd.IndexCount == 0
                    && prev.PriorityPlane == cmd.PriorityPlane
                    && prev.FilterMode == cmd.FilterMode
                    && prev.Shading == cmd.Shading
                    && prev.IsEmitter == cmd.IsEmitter
                    && prev.IsIndexedQuads == cmd.IsIndexedQuads
                    && prev.TextureFlags == cmd.TextureFlags
                    && prev.TexturePath == cmd.TexturePath)
                {
                    prev.VertexCount += cmd.VertexCount;
                    draws[draws.Count - 1] = prev;
                    return;
                }
            }
            draws.Add(cmd);
        }
    }
}
