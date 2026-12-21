Shader "Fbt/KiraBtdCosmos"
{
    Properties
    {
        _BgTex ("ASBR Swirl Marble (btd_bg01)", 2D) = "white" {}
        _Bg2Tex ("ASBR Cosmic Nebula Cloud (btd_bg02)", 2D) = "white" {}
        _StarTex ("ASBR Warp Streaks (btd_dust01)", 2D) = "black" {}
        // _CosmosParams = (Time, Mode: 0=OuterSpaceDome 1=Asbr90mTunnel, RewindWarp 0..1, SpinAngle)
        _CosmosParams ("Time, Mode, RewindWarp, SpinAngle", Vector) = (0, 0, 1, 0)
        _TunnelAxis ("Galaxy/Tunnel Axis XYZ, Alpha", Vector) = (0, 0, 1, 1)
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
                float2 uv         : TEXCOORD1;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.localDir = v.positionOS;
                o.uv = v.uv;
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

            // Razor-sharp 1-pixel pinpoint stars calibrated for Linear color space + URP Bloom!
            float3 PinpointStars(float3 dir, float scale, float density, float time)
            {
                float3 p = dir * scale;
                float3 id = floor(p);
                float3 f = frac(p) - 0.5;
                float3 rnd = hash33(id);
                float present = step(1.0 - density, rnd.z);
                float3 off = (rnd - 0.5) * 0.65;
                float d = length(f - off);
                float core = exp2(-d * d * 260.0);
                float halo = exp2(-d * 24.0) * 0.14;
                float twinkle = 0.72 + 0.28 * sin(time * (2.6 + rnd.x * 5.4) + rnd.y * 50.0);
                float3 tint = lerp(float3(0.68, 0.86, 1.05), float3(1.05, 0.88, 0.58), rnd.x);
                tint = lerp(tint, float3(1.00, 0.54, 1.08), step(0.80, rnd.y));
                return tint * (core * 1.85 + halo) * present * twinkle;
            }

            // Majestic JoJo Part 4 deep-space Spiral Galaxy (luminous golden bulge, sapphire-amethyst arms, dark dust lanes).
            float3 GrandSpiralGalaxy(float3 dir, float3 centerDir, float3 upHint, float angSize, float tiltY, float spin, float3 coreCol, float3 armCol)
            {
                float3 fwd = normalize(centerDir);
                float3 right = normalize(cross(upHint, fwd));
                float3 up = cross(fwd, right);
                float align = dot(dir, fwd);
                if (align <= 0.12) return 0;

                float2 lp = float2(dot(dir, right), dot(dir, up)) / angSize;
                lp.y *= tiltY;
                float r = length(lp);
                if (r > 2.2) return 0;

                float a = atan2(lp.y, lp.x);
                float logR = log(max(r, 0.025));
                float sp1 = sin(a * 2.0 - logR * 5.4 + spin);
                float sp2 = sin(a * 4.0 - logR * 9.0 + spin * 1.35 + 0.8);
                float arms = pow(saturate(sp1 * 0.5 + 0.5), 2.1) * 0.90
                           + pow(saturate(sp2 * 0.5 + 0.5), 3.2) * 0.42;
                float dust = 0.42 + 0.58 * sin(a * 3.0 - logR * 6.8 + spin + 1.5);
                float disk = exp2(-r * r * 1.65);
                float bulge = exp2(-r * r * 14.0);
                float nucleus = exp2(-r * r * 62.0);
                // Crisp star-forming knots sparkling along the spiral arms
                float knots = pow(saturate(sin(a * 11.0 - logR * 15.0 + spin * 1.5) * 0.5 + 0.5), 6.0) * arms * disk;

                float3 col = coreCol * (nucleus * 2.15 + bulge * 0.85)
                           + armCol * (arms * disk * dust * 1.25 + disk * 0.12)
                           + float3(1.15, 0.96, 1.30) * knots * 0.65;
                return col * smoothstep(0.14, 0.50, align);
            }

            // Sleek ethereal cosmic time-rewind orbital rings & delicate sweeping clock-hand light rays in deep space!
            float3 CosmicTimeRipples(float3 dir, float3 axis, float3 sideX, float3 sideY, float spin, float warp)
            {
                float align = dot(dir, axis);
                if (align <= 0.35 || warp <= 0.20) return 0;

                float2 p = float2(dot(dir, sideX), dot(dir, sideY)) / max(0.35, align);
                float r = length(p);
                float ang = atan2(p.y, p.x);

                // 3 razor-thin translucent orbital time rings pulsing backward
                float r1 = exp2(-pow((r - 0.32) * 44.0, 2.0));
                float r2 = exp2(-pow((r - 0.56) * 38.0, 2.0));
                float r3 = exp2(-pow((r - 0.84) * 30.0, 2.0));
                // 12 delicate celestial hour-tick glints on ring 2
                float ticks = pow(saturate(cos((ang + spin * 0.25) * 12.0)), 36.0) * exp2(-pow((r - 0.56) * 14.0, 2.0));

                // Two delicate backward-sweeping light-ray clock hands (ethereal cyan-gold, NOT chunky clipart!)
                float hAng1 = frac((ang + spin * 1.45) / 6.2831853);
                float d1 = min(hAng1, 1.0 - hAng1);
                float hand1 = exp2(-d1 * d1 * 2800.0) * smoothstep(0.04, 0.08, r) * smoothstep(0.58, 0.50, r);
                float trail1 = exp2(-hAng1 * 8.0) * smoothstep(0.06, 0.12, r) * smoothstep(0.56, 0.44, r) * 0.22;

                float hAng2 = frac((ang + spin * 0.36) / 6.2831853);
                float d2 = min(hAng2, 1.0 - hAng2);
                float hand2 = exp2(-d2 * d2 * 2000.0) * smoothstep(0.04, 0.08, r) * smoothstep(0.34, 0.28, r);

                float3 ringCol = float3(0.58, 0.24, 1.15) * (r1 * 0.32 + r2 * 0.42 + r3 * 0.24)
                               + float3(1.15, 0.86, 0.42) * (ticks * 0.55 + hand2 * 0.50)
                               + float3(0.62, 0.88, 1.35) * (hand1 * 0.65 + trail1 * 0.45);
                return ringCol * smoothstep(0.20, 0.72, warp) * smoothstep(0.35, 0.68, align);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float time = _CosmosParams.x;
                float mode = _CosmosParams.y;
                float warp = saturate(_CosmosParams.z);
                float spin = _CosmosParams.w;
                float masterAlpha = saturate(_TunnelAxis.w);
                if (masterAlpha <= 0.002) discard;

                // ── MODE 1: REAL ASBR 90-METER 3D SWIRLING COSMIC TUNNEL (4kwk01_eff_bg01.001) ──
                // Rendered at Background+80 (BEHIND Kira & Killer Queen, OVER the Deep-Space Galaxy Dome)!
                // Dark troughs stay deeply translucent so Spiral Galaxies & Pinpoint Stars shine RIGHT THROUGH!
                if (mode > 0.5)
                {
                    float2 uv1 = float2(i.uv.x * 2.0 - spin * 0.14, i.uv.y * 2.4 - time * 0.58);
                    float2 uv2 = float2(i.uv.x * 1.5 + spin * 0.09, i.uv.y * 1.8 - time * 0.40);
                    float rawSwirl = SAMPLE_TEXTURE2D(_BgTex, sampler_BgTex, uv1).r;
                    float rawSwirl2 = SAMPLE_TEXTURE2D(_BgTex, sampler_BgTex, uv2 * 1.3).r;
                    float3 cloudCol = SAMPLE_TEXTURE2D(_Bg2Tex, sampler_Bg2Tex, float2(i.uv.x + spin * 0.07, i.uv.y * 1.4 - time * 0.28)).rgb;

                    // Crisp JoJo psychedelic marble veins (transparent cosmic windows in dark troughs!)
                    float vein = pow(saturate(1.0 - rawSwirl), 2.4);
                    float vein2 = pow(saturate(1.0 - rawSwirl2), 3.0);
                    float fil = saturate(vein * 0.82 + vein2 * 0.48);

                    // Luminous royal amethyst / sapphire / iridescent magenta ribbons from authentic ASBR btd_bg02!
                    float3 baseTint = lerp(float3(0.08, 0.02, 0.30), float3(0.55, 0.10, 0.78), smoothstep(0.18, 0.82, fil));
                    float3 irid = pow(saturate(cloudCol), 1.35);
                    float3 tunnelRgb = lerp(baseTint, baseTint * 0.40 + irid * 0.92, 0.62) * (0.18 + fil * 1.25);

                    // Sharp golden-cyan-violet cosmic rewind warp needles streaming along the 90m tunnel wall!
                    float2 dustUv = float2(i.uv.x * 5.0 - spin * 0.18, i.uv.y * 7.0 - time * 2.5);
                    float4 dSamp = SAMPLE_TEXTURE2D(_StarTex, sampler_StarTex, dustUv);
                    float dustStreak = pow(saturate(dSamp.r * dSamp.a), 1.25);
                    tunnelRgb += lerp(float3(0.72, 0.80, 1.40), float3(1.25, 0.88, 0.40), frac(i.uv.x * 7.0)) * dustStreak * (0.55 + warp * 0.95);

                    // Keep dark troughs ~6% opaque so deep-space Galaxies & Stars shine unmistakably right through!
                    float alpha = saturate(0.06 + fil * 0.48 + dustStreak * 0.50) * masterAlpha;
                    tunnelRgb = tunnelRgb / (1.0 + tunnelRgb * 0.32);
                    float flashAmt = saturate(_FlashColor.a);
                    tunnelRgb = lerp(tunnelRgb, _FlashColor.rgb, flashAmt);
                    return half4(tunnelRgb, alpha);
                }

                // ── MODE 0: 360° TRUE PITCH-BLACK DEEP-SPACE COSMIC UNIVERSE DOME ──
                float3 dir = normalize(i.localDir);
                float3 axis = normalize(_TunnelAxis.xyz + float3(0, 0, 1e-5));
                float3 upRef = abs(axis.y) < 0.95 ? float3(0, 1, 0) : float3(1, 0, 0);
                float3 sideX = normalize(cross(upRef, axis));
                float3 sideY = cross(axis, sideX);

                // Rotate the cosmos smoothly counter-clockwise during Bites the Dust time rewind!
                float rotAng = -spin * 0.14;
                float cs = cos(rotAng);
                float sn = sin(rotAng);
                float3 rDir = sideX * (dot(dir, sideX) * cs - dot(dir, sideY) * sn)
                            + sideY * (dot(dir, sideX) * sn + dot(dir, sideY) * cs)
                            + axis  * dot(dir, axis);

                // 1. True deep obsidian outer space
                float3 bg = lerp(float3(0.005, 0.0018, 0.018), float3(0.001, 0.0005, 0.006), saturate(abs(rDir.y) * 1.1));

                // 2. Sweeping Milky Way & Real ASBR btd_bg02 Iridescent Cosmic Nebula Clouds
                float2 sphUv = float2(atan2(rDir.z, rDir.x) / 6.2831853 + 0.5, asin(clamp(rDir.y, -1.0, 1.0)) / 3.1415926 + 0.5);
                float rawNeb = SAMPLE_TEXTURE2D(_BgTex, sampler_BgTex, sphUv * float2(3.0, 2.0) + float2(-spin * 0.035, 0.0)).r;
                float3 bg2 = pow(saturate(SAMPLE_TEXTURE2D(_Bg2Tex, sampler_Bg2Tex, sphUv * float2(2.0, 1.5) + float2(spin * 0.025, 0.0)).rgb), 1.65);
                float nebMask = pow(saturate(1.0 - rawNeb), 2.5);
                float mw = exp2(-pow(rDir.y * 0.78 - rDir.x * 0.52 + (nebMask - 0.3) * 0.32, 2.0) * 5.2);
                bg += (float3(0.09, 0.025, 0.28) + bg2 * 0.24) * (mw * 0.58 + nebMask * 0.22) * (0.38 + warp * 0.72);

                // 3. GRAND SPIRAL GALAXIES placed deliberately across the real ASBR camera sightlines (+0.45, +0.25, -0.84) + all 360°!
                float galVis = 0.55 + warp * 0.85;
                // Hero galaxy dead in the ASBR Cosmos cone (+0.42, +0.28, -0.86) — grand tilted sapphire-gold Milky Way spiral!
                float3 gHero1 = GrandSpiralGalaxy(rDir, normalize(float3( 0.44,  0.34, -0.83)), float3(0.25, 1, 0.1), 0.36, 1.75, -spin * 0.62,
                    float3(1.55, 1.18, 0.68), float3(0.28, 0.45, 1.30));
                // Companion rose-violet spiral tucked slightly lower-left of the Cosmos cone (+0.16, +0.10, -0.98)
                float3 gHero2 = GrandSpiralGalaxy(rDir, normalize(float3( 0.12,  0.08, -0.99)), float3(-0.3, 1, 0), 0.26, 1.95, -spin * 0.78 + 1.4,
                    float3(1.40, 0.92, 1.30), float3(0.88, 0.22, 1.15));
                // High golden-cyan galaxy visible in close-up ecstasy / fist click (+0.52, +0.58, -0.63)
                float3 gHero3 = GrandSpiralGalaxy(rDir, normalize(float3( 0.52,  0.58, -0.63)), float3(-0.2, 0.6, 1), 0.28, 1.65, -spin * 0.70 + 2.5,
                    float3(1.35, 1.12, 0.75), float3(0.18, 0.68, 1.25));
                // Galaxies covering Cut, Victim/Blast, and Triumph Landing (-X/+Z/back)
                float3 gBack1 = GrandSpiralGalaxy(rDir, normalize(float3(-0.08,  0.35, -0.93)), float3(0, 1, 0), 0.34, 1.85, -spin * 0.55 + 0.7,
                    float3(1.35, 1.05, 0.65), float3(0.55, 0.22, 1.10));
                float3 gBack2 = GrandSpiralGalaxy(rDir, normalize(float3(-0.78,  0.22, -0.58)), float3(0.2, 1, 0), 0.32, 1.80, -spin * 0.65 + 1.9,
                    float3(1.30, 0.98, 1.25), float3(0.32, 0.38, 1.15));
                float3 gBack3 = GrandSpiralGalaxy(rDir, normalize(float3( 0.35,  0.22,  0.91)), float3(0, 1, 0), 0.36, 1.80, -spin * 0.58 + 0.3,
                    float3(1.40, 1.08, 0.62), float3(0.38, 0.24, 1.12));
                bg += (gHero1 + gHero2 + gHero3 + gBack1 + gBack2 + gBack3) * galVis;

                // 4. Thousands of RAZOR-SHARP 1-pixel Pinpoint Stars (ZERO fuzzy snow-blobs!)
                float3 stars = PinpointStars(rDir, 36.0, 0.22, time)
                             + PinpointStars(rDir, 74.0, 0.20, time * 1.3) * 0.85
                             + PinpointStars(rDir, 130.0, 0.16, time * 1.6) * 0.60;
                bg += stars * (0.85 + warp * 0.65);

                // 5. Sleek Ethereal Cosmic Time-Rewind Orbital Rings & Clock-Hand Light Rays (pure JoJo Part 4 anime cosmos!)
                bg += CosmicTimeRipples(dir, axis, sideX, sideY, spin, warp);

                // 6. Crisp Sleek Radial Time-Rewind Star-Warp Needles during cosmic rewind
                if (warp > 0.02)
                {
                    float px = dot(dir, sideX);
                    float py = dot(dir, sideY);
                    float pz = dot(dir, axis);
                    float theta = atan2(py, px);
                    float rad = acos(clamp(pz, -1.0, 1.0));
                    float band = smoothstep(0.18, 0.55, rad) * (1.0 - smoothstep(1.25, 1.75, rad));
                    float lane = (theta / 6.2831853 + 0.5) * 116.0;
                    float lIdx = floor(lane);
                    float lFrac = abs(frac(lane) - 0.5) * 2.0;
                    float lRnd = hash31(float3(lIdx, 13.7, 5.1));
                    float thin = exp2(-lFrac * lFrac * (56.0 + lRnd * 44.0));
                    float dash = smoothstep(0.45, 0.96, sin(rad * 18.0 + time * (16.0 + lRnd * 14.0) + lRnd * 28.0) * 0.5 + 0.5);
                    float3 sCol = lerp(float3(0.65, 0.82, 1.35), float3(1.22, 0.88, 0.42), lRnd);
                    sCol = lerp(sCol, float3(1.12, 0.34, 1.28), step(0.66, lRnd));
                    bg += sCol * thin * dash * band * warp * 0.78;
                }

                // Soft filmic roll-off preserving pitch-black space & luminous galaxies
                bg = bg / (1.0 + bg * 0.24);
                float flashAmt = saturate(_FlashColor.a);
                bg = lerp(bg, _FlashColor.rgb, flashAmt);
                return half4(bg, masterAlpha);
            }
            ENDHLSL
        }
    }
}
