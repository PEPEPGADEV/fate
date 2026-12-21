Shader "Fbt/KiraBubble"
{
    Properties
    {
        _IridescenceTex ("Iridescent Soap Swirl", 2D) = "white" {}
        _BaseColor ("Bubble Tint", Color) = (0.72, 0.95, 1.0, 0.94)
        _CoreColor ("Bomb Core Tint", Color) = (1.0, 0.34, 0.86, 1.0)
        // _BubbleParams = (phase, wobbleAmp, vacuumMix, launchPulse)
        _BubbleParams ("Phase, Wobble, Vacuum, Launch", Vector) = (0, 0.04, 0, 0)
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
            Name "KiraStrayCatBubble"
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_IridescenceTex);
            SAMPLER(sampler_IridescenceTex);

            float _MapNightShare;

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _CoreColor;
                float4 _BubbleParams;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 normalOS : TEXCOORD3;
                float2 uv : TEXCOORD0;
                float fogFactor : TEXCOORD4;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                float phase = _BubbleParams.x;
                float wobble = _BubbleParams.y;
                float3 p = IN.positionOS.xyz;
                float3 n = normalize(IN.normalOS);

                float w1 = sin(p.x * 9.0 + phase * 3.8) * cos(p.y * 8.5 - phase * 3.1);
                float w2 = sin(p.z * 11.0 - phase * 4.4 + p.y * 6.0);
                p += n * ((w1 * 0.65 + w2 * 0.35) * wobble);

                float3 posWS = TransformObjectToWorld(p);
                OUT.posWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = normalize(TransformObjectToWorldNormal(n));
                OUT.normalOS = n;
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float phase = _BubbleParams.x;
                float vacuum = saturate(_BubbleParams.z);
                float launch = saturate(_BubbleParams.w);
                float night = saturate(_MapNightShare);

                float3 n = normalize(IN.normalWS);
                float3 viewDir = normalize(_WorldSpaceCameraPos - IN.posWS);
                float ndotv = saturate(dot(n, viewDir));

                // Crystal-clear glassy 3D soap sphere with rich rainbow iridescence across the curve & razor-crisp rim!
                float fresnel = pow(1.0 - ndotv, 2.25);
                float thinRim = exp(-pow((ndotv - 0.18) / 0.16, 2.0));

                // Swirling soap-film rainbow iridescence from btd_eye02.png + analytic interference bands.
                float2 swirlUv = IN.normalOS.xy * 0.48 + float2(phase * 0.08, -phase * 0.06);
                half3 soap = SAMPLE_TEXTURE2D(_IridescenceTex, sampler_IridescenceTex, swirlUv).rgb;
                float3 film = 0.52 + 0.48 * cos(float3(0.0, 2.09, 4.18) + ndotv * 7.0 + phase * 1.6 + IN.normalOS.y * 3.0);
                float3 iridCol = lerp(soap * 1.12, film, 0.50);

                // Two razor-crisp curved anime window reflections on the glassy bubble surface!
                float3 h1 = normalize(normalize(float3(-0.36, 0.80, 0.46)) + viewDir);
                float3 h2 = normalize(normalize(float3(0.56, 0.42, -0.70)) + viewDir);
                float specSharp1 = smoothstep(0.950, 0.990, dot(n, h1));
                float specGlow1  = pow(saturate(dot(n, h1)), 30.0) * 0.46;
                float specSharp2 = smoothstep(0.962, 0.994, dot(n, h2)) * 0.68;

                // Delicate compressed-air refraction spark at dead center (tiny pinpoint gem — keeps bubble glassy transparent!).
                float tinyCore = pow(ndotv, 26.0) * (0.10 + vacuum * 0.30 + launch * 0.10);
                float pulse = 0.82 + 0.18 * sin(phase * (6.0 + vacuum * 9.0));
                float3 coreTint = lerp(float3(0.70, 1.25, 1.75), _CoreColor.rgb * 1.05, saturate(0.25 + vacuum * 0.75));

                // Crisp dark-teal / royal-violet outer refractive contour so the transparent bubble pops in bright daylight!
                float3 contourCol = lerp(float3(0.06, 0.24, 0.42), float3(0.26, 0.04, 0.42), vacuum);
                float contourMask = smoothstep(0.68, 0.93, 1.0 - ndotv) * lerp(0.80, 0.28, night);

                float3 tintCol = lerp(_BaseColor.rgb, float3(0.76, 0.32, 0.98), vacuum * 0.68);
                float3 rimRgb = (iridCol * 0.90 + tintCol * 0.62) * (0.12 + fresnel * 1.48 + thinRim * 0.72)
                    + coreTint * (tinyCore * pulse)
                    + float3(1.90, 2.12, 2.32) * (specSharp1 * 1.15 + specGlow1 + specSharp2);

                float vis = saturate(_BaseColor.a);
                // Glassy soap-film translucency: subtle iridescent body tint + crisp contour + anime window highlights!
                float cover = saturate((0.09 + fresnel * 0.48 + contourMask * 0.64 + specSharp1 * 0.56 + tinyCore * 0.14) * vis);
                float3 premulRgb = (contourCol * contourMask * 0.56 + rimRgb * (0.10 + fresnel * 0.86 + thinRim * 0.50 + specSharp1 + specSharp2 * 0.7 + tinyCore * 0.45)) * vis;
                premulRgb = MixFogColor(premulRgb, unity_FogColor.rgb * cover, IN.fogFactor);
                return half4(premulRgb, cover);
            }
            ENDHLSL
        }
    }
}
