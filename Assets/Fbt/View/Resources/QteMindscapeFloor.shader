Shader "Fbt/QteMindscapeFloor"
{
    Properties
    {
        _CrimsonColor ("Crimson Color", Color) = (1.0, 0.08, 0.22, 1.0)
        _CyanColor ("Cyan Color", Color) = (0.16, 0.86, 1.0, 1.0)
        _MoonColor ("Moon Reflection Color", Color) = (1.0, 0.14, 0.24, 1.0)
        _IntensityParams ("x=Crimson, y=Cyan, z=Time, w=MysticFlare", Vector) = (1.2, 0.35, 0.0, 0.0)
        _StageOrigin ("Stage Origin WS", Vector) = (0, -260, -440, 0)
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
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "QteMindscapeFloor"
            ZWrite On
            ZTest LEqual
            Cull Off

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

                // Seamless fade to pure void black before outer disc rim (zero hard horizon line).
                float edgeFade = 1.0 - smoothstep(10.5, 29.5, dist);
                edgeFade *= edgeFade;
                if (edgeFade <= 0.0005)
                    return half4(0.0, 0.0, 0.0, 1.0);

                // Dark wet volcanic glass / obsidian ripple normal
                float n1 = Fbm(p * 0.42 + float2(t * 0.04, -t * 0.06));
                float n2 = Fbm(p * 1.65 + float2(-t * 0.08, t * 0.05));
                float rippleX = (n1 - 0.5) * 0.14 + (n2 - 0.5) * 0.08;
                float rippleZ = (Fbm(p * 0.48 + float2(4.2, -t * 0.05)) - 0.5) * 0.14;
                float3 N = normalize(float3(rippleX, 1.0, rippleZ));

                float3 viewDir = normalize(_WorldSpaceCameraPos.xyz - IN.posWS);
                float ndotv = saturate(dot(N, viewDir));
                float fresnel = pow(1.0 - ndotv, 3.2);

                // Dark wet volcanic glass / obsidian mirror base with rich low-key sheen
                float3 col = float3(0.008, 0.006, 0.014) + float3(0.014, 0.007, 0.018) * n1;
                col += _MoonColor.rgb * (0.040 * fresnel);

                // Shimmering Blood-Moon reflection path along +Z (wet dark obsidian mirror water reflection)
                float3 moonDir = normalize((_StageOrigin.xyz + float3(0.0, 14.5, 62.0)) - IN.posWS);
                float3 reflDir = reflect(-viewDir, N);
                float moonSpec = pow(saturate(dot(reflDir, moonDir)), 72.0);
                float moonBroad = pow(saturate(dot(reflDir, moonDir)), 18.0);
                float shimmer = 0.62 + 0.38 * sin(p.y * 4.6 - t * 2.4 + n2 * 6.5);
                col += _MoonColor.rgb * (moonSpec * 0.92 * shimmer + moonBroad * 0.11);

                // Subtle thin obsidian ritual rings around the duel circle
                float ring1 = exp(-abs(dist - 3.6) * 26.0);
                float ring2 = exp(-abs(dist - 8.2) * 18.0);
                float rings = ring1 * 0.42 + ring2 * 0.22;
                col += lerp(_CrimsonColor.rgb, _CyanColor.rgb, mystic * 0.45) * (rings * 0.32 * crimsonInt);

                // Organic domain-warped razor-thin Mystic Eyes Death Lines (keeps ~85% mirror black!)
                float2 warpVec = float2(
                    Fbm(p * 0.36 + float2(3.1, -2.7)) - 0.5,
                    Fbm(p * 0.36 + float2(-5.4, 4.9)) - 0.5
                ) * 1.55;
                float e1 = VoronoiEdge(p * 0.22 + warpVec);
                float e2 = VoronoiEdge(p * 0.44 - warpVec * 0.85 + float2(7.3, -4.1));

                // Spatial vein clusters so cracks feel surgical & hand-drawn instead of uniform honeycomb
                float cluster1 = smoothstep(0.26, 0.68, Fbm(p * 0.18 + float2(1.4, -0.8)));
                float cluster2 = smoothstep(0.32, 0.72, Fbm(p * 0.26 + float2(-2.9, 3.3)));

                float crackSharp1 = 1.0 - smoothstep(0.002, 0.015, e1);
                float crackHalo1  = (1.0 - smoothstep(0.008, 0.055, e1)) * 0.22;
                float pulseWave1  = 0.60 + 0.40 * sin(dist * 0.85 - t * 3.0 + n1 * 4.0);

                float crackSharp2 = 1.0 - smoothstep(0.002, 0.012, e2);
                float crackHalo2  = (1.0 - smoothstep(0.006, 0.042, e2)) * 0.18;
                float pulseWave2  = 0.55 + 0.45 * sin(dist * 1.35 - t * 4.4 + 1.8);

                float centerMask = 1.0 - smoothstep(8.5, 20.5, dist);
                float3 redCrack = (_CrimsonColor.rgb * 1.15 + float3(0.45, 0.12, 0.18) * crackSharp1)
                    * ((crackSharp1 * 0.95 + crackHalo1) * crimsonInt * pulseWave1 * centerMask * (0.28 + 0.72 * cluster1));
                float3 cyanCrack = (_CyanColor.rgb * 1.10 + float3(0.35, 0.55, 0.65) * crackSharp2)
                    * ((crackSharp2 * 0.85 + crackHalo2) * cyanInt * pulseWave2 * centerMask * (0.20 + 0.80 * cluster2));

                col += redCrack + cyanCrack;

                // Grounded fighter pools + crisp contact shadows directly under boots
                float dA = length(p - _FighterA.xy);
                float dB = length(p - _FighterB.xy);
                float shadowA = 1.0 - _FighterA.w * 0.88 * exp(-dA * dA * 3.6);
                float shadowB = 1.0 - _FighterB.w * 0.88 * exp(-dB * dB * 3.6);
                col *= shadowA * shadowB;

                float poolA = exp(-dA * 1.25) * _FighterA.z;
                float poolB = exp(-dB * 1.25) * _FighterB.z;
                col += _FighterACol.rgb * (poolA * 0.18);
                col += _FighterBCol.rgb * (poolB * 0.22);

                // Live expanding impact shockwave ring across the obsidian mirror
                float impAge = _ImpactData.z;
                float impStr = _ImpactData.w;
                if (impStr > 0.001 && impAge >= 0.0 && impAge < 1.1)
                {
                    float impDist = length(p - _ImpactData.xy);
                    float waveR = impAge * 21.0;
                    float band = exp(-abs(impDist - waveR) * 3.4);
                    float sharpLead = exp(-abs(impDist - waveR) * 18.0);
                    float lifeFade = (1.0 - smoothstep(0.15, 0.95, impAge));
                    float fractureBoost = (1.0 - smoothstep(0.004, 0.040, e1)) * band * 2.4;
                    col += (_ImpactColor.rgb * (band * 0.45 + fractureBoost) + float3(1.0, 0.96, 0.98) * sharpLead * 0.85)
                        * (impStr * lifeFade);
                }

                col *= edgeFade;
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
