Shader "Fbt/RyougiGroundMarker"
{
    Properties
    {
        [HDR] _AccentColor ("Crimson Death-Line HDR", Color) = (2.65, 0.14, 0.26, 1)
        _Phase ("Time Phase", Float) = 0.0
        _Intensity ("Intensity", Range(0.0, 4.0)) = 1.0
        _Mode ("Mode (0=GroundKnifeSeal, 1=DropReticle, 2=QPreviewLine)", Float) = 0.0
        _Params ("x=AuxA, y=AuxB, z=AuxC, w=AuxD", Vector) = (0, 0, 1, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+42"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        // Crafted Kara no Kyoukai ground markers for Ryougi Shiki:
        // Mode 0: Grounded blade-in-stone slit + soft directional contact shadow + refined calligraphic pickup arc
        //         (deep arterial-crimson when idle, sleek Mystic Eyes teal hairline when W-ready, urgent scarlet on expiry).
        // Mode 1: Converging Death-Line drop reticle for T falling knife & Q landing preview.
        // Mode 2: Owner-only tactical Q/F trajectory hairline.
        Pass
        {
            Name "RyougiGroundMarker"
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off
            ZTest LEqual
            Offset -2, -2
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _MapNightShare;

            CBUFFER_START(UnityPerMaterial)
                float4 _AccentColor;
                float _Phase;
                float _Intensity;
                float _Mode;
                float4 _Params;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
                float fogFactor   : TEXCOORD1;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 OutPremulGround(float3 veilCol, float coverA, float3 glowRgb, float glowA, float fogFactor)
            {
                float night = saturate(_MapNightShare);
                float cA = saturate(coverA) * lerp(0.88, 0.72, night);
                float3 premul = veilCol * cA + glowRgb * (saturate(glowA) * _Intensity * lerp(0.96, 1.18, night));
                premul = MixFogColor(premul, unity_FogColor.rgb * cA, fogFactor);
                return half4(premul, cA);
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                int mode = (int)round(_Mode);
                float2 uv = IN.uv;
                float2 p = uv * 2.0 - 1.0;
                float r = length(p);
                float ang = atan2(p.y, p.x);
                float aa = max(fwidth(r) * 1.35, 0.0040);

                // Mode 0: Planted Tanto Ground Embed & Refined Calligraphic Pickup Perimeter
                // x=remFrac (0..1), y=highlighted (0..1 W-ready), z=pulse, w=warnFrac (0..1 expiry)
                // Quad is rotated around Y so local +Y aligns with the blade's lean direction.
                if (mode == 0)
                {
                    float remFrac = saturate(_Params.x);
                    float hi = saturate(_Params.y);
                    float pulse = _Params.z;
                    float warn = saturate(_Params.w);
                    float warnActive = step(0.04, warn);
                    float outerEdge = smoothstep(1.0, 0.94, r);

                    // 1. Realistic blade-in-pavement grounding: soft elliptical contact shadow + compact jagged stone slit.
                    //    (No giant flat 4-point star sticker — keeps the 3D gleaming tanto as the visual hero!)
                    float2 shUv = p - float2(0.01, -0.055);
                    float contactShadow = exp(-dot(shUv * float2(6.5, 4.2), shUv * float2(6.5, 4.2))) * 0.64;
                    float embedPit = exp(-r * r * 145.0) * 0.82;

                    // Compact stone-entry gash matching the blade's ~26 cm width + hairline micro-crack.
                    float slitLen = 0.115;
                    float slitT = saturate(1.0 - abs(p.x) / slitLen);
                    float slitWobble = sin(p.x * 48.0) * 0.003;
                    float slitInk = smoothstep(0.022 * slitT + aa, 0.004 * slitT, abs(p.y + slitWobble)) * step(abs(p.x), slitLen);
                    float slitGlow = smoothstep(0.009 * slitT + aa * 0.6, 0.001, abs(p.y + slitWobble)) * smoothstep(slitLen, 0.01, abs(p.x));

                    float2 crP = float2(p.x * 0.82 + p.y * 0.57, -p.x * 0.57 + p.y * 0.82);
                    float crackT = saturate(1.0 - abs(crP.x) / 0.075);
                    float crackInk = smoothstep(0.011 * crackT + aa * 0.8, 0.002, abs(crP.y)) * step(abs(crP.x), 0.075) * 0.62;

                    // Understated misty ground glow right around the entry point (ensures readability on dark night asphalt
                    // without blowing out into an opaque white-cyan orb).
                    float baseGlow = exp(-r * r * 42.0) * (0.18 + 0.16 * hi + 0.24 * warnActive);
                    float entrySpark = exp(-r * r * 420.0) * (0.48 + 0.24 * max(hi, warnActive));

                    // 2. Refined Calligraphic Pickup Perimeter (2.1 m pickup radius):
                    //    Slim, anti-aliased, atmospheric — NEVER a chunky neon HUD ring or fat cyan blocks!
                    float ringR = 0.90;
                    float cwAng = frac((atan2(p.x, p.y) / 6.2831853) + 1.0);
                    float arcFill = smoothstep(remFrac + 0.012, remFrac - 0.006, cwAng);
                    float brushVar = 0.84 + 0.16 * sin(ang * 5.0 + 0.7) * cos(ang * 3.0 - 0.4);

                    // Subtle Sumi-ink under-hairline gives contrast on bright sunlit tile without looking thick or muddy.
                    float inkBand = smoothstep(0.020 + aa, 0.007, abs(r - ringR)) * (0.30 + 0.22 * arcFill + 0.10 * hi);
                    float ghostTrack = smoothstep(0.008 + aa, 0.002, abs(r - ringR)) * (0.12 + 0.08 * hi);
                    float lifeStroke = smoothstep(0.0125 * brushVar + aa, 0.0025, abs(r - ringR)) * arcFill * (0.76 + 0.16 * hi);

                    // Delicate luminous tip bead showing the live expiry sweep head.
                    float tipDist = min(abs(cwAng - remFrac), 1.0 - abs(cwAng - remFrac));
                    float tipHead = exp(-tipDist * 84.0) * smoothstep(0.028 + aa, 0.004, abs(r - ringR)) * step(0.02, remFrac);

                    // When W-dash can target this knife: sleek inner whisper ring + 4 razor-fine inward compass needles
                    // (crisp ~2 px filigree hairlines, replacing the old chunky rectangular cyan blocks!).
                    float innerEcho = smoothstep(0.0065 + aa, 0.0015, abs(r - 0.845)) * (0.28 * hi) * arcFill;
                    float aDiag = ang + 0.78539816;
                    float needleAng = smoothstep(0.99935, 0.99992, abs(cos(aDiag * 2.0)));
                    float needleRad = smoothstep(0.915, 0.892, r) * smoothstep(0.815, 0.855, r);
                    float hiNeedles = needleAng * needleRad * (0.14 + 0.82 * hi);

                    float warnPulse = lerp(1.0, 0.68 + 0.32 * sin(_Phase * 15.0), warnActive);

                    // Tasteful Fate / Kara no Kyoukai palette (rich crimson idle, luminous cool Mystic teal when W-ready —
                    // never blown-out pastel cyan-white, and urgent scarlet on expiry).
                    float3 idleRingCol   = float3(1.45, 0.14, 0.24);
                    float3 idleSlitCol   = float3(2.05, 0.20, 0.32);
                    float3 hiRingCol     = float3(0.16, 1.32, 1.26);
                    float3 hiSlitCol     = float3(0.45, 1.75, 1.68);
                    float3 warnCol       = float3(2.75, 0.14, 0.24);

                    float3 ringCol = lerp(idleRingCol, hiRingCol, hi * 0.90);
                    ringCol = lerp(ringCol, warnCol, warnActive);
                    float3 slitCol = lerp(idleSlitCol, hiSlitCol, hi * 0.82);
                    slitCol = lerp(slitCol, warnCol, warnActive);
                    float3 tipCol = lerp(float3(2.25, 1.20, 1.32), float3(0.85, 2.05, 1.98), hi * 0.88);
                    tipCol = lerp(tipCol, float3(2.90, 1.35, 1.45), warnActive);

                    float3 veilCol = lerp(float3(0.025, 0.008, 0.014), float3(0.008, 0.028, 0.034), hi * 0.75);
                    veilCol = lerp(veilCol, float3(0.065, 0.004, 0.010), warnActive * 0.85);

                    float stoneInk = saturate(slitInk + crackInk);
                    float perimGlow = saturate(ghostTrack * 0.38 + lifeStroke + innerEcho * 0.65);

                    float coverA = saturate(
                        contactShadow * 0.72 + embedPit * 0.76 + stoneInk * 0.84
                        + inkBand * 0.76 + hiNeedles * 0.45) * outerEdge * IN.color.a;

                    float3 glowRgb = (
                        ringCol * perimGlow
                        + tipCol * (tipHead * 1.15 + entrySpark * 0.58)
                        + slitCol * (slitGlow * 1.05 + baseGlow * 0.62)
                        + lerp(idleRingCol, hiSlitCol, hi) * (hiNeedles * (0.35 + 0.75 * hi))
                    ) * pulse * warnPulse * IN.color.rgb;

                    float glowA = saturate(perimGlow + tipHead + slitGlow + baseGlow * 0.65 + hiNeedles * 0.75 + entrySpark * 0.65) * outerEdge * pulse * warnPulse * IN.color.a;
                    return OutPremulGround(veilCol, coverA, glowRgb, glowA, IN.fogFactor);
                }

                // Mode 1: Converging Drop Reticle (x=progress 0..1, y=locked 0..1)
                if (mode == 1)
                {
                    float u = saturate(_Params.x);
                    float locked = step(0.5, _Params.y);
                    float outerEdge = smoothstep(1.0, 0.94, r);

                    float closeR = lerp(0.90, 0.16, u);
                    float outerInk = smoothstep(0.020 + aa, 0.007, abs(r - 0.90)) * 0.48;
                    float outerHair = smoothstep(0.012 + aa, 0.0025, abs(r - 0.90)) * 0.62;
                    float closeInk = smoothstep(0.028 + aa, 0.009, abs(r - closeR)) * 0.66;
                    float closeHair = smoothstep(0.018 + aa, 0.003, abs(r - closeR)) * 0.96;

                    float aDiag = ang + 0.78539816;
                    float lockTicks = smoothstep(0.994, 0.9995, abs(cos(aDiag * 2.0)))
                        * smoothstep(closeR + 0.11, closeR + 0.02, r)
                        * smoothstep(max(0.03, closeR - 0.12), closeR - 0.02, r);
                    float centerCross = smoothstep(0.992, 0.9995, abs(cos(aDiag * 2.0)))
                        * smoothstep(0.24, 0.03, r) * (0.32 + 0.78 * locked);
                    float centerPin = exp(-r * r * lerp(48.0, 160.0, u)) * (0.48 + 0.58 * u);
                    float shadowPool = exp(-r * r * lerp(18.0, 48.0, u)) * lerp(0.24, 0.54, u);

                    float3 ringCol = lerp(float3(0.22, 1.55, 1.48), _AccentColor.rgb, locked);
                    float3 tickCol = lerp(float3(0.58, 1.95, 1.88), float3(2.85, 1.45, 1.55), locked);
                    float3 veilCol = lerp(float3(0.010, 0.030, 0.038), float3(0.068, 0.004, 0.012), locked);

                    float mRing = saturate(outerHair + closeHair + centerPin * 0.80);
                    float mTick = saturate(lockTicks * 0.88 + centerCross * 1.05);
                    float coverA = saturate(shadowPool + outerInk + closeInk + mTick * 0.68) * outerEdge * IN.color.a;
                    float3 glowRgb = (ringCol * mRing + tickCol * mTick) * IN.color.rgb;
                    return OutPremulGround(veilCol, coverA, glowRgb, saturate(mRing + mTick) * outerEdge * IN.color.a, IN.fogFactor);
                }

                // Mode 2: Tactical Q/F Trajectory Hairline (x=isCrimson, y=dashDensity)
                {
                    float isRed = step(0.5, _Params.x);
                    float dashes = max(2.0, _Params.y);
                    float u = uv.x;
                    float lat = abs(uv.y * 2.0 - 1.0);
                    float dashWave = smoothstep(0.14, 0.44, sin((u * dashes - _Phase * 2.4) * 6.2831853));
                    float lineCore = exp(-pow(lat / 0.18, 2.2));
                    float lineSoft = exp(-pow(lat / 0.52, 2.0)) * 0.48;
                    float endMask = smoothstep(0.0, 0.04, u) * smoothstep(1.0, 0.96, u);
                    float mask = (lineCore * (0.48 + 0.52 * dashWave) + lineSoft * 0.36) * endMask * IN.color.a;
                    float3 col = lerp(float3(0.24, 1.65, 1.56), _AccentColor.rgb, isRed);
                    float3 veil = lerp(float3(0.010, 0.030, 0.038), float3(0.068, 0.004, 0.012), isRed);
                    return OutPremulGround(veil, mask * 0.62, col * IN.color.rgb, mask * 0.90, IN.fogFactor);
                }
            }
            ENDHLSL
        }
    }
}
