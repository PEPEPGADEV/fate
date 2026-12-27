// Heaven's Feel Matou Crest Worm shader for Dark Sakura Stage 4 lethal-save morph:
// Glossy dark obsidian-plum segmented chitin carapace (reads clearly on asphalt, concrete & night),
// razor-thin glowing HDR crimson inter-segment Grail veins & eyes (vertex color R = pure emissive eyes/tips,
// G = chitin plate ridge, B = inter-segment seam glow), stylized wet Fresnel rim,
// and crisp outer golden-crimson rim sheen during the 0.5 s invulnerability window.
Shader "Fbt/DarkSakuraWorm"
{
    Properties
    {
        _BodyColor ("Chitin Base", Color) = (0.045, 0.018, 0.042, 1.0)
        _RidgeColor ("Chitin Plate Highlight", Color) = (0.145, 0.058, 0.115, 1.0)
        _VeinColor ("Grail Vein / Eye HDR", Color) = (1.85, 0.06, 0.12, 1.0)
        _RimColor ("Fresnel Rim", Color) = (0.78, 0.10, 0.22, 1.0)
        _InvulnColor ("Invuln Rim HDR", Color) = (2.10, 1.48, 0.42, 1.0)
        _Invuln ("Invuln Factor", Range(0, 1)) = 0.0
        _Phase ("Anim Phase", Float) = 0.0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+5" "RenderType" = "Opaque" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BodyColor;
                half4 _RidgeColor;
                half4 _VeinColor;
                half4 _RimColor;
                half4 _InvulnColor;
                half _Invuln;
                half _Phase;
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

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs nrm = GetVertexNormalInputs(input.normalOS);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.normalWS = nrm.normalWS;
                output.uv = input.uv;
                output.color = (half4)input.color;
                output.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                if (dot(n, v) < 0.0) n = -n;

                Light mainLight = GetMainLight();
                float3 l = normalize(mainLight.direction);
                float ndl = saturate(dot(n, l) * 0.62 + 0.38);
                float3 h = normalize(l + v);
                float spec = pow(saturate(dot(n, h)), 36.0);
                float ndv = saturate(dot(n, v));

                // Sharp exoskeleton segment plate banding along body length (uv.y)
                float plateBand = sin(input.uv.y * 56.0);
                float plateHighlight = smoothstep(-0.15, 0.85, plateBand);
                float grooveMask = smoothstep(0.84, 0.99, -plateBand); // Thin recessed groove between chitin plates

                half ridgeMask = saturate(input.color.g * 0.65h + (half)(plateHighlight * 0.45));
                half3 albedo = lerp(_BodyColor.rgb, _RidgeColor.rgb, ridgeMask);
                // Darken inter-segment grooves so armor plates look deeply sculpted
                albedo *= (half)(1.0 - grooveMask * 0.55);

                // Controlled ambient + directional lighting + wet chitin specular
                half3 ambient = max(SampleSH(n) * 0.55h, half3(0.24h, 0.17h, 0.25h));
                half3 lit = albedo * (ambient + (half3)mainLight.color * (half)(ndl * 1.05));
                half3 specCol = lerp(half3(0.85h, 0.36h, 0.52h), half3(1.0h, 0.84h, 0.48h), _Invuln);
                lit += specCol * (half)(spec * (0.48 + plateHighlight * 0.32));

                // Thin pulsing crimson Grail energy ONLY inside inter-segment seams + eyes/tips (vertex color R)
                float pulse = 0.72 + 0.28 * sin(_Phase * 6.0 - input.uv.y * 14.0);
                float seamGlow = grooveMask * (float)input.color.b * 0.42;
                float emissiveMask = saturate((float)input.color.r + seamGlow);
                lit += _VeinColor.rgb * (half)(emissiveMask * pulse);

                // Crisp outer Fresnel silhouette rim (dark crimson normally, sharp golden-crimson border during 0.5 s invuln)
                float bodyFresnel = pow(1.0 - ndv, 2.8);
                float invulnRim = pow(1.0 - ndv, 3.6);
                lit += _RimColor.rgb * (half)(bodyFresnel * 0.72 * (1.0 - _Invuln * 0.45));
                lit += _InvulnColor.rgb * (half)(invulnRim * 1.55 * _Invuln);

                lit = MixFog(lit, input.fogFactor);
                return half4(lit, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 nrmWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, nrmWS, _LightDirection));
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
