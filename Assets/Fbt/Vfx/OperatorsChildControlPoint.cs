using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Vfx
{
    sealed class SetChildControlPoints : Operator
    {
        readonly int childGroupId, firstControlPoint, numControlPoints;
        readonly FloatInput firstSourcePoint;
        readonly bool reverse, setOrientation;
        readonly ParticleOrientationType orientationType;

        public SetChildControlPoints(Kv kv) : base(kv)
        {
            childGroupId = kv.Int("m_nChildGroupID");
            int authoredFirst = kv.Int("m_nFirstControlPoint");
            firstControlPoint = Math.Clamp(authoredFirst, 0, ParticleSystem.MaxControlPoints - 1);
            numControlPoints = Math.Min(kv.Int("m_nNumControlPoints", 1), ParticleSystem.MaxControlPoints - Math.Max(authoredFirst, 0));
            firstSourcePoint = kv.FloatInput("m_nFirstSourcePoint", 0f);
            reverse = kv.Bool("m_bReverse");
            setOrientation = kv.Bool("m_bSetOrientation");
            orientationType = kv.Enum("m_nOrientation", ParticleOrientationType.PARTICLE_ORIENTATION_VELOCITY);
        }

        internal override bool WritesControlPointOrLifecycle => true;

        public override void Operate(ParticleSystem s, float strength)
        {
            var b = s.Particles;
            int first = (int)firstSourcePoint.Eval(s);
            int count = Math.Min(b.Count - first, numControlPoints);
            var pos = b.Vectors(Field.Position);
            for (int c = 0; c < s.Children.Count; c++)
            {
                var child = s.Children[c];
                if (child.Definition.GroupId != childGroupId) continue;
                for (int i = 0; i < count; i++)
                {
                    int index = first + i;
                    if (reverse) index = Math.Max(b.Count - index - 1, 0);
                    if ((uint)index >= (uint)b.Count) break;
                    child.SetControlPointPosition(firstControlPoint + i, pos[index]);
                    if (setOrientation) Orient(child, firstControlPoint + i, b, index);
                }
            }
        }

        void Orient(ParticleSystem target, int cp, ParticleBuffer b, int index)
        {
            switch (orientationType)
            {
                case ParticleOrientationType.PARTICLE_ORIENTATION_VELOCITY:
                    var move = b.Vectors(Field.Position)[index] - b.Vectors(Field.PositionPrevious)[index];
                    if (move != Vector3.Zero) target.SetControlPointDirection(cp, move);
                    break;
                case ParticleOrientationType.PARTICLE_ORIENTATION_NORMAL:
                    var normal = b.Vectors(Field.Normal)[index];
                    if (normal != Vector3.Zero) target.SetControlPointDirection(cp, normal);
                    break;
                case ParticleOrientationType.PARTICLE_ORIENTATION_ROTATION:
                    const float deg = 180f / MathF.PI;
                    var q = PMath.EulerQuaternion(new Vector3(b.Floats(Field.Pitch)[index], b.Floats(Field.Yaw)[index], b.Floats(Field.Roll)[index]) * deg);
                    target.SetControlPointOrientation(cp, Vector3.Transform(Vector3.UnitX, q), Vector3.Transform(Vector3.UnitY, q), Vector3.Transform(Vector3.UnitZ, q));
                    break;
            }
        }
    }

    sealed class SetPerChildControlPoint : Operator
    {
        readonly int group, cp, count;
        readonly FloatInput increment, first;
        readonly bool orient, byCount;
        readonly Field field;

        public SetPerChildControlPoint(Kv kv) : base(kv)
        {
            group = kv.Int("m_nChildGroupID");
            cp = kv.Int("m_nFirstControlPoint");
            count = kv.Int("m_nNumControlPoints", 1);
            increment = kv.FloatInput("m_nParticleIncrement", 1f);
            first = kv.FloatInput("m_nFirstSourcePoint", 0f);
            orient = kv.Bool("m_bSetOrientation");
            field = kv.Field("m_nOrientationField", Field.NoneDisabled);
            byCount = kv.Bool("m_bNumBasedOnParticleCount");
        }

        internal override bool WritesControlPointOrLifecycle => true;

        public override void Operate(ParticleSystem s, float strength)
        {
            var b = s.Particles;
            if (b.Count == 0) return;
            int source = (int)first.Eval(s), step = (int)increment.Eval(s) % b.Count;
            int remaining = Math.Min(Math.Min(b.Count - source, s.Children.Count), byCount ? b.Count : count);
            foreach (var child in s.Children)
            {
                if (remaining <= 0 || (uint)source >= b.Count) return;
                if (child.Definition.GroupId != group) continue;
                var p = b.Vectors(Field.Position)[source];
                child.SetControlPointPosition(cp, p);
                if (orient)
                {
                    var velocity = p - b.Vectors(Field.PositionPrevious)[source];
                    if (velocity != Vector3.Zero) child.SetControlPointDirection(cp, velocity);
                }
                else if (field != Field.NoneDisabled && Fields.IsVector(field))
                {
                    var dir = b.Vectors(field)[source];
                    child.SetControlPointDirection(cp, dir == Vector3.Zero ? Vector3.UnitZ : Vector3.Normalize(dir));
                }
                remaining--;
                source += step;
                if (source < 0) source += b.Count;
            }
        }
    }

    sealed class SetControlPointsToParticle : Operator
    {
        enum OrientationMode : byte { Velocity, Normal, Rotations, None }
        enum ParentMode : byte { None, Root, Immediate }

        readonly int firstCp, firstSource, numCps;
        readonly bool reverse, setOrientation;
        readonly OrientationMode orientationMode;
        readonly ParentMode setParent;

        public SetControlPointsToParticle(Kv kv) : base(kv)
        {
            firstCp = Math.Clamp(kv.Int("m_nFirstControlPoint"), 0, ParticleSystem.MaxControlPoints - 1);
            firstSource = kv.Int("m_nFirstSourcePoint");
            numCps = Math.Min(kv.Int("m_nNumControlPoints", 1), ParticleSystem.MaxControlPoints - firstCp);
            reverse = kv.Bool("m_bReverse");
            setOrientation = kv.Bool("m_bSetOrientation");
            orientationMode = kv.Str("m_nOrientationMode", "PARTICLE_ORIENTATION_SET_FROM_VELOCITY") switch
            {
                "PARTICLE_ORIENTATION_SET_FROM_VELOCITY" => OrientationMode.Velocity,
                "PARTICLE_ORIENTATION_SET_FROM_NORMAL" => OrientationMode.Normal,
                "PARTICLE_ORIENTATION_SET_FROM_ROTATIONS" => OrientationMode.Rotations,
                _ => OrientationMode.None,
            };
            setParent = kv.Str("m_nSetParent", "PARTICLE_SET_PARENT_NO") switch
            {
                "PARTICLE_SET_PARENT_ROOT" => ParentMode.Root,
                "PARTICLE_SET_PARENT_IMMEDIATE" => ParentMode.Immediate,
                _ => ParentMode.None,
            };
        }

        internal override bool WritesParentControlPoint => setParent != ParentMode.None;
        internal override bool WritesControlPointOrLifecycle => true;

        public override void Operate(ParticleSystem s, float strength)
        {
            var b = s.Particles;
            int live = b.Count;
            if (live <= 0) return;
            var target = setParent == ParentMode.Root ? s.Root
                : setParent == ParentMode.Immediate ? (s.Parent ?? s) : s;
            int count = Math.Min(Math.Min(live - firstSource, numCps), ParticleSystem.MaxControlPoints - firstCp);
            if (count <= 0) return;

            var pos = b.Vectors(Field.Position);
            var prev = setOrientation && orientationMode == OrientationMode.Velocity ? b.Vectors(Field.PositionPrevious) : null;
            var norm = setOrientation && orientationMode == OrientationMode.Normal ? b.Vectors(Field.Normal) : null;
            var pitch = setOrientation && orientationMode == OrientationMode.Rotations ? b.Floats(Field.Pitch) : null;
            var yaw = setOrientation && orientationMode == OrientationMode.Rotations ? b.Floats(Field.Yaw) : null;
            var roll = setOrientation && orientationMode == OrientationMode.Rotations ? b.Floats(Field.Roll) : null;

            for (int i = 0; i < count; i++)
            {
                int src = reverse ? live - i - firstSource - 1 : i + firstSource;
                int index = Math.Clamp(src, 0, live - 1);
                int cp = firstCp + i;
                target.SetControlPointPosition(cp, pos[index]);
                if (!setOrientation) continue;

                if (orientationMode == OrientationMode.Velocity)
                {
                    var dir = pos[index] - prev[index];
                    if (dir != Vector3.Zero) target.SetControlPointDirection(cp, dir);
                }
                else if (orientationMode == OrientationMode.Normal)
                {
                    var dir = norm[index];
                    if (dir != Vector3.Zero) target.SetControlPointDirection(cp, dir);
                }
                else if (orientationMode == OrientationMode.Rotations)
                {
                    const float Rad2Deg = 180f / MathF.PI;
                    var m = PMath.EulerMatrix(new Vector3(pitch[index] * Rad2Deg, yaw[index] * Rad2Deg, roll[index] * Rad2Deg));
                    target.SetControlPointOrientation(cp,
                        new Vector3(m.M11, m.M12, m.M13),
                        new Vector3(m.M21, m.M22, m.M23),
                        new Vector3(m.M31, m.M32, m.M33));
                }
            }
        }
    }

    public sealed class SetControlPointsToModelParticles : Operator
    {
        public readonly int FirstControlPoint, FirstSourcePoint;
        readonly int numControlPoints;
        public readonly bool FollowAttachment;
        public readonly string Attachment;

        public SetControlPointsToModelParticles(Kv kv) : base(kv)
        {
            FollowAttachment = kv.Bool("m_bAttachment");
            var attachment = FollowAttachment ? kv.Str("m_AttachmentName", "") : "";
            if (!FollowAttachment) kv.Ignore("m_AttachmentName", "read only with m_bAttachment (VRF)");
            Attachment = attachment.Length > 0 ? attachment : null;
            FirstControlPoint = Math.Clamp(kv.Int("m_nFirstControlPoint"), 0, ParticleSystem.MaxControlPoints - 1);
            numControlPoints = kv.Int("m_nNumControlPoints", 1);
            FirstSourcePoint = kv.Int("m_nFirstSourcePoint");
            kv.Ignore("m_bSkin", "skinned mesh attachment binding is driven by the particle model pose");
        }

        public int MaxBoundCount => Math.Max(0, Math.Min(numControlPoints, ParticleSystem.MaxControlPoints - FirstControlPoint));

        public int ActiveCount(int particleCount) => FirstSourcePoint < 0 ? 0
            : Math.Max(0, Math.Min(MaxBoundCount, particleCount - FirstSourcePoint));

        static readonly RenderContext NoView = new RenderContext();
        [ThreadStatic] static List<ModelInstance> instances;
        public override bool UsesControlPointModel => FollowAttachment && !string.IsNullOrEmpty(Attachment);
        internal override bool WritesControlPointOrLifecycle => true;

        public override void Operate(ParticleSystem s, float strength)
        {
            int count = ActiveCount(s.Particles.Count);
            if (!FollowAttachment)
            {
                var pos = s.Particles.Vectors(Field.Position);
                for (int k = 0; k < count; k++) s.SetControlPointPosition(FirstControlPoint + k, pos[FirstSourcePoint + k]);
                return;
            }
            if (Attachment == null || count == 0) return;
            RenderModels renderer = null;
            foreach (var r in s.Definition.Renderers) if (r is RenderModels m) { renderer = m; break; }
            if (renderer == null) return;
            var list = instances ??= new List<ModelInstance>();
            renderer.Fill(s, NoView, list, null);
            foreach (var instance in list)
            {
                int k = instance.ParticleIndex - FirstSourcePoint;
                if (k < 0 || k >= count) continue;
                if (!instance.Model.TryAttachment(Attachment, instance.Sequence, instance.Time, out var local)) continue;
                var world = local * instance.Transform;
                s.SetControlPointPosition(FirstControlPoint + k, world.Translation);
                s.SetControlPointOrientation(FirstControlPoint + k,
                    PMath.SafeNormalize(new Vector3(world.M11, world.M12, world.M13), Vector3.UnitX),
                    PMath.SafeNormalize(new Vector3(world.M21, world.M22, world.M23), Vector3.UnitY),
                    PMath.SafeNormalize(new Vector3(world.M31, world.M32, world.M33), Vector3.UnitZ));
            }
        }
    }
}
