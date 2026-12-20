// One batch of small sprites from an atlas: stars, shards, flakes, smoke, impact crosses (SkillFxLayer).
// uv0 = (atlas u, atlas v, brightness, cover 0 additive .. 1 opaque). Atlas R = luminance, A = silhouette.
Shader "Fbt/SkillSprite"
{
    Properties { _MainTex ("Atlas", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+58" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            struct Attributes { float4 positionOS : POSITION; float4 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 uv : TEXCOORD0; float4 color : COLOR; float fogFactor : TEXCOORD1; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv.xy);
                float a = t.a * IN.color.a;
                // The dark heart of the impact cross keeps a hint of its own colour.
                float3 col = IN.color.rgb * lerp(0.18, 1.0, t.r / max(t.a, 0.02)) * IN.uv.z;
                float cover = saturate(IN.uv.w);
                col = MixFogColor(col, unity_FogColor.rgb * cover, IN.fogFactor);
                return half4(col * a, a * cover);
            }
            ENDHLSL
        }
    }
}
