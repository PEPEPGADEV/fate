// Volumetric 3D Heaven's Feel shadow tendrils wrapping and devouring Fuyuki buildings in Angra Mainyu Phase 3.
// Solid ZWrite-On obsidian flesh with sculpted muscular ridges, wet specular sheen, razor-sharp backlit HDR crimson
// Fresnel rim, and animated blood-artery veins racing from the boiling mud up to the clawing tips.
Shader "Fbt/Vfx/AngraDevourTendril"
{
    Properties
    {
        _PrimaryColor ("Obsidian Flesh", Color) = (0.012, 0.003, 0.009, 1.0)
        _AccentColor ("Crimson Rim & Veins", Color) = (2.35, 0.042, 0.068, 1.0)
        _CoreGlow ("Deep Vein Core", Color) = (0.65, 0.012, 0.028, 1.0)
        _Pulse ("Pulse", Range(0, 2)) = 1.0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+12" "RenderType" = "Opaque" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_FbtFowTex);
            SAMPLER(sampler_FbtFowTex);
            float4 _FbtFowBounds;
            float4 _FbtFowTexelSize;
            half4 _FbtFowColor;
            float _FbtFowEnabled;

            CBUFFER_START(UnityPerMaterial)
                half4 _PrimaryColor;
                half4 _AccentColor;
                half4 _CoreGlow;
                half _Pulse;
            CBUFFER_END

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
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 color : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 41.23);
                return frac(p.x * p.y);
            }

            float Noise2(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash21(i), Hash21(i + float2(1.0, 0.0)), f.x),
                    lerp(Hash21(i + float2(0.0, 1.0)), Hash21(i + float2(1.0, 1.0)), f.x),
                    f.y);
            }

            float SampleFowVis(float3 posWS)
            {
                if (_FbtFowEnabled < 0.5) return 1.0;
                float2 fowUV = saturate((posWS.xz * 100.0 - _FbtFowBounds.xy) * _FbtFowBounds.zw);
                float vis = SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, fowUV, 0).r;
                return smoothstep(0.08, 0.92, vis);
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.color = (half4)v.color;
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float ang = i.uv.x * 6.2831853;
                float len = i.uv.y; // 0 = mud root base, 1 = sharp claw tip
                float devourProg = i.color.r;
                float seed = i.color.g * 19.3;
                float tipBoost = i.color.b;

                float3 nWS = normalize(i.normalWS);
                float3 vWS = normalize(_WorldSpaceCameraPos - i.positionWS);
                if (dot(nWS, vWS) < 0.0) nWS = -nWS;

                // Twisted muscular striations & wet Grail slime organic variation along the tentacle spine
                float twist = ang + len * 10.5 - t * 2.2 + seed;
                float ridge = 0.5 + 0.5 * sin(twist * 2.0 + sin(len * 18.0 - t * 3.1) * 0.7);
                float slimeNoise = Noise2(float2(i.uv.x * 5.0 + seed, len * 9.0 - t * 0.95));

                // Subtle sky/eclipse top-key + wet dark-crimson specular sheen matching angra_grail.fbx!
                float topKey = saturate(nWS.y * 0.55 + 0.45);
                float3 keyDir = normalize(float3(0.32, 0.84, -0.44));
                float3 halfVec = normalize(keyDir + vWS);
                float spec = pow(saturate(dot(nWS, halfVec)), 28.0) * (0.40 + 0.60 * ridge);

                // Razor-sharp Heaven's Feel backlit crimson Fresnel contour (keeps 85% of the tube glossy jet-black!)
                float ndotv = saturate(dot(nWS, vWS));
                float fresnel = pow(1.0 - ndotv, 3.65);
                float rimMask = smoothstep(0.24, 0.94, fresnel);

                // Two crisp thin blood-crimson curse veins spiraling along the obsidian muscle
                float veinWaveA = abs(sin(ang * 1.0 + len * 7.0 - t * 1.75 + seed + slimeNoise * 0.85));
                float veinWaveB = abs(sin(ang * 2.0 - len * 10.5 + t * 2.20 + seed * 1.7));
                float veinA = 1.0 - smoothstep(0.008, 0.052, veinWaveA);
                float veinB = (1.0 - smoothstep(0.006, 0.040, veinWaveB)) * 0.55;
                float pulseFlow = 0.65 + 0.35 * sin(len * 9.0 - t * 4.0 + seed);
                float veins = saturate(veinA + veinB) * pulseFlow * (0.45 + 0.55 * devourProg);

                // Concentrated crimson flare only at the very mud-eruption root & razor claw tip
                float rootHeat = (1.0 - smoothstep(0.0, 0.09, len)) * (0.45 + 0.55 * slimeNoise);
                float tipFlare = smoothstep(0.84, 0.99, len) * (0.45 + 0.55 * tipBoost);

                half3 flesh = _PrimaryColor.rgb * (half)(0.55 + 0.65 * topKey + 0.45 * ridge);
                half3 wetSpec = half3(0.28h, 0.032h, 0.055h) * (half)spec;
                half3 crimsonGlow = _AccentColor.rgb * (half)((rimMask * (0.62 + 0.25 * pulseFlow) + veins * 0.72 + tipFlare * 0.58 + rootHeat * 0.38) * _Pulse);
                half3 subCore = _CoreGlow.rgb * (half)(ridge * 0.20 * (0.35 + 0.65 * devourProg));

                half3 rgb = flesh + wetSpec + subCore + crimsonGlow;
                rgb = MixFog(rgb, i.fogFactor);

                // Keep tendrils visible with subtle atmospheric shroud in distant Fog of War so citywide devour reads!
                float fowVis = SampleFowVis(i.positionWS);
                if (_FbtFowEnabled >= 0.5)
                {
                    float keepVis = lerp(0.52, 1.0, fowVis);
                    rgb = lerp(_FbtFowColor.rgb * 0.65h, rgb, (half)keepVis);
                }

                return half4(rgb, 1.0h);
            }
            ENDHLSL
        }
    }
}
