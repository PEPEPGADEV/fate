Shader "Fbt/LenBlizzardVeil"
{
    Properties
    {
        _NoiseTex ("Blizzard Noise (RGB)", 2D) = "gray" {}
        _LitColor ("Lit Snow Mist Color", Color) = (0.86, 0.92, 0.98, 1.0)
        _LitRibbonColor ("Lit Snow Puff Color", Color) = (0.99, 1.00, 1.00, 1.0)
        _ShroudColor ("FoW Snow Mist Color", Color) = (0.48, 0.56, 0.67, 1.0)
        _ShroudRibbonColor ("FoW Snow Puff Color", Color) = (0.72, 0.80, 0.90, 1.0)
        _Opacity ("Base Opacity", Range(0, 1)) = 0.20
        _ShroudOpacityScale ("FoW Opacity Scale", Range(0, 2)) = 1.05
        _WindDir ("Wind Direction XZ (xy = dir, zw = perp)", Vector) = (-0.88, -0.47, 0.47, -0.88)
        _WindScroll ("Monotonic Wind Scroll", Float) = 0.0
        _GustIntensity ("Gust Intensity", Range(0.5, 1.6)) = 1.0
        _FlowParams ("Flow Scale (x=along, y=across, z=speed1, w=speed2)", Vector) = (0.045, 0.085, 0.85, 1.35)
        _EdgeFade ("Radial Fade (x=inner, y=outer, z=centerKeep, w=layerSeed)", Vector) = (0.62, 0.98, 0.65, 0.0)
        _Sharpness ("Cloud Contrast (x=low, y=high, z=swayAmp, w=swayFreq)", Vector) = (0.34, 0.84, 0.90, 0.10)
        _GrazingFade ("Grazing Fade (0=ground, 1=air)", Range(0, 1)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+9"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "LenBlizzardVeil"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            TEXTURE2D(_FbtFowTex);
            SAMPLER(sampler_FbtFowTex);
            float4 _FbtFowBounds;
            float4 _FbtFowTexelSize;
            float _FbtFowEnabled;

            CBUFFER_START(UnityPerMaterial)
                half4 _LitColor;
                half4 _LitRibbonColor;
                half4 _ShroudColor;
                half4 _ShroudRibbonColor;
                float _Opacity;
                float _ShroudOpacityScale;
                float4 _WindDir;
                float _WindScroll;
                float _GustIntensity;
                float4 _FlowParams;
                float4 _EdgeFade;
                float4 _Sharpness;
                float _GrazingFade;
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
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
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
                output.uv = input.uv;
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

                float radial = saturate(input.uv.x);
                float outerFade = 1.0 - smoothstep(_EdgeFade.x, _EdgeFade.y, radial);
                if (outerFade <= 0.002) discard;

                float angleFade = 1.0;
                if (_GrazingFade > 0.01)
                {
                    float3 viewDir = normalize(_WorldSpaceCameraPos.xyz - input.positionWS);
                    angleFade = lerp(1.0, smoothstep(0.08, 0.28, abs(viewDir.y)), _GrazingFade);
                    if (angleFade <= 0.002) discard;
                }

                float2 windFwd = _WindDir.xy;
                float2 windPerp = _WindDir.zw;
                float2 p = input.positionWS.xz;
                float along = dot(p, windFwd);
                float across = dot(p, windPerp);
                float seed = _EdgeFade.w;

                // Billowing snow-powder puffs & soft spindrift clouds (avoiding rigid straight "air-streak" stripes).
                float sway = sin(along * _Sharpness.w + _WindScroll * 0.20 + seed * 3.7) * _Sharpness.z;

                float2 uv1 = float2(
                    (along - _WindScroll * _FlowParams.z) * _FlowParams.x + seed * 0.37,
                    (across + sway) * _FlowParams.y + seed * 0.19);
                float2 uv2 = float2(
                    (along - _WindScroll * _FlowParams.w) * (_FlowParams.x * 1.65) + 0.53 - seed * 0.21,
                    (across - sway * 0.85) * (_FlowParams.y * 1.55) + 0.29 + seed * 0.41);
                float2 uvGust = float2(
                    (along - _WindScroll * (_FlowParams.z * 0.52)) * (_FlowParams.x * 0.48) + seed * 0.13,
                    across * (_FlowParams.y * 0.45) + 0.17);

                half3 n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv1).rgb;
                half3 n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv2).rgb;
                half nGust = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uvGust).r;

                // Soft billowing snow clouds (R) enriched with fine swirling powder (B) — organic snowdrift puffs.
                float cloud = n1.r * 0.58 + n2.r * 0.42;
                float powder = n1.b * 0.55 + n2.b * 0.45;
                float softWisp = n1.g * 0.50 + n2.g * 0.50;

                float body = smoothstep(_Sharpness.x, _Sharpness.y, cloud * 0.72 + powder * 0.28);
                float snowPuffs = smoothstep(0.52, 0.88, cloud * 0.45 + powder * 0.35 + softWisp * 0.20);
                float gustMod = lerp(0.26, 1.38, smoothstep(0.24, 0.84, nGust)) * _GustIntensity;

                float centerMod = lerp(_EdgeFade.z, 1.0, smoothstep(0.15, 0.80, radial));
                float density = saturate((body * 0.65 + snowPuffs * 0.55) * gustMod) * outerFade * centerMod * angleFade;

                float fowVis = SampleFowVisibility(input.positionWS);
                float alpha = density * _Opacity * lerp(_ShroudOpacityScale, 1.0, fowVis);
                if (alpha <= 0.004) discard;

                half3 mistRgb = lerp(_ShroudColor.rgb, _LitColor.rgb, (half)fowVis);
                half3 puffRgb = lerp(_ShroudRibbonColor.rgb, _LitRibbonColor.rgb, (half)fowVis);
                half3 rgb = lerp(mistRgb, puffRgb, (half)saturate(snowPuffs * 1.2));
                rgb = MixFog(rgb, input.fogFactor);
                return half4(rgb, (half)saturate(alpha));
            }
            ENDHLSL
        }
    }
}
