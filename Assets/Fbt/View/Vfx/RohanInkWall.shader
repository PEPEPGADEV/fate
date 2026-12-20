// Kishibe Rohan Volumetric Sumi-E Calligraphic Ink Wall shader (URP, FoW-aware).
// Renders a thick 3D sculpted brushstroke of wet pitch-black Japanese sumi-e ink with:
//   - Deep glossy obsidian-black ink body + subtle cool-indigo wet-ink sheen (readable on dark & light ground),
//   - Organic dry-brush bristle streaks & airborne ink droplets along the jagged crest,
//   - Crisp white-cream JoJo manga ink-hatch highlights + thin team rim (warm gold for ally, crimson for enemy),
//   - Thick ragged sumi-e ground ink puddle & splatters beneath the wall.
Shader "Fbt/RohanInkWall"
{
    Properties
    {
        _InkColor ("Sumi-E Black Ink", Color) = (0.02, 0.025, 0.038, 1.0)
        _SheenColor ("Wet Ink Specular Sheen", Color) = (0.16, 0.22, 0.28, 1.0)
        _MangaWhite ("Manga Dry-Brush Highlight", Color) = (0.95, 0.92, 0.85, 1.0)
        [HDR] _EdgeColor ("Team Calligraphy Accent", Color) = (1.55, 1.24, 0.44, 1.0)
        _TimePhase ("Time Phase", Float) = 0.0
        _ThroughWallAlpha ("Pass Alpha Scale", Float) = 1.0
        _IgnoreFow ("Ignore FoW", Float) = 0.0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp ("Stencil Comp", Float) = 8
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+35"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "RohanInkWall"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest [_ZTest]
            Cull Off
            Stencil
            {
                Ref 64
                ReadMask 64
                Comp [_StencilComp]
            }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_FbtFowTex);
            SAMPLER(sampler_FbtFowTex);
            float4 _FbtFowBounds;
            float _FbtFowEnabled;

            CBUFFER_START(UnityPerMaterial)
                float4 _InkColor;
                float4 _SheenColor;
                float4 _MangaWhite;
                float4 _EdgeColor;
                float _TimePhase;
                float _ThroughWallAlpha;
                float _IgnoreFow;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;   // x = arc length (meters), y = 0..1
                float4 color : COLOR;    // r = endTaper, g = rise01, b = fade01, a = part (0=wall side, 0.5=top cap/crest, 1=ground puddle)
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float4 color : COLOR;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vp = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = vp.positionCS;
                OUT.positionWS = vp.positionWS;
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm(float2 p)
            {
                return 0.56 * ValueNoise(p)
                     + 0.29 * ValueNoise(p * 2.13 + float2(13.7, 5.1))
                     + 0.15 * ValueNoise(p * 4.41 + float2(3.2, 19.4));
            }

            float SampleFow(float3 posWS)
            {
                if (_IgnoreFow > 0.5 || _FbtFowEnabled <= 0.5) return 1.0;
                float2 fowUv = saturate((posWS.xz * 100.0 - _FbtFowBounds.xy) * _FbtFowBounds.zw);
                return smoothstep(0.08, 0.55, SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, fowUv, 0).r);
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float fow = SampleFow(IN.positionWS);
                if (fow <= 0.01) discard;

                float arc = IN.uv.x;
                float v = IN.uv.y;
                float endTaper = IN.color.r;
                float rise01 = IN.color.g;
                float fade01 = IN.color.b;
                float part = IN.color.a;
                float t = _TimePhase;

                // ---- Part 1: Ground Sumi-E Ink Puddle & Splatters (always clearly visible from MOBA top-down!) ----
                if (part > 0.75)
                {
                    float edge = abs(v * 2.0 - 1.0);
                    float n = Fbm(float2(arc * 2.5, v * 4.8));
                    float puddleEdge = 0.58 + (n - 0.5) * 0.38;
                    float core = 1.0 - smoothstep(puddleEdge - 0.12, puddleEdge + 0.03, edge);

                    // Crisp ink splatters & droplets outside the puddle edge
                    float2 spGrid = float2(arc * 4.5, v * 7.0);
                    float2 spCell = floor(spGrid);
                    float2 spLoc = frac(spGrid) - 0.5;
                    float spSeed = Hash21(spCell);
                    float spDist = length(spLoc + (float2(Hash21(spCell + 2.1), Hash21(spCell + 6.7)) - 0.5) * 0.45);
                    float drops = step(0.56, spSeed) * smoothstep(lerp(0.10, 0.24, spSeed), 0.05, spDist)
                        * (1.0 - smoothstep(0.45, 0.98, edge));

                    float rim = smoothstep(puddleEdge - 0.09, puddleEdge - 0.01, edge)
                              * (1.0 - smoothstep(puddleEdge, puddleEdge + 0.06, edge));

                    float mask = saturate(max(core * 0.96, drops * 0.92)) * endTaper * fade01 * fow * _ThroughWallAlpha;
                    if (mask <= 0.02) discard;

                    float3 col = _InkColor.rgb;
                    col += _SheenColor.rgb * (0.45 * (1.0 - edge));
                    col = lerp(col, _EdgeColor.rgb * 0.85, rim * 0.65);
                    return half4(col, mask);
                }

                // ---- Part 2: Top Sculpted Ink Crest Ribbon (gives bold top-down silhouette along ANY angle!) ----
                if (part > 0.25)
                {
                    float edge = abs(v * 2.0 - 1.0);
                    float wave = Fbm(float2(arc * 3.8 - t * 0.2, v * 4.0));
                    float bristleEdge = 0.80 + (wave - 0.5) * 0.32;
                    float body = 1.0 - smoothstep(bristleEdge - 0.14, bristleEdge + 0.04, edge);
                    float outerRim = smoothstep(bristleEdge - 0.22, bristleEdge - 0.05, edge) * body;
                    float spineHighlight = smoothstep(0.62, 0.88, wave) * (1.0 - edge * 0.85);

                    float alpha = saturate(body * 0.96 * endTaper * fade01 * fow * _ThroughWallAlpha);
                    if (alpha <= 0.02) discard;

                    float3 col = _InkColor.rgb + _SheenColor.rgb * (0.65 + 0.55 * spineHighlight);
                    col = lerp(col, _MangaWhite.rgb, spineHighlight * 0.34);
                    col = lerp(col, _EdgeColor.rgb, outerRim * 0.72);
                    return half4(col, alpha);
                }

                // ---- Part 3: Sculpted 3D Side Faces of the Ink Wall ----
                float crestNoise = Fbm(float2(arc * 2.1, 1.3)) * 0.22 + ValueNoise(float2(arc * 6.8, 3.7)) * 0.08;
                float maxH = saturate((0.76 + crestNoise) * lerp(0.42, 1.0, endTaper) * saturate(rise01 * 1.15));

                // Dry-brush vertical bristles tearing apart at the top edge
                float bristle = Fbm(float2(arc * 10.0, v * 2.2 - t * 0.22));
                float dryGap = smoothstep(maxH - 0.20, maxH + 0.02, v) * (1.0 - bristle * 0.85);

                // Airborne ink droplets hovering above the brushstroke crest
                float2 dropGrid = float2(arc * 4.8, v * 7.2 - t * 0.65);
                float2 dropCell = floor(dropGrid);
                float2 dropLoc = frac(dropGrid) - 0.5;
                float dropSeed = Hash21(dropCell);
                float dropDist = length(dropLoc + (float2(Hash21(dropCell + 1.3), Hash21(dropCell + 7.1)) - 0.5) * 0.45);
                float aboveCrest = smoothstep(maxH - 0.05, maxH + 0.02, v) * (1.0 - smoothstep(maxH + 0.12, maxH + 0.28, v));
                float droplets = step(0.58, dropSeed) * smoothstep(lerp(0.10, 0.23, dropSeed), 0.04, dropDist) * aboveCrest * endTaper;

                float bodyMask = (1.0 - smoothstep(maxH - 0.035, maxH + 0.015, v)) * saturate(1.0 - dryGap * 1.45);

                // Ink evaporation dissolve at end of 6 s lifetime
                float dissNoise = Fbm(float2(arc * 3.6, v * 4.8));
                float lifeDiss = smoothstep(1.0 - fade01, 1.0 - fade01 + 0.28, dissNoise + (1.0 - v) * 0.25);
                float lifeMask = lerp(lifeDiss, 1.0, smoothstep(0.32, 0.78, fade01));

                float shape = saturate(max(bodyMask, droplets)) * lifeMask * endTaper * fow;
                if (shape <= 0.02) discard;

                // Bold wet sumi-e brushwork folds + crisp JoJo white-ink dry-brush speed-lines
                float brushFlow = Fbm(float2(arc * 3.2 - t * 0.28, v * 5.4 - t * 0.18));
                float whiteStreak = smoothstep(0.82, 0.95, ValueNoise(float2(arc * 14.0 + v * 7.5, v * 3.2)));
                float wetFold = smoothstep(0.52, 0.82, brushFlow) * (0.35 + 0.65 * v);

                float crestEdge = smoothstep(maxH - 0.08, maxH - 0.01, v) * bodyMask;
                float baseEdge = (1.0 - smoothstep(0.0, 0.11, v)) * bodyMask;

                float3 col = _InkColor.rgb;
                col += _SheenColor.rgb * (0.28 + 0.85 * wetFold);
                col = lerp(col, _MangaWhite.rgb, whiteStreak * 0.42);
                col = lerp(col, _EdgeColor.rgb, saturate(crestEdge * 0.78 + baseEdge * 0.36));

                return half4(col, shape * 0.96 * _ThroughWallAlpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
