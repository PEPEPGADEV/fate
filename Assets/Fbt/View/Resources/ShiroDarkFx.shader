// Alpha-blended dark-ink / obsidian shadow contrast underlay for Shirou's Heaven's Feel VFX:
// Pairs directly beneath Fbt/ShiroTraceFx (Additive) so crimson slashes and amethyst-cyan Azoth
// strikes stay bold, brutal, and readable even on brightly lit daytime ground tiles.
// _Mode 0: Heavy sumi-e crimson-black blade slash arc (Nine Lives)
// _Mode 1: Obsidian-amethyst spatial rift & shadow pierce line (Azoth stab / Nine Lives 9th pierce)
// _Mode 2: Dark-indigo fractured dispel seal & flying shadow crystal shards (Azoth Strong Dispel)
Shader "Fbt/ShiroDarkFx"
{
    Properties
    {
        _Color ("Tint", Color) = (0.08, 0.01, 0.02, 0.90)
        _Mode ("Effect Mode", Float) = 0
        _Progress ("Animation Progress", Float) = 0.5
        _Seed ("Random Seed", Float) = 0.0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-1" "RenderType" = "Transparent" }

        Pass
        {
            Name "ShiroDarkFxAlpha"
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

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Mode;
                float _Progress;
                float _Seed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                return o;
            }

            float Hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            half4 EvalDarkSlashArc(float2 uv)
            {
                // Broad jagged sumi-e ink cleave underlay matching BuildSlashArcMesh (uv.x = sweep, uv.y = inner->outer edge).
                float u = saturate(_Progress);
                float head = lerp(0.58, 1.0, smoothstep(0.0, 0.24, u));
                float tail = smoothstep(0.14, 1.0, u);
                float inSpan = smoothstep(tail - 0.14, tail + 0.08, uv.x) * smoothstep(head + 0.05, head - 0.10, uv.x);
                if (inSpan <= 0.001) return 0;

                float spanPos = saturate((uv.x - tail) / max(0.08, head - tail));
                float widthTaper = sin(spanPos * PI);

                // Brush-stroke ink grain along the arc so the heavy axe swing feels rough and brutal, never plastic.
                float brush = 0.62 + 0.38 * sin(uv.y * 34.0 + _Seed * 7.3) * cos(uv.x * 18.0 - u * 12.0 + _Seed * 3.1);
                float bodyMask = smoothstep(0.05, 0.28, uv.y) * smoothstep(0.99, 0.84, uv.y);
                float outerDarkBand = exp(-abs(uv.y - 0.78) * 5.2) * 1.15;
                float trailBody = smoothstep(0.06, 0.72, uv.y) * bodyMask * brush * (0.55 + 0.45 * widthTaper);

                // Subtle deep-crimson inner ember tint near the cutting rim while keeping core near-black for high contrast.
                float rimHeat = exp(-abs(uv.y - 0.85) * 16.0);
                half3 darkCol = lerp(_Color.rgb * 0.35, _Color.rgb, saturate(rimHeat * 0.85 + 0.25));

                float fade = 1.0 - smoothstep(0.58, 1.0, u);
                float alpha = saturate((outerDarkBand * widthTaper + trailBody * 0.85) * inSpan * fade) * _Color.a;
                return half4(darkCol, alpha);
            }

            half4 EvalDarkSpatialRift(float2 uv)
            {
                // Razor-sharp obsidian-amethyst spatial tear along +Z (shiroImpactConeMesh: 1.44 x 2.00 m).
                float2 d = float2((uv.x - 0.5) * 1.44, (uv.y - 0.525) * 2.00);
                float edgeFade = smoothstep(0.0, 0.08, uv.x) * smoothstep(1.0, 0.92, uv.x)
                               * smoothstep(0.0, 0.08, uv.y) * smoothstep(1.0, 0.92, uv.y);
                if (edgeFade <= 0.001) return 0;

                float u = saturate(_Progress);
                float ease = 1.0 - (1.0 - u) * (1.0 - u);

                // Tapered diamond-slit spatial tear slicing cleanly through the struck chest.
                float ySpan = smoothstep(-0.92, -0.18, d.y) * smoothstep(0.92, 0.16, d.y);
                float slitW = lerp(0.11, 0.025, u) * (0.45 + 0.55 * smoothstep(0.85, 0.0, abs(d.y)));
                float jitter = sin(d.y * 28.0 + _Seed * 11.0) * 0.012;
                float rift = exp(-abs(d.x + jitter) / max(0.012, slitW)) * ySpan;

                // Sharp dark impact diamond right at entry point + dark chevron shadow behind exit.
                float diam = exp(-(abs(d.x) * 4.2 + abs(d.y) * 2.8) * lerp(2.2, 4.0, u)) * (1.0 - smoothstep(0.15, 0.80, u));
                float chevY = d.y - lerp(-0.18, 0.34, ease);
                float chev = exp(-abs(chevY + abs(d.x) * 1.35) * 18.0) * smoothstep(0.58, 0.06, abs(d.x)) * (1.0 - u);

                float fade = smoothstep(0.0, 0.06, u) * (1.0 - smoothstep(0.42, 1.0, u));
                float alpha = saturate((rift * 1.05 + diam * 0.85 + chev * 0.65) * edgeFade * fade) * _Color.a;
                half3 col = lerp(_Color.rgb * 0.32, _Color.rgb, saturate(chev * 0.6 + diam * 0.5));
                return half4(col, alpha);
            }

            half4 EvalDarkDispelFracture(float2 uv)
            {
                // Dark-indigo contrasting fractured ring + flying obsidian-violet crystal shards (ground / oblique shatter underlay).
                float2 p = uv * 2.0 - 1.0;
                float r = length(p);
                if (r > 0.99) return 0;

                float edgeMask = smoothstep(0.99, 0.84, r);
                float u = saturate(_Progress);
                float ease = 1.0 - (1.0 - u) * (1.0 - u);
                float ang = atan2(p.y, p.x);

                // Fractured 6-segment hex ring expanding and snapping apart immediately on strike.
                float fastEase = 1.0 - pow(1.0 - u, 2.6);
                float gap = smoothstep(0.06, 0.20, abs(sin((ang + _Seed) * 3.0)));
                float ringR = lerp(0.36, 0.84, fastEase);
                float ring = exp(-abs(r - ringR) * 18.0) * gap * (1.0 - smoothstep(0.35, 1.0, u));

                // 10 sharp faceted dark-violet shards spinning outward behind the luminous crystal edges.
                float shards = 0.0;
                [unroll]
                for (int i = 0; i < 10; i++)
                {
                    float fi = (float)i;
                    float h1 = Hash11(fi * 4.37 + _Seed * 7.1);
                    float h2 = Hash11(fi * 8.91 + _Seed * 3.3 + 9.0);
                    float a = (fi / 10.0) * 6.28318 + (h1 - 0.5) * 0.38 + _Seed * 2.1;
                    float2 dir = float2(cos(a), sin(a));
                    float2 perp = float2(-dir.y, dir.x);
                    float dist = lerp(0.24, lerp(0.62, 0.94, h2), fastEase);
                    float2 q = p - dir * dist;
                    float along = dot(q, dir);
                    float side = dot(q, perp);
                    // Sharp diamond shard silhouette
                    float sz = lerp(0.098, 0.036, u) * (0.75 + 0.5 * h1);
                    float shape = smoothstep(sz, sz * 0.35, abs(along) * 0.65 + abs(side) * 1.40);
                    shards += shape * (1.0 - smoothstep(0.40, 1.0, u));
                }

                // Soft dark halo right under the broken seal so bright cyan/amethyst gleams vividly on sunlit tiles.
                float discShadow = exp(-r * r * 3.2) * 0.50 * (1.0 - smoothstep(0.15, 0.85, u));
                float fade = smoothstep(0.0, 0.05, u) * (1.0 - smoothstep(0.55, 1.0, u));
                float alpha = saturate((ring * 0.85 + shards * 0.92 + discShadow) * edgeMask * fade) * _Color.a;
                return half4(_Color.rgb, alpha);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (_Mode < 0.5) return EvalDarkSlashArc(input.uv);
                if (_Mode < 1.5) return EvalDarkSpatialRift(input.uv);
                return EvalDarkDispelFracture(input.uv);
            }
            ENDHLSL
        }
    }
}
