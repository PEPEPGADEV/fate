Shader "Fbt/HoverOutline"
{
    Properties
    {
        _FbtSumiEKanjiTex ("SumiE Kanji", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        // Pass 0: Render hovered unit's visible silhouette into an R8 mask texture.
        Pass
        {
            Name "HoverMask"
            ZWrite Off
            ZTest Always
            Cull Off
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertMask
            #pragma fragment FragMask
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float _HoverUseDepth;

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings VertMask(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 FragMask(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                if (_HoverUseDepth > 0.5)
                {
                    float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                    float sceneDepth = SampleSceneDepth(uv);
                    #if UNITY_REVERSED_Z
                        if (input.positionCS.z < sceneDepth - 0.0005) discard;
                    #else
                        if (input.positionCS.z > sceneDepth + 0.0005) discard;
                    #endif
                }
                return half4(1.0, 0.0, 0.0, 1.0);
            }
            ENDHLSL
        }

        // Pass 1: Composite crisp MOBA silhouette outline + subtle inner rim onto active color.
        Pass
        {
            Name "HoverComposite"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment FragComposite
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            half4 _HoverColor;
            float4 _HoverTexelSize; // (1/w, 1/h, w, h)
            float _HoverOutlineWidth;

            half SampleMask(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).r;
            }

            half4 FragComposite(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half center = SampleMask(uv);
                float2 px = _HoverTexelSize.xy;

                if (center < 0.5)
                {
                    float2 d1 = px * _HoverOutlineWidth;
                    float2 d2 = px * (_HoverOutlineWidth * 0.52);
                    float2 diag = d1 * 0.70710678;

                    half m = 0.0;
                    m = max(m, SampleMask(uv + float2( d1.x,  0.0)));
                    m = max(m, SampleMask(uv + float2(-d1.x,  0.0)));
                    m = max(m, SampleMask(uv + float2( 0.0,  d1.y)));
                    m = max(m, SampleMask(uv + float2( 0.0, -d1.y)));
                    m = max(m, SampleMask(uv + float2( diag.x,  diag.y)));
                    m = max(m, SampleMask(uv + float2(-diag.x,  diag.y)));
                    m = max(m, SampleMask(uv + float2( diag.x, -diag.y)));
                    m = max(m, SampleMask(uv + float2(-diag.x, -diag.y)));

                    half inner = 0.0;
                    inner = max(inner, SampleMask(uv + float2( d2.x,  0.0)));
                    inner = max(inner, SampleMask(uv + float2(-d2.x,  0.0)));
                    inner = max(inner, SampleMask(uv + float2( 0.0,  d2.y)));
                    inner = max(inner, SampleMask(uv + float2( 0.0, -d2.y)));

                    half edge = max(inner, m * 0.95);
                    if (edge <= 0.01) discard;
                    return half4(_HoverColor.rgb, saturate(edge) * _HoverColor.a);
                }

                // Subtle MOBA inner rim brightening so the hovered model pops cleanly.
                float2 ir = px * 1.8;
                half minN = 1.0;
                minN = min(minN, SampleMask(uv + float2( ir.x,  0.0)));
                minN = min(minN, SampleMask(uv + float2(-ir.x,  0.0)));
                minN = min(minN, SampleMask(uv + float2( 0.0,  ir.y)));
                minN = min(minN, SampleMask(uv + float2( 0.0, -ir.y)));
                half rim = saturate(1.0 - minN);
                half alpha = (0.12 + rim * 0.28) * _HoverColor.a;
                return half4(_HoverColor.rgb, alpha);
            }
            ENDHLSL
        }

        // Pass 2: Unit status overlay (hit-flash, invulnerability/anti-stun, stun/silence, stealth rim).
        // Uses hardware ZTest LEqual + slight depth bias against activeDepthTexture so only the visible
        // frontmost surface of opaque heroes receives the rim/fill (prevents rear/interior mesh layers
        // from bleeding through as an X-ray/translucent artifact at MOBA camera distances).
        Pass
        {
            Name "UnitStatusOverlay"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertStatus
            #pragma fragment FragStatus
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float _HoverUseDepth;
            half4 _StatusFillColor;
            half4 _StatusRimColor;
            float _StatusRimPower;

            struct AttributesStatus
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsStatus
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            VaryingsStatus VertStatus(AttributesStatus input)
            {
                VaryingsStatus output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                return output;
            }

            half4 FragStatus(VaryingsStatus input, FRONT_FACE_TYPE frontFace : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                if (_HoverUseDepth > 0.5)
                {
                    float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                    float sceneEye = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                    float fragEye = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                    if (fragEye > sceneEye + 0.025) discard;
                }

                float3 n = SafeNormalize(IS_FRONT_VFACE(frontFace, input.normalWS, -input.normalWS));
                float3 v = SafeNormalize(input.viewDirWS);
                half rim = pow(1.0 - saturate(dot(n, v)), max(0.1, _StatusRimPower));
                half rimFactor = saturate(rim * _StatusRimColor.a);
                half3 rgb = lerp(_StatusFillColor.rgb, _StatusRimColor.rgb, rimFactor);
                half alpha = saturate(_StatusFillColor.a + rim * _StatusRimColor.a);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }

        // Pass 3: Screen-space Fog of War overlay reconstructed from scene depth.
        Pass
        {
            Name "FogOfWarOverlay"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertFog
            #pragma fragment FragFog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_FbtFowTex);
            SAMPLER(sampler_FbtFowTex);
            float4 _FbtFowBounds;    // (originX, originY, 1/sizeX, 1/sizeY)
            float4 _FbtFowTexelSize; // (1/w, 1/h, w, h)
            half4 _FbtFowColor;

            struct AttributesFog
            {
                uint vertexID : SV_VertexID;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsFog
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            VaryingsFog VertFog(AttributesFog input)
            {
                VaryingsFog output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                return output;
            }

            float SampleFow(float2 uv)
            {
                return SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, uv, 0).r;
            }

            half4 FragFog(VaryingsFog input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float rawDepth = SampleSceneDepth(screenUV);
                #if UNITY_REVERSED_Z
                    if (rawDepth <= 0.00001) discard;
                    float ndcDepth = rawDepth;
                #else
                    if (rawDepth >= 0.99999) discard;
                    float ndcDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, rawDepth);
                #endif

                float3 posWS = ComputeWorldSpacePosition(screenUV, ndcDepth, UNITY_MATRIX_I_VP);
                float2 simXY = posWS.xz * 100.0;
                float2 fowUV = saturate((simXY - _FbtFowBounds.xy) * _FbtFowBounds.zw);

                float2 d = _FbtFowTexelSize.xy * 0.85;
                float vis = SampleFow(fowUV) * 4.0
                    + SampleFow(saturate(fowUV + float2( d.x,  d.y)))
                    + SampleFow(saturate(fowUV + float2(-d.x,  d.y)))
                    + SampleFow(saturate(fowUV + float2( d.x, -d.y)))
                    + SampleFow(saturate(fowUV + float2(-d.x, -d.y)));
                vis *= 0.125;
                vis = smoothstep(0.08, 0.92, vis);

                half shroud = (half)((1.0 - vis) * _FbtFowColor.a);
                if (shroud <= 0.004h) discard;
                return half4(_FbtFowColor.rgb, shroud);
            }
            ENDHLSL
        }

        // Pass 4: Whole-unit depth pre-pass for translucent heroes so multi-geoset overlaps blend once.
        Pass
        {
            Name "HeroDepthPrepass"
            ColorMask 0
            ZWrite On
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertDepth
            #pragma fragment FragDepth
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct AttributesDepth
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsDepth
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            VaryingsDepth VertDepth(AttributesDepth input)
            {
                VaryingsDepth output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = GetVertexPositionInputs(input.positionOS.xyz).positionCS;
                return output;
            }

            half4 FragDepth(VaryingsDepth input) : SV_Target { return 0; }
            ENDHLSL
        }

        // Pass 5: Vespa Rend Space full-screen spatial shear, void gap, twin golden cut lines, and dramatic vignette.
        Pass
        {
            Name "RendSpaceComposite"
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment FragRendSpace
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _RendSpaceLine;   // xy = center UV, zw = normalized cut direction in aspect-corrected screen space
            float4 _RendSpaceParams; // x = intensity, y = shear (UV units), z = halfGap (aspect-corrected), w = vignette
            float4 _RendSpaceExtra;  // x = flash, y = aspect (width/height), z = phase, w = unused

            half4 FragRendSpace(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float intensity = saturate(_RendSpaceParams.x);
                float shear = _RendSpaceParams.y;
                float halfGap = _RendSpaceParams.z;
                float vignetteStrength = _RendSpaceParams.w;
                float flash = _RendSpaceExtra.x;
                float aspect = max(0.5, _RendSpaceExtra.y);

                float2 center = _RendSpaceLine.xy;
                float2 dir = _RendSpaceLine.zw;
                float dirLen = max(1e-4, length(dir));
                dir /= dirLen;
                float2 normal = float2(-dir.y, dir.x);

                // Aspect-corrected coordinates so cut thickness and angle look crisp on any resolution.
                float2 delta = (uv - center) * float2(aspect, 1.0);
                float signedDist = dot(delta, normal);
                float along = dot(delta, dir);
                float side = signedDist >= 0.0 ? 1.0 : -1.0;

                // Sharp jagged spatial fracture step along the cut edge.
                float crackStep = (sin(along * 28.0) * 0.0018 + sin(along * 73.0 + 1.3) * 0.0009) * intensity;
                float distToEdge = abs(signedDist + crackStep) - halfGap;

                // Violent spatial dislocation: opposing halves shear dramatically along the cut AND separate apart.
                float2 uvShift = float2(dir.x / aspect, dir.y) * (side * shear)
                               + float2(normal.x / aspect, normal.y) * (side * halfGap * 0.85);

                // Secondary diagonal fracture crack across the lower-right corner with its own mini-shear.
                float2 secDelta = (uv - float2(0.70, 0.16)) * float2(aspect, 1.0);
                float2 secDir = normalize(float2(0.91, 0.41));
                float2 secNorm = float2(-secDir.y, secDir.x);
                float secSigned = dot(secDelta, secNorm);
                float secDist = abs(secSigned);
                float secSide = secSigned >= 0.0 ? 1.0 : -1.0;
                uvShift += float2(secDir.x / aspect, secDir.y) * (secSide * shear * 0.16 * smoothstep(0.18, 0.0, secDist));

                float2 sampleUV = saturate(uv - uvShift);
                // Chromatic split near the sheared cut lips so the spatial tear feels violently forceful.
                float lipProx = exp(-max(0.0, distToEdge) / 0.045) * intensity;
                float2 chromaOff = float2(dir.x / aspect, dir.y) * (lipProx * 0.0095 * side);
                half3 sceneCol;
                sceneCol.r = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, saturate(sampleUV + chromaOff), 0).r;
                sceneCol.g = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, sampleUV, 0).g;
                sceneCol.b = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, saturate(sampleUV - chromaOff), 0).b;

                // High-contrast dramatic darkening + brief anime impact-frame flash on the exact cut frame.
                float2 vPos = (uv - 0.5) * float2(1.10, 1.26);
                float vig = smoothstep(0.24, 0.88, length(vPos));
                sceneCol *= lerp(1.0, 0.05, vig * vignetteStrength);

                half luma = dot(sceneCol, half3(0.299h, 0.587h, 0.114h));
                half3 dramaticCol = lerp(luma.xxx * 0.85h, sceneCol * 1.24h, 0.58h);
                sceneCol = lerp(sceneCol, dramaticCol, intensity * 0.72h);

                // Sharp monochrome/inverted anime impact punch on initial cut (flash > 0.55).
                float impactFrame = saturate((flash - 0.55) / 0.45);
                if (impactFrame > 0.01)
                {
                    half invLuma = saturate((1.0h - luma) * 1.35h - 0.15h);
                    half3 impactCol = lerp(half3(0.03h, 0.02h, 0.01h), half3(1.0h, 0.92h, 0.42h), invLuma);
                    sceneCol = lerp(sceneCol, impactCol, (half)(impactFrame * 0.65));
                }

                // Wide pitch-black spatial void chasm between the twin sheared halves with crackling golden energy veins.
                if (halfGap > 0.0005 && distToEdge < 0.0)
                {
                    float insideNorm = saturate(-distToEdge / max(1e-4, halfGap));
                    float vein = exp(-abs(signedDist - sin(along * 19.0 + _RendSpaceExtra.z * 16.0) * halfGap * 0.42) / 0.0018);
                    half3 voidCol = lerp(half3(0.24h, 0.18h, 0.03h), half3(0.005h, 0.005h, 0.01h), smoothstep(0.0, 0.35, insideNorm));
                    voidCol += half3(1.0h, 0.85h, 0.18h) * (half)(vein * 0.65 * saturate(halfGap * 45.0));
                    sceneCol = lerp(sceneCol, voidCol, intensity);
                }

                // Blazing razor-sharp twin golden cut rails + white-hot core + intense golden outer energy bleed.
                float edgeDist = abs(distToEdge);
                float coreThickness = lerp(0.0052, 0.0030, saturate(halfGap * 30.0));
                float coreLine = exp(-pow(edgeDist / max(1e-4, coreThickness), 2.0));
                float innerGlow = exp(-edgeDist / 0.014) * 0.95;
                float wideBloom = exp(-edgeDist / 0.048) * 0.42;
                float shimmer = 0.86 + 0.14 * sin(along * 46.0 + _RendSpaceExtra.z * 32.0);
                half3 goldGlow = half3(1.0h, 0.84h, 0.10h) * (half)((innerGlow + wideBloom) * intensity * shimmer);
                half3 hotCore = half3(1.0h, 0.995h, 0.84h) * (half)(coreLine * intensity * (1.65 + flash * 1.4));
                sceneCol += goldGlow + hotCore;

                // Secondary foreground diagonal fracture crack across the lower-right corner.
                float secCore = exp(-pow(secDist / 0.0022, 2.0)) * intensity * 0.72;
                float secDark = smoothstep(0.012, 0.0025, secDist) * intensity * 0.62;
                sceneCol = lerp(sceneCol, sceneCol * 0.10h, (half)secDark);
                sceneCol += half3(1.0h, 0.86h, 0.20h) * (half)secCore;

                // Sharp cut/detonation flash.
                sceneCol += half3(1.0h, 0.94h, 0.58h) * (half)(flash * 0.34 * (1.0 - vig * 0.45));

                return half4(sceneCol, 1.0h);
            }
            ENDHLSL
        }

        // Pass 6: Mark visible opaque unit silhouettes in stencil bit 6 (0x40) so projected ground decals
        // conform over curbs/stairs/slopes while heroes stay crisply on top of them.
        // Uses hardware ZTest LEqual + small depth bias against activeDepthTexture (early-Z / stencil-only,
        // no manual scene-depth fetch or discard).
        Pass
        {
            Name "GroundDecalHeroStencil"
            ColorMask 0
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull Off
            Stencil
            {
                Ref 64
                WriteMask 64
                Comp Always
                Pass Replace
            }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertGroundDecalMask
            #pragma fragment FragGroundDecalMask
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct AttributesGroundMask
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsGroundMask
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            VaryingsGroundMask VertGroundDecalMask(AttributesGroundMask input)
            {
                VaryingsGroundMask output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = GetVertexPositionInputs(input.positionOS.xyz).positionCS;
                return output;
            }

            half4 FragGroundDecalMask(VaryingsGroundMask input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        // Pass 7: Depth-reconstructed ground decal box (premultiplied alpha supports both standard alpha
        // and additive blending via _GroundDecalAxes.w). Skips stencil bit 6 (0x40) so units stand on top.
        Pass
        {
            Name "GroundDecalProject"
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest GEqual
            Cull Front
            Stencil
            {
                Ref 64
                ReadMask 64
                Comp NotEqual
            }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertGroundDecal
            #pragma fragment FragGroundDecal
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_GroundDecalTex);
            SAMPLER(sampler_GroundDecalTex);
            float4 _GroundDecalCenter; // xyz = world center, w = width / diameter (m)
            float4 _GroundDecalAxes;   // xy = rightXZ (cos, -sin), z = box height (m), w = additive (0 or 1)
            float _GroundDecalLength;  // box length along forward axis (m)
            half4 _GroundDecalTint;    // hdr rgb + alpha

            // Unit cube [-0.5, 0.5]^3 wound CW-outward in Unity left-handed space so Cull Front draws back faces.
            static const float3 GROUND_DECAL_VERTS[8] =
            {
                float3(-0.5, -0.5, -0.5),
                float3( 0.5, -0.5, -0.5),
                float3( 0.5,  0.5, -0.5),
                float3(-0.5,  0.5, -0.5),
                float3(-0.5, -0.5,  0.5),
                float3( 0.5, -0.5,  0.5),
                float3( 0.5,  0.5,  0.5),
                float3(-0.5,  0.5,  0.5)
            };

            static const uint GROUND_DECAL_INDICES[36] =
            {
                0, 3, 2,  0, 2, 1, // -Z
                4, 5, 6,  4, 6, 7, // +Z
                3, 7, 6,  3, 6, 2, // +Y
                0, 1, 5,  0, 5, 4, // -Y
                1, 2, 6,  1, 6, 5, // +X
                4, 7, 3,  4, 3, 0  // -X
            };

            struct AttributesGroundDecal
            {
                uint vertexID : SV_VertexID;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsGroundDecal
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            VaryingsGroundDecal VertGroundDecal(AttributesGroundDecal input)
            {
                VaryingsGroundDecal output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 lp = GROUND_DECAL_VERTS[GROUND_DECAL_INDICES[input.vertexID]];
                float3 right = float3(_GroundDecalAxes.x, 0.0, _GroundDecalAxes.y);
                float3 forward = float3(-_GroundDecalAxes.y, 0.0, _GroundDecalAxes.x);
                float width = _GroundDecalCenter.w;
                float length = max(1e-4, _GroundDecalLength);
                float3 posWS = _GroundDecalCenter.xyz
                    + right * (lp.x * width)
                    + float3(0.0, lp.y * _GroundDecalAxes.z, 0.0)
                    + forward * (lp.z * length);
                output.positionCS = TransformWorldToHClip(posWS);
                return output;
            }

            bool TrySampleGroundNdcDepth(float2 screenUV, float fallbackNdc, out float ndcDepth)
            {
                float rawDepth = SampleSceneDepth(screenUV);
                #if UNITY_REVERSED_Z
                    if (rawDepth <= 0.00001) { ndcDepth = fallbackNdc; return false; }
                    ndcDepth = rawDepth;
                #else
                    if (rawDepth >= 0.99999) { ndcDepth = fallbackNdc; return false; }
                    ndcDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, rawDepth);
                #endif
                return true;
            }

            half4 FragGroundDecal(VaryingsGroundDecal input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float ndcDepthC;
                if (!TrySampleGroundNdcDepth(screenUV, 0.0, ndcDepthC)) discard;

                float4x4 invVP = UNITY_MATRIX_I_VP;
                float4 posCSC = ComputeClipSpacePosition(screenUV, ndcDepthC);
                float4 hposC = mul(invVP, posCSC);
                float3 posWS = hposC.xyz / hposC.w;

                float3 d = posWS - _GroundDecalCenter.xyz;
                float invWidth = rcp(max(1e-4, _GroundDecalCenter.w));
                float invLength = rcp(max(1e-4, _GroundDecalLength));
                float invHeight = rcp(max(1e-4, _GroundDecalAxes.z));
                float3 right = float3(_GroundDecalAxes.x, 0.0, _GroundDecalAxes.y);
                float3 forward = float3(-_GroundDecalAxes.y, 0.0, _GroundDecalAxes.x);

                float lx = dot(d, right) * invWidth;
                float lz = dot(d, forward) * invLength;
                float ly = d.y * invHeight;
                clip(0.5 - max(max(abs(lx), abs(lz)), abs(ly)));

                float verticalFade = saturate((0.5 - abs(ly)) * 6.0);
                if (verticalFade <= 0.002) discard;

                // Min-difference depth derivatives keep edges razor-sharp across curb steps and unit silhouettes.
                // Reconstruct the 4 neighbors linearly from hposC via UNITY_MATRIX_I_VP columns (saves 4 full 4x4 muls).
                float2 texel = rcp(max(_ScaledScreenParams.xy, float2(1.0, 1.0)));
                float depthL, depthR, depthD, depthU;
                bool okL = TrySampleGroundNdcDepth(screenUV - float2(texel.x, 0.0), ndcDepthC, depthL);
                bool okR = TrySampleGroundNdcDepth(screenUV + float2(texel.x, 0.0), ndcDepthC, depthR);
                bool okD = TrySampleGroundNdcDepth(screenUV - float2(0.0, texel.y), ndcDepthC, depthD);
                bool okU = TrySampleGroundNdcDepth(screenUV + float2(0.0, texel.y), ndcDepthC, depthU);

                float4 col0 = float4(invVP._m00, invVP._m10, invVP._m20, invVP._m30);
                float4 col1 = float4(invVP._m01, invVP._m11, invVP._m21, invVP._m31);
                float4 col2 = float4(invVP._m02, invVP._m12, invVP._m22, invVP._m32);
                float4 stepX = col0 * (2.0 * texel.x);
                #if UNITY_UV_STARTS_AT_TOP
                    float4 stepY = col1 * (-2.0 * texel.y);
                #else
                    float4 stepY = col1 * ( 2.0 * texel.y);
                #endif

                float4 hposL = hposC - stepX + col2 * (depthL - ndcDepthC);
                float4 hposR = hposC + stepX + col2 * (depthR - ndcDepthC);
                float4 hposD = hposC - stepY + col2 * (depthD - ndcDepthC);
                float4 hposU = hposC + stepY + col2 * (depthU - ndcDepthC);

                float3 dL = okL ? (posWS - hposL.xyz / hposL.w) : float3(1e3, 1e3, 1e3);
                float3 dR = okR ? (hposR.xyz / hposR.w - posWS) : float3(1e3, 1e3, 1e3);
                float3 dD = okD ? (posWS - hposD.xyz / hposD.w) : float3(1e3, 1e3, 1e3);
                float3 dU = okU ? (hposU.xyz / hposU.w - posWS) : float3(1e3, 1e3, 1e3);
                float3 dx = dot(dR, dR) < dot(dL, dL) ? dR : dL;
                float3 dy = dot(dU, dU) < dot(dD, dD) ? dU : dD;
                float3 surfNormal = normalize(cross(dy, dx) + float3(0.0, 1e-6, 0.0));

                float slopeFade = smoothstep(0.45, 0.72, abs(surfNormal.y));
                float fade = slopeFade * verticalFade;
                if (fade <= 0.002) discard;

                float2 uv = float2(lx + 0.5, lz + 0.5);
                float2 dUVdx = float2(dot(dx, right) * invWidth, dot(dx, forward) * invLength);
                float2 dUVdy = float2(dot(dy, right) * invWidth, dot(dy, forward) * invLength);
                half4 tex = SAMPLE_TEXTURE2D_GRAD(_GroundDecalTex, sampler_GroundDecalTex, uv, dUVdx, dUVdy);
                half4 col = tex * _GroundDecalTint;
                half alpha = saturate(col.a * (half)fade);
                if (alpha <= 0.002h) discard;
                return half4(col.rgb * alpha, alpha * (1.0h - (half)_GroundDecalAxes.w));
            }
            ENDHLSL
        }

        // Pass 8: Unoccluded binary silhouette mask of active duelists for Sumi-E freeze-frame.
        Pass
        {
            Name "SumiEMask"
            ZWrite Off
            ZTest Always
            Cull Off
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertSumiEMask
            #pragma fragment FragSumiEMask
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct AttributesSumiE
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsSumiE
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            VaryingsSumiE VertSumiEMask(AttributesSumiE input)
            {
                VaryingsSumiE output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 FragSumiEMask(VaryingsSumiE input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return half4(1.0, 0.0, 0.0, 1.0);
            }
            ENDHLSL
        }

        // Pass 9: Crimson pierce grade + Sumi-E ink silhouette & staggered calligraphy freeze-frame.
        Pass
        {
            Name "SumiEComposite"
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment FragSumiE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            TEXTURE2D(_FbtSumiEMaskTex);
            SAMPLER(sampler_FbtSumiEMaskTex);
            TEXTURE2D(_FbtSumiEKanjiTex);
            SAMPLER(sampler_FbtSumiEKanjiTex);

            float4 _SumiEParams; // x = sumiEIntensity, y = crimsonTint, z = vignette, w = flash
            float4 _SumiEStamps; // x = zesshou(R), y = mouko(G), z = kouhaizan(B), w = phase
            float4 _SumiEExtra;  // x = aspect, y = 1/w, z = 1/h, w = embers
            float4 _SumiEAnim;   // x = zesshouAge, y = moukoAge, z = kouhaizanAge, w = shatterBleed (0..1)
            float4 _SumiEInk;    // x = inkExplosionAge (<0 off), y = silhouetteFade (0..1), z = backdropDarkness (0..1), w = impactInvert (0..1)
            float _SumiECoolPalette; // 0 = warm fiery crimson (Li Shuwen / Metal Bat), 1 = nocturnal lunar obsidian-cyan

            float Hash21Sumi(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            half3 ComputeSumiEEmbers(float2 uv, float aspect, float phase, float strength)
            {
                if (strength <= 0.005) return 0.0h;
                half3 total = 0.0h;
                float2 p = float2((uv.x - 0.5) * aspect, uv.y - 0.5);
                float c = 0.94, s = -0.34;
                float2 rp = float2(p.x * c - p.y * s, p.x * s + p.y * c);
                for (int layer = 0; layer < 2; layer++)
                {
                    float scale = layer == 0 ? 7.8 : 13.5;
                    float speed = layer == 0 ? 0.82 : 1.32;
                    float2 gp = rp * scale + float2(layer * 3.7, -phase * speed);
                    float2 id = floor(gp);
                    float2 f = frac(gp) - 0.5;
                    float cellWin = smoothstep(0.5, 0.24, abs(f.x)) * smoothstep(0.5, 0.24, abs(f.y));
                    float rnd = Hash21Sumi(id + layer * 19.3);
                    if (rnd > 0.78 && cellWin > 0.001)
                    {
                        float2 jitter = float2(Hash21Sumi(id + 7.1) - 0.5, Hash21Sumi(id + 13.7) - 0.5) * 0.26;
                        float2 d = f - jitter;
                        float streak = exp(-(d.x * d.x * 520.0 + d.y * d.y * 28.0)) * cellWin;
                        float core = exp(-(d.x * d.x * 1600.0 + d.y * d.y * 85.0)) * cellWin;
                        half3 sparkCol = half3(2.8h, 0.48h, 0.04h) * (half)streak + half3(3.8h, 2.55h, 0.90h) * (half)(core * 0.95);
                        total += sparkCol * (half)((rnd - 0.78) * 4.8);
                    }
                }
                return total * (half)strength;
            }

            half3 ComputeKanjiBurstFlares(float2 uv, float aspect, float4 anim)
            {
                half3 flare = 0.0h;
                // 1st (Zesshou @ 0.10s, step_317_shot_2): golden-white top-right spark bloom.
                if (anim.x >= 0.0 && anim.x < 0.30)
                {
                    float e = pow(1.0 - anim.x / 0.30, 1.8);
                    float2 d = (uv - float2(0.79, 0.56)) * float2(aspect, 1.0);
                    float r = length(d);
                    float glow = exp(-r * r * 14.0) * e;
                    flare += half3(2.8h, 1.85h, 0.65h) * (half)(glow * 0.85);
                }
                // 2nd (Mouko @ 0.30s, step_152_shot_7): intense golden-white starburst explosion behind Mouko's lower-left!
                if (anim.y >= 0.0 && anim.y < 0.28)
                {
                    float e = pow(1.0 - anim.y / 0.28, 1.6);
                    float2 d = (uv - float2(0.37, 0.48)) * float2(aspect, 1.0);
                    float r = length(d);
                    float ang = atan2(d.y, d.x);
                    float rays = pow(0.5 + 0.5 * sin(ang * 14.0 + 1.1), 4.0) * exp(-r * 3.8);
                    float core = exp(-r * r * 36.0);
                    float halo = exp(-r * r * 9.0);
                    flare += (half3(4.2h, 3.6h, 2.2h) * (half)core + half3(2.8h, 1.45h, 0.20h) * (half)(halo * 0.8 + rays * 1.4)) * (half)e;
                }
                // 3rd (Kouhaizan @ 0.68s, step_131_shot_3): massive towering golden-white vertical fire flare between Kouhaizan & Mouko!
                if (anim.z >= 0.0 && anim.z < 0.36)
                {
                    float e = pow(1.0 - anim.z / 0.36, 1.5);
                    float2 d = (uv - float2(0.29, 0.52)) * float2(aspect * 2.2, 0.72);
                    float r2 = dot(d, d);
                    float core = exp(-r2 * 16.0);
                    float wide = exp(-r2 * 3.2);
                    flare += (half3(4.5h, 3.9h, 2.5h) * (half)core + half3(3.0h, 1.35h, 0.14h) * (half)(wide * 0.95)) * (half)e;
                }
                return flare;
            }

            float ComputeSumiEInkExplosion(float2 uv, float aspect, float inkAge, float bleed, float phase)
            {
                float ink = 0.0;
                // Pre-shatter black radial spikes shooting outward from Zesshou (step_317_shot_4).
                if (bleed > 0.01)
                {
                    float2 dz = (uv - float2(0.80, 0.52)) * float2(aspect, 1.0);
                    float rz = length(dz);
                    float az = atan2(dz.y, dz.x);
                    float spike = pow(abs(sin(az * 13.0 + 0.4) * sin(az * 7.0 - 1.2)), 6.0);
                    float ring = smoothstep(0.06, 0.18, rz) * smoothstep(0.46, 0.20, rz);
                    ink = max(ink, spike * ring * bleed * 1.15);
                }
                // Post-white-flash radial black ink splatter droplets & soft ink smoke puffs (step_317_shot_6/7 -> step_143_shot_1).
                if (inkAge >= 0.0 && inkAge < 0.52)
                {
                    float t = saturate(inkAge / 0.52);
                    float env = smoothstep(0.0, 0.04, t) * pow(1.0 - t, 1.55);
                    float2 p = (uv - float2(0.49, 0.48)) * float2(aspect, 1.0);
                    float r = length(p);
                    float ang = atan2(p.y, p.x);
                    // Polar radial ink streaks blasting outward from the duelists.
                    float expand = 0.10 + (1.0 - pow(1.0 - t, 2.2)) * 0.62;
                    for (int l = 0; l < 2; l++)
                    {
                        float aScale = l == 0 ? 22.0 : 38.0;
                        float rScale = l == 0 ? 11.0 : 17.0;
                        float2 pg = float2(ang * aScale, (r - expand * (l == 0 ? 1.0 : 0.78)) * rScale);
                        float2 id = floor(pg);
                        float2 f = frac(pg) - 0.5;
                        float rnd = Hash21Sumi(id + float2(l * 31.7, 17.3));
                        if (rnd > 0.72)
                        {
                            float2 off = float2(Hash21Sumi(id + 5.1) - 0.5, Hash21Sumi(id + 9.7) - 0.5) * 0.45;
                            float2 d = f - off;
                            float rad = lerp(0.08, 0.24, (rnd - 0.72) / 0.28);
                            float drop = smoothstep(rad, rad * 0.25, length(d * float2(2.4, 0.55)));
                            float rMask = smoothstep(0.08, 0.20, r);
                            ink = max(ink, drop * rMask * env * 1.15);
                        }
                    }
                    // Soft swirling black ink smoke smudges where the kanji shattered (step_317_shot_6/7).
                    float smokeFade = pow(1.0 - saturate(inkAge / 0.30), 1.6);
                    if (smokeFade > 0.01)
                    {
                        float2 s1 = (uv - float2(0.75 + t * 0.08, 0.70 + t * 0.05)) * float2(aspect * 2.8, 3.4);
                        float2 s2 = (uv - float2(0.32 - t * 0.06, 0.64 + t * 0.04)) * float2(aspect * 2.4, 2.8);
                        float puff = exp(-dot(s1, s1) * 3.8) + exp(-dot(s2, s2) * 4.2) * 0.85;
                        ink = max(ink, saturate(puff * smokeFade * 0.92));
                    }
                }
                // Subtle lingering floating ink specks trailing behind the recoiling victim.
                float2 area = (uv - float2(0.41, 0.54)) * float2(aspect * 1.65, 2.1);
                float fEnv = exp(-dot(area, area) * 2.8);
                if (fEnv > 0.08)
                {
                    float2 gp = float2((uv.x + phase * 0.04) * aspect, uv.y - phase * 0.02) * 24.0;
                    float2 id = floor(gp);
                    float2 f = frac(gp) - 0.5;
                    float rnd = Hash21Sumi(id + 41.7);
                    if (rnd > 0.93)
                    {
                        float2 d = f - (float2(Hash21Sumi(id + 3.1), Hash21Sumi(id + 9.4)) - 0.5) * 0.44;
                        float rad = lerp(0.035, 0.095, (rnd - 0.93) / 0.07);
                        ink = max(ink, smoothstep(rad, rad * 0.35, length(d * float2(0.7, 1.7))) * fEnv * 0.85);
                    }
                }
                return saturate(ink);
            }

            float SampleKanjiChannel(float2 kUV, float2 colCenter, float age, float bleed, int channel)
            {
                float slam = age >= 0.0 ? (1.0 - pow(1.0 - saturate(age / 0.09), 3.0)) : 1.0;
                float sc = lerp(1.26, 1.0, slam);
                float2 cuv = (kUV - colCenter) / sc + colCenter;
                if (cuv.x < 0.0 || cuv.x > 1.0 || cuv.y < 0.0 || cuv.y > 1.0) return 0.0;
                half3 c0 = SAMPLE_TEXTURE2D_LOD(_FbtSumiEKanjiTex, sampler_FbtSumiEKanjiTex, cuv, 0).rgb;
                float baseVal = channel == 0 ? c0.r : (channel == 1 ? c0.g : c0.b);
                if (bleed <= 0.005) return baseVal;
                // Expanding wet-ink blot bleed right before kanji shatter (step_317_shot_4).
                float rad = 0.006 + bleed * 0.036;
                float acc = baseVal * 0.28;
                float2 dirs[4] = { float2(1.0, 0.0), float2(-1.0, 0.0), float2(0.0, 1.4), float2(0.0, -1.4) };
                for (int k = 0; k < 4; k++)
                {
                    half3 s = SAMPLE_TEXTURE2D_LOD(_FbtSumiEKanjiTex, sampler_FbtSumiEKanjiTex, saturate(cuv + dirs[k] * rad), 0).rgb;
                    float sv = channel == 0 ? s.r : (channel == 1 ? s.g : s.b);
                    acc += sv * 0.18;
                }
                return saturate(max(baseVal, acc * (1.0 + bleed * 1.15)));
            }

            half4 FragSumiE(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float sumiE = saturate(_SumiEParams.x);
                float crimson = saturate(_SumiEParams.y);
                float vigStrength = saturate(_SumiEParams.z);
                float flash = saturate(_SumiEParams.w);
                float aspect = max(0.5, _SumiEExtra.x);
                float2 px = _SumiEExtra.yz;
                float phase = _SumiEStamps.w;

                half3 sceneCol = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb;

                // Stage C: Dramatic darkened fiery crimson-amber arena; on high bgDark (Beat 3 / CrimsonPierce),
                // crushes street/buildings into near-pitch-black burnt crimson while keeping masked fighters & HDR VFX crisp!
                if (crimson > 0.001)
                {
                    float bgDark = saturate(_SumiEInk.z);
                    float2 vp = (uv - float2(0.50, 0.46)) * float2(1.04, 1.18);
                    float cVig = smoothstep(lerp(0.36, 0.14, bgDark), lerp(0.98, 0.72, bgDark), length(vp));
                    half maxCh = max(sceneCol.r, max(sceneCol.g, sceneCol.b));
                    float brightProtect = smoothstep(0.95, 2.3, (float)maxCh);
                    float fMask = bgDark > 0.15 ? SAMPLE_TEXTURE2D_LOD(_FbtSumiEMaskTex, sampler_FbtSumiEMaskTex, uv, 0).r * smoothstep(0.15, 0.55, bgDark) : 0.0;
                    float fighterKeep = smoothstep(0.15, 0.65, fMask);

                    half luma = dot(sceneCol, half3(0.299h, 0.587h, 0.114h));
                    half darkScale = (half)lerp(0.92, 0.07, bgDark);
                    half cool = (half)saturate(_SumiECoolPalette);
                    half3 warmBg = half3(luma * darkScale + (half)lerp(0.045, 0.009, bgDark),
                                         luma * darkScale * 0.24h + (half)lerp(0.010, 0.002, bgDark),
                                         luma * darkScale * 0.10h + (half)lerp(0.004, 0.001, bgDark));
                    half3 coolBg = half3(luma * darkScale * 0.28h + (half)lerp(0.006, 0.002, bgDark),
                                         luma * darkScale * 0.48h + (half)lerp(0.014, 0.004, bgDark),
                                         luma * darkScale * 0.92h + (half)lerp(0.036, 0.010, bgDark));
                    half3 tintBase = lerp(sceneCol * half3(1.05h, 0.60h, 0.44h), sceneCol * half3(0.62h, 0.78h, 1.06h), cool);
                    half3 bgCol = lerp(tintBase, lerp(warmBg, coolBg, cool), (half)lerp(0.48, 0.96, bgDark));
                    bgCol *= (half)lerp(1.0, lerp(0.14, 0.04, bgDark), cVig * vigStrength);
                    // Subtle radial backlight right around the duelists & focal action.
                    float centerGlow = exp(-dot((uv - float2(0.46, 0.48)) * float2(1.1, 1.6), (uv - float2(0.46, 0.48)) * float2(1.1, 1.6)) * 2.2) * bgDark;
                    bgCol += lerp(half3(0.055h, 0.016h, 0.005h), half3(0.014h, 0.040h, 0.072h), cool) * (half)centerGlow;
                    half3 warmFighter = sceneCol * half3(1.22h, 0.95h, 0.84h) + half3(0.035h, 0.014h, 0.006h);
                    half3 coolFighter = sceneCol * half3(1.08h, 1.14h, 1.24h) + half3(0.008h, 0.020h, 0.036h);
                    half3 fighterCol = lerp(warmFighter, coolFighter, cool);
                    half3 graded = lerp(bgCol, fighterCol, (half)(fighterKeep * 0.88));
                    graded = lerp(graded, sceneCol * half3(1.10h, 0.98h, 0.94h), (half)(brightProtect * 0.95));
                    sceneCol = lerp(sceneCol, graded, (half)crimson);
                    if (sumiE <= 0.001 && _SumiEExtra.w > 0.005)
                        sceneCol += ComputeSumiEEmbers(uv, aspect, phase, _SumiEExtra.w);
                }

                // Stage D: Authentic FGO Sumi-E calligraphy scene OR high-contrast anime impact frame (_SumiEInk.w > 0 -> inverted black void + white/crimson silhouettes & speed-lines).
                if (sumiE > 0.001)
                {
                    float silFade = saturate(_SumiEInk.y);
                    float impactInv = saturate(_SumiEInk.w);
                    float2 vp = (uv - float2(0.50, 0.46)) * float2(1.14, 1.32);
                    float vig = smoothstep(0.24, 0.96, length(vp));
                    float grain = (Hash21Sumi(floor(uv * 320.0)) - 0.5) * 0.012;
                    float vigMul = vig * vigStrength * (1.0 - silFade * 0.72);
                    half cool = (half)saturate(_SumiECoolPalette);
                    half3 normalPaper = lerp(half3(0.86h, 0.85h, 0.87h), half3(0.022h, 0.022h, 0.026h), (half)vigMul);
                    half3 warmInvPaper = lerp(half3(0.014h, 0.006h, 0.010h), half3(0.24h, 0.012h, 0.018h), (half)(vig * vigStrength));
                    half3 coolInvPaper = lerp(half3(0.008h, 0.014h, 0.024h), half3(0.032h, 0.14h, 0.26h), (half)(vig * vigStrength));
                    half3 invertPaper = lerp(warmInvPaper, coolInvPaper, cool);
                    half3 paper = lerp(normalPaper, invertPaper, (half)impactInv);
                    paper = max(half3(0.0h, 0.0h, 0.0h), paper + (half)grain);

                    // Radial anime manga speed-lines around screen perimeter during impact frames.
                    if (impactInv > 0.01 || (_SumiEStamps.x + _SumiEStamps.y + _SumiEStamps.z <= 0.001 && _SumiEInk.x >= 0.0))
                    {
                        float2 sp = (uv - float2(0.50, 0.48)) * float2(aspect, 1.0);
                        float sr = length(sp);
                        float sang = atan2(sp.y, sp.x);
                        float ray1 = pow(abs(sin(sang * 29.0 + phase * 11.0)), 14.0);
                        float ray2 = pow(abs(sin(sang * 53.0 - phase * 17.0 + 1.3)), 18.0);
                        float speedLines = saturate((ray1 * 0.85 + ray2 * 0.65) * smoothstep(0.16, 0.56, sr));
                        half3 invLineCol = lerp(half3(1.15h, 0.22h, 0.18h), half3(0.68h, 0.94h, 1.25h), cool);
                        half3 lineCol = lerp(half3(0.02h, 0.01h, 0.02h), invLineCol, (half)impactInv);
                        paper = lerp(paper, lineCol, (half)(speedLines * lerp(0.55, 0.85, impactInv)));
                    }

                    // Golden-white starburst & vertical fire flares on each kanji slam (behind silhouettes, matching step_152_shot_7 & step_131_shot_3).
                    paper += ComputeKanjiBurstFlares(uv, aspect, _SumiEAnim);

                    // Aspect-preserving 16:9 kanji calligraphy sampling with per-column scale-slam & pre-shatter wet-ink bleed!
                    const float kanjiAspect = 16.0 / 9.0;
                    float2 kUV = (uv - 0.5) * 0.96;
                    if (aspect > kanjiAspect) kUV.x *= aspect / kanjiAspect;
                    else kUV.y *= kanjiAspect / aspect;
                    kUV += 0.5;

                    float bleed = saturate(_SumiEAnim.w);
                    if (kUV.x >= 0.0 && kUV.x <= 1.0 && kUV.y >= 0.0 && kUV.y <= 1.0)
                    {
                        float kR = _SumiEStamps.x > 0.005 ? SampleKanjiChannel(kUV, float2(0.81, 0.50), _SumiEAnim.x, bleed * 0.75, 0) * _SumiEStamps.x : 0.0;
                        float kG = _SumiEStamps.y > 0.005 ? SampleKanjiChannel(kUV, float2(0.38, 0.44), _SumiEAnim.y, bleed, 1) * _SumiEStamps.y : 0.0;
                        float kB = _SumiEStamps.z > 0.005 ? SampleKanjiChannel(kUV, float2(0.18, 0.50), _SumiEAnim.z, bleed, 2) * _SumiEStamps.z : 0.0;
                        float ink = saturate(kR + kG + kB);
                        float edgeSoft = lerp(0.42, 0.16, bleed);
                        paper = lerp(paper, half3(0.0h, 0.0h, 0.0h), (half)smoothstep(0.06, edgeSoft, ink));
                    }

                    // Pre-shatter ink spikes & post-white-flash radial ink splatter + smoke clouds!
                    float inkBurst = ComputeSumiEInkExplosion(uv, aspect, _SumiEInk.x, bleed, phase);
                    half3 burstCol = lerp(half3(0.0h, 0.0h, 0.0h), half3(1.15h, 0.94h, 0.90h), (half)impactInv);
                    paper = lerp(paper, burstCol, (half)(inkBurst * (1.0 - silFade)));

                    // 5-tap sub-pixel smoothed fighter silhouettes (jet-black on paper-white, or blazing white-crimson on inverted black void!).
                    float2 d = px * 0.75;
                    float m = SAMPLE_TEXTURE2D_LOD(_FbtSumiEMaskTex, sampler_FbtSumiEMaskTex, uv, 0).r * 0.40;
                    m += SAMPLE_TEXTURE2D_LOD(_FbtSumiEMaskTex, sampler_FbtSumiEMaskTex, uv + float2( d.x,  d.y), 0).r * 0.15;
                    m += SAMPLE_TEXTURE2D_LOD(_FbtSumiEMaskTex, sampler_FbtSumiEMaskTex, uv + float2(-d.x,  d.y), 0).r * 0.15;
                    m += SAMPLE_TEXTURE2D_LOD(_FbtSumiEMaskTex, sampler_FbtSumiEMaskTex, uv + float2( d.x, -d.y), 0).r * 0.15;
                    m += SAMPLE_TEXTURE2D_LOD(_FbtSumiEMaskTex, sampler_FbtSumiEMaskTex, uv + float2(-d.x, -d.y), 0).r * 0.15;
                    float fighterSil = smoothstep(0.16, 0.72, m);
                    half3 baseSil = lerp(half3(0.0h, 0.0h, 0.0h), half3(1.0h, 0.96h, 0.94h), (half)impactInv);
                    half3 silTarget = lerp(baseSil, paper, (half)smoothstep(0.0, 1.0, silFade));
                    half3 sumiCol = lerp(paper, silTarget, (half)fighterSil);

                    sumiCol += ComputeSumiEEmbers(uv, aspect, phase, _SumiEExtra.w);
                    sceneCol = lerp(sceneCol, sumiCol, (half)sumiE);
                }

                // Crisp anime white entry, kanji-shatter flash, & pure white exit dissolve.
                sceneCol = lerp(sceneCol, half3(1.0h, 1.0h, 1.0h), (half)flash);

                return half4(sceneCol, 1.0h);
            }
            ENDHLSL
        }

        // Pass 10: Subtle inner anatomy overlap ink on Fbt/HeroLit opaque pixels (Stencil == 32).
        // Separates arm-over-torso, hair-over-face, collar, and weapon overlaps without shrinking outer limbs.
        Pass
        {
            Name "HeroCharacterInk"
            Blend DstColor Zero
            ZWrite Off
            ZTest Always
            Cull Off
            Stencil
            {
                Ref 32
                ReadMask 32
                Comp Equal
            }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertHeroInk
            #pragma fragment FragHeroInk
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float4 _HeroInkTexelSize; // (1/w, 1/h, w, h)
            float _MapNightShare;

            struct AttributesHeroInk
            {
                uint vertexID : SV_VertexID;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsHeroInk
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            VaryingsHeroInk VertHeroInk(AttributesHeroInk input)
            {
                VaryingsHeroInk output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                return output;
            }

            float EvalInkPairJump(float dC, float dA, float dB, float thinThresh)
            {
                float dMax = max(dA, dB);
                float dMin = min(dA, dB);
                float drop = max(0.0, dMax - dC);
                float oppSlope = max(0.0, dC - dMin);
                float jump = max(0.0, drop - oppSlope * 1.85);
                float bothFar = smoothstep(thinThresh * 0.5, thinThresh * 1.5, dMin - dC);
                return jump * lerp(1.0, 0.25, bothFar);
            }

            half4 FragHeroInk(VaryingsHeroInk input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float rawC = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    if (rawC <= 0.00001) discard;
                #else
                    if (rawC >= 0.99999) discard;
                #endif
                float dC = LinearEyeDepth(rawC, _ZBufferParams);

                float radiusPx = lerp(1.15, 0.88, saturate((dC - 4.0) / 14.0));
                float2 px = _HeroInkTexelSize.xy * radiusPx;
                float2 dpx = px * 0.70710678;

                float dL  = LinearEyeDepth(SampleSceneDepth(saturate(uv + float2(-px.x,  0.0))), _ZBufferParams);
                float dR  = LinearEyeDepth(SampleSceneDepth(saturate(uv + float2( px.x,  0.0))), _ZBufferParams);
                float dU  = LinearEyeDepth(SampleSceneDepth(saturate(uv + float2( 0.0,  px.y))), _ZBufferParams);
                float dD  = LinearEyeDepth(SampleSceneDepth(saturate(uv + float2( 0.0, -px.y))), _ZBufferParams);
                float dUL = LinearEyeDepth(SampleSceneDepth(saturate(uv + float2(-dpx.x,  dpx.y))), _ZBufferParams);
                float dDR = LinearEyeDepth(SampleSceneDepth(saturate(uv + float2( dpx.x, -dpx.y))), _ZBufferParams);
                float dUR = LinearEyeDepth(SampleSceneDepth(saturate(uv + float2( dpx.x,  dpx.y))), _ZBufferParams);
                float dDL = LinearEyeDepth(SampleSceneDepth(saturate(uv + float2(-dpx.x, -dpx.y))), _ZBufferParams);

                float innerThresh = max(0.068, dC * 0.0090);
                float jH  = EvalInkPairJump(dC, dL,  dR,  innerThresh);
                float jV  = EvalInkPairJump(dC, dU,  dD,  innerThresh);
                float jD1 = EvalInkPairJump(dC, dUL, dDR, innerThresh);
                float jD2 = EvalInkPairJump(dC, dUR, dDL, innerThresh);

                float jump = max(max(jH, jV), max(jD1, jD2));
                // Keep inner pass delicate (~0.40) so thin limbs keep full silhouette width while Pass 11 frames outside.
                float edge = smoothstep(innerThresh, innerThresh * 2.5, jump) * 0.42;

                float distFade = 1.0 - smoothstep(20.0, 38.0, dC) * 0.60;
                edge *= distFade;
                if (edge <= 0.005) discard;

                half trueNight = smoothstep(0.62h, 0.96h, saturate((half)_MapNightShare));
                half3 inkMult = lerp(half3(0.24h, 0.21h, 0.30h), half3(0.45h, 0.45h, 0.54h), trueNight);
                half3 mult = lerp(half3(1.0h, 1.0h, 1.0h), inkMult, (half)edge);
                return half4(mult, 1.0h);
            }
            ENDHLSL
        }

        // Pass 11: LoL / Eternal Return 1.15 px outer dark silhouette contour (Stencil != 32).
        // Samples the visible FbtHeroMask R8 buffer via Blitter (_BlitTexture) and darkens the 1 px background border
        // around every hero via multiplicative Blend DstColor Zero so dark & light heroes pop without thinning limbs.
        Pass
        {
            Name "HeroOuterInk"
            Blend DstColor Zero
            ZWrite Off
            ZTest Always
            Cull Off
            Stencil
            {
                Ref 32
                ReadMask 32
                Comp NotEqual
            }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment FragOuterInk
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _HeroInkTexelSize; // (1/w, 1/h, w, h)
            float _MapNightShare;

            half SampleHeroMask(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, saturate(uv), 0).r;
            }

            half4 FragOuterInk(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float2 px = _HeroInkTexelSize.xy * 1.15;
                float2 dpx = _HeroInkTexelSize.xy * 0.85;

                half mCard = max(
                    max(SampleHeroMask(uv + float2( px.x,  0.0)), SampleHeroMask(uv + float2(-px.x,  0.0))),
                    max(SampleHeroMask(uv + float2( 0.0,  px.y)), SampleHeroMask(uv + float2( 0.0, -px.y))));
                half mDiag = max(
                    max(SampleHeroMask(uv + float2( dpx.x,  dpx.y)), SampleHeroMask(uv + float2(-dpx.x,  dpx.y))),
                    max(SampleHeroMask(uv + float2( dpx.x, -dpx.y)), SampleHeroMask(uv + float2(-dpx.x, -dpx.y))));

                half edge = max(mCard, mDiag * 0.82h);
                if (edge <= 0.02h) discard;

                half trueNight = smoothstep(0.62h, 0.96h, saturate((half)_MapNightShare));
                half3 outerMult = lerp(half3(0.22h, 0.19h, 0.27h), half3(0.46h, 0.46h, 0.54h), trueNight);
                half3 mult = lerp(half3(1.0h, 1.0h, 1.0h), outerMult, saturate(edge * 0.86h));
                return half4(mult, 1.0h);
            }
            ENDHLSL
        }
    }
}
