// Opaque URP cross-section shader for Sticky Fingers 3D character zipper splits (BrunoBodyZipperVfx / MeshBisector):
// Renders a deep parallax-raymarched dark-indigo ribbed JoJo pocket dimension inside the character's sliced body
// (zero gore), bordered by a crisp black manga ink rim & electric sapphire seam energy directly behind the 3D gold teeth.
Shader "Fbt/BrunoZipperCutCap"
{
    Properties
    {
        _VoidDeepColor ("Void Abyss Color", Color) = (0.003, 0.004, 0.018, 1)
        _VoidWallColor ("Void Ribbed Wall Color", Color) = (0.058, 0.082, 0.305, 1)
        _VoidNebulaColor ("Void Sapphire Mist Color", Color) = (0.08, 0.32, 0.96, 1)
        _VoidVioletColor ("Void Deep Violet Color", Color) = (0.32, 0.10, 0.76, 1)
        [HDR] _EdgeEnergyColor ("Zip Rim Energy Color", Color) = (0.24, 0.72, 2.35, 1)
        _Phase ("Animation Phase", Float) = 0.0
        _GlowIntensity ("Seam Energy Intensity", Range(0.0, 2.5)) = 0.78
        _DepthScale ("Interior Depth Scale", Range(0.2, 2.5)) = 1.25
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
            "RenderType" = "Opaque"
        }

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
                float4 _VoidDeepColor;
                float4 _VoidWallColor;
                float4 _VoidNebulaColor;
                float4 _VoidVioletColor;
                float4 _EdgeEnergyColor;
                float _Phase;
                float _GlowIntensity;
                float _DepthScale;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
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

            float Fbm2D(float2 p)
            {
                float v = 0.56 * Noise2D(p);
                v += 0.29 * Noise2D(p * 2.13 + float2(4.7, -3.1));
                v += 0.15 * Noise2D(p * 4.31 + float2(-2.9, 6.3));
                return v;
            }

            float StarField(float2 p, float density, float phase, float size)
            {
                float2 cell = floor(p);
                float2 f = frac(p) - 0.5;
                float rnd = Hash21(cell);
                if (rnd < density) return 0.0;
                float2 off = float2(Hash21(cell + 17.1), Hash21(cell + 43.7)) - 0.5;
                float d = length(f - off * 0.52);
                float twinkle = 0.55 + 0.45 * sin(phase * (2.6 + rnd * 5.2) + rnd * 39.0);
                return smoothstep(size, size * 0.10, d) * twinkle;
            }

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                OUT.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return OUT;
            }

            half4 Frag(Varyings IN, FRONT_FACE_TYPE frontFace : FRONT_FACE_SEMANTIC) : SV_Target
            {
                // Inner lining behind single-sided sliced meshes: pitch-dark pocket-dimension backdrop
                if (IN.color.g > 0.5h)
                {
                    half3 innerCol = half3(0.006h, 0.008h, 0.028h);
                    return half4(MixFog(innerCol, InitializeInputDataFog(float4(IN.positionWS, 1.0), IN.fogFactor)), 1.0h);
                }

                float3 nWS = NormalizeNormalPerPixel(IS_FRONT_VFACE(frontFace, IN.normalWS, -IN.normalWS));
                float3 viewWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);

                // Exact world-space tangent basis aligned to cut-plane meter UVs (follows any rotating/tilting half!)
                float3 dp1 = ddx(IN.positionWS);
                float3 dp2 = ddy(IN.positionWS);
                float2 duv1 = ddx(IN.uv);
                float2 duv2 = ddy(IN.uv);
                float det = duv1.x * duv2.y - duv1.y * duv2.x;
                float3 tWS, bWS;
                if (abs(det) > 1e-8)
                {
                    float invDet = 1.0 / det;
                    tWS = normalize((dp1 * duv2.y - dp2 * duv1.y) * invDet);
                    bWS = normalize((dp2 * duv1.x - dp1 * duv2.x) * invDet);
                }
                else
                {
                    float3 upRef = abs(nWS.y) < 0.92 ? float3(0.0, 1.0, 0.0) : float3(1.0, 0.0, 0.0);
                    tWS = normalize(cross(upRef, nWS));
                    bWS = cross(nWS, tWS);
                }

                float vT = dot(viewWS, tWS);
                float vB = dot(viewWS, bWS);
                float vN = max(0.32, abs(dot(viewWS, nWS)));
                float2 pDir = float2(vT, vB) / vN;
                float pLen = length(pDir);
                if (pLen > 1.75) pDir *= (1.75 / pLen);

                // uv = centered meters on cut face; color.r = boundary edgeMask (1 on skin rim -> 0 inside); color.b = loop radius (m)
                float2 surfM = IN.uv;
                float edgeMask = saturate((float)IN.color.r);
                float radiusM = max(0.06, (float)IN.color.b);
                float maxDepth = radiusM * 2.6 * _DepthScale;

                // 16-step continuous 3D parallax raymarch plunging deep inside the hollow sliced torso/limb!
                float r0 = max(length(surfM) / radiusM, edgeMask * 0.94);
                float prevD = 0.0;
                float prevR = r0;
                float hitD = -1.0;
                float2 hitQ = surfM;

                [unroll]
                for (int i = 1; i <= 16; i++)
                {
                    float t = i / 16.0;
                    float d = maxDepth * (t * t * 0.55 + t * 0.45);
                    float2 q = surfM - pDir * d;
                    float funnel = 1.0 / (1.0 + d / max(0.16, radiusM * 1.8));
                    float r = length(q) / max(0.03, radiusM * funnel);
                    r = lerp(max(r, edgeMask), r, saturate(d / max(0.025, radiusM * 0.30)));
                    if (hitD < 0.0 && r >= 1.0)
                    {
                        float fHit = saturate((1.0 - prevR) / max(1e-4, r - prevR));
                        hitD = lerp(prevD, d, fHit);
                        hitQ = surfM - pDir * hitD;
                    }
                    prevD = d;
                    prevR = r;
                }

                // Deep dark cosmic pocket-dimension core inside the body!
                float2 cMid  = surfM - pDir * (radiusM * 1.9 * _DepthScale);
                float2 cDeep = surfM - pDir * (radiusM * 3.8 * _DepthScale);
                float n1 = Fbm2D(cMid * 9.5 + float2(_Phase * 0.25, -_Phase * 0.18));
                float n2 = Fbm2D(cMid * 16.5 + float2(n1 * 1.5 - _Phase * 0.32, n1 * 1.1 + _Phase * 0.22));
                float cloud = smoothstep(0.34, 0.84, n2);
                float filament = pow(saturate(1.0 - abs(n2 * 2.0 - 1.0)), 3.8);

                float3 abyssCol = _VoidDeepColor.rgb;
                abyssCol += _VoidVioletColor.rgb * cloud * 0.48;
                abyssCol += _VoidNebulaColor.rgb * (cloud * 0.34 + filament * 0.95);

                float sNear = StarField(cMid  * 19.0 + float2(3.1, 7.4), 0.78, _Phase * 1.8, 0.17);
                float sFar  = StarField(cDeep * 28.0 + float2(9.2, 2.5), 0.72, _Phase * 1.2, 0.14);
                abyssCol += float3(2.4, 1.85, 0.68) * sNear * 1.15 + float3(0.45, 1.20, 2.55) * sFar * 1.05;

                float3 col = abyssCol;
                if (hitD >= 0.0)
                {
                    float dn = saturate(hitD / max(0.05, maxDepth));
                    float depthAtten = exp(-dn * 2.05);
                    // High-contrast JoJo dark-indigo manga ribbing descending inside the body
                    float fineRib = smoothstep(-0.18, 0.58, sin(dn * 28.0));
                    float ang = atan2(hitQ.y, hitQ.x);
                    float flute = 0.84 + 0.16 * sin(ang * 12.0);

                    float3 wallNear = lerp(_VoidWallColor.rgb * 0.35, _VoidWallColor.rgb * 1.45, fineRib) * flute;
                    float3 wallCol = lerp(_VoidDeepColor.rgb * 1.4, wallNear, depthAtten);

                    // 3 crisp glowing nested depth contour rings descending inside the hollow torso!
                    float ringGlow = 0.0;
                    float ringFrac[3] = { 0.18, 0.44, 0.72 };
                    [unroll]
                    for (int k = 0; k < 3; k++)
                    {
                        float rf = ringFrac[k];
                        float band = exp(-pow((dn - rf) / 0.036, 2.0));
                        ringGlow += band * exp(-rf * 1.45) * (0.72 + 0.28 * sin(_Phase * 2.5 - k * 1.7));
                    }
                    wallCol += lerp(_EdgeEnergyColor.rgb * 0.48, _VoidVioletColor.rgb * 1.5, dn) * ringGlow * 0.78;

                    float overhangAo = lerp(0.22, 1.0, smoothstep(0.0, 0.14, dn));
                    wallCol *= overhangAo;

                    float toAbyss = smoothstep(0.48, 0.92, dn);
                    col = lerp(wallCol, abyssCol, toAbyss);
                }

                // Crisp dark manga ink bevel + tight electric sapphire seam strictly along outer perimeter!
                float rimLine = smoothstep(0.82, 0.97, edgeMask);
                col = lerp(col, float3(0.008, 0.007, 0.022), rimLine * 0.86);
                float energyRim = smoothstep(0.74, 0.92, edgeMask) * (1.0 - smoothstep(0.94, 1.0, edgeMask));
                float crackle = 0.68 + 0.32 * sin(atan2(surfM.y, surfM.x) * 14.0 - _Phase * 10.0);
                col += _EdgeEnergyColor.rgb * energyRim * crackle * 0.34 * _GlowIntensity;

                col = MixFog(col, InitializeInputDataFog(float4(IN.positionWS, 1.0), IN.fogFactor));
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            Cull Off
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertShadow
            #pragma fragment FragShadow
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            struct AttributesShadow { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct VaryingsShadow { float4 positionCS : SV_POSITION; };

            VaryingsShadow VertShadow(AttributesShadow IN)
            {
                VaryingsShadow OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    posCS.z = min(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    posCS.z = max(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                OUT.positionCS = posCS;
                return OUT;
            }

            half4 FragShadow(VaryingsShadow IN) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull Off
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertDepth
            #pragma fragment FragDepth
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct AttributesDepth { float4 positionOS : POSITION; };
            struct VaryingsDepth { float4 positionCS : SV_POSITION; };
            VaryingsDepth VertDepth(AttributesDepth IN)
            {
                VaryingsDepth OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }
            half FragDepth(VaryingsDepth IN) : SV_Target { return IN.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertDN
            #pragma fragment FragDN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct AttributesDN { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct VaryingsDN { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            VaryingsDN VertDN(AttributesDN IN)
            {
                VaryingsDN OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }
            half4 FragDN(VaryingsDN IN, FRONT_FACE_TYPE frontFace : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float3 n = IS_FRONT_VFACE(frontFace, IN.normalWS, -IN.normalWS);
                return half4(NormalizeNormalPerPixel(n), 0.0h);
            }
            ENDHLSL
        }
    }
}
