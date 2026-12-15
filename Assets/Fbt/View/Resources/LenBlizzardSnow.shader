Shader "Fbt/LenBlizzardSnow"
{
    Properties
    {
        _BaseMap ("Particle Texture", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (0.96, 0.98, 1.0, 1.0)
        _GroundY ("Ground World Y", Float) = 0.0
        _GroundFadeStart ("Ground Fade Start", Float) = 0.25
        _GroundFadeHeight ("Ground Fade Height", Float) = 1.15
        _CameraNearFade ("Camera Near Fade (x=start, y=end)", Vector) = (2.0, 4.8, 0, 0)
        _FowDimColor ("FoW Shroud Tint", Color) = (0.78, 0.85, 0.93, 1.0)
        _FowMinAlpha ("FoW Min Alpha", Range(0, 1)) = 0.78
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+12"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "LenBlizzardSnow"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            TEXTURE2D(_FbtFowTex);
            SAMPLER(sampler_FbtFowTex);
            float4 _FbtFowBounds;
            float4 _FbtFowTexelSize;
            float _FbtFowEnabled;

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _GroundY;
                float _GroundFadeStart;
                float _GroundFadeHeight;
                float4 _CameraNearFade;
                half4 _FowDimColor;
                float _FowMinAlpha;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half4 color : COLOR;
                float fogFactor : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionWS = posWS;
                output.positionCS = TransformWorldToHClip(posWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            float SampleFowVisibility(float3 posWS)
            {
                if (_FbtFowEnabled < 0.5) return 1.0;
                float2 fowUV = saturate((posWS.xz * 100.0 - _FbtFowBounds.xy) * _FbtFowBounds.zw);
                float2 d = _FbtFowTexelSize.xy * 0.85;
                float vis = SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, fowUV, 0).r * 4.0
                    + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2( d.x,  d.y)), 0).r
                    + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2(-d.x,  d.y)), 0).r
                    + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2( d.x, -d.y)), 0).r
                    + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2(-d.x, -d.y)), 0).r;
                vis *= 0.125;
                return smoothstep(0.08, 0.92, vis);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // Smoothly dissolve particles well before they reach the snow floor so nothing ever clips into ground.
                float fadeEnd = _GroundY + _GroundFadeStart + max(0.10, _GroundFadeHeight);
                float groundFade = smoothstep(_GroundY + _GroundFadeStart, fadeEnd, input.positionWS.y);
                if (groundFade <= 0.002) discard;

                // Softly fade flakes that drift right onto the camera lens.
                float camDist = length(_WorldSpaceCameraPos.xyz - input.positionWS);
                float nearFade = smoothstep(_CameraNearFade.x, max(_CameraNearFade.x + 0.2, _CameraNearFade.y), camDist);
                if (nearFade <= 0.002) discard;

                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                float fowVis = SampleFowVisibility(input.positionWS);
                float alpha = tex.a * input.color.a * _BaseColor.a * groundFade * nearFade * lerp(_FowMinAlpha, 1.0, fowVis);
                if (alpha <= 0.004) discard;

                half3 litRgb = tex.rgb * input.color.rgb * _BaseColor.rgb;
                half3 dimRgb = litRgb * _FowDimColor.rgb;
                half3 rgb = lerp(dimRgb, litRgb, (half)fowVis);
                rgb = MixFog(rgb, input.fogFactor);
                return half4(rgb, (half)saturate(alpha));
            }
            ENDHLSL
        }
    }
}
