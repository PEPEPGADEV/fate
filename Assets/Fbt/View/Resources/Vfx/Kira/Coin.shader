Shader "Fbt/KiraCoin"
{
    Properties
    {
        _BaseColor ("Gold Tint", Color) = (1.0, 0.80, 0.24, 1.0)
        _ChargeColor ("Bomb Charge Rim", Color) = (1.0, 0.28, 0.82, 1.0)
        _Charge ("Armed / Alert Pulse", Range(0.0, 2.0)) = 0.2
        _Flash ("Specular Flash Boost", Range(0.0, 3.0)) = 0.0
        _Phase ("Time Phase", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry+12"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "KiraCoinForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One Zero
            ZWrite On
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float _MapNightShare;

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _ChargeColor;
                float _Charge;
                float _Flash;
                float _Phase;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 uv0 : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 tangentWS : TEXCOORD3;
                float3 bitangentWS : TEXCOORD4;
                float4 uv0 : TEXCOORD0;
                float fogFactor : TEXCOORD5;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.posWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                float3 nWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                OUT.normalWS = nWS;

                float3 refAxis = abs(IN.normalOS.y) > 0.5 ? float3(1.0, 0.0, 0.0) : float3(0.0, 1.0, 0.0);
                float3 tWS = normalize(TransformObjectToWorldDir(refAxis));
                tWS = normalize(tWS - nWS * dot(tWS, nWS));
                OUT.tangentWS = tWS;
                OUT.bitangentWS = cross(nWS, tWS);

                OUT.uv0 = IN.uv0;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            float CoinReliefHeight(float2 p)
            {
                float r = length(p);
                float ang = atan2(p.y, p.x);

                // Inner milled border ring + 24 crisp pearl beads inside the raised rim.
                float ringLine = exp(-pow((r - 0.72) / 0.032, 2.0)) * 0.80;
                float beadAng = frac((ang / 6.2831853 + 0.5) * 24.0) - 0.5;
                float beadD = length(float2((r - 0.84) * 1.15, beadAng * 0.22));
                float beads = smoothstep(0.056, 0.020, beadD) * 0.90;

                // Bold Killer Queen cat-eared skull emblem sculpted in crisp relief.
                float2 s = p / 0.62;
                float ax = abs(s.x);
                float cranium = length(float2(s.x * 1.06, (s.y - 0.04) * 1.12)) - 0.52;
                float earX = ax - 0.34;
                float earY = s.y - 0.44;
                float earTri = max(max(abs(earX) * 1.35 + earY * 0.65 - 0.24, -earY - 0.16), earY - 0.34);
                float jaw = max(ax - (0.28 - max(0.0, -0.34 - s.y) * 0.28), abs(s.y + 0.50) - 0.20);
                float skullD = min(min(cranium, jaw), earTri);

                float skullFill = smoothstep(0.05, -0.04, skullD);
                float eyeY = s.y - (0.04 + (ax - 0.24) * 0.26);
                float eyeD = length(float2((ax - 0.23) * 1.18, eyeY * 1.75)) - 0.15;
                float noseD = max(ax * 1.75 + (s.y + 0.20) * 0.72 - 0.14, -(s.y + 0.27));
                float teeth = (s.y > -0.66 && s.y < -0.40)
                    ? max(smoothstep(0.038, 0.012, abs(ax - 0.085)), smoothstep(0.038, 0.012, abs(ax - 0.205)))
                    : 0.0;
                float cutouts = max(smoothstep(0.02, -0.03, eyeD), max(smoothstep(0.02, -0.02, noseD) * step(s.y, -0.08), teeth));
                float skullRelief = skullFill * (1.0 - cutouts * 0.96);

                return saturate(max(max(ringLine, beads), skullRelief));
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float2 p = IN.uv0.xy;
                float zone = IN.uv0.z;
                float edgeU = IN.uv0.w;
                float night = saturate(_MapNightShare);

                float faceMask = smoothstep(0.35, 0.08, zone);
                float rimMask = saturate(1.0 - abs(zone - 0.5) * 3.4);
                float edgeMask = smoothstep(0.68, 0.92, zone);

                float relief = 0.0;
                float reliefCrevice = 0.0;
                float3 n = normalize(IN.normalWS);
                if (faceMask > 0.01)
                {
                    const float eps = 0.020;
                    relief = CoinReliefHeight(p);
                    float rx = CoinReliefHeight(p + float2(eps, 0.0)) - CoinReliefHeight(p - float2(eps, 0.0));
                    float ry = CoinReliefHeight(p + float2(0.0, eps)) - CoinReliefHeight(p - float2(0.0, eps));
                    reliefCrevice = saturate(length(float2(rx, ry)) * 1.65);
                    n = normalize(n - (IN.tangentWS * rx + IN.bitangentWS * ry) * (2.35 * faceMask));
                }

                // Vertical milled reeding grooves along the coin rim edge.
                float reedWave = sin(edgeU * 6.2831853 * 42.0);
                float reedCos = cos(edgeU * 6.2831853 * 42.0);
                float reeding = 0.5 + 0.5 * reedWave;
                if (edgeMask > 0.01)
                    n = normalize(n + IN.bitangentWS * (reedCos * 0.38 * edgeMask));

                float3 viewDir = normalize(_WorldSpaceCameraPos - IN.posWS);
                float ndotv = saturate(dot(n, viewDir));

                // Rich burnished 24-karat imperial gold palette (deep warm antique field + gleaming polished raised skull & rim!).
                float3 fieldGold  = float3(0.46, 0.25, 0.03) * _BaseColor.rgb;
                float3 raisedGold = float3(1.02, 0.68, 0.09) * _BaseColor.rgb;
                float3 rimGold    = float3(1.10, 0.76, 0.14) * _BaseColor.rgb;
                float3 edgeGold   = lerp(float3(0.30, 0.14, 0.02), float3(1.02, 0.68, 0.11), reeding) * _BaseColor.rgb;

                // Subtle metallic anisotropic radial sheen on recessed coin field + dark antique patina in crevices!
                float ang = atan2(p.y, p.x);
                float radialSheen = 0.84 + 0.16 * sin(ang * 2.0 + _Phase * 2.4);
                float3 faceCol = lerp(fieldGold * radialSheen, raisedGold, relief);
                faceCol *= (1.0 - reliefCrevice * 0.48); // Crisp dark bronze crevice shadow around embossed skull!
                float3 albedo = faceCol * faceMask + rimGold * rimMask + edgeGold * edgeMask;

                // Crisp URP metallic lighting (sun + sky reflection + grazing anisotropic shimmer + sweeping face gleam!).
                Light mainLight = GetMainLight();
                float3 lightDir = normalize(mainLight.direction);
                float ndotl = dot(n, lightDir);
                float diff = saturate(ndotl * 0.62 + 0.38);
                float3 ambient = max(SampleSH(n), float3(0.24, 0.20, 0.14));

                float3 halfSun = normalize(lightDir + viewDir);
                float specSun = pow(saturate(dot(n, halfSun)), 56.0);
                float3 halfSky = normalize(normalize(float3(0.18, 1.0, -0.26)) + viewDir);
                float specSky = pow(saturate(dot(n, halfSky)), 22.0);
                float3 halfRim = normalize(normalize(float3(-0.28, 0.82, 0.50)) + viewDir);
                float specRim = pow(saturate(dot(n, halfRim)), 32.0);

                // Animated diagonal mirror glint sweeping cleanly across the minted gold face!
                float sweepCoord = dot(p, float2(cos(_Phase * 2.8 + 0.6), sin(_Phase * 2.8 + 0.6)));
                float gleamSwipe = exp(-pow((sweepCoord - sin(_Phase * 3.1) * 0.72) / 0.16, 2.0)) * faceMask * (0.35 + 0.65 * relief);

                float specMask = lerp(0.60, 1.48, saturate(relief * faceMask + rimMask + reeding * edgeMask));
                float3 specCol = float3(1.78, 1.38, 0.42);
                float3 lit = albedo * (mainLight.color * diff * 0.94 + ambient * 0.60)
                    + specCol * (specSun * 2.15 * mainLight.color + specSky * lerp(1.02, 0.74, night) + specRim * 0.62 + gleamSwipe * 0.85) * specMask;

                // Pure burnished 24k gold sheen when airborne; bomb charge energy stays STRICTLY on armed skull/edge (zero pink wash!).
                float fresnel = pow(1.0 - ndotv, 2.8);
                float thinEdge = pow(1.0 - ndotv, 4.2);
                float armedAmt = smoothstep(0.45, 0.85, _Charge);
                float alertBoost = saturate(_Charge - 1.0);
                float chargePulse = 0.76 + 0.24 * sin(_Phase * (alertBoost > 0.01 ? 18.0 : 6.5));

                float3 pureGoldGlow = float3(1.58, 1.06, 0.16);
                float3 chargeTint = lerp(_ChargeColor.rgb * 1.25, float3(2.15, 0.24, 0.18), alertBoost);
                float3 rimGlowCol = lerp(pureGoldGlow, chargeTint, saturate(armedAmt * 0.85 + alertBoost));

                float skullGlow = relief * faceMask * (armedAmt * 0.22 + alertBoost * 0.48) * chargePulse;
                float flashGlow = _Flash * (0.28 + 0.72 * pow(ndotv, 1.8));
                float3 emission = pureGoldGlow * (0.12 + flashGlow * 0.68 + rimMask * 0.16 + fresnel * 0.22 * (1.0 - armedAmt))
                    + chargeTint * skullGlow
                    + rimGlowCol * (thinEdge * (0.28 + armedAmt * 0.65 + alertBoost * 0.85 + night * 0.45));

                float3 rgb = lit + emission;

                // Bold dark-bronze anime ink contour in daytime so the 24k gold coin reads like a real jewel on bright pavement!
                float dayInk = smoothstep(0.56, 0.88, 1.0 - ndotv) * lerp(0.84, 0.18, night);
                float3 inkCol = float3(0.14, 0.06, 0.012);
                rgb = lerp(rgb, inkCol, dayInk);

                rgb += rimGlowCol * (thinEdge * (lerp(0.18, 0.82, night) + armedAmt * 0.48));

                rgb = MixFog(rgb, IN.fogFactor);
                return half4(rgb, 1.0);
            }
            ENDHLSL
        }
    }
}
