using Fbt.Core;
using Fbt.Vfx;
using Fbt.View;
using NUnit.Framework;
using UnityEngine;

namespace Fbt.View.Tests
{
    [TestFixture]
    public sealed class PrecacheWarmupTests
    {
        [Test]
        public void AllPlayableLoadouts_AndItems_PrecacheEffectsResolve()
        {
            Assert.IsNotEmpty(ItemVisual.Effects, "Expected shared ItemVisual.Effects precache list.");
            foreach (var path in ItemVisual.Effects)
                AssertEffectResolves("Items", path);

            AssertEffectResolves("DuelIntro", DuelIntroTheaterView.HorseModelEffect);
            AssertEffectResolves("DuelIntro", DuelIntroTheaterView.HorseThumbsUpEmoteEffect);
            AssertEffectResolves("DuelIntro", DuelIntroTheaterView.HorseThumbsDownEmoteEffect);

            foreach (var hero in Loadouts.PlayableHeroes)
            {
                var visual = HeroVisual.For(hero);
                Assert.IsNotNull(visual, $"Missing HeroVisual for hero {hero}");
                Assert.IsNotEmpty(visual.Effects, $"Expected precache effect list for hero {hero}");
                foreach (var path in visual.Effects)
                    AssertEffectResolves(hero, path);
            }

            foreach (var master in Loadouts.PlayableMasters)
            {
                var visual = HeroVisual.For(master);
                Assert.IsNotNull(visual, $"Missing HeroVisual for master {master}");
                Assert.IsNotEmpty(visual.Effects, $"Expected precache effect list for master {master}");
                foreach (var path in visual.Effects)
                    AssertEffectResolves(master, path);
            }
        }

        [Test]
        public void VfxPlayer_GpuWarmupQueue_DeduplicatesAndDrainsWithinBudget()
        {
            VfxPlayer.ClearGpuWarmupForTests();
            var go = new GameObject("PrecacheWarmupTestPlayer");
            Material matMesh = null;
            Material matCardFull = null;
            Material matCardSimple = null;
            Material matWc3 = null;
            try
            {
                var player = go.AddComponent<VfxPlayer>();
                player.EnsureInitialized();
                var spriteShader = Shader.Find("Fbt/ParticleSpritecard");
                var wc3Shader = Shader.Find("Fbt/Wc3Mdx");
                var unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                Assert.IsNotNull(spriteShader, "Missing Fbt/ParticleSpritecard shader.");
                Assert.IsNotNull(wc3Shader, "Missing Fbt/Wc3Mdx shader.");
                Assert.IsNotNull(unlitShader, "Missing fallback mesh shader.");

                matMesh = new Material(unlitShader) { name = "WarmupTestMesh" };
                matCardFull = new Material(spriteShader) { name = "WarmupTestCardFull" };
                matCardFull.EnableKeyword("INSTANCED_CARD");
                matCardSimple = new Material(spriteShader) { name = "WarmupTestCardSimple" };
                matCardSimple.EnableKeyword("INSTANCED_CARD");
                matCardSimple.EnableKeyword("SIMPLE_CARD");
                matWc3 = new Material(wc3Shader) { name = "WarmupTestWc3" };

                VfxPlayer.EnqueueMaterialWarmup(matMesh);
                VfxPlayer.EnqueueMaterialWarmup(matMesh); // duplicate ignored
                VfxPlayer.EnqueueProceduralWarmup(matCardFull, VfxPlayer.GpuWarmupKind.Spritecard);
                VfxPlayer.EnqueueProceduralWarmup(matCardSimple, VfxPlayer.GpuWarmupKind.Spritecard);
                VfxPlayer.EnqueueProceduralWarmup(matWc3, VfxPlayer.GpuWarmupKind.Wc3Mdx);

                Assert.IsTrue(VfxPlayer.HasPendingGpuWarmup);
                Assert.AreEqual(4, VfxPlayer.PendingGpuWarmupCount);
                Assert.IsTrue(VfxPlayer.PendingWarmupWantsSceneColor);
                Assert.IsTrue(VfxPlayer.NextWarmupBatchWantsSceneColor);

                VfxPlayer.GpuWarmupBudgetPerFrame = 1;
                Assert.IsFalse(VfxPlayer.NextWarmupBatchWantsSceneColor,
                    "Batch of size 1 contains only matMesh and must not request CopyColorPass.");

                VfxPlayer.GpuWarmupBudgetPerFrame = 2;
                Assert.IsTrue(VfxPlayer.NextWarmupBatchWantsSceneColor);
                var batch1 = VfxPlayer.TakeGpuWarmupBatch(out var res1);
                Assert.IsNotNull(batch1);
                Assert.AreEqual(2, batch1.Count);
                Assert.IsTrue(res1.WantsSceneColor, "Batch containing full Spritecard must request scene color.");
                Assert.IsFalse(VfxPlayer.PendingWarmupWantsSceneColor, "Remaining batch has only SIMPLE_CARD + Wc3.");
                Assert.IsFalse(VfxPlayer.NextWarmupBatchWantsSceneColor);
                Assert.AreEqual(2, VfxPlayer.PendingGpuWarmupCount);

                var batch2 = VfxPlayer.TakeGpuWarmupBatch(out var res2);
                Assert.IsNotNull(batch2);
                Assert.AreEqual(2, batch2.Count);
                Assert.IsFalse(res2.WantsSceneColor);
                Assert.IsFalse(VfxPlayer.HasPendingGpuWarmup);
                Assert.AreEqual(0, VfxPlayer.PendingGpuWarmupCount);

                // Destroying a queued full Spritecard before dequeue must not leak PendingWarmupWantsSceneColor.
                var doomed = new Material(spriteShader) { name = "WarmupTestDoomed" };
                doomed.EnableKeyword("INSTANCED_CARD");
                VfxPlayer.EnqueueProceduralWarmup(doomed, VfxPlayer.GpuWarmupKind.Spritecard);
                Assert.IsTrue(VfxPlayer.PendingWarmupWantsSceneColor);
                Object.DestroyImmediate(doomed);
                Assert.IsNull(VfxPlayer.TakeGpuWarmupBatch(out _));
                Assert.IsFalse(VfxPlayer.PendingWarmupWantsSceneColor,
                    "Destroyed queued Spritecard must decrement pending scene-color count.");
            }
            finally
            {
                if (matMesh != null) Object.DestroyImmediate(matMesh);
                if (matCardFull != null) Object.DestroyImmediate(matCardFull);
                if (matCardSimple != null) Object.DestroyImmediate(matCardSimple);
                if (matWc3 != null) Object.DestroyImmediate(matWc3);
                Object.DestroyImmediate(go);
                VfxPlayer.ClearGpuWarmupForTests();
            }
        }

        [Test]
        public void StandaloneHelpers_PrewarmAssets_CreateValidMaterialsAndEnqueueWarmup()
        {
            VfxPlayer.ClearGpuWarmupForTests();
            try
            {
                BrunoZipperVfx.EnsureSharedAssets();
                BrunoBodyZipperVfx.PrewarmAssets();
                BrunoZipperArmVfx.PrewarmAssets();
                BrunoKatakanaVfx.PrewarmAssets();
                MeshBisector.PrewarmAssets();
                LenSnowTransitionFx.PrewarmAssets();

                Assert.GreaterOrEqual(VfxPlayer.PendingGpuWarmupCount, 6,
                    "Expected standalone hero/bisection/Len transition prewarm helpers to enqueue materials for GPU warmup.");
            }
            finally
            {
                VfxPlayer.ClearGpuWarmupForTests();
            }
        }

        static void AssertEffectResolves(string owner, string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            object def = MdxPath.IsMdx(path) ? (object)VfxLibrary.Mdx(path) : VfxLibrary.Definition(path);
            Assert.IsNotNull(def, $"Missing imported effect in {owner} precache list: {path}");
        }
    }
}
