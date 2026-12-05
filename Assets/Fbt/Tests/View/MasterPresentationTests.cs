using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Fbt.Core;
using Fbt.Tools;
using Fbt.View;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Fbt.View.Tests
{
    public sealed class MasterPresentationTests
    {
        const string HeroRoot = "Assets/Data/Resources/npc/heroes/";
        const string MasterRoot = "Assets/Data/Resources/npc/masters/";

        static readonly Dictionary<string, GameObject> Prefabs = new Dictionary<string, GameObject>(StringComparer.Ordinal);

        [OneTimeSetUp]
        public static void LoadAllMasterAndHeroData() => Fbt.Core.Tests.TestData.EnsureNpcLoaded();

        static GameObject LoadPrefab(string path)
        {
            if (Prefabs.TryGetValue(path, out var cached) && cached != null) return cached;
            return Prefabs[path] = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        [Test]
        public void UnityManifest_ParsesMaterialsClipsAndBodygroupsWithoutVmat()
        {
            const string json = @"{
  ""primaryMeshSource"": ""nanaya.fbx"",
  ""scale"": 1.0,
  ""materials"": [
    { ""from"": ""Imported Material 1"", ""texture"": ""body.png"", ""twoSided"": true },
    { ""from"": ""imported material 2"", ""texture"": ""blade.png"" }
  ],
  ""hiddenNodes"": [ ""Geoset_3"" ],
  ""clips"": [
    {
      ""name"": ""stand"",
      ""source"": ""nanaya.fbx"",
      ""startFrame"": 10,
      ""endFrame"": 67,
      ""looping"": true,
      ""fadeIn"": 0.15,
      ""fadeOut"": 0.2,
      ""bodygroups"": [
        { ""frame"": 0, ""node"": ""Geoset_3"", ""visible"": false },
        { ""frame"": 12, ""node"": ""Geoset_3"", ""visible"": true }
      ]
    },
    {
      ""name"": ""death"",
      ""startFrame"": 70,
      ""endFrame"": 110,
      ""looping"": false
    }
  ]
}";
            var model = VmdlModelImporter.ParseUnityManifest(json);
            Assert.IsNotNull(model);
            Assert.AreEqual("nanaya.fbx", model.PrimaryMeshSource);
            Assert.AreEqual(1f, model.Scale, 1e-5f);
            Assert.AreEqual("body.png", model.Materials["imported material 1"]);
            Assert.AreEqual("blade.png", model.Materials["imported material 2"]);
            Assert.IsTrue(model.TwoSidedMaterials.Contains("imported material 1"));
            Assert.IsFalse(model.TwoSidedMaterials.Contains("imported material 2"));
            Assert.IsTrue(VmdlModelImporter.IsDirectTextureTarget("body.png"));
            Assert.IsFalse(VmdlModelImporter.IsDirectTextureTarget("body"));
            CollectionAssert.Contains(model.HiddenNodes, "Geoset_3");
            Assert.IsTrue(model.BodygroupNodes.Contains("Geoset_3"));

            Assert.AreEqual(2, model.Clips.Count);
            var stand = model.Clips[0];
            Assert.AreEqual("stand", stand.Name);
            Assert.AreEqual("nanaya.fbx", stand.Source);
            Assert.AreEqual(10, stand.StartFrame);
            Assert.AreEqual(67, stand.EndFrame);
            Assert.IsTrue(stand.Looping);
            Assert.AreEqual(0.15f, stand.FadeIn, 1e-5f);
            Assert.AreEqual(0.2f, stand.FadeOut, 1e-5f);
            Assert.AreEqual(2, stand.Bodygroups.Count);
            Assert.AreEqual(0, stand.Bodygroups[0].Frame);
            Assert.IsFalse(stand.Bodygroups[0].Visible);
            Assert.AreEqual("Geoset_3", stand.Bodygroups[0].Nodes[0]);
            Assert.AreEqual(12, stand.Bodygroups[1].Frame);
            Assert.IsTrue(stand.Bodygroups[1].Visible);

            var death = model.Clips[1];
            Assert.AreEqual("death", death.Name);
            Assert.AreEqual("nanaya.fbx", death.Source);
            Assert.IsFalse(death.Looping);
            Assert.AreEqual(-1f, death.Framerate, 1e-5f);
        }

        [Test]
        public void StripMeshSuffix_MatchesBlenderMultiMeshNodesOnly()
        {
            Assert.AreEqual("0003_Lhand00", VmdlModel.StripMeshSuffix("0003_Lhand00_mesh0003"));
            Assert.AreEqual("0008_Rhand01", VmdlModel.StripMeshSuffix("0008_Rhand01_mesh0008"));
            Assert.AreEqual("Geoset_5", VmdlModel.StripMeshSuffix("Geoset_5"));
            Assert.AreEqual("Geoset_12", VmdlModel.StripMeshSuffix("Geoset_12"));
        }

        [TestCase("Assets/Art/Heroes/Ikki/htyh2222.fbx", new[] { "stand", "walk", "death", "attack_2", "spell_ready", "spell_four", "spell_channel", "spell_channel_one" }, new[] { "attach_sword", "attach_sword1", "attach_hitloc" })]
        [TestCase("Assets/Art/Heroes/Zenitsu/HeroGmZenitsu.fbx", new[] { "stand", "walk", "death", "spell9", "spell15" }, new[] { "attach_breath", "attach_hitloc" })]
        [TestCase("Assets/Art/Masters/Kiritsugu/qs.fbx", new[] { "stand", "walk", "death", "spell_5", "spell_7" }, new[] { "attach_gun" })]
        [TestCase("Assets/Art/Masters/Rin/rin2.fbx", new[] { "stand", "rin2", "rin_shot", "rin_stones", "death" }, new[] { "attach_gun" })]
        [TestCase("Assets/Art/Masters/Ilyasviel/iliya.fbx", new[] { "stand", "iliya_spell", "death" }, new string[0])]
        [TestCase("Assets/Art/Masters/BerserkerCar/berserker_car.fbx", new[] { "stand", "spell_two", "spell_three", "spell_four", "spell_five" }, new[] { "attach_hand_hit" })]
        [TestCase("Assets/Art/Masters/Len/len.fbx", new[] { "stand", "walk", "death", "spell1", "spell12", "spell14" }, new[] { "attach_hitloc" })]
        [TestCase("Assets/Art/Masters/LenCat/lencat.fbx", new[] { "stand", "walk" }, new string[0])]
        [TestCase("Assets/Art/Masters/Shiro/shirou.fbx", new[] { "stand", "shirou_anim" }, new[] { "attach_hand" })]
        public void MasterAndSummonPrefabs_HaveExpectedClipsAttachmentsAndNoRendererEnableCurves(
            string fbxPath, string[] requiredClips, string[] requiredAttachments)
        {
            var prefab = LoadPrefab(fbxPath);
            Assert.IsNotNull(prefab, "Missing prefab: " + fbxPath);
            Assert.IsNotNull(prefab.GetComponent<Animation>(), "Missing Animation on " + fbxPath);

            var allTransforms = prefab.GetComponentsInChildren<Transform>(true).Select(t => t.name).ToHashSet();
            foreach (string att in requiredAttachments)
                Assert.IsTrue(allTransforms.Contains(att), $"{fbxPath} missing attachment {att}");

            // Read AnimationStates from a temporary inactive instance rather than the persistent FBX asset:
            // indexing Animation[clip] on a persistent asset allocates native AnimationState GCHandles that
            // survive in AssetDatabase and assert inside Animation::RebuildOnDomainReload.
            var holder = new GameObject("PrefabClipAuditHolder") { hideFlags = HideFlags.HideAndDontSave };
            holder.SetActive(false);
            try
            {
                var anim = UnityEngine.Object.Instantiate(prefab, holder.transform).GetComponent<Animation>();
                foreach (string clipName in requiredClips)
                {
                    var state = anim[clipName];
                    Assert.IsNotNull(state, $"{fbxPath} missing clip '{clipName}'");
                    var bindings = AnimationUtility.GetCurveBindings(state.clip);
                    Assert.IsNotEmpty(bindings, $"{fbxPath}:{clipName} has no curves");
                    Assert.IsFalse(bindings.Any(b => typeof(Renderer).IsAssignableFrom(b.type) && b.propertyName == "m_Enabled"),
                        $"{fbxPath}:{clipName} still carries FBX Renderer.m_Enabled curves");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }

        [Test]
        public void PermanentlyExcludedShadowQuads_AreRemovedAndBodygroupsSelectExactMeshes()
        {
            var bgType = typeof(Bodygroups);
            var init = bgType.GetMethod("Init", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            var applyAt = bgType.GetMethod("ApplyAt", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            var setHidden = bgType.GetMethod("SetMeshHidden", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

            // Kiritsugu: Geoset_12 shadow quad removed; Geoset_5 pistol enabled on stand, spell_5, and paused spell_7.
            var kiriPrefab = LoadPrefab("Assets/Art/Masters/Kiritsugu/qs.fbx");
            Assert.IsNull(kiriPrefab.transform.Find("Geoset_12")?.GetComponent<Renderer>(), "Kiritsugu Geoset_12 floor quad must not have a Renderer");
            var kiri = UnityEngine.Object.Instantiate(kiriPrefab);
            kiri.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var renderers = kiri.GetComponentsInChildren<Renderer>(true);
                var bg = kiri.AddComponent<Bodygroups>();
                init.Invoke(bg, new object[] { renderers });
                var anim = kiri.GetComponent<Animation>();
                foreach (string clip in new[] { "stand", "spell_5", "spell_7" })
                {
                    applyAt.Invoke(bg, new object[] { anim[clip].clip, 0f });
                    Assert.IsTrue(kiri.transform.Find("Geoset_5").GetComponent<Renderer>().enabled, $"Kiritsugu pistol Geoset_5 must be enabled in {clip}");
                    for (int g = 7; g <= 11; g++)
                        Assert.IsFalse(kiri.transform.Find("Geoset_" + g).GetComponent<Renderer>().enabled, $"Kiritsugu Geoset_{g} must stay hidden in {clip}");
                }
                setHidden.Invoke(bg, new object[] { true, renderers });
                Assert.IsTrue(renderers.All(r => !r.enabled), "SetMeshHidden(true) must hide all Kiritsugu renderers");
                setHidden.Invoke(bg, new object[] { false, renderers });
                Assert.IsTrue(kiri.transform.Find("Geoset_5").GetComponent<Renderer>().enabled, "SetMeshHidden(false) must restore active Geoset_5");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(kiri);
            }

            // LenCat: Geoset_3 shadow quad removed.
            var catPrefab = LoadPrefab("Assets/Art/Masters/LenCat/lencat.fbx");
            Assert.IsNull(catPrefab.transform.Find("Geoset_3")?.GetComponent<Renderer>(), "LenCat Geoset_3 floor quad must not have a Renderer");

            // Rin: exactly 2 hand meshes enabled (1 left + 1 right) instead of all 7.
            var rinPrefab = LoadPrefab("Assets/Art/Masters/Rin/rin2.fbx");
            var rin = UnityEngine.Object.Instantiate(rinPrefab);
            rin.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var renderers = rin.GetComponentsInChildren<Renderer>(true);
                var bg = rin.AddComponent<Bodygroups>();
                init.Invoke(bg, new object[] { renderers });
                var anim = rin.GetComponent<Animation>();
                foreach (string clip in new[] { "stand", "rin2", "rin_shot", "rin_stones", "death" })
                {
                    applyAt.Invoke(bg, new object[] { anim[clip].clip, 0f });
                    int enabledHands = renderers.Count(r => r.name.IndexOf("hand", StringComparison.OrdinalIgnoreCase) >= 0 && r.enabled);
                    Assert.AreEqual(2, enabledHands, $"Rin clip '{clip}' must enable exactly 2 hand meshes, got {enabledHands}");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rin);
            }

            // Ilyasviel: exactly 2 hand meshes enabled instead of all 4.
            var ilyaPrefab = LoadPrefab("Assets/Art/Masters/Ilyasviel/iliya.fbx");
            var ilya = UnityEngine.Object.Instantiate(ilyaPrefab);
            ilya.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var renderers = ilya.GetComponentsInChildren<Renderer>(true);
                var bg = ilya.AddComponent<Bodygroups>();
                init.Invoke(bg, new object[] { renderers });
                var anim = ilya.GetComponent<Animation>();
                foreach (string clip in new[] { "stand", "iliya_spell", "death" })
                {
                    applyAt.Invoke(bg, new object[] { anim[clip].clip, 0f });
                    int enabledHands = renderers.Count(r => r.name.IndexOf("hand", StringComparison.OrdinalIgnoreCase) >= 0 && r.enabled);
                    Assert.AreEqual(2, enabledHands, $"Ilyasviel clip '{clip}' must enable exactly 2 hand meshes, got {enabledHands}");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(ilya);
            }
        }

        [Test]
        public void AllMasterVfxConstantsIconsAndAudio_ExistWithFullChildClosure()
        {
            const string vfxRoot = "Assets/Art/Vfx/Resources/vfx/";
            var effectConstants = typeof(AbilityVisual).GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.IsLiteral && f.FieldType == typeof(string) && f.Name.EndsWith("Effect", StringComparison.Ordinal))
                .Select(f => (string)f.GetRawConstantValue())
                .Where(v => v.StartsWith("particles/", StringComparison.Ordinal))
                .ToList();
            Assert.GreaterOrEqual(effectConstants.Count, 20);

            var queue = new Queue<string>(effectConstants);
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            while (queue.Count > 0)
            {
                string p = queue.Dequeue();
                if (!visited.Add(p)) continue;
                string file = vfxRoot + p + ".txt";
                Assert.IsTrue(File.Exists(file), "Missing imported VFX file in closure: " + p);
                var root = Kv3.Parse(File.ReadAllText(file));
                if (root.TryGetValue("m_Children", out var chObj) && chObj is List<object> children)
                {
                    foreach (var entry in children.OfType<Dictionary<string, object>>())
                    {
                        if (entry.TryGetValue("m_bDisableChild", out var dis) && dis is true) continue;
                        if (entry.TryGetValue("m_ChildRef", out var cr) && cr is string childRef)
                        {
                            string clean = Regex.Replace(childRef, "^resource:\"|\"$", "").ToLowerInvariant();
                            if (!string.IsNullOrEmpty(clean)) queue.Enqueue(clean);
                        }
                    }
                }
            }

            string[] requiredIcons =
            {
                "Hud/cmd_seal_1", "Hud/cmd_seal_2", "Hud/cmd_seal_3", "Hud/cmd_seal_4",
                "Hud/master_intervention", "Hud/master_resonator",
                "Hud/kiritsugu_f", "Hud/kiritsugu_passive", "Hud/kiritsugu_portrait",
                "Hud/rin_f", "Hud/rin_passive", "Hud/rin_portrait",
                "Hud/iliya_f", "Hud/iliya_q", "Hud/iliya_passive", "Hud/ilyasviel_portrait",
                "Hud/len_f", "Hud/len_f2", "Hud/len_passive", "Hud/len_portrait",
                "Hud/shiro_f", "Hud/shiro_passive", "Hud/shiro_portrait",
            };
            foreach (string icon in requiredIcons)
                Assert.IsNotNull(Resources.Load<Texture2D>(icon), "Missing HUD icon: " + icon);

            string[] requiredAudio =
            {
                "Audio/Masters/e_seal", "Audio/Masters/kiritsugu_f", "Audio/Masters/kiritsugu_summon",
                "Audio/Masters/rin_f", "Audio/Masters/rin_f_hit", "Audio/Masters/rin_f_gem",
                "Audio/Masters/rin_f_voice", "Audio/Masters/rin_f_gem_voice",
                "Audio/Masters/iliya_q", "Audio/Masters/pupugus_rage_1", "Audio/Masters/pupugus_rage_2", "Audio/Masters/pupugus_hit",
                "Audio/Masters/len_f", "Audio/Masters/len_f_attack_1", "Audio/Masters/len_f_attack_2",
                "Audio/Masters/len_f_attack_3", "Audio/Masters/len_f_attack_6", "Audio/Masters/len_f_attack_7",
                "Audio/Masters/len_f_attack_clones",
            };
            foreach (string sfx in requiredAudio)
                Assert.IsNotNull(Resources.Load<AudioClip>(sfx), "Missing Master audio clip: " + sfx);
        }

        [Test]
        public void MasterHudVisuals_CoverAllMastersUpgradedFormsAndModifiers()
        {
            var sim = new Simulation();
            foreach (string mLoadout in Loadouts.PlayableMasters)
            {
                var hero = sim.Spawn(0, System.Numerics.Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
                var master = sim.SpawnMaster(hero, mLoadout);
                foreach (bool upgraded in new[] { false, true })
                {
                    master.MasterUpgraded = upgraded;
                    foreach (var ability in master.Abilities)
                    {
                        if (ability is MasterCoreAbility || ability is LenCatDash) continue;
                        var vis = AbilityVisual.For(ability, upgraded);
                        Assert.IsNotNull(vis, $"Missing AbilityVisual for {mLoadout} {ability.GetType().Name} (upgraded={upgraded})");
                        var tex = vis.IconTexture;
                        Assert.IsNotNull(tex, $"Missing icon texture for {ability.GetType().Name}");
                        Assert.AreEqual(1, tex.mipmapCount, $"Mipmaps must be disabled on {tex.name}");
                        string desc = vis.GetDescription(ability, master);
                        Assert.IsFalse(string.IsNullOrWhiteSpace(desc), $"Empty tooltip for {ability.GetType().Name}");
                    }
                }
                var hVis = HeroVisual.For(mLoadout);
                var portrait = hVis.PortraitTexture;
                var banner = hVis.TopBannerTexture;
                Assert.IsNotNull(portrait, $"Missing Master portrait for {mLoadout}");
                Assert.AreEqual(1, portrait.mipmapCount);
                if (banner != null) Assert.AreEqual(1, banner.mipmapCount);
            }
        }

        [Test]
        public void SwitchingControlledHero_PreservesIkkiTPreparingAnimationAndGhosts()
        {
            var server = new Simulation();
            var ikki = server.Spawn(0, System.Numerics.Vector2.Zero, 10000f, 300f, Loadouts.Ikki);
            var zenitsu = server.Spawn(1, new System.Numerics.Vector2(400f, 0f), 10000f, 300f, Loadouts.Zenitsu);
            server.Apply(ikki, Order.Cast(10, System.Numerics.Vector2.Zero));
            server.Step();

            byte[] Snapshot(Simulation s)
            {
                using var ms = new MemoryStream();
                using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true)) s.WriteState(w);
                return ms.ToArray();
            }

            var client = new ClientPrediction();
            client.ResetControl(Snapshot(server), ikki.Id, 0.0);

            var uvType = typeof(UnitViews);
            var entryType = uvType.GetNestedType("Entry", BindingFlags.NonPublic);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
            var bind = uvType.GetMethod("Bind", flags);
            var markSeen = uvType.GetMethod("MarkSeen", flags);
            var showHeavySlash = uvType.GetMethod("ShowHeavySlash", flags);
            var entriesField = uvType.GetField("entries", flags);
            var boundUnitField = uvType.GetField("boundUnitId", flags);

            var hostGo = new GameObject("UnitViewsTestHost") { hideFlags = HideFlags.HideAndDontSave };
            hostGo.SetActive(false);
            var ikkiPrefab = LoadPrefab("Assets/Art/Heroes/Ikki/htyh2222.fbx");
            var modelGo = UnityEngine.Object.Instantiate(ikkiPrefab);
            modelGo.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var uv = hostGo.AddComponent<UnitViews>();
                bind.Invoke(uv, new object[] { client });

                var entry = Activator.CreateInstance(entryType);
                entryType.GetField("Transform").SetValue(entry, modelGo.transform);
                entryType.GetField("Animation").SetValue(entry, modelGo.GetComponent<Animation>());
                entryType.GetField("ActionRemaining").SetValue(entry, 0.8f);
                entryType.GetField("TGhostRemaining").SetValue(entry, 4);
                entryType.GetField("TStage").SetValue(entry, HeavySlashStage.Preparing);
                entryType.GetField("SeenTCastId").SetValue(entry, IkkiT.Of(client.World.GetUnit(ikki.Id)).CastId);
                entryType.GetField("Clip").SetValue(entry, "spell_channel_one");
                entryType.GetField("Resync").SetValue(entry, false);
                entryType.GetField("WasUsingPredicted").SetValue(entry, true);
                ((System.Collections.IList)entriesField.GetValue(uv)).Add(entry);

                client.ResetControl(Snapshot(server), zenitsu.Id, 0.05);
                bind.Invoke(uv, new object[] { client });

                Assert.AreEqual(zenitsu.Id, (int)boundUnitField.GetValue(uv));
                Assert.IsFalse((bool)entryType.GetField("Resync").GetValue(entry), "control switch must not trigger full resync");
                Assert.Greater((float)entryType.GetField("ActionRemaining").GetValue(entry), 0f, "control switch must not clear active cast timer");
                Assert.AreEqual(4, (int)entryType.GetField("TGhostRemaining").GetValue(entry), "control switch must not cancel remaining T ghosts");

                var drawnIkki = client.Remote.World.GetUnit(ikki.Id);
                markSeen.Invoke(uv, new object[] { entry, client.Remote.World, drawnIkki, false });
                Assert.AreEqual(4, (int)entryType.GetField("TGhostRemaining").GetValue(entry));
                Assert.AreEqual(HeavySlashStage.Preparing, (HeavySlashStage)entryType.GetField("TStage").GetValue(entry));

                // ShowHeavySlash keeps spell_channel_one during Preparing even if Clip was cleared.
                entryType.GetField("Clip").SetValue(entry, null);
                showHeavySlash.Invoke(uv, new object[] { entry, 0, drawnIkki, true, false });
                Assert.AreEqual("spell_channel_one", (string)entryType.GetField("Clip").GetValue(entry));
                Assert.AreEqual(float.PositiveInfinity, (float)entryType.GetField("ActionRemaining").GetValue(entry));

                // Canceling Preparing drops ActionRemaining immediately.
                server.ApplyModifier<StunModifier>(ikki, zenitsu, 1f);
                server.Step();
                Assert.AreEqual(HeavySlashStage.None, IkkiT.Of(ikki).Stage);
                showHeavySlash.Invoke(uv, new object[] { entry, 0, ikki, true, false });
                Assert.AreEqual(0f, (float)entryType.GetField("ActionRemaining").GetValue(entry));

                // Rebinding to a brand-new ClientPrediction still performs a full reset.
                entryType.GetField("ActionRemaining").SetValue(entry, 0.5f);
                entryType.GetField("TGhostRemaining").SetValue(entry, 3);
                bind.Invoke(uv, new object[] { new ClientPrediction() });
                Assert.IsTrue((bool)entryType.GetField("Resync").GetValue(entry));
                Assert.AreEqual(0f, (float)entryType.GetField("ActionRemaining").GetValue(entry));
                Assert.AreEqual(0, (int)entryType.GetField("TGhostRemaining").GetValue(entry));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(modelGo);
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }

        [Test]
        public void ApplyUnitAlpha_SwapsToDepthPrepassTranslucentAndRestoresOpaque()
        {
            var hostGo = new GameObject("UnitViewsAlphaTest") { hideFlags = HideFlags.HideAndDontSave };
            hostGo.SetActive(false);
            var uv = hostGo.AddComponent<UnitViews>();
            var ikkiPrefab = LoadPrefab("Assets/Art/Heroes/Ikki/htyh2222.fbx");
            var modelGo = UnityEngine.Object.Instantiate(ikkiPrefab, hostGo.transform);
            modelGo.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var renderers = modelGo.GetComponentsInChildren<Renderer>(true);
                Assert.IsNotEmpty(renderers);
                var origMats = renderers.Select(r => r.sharedMaterials.ToArray()).ToArray();
                var origShadows = renderers.Select(r => r.shadowCastingMode).ToArray();
                var origTex = origMats[0][0].GetTexture("_BaseMap");

                var entryType = typeof(UnitViews).GetNestedType("Entry", BindingFlags.NonPublic);
                var entry = Activator.CreateInstance(entryType);
                entryType.GetField("Renderers").SetValue(entry, renderers);

                var applyAlpha = typeof(UnitViews).GetMethod("ApplyUnitAlpha", BindingFlags.Instance | BindingFlags.NonPublic);
                var disposeTrans = typeof(UnitViews).GetMethod("DisposeHeroTranslucentMaterials", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(applyAlpha);

                var stealthTint = new Color(0.74f, 0.86f, 1f, 1f);
                applyAlpha.Invoke(uv, new object[] { entry, 0.45f, stealthTint, true, false });

                Assert.IsTrue((bool)entryType.GetField("UsingTranslucentMaterials").GetValue(entry));
                var firstMat = renderers[0].sharedMaterials[0];
                Assert.IsNotNull(firstMat);
                Assert.AreEqual("Fbt/HeroTranslucent", firstMat.shader.name);
                Assert.AreEqual((int)UnityEngine.Rendering.RenderQueue.Transparent, firstMat.renderQueue);
                Assert.AreEqual(origTex, firstMat.GetTexture("_BaseMap"));
                Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, renderers[0].shadowCastingMode);

                var mpb = new MaterialPropertyBlock();
                renderers[0].GetPropertyBlock(mpb);
                Assert.AreEqual(0.45f, mpb.GetFloat("_Alpha"), 1e-4f);
                Assert.AreEqual(stealthTint, mpb.GetColor("_Tint"));
                Assert.AreEqual(1f, mpb.GetFloat("_Stealth"), 1e-4f);
                Assert.AreEqual(0f, mpb.GetFloat("_Chameleon"), 1e-4f);

                // Second fade step updates MPB without replacing material instances.
                applyAlpha.Invoke(uv, new object[] { entry, 0.2f, stealthTint, true, false });
                Assert.AreSame(firstMat, renderers[0].sharedMaterials[0]);
                renderers[0].GetPropertyBlock(mpb);
                Assert.AreEqual(0.2f, mpb.GetFloat("_Alpha"), 1e-4f);

                // Returning to full opacity restores exact original opaque materials and shadows.
                applyAlpha.Invoke(uv, new object[] { entry, 1f, Color.white, false, false });
                Assert.IsFalse((bool)entryType.GetField("UsingTranslucentMaterials").GetValue(entry));
                for (int i = 0; i < renderers.Length; i++)
                {
                    CollectionAssert.AreEqual(origMats[i], renderers[i].sharedMaterials);
                    Assert.AreEqual(origShadows[i], renderers[i].shadowCastingMode);
                }

                disposeTrans.Invoke(uv, null);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(modelGo);
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }
    }
}
