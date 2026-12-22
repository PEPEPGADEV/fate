Shader "Fbt/KiraAccent"
{
    Properties
    {
        _NoiseTex ("Swirl / Vortex Texture", 2D) = "gray" {}
        _AuxTex ("Iridescent / Eye Texture", 2D) = "white" {}
        _Accent ("Mode & Params", Vector) = (0, 0, 0, 0)
        _BaseColor ("Primary HDR Tint", Color) = (1, 1, 1, 1)
        _SecondColor ("Secondary / Contrast Tint", Color) = (0.2, 0.05, 0.25, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+44"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "KiraAccent"
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            TEXTURE2D(_AuxTex);   SAMPLER(sampler_AuxTex);

            float _MapNightShare;

            CBUFFER_START(UnityPerMaterial)
                float4 _Accent;
                float4 _BaseColor;
                float4 _SecondColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float fogFactor : TEXCOORD1;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            float Hash11(float x) { return frac(52.9829189 * frac(x * 0.06711056 + x * x * 0.00583715)); }

            half4 Frag(Varyings IN) : SV_Target
            {
                float mode = _Accent.x;
                float p1 = _Accent.y;
                float p2 = _Accent.z;
                float p3 = _Accent.w;

                float2 p = IN.uv * 2.0 - 1.0;
                float r = length(p);
                float a = atan2(p.y, p.x + 1e-5);
                float aa = max(fwidth(r), 0.006);
                float night = saturate(_MapNightShare);

                float3 tint = _BaseColor.rgb;
                float3 sec = _SecondColor.rgb;
                float alphaIn = saturate(_BaseColor.a);

                float3 rgb = 0;
                float cover = 0;

                if (mode < 0.5)
                {
                    // Mode 0: Crisp Anime Metallic Glint Star (razor-sharp 4+4 rays, rich gold tint, zero bloated blob)
                    float2 d = abs(p);
                    float mainStar = exp2(-72.0 * d.x * d.y - 5.6 * r);
                    float2 dp = abs(float2(p.x + p.y, p.x - p.y) * 0.70710678);
                    float diagStar = exp2(-115.0 * dp.x * dp.y - 8.5 * r) * 0.45;
                    float diamond = exp2(-18.0 * (d.x + d.y));
                    float halo = exp2(-12.0 * r * r) * 0.25;
                    float radial = 1.0 - smoothstep(0.66, 1.0, r);

                    float core = (mainStar * 1.9 + diagStar * 1.1 + diamond * 1.35) * radial;
                    float rimCover = saturate((mainStar * 0.45 + diamond * 0.55) * radial) * saturate(p2) * lerp(0.70, 0.18, night);
                    rgb = sec * rimCover + tint * (core * 0.95 + halo * radial) + float3(2.0, 1.75, 0.95) * exp2(-52.0 * r * r) * radial;
                    cover = rimCover;
                }
                else if (mode < 1.5)
                {
                    // Mode 1: Crisp Manga Impact Starburst (sharp inked speed spikes + thin shock ring, never noisy static)
                    float t = saturate(p1);
                    float seed = p2;
                    float sector = (a / 6.2831853 + 0.5) * 16.0;
                    float h = Hash11(floor(sector) + seed);
                    float u = 1.0 - pow(1.0 - t, 3.2);
                    float reach = (0.42 + h * 0.54) * (0.48 + 0.52 * u);
                    float x = r / max(0.05, reach);
                    float off = abs(frac(sector) - 0.5);
                    float edge = off - (0.24 + 0.08 * h) * saturate(1.0 - x);
                    float hole = smoothstep(0.05, 0.22, r - u * u * 0.48);
                    float rays = (1.0 - smoothstep(-0.02, 0.04, edge)) * (1.0 - smoothstep(0.86, 1.0, x));
                    float shock = exp(-pow((r - lerp(0.24, 0.88, u)) / lerp(0.042, 0.020, t), 2.0)) * (1.0 - t);
                    float hot = exp2(-r * 9.5) * pow(1.0 - t, 2.0);
                    float radial = 1.0 - smoothstep(0.90, 1.0, r);

                    float life = (1.0 - t) * radial;
                    float inkMask = saturate((rays * hole * 0.72 + shock * 0.58) * saturate(1.0 - t * 1.25)) * lerp(0.75, 0.22, night);
                    rgb = sec * inkMask + tint * ((rays * hole * 1.25 + shock * 1.25 + hot * 1.45) * life);
                    cover = inkMask * saturate(p3 > 0.01 ? p3 : 0.65);
                }
                else if (mode < 2.5)
                {
                    // Mode 2: Sleek Antialiased Ground Ring / Shockwave / Armed Coin Seal (saturated color, zero blown-out white donut!)
                    float innerR = clamp(p1, 0.15, 0.95);
                    float notches = p2;
                    float phase = p3;
                    float ringMid = lerp(innerR, 0.94, 0.5);
                    float halfW = max(0.014, (0.94 - innerR) * 0.5);
                    float dist = abs(r - ringMid);

                    float band = 1.0 - smoothstep(halfW - aa, halfW + aa * 1.6, dist);
                    float coreLine = exp(-pow(dist / max(0.010, halfW * 0.48), 2.0));
                    float softGlow = exp(-pow(dist / max(0.028, halfW * 1.65), 2.0)) * 0.28;

                    float notchMask = 1.0;
                    if (notches > 0.5)
                    {
                        float seg = frac((a / 6.2831853 + 0.5) * notches + phase * 0.14);
                        notchMask = smoothstep(0.07, 0.15, seg) * smoothstep(0.93, 0.85, seg);
                    }
                    float innerTint = smoothstep(innerR + 0.01, innerR - 0.14, r) * smoothstep(0.0, innerR, r) * 0.022;
                    float outerClip = 1.0 - smoothstep(0.95, 1.0, r);

                    float darkBacking = saturate((band * notchMask * 0.82 + softGlow * 0.22) * outerClip) * lerp(0.72, 0.22, night);
                    rgb = sec * darkBacking + tint * ((coreLine * 0.95 * notchMask + softGlow * notchMask + innerTint) * outerClip);
                    cover = darkBacking;
                }
                else if (mode < 3.5)
                {
                    // Mode 3: Charred Black Blast Scorch Crater with Delicate Molten Center Fissures
                    float t = saturate(p1);
                    float seed = p2;
                    float heatBoost = max(0.2, p3);
                    float radial = 1.0 - smoothstep(0.32, 0.94, r);
                    float n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, IN.uv * 2.0 + seed * 3.1).r;
                    float n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, IN.uv * 4.5 - seed * 1.7).r;

                    float rays = pow(0.5 + 0.5 * sin(a * 11.0 + n1 * 3.2 + seed * 6.0), 2.5);
                    float craterShape = smoothstep(0.20, 0.66, radial * (0.72 + 0.45 * n1) + rays * radial * 0.22);
                    float scorchFade = 1.0 - smoothstep(0.52, 1.0, t);
                    float scorchAlpha = saturate(craterShape * scorchFade * 0.82);

                    // Thin glowing ember fissures concentrated in the hot center, cooling rapidly!
                    float thinCrack = smoothstep(0.84, 0.96, abs(sin(a * 8.0 + n1 * 4.0 + seed)) * 0.55 + n2 * 0.55);
                    float centerMask = smoothstep(0.62, 0.08, r);
                    float emberHeat = thinCrack * centerMask * pow(saturate(1.0 - t * 2.1), 1.8) * heatBoost;

                    float3 sootCol = float3(0.025, 0.015, 0.032);
                    float3 emberCol = lerp(float3(1.65, 0.28, 0.52), float3(2.25, 1.05, 0.14), smoothstep(0.25, 0.85, emberHeat));
                    rgb = sootCol * scorchAlpha + emberCol * emberHeat;
                    cover = scorchAlpha;
                }
                else if (mode < 4.5)
                {
                    // Mode 4: Sleek Directional Vector Aim Rail with Crisp Gold Streaming Chevrons
                    float railLen = max(0.5, p1);
                    float phase = p2;
                    float urgency = saturate(p3);
                    float u = IN.uv.y;
                    float dX = abs(IN.uv.x - 0.5) * 2.0;

                    float endFade = smoothstep(0.0, 0.08, u) * smoothstep(1.0, 0.90, u);
                    float borderX = smoothstep(1.0, 0.72, dX);

                    float centerLine = exp(-pow(dX / 0.11, 2.0));
                    float edgeLines = exp(-pow((dX - 0.76) / 0.075, 2.0)) * 0.75;

                    float chevCoord = u * (railLen * 0.85) - phase * (2.2 + urgency * 1.4) + dX * 0.54;
                    float chevFrac = frac(chevCoord);
                    float chevron = smoothstep(0.16, 0.28, chevFrac) * smoothstep(0.52, 0.36, chevFrac) * smoothstep(0.80, 0.10, dX);

                    float backing = saturate((centerLine * 0.65 + edgeLines * 0.68 + chevron * 0.85 + 0.24 * borderX) * endFade * borderX)
                        * lerp(0.76, 0.30, night);
                    float3 railTrack = float3(0.16, 0.03, 0.22);
                    float3 glow = sec * (edgeLines * 0.85 + centerLine * 0.45) + tint * (chevron * (1.25 + urgency * 0.45) + centerLine * 0.55);
                    rgb = railTrack * backing + glow * (endFade * borderX);
                    cover = backing;
                }
                else if (mode < 5.5)
                {
                    // Mode 5: Bites the Dust Ornate Antique-Gold 12-Hour Fate Clock (p2 < 0.5) OR Swirling Psychedelic Time Vortex (p2 >= 0.5)
                    float outerMask = 1.0 - smoothstep(0.95, 1.0, r);
                    if (p2 >= 0.5)
                    {
                        float phase = p3;
                        float spin = p1 * 6.2831853;
                        float swirlA = a + log(max(0.08, r)) * 3.1 - spin;
                        float2 swirlUv = float2(cos(swirlA), sin(swirlA)) * r * 0.55 + 0.5;
                        float bg = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, swirlUv).r;
                        half3 irid = SAMPLE_TEXTURE2D(_AuxTex, sampler_AuxTex, swirlUv * 1.15 + phase * 0.06).rgb;

                        float ringOut = exp(-pow((r - 0.89) / 0.024, 2.0));
                        float ringMid = exp(-pow((r - 0.54) / 0.018, 2.0)) * 0.58;
                        float vortexArms = smoothstep(0.24, 0.82, bg) * smoothstep(0.06, 0.30, r) * outerMask;
                        float darkVoid = smoothstep(0.96, 0.12, r) * (0.76 + 0.24 * (1.0 - bg)) * outerMask;
                        float centerCore = exp(-r * r * 16.0);

                        // Rich Part 4 cosmic royal-indigo nebula + swirling antique-gold & amethyst time currents (ZERO white clip!).
                        float3 purpleBase = float3(0.09, 0.018, 0.24);
                        float3 royalViolet = float3(0.68, 0.14, 1.32);
                        float3 antiqueGold = float3(1.48, 0.90, 0.12);
                        float3 armCol = lerp(royalViolet, antiqueGold, smoothstep(0.32, 0.80, vortexArms)) + irid * (0.16 * vortexArms);
                        rgb = purpleBase * darkVoid + royalViolet * (darkVoid * 0.28) + armCol * (vortexArms * 0.84)
                            + antiqueGold * ((ringOut * 0.88 + ringMid * 0.62) * outerMask)
                            + float3(1.65, 1.15, 0.26) * (centerCore * 0.78);
                        cover = saturate(darkVoid * 0.88 + ringOut * 0.42);
                    }
                    else
                    {
                        float turn = p1;
                        float phase = p3;
                        float bezelOut = exp(-pow((r - 0.91) / 0.026, 2.0));
                        float bezelIn  = exp(-pow((r - 0.71) / 0.016, 2.0));
                        float innerDisc = smoothstep(0.73, 0.67, r);
                        float faceTex = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, IN.uv * 1.2 + float2(phase * 0.03, -phase * 0.02)).r;

                        float clockA = atan2(p.x, p.y);
                        float hrAngle = frac((clockA / 6.2831853) + 1.0) * 12.0;
                        float hrIdx = floor(hrAngle + 0.5);
                        float hrDist = abs(frac(hrAngle + 0.5) - 0.5);
                        float isMajor = step(abs(fmod(hrIdx, 3.0)), 0.1);
                        float tickW = lerp(0.055, 0.095, isMajor);
                        float tickR0 = lerp(0.75, 0.68, isMajor);
                        float tickMask = smoothstep(tickW, tickW * 0.35, hrDist)
                            * smoothstep(tickR0 - 0.02, tickR0 + 0.01, r)
                            * smoothstep(0.90, 0.87, r);

                        float normClock = frac(clockA / 6.2831853 + 1.0);
                        float sweptArc = step(normClock, saturate(turn))
                            * smoothstep(0.71, 0.75, r) * smoothstep(0.91, 0.87, r);

                        float handRad = turn * 6.2831853;
                        float2 handDir = float2(sin(handRad), cos(handRad));
                        float2 handPerp = float2(handDir.y, -handDir.x);
                        float along = dot(p, handDir);
                        float across = abs(dot(p, handPerp));
                        float handW = lerp(0.044, 0.012, saturate(along / 0.82));
                        float handMask = smoothstep(handW, handW * 0.3, across) * step(-0.18, along) * step(along, 0.84);
                        float hub = smoothstep(0.10, 0.06, r);

                        float darkFace = (innerDisc * (0.48 + 0.28 * (1.0 - faceTex)) + (bezelOut + bezelIn + tickMask + handMask) * 0.82)
                            * outerMask * lerp(0.88, 0.48, night);
                        float goldMetal = saturate(bezelOut * 0.94 + bezelIn * 0.72 + tickMask * 1.05 + handMask * 1.28 + hub * 1.15);
                        float3 clockRgb = float3(0.06, 0.015, 0.14) * darkFace
                            + float3(0.72, 0.18, 1.28) * (sweptArc * 0.65 + innerDisc * faceTex * 0.16)
                            + float3(1.62, 1.04, 0.18) * (goldMetal * 0.92);
                        rgb = clockRgb * outerMask;
                        cover = saturate(darkFace);
                    }
                }
                else if (mode < 6.5)
                {
                    // Mode 6: Calligraphic Tapered Anime Spark / Speed Streak
                    float x = IN.uv.x;
                    float y = abs(p.y) / (0.04 + 0.96 * pow(x, 0.65));
                    float env = smoothstep(0.0, 0.70, x) * (1.0 - smoothstep(0.86, 1.0, x));
                    float body = exp2(-5.8 * y * y) * env;
                    float spine = exp2(-38.0 * y * y) * env;
                    float darkBacking = saturate(body * 0.85) * saturate(p2) * lerp(0.75, 0.20, night);
                    rgb = sec * darkBacking + tint * (body * 0.82 + spine * 1.10) + float3(2.0, 1.75, 0.95) * (spine * spine * 0.50);
                    cover = darkBacking;
                }
                else if (mode < 7.5)
                {
                    // Mode 7: Soft Ground Drop Shadow / Bubble Caustic Disc
                    float softness = max(0.15, p1);
                    float disc = smoothstep(1.0, 1.0 - softness, r);
                    float core = exp(-r * r * 3.8);
                    if (p2 > 0.5)
                    {
                        float ring = exp(-pow((r - 0.62) / 0.18, 2.0));
                        rgb = tint * (core * 0.42 + ring * 0.58) * disc;
                        cover = 0.0;
                    }
                    else
                    {
                        rgb = tint * (disc * core);
                        cover = saturate(disc * core * alphaIn);
                        return half4(rgb * alphaIn, cover);
                    }
                }
                else
                {
                    // Mode 8: Radiant Bomb Mark Aura Halo (saturated gold-magenta glow, zero blown-out white blob!)
                    float pulse = saturate(p1);
                    float phase = p2;
                    float urgency = saturate(p3);

                    float2 ovalP = float2(p.x * 1.30, p.y * 1.00);
                    float ovalR = length(ovalP);
                    float darkCushion = (1.0 - smoothstep(0.42, 0.66, ovalR)) * lerp(0.56, 0.22, night);

                    // Circular fade reaching exact 0 well inside the quad so no square corners ever show under Bloom
                    float radialClip = pow(saturate(1.0 - r), 1.55);

                    // Tight warm luminous rim hugging the oval medallion silhouette
                    float rimRing = exp(-pow((ovalR - (0.61 + 0.02 * pulse)) / 0.090, 2.0)) * (0.50 + 0.22 * pulse);
                    // Soft translucent outer glow halo (saturated magenta/crimson outer, warm gold inner)
                    float innerHalo = exp(-ovalR * ovalR * 3.8) * (0.32 + 0.14 * pulse);
                    float outerHalo = exp(-r * r * 3.4) * (0.34 + 0.14 * pulse) * radialClip;

                    // Delicate slowly-rotating 8-ray corona accents
                    float ray1 = pow(0.5 + 0.5 * sin(a * 8.0 + phase * 1.35), 3.2);
                    float ray2 = pow(0.5 + 0.5 * sin(a * 4.0 - phase * 0.85), 2.8);
                    float corona = (ray1 * 0.55 + ray2 * 0.45) * smoothstep(0.44, 0.62, r) * radialClip * (0.36 + 0.20 * pulse);

                    // Keep tint & secondary strictly saturated (rich golden rim into vibrant Killer Queen magenta, zero white clip!)
                    float3 inkShadow = float3(0.09, 0.015, 0.14);
                    float3 goldGlow = tint * (rimRing * 0.46 + innerHalo * 0.28 + corona * 0.24);
                    float3 outerGlow = sec * (outerHalo * 0.82 + corona * 0.56 + rimRing * 0.28);
                    float3 auraRgb = (goldGlow + outerGlow) * lerp(1.0, 1.14, urgency);

                    rgb = inkShadow * darkCushion + auraRgb;
                    cover = darkCushion;
                }

                rgb *= alphaIn;
                cover *= alphaIn;
                rgb = MixFogColor(rgb, unity_FogColor.rgb * cover, IN.fogFactor);
                return half4(rgb, cover);
            }
            ENDHLSL
        }
    }
}
