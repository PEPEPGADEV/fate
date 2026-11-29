Shader "Fbt/Map/TerrainBlend"
{
    Properties
    {
        _Color0 ("Layer 0", 2D) = "white" {}
        _Color1 ("Layer 1", 2D) = "white" {}
        _Color2 ("Layer 2", 2D) = "white" {}
        _Color3 ("Layer 3", 2D) = "white" {}
        _TintMasks ("Tint Masks", 2D) = "white" {}
        [Toggle] _UseTintMasks ("Use Tint Masks", Float) = 0
        _Scales ("Scales", Vector) = (1, 1, 1, 1)
        _Rotations ("Rotations", Vector) = (0, 0, 0, 0)
        _Tint0 ("Tint 0", Color) = (1, 1, 1, 1)
        _Tint1 ("Tint 1", Color) = (1, 1, 1, 1)
        _Tint2 ("Tint 2", Color) = (1, 1, 1, 1)
        _Tint3 ("Tint 3", Color) = (1, 1, 1, 1)
        _TintB0 ("Tint B0", Color) = (1, 1, 1, 1)
        _TintB1 ("Tint B1", Color) = (1, 1, 1, 1)
        _TintB2 ("Tint B2", Color) = (1, 1, 1, 1)
        _TintB3 ("Tint B3", Color) = (1, 1, 1, 1)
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

            static const float TILE_METERS = 128.0 * 0.0254;

            TEXTURE2D(_Color0); SAMPLER(sampler_Color0);
            TEXTURE2D(_Color1); SAMPLER(sampler_Color1);
            TEXTURE2D(_Color2); SAMPLER(sampler_Color2);
            TEXTURE2D(_Color3); SAMPLER(sampler_Color3);
            TEXTURE2D(_TintMasks); SAMPLER(sampler_TintMasks);

            CBUFFER_START(UnityPerMaterial)
                float _UseTintMasks;
                float4 _Scales;
                float4 _Rotations;
                half4 _Tint0, _Tint1, _Tint2, _Tint3;
                half4 _TintB0, _TintB1, _TintB2, _TintB3;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                float4 custom0 : TEXCOORD2;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 baseUV : TEXCOORD2;
                float3 amounts : TEXCOORD3;
                float3 softness : TEXCOORD4;
                float3 painted : TEXCOORD5;
                float fogFactor : TEXCOORD6;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.baseUV = UnityPosToFuyukiXZ(o.positionWS) / TILE_METERS;
                o.amounts = float3(v.uv0.x, v.uv0.y, v.uv1.x);
                o.softness = max(float3(v.uv1.y, v.custom0.x, v.custom0.y) * 0.5, float3(0.0001, 0.0001, 0.0001));
                o.painted = pow(max(v.color.rgb, 0.0), 2.2);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float2 LayerUV(float2 baseUV, float scale, float degrees)
            {
                float angle = radians(degrees);
                float2 p = baseUV - float2(0.5, 0.5);
                float2 turned = float2(dot(float2(cos(angle), -sin(angle)), p), dot(float2(sin(angle), cos(angle)), p));
                return turned / max(scale, 0.0001) + float2(0.5, 0.5);
            }

            float ModulateBlend(float amount, float mask, float soft)
            {
                return smoothstep(max(0.0, mask - soft), min(1.0, mask + soft), amount);
            }

            half3 LayerTint(int idx, half3 baseCol, half3 tint, float2 uv)
            {
                if (_UseTintMasks > 0.5)
                {
                    float4 m = SAMPLE_TEXTURE2D(_TintMasks, sampler_TintMasks, uv);
                    float t = idx == 0 ? m.r : (idx == 1 ? m.g : (idx == 2 ? m.b : m.a));
                    return lerp(baseCol, tint, (half)t);
                }
                return tint;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 blended = half3(0.0h, 0.0h, 0.0h);
                float left = 1.0;
                if (i.amounts.x > 0.0001)
                {
                    float2 uv1 = LayerUV(i.baseUV, _Scales.y, _Rotations.y);
                    half4 c1 = SAMPLE_TEXTURE2D(_Color1, sampler_Color1, uv1);
                    float w1 = ModulateBlend(i.amounts.x, c1.a, i.softness.x);
                    blended += (half)w1 * c1.rgb * LayerTint(1, _TintB1.rgb, _Tint1.rgb, uv1);
                    left -= w1;
                }
                if (i.amounts.y > 0.0001 && left > 0.0001)
                {
                    float2 uv2 = LayerUV(i.baseUV, _Scales.z, _Rotations.z);
                    half4 c2 = SAMPLE_TEXTURE2D(_Color2, sampler_Color2, uv2);
                    float w2 = clamp(ModulateBlend(i.amounts.y, c2.a, i.softness.y), 0.0, left);
                    blended += (half)w2 * c2.rgb * LayerTint(2, _TintB2.rgb, _Tint2.rgb, uv2);
                    left -= w2;
                }
                if (i.amounts.z > 0.0001 && left > 0.0001)
                {
                    float2 uv3 = LayerUV(i.baseUV, _Scales.w, _Rotations.w);
                    half4 c3 = SAMPLE_TEXTURE2D(_Color3, sampler_Color3, uv3);
                    float w3 = clamp(ModulateBlend(i.amounts.z, c3.a, i.softness.z), 0.0, left);
                    blended += (half)w3 * c3.rgb * LayerTint(3, _TintB3.rgb, _Tint3.rgb, uv3);
                    left -= w3;
                }
                if (left > 0.0001)
                {
                    float2 uv0 = LayerUV(i.baseUV, _Scales.x, _Rotations.x);
                    half4 c0 = SAMPLE_TEXTURE2D(_Color0, sampler_Color0, uv0);
                    blended += (half)left * c0.rgb * LayerTint(0, _TintB0.rgb, _Tint0.rgb, uv0);
                }

                half3 albedo = blended * (half3)i.painted;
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
                float _UseTintMasks;
                float4 _Scales;
                float4 _Rotations;
                half4 _Tint0, _Tint1, _Tint2, _Tint3;
                half4 _TintB0, _TintB1, _TintB2, _TintB3;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings DepthNormVert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 DepthNormFrag(Varyings i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0.0h); }
            ENDHLSL
        }
    }
}
