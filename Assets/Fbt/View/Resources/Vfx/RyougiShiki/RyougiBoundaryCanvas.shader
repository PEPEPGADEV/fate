Shader "Fbt/RyougiBoundaryCanvas"
{
    Properties
    {
        _SlashTex ("Dry-Brush Sumi-e Slash Texture", 2D) = "white" {}
        _NoiseTex ("Ink Bristle & Washi Grain Texture", 2D) = "white" {}
        // _CanvasParams = (Time, Progress01, Alpha, Mode: 0=2DAccentFrame, 1=SumiInkCut, 2=ReturnWhiteBloom)
        _CanvasParams ("Time, Progress01, Alpha, Mode", Vector) = (0, 0, 0, 0)
        // _Extra = (EyeStrip01, StripMinV, StripMaxV, ApexGlint01)
        _Extra ("EyeStrip01, StripMinV, StripMaxV, ApexGlint01", Vector) = (0, 0.56, 0.88, 0)
        // _GlintUV = (CenterU, CenterV, Stretch, Unused)
        _GlintUV ("GlintU, GlintV, Stretch, Unused", Vector) = (0.5, 0.72, 1.0, 0)
        _PaperColor ("Warm Rice-Paper White (sRGB)", Color) = (0.996, 0.988, 0.968, 1.0)
        _InkColor ("Sumi-e Black Ink (sRGB)", Color) = (0.045, 0.040, 0.045, 1.0)
        _AccentColor ("Subtle Vermilion Glint (sRGB)", Color) = (0.80, 0.12, 0.16, 1.0)
        _MysticCyan ("Mystic Eye Cyan (sRGB)", Color) = (0.20, 0.86, 1.00, 1.0)
        _Aspect ("Viewport Aspect", Float) = 1.7778
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+60"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "RyougiBoundaryCanvas"
            Cull Off
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_SlashTex); SAMPLER(sampler_SlashTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _CanvasParams;
                float4 _Extra;
                float4 _GlintUV;
                float4 _PaperColor;
                float4 _InkColor;
                float4 _AccentColor;
                float4 _MysticCyan;
                float _Aspect;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            float3 SrgbToLin(float3 c)
            {
                return pow(max(c, 0.0), 2.2);
            }

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float t = _CanvasParams.x;
                float prog = saturate(_CanvasParams.y);
                float alpha = saturate(_CanvasParams.z);
                int mode = (int)round(_CanvasParams.w);
                if (alpha <= 0.002) discard;

                float2 uv = IN.uv;
                float aspect = max(1.0, _Aspect);

                float3 paperLin = SrgbToLin(_PaperColor.rgb) * 1.72;
                float3 inkLin = SrgbToLin(_InkColor.rgb);
                float3 accentLin = SrgbToLin(_AccentColor.rgb) * 1.28;
                float3 cyanLin = SrgbToLin(_MysticCyan.rgb) * 1.50;

                // Mode 0: 2D Anime Cut-In Panel Lines (Act II Mystic Eyes Strip!) + Act III-b Razor Blade-Apex Glint!
                if (mode == 0)
                {
                    float eyeStrip = saturate(_Extra.x);
                    float stripMinV = _Extra.y;
                    float stripMaxV = _Extra.z;
                    float apexGlint = saturate(_Extra.w);

                    float3 outCol = paperLin;
                    float outA = 0.0;

                    // Whisper-soft warm ivory edge vignette unifying the 2D film frame
                    float edgeX = smoothstep(0.68, 1.06, abs(uv.x * 2.0 - 1.0));
                    float edgeY = smoothstep(0.76, 1.06, abs(uv.y * 2.0 - 1.0));
                    float vig = saturate(edgeX * 0.50 + edgeY * 0.45) * 0.12;
                    outA = vig;

                    // Act II: razor-delicate horizontal 2D anime cut-in frame borders flanking her centered Mystic Eyes strip!
                    if (eyeStrip > 0.01)
                    {
                        float horizFade = 1.0 - smoothstep(0.32, 0.49, abs(uv.x - 0.5));
                        float dBot = abs(uv.y - stripMinV);
                        float dTop = abs(uv.y - stripMaxV);
                        float dLine = min(dBot, dTop);

                        float inkRule = exp(-pow(dLine / 0.0014, 2.0)) * horizFade * eyeStrip;
                        float cyanWhisper = exp(-pow((dLine - 0.0032) / 0.0022, 2.0)) * horizFade * eyeStrip * 0.62;

                        float3 frameCol = lerp(inkLin * 1.4, cyanLin, saturate(cyanWhisper * 1.45));
                        float frameA = saturate(inkRule * 0.72 + cyanWhisper * 0.38);
                        outCol = lerp(outCol, frameCol, saturate(frameA * 1.4));
                        outA = max(outA, frameA);
                    }

                    // Act 2 & Act 3 Blade Glint: blazing pure-white HDR anime 4-point needle diamond star (triggers crisp bloom over sunlit sky!)
                    if (apexGlint > 0.01)
                    {
                        float2 d = float2((uv.x - _GlintUV.x) * aspect, uv.y - _GlintUV.y);
                        float r = length(d);
                        float hRay = exp(-abs(d.y) / 0.0020) * exp(-abs(d.x) / (0.22 * _GlintUV.z));
                        float vRay = exp(-abs(d.x) / 0.0020) * exp(-abs(d.y) / (0.13 * _GlintUV.z));
                        float diag1 = exp(-abs(d.x * 0.707 + d.y * 0.707) / 0.0016) * exp(-r / 0.055) * 0.55;
                        float diag2 = exp(-abs(d.x * 0.707 - d.y * 0.707) / 0.0016) * exp(-r / 0.055) * 0.55;
                        float core = exp(-r * r / 0.00018);
                        float halo = exp(-r / 0.042) * 0.38;

                        float gMask = saturate((core * 1.45 + hRay * 1.15 + vRay * 0.92 + diag1 + diag2 + halo) * apexGlint);
                        float3 whiteHdr = float3(2.85, 2.90, 2.98);
                        float3 gCol = lerp(float3(1.85, 1.92, 2.05), whiteHdr, saturate(core * 1.3 + hRay * 0.65));
                        outCol = lerp(outCol, gCol, saturate(gMask * 1.35));
                        outA = max(outA, gMask);
                    }

                    outA *= alpha;
                    if (outA <= 0.003) discard;
                    return half4(outCol, outA);
                }

                // Mode 2: Serene luminous warm-ivory mist veil on entry / return
                if (mode == 2)
                {
                    float wisp = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv * float2(1.4, 1.0) + float2(t * 0.04, -t * 0.02)).r;
                    float veil = saturate(alpha * (0.86 + 0.14 * wisp));
                    return half4(paperLin * 1.02, veil);
                }

                // Mode 1: ICONIC MBAACC 9.33s - 9.40s FULL-SCREEN MONOCHROME SUMI-E INK CRESCENT SLASH ON PURE WHITE!
                float xNorm = saturate((uv.x + 0.08) / 1.16);
                float arcY = lerp(0.84, -0.54, pow(xNorm, 0.86)) - sin(xNorm * 3.14159265) * 0.42;
                float dy = (uv.y * 2.0 - 1.0) - arcY;

                float dArcDx = -1.24 * 0.86 * pow(max(0.02, xNorm), -0.14) - 0.42 * 3.14159265 * cos(xNorm * 3.14159265);
                float slopeNorm = rsqrt(1.0 + (dArcDx * 0.46) * (dArcDx * 0.46));
                float signedDist = dy * slopeNorm;

                float taper = lerp(1.0, 0.06, pow(xNorm, 1.15)) * smoothstep(0.0, 0.08, xNorm);
                float headSweep = smoothstep(0.0, 0.24, prog);
                float headMask = 1.0 - smoothstep(headSweep - 0.14, headSweep + 0.03, xNorm);
                float tailClear = smoothstep(0.42, 0.96, prog);
                float tailMask = smoothstep(tailClear * 1.06 - 0.22, tailClear * 1.06 + 0.06, xNorm);
                float widthShrink = lerp(1.0, 0.42, tailClear);

                float halfW = (0.34 * taper + 0.012) * widthShrink;
                float acrossV = saturate(signedDist / max(0.015, halfW) * 0.5 + 0.5);
                float inBand = step(0.001, acrossV) * step(acrossV, 0.999);

                float brushSample = SAMPLE_TEXTURE2D(_SlashTex, sampler_SlashTex, float2(saturate(1.0 - xNorm), acrossV)).r;
                float bristle = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(xNorm * 3.8 - prog * 0.45, acrossV * 5.2)).r;
                float fineGrain = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(xNorm * 11.0, acrossV * 14.0)).r;

                float absDistNorm = abs(signedDist) / max(0.015, halfW);
                float solidCore = (1.0 - smoothstep(0.24, 0.68, absDistNorm)) * (0.72 + 0.28 * brushSample);
                float dryBristles = (1.0 - smoothstep(0.32, 1.02, absDistNorm)) * smoothstep(0.24, 0.78, brushSample * 0.68 + bristle * 0.52);
                float splatEdge = (1.0 - smoothstep(0.75, 1.18, absDistNorm)) * smoothstep(0.68, 0.92, fineGrain * bristle * 1.55) * 0.55;

                float razorInk = exp(-absDistNorm * absDistNorm * 14.0) * 0.92;
                float inkMask = saturate((solidCore * 1.15 + dryBristles * 0.95 + razorInk * 0.75 + splatEdge) * inBand * headMask * tailMask);
                inkMask *= (1.0 - smoothstep(0.78, 1.0, prog) * 0.55);

                float innerGlint = exp(-pow((signedDist + halfW * 0.14) / 0.0055, 2.0))
                    * headMask * tailMask * (1.0 - tailClear) * 0.55;

                float paperFiber = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv * float2(aspect * 2.2, 2.2)).r;
                float3 bgCol = paperLin * lerp(0.985, 1.015, paperFiber);

                float3 col = lerp(bgCol, inkLin, inkMask);
                col = lerp(col, accentLin, innerGlint * (1.0 - inkMask * 0.55));
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
