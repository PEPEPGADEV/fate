// Models drawn by C_OP_RenderModels. Per instance (MaterialPropertyBlock): _Tint (particle colour),
// _Alpha (particle alpha), _AlphaTestRef (dissolve threshold from a material variable).
//   _MODE_GHOST:    stand-in for override materials we do not have (Dota stock): a rim-lit
//                   translucent silhouette in the particle colour (docs/DECISIONS.md).
//   _MODE_DISSOLVE: hero.vfx with F_ALPHA_TEST: base texture, cut where the translucency
//                   texture falls below the threshold.
//   _MODE_TEXTURED: global_lit_simple with F_TRANSLUCENT: colour texture (scrolled with F_SCROLL_UV)
//                   times the translucency texture. Also the model's own materials without an
//                   override (_TexAlpha 0): faded by the particle alpha, as Dota's hero shader
//                   fades a model; the depth pre-pass hides its own back parts.
Shader "Fbt/ParticleModel"
{
    Properties
    {
        _BaseMap ("Color", 2D) = "white" {}
        _MaskMap ("Translucency", 2D) = "white" {}
        _TexScaleOffset ("UV scale, offset", Vector) = (1, 1, 0, 0)
        // Stock model material transform and backface flag.
        _TexRotation ("UV rotation", Float) = 0
        [HideInInspector] _Cull ("", Float) = 2
        _Scroll ("UV scroll per second", Vector) = (0, 0, 0, 0)
        _ColorTint ("Tint", Color) = (1, 1, 1, 1)
        _GlowColor ("Glow Color", Color) = (0, 0, 0, 0)
        _Opacity ("Opacity", Float) = 1
        _RimPower ("Ghost rim power", Float) = 2
        _Inner ("Ghost inner amount", Float) = 0.15
        _TexAlpha ("Colour texture alpha is opacity", Float) = 1
        _SelfIllum ("Self-illuminated", Float) = 0
        _VfxTime ("Effect age", Float) = 0
        [HideInInspector] _SrcBlend ("", Float) = 1
        [HideInInspector] _DstBlend ("", Float) = 10
        [HideInInspector] _ZWrite ("", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        // Depth pre-pass, enabled only for the model's own faded materials (SetShaderPassEnabled).
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ColorMask 0
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _TexScaleOffset;
                float4 _Scroll;
                float4 _ColorTint;
                float _Opacity;
                float _RimPower;
                float _Inner;
                float _TexAlpha;
                float _SelfIllum;
                float _TexRotation;
                float _Cull;
                float _SrcBlend;
                float _DstBlend;
                float _ZWrite;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                return TransformObjectToHClip(v.positionOS.xyz);
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _MODE_GHOST _MODE_DISSOLVE _MODE_TEXTURED
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #if !defined(_MODE_GHOST)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #endif

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _TexScaleOffset;
                float4 _Scroll;
                float4 _ColorTint;
                float _Opacity;
                float _RimPower;
                float _Inner;
                float _TexAlpha;
                float _SelfIllum;
                float _TexRotation;
                float _Cull;
                float _SrcBlend;
                float _DstBlend;
                float _ZWrite;
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Tint)
                UNITY_DEFINE_INSTANCED_PROP(float4, _GlowColor)
                UNITY_DEFINE_INSTANCED_PROP(float, _Alpha)
                UNITY_DEFINE_INSTANCED_PROP(float, _AlphaTestRef)
                UNITY_DEFINE_INSTANCED_PROP(float, _VfxTime)
            UNITY_INSTANCING_BUFFER_END(Props)

            #if !defined(_MODE_GHOST)
            // Textures import as sRGB once; undo sRGB decode for raw mask channels.
            float SrgbLinearToGammaChannel(float x)
            {
                x = max(x, 0.0);
                return x <= 0.0031308 ? x * 12.92 : 1.055 * pow(x, 1.0 / 2.4) - 0.055;
            }

            float2 TransformUv(float2 uv, float vfxTime)
            {
                // Rotate in Source UV orientation (V-down -> negate angle in Unity V-up) before offset/scroll.
                if (_TexRotation != 0.0)
                {
                    float sn = sin(-_TexRotation), cs = cos(-_TexRotation);
                    float2 p = uv - 0.5;
                    uv = float2(cs * p.x - sn * p.y, sn * p.x + cs * p.y) + 0.5;
                }
                return uv * _TexScaleOffset.xy + _TexScaleOffset.zw + float2(_Scroll.x, -_Scroll.y) * vfxTime;
            }
            #endif

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            #if !defined(_MODE_GHOST)
                float2 uv : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionWS = pos.positionWS;
                o.positionCS = pos.positionCS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            #if !defined(_MODE_GHOST)
                o.uv = TransformUv(v.uv, UNITY_ACCESS_INSTANCED_PROP(Props, _VfxTime));
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
            #endif
                return o;
            }

            #if !defined(_MODE_GHOST)
            // Unshadowed lighting for additive VFX spheres (Blend One One) where shadows/fog would darken or wash out glow.
            float3 NeutralLight(float3 n)
            {
                Light l = GetMainLight();
                return l.color * saturate(dot(n, l.direction)) + SampleSH(n);
            }

            // Match HeroLitTwoSided / HeroTranslucent 1-to-1 across day/sunset/night/dawn (shadows, night lights, fog).
            half3 LitHeroPBR(Varyings i, float3 n, half3 albedo, half3 emission, half alpha)
            {
                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = 0.0h;
                surfaceData.specular = half3(0.0h, 0.0h, 0.0h);
                surfaceData.smoothness = 0.0h;
                surfaceData.normalTS = half3(0.0h, 0.0h, 1.0h);
                surfaceData.emission = emission;
                surfaceData.occlusion = 1.0h;
                surfaceData.alpha = alpha;

                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                inputData.fogCoord = InitializeInputDataFog(float4(i.positionWS, 1.0), i.fogFactor);
                inputData.bakedGI = SampleSH(n);
                inputData.shadowMask = half4(1.0h, 1.0h, 1.0h, 1.0h);

                half4 col = UniversalFragmentPBR(inputData, surfaceData);
                return MixFog(col.rgb, inputData.fogCoord);
            }
            #endif

            half4 Frag(Varyings i, FRONT_FACE_TYPE frontFace : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 tint = UNITY_ACCESS_INSTANCED_PROP(Props, _Tint).rgb;
                float alpha = UNITY_ACCESS_INSTANCED_PROP(Props, _Alpha);
                float3 n = NormalizeNormalPerPixel(IS_FRONT_VFACE(frontFace, i.normalWS, -i.normalWS));
            #if defined(_MODE_GHOST)
                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                float rim = pow(1.0 - saturate(abs(dot(n, viewDir))), _RimPower);
                float a = saturate(alpha * (_Inner + (1.0 - _Inner) * rim));
                // Premultiplied: the colour glows over the scene, stronger at the silhouette.
                return half4(tint * (_Inner + 1.5 * rim) * a, a * 0.6);
            #elif defined(_MODE_DISSOLVE)
                float noise = SrgbLinearToGammaChannel(SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, i.uv).r);
                float alphaTestRef = UNITY_ACCESS_INSTANCED_PROP(Props, _AlphaTestRef);
                clip(noise - alphaTestRef - 1e-4);
                half3 c = (half3)(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _ColorTint.rgb);
                if (abs(_DstBlend - 1.0) < 0.5)
                {
                    float a = saturate(noise * saturate((noise - alphaTestRef) * 8.0) * _Opacity * alpha);
                    float3 lit = lerp(NeutralLight(n), 1.0, _SelfIllum);
                    return half4((half3)(c * tint * lit * a), (half)a);
                }
                half3 rgb = LitHeroPBR(i, n, c * (half3)tint, half3(0.0h, 0.0h, 0.0h), 1.0h);
                return half4(rgb, 1.0h);
            #else
                float4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                float mask = SrgbLinearToGammaChannel(SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, i.uv).r);
                float a = saturate(mask * lerp(1.0, c.a, _TexAlpha) * _Opacity * alpha);
                float3 albedo = c.rgb * _ColorTint.rgb * tint;
                float3 glowRgb = 0.0;
                float4 glow = UNITY_ACCESS_INSTANCED_PROP(Props, _GlowColor);
                if (glow.a > 0.001)
                {
                    float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                    float rim = pow(1.0 - saturate(abs(dot(n, viewDir))), 2.5);
                    glowRgb = glow.rgb * glow.a * (0.06 + 1.20 * rim);
                }
                float3 rgb;
                if (abs(_DstBlend - 1.0) < 0.5)
                    rgb = albedo * lerp(NeutralLight(n), 1.0, _SelfIllum) + glowRgb;
                else
                    rgb = LitHeroPBR(i, n, (half3)albedo, (half3)glowRgb, (half)a);
                return half4(rgb * a, a);
            #endif
            }
            ENDHLSL
        }
    }
}
