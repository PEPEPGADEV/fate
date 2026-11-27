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
        // Created by ChatGPT/Codex: stock model material transform and backface flag.
        _TexRotation ("UV rotation", Float) = 0
        [HideInInspector] _Cull ("", Float) = 2
        _Scroll ("UV scroll per second", Vector) = (0, 0, 0, 0)
        _ColorTint ("Tint", Color) = (1, 1, 1, 1)
        _Opacity ("Opacity", Float) = 1
        _RimPower ("Ghost rim power", Float) = 2
        _Inner ("Ghost inner amount", Float) = 0.15
        _TexAlpha ("Colour texture alpha is opacity", Float) = 1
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
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _Alpha;
            float4 Vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half4 Frag() : SV_Target { clip(_Alpha - 0.001); return 0; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _MODE_GHOST _MODE_DISSOLVE _MODE_TEXTURED
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);
            float4 _TexScaleOffset, _Scroll, _ColorTint;
            float _Opacity, _RimPower, _Inner, _TexAlpha, _TexRotation, _VfxTime;
            float3 _Tint;
            float _Alpha, _AlphaTestRef;

            // Textures import as sRGB once; undo sRGB decode for raw mask channels.
            float SrgbLinearToGammaChannel(float x)
            {
                x = max(x, 0.0);
                return x <= 0.0031308 ? x * 12.92 : 1.055 * pow(x, 1.0 / 2.4) - 0.055;
            }

            float2 TransformUv(float2 uv)
            {
                // Rotate in Source UV orientation (V-down -> negate angle in Unity V-up) before offset/scroll.
                float sn = sin(-_TexRotation), cs = cos(-_TexRotation);
                float2 p = uv - 0.5;
                uv = float2(cs * p.x - sn * p.y, sn * p.x + cs * p.y) + 0.5;
                return uv * _TexScaleOffset.xy + _TexScaleOffset.zw + float2(_Scroll.x, -_Scroll.y) * _VfxTime;
            }

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; float2 uv : TEXCOORD2; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }

            // Neutral light, as the particles get: half-lambert from the main light plus ambient.
            float3 NeutralLight(float3 n)
            {
                Light l = GetMainLight();
                return l.color * (0.5 + 0.5 * dot(n, l.direction)) * 0.8 + SampleSH(n) * 0.4;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
            #if defined(_MODE_GHOST)
                float rim = pow(1.0 - saturate(abs(dot(n, viewDir))), _RimPower);
                float a = saturate(_Alpha * (_Inner + (1.0 - _Inner) * rim));
                // Premultiplied: the colour glows over the scene, stronger at the silhouette.
                return half4(_Tint * (_Inner + 1.5 * rim) * a, a * 0.6);
            #elif defined(_MODE_DISSOLVE)
                float2 uv = TransformUv(i.uv);
                float noise = SrgbLinearToGammaChannel(SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uv).r);
                clip(noise - _AlphaTestRef - 1e-4);
                float3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
                return half4(c * _Tint * NeutralLight(n), 1.0);
            #else
                float2 uv = TransformUv(i.uv);
                float4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
                float mask = SrgbLinearToGammaChannel(SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uv).r);
                float a = saturate(mask * lerp(1.0, c.a, _TexAlpha) * _Opacity * _Alpha);
                return half4(c.rgb * _ColorTint.rgb * _Tint * NeutralLight(n) * a, a);
            #endif
            }
            ENDHLSL
        }
    }
}
