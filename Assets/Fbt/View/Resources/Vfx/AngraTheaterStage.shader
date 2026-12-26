// Heaven's Feel Theater Stage shader for the Stage 5 Angra Mainyu awakening cinematic.
// Driven by authentic Fate/Unlimited Codes Stage 8 (Greater Grail Cavern) textures:
//   _Mode = 0 : 360-deg Dark Blood-Cavern Sky Dome (deep obsidian void + subtle FUC angra_enkei stalactites & dark storm clouds)
//   _Mode = 1 : Endless Glossy Obsidian Abyss Floor (dark FUC angra_ground + creeping crimson fissures, seamless horizon fade)
//   _Mode = 2 : Colossal Overhead Bleeding Eclipse Eye (pitch-black singularity void + sharp fiery crimson FUC cloud corona)
//   _Mode = 3 : Dark Abyssal Ink Vapor (pitch-black ink wisps with faint crimson edge — zero milky pink wash!)
Shader "Fbt/AngraTheaterStage"
{
    Properties
    {
        _EnkeiTex ("FUC Enkei Cavern Horizon", 2D) = "black" {}
        _CloudTex ("FUC Storm Clouds", 2D) = "black" {}
        _GroundTex ("FUC Cavern Ground", 2D) = "gray" {}
        _FogTex ("FUC Abyss Mist", 2D) = "black" {}
        _Mode ("Mode (0=Dome, 1=Floor, 2=EclipseEye, 3=Mist)", Float) = 0.0
        _Intensity ("Corruption / Dread Intensity", Range(0, 1)) = 0.5
        _Alpha ("Alpha", Range(0, 1)) = 1.0
        _TimeOffset ("Cinematic Time", Float) = 0.0
        _PrimaryColor ("Primary Color", Color) = (0.006, 0.002, 0.005, 1.0)
        _AccentColor ("Accent Color", Color) = (1.15, 0.028, 0.042, 1.0)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+6" "RenderType" = "Transparent" }

        Pass
        {
            Name "ForwardUnlit"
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

            TEXTURE2D(_EnkeiTex);  SAMPLER(sampler_EnkeiTex);
            TEXTURE2D(_CloudTex);  SAMPLER(sampler_CloudTex);
            TEXTURE2D(_GroundTex); SAMPLER(sampler_GroundTex);
            TEXTURE2D(_FogTex);    SAMPLER(sampler_FogTex);

            CBUFFER_START(UnityPerMaterial)
                half _Mode;
                half _Intensity;
                half _Alpha;
                float _TimeOffset;
                half4 _PrimaryColor;
                half4 _AccentColor;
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
                half4 color : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.uv = input.uv;
                o.color = (half4)input.color;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                int mode = (int)round(_Mode);
                float t = _TimeOffset;
                half dread = saturate(_Intensity);

                if (mode == 0)
                {
                    // Deep oppressive Heaven's Feel 360-deg abyss dome:
                    // Pitch-black void base with dark bruised-crimson FUC Stage 8 stalactite cavern silhouette & moody clouds.
                    float az = input.uv.x * 3.0;
                    float elev = saturate(input.uv.y);

                    // FUC angra_enkei upper half has dark crimson stalactites on a near-black cavern ridge
                    float enkeiV = lerp(0.55, 0.96, saturate((elev - 0.06) / 0.44));
                    half3 enkeiRaw = SAMPLE_TEXTURE2D(_EnkeiTex, sampler_EnkeiTex, float2(frac(az + t * 0.003), enkeiV)).rgb;
                    // Crush shadows aggressively so dark cavern ridges stay pitch-obsidian and only glowing veins peek through
                    half3 enkei = pow(saturate(enkeiRaw), 1.85h) * half3(0.42h, 0.07h, 0.11h);

                    // FUC PSP_cloud01 has dark clouds on white -> invert (1 - r) so cloud wisps are sparse dramatic bands, never a pink wall!
                    float c1 = 1.0 - SAMPLE_TEXTURE2D(_CloudTex, sampler_CloudTex, float2(az * 1.4 + t * 0.024, elev * 2.0 - t * 0.018)).r;
                    float c2 = 1.0 - SAMPLE_TEXTURE2D(_CloudTex, sampler_CloudTex, float2(az * 2.3 - t * 0.016, elev * 3.2 + t * 0.014)).r;
                    half cloud = (half)pow(saturate(c1 * 0.65 + c2 * 0.45), 2.1);

                    // Horizon band sits gently above ground with smooth dark falloff down to pitch-black floor horizon
                    half cavernMask = (half)(smoothstep(0.05, 0.17, elev) * (1.0 - smoothstep(0.38, 0.66, elev)));
                    half skyMask = (half)smoothstep(0.16, 0.68, elev);
                    half horizonGlow = (half)exp(-pow((elev - 0.18) * 5.8, 2.0));

                    half3 abyssBase = half3(0.006h, 0.002h, 0.005h);
                    half3 cavernCol = enkei * lerp(0.22h, 1.05h, dread);
                    half3 stormCol = _AccentColor.rgb * (cloud * lerp(0.018h, 0.135h, dread));
                    half3 rimCol = _AccentColor.rgb * (horizonGlow * lerp(0.015h, 0.125h, dread) * (0.45h + 0.55h * cloud));

                    half3 rgb = abyssBase + cavernCol * cavernMask + stormCol * skyMask + rimCol;
                    // Keep zenith & bottom pitch-dark obsidian so the bleeding Eclipse Eye and rim-lit Grail pop crisply
                    rgb *= (half)(1.0 - smoothstep(0.68, 0.96, elev) * 0.78);
                    rgb *= (half)smoothstep(0.01, 0.10, elev);
                    return half4(rgb, _Alpha);
                }

                if (mode == 1)
                {
                    // Endless dark obsidian mirror floor using FUC PSP_ground01 (zero light-grey concrete look!)
                    float2 centered = input.uv * 2.0 - 1.0;
                    float dist = length(centered);
                    float ang = atan2(centered.y, centered.x);

                    float2 tileUv = input.uv * 8.0;
                    half g1 = SAMPLE_TEXTURE2D(_GroundTex, sampler_GroundTex, tileUv).r;
                    half g2 = SAMPLE_TEXTURE2D(_GroundTex, sampler_GroundTex, tileUv * 2.2 + float2(0.37, -0.21)).r;
                    half fogDark = 1.0h - SAMPLE_TEXTURE2D(_FogTex, sampler_FogTex, input.uv * 3.0 + float2(t * 0.012, -t * 0.010)).r;

                    half stone = pow(saturate(g1 * 0.62h + g2 * 0.38h), 2.4h);
                    half centerSpot = (half)exp(-dist * dist * 5.2);
                    // Deep pitch-obsidian stone fading seamlessly into the abyss (zero light-grey horizon band!)
                    half3 floorRgb = lerp(half3(0.005h, 0.002h, 0.004h), half3(0.032h, 0.015h, 0.022h), stone * centerSpot);

                    // Razor-fine blood-crimson fissures near center ONLY (strict radial fade prevents grazing-angle sparkle aliasing!)
                    float crack1 = 1.0 - abs(sin(ang * 5.0 + (g1 - 0.5) * 4.2 + dist * 6.5));
                    float crack2 = 1.0 - abs(cos(ang * 8.0 - (g2 - 0.5) * 4.8 - dist * 8.5));
                    half crack = (half)(pow(saturate(crack1), 36.0) + pow(saturate(crack2), 42.0) * 0.65);
                    half crackReach = (half)(smoothstep(0.05, 0.12, dist) * (1.0 - smoothstep(lerp(0.14, 0.34, dread), lerp(0.22, 0.46, dread), dist)));
                    half3 crackGlow = _AccentColor.rgb * (crack * crackReach * dread * 0.85h);

                    // Faint wet crimson sheen near the mud pool
                    half3 sheen = _AccentColor.rgb * (centerSpot * fogDark * dread * 0.065h);
                    half edgeFade = 1.0h - (half)smoothstep(0.25, 0.72, dist);
                    return half4(floorRgb + crackGlow + sheen, edgeFade * _Alpha);
                }

                if (mode == 2)
                {
                    // Colossal Overhead Bleeding Eclipse Eye (Heaven's Feel black-hole sun above the Greater Grail!)
                    float2 p = input.uv * 2.0 - 1.0;
                    float r = length(p);
                    float ang = atan2(p.y, p.x);

                    // Invert FUC white-bg textures so dark smoke swirls cleanly around a razor-sharp fiery ring
                    float2 pol1 = float2(ang * 0.47746 + t * 0.07, r * 1.9 - t * 0.13);
                    float2 pol2 = float2(ang * 0.79577 - t * 0.05, r * 2.8 - t * 0.20);
                    half c1 = 1.0h - SAMPLE_TEXTURE2D(_CloudTex, sampler_CloudTex, pol1).r;
                    half c2 = 1.0h - SAMPLE_TEXTURE2D(_FogTex, sampler_FogTex, pol2).r;
                    half swirl = saturate(c1 * 0.58h + c2 * 0.52h);

                    float radial = r + (swirl - 0.45) * 0.11;
                    // Pure pitch-black singularity hole in center
                    half voidCore = 1.0h - (half)smoothstep(0.27, 0.36, radial);
                    // Razor blazing crimson-scarlet eclipse corona hugging the black-hole rim
                    half coronaTight = (half)exp(-pow((radial - 0.375) * 18.0, 2.0)) * (0.65h + 0.65h * swirl);
                    half coronaSoft = (half)exp(-pow((radial - 0.40) * 6.5, 2.0)) * (0.28h + 0.55h * swirl);
                    // Subtle dark torn tendrils radiating outward into the night sky (no solid pink disc!)
                    half outerRays = (half)(smoothstep(0.32, 0.44, radial) * (1.0 - smoothstep(0.48, 0.94, radial))) * pow(swirl, 1.8h);

                    half3 fireRim = lerp(_AccentColor.rgb * 1.10h, half3(2.35h, 0.22h, 0.14h), coronaTight * 0.55h);
                    half3 rgb = fireRim * saturate(coronaTight * 1.25h + coronaSoft * 0.55h + outerRays * 0.50h);
                    rgb = lerp(rgb, half3(0.002h, 0.001h, 0.002h), voidCore * 0.99h);
                    half a = saturate(voidCore * 0.98h + coronaTight * 0.96h + coronaSoft * 0.52h + outerRays * 0.48h) * _Alpha * input.color.a;
                    return half4(rgb, a);
                }

                // _Mode == 3: Pitch-black abyssal ink mist wisps (inverted PSP_fog01, zero milky pink wash!)
                float2 uv = input.uv;
                half f1 = 1.0h - SAMPLE_TEXTURE2D(_FogTex, sampler_FogTex, uv * float2(1.5, 1.1) + float2(t * 0.042, 0.0)).r;
                half f2 = 1.0h - SAMPLE_TEXTURE2D(_CloudTex, sampler_CloudTex, uv * float2(2.0, 1.4) - float2(t * 0.028, t * 0.014)).r;
                half shape = (half)(sin(uv.x * 3.14159) * smoothstep(0.0, 0.24, uv.y) * (1.0 - smoothstep(0.32, 0.95, uv.y)));
                half mist = pow(saturate(f1 * 0.62h + f2 * 0.50h), 1.65h) * shape;
                // Pitch-obsidian smoke with only a subtle deep blood-red rim glint (never opaque salmon!)
                half3 mistCol = lerp(half3(0.006h, 0.002h, 0.005h), _AccentColor.rgb * 0.14h, pow(mist, 1.5h) * dread);
                return half4(mistCol, mist * 0.58h * _Alpha * input.color.a);
            }
            ENDHLSL
        }
    }
}
