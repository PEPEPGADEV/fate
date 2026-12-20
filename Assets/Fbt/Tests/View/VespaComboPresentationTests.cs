using System.Collections.Generic;
using System.IO;
using Fbt.Core;
using Fbt.View;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Fbt.View.Tests
{
    public sealed class VespaComboPresentationTests
    {
        const string DataDir = "Assets/Data/Resources/npc/";

        [OneTimeSetUp]
        public void LoadData()
        {
            HeroData.Load(File.ReadAllText(DataDir + "heroes/vespa/vespa.kv.txt"));
            HeroData.Load(File.ReadAllText(DataDir + "heroes/vespa/vespa_abilities.kv.txt"));
        }

        [Test]
        public void AbilityVisual_VespaCombo_HasIconTitleAndDescription()
        {
            var sim = new Simulation();
            var kv = HeroData.Hero(Loadouts.VespaHero);
            var v = sim.Spawn(0, System.Numerics.Vector2.Zero, Kv1.Float(kv, "StatusHealth"), Kv1.Float(kv, "MovementSpeed"), Loadouts.Vespa);
            var combo = VespaCombo.Of(v);
            Assert.IsNotNull(combo);

            var vis = AbilityVisual.For(combo);
            Assert.IsNotNull(vis);
            Assert.AreEqual("Rend Space", vis.Title);
            Assert.AreEqual("Hud/vespa_g", vis.Icon);
            Assert.IsNotNull(Resources.Load<Texture2D>(vis.Icon), $"Missing HUD icon {vis.Icon}");
            string desc = vis.DescribeWithUnit?.Invoke(combo, v);
            Assert.IsFalse(string.IsNullOrEmpty(desc));
            StringAssert.Contains("Rend Space", desc);
        }

        [Test]
        public void RendSpaceShaderPass_ExistsAndTogglesCleanly()
        {
            var shader = Shader.Find("Fbt/HoverOutline");
            Assert.IsNotNull(shader, "Fbt/HoverOutline shader must exist");
            Assert.GreaterOrEqual(shader.passCount, 6, "Fbt/HoverOutline must include Pass 5 RendSpaceComposite");

            HoverOutlineRenderFeature.ClearRendSpace();
            Assert.IsFalse(HoverOutlineRenderFeature.HasRendSpace);

            HoverOutlineRenderFeature.SetRendSpace(
                new Vector2(0.5f, 0.5f), new Vector2(0.98f, -0.17f),
                intensity: 1f, shear: 0.04f, halfGap: 0.012f, vignette: 0.9f, flash: 0.5f, phase: 0.4f);
            Assert.IsTrue(HoverOutlineRenderFeature.HasRendSpace);

            HoverOutlineRenderFeature.ClearRendSpace();
            Assert.IsFalse(HoverOutlineRenderFeature.HasRendSpace);
        }

        [Test]
        public void SideCameraFrame_TracksLowSideProfileAndZoomsForFinisherWindup()
        {
            var victim = new Vector3(10f, 0f, 5f);
            var vespa = new Vector3(15f, 0f, 5f);
            var lineDir = Vector3.right;
            var sideDir = Vector3.back;

            UnitViews.ComputeVespaSideCameraFrame(
                VespaComboStage.SlashDash, 0.5f, vespa, victim, lineDir, sideDir, 10.5f,
                out var slashPos, out var slashLook, out _);
            UnitViews.ComputeVespaSideCameraFrame(
                VespaComboStage.FinisherWindup, 1f, vespa, victim, lineDir, sideDir, 10.5f,
                out var windupPos, out var windupLook, out _);
            UnitViews.ComputeVespaSideCameraFrame(
                VespaComboStage.RendSpaceFreeze, 0.5f, vespa, victim, lineDir, sideDir, 10.5f,
                out var rendPos, out var rendLook, out _);

            // Low heroic side angle (not top-down): horizontal distance far exceeds camera height.
            float slashHoriz = Vector2.Distance(new Vector2(slashPos.x, slashPos.z), new Vector2(slashLook.x, slashLook.z));
            Assert.Greater(slashHoriz, 7f);
            Assert.Less(slashPos.y, 3.5f);

            // FinisherWindup zooms in closely onto Vespa's crouch pose.
            float windupHoriz = Vector2.Distance(new Vector2(windupPos.x, windupPos.z), new Vector2(windupLook.x, windupLook.z));
            Assert.Less(windupHoriz, slashHoriz - 2f, "FinisherWindup should zoom in close on Vespa");
            Assert.Less(Vector3.Distance(new Vector3(windupLook.x, 0f, windupLook.z), vespa), 1.5f);

            // RendSpaceFreeze pulls back out wide to frame both Vespa and the victim in side profile.
            float rendHoriz = Vector2.Distance(new Vector2(rendPos.x, rendPos.z), new Vector2(rendLook.x, rendLook.z));
            Assert.Greater(rendHoriz, windupHoriz + 2f);
        }

        [TestCase(Loadouts.Vespa, "Assets/Art/Heroes/Vespa/vespa.fbx")]
        [TestCase(Loadouts.Ikki, "Assets/Art/Heroes/Ikki/htyh_fixed.fbx")]
        [TestCase(Loadouts.Zenitsu, "Assets/Art/Heroes/Zenitsu/zenitsu_anim_fixed.fbx")]
        [TestCase(Loadouts.Valencina, "Assets/Art/Heroes/valencina/valencina.fbx")]
        public void HeadBoneAndDecapitationMeshExtraction_WorksForAllPlayableHeroes(string loadout, string fbxPath)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            Assert.IsNotNull(prefab, $"Missing hero prefab at {fbxPath}");

            var inst = Object.Instantiate(prefab);
            var extracted = new List<(Mesh mesh, Material[] materials)>();
            try
            {
                var headBone = UnitViews.ResolveHeadBone(inst.transform, loadout);
                Assert.IsNotNull(headBone, $"Could not resolve head bone for {loadout}");

                var renderers = inst.GetComponentsInChildren<Renderer>(true);
                bool ok = UnitViews.ExtractSeveredHeadMeshes(renderers, headBone, out _, extracted);
                Assert.IsTrue(ok, $"Failed to extract severed head mesh for {loadout}");
                Assert.Greater(extracted.Count, 0);

                int totalTriangles = 0;
                for (int i = 0; i < extracted.Count; i++)
                {
                    Assert.IsNotNull(extracted[i].mesh);
                    totalTriangles += extracted[i].mesh.triangles.Length / 3;
                }
                Assert.Greater(totalTriangles, 20, $"Extracted head for {loadout} has too few triangles ({totalTriangles})");
            }
            finally
            {
                for (int i = 0; i < extracted.Count; i++)
                    if (extracted[i].mesh != null) Object.DestroyImmediate(extracted[i].mesh);
                Object.DestroyImmediate(inst);
            }
        }
    }
}
