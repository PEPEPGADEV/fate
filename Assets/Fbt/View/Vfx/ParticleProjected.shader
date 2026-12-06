// Depth-reconstructed projected decal box shader for Source 2 C_OP_RenderProjected (projected_dota.vfx).
// Draws unit-cube backfaces via StructuredBuffer<ProjectedDecalRecord> in VfxRenderFeature, reconstructs
// world position from _CameraDepthTexture, transforms into Source-space box [-0.5, 0.5]^3, and shades
// Alpha, Additive (F_ADDITIVE_BLENDING), or Mod2x (F_MOD_2X) decals.
Shader "Fbt/ParticleProjected"
{
    Properties
    {
        _SrcBlend ("Src", Float) = 1
        _DstBlend ("Dst", Float) = 10
        _BlendMode ("BlendMode", Float) = 0
        _OverbrightFactor ("Overbright", Float) = 1
        _HasMask ("HasMask", Float) = 0
        _Falloff ("Falloff", Float) = 0
        _Sloped ("Sloped", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ProjectedDecal"
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            ZTest GEqual
            Cull Front

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct ProjectedDecalRecord
            {
                float3 Center;
                float FlipU;
                float3 AxisX;
                float _pad0;
                float3 AxisY;
                float _pad1;
                float3 AxisZ;
                float _pad2;
                float3 InvAxisX;
                float _pad3;
                float3 InvAxisY;
                float _pad4;
                float3 InvAxisZ;
                float _pad5;
                float4 Color;
            };

            StructuredBuffer<ProjectedDecalRecord> _Records;
            float _VfxMetersPerUnit;
            float _RecordBase;

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_MaskMap);
            SAMPLER(sampler_MaskMap);

            float _BlendMode;        // 0 = alpha, 1 = additive, 2 = mod2x
            float _OverbrightFactor;
            float _HasMask;
            float _Falloff;
            float _Sloped;

            // Unit cube [-0.5, 0.5]^3 in Source space, wound so faces are CW-outward (front) in Unity
            // after Source (x, y, z) -> Unity (x, z, y) swizzle, so Cull Front renders cube backfaces.
            static const float3 CUBE_VERTS[8] =
            {
                float3(-0.5, -0.5, -0.5), // 0
                float3( 0.5, -0.5, -0.5), // 1
                float3( 0.5,  0.5, -0.5), // 2
                float3(-0.5,  0.5, -0.5), // 3
                float3(-0.5, -0.5,  0.5), // 4
                float3( 0.5, -0.5,  0.5), // 5
                float3( 0.5,  0.5,  0.5), // 6
                float3(-0.5,  0.5,  0.5)  // 7
            };

            static const uint CUBE_INDICES[36] =
            {
                // +Z
                4, 6, 5,  4, 7, 6,
                // -Z
                0, 1, 2,  0, 2, 3,
                // +Y
                3, 2, 6,  3, 6, 7,
                // -Y
                0, 5, 1,  0, 4, 5,
                // +X
                1, 5, 6,  1, 6, 2,
                // -X
                0, 3, 7,  0, 7, 4
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                nointerpolation uint recordIndex : TEXCOORD0;
                nointerpolation float3 projDir : TEXCOORD1;
            };

            Varyings vert(uint vertexID : SV_VertexID)
            {
                uint localDecal = vertexID / 36u;
                uint corner = CUBE_INDICES[vertexID - localDecal * 36u];
                uint recIdx = (uint)_RecordBase + localDecal;
                ProjectedDecalRecord rec = _Records[recIdx];

                float3 lp = CUBE_VERTS[corner];
                float3 posSource = rec.Center + lp.x * rec.AxisX + lp.y * rec.AxisY + lp.z * rec.AxisZ;
                float3 posUnity = float3(posSource.x, posSource.z, posSource.y) * _VfxMetersPerUnit;

                Varyings o;
                o.positionCS = TransformWorldToHClip(posUnity);
                o.recordIndex = recIdx;
                o.projDir = SafeNormalize(rec.AxisZ);
                return o;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                float rawDepth = SampleSceneDepth(screenUV);
                #if UNITY_REVERSED_Z
                    bool isSky = rawDepth <= 0.00001;
                #else
                    bool isSky = rawDepth >= 0.99999;
                #endif

                float3 worldPosUnity = ComputeWorldSpacePosition(screenUV, rawDepth, UNITY_MATRIX_I_VP);
                float3 worldPosSource = float3(worldPosUnity.x, worldPosUnity.z, worldPosUnity.y) / _VfxMetersPerUnit;
                float3 wpDdx = ddx(worldPosSource);
                float3 wpDdy = ddy(worldPosSource);

                if (isSky) discard;

                ProjectedDecalRecord rec = _Records[i.recordIndex];
                float3 d = worldPosSource - rec.Center;
                float3 localPos = float3(dot(d, rec.InvAxisX), dot(d, rec.InvAxisY), dot(d, rec.InvAxisZ));
                clip(0.5 - abs(localPos));

                // Slope fade against box projection axis prevents smearing down vertical cliffs.
                float3 surfNormal = normalize(cross(wpDdy, wpDdx) + float3(0.0, 0.0, 1e-6));
                float slopeDot = abs(dot(surfNormal, i.projDir));
                float slopeFade = _Sloped > 0.5 ? smoothstep(0.02, 0.15, slopeDot) : smoothstep(0.15, 0.45, slopeDot);

                float edgeZ = 0.5 - abs(localPos.z);
                float depthFade = _Falloff > 0.5 ? saturate(edgeZ * 4.0) : saturate(edgeZ * 10.0);

                float u = rec.FlipU > 0.5 ? (0.5 - localPos.x) : (localPos.x + 0.5);
                float v = localPos.y + 0.5;
                float2 uv = float2(u, v);

                float4 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
                float texAlpha = _HasMask > 0.5 ? SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uv).r : texCol.a;
                float alpha = saturate(texAlpha * rec.Color.a * slopeFade * depthFade);
                if (alpha <= 0.002) discard;

                float3 rgb = texCol.rgb * rec.Color.rgb * _OverbrightFactor;
                if (_BlendMode > 1.5)
                {
                    // Mod2x (Blend DstColor SrcColor): 0.5 leaves destination unchanged.
                    return float4(saturate(lerp(0.5, rgb, alpha)), 1.0);
                }
                if (_BlendMode > 0.5)
                {
                    // Additive (Blend One One).
                    return float4(rgb * alpha, 0.0);
                }
                // Premultiplied alpha (Blend One OneMinusSrcAlpha).
                return float4(rgb * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
