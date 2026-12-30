Shader "Fbt/Map/FuyukiGround"
{
    Properties
    {
        _NoiseSoft ("Noise Soft", 2D) = "gray" {}
        _NoiseFine ("Noise Fine", 2D) = "gray" {}
        _Cells ("Cells", 2D) = "gray" {}
        _Kinds ("Kinds", Vector) = (0, 0, 0, 0)
        _Rotations ("Rotations", Vector) = (0, 0, 0, 0)
        _PaintedShare ("Painted Share", Float) = 0.4
        _SoftCap ("Soft Cap", Float) = 1.0
        [Toggle] _UseMap ("Use Ground Map", Float) = 0
        _GroundMap ("Ground Map (Bilinear)", 2D) = "black" {}
        _GroundStyle ("Ground Style (Point)", 2D) = "black" {}
        _MapOrigin ("Map Origin", Vector) = (0, 0, 0, 0)
        _MapExtent ("Map Extent", Vector) = (1, 1, 0, 0)
        _SdfRange ("SDF Range", Float) = 96.0
        _StyleStep ("Style Step", Float) = 40.0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "FbtMapCommon.hlsl"

            TEXTURE2D(_NoiseSoft); SAMPLER(sampler_NoiseSoft);
            TEXTURE2D(_NoiseFine); SAMPLER(sampler_NoiseFine);
            TEXTURE2D(_Cells); SAMPLER(sampler_Cells);
            TEXTURE2D(_GroundMap); SAMPLER(sampler_GroundMap);
            TEXTURE2D(_GroundStyle); SAMPLER(sampler_GroundStyle);

            CBUFFER_START(UnityPerMaterial)
                float4 _Kinds;
                float4 _Rotations;
                float _PaintedShare;
                float _SoftCap;
                float _UseMap;
                float4 _GroundStyle_TexelSize;
                float2 _MapOrigin;
                float2 _MapExtent;
                float _SdfRange;
                float _StyleStep;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                float4 custom0 : TEXCOORD2;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 worldXZ : TEXCOORD2;
                float3 amounts : TEXCOORD3;
                float3 softness : TEXCOORD4;
                float3 painted : TEXCOORD5;
                float fogFactor : TEXCOORD6;
            };

            half3 SrgbToLin(half3 c)
            {
                c = max(c, 0.0h);
                return c * (c * (c * 0.305306011h + 0.682171111h) + 0.012522878h);
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                FbtApplyDelusionGroundWarp(o.positionWS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.worldXZ = UnityPosToFuyukiXZ(o.positionWS);
                o.amounts = float3(v.uv0.x, v.uv0.y, v.uv1.x);
                float softMin = min(0.06, _SoftCap);
                o.softness = clamp(float3(v.uv1.y, v.custom0.x, v.custom0.y) * 0.5, float3(softMin, softMin, softMin), float3(_SoftCap, _SoftCap, _SoftCap));
                o.painted = lerp(float3(1.0, 1.0, 1.0), (float3)SrgbToLin((half3)v.color.rgb), _PaintedShare);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Hash21(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float2 Turn2(float2 p, float degrees)
            {
                float a = radians(degrees);
                return float2(cos(a) * p.x - sin(a) * p.y, sin(a) * p.x + cos(a) * p.y);
            }

            float Grout(float2 g, float width)
            {
                float2 f = frac(g);
                float edge = min(min(f.x, 1.0 - f.x), min(f.y, 1.0 - f.y));
                float aa = fwidth(edge) * 1.2;
                float seam = 1.0 - smoothstep(width - aa, width + aa, edge);
                float far = smoothstep(0.08, 0.25, max(fwidth(g.x), fwidth(g.y)));
                return lerp(seam, width * 3.0, far);
            }

            float3 SampleGroundNoise(float2 p)
            {
                float soft = SAMPLE_TEXTURE2D(_NoiseSoft, sampler_NoiseSoft, p / 41.0).r;
                float mid = SAMPLE_TEXTURE2D(_NoiseSoft, sampler_NoiseSoft, p / 7.3 + float2(0.37, 0.71)).r;
                float fine = SAMPLE_TEXTURE2D(_NoiseFine, sampler_NoiseFine, p / 1.3).r;
                return float3(soft, mid, fine);
            }

            float4 GroundLayerCore(int kind, float2 p, float3 noise)
            {
                float soft = noise.x;
                float mid = noise.y;
                float fine = noise.z;
                float winter = _FbtWinterAmount;
                if (kind == 0 || kind == 1)
                {
                    float stroke = SAMPLE_TEXTURE2D(_NoiseFine, sampler_NoiseFine, p * float2(0.9, 2.6) / 1.7).r;
                    float t = smoothstep(0.1, 0.9, soft * 0.7 + mid * 0.3);
                    float3 dark = float3(0.35, 0.49, 0.25);
                    float3 lightCol = float3(0.45, 0.58, 0.29);
                    float3 c = lerp(dark, lightCol, t);
                    c *= 0.96 + 0.07 * stroke;
                    if (winter > 0.001)
                    {
                        // Sculpted wind-drifted snowfield (sRGB; converted via SrgbToLin in Frag).
                        float driftWave = SAMPLE_TEXTURE2D(_NoiseSoft, sampler_NoiseSoft, p * float2(0.038, 0.072) + float2(0.19, 0.43)).r;
                        float ridge = smoothstep(0.14, 0.86, soft * 0.48 + driftWave * 0.36 + mid * 0.16);
                        float3 snowShadow = float3(0.71, 0.79, 0.90);
                        float3 snowLight = float3(0.86, 0.90, 0.96);
                        float3 snow = lerp(snowShadow, snowLight, ridge);
                        snow *= 0.97 + 0.05 * fine;
                        float sparkle = smoothstep(0.84, 0.95, fine * 0.65 + stroke * 0.35) * 0.04;
                        snow = saturate(snow + sparkle);
                        c = lerp(c, snow, winter);
                    }
                    return float4(c, mid * 0.6 + stroke * 0.4);
                }
                if (kind == 2)
                {
                    float3 c = lerp(float3(0.68, 0.6, 0.47), float3(0.74, 0.67, 0.53), smoothstep(0.1, 0.9, soft));
                    float speck = smoothstep(0.74, 0.8, fine);
                    c = lerp(c, float3(0.58, 0.53, 0.46), speck * 0.35);
                    if (winter > 0.001)
                    {
                        // Snow-covered winter park path with soft frost-earth peeking cleanly through wind-swept trails.
                        float3 frozenDirt = lerp(float3(0.62, 0.66, 0.72), float3(0.71, 0.75, 0.82), soft);
                        float snowPatch = smoothstep(0.20, 0.66, soft * 0.55 + mid * 0.45);
                        float3 snowPath = lerp(float3(0.74, 0.81, 0.91), float3(0.86, 0.90, 0.96), mid) * (0.97 + 0.05 * fine);
                        c = lerp(c, lerp(frozenDirt, snowPath, snowPatch * 0.88), winter);
                    }
                    return float4(c, mid * 0.7 + fine * 0.3);
                }
                if (kind == 3 || kind == 7)
                {
                    float size = kind == 3 ? 0.6 : 0.5;
                    float2 g = p / size;
                    float2 id = floor(g);
                    float h = Hash21(id);
                    float3 baseCol = kind == 3 ? float3(0.66, 0.65, 0.62) : float3(0.84, 0.83, 0.8);
                    float3 c = baseCol * (0.92 + 0.12 * h) * (0.96 + 0.08 * fine);
                    float seam = Grout(g, 0.035);
                    c = lerp(c, baseCol * 0.62, seam);
                    if (winter > 0.001)
                    {
                        // Cool winter damp tiles with crisp snow packed into grout seams & cohesive wind-swept snowdrifts.
                        float3 coldTile = lerp(c, dot(c, float3(0.3, 0.59, 0.11)) * float3(0.78, 0.85, 0.96), 0.62) * float3(0.86, 0.91, 0.99);
                        float3 seamSnow = float3(0.81, 0.87, 0.95);
                        coldTile = lerp(coldTile, seamSnow, seam * 0.82);
                        float driftMask = smoothstep(0.42, 0.76, soft * 0.68 + mid * 0.32);
                        float3 driftSnow = lerp(float3(0.76, 0.83, 0.93), float3(0.88, 0.92, 0.97), mid) * (0.97 + 0.05 * fine);
                        c = lerp(c, lerp(coldTile, driftSnow, driftMask * 0.66), winter);
                    }
                    return float4(c, mid * 0.65 + fine * 0.35);
                }
                if (kind == 4)
                {
                    float2 g = p / float2(0.24, 0.12);
                    g.x += 0.5 * fmod(floor(g.y), 2.0);
                    float2 id = floor(g);
                    float h = Hash21(id);
                    float3 c = lerp(float3(0.62, 0.58, 0.52), float3(0.72, 0.66, 0.58), h) * (0.95 + 0.08 * fine);
                    float seam = Grout(g, 0.06);
                    c = lerp(c, float3(0.42, 0.4, 0.37), seam);
                    if (winter > 0.001)
                    {
                        float3 coldBrick = lerp(c, dot(c, float3(0.3, 0.59, 0.11)) * float3(0.80, 0.87, 0.97), 0.55) * float3(0.86, 0.91, 0.99);
                        coldBrick = lerp(coldBrick, float3(0.80, 0.86, 0.95), seam * 0.78);
                        float driftMask = smoothstep(0.42, 0.76, soft * 0.62 + mid * 0.38);
                        float3 driftSnow = lerp(float3(0.75, 0.82, 0.92), float3(0.86, 0.91, 0.96), mid);
                        c = lerp(c, lerp(coldBrick, driftSnow, driftMask * 0.72), winter);
                    }
                    return float4(c, mid * 0.65 + fine * 0.35);
                }
                if (kind == 8)
                {
                    float2 g = p / 2.4;
                    float h = Hash21(floor(g));
                    float3 c = lerp(float3(0.6, 0.59, 0.56), float3(0.67, 0.66, 0.62), h) * (0.94 + 0.1 * soft) * (0.97 + 0.05 * fine);
                    c = lerp(c, c * 0.82, smoothstep(0.55, 0.8, mid) * 0.5);
                    float seam = Grout(g, 0.012);
                    c = lerp(c, float3(0.38, 0.37, 0.35), seam);
                    if (winter > 0.001)
                    {
                        float3 coldSlab = lerp(c, dot(c, float3(0.3, 0.59, 0.11)) * float3(0.80, 0.87, 0.97), 0.55) * float3(0.86, 0.91, 0.99);
                        coldSlab = lerp(coldSlab, float3(0.79, 0.86, 0.94), seam * 0.80);
                        float driftMask = smoothstep(0.40, 0.74, soft * 0.65 + mid * 0.35);
                        float3 driftSnow = lerp(float3(0.75, 0.82, 0.92), float3(0.86, 0.91, 0.96), mid);
                        c = lerp(c, lerp(coldSlab, driftSnow, driftMask * 0.72), winter);
                    }
                    return float4(c, mid);
                }
                if (kind == 9)
                {
                    // Dark urban courtyard asphalt / commercial slate concrete (style 4)
                    float2 g = p / 3.2;
                    float h = Hash21(floor(g));
                    float3 baseCol = lerp(float3(0.41, 0.42, 0.44), float3(0.48, 0.49, 0.51), soft * 0.6 + h * 0.4);
                    baseCol *= 0.96 + 0.08 * fine;
                    baseCol = lerp(baseCol, baseCol * 0.88, smoothstep(0.58, 0.85, mid) * 0.45);
                    float seam = Grout(g, 0.008);
                    baseCol = lerp(baseCol, float3(0.28, 0.29, 0.31), seam * 0.75);
                    if (winter > 0.001)
                    {
                        float3 coldSlate = baseCol * float3(0.88, 0.93, 1.02);
                        coldSlate = lerp(coldSlate, float3(0.74, 0.81, 0.90), seam * 0.70);
                        float driftMask = smoothstep(0.50, 0.82, soft * 0.65 + mid * 0.35);
                        float3 driftSnow = lerp(float3(0.69, 0.77, 0.88), float3(0.80, 0.86, 0.92), mid);
                        baseCol = lerp(baseCol, lerp(coldSlate, driftSnow, driftMask * 0.58), winter);
                    }
                    return float4(baseCol, mid * 0.5 + fine * 0.5);
                }
                if (kind == 10)
                {
                    // Dark Gothic weathered flagstones for church & graveyard (style 5)
                    float2 g = p / float2(0.85, 0.55);
                    g.x += 0.5 * fmod(floor(g.y), 2.0);
                    float h = Hash21(floor(g));
                    float3 c = lerp(float3(0.36, 0.37, 0.39), float3(0.48, 0.48, 0.46), h) * (0.94 + 0.09 * fine);
                    float moss = smoothstep(0.62, 0.86, soft * 0.75 + mid * 0.25);
                    c = lerp(c, float3(0.27, 0.32, 0.25), moss * 0.32);
                    float seam = Grout(g, 0.045);
                    c = lerp(c, float3(0.21, 0.22, 0.23), seam);
                    if (winter > 0.001)
                    {
                        // Frost-bitten church flagstones: snow fills crevices & drifts heavily across stone edges.
                        float3 coldStone = lerp(float3(0.35, 0.39, 0.46), float3(0.48, 0.52, 0.58), h) * (0.95 + 0.08 * fine);
                        coldStone = lerp(coldStone, float3(0.76, 0.83, 0.91), seam * 0.84);
                        float driftMask = smoothstep(0.38, 0.74, soft * 0.62 + mid * 0.38);
                        float3 driftSnow = lerp(float3(0.70, 0.78, 0.88), float3(0.82, 0.87, 0.93), mid);
                        c = lerp(c, lerp(coldStone, driftSnow, driftMask * 0.76), winter);
                    }
                    return float4(c, mid * 0.6 + fine * 0.4);
                }
                if (kind == 5)
                {
                    float strata = SAMPLE_TEXTURE2D(_NoiseSoft, sampler_NoiseSoft, float2(p.x / 9.0, p.y / 2.2)).r;
                    float3 c = lerp(float3(0.42, 0.4, 0.38), float3(0.6, 0.57, 0.52), smoothstep(0.3, 0.7, strata * 0.7 + fine * 0.3));
                    if (winter > 0.001)
                    {
                        float3 coldRock = lerp(float3(0.32, 0.36, 0.42), float3(0.46, 0.51, 0.58), smoothstep(0.28, 0.72, strata));
                        float snowLedge = smoothstep(0.56, 0.80, strata * 0.72 + mid * 0.28);
                        c = lerp(c, lerp(coldRock, float3(0.78, 0.84, 0.91), snowLedge * 0.86), winter);
                    }
                    return float4(c, strata);
                }
                float d = SAMPLE_TEXTURE2D(_Cells, sampler_Cells, p / 2.4).r;
                float tone = SAMPLE_TEXTURE2D(_Cells, sampler_Cells, p / 2.4 + float2(0.5, 0.5)).g;
                float stone = 1.0 - smoothstep(0.55, 0.75, d);
                float3 c = lerp(float3(0.38, 0.36, 0.33), lerp(float3(0.6, 0.58, 0.54), float3(0.74, 0.71, 0.66), tone), stone);
                if (winter > 0.001)
                {
                    float3 frostPeb = lerp(float3(0.52, 0.58, 0.68), float3(0.74, 0.80, 0.88), stone * 0.5 + tone * 0.5);
                    float snowCover = smoothstep(0.24, 0.68, soft * 0.55 + mid * 0.45);
                    c = lerp(c, lerp(frostPeb, float3(0.80, 0.86, 0.92), snowCover * 0.80), winter);
                }
                return float4(c, stone * 0.8 + mid * 0.2);
            }

            float4 GroundLayer(int kind, float2 p)
            {
                return GroundLayerCore(kind, p, SampleGroundNoise(p));
            }

            float ModulateBlend(float amount, float mask, float soft)
            {
                return smoothstep(max(0.0, mask - soft), min(1.0, mask + soft), amount);
            }

            float MapDistance(float value)
            {
                return (value - 0.5) * 2.0 * _SdfRange * 0.0254;
            }

            int DecodeStyle(float2 uv)
            {
                return (int)round(SAMPLE_TEXTURE2D_LOD(_GroundStyle, sampler_GroundStyle, uv, 0).g * 255.0 / _StyleStep);
            }

            int StyleToKind(int s)
            {
                if (s == 1) return 4;
                if (s == 2) return 7;
                if (s == 3) return 8;
                if (s == 4) return 9;
                if (s >= 5) return 10;
                return 3;
            }

            float3 SamplePaving(float2 p, float2 uv, float3 baseNoise)
            {
                float2 texSize = max(_GroundStyle_TexelSize.zw, float2(1.0, 1.0));
                float2 tc = uv * texSize - 0.5;
                float2 f = frac(tc);
                float2 baseUv = (floor(tc) + 0.5) / texSize;
                int s00 = DecodeStyle(baseUv);
                float3 c00 = GroundLayerCore(StyleToKind(s00), p, baseNoise).rgb;
                if (f.x <= 0.15 && f.y <= 0.15)
                {
                    return c00;
                }
                float2 stepUv = 1.0 / texSize;
                int s10 = f.x > 0.15 ? DecodeStyle(baseUv + float2(stepUv.x, 0.0)) : s00;
                int s01 = f.y > 0.15 ? DecodeStyle(baseUv + float2(0.0, stepUv.y)) : s00;
                int s11 = (f.x > 0.15 && f.y > 0.15) ? DecodeStyle(baseUv + stepUv) : (f.x > 0.15 ? s10 : s01);
                if (s10 == s00 && s01 == s00 && s11 == s00)
                {
                    return c00;
                }
                float3 c10 = (s10 == s00) ? c00 : GroundLayerCore(StyleToKind(s10), p, baseNoise).rgb;
                float3 c01 = (s01 == s00) ? c00 : GroundLayerCore(StyleToKind(s01), p, baseNoise).rgb;
                float3 c11 = (s11 == s00) ? c00 : ((s11 == s10) ? c10 : ((s11 == s01) ? c01 : GroundLayerCore(StyleToKind(s11), p, baseNoise).rgb));
                float2 w = smoothstep(0.15, 0.85, f);
                return lerp(lerp(c00, c10, w.x), lerp(c01, c11, w.x), w.y);
            }

            float3 MapColor(float4 g, float2 p, float2 uv, float aa, float2 ddxP, float2 ddyP, float3 painted)
            {
                float dPave = MapDistance(g.r);
                float dDirt = MapDistance(g.b);
                float dPeb = MapDistance(g.a);
                float3 baseNoise = SampleGroundNoise(p);

                float w = smoothstep(-aa, aa, dPave);
                float3 c = float3(0.0, 0.0, 0.0);
                float fine = 0.0;
                bool hasFine = false;
                if (w < 1.0)
                {
                    float3 winterPainted = lerp(painted, lerp(float3(1.0, 1.0, 1.0), painted, 0.14), _FbtWinterAmount);
                    c = GroundLayerCore(0, p, baseNoise).rgb * winterPainted;
                    if (dPeb > -0.78 || dDirt > -0.93)
                    {
                        float wobble = SAMPLE_TEXTURE2D_GRAD(_NoiseSoft, sampler_NoiseSoft, p / 3.1, ddxP / 3.1, ddyP / 3.1).r - 0.5;
                        fine = SAMPLE_TEXTURE2D_GRAD(_NoiseFine, sampler_NoiseFine, p / 0.9, ddxP / 0.9, ddyP / 0.9).r - 0.5;
                        hasFine = true;
                        float pe = dPeb + wobble * 0.9 + fine * 0.2;
                        if (pe > -0.22)
                        {
                            c = lerp(c, GroundLayerCore(6, p, baseNoise).rgb, smoothstep(-0.22, 0.22, pe));
                        }
                        float de = dDirt + wobble * 1.1 + fine * 0.22;
                        if (de > -0.26)
                        {
                            c = lerp(c, GroundLayerCore(2, p, baseNoise).rgb, smoothstep(-0.26, 0.26, de));
                        }
                    }
                    c *= 1.0 - 0.10 * (1.0 - smoothstep(0.0, 0.14, -dPave)) * (1.0 - w);
                }
                if (w > 0.0)
                {
                    float3 pave = SamplePaving(p, uv, baseNoise);
                    float kerb = 1.0 - smoothstep(0.14 - aa, 0.14 + aa, dPave);
                    if (kerb > 0.0)
                    {
                        float kerbFine = hasFine ? fine : (SAMPLE_TEXTURE2D_GRAD(_NoiseFine, sampler_NoiseFine, p / 0.9, ddxP / 0.9, ddyP / 0.9).r - 0.5);
                        float3 kerbColor = float3(0.75, 0.74, 0.71) * (0.96 + 0.06 * kerbFine);
                        kerbColor = lerp(kerbColor, kerbColor * 0.86, 1.0 - smoothstep(0.0, 0.035, dPave - 0.105));
                        if (_FbtWinterAmount > 0.001)
                            kerbColor = lerp(kerbColor, float3(0.79, 0.85, 0.92), _FbtWinterAmount * 0.75);
                        pave = lerp(pave, kerbColor, kerb);
                    }
                    // Natural wind-drifted snowbanks creeping onto paved plaza edges right along the grass/curb boundary!
                    if (_FbtWinterAmount > 0.001 && dPave < 0.95)
                    {
                        float edgeWobble = (baseNoise.y - 0.5) * 0.48 + (baseNoise.z - 0.5) * 0.16;
                        float edgeSnow = 1.0 - smoothstep(0.12, 0.72, dPave + edgeWobble);
                        float3 edgeSnowCol = lerp(float3(0.72, 0.80, 0.90), float3(0.86, 0.90, 0.96), baseNoise.y);
                        pave = lerp(pave, edgeSnowCol, edgeSnow * _FbtWinterAmount * 0.92);
                    }
                    c = w >= 1.0 ? pave : lerp(c, pave, w);
                }
                return c;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                int k0 = (int)round(_Kinds.x);
                float mad = _FbtMadnessParams.x;
                float2 groundP = i.worldXZ;
                if (mad > 0.22)
                {
                    // Subtle non-Euclidean paving/flagstone warp at high schizophrenia so straight sidewalks gently swim.
                    float tG = FbtMapTime();
                    float wAmt = smoothstep(0.22, 0.94, mad) * 0.16;
                    groundP += float2(
                        sin(groundP.y * 0.42 + tG * 0.48),
                        cos(groundP.x * 0.38 - tG * 0.42)) * wAmt;
                }

                half3 albedo;
                if (_UseMap > 0.5 && k0 != 5)
                {
                    float2 src = float2(i.worldXZ.x, -i.worldXZ.y) / 0.0254;
                    float2 uv = (src - _MapOrigin) / _MapExtent;
                    float2 ddxUv = ddx(uv);
                    float2 ddyUv = ddy(uv);
                    float2 ddxP = ddx(groundP);
                    float2 ddyP = ddy(groundP);
                    bool inside = uv.x > 0.0 && uv.y > 0.0 && uv.x < 1.0 && uv.y < 1.0;
                    float4 g = inside ? SAMPLE_TEXTURE2D_GRAD(_GroundMap, sampler_GroundMap, uv, ddxUv, ddyUv) : float4(0.0, 0.0, 0.0, 0.0);
                    float dPave = MapDistance(g.r);
                    float aa = fwidth(dPave) * 0.75 + 0.004;
                    albedo = SrgbToLin((half3)MapColor(g, groundP, uv, aa, ddxP, ddyP, i.painted));
                }
                else
                {
                    int k1 = (int)round(_Kinds.y);
                    int k2 = (int)round(_Kinds.z);
                    int k3 = (int)round(_Kinds.w);
                    float3 blended = float3(0.0, 0.0, 0.0);
                    float left = 1.0;
                    if (i.amounts.x > 0.0001)
                    {
                        float4 c1 = GroundLayer(k1, Turn2(groundP, _Rotations.y));
                        float w1 = ModulateBlend(i.amounts.x, c1.a, i.softness.x);
                        blended += w1 * c1.rgb;
                        left -= w1;
                    }
                    if (i.amounts.y > 0.0001 && left > 0.0001)
                    {
                        float4 c2 = GroundLayer(k2, Turn2(groundP, _Rotations.z));
                        float w2 = clamp(ModulateBlend(i.amounts.y, c2.a, i.softness.y), 0.0, left);
                        blended += w2 * c2.rgb;
                        left -= w2;
                    }
                    if (i.amounts.z > 0.0001 && left > 0.0001)
                    {
                        float4 c3 = GroundLayer(k3, Turn2(groundP, _Rotations.w));
                        float w3 = clamp(ModulateBlend(i.amounts.z, c3.a, i.softness.z), 0.0, left);
                        blended += w3 * c3.rgb;
                        left -= w3;
                    }
                    if (left > 0.0001)
                    {
                        blended += left * GroundLayer(k0, Turn2(groundP, _Rotations.x)).rgb;
                    }
                    float3 winterPainted = lerp(i.painted, lerp(float3(1.0, 1.0, 1.0), i.painted, 0.18), _FbtWinterAmount);
                    albedo = SrgbToLin((half3)blended) * (half3)winterPainted;
                }

                half3 groundEmission = half3(0.0h, 0.0h, 0.0h);
                if (_FbtWinterAmount > 0.001)
                {
                    // Subtle pinpoint ice-crystal snow sparkle on bright snowfields & drifts.
                    float snowLikeness = smoothstep(0.32, 0.56, dot(albedo, half3(0.299h, 0.587h, 0.114h)));
                    float3 viewDirS = normalize(_WorldSpaceCameraPos - i.positionWS);
                    float spH = FbtWinterHash21(floor(i.positionWS.xz * 10.5) + floor(viewDirS.xz * 8.0));
                    float glint = smoothstep(0.962, 0.996, spH) * snowLikeness * _FbtWinterAmount;
                    groundEmission += half3(0.18h, 0.22h, 0.30h) * (half)(glint * lerp(0.85, 0.42, _MapNightShare));
                }
                if (mad > 0.14)
                {
                    // Wither daytime park grass into dark midnight frost-ash & give wet stone plazas cold moonlight sheen.
                    float wither = smoothstep(0.14, 0.78, mad);
                    float greenDom = saturate((albedo.g - max(albedo.r, albedo.b)) * 3.8);
                    half lum = dot(albedo, half3(0.299h, 0.587h, 0.114h));
                    half3 deadGrass = lum * half3(0.24h, 0.25h, 0.36h);
                    albedo = lerp(albedo, deadGrass, (half)(greenDom * wither * 0.92));

                    float wetField = SAMPLE_TEXTURE2D(_NoiseSoft, sampler_NoiseSoft, groundP / 14.0).r;
                    float wetPatch = smoothstep(0.48, 0.78, wetField) * smoothstep(0.26, 0.85, mad);
                    float3 viewDir = normalize(_WorldSpaceCameraPos - i.positionWS);
                    float fres = pow(1.0 - saturate(dot(normalize(i.normalWS), viewDir)), 3.0);
                    float highMad = smoothstep(0.50, 0.96, mad);
                    half3 sheenCol = lerp(half3(0.055h, 0.095h, 0.19h), half3(0.14h, 0.028h, 0.078h), (half)highMad);
                    groundEmission += sheenCol * (half)(wetPatch * (0.24 + 0.76 * fres) * 0.55);
                }

                return FbtLitMatte(i.positionWS, i.normalWS, i.positionCS, albedo, groundEmission, i.fogFactor);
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
            Cull Back
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Kinds;
                float4 _Rotations;
                float _PaintedShare;
                float _SoftCap;
                float _UseMap;
                float4 _GroundStyle_TexelSize;
                float2 _MapOrigin;
                float2 _MapExtent;
                float _SdfRange;
                float _StyleStep;
            CBUFFER_END
            float3 _LightDirection;
            float3 _LightPosition;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings ShadowVert(Attributes v)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 nrmWS = TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 dir = normalize(_LightPosition - posWS);
                #else
                    float3 dir = _LightDirection;
                #endif
                o.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, nrmWS, dir));
                return o;
            }
            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma vertex DepthNormVert
            #pragma fragment DepthNormFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Kinds;
                float4 _Rotations;
                float _PaintedShare;
                float _SoftCap;
                float _UseMap;
                float4 _GroundStyle_TexelSize;
                float2 _MapOrigin;
                float2 _MapExtent;
                float _SdfRange;
                float _StyleStep;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings DepthNormVert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }
            half4 DepthNormFrag(Varyings i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0.0h); }
            ENDHLSL
        }
    }
}
