// Fullscreen post-process matching FbtHeroLighting.hlsl chromatic color-severing for the victim player's camera:
// - Cuts 1..8: strips each severed spectral hue sector (10-bit bitmask) directly to monochrome gray + drains remaining
//   screen vibrancy step-by-step (with a crisp edge severance flash on each cut).
// - Cut 9: collapses the entire camera view to 100% pure monochrome grayscale with stark contrast & edge vignette.
// - Cut 10: collapses the entire camera view to 100% pure pitch black with a brief Kara no Kyoukai diagonal Death-Line
//   slash ripping across the blackness, then smoothly lifts back into spectate.
Shader "Fbt/ChromaticSever"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "ChromaticSeverComposite"
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment FragChromaticSever
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _ChromaticSeverParams; // x = cuts (0..10), y = 10-bit hueMask, z = severFlash (0..1), w = voidBlack (0..1)
            float4 _ChromaticSeverExtra;  // x = aspect, y = phase, z = screenWeight (0..1), w = unused

            half RgbToHue01Screen(half3 c, out half chroma)
            {
                half3 safeC = max(c, half3(0.0h, 0.0h, 0.0h));
                half mx = max(safeC.r, max(safeC.g, safeC.b));
                half mn = min(safeC.r, min(safeC.g, safeC.b));
                chroma = mx - mn;
                if (chroma < 0.001h) return 0.0h;
                half h;
                if (mx == safeC.r)
                    h = (safeC.g - safeC.b) / chroma + (safeC.g < safeC.b ? 6.0h : 0.0h);
                else if (mx == safeC.g)
                    h = (safeC.b - safeC.r) / chroma + 2.0h;
                else
                    h = (safeC.r - safeC.g) / chroma + 4.0h;
                return frac(h * (1.0h / 6.0h));
            }

            half4 FragChromaticSever(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;

                half3 src = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb;
                half cuts = (half)max(0.0, _ChromaticSeverParams.x);
                half flash = (half)saturate(_ChromaticSeverParams.z);
                half voidBlack = (half)saturate(_ChromaticSeverParams.w);
                half weight = (half)saturate(_ChromaticSeverExtra.z);

                if (weight <= 0.001h || (cuts <= 0.001h && voidBlack <= 0.001h))
                    return half4(src, 1.0h);

                float aspect = max(0.5, _ChromaticSeverExtra.x);
                float phase = _ChromaticSeverExtra.y;

                // 1. Exact O(1) 10-sector hue-band lookup identical to FbtHeroLighting.hlsl.
                half chroma;
                half hue01 = RgbToHue01Screen(src, chroma);
                float hPos = (float)hue01 * 10.0;
                int s0 = ((int)floor(hPos)) % 10;
                if (s0 < 0) s0 += 10;
                int s1 = (s0 + 1) % 10;
                half sFrac = (half)frac(hPos);
                uint hueBits = (uint)round(max(0.0, _ChromaticSeverParams.y));
                half cut0 = (hueBits & (1u << s0)) != 0u ? 1.0h : 0.0h;
                half cut1 = (hueBits & (1u << s1)) != 0u ? 1.0h : 0.0h;
                half bandCut = lerp(cut0, cut1, smoothstep(0.30h, 0.70h, sFrac));

                half globalProg = saturate(cuts * (1.0h / 9.0h));
                half fullGray = max(smoothstep(8.5h, 9.0h, cuts), voidBlack);
                half pixelDesat = saturate(max(max(bandCut, globalProg * 0.76h), fullGray));

                // 2. Strip color to stark monochrome luminance (100% pure neutral gray at cut 9).
                half luma = dot(max(src, half3(0.0h, 0.0h, 0.0h)), half3(0.299h, 0.587h, 0.114h));
                half grayLuma = lerp(luma, max(0.0h, (luma - 0.025h) * 1.08h + 0.015h), fullGray);
                half3 outRgb = lerp(src, grayLuma.xxx, pixelDesat);

                // Subtle closing vignette that tightens cleanly as colors drain (keeps center 100% clear for combat!).
                float2 centered = (uv - 0.5) * float2(aspect, 1.0);
                float rad = length(centered);
                float edgeVig = smoothstep(0.42, 1.08, rad);
                half vigDark = lerp(1.0h, (half)lerp(0.84, 0.54, (float)fullGray), (half)(edgeVig * (float)globalProg));
                outRgb *= vigDark;

                // 3. Per-cut edge fracture flash (cuts 1..8: subtle silver-crimson rim pulse; cut 9: pure silver-white so zero color leaks!).
                if (flash > 0.001h && voidBlack < 0.5h)
                {
                    float rimBand = smoothstep(0.38, 0.96, rad);
                    half3 edgeCol = lerp(half3(0.92h, 0.95h, 1.00h), half3(1.15h, 0.16h, 0.22h), (1.0h - fullGray) * 0.55h);
                    outRgb += edgeCol * (half)(rimBand * 0.34 * (float)flash);
                }

                // 4. Cut 10: total collapse into pure pitch black + brief Kara no Kyoukai diagonal Death-Line sever across the void!
                if (voidBlack > 0.001h)
                {
                    half3 voidCol = half3(0.0h, 0.0h, 0.0h);

                    if (flash > 0.001h)
                    {
                        // Razor-sharp diagonal Kara no Kyoukai Line of Death slicing across the pitch-black screen.
                        float2 q = centered;
                        float cs = 0.9063; // ~25 deg dramatic diagonal slash
                        float sn = 0.4226;
                        float along = q.x * cs + q.y * sn;
                        float across = -q.x * sn + q.y * cs;
                        float sway = sin(along * 7.5 + phase * 1.4) * 0.014 * smoothstep(0.95, 0.15, abs(along));
                        float dLine = abs(across - sway);
                        float lenFade = smoothstep(1.08, 0.22, abs(along));
                        float wCore = 0.0032 * (0.45 + 0.55 * (float)flash);
                        float wHalo = 0.022 * (0.35 + 0.65 * (float)flash);
                        float core = exp(-pow(dLine / max(0.001, wCore), 2.0)) * lenFade;
                        float halo = exp(-dLine / max(0.004, wHalo)) * lenFade;

                        // Crisp razor-sharp ufotable Point-of-Death diamond star at screen center.
                        float dxP = abs(along);
                        float dyP = abs(across - sway);
                        float ptDiamond = exp(-pow(dxP * 22.0 + dyP * 28.0, 1.5)) * 1.15;
                        float ptCross = (exp(-dyP * 140.0) * exp(-dxP * 11.0) + exp(-dxP * 140.0) * exp(-dyP * 18.0)) * 0.90;
                        float deathPt = saturate(ptDiamond + ptCross);

                        half3 scarlet = half3(2.40h, 0.05h, 0.08h);
                        half3 cream = half3(3.20h, 2.85h, 2.40h);
                        half3 slashRgb = scarlet * (half)(halo + ptDiamond * 0.45) + cream * (half)(core * 1.15 + deathPt * 1.25);
                        voidCol += slashRgb * flash;
                    }

                    outRgb = lerp(outRgb, voidCol, voidBlack);
                }

                return half4(lerp(src, outRgb, weight), 1.0h);
            }
            ENDHLSL
        }
    }
}
