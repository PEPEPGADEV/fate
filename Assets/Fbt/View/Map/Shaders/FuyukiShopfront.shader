Shader "Fbt/Map/FuyukiShopfront"
{
    Properties
    {
        _Glow ("Interior Glow", Float) = 0.6
        _ReflectTint ("Reflect Tint", Color) = (0.3, 0.34, 0.4, 1)
        _FrameColor ("Frame Color", Color) = (0.34, 0.36, 0.39, 1)
        _Seed ("Seed", Float) = 0.0
        _FadeAlpha ("Fade Alpha", Range(0, 1)) = 1.0
        [HideInInspector] _SrcBlend ("SrcBlend", Float) = 1
        [HideInInspector] _DstBlend ("DstBlend", Float) = 0
        [HideInInspector] _ZWrite ("ZWrite", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ _FBT_DITHER_FADE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "FbtMapCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Glow;
                half4 _ReflectTint, _FrameColor;
                float _Seed;
                float _FadeAlpha;
            CBUFFER_END

            static const float GLASS_H = 3.2;
            static const float CEIL = 2.6;
            static const float RACK_Z = 0.35;
            static const float RACK_TOP = 1.1;
            static const float GONDOLA_Z = 1.0;
            static const float GONDOLA_DEPTH = 0.9;
            static const float GONDOLA_TOP = 1.5;
            static const float BACK_Z = 4.2;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 tangentWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                FbtApplyBuildingMadnessWarp(posWS);
                FbtApplyBuildingAngraDevour(posWS, 1.0);
                FbtApplyDelusionBuildingWarp(posWS, 1.0);
                o.positionWS = posWS;
                o.positionCS = TransformWorldToHClip(posWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.tangentWS = TransformObjectToWorldDir(v.tangentOS.xyz);
                o.uv = v.uv;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float H1(float n) { return frac(sin(n * 127.1 + _Seed * 31.7) * 43758.5453); }

            float3 Goods(float n)
            {
                float k = floor(H1(n) * 7.0);
                float3 c = float3(0.86, 0.2, 0.22);
                if (k == 1.0) c = float3(0.95, 0.78, 0.2);
                else if (k == 2.0) c = float3(0.2, 0.45, 0.85);
                else if (k == 3.0) c = float3(0.92, 0.45, 0.62);
                else if (k == 4.0) c = float3(0.25, 0.7, 0.45);
                else if (k == 5.0) c = float3(0.95, 0.56, 0.2);
                else if (k == 6.0) c = float3(0.95, 0.94, 0.9);
                return lerp(c, float3(0.78, 0.78, 0.78), 0.28);
            }

            bool DoorBay(float x) { return x > 2.0 && x < 4.0; }
            bool GondolaAt(float x) { return frac((x + 0.4) / 3.0) < 0.62; }

            float3 ShelfFace(float x, float y, float id)
            {
                float level = floor((y - 0.1) / 0.32);
                float ly = y - 0.1 - level * 0.32;
                if (y < 0.1) return float3(0.42, 0.43, 0.45);
                if (ly < 0.03) return float3(0.88, 0.88, 0.86);
                float g = floor(x / 0.45 + level * 3.7) + id + level * 17.0;
                float ph = 0.15 + 0.11 * H1(g + 0.5);
                if (ly - 0.03 < ph)
                {
                    float facing = step(0.85, frac(x / 0.09));
                    return Goods(g) * (1.0 - 0.12 * facing);
                }
                return float3(0.3, 0.31, 0.33);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                #if defined(_FBT_DITHER_FADE)
                FbtDitherFadeClip(i.positionCS.xy, _FadeAlpha);
                #endif
                float gx = i.uv.x * 8.0;
                float gy = -i.uv.y * GLASS_H;
                float3 view = normalize(i.positionWS - _WorldSpaceCameraPos);
                float3 n = normalize(i.normalWS);
                if (dot(n, view) > 0.0) n = -n;
                float3 t = normalize(i.tangentWS - n * dot(i.tangentWS, n));
                float dx = dot(view, t);
                float dy = view.y;
                float dz = max(dot(view, -n), 0.02);

                float bayEdge = abs(gx - round(gx / 2.0) * 2.0);
                bool frame = bayEdge < 0.04 || gy > CEIL;
                bool door = DoorBay(gx);
                if (!door && gy < 0.22) frame = true;
                if (door && (abs(gx - 3.0) < 0.03 || gy > CEIL - 0.06)) frame = true;

                if (frame)
                {
                    half3 c = _FrameColor.rgb;
                    if (gy > CEIL)
                    {
                        c = lerp(half3(0.62h, 0.64h, 0.66h), _FrameColor.rgb, (half)step(gy, CEIL + 0.07));
                        if (door && abs(gx - 3.0) < 0.22 && gy < CEIL + 0.22) c = half3(0.12h, 0.13h, 0.14h);
                    }
                    else if (gy < 0.22)
                    {
                        c = _FrameColor.rgb * 0.7h;
                    }
                    half3 frameEm = half3(0.0h, 0.0h, 0.0h);
                    half frameSmooth = 0.6h;
                    FbtApplyWorldWinter(i.positionWS, n, 0.85, c, frameSmooth, frameEm);
                    return FbtLitPBR(i.positionCS, i.positionWS, n, c, 0.5h, frameSmooth, frameEm, 1.0h, i.fogFactor, 1.0);
                }
                else
                {
                    float best = 1e6;
                    float3 col = float3(0.0, 0.0, 0.0);
                    float hitZ = 0.0;
                    float tt;

                    tt = RACK_Z / dz;
                    {
                        float x = gx + dx * tt;
                        float y = gy + dy * tt;
                        if (y > 0.0 && y < RACK_TOP && !(x > 1.75 && x < 4.25) && tt < best)
                        {
                            best = tt; hitZ = RACK_Z;
                            if (y < 0.2) col = float3(0.3, 0.3, 0.31);
                            else if (y < 0.55)
                            {
                                float spine = floor(x / 0.12);
                                col = Goods(spine + 900.0) * 0.8;
                                if (y > 0.5 || frac(x / 0.12) < 0.08) col = float3(0.28, 0.28, 0.3);
                            }
                            else
                            {
                                float cover = floor(x / 0.22);
                                float topH = RACK_TOP - 0.03 - 0.05 * H1(cover + 3.0);
                                col = y > topH ? float3(0.32, 0.33, 0.35) : Goods(cover + 40.0);
                                if (y < topH && y > topH - 0.06) col = float3(0.95, 0.95, 0.93);
                                if (frac(x / 0.22) < 0.06) col *= 0.7;
                            }
                        }
                    }

                    tt = GONDOLA_Z / dz;
                    {
                        float x = gx + dx * tt;
                        float y = gy + dy * tt;
                        if (y > 0.0 && y < GONDOLA_TOP && GondolaAt(x) && tt < best)
                        {
                            best = tt; hitZ = GONDOLA_Z;
                            col = ShelfFace(x, y, 100.0);
                        }
                    }

                    if (dy < 0.0 && gy > GONDOLA_TOP)
                    {
                        tt = (GONDOLA_TOP - gy) / dy;
                        float z = dz * tt;
                        float x = gx + dx * tt;
                        if (z > GONDOLA_Z && z < GONDOLA_Z + GONDOLA_DEPTH && GondolaAt(x) && tt < best)
                        {
                            best = tt; hitZ = z;
                            col = lerp(float3(0.84, 0.84, 0.82), Goods(floor(x / 0.45) + 300.0), 0.35);
                        }
                    }

                    tt = BACK_Z / dz;
                    {
                        float x = gx + dx * tt;
                        float y = gy + dy * tt;
                        if (y > 0.0 && y < CEIL && tt < best)
                        {
                            best = tt; hitZ = BACK_Z;
                            bool fridge = frac(x / 9.0 + 0.2) < 0.45;
                            if (y > 2.0) col = (y > 2.12 && y < 2.32) ? float3(0.25, 0.55, 0.4) : float3(0.9, 0.9, 0.88);
                            else if (fridge)
                            {
                                col = ShelfFace(x, y, 500.0) * float3(0.9, 1.0, 1.08) + float3(0.05, 0.08, 0.1);
                                if (frac(x / 0.75) < 0.05) col = float3(0.6, 0.62, 0.65);
                            }
                            else col = ShelfFace(x, y, 700.0);
                        }
                    }

                    if (dy < 0.0)
                    {
                        tt = -gy / dy;
                        if (tt < best)
                        {
                            best = tt;
                            float z = dz * tt;
                            float x = gx + dx * tt;
                            hitZ = z;
                            float2 tile = frac(float2(x, z) / 0.5);
                            col = float3(0.44, 0.43, 0.41);
                            if (min(tile.x, tile.y) < 0.03) col *= 0.85;
                            col += float3(0.14, 0.14, 0.14) * smoothstep(0.12, 0.0, abs(frac(z / 1.2) - 0.5));
                            if (DoorBay(x) && x > 2.3 && x < 3.7 && z < 0.9) col = float3(0.22, 0.26, 0.28);
                            col *= 1.0 - 0.25 * smoothstep(0.6, 0.0, abs(z - GONDOLA_Z)) * (GondolaAt(x) ? 1.0 : 0.0);
                        }
                    }
                    else
                    {
                        tt = (CEIL - gy) / max(dy, 0.001);
                        if (tt < best)
                        {
                            best = tt;
                            float z = dz * tt;
                            hitZ = z;
                            col = float3(0.9, 0.9, 0.89);
                            float lamp = abs(frac(z / 1.2) - 0.5);
                            if (lamp < 0.05) col = float3(1.6, 1.6, 1.55);
                        }
                    }

                    col *= lerp(1.0, 0.72, clamp(hitZ / BACK_Z, 0.0, 1.0));
                    col *= float3(0.84, 0.92, 0.92);

                    float mad = _FbtMadnessParams.x;
                    float eclipse = _FbtMadnessParams.z;
                    float blackout = _FbtMadnessHeroPos.w;
                    float shopGlowScale = 1.0;
                    if (mad > 0.01 || eclipse > 0.01 || blackout > 0.01)
                    {
                        float tShop = FbtMapTime();
                        // Desaturate cheerful shelves into cold, clinical fluorescent pallor + erratic dying-tube flicker.
                        float lum = dot(col, float3(0.299, 0.587, 0.114));
                        col = lerp(col, lum * float3(0.70, 0.80, 0.78), saturate(mad * 0.78 + eclipse * 0.4));
                        if (mad > 0.18)
                        {
                            float flickStep = floor(tShop * (7.0 + frac(_Seed * 0.37) * 5.0));
                            float flickHash = H1(flickStep + 313.0);
                            float flickAmt = smoothstep(0.18, 0.72, mad);
                            float tubeDim = flickHash < (0.14 + 0.16 * flickAmt) ? 0.18 : (flickHash < 0.32 ? 0.62 : 1.0);
                            shopGlowScale *= lerp(1.0, tubeDim, flickAmt);
                        }

                        // At 65+ stacks, ONE solitary dark humanoid silhouette with glowing red pinprick eyes stands behind a shop bay,
                        // vanishing smoothly if Tohno approaches within 6.2-9.2 m to inspect the glass.
                        float watcherStr = smoothstep(0.30, 0.62, mad);
                        if (watcherStr > 0.01 && !door)
                        {
                            float heroDist = length(i.positionWS.xz - _FbtMadnessHeroPos.xz);
                            float farFade = smoothstep(6.2, 9.2, heroDist) * (1.0 - smoothstep(18.0, 26.0, heroDist));
                            float bayId = floor(gx * 0.5);
                            // Pick strictly one non-door bay (0, 2, or 3) per storefront so it is a lone stalker, never a row of clones.
                            float chosenBay = H1(77.0) < 0.34 ? 0.0 : (H1(77.0) < 0.67 ? 2.0 : 3.0);
                            float bayPick = 1.0 - step(0.5, abs(bayId - chosenBay));
                            if (farFade * bayPick > 0.01)
                            {
                                float wt = 1.48 / dz;
                                float wx = frac((gx + dx * wt) * 0.5) - 0.5;
                                float wy = gy + dy * wt;
                                // Organic humanoid silhouette: oval head + neck + sloped shoulders tapering into coat.
                                float head = 1.0 - smoothstep(0.072, 0.092, length(float2(wx * 1.40, (wy - 1.56) * 0.88)));
                                float neck = (1.0 - smoothstep(0.032, 0.048, abs(wx))) * step(1.38, wy) * (1.0 - step(1.49, wy));
                                float shoulderY = saturate((wy - 1.15) / 0.28);
                                float halfW = lerp(0.155, 0.215, 1.0 - shoulderY * shoulderY * 0.65);
                                float body = (1.0 - smoothstep(halfW - 0.02, halfW + 0.02, abs(wx))) * step(0.18, wy) * (1.0 - smoothstep(1.36, 1.44, wy));
                                float sil = saturate(max(max(head, neck), body)) * watcherStr * farFade * bayPick;
                                col = lerp(col, float3(0.008, 0.006, 0.014), sil * 0.96);
                                float eyeL = 1.0 - smoothstep(0.011, 0.022, length(float2((wx + 0.022) * 1.45, wy - 1.58)));
                                float eyeR = 1.0 - smoothstep(0.011, 0.022, length(float2((wx - 0.022) * 1.45, wy - 1.58)));
                                float eyes = saturate(eyeL + eyeR) * sil;
                                col += float3(2.40, 0.06, 0.12) * eyes;
                            }
                        }

                        if (eclipse > 0.01)
                        {
                            col = lerp(col, float3(lum * 0.42, lum * 0.05, lum * 0.07), eclipse * 0.82);
                            shopGlowScale *= lerp(1.0, 0.46, eclipse);
                        }
                        if (blackout > 0.01)
                            shopGlowScale *= lerp(1.0, 0.14, blackout);
                    }

                    float fres = 0.22 + 0.5 * pow(1.0 - dz, 4.0);
                    float s = frac((gx * 0.55 + gy) / 4.5);
                    float streak = smoothstep(0.0, 0.01, s - 0.52) * smoothstep(0.0, 0.01, 0.6 - s)
                        + 0.6 * smoothstep(0.0, 0.006, s - 0.64) * smoothstep(0.0, 0.006, 0.665 - s);
                    float refl = clamp(fres + 0.3 * streak, 0.0, 0.9);
                    half3 albedo = _ReflectTint.rgb * (half)refl;
                    float winter = _FbtWinterAmount;
                    float effectiveGlow = winter > 0.001 ? max(_Glow, lerp(_Glow, 0.62, winter)) : _Glow;
                    half3 emission = (half3)(col * (1.0 - refl) * effectiveGlow * shopGlowScale);
                    if (winter > 0.001)
                    {
                        // Cozy warm Christmas convenience-store interior, frosted snow corners, twinkling top-edge fairy lights,
                        // and a festive pine wreath / star decal inside each window bay!
                        float tShopW = FbtMapTime();
                        float bayU = frac(gx * 0.5);
                        float edgeX = min(bayU, 1.0 - bayU);
                        float edgeY = min(saturate(gy / CEIL), 1.0 - saturate(gy / CEIL));
                        float cornerFrost = (1.0 - smoothstep(0.02, 0.26, min(edgeX, edgeY))) * (0.48 + 0.52 * FbtWinterFbm(float2(gx * 1.7, gy * 1.7)));
                        // Frost sill accumulation along bottom of glass.
                        float bottomSnow = (1.0 - smoothstep(0.18, 0.38, gy)) * (0.55 + 0.45 * FbtWinterFbm(float2(gx * 2.4, 1.3)));
                        float frostTotal = saturate(max(cornerFrost, bottomSnow * 0.85));
                        albedo = lerp(albedo, half3(0.66h, 0.77h, 0.90h), (half)(frostTotal * winter * 0.72));
                        emission *= lerp(half3(1.0h, 1.0h, 1.0h), half3(1.16h, 1.06h, 0.86h), (half)(winter * (1.0 - frostTotal * 0.45)));

                        // Twinkling Christmas string lights draped along upper glass edge (subtle catenary swag per 2 m bay).
                        float swagY = CEIL - 0.11 - 0.16 * sin(bayU * 3.14159);
                        float bulbIdx = floor(gx * 4.5);
                        float bulbLocalX = frac(gx * 4.5) - 0.5;
                        float bulbDist = length(float2(bulbLocalX * 0.22, gy - swagY));
                        float bulbGlow = (1.0 - smoothstep(0.015, 0.075, bulbDist));
                        float bulbCore = (1.0 - smoothstep(0.008, 0.028, bulbDist));
                        float bKind = fmod(bulbIdx, 3.0);
                        half3 bulbCol = bKind < 0.5 ? half3(1.35h, 0.92h, 0.38h)
                            : (bKind < 1.5 ? half3(1.28h, 0.22h, 0.20h) : half3(0.45h, 1.10h, 0.62h));
                        float twinkle = 0.76 + 0.24 * sin(tShopW * (2.6 + frac(bulbIdx * 0.37) * 2.2) + bulbIdx * 2.3 + _Seed);
                        emission += bulbCol * (half)((bulbGlow * 0.55 + bulbCore * 0.95) * twinkle * winter * lerp(0.85, 1.35, _MapNightShare));

                        // Festive pine wreath with scarlet bow in non-door window bays.
                        if (!door)
                        {
                            float2 wrP = float2((bayU - 0.5) * 2.0, gy - 1.58);
                            float wrR = length(wrP);
                            float wreathRing = (1.0 - smoothstep(0.055, 0.095, abs(wrR - 0.24)));
                            float bowDot = 1.0 - smoothstep(0.035, 0.075, length(wrP - float2(0.0, -0.24)));
                            albedo = lerp(albedo, half3(0.06h, 0.24h, 0.10h), (half)(wreathRing * winter * 0.85));
                            albedo = lerp(albedo, half3(0.75h, 0.09h, 0.11h), (half)(bowDot * winter * 0.92));
                            emission = lerp(emission, half3(0.32h, 0.24h, 0.08h), (half)(wreathRing * winter * 0.35));
                            emission += half3(0.55h, 0.08h, 0.09h) * (half)(bowDot * winter * 0.45);
                        }
                    }
                    return FbtLitPBR(i.positionCS, i.positionWS, n, albedo, 0.0h, 0.7h, emission, 1.0h, i.fogFactor, 1.0);
                }
            }
            ENDHLSL
        }
    }
}
