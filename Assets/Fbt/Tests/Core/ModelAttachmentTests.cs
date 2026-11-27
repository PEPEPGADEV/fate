// Created by ChatGPT/Codex.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Fbt.Vfx;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class ModelAttachmentTests
    {
        sealed class Model : IParticleModel
        {
            public ParticleModelGeometry Geometry { get; } = new ParticleModelGeometry();
            public IReadOnlyList<string> Sequences => Array.Empty<string>();
            public bool IsLooping(int sequence) => false;
            public float CycleFrames(int sequence) => 0;
            public float CycleDuration(int sequence) => 0;
            public bool CanAnimate => false;
            public bool IsTranslucent => false;
            public Vector3 BoundsCenter => (Geometry.BoundsMin + Geometry.BoundsMax) / 2;
            public IReadOnlyList<string> MaterialGroups => Array.Empty<string>();
            public int MeshGroupCount => 1;
            public ulong DefaultMeshGroupMask => 1;
            public IReadOnlyList<int[]> BodyGroups => Array.Empty<int[]>();
            public bool TryAttachment(string name, int sequence, float time, out Matrix4x4 pose) { pose = Matrix4x4.Identity; return false; }
        }
        sealed class ModelObject : IParticleModelObject
        {
            public IParticleModel Model { get; set; }
            public Matrix4x4 Transform { get; set; } = Matrix4x4.Identity;
            public Matrix4x4[] Pose;
            public float Scale => 1;
            public int SequenceIndex => -1;
            public float SequenceRate => 1;
            public void GetBonePose(Matrix4x4[] pose) => Array.Copy(Pose ?? Model.Geometry.BindPose, pose, pose.Length);
        }
        static Model BoxModel()
        {
            var m = new Model(); m.Geometry.BindPose = new[] { Matrix4x4.CreateTranslation(10f, 0f, 0f) };
            m.Geometry.HitboxSets["default"] = new[] { new ModelHitbox(0, -Vector3.One, Vector3.One) };
            return m;
        }
        static ParticleSystem Make(string init, string ops = "", int count = 1) => new ParticleSystem(new ParticleSystemDefinition("model", "{ m_nBehaviorVersion = 12 m_nInitialParticles = " + count
            + " m_flConstantLifespan = 10 m_Initializers = [ " + init + " ] m_Operators = [ " + ops + " ] }", null), 42);
        static ModelObject Bind(ParticleSystem s, Model model, int cp = 0)
        {
            var obj = new ModelObject { Model = model, Pose = model.Geometry.BindPose.ToArray() };
            var control = ControlPoint.At(Vector3.Zero); control.Model = model; control.ModelObject = obj; s.SetControlPoint(cp, control); return obj;
        }
        static void Near(Vector3 expected, Vector3 actual) => Assert.Less(Vector3.Distance(expected, actual), 0.002f);

        [Test]
        public void CreateOnModel_UsesNamedHitboxSetAndModelInput()
        {
            var m = BoxModel(); m.Geometry.HitboxSets["head"] = new[] { new ModelHitbox(0, Vector3.One * 2f, Vector3.One * 3f) };
            var s = Make("{ _class = \"C_INIT_CreateOnModel\" m_HitboxSetName = \"head\" m_modelInput = { m_nType = \"PM_TYPE_CONTROL_POINT\" m_nControlPoint = 2 } }", count: 30);
            Bind(s, m, 2); s.Step(0.1f);
            for (int i = 0; i < s.Particles.Count; i++)
            {
                var p = s.Particles.Vectors(Field.Position)[i];
                Assert.That(p.X, Is.InRange(12f, 13f)); Assert.That(p.Y, Is.InRange(2f, 3f));
                Near(p, s.Particles.Vectors(Field.PositionPrevious)[i]);
            }
        }

        [Test]
        public void DesiredHitboxCP_OverridesTheScalarInput_AndMissingSetUsesDefault()
        {
            var m = BoxModel(); m.Geometry.HitboxSets["default"] = new[] { new ModelHitbox(0,Vector3.Zero,Vector3.One), new ModelHitbox(0,Vector3.One*20,Vector3.One*21) };
            var s = Make("{ _class = \"C_INIT_CreateOnModel\" m_nDesiredHitbox = 0 m_nHitboxValueFromControlPointIndex = 1 m_HitboxSetName = \"missing\" }", count: 10);
            Bind(s,m); s.SetControlPointPosition(1,Vector3.UnitX); s.Step(0.1f);
            for (int i = 0; i < s.Particles.Count; i++) { Assert.AreEqual(1,s.Particles.Floats(Field.HitboxIndex)[i]); Assert.GreaterOrEqual(s.Particles.Vectors(Field.Position)[i].X,30f); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Placement_UsesShellScaleAndRepeatableEvenDistribution(bool even)
        {
            string init = "{ _class = \"C_INIT_CreateOnModel\" m_flShellSize = 0 m_vecHitBoxScale = [0.5,0.5,0.5] m_bEvenDistribution = " + (even ? "true" : "false") + " }";
            var a = Make(init,count:30); var b = Make(init,count:30); Bind(a,BoxModel()); Bind(b,BoxModel()); a.Step(0.1f); b.Step(0.1f);
            for (int i = 0; i < a.Particles.Count; i++)
            {
                var f = a.Particles.Vectors(Field.HitboxOffsetPosition)[i];
                Assert.That(f.X,Is.InRange(0.25f,0.75f)); Assert.That(f.Y,Is.InRange(0.25f,0.75f)); Assert.That(f.Z,Is.InRange(0.25f,0.75f));
                Assert.IsTrue(f.X == 0.25f || f.X == 0.75f || f.Y == 0.25f || f.Y == 0.75f || f.Z == 0.25f || f.Z == 0.75f);
                Near(a.Particles.Vectors(Field.Position)[i],b.Particles.Vectors(Field.Position)[i]);
            }
        }

        [Test]
        public void VolumeWeighting_PicksLargerBoxes_AndBoneModeUsesEightUnitBoxes()
        {
            var m = BoxModel(); m.Geometry.HitboxSets["default"] = new[] { new ModelHitbox(0,Vector3.Zero,Vector3.One),new ModelHitbox(0,Vector3.Zero,Vector3.One*10) };
            var s = Make("{ _class = \"C_INIT_CreateOnModel\" m_bScaleToVolume = true }",count:300); Bind(s,m); s.Step(0.1f);
            Assert.Greater(s.Particles.Floats(Field.HitboxIndex).Take(s.Particles.Count).Count(v=>v==1),290);
            var bones = Make("{ _class = \"C_INIT_CreateOnModel\" m_bUseBones = true m_vecHitBoxScale = [0,0,0] }",count:3); Bind(bones,m); bones.Step(0.1f);
            foreach (var p in bones.Particles.Vectors(Field.Position).Take(3)) Near(new Vector3(10,0,0),p);
        }

        [Test]
        public void DirectionBias_UsesCandidates_InLocalTransformSpace()
        {
            var s = Make("{ _class = \"C_INIT_CreateOnModel\" m_vecDirectionBias = [1000,0,0] m_bLocalCoords = true m_nForceInModel = 20 }",count:100);
            Bind(s,BoxModel()); var cp = s.ControlPoint(0); cp.Forward = Vector3.UnitY; cp.Left = -Vector3.UnitX; s.SetControlPoint(0,cp); s.Step(0.1f);
            Assert.Greater(s.Particles.Vectors(Field.Position).Take(100).Average(v=>v.Y),0.7f);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void WithoutHitboxes_RespectsRenderBoundsFallback(bool enabled)
        {
            var definition = new ParticleSystemDefinition("fallback","{ m_nBehaviorVersion = 12 m_nInitialParticles = 10 m_bShouldHitboxesFallbackToRenderBounds = " + (enabled?"true":"false")
                + " m_Initializers = [ { _class = \"C_INIT_CreateOnModel\" } ] }",null);
            var s = new ParticleSystem(definition,42); var m = new Model(); m.Geometry.BoundsMin = Vector3.One*20; m.Geometry.BoundsMax = Vector3.One*21;
            Bind(s,m); s.Step(0.1f);
            Assert.AreEqual(enabled, s.Particles.Vectors(Field.Position)[0].X >= 20f);
        }

        [Test]
        public void UnwrittenFields_PreserveEarlierPreviousPositionAndHitboxData()
        {
            var s = Make(@"{ _class = ""C_INIT_InitVec"" m_nOutputField = 2 m_InputValue = [40,50,60] }
                { _class = ""C_INIT_InitFloat"" m_nOutputField = 14 m_InputValue = 7 }
                { _class = ""C_INIT_InitVec"" m_nOutputField = 15 m_InputValue = [2,3,4] }
                { _class = ""C_INIT_CreateOnModel"" }");
            Bind(s,BoxModel()); s.Step(0.1f);
            Near(new Vector3(40,50,60),s.Particles.Vectors(Field.PositionPrevious)[0]);
            Assert.AreEqual(7,s.Particles.Floats(Field.HitboxIndex)[0]); Near(new Vector3(2,3,4),s.Particles.Vectors(Field.HitboxOffsetPosition)[0]);
        }

        [Test]
        public void BoneVelocity_IsInheritedAndCapped()
        {
            var s = new ParticleSystem(new ParticleSystemDefinition("velocity",@"{ m_nBehaviorVersion = 12 m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_ContinuousEmitter"" m_flEmitRate = 10 } ]
                m_Initializers = [ { _class = ""C_INIT_CreateOnModel"" m_flBoneVelocity = 2 m_flMaxBoneVelocity = 5 } ] }",null),42);
            var obj = Bind(s,BoxModel()); s.Step(0.1f); obj.Pose[0] = Matrix4x4.CreateTranslation(20,0,0); int first = s.Particles.Count; s.Step(0.1f);
            Assert.Greater(s.Particles.Count,first);
            Assert.AreEqual(5f,(s.Particles.Vectors(Field.Position)[first].X-s.Particles.Vectors(Field.PositionPrevious)[first].X)/s.PreviousStep,0.002f);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Lock_FollowsBoneAnimation_WithoutAddingSpuriousVelocity(bool rigid)
        {
            var s = Make("{ _class = \"C_INIT_CreateOnModel\" }","{ _class = \"C_OP_LockToBone\" m_bRigid = " + (rigid?"true":"false") + " }",10);
            var obj = Bind(s,BoxModel()); s.Step(0.1f); var old = s.Particles.Vectors(Field.Position).Take(10).ToArray();
            obj.Pose[0] = Matrix4x4.CreateTranslation(30,20,0); s.Step(0.1f);
            for (int i=0;i<10;i++) { Near(old[i]+new Vector3(20,20,0),s.Particles.Vectors(Field.Position)[i]); Near(s.Particles.Vectors(Field.Position)[i],s.Particles.Vectors(Field.PositionPrevious)[i]); }
        }

        [Test]
        public void Lock_FadesByAge_ThenJumpOverridesFadeAndZeroPreviousScale()
        {
            var s = Make("{ _class = \"C_INIT_CreateOnModel\" }","{ _class = \"C_OP_LockToBone\" m_flLifeTimeFadeStart = 0.1 m_flLifeTimeFadeEnd = 0.3 m_flPrevPosScale = 0 m_flJumpThreshold = 100 }");
            var obj=Bind(s,BoxModel()); s.Step(0.1f); var before=s.Particles.Vectors(Field.Position)[0]; var prev=s.Particles.Vectors(Field.PositionPrevious)[0];
            obj.Pose[0]=Matrix4x4.CreateTranslation(20,0,0); s.Step(0.1f);
            float weight=1f-(s.ParticleAge(0)-0.1f)/0.2f;
            Near(before+Vector3.UnitX*10*weight,s.Particles.Vectors(Field.Position)[0]); Near(prev,s.Particles.Vectors(Field.PositionPrevious)[0]);
            s.Step(0.2f); before=s.Particles.Vectors(Field.Position)[0]; obj.Pose[0]=Matrix4x4.CreateTranslation(25,0,0); s.Step(0.1f); Near(before,s.Particles.Vectors(Field.Position)[0]);
            s.SetControlPointPosition(0,new Vector3(200,0,0)); obj.Pose[0]=Matrix4x4.CreateTranslation(225,0,0); s.Step(0.1f);
            Near(before+Vector3.UnitX*200,s.Particles.Vectors(Field.Position)[0]); Near(prev+Vector3.UnitX*200,s.Particles.Vectors(Field.PositionPrevious)[0]);
        }

        [TestCase("PARTICLE_ROTATION_LOCK_NORMAL")]
        [TestCase("PARTICLE_ROTATION_LOCK_ROTATIONS")]
        public void Lock_InheritsBoneRotation(string type)
        {
            var s=Make("{ _class = \"C_INIT_CreateOnModel\" }","{ _class = \"C_OP_LockToBone\" m_nRotationSetType = \""+type+"\" }");
            var m=BoxModel(); m.Geometry.BindPose[0]=Matrix4x4.Identity; var obj=Bind(s,m); s.Step(0.1f); s.Particles.Vectors(Field.Normal)[0]=Vector3.UnitX;
            obj.Pose[0]=Matrix4x4.CreateRotationZ(MathF.PI/2); s.Step(0.1f);
            if(type=="PARTICLE_ROTATION_LOCK_NORMAL") Near(Vector3.UnitY,s.Particles.Vectors(Field.Normal)[0]);
            else Assert.AreEqual(MathF.PI/2,s.Particles.Floats(Field.Yaw)[0],0.002f);
        }

        [Test]
        public void RigidRotation_UsesAuthoredAnglesAndLerp_WithDisabledPositionFields()
        {
            var s=Make("{ _class = \"C_INIT_CreateOnModel\" }",@"{ _class = ""C_OP_LockToBone"" m_nFieldOutput = 19 m_nFieldOutputPrev = 19
                m_nRotationSetType = ""PARTICLE_ROTATION_LOCK_NORMAL"" m_bRigidRotationLock = true m_vecRotation = [0,0,90] m_flRotLerp = 0.25 }");
            var m=BoxModel(); m.Geometry.BindPose[0]=Matrix4x4.Identity; Bind(s,m); s.Step(0.1f);
            s.Particles.Vectors(Field.Normal)[0]=Vector3.UnitX; var p=s.Particles.Vectors(Field.Position)[0]; s.Step(0.1f);
            Near(new Vector3(0.75f,0.25f,0),s.Particles.Vectors(Field.Normal)[0]); Near(p,s.Particles.Vectors(Field.Position)[0]);
        }

        [Test]
        public void MeshPlacement_SkinsAllFourBones_PreservesPackedIndices_AndShellNormal()
        {
            var m=new Model(); m.Geometry.BindPose=Enumerable.Range(0,4).Select(i=>Matrix4x4.CreateTranslation(i*4,0,0)).ToArray();
            ulong packed=PackedBones.Pack(0,0)|PackedBones.Pack(1,1)|PackedBones.Pack(2,2)|PackedBones.Pack(3,3);
            m.Geometry.Meshes=new[]{new ParticleMesh { Positions=new[]{Vector3.Zero,Vector3.UnitX,Vector3.UnitY}, Triangles=new[]{0,1,2},
                Bones=new[]{packed,packed,packed}, Weights=Enumerable.Repeat(new Vector4(0.25f),3).ToArray(), InverseBindPose=Enumerable.Repeat(Matrix4x4.Identity,4).ToArray() }};
            var s=Make("{ _class = \"C_INIT_CreateOnModel\" m_bUseMesh = true m_flShellSize = 2 }",count:20); Bind(s,m); s.Step(0.1f);
            for(int i=0;i<20;i++)
            {
                var p=s.Particles.Vectors(Field.Position)[i]; Assert.That(p.X,Is.InRange(6f,7f)); Assert.AreEqual(1f,p.Z,0.001f);
                Near(Vector3.UnitZ,s.Particles.Vectors(Field.Normal)[i]); Assert.AreEqual(packed,s.Particles.BoneIndices[i]);
                Assert.AreEqual(packed,s.Particles.InitialBoneIndices[i]); Near(Vector3.UnitX,s.Particles.Vectors(Field.BoneWeights)[i]);
            }
        }

        [Test]
        public void PackedBoneAttributes_SurviveCompactionAndResetOnNewParticles()
        {
            var b=new ParticleBuffer(3); b.Add(); b.Add(); b.BoneIndices[1]=0xfffe12345678abcdUL; b.SaveInitial(0); b.Kill(0); b.PruneKilled();
            Assert.AreEqual(0xfffe12345678abcdUL,b.BoneIndices[0]); Assert.AreEqual(b.BoneIndices[0],b.InitialBoneIndices[0]);
            b.Clear(); b.Add(); Assert.AreEqual(ulong.MaxValue,b.BoneIndices[0]);
        }
    }
}
