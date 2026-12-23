// Two-sided URP hero PBR shader with authentic MBAACC-style bilateral horizontal speed-blur & hair-fan smear:
// uses live actor head height (_SmearPivotWS.w) with anatomy-safe low-frequency upper-body micro-shear
// (zero pinched neck, zero zigzag legs, zero jail-bar torso stripes, zero blue tint during active throws/catches)
// paired with a wide 11-tap bilateral horizontal fragment motion blur & crisp anime hair speed-streaks.
Shader "Fbt/HeroMotionSmear"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.08
        _SmearPivotWS ("xyz=Pivot WS, w=HeadLocalY", Vector) = (0, 0, 0, 1.55)
        _SmearAxisWS ("Smear Velocity Axis WS", Vector) = (1, 0, 0, 0)
        _SmearParams ("x=Smear01, y=VibMeters, z=ShadowFade01, w=StepPhase", Vector) = (0, 0, 0, 0)
        _SmearRimColor ("Smear Streak Rim Color", Color) = (0.30, 0.56, 1.0, 0.0)
        _Alpha ("Alpha", Range(0, 1)) = 1.0
        _SrcBlend ("Src Blend", Float) = 1.0
        _DstBlend ("Dst Blend", Float) = 0.0
        _ZWrite ("Z Write", Float) = 1.0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }

        Pass
        {
            Name "HeroMotionSmearForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite [_ZWrite]
            ZTest LEqual
            Blend [_SrcBlend] [_DstBlend]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Smoothness;
                float4 _SmearPivotWS;
                float4 _SmearAxisWS;
                float4 _SmearParams;
                half4 _SmearRimColor;
                half _Alpha;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float localH : TEXCOORD3;
                float headMask : TEXCOORD4;
                float torsoMask : TEXCOORD5;
                float whirlMode : TEXCOORD6;
            };

            float Hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 worldPos = TransformObjectToWorld(input.positionOS.xyz);
                float3 worldNorm = normalize(TransformObjectToWorldNormal(input.normalOS));

                float smear01 = saturate(_SmearParams.x);
                float rawVib = max(0.0, _SmearParams.y);
                // Smoothly engages authentic MBAACC Image-2 fragment-level rectangular scan-slice blur when rawVib > 0.06 m
                float whirlMode = smoothstep(0.06, 0.12, rawVib) * smear01;
                // Keep vertex displacement strictly anatomy-safe (<= 0.036 m) so low-poly WC3 triangles NEVER zigzag or tear!
                float vibMeters = min(rawVib, 0.036);
                float shadowFade01 = saturate(_SmearParams.z);
                float phase = floor(_SmearParams.w);

                float3 axis = _SmearAxisWS.xyz;
                float axisLen = length(axis);
                axis = axisLen > 1e-4 ? (axis / axisLen) : float3(1.0, 0.0, 0.0);

                float3 rel = worldPos - _SmearPivotWS.xyz;
                float h = rel.y;
                float along = dot(rel, axis);

                // Adaptive live head height (from actor.VisualHeadWorld) keeps BOTH crouched & upright anatomy clean!
                float headRefY = max(0.80, _SmearPivotWS.w);
                float hairMask = smoothstep(headRefY - 0.16, headRefY + 0.04, h);
                float upperBodyMask = smoothstep(headRefY * 0.50, headRefY * 0.68, h);
                float fullBodyMask = smoothstep(0.02, 0.14, h);
                float activeBodyMask = lerp(upperBodyMask, fullBodyMask, whirlMode);
                float shoulderBand = exp(-pow((h - headRefY * 0.74) / (headRefY * 0.16), 2.0));

                // 1) Cohesive anime hair/head speed-fan (clean horizontal crown widen — zero neck pinch, zero triangle tearing!)
                float headExpand = along * lerp(0.42, 0.64, whirlMode) * smear01 * hairMask;

                // 2) Smooth low-frequency micro-vibration on vertices (actual crisp rectangular scan-strips happen per-pixel in Frag!)
                float bandCoord = h * 3.8;
                float b0 = floor(bandCoord);
                float bf = smoothstep(0.15, 0.85, frac(bandCoord));
                float r0 = Hash11(b0 * 13.37 + phase * 19.7) * 2.0 - 1.0;
                float r1 = Hash11((b0 + 1.0) * 13.37 + phase * 19.7) * 2.0 - 1.0;
                float vib = lerp(r0, r1, bf);

                float armWiden = along * (0.22 * shoulderBand * smear01);
                float bodyWiden = along * (0.14 * whirlMode * activeBodyMask * (1.0 - hairMask));
                float shiftAlong = vib * vibMeters * upperBodyMask * (1.0 - hairMask * 0.45)
                    + headExpand + armWiden + bodyWiden;

                // Clean horizontal stretch ONLY during Nanaya's 100 ms flash-step vanish into blackblink
                float fadeStretch = along * shadowFade01 * (0.52 * smoothstep(0.22, 0.74, h))
                    + vib * shadowFade01 * 0.05 * upperBodyMask;

                float3 finalWorld = worldPos + axis * (shiftAlong + fadeStretch);

                output.positionWS = finalWorld;
                output.positionCS = TransformWorldToHClip(finalWorld);
                output.normalWS = worldNorm;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.localH = h;
                output.headMask = hairMask * smear01;
                output.torsoMask = saturate(activeBodyMask * 0.78 + shoulderBand * 0.45) * smear01;
                output.whirlMode = whirlMode;
                return output;
            }

            half4 Frag(Varyings input, FRONT_FACE_TYPE frontFace : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float shadowFade01 = saturate(_SmearParams.z);
                float phase = floor(_SmearParams.w);

                // Crisp rectangular horizontal scan-band alpha gating on translucent flanking echoes (whirlMode):
                // creates razor-clean stepped horizontal velocity strips from head to sneakers (Image-2 ref!) with ZERO polygon zigzags!
                float outAlpha = _Alpha;
                if (input.whirlMode > 0.05 && _Alpha < 0.95)
                {
                    float scanRow = floor(input.localH * 14.5);
                    float scanRnd = Hash11(scanRow * 17.31 + phase * 11.73);
                    float footKeep = 1.0 - smoothstep(0.08, 0.24, input.localH);
                    float bandGate = max(smoothstep(0.26, 0.36, scanRnd), footKeep * 0.85);
                    outAlpha *= lerp(1.0, bandGate, input.whirlMode);
                }

                // Wide 11-tap bilateral horizontal directional motion blur (strongest in hair & scan-sliced echoes)
                float blurStr = saturate(input.headMask * 1.18 + input.torsoMask * lerp(0.36, 0.82, input.whirlMode) + shadowFade01 * 0.55);
                float2 stepUv = float2(lerp(0.020, 0.036, input.whirlMode) * blurStr, 0.0);
                half3 c0 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half3 c1 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv + stepUv).rgb;
                half3 c2 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv - stepUv).rgb;
                half3 c3 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv + stepUv * 2.0).rgb;
                half3 c4 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv - stepUv * 2.0).rgb;
                half3 c5 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv + stepUv * 3.0).rgb;
                half3 c6 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv - stepUv * 3.0).rgb;
                half3 c7 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv + stepUv * 4.0).rgb;
                half3 c8 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv - stepUv * 4.0).rgb;
                half3 c9 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv + stepUv * 5.0).rgb;
                half3 c10 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv - stepUv * 5.0).rgb;
                half3 baseRgb = (c0 * 0.18h + (c1 + c2) * 0.145h + (c3 + c4) * 0.11h + (c5 + c6) * 0.08h + (c7 + c8) * 0.05h + (c9 + c10) * 0.025h) * _BaseColor.rgb;

                // Crisp silver-white anime hair spin-crown streaks + razor horizontal shutter glints across jacket in whirlMode (Image-2 ref!)
                float fineH = Hash11(floor(input.localH * 56.0) * 17.3 + phase * 11.7);
                float hairStreak = smoothstep(0.50, 0.92, fineH) * input.headMask;
                float sliceH = Hash11(floor(input.localH * 28.0) * 31.7 + phase * 13.1);
                float bodyShutter = smoothstep(0.86, 0.98, sliceH) * input.torsoMask * input.whirlMode;
                baseRgb = lerp(baseRgb, baseRgb * 0.65h + half3(0.68h, 0.74h, 0.86h), (half)(hairStreak * lerp(0.36, 0.68, input.whirlMode) + input.headMask * lerp(0.10, 0.24, input.whirlMode)));
                baseRgb = lerp(baseRgb, baseRgb * 0.82h + half3(0.36h, 0.50h, 0.78h), (half)(bodyShutter * 0.24));

                // Nocturnal shadow-shift ONLY during Nanaya's 100 ms flash-step vanish into blackblink
                half3 shadowTint = half3(0.04h, 0.09h, 0.26h);
                baseRgb = lerp(baseRgb, shadowTint, (half)(shadowFade01 * 0.82));

                float3 sidedNormal = IS_FRONT_VFACE(frontFace, input.normalWS, -input.normalWS);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = baseRgb;
                surfaceData.metallic = 0.0h;
                surfaceData.specular = half3(0.0h, 0.0h, 0.0h);
                surfaceData.smoothness = _Smoothness;
                surfaceData.normalTS = half3(0.0h, 0.0h, 1.0h);
                surfaceData.occlusion = 1.0h;
                surfaceData.alpha = outAlpha;

                float3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float ndv = saturate(abs(dot(normalize(sidedNormal), viewDir)));
                float rim = pow(1.0 - ndv, 2.5);
                float emissiveMask = saturate(rim * 0.42 + hairStreak * lerp(0.30, 0.62, input.whirlMode) + bodyShutter * 0.48 + shadowFade01 * 0.30) * _SmearRimColor.a;
                surfaceData.emission = (baseRgb * 0.45h + _SmearRimColor.rgb * 0.55h) * (half)emissiveMask;

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = NormalizeNormalPerPixel(sidedNormal);
                inputData.viewDirectionWS = viewDir;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = 0;
                inputData.bakedGI = SampleSH(inputData.normalWS);
                inputData.shadowMask = half4(1.0h, 1.0h, 1.0h, 1.0h);

                half4 col = UniversalFragmentPBR(inputData, surfaceData);
                col.a = outAlpha;
                return col;
            }
            ENDHLSL
        }
    }
}
