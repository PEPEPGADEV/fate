// Created by ChatGPT/Codex.
using System;
using System.Numerics;

namespace Fbt.Vfx
{
    static class ModelInput
    {
        public static int ControlPoint(Kv kv)
        {
            int legacy = kv.Int("m_nControlPointNumber");
            var input = kv.SubOrNull("m_modelInput");
            if (input == null) return legacy;
            string type = input.Value.Str("m_nType", "PM_TYPE_CONTROL_POINT");
            input.Value.Ignore("m_NamedValue", "named model values are not supplied by this game or VRF");
            int cp = input.Value.Int("m_nControlPoint");
            return type == "PM_TYPE_CONTROL_POINT" ? cp : -1;
        }
    }

    sealed class CreateOnModel : Initializer
    {
        readonly int cp, tries, hitboxCp;
        readonly TransformInput transform;
        readonly bool volume, even, local, bones, mesh;
        readonly FloatInput desired, shell;
        readonly VectorInput scale, bias;
        readonly float velocity, maxVelocity;
        readonly string set;
        sealed class State : IReusableState
        {
            public int RandomCounter;
            public float PoseTime = float.NaN;
            public IParticleModelObject Object;
            public IParticleModel Model;
            public Matrix4x4[] Pose = Array.Empty<Matrix4x4>();
            public void Reset() { RandomCounter = 0; PoseTime = float.NaN; Object = null; Model = null; }
        }

        public CreateOnModel(Kv kv) : base(kv)
        {
            cp = ModelInput.ControlPoint(kv);
            transform = kv.TransformInput("m_transformInput", TransformInput.ControlPoint(kv.Int("m_nControlPointNumber"), true));
            tries = kv.Int("m_nForceInModel"); volume = kv.Bool("m_bScaleToVolume"); even = kv.Bool("m_bEvenDistribution");
            desired = kv.FloatInput("m_nDesiredHitbox", -1f); hitboxCp = kv.Int("m_nHitboxValueFromControlPointIndex", -1);
            scale = kv.VectorInput("m_vecHitBoxScale", Vector3.One); bias = kv.VectorInput("m_vecDirectionBias", Vector3.Zero);
            velocity = kv.Float("m_flBoneVelocity"); maxVelocity = kv.Float("m_flMaxBoneVelocity");
            set = kv.Str("m_HitboxSetName", "default"); local = kv.Bool("m_bLocalCoords"); bones = kv.Bool("m_bUseBones");
            shell = kv.FloatInput("m_flShellSize", 1f); mesh = kv.Bool("m_bUseMesh");
        }
        public override bool UsesControlPointModel => true;
        public override ulong WrittenFields => Mask(Field.Position) | Mask(Field.PositionPrevious) | Mask(Field.CreationTime)
            | Mask(Field.HitboxIndex) | Mask(Field.HitboxOffsetPosition)
            | (mesh ? Mask(Field.Normal) | Mask(Field.BoneIndices) | Mask(Field.BoneWeights) : 0UL);

        public override void Restart(ParticleSystem s)
        {
            var st = s.State<State>(this);
            st.RandomCounter = 0;
            st.PoseTime = float.NaN;
            st.Object = null;
            st.Model = null;
        }

        public override void Initialize(ParticleSystem s, int first)
        {
            var direction = bias.Eval(s); float shellSize = shell.Eval(s);
            var origin = transform.Next(s); int selected = (int)desired.Eval(s); var boxScale = scale.Eval(s);
            if (hitboxCp >= 0) selected = (int)s.ControlPoint(hitboxCp).Position.X;
            if (local) direction = Vector3.TransformNormal(direction, origin);
            var b = s.Particles; var positions = b.Vectors(Field.Position); var previous = b.Vectors(Field.PositionPrevious);
            var ids = b.Floats(Field.HitboxIndex); var offsets = b.Vectors(Field.HitboxOffsetPosition);
            bool prev = s.IsUnwritten(Field.PositionPrevious), index = s.IsUnwritten(Field.HitboxIndex), offset = s.IsUnwritten(Field.HitboxOffsetPosition);
            int halton = s.ParticleNumber(first);
            ModelHitboxCache cache = null;
            for (int i = first; i < b.Count; i++)
            {
                if (mesh && PickMesh(s, shellSize, out var point, out var normal, out ulong meshBones))
                {
                    positions[i] = point;
                    if (prev) previous[i] = point;
                    if (index) ids[i] = 0f;
                    if (offset) offsets[i] = point;
                    if (s.IsUnwritten(Field.Normal)) b.Vectors(Field.Normal)[i] = normal;
                    if (s.IsUnwritten(Field.BoneIndices)) b.BoneIndices[i] = meshBones;
                    if (s.IsUnwritten(Field.BoneWeights)) b.Vectors(Field.BoneWeights)[i] = Vector3.UnitX;
                    continue;
                }
                if (cache == null) cache = ModelHitboxCache.Refresh(s, cp, set, bones, volume && !bones);
                if (cache == null) continue;
                var p = cache.RandomPoint(s, origin.Translation, tries, selected, boxScale, direction, shellSize, even, volume && !bones, ref halton);
                positions[i] = p.Position;
                if (index) ids[i] = p.Index;
                if (offset) offsets[i] = p.Fraction;
                if (!prev) continue;
                previous[i] = p.Position;
                if (velocity != 0f && cache.Velocity(p.Index) is Vector3 v)
                {
                    v *= velocity;
                    if (maxVelocity > 0f && v.LengthSquared() > maxVelocity * maxVelocity) v = Vector3.Normalize(v) * maxVelocity;
                    previous[i] -= v * s.PreviousStep;
                }
            }
        }

        bool PickMesh(ParticleSystem s, float shellSize, out Vector3 point, out Vector3 normal, out ulong boneIndices)
        {
            point = normal = Vector3.Zero; boneIndices = 0UL;
            if ((uint)cp >= ParticleSystem.MaxControlPoints) return false;
            var control = s.ControlPoint(cp); var obj = control.ModelObject; var model = obj?.Model ?? control.Model;
            var geometry = model?.Geometry; int count = geometry?.TriangleCount ?? 0;
            if (count == 0) return false;
            var state = s.State<State>(this);
            Span<int> candidates = stackalloc int[16]; float total = 0f;
            for (int i = 0; i < candidates.Length; i++)
            {
                candidates[i] = Math.Min((int)(Random(s, state) * count), count - 1);
                total += Area(geometry, candidates[i]);
            }
            float pick = Math.Min(Random(s, state) * total, total); int triangle = candidates[0];
            foreach (int candidate in candidates) { float area = Area(geometry, candidate); if (pick <= area) { triangle = candidate; break; } pick -= area; }
            if (state.PoseTime != s.Age || state.Object != obj || state.Model != model)
            {
                state.PoseTime = s.Age; state.Object = obj; state.Model = model;
                if (state.Pose.Length != geometry.BindPose.Length) state.Pose = new Matrix4x4[geometry.BindPose.Length];
                if (obj != null) obj.GetBonePose(state.Pose); else Array.Copy(geometry.BindPose, state.Pose, state.Pose.Length);
            }
            geometry.Triangle(triangle, out var data, out int first);
            var placement = obj?.Transform ?? control.Transform;
            if (!Skin(data, data.Triangles[first], state.Pose, placement, out var a)
                || !Skin(data, data.Triangles[first + 1], state.Pose, placement, out var b)
                || !Skin(data, data.Triangles[first + 2], state.Pose, placement, out var c)) return false;
            float u = Random(s, state), v = Random(s, state);
            if (u + v > 1f) { u = 1f - u; v = 1f - v; }
            var cross = Vector3.Cross(b - a, c - a);
            normal = cross.LengthSquared() > 0f ? Vector3.Normalize(cross) : Vector3.Zero;
            point = b * u + a * (1f - u - v) + c * v + (shellSize - 1f) * normal;
            int vertex = data.Triangles[first];
            boneIndices = data.Bones.Length > vertex ? data.Bones[vertex] : ulong.MaxValue;
            return true;
        }
        static float Random(ParticleSystem s, State state) => ParticleRandom.ForSample(unchecked(s.Random.Seed + state.RandomCounter++));
        static float Area(ParticleModelGeometry geometry, int triangle)
        {
            geometry.Triangle(triangle, out var mesh, out int i);
            return Vector3.Cross(mesh.Positions[mesh.Triangles[i + 1]] - mesh.Positions[mesh.Triangles[i]],
                mesh.Positions[mesh.Triangles[i + 2]] - mesh.Positions[mesh.Triangles[i]]).Length() * 0.5f;
        }
        internal static bool Skin(ParticleMesh mesh, int vertex, Matrix4x4[] pose, Matrix4x4 transform, out Vector3 point)
        {
            point = Vector3.Zero;
            if ((uint)vertex >= mesh.Positions.Length) return false;
            if (vertex >= mesh.Weights.Length || mesh.Weights[vertex].X <= 0f)
            {
                point = Vector3.Transform(mesh.Positions[vertex], pose.Length > 0 ? pose[0] * transform : transform); return true;
            }
            if (vertex >= mesh.Bones.Length || mesh.InverseBindPose.Length == 0) return false;
            for (int k = 0; k < 4; k++)
            {
                int bone = PackedBones.Get(mesh.Bones[vertex], k); var weights = mesh.Weights[vertex];
                float weight = k == 0 ? weights.X : k == 1 ? weights.Y : k == 2 ? weights.Z : weights.W;
                if (weight > 0f && bone < pose.Length && bone < mesh.InverseBindPose.Length)
                    point += Vector3.Transform(mesh.Positions[vertex], mesh.InverseBindPose[bone] * pose[bone] * transform) * weight;
            }
            return true;
        }
    }

    sealed class LockToBone : Operator
    {
        readonly int cp;
        readonly TransformInput transform;
        readonly float fadeStart, fadeEnd, jumpSquared, prevScale;
        readonly string set, rotationType;
        readonly bool rigid, bones, rigidRotation;
        readonly Field output, outputPrev;
        readonly VectorInput rotation;
        readonly FloatInput rotationLerp;

        public LockToBone(Kv kv) : base(kv)
        {
            cp = ModelInput.ControlPoint(kv);
            transform = kv.TransformInput("m_transformInput", TransformInput.ControlPoint(kv.Int("m_nControlPointNumber"), true));
            fadeStart = kv.Float("m_flLifeTimeFadeStart"); fadeEnd = kv.Float("m_flLifeTimeFadeEnd");
            float jump = kv.Float("m_flJumpThreshold", 100f); jumpSquared = jump * jump;
            prevScale = kv.Float("m_flPrevPosScale", 1f); set = kv.Str("m_HitboxSetName", "default");
            rigid = kv.Bool("m_bRigid"); bones = kv.Bool("m_bUseBones");
            output = kv.Field("m_nFieldOutput", Field.Position); outputPrev = kv.Field("m_nFieldOutputPrev", Field.PositionPrevious);
            rotationType = kv.Str("m_nRotationSetType", "PARTICLE_ROTATION_LOCK_NONE"); rigidRotation = kv.Bool("m_bRigidRotationLock");
            rotation = kv.VectorInput("m_vecRotation", Vector3.Zero); rotationLerp = kv.FloatInput("m_flRotLerp", 1f);
        }

        public override bool UsesControlPointModel => true;

        public override void Operate(ParticleSystem s, float strength)
        {
            float dt = s.FrameTime;
            if (dt <= 0f) return;
            var cache = ModelHitboxCache.Refresh(s, cp, set, bones);
            if (cache == null || !cache.Stable) return;
            var position = transform.Next(s).Translation; var previousPosition = transform.AtTime(s, s.StepStartAge).Translation;
            bool jumped = Vector3.DistanceSquared(position, previousPosition) > jumpSquared;
            float end = fadeEnd > 0f ? fadeEnd : 1e20f;
            float inverseFade = fadeEnd > fadeStart ? 1f / (fadeEnd - fadeStart) : 0f;
            float previousScale = jumped ? 1f : prevScale;
            var b = s.Particles; var ids = b.Floats(Field.HitboxIndex); var offsets = b.Vectors(Field.HitboxOffsetPosition);
            var values = Fields.IsVector(output) ? b.Vectors(output) : null;
            var previous = previousScale != 0f && Fields.IsVector(outputPrev) ? b.Vectors(outputPrev) : null;
            bool locking = rotationType != "PARTICLE_ROTATION_LOCK_NONE", normal = rotationType == "PARTICLE_ROTATION_LOCK_NORMAL";
            int nextRotationBlock = 0, lerpBlock = -4;
            for (int i = 0; i < b.Count; i++)
            {
                float age = s.ParticleAge(i); int index = (int)ids[i];
                if (age >= end && !jumped || (uint)index >= cache.Count) continue;
                float step = MathF.Min(age, dt) / dt;
                float weight = Math.Clamp(1f - MathF.Max(0f, age - fadeStart) * inverseFade, 0f, 1f) * strength;
                var target = cache.Current[index].PointAt(offsets[i]);
                if (rigid)
                {
                    if (values != null) values[i] = target;
                    if (previous != null) previous[i] = target;
                }
                else
                {
                    var delta = (target - cache.Previous[index].PointAt(offsets[i])) * step;
                    if (fadeStart < age && !jumped) delta *= weight;
                    if (values != null) values[i] += delta;
                    if (previous != null) previous[i] += delta * previousScale;
                }
                if (!locking) continue;
                var q = rigidRotation ? cache.Current[index].Rotation : cache.Current[index].Rotation * Quaternion.Inverse(cache.Previous[index].Rotation);
                float blend = step * (rigid ? 1f : weight);
                if (rigidRotation)
                {
                    if (i >= nextRotationBlock) { nextRotationBlock = Math.Min((i / 4 + 1) * 4, b.Count); lerpBlock += 4; }
                    var angles = rotation.Eval(s, i);
                    q *= Euler(new Vector3(angles.Y, angles.Z, angles.X));
                    blend = rotationLerp.Eval(s, Math.Min(lerpBlock + (i & 3), b.Count - 1));
                }
                if (normal)
                {
                    var normals = b.Vectors(Field.Normal);
                    var targetNormal = Vector3.Transform(rigidRotation ? Vector3.UnitX : normals[i], q);
                    normals[i] = Vector3.Lerp(normals[i], targetNormal, blend);
                }
                else
                {
                    var a = ToEuler(q);
                    var yaw = b.Floats(Field.Yaw); var pitch = b.Floats(Field.Pitch); var roll = b.Floats(Field.Roll);
                    yaw[i] = Functions.Lerp(yaw[i], a.Y, blend); pitch[i] = Functions.Lerp(pitch[i], a.X, blend); roll[i] = Functions.Lerp(roll[i], a.Z, blend);
                }
            }
        }

        static Quaternion Euler(Vector3 degrees)
        {
            var r = degrees * (MathF.PI / 360f);
            float sp = MathF.Sin(r.X), cp = MathF.Cos(r.X), sy = MathF.Sin(r.Y), cy = MathF.Cos(r.Y), sr = MathF.Sin(r.Z), cr = MathF.Cos(r.Z);
            return new Quaternion(sr*cp*cy-cr*sp*sy, cr*sp*cy+sr*cp*sy, cr*cp*sy-sr*sp*cy, cr*cp*cy+sr*sp*sy);
        }
        static Vector3 ToEuler(Quaternion q)
        {
            var m = Matrix4x4.CreateFromQuaternion(q);
            float xy = MathF.Sqrt(m.M11*m.M11 + m.M12*m.M12);
            return xy > 0.001f ? new Vector3(MathF.Atan2(-m.M13, xy), MathF.Atan2(m.M12, m.M11), MathF.Atan2(m.M23, m.M33))
                : new Vector3(MathF.Atan2(-m.M13, xy), MathF.Atan2(-m.M21, m.M22), 0f);
        }
    }
}
