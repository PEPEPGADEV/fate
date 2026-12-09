Shader "Fbt/BillyBullet"
{
    Properties
    {
        _Intensity ("Emission Intensity", Range(0.0, 4.0)) = 1.0
        _Phase ("Monotonic Phase", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry+10"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "BillyBulletForward"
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
                float _Intensity;
                float _Phase;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 uv0 : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 uv0 : TEXCOORD0;
                float4 color : COLOR;
                float fogFactor : TEXCOORD3;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.posWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv0 = IN.uv0;
                OUT.color = IN.color;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float axialU = saturate(IN.uv0.x);
                float radialV = IN.uv0.y;
                float zone = IN.uv0.z;
                float isHeavy = saturate(IN.uv0.w);

                float empMix = saturate(IN.color.r);
                float thunderMix = saturate(IN.color.g);
                float heatScale = max(0.35, IN.color.b);
                float slowGlow = saturate(IN.color.a);
                float night = saturate(_MapNightShare);

                float3 n = normalize(IN.normalWS);
                float3 viewDir = normalize(_WorldSpaceCameraPos - IN.posWS);
                float ndotv = saturate(dot(n, viewDir));

                // Material zones:
                // zone ~ 0.0 -> recessed incandescent tracer cup at the bullet tail
                // zone ~ 0.5 -> machined crimp cannelure groove around the body
                // zone ~ 1.0 -> metallic jacket (brass body + copper/molten/arc-cyan ogive nose)
                float baseCupMask = smoothstep(0.32, 0.08, zone);
                float cannelureMask = saturate(1.0 - abs(zone - 0.5) * 4.2);
                float jacketMask = saturate(1.0 - baseCupMask - cannelureMask);

                // Six helical barrel-engraved rifling bands rotating physically with the spinning mesh
                float rifleWave = sin(radialV * 6.2831853 * 6.0 + axialU * 7.5);
                float riflingLand = smoothstep(0.35, 0.92, rifleWave * 0.5 + 0.5) * smoothstep(0.14, 0.34, axialU) * smoothstep(0.92, 0.62, axialU);
                float knurl = 0.72 + 0.28 * sin(radialV * 6.2831853 * 18.0);
                float noseMask = smoothstep(0.42, 0.86, axialU);
                float heavyBand = isHeavy * smoothstep(0.06, 0.0, abs(axialU - 0.54));

                // Base metallic albedo palettes
                // Normal: warm Western .45 Colt polished brass body + copper ogive jacket + dark gunmetal cannelure
                float3 normBody = float3(0.92, 0.68, 0.22);
                float3 normNose = float3(0.84, 0.44, 0.15);
                float3 normMetal = lerp(normBody, normNose, noseMask);
                normMetal = lerp(normMetal, float3(1.00, 0.86, 0.48), riflingLand * 0.30);

                // Empowered (D): deep blued-gunmetal body heated to scorching crimson-orange toward the ogive nose
                float3 empBody = float3(0.14, 0.09, 0.10);
                float3 empNose = float3(0.92, 0.30, 0.06);
                float3 empMetal = lerp(empBody, empNose, pow(noseMask, 1.15));
                empMetal = lerp(empMetal, float3(0.72, 0.20, 0.05), riflingLand * 0.42);

                // Thunderer (T/G): dark storm-titanium & polished silver jacket with ionized cobalt rifling
                float3 thunBody = float3(0.24, 0.34, 0.48);
                float3 thunNose = float3(0.58, 0.78, 0.96);
                float3 thunMetal = lerp(thunBody, thunNose, noseMask);
                thunMetal = lerp(thunMetal, float3(0.18, 0.68, 0.98), riflingLand * 0.55);

                float3 metalAlbedo = lerp(lerp(normMetal, empMetal, empMix), thunMetal, thunderMix);
                metalAlbedo = lerp(metalAlbedo, metalAlbedo * 0.32, heavyBand * 0.78);

                float3 grooveAlbedo = lerp(
                    lerp(float3(0.10, 0.07, 0.04), float3(0.20, 0.05, 0.02), empMix),
                    float3(0.04, 0.14, 0.28),
                    thunderMix) * knurl;

                float3 albedo = metalAlbedo * jacketMask + grooveAlbedo * cannelureMask + float3(0.14, 0.11, 0.09) * baseCupMask;

                // Crisp URP metallic lighting (sun + sky top-ridge specular for instant MOBA top-down legibility)
                Light mainLight = GetMainLight();
                float3 lightDir = normalize(mainLight.direction);
                float ndotl = dot(n, lightDir);
                float wrappedDiff = saturate(ndotl * 0.58 + 0.42);
                float3 ambient = max(SampleSH(n), float3(0.22, 0.24, 0.28));

                float3 halfSun = normalize(lightDir + viewDir);
                float specSun = pow(saturate(dot(n, halfSun)), 42.0);
                float3 halfSky = normalize(normalize(float3(0.12, 1.0, -0.18)) + viewDir);
                float specSky = pow(saturate(dot(n, halfSky)), 20.0);

                float3 specTint = lerp(
                    lerp(float3(1.00, 0.88, 0.58), float3(1.00, 0.54, 0.22), empMix),
                    float3(0.68, 0.90, 1.00),
                    thunderMix);

                float3 litMetal = albedo * (mainLight.color * wrappedDiff * 0.95 + ambient * 0.68)
                    + specTint * (specSun * 1.35 * mainLight.color + specSky * lerp(0.72, 0.45, night)) * (jacketMask + cannelureMask * 0.22);

                // Incandescent emission: glowing rear tracer cup, hot nose / rifling glow, and subtle bullet-time read boost
                float3 normGlow = float3(2.20, 1.30, 0.28);
                float3 empGlow  = float3(2.85, 0.72, 0.08);
                float3 thunGlow = float3(0.16, 1.15, 2.55);
                float3 energyCol = lerp(lerp(normGlow, empGlow, empMix), thunGlow, thunderMix);

                float3 tipHot = lerp(
                    lerp(float3(1.40, 0.92, 0.28), float3(2.65, 1.15, 0.24), empMix),
                    float3(0.75, 1.85, 2.95),
                    thunderMix);

                float pulse = 0.94 + 0.06 * sin(_Phase * 18.0 + axialU * 6.0);
                float tipHeat = pow(smoothstep(0.66, 1.0, axialU), 1.9)
                    * lerp(0.10 + 0.16 * slowGlow, 0.78, saturate(empMix * 0.92 + thunderMix * 0.72));
                float grooveGlow = cannelureMask * lerp(0.04 + 0.16 * slowGlow, 0.72, saturate(empMix * 0.95 + thunderMix * 0.85)) * knurl;
                float rifleGlow = riflingLand * lerp(0.03 + 0.10 * slowGlow, 0.36, saturate(empMix * 0.82 + thunderMix * 0.78));
                float baseGlow = baseCupMask * (1.05 + 0.28 * slowGlow);

                float3 emission = (energyCol * (baseGlow + grooveGlow * 0.78 + rifleGlow * 0.48) + tipHot * tipHeat)
                    * (_Intensity * min(heatScale, 1.25) * pulse * lerp(0.88, 0.76, night));

                // High-contrast silhouette readability:
                // Daytime: razor-crisp dark gunmetal/bronze outer contour so bright brass/gold/silver pops over sunlit concrete.
                // Nighttime & Slow-Motion: luminous metallic Fresnel edge rim so the bullet never disappears in shadow or slow-mo.
                float fresnel = pow(1.0 - ndotv, 2.4);
                float dayInkMask = smoothstep(0.48, 0.86, 1.0 - ndotv) * (1.0 - baseCupMask * 0.85);
                float dayInkStrength = lerp(0.80, 0.14, night) * (1.0 - 0.15 * saturate(empMix + thunderMix));
                float3 contourCol = lerp(float3(0.08, 0.055, 0.035), float3(0.04, 0.08, 0.16), thunderMix);

                float3 rgb = litMetal + emission;
                rgb = lerp(rgb, contourCol, dayInkMask * dayInkStrength);

                float rimBoost = lerp(0.10, 0.52, night) + slowGlow * 0.42;
                rgb += energyCol * (fresnel * rimBoost * 0.48 * (1.0 - dayInkMask * dayInkStrength * 0.65));

                rgb = MixFog(rgb, IN.fogFactor);
                return half4(rgb, 1.0);
            }
            ENDHLSL
        }
    }
}
