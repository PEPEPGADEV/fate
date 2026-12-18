// Procedural per-pixel additive VFX shader for Shirou's Trace On projection:
// _Mode 0: Crisp SDF Fate arcane projection seal (concentric rings, fine rune glyphs, 3 inner arcs)
// _Mode 1: Expanding sonic/mana launch shockwave ring
// _Mode 2: Sleek aerodynamic blade slipstream wake + trailing mana sparks
// _Mode 3: Shimmering pinpoint starlight mana motes drifting along the materializing blade
// _Mode 4: Focused metallic grinding sparks + crescent braking arc (Stage 7 clash-slow)
// _Mode 5: Crisp radial sword impact star-flash, shockwave ring & shattering mana shards
// _Mode 6: Directional 3D sword-pierce streak, swept chevron & forward exit-spark spray
// _Mode 7: Wide radiant crescent slash wave (Caliburn golden light wave)
// _Mode 8: 3D Fresnel golden sanctuary dome with subtle hex lattice & rising fairy-light motes (Avalon / Dispel shatter shell)
// _Mode 9: Swept 3D anime crescent blade slash ribbon (Nine Lives crimson-steel cleave & Caliburn vertical arc)
// _Mode 10: Azoth surgical through-pierce needle, diamond gem-star entry & rear exit crystal spray
// _Mode 11: Azoth Strong Dispel fractured hex-rune seal shattering radially into prismatic crystal shards
// _Mode 12: Azoth overhead dagger-tip diamond gem-glint + contracting mystic focus ring
Shader "Fbt/ShiroTraceFx"
{
    Properties
    {
        _Color ("Tint", Color) = (0.20, 0.96, 0.90, 1.0)
        _Mode ("Effect Mode", Float) = 0
        _Progress ("Animation Progress", Float) = 0.5
        _Seed ("Random Seed", Float) = 0.0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }

        Pass
        {
            Name "ShiroTraceFxAdditive"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Mode;
                float _Progress;
                float _Seed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(posWS);
                o.uv = input.uv;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                return o;
            }

            float Hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            half3 CoreWhite(half3 tint)
            {
                return lerp(half3(0.92, 0.99, 1.0), half3(1.0, 0.97, 0.86), saturate((tint.r - tint.b) * 1.8));
            }

            half4 EvalTraceSeal(float2 uv)
            {
                float2 p = uv * 2.0 - 1.0;
                float r = length(p);
                if (r > 0.99) return 0;

                float ang = atan2(p.y, p.x);
                float t = _Time.y;
                float edgeMask = smoothstep(0.99, 0.86, r);

                // Razor-thin concentric rings with smooth exponential anti-aliasing.
                float outerRing = exp(-abs(r - 0.80) * 68.0);
                float outerGlow = exp(-abs(r - 0.80) * 14.0) * 0.28;
                float midRing = exp(-abs(r - 0.69) * 76.0) * 0.72;
                float innerRing = exp(-abs(r - 0.44) * 72.0) * 0.65;

                // Fine procedural arcane rune glyphs between r = 0.50 and r = 0.66.
                float aRune = ang + t * 0.95 + _Seed;
                float segCount = 24.0;
                float cellF = (aRune / (2.0 * PI) + 0.5) * segCount;
                float cellId = floor(cellF);
                float cellU = frac(cellF) - 0.5; // -0.5..0.5
                float bandV = (r - 0.51) / 0.14; // 0..1 inside rune ring
                float inBand = step(0.0, bandV) * step(bandV, 1.0);
                float h1 = Hash11(cellId + floor(_Seed * 7.0));
                float h2 = Hash11(cellId * 1.7 + 13.1);

                // Minimalist crisp geometric glyphs (vertical stem + cross-tick or dot).
                float stem = exp(-abs(cellU) * 18.0) * smoothstep(0.08, 0.20, bandV) * smoothstep(0.92, 0.80, bandV);
                float crossY = lerp(0.28, 0.72, h1);
                float crossBar = exp(-abs(bandV - crossY) * 16.0) * smoothstep(0.38, 0.22, abs(cellU));
                float diagBar = exp(-abs(cellU * 1.2 - (bandV - 0.5) * (h2 > 0.5 ? 0.85 : -0.85)) * 16.0)
                    * smoothstep(0.36, 0.16, abs(cellU)) * step(0.35, h2);
                float rune = max(stem * 0.75, max(crossBar * 0.85, diagBar * 0.80)) * inBand * step(0.18, h1);

                // 3 sleek counter-rotating inner energy arcs + 3 pinpoint jewel nodes at r = 0.44.
                float aArc = ang - t * 1.85 + _Seed * 1.3;
                float arcWave = smoothstep(0.05, 0.28, sin(aArc * 3.0));
                float innerArcs = innerRing * (0.28 + 0.72 * arcWave);
                float nodePulse = pow(saturate(sin(aArc * 3.0)), 14.0) * exp(-abs(r - 0.44) * 32.0) * 1.15;

                // Subtle soft radial core bloom.
                float coreBloom = exp(-r * r * 9.0) * 0.26;

                float intensity = (outerRing * 1.15 + outerGlow + midRing + rune * 0.90 + innerArcs + nodePulse + coreBloom) * edgeMask;
                half3 col = lerp(_Color.rgb, half3(0.90, 1.0, 1.0), saturate(outerRing * 0.55 + nodePulse * 0.65));
                return half4(col, saturate(intensity) * _Color.a);
            }

            half4 EvalLaunchRing(float2 uv)
            {
                float2 p = uv * 2.0 - 1.0;
                float r = length(p);
                if (r > 0.99) return 0;

                float ang = atan2(p.y, p.x);
                float ringR = lerp(0.16, 0.86, _Progress);
                float rim = exp(-abs(r - ringR) * 52.0);
                float wake = smoothstep(ringR, ringR - 0.20, r) * smoothstep(ringR - 0.26, ringR - 0.02, r) * 0.34;
                float rays = pow(0.5 + 0.5 * cos(ang * 10.0 + _Seed * 5.0), 8.0) * exp(-abs(r - ringR) * 14.0) * 0.30;
                float fade = smoothstep(0.99, 0.88, r) * (1.0 - _Progress) * smoothstep(0.0, 0.12, _Progress);

                float intensity = (rim * 1.35 + wake + rays) * fade;
                half3 col = lerp(_Color.rgb, half3(1.0, 1.0, 1.0), saturate(rim * 0.7));
                return half4(col, saturate(intensity) * _Color.a);
            }

            half4 EvalSpeedWake(float2 uv)
            {
                // Compact aerodynamic slipstream & kinetic thrust trail (halfWidth 0.19 m, z: -1.75..+0.72 m -> 0.38 x 2.47 m).
                // _Progress 0..1 = flight thrust; _Progress 1..2 = overdrive braking/carry pressure keeping speed feel without overpowering the 3D sword.
                float x = uv.x * 2.0 - 1.0;
                float ax = abs(x);
                float y = uv.y;
                float edgeFade = smoothstep(0.0, 0.12, uv.x) * smoothstep(1.0, 0.88, uv.x)
                               * smoothstep(0.0, 0.24, y) * smoothstep(1.0, 0.80, y);
                if (edgeFade <= 0.001) return 0;

                float thrust = saturate(_Progress);
                float overdrive = saturate(_Progress - 1.0);
                float speedMul = lerp(18.0, 30.0, thrust) + overdrive * 18.0;
                float t = _Time.y * speedMul + _Seed * 11.0;

                // Sleek tapered comet wake that dissolves smoothly behind the pommel instead of reading as a thick laser beam.
                float taper = lerp(0.03, lerp(0.24, 0.32, overdrive), pow(saturate(y), 0.78));
                float waveA = sin(y * 16.0 + t * 1.45 + _Seed * 6.0);
                float waveB = cos(y * 8.0 + t * 0.85 - _Seed * 2.3);
                float flow = 0.62 + 0.38 * waveA * waveB;
                float nx = ax / max(0.03, taper);
                float tailGlow = exp(-nx * nx * 2.4) * pow(saturate(y), 1.15) * smoothstep(0.96, 0.62, y)
                               * flow * (0.48 + overdrive * 0.24);

                // Subtle narrow core spine so the 3D blade remains the visual hero.
                float spineSharp = lerp(68.0, 48.0, overdrive);
                float coreSpine = exp(-ax * ax * spineSharp) * smoothstep(0.14, 0.46, y) * smoothstep(0.90, 0.56, y)
                                * (0.74 + 0.26 * sin(y * 22.0 + t * 1.9 + _Seed * 3.1)) * (0.48 + overdrive * 0.22);

                // Paired delicate slipstream ribbons peeling off the blade edges & crossguard wings.
                float wingX = lerp(0.14, lerp(0.48, 0.62, overdrive), pow(saturate(y), 0.65));
                float wingFlow = 0.52 + 0.48 * sin(y * 20.0 + t * 1.65 + _Seed * 4.1);
                float wingWisps = exp(-pow((ax - wingX) / 0.054, 2.0))
                                * smoothstep(0.14, 0.54, y) * smoothstep(0.98, 0.78, y)
                                * wingFlow * (0.42 + overdrive * 0.30);

                // Fine outer shearing slip-lines that ignite under braking/carry overdrive to convey opposing velocity.
                float shearX = lerp(0.26, 0.80, pow(saturate(y), 0.58));
                float shearWave = smoothstep(0.20, 0.86, 0.5 + 0.5 * sin(y * 26.0 + t * 2.2 + _Seed * 7.3));
                float shearLines = exp(-pow((ax - shearX) / 0.038, 2.0))
                                 * smoothstep(0.20, 0.64, y) * smoothstep(0.95, 0.76, y)
                                 * shearWave * overdrive * 0.44;

                // 8 crisp high-velocity spark needles streaking backward along the slipstream.
                float sparks = 0.0;
                [unroll]
                for (int i = 0; i < 8; i++)
                {
                    float fi = (float)i;
                    float h1 = Hash11(fi * 4.13 + _Seed * 9.7);
                    float h2 = Hash11(fi * 8.27 + _Seed * 5.3 + 11.0);
                    float h3 = Hash11(fi * 13.7 + 2.9);
                    float life = frac(_Time.y * (3.2 + h3 * 2.4 + overdrive * 2.2) + h2);
                    float sy = lerp(0.92, 0.08, life);
                    float sx = (h1 * 2.0 - 1.0) * lerp(0.14, lerp(0.46, 0.66, overdrive), life);
                    float2 sd = float2((x - sx) * 0.19, (y - sy) * 2.47);
                    float needle = exp(-abs(sd.x) * 78.0) * exp(-abs(sd.y) * lerp(11.0, 7.5, overdrive));
                    sparks += needle * smoothstep(0.0, 0.14, life) * (1.0 - life) * (0.85 + overdrive * 0.32);
                }

                float intensity = (tailGlow + coreSpine + wingWisps + shearLines + sparks) * edgeFade;
                half3 col = lerp(_Color.rgb, CoreWhite(_Color.rgb), saturate(coreSpine * 0.55 + sparks * 0.72 + shearLines * 0.42));
                return half4(col, saturate(intensity) * _Color.a);
            }

            half4 EvalTraceMotes(float2 uv)
            {
                // Delicate pinpoint crystal-starlight mana sparks shimmering around the materializing blade (uv.y = hilt->tip).
                float2 p = uv;
                float edgeFade = smoothstep(0.0, 0.14, p.x) * smoothstep(1.0, 0.86, p.x)
                               * smoothstep(0.0, 0.10, p.y) * smoothstep(1.0, 0.90, p.y);
                if (edgeFade <= 0.001) return 0;

                float accum = 0.0;
                float coreAccum = 0.0;
                [unroll]
                for (int i = 0; i < 14; i++)
                {
                    float fi = (float)i;
                    float r1 = Hash11(fi * 3.17 + _Seed * 11.3);
                    float r2 = Hash11(fi * 7.41 + _Seed * 5.7 + 19.0);
                    float r3 = Hash11(fi * 11.9 + 4.2);

                    // Distribute crisp tiny sparks hugging the blade silhouette, drifting slightly outward & forward.
                    float side = (i % 2 == 0) ? 1.0 : -1.0;
                    float mx = 0.5 + side * lerp(0.08, 0.34, r1) * lerp(0.72, 1.18, _Progress);
                    float my = lerp(0.12, 0.90, frac(r2 + _Progress * lerp(0.14, 0.32, r3)));
                    // Quad is ~2.2x longer along uv.y than uv.x -> normalize delta to true circular world-space proportions!
                    float2 d = float2(p.x - mx, (p.y - my) * 2.2);
                    float r2sq = dot(d, d);
                    float pinpoint = exp(-r2sq * 720.0);
                    float softHalo = exp(-r2sq * 145.0) * 0.28;
                    float starCross = (exp(-abs(d.x) * 85.0 - abs(d.y) * 18.0) + exp(-abs(d.y) * 85.0 - abs(d.x) * 18.0)) * 0.42;
                    float twinkle = 0.45 + 0.55 * sin(_Time.y * (10.0 + r3 * 12.0) + fi * 2.3 + _Seed * 9.0);
                    float reveal = smoothstep(my - 0.22, my + 0.04, _Progress * 1.38) * smoothstep(1.0, 0.78, _Progress);
                    float m = (pinpoint * 1.25 + softHalo + starCross) * twinkle * reveal;
                    accum += m;
                    coreAccum += pinpoint * twinkle * reveal;
                }

                float intensity = saturate(accum) * edgeFade;
                half3 col = lerp(_Color.rgb, half3(0.95, 1.0, 1.0), saturate(coreAccum * 0.95));
                return half4(col, intensity * _Color.a);
            }

            half4 EvalClashFlare(float2 uv)
            {
                // Crossed quad along +Z (halfWidth 0.78 m, z: -0.55..+1.28 m -> 1.56 x 1.83 m), sword tip z=1.08 at uv=(0.5, 0.891).
                // Supersonic braking bow-shock cone + streaming pressure ribs + 14 metallic sparks spraying strictly backward off the tip.
                float2 d = float2((uv.x - 0.5) * 1.56, (uv.y - 0.891) * 1.83);
                float ax = abs(d.x);
                float r = length(d);

                float edgeFade = smoothstep(0.0, 0.08, uv.x) * smoothstep(1.0, 0.92, uv.x)
                               * smoothstep(0.0, 0.08, uv.y) * smoothstep(1.0, 0.92, uv.y);
                if (edgeFade <= 0.001) return 0;

                float t = _Time.y;
                float force = clamp(_Progress, 0.35, 1.50);
                float flicker = 0.84 + 0.16 * sin(t * 52.0 + _Seed * 13.0) * cos(t * 33.0 - _Seed * 7.0);

                // Incandescent tip contact weld + sharp transverse impact plane glint (strictly confined to tip).
                float core = exp(-r * r * 320.0) * 1.05 * flicker;
                float glintH = exp(-abs(d.y) * 86.0 - ax * 5.6) * 0.72 * flicker;
                float glintV = exp(-ax * 92.0 - abs(d.y) * 15.0) * 0.22 * flicker;

                // Parabolic braking bow-shock cone opening backward from the tip (reads as colliding opposing velocities).
                float back = max(0.0, -d.y + 0.02);
                float coneX = 0.09 + 0.44 * pow(back, 0.74);
                float coneMask = smoothstep(0.06, -0.02, d.y) * smoothstep(-1.45, -0.18, d.y);
                float coneFlow = 0.52 + 0.48 * sin(back * 22.0 - t * 34.0 + _Seed * 5.7);
                float bowShock = exp(-pow((ax - coneX) / 0.034, 2.0)) * coneMask * (0.58 + 0.52 * coneFlow);
                float innerShock = exp(-pow((ax - coneX * 0.62) / 0.028, 2.0)) * coneMask
                                 * (0.45 + 0.55 * sin(back * 30.0 - t * 42.0 - _Seed * 3.1)) * 0.42;

                // 2 shedding supersonic shock crescents peeling backward from tip to hilt (clearly visible from top-down MOBA camera).
                float crescents = 0.0;
                [unroll]
                for (int w = 0; w < 2; w++)
                {
                    float wPhase = frac(t * 4.2 + _Seed * 0.41 + (float)w * 0.5);
                    float wBack = lerp(0.03, 1.24, wPhase);
                    float wHalf = lerp(0.16, 0.60, pow(wPhase, 0.75));
                    float xNorm = ax / max(0.06, wHalf);
                    // Swept parabolic arc curving backward as x approaches the cone rim.
                    float curveY = -wBack - (xNorm * xNorm) * lerp(0.10, 0.28, wPhase);
                    float band = exp(-abs(d.y - curveY) * lerp(48.0, 26.0, wPhase))
                               * smoothstep(1.18, 0.72, xNorm)
                               * smoothstep(0.0, 0.14, wPhase) * pow(1.0 - wPhase, 1.15);
                    crescents += band * 0.95;
                }

                // Compact glowing crescent pressure arc hugging the tip nose.
                float arcR = 0.19 + 0.020 * sin(t * 30.0 + _Seed * 5.0);
                float arcRing = exp(-abs(r - arcR) * 40.0) * smoothstep(-0.16, 0.03, d.y) * 0.62;

                // 14 crisp high-velocity friction spark needles spraying backward/outward up to 1.15 m off the tip.
                float sparks = 0.0;
                float sparkCore = 0.0;
                [unroll]
                for (int i = 0; i < 14; i++)
                {
                    float fi = (float)i;
                    float h1 = Hash11(fi * 3.71 + _Seed * 11.3);
                    float h2 = Hash11(fi * 7.19 + _Seed * 5.9 + 17.0);
                    float h3 = Hash11(fi * 11.43 + 3.1);
                    float side = (i % 2 == 0) ? 1.0 : -1.0;
                    float spread = lerp(0.26, 1.18, h1);
                    float2 dir = float2(side * sin(spread), -cos(spread));
                    float speed = lerp(3.0, 5.6, h3);
                    float life = frac(t * speed + h2);
                    float ease = 1.0 - (1.0 - life) * (1.0 - life);
                    float dist = lerp(0.05, lerp(0.45, 1.12, h2), ease);

                    float along = dot(d, dir);
                    float perp = abs(d.x * dir.y - d.y * dir.x);
                    float sAlong = along - dist;
                    float needle = exp(-perp * 92.0) * exp(-max(0.0, sAlong) * 36.0) * exp(-max(0.0, -sAlong) * 8.5);
                    float env = smoothstep(0.0, 0.09, life) * pow(max(0.0, 1.0 - life), 1.10);
                    sparks += needle * env * 1.32;
                    sparkCore += needle * env * (1.0 - life * 0.50);
                }

                float intensity = saturate((core + glintH + glintV + arcRing + bowShock + innerShock + crescents + sparks) * force) * edgeFade;
                half3 sparkHot = lerp(half3(1.0, 0.90, 0.58), CoreWhite(_Color.rgb), 0.55);
                half3 col = lerp(_Color.rgb, sparkHot, saturate(core * 0.80 + glintH * 0.58 + crescents * 0.45 + sparkCore * 0.82));
                return half4(col, intensity * _Color.a);
            }

            half4 EvalImpactBurst(float2 uv)
            {
                // Radial hit flash, razor shockwave ring & 10 shattering blade-mana shards (XY / XZ quad).
                float2 p = uv * 2.0 - 1.0;
                float r = length(p);
                if (r > 0.99) return 0;

                float edgeMask = smoothstep(0.99, 0.86, r);
                float u = saturate(_Progress);
                float ease = 1.0 - (1.0 - u) * (1.0 - u);

                float ca = cos(_Seed * 2.7), sa = sin(_Seed * 2.7);
                float2 pr = float2(p.x * ca - p.y * sa, p.x * sa + p.y * ca);

                // Instantaneous incandescent 4-point star-flash snapping cleanly away.
                float flashEnv = 1.0 - smoothstep(0.04, 0.46, u);
                float starA = exp(-abs(pr.y) * 34.0 - abs(pr.x) * 3.4);
                float starB = exp(-abs(pr.x) * 34.0 - abs(pr.y) * 4.2) * 0.85;
                float hotCore = exp(-r * r * 26.0) * 1.25;
                float flash = (hotCore + starA * 1.15 + starB) * flashEnv;

                // Crisp expanding impact shockwave ring.
                float ringR = lerp(0.14, 0.86, ease);
                float ringFade = (1.0 - u) * smoothstep(0.0, 0.08, u);
                float ring = exp(-abs(r - ringR) * 48.0) * 1.20 * ringFade;
                float innerRim = smoothstep(ringR, ringR - 0.14, r) * smoothstep(ringR - 0.18, ringR - 0.02, r) * 0.26 * ringFade;

                // 10 faceted mana shards erupting radially from the strike point.
                float shards = 0.0;
                [unroll]
                for (int i = 0; i < 10; i++)
                {
                    float fi = (float)i;
                    float h1 = Hash11(fi * 5.17 + _Seed * 8.3);
                    float h2 = Hash11(fi * 9.41 + _Seed * 4.7 + 7.0);
                    float ang = (fi / 10.0) * (2.0 * PI) + (h1 - 0.5) * 0.46 + _Seed * 3.1;
                    float2 dir = float2(cos(ang), sin(ang));
                    float reach = lerp(0.08, lerp(0.52, 0.92, h2), ease);
                    float along = dot(p, dir) - reach;
                    float perp = abs(p.x * dir.y - p.y * dir.x);
                    float shard = exp(-perp * 46.0) * exp(-abs(along) * 14.5) * (1.0 - smoothstep(0.24, 1.0, u));
                    shards += shard * 1.12;
                }

                float intensity = (flash + ring + innerRim + shards) * edgeMask;
                half3 col = lerp(_Color.rgb, CoreWhite(_Color.rgb), saturate(flash * 0.85 + ring * 0.55 + shards * 0.55));
                return half4(col, saturate(intensity) * _Color.a);
            }

            half4 EvalPierceSlash(float2 uv)
            {
                // Crossed 3D quad aligned along strike direction (+Z, halfWidth 0.82 m, z: -1.30..+1.15 m -> 1.64 x 2.45 m).
                // Razor pierce line slicing cleanly through target + swept shock chevron + directional exit-spark spray.
                float2 d = float2((uv.x - 0.5) * 1.64, (uv.y - 0.531) * 2.45);
                float edgeFade = smoothstep(0.0, 0.08, uv.x) * smoothstep(1.0, 0.92, uv.x)
                               * smoothstep(0.0, 0.08, uv.y) * smoothstep(1.0, 0.92, uv.y);
                if (edgeFade <= 0.001) return 0;

                float u = saturate(_Progress);
                float ease = 1.0 - (1.0 - u) * (1.0 - u);

                // Blinding razor pierce streak slicing all the way through the target body.
                float pierceEnv = 1.0 - smoothstep(0.08, 0.78, u);
                float ySpan = smoothstep(-1.10, -0.35, d.y) * smoothstep(1.02, 0.28, d.y);
                float lineW = lerp(0.048, 0.009, u);
                float pierce = exp(-abs(d.x) / lineW) * ySpan * pierceEnv * 1.40;
                float pierceCore = exp(-abs(d.x) / max(0.004, lineW * 0.36)) * ySpan * pierceEnv;

                // Swept forward shock chevron opening across the hit point.
                float chevY = d.y - lerp(-0.24, 0.30, ease);
                float chevDist = abs(chevY + abs(d.x) * 1.25);
                float chev = exp(-chevDist * 24.0) * smoothstep(0.68, 0.06, abs(d.x)) * (1.0 - smoothstep(0.05, 0.68, u)) * 0.82;

                // 8 directional impact sparks shooting outward beyond the target silhouette.
                float sparks = 0.0;
                float2 pOff = d - float2(0.0, -0.05);
                [unroll]
                for (int i = 0; i < 8; i++)
                {
                    float fi = (float)i;
                    float h1 = Hash11(fi * 4.31 + _Seed * 12.1);
                    float h2 = Hash11(fi * 8.73 + _Seed * 6.7 + 5.0);
                    float side = (i % 2 == 0) ? 1.0 : -1.0;
                    float baseAng = i < 6 ? side * lerp(0.14, 0.85, h1) : (PI - side * lerp(0.28, 0.75, h1));
                    float2 dir = float2(sin(baseAng), cos(baseAng));
                    float reach = lerp(0.10, lerp(0.52, 0.98, h2), ease);
                    float along = dot(pOff, dir);
                    float perp = abs(pOff.x * dir.y - pOff.y * dir.x);
                    float spark = exp(-perp * 95.0) * exp(-abs(along - reach) * 11.0) * (1.0 - smoothstep(0.20, 1.0, u));
                    sparks += spark * 1.32;
                }

                float intensity = (pierce + chev + sparks) * edgeFade;
                half3 col = lerp(_Color.rgb, CoreWhite(_Color.rgb), saturate(pierceCore * 0.90 + chev * 0.50 + sparks * 0.78));
                return half4(col, saturate(intensity) * _Color.a);
            }

            half4 EvalCaliburnWave(float2 uv)
            {
                // Clean, radiant holy-light crescent slash wave (uv.x = -1..+1 across width, uv.y = 0..1 tail->leading edge).
                float x = uv.x * 2.0 - 1.0;
                float ax = abs(x);
                float y = uv.y;
                float edgeFade = smoothstep(0.0, 0.08, uv.x) * smoothstep(1.0, 0.92, uv.x)
                               * smoothstep(0.0, 0.14, y) * smoothstep(1.0, 0.94, y);
                if (edgeFade <= 0.001) return 0;

                float u = saturate(_Progress);
                float t = _Time.y * 16.0 + _Seed * 7.0;

                // Swept parabolic holy crescent blade edge: crisp nose at y=0.88, tapering cleanly toward outer wings.
                float arcY = 0.88 - ax * ax * 0.44;
                float behind = arcY - y;
                float sideMask = smoothstep(1.0, 0.48, ax);

                // Blinding razor-sharp incandescent leading edge (reads immediately as Excalibur/Caliburn beam blade).
                float leadCore = exp(-abs(behind) * 86.0) * sideMask * 1.85;
                float leadRim = exp(-abs(behind) * 24.0) * sideMask * 1.55;

                // Silky streaming golden-light wake behind the blade edge — luminous, zero dark smoke or clutter.
                float inWake = smoothstep(-0.025, 0.035, behind) * exp(-max(0.0, behind) * 3.1);
                float ribFlow = 0.72 + 0.28 * sin(x * 14.0 + t * 0.5) * cos(y * 20.0 - t * 1.5);
                float wake = inWake * sideMask * ribFlow * 1.12;

                // Crisp inner holy-light energy ribbon + fine twinkling golden motes trailing behind.
                float innerRib = exp(-abs(behind - 0.14) * 32.0) * smoothstep(0.84, 0.16, ax) * 0.62;
                float sparks = 0.0;
                [unroll]
                for (int i = 0; i < 8; i++)
                {
                    float fi = (float)i;
                    float h1 = Hash11(fi * 4.71 + _Seed * 9.1);
                    float h2 = Hash11(fi * 8.13 + _Seed * 3.7 + 5.0);
                    float sx = (h1 * 2.0 - 1.0) * 0.76;
                    float sy = (0.86 - sx * sx * 0.42) - frac(h2 + u * 0.90) * 0.64;
                    float2 d = float2((x - sx) * 1.35, (y - sy) * 1.75);
                    sparks += exp(-dot(d, d) * 240.0) * smoothstep(0.0, 0.10, u) * 0.95;
                }

                float env = smoothstep(0.0, 0.08, u) * (1.0 - smoothstep(0.76, 1.0, u));
                float intensity = (leadCore * 0.85 + leadRim + wake + innerRib + sparks) * edgeFade * env;
                half3 col = lerp(_Color.rgb, half3(1.0, 0.99, 0.90), saturate(leadCore * 0.90 + innerRib * 0.50 + sparks * 0.72));
                return half4(col, saturate(intensity) * _Color.a);
            }

            half4 EvalAvalonDome(Varyings input)
            {
                // 3D Fresnel golden sanctuary barrier dome (uv.x = azimuth 0..1, uv.y = elevation 0..1).
                // _Progress < 0: persistent sanctuary aura (Avalon buff); _Progress >= 0: one-shot expanding shell (activate / counter-pulse / dispel shatter).
                float3 N = normalize(input.normalWS);
                float3 V = normalize(input.viewDirWS);
                float ndotv = abs(dot(N, V));
                float fresnel = pow(saturate(1.0 - ndotv), 2.35);
                float rimSharp = pow(saturate(1.0 - ndotv), 5.2);

                float2 uv = input.uv;
                float t = _Time.y;
                float bottomFade = smoothstep(0.0, 0.08, uv.y);
                float topFade = smoothstep(1.0, 0.94, uv.y);

                // Delicate Fate sacred energy lattice: scrolling fine meridian & latitude light threads (subtle, never noisy).
                float latBand = pow(0.5 + 0.5 * cos((uv.y * 9.0 - t * 0.55) * 6.28318), 16.0);
                float lonBand = pow(0.5 + 0.5 * cos((uv.x * 12.0 + t * 0.14 + _Seed) * 6.28318), 18.0);
                float diagA = pow(0.5 + 0.5 * cos((uv.x * 10.0 + uv.y * 5.0 - t * 0.35) * 6.28318), 18.0);
                float diagB = pow(0.5 + 0.5 * cos((uv.x * 10.0 - uv.y * 5.0 + t * 0.35) * 6.28318), 18.0);
                float lattice = max(max(latBand * 0.55, lonBand * 0.38), max(diagA, diagB) * 0.42) * (0.28 + 0.72 * fresnel);

                // Ground sanctuary rim glow where dome meets floor.
                float baseRing = exp(-abs(uv.y - 0.045) * 42.0) * 0.85;

                // Gentle rising golden fairy-light motes inside the sanctuary dome.
                float motes = 0.0;
                [unroll]
                for (int i = 0; i < 8; i++)
                {
                    float fi = (float)i;
                    float h1 = Hash11(fi * 5.31 + _Seed * 3.7);
                    float h2 = Hash11(fi * 9.17 + _Seed * 7.1 + 11.0);
                    float mx = frac(h1 + sin(t * 0.7 + fi) * 0.025);
                    float my = frac(h2 + t * (0.22 + h1 * 0.18));
                    float dx = min(abs(uv.x - mx), 1.0 - abs(uv.x - mx)) * 6.0;
                    float dy = (uv.y - my) * 3.2;
                    float d2 = dx * dx + dy * dy;
                    motes += exp(-d2 * 140.0) * smoothstep(0.05, 0.25, my) * smoothstep(0.95, 0.70, my) * 0.90;
                }

                // Soft breathing aura pulse on persistent dome vs crisp flash-expand fade on burst shell.
                float env = 1.0;
                float shellBoost = 1.0;
                if (_Progress >= 0.0)
                {
                    float u = saturate(_Progress);
                    env = smoothstep(0.0, 0.12, u) * pow(1.0 - u, 1.35);
                    shellBoost = lerp(1.55, 0.85, u);
                    motes *= 0.4;
                }
                else
                {
                    env = 0.86 + 0.14 * sin(t * 4.5 + _Seed);
                }

                float intensity = (fresnel * 0.82 + rimSharp * 1.15 + lattice * 0.58 + baseRing + motes) * bottomFade * (0.45 + 0.55 * topFade) * env * shellBoost;
                half3 hot = CoreWhite(_Color.rgb);
                half3 col = lerp(_Color.rgb, hot, saturate(rimSharp * 0.80 + baseRing * 0.45 + motes * 0.75 + lattice * 0.35));
                return half4(col, saturate(intensity) * _Color.a);
            }

            half4 EvalNineLivesArc(float2 uv)
            {
                // Curved 3D anime blade-slash ribbon (uv.x = 0..1 along sweep arc, uv.y = 0 inner trail -> 1 outer razor edge).
                float u = saturate(_Progress);
                float head = lerp(0.58, 1.0, smoothstep(0.0, 0.24, u));
                float tail = smoothstep(0.14, 1.0, u);
                float inSpan = smoothstep(tail - 0.16, tail + 0.08, uv.x) * smoothstep(head + 0.06, head - 0.10, uv.x);
                if (inSpan <= 0.001) return 0;

                // Taper ribbon width cleanly toward tail and razor tip.
                float spanPos = saturate((uv.x - tail) / max(0.08, head - tail));
                float widthTaper = sin(spanPos * PI);
                float edgeY = 0.88;
                float distFromEdge = edgeY - uv.y;

                // Blinding razor-sharp incandescent cutting edge along outer rim (uv.y ~ 0.86..0.94).
                float razorCore = exp(-abs(distFromEdge) * 58.0) * smoothstep(0.0, 0.22, spanPos) * 1.85;
                float razorGlow = exp(-abs(distFromEdge) * 15.0) * widthTaper * 1.42;

                // Swept high-velocity anime speed-lines trailing cleanly inward from the blade edge.
                float behindEdge = smoothstep(-0.04, 0.04, distFromEdge) * exp(-max(0.0, distFromEdge) * lerp(4.6, 2.2, widthTaper));
                float streak1 = 0.58 + 0.42 * sin(uv.y * 42.0 + _Seed * 9.0);
                float streak2 = 0.62 + 0.38 * cos(uv.x * 26.0 - u * 18.0 + _Seed * 5.0);
                float trail = behindEdge * widthTaper * streak1 * streak2 * 1.28;

                // Fine cutting spark needles snapping off the tip of the sweep.
                float tipD = abs(uv.x - head) * 4.5 + abs(uv.y - edgeY) * 3.0;
                float tipFlash = exp(-tipD * 6.0) * (1.0 - smoothstep(0.35, 0.95, u)) * 1.25;

                float fade = 1.0 - smoothstep(0.55, 1.0, u);
                float edgeSoft = smoothstep(0.0, 0.06, uv.y) * smoothstep(1.0, 0.93, uv.y);
                float intensity = (razorCore + razorGlow + trail + tipFlash) * inSpan * fade * edgeSoft;
                half3 hotEdge = lerp(_Color.rgb, half3(1.0, 0.96, 0.92), 0.78);
                half3 col = lerp(_Color.rgb, hotEdge, saturate(razorCore * 0.72 + tipFlash * 0.60));
                return half4(col, saturate(intensity) * _Color.a);
            }

            half4 EvalAzothPierce(float2 uv)
            {
                // Crossed 3D quad aligned strictly along dagger thrust (+Z, 1.44 x 2.00 m).
                // Surgical amethyst-white needle piercing straight through chest + diamond gem-star + rear crystal spray!
                float2 d = float2((uv.x - 0.5) * 1.44, (uv.y - 0.525) * 2.00);
                float edgeFade = smoothstep(0.0, 0.07, uv.x) * smoothstep(1.0, 0.93, uv.x)
                               * smoothstep(0.0, 0.07, uv.y) * smoothstep(1.0, 0.93, uv.y);
                if (edgeFade <= 0.001) return 0;

                float u = saturate(_Progress);
                float ease = 1.0 - (1.0 - u) * (1.0 - u);

                // Blinding razor-sharp needle beam shooting cleanly through entry (d.y=-0.35) out the back (d.y=+0.95).
                float beamEnv = smoothstep(0.0, 0.05, u) * (1.0 - smoothstep(0.20, 0.88, u));
                float ySpan = smoothstep(-0.82, -0.16, d.y) * smoothstep(0.98, 0.22, d.y);
                float coreW = lerp(0.032, 0.007, u);
                float haloW = lerp(0.105, 0.024, u);
                float needleCore = exp(-abs(d.x) / coreW) * ySpan * beamEnv * 1.95;
                float needleHalo = exp(-abs(d.x) / haloW) * ySpan * beamEnv * 1.15;

                // Iconic Tohsaka-gem 4-point diamond star flash + crisp diagonal X-glint right at chest entry (d.y = -0.10).
                float2 pd = d - float2(0.0, -0.10);
                float starEnv = smoothstep(0.0, 0.04, u) * (1.0 - smoothstep(0.10, 0.68, u));
                float starH = exp(-abs(pd.y) * 44.0 - abs(pd.x) * 3.6) * 1.85;
                float starV = exp(-abs(pd.x) * 42.0 - abs(pd.y) * 4.4) * 1.35;
                float diagX = (exp(-abs(pd.x - pd.y) * 38.0) + exp(-abs(pd.x + pd.y) * 38.0)) * exp(-length(pd) * 4.5) * 0.95;
                float gemCore = exp(-(abs(pd.x) * 5.2 + abs(pd.y) * 4.2)) * 2.10;
                float gemStar = (starH + starV + diagX + gemCore) * starEnv;

                // Crisp swept forward shock chevron bursting out behind the target's back.
                float chevY = d.y - lerp(-0.14, 0.42, ease);
                float chev = exp(-abs(chevY + abs(d.x) * 1.38) * 30.0)
                           * smoothstep(0.64, 0.04, abs(d.x))
                           * (1.0 - smoothstep(0.08, 0.72, u)) * 1.05;

                // 10 sharp prismatic crystal splinters erupting forward out the exit side.
                float splinters = 0.0;
                [unroll]
                for (int i = 0; i < 10; i++)
                {
                    float fi = (float)i;
                    float h1 = Hash11(fi * 4.71 + _Seed * 10.3);
                    float h2 = Hash11(fi * 8.39 + _Seed * 5.7 + 7.0);
                    float side = (i % 2 == 0) ? 1.0 : -1.0;
                    float ang = side * lerp(0.08, 0.72, h1);
                    float2 dir = float2(sin(ang), cos(ang));
                    float reach = lerp(0.08, lerp(0.45, 0.94, h2), ease);
                    float along = dot(pd, dir);
                    float perp = abs(pd.x * dir.y - pd.y * dir.x);
                    float sp = exp(-perp * 85.0) * exp(-abs(along - reach) * 14.0) * (1.0 - smoothstep(0.24, 1.0, u));
                    splinters += sp * 1.45;
                }

                float intensity = (needleCore + needleHalo + gemStar + chev + splinters) * edgeFade;
                half3 cyanIce = half3(0.55, 0.98, 1.0);
                half3 col = lerp(_Color.rgb, cyanIce, saturate(chev * 0.55 + splinters * 0.48 + needleHalo * 0.35));
                col = lerp(col, half3(1.0, 0.99, 1.0), saturate(needleCore * 0.75 + gemCore * 0.85 + starH * 0.55));
                return half4(col, saturate(intensity) * _Color.a);
            }

            half4 EvalAzothDispelShatter(float2 uv)
            {
                // Fracturing hexagonal mystic seal breaking into 12 prismatic amethyst-cyan crystal shards!
                // Replaces the Avalon-like bubble dome so Azoth Strong Dispel reads unmistakably as "MAGIC SHATTERED".
                float2 p = uv * 2.0 - 1.0;
                float r = length(p);
                if (r > 0.99) return 0;

                float edgeMask = smoothstep(0.99, 0.86, r);
                float u = saturate(_Progress);
                float ease = 1.0 - (1.0 - u) * (1.0 - u);
                float ang = atan2(p.y, p.x);

                // Hexagonal SDF distance (6-sided mystic barrier sigil snapping open immediately on strike).
                float aHex = abs(frac((ang + _Seed) / 1.0471975 + 0.5) - 0.5) * 1.0471975;
                float hexR = r * cos(aHex);
                float fastEase = 1.0 - pow(1.0 - u, 2.6);
                float sigilR = lerp(0.38, 0.82, fastEase);
                float gapMask = smoothstep(0.04 + u * 0.18, 0.14 + u * 0.18, abs(sin((ang + _Seed) * 3.0)));
                float hexRim = exp(-abs(hexR - sigilR) * 38.0) * gapMask * (1.0 - smoothstep(0.28, 0.92, u)) * 1.75;
                float innerHex = exp(-abs(hexR - sigilR * 0.64) * 46.0) * (1.0 - smoothstep(0.14, 0.72, u)) * 1.30;

                // 6 razor fracture lightning cracks snapping radially from center during initial break (u = 0..0.52).
                float crackPhase = 1.0 - smoothstep(0.10, 0.56, u);
                float crackAngle = abs(sin((ang + _Seed) * 3.0));
                float cracks = exp(-crackAngle * 24.0) * smoothstep(0.06, 0.22, r) * smoothstep(sigilR + 0.18, sigilR - 0.06, r) * crackPhase * 1.65;

                // 12 crisp faceted diamond crystal shards flying outward immediately with bright specular edges.
                float shards = 0.0;
                float shardEdge = 0.0;
                [unroll]
                for (int i = 0; i < 12; i++)
                {
                    float fi = (float)i;
                    float h1 = Hash11(fi * 5.23 + _Seed * 8.1);
                    float h2 = Hash11(fi * 9.17 + _Seed * 4.3 + 13.0);
                    float h3 = Hash11(fi * 13.7 + 2.5);
                    float a = (fi / 12.0) * 6.28318 + (h1 - 0.5) * 0.34 + _Seed * 1.7;
                    float2 dir = float2(cos(a), sin(a));
                    float spin = a + u * (h3 > 0.5 ? 2.6 : -2.6);
                    float2 sDir = float2(cos(spin), sin(spin));
                    float2 sPerp = float2(-sDir.y, sDir.x);

                    float dist = lerp(0.26, lerp(0.64, 0.95, h2), fastEase);
                    float2 q = p - dir * dist;
                    float sd = abs(dot(q, sDir)) * 0.62 + abs(dot(q, sPerp)) * 1.48;
                    float sz = lerp(0.088, 0.028, u) * (0.76 + 0.52 * h1);
                    float body = smoothstep(sz, sz * 0.32, sd);
                    float rim = exp(-abs(sd - sz * 0.72) * 85.0);
                    float sFade = smoothstep(0.0, 0.08, u) * (1.0 - smoothstep(0.42, 1.0, u));
                    shards += body * sFade * 1.25;
                    shardEdge += rim * sFade * 1.55;
                }

                float intensity = (hexRim + innerHex + cracks + shards + shardEdge) * edgeMask;
                half3 cyanIce = half3(0.32, 0.96, 1.0);
                half3 col = lerp(_Color.rgb, cyanIce, saturate(shards * 0.55 + hexRim * 0.45));
                col = lerp(col, half3(1.0, 0.99, 1.0), saturate(cracks * 0.75 + shardEdge * 0.80 + innerHex * 0.50));
                return half4(col, saturate(intensity) * _Color.a);
            }

            half4 EvalAzothBladeGlint(float2 uv)
            {
                // Iconic anime dagger-gem diamond glint on Azoth tip during overhead windup!
                float2 p = uv * 2.0 - 1.0;
                float r = length(p);
                if (r > 0.99) return 0;

                float u = saturate(_Progress);
                float pulse = sin(u * PI);
                float edgeMask = smoothstep(0.99, 0.82, r);

                // Long crisp horizontal diamond flare + sharp vertical glint + jewel core.
                float flareH = exp(-abs(p.y) * 42.0 - abs(p.x) * 2.2) * 1.75;
                float flareV = exp(-abs(p.x) * 46.0 - abs(p.y) * 3.8) * 1.15;
                float diagA = exp(-abs(p.x - p.y) * 44.0 - r * 5.2) * 0.60;
                float diagB = exp(-abs(p.x + p.y) * 44.0 - r * 5.2) * 0.60;
                float core = exp(-r * r * 36.0) * 1.55;

                // Contracting mystic focus ring pulling energy into the Azoth gem right before the stab!
                float ringR = lerp(0.82, 0.14, u);
                float focusRing = exp(-abs(r - ringR) * 48.0) * 0.95;

                float intensity = (flareH + flareV + diagA + diagB + core + focusRing) * edgeMask * (0.35 + 0.65 * pulse);
                half3 col = lerp(_Color.rgb, half3(0.75, 0.98, 1.0), saturate(focusRing * 0.65 + flareH * 0.45));
                col = lerp(col, half3(1.0, 0.99, 1.0), saturate(core * 0.85 + flareH * 0.40));
                return half4(col, saturate(intensity) * _Color.a);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (_Mode < 0.5) return EvalTraceSeal(input.uv);
                if (_Mode < 1.5) return EvalLaunchRing(input.uv);
                if (_Mode < 2.5) return EvalSpeedWake(input.uv);
                if (_Mode < 3.5) return EvalTraceMotes(input.uv);
                if (_Mode < 4.5) return EvalClashFlare(input.uv);
                if (_Mode < 5.5) return EvalImpactBurst(input.uv);
                if (_Mode < 6.5) return EvalPierceSlash(input.uv);
                if (_Mode < 7.5) return EvalCaliburnWave(input.uv);
                if (_Mode < 8.5) return EvalAvalonDome(input);
                if (_Mode < 9.5) return EvalNineLivesArc(input.uv);
                if (_Mode < 10.5) return EvalAzothPierce(input.uv);
                if (_Mode < 11.5) return EvalAzothDispelShatter(input.uv);
                return EvalAzothBladeGlint(input.uv);
            }
            ENDHLSL
        }
    }
}
