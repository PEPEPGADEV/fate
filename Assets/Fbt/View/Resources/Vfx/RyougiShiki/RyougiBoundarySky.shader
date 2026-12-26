Shader "Fbt/RyougiBoundarySky"
{
    Properties
    {
        // _SkyParams = (Time, Charge01, RealmAlpha, FlashAmount)
        _SkyParams ("Time, Charge01, RealmAlpha, FlashAmount", Vector) = (0, 0, 1, 0)
        // _SlashParams = (SlashIntensity, SlashSweep01, RiftOpen01, SkyFracture01)
        _SlashParams ("SlashIntensity, SlashSweep01, RiftOpen01, SkyFracture01", Vector) = (0, 0, 0, 0)
        // _RootDir = normalized view direction toward Void Shiki & minimal threshold eclipse
        _RootDir ("Root Direction XYZ, Radius", Vector) = (0, -0.10, 0.99, 0.30)
        _InkColor ("Sumi Ink Black", Color) = (0.045, 0.052, 0.072, 1.0)
        _MistColor ("Silver Ash Veil", Color) = (0.50, 0.55, 0.63, 1.0)
        _CrimsonColor ("Arterial Line of Death", Color) = (0.86, 0.09, 0.13, 1.0)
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
                float4 _RootDir;
                float4 _InkColor;
                float4 _MistColor;
                float4 _CrimsonColor;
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

            float3 Hash33(float3 p3)
            {
                p3 = frac(p3 * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yxz + 33.33);
                return frac((p3.xxy + p3.yxx) * p3.zyx);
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

            // Quiet drifting soul-light motes rising slowly into white oblivion
            float3 WhiteVoidMotes(float3 dir, float scale, float density, float t)
            {
                float3 p = dir * scale;
                float3 id = floor(p);
                float3 f = frac(p) - 0.5;
                float3 rnd = Hash33(id);
                float present = step(1.0 - density, rnd.z);
                float3 dVec = f - (rnd - 0.5) * 0.62;
                float d = length(dVec);
                float core = exp2(-d * d * 240.0);
                float twinkle = 0.55 + 0.45 * sin(t * (1.0 + rnd.x * 2.2) + rnd.y * 42.0);
                return float3(1.18, 1.20, 1.24) * core * present * twinkle * 0.35;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float3 dir = normalize(IN.localDir);
                float t = _SkyParams.x;
                float charge = saturate(_SkyParams.y);
                float realmAlpha = saturate(_SkyParams.z);
                float flash = saturate(_SkyParams.w);

                float slashInt = saturate(_SlashParams.x);
                float slashSweep = saturate(_SlashParams.y);
                float riftOpen = saturate(_SlashParams.z);
                float skyFracture = saturate(_SlashParams.w);

                // 1. Stark High-Key White Expanse ("The Final Boundary / End of Life"):
                // Boundless luminous alabaster-white mist merging seamlessly where sky meets horizon.
                // As charge approaches 1.0, the pale world hushes and bleaches even cleaner toward absolute stillness.
                float elev = dir.y;
                float3 coolSilverSky = lerp(float3(0.76, 0.80, 0.86), float3(0.84, 0.87, 0.91), charge * 0.60);
                float3 pureHorizonWhite = lerp(float3(0.93, 0.94, 0.96), float3(0.98, 0.985, 0.995), charge * 0.65);
                float3 lowerMistWhite = lerp(float3(0.86, 0.89, 0.93), float3(0.92, 0.94, 0.96), charge * 0.50);

                // Horizon band centers right around Void Shiki's viewing elevation (-0.11 at 34 deg MOBA pitch)
                float horizonBand = exp(-pow((elev + 0.11) / 0.22, 2.0));
                float3 col = lerp(lowerMistWhite, coolSilverSky, smoothstep(-0.36, 0.16, elev));
                col = lerp(col, pureHorizonWhite, horizonBand * 0.82);

                // Slow drifting whisper-thin silver-ash cloud veils (like snow-mist fading into pure white)
                float2 cloudUv = float2(atan2(dir.x, dir.z) * 1.75, elev * 4.2);
                float c1 = Fbm2(cloudUv * 1.10 + float2(t * 0.014, -t * 0.005));
                float c2 = Fbm2(cloudUv * 2.25 - float2(t * 0.010, t * 0.006));
                float mistWave = smoothstep(0.32, 0.82, c1 * 0.65 + c2 * 0.35);
                float mistMask = exp(-pow((elev + 0.10) / 0.28, 2.0));
                // Subtle cool-ash shadow streaks inside the white mist so depth reads clearly without ever looking dark/dirty
                col = lerp(col, float3(0.72, 0.76, 0.83), (1.0 - mistWave) * mistMask * 0.26);
                col += float3(0.08, 0.09, 0.10) * mistWave * mistMask;

                col += WhiteVoidMotes(dir, 52.0, 0.09, t) * smoothstep(-0.35, -0.02, elev);

                // 2. Minimal Final-Boundary Eclipse Halo directly behind Void Shiki
                // (NO ornate flowers/wheels/yellow sunbursts — just a haunting pale ink-wash veil so her white kimono
                //  glows like an apparition on the last threshold of existence!)
                float3 rootFwd = normalize(_RootDir.xyz);
                float3 rootRight = normalize(cross(float3(0.0, 1.0, 0.0), rootFwd));
                float3 rootUp = cross(rootFwd, rootRight);
                float align = dot(dir, rootFwd);
                float2 lp = float2(dot(dir, rootRight), dot(dir, rootUp)) / max(0.10, _RootDir.w);

                if (align > 0.10)
                {
                    float r = length(lp);
                    float ang = atan2(lp.y, lp.x);
                    float slowDrift = t * 0.04;
                    float fwR = max(fwidth(r), 0.004);

                    // Soft misty silver-ash eclipse veil centered right behind Void Shiki's head & eyes so her ivory kimono,
                    // dark hair, and icy blue Mystic Eyes command the entire upper horizon!
                    float eyeAwaken = smoothstep(0.26, 0.46, charge) * (1.0 - smoothstep(0.76, 0.96, charge) * 0.45);
                    float eclipseVeil = exp(-r * r * 1.35) * (0.44 + 0.14 * charge);
                    float3 veilCol = lerp(float3(0.58, 0.62, 0.70), float3(0.46, 0.52, 0.62), charge * 0.45);
                    col = lerp(col, veilCol, eclipseVeil);

                    // Subtle backlit breath behind her silhouette — whispers icy Mystic-Eye cyan during Act II gaze-lock!
                    float innerBreath = exp(-pow((r - 0.62) / (0.060 + fwR), 2.0)) * (0.46 + 0.30 * charge);
                    float3 breathCol = lerp(float3(1.06, 1.07, 1.10), float3(0.86, 1.04, 1.12), eyeAwaken * 0.62);
                    col = lerp(col, breathCol, innerBreath * 0.68);

                    // ONE whisper-thin minimal threshold circle framing her gaze (quiet, haunting, sparse — zero bullseye!)
                    float fineRing = exp(-pow((r - 0.96) / (0.0065 + fwR * 0.7), 2.0));
                    float arcBreath = 0.38 + 0.62 * smoothstep(-0.20, 0.55, sin(ang + slowDrift + 0.85));
                    float3 ringCol = lerp(_InkColor.rgb, float3(0.08, 0.42, 0.64), eyeAwaken * 0.58);
                    col = lerp(col, ringCol, fineRing * arcBreath * (0.24 + 0.20 * charge));

                    // Delicate Mystic-Eye awakening resonance wave radiating once across the white stillness in Act II (charge 0.32..0.56)
                    float eyeWaveAge = saturate((charge - 0.32) / 0.24);
                    if (eyeWaveAge > 0.001 && eyeWaveAge < 0.999)
                    {
                        float eyeWaveR = 0.35 + eyeWaveAge * 1.95;
                        float eyeWaveMask = sin(eyeWaveAge * 3.14159265) * exp(-pow((r - eyeWaveR) / (0.016 + fwR), 2.0));
                        col = lerp(col, float3(0.14, 0.62, 0.86), eyeWaveMask * 0.42);
                    }

                    // Climax quiet shockwave ring expanding across the white emptiness
                    if (skyFracture > 0.01)
                    {
                        float waveR = 0.65 + slashSweep * 2.45;
                        float waveDark = exp(-pow((r - waveR) / (0.018 + fwR), 2.0)) * (1.0 - smoothstep(1.8, 2.9, waveR));
                        float waveWhite = exp(-pow((r - waveR * 0.88) / (0.045 + fwR), 2.0)) * (1.0 - smoothstep(1.6, 2.8, waveR));
                        col = lerp(col, _InkColor.rgb, waveDark * skyFracture * 0.32);
                        col = lerp(col, float3(1.15, 1.16, 1.18), waveWhite * skyFracture * 0.50);
                    }

                    // 3. Climax Stark Sky Sever — single unified obsidian-ink tear with soft crimson bleed (zero double-rail!)
                    // Sweeps UPPER-RIGHT -> LOWER-LEFT synced 1-to-1 with Void Shiki's katana!
                    if (slashInt > 0.002 || riftOpen > 0.002)
                    {
                        float2 cutAxis = normalize(float2(-0.92, -0.39));
                        float2 cutNorm = float2(-cutAxis.y, cutAxis.x);
                        float along = dot(lp, cutAxis);
                        float perp = dot(lp, cutNorm);
                        float jag = (Fbm2(float2(along * 4.0, 2.3)) - 0.5) * 0.006;
                        float dCut = abs(perp + jag);

                        float sweepReach = lerp(-2.2, 2.8, slashSweep);
                        float sweepMask = (1.0 - smoothstep(sweepReach - 0.25, sweepReach + 0.12, along))
                                        * smoothstep(-2.6, -1.7, along);

                        float taper = 1.0 - smoothstep(1.2, 2.45, abs(along));
                        float seamW = lerp(0.004, 0.016, riftOpen) * taper;
                        float inkCore = (1.0 - smoothstep(seamW * 0.25, seamW, dCut)) * max(slashInt * 0.85, riftOpen) * sweepMask;
                        float crimBleed = exp(-dCut * 38.0) * taper * sweepMask * max(slashInt * 0.90, riftOpen * 0.58);
                        float whiteFlashCore = exp(-dCut * dCut * 6200.0) * taper * sweepMask * slashInt;

                        col = lerp(col, _CrimsonColor.rgb * 1.05, crimBleed * 0.65);
                        col = lerp(col, _InkColor.rgb, inkCore * 0.95);
                        col += float3(1.85, 1.88, 1.95) * whiteFlashCore * 1.15;
                    }
                }

                // Blinding pure-white stillness pulse at the exact millisecond her blade cuts through center
                col = lerp(col, float3(1.18, 1.19, 1.22), flash * 0.72);

                return half4(col, realmAlpha);
            }
            ENDHLSL
        }
    }
}
