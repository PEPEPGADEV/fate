Shader "Fbt/TohnoLastArcCanvas"
{
    Properties
    {
        _Mode ("Canvas Mode", Float) = 0
        _Params ("x=Time, y=Progress, z=Alpha, w=LayerFlag", Vector) = (0, 0, 1, 0)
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

            // Deterministic 17-piece geometric cut line i in aspect-corrected centered space [-aspect..aspect, -1..1]
            void EvalCutLine(int i, float2 p, out float dist, out float along)
            {
                float fi = (float)i;
                float ang = 0.28 + frac(fi * 0.61803399 + 0.19) * 2.58;
                float2 dir = float2(cos(ang), sin(ang));
                float2 nrm = float2(-dir.y, dir.x);
                float offset = (Hash11(fi * 7.31 + 3.1) * 2.0 - 1.0) * 0.84;
                dist = abs(dot(p, nrm) - offset);
                along = dot(p, dir);
            }

            // Authentic MBTL jagged shattered-glass clusters over blazing solid crimson (ZERO radial bullseye, ZERO cobblestones!)
            // Uses sheared straight-edge Voronoi polygons + organic FBM rupture mask so 72%->92% opens into vivid solid crimson
            // while ragged angular black glass shards & splinters scatter cleanly across the frame!
            float EvalMbtlShards(float2 p, float progress, float scale, float seedShift, float2 driftDir)
            {
                // Linear/sheared ballistic drift (never singular at origin!)
                float2 q = p - driftDir * (progress * 0.42);
                // Strong diagonal shear produces sharp triangular / knife-splinter shards instead of square tiles
                float2 shearQ = float2(q.x + q.y * 0.52, q.y * 1.15 - q.x * 0.34);
                float2 g = shearQ * scale + float2(seedShift, seedShift * 0.67);
                float2 cell = floor(g);
                float2 f = frac(g);

                float minD = 8.0;
                float2 bestNb = float2(0.0, 0.0);
                float2 bestDiff = float2(0.0, 0.0);
                float2 bestCell = float2(0.0, 0.0);

                for (int oy = -1; oy <= 1; oy++)
                {
                    for (int ox = -1; ox <= 1; ox++)
                    {
                        float2 nb = float2((float)ox, (float)oy);
                        float2 cid = cell + nb;
                        float2 pt = nb + 0.08 + 0.84 * Hash22(cid + seedShift);
                        float2 diff = pt - f;
                        float d = dot(diff, diff);
                        if (d < minD)
                        {
                            minD = d;
                            bestNb = nb;
                            bestDiff = diff;
                            bestCell = cid;
                        }
                    }
                }

                // Exact straight-edge perpendicular bisector distance
                float edgeDist = 8.0;
                for (int oy2 = -1; oy2 <= 1; oy2++)
                {
                    for (int ox2 = -1; ox2 <= 1; ox2++)
                    {
                        float2 nb = float2((float)ox2, (float)oy2);
                        if (abs(nb.x - bestNb.x) < 0.5 && abs(nb.y - bestNb.y) < 0.5) continue;
                        float2 cid = cell + nb;
                        float2 pt = nb + 0.08 + 0.84 * Hash22(cid + seedShift);
                        float2 diff = pt - f;
                        float2 delta = diff - bestDiff;
                        float dLen = length(delta);
                        if (dLen > 0.0001)
                        {
                            float bd = dot(0.5 * (bestDiff + diff), delta / dLen);
                            edgeDist = min(edgeDist, bd);
                        }
                    }
                }

                // Macro ink-rupture wave so big swathes of pure solid crimson rip wide open while shards stay in jagged clusters!
                float macroCloud = Fbm(q * 1.45 + float2(seedShift * 0.13, -progress * 0.55));
                // Keep slightly more dramatic black shatter clusters near the lower-left/upper-right diagonal & edges (matching MBTL Row 3 Col 4-5!)
                float diagCluster = saturate(macroCloud * 1.25 - progress * 0.42);
                float2 rnd = Hash22(bestCell * 2.13 + 5.7);

                float shrink = lerp(0.04, 0.34, saturate(progress * 0.95 + (1.0 - diagCluster) * 0.45));
                float poly = step(shrink, edgeDist);
                // Threshold kills ~72% -> 90% of cells in organic sweeps so blazing crimson dominates the screen!
                float keepCut = lerp(0.46, 0.86, saturate(progress * 1.05));
                float survive = step(keepCut, diagCluster * 0.72 + rnd.x * 0.48);
                return poly * survive;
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

                // Mode 1: MBTL 0:09 — Dramatic anime white-and-slate speedlines (early diagonal brush burst -> crisp blinding white wind!)
                if (mode == 1)
                {
                    if (isFg > 0.5) return half4(0.0, 0.0, 0.0, 0.0);
                    // Matches MBTL Row 0 Col 0-1 (rich dramatic angled speed-brush lines) morphing into Col 2-3 (crisp luminous white!)
                    float earlyBurst = 1.0 - smoothstep(0.18, 0.62, prog);
                    float tiltY = uv.y + (uv.x - 0.5) * lerp(0.07, 0.24, earlyBurst);
                    float scroll = t * 7.8;

                    float b1 = ValueNoise(float2(uv.x * 2.0 - scroll, tiltY * 34.0));
                    float b2 = ValueNoise(float2(uv.x * 4.5 - scroll * 1.65, tiltY * 86.0 + 4.7));
                    float b3 = ValueNoise(float2(uv.x * 1.2 - scroll * 0.75, tiltY * 14.0 - 2.1));

                    float streak = smoothstep(0.38, 0.76, b1) * 0.65
                        + smoothstep(0.45, 0.82, b2) * 0.45
                        + smoothstep(0.50, 0.80, b3) * 0.35;

                    float3 pureWhite = float3(0.99, 0.995, 1.00);
                    float3 coolGrey = float3(0.64, 0.70, 0.80);
                    float3 darkBrush = float3(0.28, 0.34, 0.46);

                    float streakWeight = lerp(0.28, 1.00, earlyBurst);
                    float edgeBoost = lerp(0.55, 1.00, saturate(abs(uv.y - 0.48) * 1.65));
                    float3 col = lerp(pureWhite, coolGrey, saturate(streak * streakWeight * edgeBoost * 0.92));
                    col = lerp(col, darkBrush, smoothstep(0.68, 1.12, streak) * earlyBurst * edgeBoost * 0.70);
                    // Clean luminous white glow on right side where Shiki gazes
                    col = lerp(col, pureWhite, smoothstep(0.42, 0.95, uv.x) * lerp(0.58, 0.18, earlyBurst));
                    return half4(col, alpha);
                }

                // Mode 2: MBTL 0:10 — Deep midnight-navy radial vortex + electric cyan aura behind Nanaya + dark purple ground shadow
                if (mode == 2)
                {
                    if (isFg > 0.5) return half4(0.0, 0.0, 0.0, 0.0);
                    float2 auraCenter = float2(0.44 * aspect, 0.16);
                    float2 dVec = p - auraCenter;
                    float r = length(dVec);
                    float ang = atan2(dVec.y, dVec.x);

                    float swirl = Fbm(float2(ang * 2.4 + t * 0.8, r * 2.6 - t * 1.9));
                    float rings = sin(r * 11.5 - t * 7.5 + swirl * 2.0) * 0.5 + 0.5;
                    float core = exp(-r * r * 2.35);
                    float halo = exp(-r * 1.15);

                    float3 deepNight = float3(0.012, 0.014, 0.068);
                    float3 royalBlue = float3(0.025, 0.24, 0.72);
                    float3 skyCyan = float3(0.22, 0.84, 1.00);

                    float3 col = deepNight;
                    col = lerp(col, royalBlue, saturate(halo * (0.68 + 0.32 * swirl)));
                    col += skyCyan * (core * (0.88 + 0.16 * rings));
                    // Subtle dark plum-indigo floor reflection band matching MBTL Row 1 bottom
                    float floorMask = 1.0 - smoothstep(0.08, 0.28, uv.y);
                    col = lerp(col, float3(0.06, 0.03, 0.12), floorMask * 0.72);
                    // Crisp horizontal motion lines rushing across upper/mid sky
                    float speedBand = smoothstep(0.76, 0.94, ValueNoise(float2(uv.x * 3.5 + t * 11.5, uv.y * 62.0)));
                    col += float3(0.16, 0.62, 0.98) * (speedBand * 0.18 * (1.0 - core * 0.5));
                    return half4(col, alpha);
                }

                // Mode 3: MBTL 0:11.5-0:12.8 — Pure pitch-black + tapered white-cyan 17-slash burst -> royal-blue/cyan lattice!
                if (mode == 3)
                {
                    if (isFg < 0.5)
                    {
                        // PURE PITCH BLACK (#000000) backdrop!
                        return half4(0.0, 0.0, 0.0, alpha);
                    }

                    // 0.00..0.18: Pitch black with 3 thick tapered white-cyan fang slashes entering from screen edges (MBTL Row 2 Col 1)
                    // 0.18..0.56: Blinding explosive 17-slash white-cyan storm (MBTL Row 2 Col 2-3)
                    // 0.56..1.00: Pure pitch-black gaps open cleanly while 17 beams glow electric royal-blue + cyan + white core (MBTL Row 2 Col 4-5!)
                    float blueGlow = 0.0;
                    float cyanMid = 0.0;
                    float whiteCore = 0.0;

                    float peakBloom = smoothstep(0.16, 0.32, prog) * (1.0 - smoothstep(0.48, 0.70, prog));
                    float sharpPhase = smoothstep(0.52, 0.84, prog);
                    float baseW = lerp(0.105, 0.014, sharpPhase);

                    for (int i = 0; i < 17; i++)
                    {
                        float fi = (float)i;
                        float appear = (i < 3) ? (fi * 0.048) : (0.15 + (fi - 3.0) * 0.022);
                        float age = prog - appear;
                        if (age < 0.0) continue;

                        float dist, along;
                        EvalCutLine(i, p, dist, along);

                        // Tapered anime blade-wave span: widens cleanly across the screen on zip-in
                        float zip = saturate(age * 15.0);
                        float halfSpan = lerp(0.22, 2.50, zip);
                        float alongFrac = saturate(abs(along) / max(0.15, halfSpan));
                        float taper = lerp(1.0, 0.18, alongFrac * alongFrac);
                        float spanMask = 1.0 - smoothstep(halfSpan - 0.16, halfSpan + 0.04, abs(along));

                        float flash = exp(-age * 8.0);
                        float w = baseW * taper * (1.0 + flash * 1.55);

                        float cLine = exp(-pow(dist / max(0.0025, w * 0.34), 2.0)) * spanMask;
                        float mLine = exp(-dist / max(0.006, w * 0.95)) * spanMask;
                        float bLine = exp(-dist / max(0.014, w * 2.35)) * spanMask;

                        whiteCore += cLine * (0.95 + flash * 1.25);
                        cyanMid += mLine * (0.58 + flash * 0.72);
                        blueGlow += bLine * (0.48 + flash * 0.45);
                    }

                    float whiteFlash = peakBloom * saturate(whiteCore * 0.45 + 0.44);
                    // Rich MBTL electric royal-blue halo + vibrant cyan mid + razor pure white core!
                    float3 royalHalo = float3(0.12, 0.32, 1.00);
                    float3 neonCyan = float3(0.24, 0.92, 1.00);
                    float3 col = royalHalo * saturate(blueGlow * 1.05) + neonCyan * saturate(cyanMid * 0.95);
                    col = lerp(col, float3(1.0, 1.0, 1.0), saturate(whiteCore * 0.85 + whiteFlash * 0.94));

                    // Early storm fills black opaque; late sharp phase opens completely clear between beams so pitch-black BG & fighters pop!
                    float opaqueBlackCover = (1.0 - sharpPhase) * 0.96;
                    float beamAlpha = saturate(blueGlow * 0.78 + cyanMid * 0.92 + whiteCore + whiteFlash);
                    float outAlpha = saturate(max(opaqueBlackCover, beamAlpha)) * alpha;
                    return half4(col, outAlpha);
                }

                // Mode 4: MBTL 0:12.8-0:13.8 — Pure pitch black (#000000) + razor-thin blood-crimson 17-piece Death-Line web
                if (mode == 4)
                {
                    float web = 0.0;
                    float hotCore = 0.0;
                    for (int i = 0; i < 17; i++)
                    {
                        float dist, along;
                        EvalCutLine(i, p, dist, along);
                        float lineW = isFg > 0.5 ? 0.0032 : 0.0052;
                        float pulse = 0.86 + 0.14 * sin(t * 7.0 + (float)i * 1.13 + along * 2.2);
                        web += exp(-dist / lineW) * pulse;
                        hotCore += exp(-pow(dist / (lineW * 0.40), 2.0)) * pulse;
                    }

                    float3 lineCol = float3(0.95, 0.025, 0.12) * saturate(web) + float3(1.0, 0.35, 0.42) * saturate(hotCore * 0.48);
                    if (isFg > 0.5)
                    {
                        float fgA = saturate(web * 0.28) * alpha;
                        return half4(lineCol, fgA);
                    }
                    return half4(lineCol, alpha);
                }

                // Mode 5: MBTL 0:13.8-0:15.2 — Blazing vivid scarlet-red void + jagged black glass shard clusters!
                if (mode == 5)
                {
                    float3 blazingCrimson = float3(0.96, 0.025, 0.12);
                    float3 pureBlack = float3(0.010, 0.002, 0.005);
                    if (isFg < 0.5)
                    {
                        float bigShards = EvalMbtlShards(p, prog, 3.0, 2.3, float2(0.45, -0.25));
                        float midSplinters = EvalMbtlShards(p * 1.18, saturate(prog * 1.12), 6.2, 17.9, float2(-0.35, 0.30));
                        float blackMask = saturate(max(bigShards, midSplinters * (1.0 - prog * 0.30)));
                        float3 col = lerp(blazingCrimson, pureBlack, blackMask);
                        return half4(col, alpha);
                    }
                    else
                    {
                        // Sparse crisp flying foreground black splinters mostly along outer borders (never obscuring fighters!)
                        float fgSplinters = EvalMbtlShards(p, saturate(prog * 1.25 + 0.14), 5.0, 31.7, float2(0.55, 0.20));
                        float rimMask = smoothstep(0.42, 1.05, length(p * float2(0.58, 0.92)));
                        float mask = fgSplinters * rimMask * (1.0 - smoothstep(0.68, 1.0, prog));
                        return half4(pureBlack, mask * alpha);
                    }
                }

                // Mode 6: MBTL 0:15.2-0:16.2 — Deep blood-crimson flood + scattering dark perimeter shards -> crimson veil
                if (mode == 6)
                {
                    float3 deepCrimson = float3(0.58, 0.020, 0.068);
                    if (isFg < 0.5)
                    {
                        float edgeShards = EvalMbtlShards(p, saturate(0.40 + prog * 0.85), 3.6, 47.1, float2(0.60, -0.35));
                        float rimOnly = smoothstep(0.35, 0.95, length(p * float2(0.56, 0.88)));
                        float vis = edgeShards * rimOnly * (1.0 - smoothstep(0.0, 0.52, prog));
                        float3 col = lerp(deepCrimson, float3(0.015, 0.002, 0.006), vis);
                        return half4(col, alpha);
                    }
                    else
                    {
                        float veil = smoothstep(0.42, 0.96, prog) * 0.96;
                        return half4(deepCrimson, veil * alpha);
                    }
                }

                // Mode 7: MBTL 0:16.2-0:17.2 — Warm rose-pink -> pure blinding white flash -> smooth dissolve
                if (mode == 7)
                {
                    if (isFg < 0.5) return half4(0.0, 0.0, 0.0, 0.0);
                    float3 rosePink = float3(0.84, 0.56, 0.62);
                    float3 pureWhite = float3(1.00, 0.99, 1.00);
                    float3 col = lerp(rosePink, pureWhite, smoothstep(0.06, 0.28, prog));
                    float outAlpha = (1.0 - smoothstep(0.46, 1.0, prog)) * alpha;
                    return half4(col, outAlpha);
                }

                return half4(0.0, 0.0, 0.0, 0.0);
            }
            ENDHLSL
        }
    }
}
