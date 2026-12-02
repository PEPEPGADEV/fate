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
            Fbt.Core.Tests.TestData.EnsureNpcLoaded();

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
                    Assert.AreEqual("Fbt/HeroLitTwoSided", m.shader.name);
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
            Assert.AreEqual("3/3", counterLabel.text);
            Assert.AreEqual(DisplayStyle.None, chargeLabel.style.display.value, "hidden at full charges");

            Assert.IsTrue(sim2.Apply(v2, Order.Cast(2, new System.Numerics.Vector2(100f, 0f))));
            for (int i = 0; i < 35; i++) sim2.Step();
            panel.Update(sim2, v2, v2);
            Assert.AreEqual("2/3", counterLabel.text);
            Assert.AreEqual(DisplayStyle.Flex, chargeLabel.style.display.value, "charge restore timer visible while recharging with charges left");
            Assert.IsFalse(string.IsNullOrEmpty(chargeLabel.text));

            // Drain remaining 2 charges -> at 0/3 main .cooldown shows restore timer, so .slot-charge-cd hides.
            for (int c = 0; c < 2; c++)
            {
                for (int i = 0; i < 35; i++) sim2.Step();
                Assert.IsTrue(sim2.Apply(v2, Order.Cast(2, v2.Position + new System.Numerics.Vector2(100f, 0f))));
            }
            for (int i = 0; i < 35; i++) sim2.Step();
            panel.Update(sim2, v2, v2);
            Assert.AreEqual("0/3", counterLabel.text);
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
            Assert.IsFalse(mangBuff.Description.Contains("+10"), "Baseline Mang gives no agility without Mang mastery");

            // Unlock Mang mastery -> +10 AGI at 1 Mang, +20 AGI at 2 Mang.
            Assert.IsTrue(sim.AddTalentCurrency(vespa, TalentTier.White, 1));
            Assert.IsTrue(sim.UnlockTalent(vespa, VespaTalents.MangMastery));
            HudModifiers.Collect(sim, vespa, buffs);
            mangBuff = buffs.FirstOrDefault(b => b.Key == "vespa-mang");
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

        [Test]
        public void VespaHarpoonReturnPose_MultiKeyframeSpline_IsSmoothAndHitsIconicPoses()
        {
            Assert.IsNotNull(vespaAnim);
            var idleClip = vespaAnim["lancer2_idle_true"]?.clip;
            Assert.IsNotNull(idleClip);

            Assert.GreaterOrEqual(UnitViews.VespaHarpoonRecallKeys.Length, 7, "Recall animation must include transitional keyposes");
            Assert.GreaterOrEqual(UnitViews.VespaHarpoonCatchKeys.Length, 6, "Catch animation must include recoil and recovery keyposes");

            // Monotonic keyframe times spanning [0, 1].
            Assert.AreEqual(0f, UnitViews.VespaHarpoonRecallKeys[0].Time, 1e-5f);
            Assert.AreEqual(1f, UnitViews.VespaHarpoonRecallKeys[UnitViews.VespaHarpoonRecallKeys.Length - 1].Time, 1e-5f);
            for (int i = 1; i < UnitViews.VespaHarpoonRecallKeys.Length; i++)
                Assert.Greater(UnitViews.VespaHarpoonRecallKeys[i].Time, UnitViews.VespaHarpoonRecallKeys[i - 1].Time);

            Assert.AreEqual(0f, UnitViews.VespaHarpoonCatchKeys[0].Time, 1e-5f);
            Assert.AreEqual(1f, UnitViews.VespaHarpoonCatchKeys[UnitViews.VespaHarpoonCatchKeys.Length - 1].Time, 1e-5f);
            for (int i = 1; i < UnitViews.VespaHarpoonCatchKeys.Length; i++)
                Assert.Greater(UnitViews.VespaHarpoonCatchKeys[i].Time, UnitViews.VespaHarpoonCatchKeys[i - 1].Time);

            vespaInstance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var rig = UnitViews.BuildVespaComboPoseRig(vespaInstance.transform);
            Assert.IsNotNull(rig.Hips);
            Assert.IsNotNull(rig.Neck);
            Assert.IsNotNull(rig.Head);
            Assert.IsNotNull(rig.UpperArmL);
            Assert.IsNotNull(rig.LowerArmL);
            Assert.IsNotNull(rig.HandL);
            Assert.IsNotNull(rig.Harpoon);
            Assert.IsNotNull(rig.Katana);

            // Baseline clip pose at frame 0 (neutral reference for entry/exit zero-pop and stowed katana anchor).
            idleClip.SampleAnimation(vespaInstance, 0f);
            var baseRot = vespaBones.Select(b => b.localRotation).ToArray();
            var basePos = vespaBones.Select(b => b.localPosition).ToArray();
            var katanaAnchor = rig.Scabbard != null ? rig.Scabbard : rig.Chest;
            var baseKatanaLocal = katanaAnchor.InverseTransformPoint(rig.Katana.position);
            bool katanaStartsStowed = Vector3.Distance(rig.Katana.position, rig.HandR.position) > 0.14f;

            // Sample dense frames across Recall (0..1) and verify bounded per-step smoothness & no NaNs.
            const int Steps = 50;
            Quaternion prevHips = default, prevHead = default, prevUpperL = default, prevLowerL = default, prevHandL = default;
            for (int s = 0; s <= Steps; s++)
            {
                float t = s / (float)Steps;
                idleClip.SampleAnimation(vespaInstance, 0f);
                var pose = UnitViews.EvaluateVespaHarpoonRecallPose(t);
                UnitViews.ApplyVespaHarpoonPose(rig, in pose);

                Assert.IsTrue(float.IsFinite(rig.HandL.position.x) && float.IsFinite(rig.HandL.position.y) && float.IsFinite(rig.HandL.position.z));
                if (katanaStartsStowed)
                {
                    var curKatLocal = katanaAnchor.InverseTransformPoint(rig.Katana.position);
                    Assert.Less(Vector3.Distance(baseKatanaLocal, curKatLocal), 0.005f, $"Stowed katana drifted during Recall t={t:F2}");
                }
                if (s > 0)
                {
                    Assert.Less(Quaternion.Angle(prevHips, rig.Hips.rotation), 6f, $"Hips jump at Recall t={t:F2}");
                    Assert.Less(Quaternion.Angle(prevHead, rig.Head.rotation), 8f, $"Head jump at Recall t={t:F2}");
                    Assert.Less(Quaternion.Angle(prevUpperL, rig.UpperArmL.rotation), 15f, $"UpperArmL jump at Recall t={t:F2}");
                    Assert.Less(Quaternion.Angle(prevLowerL, rig.LowerArmL.rotation), 18f, $"LowerArmL jump at Recall t={t:F2}");
                    Assert.Less(Quaternion.Angle(prevHandL, rig.HandL.rotation), 22f, $"HandL jump at Recall t={t:F2}");
                }
                prevHips = rig.Hips.rotation;
                prevHead = rig.Head.rotation;
                prevUpperL = rig.UpperArmL.rotation;
                prevLowerL = rig.LowerArmL.rotation;
                prevHandL = rig.HandL.rotation;
            }

            // Iconic Pose 1 (t = 0.28): open palm raised beside face.
            idleClip.SampleAnimation(vespaInstance, 0f);
            var openPose = UnitViews.EvaluateVespaHarpoonRecallPose(0.28f);
            UnitViews.ApplyVespaHarpoonPose(rig, in openPose);
            Assert.Greater(openPose.FingerOpen, 0.5f, "Pose 1 must open palm clearly");
            Assert.Greater(rig.HandL.position.y, 1.45f, "Pose 1 hand must be raised beside face");
            Assert.Greater(rig.HandL.position.z, 0.05f, "Pose 1 hand must sit forward toward target");

            // Iconic Pose 2 (t = 0.44): sharp tight fist clench trigger.
            idleClip.SampleAnimation(vespaInstance, 0f);
            var clenchPose = UnitViews.EvaluateVespaHarpoonRecallPose(0.44f);
            UnitViews.ApplyVespaHarpoonPose(rig, in clenchPose);
            Assert.Less(clenchPose.FingerOpen, -0.3f, "Pose 2 must clench fist tightly");

            // Transitional Wide Leftward Sweep (t = 0.62): arm clears outside Vespa's left flank (-X) instead of cutting through torso.
            idleClip.SampleAnimation(vespaInstance, 0f);
            var sweepPose = UnitViews.EvaluateVespaHarpoonRecallPose(0.62f);
            UnitViews.ApplyVespaHarpoonPose(rig, in sweepPose);
            Assert.Less(rig.HandL.position.x, -0.45f, $"Transitional sweep must swing arm cleanly left (-X), got {rig.HandL.position}");

            // Seamless Recall (t = 1) -> Catch (u = 0) handoff (no abrupt body/arm pop!).
            idleClip.SampleAnimation(vespaInstance, 0f);
            var recallEnd = UnitViews.EvaluateVespaHarpoonRecallPose(1f);
            UnitViews.ApplyVespaHarpoonPose(rig, in recallEnd);
            var endHips = rig.Hips.rotation;
            var endUpperL = rig.UpperArmL.rotation;

            idleClip.SampleAnimation(vespaInstance, 0f);
            var catchStart = UnitViews.EvaluateVespaHarpoonCatchPose(0f);
            UnitViews.ApplyVespaHarpoonPose(rig, in catchStart);
            Assert.Less(Quaternion.Angle(endHips, rig.Hips.rotation), 6f, "Recall->Catch hips handoff must be seamless");
            Assert.Less(Quaternion.Angle(endUpperL, rig.UpperArmL.rotation), 10f, "Recall->Catch arm handoff must be seamless");

            // Short-range early catch blend keeps harpoon gripped immediately while blending body smoothly from Recall.
            var midRecall = UnitViews.EvaluateVespaHarpoonRecallPose(0.35f);
            var earlyBlend0 = UnitViews.BlendVespaHarpoonCatchEntry(midRecall, catchStart, 0f);
            var earlyBlend1 = UnitViews.BlendVespaHarpoonCatchEntry(midRecall, catchStart, 1f);
            Assert.AreEqual(midRecall.HipsEuler.y, earlyBlend0.HipsEuler.y, 1e-4f);
            Assert.AreEqual(1f, earlyBlend0.HarpoonHandWeight, 1e-4f, "Harpoon must lock into HandL immediately on frame 0 of Catch");
            Assert.AreEqual(catchStart.HipsEuler.y, earlyBlend1.HipsEuler.y, 1e-4f);

            // Sample dense frames across Catch + Recovery (0..1) and verify smoothness.
            for (int s = 0; s <= Steps; s++)
            {
                float u = s / (float)Steps;
                idleClip.SampleAnimation(vespaInstance, 0f);
                var pose = UnitViews.EvaluateVespaHarpoonCatchPose(u);
                UnitViews.ApplyVespaHarpoonPose(rig, in pose);

                if (katanaStartsStowed)
                {
                    var curKatLocal = katanaAnchor.InverseTransformPoint(rig.Katana.position);
                    Assert.Less(Vector3.Distance(baseKatanaLocal, curKatLocal), 0.005f, $"Stowed katana drifted during Catch u={u:F2}");
                }
                if (s > 0)
                {
                    Assert.Less(Quaternion.Angle(prevHips, rig.Hips.rotation), 8f, $"Hips jump at Catch u={u:F2}");
                    Assert.Less(Quaternion.Angle(prevHead, rig.Head.rotation), 10f, $"Head jump at Catch u={u:F2}");
                    Assert.Less(Quaternion.Angle(prevUpperL, rig.UpperArmL.rotation), 16f, $"UpperArmL jump at Catch u={u:F2}");
                    Assert.Less(Quaternion.Angle(prevLowerL, rig.LowerArmL.rotation), 18f, $"LowerArmL jump at Catch u={u:F2}");
                }
                prevHips = rig.Hips.rotation;
                prevHead = rig.Head.rotation;
                prevUpperL = rig.UpperArmL.rotation;
                prevLowerL = rig.LowerArmL.rotation;
            }

            // Iconic Pose 3 (Catch u = 0.20): sideways stance, gaze over right shoulder, left arm straight back (-Z), harpoon blade pointing -Z.
            idleClip.SampleAnimation(vespaInstance, 0f);
            var holdPose = UnitViews.EvaluateVespaHarpoonCatchPose(0.20f);
            UnitViews.ApplyVespaHarpoonPose(rig, in holdPose);
            Assert.AreEqual(-76f, holdPose.HipsEuler.y, 0.5f);
            Assert.AreEqual(70f, holdPose.NeckEuler.y + holdPose.HeadEuler.y, 0.5f);
            Assert.Less(rig.HandL.position.z, -0.45f, "Pose 3 left hand must extend straight behind Vespa (-Z)");
            Assert.Greater(Vector3.Dot(rig.Harpoon.right, Vector3.back), 0.99f, "Caught harpoon blade (+X) must point straight along -Z");

            // Recovery end (Catch u = 1.00): 100% neutral rest matching base clip with zero pop back to Idle.
            idleClip.SampleAnimation(vespaInstance, 0f);
            var restPose = UnitViews.EvaluateVespaHarpoonCatchPose(1f);
            UnitViews.ApplyVespaHarpoonPose(rig, in restPose);
            for (int i = 0; i < vespaBones.Length; i++)
            {
                Assert.Less(Quaternion.Angle(baseRot[i], vespaBones[i].localRotation), 0.1f,
                    $"Recovery end rotation mismatch on {vespaBones[i].name}");
                Assert.Less(Vector3.Distance(basePos[i], vespaBones[i].localPosition), 0.001f,
                    $"Recovery end position mismatch on {vespaBones[i].name}");
            }
        }

        [Test]
        public void VespaHarpoonReturnPose_AllowedAcrossIdleRunAttack_BlockedOnlyDuringSkills()
        {
            var sim = new Simulation();
            var vespa = SpawnTestVespa(sim, 0, 0f, 0f);
            var enemy = sim.Spawn(1, new System.Numerics.Vector2(200f, 0f), 4000f, 300f);

            // Allowed in idle, walking/running, auto-attacking, and lingering R throw tail.
            Assert.IsTrue(UnitViews.CanPlayVespaHarpoonPose(vespa, hidden: false));
            Assert.IsTrue(UnitViews.CanPlayVespaHarpoonPose(vespa, hidden: false, "lancer2_walk", 0f));
            Assert.IsTrue(UnitViews.CanPlayVespaHarpoonPose(vespa, hidden: false, "lancer2_walk1", 0f));
            Assert.IsTrue(UnitViews.CanPlayVespaHarpoonPose(vespa, hidden: false, "lancer2_attack_poke", 0.40f));
            Assert.IsTrue(UnitViews.CanPlayVespaHarpoonPose(vespa, hidden: false, "lancer2_attack_thrash", 0.40f));
            Assert.IsTrue(UnitViews.CanPlayVespaHarpoonPose(vespa, hidden: false, "lancer2_jump", 0.12f));

            // Blocked when hidden or stunned.
            Assert.IsFalse(UnitViews.CanPlayVespaHarpoonPose(vespa, hidden: true));
            sim.ApplyModifier<StunModifier>(vespa, enemy, 0.5f, isDirect: true);
            Assert.IsFalse(UnitViews.CanPlayVespaHarpoonPose(vespa, hidden: false));
            for (int i = 0; i < 35; i++) sim.Step();
            Assert.IsTrue(UnitViews.CanPlayVespaHarpoonPose(vespa, hidden: false));

            // Blocked while actively casting E and during E's follow-through clip.
            Assert.IsTrue(sim.Apply(vespa, Order.Cast(3, enemy.Position)));
            Assert.IsFalse(UnitViews.CanPlayVespaHarpoonPose(vespa, hidden: false), "Blocked while casting E");
            for (int i = 0; i < 8; i++) sim.Step();
            Assert.IsFalse(UnitViews.CanPlayVespaHarpoonPose(vespa, hidden: false, "lancer2_slash_attack", 0.20f),
                "Blocked during active E slash follow-through");
            Assert.IsTrue(UnitViews.CanPlayVespaHarpoonPose(vespa, hidden: false, "lancer2_slash_attack", 0f),
                "Allowed once E slash follow-through finishes");

            // Blocked while dashing Q and during Q's short dash recovery clip, then allowed once auto-attacking.
            Assert.IsTrue(sim.Apply(vespa, Order.Cast(0, enemy.Position)));
            for (int i = 0; i < 6; i++) sim.Step();
            Assert.IsNotNull(vespa.Dash);
            Assert.IsFalse(UnitViews.CanPlayVespaHarpoonPose(vespa, hidden: false), "Blocked while dashing Q");
            for (int i = 0; i < 25; i++) sim.Step();
            Assert.IsNull(vespa.Dash);
            Assert.IsFalse(UnitViews.CanPlayVespaHarpoonPose(vespa, hidden: false, "lancer2_attack_thrash", 0.08f),
                "Blocked during Q dash RecoveryLock");

            // Blocked during W dash & pending delayed poke, and during W poke clip.
            Assert.IsTrue(sim.Apply(vespa, Order.Cast(2, enemy.Position)));
            Assert.IsFalse(UnitViews.CanPlayVespaHarpoonPose(vespa, hidden: false), "Blocked during W dash");
            for (int i = 0; i < 12; i++) sim.Step();
            Assert.IsFalse(UnitViews.CanPlayVespaHarpoonPose(vespa, hidden: false, "lancer2_jump_pierce", 0.15f),
                "Blocked during W poke animation");
            for (int i = 0; i < 25; i++) sim.Step();

            // Allowed while running with F Lightning Fast buff (not casting, not in flurry).
            Assert.IsTrue(sim.Apply(vespa, Order.Cast(8, vespa.Position)));
            Assert.IsFalse(UnitViews.CanPlayVespaHarpoonPose(vespa, hidden: false), "Blocked during F cast windup");
            for (int i = 0; i < 65; i++) sim.Step();
            Assert.IsTrue(VespaF.Of(vespa)?.BuffActive == true);
            Assert.IsFalse(VespaF.Of(vespa)?.FlurryActive == true);
            Assert.IsTrue(UnitViews.CanPlayVespaHarpoonPose(vespa, hidden: false, "lancer2_walk1", 0f),
                "Allowed while sprinting under F Lightning Fast buff");
        }

        [Test]
        public void VespaHarpoonReturnPose_MoveOverlay_PreservesRunningLegsAndPosesCleanlyOnWalkClips()
        {
            Assert.IsNotNull(vespaAnim);
            vespaInstance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var rig = UnitViews.BuildVespaComboPoseRig(vespaInstance.transform);

            foreach (var clipName in new[] { "lancer2_walk", "lancer2_walk1" })
            {
                var clip = vespaAnim[clipName]?.clip;
                Assert.IsNotNull(clip, $"Missing clip {clipName}");
                float sampleTime = clip.length * 0.25f;

                clip.SampleAnimation(vespaInstance, sampleTime);
                var baseRot = vespaBones.Select(b => b.localRotation).ToArray();
                var basePos = vespaBones.Select(b => b.localPosition).ToArray();
                var baseHipsRot = rig.Hips.rotation;
                var baseLegUL = rig.UpperLegL.rotation;
                var baseLegLL = rig.LowerLegL.rotation;
                var baseLegUR = rig.UpperLegR.rotation;
                var baseLegLR = rig.LowerLegR.rotation;

                // Recall & Catch with moveBlend = 1: hips & legs stay 100% locked to the walk clip with smooth upper-body motion.
                const int Steps = 50;
                Quaternion prevUpperL = default, prevLowerL = default, prevHead = default;
                for (int s = 0; s <= Steps; s++)
                {
                    float t = s / (float)Steps;
                    clip.SampleAnimation(vespaInstance, sampleTime);
                    var pose = UnitViews.EvaluateVespaHarpoonRecallPose(t);
                    UnitViews.ApplyVespaHarpoonPose(rig, in pose, moveBlend: 1f);

                    Assert.Less(Quaternion.Angle(baseHipsRot, rig.Hips.rotation), 0.05f, $"{clipName} Recall hips twisted at t={t:F2}");
                    Assert.Less(Quaternion.Angle(baseLegUL, rig.UpperLegL.rotation), 0.05f, $"{clipName} Recall UpperLegL disturbed");
                    Assert.Less(Quaternion.Angle(baseLegLL, rig.LowerLegL.rotation), 0.05f, $"{clipName} Recall LowerLegL disturbed");
                    Assert.Less(Quaternion.Angle(baseLegUR, rig.UpperLegR.rotation), 0.05f, $"{clipName} Recall UpperLegR disturbed");
                    Assert.Less(Quaternion.Angle(baseLegLR, rig.LowerLegR.rotation), 0.05f, $"{clipName} Recall LowerLegR disturbed");
                    if (s > 0)
                    {
                        Assert.Less(Quaternion.Angle(prevHead, rig.Head.rotation), 8f, $"{clipName} Recall head jump at t={t:F2}");
                        Assert.Less(Quaternion.Angle(prevUpperL, rig.UpperArmL.rotation), 18f, $"{clipName} Recall UpperArmL jump at t={t:F2}");
                        Assert.Less(Quaternion.Angle(prevLowerL, rig.LowerArmL.rotation), 20f, $"{clipName} Recall LowerArmL jump at t={t:F2}");
                    }
                    prevHead = rig.Head.rotation;
                    prevUpperL = rig.UpperArmL.rotation;
                    prevLowerL = rig.LowerArmL.rotation;
                }

                // Iconic Catch hold while running: harpoon blade razor-straight along -Z, left hand behind back.
                clip.SampleAnimation(vespaInstance, sampleTime);
                var holdPose = UnitViews.EvaluateVespaHarpoonCatchPose(0.20f);
                UnitViews.ApplyVespaHarpoonPose(rig, in holdPose, moveBlend: 1f);
                Assert.Greater(Vector3.Dot(rig.Harpoon.right, Vector3.back), 0.99f, $"{clipName} caught harpoon blade must point -Z");
                Assert.Less(rig.HandL.position.z, rig.Chest.position.z - 0.20f, $"{clipName} caught hand must trail behind torso");

                // Behind-back stow while running: HandL stays near/behind back (never clips low under stomach).
                clip.SampleAnimation(vespaInstance, sampleTime);
                var stowPose = UnitViews.EvaluateVespaHarpoonCatchPose(0.72f);
                UnitViews.ApplyVespaHarpoonPose(rig, in stowPose, moveBlend: 1f);
                Assert.Greater(rig.HandL.position.y, rig.Chest.position.y - 0.12f,
                    $"{clipName} stow hand dropped too low under chest: {rig.HandL.position} vs chest {rig.Chest.position}");

                // Recovery end (u = 1.0) on walk clip: exact match to base walk frame (zero pop!).
                clip.SampleAnimation(vespaInstance, sampleTime);
                var restPose = UnitViews.EvaluateVespaHarpoonCatchPose(1f);
                UnitViews.ApplyVespaHarpoonPose(rig, in restPose, moveBlend: 1f);
                for (int i = 0; i < vespaBones.Length; i++)
                {
                    Assert.Less(Quaternion.Angle(baseRot[i], vespaBones[i].localRotation), 0.1f,
                        $"{clipName} recovery end rotation mismatch on {vespaBones[i].name}");
                    Assert.Less(Vector3.Distance(basePos[i], vespaBones[i].localPosition), 0.001f,
                        $"{clipName} recovery end position mismatch on {vespaBones[i].name}");
                }
            }
        }
    }
}
