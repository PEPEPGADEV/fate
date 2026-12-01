Shader "Fbt/ShinAura"
{
    Properties
    {
        [HDR] _CoreColor ("Core Color", Color) = (3.4, 2.75, 1.05, 1)
        [HDR] _MidColor ("Mid Color", Color) = (2.7, 1.32, 0.06, 1)
        [HDR] _OuterColor ("Outer Color", Color) = (1.65, 0.34, 0.01, 1)
        _Intensity ("Intensity", Range(0.0, 4.0)) = 1.0
        _Phase ("Phase", Float) = 0.0
        _Extrude ("Hull Extrude", Float) = 0.016
        _NoiseAmp ("Flame Displacement", Float) = 0.036
        _ScrollSpeed ("Scroll Speed", Float) = 1.2
        _RimPower ("Rim Power", Float) = 2.4
        _Mode ("Mode (0=Body, 1=Ground)", Float) = 0.0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+40" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        // Pass 0: Inverted-hull alpha-blended deep fiery orange flame contour hugging Vespa's live 3D body.
        // Uses object-space coordinates so running causes zero world-space swimming.
        Pass
        {
            Name "ShinBodyOuter"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Front

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float4 _MidColor;
                float4 _OuterColor;
                float _Intensity;
                float _Phase;
                float _Extrude;
                float _NoiseAmp;
                float _ScrollSpeed;
                float _RimPower;
                float _Mode;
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
                float3 positionOS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
            };

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float Noise3D(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(lerp(Hash31(i + float3(0,0,0)), Hash31(i + float3(1,0,0)), f.x),
                         lerp(Hash31(i + float3(0,1,0)), Hash31(i + float3(1,1,0)), f.x), f.y),
                    lerp(lerp(Hash31(i + float3(0,0,1)), Hash31(i + float3(1,0,1)), f.x),
                         lerp(Hash31(i + float3(0,1,1)), Hash31(i + float3(1,1,1)), f.x), f.y),
                    f.z);
            }

            float Fbm3D(float3 p)
            {
                float v = 0.0;
                v += 0.55 * Noise3D(p);
                v += 0.30 * Noise3D(p * 2.07 + float3(3.1, 1.7, 5.3));
                v += 0.15 * Noise3D(p * 4.13 + float3(7.4, 2.9, 1.2));
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                if (_Mode > 0.5)
                {
                    OUT.positionCS = float4(0, 0, -2, 1);
                    OUT.positionOS = 0;
                    OUT.normalWS = float3(0, 1, 0);
                    OUT.viewDirWS = float3(0, 0, 1);
                    return OUT;
                }

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nrmWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                float3 flowPos = IN.positionOS.xyz * float3(4.2, 1.8, 4.2) - float3(0.0, _Phase * _ScrollSpeed, 0.0);
                float n = Noise3D(flowPos);
                float n2 = Noise3D(flowPos * 2.2 + float3(2.4, 5.1, 1.3));
                float flameLift = pow(saturate(n * 0.65 + n2 * 0.35), 1.35);

                float3 displacedWS = posWS + nrmWS * (_Extrude + flameLift * _NoiseAmp)
                    + float3(0.0, flameLift * _NoiseAmp * 2.2, 0.0);

                OUT.positionOS = IN.positionOS.xyz;
                OUT.positionCS = TransformWorldToHClip(displacedWS);
                OUT.normalWS = nrmWS;
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(displacedWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                if (_Mode > 0.5) discard;
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);
                float ndotv = saturate(abs(dot(n, v)));
                float edgeSoft = smoothstep(0.02, 0.55, ndotv);

                float3 p = IN.positionOS * float3(4.5, 1.7, 4.5) - float3(0.0, _Phase * (_ScrollSpeed * 1.1), 0.0);
                float f = Fbm3D(p);
                float flame = pow(smoothstep(0.26, 0.86, f), 1.45);
                float pulse = 0.90 + 0.10 * sin(_Phase * 2.2 + IN.positionOS.y * 2.6);

                float3 col = lerp(_OuterColor.rgb, _MidColor.rgb, smoothstep(0.22, 0.76, f));
                col = lerp(col, _CoreColor.rgb * 0.72, smoothstep(0.76, 0.98, f));
                float alpha = saturate(edgeSoft * (0.16 + 0.84 * flame) * pulse * 0.82 * _Intensity);
                return half4(col, alpha);
            }
            ENDHLSL
        }

        // Pass 1: Crisp additive golden-yellow Fresnel rim hugging Vespa's coat/shoulders/limbs (Mode 0)
        // OR warm fiery pulsing ground halo under Vespa's feet (Mode 1).
        Pass
        {
            Name "ShinBodyInnerAndGround"
            Blend SrcAlpha One
            BlendOp Add
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float4 _MidColor;
                float4 _OuterColor;
                float _Intensity;
                float _Phase;
                float _Extrude;
                float _NoiseAmp;
                float _ScrollSpeed;
                float _RimPower;
                float _Mode;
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
                float3 positionOS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
            };

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float Noise3D(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(lerp(Hash31(i + float3(0,0,0)), Hash31(i + float3(1,0,0)), f.x),
                         lerp(Hash31(i + float3(0,1,0)), Hash31(i + float3(1,1,0)), f.x), f.y),
                    lerp(lerp(Hash31(i + float3(0,0,1)), Hash31(i + float3(1,0,1)), f.x),
                         lerp(Hash31(i + float3(0,1,1)), Hash31(i + float3(1,1,1)), f.x), f.y),
                    f.z);
            }

            float Fbm3D(float3 p)
            {
                float v = 0.0;
                v += 0.55 * Noise3D(p);
                v += 0.30 * Noise3D(p * 2.07 + float3(3.1, 1.7, 5.3));
                v += 0.15 * Noise3D(p * 4.13 + float3(7.4, 2.9, 1.2));
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nrmWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                if (_Mode < 0.5)
                {
                    float3 flowPos = IN.positionOS.xyz * float3(4.0, 2.2, 4.0) - float3(0.0, _Phase * _ScrollSpeed, 0.0);
                    float n = Noise3D(flowPos);
                    posWS += nrmWS * (0.004 + n * 0.009);
                }
                OUT.positionOS = IN.positionOS.xyz;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = nrmWS;
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                if (_Mode > 0.5)
                {
                    float2 c = IN.uv * 2.0 - 1.0;
                    float r = length(c);
                    float ang = atan2(c.y, c.x);
                    float3 np = float3(cos(ang) * 2.4, sin(ang) * 2.4, r * 3.5 - _Phase * 0.85);
                    float f = Fbm3D(np);
                    float ring = exp(-pow((r - 0.52) * 4.4, 2.0));
                    float ring2 = exp(-pow((r - 0.30) * 5.2, 2.0)) * 0.50;
                    float inner = smoothstep(0.88, 0.05, r) * 0.25;
                    float pulse = 0.90 + 0.10 * sin(_Phase * 2.0);
                    float a = saturate((ring * 0.88 + ring2 + inner) * (0.65 + 0.55 * f) * pulse)
                        * smoothstep(0.95, 0.68, r) * _Intensity;
                    float3 col = lerp(_OuterColor.rgb, _MidColor.rgb, saturate(ring * 1.15 + f * 0.35));
                    col = lerp(col, _CoreColor.rgb, smoothstep(0.68, 1.0, ring * (0.7 + 0.5 * f)));
                    return half4(col * a, a);
                }

                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);
                float ndotv = saturate(abs(dot(n, v)));
                float rim = pow(1.0 - ndotv, _RimPower);

                float3 p = IN.positionOS * float3(4.2, 2.2, 4.2) - float3(0.0, _Phase * (_ScrollSpeed * 1.25), 0.0);
                float f = Fbm3D(p);
                float flow = 0.45 + 0.85 * smoothstep(0.28, 0.84, f);
                float pulse = 0.91 + 0.09 * sin(_Phase * 2.3 + IN.positionOS.y * 2.8);

                float3 col = lerp(_OuterColor.rgb * 1.3, _MidColor.rgb, smoothstep(0.15, 0.60, rim * flow));
                col = lerp(col, _CoreColor.rgb, smoothstep(0.60, 0.95, rim * flow));
                float a = saturate((0.03 + rim * 1.15) * flow * pulse) * _Intensity;
                return half4(col * a, a);
            }
            ENDHLSL
        }
    }
}
