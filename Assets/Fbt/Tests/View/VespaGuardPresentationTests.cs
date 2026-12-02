using System.Collections.Generic;
using System.Linq;
using Fbt.Core;
using Fbt.Core.Tests;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Fbt.View.Tests
{
    public sealed class VespaGuardPresentationTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        [Test]
        public void VespaGuard_VisualsIconMdxAndCodex_AreConfigured()
        {
            var sim = new Simulation();
            var kv = HeroData.Hero(Loadouts.VespaHero);
            var vespa = sim.Spawn(0, System.Numerics.Vector2.Zero, Kv1.Float(kv, "StatusHealth"), Kv1.Float(kv, "MovementSpeed"), Loadouts.Vespa);
            var guard = VespaGuard.Of(vespa);
            Assert.IsNotNull(guard);
            Assert.IsNotNull(guard.Recast);

            var vis = AbilityVisual.For(guard);
            Assert.IsNotNull(vis);
            Assert.AreEqual("Cautious Movement", vis.Title);
            Assert.IsNotNull(vis.IconTexture, "Missing Hud/vespa_guard icon");
            Assert.IsFalse(string.IsNullOrEmpty(vis.GetDescription(guard, vespa)));

            var recastVis = AbilityVisual.For(guard.Recast);
            Assert.IsNotNull(recastVis);
            Assert.IsNotNull(recastVis.IconTexture);
            Assert.AreEqual("lancer2_micro_jump_back", recastVis.DashClip);

            var mdx = VfxLibrary.Mdx(AbilityVisual.VespaHexShieldMdx);
            Assert.IsNotNull(mdx, "Missing yellow-black hexagon shield MDX");
            Assert.GreaterOrEqual(mdx.Textures.Count, 2);
            foreach (var tex in mdx.Textures)
                Assert.IsNotNull(VfxLibrary.Wc3Texture(tex.NormalizedStem), $"Missing WC3 texture '{tex.NormalizedStem}'");

            var kit = CodexCatalog.BuildHeroKit(Loadouts.Vespa, withRelic: false);
            Assert.IsNotNull(kit);
            var guardNode = kit.PrimaryAbilities.FirstOrDefault(n => n.Ability is VespaGuard);
            Assert.IsNotNull(guardNode, "VespaGuard must appear in Codex");
            Assert.AreEqual(1, guardNode.Children.Count, "VespaGuard should expose its T -> T recast child in Codex");
            Assert.IsInstanceOf<VespaGuardRecast>(guardNode.Children[0].Ability);

            // HudModifiers describes ReflectProjectiles defense cleanly.
            sim.AddTalentCurrency(vespa, TalentTier.Yellow, 1);
            sim.UnlockTalent(vespa, VespaTalents.CautiousMovement);
            Assert.IsTrue(sim.Apply(vespa, Order.Cast(10, new System.Numerics.Vector2(300f, 0f))));
            var buffs = new List<HudBuffInfo>(8);
            HudModifiers.Collect(sim, vespa, buffs, includeTooltipText: true);
            var defBuff = buffs.FirstOrDefault(b => b.Key == "defense-10");
            Assert.AreEqual("defense-10", defBuff.Key);
            Assert.AreEqual(HudBuffKind.Parry, defBuff.Kind);
            Assert.AreEqual("LVL 3", defBuff.Badge);
            StringAssert.Contains("отражает снаряды", defBuff.Description);
        }

        [Test]
        public void ApplyVespaGuardPose_ExtendsLeftArmForwardWithVerticalKatanaAndKeepsHarpoonStowed()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/Vespa/vespa.fbx");
            Assert.IsNotNull(prefab, "Missing Assets/Art/Heroes/Vespa/vespa.fbx");
            var inst = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            try
            {
                var anim = inst.GetComponentInChildren<Animation>(true);
                Assert.IsNotNull(anim);
                var clip = anim["lancer2_idle_true"]?.clip;
                Assert.IsNotNull(clip);
                clip.SampleAnimation(inst, 0.2f);

                var rig = UnitViews.BuildVespaComboPoseRig(inst.transform);
                Assert.IsNotNull(rig.HandL);
                Assert.IsNotNull(rig.Katana);
                Assert.IsNotNull(rig.Harpoon);
                Assert.IsNotNull(rig.Scabbard);

                float preHarpoonDist = Vector3.Distance(rig.Harpoon.position, rig.Chest.position);
                UnitViews.ApplyVespaGuardPose(rig, 1f, 0f, 0f);

                // Body turned cleanly sideways (chest facing +X) while head glares forward (+Z).
                Assert.Greater(Vector3.Dot(rig.Chest.forward, Vector3.right), 0.70f,
                    $"Guard stance must stand sideways (Chest.forward={rig.Chest.forward})");
                Assert.Greater(Vector3.Dot(rig.Head.forward, Vector3.forward), 0.80f,
                    $"Head must look straight ahead over the extended left arm (Head.forward={rig.Head.forward})");

                // Left hand extended cleanly forward ahead of chest.
                Assert.Greater(rig.HandL.position.z, rig.Chest.position.z + 0.55f,
                    $"Left guard hand should extend forward ahead of chest (HandL={rig.HandL.position}, Chest={rig.Chest.position})");

                // Scabbard gripped right inside HandL just below the tsuba, with Katana sheathed inside Scabbard.
                Assert.Less(Vector3.Distance(rig.Scabbard.position, rig.HandL.position), 0.28f,
                    "Scabbard mouth must sit just above Vespa's closed left fist");
                Assert.Greater(Vector3.Dot(-rig.Scabbard.right, Vector3.down), 0.90f,
                    "Scabbard (-X) must point vertically downward in guard pose");
                Assert.Less(Vector3.Distance(rig.Katana.position, rig.Scabbard.position), 0.25f,
                    "Katana must remain seated inside the scabbard during guard pose");
                Assert.Greater(Vector3.Dot(rig.Katana.right, Vector3.down), 0.90f,
                    "Sheathed katana blade (+X) must point vertically downward in guard pose");

                // Harpoon remains stowed cleanly on Vespa's back (anchored to Chest, not Scabbard).
                float postHarpoonDist = Vector3.Distance(rig.Harpoon.position, rig.Chest.position);
                Assert.AreEqual(preHarpoonDist, postHarpoonDist, 0.02f, "Harpoon must stay stowed on Vespa's back during guard pose");
            }
            finally
            {
                Object.DestroyImmediate(inst);
            }
        }
    }
}
