// Two-pass ordered 3D Heaven's Feel / FUC Shadow-Wave Crown shader for Dark Sakura F & R.
// Pass 0 renders interior/back wall (Cull Front), Pass 1 renders exterior/front wall (Cull Back)
// so front/back shadow walls NEVER flip draw order or flicker with camera angle.
Shader "Fbt/DarkSakuraCrownVfx"
{
    Properties
    {
        _PrimaryColor ("Primary Color", Color) = (0.008, 0.002, 0.006, 0.99)
        _AccentColor ("Accent Color", Color) = (1.80, 0.035, 0.040, 1.0)
        _Progress ("Progress", Range(0, 1)) = 0.25
        _Alpha ("Alpha", Range(0, 1)) = 1.0
        _Seed ("Seed", Float) = 0.0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+17" "RenderType" = "Transparent" }

        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _PrimaryColor;
                half4 _AccentColor;
                half _Progress;
                half _Alpha;
                half _Seed;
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
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half4 color : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise2(float2 p)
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

            float Fbm2(float2 p)
            {
                float v = Noise2(p) * 0.65;
                v += Noise2(p * 2.13 + float2(13.7, -7.3)) * 0.35;
                return v;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.uv = input.uv;
                output.color = (half4)input.color;
                output.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return output;
            }

            half4 EvalCrown(Varyings input, half isFront)
            {
                float ang = input.uv.x * 6.2831853;
                float v = input.uv.y;
                float prog = saturate(_Progress);
                float2 cyl = float2(cos(ang), sin(ang));

                // Asymmetric liquid-shadow whip spires (non-harmonic primes + upward FBM ink tearing — no uniform cartoon teeth).
                float a1 = pow(saturate(sin(ang * 5.0 + _Seed * 1.7) * 0.5 + 0.5), 1.45);
                float a2 = pow(saturate(sin(ang * 11.0 - _Seed * 2.9 + 1.1) * 0.5 + 0.5), 2.10);
                float a3 = pow(saturate(cos(ang * 19.0 + _Seed * 4.3) * 0.5 + 0.5), 2.40);
                float nFlow = Fbm2(cyl * 2.8 + float2(_Seed * 0.7, v * 2.6 - prog * 3.8));
                float nTear = Noise2(cyl * 6.4 + float2(-_Seed * 1.3, v * 5.2 - prog * 5.4));

                float spire = a1 * 0.38 + a2 * 0.36 + a3 * 0.26;
                float crest = lerp(0.20, 0.96, saturate(spire + (nFlow - 0.5) * 0.28 + (nTear - 0.5) * 0.14));
                // Erodes unevenly from top down on dissolve like dissipating black ink smoke.
                float dissolveCut = lerp(1.0, 0.22, pow(smoothstep(0.48, 1.0, prog), 1.15));
                crest *= dissolveCut;

                // Subtle upward liquid-ink holes near the very tips during late dissolve.
                float tipDissolve = smoothstep(0.45, 0.95, prog) * smoothstep(0.35, 0.95, v) * (0.65 - nTear) * 1.4;
                half body = 1.0h - (half)smoothstep(crest - 0.035, crest + 0.012, v + max(0.0, tipDissolve));

                // Soft feathered base transition into the ground mud pool so bottom polygon edge never cuts harshly.
                half baseFade = (half)smoothstep(0.0, 0.12, v);

                // Razor-thin backlit blood-crimson edge ONLY on the sharp spire crest tips (never a fat neon stroke).
                float distFromCrest = max(0.0, crest - v);
                half tipMask = (half)smoothstep(0.18, 0.58, v);
                half crestRim = (1.0h - (half)smoothstep(0.004, 0.052, distFromCrest)) * body * tipMask;
                half crestHairline = (1.0h - (half)smoothstep(0.0, 0.018, distFromCrest)) * body * tipMask;
                half earlyHeat = (half)(1.0 - smoothstep(0.04, 0.24, prog));

                // Glossy dark-blood fluid streaks rising through deep pitch-black obsidian (zero grey washout).
                float streakRidge = 1.0 - abs(nFlow * 2.0 - 1.0);
                half fluidStreak = (half)pow(saturate(streakRidge), 14.0) * (half)smoothstep(0.10, 0.72, v) * 0.26h;

                half3 obsidian = _PrimaryColor.rgb * (0.35h + 0.35h * (half)nFlow) * lerp(0.75h, 1.0h, isFront);
                half accentPeak = max(_AccentColor.r, max(_AccentColor.g, _AccentColor.b));
                half3 fluidSheen = _AccentColor.rgb * (0.055h * fluidStreak * lerp(0.55h, 1.0h, isFront));
                half3 hotRim = _AccentColor.rgb * 1.22h + accentPeak * half3(0.09h, 0.09h, 0.09h);
                half3 rimColor = lerp(_AccentColor.rgb, hotRim, 0.32h * earlyHeat * crestHairline);
                half rimStrength = lerp(0.58h, 1.05h, isFront);

                half3 rgbOut = lerp(obsidian + fluidSheen, rimColor, saturate(crestRim * rimStrength));
                half alphaOut = body * baseFade * _PrimaryColor.a * _Alpha * input.color.a;
                clip(alphaOut - 0.01h);

                float fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
                rgbOut = MixFog(rgbOut, fogCoord);
                return half4(rgbOut, saturate(alphaOut));
            }
        ENDHLSL

        Pass
        {
            Name "CrownBackWall"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Front

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment FragBack
            #pragma multi_compile_fog

            half4 FragBack(Varyings input) : SV_Target
            {
                return EvalCrown(input, 0.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "CrownFrontWall"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment FragFront
            #pragma multi_compile_fog

            half4 FragFront(Varyings input) : SV_Target
            {
                return EvalCrown(input, 1.0h);
            }
            ENDHLSL
        }
    }
}
