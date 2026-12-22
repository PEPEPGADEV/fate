Shader "Fbt/KiraBubble"
{
    Properties
    {
        _IridescenceTex ("Iridescent Soap Swirl", 2D) = "white" {}
        _BaseColor ("Bubble Tint", Color) = (0.76, 0.96, 1.0, 0.94)
        _CoreColor ("Bomb Core Tint", Color) = (1.0, 0.34, 0.86, 1.0)
        // _BubbleParams = (phase, wobbleAmp, vacuumMix, launchPulse)
        _BubbleParams ("Phase, Wobble, Vacuum, Launch", Vector) = (0, 0.008, 0, 0)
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
                float3 normalVS : TEXCOORD3;
                float3 normalOS : TEXCOORD4;
                float fogFactor : TEXCOORD5;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                float phase = _BubbleParams.x;
                // Keep deformation subtle so the air bomb always reads as a crisp glass sphere (never blocky).
                float wobble = min(_BubbleParams.y, 0.014);
                float3 p = IN.positionOS.xyz;
                float3 n = normalize(IN.normalOS);

                float wave = sin(n.x * 3.1 + phase * 2.6) * cos(n.y * 2.8 - phase * 2.1)
                           + 0.45 * sin(n.z * 3.4 + phase * 3.2 - n.y * 2.2);
                p += n * (wave * wobble);

                float3 posWS = TransformObjectToWorld(p);
                float3 normalWS = normalize(TransformObjectToWorldNormal(n));
                OUT.posWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = normalWS;
                OUT.normalVS = normalize(mul((float3x3)UNITY_MATRIX_V, normalWS));
                OUT.normalOS = n;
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
                float rim = 1.0 - ndotv;

                // View-space disk coords for clean curved anime glass highlights independent of world spin.
                float3 nv = normalize(IN.normalVS);
                float2 disk = nv.xy;
                float diskR = length(disk);
                float2 diskDir = disk / max(0.001, diskR);

                // Crystal-clear Fresnel soap-film envelope: near-invisible glassy interior, luminous curved limb.
                float fresnel = pow(rim, 2.35);
                float meniscus = exp(-pow((rim - 0.80) / 0.12, 2.0));
                float innerAirRing = exp(-pow((rim - 0.56) / 0.16, 2.0)) * 0.24;

                // Thin-film soap interference spectrum (aqua -> pearl -> orchid -> pale gold) flowing along the rim.
                float2 swirlUv = IN.normalOS.xy * 0.42 + float2(phase * 0.06, -phase * 0.045);
                half3 soapTex = SAMPLE_TEXTURE2D(_IridescenceTex, sampler_IridescenceTex, swirlUv).rgb;
                float filmPhase = ndotv * 5.2 + IN.normalOS.y * 1.9 + IN.normalOS.x * 1.1 + phase * 1.15;
                float3 filmSpectrum = 0.54 + 0.46 * cos(float3(0.0, 2.094, 4.188) + filmPhase);
                float3 irid = lerp(filmSpectrum, soapTex * 1.18, 0.46);
                irid = lerp(irid, lerp(float3(0.56, 0.98, 1.12), float3(1.10, 0.56, 1.06), 0.38), 0.30);

                // Sleek curved anime crescent glass reflection (upper-left arc) + tiny crisp pinpoint glint + lower-right bounce arc.
                float upperArcAngle = smoothstep(0.56, 0.94, dot(diskDir, normalize(float2(-0.62, 0.78))));
                float upperArcBand = exp(-pow((diskR - 0.64) / 0.058, 2.0));
                float upperCrescent = upperArcBand * upperArcAngle * smoothstep(0.92, 0.72, diskR);

                float2 glintDelta = disk - float2(-0.34, 0.44);
                float pinpointGlint = exp(-dot(glintDelta, glintDelta) * 145.0) * 0.92;

                float lowerArcAngle = smoothstep(0.64, 0.95, dot(diskDir, normalize(float2(0.60, -0.80))));
                float lowerCrescent = exp(-pow((diskR - 0.68) / 0.070, 2.0)) * lowerArcAngle * 0.44;

                // Delicate swirling pressurized air wisps inside the curved glass (intensifies to violet vortex for Stray Cat Vacuum).
                float swirlAng = atan2(disk.y, disk.x + 1e-5) + diskR * (3.6 + vacuum * 4.2) - phase * (2.2 + vacuum * 5.5);
                float airWisps = pow(0.5 + 0.5 * sin(swirlAng * 2.0), 4.0) * smoothstep(0.18, 0.66, diskR) * smoothstep(0.95, 0.68, diskR);
                float wispGain = 0.14 + launch * 0.24 + vacuum * 0.68;

                float3 tintCol = lerp(_BaseColor.rgb, float3(0.76, 0.34, 1.02), vacuum * 0.72);
                float3 wispCol = lerp(float3(0.84, 1.26, 1.48), _CoreColor.rgb * 1.18, saturate(0.15 + vacuum * 0.85));

                // Razor-fine refractive dark-indigo/plum ink rim so clear air bombs pop unmistakably in bright daylight!
                float3 inkRimCol = lerp(float3(0.05, 0.20, 0.38), float3(0.28, 0.05, 0.42), vacuum);
                float inkRim = smoothstep(0.76, 0.95, rim) * lerp(0.86, 0.30, night);
                float outerSoftClip = 1.0 - smoothstep(0.975, 1.0, diskR);

                float3 rimGlow = (irid * 0.88 + tintCol * 0.56) * (fresnel * 1.12 + meniscus * 0.84 + innerAirRing)
                    + wispCol * (airWisps * wispGain)
                    + float3(1.55, 1.88, 2.15) * (upperCrescent * 1.15 + pinpointGlint + lowerCrescent)
                    + float3(0.90, 1.45, 1.75) * (launch * meniscus * 0.75);

                // Subtle Killer Queen violet heart-spark only on Vacuum Shot so normal bubbles stay glass-clear.
                float vacCore = vacuum * exp(-diskR * diskR * 12.0) * (0.55 + 0.25 * sin(phase * 12.0));
                rimGlow += _CoreColor.rgb * (vacCore * 1.25);

                float vis = saturate(_BaseColor.a) * outerSoftClip;
                float cover = saturate((0.035 + fresnel * 0.32 + meniscus * 0.24 + inkRim * 0.68 + upperCrescent * 0.36 + pinpointGlint * 0.32 + vacCore * 0.34) * vis);
                float3 premulRgb = (inkRimCol * (inkRim * 0.64) + rimGlow * (0.28 + fresnel * 0.72 + meniscus * 0.42 + upperCrescent * 0.55 + vacCore * 0.65)) * vis;
                premulRgb = MixFogColor(premulRgb, unity_FogColor.rgb * cover, IN.fogFactor);
                return half4(premulRgb, cover);
            }
            ENDHLSL
        }
    }
}
