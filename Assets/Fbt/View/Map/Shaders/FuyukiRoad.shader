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
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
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
                float patches = NoiseLayer(i.worldXZ, 0.011, 0.3) * 0.6 + NoiseLayer(i.worldXZ, 0.037, 1.1) * 0.4;
                float grain = NoiseLayer(i.worldXZ, 0.9, 0.7) * 0.6 + NoiseLayer(i.worldXZ, 2.3, 2.0) * 0.4;
                half3 albedo;
                if (_Kind > 0.5)
                {
                    float wear = smoothstep(0.3, 0.6, NoiseLayer(i.worldXZ, 0.19, 1.7) * 0.7 + grain * 0.3);
                    albedo = lerp(_AsphaltColor.rgb * 1.3h, _MarkingColor.rgb, (half)(0.55 + 0.45 * wear)) * (half)(0.92 + 0.08 * grain);
                }
                else
                {
                    albedo = _AsphaltColor.rgb * (half)(0.86 + 0.22 * patches) * (half)(0.9 + 0.2 * grain);
                }
                return FbtLitPBR(i.positionCS, i.positionWS, i.normalWS, albedo, 0.0h, 0.05h, half3(0.0h, 0.0h, 0.0h), 1.0h, i.fogFactor);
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
