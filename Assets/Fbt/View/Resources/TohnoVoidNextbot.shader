// Sinister analog-horror 2D billboard shader for Tohno Shiki's Void Mansion chasing apparition (Nextbot).
// Renders after VoidMansionVeilPass (Queue=Transparent+30) with depth testing against opaque walls during
// stalking/chasing (and ZTest Always for the first-person Jumpscare slam).
// All lighting/grain math is calibrated for URP Linear color space (zero salt-and-pepper noise artifacts):
//  - Piercing self-luminous dead-white staring eye sclera emerging first out of pitch darkness;
//  - Silky gaunt high-contrast monochrome portrait framed by writhing obsidian-ink smoke;
//  - Proximity/chase-driven VHS chromatic RGB split, quantized horizontal tape-tear slices & subtle CRT scanlines;
//  - Bruised blood-crimson dread shift and violent negative-contrast jumpscare strobe.
Shader "Fbt/TohnoVoidNextbot"
{
    Properties
    {
        _MainTex ("Face Cutout", 2D) = "white" {}
        _Tint ("Tint Color", Color) = (1, 1, 1, 1)
        _Params ("x=Visibility y=EyesReveal z=Dread w=Time", Vector) = (1, 1, 0, 0)
        _Glitch ("x=ChromaticSplit y=TearIntensity z=AfterimageMode w=JumpscareStrobe", Vector) = (0, 0, 0, 0)
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTestMode ("ZTest", Float) = 4
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+30"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "TohnoVoidNextbot"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest [_ZTestMode]
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Tint;
                float4 _Params;
                float4 _Glitch;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            float Hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise2D(float2 p)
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

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                float visibility = saturate(_Params.x);
                float eyesReveal = saturate(_Params.y);
                float dread = saturate(_Params.z);
                float t = _Params.w;

                float chromAmt = max(0.0, _Glitch.x);
                float tearAmt = saturate(_Glitch.y);
                float afterimage = saturate(_Glitch.z);
                float scareStrobe = saturate(_Glitch.w);

                // 1. Quantized VHS horizontal tape-tear glitch slices + subtle unstable tracking wave.
                float glitchTick = floor(t * lerp(6.0, 20.0, max(dread, scareStrobe)));
                float bandIdx = floor(uv.y * 20.0);
                float bandRand = Hash21(float2(bandIdx, glitchTick));
                float tearTrigger = step(lerp(0.96, 0.80, tearAmt), bandRand) * tearAmt;
                float tearShift = (Hash11(bandRand * 97.3 + glitchTick) - 0.5) * (0.055 + 0.045 * scareStrobe) * tearTrigger;
                float microWave = sin(uv.y * 22.0 - t * 10.0) * (0.0014 + 0.0032 * dread) * (0.35 + 0.65 * tearAmt);

                // Organic writhing dark-ink noise drifting upward along outer edges.
                float inkN1 = Noise2D(uv * 5.0 + float2(0.16 * sin(t * 0.7), -t * 0.50));
                float inkN2 = Noise2D(uv * 10.5 + float2(-t * 0.30, -t * 0.80));
                float inkFbm = inkN1 * 0.65 + inkN2 * 0.35;

                float2 baseUV = uv + float2(tearShift + microWave, 0.0);
                float2 uvG = saturate(baseUV);

                // 2. Chromatic RGB aberration split (subtle while stalking, sharp crimson/cyan tear during Chase & Jumpscare).
                float split = (0.0018 + 0.0125 * chromAmt + 0.018 * scareStrobe) * (1.0 + 0.65 * tearTrigger);
                float2 uvR = saturate(baseUV + float2(split, 0.001 * dread));
                float2 uvB = saturate(baseUV - float2(split, 0.001 * dread));

                half4 sG = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uvG);
                half4 sR = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uvR);
                half4 sB = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uvB);

                // Organic smoky edge dissolve + clean inset clip so VHS tear never exposes quad borders.
                float edgeBand = smoothstep(0.04, 0.60, sG.a);
                float smokyAlpha = sG.a * lerp(0.55 + 0.70 * inkFbm, 1.0, edgeBand);
                float borderFade = smoothstep(0.018, 0.080, uv.x) * (1.0 - smoothstep(0.920, 0.982, uv.x))
                    * smoothstep(0.018, 0.080, uv.y) * (1.0 - smoothstep(0.920, 0.982, uv.y));
                float alpha = saturate(smokyAlpha * borderFade);

                if (alpha <= 0.004)
                    discard;

                // _MainTex is sRGB -> GPU gives Linear values here! Keep all math clean in Linear space.
                float3 rgb = float3(sR.r, sG.g, sB.b);
                float linearLuma = dot(rgb, float3(0.299, 0.587, 0.114));

                // 3. Identify staring white sclera & pitch-black pupils (Linear thresholds: 0.24..0.58 linear ~ 0.52..0.78 sRGB).
                float dEyeL = length((uvG - float2(0.345, 0.455)) / float2(0.090, 0.072));
                float dEyeR = length((uvG - float2(0.552, 0.475)) / float2(0.090, 0.072));
                float eyeZone = max(1.0 - smoothstep(0.45, 1.25, dEyeL), 1.0 - smoothstep(0.45, 1.25, dEyeR));
                float scleraMask = eyeZone * smoothstep(0.22, 0.54, sG.g);
                float pupilMask = eyeZone * (1.0 - smoothstep(0.018, 0.085, sG.g));

                // 4. Darkness / Glasses-ON emergence:
                //    In Glasses-ON darkness (eyesReveal = 0), the face emerges as a brooding gaunt pale-ash shadow
                //    while the wide staring sclera burn dead-white straight out of the gloom!
                float faceScale = lerp(0.18 + 0.34 * dread, 0.95, eyesReveal);
                float3 graded = rgb * faceScale;
                graded *= (1.0 - pupilMask * 0.92);

                // Cold dead-moonlight ash palette while Stalking -> bruised blood-crimson dread shift when Chasing!
                float gLuma = dot(graded, float3(0.299, 0.587, 0.114));
                float3 coldAsh = float3(gLuma * 0.90, gLuma * 0.95, gLuma * 1.10);
                float3 bloodTint = float3(
                    saturate(sR.r * faceScale * 1.28 + 0.008 * dread * edgeBand),
                    saturate(sG.g * faceScale * 0.64),
                    saturate(sB.b * faceScale * 0.68));
                float3 col = lerp(lerp(graded, coldAsh, 0.40), bloodTint, dread * 0.62);

                // Subtle chromatic blood-red/ice-cyan edge separation on high-contrast facial contours.
                float edgeChroma = abs(sR.r - sB.b);
                col += float3(0.42, 0.015, 0.025) * edgeChroma * (0.25 + 0.85 * dread + 0.95 * scareStrobe);

                // Self-luminous piercing dead-white staring sclera cutting straight through pitch darkness!
                float eyeLift = scleraMask * lerp(0.75, 1.0, max(dread, 1.0 - eyesReveal));
                float3 eyeColor = lerp(float3(0.92, 0.95, 1.00), float3(1.00, 0.68, 0.72), dread * 0.45 + scareStrobe * 0.45);
                col = lerp(col, eyeColor * (0.85 + 0.35 * dread), saturate(eyeLift * 0.88));
                col += eyeColor * scleraMask * (0.14 + 0.22 * dread);

                // 5. Multiplicative film grain & delicate CRT scanlines (100% Linear-safe: zero bright speckles on black!).
                float scan = 0.90 + 0.10 * sin(uv.y * 220.0 + t * 14.0);
                float grainN = Hash21(floor(uv * 190.0) + floor(t * 24.0)) - 0.5;
                float grainMult = 1.0 + grainN * (0.16 + 0.20 * max(dread, scareStrobe));
                col = max(0.0, col * scan * grainMult);

                // 6. Jumpscare nightmare strobe: alternating deep blood-crimson nightmare <-> blinding dead-white monochrome flash!
                if (scareStrobe > 0.01)
                {
                    float strobeWave = sin(t * 58.0);
                    float flashPeak = step(0.76, strobeWave) * scareStrobe;
                    float3 crimsonStrobe = col * float3(1.68, 0.70, 0.72) + float3(0.014, 0.001, 0.002) * edgeBand;
                    float pLuma = pow(max(linearLuma, 0.0001), 0.48);
                    float stark = pow(saturate((pLuma - 0.14) * 1.48), 1.9);
                    float3 paleFlash = float3(stark * 1.18, stark * 1.14, stark * 1.22);
                    col = lerp(crimsonStrobe, paleFlash, flashPeak * 0.88);
                    col += eyeColor * scleraMask * 0.55;
                    col *= (1.0 - pupilMask * 0.94);
                }

                // 7. Ghostly crimson-ash spectral afterimage override trailing behind sprinting Chase!
                if (afterimage > 0.01)
                {
                    float aLuma = saturate(pow(max(linearLuma, 0.0001), 0.65) * 1.15 + scleraMask * 0.50);
                    float3 ghostCol = lerp(float3(0.035, 0.004, 0.008), float3(0.72, 0.06, 0.09), aLuma);
                    col = lerp(col, ghostCol, afterimage);
                }

                // Keep outer smoky wisps deep obsidian black so edges dissolve seamlessly into mansion darkness.
                float coreMask = smoothstep(0.16, 0.58, sG.a);
                col *= lerp(0.03, 1.0, coreMask);

                // Final visibility fade (preserving glowing white sclera slightly further into Glasses-ON gloom!).
                float finalAlpha = alpha * max(visibility, scleraMask * saturate(visibility * 1.85));
                col *= _Tint.rgb;
                finalAlpha *= _Tint.a;

                return half4(col, saturate(finalAlpha));
            }
            ENDHLSL
        }
    }
}
