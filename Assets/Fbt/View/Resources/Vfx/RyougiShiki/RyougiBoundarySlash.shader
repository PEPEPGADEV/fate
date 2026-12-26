Shader "Fbt/RyougiBoundarySlash"
{
    Properties
    {
        _MainTex ("Brush Slash Texture", 2D) = "white" {}
        _NoiseTex ("Erosion Noise Texture", 2D) = "white" {}
        _ColorCore ("Core HDR Color", Color) = (2.6, 2.55, 2.35, 1.0)
        _ColorMid ("Mid HDR Color", Color) = (1.55, 1.22, 0.58, 1.0)
        _ColorEdge ("Edge HDR Color", Color) = (1.65, 0.24, 0.20, 1.0)
        // _Params = (Time, Progress01, Intensity, Mode: 0=SlashArc, 1=AuspiciousCloud, 2=MandalaHalo/SilkThread)
        _Params ("Time, Progress01, Intensity, Mode", Vector) = (0, 0.35, 1, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+35"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "RyougiBoundarySlash"
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);  SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _ColorCore;
                float4 _ColorMid;
                float4 _ColorEdge;
                float4 _Params;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float t = _Params.x;
                float prog = saturate(_Params.y);
                float intensity = max(0.0, _Params.z);
                float mode = _Params.w;
                float2 uv = IN.uv;

                if (mode > 0.5 && mode < 1.5)
                {
                    // Mode 1: Serene auspicious Buddhist silk-clouds (Zuiun) cradling Void Shiki's lower kimono
                    float n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(uv.x * 2.0 - t * 0.020, uv.y * 1.15)).r;
                    float n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(uv.x * 4.2 + t * 0.014, uv.y * 1.8 + 0.35)).r;
                    float wisp = saturate(n1 * 0.62 + n2 * 0.42);

                    float horizFade = smoothstep(0.0, 0.28, uv.x) * (1.0 - smoothstep(0.72, 1.0, uv.x));
                    float vertFade = smoothstep(0.0, 0.36, uv.y) * pow(1.0 - uv.y, 1.50);
                    float a = saturate(horizFade * vertFade * (0.34 + 0.66 * wisp) * intensity * IN.color.a);
                    if (a <= 0.002) discard;

                    float3 col = lerp(_ColorEdge.rgb, _ColorMid.rgb, smoothstep(0.28, 0.80, wisp));
                    col = lerp(col, _ColorCore.rgb, smoothstep(0.74, 0.98, wisp) * 0.36);
                    return half4(col * IN.color.rgb, a);
                }

                if (mode >= 2.5)
                {
                    // Mode 3: Chokushi no Magan (Mystic Eyes of Death Perception) crisp jewel iris & icy razor glint
                    // High-contrast sapphire-cyan outer ring + glowing turquoise iris + crisp white horizontal razor flare!
                    float2 p = uv * 2.0 - 1.0;
                    float stretch = lerp(1.0, 2.3, prog);
                    float r = length(p);

                    float irisRim = exp(-pow((r - 0.22) * 14.0, 2.0)) * 0.92;
                    float irisFill = exp(-r * r * 26.0);
                    float pupilSpark = exp(-r * r * 110.0);
                    // Crisp horizontal icy-cyan anamorphic anime eye-glint stretching across her gaze on eye-lock & climax
                    float hGlint = exp(-abs(p.y) * 34.0) * exp(-abs(p.x) * (3.0 / stretch)) * (0.46 + 1.00 * prog);
                    float vGlint = exp(-abs(p.x) * 28.0) * exp(-abs(p.y) * 7.5) * (0.25 + 0.45 * prog);

                    float pulse = 0.92 + 0.08 * sin(t * 7.0);
                    float a = saturate((irisRim * 0.85 + irisFill * 0.95 + hGlint * 0.95 + vGlint * 0.42) * intensity * pulse * IN.color.a);
                    if (a <= 0.004) discard;

                    float3 col = lerp(_ColorEdge.rgb, _ColorMid.rgb, saturate(irisFill * 0.90 + hGlint * 0.95));
                    col = lerp(col, _ColorCore.rgb, saturate(pupilSpark * 1.40 + hGlint * 0.48 * prog));
                    return half4(col * IN.color.rgb, a);
                }

                if (mode >= 1.5)
                {
                    // Mode 2: Delicate Katana Aura & Fate Threads
                    float flow = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(uv.x * 2.4 - t * 1.05, uv.y * 1.2)).r;
                    float across = abs(uv.y * 2.0 - 1.0);
                    float endTaper = smoothstep(0.0, 0.14, uv.x) * (1.0 - smoothstep(0.86, 1.0, uv.x));
                    float core = exp(-across * across * 36.0);
                    float mid = exp(-across * 4.8) * (0.55 + 0.50 * flow);
                    float a = saturate((core * 1.05 + mid * 0.56) * endTaper * intensity * IN.color.a);
                    if (a <= 0.003) discard;

                    float3 col = lerp(_ColorEdge.rgb, _ColorMid.rgb, smoothstep(0.14, 0.68, mid));
                    col = lerp(col, _ColorCore.rgb, saturate(core * 1.25));
                    return half4(col * IN.color.rgb, a);
                }

                // Mode 0: Stark Sumi-Ink / Arterial Crimson / Blinding White Katana Cleave (razor-readable against white expanse!)
                float brush = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, float2(uv.x, uv.y)).r;
                float streakA = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(uv.x * 2.2 - prog * 0.55, uv.y * 5.2)).r;
                float streakB = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(uv.x * 5.2 - prog * 1.05, uv.y * 2.4 + 0.4)).r;
                float fibers = saturate(pow(streakA * 0.62 + streakB * 0.58, 1.35));

                float headU = smoothstep(0.0, 0.22, prog);
                float headMask = 1.0 - smoothstep(headU - 0.10, headU + 0.025, uv.x);
                float tailCut = smoothstep(0.20, 0.98, prog);
                float tailMask = smoothstep(tailCut * 0.85 - 0.22, tailCut * 0.85 + 0.12, uv.x);

                float leadingEdge = exp(-pow((uv.y - 0.86) * 24.0, 2.0));
                float innerAura = exp(-pow((uv.y - 0.70) * 7.2, 2.0)) * (0.44 + 0.56 * fibers);
                float bristleWake = smoothstep(0.06, 0.82, uv.y) * (1.0 - smoothstep(0.86, 0.99, uv.y)) * fibers * (0.50 + 0.50 * brush);

                float erodeThresh = lerp(0.12, 0.92, smoothstep(0.22, 1.0, prog));
                float wakeEroded = smoothstep(erodeThresh - 0.18, erodeThresh + 0.16, bristleWake);
                float tipTaper = smoothstep(0.0, 0.08, uv.x) * (1.0 - smoothstep(0.90, 1.0, uv.x));
                float fadeOut = 1.0 - smoothstep(0.62, 1.0, prog);

                float alpha = saturate((leadingEdge * 1.12 + innerAura * 0.78 + wakeEroded * 0.85) * headMask * tailMask * tipTaper * fadeOut * intensity * IN.color.a);
                if (alpha <= 0.003) discard;

                float3 col = lerp(_ColorEdge.rgb, _ColorMid.rgb, smoothstep(0.26, 0.78, uv.y));
                col = lerp(col, _ColorCore.rgb, saturate(leadingEdge * 1.45 + innerAura * 0.38));

                return half4(col * IN.color.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
