Shader "Fbt/QteMindscapeMoon"
{
    Properties
    {
        _CoreColor ("Moon Core Color", Color) = (1.35, 0.14, 0.20, 1.0)
        _RimColor ("Moon Rim & Corona Color", Color) = (1.00, 0.08, 0.18, 1.0)
        _MysticColor ("Mystic Flare Color", Color) = (0.20, 0.88, 1.00, 1.0)
        _Params ("x=Glow, y=Time, z=MysticFlare, w=SajuEclipse", Vector) = (1.25, 0.0, 0.0, 0.0)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent-40"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "QteMindscapeMoon"
            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float4 _RimColor;
                float4 _MysticColor;
                float4 _Params;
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

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float s = 0.0;
                float a = 0.5;
                float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                for (int i = 0; i < 5; i++)
                {
                    s += ValueNoise(p) * a;
                    p = mul(rot, p) * 2.04 + float2(11.3, 6.7);
                    a *= 0.5;
                }
                return s;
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
                float2 p = IN.uv * 2.0 - 1.0;
                float d = length(p);
                if (d >= 0.985)
                    return half4(0.0, 0.0, 0.0, 0.0);

                float glow = _Params.x;
                float t = _Params.y;
                float mystic = _Params.z;
                float isSaju = _Params.w;

                const float R = 0.34;
                float discMask = 1.0 - smoothstep(R - 0.007, R + 0.005, d);

                float3 discCol = float3(0.0, 0.0, 0.0);
                if (discMask > 0.001)
                {
                    float2 q = p / R;
                    float r2 = dot(q, q);
                    float z = sqrt(max(0.0001, 1.0 - min(0.999, r2)));
                    float2 sp = q / (0.62 + 0.38 * z);

                    // Domain-warped Tsukihime lunar seas (maria) + crisp volcanic ridge detail
                    float2 warp = float2(
                        Fbm(sp * 1.9 + float2(2.1, -1.4)) - 0.5,
                        Fbm(sp * 1.9 + float2(-3.6, 4.1)) - 0.5
                    ) * 0.78;

                    float maria = Fbm(sp * 2.4 + warp + float2(0.8, -0.5));
                    float med = Fbm(sp * 5.2 - warp * 0.4 + float2(3.1, -2.2));
                    float fine = Fbm(sp * 11.5 + float2(-4.2, 5.1));
                    float ridge = 1.0 - abs(Fbm(sp * 4.8 + warp * 0.5) * 2.0 - 1.0);

                    float seas = smoothstep(0.32, 0.74, maria);
                    float highland = saturate(0.14 + seas * 0.64 + (med - 0.5) * 0.28 + (fine - 0.5) * 0.16 + ridge * ridge * 0.10);

                    // Slight upper-left lunar illumination + glowing blood-eclipse rim
                    float lightBias = saturate(0.74 + q.y * 0.18 - q.x * 0.12);
                    float limb = pow(z, lerp(0.32, 0.46, isSaju));
                    float rimFire = pow(saturate(1.0 - z), 2.8);

                    float3 darkSea = lerp(float3(0.12, 0.008, 0.020), float3(0.08, 0.004, 0.010), isSaju);
                    float3 midCrimson = _CoreColor.rgb * lerp(0.84, 0.92, isSaju);
                    float3 palePeak = lerp(float3(1.50, 0.56, 0.46), float3(1.58, 0.42, 0.28), isSaju);

                    float3 surface = lerp(darkSea, midCrimson, highland);
                    surface = lerp(surface, palePeak, smoothstep(0.64, 0.98, highland) * 0.52);
                    surface *= limb * lightBias;

                    // Fiery crimson eclipse rim + subtle inner glow pulse
                    float breath = 0.95 + 0.05 * sin(t * 1.4);
                    surface += _RimColor.rgb * (rimFire * lerp(0.85, 1.35, isSaju));
                    discCol = surface * (glow * breath);
                }

                // Tight, atmospheric eclipse corona (fades cleanly to black well before horizon & quad border)
                float boxKill = 1.0 - smoothstep(0.46, 0.84, d);
                boxKill *= boxKill;

                float ang = atan2(p.y, p.x);
                float rays = 0.88 + 0.12 * sin(ang * 7.0 + t * 0.25) * cos(ang * 4.0 - t * 0.18);
                float edgeDist = max(0.0, d - R);

                float eclipseRing = exp(-pow((d - R) * 24.0, 2.0)) * lerp(0.62, 0.92, isSaju);
                float innerHalo = exp(-edgeDist * 11.5) * 0.48 * rays * (1.0 - discMask * 0.80);
                float outerAura = exp(-edgeDist * 5.2) * 0.16 * rays * (1.0 - discMask);

                float3 coronaCol = _RimColor.rgb * ((eclipseRing + innerHalo + outerAura) * glow * boxKill);

                // Subtle Mystic Eyes cyan corona shimmer during Awakening/Finisher (scaled by glow so dimmed portraits stay clean)
                if (mystic > 0.01 && glow > 0.02)
                {
                    float cyanRing = exp(-pow((d - (R + 0.022)) * 24.0, 2.0)) * mystic * 0.36 * saturate(glow * 1.4) * boxKill;
                    coronaCol += _MysticColor.rgb * cyanRing;
                }

                // Premultiplied output: opaque disc (a = discMask) + pure additive corona (a = 0 outside disc)
                float3 outRgb = discCol * discMask + coronaCol;
                return half4(outRgb, discMask);
            }
            ENDHLSL
        }
    }
}
