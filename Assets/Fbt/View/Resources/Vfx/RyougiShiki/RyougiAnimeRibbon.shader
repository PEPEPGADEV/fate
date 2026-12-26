// Full-width MBAACC 2D-anime cel slash & blade-energy shader for Ryougi Shiki.
// Consumes the exact SkillFxLayer ribbon meshes & uniforms (preserving full baseline sweep width & mass!)
// while delivering razor-thin pure-white cutting lips, deep saturated crimson/ice-blue cel planes,
// pure Midnight-Indigo anime ink contours, and crisp longitudinal speed-tears.
//
// _Chev packs anime controls:
//   x = Role: 0 = Primary Cel Blade, 1 = Jagged Midnight-Indigo Ink Backing (under), 2 = Razor Outer Specular Glint (sheen), 3 = Symmetric Energy Streak / Corridor / Shock Arc
//   y = Ink Contour Strength (0..1)
//   z = Longitudinal Speed-Tear Strength (0..1)
//   w = Razor White Lip / Core Width (0..0.45)
// _Ramp0.._Ramp3 = Hot -> Deep saturated body bands; _Ramp4 = Midnight Obsidian-Indigo anime ink;
// _HotTint       = Linear HDR color of the pure outer cutting lip / core spine.
Shader "Fbt/RyougiAnimeRibbon"
{
    Properties
    {
        _ShapeTex ("Shape: head at u=0, outer edge at v=1", 2D) = "white" {}
        _NoiseTex ("Longitudinal speed-tear noise", 2D) = "gray" {}
        _ChevTex  ("Unused", 2D) = "black" {}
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
            Name "RyougiAnimeRibbon"
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _MapNightShare;

            TEXTURE2D(_ShapeTex); SAMPLER(sampler_ShapeTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Ramp0, _Ramp1, _Ramp2, _Ramp3, _Ramp4;
                float4 _HotTint;
                float4 _ShapeRect;
                float4 _NoiseScale;
                float4 _Chev;        // x=Role (0/1/2/3), y=InkAmt, z=StreakAmt, w=LipOrCoreWidth
                float4 _Pivot;
                float _Head;
                float _Len;
                float _Age;
                float _Erode;
                float _Alpha;
                float _Intensity;
                float _Seed;
                float _Tilt;
                float _Grow;
                float _Cover;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                float2 uv1        : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float2 uv1        : TEXCOORD1;
                float fogFactor   : TEXCOORD2;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 rel = (IN.positionOS.xyz - _Pivot.xyz) * (1.0 + _Grow);
                float ang = _Tilt * smoothstep(0.0, 1.0, _Pivot.w - IN.uv.x);
                float sn, cs;
                sincos(ang, sn, cs);
                rel.xy = float2(cs * rel.x + sn * rel.y, cs * rel.y - sn * rel.x);
                OUT.positionCS = TransformObjectToHClip(rel + _Pivot.xyz);
                OUT.uv = IN.uv;
                OUT.uv1 = IN.uv1;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float s = IN.uv.x;
                float v = IN.uv.y;
                float k = (_Head - IN.uv1.x - s) / max(0.01, _Len * IN.uv1.y);
                clip(min(k, 1.0 - k));
                k = saturate(k);

                int role        = (int)round(_Chev.x);
                float inkAmt    = saturate(_Chev.y);
                float streakAmt = saturate(_Chev.z);
                float lipW      = clamp(_Chev.w > 0.005 ? _Chev.w : 0.13, 0.04, 0.44);
                float night     = saturate(_MapNightShare);

                // Preserve SkillRibbon's head-weighted dynamic sweep curve (k * sqrt(k)) so every arc keeps its full whip!
                float2 shapeUv = float2(lerp(_ShapeRect.x, _ShapeRect.y, k * sqrt(k)), lerp(_ShapeRect.z, _ShapeRect.w, v));
                float shape = SAMPLE_TEXTURE2D_LOD(_ShapeTex, sampler_ShapeTex, shapeUv, 0).r;

                // Sharp longitudinal anime speed-line noise stretched along blade travel s
                float nLong = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(s * _NoiseScale.x * 0.44 + _Seed, v * _NoiseScale.y * 1.95 + _Seed * 0.37)).r;
                float nMid  = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(s * _NoiseScale.x * 0.90 + _Seed * 1.71, v * _NoiseScale.y * 0.95 + 0.23)).r;
                float streak = smoothstep(0.30, 0.62, nLong * 0.70 + nMid * 0.30);

                float aaV = max(fwidth(v) * 1.25, 0.006);
                float edge = saturate(min(v, 1.0 - v) / aaV);

                float bodyAlpha = 0.0;
                float inkMask = 0.0;
                float3 col = _Ramp1.rgb;
                float3 lipCol = (_HotTint.r + _HotTint.g + _HotTint.b) > 0.01 ? _HotTint.rgb : float3(3.3, 3.2, 3.35);

                if (role == 0)
                {
                    // ── Role 0: Full-Width Razor MBAACC Cel Blade Body ──
                    // Keeps 100% of the wide baseline arc, with a razor-thin (~12%) pure-white outer lip,
                    // huge saturated crimson/ice-blue body, sharp longitudinal anime gleam lines, and pure indigo ink outline!
                    float body = smoothstep(0.04, 0.13, shape) * edge;
                    float solid = shape * 0.64 + lerp(0.32, streak * 0.46, streakAmt) + v * v * 0.30;
                    float cut = _Erode * 1.48;
                    float erodeMask = smoothstep(cut - 0.055, cut + 0.012, solid);
                    bodyAlpha = body * erodeMask;

                    // Crisp 2D-anime dark indigo contour along the outer cutting arc & trailing eroded teeth
                    float outerInk = smoothstep(0.946, 0.976, v) * bodyAlpha;
                    float erodeRim = smoothstep(cut + 0.082, cut + 0.015, solid) * bodyAlpha;
                    inkMask = saturate(outerInk * 1.12 + erodeRim * 0.56) * inkAmt * (1.0 - _Age * 0.28);

                    // Razor-thin blazing white outer cutting lip (never bloats into a 30% thick white band!)
                    float lipStart = 0.946 - lipW * lerp(1.0, 0.48, k) * (1.0 - _Age * 0.42);
                    float lipBand  = smoothstep(lipStart - 0.018, lipStart + 0.014, v) * smoothstep(0.968, 0.942, v) * smoothstep(0.95, 0.04, k);

                    // Crisp 3-step French-Bread cel body beneath the razor lip
                    float hiBand   = smoothstep(0.60 + k * 0.14 - streak * 0.11 * streakAmt, 0.65 + k * 0.14, v);
                    float midBand  = smoothstep(0.24 + k * 0.12 - streak * 0.09 * streakAmt, 0.29 + k * 0.12, v);

                    // Two sharp anime speed-gleam cuts slicing lengthwise through the saturated blade plane
                    float gleamA = smoothstep(0.028, 0.008, abs(v - (0.72 + (nMid - 0.5) * 0.03))) * streak * smoothstep(0.84, 0.05, k);
                    float gleamB = smoothstep(0.022, 0.007, abs(v - (0.44 - (nLong - 0.5) * 0.03))) * streak * smoothstep(0.72, 0.10, k) * 0.65;
                    float shineLine = saturate(gleamA + gleamB) * (1.0 - _Age * 0.55);

                    col = lerp(_Ramp3.rgb, _Ramp2.rgb, smoothstep(0.05, 0.14, v));
                    col = lerp(col, _Ramp1.rgb, midBand);
                    col = lerp(col, _Ramp0.rgb, saturate(hiBand + shineLine * 0.60));
                    col = lerp(col, lipCol, saturate(lipBand + gleamA * 0.42));
                    col = lerp(col, _Ramp2.rgb * 0.88, saturate(_Age * 0.42) * (1.0 - lipBand * 0.70));
                }
                else if (role == 1)
                {
                    // ── Role 1: Pure Midnight-Indigo Jagged Ink Backing (under) ──
                    // Crisp dark 2D-anime lineart shadow (zero brownish-maroon haze on bright sunlit tile!)
                    float body = smoothstep(0.05, 0.15, shape) * edge;
                    float solid = shape * 0.60 + streak * 0.48 + v * v * 0.22;
                    float cut = _Erode * 1.52;
                    bodyAlpha = body * smoothstep(cut - 0.050, cut + 0.012, solid);

                    // Razor accent glint right along the outer seam; pure deep Midnight-Indigo ink everywhere else
                    float seamRim = smoothstep(0.74, 0.90, v) * smoothstep(0.985, 0.91, v) * (1.0 - _Age * 0.55);
                    col = lerp(_Ramp4.rgb, _Ramp3.rgb, smoothstep(0.45, 0.82, v) * 0.45);
                    col = lerp(col, _Ramp0.rgb, seamRim * 0.52);
                    inkMask = saturate((1.0 - seamRim * 0.82) * 0.90) * inkAmt;
                }
                else if (role == 2)
                {
                    // ── Role 2: Razor Outer-Edge Specular Flash (sheen) ──
                    // Stays ultra-tight on the outer ~45% of the narrow sheen mesh so it intensifies the cutting edge
                    // without fattening the white band!
                    float body = smoothstep(0.05, 0.15, shape) * edge;
                    float solid = shape * 0.66 + lerp(0.28, streak * 0.36, streakAmt) + v * 0.24;
                    float cut = _Erode * 1.44;
                    float edgeBand = smoothstep(0.42, 0.72, v) * smoothstep(0.99, 0.86, v);
                    bodyAlpha = body * smoothstep(cut - 0.050, cut + 0.012, solid) * edgeBand;

                    col = lerp(_Ramp0.rgb, lipCol, smoothstep(0.55, 0.82, v) * (1.0 - _Age * 0.40));
                    inkMask = smoothstep(0.90, 0.97, v) * bodyAlpha * inkAmt * 0.45;
                }
                else
                {
                    // ── Role 3: Symmetric Single-Plane Cel Energy Streak / Dash Corridor / Knife Wake / Shock Arc ──
                    float d = abs(v - 0.5) * 2.0;
                    float endTap = smoothstep(0.0, 0.045, k) * smoothstep(1.0, 0.88, k);
                    float body = smoothstep(0.04, 0.14, shape) * edge * lerp(1.0, endTap, 0.65);
                    float solid = shape * 0.62 + lerp(0.32, streak * 0.44, streakAmt) + (1.0 - d * d) * 0.28;
                    float cut = _Erode * 1.46;
                    bodyAlpha = body * smoothstep(cut - 0.055, cut + 0.012, solid);

                    float aaD = max(fwidth(d) * 1.30, 0.014);
                    float coreEnd = lipW * (1.0 - _Age * 0.34) * smoothstep(0.98, 0.06, k);
                    float hiEnd   = clamp(coreEnd + 0.38, 0.34, 0.76);
                    float midEnd  = 0.86;

                    float coreBand = smoothstep(coreEnd + aaD, max(0.0, coreEnd - aaD), d);
                    float hiBand   = smoothstep(hiEnd + aaD, max(0.0, hiEnd - aaD), d);
                    float midBand  = smoothstep(midEnd + aaD, max(0.0, midEnd - aaD), d);

                    inkMask = saturate(1.0 - midBand) * bodyAlpha * inkAmt * (1.0 - _Age * 0.28);

                    col = lerp(_Ramp3.rgb, _Ramp1.rgb, midBand);
                    col = lerp(col, _Ramp0.rgb, hiBand);
                    col = lerp(col, lipCol, coreBand);
                }

                float a = saturate(bodyAlpha * _Alpha);
                clip(a - 0.004);

                // Calibrated day/night HDR: razor dark indigo cel contour + vivid saturation by day; controlled crisp bloom by night.
                float nightHdrScale = lerp(1.0, 0.82, night);
                float inkVis = saturate(inkMask * lerp(1.0, 0.62, night));
                float3 litCol = lerp(col * _Intensity * nightHdrScale, _Ramp4.rgb, inkVis);

                float baseCover = saturate(_Cover) * lerp(1.0, 0.84, night);
                float cover = saturate(lerp(baseCover, 0.97, inkVis));

                float3 premul = litCol * a;
                float outA = a * cover;
                premul = MixFogColor(premul, unity_FogColor.rgb * outA, IN.fogFactor);
                return half4(premul, outA);
            }
            ENDHLSL
        }
    }
}
