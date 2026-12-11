using System.Linq;
using Fbt.Core;
using Fbt.View;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Fbt.View.Tests
{
    public sealed class BillyModelTests
    {
        const string BillyFbxPath = "Assets/Art/Heroes/billy_kid/Billy_model.fbx";

        static readonly string[] RequiredClips =
        {
            "idle", "idle_rare", "run", "walk", "attack", "death", "stun",
            "bullet_idle", "bullet_run", "bullet_walk",
            "trickshot", "triple_shot", "thunderer_fire", "skedaddle", "skedaddle_shoot",
            "jump", "jump_gun",
            "highnoon_draw", "highnoon_aim", "combo_hold", "combo",
        };

        static readonly string[] RequiredAttachments =
        {
            "attach_hitloc", "attach_attack1", "attach_attack2", "attach_head", "Head",
        };

        static readonly string[] DrumTextures =
        {
            "Hud/BillyDrum/drum_steel", "Hud/BillyDrum/drum_orange", "Hud/BillyDrum/drum_red",
            "Hud/BillyDrum/chamber_loaded", "Hud/BillyDrum/chamber_loaded_dim",
            "Hud/BillyDrum/chamber_empty", "Hud/BillyDrum/chamber_empty_red",
            "Hud/BillyDrum/drum_glow_orange", "Hud/BillyDrum/drum_glow_red",
        };

        static readonly string[] BillyAudioClips =
        {
            "Audio/Billy/billy_d_on", "Audio/Billy/billy_d_off", "Audio/Billy/billy_reload",
            "Audio/Billy/billy_ricochet", "Audio/Billy/billy_highnoon_start",
            "Audio/Billy/billy_highnoon_fire", "Audio/Billy/billy_combo_cock",
            "Audio/Billy/billy_combo_fire", "Audio/Billy/billy_impact",
            "Audio/Billy/billy_shot_1", "Audio/Billy/billy_shot_2",
            "Audio/Billy/billy_shot_3", "Audio/Billy/billy_shot_4",
            "Audio/Billy/billy_multi", "Audio/Billy/billy_multi_1", "Audio/Billy/billy_multi_2",
            "Audio/Billy/billy_np_kuraina", "Audio/Billy/billy_np_fire",
            "Audio/Billy/s105_selectnp", "Audio/Billy/s105_skill1", "Audio/Billy/s105_skill2",
            "Audio/Billy/s105_skill3", "Audio/Billy/s105_extraattack", "Audio/Billy/billy_np_duel",
        };

        GameObject billyPrefab;
        GameObject billyInstance;
        Animation billyAnim;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            Fbt.Core.Tests.TestData.EnsureNpcLoaded();
            billyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BillyFbxPath);
            if (billyPrefab != null)
            {
                billyInstance = Object.Instantiate(billyPrefab);
                billyInstance.hideFlags = HideFlags.HideAndDontSave;
                billyAnim = billyInstance.GetComponent<Animation>();
            }
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            if (billyInstance != null) Object.DestroyImmediate(billyInstance);
        }

        [Test]
        public void BillyModel_Imports6CleanMeshesWithMappedMaterialsAlphaClipAndAttachments()
        {
            Assert.IsNotNull(billyPrefab, "Missing " + BillyFbxPath);
            var renderers = billyInstance.GetComponentsInChildren<Renderer>(true);
            Assert.AreEqual(6, renderers.Length, "Billy must keep body + 5 revolver meshes and strip all MMD rigidbodies.");

            int alphaClipCount = 0;
            foreach (var r in renderers)
            {
                foreach (var m in r.sharedMaterials)
                {
                    Assert.IsNotNull(m, $"Null material on {r.name}");
                    Assert.AreEqual("Fbt/HeroLitTwoSided", m.shader.name, $"Material {m.name} should use HeroLitTwoSided.");
                    Assert.IsNotNull(m.GetTexture("_BaseMap"), $"Missing _BaseMap on {r.name}/{m.name}");
                    if (m.IsKeywordEnabled("_ALPHATEST_ON")) alphaClipCount++;
                }
            }
            Assert.AreEqual(4, alphaClipCount, "Eye/eyelight/expression materials must have alpha clip enabled.");

            var nodes = billyInstance.GetComponentsInChildren<Transform>(true);
            foreach (string att in RequiredAttachments)
                Assert.IsNotNull(nodes.FirstOrDefault(t => t.name == att), $"Missing node '{att}' on Billy.");
        }

        [Test]
        public void BillyModel_AllClipsAnimateBonesWithoutDistortingRootScaleOrOrientation()
        {
            Assert.IsNotNull(billyAnim);
            var nodes = billyInstance.GetComponentsInChildren<Transform>(true);
            var head = nodes.First(t => t.name == "Head");
            var gun = nodes.First(t => t.name == "attach_attack1");
            var wristL = nodes.First(t => t.name == "Wrist.L");
            var arm = nodes.First(t => t.name == "billy the kid_arm");
            Vector3 initialArmScale = arm.localScale;

            Vector3 idleGun = default, bulletIdleGun = default, tripleShotGun = default;
            Vector3 jumpGun = default, jumpGunRaised = default;
            Quaternion jumpWristL = default, jumpGunWristL = default;
            foreach (string name in RequiredClips)
            {
                var st = billyAnim[name];
                Assert.IsNotNull(st, $"Missing Billy clip '{name}'.");
                Assert.Greater(st.length, 0f, $"Zero-length clip '{name}'.");
                billyAnim.Play(name);
                st.time = st.length * 0.5f;
                billyAnim.Sample();

                Assert.AreEqual(1f, billyInstance.transform.localScale.x, 1e-3f, $"Clip '{name}' corrupted root scale.");
                Assert.AreEqual(initialArmScale.x, arm.localScale.x, 1e-2f, $"Clip '{name}' corrupted armature scale.");
                Assert.Less(Quaternion.Angle(Quaternion.identity, billyInstance.transform.localRotation), 0.5f,
                    $"Clip '{name}' rotated root transform.");
                Assert.That(head.position.y, Is.InRange(0.2f, 2.5f), $"Head Y out of range in '{name}': {head.position}");

                if (name == "idle") idleGun = gun.position;
                else if (name == "bullet_idle") bulletIdleGun = gun.position;
                else if (name == "triple_shot") tripleShotGun = gun.position;
                else if (name == "jump") { jumpGun = gun.position; jumpWristL = wristL.localRotation; }
                else if (name == "jump_gun") { jumpGunRaised = gun.position; jumpGunWristL = wristL.localRotation; }
            }

            Assert.AreEqual(0.72f, billyAnim["trickshot"].length, 0.02f, "trickshot must use retimed 0.72s choreography.");
            Assert.AreEqual(0.90f, billyAnim["triple_shot"].length, 0.02f, "triple_shot must use retimed 0.90s heavy-shot choreography.");
            Assert.AreEqual(0.78f, billyAnim["thunderer_fire"].length, 0.02f, "thunderer_fire must use retimed 0.78s 3-shot burst.");
            Assert.AreEqual(0.87f, billyAnim["jump"].length, 0.02f, "jump must use retimed 0.87s jump+landing arc.");
            Assert.AreEqual(0.87f, billyAnim["jump_gun"].length, 0.02f, "jump_gun must use retimed 0.87s jump+landing arc.");
            Assert.Greater(Vector3.Distance(idleGun, bulletIdleGun), 0.25f, "bullet_idle must raise the revolver relative to idle.");
            Assert.Greater(tripleShotGun.z, 0.5f, "triple_shot must aim the revolver forward along +Z.");
            Assert.Greater(jumpGunRaised.z - jumpGun.z, 0.35f, "jump_gun must hold the revolver forward compared to holstered jump.");
            Assert.Greater(Quaternion.Angle(jumpWristL, jumpGunWristL), 10f, "BakeStaticBones must preserve distinct Wrist.L poses between jump and jump_gun.");
        }

        [Test]
        public void BillyHudAudioModelTableAndCodex_AllLoadCleanly()
        {
            var hv = HeroVisual.For(Loadouts.Billy);
            Assert.AreEqual("БИЛЛИ КИД", hv.Name);
            Assert.IsNotNull(Resources.Load<Texture2D>(hv.Portrait), "Missing Billy portrait.");
            Assert.IsNotNull(Resources.Load<Texture2D>(hv.TopBanner), "Missing Billy top banner.");

            foreach (string tex in DrumTextures)
                Assert.IsNotNull(Resources.Load<Texture2D>(tex), "Missing drum texture: " + tex);
            foreach (string clip in BillyAudioClips)
                Assert.IsNotNull(Resources.Load<AudioClip>(clip), "Missing audio clip: " + clip);

            var table = Resources.Load<VfxModelTable>("vfx/models");
            Assert.IsNotNull(table);
            var arcsPrefab = table.Find("models/items/windrunner/windrunner_arcana/windranger_arcana_fx_arcs.vmdl");
            var spherePrefab = table.Find("models/props_generic/sphere.vmdl");
            Assert.IsNotNull(arcsPrefab, "Missing WindrangerArcs stock model in VfxModelTable.");
            Assert.IsNotNull(spherePrefab, "Missing GenericSphere stock model in VfxModelTable.");

            var sphereFilter = spherePrefab.GetComponentInChildren<MeshFilter>(true);
            Assert.IsNotNull(sphereFilter?.sharedMesh, "GenericSphere mesh missing.");
            Assert.Less(sphereFilter.sharedMesh.bounds.extents.magnitude, 1.0f,
                $"GenericSphere mesh is oversized ({sphereFilter.sharedMesh.bounds.extents}); glTF node matrix not applied.");

            var arcsModel = VfxLibrary.ModelOf(arcsPrefab);
            Assert.AreEqual(2, arcsModel.MeshGroupCount, "WindrangerArcs must expose 2 bodygroup submodels.");
            Assert.AreEqual(1, arcsModel.BodyGroups.Count, "WindrangerArcs must expose bodygroup 0.");
            Assert.AreEqual(2, arcsModel.RendererMaterialCount, "WindrangerArcs must map 2 per-renderer .vmat materials.");
            foreach (var mf in arcsPrefab.GetComponentsInChildren<MeshFilter>(true))
            {
                Assert.IsNotNull(mf.sharedMesh);
                Assert.Less(mf.sharedMesh.bounds.extents.magnitude, 2.0f,
                    $"WindrangerArcs mesh '{mf.name}' is oversized ({mf.sharedMesh.bounds.extents}).");
            }

            foreach (string vmat in new[]
            {
                "materials/particle/muerta/muerta_projectile_dark.vmat",
                "materials/models/items/windrunner/windrunner_arcana/windranger_arcana_fx_model_arcs_01.vmat",
                "materials/models/items/windrunner/windrunner_arcana/windranger_arcana_fx_model_arc_06.vmat",
            })
            {
                Assert.IsNotNull(VfxLibrary.Vmat(vmat), "Missing stock .vmat: " + vmat);
            }
            Assert.IsNotNull(VfxLibrary.MaterialTexture("materials/particle/muerta/muerta_projectile_dark_color.png"));
            Assert.IsNotNull(VfxLibrary.MaterialTexture("materials/models/items/windrunner/windrunner_arcana/windranger_arcana_fx_model_arcs_01_color.png"));
            Assert.IsNotNull(VfxLibrary.MaterialTexture("materials/models/items/windrunner/windrunner_arcana/windranger_arcana_fx_model_arcs_01_trans.png"));
            Assert.IsNotNull(VfxLibrary.MaterialTexture("materials/models/items/windrunner/windrunner_arcana/windranger_arcana_fx_model_arc_06_color.png"));
            Assert.IsNotNull(VfxLibrary.MaterialTexture("materials/models/items/windrunner/windrunner_arcana/windranger_arcana_fx_model_arc_06_trans.png"));

            var casing = VfxLibrary.Mdx(AbilityVisual.BillyCasingFx);
            Assert.IsNotNull(casing, "Missing Billy casing MDX: " + AbilityVisual.BillyCasingFx);
            Assert.IsEmpty(casing.UnsupportedChunks, "Billy casing MDX has unsupported chunks.");
            Assert.AreEqual(2, casing.Sequences.Count, "Billy casing MDX should keep both Birth trajectory variants.");
            Assert.AreEqual(1, casing.GeosetCount);
            foreach (var tex in casing.Textures)
                Assert.IsNotNull(VfxLibrary.Wc3Texture(tex.NormalizedStem), "Missing Billy casing WC3 texture: " + tex.NormalizedStem);

            var kit = CodexCatalog.BuildHeroKit(Loadouts.Billy, withRelic: true);
            Assert.IsNotNull(kit);
            Assert.AreEqual(7, kit.PrimaryAbilities.Count);
            Assert.AreEqual(1, kit.SecondaryAbilities.Count);
            foreach (var node in kit.PrimaryAbilities)
            {
                Assert.IsNotNull(node.Visual);
                Assert.IsNotNull(node.Visual.IconTexture, $"Missing ability icon for {node.Visual.Title}");
            }
            foreach (var node in kit.SecondaryAbilities)
            {
                Assert.IsNotNull(node.Visual);
                Assert.IsNotNull(node.Visual.IconTexture, $"Missing combo icon for {node.Visual.Title}");
            }
            Assert.IsFalse(string.IsNullOrEmpty(ItemVisual.TitleOf(ItemId.BillyRelic)));
            Assert.IsNotNull(ItemVisual.IconOf(ItemId.BillyRelic));

            var bulletMat = Resources.Load<Material>("Vfx/BillyBulletRef");
            Assert.IsNotNull(bulletMat, "Missing Resources/Vfx/BillyBulletRef.mat for 3D Billy bullets.");
            Assert.AreEqual("Fbt/BillyBullet", bulletMat.shader.name, "BillyBulletRef must use Fbt/BillyBullet shader.");

            var trailMat = Resources.Load<Material>("Vfx/BillyBulletTrailRef");
            Assert.IsNotNull(trailMat, "Missing Resources/Vfx/BillyBulletTrailRef.mat for Billy bullet trails.");
            Assert.AreEqual("Fbt/BillyBulletTrail", trailMat.shader.name, "BillyBulletTrailRef must use Fbt/BillyBulletTrail shader.");
        }
    }
}
