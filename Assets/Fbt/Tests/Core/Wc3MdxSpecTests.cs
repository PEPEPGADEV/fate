using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Fbt.Vfx;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public class Wc3MdxSpecTests
    {
        [Test]
        public void GeosetAnim_KgacSwizzlesBgrToRgb_WhileStaticAndRibbonColorsStayRgb()
        {
            var b = new MdxBuilder();
            b.AddVers(800);
            b.AddSeqs(
                ("Stand", 0, 1000, false, new Vector3(-10f), new Vector3(10f), 20f),
                ("Death", 2000, 3000, true, new Vector3(-10f), new Vector3(10f), 20f));
            b.AddTexs((0, "Textures\\Glow.blp", MdxTextureFlags.None));
            b.AddSingleLayerMaterial(MdxFilterMode.Additive, MdxShadingFlags.Unshaded, 0, -1, 1f);
            b.AddQuadGeoset(0, 0, 10f);
            // MDX binary KGAC stores (B=0.25, G=0.50, R=0.90); static GEOA.Color stores RGB (0.10, 0.20, 0.30).
            b.AddGeosetAnim(0, 1f, 2, new Vector3(0.10f, 0.20f, 0.30f),
                colorLineType: 1, colorKeys: new[] { (0, new Vector3(0.25f, 0.50f, 0.90f)), (1000, new Vector3(0.25f, 0.50f, 0.90f)) });
            b.AddBone(0, -1, "b0", 256u);
            b.AddRibbColor(1, 10f, 10f, 0.5f, 30, 0, new Vector3(0.80f, 0.40f, 0.10f));
            b.AddPivots(Vector3.Zero, Vector3.Zero);

            var def = MdxDefinition.Parse("kgac_bgr.mdx", b.Build());
            var inst = new MdxInstance(def, seed: 1);
            inst.SetPosition(Vector3.Zero);
            inst.Step(0.05f);
            inst.SetPosition(new Vector3(50f, 0f, 0f));
            inst.Step(0.05f);

            Wc3Vertex[] verts = null;
            int vCount = 0;
            var draws = new List<Wc3DrawCommand>();
            inst.Fill(in Wc3MdxTests.DefaultCam, 1f, ref verts, ref vCount, draws);

            Assert.GreaterOrEqual(vCount, 12);
            // Geoset vertices (first 6) read swizzled RGB = (0.90, 0.50, 0.25).
            Assert.AreEqual(0.90f, verts[0].Color.X, 1e-3f);
            Assert.AreEqual(0.50f, verts[0].Color.Y, 1e-3f);
            Assert.AreEqual(0.25f, verts[0].Color.Z, 1e-3f);
            // Ribbon vertices (after geoset) keep KRCO as RGB = (0.80, 0.40, 0.10).
            Assert.AreEqual(0.80f, verts[6].Color.X, 1e-3f);
            Assert.AreEqual(0.40f, verts[6].Color.Y, 1e-3f);
            Assert.AreEqual(0.10f, verts[6].Color.Z, 1e-3f);

            // In Death [2000, 3000], KGAC has no keys -> falls back to static GEOA.Color RGB (0.10, 0.20, 0.30).
            inst.EndCap();
            inst.Step(0.1f);
            vCount = 0; draws.Clear();
            inst.Fill(in Wc3MdxTests.DefaultCam, 1f, ref verts, ref vCount, draws);
            Assert.AreEqual(0.10f, verts[0].Color.X, 1e-3f);
            Assert.AreEqual(0.20f, verts[0].Color.Y, 1e-3f);
            Assert.AreEqual(0.30f, verts[0].Color.Z, 1e-3f);
        }

        [Test]
        public void Txan_RotatesAndScalesAroundUvCenter_OnGeosetAndRibbon()
        {
            var b = new MdxBuilder();
            b.AddVers(800);
            b.AddSeqs(("Stand", 0, 1000, false, new Vector3(-10f), new Vector3(10f), 20f));
            b.AddTexs((0, "Textures\\Ring.blp", MdxTextureFlags.WrapWidth | MdxTextureFlags.WrapHeight));
            b.AddSingleLayerMaterial(MdxFilterMode.Additive, MdxShadingFlags.Unshaded, 0, tVertexAnimId: 0, alpha: 1f);
            var q90 = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI * 0.5f);
            b.AddTxanRotScale(rot: q90, scale: new Vector3(2f, 2f, 1f));
            b.AddQuadGeoset(0, 0, 10f);
            b.AddBone(0, -1, "b0", 256u);
            b.AddRibb(1, 10f, 10f, 1f, Vector3.One, 0.5f, 30, 0);
            b.AddPivots(Vector3.Zero, Vector3.Zero);

            var def = MdxDefinition.Parse("txan_pivot.mdx", b.Build());
            var inst = new MdxInstance(def, seed: 2);
            inst.SetPosition(Vector3.Zero);
            inst.Step(0.05f);
            inst.SetPosition(new Vector3(40f, 0f, 0f));
            inst.Step(0.05f);

            Wc3Vertex[] verts = null;
            int vCount = 0;
            var draws = new List<Wc3DrawCommand>();
            inst.Fill(in Wc3MdxTests.DefaultCam, 1f, ref verts, ref vCount, draws);

            // Quad UVs (0,0), (1,0), (0,1): around (0.5, 0.5), scale 2 + +90 deg maps (0,0) -> (1.5, -0.5) and (1,1) -> (-0.5, 1.5).
            Assert.AreEqual(1.5f, verts[0].Uv.X, 1e-4f);
            Assert.AreEqual(-0.5f, verts[0].Uv.Y, 1e-4f);
            Vector2 uvSum = Vector2.Zero;
            for (int i = 0; i < 6; i++) uvSum += verts[i].Uv;
            // Centroid of symmetric quad UVs remains centered at (0.5, 0.5).
            Assert.AreEqual(0.5f, uvSum.X / 6f, 1e-4f);
            Assert.AreEqual(0.5f, uvSum.Y / 6f, 1e-4f);

            // Ribbon layer also applies TXAN: raw TL (u=1, v=0) -> (1.5, 1.5).
            Assert.AreEqual(1.5f, verts[6].Uv.X, 1e-4f);
            Assert.AreEqual(1.5f, verts[6].Uv.Y, 1e-4f);
        }

        [Test]
        public void SequenceLessModel_EmitsUntilEndCapAndFinishesAfterParticlesExpire()
        {
            var b = new MdxBuilder();
            b.AddVers(800);
            b.AddTexs((0, "Textures\\Spark.blp", MdxTextureFlags.None));
            b.AddSingleLayerMaterial(MdxFilterMode.Additive, MdxShadingFlags.Unshaded, 0, -1, 1f);
            b.AddQuadGeoset(0, 0, 10f);
            b.AddBone(0, -1, "b0", 256u);
            b.AddPre2(1, 4096u, lifeSpan: 0.3f, emissionRate: 20f, squirt: false, filterMode: 1, headOrTail: 0, textureId: 0);
            b.AddPivots(Vector3.Zero, Vector3.Zero);

            var def = MdxDefinition.Parse("no_seqs.mdx", b.Build());
            Assert.AreEqual(0, def.Sequences.Count);

            var inst = new MdxInstance(def, seed: 10);
            Assert.IsFalse(inst.IsFinished);

            inst.Step(0.1f);
            Assert.AreEqual(2, inst.LiveParticleCount);
            Assert.IsFalse(inst.IsFinished);

            Wc3Vertex[] verts = null;
            int vCount = 0;
            var draws = new List<Wc3DrawCommand>();
            inst.Fill(in Wc3MdxTests.DefaultCam, 1f, ref verts, ref vCount, draws);
            Assert.AreEqual(18, vCount); // 6 geoset + 12 particle vertices

            inst.EndCap();
            Assert.IsTrue(inst.InEndCap);
            Assert.IsFalse(inst.IsFinished);

            // Static geoset hides immediately on EndCap while live particles finish decaying.
            vCount = 0; draws.Clear();
            inst.Fill(in Wc3MdxTests.DefaultCam, 1f, ref verts, ref vCount, draws);
            Assert.AreEqual(12, vCount);

            inst.Step(0.1f);
            Assert.AreEqual(2, inst.LiveParticleCount);
            Assert.IsFalse(inst.IsFinished);

            inst.Step(0.25f);
            Assert.AreEqual(0, inst.LiveParticleCount);
            Assert.IsTrue(inst.IsFinished);

            // Empty sequence-less model (no geosets, no emitters, no global sequences) finishes on first step.
            var empty = new MdxBuilder();
            empty.AddVers(800);
            var emptyInst = new MdxInstance(MdxDefinition.Parse("empty.mdx", empty.Build()), seed: 1);
            emptyInst.Step(0.01f);
            Assert.IsTrue(emptyInst.IsFinished);
        }

        [Test]
        public void DontInheritFlags_StripParentNodeOnly_PreservingControlPointAndScale()
        {
            var b = new MdxBuilder();
            b.AddVers(800);
            b.AddSeqs(("Stand", 0, 1000, false, new Vector3(-10f), new Vector3(10f), 20f));
            b.AddTexs((0, "Textures\\Blade.blp", MdxTextureFlags.None));
            b.AddSingleLayerMaterial(MdxFilterMode.Additive, MdxShadingFlags.Unshaded, 0, -1, 1f);
            b.AddQuadGeoset(0, 1, 10f);
            var q90 = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI * 0.5f);
            b.AddBoneFull(0, -1, "parent", 256u,
                transKeys: new[] { (0, new Vector3(200f, -150f, 80f)) },
                rotKeys: new[] { (0, q90) },
                scaleKeys: new[] { (0, new Vector3(4f, 4f, 4f)) });
            // Child strips parent translation, rotation, and scaling; dummy billboard node 2 exercises EvaluateNodesWithCamera too.
            b.AddBoneFull(1, 0, "child", 256u | 1u | 2u | 4u);
            b.AddBoneFull(2, -1, "dummy_bb", 256u | 8u);
            b.AddPivots(Vector3.Zero, Vector3.Zero, Vector3.Zero);

            var def = MdxDefinition.Parse("dont_inherit.mdx", b.Build());
            var inst = new MdxInstance(def, seed: 3);
            inst.Scale = 0.65f;
            var cp = new ControlPoint
            {
                Position = new Vector3(1000f, 2000f, 300f),
                Forward = Vector3.UnitY,
                Left = -Vector3.UnitX,
                Up = Vector3.UnitZ,
            };
            inst.SetTransform(in cp);
            inst.Step(0.05f);

            Wc3Vertex[] verts = null;
            int vCount = 0;
            var draws = new List<Wc3DrawCommand>();
            inst.Fill(in Wc3MdxTests.DefaultCam, 1f, ref verts, ref vCount, draws);

            Assert.AreEqual(6, vCount);
            // Model quad (0, -10, +10) -> CP Left=(-X)*0.65 => (+6.5, 0, +6.5) + (1000, 2000, 300) = (1006.5, 2000, 306.5).
            Assert.AreEqual(1006.5f, verts[0].Position.X, 1e-3f);
            Assert.AreEqual(2000f, verts[0].Position.Y, 1e-3f);
            Assert.AreEqual(306.5f, verts[0].Position.Z, 1e-3f);
        }

        [Test]
        public void BillboardedLockY_180DegreeCameraFlip_PreservesLockedYAxis_AndNegativeScaleBillboard()
        {
            var b = new MdxBuilder();
            b.AddVers(800);
            b.AddSeqs(("Stand", 0, 1000, false, new Vector3(-20f), new Vector3(20f), 30f));
            b.AddTexs((0, "Textures\\Beam.blp", MdxTextureFlags.None));
            b.AddSingleLayerMaterial(MdxFilterMode.Additive, MdxShadingFlags.Unshaded, 0, -1, 1f);
            b.AddQuadGeoset(0, 0, 10f);
            b.AddBone(0, -1, "lock_y", 256u | 32u); // Bone | BillboardedLockY
            b.AddPivots(Vector3.Zero);

            var def = MdxDefinition.Parse("lock_y.mdx", b.Build());
            var inst = new MdxInstance(def, seed: 1);
            inst.Step(0.05f);

            // Camera behind origin looking +X -> negCamForward = -X (exact 180 deg opposite rest +X).
            var backCam = Wc3MdxTests.MakeCamera(new Vector3(-500f, 0f, 0f), Vector3.UnitX, -Vector3.UnitY, Vector3.UnitZ);
            Wc3Vertex[] verts = null;
            int vCount = 0;
            var draws = new List<Wc3DrawCommand>();
            inst.Fill(in backCam, 1f, ref verts, ref vCount, draws);

            Assert.AreEqual(6, vCount);
            // v0 (0, -10, +10) rotated 180 deg strictly around Y -> (0, -10, -10); Y must NOT flip to +10!
            Assert.AreEqual(-10f, verts[0].Position.Y, 1e-3f);
            Assert.AreEqual(-10f, verts[0].Position.Z, 1e-3f);
            Assert.AreEqual(10f, verts[1].Position.Y, 1e-3f);
            Assert.AreEqual(-1f, verts[0].Normal.X, 1e-3f);

            // Full Billboarded child under mirrored negative-scale parent keeps right-handed camera facing.
            var b2 = new MdxBuilder();
            b2.AddVers(800);
            b2.AddSeqs(("Stand", 0, 1000, false, new Vector3(-20f), new Vector3(20f), 30f));
            b2.AddTexs((0, "Textures\\Flare.blp", MdxTextureFlags.None));
            b2.AddSingleLayerMaterial(MdxFilterMode.Additive, MdxShadingFlags.Unshaded, 0, -1, 1f);
            b2.AddQuadGeoset(0, 1, 10f);
            b2.AddBoneFull(0, -1, "neg_parent", 256u,
                rotKeys: new[] { (0, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI * 0.5f)) },
                scaleKeys: new[] { (0, new Vector3(-2f, 2f, 2f)) });
            b2.AddBoneFull(1, 0, "bb_child", 256u | 8u);
            b2.AddPivots(Vector3.Zero, Vector3.Zero);

            var inst2 = new MdxInstance(MdxDefinition.Parse("neg_bb.mdx", b2.Build()), seed: 1);
            inst2.Step(0.05f);
            vCount = 0; draws.Clear();
            inst2.Fill(in Wc3MdxTests.DefaultCam, 1f, ref verts, ref vCount, draws);
            Assert.AreEqual(6, vCount);
            Assert.AreEqual(0f, verts[0].Position.X, 1e-3f);
            Assert.AreEqual(20f, MathF.Abs(verts[0].Position.Y), 1e-3f);
        }

        [Test]
        public void DynamicBounds_CoverBoneScaledGeosetAndParticleTail()
        {
            var b = new MdxBuilder();
            b.AddVers(800);
            b.AddSeqs(("Stand", 0, 1000, false, Vector3.Zero, Vector3.Zero, 0f));
            b.AddTexs((0, "Textures\\Glow.blp", MdxTextureFlags.None));
            b.AddSingleLayerMaterial(MdxFilterMode.Additive, MdxShadingFlags.Unshaded, 0, -1, 1f);
            b.AddQuadGeoset(0, 0, 10f);
            b.AddBoneFull(0, -1, "scaled_bone", 256u,
                transKeys: new[] { (0, new Vector3(400f, 0f, 0f)) },
                scaleKeys: new[] { (0, new Vector3(5f, 5f, 5f)) });
            b.AddPre2(1, 4096u, lifeSpan: 1f, emissionRate: 0f, squirt: true, filterMode: 1, headOrTail: 1, textureId: 0,
                speed: 200f, tailLength: 1.5f, scales: (4f, 4f, 4f), rateKeys: new[] { (0, 1f) });
            b.AddPivots(Vector3.Zero, Vector3.Zero);

            var inst = new MdxInstance(MdxDefinition.Parse("bounds.mdx", b.Build()), seed: 4);
            inst.Step(0.01f);

            Assert.IsTrue(inst.HasBounds);
            Assert.GreaterOrEqual(inst.BoundsMax.X, 400f - 1e-3f);
            Assert.GreaterOrEqual(inst.BoundsMax.Y, 50f - 1e-3f);
            Assert.LessOrEqual(inst.BoundsMin.Y, -50f + 1e-3f);
            // Tail extends -velocity * tailLength = (0, 0, -300) with radius 4.
            Assert.LessOrEqual(inst.BoundsMin.Z, -304f + 1e-2f);
        }

        [Test]
        public void Pre2_LineEmitterYzFan_XyQuadVelocityAlignment_ModulateAlpha_AndUniformFlipbook()
        {
            // 1. LineEmitter emits strictly in YZ plane with constant speed across [-latitude, +latitude].
            var bLine = new MdxBuilder();
            bLine.AddVers(800);
            bLine.AddSeqs(("Stand", 0, 5000, false, Vector3.Zero, Vector3.Zero, 0f));
            bLine.AddTexs((0, "Textures\\Spark.blp", MdxTextureFlags.None));
            bLine.AddPre2(0, 4096u | 131072u, lifeSpan: 3f, emissionRate: 0f, squirt: true, filterMode: 1, headOrTail: 0, textureId: 0,
                speed: 100f, latitude: 60f, scales: (2f, 2f, 2f), rateKeys: new[] { (0, 24f) });
            bLine.AddPivots(Vector3.Zero);

            var lineInst = new MdxInstance(MdxDefinition.Parse("line.mdx", bLine.Build()), seed: 77);
            lineInst.Step(0.01f); // Spawns 24 particles at origin at end of step.
            lineInst.Step(1.0f);  // Advances every particle by exact dt = 1.0 s -> Position == Velocity.

            Wc3Vertex[] verts = null;
            int vCount = 0;
            var draws = new List<Wc3DrawCommand>();
            lineInst.Fill(in Wc3MdxTests.DefaultCam, 1f, ref verts, ref vCount, draws);
            Assert.AreEqual(24 * 6, vCount);
            bool hasPosY = false, hasNegY = false;
            float maxRad = 60f * MathF.PI / 180f + 1e-3f;
            for (int p = 0; p < 24; p++)
            {
                Vector3 center = (verts[p * 6].Position + verts[p * 6 + 4].Position) * 0.5f;
                Assert.AreEqual(0f, center.X, 1e-4f);
                Assert.AreEqual(100f, center.Length(), 1e-2f);
                Assert.LessOrEqual(MathF.Atan2(MathF.Abs(center.Y), center.Z), maxRad);
                if (center.Y > 1f) hasPosY = true;
                if (center.Y < -1f) hasNegY = true;
            }
            Assert.IsTrue(hasPosY && hasNegY);

            // 2. XYQuad aligns forward with XY velocity, Modulate ignores Alpha0..2 = 0, and descending flipbook steps uniformly.
            var bXy = new MdxBuilder();
            bXy.AddVers(800);
            bXy.AddSeqs(("Stand", 0, 5000, false, Vector3.Zero, Vector3.Zero, 0f));
            bXy.AddTexs((0, "Textures\\Shock.blp", MdxTextureFlags.None));
            var rotMinus90X = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI * 0.5f); // Local +Z -> World +Y
            bXy.AddBone(0, -1, "dir", 256u, rotKeys: new[] { (0, rotMinus90X) });
            bXy.AddPre2Full(1, parentId: 0, flags: 4096u | 1048576u, lifeSpan: 1f, squirt: true, filterMode: 2, textureId: 0,
                speed: 50f, time: 1f, rows: 1, cols: 4, alphas: (0, 0, 0), scales: (10f, 10f, 10f),
                lifeUvAnim: (3, 0, 1), rateKeys: new[] { (0, 1f) });
            bXy.AddPivots(Vector3.Zero, Vector3.Zero);

            var xyInst = new MdxInstance(MdxDefinition.Parse("xy_mod.mdx", bXy.Build()), seed: 9);
            xyInst.Step(0.10f); // Spawns at t=0.10s (Age = 0 -> cell 3: u0 = 0.75)
            vCount = 0; draws.Clear();
            xyInst.Fill(in Wc3MdxTests.DefaultCam, 0.8f, ref verts, ref vCount, draws);
            Assert.AreEqual(1, draws.Count);
            Assert.AreEqual(MdxFilterMode.Modulate, draws[0].FilterMode);
            Assert.AreEqual(0.8f, verts[0].Color.W, 1e-4f); // Tint.W * effectAlpha despite Alpha0..2 == 0
            Assert.AreEqual(0.75f, verts[0].Uv.X, 1e-4f);
            // Forward midpoint (TR + BR)/2 - center aligns with +Y velocity: (0, +10, 0).
            Vector3 qCenter = (verts[0].Position + verts[4].Position) * 0.5f;
            Vector3 qFront = (verts[1].Position + verts[4].Position) * 0.5f - qCenter;
            Assert.AreEqual(0f, qFront.X, 1e-3f);
            Assert.AreEqual(10f, qFront.Y, 1e-3f);

            xyInst.Step(0.30f); // Age = 0.30 in [0.25, 0.50) -> descending cell 2 (u0 = 0.50)
            vCount = 0; draws.Clear();
            xyInst.Fill(in Wc3MdxTests.DefaultCam, 1f, ref verts, ref vCount, draws);
            Assert.AreEqual(0.50f, verts[0].Uv.X, 1e-4f);

            xyInst.Step(0.30f); // Age = 0.60 in [0.50, 0.75) -> descending cell 1 (u0 = 0.25)
            vCount = 0; draws.Clear();
            xyInst.Fill(in Wc3MdxTests.DefaultCam, 1f, ref verts, ref vCount, draws);
            Assert.AreEqual(0.25f, verts[0].Uv.X, 1e-4f);
        }

        [Test]
        public void GlobalSeq_SingleKeySquirtFiresEveryLoop_AndRibbonDrawsSmoothLeadingHead()
        {
            var b = new MdxBuilder();
            b.AddVers(800);
            b.AddSeqs(("Stand", 0, 2000, false, Vector3.Zero, Vector3.Zero, 0f));
            b.AddGlbs(500);
            b.AddTexs((0, "Textures\\Spark.blp", MdxTextureFlags.None));
            b.AddSingleLayerMaterial(MdxFilterMode.AddAlpha, MdxShadingFlags.Unshaded, 0, -1, 1f);
            b.AddPre2Full(0, -1, 4096u, lifeSpan: 10f, squirt: true, filterMode: 1, textureId: 0,
                speed: 0f, time: 0.5f, rows: 1, cols: 1, alphas: (255, 255, 255), scales: (2f, 2f, 2f),
                lifeUvAnim: (0, 0, 1), rateKeys: new[] { (0, 4f) }, rateGlobalSeqId: 0);
            b.AddRibb(1, 10f, 10f, 1f, Vector3.One, 1.0f, emissionRate: 2, materialId: 0);
            b.AddPivots(Vector3.Zero, Vector3.Zero);

            var inst = new MdxInstance(MdxDefinition.Parse("glbs_squirt.mdx", b.Build()), seed: 5);
            inst.SetPosition(Vector3.Zero);
            inst.Step(0.05f); // Loop 1 fires 4 squirt particles; ribbon seeds anchor + live head (count +1).
            Assert.AreEqual(5, inst.LiveParticleCount);

            inst.SetPosition(new Vector3(80f, 0f, 0f));
            inst.Step(0.05f); // Total 0.10s: ribbon EmissionAccum = 0.2 < 1, yet transient live head draws quad to X=80!
            Wc3Vertex[] verts = null;
            int vCount = 0;
            var draws = new List<Wc3DrawCommand>();
            inst.Fill(in Wc3MdxTests.DefaultCam, 1f, ref verts, ref vCount, draws);
            Assert.AreEqual(4 * 6 + 6, vCount);
            Assert.AreEqual(80f, verts[24 + 1].Position.X, 1e-3f);

            inst.Step(0.45f); // Total 0.55s -> GlobalSeq(500) wrapped once -> 2nd burst (+4 = 8 particles)
            Assert.AreEqual(8 + 1, inst.LiveParticleCount);

            inst.Step(1.0f);  // Total 1.55s -> GlobalSeq(500) wrapped twice in one step -> +8 = 16 particles!
            Assert.GreaterOrEqual(inst.LiveParticleCount, 16);
        }

        [Test]
        public void ClassifySequences_RanksExactAboveNumberedAboveModifiers_AndRejectsNonBoundary()
        {
            var b = new MdxBuilder();
            b.AddVers(800);
            b.AddSeqs(
                ("Standard", 0, 100, false, Vector3.Zero, Vector3.Zero, 0f),
                ("Stand Alternate", 200, 300, false, Vector3.Zero, Vector3.Zero, 0f),
                ("Stand Hit", 400, 500, false, Vector3.Zero, Vector3.Zero, 0f),
                ("Stand Ready", 600, 700, false, Vector3.Zero, Vector3.Zero, 0f),
                ("Stand - 1", 800, 900, false, Vector3.Zero, Vector3.Zero, 0f),
                ("Stand", 1000, 1500, false, Vector3.Zero, Vector3.Zero, 0f),
                ("Death Work", 1600, 1700, true, Vector3.Zero, Vector3.Zero, 0f),
                ("Death - 2", 1800, 2200, true, Vector3.Zero, Vector3.Zero, 0f),
                ("Brith", 2300, 2400, true, Vector3.Zero, Vector3.Zero, 0f),
                ("Birth Upgrade", 2500, 2700, true, Vector3.Zero, Vector3.Zero, 0f));

            var inst = new MdxInstance(MdxDefinition.Parse("seq_rank.mdx", b.Build()), seed: 1);
            Assert.AreEqual("Birth Upgrade", inst.ActiveSequenceName);

            inst.Step(0.25f);
            Assert.AreEqual("Stand", inst.ActiveSequenceName);

            inst.EndCap();
            Assert.AreEqual("Death - 2", inst.ActiveSequenceName);
        }

        [Test]
        public void DiscreteKmtf_V1100FallbackTex_EvtsWithoutKevt_Modl80Name_AndSparseNodes()
        {
            var b = new MdxBuilder();
            b.AddVers(1100);
            b.AddModl80And260(new string('A', 80), "IgnoredAnimFilePath.mdx");
            b.AddSeqs(
                ("Stand", 0, 1000, false, Vector3.Zero, Vector3.Zero, 0f),
                ("Death", 2000, 3000, true, Vector3.Zero, Vector3.Zero, 0f));
            b.AddTexs(
                (0, "Textures\\Tex0.blp", MdxTextureFlags.None),
                (0, "Textures\\Tex1.blp", MdxTextureFlags.None),
                (0, "Textures\\Tex2.blp", MdxTextureFlags.None));
            // v1100 layer: static tid = 2, KMTF (Linear=1!) with keys (0->0, 1000->2) in Stand and none in Death.
            b.AddV1100LayerWithKmtf(fallbackTexId: 2, kmtfLineType: 1, (0, 0), (1000, 2));
            // Geoset references missing bone 2 in sparse NodesById (only 0 and 5 exist via EVTS without KEVT).
            b.AddQuadGeosetV1100(materialId: 0, boneId: 2, size: 10f);
            b.AddEvtsWithoutKevt((0, "evt_first"), (5, "evt_sparse"));
            b.AddPivots(Vector3.Zero, Vector3.Zero, Vector3.Zero, Vector3.Zero, Vector3.Zero, Vector3.Zero);

            var def = MdxDefinition.Parse("v1100_sparse.mdx", b.Build());
            Assert.AreEqual(80, def.ModelName.Length);
            Assert.AreEqual(new string('A', 80), def.ModelName);

            var inst = new MdxInstance(def, seed: 1);
            inst.SetPosition(new Vector3(300f, 0f, 0f));
            inst.Step(0.5f); // Frame 500: discrete KMTF must hold left key 0 (Tex0), NOT round/interpolate to 1 (Tex1)!

            Wc3Vertex[] verts = null;
            int vCount = 0;
            var draws = new List<Wc3DrawCommand>();
            inst.Fill(in Wc3MdxTests.DefaultCam, 1f, ref verts, ref vCount, draws);

            Assert.AreEqual(1, draws.Count);
            Assert.AreEqual("textures/tex0", draws[0].TexturePath);
            // Missing bone 2 falls back to instanceMatrix at X=300 instead of zero matrix at origin.
            Assert.AreEqual(300f, verts[0].Position.X, 1e-3f);

            // In Death [2000, 3000], KMTF has no keys -> falls back to v1100 static tid = 2 (Tex2).
            inst.EndCap();
            inst.Step(0.1f);
            vCount = 0; draws.Clear();
            inst.Fill(in Wc3MdxTests.DefaultCam, 1f, ref verts, ref vCount, draws);
            Assert.AreEqual("textures/tex2", draws[0].TexturePath);
        }
    }

    internal sealed partial class MdxBuilder
    {
        public void AddTxanRotScale(Quaternion? rot = null, Vector3? scale = null)
        {
            using var sub = new MemoryStream();
            if (rot.HasValue)
            {
                WriteAscii(sub, "KTAR"); WriteInt(sub, 1); WriteInt(sub, 0); WriteInt(sub, -1);
                WriteInt(sub, 0);
                var q = rot.Value;
                WriteFloat(sub, q.X); WriteFloat(sub, q.Y); WriteFloat(sub, q.Z); WriteFloat(sub, q.W);
            }
            if (scale.HasValue)
            {
                WriteAscii(sub, "KTAS"); WriteInt(sub, 1); WriteInt(sub, 0); WriteInt(sub, -1);
                WriteInt(sub, 0); WriteVec3(sub, scale.Value);
            }
            AddSizedChunk("TXAN", sub.ToArray());
        }

        public void AddBoneFull(
            int objectId, int parentId, string name, uint flags,
            (int frame, Vector3 val)[] transKeys = null,
            (int frame, Quaternion val)[] rotKeys = null,
            (int frame, Vector3 val)[] scaleKeys = null)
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
                WriteAscii(n, "KGRT"); WriteInt(n, rotKeys.Length); WriteInt(n, 1); WriteInt(n, -1);
                foreach (var k in rotKeys) { WriteInt(n, k.frame); WriteFloat(n, k.val.X); WriteFloat(n, k.val.Y); WriteFloat(n, k.val.Z); WriteFloat(n, k.val.W); }
            }
            if (scaleKeys != null)
            {
                WriteAscii(n, "KGSC"); WriteInt(n, scaleKeys.Length); WriteInt(n, 1); WriteInt(n, -1);
                foreach (var k in scaleKeys) { WriteInt(n, k.frame); WriteVec3(n, k.val); }
            }
            byte[] nodeBody = n.ToArray();
            using var b = new MemoryStream();
            WriteInt(b, nodeBody.Length + 4); b.Write(nodeBody, 0, nodeBody.Length);
            WriteInt(b, -1); WriteInt(b, -1);
            AddRawChunk("BONE", b.ToArray());
        }

        public void AddPre2Full(
            int objectId, int parentId, uint flags, float lifeSpan, bool squirt, int filterMode, int textureId,
            float speed, float time, int rows, int cols, (byte a0, byte a1, byte a2) alphas,
            (float s0, float s1, float s2) scales, (int s, int e, int r) lifeUvAnim,
            (int frame, float val)[] rateKeys, int rateGlobalSeqId = -1)
        {
            using var e = new MemoryStream();
            WriteNode(e, objectId, parentId, "pre2", flags, null, 1, null);
            WriteFloat(e, speed); WriteFloat(e, 0f); WriteFloat(e, 0f); WriteFloat(e, 0f);
            WriteFloat(e, lifeSpan); WriteFloat(e, 0f); WriteFloat(e, 0f); WriteFloat(e, 0f);
            WriteInt(e, filterMode); WriteInt(e, rows); WriteInt(e, cols); WriteInt(e, 0);
            WriteFloat(e, 1f); WriteFloat(e, time);
            WriteVec3(e, Vector3.One); WriteVec3(e, Vector3.One); WriteVec3(e, Vector3.One);
            e.WriteByte(alphas.a0); e.WriteByte(alphas.a1); e.WriteByte(alphas.a2);
            WriteFloat(e, scales.s0); WriteFloat(e, scales.s1); WriteFloat(e, scales.s2);
            WriteUvAnim(e, lifeUvAnim); WriteUvAnim(e, lifeUvAnim);
            WriteUvAnim(e, (0, 0, 1)); WriteUvAnim(e, (0, 0, 1));
            WriteInt(e, textureId); WriteInt(e, squirt ? 1 : 0); WriteInt(e, 0); WriteInt(e, 0);
            if (rateKeys != null)
            {
                WriteAscii(e, "KP2E"); WriteInt(e, rateKeys.Length); WriteInt(e, 0); WriteInt(e, rateGlobalSeqId);
                foreach (var k in rateKeys) { WriteInt(e, k.frame); WriteFloat(e, k.val); }
            }
            AddSizedChunk("PRE2", e.ToArray());
        }

        public void AddRibbColor(int objectId, float heightAbove, float heightBelow, float lifeSpan, int emissionRate, int materialId, Vector3 animColor)
        {
            using var e = new MemoryStream();
            WriteNode(e, objectId, -1, "ribb", 16384u, null, 1, null);
            WriteFloat(e, heightAbove); WriteFloat(e, heightBelow); WriteFloat(e, 1f); WriteVec3(e, Vector3.One);
            WriteFloat(e, lifeSpan); WriteInt(e, 0); WriteInt(e, emissionRate);
            WriteInt(e, 1); WriteInt(e, 1); WriteInt(e, materialId); WriteFloat(e, 0f);
            WriteAscii(e, "KRCO"); WriteInt(e, 1); WriteInt(e, 0); WriteInt(e, -1);
            WriteInt(e, 0); WriteVec3(e, animColor);
            AddSizedChunk("RIBB", e.ToArray());
        }

        public void AddModl80And260(string name80, string animFile260)
        {
            using var ms = new MemoryStream();
            WriteFixedStr(ms, name80, 80); WriteFixedStr(ms, animFile260, 260);
            WriteExtent(ms, 0f, Vector3.Zero, Vector3.Zero); WriteInt(ms, 150);
            AddRawChunk("MODL", ms.ToArray());
        }

        public void AddV1100LayerWithKmtf(int fallbackTexId, int kmtfLineType, params (int frame, int tid)[] kmtfKeys)
        {
            using var layer = new MemoryStream();
            WriteInt(layer, (int)MdxFilterMode.Additive); WriteInt(layer, (int)MdxShadingFlags.Unshaded);
            WriteInt(layer, 0); WriteInt(layer, -1); WriteInt(layer, 0); WriteFloat(layer, 1f);
            WriteFloat(layer, 1f); // v900 fresnel/emissive
            layer.Write(new byte[20], 0, 20); // v1000
            WriteInt(layer, 0); WriteInt(layer, 1); // v1100 shaderId + texCount=1
            WriteInt(layer, fallbackTexId); WriteInt(layer, 0);
            WriteAscii(layer, "KMTF"); WriteInt(layer, kmtfKeys.Length); WriteInt(layer, kmtfLineType); WriteInt(layer, -1);
            foreach (var k in kmtfKeys) { WriteInt(layer, k.frame); WriteInt(layer, k.tid); }
            byte[] layerBytes = layer.ToArray();

            using var mat = new MemoryStream();
            WriteInt(mat, 0); WriteInt(mat, 0); WriteAscii(mat, "LAYS"); WriteInt(mat, 1);
            WriteInt(mat, layerBytes.Length + 4); mat.Write(layerBytes, 0, layerBytes.Length);
            AddSizedChunk("MTLS", mat.ToArray());
        }

        public void AddEvtsWithoutKevt(params (int objectId, string name)[] events)
        {
            using var ms = new MemoryStream();
            foreach (var ev in events) WriteNode(ms, ev.objectId, -1, ev.name, 1024u, null, 1, null);
            AddRawChunk("EVTS", ms.ToArray());
        }

        public void AddQuadGeosetV1100(int materialId, int boneId, float size)
        {
            using var g = new MemoryStream();
            WriteAscii(g, "VRTX"); WriteInt(g, 4);
            WriteVec3(g, new Vector3(0f, -size, size)); WriteVec3(g, new Vector3(0f, -size, -size));
            WriteVec3(g, new Vector3(0f, size, size)); WriteVec3(g, new Vector3(0f, size, -size));
            WriteAscii(g, "NRMS"); WriteInt(g, 4);
            for (int i = 0; i < 4; i++) WriteVec3(g, Vector3.UnitX);
            WriteAscii(g, "PTYP"); WriteInt(g, 1); WriteInt(g, 4);
            WriteAscii(g, "PCNT"); WriteInt(g, 1); WriteInt(g, 6);
            WriteAscii(g, "PVTX"); WriteInt(g, 6);
            foreach (ushort idx in new ushort[] { 0, 1, 2, 3, 2, 1 }) { g.WriteByte((byte)(idx & 0xFF)); g.WriteByte((byte)(idx >> 8)); }
            WriteAscii(g, "GNDX"); WriteInt(g, 4);
            for (int i = 0; i < 4; i++) g.WriteByte(0);
            WriteAscii(g, "MTGC"); WriteInt(g, 1); WriteInt(g, 1);
            WriteAscii(g, "MATS"); WriteInt(g, 1); WriteInt(g, boneId);
            WriteInt(g, materialId); WriteInt(g, 0); WriteInt(g, 0);
            WriteInt(g, 0); WriteFixedStr(g, "lod0", 80);
            WriteExtent(g, 0f, Vector3.Zero, Vector3.Zero);
            WriteInt(g, 0);
            WriteAscii(g, "UVAS"); WriteInt(g, 1); WriteAscii(g, "UVBS"); WriteInt(g, 4);
            WriteFloat(g, 0f); WriteFloat(g, 0f); WriteFloat(g, 0f); WriteFloat(g, 1f);
            WriteFloat(g, 1f); WriteFloat(g, 0f); WriteFloat(g, 1f); WriteFloat(g, 1f);
            AddSizedChunk("GEOS", g.ToArray());
        }
    }
}
