Shader "Fbt/VisionCone"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1.0, 0.14, 0.10, 1.0)
        _Alert ("Alert", Range(0, 1)) = 0
        _Charge ("Charge", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent-12"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "EnemyVisionCone"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -2, -2

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_FbtFowTex);
            SAMPLER(sampler_FbtFowTex);
            float4 _FbtFowBounds;
            float4 _FbtFowTexelSize;
            float _FbtFowEnabled;
            float _FbtMapTime;
            float _FbtMapTimeActive;

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _Alert;
                float _Charge;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv0 : TEXCOORD0; // x = radial [0..1], y = signed angular [-1..1]
                float2 uv1 : TEXCOORD1; // x = distMeters, y = unused
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv0 : TEXCOORD1;
                float2 uv1 : TEXCOORD2;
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
                output.uv0 = input.uv0;
                output.uv1 = input.uv1;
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
                return smoothstep(0.06, 0.42, vis);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float fowMask = SampleFowVisibility(input.positionWS);
                if (fowMask < 0.004) discard;

                float r = saturate(input.uv0.x);
                float side = abs(input.uv0.y);
                float distM = input.uv1.x;
                float tNow = _FbtMapTimeActive > 0.5 ? _FbtMapTime : _Time.y;

                // Crisp anti-aliased far arc border.
                float aaR = max(fwidth(r) * 1.4, 0.003);
                float farW = max(0.010, aaR * 1.6);
                float farRim = smoothstep(1.0 - farW * 2.2, 1.0 - farW * 0.4, r);
                float farCore = smoothstep(1.0 - farW * 1.0, 1.0, r);

                // Pixel-sharp straight laser flank lines along the left & right edges of the cone.
                float aaS = max(fwidth(side) * 1.4, 0.004);
                float sideW = max(0.018, aaS * 1.8);
                float sideRim = smoothstep(1.0 - sideW * 2.0, 1.0 - sideW * 0.35, side) * smoothstep(0.02, 0.08, r);
                float sideCore = smoothstep(1.0 - sideW * 0.9, 1.0, side) * smoothstep(0.02, 0.08, r);

                // Translucent security-camera glass body fill with subtle edge emphasis.
                float edgeGlow = max(pow(r, 3.0) * 0.14, pow(side, 4.0) * 0.10);
                float bodyFill = 0.17 * (1.0 - 0.20 * r) + edgeGlow;

                // Outward-sweeping radar scan wave + faint tactical range arcs every 8 m.
                float scanRate = lerp(0.85, 1.45, _Alert);
                float scanPhase = frac(distM * 0.11 - tNow * scanRate);
                float scanWave = pow(saturate(1.0 - scanPhase), 6.0) * smoothstep(0.0, 0.08, scanPhase);
                float rangeArcDist = abs(frac(distM * 0.125) - 0.5) * 2.0;
                float rangeArc = smoothstep(0.955, 0.995, rangeArcDist) * smoothstep(1.5, 4.0, distM) * (1.0 - farRim);

                float alertPulse = lerp(1.0, 0.88 + 0.18 * sin(tNow * 9.5), _Alert);
                float borderRim = max(farRim * 0.78, sideRim * 0.72);
                float borderCore = max(farCore, sideCore);

                float alpha = bodyFill
                    + borderRim
                    + scanWave * lerp(0.14, 0.24, _Alert)
                    + rangeArc * 0.13;

                alpha *= lerp(1.0, 1.24, _Alert) * alertPulse * _Charge * _BaseColor.a * fowMask;
                // Keep a small clearance right on top of the caster's feet so their selection ring stays legible.
                alpha *= smoothstep(0.015, 0.055, r);
                if (alpha < 0.004) discard;

                float hotMix = saturate(borderCore * 0.55 + scanWave * 0.26 + _Alert * 0.12);
                half3 hotColor = half3(1.0, 0.68, 0.58);
                half3 rgb = lerp(_BaseColor.rgb, hotColor, (half)hotMix);
                return half4(rgb, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
