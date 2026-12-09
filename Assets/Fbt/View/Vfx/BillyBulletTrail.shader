Shader "Fbt/BillyBulletTrail"
{
    Properties
    {
        _NoiseTex ("Multi-Channel Ballistic Noise (R=FBM, G=Streak, B=Grain, A=Billow)", 2D) = "white" {}
        _Phase ("Monotonic Phase", Float) = 0.0
        _Intensity ("Intensity", Range(0.0, 4.0)) = 1.0
        _Alpha ("Alpha", Range(0.0, 2.0)) = 1.0
        _Mode ("Mode (0=Smoke, 1=Tracer, 2=MachCone, 3=Spark)", Float) = 0.0
        _SrcBlend ("Src Blend", Float) = 5
        _DstBlend ("Dst Blend", Float) = 10
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+50"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "BillyBulletTrail"
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ _BILLY_SMOKE _BILLY_TRACER _BILLY_RING _BILLY_SPARK
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            float _MapNightShare;

            CBUFFER_START(UnityPerMaterial)
                float4 _NoiseTex_ST;
                float _Phase;
                float _Intensity;
                float _Alpha;
                float _Mode;
                float _SrcBlend;
                float _DstBlend;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 uv0 : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posWS : TEXCOORD2;
                float3 normalWS : TEXCOORD3;
                float4 uv0 : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
                float4 color : COLOR;
            };

            #if !defined(_BILLY_SMOKE) && !defined(_BILLY_TRACER) && !defined(_BILLY_RING) && !defined(_BILLY_SPARK)
                #define BILLY_MODE_FALLBACK 1
            #endif

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.posWS = posWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv0 = IN.uv0;
                OUT.uv1 = IN.uv1;
                OUT.color = IN.color;
                return OUT;
            }

            // -----------------------------------------------------------------
            // Mode 0: Authentic Billowing Gunpowder Smoke & Condensation Wake (Alpha)
            // uv0 = (smokeAge, v, tracerAge, distFromHead)
            // uv1 = (arcDist, seed, distFromMuzzle, helixStrength)
            // color = (empMix, thunderMix, smokeDensity, endFade)
            // -----------------------------------------------------------------
            #if defined(_BILLY_SMOKE) || defined(BILLY_MODE_FALLBACK)
            half4 EvalSmoke(Varyings IN)
            {
                float smokeAge = saturate(IN.uv0.x);
                float v = IN.uv0.y;
                float tracerAge = saturate(IN.uv0.z);
                float distFromHead = max(0.0, IN.uv0.w);

                float arcDist = IN.uv1.x;
                float seed = IN.uv1.y;
                float distFromMuzzle = max(0.0, IN.uv1.z);
                float helixStrength = saturate(IN.uv1.w);

                float empMix = saturate(IN.color.r);
                float thunderMix = saturate(IN.color.g);
                float smokeDensity = IN.color.b;
                float endFade = saturate(IN.color.a);
                float night = saturate(_MapNightShare);

                float dCenter = (v - 0.5) * 2.0;
                float ageOpen = smoothstep(0.03, 0.72, smokeAge);

                // Rifling-spin corkscrew wave distorting the vapor core organically as smoke expands
                float twistFreq = lerp(2.1, 3.0, thunderMix);
                float helixPhase = arcDist * twistFreq - _Phase * 0.95 + seed * 6.28318;
                float helixWave = sin(helixPhase) * 0.72 + sin(helixPhase * 2.17 + seed * 9.4) * 0.28;

                // Three-scale domain-warped gunpowder smoke (organic billowing cauliflower puffs + fine curling wisps)
                float2 nMacroUv = float2(arcDist * 0.26 - _Phase * 0.08 + seed * 5.31, v * 0.62 + seed * 2.13);
                float4 nMacro = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nMacroUv);

                float2 nCloudUv = float2(
                    arcDist * 0.60 + (nMacro.r - 0.5) * 0.50 - _Phase * 0.15 + seed * 11.7,
                    v * 1.16 + (nMacro.a - 0.5) * 0.36 + helixWave * 0.07 * ageOpen);
                float4 nCloud = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nCloudUv);

                float2 nFineUv = float2(
                    arcDist * 1.72 + (nCloud.r - 0.5) * 0.44 - _Phase * 0.26 + seed * 17.9,
                    v * 2.40 + (nCloud.g - 0.5) * 0.38);
                float4 nFine = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nFineUv);

                // Irregular puff-carved radial envelope so aged gunsmoke breaks into rolling cordite tufts
                float muzzleZone = exp(-distFromMuzzle * 1.25);
                float radialJitter = (nMacro.r - 0.5) * 0.52 * ageOpen + (nCloud.a - 0.5) * 0.30 * ageOpen;
                float dSwirl = dCenter - helixWave * lerp(0.03, 0.24, ageOpen) * helixStrength - radialJitter;
                float puffScale = lerp(0.66, 1.32, nMacro.a) * (1.0 + 0.26 * muzzleZone);
                float tubeW = lerp(0.20, 0.54, pow(smokeAge, 0.62)) * puffScale;
                float coreTube = exp(-pow(abs(dSwirl) / max(0.07, tubeW), 1.85));

                // Delicate counter-phase curled vapor tendrils peeling off the wake
                float wispD = dCenter + helixWave * lerp(0.14, 0.46, ageOpen) * helixStrength + (nCloud.r - 0.5) * 0.30;
                float curlWisp = exp(-pow(abs(wispD) / lerp(0.10, 0.21, ageOpen), 2.0))
                               * (0.24 + 0.76 * nFine.g) * (0.35 + 0.65 * helixStrength) * (1.0 - smokeAge * 0.42);

                // Denser burned black-powder muzzle plume near barrel exit
                float muzzlePuff = muzzleZone * 0.78 * (1.0 - smokeAge * 0.40);

                // Longitudinal puff breakup into separate curling cordite clouds as the wake ages
                float puffCluster = lerp(1.0, 0.34 + 1.02 * nMacro.a * (0.50 + 0.60 * nCloud.r), smoothstep(0.08, 0.74, smokeAge));
                float rawSmoke = (coreTube * (0.38 + 0.64 * nCloud.a) * (0.48 + 0.74 * nFine.r) * puffCluster
                               + curlWisp * 0.52
                               + coreTube * muzzlePuff * (0.48 + 0.68 * nCloud.a));

                // Smooth erosion dissolve into feathery wisps as smokeAge -> 1
                float erodeThresh = lerp(0.09, 0.88, pow(smokeAge, 1.18));
                float smokeBody = smoothstep(erodeThresh, erodeThresh + 0.36, rawSmoke);

                // Crisp dark-soot contrast sheath directly behind the blazing tracer so gold/white pops on sunlit concrete
                float contrastLife = pow(1.0 - tracerAge, 1.45) * exp(-distFromHead * 0.11);
                float contrastSpine = exp(-pow(abs(dCenter) / lerp(0.16, 0.25, tracerAge), 2.0))
                                    * (0.58 + 0.42 * nFine.g) * contrastLife * lerp(0.92, 0.38, night);

                float edgeClean = smoothstep(1.0, 0.66, abs(dCenter)) * endFade * smoothstep(1.0, 0.78, smokeAge);
                float headReveal = smoothstep(0.02, 0.32, distFromHead);
                float earlyHead = smoothstep(0.0, 0.08, distFromHead);

                // Sculpted 3D volumetric cloud lighting across each smoke puff
                float lit = saturate(0.34 + (v - 0.46) * 0.64 + (nCloud.a - 0.48) * 0.50 + (nFine.r - 0.5) * 0.38);

                // Authentic gunsmoke palettes:
                // Normal: dark slate-charcoal cordite core + crisp sunlit pearl-cream puff edges
                // Empowered (D): dark charred charcoal-ash lit molten orange only while incandescent
                // Thunderer (T): deep storm-indigo shadow + crisp icy ozone mist
                float3 normShadow = lerp(float3(0.10, 0.115, 0.145), float3(0.08, 0.10, 0.15), night);
                float3 normLit    = lerp(float3(0.84, 0.81, 0.76), float3(0.60, 0.65, 0.74), night);

                float3 empShadow  = lerp(float3(0.075, 0.070, 0.080), float3(0.050, 0.048, 0.060), night);
                float3 empLit     = lerp(float3(0.48, 0.45, 0.44), float3(0.36, 0.35, 0.38), night);

                float3 thunShadow = lerp(float3(0.050, 0.11, 0.25), float3(0.032, 0.08, 0.19), night);
                float3 thunLit    = lerp(float3(0.68, 0.90, 1.00), float3(0.46, 0.78, 1.00), night);

                float3 shadowCol = lerp(lerp(normShadow, empShadow, empMix), thunShadow, thunderMix);
                float3 litCol    = lerp(lerp(normLit, empLit, empMix), thunLit, thunderMix);
                float3 smokeCol  = lerp(shadowCol, litCol, lit);

                // Internal incandescent scatter while the wake is still hot
                float3 normScatter = float3(1.38, 0.90, 0.32);
                float3 empScatter  = float3(1.95, 0.56, 0.07);
                float3 thunScatter = float3(0.32, 1.12, 2.05);
                float3 scatterCol  = lerp(lerp(normScatter, empScatter, empMix), thunScatter, thunderMix);

                float innerHot = exp(-pow(abs(dCenter) / 0.18, 2.0)) * pow(1.0 - tracerAge, 2.0) * (0.65 + 0.45 * nFine.r);
                float scatterWeight = saturate(innerHot * lerp(0.62, 0.90, night) * lerp(0.65, 1.0, saturate(empMix + thunderMix)));
                smokeCol = lerp(smokeCol, scatterCol, scatterWeight);

                float3 spineTint = lerp(lerp(float3(0.14, 0.11, 0.08), float3(0.20, 0.05, 0.02), empMix), float3(0.04, 0.13, 0.34), thunderMix);
                float smokeAlpha = smokeBody * headReveal * lerp(0.70, 0.50, night) * smokeDensity;
                float spineAlpha = contrastSpine * earlyHead * lerp(0.68, 0.24, night) * saturate(0.75 + 0.25 * smokeDensity);

                float finalAlpha = saturate((smokeAlpha + spineAlpha * (1.0 - smokeAlpha * 0.45)) * edgeClean * _Alpha);
                float3 finalCol = lerp(smokeCol, spineTint, saturate(spineAlpha / max(0.001, smokeAlpha + spineAlpha)) * 0.62);

                return half4(finalCol, finalAlpha);
            }
            #endif

            // -----------------------------------------------------------------
            // Mode 1: Razor-Sharp Aerodynamic Tracer Spearhead + 3D Rifling Vortex (Additive)
            // Constant-width mesh eliminates trapezoid UV kinks; spearhead taper is 100% per-pixel.
            // -----------------------------------------------------------------
            #if defined(_BILLY_TRACER) || defined(BILLY_MODE_FALLBACK)
            half4 EvalTracer(Varyings IN)
            {
                float tracerAge = saturate(IN.uv0.z);
                float alive = pow(1.0 - tracerAge, 1.55);
                if (alive <= 0.002) return half4(0, 0, 0, 0);

                float v = IN.uv0.y;
                float distFromHead = max(0.0, IN.uv0.w);
                float arcDist = IN.uv1.x;
                float seed = IN.uv1.y;
                float distFromMuzzle = max(0.0, IN.uv1.z);
                float helixStrength = saturate(IN.uv1.w);

                float empMix = saturate(IN.color.r);
                float thunderMix = saturate(IN.color.g);
                float heatScale = max(0.25, IN.color.b);
                float endFade = saturate(IN.color.a);
                float night = saturate(_MapNightShare);

                float dCenter = (v - 0.5) * 2.0;
                float absD = abs(dCenter);

                // Wind-tunnel high-speed streaks
                float2 s1Uv = float2(arcDist * 0.85 - _Phase * 26.0 + seed * 5.7, v * 2.1 + seed * 1.9);
                float streak1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, s1Uv).g;
                float2 s2Uv = float2(arcDist * 2.15 - _Phase * 38.0 + seed * 11.3, v * 3.4);
                float grain = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, s2Uv).b;

                // Per-pixel aerodynamic spearhead nose & ballistic distance decay (zero quad pinch distortion!)
                float noseShape = lerp(0.22, 1.0, smoothstep(0.0, 0.22, distFromHead));
                float spearhead = exp(-distFromHead * lerp(0.42, 0.28, saturate(empMix * 0.55 + thunderMix)));
                float tailTaper = lerp(0.36, 1.0, exp(-distFromHead * 0.14));
                float muzzleKick = exp(-distFromMuzzle * 2.4) * pow(1.0 - tracerAge, 2.1) * 0.65;

                // Razor-sharp incandescent needle core + blazing nose flare
                float coreW = lerp(0.062, 0.024, tracerAge) * lerp(0.82, 1.55, spearhead) * noseShape;
                float needleCore = exp(-pow(absD / max(0.012, coreW), 2.0)) * (0.55 + 0.45 * tailTaper);

                // Sleek aerodynamic hot-gas sheath tight around the spearhead
                float sheathW = lerp(0.18, 0.080, tracerAge) * lerp(0.78, 1.42, spearhead) * lerp(0.42, 1.0, noseShape);
                float sheath = exp(-pow(absD / max(0.025, sheathW), 2.0)) * (0.44 + 0.62 * streak1 + 0.24 * grain) * (0.42 + 0.58 * spearhead);

                // Analytic 3D corkscrew rifling air-vortex strands orbiting outside the razor needle core
                float helixTwistFreq = lerp(lerp(2.7, 3.25, empMix), 4.1, thunderMix);
                float hPhase = arcDist * helixTwistFreq - _Phase * 14.0 + seed * 6.28318;
                float sH = sin(hPhase);
                float cH = cos(hPhase);
                float amp = lerp(0.28, 0.68, smoothstep(0.0, 0.78, tracerAge)) * smoothstep(0.14, 0.90, distFromHead);
                float hWidth = lerp(lerp(0.036, 0.046, empMix), 0.050, thunderMix);

                float frontA = lerp(0.20, 1.0, cH * 0.5 + 0.5);
                float frontB = lerp(0.20, 1.0, -cH * 0.5 + 0.5);
                float strandA = exp(-pow((dCenter - sH * amp) / hWidth, 2.0)) * frontA;
                float strandB = exp(-pow((dCenter + sH * amp) / hWidth, 2.0)) * frontB;

                float strandBreak = 0.52 + 0.62 * streak1;
                float helixVis = lerp(0.46, 0.96, saturate(empMix * 0.78 + thunderMix));
                float helixMask = (strandA + strandB) * helixStrength * helixVis * strandBreak * pow(1.0 - tracerAge, 1.08);

                // Supersonic Mach compression diamond nodes right behind the bullet nose
                float machNode = pow(0.5 + 0.5 * sin(arcDist * 5.8 - _Phase * 28.0 + seed * 4.3), 3.2)
                               * exp(-distFromHead * 0.56) * smoothstep(0.04, 0.20, distFromHead)
                               * exp(-pow(absD / 0.11, 2.0))
                               * lerp(0.28, 0.85, saturate(empMix * 0.78 + thunderMix));

                float borderClean = smoothstep(1.0, 0.72, absD) * endFade;

                // High-craft Western Brass-Gold / Molten Incendiary / Thunderer Arc-Cyan HDR palettes
                float3 normOut  = float3(1.95, 0.92, 0.16);
                float3 normMid  = float3(2.90, 1.98, 0.62);
                float3 normCore = float3(3.65, 3.28, 2.35);

                float3 empOut   = float3(2.55, 0.36, 0.03);
                float3 empMid   = float3(3.45, 1.32, 0.14);
                float3 empCore  = float3(4.25, 3.55, 1.95);

                float3 thunOut  = float3(0.20, 0.72, 2.75);
                float3 thunMid  = float3(0.65, 2.25, 3.65);
                float3 thunCore = float3(3.55, 4.00, 4.45);

                float3 outCol  = lerp(lerp(normOut, empOut, empMix), thunOut, thunderMix);
                float3 midCol  = lerp(lerp(normMid, empMid, empMix), thunMid, thunderMix);
                float3 coreCol = lerp(lerp(normCore, empCore, empMix), thunCore, thunderMix);

                float energy = saturate(needleCore * (1.0 + 0.35 * spearhead) + machNode * 0.82 + sheath * 0.58 + helixMask * 0.76 + muzzleKick * sheath);
                float3 col = lerp(outCol, midCol, smoothstep(0.08, 0.50, energy));
                col = lerp(col, coreCol, smoothstep(0.60, 0.92, needleCore * 1.18 + machNode * 0.55 + spearhead * 0.28));

                float alpha = saturate((needleCore * 1.0 + sheath * 0.56 + helixMask * 0.78 + machNode * 0.68) * alive * borderClean * _Alpha);
                float dayNightGain = lerp(1.26, 0.88, night);
                return half4(col * (_Intensity * heatScale * dayNightGain), alpha);
            }
            #endif

            // -----------------------------------------------------------------
            // Mode 2: Soft Atmospheric 3D Supersonic Mach Vapor Cones (Alpha & Additive)
            // Uses smooth grazing-angle NdotV feathering so cones read as velvety vapor, never hard polygons!
            // uv0 = (u around cone 0..1, v along cone 0=tight nose..1=feathered rear skirt, normAge, seed)
            // color = (empMix, thunderMix, intensity, alpha)
            // -----------------------------------------------------------------
            #if defined(_BILLY_RING) || defined(BILLY_MODE_FALLBACK)
            half4 EvalMachCone(Varyings IN)
            {
                float u = IN.uv0.x;
                float v = IN.uv0.y;
                float age = saturate(IN.uv0.z);
                float seed = IN.uv0.w;

                float empMix = saturate(IN.color.r);
                float thunderMix = saturate(IN.color.g);
                float intensity = max(0.2, IN.color.b);
                float alphaIn = saturate(IN.color.a);
                float night = saturate(_MapNightShare);

                // Soften extreme grazing polygon silhouettes into atmospheric mist (zero hard triangle edges!)
                float3 viewDir = normalize(_WorldSpaceCameraPos - IN.posWS);
                float ndotv = abs(dot(normalize(IN.normalWS), viewDir));
                float silhouetteSoft = smoothstep(0.02, 0.42, ndotv);

                // Integer-wrapped streaky vapor noise torn backward along the cone skirt
                float2 nUv1 = float2(u * 4.0 + seed * 3.7, v * 1.45 - age * 1.65 + seed * 1.9);
                float4 pn1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nUv1);
                float2 nUv2 = float2(u * 7.0 - seed * 2.3, v * 2.60 - age * 2.40);
                float4 pn2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nUv2);

                // Feathered leading aerodynamic shock crest + wispy ragged trailing condensation tendrils
                float frontFade = smoothstep(0.0, 0.16, v);
                float backTaper = pow(smoothstep(1.0, 0.12, v), 1.55);
                float shockCrest = exp(-pow((v - 0.18) / lerp(0.15, 0.10, age), 2.0)) * (0.62 + 0.48 * pn1.g);

                // Break rear skirt into feathered wind-sheared vapor streaks rather than a flat ring edge
                float streakCut = saturate(pn1.g * 0.58 + pn2.a * 0.52);
                float raggedBack = smoothstep(lerp(0.18, 0.72, v), lerp(0.55, 1.05, v), streakCut + (1.0 - v) * 0.65);
                float ageDissolve = smoothstep(lerp(0.02, 0.62, pow(age, 1.2)), lerp(0.28, 0.96, pow(age, 1.2)), pn1.a * 0.55 + pn2.r * 0.55);
                float skirt = frontFade * backTaper * raggedBack * lerp(1.0, ageDissolve, smoothstep(0.12, 0.88, age));

                float lifeFade = smoothstep(0.0, 0.08, age) * pow(1.0 - age, 1.45);
                float coneMask = saturate((shockCrest * 0.58 + skirt * 0.85) * frontFade * smoothstep(1.0, 0.82, v) * silhouetteSoft);

                // Alpha-blended atmospheric condensation mist
                if (_DstBlend > 1.5)
                {
                    float3 normVapor = lerp(float3(0.26, 0.28, 0.32), float3(0.86, 0.85, 0.82), saturate(shockCrest + pn1.a * 0.35));
                    float3 empVapor  = lerp(float3(0.14, 0.12, 0.13), float3(0.84, 0.48, 0.20), saturate(shockCrest * 0.95 + (1.0 - age) * 0.35));
                    float3 thunVapor = lerp(float3(0.08, 0.20, 0.42), float3(0.74, 0.94, 1.00), saturate(shockCrest * 1.10 + pn1.a * 0.25));
                    float3 vCol = lerp(lerp(normVapor, empVapor, empMix), thunVapor, thunderMix);
                    float vAlpha = saturate(coneMask * lifeFade * alphaIn * _Alpha * lerp(0.54, 0.36, night));
                    return half4(vCol, vAlpha);
                }

                // Subtle additive aerodynamic gleam along the leading vapor crest (no harsh white tape!)
                float addMask = saturate((shockCrest * 0.72 + skirt * 0.32) * frontFade * smoothstep(1.0, 0.76, v) * silhouetteSoft);
                float3 normCol = lerp(float3(1.50, 1.05, 0.46), float3(2.45, 2.25, 1.85), smoothstep(0.25, 0.95, shockCrest));
                float3 empCol  = lerp(float3(2.35, 0.52, 0.06), float3(3.35, 2.45, 1.15), smoothstep(0.25, 0.95, shockCrest));
                float3 thunCol = lerp(float3(0.24, 1.18, 2.95), float3(2.75, 3.55, 4.15), smoothstep(0.25, 0.95, shockCrest));
                float3 col = lerp(lerp(normCol, empCol, empMix), thunCol, thunderMix);

                float addAlpha = saturate(addMask * lifeFade * alphaIn * _Alpha * lerp(0.56, 0.82, saturate(empMix * 0.65 + thunderMix)));
                return half4(col * (_Intensity * intensity * lerp(0.92, 0.74, night)), addAlpha);
            }
            #endif

            // -----------------------------------------------------------------
            // Mode 3: Velocity-Aligned Slipstream Gunpowder Embers (Additive)
            // uv0 = (u along length 0=tail..1=head, v across width, normAge, seed)
            // color = (empMix, thunderMix, intensity, alpha)
            // -----------------------------------------------------------------
            #if defined(_BILLY_SPARK) || defined(BILLY_MODE_FALLBACK)
            half4 EvalSpark(Varyings IN)
            {
                float u = IN.uv0.x;
                float v = IN.uv0.y;
                float age = saturate(IN.uv0.z);

                float empMix = saturate(IN.color.r);
                float thunderMix = saturate(IN.color.g);
                float intensity = max(0.2, IN.color.b);
                float alphaIn = saturate(IN.color.a);

                float dY = abs(v - 0.5) * 2.0;
                float widthEnv = lerp(0.14, 1.0, pow(saturate(u / 0.82), 0.68)) * smoothstep(1.0, 0.82, u);
                float radial = exp(-pow(dY / max(0.06, widthEnv * 0.58), 2.0));
                float along = smoothstep(0.0, 0.45, u) * smoothstep(1.0, 0.84, u);
                float core = exp(-pow(dY / max(0.04, widthEnv * 0.28), 2.0)) * smoothstep(0.42, 0.88, u) * smoothstep(1.0, 0.82, u);

                float life = pow(1.0 - age, 1.25);
                float mask = (radial * along * 0.88 + core * 1.15) * smoothstep(1.0, 0.74, dY);

                float3 normHot  = float3(2.95, 1.95, 0.45);
                float3 normCool = float3(1.85, 0.62, 0.06);
                float3 empHot   = float3(3.25, 1.48, 0.18);
                float3 empCool  = float3(2.35, 0.26, 0.02);
                float3 thunHot  = float3(0.45, 2.35, 3.35);
                float3 thunCool = float3(0.08, 0.72, 2.45);

                float3 hotCol  = lerp(lerp(normHot, empHot, empMix), thunHot, thunderMix);
                float3 coolCol = lerp(lerp(normCool, empCool, empMix), thunCool, thunderMix);
                float3 col = lerp(coolCol, hotCol, saturate((1.0 - age) * 0.70 + core * 0.55));
                col = lerp(col, float3(3.4, 3.1, 2.5), pow(saturate(core), 2.4) * (1.0 - age * 0.65) * 0.55);

                float alpha = saturate(mask * life * alphaIn * _Alpha);
                return half4(col * (_Intensity * intensity), alpha);
            }
            #endif

            half4 frag(Varyings IN) : SV_Target
            {
                #if defined(_BILLY_SMOKE)
                    return EvalSmoke(IN);
                #elif defined(_BILLY_TRACER)
                    return EvalTracer(IN);
                #elif defined(_BILLY_RING)
                    return EvalMachCone(IN);
                #elif defined(_BILLY_SPARK)
                    return EvalSpark(IN);
                #else
                    if (_Mode > 2.5) return EvalSpark(IN);
                    if (_Mode > 1.5) return EvalMachCone(IN);
                    if (_Mode > 0.5) return EvalTracer(IN);
                    return EvalSmoke(IN);
                #endif
            }
            ENDHLSL
        }
    }
}
