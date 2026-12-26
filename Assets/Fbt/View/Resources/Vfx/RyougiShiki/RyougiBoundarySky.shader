Shader "Fbt/RyougiBoundarySky"
{
    Properties
    {
        // _SkyParams = (Time, Charge01, RealmAlpha, FlashAmount)
        _SkyParams ("Time, Charge01, RealmAlpha, FlashAmount", Vector) = (0, 0, 1, 0)
        // _SlashParams = (DeathLines01, EyeStrip01, EyeWaveAge01, RiftOpen01)
        _SlashParams ("DeathLines01, EyeStrip01, EyeWaveAge01, RiftOpen01", Vector) = (0, 0, 0, 0)
        // _StripWindow = (StripMinV, StripMaxV, EyeStrip01, Unused) — pixel-exact screen-space alignment with Act II cut-in!
        _StripWindow ("StripMinV, StripMaxV, EyeStrip01, Unused", Vector) = (0.64, 0.85, 0, 0)
        // _RootDir = normalized view direction toward centered Void Shiki's eyes, w = angular scale
        _RootDir ("Root Direction XYZ, Scale", Vector) = (0, 0.08, 0.99, 0.34)
        _InkColor ("Sumi Ink Black (sRGB)", Color) = (0.12, 0.10, 0.10, 1.0)
        _CrimsonColor ("Line of Death Vermilion (sRGB)", Color) = (0.82, 0.12, 0.18, 1.0)
        _MysticCyan ("Mystic Eye Cyan (sRGB)", Color) = (0.20, 0.82, 0.96, 1.0)
        _MysticMagenta ("Mystic Eye Magenta (sRGB)", Color) = (0.94, 0.18, 0.56, 1.0)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Background+40"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "RyougiBoundarySky"
            Cull Front
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _SkyParams;
                float4 _SlashParams;
                float4 _StripWindow;
                float4 _RootDir;
                float4 _InkColor;
                float4 _CrimsonColor;
                float4 _MysticCyan;
                float4 _MysticMagenta;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 localDir   : TEXCOORD0;
            };

            float3 SrgbToLin(float3 c)
            {
                return pow(max(c, 0.0), 2.2);
            }

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS);
                OUT.localDir = IN.positionOS;
                return OUT;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float2 Hash22(float2 p)
            {
                float n = sin(dot(p, float2(41.0, 289.0)));
                return frac(float2(262144.0, 32768.0) * n);
            }

            float Noise2(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash21(i), Hash21(i + float2(1.0, 0.0)), u.x),
                    lerp(Hash21(i + float2(0.0, 1.0)), Hash21(i + float2(1.0, 1.0)), u.x),
                    u.y);
            }

            float Fbm2(float2 p)
            {
                float s = 0.0;
                float a = 0.5;
                float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                for (int i = 0; i < 4; i++)
                {
                    s += Noise2(p) * a;
                    p = mul(rot, p) * 2.04 + float2(9.7, 5.3);
                    a *= 0.5;
                }
                return s;
            }

            float VoronoiEdge(float2 p)
            {
                float2 n = floor(p);
                float2 f = frac(p);
                float2 mg = 0.0, mr = 0.0;
                float md = 8.0;
                [unroll]
                for (int j = -1; j <= 1; j++)
                {
                    [unroll]
                    for (int i = -1; i <= 1; i++)
                    {
                        float2 g = float2((float)i, (float)j);
                        float2 o = Hash22(n + g) * 0.72 + 0.14;
                        float2 r = g + o - f;
                        float d = dot(r, r);
                        if (d < md) { md = d; mr = r; mg = g; }
                    }
                }
                md = 8.0;
                [unroll]
                for (int j2 = -1; j2 <= 1; j2++)
                {
                    [unroll]
                    for (int i2 = -1; i2 <= 1; i2++)
                    {
                        float2 g = mg + float2((float)i2, (float)j2);
                        float2 o = Hash22(n + g) * 0.72 + 0.14;
                        float2 r = g + o - f;
                        if (dot(mr - r, mr - r) > 0.0001)
                            md = min(md, dot(0.5 * (mr + r), normalize(r - mr)));
                    }
                }
                return md;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float3 dir = normalize(IN.localDir);
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                float t = _SkyParams.x;
                float charge = saturate(_SkyParams.y);
                float realmAlpha = saturate(_SkyParams.z);
                float flash = saturate(_SkyParams.w);

                float deathLines = saturate(_SlashParams.x);
                float eyeStrip = saturate(_SlashParams.y);
                float eyeWaveAge = saturate(_SlashParams.z);
                float spaceShear = saturate(_SlashParams.w);

                float3 rootFwd = normalize(_RootDir.xyz);
                float3 rootRight = normalize(cross(float3(0.0, 1.0, 0.0), rootFwd));
                float3 rootUp = cross(rootFwd, rootRight);
                float align = dot(dir, rootFwd);
                float2 lp = float2(dot(dir, rootRight), dot(dir, rootUp)) / max(0.12, _RootDir.w);

                // Calibrated for URP Neutral Tonemapping: luminous warm MBAACC milk-ivory -> cream -> soft apricot-peach!
                float3 milkIvory   = SrgbToLin(float3(0.998, 0.990, 0.968)) * 1.44;
                float3 warmCream   = SrgbToLin(float3(0.992, 0.962, 0.904)) * 1.38;
                float3 sunlitPeach = SrgbToLin(float3(0.964, 0.878, 0.774)) * 1.30;
                float3 warmApricot = SrgbToLin(float3(0.930, 0.808, 0.678)) * 1.24;
                float3 cyanLin     = SrgbToLin(_MysticCyan.rgb) * 1.45;
                float3 magLin      = SrgbToLin(_MysticMagenta.rgb) * 1.45;
                float3 crimLin     = SrgbToLin(_CrimsonColor.rgb) * 1.25;

                float elev = dir.y;
                float3 col = lerp(warmApricot, sunlitPeach, smoothstep(-0.46, -0.14, elev));
                col = lerp(col, warmCream, smoothstep(-0.18, 0.12, elev));
                col = lerp(col, milkIvory, smoothstep(0.06, 0.42, elev));

                // Delicate horizontal painterly washi-paper brush washes drifting peacefully across the sky canvas
                float2 washUv = float2(atan2(dir.x, dir.z) * 1.15, elev * 6.5);
                float w1 = Fbm2(washUv * float2(0.85, 1.65) + float2(t * 0.008, -t * 0.002));
                float w2 = Fbm2(washUv * float2(1.90, 3.10) - float2(t * 0.006, t * 0.003));
                float brushBand = smoothstep(0.26, 0.78, w1 * 0.65 + w2 * 0.35);
                float airBand = exp(-pow((elev + 0.03) / 0.30, 2.0));
                col = lerp(col, sunlitPeach * 0.97, (1.0 - brushBand) * airBand * 0.16);
                col = lerp(col, milkIvory * 1.04, brushBand * airBand * 0.22);

                // Subtle centered vertical diffuse light column behind Void Shiki & the duelists
                float3 centerFwd = normalize(float3(0.0, -0.05, 1.0));
                float3 centerRight = normalize(cross(float3(0.0, 1.0, 0.0), centerFwd));
                float cx = dot(dir, centerRight);
                float cAlign = saturate(dot(dir, centerFwd));
                float pillar = exp(-cx * cx * 18.0) * smoothstep(0.25, 0.95, cAlign) * smoothstep(-0.38, 0.14, elev);
                col = lerp(col, milkIvory * 1.08, pillar * (0.40 + 0.10 * charge));

                // Act II: Pixel-exact sleek cool pearl-dusk horizontal backdrop band matching her Mystic Eyes strip!
                float stripMask = saturate(_StripWindow.z);
                if (stripMask > 0.01)
                {
                    float sMin = _StripWindow.x;
                    float sMax = _StripWindow.y;
                    float inStripY = smoothstep(sMin - 0.004, sMin + 0.004, screenUV.y)
                        * (1.0 - smoothstep(sMax - 0.004, sMax + 0.004, screenUV.y));
                    float horizFade = 1.0 - smoothstep(0.32, 0.49, abs(screenUV.x - 0.5));
                    float centerGlow = exp(-pow((screenUV.x - 0.5) / 0.20, 2.0));
                    // Serene cool twilight-pearl gradient that makes glowing cyan + magenta Mystic Eyes pop cleanly!
                    float3 stripOuter = SrgbToLin(float3(0.76, 0.83, 0.90)) * 1.15;
                    float3 stripInner = SrgbToLin(float3(0.90, 0.95, 0.98)) * 1.32;
                    float3 stripBg = lerp(stripOuter, stripInner, centerGlow * 0.65);
                    col = lerp(col, stripBg, inStripY * horizFade * stripMask * 0.62);
                }

                if (align > 0.10)
                {
                    float r = length(lp);
                    float fwR = max(fwidth(r), 0.003);

                    // Razor-delicate double concentric cyan + subtle magenta-violet perception ripple from her Mystic Eyes!
                    if (eyeWaveAge > 0.002 && eyeWaveAge < 0.998)
                    {
                        float waveEnv = sin(eyeWaveAge * 3.14159265);
                        float waveR = 0.22 + eyeWaveAge * 2.95;
                        float ringOuter = exp(-pow((r - waveR) / (0.008 + fwR * 0.7), 2.0));
                        float ringInner = exp(-pow((r - waveR * 0.76) / (0.006 + fwR * 0.7), 2.0)) * 0.52;
                        col = lerp(col, cyanLin, saturate(ringOuter * waveEnv * 0.55));
                        col = lerp(col, magLin, saturate(ringInner * waveEnv * 0.34));
                    }

                    // Razor-thin porcelain-glass Kara no Kyoukai sky-fracture "Lines of Death" (crisp hairline, NEVER thick veins!)
                    if (deathLines > 0.01)
                    {
                        float2 warp = float2(
                            Fbm2(lp * 0.78 + float2(1.9, -2.3)) - 0.5,
                            Fbm2(lp * 0.78 + float2(-3.4, 2.8)) - 0.5) * 0.64;
                        float e = VoronoiEdge(lp * 0.92 + warp);
                        float fwE = max(fwidth(e), 0.0020);
                        float crackSharp = 1.0 - smoothstep(0.0005, 0.0032 + fwE * 0.95, e);
                        float crackHalo = (1.0 - smoothstep(0.003, 0.014 + fwE * 1.4, e)) * 0.14;
                        float growMask = 1.0 - smoothstep(deathLines * 3.0 - 0.45, deathLines * 3.0 + 0.15, r);
                        float haloFade = smoothstep(0.42, 1.15, r) * (1.0 - smoothstep(2.3, 3.5, r));
                        float pulse = 0.76 + 0.24 * sin(t * 2.4 - r * 2.0);
                        float3 lineCol = lerp(crimLin, cyanLin, eyeStrip * 0.48);
                        col = lerp(col, lineCol, saturate((crackSharp * 0.72 + crackHalo) * growMask * haloFade * deathLines * pulse));
                    }
                }

                // Act 3 Sky Spatial Cleave: PURE RADIANT WHITE light-slit with razor-subtle warm-sepia edge bevel (ZERO blue/red!)
                if (spaceShear > 0.01)
                {
                    float xShift = screenUV.x - 0.50;
                    float skyBow = -0.10 * xShift * xShift;
                    float diagDist = (screenUV.y - 0.74 + skyBow) + xShift * 0.42;
                    float jag = (Fbm2(float2(screenUV.x * 6.5, 2.7)) - 0.5) * 0.008;
                    float signedSky = diagDist + jag;
                    float dSkyCut = abs(signedSky);
                    float edgeTaper = smoothstep(0.02, 0.14, screenUV.x) * (1.0 - smoothstep(0.86, 0.98, screenUV.x));
                    float portraitClear = smoothstep(0.10, 0.24, abs(xShift));
                    float mask = edgeTaper * (0.30 + 0.70 * portraitClear) * spaceShear;

                    float3 pureWhite = float3(2.20, 2.20, 2.20);
                    float3 sepiaLip  = SrgbToLin(float3(0.48, 0.37, 0.31)) * 0.95;
                    float whiteCore  = exp(-pow(dSkyCut / 0.0028, 2.0)) * mask;
                    float whiteBloom = exp(-dSkyCut * 38.0) * mask * 0.42;
                    float edgeShade  = exp(-pow((dSkyCut - 0.0042) / 0.0022, 2.0)) * step(0.0, -signedSky) * mask * 0.45;

                    col = lerp(col, pureWhite, saturate(whiteBloom));
                    col = lerp(col, sepiaLip, saturate(edgeShade));
                    col = lerp(col, pureWhite, saturate(whiteCore * 0.95));
                }

                col = lerp(col, milkIvory * 1.15, flash * 0.85);

                return half4(col, realmAlpha);
            }
            ENDHLSL
        }
    }
}
