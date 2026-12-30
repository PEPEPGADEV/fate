Shader "Fbt/Map/FuyukiRoad"
{
    Properties
    {
        _Kind ("Kind (0=Asphalt, 1=Marking)", Float) = 0
        _Noise ("Noise", 2D) = "gray" {}
        _AsphaltColor ("Asphalt Color", Color) = (0.4, 0.4, 0.41, 1)
        _MarkingColor ("Marking Color", Color) = (0.86, 0.86, 0.82, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "FbtMapCommon.hlsl"

            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);

            CBUFFER_START(UnityPerMaterial)
                float _Kind;
                half4 _AsphaltColor;
                half4 _MarkingColor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 worldXZ : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                FbtApplyDelusionGroundWarp(o.positionWS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.worldXZ = UnityPosToFuyukiXZ(o.positionWS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float NoiseLayer(float2 p, float scale, float angle)
            {
                float2 turned = float2(p.x * cos(angle) - p.y * sin(angle), p.x * sin(angle) + p.y * cos(angle));
                return SAMPLE_TEXTURE2D(_Noise, sampler_Noise, turned * scale).r;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float mad = _FbtMadnessParams.x;
                float2 roadP = i.worldXZ;
                if (mad > 0.22)
                {
                    // Subtle non-Euclidean street surface ripple as Fuyuki slips into distorted night.
                    float tW = FbtMapTime();
                    float warpAmt = smoothstep(0.22, 0.92, mad) * 0.34;
                    roadP += float2(
                        sin(roadP.y * 0.26 + tW * 0.55),
                        cos(roadP.x * 0.24 - tW * 0.48)) * warpAmt;
                }
                float patches = NoiseLayer(roadP, 0.011, 0.3) * 0.6 + NoiseLayer(roadP, 0.037, 1.1) * 0.4;
                float grain = NoiseLayer(roadP, 0.9, 0.7) * 0.6 + NoiseLayer(roadP, 2.3, 2.0) * 0.4;
                half3 albedo;
                half3 roadEmission = half3(0.0h, 0.0h, 0.0h);
                float winter = _FbtWinterAmount;
                if (_Kind > 0.5)
                {
                    float wear = smoothstep(0.3, 0.6, NoiseLayer(roadP, 0.19, 1.7) * 0.7 + grain * 0.3);
                    albedo = lerp(_AsphaltColor.rgb * 1.3h, _MarkingColor.rgb, (half)(0.55 + 0.45 * wear)) * (half)(0.92 + 0.08 * grain);
                    if (winter > 0.001)
                    {
                        // Slightly frosted crosswalk & road markings with light blown snow dusting.
                        half3 coldMark = albedo * half3(0.88h, 0.93h, 1.02h);
                        float snowDust = smoothstep(0.46, 0.80, patches * 0.7 + grain * 0.3);
                        albedo = lerp(albedo, lerp(coldMark, half3(0.56h, 0.64h, 0.76h), (half)(snowDust * 0.50)), (half)winter);
                    }
                    if (mad > 0.26)
                    {
                        // Selective dried-rust / coagulated-blood streaks across worn nocturnal crosswalks (never solid neon-red zebras).
                        float rustBand = smoothstep(0.56, 0.84, patches * 0.72 + wear * 0.35);
                        float markAmt = smoothstep(0.26, 0.86, mad);
                        albedo = lerp(albedo, half3(0.30h, 0.045h, 0.062h), (half)(rustBand * markAmt * 0.72));
                        roadEmission = half3(0.14h, 0.008h, 0.018h) * (half)(rustBand * smoothstep(0.55, 0.96, mad));
                    }
                }
                else
                {
                    albedo = _AsphaltColor.rgb * (half)(0.86 + 0.22 * patches) * (half)(0.9 + 0.2 * grain);
                    if (winter > 0.001)
                    {
                        // Dark damp winter charcoal-slate asphalt (crisp combat readability!) with wind-swept powdery snow patches & subtle ice glaze.
                        half3 winterAsphalt = albedo * half3(0.78h, 0.84h, 0.96h);
                        float driftNoise = NoiseLayer(roadP, 0.045, 0.85) * 0.65 + NoiseLayer(roadP, 0.14, 2.1) * 0.35;
                        float snowDrift = smoothstep(0.52, 0.82, driftNoise * 0.72 + patches * 0.28);
                        half3 roadSnow = lerp(half3(0.40h, 0.49h, 0.62h), half3(0.58h, 0.66h, 0.77h), (half)(0.35 + 0.65 * grain));
                        albedo = lerp(albedo, lerp(winterAsphalt, roadSnow, (half)(snowDrift * 0.62)), (half)winter);
                        // Subtle icy wet-road grazing reflection (kept very gentle so hero abilities pop cleanly).
                        float3 viewDirW = normalize(_WorldSpaceCameraPos - i.positionWS);
                        float fresW = pow(1.0 - saturate(dot(normalize(i.normalWS), viewDirW)), 4.0);
                        float icePatch = smoothstep(0.55, 0.82, patches) * (1.0 - snowDrift * 0.7);
                        roadEmission += half3(0.05h, 0.075h, 0.11h) * (half)(icePatch * fresW * winter * 0.32);
                    }
                    if (mad > 0.14)
                    {
                        // Wet midnight obsidian asphalt with rain-slick moonlight & distant crimson/cyan puddle sheen.
                        float wetAmt = smoothstep(0.14, 0.80, mad);
                        float highMad = smoothstep(0.45, 0.95, mad);
                        float puddle = smoothstep(0.44, 0.74, patches);
                        albedo *= (half)lerp(1.0, lerp(0.84, 0.66, puddle), wetAmt);
                        float3 viewDir = normalize(_WorldSpaceCameraPos - i.positionWS);
                        float fres = pow(1.0 - saturate(dot(normalize(i.normalWS), viewDir)), 3.2);
                        float glint = (0.35 + 0.65 * grain) * puddle * (0.28 + 0.72 * fres);
                        half3 sheenCol = lerp(half3(0.075h, 0.125h, 0.24h), half3(0.15h, 0.040h, 0.105h), (half)(highMad * smoothstep(0.45, 0.85, sin(roadP.x * 0.18 - roadP.y * 0.15) * 0.5 + 0.5)));
                        roadEmission += sheenCol * (half)(glint * wetAmt * 0.70);
                    }
                }
                return FbtLitMatte(i.positionWS, i.normalWS, i.positionCS, albedo, roadEmission, i.fogFactor);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma vertex DepthNormVert
            #pragma fragment DepthNormFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Kind;
                half4 _AsphaltColor;
                half4 _MarkingColor;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings DepthNormVert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 DepthNormFrag(Varyings i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0.0h); }
            ENDHLSL
        }
    }
}
