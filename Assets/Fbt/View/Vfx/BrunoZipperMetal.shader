// 2-pass JoJo anime cel-metallic gold shader for 3D sculpted Sticky Fingers zipper teeth & medallion pull tab:
//   Pass 0 (SRPDefaultUnlit, Cull Front): Crisp hand-inked manga outline extruded along vertex normals
//   Pass 1 (UniversalForward, Cull Back): 3-band stylized metallic gold cel shading + specular + crease AO + zip glint
Shader "Fbt/BrunoZipperMetal"
{
    Properties
    {
        _GoldHighlight ("Gold Highlight", Color) = (1.00, 0.94, 0.58, 1)
        _GoldMid ("Gold Midtone", Color) = (0.94, 0.68, 0.12, 1)
        _GoldShadow ("Gold Shadow", Color) = (0.48, 0.25, 0.04, 1)
        _RimTint ("Stand Cobalt Rim Tint", Color) = (0.42, 0.78, 1.00, 1)
        _InkColor ("Outline Ink Color", Color) = (0.07, 0.04, 0.07, 1)
        _OutlineWidth ("Outline Width (m)", Range(0.0, 0.03)) = 0.0052
        [HDR] _FlashColor ("Slider Zip Flash", Color) = (2.6, 2.0, 0.65, 1)
        _FlashIntensity ("Flash Intensity", Range(0.0, 2.5)) = 0.0
        _SliderU ("Slider U", Range(-0.2, 1.2)) = 0.75
        _Alpha ("Alpha", Range(0.0, 1.0)) = 1.0
        _IgnoreFow ("Ignore FoW", Float) = 0.0
        _FowOffset ("FoW World Offset", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+22"
            "IgnoreProjector" = "True"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        TEXTURE2D(_FbtFowTex);
        SAMPLER(sampler_FbtFowTex);
        float4 _FbtFowBounds;
        float4 _FbtFowTexelSize;
        float _FbtFowEnabled;

        CBUFFER_START(UnityPerMaterial)
            float4 _GoldHighlight;
            float4 _GoldMid;
            float4 _GoldShadow;
            float4 _RimTint;
            float4 _InkColor;
            float _OutlineWidth;
            float4 _FlashColor;
            float _FlashIntensity;
            float _SliderU;
            float _Alpha;
            float _IgnoreFow;
            float4 _FowOffset;
        CBUFFER_END

        float SampleZipperFow(float3 posWS)
        {
            if (_IgnoreFow > 0.5 || _FbtFowEnabled < 0.5) return 1.0;
            float3 samplePos = posWS + _FowOffset.xyz;
            float2 fowUV = saturate((samplePos.xz * 100.0 - _FbtFowBounds.xy) * _FbtFowBounds.zw);
            float vis = SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, fowUV, 0).r;
            return smoothstep(0.08, 0.60, vis);
        }
        ENDHLSL

        // Pass 0: Crisp JoJo hand-inked dark contour outline
        Pass
        {
            Name "BrunoZipperInkOutline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            ZTest LEqual
            Cull Front
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertOutline
            #pragma fragment FragOutline

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float alpha : TEXCOORD1;
            };

            Varyings VertOutline(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                // Gently scale outline with camera distance so teeth stay crisp in MOBA zoom without bloating up close
                float camDist = length(_WorldSpaceCameraPos - posWS);
                float distScale = clamp(camDist * 0.11, 0.55, 1.85);
                // Vertex color B scales outline thickness per part (0.55 on teeth, 1.05 on medallion pull)
                float partScale = lerp(0.55, 1.15, IN.color.b);
                posWS += nWS * (_OutlineWidth * distScale * partScale);
                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.alpha = IN.color.a * _Alpha;
                return OUT;
            }

            half4 FragOutline(Varyings IN) : SV_Target
            {
                float fow = SampleZipperFow(IN.positionWS);
                float a = IN.alpha * fow;
                if (a <= 0.05) discard;
                return half4(_InkColor.rgb, saturate(a));
            }
            ENDHLSL
        }

        // Pass 1: Cel-metallic JoJo gold body
        Pass
        {
            Name "BrunoZipperGoldLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            ZTest LEqual
            Cull Back
            Offset -2, -2

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertLit
            #pragma fragment FragLit

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv0 : TEXCOORD0;
                float4 color : COLOR; // r = baked crevice AO, g = seam u, b = outline scale, a = fade
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv0 : TEXCOORD2;
                float4 color : COLOR;
            };

            Varyings VertLit(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                OUT.uv0 = IN.uv0;
                OUT.color = IN.color;
                return OUT;
            }

            half4 FragLit(Varyings IN) : SV_Target
            {
                float fow = SampleZipperFow(IN.positionWS);
                float alpha = IN.color.a * _Alpha * fow;
                if (alpha <= 0.04) discard;

                float3 n = normalize(IN.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                Light mainLight = GetMainLight();
                // Blend real sun direction with a steady top-front key light so gold always pops even in night Fuyuki
                float3 keyDir = normalize(lerp(normalize(float3(0.35, 0.85, -0.40)), mainLight.direction, 0.55));
                float ndl = dot(n, keyDir);

                // Baked bevel/medallion crevice AO in vertex color R
                float ao = saturate(IN.color.r);
                float lit = ndl * 0.55 + 0.45;
                lit *= lerp(0.58, 1.08, ao);

                // Crisp JoJo 3-band cel-gold ramp (warm bronze shadow -> rich gold -> bright cream highlight)
                float bandMid = smoothstep(0.32, 0.44, lit);
                float bandHi  = smoothstep(0.76, 0.86, lit);
                float3 col = lerp(_GoldShadow.rgb, _GoldMid.rgb, bandMid);
                col = lerp(col, _GoldHighlight.rgb, bandHi * 0.82);

                // Sharp stylized metallic specular band (anime cel metal shine!)
                float3 hVec = normalize(keyDir + v);
                float ndh = saturate(dot(n, hVec));
                float spec = smoothstep(0.86, 0.93, ndh) * (0.45 + 0.55 * ao);
                col += _GoldHighlight.rgb * spec * 0.72;

                // Subtle Sticky Fingers sky-blue rim glint on silhouette edges + dark manga ink crease at grazing back-edge
                float fresnel = pow(1.0 - saturate(dot(n, v)), 2.8);
                col += _RimTint.rgb * fresnel * 0.24 * bandMid;

                // Warm metallic bounce from main light tint (clamped so night scenes stay rich gold, never grey)
                float3 lightTint = clamp(mainLight.color.rgb, float3(0.75, 0.72, 0.78), float3(1.25, 1.22, 1.15));
                col *= lerp(float3(1.0, 1.0, 1.0), lightTint, 0.35);

                // Slider-throat energy glint right as teeth separate!
                float dSlider = abs(IN.color.g - _SliderU);
                float flash = exp(-dSlider * dSlider / 0.008) * _FlashIntensity;
                col += _FlashColor.rgb * flash * 0.55;

                return half4(col, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
