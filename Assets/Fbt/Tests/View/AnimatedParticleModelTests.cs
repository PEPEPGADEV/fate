using System;
using System.IO;
using System.Linq;
using Fbt.Core;
using Fbt.Vfx;
using Fbt.View;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Num = System.Numerics;
using ParticleSystem = Fbt.Vfx.ParticleSystem;

namespace Fbt.View.Tests
{
    public sealed class AnimatedParticleModelTests
    {
        const string ModelPath = "Assets/Art/Heroes/Zenitsu/HeroGmZenitsu.fbx";

        GameObject prefab;
        UnityParticleModel model;
        GameObject instance;
        SkinnedMeshRenderer[] instanceRenderers;

        static Num.Vector3 Source(Vector3 p) => new Num.Vector3(p.x, p.z, p.y) / 0.01f;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            model = new UnityParticleModel(prefab);
            instance = UnityEngine.Object.Instantiate(prefab);
            instance.hideFlags = HideFlags.HideAndDontSave;
            instanceRenderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            model?.DisposeSampler();
            if (instance != null) UnityEngine.Object.DestroyImmediate(instance);
        }

        [SetUp]
        public void ResetInstance()
        {
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            instance.transform.localScale = prefab.transform.localScale;
            for (int i = 0; i < instanceRenderers.Length; i++) instanceRenderers[i].enabled = true;
        }

        [Test]
        public void OriginalZenitsuHitboxes_AreImportedAndResolveToRealBones()
        {
            var geometry = model.Geometry;
            var source = VmdlModel.Parse(File.ReadAllText(Path.ChangeExtension(ModelPath, "vmdl")));
            Assert.AreEqual(source.Hitboxes.Count, geometry.HitboxSets.Values.Sum(b => b.Length));
            Assert.Greater(source.Hitboxes.Count, 50);
            Assert.IsTrue(geometry.HitboxSets.Values.SelectMany(b => b).All(b => b.Bone >= 0 && b.Bone < geometry.BindPose.Length));
            Assert.Greater(geometry.TriangleCount, 1000);
        }

        [Test]
        public void ConvertedMesh_PreservesOriginalGeometricNormals()
        {
            var meshes = model.Geometry.Meshes;
            int checkedCount = 0, meshIndex = 0;
            foreach (var renderer in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var original = renderer.sharedMesh;
                var geometry = meshes[meshIndex++];
                var toRoot = prefab.transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
                var normalTransform = toRoot.inverse.transpose;
                var vertices = original.vertices;
                var triangles = original.triangles;
                for (int i = 0; i < geometry.Triangles.Length; i += 3)
                {
                    int a = geometry.Triangles[i], b = geometry.Triangles[i + 1], c = geometry.Triangles[i + 2];
                    var cross = Num.Vector3.Cross(geometry.Positions[b] - geometry.Positions[a], geometry.Positions[c] - geometry.Positions[a]);
                    if (cross.LengthSquared() < 0.0001f) continue;
                    var n = normalTransform.MultiplyVector(Vector3.Cross(vertices[triangles[i + 1]] - vertices[triangles[i]], vertices[triangles[i + 2]] - vertices[triangles[i]]));
                    var sourceNormal = new Num.Vector3(n.z, -n.x, n.y);
                    Assert.Greater(Num.Vector3.Dot(cross, sourceNormal), 0f, "triangle " + i / 3);
                    checkedCount++;
                }
            }
            Assert.Greater(checkedCount, 1000);
        }

        [Test]
        public void SkinnedGeometry_MatchesUnityBakeMesh_UnderAnimationRotationAndScale()
        {
            var baked = new Mesh();
            try
            {
                instance.transform.SetPositionAndRotation(new Vector3(3, 1, 2), Quaternion.Euler(0, 37, 0));
                instance.transform.localScale *= 1.7f;
                var clip = instance.GetComponent<Animation>()["spell15"].clip;
                clip.SampleAnimation(instance, clip.length * 0.5f);
                var live = new SceneModelObject(model, instance);
                var geometry = model.Geometry;
                var pose = new Num.Matrix4x4[geometry.BindPose.Length];
                live.GetBonePose(pose);
                var renderer = instanceRenderers[0];
                renderer.BakeMesh(baked);
                var expected = baked.vertices;
                var mesh = geometry.Meshes[0];
                Assert.AreEqual(expected.Length, mesh.Positions.Length);
                for (int i = 0; i < expected.Length; i += Math.Max(1, expected.Length / 100))
                {
                    var p = Num.Vector3.Zero;
                    var weights = mesh.Weights[i];
                    for (int k = 0; k < 4; k++)
                    {
                        int bone = PackedBones.Get(mesh.Bones[i], k);
                        float w = k == 0 ? weights.X : k == 1 ? weights.Y : k == 2 ? weights.Z : weights.W;
                        if (w > 0 && bone < pose.Length) p += Num.Vector3.Transform(mesh.Positions[i], mesh.InverseBindPose[bone] * pose[bone] * live.Transform) * w;
                    }
                    // Legacy BakeMesh includes the skeleton's scale, even with useScale=false.
                    var bakedToWorld = Matrix4x4.TRS(renderer.transform.position, renderer.transform.rotation, Vector3.one);
                    Assert.Less(Num.Vector3.Distance(Source(bakedToWorld.MultiplyPoint3x4(expected[i])), p), 0.1f, "vertex " + i);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(baked); }
        }

        [Test]
        public void OriginalStrikeImpact_PlacesParticlesOnTheBoundHeroAwayFromWorldOrigin()
        {
            instance.transform.position = new Vector3(20, 0, 30);
            var live = new SceneModelObject(model, instance);
            const string root = "Assets/Art/Vfx/Resources/vfx/";
            ParticleSystemDefinition Load(string p) => new ParticleSystemDefinition(p, File.ReadAllText(root + p + ".txt"), Load);
            var system = new ParticleSystem(Load("particles/main/heroes/zenitsu/zenitsu_f/zenitsu/zenitsu_strike_impact.vpcf"), 42);
            var cp = ControlPoint.At(Source(instance.transform.position));
            cp.Model = model;
            cp.ModelObject = live;
            system.SetControlPoint(0, cp);
            system.Step(0.016f);
            Assert.Greater(system.Particles.Count, 0);
            for (int i = 0; i < system.Particles.Count; i++)
            {
                Assert.That(system.Particles.Floats(Field.HitboxIndex)[i], Is.InRange(0f, 63f));
                Assert.Less(Num.Vector3.Distance(cp.Position, system.Particles.Vectors(Field.Position)[i]), 500f);
            }
        }

        [Test]
        public void BoneLockedParticle_FollowsTheOriginalHiddenAnimatedModel()
        {
            for (int i = 0; i < instanceRenderers.Length; i++) instanceRenderers[i].enabled = false;
            var clip = instance.GetComponent<Animation>()["spell15"].clip;
            clip.SampleAnimation(instance, 0f);
            var live = new SceneModelObject(model, instance);
            var system = new ParticleSystem(new ParticleSystemDefinition("real", @"{ m_nBehaviorVersion = 12 m_nInitialParticles = 1 m_flConstantLifespan = 10
                m_Initializers = [ { _class = ""C_INIT_CreateOnModel"" m_nDesiredHitbox = 48 m_vecHitBoxScale = [0,0,0] } ]
                m_Operators = [ { _class = ""C_OP_LockToBone"" m_bRigid = true } ] }", null), 42);
            var cp = ControlPoint.At(Num.Vector3.Zero);
            cp.Model = model;
            cp.ModelObject = live;
            system.SetControlPoint(0, cp);
            system.Step(0.1f);
            var before = system.Particles.Vectors(Field.Position)[0];
            clip.SampleAnimation(instance, clip.length * 0.5f);
            system.Step(0.1f);
            var pose = new Num.Matrix4x4[model.Geometry.BindPose.Length];
            live.GetBonePose(pose);
            var box = model.Geometry.HitboxSets["default"][48];
            var expected = Num.Vector3.Transform((box.Min + box.Max) / 2, pose[box.Bone] * live.Transform);
            Assert.Less(Num.Vector3.Distance(expected, system.Particles.Vectors(Field.Position)[0]), 0.1f);
            Assert.Greater(Num.Vector3.Distance(before, system.Particles.Vectors(Field.Position)[0]), 1f);
        }
    }
}
