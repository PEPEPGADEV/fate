// Procedural multi-mode URP shadow VFX shader for Hei E ("Shadow Dash" & "Strike from Shadow"):
// Pass 0 renders deep obsidian alpha-blended shadow mass (sumi-ink cloak, ground vortex, crescent slash wake, ink wisps);
// Pass 1 renders surgical cold ice-cyan/white rim & razor cutting edges so dark shadows read crisply on night Fuyuki.
Shader "Fbt/HeiShadowFx"
{
    Properties
    {
        _ShapeTex ("Slash Shape", 2D) = "white" {}
        _NoiseTex ("Flow Noise", 2D) = "white" {}
        _ShadowColor ("Shadow Ink Color", Color) = (0.0012, 0.0018, 0.0040, 0.97)
        _MidColor ("Cold Indigo Tint", Color) = (0.005, 0.022, 0.055, 1)
        [HDR] _EdgeColor ("Cold Cyan Rim", Color) = (0.06, 0.95, 2.40, 1)
        [HDR] _CoreColor ("Razor Flash Core", Color) = (1.85, 3.30, 4.10, 1)
        _Intensity ("Intensity", Range(0.0, 2.0)) = 1.0
        _Progress ("Progress (0=Loop, >0=OneShot)", Range(0.0, 1.0)) = 0.0
        _Phase ("Phase", Float) = 0.0
        _Seed ("Seed", Float) = 0.0
        _Mode ("Mode (0=Body, 1=Ground, 2=Slash, 3=Wisp)", Float) = 0.0
        _Extrude ("Body Extrude", Float) = 0.012
        _NoiseAmp ("Body Tendril Amp", Float) = 0.020
        _RimPower ("Rim Power", Float) = 2.15
        _OuterCull ("Outer Cull (1=Front, 0=Off)", Float) = 0.0
        _InnerCull ("Inner Cull (2=Back, 0=Off)", Float) = 0.0
        _HeroOrigin ("Hero Origin WS", Vector) = (0, 0, 0, 0)
        _HeroRight ("Hero Right WS", Vector) = (1, 0, 0, 0)
        _HeroForward ("Hero Forward WS", Vector) = (0, 0, 1, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+48" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_ShapeTex); SAMPLER(sampler_ShapeTex);
        TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
        TEXTURE2D(_FbtFowTex); SAMPLER(sampler_FbtFowTex);
        float4 _FbtFowBounds;
        float4 _FbtFowTexelSize;
        float _FbtFowEnabled;

        float SampleShadowFogVis(float3 positionWS)
        {
            if (_FbtFowEnabled < 0.5) return 1.0;
            float2 fowUV = saturate((positionWS.xz * 100.0 - _FbtFowBounds.xy) * _FbtFowBounds.zw);
            float2 d = _FbtFowTexelSize.xy * 0.85;
            float vis = SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, fowUV, 0).r * 4.0
                + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2( d.x,  d.y)), 0).r
                + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2(-d.x,  d.y)), 0).r
                + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2( d.x, -d.y)), 0).r
                + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2(-d.x, -d.y)), 0).r;
            return smoothstep(0.08, 0.92, vis * 0.125);
        }

        CBUFFER_START(UnityPerMaterial)
            float4 _ShapeTex_ST;
            float4 _NoiseTex_ST;
            float4 _ShadowColor;
            float4 _MidColor;
            float4 _EdgeColor;
            float4 _CoreColor;
            float _Intensity;
            float _Progress;
            float _Phase;
            float _Seed;
            float _Mode;
            float _Extrude;
            float _NoiseAmp;
            float _RimPower;
            float _OuterCull;
            float _InnerCull;
            float4 _HeroOrigin;
            float4 _HeroRight;
            float4 _HeroForward;
        CBUFFER_END

        float4 Hash4(float4 n)
        {
            n = frac(n * 0.1031);
            n *= n + 33.33;
            return frac(n * (n + n));
        }

        float Noise3D(float3 x)
        {
            float3 i = floor(x);
            float3 f = frac(x);
            f = f * f * (3.0 - 2.0 * f);
            float n = dot(i, float3(1.0, 57.0, 113.0)) + 19.19;
            float4 a = Hash4(n + float4(0.0, 1.0, 57.0, 58.0));
            float4 b = Hash4(n + float4(113.0, 114.0, 170.0, 171.0));
            float4 c = lerp(a, b, f.z);
            float2 d = lerp(c.xz, c.yw, f.x);
            return lerp(d.x, d.y, f.y);
        }

        float Fbm3D(float3 p)
        {
            return 0.64 * Noise3D(p) + 0.36 * Noise3D(p * 2.17 + float3(3.1, 1.7, 5.3));
        }

        float RidgedFbm3D(float3 p)
        {
            float n1 = 1.0 - abs(Noise3D(p) * 2.0 - 1.0);
            float n2 = 1.0 - abs(Noise3D(p * 2.13 + float3(3.7, 1.9, 5.1)) * 2.0 - 1.0);
            return n1 * n1 * 0.65 + n2 * n2 * 0.35;
        }

        float3 WorldToHeroLocal(float3 posWS)
        {
            float3 rel = posWS - _HeroOrigin.xyz;
            return float3(dot(rel, _HeroRight.xyz), rel.y, dot(rel, _HeroForward.xyz));
        }

        float3 HeroRadialOutWS(float3 heroPos, float3 fallbackNrmWS)
        {
            float3 radLocal = float3(heroPos.x, (heroPos.y - 0.96) * 0.16, heroPos.z);
            float lenSq = dot(radLocal, radLocal);
            if (lenSq < 1e-5) return fallbackNrmWS;
            radLocal *= rsqrt(lenSq);
            return normalize(_HeroRight.xyz * radLocal.x + float3(0.0, radLocal.y, 0.0) + _HeroForward.xyz * radLocal.z);
        }

        // Shared slash geometry mask using hand-painted jagged anime brush texture + directional streak erosion
        // (returns x = eroded ink body, y = razor leading edge, z = streak flow, w = lifeFade).
        float4 EvalShadowSlash(float2 uv)
        {
            float u = uv.x;
            float v = uv.y;
            float p = saturate(_Progress);

            // Fast whip sweep of blade tip (0..0.14), then jagged ink-brush tail erodes forward.
            float headPos = saturate(p * 6.8 + 0.16);
            float tailPos = smoothstep(0.05, 0.94, p) * 0.95;
            float arcHead = 1.0 - smoothstep(headPos - 0.08, headPos + 0.015, u);
            float arcTail = smoothstep(tailPos - 0.16, tailPos + 0.10, u);
            float arcMask = arcHead * arcTail;

            float endFeather = smoothstep(0.0, 0.18, u) * smoothstep(1.0, 0.86, u);

            // Sample directional streak noise along arc (uv.x) so slash has crisp speed-lines, never a smooth gradient.
            float2 nUv = float2(u * 2.6 - _Phase * 2.2 + _Seed * 0.37, v * 1.45 + _Seed * 0.19);
            float flow = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nUv).r;
            float2 sUv = float2(saturate(1.0 - u), saturate(v + (flow - 0.5) * 0.16));
            half3 sCol = SAMPLE_TEXTURE2D(_ShapeTex, sampler_ShapeTex, sUv).rgb;
            float shape = max(sCol.r, max(sCol.g, sCol.b));

            // Razor-thin outer cutting rim strictly at top 12% of blade width.
            float razorBand = smoothstep(0.84, 0.96, v) * smoothstep(1.0, 0.95, v)
                * smoothstep(0.08, 0.45, u) * smoothstep(1.0, 0.90, u);

            float radialEnv = smoothstep(0.04, 0.24, v) * smoothstep(1.0, 0.90, v);
            float bodyMask = saturate(shape * radialEnv * endFeather * (0.68 + 0.62 * flow) + razorBand * 0.85) * arcMask;

            float cut = smoothstep(0.16, 1.0, p) * 0.96;
            float noiseMod = lerp(0.38 + 0.95 * flow, 1.0, razorBand * 0.60);
            float eroded = smoothstep(cut - 0.14, cut + 0.16, bodyMask * noiseMod) * smoothstep(0.0, 0.08, bodyMask);

            float razorEdge = razorBand * arcMask * smoothstep(0.16, 0.84, u) * (1.0 - smoothstep(0.28, 0.78, p));
            float lifeFade = 1.0 - smoothstep(0.58, 1.0, p);
            return float4(eroded, razorEdge, flow, lifeFade);
        }
        ENDHLSL

        // Pass 0: Deep obsidian alpha-blended shadow ink mass
        Pass
        {
            Name "HeiShadowInk"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            ZTest LEqual
            Cull [_OuterCull]

            HLSLPROGRAM
            #pragma vertex vertInk
            #pragma fragment fragInk

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 heroPos : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float3 posWS : TEXCOORD4;
                float4 color : COLOR;
            };

            Varyings vertInk(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nrmWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                float3 heroPos = WorldToHeroLocal(posWS);

                if (_Mode < 0.5)
                {
                    float heightMask = smoothstep(0.05, 1.55, heroPos.y);
                    float coatZone = 1.0 - smoothstep(0.85, 1.15, heroPos.y);
                    float3 flow = heroPos * float3(4.6, 2.1, 4.6) - float3(0.0, _Phase * 2.15, 0.0);
                    float ridge = RidgedFbm3D(flow);
                    float coatScale = lerp(1.0, 0.42, coatZone);
                    float spike = pow(saturate(ridge), 1.4) * _NoiseAmp * coatScale * saturate(_Intensity);
                    float3 outDir = HeroRadialOutWS(heroPos, nrmWS);
                    posWS += outDir * (_Extrude * coatScale * saturate(_Intensity) + spike) + float3(0.0, spike * (0.55 + 0.65 * heightMask), 0.0);
                }

                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.heroPos = heroPos;
                OUT.normalWS = nrmWS;
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                OUT.uv = IN.uv;
                OUT.posWS = posWS;
                OUT.color = IN.color;
                return OUT;
            }

            half4 fragInk(Varyings IN) : SV_Target
            {
                if (_Intensity <= 0.004) discard;
                float fowVis = _Mode >= 0.5 ? SampleShadowFogVis(IN.posWS) : 1.0;
                if (fowVis <= 0.003) discard;

                // Mode 0: Obsidian shadow cloak hugging Hei's body
                if (_Mode < 0.5)
                {
                    float3 n = normalize(IN.normalWS);
                    float3 v = normalize(IN.viewDirWS);
                    float coatZone = 1.0 - smoothstep(0.85, 1.15, IN.heroPos.y);
                    float3 macroN = HeroRadialOutWS(IN.heroPos, n);
                    float3 effN = normalize(lerp(n, macroN, coatZone * 0.78));
                    float ndotv = saturate(abs(dot(effN, v)));
                    float edgeSoft = smoothstep(0.02, 0.36, ndotv);

                    float3 p = IN.heroPos * float3(5.0, 2.2, 5.0) - float3(0.0, _Phase * 2.2, 0.0);
                    float ridge = RidgedFbm3D(p);
                    float wisp = Fbm3D(IN.heroPos * float3(3.1, 1.4, 3.1) - float3(0.0, _Phase * 1.45, 0.0));
                    float mask = smoothstep(0.14, 0.58, wisp * 0.52 + ridge * 0.72);
                    // Keep Hei's iconic white mask clear while shrouding his coat, shoulders, and legs.
                    float faceClear = 1.0 - smoothstep(1.50, 1.68, IN.heroPos.y) * smoothstep(-0.02, 0.10, IN.heroPos.z) * 0.85;
                    float3 col = lerp(_ShadowColor.rgb, _MidColor.rgb * 0.55, saturate(ridge * 0.48));
                    float alpha = saturate(edgeSoft * mask * faceClear * _ShadowColor.a * _Intensity * lerp(0.90, 0.55, coatZone));
                    return half4(col, alpha);
                }

                // Mode 1: Ground shadow pool (loop if _Progress<=0) OR expanding shadow ink splash burst (_Progress>0)
                if (_Mode < 1.5)
                {
                    float2 c = IN.uv * 2.0 - 1.0;
                    float r = length(c);
                    if (r >= 0.98) discard;
                    float ang = atan2(c.y, c.x);
                    float swirl = ang - r * 2.1 + _Phase * 0.85 + _Seed * 4.0;
                    float3 np = float3(cos(swirl) * 2.5, sin(swirl) * 2.5, r * 4.0 - _Phase * 1.5 + _Seed);
                    float ridge = RidgedFbm3D(np);
                    float fbm = Fbm3D(np * 0.85 + float3(2.1, 0.7, 1.3));
                    float tendrils = pow(0.5 + 0.5 * sin(ang * 8.0 + ridge * 4.2 - _Phase * 1.6), 2.0);

                    float mask;
                    float lifeFade = 1.0;
                    if (_Progress > 0.001)
                    {
                        float p = saturate(_Progress);
                        float ringR = lerp(0.18, 0.84, pow(p, 0.62));
                        float ringW = lerp(0.24, 0.14, p);
                        float d = (r - ringR) / ringW;
                        float splashRing = exp(-(d * d)) * (0.72 + 0.55 * tendrils);
                        float centerPool = smoothstep(lerp(0.68, 0.34, p), 0.05, r) * (0.55 + 0.45 * fbm);
                        float cut = smoothstep(0.32, 1.0, p) * 0.92;
                        float raw = saturate((splashRing * 0.95 + centerPool * 0.78) * smoothstep(0.97, 0.68, r));
                        mask = smoothstep(cut - 0.18, cut + 0.18, raw * (0.55 + 0.70 * fbm)) * smoothstep(0.0, 0.08, raw);
                        lifeFade = 1.0 - smoothstep(0.65, 1.0, p);
                    }
                    else
                    {
                        float core = smoothstep(0.84, 0.06, r) * (0.58 + 0.42 * fbm);
                        float ringD = (r - (0.56 + (ridge - 0.5) * 0.12)) * 4.2;
                        float ring = exp(-(ringD * ringD)) * (0.65 + 0.50 * tendrils);
                        mask = saturate((core * 0.86 + ring * 0.74) * smoothstep(0.96, 0.58, r));
                    }

                    float3 col = lerp(_ShadowColor.rgb, _MidColor.rgb * 0.50, saturate(ridge * 0.40));
                    float alpha = saturate(mask * lifeFade * _ShadowColor.a * _Intensity * IN.color.a * fowVis);
                    return half4(col, alpha);
                }

                // Mode 2: Shadow crescent slash (heavy pitch-black ink wake)
                if (_Mode < 2.5)
                {
                    float4 s = EvalShadowSlash(IN.uv);
                    float alpha = saturate((s.x * (0.86 + 0.28 * s.z) + s.y * 0.48) * s.w * _ShadowColor.a * _Intensity * IN.color.a * fowVis);
                    float3 col = lerp(_ShadowColor.rgb, _MidColor.rgb * 0.52, saturate(s.z * 0.42 + s.y * 0.35));
                    return half4(col, alpha);
                }

                // Mode 3: Organic domain-warped pitch-black shadow smoke / ink shard (zero quad clip, zero bubbles)
                float2 c3 = IN.uv * 2.0 - 1.0;
                float p3 = saturate(_Progress);
                float3 np3 = float3(c3 * 2.1 + float2(_Seed * 2.3, _Seed * 1.7), _Phase * 0.85 - p3 * 1.2);
                float warpX = Fbm3D(np3) - 0.5;
                float warpY = Fbm3D(np3 + float3(4.3, 2.7, 1.9)) - 0.5;
                float2 warped = c3 + float2(warpX, warpY) * 0.55;
                float r3 = length(warped);
                if (r3 >= 0.94) discard;
                float boxFade = smoothstep(0.96, 0.52, max(abs(c3.x), abs(c3.y)));
                float baseMask = pow(saturate(1.0 - r3 / 0.88), 1.65) * boxFade;
                float n3 = Fbm3D(np3 * 1.55 + float3(1.1, 3.2, 0.5));
                float cut3 = smoothstep(0.16, 1.0, p3) * 0.88;
                float body3 = smoothstep(cut3 - 0.22, cut3 + 0.26, baseMask * (0.52 + 0.92 * n3)) * smoothstep(0.0, 0.06, baseMask);
                float fade3 = smoothstep(0.0, 0.12, p3) * (1.0 - smoothstep(0.54, 1.0, p3));
                float3 col3 = lerp(_ShadowColor.rgb, _MidColor.rgb * 0.22, saturate(n3 * 0.25));
                float alpha3 = saturate(body3 * fade3 * _ShadowColor.a * _Intensity * IN.color.a * 0.86 * fowVis);
                return half4(col3, alpha3);
            }
            ENDHLSL
        }

        // Pass 1: Crisp cold ice-cyan & surgical white rim / razor cutting edge
        Pass
        {
            Name "HeiShadowEdge"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One, Zero One
            BlendOp Add
            ZWrite Off
            ZTest LEqual
            Cull [_InnerCull]

            HLSLPROGRAM
            #pragma vertex vertEdge
            #pragma fragment fragEdge

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 heroPos : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float3 posWS : TEXCOORD4;
                float4 color : COLOR;
            };

            Varyings vertEdge(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nrmWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                float3 heroPos = WorldToHeroLocal(posWS);

                if (_Mode < 0.5)
                {
                    float3 outDir = HeroRadialOutWS(heroPos, nrmWS);
                    posWS += outDir * 0.0025;
                }

                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.heroPos = heroPos;
                OUT.normalWS = nrmWS;
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                OUT.uv = IN.uv;
                OUT.posWS = posWS;
                OUT.color = IN.color;
                return OUT;
            }

            half4 fragEdge(Varyings IN) : SV_Target
            {
                if (_Intensity <= 0.004 || _Mode >= 2.5) discard;
                float fowVis = _Mode >= 0.5 ? SampleShadowFogVis(IN.posWS) : 1.0;
                if (fowVis <= 0.003) discard;

                // Mode 0: Crisp cold cyan silhouette Fresnel rim on Hei's shadow-cloaked body
                if (_Mode < 0.5)
                {
                    float3 n = normalize(IN.normalWS);
                    float3 v = normalize(IN.viewDirWS);
                    // Blend pleated coat folds toward a cylindrical macro normal so internal cloth creases
                    // match the smooth upper torso instead of lighting up as bright stripes in motion.
                    float coatZone = 1.0 - smoothstep(0.85, 1.15, IN.heroPos.y);
                    float3 macroN = HeroRadialOutWS(IN.heroPos, n);
                    float3 effN = normalize(lerp(n, macroN, coatZone * 0.80));
                    float ndotv = saturate(abs(dot(effN, v)));
                    float rim = pow(1.0 - ndotv, _RimPower + 0.65);
                    float3 p = IN.heroPos * float3(5.2, 2.6, 5.2) - float3(0.0, _Phase * 2.4, 0.0);
                    float veins = pow(saturate(RidgedFbm3D(p)), 2.2);
                    float faceClear = 1.0 - smoothstep(1.48, 1.66, IN.heroPos.y) * smoothstep(-0.02, 0.10, IN.heroPos.z) * 0.85;
                    float a = saturate((rim * 0.56 + veins * rim * 0.58) * faceClear * _Intensity * 0.62);
                    float3 col = lerp(_EdgeColor.rgb * 0.68, _CoreColor.rgb * 0.82, smoothstep(0.55, 0.94, rim * veins));
                    return half4(col, a);
                }

                // Mode 1: Hairline cold-cyan wisps strictly INSIDE the obsidian ground vortex (never a grey outer halo)
                if (_Mode < 1.5)
                {
                    float2 c = IN.uv * 2.0 - 1.0;
                    float r = length(c);
                    if (r >= 0.92) discard;
                    float ang = atan2(c.y, c.x);
                    float swirl = ang - r * 2.2 + _Phase * 1.15 + _Seed * 4.0;
                    float ridge = RidgedFbm3D(float3(cos(swirl) * 3.0, sin(swirl) * 3.0, r * 4.4 - _Phase * 1.9 + _Seed));

                    float energy;
                    float lifeFade = 1.0;
                    if (_Progress > 0.001)
                    {
                        float p = saturate(_Progress);
                        float ringR = lerp(0.18, 0.80, pow(p, 0.60));
                        float d = (r - ringR) * 18.0;
                        energy = exp(-(d * d)) * pow(saturate(ridge), 1.6) * (1.0 - smoothstep(0.38, 0.88, p));
                        lifeFade = 1.0 - smoothstep(0.50, 1.0, p);
                    }
                    else
                    {
                        float d = (r - (0.50 + (ridge - 0.5) * 0.08)) * 14.0;
                        float wisps = pow(saturate(ridge), 3.2) * smoothstep(0.78, 0.16, r) * 0.45;
                        energy = (exp(-(d * d)) * 0.42 + wisps) * smoothstep(0.84, 0.52, r);
                    }
                    float a = saturate(energy * lifeFade * _Intensity * IN.color.a * 0.55 * fowVis);
                    float3 col = lerp(_EdgeColor.rgb * 0.85, _CoreColor.rgb * 0.85, smoothstep(0.55, 0.92, energy));
                    return half4(col, a);
                }

                // Mode 2: Surgical thin ice-cyan -> pure white razor edge framing a pitch-black jagged ink slash
                float4 s = EvalShadowSlash(IN.uv);
                float edgeV = pow(saturate(IN.uv.y), 6.0);
                float streak = pow(saturate(s.z), 3.6) * s.x * smoothstep(0.62, 0.96, IN.uv.y) * 0.28;
                float heat = saturate(s.y * 1.35 + streak);
                float3 col = lerp(_EdgeColor.rgb * 0.90, _CoreColor.rgb, smoothstep(0.46, 0.84, heat));
                float a = saturate((s.y * 0.94 + streak * 0.50 + s.x * edgeV * 0.14) * s.w * _Intensity * IN.color.a * fowVis);
                return half4(col, a);
            }
            ENDHLSL
        }
    }
}
