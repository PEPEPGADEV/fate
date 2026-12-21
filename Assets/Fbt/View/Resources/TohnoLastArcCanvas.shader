Shader "Fbt/TohnoLastArcCanvas"
{
    Properties
    {
        _Mode ("Canvas Mode", Float) = 0
        _Params ("x=Time, y=Progress, z=Alpha, w=LayerFlag", Vector) = (0, 0, 1, 0)
        _Extra ("Mode-specific vector (anchor UV / pulse / extinguish)", Vector) = (0.5, 0.5, 0, 0)
        _ColorA ("Primary Color", Color) = (0.24, 0.90, 1.00, 1.0)
        _ColorB ("Secondary Color", Color) = (1.00, 0.04, 0.14, 1.0)
        _Aspect ("Viewport Aspect", Float) = 1.7778
        _ZTest ("ZTest Mode", Float) = 4
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent-30"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "TohnoLastArcCanvas"
            ZWrite Off
            ZTest [_ZTest]
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Mode;
                float4 _Params;
                float4 _Extra;
                float4 _ColorA;
                float4 _ColorB;
                float _Aspect;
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
            };

            // Convert sRGB color triplet to Linear space so deep reds, cobalt blues, and blacks stay faithful in URP Linear!
            float3 SrgbToLin(float3 c)
            {
                return pow(max(c, 0.0), 2.2);
            }

            float Hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            float2 Hash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash22(i).x;
                float b = Hash22(i + float2(1.0, 0.0)).x;
                float c = Hash22(i + float2(0.0, 1.0)).x;
                float d = Hash22(i + float2(1.0, 1.0)).x;
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float s = 0.0;
                float a = 0.5;
                float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                for (int i = 0; i < 4; i++)
                {
                    s += ValueNoise(p) * a;
                    p = mul(rot, p) * 2.02 + float2(7.3, 4.1);
                    a *= 0.5;
                }
                return s;
            }

            // Deterministic 17-piece geometric cut lattice shared identically across Mode 3 (slashes), Mode 4 (Death-Lines), and Mode 5 (17-line polygonal shatter)!
            void EvalCutLine(int i, float2 p, out float signedDist, out float along, out float dirSign)
            {
                float fi = (float)i;
                float ang = 0.22 + frac(fi * 0.61803399 + 0.11) * 2.70;
                float2 dir = float2(cos(ang), sin(ang));
                float2 nrm = float2(-dir.y, dir.x);
                float offset = (Hash11(fi * 9.17 + 2.3) * 2.0 - 1.0) * 0.94;
                signedDist = dot(p, nrm) - offset;
                along = dot(p, dir);
                dirSign = (i % 2 == 0) ? 1.0 : -1.0;
            }

            // Exact straight-edged polygonal shatter cut by the EXACT SAME 17 Death Lines!
            // Every polygon cell formed by the 17 intersecting lines gets its own deterministic shatter threshold and outward crack separation!
            // Zero round blotches, zero Voronoi honeycombs — genuine razor-straight anime glass shards!
            float EvalCutLinePolygonShatter(float2 p, float progress, float rebound, float extraSeed, float borderBias)
            {
                // Slight ballistic drift outward from lower-left impact focal point (-0.35, -0.10)
                float2 focus = float2(-0.35, -0.10);
                float2 fromFocus = p - focus;
                float rFocus = length(fromFocus);
                float2 q = p - normalize(fromFocus + float2(0.0001, 0.0)) * (progress * 0.14 * (0.4 + 0.6 * rFocus));

                float polyHash = extraSeed;
                float minEdge = 8.0;
                for (int i = 0; i < 17; i++)
                {
                    float sd, along, dSign;
                    EvalCutLine(i, q, sd, along, dSign);
                    minEdge = min(minEdge, abs(sd));
                    // Fold half-plane sign into a clean per-polygon hash
                    float bitVal = step(0.0, sd);
                    polyHash = frac(polyHash * 1.6180339 + bitVal * (0.137 + (float)i * 0.0531));
                }

                float idRnd = Hash11(polyHash * 431.7 + extraSeed * 19.3);
                // Opening crack gap along the exact 17 straight Death Lines widens smoothly as polygons tear apart!
                float crackHalfW = lerp(0.012, 0.082, saturate(progress * 1.25)) * (1.0 - rebound * 0.76);
                float insidePoly = step(crackHalfW, minEdge);

                // Initial explosion opens ~75-80% blazing pure scarlet with jagged obsidian shards hugging Nanaya (left) & corners; late rebound slams dark fractures back across the sky!
                float fighterNear = exp(-length(p - float2(-0.66, -0.22)) * 1.55) * 0.44
                    + smoothstep(0.74, 1.52, length(p * float2(0.70, 1.0))) * borderBias;
                float keepThreshold = lerp(0.78, 0.92, saturate(progress * 1.15)) - fighterNear - rebound * 0.64;
                float survive = step(keepThreshold, idRnd);
                return insidePoly * survive;
            }

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                int mode = (int)round(_Mode);
                float t = _Params.x;
                float prog = saturate(_Params.y);
                float alpha = saturate(_Params.z);
                float isFg = _Params.w;

                if (mode <= 0 || alpha <= 0.002)
                    return half4(0.0, 0.0, 0.0, 0.0);

                float2 uv = IN.uv;
                float aspect = max(1.0, _Aspect);
                float2 p = float2((uv.x * 2.0 - 1.0) * aspect, uv.y * 2.0 - 1.0);

                // =========================================================================
                // Mode 1: MBTL 0:09 — White anime speedlines (Beat A: roaring grey-white wind -> Beat B: pure luminous white + FG cyan Mystic Eye streak!)
                // _Extra.xy = exact viewport UV of Tohno's eye (projected via cam.WorldToViewportPoint!)
                // _Extra.z  = beatBWeight (0 = bold streaming speedlines, 1 = pure white Beat B + eye streak)
                // _Extra.w  = dissolveOut (0..1 bright white cross-dissolve veil into cobalt vortex)
                // =========================================================================
                if (mode == 1)
                {
                    if (isFg > 0.5)
                    {
                        float eyeActive = saturate(_Extra.z);
                        float dissolve = saturate(_Extra.w);
                        float3 col = float3(0.0, 0.0, 0.0);
                        float outA = 0.0;

                        if (eyeActive > 0.01)
                        {
                            // Vivid electric azure-cyan Mystic Eye streak shooting horizontally LEFT right off Tohno's pupil over pure white (MBTL 0:09 Beat B!)
                            float2 eyeP = float2((_Extra.x * 2.0 - 1.0) * aspect, _Extra.y * 2.0 - 1.0);
                            float2 d = p - eyeP;
                            float trail = smoothstep(0.045, -0.01, d.x) * exp(-max(0.0, -d.x) * 1.65);
                            float hBand = exp(-abs(d.y) / 0.020) * trail;
                            float hCore = exp(-abs(d.y) / 0.0055) * trail;
                            float eyeStar = exp(-dot(d, d) / 0.0018);
                            float3 azureTrail = SrgbToLin(float3(0.04, 0.56, 1.00));
                            float3 iceCore = SrgbToLin(float3(0.70, 0.97, 1.00));
                            float3 eyeCol = lerp(azureTrail, iceCore, saturate(hCore * 0.95 + eyeStar * 0.85));
                            float eyeA = saturate((hBand * 1.05 + hCore * 0.90 + eyeStar) * eyeActive);
                            col = eyeCol;
                            outA = eyeA;
                        }

                        if (dissolve > 0.002)
                        {
                            col = lerp(col, float3(0.96, 0.97, 1.00), dissolve);
                            outA = max(outA, dissolve * 0.88);
                        }
                        return half4(col, outA * alpha);
                    }

                    float beatB = saturate(_Extra.z);
                    float tiltY = uv.y + (uv.x - 0.5) * lerp(0.09, 0.03, beatB);
                    float scroll = t * 12.5;

                    float b1 = ValueNoise(float2(uv.x * 1.3 - scroll, tiltY * 20.0));
                    float b2 = ValueNoise(float2(uv.x * 3.0 - scroll * 1.85, tiltY * 62.0 + 3.1));
                    float b3 = ValueNoise(float2(uv.x * 0.7 - scroll * 0.72, tiltY * 8.5 - 1.7));

                    float band = smoothstep(0.34, 0.72, b1) * 0.58
                        + smoothstep(0.45, 0.80, b2) * 0.34
                        + smoothstep(0.40, 0.74, b3) * 0.46;

                    float3 pureWhite = float3(1.00, 1.00, 1.00);
                    float3 slateMid = SrgbToLin(float3(0.70, 0.74, 0.80));
                    float3 slateDark = SrgbToLin(float3(0.48, 0.53, 0.60));

                    float weight = lerp(1.00, 0.04, beatB);
                    float3 col = lerp(pureWhite, slateMid, saturate(band * 0.94 * weight));
                    col = lerp(col, slateDark, smoothstep(0.70, 1.12, band) * 0.72 * weight);
                    return half4(col, alpha);
                }

                // =========================================================================
                // Mode 2: MBTL 0:10 — Deep Midnight-Navy Swirling Logarithmic Cobalt Tunnel + Soft Atmospheric Upper-Right Cyan Glow + Dark Plum Floor!
                // =========================================================================
                if (mode == 2)
                {
                    if (isFg > 0.5) return half4(0.0, 0.0, 0.0, 0.0);

                    float2 vortexC = float2(0.28 * aspect, 0.34);
                    float2 sv = p - vortexC;
                    float sr = length(sv);
                    float sang = atan2(sv.y, sv.x);
                    float logR = log(sr + 0.16);

                    // Bold high-contrast sweeping logarithmic spiral vortex arms spiraling seamlessly with periodic trig (zero atan2 branch seam!)
                    float turb = Fbm(float2(cos(sang) * 1.35 + logR * 0.85 - t * 0.45, sin(sang) * 1.35 + logR * 1.55 - t * 0.85));
                    float armsA = sin(sang * 2.0 + logR * 5.2 - t * 3.8 + turb * 2.8) * 0.5 + 0.5;
                    float armsB = sin(sang * 4.0 + logR * 3.4 - t * 2.6 - turb * 1.9) * 0.5 + 0.5;
                    float swirl = smoothstep(0.18, 0.86, armsA * 0.65 + armsB * 0.35);

                    // Radial depth: deep midnight indigo outer vignette, sweeping cobalt bands mid-field, soft atmospheric luminous cyan bloom upper-right (NO hard circle sticker!)
                    float outerDark = smoothstep(0.28, 1.75, sr);
                    float softGlow = exp(-sr * 1.45);
                    float coreMist = exp(-sr * sr * 3.4) * (0.72 + 0.28 * turb);

                    float3 abyssNavy = SrgbToLin(float3(0.012, 0.025, 0.115));
                    float3 deepCobalt = SrgbToLin(float3(0.032, 0.16, 0.50));
                    float3 brightAzure = SrgbToLin(float3(0.08, 0.44, 0.88));
                    float3 cyanMist = SrgbToLin(float3(0.26, 0.84, 1.00));

                    float3 col = lerp(deepCobalt, abyssNavy, outerDark * (0.58 + 0.42 * (1.0 - swirl)));
                    col = lerp(col, brightAzure, saturate(swirl * (1.0 - outerDark * 0.65) * 0.72 + softGlow * 0.58));
                    col = lerp(col, cyanMist, saturate(coreMist * 0.88));

                    // Distinct dark plum-violet ground plane along bottom 0..19%
                    float floorMask = 1.0 - smoothstep(0.06, 0.20, uv.y);
                    float3 plumFloor = SrgbToLin(float3(0.17, 0.05, 0.25));
                    float3 floorEdge = SrgbToLin(float3(0.03, 0.02, 0.09));
                    col = lerp(col, lerp(plumFloor, floorEdge, smoothstep(0.0, 0.14, uv.y)), floorMask * 0.92);
                    return half4(col, alpha);
                }

                // =========================================================================
                // Mode 3: MBTL 0:11.5-0:12.8 — Pure Pitch Black -> Needle-Sharp Strobing 17-Slash White-Cyan Barrage -> Electric Royal-Blue Lattice!
                // Zero fat leaf/almond blobs — pure straight razor anime blade flashes!
                // =========================================================================
                if (mode == 3)
                {
                    if (isFg < 0.5)
                        return half4(0.0, 0.0, 0.0, alpha);

                    // 0.00..0.12: Explosive first slashes ripping across deep midnight black (ref2_zoomA Row 4 Col 0)
                    // 0.12..0.52: Blinding pure-white + electric-cyan 17-slash anime barrage (ZERO washed-out baby-blue gaps!)
                    // 0.52..1.00: Crisp contraction into 17 electric royal-blue + pure white laser lines (ref2_zoomA Row 5 Col 0-1)!
                    float sharpPhase = smoothstep(0.50, 0.72, prog);
                    float strobe = 0.5 + 0.5 * sin(prog * 95.0);
                    float peakWhite = smoothstep(0.16, 0.30, prog) * (1.0 - smoothstep(0.42, 0.58, prog)) * (0.78 + 0.22 * strobe);

                    float slashWhite = 0.0;
                    float slashCyan = 0.0;
                    float latticeCore = 0.0;
                    float latticeBlue = 0.0;

                    for (int i = 0; i < 17; i++)
                    {
                        float fi = (float)i;
                        float appear = (i < 3) ? (fi * 0.038) : (0.10 + (fi - 3.0) * 0.023);
                        float age = prog - appear;
                        if (age < 0.0) continue;

                        float sd, along, dSign;
                        EvalCutLine(i, p, sd, along, dSign);
                        float dist = abs(sd);

                        // Fast full-viewport zip-in from edge to edge
                        float zip = saturate(age * 18.0);
                        float tipPos = lerp(-2.4, 2.6, zip) * dSign;
                        float behindTip = (tipPos - along) * dSign;
                        float span = smoothstep(0.0, 0.12, behindTip) * (1.0 - smoothstep(3.6, 4.4, behindTip));

                        // Bold razor-pointed anime sword flashes swelling wide at climax so pure white slashes blind the screen!
                        float flashBurst = exp(-age * 7.5);
                        float climaxBoost = 1.0 + peakWhite * 0.85;
                        float halfW = lerp(0.068, 0.195, flashBurst) * climaxBoost * (1.0 - sharpPhase * 0.92);
                        float tipTaper = saturate(behindTip * 1.65) * saturate((4.1 - behindTip) * 0.65);
                        float wRibbon = halfW * tipTaper;

                        if (sharpPhase < 0.98)
                        {
                            float coreHard = (1.0 - smoothstep(wRibbon * 0.62, wRibbon * 0.76 + 0.004, dist)) * span;
                            float cyanBorder = (1.0 - smoothstep(wRibbon * 1.08, wRibbon * 1.36 + 0.010, dist)) * span;
                            slashWhite = max(slashWhite, coreHard * (1.0 - sharpPhase));
                            slashCyan = max(slashCyan, cyanBorder * (1.0 - sharpPhase));
                        }

                        // Late razor electric royal-blue + white core beams (MBTL Row 5 Col 0-1)
                        float lineW = lerp(0.028, 0.0085, sharpPhase);
                        float cLine = exp(-pow(dist / max(0.0020, lineW * 0.40), 2.0));
                        float bLine = exp(-dist / max(0.0075, lineW * 2.45));
                        latticeCore += cLine * (0.40 + 0.68 * sharpPhase);
                        latticeBlue += bLine * (0.30 + 0.90 * sharpPhase);
                    }

                    float3 royalBlue = SrgbToLin(float3(0.14, 0.36, 1.00));
                    float3 electricCyan = SrgbToLin(float3(0.04, 0.90, 1.00));
                    float3 pureWhite = float3(1.0, 1.0, 1.0);

                    // Crisp midnight-black gaps -> saturated electric-cyan rims -> blinding pure-white cores (no pastel baby-blue!)
                    float3 stormCol = lerp(float3(0.0, 0.0, 0.0), electricCyan, saturate(slashCyan + peakWhite * 0.45));
                    stormCol = lerp(stormCol, pureWhite, saturate(slashWhite + peakWhite * 0.92));

                    float3 latticeCol = royalBlue * saturate(latticeBlue * 1.25) + electricCyan * saturate(latticeCore * 0.45);
                    latticeCol = lerp(latticeCol, pureWhite, saturate(latticeCore * 0.95));

                    float3 col = lerp(stormCol, latticeCol, sharpPhase);
                    float earlyCover = (1.0 - smoothstep(0.42, 0.62, prog)) * 0.98;
                    float beamA = saturate(slashCyan + slashWhite + latticeBlue * 0.82 + latticeCore + peakWhite * 0.92);
                    float outAlpha = saturate(max(earlyCover, beamA)) * alpha;
                    return half4(col, outAlpha);
                }

                // =========================================================================
                // Mode 4: MBTL 0:12.8 & 0:14.7 — Pure Pitch Black + Razor Blood-Crimson 17-Line Web
                // _Extra.x = rupturePulse (dark crimson fracture glow erupting right along the cut lines!)
                // _Extra.y = extinguishProg (0..1 lines vanish sequentially down to 1 single diagonal line -> 0!)
                // =========================================================================
                if (mode == 4)
                {
                    float rupture = saturate(_Extra.x);
                    float extinguish = saturate(_Extra.y);

                    float web = 0.0;
                    float hotCore = 0.0;
                    float cutFracture = 0.0;

                    for (int i = 0; i < 17; i++)
                    {
                        float killAt = (i == 0) ? 0.92 : (0.10 + ((float)(17 - i) / 16.0) * 0.68);
                        float lineVis = 1.0 - smoothstep(killAt - 0.07, killAt, extinguish);
                        if (lineVis <= 0.005) continue;

                        float sd, along, dSign;
                        EvalCutLine(i, p, sd, along, dSign);
                        float dist = abs(sd);
                        float lineW = isFg > 0.5 ? 0.0030 : 0.0048;
                        float pulse = 0.88 + 0.12 * sin(t * 7.5 + (float)i * 1.13 + along * 2.2);
                        web += exp(-dist / lineW) * pulse * lineVis;
                        hotCore += exp(-pow(dist / (lineW * 0.36), 2.0)) * pulse * lineVis;
                        if (rupture > 0.005)
                            cutFracture += exp(-dist / 0.042) * lineVis;
                    }

                    float3 crimsonLine = SrgbToLin(float3(0.94, 0.035, 0.10));
                    float3 crimsonHot = SrgbToLin(float3(1.00, 0.34, 0.36));
                    float3 col = crimsonLine * saturate(web) + crimsonHot * saturate(hotCore * 0.55);

                    if (isFg < 0.5 && rupture > 0.005)
                    {
                        float blotch = Fbm(p * 3.4 + float2(1.7, -t * 1.8));
                        col += SrgbToLin(float3(0.68, 0.015, 0.04)) * saturate(cutFracture * 0.45 + smoothstep(0.42, 0.72, blotch) * 0.70) * rupture;
                    }

                    if (isFg > 0.5)
                    {
                        float fgA = saturate(web * 0.28) * alpha;
                        return half4(col, fgA);
                    }
                    return half4(col, alpha);
                }

                // =========================================================================
                // Mode 5: MBTL 0:13.8-0:14.7 — TRUE 17-LINE POLYGONAL GLASS SHATTER OVER BLAZING PURE SCARLET (#F00214)!
                // Zero round blobs! The exact 17 straight Death Lines fracture into razor straight-edged obsidian shards!
                // _Extra.x = reboundPulse (late dark polygon fracture shockwave right before snap-black!)
                // =========================================================================
                if (mode == 5)
                {
                    float3 blazingScarlet = SrgbToLin(float3(0.95, 0.018, 0.075));
                    float3 pureBlack = float3(0.0, 0.0, 0.0);
                    float rebound = saturate(_Extra.x);

                    if (isFg < 0.5)
                    {
                        float shardsA = EvalCutLinePolygonShatter(p, prog, rebound, 0.17, 0.24);
                        float2 rotP = float2(p.x * 0.82 - p.y * 0.57, p.x * 0.57 + p.y * 0.82);
                        float shardsB = EvalCutLinePolygonShatter(rotP * 1.55 + float2(0.18, -0.11), saturate(prog * 1.08), rebound * 0.90, 0.63, 0.20);
                        // Crisp binary anime contrast: pure #000000 jagged glass shards vs blazing #F00214 scarlet (zero grey/maroon intermediate polygons!)
                        float blackMask = step(0.5, max(shardsA, shardsB * step(0.25, 1.0 - prog * 0.65 + rebound * 0.65)));
                        float3 col = lerp(blazingScarlet, pureBlack, blackMask);
                        return half4(col, alpha);
                    }
                    else
                    {
                        // Crisp flying foreground straight-edged black glass splinters strictly along outer edges (never blocking fighters!)
                        float fgShards = EvalCutLinePolygonShatter(p * 1.30 - float2(0.08, 0.06), saturate(prog * 1.20 + 0.12), rebound, 0.41, 0.28);
                        float rimOnly = smoothstep(0.62, 1.25, length(p * float2(0.55, 0.92)));
                        float mask = fgShards * max(rimOnly, rebound * 0.45) * (1.0 - smoothstep(0.80, 1.0, prog) * (1.0 - rebound));
                        return half4(pureBlack, mask * alpha);
                    }
                }

                // =========================================================================
                // Mode 6: MBTL 0:15.5-0:16.2 — Deep Blood-Crimson Flood (#8E0412) + Sharp Straight-Edged Border Shards -> Solid Crimson Veil!
                // =========================================================================
                if (mode == 6)
                {
                    float3 deepBlood = SrgbToLin(float3(0.56, 0.016, 0.062));
                    if (isFg < 0.5)
                    {
                        float rimMask = smoothstep(0.62, 1.24, length(p * float2(0.56, 0.92)));
                        float borderShards = EvalCutLinePolygonShatter(p * 1.22, saturate(0.24 + prog * 1.05), 0.0, 0.77, 0.42);
                        float vis = borderShards * rimMask * (1.0 - smoothstep(0.0, 0.46, prog));
                        float3 col = lerp(deepBlood, float3(0.0, 0.0, 0.0), vis);
                        return half4(col, alpha);
                    }
                    else
                    {
                        float veil = smoothstep(0.32, 0.80, prog);
                        return half4(deepBlood, veil * alpha);
                    }
                }

                // =========================================================================
                // Mode 7: Flash & Dissolve
                // _Extra.x < 0.5: MBTL 0:16.2 deep crimson -> dusty rose -> pale blush -> pure blinding white -> dissolve!
                // _Extra.x >= 0.5: Crisp pure white transition flash (ref1 -> ref2!)
                // =========================================================================
                if (mode == 7)
                {
                    if (isFg < 0.5) return half4(0.0, 0.0, 0.0, 0.0);
                    if (_Extra.x >= 0.5)
                    {
                        float wAlpha = (1.0 - smoothstep(0.35, 1.0, prog)) * alpha;
                        return half4(1.0, 1.0, 1.0, wAlpha);
                    }
                    float3 deepBlood = SrgbToLin(float3(0.56, 0.016, 0.062));
                    float3 dustyRose = SrgbToLin(float3(0.72, 0.35, 0.42));
                    float3 paleBlush = SrgbToLin(float3(0.94, 0.86, 0.88));
                    float3 pureWhite = float3(1.00, 1.00, 1.00);

                    float3 col = lerp(deepBlood, dustyRose, smoothstep(0.00, 0.22, prog));
                    col = lerp(col, paleBlush, smoothstep(0.22, 0.40, prog));
                    col = lerp(col, pureWhite, smoothstep(0.40, 0.54, prog));
                    float outAlpha = (1.0 - smoothstep(0.60, 1.00, prog)) * alpha;
                    return half4(col, outAlpha);
                }

                // =========================================================================
                // Mode 8: Ref1 (oxp9PqOdFdQ 0:03.1-0:03.3) — Pitch Black + Blazing Blue-White Orb & Diagonal Beam Right on Caught Knife!
                // _Extra.xy = exact viewport UV of Tohno's upraised caught knife!
                // =========================================================================
                if (mode == 8)
                {
                    if (isFg < 0.5)
                        return half4(0.0, 0.0, 0.0, alpha);

                    float2 handP = float2((_Extra.x * 2.0 - 1.0) * aspect, _Extra.y * 2.0 - 1.0);
                    float2 d = p - handP;
                    float r = length(d);

                    float orbScale = lerp(0.14, 0.30, smoothstep(0.0, 0.32, prog)) * (1.0 + 0.12 * sin(t * 26.0));
                    float core = exp(-pow(r / max(0.02, orbScale * 0.50), 2.2));
                    float halo = exp(-r / max(0.04, orbScale * 0.88));
                    float ring = exp(-pow((r - lerp(0.07, 0.62, prog)) / 0.024, 2.0)) * (1.0 - prog) * 0.72;

                    float beamOn = smoothstep(0.22, 0.38, prog);
                    float2 beamDir = normalize(float2(0.88, -0.44));
                    float2 beamNrm = float2(-beamDir.y, beamDir.x);
                    float bDist = abs(dot(d, beamNrm));
                    float bAlong = dot(d, beamDir);
                    float bSpan = smoothstep(-0.30, 0.05, bAlong) * (1.0 - smoothstep(lerp(0.1, 3.6, beamOn), lerp(0.3, 3.9, beamOn), bAlong));
                    float beamW = lerp(0.13, 0.022, smoothstep(0.45, 1.0, prog));
                    float bCore = exp(-pow(bDist / max(0.0045, beamW * 0.44), 2.0)) * bSpan * beamOn;
                    float bGlow = exp(-bDist / max(0.012, beamW * 1.60)) * bSpan * beamOn;

                    // Crisp MBAACC horizontal laser spark gleaming straight RIGHT off the caught blade tip (ref1_zoom1 Row 3 Col 3 & Row 4 Col 0!)
                    float hGlint = exp(-abs(d.y) / 0.011) * smoothstep(-0.22, 0.02, d.x) * exp(-max(0.0, d.x) * 0.42) * smoothstep(0.20, 0.44, prog) * 1.45;

                    float3 sapphire = SrgbToLin(float3(0.12, 0.46, 1.00));
                    float3 iceCyan = SrgbToLin(float3(0.36, 0.86, 1.00));
                    float3 white = float3(1.0, 1.0, 1.0);

                    float3 col = sapphire * saturate(halo * 1.15 + bGlow * 1.10 + ring)
                        + iceCyan * saturate(core * 0.75 + bGlow * 0.55 + hGlint * 0.75);
                    col = lerp(col, white, saturate(core * 1.15 + bCore * 1.15 + hGlint * 0.85));

                    float outA = saturate(halo * 0.90 + core + bGlow * 0.85 + bCore + ring + hGlint * 0.85) * alpha;
                    return half4(col, outA);
                }

                return half4(0.0, 0.0, 0.0, 0.0);
            }
            ENDHLSL
        }
    }
}
