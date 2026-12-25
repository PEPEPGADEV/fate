// A street prop in Lancelot's power: black metal-like skin with red veins that crawl over it in the space of the mesh.
Shader "Fbt/LancelotProp"
{
    Properties
    {
        _BaseMap ("Own texture", 2D) = "white" {}
        _Cutoff ("Alpha Cutoff", Float) = 0
        _Dark ("Dark", Color) = (0.030, 0.022, 0.028, 1)
        _Worn ("Worn", Color) = (0.115, 0.085, 0.095, 1)
        _Vein ("Vein", Color) = (1.0, 0.035, 0.03, 1)
        _VeinPower ("Vein Power", Float) = 2.4
        _VeinSize ("Metres between veins", Float) = 0.42
        _VeinWidth ("Vein width", Float) = 0.030
        _Hot ("Burns whole", Range(0, 1)) = 0
        _Leaves ("Leaf cards that face the camera", Float) = 0
        [HideInInspector] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Assets/Fbt/View/Map/Shaders/FbtMapCommon.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _Dark;
                half4 _Worn;
                half4 _Vein;
                float _Cutoff;
                float _VeinPower;
                float _VeinSize;
                float _VeinWidth;
                float _Hot;
                float _Leaves;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float2 corner : TEXCOORD1; float4 card : TEXCOORD2; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float3 uvFog : TEXCOORD3;
            };

            float3 Placed(Attributes v)
            {
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                // The map keeps a leaf card as one point and its corner; falling petals stay on the map.
                float2 corner = v.corner * (_Leaves * step(v.card.w, 0.5));
                return p + UNITY_MATRIX_V[0].xyz * corner.x + UNITY_MATRIX_V[1].xyz * corner.y;
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = Placed(v);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionOS = v.positionOS.xyz;
                o.uvFog = float3(v.uv, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            float3 Hash(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            // Distance to the border between the cells around the point: the borders are the veins.
            float Border(float3 p)
            {
                float3 cell = floor(p), f = p - cell;
                float first = 8, second = 8;
                for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                for (int z = -1; z <= 1; z++)
                {
                    float3 o = float3(x, y, z);
                    float d = length(o + Hash(cell + o) - f);
                    if (d < first) { second = first; first = d; }
                    else second = min(second, d);
                }
                return second - first;
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                half4 own = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uvFog.xy);
                clip(own.a - _Cutoff);
                float3 n = normalize(i.normalWS) * (front || _Leaves > 0.5 ? 1 : -1);
                float3 p = i.positionOS / _VeinSize;
                p += 0.22 * sin(p.yzx * 3.1 + 1.7) + 0.09 * sin(p.zxy * 7.3);
                float line0 = Border(p);
                float aa = fwidth(line0);
                float thin = _VeinWidth * (0.55 + 0.45 * sin(p.x * 1.3 + p.y * 0.9 + p.z * 1.7));
                float vein = 1 - smoothstep(thin, thin + max(aa, 0.03), line0);
                float halo = exp(-line0 * 9);
                // A beat of blood runs along the thing.
                float beat = 0.62 + 0.38 * sin(_Time.y * 5.2 - dot(i.positionOS, float3(1.4, 2.2, 1.4)));
                half lum = dot(own.rgb, half3(0.3, 0.59, 0.11));
                half3 albedo = lerp(_Dark.rgb, _Worn.rgb, lum * lum);
                float3 view = normalize(GetWorldSpaceViewDir(i.positionWS));
                float rim = pow(1 - saturate(dot(n, view)), 3);
                // Not every vein is swollen: some only smoulder.
                float swell = 0.35 + 0.65 * smoothstep(-0.3, 0.6, sin(p.x * 0.9 - p.y * 1.4 + p.z * 1.1));
                half3 glow = _Vein.rgb * (vein * beat * swell * _VeinPower + halo * 0.12 * beat + rim * 0.12);
                // On leaves the light sits in their own pattern.
                glow = lerp(glow, _Vein.rgb * (own.g * 0.42 + rim * 0.06) * swell * beat, _Leaves);
                glow = lerp(glow, _Vein.rgb * _VeinPower * (0.75 + 0.25 * beat), _Hot);
                // The map puts its own lights out in the fog of war; the veins belong to him and burn there too.
                half4 lit = FbtLitMatte(i.positionWS, n, i.positionCS, albedo, half3(0, 0, 0), i.uvFog.z);
                return half4(lit.rgb + glow, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _Dark;
                half4 _Worn;
                half4 _Vein;
                float _Cutoff;
                float _VeinPower;
                float _VeinSize;
                float _VeinWidth;
                float _Hot;
                float _Leaves;
            CBUFFER_END
            float3 _LightDirection;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float2 corner : TEXCOORD1; float4 card : TEXCOORD2; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            float3 Placed(Attributes v)
            {
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                // The map keeps a leaf card as one point and its corner; falling petals stay on the map.
                float2 corner = v.corner * (_Leaves * step(v.card.w, 0.5));
                return p + UNITY_MATRIX_V[0].xyz * corner.x + UNITY_MATRIX_V[1].xyz * corner.y;
            }

            Varyings ShadowVert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformWorldToHClip(ApplyShadowBias(Placed(v), TransformObjectToWorldNormal(v.normalOS), _LightDirection));
                o.uv = v.uv;
                return o;
            }
            half4 ShadowFrag(Varyings i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }
}