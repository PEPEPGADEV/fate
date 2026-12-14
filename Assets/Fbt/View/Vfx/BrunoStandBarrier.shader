// Translucent 180-degree JoJo Sticky Fingers Stand Barrier shader:
// Curved sapphire energy dome with golden metallic zipper teeth rims, central zipper seam,
// charge-dependent fracture cracks, hit-flash ripple, and Fog-of-War attenuation.
Shader "Fbt/BrunoStandBarrier"
{
    Properties
    {
        _CoreColor ("Core Sapphire", Color) = (0.14, 0.56, 1.00, 0.34)
        _RimColor ("Rim Glow", Color) = (0.58, 0.90, 1.00, 0.92)
        _GoldColor ("Zipper Gold", Color) = (1.00, 0.84, 0.24, 0.98)
        _CrackColor ("Fracture Color", Color) = (1.00, 0.42, 0.24, 1.0)
        _Charge ("Barrier Charge", Range(0.0, 1.0)) = 1.0
        _HitFlash ("Hit Flash", Range(0.0, 1.5)) = 0.0
        _Phase ("Anim Phase", Float) = 0.0
        _Alpha ("Alpha", Range(0.0, 1.0)) = 1.0
        _IgnoreFow ("Ignore FoW", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+26"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "BrunoStandBarrierForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_FbtFowTex);
            SAMPLER(sampler_FbtFowTex);
            float4 _FbtFowBounds;
            float _FbtFowEnabled;

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float4 _RimColor;
                float4 _GoldColor;
                float4 _CrackColor;
                float _Charge;
                float _HitFlash;
                float _Phase;
                float _Alpha;
                float _IgnoreFow;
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
                float3 posWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = pos.positionCS;
                OUT.posWS = pos.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                return OUT;
            }

            float SampleBarrierFow(float3 posWS)
            {
                if (_IgnoreFow > 0.5 || _FbtFowEnabled < 0.5) return 1.0;
                float2 fowUV = saturate((posWS.xz * 100.0 - _FbtFowBounds.xy) * _FbtFowBounds.zw);
                float vis = SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, fowUV, 0).r;
                return smoothstep(0.08, 0.55, vis);
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // Sharp angular crack pattern visible when barrier charge drops below 60%.
            float CrackMask(float2 uv, float damageFrac)
            {
                if (damageFrac <= 0.01) return 0.0;
                float2 p = uv * float2(7.0, 4.5);
                float2 id = floor(p);
                float2 gv = frac(p) - 0.5;
                float minD = 9.0;
                float secD = 9.0;
                for (int y = -1; y <= 1; y++)
                {
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 offs = float2(x, y);
                        float h = Hash21(id + offs);
                        float2 pt = offs + float2(h, frac(h * 17.3)) * 0.72 - 0.36;
                        float d = length(gv - pt);
                        if (d < minD) { secD = minD; minD = d; }
                        else if (d < secD) { secD = d; }
                    }
                }
                float edge = secD - minD;
                float width = lerp(0.012, 0.065, damageFrac);
                return 1.0 - smoothstep(width * 0.35, width, edge);
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float fow = SampleBarrierFow(IN.posWS);
                if (fow <= 0.01 || _Alpha <= 0.01) discard;

                float2 uv = IN.uv; // u = 0..1 across 180 deg arc, v = 0..1 bottom..top
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(GetCameraPositionWS() - IN.posWS);
                float ndotv = abs(dot(N, V));
                float fresnel = pow(saturate(1.0 - ndotv), 2.1);

                // Side edge framing of the exact 180-degree coverage arc.
                float sideEdge = 1.0 - smoothstep(0.0, 0.045, min(uv.x, 1.0 - uv.x));
                float topEdge = smoothstep(0.91, 0.99, uv.y);
                float botEdge = 1.0 - smoothstep(0.01, 0.11, uv.y);

                // Golden zipper teeth along top rim, bottom rim, and sweeping horizontal midline seam.
                float toothPhase = frac(uv.x * 28.0);
                float toothBit = step(0.28, toothPhase) * step(toothPhase, 0.78);
                float midDist = abs(uv.y - 0.52);
                float midBand = 1.0 - smoothstep(0.012, 0.036, midDist);
                float midTeeth = (1.0 - smoothstep(0.030, 0.058, midDist)) * toothBit;
                float rimTeeth = max(topEdge, botEdge) * (0.55 + 0.45 * toothBit);
                float goldMask = saturate(max(max(midBand, midTeeth * 0.85), max(rimTeeth, sideEdge * 0.95)));

                // Subtle scrolling Stand energy grid & speed shimmer.
                float scan = 0.5 + 0.5 * sin(uv.y * 38.0 - _Phase * 5.2 + sin(uv.x * 12.566) * 0.9);
                float chevron = 0.5 + 0.5 * sin((uv.x * 18.0 + abs(uv.y - 0.52) * 8.0) - _Phase * 3.8);
                float energyTex = 0.72 + 0.16 * scan + 0.12 * chevron;

                // Low-charge fractures & crimson tint shift.
                float dmgFrac = saturate((0.62 - _Charge) / 0.62);
                float cracks = CrackMask(uv, dmgFrac) * saturate(dmgFrac * 1.45);
                float lowPulse = _Charge < 0.28 ? (0.5 + 0.5 * sin(_Phase * 12.0)) : 0.0;

                float3 baseCol = lerp(_CoreColor.rgb, _RimColor.rgb, saturate(fresnel * 0.85 + 0.18)) * energyTex;
                baseCol = lerp(baseCol, _CrackColor.rgb * 1.15, lowPulse * 0.28);
                baseCol = lerp(baseCol, _GoldColor.rgb * 1.25, goldMask);
                baseCol = lerp(baseCol, lerp(_GoldColor.rgb, _CrackColor.rgb, 0.55) * 1.65, cracks);

                // Hit ripple flash across the shield.
                float ripple = 0.55 + 0.45 * sin((abs(uv.x - 0.5) * 16.0 - _Phase * 18.0));
                baseCol += float3(1.15, 0.95, 0.55) * (_HitFlash * (0.65 + 0.35 * ripple));

                float softEnds = smoothstep(0.0, 0.015, uv.x) * smoothstep(0.0, 0.015, 1.0 - uv.x);
                float baseAlpha = lerp(_CoreColor.a, 0.78, fresnel) * softEnds;
                float alpha = saturate(max(baseAlpha, max(goldMask * 0.88, cracks * 0.90)) + _HitFlash * 0.28);
                alpha *= _Alpha * fow;

                return half4(baseCol, alpha);
            }
            ENDHLSL
        }
    }
}
