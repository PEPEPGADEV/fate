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
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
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
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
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
                    return FbtLitPBR(i.positionCS, i.positionWS, n, c, 0.5h, 0.6h, half3(0.0h, 0.0h, 0.0h), 1.0h, i.fogFactor);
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

                    float fres = 0.22 + 0.5 * pow(1.0 - dz, 4.0);
                    float s = frac((gx * 0.55 + gy) / 4.5);
                    float streak = smoothstep(0.0, 0.01, s - 0.52) * smoothstep(0.0, 0.01, 0.6 - s)
                        + 0.6 * smoothstep(0.0, 0.006, s - 0.64) * smoothstep(0.0, 0.006, 0.665 - s);
                    float refl = clamp(fres + 0.3 * streak, 0.0, 0.9);
                    half3 albedo = _ReflectTint.rgb * (half)refl;
                    half3 emission = (half3)(col * (1.0 - refl) * _Glow);
                    return FbtLitPBR(i.positionCS, i.positionWS, n, albedo, 0.0h, 0.7h, emission, 1.0h, i.fogFactor);
                }
            }
            ENDHLSL
        }
    }
}
