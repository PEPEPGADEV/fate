Shader "Fbt/OkadaSilhouette"
{
    Properties
    {
        _SilhouetteColor ("Silhouette Ink Black", Color) = (0.014, 0.004, 0.010, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "OkadaSolidSilhouette"
            ZWrite On
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _SilhouetteColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            // Intentionally ignores _BaseColor / _Color MaterialPropertyBlock overrides (e.g. HitFlash)
            // so silhouettes stay rock-solid pitch black with zero flickering.
            half4 frag(Varyings IN) : SV_Target
            {
                return half4(_SilhouetteColor.rgb, 1.0h);
            }
            ENDHLSL
        }
    }
}
