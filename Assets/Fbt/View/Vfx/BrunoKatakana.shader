// JoJo Part 5 manga katakana VFX shader (ゴゴゴ / ドゴォ / アリアリ / ジッ / ズ / バ):
// Samples 4x2 channel-packed atlas BrunoJojoKatakana.png:
//   R = glyph body fill mask
//   G = glyph body + thick hand-inked black outline
//   B = manga interior gradient & dry-brush grain
//   A = full coverage including bright outer comic sticker rim
Shader "Fbt/BrunoKatakana"
{
    Properties
    {
        _MainTex ("Katakana Atlas (4x2)", 2D) = "white" {}
        [HDR] _ColorTop ("Top Gradient Color", Color) = (1.15, 0.38, 1.35, 1)
        [HDR] _ColorBottom ("Bottom Gradient Color", Color) = (0.46, 0.06, 0.86, 1)
        _InkColor ("Ink Outline Color", Color) = (0.04, 0.02, 0.06, 1)
        [HDR] _OuterRimColor ("Outer Comic Rim Color", Color) = (1.05, 0.96, 1.15, 1)
        _OuterRimAlpha ("Outer Rim Strength", Range(0.0, 1.0)) = 0.95
        _GlyphRect ("Glyph UV Rect (u0, v0, du, dv)", Vector) = (0, 0.5, 0.25, 0.5)
        _TremorAmp ("JoJo Rumble Tremor (m)", Range(0.0, 0.15)) = 0.025
        _Phase ("Clock Phase", Float) = 0.0
        _Seed ("Per-Glyph Seed", Float) = 0.0
        _Alpha ("Alpha", Range(0.0, 1.5)) = 1.0
        _Progress ("Normalized Life (0..1)", Range(0.0, 1.0)) = 0.25
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+45"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "BrunoKatakana"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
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
                float4 _ColorTop;
                float4 _ColorBottom;
                float4 _InkColor;
                float4 _OuterRimColor;
                float _OuterRimAlpha;
                float4 _GlyphRect;
                float _TremorAmp;
                float _Phase;
                float _Seed;
                float _Alpha;
                float _Progress;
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
                float2 localUv : TEXCOORD2;
                float4 color : COLOR;
            };

            float Hash11(float n)
            {
                return frac(sin(n * 127.1) * 43758.5453123);
            }

            float SampleKataFow(float3 posWS)
            {
                if (_FbtFowEnabled < 0.5) return 1.0;
                float2 fowUV = saturate((posWS.xz * 100.0 - _FbtFowBounds.xy) * _FbtFowBounds.zw);
                float vis = SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, fowUV, 0).r;
                return smoothstep(0.08, 0.65, vis);
            }

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                // Stepped 24 FPS anime JoJo rumble vibration in quad plane!
                float stepT = floor(_Phase * 24.0);
                float jx = (Hash11(stepT + _Seed * 19.3) * 2.0 - 1.0) * _TremorAmp;
                float jy = (Hash11(stepT + _Seed * 37.7 + 11.4) * 2.0 - 1.0) * _TremorAmp;

                float3 posOS = IN.positionOS.xyz + float3(jx, jy, 0.0);
                float3 posWS = TransformObjectToWorld(posOS);

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.localUv = IN.uv;
                OUT.uv = _GlyphRect.xy + IN.uv * _GlyphRect.zw;
                OUT.color = IN.color;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float fow = SampleKataFow(IN.positionWS);
                if (fow <= 0.004) discard;

                half4 s = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                float fill = s.r;
                float inkAll = s.g;
                float shade = s.b;
                float total = s.a;

                float ink = saturate(inkAll - fill);
                float outerRim = saturate(total - inkAll) * _OuterRimAlpha;

                // Subtle manga halftone shimmer + lively JoJo impact flash right at spawn
                float spawnFlash = (1.0 - smoothstep(0.0, 0.14, _Progress)) * 0.42;
                float3 bodyCol = lerp(_ColorBottom.rgb, _ColorTop.rgb, saturate(shade + spawnFlash * 0.45));
                bodyCol += float3(0.55, 0.48, 0.65) * spawnFlash;

                // Crisp ink-sweep dissolve near the very end of lifetime (0.80..1.0)
                float dissolveMask = 1.0;
                if (_Progress > 0.78)
                {
                    float dT = saturate((_Progress - 0.78) / 0.22);
                    float diag = IN.localUv.y * 0.75 + IN.localUv.x * 0.25;
                    dissolveMask = smoothstep(dT * 1.15 - 0.18, dT * 1.15 + 0.08, diag);
                }

                float cov = saturate(inkAll + outerRim);
                float outA = cov * _Alpha * IN.color.a * fow * dissolveMask;
                if (outA <= 0.004) discard;

                float3 fg = (bodyCol * fill + _InkColor.rgb * ink + _OuterRimColor.rgb * outerRim) / max(cov, 1e-4);
                return half4(fg, saturate(outA));
            }
            ENDHLSL
        }
    }
}
