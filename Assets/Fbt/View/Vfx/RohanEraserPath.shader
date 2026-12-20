// Kishibe Rohan «Erased Reality / Manga Manuscript Cut» Corridor shader (URP, FoW-aware).
// Looks like Rohan erased a wide swath of the 3D world down to clean manga manuscript paper
// framed by bold ragged black sumi-e ink tear edges & delicate comic halftone/hatching.
// Drawn in 2 passes via Material _ZTest:
//   1) _ZTest = LEqual (4), _ThroughWallAlpha = 1.0 -> crisp erased manga corridor on ground & highgrounds.
//   2) _ZTest = Greater (5), _ThroughWallAlpha = 0.62 -> unbroken x-ray passage through walls, cliffs & fences.
Shader "Fbt/RohanEraserPath"
{
    Properties
    {
        _PaperColor ("Manga Paper Cream", Color) = (0.98, 0.95, 0.88, 1.0)
        _InkBorder ("Sumi-E Torn Ink Border", Color) = (0.03, 0.035, 0.045, 1.0)
        [HDR] _AccentColor ("Gold Manga Pen Accent", Color) = (1.50, 1.18, 0.40, 1.0)
        _TimePhase ("Time Phase", Float) = 0.0
        _ThroughWallAlpha ("Pass Alpha Scale", Float) = 1.0
        _IgnoreFow ("Ignore FoW", Float) = 0.0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp ("Stencil Comp", Float) = 6
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+28"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "RohanEraserPath"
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
                float4 _PaperColor;
                float4 _InkBorder;
                float4 _AccentColor;
                float _TimePhase;
                float _ThroughWallAlpha;
                float _IgnoreFow;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;   // x = arc length (meters), y = 0..1 across corridor width
                float4 color : COLOR;    // r = endTaper, g = fade01, b = isFriendly, a = 1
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
                     + 0.29 * ValueNoise(p * 2.17 + float2(7.3, 11.9))
                     + 0.15 * ValueNoise(p * 4.53 + float2(19.1, 3.7));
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
                float across = abs(IN.uv.y * 2.0 - 1.0); // 0 center .. 1 outer margin
                float endTaper = IN.color.r;
                float fade01 = IN.color.g;
                float t = _TimePhase;

                // Ragged hand-erased / torn-manga-page outer margin
                float tearNoise = Fbm(float2(arc * 2.6, IN.uv.y * 4.5));
                float edgeLimit = 0.86 + (tearNoise - 0.5) * 0.20;
                if (across > edgeLimit + 0.09) discard;

                // Clean bright manga manuscript paper interior
                float paperMask = 1.0 - smoothstep(edgeLimit - 0.12, edgeLimit + 0.02, across);

                // Authentic manga screentone halftone dots fading inward from the black torn border
                float2 htCell = frac(IN.positionWS.xz * 7.5) - 0.5;
                float htDot = smoothstep(0.32, 0.16, length(htCell));
                float htBand = smoothstep(0.34, 0.78, across) * paperMask;
                float halftone = htDot * htBand;

                // Diagonal manga pen cross-hatching strokes near the torn edge
                float hatch = smoothstep(0.84, 0.96, sin((IN.positionWS.x * 16.0 - IN.positionWS.z * 16.0) + tearNoise * 2.2))
                    * smoothstep(0.45, 0.82, across) * paperMask;

                // Bold hand-inked black sumi-e torn outline framing both sides of the erased path
                float brushVar = Fbm(float2(arc * 4.8 + 2.3, sign(IN.uv.y - 0.5) * 3.0));
                float borderThickness = lerp(0.065, 0.125, brushVar);
                float inkBorder = smoothstep(edgeLimit - borderThickness, edgeLimit - borderThickness * 0.35, across)
                                * (1.0 - smoothstep(edgeLimit - 0.01, edgeLimit + 0.045, across));

                // Subtle animated gold-ink nib glints & directional flow ticks down the center
                float flowTicks = smoothstep(0.88, 0.98, sin((arc * 2.8 - across * 1.6 - t * 2.4) * 3.14159))
                    * (1.0 - smoothstep(0.18, 0.52, across)) * paperMask;

                // Compose: crisp warm-white manga paper + dark halftone/hatching + bold black sumi-e border + subtle gold glint
                float3 col = _PaperColor.rgb * lerp(0.95, 1.02, ValueNoise(IN.positionWS.xz * 12.0));
                col = lerp(col, _InkBorder.rgb, saturate(halftone * 0.24 + hatch * 0.42 + inkBorder * 0.96));
                col = lerp(col, _AccentColor.rgb, saturate(flowTicks * 0.45 + inkBorder * brushVar * 0.22));

                float alpha = saturate((paperMask * 0.84 + inkBorder * 0.96) * endTaper * fade01 * fow * _ThroughWallAlpha);
                if (alpha <= 0.02) discard;
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
