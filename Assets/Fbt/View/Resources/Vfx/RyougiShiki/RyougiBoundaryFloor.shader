Shader "Fbt/RyougiBoundaryFloor"
{
    Properties
    {
        _SlashTex ("Authored Calligraphic Slash Brush", 2D) = "white" {}
        _NoiseTex ("Authored Washi & Crack Grain", 2D) = "gray" {}
        // _FloorParams = (Time, Charge01, RealmAlpha, ArenaRadiusMeters)
        _FloorParams ("Time, Charge01, RealmAlpha, ArenaRadiusM", Vector) = (0, 0, 1, 15.36)
        // _SlashParams = (DeathLines01, SeverIntensity, SeverSweep01, RiftOpen01)
        _SlashParams ("DeathLines01, SeverIntensity, SeverSweep01, RiftOpen01", Vector) = (0, 0, 0, 0)
        // _DeathParams = (ApexConverge01, EyeStrip01, StripMinV, SpaceShear01)
        _DeathParams ("ApexConverge01, EyeStrip01, StripMinV, SpaceShear01", Vector) = (0, 0, 0.64, 0)
        _StageOrigin ("Stage Origin WS", Vector) = (31.36, 2.56, -64.0, 0)
        _RootWorldPos ("Void Shiki Reflection World Pos", Vector) = (31.36, 1.0, -22.0, 0)
        _InkColor ("Warm Sumi Sepia Ink (sRGB)", Color) = (0.20, 0.14, 0.13, 1.0)
        _GoldColor ("Pale Gold Whisper (sRGB)", Color) = (0.86, 0.70, 0.50, 1.0)
        _CrimsonColor ("Line of Death Warm Vermilion (sRGB)", Color) = (0.80, 0.16, 0.20, 1.0)
        _MysticCyan ("Mystic Eye Subtle Pearl (sRGB)", Color) = (0.85, 0.94, 0.98, 1.0)
        // Live fighter anchors: (localX, localZ, poolGlow, shadowStrength)
        _Fighter0 ("Fighter 0", Vector) = (0, -3.4, 0.8, 1.0)
        _Fighter1 ("Fighter 1", Vector) = (0,  2.6, 0.6, 1.0)
        _Fighter2 ("Fighter 2", Vector) = (999, 999, 0, 0)
        _Fighter3 ("Fighter 3", Vector) = (999, 999, 0, 0)
        // Expanding stillness ripples: (localX, localZ, ageSec, strength)
        _Ripple0 ("Ripple 0", Vector) = (0, 0, 10, 0)
        _Ripple1 ("Ripple 1", Vector) = (0, 0, 10, 0)
    }

    SubShader
    {
        // Renders strictly on the ground plane at Background+50 (AFTER Sky Background+40,
        // BEFORE Void Shiki Background+70 and Playable Fighters Geometry 2000!) ->
        // Pure-white spatial cuts & Root emptiness NEVER overlap heroes!
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Background+50"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "RyougiBoundaryFloor"
            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_SlashTex); SAMPLER(sampler_SlashTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _FloorParams;
                float4 _SlashParams;
                float4 _DeathParams;
                float4 _StageOrigin;
                float4 _RootWorldPos;
                float4 _InkColor;
                float4 _GoldColor;
                float4 _CrimsonColor;
                float4 _MysticCyan;
                float4 _Fighter0;
                float4 _Fighter1;
                float4 _Fighter2;
                float4 _Fighter3;
                float4 _Ripple0;
                float4 _Ripple1;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posWS      : TEXCOORD0;
                float2 localXZ    : TEXCOORD1;
            };

            float3 SrgbToLin(float3 c)
            {
                return pow(max(c, 0.0), 2.2);
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(234.34, 435.345));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            float2 Hash22(float2 p)
            {
                float n = sin(dot(p, float2(41.0, 289.0)));
                return frac(float2(262144.0, 32768.0) * n);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash21(i), Hash21(i + float2(1.0, 0.0)), u.x),
                    lerp(Hash21(i + float2(0.0, 1.0)), Hash21(i + float2(1.0, 1.0)), u.x),
                    u.y);
            }

            float Fbm(float2 p)
            {
                float s = 0.0;
                float a = 0.5;
                for (int i = 0; i < 3; i++)
                {
                    s += ValueNoise(p) * a;
                    p = p * 2.04 + float2(11.7, 6.9);
                    a *= 0.5;
                }
                return s;
            }

            float VoronoiEdge(float2 p)
            {
                float2 n = floor(p);
                float2 f = frac(p);
                float2 mg = 0.0, mr = 0.0;
                float md = 8.0;
                [unroll]
                for (int j = -1; j <= 1; j++)
                {
                    [unroll]
                    for (int i = -1; i <= 1; i++)
                    {
                        float2 g = float2((float)i, (float)j);
                        float2 o = Hash22(n + g) * 0.74 + 0.13;
                        float2 r = g + o - f;
                        float d = dot(r, r);
                        if (d < md) { md = d; mr = r; mg = g; }
                    }
                }
                md = 8.0;
                [unroll]
                for (int j2 = -1; j2 <= 1; j2++)
                {
                    [unroll]
                    for (int i2 = -1; i2 <= 1; i2++)
                    {
                        float2 g = mg + float2((float)i2, (float)j2);
                        float2 o = Hash22(n + g) * 0.74 + 0.13;
                        float2 r = g + o - f;
                        if (dot(mr - r, mr - r) > 0.0001)
                            md = min(md, dot(0.5 * (mr + r), normalize(r - mr)));
                    }
                }
                return md;
            }

            float RingRipple(float2 p, float4 rip)
            {
                if (rip.w <= 0.001 || rip.z > 2.6) return 0.0;
                float d = length(p - rip.xy);
                float waveR = 0.35 + rip.z * 3.8;
                float fade = exp(-rip.z * 1.45) * rip.w;
                float ringA = exp(-pow((d - waveR) * 4.8, 2.0));
                float ringB = exp(-pow((d - waveR * 0.68) * 6.4, 2.0)) * 0.36;
                return (ringA + ringB) * fade;
            }

            // PURE LUMINOUS WHITE EMPTINESS OF THE ROOT (「」 — 空の境界):
            // 100% pure white with subtle silky white-on-white parallax light-depth beneath the severed floor!
            float3 EvalPureWhiteRootParallax(float2 p, float3 viewDir, float t)
            {
                float invY = 1.0 / max(0.32, abs(viewDir.y));
                float2 pMid  = p - viewDir.xz * (invY * 2.2);
                float2 pDeep = p - viewDir.xz * (invY * 4.8);

                float veil1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, pMid * 0.055 + float2(t * 0.012, -t * 0.008)).r;
                float veil2 = SAMPLE_TEXTURE2D(_SlashTex, sampler_SlashTex, float2(frac(pDeep.x * 0.065 + pDeep.y * 0.045 + t * 0.015), frac(pDeep.y * 0.09))).r;

                // Strictly pure neutral white (zero blue, zero red, zero dark!) calibrated crisp for URP Neutral Tonemap + Bloom!
                float3 softWhite    = float3(1.52, 1.52, 1.52);
                float3 radiantWhite = float3(1.92, 1.92, 1.92);
                return lerp(softWhite, radiantWhite, smoothstep(0.18, 0.88, veil1 * 0.55 + veil2 * 0.45));
            }

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.posWS);
                OUT.localXZ = OUT.posWS.xz - _StageOrigin.xz;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float2 p = IN.localXZ;
                float dist = length(p);
                float t = _FloorParams.x;
                float realmAlpha = saturate(_FloorParams.z);
                float arenaR = max(6.0, _FloorParams.w);

                float deathLines = saturate(_SlashParams.x);
                float severInt = saturate(_SlashParams.y);
                float severSweep = saturate(_SlashParams.z);
                float riftOpen = saturate(_SlashParams.w);
                float apexConverge = saturate(_DeathParams.x);
                float eyeCyanMix = saturate(_DeathParams.y);
                float stripMinV = _DeathParams.z;
                float spaceShear = saturate(_DeathParams.w);
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                float3 viewDir = normalize(_WorldSpaceCameraPos.xyz - IN.posWS);

                // Seamless soft painterly fade melting infinitely into the warm sunlit apricot-ivory sky
                float innerDisk = 1.0 - smoothstep(arenaR * 0.58, arenaR * 1.24, dist);
                float outerMist = 1.0 - smoothstep(arenaR * 0.86, arenaR * 1.75, dist);
                float mistWisp = Fbm(p * float2(0.10, 0.24) + float2(t * 0.015, -t * 0.008));
                float stripClear = 1.0 - smoothstep(stripMinV - 0.03, stripMinV + 0.01, screenUV.y) * eyeCyanMix;
                float outerAlpha = saturate(innerDisk * 0.90 + outerMist * smoothstep(0.24, 0.82, mistWisp) * 0.34) * realmAlpha * stripClear;
                if (outerAlpha <= 0.003)
                    discard;

                // =========================================================================
                // GRACEFUL CURVED CALLIGRAPHIC GROUND SEVER CUTS (100% UNDER HEROES!)
                // Smooth curved katana paths with fwidth antialiasing -> ZERO dotted wires!
                // =========================================================================
                float2 cutAxis = normalize(float2(0.76, -0.65));
                float2 cutNorm = float2(-cutAxis.y, cutAxis.x);
                float along = dot(p, cutAxis);
                float perp  = dot(p, cutNorm);
                float bow1 = -0.014 * along * along + 0.45;
                float jag1 = (SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(along * 0.085 + 0.3, 0.42)).r - 0.5) * 0.13;
                float signedPerp = perp + bow1 + jag1;
                float dCut = abs(signedPerp);
                float fwCut = max(fwidth(signedPerp), 0.012);

                // Curved ground spatial cut #2 (graceful oblique counter-arc across the arena floor)
                float2 c2Axis = normalize(float2(0.92, 0.39));
                float2 c2Norm = float2(-c2Axis.y, c2Axis.x);
                float along2 = dot(p - float2(-0.6, -1.8), c2Axis);
                float bow2 = 0.018 * along2 * along2 - 0.35;
                float jag2 = (SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(along2 * 0.095 + 1.7, 0.71)).r - 0.5) * 0.10;
                float signedPerp2 = dot(p - float2(-0.6, -1.8), c2Norm) + bow2 + jag2;
                float dCut2 = abs(signedPerp2);
                float fwCut2 = max(fwidth(signedPerp2), 0.012);

                // Curved ground spatial cut #3 (steep poetic porcelain fracture across left-center floor)
                float2 c3Axis = normalize(float2(0.38, -0.925));
                float2 c3Norm = float2(-c3Axis.y, c3Axis.x);
                float along3 = dot(p - float2(-2.2, 0.8), c3Axis);
                float bow3 = -0.016 * along3 * along3 + 0.25;
                float jag3 = (SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(along3 * 0.09 + 3.1, 0.29)).r - 0.5) * 0.09;
                float signedPerp3 = dot(p - float2(-2.2, 0.8), c3Norm) + bow3 + jag3;
                float dCut3 = abs(signedPerp3);
                float fwCut3 = max(fwidth(signedPerp3), 0.012);

                // Delicate splinter cut #4 branching gracefully off the right side of the main seam
                float2 c4Axis = normalize(float2(0.54, 0.84));
                float2 c4Norm = float2(-c4Axis.y, c4Axis.x);
                float along4 = dot(p - float2(3.2, -1.6), c4Axis);
                float bow4 = 0.022 * along4 * along4;
                float jag4 = (SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(along4 * 0.11 + 5.2, 0.61)).r - 0.5) * 0.08;
                float signedPerp4 = dot(p - float2(3.2, -1.6), c4Norm) + bow4 + jag4;
                float dCut4 = abs(signedPerp4);
                float fwCut4 = max(fwidth(signedPerp4), 0.012);

                // =========================================================================
                // SPATIAL SHARD DISPLACEMENT ON THE GROUND PLANE (sliced handmade washi panes!)
                // =========================================================================
                float pane1 = (signedPerp >= 0.0 ? 1.0 : -1.0);
                float pane2 = (signedPerp2 >= 0.0 ? 1.0 : -1.0);
                float pane3 = (signedPerp3 >= 0.0 ? 1.0 : -1.0);
                float activeShear = max(spaceShear, riftOpen * 0.55);
                float2 pShear = p
                    + cutAxis * (pane1 * activeShear * 1.15 * exp(-dCut * 0.09))
                    + c2Axis  * (pane2 * spaceShear  * 0.52 * smoothstep(0.20, 0.72, spaceShear) * exp(-dCut2 * 0.12))
                    + c3Axis  * (pane3 * spaceShear  * 0.36 * smoothstep(0.42, 0.88, spaceShear) * exp(-dCut3 * 0.14));

                // Warm sunlit apricot-peach painterly brushwork wash (slightly enriched warm peach so PURE WHITE cuts shine!)
                float brush1 = Fbm(pShear * float2(0.10, 0.52) + float2(t * 0.012, -t * 0.006));
                float brush2 = Fbm(pShear * float2(0.26, 1.30) - float2(t * 0.016, t * 0.010));
                float stroke = smoothstep(0.20, 0.84, brush1 * 0.64 + brush2 * 0.36);

                float3 warmApricot = SrgbToLin(float3(0.895, 0.752, 0.612)) * 1.22;
                float3 softPeach   = SrgbToLin(float3(0.950, 0.856, 0.745)) * 1.28;
                float3 sunlitCream = SrgbToLin(float3(0.986, 0.946, 0.878)) * 1.34;
                float3 milkIvory   = SrgbToLin(float3(0.998, 0.990, 0.966)) * 1.44;
                float3 pureWhite   = float3(1.88, 1.88, 1.88);
                float3 crimLin     = SrgbToLin(_CrimsonColor.rgb) * 1.24;
                float3 sepiaEdge   = SrgbToLin(float3(0.42, 0.31, 0.25)) * 0.86; // razor-crisp warm-taupe cut edge framing pure white!
                float3 inkLin      = SrgbToLin(_InkColor.rgb);

                float radialCream = smoothstep(0.14, 1.05, dist / arenaR);
                float3 col = lerp(warmApricot, softPeach, stroke * 0.66 + radialCream * 0.34);
                col = lerp(col, sunlitCream, smoothstep(0.56, 0.95, brush2) * 0.42);

                // Subtle fractured pane tonal shift (pure warm-apricot vs sunlit-white lift — ZERO blue/color tint!)
                if (activeShear > 0.01)
                {
                    float shardSign = pane1 * 0.60 + pane2 * 0.25 * smoothstep(0.20, 0.70, spaceShear) + pane3 * 0.15 * smoothstep(0.40, 0.85, spaceShear);
                    float nearFault = saturate(exp(-dCut * 0.14) + exp(-dCut2 * 0.18) * 0.55 + exp(-dCut3 * 0.20) * 0.40);
                    float3 liftPane = sunlitCream * 1.06;
                    float3 shadePane = warmApricot * 0.92;
                    col = lerp(col, shardSign > 0.0 ? liftPane : shadePane, abs(shardSign) * nearFault * activeShear * 0.26 * innerDisk);
                }

                float fresnel = pow(1.0 - saturate(viewDir.y), 2.5);
                col = lerp(col, milkIvory, fresnel * 0.34);

                // Subtle settled russet-peach petal flecks (cleanly displaced across sheared panes!)
                float fleckGrid = Hash21(floor(pShear * 1.40));
                float fleckLocal = length(frac(pShear * 1.40) - 0.5);
                float fleckMask = step(0.925, fleckGrid) * (1.0 - smoothstep(0.08, 0.22, fleckLocal)) * innerDisk;
                col = lerp(col, SrgbToLin(float3(0.74, 0.48, 0.41)) * 1.15, fleckMask * 0.26);

                // Ultra-delicate walkable sanctuary boundary whisper at arenaR = 15.36 m
                float dEdge = dist - arenaR;
                float fwEdge = max(fwidth(dist), 0.032);
                float nearCamFade = 1.0 - smoothstep(0.48, 0.68, screenUV.y);
                float outerWhisper = exp(-pow(dEdge / (0.11 + fwEdge * 0.6), 2.0)) * nearCamFade;
                float innerWhisper = exp(-pow((dEdge + 0.55) / (0.052 + fwEdge * 0.6), 2.0)) * 0.22 * nearCamFade;
                float3 rimCol = lerp(SrgbToLin(_GoldColor.rgb) * 1.10, inkLin, 0.20);
                col = lerp(col, rimCol, saturate(outerWhisper * 0.20 + innerWhisper * 0.12));

                // =========================================================================
                // QUIET LINES & POINTS OF DEATH (hushing gently as the pure-white spatial cuts take over!)
                // =========================================================================
                float webQuiet = 1.0 - smoothstep(0.20, 0.85, spaceShear) * 0.65;
                if (deathLines > 0.01 && webQuiet > 0.02)
                {
                    float2 warpVec = float2(
                        Fbm(pShear * 0.22 + float2(2.4, -1.8)) - 0.5,
                        Fbm(pShear * 0.22 + float2(-4.1, 3.6)) - 0.5) * 2.10;
                    float e1 = VoronoiEdge(pShear * 0.145 + warpVec);
                    float fw1 = max(fwidth(e1), 0.0024);
                    float aaFade1 = saturate(0.048 / max(fw1, 0.011));

                    float cluster = smoothstep(0.36, 0.74, Fbm(pShear * 0.14 + float2(1.2, -0.7)));
                    float expandR = lerp(0.5, arenaR * 1.15, smoothstep(0.0, 0.85, deathLines));
                    float reveal = (1.0 - smoothstep(expandR - 2.4, expandR + 0.6, dist)) * innerDisk;

                    float lineSharp = (1.0 - smoothstep(0.001, 0.0062 + fw1 * 1.35, e1)) * aaFade1;
                    float lineHalo  = (1.0 - smoothstep(0.006, 0.036 + fw1 * 1.9, e1)) * 0.16;
                    float pulse = 0.74 + 0.26 * sin(dist * 0.55 - t * 2.1 + brush1 * 2.4);

                    float webStrength = (lineSharp * 0.62 + lineHalo) * (0.28 + 0.72 * cluster) * reveal * deathLines * pulse * webQuiet;
                    col = lerp(col, crimLin, saturate(webStrength));

                    float2 pts[3] = { float2(0.0, -0.35), float2(-4.6, 1.8), float2(4.4, -1.9) };
                    float ptPulse = 0.74 + 0.26 * sin(t * 2.8);
                    [unroll]
                    for (int pi = 0; pi < 3; pi++)
                    {
                        float dp = length(p - pts[pi]);
                        float ptVis = smoothstep(0.18 + pi * 0.14, 0.45 + pi * 0.14, deathLines) * webQuiet;
                        float ptCore = exp(-dp * dp * 38.0);
                        float ptRing = exp(-pow((dp - 0.36) * 14.0, 2.0)) * 0.44;
                        float ptGlow = exp(-dp * 2.6) * 0.18;
                        col = lerp(col, crimLin, saturate((ptGlow + ptRing) * ptVis * ptPulse));
                        col = lerp(col, inkLin * 0.65 + crimLin * 0.50, saturate(ptCore * 0.82 * ptVis));
                    }
                }

                // =========================================================================
                // ACT 3 & ACT 4: PURE RADIANT WHITE SPATIAL CUTS ON THE GROUND (「」)
                // Strictly PURE WHITE interior + subtle warm-taupe paper-cut thickness bevel (ZERO blue/red/cyan!)
                // =========================================================================
                float cutActivity = max(spaceShear, max(apexConverge * 0.65, max(severInt, riftOpen * 0.75)));
                if (cutActivity > 0.005)
                {
                    float3 whiteVoidCol = EvalPureWhiteRootParallax(p, viewDir, t);

                    // --- Secondary curved pure-white spatial cut #2 ---
                    float vis2 = smoothstep(0.20, 0.60, spaceShear) * (1.0 - smoothstep(0.18, 0.58, severSweep)) * innerDisk;
                    if (vis2 > 0.005)
                    {
                        float taper2 = 1.0 - smoothstep(arenaR * 0.52, arenaR * 0.96, abs(along2));
                        float sweep2 = 1.0 - smoothstep(lerp(-14.0, 15.0, smoothstep(0.16, 0.56, spaceShear)), lerp(-10.0, 19.0, smoothstep(0.16, 0.56, spaceShear)), along2);
                        float halfW2 = lerp(0.018, 0.095, vis2) * taper2 * sweep2;
                        float inside2 = 1.0 - smoothstep(max(0.004, halfW2 - fwCut2 * 1.05), halfW2 + fwCut2 * 1.05, dCut2);
                        // Razor-crisp warm-taupe paper-cut bevel framing pure blinding white interior (no foggy haze!)
                        float bevel2 = exp(-pow((dCut2 - (halfW2 + 0.016)) / max(0.020, fwCut2 * 1.25), 2.0)) * (0.42 + 0.58 * step(0.0, -signedPerp2)) * taper2 * sweep2 * vis2;
                        float glow2 = exp(-max(0.0, dCut2 - halfW2) * 7.5) * taper2 * sweep2 * vis2 * 0.28;

                        col = lerp(col, pureWhite, saturate(glow2));
                        col = lerp(col, sepiaEdge, saturate(bevel2 * 0.68));
                        col = lerp(col, whiteVoidCol, saturate(inside2 * 0.99 * vis2));
                    }

                    // --- Secondary curved pure-white spatial cut #3 ---
                    float vis3 = smoothstep(0.40, 0.80, spaceShear) * (1.0 - smoothstep(0.18, 0.58, severSweep)) * innerDisk;
                    if (vis3 > 0.005)
                    {
                        float taper3 = 1.0 - smoothstep(arenaR * 0.50, arenaR * 0.94, abs(along3));
                        float sweep3 = 1.0 - smoothstep(lerp(-13.0, 14.0, smoothstep(0.36, 0.78, spaceShear)), lerp(-9.0, 18.0, smoothstep(0.36, 0.78, spaceShear)), along3);
                        float halfW3 = lerp(0.016, 0.078, vis3) * taper3 * sweep3;
                        float inside3 = 1.0 - smoothstep(max(0.004, halfW3 - fwCut3 * 1.05), halfW3 + fwCut3 * 1.05, dCut3);
                        float bevel3 = exp(-pow((dCut3 - (halfW3 + 0.015)) / max(0.019, fwCut3 * 1.25), 2.0)) * (0.42 + 0.58 * step(0.0, -signedPerp3)) * taper3 * sweep3 * vis3;
                        float glow3 = exp(-max(0.0, dCut3 - halfW3) * 8.0) * taper3 * sweep3 * vis3 * 0.25;

                        col = lerp(col, pureWhite, saturate(glow3));
                        col = lerp(col, sepiaEdge, saturate(bevel3 * 0.65));
                        col = lerp(col, whiteVoidCol, saturate(inside3 * 0.99 * vis3));
                    }

                    // --- Delicate splinter white cut #4 (branching off right half in late Act 3) ---
                    float vis4 = smoothstep(0.58, 0.92, spaceShear) * (1.0 - smoothstep(0.16, 0.48, severSweep)) * innerDisk;
                    if (vis4 > 0.005)
                    {
                        float taper4 = smoothstep(-2.0, 0.5, along4) * (1.0 - smoothstep(4.5, 11.5, along4));
                        float halfW4 = lerp(0.012, 0.056, vis4) * taper4;
                        float inside4 = 1.0 - smoothstep(max(0.004, halfW4 - fwCut4 * 1.05), halfW4 + fwCut4 * 1.05, dCut4);
                        float bevel4 = exp(-pow((dCut4 - (halfW4 + 0.014)) / max(0.018, fwCut4 * 1.2), 2.0)) * (0.42 + 0.58 * step(0.0, -signedPerp4)) * taper4 * vis4;
                        float glow4 = exp(-max(0.0, dCut4 - halfW4) * 8.5) * taper4 * vis4 * 0.22;

                        col = lerp(col, pureWhite, saturate(glow4));
                        col = lerp(col, sepiaEdge, saturate(bevel4 * 0.60));
                        col = lerp(col, whiteVoidCol, saturate(inside4 * 0.98 * vis4));
                    }

                    // --- PRIMARY DIAGONAL CALLIGRAPHIC PURE-WHITE GROUND SEVER (right between the duelists!) ---
                    float taper1 = 1.0 - smoothstep(arenaR * 0.64, arenaR * 1.04, abs(along));
                    float brushEdge = SAMPLE_TEXTURE2D(_SlashTex, sampler_SlashTex, float2(saturate(along / (arenaR * 2.0) + 0.5), 0.5)).r;
                    float primaryReveal = max(smoothstep(0.02, 0.34, spaceShear), max(apexConverge * 0.5, max(severInt, riftOpen)));
                    float sweepHead = lerp(-15.0, 18.0, smoothstep(0.0, 0.40, max(spaceShear, max(severInt, riftOpen))));
                    float primaryMask = (1.0 - smoothstep(sweepHead - 3.0, sweepHead + 1.5, along)) * taper1 * innerDisk;

                    // Razor-clean pure white katana fissure (0.20 m in Act 3, 0.30 m right after strike, then sleek hairline scar!)
                    float openW = lerp(0.022, 0.20, smoothstep(0.14, 0.96, spaceShear))
                        + severInt * 0.12
                        + riftOpen * 0.032;
                    float halfW1 = openW * (0.74 + 0.26 * brushEdge) * primaryMask;

                    float insideWhite = (1.0 - smoothstep(max(0.005, halfW1 - fwCut * 1.05), halfW1 + fwCut * 1.05, dCut)) * primaryMask * primaryReveal;

                    // Crisp warm-taupe recessed paper-cut edge on both lips (stronger on shadow lip) + tight radiant white bloom!
                    float shadowBevel = exp(-pow((dCut - (halfW1 + 0.022)) / max(0.026, fwCut * 1.35), 2.0))
                        * (0.45 + 0.55 * step(0.0, -signedPerp)) * primaryMask * primaryReveal;
                    float tightWhiteBloom = exp(-max(0.0, dCut - halfW1) * 5.8) * primaryMask * primaryReveal * (0.34 + 0.22 * max(spaceShear, severInt));
                    float centerCore = exp(-pow(dCut / max(0.02, halfW1 * 0.55), 2.0)) * primaryMask * primaryReveal;

                    col = lerp(col, pureWhite, saturate(tightWhiteBloom));
                    col = lerp(col, sepiaEdge, saturate(shadowBevel * 0.76));
                    col = lerp(col, whiteVoidCol, saturate(insideWhite * 0.99));
                    col += float3(0.28, 0.28, 0.28) * (centerCore * insideWhite);
                }

                // Grounded warm-taupe fighter shadows (MBAACC #9C8674) & delicate sunlit stillness ripples
                float4 fighters[4] = { _Fighter0, _Fighter1, _Fighter2, _Fighter3 };
                float3 shadowTaupe = SrgbToLin(float3(0.56, 0.44, 0.37)) * 1.04;
                [unroll]
                for (int k = 0; k < 4; k++)
                {
                    float4 fg = fighters[k];
                    if (fg.w > 0.01)
                    {
                        float df = length(p - fg.xy);
                        float sh = fg.w * 0.46 * exp(-df * df * 2.5);
                        col = lerp(col, shadowTaupe, sh);

                        float ripplePhase = frac(t * 0.28 + k * 0.37);
                        float footRing = exp(-pow((df - (0.42 + ripplePhase * 1.35)) * 11.0, 2.0))
                                       * (1.0 - ripplePhase) * fg.z * 0.20;
                        col = lerp(col, milkIvory * 1.08, footRing * innerDisk);
                    }
                }

                float ripSum = RingRipple(p, _Ripple0) + RingRipple(p, _Ripple1);
                col = lerp(col, SrgbToLin(_GoldColor.rgb) * 1.12, saturate(ripSum * 0.16) * innerDisk);
                col = lerp(col, milkIvory * 1.10, saturate(ripSum * 0.26) * innerDisk);

                return half4(col, outerAlpha);
            }
            ENDHLSL
        }
    }
}
