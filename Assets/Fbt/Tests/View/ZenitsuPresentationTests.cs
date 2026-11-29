// Created by ChatGPT/Codex.
using System;
using System.Linq;
using Fbt.Core;
using Fbt.Vfx;
using Fbt.View;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using ParticleSystem = Fbt.Vfx.ParticleSystem;

namespace Fbt.View.Tests
{
    public sealed class ZenitsuPresentationTests
    {
        GameObject zenitsuPrefab;
        GameObject zenitsuInstance;
        Animation zenitsuAnim;
        Transform[] zenitsuAllTransforms;
        Vector3[] bindPositions;
        Quaternion[] bindRotations;
        Vector3[] bindScales;
        Transform[] zenitsuBones;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            zenitsuPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/Zenitsu/HeroGmZenitsu.fbx");
            zenitsuInstance = UnityEngine.Object.Instantiate(zenitsuPrefab);
            zenitsuInstance.hideFlags = HideFlags.HideAndDontSave;
            zenitsuAnim = zenitsuInstance.GetComponent<Animation>();
            zenitsuAllTransforms = zenitsuInstance.GetComponentsInChildren<Transform>(true);
            bindPositions = new Vector3[zenitsuAllTransforms.Length];
            bindRotations = new Quaternion[zenitsuAllTransforms.Length];
            bindScales = new Vector3[zenitsuAllTransforms.Length];
            for (int i = 0; i < zenitsuAllTransforms.Length; i++)
            {
                bindPositions[i] = zenitsuAllTransforms[i].localPosition;
                bindRotations[i] = zenitsuAllTransforms[i].localRotation;
                bindScales[i] = zenitsuAllTransforms[i].localScale;
            }
            zenitsuBones = zenitsuInstance.GetComponentsInChildren<SkinnedMeshRenderer>(true).SelectMany(r => r.bones).Distinct().ToArray();
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            if (zenitsuInstance != null) UnityEngine.Object.DestroyImmediate(zenitsuInstance);
        }

        void RestoreBindPose()
        {
            for (int i = 0; i < zenitsuAllTransforms.Length; i++)
            {
                zenitsuAllTransforms[i].localPosition = bindPositions[i];
                zenitsuAllTransforms[i].localRotation = bindRotations[i];
                zenitsuAllTransforms[i].localScale = bindScales[i];
            }
        }

        // Created by ChatGPT/Codex: every sample named by the combo's current Dota soundevents must be loadable.
        [TestCase("zenitsu_G_ost")]
        [TestCase("zenitsu_G_ost2")]
        [TestCase("zenitsu_G_q")]
        [TestCase("zenitsu_G_q2")]
        [TestCase("zenitsu_G_q3")]
        public void ComboAudio_IsImported(string name)
        {
            var clip = Resources.Load<AudioClip>("Audio/Zenitsu/" + name);
            Assert.IsNotNull(clip);
            Assert.Greater(clip.length, 0f);
            Assert.IsNotNull(Resources.Load<Texture2D>("Hud/zenitsu_g"));
        }

        // Created by ChatGPT/Codex: the stock opening sphere must draw its real mesh and selected material.
        [Test]
        public void TOpeningSphere_HasOriginalGeometryAndSkin12Textures()
        {
            var table = Resources.Load<VfxModelTable>("vfx/models");
            Assert.IsNotNull(table);
            var prefab = table.Find("models/particle/sphere.vmdl");
            Assert.IsNotNull(prefab);
            var mesh = prefab.GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual(354, mesh.vertexCount);
            Assert.AreEqual(648, mesh.triangles.Length / 3);
            Assert.AreEqual(0.0797259f, mesh.vertices.Max(v => v.magnitude), 0.00001f);
            var model = new UnityParticleModel(prefab);
            Assert.AreEqual(14, model.MaterialGroups.Count);
            var material = model.MaterialForSkin(12);
            Assert.AreEqual("materials/models/particle/sphere_shield.vmat", material);
            Assert.IsNotNull(Resources.Load<TextAsset>("vfx/" + material));
            Assert.IsNotNull(Resources.Load<Texture2D>("vfx/materials/particle/sphere_shield_trans"));
            Assert.IsNotNull(Resources.Load<Texture2D>("vfx/materials/particle/sphere_shield_trans_c078e305_trans"));
            Assert.IsFalse(ShaderUtil.ShaderHasError(Shader.Find("Fbt/ParticleModel")));
        }

        [TestCase("1")]
        [TestCase("spell9")]
        [TestCase("spell15")]
        [TestCase("spell8")]
        // Created by ChatGPT/Codex: flight and Q's short preparation use their own original clips.
        [TestCase("spell8_reserve")]
        [TestCase("spell9_reserve")]
        public void ImportedAbilityClip_ActuallyAnimatesTheSkinnedModel(string name)
        {
            var clip = zenitsuAnim[name].clip;
            Assert.IsNotEmpty(AnimationUtility.GetCurveBindings(clip), "An imported clip can exist with no curves.");
            clip.SampleAnimation(zenitsuInstance, 0f);
            var rotations = zenitsuBones.Select(b => b.localRotation).ToArray();
            clip.SampleAnimation(zenitsuInstance, clip.length * 0.5f);
            Assert.IsTrue(zenitsuBones.Where((b, i) => Quaternion.Angle(rotations[i], b.localRotation) > 1f).Any(),
                "The ability clip must move bones bound to the visible mesh.");
        }

        // Created by ChatGPT/Codex: this texture is implicit in the sprite renderer rather than authored in the effect.
        [TestCase("materials/particle/base_sprite")]
        [TestCase("materials/particle/base_trail")]
        [TestCase("materials/particles/light_flare/point_spotlight_cone")]
        [TestCase("materials/particles/light_flare/light_glow_01")]
        [TestCase("materials/particle/particle_flares/basic_flare/basic_flare_rays")]
        [TestCase("materials/particle/particle_flares/particle_flare_009")]
        public void SharedValveFlare_IsImportedAtItsOriginalPath(string path)
        {
            var texture = Resources.Load<Texture2D>("vfx/" + path);
            Assert.IsNotNull(texture, path + " is an original stock texture dependency.");
            Assert.Greater(texture.width, 1);
            Assert.Greater(texture.height, 1);
        }

        [Test]
        public void ZenitsuBreath_EmitsForwardOutOfMouth_NotSideways()
        {
            Assert.IsNotNull(zenitsuPrefab);
            RestoreBindPose();
            // Face Sim/Source +X = Unity +X (same as UnitViews.cs).
            zenitsuInstance.transform.position = Vector3.zero;
            zenitsuInstance.transform.rotation = Quaternion.LookRotation(Vector3.right, Vector3.up);
            var breath = zenitsuAllTransforms.FirstOrDefault(t => t.name == "attach_breath");
            Assert.IsNotNull(breath, "HeroGmZenitsu must have attach_breath.");

            var cp0 = VfxPlayer.ToBoneAttachmentControlPoint(breath.position, breath.rotation);
            var asset = Resources.Load<TextAsset>("vfx/particles/main/heroes/zenitsu/zenitsu_d/zen_breath.vpcf");
            Assert.IsNotNull(asset);
            var def = new ParticleSystemDefinition("zen_breath", asset.text, null);
            var sys = new ParticleSystem(def, seed: 1);
            sys.SetControlPoint(0, cp0);
            sys.Step(1f / 60f);
            sys.Step(1f / 60f);

            var pos = sys.Particles.Vectors(Field.Position);
            var prev = sys.Particles.Vectors(Field.PositionPrevious);
            Assert.Greater(sys.Particles.Count, 0);
            var meanVel = System.Numerics.Vector3.Zero;
            for (int i = 0; i < sys.Particles.Count; i++) meanVel += (pos[i] - prev[i]) / sys.FrameTime;
            meanVel /= sys.Particles.Count;

            // Source +X is forward out of Zenitsu's mouth; previously it emitted along -Y (sideways right).
            Assert.Greater(meanVel.X, 150f, $"Breath velocity should travel forward (+X), got {meanVel}");
            Assert.Less(MathF.Abs(meanVel.Y), meanVel.X * 0.35f, $"Breath velocity should not veer sideways, got {meanVel}");
            Assert.IsFalse(ShaderUtil.ShaderHasError(Shader.Find("Fbt/ParticleSpritecard")));
        }

        [Test]
        public void HeroVisual_PrecacheEffects_AllResolveAndWarmPool()
        {
            foreach (var loadout in new[] { Loadouts.Ikki, Loadouts.Zenitsu })
            {
                var visual = HeroVisual.For(loadout);
                var paths = visual.Effects;
                Assert.IsNotEmpty(paths, $"Expected precache effect list for {loadout}");
                foreach (var path in paths)
                {
                    object def = MdxPath.IsMdx(path) ? (object)VfxLibrary.Mdx(path) : VfxLibrary.Definition(path);
                    Assert.IsNotNull(def, $"Missing imported effect in {loadout} precache list: {path}");
                }
            }
        }
    }
}
