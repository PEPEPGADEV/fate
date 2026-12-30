Shader "Fbt/Map/FuyukiDecal"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1,1,1,1)
        _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull [_Cull]
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #define _SURFACE_TYPE_TRANSPARENT 1
            #include "FbtMapCommon.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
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
                float fogFactor : TEXCOORD3;
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                half3 vertexLighting : TEXCOORD4;
                #endif
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                o.vertexLighting = VertexLighting(o.positionWS, (half3)o.normalWS);
                #endif
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                clip(tex.a - 0.004h);

                half3 nWS = (half3)NormalizeNormalPerPixel(i.normalWS);
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);

                float fowVis = FbtFogVisibility(i.positionWS);
                half3 lighting = SampleSH(nWS);
                Light mainLight = GetMainLight(shadowCoord);
                lighting += LightingLambert(
                    mainLight.color * (mainLight.distanceAttenuation * mainLight.shadowAttenuation),
                    mainLight.direction,
                    nWS);

                #if defined(_ADDITIONAL_LIGHTS)
                if (fowVis > 0.001)
                {
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);

                    half3 addLighting = half3(0.0h, 0.0h, 0.0h);
                    uint pixelLightCount = GetAdditionalLightsCount();
                    #if USE_CLUSTER_LIGHT_LOOP
                    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                    {
                        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                        Light light = GetAdditionalLight(lightIndex, inputData.positionWS);
                        addLighting += LightingLambert(
                            light.color * light.distanceAttenuation,
                            light.direction,
                            nWS);
                    }
                    #endif

                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light light = GetAdditionalLight(lightIndex, inputData.positionWS);
                        addLighting += LightingLambert(
                            light.color * light.distanceAttenuation,
                            light.direction,
                            nWS);
                    LIGHT_LOOP_END
                    lighting += addLighting * (half)fowVis;
                }
                #endif

                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                lighting += i.vertexLighting * (half)fowVis;
                #endif

                half3 decalAlbedo = tex.rgb;
                half decalAlpha = tex.a;
                half3 decalEmission = half3(0.0h, 0.0h, 0.0h);
                float winter = _FbtWinterAmount;
                if (winter > 0.001)
                {
                    // Turn fallen pink sakura petals into crisp pale snow flecks and darken/glaze puddles into frost ice.
                    float pinkness = saturate((decalAlbedo.r - decalAlbedo.g) * 4.5);
                    half lum = dot(decalAlbedo, half3(0.299h, 0.587h, 0.114h));
                    half3 snowFleck = half3(0.64h, 0.73h, 0.85h) * (half)(0.85 + 0.25 * lum);
                    half3 frostPuddle = lerp(half3(0.36h, 0.50h, 0.66h), half3(0.64h, 0.76h, 0.88h), lum);
                    half3 winterDecal = lerp(frostPuddle, snowFleck, (half)pinkness);
                    decalAlbedo = lerp(decalAlbedo, winterDecal, (half)winter);
                    decalAlpha *= (half)lerp(1.0, lerp(0.85, 0.62, pinkness), winter);
                }
                FbtApplyWorldMadness(i.positionWS, (float3)nWS, decalAlbedo, decalEmission);
                half3 col = decalAlbedo * lighting + decalEmission * (half)fowVis;
                float fogCoord = InitializeInputDataFog(float4(i.positionWS, 1.0), i.fogFactor);
                col = MixFog(col, fogCoord);
                col = FbtApplyFogOfWarVis(col, fowVis);
                FbtApplyDelusionMapPostLight(i.positionWS, (float3)nWS, col);
                return half4(col, decalAlpha);
            }
            ENDHLSL
        }
    }
}
