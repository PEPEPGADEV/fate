using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Vfx
{
    public sealed partial class MdxInstance
    {
        const MdxNodeFlags BillboardMask = MdxNodeFlags.Billboarded | MdxNodeFlags.BillboardedLockX
            | MdxNodeFlags.BillboardedLockY | MdxNodeFlags.BillboardedLockZ;

        [ThreadStatic] static Matrix4x4[] scratchNodeMatrices;
        [ThreadStatic] static Matrix4x4[] scratchModelMatrices;
        [ThreadStatic] static Vector3[] scratchPositions;
        [ThreadStatic] static Vector3[] scratchNormals;

        readonly ParticleRandom random;
        readonly float[] globalSeqFrames;
        readonly float[] prevGlobalSeqFrames;
        readonly int[] globalSeqWrapCounts;
        readonly Matrix4x4[] nodeModelMatrices;
        readonly Matrix4x4[] nodeWorldMatrices;

        ControlPoint controlPoint;
        Matrix4x4 instanceMatrix;
        float scale = 1f;
        bool sequenceDone;
        bool seqStepStarted;
        bool stoppedLoopingWithoutDeath;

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
                RebuildInstanceMatrix();
                EvaluateNodes();
                UpdateBounds();
            }
        }

        public Vector4 Tint { get; set; } = Vector4.One;
        public Vector3 BoundsMin { get; private set; }
        public Vector3 BoundsMax { get; private set; }
        public bool HasBounds { get; private set; }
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
            nodeWorldMatrices = nodeSlots > 0 ? new Matrix4x4[nodeSlots] : Array.Empty<Matrix4x4>();
            InitEmitters();
            Reset(seed);
        }

        public void Reset(int seed)
        {
            random.Reset(seed);
            Age = 0f;
            InEndCap = IsFinished = sequenceDone = seqStepStarted = stoppedLoopingWithoutDeath = false;
            scale = 1f;
            Tint = Vector4.One;
            controlPoint = ControlPoint.At(Vector3.Zero);
            RebuildInstanceMatrix();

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
            EvaluateNodes();
            UpdateBounds();
        }

        public void SetTransform(in ControlPoint cp)
        {
            controlPoint = cp;
            RebuildInstanceMatrix();
            EvaluateNodes();
            UpdateBounds();
        }

        public void SetPosition(Vector3 sourcePosition)
        {
            controlPoint.Position = sourcePosition;
            RebuildInstanceMatrix();
            EvaluateNodes();
            UpdateBounds();
        }

        public void SetTransformDeferred(in ControlPoint cp)
        {
            controlPoint = cp;
            RebuildInstanceMatrix();
        }

        public void SetPositionDeferred(Vector3 sourcePosition)
        {
            controlPoint.Position = sourcePosition;
            RebuildInstanceMatrix();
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
            EvaluateNodes();
            UpdateBounds();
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
                        activeEmissionDt = Math.Clamp(Math.Max(0f, seq.EndFrame - prevFrame) / 1000f, 0f, dt);
                        ActiveFrame = seq.EndFrame;
                        bool holdForDeath = !InEndCap && Definition.DeathSequenceIndex >= 0 && ActiveSequenceIndex != Definition.DeathSequenceIndex;
                        if (!holdForDeath) sequenceDone = true;
                    }
                }
                else ActiveFrame = nextFrame;
            }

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
            List<Wc3DrawCommand> draws)
        {
            if (IsFinished || effectAlpha <= 0.001f || Tint.W <= 0.001f) return;

            BuildCameraBasis(in camera, out var negCamForward, out var camRight, out var camUp);
            Matrix4x4[] nodeMats = nodeWorldMatrices;
            if (Definition.HasBillboardedNodes && nodeWorldMatrices.Length > 0)
            {
                int len = nodeWorldMatrices.Length;
                if (scratchNodeMatrices == null || scratchNodeMatrices.Length < len)
                    scratchNodeMatrices = new Matrix4x4[Math.Max(len, 32)];
                if (scratchModelMatrices == null || scratchModelMatrices.Length < len)
                    scratchModelMatrices = new Matrix4x4[Math.Max(len, 32)];
                EvaluateNodesWithCamera(scratchNodeMatrices, scratchModelMatrices, negCamForward, camRight, camUp);
                nodeMats = scratchNodeMatrices;
            }

            int firstDrawIndex = draws.Count;
            if (!stoppedLoopingWithoutDeath)
                FillGeosets(nodeMats, effectAlpha, ref vertices, ref vertexCount, draws, firstDrawIndex);
            FillParticleEmitters(in camera, negCamForward, camRight, camUp, nodeMats, effectAlpha, ref vertices, ref vertexCount, draws, firstDrawIndex);
            FillRibbonEmitters(effectAlpha, ref vertices, ref vertexCount, draws, firstDrawIndex);
        }

        void FillGeosets(Matrix4x4[] nodeMats, float effectAlpha, ref Wc3Vertex[] vertices, ref int vertexCount, List<Wc3DrawCommand> draws, int firstDrawIndex)
        {
            var geosets = Definition.Geosets;
            var materials = Definition.Materials;
            var textures = Definition.Textures;

            for (int gIdx = 0; gIdx < geosets.Length; gIdx++)
            {
                var geoset = geosets[gIdx];
                if (geoset.Faces.Length < 3 || geoset.Vertices.Length == 0 || (uint)geoset.MaterialId >= (uint)materials.Length) continue;

                var ga = gIdx < Definition.GeosetAnimsByGeoset.Length ? Definition.GeosetAnimsByGeoset[gIdx] : null;
                float geosetAlpha = ga == null ? 1f : ga.AlphaTrack != null ? EvalFloat(ga.AlphaTrack, 1f) : ga.Alpha;
                if (geosetAlpha <= 0.001f) continue;

                Vector3 geosetColor = Vector3.One;
                if (ga != null)
                {
                    if (ga.ColorTrack != null)
                    {
                        if (!TryEvalVec3(ga.ColorTrack, out geosetColor))
                            geosetColor = (ga.Flags & 2) != 0 ? ga.Color : Vector3.One;
                    }
                    else if ((ga.Flags & 2) != 0) geosetColor = ga.Color;
                }

                var mat = materials[geoset.MaterialId];
                bool skinned = false;
                int vLen = geoset.Vertices.Length;

                for (int lIdx = 0; lIdx < mat.Layers.Length; lIdx++)
                {
                    var layer = mat.Layers[lIdx];
                    float layerAlpha = layer.AlphaTrack != null ? EvalFloat(layer.AlphaTrack, 1f) : layer.Alpha;
                    float alpha = geosetAlpha * layerAlpha * Tint.W * effectAlpha;
                    if (alpha <= 0.001f) continue;

                    int texId = layer.TextureIdTrack != null ? EvalInt(layer.TextureIdTrack, layer.TextureId) : layer.TextureId;
                    if ((uint)texId >= (uint)textures.Count) continue;
                    var tex = textures[texId];
                    // shortcut: ReplaceableId team-color/team-glow procedural textures without an Image path are skipped; FBT duel VFX use explicit textures.
                    if (string.IsNullOrEmpty(tex.NormalizedStem)) continue;

                    if (!skinned) { SkinGeoset(geoset, nodeMats, vLen); skinned = true; }

                    bool hasUvAnim = TryBuildUvTransform(layer.TVertexAnimId, out var uvMat);
                    var uvSet = geoset.UvSets.Length > 0
                        ? geoset.UvSets[(uint)layer.CoordId < (uint)geoset.UvSets.Length ? layer.CoordId : 0]
                        : Array.Empty<Vector2>();
                    var vColor = new Vector4(geosetColor.X * Tint.X, geosetColor.Y * Tint.Y, geosetColor.Z * Tint.Z, Math.Clamp(alpha, 0f, 1f));

                    int triVertCount = (geoset.Faces.Length / 3) * 3;
                    EnsureVertexCapacity(ref vertices, vertexCount + triVertCount);
                    int startVert = vertexCount, dst = startVert;
                    var faces = geoset.Faces;

                    // Reverse (i0, i1, i2) -> (i0, i2, i1) because Source->Unity (x, z, y) reflects handedness (det = -1).
                    for (int f = 0; f + 2 < faces.Length; f += 3)
                    {
                        WriteGeosetVertex(ref vertices[dst++], faces[f], uvSet, hasUvAnim, in uvMat, vColor);
                        WriteGeosetVertex(ref vertices[dst++], faces[f + 2], uvSet, hasUvAnim, in uvMat, vColor);
                        WriteGeosetVertex(ref vertices[dst++], faces[f + 1], uvSet, hasUvAnim, in uvMat, vColor);
                    }
                    vertexCount = dst;
                    AppendDraw(draws, firstDrawIndex, new Wc3DrawCommand
                    {
                        TexturePath = tex.NormalizedStem, TextureFlags = tex.Flags, FilterMode = layer.FilterMode,
                        Shading = layer.Shading, PriorityPlane = mat.PriorityPlane, VertexStart = startVert, VertexCount = dst - startVert,
                    });
                }
            }
        }

        static void WriteGeosetVertex(ref Wc3Vertex dst, int srcIdx, Vector2[] uvSet, bool hasUvAnim, in Matrix4x4 uvMat, Vector4 color)
        {
            dst.Position = scratchPositions[srcIdx];
            dst.Normal = scratchNormals[srcIdx];
            Vector2 uv = (uint)srcIdx < (uint)uvSet.Length ? uvSet[srcIdx] : Vector2.Zero;
            if (hasUvAnim) uv = TransformUv(uv, in uvMat);
            dst.Uv = uv;
            dst.Color = color;
        }

        static Vector2 TransformUv(Vector2 uv, in Matrix4x4 uvMat) =>
            new Vector2(uvMat.M11 * uv.X + uvMat.M21 * uv.Y + uvMat.M41, uvMat.M12 * uv.X + uvMat.M22 * uv.Y + uvMat.M42);

        void SkinGeoset(MdxGeoset geoset, Matrix4x4[] nodeMats, int vLen)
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
                    scratchNormals[v] = SafeNormalize(Vector3.TransformNormal(n, instanceMatrix), Vector3.UnitZ);
                }
                else if (bones.Length == 1)
                {
                    Matrix4x4 bm = GetNodeMatrix(bones[0], nodeMats);
                    scratchPositions[v] = Vector3.Transform(p, bm);
                    scratchNormals[v] = SafeNormalize(Vector3.TransformNormal(n, bm), Vector3.UnitZ);
                }
                else
                {
                    Vector3 sumP = Vector3.Zero, sumN = Vector3.Zero;
                    for (int j = 0; j < bones.Length; j++)
                    {
                        Matrix4x4 bm = GetNodeMatrix(bones[j], nodeMats);
                        sumP += Vector3.Transform(p, bm);
                        sumN += Vector3.TransformNormal(n, bm);
                    }
                    scratchPositions[v] = sumP * (1f / bones.Length);
                    scratchNormals[v] = SafeNormalize(sumN, Vector3.UnitZ);
                }
            }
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
            uvMat = Matrix4x4.CreateTranslation(-center)
                * Matrix4x4.CreateScale(hasS ? s : Vector3.One)
                * Matrix4x4.CreateFromQuaternion(hasR ? r : Quaternion.Identity)
                * Matrix4x4.CreateTranslation(center + (hasT ? t : Vector3.Zero));
            return true;
        }

        void RebuildInstanceMatrix()
        {
            Vector3 f = controlPoint.Forward * scale, l = controlPoint.Left * scale, u = controlPoint.Up * scale, p = controlPoint.Position;
            instanceMatrix = new Matrix4x4(f.X, f.Y, f.Z, 0f, l.X, l.Y, l.Z, 0f, u.X, u.Y, u.Z, 0f, p.X, p.Y, p.Z, 1f);
        }

        void EvaluateNodes()
        {
            var order = Definition.NodeEvalOrder;
            var nodes = Definition.NodesById;
            for (int i = 0; i < order.Length; i++)
            {
                int id = order[i];
                var node = nodes[id];
                bool hasParent = (uint)node.ParentId < (uint)nodes.Length && nodes[node.ParentId] != null;
                Matrix4x4 parentModel = hasParent ? nodeModelMatrices[node.ParentId] : Matrix4x4.Identity;
                Vector3 parentPivot = hasParent ? nodes[node.ParentId].PivotPoint : Vector3.Zero;
                Matrix4x4 modelMat = ComputeLocalNodeMatrix(node) * ApplyInheritFlags(node.Flags, in parentModel, parentPivot);
                nodeModelMatrices[id] = modelMat;
                nodeWorldMatrices[id] = modelMat * instanceMatrix;
            }
            RefreshLiveRibbonHeads();
        }

        void EvaluateNodesWithCamera(Matrix4x4[] dstWorld, Matrix4x4[] dstModel, Vector3 negCamForward, Vector3 camRight, Vector3 camUp)
        {
            var camRot = new Matrix4x4(
                negCamForward.X, negCamForward.Y, negCamForward.Z, 0f,
                camRight.X, camRight.Y, camRight.Z, 0f,
                camUp.X, camUp.Y, camUp.Z, 0f,
                0f, 0f, 0f, 1f);
            bool hasInvInstance = Matrix4x4.Invert(instanceMatrix, out var invInstance);

            var order = Definition.NodeEvalOrder;
            var nodes = Definition.NodesById;
            for (int i = 0; i < order.Length; i++)
            {
                int id = order[i];
                var node = nodes[id];
                bool hasParent = (uint)node.ParentId < (uint)nodes.Length && nodes[node.ParentId] != null;
                Matrix4x4 parentModel = hasParent ? dstModel[node.ParentId] : Matrix4x4.Identity;
                Vector3 parentPivot = hasParent ? nodes[node.ParentId].PivotPoint : Vector3.Zero;
                Matrix4x4 effParentModel = ApplyInheritFlags(node.Flags, in parentModel, parentPivot);
                Matrix4x4 localMat = ComputeLocalNodeMatrix(node);
                Matrix4x4 modelMat = localMat * effParentModel;
                Matrix4x4 effParentWorld = effParentModel * instanceMatrix;
                Matrix4x4 m = localMat * effParentWorld;

                if ((node.Flags & MdxNodeFlags.Billboarded) != 0)
                {
                    Vector3 worldPivot = Vector3.Transform(node.PivotPoint, m);
                    Matrix4x4 invParentRot = Matrix4x4.Decompose(effParentWorld, out _, out var effParentRot, out _)
                        ? Matrix4x4.CreateFromQuaternion(Quaternion.Conjugate(effParentRot))
                        : Matrix4x4.Transpose(ExtractRotationMatrix(in effParentWorld));
                    m *= Matrix4x4.CreateTranslation(-worldPivot) * invParentRot * camRot * Matrix4x4.CreateTranslation(worldPivot);
                    dstModel[id] = hasInvInstance ? m * invInstance : modelMat;
                }
                else if ((node.Flags & (MdxNodeFlags.BillboardedLockX | MdxNodeFlags.BillboardedLockY | MdxNodeFlags.BillboardedLockZ)) != 0)
                {
                    Vector3 worldPivot = Vector3.Transform(node.PivotPoint, m);
                    bool lockX = (node.Flags & MdxNodeFlags.BillboardedLockX) != 0;
                    Vector3 localAxis = lockX ? Vector3.UnitX : (node.Flags & MdxNodeFlags.BillboardedLockY) != 0 ? Vector3.UnitY : Vector3.UnitZ;
                    Vector3 worldAxis = SafeNormalize(Vector3.TransformNormal(localAxis, m), Vector3.Zero);
                    if (worldAxis.LengthSquared() > 1e-12f)
                    {
                        Vector3 rawFrom = Vector3.TransformNormal(lockX ? Vector3.UnitZ : Vector3.UnitX, m);
                        Vector3 fromDir = SafeNormalize(rawFrom - Vector3.Dot(rawFrom, worldAxis) * worldAxis, Vector3.Zero);
                        Vector3 desired = lockX ? camUp : negCamForward;
                        Vector3 proj = desired - Vector3.Dot(desired, worldAxis) * worldAxis;
                        if (fromDir.LengthSquared() > 1e-12f && proj.LengthSquared() > 1e-12f)
                        {
                            Vector3 targetDir = Vector3.Normalize(proj);
                            float cos = Math.Clamp(Vector3.Dot(fromDir, targetDir), -1f, 1f);
                            float sin = Vector3.Dot(worldAxis, Vector3.Cross(fromDir, targetDir));
                            Quaternion q = Quaternion.CreateFromAxisAngle(worldAxis, MathF.Atan2(sin, cos));
                            m *= Matrix4x4.CreateTranslation(-worldPivot) * Matrix4x4.CreateFromQuaternion(q) * Matrix4x4.CreateTranslation(worldPivot);
                        }
                    }
                    dstModel[id] = hasInvInstance ? m * invInstance : modelMat;
                }
                else
                {
                    dstModel[id] = modelMat;
                }
                dstWorld[id] = m;
            }
        }

        Matrix4x4 ComputeLocalNodeMatrix(MdxNode node)
        {
            bool hasT = TryEvalVec3(node.Translation, out var t);
            bool hasR = TryEvalQuat(node.Rotation, out var r);
            bool hasS = TryEvalVec3(node.Scaling, out var s);
            if (!hasT && !hasR && !hasS) return Matrix4x4.Identity;
            if (!hasR && !hasS) return Matrix4x4.CreateTranslation(t);
            Vector3 p = node.PivotPoint;
            return Matrix4x4.CreateTranslation(-p)
                * Matrix4x4.CreateScale(hasS ? s : Vector3.One)
                * Matrix4x4.CreateFromQuaternion(hasR ? r : Quaternion.Identity)
                * Matrix4x4.CreateTranslation(p + (hasT ? t : Vector3.Zero));
        }

        static Matrix4x4 ApplyInheritFlags(MdxNodeFlags flags, in Matrix4x4 parentMat, Vector3 parentPivot)
        {
            const MdxNodeFlags Mask = MdxNodeFlags.DontInheritTranslation | MdxNodeFlags.DontInheritRotation | MdxNodeFlags.DontInheritScaling;
            if ((flags & Mask) == 0 || !Matrix4x4.Decompose(parentMat, out var pScale, out var pRot, out _)) return parentMat;
            Vector3 worldParentPivot = Vector3.Transform(parentPivot, parentMat);
            return Matrix4x4.CreateTranslation(-parentPivot)
                * Matrix4x4.CreateScale((flags & MdxNodeFlags.DontInheritScaling) != 0 ? Vector3.One : pScale)
                * Matrix4x4.CreateFromQuaternion((flags & MdxNodeFlags.DontInheritRotation) != 0 ? Quaternion.Identity : pRot)
                * Matrix4x4.CreateTranslation((flags & MdxNodeFlags.DontInheritTranslation) != 0 ? parentPivot : worldParentPivot);
        }

        void UpdateBounds()
        {
            Vector3 min = new Vector3(float.MaxValue), max = new Vector3(float.MinValue);
            bool any = false;

            if (HasNonZeroExtent(Definition.MinimumExtent, Definition.MaximumExtent))
                ExpandTransformedBox(Definition.MinimumExtent, Definition.MaximumExtent, in instanceMatrix, ref min, ref max, ref any);

            if ((uint)ActiveSequenceIndex < (uint)Definition.Sequences.Count)
            {
                var seq = Definition.Sequences[ActiveSequenceIndex];
                if (HasNonZeroExtent(seq.MinimumExtent, seq.MaximumExtent))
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
                    else if (HasNonZeroExtent(g.MinimumExtent, g.MaximumExtent))
                        ExpandTransformedBox(g.MinimumExtent, g.MaximumExtent, in instanceMatrix, ref min, ref max, ref any);
                }
            }

            ExpandEmitterBounds(ref min, ref max, ref any);

            if (!any) { BoundsMin = BoundsMax = Vector3.Zero; HasBounds = false; return; }
            if (max.X - min.X < 1f) { min.X -= 0.5f; max.X += 0.5f; }
            if (max.Y - min.Y < 1f) { min.Y -= 0.5f; max.Y += 0.5f; }
            if (max.Z - min.Z < 1f) { min.Z -= 0.5f; max.Z += 0.5f; }
            BoundsMin = min;
            BoundsMax = max;
            HasBounds = true;
        }

        static float ExtractMaxAxisScale(in Matrix4x4 m)
        {
            float sx = new Vector3(m.M11, m.M12, m.M13).LengthSquared();
            float sy = new Vector3(m.M21, m.M22, m.M23).LengthSquared();
            float sz = new Vector3(m.M31, m.M32, m.M33).LengthSquared();
            return MathF.Sqrt(MathF.Max(sx, MathF.Max(sy, sz)));
        }

        static bool HasNonZeroExtent(Vector3 min, Vector3 max) => min != Vector3.Zero || max != Vector3.Zero;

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
            right = camera.Right.LengthSquared() > 1e-12f ? Vector3.Normalize(camera.Right) : SafeNormalize(Vector3.Cross(-negForward, up), Vector3.UnitY);
        }

        static Matrix4x4 ExtractRotationMatrix(in Matrix4x4 m)
        {
            Vector3 r0 = SafeNormalize(new Vector3(m.M11, m.M12, m.M13), Vector3.UnitX);
            Vector3 r1 = SafeNormalize(new Vector3(m.M21, m.M22, m.M23), Vector3.UnitY);
            Vector3 r2 = SafeNormalize(new Vector3(m.M31, m.M32, m.M33), Vector3.UnitZ);
            return new Matrix4x4(r0.X, r0.Y, r0.Z, 0f, r1.X, r1.Y, r1.Z, 0f, r2.X, r2.Y, r2.Z, 0f, 0f, 0f, 0f, 1f);
        }

        static Vector3 SafeNormalize(Vector3 v, Vector3 fallback)
        {
            float lenSq = v.LengthSquared();
            return lenSq > 1e-12f ? v * (1f / MathF.Sqrt(lenSq)) : fallback;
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
                    && prev.PriorityPlane == cmd.PriorityPlane
                    && prev.FilterMode == cmd.FilterMode
                    && prev.Shading == cmd.Shading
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
