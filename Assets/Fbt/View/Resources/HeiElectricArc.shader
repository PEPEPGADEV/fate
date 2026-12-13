// Additive flipbook lightning shader for Hei's electrified conductive props and shock bolts.
// Samples imported WC3 anime lightning sheets (zap2x4, az_lightning4x4, elecsparks_bw_2x2),
// maps luminance into a crisp electric-blue plasma halo + surgical white-hot core,
// and multiplies by smooth Fog of War visibility so no spark ever bleeds through shroud.
Shader "Fbt/HeiElectricArc"
{
    Properties
    {
        _MainTex ("Lightning Flipbook", 2D) = "black" {}
        _Grid ("Grid (Cols, Rows, Frame, FlipX)", Vector) = (2, 4, 0, 0)
        _Params ("Params (UseAlpha, Mode, EdgeFade, CoreBoost)", Vector) = (0, 0, 0.06, 1.30)
        [HDR] _OuterColor ("Outer Electric Glow", Color) = (0.08, 0.72, 2.30, 1)
        [HDR] _CoreColor ("White Hot Core", Color) = (2.20, 3.20, 3.90, 1)
        _Intensity ("Intensity", Float) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+52"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "HeiElectricArc"
            Blend One One
            BlendOp Add
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertElectric
            #pragma fragment FragElectric
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            TEXTURE2D(_FbtFowTex);
            SAMPLER(sampler_FbtFowTex);
            float4 _FbtFowBounds;
            float4 _FbtFowTexelSize;
            float _FbtFowEnabled;

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Grid;
                float4 _Params;
                float4 _OuterColor;
                float4 _CoreColor;
                float _Intensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 posWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float SampleElectricFogVis(float3 positionWS)
            {
                if (_FbtFowEnabled < 0.5) return 1.0;
                float2 fowUV = saturate((positionWS.xz * 100.0 - _FbtFowBounds.xy) * _FbtFowBounds.zw);
                float2 d = _FbtFowTexelSize.xy * 0.85;
                float vis = SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, fowUV, 0).r * 4.0
                    + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2( d.x,  d.y)), 0).r
                    + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2(-d.x,  d.y)), 0).r
                    + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2( d.x, -d.y)), 0).r
                    + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2(-d.x, -d.y)), 0).r;
                vis *= 0.125;
                return smoothstep(0.08, 0.92, vis);
            }

            Varyings VertElectric(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = IN.uv;
                OUT.posWS = posWS;
                return OUT;
            }

            half4 FragElectric(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                if (_Intensity <= 0.003) discard;

                float fowVis = SampleElectricFogVis(IN.posWS);
                if (fowVis <= 0.003) discard;

                float cols = max(1.0, _Grid.x);
                float rows = max(1.0, _Grid.y);
                float frame = floor(max(0.0, _Grid.z));
                float col = fmod(frame, cols);
                float row = floor(frame / cols);

                float2 cellUV = IN.uv;
                if (_Grid.w > 0.5) cellUV.x = 1.0 - cellUV.x;
                float2 safeUV = clamp(cellUV, 0.008, 0.992);
                float2 uv = float2((col + safeUV.x) / cols, 1.0 - (row + 1.0 - safeUV.y) / rows);

                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                float lum = max(tex.r, max(tex.g, tex.b));
                float rawMask = _Params.x > 0.5 ? (tex.a * lum) : lum;
                float mask = smoothstep(0.045, 0.96, rawMask);

                float ef = max(0.002, _Params.z);
                float edgeFade = smoothstep(0.0, ef, cellUV.x) * smoothstep(1.0, 1.0 - ef, cellUV.x)
                               * smoothstep(0.0, ef, cellUV.y) * smoothstep(1.0, 1.0 - ef, cellUV.y);
                // Mode 1 (oriented arc ribbon): taper ends cleanly so bolt roots never clip hard.
                if (_Params.y > 0.5)
                    edgeFade *= smoothstep(0.0, 0.14, cellUV.x) * smoothstep(1.0, 0.86, cellUV.x);

                mask *= edgeFade;
                if (mask <= 0.003) discard;

                float outer = pow(mask, 0.78);
                float core = smoothstep(0.46, 0.90, mask);
                half3 rgb = _OuterColor.rgb * (half)outer + _CoreColor.rgb * (half)(core * _Params.w);
                rgb *= (half)(_Intensity * fowVis);
                return half4(rgb, 1.0h);
            }
            ENDHLSL
        }
    }
}
