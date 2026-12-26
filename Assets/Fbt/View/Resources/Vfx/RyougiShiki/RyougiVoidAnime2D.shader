Shader "Fbt/RyougiVoidAnime2D"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _NoiseTex ("Washi Paper & Watercolor Grain", 2D) = "gray" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.45
        _OutlineColor ("Warm Sepia Anime Lineart (sRGB)", Color) = (0.24, 0.16, 0.15, 1.0)
        _OutlineWidth ("Outline Width", Range(0, 0.02)) = 0.00055
        _SkyMistColor ("Warm Ivory Canvas Mist (sRGB)", Color) = (0.996, 0.980, 0.946, 1.0)
        // _AnimeParams = (EyeAwaken01, RealmAlpha, PartMode, FlashAmt)
        // PartMode: 0=Kimono/Cloth, 1=Face/Skin, 2=Eye, 3=Hair, 4=Katana/Gold, 5=HairFlower/Crimson
        _AnimeParams ("EyeAwaken01, RealmAlpha, PartMode, FlashAmt", Vector) = (0, 1, 0, 0)
        // _FadeRange = (BladeSheenPos01, BladeSheenInt, OutlineScale, FlattenAmount)
        _FadeRange ("BladeSheenPos, BladeSheenInt, OutlineScale, FlattenAmount", Vector) = (0, 0, 1, 0.10)
        // _PortraitPivot = (PivotWS.xyz, PortraitPresence01)
        _PortraitPivot ("Portrait Pivot WS, PortraitPresence", Vector) = (0, 0, 0, 1.0)
        // _CropWindow = (MinScreenV, MaxScreenV, VertFeather, HorizHalfSpan)
        _CropWindow ("MinV, MaxV, VertFeather, HorizHalfSpan", Vector) = (0.56, 0.99, 0.095, 0.44)
    }

    SubShader
    {
        // Renders at Background+70 — AFTER Sky (Background+40) & Floor Wash (Background+50),
        // and BEFORE Playable Fighters (Geometry 2000), World Petals, Spatial Cuts, and 2D Canvas Overlay.
        // 3-pass painterly 3D-to-2D anime key-visual treatment:
        //   Pass 0 Depth Prepass (zero submesh ghosting!)
        //   Pass 1 Hairline Warm Sepia Ink Outline
        //   Pass 2 Smooth Analytical Anime Face + Backlit High-Key Washi-Paper Silk Kimono + Mirror-Steel Katana + Canon Mystic Eyes!
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Background+70"
            "IgnoreProjector" = "True"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);  SAMPLER(sampler_BaseMap);
        TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Cutoff;
            half4 _OutlineColor;
            float _OutlineWidth;
            half4 _SkyMistColor;
            float4 _AnimeParams;
            float4 _FadeRange;
            float4 _PortraitPivot;
            float4 _CropWindow;
        CBUFFER_END

        float3 SrgbToLin(float3 c)
        {
            return pow(max(c, 0.0), 2.2);
        }

        // Organic washi-paper brush feathering in portrait mode, razor-clean horizontal cut-in strip in Act 1!
        float EvalAccentCropMask(float2 screenUV)
        {
            float minV = _CropWindow.x;
            float maxV = _CropWindow.y;
            float vSoft = max(0.008, _CropWindow.z);
            float hSpan = max(0.18, _CropWindow.w);
            float isStrip = smoothstep(0.04, 0.015, vSoft);

            float brush = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, screenUV * float2(3.8, 2.6), 0).r;
            float organic = (brush - 0.5) * vSoft * 0.62 * (1.0 - isStrip);

            float bot = smoothstep(minV + organic, minV + vSoft + organic, screenUV.y);
            float top = 1.0 - smoothstep(maxV - lerp(vSoft * 0.55, 0.006, isStrip), maxV, screenUV.y);
            float dx = abs(screenUV.x - 0.5);
            float side = 1.0 - smoothstep(hSpan - 0.11 + organic * 0.4, hSpan + organic * 0.4, dx);
            return saturate(bot * top * side);
        }

        float3 Apply2DFlatten(float3 posWS)
        {
            float flatten = saturate(_FadeRange.w);
            if (flatten <= 0.001) return posWS;
            float3 pivot = _PortraitPivot.xyz;
            float3 viewFwd = normalize(pivot - _WorldSpaceCameraPos.xyz);
            float3 rel = posWS - pivot;
            float depthAlong = dot(rel, viewFwd);
            return posWS - viewFwd * (depthAlong * flatten);
        }
        ENDHLSL

        // Pass 0: Depth-Only Front-Face Prepass (guarantees 0 internal submesh ghosting!)
        Pass
        {
            Name "VoidDepthPrepass"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Back
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertDepth
            #pragma fragment FragDepth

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

            Varyings VertDepth(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = Apply2DFlatten(TransformObjectToWorld(IN.positionOS.xyz));
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 FragDepth(Varyings IN) : SV_Target
            {
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                float presence = EvalAccentCropMask(screenUV) * saturate(_AnimeParams.y) * saturate(_PortraitPivot.w);
                if (presence <= 0.015) discard;
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                clip(tex.a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }

        // Pass 1: Hairline Warm Sepia-Ink 2D Silhouette Lineart (ultra-thin pen-ink contour, zero chunky PS2 shell!)
        Pass
        {
            Name "VoidSepiaOutline"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Front
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertOutline
            #pragma fragment FragOutline

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings VertOutline(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = Apply2DFlatten(TransformObjectToWorld(IN.positionOS.xyz));
                float3 normalWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                float3 toCam = _WorldSpaceCameraPos.xyz - posWS;
                float camDist = length(toCam);
                float3 viewFwd = -toCam / max(0.001, camDist);
                float width = _OutlineWidth * _FadeRange.z * clamp(camDist, 14.0, 82.0);
                posWS += normalWS * width + viewFwd * (width * 2.4);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 FragOutline(Varyings IN) : SV_Target
            {
                if (_FadeRange.z <= 0.01) discard;
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                float presence = EvalAccentCropMask(screenUV) * saturate(_AnimeParams.y) * saturate(_PortraitPivot.w);
                if (presence <= 0.02) discard;

                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                clip(tex.a - _Cutoff);

                float edgeA = smoothstep(0.02, 0.62, presence) * 0.68;
                float3 col = lerp(SrgbToLin(_OutlineColor.rgb), SrgbToLin(_SkyMistColor.rgb) * 1.44, saturate(_AnimeParams.w) * 0.78);
                return half4(col, edgeA);
            }
            ENDHLSL
        }

        // Pass 2: Stylized High-Key Watercolor / Washi-Paper 2D Anime Key-Visual Shading + Mirror-Steel Katana + Canon Mystic Eyes!
        Pass
        {
            Name "VoidAnimeKeyVisual"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float2 uv2        : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float2 uv2        : TEXCOORD1;
                float3 posWS      : TEXCOORD2;
                float3 normalWS   : TEXCOORD3;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.posWS = Apply2DFlatten(TransformObjectToWorld(IN.positionOS.xyz));
                OUT.normalWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                OUT.positionCS = TransformWorldToHClip(OUT.posWS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.uv2 = IN.uv2;
                return OUT;
            }

            float3 BoostSaturation(float3 c, float sat)
            {
                float luma = dot(c, float3(0.299, 0.587, 0.114));
                return max(0.0, lerp(luma.xxx, c, sat));
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                float crop = EvalAccentCropMask(screenUV);
                float realmAlpha = saturate(_AnimeParams.y);
                float presence = saturate(crop * realmAlpha * saturate(_PortraitPivot.w));
                if (presence <= 0.015) discard;

                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                clip(tex.a - _Cutoff);

                float eyeAwaken = saturate(_AnimeParams.x);
                int partMode = (int)round(_AnimeParams.z);
                float flashAmt = saturate(_AnimeParams.w);

                float3 N = normalize(IN.normalWS);
                float3 rayFromCam = normalize(IN.posWS - _WorldSpaceCameraPos.xyz);
                float3 V = -rayFromCam;
                float3 L = normalize(float3(-0.46, 0.52, -0.72));
                float ndotl = dot(N, L);
                float ndotv = saturate(dot(N, V));
                float bakedAo = 1.0 - saturate(IN.uv2.x) * 0.34;

                // Subtle screen-space Japanese washi-paper watercolor texture unifying 3D mesh into hand-painted 2D art!
                float paperGrain = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, screenUV * float2(6.5, 3.8)).r;
                float paperTint = lerp(0.955, 1.045, paperGrain);
                float3 sunlitRimCol = SrgbToLin(float3(1.00, 0.972, 0.922)) * 1.48;
                float3 sepiaInkLin = SrgbToLin(_OutlineColor.rgb);
                float3 col = tex.rgb;

                if (partMode == 2)
                {
                    // CANON KARA NO KYOUKAI MYSTIC EYES OF DEATH PERCEPTION (直死の魔眼)!
                    float maxC = max(col.r, max(col.g, col.b));
                    float minC = min(col.r, min(col.g, col.b));
                    float darkPupil = 1.0 - smoothstep(0.012, 0.055, maxC);
                    float scleraMask = smoothstep(0.42, 0.72, minC);
                    float eyeR = length(IN.uv - float2(0.5, 0.5));
                    float texPink = saturate((col.r - col.g * 1.30) * 8.5);
                    float uvRing = exp(-pow((eyeR - 0.108) / 0.014, 2.0));
                    float pinkRing = saturate(max(texPink, uvRing * 0.94)) * (1.0 - scleraMask);
                    float blueIris = saturate((col.b - col.g * 0.45) * 4.2 + exp(-pow((eyeR - 0.132) / 0.045, 2.0)) * 0.55)
                        * (1.0 - scleraMask) * (1.0 - darkPupil * 0.85) * (1.0 - pinkRing * 0.80);
                    float cyanCore = saturate((col.g + col.b - col.r * 1.15) * 2.2) * blueIris;

                    float3 calmEye = lerp(
                        BoostSaturation(col, 1.34) * float3(1.04, 1.08, 1.16),
                        SrgbToLin(float3(0.99, 0.99, 1.00)) * 1.30,
                        scleraMask);
                    calmEye = lerp(calmEye, float3(0.010, 0.008, 0.015), darkPupil * 0.94);

                    float3 cyanGlow = lerp(SrgbToLin(float3(0.04, 0.50, 0.95)), SrgbToLin(float3(0.32, 0.98, 1.00)), saturate(blueIris * 0.75 + cyanCore * 0.65)) * 1.92;
                    float3 magentaGlow = SrgbToLin(float3(1.00, 0.10, 0.56)) * 2.65;

                    float3 awakeEye = calmEye;
                    awakeEye = lerp(awakeEye, cyanGlow, saturate(blueIris * 1.38));
                    awakeEye = lerp(awakeEye, magentaGlow, saturate(pinkRing * 1.20));
                    awakeEye = lerp(awakeEye, float3(0.006, 0.005, 0.012), darkPupil * (1.0 - pinkRing * 0.65) * 0.97);

                    col = lerp(calmEye, awakeEye, eyeAwaken);
                }
                else if (partMode == 1)
                {
                    // Face & Skin: SMOOTH ANALYTICAL ANIME NORMAL (kills jagged low-poly facets & nose/cheek smudges!)
                    float3 smoothN = normalize(lerp(N, normalize(V + float3(-0.22, 0.24, 0.0)), 0.78));
                    float smoothNdotL = dot(smoothN, L);
                    float3 skinBase = lerp(BoostSaturation(col, 1.12), SrgbToLin(float3(0.99, 0.90, 0.84)), 0.14) * 1.18;
                    float faceStep = smoothstep(-0.28, 0.28, smoothNdotL);
                    float3 warmShadow = skinBase * SrgbToLin(float3(0.88, 0.76, 0.71));
                    float3 warmLit = skinBase * SrgbToLin(float3(1.04, 1.00, 0.96));
                    col = lerp(warmShadow, warmLit, faceStep);
                    float faceAo = 1.0 - saturate(IN.uv2.x) * 0.16;
                    col *= lerp(SrgbToLin(float3(0.92, 0.83, 0.79)), float3(1.0, 1.0, 1.0), faceAo);
                    float faceRim = pow(1.0 - ndotv, 2.8);
                    col = lerp(col, sunlitRimCol, faceRim * 0.22);
                    float jawInk = smoothstep(0.20, 0.04, ndotv);
                    col = lerp(col, sepiaInkLin * 1.15, jawInk * 0.34);
                }
                else if (partMode == 3)
                {
                    // Hair: deep velvety warm chestnut-espresso watercolor ink + soft sunlit backlit halo softening polygon spikes!
                    float3 chestnut = pow(max(col, 0.001), 1.46) * SrgbToLin(float3(0.60, 0.42, 0.39)) * paperTint;
                    float celStep = smoothstep(-0.12, 0.20, ndotl);
                    float3 hairShadow = chestnut * SrgbToLin(float3(0.58, 0.50, 0.52));
                    float3 hairLit = chestnut * SrgbToLin(float3(1.12, 1.04, 1.00));
                    col = lerp(hairShadow, hairLit, celStep) * lerp(0.76, 1.0, bakedAo);

                    float3 hairHalf = normalize(V + float3(-0.14, 0.46, 0.0) + L * 0.36);
                    float hBand = smoothstep(0.85, 0.92, saturate(dot(N, hairHalf)))
                        * (1.0 - smoothstep(0.94, 0.99, saturate(dot(N, hairHalf))) * 0.50);
                    col += SrgbToLin(float3(0.98, 0.88, 0.80)) * (hBand * 0.20 * (0.35 + 0.65 * celStep));

                    // Luminous sunlit backlit rim melts spiky low-poly hair tips cleanly into the ivory sky!
                    float hairRim = pow(1.0 - ndotv, 2.3);
                    col = lerp(col, sunlitRimCol, hairRim * 0.38);
                }
                else if (partMode == 4)
                {
                    // KATANA: RAZOR-SHARP ANIME MIRROR-STEEL MATCAP (kills dull lavender plastic tube look!)
                    float maxC = max(col.r, max(col.g, col.b));
                    float minC = min(col.r, min(col.g, col.b));
                    float luma = dot(col, float3(0.299, 0.587, 0.114));
                    float isSteel = (1.0 - smoothstep(0.05, 0.16, maxC - minC)) * smoothstep(0.08, 0.26, luma);

                    // Ornate gold tsuba / silk hilt base
                    float3 hiltCol = BoostSaturation(col, 1.32) * 1.18;
                    float hiltStep = smoothstep(-0.10, 0.16, ndotl);
                    hiltCol = lerp(hiltCol * SrgbToLin(float3(0.60, 0.56, 0.62)), hiltCol * SrgbToLin(float3(1.22, 1.16, 1.08)), hiltStep);

                    // Mirror-steel anime katana: crisp deep sumi-indigo ridge vs blazing silver-white sunlit cutting edge!
                    float3 H = normalize(L + V);
                    float bladeBand = smoothstep(-0.08, 0.22, dot(N, normalize(L + float3(0.15, 0.35, -0.45))));
                    float3 steelDark  = SrgbToLin(float3(0.24, 0.28, 0.38)) * 1.05;
                    float3 steelBright = SrgbToLin(float3(0.94, 0.97, 1.00)) * 1.58;
                    float3 steelCol = lerp(steelDark, steelBright, bladeBand);
                    float edgeGleam = pow(1.0 - ndotv, 1.9) * 0.65 + smoothstep(0.76, 0.92, saturate(dot(N, H))) * 0.90;
                    steelCol += float3(1.45, 1.58, 1.72) * edgeGleam;

                    col = lerp(hiltCol, steelCol, isSteel);

                    // Razor-bright animated traveling anime sheen gliding along the katana steel!
                    float sheenPos = _FadeRange.x;
                    float sheenInt = saturate(_FadeRange.y);
                    if (sheenInt > 0.01)
                    {
                        float diagCoord = saturate(screenUV.x * 1.35 - screenUV.y * 0.45 + 0.08);
                        float sheenWave = exp(-pow((diagCoord - sheenPos) * 14.0, 2.0));
                        col += float3(2.10, 2.25, 2.45) * sheenWave * sheenInt * (0.35 + 0.65 * isSteel);
                    }
                }
                else if (partMode == 5)
                {
                    // Hair Peony Flower & Crimson Inner Collar / Sleeve Linings: luminous rich scarlet & soft sakura watercolor!
                    float3 richFloral = pow(max(BoostSaturation(col, 1.28), 0.001), 1.04) * 1.18 * paperTint;
                    float celStep = smoothstep(-0.14, 0.18, ndotl);
                    float3 flShadow = richFloral * SrgbToLin(float3(0.78, 0.66, 0.70));
                    float3 flLit = richFloral * SrgbToLin(float3(1.08, 1.03, 1.00));
                    col = lerp(flShadow, flLit, celStep) * lerp(0.80, 1.0, bakedAo);
                    float flRim = pow(1.0 - ndotv, 2.4);
                    col = lerp(col, sunlitRimCol, flRim * 0.32);
                }
                else
                {
                    // Kimono & Sleeves: HIGH-KEY SUNLIT WASHI-PAPER IVORY SILK (harmonizes blurry low-res textures into airy anime key-art!)
                    float3 clothDesat = lerp(col, dot(col, float3(0.299, 0.587, 0.114)).xxx * float3(1.04, 0.99, 0.95), 0.28);
                    float3 clothBase = lerp(clothDesat * 1.24, SrgbToLin(float3(0.99, 0.95, 0.90)) * 1.34, 0.26) * paperTint;
                    float celStep = smoothstep(-0.12, 0.20, ndotl);
                    float3 celShadow = clothBase * SrgbToLin(float3(0.83, 0.77, 0.82));
                    float3 celLit = clothBase * SrgbToLin(float3(1.06, 1.03, 1.00));
                    col = lerp(celShadow, celLit, celStep) * lerp(0.82, 1.0, bakedAo);

                    // Strong backlit sunlit ivory rim blends bulky sleeve curves seamlessly into luminous watercolor atmosphere!
                    float clothRim = pow(1.0 - ndotv, 2.0);
                    col = lerp(col, sunlitRimCol, clothRim * 0.46);
                    float foldInk = smoothstep(0.18, 0.04, ndotv) * (1.0 - clothRim * 0.5);
                    col = lerp(col, sepiaInkLin * 1.30, foldInk * 0.20);
                }

                float edgeA = smoothstep(0.015, 0.64, presence);
                col = lerp(col, SrgbToLin(_SkyMistColor.rgb) * 1.44, flashAmt * 0.78);

                return half4(col, edgeA);
            }
            ENDHLSL
        }
    }
}
