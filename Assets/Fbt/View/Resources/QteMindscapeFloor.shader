Shader "Fbt/QteMindscapeFloor"
{
    Properties
    {
        _CrimsonColor ("Crimson Color", Color) = (1.0, 0.08, 0.22, 1.0)
        _CyanColor ("Cyan Color", Color) = (0.16, 0.86, 1.0, 1.0)
        _MoonColor ("Moon Reflection Color", Color) = (1.0, 0.14, 0.24, 1.0)
        _IntensityParams ("x=Crimson, y=Cyan, z=Time, w=MysticFlare", Vector) = (1.2, 0.35, 0.0, 0.0)
        _StageOrigin ("Stage Origin WS", Vector) = (0, -260, -440, 0)
        _MoonPosWS ("Moon World Pos", Vector) = (0, -243, -378, 0)
        _FighterA ("Fighter A local xz, glow, shadow", Vector) = (0, -2.4, 0.6, 1.0)
        _FighterB ("Fighter B local xz, glow, shadow", Vector) = (0,  3.0, 0.7, 1.0)
        _FighterACol ("Fighter A Glow Color", Color) = (0.22, 0.78, 1.0, 1.0)
        _FighterBCol ("Fighter B Glow Color", Color) = (0.86, 0.18, 1.0, 1.0)
        _ImpactData ("Impact local xz, age, strength", Vector) = (0, 0, 10.0, 0.0)
        _ImpactColor ("Impact Color", Color) = (0.35, 0.92, 1.0, 1.0)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent-20"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "QteMindscapeFloor"
            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _CrimsonColor;
                float4 _CyanColor;
                float4 _MoonColor;
                float4 _IntensityParams;
                float4 _StageOrigin;
                float4 _MoonPosWS;
                float4 _FighterA;
                float4 _FighterB;
                float4 _FighterACol;
                float4 _FighterBCol;
                float4 _ImpactData;
                float4 _ImpactColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posWS : TEXCOORD0;
                float2 localXZ : TEXCOORD1;
            };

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
                for (int i = 0; i < 3; i++)
                {
                    s += ValueNoise(p) * a;
                    p = p * 2.07 + float2(13.1, 7.7);
                    a *= 0.5;
                }
                return s;
            }

            // Sharp Voronoi border distance (0 right on fracture crack, >0 inside obsidian plates).
            float VoronoiEdge(float2 p)
            {
                float2 n = floor(p);
                float2 f = frac(p);
                float2 mg = 0.0;
                float2 mr = 0.0;
                float md = 8.0;

                [unroll]
                for (int j = -1; j <= 1; j++)
                {
                    [unroll]
                    for (int i = -1; i <= 1; i++)
                    {
                        float2 g = float2((float)i, (float)j);
                        float2 o = Hash22(n + g) * 0.78 + 0.11;
                        float2 r = g + o - f;
                        float d = dot(r, r);
                        if (d < md)
                        {
                            md = d;
                            mr = r;
                            mg = g;
                        }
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
                        float2 o = Hash22(n + g) * 0.78 + 0.11;
                        float2 r = g + o - f;
                        if (dot(mr - r, mr - r) > 0.0001)
                            md = min(md, dot(0.5 * (mr + r), normalize(r - mr)));
                    }
                }
                return md;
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
                float t = _IntensityParams.z;
                float crimsonInt = _IntensityParams.x;
                float cyanInt = _IntensityParams.y;
                float mystic = _IntensityParams.w;

                // Soft feathered alpha edge so outer floor melts into the Blood Moon & mist with zero hard horizon cut.
                float alphaFade = 1.0 - smoothstep(9.5, 25.5, dist);
                alphaFade *= alphaFade;
                if (alphaFade <= 0.002)
                    discard;

                // Calm wet obsidian mirror water ripple normal
                float n1 = Fbm(p * 0.38 + float2(t * 0.035, -t * 0.05));
                float n2 = Fbm(p * 1.45 + float2(-t * 0.06, t * 0.04));
                float rippleX = (n1 - 0.5) * 0.11 + (n2 - 0.5) * 0.05;
                float rippleZ = (Fbm(p * 0.42 + float2(4.2, -t * 0.045)) - 0.5) * 0.11;
                float3 N = normalize(float3(rippleX, 1.0, rippleZ));

                float3 viewDir = normalize(_WorldSpaceCameraPos.xyz - IN.posWS);
                float ndotv = saturate(dot(N, viewDir));
                float fresnel = pow(1.0 - ndotv, 3.0);

                // Deep wet volcanic glass / obsidian mirror base (~90% ink black reflecting the crimson Moon trail)
                float3 col = float3(0.007, 0.006, 0.014) + float3(0.010, 0.006, 0.016) * n1;
                col += _MoonColor.rgb * (0.024 * fresnel);

                // Shimmering Blood-Moon reflection path dynamically aligned with the compositional Moon position
                float3 moonDir = normalize(_MoonPosWS.xyz - IN.posWS);
                float3 reflDir = reflect(-viewDir, N);
                float moonSpec = pow(saturate(dot(reflDir, moonDir)), 78.0);
                float moonBroad = pow(saturate(dot(reflDir, moonDir)), 18.0);
                float shimmer = 0.65 + 0.35 * sin(dot(p, normalize(moonDir.xz + 1e-4)) * 4.4 - t * 2.2 + n2 * 5.2);
                float horizonSoft = smoothstep(0.03, 0.18, ndotv);
                col += _MoonColor.rgb * ((moonSpec * 0.88 * shimmer + moonBroad * 0.11) * horizonSoft);

                // Subtle thin ritual duel circle around the arena center
                float ring1 = exp(-abs(dist - 3.6) * 32.0) * horizonSoft;
                col += lerp(_CrimsonColor.rgb, _CyanColor.rgb, mystic * 0.55) * (ring1 * 0.22 * crimsonInt);

                // Surgical, sparse Tsukihime Death Lines (large obsidian plates, selective fracture clusters — never uniform honeycomb!)
                float2 warpVec = float2(
                    Fbm(p * 0.28 + float2(3.1, -2.7)) - 0.5,
                    Fbm(p * 0.28 + float2(-5.4, 4.9)) - 0.5
                ) * 1.65;
                float e1 = VoronoiEdge(p * 0.135 + warpVec);
                float e2 = VoronoiEdge(p * 0.27 - warpVec * 0.78 + float2(7.3, -4.1));

                float fw1 = max(fwidth(e1), 0.0022);
                float fw2 = max(fwidth(e2), 0.0022);

                float cluster1 = smoothstep(0.42, 0.76, Fbm(p * 0.16 + float2(1.4, -0.8)));
                float cluster2 = smoothstep(0.46, 0.80, Fbm(p * 0.22 + float2(-2.9, 3.3)));

                float aaFade1 = saturate(0.042 / max(fw1, 0.011));
                float aaFade2 = saturate(0.038 / max(fw2, 0.011));

                float crackSharp1 = (1.0 - smoothstep(0.001, 0.0055 + fw1 * 1.5, e1)) * aaFade1;
                float crackHalo1  = (1.0 - smoothstep(0.005, 0.032 + fw1 * 2.0, e1)) * 0.18;
                float pulseWave1  = 0.66 + 0.34 * sin(dist * 0.80 - t * 2.8 + n1 * 3.2);

                float crackSharp2 = (1.0 - smoothstep(0.001, 0.0048 + fw2 * 1.5, e2)) * aaFade2;
                float crackHalo2  = (1.0 - smoothstep(0.004, 0.026 + fw2 * 1.9, e2)) * 0.16;
                float pulseWave2  = 0.62 + 0.38 * sin(dist * 1.20 - t * 4.0 + 1.8);

                float centerMask = (1.0 - smoothstep(7.5, 18.5, dist)) * smoothstep(0.05, 0.22, ndotv);
                float baseVeinScale = lerp(0.58, 1.05, mystic);
                float3 redCrack = (_CrimsonColor.rgb * 1.15 + float3(0.48, 0.14, 0.20) * crackSharp1)
                    * ((crackSharp1 * 0.92 + crackHalo1) * crimsonInt * baseVeinScale * pulseWave1 * centerMask * (0.12 + 0.88 * cluster1));
                float3 cyanCrack = (_CyanColor.rgb * 1.18 + float3(0.40, 0.68, 0.80) * crackSharp2)
                    * ((crackSharp2 * 0.90 + crackHalo2) * cyanInt * lerp(0.55, 1.20, mystic) * pulseWave2 * centerMask * (0.10 + 0.90 * cluster2));

                col += redCrack + cyanCrack;

                // Grounded fighter contact shadows & crisp colored mirror aura pools under boots
                float dA = length(p - _FighterA.xy);
                float dB = length(p - _FighterB.xy);
                float shadowA = 1.0 - _FighterA.w * 0.88 * exp(-dA * dA * 4.4);
                float shadowB = 1.0 - _FighterB.w * 0.88 * exp(-dB * dB * 4.4);
                col *= shadowA * shadowB;

                float poolA = exp(-dA * 1.45) * _FighterA.z;
                float poolB = exp(-dB * 1.45) * _FighterB.z;
                col += _FighterACol.rgb * (poolA * 0.20);
                col += _FighterBCol.rgb * (poolB * 0.22);

                // Expanding impact shockwave ring lighting up hidden obsidian Death Lines across the floor!
                float impAge = _ImpactData.z;
                float impStr = _ImpactData.w;
                if (impStr > 0.001 && impAge >= 0.0 && impAge < 1.05)
                {
                    float impDist = length(p - _ImpactData.xy);
                    float waveR = impAge * 20.0;
                    float band = exp(-abs(impDist - waveR) * 3.8);
                    float sharpLead = exp(-abs(impDist - waveR) * 20.0);
                    float lifeFade = (1.0 - smoothstep(0.14, 0.92, impAge));
                    float fractureBoost = (1.0 - smoothstep(0.003, 0.032 + fw1 * 2.0, e1)) * band * 3.1 * aaFade1;
                    col += (_ImpactColor.rgb * (band * 0.44 + fractureBoost) + float3(1.0, 0.96, 0.98) * sharpLead * 0.82)
                        * (impStr * lifeFade * horizonSoft);
                }

                return half4(col, alphaFade);
            }
            ENDHLSL
        }
    }
}
