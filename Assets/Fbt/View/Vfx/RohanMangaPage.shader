// Heaven's Door 3D Manga Page URP shader:
//   - Renders authentic ASBR manga pages (t_4rhn01_page1 / t_4rhn01_page2) double-sided with warm paper lighting
//   - Optional procedural jagged torn-paper edges on any combination of left/right/top/bottom borders (_TearMask)
//     with cream fibrous rim highlight & crisp hand-inked border on untorn edges
//   - Book-spine crease AO along u=0 for realistic fanned face-book depth
//   - Animated Heaven's Door emerald-gold calligraphy write-in glow sweep (_WriteProgress)
//   - Optional stamped skill icon overlay inside a manga panel (_OverlayTex, _OverlayRect)
Shader "Fbt/RohanMangaPage"
{
    Properties
    {
        _MainTex ("Manga Page Texture", 2D) = "white" {}
        _OverlayTex ("Optional Stamped Icon", 2D) = "black" {}
        _OverlayStrength ("Overlay Strength", Range(0.0, 1.0)) = 0.0
        _OverlayRect ("Overlay UV Rect (u0, v0, du, dv)", Vector) = (0.28, 0.30, 0.44, 0.40)
        _PaperTint ("Paper Base Tint", Color) = (0.98, 0.96, 0.91, 1)
        _BackTint ("Backface Paper Tint", Color) = (0.91, 0.89, 0.84, 1)
        _InkTint ("Ink Darkness", Range(0.0, 1.5)) = 1.05
        _SpineAO ("Spine Crease AO (u=0)", Range(0.0, 0.85)) = 0.42
        _BorderInk ("Untorn Border Ink Width", Range(0.0, 0.08)) = 0.022
        _PageMargin ("Clean White Book Margin", Range(0.0, 0.25)) = 0.0
        _CornerRound ("Outer Corner Rounding (FaceBook)", Range(0.0, 0.45)) = 0.0
        _UvRect ("Sub-UV Crop (u0, v0, du, dv)", Vector) = (0, 0, 1, 1)
        _TearMask ("Tear Sides (L, R, T, B)", Vector) = (0, 0, 0, 0)
        _TearAmp ("Tear Depth", Range(0.0, 0.22)) = 0.085
        _TearSeed ("Tear Seed", Float) = 1.37
        [HDR] _TearRimColor ("Torn Fiber Rim Color", Color) = (1.12, 1.09, 1.00, 1)
        [HDR] _GlowColor ("Heaven's Door Ink Glow", Color) = (0.45, 2.05, 1.05, 1)
        [HDR] _GoldGlow ("Heaven's Door Gold Rim", Color) = (1.85, 1.48, 0.36, 1)
        _WriteProgress ("Write-In Progress (0..1)", Range(0.0, 1.5)) = 1.5
        _GlowStrength ("Stand Glow Strength", Range(0.0, 2.0)) = 0.45
        _Phase ("Time Phase", Float) = 0.0
        _Alpha ("Alpha", Range(0.0, 1.0)) = 1.0
        _IgnoreFow ("Ignore FoW", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest+15"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "RohanMangaPage"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_OverlayTex);
            SAMPLER(sampler_OverlayTex);
            TEXTURE2D(_FbtFowTex);
            SAMPLER(sampler_FbtFowTex);
            float4 _FbtFowBounds;
            float4 _FbtFowTexelSize;
            float _FbtFowEnabled;

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _OverlayRect;
                float4 _UvRect;
                float4 _PaperTint;
                float4 _BackTint;
                float4 _TearMask;
                float4 _TearRimColor;
                float4 _GlowColor;
                float4 _GoldGlow;
                float _OverlayStrength;
                float _InkTint;
                float _SpineAO;
                float _BorderInk;
                float _PageMargin;
                float _CornerRound;
                float _TearAmp;
                float _TearSeed;
                float _WriteProgress;
                float _GlowStrength;
                float _Phase;
                float _Alpha;
                float _IgnoreFow;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float4 color : COLOR;
            };

            float Hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            float Noise1D(float x)
            {
                float i = floor(x);
                float f = frac(x);
                float u = f * f * (3.0 - 2.0 * f);
                return lerp(Hash11(i), Hash11(i + 1.0), u);
            }

            // Multi-octave jagged paper tear profile in [0, 1]
            float JaggedTear(float t, float seed)
            {
                float n = 0.0;
                n += 0.50 * Noise1D(t * 7.5  + seed * 13.1);
                n += 0.28 * Noise1D(t * 19.0 + seed * 29.7);
                n += 0.15 * Noise1D(t * 43.0 + seed * 53.3);
                n += 0.07 * Noise1D(t * 95.0 + seed * 71.9);
                return n;
            }

            float SampleFow(float3 posWS)
            {
                if (_IgnoreFow > 0.5 || _FbtFowEnabled < 0.5) return 1.0;
                float2 fowUV = saturate((posWS.xz * 100.0 - _FbtFowBounds.xy) * _FbtFowBounds.zw);
                float vis = SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, fowUV, 0).r;
                return smoothstep(0.08, 0.60, vis);
            }

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vp = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs vn = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = vp.positionCS;
                OUT.positionWS = vp.positionWS;
                OUT.normalWS = normalize(vn.normalWS);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 Frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                float2 uv = IN.uv;

                // Evaluate jagged torn edges on whichever sides have _TearMask > 0
                float tearDist = 1.0;
                if (_TearMask.x > 0.01) // Left
                {
                    float edge = _TearAmp * _TearMask.x * (0.28 + 0.72 * JaggedTear(uv.y, _TearSeed + 1.1));
                    tearDist = min(tearDist, uv.x - edge);
                }
                if (_TearMask.y > 0.01) // Right
                {
                    float edge = _TearAmp * _TearMask.y * (0.28 + 0.72 * JaggedTear(uv.y, _TearSeed + 3.7));
                    tearDist = min(tearDist, (1.0 - uv.x) - edge);
                }
                if (_TearMask.z > 0.01) // Top
                {
                    float edge = _TearAmp * _TearMask.z * (0.28 + 0.72 * JaggedTear(uv.x, _TearSeed + 7.3));
                    tearDist = min(tearDist, (1.0 - uv.y) - edge);
                }
                if (_TearMask.w > 0.01) // Bottom
                {
                    float edge = _TearAmp * _TearMask.w * (0.28 + 0.72 * JaggedTear(uv.x, _TearSeed + 11.9));
                    tearDist = min(tearDist, uv.y - edge);
                }
                clip(tearDist);

                // Optional soft rounded outer-corner & cheek-taper silhouette (for Face-Book pages so they match a head, not a rigid newspaper!)
                float cornerDist = 1.0;
                if (_CornerRound > 0.005)
                {
                    // Outer corners are at u=1, v=0 (jaw/chin taper) and u=1, v=1 (temple/forehead round)
                    float rTop = _CornerRound * 0.92;
                    float rBot = _CornerRound * 1.18;
                    float2 dTop = max(float2(uv.x - (1.0 - rTop), uv.y - (1.0 - rTop)), 0.0);
                    float2 dBot = max(float2(uv.x - (1.0 - rBot), rBot - uv.y), 0.0);
                    cornerDist = min(rTop - length(dTop), rBot - length(dBot));
                    clip(cornerDist);
                }

                // Sample manga page texture (supports per-instance sub-UV crop via _UvRect!)
                float2 pageUv = facing < 0 ? float2(1.0 - uv.x, uv.y) : uv;
                float2 cropUv = _UvRect.xy + pageUv * _UvRect.zw;
                float2 sampleUv = cropUv * _MainTex_ST.xy + _MainTex_ST.zw;
                float3 texCol = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, sampleUv).rgb;

                // Boost crisp manga ink contrast (with optional clean white book-page margins around printed text!)
                float lum = dot(texCol, float3(0.299, 0.587, 0.114));
                float inkMask = saturate((0.68 - lum) * 2.2 * _InkTint);
                if (_PageMargin > 0.005)
                {
                    float mDist = min(min(uv.x, 1.0 - uv.x), min(uv.y, 1.0 - uv.y));
                    float insideText = smoothstep(_PageMargin * 0.72, _PageMargin * 1.15, mDist);
                    inkMask *= insideText;
                    texCol = lerp(float3(1.0, 1.0, 1.0), texCol, insideText);
                }
                float3 paperBase = facing >= 0 ? _PaperTint.rgb : _BackTint.rgb;
                // Subtle warm newsprint grain
                float grain = 0.97 + 0.03 * Noise1D(uv.x * 110.0 + uv.y * 137.0);
                float3 col = lerp(paperBase * lerp(float3(1.0, 1.0, 1.0), texCol, 0.55) * grain, float3(0.08, 0.08, 0.10), inkMask * 0.68);

                // Optional stamped stolen-skill icon inside manga panel box
                if (_OverlayStrength > 0.01 && facing >= 0)
                {
                    float2 rel = (uv - _OverlayRect.xy) / max(_OverlayRect.zw, 1e-4);
                    if (rel.x >= 0.0 && rel.x <= 1.0 && rel.y >= 0.0 && rel.y <= 1.0)
                    {
                        float4 ov = SAMPLE_TEXTURE2D(_OverlayTex, sampler_OverlayTex, rel);
                        // Stylize icon as crisp duotone manga panel with white outer gutter + black ink frame
                        float ovLum = dot(ov.rgb, float3(0.299, 0.587, 0.114));
                        float3 printed = lerp(ov.rgb * 0.92, float3(ovLum, ovLum * 0.98, ovLum * 0.92), 0.25);
                        float dEdge = min(min(rel.x, 1.0 - rel.x), min(rel.y, 1.0 - rel.y));
                        float3 panelCol = printed;
                        if (dEdge < 0.045) panelCol = float3(0.96, 0.94, 0.89); // crisp white manga gutter
                        else if (dEdge < 0.085) panelCol = float3(0.05, 0.05, 0.07); // bold black panel border
                        col = lerp(col, panelCol, _OverlayStrength * saturate(ov.a + (dEdge < 0.085 ? 1.0 : 0.0)));
                    }
                }

                // Crisp ink contour on untorn outer edges
                float untornDist = 1.0;
                if (_TearMask.x <= 0.01) untornDist = min(untornDist, uv.x);
                if (_TearMask.y <= 0.01) untornDist = min(untornDist, 1.0 - uv.x);
                if (_TearMask.z <= 0.01) untornDist = min(untornDist, 1.0 - uv.y);
                if (_TearMask.w <= 0.01) untornDist = min(untornDist, uv.y);
                if (_CornerRound > 0.005) untornDist = min(untornDist, cornerDist);
                float edgeInk = (1.0 - smoothstep(_BorderInk * 0.45, _BorderInk, untornDist));
                col = lerp(col, float3(0.06, 0.06, 0.08), edgeInk * 0.82);

                // Rough fibrous bright paper strip + dark micro-shadow along torn edges
                float tearFiber = 1.0 - smoothstep(0.0, 0.036, tearDist);
                float tearShadow = smoothstep(0.018, 0.055, tearDist) * (1.0 - smoothstep(0.055, 0.095, tearDist));
                col = lerp(col, _TearRimColor.rgb, tearFiber * 0.92);
                col *= (1.0 - tearShadow * 0.16);

                // Deep realistic book-gutter crease shadow along u = 0 (tight dark binding seam + soft curved valley falloff!)
                float spineCore = exp(-uv.x * 16.0);
                float spineValley = exp(-uv.x * 4.2);
                float spineShade = saturate(1.0 - _SpineAO * (0.68 * spineCore + 0.36 * spineValley));
                col *= spineShade;

                // Stylized URP directional lighting + bright warm paper subsurface wrap
                float3 N = normalize(IN.normalWS) * (facing >= 0 ? 1.0 : -1.0);
                Light mainLight = GetMainLight();
                float ndl = dot(N, mainLight.direction);
                float wrap = saturate((ndl + 0.65) / 1.65);
                float backTrans = saturate(-ndl) * 0.30;
                float3 lighting = lerp(float3(0.78, 0.79, 0.82), float3(1.10, 1.07, 1.02), wrap) + backTrans * float3(0.96, 0.93, 0.85);
                col *= lighting;

                // Heaven's Door emerald-gold calligraphy write-in wave (crisp ink shimmer, never washes out kanji)
                float sweepCoord = (1.0 - uv.y) * 0.72 + uv.x * 0.28;
                float waveBand = exp(-pow((sweepCoord - _WriteProgress) * 14.0, 2.0));
                float writtenMask = smoothstep(sweepCoord - 0.05, sweepCoord + 0.02, _WriteProgress);
                float pulse = 0.78 + 0.22 * sin(_Phase * 4.5 + uv.y * 6.0);

                // Ink strokes glow emerald-gold as they write in; torn paper fibers glint subtly
                col += _GlowColor.rgb * (inkMask * waveBand * 1.15 + tearFiber * 0.24 * pulse) * _GlowStrength;
                col += _GoldGlow.rgb * (inkMask * waveBand * 0.40 + waveBand * 0.14 + tearFiber * 0.18) * _GlowStrength * writtenMask;

                float fow = SampleFow(IN.positionWS);
                float alpha = saturate(_Alpha * IN.color.a) * fow;
                return half4(col * IN.color.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
