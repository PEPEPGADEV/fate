// Heaven's Feel Grail Mud / Angra Mainyu Shadow VFX shader for Dark Sakura F, R & Grail Devour:
// _Mode = 0: Deep liquid pitch-black Grail mud pool (R summon portal, persistent puddles, capture/dissolve)
// _Mode = 1: Curved obsidian shadow ribbons / outward whip jets with razor-thin crimson backlit edges
// _Mode = 2: Rising pitch-black ink curls with steady glowing crimson core embers (zero strobing)
// _Mode = 3: FUC Shadow Giant slam crater — organic shattered abyssal fissures & fierce blood-scarlet shock front
// _Mode = 5: High-velocity razor-sharp obsidian ink-splatter needle streaks (3000_psp)
// _Mode = 6: F Shadow Giant telegraph swamp — opaque liquid Grail mud + razor-crisp segmented crimson countdown ring
// _Mode = 7: R Cast opening ritual pool — smoothly expands & pulls dark crimson summoning threads inward
Shader "Fbt/DarkSakuraCorruptionVfx"
{
    Properties
    {
        _NoiseTex ("Painted Flow Noise", 2D) = "gray" {}
        _SmokeTex ("Abyss Smoke / Fog", 2D) = "gray" {}
        _CrackTex ("Fissure Crack Map", 2D) = "black" {}
        _PrimaryColor ("Primary Color", Color) = (0.007, 0.002, 0.006, 0.99)
        _AccentColor ("Accent Color", Color) = (1.75, 0.032, 0.038, 1.0)
        _Mode ("Mode (0=Mud, 1=Ribbon, 2=Wisp, 3=Crater, 5=Shard, 6=Telegraph, 7=CastPool, 8=CurseOrb, 9=SkyRift)", Float) = 0.0
        _Progress ("Progress", Range(0, 1)) = 0.5
        _Alpha ("Alpha", Range(0, 1)) = 1.0
        _Seed ("Seed", Float) = 0.0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+14" "RenderType" = "Transparent" }

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -2, -2

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            TEXTURE2D(_SmokeTex); SAMPLER(sampler_SmokeTex);
            TEXTURE2D(_CrackTex); SAMPLER(sampler_CrackTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _PrimaryColor;
                half4 _AccentColor;
                half _Mode;
                half _Progress;
                half _Alpha;
                half _Seed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half4 color : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise2(float2 p)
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

            float Fbm2(float2 p)
            {
                float v = Noise2(p) * 0.65;
                v += Noise2(p * 2.17 + float2(11.3, -6.7)) * 0.35;
                return v;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.uv = input.uv;
                output.color = (half4)input.color;
                output.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float t = _Time.y;
                half alphaOut = 0.0h;
                half3 rgbOut = _PrimaryColor.rgb;
                int mode = (int)round(_Mode);

                if (mode == 0 || mode == 6 || mode == 7)
                {
                    // Textured glossy pitch-black Heaven's Feel Grail tar/mud pool (crisp on both dark asphalt and sunlit tile).
                    // Driven by painted flow noise + abyss smoke + fracture cracks so there is NEVER neon procedural spaghetti.
                    float rRaw = input.uv.x;
                    float ang = input.uv.y * 6.2831853;
                    float2 dir = float2(cos(ang), sin(ang));
                    float prog = saturate(_Progress);

                    float r = mode == 7
                        ? rRaw / max(0.20, lerp(0.34, 1.0, smoothstep(0.0, 0.92, prog)))
                        : rRaw;
                    float2 p = dir * r;

                    float spin = ang + r * 1.9 - t * 0.42 + _Seed;
                    float2 swirlUv = float2(cos(spin), sin(spin)) * (r * 0.62) + float2(0.5 + _Seed * 0.17, 0.5 - _Seed * 0.13);
                    float nTex1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, swirlUv + float2(t * 0.045, -t * 0.038)).r;
                    float smokeTex = 1.0 - SAMPLE_TEXTURE2D(_SmokeTex, sampler_SmokeTex, p * 0.85 + float2(0.5 - t * 0.032, 0.5 + t * 0.026) + _Seed * 0.11).r;
                    float n1 = saturate(lerp(nTex1, smokeTex, 0.45));
                    float n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, p * 1.65 + float2(n1 * 0.32, -n1 * 0.28) - t * 0.055 + _Seed * 0.23).r;

                    // Organic spilled-tar ink boundary lobes.
                    float lobes = sin(ang * 5.0 + _Seed * 1.9) * 0.032
                        + cos(ang * 9.0 - _Seed * 2.7 + t * 0.28) * 0.018
                        + (n1 - 0.5) * 0.13 + (n2 - 0.5) * 0.06;
                    float radial = r + lobes;

                    half mudMask = 1.0h - (half)smoothstep(0.84, 0.96, radial);
                    // Subtle oily obsidian gloss ripples across the boiling tar.
                    half oilSheen = (half)smoothstep(0.54, 0.88, n1) * mudMask * 0.13h;

                    // Authored fracture veins from _CrackTex + restrained swirling accent seams.
                    // Keep the body predominantly glossy pitch-black Heaven's Feel Grail tar — razor-fine cracks, never solid neon sheets!
                    float2 crackUv = p * 0.78 + 0.5 + float2(n1 - 0.5, n2 - 0.5) * 0.06;
                    float crackSample = SAMPLE_TEXTURE2D(_CrackTex, sampler_CrackTex, crackUv).r;
                    float crackSample2 = SAMPLE_TEXTURE2D(_CrackTex, sampler_CrackTex, float2(-p.y, p.x) * 0.96 + 0.5 - float2(n2 - 0.5, n1 - 0.5) * 0.05).r;
                    half veinIntensity = mode == 0 ? lerp(0.18h, 0.68h, (half)prog) : (mode == 7 ? 0.34h : 0.38h);
                    half crackSharp = (half)saturate(pow(saturate(crackSample), 4.2) * 1.35 + pow(saturate(crackSample2), 5.0) * 0.60);
                    half crackVeins = crackSharp * smoothstep(0.90h, 0.14h, (half)radial) * veinIntensity;
                    float ridge = 1.0 - abs(n2 * 2.0 - 1.0);
                    half subtleFlow = (half)pow(saturate(ridge), 34.0) * smoothstep(0.86h, 0.18h, (half)radial) * veinIntensity * 0.35h;

                    // Razor-fine broken meniscus hairline along the tar edge (never a fat glowing neon rim!).
                    float rimBreak = smoothstep(0.32, 0.80, n1 * 0.7 + n2 * 0.5);
                    half rimMult = mode == 0 ? lerp(0.34h, 0.78h, (half)prog) : 0.52h;
                    half outerHairline = (half)(exp(-pow((radial - 0.905) * 135.0, 2.0)) * (0.20 + 0.80 * rimBreak)) * rimMult;
                    half outerHalo = (half)(exp(-pow((radial - 0.90) * 42.0, 2.0)) * 0.08 * rimBreak) * rimMult;
                    half pulse = 0.86h + 0.14h * (half)sin(t * 2.6 + _Seed);

                    half3 obsidian = _PrimaryColor.rgb * (0.24h + 0.34h * (half)n1) + (_AccentColor.rgb * 0.028h) * oilSheen;
                    half3 accentDeep = _AccentColor.rgb * pulse;
                    half accentMask = saturate(crackVeins + subtleFlow + outerHairline * 0.82h + outerHalo);
                    rgbOut = lerp(obsidian, accentDeep, accentMask);
                    alphaOut = saturate(mudMask * _PrimaryColor.a + outerHairline * 0.50h + outerHalo * 0.30h);

                    if (mode == 6)
                    {
                        // F Shadow Giant telegraph: razor-crisp team-colored outer AoE perimeter ring (ally vs enemy
                        // readability from cast start to slam) + converging segmented countdown ring & epicenter lock.
                        float edgeFade = smoothstep(1.0, 0.965, rRaw);
                        float boundMod = 0.88 + 0.12 * sin(ang * 12.0 + t * 2.2);
                        half boundBackdrop = (half)(exp(-pow((rRaw - 0.938) * 34.0, 2.0)) * edgeFade * 0.45);
                        half boundCore = (half)(exp(-pow((rRaw - 0.938) * 108.0, 2.0)) * edgeFade * boundMod);
                        half boundHalo = (half)(exp(-pow((rRaw - 0.938) * 38.0, 2.0)) * edgeFade * 0.22);

                        float ringIntro = smoothstep(0.0, 0.08, prog);
                        float ringR = lerp(0.90, 0.09, prog);
                        float ticks = 0.70 + 0.30 * smoothstep(-0.15, 0.35, cos(ang * 8.0 - t * 1.4));
                        half mainRing = (half)(exp(-pow((rRaw - ringR) * 90.0, 2.0)) * ringIntro * ticks);
                        half ringAura = (half)(exp(-pow((rRaw - ringR) * 30.0, 2.0)) * ringIntro * 0.24);
                        // Crisp epicenter lock sigil (tight, never fat).
                        half lockRing = (half)(exp(-pow((rRaw - 0.105) * 70.0, 2.0)) * ringIntro * (0.40 + 0.56 * prog));

                        half hotLock = (half)smoothstep(0.72, 1.0, prog);
                        half accentPeak = max(_AccentColor.r, max(_AccentColor.g, _AccentColor.b));
                        half3 ringHot = _AccentColor.rgb * 1.24h + accentPeak * half3(0.11h, 0.11h, 0.11h);
                        half3 boundCol = lerp(_AccentColor.rgb * 1.05h, ringHot, 0.22h * hotLock);
                        half3 ringCol = lerp(_AccentColor.rgb * 1.12h, ringHot, 0.40h * hotLock);

                        rgbOut = lerp(rgbOut, _PrimaryColor.rgb * 0.32h, boundBackdrop * (1.0h - mudMask));
                        rgbOut = lerp(rgbOut, boundCol, saturate(boundCore * 0.98h + boundHalo));
                        rgbOut = lerp(rgbOut, ringCol, saturate(mainRing * 0.98h + ringAura + lockRing * 0.84h));
                        alphaOut = saturate(alphaOut + boundBackdrop * 0.45h + boundCore * 0.95h + boundHalo * 0.42h + mainRing * 0.90h + lockRing * 0.62h);
                    }
                    else if (mode == 7)
                    {
                        // R Cast opening ritual pool: inward-converging arcane crimson summoning ring (subtle, ominous).
                        float inwardR = lerp(0.84, 0.22, prog);
                        half castRing = (half)(exp(-pow((r - inwardR) * 76.0, 2.0)) * smoothstep(0.0, 0.15, prog) * 0.72);
                        rgbOut = lerp(rgbOut, _AccentColor.rgb * 1.05h, castRing);
                        alphaOut = saturate(alphaOut + castRing * 0.55h);
                    }
                    else
                    {
                        // Mode 0 (R Summon Portal): sleek crimson ritual shock filament right at portal tear (0..0.24).
                        float tearT = saturate(prog / 0.22);
                        float tearFade = (1.0 - smoothstep(0.06, 0.24, prog)) * step(0.001, prog) * step(prog, 0.26);
                        float tearR = lerp(0.22, 0.88, pow(tearT, 0.62));
                        half tearRing = (half)(exp(-pow((rRaw - tearR) * 95.0, 2.0)) * tearFade * 0.58);
                        rgbOut = lerp(rgbOut, _AccentColor.rgb * 1.10h, tearRing);
                        alphaOut = saturate(alphaOut + tearRing * 0.48h);
                    }

                    alphaOut *= _Alpha * input.color.a;
                }
                else if (mode == 1)
                {
                    // Heaven's Feel sinuous shadow whip / framing ribbon: 90% pitch-black liquid ink + razor crimson edge.
                    float u = input.uv.x;
                    float v = input.uv.y;
                    float edgeDist = abs(u * 2.0 - 1.0);
                    float taper = lerp(0.95, 0.08, pow(saturate(v), 1.20));
                    float wave = Fbm2(float2(v * 5.0 - t * 2.4 + _Seed, u * 2.2 + _Seed));
                    float normEdge = edgeDist / max(0.05, taper);

                    half body = 1.0h - (half)smoothstep(0.76, 0.98, normEdge + (wave - 0.5) * 0.14);
                    half rim = (half)smoothstep(0.76, 0.95, normEdge) * body;
                    half fadeEnds = (half)(smoothstep(0.0, 0.09, v) * (1.0 - smoothstep(0.74, 1.0, v)));

                    rgbOut = _PrimaryColor.rgb * (0.35h + 0.35h * (half)wave);
                    rgbOut = lerp(rgbOut, _AccentColor.rgb * 0.98h, rim * 0.92h);
                    alphaOut = body * fadeEnds * _PrimaryColor.a * _Alpha * input.color.a;
                }
                else if (mode == 2)
                {
                    // Rising Heaven's Feel pitch-black ink curls with steady glowing crimson core embers (zero strobing).
                    float2 d = input.uv * 2.0 - 1.0;
                    // Taper upward like a licking ink flame-tongue.
                    float v = input.uv.y;
                    float sway = sin(v * 5.2 + _Seed * 2.1 - t * 2.4) * 0.22 * v;
                    float widthScale = lerp(1.55, 2.85, v);
                    float2 q = float2((d.x - sway) * widthScale, d.y);
                    float r = length(q);

                    float n1 = Fbm2(float2(input.uv.x * 3.6 + _Seed, input.uv.y * 5.4 - t * 1.45));
                    float torn = r + (n1 - 0.5) * 0.44;
                    half ink = (1.0h - (half)smoothstep(0.32, 0.78, torn)) * input.color.a;
                    // Sleek 88% pitch-black ink curl with delicate thin crimson edge & pinpoint ember (no fat red blotches).
                    half edgeRim = (half)smoothstep(0.50, 0.76, torn) * ink * (half)(1.0 - v * 0.60);
                    float emberD = length(float2((d.x - sway * 0.6) * 1.35, (v - 0.30) * 1.8));
                    half ember = (half)exp(-emberD * emberD * 78.0) * input.color.a * (0.78h + 0.22h * (half)sin(t * 2.2 + _Seed));

                    half3 inkRgb = _PrimaryColor.rgb * (0.30h + 0.32h * (half)n1);
                    rgbOut = lerp(inkRgb, _AccentColor.rgb * 0.95h, saturate(edgeRim * 0.52h + ember * 0.72h));
                    alphaOut = saturate(ink * 0.94h + ember * 0.45h) * _Alpha;
                }
                else if (mode == 3)
                {
                    // FUC Shadow Giant slam crater (jimen + numa):
                    // Instant full 1.0 radius on impact (zero shrink/re-expand blink!), organic shattered abyssal fissures
                    // (no symmetric pinwheel spokes or salmon center dot), and fierce deep blood-scarlet shockwave.
                    float r = input.uv.x;
                    float ang = input.uv.y * 6.2831853;
                    float2 dir = float2(cos(ang), sin(ang));
                    float2 p = dir * r;
                    float prog = saturate(_Progress);

                    float retract = lerp(1.0, 0.62, pow(smoothstep(0.62, 1.0, prog), 1.35));
                    float rEff = r / max(0.10, retract);

                    float n1 = Fbm2(p * 3.2 + float2(_Seed, -_Seed * 0.7) + prog * 0.20);
                    float n2 = Fbm2(p * 7.6 + float2(n1 * 2.1, -n1 * 1.8) - prog * 0.24);
                    float lobes = sin(ang * 5.0 + _Seed * 1.9) * 0.036 + cos(ang * 9.0 - _Seed * 2.7) * 0.022
                        + (n1 - 0.5) * 0.14 + (n2 - 0.5) * 0.06;
                    float radial = rEff + lobes;

                    // Truly opaque abyssal pitch-black chasm core.
                    half mudMask = 1.0h - (half)smoothstep(0.84, 0.96, radial);

                    // Organic shattered earth fractures: strongly domain-warped irregular branches + per-sector varied reach
                    // emanating from a dark crushed fist pit (r > 0.11) — zero pinwheel symmetry!
                    float angWarp = (n1 - 0.5) * 0.78 + (n2 - 0.5) * 0.34;
                    float jaggedA = ang + angWarp + sin(rEff * 9.0 + _Seed) * 0.16;
                    float crackNoise1 = 1.0 - abs(sin(jaggedA * 3.5 + _Seed * 1.3));
                    float crackNoise2 = 1.0 - abs(sin((ang - angWarp * 1.25) * 6.5 - _Seed * 2.4 + n1 * 1.8));
                    float sectorReach = lerp(0.54, 0.92, Noise2(dir * 2.4 + _Seed * 1.1));
                    float reachMask = smoothstep(sectorReach, 0.20, radial) * smoothstep(0.06, 0.16, rEff);
                    half crack1 = (half)pow(saturate(crackNoise1), 36.0) * (half)reachMask;
                    half crack2 = (half)pow(saturate(crackNoise2), 46.0) * (half)reachMask * 0.65h;
                    // Secondary broken fissure arc around the crushed fist pit (~r = 0.24..0.34).
                    half pitCrack = (half)(exp(-pow((rEff + (n2 - 0.5) * 0.10 - 0.24) * 44.0, 2.0)) * smoothstep(0.32, 0.78, n1)) * 0.70h;
                    half crackCool = 1.0h - (half)smoothstep(0.55, 0.95, prog) * 0.52h;
                    half cracks = saturate(crack1 * 1.25h + crack2 + pitCrack) * crackCool;

                    // Razor-thin broken chasm rim (never fat neon sausage).
                    float rimBreak = smoothstep(0.26, 0.76, n1 * 0.7 + n2 * 0.5);
                    half outerRim = (half)(exp(-pow((radial - 0.90) * 105.0, 2.0)) * (0.28 + 0.72 * rimBreak));

                    // Snappy fierce deep blood-scarlet shockwave front (0.00..0.22 s -> prog 0..0.095; ZERO salmon pink!).
                    float flashT = saturate(prog / 0.095);
                    float flashFade = 1.0 - smoothstep(0.032, 0.098, prog);
                    float shockR = lerp(0.16, 0.96, pow(flashT, 0.55));
                    half shockRing = (half)(exp(-pow((r - shockR) * 62.0, 2.0)) * flashFade);
                    half shockWake = (half)(exp(-pow((r - shockR * 0.93) * 34.0, 2.0)) * flashFade * 0.24);
                    half impactHeat = (half)(1.0 - smoothstep(0.018, 0.10, prog));

                    // Deep dark crushed pit right under the Giant's fist (gives dramatic contrast against radial fissures).
                    half fistPit = 1.0h - (half)smoothstep(0.05, 0.20, rEff);
                    half3 obsidian = _PrimaryColor.rgb * lerp(0.38h + 0.35h * (half)n1, 0.18h, fistPit);
                    half accentPeak = max(_AccentColor.r, max(_AccentColor.g, _AccentColor.b));
                    half3 impactHot = _AccentColor.rgb * 1.24h + accentPeak * half3(0.10h, 0.10h, 0.10h);
                    half3 fieryAccent = lerp(_AccentColor.rgb * 1.10h, impactHot, 0.45h * impactHeat);
                    half accentMask = saturate(cracks + outerRim * 0.85h + shockRing * 0.98h + shockWake);
                    rgbOut = lerp(obsidian, fieryAccent, accentMask);
                    rgbOut += _AccentColor.rgb * (shockRing * 0.45h);

                    alphaOut = saturate(mudMask * _PrimaryColor.a + outerRim * 0.65h + shockRing * 0.88h)
                        * _Alpha * input.color.a;
                }
                else if (mode == 8)
                {
                    // Mode 8: Angra Mainyu Black-Hole Curse Orb — dense pitch-black void singularity + textured jagged crimson corona & ink flames!
                    float2 d = input.uv * 2.0 - 1.0;
                    float r = length(d);
                    float ang = atan2(d.y, d.x);
                    float2 polUv = float2(ang * 0.31831 + t * 0.48 + _Seed * 0.17, r * 1.15 - t * 0.65);
                    float nTex = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, polUv).r;
                    float smoke = 1.0 - SAMPLE_TEXTURE2D(_SmokeTex, sampler_SmokeTex, d * 0.95 + float2(0.5 + t * 0.35, 0.5 - t * 0.28) + _Seed * 0.21).r;
                    float distortR = r + (nTex - 0.5) * 0.18 + (smoke - 0.5) * 0.12;

                    // Unmistakable opaque pitch-black core flanked by razor-bright fiery scarlet eclipse ring
                    half voidCore = 1.0h - (half)smoothstep(0.32, 0.44, distortR);
                    half coronaTight = (half)exp(-pow((distortR - 0.47) * 14.5, 2.0)) * (half)(0.72 + 0.58 * nTex);
                    half outerFlame = (half)(exp(-pow((distortR - 0.64) * 5.8, 2.0)) * (0.38 + 0.72 * smoke));
                    half outerInk = (1.0h - (half)smoothstep(0.52, 0.94, distortR)) * (half)smoothstep(0.32, 0.78, smoke);

                    half3 voidCol = half3(0.004h, 0.001h, 0.003h);
                    half3 fireCol = lerp(_AccentColor.rgb * 1.20h, half3(2.85h, 0.28h, 0.12h), saturate(coronaTight * 0.55h));
                    half flameMask = saturate(coronaTight * 1.25h + outerFlame * 0.78h) * (1.0h - voidCore * 0.92h);
                    rgbOut = lerp(voidCol, fireCol, flameMask);
                    alphaOut = saturate(voidCore * 0.99h + coronaTight * 0.98h + outerFlame * 0.72h + outerInk * 0.55h) * _Alpha * input.color.a;
                }
                else if (mode == 9)
                {
                    // Mode 9: Ethereal Textured Abyssal Eclipse Corona (zero flat neon pancake!)
                    float2 d = input.uv * 2.0 - 1.0;
                    float r = length(d);
                    float ang = atan2(d.y, d.x);
                    float2 polUv = float2(ang * 0.47746 + t * 0.14 + _Seed * 0.11, r * 1.6 - t * 0.22);
                    float s1 = 1.0 - SAMPLE_TEXTURE2D(_SmokeTex, sampler_SmokeTex, polUv).r;
                    float n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, polUv * 1.7 + float2(-t * 0.10, t * 0.15)).r;
                    float swirl = saturate(s1 * 0.62 + n1 * 0.48);
                    float radial = r + (swirl - 0.5) * 0.14;

                    half voidHole = 1.0h - (half)smoothstep(0.24, 0.35, radial);
                    half thinRim = (half)exp(-pow((radial - 0.37) * 20.0, 2.0)) * (half)(0.55 + 0.65 * swirl);
                    half wisps = (half)(smoothstep(0.30, 0.46, radial) * (1.0 - smoothstep(0.52, 0.92, radial))) * (half)pow(swirl, 1.9);

                    half3 voidRgb = half3(0.003h, 0.001h, 0.003h);
                    half3 crimsonRgb = _AccentColor.rgb * (0.85h + 0.20h * (half)sin(t * 2.2 + _Seed));
                    rgbOut = lerp(voidRgb, crimsonRgb, saturate(thinRim * 1.15h + wisps * 0.55h) * (1.0h - voidHole * 0.95h));
                    alphaOut = saturate(voidHole * 0.92h + thinRim * 0.90h + wisps * 0.58h) * _Alpha * input.color.a;
                }
                else
                {
                    // Mode 5: Razor-sharp high-velocity liquid-ink splash needles (kills fat sunflower-seed look!).
                    float u = input.uv.x;
                    float v = input.uv.y;
                    float x = abs(u * 2.0 - 1.0);
                    float prog = saturate(_Progress);
                    float n = Noise2(float2(u * 3.0 + _Seed, v * 7.5 - prog * 4.5));

                    // Sharp spear/teardrop silhouette: razor-narrow tail (v=0), sleek lance head (v=0.72), needle point (v=1).
                    float spear = pow(saturate(v), 0.65) * (1.0 - pow(saturate((v - 0.68) / 0.32), 1.4));
                    float edge = spear * 0.86 + (n - 0.5) * 0.14 * spear;
                    half body = 1.0h - (half)smoothstep(edge - 0.05, edge + 0.02, x);
                    // Crisp crimson leading highlight only near the sharp spear tip (zero fat border all around).
                    half tipRim = (half)smoothstep(edge - 0.14, edge - 0.01, x) * (half)smoothstep(0.45, 0.92, v) * body;
                    half endFade = (half)(smoothstep(0.0, 0.10, v) * (1.0 - smoothstep(0.92, 1.0, v)));

                    rgbOut = _PrimaryColor.rgb * (0.32h + 0.35h * (half)n);
                    rgbOut = lerp(rgbOut, _AccentColor.rgb * 1.15h, saturate(tipRim * 0.95h));
                    alphaOut = body * endFade * _PrimaryColor.a * _Alpha * input.color.a;
                }

                clip(alphaOut - 0.01h);
                float fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
                rgbOut = MixFog(rgbOut, fogCoord);
                return half4(rgbOut, saturate(alphaOut));
            }
            ENDHLSL
        }
    }
}
