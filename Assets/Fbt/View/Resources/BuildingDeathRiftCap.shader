// URP opaque cross-section shader for Tohno Shiki's Mystic Eyes Building Rift (MapBuildingRiftView / MeshBisector.Building).
// Renders a Tsukihime / Kara no Kyoukai conceptual void:
// deep obsidian-abyss interior with 2-layer camera-parallax calligraphic Death Lines & crisp star-glint Points of Death
// sampled from the shared _MysticEyesVoronoiTex LUT, an organically modulated razor-fine severed edge (no LED frame!),
// initial scalpel-flash surge, and organic cell-shatter pre-close destabilization (no zebra stripes!).
Shader "Fbt/BuildingDeathRiftCap"
{
    Properties
    {
        [HideInInspector] _MysticEyesVoronoiTex ("Voronoi LUT", 2D) = "white" {}
        _Phase ("Phase", Float) = 0.0
        _Open ("Open Fraction", Range(0, 1)) = 1.0
        _Flash ("Severing Flash", Range(0, 1)) = 0.0
        _Destabilize ("Pre-Close Destabilize", Range(0, 1)) = 0.0
        _Seed ("Rift Seed", Float) = 0.0
        _ColorVoid ("Obsidian Void", Color) = (0.010, 0.018, 0.040, 1)
        _ColorDeep ("Deep Abyss Tint", Color) = (0.028, 0.092, 0.195, 1)
        [HDR] _ColorHalo ("Optical Halo", Color) = (0.08, 0.56, 1.42, 1)
        [HDR] _ColorLine ("Surgical Death Line", Color) = (0.22, 1.52, 3.20, 1)
        [HDR] _ColorCore ("White-Hot Spine", Color) = (1.88, 2.82, 3.80, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MysticEyesVoronoiTex);
            SAMPLER(sampler_MysticEyesVoronoiTex);

            CBUFFER_START(UnityPerMaterial)
                float _Phase;
                float _Open;
                float _Flash;
                float _Destabilize;
                float _Seed;
                half4 _ColorVoid;
                half4 _ColorDeep;
                half4 _ColorHalo;
                half4 _ColorLine;
                half4 _ColorCore;
            CBUFFER_END

            static const float kInvVoronoiPeriod = 1.0 / 6.0;
            static const float kRimBandMeters = 0.36;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv0 : TEXCOORD0; // cut-plane world meters (u, y)
                float2 uv1 : TEXCOORD1; // normalized cut-plane (u01, y01)
                half4 color : COLOR;    // r=rim, g=roof, b=ground, a=facadeEdge
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 tangentWS : TEXCOORD2;
                float2 uvMeters : TEXCOORD3;
                float2 uvNorm : TEXCOORD4;
                half4 color : TEXCOORD5;
                float fogFactor : TEXCOORD6;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float2 WarpDeathCell(float2 p, float phase)
            {
                float2 q = float2(p.x * 1.16 + p.y * 0.34, p.y * 0.86 - p.x * 0.24);
                q += 0.34 * float2(
                    sin(q.y * 1.24 + 0.7) + 0.48 * cos(q.x * 1.92 - 1.2),
                    cos(q.x * 1.36 - 0.5) + 0.44 * sin(q.y * 1.88 + 1.4));
                q += 0.068 * float2(
                    sin(q.y * 3.1 + phase * 0.40),
                    cos(q.x * 2.8 - phase * 0.34));
                return q;
            }

            // Cusp-free anti-aliased calligraphic Tsukihime Death Lines + obsidian-pupil Points of Death.
            void SampleDeathLayer(
                float2 p,
                float scale,
                float pxWidth,
                float phase,
                float sparsity,
                out float bedMask,
                out float haloMask,
                out float lineMask,
                out float coreMask,
                out float ptBedMask,
                out float ptCoreMask,
                out float edgeRaw,
                out float cellIdOut)
            {
                float2 c = WarpDeathCell(p * scale, phase);
                float cellPerPx = max(length(fwidth(c)), 0.0032);
                float3 v = SAMPLE_TEXTURE2D_LOD(_MysticEyesVoronoiTex, sampler_MysticEyesVoronoiTex, c * kInvVoronoiPeriod, 0.0).rgb;

                // Tight Nyquist gate prevents any 1-px dotted Moire beads at steep oblique camera angles.
                float nyquist = 1.0 - smoothstep(0.085, 0.185, cellPerPx);
                float edgePx = v.x / (cellPerPx * 1.42);
                float juncPx = v.y / (cellPerPx * 1.25);
                float cellId = v.z;
                edgeRaw = v.x;
                cellIdOut = cellId;

                float macroField = 0.5 + 0.5 * sin(p.x * 0.46 + cos(p.y * 0.40) * 1.65 + _Seed * 1.7);
                float seamVar = 0.5 + 0.5 * sin(p.x * 1.06 - p.y * 0.88 + cellId * 12.566);
                float artery = smoothstep(0.40, 0.84, frac(cellId * 7.31));
                float gate = smoothstep(lerp(0.06, 0.28, sparsity), lerp(0.44, 0.66, sparsity), seamVar * 0.58 + macroField * 0.42) * nyquist;

                float juncFlare = 1.0 - smoothstep(1.2, 6.2, juncPx);
                float taper = lerp(0.76, 1.24, artery * 0.55 + seamVar * 0.45)
                    * (0.90 + 0.10 * sin(p.x * 1.35 - p.y * 1.05 + phase * 1.7 + cellId * 6.283) + 0.18 * juncFlare);
                float wPx = max(pxWidth * taper, 0.88);

                bedMask = (1.0 - smoothstep(wPx * 0.68, wPx * 2.10, edgePx)) * gate;
                haloMask = (1.0 - smoothstep(wPx * 0.30, wPx * 3.25, edgePx)) * gate;
                lineMask = (1.0 - smoothstep(wPx * 0.16, wPx * 1.02, edgePx)) * gate;
                coreMask = (1.0 - smoothstep(0.0, wPx * 0.44, edgePx)) * gate * (0.60 + 0.40 * artery);

                // Tsukihime Point of Death: crisp obsidian void pupil + pinpoint glowing star core at triple junctions.
                float ptGate = smoothstep(0.20, 0.66, seamVar + artery * 0.30) * gate;
                ptBedMask = (1.0 - smoothstep(2.0, 5.2, juncPx)) * ptGate;
                ptCoreMask = (1.0 - smoothstep(0.0, 2.35, juncPx)) * ptGate;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.tangentWS = TransformObjectToWorldDir(input.tangentOS.xyz);
                output.uvMeters = input.uv0;
                output.uvNorm = input.uv1;
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input, FRONT_FACE_TYPE frontFace : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 N = SafeNormalize(IS_FRONT_VFACE(frontFace, input.normalWS, -input.normalWS));
                float3 T = SafeNormalize(input.tangentWS);
                float3 B = float3(0.0, 1.0, 0.0);
                float3 V = SafeNormalize(_WorldSpaceCameraPos - input.positionWS);
                float ndotv = saturate(abs(dot(N, V)));

                // Tangent-space view parallax into the severed architectural non-existence.
                float2 vPlane = float2(dot(V, T), dot(V, B)) / max(ndotv, 0.36);
                float vLen = length(vPlane);
                if (vLen > 1.95) vPlane *= (1.95 / vLen);

                float2 uvM = input.uvMeters;
                float2 seedOff = float2(frac(_Seed * 0.731) * 11.3, frac(_Seed * 1.317) * 7.9);
                float destab = saturate(_Destabilize);

                // 1) Deep velvet-obsidian conceptual void with atmospheric abyssal swirl & grazing depth.
                float fresnel = pow(1.0 - ndotv, 2.4);
                float abyssWave = 0.5 + 0.5 * sin((uvM.x - vPlane.x * 0.60) * 0.65 + (uvM.y - vPlane.y * 0.60) * 0.50 + _Phase * 0.42 + _Seed);
                float abyssWave2 = 0.5 + 0.5 * cos((uvM.x + uvM.y * 0.7 - vPlane.x * 0.35) * 0.95 - _Phase * 0.30);
                float heightGrad = saturate(input.uvNorm.y);
                float3 col = lerp(
                    _ColorVoid.rgb,
                    _ColorDeep.rgb,
                    (0.24 + 0.44 * (abyssWave * 0.65 + abyssWave2 * 0.35) + 0.42 * fresnel) * (0.58 + 0.42 * heightGrad));

                // Faint ghostly parallax floor-slab echoes inside the void (barely-there architectural memory).
                float2 pStrata = uvM - vPlane * 0.34;
                float slabLine = 1.0 - smoothstep(0.0, 0.055, abs(frac(pStrata.y * 0.34) - 0.5));
                col += _ColorDeep.rgb * (slabLine * 0.24 * (1.0 - input.color.r));

                // 2) Receding phantom Death-Line layer (~0.55 m deeper into the severed abyss, parallax-shifted!).
                float dBed, dHalo, dLine, dCore, dPtBed, dPtCore, dRaw, dCell;
                SampleDeathLayer(
                    uvM - vPlane * 0.55 + seedOff + float2(4.7, 2.9),
                    0.34,
                    1.15,
                    -_Phase * 0.42,
                    0.26,
                    dBed, dHalo, dLine, dCore, dPtBed, dPtCore, dRaw, dCell);

                col *= 1.0 - saturate(dBed * 0.42);
                col += _ColorHalo.rgb * (dHalo * 0.18);
                col += _ColorLine.rgb * (dLine * 0.34);
                col += _ColorCore.rgb * (dCore * 0.14 + dPtCore * 0.34);

                // 3) Surface primary calligraphic Death Lines & Points of Death (crisp, surgical, silk-smooth!).
                float sBed, sHalo, sLine, sCore, sPtBed, sPtCore, sRaw, sCell;
                SampleDeathLayer(
                    uvM + seedOff,
                    0.44,
                    1.28,
                    _Phase * 0.62,
                    0.16,
                    sBed, sHalo, sLine, sCore, sPtBed, sPtCore, sRaw, sCell);

                // Delicate secondary capillary fractures focused around arteries and edges.
                float fBed, fHalo, fLine, fCore, fPtBed, fPtCore, fRaw, fCell;
                SampleDeathLayer(
                    uvM + seedOff * 1.63 + float2(8.1, 3.4),
                    0.88,
                    0.96,
                    -_Phase * 0.48,
                    0.44,
                    fBed, fHalo, fLine, fCore, fPtBed, fPtCore, fRaw, fCell);

                // Organic cell-level pre-close destabilization (cells flicker & surge unpredictably, zero barcode stripes!).
                float cellStep = floor(_Phase * 14.0 + sCell * 19.0);
                float cellHash = frac(sin(cellStep * 127.1 + sCell * 311.7) * 43758.5453);
                float cellSurge = smoothstep(0.68, 0.96, cellHash) * destab;
                float cellDrop = smoothstep(0.0, 0.30, cellHash);
                float destabMod = lerp(1.0, lerp(0.45, 1.48, cellDrop) + cellSurge * 0.85, destab);

                float edgeProx = saturate(input.color.r);
                float roofProx = saturate(input.color.g);
                float groundProx = saturate(input.color.b);
                float facadeProx = saturate(input.color.a);

                float fineWeight = lerp(0.30, 0.82, edgeProx);
                float totalBed = saturate(sBed + fBed * fineWeight * 0.65 + sPtBed + fPtBed * fineWeight * 0.50);
                float totalHalo = saturate(sHalo + fHalo * fineWeight * 0.65);
                float totalLine = saturate(sLine + fLine * fineWeight * 0.78);
                float totalCore = saturate(sCore + fCore * fineWeight * 0.62);
                float totalPoint = saturate(sPtCore + fPtCore * fineWeight * 0.50);

                // Deep obsidian ink groove beneath every Death Line & Point of Death.
                col *= 1.0 - totalBed * 0.82;

                // Subtle fractured concrete edge tint right at the building facade boundary (grounds the cut in Fuyuki lighting).
                Light mainLight = GetMainLight();
                float3 ambient = SampleSH(N);
                float edgeLight = saturate(dot(N, mainLight.direction) * 0.5 + 0.5);
                float3 concreteHint = (ambient * 0.24 + mainLight.color * (edgeLight * 0.16)) * 0.13;
                col += concreteHint * smoothstep(0.66, 1.0, edgeProx);

                // 4) Organically modulated razor-fine severed perimeter (hand-cut calligraphy edge, NOT a uniform LED frame!).
                float edgeDistM = (1.0 - edgeProx) * kRimBandMeters;
                float edgeWobble = (sRaw - 0.22) * 0.032 + 0.009 * sin(uvM.x * 4.8 + uvM.y * 4.3 + _Seed);
                float warpedDistM = max(0.0, edgeDistM + edgeWobble);

                // Calligraphic perimeter modulation: swells crisply where Death Lines intersect the edge, tapers delicately between.
                float rimCalligraphy = 0.42 + 0.58 * saturate(
                    smoothstep(0.18, 0.82, 0.5 + 0.5 * sin(uvM.x * 1.9 + uvM.y * 1.7 + sCell * 9.4))
                    + totalLine * 0.75 + roofProx * 0.22);

                float rimInkGroove = 1.0 - smoothstep(0.022, 0.14, warpedDistM);
                col *= 1.0 - rimInkGroove * 0.56;

                float contourBoost = (1.0 + roofProx * 0.36 + facadeProx * 0.22 - groundProx * 0.18) * rimCalligraphy;
                float rimHalo = (1.0 - smoothstep(0.010, 0.110, warpedDistM)) * contourBoost;
                float rimLine = (1.0 - smoothstep(0.004, 0.038, warpedDistM)) * contourBoost;
                float rimSpine = (1.0 - smoothstep(0.0, 0.017, warpedDistM)) * contourBoost;

                // Delicate inward fracture teeth where Voronoi Death Lines strike the severed perimeter.
                float fractureTeeth = saturate(totalLine * smoothstep(0.18, 0.92, edgeProx)) * 0.70;

                // 5) Compose luminous Tsukihime palette with organic breathing, initial Beat 1 flash, and cell-shatter warning.
                float breath = (0.90 + 0.12 * sin(_Phase * 2.6 + _Seed)) * destabMod;
                float ptPulse = 0.85 + 0.30 * sin(_Phase * 5.0 + uvM.x * 1.3 + uvM.y * 1.1) + destab * 0.55;
                float flashBoost = 1.0 + _Flash * 1.45;

                col += _ColorHalo.rgb * ((totalHalo * 0.28 + rimHalo * 0.24) * breath * flashBoost);
                col = lerp(col, _ColorLine.rgb * (0.94 * breath * flashBoost), saturate((totalLine * 0.90 + rimLine * 0.86 + fractureTeeth) * 0.95));
                col += _ColorCore.rgb * ((totalCore * 0.62 + rimSpine * 0.78 + fractureTeeth * 0.38) * breath * flashBoost);
                col += _ColorCore.rgb * (totalPoint * 1.35 * ptPulse * flashBoost);

                // Initial scalpel-severing flash surge concentrated along the Death Lines & severed contour.
                float flashWash = _Flash * (0.14 + 0.86 * saturate(edgeProx * 0.85 + totalLine * 1.1));
                col += _ColorCore.rgb * (flashWash * 0.62);
                col += _ColorLine.rgb * (cellSurge * 0.42 * saturate(totalHalo + 0.25));

                float openVis = smoothstep(0.0, 0.18, _Open);
                col = lerp(_ColorVoid.rgb, col, max(openVis, _Flash));

                col = MixFog(col, input.fogFactor);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertShadow
            #pragma fragment FragShadow
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Phase;
                float _Open;
                float _Flash;
                float _Destabilize;
                float _Seed;
                half4 _ColorVoid;
                half4 _ColorDeep;
                half4 _ColorHalo;
                half4 _ColorLine;
                half4 _ColorCore;
            CBUFFER_END

            float3 _LightDirection;

            struct AttributesShadow
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsShadow
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            VaryingsShadow VertShadow(AttributesShadow input)
            {
                VaryingsShadow output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(input.normalOS);
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    posCS.z = min(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    posCS.z = max(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                output.positionCS = posCS;
                return output;
            }

            half4 FragShadow(VaryingsShadow input) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertDepth
            #pragma fragment FragDepth
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Phase;
                float _Open;
                float _Flash;
                float _Destabilize;
                float _Seed;
                half4 _ColorVoid;
                half4 _ColorDeep;
                half4 _ColorHalo;
                half4 _ColorLine;
                half4 _ColorCore;
            CBUFFER_END

            struct AttributesDepth
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsDepth
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            VaryingsDepth VertDepth(AttributesDepth input)
            {
                VaryingsDepth output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half FragDepth(VaryingsDepth input) : SV_Target { return input.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertDN
            #pragma fragment FragDN
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Phase;
                float _Open;
                float _Flash;
                float _Destabilize;
                float _Seed;
                half4 _ColorVoid;
                half4 _ColorDeep;
                half4 _ColorHalo;
                half4 _ColorLine;
                half4 _ColorCore;
            CBUFFER_END

            struct AttributesDN
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsDN
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            VaryingsDN VertDN(AttributesDN input)
            {
                VaryingsDN output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 FragDN(VaryingsDN input, FRONT_FACE_TYPE frontFace : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float3 n = IS_FRONT_VFACE(frontFace, input.normalWS, -input.normalWS);
                return half4(NormalizeNormalPerPixel(n), 0.0h);
            }
            ENDHLSL
        }
    }
}
