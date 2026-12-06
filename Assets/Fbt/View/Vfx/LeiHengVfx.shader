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
        _Mode ("Mode (0=Fire/Shape, 1=GroundCrater, 2=Charge/SonicRing, 3=Sprite/Eye, 4=JetPlume, 5=SwordJetTrail)", Float) = 0.0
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
            #pragma multi_compile_local _ _LH_MODE_FIRE _LH_MODE_CRATER _LH_MODE_RING _LH_MODE_SPRITE _LH_MODE_JET _LH_MODE_TRAIL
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
                float2 uv2 : TEXCOORD1;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 uv2 : TEXCOORD1;
                float4 color : COLOR;
            };

            #if !defined(_LH_MODE_FIRE) && !defined(_LH_MODE_CRATER) && !defined(_LH_MODE_RING) && !defined(_LH_MODE_SPRITE) && !defined(_LH_MODE_JET) && !defined(_LH_MODE_TRAIL)
                #define LH_MODE_FALLBACK 1
            #endif

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posOS = IN.positionOS.xyz;
                #if defined(_LH_MODE_JET) || defined(LH_MODE_FALLBACK)
                #if defined(LH_MODE_FALLBACK)
                if (_Mode > 3.5 && _Mode < 4.5)
                #endif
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
                #endif
                OUT.positionCS = TransformObjectToHClip(posOS);
                #if defined(_LH_MODE_TRAIL)
                    OUT.uv = IN.uv;
                #elif defined(LH_MODE_FALLBACK)
                    OUT.uv = _Mode > 4.5 ? IN.uv : TRANSFORM_TEX(IN.uv, _MainTex);
                #else
                    OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                #endif
                OUT.uv2 = IN.uv2;
                OUT.color = IN.color;
                return OUT;
            }

            half4 OutputLeiHengColor(float3 col, float alpha)
            {
                return half4(_SrcBlend < 1.5 ? col * alpha : col, alpha);
            }

            #if defined(_LH_MODE_TRAIL) || defined(LH_MODE_FALLBACK)
            // Mode 5: Razor-straight world-space supersonic dash jet-line (matches Mode 4 Gunblade thruster plumes!)
            // uv.x = normAge (0 at dash head -> 1 at dying tail), uv.y = 0..1 across width
            // uv2.x = world-space arc distance in meters (increases toward head), uv2.y = per-strip seed
            // color = (savageMix, heatBoost, steelMix, endFade)
            half4 EvalModeTrail(Varyings IN, float2 uv)
            {
                float age = saturate(uv.x);
                float v = uv.y;
                float dAxis = abs(v - 0.5) * 2.0;
                float arcDist = IN.uv2.x;
                float seed = IN.uv2.y * 13.7;
                float savageMix = saturate(IN.color.r);
                float heatBoost = max(0.30, IN.color.g);
                float steelMix = saturate(IN.color.b);
                float endFade = saturate(IN.color.a);

                // High-speed longitudinal jet exhaust streaks (stretched straight along the dash axis — ZERO sideways wobble!)
                float flowSpeed = lerp(_NoiseParams.z, _NoiseParams.z * 1.25, savageMix);
                float2 nUv1 = float2(arcDist * _NoiseParams.x + _Phase * flowSpeed + seed, v * _NoiseParams.y + seed * 0.63);
                float flow1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nUv1).r;
                float2 nUv2 = float2(arcDist * (_NoiseParams.x * 2.10) + _Phase * (flowSpeed * 1.55) + seed * 1.41, v * (_NoiseParams.y * 1.65));
                float flow2 = SAMPLE_TEXTURE2D(_DissolveTex, sampler_DissolveTex, nUv2).r;

                half3 sRgb = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, float2(0.5, v)).rgb;
                float streak = max(sRgb.r, max(sRgb.g, sRgb.b));

                // Straight blazing central rocket jet + 2 crisp parallel multi-nozzle exhaust filaments (dAxis = 0.44)
                float coreW = lerp(0.14, 0.22, age);
                float coreBeam = exp(-pow(dAxis / coreW, 2.0)) * smoothstep(0.95, 0.16, age);
                float machWave = 0.54 + 0.46 * pow(saturate(sin(arcDist * 5.6 + _Phase * 22.0 + seed * 5.0)), 2.5);
                float machCore = exp(-pow(dAxis / 0.19, 2.0)) * smoothstep(0.84, 0.06, age) * machWave * (1.0 - steelMix * 0.80);

                float sideJet = exp(-pow((dAxis - 0.44) / 0.11, 2.0)) * smoothstep(0.90, 0.10, age) * (0.55 + 0.55 * flow1) * (1.0 - steelMix * 0.70);

                // Straight supersonic flame envelope eroding cleanly into sharp longitudinal fire streaks as age -> 1
                float plumeW = lerp(0.58, 0.76, pow(age, 0.70));
                float rawFlame = (exp(-pow(dAxis / plumeW, 2.0)) * (0.52 + 0.64 * flow1 + 0.34 * flow2) * (0.55 + 0.55 * streak))
                               + sideJet * 0.65;
                float tailCut = lerp(0.10, 1.05, pow(age, 1.45));
                float flameTongue = smoothstep(tailCut, tailCut + 0.22, rawFlame);
                float sootHalo = smoothstep(tailCut * 0.82, tailCut * 0.82 + 0.24, rawFlame * 1.15);

                float borderClean = smoothstep(1.0, 0.78, dAxis) * endFade * smoothstep(1.0, 0.88, age);

                // Rich daytime contrast backing matching Gunblade thrusters (Tigermark orange / Savage rose-magenta / empty steel)
                float3 backMid = lerp(lerp(float3(0.96, 0.32, 0.025), float3(0.92, 0.09, 0.34), savageMix), float3(0.30, 0.25, 0.26), steelMix);
                float3 backOut = lerp(lerp(float3(0.24, 0.04, 0.008), float3(0.22, 0.014, 0.07), savageMix), float3(0.10, 0.07, 0.08), steelMix);

                if (_DstBlend > 1.5)
                {
                    float backAlpha = saturate((sootHalo * 0.88 + coreBeam * 0.44 + sideJet * 0.35) * borderClean * _Alpha * lerp(0.92, 0.54, steelMix));
                    float3 backCol = lerp(backOut, backMid, smoothstep(0.10, 0.70, flameTongue * 0.82 + coreBeam * 0.88 + sideJet * 0.45));
                    return half4(backCol, backAlpha);
                }

                // Crisp HDR flame palette matching Mode 4 Gunblade thrusters (rich fiery orange / electric rose-crimson + hot spine)
                float3 coreCol = lerp(lerp(float3(4.20, 2.75, 0.95), float3(4.50, 1.95, 2.55), savageMix), float3(2.35, 2.30, 2.20), steelMix);
                float3 midCol  = lerp(lerp(float3(3.40, 0.56, 0.02), float3(3.65, 0.14, 0.72), savageMix), float3(1.45, 1.12, 0.90), steelMix);
                float3 outCol  = lerp(lerp(float3(2.15, 0.14, 0.01), float3(2.35, 0.03, 0.34), savageMix), float3(0.80, 0.26, 0.18), steelMix);

                float heat = saturate(machCore * 0.88 + coreBeam * (0.72 + 0.24 * flow1) * (1.0 - 0.42 * age) + sideJet * 0.55 + flameTongue * (0.34 + 0.24 * flow2));
                float3 col = lerp(outCol, midCol, smoothstep(0.12, 0.56, heat));
                col = lerp(col, coreCol, smoothstep(0.76, 0.99, heat));
                float alpha = saturate((flameTongue * 0.46 + coreBeam * 0.84 + machCore * 0.92 + sideJet * 0.50) * borderClean * _Alpha);
                col *= _Intensity * heatBoost;
                return OutputLeiHengColor(col, alpha);
            }
            #endif

            #if defined(_LH_MODE_JET) || defined(LH_MODE_FALLBACK)
            // Mode 4: Supersonic rocket-thruster jet plumes & nozzle bore flares (Tiantui Star's Blade vents)
            half4 EvalModeJet(Varyings IN, float2 uv)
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
                    float halo = exp(-r2 * 2.2) * 0.46 * pulse;
                    float edge = smoothstep(1.0, 0.42, sqrt(r2));
                    float m = saturate((core + halo) * edge);
                    if (_DstBlend > 1.5)
                    {
                        float3 bCol = lerp(_OuterColor.rgb, _MidColor.rgb, saturate(core * 1.1));
                        return half4(bCol, saturate(m * 0.72 * _Alpha));
                    }
                    float3 col = lerp(_OuterColor.rgb, _MidColor.rgb, saturate(halo * 1.45 + core * 0.5));
                    col = lerp(col, _CoreColor.rgb, smoothstep(0.32, 0.88, core));
                    float alpha = saturate(m * _Alpha);
                    return OutputLeiHengColor(col * (_Intensity * nozzlePow), alpha);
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
                float alpha = saturate((flameTongue * 0.46 + coreBeam * 0.84 + machCore * 0.95) * borderClean * _Alpha);
                col *= _Intensity * nozzlePow;
                return OutputLeiHengColor(col, alpha);
            }
            #endif

            #if defined(_LH_MODE_SPRITE) || defined(LH_MODE_FALLBACK)
            // Mode 3: Clean sprite / Tigermark shell casing / eye-light trail / glyph / spark
            half4 EvalModeSprite(Varyings IN, float2 uv)
            {
                float2 sUv = uv + float2(_NoiseParams.z, _NoiseParams.w) * _Phase;
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                float luma = max(tex.r, max(tex.g, tex.b));
                float mask = _UseLumaAlpha > 0.5 ? luma * smoothstep(0.02, 0.14, luma) : tex.a;
                if (_WarpStrength > 0.001)
                {
                    float n = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, sUv * _NoiseParams.xy).r;
                    mask *= lerp(0.55, 1.35, n);
                }
                float alpha = saturate(mask * IN.color.a * _Alpha * (1.0 - _DissolveAmount));
                float3 col = (_UseLumaAlpha > 0.5
                    ? lerp(_OuterColor.rgb, _CoreColor.rgb, saturate(luma * 1.25))
                    : tex.rgb * _CoreColor.rgb) * IN.color.rgb * _Intensity * (_DstBlend < 1.5 ? 0.82 : 1.0);
                return OutputLeiHengColor(col, alpha);
            }
            #endif

            #if defined(_LH_MODE_RING) || defined(LH_MODE_FALLBACK)
            // Mode 2: Expanding/contracting Limbus ChargeEnd1 / SKL5_Charge / Sonic Wave Ring
            half4 EvalModeRing(Varyings IN, float2 uv)
            {
                float2 c = uv * 2.0 - 1.0;
                float r2 = dot(c, c);
                float r = sqrt(r2);
                float ang = atan2(c.y, c.x);

                // Seamless analytic polar derivatives avoid mipmap seams across the atan2 +/-PI branch cut.
                float2 dcx = ddx(c);
                float2 dcy = ddy(c);
                float invR2 = 1.0 / max(r2, 0.0025);
                float dAngDx = (c.x * dcx.y - c.y * dcx.x) * invR2;
                float dAngDy = (c.x * dcy.y - c.y * dcy.x) * invR2;
                float drDx = ddx(r);
                float drDy = ddy(r);

                float ringR = _RingParams.x;
                float ringW = max(0.022, _RingParams.y);
                float shatter = _RingParams.z;
                float coreFill = _RingParams.w;

                float freq3 = 0.47746483; // 3 / (2 * PI)
                float freq6 = 0.95492966; // 6 / (2 * PI)
                float2 nUv = float2(ang * freq3 + _Phase * _NoiseParams.z, r * _NoiseParams.y - _Phase * _NoiseParams.w);
                float n = SAMPLE_TEXTURE2D_GRAD(_NoiseTex, sampler_NoiseTex, nUv,
                    float2(dAngDx * freq3, drDx * _NoiseParams.y),
                    float2(dAngDy * freq3, drDy * _NoiseParams.y)).r;
                // Normalize dissolve noise (fx_t_noise_31_hw peaks ~0.71) so shatter spans full 0..1 cleanly!
                float2 dUv = float2(ang * freq6, r * 1.8 - _Phase * 1.1);
                float dRaw = SAMPLE_TEXTURE2D_GRAD(_DissolveTex, sampler_DissolveTex, dUv,
                    float2(dAngDx * freq6, drDx * 1.8),
                    float2(dAngDy * freq6, drDy * 1.8)).r;
                float d = saturate(dRaw * 1.35);

                float dist = abs(r - (ringR + (n - 0.5) * _WarpStrength));
                float ring = exp(-pow(dist / ringW, 2.0));
                float thinHalo = exp(-pow(dist / (ringW * 2.8), 2.0)) * 0.38;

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
                return OutputLeiHengColor(col, alpha);
            }
            #endif

            #if defined(_LH_MODE_CRATER) || defined(LH_MODE_FALLBACK)
            // Mode 1: Ground Crater & Molten Scorched Cracks (Fx_T_Shape_Crack_03 + Crack_03_Color — RGB luminance ONLY!)
            half4 EvalModeCrater(Varyings IN, float2 uv, float p)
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
                float glow = saturate((fissure * (0.72 + 1.05 * heat) + bevel * 0.42 * heat) * fadeOut);
                float3 col = lerp(_OuterColor.rgb, _MidColor.rgb, saturate(fissure * 0.85 + heat * 0.45));
                col = lerp(col, _CoreColor.rgb, smoothstep(0.58, 0.96, fissure * heat));
                float alpha = saturate(glow * IN.color.a * _Alpha);
                col *= _Intensity * IN.color.rgb;
                return OutputLeiHengColor(col, alpha);
            }
            #endif

            #if defined(_LH_MODE_FIRE) || defined(LH_MODE_FALLBACK)
            // Mode 0: Noise-warped & dissolved Limbus Flame / Smoke / Wind / Impact Burst (RGB luminance!)
            half4 EvalModeFire(Varyings IN, float2 uv)
            {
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
                col *= (_Intensity * (_DstBlend < 1.5 ? 0.60 : 0.72)) * IN.color.rgb;
                return OutputLeiHengColor(col, alpha);
            }
            #endif

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;
                #if defined(_LH_MODE_TRAIL)
                    return EvalModeTrail(IN, uv);
                #elif defined(_LH_MODE_JET)
                    return EvalModeJet(IN, uv);
                #elif defined(_LH_MODE_SPRITE)
                    return EvalModeSprite(IN, uv);
                #elif defined(_LH_MODE_RING)
                    return EvalModeRing(IN, uv);
                #elif defined(_LH_MODE_CRATER)
                    return EvalModeCrater(IN, uv, saturate(_Progress));
                #elif defined(_LH_MODE_FIRE)
                    return EvalModeFire(IN, uv);
                #else
                    if (_Mode > 4.5) return EvalModeTrail(IN, uv);
                    if (_Mode > 3.5) return EvalModeJet(IN, uv);
                    if (_Mode > 2.5) return EvalModeSprite(IN, uv);
                    if (_Mode > 1.5) return EvalModeRing(IN, uv);
                    if (_Mode > 0.5) return EvalModeCrater(IN, uv, saturate(_Progress));
                    return EvalModeFire(IN, uv);
                #endif
            }
            ENDHLSL
        }
    }
}
