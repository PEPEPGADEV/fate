Shader "Fbt/KiraShaReticle"
{
    Properties
    {
        // _Reticle = (mode: 0=blast sight, 1=flipped crack seal, 2=gravity crater, 3=thermal lock brackets, 4=manga shockwave burst, p1, p2, p3)
        _Reticle ("Mode & Params", Vector) = (0, 0.5, 1.0, 0.0)
        _BaseColor ("Primary Accent", Color) = (0.95, 0.20, 0.22, 1.0)
        _SecondColor ("Brass / Secondary", Color) = (0.98, 0.76, 0.28, 1.0)
        _InkColor ("Manga Ink", Color) = (0.05, 0.02, 0.07, 1.0)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+32"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "KiraShaReticle"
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

            float _MapNightShare;

            CBUFFER_START(UnityPerMaterial)
                float4 _Reticle;
                float4 _BaseColor;
                float4 _SecondColor;
                float4 _InkColor;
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

            // Crisp anti-aliased line around target value
            float LineMask(float dist, float halfW, float aa)
            {
                return 1.0 - smoothstep(max(0.0, halfW - aa), halfW + aa, abs(dist));
            }

            // Engraved Killer Queen cat-eared skull sigil in normalized [-1,1] space
            float KillerQueenSkullSdf(float2 q, out float eyeMask)
            {
                float ax = abs(q.x);
                // Cranium + tapered jaw
                float head = length(float2(q.x * 1.08, (q.y - 0.04) * 1.12)) - 0.56;
                float jaw = max(ax - (0.31 - max(0.0, -0.34 - q.y) * 0.28), abs(q.y + 0.54) - 0.22);
                // Pointed cat ears
                float earH = q.y - 0.26;
                float earTri = max(max(ax - 0.62, 0.16 - ax), max(-earH, max(earH - (0.64 - ax) * 1.55, earH - (ax - 0.14) * 2.15)));
                float body = min(min(head, jaw), earTri);
                // Angled menacing eyes + nose cutout + 3 carved Killer Queen jaw teeth slits
                float eyeY = q.y - (0.04 + (ax - 0.24) * 0.26);
                float eye = length(float2((ax - 0.25) * 1.18, eyeY * 1.85)) - 0.145;
                eyeMask = 1.0 - smoothstep(-0.02, 0.02, eye);
                float nose = max(ax * 1.85 + (q.y + 0.24) * 0.72 - 0.13, -(q.y + 0.30));
                float toothX = abs(abs(q.x) - 0.11);
                float toothCenter = abs(q.x);
                float toothSlot = min(toothX, toothCenter) - 0.024;
                float teeth = max(toothSlot, max(-(q.y + 0.78), q.y + 0.50));
                float d = max(body, -eye);
                d = max(d, -nose);
                d = max(d, -teeth);
                return d;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float mode = _Reticle.x;
                float p1 = _Reticle.y;
                float p2 = _Reticle.z;
                float p3 = _Reticle.w;

                float2 p = IN.uv * 2.0 - 1.0;
                float r = length(p);
                float a = atan2(p.y, p.x + 1e-5); // -PI..PI
                float normA = frac(a / 6.2831853 + 1.0);
                float aa = max(fwidth(r), 0.0045);
                float night = saturate(_MapNightShare);

                float3 primary = _BaseColor.rgb;
                float3 accent = _SecondColor.rgb;
                float3 ink = _InkColor.rgb;
                float alphaIn = saturate(_BaseColor.a);

                float3 rgb = 0;
                float alpha = 0;

                if (mode < 0.5)
                {
                    // =========================================================================
                    // Mode 0: JOJO PART 4 / KILLER QUEEN MANGA BOMB-SIGHT BLAST ZONE
                    // Ink-dominant manga contour, brass 45° stand calipers, 4 inward cardinal fangs,
                    // bold Hirohiko Araki diagonal hatch band, broken 4-arc contracting viewfinder,
                    // and engraved Killer Queen cat-eared skull emblem in the center!
                    // p1 = attackProgress (0..1), p2 = locked (0 or 1), p3 = phase
                    // =========================================================================
                    float prog = saturate(p1);
                    float locked = saturate(p2);
                    float phase = p3;
                    float clipOuter = 1.0 - smoothstep(0.994, 1.0, r);
                    if (clipOuter <= 0.001) return half4(0, 0, 0, 0);

                    // Angular masks for 45° diagonal brass calipers and 0°/90°/180°/270° cardinal fangs
                    float diagA = abs(frac(normA * 4.0) - 0.5);       // 0 at 45, 135, 225, 315 deg
                    float cardA = abs(frac(normA * 4.0 + 0.5) - 0.5); // 0 at 0, 90, 180, 270 deg

                    // 1. Pitch-black manga-inked outer boundary rail at exact r = 0.976 (exact BlastRadius!)
                    //    Keep a thick dark ink outline around a razor crimson pinstripe (never a flat glowing tube).
                    float outerInk = LineMask(r - 0.972, 0.022, aa);
                    float outerCore = LineMask(r - 0.972, 0.0075, aa);
                    float innerRailInk = LineMask(r - 0.916, 0.0085, aa);

                    // When tracking (not locked yet), cleanly break outer rail into 16 optical dashes
                    float dashMask = 1.0;
                    if (locked < 0.5)
                    {
                        float dSeg = frac(normA * 16.0 - phase * 0.25);
                        dashMask = smoothstep(0.08, 0.14, dSeg) * smoothstep(0.76, 0.70, dSeg);
                    }
                    outerInk *= lerp(dashMask, 1.0, locked);
                    outerCore *= lerp(dashMask, 1.0, locked);

                    // 2. 4 bold KILLER QUEEN BRASS/GOLD mechanical calipers hugging the 45° diagonals!
                    //    Distinct gold-over-ink contrast breaks the red circle visually into a precision stand device.
                    float clampArc = smoothstep(0.145, 0.120, diagA);
                    float clampNotch = 1.0 - smoothstep(0.018, 0.026, abs(diagA - 0.055)); // sleek mechanical split!
                    float clampShape = clampArc * (1.0 - clampNotch * 0.45);
                    float clampR = lerp(0.958, 0.946, locked);
                    float clampInk = LineMask(r - clampR, 0.036, aa) * clampShape;
                    float clampBrass = LineMask(r - clampR, 0.016, aa) * clampShape;

                    // 3. 4 sharp inward-pointing triangular cardinal FANGS at 0/90/180/270 deg!
                    float cardArcLen = cardA * (6.2831853 * max(0.25, r) / 4.0);
                    float fangDepth = saturate((0.972 - r) / 0.125); // 0 at rim, 1 at inner tip r = 0.847
                    float fangHalfW = (1.0 - fangDepth) * 0.072;
                    float inFangBand = smoothstep(0.842 - aa, 0.842 + aa, r) * smoothstep(0.976 + aa, 0.976 - aa, r);
                    float fangInk = (1.0 - smoothstep(max(0.0, fangHalfW - aa), fangHalfW + aa + 0.016, cardArcLen)) * inFangBand;
                    float fangFill = (1.0 - smoothstep(max(0.0, fangHalfW - 0.014 - aa), max(0.002, fangHalfW - 0.010) + aa, cardArcLen)) * inFangBand;

                    // 4. 24 fine optical vernier ticks between the clamps & fangs
                    float tickCoord = frac(normA * 24.0 + 0.5) - 0.5;
                    float tickDist = abs(tickCoord) * (6.2831853 * r / 24.0);
                    float tickBand = smoothstep(0.888 - aa, 0.888 + aa, r) * smoothstep(0.922 + aa, 0.922 - aa, r);
                    float tickMask = LineMask(tickDist, 0.006, aa) * tickBand * (1.0 - fangInk);

                    // 5. Bold Hirohiko Araki comic diagonal cross-hatch danger band (r = 0.72..0.915)
                    //    Higher contrast manga ink stripes, denser inside the 4 quadrants!
                    float hatchBand = smoothstep(0.71, 0.84, r) * smoothstep(0.918, 0.896, r);
                    float hatchWave = abs(frac((p.x + p.y) * 10.5 - phase * 0.28) - 0.5);
                    float hatchLine = 1.0 - smoothstep(0.12, 0.21, hatchWave);
                    float hatchMask = hatchLine * hatchBand * lerp(0.32, 0.58, locked * (0.65 + 0.35 * prog));

                    // Subtle dark shadow band under the hatch so ink reads crisply on bright concrete
                    float rimTint = smoothstep(0.72, 0.94, r) * smoothstep(0.985, 0.94, r) * lerp(0.14, 0.24, locked);

                    // 6. BROKEN 4-ARC contracting viewfinder timing brackets (NO continuous bright yellow laser ring!)
                    //    4 sleek dark-inked amber-crimson arcs shrinking smoothly from 0.86 -> 0.28, open at the 45° corners!
                    float sweepR = lerp(0.86, 0.28, prog * prog);
                    float sweepArcMask = smoothstep(0.12, 0.16, diagA); // clean gaps at all 4 diagonals!
                    float sweepInk = LineMask(r - sweepR, 0.020, aa) * sweepArcMask;
                    float sweepCore = LineMask(r - sweepR, 0.0085, aa) * sweepArcMask;

                    // 4 sharp inward crosshair arrowheads riding the 4 cardinal points of the contracting arcs!
                    float needleHalfW = saturate((r - (sweepR - 0.088)) / 0.088) * 0.036;
                    float inNeedle = smoothstep(sweepR - 0.090 - aa, sweepR - 0.086 + aa, r)
                        * smoothstep(sweepR + 0.018 + aa, sweepR + 0.010 - aa, r);
                    float needleInk = (1.0 - smoothstep(max(0.0, needleHalfW - aa), needleHalfW + 0.014 + aa, cardArcLen)) * inNeedle;
                    float needleCore = (1.0 - smoothstep(max(0.0, needleHalfW - 0.011 - aa), max(0.002, needleHalfW - 0.007) + aa, cardArcLen)) * inNeedle;

                    // 7. Bold Engraved Killer Queen cat-eared skull emblem right at impact center (r < 0.26)
                    float skullScale = lerp(0.22, 0.26, prog);
                    float2 sq = p / skullScale;
                    float eyeMask;
                    float sDist = KillerQueenSkullSdf(sq, eyeMask);
                    float inSkullBox = step(r, skullScale * 1.15);
                    float skullOutline = (1.0 - smoothstep(0.008, 0.092, abs(sDist))) * inSkullBox;
                    float skullFill = (1.0 - smoothstep(-0.02, 0.02, sDist)) * inSkullBox;
                    float skullEyes = eyeMask * inSkullBox * step(sDist, 0.18);
                    float skullVis = lerp(0.58, 0.96, locked * (0.60 + 0.40 * prog));

                    // Compose crisp ink-backed JoJo manga graphics!
                    float totalInk = saturate(
                        outerInk * 0.96 + innerRailInk * 0.78 + clampInk * 0.98 + fangInk * 0.96
                        + sweepInk * 0.94 + needleInk * 0.95 + tickMask * 0.80
                        + skullOutline * skullVis * 0.96 + hatchMask * 0.78);
                    float crimsonLines = saturate(outerCore * 1.10 + fangFill * 1.15);
                    float brassDetails = saturate(clampBrass * 1.25 + tickMask * 0.40);
                    float sweepDetails = saturate(sweepCore * 1.18 + needleCore * 1.25);

                    float3 rimRed = lerp(accent, primary, locked);
                    // Warm Killer Queen burnished gold-amber (never washed-out pastel yellow!)
                    float3 sweepCol = lerp(float3(1.12, 0.56, 0.14), float3(1.38, 0.84, 0.24), 0.35 + 0.65 * prog);
                    float nightBoost = lerp(1.0, 1.26, night);

                    float3 baseTint = lerp(ink, primary * 0.45, 0.35) * rimTint;
                    float3 hatchRgb = lerp(ink, primary * 0.52, 0.26) * hatchMask;
                    float3 skullRgb = ink * (skullOutline * skullVis * 0.95)
                        + lerp(primary * 0.78, accent * 0.85, prog * 0.35) * (skullFill * skullVis * 0.52 * nightBoost)
                        + float3(1.45, 0.90, 0.25) * (skullEyes * skullVis * (0.28 + 0.72 * prog) * nightBoost);

                    // Paint order: dark ink casing FIRST, vivid brass/crimson/amber INSIDE the ink!
                    float inkVis = lerp(0.94, 0.76, night);
                    rgb = baseTint + hatchRgb + skullRgb
                        + ink * (totalInk * inkVis)
                        + rimRed * (crimsonLines * 1.05 * nightBoost)
                        + accent * (brassDetails * 1.18 * nightBoost)
                        + sweepCol * (sweepDetails * 1.12 * nightBoost);
                    alpha = saturate(
                        totalInk * lerp(0.92, 0.78, night)
                        + rimTint
                        + skullFill * skullVis * 0.50
                        + (crimsonLines + brassDetails + sweepDetails) * 0.55);
                }
                else if (mode < 1.5)
                {
                    // =========================================================================
                    // Mode 1: FLIPPED / CRACKED ARMOR IMPACT SEAL
                    // Heavy jagged asphalt cracks + 3 broken Killer Queen brass/gunmetal gear arcs!
                    // p1 = phase, p2 = flipProgress, p3 = urgency
                    // =========================================================================
                    float phase = p1;
                    float clipOuter = 1.0 - smoothstep(0.96, 1.0, r);
                    if (clipOuter <= 0.001) return half4(0, 0, 0, 0);

                    // 1. Bold jagged asphalt impact cracks radiating from under the overturned dome
                    float crackSector = floor(normA * 8.0);
                    float crackSeed = Hash11(crackSector * 3.17 + 1.4);
                    float zigzag = sin(r * 24.0 + crackSeed * 9.0) * 0.055;
                    float crackAngle = abs(frac(normA * 8.0 + zigzag) - 0.5) * (6.2831853 * max(0.10, r) / 8.0);
                    float crackLen = 0.62 + crackSeed * 0.34;
                    float crackW = lerp(0.032, 0.007, saturate(r / crackLen));
                    float cracks = (1.0 - smoothstep(crackW * 0.35, crackW + aa, crackAngle))
                        * smoothstep(0.14, 0.24, r) * smoothstep(crackLen, crackLen - 0.14, r);
                    // Subtle dusty stone rim along cracks so they stay readable at night!
                    float crackLip = (1.0 - smoothstep(crackW, crackW * 2.1 + aa, crackAngle))
                        * (1.0 - cracks) * smoothstep(0.16, 0.26, r) * smoothstep(crackLen, crackLen - 0.14, r) * night * 0.42;

                    // 2. 3 broken rotating Killer Queen brass-and-gunmetal mechanical caution arcs
                    float rotA = frac(normA - phase * 0.20);
                    float seg3 = frac(rotA * 3.0);
                    float arcSeg = smoothstep(0.10, 0.15, seg3) * smoothstep(0.58, 0.53, seg3);
                    float gearInk = LineMask(r - 0.80, 0.044, aa) * arcSeg;
                    float gearCore = LineMask(r - 0.80, 0.018, aa) * arcSeg;
                    // Mechanical cog teeth stepping outward along the broken arcs
                    float teeth = step(0.45, frac(rotA * 24.0)) * smoothstep(0.81, 0.83, r) * smoothstep(0.91, 0.89, r) * arcSeg;
                    float teethCore = step(0.55, frac(rotA * 24.0)) * smoothstep(0.83, 0.85, r) * smoothstep(0.89, 0.87, r) * arcSeg;

                    // 3. Sharp comic electric spark zigzags snapping off the jammed treads
                    float zapSeg = frac(normA * 4.0 + phase * 0.55);
                    float zap = (1.0 - smoothstep(0.006, 0.022, abs(zapSeg - 0.5) * r))
                        * smoothstep(0.28, 0.36, r) * smoothstep(0.72, 0.64, r)
                        * step(0.42, sin(phase * 19.0 + floor(normA * 4.0) * 2.1));

                    float darkInk = saturate(cracks * 0.96 + gearInk * 0.96 + teeth * 0.90);
                    float nightBoost = lerp(1.0, 1.25, night);
                    rgb = ink * (darkInk * lerp(0.95, 0.72, night))
                        + float3(0.45, 0.48, 0.56) * crackLip
                        + primary * ((gearCore * 1.15 + teethCore * 0.85) * nightBoost)
                        + accent * (zap * 1.50 * nightBoost);
                    alpha = saturate(darkInk * 0.92 + crackLip + gearCore * 0.55 + zap * 0.55) * clipOuter;
                }
                else if (mode < 2.5)
                {
                    // =========================================================================
                    // Mode 2: ECHOES ACT 3 "3 FREEZE" SHATTERED CONCRETE GRAVITY CRATER ON KIRA
                    // ZERO glowing neon rings! Pure pitch-black comic concrete depression + jagged
                    // radial spiderweb fractures + irregular broken stone rings + deep plum pressure inside cracks!
                    // p1 = phase, p2 = strength (0..1), p3 = unused
                    // =========================================================================
                    float phase = p1;
                    float clipOuter = 1.0 - smoothstep(0.96, 1.0, r);
                    if (clipOuter <= 0.001) return half4(0, 0, 0, 0);

                    // Heavy sunken asphalt shadow dent pressed straight down into the concrete
                    float dent = smoothstep(0.84, 0.14, r) * lerp(0.48, 0.34, night);

                    // 1. 11 bold jagged radial shattered-concrete fractures
                    float cSec = floor(normA * 11.0);
                    float cHash = Hash11(cSec * 4.71 + 2.3);
                    float jag = sin(r * 21.0 + cHash * 11.0) * 0.065 + sin(r * 37.0 - cHash * 7.0) * 0.025;
                    float cDist = abs(frac(normA * 11.0 + jag) - 0.5) * (6.2831853 * max(0.10, r) / 11.0);
                    float cReach = 0.56 + cHash * 0.40;
                    float cW = lerp(0.036, 0.008, saturate(r / cReach));
                    float radCracks = (1.0 - smoothstep(cW * 0.35, cW + aa, cDist))
                        * smoothstep(0.08, 0.18, r) * smoothstep(cReach, cReach - 0.10, r);

                    // 2. Irregular jagged concentric concrete spiderweb fracture rings (broken stone slabs, NOT smooth circles!)
                    float slabR1 = 0.44 + (cHash - 0.5) * 0.14 + sin(a * 7.0 + 1.3) * 0.04;
                    float slabR2 = 0.72 + (Hash11(cSec * 2.13 + 5.7) - 0.5) * 0.16 + sin(a * 5.0 - 0.8) * 0.05;
                    float web1 = LineMask(r - slabR1, 0.018, aa) * step(0.18, Hash11(cSec * 1.9 + 0.3));
                    float web2 = LineMask(r - slabR2, 0.014, aa) * step(0.32, Hash11(cSec * 3.7 + 1.1));
                    float cracks = saturate(radCracks + web1 * 0.88 + web2 * 0.78);

                    // Subtle heavy Stand-pressure pulse ONLY tucked deep inside the fracture seams (NO floating outer ring!)
                    float pulseWave = 0.55 + 0.45 * sin(phase * 5.5 - r * 7.5);
                    float fissureGlow = cracks * smoothstep(0.86, 0.22, r) * pulseWave * lerp(0.55, 0.95, night);

                    // Dusty concrete highlight lip on night ground so shattered stone reads clearly in darkness
                    float stoneLip = (1.0 - smoothstep(cW, cW * 2.2 + aa, cDist)) * (1.0 - radCracks)
                        * smoothstep(0.12, 0.24, r) * smoothstep(cReach, cReach - 0.12, r) * night * 0.36;

                    rgb = ink * (dent * 0.92 + cracks * lerp(0.95, 0.75, night))
                        + float3(0.46, 0.38, 0.54) * stoneLip
                        + primary * (fissureGlow * 0.78);
                    alpha = saturate(dent + cracks * 0.94 + stoneLip) * clipOuter;
                }
                else if (mode < 3.5)
                {
                    // =========================================================================
                    // Mode 3: OPTICAL THERMAL VIEWFINDER CORNER BRACKETS (Focused Prey / Heat Mark)
                    // 4 crisp diamond-angled inked L-brackets with inward corner ticks (ZERO circle!)
                    // p1 = isFocused, p2 = pulse, p3 = phase
                    // =========================================================================
                    float focused = saturate(p1);
                    float pulse = saturate(p2);
                    float2 ap = abs(p);
                    float box = max(ap.x, ap.y);
                    float outer = lerp(0.82, 0.88 - 0.06 * pulse, focused);
                    float thickInk = lerp(0.055, 0.074, focused);
                    float thickCore = lerp(0.026, 0.036, focused);

                    float cornerLen = lerp(0.30, 0.44, focused);
                    float inCorner = smoothstep(outer - cornerLen - aa, outer - cornerLen + aa, min(ap.x, ap.y));
                    float frameInk = LineMask(box - outer, thickInk, aa) * inCorner;
                    float frameCore = LineMask(box - outer, thickCore, aa) * inCorner;

                    // Subtle diagonal inner ticks pointing toward the prey
                    float diag = abs(ap.x - ap.y);
                    float diagTick = (1.0 - smoothstep(0.012, 0.028, diag))
                        * smoothstep(outer - 0.20, outer - 0.16, box)
                        * smoothstep(outer - 0.02, outer - 0.05, box) * focused;

                    float totalInk = saturate(frameInk * 0.96 + diagTick * 0.88);
                    float nightBoost = lerp(1.0, 1.32, night);
                    float3 col = lerp(accent, primary, focused * (0.68 + 0.32 * pulse));
                    rgb = ink * (totalInk * lerp(0.94, 0.62, night))
                        + col * ((frameCore * 1.30 + diagTick * 1.15) * nightBoost);
                    alpha = saturate(totalInk * 0.92 + frameCore * 0.50);
                }
                else
                {
                    // =========================================================================
                    // Mode 4: ASYMMETRIC RADIAL MANGA PRESSURE & DUST BURST (ZERO closed wavy hoop!)
                    // Broken jagged ink speed-streaks + outward blast dust rays grounding the detonation!
                    // p1 = age (0..1), p2 = seed, p3 = sharpness
                    // =========================================================================
                    float age = saturate(p1);
                    float seed = p2;
                    float fade = pow(1.0 - age, 1.65);
                    float clipOuter = 1.0 - smoothstep(0.985, 1.0, r);
                    if (fade * clipOuter <= 0.003) return half4(0, 0, 0, 0);

                    // High-frequency radial manga speed-lines & asymmetric torn shock lobes
                    float rayCount = 36.0;
                    float rayIdx = floor(normA * rayCount);
                    float rayRnd = Hash11(rayIdx * 7.31 + seed * 3.1);
                    float rayFrac = abs(frac(normA * rayCount) - 0.5) * 2.0; // 0 at ray center, 1 at gap

                    // Asymmetric broken shock lobes so it NEVER reads as a uniform closed circle!
                    float lobeMask = saturate(0.45 + 0.65 * sin(a * 5.0 + seed * 4.1) + 0.35 * cos(a * 9.0 - seed * 2.7));
                    float outerReach = lerp(0.70, 0.98, rayRnd) * (0.84 + 0.16 * lobeMask);
                    float innerStart = max(0.30, outerReach - lerp(0.42, 0.24, age));

                    float alongRay = smoothstep(innerStart, innerStart + 0.14, r) * smoothstep(outerReach, outerReach - 0.07, r);
                    // Sharp tapering manga ink fangs (thickest near base, razor-sharp at tip)
                    float fangWidth = lerp(0.58, 0.08, saturate((r - innerStart) / max(0.08, outerReach - innerStart)));
                    float fangMask = (1.0 - smoothstep(fangWidth * 0.45, fangWidth + 0.10, rayFrac)) * alongRay * step(0.18, rayRnd);

                    // Ground-skimming dark charcoal smoke gusts tucked inside the blast perimeter
                    float gustBand = smoothstep(0.42, 0.72, r) * smoothstep(0.92, 0.68, r) * lobeMask;
                    float gustNoise = 0.5 + 0.5 * sin(a * 11.0 + seed * 2.3 + r * 6.0) * cos(a * 17.0 - r * 9.0);
                    float smokeGust = gustBand * smoothstep(0.28, 0.78, gustNoise) * 0.55;

                    float totalInk = saturate((fangMask * 0.92 + smokeGust * 0.85) * fade);
                    float emberCore = saturate(fangMask * smoothstep(0.84, 0.48, r) * (1.0 - age * 0.75) * fade);
                    float nightBoost = lerp(1.0, 1.22, night);

                    rgb = ink * (totalInk * lerp(0.92, 0.68, night))
                        + lerp(primary, accent, saturate(1.0 - r * 0.7)) * (emberCore * 1.15 * nightBoost);
                    alpha = saturate(totalInk * 0.88 + emberCore * 0.35) * clipOuter;
                }

                rgb *= alphaIn;
                alpha *= alphaIn;
                rgb = MixFogColor(rgb, unity_FogColor.rgb * alpha, IN.fogFactor);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
