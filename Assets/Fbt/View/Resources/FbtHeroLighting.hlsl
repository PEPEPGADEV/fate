#ifndef FBT_HERO_LIGHTING_INCLUDED
#define FBT_HERO_LIGHTING_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// Driven globally by MapSky (0 = day, 0.3 = dawn, 0.5 = sunset, 1.0 = night).
float _MapNightShare;

// Strictly local-only Delusion Illusion 3D collapse uniforms (zero when inactive -> zero cost).
float4 _FbtDelusionWorldParams; // x = decay01 (0..1), y = phase (sec), z = shatter01
float4 _FbtDelusionWorldOrigin; // xyz = local victim world position (m)

// Surface profiles baked by VmdlModelImporter (auto-detected or set in .fbtmodel.json):
//   0 = Default / Cloth   (strictly matte painted cloth — zero plastic specular, crisp shadow planes)
//   1 = Skin / Face       (matte anime skin — warm peach-rose shadow tint, subtle terminator warmth)
//   2 = Hair              (matte base + crisp albedo-tinted stylized hair ribbon highlight)
//   3 = Leather / Dark    (rich dark fold contrast + tight satin highlight, never glossy plastic)
//   4 = Metal / Weapon    (sharp metallic specular + analytic sky/ground reflection)
//   5 = Eye / Accent      (clean vivid illumination + tiny crisp eye catchlight)
struct FbtHeroProfileParams
{
    half wrap;
    half shadowReceive;
    half rampStrength;
    half smoothness;
    half metallic;
    half specScale;
    half tintSpec;
    half rimScale;
    half rimPower;
    half sssWeight;
    half camFill;
    half hairSheen;
    half3 shadowTint;
};

FbtHeroProfileParams FbtGetHeroProfile(half profileFloat)
{
    int p = (int)round(profileFloat);
    FbtHeroProfileParams o;
    if (p == 1)
    {
        // Skin / Face: strictly matte, warm peach shadow tint, soft face self-shadowing (no plastic shine).
        o.wrap = 0.54h;
        o.shadowReceive = 0.38h;
        o.rampStrength = 0.62h;
        o.smoothness = 0.0h;
        o.metallic = 0.0h;
        o.specScale = 0.0h;
        o.tintSpec = 0.0h;
        o.rimScale = 0.24h;
        o.rimPower = 5.2h;
        o.sssWeight = 0.16h;
        o.camFill = 0.18h;
        o.hairSheen = 0.0h;
        o.shadowTint = half3(0.95h, 0.76h, 0.71h);
    }
    else if (p == 2)
    {
        // Hair: matte base + tight stylized anime highlight band (zero broad Blinn-Phong plastic ball).
        o.wrap = 0.42h;
        o.shadowReceive = 0.68h;
        o.rampStrength = 0.66h;
        o.smoothness = 0.0h;
        o.metallic = 0.0h;
        o.specScale = 0.0h;
        o.tintSpec = 0.85h;
        o.rimScale = 0.46h;
        o.rimPower = 5.0h;
        o.sssWeight = 0.04h;
        o.camFill = 0.10h;
        o.hairSheen = 0.19h;
        o.shadowTint = half3(0.72h, 0.71h, 0.86h);
    }
    else if (p == 3)
    {
        // Leather / Dark coat: crisp sculpted folds + tight restrained satin sheen (never vinyl/plastic).
        o.wrap = 0.34h;
        o.shadowReceive = 0.78h;
        o.rampStrength = 0.64h;
        o.smoothness = 0.54h;
        o.metallic = 0.04h;
        o.specScale = 0.14h;
        o.tintSpec = 0.55h;
        o.rimScale = 0.54h;
        o.rimPower = 5.0h;
        o.sssWeight = 0.0h;
        o.camFill = 0.09h;
        o.hairSheen = 0.0h;
        o.shadowTint = half3(0.72h, 0.74h, 0.88h);
    }
    else if (p == 4)
    {
        // Metal / Weapon: crisp tight metallic glint + procedural hemisphere reflection.
        o.wrap = 0.30h;
        o.shadowReceive = 0.86h;
        o.rampStrength = 0.48h;
        o.smoothness = 0.72h;
        o.metallic = 0.70h;
        o.specScale = 0.86h;
        o.tintSpec = 0.90h;
        o.rimScale = 0.78h;
        o.rimPower = 4.2h;
        o.sssWeight = 0.0h;
        o.camFill = 0.08h;
        o.hairSheen = 0.0h;
        o.shadowTint = half3(0.66h, 0.70h, 0.85h);
    }
    else if (p == 5)
    {
        // Eye / Accent: crisp vivid lighting + tiny pinpoint catchlight.
        o.wrap = 0.80h;
        o.shadowReceive = 0.18h;
        o.rampStrength = 0.32h;
        o.smoothness = 0.78h;
        o.metallic = 0.0h;
        o.specScale = 0.16h;
        o.tintSpec = 0.0h;
        o.rimScale = 0.10h;
        o.rimPower = 5.4h;
        o.sssWeight = 0.0h;
        o.camFill = 0.28h;
        o.hairSheen = 0.0h;
        o.shadowTint = half3(0.92h, 0.90h, 0.96h);
    }
    else
    {
        // 0 = Default / Cloth: strictly matte hand-painted fabric (LoL / FGO Arcade — zero plastic specular).
        o.wrap = 0.38h;
        o.shadowReceive = 0.76h;
        o.rampStrength = 0.66h;
        o.smoothness = 0.0h;
        o.metallic = 0.0h;
        o.specScale = 0.0h;
        o.tintSpec = 0.50h;
        o.rimScale = 0.42h;
        o.rimPower = 5.2h;
        o.sssWeight = 0.0h;
        o.camFill = 0.08h;
        o.hairSheen = 0.0h;
        o.shadowTint = half3(0.74h, 0.73h, 0.88h);
    }
    return o;
}

struct FbtHeroSurfaceParams
{
    half3 albedo;
    half3 emission;
    half metallic;       // < 0 -> use profile default
    half smoothness;     // < 0 -> use profile default
    half rimScale;       // multiplier on profile rim (default 1.0)
    half surfaceProfile;
    half shadowWarmth;   // optional extra shadow warmth shift [-1..1]
    half bakedOcclusion; // UV2.x: 0 = unoccluded / unbaked, up to 0.60 in deep crevices
    half bakedHeight;    // UV2.y: 0 = unbaked fallback, else 0.01 + height01 * 0.99
    half corruption;     // 0 = normal, 1 = Heaven's Feel blackened Grail corruption
    half4 chromaticSever; // x=cuts(0..10), y=10-bit hueMask, z=severFlash(0..1), w=voidBlack(0..1)
};

half FbtRgbToHue01(half3 c, out half chroma)
{
    half mx = max(c.r, max(c.g, c.b));
    half mn = min(c.r, min(c.g, c.b));
    chroma = mx - mn;
    if (chroma < 0.001h) return 0.0h;
    half h;
    if (mx == c.r)
        h = (c.g - c.b) / chroma + (c.g < c.b ? 6.0h : 0.0h);
    else if (mx == c.g)
        h = (c.b - c.r) / chroma + 2.0h;
    else
        h = (c.r - c.g) / chroma + 4.0h;
    return frac(h * (1.0h / 6.0h));
}

float FbtCorruptHash31(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.yzx + 33.33);
    return frac((p.x + p.y) * p.z);
}

float FbtCorruptNoise3(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float n000 = FbtCorruptHash31(i + float3(0.0, 0.0, 0.0));
    float n100 = FbtCorruptHash31(i + float3(1.0, 0.0, 0.0));
    float n010 = FbtCorruptHash31(i + float3(0.0, 1.0, 0.0));
    float n110 = FbtCorruptHash31(i + float3(1.0, 1.0, 0.0));
    float n001 = FbtCorruptHash31(i + float3(0.0, 0.0, 1.0));
    float n101 = FbtCorruptHash31(i + float3(1.0, 0.0, 1.0));
    float n011 = FbtCorruptHash31(i + float3(0.0, 1.0, 1.0));
    float n111 = FbtCorruptHash31(i + float3(1.0, 1.0, 1.0));
    float nx00 = lerp(n000, n100, f.x);
    float nx10 = lerp(n010, n110, f.x);
    float nx01 = lerp(n001, n101, f.x);
    float nx11 = lerp(n011, n111, f.x);
    float nxy0 = lerp(nx00, nx10, f.y);
    float nxy1 = lerp(nx01, nx11, f.y);
    return lerp(nxy0, nxy1, f.z);
}

// Cohesively sinks hallucinated 3D units down into the dark liquid pools near the end of the 1.5 s collapse,
// while keeping the victim's own hero standing cleanly above the mirror surface at center.
void FbtApplyHeroDelusionVertex(inout float3 posWS)
{
    float decay = saturate(_FbtDelusionWorldParams.x);
    if (decay <= 0.001) return;

    float t = _FbtDelusionWorldParams.y;
    float distXZ = length(posWS.xz - _FbtDelusionWorldOrigin.xz);
    float otherUnit = smoothstep(0.95, 2.35, distXZ);
    if (otherUnit <= 0.001) return;

    float sinkLin = smoothstep(0.28, 1.0, decay);
    float sinkT = (sinkLin > 1e-4 ? pow(sinkLin, 1.85) : 0.0) * otherUnit;
    if (sinkT <= 0.001) return;

    float sway = sin(t * 22.0 + posWS.x * 2.5 - posWS.z * 2.5) * 0.020 * sinkT;
    posWS.x += sway;
    posWS.z -= sway;
    posWS.y -= sinkT * 1.35;
}

// Wet climbing dark liquid collar, glistening waterline meniscus, and moody twilight shift on 3D hero models!
void FbtApplyHeroDelusionFragment(float3 positionWS, float3 normalWS, float3 viewDirWS, inout half3 finalRgb)
{
    float decay = saturate(_FbtDelusionWorldParams.x);
    if (decay <= 0.001) return;

    float t = _FbtDelusionWorldParams.y;
    float distXZ = length(positionWS.xz - _FbtDelusionWorldOrigin.xz);
    float otherUnit = smoothstep(0.95, 2.35, distXZ);
    float local = lerp(smoothstep(0.24, 1.0, decay) * 0.68, saturate(decay * 1.08), otherUnit);
    if (local <= 0.001) return;

    float nA = FbtCorruptNoise3(positionWS * 3.0 + float3(0.0, t * 0.75, 0.0));
    float nB = FbtCorruptNoise3(positionWS * 6.2 + float3(nA * 1.6, -t * 0.55, nA * 1.4));
    float aboveFloor = positionWS.y - _FbtDelusionWorldOrigin.y;
    float lapWave = sin(positionWS.x * 4.5 + positionWS.z * 4.5 - t * 4.2) * 0.07 + (nA - 0.5) * 0.18;

    // Subtle warm-shadow grade (zero grey washout!) while crimson-black liquid veins creep up boots & hallucinated units!
    half luma = dot(max(finalRgb, half3(0.0h, 0.0h, 0.0h)), half3(0.299h, 0.587h, 0.114h));
    finalRgb = lerp(finalRgb, half3(luma * 0.92h, luma * 0.78h, luma * 0.82h), (half)(local * 0.38));
    finalRgb *= (half)lerp(1.0, lerp(0.82, 0.56, otherUnit), local);

    float cPhase = frac(nB * 3.4 - t * 0.16);
    float vein = 1.0 - smoothstep(0.03, 0.20, abs(cPhase - 0.5) * 2.0);
    float wetRise = lerp(lerp(0.04, 0.36, smoothstep(0.32, 1.0, decay)), lerp(0.12, 1.15, smoothstep(0.18, 0.98, decay)), otherUnit) + lapWave;
    float submergeWet = (1.0 - smoothstep(wetRise - 0.16, wetRise + 0.10, aboveFloor)) * smoothstep(-0.30, -0.02, aboveFloor) * smoothstep(0.12, 0.45, local);
    float meniscus = exp(-abs(aboveFloor - wetRise) / 0.065) * smoothstep(-0.20, 0.0, aboveFloor) * smoothstep(0.16, 0.50, local);

    half fres = pow(max(1.0h - saturate(dot((half3)normalWS, (half3)viewDirWS)), 1e-4h), 2.8h);
    half3 wetCoat = half3(0.012h, 0.002h, 0.006h)
                  + half3(1.05h, 0.05h, 0.08h) * (half)(vein * 0.82)
                  + half3(0.32h, 0.03h, 0.05h) * (fres * 0.70h);
    finalRgb = lerp(finalRgb, wetCoat, (half)(submergeWet * 0.94));
    finalRgb += half3(1.05h, 0.06h, 0.09h) * (half)(meniscus * (0.62 + 0.35 * fres));
    if (otherUnit < 0.5)
        finalRgb += half3(0.85h, 0.05h, 0.08h) * (fres * (half)(0.38 * smoothstep(0.35, 1.0, decay)));
}

half3 FbtEvaluateHeroLighting(
    float3 positionWS,
    float3 normalWS,
    float3 viewDirWS,
    float2 screenUV,
    float4 shadowCoord,
    half3 bakedGI,
    FbtHeroSurfaceParams surf)
{
    FbtHeroProfileParams prof = FbtGetHeroProfile(surf.surfaceProfile);

    bool hasExplicitSmoothness = surf.smoothness >= 0.0h;
    half metallic = surf.metallic >= 0.0h ? saturate(surf.metallic) : prof.metallic;
    half smoothness = hasExplicitSmoothness ? saturate(surf.smoothness) : prof.smoothness;
    half bakedAo = 1.0h - saturate(surf.bakedOcclusion);
    half rimScale = prof.rimScale * max(0.0h, surf.rimScale) * lerp(0.25h, 1.0h, bakedAo);

    // True night gate: Dawn (0.3) and Sunset (0.5) keep pure sun/warm lighting with ZERO blue night haze.
    half trueNight = smoothstep(0.62h, 0.96h, saturate((half)_MapNightShare));

    half3 nWS = (half3)normalWS;
    half3 vWS = (half3)viewDirWS;
    half ndv = saturate(dot(nWS, vWS));
    half rawAlbedoLuma = dot(surf.albedo, half3(0.299h, 0.587h, 0.114h));
    half severCuts = max(0.0h, surf.chromaticSever.x);
    half severVoid = saturate(surf.chromaticSever.w);
    half severFlash = saturate(surf.chromaticSever.z);
    half severPixelDesat = 0.0h;
    half severFullGray = 0.0h;
    half severBandHit = 0.0h;
    if (severCuts > 0.001h || severVoid > 0.001h)
    {
        half chroma;
        half hue01 = FbtRgbToHue01(surf.albedo, chroma);
        float hPos = (float)hue01 * 10.0;
        int s0 = ((int)floor(hPos)) % 10;
        if (s0 < 0) s0 += 10;
        int s1 = (s0 + 1) % 10;
        half sFrac = (half)frac(hPos);
        uint hueBits = (uint)round(max(0.0, (float)surf.chromaticSever.y));
        half cut0 = (hueBits & (1u << s0)) != 0u ? 1.0h : 0.0h;
        half cut1 = (hueBits & (1u << s1)) != 0u ? 1.0h : 0.0h;
        half bandCut = lerp(cut0, cut1, smoothstep(0.30h, 0.70h, sFrac));
        severBandHit = bandCut * smoothstep(0.04h, 0.22h, chroma);

        half globalProg = saturate(severCuts * (1.0h / 9.0h));
        severFullGray = max(smoothstep(8.5h, 9.0h, severCuts), severVoid);
        // Each cut strips its spectral hue band completely to gray AND drains remaining vibrancy step-by-step;
        // by cut 9 (severFullGray = 1) zero chroma remains anywhere on the hero.
        severPixelDesat = saturate(max(max(bandCut, globalProg * 0.78h), severFullGray));

        half monoAlb = rawAlbedoLuma;
        surf.albedo = lerp(surf.albedo, monoAlb.xxx, severPixelDesat);
        half monoEm = dot(surf.emission, half3(0.299h, 0.587h, 0.114h));
        surf.emission = lerp(surf.emission, monoEm.xxx, severPixelDesat);
    }
    half corrupt = saturate(surf.corruption);
    if (corrupt > 0.001h)
    {
        // Heaven's Feel Grail blackening (Blackened Berserker / Saber Alter):
        // deep charred obsidian/graphite silhouette that keeps sculpted armor/hair/face readable without washing out.
        half formCurve = pow(saturate(rawAlbedoLuma), 0.82h);
        int profId = (int)round(surf.surfaceProfile);
        half3 charredBase = profId == 1
            ? half3(0.022h, 0.018h, 0.020h) + half3(0.088h, 0.072h, 0.076h) * formCurve
            : profId == 4
                ? half3(0.018h, 0.014h, 0.018h) + half3(0.115h, 0.085h, 0.090h) * formCurve
                : half3(0.012h, 0.009h, 0.013h) + half3(0.064h, 0.048h, 0.056h) * formCurve;
        surf.albedo = lerp(surf.albedo, charredBase, corrupt);
        surf.emission *= (1.0h - corrupt * 0.92h);
    }
    half albedoLuma = dot(surf.albedo, half3(0.299h, 0.587h, 0.114h));

    // Main directional sun/moon light with real URP shadows.
    Light mainLight = GetMainLight(shadowCoord, positionWS, half4(1.0h, 1.0h, 1.0h, 1.0h));
    half3 lightDir = (half3)mainLight.direction;
    half3 sunCol = (half3)(mainLight.color * mainLight.distanceAttenuation);
    half sunLuma = dot(sunCol, half3(0.299h, 0.587h, 0.114h));
    half shadowAtten = lerp(1.0h, (half)mainLight.shadowAttenuation, prof.shadowReceive);

    // Sculpted anime/MOBA light-to-shadow break (crisp painted planes instead of airbrushed plastic gradient).
    half ndotl = dot(nWS, lightDir);
    half wrapped = saturate((ndotl + prof.wrap) / (1.0h + prof.wrap));
    half litSignal = wrapped * lerp(0.32h, 1.0h, shadowAtten);
    half paintedBand = smoothstep(0.28h, 0.58h, litSignal);
    half ramp = lerp(litSignal, paintedBand, prof.rampStrength);

    // Rich tinted shadow color (warm peach for skin, cool indigo for cloth/metal) — keeps deep authentic blacks.
    half3 shadowTint = prof.shadowTint;
    if (abs(surf.shadowWarmth) > 0.001h)
    {
        half3 warmShift = surf.shadowWarmth > 0.0h
            ? half3(1.08h, 0.95h, 0.88h)
            : half3(0.88h, 0.94h, 1.08h);
        shadowTint = lerp(shadowTint, shadowTint * warmShift, abs(surf.shadowWarmth));
    }

    half3 baseAmbient = bakedGI;
    // Night-only subtle readability lift (zero during Day/Dawn/Sunset so blacks stay rich and non-milky).
    half3 nightLift = half3(0.72h, 0.82h, 1.06h) * (trueNight * lerp(0.065h, 0.105h, saturate(prof.camFill * 3.0h)));
    baseAmbient += nightLift;

    half3 shadowLight = baseAmbient * shadowTint;

    // Gentle camera-side fill ONLY strong enough to keep backlit faces clean without flattening body contrast.
    half camFillFactor = saturate(ndv * 0.55h + 0.45h) * saturate(nWS.y * 0.25h + 0.80h);
    half3 fillColor = lerp(baseAmbient, max(baseAmbient, sunCol * 0.45h), 0.35h);
    shadowLight += fillColor * (camFillFactor * prof.camFill);

    // Compress excessive Sunset/Bloom spikes slightly while preserving rich directional key contrast.
    half3 heroSun = sunCol / (1.0h + max(0.0h, sunLuma - 1.15h) * 0.38h);
    half3 litLight = baseAmbient * 0.48h + heroSun * 0.94h;

    // Apply rest-pose Baked Mesh AO (sculpts chin, collar, sleeves, coat folds, hat underside cleanly at 56 deg).
    shadowLight *= lerp(0.54h, 1.0h, bakedAo);
    litLight *= lerp(0.80h, 1.0h, bakedAo);

    half3 directDiffuse = lerp(shadowLight, litLight, ramp);

    // Delicate warm subsurface glow along the light terminator on skin (FGOA polish).
    if (prof.sssWeight > 0.001h && sunLuma > 0.01h)
    {
        half termDist = (ndotl - 0.05h) * 4.2h;
        half sssBand = exp(-termDist * termDist) * shadowAtten * bakedAo;
        directDiffuse += half3(1.0h, 0.40h, 0.26h) * (sssBand * prof.sssWeight * min(sunLuma, 1.15h));
    }

    // Real Dota 2 / LoL Top-Down Value Gradient (feet grounded darker ~0.84x, shoulders/head crisp ~1.08x).
    half height01 = surf.bakedHeight > 0.005h
        ? saturate((surf.bakedHeight - 0.01h) / 0.99h)
        : saturate(nWS.y * 0.5h + 0.5h);
    half topDown = lerp(0.84h, 1.08h, smoothstep(0.05h, 0.92h, height01))
        * lerp(0.95h, 1.03h, saturate(nWS.y * 0.5h + 0.5h));
    directDiffuse *= topDown;

    // Diffuse energy (metals shift energy from diffuse into tinted specular/reflection).
    half3 finalRgb = surf.albedo * (1.0h - metallic * 0.70h) * directDiffuse;

    // Tight Specular ONLY for surfaces that actually shine (Metal, Leather, Eye, or explicit mask/smoothness override).
    // Matte Cloth & Skin have specScale = 0 so they never develop greasy Blinn-Phong plastic lobes.
    half baseSpecScale = prof.specScale;
    if (baseSpecScale <= 0.001h && (hasExplicitSmoothness || metallic > 0.05h) && smoothness > 0.25h)
        baseSpecScale = saturate((smoothness - 0.20h) * 0.75h + metallic * 0.45h);

    half specPower = exp2(3.5h + smoothness * 5.0h); // tight >= 30..360 lobe, never fat plastic pow 9
    half3 specTint = lerp(half3(1.0h, 1.0h, 1.0h), max(surf.albedo, half3(0.24h, 0.24h, 0.24h)), max(prof.tintSpec, metallic));
    half effectiveSpecScale = baseSpecScale * (0.25h + smoothness * 0.85h) * (1.0h + metallic * 0.50h);

    if (effectiveSpecScale > 0.001h)
    {
        half3 halfVec = SafeNormalize(lightDir + vWS);
        half ndh = saturate(dot(nWS, halfVec));
        half specLobe = pow(ndh, specPower) * shadowAtten;
        finalRgb += specTint * heroSun * (specLobe * effectiveSpecScale);
    }

    // Crisp stylized anime hair highlight ribbon (albedo-tinted, sharp edge — zero blurry plastic sheen).
    if (prof.hairSheen > 0.001h)
    {
        half3 hairHalf = SafeNormalize(vWS + half3(0.0h, 0.54h, 0.0h) + lightDir * 0.44h);
        half hDot = saturate(dot(nWS, hairHalf));
        half band = smoothstep(0.80h, 0.89h, hDot) * (1.0h - smoothstep(0.92h, 0.975h, hDot) * 0.45h);
        half3 hairTint = lerp(half3(1.0h, 1.0h, 1.0h), max(surf.albedo * 1.45h, half3(0.22h, 0.22h, 0.26h)), 0.84h);
        half3 hairLight = max(heroSun * 0.65h + baseAmbient * 0.35h, half3(0.12h, 0.14h, 0.18h));
        half nightHairMul = lerp(1.0h, 0.42h, trueNight);
        finalRgb += hairTint * hairLight * (band * prof.hairSheen * nightHairMul * lerp(0.35h, 1.0h, shadowAtten));
    }

    // Analytic sky-horizon-ground reflection ONLY for metallic parts (weapons, armor, gold trim).
    if (metallic > 0.08h)
    {
        half3 reflDir = reflect(-vWS, nWS);
        half reflY = reflDir.y;
        half3 skyRefl = max(baseAmbient * 1.45h, half3(0.28h, 0.34h, 0.48h)) + heroSun * 0.25h;
        half3 horRefl = lerp(baseAmbient * 1.05h, heroSun * 0.68h + baseAmbient * 0.40h, 0.55h);
        half3 gndRefl = baseAmbient * half3(0.50h, 0.46h, 0.44h);
        half3 envCol = reflY >= 0.0h
            ? lerp(horRefl, skyRefl, saturate(reflY * 1.6h))
            : lerp(horRefl, gndRefl, saturate(-reflY * 1.6h));
        half reflFresnel = 0.22h + 0.78h * pow(1.0h - ndv, 3.2h);
        finalRgb += specTint * envCol * (metallic * (0.26h + smoothness * 0.50h) * reflFresnel);
    }

    // Additional lights (Fuyuki night streetlamps, Lobby 3-point rig, Podium spotlights, VFX lights).
    #if defined(_ADDITIONAL_LIGHTS)
        InputData inputData = (InputData)0;
        inputData.positionWS = positionWS;
        inputData.normalizedScreenSpaceUV = screenUV;

        half3 addDiffuse = half3(0.0h, 0.0h, 0.0h);
        half3 addSpecular = half3(0.0h, 0.0h, 0.0h);
        uint pixelLightCount = GetAdditionalLightsCount();

        #if USE_CLUSTER_LIGHT_LOOP
        [loop] for (uint li = 0; li < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); li++)
        {
            CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
            #if defined(_ADDITIONAL_LIGHT_SHADOWS)
                Light al = GetAdditionalLight(li, inputData.positionWS, half4(1.0h, 1.0h, 1.0h, 1.0h));
                half atten = (half)(al.distanceAttenuation * al.shadowAttenuation);
            #else
                Light al = GetAdditionalLight(li, inputData.positionWS);
                half atten = (half)al.distanceAttenuation;
            #endif
            half3 alCol = (half3)al.color * atten;
            half ndlA = saturate((dot(nWS, (half3)al.direction) + 0.25h) / 1.25h);
            addDiffuse += alCol * ndlA;
            if (effectiveSpecScale > 0.001h)
            {
                half3 hA = SafeNormalize((half3)al.direction + vWS);
                addSpecular += alCol * pow(saturate(dot(nWS, hA)), specPower) * 0.45h;
            }
        }
        #endif

        LIGHT_LOOP_BEGIN(pixelLightCount)
            #if defined(_ADDITIONAL_LIGHT_SHADOWS)
                Light al = GetAdditionalLight(lightIndex, inputData.positionWS, half4(1.0h, 1.0h, 1.0h, 1.0h));
                half atten = (half)(al.distanceAttenuation * al.shadowAttenuation);
            #else
                Light al = GetAdditionalLight(lightIndex, inputData.positionWS);
                half atten = (half)al.distanceAttenuation;
            #endif
            half3 alCol = (half3)al.color * atten;
            half ndlA = saturate((dot(nWS, (half3)al.direction) + 0.25h) / 1.25h);
            addDiffuse += alCol * ndlA;
            if (effectiveSpecScale > 0.001h)
            {
                half3 hA = SafeNormalize((half3)al.direction + vWS);
                addSpecular += alCol * pow(saturate(dot(nWS, hA)), specPower) * 0.45h;
            }
        LIGHT_LOOP_END

        finalRgb += surf.albedo * (1.0h - metallic * 0.65h) * addDiffuse * 0.72h;
        if (effectiveSpecScale > 0.001h)
            finalRgb += specTint * addSpecular * effectiveSpecScale;
    #endif

    // Razor-thin silhouette Rim Light: subtle sunlit edge during Day/Sunset (zero vinyl coating),
    // stepping up cleanly at true Night so dark silhouettes stay crisp against dark asphalt.
    if (rimScale > 0.001h)
    {
        half fresnel = pow(1.0h - ndv, prof.rimPower);
        half rimEdge = smoothstep(0.42h, 0.86h, fresnel);
        half upMask = lerp(saturate(nWS.y * 0.70h + 0.42h), saturate(nWS.y * 0.50h + 0.56h), trueNight);
        // In Day/Sunset, hug only the key-lit edge so shadowed sides stay cleanly matte; at Night, wrap gently around silhouette.
        half keyBias = lerp(smoothstep(-0.15h, 0.65h, ndotl), lerp(0.55h, 1.05h, saturate(ndotl * 0.5h + 0.5h)), trueNight);

        half3 dayRimCol = lerp(max(baseAmbient * 1.10h, half3(0.32h, 0.36h, 0.44h)), max(heroSun, half3(0.46h, 0.48h, 0.54h)), 0.65h);
        half3 nightRimCol = half3(0.44h, 0.62h, 0.94h);
        half3 envRimCol = lerp(dayRimCol, nightRimCol, trueNight);
        half3 rimTint = envRimCol * (0.24h + surf.albedo * 0.92h);

        half brightDamp = lerp(1.00h, 0.48h, saturate(albedoLuma * 1.30h));
        half intensity = lerp(0.16h, 0.36h, trueNight);
        half3 rimContrib = rimTint * (rimEdge * upMask * keyBias * rimScale * brightDamp * intensity);
        half rimCap = lerp(0.16h, 0.24h, trueNight);
        finalRgb += min(rimContrib, half3(rimCap, rimCap, rimCap * 1.12h));
    }

    finalRgb += surf.emission;

    if (corrupt > 0.001h)
    {
        // Heaven's Feel Angra Mainyu / Grail mud: charred obsidian body cracked by razor-thin glowing blood-crimson fissures.
        float3 vp = positionWS * 5.8 + float3(0.0, -_Time.y * 0.42, 0.0);
        float w1 = FbtCorruptNoise3(vp * 0.55 + float3(1.7, 3.1, 2.3));
        float w2 = FbtCorruptNoise3(vp * 0.55 + float3(7.4, -2.2, 5.1));
        float3 warped = vp + float3(w1 - 0.5, (w1 + w2 - 1.0) * 0.45, w2 - 0.5) * 1.55;
        float r1 = 1.0 - abs(FbtCorruptNoise3(warped) * 2.0 - 1.0);
        float r2 = 1.0 - abs(FbtCorruptNoise3(warped * 2.25 + float3(3.2, -1.7, 4.5)) * 2.0 - 1.0);
        // Tight high-exponent cracks so 80%+ of the body stays deep pitch-black obsidian!
        half veinSharp = (half)pow(saturate(r1), 24.0);
        half veinBranch = (half)pow(saturate(r2), 30.0) * 0.65h;
        half veinHalo = (half)pow(saturate(r1), 10.0) * 0.18h;
        half pulse = 0.78h + 0.22h * (half)sin(_Time.y * 3.4 - height01 * 5.0 + w1 * 4.0);
        half footMud = smoothstep(0.24h, 0.0h, height01);
        int profId = (int)round(surf.surfaceProfile);
        half faceScale = profId == 1 ? 0.35h : 1.0h;

        half veinMask = saturate((veinSharp + veinBranch + footMud * veinSharp * 0.65h) * faceScale);
        half haloMask = saturate(veinHalo * faceScale);

        // Deep pitch-black Grail mud creeping up boots/ankles.
        finalRgb *= lerp(1.0h, 0.30h, footMud * corrupt);
        // Pure deep blood-crimson veins (near-zero blue so it NEVER washes pink/magenta).
        half3 bloodHalo = half3(0.48h, 0.010h, 0.012h);
        half3 bloodCore = half3(1.95h, 0.040h, 0.028h);
        finalRgb += (bloodHalo * haloMask + bloodCore * veinMask) * (pulse * corrupt);

        if (profId == 5)
        {
            half eyeGlow = smoothstep(0.14h, 0.65h, rawAlbedoLuma);
            finalRgb = lerp(finalRgb, half3(0.025h, 0.006h, 0.008h) + half3(2.25h, 0.055h, 0.038h) * eyeGlow, corrupt);
        }

        // Razor-thin deep crimson edge rim so the obsidian silhouette pops cleanly on both dark asphalt and bright concrete.
        half cFresnel = pow(1.0h - ndv, 4.2h);
        half cRim = smoothstep(0.40h, 0.88h, cFresnel);
        half3 cRimCol = half3(1.28h, 0.032h, 0.042h);
        finalRgb += cRimCol * (cRim * 0.62h * corrupt);
    }

    if (severCuts > 0.001h || severVoid > 0.001h)
    {
        // Strip directional/ambient lighting color cast too so cut 9 is 100% pure neutral monochrome gray
        // even under warm sunset or blue night lighting.
        half litLuma = dot(finalRgb, half3(0.299h, 0.587h, 0.114h));
        half postGrayMix = lerp(severPixelDesat * 0.68h, 1.0h, severFullGray);
        half grayContrast = lerp(litLuma, saturate((litLuma - 0.03h) * 1.08h + 0.02h), severFullGray);
        finalRgb = lerp(finalRgb, grayContrast.xxx, postGrayMix);

        // Brief razor-thin severance flash on each color slice (cuts 1..8 subtle crimson-silver; cut 9 pure monochrome silver-white so zero tint leaks!).
        if (severFlash > 0.001h && severVoid < 0.5h)
        {
            half sRim = smoothstep(0.36h, 0.88h, pow(1.0h - ndv, 3.4h));
            half3 flashCol = lerp(half3(0.95h, 0.96h, 1.0h), half3(1.40h, 0.14h, 0.20h), severBandHit * 0.55h * (1.0h - severFullGray));
            finalRgb += flashCol * ((sRim * 0.46h + severBandHit * 0.16h * (1.0h - severFullGray)) * severFlash);
        }

        // Cut 10: total collapse into pure pitch-black void (instant death).
        if (severVoid > 0.001h)
        {
            half3 voidBody = half3(0.005h, 0.005h, 0.007h) + saturate(litLuma) * half3(0.016h, 0.016h, 0.020h);
            finalRgb = lerp(finalRgb, voidBody, severVoid);

            if (severFlash > 0.001h)
            {
                // Transient Kara no Kyoukai death-fracture seams flashing briefly across the pitch-black silhouette.
                float3 vp = positionWS * 6.2;
                float n1 = 1.0 - abs(FbtCorruptNoise3(vp) * 2.0 - 1.0);
                half crack = (half)pow(saturate(n1), 26.0);
                half vRim = smoothstep(0.45h, 0.92h, pow(1.0h - ndv, 4.0h));
                finalRgb += half3(1.85h, 0.10h, 0.14h) * (crack * 1.10h * severFlash * severVoid);
                finalRgb += half3(0.95h, 0.25h, 0.28h) * (vRim * 0.45h * severFlash * severVoid);
            }
        }
    }

    FbtApplyHeroDelusionFragment(positionWS, normalWS, viewDirWS, finalRgb);
    return finalRgb;
}

#endif
