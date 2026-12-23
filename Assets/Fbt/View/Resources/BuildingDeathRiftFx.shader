// URP premultiplied-alpha spatial VFX shader for Tohno Shiki's Mystic Eyes Building Rift (MapBuildingRiftView).
// Single shader supports 3 cohesive Mystic Eyes layers with simultaneous velvet-ink darkening + HDR line emission:
//   _Mode == 0 : Razor-clean anime Scalpel Cut-Plane Flash (sweeping hairline slash + ignited Death-Line veins + roofline arc; ZERO milky glass sheet!).
//   _Mode == 1 : Calligraphic Ground Death-Line Crack, star-glint Points of Death, & radiating pavement fracture capillaries (AA-smoothed!).
//   _Mode == 2 : Suspended Corridor Death-Line Filaments & rising ink/luminous motes drifting inside the open gap.
Shader "Fbt/BuildingDeathRiftFx"
{
    Properties
    {
        [HideInInspector] _MysticEyesVoronoiTex ("Voronoi LUT", 2D) = "white" {}
        _Mode ("FX Mode (0=Blade, 1=Ground, 2=Filaments)", Float) = 1.0
        _Phase ("Phase", Float) = 0.0
        _Open ("Open Fraction", Range(0, 1)) = 1.0
        _Flash ("Severing Flash / Blade Intensity", Range(0, 1)) = 0.0
        _BladeProgress ("Blade Sweep Progress", Range(0, 1.5)) = 1.0
        _Destabilize ("Pre-Close Destabilize", Range(0, 1)) = 0.0
        _WallHalfOffset ("Current Wall Half Offset Meters", Float) = 1.0
        _Seed ("Rift Seed", Float) = 0.0
        [HDR] _ColorHalo ("Optical Halo", Color) = (0.08, 0.56, 1.42, 1)
        [HDR] _ColorLine ("Surgical Death Line", Color) = (0.22, 1.52, 3.20, 1)
        [HDR] _ColorCore ("White-Hot Spine", Color) = (1.88, 2.82, 3.80, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }

        Pass
        {
            Name "BuildingDeathRiftFxPass"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MysticEyesVoronoiTex);
            SAMPLER(sampler_MysticEyesVoronoiTex);

            CBUFFER_START(UnityPerMaterial)
                float _Mode;
                float _Phase;
                float _Open;
                float _Flash;
                float _BladeProgress;
                float _Destabilize;
                float _WallHalfOffset;
                float _Seed;
                half4 _ColorHalo;
                half4 _ColorLine;
                half4 _ColorCore;
            CBUFFER_END

            static const float kInvVoronoiPeriod = 1.0 / 6.0;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv0 : TEXCOORD0;
                float2 uvMeters : TEXCOORD1;
                half4 color : TEXCOORD2;
                float fogFactor : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float2 WarpDeathCell(float2 p, float phase)
            {
                float2 q = float2(p.x * 1.15 + p.y * 0.32, p.y * 0.85 - p.x * 0.22);
                q += 0.30 * float2(
                    sin(q.y * 1.26 + 0.7) + 0.45 * cos(q.x * 1.88 - 1.1),
                    cos(q.x * 1.32 - 0.4) + 0.42 * sin(q.y * 1.84 + 1.3));
                q += 0.062 * float2(
                    sin(q.y * 3.1 + phase * 0.42),
                    cos(q.x * 2.8 - phase * 0.35));
                return q;
            }

            float3 SampleVoronoi(float2 p, float phase)
            {
                float2 c = WarpDeathCell(p, phase);
                return SAMPLE_TEXTURE2D_LOD(_MysticEyesVoronoiTex, sampler_MysticEyesVoronoiTex, c * kInvVoronoiPeriod, 0.0).rgb;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.17);
                return frac(p.x * p.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = pos.positionCS;
                output.uv0 = input.uv0;
                output.uvMeters = input.uv1;
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return output;
            }

            half4 ComposePremul(float inkAlpha, float3 haloRgb, float3 lineRgb, float lineAlpha, float3 coreRgb)
            {
                float a = saturate(inkAlpha + lineAlpha * (1.0 - inkAlpha));
                float3 rgb = lineRgb * lineAlpha + haloRgb + coreRgb;
                return half4(rgb, a);
            }

            // =========================================================================
            // Mode 0: Razor-Clean Anime Scalpel Cut-Plane Flash (ZERO milky glass wall!)
            // =========================================================================
            half4 EvalCutBlade(Varyings input)
            {
                float intensity = saturate(_Flash);
                if (intensity <= 0.002) return half4(0, 0, 0, 0);

                float u01 = input.uv0.x;
                float v01 = input.uv0.y;
                float2 pM = input.uvMeters;
                bool isRoofRibbon = input.color.r > 0.5;

                float sweepHead = _BladeProgress;
                float behindHead = 1.0 - smoothstep(sweepHead - 0.05, sweepHead + 0.04, u01);
                float headCrest = exp(-pow((u01 - sweepHead) * 9.0, 2.0));
                float endTaper = smoothstep(0.0, 0.09, u01) * (1.0 - smoothstep(0.91, 1.0, u01));
                float mask = behindHead * endTaper * intensity;
                if (mask <= 0.002) return half4(0, 0, 0, 0);

                float3 vor = SampleVoronoi(pM * 0.52 + float2(_Seed, -_Phase * 0.6), _Phase);

                if (isRoofRibbon)
                {
                    // Needle-sharp white-hot hairline slash along the severed roofline (vivid from top-down camera!).
                    float wobble = 0.032 * sin(pM.x * 2.8 + _Seed * 2.1) + 0.014 * sin(pM.x * 7.3 - _Seed);
                    float d = abs(v01 - 0.5 + wobble) * 2.0;
                    float aa = max(fwidth(d) * 1.15, 0.012);

                    float ink = (1.0 - smoothstep(0.04, 0.24, d)) * 0.72 * mask;
                    float halo = (1.0 - smoothstep(0.02, 0.62, d)) * (0.35 + 0.65 * headCrest) * mask;
                    float lineM = (1.0 - smoothstep(0.015, max(0.11, aa * 2.0), d)) * mask;
                    float spine = (1.0 - smoothstep(0.0, max(0.042, aa * 1.2), d)) * (1.15 + 1.10 * headCrest) * mask;

                    return ComposePremul(
                        ink,
                        _ColorHalo.rgb * (halo * 0.36),
                        _ColorLine.rgb * 1.25,
                        saturate(lineM * 0.96),
                        _ColorCore.rgb * (spine * 1.55));
                }
                else
                {
                    // Crystal-clear vertical cut plane: ONLY razor-sharp calligraphic fracture lightning + sweeping anime slash arc!
                    float vEdge = smoothstep(0.0, 0.06, v01) * (1.0 - smoothstep(0.90, 1.0, v01));

                    // Razor Voronoi fracture arteries flaring white-hot right inside the severing fault (zero milky fill!).
                    float crackInk = (1.0 - smoothstep(0.018, 0.065, vor.x)) * 0.58 * vEdge * mask;
                    float crackHalo = (1.0 - smoothstep(0.010, 0.085, vor.x)) * 0.55 * vEdge * mask;
                    float crackLine = (1.0 - smoothstep(0.004, 0.032, vor.x)) * vEdge * mask;
                    float crackCore = (1.0 - smoothstep(0.0, 0.014, vor.x)) * vEdge * mask;
                    float crackPt = (1.0 - smoothstep(0.0, 0.095, vor.y)) * vEdge * mask;

                    // Single surgical oblique anime slash streak sweeping across the building height as the blade passes!
                    float slashY = saturate(0.14 + 0.74 * u01 + 0.04 * sin(u01 * 9.0 + _Seed));
                    float dSlash = abs(v01 - slashY);
                    float slashArc = (1.0 - smoothstep(0.008, 0.042, dSlash)) * (0.45 + 0.85 * headCrest) * vEdge * mask;
                    float slashCore = (1.0 - smoothstep(0.0, 0.016, dSlash)) * (1.0 + 1.15 * headCrest) * vEdge * mask;

                    // Razor vertical leading edge at the sweeping cut crest (thin 10 cm spark blade, NOT a broad wall).
                    float crestNeedle = headCrest * headCrest * vEdge * endTaper * intensity;

                    return ComposePremul(
                        saturate(crackInk + slashArc * 0.45),
                        _ColorHalo.rgb * (crackHalo * 0.30 + slashArc * 0.32 + crestNeedle * 0.35),
                        _ColorLine.rgb * 1.15,
                        saturate((crackLine * 0.92 + slashArc * 0.96 + crestNeedle * 0.65)),
                        _ColorCore.rgb * (crackCore * 1.15 + crackPt * 1.45 + slashCore * 1.65 + crestNeedle * 1.25));
                }
            }

            // =========================================================================
            // Mode 1: Calligraphic Ground Death-Line Crack & Radiating Street Fractures
            // =========================================================================
            half4 EvalGroundCrack(Varyings input)
            {
                float openVis = max(smoothstep(0.0, 0.12, _Open), _Flash);
                if (openVis <= 0.002) return half4(0, 0, 0, 0);

                float u01 = input.uv0.x;
                float uM = input.uvMeters.x;
                float xM = input.uvMeters.y;
                float absX = abs(xM);

                // Long needle-sharp calligraphy taper so cut tips slice cleanly out onto the sidewalk on both ends.
                float tipFade = smoothstep(0.0, 0.14, u01) * (1.0 - smoothstep(0.86, 1.0, u01));
                float corridorOuterFade = 1.0 - smoothstep(_WallHalfOffset + 0.12, _WallHalfOffset + 0.62, absX);
                float destab = saturate(_Destabilize);

                float2 seedOff = float2(frac(_Seed * 0.613) * 9.7, frac(_Seed * 1.193) * 6.3);
                float3 vor = SampleVoronoi(float2(uM, xM) * 0.66 + seedOff, _Phase * 0.50);
                float3 vorFine = SampleVoronoi(float2(uM, xM) * 1.38 + seedOff * 1.7 + float2(3.2, 5.8), -_Phase * 0.38);

                // Organic cell-level pre-close flicker (zero periodic stripes).
                float gHash = frac(sin(floor(_Phase * 15.0 + vor.z * 17.0) * 91.7 + vor.z * 213.3) * 43758.5453);
                float destabFlick = lerp(1.0, lerp(0.50, 1.42, gHash), destab);

                // 1) Central organic hand-traced Death Line with screen-space derivative AA (zero pixel dots at oblique angles!).
                float centralWobble = 0.078 * sin(uM * 1.70 + _Seed * 2.3)
                    + 0.034 * sin(uM * 4.55 - _Seed * 1.4)
                    + 0.020 * (vor.x - 0.25)
                    + destab * 0.024 * (gHash - 0.5);
                float dCenter = abs(xM - centralWobble);
                float aaCenter = max(fwidth(dCenter) * 1.15, 0.009);

                float tipWidth = lerp(0.22, 1.0, smoothstep(0.0, 0.18, u01) * (1.0 - smoothstep(0.82, 1.0, u01)));
                float strokeVar = (0.82 + 0.32 * sin(uM * 2.3 + vor.z * 6.283)) * tipWidth;
                float wCenter = max(0.038 * strokeVar * (1.0 + _Flash * 0.60), aaCenter * 1.15);

                float cInk = (1.0 - smoothstep(wCenter * 1.10, wCenter * 4.4, dCenter)) * tipFade * 0.86;
                float cHalo = (1.0 - smoothstep(wCenter * 0.45, wCenter * 6.8, dCenter)) * tipFade;
                float cLine = (1.0 - smoothstep(wCenter * 0.22, max(wCenter * 1.50, aaCenter * 2.1), dCenter)) * tipFade;
                float cSpine = (1.0 - smoothstep(0.0, max(wCenter * 0.62, aaCenter * 1.25), dCenter)) * tipFade;

                // Pinpoint Tsukihime Points of Death with subtle 4-point cross-star sparkle along the central fault!
                float ptAlong = 1.0 - smoothstep(0.0, 0.16, vor.y);
                float ptMask = (1.0 - smoothstep(0.0, 0.13, dCenter)) * ptAlong * tipFade;
                float ptPupil = (1.0 - smoothstep(0.035, 0.095, dCenter)) * ptAlong * tipFade * 0.85;
                float ptPulse = 0.85 + 0.30 * sin(_Phase * 4.8 + uM * 1.7) + destab * 0.45;

                // 2) Delicate branching Voronoi fracture capillaries radiating across the real Fuyuki sidewalk tiles.
                float spreadFade = smoothstep(0.06, 0.60, _Open);
                float branchEnv = exp(-absX * 1.38) * tipFade * corridorOuterFade * spreadFade;
                float branchGate = smoothstep(0.28, 0.76, 0.5 + 0.5 * sin(uM * 1.15 + xM * 2.0 + vor.z * 11.4));
                float vorAA = max(length(fwidth(float2(uM, xM))) * 0.85, 0.008);
                float bInk = (1.0 - smoothstep(0.022, 0.090, vor.x)) * branchEnv * branchGate * 0.58;
                float bLine = (1.0 - smoothstep(0.006, max(0.048, vorAA * 1.8), vor.x)) * branchEnv * branchGate * 0.78;
                float bFine = (1.0 - smoothstep(0.005, max(0.036, vorAA * 1.6), vorFine.x)) * branchEnv * 0.44;

                // 3) Soft feathered foundation contact ink-shadow + organically broken hairline at each split wall base.
                float wallSpanMask = smoothstep(0.11, 0.21, u01) * (1.0 - smoothstep(0.79, 0.89, u01)) * spreadFade;
                float dWall = abs(absX - _WallHalfOffset);
                float wallBreak = smoothstep(0.16, 0.72, 0.5 + 0.5 * sin(uM * 2.2 + vor.z * 9.0) + (1.0 - vor.x) * 0.38);
                float wallShadow = (1.0 - smoothstep(0.0, 0.30, dWall)) * wallSpanMask * 0.56;
                float wallHair = (1.0 - smoothstep(0.006, max(0.042, aaCenter * 1.8), dWall)) * wallSpanMask * wallBreak * 0.74;
                float wallHalo = (1.0 - smoothstep(0.014, 0.13, dWall)) * wallSpanMask * wallBreak * 0.34;

                float flashBoost = 1.0 + _Flash * 1.55;
                float breath = (0.92 + 0.10 * sin(_Phase * 2.9 + _Seed)) * destabFlick * openVis;

                float totalInk = saturate((cInk + bInk + wallShadow + ptPupil) * openVis);
                float3 totalHalo = _ColorHalo.rgb * ((cHalo * 0.28 + bLine * 0.16 + wallHalo * 0.24) * breath * flashBoost);
                float totalLineA = saturate((cLine * 0.95 + bLine * 0.70 + bFine * 0.45 + wallHair * 0.80) * openVis);
                float3 totalLineCol = _ColorLine.rgb * (0.98 * breath * flashBoost);
                float3 totalCore = _ColorCore.rgb * ((cSpine * 1.15 + bLine * 0.30 + wallHair * 0.38 + ptMask * 1.55 * ptPulse) * breath * flashBoost);

                return ComposePremul(totalInk, totalHalo, totalLineCol, totalLineA, totalCore);
            }

            // =========================================================================
            // Mode 2: Suspended Corridor Death-Line Filaments & Floating Void Motes
            // =========================================================================
            half4 EvalCorridorFilaments(Varyings input)
            {
                float openVis = smoothstep(0.16, 0.74, _Open);
                if (openVis <= 0.002) return half4(0, 0, 0, 0);

                float u01 = input.uv0.x;
                float v01 = input.uv0.y;
                float2 pM = input.uvMeters;
                float cardSeed = input.color.g * 17.3 + _Seed;
                float cardWeight = input.color.r;

                float maskU = smoothstep(0.0, 0.14, u01) * (1.0 - smoothstep(0.86, 1.0, u01));
                float maskV = smoothstep(0.0, 0.16, v01) * (1.0 - smoothstep(0.82, 1.0, v01));
                float cardEnv = maskU * maskV * openVis * cardWeight;
                if (cardEnv <= 0.002) return half4(0, 0, 0, 0);

                float destab = saturate(_Destabilize);
                float2 driftP = float2(pM.x, pM.y - _Phase * 0.26) * 0.58 + float2(cardSeed, cardSeed * 0.61);
                float3 vor = SampleVoronoi(driftP, _Phase * 0.52);
                float fHash = frac(sin(floor(_Phase * 16.0 + vor.z * 19.0) * 113.1 + cardSeed) * 43758.5453);
                float flick = lerp(1.0, lerp(0.35, 1.55, fHash), destab);

                // Gossamer calligraphy Death-Line threads suspended in mid-air (~86% crystal-clear air!).
                float sparseGate = smoothstep(0.36, 0.80, 0.5 + 0.5 * sin(pM.x * 0.88 - pM.y * 0.72 + vor.z * 11.2 + _Phase * 0.68));
                float threadAA = max(length(fwidth(pM)) * 0.75, 0.009);
                float threadInk = (1.0 - smoothstep(0.014, 0.058, vor.x)) * sparseGate * cardEnv * 0.48;
                float threadLine = (1.0 - smoothstep(0.005, max(0.032, threadAA * 1.7), vor.x)) * sparseGate * cardEnv * 0.88;
                float threadCore = (1.0 - smoothstep(0.0, max(0.014, threadAA * 1.1), vor.x)) * sparseGate * cardEnv * 0.78;
                float threadPt = (1.0 - smoothstep(0.0, 0.105, vor.y)) * sparseGate * cardEnv * 1.10;

                // Crisp rising luminous & dark-ink void motes floating up out of the severed corridor.
                float2 moteGrid = float2(pM.x * 1.35, (pM.y - _Phase * 0.45) * 1.35) + float2(cardSeed * 1.3, cardSeed * 0.7);
                float2 cell = floor(moteGrid);
                float2 local = frac(moteGrid) - 0.5;
                float h1 = Hash21(cell);
                float h2 = Hash21(cell + float2(19.7, 7.3));
                float2 center = (float2(h1, h2) - 0.5) * 0.60;
                center.x += 0.09 * sin(_Phase * 2.2 + h1 * 6.283);
                float dMote = length(local - center);
                float motePresent = step(0.58, h1);
                float moteBlink = 0.55 + 0.45 * sin(_Phase * 4.2 + h2 * 6.283);
                float moteDot = (1.0 - smoothstep(0.020, 0.075, dMote)) * motePresent * moteBlink * cardEnv;
                bool isDarkInkMote = h2 > 0.72;

                float ink = saturate(threadInk + (isDarkInkMote ? moteDot * 0.68 : 0.0));
                float3 halo = _ColorHalo.rgb * ((threadLine * 0.28 + (isDarkInkMote ? 0.0 : moteDot * 0.32)) * flick);
                float lineA = saturate((threadLine * 0.90 + (isDarkInkMote ? 0.0 : moteDot * 0.82)) * flick);
                float3 lineCol = _ColorLine.rgb * (1.02 * flick);
                float3 core = _ColorCore.rgb * ((threadCore * 0.86 + threadPt * 1.15 + (isDarkInkMote ? 0.0 : moteDot * 1.10)) * flick);

                return ComposePremul(ink, halo, lineCol, lineA, core);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half4 res;
                if (_Mode < 0.5)
                    res = EvalCutBlade(input);
                else if (_Mode < 1.5)
                    res = EvalGroundCrack(input);
                else
                    res = EvalCorridorFilaments(input);

                res.rgb = MixFogColor(res.rgb, half3(0, 0, 0), input.fogFactor);
                return res;
            }
            ENDHLSL
        }
    }
}
