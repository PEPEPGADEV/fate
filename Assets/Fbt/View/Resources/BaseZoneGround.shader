Shader "Fbt/BaseZoneGround"
{
    Properties
    {
        _PrimaryColor ("Primary Color", Color) = (1.0, 0.80, 0.32, 1.0)
        _AccentColor ("Accent Color", Color) = (0.30, 0.88, 0.68, 1.0)
        _ShopActive ("Shop Active", Range(0, 1)) = 1.0
        _LockWeight ("Lock Weight", Range(0, 1)) = 0.0
        _UnlockPulse ("Unlock Pulse", Range(0, 1)) = 0.0
        _HeroPosWS ("Hero World Pos (xyz, active)", Vector) = (0, 0, 0, 0)
        _BreachMask ("Breach Sector Mask", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent-14"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "BaseZoneGround"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -2, -2

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_FbtFowTex);
            SAMPLER(sampler_FbtFowTex);
            float4 _FbtFowBounds;
            float4 _FbtFowTexelSize;
            float _FbtFowEnabled;
            float _FbtMapTime;
            float _FbtMapTimeActive;

            CBUFFER_START(UnityPerMaterial)
                float4 _PrimaryColor;
                float4 _AccentColor;
                float _ShopActive;
                float _LockWeight;
                float _UnlockPulse;
                float4 _HeroPosWS;
                float _BreachMask;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv0 : TEXCOORD0; // x = radial [0..1] (0.88 = exact BaseShopRadius), y = unused
                float2 uv1 : TEXCOORD1; // x = angle radians [0..2pi], y = terrain flatness mask [0..1]
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv0 : TEXCOORD1;
                float2 uv1 : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionWS = posWS;
                output.positionCS = TransformWorldToHClip(posWS);
                output.uv0 = input.uv0;
                output.uv1 = input.uv1;
                return output;
            }

            float SampleFowVisibility(float3 posWS)
            {
                if (_FbtFowEnabled < 0.5) return 1.0;
                float2 fowUV = saturate((posWS.xz * 100.0 - _FbtFowBounds.xy) * _FbtFowBounds.zw);
                float2 d = _FbtFowTexelSize.xy * 0.85;
                float vis = SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, fowUV, 0).r * 4.0
                    + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2( d.x,  d.y)), 0).r
                    + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2(-d.x,  d.y)), 0).r
                    + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2( d.x, -d.y)), 0).r
                    + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2(-d.x, -d.y)), 0).r;
                vis *= 0.125;
                return smoothstep(0.05, 0.40, vis);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float slopeMask = saturate(input.uv1.y);
                if (slopeMask < 0.01) discard;

                float fowMask = SampleFowVisibility(input.positionWS);
                if (fowMask < 0.004) discard;

                float r = saturate(input.uv0.x);
                float ang = input.uv1.x;
                float tNow = _FbtMapTimeActive > 0.5 ? _FbtMapTime : _Time.y;

                // Open ground doorway on breached 16-sector wall segments.
                float breachCut = 1.0;
                float breachEdge = 0.0;
                uint breachMask = (uint)floor(_BreachMask + 0.5);
                if (breachMask != 0u)
                {
                    float secPos = frac(ang / 6.2831853) * 16.0;
                    int sec = (int)floor(secPos) & 15;
                    float secFrac = frac(secPos);
                    bool secBroken = ((breachMask >> sec) & 1u) != 0u;
                    bool prevBroken = ((breachMask >> ((sec + 15) & 15)) & 1u) != 0u;
                    bool nextBroken = ((breachMask >> ((sec + 1) & 15)) & 1u) != 0u;
                    if (secBroken)
                    {
                        float nearPrev = prevBroken ? 1.0 : secFrac;
                        float nearNext = nextBroken ? 1.0 : (1.0 - secFrac);
                        breachCut = 1.0 - smoothstep(0.0, 0.09, min(nearPrev, nearNext));
                    }
                    else if (prevBroken || nextBroken)
                    {
                        float dLeft = prevBroken ? secFrac : 1.0;
                        float dRight = nextBroken ? (1.0 - secFrac) : 1.0;
                        breachEdge = exp(-pow(min(dLeft, dRight) / 0.08, 2.0));
                    }
                }

                // Exact BaseShopRadius sits at r = 0.88.
                const float rimPos = 0.88;
                const float innerRailPos = 0.68;

                float aaR = max(fwidth(r) * 1.35, 0.004);

                // Dark contrast backing right under the perimeter so bright lines stay razor-sharp on sunlit stone.
                float dRim = abs(r - rimPos);
                float shadowBand = (1.0 - smoothstep(0.060, 0.135, dRim)) * (1.0 - smoothstep(0.96, 1.0, r));
                float shadowAlpha = shadowBand * lerp(0.56, 0.72, max(_ShopActive, _LockWeight));

                // Primary solid glowing perimeter border at exact 9.00 m boundary.
                float rimHalfW = lerp(0.032, 0.042, max(_ShopActive * 0.7, _LockWeight));
                float outerRim = 1.0 - smoothstep(rimHalfW - aaR, rimHalfW + aaR, dRim);
                float outerCore = 1.0 - smoothstep(0.011 - aaR * 0.5, 0.015 + aaR, dRim);

                // Secondary inner arcane rail + slow rotating runic dashes + directional ticks.
                float dInner = abs(r - innerRailPos);
                float dashWave = sin(ang * 24.0 - tNow * lerp(0.55, 1.35, _LockWeight));
                float dashMask = smoothstep(-0.18, 0.18, dashWave);
                float innerRail = (1.0 - smoothstep(0.012 - aaR, 0.014 + aaR, dInner)) * (0.28 + 0.58 * dashMask);

                // Crisp architectural inward ticks between inner rail and outer perimeter (32 around ring).
                float tickWave = cos(ang * 32.0);
                float tickAng = smoothstep(0.90, 0.985, tickWave);
                float tickRad = smoothstep(innerRailPos - 0.01, innerRailPos + 0.02, r)
                    * (1.0 - smoothstep(rimPos - 0.02, rimPos + 0.01, r));
                float ticks = tickAng * tickRad * 0.62;

                // Soft inward floor sanctuary wash (clearly shows which side is INSIDE the shop zone).
                float insideEdge = 1.0 - smoothstep(rimPos - 0.015, rimPos + 0.015, r);
                float inwardGrad = pow(saturate(r / rimPos), 2.35) * smoothstep(0.0, 0.22, r) * insideEdge;
                float breathe = 0.90 + 0.10 * sin(tNow * 2.2 + ang * 4.0);
                float floorWash = inwardGrad * lerp(0.16, 0.28, _ShopActive) * breathe;

                // Subtle proximity highlight when the local hero walks near the shop threshold.
                float heroProx = 0.0;
                if (_HeroPosWS.w > 0.5)
                {
                    float2 dHero = input.positionWS.xz - _HeroPosWS.xz;
                    float distM = length(dHero);
                    heroProx = exp(-distM * distM / 4.2) * (0.45 + 0.55 * outerRim);
                }

                // Expanding shockwave pulse along the ground band right when the Buy Phase cage unlocks.
                float unlockWave = 0.0;
                if (_UnlockPulse > 0.001 && _UnlockPulse < 0.999)
                {
                    float waveR = lerp(0.15, 0.98, _UnlockPulse);
                    float dWave = abs(r - waveR);
                    float env = (1.0 - _UnlockPulse) * smoothstep(0.0, 0.08, _UnlockPulse);
                    unlockWave = exp(-dWave * dWave / 0.008) * env * 1.15;
                }

                shadowAlpha *= breachCut;
                outerRim *= breachCut;
                outerCore *= breachCut;
                innerRail *= breachCut;
                ticks *= breachCut;
                floorWash *= lerp(0.32, 1.0, breachCut);

                float fgMask = saturate(
                    outerRim * lerp(0.84, 0.98, max(_ShopActive * 0.7, _LockWeight))
                    + innerRail * lerp(0.55, 0.78, max(_ShopActive, _LockWeight))
                    + ticks * lerp(0.45, 0.72, max(_ShopActive, _LockWeight))
                    + floorWash
                    + heroProx * 0.34
                    + unlockWave * 0.85);

                float fgAlpha = saturate(fgMask * _PrimaryColor.a);
                float bgAlpha = saturate(shadowAlpha * _PrimaryColor.a);
                float outAlpha = (fgAlpha + bgAlpha * (1.0 - fgAlpha)) * fowMask * slopeMask;
                if (outAlpha < 0.004) discard;

                // Color blend: accent tint in floor wash -> primary gold/cyan on rails -> hot white-gold core.
                float railFactor = saturate(outerRim + innerRail * 0.8 + ticks * 0.7);
                half3 fgRgb = lerp(_AccentColor.rgb, _PrimaryColor.rgb, (half)railFactor);
                half3 hotCore = half3(1.0h, 0.97h, 0.86h);
                float hotMix = saturate(outerCore * 0.55 + heroProx * 0.35 + unlockWave * 0.65 + breachEdge * outerRim * 0.55);
                fgRgb = lerp(fgRgb, hotCore, (half)hotMix);

                half3 shadowRgb = half3(0.025h, 0.035h, 0.055h);
                float rawOut = fgAlpha + bgAlpha * (1.0 - fgAlpha);
                half3 outRgb = (fgRgb * (half)fgAlpha + shadowRgb * (half)(bgAlpha * (1.0 - fgAlpha))) / (half)max(rawOut, 1e-4);

                return half4(outRgb, (half)saturate(outAlpha));
            }
            ENDHLSL
        }
    }
}
