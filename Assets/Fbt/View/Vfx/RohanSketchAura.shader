// Additive Heaven's Door glowing ink-sketch, brush trail & sparkle shader
// Samples luminance/alpha from ASBR VFX textures (4rhn01_eff_2d_hdr01, 4rhn01_eff_trail00, 4rhn01_eff_particle00)
Shader "Fbt/RohanSketchAura"
{
    Properties
    {
        _MainTex ("Sketch / Trail Texture", 2D) = "white" {}
        [HDR] _Color ("Primary HDR Color", Color) = (0.55, 2.15, 1.20, 1)
        [HDR] _SecondaryColor ("Gold Accent Color", Color) = (2.10, 1.65, 0.42, 1)
        _Reveal ("Vertical Reveal (0..1)", Range(0.0, 1.2)) = 1.2
        _RadialFade ("Radial Soft Mask (0=Off, 1=Soft Circle)", Range(0.0, 1.0)) = 0.0
        _Phase ("Time Phase", Float) = 0.0
        _Alpha ("Alpha", Range(0.0, 2.0)) = 1.0
        _IgnoreFow ("Ignore FoW", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+40"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "RohanSketchAura"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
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
                float4 _Color;
                float4 _SecondaryColor;
                float _Reveal;
                float _RadialFade;
                float _Phase;
                float _Alpha;
                float _IgnoreFow;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float4 color : COLOR;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vp = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = vp.positionCS;
                OUT.positionWS = vp.positionWS;
                OUT.uv = IN.uv * _MainTex_ST.xy + _MainTex_ST.zw;
                OUT.color = IN.color;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                float lum = max(tex.r, max(tex.g, tex.b));
                float mask = lum * tex.a;

                // Soft border vignette prevents visible quad edges on any additive halo/burst
                float2 edge = min(IN.uv, 1.0 - IN.uv);
                float edgeVig = smoothstep(0.0, 0.06, edge.x) * smoothstep(0.0, 0.06, edge.y);
                float radDist = length(IN.uv * 2.0 - 1.0);
                float radMask = pow(saturate(1.0 - radDist), 2.1);
                mask *= edgeVig * lerp(1.0, radMask, saturate(_RadialFade));

                float sweep = smoothstep(IN.uv.y - 0.14, IN.uv.y + 0.04, _Reveal);
                float edgeFlash = exp(-pow((IN.uv.y - _Reveal) * 8.0, 2.0));
                float3 col = lerp(_Color.rgb, _SecondaryColor.rgb, saturate(IN.uv.y * 0.65 + edgeFlash * 0.85));

                float fow = 1.0;
                if (_IgnoreFow < 0.5 && _FbtFowEnabled > 0.5)
                {
                    float2 fowUV = saturate((IN.positionWS.xz * 100.0 - _FbtFowBounds.xy) * _FbtFowBounds.zw);
                    fow = smoothstep(0.08, 0.60, SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, fowUV, 0).r);
                }

                float a = saturate(mask * sweep * _Alpha * IN.color.a) * fow;
                return half4(col * IN.color.rgb * (1.0 + edgeFlash * 0.9), a);
            }
            ENDHLSL
        }
    }
}
