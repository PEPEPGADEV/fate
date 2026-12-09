using System;
using System.Numerics;

namespace Fbt.Vfx
{
    sealed class SetSimulationRate : PreEmissionOperator
    {
        readonly FloatInput scale;
        public SetSimulationRate(Kv kv) : base(kv) { scale = kv.FloatInput("m_flSimulationScale", 1f); }
        public override void Restart(ParticleSystem s) => s.ResetState(this);
        public override void Operate(ParticleSystem s, float strength) => s.SimulationRate = scale.Eval(s);
    }

    sealed class SetSingleControlPointPosition : PreEmissionOperator
    {
        readonly int cp;
        readonly VectorInput position;
        readonly bool setOnce;
        readonly TransformInput transform;
        sealed class Done : IReusableState { public bool Value; public void Reset() => Value = false; }

        public SetSingleControlPointPosition(Kv kv) : base(kv)
        {
            cp = kv.Int("m_nCP1", 1);
            position = kv.VectorInput("m_vecCP1Pos", new Vector3(128f, 0f, 0f));
            setOnce = kv.Bool("m_bSetOnce");
            if (setOnce) AllocateStateSlot();
            transform = kv.TransformInput("m_transformInput", TransformInput.Cp0);
            kv.Ignore("m_nHeadLocation", "legacy field replaced by m_transformInput; VRF ignores it");
        }

        internal override bool WritesControlPointOrLifecycle => true;
        public override void Restart(ParticleSystem s) => s.ResetState(this);

        public override void Operate(ParticleSystem s, float strength)
        {
            var p = position.Eval(s);
            if (setOnce)
            {
                var done = s.State<Done>(this);
                if (done.Value) return;
                done.Value = true;
            }
            s.SetControlPointPosition(cp, Vector3.Transform(p, transform.Next(s)));
        }
    }

    /// <summary>C_OP_StopAfterCPDuration: stops emission (with optional endcap or immediate clear) once Age reaches m_flDuration.</summary>
    sealed class StopAfterCPDuration : PreEmissionOperator
    {
        readonly FloatInput duration;
        readonly bool destroyImmediately, playEndCap;

        public StopAfterCPDuration(Kv kv) : base(kv)
        {
            duration = kv.FloatInput("m_flDuration", 0f);
            destroyImmediately = kv.Bool("m_bDestroyImmediately", false);
            playEndCap = kv.Bool("m_bPlayEndCap", true);
        }

        internal override bool WritesControlPointOrLifecycle => true;

        public override void Operate(ParticleSystem s, float strength)
        {
            if (s.EmissionStopped) return;
            float d = duration.Eval(s);
            if (d > 0f && s.Age >= d) s.StopEmission(destroyImmediately, playEndCap && !destroyImmediately);
        }
    }

    sealed class RemapSpeedtoCP : PreEmissionOperator
    {
        readonly int input, output, component;
        readonly float min, max, outMin, outMax;
        readonly bool delta;
        sealed class State : IReusableState { public Vector3 Previous; public void Reset() => Previous = Vector3.Zero; }

        public RemapSpeedtoCP(Kv kv) : base(kv)
        {
            input = kv.Int("m_nInControlPointNumber");
            output = kv.Int("m_nOutControlPointNumber", -1);
            component = kv.Int("m_nField");
            min = kv.Float("m_flInputMin");
            max = kv.Float("m_flInputMax", 1f);
            outMin = kv.Float("m_flOutputMin");
            outMax = kv.Float("m_flOutputMax", 1f);
            delta = kv.Bool("m_bUseDeltaV");
            if (delta) AllocateStateSlot();
        }

        internal override bool WritesControlPointOrLifecycle => true;
        public override void Restart(ParticleSystem s) => s.ResetState(this);

        public override void Operate(ParticleSystem s, float strength)
        {
            if (output < 0 || output == input || component < 0 || component > 2 || s.FrameTime <= 0f) return;
            var velocity = (s.ControlPointRef(input).Position - s.PreviousControlPointRef(input).Position) / s.FrameTime;
            float speed;
            if (delta)
            {
                var state = s.State<State>(this);
                speed = Vector3.Distance(velocity, state.Previous);
                state.Previous = velocity;
            }
            else speed = velocity.Length();
            var at = s.ControlPointRef(output).Position;
            float value = PMath.RemapValClamped(speed, min, max, outMin, outMax);
            if (component == 0) at.X = value; else if (component == 1) at.Y = value; else at.Z = value;
            s.SetControlPointPosition(output, at);
        }
    }

    sealed class SetControlPointOrientation : PreEmissionOperator
    {
        readonly bool world, random, once;
        readonly int cp, head;
        readonly Vector3 rotation, rotationB;
        readonly FloatInput interpolation;
        sealed class State : IReusableState
        {
            public bool Initialized, Done;
            public Vector3 Rotation;
            public void Reset() { Initialized = Done = false; Rotation = Vector3.Zero; }
        }

        public SetControlPointOrientation(Kv kv) : base(kv)
        {
            AllocateStateSlot();
            world = kv.Bool("m_bUseWorldLocation");
            random = kv.Bool("m_bRandomize");
            once = kv.Bool("m_bSetOnce");
            cp = kv.Int("m_nCP", 1);
            head = kv.Int("m_nHeadLocation");
            rotation = kv.Vec("m_vecRotation");
            rotationB = kv.Vec("m_vecRotationB");
            interpolation = kv.FloatInput("m_flInterpolation", 1f);
        }

        internal override bool WritesControlPointOrLifecycle => true;
        public override void Restart(ParticleSystem s) => s.State<State>(this).Done = false;

        public override void Operate(ParticleSystem s, float strength)
        {
            var state = s.State<State>(this);
            if (!state.Initialized)
            {
                state.Initialized = true;
                state.Rotation = random
                    ? new Vector3(s.Random.Between(rotation.X, rotationB.X), s.Random.Between(rotation.Y, rotationB.Y), s.Random.Between(rotation.Z, rotationB.Z))
                    : rotation;
            }
            if (once && state.Done) return;
            state.Done = true;
            float t = interpolation.Eval(s);
            var target = PMath.EulerQuaternion(state.Rotation);
            if (!world)
            {
                if (head == cp) return;
                ref readonly var from = ref s.ControlPointRef(head);
                if (rotation == Vector3.Zero && (!random || rotationB == Vector3.Zero) && t == 1f)
                {
                    s.SetControlPointOrientation(cp, from.Forward, from.Left, from.Up);
                    return;
                }
                var q = Quaternion.CreateFromRotationMatrix(from.Rotation);
                if (Quaternion.Dot(target, q) < 0f) target = -target;
                target = q * target;
            }
            if (!once && t != 1f)
                target = Quaternion.Slerp(Quaternion.CreateFromRotationMatrix(s.ControlPointRef(cp).Rotation), target, t);
            s.SetControlPointOrientation(cp,
                Vector3.Transform(Vector3.UnitX, target),
                Vector3.Transform(Vector3.UnitY, target),
                Vector3.Transform(Vector3.UnitZ, target));
        }
    }

    sealed class DistanceBetweenCPsToCP : PreEmissionOperator
    {
        enum ParentMode : byte { None, Root, Immediate }

        readonly float min, max, outMin, outMax, trace, losScale;
        readonly int start, end, output, component;
        readonly bool once, los;
        readonly ParentMode parent;
        sealed class State : IReusableState { public bool Done; public void Reset() => Done = false; }

        public DistanceBetweenCPsToCP(Kv kv) : base(kv)
        {
            min = kv.Float("m_flInputMin");
            max = kv.Float("m_flInputMax", 128f);
            outMin = kv.Float("m_flOutputMin");
            outMax = kv.Float("m_flOutputMax", 1f);
            start = kv.Int("m_nStartCP");
            end = kv.Int("m_nEndCP", 1);
            output = kv.Int("m_nOutputCP", 2);
            component = Math.Clamp(kv.Int("m_nOutputCPField"), 0, 2);
            once = kv.Bool("m_bSetOnce");
            if (once) AllocateStateSlot();
            parent = kv.Str("m_nSetParent", "PARTICLE_SET_PARENT_NO") switch
            {
                "PARTICLE_SET_PARENT_ROOT" => ParentMode.Root,
                "PARTICLE_SET_PARENT_IMMEDIATE" => ParentMode.Immediate,
                _ => ParentMode.None,
            };
            los = kv.Bool("m_bLOS");
            trace = kv.Float("m_flMaxTraceLength", -1f);
            losScale = kv.Float("m_flLOSScale");
        }

        internal override bool WritesParentControlPoint => parent != ParentMode.None;
        internal override bool WritesControlPointOrLifecycle => true;
        public override void Restart(ParticleSystem s) => s.ResetState(this);

        public override void Operate(ParticleSystem s, float strength)
        {
            if (once)
            {
                var state = s.State<State>(this);
                if (state.Done) return;
                state.Done = true;
            }
            var a = s.ControlPointRef(start).Position;
            var z = s.ControlPointRef(end).Position;
            float distance = Vector3.Distance(a, z);
            if (los) distance = PMath.TraceLosDistance(s, a, z, distance, trace, losScale);
            float value = PMath.RemapValClamped(distance, min, max, outMin, outMax);
            var target = parent == ParentMode.Root ? s.Root
                : parent == ParentMode.Immediate ? (s.Parent ?? s) : s;
            var position = target.ControlPointRef(output).Position;
            if (component == 0) position.X = value; else if (component == 1) position.Y = value; else position.Z = value;
            target.SetControlPointPosition(output, position);
        }
    }

    sealed class SetRandomControlPointPosition : PreEmissionOperator
    {
        readonly int cp, head;
        readonly Vector3 min, max;
        readonly bool world, orient;
        readonly FloatInput rate, interpolation;
        sealed class State : IReusableState
        {
            public bool Ready;
            public float Last = float.MinValue;
            public Vector3 Position;
            public void Reset() { Ready = false; Last = float.MinValue; Position = Vector3.Zero; }
        }

        public SetRandomControlPointPosition(Kv kv) : base(kv)
        {
            AllocateStateSlot();
            cp = kv.Int("m_nCP1", 1);
            min = kv.Vec("m_vecCPMinPos");
            max = kv.Vec("m_vecCPMaxPos");
            world = kv.Bool("m_bUseWorldLocation");
            head = kv.Int("m_nHeadLocation");
            orient = kv.Bool("m_bOrient");
            rate = kv.FloatInput("m_flReRandomRate", -1f);
            interpolation = kv.FloatInput("m_flInterpolation", 1f);
        }

        internal override bool WritesControlPointOrLifecycle => true;
        public override void Restart(ParticleSystem s) => s.ResetState(this);

        Vector3 Draw(ParticleSystem s) =>
            min + (max - min) * new Vector3(s.Random.NextSeededTwice(), s.Random.NextSeededTwice(), s.Random.NextSeededTwice());

        public override void Operate(ParticleSystem s, float strength)
        {
            var state = s.State<State>(this);
            if (!state.Ready)
            {
                state.Ready = true;
                state.Position = Draw(s);
                if (world) s.SetControlPointPosition(cp, state.Position);
            }
            float t = interpolation.Eval(s), interval = rate.Eval(s);
            if (state.Last == float.MinValue) t = 1f;
            if (s.Age >= state.Last + interval)
            {
                state.Position = Draw(s);
                state.Last = interval < 0f ? float.MaxValue : s.Age;
            }
            var target = world ? state.Position : Vector3.Transform(state.Position, s.ControlPointRef(head).Transform);
            s.SetControlPointPosition(cp, Vector3.Lerp(s.ControlPointRef(cp).Position, target, t));
            if (!world && orient)
            {
                ref readonly var frame = ref s.ControlPointRef(head);
                s.SetControlPointOrientation(cp, frame.Forward, frame.Left, frame.Up);
            }
        }
    }

    sealed class PlayEndCapWhenFinished : PreEmissionOperator
    {
        readonly bool fireOnEmissionEnd, includeChildren;
        sealed class State : IReusableState { public bool Fired; public void Reset() => Fired = false; }

        public PlayEndCapWhenFinished(Kv kv) : base(kv)
        {
            AllocateStateSlot();
            fireOnEmissionEnd = kv.Bool("m_bFireOnEmissionEnd");
            includeChildren = kv.Bool("m_bIncludeChildren", true);
        }

        internal override bool WritesControlPointOrLifecycle => true;
        public override void Restart(ParticleSystem s) => s.ResetState(this);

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

        internal override bool WritesControlPointOrLifecycle => true;

        public override void Operate(ParticleSystem s, float strength)
        {
            if (inputCp == outputCp) return;
            float amount = interpolation.Eval(s);
            ref readonly var output = ref s.ControlPointRef(outputCp);
            var target = s.ControlPointRef(inputCp).Position;
            if (orientation2D) target.Z = output.Position.Z;

            var dir = pointAway ? output.Position - target : target - output.Position;
            var forward = dir.LengthSquared() > 1e-20f ? Vector3.Normalize(dir) : Vector3.UnitZ;
            Vector3 left, up;
            if (avoidSingularity)
            {
                var guess = PMath.SafeNormalize(new Vector3((1f - forward.Z) * (forward.Y * forward.Y) + forward.Z, 0f, -forward.X));
                left = PMath.SafeNormalize(guess - forward * Vector3.Dot(guess, forward));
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
        sealed class Done : IReusableState { public bool Value; public void Reset() => Value = false; }

        public SetControlPointPositions(Kv kv) : base(kv)
        {
            cp1 = kv.Int("m_nCP1", 1); pos1 = kv.Vec("m_vecCP1Pos", new Vector3(128f, 0f, 0f));
            cp2 = kv.Int("m_nCP2", 2); pos2 = kv.Vec("m_vecCP2Pos", new Vector3(0f, 128f, 0f));
            cp3 = kv.Int("m_nCP3", 3); pos3 = kv.Vec("m_vecCP3Pos", new Vector3(-128f, 0f, 0f));
            cp4 = kv.Int("m_nCP4", 4); pos4 = kv.Vec("m_vecCP4Pos", new Vector3(0f, -128f, 0f));
            setOnce = kv.Bool("m_bSetOnce");
            if (setOnce) AllocateStateSlot();
            useWorld = kv.Bool("m_bUseWorldLocation");
            headCp = kv.Int("m_nHeadLocation");
            orient = kv.Bool("m_bOrient");
        }

        internal override bool WritesControlPointOrLifecycle => true;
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
            ref readonly var head = ref s.ControlPointRef(headCp);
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

        internal override bool WritesControlPointOrLifecycle => true;

        public override void Operate(ParticleSystem s, float strength)
        {
            int remaining = Math.Min(numCps, s.Children.Count);
            int source = firstSource;
            for (int i = 0; i < s.Children.Count && remaining > 0; i++)
            {
                var child = s.Children[i];
                if (child.Definition.GroupId != childGroupId) continue;
                ref readonly var sp = ref s.ControlPointRef(source);
                child.SetControlPointPosition(childCp, sp.Position);
                if (setOrientation) child.SetControlPointOrientation(childCp, sp.Forward, sp.Left, sp.Up);
                remaining--;
                source++;
            }
        }
    }

    sealed class HSVShiftToCP : PreEmissionOperator
    {
        readonly int colorCp, enableCp, outputCp;
        readonly Vector3 defaultHsv;

        public HSVShiftToCP(Kv kv) : base(kv)
        {
            colorCp = kv.Int("m_nColorCP", 60);
            enableCp = kv.Int("m_nColorGemEnableCP", 61);
            outputCp = kv.Int("m_nOutputCP", 62);
            defaultHsv = RgbToHsv(kv.Color("m_DefaultHSVColor", Vector3.One));
        }

        internal override bool WritesControlPointOrLifecycle => true;

        public override void Operate(ParticleSystem s, float strength)
        {
            if (s.ControlPointRef(enableCp).Position.X <= 0f)
            {
                s.SetControlPointPosition(outputCp, Vector3.Zero);
                return;
            }
            var hsv = RgbToHsv(s.ControlPointRef(colorCp).Position / 255f);
            float hueDelta = (hsv.X - defaultHsv.X) / 360f;
            if (hueDelta < 0f) hueDelta += 1f;
            float gate = 1f;
            float satRatio = defaultHsv.Y > 0f ? hsv.Y / defaultHsv.Y : 1f;
            if (defaultHsv.Y <= 0f) gate = 0f;
            float valRatio = defaultHsv.Z > 0f ? hsv.Z / defaultHsv.Z : 1f;
            if (defaultHsv.Z <= 0f) gate = 0f;
            s.SetControlPointPosition(outputCp, new Vector3(gate * hueDelta, satRatio - 1f, valRatio - 1f));
        }

        static Vector3 RgbToHsv(Vector3 rgb)
        {
            float max = MathF.Max(rgb.X, MathF.Max(rgb.Y, rgb.Z));
            float min = MathF.Min(rgb.X, MathF.Min(rgb.Y, rgb.Z));
            float chroma = max - min;
            float sat = max == 0f ? 0f : chroma / max;
            if (sat == 0f) return new Vector3(0f, 0f, max);
            float sextant = rgb.X == max ? (rgb.Y - rgb.Z) / chroma
                : rgb.Y == max ? (rgb.Z - rgb.X) / chroma + 2f
                : (rgb.X - rgb.Y) / chroma + 4f;
            float hue = sextant * 60f;
            if (hue < 0f) hue += 360f;
            return new Vector3(hue, sat, max);
        }
    }

    sealed class RepeatedTriggerChildGroup : PreEmissionOperator
    {
        readonly int childGroupId;
        readonly FloatInput clusterRefireTime, clusterSize, clusterCooldown;
        readonly bool limitChildCount;

        sealed class State : IReusableState
        {
            public bool Initialized;
            public int CurrentClusterSize, FiredInCluster;
            public float NextFireTime = -1f;
            public void Reset() { Initialized = false; CurrentClusterSize = FiredInCluster = 0; NextFireTime = -1f; }
        }

        public RepeatedTriggerChildGroup(Kv kv) : base(kv)
        {
            AllocateStateSlot();
            childGroupId = kv.Int("m_nChildGroupID", 1);
            clusterRefireTime = kv.FloatInput("m_flClusterRefireTime", 0f);
            clusterSize = kv.FloatInput("m_flClusterSize", 0f);
            clusterCooldown = kv.FloatInput("m_flClusterCooldown", 0f);
            limitChildCount = kv.Bool("m_bLimitChildCount");
        }

        internal override bool WritesControlPointOrLifecycle => true;
        internal override void InitState(ParticleSystem s)
        {
            s.ResetState(this);
            s.HoldChildrenInGroup(childGroupId);
        }
        public override void Restart(ParticleSystem s) => InitState(s);

        public override void Operate(ParticleSystem s, float strength)
        {
            if (s.EmissionStopped) return;
            var st = s.State<State>(this);
            float size = clusterSize.Eval(s);
            if (!st.Initialized)
            {
                s.HoldChildrenInGroup(childGroupId);
                st.CurrentClusterSize = (int)size;
                st.Initialized = true;
            }
            var children = s.Children;
            for (int i = 0; i < children.Count; i++)
            {
                var c = children[i];
                if (c.Definition.GroupId == childGroupId && c.Age >= 0f && c.IsFinished)
                    c.Hold(finishedWhileHeld: true);
            }
            if (s.Age < st.NextFireTime) return;

            int candCount = 0;
            int maxCand = limitChildCount ? s.Particles.Count : children.Count;
            for (int i = 0; i < children.Count && candCount < maxCand; i++)
            {
                var c = children[i];
                if (c.Definition.GroupId == childGroupId && c.Age < 0f) candCount++;
            }
            if (candCount > 0)
            {
                int pick = s.Random.NextIndex(candCount);
                int seen = 0;
                for (int i = 0; i < children.Count; i++)
                {
                    var c = children[i];
                    if (c.Definition.GroupId != childGroupId || c.Age >= 0f) continue;
                    if (seen++ == pick)
                    {
                        c.ReleaseHeldAndRestart();
                        st.FiredInCluster++;
                        break;
                    }
                }
            }
            st.NextFireTime = s.Age + clusterRefireTime.Eval(s);
            if (st.FiredInCluster > st.CurrentClusterSize)
            {
                st.NextFireTime += clusterCooldown.Eval(s);
                st.FiredInCluster = 0;
                st.CurrentClusterSize = (int)size;
            }
        }
    }

    sealed class SetControlPointToVectorExpression : PreEmissionOperator
    {
        enum Expr : byte { Add, Subtract, Mul, Divide, Input1, Min, Max, Cross, Lerp, Unknown }
        readonly int outputCp;
        readonly VectorInput input1, input2;
        readonly FloatInput lerp;
        readonly Expr expr;
        readonly bool normalize;

        public SetControlPointToVectorExpression(Kv kv) : base(kv)
        {
            outputCp = kv.Int("m_nOutputCP", 2);
            input1 = kv.VectorInput("m_vInput1", Vector3.Zero);
            input2 = kv.VectorInput("m_vInput2", Vector3.Zero);
            lerp = kv.FloatInput("m_flLerp", 0f);
            expr = kv.Str("m_nExpression", "VECTOR_EXPRESSION_ADD") switch
            {
                "VECTOR_EXPRESSION_ADD" => Expr.Add,
                "VECTOR_EXPRESSION_SUBTRACT" => Expr.Subtract,
                "VECTOR_EXPRESSION_MUL" => Expr.Mul,
                "VECTOR_EXPRESSION_DIVIDE" => Expr.Divide,
                "VECTOR_EXPRESSION_INPUT_1" => Expr.Input1,
                "VECTOR_EXPRESSION_MIN" => Expr.Min,
                "VECTOR_EXPRESSION_MAX" => Expr.Max,
                "VECTOR_EXPRESSION_CROSSPRODUCT" => Expr.Cross,
                "VECTOR_EXPRESSION_LERP" => Expr.Lerp,
                _ => Expr.Unknown,
            };
            normalize = kv.Bool("m_bNormalizedOutput");
        }

        internal override bool WritesControlPointOrLifecycle => true;

        public override void Operate(ParticleSystem s, float strength)
        {
            int pIdx = s.Particles.Count > 0 ? 0 : -1;
            var v1 = input1.Eval(s, pIdx);
            var v2 = input2.Eval(s, pIdx);
            float t = lerp.Eval(s, pIdx);
            var output = expr switch
            {
                Expr.Add => v1 + v2,
                Expr.Subtract => v1 - v2,
                Expr.Mul => v1 * v2,
                Expr.Divide => v1 / v2,
                Expr.Input1 => v1,
                Expr.Min => Vector3.Min(v1, v2),
                Expr.Max => Vector3.Max(v1, v2),
                Expr.Cross => Vector3.Cross(v1, v2),
                Expr.Lerp => Vector3.Lerp(v1, v2, t),
                _ => Vector3.Zero,
            };
            if (normalize) output = PMath.SafeNormalize(output);
            s.SetControlPointPosition(outputCp, output);
        }
    }
}
