Shader "Fbt/RyougiKnife"
{
    Properties
    {
        _MainTex ("Weapon Albedo (FGO Arcade)", 2D) = "white" {}
        _RimInkColor ("Silhouette Ink Rim", Color) = (0.015, 0.025, 0.075, 1)
        [HDR] _EdgeGlowColor ("Lunar Steel / Mystic Edge Glow", Color) = (0.72, 1.15, 1.65, 1)
        [HDR] _WarnColor ("Death-Line Crimson HDR", Color) = (2.15, 0.08, 0.15, 1)
        _EdgeIntensity ("Edge Glow Intensity", Range(0.0, 4.0)) = 0.75
        _Highlight ("W-Dash Highlight (0..1)", Range(0.0, 1.0)) = 0.0
        _WarnFrac ("Expiry / Empowered Crimson (0..1)", Range(0.0, 1.0)) = 0.0
        _Phase ("Time Phase", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry+10"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "RyougiKnife"
            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _RimInkColor;
                float4 _EdgeGlowColor;
                float4 _WarnColor;
                float _EdgeIntensity;
                float _Highlight;
                float _WarnFrac;
                float _Phase;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posWS      : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float4 color      : COLOR;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pi = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = pi.positionCS;
                OUT.posWS = pi.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.color = IN.color;
                return OUT;
            }

            half4 Frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                half3 albedo = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv).rgb;

                float bladeMask = saturate(IN.color.r);
                float tipT      = saturate(IN.color.g);
                float edgeMask  = saturate(IN.color.b);

                float3 N = normalize(IN.normalWS) * (facing >= 0.0h ? 1.0 : -1.0);
                float3 V = normalize(GetCameraPositionWS() - IN.posWS);
                Light mainLight = GetMainLight();
                float3 L = length(mainLight.direction) > 0.01 ? normalize(mainLight.direction) : normalize(float3(0.45, 0.78, -0.42));
                float3 H = normalize(L + V);

                float ndl = dot(N, L) * 0.5 + 0.5;
                float ndv = saturate(abs(dot(N, V)));
                float ndh = saturate(dot(N, H));

                // Clean cold moonlight steel shading matching HeroLit matte-anime aesthetic
                float celRamp = smoothstep(0.22, 0.74, ndl);
                float skyRefl = saturate(N.y * 0.5 + 0.5);
                float3 lit = albedo * lerp(float3(0.46, 0.52, 0.64), float3(1.14, 1.18, 1.24), celRamp * 0.76 + skyRefl * 0.24);

                // Crisp metallic moonlight glint along steel fuller & brass guard
                float specSharp = pow(ndh, 52.0) * 1.40 + pow(ndh, 14.0) * 0.24;
                float3 specCol = lerp(float3(1.00, 0.88, 0.62), float3(0.90, 0.96, 1.00), bladeMask);
                lit += specCol * specSharp * lerp(0.30, 0.88, bladeMask);

                // Subtle midnight-indigo ink rim for crisp readability on snow & bright tile
                float fresnel = pow(saturate(1.0 - ndv), 2.4);
                lit = lerp(lit, _RimInkColor.rgb, fresnel * 0.55 * (1.0 - _Highlight * 0.40));

                // Restrained lunar-steel / turquoise / crimson gleam strictly along the steel cutting edge
                float steelBlade = bladeMask * smoothstep(0.16, 0.28, tipT);
                float flow = 0.72 + 0.28 * sin(tipT * 10.0 - _Phase * 6.0);
                float warnPulse = _WarnFrac * (0.68 + 0.32 * sin(_Phase * 14.0));
                float3 activeGlow = lerp(_EdgeGlowColor.rgb, _WarnColor.rgb, saturate(warnPulse * 1.15));

                float edgeBand = steelBlade * (0.20 + 0.80 * edgeMask) * (0.35 + 0.65 * tipT) * flow;
                float rimGlow = pow(saturate(1.0 - ndv), 2.2) * steelBlade * (0.18 + 0.82 * max(_Highlight, _WarnFrac));
                float boost = lerp(0.55, 1.20, max(_Highlight, _WarnFrac * 0.85));

                lit += activeGlow * (edgeBand * 0.28 + rimGlow * 0.34) * _EdgeIntensity * boost;

                return half4(lit, 1.0);
            }
            ENDHLSL
        }
    }
}
