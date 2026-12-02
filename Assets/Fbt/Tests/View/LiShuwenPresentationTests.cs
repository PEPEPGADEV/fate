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

            foreach (var name in new[] { "qj", "zj", "tsk", "cc", "wuerda", "zp", "zp2", "attack_1", "attack_2", "attack_3" })
            {
                var state = anim[name];
                Assert.IsNotNull(state, $"Missing {name} clip");
                Assert.AreEqual(WrapMode.ClampForever, state.clip.wrapMode, $"{name} must not loop back to frame 0");
                Assert.Greater(state.length, 0.9f, $"{name} clip unexpectedly short");
            }
        }

        [Test]
        public void LiShuwenQVisual_MatchesCraneStanceCastAndDashTiming()
        {
            var sim = new Simulation();
            var kv = HeroData.Hero(Loadouts.LiShuwenHero);
            var li = sim.Spawn(0, System.Numerics.Vector2.Zero, Kv1.Float(kv, "StatusHealth"), Kv1.Float(kv, "MovementSpeed"), Loadouts.LiShuwen);
            var q = (LiShuwenQ)li.Abilities[0];

            var heroVis = HeroVisual.For(Loadouts.LiShuwen);
            Assert.AreEqual("ЛИ ШУВЭНЬ", heroVis.Name);

            var vis = AbilityVisual.For(q);
            Assert.IsNotNull(vis);
            Assert.AreEqual("qj", vis.Clip);
            Assert.AreEqual("qj", vis.DashClip);
            Assert.IsTrue(vis.DashContinuesClip);
            Assert.IsFalse(string.IsNullOrEmpty(vis.GetDescription(q, li)));

            // Reaches peak crane stance at 0.90s (frame ~10.4 = 0.345s) and holds frozen through the 1.0s castpoint.
            Assert.AreEqual(0.90f, vis.CastFreezeAt, 1e-4f);
            Assert.GreaterOrEqual(vis.CastFreezeAt + vis.CastFreezeDuration, q.CastTime);
            float stanceReachedClipTime = vis.CastFreezeAt * vis.Rate;
            Assert.GreaterOrEqual(stanceReachedClipTime, 0.30f);
            Assert.LessOrEqual(stanceReachedClipTime, 0.38f);
            Assert.Less(vis.DashMinStartTime, 0f);

            // 750u dash plays seamlessly from stance hold (~0.345s -> ~1.20s) and leaves recovery for PlayOut.
            float dashDuration = q.DashDistance / q.DashSpeed;
            float dashEndClipTime = stanceReachedClipTime + dashDuration * vis.DashRate;
            Assert.GreaterOrEqual(dashEndClipTime, 1.15f);
            Assert.LessOrEqual(dashEndClipTime, 1.35f);
            Assert.Greater(vis.PlayOutRate, 0f);

            // Dash-start WC3 MDX particle & all its textures resolve cleanly and are precached by HeroVisual.
            Assert.AreEqual(AbilityVisual.LiShuwenQDashEffect, vis.Effect);
            Assert.IsFalse(vis.EffectFollows);
            CollectionAssert.Contains(heroVis.Effects, AbilityVisual.LiShuwenQDashEffect);
            var mdx = VfxLibrary.Mdx(AbilityVisual.LiShuwenQDashEffect);
            Assert.IsNotNull(mdx, $"Missing WC3 MDX {AbilityVisual.LiShuwenQDashEffect}");
            Assert.AreEqual(0, mdx.UnsupportedChunks.Count);
            foreach (var tex in mdx.Textures)
            {
                if (!string.IsNullOrEmpty(tex.NormalizedStem))
                    Assert.IsNotNull(VfxLibrary.Wc3Texture(tex.NormalizedStem), $"Missing WC3 texture {tex.NormalizedStem}");
            }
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
            Assert.AreEqual("cc", c2);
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
        }
    }
}
