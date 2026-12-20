// Kishibe Rohan «Write Story» viewer-only fullscreen Manga Drafting Board shader (URP RenderGraph, linear HDR).
// Designed for 100% combat & obstacle readability on dark/night maps while feeling unmistakably like a manga studio desk:
//   - Preserves natural scene clarity, team colors, FoW, ink walls, eraser paths, and bright HDR VFX,
//   - Subtle warm drafting-vellum color balance + gentle shadow lift (makes dark ground & cliffs easier to read),
//   - Clean 5-tap Laplacian depth-only 3D silhouette ink outlines (zero ground-texture noise or flat-plane striping),
//   - Peripheral-only halftone screentone + classic Japanese manga manuscript panel border & corner crop marks (tonbo),
//   - Subtle border color feedback for LMB ink wall (gold) vs RMB eraser (clean ivory).
Shader "Fbt/MangaDraw"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "MangaDrawComposite"
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment FragManga
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _MangaParams; // x = intensity (0..1), y = brushMode (0=idle, 1=ink, 2=eraser), z = phase, w = unused
            float4 _MangaExtra;  // x = aspect, y = 1/width, z = 1/height, w = width

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float SampleLinearDepth(float2 uv)
            {
                float raw = SampleSceneDepth(uv);
                return LinearEyeDepth(raw, _ZBufferParams);
            }

            half4 FragManga(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float3 src = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;

                float intensity = saturate(_MangaParams.x);
                if (intensity <= 0.001) return half4(src, 1.0);

                float brushMode = _MangaParams.y;
                float phase = _MangaParams.z;
                float aspect = max(0.5, _MangaExtra.x);
                float2 texel = _MangaExtra.yz;
                float2 px = uv / texel;

                // --- 1. Smooth radial reveal transition ---
                float2 centered = float2((uv.x - 0.5) * aspect, uv.y - 0.5);
                float maxRad = max(0.5, length(float2(0.5 * aspect, 0.5)));
                float radNorm = length(centered) / maxRad;
                float wipe = saturate((intensity * 1.25 - radNorm * 0.25) * 4.0);
                float blend = saturate(lerp(intensity, wipe, step(intensity, 0.99)));

                // --- 2. Clean Drafting-Vellum Grade (linear HDR safe, preserves vivid combat colors & VFX) ---
                float lum = dot(src, float3(0.2126, 0.7152, 0.0722));
                float maxC = max(src.r, max(src.g, src.b));
                float minC = min(src.r, min(src.g, src.b));
                float chroma = (maxC - minC) / max(maxC, 0.001);
                // Keep vivid spells, team accents, gold ink rims, and HDR glows 100% crisp & saturated
                float vfxProtect = saturate((maxC - 0.65) * 1.35 + smoothstep(0.42, 0.78, chroma) * 0.65);

                // Mild ~20% desaturation only on neutral background surfaces; warm parchment balance
                float desatAmt = 0.20 * (1.0 - vfxProtect * 0.85);
                float3 col = lerp(src, float3(lum, lum, lum), desatAmt);
                float3 vellumTint = lerp(float3(1.055, 1.015, 0.925), float3(1.0, 1.0, 1.0), vfxProtect * 0.70);
                col *= vellumTint;

                // Gentle warm shadow lift in linear space so dark ground, cliffs & obstacles read effortlessly
                float shadowLift = exp(-max(lum, 0.0) * 6.5);
                col += float3(0.014, 0.012, 0.008) * shadowLift;

                // --- 3. Subtle 5-Tap Depth-Laplacian 3D Silhouette Ink Outlines ---
                // Second derivative cancels out flat-ground camera angle completely: outlines only real 3D edges!
                float rawC = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    float notSky = step(0.0001, rawC);
                #else
                    float notSky = step(rawC, 0.9999);
                #endif

                float dC = LinearEyeDepth(rawC, _ZBufferParams);
                float2 stepD = texel * 1.15;
                float dL = SampleLinearDepth(uv - float2(stepD.x, 0.0));
                float dR = SampleLinearDepth(uv + float2(stepD.x, 0.0));
                float dU = SampleLinearDepth(uv + float2(0.0, stepD.y));
                float dD = SampleLinearDepth(uv - float2(0.0, stepD.y));

                float lapD = (abs(dL + dR - 2.0 * dC) + abs(dU + dD - 2.0 * dC)) / max(1.5, dC * 0.045);
                float depthEdge = smoothstep(0.42, 1.35, lapD) * notSky;

                float isInkBrush = step(0.5, brushMode) * step(brushMode, 1.5);
                float isEraser = step(1.5, brushMode);
                float3 softInk = float3(0.012, 0.014, 0.022);
                float outlineStrength = lerp(0.34, 0.42, isInkBrush) * (1.0 - vfxProtect * 0.65);
                col = lerp(col, softInk, saturate(depthEdge * outlineStrength));

                // --- 4. Peripheral-Only Manga Screentone & Paper Grain (playfield center stays 100% clean) ---
                float rimMask = smoothstep(0.72, 1.10, radNorm);
                [branch] if (rimMask > 0.001)
                {
                    float2 rotP = float2(px.x + px.y, px.y - px.x) * 0.70710678;
                    float2 dotCell = frac(rotP / 6.0) - 0.5;
                    float dotMask = 1.0 - smoothstep(0.18, 0.28, length(dotCell));
                    float paperGrain = (ValueNoise(px * 0.35) - 0.5) * 0.04;

                    col *= (1.0 + paperGrain * rimMask);
                    col = lerp(col, softInk, saturate(rimMask * (0.14 + dotMask * 0.10)));
                }

                // --- 5. Crisp Manga Manuscript Frame & Corner Crop Marks (Tonbo) ---
                float2 edgePx = min(uv, 1.0 - uv) / texel;
                float minEdge = min(edgePx.x, edgePx.y);

                // Clean thin inner panel frame (at 10 px) + faint drafting hairline (at 15 px)
                float innerFrame = smoothstep(11.6, 10.6, minEdge) * smoothstep(8.4, 9.4, minEdge);
                float outerHair = smoothstep(16.0, 15.2, minEdge) * smoothstep(14.0, 14.8, minEdge) * 0.32;

                // Japanese manga corner registration L-ticks (tonbo) tucked in the 4 corners
                float cornerArmH = smoothstep(22.0, 21.0, edgePx.y) * smoothstep(19.0, 20.0, edgePx.y)
                                 * smoothstep(42.0, 40.0, edgePx.x) * step(18.0, edgePx.x);
                float cornerArmV = smoothstep(22.0, 21.0, edgePx.x) * smoothstep(19.0, 20.0, edgePx.x)
                                 * smoothstep(42.0, 40.0, edgePx.y) * step(18.0, edgePx.y);
                float tonbo = saturate(max(cornerArmH, cornerArmV));

                // Subtle brush-mode accent color on the manuscript frame & crop marks
                float pulse = 0.88 + 0.12 * sin(phase * 4.2);
                float3 idleAccent   = float3(0.62, 0.50, 0.25);
                float3 inkAccent    = float3(0.95, 0.72, 0.20) * pulse;
                float3 eraserAccent = float3(0.84, 0.94, 0.88) * pulse;
                float3 frameCol = lerp(idleAccent, inkAccent, isInkBrush);
                frameCol = lerp(frameCol, eraserAccent, isEraser);

                float frameBacking = smoothstep(13.0, 11.2, minEdge) * smoothstep(7.2, 8.8, minEdge);
                col = lerp(col, softInk, saturate(frameBacking * 0.45));
                col = lerp(col, frameCol, saturate(innerFrame * 0.68 + outerHair + tonbo * 0.75));

                float3 finalCol = lerp(src, col, blend);
                return half4(finalCol, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
