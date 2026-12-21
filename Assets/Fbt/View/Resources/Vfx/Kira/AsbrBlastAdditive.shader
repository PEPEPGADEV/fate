Shader "Fbt/KiraAsbrBlastAdditive"
{
    Properties
    {
        _BaseMap ("Streak Texture", 2D) = "white" {}
        _BaseColor ("HDR Color", Color) = (1, 0.52, 0.20, 1)
        _Flipbook ("Scroll Params", Vector) = (1, 1, 0, 0)
        _Params ("Intensity, Unused, Unused, Mode", Vector) = (1.65, 1, 0, 0)
    }
    SubShader
    {
        Tags
        {
            "Queue"="Transparent+49"
            "RenderType"="Transparent"
            "RenderPipeline"="UniversalPipeline"
            "IgnoreProjector"="True"
        }

        // Single-pass additive HDR shader for 3D radial blast speed-line cones (firbomsymbol00.png — streaks in ALPHA!)
        // and soft blinding explosion core ignition flashes.
        Pass
        {
            Name "BlastAdditive"
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend One One

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _Flipbook;
                float4 _Params;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float mode = _Params.w;
                float intensity = max(0.25, _Params.x);

                // Mode 0: Crisp 3D radial blast cone speed-lines from firbomsymbol00.png (never veiling the fire puffs!)
                if (mode < 0.5)
                {
                    float scrollU = frac(i.uv.x + _Flipbook.z * 0.25);
                    float vFade = smoothstep(0.0, 0.18, i.uv.y) * (1.0 - smoothstep(0.50, 0.96, i.uv.y));
                    half4 s = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, float2(scrollU, i.uv.y));
                    float streak = smoothstep(0.18, 0.78, s.a) * vFade;
                    float energy = streak * 0.55 * _BaseColor.a;
                    return half4(_BaseColor.rgb * (energy * intensity), 0.0);
                }

                // Mode 1: Tight pinpoint incandescent ignition heart (ZERO giant yellow-white smog washing out the puffs!)
                float2 p = i.uv * 2.0 - 1.0;
                float r = length(p);
                float falloff = exp2(-r * r * 24.0) * (1.0 - smoothstep(0.45, 0.85, r));
                float hot = exp2(-r * r * 54.0);
                float3 col = (_BaseColor.rgb * falloff * 0.48 + float3(1.45, 0.78, 0.24) * (hot * 0.65)) * (_BaseColor.a * intensity);
                return half4(col, 0.0);
            }
            ENDHLSL
        }
    }
}
