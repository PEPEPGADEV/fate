// Dual-blend HDR & 3D arterial blood VFX shader for True Tohno Shiki T (MBTL Arc Drive adapted to 3D arena).
// Driven by shared 3D meshes (Fresnel sphere, tapered crescent arc, elongated slash blades,
// curved 3D blood spray sheet, grounded directional splatter quad) and arterial splatter textures.
Shader "Fbt/TrueTohnoTVfx"
{
    Properties
    {
        _WebTex ("Death-Line Web (R=Vein, G=Node, B=Indigo, A=Dist)", 2D) = "black" {}
        _CrackTex ("Wind & Dissolve (R=MistNoise, G=FineNoise, B=Streaks, A=Smoke)", 2D) = "black" {}
        _BloodFanTex ("Directional Arterial Fan Mask", 2D) = "black" {}
        _BloodJetTex ("Directional Arterial Whip-Jet Mask", 2D) = "black" {}
        _BloodDecalTex ("Organic Arterial Decal Sheet (4x2 RGBA)", 2D) = "black" {}
        _Mode ("Effect Mode", Float) = 0
        _PassKind ("Pass Kind (0=Primary/Additive, 1=Alpha/Backing)", Float) = 0
        _Params ("x=Progress(0..1), y=Seed, z=Alpha, w=AuxA", Vector) = (0, 0, 1, 0)
        _Extra ("x=AuxB, y=AuxC, z=PaletteVariant(0=TrueTohno,1=Satsujinki), w=AuxE", Vector) = (0, 1, 0, 0)
        [HDR] _ColorA ("Primary HDR Color", Color) = (0.35, 1.85, 4.20, 1.0)
        [HDR] _ColorB ("Secondary HDR Color", Color) = (2.60, 0.008, 0.018, 1.0)
        _SrcBlend ("Src Blend", Float) = 1
        _DstBlend ("Dst Blend", Float) = 1
        _ZTest ("ZTest Mode (4=LEqual, 8=Always)", Float) = 4
        _CullMode ("Cull Mode (0=Off, 2=Back)", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+55"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "TrueTohnoTVfx"
            ZWrite Off
            ZTest [_ZTest]
            Cull [_CullMode]
            Blend [_SrcBlend] [_DstBlend]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_WebTex);        SAMPLER(sampler_WebTex);
            TEXTURE2D(_CrackTex);      SAMPLER(sampler_CrackTex);
            TEXTURE2D(_BloodFanTex);   SAMPLER(sampler_BloodFanTex);
            TEXTURE2D(_BloodJetTex);   SAMPLER(sampler_BloodJetTex);
            TEXTURE2D(_BloodDecalTex); SAMPLER(sampler_BloodDecalTex);

            CBUFFER_START(UnityPerMaterial)
                float _Mode;
                float _PassKind;
                float4 _Params;
                float4 _Extra;
                float4 _ColorA;
                float4 _ColorB;
                float _SrcBlend;
                float _DstBlend;
                float _ZTest;
                float _CullMode;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 posWS      : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pi = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pi.positionCS;
                o.posWS = pi.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }

            float3 SrgbToLin(float3 c)
            {
                return pow(max(c, 0.0), 2.2);
            }

            float2 BloodDecalCellUv(float2 uv, float cellIdx)
            {
                float idx = fmod(floor(abs(cellIdx)), 8.0);
                float col = fmod(idx, 4.0);
                float row = floor(idx * 0.25);
                // Inset slightly to avoid bleeding neighboring sheet cells.
                float2 inset = lerp(float2(0.02, 0.02), float2(0.98, 0.98), saturate(uv));
                return float2((col + inset.x) * 0.25, (row + inset.y) * 0.5);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                int mode = (int)round(_Mode);
                float prog = saturate(_Params.x);
                float seed = _Params.y;
                float alpha = saturate(_Params.z);
                float auxA = _Params.w;
                float isSaju = saturate(_Extra.z);

                float2 p = i.uv * 2.0 - 1.0;
                float r = length(p);
                float boxMask = 1.0 - smoothstep(0.86, 0.995, max(abs(p.x), abs(p.y)));
                float edgeMask = (1.0 - smoothstep(0.84, 0.995, r)) * boxMask;

                // Calibrated linear HDR palettes (balanced for URP Bloom 0.8 so blades glow crisply without screen blowout)
                float3 hdrWhite      = float3(3.40, 3.65, 4.00);
                float3 hdrIceCyan    = float3(0.20, 2.05, 4.00);
                float3 hdrCobalt     = float3(0.06, 0.34, 3.30);
                float3 hdrIndigo     = float3(0.14, 0.08, 2.00);
                // Pure saturated arterial crimson (near-zero G and B so URP Tonemapping + Bloom NEVER shifts pink!)
                float3 hdrBloodRed   = float3(3.05, 0.004, 0.012);
                float3 hdrDeepRed    = float3(1.65, 0.002, 0.006);
                float3 hdrDarkGarnet = float3(0.95, 0.001, 0.005);
                float3 hdrHotCrimson = float3(3.35, 1.38, 1.18);

                // =========================================================================
                // Mode 0: 3D Fresnel Energy Dome (Additive HDR, Cull Back, ZTest Always)
                // auxA: 0 = Startup Dome (Cyan on TrueTohno, Crimson on Satsujinki), 1 = Crimson-White Finisher Impact Shock Sphere
                // =========================================================================
                if (mode == 0)
                {
                    float3 N = normalize(i.normalWS);
                    float3 V = normalize(GetCameraPositionWS() - i.posWS);
                    float ndv = abs(dot(N, V));
                    float isImpact = saturate(auxA);
                    float useRed = max(isImpact, isSaju);

                    float rimWide = pow(saturate(1.0 - ndv), lerp(2.10, 1.85, isImpact));
                    float rimSharp = pow(saturate(1.0 - ndv), lerp(5.00, 4.20, isImpact));
                    float innerVeil = (0.04 + 0.12 * saturate(1.0 - ndv)) * (1.0 - smoothstep(0.14, 0.62, prog));

                    float sheen = saturate(dot(N, normalize(float3(0.58, 0.68, 0.32))) * 0.5 + 0.5);
                    float rimBoost = 0.72 + 0.62 * pow(sheen, 2.2);

                    float env = smoothstep(0.0, 0.06, prog) * (1.0 - smoothstep(lerp(0.56, 0.42, isImpact), 1.0, prog));
                    float3 blueCol = hdrCobalt * (innerVeil * 1.35 + rimWide * 1.15 * rimBoost)
                        + hdrIceCyan * (rimWide * 0.60 + rimSharp * 1.45 * rimBoost)
                        + hdrWhite * (rimSharp * rimSharp * 0.85 * rimBoost);
                    float3 redCol = hdrDeepRed * (innerVeil * 1.45 + rimWide * 1.25 * rimBoost)
                        + hdrBloodRed * (rimWide * 1.05 + rimSharp * 1.65 * rimBoost)
                        + float3(3.15, 1.35, 1.12) * (rimSharp * rimSharp * 0.95 * (1.0 - smoothstep(0.08, 0.52, prog)));
                    float3 col = lerp(blueCol, redCol, useRed);

                    float outA = saturate(innerVeil + rimWide * 0.85 + rimSharp) * env * alpha;
                    return half4(col * outA, outA);
                }

                // =========================================================================
                // Mode 1: 4-Point Anamorphic Star Glint (Additive HDR, ZTest Always)
                // auxA: 0 = Startup Glint (Cyan on TrueTohno, Crimson on Satsujinki), 1 = Hot Crimson-White Lock-On / Hit 7 Flash
                // =========================================================================
                if (mode == 1)
                {
                    float isImpact = saturate(auxA);
                    float useRed = max(isImpact, isSaju);
                    float fadeIn = smoothstep(0.0, 0.04, prog);
                    float fadeOut = 1.0 - smoothstep(lerp(0.32, 0.24, isImpact), 1.0, prog);
                    float shrink = lerp(1.0, lerp(0.28, 0.16, isImpact), smoothstep(0.08, 0.92, prog));

                    float hCore = exp(-pow(abs(p.y) / (0.019 * shrink + 0.003), 2.0)) * (1.0 - smoothstep(0.16, 0.98, abs(p.x)));
                    float hHalo = exp(-abs(p.y) / (0.066 * shrink + 0.010)) * (1.0 - smoothstep(0.08, 0.98, abs(p.x)));

                    float vCore = exp(-pow(abs(p.x) / (0.016 * shrink + 0.003), 2.0)) * (1.0 - smoothstep(0.10, 0.78, abs(p.y)));
                    float vHalo = exp(-abs(p.x) / (0.054 * shrink + 0.009)) * (1.0 - smoothstep(0.06, 0.78, abs(p.y)));

                    float diamond = abs(p.x) * 0.82 + abs(p.y) * 1.08;
                    float coreStar = exp(-pow(diamond / (0.145 * shrink + 0.022), 2.0));
                    float coreHalo = exp(-r / (0.25 * shrink + 0.036));

                    float core = saturate(hCore * 1.30 + vCore * 1.12 + coreStar * 1.35);
                    float halo = saturate(hHalo * 0.82 + vHalo * 0.72 + coreHalo * 0.82);

                    float env = fadeIn * fadeOut * boxMask;
                    float3 blueCol = hdrCobalt * halo * 0.88
                        + hdrIceCyan * (halo * 0.50 + core * 0.56)
                        + hdrWhite * (core * 0.88);
                    float3 hotCenter = lerp(float3(3.35, 1.55, 1.25), hdrBloodRed * 1.15, smoothstep(0.06, 0.42, prog));
                    float3 redCol = hdrDeepRed * halo * 0.92
                        + hdrBloodRed * (halo * 0.72 + core * 0.52)
                        + hotCenter * (core * 1.05);
                    float3 col = lerp(blueCol, redCol, useRed);

                    float outA = saturate(halo * 0.65 + core) * env * alpha;
                    return half4(col * outA, outA);
                }

                // =========================================================================
                // Mode 2: Zig-Zag Long Asymmetric 3D Razor Slash Blade (Additive HDR + Satsujinki Crimson Backing)
                // auxA: 0 = diagonal slash blade, 1 = razor horizontal pass-lightning cut
                // =========================================================================
                if (mode == 2)
                {
                    float u = i.uv.x;
                    float lat = abs(i.uv.y * 2.0 - 1.0);
                    float isLightning = saturate(auxA);

                    float zipTip = saturate(prog * 14.0 + 0.14);
                    float headClip = 1.0 - smoothstep(zipTip - 0.12, zipTip + 0.01, u);

                    float lenNorm = abs(u * 2.0 - 1.0);
                    float lenTaper = pow(saturate(1.0 - lenNorm), lerp(1.38, 1.08, isLightning));

                    float thinOut = lerp(1.0, 0.14, smoothstep(0.09, 0.90, prog));
                    float w = max(0.010, lerp(0.42, 0.28, isLightning) * lenTaper * thinOut);

                    float streak = SAMPLE_TEXTURE2D(_CrackTex, sampler_CrackTex, float2(u * 1.8 - prog * 1.4 + seed * 0.37, i.uv.y * 0.7 + seed * 0.19)).b;
                    float jagged = lerp(0.84, 1.24, streak);

                    float core = exp(-pow(lat / max(0.008, w * 0.28), 2.0)) * jagged;
                    float mid  = exp(-lat / max(0.018, w * 0.92)) * (0.76 + 0.34 * streak);
                    float aura = exp(-lat / max(0.044, w * 2.10)) * (0.68 + 0.32 * streak);

                    float endMask = smoothstep(0.0, 0.05, u) * (1.0 - smoothstep(0.95, 1.0, u)) * headClip;
                    float edgeY = 1.0 - smoothstep(0.76, 0.99, lat);
                    float fadeOut = 1.0 - smoothstep(0.45, 1.0, prog);

                    if (_PassKind > 0.5)
                    {
                        float3 darkEdge = SrgbToLin(float3(0.06, 0.001, 0.003));
                        float3 darkCore = SrgbToLin(float3(0.28, 0.002, 0.005));
                        float3 backCol = lerp(darkEdge, darkCore, saturate(core * 0.85 + mid * 0.50));
                        float backA = saturate(mid * 0.90 + aura * 0.52) * endMask * edgeY * fadeOut * alpha;
                        return half4(backCol, backA);
                    }

                    float3 blueCol = hdrIndigo * (aura * 0.85)
                        + hdrCobalt * (aura * 0.85 + mid * 1.05)
                        + hdrIceCyan * (mid * 0.55 + core * 0.42)
                        + hdrWhite * (core * 0.96);
                    float3 redCore = lerp(hdrHotCrimson, float3(3.55, 1.75, 1.55), isLightning);
                    float3 redCol = hdrDarkGarnet * (aura * 0.95)
                        + hdrDeepRed * (aura * 0.85 + mid * 0.72)
                        + hdrBloodRed * (mid * 1.05 + core * 0.42)
                        + redCore * (core * 0.96);
                    float3 col = lerp(blueCol, redCol, isSaju);

                    float outA = saturate(aura * 0.65 + mid * 0.86 + core) * endMask * edgeY * fadeOut * alpha;
                    return half4(col * outA, outA);
                }

                // =========================================================================
                // Mode 3: Zig-Zag 3D Sweeping Trajectory Arc (Additive HDR + Satsujinki Crimson Backing on ArcRibbonMesh)
                // =========================================================================
                if (mode == 3)
                {
                    float u = i.uv.x;
                    float lat = abs(i.uv.y * 2.0 - 1.0);

                    float head = saturate(prog * 5.4 + 0.26);
                    float tail = smoothstep(0.08, 0.96, prog) * 0.88;
                    float spanLen = max(0.14, head - tail);
                    float localU = (u - tail) / spanLen;
                    float inSpan = smoothstep(0.0, 0.16, localU) * (1.0 - smoothstep(0.84, 1.0, localU));

                    float crescentTaper = pow(sin(saturate(localU) * 3.14159265), 0.78);
                    float endFeather = smoothstep(0.0, 0.12, u) * smoothstep(1.0, 0.88, u);

                    float w = max(0.012, 0.34 * crescentTaper * endFeather);
                    float core = exp(-pow(lat / max(0.010, w * 0.32), 2.0));
                    float glow = exp(-lat / max(0.032, w * 1.45));

                    float edgeY = 1.0 - smoothstep(0.74, 0.99, lat);
                    float fadeOut = 1.0 - smoothstep(0.58, 1.0, prog);

                    if (_PassKind > 0.5)
                    {
                        float3 darkArcEdge = SrgbToLin(float3(0.06, 0.001, 0.003));
                        float3 darkArcCore = SrgbToLin(float3(0.24, 0.002, 0.005));
                        float3 backCol = lerp(darkArcEdge, darkArcCore, saturate(core * 0.82 + glow * 0.42));
                        float backA = saturate(glow * 0.72 + core * 0.85) * inSpan * endFeather * edgeY * fadeOut * alpha;
                        return half4(backCol, backA);
                    }

                    float3 blueCol = hdrIndigo * glow * 0.55
                        + hdrCobalt * (glow * 1.05 + core * 0.48)
                        + hdrIceCyan * (glow * 0.36 + core * 0.92)
                        + hdrWhite * (core * core * 0.65);
                    float3 redCol = hdrDarkGarnet * glow * 0.65
                        + hdrDeepRed * (glow * 0.95 + core * 0.45)
                        + hdrBloodRed * (glow * 0.48 + core * 1.05)
                        + hdrHotCrimson * (core * core * 0.70);
                    float3 col = lerp(blueCol, redCol, isSaju);

                    float outA = saturate(glow * 0.65 + core) * inSpan * endFeather * edgeY * fadeOut * alpha;
                    return half4(col * outA, outA);
                }

                // =========================================================================
                // Mode 4: Light Ground Arena Contrast Pool (Alpha Backing, Transparent+40)
                // auxA: 0 = Zig-Zag wash (midnight-cobalt on TrueTohno, obsidian-crimson on Satsujinki),
                //       1 = dark-noir Coil pool (no harsh pitch-black strobe!)
                // =========================================================================
                if (mode == 4)
                {
                    float isCoil = saturate(auxA);
                    float appear = smoothstep(0.0, 0.12, prog);
                    float vanish = 1.0 - smoothstep(0.60, 1.0, prog);
                    vanish = vanish * vanish;

                    float plateau = 1.0 - smoothstep(lerp(0.22, 0.40, isCoil), 0.96, r);
                    float softPool = pow(plateau, 1.35);

                    float swirl = SAMPLE_TEXTURE2D(_CrackTex, sampler_CrackTex, i.uv * 1.2 + float2(prog * 0.14, -prog * 0.10)).a;
                    float3 cobaltWash = SrgbToLin(float3(0.010, 0.024, 0.095)) * (0.86 + 0.28 * swirl);
                    float3 sajuWash   = SrgbToLin(float3(0.068, 0.005, 0.010)) * (0.86 + 0.28 * swirl);
                    float3 coilShadow = SrgbToLin(float3(0.012, 0.005, 0.016)) * (0.88 + 0.24 * swirl);
                    float3 sajuCoil   = SrgbToLin(float3(0.026, 0.003, 0.006)) * (0.88 + 0.24 * swirl);
                    float3 col = lerp(lerp(cobaltWash, sajuWash, isSaju), lerp(coilShadow, sajuCoil, isSaju), isCoil);

                    float maxOpac = lerp(0.50, 0.62, isCoil);
                    float outA = saturate(softPool * maxOpac) * appear * vanish * alpha;
                    return half4(col, outA);
                }

                // =========================================================================
                // Mode 5: Branching Mystic Eyes Death-Line Web & Death Points (_WebTex)
                // _PassKind == 1 (WebBackingAlphaMat): deep indigo (TrueTohno) / obsidian-crimson (Satsujinki) contour halo flanking red lines
                // _PassKind == 0 (AdditiveWorldMat): pure arterial blood-red veins & crisp Death Points
                // =========================================================================
                if (mode == 5)
                {
                    float isCurtain = saturate(auxA);
                    float4 web = SAMPLE_TEXTURE2D(_WebTex, sampler_WebTex, i.uv);
                    float veinCore = web.r;
                    float deathPt  = web.g;
                    float indigoH  = web.b;
                    float distRank = web.a;

                    float reach = lerp(0.06, 1.08, smoothstep(0.0, 0.48, prog));
                    float growMask = 1.0 - smoothstep(reach - 0.14, reach + 0.02, distRank);
                    float appear = smoothstep(0.0, 0.07, prog);
                    float vanish = 1.0 - smoothstep(0.64, 0.96, prog);
                    float env = appear * vanish * growMask * edgeMask;

                    float pulse = 0.86 + 0.18 * sin(prog * 20.0 + seed * 4.0);
                    float epiGlow = exp(-r * 4.6) * (1.0 - isCurtain * 0.88) * (0.88 + 0.14 * sin(prog * 14.0));

                    if (_PassKind > 0.5)
                    {
                        float rim = smoothstep(0.08, 0.82, indigoH);
                        float3 deepNavy = SrgbToLin(float3(0.016, 0.032, 0.30));
                        float3 obsidianCrimson = SrgbToLin(float3(0.060, 0.002, 0.006));
                        float3 darkBlood = SrgbToLin(float3(0.24, 0.002, 0.008));
                        float3 col = lerp(lerp(deepNavy, obsidianCrimson, isSaju), darkBlood, saturate(veinCore * 0.90 + deathPt));
                        float outA = saturate(rim * 0.76 + veinCore * 0.72 + deathPt * 0.80) * env * alpha;
                        return half4(col, outA);
                    }

                    float redCore = saturate(veinCore * 1.10 + deathPt * 1.25 * pulse);
                    float3 col = hdrDeepRed * (epiGlow * 0.75 + veinCore * 0.35)
                        + hdrBloodRed * (redCore * 0.78 + epiGlow * 0.25);

                    float outA = saturate(veinCore * 0.95 + deathPt * 1.05 + epiGlow * 0.55) * env * alpha;
                    return half4(col * outA, outA);
                }

                // =========================================================================
                // Mode 6: Final Lunge Tight Thrust Spear (Additive HDR + Satsujinki Crimson Backing, ZTest Always)
                // Controlled linear HDR so URP Bloom renders a sharp lunge torrent with ZERO screen-white flash!
                // =========================================================================
                if (mode == 6)
                {
                    float u = i.uv.x;
                    float lat = abs(i.uv.y * 2.0 - 1.0);

                    float front = lerp(0.24, 1.06, saturate(prog * 4.2));
                    float frontMask = 1.0 - smoothstep(front - 0.12, front + 0.02, u);

                    float rise = pow(saturate(u / 0.74), 0.65);
                    float headTaper = pow(saturate((1.0 - u) / 0.26), 0.82);
                    float shapeW = lerp(0.08, 0.56, rise) * headTaper;

                    float burstTex = SAMPLE_TEXTURE2D(_CrackTex, sampler_CrackTex, float2(u * 1.45 - prog * 2.4, i.uv.y)).b;
                    float burstTex2 = SAMPLE_TEXTURE2D(_CrackTex, sampler_CrackTex, float2(u * 2.5 - prog * 3.6, 1.0 - i.uv.y)).b;
                    float ragged = 0.54 + 0.68 * max(burstTex, burstTex2 * 0.85);

                    float wEff = max(0.018, shapeW * ragged);
                    float core = exp(-pow(lat / max(0.012, wEff * 0.36), 2.0)) * (0.86 + 0.26 * burstTex);
                    float cyanRim = exp(-lat / max(0.036, wEff * 0.92)) * (0.64 + 0.42 * burstTex);
                    float outerHalo = exp(-lat / max(0.068, wEff * 1.45)) * smoothstep(0.25, 0.80, u) * headTaper;

                    float burstHead = exp(-pow((u - 0.76) / 0.14, 2.0) - pow(lat / 0.34, 2.0)) * 0.62;

                    float spanMask = smoothstep(0.0, 0.05, u) * (1.0 - smoothstep(0.95, 1.0, u)) * frontMask;
                    float yEdge = 1.0 - smoothstep(0.76, 0.995, lat);
                    float env = smoothstep(0.0, 0.10, prog) * (1.0 - smoothstep(0.62, 1.0, prog));

                    if (_PassKind > 0.5)
                    {
                        float3 darkEdge = SrgbToLin(float3(0.07, 0.001, 0.003));
                        float3 darkCore = SrgbToLin(float3(0.30, 0.002, 0.005));
                        float3 backCol = lerp(darkEdge, darkCore, saturate(core * 0.85 + cyanRim * 0.48));
                        float backA = saturate(cyanRim * 0.86 + outerHalo * 0.45 + burstHead * 0.55) * spanMask * yEdge * env * alpha;
                        return half4(backCol, backA);
                    }

                    float3 blueCol = hdrIndigo * (outerHalo * 0.55)
                        + hdrCobalt * (cyanRim * 0.68)
                        + hdrIceCyan * (cyanRim * 0.58 + core * 0.36)
                        + hdrWhite * (core * 0.74 + burstHead * 0.55);
                    float3 redCol = hdrDarkGarnet * (outerHalo * 0.65)
                        + hdrDeepRed * (cyanRim * 0.75)
                        + hdrBloodRed * (cyanRim * 0.88 + core * 0.48)
                        + hdrHotCrimson * (core * 0.82 + burstHead * 0.62);
                    float3 col = lerp(blueCol, redCol, isSaju);

                    float outA = saturate(outerHalo * 0.48 + cyanRim * 0.76 + core + burstHead * 0.65) * spanMask * yEdge * env * alpha;
                    return half4(col * outA, outA);
                }

                // =========================================================================
                // Mode 7: Grounded Directional Arterial Blood Splatter (GroundBloodAlphaMat, ZTest LEqual)
                // auxA: 0 = directional arterial exit-wound fan (_BloodFanTex) behind victim along fwdDir,
                //       1 = compact impact/landing spatter (_BloodDecalTex cell chosen via seed)
                // =========================================================================
                if (mode == 7)
                {
                    float isDecal = saturate(auxA);
                    float mask;
                    float depthVar;
                    float splashReveal;

                    if (isDecal < 0.5)
                    {
                        float u = i.uv.x;
                        float v = i.uv.y;
                        // Fast directional splatter sweep onto the pavement as the exit-wound blood hits the floor!
                        float sweepFront = lerp(0.06, 1.18, 1.0 - pow(1.0 - saturate(prog * 8.5), 3.0));
                        splashReveal = 1.0 - smoothstep(sweepFront - 0.14, sweepFront + 0.02, u);

                        float2 fanUv = float2(u, lerp(0.02, 0.98, v));
                        float raw = SAMPLE_TEXTURE2D(_BloodFanTex, sampler_BloodFanTex, fanUv).r;
                        float edgeBorder = smoothstep(0.0, 0.03, u) * smoothstep(1.0, 0.96, u)
                            * smoothstep(0.0, 0.04, v) * smoothstep(1.0, 0.96, v);
                        mask = smoothstep(0.14, 0.48, raw) * edgeBorder;
                        depthVar = saturate(raw * 1.15 - u * 0.25);
                    }
                    else
                    {
                        float2 cellUv = BloodDecalCellUv(i.uv, seed);
                        float4 dec = SAMPLE_TEXTURE2D(_BloodDecalTex, sampler_BloodDecalTex, cellUv);
                        float radMask = 1.0 - smoothstep(0.76, 0.98, r);
                        splashReveal = smoothstep(0.0, 0.06, prog);
                        mask = smoothstep(0.08, 0.36, dec.a) * radMask;
                        depthVar = saturate(dec.a * 0.90 + (1.0 - r) * 0.25);
                    }

                    // Organic drying / gentle fade-out at the end of its lifetime (zero pop-off!)
                    float dryNoise = SAMPLE_TEXTURE2D(_CrackTex, sampler_CrackTex, i.uv * 2.4 + float2(seed * 0.37, seed * 0.19)).r;
                    float fadeTail = 1.0 - smoothstep(0.55, 1.0, prog);
                    float dryErode = smoothstep(0.0, 0.36, fadeTail + dryNoise * 0.26 - 0.12);
                    float smoothFade = fadeTail * fadeTail;

                    // Glossy fresh arterial crimson strictly BELOW Bloom threshold (<= 0.72 linear — real wet blood, NEVER neon!)
                    float3 deepVenous   = SrgbToLin(float3(0.15, 0.002, 0.005));
                    float3 richArterial = SrgbToLin(float3(0.62, 0.007, 0.012));
                    float3 wetHighlight = SrgbToLin(float3(0.86, 0.060, 0.055));
                    float freshWet = 1.0 - smoothstep(0.14, 0.62, prog);
                    float3 col = lerp(richArterial, deepVenous, smoothstep(0.28, 0.88, depthVar));
                    col += wetHighlight * (smoothstep(0.62, 0.96, depthVar) * 0.22 * freshWet);

                    float outA = saturate(mask * 0.94) * splashReveal * lerp(dryErode, 1.0, 0.40) * smoothFade * alpha;
                    return half4(col, outA);
                }

                // =========================================================================
                // Mode 8: Compact Duel-Scale Hit 7 Crimson X & Electric-Blue Thrust Line
                // (Additive HDR, ZTest Always — ZERO neon-pink magenta, ZERO screen-flooding bloom!)
                // auxA: 0 = Pure Arterial Crimson X arm, 1 = Razor horizontal electric-blue thrust sever line
                // =========================================================================
                if (mode == 8)
                {
                    float u = i.uv.x;
                    float lat = abs(i.uv.y * 2.0 - 1.0);
                    float isBlueLine = saturate(auxA);

                    float lenNorm = abs(u * 2.0 - 1.0);
                    float lenTaper = pow(saturate(1.0 - lenNorm * 0.92), lerp(0.60, 0.95, isBlueLine));
                    float endMask = smoothstep(0.0, 0.03, u) * (1.0 - smoothstep(0.97, 1.0, u));
                    float yEdge = 1.0 - smoothstep(0.84, 0.995, lat);

                    if (isBlueLine > 0.5)
                    {
                        float zip = saturate(prog * 15.0 + 0.18);
                        float headClip = 1.0 - smoothstep(zip - 0.10, zip + 0.01, u);
                        float w = lerp(0.18, 0.042, smoothstep(0.08, 0.88, prog)) * lenTaper;
                        float core = exp(-pow(lat / max(0.008, w * 0.26), 2.0));
                        float halo = exp(-lat / max(0.020, w * 1.40));
                        float fade = 1.0 - smoothstep(0.54, 1.0, prog);

                        if (_PassKind > 0.5)
                        {
                            float3 darkEdge = SrgbToLin(float3(0.08, 0.001, 0.003));
                            float3 darkCore = SrgbToLin(float3(0.32, 0.002, 0.005));
                            float3 backCol = lerp(darkEdge, darkCore, saturate(core * 0.88 + halo * 0.45));
                            float backA = saturate(halo * 0.82 + core * 0.90) * endMask * headClip * yEdge * fade * alpha;
                            return half4(backCol, backA);
                        }

                        float3 blueCol = hdrCobalt * halo * 0.82
                            + hdrIceCyan * (halo * 0.42 + core * 0.72)
                            + hdrWhite * (core * 0.68);
                        float3 redCol = hdrDeepRed * halo * 0.88
                            + hdrBloodRed * (halo * 0.58 + core * 0.62)
                            + float3(3.65, 2.15, 1.95) * (core * 0.82);
                        float3 col = lerp(blueCol, redCol, isSaju);

                        float outA = saturate(halo * 0.66 + core) * endMask * headClip * yEdge * fade * alpha;
                        return half4(col * outA, outA);
                    }

                    // Pure steel-hot crimson flash (0..0.14) -> saturated deep arterial blood-red (0.14..1.00), ZERO magenta!
                    float pureRedLock = smoothstep(0.05, 0.22, prog);
                    float shrink = smoothstep(0.06, 0.92, prog);

                    float w = lerp(0.39, 0.052, pow(shrink, 0.75)) * lenTaper;
                    float core = exp(-pow(lat / max(0.009, w * 0.32), 2.0));
                    float mid  = exp(-lat / max(0.020, w * 0.90));
                    float halo = exp(-lat / max(0.045, w * 1.72));

                    float earlyCenterFlash = exp(-lenNorm * 6.0) * (1.0 - smoothstep(0.05, 0.22, prog));

                    float3 hotSteelCore = float3(3.15, 1.25, 0.98);
                    float3 coreCol = lerp(hotSteelCore, hdrBloodRed * 1.15, pureRedLock);

                    float fadeOut = 1.0 - smoothstep(0.68, 1.0, prog);

                    if (_PassKind > 0.5)
                    {
                        // Alpha backing pass: masks sunlit beige G/B strictly under the Crimson X arm so additive red stays BLOOD-RED!
                        float3 darkBladeCore = SrgbToLin(float3(0.38, 0.002, 0.006));
                        float3 darkBladeEdge = SrgbToLin(float3(0.10, 0.001, 0.004));
                        float3 backCol = lerp(darkBladeEdge, darkBladeCore, saturate(core * 0.88 + mid * 0.50));
                        float backA = saturate(mid * 0.94 + halo * 0.54) * endMask * yEdge * fadeOut * alpha;
                        return half4(backCol, backA);
                    }

                    float3 col = hdrDeepRed * (halo * 0.92)
                        + hdrBloodRed * (halo * 0.50 + mid * 1.06)
                        + coreCol * (core * 0.98 + earlyCenterFlash * 0.65);

                    float outA = saturate(halo * 0.58 + mid * 0.85 + core + earlyCenterFlash * 0.55) * endMask * yEdge * fadeOut * alpha;
                    return half4(col * outA, outA);
                }

                // =========================================================================
                // Mode 9: 3D Directional Enemy Arterial Exit-Wound Spray & Whip-Jets
                // (WorldBloodAlphaMat, ZTest LEqual, on arched 3D BloodSpraySheetMesh — ZERO black polka-dots!)
                // auxA: 0 = arterial exit-wound fan (_BloodFanTex), 1 = high-velocity arterial whip-jet (_BloodJetTex)
                // =========================================================================
                if (mode == 9)
                {
                    float isJet = saturate(auxA);
                    float u = i.uv.x;
                    float v = i.uv.y;

                    // Explosive directional ejection wave shooting straight OUT of the victim's body along +Z!
                    float ejectSpeed = lerp(3.8, 5.2, isJet);
                    float front = lerp(0.08, 1.18, 1.0 - pow(1.0 - saturate(prog * ejectSpeed), 3.0));
                    float frontMask = 1.0 - smoothstep(front - 0.16, front + 0.02, u);

                    // Advect liquid subtly outward so it reads as moving fluid rather than a frozen decal
                    float uFlow = u - prog * lerp(0.14, 0.22, isJet);
                    float inFlow = step(0.0, uFlow) * step(uFlow, 1.0);
                    float2 sampleUv = float2(saturate(uFlow), lerp(0.02, 0.98, v));

                    float texMask = isJet < 0.5
                        ? SAMPLE_TEXTURE2D(_BloodFanTex, sampler_BloodFanTex, sampleUv).r
                        : SAMPLE_TEXTURE2D(_BloodJetTex, sampler_BloodJetTex, sampleUv).r;

                    float edgeBorder = smoothstep(0.0, 0.03, u) * smoothstep(1.0, 0.94, u)
                        * smoothstep(0.0, 0.05, v) * smoothstep(1.0, 0.95, v) * inFlow;

                    // Real alpha break-up into torn filaments & droplets early so spray reads as fluid, NEVER a solid curtain!
                    float breakNoise = SAMPLE_TEXTURE2D(_CrackTex, sampler_CrackTex, float2(u * 2.2 - prog * 0.85 + seed * 0.23, v * 2.2 + seed * 0.41)).r;
                    float fineBreak = SAMPLE_TEXTURE2D(_CrackTex, sampler_CrackTex, float2(u * 4.5 - prog * 1.2, v * 4.5 + seed * 0.17)).g;
                    float tearProg = smoothstep(0.18, 0.96, prog);
                    float tearBias = breakNoise * 0.65 + fineBreak * 0.35 + (1.0 - u) * 0.18;
                    float alphaRupture = smoothstep(lerp(-0.08, 0.68, tearProg), lerp(0.12, 0.96, tearProg), texMask + (1.0 - tearBias) * 0.24);

                    float baseShape = smoothstep(0.10, 0.36, texMask) * edgeBorder * frontMask;
                    float fadeIn = smoothstep(0.0, 0.05, prog);
                    float fadeOut = 1.0 - smoothstep(0.46, 0.98, prog);
                    fadeOut *= fadeOut;

                    // Authentic heavy glossy arterial blood strictly BELOW Bloom threshold (<= 0.72 linear — ZERO neon ketchup!)
                    float3 deepVenous    = SrgbToLin(float3(0.14, 0.002, 0.005));
                    float3 arterialRed   = SrgbToLin(float3(0.68, 0.007, 0.013));
                    float3 brightScarlet = SrgbToLin(float3(0.84, 0.016, 0.022));
                    float3 wetSpec       = SrgbToLin(float3(0.92, 0.11, 0.11));

                    float thickness = saturate(texMask * (1.0 - u * 0.30));
                    float3 col = lerp(brightScarlet, arterialRed, smoothstep(0.16, 0.54, thickness));
                    col = lerp(col, deepVenous, smoothstep(0.58, 0.95, thickness));
                    col += wetSpec * (smoothstep(0.70, 0.98, texMask * (0.65 + 0.55 * fineBreak)) * 0.18 * (1.0 - tearProg));

                    float outA = saturate(baseShape * alphaRupture * 0.96) * fadeIn * fadeOut * alpha;
                    return half4(col, outA);
                }

                // =========================================================================
                // Mode 11: 3D Ballistic Flying Blood Droplet / Liquid Streak (WorldBloodAlphaMat, ZTest LEqual)
                // Stretched along +X (instantaneous 3D velocity vector): rounded wet drop head + fine tapered liquid tail!
                // =========================================================================
                if (mode == 11)
                {
                    float u = i.uv.x;
                    float lat = abs(i.uv.y * 2.0 - 1.0);

                    // Teardrop profile: leading rounded head at u=0.72, tapering cleanly to a fine liquid tail at u=0.0
                    float headPos = 0.72;
                    float bodyR = u < headPos
                        ? pow(saturate(u / headPos), 0.72)
                        : sqrt(saturate(1.0 - pow((u - headPos) / (1.0 - headPos), 2.0)));

                    float widthW = max(0.04, bodyR * 0.78);
                    float shape = 1.0 - smoothstep(widthW * 0.52, widthW, lat);
                    float endMask = smoothstep(0.0, 0.06, u) * smoothstep(1.0, 0.96, u);

                    float fadeIn = smoothstep(0.0, 0.05, prog);
                    float fadeOut = 1.0 - smoothstep(0.48, 0.98, prog);
                    fadeOut *= fadeOut;

                    float3 deepVenous  = SrgbToLin(float3(0.15, 0.002, 0.005));
                    float3 arterialRed = SrgbToLin(float3(0.76, 0.009, 0.015));
                    float3 wetGlint    = SrgbToLin(float3(0.96, 0.18, 0.16));

                    float coreness = saturate(1.0 - lat / max(0.05, widthW));
                    float headSpec = exp(-pow((u - 0.74) / 0.12, 2.0) - pow((i.uv.y - 0.60) / 0.20, 2.0));
                    float3 col = lerp(arterialRed, deepVenous, smoothstep(0.32, 0.92, coreness * (0.65 + 0.35 * u)));
                    col += wetGlint * (headSpec * 0.26);

                    float outA = saturate(shape * endMask * 0.96) * fadeIn * fadeOut * alpha;
                    return half4(col, outA);
                }

                // =========================================================================
                // Mode 12: Translucent Torn Arterial Blood Mist (WorldBloodAlphaMat, ZTest LEqual)
                // Softly billowing blood vapor emerging behind/around victim's wound and dissolving via real alpha!
                // =========================================================================
                if (mode == 12)
                {
                    float2 cellUv = BloodDecalCellUv(i.uv, seed);
                    float decA = SAMPLE_TEXTURE2D(_BloodDecalTex, sampler_BloodDecalTex, cellUv).a;
                    float mist1 = SAMPLE_TEXTURE2D(_CrackTex, sampler_CrackTex, i.uv * 1.45 - float2(prog * 0.22, prog * 0.14) + seed * 0.13).r;
                    float mist2 = SAMPLE_TEXTURE2D(_CrackTex, sampler_CrackTex, i.uv * 2.8 + float2(prog * 0.18, -prog * 0.26)).g;

                    float radEnv = 1.0 - smoothstep(0.18, 0.96, r);
                    float vapor = saturate(radEnv * (0.44 + 0.56 * mist1) * (0.58 + 0.52 * mist2) + decA * radEnv * 0.52);

                    // Real alpha rupture into drifting crimson vapor (ZERO black spots!)
                    float dissolve = smoothstep(0.28, 0.98, prog);
                    float tornAlpha = smoothstep(dissolve * 0.64, dissolve * 0.64 + 0.36, vapor);

                    float fadeIn = smoothstep(0.0, 0.08, prog);
                    float fadeOut = 1.0 - smoothstep(0.46, 0.98, prog);
                    fadeOut *= fadeOut;

                    float3 deepMist   = SrgbToLin(float3(0.20, 0.003, 0.007));
                    float3 brightMist = SrgbToLin(float3(0.64, 0.010, 0.017));
                    float3 col = lerp(deepMist, brightMist, smoothstep(0.22, 0.82, mist1 * 0.58 + decA * 0.52));

                    float outA = saturate(tornAlpha * 0.78) * fadeIn * fadeOut * alpha;
                    return half4(col, outA);
                }

                // =========================================================================
                // Mode 13: Crimson Death-Line Sever Shockwave Ring & Shattered Web Cracks
                // auxA: 0 = Ground expanding jagged shockwave ring igniting _WebTex Death-Line cracks
                //       1 = 3D Directional air pressure blast ring punching along the strike/launch axis
                // =========================================================================
                if (mode == 13)
                {
                    float isAirRing = saturate(auxA);
                    float ang = atan2(p.y, p.x);
                    float ang01 = ang * 0.15915494 + 0.5;

                    float ringNoise = SAMPLE_TEXTURE2D(_CrackTex, sampler_CrackTex, float2(ang01 * 3.0 + seed * 0.31, prog * 0.9 + seed * 0.17)).b;
                    float tearNoise = SAMPLE_TEXTURE2D(_CrackTex, sampler_CrackTex, i.uv * 2.6 + float2(seed * 0.23, -prog * 0.65)).r;
                    float ringRadius = lerp(0.16, 0.90, pow(prog, lerp(0.42, 0.38, isAirRing)));
                    float rWarp = r + (ringNoise - 0.5) * lerp(0.055, 0.032, isAirRing);
                    float distToRing = abs(rWarp - ringRadius);

                    // Jagged, tearing ink-shockwave ring (breaks into organic arcs as it expands — zero geometric wheel!)
                    float ringThick = lerp(0.055, 0.012, prog) * lerp(1.0, 0.82, isAirRing);
                    float arcTear = smoothstep(lerp(0.04, 0.52, prog), lerp(0.28, 0.86, prog), ringNoise * 0.72 + tearNoise * 0.45);
                    float ringCore = exp(-pow(distToRing / max(0.005, ringThick * 0.34), 2.0)) * lerp(0.55, 1.0, arcTear);
                    float ringHalo = exp(-distToRing / max(0.012, ringThick * 1.25)) * arcTear;

                    // Ignite dendritic Death-Line floor cracks strictly in the shockwave wake (zero spokes!)
                    float wakeBand = smoothstep(ringRadius + 0.03, ringRadius - 0.02, r)
                        * smoothstep(max(0.0, ringRadius - 0.36), ringRadius - 0.02, r);
                    float2 crackUv = (i.uv - 0.5) * lerp(1.25, 0.85, prog) + 0.5;
                    float webCrack = SAMPLE_TEXTURE2D(_WebTex, sampler_WebTex, saturate(crackUv)).r;
                    float shatterVeins = smoothstep(0.18, 0.65, webCrack) * wakeBand * (1.0 - isAirRing) * (1.0 - smoothstep(0.32, 0.90, prog));

                    float fadeIn = smoothstep(0.0, 0.04, prog);
                    float fadeOut = 1.0 - smoothstep(0.45, 1.0, prog);
                    fadeOut *= fadeOut;

                    float hotEdge = 1.0 - smoothstep(0.03, 0.22, prog);
                    float3 hotCol = lerp(hdrBloodRed * 1.12, float3(3.15, 1.20, 0.95), hotEdge);

                    if (_PassKind > 0.5)
                    {
                        // Dark arterial backing keeps the shockwave & cracks BLOOD-RED even on bright sunlit concrete
                        float3 backCol = SrgbToLin(float3(0.26, 0.002, 0.006));
                        float backA = saturate(ringHalo * 0.82 + shatterVeins * 0.85) * edgeMask * fadeIn * fadeOut * alpha;
                        return half4(backCol, backA);
                    }

                    float3 col = hdrDeepRed * (ringHalo * 0.78)
                        + hdrBloodRed * (ringHalo * 0.55 + shatterVeins * 1.25)
                        + hotCol * (ringCore * 1.02 + shatterVeins * 0.35 * hotEdge);

                    float outA = saturate(ringCore + ringHalo * 0.58 + shatterVeins * 0.92)
                        * edgeMask * fadeIn * fadeOut * alpha;
                    return half4(col * outA, outA);
                }

                return half4(0, 0, 0, 0);
            }
            ENDHLSL
        }
    }
}
