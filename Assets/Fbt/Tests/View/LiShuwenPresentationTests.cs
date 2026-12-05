using Fbt.Core;
using Fbt.Core.Tests;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Fbt.View.Tests
{
    public sealed class LiShuwenPresentationTests
    {
        const string ModelPath = "Assets/Art/Heroes/li_shuwen/li_shuwen.fbx";
        static GameObject prefab;

        [OneTimeSetUp]
        public void SetUp()
        {
            TestData.EnsureNpcLoaded();
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        }

        [Test]
        public void LiShuwenModel_ImportsExpectedClipsWithNonLoopingQj()
        {
            Assert.IsNotNull(prefab, $"Missing {ModelPath}");
            var anim = prefab.GetComponent<Animation>();
            Assert.IsNotNull(anim, "li_shuwen.fbx should have Legacy Animation component");
            Assert.IsNotNull(anim["stand"], "Missing stand clip");
            Assert.IsNotNull(anim["walk"], "Missing walk clip");
            Assert.IsNotNull(anim["death"], "Missing death clip");

            foreach (var name in new[] { "qj", "zj", "tsk", "cc", "wuerda", "zp", "zp2", "attack_1", "attack_2", "attack_3", "sp", "cqq" })
            {
                var state = anim[name];
                Assert.IsNotNull(state, $"Missing {name} clip");
                Assert.AreEqual(WrapMode.ClampForever, state.clip.wrapMode, $"{name} must not loop back to frame 0");
                Assert.Greater(state.length, 0.9f, $"{name} clip unexpectedly short");
            }
        }

        [Test]
        public void LiShuwenQVisual_MatchesChargedWuerdaTimingAndVoiceClips()
        {
            var sim = new Simulation();
            var kv = HeroData.Hero(Loadouts.LiShuwenHero);
            var li = sim.Spawn(0, System.Numerics.Vector2.Zero, Kv1.Float(kv, "StatusHealth"), Kv1.Float(kv, "MovementSpeed"), Loadouts.LiShuwen);
            var q = (LiShuwenQ)li.Abilities[0];

            var heroVis = HeroVisual.For(Loadouts.LiShuwen);
            Assert.AreEqual("ЛИ ШУВЭНЬ", heroVis.Name);

            var vis = AbilityVisual.For(q);
            Assert.IsNotNull(vis);
            Assert.AreEqual("ktp", vis.Clip);
            Assert.AreEqual("wuerda", vis.DashClip);
            Assert.IsFalse(vis.DashContinuesClip);
            Assert.AreEqual(8.10f, vis.DashMinStartTime, 1e-3f);
            Assert.AreEqual(2.40f, q.CastTime * vis.Rate, 0.05f, "Full 2.0s charge must reach ktp coiled peak stance (2.40s)");
            Assert.IsFalse(string.IsNullOrEmpty(vis.GetDescription(q, li)));
            Assert.Greater(vis.PlayOutRate, 0f);
            Assert.AreEqual("Hud/li_shuwen_w_flurry", AbilityVisual.For(LiShuwenW.Of(li)).Icon);
            Assert.AreEqual("Hud/li_shuwen_q", AbilityVisual.For(LiShuwenQRecast.Of(li)).Icon);

            // Charged Q WC3 MDX effects (gather, dragon aura/dash, thrust) resolve cleanly and are precached.
            foreach (var fxPath in new[]
            {
                AbilityVisual.LiShuwenComboGatherEffect,
                AbilityVisual.LiShuwenComboDragonAuraEffect,
                AbilityVisual.LiShuwenComboDragonDashEffect,
                AbilityVisual.LiShuwenComboThrustEffect,
            })
            {
                CollectionAssert.Contains(heroVis.Effects, fxPath);
                var mdx = VfxLibrary.Mdx(fxPath);
                Assert.IsNotNull(mdx, $"Missing WC3 MDX {fxPath}");
                Assert.AreEqual(0, mdx.UnsupportedChunks.Count);
                foreach (var tex in mdx.Textures)
                {
                    if (!string.IsNullOrEmpty(tex.NormalizedStem))
                        Assert.IsNotNull(VfxLibrary.Wc3Texture(tex.NormalizedStem), $"Missing WC3 texture {tex.NormalizedStem}");
                }
            }

            // All 5 Old Li Shuwen (Assassin) FGO voice clips load cleanly and are wired onto W, E, R, F, T.
            Assert.AreEqual(UnitViews.LiShuwenWVoiceSound, AbilityVisual.For(LiShuwenW.Of(li)).ExecuteSound);
            Assert.AreEqual(UnitViews.LiShuwenEVoiceSound, AbilityVisual.For(LiShuwenE.Of(li)).ExecuteSound);
            Assert.AreEqual(UnitViews.LiShuwenRVoiceSound, AbilityVisual.For(LiShuwenR.Of(li)).CastSound);
            foreach (var voicePath in new[]
            {
                UnitViews.LiShuwenWVoiceSound,
                UnitViews.LiShuwenEVoiceSound,
                UnitViews.LiShuwenRVoiceSound,
                UnitViews.LiShuwenFVoiceSound,
                UnitViews.LiShuwenTVoiceSound,
            })
                Assert.IsNotNull(Resources.Load<AudioClip>("Audio/" + voicePath), $"Missing voice clip Audio/{voicePath}");
        }

        [Test]
        public void LiShuwenWAndEVisuals_MatchShoulderClipTimingAndDescriptions()
        {
            var sim = new Simulation();
            var kv = HeroData.Hero(Loadouts.LiShuwenHero);
            var li = sim.Spawn(0, System.Numerics.Vector2.Zero, Kv1.Float(kv, "StatusHealth"), Kv1.Float(kv, "MovementSpeed"), Loadouts.LiShuwen);
            var slots = Loadouts.Slots(Loadouts.LiShuwen);

            var w = (LiShuwenW)li.Abilities[slots[1]];
            var wVis = AbilityVisual.For(w);
            Assert.IsNotNull(wVis);
            Assert.AreEqual("attack_3", wVis.Clip);
            Assert.Greater(wVis.Tail, 0f);
            Assert.Greater(wVis.PlayOutRate, 0f);
            Assert.Greater(wVis.Shake, 0f);
            Assert.Greater(wVis.ShakeSeconds, 0f);
            Assert.IsFalse(string.IsNullOrEmpty(wVis.GetDescription(w, li)));
            Assert.IsFalse(string.IsNullOrEmpty(wVis.GetDescription(w, null)));
            float wImpactClipTime = w.CastTime * wVis.Rate;
            Assert.GreaterOrEqual(wImpactClipTime, 0.48f);
            Assert.LessOrEqual(wImpactClipTime, 0.56f);

            var e = (LiShuwenE)li.Abilities[slots[2]];
            var eVis = AbilityVisual.For(e);
            Assert.IsNotNull(eVis);
            Assert.AreEqual("tsk", eVis.Clip);
            Assert.AreEqual("tsk", eVis.DashClip);
            Assert.IsTrue(eVis.DashContinuesClip);
            Assert.Greater(eVis.PlayOutRate, 0f);
            Assert.IsFalse(string.IsNullOrEmpty(eVis.GetDescription(e, li)));
            Assert.IsFalse(string.IsNullOrEmpty(eVis.GetDescription(e, null)));
            float eWindupEnd = e.CastTime * eVis.Rate;
            Assert.GreaterOrEqual(eWindupEnd, 0.30f);
            Assert.LessOrEqual(eWindupEnd, 0.36f);
            Assert.Less(eVis.DashMinStartTime, 0f);
            float eDashDuration = e.DashDistance / e.DashSpeed;
            float eDashEndClipTime = eWindupEnd + eDashDuration * eVis.DashRate;
            Assert.GreaterOrEqual(eDashEndClipTime, 0.95f);
            Assert.LessOrEqual(eDashEndClipTime, 1.05f);
        }

        [Test]
        public void LiShuwenE_Wc3Effects_ResolveAndArePrecached()
        {
            var heroVis = HeroVisual.For(Loadouts.LiShuwen);
            foreach (var fxPath in new[]
            {
                AbilityVisual.LiShuwenEDashDustEffect,
                AbilityVisual.LiShuwenEDashBurstEffect,
                AbilityVisual.LiShuwenEHitNituEffect,
                AbilityVisual.LiShuwenEHitStompEffect,
                AbilityVisual.LiShuwenEHitEnemyEffect,
                AbilityVisual.LiShuwenEWallRingEffect,
                AbilityVisual.LiShuwenEWallStompEffect,
                AbilityVisual.LiShuwenEKnockbackTrailEffect,
            })
            {
                CollectionAssert.Contains(heroVis.Effects, fxPath);
                var mdx = VfxLibrary.Mdx(fxPath);
                Assert.IsNotNull(mdx, $"Missing WC3 MDX {fxPath}");
                Assert.AreEqual(0, mdx.UnsupportedChunks.Count, $"Unsupported chunks in {fxPath}");
                Assert.Greater(mdx.GeosetCount + mdx.ParticleEmitter2Count + mdx.RibbonEmitterCount, 0, $"Empty WC3 MDX {fxPath}");
                foreach (var tex in mdx.Textures)
                {
                    if (!string.IsNullOrEmpty(tex.NormalizedStem))
                        Assert.IsNotNull(VfxLibrary.Wc3Texture(tex.NormalizedStem), $"Missing WC3 texture {tex.NormalizedStem} for {fxPath}");
                }
            }
        }

        [Test]
        public void LiShuwenRVisual_MatchesWuerdaCastAndStrikeClips()
        {
            var sim = new Simulation();
            var kv = HeroData.Hero(Loadouts.LiShuwenHero);
            var li = sim.Spawn(0, System.Numerics.Vector2.Zero, Kv1.Float(kv, "StatusHealth"), Kv1.Float(kv, "MovementSpeed"), Loadouts.LiShuwen);

            var r = LiShuwenR.Of(li);
            Assert.IsNotNull(r);
            var rVis = AbilityVisual.For(r);
            Assert.IsNotNull(rVis);
            Assert.AreEqual("wuerda", rVis.Clip);
            Assert.AreEqual(0f, rVis.Tail, 1e-4f);
            Assert.Less(rVis.PlayOutRate, 0f);
            Assert.IsFalse(string.IsNullOrEmpty(rVis.GetDescription(r, li)));
            Assert.IsFalse(string.IsNullOrEmpty(rVis.GetDescription(r, null)));

            // Finishes removing sunglasses (0.60s) and holds glare before turning at 1.40s.
            float castEndClipTime = r.CastTime * rVis.Rate;
            Assert.GreaterOrEqual(castEndClipTime, 0.65f);
            Assert.LessOrEqual(castEndClipTime, 1.25f);

            float windup = r.StrikeWindup;
            var (c0, s0, r0, f0) = UnitViews.ResolveLiShuwenRStrikeClip(0, windup);
            Assert.AreEqual("attack_1", c0);
            Assert.Greater(s0, 0f);
            Assert.Less(f0, r0);
            Assert.AreEqual(0.20f, s0 + windup * r0, 0.02f);

            var (c1, s1, r1, f1) = UnitViews.ResolveLiShuwenRStrikeClip(1, windup);
            Assert.AreEqual("attack_2", c1);
            Assert.Greater(s1, 0f);
            Assert.Less(f1, r1);
            Assert.AreEqual(1.01f, s1 + windup * r1, 0.02f);

            var (c2, s2, r2, f2) = UnitViews.ResolveLiShuwenRStrikeClip(2, windup);
            Assert.AreEqual("attack_3", c2);
            Assert.Greater(s2, 0f);
            Assert.Less(f2, r2);
            Assert.AreEqual(0.36f, s2 + windup * r2, 0.02f);

            var (c3, s3, r3, f3) = UnitViews.ResolveLiShuwenRStrikeClip(3, windup);
            Assert.AreEqual("zp", c3);
            Assert.Greater(s3, 0f);
            Assert.Less(f3, r3);
            Assert.AreEqual(0.43f, s3 + windup * r3, 0.02f);

            var (c4, s4, r4, f4) = UnitViews.ResolveLiShuwenRStrikeClip(4, windup);
            Assert.AreEqual("zp2", c4);
            Assert.Greater(s4, 0f);
            Assert.Less(f4, r4);
            Assert.AreEqual(0.37f, s4 + windup * r4, 0.02f);

            // R uses WC3 QQQQQ hit VFX (precached via LiShuwenEHitEnemyEffect) and 6 regular K-BW F-F hit sounds (no WBZ explosion on finisher).
            Assert.AreEqual(6, UnitViews.LiShuwenRHitSounds.Length);
            Assert.AreEqual(UnitViews.LiShuwenRHitSounds[0], UnitViews.LiShuwenRHitSounds[5]);
            for (int i = 0; i < UnitViews.LiShuwenRHitSounds.Length; i++)
            {
                string soundPath = UnitViews.ResolveLiShuwenRHitSound(i);
                Assert.AreEqual(UnitViews.LiShuwenRHitSounds[i], soundPath);
                Assert.IsNotNull(Resources.Load<AudioClip>("Audio/" + soundPath), $"Missing LiShuwenR hit clip Audio/{soundPath}");
            }
            Assert.AreEqual(UnitViews.LiShuwenRHitSounds[0], UnitViews.ResolveLiShuwenRHitSound(-1));
            Assert.AreEqual(UnitViews.LiShuwenRHitSounds[5], UnitViews.ResolveLiShuwenRHitSound(99));

            // Frozen impact-pose afterimages: finishers hold slightly brighter and longer; alternating side offset prevents wall-pin stacking.
            var reg0 = UnitViews.ResolveLiShuwenRAfterimage(0, volleyFinisher: false);
            var reg1 = UnitViews.ResolveLiShuwenRAfterimage(1, volleyFinisher: false);
            var fin2 = UnitViews.ResolveLiShuwenRAfterimage(2, volleyFinisher: true);
            Assert.Greater(fin2.startAlpha, reg0.startAlpha);
            Assert.Greater(fin2.fadeDelay, reg0.fadeDelay);
            Assert.Greater(fin2.fadeDuration, reg0.fadeDuration);
            Assert.Greater(reg0.backOffset, 0f);
            Assert.AreEqual(-reg0.sideOffset, reg1.sideOffset, 1e-5f);

            // Li Shuwen's HeroLitTwoSided materials convert cleanly to Fbt/ParticleModel afterimages with base map and Cull=Off preserved.
            Assert.IsNotNull(prefab, $"Missing {ModelPath}");
            var shader = Shader.Find("Fbt/ParticleModel");
            Assert.IsNotNull(shader, "Missing Fbt/ParticleModel shader");
            var renderers = prefab.GetComponentsInChildren<Renderer>(true);
            int checkedMats = 0;
            foreach (var rend in renderers)
            {
                foreach (var src in rend.sharedMaterials)
                {
                    if (src == null) continue;
                    var afterMat = VfxModelDrawer.CreateParticleModelMaterial(shader, src, "Test afterimage ");
                    try
                    {
                        Assert.IsNotNull(afterMat);
                        if (src.HasProperty("_BaseMap"))
                            Assert.AreSame(src.GetTexture("_BaseMap"), afterMat.GetTexture("_BaseMap"));
                        if (src.HasProperty("_Cull"))
                            Assert.AreEqual(src.GetFloat("_Cull"), afterMat.GetFloat("_Cull"), 1e-4f);
                        checkedMats++;
                    }
                    finally
                    {
                        if (afterMat != null) Object.DestroyImmediate(afterMat);
                    }
                }
            }
            Assert.Greater(checkedMats, 0, "Expected at least one material on li_shuwen.fbx");

            // Phase-start teleport SFX (YY-EXG) resolves cleanly.
            Assert.IsNotNull(Resources.Load<AudioClip>("Audio/Ikki/" + UnitViews.LiShuwenRTeleportSound));

            // Cool-white rim-lit frozen afterimage holds tint/glow and fades cleanly back to pool.
            var host = new GameObject("LiShuwenAfterimageTestHost");
            try
            {
                var views = host.AddComponent<UnitViews>();
                views.SpawnIkkiAfterimage(prefab, Vector3.zero, Quaternion.identity, "attack_1", 0.20f,
                    ownerEntryIndex: -1, timeScale: 1f, animRate: 0f, freezeDuration: 0f,
                    startAlpha: 0.60f, fadeDelay: 0.14f, fadeDuration: 0.40f,
                    tint: UnitViews.LiShuwenAfterimageTint, glow: UnitViews.LiShuwenAfterimageGlow);
                var cloneRoot = host.transform.GetChild(0).gameObject;
                var cloneRend = cloneRoot.GetComponentInChildren<Renderer>(true);
                Assert.IsNotNull(cloneRend);
                var pb = new MaterialPropertyBlock();

                views.StepIkkiAfterimages(worldPaused: false, dtOverride: 0.07f);
                cloneRend.GetPropertyBlock(pb);
                Assert.AreEqual(UnitViews.LiShuwenAfterimageTint, pb.GetColor("_Tint"));
                Assert.AreEqual(UnitViews.LiShuwenAfterimageGlow, pb.GetColor("_GlowColor"));
                Assert.AreEqual(0.60f, pb.GetFloat("_Alpha"), 1e-4f);

                views.StepIkkiAfterimages(worldPaused: false, dtOverride: 0.17f);
                cloneRend.GetPropertyBlock(pb);
                Assert.AreEqual(UnitViews.LiShuwenAfterimageTint, pb.GetColor("_Tint"));
                Assert.AreEqual(UnitViews.LiShuwenAfterimageGlow, pb.GetColor("_GlowColor"));
                Assert.Less(pb.GetFloat("_Alpha"), 0.60f);
                Assert.Greater(pb.GetFloat("_Alpha"), 0f);

                views.StepIkkiAfterimages(worldPaused: false, dtOverride: 0.50f);
                Assert.IsFalse(cloneRoot.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void LiShuwenFVisual_MatchesSpCqqSyncAndTornadoMdx()
        {
            var sim = new Simulation();
            var kv = HeroData.Hero(Loadouts.LiShuwenHero);
            var li = sim.Spawn(0, System.Numerics.Vector2.Zero, Kv1.Float(kv, "StatusHealth"), Kv1.Float(kv, "MovementSpeed"), Loadouts.LiShuwen);
            var f = LiShuwenF.Of(li);
            Assert.IsNotNull(f);

            var fVis = AbilityVisual.For(f);
            Assert.IsNotNull(fVis);
            Assert.AreEqual("sp", fVis.Clip);
            Assert.IsFalse(string.IsNullOrEmpty(fVis.GetDescription(f, li)));
            Assert.IsFalse(string.IsNullOrEmpty(fVis.GetDescription(f, null)));

            // cqq sync: reaches exact fist thrust peak (1.05s) at 0.30s and look-down coat-flare (2.52s) at +0.60s.
            var (strikeRate, holdRate) = UnitViews.ResolveLiShuwenFCqqRates(f.StrikeDelay, f.BurstDelay);
            Assert.AreEqual(UnitViews.LiShuwenFCqqStrikeTime, f.StrikeDelay * strikeRate, 1e-3f);
            Assert.AreEqual(UnitViews.LiShuwenFCqqCoatFlareTime,
                UnitViews.LiShuwenFCqqStrikeTime + f.BurstDelay * holdRate, 1e-3f);

            Assert.IsNotNull(Resources.Load<AudioClip>("Audio/" + UnitViews.LiShuwenEHitSound), "Missing LiShuwen E hit SFX");
            Assert.IsNotNull(Resources.Load<AudioClip>("Audio/" + UnitViews.LiShuwenFProcSound), "Missing LiShuwen F proc teleport SFX");

            // Tornado WC3 MDX (zk_ms_lj_h.mdx, lightning emitters stripped) resolves cleanly with 0 unsupported chunks.
            var heroVis = HeroVisual.For(Loadouts.LiShuwen);
            CollectionAssert.Contains(heroVis.Effects, AbilityVisual.LiShuwenFTornadoEffect);
            var tornado = VfxLibrary.Mdx(AbilityVisual.LiShuwenFTornadoEffect);
            Assert.IsNotNull(tornado, $"Missing WC3 MDX {AbilityVisual.LiShuwenFTornadoEffect}");
            Assert.AreEqual(0, tornado.UnsupportedChunks.Count);
            Assert.Greater(tornado.GeosetCount, 0);
            Assert.AreEqual(8, tornado.ParticleEmitter2Count, "6 LEI_DIAN lightning emitters must stay stripped");
            foreach (var tex in tornado.Textures)
            {
                if (!string.IsNullOrEmpty(tex.NormalizedStem))
                    Assert.IsNotNull(VfxLibrary.Wc3Texture(tex.NormalizedStem), $"Missing WC3 texture {tex.NormalizedStem} for tornado");
            }

            // Counter proc horse thumbs-down emote (bq-2.mdx) and its texture resolve cleanly and are precached.
            CollectionAssert.Contains(heroVis.Effects, AbilityVisual.LiShuwenFEmoteEffect);
            var emote = VfxLibrary.Mdx(AbilityVisual.LiShuwenFEmoteEffect);
            Assert.IsNotNull(emote, $"Missing WC3 MDX {AbilityVisual.LiShuwenFEmoteEffect}");
            Assert.AreEqual(0, emote.UnsupportedChunks.Count);
            foreach (var tex in emote.Textures)
            {
                if (!string.IsNullOrEmpty(tex.NormalizedStem))
                    Assert.IsNotNull(VfxLibrary.Wc3Texture(tex.NormalizedStem), $"Missing WC3 texture {tex.NormalizedStem} for emote");
            }
        }

        [Test]
        public void LiShuwenDAndQRecastVisuals_ResolveClipsSfxAndMeditationHudBuff()
        {
            var sim = new Simulation();
            var kv = HeroData.Hero(Loadouts.LiShuwenHero);
            var li = sim.Spawn(0, System.Numerics.Vector2.Zero, Kv1.Float(kv, "StatusHealth"), Kv1.Float(kv, "MovementSpeed"), Loadouts.LiShuwen);
            var d = LiShuwenD.Of(li);
            var q2 = LiShuwenQRecast.Of(li);
            Assert.IsNotNull(d);
            Assert.IsNotNull(q2);

            var dVis = AbilityVisual.For(d);
            Assert.IsNotNull(dVis);
            Assert.AreEqual("Медитация", dVis.Title);
            Assert.IsFalse(string.IsNullOrEmpty(dVis.GetDescription(d, li)));
            Assert.IsFalse(string.IsNullOrEmpty(dVis.GetDescription(d, null)));

            var q2Vis = AbilityVisual.For(q2);
            Assert.IsNotNull(q2Vis);
            Assert.AreEqual("zj", q2Vis.DashClip);
            Assert.AreEqual("LiShuwen/K-UW-DHB", q2Vis.DashSound);
            Assert.IsNotNull(Resources.Load<AudioClip>("Audio/" + q2Vis.DashSound), "Missing K-UW-DHB backdash SFX");
            Assert.AreEqual("cc", UnitViews.LiShuwenQRecastStrikeClip);
            Assert.IsNotNull(prefab.GetComponent<Animation>()[UnitViews.LiShuwenQRecastStrikeClip], "Missing cc clip for Q2 strike");
            Assert.AreEqual("LiShuwen/K-UW-FHit", UnitViews.LiShuwenQRecastHitSound);
            Assert.IsNotNull(Resources.Load<AudioClip>("Audio/" + UnitViews.LiShuwenQRecastHitSound), "Missing K-UW-FHit Q2 strike SFX");
            Assert.AreEqual(Color.white, UnitViews.LiShuwenQRecastAfterimageTint);
            Assert.AreEqual(Color.clear, UnitViews.LiShuwenQRecastAfterimageGlow);
            Assert.IsFalse(string.IsNullOrEmpty(q2Vis.GetDescription(q2, li)));
            Assert.IsFalse(string.IsNullOrEmpty(q2Vis.GetDescription(q2, null)));

            // HUD modifiers emit "li-shuwen-meditation" buff only while meditating.
            var buffs = new System.Collections.Generic.List<HudBuffInfo>();
            HudModifiers.Collect(sim, li, buffs);
            Assert.IsFalse(buffs.Exists(b => b.Key == "li-shuwen-meditation"));

            int ticks = Mathf.CeilToInt(0.6f / Simulation.TickDt);
            for (int i = 0; i < ticks; i++) sim.Step();
            Assert.IsTrue(d.IsMeditating);
            HudModifiers.Collect(sim, li, buffs);
            var med = buffs.Find(b => b.Key == "li-shuwen-meditation");
            Assert.AreEqual("li-shuwen-meditation", med.Key);
            Assert.AreEqual("+50/с", med.Badge);
            Assert.AreEqual("Медитация", med.Title);
        }
    }
}
