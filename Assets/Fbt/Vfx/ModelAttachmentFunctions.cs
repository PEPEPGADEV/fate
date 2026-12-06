using System;
using System.Collections.Generic;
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

        public static IParticleModel ResolveModel(ParticleSystem s, bool fromRenderer, int cp)
        {
            if (fromRenderer)
            {
                for (int r = 0; r < s.Definition.Renderers.Count; r++)
                {
                    if (s.Definition.Renderers[r] is RenderModels rm)
                    {
                        for (int m = 0; m < rm.ResolvedModels.Count; m++)
                            if (rm.ResolvedModels[m] != null) return rm.ResolvedModels[m];
                        if (rm.ModelInputControlPoint >= 0)
                        {
                            ref readonly var rc = ref s.ControlPointRef(rm.ModelInputControlPoint);
                            return rc.ModelObject?.Model ?? rc.Model;
                        }
                    }
                }
            }
            if ((uint)cp < ParticleSystem.MaxControlPoints)
            {
                ref readonly var c = ref s.ControlPointRef(cp);
                return c.ModelObject?.Model ?? c.Model;
            }
            return null;
        }

        public static int FindSequenceIndex(IParticleModel model, string name)
        {
            if (model == null || string.IsNullOrEmpty(name)) return -1;
            var seqs = model.Sequences;
            for (int i = 0; i < seqs.Count; i++)
                if (string.Equals(seqs[i], name, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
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
            public readonly SkinPoseCache Skin = new SkinPoseCache();
            public void Reset() { RandomCounter = 0; Skin.Reset(); }
        }

        public CreateOnModel(Kv kv) : base(kv)
        {
            cp = ModelInput.ControlPoint(kv);
            transform = kv.TransformInput("m_transformInput", TransformInput.ControlPoint(kv.Int("m_nControlPointNumber"), true));
            tries = kv.Int("m_nForceInModel");
            volume = kv.Bool("m_bScaleToVolume");
            even = kv.Bool("m_bEvenDistribution");
            desired = kv.FloatInput("m_nDesiredHitbox", -1f);
            hitboxCp = kv.Int("m_nHitboxValueFromControlPointIndex", -1);
            scale = kv.VectorInput("m_vecHitBoxScale", Vector3.One);
            bias = kv.VectorInput("m_vecDirectionBias", Vector3.Zero);
            velocity = kv.Float("m_flBoneVelocity");
            maxVelocity = kv.Float("m_flMaxBoneVelocity");
            set = kv.Str("m_HitboxSetName", "default");
            local = kv.Bool("m_bLocalCoords");
            bones = kv.Bool("m_bUseBones");
            shell = kv.FloatInput("m_flShellSize", 1f);
            mesh = kv.Bool("m_bUseMesh");
            if (mesh) AllocateStateSlot();
        }

        public override bool UsesControlPointModel => true;
        public override bool NeedsBonePose => true;
        public override ulong WrittenFields => Mask(Field.Position) | Mask(Field.PositionPrevious) | Mask(Field.CreationTime)
            | Mask(Field.HitboxIndex) | Mask(Field.HitboxOffsetPosition)
            | (mesh ? Mask(Field.Normal) | Mask(Field.BoneIndices) | Mask(Field.BoneWeights) : 0UL);

        public override void Restart(ParticleSystem s) => s.ResetState(this);

        public override void Initialize(ParticleSystem s, int first)
        {
            ModelHitboxCache cache = null;
            bool cacheChecked = false;
            if (!mesh)
            {
                cache = ModelHitboxCache.Refresh(s, cp, set, bones, volume && !bones);
                cacheChecked = true;
                if (cache == null)
                {
                    var fallbackPos = transform.Next(s).Translation;
                    var fb = s.Particles;
                    var fPos = fb.Vectors(Field.Position);
                    var fPrev = fb.Vectors(Field.PositionPrevious);
                    var fIds = fb.Floats(Field.HitboxIndex);
                    var fOff = fb.Vectors(Field.HitboxOffsetPosition);
                    bool wrPrev = s.IsUnwritten(Field.PositionPrevious), wrIdx = s.IsUnwritten(Field.HitboxIndex), wrOff = s.IsUnwritten(Field.HitboxOffsetPosition);
                    for (int i = first; i < fb.Count; i++)
                    {
                        fPos[i] = fallbackPos;
                        if (wrIdx) fIds[i] = 0f;
                        if (wrOff) fOff[i] = Vector3.Zero;
                        if (wrPrev) fPrev[i] = fallbackPos;
                    }
                    return;
                }
            }
            var direction = bias.Eval(s);
            float shellSize = shell.Eval(s);
            var origin = transform.Next(s);
            int selected = (int)desired.Eval(s);
            var boxScale = scale.Eval(s);
            if (hitboxCp >= 0) selected = (int)s.ControlPointRef(hitboxCp).Position.X;
            if (local) direction = Vector3.TransformNormal(direction, origin);
            var b = s.Particles;
            var positions = b.Vectors(Field.Position);
            var previous = b.Vectors(Field.PositionPrevious);
            var ids = b.Floats(Field.HitboxIndex);
            var offsets = b.Vectors(Field.HitboxOffsetPosition);
            bool prev = s.IsUnwritten(Field.PositionPrevious), index = s.IsUnwritten(Field.HitboxIndex), offset = s.IsUnwritten(Field.HitboxOffsetPosition);
            int halton = s.ParticleNumber(first);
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
                if (!cacheChecked) { cache = ModelHitboxCache.Refresh(s, cp, set, bones, volume && !bones); cacheChecked = true; }
                var p = cache != null
                    ? cache.RandomPoint(s, origin.Translation, tries, selected, boxScale, direction, shellSize, even, volume && !bones, ref halton)
                    : (Position: origin.Translation, Fraction: Vector3.Zero, Index: 0);
                positions[i] = p.Position;
                if (index) ids[i] = p.Index;
                if (offset) offsets[i] = p.Fraction;
                if (!prev) continue;
                previous[i] = p.Position;
                if (cache != null && velocity != 0f && cache.Velocity(p.Index) is Vector3 v)
                {
                    v *= velocity;
                    if (maxVelocity > 0f && v.LengthSquared() > maxVelocity * maxVelocity) v = Vector3.Normalize(v) * maxVelocity;
                    previous[i] -= v * s.PreviousStep;
                }
            }
        }

        bool PickMesh(ParticleSystem s, float shellSize, out Vector3 point, out Vector3 normal, out ulong boneIndices)
        {
            point = normal = Vector3.Zero;
            boneIndices = 0UL;
            if ((uint)cp >= ParticleSystem.MaxControlPoints) return false;
            ref readonly var control = ref s.ControlPointRef(cp);
            var obj = control.ModelObject;
            var model = obj?.Model ?? control.Model;
            var geometry = model?.Geometry;
            int count = geometry?.TriangleCount ?? 0;
            if (count == 0) return false;
            var state = s.State<State>(this);
            Span<int> candidates = stackalloc int[16];
            Span<float> areas = stackalloc float[16];
            float total = 0f;
            for (int i = 0; i < candidates.Length; i++)
            {
                int cand = Math.Min((int)(Random(s, state) * count), count - 1);
                candidates[i] = cand;
                float a0 = Area(geometry, cand);
                areas[i] = a0;
                total += a0;
            }
            float pick = Math.Min(Random(s, state) * total, total);
            int triangle = candidates[0];
            for (int i = 0; i < candidates.Length; i++)
            {
                float area = areas[i];
                if (pick <= area) { triangle = candidates[i]; break; }
                pick -= area;
            }
            state.Skin.Refresh(s.Age, obj, model, geometry);
            int meshIndex = geometry.TriangleWithMeshIndex(triangle, out var data, out int first);
            var pal = state.Skin.GetPalette(meshIndex, data, out int palCount);
            var placement = obj?.Transform ?? control.Transform;
            if (!PMath.SkinVertexPalette(data, data.Triangles[first], state.Skin.Pose, pal, palCount, placement, out var a)
                || !PMath.SkinVertexPalette(data, data.Triangles[first + 1], state.Skin.Pose, pal, palCount, placement, out var b)
                || !PMath.SkinVertexPalette(data, data.Triangles[first + 2], state.Skin.Pose, pal, palCount, placement, out var c)) return false;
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
            return Vector3.Cross(
                mesh.Positions[mesh.Triangles[i + 1]] - mesh.Positions[mesh.Triangles[i]],
                mesh.Positions[mesh.Triangles[i + 2]] - mesh.Positions[mesh.Triangles[i]]).Length() * 0.5f;
        }
    }

    sealed class RadiusFromCPObject : Initializer
    {
        readonly int controlPoint;
        public RadiusFromCPObject(Kv kv) : base(kv) { controlPoint = kv.Int("m_nControlPoint"); }
        public override bool UsesControlPointModel => true;
        public override ulong WrittenFields => Mask(Field.Radius);

        public override void Initialize(ParticleSystem s, int first)
        {
            float radius = s.ControlPointRef(controlPoint).ModelObjectScale * Strength(s);
            var radii = s.Particles.Floats(Field.Radius);
            for (int i = first; i < s.Particles.Count; i++)
            {
                radii[i] = radius;
                s.Random.Next01(); // VRF draws one unused number per particle
            }
        }
    }

    sealed class InitialSequenceFromModel : Initializer
    {
        readonly int controlPoint;
        readonly Field output, outputAnim;
        readonly float inputMin, inputMax, outputMin, outputMax;
        readonly SetMethodKind method;

        public InitialSequenceFromModel(Kv kv) : base(kv)
        {
            controlPoint = kv.Int("m_nControlPointNumber");
            output = kv.Field("m_nFieldOutput", Field.Radius);
            outputAnim = kv.Field("m_nFieldOutputAnim", Field.NoneDisabled);
            inputMin = kv.Float("m_flInputMin");
            inputMax = kv.Float("m_flInputMax", 1f);
            outputMin = kv.Float("m_flOutputMin");
            outputMax = kv.Float("m_flOutputMax", 1f);
            if (Fields.IsAlpha(output)) { outputMin = PMath.Saturate(outputMin); outputMax = PMath.Saturate(outputMax); }
            method = PMath.ParseSetMethod(kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE"));
        }

        public override bool UsesControlPointModel => true;
        public override ulong WrittenFields => Mask(output) | (outputAnim != Field.NoneDisabled ? Mask(outputAnim) : 0);

        public override void Initialize(ParticleSystem s, int first)
        {
            var o = s.ControlPointRef(controlPoint).ModelObject;
            if (o == null) return;
            int sequence = o.SequenceIndex;
            float rate = sequence < 0 ? (outputAnim != Field.NoneDisabled ? 1f : 0f) : o.SequenceRate;
            float value = PMath.RemapValClamped(sequence, inputMin, inputMax, outputMin, outputMax);
            var b = s.Particles;
            if (Fields.IsScalar(output))
            {
                var f = b.Floats(output);
                for (int i = first; i < b.Count; i++)
                {
                    float v = PMath.Apply(method, value, f[i], f[i], s.FrameTime);
                    f[i] = Fields.IsInteger(output) ? (int)v : v;
                }
            }
            if (outputAnim != Field.NoneDisabled && Fields.IsScalar(outputAnim))
            {
                var f = b.Floats(outputAnim);
                for (int i = first; i < b.Count; i++) f[i] = rate;
            }
        }
    }

    sealed class RandomNamedModelSequence : Initializer
    {
        readonly Field field;
        readonly bool modelFromRenderer, shuffle, linear;
        readonly int modelCp;
        readonly string[] names;
        sealed class State : IReusableState
        {
            public bool Init;
            public int Next;
            public int[] Order = Array.Empty<int>();
            public void Reset() { Init = false; Next = 0; }
        }

        public RandomNamedModelSequence(Kv kv) : base(kv)
        {
            field = kv.Field("m_nFieldOutput", Field.SequenceNumber);
            modelFromRenderer = kv.Bool("m_bModelFromRenderer");
            modelCp = ModelInput.ControlPoint(kv);
            shuffle = kv.Bool("m_bShuffle");
            linear = kv.Bool("m_bLinear");
            if (shuffle || linear) AllocateStateSlot();
            var rawNames = kv.List("m_names");
            names = new string[rawNames.Count];
            for (int i = 0; i < rawNames.Count; i++) names[i] = rawNames[i] as string ?? "";
        }

        public override bool UsesControlPointModel => !modelFromRenderer;
        public override ulong WrittenFields => Mask(field);

        public override void Initialize(ParticleSystem s, int first)
        {
            if (!Fields.IsScalar(field)) return;
            int count = Math.Max(1, names.Length);
            var model = ModelInput.ResolveModel(s, modelFromRenderer, modelCp);
            Span<int> resolved = count <= 64 ? stackalloc int[count] : new int[count];
            for (int k = 0; k < count; k++)
            {
                int idx = k < names.Length ? ModelInput.FindSequenceIndex(model, names[k]) : -1;
                resolved[k] = idx >= 0 ? idx : k;
            }

            var vals = s.Particles.Floats(field);
            if (!shuffle && !linear)
            {
                for (int i = first; i < s.Particles.Count; i++)
                    vals[i] = resolved[s.Random.NextIndex(count)];
                return;
            }

            var st = s.State<State>(this);
            if (!st.Init || st.Order.Length != count)
            {
                st.Init = true;
                st.Next = 0;
                if (st.Order.Length != count) st.Order = new int[count];
                for (int k = 0; k < count; k++) st.Order[k] = k;
                if (shuffle) ShuffleOrder(s, st.Order);
            }
            for (int i = first; i < s.Particles.Count; i++)
            {
                if (st.Next >= count)
                {
                    if (shuffle) ShuffleOrder(s, st.Order);
                    st.Next = 0;
                }
                vals[i] = resolved[st.Order[st.Next++]];
            }
        }

        static void ShuffleOrder(ParticleSystem s, int[] order)
        {
            for (int i = order.Length - 1; i > 0; i--)
            {
                int j = s.Random.NextIndex(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
        }
    }

    sealed class RemapParticleCountToNamedModelSequenceScalar : Initializer
    {
        readonly Field field;
        readonly long inputMin, inputMax;
        readonly float outputMin, outputMax, bias;
        readonly bool activeRange, scaleInitial, invert, wrap, modelFromRenderer;
        readonly int scaleCp, scaleCpField, modelCp;
        readonly SetMethodKind method;
        readonly string minName, maxName;
        sealed class State : IReusableState { public int Count; public void Reset() => Count = 0; }

        internal override int ScaleControlPoint => scaleCp;
        public override bool UsesControlPointModel => !modelFromRenderer;
        public override void Restart(ParticleSystem s) => s.ResetState(this);

        public RemapParticleCountToNamedModelSequenceScalar(Kv kv) : base(kv)
        {
            AllocateStateSlot();
            field = kv.Field("m_nFieldOutput", Field.SequenceNumber);
            inputMin = kv.Int("m_nInputMin");
            inputMax = kv.Int("m_nInputMax", 10);
            outputMin = kv.Float("m_flOutputMin", 0f);
            outputMax = kv.Float("m_flOutputMax", 1f);
            activeRange = kv.Bool("m_bActiveRange");
            scaleInitial = kv.Bool("m_bScaleInitialRange");
            invert = kv.Bool("m_bInvert");
            wrap = kv.Bool("m_bWrap");
            bias = kv.Float("m_flRemapBias", 0.5f);
            scaleCp = Math.Clamp(kv.Int("m_nScaleControlPoint", -1), -1, ParticleSystem.MaxControlPoints - 1);
            scaleCpField = Math.Clamp(kv.Int("m_nScaleControlPointField"), -1, 2);
            method = PMath.ParseSetMethod(kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE"));
            modelFromRenderer = kv.Bool("m_bModelFromRenderer");
            modelCp = ModelInput.ControlPoint(kv);
            minName = kv.Str("m_outputMinName", "");
            maxName = kv.Str("m_outputMaxName", "");
        }

        public override ulong WrittenFields => Mask(field);

        public override void Initialize(ParticleSystem s, int first)
        {
            if (!Fields.IsScalar(field)) return;
            var model = ModelInput.ResolveModel(s, modelFromRenderer, modelCp);
            int minSeq = ModelInput.FindSequenceIndex(model, minName);
            int maxSeq = ModelInput.FindSequenceIndex(model, maxName);
            float outMin = minSeq >= 0 ? minSeq : outputMin;
            float outMax = maxSeq >= 0 ? maxSeq : outputMax;
            if (Fields.IsAlpha(field)) { outMin = PMath.Saturate(outMin); outMax = PMath.Saturate(outMax); }

            var b = s.Particles;
            var st = s.State<State>(this);
            long min = inputMin, max = inputMax;
            if (invert) { min = b.Count - inputMax - 1; max = b.Count - inputMin - 1; }
            if (scaleCp >= 0 && scaleCpField != -1)
            {
                var p = s.ControlPointRef(scaleCp).Position;
                float scale = scaleCpField == 0 ? p.X : scaleCpField == 1 ? p.Y : p.Z;
                min = (long)(min * scale);
                max = (long)(max * scale);
            }
            if (activeRange && st.Count > max) return;
            var vals = b.Floats(field);
            for (int i = first; i < b.Count; i++)
            {
                if (!activeRange || (st.Count >= min && st.Count <= max))
                {
                    float v = PMath.RemapValClamped(st.Count, min, max, outMin, outMax);
                    if (bias != 0.5f) v = PMath.Bias(PMath.Saturate(v), bias);
                    float current = vals[i];
                    v = scaleInitial ? current * v : PMath.Apply(method, v, current, current, s.FrameTime);
                    vals[i] = Fields.IsInteger(field) ? (int)v : v;
                }
                st.Count++;
                if (wrap && st.Count > max) st.Count = 0;
            }
        }
    }

    sealed class LockToBone : Operator
    {
        readonly int cp;
        readonly TransformInput transform;
        readonly float fadeStart, fadeEnd, jumpSquared, prevScale;
        readonly string set;
        readonly bool rigid, bones, rigidRotation, lockRotation, lockNormal;
        readonly Field output, outputPrev;
        readonly VectorInput rotation;
        readonly FloatInput rotationLerp;

        public LockToBone(Kv kv) : base(kv)
        {
            cp = ModelInput.ControlPoint(kv);
            transform = kv.TransformInput("m_transformInput", TransformInput.ControlPoint(kv.Int("m_nControlPointNumber"), true));
            fadeStart = kv.Float("m_flLifeTimeFadeStart");
            fadeEnd = kv.Float("m_flLifeTimeFadeEnd");
            float jump = kv.Float("m_flJumpThreshold", 100f);
            jumpSquared = jump * jump;
            prevScale = kv.Float("m_flPrevPosScale", 1f);
            set = kv.Str("m_HitboxSetName", "default");
            rigid = kv.Bool("m_bRigid");
            bones = kv.Bool("m_bUseBones");
            output = kv.Field("m_nFieldOutput", Field.Position);
            outputPrev = kv.Field("m_nFieldOutputPrev", Field.PositionPrevious);
            string rotType = kv.Str("m_nRotationSetType", "PARTICLE_ROTATION_LOCK_NONE");
            lockRotation = rotType != "PARTICLE_ROTATION_LOCK_NONE";
            lockNormal = rotType == "PARTICLE_ROTATION_LOCK_NORMAL";
            rigidRotation = kv.Bool("m_bRigidRotationLock");
            rotation = kv.VectorInput("m_vecRotation", Vector3.Zero);
            rotationLerp = kv.FloatInput("m_flRotLerp", 1f);
        }

        public override bool UsesControlPointModel => true;
        public override bool NeedsBonePose => true;

        public override void Operate(ParticleSystem s, float strength)
        {
            float dt = s.FrameTime;
            if (dt <= 0f) return;
            var cache = ModelHitboxCache.Refresh(s, cp, set, bones);
            if (cache == null || !cache.Stable) return;
            var position = transform.PositionAtTime(s, s.Age);
            var previousPosition = transform.PositionAtTime(s, s.StepStartAge);
            bool jumped = Vector3.DistanceSquared(position, previousPosition) > jumpSquared;
            float end = fadeEnd > 0f ? fadeEnd : 1e20f;
            float inverseFade = fadeEnd > fadeStart ? 1f / (fadeEnd - fadeStart) : 0f;
            float previousScale = jumped ? 1f : prevScale;
            var b = s.Particles;
            var ids = b.Floats(Field.HitboxIndex);
            var offsets = b.Vectors(Field.HitboxOffsetPosition);
            var created = b.Floats(Field.CreationTime);
            float sysAge = s.Age;
            var values = Fields.IsVector(output) ? b.Vectors(output) : null;
            var previous = previousScale != 0f && Fields.IsVector(outputPrev) ? b.Vectors(outputPrev) : null;
            var normals = lockRotation && lockNormal ? b.Vectors(Field.Normal) : null;
            var yaw = lockRotation && !lockNormal ? b.Floats(Field.Yaw) : null;
            var pitch = lockRotation && !lockNormal ? b.Floats(Field.Pitch) : null;
            var roll = lockRotation && !lockNormal ? b.Floats(Field.Roll) : null;
            int nextRotationBlock = 0, lerpBlock = -4;
            bool rotPer = lockRotation && rigidRotation && rotation.IsPerParticle;
            bool rotLerpPer = lockRotation && rigidRotation && rotationLerp.IsPerParticle;
            Quaternion constRotQ = Quaternion.Identity;
            if (lockRotation && rigidRotation && !rotPer)
            {
                var angles = rotation.Eval(s);
                constRotQ = PMath.EulerQuaternion(new Vector3(angles.Y, angles.Z, angles.X));
            }
            float constRotLerp = lockRotation && rigidRotation && !rotLerpPer ? rotationLerp.Eval(s) : 1f;
            for (int i = 0; i < b.Count; i++)
            {
                float age = sysAge - created[i];
                int index = (int)ids[i];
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
                if (!lockRotation) continue;
                var curRot = cache.Current[index].GetRotation();
                var q = rigidRotation ? curRot : curRot * Quaternion.Inverse(cache.Previous[index].GetRotation());
                float blend = step * (rigid ? 1f : weight);
                if (rigidRotation)
                {
                    if (i >= nextRotationBlock) { nextRotationBlock = Math.Min((i / 4 + 1) * 4, b.Count); lerpBlock += 4; }
                    if (rotPer)
                    {
                        var angles = rotation.Eval(s, i);
                        q *= PMath.EulerQuaternion(new Vector3(angles.Y, angles.Z, angles.X));
                    }
                    else q *= constRotQ;
                    blend = rotLerpPer ? rotationLerp.Eval(s, Math.Min(lerpBlock + (i & 3), b.Count - 1)) : constRotLerp;
                }
                if (normals != null)
                {
                    var targetNormal = Vector3.Transform(rigidRotation ? Vector3.UnitX : normals[i], q);
                    normals[i] = Vector3.Lerp(normals[i], targetNormal, blend);
                }
                else
                {
                    var a = PMath.ToEulerRadians(q);
                    yaw[i] = PMath.Lerp(yaw[i], a.Y, blend);
                    pitch[i] = PMath.Lerp(pitch[i], a.X, blend);
                    roll[i] = PMath.Lerp(roll[i], a.Z, blend);
                }
            }
        }
    }

    sealed class MoveToHitbox : Operator
    {
        readonly int cp;
        readonly float lifeStart, lifeEnd, prevPosScale;
        readonly string hitboxSet;
        readonly bool useBones, constant;
        readonly FloatInput interpolation;

        public MoveToHitbox(Kv kv) : base(kv)
        {
            cp = ModelInput.ControlPoint(kv);
            lifeStart = kv.Float("m_flLifeTimeLerpStart");
            lifeEnd = kv.Float("m_flLifeTimeLerpEnd", 1f);
            prevPosScale = kv.Float("m_flPrevPosScale", 1f);
            hitboxSet = kv.Str("m_HitboxSetName", "default");
            useBones = kv.Bool("m_bUseBones");
            constant = kv.Str("m_nLerpType", "HITBOX_LERP_LIFETIME") == "HITBOX_LERP_CONSTANT";
            interpolation = kv.FloatInput("m_flInterpolation", 1f);
        }

        public override bool UsesControlPointModel => true;
        public override bool NeedsBonePose => true;

        public override void Operate(ParticleSystem s, float strength)
        {
            if (cp < 0) return;
            var cache = ModelHitboxCache.Refresh(s, cp, hitboxSet, useBones, false);
            if (cache == null || !cache.Stable) return;
            float end = lifeEnd > 0f ? lifeEnd : 1e20f;
            float invWindow = lifeEnd > lifeStart ? 1f / (lifeEnd - lifeStart) : 0f;
            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var prev = b.Vectors(Field.PositionPrevious);
            var ids = b.Floats(Field.HitboxIndex);
            var offsets = b.Vectors(Field.HitboxOffsetPosition);
            var created = !constant ? b.Floats(Field.CreationTime) : null;
            float sysAge = s.Age;
            bool interpPer = constant && interpolation.IsPerParticle;
            float constFraction = constant && !interpPer ? strength * interpolation.Eval(s) : 0f;
            for (int i = 0; i < b.Count; i++)
            {
                int boxIdx = (int)ids[i];
                if ((uint)boxIdx >= (uint)cache.Count) continue;
                float fraction;
                if (constant)
                {
                    fraction = interpPer ? strength * interpolation.Eval(s, i) : constFraction;
                }
                else
                {
                    float age = sysAge - created[i];
                    if (!(end > age && age > lifeStart)) continue;
                    fraction = (age - lifeStart) * invWindow * strength;
                }
                var goal = cache.Current[boxIdx].PointAt(offsets[i]);
                pos[i] = Vector3.Lerp(pos[i], goal, fraction);
                prev[i] = Vector3.Lerp(prev[i], goal, fraction * prevPosScale);
            }
        }
    }
}
