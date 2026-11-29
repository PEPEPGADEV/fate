Shader "Fbt/Map/FuyukiRiver"
{
    Properties
    {
        _NoiseSoft ("Noise Soft", 2D) = "gray" {}
        _NoiseFine ("Noise Fine", 2D) = "gray" {}
        _Shallow ("Shallow Color", Color) = (0.45, 0.75, 0.74, 1)
        _Deep ("Deep Color", Color) = (0.2, 0.52, 0.6, 1)
        _LineColor ("Line Color", Color) = (0.86, 0.97, 0.98, 1)
        _FoamColor ("Foam Color", Color) = (0.95, 0.99, 1.0, 1)
        _Flow ("Flow (Fuyuki m/s)", Vector) = (0.0, -0.45, 0, 0)
        _DepthRange ("Depth Range", Float) = 0.55
        _FoamWidth ("Foam Width", Float) = 0.11
        _Opacity ("Opacity", Float) = 0.9
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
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
            #define _SURFACE_TYPE_TRANSPARENT 1
            #include "FbtMapCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_NoiseSoft); SAMPLER(sampler_NoiseSoft);
            TEXTURE2D(_NoiseFine); SAMPLER(sampler_NoiseFine);

            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Deep, _LineColor, _FoamColor;
                float2 _Flow;
                float _DepthRange, _FoamWidth, _Opacity;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 worldXZ : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.worldXZ = UnityPosToFuyukiXZ(o.positionWS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Threads(float2 p, float scale, float width, float2 drift)
            {
                float2 warp = float2(
                    SAMPLE_TEXTURE2D_LOD(_NoiseSoft, sampler_NoiseSoft, p * scale * 0.37 + drift * 0.3, 2.0).r,
                    SAMPLE_TEXTURE2D_LOD(_NoiseSoft, sampler_NoiseSoft, p * scale * 0.37 + float2(0.31, 0.67) - drift * 0.2, 2.0).r) - 0.5;
                float n = SAMPLE_TEXTURE2D_LOD(_NoiseSoft, sampler_NoiseSoft, p * scale + warp * 0.3 + drift, 2.0).r;
                float d = abs(n - 0.5);
                float aa = fwidth(n) * 1.2;
                return 1.0 - smoothstep(width, width + aa + 0.003, d);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                float surfEye = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                float thickness = max(0.0, sceneEye - surfEye) * UNITY_TO_FUYUKI;

                float2 p = i.worldXZ;
                float t = FbtMapTime();
                float2 drift = _Flow * t;
                float broad = SAMPLE_TEXTURE2D(_NoiseSoft, sampler_NoiseSoft, (p - drift * 0.5) / 34.0).r;
                float fine = SAMPLE_TEXTURE2D(_NoiseFine, sampler_NoiseFine, (p - drift) / 3.1).r;

                float depthShare = smoothstep(0.0, _DepthRange, thickness);
                half3 color = lerp(_Shallow.rgb, _Deep.rgb, (half)(depthShare * (0.75 + 0.5 * broad)));
                color *= (half)(0.93 + 0.14 * smoothstep(0.3, 0.7, broad));

                float ripple = Threads(p - drift, 1.0 / 30.0, 0.007, float2(0.0, t * 0.006));
                ripple = max(ripple, 0.75 * Threads(p - drift * 1.5 + float2(4.7, 1.3), 1.0 / 17.0, 0.006, float2(t * 0.008, 0.0)));
                float patches = SAMPLE_TEXTURE2D_LOD(_NoiseSoft, sampler_NoiseSoft, (p - drift * 0.8) / 21.0 + float2(0.13, 0.57), 1.0).r;
                ripple *= smoothstep(0.5, 0.64, patches);

                float breath = 0.75 + 0.25 * sin(t * 1.3 + broad * 12.0);
                float edge = thickness / max(_FoamWidth * breath, 0.001);
                float foam = 1.0 - smoothstep(0.55, 1.0, edge + (fine - 0.5) * 0.9);
                float second = smoothstep(1.5, 1.9, edge) * (1.0 - smoothstep(2.1, 2.6, edge)) * smoothstep(0.5, 0.62, fine);
                foam = saturate(foam + 0.6 * second);

                color = lerp(color, _LineColor.rgb, (half)(ripple * 0.5));
                color = lerp(color, _FoamColor.rgb, (half)foam);
                half alpha = lerp(lerp(0.72h, (half)_Opacity, (half)depthShare), 1.0h, (half)foam);

                float a = p.x * 2.3 + p.y * 0.7 + t * 1.1;
                float b = p.y * 2.9 - p.x * 0.5 - t * 1.4;
                float calm = 1.0 - smoothstep(0.6, 1.6, max(fwidth(a), fwidth(b)));
                float3 waveWS = normalize(float3((cos(a) * 0.045 + (fine - 0.5) * 0.08) * calm, 1.0, -cos(b) * 0.045 * calm));
                half smoothness = (half)(1.0 - lerp(0.16, 0.6, foam));

                return FbtLitPBR(i.positionCS, i.positionWS, waveWS, color, 0.0h, smoothness, half3(0.0h, 0.0h, 0.0h), alpha, i.fogFactor);
            }
            ENDHLSL
        }
    }
}
