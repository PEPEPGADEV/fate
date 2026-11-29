// Created by ChatGPT/Codex.
using System;
using System.Numerics;

namespace Fbt.Vfx
{
    // Pre-emission, initializers, and operators ported from ValveResourceFormat (MIT) for Masters and Command Seals.

    sealed class PlayEndCapWhenFinished : PreEmissionOperator
    {
        readonly bool fireOnEmissionEnd, includeChildren;
        sealed class State { public bool Fired; }

        public PlayEndCapWhenFinished(Kv kv) : base(kv)
        {
            fireOnEmissionEnd = kv.Bool("m_bFireOnEmissionEnd");
            includeChildren = kv.Bool("m_bIncludeChildren", true);
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            var st = s.State<State>(this);
            if (st.Fired || !s.HasFinishedEmitting(fireOnEmissionEnd, includeChildren)) return;
            st.Fired = true;
            s.EndCap();
        }
    }

    sealed class SetCPOrientationToPointAtCP : PreEmissionOperator
    {
        readonly int inputCp, outputCp;
        readonly FloatInput interpolation;
        readonly bool orientation2D, avoidSingularity, pointAway;

        public SetCPOrientationToPointAtCP(Kv kv) : base(kv)
        {
            inputCp = kv.Int("m_nInputCP", 1);
            outputCp = kv.Int("m_nOutputCP");
            interpolation = kv.FloatInput("m_flInterpolation", 1f);
            orientation2D = kv.Bool("m_b2DOrientation");
            avoidSingularity = kv.Bool("m_bAvoidSingularity");
            pointAway = kv.Bool("m_bPointAway");
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (inputCp == outputCp) return;
            float amount = interpolation.Eval(s);
            var output = s.ControlPoint(outputCp);
            var target = s.ControlPoint(inputCp).Position;
            if (orientation2D) target.Z = output.Position.Z;

            var dir = pointAway ? output.Position - target : target - output.Position;
            var forward = dir.LengthSquared() > 1e-20f ? Vector3.Normalize(dir) : Vector3.UnitZ;
            Vector3 left, up;
            if (avoidSingularity)
            {
                var guess = Init.SafeNormalize(new Vector3((1f - forward.Z) * (forward.Y * forward.Y) + forward.Z, 0f, -forward.X));
                left = Init.SafeNormalize(guess - forward * Vector3.Dot(guess, forward));
                up = Vector3.Cross(forward, left);
            }
            else if (MathF.Abs(forward.X) < 0.001f && MathF.Abs(forward.Y) < 0.001f)
            {
                left = Vector3.UnitY;
                up = new Vector3(-forward.Z, 0f, 0f);
            }
            else
            {
                var right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitZ));
                left = -right;
                up = Vector3.Normalize(Vector3.Cross(right, forward));
            }

            var curQ = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(output.Rotation));
            var dstQ = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(new Matrix4x4(
                forward.X, forward.Y, forward.Z, 0f,
                left.X, left.Y, left.Z, 0f,
                up.X, up.Y, up.Z, 0f,
                0f, 0f, 0f, 1f)));
            var m = Matrix4x4.CreateFromQuaternion(Quaternion.Slerp(curQ, dstQ, amount));
            s.SetControlPointOrientation(outputCp,
                new Vector3(m.M11, m.M12, m.M13),
                new Vector3(m.M21, m.M22, m.M23),
                new Vector3(m.M31, m.M32, m.M33));
        }
    }

    sealed class SetControlPointPositions : PreEmissionOperator
    {
        readonly int cp1, cp2, cp3, cp4, headCp;
        readonly Vector3 pos1, pos2, pos3, pos4;
        readonly bool setOnce, useWorld, orient;
        sealed class Done { public bool Value; }

        public SetControlPointPositions(Kv kv) : base(kv)
        {
            cp1 = kv.Int("m_nCP1", 1); pos1 = kv.Vec("m_vecCP1Pos", new Vector3(128f, 0f, 0f));
            cp2 = kv.Int("m_nCP2", 2); pos2 = kv.Vec("m_vecCP2Pos", new Vector3(0f, 128f, 0f));
            cp3 = kv.Int("m_nCP3", 3); pos3 = kv.Vec("m_vecCP3Pos", new Vector3(-128f, 0f, 0f));
            cp4 = kv.Int("m_nCP4", 4); pos4 = kv.Vec("m_vecCP4Pos", new Vector3(0f, -128f, 0f));
            setOnce = kv.Bool("m_bSetOnce");
            useWorld = kv.Bool("m_bUseWorldLocation");
            headCp = kv.Int("m_nHeadLocation");
            orient = kv.Bool("m_bOrient");
        }

        public override void Restart(ParticleSystem s) => s.ResetState(this);

        public override void Operate(ParticleSystem s, float strength)
        {
            if (setOnce)
            {
                var st = s.State<Done>(this);
                if (st.Value) return;
                st.Value = true;
            }
            if (useWorld)
            {
                s.SetControlPointPosition(cp1, pos1);
                s.SetControlPointPosition(cp2, pos2);
                s.SetControlPointPosition(cp3, pos3);
                s.SetControlPointPosition(cp4, pos4);
                return;
            }
            var head = s.ControlPoint(headCp);
            var t = head.Transform;
            s.SetControlPointPosition(cp1, Vector3.Transform(pos1, t));
            s.SetControlPointPosition(cp2, Vector3.Transform(pos2, t));
            s.SetControlPointPosition(cp3, Vector3.Transform(pos3, t));
            s.SetControlPointPosition(cp4, Vector3.Transform(pos4, t));
            if (orient)
            {
                s.SetControlPointOrientation(cp1, head.Forward, head.Left, head.Up);
                s.SetControlPointOrientation(cp2, head.Forward, head.Left, head.Up);
                s.SetControlPointOrientation(cp3, head.Forward, head.Left, head.Up);
                s.SetControlPointOrientation(cp4, head.Forward, head.Left, head.Up);
            }
        }
    }

    sealed class SetParentControlPointsToChildCP : PreEmissionOperator
    {
        readonly int childGroupId, childCp, numCps, firstSource;
        readonly bool setOrientation;

        public SetParentControlPointsToChildCP(Kv kv) : base(kv)
        {
            childGroupId = kv.Int("m_nChildGroupID");
            childCp = kv.Int("m_nChildControlPoint");
            numCps = kv.Int("m_nNumControlPoints", 1);
            firstSource = kv.Int("m_nFirstSourcePoint");
            setOrientation = kv.Bool("m_bSetOrientation");
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            int remaining = Math.Min(numCps, s.Children.Count);
            int source = firstSource;
            for (int i = 0; i < s.Children.Count && remaining > 0; i++)
            {
                var child = s.Children[i];
                if (child.Definition.GroupId != childGroupId) continue;
                var sp = s.ControlPoint(source);
                child.SetControlPointPosition(childCp, sp.Position);
                if (setOrientation) child.SetControlPointOrientation(childCp, sp.Forward, sp.Left, sp.Up);
                remaining--;
                source++;
            }
        }
    }

    sealed class AgeNoise : Initializer
    {
        readonly bool absVal, absValInv;
        readonly float offset, ageMin, ageMax, noiseScale, noiseScaleLoc;
        readonly Vector3 offsetLoc;

        public AgeNoise(Kv kv) : base(kv)
        {
            absVal = kv.Bool("m_bAbsVal");
            absValInv = kv.Bool("m_bAbsValInv");
            offset = kv.Float("m_flOffset");
            ageMin = kv.Float("m_flAgeMin");
            ageMax = kv.Float("m_flAgeMax", 1f);
            noiseScale = kv.Float("m_flNoiseScale", 1f);
            noiseScaleLoc = kv.Float("m_flNoiseScaleLoc", 1f);
            offsetLoc = kv.Vec("m_vecOffsetLoc");
        }

        public override ulong WrittenFields => Mask(Field.CreationTime);

        public override void Initialize(ParticleSystem s, int first)
        {
            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var created = b.Floats(Field.CreationTime);
            var life = b.Floats(Field.LifeDuration);
            float absScale = absVal ? 1f : 0.5f;
            float span = ageMax - ageMin;
            for (int i = first; i < b.Count; i++)
            {
                var sample = (pos[i] + offsetLoc) * noiseScaleLoc + new Vector3((created[i] + offset) * noiseScale);
                float noise = Noise.Value3D(sample);
                float norm = absVal ? MathF.Abs(noise) : noise;
                if (absValInv) norm = 1f - norm;
                float frac = PMath.ClampToUnit(ageMin + (1f - absScale) * span + absScale * span * norm);
                created[i] -= frac * life[i];
            }
        }
    }

    sealed class InheritVelocity : Initializer
    {
        readonly int cp;
        readonly float velocityScale;

        public InheritVelocity(Kv kv) : base(kv)
        {
            cp = Math.Clamp(kv.Int("m_nControlPointNumber"), 0, ParticleSystem.MaxControlPoints - 1);
            velocityScale = kv.Float("m_flVelocityScale", 1f);
        }

        public override ulong WrittenFields => Mask(Field.PositionPrevious);

        public override void Initialize(ParticleSystem s, int first)
        {
            if (s.FrameTime <= 0f) return;
            var step = (s.ControlPoint(cp).Position - s.PreviousControlPoint(cp).Position) * (s.PreviousStep / s.FrameTime);
            if (step.LengthSquared() >= 10000f) return;
            var scaled = step * velocityScale;
            var prev = s.Particles.Vectors(Field.PositionPrevious);
            for (int i = first; i < s.Particles.Count; i++) prev[i] -= scaled;
        }
    }

    sealed class RemapInitialTransformDirectionToRotation : Initializer
    {
        readonly TransformInput transform;
        readonly Field output;
        readonly float offsetRot;
        readonly int component;
        readonly bool useEulerComponent, addPi;

        public RemapInitialTransformDirectionToRotation(Kv kv, int behaviorVersion) : base(kv)
        {
            transform = kv.TransformInput("m_TransformInput", TransformInput.Cp0);
            output = kv.Field("m_nFieldOutput", Field.Yaw);
            offsetRot = kv.Float("m_flOffsetRot");
            component = kv.Int("m_nComponent", 1);
            useEulerComponent = behaviorVersion >= 7;
            addPi = behaviorVersion < 4;
        }

        public override ulong WrittenFields => Mask(output);

        public override void Initialize(ParticleSystem s, int first)
        {
            float offset = Functions.Deg(offsetRot);
            var rot = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(transform.Next(s)));
            float value;
            if (useEulerComponent)
            {
                var angles = Init.ToEulerAngles(rot);
                float comp = component == 0 ? angles.X : component == 1 ? angles.Y : angles.Z;
                value = offset - Functions.Deg(comp);
            }
            else
            {
                var forward = Vector3.Transform(Vector3.UnitX, rot);
                value = offset + MathF.Atan2(forward.Y, forward.X) + (addPi ? MathF.PI : 0f);
            }
            if (!Fields.IsScalar(output)) return;
            var o = s.Particles.Floats(output);
            float stored = Fields.IsInteger(output) ? (int)value : value;
            for (int i = first; i < s.Particles.Count; i++) o[i] = stored;
        }
    }

    sealed class CycleScalar : Operator
    {
        readonly Field dest;
        readonly float startValue, endValue, cycleTime;
        readonly bool doNotRepeat, synchronize;
        readonly int cpScale, cpFieldMin, cpFieldMax;
        readonly string method;
        internal int ScaleControlPoint => cpScale;

        public CycleScalar(Kv kv) : base(kv)
        {
            dest = kv.Field("m_nDestField", Field.Alpha);
            startValue = kv.Float("m_flStartValue");
            endValue = kv.Float("m_flEndValue", 1f);
            cycleTime = kv.Float("m_flCycleTime", 1f);
            doNotRepeat = kv.Bool("m_bDoNotRepeatCycle");
            synchronize = kv.Bool("m_bSynchronizeParticles");
            cpScale = Math.Clamp(kv.Int("m_nCPScale", -1), -1, ParticleSystem.MaxControlPoints);
            cpFieldMin = Math.Clamp(kv.Int("m_nCPFieldMin"), -1, 2);
            cpFieldMax = Math.Clamp(kv.Int("m_nCPFieldMax"), -1, 2);
            method = kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE");
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsScalar(dest)) return;
            float start = startValue, end = endValue;
            if (cpScale >= 0)
            {
                var p = s.ControlPoint(cpScale).Position;
                if (cpFieldMin >= 0) start *= cpFieldMin == 0 ? p.X : cpFieldMin == 1 ? p.Y : p.Z;
                if (cpFieldMax >= 0) end *= cpFieldMax == 0 ? p.X : cpFieldMax == 1 ? p.Y : p.Z;
            }
            float rate = 1f / MathF.Max(PMath.FloatEpsilon, cycleTime);
            float clamp = doNotRepeat ? cycleTime : float.MaxValue;
            if (doNotRepeat) rate *= 0.5f;

            var b = s.Particles;
            var o = b.Floats(dest);
            var init = b.InitialFloats(dest);
            for (int i = 0; i < b.Count; i++)
            {
                float t = synchronize ? s.Age : s.ParticleAge(i);
                float phase = MathF.Min(t, clamp) * rate;
                phase -= MathF.Truncate(phase);
                float triangle = 2f * MathF.Min(phase, 1f - phase);
                float value = PMath.Lerp(start, end, triangle);
                o[i] = PMath.SetMethod(method, value, init[i], o[i], s.FrameTime);
            }
        }
    }

    sealed class DistanceCull : Operator
    {
        readonly int cp;
        readonly Vector3 pointOffset;
        readonly FloatInput distance;
        readonly bool cullInside;
        readonly Field attribute;

        public DistanceCull(Kv kv) : base(kv)
        {
            cp = kv.Int("m_nControlPoint");
            pointOffset = kv.Vec("m_vecPointOffset");
            distance = kv.FloatInput("m_flDistance", 0f);
            cullInside = kv.Bool("m_bCullInside");
            attribute = kv.Field("m_nAttribute", Field.Position);
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsVector(attribute)) return;
            float r = distance.Eval(s), r2 = r * r;
            var center = s.ControlPoint(cp).Position + pointOffset;
            var b = s.Particles;
            var vals = b.Vectors(attribute);
            for (int i = 0; i < b.Count; i++)
            {
                float d2 = Vector3.DistanceSquared(vals[i], center);
                if (cullInside ? d2 < r2 : d2 > r2) b.Kill(i);
            }
        }
    }

    sealed class MovementRotateParticleAroundAxis : Operator
    {
        readonly VectorInput rotAxis;
        readonly FloatInput rotRate;
        readonly TransformInput transform;
        readonly bool localSpace;

        public MovementRotateParticleAroundAxis(Kv kv) : base(kv)
        {
            rotAxis = kv.VectorInput("m_vecRotAxis", Vector3.UnitZ);
            rotRate = kv.FloatInput("m_flRotRate", 180f);
            transform = kv.TransformInput("m_TransformInput", TransformInput.ControlPoint(Math.Max(0, kv.Int("m_nCP")), true));
            localSpace = kv.Bool("m_bLocalSpace");
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            float angle = Functions.Deg(rotRate.Eval(s)) * s.FrameTime;
            var rawAxis = rotAxis.Eval(s);
            var axis = rawAxis.LengthSquared() > 1e-12f ? Vector3.Normalize(rawAxis) : Vector3.UnitZ;
            var t = transform.Next(s);
            if (localSpace)
            {
                axis = Vector3.TransformNormal(axis, t);
                axis = axis.LengthSquared() > 1e-12f ? Vector3.Normalize(axis) : Vector3.UnitZ;
            }
            var center = t.Translation;
            var rot = Matrix4x4.CreateFromAxisAngle(axis, angle);
            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var prev = b.Vectors(Field.PositionPrevious);
            for (int i = 0; i < b.Count; i++)
            {
                var rp = center + Vector3.Transform(pos[i] - center, rot);
                var rprev = center + Vector3.Transform(prev[i] - center, rot);
                pos[i] = Vector3.Lerp(pos[i], rp, strength);
                prev[i] = Vector3.Lerp(prev[i], rprev, strength);
            }
        }
    }

    /// <summary>
    /// VRF MovementSkinnedPositionFromCPSnapshot: pulls particles toward skinned vertices on the model bound to
    /// m_nSnapshotControlPointNumber, deformed by the live skeleton pose on m_nControlPointNumber.
    /// </summary>
    // shortcut: reads skinned vertices from the model bound to m_nSnapshotControlPointNumber instead of a .vsnap binary; upgrade if an effect binds a non-mesh point-cloud snapshot.
    sealed class MovementSkinnedPositionFromCPSnapshot : Operator
    {
        readonly int snapshotCp, cp, randomSeed;
        readonly string snapshotSubset, indexType;
        readonly bool random, setNormal, setRadius;
        readonly FloatInput readIndex, increment, fullLoopIncrement, startPoint, interpolation;

        sealed class State
        {
            public int RandomCounter;
            public float PoseTime = float.NaN;
            public IParticleModelObject Object;
            public IParticleModel Model;
            public Matrix4x4[] Pose = Array.Empty<Matrix4x4>();
        }

        public MovementSkinnedPositionFromCPSnapshot(Kv kv) : base(kv)
        {
            snapshotCp = Math.Clamp(kv.Int("m_nSnapshotControlPointNumber", 1), 0, ParticleSystem.MaxControlPoints - 1);
            snapshotSubset = kv.Str("m_strSnapshotSubset", "");
            cp = Math.Clamp(kv.Int("m_nControlPointNumber"), 0, ParticleSystem.MaxControlPoints - 1);
            random = kv.Bool("m_bRandom");
            randomSeed = kv.Int("m_nRandomSeed");
            setNormal = kv.Bool("m_bSetNormal");
            setRadius = kv.Bool("m_bSetRadius");
            indexType = kv.Str("m_nIndexType", "SNAPSHOT_INDEX_INCREMENT");
            readIndex = kv.FloatInput("m_flReadIndex", 0f);
            increment = kv.FloatInput("m_flIncrement", 1f);
            fullLoopIncrement = kv.FloatInput("m_nFullLoopIncrement", 0f);
            startPoint = kv.FloatInput("m_nSnapShotStartPoint", 0f);
            interpolation = kv.FloatInput("m_flInterpolation", 1f);
        }

        public override bool UsesControlPointModel => true;

        public override void Restart(ParticleSystem s)
        {
            var st = s.State<State>(this);
            st.RandomCounter = 0;
            st.PoseTime = float.NaN;
            st.Object = null;
            st.Model = null;
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            int step = (int)increment.Eval(s);
            int loop = (int)fullLoopIncrement.Eval(s);
            int next = (int)startPoint.Eval(s);
            // shortcut: skinned snapshots use mesh geometry (no radius/normal columns); m_strSnapshotSubset stays unimplemented.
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
                st.PoseTime = s.Age; st.Object = obj; st.Model = skinModel;
                if (st.Pose.Length != skinGeom.BindPose.Length) st.Pose = new Matrix4x4[skinGeom.BindPose.Length];
                if (obj != null) obj.GetBonePose(st.Pose);
                else Array.Copy(skinGeom.BindPose, st.Pose, st.Pose.Length);
            }
            var placement = obj?.Transform ?? skinControl.Transform;

            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var prev = b.Vectors(Field.PositionPrevious);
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
                if (mesh == null || !CreateOnModel.Skin(mesh, local, st.Pose, placement, out var target)) continue;
                pos[i] = Vector3.Lerp(pos[i], target, weight);
                prev[i] = Vector3.Lerp(prev[i], target, weight);
            }
        }
    }

    sealed class RampScalarSpline : Operator
    {
        const int RateOffset = 0, StartTimeOffset = 11, EndTimeOffset = 12;
        readonly float rateMin, rateMax, startMin, startMax, endMin, endMax, bias;
        readonly Field output;
        readonly bool proportional, easeOut;

        public RampScalarSpline(Kv kv) : base(kv)
        {
            rateMin = kv.Float("m_RateMin");
            rateMax = kv.Float("m_RateMax");
            startMin = kv.Float("m_flStartTime_min");
            startMax = kv.Float("m_flStartTime_max");
            endMin = kv.Float("m_flEndTime_min", 1f);
            endMax = kv.Float("m_flEndTime_max", 1f);
            bias = kv.Float("m_flBias", 0.5f);
            output = kv.Field("m_nField", Field.Radius);
            proportional = kv.Bool("m_bProportionalOp", true);
            easeOut = kv.Bool("m_bEaseOut");
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (bias <= 0f || !Fields.IsScalar(output)) return;
            float step = strength * s.FrameTime;
            var b = s.Particles;
            var o = b.Floats(output);
            var life = b.Floats(Field.LifeDuration);
            for (int i = 0; i < b.Count; i++)
            {
                if (life[i] <= 0f) continue;
                int id = s.ParticleId(i);
                float age = s.ParticleAge(i);
                float t = proportional ? age / life[i] : age;
                float st = s.Random.ForParticleBetween(id, StartTimeOffset, startMin, startMax);
                float et = s.Random.ForParticleBetween(id, EndTimeOffset, endMin, endMax);
                if (t < st || t >= et) continue;
                float rate = s.Random.ForParticleBetween(id, RateOffset, rateMin, rateMax);
                float frac = PMath.Saturate((t - st) / (et - st + PMath.FloatEpsilon));
                if (easeOut) frac = (frac > 0.5f ? 1f - frac : frac) * 2f;
                o[i] = Fields.ClampSet(output, o[i] + PMath.Bias(frac, bias) * step * rate);
            }
        }
    }

    sealed class RampScalarSplineSimple : Operator
    {
        readonly float rate, start, end;
        readonly Field output;
        readonly bool easeOut;

        public RampScalarSplineSimple(Kv kv) : base(kv)
        {
            rate = kv.Float("m_Rate");
            start = kv.Float("m_flStartTime");
            end = kv.Float("m_flEndTime", 1f);
            output = kv.Field("m_nField", Field.Radius);
            easeOut = kv.Bool("m_bEaseOut");
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsScalar(output)) return;
            float step = strength * s.FrameTime * rate;
            float invWindow = 1f / (end - start + PMath.FloatEpsilon);
            var b = s.Particles;
            var o = b.Floats(output);
            var life = b.Floats(Field.LifeDuration);
            for (int i = 0; i < b.Count; i++)
            {
                if (life[i] <= 0f) continue;
                float normAge = s.ParticleAge(i) / life[i];
                if (normAge < start || normAge >= end) continue;
                float frac = PMath.Saturate((normAge - start) * invWindow);
                if (easeOut) frac = (frac > 0.5f ? 1f - frac : frac) * 2f;
                o[i] = Fields.ClampSet(output, o[i] + PMath.Smoothstep(0f, 1f, frac) * step);
            }
        }
    }

    sealed class RemapTransformOrientationToYaw : Operator
    {
        readonly TransformInput transform;
        readonly Field output;
        readonly float rotOffset, spinStrength;

        public RemapTransformOrientationToYaw(Kv kv) : base(kv)
        {
            transform = kv.TransformInput("m_TransformInput", TransformInput.Cp0);
            output = kv.Field("m_nFieldOutput", Field.Yaw);
            rotOffset = kv.Float("m_flRotOffset");
            spinStrength = kv.Float("m_flSpinStrength", 1f);
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsScalar(output)) return;
            var rot = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(transform.Next(s)));
            var forward = Vector3.Transform(Vector3.UnitX, rot);
            float yaw = MathF.Atan2(forward.Y, forward.X) + MathF.PI + Functions.Deg(rotOffset);
            float w = strength * spinStrength;
            var b = s.Particles;
            var o = b.Floats(output);
            for (int i = 0; i < b.Count; i++) o[i] = o[i] * (1f - w) + yaw * w;
        }
    }

    sealed class RemapVelocityToVector : Operator
    {
        readonly Field output;
        readonly float scale;
        readonly bool normalize;

        public RemapVelocityToVector(Kv kv) : base(kv)
        {
            output = kv.Field("m_nFieldOutput", Field.Position);
            scale = kv.Float("m_flScale", 1f);
            normalize = kv.Bool("m_bNormalize");
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (output == Field.Position || output == Field.PositionPrevious || !Fields.IsVector(output)) return;
            float perSec = s.PreviousStep > 0f ? scale / s.PreviousStep : 0f;
            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var prev = b.Vectors(Field.PositionPrevious);
            var o = b.Vectors(output);
            for (int i = 0; i < b.Count; i++)
            {
                var vel = pos[i] - prev[i];
                if (normalize)
                {
                    if (vel != Vector3.Zero) o[i] = Init.SafeNormalize(vel) * scale;
                }
                else o[i] = vel * perSec;
            }
        }
    }

    sealed class SetControlPointsToParticle : Operator
    {
        readonly int firstCp, firstSource, numCps;
        readonly bool reverse, setOrientation;
        readonly string orientationMode, setParent;

        public SetControlPointsToParticle(Kv kv) : base(kv)
        {
            firstCp = Math.Clamp(kv.Int("m_nFirstControlPoint"), 0, ParticleSystem.MaxControlPoints - 1);
            firstSource = kv.Int("m_nFirstSourcePoint");
            numCps = Math.Min(kv.Int("m_nNumControlPoints", 1), ParticleSystem.MaxControlPoints - firstSource);
            reverse = kv.Bool("m_bReverse");
            setOrientation = kv.Bool("m_bSetOrientation");
            orientationMode = kv.Str("m_nOrientationMode", "PARTICLE_ORIENTATION_SET_FROM_VELOCITY");
            setParent = kv.Str("m_nSetParent", "PARTICLE_SET_PARENT_NO");
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            var b = s.Particles;
            int live = b.Count;
            if (live <= 0) return;
            var target = setParent == "PARTICLE_SET_PARENT_ROOT" ? s.Root
                : setParent == "PARTICLE_SET_PARENT_IMMEDIATE" ? (s.Parent ?? s) : s;
            int count = Math.Min(Math.Min(live - firstSource, numCps), ParticleSystem.MaxControlPoints - firstCp);
            if (count <= 0) return;

            var pos = b.Vectors(Field.Position);
            var prev = setOrientation && orientationMode == "PARTICLE_ORIENTATION_SET_FROM_VELOCITY" ? b.Vectors(Field.PositionPrevious) : null;
            var norm = setOrientation && orientationMode == "PARTICLE_ORIENTATION_SET_FROM_NORMAL" ? b.Vectors(Field.Normal) : null;
            var pitch = setOrientation && orientationMode == "PARTICLE_ORIENTATION_SET_FROM_ROTATIONS" ? b.Floats(Field.Pitch) : null;
            var yaw = setOrientation && orientationMode == "PARTICLE_ORIENTATION_SET_FROM_ROTATIONS" ? b.Floats(Field.Yaw) : null;
            var roll = setOrientation && orientationMode == "PARTICLE_ORIENTATION_SET_FROM_ROTATIONS" ? b.Floats(Field.Roll) : null;

            for (int i = 0; i < count; i++)
            {
                int src = reverse ? live - i - firstSource - 1 : i + firstSource;
                int index = Math.Clamp(src, 0, live - 1);
                int cp = firstCp + i;
                target.SetControlPointPosition(cp, pos[index]);
                if (!setOrientation) continue;

                if (orientationMode == "PARTICLE_ORIENTATION_SET_FROM_VELOCITY")
                {
                    var dir = pos[index] - prev[index];
                    if (dir != Vector3.Zero) target.SetControlPointDirection(cp, dir);
                }
                else if (orientationMode == "PARTICLE_ORIENTATION_SET_FROM_NORMAL")
                {
                    var dir = norm[index];
                    if (dir != Vector3.Zero) target.SetControlPointDirection(cp, dir);
                }
                else if (orientationMode == "PARTICLE_ORIENTATION_SET_FROM_ROTATIONS")
                {
                    const float Rad2Deg = 180f / MathF.PI;
                    var m = Init.Euler(new Vector3(pitch[index] * Rad2Deg, yaw[index] * Rad2Deg, roll[index] * Rad2Deg));
                    target.SetControlPointOrientation(cp,
                        new Vector3(m.M11, m.M12, m.M13),
                        new Vector3(m.M21, m.M22, m.M23),
                        new Vector3(m.M31, m.M32, m.M33));
                }
            }
        }
    }
}
