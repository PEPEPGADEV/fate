Shader "Fbt/MysticEyes"
{
    Properties
    {
        [HideInInspector] _MysticEyesVoronoiTex ("Voronoi LUT", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        // Pass 0: Mystic Eyes of Death Perception (Tsukihime) — projects organic 3D world-space
        // crimson Lines of Death & Points of Death onto every surface (ground, walls, buildings,
        // props, units) via scene depth, with subtle atmospheric cooling and escalating eye-strain vignette.
        Pass
        {
            Name "MysticEyesComposite"
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment FragMysticEyes
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            TEXTURE2D(_MysticEyesVoronoiTex);
            SAMPLER(sampler_MysticEyesVoronoiTex);
            TEXTURE2D(_FbtFowTex);
            SAMPLER(sampler_FbtFowTex);
            float4 _FbtFowBounds;
            float4 _FbtFowTexelSize;
            float _FbtFowEnabled;

            float4 _MysticEyesParams; // x = intensity (0..1), y = strain (0..1), z = phase, w = aspect
            float4 _MysticEyesFocus;  // xyz = caster world pos, w = vision radius meters
            float4 _MysticEyesTexel;  // x = 1/w, y = 1/h, z = combinedSchizoEyes (0..1), w = 0
            float4 _MysticEyesPulse;  // x = pulse (0..1), y = shockProgress (0..1), z = mirrorChroma (0..1), w = mansionEventActive (0/1)
            float4 _MysticEyesSchizo; // x = derealization (0..1), y = lensCrack (0..1), z = anemia (0..1), w = bloodEclipse (0..1)

            float4 _VoidVeilParams;   // x = active (0/1), y = reveal (0..1), z = waveRadiusM, w = wavePulse (0..1)
            float4 _VoidVeilFocus;    // xyz = hero world pos, w = horizonRadiusM
            float4 _VoidVeilExit;     // xyz = exit world pos, w = phase
            float4 _VoidVeilTexel;    // x = 1/w, y = 1/h, z = escapeLift (0..1), w = baseHorizonRadiusM (500 u without Eyes)

            static const float kInvVoronoiPeriod = 1.0 / 6.0;

            float SampleEyesFow(float3 posWS)
            {
                if (_FbtFowEnabled < 0.5) return 1.0;
                float2 fowUV = saturate((posWS.xz * 100.0 - _FbtFowBounds.xy) * _FbtFowBounds.zw);
                float2 d = _FbtFowTexelSize.xy * 0.85;
                float vis = SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, fowUV, 0).r * 4.0
                    + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2( d.x,  d.y)), 0).r
                    + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2(-d.x,  d.y)), 0).r
                    + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2( d.x, -d.y)), 0).r
                    + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2(-d.x, -d.y)), 0).r;
                vis *= 0.125;
                return smoothstep(0.08, 0.56, vis);
            }

            float ComputeVoidMansionHorizon(float3 posWS, out float dist3D, out float waveCrest, out float exitAura)
            {
                float reveal = saturate(_VoidVeilParams.y);
                float waveR = _VoidVeilParams.z;
                float wavePulse = saturate(_VoidVeilParams.w);
                float horizonR = max(_VoidVeilFocus.w, 2.4);
                float phase = _VoidVeilExit.w;
                float escapeLift = saturate(_VoidVeilTexel.z);

                float3 rel = posWS - _VoidVeilFocus.xyz;
                dist3D = length(float3(rel.x, rel.y * 0.48, rel.z));

                float mistWarp = 1.55 * sin(posWS.x * 0.27 + phase * 0.42) * cos(posWS.z * 0.24 - phase * 0.36)
                    + 0.68 * sin((posWS.x - posWS.z) * 0.48 + phase * 0.58);

                float effHorizon = horizonR + escapeLift * 14.0;
                float radialVis = 1.0 - smoothstep(effHorizon * 0.28, effHorizon, dist3D + mistWarp);
                float waveMask = 1.0 - smoothstep(waveR - 1.6, waveR + 0.35, dist3D);
                waveCrest = (1.0 - smoothstep(0.0, 1.35, abs(dist3D - waveR))) * wavePulse * reveal;

                float distExit = length(posWS - _VoidVeilExit.xyz);
                exitAura = (1.0 - smoothstep(1.0, 6.2, distExit)) * reveal * waveMask;

                return saturate(max(radialVis, exitAura * 0.58)) * reveal * waveMask;
            }

            // Warps a 2D world coordinate into organic calligraphic Tsukihime fracture space (returns Voronoi cell-space coords).
            // Slight anisotropic shear breaks monotonous uniform honeycomb symmetry into sweeping, razor-like diagonal fissures.
            float2 WarpDeathCell(float2 p, float phase)
            {
                float2 q = float2(p.x * 1.18 + p.y * 0.34, p.y * 0.84 - p.x * 0.22);
                q += 0.34 * float2(
                    sin(q.y * 1.24 + 0.7) + 0.48 * cos(q.x * 1.92 - 1.2),
                    cos(q.x * 1.36 - 0.5) + 0.44 * sin(q.y * 1.88 + 1.4));
                q += 0.085 * float2(
                    sin(q.y * 3.5 + phase * 0.40),
                    cos(q.x * 3.2 - phase * 0.34));
                return q;
            }

            float3 SampleVoronoiCrack2D(float2 p, float phase)
            {
                return SAMPLE_TEXTURE2D_LOD(_MysticEyesVoronoiTex, sampler_MysticEyesVoronoiTex, WarpDeathCell(p, phase) * kInvVoronoiPeriod, 0.0).rgb;
            }

            // Analytical cusp-free triplanar Lines of Death & Points of Death (Tsukihime Remake / Kara no Kyoukai):
            // uses smooth coordinate derivative fwidth(cellCoord) rather than cusped fwidth(sdf), yielding 100% unbroken,
            // razor-sharp anti-aliased glowing cracks & pinpoint Points of Death with zero dotted dashes or blurry blobs!
            void SampleTriplanarDeathLines(float3 posWS, float3 blend, float scale, float pxWidth, float phase, float sparsity,
                out float bedMask, out float glowMask, out float lineMask, out float coreMask, out float pointBedMask, out float pointCoreMask)
            {
                float2 cX = WarpDeathCell(posWS.yz * scale + float2(3.1, 7.4), phase);
                float2 cY = WarpDeathCell(posWS.xz * scale, phase);
                float2 cZ = WarpDeathCell(posWS.xy * scale + float2(11.7, 2.3), phase);

                // Smooth linear coordinate derivative (never cancels at Voronoi V-cusps!) gives exact Voronoi-units per pixel.
                float rateX = max(length(fwidth(cX)), 0.0025);
                float rateY = max(length(fwidth(cY)), 0.0025);
                float rateZ = max(length(fwidth(cZ)), 0.0025);

                float3 v = 0.0;
                float cellPerPx = 0.0;
                [branch] if (blend.x > 0.0)
                {
                    v += SAMPLE_TEXTURE2D_LOD(_MysticEyesVoronoiTex, sampler_MysticEyesVoronoiTex, cX * kInvVoronoiPeriod, 0.0).rgb * blend.x;
                    cellPerPx += rateX * blend.x;
                }
                [branch] if (blend.y > 0.0)
                {
                    v += SAMPLE_TEXTURE2D_LOD(_MysticEyesVoronoiTex, sampler_MysticEyesVoronoiTex, cY * kInvVoronoiPeriod, 0.0).rgb * blend.y;
                    cellPerPx += rateY * blend.y;
                }
                [branch] if (blend.z > 0.0)
                {
                    v += SAMPLE_TEXTURE2D_LOD(_MysticEyesVoronoiTex, sampler_MysticEyesVoronoiTex, cZ * kInvVoronoiPeriod, 0.0).rgb * blend.z;
                    cellPerPx += rateZ * blend.z;
                }

                // Fade gracefully if a surface becomes too distant/sub-pixel so far horizon never shimmers.
                float nyquistFade = 1.0 - smoothstep(0.11, 0.24, cellPerPx);
                cellPerPx = max(cellPerPx, 0.0030);

                // Voronoi edge = F2 - F1 has gradient ~sqrt(2) across bisectors; junc = F3 - F1 has gradient ~1.25.
                float edgePx = v.x / (cellPerPx * 1.42);
                float juncPx = v.y / (cellPerPx * 1.25);
                float cellId = v.z;

                // Calligraphic organic pacing with strong primary-vs-secondary hierarchy (Tsukihime Remake):
                // bold primary fracture arteries command focus while delicate capillary seams taper into negative space.
                float macroField = 0.5 + 0.5 * sin(posWS.x * 0.22 + cos(posWS.z * 0.20) * 1.85 + posWS.y * 0.38);
                float seamVar = 0.50 + 0.50 * sin(posWS.x * 0.56 - posWS.z * 0.50 + posWS.y * 0.78 + cellId * 12.56);
                float arteryBias = smoothstep(0.45, 0.85, frac(cellId * 7.31));
                float seamGate = smoothstep(lerp(0.10, 0.32, sparsity), lerp(0.52, 0.72, sparsity), seamVar * 0.62 + macroField * 0.38) * nyquistFade;

                // Natural calligraphy stroke taper: razor-fine surgical cuts with restrained flare near Points of Death.
                float juncFlare = 1.0 - smoothstep(1.2, 6.2, juncPx);
                float taper = lerp(0.68, 1.14, arteryBias * 0.50 + seamVar * 0.50)
                    * (0.90 + 0.10 * sin(posWS.x * 1.0 - posWS.z * 0.85 + phase * 1.9 + cellId * 6.28) + 0.14 * juncFlare);
                float wPx = pxWidth * taper;

                // Multi-layer Ufotable/Tsukihime stroke:
                // 1) Razor velvet-ink shadow bed -> 2) Soft ruby optical halo -> 3) Surgical crimson cut -> 4) Hot rose-white spine!
                bedMask = (1.0 - smoothstep(wPx * 0.62, wPx * 1.85, edgePx)) * seamGate;
                glowMask = (1.0 - smoothstep(wPx * 0.28, wPx * 2.85, edgePx)) * seamGate;
                lineMask = (1.0 - smoothstep(wPx * 0.14, wPx * 0.92, edgePx)) * seamGate;
                coreMask = (1.0 - smoothstep(0.0, wPx * 0.36, edgePx)) * seamGate * (0.55 + 0.45 * arteryBias);

                // Pinpoint Tsukihime "Point of Death" at triple junctions (crisp obsidian void pupil + surgical crimson-white star <= 4.5 px!).
                float ptGate = smoothstep(0.28, 0.72, seamVar + arteryBias * 0.22) * seamGate;
                pointBedMask = (1.0 - smoothstep(1.8, 4.2, juncPx)) * ptGate;
                pointCoreMask = (1.0 - smoothstep(0.0, 1.85, juncPx)) * ptGate;
            }

            half4 FragMysticEyes(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 src = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

                float intensity = saturate(_MysticEyesParams.x);
                float pulseBoost = saturate(_MysticEyesPulse.x);
                float shockProg = saturate(_MysticEyesPulse.y);
                bool hasShockWave = pulseBoost > 0.001 && shockProg > 0.001;
                float mirrorChroma = saturate(_MysticEyesPulse.z);
                float dereal = saturate(_MysticEyesSchizo.x);
                float lensCrack = saturate(_MysticEyesSchizo.y);
                float anemia = saturate(_MysticEyesSchizo.z);
                float eclipse = saturate(_MysticEyesSchizo.w);
                if (intensity <= 0.001 && !hasShockWave && mirrorChroma <= 0.001 && dereal <= 0.001 && lensCrack <= 0.001 && anemia <= 0.001 && eclipse <= 0.001)
                    return src;

                float strain = saturate(_MysticEyesParams.y);
                float phase = _MysticEyesParams.z;
                float aspect = max(_MysticEyesParams.w, 0.25);
                float combinedSchizo = saturate(_MysticEyesTexel.z);

                float2 centered = (uv - 0.5) * float2(aspect, 1.0);
                float radial = length(centered);
                bool inVoidVeil = _VoidVeilParams.x > 0.5;

                // Progressive non-Euclidean peripheral reality ripple on Fuyuki (60+ -> 99 stacks, never during Void Trial):
                // keeps center combat crystal-sharp while outer street geometry subtly swims & breathes like a lucid nightmare.
                float2 sampleUv = uv;
                float ellRadial = length(uv - 0.5);
                [branch] if (!inVoidVeil && dereal > 0.28)
                {
                    float dreamStr = smoothstep(0.28, 0.98, dereal);
                    float periphDream = smoothstep(0.22, 0.72, ellRadial) * dreamStr;
                    if (periphDream > 0.002)
                    {
                        float2 dirRad = radial > 0.001 ? (uv - 0.5) / radial : float2(1.0, 0.0);
                        float2 ripple = float2(
                            sin(centered.y * 7.8 + phase * 1.15) + 0.45 * cos(centered.x * 11.5 - phase * 0.82),
                            cos(centered.x * 7.2 - phase * 0.96) + 0.45 * sin(centered.y * 10.8 + phase * 0.74));
                        float breathePull = sin(phase * 1.35 + radial * 5.2) * 0.42;
                        sampleUv = saturate(sampleUv + (ripple * 0.0036 + dirRad * (0.0024 * breathePull)) * periphDream * (0.45 + 0.55 * dreamStr));
                    }
                }
                [branch] if (!inVoidVeil && mirrorChroma > 0.16 && dereal > 0.45)
                {
                    float band = floor(uv.y * 18.0);
                    float bandHash = frac(sin(band * 91.7 + floor(phase * 14.0) * 17.3) * 43758.5453);
                    float tearActive = step(0.84, bandHash) * smoothstep(0.16, 0.55, mirrorChroma);
                    sampleUv.x = saturate(sampleUv.x + (bandHash - 0.92) * 0.16 * tearActive);
                }

                // Aoko's spectacles optical refraction STRICTLY around the 4 outer screen corners (ellRadial > 0.50 in Void
                // keeps center, top, and bottom completely clean while cracking only the 4 extreme lens corners!).
                bool inVoidGlasses = inVoidVeil && intensity < 0.15;
                float3 preCrackA = float3(1.0, 1.0, 0.0);
                float preCrackEdge = 0.0;
                [branch] if (lensCrack > 0.001 && (!inVoidVeil || inVoidGlasses))
                {
                    preCrackEdge = inVoidGlasses
                        ? smoothstep(0.50, 0.69, ellRadial) * lensCrack
                        : smoothstep(0.41, 0.62, ellRadial) * lensCrack;
                    if (preCrackEdge > 0.005)
                    {
                        preCrackA = SampleVoronoiCrack2D(centered * 3.2 + float2(1.4, -0.9), phase * 0.03);
                        float shardAng = preCrackA.z * 6.28318;
                        float2 shardShift = float2(cos(shardAng), sin(shardAng)) * ((inVoidGlasses ? 0.0032 : 0.0042) * preCrackEdge);
                        sampleUv = saturate(sampleUv + shardShift);
                    }
                }

                // Subtle ocular chromatic split at screen periphery, plus vivid violet-crimson aberration during MirrorControls.
                float eyeChroma = ((0.0014 + strain * 0.0032) * intensity + pulseBoost * 0.0046 * max(intensity, hasShockWave ? pulseBoost : 0.0)) * smoothstep(0.18, 0.95, radial);
                float madPeriphChroma = (!inVoidVeil || inVoidGlasses)
                    ? dereal * ((inVoidGlasses ? 0.0012 : 0.0010) + (inVoidGlasses ? 0.0024 : 0.0028) * smoothstep(0.32, 0.94, radial))
                    : 0.0;
                float anemiaChroma = anemia * (0.0025 + 0.0055 * smoothstep(0.18, 0.85, radial));
                float mirrorEdge = smoothstep(0.06, 0.92, radial);
                float mirrorWave = 1.0 + 0.22 * sin(uv.y * 28.0 + phase * 11.0);
                float mirrorShift = mirrorChroma * (0.0045 + 0.0115 * mirrorEdge) * mirrorWave;
                float chromaAmt = eyeChroma + madPeriphChroma + anemiaChroma + mirrorShift;
                float3 col = (sampleUv.x != uv.x || sampleUv.y != uv.y)
                    ? SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, sampleUv).rgb
                    : src.rgb;
                [branch] if (chromaAmt > 0.0002)
                {
                    float2 dir = radial > 0.001 ? (uv - 0.5) / radial : float2(1.0, 0.0);
                    float2 mirrorHoriz = float2(1.0, 0.18 * sin(phase * 6.5)) * (mirrorShift * 0.65);
                    float2 rUv = saturate(sampleUv + dir * chromaAmt + mirrorHoriz);
                    float2 bUv = saturate(sampleUv - dir * chromaAmt - mirrorHoriz);
                    float rSplit = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, rUv).r;
                    float bSplit = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, bUv).b;
                    col = float3(rSplit, col.g, bSplit);
                    [branch] if (mirrorChroma > 0.001)
                    {
                        float prismEdge = saturate((0.18 + 0.82 * mirrorEdge) * mirrorChroma);
                        float3 violetCrimson = lerp(float3(0.58, 0.08, 0.82), float3(0.92, 0.10, 0.36), 0.5 + 0.5 * sin(phase * 5.2 + centered.x * 2.2));
                        col = lerp(col, col * lerp(float3(1.0, 1.0, 1.0), violetCrimson * 1.35, 0.42), prismEdge * 0.55);
                        col += violetCrimson * (pow(mirrorEdge, 2.2) * mirrorChroma * 0.18);
                    }
                }

                // Anemia ocular double-vision ghosting at the screen periphery (center stays crisp so player can move or press D).
                [branch] if (anemia > 0.001)
                {
                    float anEdge = smoothstep(0.16, 0.82, radial) * anemia;
                    float2 sw = float2(sin(phase * 3.1), cos(phase * 2.6)) * (0.0065 * anEdge);
                    float3 g1 = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, saturate(uv + sw)).rgb;
                    float3 g2 = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, saturate(uv - sw * 0.85)).rgb;
                    col = lerp(col, (col + g1 + g2) * 0.3333, anEdge * 0.58);
                }

                float rawDepth = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    bool isSky = rawDepth <= 0.0001;
                #else
                    bool isSky = rawDepth >= 0.9999;
                #endif

                float luma = dot(col, float3(0.299, 0.587, 0.114));

                // Glasses-ON Distorted Nocturnal Fuyuki grading (Tsukihime Remake / Kara no Kyoukai midnight noir):
                // deepens shadows into crisp midnight indigo-black while selectively preserving BOTH predatory ruby reds
                // (blood, bridge, crimson streetlamps, watching windows) AND spectral cold-cyan night lamps!
                [branch] if (dereal > 0.001 && !inVoidVeil)
                {
                    float glassesShare = max(saturate(1.0 - intensity * 1.35), combinedSchizo * 0.85);
                    if (glassesShare > 0.01)
                    {
                        float redDom = saturate((col.r - max(col.g, col.b) * 1.08) * 3.2);
                        float cyanDom = saturate((col.b - col.r * 0.88) * 2.4) * smoothstep(0.12, 0.48, luma);
                        float redKeep = redDom * smoothstep(0.12, 0.54, dereal);
                        float cyanKeep = cyanDom * smoothstep(0.18, 0.62, dereal);
                        float accentProtect = saturate(redKeep * 0.95 + cyanKeep * 0.72);
                        float desatAmt = lerp(0.32, 0.76, dereal) * (1.0 - accentProtect) * glassesShare;
                        float highMad = smoothstep(0.45, 0.95, dereal);
                        // Velvety midnight-indigo shadows lifting into crisp moonlit silver highlights (never muddy flat grey!).
                        float hiMask = smoothstep(0.34, 0.88, luma);
                        float3 lunarNoir = lerp(
                            float3(luma * 0.52, luma * 0.64, luma * 0.96),
                            float3(luma * 0.90, luma * 0.96, luma * 1.08),
                            hiMask);
                        float3 abyssalNoir = lerp(
                            float3(luma * 0.54, luma * 0.46, luma * 0.82),
                            float3(luma * 0.94, luma * 0.88, luma * 1.02),
                            hiMask);
                        float3 nightGrade = lerp(lunarNoir, abyssalNoir, highMad);
                        col = lerp(col, nightGrade, desatAmt);
                        // Selective nocturnal accent pop: restrained crimson headroom so red streetlamps never clip into neon pink!
                        float redHeadroom = 1.0 - smoothstep(0.42, 0.88, col.r);
                        col += float3(0.14, -0.012, 0.008) * (redKeep * redHeadroom * dereal * glassesShare * 0.72);
                        col += float3(-0.008, 0.045, 0.13) * (cyanKeep * dereal * glassesShare * 0.52);
                        // Clean cinematic midnight S-curve preserving readable dark streets and bright hero/VFX clarity.
                        float contrastAmt = (0.16 + 0.18 * dereal) * glassesShare * (1.0 - combinedSchizo * 0.60);
                        col = lerp(col, saturate((col - 0.34) * (1.14 + 0.14 * dereal) + 0.34), contrastAmt);
                    }
                }

                // Tsukihime Remake spectral world grading when Mystic Eyes are active:
                // dramatic nocturnal midnight-indigo monochrome on Fuyuki; in Round 10 Mansion Event (already nocturnal via
                // MapSky + Pass 2), preserve full floor/wall readability with a clean cool silver-indigo wash (no black crush!).
                bool inMansionEvent = _MysticEyesPulse.w > 0.5 && !inVoidVeil;
                [branch] if (intensity > 0.001 && !inVoidVeil)
                {
                    if (inMansionEvent)
                    {
                        float3 moonEyes = float3(luma * 0.90, luma * 0.96, luma * 1.14);
                        // Preserve warm orange-gold flames, candlelights, flares & safe-zone arrow untouched!
                        float warmFlameKeep = saturate((col.r - col.b) * 1.65);
                        col = lerp(col, moonEyes, 0.36 * intensity * (1.0 - warmFlameKeep * 0.88));
                    }
                    else
                    {
                        float highlightKeep = smoothstep(0.46, 0.90, luma);
                        float3 silverIndigo = lerp(
                            float3(luma * 0.40, luma * 0.48, luma * 0.72),
                            float3(luma * 0.84, luma * 0.90, luma * 1.02),
                            highlightKeep);
                        float desatStrength = saturate((0.70 + 0.14 * strain + 0.10 * dereal) * intensity)
                            * lerp(1.0, 0.56, combinedSchizo * dereal);
                        col = lerp(col, silverIndigo, desatStrength);
                        float contrastLift = 1.18 + 0.16 * intensity + 0.08 * dereal;
                        col = lerp(col, saturate((col - 0.39) * contrastLift + 0.39), 0.44 * intensity * (1.0 - combinedSchizo * 0.65));
                    }
                }

                // Shared world-space reconstruction when any depth-driven effect (Eyes, activation wavefront, derealization haze/leaks, or Blood Eclipse) is active.
                [branch] if (!isSky && (intensity > 0.001 || hasShockWave || (dereal > 0.05 && !inVoidVeil && !inMansionEvent) || (eclipse > 0.001 && !inVoidVeil && !inMansionEvent)))
                {
                    float3 posWS = ComputeWorldSpacePosition(uv, rawDepth, UNITY_MATRIX_I_VP);
                    float camDist = length(posWS - _WorldSpaceCameraPos);
                    float focusDist = length(posWS.xz - _MysticEyesFocus.xz);

                    // Nocturnal swirling street mist & distant dread haze (keeps hero's 7 m combat zone crisp while
                    // creeping midnight indigo/crimson mist curls through outer alleys, bridge approaches, and river).
                    [branch] if (dereal > 0.05 && !inVoidVeil && !inMansionEvent)
                    {
                        float glassesFade = max(saturate(1.0 - intensity * 0.82), combinedSchizo * 0.92);
                        float highMad = smoothstep(0.48, 0.96, dereal);
                        float farHaze = smoothstep(15.0, 52.0, camDist) * dereal * glassesFade;
                        float3 hazeCol = lerp(float3(0.036, 0.052, 0.105), float3(0.058, 0.020, 0.056), highMad);
                        col = lerp(col, hazeCol, farHaze * 0.44);

                        if (dereal > 0.30)
                        {
                            float mistStr = smoothstep(0.30, 0.95, dereal) * glassesFade;
                            float lowBand = 1.0 - smoothstep(-0.6, 4.6, posWS.y - _MysticEyesFocus.y);
                            float outerStreet = smoothstep(7.0, 21.0, focusDist);
                            float swirlA = sin(posWS.x * 0.21 + phase * 0.34 + cos(posWS.z * 0.17 - phase * 0.22) * 1.4);
                            float swirlB = cos(posWS.z * 0.24 - phase * 0.28 + sin(posWS.x * 0.19 + phase * 0.20) * 1.2);
                            float wisp = smoothstep(-0.25, 0.88, swirlA * 0.55 + swirlB * 0.45);
                            float mistAmt = lowBand * outerStreet * wisp * mistStr * 0.34;
                            float3 mistCol = lerp(float3(0.052, 0.078, 0.145), float3(0.115, 0.028, 0.072), highMad);
                            col = lerp(col, mistCol, mistAmt);
                        }
                    }

                    // Local Blood Eclipse on Fuyuki: crimson-moonlit combat center fading into a suffocating blood-ink outer perimeter.
                    [branch] if (eclipse > 0.001 && !inVoidVeil && !inMansionEvent)
                    {
                        float eclipseRing = smoothstep(5.4, 14.5, focusDist);
                        float breath = 0.88 + 0.12 * sin(phase * 3.4 + posWS.x * 0.35 - posWS.z * 0.30);
                        float3 nightCol = float3(col.r * 0.78 + 0.025, col.g * 0.36, col.b * 0.42 + 0.012);
                        col = lerp(col, nightCol, eclipse * (0.14 + 0.56 * eclipseRing));
                        // Subtle crimson mist whisper along the darkness edge (never a thick opaque ring).
                        float rim = (1.0 - smoothstep(0.0, 2.8, abs(focusDist - 9.2))) * eclipse * breath;
                        col += float3(0.42, 0.02, 0.05) * (rim * 0.12);
                    }

                    float distFade = 1.0 - smoothstep(34.0, 92.0, camDist);

                    float voidLineMask = 1.0;
                    [branch] if (inVoidVeil)
                    {
                        float vDist, vCrest, vExit;
                        float vHor = ComputeVoidMansionHorizon(posWS, vDist, vCrest, vExit);
                        // Keep first-person Void Mansion Lines of Death surgical, poetic, and hair-thin so gothic
                        // architecture, draped silhouettes, dried blood, and Japanese wall kanji breathe clearly.
                        voidLineMask = vHor * (0.36 + 0.64 * vHor) * 0.44;
                    }

                    // At 66+ Nanaya even WITH glasses ON, Aoko's lenses fail along the outer rim & warped facades:
                    // crisp drifting pockets of razor-thin 3D Death Lines leak across outer walls & alleys while center stays clean!
                    float glassesLeakIntensity = 0.0;
                    [branch] if (!inVoidVeil && !inMansionEvent && intensity < 0.05 && dereal > 0.42)
                    {
                        float leakAmt = smoothstep(0.42, 0.92, dereal);
                        float periphWorld = smoothstep(lerp(8.2, 5.8, leakAmt), lerp(16.0, 12.2, leakAmt), focusDist)
                            * smoothstep(0.24, 0.52, ellRadial);
                        float driftPocket = smoothstep(0.36, 0.82, 0.5 + 0.5 * sin(posWS.x * 0.24 + phase * 0.55) * cos(posWS.z * 0.22 - phase * 0.42));
                        glassesLeakIntensity = leakAmt * periphWorld * driftPocket * 0.70;
                    }
                    // Expanding surgical crimson wavefront radiating outward from Tohno on glasses-off / projectile slice.
                    // In upgraded forms (True Tohno / Satsujinki, intensity == 0), sweeps a sharp leading crest with a
                    // brief 3D Death-Line reveal wake that dissolves cleanly back into unobstructed normal vision.
                    float shockRing = 0.0;
                    float shockSharpEdge = 0.0;
                    float shockTightGlow = 0.0;
                    float shockLineReveal = 0.0;
                    if (hasShockWave)
                    {
                        float waveR = lerp(0.4, 17.5, shockProg);
                        float ringDist = abs(focusDist - waveR);
                        shockRing = (1.0 - smoothstep(0.0, 1.45, ringDist)) * pulseBoost;
                        if (intensity < 0.05)
                        {
                            shockSharpEdge = (1.0 - smoothstep(0.0, 0.24, ringDist)) * pulseBoost;
                            shockTightGlow = (1.0 - smoothstep(0.0, 0.80, ringDist)) * pulseBoost;
                            float trailDist = waveR - focusDist;
                            float trailBand = smoothstep(-0.35, 0.10, trailDist) * (1.0 - smoothstep(0.0, 2.8, max(0.0, trailDist))) * pulseBoost;
                            shockLineReveal = saturate(max(shockSharpEdge * 1.15, trailBand * 0.95));
                        }
                    }
                    float effectiveLinesIntensity = max(max(intensity, glassesLeakIntensity), shockLineReveal);

                    [branch] if (effectiveLinesIntensity > 0.001 && distFade * voidLineMask > 0.001)
                    {
                        float3 dpdx = ddx(posWS);
                        float3 dpdy = ddy(posWS);
                        float3 normalWS = SafeNormalize(cross(dpdx, dpdy));

                        // Compute dominant triplanar weights once and reuse for macro + fine layers.
                        float3 blend = abs(normalWS);
                        blend = blend * blend * blend;
                        blend /= max(blend.x + blend.y + blend.z, 1e-5);
                        blend *= step(0.06, blend);
                        blend /= max(blend.x + blend.y + blend.z, 1e-5);

                        // Surface-aware artistic hierarchy:
                        // - Flat roads & roofs (flatness ~ 1): sparse, poetic wide fissures with calm negative space.
                        // - Vertical walls, props & living heroes (vertness ~ 1): crisp concentrated structural lines.
                        float flatness = smoothstep(0.62, 0.88, abs(normalWS.y));
                        float vertness = 1.0 - flatness;
                        float vertBoost = lerp(0.80, 1.24 + 0.08 * dereal, vertness);

                        // Primary calligraphic Lines of Death: razor-sharp surgical cuts (never bloated neon tubes!).
                        float macroScale = lerp(0.28, 0.175, flatness);
                        float macroPx = (lerp(1.18, 0.98, flatness) + (inMansionEvent ? 0.0 : 0.08 * dereal)) * (inVoidVeil ? 0.72 : (inMansionEvent ? 0.76 : (intensity < 0.05 ? 0.82 : 1.0)));
                        float macroBed, macroGlow, macroLine, macroCore, macroPtBed, macroPtCore;
                        SampleTriplanarDeathLines(posWS, blend, macroScale, macroPx, phase, flatness * 0.84,
                            macroBed, macroGlow, macroLine, macroCore, macroPtBed, macroPtCore);

                        // Delicate capillary secondary fractures: close-range & focused on vertical architecture/props/heroes.
                        float fineBed = 0.0, fineGlow = 0.0, fineLine = 0.0, fineCore = 0.0, finePtBed = 0.0, finePtCore = 0.0;
                        float closeFocus = 1.0 - smoothstep(7.5, 18.5, focusDist);
                        float fineWeight = lerp(0.14, 0.56, vertness) * closeFocus * (inMansionEvent ? 0.34 : lerp(0.45, 0.90, saturate(strain + dereal * 0.30 + 0.25)));
                        [branch] if (fineWeight > 0.04 && distFade > 0.12 && intensity > 0.05)
                        {
                            SampleTriplanarDeathLines(posWS + float3(5.3, 1.7, 9.1), blend, 0.56, (inVoidVeil || inMansionEvent) ? 0.62 : 0.78, -phase * 0.62, 0.48,
                                fineBed, fineGlow, fineLine, fineCore, finePtBed, finePtCore);
                        }

                        // Thin-wire & dither-dot rejecting foreground contour accent:
                        // completely eliminates red CAD wireframing on powerlines, utility poles, and rectangular roofs!
                        float2 tx = _MysticEyesTexel.xy;
                        float linC = LinearEyeDepth(rawDepth, _ZBufferParams);
                        float linR = LinearEyeDepth(SampleSceneDepth(uv + float2(tx.x, 0.0)), _ZBufferParams);
                        float linL = LinearEyeDepth(SampleSceneDepth(uv - float2(tx.x, 0.0)), _ZBufferParams);
                        float linD = LinearEyeDepth(SampleSceneDepth(uv + float2(0.0, tx.y)), _ZBufferParams);
                        float linU = LinearEyeDepth(SampleSceneDepth(uv - float2(0.0, tx.y)), _ZBufferParams);
                        float dHMin = min(abs(linC - linL), abs(linC - linR));
                        float dVMin = min(abs(linC - linU), abs(linC - linD));
                        // If BOTH opposite neighbors jump far away, this pixel is a thin 1-2 px wire/pole/dither dot -> silence it!
                        float thinWireSuppress = 1.0 - smoothstep(0.012, 0.048, max(dHMin, dVMin) / max(linC, 1.0));
                        float closeThresh = linC - max(0.35, linC * 0.055);
                        float closeCount = step(linL, closeThresh) + step(linR, closeThresh) + step(linU, closeThresh) + step(linD, closeThresh);
                        float ditherHoleQuiet = 1.0 - saturate((closeCount - 0.5) * 0.65);

                        float fgLap = (max(0.0, linL + linR - 2.0 * linC) + max(0.0, linU + linD - 2.0 * linC)) * (1.45 / max(linC, 1.0));
                        float seamBreak = smoothstep(0.25, 0.80, 0.5 + 0.5 * sin(posWS.x * 1.4 - posWS.z * 1.3 + posWS.y * 2.1 + phase * 1.4));
                        // Restrict subtle contour accents strictly to close vertical objects/characters (never distant roofs or wires).
                        float silEdge = saturate((fgLap - 0.055) * 5.2) * thinWireSuppress * ditherHoleQuiet * closeFocus * vertness * seamBreak * 0.30 * saturate(intensity * 2.0);

                        // Keep lines strongest inside/near visible zone; in Round 10 Mansion Event, clip STRICTLY to
                        // live FoW visibility & Tohno's vision radius so ZERO red lines ever bleed across Fog of War or closed walls!
                        float visMeters = max(_MysticEyesFocus.w, 1.8);
                        float visBoost;
                        if (inMansionEvent)
                        {
                            float fowVis = SampleEyesFow(posWS);
                            float radClip = 1.0 - smoothstep(visMeters * 0.85, visMeters * 1.18, focusDist);
                            visBoost = fowVis * radClip * 0.88;
                        }
                        else
                        {
                            visBoost = intensity > 0.05
                                ? lerp(1.18, 0.42, smoothstep(visMeters * 0.72, visMeters * 1.45, focusDist))
                                : 1.0;
                        }

                        // Phantom Death-Point clusters flaring softly in empty alleys (6-15 m) when Mystic Eyes are active on 3rd route.
                        float phantomCluster = 0.0;
                        [branch] if (dereal > 0.20 && !inVoidVeil && !inMansionEvent && focusDist > 5.5 && focusDist < 15.5)
                        {
                            float w1 = sin(posWS.x * 0.54 + phase * 0.45) * cos(posWS.z * 0.58 - phase * 0.38);
                            float w2 = sin((posWS.x - posWS.z) * 0.38 - phase * 0.65);
                            phantomCluster = smoothstep(0.80, 0.97, w1 * 0.65 + w2 * 0.45) * dereal * (0.55 + 0.45 * sin(phase * 3.8 + posWS.x));
                        }

                        // Suppress all Death Lines on thin wires/powerlines so overhead cables never turn into red dotted messes.
                        float wireClean = lerp(0.14, 1.0, thinWireSuppress);
                        float maskFade = distFade * visBoost * voidLineMask * wireClean * (inVoidVeil ? lerp(0.25, 1.0, ditherHoleQuiet) : 1.0);
                        float flare = 1.0 + pulseBoost * 0.48 + shockRing * 0.82 + phantomCluster * 0.65;
                        float totalBed = saturate(macroBed + fineBed * fineWeight * 0.68 + macroPtBed * 1.0 + finePtBed * fineWeight * 0.60 + silEdge * 0.45) * maskFade;
                        float totalGlow = saturate((macroGlow + fineGlow * fineWeight * 0.65) * lerp(0.90, 1.35, vertness) + silEdge * 0.55) * maskFade;
                        float totalLine = saturate((macroLine + fineLine * fineWeight) * vertBoost + silEdge + phantomCluster * macroLine * 0.45) * maskFade;
                        float totalCore = saturate((macroCore + fineCore * fineWeight * 0.74) * vertBoost + silEdge * 0.24) * maskFade;
                        // Keep phantomCluster strictly modulated by actual pinpoint junctions (never painting a big blurry circle!).
                        float totalPoint = saturate((macroPtCore * (1.0 + phantomCluster * 0.95) + finePtCore * fineWeight * 0.65) * lerp(0.95, 1.45, vertness)) * maskFade;

                        // Velvet-ink razor groove under every line & Point of Death makes surgical scarlet cuts pop even in daylight.
                        col *= 1.0 - saturate(totalBed * (inVoidVeil ? 0.36 : (inMansionEvent ? 0.20 : 0.66)) * effectiveLinesIntensity);

                        // Tsukihime Remake / Ufotable luminous palette:
                        // restrained ruby optical aura -> razor blood-crimson cut -> pinpoint rose-white spine -> surgical Points of Death!
                        float3 rubyHalo = float3(0.66, 0.012, 0.045);
                        float3 crimsonBody = float3(1.16, 0.016, 0.050);
                        float3 hotSpine = float3(1.52, 0.36, 0.44);
                        float3 pointCoreCol = float3(2.05, 0.58, 0.64);

                        float pulse = (0.92 + 0.08 * sin(phase * 3.1)) * flare;
                        float voidHotScale = inVoidVeil ? 0.52 : (inMansionEvent ? 0.68 : 1.0);
                        float lineBlend = inMansionEvent ? 0.80 : 0.94;
                        col += rubyHalo * (totalGlow * 0.18 * voidHotScale * effectiveLinesIntensity * pulse);
                        col = lerp(col, crimsonBody * pulse, saturate(totalLine * lineBlend * effectiveLinesIntensity));
                        col += hotSpine * (totalCore * 0.36 * voidHotScale * effectiveLinesIntensity * pulse);
                        float ptPulse = 0.85 + 0.20 * sin(phase * 4.8 + posWS.x * 1.1 + posWS.z * 0.9);
                        col += pointCoreCol * (totalPoint * 0.82 * (inVoidVeil ? 0.64 : (inMansionEvent ? 0.62 : 1.0)) * effectiveLinesIntensity * ptPulse);
                        if (intensity < 0.05)
                        {
                            col *= 1.0 - saturate(shockSharpEdge * 0.34 * distFade * voidLineMask);
                            col += float3(0.75, 0.02, 0.05) * (shockTightGlow * 0.16 * distFade * voidLineMask);
                            col += float3(1.55, 0.14, 0.20) * (shockSharpEdge * 0.56 * distFade * voidLineMask);
                        }
                        else
                        {
                            col += float3(1.05, 0.08, 0.14) * (shockRing * 0.22 * intensity * distFade * voidLineMask);
                        }
                    }
                }
                else if (isSky && eclipse > 0.001 && !inVoidVeil)
                {
                    col = lerp(col, float3(0.055, 0.008, 0.018), eclipse * 0.86);
                }

                // Aoko's spectacles shattered-glass stress fractures STRICTLY in outer corners/rim (64+ Nanaya while glasses are ON):
                // dark crystalline hairline fissures with selective crimson leak (never a bright white spiderweb across combat!).
                [branch] if (preCrackEdge > 0.005)
                {
                    float crackGate = smoothstep(0.28, 0.78, 0.5 + 0.5 * sin(preCrackA.z * 23.7) + ellRadial * 0.65);
                    float crackMask = preCrackEdge * crackGate;
                    float crackPx = preCrackA.x / max(3.2 * _MysticEyesTexel.y * 1.25, 0.0018);
                    float crackBed = (1.0 - smoothstep(0.75, 2.30, crackPx)) * crackMask;
                    float hairGlass = (1.0 - smoothstep(0.18, 0.95, crackPx)) * crackMask;
                    float crimsonBleed = (1.0 - smoothstep(0.05, 0.80, crackPx)) * crackMask * (0.68 + 0.32 * sin(phase * 3.8 + preCrackA.z * 6.28));
                    float crimsonAura = (1.0 - smoothstep(0.40, 3.20, crackPx)) * crackMask * smoothstep(0.32, 0.88, lensCrack);
                    col *= 1.0 - crackBed * 0.52;
                    col += float3(0.55, 0.64, 0.78) * (hairGlass * 0.24);
                    col += float3(0.62, 0.014, 0.042) * (crimsonAura * 0.24);
                    col = lerp(col, float3(1.18, 0.03, 0.08), saturate(crimsonBleed * 0.86));
                }

                // Anemia orthostatic pallor & cold tunnel darkening around the periphery.
                // In pitch-black Void, ONLY multiply-darken the outer rim (never wash pitch black with a pale grey donut ring!).
                [branch] if (anemia > 0.001)
                {
                    float anBeat = 0.86 + 0.14 * sin(phase * 4.4);
                    float anTunnel = smoothstep(0.36, 0.90, radial) * anemia * anBeat;
                    if (inVoidVeil)
                    {
                        col *= 1.0 - saturate(anTunnel * 0.72);
                    }
                    else
                    {
                        float anWash = smoothstep(0.18, 0.56, radial) * (1.0 - smoothstep(0.56, 0.92, radial)) * anemia * anBeat;
                        float anLuma = dot(col, float3(0.299, 0.587, 0.114));
                        float3 paleGrey = lerp(float3(anLuma, anLuma, anLuma), float3(0.68, 0.72, 0.78), 0.34);
                        col = lerp(col, paleGrey, saturate(anWash * 0.52));
                        col = lerp(col, float3(0.016, 0.020, 0.036), saturate(anTunnel * 0.76));
                    }
                }

                // Clean luma-scaled 35mm film grain (zero noisy sand in dark shadows!) & breathing peripheral dread iris in glasses.
                [branch] if ((!inVoidVeil || inVoidGlasses) && dereal > 0.12)
                {
                    float grainSeed = dot(floor(uv / max(_MysticEyesTexel.xy, float2(1e-4, 1e-4))) + floor(phase * 24.0) * 13.7, float2(12.9898, 78.233));
                    float grainAmt = inVoidGlasses
                        ? (0.0068 * dereal) * smoothstep(0.018, 0.14, luma)
                        : (0.009 * dereal) * (0.18 + 0.82 * saturate(luma * 1.4));
                    float grain = (frac(sin(grainSeed) * 43758.5453) - 0.5) * grainAmt;
                    col = max(col + grain, 0.0);

                    float glassesShareVig = max(saturate(1.0 - intensity * 1.2), combinedSchizo * 0.78);
                    if (glassesShareVig > 0.01)
                    {
                        float madBreath = 0.86 + 0.14 * sin(phase * (inVoidGlasses ? (1.55 + dereal * 2.2) : (2.0 + dereal * 3.0)));
                        if (inVoidGlasses)
                        {
                            // Pure multiplicative abyssal darkening — keeps pitch-black Void 100% velvet black (zero gray halo!).
                            float madVig = smoothstep(lerp(0.38, 0.24, dereal), lerp(0.70, 0.56, dereal), ellRadial);
                            col *= 1.0 - saturate(madVig * (0.45 + 0.45 * dereal) * glassesShareVig * madBreath);
                        }
                        else
                        {
                            float madVig = smoothstep(lerp(0.46, 0.34, dereal), lerp(0.76, 0.64, dereal), ellRadial);
                            float3 madIris = float3(0.010, 0.012, 0.022);
                            col = lerp(col, madIris, madVig * (0.26 + 0.42 * dereal) * glassesShareVig * madBreath);
                        }
                    }
                }

                // Refined midnight-obsidian optical iris + whisper-sharp peripheral capillary hairlines (grows tighter only with strain).
                float vigStart = inVoidVeil ? lerp(0.72, 0.38, strain) : lerp(0.64, 0.36, strain);
                float vigEnd = inVoidVeil ? lerp(1.18, 0.88, strain) : lerp(1.12, 0.84, strain);
                float vig = smoothstep(vigStart, vigEnd, radial);
                [branch] if (vig > 0.005 && (intensity > 0.001 || eclipse > 0.001))
                {
                    float heartbeat = 0.90 + 0.10 * sin(phase * (2.6 + strain * 4.2));

                    // Crisp ultra-thin peripheral capillary cracks strictly in outer corners (only emerges as eye strain rises).
                    float3 screenCrack = SampleVoronoiCrack2D(centered * 6.2 + float2(0.0, phase * 0.020), phase * 0.35);
                    float screenPx = screenCrack.x / max(6.2 * _MysticEyesTexel.y * 1.25, 0.0020);
                    float strainGate = inVoidVeil
                        ? lerp(0.10, 0.88, smoothstep(0.18, 0.88, strain + pulseBoost * 0.55))
                        : lerp(0.16, 0.88, smoothstep(0.12, 0.82, strain + pulseBoost * 0.50));
                    float edgeVeins = (1.0 - smoothstep(0.22, 1.05, screenPx)) * vig * vig * vig * strainGate;

                    float3 irisColor = float3(0.016, 0.012, 0.028);
                    float vigAlpha = max(intensity, eclipse * 0.55);
                    float vigDepth = inMansionEvent ? (0.14 + 0.22 * strain) : (0.24 + 0.50 * strain);
                    col = lerp(col, irisColor, vig * vigDepth * vigAlpha * heartbeat);
                    col += float3(1.12, 0.03, 0.08) * (edgeVeins * (inMansionEvent ? 0.45 : 1.0) * intensity * heartbeat);
                }

                return half4((half3)col, src.a);
            }
            ENDHLSL
        }

        // Pass 1: Void Mansion Veil (AfterRenderingOpaques + 1, skips Hero stencil bit 0x40).
        // Shrouds the entire Tohno Mansion in pitch-black Void while glasses are ON (reveal == 0),
        // then unveils low-key hue-preserving spectral shades ("оттенки особняка Тоно") and delicate
        // architectural depth/normal contours around Tohno whenever Mystic Eyes are active.
        Pass
        {
            Name "VoidMansionVeil"
            ZWrite Off
            ZTest Always
            Cull Off
            Stencil
            {
                Ref 64
                ReadMask 64
                Comp NotEqual
            }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment FragVoidMansionVeil
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            TEXTURE2D(_MysticEyesVoronoiTex);
            SAMPLER(sampler_MysticEyesVoronoiTex);

            float4 _VoidVeilParams;   // x = active (0/1), y = reveal (0..1), z = waveRadiusM, w = wavePulse (0..1)
            float4 _VoidVeilFocus;    // xyz = hero world pos, w = horizonRadiusM
            float4 _VoidVeilExit;     // xyz = exit world pos, w = phase
            float4 _VoidVeilTexel;    // x = 1/w, y = 1/h, z = escapeLift (0..1), w = baseHorizonRadiusM (500 u without Eyes)

            static const float kVoidInvPeriod = 1.0 / 6.0;

            float3 SampleVoidDecay(float2 p)
            {
                float2 q = p + 0.18 * float2(
                    sin(p.y * 1.55 + 0.4) + 0.45 * cos(p.x * 2.35 - 0.9),
                    cos(p.x * 1.65 - 0.7) + 0.45 * sin(p.y * 2.15 + 1.1));
                return SAMPLE_TEXTURE2D_LOD(_MysticEyesVoronoiTex, sampler_MysticEyesVoronoiTex, q * kVoidInvPeriod, 0.0).rgb;
            }

            half4 FragVoidMansionVeil(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 src = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

                float reveal = saturate(_VoidVeilParams.y);
                float baseHorizonR = max(_VoidVeilTexel.w, 0.0);
                if (reveal <= 0.001 && baseHorizonR <= 0.05)
                    return half4(0.0, 0.0, 0.0, src.a);

                float rawDepth = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    bool isSky = rawDepth <= 0.0001;
                #else
                    bool isSky = rawDepth >= 0.9999;
                #endif

                if (isSky)
                    return half4(0.0, 0.0, 0.0, src.a);

                float3 posWS = ComputeWorldSpacePosition(uv, rawDepth, UNITY_MATRIX_I_VP);
                float3 dpdx = ddx(posWS);
                float3 dpdy = ddy(posWS);
                float3 normalWS = SafeNormalize(cross(dpdx, dpdy));

                float waveR = _VoidVeilParams.z;
                float wavePulse = saturate(_VoidVeilParams.w);
                float horizonR = max(_VoidVeilFocus.w, 2.4);
                float phase = _VoidVeilExit.w;
                float escapeLift = saturate(_VoidVeilTexel.z);

                float3 rel = posWS - _VoidVeilFocus.xyz;
                float dist3D = length(float3(rel.x, rel.y * 0.48, rel.z));

                // Tight 500-unit (5.0 m) suffocating living darkness with glasses ON:
                // two-octave creeping abyssal ink tendrils + slow claustrophobic breathing contraction (readable inside 5 m, pure velvet abyss past it!).
                float baseWarp = 0.54 * sin(posWS.x * 0.50 + phase * 0.44) * cos(posWS.z * 0.46 - phase * 0.34)
                    + 0.28 * sin((posWS.x - posWS.z) * 0.88 - phase * 0.60);
                float baseBreath = 1.0 - 0.055 * (0.5 + 0.5 * sin(phase * 1.45));
                float effBaseHorizon = baseHorizonR * baseBreath;
                float baseVis = effBaseHorizon > 0.05
                    ? (1.0 - smoothstep(effBaseHorizon * 0.24, effBaseHorizon * 1.12, dist3D + baseWarp))
                    : 0.0;
                baseVis = pow(saturate(baseVis), 1.08);

                // Living abyssal mist undulation along the outer Mystic Eyes horizon so the mansion dissolves organically into darkness.
                float mistWarp = 1.35 * sin(posWS.x * 0.31 + phase * 0.42) * cos(posWS.z * 0.28 - phase * 0.36)
                    + 0.62 * sin((posWS.x - posWS.z) * 0.54 + phase * 0.58);

                float effHorizon = max(horizonR, baseHorizonR) + escapeLift * 14.0;
                float radialVis = 1.0 - smoothstep(effHorizon * 0.26, effHorizon, dist3D + mistWarp);
                // Smooth quadratic falloff near the Void edge so walls melt seamlessly into pure pitch black.
                radialVis = radialVis * (0.45 + 0.55 * radialVis);
                float waveMask = 1.0 - smoothstep(waveR - 1.6, waveR + 0.35, dist3D);
                float waveCrest = (1.0 - smoothstep(0.0, 1.35, abs(dist3D - waveR))) * wavePulse * reveal;

                float distExit = length(posWS - _VoidVeilExit.xyz);
                float exitAura = (1.0 - smoothstep(1.0, 6.2, distExit)) * reveal * waveMask;

                float eyesVis = saturate(max(radialVis, exitAura * 0.58)) * reveal * waveMask;
                float vis = max(baseVis * 0.94, eyesVis);
                if (vis <= 0.001 && waveCrest <= 0.001)
                    return half4(0.0, 0.0, 0.0, src.a);

                // Quench warm switched-on lamp bulbs & hearth glows so fixtures look cold, dead, and abandoned.
                float maxC = max(src.r, max(src.g, src.b));
                float warmBias = saturate((src.r - src.b) * 1.8);
                float deadFixture = smoothstep(0.95, 1.55, maxC) * smoothstep(0.15, 0.60, warmBias);
                float3 rawAged = lerp(src.rgb, float3(0.12, 0.13, 0.15), deadFixture * 0.86);

                // Softly compress bright white plaster & windows so nothing glares like daylight.
                float3 toned = rawAged / (1.0 + rawAged * 0.88);
                float luma = dot(toned, float3(0.299, 0.587, 0.114));
                float3 chroma = toned - luma;

                // World-space procedural abandoned-manor weathering (organic damp stains, peeling plaster pockets,
                // vertical wall drips, cornice/baseboard shadow weight, and pale settled floor dust — zero Voronoi tiling!).
                float wallness = saturate(1.0 - abs(normalWS.y));
                float floorness = smoothstep(0.55, 0.92, normalWS.y);
                float ceilingness = smoothstep(0.45, 0.88, -normalWS.y);

                float2 decayUv = wallness > 0.5
                    ? float2(posWS.x + posWS.z, posWS.y * 0.65)
                    : posWS.xz;
                float3 crackDecay = SampleVoidDecay(decayUv * 0.62 + float2(7.3, 2.1));

                // Smooth continuous organic damp stains & water-damaged patches across plaster, wood, and stone.
                float blotchWave = 0.5
                    + 0.28 * sin(posWS.x * 0.37 + cos(posWS.z * 0.33) * 2.1 + posWS.y * 0.25)
                    + 0.22 * cos(posWS.z * 0.61 - sin(posWS.x * 0.53) * 1.7 + posWS.y * 0.41);
                float dampMask = smoothstep(0.32, 0.86, blotchWave);

                // Vertical moisture/soot drip streaks on walls & darker damp gradient near baseboards & ceiling cornices.
                float dripStreak = 0.5 + 0.5 * sin((posWS.x * 2.4 + posWS.z * 2.4) + sin(posWS.y * 0.9 + blotchWave * 4.2) * 1.35);
                float floorMod = min(abs(posWS.y - 2.56), abs(posWS.y - 5.76));
                float ceilMod = min(abs(posWS.y - 5.76), abs(posWS.y - 9.18));
                float baseboardDamp = (1.0 - smoothstep(0.0, 0.95, floorMod)) * wallness;
                float corniceShadow = (1.0 - smoothstep(0.0, 0.85, ceilMod)) * wallness;
                float wallWeather = saturate(baseboardDamp * 0.62 + corniceShadow * 0.48 + (1.0 - dripStreak) * wallness * 0.30);

                // Localized recessed structural plaster/stone fractures strictly inside weathered pockets (never tiled hexes!).
                float pocketA = sin(posWS.x * 0.29 + cos(posWS.z * 0.31) * 1.8 + posWS.y * 0.37);
                float pocketB = cos(posWS.z * 0.43 - sin(posWS.x * 0.38) * 1.6 - posWS.y * 0.52);
                float crackPocket = smoothstep(0.54, 0.92, 0.5 + 0.32 * pocketA + 0.24 * pocketB);
                float crackPx = crackDecay.x / max(fwidth(crackDecay.x), 0.008);
                float structuralCrack = (1.0 - smoothstep(0.28, 1.35, crackPx)) * crackPocket * saturate(wallness * 0.88 + floorness * 0.24);

                // Uneven pale dusty-ash film resting on neglected horizontal floors, stairs, and tables.
                float dustNoise = 0.5 + 0.32 * sin(posWS.x * 0.78 - posWS.z * 0.69 + blotchWave * 3.8)
                    + 0.18 * cos(posWS.x * 1.35 + posWS.z * 1.12);
                float dustFilm = smoothstep(0.44, 0.90, dustNoise) * floorness * (1.0 - dampMask * 0.55);

                // Aged gothic nocturnal palette: deep Prussian-indigo moonlight shadows, muted antique oxblood carpets,
                // tarnished bronze trims, and brooding shadowed ceilings ("оттенки заброшенного особняка").
                float shapedLuma = pow(saturate(luma), 1.26);
                float3 baseShade = shapedLuma * float3(0.22, 0.28, 0.41);
                float3 shade = max(0.0, baseShade + chroma * float3(0.36, 0.38, 0.46));

                // Muted antique oxblood velvet echo on faded red carpets & tarnished antique bronze trims.
                float redness = saturate(toned.r - max(toned.g, toned.b));
                shade += float3(0.075, 0.010, 0.022) * redness * (0.26 + 0.74 * shapedLuma);
                float goldness = saturate(min(toned.r, toned.g) - toned.b);
                shade += float3(0.098, 0.074, 0.026) * goldness * (0.30 + 0.70 * shapedLuma);

                // Apply damp staining, cold mold-slate undertone, wall drips, localized plaster cracks, and settled dust.
                float grimeDarken = lerp(1.0, 0.46, dampMask * 0.60 + wallWeather * 0.58);
                shade *= grimeDarken;
                shade = lerp(shade, shade * float3(0.82, 0.92, 0.94) + float3(0.006, 0.012, 0.016), dampMask * 0.28);
                shade *= lerp(1.0, 0.32, structuralCrack * 0.85);
                shade += float3(0.022, 0.028, 0.038) * dustFilm * (0.42 + 0.58 * shapedLuma);

                // Brooding dark ceiling falloff + sculptural vertical lift so walls, doorways & draped silhouettes pop over floors.
                float vertLift = lerp(1.0, lerp(1.44, 1.36, reveal), wallness) * lerp(1.0, lerp(0.32, 0.48, reveal), ceilingness);
                float nearBoost = lerp(1.28, 0.68, smoothstep(1.6, effHorizon * 0.92, dist3D));
                shade *= nearBoost * vertLift * (1.0 + escapeLift * 0.45);

                // Glasses-ON oppressive gothic-mortuary chiaroscuro: readable sculpted close walls/archways/floors inside 5 m
                // without ANY flat milky gray wash, draining cozy warmth into cold corpse-slate & clotted dried-blood shadows!
                float glassesShare = 1.0 - reveal;
                [branch] if (glassesShare > 0.005)
                {
                    float gLuma = dot(shade, float3(0.299, 0.587, 0.114));
                    float sculptLuma = pow(saturate(gLuma * 2.55), 1.12) * 1.12;
                    float3 mortuary = sculptLuma * float3(0.60, 0.72, 0.96);
                    // Preserve subtle dark clotted dried-blood oxblood echo on carpets/velvet & tarnished brass trims.
                    mortuary += float3(0.105, 0.009, 0.017) * redness * smoothstep(0.01, 0.16, gLuma);
                    mortuary += float3(0.056, 0.042, 0.018) * goldness * smoothstep(0.01, 0.18, gLuma);
                    // Sculptural vertical wall/doorframe/furniture relief so corridors read darkly and clearly inside 5 m.
                    float closeSculpt = (1.0 - smoothstep(1.2, 5.4, dist3D)) * (0.42 + 0.58 * wallness);
                    mortuary *= 1.0 + closeSculpt * 0.85;
                    // Faint brooding dark-crimson abyssal dread aura along the creeping outer 3.0..5.2 m rim where darkness closes in!
                    float rimBand = smoothstep(effBaseHorizon * 0.48, effBaseHorizon * 0.82, dist3D + baseWarp * 0.5)
                        * (1.0 - smoothstep(effBaseHorizon * 0.82, effBaseHorizon * 1.12, dist3D + baseWarp * 0.5));
                    mortuary += float3(0.064, 0.005, 0.012) * rimBand * (0.35 + 0.65 * wallness);
                    shade = lerp(shade, mortuary, glassesShare * 0.86);
                }

                // 4-tap foreground-only Laplacian architectural silhouette & crease contours:
                // zero on slanted flat floors, zero on kept Bayer dither dots, and zero on background holes behind dithered occluders!
                float2 tx = _VoidVeilTexel.xy;
                float linC = LinearEyeDepth(rawDepth, _ZBufferParams);
                float linR = LinearEyeDepth(SampleSceneDepth(uv + float2(tx.x, 0.0)), _ZBufferParams);
                float linL = LinearEyeDepth(SampleSceneDepth(uv - float2(tx.x, 0.0)), _ZBufferParams);
                float linU = LinearEyeDepth(SampleSceneDepth(uv + float2(0.0, tx.y)), _ZBufferParams);
                float linD = LinearEyeDepth(SampleSceneDepth(uv - float2(0.0, tx.y)), _ZBufferParams);
                float dHMin = min(abs(linC - linL), abs(linC - linR));
                float dVMin = min(abs(linC - linU), abs(linC - linD));
                float ditherSuppress = 1.0 - smoothstep(0.020, 0.080, min(dHMin, dVMin) / max(linC, 1.0));
                float minNbr = min(min(linL, linR), min(linU, linD));
                float nearOccluderGuard = smoothstep(-max(0.35, linC * 0.055), -0.05, minNbr - linC);

                float fgLap = (max(0.0, linL + linR - 2.0 * linC) + max(0.0, linU + linD - 2.0 * linC)) / max(linC, 1.0);
                float depthEdge = saturate((fgLap - 0.024) * 8.5) * ditherSuppress * nearOccluderGuard;
                float normalGrad = length(ddx(normalWS)) + length(ddy(normalWS));
                float normalEdge = saturate((normalGrad - 0.52) * 1.15) * ditherSuppress * nearOccluderGuard * (1.0 - smoothstep(0.24, 0.65, fgLap));
                float archEdge = saturate(depthEdge * 0.82 + normalEdge * 0.38);

                float3 edgeTint = lerp(float3(0.24, 0.39, 0.58), shade * 1.75 + float3(0.10, 0.17, 0.28), 0.44);
                float3 glassesEdgeTint = lerp(float3(0.32, 0.40, 0.58), float3(0.46, 0.10, 0.15), smoothstep(2.4, 5.2, dist3D)) * (0.42 + 0.58 * shapedLuma);
                // Mystic Eyes reveal crisp nocturnal architecture; glasses-ON carves stark dark-adapted doorway/furniture contours out of pitch black.
                shade += edgeTint * (archEdge * 0.22 * reveal)
                    + glassesEdgeTint * (archEdge * 0.56 * glassesShare * baseVis);

                // Cold Prussian-indigo depth haze gently enveloping far silhouettes before dissolving cleanly into pure abyssal black.
                float depthHaze = smoothstep(effHorizon * 0.24, effHorizon * 0.86, dist3D) * reveal * ditherSuppress;
                shade = lerp(shade, float3(0.016, 0.025, 0.044), depthHaze * 0.54);

                // Seamless world-space cold drifting ground mist ribbons (zero quad borders — conforms to 3D floors & stairs!).
                float m1 = sin(posWS.x * 0.34 + phase * 0.22 + cos(posWS.z * 0.29 - phase * 0.16) * 2.1);
                float m2 = cos(posWS.z * 0.52 - phase * 0.19 + sin(posWS.x * 0.46 + phase * 0.14) * 1.6);
                float mistRibbon = smoothstep(0.16, 0.90, 0.5 + 0.28 * m1 + 0.22 * m2);
                float lowMistBand = smoothstep(2.0, 6.6, dist3D) * (1.0 - smoothstep(effHorizon * 0.66, effHorizon * 1.02, dist3D)) * floorness;
                shade += float3(0.032, 0.044, 0.064) * mistRibbon * lowMistBand * ditherSuppress * reveal;

                // Quietly dim isolated dither dots on faded overhead cutaway walls/chandelier so they stay whisper-subtle shadows.
                shade *= lerp(0.24, 1.0, ditherSuppress);
                // Subtle luma-modulated architectural relief within 4.8 m so doorways/stairs stay darkly legible without any flat milky floor puddle!
                float glassesNearRelief = glassesShare * baseVis * ditherSuppress * (0.40 + 0.60 * wallness) * (1.0 - smoothstep(2.0, 5.4, dist3D));
                shade += float3(0.032, 0.042, 0.062) * glassesNearRelief * smoothstep(0.012, 0.24, shapedLuma);

                // Subtle beckoning lunar-crimson aura warming the architecture right around the Exit Rift.
                shade += (float3(0.14, 0.28, 0.40) * 0.36 + float3(0.26, 0.035, 0.08) * 0.44) * exitAura * (0.30 + 0.70 * archEdge + shapedLuma * 0.45);

                float3 outCol = shade * vis;

                // Ultra-fine silky analog micro-dither prevents 8-bit banding while keeping deep obsidian shadows velvety clean.
                float2 grainPx = floor(uv / max(tx, float2(1e-5, 1e-5)));
                float grainSeed = dot(grainPx + floor(phase * 18.0) * 17.0, float2(12.9898, 78.233));
                float outLuma = dot(outCol, float3(0.299, 0.587, 0.114));
                float filmGrain = (frac(sin(grainSeed) * 43758.5453) - 0.5) * 0.0042 * smoothstep(0.018, 0.14, outLuma) * saturate(vis);
                outCol = max(0.0, outCol + filmGrain);

                // Razor-clean Tsukihime crimson wavefront gliding strictly along architectural contours as Mystic Eyes open.
                float crestGate = (1.0 - smoothstep(effHorizon * 0.80, effHorizon * 1.08, dist3D)) * ditherSuppress * nearOccluderGuard;
                float3 crestCol = lerp(float3(0.58, 0.02, 0.06), float3(0.18, 0.62, 0.92), saturate(archEdge * 0.65));
                outCol += crestCol * (waveCrest * waveCrest) * (archEdge * 0.90 + shapedLuma * 0.08) * crestGate;

                return half4((half3)outCol, src.a);
            }
            ENDHLSL
        }

        // Pass 2: Round 10 Abandoned & Burning Mansion Atmosphere (AfterRenderingOpaques + 1, skips Hero stencil bit 0x40).
        // Ages the mansion interior with damp moldy stains, vertical wall grime drips, recessed plaster cracks,
        // pale settled dust, muted antique oxblood carpets, quenched dead lamps, and cold drifting ground mist;
        // once Fire activates (1:00+), chars surfaces outside the warped safe circle to blackened ash laced with
        // pulsing molten ember fissures and casts warm flickering firelight splash across nearby walls and floors.
        Pass
        {
            Name "MansionEventAtmosphere"
            ZWrite Off
            ZTest Always
            Cull Off
            Stencil
            {
                Ref 64
                ReadMask 64
                Comp NotEqual
            }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment FragMansionEventAtmosphere
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            TEXTURE2D(_MysticEyesVoronoiTex);
            SAMPLER(sampler_MysticEyesVoronoiTex);
            TEXTURE2D(_FbtFowTex);
            SAMPLER(sampler_FbtFowTex);
            float4 _FbtFowBounds;
            float4 _FbtFowTexelSize;
            float _FbtFowEnabled;

            float4 _MansionEventParams; // x = active (0/1), y = fire01 (0..1), z = safeRadiusM, w = phase
            float4 _MansionEventCenter; // x = safeCenterX, y = safeCenterZ, z = ownX, w = ownZ

            static const float kMansionInvPeriod = 1.0 / 6.0;

            float SampleMansionFow(float3 posWS)
            {
                if (_FbtFowEnabled < 0.5) return 1.0;
                float2 fowUV = saturate((posWS.xz * 100.0 - _FbtFowBounds.xy) * _FbtFowBounds.zw);
                float2 d = _FbtFowTexelSize.xy * 0.85;
                float vis = SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, fowUV, 0).r * 4.0
                    + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2( d.x,  d.y)), 0).r
                    + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2(-d.x,  d.y)), 0).r
                    + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2( d.x, -d.y)), 0).r
                    + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2(-d.x, -d.y)), 0).r;
                vis *= 0.125;
                return smoothstep(0.06, 0.52, vis);
            }

            float3 SampleMansionDecay(float2 p)
            {
                float2 q = p + 0.18 * float2(
                    sin(p.y * 1.55 + 0.4) + 0.45 * cos(p.x * 2.35 - 0.9),
                    cos(p.x * 1.65 - 0.7) + 0.45 * sin(p.y * 2.15 + 1.1));
                return SAMPLE_TEXTURE2D_LOD(_MysticEyesVoronoiTex, sampler_MysticEyesVoronoiTex, q * kMansionInvPeriod, 0.0).rgb;
            }

            half4 FragMansionEventAtmosphere(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 src = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

                if (_MansionEventParams.x <= 0.5)
                    return src;

                float rawDepth = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    bool isSky = rawDepth <= 0.0001;
                #else
                    bool isSky = rawDepth >= 0.9999;
                #endif

                float fire01 = saturate(_MansionEventParams.y);
                float safeR = max(_MansionEventParams.z, 0.0);
                float phase = _MansionEventParams.w;

                if (isSky)
                {
                    float3 skyNight = float3(0.016, 0.022, 0.042);
                    float3 skyFire = float3(0.105, 0.030, 0.016);
                    return half4((half3)lerp(skyNight, skyFire, fire01 * 0.80), src.a);
                }

                float3 posWS = ComputeWorldSpacePosition(uv, rawDepth, UNITY_MATRIX_I_VP);
                float3 dpdx = ddx(posWS);
                float3 dpdy = ddy(posWS);
                float3 normalWS = SafeNormalize(cross(dpdx, dpdy));

                float wallness = saturate(1.0 - abs(normalWS.y));
                float floorness = smoothstep(0.55, 0.92, normalWS.y);

                // Pass 2 runs at AfterRenderingOpaques + 1 (right after FogOfWarView):
                // blend weathering gently across the entire FoW transition (never a hard step ring at vision edge!).
                float fowVis = SampleMansionFow(posWS);
                float softFow = smoothstep(0.08, 0.80, fowVis);
                float srcLuma = dot(src.rgb, float3(0.299, 0.587, 0.114));
                float litMask = smoothstep(0.003, 0.024, srcLuma) * softFow;

                // Quench bright switched-on lamps in Phase 1 cold horror, but release warm firelight/chandelier/window glow as fire erupts!
                float maxC = max(src.r, max(src.g, src.b));
                float warmBias = saturate((src.r - src.b) * 1.7);
                float deadFixture = smoothstep(0.88, 1.45, maxC) * smoothstep(0.12, 0.55, warmBias);
                float3 col = lerp(src.rgb, float3(0.11, 0.12, 0.15), deadFixture * 0.82 * (1.0 - fire01 * 0.95) * litMask);

                // Gently temper bright sterile-white tiles in Phase 1 while keeping firelit highlights vivid in Phase 2.
                float brightWhite = smoothstep(0.34, 0.74, dot(col, float3(0.299, 0.587, 0.114)));
                col = lerp(col, col / (1.0 + col * 0.34), litMask * lerp(0.72, 0.22, fire01));
                col = lerp(col, col * float3(0.86, 0.87, 0.92), brightWhite * litMask * 0.40 * (1.0 - fire01 * 0.85));
                float luma = dot(col, float3(0.299, 0.587, 0.114));
                float3 chroma = col - luma;

                // World-space procedural abandoned-manor weathering (damp water stains, vertical soot drips,
                // baseboard/cornice shadow grime, fine tile scuffs, recessed plaster cracks, and pale settled floor dust).
                float2 decayUv = wallness > 0.5
                    ? float2(posWS.x + posWS.z, posWS.y * 0.65)
                    : posWS.xz;
                float3 crackDecay = SampleMansionDecay(decayUv * 0.58 + float2(7.3, 2.1));
                float3 tileCrack = SampleMansionDecay(posWS.xz * 1.18 + float2(3.1, 8.7));

                float blotchWave = 0.5
                    + 0.28 * sin(posWS.x * 0.37 + cos(posWS.z * 0.33) * 2.1 + posWS.y * 0.25)
                    + 0.22 * cos(posWS.z * 0.61 - sin(posWS.x * 0.53) * 1.7 + posWS.y * 0.41);
                float dampMask = smoothstep(0.26, 0.84, blotchWave);

                float scuffWave = 0.5
                    + 0.30 * sin(posWS.x * 1.85 + cos(posWS.z * 1.72) * 1.9)
                    + 0.20 * cos(posWS.z * 2.65 - sin(posWS.x * 2.35) * 1.6);
                float floorScuff = smoothstep(0.34, 0.86, scuffWave) * floorness;

                float dripStreak = 0.5 + 0.5 * sin((posWS.x * 2.4 + posWS.z * 2.4) + sin(posWS.y * 0.9 + blotchWave * 4.2) * 1.35);
                float floorMod = min(abs(posWS.y - 2.56), abs(posWS.y - 5.76));
                float ceilMod = min(abs(posWS.y - 5.76), abs(posWS.y - 9.18));
                float baseboardDamp = (1.0 - smoothstep(0.0, 0.95, floorMod)) * wallness;
                float corniceShadow = (1.0 - smoothstep(0.0, 0.85, ceilMod)) * wallness;
                float wallWeather = saturate(baseboardDamp * 0.68 + corniceShadow * 0.52 + (1.0 - dripStreak) * wallness * 0.38);

                float pocketA = sin(posWS.x * 0.29 + cos(posWS.z * 0.31) * 1.8 + posWS.y * 0.37);
                float pocketB = cos(posWS.z * 0.43 - sin(posWS.x * 0.38) * 1.6 - posWS.y * 0.52);
                float crackPocket = smoothstep(0.42, 0.88, 0.5 + 0.32 * pocketA + 0.24 * pocketB);
                float crackPx = crackDecay.x / max(fwidth(crackDecay.x), 0.008);
                float fineTilePx = tileCrack.x / max(fwidth(tileCrack.x), 0.008);
                float structuralCrack = saturate(
                    (1.0 - smoothstep(0.26, 1.40, crackPx)) * crackPocket * saturate(wallness * 0.92 + floorness * 0.46)
                    + (1.0 - smoothstep(0.22, 1.15, fineTilePx)) * floorScuff * 0.44);

                float dustNoise = 0.5 + 0.32 * sin(posWS.x * 0.78 - posWS.z * 0.69 + blotchWave * 3.8)
                    + 0.18 * cos(posWS.x * 1.35 + posWS.z * 1.12);
                float dustFilm = smoothstep(0.38, 0.88, dustNoise) * floorness * (1.0 - dampMask * 0.52);

                // Phase 1: weathered cold moonlit antique hues. Phase 2 fire: preserve deep rich burgundy carpets,
                // golden chandelier reflections, and warm flickering chiaroscuro (zero grey desaturation wash!).
                float shapedLuma = pow(saturate(luma), lerp(0.94, 1.04, fire01));
                float3 agedTint = lerp(float3(0.86, 0.93, 1.10), float3(1.04, 0.92, 0.85), fire01);
                float3 chromaGain = lerp(float3(0.72, 0.68, 0.78), float3(1.12, 1.04, 0.94), fire01);
                float3 agedBase = shapedLuma * agedTint;
                float3 aged = max(0.0, agedBase + chroma * chromaGain);

                float redness = saturate(col.r - max(col.g, col.b));
                aged += float3(0.055, 0.009, 0.016) * redness * (0.40 + 0.60 * shapedLuma);
                float goldness = saturate(min(col.r, col.g) - col.b);
                aged += float3(0.068, 0.052, 0.022) * goldness * (0.40 + 0.60 * shapedLuma);

                // Apply subtle damp grime darkening, scuffed floor patina, plaster/tile fissures, and settled floor dust.
                float grimeDarken = lerp(1.0, 0.76, dampMask * 0.52 + wallWeather * 0.54 + floorScuff * 0.22);
                aged *= grimeDarken;
                aged = lerp(aged, aged * float3(0.88, 0.93, 0.97), dampMask * 0.24 * (1.0 - fire01 * 0.80));
                aged *= lerp(1.0, 0.42, structuralCrack * 0.78);
                aged += float3(0.032, 0.040, 0.054) * dustFilm * shapedLuma * (1.0 - fire01 * 0.85);

                // Subtle moonlit architectural contour highlights + soft concave baseboard/corner contact AO.
                float2 depthPx = float2(1.0 / max(_ScreenParams.x, 1.0), 1.0 / max(_ScreenParams.y, 1.0));
                float dC = LinearEyeDepth(rawDepth, _ZBufferParams);
                float dR = LinearEyeDepth(SampleSceneDepth(uv + float2(depthPx.x, 0.0)), _ZBufferParams);
                float dL = LinearEyeDepth(SampleSceneDepth(uv - float2(depthPx.x, 0.0)), _ZBufferParams);
                float dU = LinearEyeDepth(SampleSceneDepth(uv + float2(0.0, depthPx.y)), _ZBufferParams);
                float dD = LinearEyeDepth(SampleSceneDepth(uv - float2(0.0, depthPx.y)), _ZBufferParams);
                float dAvg = 0.25 * (dR + dL + dU + dD);
                float cavity = saturate((dC - dAvg) / max(dC * 0.028, 0.08));
                aged *= lerp(1.0, 0.76, cavity * softFow * 0.72);
                float dJump = max(abs(dR - dL), abs(dU - dD)) / max(dC, 1.0);
                float archEdge = smoothstep(0.024, 0.072, dJump) * (0.35 + 0.65 * wallness) * softFow;
                aged += float3(0.040, 0.056, 0.090) * archEdge;

                // Seamless world-space cold drifting nocturnal ground mist ribbons (evaporates cleanly during inferno!).
                float m1 = sin(posWS.x * 0.31 + phase * 0.24 + cos(posWS.z * 0.27 - phase * 0.18) * 2.0);
                float m2 = cos(posWS.z * 0.48 - phase * 0.21 + sin(posWS.x * 0.42 + phase * 0.15) * 1.5);
                float mistRibbon = smoothstep(0.18, 0.90, 0.5 + 0.28 * m1 + 0.22 * m2);
                aged += float3(0.024, 0.034, 0.056) * mistRibbon * floorness * softFow * 0.70 * (1.0 - fire01 * 0.85);

                float3 outCol = lerp(col, aged, litMask * 0.85);

                // Phase 2 Burning Mansion: organic soot scorching, scattered smoldering ember pockets on floors
                // (never radial spokes inside safe zone, never geometric tiles on walls!), and warm flickering firelight bounce.
                [branch] if (fire01 > 0.005)
                {
                    float2 relSafe = posWS.xz - _MansionEventCenter.xy;
                    float distSafe = length(relSafe);
                    float ang = atan2(relSafe.y, relSafe.x);

                    // Damp angular warp strictly to the perimeter band so the safe-zone center NEVER forms radial pinwheel spokes!
                    float rimWarpWeight = smoothstep(safeR * 0.55, safeR * 0.92, distSafe);
                    float edgeWarp = (0.58 * sin(ang * 7.0 + phase * 1.35)
                        + 0.34 * cos(ang * 13.0 - phase * 1.95 + posWS.y * 0.25)
                        + 0.22 * sin(posWS.x * 0.52 + posWS.z * 0.48 + phase * 2.4)) * rimWarpWeight;
                    float smoothSigned = distSafe - safeR;
                    float signedEdge = distSafe - max(0.0, safeR + edgeWarp * 0.65);

                    // Strictly outside safe zone: heavy soot-charred wood/stone darkening.
                    float charMask = smoothstep(0.15, 2.35, signedEdge) * fire01;
                    float emberFlicker = 0.78 + 0.22 * sin(phase * 6.2 + posWS.x * 1.05 - posWS.z * 0.88);

                    // Irregular scattered smoldering pockets (broken up with multi-scale noise so no honeycomb net ever appears!).
                    float hotBlobA = sin(posWS.x * 0.31 + cos(posWS.z * 0.27) * 2.1 + phase * 0.30);
                    float hotBlobB = cos(posWS.z * 0.43 - sin(posWS.x * 0.39) * 1.7 - phase * 0.24);
                    float hotBreakup = 0.5 + 0.5 * sin(posWS.x * 1.95 + cos(posWS.z * 1.82) * 2.2 + hotBlobA * 2.5);
                    float hotPatch = smoothstep(0.56, 0.92, 0.5 + 0.30 * hotBlobA + 0.24 * hotBlobB) * smoothstep(0.28, 0.82, hotBreakup);
                    float frontBand = 0.24 + 0.76 * exp(-max(0.0, signedEdge) * 0.20);

                    // Glowing charred floor fissures strictly on flat floors inside localized burning pockets (zero yellow lines on walls!).
                    float3 emberCell = SampleMansionDecay(posWS.xz * 0.86 + float2(phase * 0.015, -phase * 0.012));
                    float fineCrack = (1.0 - smoothstep(0.008, 0.052, emberCell.x)) * smoothstep(0.32, 0.86, hotBreakup);
                    float coalBed = smoothstep(0.45, 0.90, 0.5 + 0.5 * sin(posWS.x * 0.92 - posWS.z * 0.84 + hotBlobB * 2.6)) * 0.42;
                    float floorOnly = floorness * floorness;
                    float emberMask = saturate(fineCrack * 0.82 + coalBed) * hotPatch * frontBand * charMask * floorOnly * emberFlicker;

                    // Strictly gate surface char, floor embers & wall firelight bounce by live FoW visibility
                    // so unseen rooms & walls behind true Fog of War NEVER leak their geometry!
                    float fireFowMask = smoothstep(0.06, 0.65, fowVis);

                    // Scorched char darkens lit rooms outside the safe circle into rich velvet charcoal.
                    outCol = lerp(outCol, outCol * float3(0.24, 0.14, 0.11) + float3(0.010, 0.003, 0.002), charMask * fireFowMask * (0.52 + 0.34 * litMask));

                    // Deep glowing crimson-amber coal veins strictly in visible burnt floor pockets.
                    float3 emberCol = lerp(float3(0.95, 0.14, 0.02), float3(1.55, 0.50, 0.07), saturate(fineCrack * 1.15));
                    outCol += emberCol * emberMask * fireFowMask * (0.38 + 0.62 * litMask);

                    // Smooth radial perimeter firelight splash: flickering warm amber-crimson glow across visible walls, pillars & safe rim!
                    float rimSplash = exp(-abs(smoothSigned) * 0.44) * fire01 * emberFlicker;
                    float inwardBounce = (1.0 - smoothstep(0.0, 4.8, max(0.0, -smoothSigned))) * step(smoothSigned, 0.6) * fire01 * emberFlicker;
                    float3 fireBounceCol = lerp(float3(1.00, 0.26, 0.04), float3(1.24, 0.46, 0.09), wallness);
                    outCol += fireBounceCol * (rimSplash * (0.24 + 0.42 * wallness) + inwardBounce * 0.18 * (0.38 + 0.62 * wallness)) * fireFowMask * (0.48 + 0.52 * litMask);

                    // Deep smoky charcoal darkening far outside the burning rim (rich contrast, never muddy flat brown lift).
                    float deepSmoke = smoothstep(2.8, 11.0, signedEdge) * fire01 * fireFowMask;
                    outCol *= lerp(1.0, 0.56, deepSmoke * 0.65);
                }

                return half4((half3)outCol, src.a);
            }
            ENDHLSL
        }
    }
}
