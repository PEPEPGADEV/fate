Shader "Fbt/LeiHengSlash"
{
    Properties
    {
        _ShapeTex ("Slash Shape", 2D) = "white" {}
        _NoiseTex ("Flow Noise", 2D) = "white" {}
        _DissolveTex ("Dissolve Noise", 2D) = "white" {}
        _GlyphTex ("Calligraphy Glyphs", 2D) = "black" {}
        [HDR] _CoreColor ("Core Color", Color) = (4.5, 3.9, 2.3, 1)
        [HDR] _MidColor ("Mid Flame Color", Color) = (3.6, 0.72, 0.10, 1)
        [HDR] _EdgeColor ("Outer Crimson Color", Color) = (2.4, 0.08, 0.18, 1)
        _DarkColor ("Soot Outer Rim", Color) = (0.10, 0.01, 0.02, 0.92)
        _Progress ("Progress (0..1)", Range(0.0, 1.0)) = 0.25
        _Phase ("Unit Clock Phase", Float) = 0.0
        _Intensity ("Intensity", Range(0.0, 5.0)) = 1.4
        _GlyphIntensity ("Glyph Intensity", Range(0.0, 4.0)) = 0.55
        _GlyphTiles ("Glyph UV Tiles", Vector) = (4.5, 1.35, 0.0, 0.0)
        _NoiseScale ("Noise Scale & Scroll", Vector) = (3.2, 1.6, 2.2, -0.5)
        _PassMode ("Pass Mode (0=Additive Flame, 1=Dark Soot Rim)", Float) = 0.0
        _SrcBlend ("Src Blend", Float) = 5
        _DstBlend ("Dst Blend", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+55" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "LeiHengSlash"
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ _LH_SLASH_ADD _LH_SLASH_DARK
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_ShapeTex);    SAMPLER(sampler_ShapeTex);
            TEXTURE2D(_NoiseTex);    SAMPLER(sampler_NoiseTex);
            TEXTURE2D(_DissolveTex); SAMPLER(sampler_DissolveTex);
            TEXTURE2D(_GlyphTex);    SAMPLER(sampler_GlyphTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _ShapeTex_ST;
                float4 _NoiseTex_ST;
                float4 _DissolveTex_ST;
                float4 _GlyphTex_ST;
                float4 _CoreColor;
                float4 _MidColor;
                float4 _EdgeColor;
                float4 _DarkColor;
                float _Progress;
                float _Phase;
                float _Intensity;
                float _GlyphIntensity;
                float4 _GlyphTiles;
                float4 _NoiseScale;
                float _PassMode;
                float _SrcBlend;
                float _DstBlend;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // uv.x = along arc (0 = tail, 1 = leading blade head)
                // uv.y = radial width (0 = inner flame wake, 1 = outer razor cutting edge)
                float u = IN.uv.x;
                float v = IN.uv.y;
                float p = saturate(_Progress);

                // Fast whip sweep of leading tip (0..0.18), then tail erodes smoothly forward (0.12..1.0)
                float headPos = saturate(p * 5.2 + 0.20);
                float tailPos = smoothstep(0.08, 0.96, p) * 0.92;
                float arcHeadMask = 1.0 - smoothstep(headPos - 0.10, headPos + 0.01, u);
                float arcTailMask = smoothstep(tailPos - 0.16, tailPos + 0.12, u);
                float arcMask = arcHeadMask * arcTailMask;

                // True tapered scythe-crescent envelope (zero rectangular wedge cuts!)
                float endFeather = smoothstep(0.0, 0.24, u) * smoothstep(1.0, 0.84, u);
                float innerFlameCut = lerp(0.58, 0.10, pow(u, 0.72));
                float radialEnv = smoothstep(innerFlameCut, innerFlameCut + 0.36, v) * smoothstep(1.0, 0.86, v);

                // Turbulent flame swirl + directional streak dissolve
                float2 nUv = float2(u * _NoiseScale.x - _Phase * _NoiseScale.z, v * _NoiseScale.y + _Phase * _NoiseScale.w);
                float flow = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nUv).r;
                float2 dUv = float2(u * 2.5 - _Phase * 2.8, v * 1.4 + (flow - 0.5) * 0.25);
                float dissolve = SAMPLE_TEXTURE2D(_DissolveTex, sampler_DissolveTex, dUv).r;

                // Sample Limbus slash silhouette (white-on-black RGB -> luma only)
                float2 sUv = float2(saturate(1.0 - u), saturate(v + (flow - 0.5) * 0.16));
                half3 sCol = SAMPLE_TEXTURE2D(_ShapeTex, sampler_ShapeTex, sUv).rgb;
                float shapeSample = max(sCol.r, max(sCol.g, sCol.b));

                // Combine Limbus sprite with tapered outer razor profile
                float razorBand = smoothstep(0.68, 0.93, v) * smoothstep(1.0, 0.91, v) * smoothstep(0.10, 0.55, u) * smoothstep(1.0, 0.90, u);
                float bodyMask = saturate(shapeSample * 0.95 * radialEnv * endFeather + razorBand * 0.92) * arcMask;

                // Shred trailing body into ragged fire streaks over lifetime (multiply by smoothstep(0, 0.12, bodyMask)
                // so cut=0 early in life never leaks a faint mesh-border tint where bodyMask == 0!)
                float cut = smoothstep(0.22, 1.0, p) * 0.95;
                float noiseMod = lerp(0.50 + 0.80 * dissolve, 1.0, razorBand * 0.65);
                float eroded = smoothstep(cut - 0.16, cut + 0.18, bodyMask * noiseMod) * smoothstep(0.0, 0.12, bodyMask);

                // Blazing white-gold leading blade crescent (Trail_Base signature!)
                float razorEdge = razorBand * arcMask * smoothstep(0.25, 0.85, u) * (1.0 - smoothstep(0.45, 0.95, p));

                // Subtle small calligraphic glyphs etched along the dark-crimson inner flame wake
                float glyphMask = 0.0;
                if (_GlyphIntensity > 0.01)
                {
                    float2 gUv = float2(u * _GlyphTiles.x - p * 0.25, saturate((v - 0.16) * 1.65) * _GlyphTiles.y);
                    half3 gCol = SAMPLE_TEXTURE2D(_GlyphTex, sampler_GlyphTex, gUv).rgb;
                    float gSample = max(gCol.r, max(gCol.g, gCol.b));
                    float gBand = smoothstep(0.16, 0.34, v) * smoothstep(0.76, 0.52, v) * endFeather * arcMask;
                    glyphMask = gSample * gBand * eroded * smoothstep(0.88, 0.18, p);
                }

                float lifeFade = (1.0 - smoothstep(0.66, 1.0, p)) * IN.color.a;

                #if !defined(_LH_SLASH_ADD)
                #if !defined(_LH_SLASH_DARK)
                if (_PassMode > 0.5)
                #endif
                {
                    // Pass 1: Deep charcoal-crimson ink/soot silhouette backing (creates razor daytime contrast!)
                    float sootAlpha = saturate(eroded * (0.78 + 0.30 * flow) + razorEdge * 0.55) * _DarkColor.a * lifeFade;
                    float3 sootCol = lerp(_DarkColor.rgb, _EdgeColor.rgb * 0.32, saturate(flow * 0.5 + glyphMask * 0.6));
                    return half4(sootCol, sootAlpha);
                }
                #endif

                #if !defined(_LH_SLASH_DARK)
                // Pass 0: Blazing additive Limbus white-gold razor -> molten orange -> deep crimson fire
                float heat = saturate(razorEdge * 1.45 + eroded * (0.35 + 0.70 * flow) * pow(v, 0.75));
                float3 col = lerp(_EdgeColor.rgb, _MidColor.rgb, smoothstep(0.18, 0.56, heat));
                col = lerp(col, _CoreColor.rgb, smoothstep(0.58, 0.90, heat));

                // Subtle crimson-gold calligraphy glints embedded in the flame wake
                col += lerp(_EdgeColor.rgb, _MidColor.rgb, 0.45) * (glyphMask * _GlyphIntensity * 0.55);

                float alpha = saturate((eroded * (0.44 + 0.42 * flow) + razorEdge * 0.88) * lifeFade);
                col *= _Intensity * IN.color.rgb;
                return half4(_SrcBlend < 1.5 ? col * alpha : col, alpha);
                #endif
            }
            ENDHLSL
        }
    }
}
