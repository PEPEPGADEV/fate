#ifndef FBT_MAP_COMMON_INCLUDED
#define FBT_MAP_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// Convert Unity world meters (1 unit = 0.01 m, +Z North) to Godot Fuyuki meters (1 unit = 0.0254 m, -Z North).
static const float UNITY_TO_FUYUKI = 2.54;
float _MapNightShare;
float _FbtMapTime;
float _FbtMapTimeActive;

// Winter Fuyuki seasonal variant uniforms (zero in Classic Fuyuki -> zero cost).
// _FbtWinterAmount: 0 = Classic spring Fuyuki, 1 = Winter snowy Fuyuki
// _FbtWinterParams: x = windScroll, y = snowBrightnessScale, z = iceReflectScale, w = reserved
float _FbtWinterAmount;
float4 _FbtWinterParams;

// Strictly local-only Fuyuki madness uniforms (all zero when inactive -> zero cost for all other heroes).
// _FbtMadnessParams: x = derealization01, y = glassesOff01, z = bloodEclipse01, w = worldLinesPulse01
// _FbtMadnessHeroPos: xyz = local hero world pos (m), w = streetBlackout01
// _FbtMadnessLampPos: xyz = safe blackout streetlamp world pos (m), w = safe lamp radius (m)
float4 _FbtMadnessParams;
float4 _FbtMadnessHeroPos;
float4 _FbtMadnessLampPos;

// Angra Mainyu Phase 3 Fuyuki World-Devour uniforms (all zero when inactive -> zero cost).
// _FbtAngraDevourOrigin: xyz = Phase 3 eruption origin (m), w = expanding wave radius (m)
// _FbtAngraDevourParams: x = intensity01, y = devourClock, z = maxBuildingSinkMeters, w = pulse01
float4 _FbtAngraDevourOrigin;
float4 _FbtAngraDevourParams;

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

float FbtWinterHash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float FbtWinterValueNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = FbtWinterHash21(i);
    float b = FbtWinterHash21(i + float2(1.0, 0.0));
    float c = FbtWinterHash21(i + float2(0.0, 1.0));
    float d = FbtWinterHash21(i + float2(1.0, 1.0));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

float FbtWinterFbm(float2 p)
{
    float n = FbtWinterValueNoise(p) * 0.58;
    n += FbtWinterValueNoise(p * 2.13 + float2(13.7, 29.1)) * 0.28;
    n += FbtWinterValueNoise(p * 4.51 + float2(7.3, 19.9)) * 0.14;
    return n;
}

// Applies sculpted winter snow accumulation, cold facade toning, and cozy night-window warmth
// to building/prop/walkway materials operating in linear space.
// snowScale: 0 = emissive/no-snow, ~0.48 = walkable stone/stairs/bridges, 1.0 = buildings/roofs/props, >=1.5 = turf/lawn/foliage.
void FbtApplyWorldWinter(float3 posWS, float3 nWS, float snowScale, inout half3 albedo, inout half smoothness, inout half3 emission)
{
    float w = _FbtWinterAmount;
    if (w <= 0.001) return;

    float emMax = max(emission.r, max(emission.g, emission.b));
    // Warm up cozy lit windows & lanterns slightly against snowy winter twilight/night.
    if (emMax > 0.05)
    {
        half3 warmGlow = emission * half3(1.10h, 1.03h, 0.90h);
        emission = lerp(emission, warmGlow, (half)(w * 0.65));
    }

    if (snowScale <= 0.001) return;

    float2 wp = posWS.xz;
    float broad = FbtWinterFbm(wp * 0.11);
    float mid = FbtWinterFbm(wp * 0.42 + float2(4.1, 9.3));
    float grain = FbtWinterValueNoise(wp * 3.1 + posWS.y * 0.7);
    float drift = broad * 0.62 + mid * 0.38;

    // Linear-space winter snow palette: sunlit crisp snow crest vs cool glacial-blue shadow hollow.
    half3 snowHollow = half3(0.42h, 0.52h, 0.68h);
    half3 snowCrest = half3(0.65h, 0.73h, 0.84h);
    half3 snowCol = lerp(snowHollow, snowCrest, (half)saturate(broad * 0.55 + mid * 0.35 + grain * 0.16));

    // Delicate view-dependent ice-crystal micro-sparkle on sunlit/lit snow (subtle, matte-safe).
    float3 vDirW = normalize(_WorldSpaceCameraPos - posWS);
    float sparkCell = FbtWinterHash21(floor(wp * 9.5) + floor(vDirW.xz * 7.0));
    float sparkGlint = smoothstep(0.955, 0.995, sparkCell) * saturate(nWS.y) * (0.45 + 0.55 * (1.0 - _MapNightShare * 0.5));
    snowCol += half3(0.14h, 0.17h, 0.22h) * (half)sparkGlint;

    // Preserve iconic crimson Fuyuki arch bridge steel on vertical/angled faces while letting top girders collect snow.
    float vividRed = saturate((albedo.r - max(albedo.g, albedo.b) * 1.45) * 4.0);
    float emProtect = 1.0 - smoothstep(0.05, 0.22, emMax);

    // 1. Turf, lawns, sand, flowers, ivy, outskirts fields (snowScale >= 1.45): full deep winter snow blanket.
    if (snowScale >= 1.45)
    {
        float driftSculpt = smoothstep(0.18, 0.84, broad * 0.58 + mid * 0.30 + grain * 0.12);
        half3 fieldSnow = lerp(half3(0.45h, 0.55h, 0.70h), half3(0.68h, 0.76h, 0.87h), (half)driftSculpt);
        float cover = saturate(lerp(0.86, 0.98, smoothstep(0.16, 0.72, drift + nWS.y * 0.24))) * emProtect;
        half3 frozenEarth = half3(0.24h, 0.28h, 0.34h);
        albedo = lerp(albedo, lerp(frozenEarth, fieldSnow, (half)cover), (half)w);
        smoothness = lerp(smoothness, (half)(0.14 + 0.08 * grain), (half)(w * cover));
        return;
    }

    // 2. Subtle crisp winter cooling on exposed facades & stone + frosted evergreen shift on bright spring hedges.
    half lum = dot(albedo, half3(0.299h, 0.587h, 0.114h));
    float greenDom = saturate((albedo.g - max(albedo.r, albedo.b)) * 4.5);
    half3 winterHedge = half3(0.055h, 0.115h, 0.130h) * (half)(0.65 + 0.85 * lum);
    half3 cooled = lerp(albedo, lum * half3(0.86h, 0.92h, 1.04h), (half)(0.26 * (1.0 - vividRed * 0.88)));
    cooled *= half3(0.94h, 0.97h, 1.02h);
    cooled = lerp(cooled, winterHedge, (half)(greenDom * 0.82 * emProtect));
    albedo = lerp(albedo, cooled, (half)(w * (1.0 - vividRed * 0.80)));

    // 3. Upward-facing snow accumulation modulated by slope, height (thicker on rooftops), and organic drifts.
    float up = saturate(nWS.y);
    float snowAmt = 0.0;
    if (snowScale < 0.72)
    {
        // Walkable stone, stairs, bridge deck, sidewalks: patchy wind-swept snowdrifts preserving clear footing & contrast.
        float flatMask = smoothstep(0.42, 0.78, up);
        float patchMask = smoothstep(0.46, 0.80, drift + (grain - 0.5) * 0.12);
        // Slightly more snow along curbs/ledges and high parapets than center footpaths.
        float ledgeBoost = smoothstep(2.6, 5.2, posWS.y) * 0.20;
        snowAmt = flatMask * saturate(patchMask * snowScale * 1.06 + ledgeBoost) * emProtect;
    }
    else
    {
        // Buildings, rooftops, walls, cars, benches, monuments, railings: rich sculpted rooftop/ledge snowpack.
        float highRoof = smoothstep(2.2, 5.2, posWS.y);
        float flatRoof = smoothstep(0.76, 0.90, up) * highRoof;
        float slopeStart = lerp(0.44, 0.28, highRoof);
        float slopeEnd = lerp(0.76, 0.58, highRoof);
        float topMask = smoothstep(slopeStart, slopeEnd, up + (drift - 0.5) * 0.14);
        float thickness = lerp(0.74, 0.96, highRoof) * saturate(0.80 + 0.28 * drift);
        thickness = max(thickness, flatRoof * 0.94);
        // Red arch bridge: delicate snow trim on upper faces so iconic crimson steel stays vivid from gameplay & minimap.
        float redGate = lerp(1.0, smoothstep(0.62, 0.86, up) * 0.36, vividRed);
        snowAmt = topMask * saturate(thickness * snowScale) * redGate * emProtect;

        // Subtle wind-blown frost dusting near ground base & high eaves on vertical walls.
        if (up < 0.45 && emProtect > 0.5)
        {
            float baseFrost = (1.0 - smoothstep(0.0, 0.65, frac(posWS.y * 0.12) * 8.0)) * 0.12;
            float frostPatch = smoothstep(0.64, 0.90, drift) * (0.10 + baseFrost) * (1.0 - vividRed * 0.8);
            albedo = lerp(albedo, snowCol * 0.90h, (half)(w * frostPatch * 0.55));
        }
    }

    if (snowAmt > 0.001)
    {
        float m = w * saturate(snowAmt);
        albedo = lerp(albedo, snowCol, (half)m);
        smoothness = lerp(smoothness, (half)(0.16 + 0.12 * grain), (half)m);
    }
}

void FbtApplyBuildingMadnessWarp(inout float3 posWS)
{
    float mad = _FbtMadnessParams.x;
    if (mad <= 0.24) return;

    // Progressive Caligari / Tsukihime non-Euclidean architectural distortion:
    // ground stories & street-level bases (y <= 2.6 m) stay 100% locked so shopfronts, curbs, and collisions
    // never separate or desync, while upper towers visibly lean inward, shear at surreal angles, and breathe.
    // Strictly continuous smooth waves across posWS (shared by Building, Shopfront & Tinted) guarantee zero tears.
    float leanStrength = smoothstep(0.24, 0.94, mad);
    float upperH = smoothstep(2.6, 12.2, posWS.y);
    float spireH = smoothstep(5.5, 17.0, posWS.y);
    float2 toHero = _FbtMadnessHeroPos.xz - posWS.xz;
    float distXZ = length(toHero);
    float ringMask = smoothstep(2.4, 6.8, distXZ) * (1.0 - smoothstep(44.0, 74.0, distXZ));
    float mask = leanStrength * upperH * ringMask;
    if (mask <= 0.001) return;

    float t = FbtMapTime();
    float2 dir = toHero / max(distXZ, 0.001);
    float2 perp = float2(-dir.y, dir.x);
    float cantA = sin(posWS.x * 0.16 + posWS.z * 0.11 + t * 0.42);
    float cantB = cos(posWS.x * 0.12 - posWS.z * 0.17 - t * 0.35);
    float breath = sin(t * 0.68 + posWS.x * 0.14 - posWS.z * 0.15);
    float highMad = smoothstep(0.48, 0.98, mad);

    float inwardLean = (1.02 + 0.46 * highMad) + 0.34 * breath;
    float sideTwist = (0.64 + 0.42 * highMad) * cantA + 0.30 * cantB;
    posWS.xz += dir * (mask * inwardLean) + perp * (mask * sideTwist);
    posWS.xz += float2(cantB, -cantA) * (leanStrength * spireH * ringMask * (0.42 + 0.36 * highMad));
    posWS.y += mask * (0.24 + 0.40 * highMad) * (0.45 + 0.55 * sin(t * 0.82 + distXZ * 0.22 + cantA));
}

float FbtAngraDevourFactor(float3 posWS)
{
    float intensity = _FbtAngraDevourParams.x;
    if (intensity <= 0.001) return 0.0;
    float2 d = posWS.xz - _FbtAngraDevourOrigin.xz;
    float distM = length(d);
    float jitter = sin(posWS.x * 0.11 + posWS.z * 0.09) * 2.4 + cos(posWS.x * 0.07 - posWS.z * 0.13) * 1.8;
    return saturate((_FbtAngraDevourOrigin.w + jitter - distM) / 14.0) * intensity;
}

// Crushes, shudders, and drags Fuyuki buildings downward into boiling Grail mud during Angra Mainyu Phase 3.
// Gated on snowScale >= 0.72 so walkable stairs, bridges, curbs, and roads never deform or sink.
void FbtApplyBuildingAngraDevour(inout float3 posWS, float snowScale)
{
    if (_FbtAngraDevourParams.x <= 0.001 || snowScale < 0.72) return;
    float dev = FbtAngraDevourFactor(posWS);
    if (dev <= 0.001) return;

    float t = _FbtAngraDevourParams.y;
    float upperMask = smoothstep(0.85, 6.2, posWS.y);
    float roofMask = smoothstep(2.2, 9.0, posWS.y);
    float blockHash = frac(sin(dot(floor(posWS.xz * 0.16), float2(127.1, 311.7))) * 43758.5453);

    // Stage 1: violent seismic shudder + constricting lateral crush while tendrils wrap the facade
    float activeCrush = smoothstep(0.04, 0.35, dev) * (1.0 - smoothstep(0.78, 1.0, dev) * 0.45);
    float shudderX = sin(t * 24.0 + blockHash * 31.0 + posWS.y * 0.7) * 0.10 * activeCrush * upperMask;
    float shudderZ = cos(t * 21.0 + blockHash * 19.0 - posWS.y * 0.6) * 0.10 * activeCrush * upperMask;
    float squeezeX = sin(posWS.y * 0.55 + t * 2.1 + blockHash * 12.0) * 0.20 * dev * roofMask;
    float squeezeZ = cos(posWS.y * 0.48 - t * 1.9 + blockHash * 9.0) * 0.20 * dev * roofMask;

    // Stage 2: dragged steadily downward into the boiling obsidian mud (scaled smoothly by height so low houses never disappear!)
    float sinkT = smoothstep(0.24, 1.0, dev);
    sinkT = sinkT * sinkT * (3.0 - 2.0 * sinkT);
    float sinkM = sinkT * _FbtAngraDevourParams.z * upperMask;

    posWS.x += shudderX + squeezeX;
    posWS.z += shudderZ + squeezeZ;
    posWS.y -= sinkM;
}

void FbtApplyWorldAngraDevour(float3 posWS, float3 nWS, inout half3 albedo, inout half3 emission)
{
    float dev = FbtAngraDevourFactor(posWS);
    if (dev <= 0.001) return;

    float t = _FbtAngraDevourParams.y;
    float pulse = 0.72 + 0.28 * sin(t * 3.2 + posWS.x * 0.20 - posWS.z * 0.16);
    float nBroad = FbtWinterFbm(posWS.xz * 0.20 + float2(t * 0.03, -t * 0.02));
    float nFine = FbtWinterFbm(posWS.xz * 0.78 + float2(posWS.y * 0.30, -t * 0.14));

    bool isVertical = abs(nWS.y) < 0.52;
    bool isHighRoof = !isVertical && posWS.y > 2.35;
    // Detect green/dark foliage & hillside trees so distant forests darken cleanly into obsidian without crimson pixel noise.
    float greenDom = saturate((albedo.g - max(albedo.r, albedo.b)) * 4.0);
    float farFade = 1.0 - smoothstep(42.0, 95.0, length(posWS.xz - _FbtAngraDevourOrigin.xz));

    if (greenDom > 0.22)
    {
        half3 deadFoliage = half3(0.018h, 0.005h, 0.010h);
        albedo = lerp(albedo, deadFoliage, (half)(dev * 0.88));
        return;
    }

    if (isVertical || isHighRoof)
    {
        // Creeping obsidian Grail-mud tide climbing upward across every building facade & rooftop
        float climbH = dev * 22.0 + (nBroad - 0.5) * 4.2 + (nFine - 0.5) * 1.8;
        float relY = max(0.0, posWS.y);
        float consumed = smoothstep(climbH + 1.5, climbH - 0.8, relY) * smoothstep(0.02, 0.28, dev);
        float frontSeam = (1.0 - smoothstep(0.0, 1.05, abs(relY - climbH))) * smoothstep(0.05, 0.25, dev) * (1.0 - smoothstep(0.86, 1.0, dev) * 0.65) * farFade;

        // Sculpted glowing crimson arterial vein web across engulfed masonry (matches Greater Grail aesthetic!)
        float2 veinUV = isVertical
            ? float2((abs(nWS.x) > abs(nWS.z) ? posWS.z : posWS.x) * 0.42, posWS.y * 0.38 - t * 0.22)
            : posWS.xz * 0.36 - float2(t * 0.10, -t * 0.08);
        float vWaveA = abs(sin(veinUV.x * 3.1 + sin(veinUV.y * 2.5 + nFine * 2.6) * 1.35));
        float vWaveB = abs(sin(veinUV.y * 3.6 - cos(veinUV.x * 2.2 + nBroad * 2.4) * 1.25));
        float vein = saturate((1.0 - smoothstep(0.010, 0.070, vWaveA)) + (1.0 - smoothstep(0.010, 0.062, vWaveB)) * 0.58);
        float veinMask = vein * consumed * smoothstep(0.40, 0.82, nBroad + 0.12) * (0.35 + 0.65 * farFade);

        // Corrupt lit apartment windows -> dead pitch-black or ominous pulsing blood-crimson
        float emMax = max(emission.r, max(emission.g, emission.b));
        if (emMax > 0.03)
        {
            float3 wCell = floor(posWS * float3(0.85, 0.72, 0.85));
            float wHash = frac(sin(dot(wCell, float3(127.1, 311.7, 74.7))) * 43758.5453);
            half3 deadOrBlood = wHash > 0.68
                ? half3(1.65h, 0.024h, 0.048h) * (half)(max(emMax, 0.48) * pulse)
                : emission * 0.02h;
            emission = lerp(emission, deadOrBlood, (half)consumed);
        }

        // Deep glossy pitch-black obsidian Grail flesh + crisp crimson consumption edge + pulsing arterial veins
        half3 obsidianFlesh = half3(0.014h, 0.004h, 0.009h) * (half)(0.75 + 0.50 * nFine);
        albedo = lerp(albedo, obsidianFlesh, (half)(consumed * 0.88));
        emission += half3(1.25h, 0.020h, 0.036h) * (half)(veinMask * pulse * 0.72);
        emission += half3(1.95h, 0.038h, 0.058h) * (half)(frontSeam * (0.65 + 0.35 * nFine) * 0.85);
    }
    else
    {
        // Streets, plazas & walkable terrain: brooding dark obsidian wet asphalt + subtle pulsing cracks
        // (keeps heroes, AoE telegraphs, bridges, and river silhouettes crisp!)
        float puddle = smoothstep(0.44, 0.84, nBroad * 0.72 + nFine * 0.28) * dev;
        half3 darkTar = half3(0.018h, 0.006h, 0.012h);
        albedo = lerp(albedo, darkTar, (half)(puddle * 0.60 + dev * 0.22));

        float gWave = abs(sin(posWS.x * 0.50 + sin(posWS.z * 0.38 + t * 0.24) * 1.55));
        float gCrack = (1.0 - smoothstep(0.006, 0.038, gWave)) * smoothstep(0.60, 0.90, nBroad) * dev * farFade;
        emission += half3(0.95h, 0.015h, 0.028h) * (half)(gCrack * pulse * 0.24);
    }
}

float FbtWorldDeathLines(float3 posWS, float3 nWS, float strength)
{
    if (strength <= 0.005) return 0.0;
    float2 heroDelta = posWS.xz - _FbtMadnessHeroPos.xz;
    float dist = length(heroDelta);
    float radMask = 1.0 - smoothstep(4.5, 16.5, dist);
    if (radMask <= 0.001) return 0.0;

    float t = FbtMapTime();
    float2 uv = abs(nWS.y) > 0.55
        ? posWS.xz * 0.72
        : (abs(nWS.x) > abs(nWS.z) ? posWS.zy * 0.80 : posWS.xy * 0.80);
    // Sharp, jagged Tsukihime fracture warp (angular triangular folds instead of soft noodles).
    float f1 = abs(frac(uv.x * 0.65 + uv.y * 0.41 + t * 0.04) - 0.5) * 2.0 - 0.5;
    float f2 = abs(frac(uv.y * 0.73 - uv.x * 0.37 - t * 0.03) - 0.5) * 2.0 - 0.5;
    float j1 = sin(uv.y * 4.3 + uv.x * 2.1) * 0.14 + f1 * 0.42;
    float j2 = cos(uv.x * 4.7 - uv.y * 2.6) * 0.14 + f2 * 0.38;
    float d1 = abs(frac(uv.x * 0.46 + j1) - 0.5);
    float d2 = abs(frac(uv.y * 0.42 + j2 + uv.x * 0.28) - 0.5);
    float aa = max(fwidth(uv.x) + fwidth(uv.y), 0.003) * 0.28;
    float line1 = 1.0 - smoothstep(0.0042, 0.0042 + aa + 0.0065, d1);
    float line2 = 1.0 - smoothstep(0.0038, 0.0038 + aa + 0.0060, d2);
    float pocket = smoothstep(0.24, 0.72, sin(posWS.x * 0.35 + posWS.z * 0.29) * 0.5 + 0.5 + cos(posWS.y * 0.52 - posWS.x * 0.23) * 0.28);
    return saturate(max(line1, line2 * 0.88)) * pocket * radMask * strength;
}

void FbtApplyWorldMadness(float3 posWS, float3 nWS, inout half3 albedo, inout half3 emission)
{
    float dereal = _FbtMadnessParams.x;
    float glassesOff = _FbtMadnessParams.y;
    float eclipse = _FbtMadnessParams.z;
    float linesPulse = _FbtMadnessParams.w;
    float blackout = _FbtMadnessHeroPos.w;
    if (_FbtAngraDevourParams.x > 0.001)
        FbtApplyWorldAngraDevour(posWS, nWS, albedo, emission);
    if (dereal <= 0.001 && glassesOff <= 0.001 && eclipse <= 0.001 && linesPulse <= 0.001 && blackout <= 0.001)
        return;

    float t = FbtMapTime();
    float2 heroDelta = posWS.xz - _FbtMadnessHeroPos.xz;
    float heroDist = length(heroDelta);
    float emMax = max(emission.r, max(emission.g, emission.b));
    float madWorld = saturate(dereal + eclipse * 0.45);

    // 1. Corrupt apartment/shop window emissions ONLY on vertical facades (abs(nWS.y) < 0.35),
    //    never on horizontal rivers/water/roads! As Fuyuki turns nocturnal, ~44% of windows black out
    //    into an empty ghost city, ~32% buzz cold hospital-cyan, and ~24% glow ominous pulsing crimson.
    if (abs(nWS.y) < 0.35 && emMax > 0.03 && madWorld > 0.10)
    {
        float winMix = smoothstep(0.10, 0.56, madWorld);
        float3 winCell = floor(posWS * float3(0.88, 0.74, 0.88));
        float winHash = frac(sin(dot(winCell, float3(127.1, 311.7, 74.7))) * 43758.5453);
        float winFlick = 0.68 + 0.32 * sin(t * (3.4 + winHash * 9.5) + winHash * 40.0);
        float redThreshold = lerp(0.82, 0.64, smoothstep(0.24, 0.86, madWorld));
        half3 corruptedEm;
        if (winHash < lerp(0.36, 0.50, madWorld))
        {
            // Dead blacked-out apartment window
            corruptedEm = emission * 0.04h;
        }
        else if (winHash >= redThreshold)
        {
            // Ominous pulsing crimson watch behind an isolated night window
            float pulse = 0.60 + 0.40 * sin(t * (1.8 + winHash * 3.1) + winHash * 19.0);
            half mag = max((half)emMax, 0.56h);
            corruptedEm = half3(1.88h, 0.032h, 0.088h) * (mag * (half)(0.78 + 0.46 * pulse));
        }
        else
        {
            // Cold spectral moonlight / fluorescent hospital cyan window
            corruptedEm = half3(0.38h, 0.66h, 1.05h) * (half)(max(emMax, 0.24) * 0.72 * winFlick);
        }
        emission = lerp(emission, corruptedEm, (half)winMix);
    }

    // 2. Glasses-ON Distorted Nocturnal Fuyuki material shift:
    //    harmonizes with real MapSky nocturnal lighting (never muddying shadows!), preserving luminous
    //    crimson reds AND cold nocturnal cyan accents while staining facades & distant plazas with damp ink.
    if (dereal > 0.01 && glassesOff < 0.5)
    {
        half lum = dot(albedo, half3(0.299h, 0.587h, 0.114h));
        float redDom = saturate((albedo.r - max(albedo.g, albedo.b)) * 3.0);
        float redPreserve = redDom * smoothstep(0.14, 0.56, dereal);
        float highMad = smoothstep(0.45, 0.96, dereal);

        // Drain warm daytime pastels into crisp moonlit indigo-slate (preserving vivid reds like Fuyuki bridge!).
        half3 moonSlate = lum * lerp(half3(0.70h, 0.78h, 0.94h), half3(0.64h, 0.68h, 0.88h), (half)highMad);
        albedo = lerp(albedo, moonSlate, (half)(dereal * 0.70 * (1.0 - redPreserve * 0.92)));
        albedo = lerp(albedo, half3(albedo.r * 1.24h, albedo.g * 0.34h, albedo.b * 0.44h), (half)(redPreserve * 0.80));

        // Large-scale world-space dampness & ink/blood stains (2-6 m organic features visible from 56 deg).
        float stainWarp = sin(posWS.x * 0.28 + cos(posWS.z * 0.24) * 1.5) * cos(posWS.z * 0.31 - sin(posWS.x * 0.21) * 1.3);
        float stainField = 0.5 + 0.5 * sin(posWS.x * 0.44 + posWS.z * 0.36 + stainWarp * 2.1);
        float darkBlotch = smoothstep(0.66, 0.93, stainField);

        if (abs(nWS.y) < 0.48)
        {
            // Vertical walls & facades: dark rain-ink streaks dripping from twisted rooflines + subtle crimson-violet moon rim.
            float streak = 0.5 + 0.5 * sin(posWS.x * 1.8 + posWS.z * 2.0 + sin(posWS.y * 0.52) * 1.5);
            float drip = smoothstep(0.58, 0.90, streak) * saturate(0.35 + 0.65 * smoothstep(0.5, 6.5, posWS.y));
            float wallRot = saturate(drip * 0.68 + darkBlotch * 0.38) * smoothstep(0.16, 0.78, dereal);
            half3 grimeCol = lerp(half3(0.055h, 0.068h, 0.105h), half3(0.15h, 0.018h, 0.042h), (half)highMad);
            albedo = lerp(albedo, grimeCol, (half)(wallRot * 0.60));

            // Faint uncanny blood-moon architectural edge glow along tall distorted upper walls (> 4 m) at high madness.
            if (highMad > 0.05 && posWS.y > 3.2)
            {
                float upperEdge = smoothstep(3.2, 11.0, posWS.y) * smoothstep(0.50, 0.92, streak);
                float breathe = 0.75 + 0.25 * sin(t * 1.3 + posWS.x * 0.19 - posWS.z * 0.17);
                emission += half3(0.14h, 0.012h, 0.045h) * (half)(upperEdge * highMad * breathe * 0.45);
            }
        }
        else
        {
            // Streets, rooftops & plazas: wet obsidian shadows + scattered dark-blood smears outside 2.8 m hero footing.
            float outsideFoot = smoothstep(2.6, 5.8, heroDist);
            float smearAmt = darkBlotch * smoothstep(0.26, 0.80, dereal) * outsideFoot;
            half3 streetStain = lerp(half3(0.045h, 0.054h, 0.082h), half3(0.16h, 0.014h, 0.030h), (half)highMad);
            albedo = lerp(albedo, streetStain, (half)(smearAmt * 0.52));

            // Subtle creeping fracture veins along distant rooftops/pavements at peak madness (75+).
            if (highMad > 0.12 && outsideFoot > 0.15)
            {
                float vWave = sin(posWS.x * 0.85 + sin(posWS.z * 0.55 + t * 0.35) * 1.6);
                float vCrack = 1.0 - smoothstep(0.0, 0.08, abs(vWave));
                float vPocket = smoothstep(0.55, 0.88, stainField);
                emission += half3(0.22h, 0.008h, 0.028h) * (half)(vCrack * vPocket * highMad * outsideFoot * 0.42);
            }
        }
    }

    // 3. Glasses-OFF spectral base cooling (MysticEyes.shader renders the unified high-res 3D Death Lines & Points of Death
    //    without conflicting double-lines); keep brief world-space fracture flashes exclusively for 85+ glasses-ON crack breakthroughs.
    if (glassesOff > 0.01)
    {
        half lum = dot(albedo, half3(0.299h, 0.587h, 0.114h));
        albedo = lerp(albedo, lum * half3(0.70h, 0.76h, 0.90h), (half)(glassesOff * 0.38));
    }
    else if (linesPulse > 0.01)
    {
        float lines = FbtWorldDeathLines(posWS, nWS, linesPulse * 0.92);
        albedo *= (half)lerp(1.0, 0.22, lines);
        emission += half3(1.18h, 0.015h, 0.044h) * (half)lines;
    }

    // 4. StreetBlackout: plunges the block into heavy darkness except one lonely golden streetlamp sanctuary pool.
    if (blackout > 0.005)
    {
        float safeR = max(_FbtMadnessLampPos.w, 1.8);
        float lampDist = length(posWS.xz - _FbtMadnessLampPos.xz);
        float inPool = 1.0 - smoothstep(safeR * 0.72, safeR * 2.15, lampDist);
        float darkAmt = blackout * (1.0 - inPool);
        albedo *= (half)lerp(1.0, 0.12, darkAmt);
        emission *= (half)lerp(1.0, 0.08, darkAmt);
        float poolGlow = blackout * inPool;
        albedo *= (half)lerp(1.0, 1.28, poolGlow);
        emission += half3(0.26h, 0.18h, 0.075h) * (half)(poolGlow * smoothstep(0.30, 0.90, nWS.y));
    }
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
    FbtApplyWorldMadness(positionWS, (float3)nWS, albedo, emission);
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
    FbtApplyWorldMadness(posWS, (float3)nWS, albedo, emission);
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
