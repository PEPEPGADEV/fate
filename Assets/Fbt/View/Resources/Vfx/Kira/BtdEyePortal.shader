Shader "Fbt/KiraBtdEyePortal"
{
    Properties
    {
        _EyeTex ("ASBR Eye Iris / Flipbook (btd_eye01 or exp)", 2D) = "white" {}
        _FlowTex ("ASBR Cornea Iridescence (btd_eye02)", 2D) = "white" {}
        // _Params = (Mode: 0=FullScreenCircularEyeIris, 1=GlassVisionCracks, 2=TemporalFlashVeil, 3=AsbrBtdFlipbook, Val/Progress, Phase, Alpha)
        _Params ("Mode, Val, Phase, Alpha", Vector) = (0, 1, 0, 1)
        _ColorA ("Primary Color", Color) = (1.3, 0.92, 0.42, 1)
        _ColorB ("Secondary Color", Color) = (0.95, 0.24, 1.25, 1)
        _GridParams ("Flipbook Cols, Rows, HDRBoost, InvertTint", Vector) = (4, 8, 2.2, 0)
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
    }
    SubShader
    {
        Tags { "Queue"="Transparent+55" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest [_ZTest]
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_EyeTex);  SAMPLER(sampler_EyeTex);
            TEXTURE2D(_FlowTex); SAMPLER(sampler_FlowTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Params;
                float4 _ColorA;
                float4 _ColorB;
                float4 _GridParams;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.uv = v.uv;
                return o;
            }

            float hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            float2 hash22(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453);
            }

            // Sparse large glass-shard fracture edges (NOT uniform small honeycomb!)
            float GlassShardEdge(float2 x)
            {
                float2 n = floor(x);
                float2 f = frac(x);
                float md1 = 8.0;
                float md2 = 8.0;
                for (int j = -1; j <= 1; j++)
                {
                    for (int i = -1; i <= 1; i++)
                    {
                        float2 g = float2(i, j);
                        float2 o = hash22(n + g);
                        float2 r = g + o - f;
                        float d = dot(r, r);
                        if (d < md1) { md2 = md1; md1 = d; }
                        else if (d < md2) { md2 = d; }
                    }
                }
                return sqrt(md2) - sqrt(md1);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float mode  = _Params.x;
                float val   = _Params.y;
                float phase = _Params.z;
                float alpha = saturate(_Params.w);
                if (alpha <= 0.002) discard;

                float2 p = i.uv * 2.0 - 1.0;

                // ── MODE 0: AUTHENTIC ASBR INSIDE-THE-EYE FULL-SCREEN CIRCULAR IRIS APERTURE ──
                // Uses real 4kwk01_eff_eye01 (4-way mirrored dark amethyst iris) + btd_eye02 iridescent corneal sheen!
                if (mode < 0.5)
                {
                    float2 ap = float2(p.x * 1.32, p.y);
                    float r = length(ap);
                    float pupilR = lerp(0.56, 0.72, saturate(val));
                    float irisOuter = pupilR + 0.58;

                    float irisNorm = saturate((r - pupilR * 0.42) / max(0.01, irisOuter - pupilR * 0.42));
                    float2 qDir = abs(normalize(ap + 1e-5)) * irisNorm * 0.44;
                    float2 quadUv = float2(qDir.x, 1.0 - qDir.y);
                    float3 irisTex = SAMPLE_TEXTURE2D(_EyeTex, sampler_EyeTex, saturate(quadUv)).rgb;

                    float ang = atan2(ap.y, ap.x);
                    float2 flowUv = float2(ang / 6.2831853 + phase * 0.08, r * 1.1 - phase * 0.12);
                    float3 cornea = pow(saturate(SAMPLE_TEXTURE2D(_FlowTex, sampler_FlowTex, flowUv).rgb), 1.55);

                    // Radial iris fibers enhancing the real ASBR iris ring
                    float fibers = 0.72 + 0.28 * sin(ang * 44.0 + irisTex.r * 6.0);
                    float ringMask = smoothstep(pupilR * 0.80, pupilR * 1.05, r);
                    float pupilEdgeGlow = exp2(-pow((r - pupilR) * 16.0, 2.0));
                    float outerDark = smoothstep(irisOuter * 0.70, irisOuter * 1.06, r);

                    float3 irisCol = irisTex * float3(0.58, 0.24, 0.90) * fibers + cornea * float3(0.36, 0.18, 0.52) * 0.55;
                    irisCol = lerp(irisCol, float3(0.012, 0.004, 0.025), outerDark * 0.90);
                    irisCol += lerp(_ColorB.rgb, _ColorA.rgb, 0.28) * pupilEdgeGlow * 0.62;

                    float lensSheen = (1.0 - ringMask) * 0.08;
                    float3 finalRgb = lerp(cornea * 0.40 + _ColorB.rgb * 0.14, irisCol, ringMask);
                    float outA = saturate(ringMask * 0.95 + pupilEdgeGlow * 0.48 + lensSheen) * alpha;
                    return half4(finalRgb, outA);
                }

                // ── MODE 1: AUTHENTIC JOJO ANIME / ASBR RADIAL GLASS-SHATTER VISION FRACTURE ──
                // Jagged lightning fracture rays bursting radially from Mini Killer Queen's eyes + broken glass arcs!
                if (mode < 1.5)
                {
                    float prog = saturate(val);
                    float2 ap = float2(p.x * 1.77, p.y);
                    float r = length(ap);
                    float ang = atan2(ap.y, ap.x);
                    float reach = prog * 2.35 + 0.04;
                    float spread = smoothstep(reach, reach - 0.24, r);

                    // 1. 11 jagged radial fracture lightning rays shooting outward from the center pupil!
                    float bestRay = 9.0;
                    for (int k = 0; k < 11; k++)
                    {
                        float fk = (float)k;
                        float baseA = -3.1415926 + (fk + hash11(fk * 17.3 + 1.1) * 0.65) * (6.2831853 / 11.0);
                        // Sharp glass-break directional kinks along radius
                        float kink = sin(r * (5.2 + hash11(fk * 9.1) * 4.5) + fk * 2.1) * 0.11
                                   + sin(r * 13.0 + fk * 5.7) * 0.032;
                        float da = abs(frac((ang - baseA - kink) / 6.2831853 + 0.5) - 0.5) * 6.2831853;
                        float perpDist = da * max(0.08, r);
                        bestRay = min(bestRay, perpDist);
                    }

                    // 2. Irregular shattered concentric stress rings (glass spiderweb arcs between rays)
                    float sector = floor((ang + 3.1415926) * 1.75);
                    float rOff = hash11(sector * 11.7) * 0.16;
                    float arc1 = abs(r - (0.34 + rOff + sin(ang * 5.0) * 0.04));
                    float arc2 = abs(r - (0.76 - rOff * 0.8 + cos(ang * 7.0) * 0.05));
                    float arc3 = abs(r - (1.22 + rOff * 0.6));
                    float bestArc = min(arc1, min(arc2, arc3));

                    // 3. Large asymmetric secondary glass splits (scale 1.75 — big bold shards, zero honeycomb!)
                    float bigShard = GlassShardEdge(ap * 1.75 + float2(0.8, -0.4)) * 0.42;

                    float distCrack = min(bestRay, min(bestArc * 1.35, bigShard + 0.008));
                    float coreLine  = (1.0 - smoothstep(0.004, 0.016, distCrack)) * spread;
                    float hotEdge   = (1.0 - smoothstep(0.012, 0.068, distCrack)) * spread;

                    // Incandescent white-gold + neon-magenta detonation glare bursting from Mini KQ's eyes at center!
                    float centerBurst = exp2(-r * r * (14.0 - prog * 9.0)) * prog * prog * 1.35;
                    float3 glareCol = lerp(_ColorB.rgb, float3(1.65, 1.30, 0.85), saturate(prog * 1.15));

                    // Crisp dark manga fracture core edged with glowing white-gold/magenta energy!
                    float3 crackInk = float3(0.015, 0.003, 0.025);
                    float3 rgb = lerp(glareCol * 1.25, crackInk, smoothstep(0.32, 0.72, coreLine));
                    rgb += float3(1.80, 1.35, 0.95) * centerBurst;

                    float outA = saturate(coreLine * 0.96 + hotEdge * 0.58 + centerBurst * 0.65) * alpha;
                    return half4(rgb, outA);
                }

                // ── MODE 2: CRISP TEMPORAL SINGULARITY / CHROMATIC SNAP VEIL ──
                if (mode < 2.5)
                {
                    float rr = length(p);
                    float radial = lerp(1.0, saturate(1.18 - rr * 0.32), saturate(val));
                    float3 flashCol = lerp(_ColorB.rgb, _ColorA.rgb, saturate(1.0 - rr * 0.58));
                    return half4(flashCol, saturate(alpha * radial));
                }

                // ── MODE 3: AUTHENTIC ASBR BITES THE DUST COSMIC EXPLOSION FLIPBOOK (btd_exp00 / exp03 / exp04) ──
                float cols = max(1.0, _GridParams.x);
                float rows = max(1.0, _GridParams.y);
                float hdrBoost = max(0.5, _GridParams.z);
                float total = cols * rows;
                float idx = clamp(floor(saturate(val) * (total - 0.001)), 0.0, total - 1.0);
                float col = fmod(idx, cols);
                float rowFromTop = floor(idx / cols);
                float rowFromBottom = (rows - 1.0) - rowFromTop;
                float2 insetUv = lerp(0.012, 0.988, i.uv);
                float2 sheetUv = float2((col + insetUv.x) / cols, (rowFromBottom + insetUv.y) / rows);
                half4 tex = SAMPLE_TEXTURE2D(_EyeTex, sampler_EyeTex, sheetUv);

                float edge = smoothstep(1.0, 0.88, max(abs(p.x), abs(p.y)));
                float lum = max(tex.r, max(tex.g, tex.b));
                float a = saturate(tex.a * edge * alpha);
                if (a <= 0.004) discard;

                float3 rgb = tex.rgb * _ColorA.rgb * (1.0 + smoothstep(0.22, 0.82, lum) * hdrBoost);
                return half4(rgb, a);
            }
            ENDHLSL
        }
    }
}
