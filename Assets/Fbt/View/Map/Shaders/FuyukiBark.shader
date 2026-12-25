Shader "Fbt/Map/FuyukiBark"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.2, 0.15, 0.13, 1)
        _NoiseFine ("Noise Fine", 2D) = "gray" {}
        _Sway ("Sway", Float) = 0.022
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
            #pragma multi_compile_local _ _BAKED_CHUNK
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "FbtMapCommon.hlsl"

            TEXTURE2D(_NoiseFine); SAMPLER(sampler_NoiseFine);

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Sway;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                #if defined(_BAKED_CHUNK)
                float4 treeOrigin : TEXCOORD3;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 localFuyuki : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float mad = _FbtMadnessParams.x;
                float swayScale = lerp(1.0, 0.12, smoothstep(0.18, 0.72, mad));
                float gnarl = smoothstep(0.24, 0.92, mad);
                float tB = FbtMapTime();
                #if defined(_BAKED_CHUNK)
                float3 originWS = TransformObjectToWorld(v.treeOrigin.xyz);
                float treeScale = max(v.treeOrigin.w, 0.001);
                float3 relOS = (v.positionOS.xyz - v.treeOrigin.xyz) / treeScale;
                float2 originXZ = UnityPosToFuyukiXZ(originWS);
                float phase = tB * 1.1 + originXZ.x * 0.31 + originXZ.y * 0.23;
                float lift = max(relOS.y * UNITY_TO_FUYUKI, 0.0);
                float3 swayedOS = v.positionOS.xyz;
                swayedOS.x += (sin(phase) * _Sway * lift * swayScale) / UNITY_TO_FUYUKI * treeScale;
                swayedOS.z -= (cos(phase * 0.8) * _Sway * 0.6 * lift * swayScale) / UNITY_TO_FUYUKI * treeScale;
                if (gnarl > 0.001 && lift > 0.35)
                {
                    float gH = smoothstep(0.35, 3.8, lift) * gnarl;
                    float gAng = originXZ.x * 0.19 - originXZ.y * 0.17 + lift * 0.65 + sin(tB * 0.55 + originXZ.x * 0.13) * 0.4;
                    swayedOS.x += (sin(gAng) * 0.58 * gH) / UNITY_TO_FUYUKI * treeScale;
                    swayedOS.z += (cos(gAng * 1.15) * 0.58 * gH) / UNITY_TO_FUYUKI * treeScale;
                }
                o.localFuyuki = float3(relOS.x, relOS.y, -relOS.z) * UNITY_TO_FUYUKI;
                #else
                float3 originWS = float3(UNITY_MATRIX_M[0].w, UNITY_MATRIX_M[1].w, UNITY_MATRIX_M[2].w);
                float2 originXZ = UnityPosToFuyukiXZ(originWS);
                float phase = tB * 1.1 + originXZ.x * 0.31 + originXZ.y * 0.23;
                float lift = max(v.positionOS.y * UNITY_TO_FUYUKI, 0.0);
                float3 swayedOS = v.positionOS.xyz;
                swayedOS.x += (sin(phase) * _Sway * lift * swayScale) / UNITY_TO_FUYUKI;
                swayedOS.z -= (cos(phase * 0.8) * _Sway * 0.6 * lift * swayScale) / UNITY_TO_FUYUKI;
                if (gnarl > 0.001 && lift > 0.35)
                {
                    float gH = smoothstep(0.35, 3.8, lift) * gnarl;
                    float gAng = originXZ.x * 0.19 - originXZ.y * 0.17 + lift * 0.65 + sin(tB * 0.55 + originXZ.x * 0.13) * 0.4;
                    swayedOS.x += (sin(gAng) * 0.58 * gH) / UNITY_TO_FUYUKI;
                    swayedOS.z += (cos(gAng * 1.15) * 0.58 * gH) / UNITY_TO_FUYUKI;
                }
                o.localFuyuki = float3(v.positionOS.x, v.positionOS.y, -v.positionOS.z) * UNITY_TO_FUYUKI;
                #endif
                o.positionWS = TransformObjectToWorld(swayedOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float streak = SAMPLE_TEXTURE2D(_NoiseFine, sampler_NoiseFine, float2(atan2(i.localFuyuki.z, i.localFuyuki.x) * 0.9 + i.localFuyuki.x, i.localFuyuki.y * 0.12)).r;
                half3 albedo = _Tint.rgb * (half)lerp(0.7, 1.25, smoothstep(0.3, 0.7, streak));
                half3 barkEm = half3(0.0h, 0.0h, 0.0h);
                float winter = _FbtWinterAmount;
                if (winter > 0.001)
                {
                    float3 nW = normalize(i.normalWS);
                    half3 coldBark = albedo * half3(0.66h, 0.72h, 0.84h);
                    float rime = smoothstep(0.22, 0.68, nW.y + (streak - 0.5) * 0.35);
                    float windSide = smoothstep(0.35, 0.85, dot(nW.xz, float2(-0.7, 0.7)) * 0.5 + 0.5) * smoothstep(0.45, 0.80, streak) * 0.45;
                    half3 snowBark = half3(0.58h, 0.67h, 0.79h);
                    albedo = lerp(albedo, lerp(coldBark, snowBark, (half)saturate(rime * 0.85 + windSide)), (half)winter);
                }
                float mad = _FbtMadnessParams.x;
                if (mad > 0.22)
                {
                    float charAmt = smoothstep(0.22, 0.86, mad);
                    albedo = lerp(albedo, half3(0.032h, 0.028h, 0.045h), (half)(charAmt * 0.82));
                    float vein = smoothstep(0.76, 0.93, streak) * smoothstep(0.48, 0.94, mad);
                    barkEm = half3(0.32h, 0.010h, 0.028h) * (half)(vein * 0.55);
                }
                return FbtLitMatte(i.positionWS, i.normalWS, i.positionCS, albedo, barkEm, i.fogFactor);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_local _ _BAKED_CHUNK
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            static const float UNITY_TO_FUYUKI = 2.54;
            float _FbtMapTime;
            float _FbtMapTimeActive;
            float FbtMapTime() { return _FbtMapTimeActive > 0.5 ? _FbtMapTime : _Time.y; }
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Sway;
            CBUFFER_END
            float3 _LightDirection;
            float3 _LightPosition;
            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                #if defined(_BAKED_CHUNK)
                float4 treeOrigin : TEXCOORD3;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings ShadowVert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                #if defined(_BAKED_CHUNK)
                float3 originWS = TransformObjectToWorld(v.treeOrigin.xyz);
                float treeScale = max(v.treeOrigin.w, 0.001);
                float3 relOS = (v.positionOS.xyz - v.treeOrigin.xyz) / treeScale;
                float2 originXZ = float2(originWS.x, -originWS.z) * UNITY_TO_FUYUKI;
                float phase = FbtMapTime() * 1.1 + originXZ.x * 0.31 + originXZ.y * 0.23;
                float lift = max(relOS.y * UNITY_TO_FUYUKI, 0.0);
                float3 p = v.positionOS.xyz;
                p.x += (sin(phase) * _Sway * lift) / UNITY_TO_FUYUKI * treeScale;
                p.z -= (cos(phase * 0.8) * _Sway * 0.6 * lift) / UNITY_TO_FUYUKI * treeScale;
                #else
                float3 originWS = float3(UNITY_MATRIX_M[0].w, UNITY_MATRIX_M[1].w, UNITY_MATRIX_M[2].w);
                float2 originXZ = float2(originWS.x, -originWS.z) * UNITY_TO_FUYUKI;
                float phase = FbtMapTime() * 1.1 + originXZ.x * 0.31 + originXZ.y * 0.23;
                float lift = max(v.positionOS.y * UNITY_TO_FUYUKI, 0.0);
                float3 p = v.positionOS.xyz;
                p.x += (sin(phase) * _Sway * lift) / UNITY_TO_FUYUKI;
                p.z -= (cos(phase * 0.8) * _Sway * 0.6 * lift) / UNITY_TO_FUYUKI;
                #endif
                float3 posWS = TransformObjectToWorld(p);
                float3 nrmWS = TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 dir = normalize(_LightPosition - posWS);
                #else
                    float3 dir = _LightDirection;
                #endif
                o.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, nrmWS, dir));
                return o;
            }
            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
