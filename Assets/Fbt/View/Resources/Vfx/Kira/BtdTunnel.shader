Shader "Fbt/KiraBtdTunnel"
{
    Properties
    {
        _BgTex ("ASBR Swirling Marble (btd_bg01)", 2D) = "white" {}
        _Bg2Tex ("ASBR Iridescent Cosmic Nebula (btd_bg02)", 2D) = "white" {}
        _StarTex ("ASBR Warp Dust (btd_dust01)", 2D) = "black" {}
        // _TunnelParams = (Mode: 0=3DMarbleCosmosTunnel, 1=ConcentricSuctionSpeedlines, Time, SuctionIntensity 0..1, Alpha)
        _TunnelParams ("Mode, Time, Suction, Alpha", Vector) = (0, 0, 0.5, 1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent-20" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BgTex);   SAMPLER(sampler_BgTex);
            TEXTURE2D(_Bg2Tex);  SAMPLER(sampler_Bg2Tex);
            TEXTURE2D(_StarTex); SAMPLER(sampler_StarTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _TunnelParams;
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

            half4 frag(Varyings i) : SV_Target
            {
                float mode    = _TunnelParams.x;
                float time    = _TunnelParams.y;
                float suction = saturate(_TunnelParams.z);
                float alpha   = saturate(_TunnelParams.w);
                if (alpha <= 0.002) discard;

                // i.uv.x = radial angle 0..1 (integer tiling -> 100% seamless cylinder!)
                // i.uv.y = depth down the 3D tunnel 0 (behind camera) -> 1 (distant open galaxy throat!)
                float u = i.uv.x;
                float v = i.uv.y;

                // Smooth fade behind camera (v ~ 0) AND smooth open portal window into deep space at far throat (v -> 1)!
                float nearFade = smoothstep(0.00, 0.09, v);
                float farOpen  = 1.0 - smoothstep(0.76, 0.99, v);

                // ── MODE 0: AUTHENTIC ASBR 3D PERSPECTIVE SWIRLING TIME-REWIND TUNNEL ──
                if (mode < 0.5)
                {
                    // Rapid backward helical UV scroll matching ASBR 4kwk01_eff_bg01 uvOffset0 / uvOffset1!
                    // Accelerates violently as suction rises (0 -> 1) while Kosaku & Killer Queen get pulled in!
                    float flowSpeed = lerp(1.35, 2.85, suction);
                    float twist1 = u * 3.0 + v * 2.4 - time * 0.22;
                    float twist2 = u * 2.0 - v * 1.6 + time * 0.14;

                    float2 uvBg1 = float2(twist1, v * 5.2 - time * flowSpeed);
                    float2 uvBg2 = float2(twist2 + 0.37, v * 3.6 - time * (flowSpeed * 0.72));
                    float2 uvCol = float2(u * 2.0 + v * 1.1 - time * 0.12, v * 2.4 - time * (flowSpeed * 0.48));

                    float m1 = SAMPLE_TEXTURE2D(_BgTex, sampler_BgTex, uvBg1).r;
                    float m2 = SAMPLE_TEXTURE2D(_BgTex, sampler_BgTex, uvBg2).r;
                    float3 irid = pow(saturate(SAMPLE_TEXTURE2D(_Bg2Tex, sampler_Bg2Tex, uvCol).rgb), 1.35);

                    // Iconic JoJo ASBR black-and-amethyst marble veins + electric sapphire/magenta/gold nebula glow!
                    float marble = saturate(m1 * 0.68 + m2 * 0.42);
                    float darkChannel = pow(saturate(1.0 - marble), 1.65);
                    float brightCrest = pow(marble, 2.4);

                    // Deep obsidian-indigo recesses + jewel violet-magenta marble bands + iridescent cyan/gold cosmic sheen
                    float3 recessCol = float3(0.008, 0.003, 0.036);
                    float3 veinCol   = lerp(float3(0.30, 0.06, 0.90), float3(0.98, 0.16, 0.86), smoothstep(0.22, 0.84, m1));
                    veinCol = lerp(veinCol, irid * 1.65 + float3(0.14, 0.72, 1.42) * 0.48, 0.50);

                    float3 rgb = lerp(recessCol, veinCol * 1.18, brightCrest * 0.88 + (1.0 - darkChannel) * 0.30);

                    // Subtle glowing concentric time-rewind pulses rushing down the curved 3D tunnel ribs (no bullseye clutter!)
                    float ringWave = pow(saturate(sin(v * 52.0 - time * lerp(10.0, 22.0, suction)) * 0.5 + 0.5), 16.0);
                    float ringFade = smoothstep(0.08, 0.30, v) * smoothstep(0.92, 0.58, v);
                    rgb += lerp(float3(0.28, 0.78, 1.52), float3(1.42, 0.92, 0.32), brightCrest) * ringWave * ringFade * (0.24 + suction * 0.28);

                    // Rushing starlight warp dust flecks along the curved tunnel walls (real btd_dust01!)
                    float4 dSamp = SAMPLE_TEXTURE2D(_StarTex, sampler_StarTex, float2(u * 6.0 + v * 1.5, v * 9.0 - time * (flowSpeed * 2.2)));
                    float dust = pow(saturate(dSamp.r * dSamp.a), 1.25);
                    rgb += lerp(float3(0.65, 0.92, 1.65), float3(1.55, 1.10, 0.45), m2) * dust * (0.78 + suction * 0.65);

                    // Luminous cosmic throat halo opening smoothly onto the deep-space galaxy singularity!
                    float throatGlow = smoothstep(0.58, 0.94, v) * farOpen;
                    rgb += lerp(float3(0.58, 0.18, 1.42), float3(1.42, 1.12, 1.62), smoothstep(0.72, 0.95, v)) * throatGlow * (0.48 + suction * 0.62);

                    // Semi-translucent dark channels let distant deep-space spiral galaxies peek subtly through the vortex walls,
                    // while vivid marble ribbons form a deep, unmistakable 3D perspective tunnel!
                    float wallAlpha = lerp(0.54, 0.92, saturate(brightCrest * 0.92 + throatGlow * 0.55 + ringWave * 0.30));
                    float outA = saturate(wallAlpha * nearFade * farOpen * alpha);
                    if (outA <= 0.003) discard;

                    // Filmic HDR clamp to keep vivid jewel colors without white washout
                    rgb = rgb / (1.0 + rgb * 0.28);
                    return half4(rgb, outA);
                }

                // ── MODE 1: AUTHENTIC ASBR CONCENTRIC 3D ANIME SUCTION SPEEDLINES (4kwk01_concentline_bg01!) ──
                // Razor-sharp streaks rushing violently down the tunnel toward the vanishing throat!
                float laneCount = 84.0;
                float lane = frac(u + time * 0.035) * laneCount;
                float lIdx = floor(lane);
                float lDist = abs(frac(lane) - 0.5) * 2.0;
                float r1 = hash11(lIdx * 17.3 + 3.1);
                float r2 = hash11(lIdx * 43.7 + 9.7);

                // Only ~42% of lanes active at once (rises to ~68% during final spaghetti vortex suck-in!)
                float activeLine = step(lerp(0.58, 0.30, suction), r1);
                float thickness = lerp(0.12, 0.26, r2 * (0.65 + suction * 0.45));
                float lineCore = exp2(-pow(lDist / max(0.04, thickness), 2.0) * 3.8);

                // Long rushing dashes flying rapidly away from camera straight into the vanishing throat!
                float rush = sin(v * (9.0 + r2 * 14.0) - time * lerp(14.0, 32.0, suction) + r1 * 62.0) * 0.5 + 0.5;
                float dash = smoothstep(0.22, 0.88, rush);

                // Classic JoJo Part 4 palette: electric violet-magenta, diamond cyan-white, burnished gold!
                float3 sCol = lerp(float3(0.95, 0.22, 1.38), float3(0.38, 0.92, 1.65), step(0.45, r2));
                sCol = lerp(sCol, float3(1.55, 1.18, 0.48), step(0.80, r2));
                sCol = lerp(sCol, float3(1.65, 1.55, 1.75), lineCore * 0.45);

                float coneFade = smoothstep(0.02, 0.16, v) * (1.0 - smoothstep(0.88, 1.00, v));
                float outAlpha = saturate(lineCore * dash * activeLine * coneFade * alpha * lerp(0.58, 0.95, suction));
                if (outAlpha <= 0.004) discard;
                return half4(sCol * (0.95 + suction * 0.55), outAlpha);
            }
            ENDHLSL
        }
    }
}
