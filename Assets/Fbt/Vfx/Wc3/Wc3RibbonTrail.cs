using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Vfx
{
    /// <summary>
    /// Pure C# Warcraft 3 ribbon trail driven directly by animated weapon endpoints (e.g. htyh2222.mdx's
    /// bone_weapon RIBB using Textures\RibbonBlur1.blp). Simulates in Source/WC3 units (Z up) and emits
    /// Wc3Vertex / Wc3DrawCommand records compatible with Fbt/Wc3Mdx.
    /// </summary>
    public sealed class Wc3RibbonTrail
    {
        readonly Wc3RibbonStrip strip = new Wc3RibbonStrip();

        public string TexturePath;
        public MdxTextureFlags TextureFlags;
        public MdxFilterMode FilterMode;
        public MdxShadingFlags Shading;
        public Vector4 Color;
        public float LifeSpan;
        public float EmissionRate;
        public float MaxJumpDistance;
        public int PriorityPlane;

        public bool HasBounds { get; private set; }
        public Vector3 BoundsMin { get; private set; }
        public Vector3 BoundsMax { get; private set; }
        public int LiveSegmentCount => strip.LiveSegmentCount;

        public Wc3RibbonTrail(
            string texturePath = "textures/ribbonblur1",
            float lifeSpan = 0.25f,
            float emissionRate = 50f,
            float alpha = 0.6f)
        {
            TexturePath = MdxPath.StripExtension(texturePath);
            TextureFlags = MdxTextureFlags.None;
            FilterMode = MdxFilterMode.Additive;
            Shading = MdxShadingFlags.Unshaded | MdxShadingFlags.TwoSided | MdxShadingFlags.NoDepthSet;
            Color = new Vector4(1f, 1f, 1f, alpha);
            LifeSpan = lifeSpan;
            EmissionRate = emissionRate;
            MaxJumpDistance = 320f;
        }

        public void Clear()
        {
            strip.Clear();
            HasBounds = false;
        }

        public void BreakStrip() => strip.BreakStrip(0f, LifeSpan, commitLiveHead: true);

        public void Step(float dt, Vector3 basePos, Vector3 tipPos, bool emitting)
        {
            if (dt > 0f)
            {
                strip.AgeSegments(dt, LifeSpan, gravity: 0f);
                strip.Emit(dt, basePos, tipPos, emitting, LifeSpan, EmissionRate,
                    gravity: 0f, spawnScale: 1f, MaxJumpDistance, captureFastSwing: true);
            }
            UpdateBounds();
        }

        public void Fill(float effectAlpha, ref Wc3Vertex[] vertices, ref int vertexCount, List<Wc3DrawCommand> draws)
        {
            if (LifeSpan <= 1e-6f || string.IsNullOrEmpty(TexturePath)) return;
            float baseAlpha = Math.Clamp(Color.W * effectAlpha, 0f, 1f);
            if (baseAlpha <= 0.001f) return;

            int startVert = vertexCount;
            bool useTailFade = FilterMode == MdxFilterMode.Additive || FilterMode == MdxFilterMode.AddAlpha;
            var rgb = new Vector3(Color.X, Color.Y, Color.Z);
            var identity = Matrix4x4.Identity;
            int emitted = strip.FillGeometry(
                LifeSpan, 0f, 1f, 0f, 1f, rgb, baseAlpha,
                useTailEdgeFade: useTailFade, useCurvedArcs: true,
                hasUvAnim: false, in identity, ref vertices, ref vertexCount);
            if (emitted <= 0) return;

            draws.Add(new Wc3DrawCommand
            {
                TexturePath = TexturePath,
                TextureFlags = TextureFlags,
                FilterMode = FilterMode,
                Shading = Shading,
                FadeOpaque = baseAlpha < 0.999f && (FilterMode == MdxFilterMode.None || FilterMode == MdxFilterMode.Transparent || FilterMode == MdxFilterMode.AlphaKey),
                PriorityPlane = PriorityPlane,
                VertexStart = startVert,
                VertexCount = emitted,
            });
        }

        void UpdateBounds()
        {
            Vector3 min = new Vector3(float.MaxValue), max = new Vector3(float.MinValue);
            bool any = false;
            // Pad bounds for curved Hermite arc bowing so ribbons near frustum edges are never culled early.
            if (!strip.ExpandBounds(ref min, ref max, ref any, pad: 25f))
            {
                HasBounds = false;
                BoundsMin = BoundsMax = Vector3.Zero;
                return;
            }
            BoundsMin = min;
            BoundsMax = max;
            HasBounds = true;
        }
    }
}
