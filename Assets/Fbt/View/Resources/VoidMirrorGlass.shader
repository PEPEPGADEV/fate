// Round 8 Duel Waiting Room — 3D Void Mirror glass shader.
// Renders deep smoked obsidian-crimson void reflection, a live holographic Tohno Mansion
// blueprint preview with the ally's real-time blip, key & exit glints, subtle crimson
// Death-Line filigree, Fresnel bevel sheen, and proximity glow.
Shader "Fbt/VoidMirrorGlass"
{
    Properties
    {
        _BlueprintTex ("Mansion Blueprint", 2D) = "black" {}
        _AllyPosUV ("Ally UV (xy) Active (z) UpperFloor (w)", Vector) = (0.5, 0.5, 0, 0)
        _KeyPosUV ("Key UV (xy) Show (z) Unused (w)", Vector) = (0.5, 0.5, 0, 0)
        _ExitPosUV ("Exit UV (xy) Show (z) Unused (w)", Vector) = (0.5, 0.5, 0, 0)
        _Proximity ("Viewer Proximity", Range(0, 1)) = 0
        _MirrorTime ("Mirror Time", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry+5"
            "RenderType" = "Opaque"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VoidMirrorGlass"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BlueprintTex);
            SAMPLER(sampler_BlueprintTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _BlueprintTex_ST;
                float4 _AllyPosUV;
                float4 _KeyPosUV;
                float4 _ExitPosUV;
                float _Proximity;
                float _MirrorTime;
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
                float3 posWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise2D(float2 p)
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

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs nrm = GetVertexNormalInputs(v.normalOS);
                o.positionCS = pos.positionCS;
                o.uv = v.uv;
                o.posWS = pos.positionWS;
                o.normalWS = nrm.normalWS;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _MirrorTime;
                float prox = saturate(_Proximity);

                float3 nWS = normalize(i.normalWS);
                float3 vWS = normalize(GetWorldSpaceViewDir(i.posWS));
                float ndotv = saturate(dot(nWS, vWS));
                float fresnel = pow(1.0 - ndotv, 2.8);

                // 1. Deep smoked obsidian-indigo void depth + slow drifting dark-crimson mist.
                float2 centered = (uv - 0.5) * float2(1.0, 1.35);
                float radial = length(centered);
                float mistA = Noise2D(uv * float2(3.6, 5.4) + float2(t * 0.09, -t * 0.14));
                float mistB = Noise2D(uv * float2(7.2, 10.5) + float2(-t * 0.16, t * 0.11));
                float mist = mistA * 0.62 + mistB * 0.38;

                float3 deepObsidian = float3(0.035, 0.032, 0.068);
                float3 crimsonMist = float3(0.32, 0.045, 0.11);
                float3 violetMist = float3(0.11, 0.07, 0.24);
                float3 col = deepObsidian
                    + violetMist * (mist * 0.52 * (1.0 - saturate(radial * 1.05)))
                    + crimsonMist * (pow(mist, 2.0) * (0.45 + 0.35 * prox));

                // 2. Holographic Mansion Blueprint framed cleanly in the middle band (aspect 360:248 on ~1.8:2.6 pane).
                // Vertical band y in [0.22..0.78] gives crisp 1.45:1 map aspect without stretching!
                float2 mapUV = float2((uv.x - 0.07) / 0.86, (uv.y - 0.22) / 0.56);
                float inMap = step(0.0, mapUV.x) * step(mapUV.x, 1.0) * step(0.0, mapUV.y) * step(mapUV.y, 1.0);
                float2 ripple = float2(
                    sin(mapUV.y * 14.0 - t * 2.1),
                    cos(mapUV.x * 11.0 + t * 1.7)) * (0.0028 * (1.0 - 0.55 * prox));
                float2 sampleUV = saturate(mapUV + ripple);

                float3 bp = SAMPLE_TEXTURE2D(_BlueprintTex, sampler_BlueprintTex, sampleUV).rgb;
                float bpLum = dot(bp, float3(0.299, 0.587, 0.114));
                // Emphasize wall trims & rooms as luminous spectral blueprints.
                float mapBorderX = smoothstep(0.0, 0.035, mapUV.x) * smoothstep(1.0, 0.965, mapUV.x);
                float mapBorderY = smoothstep(0.0, 0.045, mapUV.y) * smoothstep(1.0, 0.955, mapUV.y);
                float mapMask = inMap * mapBorderX * mapBorderY;

                float scanline = 0.90 + 0.10 * sin(uv.y * 120.0 - t * 3.5);
                float bpLine = smoothstep(0.11, 0.34, bpLum);
                float3 spectralMap = lerp(float3(0.06, 0.05, 0.14), float3(0.56, 0.80, 1.00), bpLine);
                spectralMap += float3(0.38, 0.09, 0.22) * saturate((bp.r - bp.g) * 3.0);
                float mapIntensity = (0.78 + 0.42 * prox) * scanline;
                col = lerp(col, col * 0.28 + spectralMap * (0.30 + bpLine * 1.45) * mapIntensity, mapMask * 0.92);

                // Crisp gold-crimson hairline frame around the floating blueprint rectangle.
                float rectDist = max(abs(mapUV.x - 0.5) - 0.5, abs(mapUV.y - 0.5) - 0.5);
                float rectEdge = exp(-abs(rectDist) * 75.0) * step(-0.04, rectDist) * step(rectDist, 0.04);
                col += lerp(float3(0.75, 0.24, 0.36), float3(0.95, 0.80, 0.36), prox) * rectEdge * 0.55;

                // 3. Live Ally position beacon, Key gold glint, and Exit emerald beacon inside the blueprint!
                float2 mapAspect = float2(1.45, 1.0);
                if (_KeyPosUV.z > 0.5)
                {
                    float kd = length((mapUV - _KeyPosUV.xy) * mapAspect);
                    float keyDot = smoothstep(0.055, 0.015, kd);
                    float keyGlow = exp(-kd * 16.0) * (0.65 + 0.35 * sin(t * 4.5));
                    col += float3(1.0, 0.82, 0.24) * (keyDot * 1.15 + keyGlow * 0.55) * inMap;
                }
                if (_ExitPosUV.z > 0.5)
                {
                    float ed = length((mapUV - _ExitPosUV.xy) * mapAspect);
                    float exitRing = exp(-abs(ed - 0.048) * 58.0);
                    float exitDot = smoothstep(0.038, 0.012, ed);
                    col += float3(0.30, 1.0, 0.68) * (exitDot * 1.10 + exitRing * 0.85) * inMap;
                }
                if (_AllyPosUV.z > 0.5)
                {
                    float ad = length((mapUV - _AllyPosUV.xy) * mapAspect);
                    float pulseR = frac(t * 0.65) * 0.16;
                    float radar = exp(-abs(ad - pulseR) * 48.0) * (1.0 - pulseR / 0.16);
                    float allyCore = smoothstep(0.050, 0.014, ad);
                    float allyHalo = exp(-ad * 14.0);
                    float3 allyCol = _AllyPosUV.w > 0.5 ? float3(0.92, 0.62, 1.0) : float3(0.38, 0.96, 1.0);
                    col += allyCol * (allyHalo * 0.72 + radar * 0.85) * inMap;
                    col += float3(0.96, 1.0, 1.0) * allyCore * 1.35 * inMap;
                }

                // 4. Subtle crimson Death-Line runes above/below the map band.
                float topLine = exp(-abs((uv.y - 0.87) + sin(uv.x * 9.0 + 0.7) * 0.028) * 95.0) * smoothstep(0.10, 0.25, uv.x) * smoothstep(0.90, 0.75, uv.x);
                float botLine = exp(-abs((uv.y - 0.12) - sin(uv.x * 8.0 - 0.4) * 0.025) * 95.0) * smoothstep(0.12, 0.26, uv.x) * smoothstep(0.88, 0.74, uv.x);
                float linePulse = 0.65 + 0.35 * sin(t * 2.8);
                col += float3(0.95, 0.18, 0.30) * (topLine + botLine) * linePulse * (0.55 + 0.35 * prox);

                // 5. Glass diagonal reflection sheen + inner bevel glow + Fresnel silver rim.
                float diag = (uv.x * 0.75 + uv.y * 0.55) - frac(t * 0.08) * 1.9 + 0.3;
                float sheen = exp(-diag * diag * 42.0) * 0.22;
                col += float3(0.76, 0.84, 1.0) * sheen;

                float edgeDist = min(min(uv.x, 1.0 - uv.x), min(uv.y, 1.0 - uv.y));
                float innerBevel = smoothstep(0.11, 0.0, edgeDist);
                float3 rimCol = lerp(float3(0.72, 0.18, 0.34), float3(0.38, 0.90, 1.0), prox);
                col += rimCol * (innerBevel * 0.48 + fresnel * 0.52);

                // Dark vignette near extreme corners for antique mercury-glass depth.
                float cornerVig = 1.0 - smoothstep(0.45, 0.82, radial) * 0.42;
                col *= cornerVig;

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
