using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fbt.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View.Tests
{
    public sealed class VespaPresentationTests
    {
        const string VespaDataDir = "Assets/Data/Resources/npc/heroes/vespa/";

        GameObject vespaPrefab;
        GameObject vespaInstance;
        GameObject harpoonPrefab;
        Animation vespaAnim;
        Transform[] vespaBones;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            HeroData.Load(File.ReadAllText(VespaDataDir + "vespa.kv.txt"));
            HeroData.Load(File.ReadAllText(VespaDataDir + "vespa_abilities.kv.txt"));

            vespaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/Vespa/vespa.fbx");
            harpoonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/Vespa/vespa_harpoon.fbx");
            if (vespaPrefab != null)
            {
                vespaInstance = Object.Instantiate(vespaPrefab);
                vespaInstance.hideFlags = HideFlags.HideAndDontSave;
                vespaAnim = vespaInstance.GetComponent<Animation>();
                vespaBones = vespaInstance.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                    .SelectMany(r => r.bones)
                    .Distinct()
                    .ToArray();
            }
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            if (vespaInstance != null) Object.DestroyImmediate(vespaInstance);
        }

        [Test]
        public void VespaModel_ImportsWithMeshHarpoonAndMappedMaterials()
        {
            Assert.IsNotNull(vespaPrefab);
            var renderers = vespaInstance.GetComponentsInChildren<Renderer>(true);
            var harpoon = renderers.FirstOrDefault(r =>
                r.name == "Mesh_harpoon" || (r is SkinnedMeshRenderer smr && smr.sharedMesh?.name == "Mesh_harpoon"));
            Assert.IsNotNull(harpoon, "Secondary RenderMeshFile must not strip Mesh_harpoon");
            Assert.IsTrue(harpoon.enabled);

            foreach (var r in renderers)
            {
                foreach (var m in r.sharedMaterials)
                {
                    Assert.IsNotNull(m, $"Null material on {r.name}");
                    Assert.AreEqual("Universal Render Pipeline/Lit", m.shader.name);
                    Assert.IsNotNull(m.GetTexture("_BaseMap"), $"Missing _BaseMap on {r.name}/{m.name}");
                    Assert.IsFalse(m.IsKeywordEnabled("_EMISSION"), $"Stray _EMISSION on {r.name}/{m.name}");
                    Assert.AreEqual(Color.black, m.GetColor("_EmissionColor"), $"Stray _EmissionColor on {r.name}/{m.name}");
                }
            }
        }

        [Test]
        public void HarpoonModel_ImportsWithMappedMaterial()
        {
            Assert.IsNotNull(harpoonPrefab);
            var inst = Object.Instantiate(harpoonPrefab);
            try
            {
                var renderers = inst.GetComponentsInChildren<Renderer>(true);
                Assert.IsNotEmpty(renderers);
                foreach (var r in renderers)
                {
                    foreach (var m in r.sharedMaterials)
                    {
                        Assert.IsNotNull(m);
                        Assert.IsNotNull(m.GetTexture("_BaseMap"), $"Missing _BaseMap on harpoon/{m.name}");
                        Assert.IsFalse(m.IsKeywordEnabled("_EMISSION"), $"Stray _EMISSION on harpoon/{m.name}");
                        Assert.AreEqual(Color.black, m.GetColor("_EmissionColor"), $"Stray _EmissionColor on harpoon/{m.name}");
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(inst);
            }
        }

        [Test]
        public void HarpoonModel_AlignsCenteredAlongForwardWithTipPositiveZ()
        {
            Assert.IsNotNull(harpoonPrefab);
            var pivot = UnitViews.CreateAlignedHarpoon(harpoonPrefab, null, 0, applyNightGlow: false);
            try
            {
                var filters = pivot.GetComponentsInChildren<MeshFilter>(true);
                Assert.IsNotEmpty(filters);
                var min = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
                var max = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
                var zs = new List<float>(3072);
                foreach (var f in filters)
                {
                    var mesh = f.sharedMesh;
                    Assert.IsNotNull(mesh);
                    var l2w = f.transform.localToWorldMatrix;
                    foreach (var v in mesh.vertices)
                    {
                        var wp = l2w.MultiplyPoint3x4(v);
                        min = Vector3.Min(min, wp);
                        max = Vector3.Max(max, wp);
                        zs.Add(wp.z);
                    }
                }

                var center = (min + max) * 0.5f;
                var size = max - min;
                Assert.Less(center.magnitude, 0.02f, $"Aligned harpoon must be centered at origin, got {center}");
                Assert.AreEqual(1.86f, size.z, 0.05f, $"Harpoon length along +Z should normalize to 1.86m, got {size}");
                Assert.Greater(size.z, size.x * 5f, "Harpoon must be aligned along Z, not X");
                Assert.Greater(size.z, size.y * 5f, "Harpoon must be aligned along Z, not Y");

                float loCut = min.z + size.z * 0.35f;
                float hiCut = max.z - size.z * 0.35f;
                int loCount = zs.Count(z => z <= loCut);
                int hiCount = zs.Count(z => z >= hiCut);
                Assert.Less(hiCount, loCount, $"Sparse spear tip must point to +Z (hi={hiCount}, lo={loCount})");
            }
            finally
            {
                Object.DestroyImmediate(pivot);
            }
        }

        [TestCase("lancer2_idle")]
        [TestCase("lancer2_idle_true")]
        [TestCase("lancer2_walk")]
        [TestCase("lancer2_walk1")]
        [TestCase("lancer2_death")]
        [TestCase("lancer2_attack_poke")]
        [TestCase("lancer2_attack_thrash")]
        [TestCase("lancer2_slash_attack")]
        [TestCase("lancer2_micro_jump_back")]
        [TestCase("lancer2_jump_pierce")]
        [TestCase("lancer2_prepare_for_pierce")]
        [TestCase("lancer2_pierce")]
        [TestCase("lancer2_rush_attack")]
        [TestCase("lancer2_gae_bolg_cast")]
        [TestCase("lancer2_jump")]
        [TestCase("lancer2_jump_end1")]
        [TestCase("lancer2_cast")]
        public void VespaClips_ImportAndAnimateSkinnedBones(string clipName)
        {
            Assert.IsNotNull(vespaAnim);
            var state = vespaAnim[clipName];
            Assert.IsNotNull(state, $"Missing clip '{clipName}' on vespa.fbx");
            var clip = state.clip;
            Assert.IsNotEmpty(AnimationUtility.GetCurveBindings(clip));

            clip.SampleAnimation(vespaInstance, 0f);
            var startPos = vespaBones.Select(b => b.localPosition).ToArray();
            var startRot = vespaBones.Select(b => b.localRotation).ToArray();
            clip.SampleAnimation(vespaInstance, clip.length * 0.5f);
            bool moved = vespaBones.Where((b, i) =>
                Quaternion.Angle(startRot[i], b.localRotation) > 0.5f
                || Vector3.Distance(startPos[i], b.localPosition) > 0.001f).Any();
            Assert.IsTrue(moved, $"Clip '{clipName}' did not animate skinned bones.");
        }

        [Test]
        public void VisualsAndSounds_AllResolveWithVespaEffects()
        {
            var heroVis = HeroVisual.For(Loadouts.Vespa);
            Assert.IsFalse(string.IsNullOrEmpty(heroVis.Name));
            Assert.IsFalse(string.IsNullOrEmpty(heroVis.ShortName));
            Assert.IsNotNull(heroVis.PortraitTexture, "Missing Hud/vespa_portrait texture");
            Assert.IsNotNull(heroVis.TopBannerTexture, "Missing Hud/vespa_top texture");
            Assert.IsNotEmpty(heroVis.Effects);

            foreach (var fxPath in heroVis.Effects)
            {
                if (Fbt.Vfx.MdxPath.IsMdx(fxPath))
                {
                    var def = VfxLibrary.Mdx(fxPath);
                    Assert.IsNotNull(def, $"Missing WC3 MDX effect: {fxPath}");
                    foreach (var tex in def.Textures)
                    {
                        if (string.IsNullOrEmpty(tex.NormalizedStem)) continue;
                        Assert.IsNotNull(VfxLibrary.Wc3Texture(tex.NormalizedStem), $"Missing WC3 texture {tex.NormalizedStem} for {fxPath}");
                    }
                }
                else
                {
                    var def = VfxLibrary.Definition(fxPath);
                    Assert.IsNotNull(def, $"Missing VPCF effect: {fxPath}");
                }
            }

            var sim = new Simulation();
            var kv = HeroData.Hero(Loadouts.VespaHero);
            var vespa = sim.Spawn(0, System.Numerics.Vector2.Zero, Kv1.Float(kv, "StatusHealth"), Kv1.Float(kv, "MovementSpeed"), Loadouts.Vespa);

            for (int i = 0; i < vespa.Abilities.Count; i++)
            {
                var ab = vespa.Abilities[i];
                var vis = AbilityVisual.For(ab);
                Assert.IsNotNull(vis, $"Missing AbilityVisual for {ab.GetType().Name}");
                Assert.IsNotNull(vis.IconTexture, $"Missing icon texture for {ab.GetType().Name} ({vis.Icon})");
                Assert.IsFalse(string.IsNullOrEmpty(vis.Title));
                Assert.IsFalse(string.IsNullOrEmpty(vis.GetDescription(ab, vespa)));

                foreach (var sound in new[] { vis.CastSound, vis.ExecuteSound, vis.DashSound, vis.DashSoundAlt, vis.FinishSound })
                {
                    if (string.IsNullOrEmpty(sound)) continue;
                    var clip = Resources.Load<AudioClip>("Audio/" + sound);
                    Assert.IsNotNull(clip, $"Missing audio resource Audio/{sound}");
                }
            }

            foreach (var extra in new[]
            {
                "Vespa/vespa_pierce_1_1",
                "Vespa/vespa_jump_crash",
                "Vespa/vespa_r_hit",
                "Vespa/vespa_r_recall",
                "Vespa/vespa_e2_dash",
                "Vespa/vespa_f_thunder_tail",
                "Vespa/vespa_w_strike",
                "Vespa/vespa_w_dash",
                "Vespa/vespa_r_rip",
            })
                Assert.IsNotNull(Resources.Load<AudioClip>("Audio/" + extra), $"Missing audio resource Audio/{extra}");
            foreach (var slash in UnitViews.VespaSlashSounds)
                Assert.IsNotNull(Resources.Load<AudioClip>("Audio/" + slash), $"Missing Vespa slash audio Audio/{slash}");
            foreach (var voice in UnitViews.AllVespaVoiceClips)
                Assert.IsNotNull(Resources.Load<AudioClip>("Audio/" + voice), $"Missing Vespa voice resource Audio/{voice}");

            var wTex = Resources.Load<Texture2D>("Hud/vespa_w");
            Assert.IsNotNull(wTex);
            Assert.AreEqual(256, wTex.width, "vespa_w should be the 256x256 Harpoon Throw icon");
            Assert.AreEqual(256, wTex.height);
            Assert.IsNotNull(AbilityVisual.VespaTremorIcon, "Missing Hud/vespa_tremor icon");
            Assert.IsNotNull(AbilityVisual.VespaYellowHarpoonIcon, "Missing Hud/vespa_yellow_harpoon icon");
            Assert.IsNotNull(AbilityVisual.VespaLightningFastIcon, "Missing Hud/vespa_lightning_fast icon");
            var fTex = Resources.Load<Texture2D>("Hud/vespa_f");
            Assert.IsNotNull(fTex, "Missing Hud/vespa_f icon");
            Assert.AreEqual(256, fTex.width);
            Assert.AreEqual(256, fTex.height);
        }

        static Unit SpawnTestVespa(Simulation sim, int team, float x, float y)
        {
            var kv = HeroData.Hero(Loadouts.VespaHero);
            return sim.Spawn(team, new System.Numerics.Vector2(x, y), Kv1.Float(kv, "StatusHealth"), Kv1.Float(kv, "MovementSpeed"), Loadouts.Vespa);
        }

        [Test]
        public void HudModifiers_CollectsTremorAndYellowHarpoonStacks()
        {
            var sim = new Simulation();
            var vespa = SpawnTestVespa(sim, 0, 0f, 0f);
            var enemy = sim.Spawn(1, new System.Numerics.Vector2(150f, 0f), 2000f, 300f);
            var buffs = new List<HudBuffInfo>(8);

            // E cast (0.1s castpoint) -> 1/3 Yellow Harpoon buff on Vespa, x1 Tremor debuff on enemy.
            Assert.IsTrue(sim.Apply(vespa, Order.Cast(3, enemy.Position)));
            for (int i = 0; i < 7; i++) sim.Step();
            HudModifiers.Collect(sim, enemy, buffs);
            var tremorBuff = buffs.FirstOrDefault(b => b.Key == "vespa-tremor");
            Assert.AreEqual("vespa-tremor", tremorBuff.Key);
            Assert.AreEqual(HudBuffKind.Debuff, tremorBuff.Kind);
            Assert.AreEqual("×1", tremorBuff.Badge);
            Assert.AreSame(AbilityVisual.VespaTremorIcon, tremorBuff.Icon);
            Assert.Greater(tremorBuff.Remaining, 0f);
            Assert.IsFalse(string.IsNullOrEmpty(tremorBuff.Description));

            HudModifiers.Collect(sim, vespa, buffs);
            var harpoonBuff = buffs.FirstOrDefault(b => b.Key == "vespa-yellow-harpoon");
            Assert.AreEqual("vespa-yellow-harpoon", harpoonBuff.Key);
            Assert.AreEqual(HudBuffKind.Buff, harpoonBuff.Kind);
            Assert.AreEqual("1/3", harpoonBuff.Badge);
            Assert.AreSame(AbilityVisual.VespaYellowHarpoonIcon, harpoonBuff.Icon);
            Assert.Greater(harpoonBuff.Remaining, 0f);

            // Reset E CD via W and Q1 to reach 3/3 Yellow Harpoon stacks -> Ready status kind.
            Assert.IsTrue(sim.Apply(vespa, Order.Cast(2, new System.Numerics.Vector2(50f, 0f))));
            for (int i = 0; i < 20; i++) sim.Step();
            Assert.IsTrue(sim.Apply(vespa, Order.Cast(3, enemy.Position)));
            for (int i = 0; i < 7; i++) sim.Step();
            Assert.IsTrue(sim.Apply(vespa, Order.Cast(0, enemy.Position)));
            for (int i = 0; i < 22; i++) sim.Step();
            Assert.IsTrue(sim.Apply(vespa, Order.Cast(3, enemy.Position)));
            for (int i = 0; i < 7; i++) sim.Step();

            HudModifiers.Collect(sim, vespa, buffs);
            harpoonBuff = buffs.FirstOrDefault(b => b.Key == "vespa-yellow-harpoon");
            Assert.AreEqual(HudBuffKind.Ready, harpoonBuff.Kind);
            Assert.AreEqual("3/3", harpoonBuff.Badge);

            // Client-mirror prediction fallback: non-authority simulation updates VespaE.HarpoonStacks without YellowHarpoonModifier.
            var mirror = new Simulation(isAuthority: false);
            var mirrorVespa = SpawnTestVespa(mirror, 0, 0f, 0f);
            var mirrorEnemy = mirror.Spawn(1, new System.Numerics.Vector2(150f, 0f), 2000f, 300f);
            Assert.IsTrue(mirror.Apply(mirrorVespa, Order.Cast(3, mirrorEnemy.Position)));
            for (int i = 0; i < 7; i++) mirror.Step();
            Assert.IsNull(YellowHarpoonModifier.Of(mirrorVespa));
            HudModifiers.Collect(mirror, mirrorVespa, buffs);
            var fallbackBuff = buffs.FirstOrDefault(b => b.Key == "vespa-yellow-harpoon");
            Assert.AreEqual("vespa-yellow-harpoon", fallbackBuff.Key);
            Assert.AreEqual("1/3", fallbackBuff.Badge);
        }

        [Test]
        public void UnitBars_ShowsOverheadTremorCounterAndHidesAfterBurst()
        {
            var sim = new Simulation();
            var vespa = SpawnTestVespa(sim, 0, 0f, 0f);
            var enemy = sim.Spawn(1, new System.Numerics.Vector2(200f, 0f), 2000f, 300f);

            var barsContainer = new VisualElement();
            var combatContainer = new VisualElement();
            var bars = new UnitBars(barsContainer, combatContainer);

            // Apply 2 Tremor stacks (E hit + Q1 hit).
            Assert.IsTrue(sim.Apply(vespa, Order.Cast(3, enemy.Position)));
            for (int i = 0; i < 7; i++) sim.Step();
            Assert.IsTrue(sim.Apply(vespa, Order.Cast(0, new System.Numerics.Vector2(400f, 0f))));
            for (int i = 0; i < 20; i++) sim.Step();
            Assert.AreEqual(2, TremorModifier.Of(enemy)?.Stacks);

            bars.SyncUnitBar(0, sim, sim, vespa, vespa, enemy, new Vector2(300f, 200f), showBars: true, showNumbers: true, dt: 0.016f);
            var enemyBar = barsContainer[0];
            var tremorPill = enemyBar.Q(className: "world-tremor");
            var tremorCount = enemyBar.Q<Label>(className: "world-tremor-count");
            Assert.IsNotNull(tremorPill);
            Assert.AreEqual(DisplayStyle.Flex, tremorPill.style.display.value);
            Assert.AreEqual("2", tremorCount.text);

            // T impalement triggers Tremor Burst -> consumes Tremor and hides the overhead counter.
            Assert.IsTrue(sim.Apply(vespa, Order.Cast(6, enemy.Position)));
            for (int i = 0; i < 36; i++) sim.Step();
            Assert.IsNull(TremorModifier.Of(enemy));
            Assert.IsTrue(enemy.IsStunned);

            bars.SyncUnitBar(0, sim, sim, vespa, vespa, enemy, new Vector2(300f, 200f), showBars: true, showNumbers: true, dt: 0.016f);
            Assert.AreEqual(DisplayStyle.None, tremorPill.style.display.value);
        }

        [Test]
        public void VespaW_ChargeCooldown_ReportsRestoreTimeWhenChargesSpent()
        {
            var sim = new Simulation();
            var vespa = SpawnTestVespa(sim, 0, 0f, 0f);
            var w = VespaW.Of(vespa);
            Assert.IsNotNull(w);
            Assert.AreEqual((0f, 0f), w.ChargeCooldown);

            for (int c = 0; c < w.MaxCharges; c++)
            {
                if (c > 0)
                {
                    for (int i = 0; i < 33; i++) sim.Step();
                }
                Assert.IsTrue(sim.Apply(vespa, Order.Cast(2, vespa.Position + new System.Numerics.Vector2(100f, 0f))));
            }
            Assert.AreEqual(0, w.Charges);
            var (rem, total) = w.ChargeCooldown;
            Assert.Greater(rem, 0f);
            Assert.AreEqual(w.ChargeRestoreTime, total, 1e-4f);

            // HeroPanel displays .slot-charge-cd when recharging with charges remaining, hides it at full or 0 charges.
            var uxml = Resources.Load<VisualTreeAsset>("Hud/GameHud");
            Assert.IsNotNull(uxml);
            var root = uxml.CloneTree();
            var panel = new HeroPanel(root);

            var sim2 = new Simulation();
            var v2 = SpawnTestVespa(sim2, 0, 0f, 0f);
            panel.Update(sim2, v2, v2);
            var wSlot = root.Query(className: "ability").AtIndex(1);
            var chargeLabel = wSlot.Q<Label>(className: "slot-charge-cd");
            var counterLabel = wSlot.Q<Label>(className: "slot-counter");
            Assert.IsNotNull(chargeLabel);
            Assert.AreEqual("4/4", counterLabel.text);
            Assert.AreEqual(DisplayStyle.None, chargeLabel.style.display.value, "hidden at full charges");

            Assert.IsTrue(sim2.Apply(v2, Order.Cast(2, new System.Numerics.Vector2(100f, 0f))));
            for (int i = 0; i < 35; i++) sim2.Step();
            panel.Update(sim2, v2, v2);
            Assert.AreEqual("3/4", counterLabel.text);
            Assert.AreEqual(DisplayStyle.Flex, chargeLabel.style.display.value, "charge restore timer visible while recharging with charges left");
            Assert.IsFalse(string.IsNullOrEmpty(chargeLabel.text));

            // Drain remaining 3 charges -> at 0/4 main .cooldown shows restore timer, so .slot-charge-cd hides.
            for (int c = 0; c < 3; c++)
            {
                for (int i = 0; i < 35; i++) sim2.Step();
                Assert.IsTrue(sim2.Apply(v2, Order.Cast(2, v2.Position + new System.Numerics.Vector2(100f, 0f))));
            }
            for (int i = 0; i < 35; i++) sim2.Step();
            panel.Update(sim2, v2, v2);
            Assert.AreEqual("0/4", counterLabel.text);
            Assert.AreEqual(DisplayStyle.None, chargeLabel.style.display.value, "no duplicate timer at 0 charges");
            Assert.IsFalse(string.IsNullOrEmpty(wSlot.Q<Label>(className: "cooldown").text));
        }

        [Test]
        public void VespaWalk_IsPerfectLoop_AndWalk1ActivatesAtHighMoveSpeed()
        {
            Assert.IsNotNull(vespaAnim);
            var walkState = vespaAnim["lancer2_walk"];
            Assert.IsNotNull(walkState);
            var walk = walkState.clip;
            Assert.AreEqual(WrapMode.Loop, walk.wrapMode);
            Assert.That(walk.length, Is.InRange(0.65f, 0.85f));

            walk.SampleAnimation(vespaInstance, 0f);
            var pos0 = vespaBones.Select(b => b.localPosition).ToArray();
            var rot0 = vespaBones.Select(b => b.localRotation).ToArray();
            walk.SampleAnimation(vespaInstance, walk.length);
            for (int i = 0; i < vespaBones.Length; i++)
            {
                Assert.Less(Quaternion.Angle(rot0[i], vespaBones[i].localRotation), 0.5f,
                    $"Walk loop rotation seam on bone {vespaBones[i].name}");
                Assert.Less(Vector3.Distance(pos0[i], vespaBones[i].localPosition), 0.002f,
                    $"Walk loop position seam on bone {vespaBones[i].name}");
            }

            var sim = new Simulation();
            var vespa = SpawnTestVespa(sim, 0, 0f, 0f);
            vespa.MoveSpeed = 320f;
            Assert.AreEqual("lancer2_walk", UnitViews.ResolveWalkClip(vespa, vespaAnim, out _));
            vespa.MoveSpeed = 499f;
            Assert.AreEqual("lancer2_walk", UnitViews.ResolveWalkClip(vespa, vespaAnim, out _));
            vespa.MoveSpeed = 500f;
            Assert.AreEqual("lancer2_walk1", UnitViews.ResolveWalkClip(vespa, vespaAnim, out _));
            vespa.MoveSpeed = 650f;
            Assert.AreEqual("lancer2_walk1", UnitViews.ResolveWalkClip(vespa, vespaAnim, out _));
        }

        [Test]
        public void VespaIdle_SwitchesBetweenNotInFightAndInFightForFourSeconds()
        {
            Assert.IsNotNull(vespaAnim);
            Assert.IsNotNull(vespaAnim["lancer2_idle"]);
            Assert.IsNotNull(vespaAnim["lancer2_idle_true"]);
            Assert.AreEqual(WrapMode.Loop, vespaAnim["lancer2_idle"].clip.wrapMode);
            Assert.AreEqual(WrapMode.Loop, vespaAnim["lancer2_idle_true"].clip.wrapMode);

            var sim = new Simulation();
            var vespa = SpawnTestVespa(sim, 0, 0f, 0f);
            var enemy = sim.Spawn(1, new System.Numerics.Vector2(200f, 0f), 2000f, 300f);

            // Out of combat on spawn -> not_in_fight (lancer2_idle_true).
            Assert.AreEqual("lancer2_idle_true", UnitViews.ResolveIdleClip(sim, vespa, vespaAnim));

            // Taking damage switches to in_fight (lancer2_idle) for 4s, then decays back to not_in_fight.
            sim.ApplyDamage(enemy, vespa, 50f);
            Assert.AreEqual("lancer2_idle", UnitViews.ResolveIdleClip(sim, vespa, vespaAnim));
            for (int i = 0; i < 235; i++) sim.Step(); // ~3.92s
            Assert.AreEqual("lancer2_idle", UnitViews.ResolveIdleClip(sim, vespa, vespaAnim));
            for (int i = 0; i < 10; i++) sim.Step(); // > 4.0s
            Assert.AreEqual("lancer2_idle_true", UnitViews.ResolveIdleClip(sim, vespa, vespaAnim));

            // Casting an ability (E) enters in_fight for 4s, then returns to not_in_fight.
            Assert.IsTrue(sim.Apply(vespa, Order.Cast(3, enemy.Position)));
            Assert.AreEqual("lancer2_idle", UnitViews.ResolveIdleClip(sim, vespa, vespaAnim));
            for (int i = 0; i < 12; i++) sim.Step();
            Assert.AreEqual("lancer2_idle", UnitViews.ResolveIdleClip(sim, vespa, vespaAnim));
            for (int i = 0; i < 245; i++) sim.Step();
            Assert.AreEqual("lancer2_idle_true", UnitViews.ResolveIdleClip(sim, vespa, vespaAnim));
        }

        [Test]
        public void VespaAbilityVisuals_MatchUpdatedClipsAndTiming()
        {
            var sim = new Simulation();
            var vespa = SpawnTestVespa(sim, 0, 0f, 0f);
            var qVis = AbilityVisual.For(vespa.Abilities[0]);
            Assert.IsNotNull(qVis);
            Assert.AreEqual("lancer2_attack_thrash", qVis.Clip);
            Assert.AreEqual("lancer2_attack_thrash", qVis.DashClip);
            Assert.IsTrue(qVis.DashContinuesClip);
            Assert.Greater(qVis.DashMinStartTime, 0f);

            var q2Vis = AbilityVisual.For(vespa.Abilities[1]);
            Assert.IsNotNull(q2Vis);
            Assert.AreEqual("lancer2_attack_thrash", q2Vis.DashClip);
            Assert.IsFalse(q2Vis.DashContinuesClip);
            Assert.Greater(q2Vis.DashMinStartTime, 0f);

            var wVis = AbilityVisual.For(vespa.Abilities[2]);
            Assert.IsNotNull(wVis);
            Assert.AreEqual("Vespa/vespa_w_dash", wVis.ExecuteSound);

            var eVis = AbilityVisual.For(vespa.Abilities[3]);
            Assert.IsNotNull(eVis);
            Assert.AreEqual("lancer2_slash_attack", eVis.Clip);
            Assert.AreEqual(0.05f, eVis.CastFreezeDuration, 1e-4f);
            Assert.IsNull(eVis.ExecuteSound, "Vespa E plays a random clip from UnitViews.VespaSlashSounds");
            Assert.AreEqual(4, UnitViews.VespaSlashSounds.Length);
            Assert.AreEqual("Vespa/vespa_flurry_hit", qVis.ExecuteSound);
            Assert.AreEqual("Vespa/vespa_flurry_hit", q2Vis.ExecuteSound);

            var e2Vis = AbilityVisual.For(vespa.Abilities[4]);
            Assert.IsNotNull(e2Vis);
            Assert.AreEqual("lancer2_gae_bolg_cast", e2Vis.Clip);
            Assert.AreEqual("lancer2_gae_bolg_cast", e2Vis.DashClip);
            Assert.IsTrue(e2Vis.DashContinuesClip);
            Assert.Greater(e2Vis.DashMinStartTime, 0f);
            Assert.AreEqual("Vespa/vespa_e2_dash", e2Vis.DashSound);
            Assert.Greater(e2Vis.Shake, 0f);

            var tVis = AbilityVisual.For(vespa.Abilities[6]);
            Assert.IsNotNull(tVis);
            Assert.AreEqual("lancer2_jump", tVis.Clip);
            Assert.Greater(tVis.Shake, 0f);

            var t2Vis = AbilityVisual.For(vespa.Abilities[7]);
            Assert.IsNotNull(t2Vis);
            Assert.AreEqual("Vespa/vespa_r_recall", t2Vis.ExecuteSound);
            Assert.Greater(t2Vis.Shake, 0f);

            var fVis = AbilityVisual.For(vespa.Abilities[8]);
            Assert.IsNotNull(fVis);
            Assert.AreEqual("lancer_combo_pose", fVis.Clip);
            Assert.AreEqual(0f, fVis.Rate, 1e-4f);
            Assert.IsNotNull(vespaAnim["lancer_combo_pose"]);

            var catchState = vespaAnim["lancer2_jump_end1"];
            Assert.IsNotNull(catchState);
            Assert.AreEqual(WrapMode.ClampForever, catchState.clip.wrapMode);

            // Q1 (+X) followed by Q2 (-X): Facing flips 180 deg and NeedsHeroSnapTurn is enabled.
            Assert.IsTrue(sim.Apply(vespa, Order.Cast(0, new System.Numerics.Vector2(800f, 0f))));
            for (int i = 0; i < 28; i++) sim.Step();
            Assert.IsNull(vespa.Dash);
            Assert.IsTrue(sim.Apply(vespa, Order.Cast(0, new System.Numerics.Vector2(800f, 0f))));
            Assert.IsNotNull(vespa.Dash);
            Assert.Less(vespa.Facing.X, -0.99f);
            Assert.IsTrue(UnitViews.NeedsHeroSnapTurn(vespa));
        }

        [Test]
        public void VespaMangAndShin_IconsHudBarBuffsShadersAndMeshes_Work()
        {
            // Icons + shaders exist and are valid.
            var mangIcon = AbilityVisual.VespaMangIcon;
            Assert.IsNotNull(mangIcon, "Missing Hud/vespa_mang icon");
            Assert.AreEqual(256, mangIcon.width);
            Assert.AreEqual(256, mangIcon.height);

            var shinIcon = AbilityVisual.VespaShinIcon;
            Assert.IsNotNull(shinIcon, "Missing Hud/vespa_shin icon");
            Assert.AreEqual(256, shinIcon.width);
            Assert.AreEqual(256, shinIcon.height);

            var mangShader = Shader.Find("Fbt/MangRing");
            Assert.IsNotNull(mangShader, "Missing Fbt/MangRing shader");
            Assert.IsTrue(mangShader.isSupported, "Fbt/MangRing shader failed to compile");

            var shinShader = Shader.Find("Fbt/ShinAura");
            Assert.IsNotNull(shinShader, "Missing Fbt/ShinAura shader");
            Assert.IsTrue(shinShader.isSupported, "Fbt/ShinAura shader failed to compile");

            var shinPartShader = Shader.Find("Fbt/ShinParticle");
            Assert.IsNotNull(shinPartShader, "Missing Fbt/ShinParticle shader");
            Assert.IsTrue(shinPartShader.isSupported, "Fbt/ShinParticle shader failed to compile");

            // Procedural 3D volumetric torus + Shin ground halo meshes are valid.
            var torus = UnitViews.BuildMangTorusMesh(1f, 0.1f, 32, 12);
            var shinGround = UnitViews.BuildShinGroundMesh(1.05f);
            try
            {
                Assert.Greater(torus.vertexCount, 200);
                Assert.Greater(torus.triangles.Length, 1000);
                Assert.Greater(torus.bounds.size.y, 2.0f);
                Assert.Greater(torus.bounds.size.z, 2.0f);
                Assert.Less(torus.bounds.size.x, 0.25f);

                Assert.AreEqual(4, shinGround.vertexCount);
                Assert.AreEqual(6, shinGround.triangles.Length);
            }
            finally
            {
                Object.DestroyImmediate(torus);
                Object.DestroyImmediate(shinGround);
            }

            // Passive tooltip documents both Shin and Mang, and HeroPanel displays the 0..1000 SHIN bar.
            var sim = new Simulation();
            var vespa = SpawnTestVespa(sim, 0, 0f, 0f);
            var enemy = sim.Spawn(1, new System.Numerics.Vector2(300f, 0f), 4000f, 300f);
            var dVis = AbilityVisual.For(vespa.Abilities[5]);
            string dDesc = dVis.GetDescription(vespa.Abilities[5], vespa);
            Assert.IsTrue(dDesc.Contains("Shin"), "Vespa D tooltip must document Shin");
            Assert.IsTrue(dDesc.Contains("Манг"), "Vespa D tooltip must document Mang");

            var uxml = Resources.Load<VisualTreeAsset>("Hud/GameHud");
            var root = uxml.CloneTree();
            var panel = new HeroPanel(root);
            var buffs = new List<HudBuffInfo>(8);

            panel.Update(sim, vespa, vespa);
            var resLabel = root.Q<Label>("resource-label");
            Assert.IsNotNull(resLabel);
            Assert.IsTrue(resLabel.text.Contains("SHIN"), "HeroPanel should show Vespa's SHIN bar");
            Assert.IsTrue(resLabel.text.Contains("1000"));

            HudModifiers.Collect(sim, vespa, buffs);
            Assert.IsFalse(buffs.Any(b => b.Key == "vespa-shin"));
            Assert.IsFalse(buffs.Any(b => b.Key == "vespa-mang"));

            // Deal 1000 damage -> Shin active + Mang x1.
            sim.ApplyDamage(vespa, enemy, 1000f);
            panel.Update(sim, vespa, vespa);
            Assert.IsTrue(resLabel.text.Contains("SHIN (心)"));

            HudModifiers.Collect(sim, vespa, buffs);
            var shinBuff = buffs.FirstOrDefault(b => b.Key == "vespa-shin");
            Assert.AreEqual("vespa-shin", shinBuff.Key);
            Assert.AreEqual("SHIN", shinBuff.Badge);
            Assert.AreSame(shinIcon, shinBuff.Icon);
            Assert.Greater(shinBuff.Fraction, 0.99f);

            var mangBuff = buffs.FirstOrDefault(b => b.Key == "vespa-mang");
            Assert.AreEqual("vespa-mang", mangBuff.Key);
            Assert.AreEqual("×1", mangBuff.Badge);
            Assert.AreSame(mangIcon, mangBuff.Icon);
            Assert.IsTrue(mangBuff.Description.Contains("+10"));

            // Drain Shin to 0 -> loses Shin, gains Mang x2 with 8s OOC timer.
            sim.ApplyDamage(enemy, vespa, 1200f); // 1080 after 10% DR -> empties 1000 Shin bar
            HudModifiers.Collect(sim, vespa, buffs);
            Assert.IsFalse(buffs.Any(b => b.Key == "vespa-shin"));
            mangBuff = buffs.FirstOrDefault(b => b.Key == "vespa-mang");
            Assert.AreEqual("×2", mangBuff.Badge);
            Assert.IsTrue(mangBuff.Description.Contains("+20"));
            Assert.Greater(mangBuff.Remaining, 7.5f);

            // Active weapon bone detection across real vespa.fbx clips.
            var all = vespaInstance.GetComponentsInChildren<Transform>(true);
            Transform katana = all.FirstOrDefault(t => t.name == "katana");
            Transform weapon = all.FirstOrDefault(t => t.name == "weapon");
            Transform handR = all.FirstOrDefault(t => t.name == "hand.R");
            Transform scabbard = all.FirstOrDefault(t => t.name == "scabbard");
            Assert.IsNotNull(katana);
            Assert.IsNotNull(weapon);
            Assert.IsNotNull(handR);
            Assert.IsNotNull(scabbard);

            foreach (var swordClip in new[] { "lancer2_idle", "lancer2_attack_thrash", "lancer2_slash_attack", "lancer2_jump_pierce" })
            {
                var clip = vespaAnim[swordClip].clip;
                clip.SampleAnimation(vespaInstance, clip.length * 0.5f);
                Assert.IsFalse(UnitViews.IsVespaHarpoonActiveInHand(weapon, katana, handR, scabbard, harpoonInHand: true),
                    $"Expected katana active during {swordClip}");
            }

            foreach (var harpoonClip in new[] { "lancer2_gae_bolg_cast", "lancer2_jump", "lancer2_cast", "lancer_combo_pose" })
            {
                var clip = vespaAnim[harpoonClip].clip;
                clip.SampleAnimation(vespaInstance, clip.length * 0.5f);
                Assert.IsTrue(UnitViews.IsVespaHarpoonActiveInHand(weapon, katana, handR, scabbard, harpoonInHand: true),
                    $"Expected harpoon active during {harpoonClip}");
                Assert.IsFalse(UnitViews.IsVespaHarpoonActiveInHand(weapon, katana, handR, scabbard, harpoonInHand: false),
                    $"Thrown harpoon must fall back to katana during {harpoonClip}");
            }

            // Hidden during idle, walk/run, and death; visible during attacks, casts, dashes, and F flurry.
            foreach (var hiddenClip in new[] { null, "", "lancer2_idle", "lancer2_idle_true", "lancer2_walk", "lancer2_walk1", "lancer2_death" })
                Assert.IsFalse(UnitViews.IsVespaMangVisibleForClip(hiddenClip, flurryActive: false),
                    $"Mang rings must hide during '{hiddenClip}'");
            foreach (var activeClip in new[] { "lancer2_attack_poke", "lancer2_attack_thrash", "lancer2_slash_attack", "lancer2_micro_jump_back", "lancer2_jump_pierce", "lancer2_gae_bolg_cast", "lancer2_jump", "lancer2_cast", "lancer_combo_pose" })
                Assert.IsTrue(UnitViews.IsVespaMangVisibleForClip(activeClip, flurryActive: false),
                    $"Mang rings must show during '{activeClip}'");
            Assert.IsTrue(UnitViews.IsVespaMangVisibleForClip("lancer2_idle", flurryActive: true),
                "Mang rings stay visible during F flurry inter-pass turn pauses");
        }

        [Test]
        public void VespaIdleAndWalk_HaveSeamlessLoopsWithoutBoundaryTangentOvershoot()
        {
            Assert.IsNotNull(vespaAnim);
            foreach (var clipName in new[] { "lancer2_idle", "lancer2_idle_true", "lancer2_walk", "lancer2_walk1" })
            {
                var st = vespaAnim[clipName];
                Assert.IsNotNull(st, $"Missing clip {clipName}");
                var clip = st.clip;
                Assert.AreEqual(WrapMode.Loop, clip.wrapMode, $"{clipName} must loop");

                // 1. Real seam pose match (sample just before clip.length so WrapMode.Loop does not wrap to 0).
                clip.SampleAnimation(vespaInstance, 0f);
                var pos0 = vespaBones.Select(b => b.localPosition).ToArray();
                var rot0 = vespaBones.Select(b => b.localRotation).ToArray();
                clip.SampleAnimation(vespaInstance, clip.length - 1e-4f);
                for (int i = 0; i < vespaBones.Length; i++)
                {
                    Assert.Less(Quaternion.Angle(rot0[i], vespaBones[i].localRotation), 0.5f,
                        $"{clipName} rotation seam jump on {vespaBones[i].name}");
                    Assert.Less(Vector3.Distance(pos0[i], vespaBones[i].localPosition), 0.002f,
                        $"{clipName} position seam jump on {vespaBones[i].name}");
                }

                // 2. Every curve's boundary tangents must stay within monotone Hermite bounds (no FBX slicer tangent bleed).
                foreach (var b in UnityEditor.AnimationUtility.GetCurveBindings(clip))
                {
                    if (b.type != typeof(Transform)) continue;
                    var curve = UnityEditor.AnimationUtility.GetEditorCurve(clip, b);
                    if (curve == null || curve.length < 2) continue;
                    var k0 = curve.keys[0];
                    var k1 = curve.keys[1];
                    var kPrev = curve.keys[curve.length - 2];
                    var kLast = curve.keys[curve.length - 1];
                    float sec0 = (k1.value - k0.value) / Mathf.Max(1e-5f, k1.time - k0.time);
                    float secEnd = (kLast.value - kPrev.value) / Mathf.Max(1e-5f, kLast.time - kPrev.time);
                    Assert.LessOrEqual(Mathf.Abs(k0.outTangent), Mathf.Abs(sec0) * 3f + 0.05f,
                        $"{clipName} leaked start outTangent on {b.path}.{b.propertyName}");
                    Assert.LessOrEqual(Mathf.Abs(kLast.inTangent), Mathf.Abs(secEnd) * 3f + 0.05f,
                        $"{clipName} leaked end inTangent on {b.path}.{b.propertyName}");
                }

                // 3. Idle clips must have zero visible sub-frame twitch across frames 0..1 and N-1..N.
                if (clipName.StartsWith("lancer2_idle"))
                {
                    float dt = 1f / Mathf.Max(1f, clip.frameRate);
                    clip.SampleAnimation(vespaInstance, 0f);
                    var w0 = vespaBones.Select(b => b.position).ToArray();
                    clip.SampleAnimation(vespaInstance, dt * 0.5f);
                    var wHalfStart = vespaBones.Select(b => b.position).ToArray();
                    clip.SampleAnimation(vespaInstance, dt);
                    var w1 = vespaBones.Select(b => b.position).ToArray();
                    clip.SampleAnimation(vespaInstance, clip.length - dt);
                    var wPrev = vespaBones.Select(b => b.position).ToArray();
                    clip.SampleAnimation(vespaInstance, clip.length - dt * 0.5f);
                    var wHalfEnd = vespaBones.Select(b => b.position).ToArray();

                    for (int i = 0; i < vespaBones.Length; i++)
                    {
                        float devStart = Vector3.Distance(wHalfStart[i], (w0[i] + w1[i]) * 0.5f);
                        float devEnd = Vector3.Distance(wHalfEnd[i], (wPrev[i] + w0[i]) * 0.5f);
                        Assert.Less(devStart, 0.012f,
                            $"{clipName} start sub-frame tangent overshoot on {vespaBones[i].name} ({devStart * 1000f:F1}mm)");
                        Assert.Less(devEnd, 0.012f,
                            $"{clipName} end sub-frame tangent overshoot on {vespaBones[i].name} ({devEnd * 1000f:F1}mm)");
                    }
                }
            }
        }

        [Test]
        public void VespaQDashMdx_SpearStreakFadesToZeroAfterDashWindow()
        {
            var def = VfxLibrary.Mdx(AbilityVisual.VespaLightningDashMdx);
            Assert.IsNotNull(def);
            var inst = new Fbt.Vfx.MdxInstance(def, 1);
            var cam = new Fbt.Vfx.RenderView
            {
                Location = new System.Numerics.Vector3(0f, -500f, 500f),
                Forward = System.Numerics.Vector3.Normalize(new System.Numerics.Vector3(0f, 1f, -1f)),
                Right = System.Numerics.Vector3.UnitX,
                Up = System.Numerics.Vector3.UnitZ,
            };
            var verts = new Fbt.Vfx.Wc3Vertex[128];
            var draws = new List<Fbt.Vfx.Wc3DrawCommand>(8);

            float MaxStreakBrightness(float stepDt)
            {
                inst.Step(stepDt);
                int count = 0;
                draws.Clear();
                inst.Fill(in cam, 1f, ref verts, ref count, draws);
                float maxRgb = 0f;
                foreach (var d in draws)
                {
                    if (d.TexturePath != "war3mapimported/lxy_light_hit-2-red_1purple") continue;
                    for (int i = d.VertexStart; i < d.VertexStart + d.VertexCount; i++)
                    {
                        var c = verts[i].Color;
                        float m = Mathf.Max(c.X, Mathf.Max(c.Y, c.Z));
                        if (m > maxRgb) maxRgb = m;
                    }
                }
                return maxRgb;
            }

            Assert.Greater(MaxStreakBrightness(0.15f), 0.5f, "Q spear streak must be bright during the 0.25s dash");
            Assert.Less(MaxStreakBrightness(0.20f), 0.01f, "Q spear streak must fade to black by 0.35s so it does not linger after the dash");
        }
    }
}
