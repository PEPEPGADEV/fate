// Round 10 Tohno Mansion Event: enemy-visible fog heartbeat echo of Tohno's allies.
// Rendered by HoverOutlineRenderFeature's MansionHeartbeatEchoPass (AfterRenderingTransparents + 3)
// using a dedicated transient depth buffer so the frozen red hero model and expanding Mystic Eyes
// activation wavefront shine cleanly through mansion walls, 2F floors, and opaque Fog of War
// with exact front-surface self-occlusion (zero internal X-ray overlap and zero hidden-wall leak).
Shader "Fbt/MansionHeartbeatEcho"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Alpha Clip", Float) = 0
        [HideInInspector] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+40"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_MysticEyesVoronoiTex);
        SAMPLER(sampler_MysticEyesVoronoiTex);

        static const float kEchoInvVoronoiPeriod = 1.0 / 6.0;

        float2 WarpEchoCell(float2 p, float phase)
        {
            return p + 0.14 * float2(
                sin(p.y * 1.65 + phase * 0.24) + 0.45 * cos(p.x * 2.55 - phase * 0.18),
                cos(p.x * 1.75 - phase * 0.22) + 0.45 * sin(p.y * 2.35 + phase * 0.20));
        }

        float3 SampleEchoVoronoi2D(float2 p, float phase)
        {
            return SAMPLE_TEXTURE2D_LOD(_MysticEyesVoronoiTex, sampler_MysticEyesVoronoiTex,
                WarpEchoCell(p, phase) * kEchoInvVoronoiPeriod, 0.0).rgb;
        }

        float3 SampleEchoVoronoiTriplanar(float3 posWS, float3 blend, float scale, float phase)
        {
            float3 v = 0.0;
            if (blend.x > 0.02)
            {
                float2 cX = WarpEchoCell(posWS.zy * scale + float2(1.7, 3.1), phase);
                v += SAMPLE_TEXTURE2D_LOD(_MysticEyesVoronoiTex, sampler_MysticEyesVoronoiTex, cX * kEchoInvVoronoiPeriod, 0.0).rgb * blend.x;
            }
            if (blend.y > 0.02)
            {
                float2 cY = WarpEchoCell(posWS.xz * scale + float2(4.3, 0.9), phase);
                v += SAMPLE_TEXTURE2D_LOD(_MysticEyesVoronoiTex, sampler_MysticEyesVoronoiTex, cY * kEchoInvVoronoiPeriod, 0.0).rgb * blend.y;
            }
            if (blend.z > 0.02)
            {
                float2 cZ = WarpEchoCell(posWS.xy * scale + float2(2.9, 6.4), phase);
                v += SAMPLE_TEXTURE2D_LOD(_MysticEyesVoronoiTex, sampler_MysticEyesVoronoiTex, cZ * kEchoInvVoronoiPeriod, 0.0).rgb * blend.z;
            }
            return v;
        }

        float ComputeEchoDissolveMask(float3 posWS, float3 originWS, float phase)
        {
            float h = saturate((posWS.y - originWS.y) * 0.48);
            float3 v = SampleEchoVoronoi2D(posWS.xz * 1.65 + float2(posWS.y * 0.95, -posWS.y * 0.65), phase * 0.18);
            return saturate(v.z * 0.68 + h * 0.32);
        }

        float3 ApplyHeartbeatPulseOffset(float3 posWS, float3 originWS, float beatPulse)
        {
            float3 rel = posWS - originWS;
            float expand = beatPulse * 0.024;
            return originWS + float3(rel.x * (1.0 + expand), rel.y * (1.0 + expand * 0.55), rel.z * (1.0 + expand));
        }
        ENDHLSL

        // Pass 0: Clean whole-hero silhouette depth into transient echo depth RT (self-occlusion without scene walls).
        Pass
        {
            Name "MansionEchoDepth"
            Tags { "LightMode" = "FbtMansionEchoDepth" }
            ColorMask 0
            ZWrite On
            ZTest LEqual
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertDepth
            #pragma fragment FragDepth
            #pragma multi_compile_local _ _ALPHATEST_ON

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Cutoff;
                float _AlphaClip;
                float _Cull;
            CBUFFER_END

            float4 _EchoParams; // x = alpha, y = beatPulse, z = dissolve, w = phase
            float4 _EchoOrigin; // xyz = world origin, w = unused

            struct AttributesDepth
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsDepth
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 posWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            VaryingsDepth VertDepth(AttributesDepth input)
            {
                VaryingsDepth output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                posWS = ApplyHeartbeatPulseOffset(posWS, _EchoOrigin.xyz, _EchoParams.y);
                output.posWS = posWS;
                output.positionCS = TransformWorldToHClip(posWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 FragDepth(VaryingsDepth input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                #ifdef _ALPHATEST_ON
                    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a - _Cutoff);
                #endif
                float dissolve = saturate(_EchoParams.z);
                if (dissolve > 0.001)
                {
                    float mask = ComputeEchoDissolveMask(input.posWS, _EchoOrigin.xyz, _EchoParams.w);
                    clip(mask - dissolve * 1.04);
                }
                return 0;
            }
            ENDHLSL
        }

        // Pass 1: Translucent crimson blood-silhouette with scarlet Fresnel rim & animated 3D Mystic Eyes Death Lines.
        Pass
        {
            Name "MansionEchoColor"
            Tags { "LightMode" = "FbtMansionEchoColor" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertColor
            #pragma fragment FragColor
            #pragma multi_compile_local _ _ALPHATEST_ON

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Cutoff;
                float _AlphaClip;
                float _Cull;
            CBUFFER_END

            float4 _EchoParams; // x = alpha, y = beatPulse, z = dissolve, w = phase
            float4 _EchoOrigin; // xyz = world origin, w = unused

            struct AttributesColor
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsColor
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 posWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            VaryingsColor VertColor(AttributesColor input)
            {
                VaryingsColor output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                posWS = ApplyHeartbeatPulseOffset(posWS, _EchoOrigin.xyz, _EchoParams.y);
                output.posWS = posWS;
                output.positionCS = TransformWorldToHClip(posWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 FragColor(VaryingsColor input, FRONT_FACE_TYPE frontFace : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 baseTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                #ifdef _ALPHATEST_ON
                    clip(baseTex.a * _BaseColor.a - _Cutoff);
                #endif

                float alphaEnv = saturate(_EchoParams.x);
                float beatPulse = saturate(_EchoParams.y);
                float dissolve = saturate(_EchoParams.z);
                float phase = _EchoParams.w;

                float dissolveRim = 0.0;
                if (dissolve > 0.001)
                {
                    float dMask = ComputeEchoDissolveMask(input.posWS, _EchoOrigin.xyz, phase);
                    float dDelta = dMask - dissolve * 1.04;
                    clip(dDelta);
                    dissolveRim = (1.0 - smoothstep(0.0, 0.11, dDelta)) * smoothstep(0.02, 0.25, dissolve);
                }

                float3 n = SafeNormalize(IS_FRONT_VFACE(frontFace, input.normalWS, -input.normalWS));
                float3 v = SafeNormalize(_WorldSpaceCameraPos.xyz - input.posWS);
                float ndotv = saturate(abs(dot(n, v)));
                float fresnel = pow(1.0 - ndotv, 2.05);
                float broadRim = pow(1.0 - ndotv, 1.15);

                // Preserve recognizable hero anatomy, coat lapels, hair, and weapon shading inside deep arterial crimson.
                float texLuma = dot(baseTex.rgb * _BaseColor.rgb, float3(0.299, 0.587, 0.114));
                float sculptedLuma = pow(saturate(texLuma * 1.25 + 0.06), 0.85);
                float3 keyDir = normalize(float3(0.32, 0.86, -0.40));
                float formShade = 0.52 + 0.48 * saturate(dot(n, keyDir) * 0.65 + 0.35);
                float hGrad = saturate((input.posWS.y - _EchoOrigin.y) * 0.52);

                float3 deepVenous = float3(0.15, 0.004, 0.010);
                float3 arterialRed = float3(0.74, 0.015, 0.028);
                float3 bodyCol = lerp(deepVenous, arterialRed, saturate(sculptedLuma * 0.74 + 0.26) * formShade);
                bodyCol *= lerp(0.84, 1.18, hGrad);

                // Animated 3D Mystic Eyes Lines of Death & Points of Death crawling across the red silhouette.
                float3 blend = abs(n);
                blend = blend * blend * blend;
                blend /= max(blend.x + blend.y + blend.z, 1e-5);
                float3 vor = SampleEchoVoronoiTriplanar(input.posWS, blend, 1.65, phase * 0.85);
                float pxWidth = max(fwidth(vor.x), 0.014);
                float edgePx = vor.x / pxWidth;
                float juncPx = vor.y / max(fwidth(vor.y), 0.016);
                float lineBed = 1.0 - smoothstep(0.50, 2.05, edgePx);
                float lineCore = 1.0 - smoothstep(0.0, 1.05, edgePx);
                float deathPt = 1.0 - smoothstep(0.0, 1.70, juncPx);
                float lineStrength = 0.54 + 0.46 * beatPulse;

                // Subtle vertical crimson scan-heartbeat sweeping up the torso on each beat.
                float sweepY = frac(phase * 1.35) * 2.3;
                float scanWave = exp(-abs((input.posWS.y - _EchoOrigin.y) - sweepY) * 5.0) * (0.16 + 0.42 * beatPulse);

                bodyCol *= 1.0 - lineBed * 0.56 * lineStrength;
                bodyCol += float3(1.75, 0.06, 0.10) * (lineCore * 0.78 * lineStrength);
                bodyCol += float3(2.35, 0.40, 0.44) * (deathPt * 0.92 * lineStrength);
                bodyCol += float3(1.15, 0.03, 0.06) * scanWave;

                // Vivid Tsukihime blood-scarlet Fresnel rim that separates cleanly from both dark fog and Phase 2 fire.
                float3 rimCol = lerp(float3(1.38, 0.020, 0.038), float3(1.92, 0.105, 0.135), beatPulse * 0.72);
                bodyCol += rimCol * (fresnel * (0.98 + 0.74 * beatPulse) + broadRim * 0.18);
                bodyCol += float3(2.20, 0.20, 0.24) * (dissolveRim * 1.15);

                float alpha = saturate((0.74 + 0.22 * fresnel + 0.10 * beatPulse + 0.14 * lineCore + 0.20 * dissolveRim) * alphaEnv);
                return half4((half3)bodyCol, (half)alpha);
            }
            ENDHLSL
        }

        // Pass 2: World-space expanding Mystic Eyes activation shockwave (lub-dub twin rings + Voronoi Death-Line wake).
        // Drawn directly in world XZ via procedural quad with ZTest Always so it never leaks hidden room walls in FoW.
        Pass
        {
            Name "MansionEchoEyesWave"
            Tags { "LightMode" = "FbtMansionEchoWave" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertWave
            #pragma fragment FragWave

            float4 _WaveCenter;   // xyz = world center (y = ground + 0.14), w = quad half-size meters
            float4 _WaveProgress; // x = wave1Prog (0..1), y = wave2Prog (0..1), z = lingerAlpha (0..1), w = phase
            float4 _WavePulse;    // x = wave1Alpha (0..1), y = wave2Alpha (0..1), z = beatFlash (0..1), w = maxWaveRadiusM

            static const float2 kWaveQuadVerts[6] =
            {
                float2(-1.0, -1.0),
                float2(-1.0,  1.0),
                float2( 1.0,  1.0),
                float2(-1.0, -1.0),
                float2( 1.0,  1.0),
                float2( 1.0, -1.0)
            };

            struct AttributesWave
            {
                uint vertexID : SV_VertexID;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsWave
            {
                float4 positionCS : SV_POSITION;
                float3 posWS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            VaryingsWave VertWave(AttributesWave input)
            {
                VaryingsWave output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float2 c = kWaveQuadVerts[input.vertexID];
                float halfSize = max(_WaveCenter.w, 1.0);
                float3 posWS = float3(_WaveCenter.x + c.x * halfSize, _WaveCenter.y, _WaveCenter.z + c.y * halfSize);
                output.posWS = posWS;
                output.positionCS = TransformWorldToHClip(posWS);
                return output;
            }

            void EvalMysticWave(
                float distM, float ang, float prog, float waveAlpha, float maxR, float phase, float angPhase,
                out float sharpEdge, out float tightGlow, out float trailWake)
            {
                sharpEdge = 0.0;
                tightGlow = 0.0;
                trailWake = 0.0;
                if (prog <= 0.001 || waveAlpha <= 0.001) return;

                float inv = 1.0 - saturate(prog);
                float eased = 1.0 - inv * inv;
                float waveR = lerp(0.32, maxR, eased);

                // Microscopic organic tremor (keeps surgical circular wavefront like MysticEyes.shader, zero scalloped wobble).
                float angWarp = (0.016 * sin(ang * 7.0 + phase * 3.1 + angPhase)
                               + 0.010 * cos(ang * 13.0 - phase * 2.3 + angPhase)) * smoothstep(0.8, 3.0, waveR);
                float warpedDist = distM + angWarp;
                float ringDist = abs(warpedDist - waveR);

                // Matches MysticEyes.shader activation wavefront: razor-thin scarlet leading crest + tight ruby bloom + 2.8 m Death-Line wake.
                sharpEdge = (1.0 - smoothstep(0.0, 0.11, ringDist)) * waveAlpha;
                tightGlow = (1.0 - smoothstep(0.0, 0.56, ringDist)) * waveAlpha;

                float trailDist = waveR - warpedDist;
                float trailBand = smoothstep(-0.18, 0.10, trailDist) * (1.0 - smoothstep(0.0, 2.85, max(0.0, trailDist))) * waveAlpha;
                trailWake = saturate(max(sharpEdge * 1.15, trailBand * 0.96));
            }

            half4 FragWave(VaryingsWave input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 rel = input.posWS.xz - _WaveCenter.xz;
                float distM = length(rel);
                float halfSize = max(_WaveCenter.w, 1.0);
                float quadMask = 1.0 - smoothstep(halfSize * 0.84, halfSize * 0.99, distM);
                if (quadMask <= 0.002) discard;

                float ang = atan2(rel.y, rel.x);
                float phase = _WaveProgress.w;
                float lingerAlpha = saturate(_WaveProgress.z);
                float beatFlash = saturate(_WavePulse.z);
                float maxR = max(_WavePulse.w, 2.0);

                float sharp1, glow1, wake1;
                EvalMysticWave(distM, ang, _WaveProgress.x, saturate(_WavePulse.x), maxR, phase, 0.0, sharp1, glow1, wake1);

                float sharp2, glow2, wake2;
                EvalMysticWave(distM, ang, _WaveProgress.y, saturate(_WavePulse.y), maxR * 0.76, phase, 2.1, sharp2, glow2, wake2);

                // Delicate surgical crimson ground hairline & localized foot Death-Lines (lets the red hero silhouette dominate!).
                float anchorRingR = 0.88 + beatFlash * 0.10;
                float anchorRing = (1.0 - smoothstep(0.0, 0.052, abs(distM - anchorRingR))) * lingerAlpha * 0.56;
                float anchorSoft = (1.0 - smoothstep(0.0, 0.32, abs(distM - anchorRingR))) * lingerAlpha * 0.24;
                float anchorFloor = (1.0 - smoothstep(0.20, 2.15, distM)) * lingerAlpha;
                float anchorCoreGlow = exp(-distM * distM * 0.85) * lingerAlpha * (0.20 + 0.36 * beatFlash);

                float sharpEdge = saturate(sharp1 + sharp2 * 0.92);
                float tightGlow = saturate(glow1 + glow2 * 0.84);
                float lineMask = saturate(max(max(wake1, wake2 * 0.90), anchorFloor * (0.38 + 0.36 * beatFlash))) * quadMask;

                if (sharpEdge <= 0.002 && tightGlow <= 0.002 && lineMask <= 0.002 && anchorRing <= 0.002 && anchorCoreGlow <= 0.002)
                    discard;

                // Dual-scale world-space Voronoi Lines of Death & Points of Death in the wake of the Mystic Eyes wave.
                float3 vorMacro = SampleEchoVoronoi2D(input.posWS.xz * 0.42, phase * 0.55);
                float3 vorFine = SampleEchoVoronoi2D(input.posWS.xz * 0.86 + float2(4.7, -3.2), -phase * 0.42);

                float mEdgePx = vorMacro.x / max(fwidth(vorMacro.x), 0.009);
                float mJuncPx = vorMacro.y / max(fwidth(vorMacro.y), 0.011);
                float fEdgePx = vorFine.x / max(fwidth(vorFine.x), 0.011);

                float macroLine = 1.0 - smoothstep(0.12, 1.32, mEdgePx);
                float macroCore = 1.0 - smoothstep(0.0, 0.55, mEdgePx);
                float macroGlow = 1.0 - smoothstep(0.0, 3.10, mEdgePx);
                float macroPt = (1.0 - smoothstep(0.0, 1.75, mJuncPx)) * smoothstep(0.26, 0.72, vorMacro.z);
                float fineLine = (1.0 - smoothstep(0.12, 1.15, fEdgePx)) * 0.48;

                float totalLine = saturate(macroLine + fineLine) * lineMask;
                float totalCore = saturate(macroCore + fineLine * 0.42) * lineMask;
                float totalGlow = macroGlow * lineMask;
                float totalPt = macroPt * lineMask;

                // Deep Tsukihime surgical blood-crimson palette (matching MysticEyes.shader, zero salmon-pink wash).
                float3 rubyHalo = float3(0.58, 0.007, 0.022);
                float3 crimsonBody = float3(1.24, 0.012, 0.032);
                float3 hotSpine = float3(1.66, 0.092, 0.120);
                float3 pointCore = float3(2.15, 0.38, 0.42);

                float3 rgb = 0.0;
                rgb += rubyHalo * (tightGlow * 0.42 + totalGlow * 0.24 + anchorSoft * 0.45 + anchorCoreGlow * 0.50);
                rgb += crimsonBody * (totalLine * 0.96 + anchorRing * (0.76 + 0.52 * beatFlash));
                rgb += hotSpine * (sharpEdge * 1.12 + totalCore * 0.48 + anchorRing * 0.28 * beatFlash);
                rgb += pointCore * (totalPt * 0.96);
                rgb *= quadMask;

                // Dark velvet backing strictly beneath sharp rings & lines keeps surgical crimson readable even over orange Phase 2 fire.
                float darkBed = saturate((sharpEdge * 0.56 + totalLine * 0.48 + anchorRing * 0.40 + tightGlow * 0.14) * quadMask);
                return half4((half3)rgb, (half)(darkBed * 0.76));
            }
            ENDHLSL
        }
    }
}
