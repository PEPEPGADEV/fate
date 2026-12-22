Shader "Fbt/KiraBtdCosmos"
{
    Properties
    {
        _BgTex ("ASBR Swirl Marble (btd_bg01)", 2D) = "white" {}
        _Bg2Tex ("ASBR Cosmic Nebula Cloud (btd_bg02)", 2D) = "white" {}
        _StarTex ("ASBR Warp Streaks (btd_dust01)", 2D) = "black" {}
        // _CosmosParams = (Time, VortexStrength 0..1, RewindWarp 0..1, SpinAngle)
        _CosmosParams ("Time, VortexStrength, RewindWarp, SpinAngle", Vector) = (0, 1, 1, 0)
        _TunnelAxis ("Camera Forward Axis XYZ, Alpha", Vector) = (0, 0, 1, 1)
        _FlashColor ("Flash RGB, Amount", Color) = (1, 0.94, 0.88, 0)
    }
    SubShader
    {
        Tags { "Queue"="Background+50" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BgTex);   SAMPLER(sampler_BgTex);
            TEXTURE2D(_Bg2Tex);  SAMPLER(sampler_Bg2Tex);
            TEXTURE2D(_StarTex); SAMPLER(sampler_StarTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _CosmosParams;
                float4 _TunnelAxis;
                float4 _FlashColor;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 localDir   : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.localDir = v.positionOS;
                return o;
            }

            float hash31(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float3 hash33(float3 p3)
            {
                p3 = frac(p3 * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yxz + 33.33);
                return frac((p3.xxy + p3.yxx) * p3.zyx);
            }

            float noise3(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = hash31(i + float3(0,0,0));
                float n100 = hash31(i + float3(1,0,0));
                float n010 = hash31(i + float3(0,1,0));
                float n110 = hash31(i + float3(1,1,0));
                float n001 = hash31(i + float3(0,0,1));
                float n101 = hash31(i + float3(1,0,1));
                float n011 = hash31(i + float3(0,1,1));
                float n111 = hash31(i + float3(1,1,1));
                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);
                return lerp(lerp(nx00, nx10, f.y), lerp(nx01, nx11, f.y), f.z);
            }

            float fbm3(float3 p)
            {
                float v = 0.0;
                float a = 0.52;
                for (int k = 0; k < 4; k++)
                {
                    v += a * noise3(p);
                    p = p * 2.07 + float3(13.1, 7.7, 5.3);
                    a *= 0.50;
                }
                return v;
            }

            // Razor-sharp diamond starfield + delicate 4-point anime supergiant flares (clean HDR contrast against obsidian void!)
            float3 StarField(float3 dir, float scale, float density, float time, float flareAmt)
            {
                float3 p = dir * scale;
                float3 id = floor(p);
                float3 f = frac(p) - 0.5;
                float3 rnd = hash33(id);
                float present = step(1.0 - density, rnd.z);
                float3 dVec = f - (rnd - 0.5) * 0.64;
                float d = length(dVec);

                float core = exp2(-d * d * 340.0);
                float halo = exp2(-d * 24.0) * 0.14;
                float twinkle = 0.70 + 0.30 * sin(time * (2.5 + rnd.x * 6.0) + rnd.y * 62.0);

                // Jewel Planck star temperatures: electric ice-blue, pure diamond, warm gold, amethyst rose
                float3 tint = lerp(float3(0.42, 0.74, 1.35), float3(1.30, 0.94, 0.45), rnd.x);
                tint = lerp(tint, float3(1.22, 0.38, 1.28), step(0.80, rnd.y));
                tint = lerp(tint, float3(0.42, 1.25, 1.32), step(0.89, rnd.x));

                float isGiant = step(0.88, rnd.x) * flareAmt;
                float spike = (exp2(-abs(dVec.x) * 64.0 - abs(dVec.y) * 11.0)
                             + exp2(-abs(dVec.y) * 64.0 - abs(dVec.x) * 11.0)) * exp2(-d * 8.5) * isGiant * 0.95;

                return tint * (core * 1.75 + halo + spike) * present * twinkle;
            }

            // High-Contrast Hubble / JoJo Part 4 Multi-Color Spiral Galaxy:
            // compact incandescent gold nucleus, saturated blue/cyan/violet arms, sharp dark dust lanes, sparkling H-alpha knots!
            float3 RichSpiralGalaxy(
                float3 dir, float3 centerDir, float3 upHint,
                float angSize, float tiltY, float spin,
                float3 coreCol, float3 armCol, float3 knotCol)
            {
                float3 fwd = normalize(centerDir);
                float3 right = normalize(cross(upHint, fwd));
                float3 up = cross(fwd, right);
                float align = dot(dir, fwd);
                if (align <= 0.18) return 0;

                float2 lp = float2(dot(dir, right), dot(dir, up)) / angSize;
                lp.y *= tiltY;
                float r = length(lp);
                if (r > 2.2) return 0;

                float a = atan2(lp.y, lp.x);
                float logR = log(max(r, 0.025));

                // Swirling multi-arm logarithmic spiral + turbulent star-cloud breakups
                float turb = fbm3(float3(lp * 2.5, spin * 0.10)) - 0.5;
                float spMain = sin(a * 2.0 - logR * 5.8 + spin + turb * 1.25);
                float spSub  = sin(a * 4.0 - logR * 9.5 + spin * 1.28 + turb * 1.9);
                float arms   = pow(saturate(spMain * 0.5 + 0.5), 2.35) * 1.05
                             + pow(saturate(spSub  * 0.5 + 0.5), 3.20) * 0.52;

                // Deep dark cosmic dust lanes carving crisp silhouette between luminous spiral arms!
                float dustWave = sin(a * 2.0 - logR * 5.8 + spin - 0.78 + turb * 1.35);
                float dustCut = 1.0 - pow(saturate(dustWave * 0.5 + 0.5), 2.4) * 0.84;

                float disk      = exp2(-r * r * 1.75);
                float outerHalo = exp2(-r * r * 0.72) * 0.16;
                float bulge     = exp2(-r * r * 16.0);
                float nucleus   = exp2(-r * r * 88.0);

                // Hot magenta/gold H-alpha star-forming nebulae + sparkling diamond arm stars
                float knotN = pow(saturate(noise3(float3(lp * 8.2 + float2(spin * 0.18, -spin * 0.14), 2.3))), 4.8);
                float starSprinkle = pow(saturate(noise3(float3(lp * 20.0, 7.1))), 8.5) * arms * disk;

                float3 col = float3(1.95, 1.70, 1.25) * nucleus * 1.15
                           + coreCol * bulge * 0.92
                           + armCol * (arms * disk * dustCut * 1.38 + outerHalo * dustCut)
                           + knotCol * knotN * arms * disk * 2.25
                           + float3(1.5, 1.75, 2.2) * starSprinkle * 2.10;

                return col * smoothstep(0.18, 0.52, align);
            }

            // Crisp Regal Cosmic Time-Rewind Astrolabe Rings & Backward Clock-Hand Beams (gold & electric cyan, zero fog!)
            float3 CosmicTimeChronometer(float3 dir, float3 axis, float3 sideX, float3 sideY, float spin, float warp)
            {
                float align = dot(dir, axis);
                if (align <= 0.35 || warp <= 0.15) return 0;

                float2 p = float2(dot(dir, sideX), dot(dir, sideY)) / max(0.35, align);
                float r = length(p);
                float ang = atan2(p.y, p.x);

                // Razor-thin celestial gold/cyan astrolabe rings + subtle contracting time ripple
                float r1 = exp2(-pow((r - 0.28) * 68.0, 2.0));
                float r2 = exp2(-pow((r - 0.54) * 58.0, 2.0));
                float r3 = exp2(-pow((r - 0.80) * 44.0, 2.0));
                float rippleR = frac(1.0 - spin * 0.16) * 0.98;
                float ripple = exp2(-pow((r - rippleR) * 28.0, 2.0)) * smoothstep(0.98, 0.18, rippleR);

                // 12 crisp golden hour markers + 60 fine ticks along the celestial clock face
                float hrTicks = pow(saturate(cos((ang + spin * 0.18) * 12.0)), 54.0) * exp2(-pow((r - 0.54) * 22.0, 2.0));
                float mnTicks = pow(saturate(cos((ang + spin * 0.18) * 60.0)), 36.0) * exp2(-pow((r - 0.54) * 44.0, 2.0)) * 0.42;

                // Two crisp counter-clockwise light-beam clock hands with sleek comet trails
                float hAng1 = frac((ang + spin * 1.25) / 6.2831853);
                float d1 = min(hAng1, 1.0 - hAng1);
                float hand1 = exp2(-d1 * d1 * 4800.0) * smoothstep(0.03, 0.08, r) * smoothstep(0.55, 0.48, r);
                float trail1 = exp2(-hAng1 * 10.0) * smoothstep(0.05, 0.14, r) * smoothstep(0.54, 0.42, r) * 0.16;

                float hAng2 = frac((ang + spin * 0.32) / 6.2831853);
                float d2 = min(hAng2, 1.0 - hAng2);
                float hand2 = exp2(-d2 * d2 * 3600.0) * smoothstep(0.03, 0.08, r) * smoothstep(0.32, 0.26, r);

                float3 col = float3(0.52, 0.16, 1.20) * (r1 * 0.35 + r2 * 0.48 + r3 * 0.28)
                           + float3(0.20, 0.82, 1.55) * (ripple * 0.42 + hand1 * 0.95 + trail1 * 0.45)
                           + float3(1.55, 1.08, 0.34) * (hrTicks * 1.05 + mnTicks + hand2 * 0.85);
                return col * smoothstep(0.15, 0.62, warp) * smoothstep(0.35, 0.65, align);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float time   = _CosmosParams.x;
                float vortex = saturate(_CosmosParams.y);
                float warp   = saturate(_CosmosParams.z);
                float spin   = _CosmosParams.w;
                float masterAlpha = saturate(_TunnelAxis.w);
                if (masterAlpha <= 0.002) discard;

                float3 dir = normalize(i.localDir);
                float3 axis = normalize(_TunnelAxis.xyz + float3(0, 0, 1e-5));
                float3 upRef = abs(axis.y) < 0.95 ? float3(0, 1, 0) : float3(1, 0, 0);
                float3 sideX = normalize(cross(upRef, axis));
                float3 sideY = cross(axis, sideX);

                // Majestic slow backward cosmic rotation (~35 deg total so Hero Galaxies stay framed cleanly all flight!)
                float rotAng = -spin * 0.045;
                float cs = cos(rotAng);
                float sn = sin(rotAng);
                float3 rDir = sideX * (dot(dir, sideX) * cs - dot(dir, sideY) * sn)
                            + sideY * (dot(dir, sideX) * sn + dot(dir, sideY) * cs)
                            + axis  * dot(dir, axis);

                // 1. TRUE DEEP VELVET OBSIDIAN SPACE VOID (high contrast makes galaxies & nebulae glow like jewels!)
                float3 bg = lerp(float3(0.003, 0.002, 0.015), float3(0.001, 0.001, 0.006), saturate(abs(rDir.y) * 1.1));

                // 2. SCULPTED HIGH-CONTRAST HUBBLE NEBULAE (deep black dust rifts between vivid cobalt/amethyst/magenta/cyan/gold pillars!)
                float n1 = fbm3(rDir * 2.5 + float3(0.0, spin * 0.025, 0.0));
                float n2 = fbm3(rDir * 5.2 + float3(n1 * 1.5, -spin * 0.03, 2.7));
                float n3 = fbm3(rDir * 9.5 + float3(-n2 * 1.2, 4.1, spin * 0.02));
                float mwBand = exp2(-pow(rDir.y * 0.68 - rDir.x * 0.52 + (n1 - 0.5) * 0.60, 2.0) * 5.2);

                float2 sphUv = float2(atan2(rDir.z, rDir.x) / 6.2831853 + 0.5, asin(clamp(rDir.y, -1.0, 1.0)) / 3.1415926 + 0.5);
                float3 bg2Irid = pow(saturate(SAMPLE_TEXTURE2D_LOD(_Bg2Tex, sampler_Bg2Tex, sphUv * float2(2.0, 1.0) + float2(spin * 0.012, 0.0), 1.0).rgb), 2.1);

                // High threshold -> 55% pure dark space void + 45% dramatic sculpted glowing cosmic clouds!
                float nebCore = smoothstep(0.46, 0.80, n1 * 0.62 + n2 * 0.44);
                float nebRidge = pow(saturate(1.0 - abs(n2 - 0.54) * 5.2), 2.8) * smoothstep(0.36, 0.68, n1);
                float darkRift = 1.0 - smoothstep(0.50, 0.74, n3) * (0.45 + mwBand * 0.48);

                float3 nebCol = float3(0.03, 0.11, 0.58) * nebCore * 0.58                       // Deep Cobalt Sapphire
                              + float3(0.38, 0.05, 0.82) * pow(nebCore, 1.6) * (0.35 + mwBand * 0.75) // Royal Amethyst Pillars
                              + float3(1.05, 0.10, 0.58) * nebRidge * (0.48 + mwBand * 0.72)    // Hot Magenta Ionization Front
                              + float3(0.06, 0.78, 1.18) * pow(saturate(n2 - 0.48), 2.4) * 1.35 // Electric Cyan Stellar Nursery
                              + float3(1.25, 0.78, 0.22) * pow(nebRidge, 2.4) * mwBand * 0.85   // Molten Gold Dust Rim
                              + bg2Irid * nebCore * 0.22;
                bg += nebCol * darkRift * (0.62 + warp * 0.55);

                // 3. TEN JEWEL-LIKE MULTI-COLOR SPIRAL GALAXIES aligned directly to ASBR Cosmos, Cut, Ecstasy & Triumph camera cones!
                float galVis = 0.78 + warp * 0.55;
                // Hero 1 (Cut 5 & 6 center-right): Grand Andromeda Gold-Sapphire Super-Spiral!
                bg += RichSpiralGalaxy(rDir, normalize(float3( 0.64,  0.46, -0.61)), float3(0.22, 1, 0.1), 0.36, 1.65, -spin * 0.42,
                    float3(1.70, 1.18, 0.42), float3(0.14, 0.52, 1.55), float3(1.55, 0.28, 0.92)) * galVis;
                // Hero 2 (Cut 5 & 7 lower-left): Vivid Rose-Amethyst-Gold Whirlpool Spiral!
                bg += RichSpiralGalaxy(rDir, normalize(float3( 0.22,  0.12, -0.97)), float3(-0.32, 1, 0), 0.30, 1.80, -spin * 0.54 + 1.4,
                    float3(1.65, 0.98, 0.72), float3(0.88, 0.14, 1.45), float3(1.50, 0.82, 0.24)) * galVis;
                // Hero 3 (Cut 6 Ecstasy & Click high-left): Electric Cyan-Sapphire Spiral!
                bg += RichSpiralGalaxy(rDir, normalize(float3( 0.20,  0.66, -0.72)), float3(1, 0.1, 0), 0.28, 1.60, -spin * 0.48 + 2.5,
                    float3(1.42, 1.30, 0.88), float3(0.08, 0.86, 1.58), float3(1.15, 0.26, 1.48)) * galVis;
                // Hero 4 (Cut 7 Hyperspace Plunge center-right): Crimson-Gold Edge-On Sombrero Galaxy!
                bg += RichSpiralGalaxy(rDir, normalize(float3( 0.68,  0.04, -0.73)), float3(0.15, 1, 0), 0.24, 2.35, -spin * 0.60 + 0.9,
                    float3(1.75, 1.08, 0.38), float3(1.18, 0.20, 0.72), float3(0.22, 0.88, 1.42)) * galVis;
                // Hero 5 (Cut 5/7 Deep Center): Compact Jewel Sapphire-Cyan Distant Spiral!
                bg += RichSpiralGalaxy(rDir, normalize(float3( 0.42,  0.26, -0.87)), float3(-0.2, 0.7, 0.6), 0.17, 1.72, -spin * 0.68 + 3.8,
                    float3(1.55, 1.35, 0.90), float3(0.20, 0.68, 1.52), float3(1.45, 0.32, 1.05)) * galVis;
                // Hero 6 (Cut 0 & 1 Kosaku + Killer Queen entrance): Dramatic Violet-Gold Spiral!
                bg += RichSpiralGalaxy(rDir, normalize(float3(-0.24,  0.46, -0.85)), float3(0.1, 1, 0), 0.32, 1.82, -spin * 0.40 + 0.7,
                    float3(1.55, 1.12, 0.55), float3(0.48, 0.22, 1.45), float3(1.38, 0.34, 0.88)) * galVis;
                // Hero 7 (Cut 8 Solo Kosaku Triumph Landing!): Grand Sapphire-Magenta Andromeda behind Kosaku!
                bg += RichSpiralGalaxy(rDir, normalize(float3(-0.84,  0.46, -0.29)), float3(0.15, 1, 0.1), 0.34, 1.75, -spin * 0.45 + 1.9,
                    float3(1.62, 1.18, 0.52), float3(0.18, 0.58, 1.52), float3(1.42, 0.28, 1.05)) * galVis;
                // Surrounding 360° Galaxies for wide camera pans
                bg += RichSpiralGalaxy(rDir, normalize(float3(-0.72,  0.16, -0.67)), float3(-0.2, 1, 0), 0.24, 1.85, -spin * 0.52 + 2.9,
                    float3(1.45, 1.05, 1.25), float3(0.24, 0.54, 1.42), float3(1.25, 0.28, 1.08)) * galVis;
                bg += RichSpiralGalaxy(rDir, normalize(float3( 0.35,  0.24,  0.90)), float3(0, 1, 0), 0.34, 1.78, -spin * 0.44 + 0.3,
                    float3(1.60, 1.18, 0.58), float3(0.32, 0.44, 1.42), float3(1.35, 0.35, 0.95)) * galVis;
                bg += RichSpiralGalaxy(rDir, normalize(float3(-0.42,  0.18,  0.89)), float3(-0.2, 1, 0), 0.26, 1.95, -spin * 0.58 + 2.2,
                    float3(1.50, 0.98, 1.25), float3(0.82, 0.24, 1.35), float3(0.35, 0.90, 1.40)) * galVis;

                // 4. Multi-Layer Crystalline Diamond Starfield + Anime Supergiant 4-Point Flares!
                float3 stars = StarField(rDir, 30.0, 0.20, time, 1.0)
                             + StarField(rDir, 64.0, 0.22, time * 1.25, 0.45) * 0.82
                             + StarField(rDir, 122.0, 0.19, time * 1.55, 0.0) * 0.58
                             + StarField(rDir, 200.0, 0.17, time * 1.85, 0.0) * 0.36;
                bg += stars * (0.95 + warp * 0.45);

                // 5. TASTEFUL OUTER PERIPHERAL SPACE-TIME VORTEX FRAME (central 50% stays CRYSTAL CLEAR for Galaxies & Stars!)
                // Deep jewel indigo/amethyst/cyan swirling ribbons strictly around screen rim — ZERO pastel white fog, ZERO walls!
                if (vortex > 0.01)
                {
                    float px = dot(dir, sideX);
                    float py = dot(dir, sideY);
                    float pz = dot(dir, axis);
                    float theta = atan2(py, px);
                    float rad = acos(clamp(pz, -1.0, 1.0));

                    float invR = 1.0 / max(0.22, rad);
                    float swirlTheta = theta / 6.2831853 + 0.5 + rad * 0.45 - spin * 0.06;
                    float2 tunUv1 = float2(swirlTheta * 2.0, invR * 0.38 - time * 0.46);
                    float2 tunUv2 = float2(swirlTheta * 3.0 + 0.31, invR * 0.28 - time * 0.30);

                    float sw1 = SAMPLE_TEXTURE2D_LOD(_BgTex, sampler_BgTex, tunUv1, 0.5).r;
                    float sw2 = SAMPLE_TEXTURE2D_LOD(_BgTex, sampler_BgTex, tunUv2, 0.5).r;
                    float3 irid2 = pow(saturate(SAMPLE_TEXTURE2D_LOD(_Bg2Tex, sampler_Bg2Tex, float2(swirlTheta * 1.0, invR * 0.20 - time * 0.20), 1.0).rgb), 1.9);

                    // Sharp narrow veins only (high power = deep dark gaps showing stars & galaxies through the vortex!)
                    float vein = pow(saturate(1.0 - sw1), 3.6) * 0.85 + pow(saturate(1.0 - sw2), 4.2) * 0.48;
                    float peripheralMask = smoothstep(0.52, 1.18, rad) * (1.0 - smoothstep(1.70, 2.30, rad));
                    float3 vortexCol = lerp(float3(0.14, 0.04, 0.72), float3(0.75, 0.10, 0.78), smoothstep(0.18, 0.82, vein));
                    vortexCol = lerp(vortexCol, irid2 * 0.95 + float3(0.08, 0.58, 1.15) * 0.35, 0.42);

                    float4 dSamp = SAMPLE_TEXTURE2D_LOD(_StarTex, sampler_StarTex, float2(swirlTheta * 6.0, invR * 0.72 - time * 1.75), 0.5);
                    float dustNeedles = pow(saturate(dSamp.r * dSamp.a), 1.8) * peripheralMask;

                    bg += vortexCol * vein * peripheralMask * vortex * 0.46;
                    bg += lerp(float3(0.32, 0.72, 1.40), float3(1.30, 0.86, 0.28), frac(swirlTheta * 9.0)) * dustNeedles * vortex * 0.42;
                }

                // 6. Regal Cosmic Chronometer + Luminous Singularity Vortex Throat centered on _TunnelAxis (seen straight down the 3D tunnel!)
                bg += CosmicTimeChronometer(dir, axis, sideX, sideY, spin, warp);
                if (warp > 0.05)
                {
                    float throatAlign = dot(dir, axis);
                    if (throatAlign > 0.72)
                    {
                        float angRad = acos(clamp(throatAlign, -1.0, 1.0));
                        float pxT = dot(dir, sideX);
                        float pyT = dot(dir, sideY);
                        float thetaT = atan2(pyT, pxT);
                        float swirlArms = pow(saturate(sin(thetaT * 3.0 - log(max(angRad, 0.006)) * 5.5 - spin * 1.4) * 0.5 + 0.5), 2.2);
                        float corePin = exp2(-angRad * angRad * 1150.0);
                        float innerRing = exp2(-pow((angRad - 0.065) * 34.0, 2.0));
                        float outerHalo = exp2(-angRad * angRad * 72.0);
                        float3 throatCol = float3(2.10, 1.92, 1.65) * corePin * 1.35
                                         + float3(0.45, 0.92, 1.65) * innerRing * 0.85
                                         + lerp(float3(0.55, 0.14, 1.35), float3(1.15, 0.35, 1.25), swirlArms) * outerHalo * (0.45 + swirlArms * 0.85);
                        bg += throatCol * smoothstep(0.05, 0.45, warp);
                    }
                }

                // 7. Delicate Peripheral Star-Warp Needles (never blurring center galaxies!)
                if (warp > 0.02)
                {
                    float px = dot(dir, sideX);
                    float py = dot(dir, sideY);
                    float pz = dot(dir, axis);
                    float theta = atan2(py, px);
                    float rad = acos(clamp(pz, -1.0, 1.0));
                    float band = smoothstep(0.46, 0.92, rad) * (1.0 - smoothstep(1.38, 1.85, rad));
                    float lane = (theta / 6.2831853 + 0.5) * 110.0;
                    float lIdx = floor(lane);
                    float lFrac = abs(frac(lane) - 0.5) * 2.0;
                    float lRnd = hash31(float3(lIdx, 13.7, 5.1));
                    float thin = exp2(-lFrac * lFrac * (95.0 + lRnd * 65.0));
                    float dash = smoothstep(0.56, 0.97, sin(rad * 18.0 + time * (14.0 + lRnd * 14.0) + lRnd * 28.0) * 0.5 + 0.5);
                    float3 sCol = lerp(float3(0.28, 0.72, 1.42), float3(1.32, 0.90, 0.30), lRnd);
                    sCol = lerp(sCol, float3(1.12, 0.24, 1.32), step(0.68, lRnd));
                    bg += sCol * thin * dash * band * warp * 0.48;
                }

                // Deep high-contrast filmic curve: preserves velvet pitch-black void while letting galaxies & stars shine!
                bg = bg / (1.0 + bg * 0.32);
                float flashAmt = saturate(_FlashColor.a);
                bg = lerp(bg, _FlashColor.rgb, flashAmt);
                return half4(bg, masterAlpha);
            }
            ENDHLSL
        }
    }
}
