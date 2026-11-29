Shader "Fbt/Map/FuyukiStone"
{
    Properties
    {
        _NoiseSoft ("Noise Soft", 2D) = "gray" {}
        _NoiseFine ("Noise Fine", 2D) = "gray" {}
        _TreadColor ("Tread Color", Color) = (0.62, 0.615, 0.59, 1)
        _BlockColor ("Block Color", Color) = (0.5, 0.495, 0.47, 1)
        _JointColor ("Joint Color", Color) = (0.26, 0.26, 0.25, 1)
        _MossColor ("Moss Color", Color) = (0.36, 0.45, 0.27, 1)
        _Course ("Course Height", Float) = 0.46
        _BlockLength ("Block Length", Float) = 1.05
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

            TEXTURE2D(_NoiseSoft); SAMPLER(sampler_NoiseSoft);
            TEXTURE2D(_NoiseFine); SAMPLER(sampler_NoiseFine);

            CBUFFER_START(UnityPerMaterial)
                half4 _TreadColor, _BlockColor, _JointColor, _MossColor;
                float _Course, _BlockLength;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 fuyukiPos : TEXCOORD2;
                float3 fuyukiNrm : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                float2 xz = UnityPosToFuyukiXZ(o.positionWS);
                o.fuyukiPos = float3(xz.x, UnityPosToFuyukiY(o.positionWS), xz.y);
                o.fuyukiNrm = float3(o.normalWS.x, o.normalWS.y, -o.normalWS.z);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Hash21(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 w = i.fuyukiPos;
                float3 n = normalize(i.fuyukiNrm);
                float soft = SAMPLE_TEXTURE2D(_NoiseSoft, sampler_NoiseSoft, w.xz / 23.0).r;
                float fine = SAMPLE_TEXTURE2D(_NoiseFine, sampler_NoiseFine, w.xz / 1.7 + w.y * 0.37).r;
                half3 tread = _TreadColor.rgb * (half)(0.93 + 0.12 * soft) * (half)(0.97 + 0.06 * fine);

                float2 flatN = normalize(n.xz + float2(1e-5, 1e-5));
                float along = dot(w.xz, float2(-flatN.y, flatN.x));
                float row = floor(w.y / _Course);
                float v = frac(w.y / _Course);
                float u = along / _BlockLength + Hash21(float2(row, 3.0)) * 7.0;
                float id = floor(u);
                float fu = frac(u);
                float tone = Hash21(float2(id, row));
                half3 block = _BlockColor.rgb * (half)(0.86 + 0.26 * tone) * (half)(0.96 + 0.08 * fine);
                block *= (half)lerp(0.9, 1.08, smoothstep(0.1, 0.9, v));

                float jointU = min(fu, 1.0 - fu) * _BlockLength;
                float jointV = min(v, 1.0 - v) * _Course;
                float edge = min(jointU, jointV);
                float aa = fwidth(edge) * 1.2;
                float seam = 1.0 - smoothstep(0.016 - aa, 0.016 + aa, edge);
                seam *= 1.0 - smoothstep(0.1, 0.35, max(fwidth(u), fwidth(w.y / _Course)));
                block = lerp(block, _JointColor.rgb, (half)seam);

                float damp = smoothstep(0.58, 0.72, soft * 0.7 + fine * 0.3);
                block = lerp(block, _MossColor.rgb, (half)(damp * 0.45));
                float up = smoothstep(0.55, 0.8, n.y);
                half3 albedo = lerp(block, tread, (half)up);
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
                half4 _TreadColor, _BlockColor, _JointColor, _MossColor;
                float _Course, _BlockLength;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings DepthNormVert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 DepthNormFrag(Varyings i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0.0h); }
            ENDHLSL
        }
    }
}
