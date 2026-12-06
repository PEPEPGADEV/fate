Shader "Fbt/MetalBatDemonAura"
{
    Properties
    {
        [HDR] _CoreColor ("Core Color", Color) = (3.8, 0.10, 0.05, 1)
        [HDR] _MidColor ("Mid Color", Color) = (2.8, 0.020, 0.018, 1)
        [HDR] _OuterColor ("Outer Color", Color) = (1.35, 0.010, 0.016, 1)
        _ShadowColor ("Shadow Blood Ink", Color) = (0.022, 0.0005, 0.002, 1)
        _Intensity ("Intensity", Range(0.0, 2.0)) = 1.0
        _Overdrive ("Overdrive", Range(0.0, 1.0)) = 0.0
        _Phase ("Phase", Float) = 0.0
        _Extrude ("Hull Extrude", Float) = 0.011
        _NoiseAmp ("Flame Spike Amp", Float) = 0.018
        _ScrollSpeed ("Scroll Speed", Float) = 2.35
        _RimPower ("Rim Power", Float) = 1.85
        _Mode ("Mode (0=Body, 1=Ground, 2=Bat)", Float) = 0.0
        _OuterCull ("Outer Cull (1=Front, 0=Off)", Float) = 1.0
        _InnerCull ("Inner Cull (2=Back, 0=Off)", Float) = 2.0
        _HeroOrigin ("Hero Origin WS", Vector) = (0, 0, 0, 0)
        _HeroRight ("Hero Right WS", Vector) = (1, 0, 0, 0)
        _HeroForward ("Hero Forward WS", Vector) = (0, 0, 1, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+42" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _CoreColor;
            float4 _MidColor;
            float4 _OuterColor;
            float4 _ShadowColor;
            float _Intensity;
            float _Overdrive;
            float _Phase;
            float _Extrude;
            float _NoiseAmp;
            float _ScrollSpeed;
            float _RimPower;
            float _Mode;
            float _OuterCull;
            float _InnerCull;
            float4 _HeroOrigin;
            float4 _HeroRight;
            float4 _HeroForward;
        CBUFFER_END

        float Hash31(float3 p)
        {
            p = frac(p * 0.1031);
            p += dot(p, p.yzx + 33.33);
            return frac((p.x + p.y) * p.z);
        }

        float Noise3D(float3 x)
        {
            float3 i = floor(x);
            float3 f = frac(x);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(
                lerp(lerp(Hash31(i + float3(0, 0, 0)), Hash31(i + float3(1, 0, 0)), f.x),
                     lerp(Hash31(i + float3(0, 1, 0)), Hash31(i + float3(1, 1, 0)), f.x), f.y),
                lerp(lerp(Hash31(i + float3(0, 0, 1)), Hash31(i + float3(1, 0, 1)), f.x),
                     lerp(Hash31(i + float3(0, 1, 1)), Hash31(i + float3(1, 1, 1)), f.x), f.y),
                f.z);
        }

        float Fbm3D(float3 p)
        {
            float v = 0.0;
            v += 0.55 * Noise3D(p);
            v += 0.30 * Noise3D(p * 2.09 + float3(3.1, 1.7, 5.3));
            v += 0.15 * Noise3D(p * 4.17 + float3(7.4, 2.9, 1.2));
            return v;
        }

        // Sharp ridged turbulence creates jagged manga/anime demonic flame tongues & blood-lightning veins.
        float RidgedFbm3D(float3 p)
        {
            float n1 = 1.0 - abs(Noise3D(p) * 2.0 - 1.0);
            float n2 = 1.0 - abs(Noise3D(p * 2.13 + float3(3.7, 1.9, 5.1)) * 2.0 - 1.0);
            float n3 = 1.0 - abs(Noise3D(p * 4.27 + float3(7.3, 4.1, 2.6)) * 2.0 - 1.0);
            return n1 * n1 * 0.56 + n2 * n2 * 0.30 + n3 * n3 * 0.14;
        }

        float3 WorldToHeroLocal(float3 posWS)
        {
            float3 rel = posWS - _HeroOrigin.xyz;
            return float3(dot(rel, _HeroRight.xyz), rel.y, dot(rel, _HeroForward.xyz));
        }

        // Seamless position-only radial outward vector prevents hard-normal UV seam splitting on FBX clothes.
        float3 HeroRadialOutWS(float3 heroPos, float3 fallbackNrmWS)
        {
            float3 radLocal = float3(heroPos.x, (heroPos.y - 0.96) * 0.18, heroPos.z);
            float lenSq = dot(radLocal, radLocal);
            if (lenSq < 1e-5) return fallbackNrmWS;
            radLocal *= rsqrt(lenSq);
            return normalize(_HeroRight.xyz * radLocal.x + float3(0.0, radLocal.y, 0.0) + _HeroForward.xyz * radLocal.z);
        }
        ENDHLSL

        // Pass 0: Alpha-blended obsidian-blood & roaring scarlet inverted-hull demon contour (Body/Bat)
        // OR dark dried-blood swirling pressure shadow on the ground (Mode 1) for bold daytime readability.
        Pass
        {
            Name "DemonOuterInferno"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull [_OuterCull]

            HLSLPROGRAM
            #pragma vertex vertOuter
            #pragma fragment fragOuter

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 heroPos : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
            };

            Varyings vertOuter(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nrmWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                float3 heroPos = WorldToHeroLocal(posWS);

                if (_Mode < 0.5 || _Mode > 1.5)
                {
                    bool isBat = _Mode > 1.5;
                    float heightMask = smoothstep(0.08, 1.58, heroPos.y);
                    float3 flow = heroPos * float3(4.8, 2.0, 4.8) - float3(0.0, _Phase * _ScrollSpeed, 0.0);
                    float ridge = RidgedFbm3D(flow);
                    float rage = lerp(0.65, 1.25, saturate(_Intensity)) * (1.0 + _Overdrive * 0.30);
                    float spike = pow(saturate(ridge), 1.35) * _NoiseAmp * rage;
                    float extrude = _Extrude * lerp(0.70, 1.25, saturate(_Intensity));
                    float3 outDir = isBat ? nrmWS : HeroRadialOutWS(heroPos, nrmWS);
                    float upLift = isBat ? spike * 0.45 : spike * (0.60 + 0.70 * heightMask);
                    posWS += outDir * (extrude + spike) + float3(0.0, upLift, 0.0);
                }

                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.heroPos = heroPos;
                OUT.normalWS = nrmWS;
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 fragOuter(Varyings IN) : SV_Target
            {
                if (_Intensity <= 0.005) discard;

                if (_Mode > 0.5 && _Mode < 1.5)
                {
                    // Ground Mode 1 Pass 0: Dark obsidian-blood pressure vortex + jagged radial rage spikes.
                    float2 c = IN.uv * 2.0 - 1.0;
                    float r = length(c);
                    if (r >= 0.98) discard;
                    float ang = atan2(c.y, c.x);
                    float swirl = ang - r * 1.65 + _Phase * 0.75;
                    float3 np = float3(cos(swirl) * 2.6, sin(swirl) * 2.6, r * 4.2 - _Phase * 1.45);
                    float ridge = RidgedFbm3D(np);
                    float spikes = pow(0.5 + 0.5 * sin(ang * 9.0 + ridge * 3.8 - _Phase * 2.2), 2.4);
                    float ring = exp(-pow((r - 0.56) * 3.8, 2.0));
                    float coreShadow = smoothstep(0.86, 0.08, r) * (0.48 + 0.42 * ridge);
                    float outerFade = smoothstep(0.96, 0.60, r);
                    float mask = saturate((coreShadow * 0.86 + ring * (0.68 + 0.45 * spikes)) * outerFade);
                    float pulse = 0.88 + 0.12 * sin(_Phase * (4.0 + _Overdrive * 3.4));
                    float3 col = lerp(_ShadowColor.rgb, _OuterColor.rgb * 0.62, saturate(ring * ridge * 1.35));
                    float alpha = saturate(mask * pulse * lerp(0.58, 0.88, saturate(_Intensity)) * (1.0 + _Overdrive * 0.12));
                    return half4(col, alpha);
                }

                bool isBat = _Mode > 1.5;
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);
                float ndotv = saturate(abs(dot(n, v)));
                float edgeSoft = smoothstep(0.01, 0.38, ndotv);

                float3 p = IN.heroPos * float3(5.4, 2.2, 5.4) - float3(0.0, _Phase * (_ScrollSpeed * 1.15), 0.0);
                float ridge = RidgedFbm3D(p);
                float wisp = Fbm3D(IN.heroPos * float3(3.2, 1.5, 3.2) - float3(0.0, _Phase * (_ScrollSpeed * 0.72), 0.0));
                float bodyMask = smoothstep(0.10, 0.56, wisp * 0.50 + ridge * 0.78);
                float fireVein = smoothstep(0.32, 0.86, ridge * (0.85 + 0.38 * _Overdrive + (isBat ? 0.18 : 0.0)));
                float hotCore = smoothstep(0.76, 0.97, ridge * (0.65 + 0.55 * wisp));
                float pulse = 0.86 + 0.14 * sin(_Phase * (4.4 + _Overdrive * 3.8) + IN.heroPos.y * 2.8);

                // Heavy obsidian-blood ink outer silhouette transitioning into arterial crimson fire!
                float3 col = lerp(_ShadowColor.rgb, _OuterColor.rgb, smoothstep(0.18, 0.58, fireVein));
                col = lerp(col, _MidColor.rgb, smoothstep(0.50, 0.86, fireVein));
                col = lerp(col, _CoreColor.rgb, hotCore * (0.45 + 0.45 * _Overdrive));

                float alpha = saturate(edgeSoft * bodyMask * pulse * lerp(0.68, 0.96, saturate(_Intensity)));
                return half4(col, alpha);
            }
            ENDHLSL
        }

        // Pass 1: Blazing additive HDR arterial crimson Fresnel rim & creeping Fighting-Spirit veins (Body/Bat)
        // OR expanding crimson pressure shock-ripples & jagged blood-energy filaments on the ground (Mode 1).
        Pass
        {
            Name "DemonInnerRim"
            Blend SrcAlpha One
            BlendOp Add
            ZWrite Off
            ZTest LEqual
            Cull [_InnerCull]

            HLSLPROGRAM
            #pragma vertex vertInner
            #pragma fragment fragInner

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 heroPos : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
            };

            Varyings vertInner(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nrmWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                float3 heroPos = WorldToHeroLocal(posWS);

                if (_Mode < 0.5 || _Mode > 1.5)
                {
                    bool isBat = _Mode > 1.5;
                    float3 outDir = isBat ? nrmWS : HeroRadialOutWS(heroPos, nrmWS);
                    posWS += outDir * 0.0025;
                }

                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.heroPos = heroPos;
                OUT.normalWS = nrmWS;
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 fragInner(Varyings IN) : SV_Target
            {
                if (_Intensity <= 0.005) discard;

                if (_Mode > 0.5 && _Mode < 1.5)
                {
                    // Ground Mode 1 Pass 1: Pulsing crimson battle-spirit pressure waves + jagged radial arcs.
                    float2 c = IN.uv * 2.0 - 1.0;
                    float r = length(c);
                    if (r >= 0.98) discard;
                    float ang = atan2(c.y, c.x);
                    float swirl = ang - r * 1.4 + _Phase * 0.95;
                    float3 np = float3(cos(swirl) * 3.0, sin(swirl) * 3.0, r * 4.5 - _Phase * 1.85);
                    float ridge = RidgedFbm3D(np);

                    // Two continuous outward-expanding crimson shock-ripples
                    float wave1R = frac(_Phase * (0.58 + 0.25 * _Overdrive));
                    float wave2R = frac(_Phase * (0.58 + 0.25 * _Overdrive) + 0.5);
                    float w1 = exp(-pow((r - (0.14 + wave1R * 0.74)) * 12.0, 2.0)) * (1.0 - wave1R) * smoothstep(0.0, 0.14, wave1R);
                    float w2 = exp(-pow((r - (0.14 + wave2R * 0.74)) * 12.0, 2.0)) * (1.0 - wave2R) * smoothstep(0.0, 0.14, wave2R);

                    float mainRing = exp(-pow((r - (0.52 + (ridge - 0.5) * 0.10)) * 5.6, 2.0));
                    float innerRing = exp(-pow((r - 0.28) * 6.5, 2.0)) * 0.58;
                    float radialFilaments = pow(saturate(ridge), 2.1) * smoothstep(0.90, 0.18, r) * smoothstep(0.08, 0.34, r) * 0.78;
                    float pulse = 0.88 + 0.12 * sin(_Phase * (5.2 + _Overdrive * 3.5));

                    float energy = saturate((mainRing * 0.92 + innerRing + (w1 + w2) * 0.85 + radialFilaments) * (0.62 + 0.58 * ridge) * pulse)
                        * smoothstep(0.96, 0.64, r);
                    float a = saturate(energy * _Intensity * (0.78 + 0.32 * _Overdrive));

                    float3 col = lerp(_OuterColor.rgb, _MidColor.rgb, saturate(mainRing + (w1 + w2) * 0.9 + ridge * 0.4));
                    col = lerp(col, _CoreColor.rgb, smoothstep(0.68, 0.98, energy * (0.85 + 0.35 * _Overdrive)));
                    return half4(col * a, a);
                }

                bool isBat = _Mode > 1.5;
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);
                float ndotv = saturate(abs(dot(n, v)));
                float rim = pow(1.0 - ndotv, _RimPower);

                float3 p = IN.heroPos * float3(5.2, 2.6, 5.2) - float3(0.0, _Phase * (_ScrollSpeed * 1.28), 0.0);
                float ridge = RidgedFbm3D(p);
                float veins = pow(saturate(ridge), 1.95);
                float pulse = 0.88 + 0.12 * sin(_Phase * (4.8 + _Overdrive * 3.6) + IN.heroPos.y * 3.2);

                // Keep Metal Bat's fierce face & blazing eyes crisp while shoulders, coat, arms, and bat roar crimson.
                float faceMask = isBat ? 1.0 : (1.0 - smoothstep(1.48, 1.66, IN.heroPos.y) * smoothstep(-0.02, 0.09, IN.heroPos.z) * 0.78);
                float bodyGlow = isBat
                    ? (0.22 + rim * 1.45 + veins * 0.65)
                    : (0.02 + rim * (1.28 + 0.30 * _Overdrive) + veins * rim * 0.95) * faceMask;
                float a = saturate(bodyGlow * (0.50 + 0.78 * veins) * pulse * _Intensity);

                float3 col = lerp(_OuterColor.rgb * 1.30, _MidColor.rgb, smoothstep(0.14, 0.62, rim * (0.65 + 0.65 * veins)));
                col = lerp(col, _CoreColor.rgb, smoothstep(0.68, 0.97, rim * veins * (1.10 + 0.35 * _Overdrive)));
                return half4(col * a, a);
            }
            ENDHLSL
        }
    }
}
