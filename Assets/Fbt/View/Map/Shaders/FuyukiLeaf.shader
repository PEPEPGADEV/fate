Shader "Fbt/Map/FuyukiLeaf"
{
    Properties
    {
        _Atlas ("Foliage Atlas", 2D) = "white" {}
        _Sway ("Sway", Float) = 0.022
        _Cutoff ("Alpha Cutoff", Float) = 0.4
        _InstanceColor ("Instance Color", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ _BAKED_CHUNK
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "FbtMapCommon.hlsl"

            TEXTURE2D(_Atlas); SAMPLER(sampler_Atlas);

            CBUFFER_START(UnityPerMaterial)
                float _Sway;
                float _Cutoff;
                half4 _InstanceColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                float4 custom0 : TEXCOORD2;
                #if defined(_BAKED_CHUNK)
                float4 treeOrigin : TEXCOORD3;
                float4 color : COLOR;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv0 : TEXCOORD2;
                float4 card : TEXCOORD3;
                float rise : TEXCOORD4;
                half3 vBase : TEXCOORD5;
                half3 vDeep : TEXCOORD6;
                half3 vLit : TEXCOORD7;
                half vBlossom : TEXCOORD8;
                float fogFactor : TEXCOORD9;
            };

            float2 Turned(float2 v, float angle)
            {
                float c = cos(angle);
                float s = sin(angle);
                return float2(v.x * c - v.y * s, v.x * s + v.y * c);
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float4 card = v.custom0;
                float t = FbtMapTime();
                float3 posWS;
                float scale;
                float2 corner;
                half4 instCol;

                #if defined(_BAKED_CHUNK)
                instCol = (half4)v.color;
                float3 originWS = TransformObjectToWorld(v.treeOrigin.xyz);
                scale = max(v.treeOrigin.w, 0.001);
                float2 originXZ = UnityPosToFuyukiXZ(originWS);
                float seed = frac(originXZ.x * 0.137 + originXZ.y * 0.291);
                float3 relOS = (v.positionOS.xyz - v.treeOrigin.xyz) / scale;
                float3 p = float3(relOS.x, relOS.y, -relOS.z) * UNITY_TO_FUYUKI;
                corner = v.uv1 * UNITY_TO_FUYUKI;

                float mad = _FbtMadnessParams.x;
                float winter = _FbtWinterAmount;
                float freezeBlend = smoothstep(0.18, 0.46, mad);
                float riseBlend = smoothstep(0.48, 0.76, mad);
                float swayScale = lerp(1.0, 0.12, smoothstep(0.18, 0.72, mad));

                if (card.w > 0.5)
                {
                    float fallSpeed = lerp(1.0, 0.68, winter);
                    float fall = frac(t * lerp(0.075, 0.14, card.z) * fallSpeed + card.y * 7.0 + seed);
                    float up = frac(t * lerp(0.045, 0.085, card.z) + card.y * 7.0 + seed);
                    float swing = card.y * 60.0 + seed * 20.0;
                    float drop = p.y;
                    float yDown = lerp(drop, 0.12, fall * fall * 0.35 + fall * 0.65);
                    float yHover = drop * (0.45 + 0.38 * card.z) + sin(t * 0.6 + swing) * 0.06;
                    float yUp = lerp(0.18, drop + 1.35, up);
                    p.y = lerp(yDown, lerp(yHover, yUp, riseBlend), freezeBlend);
                    float driftPhase = lerp(fall, up, riseBlend);
                    p.x += driftPhase * drop * 0.26 * (1.0 - freezeBlend * 0.55) + sin(driftPhase * 13.0 + swing) * 0.42 * swayScale;
                    p.z += driftPhase * drop * 0.08 + cos(driftPhase * 10.0 + swing * 1.7) * 0.36 * swayScale;
                    float spin = t * lerp(2.0, 4.5, frac(card.y * 13.0)) * lerp(1.0, 0.25, freezeBlend) + swing;
                    corner = Turned(corner, spin * 0.6);
                    corner.x *= lerp(0.25 + 0.75 * abs(sin(spin)), 1.0, winter);
                    float envDown = smoothstep(0.0, 0.04, fall) * (1.0 - smoothstep(0.95, 1.0, fall));
                    float envUp = smoothstep(0.0, 0.08, up) * (1.0 - smoothstep(0.88, 1.0, up));
                    corner *= lerp(envDown, lerp(1.0, envUp, riseBlend), freezeBlend) * lerp(1.0, 1.45, smoothstep(0.18, 0.68, mad)) * lerp(1.0, 0.82, winter);
                }
                else
                {
                    float phase = t * 1.1 + originXZ.x * 0.31 + originXZ.y * 0.23;
                    float lift = max(p.y, 0.0);
                    p.x += sin(phase) * _Sway * lift * swayScale;
                    p.z += cos(phase * 0.8) * _Sway * 0.6 * lift * swayScale;
                    p.xz += float2(sin(t * 1.9 + card.y * 31.0), cos(t * 1.6 + card.y * 17.0)) * (0.035 * swayScale);
                    corner = Turned(corner, sin(t * 1.7 + card.y * 40.0) * (0.06 * swayScale));
                }
                float3 posLocalChunk = v.treeOrigin.xyz + float3(p.x, p.y, -p.z) * (scale / UNITY_TO_FUYUKI);
                posWS = TransformObjectToWorld(posLocalChunk);
                #else
                instCol = _InstanceColor;
                float3 originWS = float3(UNITY_MATRIX_M[0].w, UNITY_MATRIX_M[1].w, UNITY_MATRIX_M[2].w);
                float2 originXZ = UnityPosToFuyukiXZ(originWS);
                float seed = frac(originXZ.x * 0.137 + originXZ.y * 0.291);
                float3 p = float3(v.positionOS.x, v.positionOS.y, -v.positionOS.z) * UNITY_TO_FUYUKI;
                corner = v.uv1 * UNITY_TO_FUYUKI;

                float mad = _FbtMadnessParams.x;
                float winter = _FbtWinterAmount;
                float freezeBlend = smoothstep(0.18, 0.46, mad);
                float riseBlend = smoothstep(0.48, 0.76, mad);
                float swayScale = lerp(1.0, 0.12, smoothstep(0.18, 0.72, mad));

                if (card.w > 0.5)
                {
                    float fallSpeed = lerp(1.0, 0.68, winter);
                    float fall = frac(t * lerp(0.075, 0.14, card.z) * fallSpeed + card.y * 7.0 + seed);
                    float up = frac(t * lerp(0.045, 0.085, card.z) + card.y * 7.0 + seed);
                    float swing = card.y * 60.0 + seed * 20.0;
                    float drop = p.y;
                    float yDown = lerp(drop, 0.12, fall * fall * 0.35 + fall * 0.65);
                    float yHover = drop * (0.45 + 0.38 * card.z) + sin(t * 0.6 + swing) * 0.06;
                    float yUp = lerp(0.18, drop + 1.35, up);
                    p.y = lerp(yDown, lerp(yHover, yUp, riseBlend), freezeBlend);
                    float driftPhase = lerp(fall, up, riseBlend);
                    p.x += driftPhase * drop * 0.26 * (1.0 - freezeBlend * 0.55) + sin(driftPhase * 13.0 + swing) * 0.42 * swayScale;
                    p.z += driftPhase * drop * 0.08 + cos(driftPhase * 10.0 + swing * 1.7) * 0.36 * swayScale;
                    float spin = t * lerp(2.0, 4.5, frac(card.y * 13.0)) * lerp(1.0, 0.25, freezeBlend) + swing;
                    corner = Turned(corner, spin * 0.6);
                    corner.x *= lerp(0.25 + 0.75 * abs(sin(spin)), 1.0, winter);
                    float envDown = smoothstep(0.0, 0.04, fall) * (1.0 - smoothstep(0.95, 1.0, fall));
                    float envUp = smoothstep(0.0, 0.08, up) * (1.0 - smoothstep(0.88, 1.0, up));
                    corner *= lerp(envDown, lerp(1.0, envUp, riseBlend), freezeBlend) * lerp(1.0, 1.45, smoothstep(0.18, 0.68, mad)) * lerp(1.0, 0.82, winter);
                }
                else
                {
                    float phase = t * 1.1 + originXZ.x * 0.31 + originXZ.y * 0.23;
                    float lift = max(p.y, 0.0);
                    p.x += sin(phase) * _Sway * lift * swayScale;
                    p.z += cos(phase * 0.8) * _Sway * 0.6 * lift * swayScale;
                    p.xz += float2(sin(t * 1.9 + card.y * 31.0), cos(t * 1.6 + card.y * 17.0)) * (0.035 * swayScale);
                    corner = Turned(corner, sin(t * 1.7 + card.y * 40.0) * (0.06 * swayScale));
                }
                float3 posLocalUnity = float3(p.x, p.y, -p.z) / UNITY_TO_FUYUKI;
                posWS = TransformObjectToWorld(posLocalUnity);
                scale = length(float3(UNITY_MATRIX_M[0].x, UNITY_MATRIX_M[1].x, UNITY_MATRIX_M[2].x));
                #endif

                float2 cornerUnity = corner / UNITY_TO_FUYUKI;
                float3 camRight = UNITY_MATRIX_V[0].xyz;
                float3 camUp = UNITY_MATRIX_V[1].xyz;
                posWS += (camRight * cornerUnity.x + camUp * cornerUnity.y) * scale;
                FbtApplyDelusionBuildingWarp(posWS);

                o.positionWS = posWS;
                o.positionCS = TransformWorldToHClip(posWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv0 = v.uv0;
                o.card = card;
                o.rise = normalize(corner + float2(0.0, 1e-5)).y;

                half3 vBase = pow(max(instCol.rgb, 0.0h), 2.2h);
                half vBlossom = 1.0h - instCol.a;
                o.vBase = vBase;
                o.vBlossom = vBlossom;
                o.vDeep = lerp(vBase * half3(0.4h, 0.52h, 0.5h), vBase * half3(0.6h, 0.36h, 0.56h), vBlossom);
                o.vLit = lerp(vBase * half3(1.45h, 1.35h, 0.8h) + half3(0.02h, 0.03h, 0.0h), lerp(vBase, half3(1.0h, 0.94h, 0.96h), 0.55h), vBlossom);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half3 CelLight(float3 normalWS, Light light, bool isDirectional)
            {
                float facing = dot(normalWS, light.direction) * 0.5 + 0.5;
                float band = smoothstep(0.3, 0.42, facing) * 0.5 + smoothstep(0.62, 0.74, facing) * 0.5;
                float atten = light.distanceAttenuation * light.shadowAttenuation;
                float reach = isDirectional ? lerp(0.68, 1.0, light.shadowAttenuation) * light.distanceAttenuation : atten;
                return light.color * (half)(reach * lerp(0.34, 1.0, band));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float winter = _FbtWinterAmount;
                half3 albedo;
                half alpha;
                if (i.card.w > 0.5)
                {
                    if (winter > 0.5)
                    {
                        // Transform falling sakura petals into crisp drifting winter snowflakes.
                        float2 flakeP = (i.uv0 - float2(0.5, 0.5)) * 2.4;
                        float r = length(flakeP);
                        float ang = atan2(flakeP.y, flakeP.x);
                        float star = 0.72 + 0.22 * cos(ang * 6.0);
                        alpha = (half)(1.0 - smoothstep(star * 0.68, star, r));
                        albedo = lerp(half3(0.68h, 0.78h, 0.92h), half3(0.92h, 0.96h, 1.00h), (half)(0.45 + 0.45 * i.card.z));
                    }
                    else
                    {
                        float2 spot = (i.uv0 - float2(0.5, 0.5)) * 4.0 - float2(1.0, 0.0);
                        float body = length(spot * float2(1.0, 1.5) + float2(0.1, 0.0));
                        float notch = length((spot - float2(0.95, 0.0)) * float2(1.0, 2.2));
                        alpha = (half)(step(body, 0.88) * step(0.3, notch));
                        albedo = lerp(i.vBase, half3(1.0h, 0.93h, 0.95h), (half)(0.35 + 0.4 * i.card.z)) * (half)lerp(0.8, 1.0, smoothstep(-0.9, 0.3, spot.x));
                    }
                }
                else
                {
                    half4 texel = SAMPLE_TEXTURE2D(_Atlas, sampler_Atlas, i.uv0);
                    float tone = clamp(texel.r * 0.5 + i.card.x * 0.8 - 0.3 + (i.card.z - 0.5) * 0.34 + i.rise * 0.1, 0.0, 1.0);
                    half3 color = tone < 0.5 ? lerp(i.vDeep, i.vBase, (half)(tone * 2.0)) : lerp(i.vBase, i.vLit, (half)(tone * 2.0 - 1.0));
                    half3 accent = lerp(i.vLit, half3(0.7h, 0.16h, 0.32h), i.vBlossom);
                    color = lerp(color, accent, texel.g * lerp(0.3h, 0.36h, i.vBlossom) * (half)lerp(0.5, 1.0, tone));
                    if (winter > 0.001)
                    {
                        // Green park trees -> rich deep winter spruce/pine with crisp snow sitting cleanly on upper boughs.
                        // Sakura trees (vBlossom) -> sculptural hoarfrost ("juhyo") ice-white winter trees with cool slate depth.
                        float topCrown = saturate(i.card.x * 0.62 + i.rise * 0.28 + texel.r * 0.26 + (i.card.z - 0.5) * 0.20);
                        half3 pineDeep = half3(0.032h, 0.082h, 0.095h);
                        half3 pineMid = half3(0.072h, 0.155h, 0.168h);
                        half3 snowCap = half3(0.58h, 0.67h, 0.79h);
                        half3 pineTree = tone < 0.54
                            ? lerp(pineDeep, pineMid, (half)(tone / 0.54))
                            : lerp(pineMid, snowCap, (half)smoothstep(0.52, 0.86, topCrown));
                        pineTree = lerp(pineTree, half3(0.67h, 0.76h, 0.87h), (half)(smoothstep(0.76, 0.96, topCrown) * 0.72));

                        half3 frostDeep = half3(0.19h, 0.28h, 0.42h);
                        half3 frostMid = half3(0.42h, 0.52h, 0.68h);
                        half3 frostLit = half3(0.64h, 0.73h, 0.85h);
                        half3 frostTree = tone < 0.48
                            ? lerp(frostDeep, frostMid, (half)(tone / 0.48))
                            : lerp(frostMid, frostLit, (half)((tone - 0.48) / 0.52));
                        frostTree = lerp(frostTree, half3(0.74h, 0.82h, 0.92h), (half)(texel.g * 0.28 * lerp(0.5, 1.0, tone)));

                        half3 winterCanopy = lerp(pineTree, frostTree, i.vBlossom);
                        color = lerp(color, winterCanopy, (half)winter);
                    }
                    albedo = color * 0.92h;
                    alpha = texel.a;
                }
                clip(alpha - (half)_Cutoff);

                float3 nWS = normalize(i.normalWS);
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = nWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                half4 shadowMask = half4(1.0h, 1.0h, 1.0h, 1.0h);

                Light mainLight = GetMainLight(shadowCoord, i.positionWS, shadowMask);
                half3 totalLight = SampleSH(nWS) + CelLight(nWS, mainLight, true);

                #if defined(_ADDITIONAL_LIGHTS)
                half3 addLight = half3(0.0h, 0.0h, 0.0h);
                uint pixelLightCount = GetAdditionalLightsCount();
                #if USE_CLUSTER_LIGHT_LOOP
                [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                {
                    CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                    Light light = GetAdditionalLight(lightIndex, i.positionWS, shadowMask);
                    addLight += CelLight(nWS, light, false);
                }
                #endif
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light light = GetAdditionalLight(lightIndex, i.positionWS, shadowMask);
                    addLight += CelLight(nWS, light, false);
                LIGHT_LOOP_END
                // Softly compress point-light highlights on bright snow foliage so night streetlamps give warm rim glow without blooming.
                if (winter > 0.001)
                    addLight = lerp(addLight, addLight / (1.0h + addLight * 0.65h), (half)winter);
                totalLight += addLight;
                #endif

                half3 leafEmission = half3(0.0h, 0.0h, 0.0h);
                float mad = _FbtMadnessParams.x;
                float eclipse = _FbtMadnessParams.z;
                if (mad > 0.01 || eclipse > 0.01)
                {
                    if (i.card.w > 0.5)
                    {
                        // Falling/rising petals turn from pink sakura into glowing pale bone-ash & floating crimson cinders in the midnight air.
                        float ashAmt = smoothstep(0.12, 0.50, mad);
                        float isCrimsonFlake = step(0.52, i.card.z);
                        half3 ashOrBlood = lerp(half3(0.78h, 0.82h, 0.92h), half3(0.98h, 0.04h, 0.09h), (half)isCrimsonFlake);
                        albedo = lerp(albedo, ashOrBlood, (half)saturate(ashAmt + eclipse * 0.7));
                        leafEmission = lerp(half3(0.24h, 0.28h, 0.38h), half3(1.18h, 0.032h, 0.088h), (half)isCrimsonFlake)
                            * (half)saturate(ashAmt * 0.92 + eclipse * 0.95);
                    }
                    else
                    {
                        // Strip ALL cheerful sakura pink -> midnight obsidian-ash canopy laced with eerie smoldering blood-crimson leaves!
                        half lum = dot(albedo, half3(0.299h, 0.587h, 0.114h));
                        float deadAmt = saturate(smoothstep(0.08, 0.50, mad) + eclipse * 0.65);
                        float bloodPatch = smoothstep(0.52, 0.84, i.card.z * 0.55 + (0.5 + 0.5 * sin(i.positionWS.x * 0.9 + i.positionWS.z * 1.1)) * 0.45);
                        half3 deadBone = lum * half3(0.34h, 0.38h, 0.52h);
                        half3 charredInk = lum * half3(0.12h, 0.11h, 0.18h);
                        half3 coagBlood = half3(0.28h, 0.014h, 0.034h) * (half)(0.45 + 0.85 * lum);
                        half3 canopy = lerp(deadBone, charredInk, (half)smoothstep(0.35, 0.85, mad));
                        canopy = lerp(canopy, coagBlood, (half)(bloodPatch * smoothstep(0.26, 0.78, mad + eclipse * 0.45)));
                        albedo = lerp(albedo, canopy, (half)deadAmt);
                        leafEmission = half3(0.38h, 0.010h, 0.032h) * (half)(bloodPatch * smoothstep(0.42, 0.94, mad + eclipse * 0.5) * 0.56);
                    }
                }
                FbtApplyWorldMadness(i.positionWS, nWS, albedo, leafEmission);

                half3 col = albedo * totalLight + leafEmission;
                col = MixFog(col, i.fogFactor);
                FbtApplyDelusionMapPostLight(i.positionWS, nWS, col, 1.0);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_local _ _BAKED_CHUNK
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            static const float UNITY_TO_FUYUKI = 2.54;
            float _FbtMapTime;
            float _FbtMapTimeActive;
            float4 _FbtDelusionWorldParams;
            float4 _FbtDelusionWorldOrigin;
            float FbtMapTime() { return _FbtMapTimeActive > 0.5 ? _FbtMapTime : _Time.y; }
            float FbtDelusionHash21Leaf(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }
            float FbtDelusionNoise2DLeaf(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(FbtDelusionHash21Leaf(i), FbtDelusionHash21Leaf(i + float2(1.0, 0.0)), f.x),
                    lerp(FbtDelusionHash21Leaf(i + float2(0.0, 1.0)), FbtDelusionHash21Leaf(i + float2(1.0, 1.0)), f.x),
                    f.y);
            }
            void FbtApplyDelusionLeafShadow(inout float3 posWS)
            {
                float decay = saturate(_FbtDelusionWorldParams.x);
                if (decay <= 0.001) return;
                float dSmooth = decay * decay * (3.0 - 2.0 * decay);
                float distXZ = length(posWS.xz - _FbtDelusionWorldOrigin.xz);
                float jitter = (FbtDelusionNoise2DLeaf(posWS.xz * 0.095) - 0.5) * 4.4;
                float safeRadius = lerp(16.5, -3.5, dSmooth);
                float wave = smoothstep(safeRadius - 5.0, safeRadius + 6.5, distXZ + jitter);
                float local = saturate(max(wave * dSmooth, dSmooth * dSmooth * 0.95));
                if (local <= 0.001) return;
                float t = _FbtDelusionWorldParams.y;
                float blockTiming = FbtDelusionNoise2DLeaf(posWS.xz * 0.055 + float2(2.3, 5.7));
                float blockDepth  = FbtDelusionNoise2DLeaf(posWS.xz * 0.050 + float2(11.4, 3.1));
                float sinkStart   = lerp(0.16, 0.34, blockTiming);
                float sinkLin     = saturate((local - sinkStart) / max(1.0 - sinkStart, 0.05));
                float sinkT       = sinkLin > 1e-4 ? pow(sinkLin, 1.75) : 0.0;
                if (sinkT <= 0.0005) return;
                float tiltAngle = blockTiming * 6.28318 + blockDepth * 3.14159;
                float2 tiltDir  = float2(cos(tiltAngle), sin(tiltAngle));
                float aboveBase = clamp(posWS.y - _FbtDelusionWorldOrigin.y, 0.0, 14.0);
                float tiltAmt   = aboveBase * sinkT * lerp(0.045, 0.095, blockDepth);
                float activeShudder = smoothstep(0.02, 0.25, sinkT) * (1.0 - smoothstep(0.75, 1.0, sinkT) * 0.6);
                float shudder = sin(t * 26.0 + blockTiming * 35.0) * 0.028 * activeShudder;
                posWS.x += tiltDir.x * tiltAmt + shudder;
                posWS.z += tiltDir.y * tiltAmt - shudder;
                posWS.y -= sinkT * lerp(5.0, 8.8, blockDepth);
            }
            TEXTURE2D(_Atlas); SAMPLER(sampler_Atlas);
            CBUFFER_START(UnityPerMaterial)
                float _Sway;
                float _Cutoff;
                half4 _InstanceColor;
            CBUFFER_END
            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                float4 custom0 : TEXCOORD2;
                #if defined(_BAKED_CHUNK)
                float4 treeOrigin : TEXCOORD3;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv0 : TEXCOORD0; float isPetal : TEXCOORD1; };

            Varyings ShadowVert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 posWS;
                float scale;
                float2 corner = v.uv1 * UNITY_TO_FUYUKI;
                #if defined(_BAKED_CHUNK)
                float3 originWS = TransformObjectToWorld(v.treeOrigin.xyz);
                scale = max(v.treeOrigin.w, 0.001);
                float2 originXZ = float2(originWS.x, -originWS.z) * UNITY_TO_FUYUKI;
                float3 relOS = (v.positionOS.xyz - v.treeOrigin.xyz) / scale;
                float3 p = float3(relOS.x, relOS.y, -relOS.z) * UNITY_TO_FUYUKI;
                if (v.custom0.w <= 0.5)
                {
                    float phase = FbtMapTime() * 1.1 + originXZ.x * 0.31 + originXZ.y * 0.23;
                    float lift = max(p.y, 0.0);
                    p.x += sin(phase) * _Sway * lift;
                    p.z += cos(phase * 0.8) * _Sway * 0.6 * lift;
                }
                else
                {
                    corner = 0.0;
                }
                posWS = TransformObjectToWorld(v.treeOrigin.xyz + float3(p.x, p.y, -p.z) * (scale / UNITY_TO_FUYUKI));
                #else
                float3 originWS = float3(UNITY_MATRIX_M[0].w, UNITY_MATRIX_M[1].w, UNITY_MATRIX_M[2].w);
                float2 originXZ = float2(originWS.x, -originWS.z) * UNITY_TO_FUYUKI;
                float3 p = float3(v.positionOS.x, v.positionOS.y, -v.positionOS.z) * UNITY_TO_FUYUKI;
                if (v.custom0.w <= 0.5)
                {
                    float phase = FbtMapTime() * 1.1 + originXZ.x * 0.31 + originXZ.y * 0.23;
                    float lift = max(p.y, 0.0);
                    p.x += sin(phase) * _Sway * lift;
                    p.z += cos(phase * 0.8) * _Sway * 0.6 * lift;
                }
                else
                {
                    corner = 0.0;
                }
                posWS = TransformObjectToWorld(float3(p.x, p.y, -p.z) / UNITY_TO_FUYUKI);
                scale = length(float3(UNITY_MATRIX_M[0].x, UNITY_MATRIX_M[1].x, UNITY_MATRIX_M[2].x));
                #endif
                float2 cornerUnity = corner / UNITY_TO_FUYUKI;
                posWS += (UNITY_MATRIX_V[0].xyz * cornerUnity.x + UNITY_MATRIX_V[1].xyz * cornerUnity.y) * scale;
                FbtApplyDelusionLeafShadow(posWS);
                float3 nrmWS = TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 dir = normalize(_LightPosition - posWS);
                #else
                    float3 dir = _LightDirection;
                #endif
                o.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, nrmWS, dir));
                o.uv0 = v.uv0;
                o.isPetal = v.custom0.w;
                return o;
            }
            half4 ShadowFrag(Varyings i) : SV_Target
            {
                if (i.isPetal > 0.5) discard;
                clip(SAMPLE_TEXTURE2D(_Atlas, sampler_Atlas, i.uv0).a - (half)_Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }
}
