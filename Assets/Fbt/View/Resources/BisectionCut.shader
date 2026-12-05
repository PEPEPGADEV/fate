// URP PBR cross-section shader for lethal 3D vertical bisection (MeshBisector / UnitViews.Bisection).
// Uses cut-plane UVs (meters) and vertex color channels (r = outer cut rim mask, g = inner cavity lining)
// to render dark mottled crimson/charred tissue with micro-bump specular and a cooling Tigermark molten rim.
Shader "Fbt/BisectionCut"
{
    Properties
    {
        _Heat ("Cauterize Heat", Range(0, 1)) = 1.0
        _Phase ("Ember Phase", Float) = 0.0
        _CoreDark ("Deep Tissue Color", Color) = (0.075, 0.010, 0.014, 1)
        _FleshMid ("Crimson Tissue Color", Color) = (0.28, 0.022, 0.026, 1)
        _CharRim ("Charred Rim Color", Color) = (0.026, 0.007, 0.009, 1)
        [HDR] _EmberHot ("Hot Rim Emission", Color) = (3.4, 0.95, 0.18, 1)
        [HDR] _EmberCool ("Cooling Ember Emission", Color) = (1.55, 0.08, 0.045, 1)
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
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Heat;
                float _Phase;
                half4 _CoreDark;
                half4 _FleshMid;
                half4 _CharRim;
                half4 _EmberHot;
                half4 _EmberCool;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 color : TEXCOORD3;
                float fogFactor : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float OrganicFbm(float2 p)
            {
                float n = ValueNoise(p) * 0.56;
                n += ValueNoise(p * 2.17 + float2(7.3, -4.1)) * 0.29;
                n += ValueNoise(p * 4.61 + float2(-11.4, 9.2)) * 0.15;
                return n;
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
                output.uv = input.uv;
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input, FRONT_FACE_TYPE frontFace : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 baseNormal = NormalizeNormalPerPixel(IS_FRONT_VFACE(frontFace, input.normalWS, -input.normalWS));

                // Inner lining backing for single-sided meshes: dark matte shadowed cavity, never glowing red.
                if (input.color.g > 0.5h)
                {
                    SurfaceData innerSurf = (SurfaceData)0;
                    innerSurf.albedo = half3(0.025h, 0.005h, 0.007h);
                    innerSurf.smoothness = 0.08h;
                    innerSurf.occlusion = 0.35h;
                    innerSurf.alpha = 1.0h;

                    InputData innerIn = (InputData)0;
                    innerIn.positionWS = input.positionWS;
                    innerIn.normalWS = baseNormal;
                    innerIn.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                    innerIn.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    innerIn.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                    innerIn.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
                    innerIn.bakedGI = SampleSH(innerIn.normalWS);
                    innerIn.shadowMask = half4(1.0h, 1.0h, 1.0h, 1.0h);

                    half4 innerCol = UniversalFragmentPBR(innerIn, innerSurf);
                    innerCol.rgb = MixFog(innerCol.rgb, innerIn.fogCoord);
                    innerCol.a = 1.0h;
                    return innerCol;
                }

                // Cross-section cap: mottled dark arterial tissue + charred cauterized perimeter + cooling molten rim.
                float edgeMask = saturate((float)input.color.r);
                float2 pMain = input.uv * float2(11.5, 9.0);
                float2 pFine = input.uv * float2(29.0, 24.0) + float2(3.7, -5.2);

                float nMain = OrganicFbm(pMain);
                float nFine = OrganicFbm(pFine);
                float nBumpX = OrganicFbm(pFine + float2(0.18, 0.0)) - nFine;
                float nBumpY = OrganicFbm(pFine + float2(0.0, 0.18)) - nFine;

                // Construct subtle tangent frame on the cut plane for organic wet tissue relief
                float3 upRef = abs(baseNormal.y) < 0.95 ? float3(0.0, 1.0, 0.0) : float3(1.0, 0.0, 0.0);
                float3 tangent = normalize(cross(upRef, baseNormal));
                float3 bitangent = cross(baseNormal, tangent);
                float3 reliefNormal = normalize(baseNormal + (tangent * nBumpX + bitangent * nBumpY) * 1.45);

                // Layered anatomical albedo: dark core cavities, rich wet dark crimson flesh, charred outer crust
                float fleshMask = smoothstep(0.24, 0.78, nMain * 0.72 + nFine * 0.28);
                float darkCavity = smoothstep(0.62, 0.92, nFine) * (1.0 - edgeMask * 0.65);
                half3 albedo = lerp(_CoreDark.rgb, _FleshMid.rgb, (half)fleshMask);
                albedo = lerp(albedo, _CoreDark.rgb * 0.65h, (half)(darkCavity * 0.65));

                float charBand = smoothstep(0.58, 0.96, edgeMask + (nFine - 0.5) * 0.22);
                albedo = lerp(albedo, _CharRim.rgb, (half)(charBand * 0.85));

                // Cooling Tigermark seared rim & hairline ember fissures
                float heat = saturate(_Heat);
                float shimmer = 0.88 + 0.12 * sin(_Phase * 11.0 + nMain * 14.0);
                float rimGlow = smoothstep(0.42, 0.94, edgeMask + (nFine - 0.5) * 0.26);
                float cracks = smoothstep(0.66, 0.88, nFine * 0.62 + nMain * 0.45) * (0.22 + 0.78 * edgeMask);
                float emberMask = saturate(rimGlow * 1.15 + cracks * 0.70) * shimmer;

                float hotFactor = heat * heat;
                float coolFactor = pow(heat, 1.25);
                half3 emberColor = lerp(_EmberCool.rgb, _EmberHot.rgb, (half)saturate(hotFactor * (0.45 + 0.75 * rimGlow)));
                half3 emission = emberColor * (half)(emberMask * coolFactor);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = 0.02h;
                surfaceData.specular = half3(0.0h, 0.0h, 0.0h);
                surfaceData.smoothness = (half)lerp(0.26, 0.72, fleshMask * (1.0 - charBand * 0.75));
                surfaceData.normalTS = half3(0.0h, 0.0h, 1.0h);
                surfaceData.emission = emission;
                surfaceData.occlusion = (half)lerp(0.62, 1.0, (1.0 - charBand * 0.45) * (0.72 + 0.28 * nMain));
                surfaceData.alpha = 1.0h;

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = reliefNormal;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
                inputData.bakedGI = SampleSH(inputData.normalWS);
                inputData.shadowMask = half4(1.0h, 1.0h, 1.0h, 1.0h);

                half4 col = UniversalFragmentPBR(inputData, surfaceData);
                col.rgb = MixFog(col.rgb, inputData.fogCoord);
                col.a = 1.0h;
                return col;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            Cull Off
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertShadow
            #pragma fragment FragShadow
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Heat;
                float _Phase;
                half4 _CoreDark;
                half4 _FleshMid;
                half4 _CharRim;
                half4 _EmberHot;
                half4 _EmberCool;
            CBUFFER_END

            float3 _LightDirection;
            float3 _LightPosition;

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
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirWS = normalize(_LightPosition - posWS);
                #else
                    float3 lightDirWS = _LightDirection;
                #endif
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, lightDirWS));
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
            Cull Off
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertDepth
            #pragma fragment FragDepth
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Heat;
                float _Phase;
                half4 _CoreDark;
                half4 _FleshMid;
                half4 _CharRim;
                half4 _EmberHot;
                half4 _EmberCool;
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
                float _Heat;
                float _Phase;
                half4 _CoreDark;
                half4 _FleshMid;
                half4 _CharRim;
                half4 _EmberHot;
                half4 _EmberCool;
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
