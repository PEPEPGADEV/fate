using System.Collections.Generic;
using System.Numerics;
using Fbt.Vfx;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    /// <summary>The renderer side of the VRF port: sheet timeline, gradients, card records, sorting.</summary>
    public class RendererTests
    {
        static ParticleSystem Make(string body) =>
            new ParticleSystem(new ParticleSystemDefinition("test", "{ m_nBehaviorVersion = 12 " + body + " }", null), 1);

        static RenderContext Context(Vector3 camera) => new RenderContext
        {
            Camera = new RenderView { Location = camera, Forward = -Vector3.UnitZ, Right = Vector3.UnitX, Up = Vector3.UnitY, ProjectionM22 = 1f, WindowSize = new Vector2(1920f, 1080f) },
        };

        [Test]
        public void SheetCache_ResamplesTwoFramesIntoBlendAndTiles()
        {
            var sheet = SpriteSheet.Parse("sequence 0 0 1\nframe 0.5 0 0 0.5 1 0 0 0.5 1\nframe 0.5 0.5 0 1 1 0.5 0 1 1\n");
            var cache = new SheetCache();
            var (first, count) = cache.GetRows(sheet);
            Assert.That((first, count), Is.EqualTo((0, 1)));
            Assert.That(cache.GetRows(sheet), Is.EqualTo((0, 1)), "rows are kept on later lookups");
            ushort Texel(int row, int column, int channel) => cache.Texels[(row * SheetCache.Columns + column) * 4 + channel];
            // Pair 0: frame A = 0 starting, blend 0; length 1 s = 16 sixteenths; not clamped.
            Assert.That(Texel(0, 0, 0), Is.EqualTo(0));
            Assert.That(Texel(0, 0, 1), Is.EqualTo(16));
            Assert.That(Texel(0, 0, 2), Is.EqualTo(0));
            // Pair 64 (sample 256): a quarter through, halfway across frame 0 toward frame 1.
            Assert.That(Texel(0, 128, 0) / 65535f, Is.EqualTo(0.5f).Within(1e-3f));
            // Frame A's tile (row 1) is the left half, frame B's (row 2) the right half.
            Assert.That(Texel(1, 128, 2) / 65535f, Is.EqualTo(0.5f).Within(1e-3f));
            Assert.That(Texel(2, 128, 0) / 65535f, Is.EqualTo(0.5f).Within(1e-3f));
            // Past the last frame a looping sequence blends back to the first.
            Assert.That(Texel(0, 2 * 192, 0) / 65535f, Is.EqualTo(0.5f).Within(1e-3f));
        }

        [Test]
        public void SpriteSheet_LooksSequencesUpByTheirNumber()
        {
            var sheet = SpriteSheet.Parse("sequence 3 1 1\nframe 1 0 0 1 1 0 0 1 1\nsequence -1 1 1\nframe 1 0 0 1 1 0 0 1 1\n");
            Assert.That(sheet.GetSequenceIndex(3), Is.EqualTo(0));
            Assert.That(sheet.GetSequenceIndex(0), Is.EqualTo(-1));
            Assert.That(sheet.SequenceIdCount, Is.EqualTo(4));
        }

        [Test]
        public void Gradient_InterpolatesAndTruncatesStops()
        {
            var texels = TextureLayer.GradientTexels(new List<(float, Vector3)> { (1f, new Vector3(255f, 0f, 0f)), (0f, new Vector3(0f, 0f, 255f)) });
            Assert.That(texels[0], Is.EqualTo(0));
            Assert.That(texels[2], Is.EqualTo(255));
            // Texel 32 samples 0.5: (255 - 0) * 0.5 truncated.
            Assert.That(texels[32 * 4], Is.EqualTo(127));
            Assert.That(texels[32 * 4 + 3], Is.EqualTo(255));
        }

        const string Three = @"m_flConstantLifespan = 10
            m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 3 } ]
            m_Renderers = [ { _class = ""C_OP_RenderSprites"" m_vecColorScale = [ 0.5, 1.0, 1.0 ] m_vecTexturesInput = [ { m_hTexture = ""materials/t.vtex"" } ] } ]";

        [Test]
        public void Sprites_SortFarthestFirstAndScaleColourInBytes()
        {
            var s = Make(Three);
            s.Step(1f / 60f);
            var pos = s.Particles.Vectors(Field.Position);
            pos[0] = new Vector3(0f, 0f, 0f); pos[1] = new Vector3(0f, 0f, -500f); pos[2] = new Vector3(0f, 0f, 100f);
            var cards = new List<CardInstance>();
            ((RenderSprites)s.Definition.Renderers[0]).Fill(s, Context(new Vector3(0f, 0f, 1000f)), cards);
            Assert.That(cards.ConvertAll(c => c.Position.Z), Is.EqualTo(new[] { -500f, 0f, 100f }));
            Assert.That(cards[0].Color.X, Is.EqualTo(0.5f).Within(1e-6f));
            Assert.That(cards[0].RotationRadius.W, Is.EqualTo(5f));
        }

        [Test]
        public void Sprites_WithoutSystemSort_DrawNewestFirst()
        {
            var s = Make("m_bShouldSort = false " + Three);
            s.Step(1f / 60f);
            var pos = s.Particles.Vectors(Field.Position);
            pos[0] = new Vector3(0f, 0f, 0f); pos[1] = new Vector3(0f, 0f, -500f); pos[2] = new Vector3(0f, 0f, 100f);
            var cards = new List<CardInstance>();
            ((RenderSprites)s.Definition.Renderers[0]).Fill(s, Context(new Vector3(0f, 0f, 1000f)), cards);
            Assert.That(cards.ConvertAll(c => c.Position.Z), Is.EqualTo(new[] { 100f, -500f, 0f }));
        }

        [Test]
        public void Mod2xRenderer_ReadsItsBaseTextureAsStored()
        {
            var s = Make(@"m_Renderers = [ { _class = ""C_OP_RenderSprites"" m_nOutputBlendMode = ""PARTICLE_OUTPUT_BLEND_MODE_MOD2X""
                m_vecTexturesInput = [ { m_hTexture = ""materials/a.vtex"" }, { m_hTexture = ""materials/b.vtex"" m_nTextureBlendMode = ""SPRITECARD_TEXTURE_BLEND_MOD2X"" } ] } ]");
            var r = (SpriteCard)s.Definition.Renderers[0];
            var u = new SpritecardUniforms();
            r.Uniforms(s, Context(Vector3.Zero), u);
            Assert.That(u.uLayerCount, Is.EqualTo(2));
            Assert.That(u.uLayerRaw[0], Is.True);
            Assert.That(u.uLayerRaw[1], Is.False);
            Assert.That(u.uLayerBlendMode[1], Is.EqualTo((int)ParticleTextureLayerBlendType.SPRITECARD_TEXTURE_BLEND_MOD2X));
            Assert.That(u.BlendMode, Is.EqualTo(ParticleBlendMode.PARTICLE_OUTPUT_BLEND_MODE_MOD2X));
        }

        sealed class FakeModel : IParticleModel
        {
            // Rendering tests use no model-bound particle geometry.
            public ParticleModelGeometry Geometry => new ParticleModelGeometry();
            public bool Looping = true;
            public IReadOnlyList<string> Sequences { get; } = new[] { "idle", "run" };
            public bool IsLooping(int sequence) => Looping;
            public float CycleFrames(int sequence) => 30f;
            public float CycleDuration(int sequence) => 1f;
            public bool CanAnimate => true;
            public bool IsTranslucent => false;
            public Vector3 BoundsCenter => Vector3.Zero;
            public IReadOnlyList<string> MaterialGroups { get; } = new[] { "default" };
            public int MeshGroupCount => 1;
            public ulong DefaultMeshGroupMask => 1;
            public IReadOnlyList<int[]> BodyGroups { get; } = new int[0][];
            /// <summary>Every attachment sits here in model space, axes as the model's.</summary>
            public Vector3? AttachmentAt;
            public bool TryAttachment(string name, int sequence, float time, out Matrix4x4 modelSpace)
            {
                modelSpace = Matrix4x4.CreateTranslation(AttachmentAt ?? Vector3.Zero);
                return AttachmentAt.HasValue;
            }
        }

        [Test]
        public void SetControlPointsToModelParticles_Attachment_SetInTheStep_SoChildrenPreSimulateOnIt()
        {
            // ikki_e_main: the sword trail child pre-simulates on CP0, which the parent binds to the
            // model's attach_sword1. No particle of it may start where the effect was spawned.
            var child = new ParticleSystemDefinition("child.vpcf", @"{ m_flPreSimulationTime = 0.35 m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_ContinuousEmitter"" m_flEmitRate = 15 } ]
                m_Initializers = [ { _class = ""C_INIT_CreateWithinSphereTransform"" } ] }", null);
            var parent = new ParticleSystemDefinition("parent.vpcf", @"{ m_flConstantLifespan = 10 m_flConstantRadius = 2
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
                m_Initializers = [ { _class = ""C_INIT_CreateWithinSphereTransform"" } ]
                m_Operators = [ { _class = ""C_OP_SetControlPointsToModelParticles"" m_bAttachment = true m_AttachmentName = ""attach_sword1"" } ]
                m_Renderers = [ { _class = ""C_OP_RenderModels"" m_bIgnoreNormal = true
                    m_modelInput = { m_nType = ""PM_TYPE_CONTROL_POINT"" m_nControlPoint = 0 } } ]
                m_Children = [ { m_ChildRef = ""child.vpcf"" } ] }", p => child);
            var s = new ParticleSystem(parent, 1);
            var cp = ControlPoint.At(new Vector3(100f, 0f, 0f));
            cp.Model = new FakeModel { AttachmentAt = new Vector3(0f, 0f, 30f) };
            s.SetControlPoint(0, cp);
            s.Step(1f / 60f);

            // Model space scaled by the radius (2), moved to the particle.
            var expected = new Vector3(100f, 0f, 60f);
            Assert.That(Vector3.Distance(s.ControlPoint(0).Position, expected), Is.LessThan(0.01f));
            var c = s.Children[0];
            Assert.That(c.Particles.Count, Is.GreaterThan(0));
            var pos = c.Particles.Vectors(Field.Position);
            for (int i = 0; i < c.Particles.Count; i++)
                Assert.That(Vector3.Distance(pos[i], expected), Is.LessThan(0.01f), "particle " + i + " at " + pos[i]);
        }

        static List<ModelInstance> Models(ParticleSystem s)
        {
            var into = new List<ModelInstance>();
            ((RenderModels)s.Definition.Renderers[0]).Fill(s, Context(Vector3.Zero), into);
            return into;
        }

        const string OneParticle = @"m_flConstantLifespan = 10 m_flConstantRadius = 2.0 m_ConstantColor = [ 255, 128, 0, 128 ]
            m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
            m_Initializers = [ { _class = ""C_INIT_CreateWithinSphereTransform"" } ]";

        [Test]
        public void RenderModels_ControlPointModel_PlacedScaledAndTintedByParticle()
        {
            var s = Make(OneParticle + @" m_Renderers = [ { _class = ""C_OP_RenderModels"" m_bIgnoreNormal = true
                m_modelInput = { m_nType = ""PM_TYPE_CONTROL_POINT"" m_nControlPoint = 0 } } ]");
            var model = new FakeModel();
            var cp = ControlPoint.At(new Vector3(100f, 0f, 0f));
            cp.Model = model;
            s.SetControlPoint(0, cp);
            s.Step(1f / 60f);

            var m = Models(s);
            Assert.That(m.Count, Is.EqualTo(1));
            Assert.That(m[0].Model, Is.SameAs(model));
            Assert.That(m[0].Transform.Translation.X, Is.EqualTo(100f).Within(0.01f));
            Assert.That(Vector3.TransformNormal(Vector3.UnitX, m[0].Transform).Length(), Is.EqualTo(2f).Within(1e-4f), "radius scales the model");
            Assert.That(m[0].Tint.X, Is.EqualTo(1f).Within(0.01f));
            Assert.That(m[0].Tint.Y, Is.EqualTo(128f / 255f).Within(0.01f));
            Assert.That(m[0].Alpha, Is.EqualTo(128f / 255f).Within(0.01f));
            Assert.That(m[0].Sequence, Is.EqualTo(-1), "not animated: rest pose");
        }

        [Test]
        public void RenderModels_ManualSelection_MissingModelDrawsNothing()
        {
            string body(int pick) => OneParticle + @" m_Renderers = [ { _class = ""C_OP_RenderModels""
                m_ModelList = [ { m_model = resource:""models/a.vmdl"" }, { m_model = resource:""models/missing.vmdl"" } ]
                m_flManualModelSelection = " + pick + " } ]";
            var model = new FakeModel();
            foreach (var (pick, expected) in new[] { (0, 1), (1, 0) })
            {
                var s = Make(body(pick));
                s.Definition.ResolveModels(path => path == "models/a.vmdl" ? model : null);
                s.Step(1f / 60f);
                Assert.That(Models(s).Count, Is.EqualTo(expected), $"selection {pick}");
            }
        }

        [Test]
        public void RenderModels_AnimatedPose_LoopsOrHoldsByAge()
        {
            foreach (var (looping, expected) in new[] { (true, 0.5f), (false, 1f) })
            {
                var s = Make(OneParticle + @" m_Renderers = [ { _class = ""C_OP_RenderModels"" m_bAnimated = true
                    m_ModelList = [ { m_model = resource:""models/a.vmdl"" } ] } ]");
                var model = new FakeModel { Looping = looping };
                s.Definition.ResolveModels(_ => model);
                for (int f = 0; f < 90; f++) s.Step(1f / 60f);
                var m = Models(s);
                Assert.That(m[0].Sequence, Is.EqualTo(0));
                Assert.That(m[0].Time, Is.EqualTo(expected).Within(0.03f), looping ? "1.5 cycles loop to half" : "a held sequence stops at its end");
            }
        }

        [Test]
        public void RenderRopes_SkipsInvisibleAndZeroRadiusSegmentsPreservingArcV()
        {
            var s = Make(@"m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 4 } ]
                m_Renderers = [ { _class = ""C_OP_RenderRopes"" m_nMinTesselation = 1 m_nMaxTesselation = 1 m_flTextureVWorldSize = 50
                    m_vecTexturesInput = [ { m_hTexture = ""materials/t.vtex"" } ] } ]");
            s.Step(1f / 60f);
            var pos = s.Particles.Vectors(Field.Position);
            var alpha = s.Particles.Floats(Field.Alpha);
            for (int i = 0; i < 4; i++) pos[i] = new Vector3(i * 100f, 0f, 0f);
            // Walk order is newest-first unless reversed? Default reverse=false walks 0 -> 1 -> 2 -> 3:
            // segment 0..1 has alpha 0 on both ends (skipped, arc advances 100), segment 1..2 transitions 0->1 (kept), segment 2..3 is 1->1 (kept).
            alpha[0] = 0f; alpha[1] = 0f; alpha[2] = 1f; alpha[3] = 1f;
            var rope = (RenderRopes)s.Definition.Renderers[0];
            var verts = new List<RopeVertex>();
            rope.Fill(s, Context(new Vector3(150f, 0f, 1000f)), verts);
            Assert.That(verts.Count, Is.EqualTo(8), "only the 2 visible segments emit quads");
            Assert.That(verts[0].CornerV.Z, Is.EqualTo(100f).Within(0.01f), "first visible segment starts at arc=100");
            Assert.That(verts[5].CornerV.Z, Is.EqualTo(300f).Within(0.01f), "last visible segment ends at arc=300");

            var radii = s.Particles.Floats(Field.Radius);
            for (int i = 0; i < 4; i++) radii[i] = 0f;
            rope.Fill(s, Context(new Vector3(150f, 0f, 1000f)), verts);
            Assert.That(verts.Count, Is.EqualTo(0), "zero-radius endcap segments emit nothing");
        }

        [Test]
        public void UsesControlPointModel_ReflectsTreeFunctions()
        {
            var plain = Make(@"m_Renderers = [ { _class = ""C_OP_RenderRopes"" } ]");
            Assert.That(plain.Definition.UsesControlPointModel, Is.False);
            var onModel = Make(@"m_Initializers = [ { _class = ""C_INIT_CreateOnModel"" } ]");
            Assert.That(onModel.Definition.UsesControlPointModel, Is.True);
        }

        [Test]
        public void RenderRopes_TryShareGeometry_MatchesOnlyIdenticalVertexSettings()
        {
            var s = Make(@"m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 3 } ]
                m_Renderers = [
                    { _class = ""C_OP_RenderRopes"" m_flRadiusScale = 1.5 m_flTextureVWorldSize = 500 m_vecTexturesInput = [ { m_hTexture = ""materials/a.vtex"" } ] },
                    { _class = ""C_OP_RenderRopes"" m_flRadiusScale = 1.5 m_flTextureVWorldSize = 500 m_vecTexturesInput = [ { m_hTexture = ""materials/b.vtex"" m_TextureControls = { m_flFinalTextureOffsetU = 0.5 } } ] },
                    { _class = ""C_OP_RenderRopes"" m_flRadiusScale = 1.0 m_flTextureVWorldSize = 500 m_vecTexturesInput = [ { m_hTexture = ""materials/c.vtex"" } ] }
                ]");
            s.Step(1f / 60f);
            var pos = s.Particles.Vectors(Field.Position);
            for (int i = 0; i < 3; i++) pos[i] = new Vector3(i * 50f, 0f, 0f);
            var ctx = Context(new Vector3(50f, 0f, 500f));
            var r0 = (RenderRopes)s.Definition.Renderers[0];
            var r1 = (RenderRopes)s.Definition.Renderers[1];
            var r2 = (RenderRopes)s.Definition.Renderers[2];
            var verts = new List<RopeVertex>();
            r0.Fill(s, ctx, verts);
            Assert.That(r1.TryShareGeometry(r0, s, ctx), Is.True, "same geometry with different shader texture/UV uniform shares slice");
            Assert.That(r2.TryShareGeometry(r0, s, ctx), Is.False, "different radius scale must not share slice");
        }

        [Test]
        public void UpdateDynamicUniforms_MatchesFullUniforms_AcrossDynamicRendererFlags()
        {
            var s = Make(@"m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 3 } ]
                m_Renderers = [
                    { _class = ""C_OP_RenderSprites""
                        m_flOverbrightFactor = { m_nType = ""PF_TYPE_COLLECTION_AGE"" m_nMapType = ""PF_MAP_TYPE_MULT"" m_flMultFactor = 2.5 }
                        m_flMaxSize = { m_nType = ""PF_TYPE_COLLECTION_AGE"" m_nMapType = ""PF_MAP_TYPE_MULT"" m_flMultFactor = 100.0 }
                        m_flCenterXOffset = { m_nType = ""PF_TYPE_COLLECTION_AGE"" }
                        m_vecTexturesInput = [ { m_hTexture = ""materials/a.vtex""
                            m_TextureControls = {
                                m_flFinalTextureOffsetU = { m_nType = ""PF_TYPE_COLLECTION_AGE"" m_nMapType = ""PF_MAP_TYPE_MULT"" m_flMultFactor = -0.75 }
                                m_flFinalTextureUVRotation = { m_nType = ""PF_TYPE_COLLECTION_AGE"" m_nMapType = ""PF_MAP_TYPE_MULT"" m_flMultFactor = 30.0 }
                            } } ] },
                    { _class = ""C_OP_RenderRopes""
                        m_flTextureVWorldSize = { m_nType = ""PF_TYPE_COLLECTION_AGE"" m_nMapType = ""PF_MAP_TYPE_MULT"" m_flMultFactor = 50.0 }
                        m_vecTexturesInput = [ { m_hTexture = ""materials/b.vtex"" } ] }
                ]");
            s.Step(0.1f);
            var pos = s.Particles.Vectors(Field.Position);
            for (int i = 0; i < 3; i++) pos[i] = new Vector3(i * 40f, 0f, 0f);
            var ctx = Context(new Vector3(40f, 0f, 400f));
            var sprites = (RenderSprites)s.Definition.Renderers[0];
            var ropes = (RenderRopes)s.Definition.Renderers[1];
            Assert.That(sprites.HasStaticUniforms, Is.False);
            Assert.That(ropes.HasStaticUniforms, Is.False);

            var incS = new SpritecardUniforms();
            var incR = new SpritecardUniforms();
            var ropeVerts = new List<RopeVertex>();
            ropes.Fill(s, ctx, ropeVerts);
            sprites.Uniforms(s, ctx, incS);
            ropes.Uniforms(s, ctx, incR);

            s.Step(0.25f);
            ropes.Fill(s, ctx, ropeVerts);
            var fullS = new SpritecardUniforms();
            var fullR = new SpritecardUniforms();
            sprites.Uniforms(s, ctx, fullS);
            ropes.Uniforms(s, ctx, fullR);
            sprites.UpdateDynamicUniforms(s, ctx, incS);
            ropes.UpdateDynamicUniforms(s, ctx, incR);

            Assert.That(incS.uOverbrightFactor, Is.EqualTo(fullS.uOverbrightFactor));
            Assert.That(incS.uSizeBounds, Is.EqualTo(fullS.uSizeBounds));
            Assert.That(incS.uCenterOffset, Is.EqualTo(fullS.uCenterOffset));
            Assert.That(incS.uLayerUvScaleOffset[0], Is.EqualTo(fullS.uLayerUvScaleOffset[0]));
            Assert.That(incS.uLayerUvRotation[0], Is.EqualTo(fullS.uLayerUvRotation[0]));
            Assert.That(incR.uRopeVMapping, Is.EqualTo(fullR.uRopeVMapping));
            Assert.That(incR.uFrameZoom, Is.EqualTo(Vector2.One), "rope keeps uFrameZoom=1 even after partial update");
        }

        [Test]
        public void RenderRopes_DistanceAndBurstLod_ReducesDenseRopeSubdivisions()
        {
            var s = Make(@"m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 60 } ]
                m_Renderers = [ { _class = ""C_OP_RenderRopes"" m_nMinTesselation = 3 m_nMaxTesselation = 3
                    m_vecTexturesInput = [ { m_hTexture = ""materials/t.vtex"" } ] } ]");
            s.Step(1f / 60f);
            var pos = s.Particles.Vectors(Field.Position);
            for (int i = 0; i < 60; i++) pos[i] = new Vector3(0f, 0f, i * 33f);
            var rope = (RenderRopes)s.Definition.Renderers[0];
            var verts = new List<RopeVertex>();

            // Close camera (normal gameplay distance) honours authored minTessellation=3 (4 subdivisions/segment).
            var closeCtx = Context(new Vector3(0f, -1200f, 1500f));
            rope.Fill(s, closeCtx, verts);
            Assert.That(verts.Count / 4, Is.EqualTo(59 * 4));

            // Distant top-down camera (e.g. Zenitsu G flight) relaxes minTessellation on dense ropes to 1.
            var farCtx = Context(new Vector3(0f, 0f, 4500f));
            rope.Fill(s, farCtx, verts);
            Assert.That(verts.Count / 4, Is.EqualTo(59));

            // Heavy-burst cap forces 1 subdivision even at close range.
            closeCtx.MaxRopeSubdivisions = 1;
            rope.Fill(s, closeCtx, verts);
            Assert.That(verts.Count / 4, Is.EqualTo(59));
        }

        [Test]
        public void RenderRopes_FillRaw_PreservesVerticesOnGrow_AndFillSamplesRawMatchesCorners()
        {
            var s = Make(@"m_flConstantLifespan = 10 m_flConstantRadius = 8
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 10 } ]
                m_Renderers = [ { _class = ""C_OP_RenderRopes"" m_nMinTesselation = 4 m_nMaxTesselation = 4 m_flTextureVWorldSize = 50
                    m_vecTexturesInput = [ { m_hTexture = ""materials/t.vtex"" } ] } ]");
            s.Step(1f / 60f);
            var pos = s.Particles.Vectors(Field.Position);
            for (int i = 0; i < 10; i++) pos[i] = new Vector3(i * 40f, System.MathF.Sin(i) * 20f, 0f);
            var rope = (RenderRopes)s.Definition.Renderers[0];
            var ctx = Context(new Vector3(180f, -200f, 500f));

            var full = new List<RopeVertex>();
            rope.Fill(s, ctx, full);
            Assert.That(full.Count, Is.EqualTo(9 * 4 * 4));

            // Small initial buffer forces multiple grows inside FillRaw across segments.
            var grown = new RopeVertex[4];
            int grownCount = 0;
            rope.FillRaw(s, ctx, ref grown, ref grownCount);
            Assert.That(grownCount, Is.EqualTo(full.Count));
            for (int i = 0; i < grownCount; i++)
                Assert.That(grown[i].Position, Is.EqualTo(full[i].Position), $"vertex {i} lost on array grow");

            // 2-sample centerline output reconstructs the exact 4 corner positions via WidthAxis * Radius.
            var samples = new RopeVertex[4];
            int sampleCount = 0;
            rope.FillSamplesRaw(s, ctx, ref samples, ref sampleCount);
            Assert.That(sampleCount, Is.EqualTo(full.Count / 2));
            for (int q = 0; q < full.Count / 4; q++)
            {
                var s0 = samples[q * 2];
                var s1 = samples[q * 2 + 1];
                var c0 = s0.Position - s0.WidthAxis * s0.RotationRadius.W;
                var c1 = s1.Position - s1.WidthAxis * s1.RotationRadius.W;
                var c2 = s1.Position + s1.WidthAxis * s1.RotationRadius.W;
                var c3 = s0.Position + s0.WidthAxis * s0.RotationRadius.W;
                Assert.That(Vector3.Distance(c0, full[q * 4 + 0].Position), Is.LessThan(1e-3f));
                Assert.That(Vector3.Distance(c1, full[q * 4 + 1].Position), Is.LessThan(1e-3f));
                Assert.That(Vector3.Distance(c2, full[q * 4 + 2].Position), Is.LessThan(1e-3f));
                Assert.That(Vector3.Distance(c3, full[q * 4 + 3].Position), Is.LessThan(1e-3f));
            }
        }

        [Test]
        public void RenderRopes_Simulate_SkipsRopeSegmentDataWhenUnused()
        {
            var s = Make(@"m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 4 } ]
                m_Renderers = [ { _class = ""C_OP_RenderRopes"" m_vecTexturesInput = [ { m_hTexture = ""materials/t.vtex"" } ] } ]");
            s.Step(1f / 60f);
            Assert.That(s.Particles.HasField(Field.RopeSegmentData), Is.False);
        }

        [Test]
        public void ParticleBuffer_TracksOnlyRequiredInitialFields()
        {
            var s = Make(@"m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 2 } ]
                m_Operators = [
                    { _class = ""C_OP_BasicMovement"" },
                    { _class = ""C_OP_FadeOutSimple"" },
                    { _class = ""C_OP_SetFloat"" m_nOutputField = 3 m_flInputValue = 12 m_nSetMethod = ""PARTICLE_SET_REPLACE_VALUE"" }
                ]");
            s.Step(1f / 60f);
            var b = s.Particles;
            // BasicMovement + Replace SetFloat must NOT allocate initial arrays for Position or Radius; FadeOutSimple allocates initial Alpha.
            Assert.That(b.HasInitialField(Field.Alpha), Is.True);
            Assert.That(b.HasInitialField(Field.Position), Is.False);
            Assert.That(b.HasInitialField(Field.Radius), Is.False);

            var scaled = Make(@"m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 2 } ]
                m_Operators = [
                    { _class = ""C_OP_SetFloat"" m_nOutputField = 3 m_flInputValue = 2 m_nSetMethod = ""PARTICLE_SET_SCALE_INITIAL_VALUE"" }
                ]");
            scaled.Step(1f / 60f);
            Assert.That(scaled.Particles.HasInitialField(Field.Radius), Is.True);
        }

        [Test]
        public void ParticleSystemDefinition_SourceNullWithoutAudit_AndSplitsModelFlags()
        {
            bool prev = KvAudit.Enabled;
            KvAudit.Enabled = false;
            try
            {
                var modelDef = new ParticleSystemDefinition("m", @"{
                    m_Renderers = [ { _class = ""C_OP_RenderModels"" } ]
                }", null);
                Assert.That(modelDef.Source, Is.Null);
                Assert.That(modelDef.HasModelRenderer, Is.True);
                Assert.That(modelDef.NeedsMainThreadStep, Is.False);

                var attachedDef = new ParticleSystemDefinition("a", @"{
                    m_Operators = [ { _class = ""C_OP_SetControlPointsToModelParticles"" m_bAttachment = true m_AttachmentName = ""attach_sword1"" } ]
                }", null);
                Assert.That(attachedDef.NeedsMainThreadStep, Is.True);

                var boneDef = new ParticleSystemDefinition("b", @"{
                    m_Initializers = [ { _class = ""C_INIT_CreateOnModel"" } ]
                }", null);
                Assert.That(boneDef.NeedsBonePose, Is.True);
                Assert.That(modelDef.NeedsBonePose, Is.False);
            }
            finally { KvAudit.Enabled = prev; }
        }

        [Test]
        public void SpriteCard_IsSimpleFastPath_ClassifiesRenderers()
        {
            var simple = Make(@"m_Renderers = [ { _class = ""C_OP_RenderSprites"" m_vecTexturesInput = [ { m_hTexture = ""materials/a.vtex"" } ] } ]");
            Assert.That(((SpriteCard)simple.Definition.Renderers[0]).IsSimpleFastPath, Is.True);

            var multi = Make(@"m_Renderers = [ { _class = ""C_OP_RenderSprites"" m_vecTexturesInput = [ { m_hTexture = ""materials/a.vtex"" }, { m_hTexture = ""materials/b.vtex"" } ] } ]");
            Assert.That(((SpriteCard)multi.Definition.Renderers[0]).IsSimpleFastPath, Is.False);

            var refract = Make(@"m_Renderers = [ { _class = ""C_OP_RenderSprites"" m_bRefract = true m_vecTexturesInput = [ { m_hTexture = ""materials/a.vtex"" } ] } ]");
            Assert.That(((SpriteCard)refract.Definition.Renderers[0]).IsSimpleFastPath, Is.False);

            var outline = Make(@"m_Renderers = [ { _class = ""C_OP_RenderSprites"" m_bOutline = true m_vecTexturesInput = [ { m_hTexture = ""materials/a.vtex"" } ] } ]");
            Assert.That(((SpriteCard)outline.Definition.Renderers[0]).IsSimpleFastPath, Is.False);
        }

        [Test]
        public void RenderSound_CapsAtSixteenSlots_TracksByParticleId_AndAuditsAllRealEffects()
        {
            var sys = Make(@"
                m_nMaxParticles = 24
                m_flConstantLifespan = 1.0
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 20 } ]
                m_Operators = [ { _class = ""C_OP_Decay"" } ]
                m_Renderers = [ {
                    _class = ""C_OP_RenderSound""
                    m_pszSoundName = ""DanteClock.Tok""
                    m_flVolumeScale = 0.75
                    m_nVolumeField = 7
                    m_bSuppressStopSoundEvent = true
                } ]");
            Assert.That(sys.Definition.HasSoundRenderer, Is.True);
            Assert.That(sys.Definition.Unsupported, Is.Empty);
            var renderer = (RenderSound)sys.Definition.Renderers[0];
            var active = new List<SoundInstance>();

            sys.Step(1f / 60f);
            renderer.Fill(sys, active);
            Assert.That(active.Count, Is.EqualTo(RenderSound.MaxSounds));
            Assert.That(active[0].SoundName, Is.EqualTo("DanteClock.Tok"));
            Assert.That(active[0].Volume, Is.EqualTo(0.75f).Within(1e-4f));
            Assert.That(active[0].SuppressStop, Is.True);

            // ParticleSystem.Reset clears per-system sound slots cleanly.
            sys.Reset(42);
            renderer.Fill(sys, active);
            Assert.That(active, Is.Empty);

            // All three real .vpcf effects using C_OP_RenderSound parse with zero unread KvAudit fields and HasSoundRenderer = true.
            string[] realPaths =
            {
                "particles/main/vfx/parry/parry_ember.vpcf",
                "particles/main/items/dante_clock/dante_tick_timer.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_f/zenitsu_strike.vpcf",
            };
            foreach (string path in realPaths)
            {
                VfxClosureAuditHelper.AssertClosureTexturesAndFields(path);
                var def = VfxClosureAuditHelper.GetDefinition(path);
                Assert.That(def.HasSoundRenderer, Is.True, path);
                Assert.That(def.Unsupported, Does.Not.Contain("C_OP_RenderSound"), path);
            }
        }

        [Test]
        public void ParticleLights_DeferredLightSlotsAndControlpointLightFalloff_AuditRealEffects()
        {
            var deferredSys = Make(@"
                m_nMaxParticles = 70
                m_flConstantLifespan = 1.0
                m_flConstantRadius = 200.0
                m_ConstantColor = [ 255, 128, 64, 255 ]
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 68 } ]
                m_Operators = [ { _class = ""C_OP_Decay"" } ]
                m_Renderers = [ {
                    _class = ""C_OP_RenderDeferredLight""
                    m_flRadiusScale = 2.0
                    m_flAlphaScale = 3.0
                    m_flStartFalloff = 0.25
                    m_hTexture = ""materials/particle/warp_ripple2_normal.vtex""
                } ]");
            Assert.That(deferredSys.Definition.HasLightRenderer, Is.True);
            Assert.That(deferredSys.Definition.Unsupported, Is.Empty);
            var lightRenderer = (RenderDeferredLight)deferredSys.Definition.Renderers[0];
            var lights = new List<LightInstance>();
            deferredSys.Step(1f / 60f);
            lightRenderer.Fill(deferredSys, new RenderContext(), lights);
            Assert.That(lights.Count, Is.EqualTo(RenderDeferredLight.MaxLights));
            Assert.That(lights[0].Range, Is.EqualTo(400f).Within(1e-3f));
            Assert.That(lights[0].Intensity, Is.EqualTo(3f).Within(1e-3f));
            Assert.That(lights[0].Color.X, Is.EqualTo(1f).Within(1e-2f));
            Assert.That(lights[0].Color.Y, Is.EqualTo(128f / 255f).Within(1e-2f));

            deferredSys.Reset(7);
            lights.Clear();
            lightRenderer.Fill(deferredSys, new RenderContext(), lights);
            Assert.That(lights, Is.Empty);

            // C_OP_ControlpointLight colors particles by distance to CP0 + offset.
            var cpLightSys = Make(@"
                m_nMaxParticles = 4
                m_ConstantColor = [ 0, 0, 0, 255 ]
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
                m_Operators = [ {
                    _class = ""C_OP_ControlpointLight""
                    m_LightColor1 = [ 255, 255, 0, 255 ]
                    m_LightFiftyDist1 = 100.0
                    m_LightZeroDist1 = 200.0
                    m_vecCPOffset1 = [ 0.0, 0.0, 100.0 ]
                } ]");
            Assert.That(cpLightSys.Definition.Unsupported, Is.Empty);
            cpLightSys.Step(1f / 60f);
            var lit = cpLightSys.Particles.Vectors(Field.Color)[0];
            Assert.That(lit.X, Is.EqualTo(0.5f).Within(0.02f));
            Assert.That(lit.Y, Is.EqualTo(0.5f).Within(0.02f));
            Assert.That(lit.Z, Is.EqualTo(0f).Within(1e-4f));

            // Real effects using C_OP_RenderDeferredLight & C_OP_ControlpointLight audit cleanly.
            string[] realPaths =
            {
                "particles/main/heroes/zenitsu/zenitsu_f/zenitsu_strike.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_f/zenitsu_strike_highlight.vpcf",
                "particles/valve/earthshaker/earthshaker_arcana/earthshaker_arcana_aftershock_v2_light.vpcf",
                "particles/valve/antimage/antimage_blink_end_b.vpcf",
            };
            foreach (string path in realPaths)
            {
                VfxClosureAuditHelper.AssertClosureTexturesAndFields(path);
                var def = VfxClosureAuditHelper.GetDefinition(path);
                Assert.That(def.Unsupported, Does.Not.Contain("C_OP_RenderDeferredLight"), path);
                Assert.That(def.Unsupported, Does.Not.Contain("C_OP_ControlpointLight"), path);
            }
        }

        [Test]
        public void RenderProjected_BuildsDecalBoxesAndAuditsAllRealEffects()
        {
            var sys = Make(@"
                m_nMaxParticles = 4
                m_flConstantLifespan = 1.0
                m_flConstantRadius = 150.0
                m_ConstantColor = [ 255, 200, 100, 255 ]
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
                m_Operators = [ { _class = ""C_OP_Decay"" } ]
                m_Renderers = [ {
                    _class = ""C_OP_RenderProjected""
                    m_bFlipHorizontal = true
                    m_bEnableProjectedDepthControls = true
                    m_flMinProjectionDepth = -50.0
                    m_flMaxProjectionDepth = 150.0
                    m_vecProjectedMaterials = [ { m_hMaterial = ""materials/particle/particle_ring_aoe_default_add_projected.vmat"" } ]
                } ]");
            Assert.That(sys.Definition.HasProjectedRenderer, Is.True);
            Assert.That(sys.Definition.TreeWantsSceneDepth, Is.True);
            Assert.That(sys.Definition.Unsupported, Is.Empty);

            var renderer = (RenderProjected)sys.Definition.Renderers[0];
            var decals = new List<ProjectedDecalInstance>();
            sys.Step(1f / 60f);
            renderer.Fill(sys, new RenderContext(), decals);
            Assert.That(decals.Count, Is.EqualTo(1));
            Assert.That(decals[0].FlipHorizontal, Is.True);
            Assert.That(decals[0].AxisX.Length(), Is.EqualTo(300f).Within(1e-3f));
            Assert.That(decals[0].AxisY.Length(), Is.EqualTo(300f).Within(1e-3f));
            Assert.That(decals[0].AxisZ.Length(), Is.EqualTo(200f).Within(1e-3f));
            Assert.That(decals[0].Center.Z, Is.EqualTo(50f).Within(1e-3f));

            string[] realPaths =
            {
                "particles/main/masters/kiritsugu/kiritsugu_f/kiritsugu_hit_impact_lv.vpcf",
                "particles/valve/earthshaker/earthshaker_arcana/earthshaker_arcana_aftershock_v2_ground_proj.vpcf",
                "particles/main/heroes/ikki/ikki_g/ikki_g_blue_projected_yellow.vpcf",
                "particles/main/heroes/ikki/ikki_g/ikki_g_red_wave.vpcf",
            };
            foreach (string path in realPaths)
            {
                VfxClosureAuditHelper.AssertClosureTexturesAndFields(path);
                var def = VfxClosureAuditHelper.GetDefinition(path);
                Assert.That(def.HasProjectedRenderer, Is.True, path);
                Assert.That(def.TreeWantsSceneDepth, Is.True, path);
                Assert.That(def.Unsupported, Does.Not.Contain("C_OP_RenderProjected"), path);
            }
        }
    }
}
