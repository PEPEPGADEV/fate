Shader "Fbt/RyougiGroundMarker"
{
    Properties
    {
        [HDR] _AccentColor ("Crimson Death-Line HDR", Color) = (2.15, 0.08, 0.18, 1)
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

        // Minimalist premultiplied ground markers for Ryougi Shiki's tactical gameplay indicators:
        // Mode 0: Ground knife pickup perimeter + clockwise duration gauge + turquoise W-ready ticks.
        // Mode 1: Converging drop reticle for T falling knife & Q landing preview.
        // Mode 2: Owner-only tactical Q trajectory hairline.
        Pass
        {
            Name "RyougiGroundMarker"
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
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
                float cA = saturate(coverA) * lerp(0.84, 0.56, night);
                float3 premul = veilCol * cA + glowRgb * (saturate(glowA) * _Intensity * lerp(0.95, 1.15, night));
                premul = MixFogColor(premul, unity_FogColor.rgb * cA, fogFactor);
                return half4(premul, cA);
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                int mode = (int)round(_Mode);
                float2 uv = IN.uv;
                float2 centered = uv * 2.0 - 1.0;
                float r = length(centered);
                float ang = atan2(centered.y, centered.x);

                // Mode 0: Ground Knife Pickup Seal (x=remFrac, y=highlighted, z=pulse, w=warnFrac)
                if (mode == 0)
                {
                    float remFrac = saturate(_Params.x);
                    float hi = saturate(_Params.y);
                    float pulse = _Params.z;
                    float warn = saturate(_Params.w);
                    float warnActive = step(0.04, warn);
                    float outerEdge = smoothstep(1.0, 0.95, r);

                    float cwAng = frac((atan2(centered.x, centered.y) / 6.2831853) + 1.0);
                    float arcFill = smoothstep(remFrac + 0.010, remFrac - 0.008, cwAng);
                    float baseHair = smoothstep(0.012, 0.002, abs(r - 0.93)) * (0.24 + 0.16 * hi);
                    float lifeHair = smoothstep(0.017, 0.003, abs(r - 0.93)) * arcFill * (0.80 + 0.22 * hi);
                    float tipDist = min(abs(cwAng - remFrac), 1.0 - abs(cwAng - remFrac));
                    float tipDot = exp(-tipDist * 96.0) * smoothstep(0.026, 0.004, abs(r - 0.93)) * step(0.02, remFrac);

                    float aCard = ang + 0.78539816;
                    float hiTicks = smoothstep(0.9978, 0.9999, abs(cos(aCard * 2.0)))
                        * smoothstep(0.94, 0.91, r) * smoothstep(0.75, 0.80, r) * hi;

                    float entryScuff = exp(-r * r * 92.0) * 0.65;
                    float centerPin = exp(-r * r * 480.0) * (0.55 + 0.35 * max(hi, warnActive));
                    float warnPulse = lerp(1.0, 0.74 + 0.26 * sin(_Phase * 14.0), warnActive);

                    float3 ringCol = lerp(float3(0.72, 1.02, 1.52), float3(0.24, 1.82, 1.68), hi * 0.78);
                    ringCol = lerp(ringCol, _AccentColor.rgb, warnActive);
                    float3 tickCol = float3(0.24, 1.90, 1.72);

                    float perimM = saturate(baseHair * 0.48 + lifeHair * 0.92 + tipDot * 1.15);
                    float3 veilCol = lerp(float3(0.018, 0.026, 0.068), float3(0.068, 0.004, 0.012), warnActive * 0.85);
                    float coverA = saturate(entryScuff + perimM * 0.74 + hiTicks * 0.80 + centerPin * 0.65) * outerEdge * IN.color.a;
                    float3 glowRgb = (ringCol * (perimM + centerPin * 0.70) + tickCol * (hiTicks * 1.18)) * pulse * warnPulse * IN.color.rgb;
                    float glowA = saturate(perimM + hiTicks + centerPin) * outerEdge * pulse * warnPulse * IN.color.a;
                    return OutPremulGround(veilCol, coverA, glowRgb, glowA, IN.fogFactor);
                }

                // Mode 1: Converging Drop Reticle (x=progress 0..1, y=locked 0..1)
                if (mode == 1)
                {
                    float u = saturate(_Params.x);
                    float locked = step(0.5, _Params.y);
                    float outerEdge = smoothstep(1.0, 0.95, r);

                    float closeR = lerp(0.92, 0.16, u);
                    float outerHair = smoothstep(0.011, 0.002, abs(r - 0.93)) * 0.52;
                    float closeHair = smoothstep(0.017, 0.003, abs(r - closeR)) * 0.94;

                    float aDiag = ang + 0.78539816;
                    float lockTicks = smoothstep(0.996, 0.9998, abs(cos(aDiag * 2.0)))
                        * smoothstep(closeR + 0.10, closeR + 0.015, r)
                        * smoothstep(max(0.03, closeR - 0.12), closeR - 0.015, r);
                    float centerCross = smoothstep(0.994, 0.9997, abs(cos(aDiag * 2.0)))
                        * smoothstep(0.24, 0.03, r) * locked;
                    float centerPin = exp(-r * r * lerp(64.0, 180.0, u)) * (0.45 + 0.55 * u);
                    float shadowPool = exp(-r * r * lerp(18.0, 58.0, u)) * lerp(0.18, 0.48, u);

                    float3 ringCol = lerp(float3(0.75, 1.05, 1.52), _AccentColor.rgb, locked);
                    float3 tickCol = lerp(float3(0.24, 1.82, 1.68), float3(2.25, 1.45, 1.55), locked);
                    float3 veilCol = lerp(float3(0.018, 0.026, 0.068), float3(0.068, 0.004, 0.012), locked);

                    float mRing = saturate(outerHair + closeHair + centerPin * 0.75);
                    float mTick = saturate(lockTicks * 0.85 + centerCross * 1.15);
                    float coverA = saturate(shadowPool + mRing * 0.70 + mTick * 0.76) * outerEdge * IN.color.a;
                    float3 glowRgb = (ringCol * mRing + tickCol * mTick) * IN.color.rgb;
                    return OutPremulGround(veilCol, coverA, glowRgb, saturate(mRing + mTick) * outerEdge * IN.color.a, IN.fogFactor);
                }

                // Mode 2: Tactical Q Trajectory Hairline (x=isCrimson, y=dashDensity)
                {
                    float isRed = step(0.5, _Params.x);
                    float dashes = max(2.0, _Params.y);
                    float u = uv.x;
                    float lat = abs(uv.y * 2.0 - 1.0);
                    float dashWave = smoothstep(0.18, 0.45, sin((u * dashes - _Phase * 2.2) * 6.2831853));
                    float lineCore = exp(-pow(lat / 0.16, 2.2));
                    float lineSoft = exp(-pow(lat / 0.48, 2.0)) * 0.45;
                    float endMask = smoothstep(0.0, 0.04, u) * smoothstep(1.0, 0.96, u);
                    float mask = (lineCore * (0.45 + 0.55 * dashWave) + lineSoft * 0.35) * endMask * IN.color.a;
                    float3 col = lerp(float3(0.76, 1.05, 1.48), _AccentColor.rgb, isRed);
                    float3 veil = lerp(float3(0.018, 0.026, 0.068), float3(0.068, 0.004, 0.012), isRed);
                    return OutPremulGround(veil, mask * 0.62, col * IN.color.rgb, mask * 0.88, IN.fogFactor);
                }
            }
            ENDHLSL
        }
    }
}
