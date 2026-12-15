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

            // Ribbon layer also applies TXAN: raw TL (u=0.05/0.5=0.1, v=0) around (0.5,0.5) scale 2 + +90 deg -> (1.5, -0.3).
            Assert.AreEqual(1.5f, verts[6].Uv.X, 1e-4f);
            Assert.AreEqual(-0.3f, verts[6].Uv.Y, 1e-4f);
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
            // Top edge midpoint (TL + TR)/2 - center aligns with +Y velocity: (0, +10, 0).
            Vector3 qCenter = (verts[0].Position + verts[4].Position) * 0.5f;
            Vector3 qFront = (verts[0].Position + verts[1].Position) * 0.5f - qCenter;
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

        [Test]
        public void Ribbon_BreaksOnVisibilityGap_SlidesAgeUv_AndEmitsStationaryWithGravity()
        {
            var b = new MdxBuilder();
            b.AddVers(800);
            b.AddSeqs(("Stand", 0, 2000, false, Vector3.Zero, Vector3.Zero, 0f));
            b.AddTexs((0, "Textures\\RibbonBlur1.blp", MdxTextureFlags.None));
            b.AddSingleLayerMaterial(MdxFilterMode.AddAlpha, MdxShadingFlags.Unshaded, 0, -1, 1f);
            b.AddRibb(0, 10f, 10f, 1f, Vector3.One, lifeSpan: 1.0f, emissionRate: 50, materialId: 0,
                visKeys: new[] { (0, 1f), (100, 0f), (200, 1f) });
            b.AddPivots(Vector3.Zero);

            var inst = new MdxInstance(MdxDefinition.Parse("ribb_gap.mdx", b.Build()), seed: 1);
            inst.SetPosition(Vector3.Zero); inst.Step(0.04f);
            inst.SetPosition(new Vector3(40f, 0f, 0f)); inst.Step(0.04f);
            // Frame crosses 100ms -> KRVS drops to 0; teleport 400u while invisible.
            inst.SetPosition(new Vector3(200f, 0f, 0f)); inst.Step(0.06f);
            inst.SetPosition(new Vector3(400f, 0f, 0f)); inst.Step(0.08f);
            // Frame >= 200ms -> KRVS resumes; move another 40u.
            inst.SetPosition(new Vector3(440f, 0f, 0f)); inst.Step(0.04f);
            inst.SetPosition(new Vector3(480f, 0f, 0f)); inst.Step(0.04f);

            Wc3Vertex[] verts = null; int vCount = 0; var draws = new List<Wc3DrawCommand>();
            inst.Fill(in Wc3MdxTests.DefaultCam, 1f, ref verts, ref vCount, draws);
            Assert.GreaterOrEqual(vCount, 12);
            for (int q = 0; q + 5 < vCount; q += 6)
                Assert.Less(Vector3.Distance(verts[q].Position, verts[q + 1].Position), 100f, $"Ribbon quad {q / 6} bridged KRVS gap.");

            // Stationary ribbon with Gravity != 0 still emits segments that fall downward.
            var bg = new MdxBuilder();
            bg.AddVers(800);
            bg.AddSeqs(("Stand", 0, 2000, false, Vector3.Zero, Vector3.Zero, 0f));
            bg.AddTexs((0, "Textures\\RibbonBlur1.blp", MdxTextureFlags.None));
            bg.AddSingleLayerMaterial(MdxFilterMode.AddAlpha, MdxShadingFlags.Unshaded, 0, -1, 1f);
            bg.AddRibb(0, 10f, 10f, 1f, Vector3.One, lifeSpan: 1.0f, emissionRate: 50, materialId: 0, gravity: 200f);
            bg.AddPivots(Vector3.Zero);

            var gInst = new MdxInstance(MdxDefinition.Parse("ribb_grav.mdx", bg.Build()), seed: 2);
            gInst.SetPosition(Vector3.Zero);
            for (int i = 0; i < 6; i++) gInst.Step(0.04f);
            vCount = 0; draws.Clear();
            gInst.Fill(in Wc3MdxTests.DefaultCam, 1f, ref verts, ref vCount, draws);
            Assert.GreaterOrEqual(vCount, 12);
            Assert.Less(verts[0].Position.Z, -0.5f);
        }

        [Test]
        public void DontInherit_OrbitsChildPivot_AndStripsNegativeParentScale()
        {
            var q90 = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI * 0.5f);

            // 1. Child pivot (20, 0, 0) with DontInheritRotation (0x4) orbits around rotated parent to (0, 20, 0) without rotating its quad.
            var b = new MdxBuilder();
            b.AddVers(800);
            b.AddSeqs(("Stand", 0, 1000, false, Vector3.Zero, Vector3.Zero, 0f));
            b.AddTexs((0, "Textures\\Glow.blp", MdxTextureFlags.None));
            b.AddSingleLayerMaterial(MdxFilterMode.Additive, MdxShadingFlags.Unshaded, 0, -1, 1f);
            b.AddQuadGeoset(0, 1, 5f, center: new Vector3(20f, 0f, 0f));
            b.AddBoneFull(0, -1, "parent", 256u, rotKeys: new[] { (0, q90) });
            b.AddBoneFull(1, 0, "child", 256u | 4u); // DontInheritRotation
            b.AddPivots(Vector3.Zero, new Vector3(20f, 0f, 0f));

            var inst = new MdxInstance(MdxDefinition.Parse("orbit.mdx", b.Build()), seed: 1);
            inst.Step(0.05f);
            Wc3Vertex[] verts = null; int vCount = 0; var draws = new List<Wc3DrawCommand>();
            inst.Fill(in Wc3MdxTests.DefaultCam, 1f, ref verts, ref vCount, draws);
            Assert.AreEqual(6, vCount);
            // Quad center orbited to (0, 20, 0) while staying in YZ plane (normal +X, X == 0).
            Assert.AreEqual(0f, verts[0].Position.X, 1e-3f);
            Assert.AreEqual(15f, verts[0].Position.Y, 1e-3f); // 20 - 5
            Assert.AreEqual(5f, verts[0].Position.Z, 1e-3f);

            // 2. Parent with negative scale (-2, 2, 2) + 90 deg Z: child with DontInheritScaling (0x2) strips scale cleanly.
            var bNeg = new MdxBuilder();
            bNeg.AddVers(800);
            bNeg.AddSeqs(("Stand", 0, 1000, false, Vector3.Zero, Vector3.Zero, 0f));
            bNeg.AddTexs((0, "Textures\\Glow.blp", MdxTextureFlags.None));
            bNeg.AddSingleLayerMaterial(MdxFilterMode.Additive, MdxShadingFlags.Unshaded, 0, -1, 1f);
            bNeg.AddQuadGeoset(0, 1, 10f);
            bNeg.AddBoneFull(0, -1, "neg_parent", 256u, rotKeys: new[] { (0, q90) }, scaleKeys: new[] { (0, new Vector3(-2f, 2f, 2f)) });
            bNeg.AddBoneFull(1, 0, "no_scale_child", 256u | 2u); // DontInheritScaling
            bNeg.AddPivots(Vector3.Zero, Vector3.Zero);

            var negInst = new MdxInstance(MdxDefinition.Parse("neg_no_scale.mdx", bNeg.Build()), seed: 1);
            negInst.Step(0.05f);
            vCount = 0; draws.Clear();
            negInst.Fill(in Wc3MdxTests.DefaultCam, 1f, ref verts, ref vCount, draws);
            Assert.AreEqual(6, vCount);
            // Unscaled 10u quad rotated 90 deg Z: (0, -10, 10) -> (+10, 0, +10), NOT 20u!
            Assert.AreEqual(10f, verts[0].Position.X, 1e-3f);
            Assert.AreEqual(0f, verts[0].Position.Y, 1e-3f);
            Assert.AreEqual(10f, verts[0].Position.Z, 1e-3f);
        }

        [Test]
        public void FilterModeNone_StaysOpaqueAboveZeroAlpha_HidesWhenZero_AndInverseTransposeNormals()
        {
            var b = new MdxBuilder();
            b.AddVers(800);
            b.AddSeqs(
                ("Stand", 0, 1000, false, Vector3.Zero, Vector3.Zero, 0f),
                ("Death", 2000, 3000, true, Vector3.Zero, Vector3.Zero, 0f));
            b.AddTexs((0, "Textures\\Solid.blp", MdxTextureFlags.None));
            b.AddSingleLayerMaterial(MdxFilterMode.None, MdxShadingFlags.None, 0, -1, 1f);
            b.AddQuadGeoset(0, 0, 10f, new Vector3(0.70710678f, 0.70710678f, 0f));
            // Static GEOA alpha = 0.4, KGAO key = 0 only in Death [2000..3000] -> Stand stays opaque, Death hides batch.
            b.AddGeosetAnim(0, 0.4f, 0, Vector3.One, alphaLineType: 1, alphaKeys: new[] { (2000, 0f, 0f, 0f) });
            b.AddBoneFull(0, -1, "scaled", 256u, scaleKeys: new[] { (0, new Vector3(4f, 1f, 1f)) });
            b.AddPivots(Vector3.Zero);

            var inst = new MdxInstance(MdxDefinition.Parse("none_opaque.mdx", b.Build()), seed: 1);
            inst.Step(0.1f);
            Wc3Vertex[] verts = null; int vCount = 0; var draws = new List<Wc3DrawCommand>();
            inst.Fill(in Wc3MdxTests.DefaultCam, 1f, ref verts, ref vCount, draws);
            Assert.AreEqual(1, draws.Count);
            Assert.AreEqual(MdxFilterMode.None, draws[0].FilterMode);
            Assert.IsTrue(draws[0].IsOpaque);
            Assert.AreEqual(0.4f, verts[0].Color.W, 1e-3f);

            // Non-uniform scale (4, 1, 1) inverse-transpose maps normal (1,1,0)/sqrt2 -> normalize(0.25, 1, 0).
            var expectedNrm = Vector3.Normalize(new Vector3(0.25f, 1f, 0f));
            Assert.AreEqual(expectedNrm.X, verts[0].Normal.X, 1e-3f);
            Assert.AreEqual(expectedNrm.Y, verts[0].Normal.Y, 1e-3f);

            // In Death, KGAO = 0.0 -> batch is skipped cleanly.
            inst.EndCap();
            inst.Step(0.05f);
            vCount = 0; draws.Clear();
            inst.Fill(in Wc3MdxTests.DefaultCam, 1f, ref verts, ref vCount, draws);
            Assert.AreEqual(0, draws.Count);
        }

        [Test]
        public void Pre2_StationaryXyQuadRetainsSpawnOrientation_BillboardLockPrecedence_AndSquadHemisphere()
        {
            var q90 = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI * 0.5f);
            // 1. Stationary non-ModelSpace XYQuad particle spawned at frame 0 (emitter rotated +90 deg Z -> +Y) keeps +Y even after emitter rotates to 0 deg.
            var bXy = new MdxBuilder();
            bXy.AddVers(800);
            bXy.AddSeqs(("Stand", 0, 2000, false, Vector3.Zero, Vector3.Zero, 0f));
            bXy.AddTexs((0, "Textures\\Ring.blp", MdxTextureFlags.None));
            bXy.AddBoneFull(0, -1, "rot", 256u, rotKeys: new[] { (0, q90), (500, Quaternion.Identity) });
            bXy.AddPre2Full(1, parentId: 0, flags: 4096u | 1048576u, lifeSpan: 2f, squirt: true, filterMode: 1, textureId: 0,
                speed: 0f, time: 0.5f, rows: 1, cols: 1, alphas: (255, 255, 255), scales: (10f, 10f, 10f),
                lifeUvAnim: (0, 0, 1), rateKeys: new[] { (0, 1f) });
            bXy.AddPivots(Vector3.Zero, Vector3.Zero);

            var xyInst = new MdxInstance(MdxDefinition.Parse("xy_stat.mdx", bXy.Build()), seed: 1);
            xyInst.Step(0.01f); // Frame 10 (~+90 deg Z) -> spawns particle facing ~+Y
            xyInst.Step(0.50f); // Frame 510 (emitter now Identity facing +X)
            Wc3Vertex[] verts = null; int vCount = 0; var draws = new List<Wc3DrawCommand>();
            xyInst.Fill(in Wc3MdxTests.DefaultCam, 1f, ref verts, ref vCount, draws);
            Assert.AreEqual(6, vCount);
            Vector3 qCenter = (verts[0].Position + verts[4].Position) * 0.5f;
            Vector3 qFront = (verts[0].Position + verts[1].Position) * 0.5f - qCenter;
            Assert.Greater(qFront.Y, 9.5f); // Still aligned with spawn +Y, did NOT spin to +X!

            // 2. Combined Billboarded | BillboardedLockY respects LockY precedence.
            var bLock = new MdxBuilder();
            bLock.AddVers(800);
            bLock.AddSeqs(("Stand", 0, 1000, false, Vector3.Zero, Vector3.Zero, 0f));
            bLock.AddTexs((0, "Textures\\Beam.blp", MdxTextureFlags.None));
            bLock.AddSingleLayerMaterial(MdxFilterMode.Additive, MdxShadingFlags.Unshaded, 0, -1, 1f);
            bLock.AddQuadGeoset(0, 0, 10f);
            bLock.AddBone(0, -1, "both_flags", 256u | 8u | 32u); // Billboarded | BillboardedLockY
            bLock.AddPivots(Vector3.Zero);

            var lockInst = new MdxInstance(MdxDefinition.Parse("bb_lock_prec.mdx", bLock.Build()), seed: 1);
            lockInst.Step(0.05f);
            var backCam = Wc3MdxTests.MakeCamera(new Vector3(-500f, 0f, 0f), Vector3.UnitX, -Vector3.UnitY, Vector3.UnitZ);
            vCount = 0; draws.Clear();
            lockInst.Fill(in backCam, 1f, ref verts, ref vCount, draws);
            Assert.AreEqual(-10f, verts[0].Position.Y, 1e-3f);
            Assert.AreEqual(-10f, verts[0].Position.Z, 1e-3f);

            // 3. Squad quaternion with negated antipodal right key & tangents interpolates smoothly along shortest arc.
            var bSq = new MdxBuilder();
            bSq.AddVers(800);
            bSq.AddSeqs(("Stand", 0, 1000, false, Vector3.Zero, Vector3.Zero, 0f));
            bSq.AddTexs((0, "Textures\\Glow.blp", MdxTextureFlags.None));
            bSq.AddSingleLayerMaterial(MdxFilterMode.Additive, MdxShadingFlags.Unshaded, 0, -1, 1f);
            bSq.AddQuadGeoset(0, 0, 10f);
            var qNeg90 = -q90; // Same rotation, opposite hemisphere
            bSq.AddBoneHermiteRot(0, -1, "squad", 256u,
                (0, Quaternion.Identity, Quaternion.Identity, -Quaternion.Identity),
                (1000, qNeg90, qNeg90, qNeg90));
            bSq.AddPivots(Vector3.Zero);

            var sqInst = new MdxInstance(MdxDefinition.Parse("squad_hemi.mdx", bSq.Build()), seed: 1);
            sqInst.Step(0.5f); // Midpoint should be +45 deg around Z -> normal (cos45, sin45, 0)
            vCount = 0; draws.Clear();
            sqInst.Fill(in Wc3MdxTests.DefaultCam, 1f, ref verts, ref vCount, draws);
            Assert.Greater(verts[0].Normal.X, 0.65f);
            Assert.Greater(verts[0].Normal.Y, 0.65f);

            // 4. Unsorted duplicate-frame step keyframes keep original order via stable sort.
            var bDup = new MdxBuilder();
            bDup.AddVers(800);
            bDup.AddSeqs(("Stand", 0, 1000, false, Vector3.Zero, Vector3.Zero, 0f));
            bDup.AddTexs((0, "Textures\\Glow.blp", MdxTextureFlags.None));
            bDup.AddSingleLayerMaterial(MdxFilterMode.Additive, MdxShadingFlags.Unshaded, 0, -1, 1f);
            bDup.AddQuadGeoset(0, 0, 10f);
            bDup.AddGeosetAnim(0, 1f, 0, Vector3.One, alphaLineType: 0,
                alphaKeys: new[] { (500, 0.2f, 0f, 0f), (500, 0.8f, 0f, 0f), (100, 0.1f, 0f, 0f) });
            bDup.AddBone(0, -1, "b0", 256u);
            bDup.AddPivots(Vector3.Zero);
            var dupInst = new MdxInstance(MdxDefinition.Parse("dup_keys.mdx", bDup.Build()), seed: 1);
            dupInst.Step(0.5f); // Frame 500 -> upper bound picks second 500-frame key (0.8f).
            vCount = 0; draws.Clear();
            dupInst.Fill(in Wc3MdxTests.DefaultCam, 1f, ref verts, ref vCount, draws);
            Assert.AreEqual(0.8f, verts[0].Color.W, 1e-3f);
        }

        [Test]
        public void UnifiedRibbon_SlidesSoleLiveSegment_BreaksMdxOnTeleportAndBreakRibbons_CommitsHead_AndModulatesAtZeroAlpha()
        {
            // 1. Sole committed segment + liveHead slides smoothly when crossing LifeSpan instead of popping out.
            var sole = new Wc3RibbonTrail("textures/ribbonblur1", lifeSpan: 0.20f, emissionRate: 1f, alpha: 0.6f);
            sole.Step(0.02f, Vector3.Zero, new Vector3(0f, 100f, 0f), emitting: true);
            // Move 3u (< 4u fastSwing threshold) so liveHead advances while segments.Count stays 1.
            sole.Step(0.10f, new Vector3(3f, 0f, 0f), new Vector3(3f, 100f, 0f), emitting: true);
            sole.Step(0.15f, new Vector3(3f, 0f, 0f), new Vector3(3f, 100f, 0f), emitting: false);
            Wc3Vertex[] verts = null; int vCount = 0; var draws = new List<Wc3DrawCommand>();
            sole.Fill(1f, ref verts, ref vCount, draws);
            Assert.Greater(vCount, 0);
            Assert.AreEqual(1f, verts[0].Uv.X, 1e-3f);
            Assert.AreEqual(0.6f, verts[0].Color.W, 1e-4f);
            Assert.Greater(verts[0].Position.X, 0f);
            Assert.Less(verts[0].Position.X, 3f);

            // 2. MDX RIBB slides expiring tail, commits leading head on EndCap, and breaks on >320u teleport and BreakRibbons().
            var b = new MdxBuilder();
            b.AddVers(800);
            b.AddSeqs(("Stand", 0, 2000, false, Vector3.Zero, Vector3.Zero, 0f));
            b.AddTexs((0, "Textures\\RibbonBlur1.blp", MdxTextureFlags.None));
            b.AddSingleLayerMaterial(MdxFilterMode.AddAlpha, MdxShadingFlags.Unshaded, 0, -1, 1f);
            b.AddRibb(0, 10f, 10f, 0.8f, Vector3.One, lifeSpan: 0.30f, emissionRate: 10, materialId: 0);
            b.AddPivots(Vector3.Zero);

            var inst = new MdxInstance(MdxDefinition.Parse("mdx_ribb_unified.mdx", b.Build()), seed: 1);
            inst.SetPosition(Vector3.Zero); inst.Step(0.05f);
            inst.SetPosition(new Vector3(60f, 0f, 0f)); inst.Step(0.05f); // liveHead at X=60 (accum 0.5 < 1 -> not committed yet)
            // Explicit BreakRibbons + 500u teleport must not bridge across the gap.
            inst.BreakRibbons();
            inst.SetPosition(new Vector3(560f, 0f, 0f)); inst.Step(0.05f);
            inst.SetPosition(new Vector3(620f, 0f, 0f)); inst.Step(0.10f);
            // Auto-teleport (>320u) without explicit BreakRibbons must also break cleanly.
            inst.SetPosition(new Vector3(1200f, 0f, 0f)); inst.Step(0.05f);
            inst.SetPosition(new Vector3(1260f, 0f, 0f)); inst.Step(0.05f);
            // EndCap commits leading head at X=1260 instead of snapping backward.
            inst.EndCap();
            inst.Step(0.05f);
            vCount = 0; draws.Clear();
            inst.Fill(in Wc3MdxTests.DefaultCam, 1f, ref verts, ref vCount, draws);
            Assert.Greater(vCount, 0);
            bool reached1260 = false;
            for (int q = 0; q + 5 < vCount; q += 6)
            {
                Assert.Less(Vector3.Distance(verts[q].Position, verts[q + 1].Position), 120f, $"MDX ribbon quad {q / 6} bridged a teleport.");
                if (verts[q + 1].Position.X >= 1259f) reached1260 = true;
            }
            Assert.IsTrue(reached1260, "EndCap must commit the leading live head instead of discarding it.");

            // 3. Modulate MDX RIBB renders even when static Alpha == 0.
            var bm = new MdxBuilder();
            bm.AddVers(800);
            bm.AddSeqs(("Stand", 0, 2000, false, Vector3.Zero, Vector3.Zero, 0f));
            bm.AddTexs((0, "Textures\\RibbonBlur1.blp", MdxTextureFlags.None));
            bm.AddSingleLayerMaterial(MdxFilterMode.Modulate, MdxShadingFlags.Unshaded, 0, -1, 1f);
            bm.AddRibb(0, 10f, 10f, 0f, Vector3.One, lifeSpan: 0.5f, emissionRate: 30, materialId: 0);
            bm.AddPivots(Vector3.Zero);

            var modInst = new MdxInstance(MdxDefinition.Parse("mdx_ribb_mod0.mdx", bm.Build()), seed: 2);
            modInst.SetPosition(Vector3.Zero); modInst.Step(0.05f);
            modInst.SetPosition(new Vector3(40f, 0f, 0f)); modInst.Step(0.05f);
            vCount = 0; draws.Clear();
            modInst.Fill(in Wc3MdxTests.DefaultCam, 1f, ref verts, ref vCount, draws);
            Assert.AreEqual(1, draws.Count);
            Assert.AreEqual(MdxFilterMode.Modulate, draws[0].FilterMode);
            Assert.AreEqual(1f, verts[0].Color.W, 1e-4f);
        }

        [Test]
        public void Wc3Spec_BillboardedLockX_Kp2vDontInterp_TailBillboarding_AndOpaqueFirstSortOrder()
        {
            // 1. BillboardedLockX (0x10): XZ-plane beam rotated +90 deg Z (North +Y) rotates around +X to face top-down camera (full 20u X span).
            var bLockX = new MdxBuilder();
            bLockX.AddVers(800);
            bLockX.AddSeqs(("Stand", 0, 1000, false, Vector3.Zero, Vector3.Zero, 0f));
            bLockX.AddTexs((0, "Textures\\Bolt.blp", MdxTextureFlags.None));
            bLockX.AddSingleLayerMaterial(MdxFilterMode.AddAlpha, MdxShadingFlags.Unshaded | MdxShadingFlags.TwoSided, 0, -1, 1f);
            bLockX.AddXzQuadGeoset(0, 0, halfLenX: 50f, halfHeightZ: 10f);
            bLockX.AddBone(0, -1, "lock_x", 256u | 16u); // Bone | BillboardedLockX
            bLockX.AddPivots(Vector3.Zero);

            var lockInst = new MdxInstance(MdxDefinition.Parse("lock_x.mdx", bLockX.Build()), seed: 1);
            var northCp = new ControlPoint { Position = Vector3.Zero, Forward = Vector3.UnitY, Left = -Vector3.UnitX, Up = Vector3.UnitZ };
            lockInst.SetTransform(in northCp);
            lockInst.Step(0.05f);
            // Pitched top-down camera looking North+Down: Forward = (0, +0.6, -0.8), Right = (+1, 0, 0), Up = (0, +0.8, +0.6).
            var topDownCam = Wc3MdxTests.MakeCamera(new Vector3(0f, -600f, 800f), new Vector3(0f, 0.6f, -0.8f), Vector3.UnitX, new Vector3(0f, 0.8f, 0.6f));
            Wc3Vertex[] verts = null; int vCount = 0; var draws = new List<Wc3DrawCommand>();
            lockInst.Fill(in topDownCam, 1f, ref verts, ref vCount, draws);
            Assert.AreEqual(6, vCount);
            float minX = float.MaxValue, maxX = float.MinValue;
            for (int i = 0; i < 6; i++)
            {
                if (verts[i].Position.X < minX) minX = verts[i].Position.X;
                if (verts[i].Position.X > maxX) maxX = verts[i].Position.X;
                Assert.AreEqual(1f, verts[i].Normal.Z, 1e-3f);
            }
            Assert.AreEqual(20f, maxX - minX, 1e-2f, "BillboardedLockX beam pointing North must rotate flat to face top-down camera");

            // 2. KP2V stored with LineType=Linear(1) (0->0, 100->1) is forced to DontInterp (0 particles before 100ms, active after 100ms)
            //    and XYQuad + EmitsTail still camera-billboards vertical +Z streaks around velocity.
            var bVis = new MdxBuilder();
            bVis.AddVers(800);
            bVis.AddSeqs(("Stand", 0, 1000, false, Vector3.Zero, Vector3.Zero, 0f));
            bVis.AddTexs((0, "Textures\\Spark.blp", MdxTextureFlags.None));
            bVis.AddPre2Full(0, parentId: -1, flags: 4096u | 1048576u, lifeSpan: 1f, squirt: false, filterMode: 1, textureId: 0,
                speed: 100f, time: 0.5f, rows: 1, cols: 1, alphas: (255, 255, 255), scales: (10f, 10f, 10f),
                lifeUvAnim: (0, 0, 1), rateKeys: null, headOrTail: 1, tailLength: 0.5f,
                visKeys: new[] { (0, 0f), (100, 1f) }, visLineType: 1, emissionRate: 100f);
            bVis.AddPivots(Vector3.Zero);

            var visInst = new MdxInstance(MdxDefinition.Parse("kp2v_step.mdx", bVis.Build()), seed: 3);
            visInst.Step(0.05f); // Frame 50ms < 100ms: step visibility must remain 0!
            Assert.AreEqual(0, visInst.LiveParticleCount, "KP2V must use DontInterp step evaluation");
            visInst.Step(0.07f); // Frame 120ms >= 100ms: emits vertical +Z tail particles
            Assert.Greater(visInst.LiveParticleCount, 0);
            vCount = 0; draws.Clear();
            visInst.Fill(in topDownCam, 1f, ref verts, ref vCount, draws);
            Assert.GreaterOrEqual(vCount, 6);
            // Vertical +Z tail viewed from pitched topDownCam (Forward=(0, 0.6, -0.8)) foreshortens by |Z x negCamForward| = 0.6 -> span 12f.
            Assert.AreEqual(12f, MathF.Abs(verts[0].Position.X - verts[2].Position.X), 1e-2f);
            Assert.Greater(MathF.Abs(verts[0].Position.Z - verts[1].Position.Z), 20f);

            // 3. Draw sorting (mdx-m3-viewer setupgroups.ts 934be23): Opaque precedes Translucent regardless of PriorityPlane;
            //    translucent draws sort by PriorityPlane, then Geosets by FilterMode before Emitters, while Emitters preserve authored order.
            var emitterAddAlphaLow = new Wc3DrawCommand { FilterMode = MdxFilterMode.AddAlpha, IsEmitter = true, PriorityPlane = -1 };
            var emitterAddAlpha = new Wc3DrawCommand { FilterMode = MdxFilterMode.AddAlpha, IsEmitter = true, PriorityPlane = 0 };
            var emitterBlend = new Wc3DrawCommand { FilterMode = MdxFilterMode.Blend, IsEmitter = true, PriorityPlane = 0 };
            var opaqueHighPrio = new Wc3DrawCommand { FilterMode = MdxFilterMode.None, IsEmitter = false, PriorityPlane = 5 };
            var geoAddAlpha = new Wc3DrawCommand { FilterMode = MdxFilterMode.AddAlpha, IsEmitter = false, PriorityPlane = 0 };
            var geoBlend = new Wc3DrawCommand { FilterMode = MdxFilterMode.Blend, IsEmitter = false, PriorityPlane = 0 };

            Assert.Less(Wc3DrawCommand.CompareSortOrder(in opaqueHighPrio, 4, in geoBlend, 0), 0);
            Assert.Less(Wc3DrawCommand.CompareSortOrder(in emitterAddAlphaLow, 3, in geoBlend, 0), 0);
            Assert.Less(Wc3DrawCommand.CompareSortOrder(in geoBlend, 1, in geoAddAlpha, 0), 0);
            Assert.Less(Wc3DrawCommand.CompareSortOrder(in geoAddAlpha, 2, in emitterBlend, 0), 0);
            Assert.Less(Wc3DrawCommand.CompareSortOrder(in emitterAddAlpha, 0, in emitterBlend, 1), 0);

            // 4. GLBS=[0] key > 0 (stampedemissiledeath) applies static keyframe instead of dropping to Identity.
            var bEdge = new MdxBuilder();
            bEdge.AddVers(800);
            bEdge.AddSeqs(("Birth", 0, 2000, true, Vector3.Zero, Vector3.Zero, 0f));
            bEdge.AddGlbs(0);
            bEdge.AddTexs((0, "Textures\\Spark.blp", MdxTextureFlags.None));
            var qFlipY = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI);
            bEdge.AddBoneFull(0, -1, "glbs_flip", 256u, rotKeys: new[] { (187200, qFlipY) }, rotGlobalSeqId: 0);
            bEdge.AddPre2Full(1, parentId: 0, flags: 4096u, lifeSpan: 2f, squirt: true, filterMode: 1, textureId: 0,
                speed: 100f, time: 0.5f, rows: 1, cols: 1, alphas: (255, 255, 255), scales: (2f, 2f, 2f),
                lifeUvAnim: (0, 0, 1), rateKeys: new[] { (0, -25f), (33, 35f), (100, -25f) });
            bEdge.AddPivots(Vector3.Zero, Vector3.Zero);

            var edgeInst = new MdxInstance(MdxDefinition.Parse("glbs0_squirt.mdx", bEdge.Build()), seed: 2);
            edgeInst.Step(0.05f); // Negative 3ds Max off-key (-25) is ignored; (33, +35) spawns full 35 particles.
            Assert.AreEqual(35, edgeInst.LiveParticleCount);
            edgeInst.Step(0.50f); // Advances particles along flipped -Z (-50u) instead of unflipped +Z.
            vCount = 0; draws.Clear();
            edgeInst.Fill(in topDownCam, 1f, ref verts, ref vCount, draws);
            Assert.Less(verts[0].Position.Z, -40f, "GLBS=[0] KGRT at frame 187200 must apply static 180 deg Y flip");

            // 5. LockX parent (det < 0) with DontInheritScaling child preserves pure SO(3) rotation without 180 deg Y flip,
            //    and SetCamera seeds billboard orientation before Frame-0 Step().
            var bLxChild = new MdxBuilder();
            bLxChild.AddVers(800);
            bLxChild.AddSeqs(("Stand", 0, 1000, false, Vector3.Zero, Vector3.Zero, 0f));
            bLxChild.AddTexs((0, "Textures\\Bolt.blp", MdxTextureFlags.None));
            bLxChild.AddSingleLayerMaterial(MdxFilterMode.Additive, MdxShadingFlags.Unshaded, 0, -1, 1f);
            bLxChild.AddQuadGeoset(0, 1, 10f);
            bLxChild.AddBoneFull(0, -1, "lx_parent", 256u | 16u, scaleKeys: new[] { (0, new Vector3(3f, 3f, 3f)) });
            bLxChild.AddBoneFull(1, 0, "no_scale_child", 256u | 2u); // DontInheritScaling
            bLxChild.AddBoneFull(2, -1, "bb_lock_z", 256u | 64u);    // BillboardedLockZ (+X rotates toward negCamForward)
            bLxChild.AddPre2Full(3, parentId: 2, flags: 4096u, lifeSpan: 2f, squirt: true, filterMode: 1, textureId: 0,
                speed: 0f, time: 0.5f, rows: 1, cols: 1, alphas: (255, 255, 255), scales: (2f, 2f, 2f),
                lifeUvAnim: (0, 0, 1), rateKeys: new[] { (0, 1f) });
            bLxChild.AddPivots(Vector3.Zero, Vector3.Zero, Vector3.Zero, new Vector3(100f, 0f, 0f));

            var lxChildInst = new MdxInstance(MdxDefinition.Parse("lx_child_seed.mdx", bLxChild.Build()), seed: 4);
            // Camera at (0, +500, 0) looking -Y => negCamForward = +Y, so LockZ rotates PRE2 pivot (100, 0, 0) to (0, +100, 0) BEFORE Frame-0 Step!
            var northLookCam = Wc3MdxTests.MakeCamera(new Vector3(0f, 500f, 0f), -Vector3.UnitY, -Vector3.UnitX, Vector3.UnitZ);
            lxChildInst.SetCamera(in northLookCam);
            lxChildInst.Step(0.05f);
            vCount = 0; draws.Clear();
            lxChildInst.Fill(in northLookCam, 1f, ref verts, ref vCount, draws);
            // Geoset (first 6 verts): LockX at +Y camera has angle +0 deg around +X; DontInheritScaling keeps unscaled +10f X=0 normal +X (NOT flipped -X!).
            Assert.AreEqual(1f, verts[0].Normal.X, 1e-3f);
            Assert.AreEqual(10f, MathF.Abs(verts[0].Position.Y), 1e-3f);
            // Seeded Frame-0 PRE2 particle (verts[6..11]) spawned at (0, +100, 0) instead of un-billboarded (100, 0, 0).
            Vector3 pSeedCenter = (verts[6].Position + verts[10].Position) * 0.5f;
            Assert.AreEqual(0f, pSeedCenter.X, 1e-2f);
            Assert.AreEqual(100f, pSeedCenter.Y, 1e-2f);
        }

        [Test]
        public void Pre2_HeadQuadIgnoresInstanceAndBoneScale_WhileUnitScaleAndTailWidthScale()
        {
            var b = new MdxBuilder();
            b.AddVers(800);
            b.AddSeqs(("Stand", 0, 1000, false, Vector3.Zero, Vector3.Zero, 0f));
            b.AddTexs((0, "Textures\\Smoke.blp", MdxTextureFlags.None));
            var rot90Y = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI * 0.5f);
            b.AddBoneFull(0, -1, "scaled_bone", 256u, rotKeys: new[] { (0, rot90Y) }, scaleKeys: new[] { (0, new Vector3(3f, 3f, 3f)) });
            // Emitter 0: Both Head + Tail (non-ModelSpace) under 3x bone + 4x instance Scale, with UnitScale = 0.65f.
            b.AddPre2Full(1, parentId: 0, flags: 4096u, lifeSpan: 1f, squirt: true, filterMode: 0, textureId: 0,
                speed: 100f, time: 0.5f, rows: 1, cols: 1, alphas: (255, 255, 255), scales: (10f, 10f, 10f),
                lifeUvAnim: (0, 0, 1), rateKeys: new[] { (0, 1f) }, headOrTail: 2, tailLength: 0.5f);
            // Emitter 1: ModelSpace | XYQuad Head under rotated 3x bone + 4x instance Scale.
            b.AddPre2Full(2, parentId: 0, flags: 4096u | 0x80000u | 0x100000u, lifeSpan: 1f, squirt: true, filterMode: 0, textureId: 0,
                speed: 0f, time: 0.5f, rows: 1, cols: 1, alphas: (255, 255, 255), scales: (20f, 20f, 20f),
                lifeUvAnim: (0, 0, 1), rateKeys: new[] { (0, 1f) }, headOrTail: 0);
            b.AddPivots(Vector3.Zero, Vector3.Zero, Vector3.Zero);

            var inst = new MdxInstance(MdxDefinition.Parse("pre2_head_unscaled.mdx", b.Build()), seed: 1)
            {
                UnitScale = 0.65f,
                Scale = 4f,
            };
            inst.Step(0.01f);

            var cam = Wc3MdxTests.MakeCamera(new Vector3(0f, -500f, 0f), Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ);
            Wc3Vertex[] verts = null; int vCount = 0; var draws = new List<Wc3DrawCommand>();
            inst.Fill(in cam, 1f, ref verts, ref vCount, draws);
            Assert.AreEqual(18, vCount); // 6 tail + 6 billboard head + 6 modelSpace XYQuad head

            // Emitter 0 (HeadOrTail=Both) spawns Head (verts[0..5]) then Tail (verts[6..11]); Emitter 1 spawns ModelSpace XYQuad Head (verts[12..17]).
            // Billboard HEAD quad (verts[0..5]) ignores 3x bone and 4x Scale -> half-width = 10 * 0.65 = 6.5 -> full width = 13 along X and Z.
            Assert.AreEqual(13f, MathF.Abs(verts[0].Position.X - verts[1].Position.X), 1e-2f);
            Assert.AreEqual(13f, MathF.Abs(verts[0].Position.Z - verts[2].Position.Z), 1e-2f);
            // Tail width scales by node.worldScale.X = 3x bone * 4x Scale * 0.65 UnitScale = 7.8 => half-width = 78 -> full width = 156 along Z,
            // matching tail length 100 * 7.8 * 0.5 = 390 along X (preserving length-to-width aspect ratio under SetUnitScale).
            Assert.AreEqual(156f, MathF.Abs(verts[6].Position.Z - verts[8].Position.Z), 1e-2f);
            Assert.AreEqual(390f, MathF.Abs(verts[6].Position.X - verts[7].Position.X), 1e-1f);
            // ModelSpace XYQuad HEAD (verts[12..17]) keeps 90 deg Y bone rotation (YZ plane, X == 0) with unscaled half-width 20 * 0.65 = 13 -> full span 26.
            Assert.AreEqual(0f, verts[12].Position.X, 1e-3f);
            Assert.AreEqual(26f, MathF.Abs(verts[12].Position.Y - verts[13].Position.Y), 1e-2f);
            Assert.AreEqual(26f, MathF.Abs(verts[12].Position.Z - verts[14].Position.Z), 1e-2f);

            // At 30 deg angle between view ray (+X * cos30 + +Y * sin30) and +X tail, cross(negCamForward, tailDir) foreshortens tail width by sin(30 deg) = 0.5 -> 78.
            float c30 = MathF.Sqrt(3f) * 0.5f;
            var obliqueCam = Wc3MdxTests.MakeCamera(new Vector3(-500f * c30, -250f, 0f), new Vector3(c30, 0.5f, 0f), new Vector3(0.5f, -c30, 0f), Vector3.UnitZ);
            vCount = 0; draws.Clear();
            inst.Fill(in obliqueCam, 1f, ref verts, ref vCount, draws);
            Assert.AreEqual(78f, MathF.Abs(verts[6].Position.Z - verts[8].Position.Z), 1e-2f);

            // ModelSpace gravity integrates in unscaled local space and scales once via emitterMat (matching world-space gravity under 3x bone + 2x Scale + 0.65 UnitScale).
            var bGrav = new MdxBuilder();
            bGrav.AddVers(800);
            bGrav.AddSeqs(("Stand", 0, 2000, false, Vector3.Zero, Vector3.Zero, 0f));
            bGrav.AddTexs((0, "Textures\\Smoke.blp", MdxTextureFlags.None));
            bGrav.AddBoneFull(0, -1, "scaled_z", 256u, scaleKeys: new[] { (0, new Vector3(3f, 3f, 3f)) });
            bGrav.AddPre2Full(1, parentId: 0, flags: 4096u | 0x80000u, lifeSpan: 2f, squirt: true, filterMode: 0, textureId: 0,
                speed: 0f, time: 0.5f, rows: 1, cols: 1, alphas: (255, 255, 255), scales: (1f, 1f, 1f),
                lifeUvAnim: (0, 0, 1), rateKeys: new[] { (0, 1f) }, gravity: 100f);
            bGrav.AddPre2Full(2, parentId: 0, flags: 4096u, lifeSpan: 2f, squirt: true, filterMode: 0, textureId: 0,
                speed: 0f, time: 0.5f, rows: 1, cols: 1, alphas: (255, 255, 255), scales: (1f, 1f, 1f),
                lifeUvAnim: (0, 0, 1), rateKeys: new[] { (0, 1f) }, gravity: 100f);
            bGrav.AddPivots(Vector3.Zero, Vector3.Zero, Vector3.Zero);

            var gravInst = new MdxInstance(MdxDefinition.Parse("pre2_ms_grav.mdx", bGrav.Build()), seed: 2)
            {
                UnitScale = 0.65f,
                Scale = 2f,
            };
            gravInst.Step(0.01f); // Spawn both particles at origin
            gravInst.Step(0.50f); // Drop under g=100 * worldScaleZ(3 * 2 * 0.65 = 3.9) -> Z = -97.5
            vCount = 0; draws.Clear();
            gravInst.Fill(in cam, 1f, ref verts, ref vCount, draws);
            Assert.AreEqual(12, vCount);
            float msCenterZ = (verts[0].Position.Z + verts[4].Position.Z) * 0.5f;
            float wsCenterZ = (verts[6].Position.Z + verts[10].Position.Z) * 0.5f;
            Assert.AreEqual(-97.5f, msCenterZ, 1e-2f);
            Assert.AreEqual(wsCenterZ, msCenterZ, 1e-2f);
        }

        [Test]
        public void BirthOnlyWithDeath_HoldsEndFrameAliveAndKeepsRibbonEmittingUntilEndCap()
        {
            // Mirrors WC3 projectile models like TX_paomo1.mdx: non-looping Birth [0..1000] + Death [1000..2000], no Stand.
            var b = new MdxBuilder();
            b.AddVers(800);
            b.AddSeqs(
                ("Birth", 0, 1000, true, Vector3.Zero, Vector3.Zero, 0f),
                ("Death", 1000, 2000, true, Vector3.Zero, Vector3.Zero, 0f));
            b.AddTexs((0, "Textures\\RibbonBlur1.blp", MdxTextureFlags.None));
            b.AddSingleLayerMaterial(MdxFilterMode.Additive, MdxShadingFlags.Unshaded, 0, -1, 1f);
            b.AddRibb(0, 45f, 45f, 1f, Vector3.One, lifeSpan: 0.6f, emissionRate: 30, materialId: 0);
            b.AddPivots(Vector3.Zero);

            var inst = new MdxInstance(MdxDefinition.Parse("birth_only_proj.mdx", b.Build()), seed: 1);
            // Move continuously past Birth's 1.0 s end frame (out to 1.8 s, X = 1800).
            for (int i = 0; i < 36; i++)
            {
                inst.SetPosition(new Vector3(i * 50f, 0f, 0f));
                inst.Step(0.05f);
            }
            Assert.IsFalse(inst.IsFinished);

            Wc3Vertex[] verts = null; int vCount = 0; var draws = new List<Wc3DrawCommand>();
            inst.Fill(in Wc3MdxTests.DefaultCam, 1f, ref verts, ref vCount, draws);
            Assert.Greater(vCount, 0, "Ribbon must still be emitting after Birth end frame while held for Death.");
            float maxX = float.MinValue;
            for (int i = 0; i < vCount; i++)
                if (verts[i].Position.X > maxX) maxX = verts[i].Position.X;
            Assert.GreaterOrEqual(maxX, 1749f, "Ribbon head must stay attached to projectile past Birth end frame.");

            inst.EndCap();
            Assert.AreEqual("Death", inst.ActiveSequenceName);
            for (int i = 0; i < 40; i++) inst.Step(0.05f);
            Assert.IsTrue(inst.IsFinished, "Effect must finish cleanly after EndCap plays Death and ribbon expires.");
        }
    }
}
