Shader "Fbt/OkadaDashVfx"
{
    Properties
    {
        _BrushTex ("Sumi-E Brush & Noise (R=Streaks, G=FBM, B=Splatter)", 2D) = "white" {}
        [HDR] _CoreColor ("Core Color", Color) = (3.1, 2.2, 1.5, 1)
        [HDR] _MidColor ("Mid Color", Color) = (2.0, 0.16, 0.09, 1)
        [HDR] _EdgeColor ("Outer Color", Color) = (0.85, 0.03, 0.07, 1)
        _InkColor ("Ink Color", Color) = (0.018, 0.005, 0.012, 0.96)
        _Progress ("Progress (0..1)", Range(0.0, 1.0)) = 0.25
        _Phase ("Time Phase", Float) = 0.0
        _Intensity ("Intensity", Range(0.0, 6.0)) = 1.0
        _Mode ("Mode (0=DashCone,1=ParryStar,2=ShockRing,3=BloodSigil,4=GuardRing,5=BloodSpire,6=DashFin,7=InkSmoke,8=GroundXCrack,9=SpaceTear)", Float) = 0.0
        _PassMode ("Pass Mode (0=Additive HDR, 1=Ink Backing)", Float) = 0.0
        _SrcBlend ("Src Blend", Float) = 5
        _DstBlend ("Dst Blend", Float) = 1
        _ZTest ("ZTest", Float) = 4
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+62" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "OkadaDashVfx"
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            ZTest [_ZTest]
            Offset -2, -2
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BrushTex);
            SAMPLER(sampler_BrushTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _BrushTex_ST;
                float4 _CoreColor;
                float4 _MidColor;
                float4 _EdgeColor;
                float4 _InkColor;
                float _Progress;
                float _Phase;
                float _Intensity;
                float _Mode;
                float _PassMode;
                float _SrcBlend;
                float _DstBlend;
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
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 OutputStyled(float mask, float heat, float fade, float3 vertCol)
            {
                float m = saturate(mask);
                if (_PassMode > 0.5)
                {
                    float a = m * _InkColor.a * fade * 0.78;
                    float3 c = lerp(_InkColor.rgb, _EdgeColor.rgb * 0.28, saturate(heat * 0.35));
                    return half4(c, a);
                }
                float3 c = lerp(_EdgeColor.rgb, _MidColor.rgb, smoothstep(0.14, 0.62, heat));
                c = lerp(c, _CoreColor.rgb, smoothstep(0.66, 0.95, heat));
                float a = m * fade * 0.85;
                return half4(c * _Intensity * vertCol, a);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;
                float p = saturate(_Progress);
                float2 centered = uv * 2.0 - 1.0;
                float r = length(centered);
                float ang = atan2(centered.y, centered.x);

                // Mode 0: High-Velocity Anime Sonic Dash Cone
                if (_Mode < 0.5)
                {
                    float twist = uv.x + uv.y * 0.42;
                    float2 sUv1 = float2(uv.y * 0.95 - _Phase * 5.2, twist * 1.6);
                    float2 sUv2 = float2(uv.y * 1.85 - _Phase * 8.0, twist * 3.1 + 0.37);
                    float streak1 = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, sUv1).r;
                    float streak2 = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, sUv2).r;
                    float fbm = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, float2(uv.y * 1.6 - _Phase * 4.0, uv.x * 2.0)).g;

                    float noseFade = smoothstep(0.0, 0.12, uv.y);
                    float tailFade = smoothstep(1.0, 0.12, uv.y);

                    float machRim = smoothstep(0.015, 0.085, uv.y) * smoothstep(0.24, 0.085, uv.y) * (0.65 + 0.60 * streak1);
                    float spiralVeins = pow(max(0.0001, abs(cos((uv.x * 4.0 + uv.y * 1.35) * 3.14159265))), 7.0) * noseFade * tailFade;
                    float rawStream = streak1 * 0.65 + streak2 * 0.55;
                    float speedRibbons = smoothstep(0.22, 0.72, rawStream) * noseFade * tailFade;

                    float life = (1.0 - smoothstep(0.62, 1.0, p)) * IN.color.a;
                    if (_PassMode > 0.5)
                    {
                        float inkMask = saturate(speedRibbons * 0.95 + machRim * 0.90 + spiralVeins * 0.65);
                        return OutputStyled(inkMask, machRim * 0.5, life, IN.color.rgb);
                    }
                    float addMask = saturate(machRim * 1.15 + spiralVeins * (0.55 + 0.65 * streak1) + smoothstep(0.38, 0.84, rawStream) * noseFade * tailFade * 0.90);
                    float heat = saturate(machRim * 0.95 + spiralVeins * 0.68 + speedRibbons * 0.38 * (1.0 - uv.y * 0.5) * (0.5 + 0.5 * fbm));
                    return OutputStyled(addMask, heat, life, IN.color.rgb);
                }

                // Mode 1: Sekiro/Fate Ultra-Sharp 4-Point Blade-Clash Star + Diagonal Glint
                if (_Mode < 1.5)
                {
                    float rot = _Phase * 0.35;
                    float cs = cos(rot), sn = sin(rot);
                    float2 q = float2(centered.x * cs - centered.y * sn, centered.x * sn + centered.y * cs);
                    float spikeH = exp(-abs(q.y) * 44.0) * smoothstep(1.0, 0.0, abs(q.x));
                    float spikeV = exp(-abs(q.x) * 44.0) * smoothstep(1.0, 0.0, abs(q.y));
                    float2 d = float2(q.x + q.y, q.x - q.y) * 0.7071;
                    float diag = (exp(-abs(d.y) * 52.0) * smoothstep(0.74, 0.0, abs(d.x))
                                + exp(-abs(d.x) * 52.0) * smoothstep(0.74, 0.0, abs(d.y))) * 0.58;
                    float tightCore = exp(-r * r * 52.0);
                    float halo = exp(-r * r * 9.0) * 0.32;
                    float mask = saturate(spikeH + spikeV + diag + tightCore * 1.15 + halo) * smoothstep(1.0, 0.85, r);
                    float fade = (1.0 - smoothstep(0.28, 1.0, p)) * IN.color.a;
                    float heat = saturate(tightCore * 1.2 + (spikeH + spikeV) * 0.88 + halo * 0.45);
                    return OutputStyled(mask, heat, fade, IN.color.rgb);
                }

                // Mode 2: Tattered Sumi-E Ink Shockwave Ring
                if (_Mode < 2.5)
                {
                    float radialStreak = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, float2(r * 1.8 - p * 2.0, ang * 0.6366 + _Phase * 0.25)).r;
                    float fbm = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, float2(ang * 0.477, r * 2.2 - p * 1.5)).g;
                    float ringR = lerp(0.20, 0.92, pow(max(0.0001, p), 0.52));
                    float thickness = lerp(0.13, 0.036, p);
                    float dist = abs(r - ringR + (fbm - 0.5) * 0.09);
                    float ring = smoothstep(thickness, 0.0, dist) * (0.60 + 0.60 * radialStreak);
                    float burstRays = smoothstep(ringR, ringR - 0.36, r) * smoothstep(ringR - 0.40, ringR - 0.05, r)
                        * smoothstep(0.42, 0.84, radialStreak) * 0.72;
                    float mask = saturate(ring + burstRays) * smoothstep(1.0, 0.88, r);
                    float fade = (1.0 - smoothstep(0.46, 1.0, p)) * IN.color.a;
                    float heat = saturate(ring * 0.80 + burstRays * 0.46);
                    return OutputStyled(mask, heat, fade, IN.color.rgb);
                }

                // Mode 3: Floating Calligraphic X-Wound Blood Scar Sigil
                if (_Mode < 3.5)
                {
                    float pulse = 0.84 + 0.16 * sin(_Phase * 9.0);
                    float2 d = float2(centered.x + centered.y, centered.x - centered.y) * 0.7071;
                    float n = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, uv * 2.2 + float2(_Phase * 0.4, -_Phase * 0.3)).r;
                    float slash1 = smoothstep(0.11 + 0.04 * n, 0.012, abs(d.y)) * smoothstep(0.95, 0.14, abs(d.x));
                    float slash2 = smoothstep(0.105 + 0.04 * n, 0.012, abs(d.x)) * smoothstep(0.90, 0.14, abs(d.y));
                    float centerRing = smoothstep(0.052, 0.008, abs(r - 0.44)) * (0.50 + 0.50 * n) * 0.65;
                    float xCore = max(slash1, slash2);
                    float mask = saturate(xCore * 1.15 + centerRing) * smoothstep(1.0, 0.85, r);
                    float heat = saturate(xCore * (0.58 + 0.38 * pulse) + centerRing * 0.38);
                    return OutputStyled(mask, heat, IN.color.a * pulse, IN.color.rgb);
                }

                // Mode 4: Parry Guard Stance Calligraphy Ring
                if (_Mode < 4.5)
                {
                    float aRot = ang + _Phase * 2.8;
                    float aRev = ang - _Phase * 1.9;
                    float brush = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, float2(aRot * 0.477, r * 2.0)).r;
                    float outerRing = smoothstep(0.062, 0.010, abs(r - 0.86)) * (0.62 + 0.55 * brush);
                    float innerRing = smoothstep(0.038, 0.008, abs(r - 0.68)) * (0.5 + 0.5 * sin(aRev * 6.0));
                    float cardinals = pow(max(0.0001, abs(cos(aRot * 2.0))), 16.0) * smoothstep(0.60, 0.74, r) * smoothstep(0.96, 0.84, r);
                    float mask = saturate(outerRing + innerRing * 0.72 + cardinals * 1.15) * smoothstep(1.0, 0.92, r);
                    float heat = saturate(outerRing * 0.65 + cardinals * 0.98 + innerRing * 0.45);
                    return OutputStyled(mask, heat, IN.color.a, IN.color.rgb);
                }

                // Mode 5: Jagged Obsidian-Crimson Blood-Ink Blade Spire
                if (_Mode < 5.5)
                {
                    float2 spUv = float2(uv.y * 1.6 - _Phase * 3.8, uv.x * 2.4);
                    float spStreak = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, spUv).r;
                    float spFbm = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, float2(uv.y * 2.4 - _Phase * 2.2, uv.x * 3.0 + 0.2)).g;
                    float rise = smoothstep(0.0, 0.18, p);
                    float spireH = smoothstep(rise + 0.06, rise - 0.14, uv.y);
                    float baseEnv = smoothstep(0.0, 0.07, uv.y) * smoothstep(1.0, 0.08, uv.y);
                    float cut = smoothstep(0.28, 1.0, p) * 0.96;
                    float body = baseEnv * spireH * (0.55 + 0.72 * spStreak);
                    float eroded = smoothstep(cut - 0.14, cut + 0.16, body * (0.52 + 0.76 * spFbm)) * smoothstep(0.0, 0.06, body);
                    float spireFade = (1.0 - smoothstep(0.64, 1.0, p)) * IN.color.a;
                    float ridgeVein = pow(max(0.0001, abs(cos(uv.x * 9.424778))), 12.0);
                    if (_PassMode > 0.5)
                        return OutputStyled(eroded, 0.12 + ridgeVein * 0.20, spireFade, IN.color.rgb);
                    float addMask = saturate(eroded * (0.30 * spStreak + 0.92 * ridgeVein));
                    float spireHeat = saturate(0.18 + ridgeVein * 0.48 + spStreak * 0.20 * (1.0 - uv.y));
                    return OutputStyled(addMask, spireHeat, spireFade, IN.color.rgb);
                }

                // Mode 6: Sweeping Longitudinal Dash Speed-Fin Ribbons
                if (_Mode < 6.5)
                {
                    float2 finUv = float2(uv.x * 1.4 - _Phase * 6.5, uv.y * 2.2);
                    float finStreak = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, finUv).r;
                    float finFbm = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, float2(uv.x * 2.0 - _Phase * 4.2, uv.y * 2.0)).g;
                    float tipFade = smoothstep(0.0, 0.12, uv.x) * smoothstep(1.0, 0.15, uv.x);
                    float edgeProfile = smoothstep(0.0, 0.25, uv.y) * smoothstep(1.0, 0.78, uv.y);
                    float razorLine = smoothstep(0.14, 0.02, abs(uv.y - 0.76)) * smoothstep(0.0, 0.18, uv.x) * smoothstep(0.92, 0.25, uv.x);
                    float finFade = (1.0 - smoothstep(0.60, 1.0, p)) * IN.color.a;
                    if (_PassMode > 0.5)
                    {
                        float inkFin = saturate(edgeProfile * tipFade * (0.55 + 0.70 * finStreak) + razorLine * 0.85);
                        return OutputStyled(inkFin, 0.25, finFade, IN.color.rgb);
                    }
                    float addFin = saturate(edgeProfile * tipFade * smoothstep(0.26, 0.82, finStreak) * 0.80 + razorLine * 1.15);
                    float finHeat = saturate(razorLine * 0.95 + finStreak * 0.45 * (1.0 - uv.x * 0.6) * (0.5 + 0.5 * finFbm));
                    return OutputStyled(addFin, finHeat, finFade, IN.color.rgb);
                }

                // Mode 7: Smooth Dark Sumi-E Ink Mist (soft alpha-blended billowing ink + subtle crimson rim — never grainy additive fireball!)
                if (_Mode < 7.5)
                {
                    float rot = _Phase * 0.45;
                    float cs = cos(rot), sn = sin(rot);
                    float2 q = float2(centered.x * cs - centered.y * sn, centered.x * sn + centered.y * cs) * 0.5 + 0.5;
                    float f1 = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, q * 0.85 + float2(_Phase * 0.12, -_Phase * 0.10)).g;
                    float f2 = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, q * 1.45 - float2(_Phase * 0.16, _Phase * 0.14)).g;
                    float cloud = f1 * 0.68 + f2 * 0.32;
                    float radial = smoothstep(1.0, 0.12, r + (cloud - 0.5) * 0.38);
                    float softPuff = radial * smoothstep(p * 0.78 - 0.14, p * 0.78 + 0.32, radial * (0.55 + 0.65 * cloud));
                    float life = smoothstep(0.0, 0.14, p) * (1.0 - smoothstep(0.38, 1.0, p)) * IN.color.a;
                    if (_PassMode > 0.5)
                    {
                        // Smooth dark ink silhouette with subtle dried-blood tint
                        float a = saturate(softPuff * 0.58) * _InkColor.a * life;
                        float3 c = lerp(_InkColor.rgb, _EdgeColor.rgb * 0.24, saturate(cloud * 0.45));
                        return half4(c, a);
                    }
                    // Soft wispy mist highlight without hollow-ring artifact
                    float wisp = softPuff * smoothstep(0.96, 0.18, r) * (0.35 + 0.65 * cloud) * 0.18;
                    float3 glowCol = lerp(_EdgeColor.rgb, _MidColor.rgb, 0.35) * _Intensity * 0.38;
                    return half4(glowCol * IN.color.rgb, wisp * life);
                }

                // Mode 8: Scorched Ground X-Crack Crater Decal (persists & smolders after CrossCleaver Leap Slam / Blood Detonation!)
                if (_Mode < 8.5)
                {
                    float2 d = float2(centered.x + centered.y, centered.x - centered.y) * 0.7071;
                    float fbm = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, uv * 2.6 + float2(0.12, -0.08)).g;
                    float streak = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, float2(r * 2.4, ang * 0.955)).r;
                    float wobble = (fbm - 0.5) * 0.14;

                    float arm1 = smoothstep(0.115, 0.012, abs(d.y + wobble)) * smoothstep(0.95, 0.18, abs(d.x));
                    float arm2 = smoothstep(0.115, 0.012, abs(d.x - wobble)) * smoothstep(0.95, 0.18, abs(d.y));
                    float xCrack = max(arm1, arm2);
                    float craterRim = smoothstep(0.10, 0.01, abs(r - 0.72 + wobble * 0.7)) * smoothstep(0.25, 0.80, streak) * 0.75;
                    float innerCracks = smoothstep(0.54, 0.88, streak) * smoothstep(0.88, 0.12, r) * 0.62;
                    float scorch = smoothstep(0.92, 0.10, r) * (0.35 + 0.55 * fbm);

                    float pulse = 0.82 + 0.18 * sin(_Phase * 10.0);
                    float life = (1.0 - smoothstep(0.55, 1.0, p)) * IN.color.a;
                    if (_PassMode > 0.5)
                    {
                        float inkGround = saturate(xCrack * 1.15 + craterRim * 0.85 + innerCracks * 0.75 + scorch * 0.55);
                        return OutputStyled(inkGround, xCrack * 0.35, life, IN.color.rgb);
                    }
                    // Molten glowing X-fissure cooling down over time
                    float cool = 1.0 - smoothstep(0.15, 0.95, p);
                    float glowMask = saturate(xCrack * (0.75 + 0.45 * cool) + craterRim * 0.55 * cool + innerCracks * 0.45 * cool);
                    float heat = saturate(xCrack * (0.45 + 0.52 * cool * pulse) + craterRim * 0.35);
                    return OutputStyled(glowMask, heat, life, IN.color.rgb);
                }

                // Mode 9: Anime Space-Tear Blink Slash Line (connects ShadowAmbush origin to behind victim!)
                // uv.x = 0..1 along blink distance, uv.y = 0..1 across beam thickness
                float yDist = abs(uv.y * 2.0 - 1.0);
                float tearNoise = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, float2(uv.x * 2.8 - _Phase * 5.0, uv.y * 1.6)).r;
                float tearFbm = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, float2(uv.x * 3.5 + _Phase * 2.5, uv.y * 2.0)).g;
                float endTaper = smoothstep(0.0, 0.10, uv.x) * smoothstep(1.0, 0.88, uv.x);
                float widthT = lerp(0.92, 0.16, pow(max(0.0001, p), 0.65));
                float yWarp = abs((uv.y * 2.0 - 1.0) + (tearFbm - 0.5) * 0.32 * yDist);
                float lifeTear = (1.0 - smoothstep(0.45, 1.0, p)) * IN.color.a;

                if (_PassMode > 0.5)
                {
                    float inkBand = smoothstep(widthT, widthT * 0.18, yWarp) * (0.65 + 0.55 * tearNoise) * endTaper;
                    return OutputStyled(inkBand, 0.22, lifeTear, IN.color.rgb);
                }
                float coreNeedle = smoothstep(widthT * 0.28, 0.0, yWarp) * endTaper;
                float outerAura = smoothstep(widthT * 0.78, 0.0, yWarp) * (0.35 + 0.85 * tearNoise) * endTaper;
                float tearMask = saturate(coreNeedle * 1.25 + outerAura * 0.72);
                float tearHeat = saturate(coreNeedle * 1.15 + outerAura * 0.52);
                return OutputStyled(tearMask, tearHeat, lifeTear, IN.color.rgb);
            }
            ENDHLSL
        }
    }
}
