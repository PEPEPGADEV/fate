Shader "Fbt/RyougiBoundaryFloor"
{
    Properties
    {
        // _FloorParams = (Time, Charge01, RealmAlpha, ArenaRadiusMeters)
        _FloorParams ("Time, Charge01, RealmAlpha, ArenaRadiusM", Vector) = (0, 0, 1, 15.36)
        // _SlashParams = (Telegraph01, SeverIntensity, SeverSweep01, RiftOpen01)
        _SlashParams ("Telegraph01, SeverIntensity, SeverSweep01, RiftOpen01", Vector) = (0, 0, 0, 0)
        _StageOrigin ("Stage Origin WS", Vector) = (31.36, 2.56, -64.0, 0)
        _RootWorldPos ("Void Shiki Reflection World Pos", Vector) = (31.36, 1.0, -22.0, 0)
        _InkColor ("Sumi Ink Black", Color) = (0.055, 0.065, 0.088, 1.0)
        _SilverColor ("Pale Silver Mist", Color) = (0.58, 0.63, 0.71, 1.0)
        _CrimsonColor ("Arterial Line of Death", Color) = (0.86, 0.09, 0.13, 1.0)
        // Live fighter anchors: (localX, localZ, poolGlow, shadowStrength)
        _Fighter0 ("Fighter 0", Vector) = (0, -3.4, 0.8, 1.0)
        _Fighter1 ("Fighter 1", Vector) = (0,  2.6, 0.6, 1.0)
        _Fighter2 ("Fighter 2", Vector) = (999, 999, 0, 0)
        _Fighter3 ("Fighter 3", Vector) = (999, 999, 0, 0)
        // Expanding mirror-water ripples: (localX, localZ, ageSec, strength)
        _Ripple0 ("Ripple 0", Vector) = (0, 0, 10, 0)
        _Ripple1 ("Ripple 1", Vector) = (0, 0, 10, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent-20"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "RyougiBoundaryFloor"
            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _FloorParams;
                float4 _SlashParams;
                float4 _StageOrigin;
                float4 _RootWorldPos;
                float4 _InkColor;
                float4 _SilverColor;
                float4 _CrimsonColor;
                float4 _Fighter0;
                float4 _Fighter1;
                float4 _Fighter2;
                float4 _Fighter3;
                float4 _Ripple0;
                float4 _Ripple1;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posWS      : TEXCOORD0;
                float2 localXZ    : TEXCOORD1;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(234.34, 435.345));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash21(i), Hash21(i + float2(1.0, 0.0)), u.x),
                    lerp(Hash21(i + float2(0.0, 1.0)), Hash21(i + float2(1.0, 1.0)), u.x),
                    u.y);
            }

            float Fbm(float2 p)
            {
                float s = 0.0;
                float a = 0.5;
                for (int i = 0; i < 3; i++)
                {
                    s += ValueNoise(p) * a;
                    p = p * 2.04 + float2(11.7, 6.9);
                    a *= 0.5;
                }
                return s;
            }

            float RingRipple(float2 p, float4 rip)
            {
                if (rip.w <= 0.001 || rip.z > 2.2) return 0.0;
                float d = length(p - rip.xy);
                float waveR = 0.35 + rip.z * 4.8;
                float fade = exp(-rip.z * 1.8) * rip.w;
                float ringA = exp(-pow((d - waveR) * 5.6, 2.0));
                float ringB = exp(-pow((d - waveR * 0.68) * 7.2, 2.0)) * 0.38;
                return (ringA + ringB) * fade;
            }

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.posWS);
                OUT.localXZ = OUT.posWS.xz - _StageOrigin.xz;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float2 p = IN.localXZ;
                float dist = length(p);
                float t = _FloorParams.x;
                float charge = saturate(_FloorParams.y);
                float realmAlpha = saturate(_FloorParams.z);
                float arenaR = max(6.0, _FloorParams.w);

                float tele = saturate(_SlashParams.x);
                float severInt = saturate(_SlashParams.y);
                float severSweep = saturate(_SlashParams.z);
                float riftOpen = saturate(_SlashParams.w);

                // Pale alabaster mirror-water plane inside arenaR (15.36 m), dissolving seamlessly into boundless
                // luminous white mist past the boundary so sky and water merge like the final threshold of existence.
                float pondMask = 1.0 - smoothstep(arenaR - 0.12, arenaR + 1.65, dist);
                float mistRim = (1.0 - smoothstep(arenaR * 0.92, arenaR * 1.72, dist)) * (1.0 - pondMask * 0.85);
                float mistNoise = Fbm(p * 0.15 + float2(t * 0.025, -t * 0.018));
                float outerAlpha = saturate(pondMask + mistRim * smoothstep(0.24, 0.80, mistNoise) * 0.58) * realmAlpha;
                if (outerAlpha <= 0.002)
                    discard;

                // Calm wind-brushed shallow water surface
                float n1 = Fbm(p * 0.24 + float2(t * 0.028, -t * 0.036));
                float n2 = Fbm(p * 0.85 + float2(-t * 0.044, t * 0.032));
                float ripX = (n1 - 0.5) * 0.065 + (n2 - 0.5) * 0.028;
                float ripZ = (Fbm(p * 0.26 + float2(3.7, -t * 0.035)) - 0.5) * 0.065;
                float3 N = normalize(float3(ripX, 1.0, ripZ));

                float3 viewDir = normalize(_WorldSpaceCameraPos.xyz - IN.posWS);
                float ndotv = saturate(dot(N, viewDir));
                float fresnel = pow(1.0 - ndotv, 2.4);

                // High-key serene pearl-alabaster mirror water (calm ~0.70..0.84 range so both dark outlines & vivid skills read 10/10!)
                float3 waterCore = lerp(float3(0.64, 0.69, 0.76), float3(0.71, 0.75, 0.81), charge * 0.40);
                float3 waterLight = lerp(float3(0.78, 0.82, 0.88), float3(0.85, 0.88, 0.92), charge * 0.45);
                float3 col = lerp(waterCore, waterLight, n1 * 0.62 + saturate(dist / arenaR) * 0.35);
                // Bright alabaster sky reflection toward shallow grazing angles
                col = lerp(col, float3(0.95, 0.96, 0.98), fresnel * 0.65);

                // Soft muted silhouette reflection cast across the northern mirror water from Void Shiki standing beyond the edge
                float northRefl = exp(-p.x * p.x * 0.032) * smoothstep(-3.0, arenaR, p.y);
                float shimmer = 0.55 + 0.45 * sin(p.y * 2.8 - t * 1.5 + n2 * 4.0);
                col = lerp(col, float3(0.50, 0.54, 0.62), northRefl * (0.14 + 0.08 * shimmer) * pondMask);

                // Ultra-minimal concentric water-stillness rings (whisper-faint so the pale mirror feels boundless!)
                float rNorm = dist / arenaR;
                float fwR = max(fwidth(rNorm), 0.0025);
                float ringA = exp(-pow((rNorm - 0.42) / (0.0024 + fwR * 0.55), 2.0));
                float ringB = exp(-pow((rNorm - 0.76) / (0.0020 + fwR * 0.55), 2.0));
                col = lerp(col, _InkColor.rgb, (ringA * 0.08 + ringB * 0.055) * pondMask);

                // Crisp minimal walkable boundary ("The Final Threshold") at arenaR = 15.36 m:
                // clean dark sumi-ink hairline + pale inner echo dissolving outward into boundless white oblivion!
                float dEdge = dist - arenaR;
                float fwEdge = max(fwidth(dist), 0.028);
                float outerRim = exp(-pow(dEdge / (0.065 + fwEdge * 0.6), 2.0));
                float innerRim = exp(-pow((dEdge + 0.42) / (0.035 + fwEdge * 0.6), 2.0)) * 0.36;
                float3 edgeInk = lerp(_InkColor.rgb, _CrimsonColor.rgb, charge * charge * 0.25);
                col = lerp(col, edgeInk, saturate(outerRim * 0.68 + innerRim * 0.45));

                // Pure luminous white fog wisps wreathing the outer boundary seamlessly into the white sky
                float3 outerMistWhite = lerp(float3(0.92, 0.94, 0.96), float3(0.97, 0.98, 0.99), charge * 0.50);
                col = lerp(outerMistWhite, col, smoothstep(0.06, 0.62, pondMask));

                // Diagonal NE -> SW Line of Death telegraph & Climax Sever matching Void Shiki's katana trajectory!
                float2 cutAxis = normalize(float2(0.32, 0.947));
                float2 cutNorm = float2(-cutAxis.y, cutAxis.x);
                float along = dot(p, cutAxis);
                float perp = dot(p, cutNorm);
                float jag = (Fbm(float2(along * 0.48, 1.9)) - 0.5) * 0.08;
                float dCut = abs(perp + jag);

                if (tele > 0.005)
                {
                    // Chilling razor sumi-ink & arterial crimson line quietly etching across the white water
                    float teleInk = exp(-dCut * dCut * 140.0);
                    float teleCrim = exp(-dCut * 6.5) * 0.28;
                    float telePulse = 0.76 + 0.24 * sin(along * 0.65 + t * 5.2);
                    col = lerp(col, _InkColor.rgb, teleInk * tele * 0.78 * pondMask);
                    col = lerp(col, _CrimsonColor.rgb, (teleInk * 0.55 + teleCrim) * tele * telePulse * pondMask);
                }

                if (severInt > 0.002 || riftOpen > 0.002)
                {
                    float sweepSouth = lerp(arenaR + 4.0, -arenaR - 4.0, severSweep);
                    float sweepMask = smoothstep(sweepSouth - 3.0, sweepSouth + 2.0, along) * pondMask;

                    // Single unified deep obsidian-ink water fissure with soft bleeding crimson edge (zero double-rail!)
                    float taper = 1.0 - smoothstep(arenaR * 0.72, arenaR * 1.03, abs(along));
                    float seamW = lerp(0.05, 0.16, riftOpen) * taper;
                    float seamInk = (1.0 - smoothstep(seamW * 0.25, seamW, dCut)) * max(severInt * 0.88, riftOpen) * sweepMask;
                    float crimBleed = exp(-dCut * 6.8) * taper * sweepMask * max(severInt * 0.85, riftOpen * 0.56);
                    float whiteFlash = exp(-dCut * dCut * 260.0) * taper * sweepMask * severInt;

                    col = lerp(col, _CrimsonColor.rgb * 1.05, crimBleed * 0.62);
                    col = lerp(col, _InkColor.rgb, seamInk * 0.95);
                    col += float3(1.65, 1.68, 1.74) * whiteFlash * 1.05;

                    // Crisp quiet expanding ink-silver & white concentric water shockwave across the pond
                    float shockAge = max(0.0, severSweep - 0.04);
                    float shockR = shockAge * 26.0;
                    float shockRing = exp(-pow((dist - shockR) * 2.1, 2.0)) * (1.0 - smoothstep(0.55, 1.0, severSweep)) * severInt * pondMask;
                    col = lerp(col, _InkColor.rgb, shockRing * 0.36);
                    float shockInner = exp(-pow((dist - shockR * 0.88) * 3.0, 2.0)) * (1.0 - smoothstep(0.55, 1.0, severSweep)) * severInt * pondMask;
                    col = lerp(col, float3(1.08, 1.09, 1.12), shockInner * 0.55);
                }

                // Grounded MOBA fighter contact shadows (crisp dark reflection pools on the white mirror!) & delicate water ripples
                float4 fighters[4] = { _Fighter0, _Fighter1, _Fighter2, _Fighter3 };
                [unroll]
                for (int k = 0; k < 4; k++)
                {
                    float4 fg = fighters[k];
                    if (fg.w > 0.01)
                    {
                        float df = length(p - fg.xy);
                        // Crisp dark contact shadow grounds hero silhouettes cleanly on the white mirror water
                        float sh = 1.0 - fg.w * 0.42 * exp(-df * df * 2.8);
                        col *= sh;
                        float ripplePhase = frac(t * 0.34 + k * 0.31);
                        float footRing = exp(-pow((df - (0.45 + ripplePhase * 1.35)) * 12.0, 2.0))
                                       * (1.0 - ripplePhase) * fg.z * 0.24;
                        float3 ringTint = k == 0 ? _InkColor.rgb : float3(0.32, 0.37, 0.46);
                        col = lerp(col, ringTint, footRing * pondMask);
                    }
                }

                float ripSum = RingRipple(p, _Ripple0) + RingRipple(p, _Ripple1);
                col = lerp(col, _InkColor.rgb, saturate(ripSum * 0.26) * pondMask);
                col = lerp(col, float3(1.06, 1.07, 1.10), saturate(ripSum * 0.32) * pondMask);

                return half4(col, outerAlpha);
            }
            ENDHLSL
        }
    }
}
