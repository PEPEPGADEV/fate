#ifndef FBT_MAP_COMMON_INCLUDED
#define FBT_MAP_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// Convert Unity world meters (1 unit = 0.01 m, +Z North) to Godot Fuyuki meters (1 unit = 0.0254 m, -Z North).
static const float UNITY_TO_FUYUKI = 2.54;

float2 UnityPosToFuyukiXZ(float3 posWS)
{
    return float2(posWS.x, -posWS.z) * UNITY_TO_FUYUKI;
}

float UnityPosToFuyukiY(float3 posWS)
{
    return posWS.y * UNITY_TO_FUYUKI;
}

half4 FbtLitPBR(
    float3 positionWS,
    float3 normalWS,
    half3 albedo,
    half metallic,
    half smoothness,
    half3 emission,
    half alpha,
    float fogFactor)
{
    SurfaceData surfaceData = (SurfaceData)0;
    surfaceData.albedo = albedo;
    surfaceData.metallic = metallic;
    surfaceData.specular = half3(0.5h, 0.5h, 0.5h);
    surfaceData.smoothness = smoothness;
    surfaceData.normalTS = half3(0.0h, 0.0h, 1.0h);
    surfaceData.emission = emission;
    surfaceData.occlusion = 1.0h;
    surfaceData.alpha = alpha;

    InputData inputData = (InputData)0;
    inputData.positionWS = positionWS;
    inputData.normalWS = NormalizeNormalPerPixel(normalWS);
    inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(positionWS);
#if defined(_MAIN_LIGHT_SHADOWS_SCREEN) && !defined(_SURFACE_TYPE_TRANSPARENT)
    float4 clipPos = TransformWorldToHClip(positionWS);
    inputData.shadowCoord = ComputeScreenPos(clipPos);
#else
    inputData.shadowCoord = TransformWorldToShadowCoord(positionWS);
#endif
    inputData.fogCoord = InitializeInputDataFog(float4(positionWS, 1.0), fogFactor);
    inputData.bakedGI = SampleSH(inputData.normalWS);
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(TransformWorldToHClip(positionWS));
    inputData.shadowMask = half4(1.0h, 1.0h, 1.0h, 1.0h);

    half4 col = UniversalFragmentPBR(inputData, surfaceData);
    col.rgb = MixFog(col.rgb, inputData.fogCoord);
    return col;
}

#endif
