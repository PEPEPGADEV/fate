Shader "Fbt/HoverOutline"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        // Pass 0: Render hovered unit's visible silhouette into an R8 mask texture.
        Pass
        {
            Name "HoverMask"
            ZWrite Off
            ZTest Always
            Cull Off
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertMask
            #pragma fragment FragMask
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float _HoverUseDepth;

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings VertMask(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 FragMask(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                if (_HoverUseDepth > 0.5)
                {
                    float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                    float sceneDepth = SampleSceneDepth(uv);
                    #if UNITY_REVERSED_Z
                        if (input.positionCS.z < sceneDepth - 0.0005) discard;
                    #else
                        if (input.positionCS.z > sceneDepth + 0.0005) discard;
                    #endif
                }
                return half4(1.0, 0.0, 0.0, 1.0);
            }
            ENDHLSL
        }

        // Pass 1: Composite crisp MOBA silhouette outline + subtle inner rim onto active color.
        Pass
        {
            Name "HoverComposite"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment FragComposite
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            half4 _HoverColor;
            float4 _HoverTexelSize; // (1/w, 1/h, w, h)
            float _HoverOutlineWidth;

            half SampleMask(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).r;
            }

            half4 FragComposite(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half center = SampleMask(uv);
                float2 px = _HoverTexelSize.xy;

                if (center < 0.5)
                {
                    float2 d1 = px * _HoverOutlineWidth;
                    float2 d2 = px * (_HoverOutlineWidth * 0.52);
                    float2 diag = d1 * 0.70710678;

                    half m = 0.0;
                    m = max(m, SampleMask(uv + float2( d1.x,  0.0)));
                    m = max(m, SampleMask(uv + float2(-d1.x,  0.0)));
                    m = max(m, SampleMask(uv + float2( 0.0,  d1.y)));
                    m = max(m, SampleMask(uv + float2( 0.0, -d1.y)));
                    m = max(m, SampleMask(uv + float2( diag.x,  diag.y)));
                    m = max(m, SampleMask(uv + float2(-diag.x,  diag.y)));
                    m = max(m, SampleMask(uv + float2( diag.x, -diag.y)));
                    m = max(m, SampleMask(uv + float2(-diag.x, -diag.y)));

                    half inner = 0.0;
                    inner = max(inner, SampleMask(uv + float2( d2.x,  0.0)));
                    inner = max(inner, SampleMask(uv + float2(-d2.x,  0.0)));
                    inner = max(inner, SampleMask(uv + float2( 0.0,  d2.y)));
                    inner = max(inner, SampleMask(uv + float2( 0.0, -d2.y)));

                    half edge = max(inner, m * 0.95);
                    if (edge <= 0.01) discard;
                    return half4(_HoverColor.rgb, saturate(edge) * _HoverColor.a);
                }

                // Subtle MOBA inner rim brightening so the hovered model pops cleanly.
                float2 ir = px * 1.8;
                half minN = 1.0;
                minN = min(minN, SampleMask(uv + float2( ir.x,  0.0)));
                minN = min(minN, SampleMask(uv + float2(-ir.x,  0.0)));
                minN = min(minN, SampleMask(uv + float2( 0.0,  ir.y)));
                minN = min(minN, SampleMask(uv + float2( 0.0, -ir.y)));
                half rim = saturate(1.0 - minN);
                half alpha = (0.12 + rim * 0.28) * _HoverColor.a;
                return half4(_HoverColor.rgb, alpha);
            }
            ENDHLSL
        }

        // Pass 2: Unit status overlay (hit-flash, invulnerability/anti-stun, stun/silence, stealth rim).
        Pass
        {
            Name "UnitStatusOverlay"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertStatus
            #pragma fragment FragStatus
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float _HoverUseDepth;
            half4 _StatusFillColor;
            half4 _StatusRimColor;
            float _StatusRimPower;

            struct AttributesStatus
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsStatus
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            VaryingsStatus VertStatus(AttributesStatus input)
            {
                VaryingsStatus output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                return output;
            }

            half4 FragStatus(VaryingsStatus input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                if (_HoverUseDepth > 0.5)
                {
                    float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                    float sceneDepth = SampleSceneDepth(uv);
                    #if UNITY_REVERSED_Z
                        if (input.positionCS.z < sceneDepth - 0.0008) discard;
                    #else
                        if (input.positionCS.z > sceneDepth + 0.0008) discard;
                    #endif
                }

                float3 n = SafeNormalize(input.normalWS);
                float3 v = SafeNormalize(input.viewDirWS);
                half rim = pow(1.0 - saturate(dot(n, v)), max(0.1, _StatusRimPower));
                half rimFactor = saturate(rim * _StatusRimColor.a);
                half3 rgb = lerp(_StatusFillColor.rgb, _StatusRimColor.rgb, rimFactor);
                half alpha = saturate(_StatusFillColor.a + rim * _StatusRimColor.a);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
