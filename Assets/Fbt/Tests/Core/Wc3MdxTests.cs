using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using Fbt.Vfx;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public class Wc3MdxTests
    {
        internal static RenderView MakeCamera(Vector3 location, Vector3 forward, Vector3 right, Vector3 up) =>
            new RenderView { Location = location, Forward = forward, Right = right, Up = up, ProjectionM22 = 1f, WindowSize = new Vector2(1920f, 1080f) };

        internal static readonly RenderView DefaultCam = MakeCamera(new Vector3(500f, 0f, 0f), -Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ);

        [Test]
        public void MdxPath_NormalizesStripsExtensionAndDetectsMdx()
        {
            Assert.AreEqual(string.Empty, MdxPath.Normalize(null));
            Assert.AreEqual(string.Empty, MdxPath.Normalize("   "));
            Assert.AreEqual("textures/genericglow2c.blp", MdxPath.Normalize("  Textures\\GenericGlow2c.BLP "));
            Assert.AreEqual("textures/genericglow2c", MdxPath.StripExtension("Textures\\GenericGlow2c.blp"));
            Assert.AreEqual("dir.v1/tex_no_ext", MdxPath.StripExtension("Dir.v1\\Tex_No_Ext"));
            Assert.AreEqual(string.Empty, MdxPath.StripExtension(null));
            Assert.IsTrue(MdxPath.IsMdx("war3mapImported\\supershinythingy.MDX "));
            Assert.IsFalse(MdxPath.IsMdx("Textures\\GenericGlow2c.blp"));
            Assert.IsFalse(MdxPath.IsMdx("   "));
        }

        [Test]
        public void Parser_RejectsInvalidMagicAndReadsCoreChunksAndUnsupportedFlags()
        {
            Assert.Throws<FormatException>(() => MdxDefinition.Parse("bad.mdx", new byte[] { 1, 2, 3, 4 }));

            var b = new MdxBuilder();
            b.AddVers(800);
            b.AddModl("TestHeroFx\0ignored_garbage", new Vector3(-50f, -60f, -10f), new Vector3(50f, 60f, 120f), 90f, 150);
            b.AddSeqs(("Stand", 100, 1100, false, new Vector3(-50f), new Vector3(50f), 80f));
            b.AddGlbs(700, 1600);
            b.AddTexs(
                (0, "Textures\\GenericGlow2c.blp", MdxTextureFlags.WrapWidth | MdxTextureFlags.WrapHeight),
                (1, "", MdxTextureFlags.None));
            b.AddRawChunk("PREM", new byte[12]);
            b.AddRawChunk("CORN", new byte[12]);
            b.AddRawChunk("CAMS", new byte[16]);

            var def = MdxDefinition.Parse("War3MapImported\\TestHeroFx.MDX", b.Build());
            Assert.AreEqual("war3mapimported/testherofx.mdx", def.Path);
            Assert.AreEqual(800, def.Version);
            Assert.AreEqual("TestHeroFx", def.ModelName);
            Assert.AreEqual(150, def.BlendTime);
            Assert.AreEqual(new Vector3(-50f, -60f, -10f), def.MinimumExtent);
            Assert.AreEqual(new Vector3(50f, 60f, 120f), def.MaximumExtent);
            Assert.AreEqual(90f, def.BoundsRadius, 1e-4f);
            Assert.AreEqual(1, def.Sequences.Count);
            Assert.AreEqual("Stand", def.Sequences[0].Name);
            Assert.AreEqual(2, def.GlobalSequences.Count);
            Assert.AreEqual(2, def.Textures.Count);
            Assert.AreEqual("textures/genericglow2c", def.Textures[0].NormalizedStem);
            Assert.AreEqual(MdxTextureFlags.WrapWidth | MdxTextureFlags.WrapHeight, def.Textures[0].Flags);
            Assert.AreEqual(string.Empty, def.Textures[1].NormalizedStem);
            CollectionAssert.AreEquivalent(new[] { "PREM", "CORN" }, def.UnsupportedChunks);
        }

        [Test]
        public void TrackInterpolation_SupportsStepLinearHermiteQuatAndSequenceIsolation()
        {
            var b = new MdxBuilder();
            b.AddVers(800);
            b.AddSeqs(
                ("Death", 0, 1000, true, new Vector3(-10f), new Vector3(10f), 20f),
                ("Stand", 2000, 3000, false, new Vector3(-10f), new Vector3(10f), 20f));
            b.AddGlbs(400);
            b.AddTexs((0, "Textures\\Glow.blp", MdxTextureFlags.WrapWidth));
            b.AddSingleLayerMaterial(MdxFilterMode.Additive, MdxShadingFlags.Unshaded, texId: 0, tVertexAnimId: 0, alpha: 1f);
            b.AddTxanTranslation(0, 0, (0, Vector3.Zero), (200, new Vector3(0.5f, 0.25f, 0f)), (400, Vector3.Zero));
            b.AddQuadGeoset(materialId: 0, boneId: 0, size: 10f);
            // KGAO Hermite in Stand [2000, 3000]; KGAC keys at 0 and 4000 straddle Stand -> must fall back to static Color!
            b.AddGeosetAnim(0, 1f, 2, new Vector3(0.2f, 0.6f, 1f),
                alphaLineType: 2, alphaKeys: new[] { (2000, 0f, 0f, 0f), (3000, 1f, 0f, 0f) },
                colorLineType: 1, colorKeys: new[] { (0, new Vector3(1f, 0f, 0f)), (4000, new Vector3(0f, 1f, 0f)) });
            var q90 = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI * 0.5f);
            b.AddBone(0, -1, "root", 256u, rotLineType: 1, rotKeys: new[] { (2000, Quaternion.Identity), (3000, q90) });
            b.AddPivots(Vector3.Zero);

            var def = MdxDefinition.Parse("interp.mdx", b.Build());
            var inst = new MdxInstance(def, seed: 1);
            Assert.AreEqual("Stand", inst.ActiveSequenceName);

            inst.Step(0.5f); // ActiveFrame = 2500, GlobalSeq[0] = 100
            Wc3Vertex[] verts = null;
            int vCount = 0;
            var draws = new List<Wc3DrawCommand>();
            inst.Fill(in DefaultCam, 1f, ref verts, ref vCount, draws);

            Assert.AreEqual(1, draws.Count);
            Assert.AreEqual(6, vCount);
            Assert.AreEqual(0.5f, verts[0].Color.W, 1e-3f);
            Assert.AreEqual(0.2f, verts[0].Color.X, 1e-3f);
            Assert.AreEqual(0.6f, verts[0].Color.Y, 1e-3f);
            Assert.AreEqual(1.0f, verts[0].Color.Z, 1e-3f);
            Assert.AreEqual(0f, verts[0].Uv.X, 1e-4f);

            inst.Step(0.15f); // GlobalSeq[0] = 250 >= 200 -> DontInterp steps UV offset to (0.5, 0.25)
            vCount = 0; draws.Clear();
            inst.Fill(in DefaultCam, 1f, ref verts, ref vCount, draws);
            Assert.GreaterOrEqual(verts[0].Uv.X, 0.5f - 1e-4f);

            inst.Step(0.349f); // ActiveFrame = 2999 -> Bone 0 Slerped ~90 deg around Z: (0, -10, 10) -> (+10, 0, 10)
            vCount = 0; draws.Clear();
            inst.Fill(in DefaultCam, 1f, ref verts, ref vCount, draws);
            Assert.AreEqual(10f, verts[0].Position.X, 0.05f);
            Assert.AreEqual(0f, verts[0].Position.Y, 0.05f);
        }

        [Test]
        public void Lifecycle_BirthTransitionsToLoopingStand_ThenEndCapJumpsToDeathAndWaitsForParticles()
        {
            var b = new MdxBuilder();
            b.AddVers(800);
            b.AddSeqs(
                ("Death", 0, 400, true, new Vector3(-20f), new Vector3(20f), 30f),
                ("Stand", 1000, 1500, false, new Vector3(-20f), new Vector3(20f), 30f),
                ("birth - 1", 2000, 2300, true, new Vector3(-20f), new Vector3(20f), 30f));
            b.AddTexs((0, "Textures\\pixies1.blp", MdxTextureFlags.None));
            b.AddPre2(0, 4096u, 0.5f, 0f, true, 1, 0, 0, rateKeys: new[] { (0, -10f), (50, 8f), (200, -10f) });
            b.AddPivots(Vector3.Zero);

            var def = MdxDefinition.Parse("missile.mdx", b.Build());
            var inst = new MdxInstance(def, seed: 42);
            Assert.AreEqual("birth - 1", inst.ActiveSequenceName);

            inst.Step(0.35f);
            Assert.AreEqual("Stand", inst.ActiveSequenceName);
            Assert.AreEqual(1050f, inst.ActiveFrame, 1e-2f);
            Assert.IsFalse(inst.IsFinished);

            inst.Step(1.2f);
            Assert.AreEqual("Stand", inst.ActiveSequenceName);
            Assert.IsFalse(inst.IsFinished);
            Assert.AreEqual(0, inst.LiveParticleCount);

            inst.EndCap();
            Assert.IsTrue(inst.InEndCap);
            Assert.AreEqual("Death", inst.ActiveSequenceName);
            Assert.AreEqual(0f, inst.ActiveFrame, 1e-3f);

            inst.Step(0.1f);
            Assert.AreEqual(8, inst.LiveParticleCount);
            Assert.IsFalse(inst.IsFinished);

            inst.Step(0.35f);
            Assert.AreEqual(400f, inst.ActiveFrame, 1e-3f);
            Assert.AreEqual(8, inst.LiveParticleCount);
            Assert.IsFalse(inst.IsFinished);

            inst.Step(0.2f);
            Assert.AreEqual(0, inst.LiveParticleCount);
            Assert.IsTrue(inst.IsFinished);
        }

        [Test]
        public void Lifecycle_NonLoopingStandWithoutDeath_PlaysFullDurationEvenWhenEndCappedAtStart()
        {
            var b = new MdxBuilder();
            b.AddVers(800);
            b.AddSeqs(("Stand", 0, 1000, true, new Vector3(-50f), new Vector3(50f), 70f));
            b.AddTexs((0, "Textures\\Glow.blp", MdxTextureFlags.None));
            b.AddSingleLayerMaterial(MdxFilterMode.Additive, MdxShadingFlags.Unshaded, 0, -1, 1f);
            b.AddQuadGeoset(0, 0, 20f);
            b.AddBone(0, -1, "b0", 256u);
            b.AddPivots(Vector3.Zero);

            var def = MdxDefinition.Parse("supershiny.mdx", b.Build());
            var inst = new MdxInstance(def, seed: 7);

            inst.EndCap();
            Assert.IsFalse(inst.IsFinished);
            inst.Step(0.5f);
            Assert.AreEqual(500f, inst.ActiveFrame, 1e-2f);
            Assert.IsFalse(inst.IsFinished);
            inst.Step(0.55f);
            Assert.AreEqual(1000f, inst.ActiveFrame, 1e-2f);
            Assert.IsTrue(inst.IsFinished);

            inst.Reset(8);
            Assert.IsFalse(inst.InEndCap);
            inst.Step(1.05f);
            Assert.IsTrue(inst.IsFinished);
        }

        [Test]
        public void Lifecycle_BrithTypoStartsInStandAndJumpsToDeathOnEndCap()
        {
            var b = new MdxBuilder();
            b.AddVers(800);
            b.AddSeqs(
                ("Stand", 1000, 3499, false, new Vector3(-50f), new Vector3(50f), 80f),
                ("Death", 4000, 6000, true, new Vector3(-50f), new Vector3(50f), 80f),
                ("Brith", 7000, 8000, true, new Vector3(-50f), new Vector3(50f), 80f));

            var def = MdxDefinition.Parse("LDQS_tx.mdx", b.Build());
            var inst = new MdxInstance(def, seed: 3);
            Assert.AreEqual("Stand", inst.ActiveSequenceName);

            inst.Step(0.4f);
            Assert.AreEqual("Stand", inst.ActiveSequenceName);
            inst.EndCap();
            Assert.AreEqual("Death", inst.ActiveSequenceName);
            Assert.AreEqual(4000f, inst.ActiveFrame, 1e-3f);

            inst.Step(1.5f);
            Assert.IsFalse(inst.IsFinished);
            inst.Step(0.6f);
            Assert.IsTrue(inst.IsFinished);
        }

        [Test]
        public void Pre2_SegmentsFlipbookAndOffOriginTailOrientationAreAccurate()
        {
            var b = new MdxBuilder();
            b.AddVers(800);
            b.AddSeqs(("Stand", 0, 2000, false, new Vector3(-10f), new Vector3(10f), 20f));
            b.AddTexs((0, "Textures\\Shockwave4white.blp", MdxTextureFlags.None));
            b.AddPre2(
                0, 4096u, 1.0f, 0f, true, 1, 1, 0,
                speed: 100f, latitude: 0f, tailLength: 0.5f, time: 0.5f, rows: 2, cols: 4,
                segColors: (new Vector3(1f, 0f, 0f), new Vector3(0f, 1f, 0f), new Vector3(0f, 0f, 1f)),
                alphas: (255, 128, 0), scales: (10f, 20f, 4f),
                tailUvAnim: (0, 4, 1), tailDecayUvAnim: (4, 7, 1),
                rateKeys: new[] { (0, 1f) });
            b.AddPivots(Vector3.Zero);

            var def = MdxDefinition.Parse("tail_fx.mdx", b.Build());
            var inst = new MdxInstance(def, seed: 99);
            inst.SetPosition(new Vector3(2000f, 3000f, 100f));
            inst.Step(0.01f);
            Assert.AreEqual(1, inst.LiveParticleCount);

            // Camera at (2000, 2500, 100): toCam = (0, -500, 0); vel = (0, 0, 100); vel x toCam -> side = (+10, 0, 0).
            var offOriginCam = MakeCamera(new Vector3(2000f, 2500f, 100f), Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ);
            Wc3Vertex[] verts = null;
            int vCount = 0;
            var draws = new List<Wc3DrawCommand>();
            inst.Fill(in offOriginCam, 1f, ref verts, ref vCount, draws);

            Assert.AreEqual(1, draws.Count);
            Assert.AreEqual(MdxFilterMode.AddAlpha, draws[0].FilterMode);
            Assert.AreEqual(MdxShadingFlags.TwoSided | MdxShadingFlags.Unshaded | MdxShadingFlags.NoDepthSet, draws[0].Shading);
            Assert.AreEqual(6, vCount);
            Assert.AreEqual(new Vector3(2010f, 3000f, 100f), verts[0].Position);
            Assert.AreEqual(new Vector3(2010f, 3000f, 50f), verts[1].Position);
            Assert.AreEqual(new Vector3(1990f, 3000f, 100f), verts[2].Position);
            Assert.AreEqual(1f, verts[0].Color.X, 1e-3f);

            inst.Step(0.5f); // Age = 0.5 -> cell 4 in 4x2 flipbook -> col=0, row=1 -> u=[0, 0.25], v=[0.5, 1.0]
            vCount = 0; draws.Clear();
            inst.Fill(in offOriginCam, 1f, ref verts, ref vCount, draws);
            Assert.AreEqual(0f, verts[0].Color.X, 1e-3f);
            Assert.AreEqual(1f, verts[0].Color.Y, 1e-3f);
            Assert.AreEqual(128f / 255f, verts[0].Color.W, 1e-2f);
            Assert.AreEqual(0f, verts[0].Uv.X, 1e-4f);
            Assert.AreEqual(0.5f, verts[0].Uv.Y, 1e-4f);
            Assert.AreEqual(0.25f, verts[1].Uv.X, 1e-4f);
            Assert.AreEqual(1.0f, verts[2].Uv.Y, 1e-4f);
        }

        [Test]
        public void Ribbon_SequenceScopedVisibilityEmitsTrailInStandAndExpiresAfterLifeSpan()
        {
            var b = new MdxBuilder();
            b.AddVers(800);
            b.AddSeqs(
                ("Death", 0, 1000, true, new Vector3(-10f), new Vector3(10f), 20f),
                ("Stand", 2000, 3000, false, new Vector3(-10f), new Vector3(10f), 20f));
            b.AddTexs((0, "Textures\\RibbonBlur1.blp", MdxTextureFlags.None));
            b.AddSingleLayerMaterial(MdxFilterMode.AddAlpha, MdxShadingFlags.Unshaded, 0, -1, 1f);
            b.AddRibb(0, 15f, 15f, 0.8f, new Vector3(0.5f, 0.75f, 1f), 0.4f, 30, 0, new[] { (0, 0f) });
            b.AddPivots(Vector3.Zero);

            var def = MdxDefinition.Parse("ribbon_missile.mdx", b.Build());
            var inst = new MdxInstance(def, seed: 5);
            Assert.AreEqual("Stand", inst.ActiveSequenceName);

            inst.SetPosition(Vector3.Zero);
            inst.Step(0.04f);
            inst.SetPosition(new Vector3(60f, 0f, 0f));
            inst.Step(0.04f);
            inst.SetPosition(new Vector3(120f, 0f, 0f));
            inst.Step(0.04f);

            Assert.Greater(inst.LiveParticleCount, 0);
            Wc3Vertex[] verts = null;
            int vCount = 0;
            var draws = new List<Wc3DrawCommand>();
            inst.Fill(in DefaultCam, 1f, ref verts, ref vCount, draws);

            Assert.AreEqual(1, draws.Count);
            Assert.AreEqual(MdxFilterMode.AddAlpha, draws[0].FilterMode);
            Assert.IsTrue((draws[0].Shading & MdxShadingFlags.TwoSided) != 0);
            Assert.GreaterOrEqual(vCount, 12);
            // Age-mapped UV: oldest anchor aged 0.08s / 0.40s = 0.20, newest live head is 0.0.
            Assert.AreEqual(0.2f, verts[0].Uv.X, 1e-3f);
            Assert.AreEqual(0f, verts[vCount - 2].Uv.X, 1e-4f);
            Assert.AreEqual(15f, verts[0].Position.Y, 1e-3f);
            Assert.AreEqual(-15f, verts[2].Position.Y, 1e-3f);

            inst.EndCap();
            Assert.AreEqual("Death", inst.ActiveSequenceName);
            inst.Step(0.45f);
            Assert.AreEqual(0, inst.LiveParticleCount);
        }

        [Test]
        public void BillboardedNodeAndOutOfOrderParentHierarchy_TransformCorrectly()
        {
            var b = new MdxBuilder();
            b.AddVers(800);
            b.AddSeqs(("Stand", 0, 1000, false, new Vector3(-20f), new Vector3(20f), 30f));
            b.AddTexs((0, "Textures\\Flare.blp", MdxTextureFlags.None));
            b.AddSingleLayerMaterial(MdxFilterMode.Additive, MdxShadingFlags.Unshaded, 0, -1, 1f);
            b.AddQuadGeoset(0, 0, 10f);
            b.AddBone(0, 1, "child_billboard", 256u | 8u);
            b.AddBone(1, -1, "parent_root", 256u, transKeys: new[] { (0, new Vector3(0f, 0f, 50f)) });
            b.AddPivots(Vector3.Zero, Vector3.Zero);

            var def = MdxDefinition.Parse("billboard.mdx", b.Build());
            var inst = new MdxInstance(def, seed: 1);
            inst.Step(0.1f);

            var sideCam = MakeCamera(new Vector3(0f, -300f, 50f), Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ);
            Wc3Vertex[] verts = null;
            int vCount = 0;
            var draws = new List<Wc3DrawCommand>();
            inst.Fill(in sideCam, 1f, ref verts, ref vCount, draws);

            Assert.AreEqual(6, vCount);
            for (int i = 0; i < vCount; i++)
            {
                Assert.AreEqual(0f, verts[i].Position.Y, 1e-3f);
                Assert.AreEqual(-1f, verts[i].Normal.Y, 1e-3f);
            }
            Assert.AreEqual(60f, MathF.Max(verts[0].Position.Z, verts[2].Position.Z), 1e-3f);
            Assert.AreEqual(40f, MathF.Min(verts[0].Position.Z, verts[2].Position.Z), 1e-3f);
        }

        [Test]
        public void ImportedWc3Resources_IfPresent_AllParseAndStepCleanly()
        {
            const string dir = "Assets/Art/VfxWc3/Resources/wc3";
            if (!Directory.Exists(dir)) return;
            foreach (string file in Directory.GetFiles(dir, "*.mdx.bytes", SearchOption.AllDirectories))
            {
                var def = MdxDefinition.Parse(file, File.ReadAllBytes(file));
                var inst = new MdxInstance(def, seed: 123);
                inst.Step(1f / 60f);
                Wc3Vertex[] verts = null;
                int vCount = 0;
                var draws = new List<Wc3DrawCommand>();
                inst.Fill(in DefaultCam, 1f, ref verts, ref vCount, draws);
                Assert.GreaterOrEqual(def.Version, 800, file);
            }
        }

        [Test]
        public void BladeRibbon_EmitsAgeMappedQuads_BreaksOnTeleport_AndFadesOutAfterStop()
        {
            var trail = new Wc3RibbonTrail("Textures\\RibbonBlur1.blp", lifeSpan: 0.25f, emissionRate: 50f, alpha: 0.6f)
            {
                MaxJumpDistance = 250f,
            };
            Assert.AreEqual("textures/ribbonblur1", trail.TexturePath);

            // Swing blade along +X for 5 ticks (0.10 s)
            for (int i = 0; i < 6; i++)
            {
                float x = i * 20f;
                trail.Step(0.02f, new Vector3(x, 0f, 80f), new Vector3(x, 100f, 80f), emitting: true);
            }
            Assert.IsTrue(trail.HasBounds);
            Assert.GreaterOrEqual(trail.LiveSegmentCount, 5);

            Wc3Vertex[] verts = null;
            int vCount = 0;
            var draws = new List<Wc3DrawCommand>();
            trail.Fill(1f, ref verts, ref vCount, draws);
            Assert.AreEqual(1, draws.Count);
            Assert.AreEqual("textures/ribbonblur1", draws[0].TexturePath);
            Assert.AreEqual(MdxFilterMode.Additive, draws[0].FilterMode);
            Assert.GreaterOrEqual(vCount, 24);
            // Ribbon keeps WC3 constant alpha 0.6 across u <= 0.85 (tail edge fades to 0 at u = 1).
            Assert.AreEqual(0.6f, verts[vCount - 2].Color.W, 1e-4f);
            Assert.AreEqual(0.6f, verts[0].Color.W, 1e-4f);
            // Oldest quad has U_old > U_new; newest edge is at U = 0 (bright blade head).
            Assert.Greater(verts[0].Uv.X, verts[1].Uv.X);
            Assert.AreEqual(0f, verts[vCount - 2].Uv.X, 1e-4f);

            // Teleport 500 u away (> MaxJumpDistance 250) and swing once more: must NOT bridge across the gap.
            trail.Step(0.02f, new Vector3(600f, 0f, 80f), new Vector3(600f, 100f, 80f), emitting: true);
            trail.Step(0.02f, new Vector3(620f, 0f, 80f), new Vector3(620f, 100f, 80f), emitting: true);
            vCount = 0; draws.Clear();
            trail.Fill(1f, ref verts, ref vCount, draws);
            Assert.AreEqual(1, draws.Count);
            for (int q = 0; q + 5 < vCount; q += 6)
            {
                // Quad vertices are (vTL, vTR, vBL, vTR, vBR, vBL); check top edge span never bridges the 500u jump.
                float span = Vector3.Distance(verts[q].Position, verts[q + 1].Position);
                Assert.Less(span, 100f, $"Quad {q / 6} bridged a teleport gap ({span} u).");
            }

            // Stop emitting: existing trail decays cleanly to 0 after LifeSpan.
            trail.Step(0.10f, new Vector3(620f, 0f, 80f), new Vector3(620f, 100f, 80f), emitting: false);
            Assert.Greater(trail.LiveSegmentCount, 0);
            trail.Step(0.30f, new Vector3(620f, 0f, 80f), new Vector3(620f, 100f, 80f), emitting: false);
            Assert.AreEqual(0, trail.LiveSegmentCount);
            Assert.IsFalse(trail.HasBounds);

            // Clear drops active trail immediately.
            trail.Step(0.02f, Vector3.Zero, new Vector3(0f, 100f, 0f), emitting: true);
            trail.Step(0.02f, new Vector3(20f, 0f, 0f), new Vector3(20f, 100f, 0f), emitting: true);
            Assert.Greater(trail.LiveSegmentCount, 0);
            trail.Clear();
            Assert.AreEqual(0, trail.LiveSegmentCount);
            Assert.IsFalse(trail.HasBounds);
        }

        [Test]
        public void BladeRibbon_Fast60FpsArc_CapturesEveryFrameAndSubdividesSmoothCurve()
        {
            var trail = new Wc3RibbonTrail("textures/ribbonblur1", lifeSpan: 0.25f, emissionRate: 50f, alpha: 0.6f);
            // Simulate a fast 1.5x Q slash: 180 deg circular arc over 6 frames at 60 FPS (50/60 < 1 per frame).
            const int frames = 6;
            const float radius = 100f;
            for (int i = 0; i <= frames; i++)
            {
                float angle = i * (MathF.PI / frames);
                var tip = new Vector3(MathF.Cos(angle) * radius, MathF.Sin(angle) * radius, 80f);
                trail.Step(1f / 60f, new Vector3(0f, 0f, 80f), tip, emitting: true);
            }
            // Every frame moved > 4 u, so all 7 blade edges must be captured (no dropped frames).
            Assert.AreEqual(frames + 1, trail.LiveSegmentCount);

            Wc3Vertex[] verts = null;
            int vCount = 0;
            var draws = new List<Wc3DrawCommand>();
            trail.Fill(1f, ref verts, ref vCount, draws);
            Assert.AreEqual(1, draws.Count);
            // Each 30 deg step moves the tip ~52 u (> 50 u -> 4 Hermite sub-quads per step, vs 1 raw chord).
            Assert.Greater(vCount / 6, frames * 2);

            // At 2.0x speed (dt = 1/30 -> emitCount = 1.67..2), Step must emit 1 true sample per frame (no linear chord midpoints).
            var fast = new Wc3RibbonTrail("textures/ribbonblur1", lifeSpan: 0.25f, emissionRate: 50f, alpha: 0.6f);
            for (int i = 0; i < 4; i++)
            {
                float a = i * (MathF.PI / 3f);
                fast.Step(0.05f, Vector3.Zero, new Vector3(MathF.Cos(a) * radius, MathF.Sin(a) * radius, 80f), emitting: true);
            }
            Assert.AreEqual(4, fast.LiveSegmentCount);
        }

        [Test]
        public void BladeRibbon_StationaryPauseSlidesTailSmoothly_AndSharpStopNeverOvershoots()
        {
            var trail = new Wc3RibbonTrail("textures/ribbonblur1", lifeSpan: 0.20f, emissionRate: 50f, alpha: 0.6f);
            // Swing -> pause 0.14 s while still emitting -> swing again: stationary anchor keeps fresh Age=0 so resuming motion never compresses UV.
            trail.Step(0.02f, Vector3.Zero, new Vector3(0f, 100f, 0f), emitting: true);
            trail.Step(0.02f, Vector3.Zero, new Vector3(50f, 100f, 0f), emitting: true);
            for (int i = 0; i < 7; i++)
                trail.Step(0.02f, Vector3.Zero, new Vector3(50f, 100f, 0f), emitting: true);
            trail.Step(0.02f, Vector3.Zero, new Vector3(120f, 100f, 0f), emitting: true);

            Wc3Vertex[] verts = null;
            int vCount = 0;
            var draws = new List<Wc3DrawCommand>();
            trail.Fill(1f, ref verts, ref vCount, draws);
            Assert.Greater(vCount, 0);
            // New outgoing span (50 -> 120) must start near U = 0.1 (0.02s / 0.20s), NOT compressed to U = 0.8!
            Assert.Less(verts[vCount - 6].Uv.X, 0.2f);

            // Advance 0.19 s with emitting=false so the 50-edge crosses LifeSpan (0.21 > 0.20) while 120-edge is alive (0.19 < 0.20): tail slides cleanly.
            trail.Step(0.19f, Vector3.Zero, new Vector3(120f, 100f, 0f), emitting: false);
            vCount = 0; draws.Clear();
            trail.Fill(1f, ref verts, ref vCount, draws);
            Assert.AreEqual(1, draws.Count);
            Assert.Greater(vCount, 0);
            Assert.AreEqual(1f, verts[0].Uv.X, 1e-4f);
            Assert.AreEqual(0f, verts[0].Color.W, 1e-4f);
            Assert.Greater(verts[0].Position.X, 50f);
            Assert.Less(verts[0].Position.X, 120f);

            // Sharp deceleration: p0=(-100,0), p1=(0,0), p2=(13,0), p3=(0,0) must not overshoot past X = 13.
            var brake = new Wc3RibbonTrail("textures/ribbonblur1", lifeSpan: 1f, emissionRate: 50f, alpha: 0.6f);
            brake.Step(0.02f, new Vector3(-100f, 0f, 0f), new Vector3(-100f, 0f, 100f), emitting: true);
            brake.Step(0.02f, new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 100f), emitting: true);
            brake.Step(0.02f, new Vector3(13f, 0f, 0f), new Vector3(13f, 0f, 100f), emitting: true);
            brake.Step(0.02f, new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 100f), emitting: true);
            vCount = 0; draws.Clear();
            brake.Fill(1f, ref verts, ref vCount, draws);
            for (int i = 0; i < vCount; i++)
                Assert.LessOrEqual(verts[i].Position.X, 13.001f);
        }

        [Test]
        public void MdxInstance_And_BladeRibbon_TrackDynamicTimeScaleAndZeroFreeze()
        {
            var b = new MdxBuilder();
            b.AddVers(800);
            b.AddModl("TimeScaleMdx", new Vector3(-50, -50, -50), new Vector3(50, 50, 50), 100f, 0);
            b.AddSeqs(
                ("Birth", 0, 200, true, Vector3.Zero, Vector3.Zero, 50f),
                ("Stand", 300, 700, false, Vector3.Zero, Vector3.Zero, 50f),
                ("Death", 800, 1200, true, Vector3.Zero, Vector3.Zero, 50f));
            b.AddTexs((0, "textures/white.blp", MdxTextureFlags.None));
            b.AddSingleLayerMaterial(MdxFilterMode.Additive, MdxShadingFlags.Unshaded, 0, -1, 1f);
            b.AddPivots(Vector3.Zero);
            b.AddPre2(0, 4096u, lifeSpan: 0.4f, emissionRate: 40f, squirt: false, filterMode: 1, headOrTail: 0, textureId: 0,
                speed: 50f, rateKeys: new[] { (0, 40f), (800, 0f) });

            var mdx = new MdxInstance(MdxDefinition.Parse("wc3/test_timescale.mdx", b.Build()), seed: 7);
            mdx.Step(0f);
            Assert.AreEqual("Birth", mdx.ActiveSequenceName);
            Assert.AreEqual(0f, mdx.ActiveFrame, 1e-4f);
            Assert.AreEqual(0, mdx.LiveParticleCount);

            mdx.Step(0.50f * 0.20f); // 0.20x slow (Ikki G): +100 ms into 200 ms Birth
            Assert.AreEqual("Birth", mdx.ActiveSequenceName);
            Assert.AreEqual(100f, mdx.ActiveFrame, 1e-3f);
            Assert.Greater(mdx.LiveParticleCount, 0);

            mdx.EndCap();
            Assert.AreEqual("Death", mdx.ActiveSequenceName);
            mdx.Step(1.0f * 0.20f); // +200 ms into 400 ms Death
            Assert.IsFalse(mdx.IsFinished);
            Assert.AreEqual(1000f, mdx.ActiveFrame, 1e-3f);
            mdx.Step(0.65f); // Slow ends -> 1.0x finishes remaining Death + particle drain
            Assert.IsTrue(mdx.IsFinished);

            var ribbon = new Wc3RibbonTrail("textures/ribbonblur1", lifeSpan: 0.25f, emissionRate: 50f, alpha: 0.6f);
            ribbon.Step(0f, Vector3.Zero, new Vector3(0f, 100f, 0f), emitting: true);
            Assert.AreEqual(0, ribbon.LiveSegmentCount);
            ribbon.Step(0.02f, Vector3.Zero, new Vector3(0f, 100f, 0f), emitting: true);
            ribbon.Step(0.02f, new Vector3(30f, 0f, 0f), new Vector3(30f, 100f, 0f), emitting: true);
            int beforeFreeze = ribbon.LiveSegmentCount;
            ribbon.Step(0f, new Vector3(90f, 0f, 0f), new Vector3(90f, 100f, 0f), emitting: false);
            Assert.AreEqual(beforeFreeze, ribbon.LiveSegmentCount);
            ribbon.Step(0.50f * 0.20f, new Vector3(30f, 0f, 0f), new Vector3(30f, 100f, 0f), emitting: false);
            Assert.Greater(ribbon.LiveSegmentCount, 0);
            ribbon.Step(0.20f, new Vector3(30f, 0f, 0f), new Vector3(30f, 100f, 0f), emitting: false);
            Assert.AreEqual(0, ribbon.LiveSegmentCount);
        }
    }

    internal sealed partial class MdxBuilder
    {
            readonly MemoryStream root = new MemoryStream();
            public MdxBuilder() => WriteAscii(root, "MDLX");
            public byte[] Build() => root.ToArray();

            public void AddRawChunk(string tag, byte[] payload)
            {
                WriteAscii(root, tag); WriteInt(root, payload.Length); root.Write(payload, 0, payload.Length);
            }

            public void AddVers(int version)
            {
                using var ms = new MemoryStream();
                WriteInt(ms, version);
                AddRawChunk("VERS", ms.ToArray());
            }

            public void AddModl(string name, Vector3 min, Vector3 max, float radius, int blendTime)
            {
                using var ms = new MemoryStream();
                WriteFixedStr(ms, name, 340); WriteExtent(ms, radius, min, max); WriteInt(ms, blendTime);
                AddRawChunk("MODL", ms.ToArray());
            }

            public void AddSeqs(params (string name, int start, int end, bool nonLoop, Vector3 min, Vector3 max, float radius)[] seqs)
            {
                using var ms = new MemoryStream();
                foreach (var s in seqs)
                {
                    WriteFixedStr(ms, s.name, 80); WriteInt(ms, s.start); WriteInt(ms, s.end);
                    WriteFloat(ms, 0f); WriteInt(ms, s.nonLoop ? 1 : 0); WriteFloat(ms, 0f); WriteInt(ms, 0);
                    WriteExtent(ms, s.radius, s.min, s.max);
                }
                AddRawChunk("SEQS", ms.ToArray());
            }

            public void AddGlbs(params int[] durations)
            {
                using var ms = new MemoryStream();
                foreach (int d in durations) WriteInt(ms, d);
                AddRawChunk("GLBS", ms.ToArray());
            }

            public void AddTexs(params (int repl, string img, MdxTextureFlags flags)[] texs)
            {
                using var ms = new MemoryStream();
                foreach (var t in texs) { WriteInt(ms, t.repl); WriteFixedStr(ms, t.img, 260); WriteInt(ms, (int)t.flags); }
                AddRawChunk("TEXS", ms.ToArray());
            }

            public void AddSingleLayerMaterial(MdxFilterMode fm, MdxShadingFlags shading, int texId, int tVertexAnimId, float alpha)
            {
                using var mat = new MemoryStream();
                WriteInt(mat, 0); WriteInt(mat, 0); WriteAscii(mat, "LAYS"); WriteInt(mat, 1);
                WriteInt(mat, 28); WriteInt(mat, (int)fm); WriteInt(mat, (int)shading);
                WriteInt(mat, texId); WriteInt(mat, tVertexAnimId); WriteInt(mat, 0); WriteFloat(mat, alpha);
                AddSizedChunk("MTLS", mat.ToArray());
            }

            public void AddTxanTranslation(int globalSeqId, int lineType, params (int frame, Vector3 val)[] keys)
            {
                using var sub = new MemoryStream();
                WriteAscii(sub, "KTAT"); WriteInt(sub, keys.Length); WriteInt(sub, lineType); WriteInt(sub, globalSeqId);
                foreach (var k in keys) { WriteInt(sub, k.frame); WriteVec3(sub, k.val); }
                AddSizedChunk("TXAN", sub.ToArray());
            }

            public void AddQuadGeoset(int materialId, int boneId, float size, Vector3? normal = null, Vector3? center = null)
            {
                Vector3 c = center ?? Vector3.Zero;
                Vector3 n = normal ?? Vector3.UnitX;
                using var g = new MemoryStream();
                WriteAscii(g, "VRTX"); WriteInt(g, 4);
                WriteVec3(g, c + new Vector3(0f, -size, size)); WriteVec3(g, c + new Vector3(0f, -size, -size));
                WriteVec3(g, c + new Vector3(0f, size, size)); WriteVec3(g, c + new Vector3(0f, size, -size));
                WriteAscii(g, "NRMS"); WriteInt(g, 4);
                for (int i = 0; i < 4; i++) WriteVec3(g, n);
                WriteAscii(g, "PTYP"); WriteInt(g, 1); WriteInt(g, 4);
                WriteAscii(g, "PCNT"); WriteInt(g, 1); WriteInt(g, 6);
                WriteAscii(g, "PVTX"); WriteInt(g, 6);
                foreach (ushort idx in new ushort[] { 0, 1, 2, 3, 2, 1 }) { g.WriteByte((byte)(idx & 0xFF)); g.WriteByte((byte)(idx >> 8)); }
                WriteAscii(g, "GNDX"); WriteInt(g, 4);
                for (int i = 0; i < 4; i++) g.WriteByte(0);
                WriteAscii(g, "MTGC"); WriteInt(g, 1); WriteInt(g, 1);
                WriteAscii(g, "MATS"); WriteInt(g, 1); WriteInt(g, boneId);
                WriteInt(g, materialId); WriteInt(g, 0); WriteInt(g, 0);
                WriteExtent(g, size * 2f, new Vector3(-size), new Vector3(size));
                WriteInt(g, 0);
                WriteAscii(g, "UVAS"); WriteInt(g, 1); WriteAscii(g, "UVBS"); WriteInt(g, 4);
                WriteFloat(g, 0f); WriteFloat(g, 0f); WriteFloat(g, 0f); WriteFloat(g, 1f);
                WriteFloat(g, 1f); WriteFloat(g, 0f); WriteFloat(g, 1f); WriteFloat(g, 1f);
                AddSizedChunk("GEOS", g.ToArray());
            }

            public void AddGeosetAnim(
                int geosetId, float staticAlpha, int flags, Vector3 staticColor,
                int alphaLineType = 1, (int frame, float val, float inTan, float outTan)[] alphaKeys = null,
                int colorLineType = 1, (int frame, Vector3 val)[] colorKeys = null)
            {
                using var ga = new MemoryStream();
                WriteFloat(ga, staticAlpha); WriteInt(ga, flags); WriteVec3(ga, staticColor); WriteInt(ga, geosetId);
                if (alphaKeys != null)
                {
                    WriteAscii(ga, "KGAO"); WriteInt(ga, alphaKeys.Length); WriteInt(ga, alphaLineType); WriteInt(ga, -1);
                    foreach (var k in alphaKeys)
                    {
                        WriteInt(ga, k.frame); WriteFloat(ga, k.val);
                        if (alphaLineType >= 2) { WriteFloat(ga, k.inTan); WriteFloat(ga, k.outTan); }
                    }
                }
                if (colorKeys != null)
                {
                    WriteAscii(ga, "KGAC"); WriteInt(ga, colorKeys.Length); WriteInt(ga, colorLineType); WriteInt(ga, -1);
                    foreach (var k in colorKeys) { WriteInt(ga, k.frame); WriteVec3(ga, k.val); }
                }
                AddSizedChunk("GEOA", ga.ToArray());
            }

            public void AddBone(
                int objectId, int parentId, string name, uint flags,
                (int frame, Vector3 val)[] transKeys = null, int rotLineType = 1, (int frame, Quaternion val)[] rotKeys = null)
            {
                using var b = new MemoryStream();
                WriteNode(b, objectId, parentId, name, flags, transKeys, rotLineType, rotKeys);
                WriteInt(b, -1); WriteInt(b, -1);
                AddRawChunk("BONE", b.ToArray());
            }

            public void AddPre2(
                int objectId, uint flags, float lifeSpan, float emissionRate, bool squirt, int filterMode, int headOrTail, int textureId,
                float speed = 10f, float latitude = 0f, float tailLength = 1f, float time = 0.5f, int rows = 1, int cols = 1,
                (Vector3 c0, Vector3 c1, Vector3 c2)? segColors = null, (byte a0, byte a1, byte a2)? alphas = null,
                (float s0, float s1, float s2)? scales = null, (int s, int e, int r)? tailUvAnim = null,
                (int s, int e, int r)? tailDecayUvAnim = null, (int frame, float val)[] rateKeys = null)
            {
                using var e = new MemoryStream();
                WriteNode(e, objectId, -1, "pre2", flags, null, 1, null);
                WriteFloat(e, speed); WriteFloat(e, 0f); WriteFloat(e, latitude); WriteFloat(e, 0f);
                WriteFloat(e, lifeSpan); WriteFloat(e, emissionRate); WriteFloat(e, 0f); WriteFloat(e, 0f);
                WriteInt(e, filterMode); WriteInt(e, rows); WriteInt(e, cols); WriteInt(e, headOrTail);
                WriteFloat(e, tailLength); WriteFloat(e, time);
                var cols3 = segColors ?? (Vector3.One, Vector3.One, Vector3.One);
                WriteVec3(e, cols3.Item1); WriteVec3(e, cols3.Item2); WriteVec3(e, cols3.Item3);
                var al = alphas ?? ((byte)255, (byte)255, (byte)0);
                e.WriteByte(al.Item1); e.WriteByte(al.Item2); e.WriteByte(al.Item3);
                var sc = scales ?? (5f, 5f, 5f);
                WriteFloat(e, sc.Item1); WriteFloat(e, sc.Item2); WriteFloat(e, sc.Item3);
                WriteUvAnim(e, (0, 0, 1)); WriteUvAnim(e, (0, 0, 1));
                WriteUvAnim(e, tailUvAnim ?? (0, 0, 1)); WriteUvAnim(e, tailDecayUvAnim ?? (0, 0, 1));
                WriteInt(e, textureId); WriteInt(e, squirt ? 1 : 0); WriteInt(e, 0); WriteInt(e, 0);
                if (rateKeys != null)
                {
                    WriteAscii(e, "KP2E"); WriteInt(e, rateKeys.Length); WriteInt(e, 0); WriteInt(e, -1);
                    foreach (var k in rateKeys) { WriteInt(e, k.frame); WriteFloat(e, k.val); }
                }
                AddSizedChunk("PRE2", e.ToArray());
            }

            public void AddRibb(
                int objectId, float heightAbove, float heightBelow, float alpha, Vector3 color,
                float lifeSpan, int emissionRate, int materialId, (int frame, float val)[] visKeys = null, float gravity = 0f)
            {
                using var e = new MemoryStream();
                WriteNode(e, objectId, -1, "ribb", 16384u, null, 1, null);
                WriteFloat(e, heightAbove); WriteFloat(e, heightBelow); WriteFloat(e, alpha); WriteVec3(e, color);
                WriteFloat(e, lifeSpan); WriteInt(e, 0); WriteInt(e, emissionRate);
                WriteInt(e, 1); WriteInt(e, 1); WriteInt(e, materialId); WriteFloat(e, gravity);
                if (visKeys != null)
                {
                    WriteAscii(e, "KRVS"); WriteInt(e, visKeys.Length); WriteInt(e, 0); WriteInt(e, -1);
                    foreach (var k in visKeys) { WriteInt(e, k.frame); WriteFloat(e, k.val); }
                }
                AddSizedChunk("RIBB", e.ToArray());
            }

            public void AddPivots(params Vector3[] pivots)
            {
                using var ms = new MemoryStream();
                foreach (var p in pivots) WriteVec3(ms, p);
                AddRawChunk("PIVT", ms.ToArray());
            }

            void AddSizedChunk(string tag, byte[] body)
            {
                using var chunk = new MemoryStream();
                WriteInt(chunk, body.Length + 4); chunk.Write(body, 0, body.Length);
                AddRawChunk(tag, chunk.ToArray());
            }

            static void WriteNode(
                Stream s, int objectId, int parentId, string name, uint flags,
                (int frame, Vector3 val)[] transKeys, int rotLineType, (int frame, Quaternion val)[] rotKeys)
            {
                using var n = new MemoryStream();
                WriteFixedStr(n, name, 80); WriteInt(n, objectId); WriteInt(n, parentId); WriteInt(n, (int)flags);
                if (transKeys != null)
                {
                    WriteAscii(n, "KGTR"); WriteInt(n, transKeys.Length); WriteInt(n, 1); WriteInt(n, -1);
                    foreach (var k in transKeys) { WriteInt(n, k.frame); WriteVec3(n, k.val); }
                }
                if (rotKeys != null)
                {
                    WriteAscii(n, "KGRT"); WriteInt(n, rotKeys.Length); WriteInt(n, rotLineType); WriteInt(n, -1);
                    foreach (var k in rotKeys)
                    {
                        WriteInt(n, k.frame);
                        WriteFloat(n, k.val.X); WriteFloat(n, k.val.Y); WriteFloat(n, k.val.Z); WriteFloat(n, k.val.W);
                    }
                }
                byte[] body = n.ToArray();
                WriteInt(s, body.Length + 4); s.Write(body, 0, body.Length);
            }

            static void WriteUvAnim(Stream s, (int start, int end, int rep) a) { WriteInt(s, a.start); WriteInt(s, a.end); WriteInt(s, a.rep); }
            static void WriteExtent(Stream s, float r, Vector3 min, Vector3 max) { WriteFloat(s, r); WriteVec3(s, min); WriteVec3(s, max); }
            static void WriteAscii(Stream s, string tag) { byte[] b = Encoding.ASCII.GetBytes(tag); s.Write(b, 0, 4); }
            static void WriteInt(Stream s, int v) => s.Write(BitConverter.GetBytes(v), 0, 4);
            static void WriteFloat(Stream s, float v) => s.Write(BitConverter.GetBytes(v), 0, 4);
            static void WriteVec3(Stream s, Vector3 v) { WriteFloat(s, v.X); WriteFloat(s, v.Y); WriteFloat(s, v.Z); }

            static void WriteFixedStr(Stream s, string text, int len)
            {
                byte[] buf = new byte[len];
                if (!string.IsNullOrEmpty(text))
                {
                    byte[] raw = Encoding.UTF8.GetBytes(text);
                    Array.Copy(raw, 0, buf, 0, Math.Min(raw.Length, len));
                }
                s.Write(buf, 0, len);
            }
    }
}
