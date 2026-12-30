Shader "Fbt/HassanDirk"
{
    Properties
    {
        _MainTex ("Dirk Albedo (FGO Arcade)", 2D) = "white" {}
        _RimInkColor ("Silhouette Ink Outline", Color) = (0.015, 0.015, 0.02, 1)
        [HDR] _EdgeTint ("Night Edge Rim HDR", Color) = (0.36, 0.42, 0.52, 1)
        [HDR] _BoostTint ("Vortex Boost Edge HDR", Color) = (1.55, 1.18, 0.58, 1)
        _Boosted ("Vortex Boosted (0..1)", Range(0.0, 1.0)) = 0.0
        _Phase ("Time Phase", Float) = 0.0
        _OutlineWidth ("Outline Width (m)", Range(0.0, 0.025)) = 0.0055
        _GhostMode ("Ghost Mode", Float) = 0.0
        _ClipHilt ("Clip Embedded Hilt", Float) = 0.0
        _GhostColor ("Ghost Color", Color) = (0.35, 0.95, 0.78, 0.65)
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("SrcBlend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("DstBlend", Float) = 0
        _ZWrite ("ZWrite", Float) = 1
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

        // Pass 0 (UniversalForward): Authentic matte-black forged Hassan throwing dirk matching hassan_s01.fbx
        // — deep blackened iron blade, dark wrapped hilt, razor-narrow bevel highlight, never washed out gray/white.
        Pass
        {
            Name "HassanDirk"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            ZTest [_ZTest]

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
                float4 _EdgeTint;
                float4 _BoostTint;
                float4 _GhostColor;
                float _Boosted;
                float _Phase;
                float _OutlineWidth;
                float _GhostMode;
                float _ClipHilt;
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

                float ndl = saturate(dot(N, L) * 0.5 + 0.5);
                float ndv = saturate(abs(dot(N, V)));
                float ndh = saturate(dot(N, H));
                float fresnel = pow(saturate(1.0 - ndv), 2.8);

                if (_GhostMode > 0.5)
                {
                    clip(bladeMask - _ClipHilt);
                    float ghostEdge = smoothstep(0.68, 0.98, edgeMask) * bladeMask;
                    float ghostSheen = saturate(0.38 + fresnel * 0.95 + ghostEdge * 0.75);
                    float3 ghostRgb = _GhostColor.rgb * lerp(0.55, 1.45, ghostSheen);
                    float ghostAlpha = saturate(_GhostColor.a * lerp(0.62, 1.18, saturate(fresnel + ghostEdge * 0.65)));
                    return half4(ghostRgb, ghostAlpha);
                }

                // Authentic matte-black forged Hassan dirk matching hassan_s01.fbx's HeroLit appearance:
                // keep the blackened steel blade jet-dark (~0.02..0.09) with textured scratches & dark wrapped grip.
                float3 darkAlbedo = pow(max(albedo, 0.002), 1.35) * 0.65;
                float ramp = smoothstep(0.16, 0.86, ndl);

                // Wrapped dark slate-charcoal grip & pommel
                float3 hiltLit = darkAlbedo * lerp(float3(0.45, 0.44, 0.52), float3(1.00, 0.98, 1.06), ramp);

                // Matte blackened iron blade: deep jet-black body, crisp dark-gunmetal bevel strictly along the cutting edge
                float razorEdge = smoothstep(0.74, 0.98, edgeMask);
                float3 bladeBase = lerp(darkAlbedo * 0.48, darkAlbedo * 1.18 + float3(0.028, 0.032, 0.038), razorEdge);
                float3 bladeLit = bladeBase * lerp(float3(0.42, 0.44, 0.50), float3(1.02, 1.06, 1.12), ramp);

                float3 lit = lerp(hiltLit, bladeLit, bladeMask);

                // Tight specular catchlight strictly along the sharpened bevel (keeps flat face deep black!)
                float spec = pow(ndh, 64.0) * (0.20 + 0.55 * razorEdge);
                lit += float3(0.68, 0.74, 0.84) * spec * bladeMask;

                // Subtle hairline glint sliding down the black edge
                float sweep = frac(_Phase * 0.50);
                float glint = exp(-pow((tipT - sweep) * 11.0, 2.0)) * bladeMask * razorEdge;
                lit += float3(0.62, 0.70, 0.82) * glint * lerp(0.24, 0.48, night);

                // Night silhouette rim (so jet-black dirk pops on dark asphalt while staying jet-black inside),
                // and desert-gold edge sheen when accelerated to LVL 2 through HassanE Cloak Vortex.
                float3 activeRim = lerp(_EdgeTint.rgb, _BoostTint.rgb, saturate(_Boosted));
                float rimMask = fresnel * lerp(0.08, 0.52, night) + razorEdge * bladeMask * (0.35 + 0.65 * tipT) * lerp(0.05, 0.55, _Boosted);
                lit += activeRim * rimMask;

                return half4(lit, 1.0);
            }
            ENDHLSL
        }

        // Pass 1 (SRPDefaultUnlit): Ultra-thin silhouette ink border
        Pass
        {
            Name "HassanDirkOutline"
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
                float4 _EdgeTint;
                float4 _BoostTint;
                float4 _GhostColor;
                float _Boosted;
                float _Phase;
                float _OutlineWidth;
                float _GhostMode;
                float _ClipHilt;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings VertOutline(Attributes IN)
            {
                Varyings OUT;
                float3 expanded = IN.positionOS.xyz + SafeNormalize(IN.normalOS) * _OutlineWidth;
                OUT.positionCS = TransformObjectToHClip(expanded);
                return OUT;
            }

            half4 FragOutline(Varyings IN) : SV_Target
            {
                clip(0.5 - _GhostMode);
                return half4(_RimInkColor.rgb, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
