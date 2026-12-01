Shader "Fbt/MangRing"
{
    Properties
    {
        [HDR] _CoreColor ("Core Color", Color) = (2.8, 2.55, 1.85, 1)
        [HDR] _EdgeColor ("Edge Color", Color) = (2.2, 1.35, 0.12, 1)
        _FalloffPower ("Falloff Power", Range(0.25, 6.0)) = 1.8
        _Intensity ("Intensity", Range(0.0, 4.0)) = 1.0
        _Phase ("Phase", Float) = 0.0
        _Mode ("Mode (0=Torus, 1=Mote)", Float) = 0.0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+50" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "MangRing"
            Blend SrcAlpha One
            BlendOp Add
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float4 _EdgeColor;
                float _FalloffPower;
                float _Intensity;
                float _Phase;
                float _Mode;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float4 color : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = pos.positionCS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(pos.positionWS);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                if (_Mode > 0.5)
                {
                    // Volumetric soft radial light mote
                    float2 centered = IN.uv * 2.0 - 1.0;
                    float distSq = dot(centered, centered);
                    float glow = exp(-distSq * 4.5) * saturate(1.0 - distSq);
                    float core = exp(-distSq * 14.0);
                    float3 col = lerp(_EdgeColor.rgb, _CoreColor.rgb, saturate(core * 1.4));
                    float alpha = saturate(glow * IN.color.a) * _Intensity;
                    return half4(col * alpha, alpha);
                }

                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);
                float ndotv = saturate(abs(dot(n, v)));

                // Subtle organic energy shimmer traveling around the ring circumference (uv.x in 0..1)
                float angle = IN.uv.x * 6.2831853;
                float wave1 = sin(angle * 3.0 - _Phase * 3.4);
                float wave2 = sin(angle * 7.0 + _Phase * 5.2);
                float wave3 = sin(angle * 11.0 - _Phase * 2.1);
                float shimmer = 0.86 + 0.08 * wave1 + 0.04 * wave2 + 0.02 * wave3;

                // Soft volumetric tube profile: bright white-gold core fading smoothly into golden halo
                float profile = pow(ndotv, _FalloffPower);
                float coreMix = smoothstep(0.35, 0.92, ndotv);
                float3 col = lerp(_EdgeColor.rgb, _CoreColor.rgb, coreMix) * shimmer;
                float alpha = saturate(profile * _CoreColor.a) * _Intensity;
                return half4(col * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
