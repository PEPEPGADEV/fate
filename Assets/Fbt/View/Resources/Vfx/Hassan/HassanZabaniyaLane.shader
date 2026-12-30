Shader "Fbt/HassanZabaniyaLane"
{
    Properties
    {
        _VeinTex ("Arterial Vein Noise (Authored)", 2D) = "gray" {}
        _SwirlTex ("Curse Swirl Noise (Authored)", 2D) = "gray" {}
        _DarkColor ("Obsidian Miasma Color", Color) = (0.045, 0.005, 0.015, 1)
        [HDR] _CrimsonColor ("Arterial Crimson HDR", Color) = (1.72, 0.07, 0.16, 1)
        [HDR] _HotColor ("Lance Peak HDR", Color) = (2.55, 0.42, 0.30, 1)
        _Charge ("Cast Charge (0..1)", Range(0.0, 1.0)) = 0.0
        _Clock ("Clock", Float) = 0.0
        _Alpha ("Master Alpha", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+20"
            "IgnoreProjector" = "True"
        }

        // Ground-draped steerable Zabaniya aim corridor:
        // swirling obsidian-crimson miasma floor wash (clean daytime contrast, zero horizontal striping),
        // pulsing glowing arterial vein web racing forward, organic crimson border rails,
        // and a spearhead charge wave converging toward launch.
        Pass
        {
            Name "HassanZabaniyaLane"
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -2, -2

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _MapNightShare;

            TEXTURE2D(_VeinTex);  SAMPLER(sampler_VeinTex);
            TEXTURE2D(_SwirlTex); SAMPLER(sampler_SwirlTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _DarkColor;
                float4 _CrimsonColor;
                float4 _HotColor;
                float _Charge;
                float _Clock;
                float _Alpha;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0; // x = 0 (caster) .. 1 (max range), y = 0 .. 1 across width
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float fogFactor   : TEXCOORD1;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float u = saturate(IN.uv.x);
                float v = saturate(IN.uv.y);
                float vAbs = abs(v * 2.0 - 1.0); // 0 center .. 1 outer border
                float night = saturate(_MapNightShare);
                float charge = saturate(_Charge);

                // Smooth entry right ahead of Hassan and sharp spearhead fade at max range
                float startFade = smoothstep(0.0, 0.07, u);
                float endFade = smoothstep(1.0, 0.85, u);
                float lengthEnv = startFade * endFade;

                // Tapered spearhead contour near the far end so the corridor reads like a cursed thrust
                float tipWidth = lerp(1.0, 0.28, smoothstep(0.74, 1.0, u));
                float vNorm = vAbs / max(0.18, tipWidth);
                float widthMask = smoothstep(1.02, 0.80, vNorm);
                if (widthMask <= 0.001) discard;

                // Organic swirling smoke + arterial capillary veins streaming forward (zero horizontal striping!)
                float flow = _Clock * lerp(1.35, 2.55, charge);
                float swirlA = SAMPLE_TEXTURE2D(_SwirlTex, sampler_SwirlTex, float2(u * 2.1 - flow * 0.52, v * 1.15 + 0.11)).r;
                float swirlB = SAMPLE_TEXTURE2D(_SwirlTex, sampler_SwirlTex, float2(u * 3.4 - flow * 0.88, (1.0 - v) * 1.55 + 0.47)).r;
                float veinsA = SAMPLE_TEXTURE2D(_VeinTex, sampler_VeinTex, float2(u * 2.8 - flow * 0.95, v * 1.35 + (swirlA - 0.5) * 0.18)).r;
                float veinsB = SAMPLE_TEXTURE2D(_VeinTex, sampler_VeinTex, float2(u * 4.6 - flow * 1.45, (1.0 - v) * 1.85 + 0.29)).r;
                float miasma = swirlA * 0.55 + swirlB * 0.45;
                float veins = max(veinsA, veinsB * 0.72);

                // 1) Deep swirling obsidian-ink floor shadow (crisp read on bright sunlit concrete)
                float bodyDensity = smoothstep(0.16, 0.78, miasma * 0.82 + veinsA * 0.28) * (0.48 + 0.52 * (1.0 - vNorm * 0.60));
                float darkAlpha = bodyDensity * widthMask * lengthEnv * lerp(0.54, 0.24, night) * lerp(0.75, 1.0, charge) * _Alpha;

                // 2) Twin organic crimson arterial border rails subtly warped by swirling smoke
                float railWave = (swirlA - 0.5) * 0.095;
                float railDist = abs(vNorm - (0.86 + railWave));
                float rails = exp(-pow(railDist / lerp(0.052, 0.072, charge), 2.0)) * smoothstep(0.14, 0.72, miasma + 0.36);

                // 3) Glowing arterial vein web pulsing along the corridor interior
                float veinGlow = smoothstep(0.42, 0.86, veins) * smoothstep(0.95, 0.22, vNorm) * (0.34 + 0.52 * charge);

                // 4) Forward-surging cursed chevrons + focused lance charge wave sweeping caster -> tip
                float chevronPos = frac(u * 3.0 - _Clock * 2.7 - vNorm * 0.26);
                float chevron = smoothstep(0.0, 0.09, chevronPos) * smoothstep(0.32, 0.07, chevronPos)
                    * smoothstep(0.92, 0.30, vNorm) * smoothstep(0.20, 0.75, miasma + 0.25);

                float surgeHead = smoothstep(charge + 0.14, charge - 0.03, u) * smoothstep(max(0.0, charge - 0.32), charge, u);
                float surgeGlow = surgeHead * (0.45 + 0.55 * (1.0 - vNorm * 0.50)) * (0.58 + 0.42 * veins);

                // Tip focal spearhead glow
                float tipFocus = smoothstep(0.72, 0.94, u) * exp(-pow(vNorm / 0.35, 2.0)) * (0.30 + 0.70 * charge);

                float glowStrength = saturate(rails * 0.95 + veinGlow * 0.65 + chevron * 0.38 + surgeGlow * 0.82 + tipFocus * 0.75)
                    * widthMask * lengthEnv;
                float glowAlpha = glowStrength * lerp(0.74, 0.92, max(night, charge)) * _Alpha;

                float hotFactor = saturate(surgeGlow * 0.72 + tipFocus * 0.65 + rails * charge * 0.50 + veinGlow * 0.35);
                float3 glowCol = lerp(_CrimsonColor.rgb, _HotColor.rgb, hotFactor);
                float nightBoost = lerp(1.00, 0.82, night);

                float3 premulRgb = _DarkColor.rgb * darkAlpha + glowCol * glowAlpha * nightBoost;
                float outAlpha = saturate(darkAlpha + glowAlpha * lerp(0.42, 0.28, night));

                if (outAlpha < 0.004 && dot(premulRgb, premulRgb) < 1e-5) discard;
                premulRgb = MixFogColor(premulRgb, unity_FogColor.rgb * outAlpha, IN.fogFactor);
                return half4(premulRgb, outAlpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
