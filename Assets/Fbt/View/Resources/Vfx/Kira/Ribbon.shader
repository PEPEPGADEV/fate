Shader "Fbt/KiraRibbon"
{
    Properties
    {
        _NoiseTex ("Flow Noise", 2D) = "gray" {}
        _Phase ("Time Phase", Float) = 0.0
        _Intensity ("HDR Intensity", Range(0.0, 4.0)) = 1.05
        _Alpha ("Alpha", Range(0.0, 2.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+48"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "KiraRibbon"
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            float _MapNightShare;

            CBUFFER_START(UnityPerMaterial)
                float _Phase;
                float _Intensity;
                float _Alpha;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                // uv0 = (u: 0=head .. 1=tail, v: 0..1 across width, age01: 0..1, style: 0=GoldCoin, 1=StandMagenta, 2=BubbleAir, 3=TimeGold)
                float4 uv0 : TEXCOORD0;
                // uv1 = (arcMeters, seed, cover: 0=additive..1=opaqueSheath, boost)
                float4 uv1 : TEXCOORD1;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv0 : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
                float4 color : COLOR;
                float fogFactor : TEXCOORD2;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv0 = IN.uv0;
                OUT.uv1 = IN.uv1;
                OUT.color = IN.color;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float u = saturate(IN.uv0.x);     // 0 at head, 1 at tail
                float v = IN.uv0.y;               // 0..1 across width
                float age = saturate(IN.uv0.z);   // 0 fresh, 1 dying
                float style = IN.uv0.w;

                float arcDist = IN.uv1.x;
                float seed = IN.uv1.y;
                float coverIn = saturate(IN.uv1.z);
                float boost = max(0.25, IN.uv1.w);
                float night = saturate(_MapNightShare);

                float dCenter = (v - 0.5) * 2.0;
                float absD = abs(dCenter);

                // Dual-scale high-speed aerodynamic silk streaks + glittering sparkle grain!
                float flowSpd = style > 1.5 && style < 2.5 ? 3.8 : 7.0;
                float2 n1Uv = float2(arcDist * 0.45 - _Phase * flowSpd + seed * 3.7, v * 1.45 + seed * 1.9);
                float2 n2Uv = float2(arcDist * 1.35 - _Phase * (flowSpd * 1.5) + seed * 7.3, v * 3.10 - seed * 2.3);
                float n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, n1Uv).r;
                float n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, n2Uv).g;
                float streakNoise = saturate(n1 * 0.58 + n2 * 0.54);

                // Feathered calligraphic head entry (ZERO blunt cap!) & sweeping silky taper to tail.
                float headEntry = smoothstep(0.0, 0.11, u);
                float tailFade = pow(saturate(1.0 - u), 1.32);
                float ageFade = pow(saturate(1.0 - age), 1.22);
                float life = headEntry * tailFade * ageFade;
                if (life <= 0.002) return half4(0, 0, 0, 0);

                // Sleek jewel-teardrop ribbon profile: pinches cleanly behind the coin edge, swells smoothly, tapers to a fine silk wisp!
                float headPinch = lerp(0.52, 1.0, smoothstep(0.0, 0.16, u));
                float widthEnv = headPinch * lerp(0.88, 0.08, pow(u, 0.62)) * lerp(1.0, 0.52, age);
                float wNorm = absD / max(0.04, widthEnv);

                // Crisp champagne-gold central filament + lush silky flowing longitudinal gold strands!
                float headHot = exp(-u * 3.2) * headEntry;
                float coreW = lerp(0.16, 0.055, u) * (1.0 + 0.30 * headHot);
                float core = exp(-pow(absD / max(0.02, coreW), 2.0)) * (0.86 + 0.34 * headHot);
                float body = exp(-pow(wNorm / 0.68, 2.0)) * (0.48 + 0.78 * pow(streakNoise, 1.10));

                // Twin silky helical gleam threads dancing along the spinning coin arc!
                float spinFreq = style < 0.5 ? 3.8 : 2.6;
                float hPhase = arcDist * spinFreq - _Phase * 15.0 + seed * 6.28318;
                float sH = sin(hPhase);
                float cH = cos(hPhase);
                float helixAmp = lerp(0.24, 0.68, smoothstep(0.04, 0.45, u)) * widthEnv;
                float strandA = exp(-pow((dCenter - sH * helixAmp) / 0.072, 2.0)) * lerp(0.28, 1.0, cH * 0.5 + 0.5);
                float strandB = exp(-pow((dCenter + sH * helixAmp) / 0.072, 2.0)) * lerp(0.28, 1.0, -cH * 0.5 + 0.5);
                float helix = (strandA + strandB) * (0.50 + 0.62 * n2) * smoothstep(0.06, 0.20, u);

                // Shimmering golden stardust flecks dancing inside the wake!
                float glitter = pow(saturate(n1 * n2 * 1.55), 3.8) * body * 2.5;

                float edgeClean = smoothstep(1.0, 0.72, absD);
                float erodeCut = lerp(0.06, 0.62, saturate(u * 0.54 + age * 0.60));
                float rawMask = (body * 0.86 + core * 0.90 + helix * 0.84) * edgeClean;
                float eroded = smoothstep(erodeCut, erodeCut + 0.26, rawMask + (n1 - 0.34) * 0.36);

                // Deeply saturated, ACES-safe palettes (luxurious 24k gold silk — ZERO blunt pink cap, ZERO white-out!):
                // 0 = Gold Coin Throw: delicate warm bronze contrast -> molten amber -> rich 24k gold silk -> champagne-gold core & gleam threads!
                // 1 = Killer Queen Stand Wake: deep royal plum sheath -> vivid electric rose-magenta -> warm rose-gold core
                // 2 = Stray Cat Air Stream: airy translucent cyan-lavender iridescent wind silk
                // 3 = Bites the Dust Time Ribbon: deep purple sheath -> antique gold -> radiant gold core
                float3 sheathCol, outerCol, midCol, coreCol, helixTint;
                if (style < 0.5)
                {
                    sheathCol = float3(0.34, 0.13, 0.015);
                    outerCol  = float3(1.42, 0.56, 0.04);
                    midCol    = float3(2.05, 1.24, 0.10);
                    coreCol   = float3(2.75, 2.12, 0.44);
                    helixTint = float3(2.38, 1.56, 0.32); // Gleaming champagne-gold spin ribbons!
                }
                else if (style < 1.5)
                {
                    sheathCol = float3(0.20, 0.02, 0.28);
                    outerCol  = float3(1.25, 0.12, 0.98);
                    midCol    = float3(2.05, 0.30, 1.32);
                    coreCol   = float3(2.55, 1.28, 1.72);
                    helixTint = float3(2.25, 1.42, 0.22);
                }
                else if (style < 2.5)
                {
                    sheathCol = float3(0.05, 0.16, 0.28);
                    float irid = sin(arcDist * 1.8 - _Phase * 4.5 + v * 5.0) * 0.5 + 0.5;
                    outerCol  = lerp(float3(0.24, 1.02, 1.38), float3(0.92, 0.42, 1.38), irid);
                    midCol    = float3(0.64, 1.40, 1.68);
                    coreCol   = float3(1.55, 1.98, 2.20);
                    helixTint = float3(1.38, 0.88, 1.68);
                }
                else
                {
                    sheathCol = float3(0.18, 0.04, 0.26);
                    outerCol  = float3(1.05, 0.24, 1.24);
                    midCol    = float3(1.98, 1.26, 0.16);
                    coreCol   = float3(2.55, 2.02, 0.48);
                    helixTint = float3(2.15, 1.42, 0.22);
                }

                float energy = saturate(core * 0.95 + body * 0.58 + glitter * 0.48);
                float3 glowCol = lerp(outerCol, midCol, smoothstep(0.12, 0.52, energy));
                glowCol = lerp(glowCol, coreCol, smoothstep(0.64, 0.96, core * 1.05 + glitter * 0.68));
                glowCol = lerp(glowCol, helixTint, saturate(helix * 0.58 * (1.0 - core)));
                glowCol *= IN.color.rgb * (_Intensity * boost * lerp(1.02, 0.88, night));

                // Rich translucent bronze-amber contrast backing so golden silk pops luxuriously in bright daylight!
                float sheathMask = smoothstep(0.10, 0.48, rawMask) * eroded;
                float cover = saturate(sheathMask * coverIn * lerp(0.76, 0.26, night) * life * IN.color.a);
                float glowA = saturate((core * 0.96 + body * 0.68 + helix * 0.85 + glitter * 0.68) * eroded * life * IN.color.a * _Alpha);

                float3 premulRgb = sheathCol * cover + glowCol * glowA;
                premulRgb = MixFogColor(premulRgb, unity_FogColor.rgb * cover, IN.fogFactor);
                return half4(premulRgb, cover);
            }
            ENDHLSL
        }
    }
}
