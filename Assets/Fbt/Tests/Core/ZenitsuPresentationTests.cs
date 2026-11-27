// Created by ChatGPT/Codex.
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Fbt.Core.Tests
{
    public sealed class ZenitsuPresentationTests
    {
        // Created by ChatGPT/Codex: every sample named by the combo's current Dota soundevents must be loadable.
        [TestCase("zenitsu_G_ost")]
        [TestCase("zenitsu_G_ost2")]
        [TestCase("zenitsu_G_q")]
        [TestCase("zenitsu_G_q2")]
        [TestCase("zenitsu_G_q3")]
        public void ComboAudio_IsImported(string name)
        {
            var clip = Resources.Load<AudioClip>("Audio/Zenitsu/" + name);
            Assert.IsNotNull(clip); Assert.Greater(clip.length, 0f);
            Assert.IsNotNull(Resources.Load<Texture2D>("Hud/zenitsu_g"));
        }

        // Created by ChatGPT/Codex: the stock opening sphere must draw its real mesh and selected material.
        [Test]
        public void TOpeningSphere_HasOriginalGeometryAndSkin12Textures()
        {
            var table = Resources.Load<ScriptableObject>("vfx/models");
            var prefab = (GameObject)table.GetType().GetMethod("Find").Invoke(table, new object[] { "models/particle/sphere.vmdl" });
            Assert.IsNotNull(prefab);
            var mesh = prefab.GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual(354, mesh.vertexCount);
            Assert.AreEqual(648, mesh.triangles.Length / 3);
            Assert.AreEqual(0.0797259f, mesh.vertices.Max(v => v.magnitude), 0.00001f);
            var type = System.AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Fbt.View.UnityParticleModel")).First(t => t != null);
            var model = (Fbt.Vfx.IParticleModel)System.Activator.CreateInstance(type, new object[] { prefab });
            Assert.AreEqual(14, model.MaterialGroups.Count);
            var material = (string)type.GetMethod("MaterialForSkin").Invoke(model, new object[] { 12 });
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
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/Zenitsu/HeroGmZenitsu.fbx");
            var instance = Object.Instantiate(prefab);
            instance.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var clip = instance.GetComponent<Animation>()[name].clip;
                Assert.IsNotEmpty(AnimationUtility.GetCurveBindings(clip), "An imported clip can exist with no curves.");
                var bones = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true).SelectMany(r => r.bones).Distinct().ToArray();
                clip.SampleAnimation(instance, 0f);
                var rotations = bones.Select(b => b.localRotation).ToArray();
                clip.SampleAnimation(instance, clip.length * 0.5f);
                Assert.IsTrue(bones.Where((b, i) => Quaternion.Angle(rotations[i], b.localRotation) > 1f).Any(),
                    "The ability clip must move bones bound to the visible mesh.");
            }
            finally { Object.DestroyImmediate(instance); }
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
    }
}
