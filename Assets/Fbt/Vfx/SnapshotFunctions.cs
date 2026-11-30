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
            public float PoseTime = float.NaN;
            public IParticleModelObject Object;
            public IParticleModel Model;
            public Matrix4x4[] Pose = Array.Empty<Matrix4x4>();
            public void Reset() { NextIndex = 0; Initialized = false; PoseTime = float.NaN; Object = null; Model = null; }
        }

        public InitSkinnedPositionFromCPSnapshot(Kv kv) : base(kv)
        {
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
        public override ulong WrittenFields => Mask(Field.Position) | Mask(Field.PositionPrevious)
            | (setNormal ? Mask(Field.Normal) : 0UL);

        public override void Initialize(ParticleSystem s, int first)
        {
            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var prev = b.Vectors(Field.PositionPrevious);
            bool writePrev = s.IsUnwritten(Field.PositionPrevious);
            var normals = setNormal && s.IsUnwritten(Field.Normal) ? b.Vectors(Field.Normal) : null;
            var control = s.ControlPoint(cp);
            var obj = control.ModelObject;
            var snapControl = s.ControlPoint(snapshotCp);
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
                    if (st.PoseTime != s.Age || st.Object != obj || st.Model != skinModel)
                    {
                        st.PoseTime = s.Age;
                        st.Object = obj;
                        st.Model = skinModel;
                        if (st.Pose.Length != skinGeom.BindPose.Length) st.Pose = new Matrix4x4[skinGeom.BindPose.Length];
                        if (obj != null) obj.GetBonePose(st.Pose);
                        else Array.Copy(skinGeom.BindPose, st.Pose, st.Pose.Length);
                    }
                    for (int i = first; i < b.Count; i++)
                    {
                        int baseIdx = (int)readIndex.Eval(s, i);
                        int step = Math.Max(1, (int)increment.Eval(s, i));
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
                                if (!PMath.SkinVertex(mesh, rem, st.Pose, placement, out var p, rigid))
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
        readonly string snapshotSubset, indexType;
        readonly bool random, setNormal;
        readonly FloatInput readIndex, increment, fullLoopIncrement, startPoint, interpolation;

        sealed class State : IReusableState
        {
            public int RandomCounter;
            public float PoseTime = float.NaN;
            public IParticleModelObject Object;
            public IParticleModel Model;
            public Matrix4x4[] Pose = Array.Empty<Matrix4x4>();
            public void Reset() { RandomCounter = 0; PoseTime = float.NaN; Object = null; Model = null; }
        }

        public MovementSkinnedPositionFromCPSnapshot(Kv kv) : base(kv)
        {
            snapshotCp = Math.Clamp(kv.Int("m_nSnapshotControlPointNumber", 1), 0, ParticleSystem.MaxControlPoints - 1);
            snapshotSubset = kv.Str("m_strSnapshotSubset", "");
            cp = Math.Clamp(kv.Int("m_nControlPointNumber"), 0, ParticleSystem.MaxControlPoints - 1);
            random = kv.Bool("m_bRandom");
            randomSeed = kv.Int("m_nRandomSeed");
            setNormal = kv.Bool("m_bSetNormal");
            // shortcut: .vsnap per-vertex radius column is absent on mesh geometry; upgrade if an effect binds a point-cloud .vsnap.
            kv.Ignore("m_bSetRadius", "mesh geometry carries no per-vertex snapshot radius column");
            indexType = kv.Str("m_nIndexType", "SNAPSHOT_INDEX_INCREMENT");
            readIndex = kv.FloatInput("m_flReadIndex", 0f);
            increment = kv.FloatInput("m_flIncrement", 1f);
            fullLoopIncrement = kv.FloatInput("m_nFullLoopIncrement", 0f);
            startPoint = kv.FloatInput("m_nSnapShotStartPoint", 0f);
            interpolation = kv.FloatInput("m_flInterpolation", 1f);
        }

        public override bool UsesControlPointModel => true;
        public override void Restart(ParticleSystem s) => s.State<State>(this).Reset();

        public override void Operate(ParticleSystem s, float strength)
        {
            int step = (int)increment.Eval(s);
            int loop = (int)fullLoopIncrement.Eval(s);
            int next = (int)startPoint.Eval(s);
            if (!string.IsNullOrEmpty(snapshotSubset)) return;

            var snapControl = s.ControlPoint(snapshotCp);
            var snapModel = snapControl.ModelObject?.Model ?? snapControl.Model;
            var geom = snapModel?.Geometry;
            if (geom == null || geom.Meshes.Length == 0) return;
            int totalVerts = 0;
            for (int m = 0; m < geom.Meshes.Length; m++) totalVerts += geom.Meshes[m].Positions.Length;
            if (totalVerts <= 0) return;

            var skinControl = s.ControlPoint(cp);
            var obj = skinControl.ModelObject;
            var skinModel = obj?.Model ?? skinControl.Model ?? snapModel;
            var skinGeom = skinModel?.Geometry ?? geom;
            var st = s.State<State>(this);
            if (st.PoseTime != s.Age || st.Object != obj || st.Model != skinModel)
            {
                st.PoseTime = s.Age;
                st.Object = obj;
                st.Model = skinModel;
                if (st.Pose.Length != skinGeom.BindPose.Length) st.Pose = new Matrix4x4[skinGeom.BindPose.Length];
                if (obj != null) obj.GetBonePose(st.Pose);
                else Array.Copy(skinGeom.BindPose, st.Pose, st.Pose.Length);
            }
            var placement = obj?.Transform ?? skinControl.Transform;

            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var prev = b.Vectors(Field.PositionPrevious);
            var normals = setNormal ? b.Vectors(Field.Normal) : null;
            bool direct = indexType == "SNAPSHOT_INDEX_DIRECT";

            for (int i = 0; i < b.Count; i++)
            {
                float weight = interpolation.Eval(s, i);
                int row;
                if (direct)
                {
                    int di = (int)readIndex.Eval(s, i);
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

                int local = row;
                ParticleMesh mesh = null;
                for (int m = 0; m < geom.Meshes.Length; m++)
                {
                    int len = geom.Meshes[m].Positions.Length;
                    if (local < len) { mesh = geom.Meshes[m]; break; }
                    local -= len;
                }
                if (mesh == null || !PMath.SkinVertex(mesh, local, st.Pose, placement, out var target)) continue;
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
            var cur = s.ControlPoint(cp);
            var prv = s.PreviousControlPoint(cp);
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
