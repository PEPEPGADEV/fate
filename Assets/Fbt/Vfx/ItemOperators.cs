// Created by ChatGPT/Codex.
using System;
using System.Numerics;

namespace Fbt.Vfx
{
    // Initializers and operators for ported regular shop and Black Market item effects.

    sealed class InitFromParentKilled : Initializer
    {
        readonly Field attribute;
        readonly string eventType;

        public InitFromParentKilled(Kv kv) : base(kv)
        {
            attribute = kv.Field("m_nAttributeToCopy", Field.Position);
            eventType = kv.Str("m_nEventType", "PARTICLE_EVENT_TYPE_KILLED");
        }

        public override ulong WrittenFields => Mask(attribute) | (attribute == Field.Position ? Mask(Field.PositionPrevious) : 0UL);

        public override void Initialize(ParticleSystem s, int first)
        {
            var parent = s.Parent?.Particles;
            var kills = s.ParentKillEvents;
            if (parent == null || kills == null || kills.Count == 0) return;
            var b = s.Particles;
            int emitted = b.Count - first;
            if (emitted <= 0) return;
            for (int k = 0; k < emitted; k++)
            {
                int i = first + k;
                int src = kills[(k * kills.Count) / emitted];
                if (src < 0 || src >= parent.Count) continue;
                InheritParentInitializer.Copy(parent, b, attribute, src, i, 1f);
                if (attribute == Field.Position && s.IsUnwritten(Field.PositionPrevious))
                    b.Vectors(Field.PositionPrevious)[i] = b.Vectors(Field.Position)[i];
            }
        }
    }

    sealed class InitSkinnedPositionFromCPSnapshot : Initializer
    {
        readonly int snapshotCp, cp;
        readonly bool rigid, random, setNormal;
        readonly FloatInput readIndex, increment;

        sealed class State
        {
            public int NextIndex;
            public bool Initialized;
            public float PoseTime = float.NaN;
            public IParticleModelObject Object;
            public IParticleModel Model;
            public Matrix4x4[] Pose = Array.Empty<Matrix4x4>();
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
                        st.PoseTime = s.Age; st.Object = obj; st.Model = skinModel;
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
                                if (!CreateOnModel.Skin(mesh, rem, st.Pose, placement, out var p))
                                    p = Vector3.Transform(mesh.Positions[rem], placement);
                                pos[i] = p;
                                if (writePrev) prev[i] = p;
                                if (normals != null)
                                {
                                    var n = p - placement.Translation;
                                    normals[i] = n.LengthSquared() > 1e-12f ? Vector3.Normalize(n) : Vector3.UnitZ;
                                }
                                break;
                            }
                            rem -= mesh.Positions.Length;
                        }
                    }
                    return;
                }
            }

            // Fallback when no snapshot mesh is bound (e.g. chest bait glow): scatter tightly around CP0.
            var origin = control.Position;
            for (int i = first; i < b.Count; i++)
            {
                var offset = new Vector3(
                    s.Random.Between(-24f, 24f),
                    s.Random.Between(-24f, 24f),
                    s.Random.Between(0f, 36f));
                pos[i] = origin + offset;
                if (writePrev) prev[i] = pos[i];
                if (normals != null)
                    normals[i] = offset.LengthSquared() > 1e-12f ? Vector3.Normalize(offset) : Vector3.UnitZ;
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
            var delta = s.ControlPoint(cp).Position - s.PreviousControlPoint(cp).Position;
            if (delta.LengthSquared() <= 1e-10f) return;
            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var prev = b.Vectors(Field.PositionPrevious);
            for (int i = 0; i < b.Count; i++)
            {
                pos[i] += delta * strength;
                prev[i] += delta * strength;
            }
        }
    }

    sealed class RandomNamedModelSequence : Initializer
    {
        readonly Field field;
        readonly int count;

        public RandomNamedModelSequence(Kv kv) : base(kv)
        {
            field = kv.Field("m_nFieldOutput", Field.SequenceNumber);
            kv.Ignore("m_bModelFromRenderer", "uses renderer model sequence index range");
            kv.Ignore("m_bShuffle", "uniform random selection covers all sequences");
            kv.Ignore("m_bLinear", "uniform random selection covers all sequences");
            var names = kv.List("m_names");
            count = Math.Max(1, names.Count);
        }

        public override ulong WrittenFields => Mask(field);

        public override void Initialize(ParticleSystem s, int first)
        {
            if (!Fields.IsScalar(field)) return;
            var vals = s.Particles.Floats(field);
            for (int i = first; i < s.Particles.Count; i++)
                vals[i] = s.Random.NextIndex(count);
        }
    }

    sealed class RemapParticleCountToNamedModelSequenceScalar : Initializer
    {
        readonly Field field;
        readonly int inputMin, inputMax;
        readonly float outputMin, outputMax;
        readonly bool activeRange;
        readonly string method;

        public RemapParticleCountToNamedModelSequenceScalar(Kv kv) : base(kv)
        {
            field = kv.Field("m_nFieldOutput", Field.SequenceNumber);
            inputMin = kv.Int("m_nInputMin");
            inputMax = kv.Int("m_nInputMax", 10);
            outputMin = kv.Float("m_flOutputMin", 0f);
            outputMax = kv.Float("m_flOutputMax", 1f);
            activeRange = kv.Bool("m_bActiveRange");
            method = kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE");
            kv.Ignore("m_bModelFromRenderer", "sequence indices mapped numerically");
            kv.Ignore("m_outputMinName", "sequence names map to output range");
            kv.Ignore("m_outputMaxName", "sequence names map to output range");
        }

        public override ulong WrittenFields => Mask(field);

        public override void Initialize(ParticleSystem s, int first)
        {
            if (!Fields.IsScalar(field)) return;
            var vals = s.Particles.Floats(field);
            for (int i = first; i < s.Particles.Count; i++)
            {
                int n = s.ParticleNumber(i);
                if (activeRange && (n < inputMin || n > inputMax)) continue;
                float value = Functions.RemapClamped(n, inputMin, inputMax, outputMin, outputMax);
                vals[i] = Functions.Apply(method, value, vals[i], vals[i], s.FrameTime);
            }
        }
    }

    sealed class RemapInitialDirectionToTransformToVector : Initializer
    {
        readonly Field field;
        readonly TransformInput transform;
        readonly float scale, offsetRot;
        readonly Vector3 offsetAxis;
        readonly bool normalize;

        public RemapInitialDirectionToTransformToVector(Kv kv) : base(kv)
        {
            field = kv.Field("m_nFieldOutput", Field.Position);
            transform = kv.TransformInput("m_TransformInput", TransformInput.Cp0);
            scale = kv.Float("m_flScale", 1f);
            offsetRot = kv.Float("m_flOffsetRot");
            offsetAxis = kv.Vec("m_vecOffsetAxis", Vector3.Zero);
            normalize = kv.Bool("m_bNormalize");
        }

        public override ulong WrittenFields => Mask(field);

        public override void Initialize(ParticleSystem s, int first)
        {
            if (!Fields.IsVector(field)) return;
            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var outVec = b.Vectors(field);
            var xform = transform.Next(s);
            var origin = xform.Translation;
            Quaternion rot = offsetRot != 0f && offsetAxis.LengthSquared() > 1e-6f
                ? Quaternion.CreateFromAxisAngle(Vector3.Normalize(offsetAxis), Functions.Deg(offsetRot))
                : Quaternion.Identity;
            for (int i = first; i < b.Count; i++)
            {
                var dir = pos[i] - origin;
                if (normalize)
                    dir = dir.LengthSquared() > 1e-10f ? Vector3.Normalize(dir) : Vector3.UnitZ;
                if (offsetRot != 0f)
                    dir = Vector3.Transform(dir, rot);
                outVec[i] = dir * scale;
            }
        }
    }

    sealed class RemapScalarToVector : Initializer
    {
        readonly Field fieldIn, fieldOut;
        readonly float inputMin, inputMax;
        readonly Vector3 outputMin, outputMax;
        readonly bool localCoords;
        readonly string method;

        public RemapScalarToVector(Kv kv) : base(kv)
        {
            fieldIn = kv.Field("m_nFieldInput", Field.Radius);
            fieldOut = kv.Field("m_nFieldOutput", Field.Color);
            inputMin = kv.Float("m_flInputMin");
            inputMax = kv.Float("m_flInputMax", 1f);
            outputMin = kv.Vec("m_vecOutputMin");
            outputMax = kv.Vec("m_vecOutputMax", Vector3.One);
            localCoords = kv.Bool("m_bLocalCoords");
            method = kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE");
        }

        public override ulong WrittenFields => Mask(fieldOut);

        public override void Initialize(ParticleSystem s, int first)
        {
            if (!Fields.IsScalar(fieldIn) || !Fields.IsVector(fieldOut)) return;
            var b = s.Particles;
            var inp = b.Floats(fieldIn);
            var outVec = b.Vectors(fieldOut);
            var rot = localCoords ? s.ControlPoint(0).Rotation : Matrix4x4.Identity;
            for (int i = first; i < b.Count; i++)
            {
                float t = inputMax == inputMin ? (inp[i] >= inputMax ? 1f : 0f)
                    : Math.Clamp((inp[i] - inputMin) / (inputMax - inputMin), 0f, 1f);
                var val = Vector3.Lerp(outputMin, outputMax, t);
                if (localCoords) val = Vector3.TransformNormal(val, rot);
                val = Functions.ApplyVec(method, val, outVec[i], outVec[i], s.FrameTime);
                if (fieldOut == Field.Color || fieldOut == Field.GlowRgb)
                    val = Vector3.Clamp(val, Vector3.Zero, Vector3.One);
                outVec[i] = val;
            }
        }
    }

    sealed class MoveToHitbox : Operator
    {
        readonly int cp;
        readonly float lifeStart, lifeEnd, prevPosScale;
        readonly string hitboxSet, lerpType;
        readonly bool useBones;
        readonly FloatInput interpolation;

        public MoveToHitbox(Kv kv) : base(kv)
        {
            cp = ModelInput.ControlPoint(kv);
            lifeStart = kv.Float("m_flLifeTimeLerpStart");
            lifeEnd = kv.Float("m_flLifeTimeLerpEnd", 1f);
            prevPosScale = kv.Float("m_flPrevPosScale", 1f);
            hitboxSet = kv.Str("m_HitboxSetName", "default");
            useBones = kv.Bool("m_bUseBones");
            lerpType = kv.Str("m_nLerpType", "HITBOX_LERP_LIFETIME");
            interpolation = kv.FloatInput("m_flInterpolation", 1f);
        }

        public override bool UsesControlPointModel => true;

        public override void Operate(ParticleSystem s, float strength)
        {
            if (cp < 0) return;
            var cache = ModelHitboxCache.Refresh(s, cp, hitboxSet, useBones, false);
            if (cache == null || !cache.Stable) return;
            float end = lifeEnd > 0f ? lifeEnd : 1e20f;
            float invWindow = lifeEnd > lifeStart ? 1f / (lifeEnd - lifeStart) : 0f;
            bool constant = lerpType == "HITBOX_LERP_CONSTANT";
            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var prev = b.Vectors(Field.PositionPrevious);
            var ids = b.Floats(Field.HitboxIndex);
            var offsets = b.Vectors(Field.HitboxOffsetPosition);
            for (int i = 0; i < b.Count; i++)
            {
                int boxIdx = (int)ids[i];
                if ((uint)boxIdx >= (uint)cache.Count) continue;
                float fraction;
                if (constant)
                {
                    fraction = strength * interpolation.Eval(s, i);
                }
                else
                {
                    float age = s.ParticleAge(i);
                    if (!(end > age && age > lifeStart)) continue;
                    fraction = (age - lifeStart) * invWindow * strength;
                }
                var goal = cache.Current[boxIdx].PointAt(offsets[i]);
                pos[i] = Vector3.Lerp(pos[i], goal, fraction);
                prev[i] = Vector3.Lerp(prev[i], goal, fraction * prevPosScale);
            }
        }
    }

    sealed class RemapScalar : Operator
    {
        readonly Field fieldIn, fieldOut;
        readonly float inputMin, inputMax, outputMin, outputMax;
        readonly float startTime, endTime;
        readonly bool activeRange, oldCode;
        readonly string method;

        public RemapScalar(Kv kv) : base(kv)
        {
            fieldIn = kv.Field("m_nFieldInput", Field.Alpha);
            fieldOut = kv.Field("m_nFieldOutput", Field.Radius);
            inputMin = kv.Float("m_flInputMin");
            inputMax = kv.Float("m_flInputMax", 1f);
            outputMin = kv.Float("m_flOutputMin");
            outputMax = kv.Float("m_flOutputMax", 1f);
            if (Fields.IsAlpha(fieldOut))
            {
                outputMin = Math.Clamp(outputMin, 0f, 1f);
                outputMax = Math.Clamp(outputMax, 0f, 1f);
            }
            oldCode = kv.Bool("m_bOldCode");
            startTime = kv.Float("m_flStartTime", -1f);
            endTime = kv.Float("m_flEndTime", -1f);
            activeRange = kv.Bool("m_bActiveRange");
            method = kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE");
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsScalar(fieldIn) || !Fields.IsScalar(fieldOut)) return;
            var b = s.Particles;
            var inp = b.Floats(fieldIn);
            var outVals = b.Floats(fieldOut);
            var initVals = b.InitialFloats(fieldOut);
            var life = b.Floats(Field.LifeDuration);
            var created = b.Floats(Field.CreationTime);
            for (int i = 0; i < b.Count; i++)
            {
                float v = inp[i];
                if (startTime >= 0f && endTime >= startTime && life[i] > 0f)
                {
                    float ageFrac = (s.Age - created[i]) / life[i];
                    if (ageFrac < startTime || ageFrac > endTime) continue;
                }
                if (activeRange && (v < Math.Min(inputMin, inputMax) || v > Math.Max(inputMin, inputMax))) continue;
                float remapped;
                if (oldCode)
                {
                    remapped = inputMin == inputMax && float.IsNaN(v) ? outputMax : Functions.RemapClamped(v, inputMin, inputMax, outputMin, outputMax);
                }
                else
                {
                    float clamped = MathF.Max(inputMin, MathF.Min(inputMax, v));
                    if (inputMin != inputMax)
                        remapped = outputMin + (outputMax - outputMin) * (clamped - inputMin) / (inputMax - inputMin);
                    else if (float.IsNaN(clamped))
                        remapped = outputMin;
                    else
                        remapped = outputMax;
                }
                if (Fields.IsAlpha(fieldOut)) remapped = Math.Clamp(remapped, 0f, 1f);
                float next = Functions.Apply(method, remapped, initVals[i], outVals[i], s.FrameTime);
                outVals[i] = oldCode ? Functions.Lerp(outVals[i], next, strength) : BlendByStrength(outVals[i], next, strength);
            }
        }
    }

    sealed class RemapScalarOnceTimed : Operator
    {
        readonly Field fieldIn, fieldOut;
        readonly float remapTime, inputMin, inputMax, outputMin, outputMax;
        readonly bool proportional;

        sealed class State { public bool Done; }

        public RemapScalarOnceTimed(Kv kv) : base(kv)
        {
            remapTime = kv.Float("m_flRemapTime", 1f);
            proportional = kv.Bool("m_bProportional");
            fieldIn = kv.Field("m_nFieldInput", Field.Alpha);
            fieldOut = kv.Field("m_nFieldOutput", Field.Radius);
            inputMin = kv.Float("m_flInputMin");
            inputMax = kv.Float("m_flInputMax", 1f);
            outputMin = kv.Float("m_flOutputMin");
            outputMax = kv.Float("m_flOutputMax", 1f);
            if (Fields.IsAlpha(fieldOut))
            {
                outputMin = Math.Clamp(outputMin, 0f, 1f);
                outputMax = Math.Clamp(outputMax, 0f, 1f);
            }
        }

        public override void Restart(ParticleSystem s) => s.ResetState(this);

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsScalar(fieldIn) || !Fields.IsScalar(fieldOut)) return;
            var b = s.Particles;
            var inp = b.Floats(fieldIn);
            var outVals = b.Floats(fieldOut);
            if (!proportional)
            {
                var st = s.State<State>(this);
                if (st.Done || s.Age <= remapTime) return;
                st.Done = true;
                for (int i = 0; i < b.Count; i++)
                {
                    float val = Functions.RemapClamped(inp[i], inputMin, inputMax, outputMin, outputMax);
                    outVals[i] = Functions.Lerp(outVals[i], val, strength);
                }
                return;
            }
            var life = b.Floats(Field.LifeDuration);
            for (int i = 0; i < b.Count; i++)
            {
                float lifetime = life[i] + PMath.FloatEpsilon;
                float normAge = s.ParticleAge(i) / lifetime;
                if (normAge > remapTime && s.FrameTime / lifetime + remapTime > normAge)
                {
                    float val = Functions.RemapClamped(inp[i], inputMin, inputMax, outputMin, outputMax);
                    outVals[i] = Functions.Lerp(outVals[i], val, strength);
                }
            }
        }
    }
}
