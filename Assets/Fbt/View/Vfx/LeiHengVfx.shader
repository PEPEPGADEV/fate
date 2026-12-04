Shader "Fbt/LeiHengVfx"
{
    Properties
    {
        _MainTex ("Shape Texture", 2D) = "white" {}
        _SecondaryTex ("Secondary Texture", 2D) = "black" {}
        _NoiseTex ("Warp Noise", 2D) = "white" {}
        _DissolveTex ("Dissolve Texture", 2D) = "white" {}
        [HDR] _CoreColor ("Core Color", Color) = (4.2, 3.2, 1.5, 1)
        [HDR] _MidColor ("Mid Color", Color) = (3.4, 0.48, 0.12, 1)
        [HDR] _OuterColor ("Outer Color", Color) = (1.9, 0.06, 0.22, 1)
        _Progress ("Progress (0..1)", Range(0.0, 1.0)) = 0.25
        _Phase ("Unit Clock Phase", Float) = 0.0
        _Intensity ("Intensity", Range(0.0, 6.0)) = 1.45
        _Alpha ("Alpha Multiplier", Range(0.0, 2.0)) = 1.0
        _DissolveAmount ("Dissolve Amount", Range(0.0, 1.2)) = 0.0
        _NoiseParams ("Noise (ScaleX, ScaleY, ScrollX, ScrollY)", Vector) = (1.5, 1.5, 0.4, -0.8)
        _WarpStrength ("Noise Warp Strength", Range(0.0, 0.4)) = 0.08
        _RingParams ("Ring (Radius, Thickness, Shatter, CoreFill)", Vector) = (0.72, 0.09, 0.0, 0.35)
        _Mode ("Mode (0=Fire/Shape, 1=GroundCrater, 2=Charge/SonicRing, 3=Sprite/Eye, 4=JetPlume)", Float) = 0.0
        _UseLumaAlpha ("Use Luminance As Alpha", Float) = 1.0
        _SrcBlend ("Src Blend", Float) = 5
        _DstBlend ("Dst Blend", Float) = 1
        _ZOffset ("Depth Bias", Float) = 0.0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+52" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "LeiHengVfx"
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset [_ZOffset], [_ZOffset]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);      SAMPLER(sampler_MainTex);
            TEXTURE2D(_SecondaryTex); SAMPLER(sampler_SecondaryTex);
            TEXTURE2D(_NoiseTex);     SAMPLER(sampler_NoiseTex);
            TEXTURE2D(_DissolveTex);  SAMPLER(sampler_DissolveTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _SecondaryTex_ST;
                float4 _NoiseTex_ST;
                float4 _DissolveTex_ST;
                float4 _CoreColor;
                float4 _MidColor;
                float4 _OuterColor;
                float _Progress;
                float _Phase;
                float _Intensity;
                float _Alpha;
                float _DissolveAmount;
                float4 _NoiseParams;
                float _WarpStrength;
                float4 _RingParams;
                float _Mode;
                float _UseLumaAlpha;
                float _SrcBlend;
                float _DstBlend;
                float _ZOffset;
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
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posOS = IN.positionOS.xyz;
                if (_Mode > 3.5)
                {
                    // IN.normalOS stores each nozzle's exact local bore center so length/width surge never drifts off the golden vents.
                    float3 mouth = IN.normalOS;
                    float3 rel = posOS - mouth;
                    float3 jetDir = float3(0.9975, 0.0, 0.0705);
                    float along = dot(rel, jetDir);
                    float3 perp = rel - jetDir * along;
                    float lScale = max(0.25, _RingParams.x);
                    float wScale = max(0.25, _RingParams.y);
                    posOS = mouth + jetDir * (along * lScale) + perp * wScale;
                }
                OUT.positionCS = TransformObjectToHClip(posOS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;
                float p = saturate(_Progress);

                // Mode 4: Supersonic rocket-thruster jet plumes & nozzle bore flares (Tiantui Star's Blade vents)
                if (_Mode > 3.5)
                {
                    float seed = IN.color.r * 13.7;
                    float nozzlePow = max(0.35, IN.color.g);

                    // Nozzle-mouth internal combustion flare cross-cards (IN.color.b > 0.5)
                    if (IN.color.b > 0.5)
                    {
                        float2 c = uv * 2.0 - 1.0;
                        float r2 = dot(c, c);
                        float pulse = 0.86 + 0.18 * sin(_Phase * 24.0 + seed * 11.0);
                        float core = exp(-r2 * 6.5) * pulse;
                        float halo = exp(-r2 * 2.2) * 0.65 * pulse;
                        float edge = smoothstep(1.0, 0.42, sqrt(r2));
                        float m = saturate((core + halo) * edge);
                        if (_DstBlend > 1.5)
                        {
                            float3 bCol = lerp(_OuterColor.rgb, _MidColor.rgb, saturate(core * 1.1));
                            return half4(bCol, saturate(m * 0.72 * _Alpha));
                        }
                        float3 col = lerp(_OuterColor.rgb, _MidColor.rgb, saturate(halo * 1.2 + core * 0.5));
                        col = lerp(col, _CoreColor.rgb, smoothstep(0.32, 0.88, core));
                        float alpha = saturate(m * _Alpha);
                        return half4(col * (_Intensity * nozzlePow) * alpha, alpha);
                    }

                    // Longitudinal supersonic rocket jet plume (u = 0 at nozzle mouth -> 1 at exhaust tail, v = 0..1 width)
                    float u = uv.x;
                    float v = uv.y;
                    float dAxis = abs(v - 0.5) * 2.0;

                    float2 nUv1 = float2(u * _NoiseParams.x - _Phase * _NoiseParams.z + seed, v * _NoiseParams.y + seed * 0.63);
                    float flow1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nUv1).r;
                    float2 nUv2 = float2(u * (_NoiseParams.x * 1.65) - _Phase * (_NoiseParams.z * 1.48) + seed * 1.41, v * 1.55 - _Phase * 0.35);
                    float flow2 = SAMPLE_TEXTURE2D(_DissolveTex, sampler_DissolveTex, nUv2).r;

                    // Independent per-nozzle thrust length surge
                    float lenPulse = 0.84 + 0.14 * sin(_Phase * 18.0 + seed * 7.3) + (flow2 - 0.5) * 0.24;
                    float uEff = saturate(u / max(0.50, lenPulse));

                    float2 sUv = saturate(float2(uEff, v + (flow1 - 0.5) * _WarpStrength * (0.4 + uEff)));
                    half3 sRgb = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, sUv).rgb;
                    float streak = max(sRgb.r, max(sRgb.g, sRgb.b));

                    // Narrow high-pressure nozzle exit flaring into roaring turbulent exhaust tail
                    float coreW = lerp(0.24, 0.36, uEff);
                    float plumeW = lerp(0.46, 0.82, pow(uEff, 0.72));
                    float coreBeam = exp(-pow(dAxis / coreW, 2.0)) * smoothstep(0.94, 0.04, uEff);
                    float machWave = 0.55 + 0.45 * pow(saturate(sin(u * 26.0 - _Phase * 22.0 + seed * 5.0)), 2.0);
                    float machCore = exp(-pow(dAxis / 0.28, 2.0)) * smoothstep(0.40, 0.03, uEff) * machWave;

                    float rawPlume = exp(-pow(dAxis / plumeW, 2.0)) * smoothstep(1.0, 0.10, uEff) * (0.48 + 0.68 * flow1 + 0.34 * flow2);
                    float tailCut = lerp(0.06, 0.66, uEff * uEff);
                    float flameTongue = smoothstep(tailCut, tailCut + 0.26, rawPlume * (0.62 + 0.58 * streak));

                    float entryFade = smoothstep(0.0, 0.045, u);
                    float borderClean = entryFade * smoothstep(1.0, 0.82, u) * smoothstep(1.0, 0.74, dAxis);

                    if (_DstBlend > 1.5)
                    {
                        float backAlpha = saturate((flameTongue * 0.76 + coreBeam * 0.42) * borderClean * _Alpha * 0.74);
                        float3 backCol = lerp(_OuterColor.rgb, _MidColor.rgb, saturate(coreBeam * 0.85 + machCore * 0.55));
                        return half4(backCol, backAlpha);
                    }

                    float heat = saturate(machCore * 1.20 + coreBeam * (0.82 + 0.35 * flow1) * (1.0 - 0.50 * uEff) + flameTongue * 0.36);
                    float3 col = lerp(_OuterColor.rgb, _MidColor.rgb, smoothstep(0.10, 0.52, heat));
                    col = lerp(col, _CoreColor.rgb, smoothstep(0.60, 0.96, heat));
                    float alpha = saturate((flameTongue * 0.64 + coreBeam * 0.88 + machCore * 0.95) * borderClean * _Alpha);
                    col *= _Intensity * nozzlePow;
                    return half4(col * alpha, alpha);
                }

                // Mode 3: Clean sprite / Tigermark shell casing / eye-light trail / glyph / spark
                if (_Mode > 2.5)
                {
                    float2 sUv = uv + float2(_NoiseParams.z, _NoiseParams.w) * _Phase;
                    half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                    float luma = max(tex.r, max(tex.g, tex.b));
                    float mask = _UseLumaAlpha > 0.5 ? luma : tex.a;
                    if (_WarpStrength > 0.001)
                    {
                        float n = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, sUv * _NoiseParams.xy).r;
                        mask *= lerp(0.55, 1.35, n);
                    }
                    float alpha = saturate(mask * IN.color.a * _Alpha * (1.0 - _DissolveAmount));
                    float3 col = (_UseLumaAlpha > 0.5
                        ? lerp(_OuterColor.rgb, _CoreColor.rgb, saturate(luma * 1.25))
                        : tex.rgb * _CoreColor.rgb) * IN.color.rgb * _Intensity;
                    return half4(_DstBlend < 1.5 ? col * alpha : col, alpha);
                }

                // Mode 2: Expanding/contracting Limbus ChargeEnd1 / SKL5_Charge / Sonic Wave Ring
                if (_Mode > 1.5)
                {
                    float2 c = uv * 2.0 - 1.0;
                    float r = length(c);
                    float ang = atan2(c.y, c.x);

                    float ringR = _RingParams.x;
                    float ringW = max(0.022, _RingParams.y);
                    float shatter = _RingParams.z;
                    float coreFill = _RingParams.w;

                    float2 nUv = float2(ang * 0.47746 + _Phase * _NoiseParams.z, r * _NoiseParams.y - _Phase * _NoiseParams.w);
                    float n = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nUv).r;
                    // Normalize dissolve noise (fx_t_noise_31_hw peaks ~0.71) so shatter spans full 0..1 cleanly!
                    float dRaw = SAMPLE_TEXTURE2D(_DissolveTex, sampler_DissolveTex, float2(ang * 0.955, r * 1.8 - _Phase * 1.1)).r;
                    float d = saturate(dRaw * 1.35);

                    float dist = abs(r - (ringR + (n - 0.5) * _WarpStrength));
                    float ring = exp(-pow(dist / ringW, 2.0));
                    float thinHalo = exp(-pow(dist / (ringW * 2.8), 2.0)) * 0.55;

                    // Shatter ring into crisp curved arcs late in life (exact FX_Mon_Cp8_NH_ChargeEnd1 f6..f13!)
                    float arcBreak = smoothstep(shatter - 0.16, shatter + 0.16, d);
                    float ringMask = (ring + thinHalo) * lerp(1.0, arcBreak, saturate(shatter * 1.25));

                    // Churning plasma core inside charge ring
                    float inner = smoothstep(ringR * 0.88, 0.06, r) * coreFill * smoothstep(0.24, 0.82, n * 0.60 + d * 0.55);
                    float outerFade = smoothstep(1.0, 0.88, r);

                    float energy = saturate((ringMask + inner) * outerFade);
                    float alpha = saturate(energy * IN.color.a * _Alpha);
                    if (_DstBlend > 1.5)
                    {
                        // Alpha-blended rich crimson-magenta backing so rings pop boldly on bright daytime Fuyuki!
                        float3 backCol = lerp(_OuterColor.rgb * 0.42, _MidColor.rgb * 0.85, saturate(ring + inner * 0.8));
                        return half4(backCol, saturate(alpha * 0.92));
                    }
                    float3 col = lerp(_OuterColor.rgb, _MidColor.rgb, saturate(ringMask * 0.85 + inner));
                    col = lerp(col, _CoreColor.rgb, smoothstep(0.55, 0.95, ring + inner * 0.65));
                    col *= _Intensity * IN.color.rgb;
                    return half4(col * alpha, alpha);
                }

                // Mode 1: Ground Crater & Molten Scorched Cracks (Fx_T_Shape_Crack_03 + Crack_03_Color — RGB luminance ONLY!)
                if (_Mode > 0.5)
                {
                    float2 c = uv * 2.0 - 1.0;
                    float r = length(c);
                    float radialFade = smoothstep(0.98, 0.68, r);

                    half3 crackRgb = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;
                    half3 bevelRgb = SAMPLE_TEXTURE2D(_SecondaryTex, sampler_SecondaryTex, uv).rgb;
                    float n = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv * _NoiseParams.xy - float2(0.0, _Phase * 0.22)).r;

                    // Strictly luminance (Crack_03 PNG has opaque alpha A=242..255!)
                    float fissure = saturate(max(crackRgb.r, max(crackRgb.g, crackRgb.b)) * 1.25) * radialFade;
                    float bevel = saturate(max(bevelRgb.r, max(bevelRgb.g, bevelRgb.b)) * 1.25) * radialFade;
                    float pulse = 0.84 + 0.16 * sin(_Phase * 6.5 + r * 5.0);

                    float heat = (1.0 - smoothstep(0.18, 0.92, p)) * (0.68 + 0.50 * n) * pulse;
                    float fadeOut = 1.0 - smoothstep(0.64, 1.0, p);

                    if (_DstBlend > 1.5)
                    {
                        // Alpha-blended charred black impact depression + dark fracture outlines (gives huge contrast!)
                        float scorchDisc = smoothstep(0.84, 0.12, r) * (0.40 + 0.38 * n) * 0.66;
                        float darkAlpha = saturate((scorchDisc + fissure * 0.92 + bevel * 0.60) * fadeOut * IN.color.a * _Alpha);
                        float3 darkCol = lerp(float3(0.03, 0.008, 0.015), _OuterColor.rgb * 0.45, saturate(fissure * heat));
                        return half4(darkCol, darkAlpha);
                    }

                    // Additive blazing molten crimson-magenta crack fissures ONLY along the fracture web!
                    float glow = saturate((fissure * (0.85 + 1.25 * heat) + bevel * 0.55 * heat) * fadeOut);
                    float3 col = lerp(_OuterColor.rgb, _MidColor.rgb, saturate(fissure * 0.85 + heat * 0.45));
                    col = lerp(col, _CoreColor.rgb, smoothstep(0.58, 0.96, fissure * heat));
                    float alpha = saturate(glow * IN.color.a * _Alpha);
                    col *= _Intensity * IN.color.rgb;
                    return half4(col * alpha, alpha);
                }

                // Mode 0: Noise-warped & dissolved Limbus Flame / Smoke / Wind / Impact Burst (RGB luminance!)
                float2 flowUv = uv * _NoiseParams.xy + float2(_NoiseParams.z, _NoiseParams.w) * _Phase;
                float nSample = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, flowUv).r;
                float2 warpedUv = saturate(uv + (nSample - 0.5) * _WarpStrength);
                half4 shape = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, warpedUv);
                float luma = max(shape.r, max(shape.g, shape.b));
                float baseMask = _UseLumaAlpha > 0.5 ? luma : shape.a;

                // Strictly zero outside sprite silhouette + gentle edge feather so UV-warped quads NEVER show box edges!
                float borderFeather = smoothstep(0.0, 0.06, uv.x) * smoothstep(0.0, 0.06, 1.0 - uv.x)
                                    * smoothstep(0.0, 0.06, uv.y) * smoothstep(0.0, 0.06, 1.0 - uv.y);
                baseMask *= borderFeather;
                float shapeAlpha = smoothstep(0.04, 0.24, baseMask);

                float dRaw = SAMPLE_TEXTURE2D(_DissolveTex, sampler_DissolveTex, uv * (_NoiseParams.xy * 1.15) - float2(0.0, _Phase * 0.65)).r;
                float dSample = saturate(dRaw * 1.35);
                float dThreshold = max(0.02, _DissolveAmount);
                float dissolveEdge = smoothstep(dThreshold - 0.12, dThreshold + 0.16, baseMask * (0.52 + 0.72 * dSample)) * shapeAlpha;
                float hotRim = saturate(smoothstep(dThreshold - 0.05, dThreshold + 0.12, baseMask * dSample)
                                        - smoothstep(dThreshold + 0.12, dThreshold + 0.34, baseMask * dSample)) * shapeAlpha;

                // Rich Limbus fire gradient: deep crimson outer -> vivid scarlet/orange mid -> hot core only at peaks!
                float heatVal = saturate(baseMask * 0.62 + nSample * 0.32 + hotRim * 0.30);
                float3 col = lerp(_OuterColor.rgb, _MidColor.rgb, smoothstep(0.18, 0.66, heatVal));
                col = lerp(col, _CoreColor.rgb, smoothstep(0.72, 0.98, heatVal));

                float alpha = saturate(dissolveEdge * IN.color.a * _Alpha);
                col *= (_Intensity * 0.72) * IN.color.rgb;
                return half4(_DstBlend < 1.5 ? col * alpha : col, alpha);
            }
            ENDHLSL
        }
    }
}
