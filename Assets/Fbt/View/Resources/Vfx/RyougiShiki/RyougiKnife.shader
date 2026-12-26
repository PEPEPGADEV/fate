Shader "Fbt/RyougiKnife"
{
    Properties
    {
        _MainTex ("Weapon Albedo (FGO Arcade)", 2D) = "white" {}
        _RimInkColor ("Silhouette Ink Outline", Color) = (0.045, 0.022, 0.036, 1)
        [HDR] _EdgeGlowColor ("Blade Edge Glow HDR", Color) = (2.20, 0.24, 0.36, 1)
        [HDR] _WarnColor ("Death-Line Crimson HDR", Color) = (3.10, 0.16, 0.28, 1)
        _EdgeIntensity ("Edge Glow Intensity", Range(0.0, 4.0)) = 1.05
        _Highlight ("W-Dash Highlight (0..1)", Range(0.0, 1.0)) = 0.0
        _WarnFrac ("Expiry / Empowered Crimson (0..1)", Range(0.0, 1.0)) = 0.0
        _Phase ("Time Phase", Float) = 0.0
        _OutlineWidth ("Outline Width (m)", Range(0.0, 0.02)) = 0.0055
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

        // Pass 0 (UniversalForward): Honed Kara no Kyoukai Japanese tanto — mirror cold-steel blade with hamon sheen &
        // animated moonlight glint sweep, warm crimson-lacquered handle + antique-gold guard, and state edge resonance.
        Pass
        {
            Name "RyougiKnife"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float _MapNightShare;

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
                float _OutlineWidth;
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
                float night     = saturate(_MapNightShare);

                float3 N = SafeNormalize(IN.normalWS) * (facing >= 0.0h ? 1.0 : -1.0);
                float3 V = SafeNormalize(GetCameraPositionWS() - IN.posWS);
                Light mainLight = GetMainLight();
                float3 L = length(mainLight.direction) > 0.01 ? normalize(mainLight.direction) : normalize(float3(0.42, 0.80, -0.44));
                float3 H = normalize(L + V);

                float ndl = dot(N, L) * 0.5 + 0.5;
                float ndv = saturate(abs(dot(N, V)));
                float ndh = saturate(dot(N, H));
                float skyRefl = saturate(N.y * 0.5 + 0.5);
                float fresnel = pow(saturate(1.0 - ndv), 2.1);

                // Hilt & guard: lift crushed dark albedo so lacquered cord wrap & brass guard stay clearly readable day & night.
                float3 hiltAlbedo = max(albedo, float3(0.18, 0.12, 0.13));
                float hiltRamp = smoothstep(0.16, 0.72, ndl);
                float3 hiltLit = hiltAlbedo * lerp(float3(0.62, 0.56, 0.62), float3(1.26, 1.16, 1.12), hiltRamp * 0.68 + skyRefl * 0.32);
                hiltLit += float3(0.28, 0.20, 0.24) * fresnel * lerp(0.45, 0.85, night);

                // Blade: crisp cold mirror-steel with dark-slate shinogi spine transitioning to bright honed silver hamon edge!
                float3 spineSteel = float3(0.58, 0.66, 0.78);
                float3 edgeSteel  = float3(1.22, 1.28, 1.38);
                float hamonGrad = smoothstep(0.12, 0.72, edgeMask * 0.82 + tipT * 0.22);
                float3 steelAlbedo = lerp(spineSteel, edgeSteel, hamonGrad);
                steelAlbedo = lerp(steelAlbedo, max(albedo * 1.45, spineSteel), 0.22);
                float bladeRamp = smoothstep(0.14, 0.76, ndl * 0.70 + skyRefl * 0.48);
                float3 bladeLit = steelAlbedo * lerp(float3(0.76, 0.84, 0.96), float3(1.36, 1.40, 1.48), bladeRamp);

                float3 lit = lerp(hiltLit, bladeLit, bladeMask);

                // Anisotropic honed-steel specular sheen + animated moonlight glint wave sweeping up the blade edge.
                float specSharp = pow(ndh, 36.0) * 1.55 + pow(ndh, 10.0) * 0.38;
                float3 specCol = lerp(float3(1.00, 0.86, 0.56), float3(0.96, 0.99, 1.05), bladeMask);
                lit += specCol * specSharp * lerp(0.34, 0.98, bladeMask);

                float sweepPos = frac(_Phase * 0.38);
                float glintWave = exp(-pow((tipT - sweepPos) * 7.2, 2.0)) * bladeMask * (0.45 + 0.55 * edgeMask);
                lit += float3(1.25, 1.34, 1.48) * glintWave * lerp(0.52, 0.84, night);

                // Refined state-coded edge resonance:
                // - Idle: polished cold steel with a hairline crimson Death-Line glint along the cutting edge.
                // - W-Highlighted: crisp Mystic Eyes ice-teal rim along the blade edge (keeps steel core bright silver!).
                // - Expiring / Empowered: urgent pulsing arterial crimson glow.
                float steelBlade = bladeMask * smoothstep(0.08, 0.22, tipT);
                float flow = 0.78 + 0.22 * sin(tipT * 8.5 - _Phase * 6.0);
                float warnPulse = _WarnFrac * (0.68 + 0.32 * sin(_Phase * 15.0));
                float3 activeGlow = lerp(_EdgeGlowColor.rgb, _WarnColor.rgb, saturate(warnPulse * 1.15));

                float edgeBand = steelBlade * smoothstep(0.24, 0.82, edgeMask) * (0.35 + 0.65 * tipT) * flow;
                float rimGlow = fresnel * steelBlade * (0.32 + 0.68 * max(_Highlight, _WarnFrac));
                float nightBoost = lerp(1.0, 1.24, night);
                float stateBoost = lerp(0.55, 1.12, max(_Highlight * 0.88, _WarnFrac));

                lit += activeGlow * (edgeBand * 0.28 + rimGlow * 0.38) * _EdgeIntensity * stateBoost * nightBoost;
                // Crisp Mystic Ice-Blue edge glint when W-highlighted so the blade catches the eye from 15 m without turning neon.
                lit += float3(0.45, 0.95, 1.32) * (fresnel * steelBlade * _Highlight * 0.30);

                return half4(lit, 1.0);
            }
            ENDHLSL
        }

        // Pass 1 (SRPDefaultUnlit): Delicate Sumi-E silhouette ink border rendered strictly behind the lit blade
        // via Cull Front + ZTest LEqual so the tanto pops crisply at 15 m on bright sunlit tile and dark asphalt alike.
        Pass
        {
            Name "RyougiKnifeOutline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertOutline
            #pragma fragment FragOutline
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _RimInkColor;
                float4 _EdgeGlowColor;
                float4 _WarnColor;
                float _EdgeIntensity;
                float _Highlight;
                float _WarnFrac;
                float _Phase;
                float _OutlineWidth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float bladeMask   : TEXCOORD0;
            };

            Varyings VertOutline(Attributes IN)
            {
                Varyings OUT;
                float bladeMask = saturate(IN.color.r);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nrmWS = SafeNormalize(TransformObjectToWorldNormal(IN.normalOS));
                float camDist = length(GetCameraPositionWS() - posWS);
                float distScale = clamp(camDist * 0.065, 0.62, 1.48);
                float baseW = _OutlineWidth * lerp(1.0, 0.52, bladeMask);
                float extra = lerp(1.0, 1.18, max(_Highlight, _WarnFrac));
                posWS += nrmWS * (baseW * distScale * extra);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.bladeMask = bladeMask;
                return OUT;
            }

            half4 FragOutline(Varyings IN) : SV_Target
            {
                float3 baseInk = _RimInkColor.rgb;
                float3 hiInk = float3(0.03, 0.16, 0.30);
                float3 warnInk = float3(0.32, 0.02, 0.04);
                float3 col = lerp(baseInk, hiInk, _Highlight * 0.72 * IN.bladeMask);
                col = lerp(col, warnInk, _WarnFrac * 0.88 * IN.bladeMask);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
