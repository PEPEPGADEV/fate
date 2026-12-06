using System;
using System.Numerics;

namespace Fbt.Vfx
{
    sealed class InitSkinnedPositionFromCPSnapshot : Initializer
    {
        readonly int snapshotCp, cp;
        readonly bool rigid, random, setNormal;
        readonly FloatInput readIndex, increment;

        sealed class State : IReusableState
        {
            public int NextIndex;
            public bool Initialized;
            public readonly SkinPoseCache Skin = new SkinPoseCache();
            public void Reset() { NextIndex = 0; Initialized = false; Skin.Reset(); }
        }

        public InitSkinnedPositionFromCPSnapshot(Kv kv) : base(kv)
        {
            AllocateStateSlot();
            snapshotCp = kv.Int("m_nSnapshotControlPointNumber", 6);
            cp = kv.Int("m_nControlPointNumber");
            rigid = kv.Bool("m_bRigid");
            random = kv.Bool("m_bRandom");
            setNormal = kv.Bool("m_bSetNormal");
            readIndex = kv.FloatInput("m_flReadIndex", 0f);
            increment = kv.FloatInput("m_flIncrement", 1f);
        }

        public override void Restart(ParticleSystem s) => s.ResetState(this);
        public override bool UsesControlPointModel => true;
        public override bool NeedsBonePose => true;
        public override ulong WrittenFields => Mask(Field.Position) | Mask(Field.PositionPrevious)
            | (setNormal ? Mask(Field.Normal) : 0UL);

        public override void Initialize(ParticleSystem s, int first)
        {
            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var prev = b.Vectors(Field.PositionPrevious);
            bool writePrev = s.IsUnwritten(Field.PositionPrevious);
            var normals = setNormal && s.IsUnwritten(Field.Normal) ? b.Vectors(Field.Normal) : null;
            ref readonly var control = ref s.ControlPointRef(cp);
            var obj = control.ModelObject;
            ref readonly var snapControl = ref s.ControlPointRef(snapshotCp);
            var model = snapControl.ModelObject?.Model ?? snapControl.Model ?? obj?.Model ?? control.Model;
            var geom = model?.Geometry;
            var placement = obj?.Transform ?? control.Transform;

            if (geom != null && geom.Meshes.Length > 0)
            {
                int total = 0;
                for (int m = 0; m < geom.Meshes.Length; m++) total += geom.Meshes[m].Positions.Length;
                if (total > 0)
                {
                    var st = s.State<State>(this);
                    var skinModel = obj?.Model ?? model;
                    var skinGeom = skinModel?.Geometry ?? geom;
                    st.Skin.Refresh(s.Age, obj, skinModel, skinGeom);
                    bool readPer = readIndex.IsPerParticle, incPer = increment.IsPerParticle;
                    int constBase = readPer ? 0 : (int)readIndex.Eval(s);
                    int constStep = incPer ? 1 : Math.Max(1, (int)increment.Eval(s));
                    for (int i = first; i < b.Count; i++)
                    {
                        int baseIdx = readPer ? (int)readIndex.Eval(s, i) : constBase;
                        int step = incPer ? Math.Max(1, (int)increment.Eval(s, i)) : constStep;
                        if (!st.Initialized) { st.Initialized = true; st.NextIndex = baseIdx; }
                        int v = random ? s.Random.NextIndex(total)
                            : readIndex.IsLiteral ? (st.NextIndex % total + total) % total
                            : ((baseIdx + st.NextIndex) % total + total) % total;
                        st.NextIndex += step;
                        int rem = v;
                        for (int m = 0; m < geom.Meshes.Length; m++)
                        {
                            var mesh = geom.Meshes[m];
                            if (rem < mesh.Positions.Length)
                            {
                                var pal = st.Skin.GetPalette(m, mesh, out int palCount);
                                if (!PMath.SkinVertexPalette(mesh, rem, st.Skin.Pose, pal, palCount, placement, out var p, rigid))
                                    p = Vector3.Transform(mesh.Positions[rem], placement);
                                pos[i] = p;
                                if (writePrev) prev[i] = p;
                                if (normals != null) normals[i] = PMath.SafeNormalize(p - placement.Translation, Vector3.UnitZ);
                                break;
                            }
                            rem -= mesh.Positions.Length;
                        }
                    }
                    return;
                }
            }

            var origin = control.Position;
            for (int i = first; i < b.Count; i++)
            {
                var offset = new Vector3(s.Random.Between(-24f, 24f), s.Random.Between(-24f, 24f), s.Random.Between(0f, 36f));
                pos[i] = origin + offset;
                if (writePrev) prev[i] = pos[i];
                if (normals != null) normals[i] = PMath.SafeNormalize(offset, Vector3.UnitZ);
            }
        }
    }

    // shortcut: reads skinned vertices from the model bound to m_nSnapshotControlPointNumber instead of a .vsnap binary; upgrade if an effect binds a non-mesh point-cloud snapshot.
    sealed class MovementSkinnedPositionFromCPSnapshot : Operator
    {
        readonly int snapshotCp, cp, randomSeed;
        readonly string snapshotSubset;
        readonly bool random, setNormal, direct;
        readonly FloatInput readIndex, increment, fullLoopIncrement, startPoint, interpolation;

        sealed class State : IReusableState
        {
            public int RandomCounter;
            public readonly SkinPoseCache Skin = new SkinPoseCache();
            public void Reset() { RandomCounter = 0; Skin.Reset(); }
        }

        public MovementSkinnedPositionFromCPSnapshot(Kv kv) : base(kv)
        {
            AllocateStateSlot();
            snapshotCp = Math.Clamp(kv.Int("m_nSnapshotControlPointNumber", 1), 0, ParticleSystem.MaxControlPoints - 1);
            snapshotSubset = kv.Str("m_strSnapshotSubset", "");
            cp = Math.Clamp(kv.Int("m_nControlPointNumber"), 0, ParticleSystem.MaxControlPoints - 1);
            random = kv.Bool("m_bRandom");
            randomSeed = kv.Int("m_nRandomSeed");
            setNormal = kv.Bool("m_bSetNormal");
            // shortcut: .vsnap per-vertex radius column is absent on mesh geometry; upgrade if an effect binds a point-cloud .vsnap.
            kv.Ignore("m_bSetRadius", "mesh geometry carries no per-vertex snapshot radius column");
            direct = kv.Str("m_nIndexType", "SNAPSHOT_INDEX_INCREMENT") == "SNAPSHOT_INDEX_DIRECT";
            readIndex = kv.FloatInput("m_flReadIndex", 0f);
            increment = kv.FloatInput("m_flIncrement", 1f);
            fullLoopIncrement = kv.FloatInput("m_nFullLoopIncrement", 0f);
            startPoint = kv.FloatInput("m_nSnapShotStartPoint", 0f);
            interpolation = kv.FloatInput("m_flInterpolation", 1f);
        }

        public override bool UsesControlPointModel => true;
        public override bool NeedsBonePose => true;
        public override void Restart(ParticleSystem s) => s.ResetState(this);

        public override void Operate(ParticleSystem s, float strength)
        {
            int step = (int)increment.Eval(s);
            int loop = (int)fullLoopIncrement.Eval(s);
            int next = (int)startPoint.Eval(s);
            if (!string.IsNullOrEmpty(snapshotSubset)) return;

            ref readonly var snapControl = ref s.ControlPointRef(snapshotCp);
            var snapModel = snapControl.ModelObject?.Model ?? snapControl.Model;
            var geom = snapModel?.Geometry;
            if (geom == null || geom.Meshes.Length == 0) return;
            int totalVerts = 0;
            for (int m = 0; m < geom.Meshes.Length; m++) totalVerts += geom.Meshes[m].Positions.Length;
            if (totalVerts <= 0) return;

            ref readonly var skinControl = ref s.ControlPointRef(cp);
            var obj = skinControl.ModelObject;
            var skinModel = obj?.Model ?? skinControl.Model ?? snapModel;
            var skinGeom = skinModel?.Geometry ?? geom;
            var st = s.State<State>(this);
            st.Skin.Refresh(s.Age, obj, skinModel, skinGeom);
            var placement = obj?.Transform ?? skinControl.Transform;

            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var prev = b.Vectors(Field.PositionPrevious);
            var normals = setNormal ? b.Vectors(Field.Normal) : null;
            bool interpPer = interpolation.IsPerParticle, readPer = direct && readIndex.IsPerParticle;
            float constWeight = interpPer ? 0f : interpolation.Eval(s);
            int constDirectIdx = direct && !readPer ? (int)readIndex.Eval(s) : 0;

            for (int i = 0; i < b.Count; i++)
            {
                float weight = interpPer ? interpolation.Eval(s, i) : constWeight;
                int row;
                if (direct)
                {
                    int di = readPer ? (int)readIndex.Eval(s, i) : constDirectIdx;
                    row = (int)((uint)di % (uint)totalVerts);
                }
                else if (random)
                {
                    row = (int)(totalVerts * s.Random.NextOrSeeded(randomSeed, ref st.RandomCounter));
                }
                else
                {
                    int raw = next >= totalVerts ? next + loop * (next / totalVerts) : next;
                    row = ((raw % totalVerts) + totalVerts) % totalVerts;
                    next = row + step;
                }
                if ((uint)row >= (uint)totalVerts) continue;

                int local = row, meshIdx = -1;
                ParticleMesh mesh = null;
                for (int m = 0; m < geom.Meshes.Length; m++)
                {
                    int len = geom.Meshes[m].Positions.Length;
                    if (local < len) { mesh = geom.Meshes[m]; meshIdx = m; break; }
                    local -= len;
                }
                if (mesh == null) continue;
                var pal = st.Skin.GetPalette(meshIdx, mesh, out int palCount);
                if (!PMath.SkinVertexPalette(mesh, local, st.Skin.Pose, pal, palCount, placement, out var target)) continue;
                pos[i] = Vector3.Lerp(pos[i], target, weight);
                prev[i] = Vector3.Lerp(prev[i], target, weight);
                if (normals != null)
                {
                    var n = PMath.SafeNormalize(target - placement.Translation, Vector3.UnitZ);
                    normals[i] = Vector3.Lerp(normals[i], n, weight);
                }
            }
        }
    }

    sealed class SnapshotRigidSkinToBones : Operator
    {
        readonly bool transformNormals, transformRadii;
        readonly int cp;

        public SnapshotRigidSkinToBones(Kv kv) : base(kv)
        {
            transformNormals = kv.Bool("m_bTransformNormals");
            transformRadii = kv.Bool("m_bTransformRadii");
            cp = kv.Int("m_nControlPointNumber");
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            ref readonly var cur = ref s.ControlPointRef(cp);
            ref readonly var prv = ref s.PreviousControlPointRef(cp);
            var delta = (cur.Position - prv.Position) * strength;
            bool movePos = delta.LengthSquared() > 1e-10f;
            bool rotChanged = transformNormals && cur.Rotation != prv.Rotation;
            float scaleRatio = 1f;
            if (transformRadii)
            {
                float curScale = MathF.Max(cur.Forward.Length(), MathF.Max(cur.Left.Length(), cur.Up.Length()));
                float prvScale = MathF.Max(prv.Forward.Length(), MathF.Max(prv.Left.Length(), prv.Up.Length()));
                if (prvScale > 1e-6f && curScale > 1e-6f) scaleRatio = PMath.Lerp(1f, curScale / prvScale, strength);
            }
            bool scaleChanged = MathF.Abs(scaleRatio - 1f) > 1e-5f;
            if (!movePos && !rotChanged && !scaleChanged) return;

            var rotDelta = rotChanged && Matrix4x4.Invert(prv.Rotation, out var invPrv) ? invPrv * cur.Rotation : Matrix4x4.Identity;
            var b = s.Particles;
            var pos = movePos ? b.Vectors(Field.Position) : null;
            var prev = movePos ? b.Vectors(Field.PositionPrevious) : null;
            var normals = rotChanged ? b.Vectors(Field.Normal) : null;
            var radii = scaleChanged ? b.Floats(Field.Radius) : null;
            for (int i = 0; i < b.Count; i++)
            {
                if (movePos) { pos[i] += delta; prev[i] += delta; }
                if (rotChanged) normals[i] = PMath.SafeNormalize(Vector3.Lerp(normals[i], Vector3.TransformNormal(normals[i], rotDelta), strength), normals[i]);
                if (scaleChanged) radii[i] *= scaleRatio;
            }
        }
    }
}
