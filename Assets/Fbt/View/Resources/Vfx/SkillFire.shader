// Short powder flashes: a ball of flame and the streak it leaves (SkillFxLayer).
Shader "Fbt/SkillFire"
{
    Properties
    {
        _ShapeTex ("Silhouette", 2D) = "white" {}
        _NoiseTex ("Flame cells", 2D) = "gray" {}
        _ChevTex ("Chevrons", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+52" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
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

            TEXTURE2D(_ShapeTex); SAMPLER(sampler_ShapeTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            TEXTURE2D(_ChevTex);  SAMPLER(sampler_ChevTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Ramp0, _Ramp1, _Ramp2, _Ramp3, _Ramp4;
                float4 _NoiseScale; // tiles u, tiles v, scroll u, scroll v
                float4 _Chev;       // tiles u, tiles v, strength, warp
                float _Age, _Erode, _Alpha, _Intensity, _Seed, _Phase, _Cover;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float fogFactor : TEXCOORD1; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            float3 Ramp(float g)
            {
                g = saturate(g) * 4.0;
                float3 c = lerp(_Ramp0.rgb, _Ramp1.rgb, saturate(g));
                c = lerp(c, _Ramp2.rgb, saturate(g - 1.0));
                c = lerp(c, _Ramp3.rgb, saturate(g - 2.0));
                return lerp(c, _Ramp4.rgb, saturate(g - 3.0));
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;
                float2 nUv = uv * _NoiseScale.xy + _NoiseScale.zw * _Phase + _Seed;
                float n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nUv).r;
                float n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nUv * 1.9 + 0.31).r;
                float flame = saturate(n1 * 1.5 + n2 * 0.9);
                float2 warped = saturate(uv + (float2(n2, n1) - 0.25) * _Chev.w);
                float shape = SAMPLE_TEXTURE2D_LOD(_ShapeTex, sampler_ShapeTex, warped, 0).r;
                float rib = SAMPLE_TEXTURE2D(_ChevTex, sampler_ChevTex, uv * _Chev.xy + float2(_Phase * 0.4, 0)).r * _Chev.z;

                float border = saturate(min(min(uv.x, 1.0 - uv.x), min(uv.y, 1.0 - uv.y)) * 16.0);
                float body = smoothstep(0.10, 0.42, shape) * border;
                float cut = _Erode * 1.35;
                float a = body * smoothstep(cut - 0.22, cut + 0.06, shape * 0.55 + flame * 0.55 + rib * 0.2) * _Alpha;

                float heat = saturate(shape * 0.45 + flame * 0.75 + rib * 0.35);
                float3 col = Ramp(_Age + (1.0 - heat) * 0.62) * _Intensity;
                float cover = saturate(_Cover);
                col = MixFogColor(col, unity_FogColor.rgb * cover, IN.fogFactor);
                return half4(col * a, a * cover);
            }
            ENDHLSL
        }
    }
}
