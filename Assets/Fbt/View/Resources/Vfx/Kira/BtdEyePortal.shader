Shader "Fbt/KiraBtdEyePortal"
{
    Properties
    {
        _EyeTex ("ASBR Eye Iris / Flipbook (btd_eye01 or exp)", 2D) = "white" {}
        _FlowTex ("ASBR Cornea Iridescence (btd_eye02)", 2D) = "white" {}
        // _Params = (Mode: 0=ClipSpaceEyeVignette, 1=ClipSpaceVictimDreadVignette, 2=ClipSpaceTemporalFlashVeil, 3=WorldSpaceAsbrFlipbook, Val, Phase, Alpha)
        _Params ("Mode, Val, Phase, Alpha", Vector) = (0, 1, 0, 1)
        _ColorA ("Primary Color", Color) = (1.3, 0.92, 0.42, 1)
        _ColorB ("Secondary Color", Color) = (0.95, 0.24, 1.25, 1)
        _GridParams ("Flipbook Cols, Rows, HDRBoost, Unused", Vector) = (4, 8, 2.2, 0)
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
    }
    SubShader
    {
        Tags { "Queue"="Transparent+55" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest [_ZTest]
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_EyeTex);  SAMPLER(sampler_EyeTex);
            TEXTURE2D(_FlowTex); SAMPLER(sampler_FlowTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Params;
                float4 _ColorA;
                float4 _ColorB;
                float4 _GridParams;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                // Modes 0 & 2 are TRUE NDC clip-space fullscreen overlays: 100% immune to CameraShake, NearClipPlane,
                // FollowCamera lag, and aspect ratio — ZERO visible white rectangle edges EVER!
                if (_Params.x < 2.5)
                {
                    float2 ndc = v.positionOS.xy * 2.0; // Unit quad -0.5..+0.5 -> full screen -1..+1
                    o.positionCS = float4(ndc.x, ndc.y, 0.5, 1.0);
                    o.uv = float2(v.uv.x, _ProjectionParams.x < 0.0 ? (1.0 - v.uv.y) : v.uv.y);
                }
                else
                {
                    o.positionCS = TransformObjectToHClip(v.positionOS);
                    o.uv = v.uv;
                }
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float mode  = _Params.x;
                float val   = _Params.y;
                float phase = _Params.z;
                float alpha = saturate(_Params.w);
                if (alpha <= 0.002) discard;

                float2 p = i.uv * 2.0 - 1.0;

                // ── MODE 0: ICONIC ANIME INSIDE-THE-EYE PUPIL & HUMAN IRIS FRAME (ZERO CROSS SEAM, ZERO RAINBOW DONUT!) ──
                // Pitch-deep clear central pupil framing real 3D pink/gold 4klq01mini, ringed by a dark atmospheric human iris!
                if (mode < 0.5)
                {
                    float zoomU = saturate(val);
                    float aspect = _ScreenParams.x / max(1.0, _ScreenParams.y);
                    float2 ap = float2(p.x * aspect * 0.60, p.y);
                    float r = length(ap);

                    // Wide crystal-clear central pupil aperture so Mini Killer Queen owns center stage!
                    float clearR = lerp(0.58, 0.72, zoomU);
                    float irisStart = clearR * 0.94;
                    float limbalStart = clearR + 0.42;

                    // Seamless continuous (cos, sin) iris fiber striations — ZERO horizontal/vertical cross seam!
                    float ang = atan2(ap.y, ap.x);
                    float2 flowUv = float2(cos(ang) * 0.28 + 0.5, sin(ang) * 0.28 + 0.5) * (0.90 + r * 0.22) + float2(phase * 0.015, -phase * 0.01);
                    float3 cornea = pow(saturate(SAMPLE_TEXTURE2D(_FlowTex, sampler_FlowTex, flowUv).rgb), 2.2);
                    float fineFibers = 0.65 + 0.35 * sin(ang * 54.0 + sin(ang * 14.0) * 1.6) * (0.7 + 0.3 * sin(r * 22.0));
                    float coarseFibers = 0.60 + 0.40 * sin(ang * 18.0 - r * 7.0);

                    // Subtle thin luminous pupil-edge collar + dark deep-amethyst/indigo iris body + pitch-black outer limbal ring
                    float pupilEdge = exp2(-pow((r - (clearR + 0.03)) * 13.0, 2.0));
                    float irisBand = smoothstep(irisStart, clearR + 0.14, r) * (1.0 - smoothstep(limbalStart, limbalStart + 0.30, r));
                    float outerDark = smoothstep(clearR + 0.18, limbalStart + 0.26, r);
                    float pulse = 0.85 + 0.15 * sin(phase * 8.0) * smoothstep(0.40, 1.0, zoomU);

                    float3 deepVoid = float3(0.008, 0.002, 0.018);
                    float3 irisBody = lerp(float3(0.14, 0.03, 0.28), float3(0.36, 0.06, 0.32), coarseFibers) * fineFibers
                                    + cornea * float3(0.10, 0.04, 0.18) * 0.35;
                    float3 rgb = lerp(irisBody, deepVoid, outerDark);
                    rgb += lerp(float3(0.55, 0.14, 0.85), float3(0.95, 0.38, 0.72), zoomU) * pupilEdge * 0.42 * pulse;

                    // Delicate glossy corneal window glint in upper-left corner
                    float glint = exp2(-pow(length(ap - float2(-0.56, 0.44)) * 6.5, 2.0)) * 0.18;
                    rgb += float3(1.10, 0.92, 1.25) * glint;

                    float outA = saturate(irisBand * 0.82 + outerDark * 0.96 + pupilEdge * 0.48 + glint) * alpha;
                    return half4(rgb, outA);
                }

                // ── MODE 1: JOJO VICTIM DREAD VIGNETTE & RAZOR-THIN MANGA CONCENTRATION LINES (SHUCHUSEN) ──
                // Keeps the central face window 100% crystal-clear while closing deep obsidian-ink shadow & crisp dark
                // manga speedlines around the frame perimeter as the camera locks onto the victim's eyes.
                if (mode < 1.5)
                {
                    float dreadU = saturate(val);
                    float aspect = _ScreenParams.x / max(1.0, _ScreenParams.y);
                    float2 ep = float2(p.x * aspect * 0.56, p.y - 0.02);
                    float r = length(ep);
                    float ang = atan2(ep.y, ep.x);

                    // Wide crystal-clear central oval over the hero's face & eyes; tightens subtly as dread peaks.
                    float clearR = lerp(0.80, 0.58, dreadU);
                    float outerVig = smoothstep(clearR, clearR + 0.62, r);
                    float cornerDark = smoothstep(clearR + 0.18, clearR + 0.88, r);

                    // Fine irregular JoJo manga concentration needles (dense dark ink strokes, never thick pink stripes!).
                    float normAng = (ang + 3.1415926) / 6.2831853;
                    float sectorA = floor(normAng * 44.0);
                    float sectorB = floor(normAng * 108.0);
                    float rndA = frac(sin(sectorA * 127.1 + 19.3) * 43758.5453);
                    float rndB = frac(sin(sectorB * 269.5 + 7.1) * 24634.6345);

                    float pulseIn = 0.022 * sin(phase * 9.5 + rndA * 6.283);
                    float reachA = lerp(0.94, 0.64, dreadU) + rndA * 0.28 + pulseIn;
                    float reachB = lerp(0.98, 0.68, dreadU) + rndB * 0.24 - pulseIn;

                    float localA = abs(frac(normAng * 44.0) - 0.5) * 2.0;
                    float localB = abs(frac(normAng * 108.0) - 0.5) * 2.0;
                    float radialFadeA = smoothstep(reachA, reachA + 0.24, r);
                    float radialFadeB = smoothstep(reachB, reachB + 0.20, r);

                    // Razor-thin tapered ink needles: needle-sharp tips pointing toward the victim's eyes.
                    float spikeA = (1.0 - smoothstep(0.02, 0.18 * (0.35 + 0.65 * radialFadeA), localA)) * radialFadeA;
                    float spikeB = (1.0 - smoothstep(0.02, 0.14 * (0.30 + 0.70 * radialFadeB), localB)) * radialFadeB;
                    float lineEnergy = smoothstep(0.08, 0.58, dreadU);
                    float inkLines = saturate(spikeA * 0.88 + spikeB * 0.52) * lineEnergy;

                    // Subtle dark amethyst-violet rim sheen on sparse outer needles only (never bright pastel corners!).
                    float glintNeedle = spikeB * step(0.84, rndB) * smoothstep(0.35, 1.0, dreadU);
                    float climax = smoothstep(0.70, 1.0, dreadU);
                    float edgeTension = smoothstep(clearR + 0.26, clearR + 0.86, r) * climax;

                    float3 inkBlack = float3(0.003, 0.001, 0.008);
                    float3 deepViolet = _ColorB.rgb * 0.032;
                    float3 rgb = lerp(inkBlack, deepViolet, outerVig * (0.28 + 0.35 * dreadU));
                    rgb = lerp(rgb, float3(0.001, 0.0005, 0.003), inkLines * 0.88);
                    rgb += lerp(_ColorB.rgb, _ColorA.rgb, rndB * 0.5) * glintNeedle * 0.14;
                    rgb += _ColorB.rgb * edgeTension * 0.035;

                    float outA = saturate(outerVig * lerp(0.62, 0.88, dreadU) + cornerDark * 0.26 + inkLines * 0.78 + glintNeedle * 0.16) * alpha;
                    if (outA <= 0.002) discard;
                    return half4(rgb, outA);
                }

                // ── MODE 2: TRUE FULLSCREEN CLIP-SPACE TEMPORAL SINGULARITY FLASH VEIL ──
                if (mode < 2.5)
                {
                    float rr = length(p);
                    float radial = lerp(1.0, saturate(1.18 - rr * 0.28), saturate(val));
                    float3 flashCol = lerp(_ColorB.rgb, _ColorA.rgb, saturate(1.0 - rr * 0.55));
                    return half4(flashCol, saturate(alpha * radial));
                }

                // ── MODE 3: AUTHENTIC ASBR BITES THE DUST COSMIC EXPLOSION FLIPBOOK (btd_exp00 / exp03) ──
                float cols = max(1.0, _GridParams.x);
                float rows = max(1.0, _GridParams.y);
                float hdrBoost = max(0.5, _GridParams.z);
                float total = cols * rows;
                float idx = clamp(floor(saturate(val) * (total - 0.001)), 0.0, total - 1.0);
                float col = fmod(idx, cols);
                float rowFromTop = floor(idx / cols);
                float rowFromBottom = (rows - 1.0) - rowFromTop;
                float2 insetUv = lerp(0.016, 0.984, i.uv);
                float2 sheetUv = float2((col + insetUv.x) / cols, (rowFromBottom + insetUv.y) / rows);
                half4 tex = SAMPLE_TEXTURE2D(_EyeTex, sampler_EyeTex, sheetUv);

                // Smooth radial mask (ZERO square quad borders!)
                float edge = smoothstep(0.98, 0.72, length(p));
                float lum = max(tex.r, max(tex.g, tex.b));
                float a = saturate(tex.a * edge * alpha);
                if (a <= 0.004) discard;

                float3 rgb = tex.rgb * _ColorA.rgb * (1.0 + smoothstep(0.20, 0.80, lum) * hdrBoost);
                return half4(rgb, a);
            }
            ENDHLSL
        }
    }
}
