// URP procedural shader for Warcraft 3 classic SD .mdx effects (geosets, ParticleEmitter2, RibbonEmitter).
// Reads Wc3Vertex records from _Wc3Vertices starting at _RecordBase, issued by VfxRenderFeature alongside
// Source 2 spritecards in back-to-front camera order. Simulates in Source/WC3 space (game units, X forward,
// Y left, Z up) and converts to Unity world space on projection.
Shader "Fbt/Wc3Mdx"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _SrcBlend ("Src", Float) = 1
        _DstBlend ("Dst", Float) = 0
        _ZWrite ("ZWrite", Float) = 1
        _ZTest ("ZTest", Float) = 4
        _Cull ("Cull", Float) = 2
        _WrapMode ("Wrap Mode", Float) = 3
        _AlphaClip ("Alpha Clip", Float) = 0
        _IgnoreTexAlpha ("Ignore Tex Alpha", Float) = 0
        _Unshaded ("Unshaded", Float) = 1
        _FilterMode ("Filter Mode", Float) = 0
        _SoftFade ("Soft Fade Distance", Float) = 0
        _HueShift ("Hue Shift", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Wc3Mdx"
            Blend [_SrcBlend] [_DstBlend]
            BlendOp Add
            ZWrite [_ZWrite]
            ZTest [_ZTest]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Wc3Vertex
            {
                float3 Position;
                float3 Normal;
                float2 Uv;
                float4 Color;
            };

            StructuredBuffer<Wc3Vertex> _Wc3Vertices;

            float _VfxMetersPerUnit;
            float _RecordBase;
            float _Wc3VertexStride;

            float _WrapMode;
            float _AlphaClip;
            float _IgnoreTexAlpha;
            float _Unshaded;
            float _FilterMode;
            float _SoftFade;
            float _HueShift;

            TEXTURE2D(_MainTex);
            SamplerState sampler_trilinear_repeat_aniso4;
            SamplerState sampler_trilinear_clamp_aniso4;
            SamplerState sampler_trilinear_repeatU_clampV_aniso4;
            SamplerState sampler_trilinear_clampU_repeatV_aniso4;

            float3 SrgbGammaToLinear(float3 c)
            {
                c = max(c, 0.0);
                return c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878);
            }

            float3 LinearToSrgbGamma(float3 c)
            {
                c = max(c, 0.0);
                float3 s1 = sqrt(c);
                float3 s2 = sqrt(s1);
                float3 s3 = sqrt(s2);
                return max(0.662002687 * s1 + 0.684122060 * s2 - 0.323583601 * s3 - 0.0225411470 * c, 0.0);
            }

            float3 ShiftHueLinear(float3 linRgb, float shift)
            {
                float3 pos = max(linRgb, 0.0);
                float peak = max(max(pos.r, pos.g), max(pos.b, 1.0));
                float3 c = LinearToSrgbGamma(pos / peak);
                float4 K = float4(0.0, -1.0 / 3.0, 2.0 / 3.0, -1.0);
                float4 p = lerp(float4(c.bg, K.wz), float4(c.gb, K.xy), step(c.b, c.g));
                float4 q = lerp(float4(p.xyw, c.r), float4(c.r, p.yzx), step(p.x, c.r));
                float d = q.x - min(q.w, q.y);
                float e = 1.0e-5;
                float3 hsv = float3(abs(q.z + (q.w - q.y) / (6.0 * d + e)), d / (q.x + e), q.x);
                hsv.x = frac(hsv.x + shift);
                float4 K2 = float4(1.0, 2.0 / 3.0, 1.0 / 3.0, 3.0);
                float3 pr = abs(frac(hsv.xxx + K2.xyz) * 6.0 - K2.www);
                float3 srgb = hsv.z * lerp(K2.xxx, saturate(pr - K2.xxx), hsv.y);
                return SrgbGammaToLinear(srgb) * peak;
            }

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float4 color : TEXCOORD2;
                float3 worldPos : TEXCOORD3;
            };

            Varyings vert(uint vertexID : SV_VertexID, uint instanceID : SV_InstanceID)
            {
                uint idx = (uint)round(_RecordBase) + vertexID + (instanceID != 0u ? instanceID * (uint)round(_Wc3VertexStride) : 0u);
                Wc3Vertex v = _Wc3Vertices[idx];
                Varyings o;
                float3 worldPos = float3(v.Position.x, v.Position.z, v.Position.y) * _VfxMetersPerUnit;
                o.positionCS = TransformWorldToHClip(worldPos);
                if (_Unshaded < 0.5)
                {
                    float3 rawNrm = float3(v.Normal.x, v.Normal.z, v.Normal.y);
                    float nrmLen = length(rawNrm);
                    o.normalWS = nrmLen > 1e-5 ? rawNrm / nrmLen : float3(0.0, 1.0, 0.0);
                }
                else
                {
                    o.normalWS = float3(0.0, 1.0, 0.0);
                }
                o.uv = float2(v.Uv.x, 1.0 - v.Uv.y);
                float3 rawRgb = max(v.Color.rgb, 0.0);
                o.color = float4(SrgbGammaToLinear(min(rawRgb, 1.0)) * max(rawRgb, 1.0), saturate(v.Color.a));
                o.worldPos = worldPos;
                return o;
            }

            float4 SampleMainTex(float2 uv, int wrapMode)
            {
                // Cap mip LOD <= 2.0 (matching ParticleSpritecard) so 4x4/8x8 flipbook cells and sparse A=0 grain sheets never smear into solid fog at high mips.
                if (wrapMode == 0)
                {
                    float lod = min(_MainTex.CalculateLevelOfDetail(sampler_trilinear_clamp_aniso4, uv), 2.0);
                    return _MainTex.SampleLevel(sampler_trilinear_clamp_aniso4, uv, lod);
                }
                if (wrapMode == 1)
                {
                    float lod = min(_MainTex.CalculateLevelOfDetail(sampler_trilinear_repeatU_clampV_aniso4, uv), 2.0);
                    return _MainTex.SampleLevel(sampler_trilinear_repeatU_clampV_aniso4, uv, lod);
                }
                if (wrapMode == 2)
                {
                    float lod = min(_MainTex.CalculateLevelOfDetail(sampler_trilinear_clampU_repeatV_aniso4, uv), 2.0);
                    return _MainTex.SampleLevel(sampler_trilinear_clampU_repeatV_aniso4, uv, lod);
                }
                float lodR = min(_MainTex.CalculateLevelOfDetail(sampler_trilinear_repeat_aniso4, uv), 2.0);
                return _MainTex.SampleLevel(sampler_trilinear_repeat_aniso4, uv, lodR);
            }

            float4 frag(Varyings i, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                float4 tex = SampleMainTex(i.uv, (int)round(_WrapMode));
                int filterMode = (int)round(_FilterMode);
                float3 worldDdx = 0.0;
                float3 worldDdy = 0.0;
                if (_SoftFade > 0.001 && filterMode > 1)
                {
                    worldDdx = ddx(i.worldPos);
                    worldDdy = ddy(i.worldPos);
                }
                float outAlpha = (_IgnoreTexAlpha > 0.5 ? 1.0 : tex.a) * i.color.a;
                if (_AlphaClip > 0.0) clip(outAlpha - _AlphaClip);
                if ((filterMode == 5 || filterMode == 6) && tex.a * i.color.a < 0.02) discard;
                if (filterMode > 1 && outAlpha <= 0.001) discard;

                if (_SoftFade > 0.001 && filterMode > 1)
                {
                    float3 cr = cross(worldDdx, worldDdy);
                    float crLen = length(cr);
                    float horizFlatness = crLen > 1e-8 ? abs(cr.y) / crLen : 0.0;
                    // Keep flat ground-hugging WC3 decals crisp; feather vertical rings, cones, and angled billboards into scene depth.
                    float softWeight = 1.0 - smoothstep(0.92, 0.975, horizFlatness);
                    if (softWeight > 0.001)
                    {
                        float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS.xy);
                        float sceneEye = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                        float fragEye = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                        float depthFade = smoothstep(0.0, _SoftFade, max(0.0, sceneEye - fragEye));
                        outAlpha *= lerp(1.0, depthFade, softWeight);
                        if (outAlpha <= 0.001) discard;
                    }
                }

                float3 baseRgb = tex.rgb * i.color.rgb;
                if (_HueShift > 0.0005)
                    baseRgb = ShiftHueLinear(baseRgb, _HueShift);

                if (_Unshaded < 0.5)
                {
                    float3 worldNormal = normalize(i.normalWS) * (isFrontFace ? 1.0 : -1.0);
                    float3 lightDir = normalize(float3(0.3, 0.85, -0.4));
                    baseRgb *= 0.70 + 0.30 * saturate(dot(worldNormal, lightDir));
                }

                if (filterMode <= 1) return float4(baseRgb, 1.0);
                if (filterMode == 5) return float4(lerp(float3(1.0, 1.0, 1.0), baseRgb, outAlpha), outAlpha);
                if (filterMode == 6)
                {
                    baseRgb = LinearToSrgbGamma(saturate(baseRgb));
                    return float4(lerp(float3(0.5, 0.5, 0.5), baseRgb, outAlpha), outAlpha);
                }
                return float4(baseRgb, outAlpha);
            }
            ENDHLSL
        }
    }
}
