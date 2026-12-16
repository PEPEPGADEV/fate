#ifndef FBT_MAP_COMMON_INCLUDED
#define FBT_MAP_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// Convert Unity world meters (1 unit = 0.01 m, +Z North) to Godot Fuyuki meters (1 unit = 0.0254 m, -Z North).
static const float UNITY_TO_FUYUKI = 2.54;
float _MapNightShare;
float _FbtMapTime;
float _FbtMapTimeActive;

TEXTURE2D(_FbtFowTex);
SAMPLER(sampler_FbtFowTex);
float4 _FbtFowBounds;
float4 _FbtFowTexelSize;
half4 _FbtFowColor;
float _FbtFowEnabled;

float FbtFogVisibility(float3 positionWS)
{
    if (_FbtFowEnabled < 0.5) return 1.0;
    float2 fowUV = saturate((positionWS.xz * 100.0 - _FbtFowBounds.xy) * _FbtFowBounds.zw);
    float2 d = _FbtFowTexelSize.xy * 0.85;
    float vis = SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, fowUV, 0).r * 4.0
        + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2( d.x,  d.y)), 0).r
        + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2(-d.x,  d.y)), 0).r
        + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2( d.x, -d.y)), 0).r
        + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2(-d.x, -d.y)), 0).r;
    vis *= 0.125;
    return smoothstep(0.08, 0.92, vis);
}

half3 FbtApplyFogOfWarVis(half3 rgb, float fowVis)
{
    if (_FbtFowEnabled < 0.5) return rgb;
    float shroud = (1.0 - fowVis) * _FbtFowColor.a;
    return lerp(rgb, _FbtFowColor.rgb, (half)shroud);
}

half3 FbtApplyFogOfWar(half3 rgb, float3 positionWS)
{
    if (_FbtFowEnabled < 0.5) return rgb;
    return FbtApplyFogOfWarVis(rgb, FbtFogVisibility(positionWS));
}

float FbtMapTime()
{
    return _FbtMapTimeActive > 0.5 ? _FbtMapTime : _Time.y;
}

float2 UnityPosToFuyukiXZ(float3 posWS)
{
    return float2(posWS.x, -posWS.z) * UNITY_TO_FUYUKI;
}

float UnityPosToFuyukiY(float3 posWS)
{
    return posWS.y * UNITY_TO_FUYUKI;
}

void FbtDitherFadeClip(float2 positionCS, float fadeAlpha)
{
    if (fadeAlpha >= 0.999) return;
    uint2 px = uint2(positionCS.xy) & 3u;
    uint idx = px.y * 4u + px.x;
    static const float bayer[16] =
    {
         0.0 / 16.0,  8.0 / 16.0,  2.0 / 16.0, 10.0 / 16.0,
        12.0 / 16.0,  4.0 / 16.0, 14.0 / 16.0,  6.0 / 16.0,
         3.0 / 16.0, 11.0 / 16.0,  1.0 / 16.0,  9.0 / 16.0,
        15.0 / 16.0,  7.0 / 16.0, 13.0 / 16.0,  5.0 / 16.0
    };
    clip(fadeAlpha - (bayer[idx] + 0.03125));
}

half4 FbtLitPBR(
    float4 positionCS,
    float3 positionWS,
    float3 normalWS,
    half3 albedo,
    half metallic,
    half smoothness,
    half3 emission,
    half alpha,
    float fogFactor)
{
    float fowVis = FbtFogVisibility(positionWS);
    half3 nWS = NormalizeNormalPerPixel(normalWS);
    float2 screenUV = GetNormalizedScreenSpaceUV(positionCS);
#if defined(_MAIN_LIGHT_SHADOWS_SCREEN) && !defined(_SURFACE_TYPE_TRANSPARENT)
    float4 shadowCoord = float4(screenUV, positionCS.z, 1.0);
#else
    float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
#endif
    float fogCoord = InitializeInputDataFog(float4(positionWS, 1.0), fogFactor);
    half3 bakedGI = SampleSH(nWS);

    // Fully inside Fog of War shroud: skip UniversalFragmentPBR, env reflections, and Forward+ lights completely.
    half4 col;
    if (fowVis <= 0.001)
    {
        Light mainLight = GetMainLight(shadowCoord);
        half3 shroudRgb = albedo * (bakedGI + LightingLambert(
            mainLight.color * (mainLight.distanceAttenuation * mainLight.shadowAttenuation),
            mainLight.direction,
            nWS));
        shroudRgb = MixFog(shroudRgb, fogCoord);
#if defined(_SURFACE_TYPE_TRANSPARENT)
        shroudRgb = FbtApplyFogOfWarVis(shroudRgb, fowVis);
#endif
        col = half4(shroudRgb, alpha);
    }
    else
    {
        SurfaceData surfaceData = (SurfaceData)0;
        surfaceData.albedo = albedo;
        surfaceData.metallic = metallic;
        surfaceData.specular = half3(0.5h, 0.5h, 0.5h);
        surfaceData.smoothness = smoothness;
        surfaceData.normalTS = half3(0.0h, 0.0h, 1.0h);
        surfaceData.emission = emission * (half)fowVis;
        surfaceData.occlusion = 1.0h;
        surfaceData.alpha = alpha;

        InputData inputData = (InputData)0;
        inputData.positionWS = positionWS;
        inputData.normalWS = nWS;
        inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(positionWS);
        inputData.normalizedScreenSpaceUV = screenUV;
        inputData.shadowCoord = shadowCoord;
        inputData.fogCoord = fogCoord;
        inputData.bakedGI = bakedGI;
        inputData.shadowMask = half4(1.0h, 1.0h, 1.0h, 1.0h);

        col = UniversalFragmentPBR(inputData, surfaceData);
        if (fowVis < 0.999)
        {
            // Suppress local point-light pools (streetlamps/lanterns) inside Fog of War so unseen lights never bleed through shroud.
            Light mainLight = GetMainLight(shadowCoord);
            half3 baseLit = albedo * (bakedGI + LightingLambert(
                mainLight.color * (mainLight.distanceAttenuation * mainLight.shadowAttenuation),
                mainLight.direction,
                nWS));
            col.rgb = lerp(baseLit, col.rgb, (half)fowVis);
        }
        col.rgb = MixFog(col.rgb, fogCoord);
#if defined(_SURFACE_TYPE_TRANSPARENT)
        col.rgb = FbtApplyFogOfWarVis(col.rgb, fowVis);
#endif
    }
    return col;
}

half4 FbtLitMatte(
    float3 posWS,
    float3 normalWS,
    float4 posCS,
    half3 albedo,
    half3 emission,
    float fogFactor)
{
    half3 nWS = (half3)NormalizeNormalPerPixel(normalWS);
    float2 screenUV = GetNormalizedScreenSpaceUV(posCS);
#if defined(_MAIN_LIGHT_SHADOWS_SCREEN) && !defined(_SURFACE_TYPE_TRANSPARENT)
    float4 shadowCoord = float4(screenUV, posCS.z, 1.0);
#else
    float4 shadowCoord = TransformWorldToShadowCoord(posWS);
#endif

    float fowVis = FbtFogVisibility(posWS);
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
        inputData.positionWS = posWS;
        inputData.normalizedScreenSpaceUV = screenUV;

        half3 addLighting = half3(0.0h, 0.0h, 0.0h);
        uint pixelLightCount = GetAdditionalLightsCount();
#if USE_CLUSTER_LIGHT_LOOP
        [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
        {
            CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
#if defined(_ADDITIONAL_LIGHT_SHADOWS)
            Light light = GetAdditionalLight(lightIndex, inputData.positionWS, half4(1.0h, 1.0h, 1.0h, 1.0h));
            half3 lightColor = light.color * (light.distanceAttenuation * light.shadowAttenuation);
#else
            Light light = GetAdditionalLight(lightIndex, inputData.positionWS);
            half3 lightColor = light.color * light.distanceAttenuation;
#endif
            addLighting += LightingLambert(lightColor, light.direction, nWS);
        }
#endif

        LIGHT_LOOP_BEGIN(pixelLightCount)
#if defined(_ADDITIONAL_LIGHT_SHADOWS)
            Light light = GetAdditionalLight(lightIndex, inputData.positionWS, half4(1.0h, 1.0h, 1.0h, 1.0h));
            half3 lightColor = light.color * (light.distanceAttenuation * light.shadowAttenuation);
#else
            Light light = GetAdditionalLight(lightIndex, inputData.positionWS);
            half3 lightColor = light.color * light.distanceAttenuation;
#endif
            addLighting += LightingLambert(lightColor, light.direction, nWS);
        LIGHT_LOOP_END
        lighting += addLighting * (half)fowVis;
    }
#endif

    half3 rgb = albedo * lighting + emission * (half)fowVis;
    float fogCoord = InitializeInputDataFog(float4(posWS, 1.0), fogFactor);
    rgb = MixFog(rgb, fogCoord);
#if defined(_SURFACE_TYPE_TRANSPARENT)
    rgb = FbtApplyFogOfWarVis(rgb, fowVis);
#endif
    return half4(rgb, 1.0h);
}

#endif
