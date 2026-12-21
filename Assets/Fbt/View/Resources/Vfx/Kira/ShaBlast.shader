Shader "Fbt/KiraShaBlast"
{
    Properties
    {
        _MainTex ("ASBR Ground Flipbook", 2D) = "white" {}
        // _BlastParams = (mode: 0=core plasma, 1=shock dome, 2=shrapnel shard, 3=camera-faced exp01, 4=radial impact spikes, age 0..1, seed, intensity)
        _BlastParams ("Mode, Age, Seed, Intensity", Vector) = (0, 0.2, 1.0, 2.0)
        _BaseColor ("Primary HDR Color", Color) = (1.8, 0.95, 0.28, 1.0)
        _SecondColor ("Secondary / Rim Color", Color) = (1.6, 0.22, 0.65, 1.0)
        _InkColor ("Manga Ink Contrast", Color) = (0.12, 0.02, 0.08, 1.0)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+40"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "KiraShaBlast"
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            float _MapNightShare;

            CBUFFER_START(UnityPerMaterial)
                float4 _BlastParams;
                float4 _BaseColor;
                float4 _SecondColor;
                float4 _InkColor;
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
                float3 posOS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 posWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.posOS = IN.positionOS.xyz;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.posWS = posWS;
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            float TrigNoise3(float3 p)
            {
                float3 s = sin(p * 3.1 + cos(p.yzx * 2.7 + 1.3));
                float n1 = dot(s, float3(0.333, 0.333, 0.334)) * 0.5 + 0.5;
                float3 s2 = sin(p * 6.4 - cos(p.zxy * 5.9 + 2.1));
                float n2 = dot(s2, float3(0.333, 0.333, 0.334)) * 0.5 + 0.5;
                return n1 * 0.65 + n2 * 0.35;
            }

            float Hash11(float x) { return frac(52.9829189 * frac(x * 0.06711056 + x * x * 0.00583715)); }

            half4 SampleCell(float2 localUv, float frameIdx, float cols, float rows)
            {
                float total = max(1.0, cols * rows);
                float idx = clamp(frameIdx, 0.0, total - 1.0);
                float col = fmod(idx, cols);
                float rowFromTop = floor(idx / cols);
                float rowFromBottom = (rows - 1.0) - rowFromTop;
                float2 insetUv = lerp(0.015, 0.985, saturate(localUv));
                float2 sheetUv = float2((col + insetUv.x) / cols, (rowFromBottom + insetUv.y) / rows);
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, sheetUv);
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float mode = _BlastParams.x;
                float age = saturate(_BlastParams.y);
                float seed = _BlastParams.z;
                float intensity = max(0.25, _BlastParams.w);
                float night = saturate(_MapNightShare);

                float3 N = normalize(IN.normalWS + 1e-5);
                float3 V = normalize(_WorldSpaceCameraPos - IN.posWS);
                float ndotv = abs(dot(N, V));
                float fresnel = pow(saturate(1.0 - ndotv), 2.4);

                float3 rgb = 0;
                float alpha = 0;

                if (mode < 0.5)
                {
                    // Mode 0: Tight Incandescent Ignition Core (brief volcanic orange-gold heart with dark manga rim)
                    float3 p = normalize(IN.posOS + 1e-4) * 2.6 + float3(seed * 1.7, -age * 5.2, seed * 0.9);
                    float n = TrigNoise3(p);
                    float cut = lerp(0.18, 0.92, pow(age, 1.05));
                    float shape = smoothstep(cut - 0.14, cut + 0.16, n + (1.0 - age) * 0.22);
                    float fade = pow(1.0 - age, 1.35) * _BaseColor.a;
                    float mask = shape * fade;
                    if (mask <= 0.004) return half4(0, 0, 0, 0);

                    float inkRim = smoothstep(0.42, 0.88, fresnel) * lerp(0.85, 0.45, night);
                    float hotCenter = pow(saturate(ndotv * 0.9 + n * 0.35), 2.2) * (1.0 - age * 0.7);
                    float3 fireCol = lerp(_SecondColor.rgb, _BaseColor.rgb, saturate(n * 1.2));
                    fireCol = lerp(fireCol, float3(2.2, 1.75, 0.95), hotCenter);

                    alpha = saturate(mask * (0.45 + 0.42 * inkRim));
                    rgb = lerp(fireCol * intensity * 0.72, _InkColor.rgb * 0.55, inkRim * 0.75) * mask;
                }
                else if (mode < 1.5)
                {
                    // Mode 1: Translucent 3D Shockwave Dome — crystal-clear interior, sharp ground Mach lip + thin fiery rim!
                    float y = saturate(IN.posOS.y);
                    float ang = atan2(IN.posOS.z, IN.posOS.x + 1e-5);
                    float striation = 0.5 + 0.5 * sin(ang * 18.0 + seed * 4.0 + y * 3.0);
                    float n = TrigNoise3(IN.posOS * 3.2 + float3(seed, -age * 6.0, seed * 0.7));

                    // Ground-scraping fiery lip + razor-thin Fresnel shock shell (ZERO opaque interior!)
                    float groundLip = exp(-pow(y / 0.10, 2.0));
                    float thinRim = pow(fresnel, 3.2) * smoothstep(0.02, 0.16, y);
                    float waveBand = exp(-pow((y - lerp(0.10, 0.78, age)) / 0.11, 2.0)) * (0.35 + 0.65 * striation) * (1.0 - age);
                    float domeFade = pow(1.0 - age, 1.55) * _BaseColor.a;

                    float mask = (groundLip * 1.15 + thinRim * 0.75 + waveBand * 0.42) * domeFade * (0.65 + 0.35 * n);
                    if (mask <= 0.004) return half4(0, 0, 0, 0);

                    float inkEdge = pow(fresnel, 3.8) * lerp(0.55, 0.22, night) * domeFade;
                    float3 waveCol = lerp(_SecondColor.rgb, _BaseColor.rgb, saturate(groundLip * 0.8 + waveBand * 0.5));
                    // Strictly keep colors fiery-gold/crimson instead of clipping to pure white!
                    rgb = _InkColor.rgb * inkEdge + waveCol * (mask * intensity * 0.52);
                    alpha = saturate(inkEdge * 0.58 + groundLip * domeFade * 0.38 + thinRim * domeFade * 0.14);
                }
                else if (mode < 2.5)
                {
                    // Mode 2: 3D Molten Asphalt / Armored Shrapnel Shard
                    float fade = (1.0 - smoothstep(0.72, 1.0, age)) * _BaseColor.a;
                    if (fade <= 0.004) return half4(0, 0, 0, 0);

                    float3 lightDir = normalize(float3(0.42, 0.84, -0.34));
                    float ndl = saturate(dot(N, lightDir) * 0.5 + 0.5);
                    float heat = pow(1.0 - age, 2.05) * intensity;
                    float crack = smoothstep(0.32, 0.84, fresnel + (1.0 - ndl) * 0.36);

                    float3 rockCol = lerp(_InkColor.rgb * 1.15, float3(0.20, 0.16, 0.22), ndl);
                    float3 glowCol = lerp(_SecondColor.rgb, _BaseColor.rgb, saturate(heat * 0.52));
                    rgb = rockCol * fade + glowCol * (crack * heat * fade);
                    alpha = fade;
                }
                else if (mode < 3.5)
                {
                    // Mode 3: Camera-Aligned ASBR exp01 Ground Blast Plume (8x4 flipbook, ZERO grazing-angle flattening!)
                    float usableFrames = 31.0;
                    float framePos = pow(age, 0.84) * usableFrames;
                    float f0 = floor(framePos);
                    float f1 = min(usableFrames, f0 + 1.0);
                    float fracF = framePos - f0;

                    half4 s0 = SampleCell(IN.uv, f0, 8.0, 4.0);
                    half4 s1 = SampleCell(IN.uv, f1, 8.0, 4.0);
                    half4 tex = lerp(s0, s1, fracF);

                    float2 c = IN.uv * 2.0 - 1.0;
                    float border = smoothstep(1.0, 0.88, max(abs(c.x), abs(c.y)));
                    float endFade = 1.0 - smoothstep(0.82, 1.0, age);
                    float a = saturate(tex.a * border * endFade * _BaseColor.a);
                    if (a <= 0.004) return half4(0, 0, 0, 0);

                    float maxC = max(tex.r, max(tex.g, tex.b));
                    float minC = min(tex.r, min(tex.g, tex.b));
                    float fireMask = smoothstep(0.10, 0.34, maxC - minC) * smoothstep(0.28, 0.68, maxC);
                    float earlyPunch = pow(saturate(1.0 - age * 1.65), 1.5);
                    float fireGain = 1.0 + fireMask * (intensity * (0.55 + 0.70 * earlyPunch) * lerp(1.02, 0.90, night));

                    float3 col = tex.rgb * _BaseColor.rgb * fireGain;
                    float smokeDark = (1.0 - fireMask) * lerp(0.86, 1.0, night);
                    col = lerp(col, col * 0.68, smokeDark * 0.38);

                    rgb = col * a;
                    alpha = a;
                }
                else
                {
                    // Mode 4: Crisp Inked Anime Radial Impact Spikes (NO goofy solid yellow circle!)
                    float2 p = IN.uv * 2.0 - 1.0;
                    float r = length(p);
                    float a = atan2(p.y, p.x + 1e-5);
                    float sector = (a / 6.2831853 + 0.5) * 18.0;
                    float h = Hash11(floor(sector) + seed * 3.7);
                    float u = 1.0 - pow(1.0 - age, 3.0);
                    float reach = (0.48 + h * 0.50) * (0.35 + 0.65 * u);
                    float x = r / max(0.05, reach);
                    float off = abs(frac(sector) - 0.5);
                    float edge = off - (0.24 + 0.08 * h) * saturate(1.0 - x);
                    float hole = smoothstep(0.04, 0.22, r - u * u * 0.42);
                    float spikes = (1.0 - smoothstep(-0.02, 0.04, edge)) * (1.0 - smoothstep(0.84, 1.0, x)) * hole;
                    float flashCore = exp2(-r * r * 14.0) * pow(1.0 - age, 2.2);
                    float radial = 1.0 - smoothstep(0.92, 1.0, r);
                    float life = pow(1.0 - age, 1.25) * radial * _BaseColor.a;

                    float mask = (spikes * 0.95 + flashCore * 1.15) * life;
                    if (mask <= 0.004) return half4(0, 0, 0, 0);

                    float inkMask = saturate(spikes * 0.72 * life) * lerp(0.82, 0.30, night);
                    float3 spikeCol = lerp(_SecondColor.rgb, _BaseColor.rgb, saturate(1.0 - x * 0.8 + flashCore));
                    rgb = _InkColor.rgb * inkMask + spikeCol * (spikes * life * intensity * 0.95)
                        + float3(2.4, 2.0, 1.1) * (flashCore * life * 1.35);
                    alpha = saturate(inkMask + flashCore * life * 0.55);
                }

                rgb = MixFogColor(rgb, unity_FogColor.rgb * alpha, IN.fogFactor);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
