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
    }
}
