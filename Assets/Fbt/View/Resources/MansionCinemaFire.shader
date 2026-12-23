Shader "Fbt/MansionCinemaFire"
{
    Properties
    {
        [MainTexture] _MainTex ("Flipbook Texture", 2D) = "white" {}
        _Mode ("Mode (0=FluidFlame, 1=UnderlitSmoke, 2=FireBloom, 3=AshFlake, 4=CombustionCore)", Float) = 0
        _SoftDepth ("Soft Particle Depth (m)", Float) = 0.55
        _Intensity ("Intensity", Float) = 1.0
        _UseFow ("Respect Fog Of War (0/1)", Float) = 0.0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+15"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "MansionCinemaFirePass"
            Blend [_SrcBlend] [_DstBlend], One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            TEXTURE2D(_FbtFowTex);
            SAMPLER(sampler_FbtFowTex);
            float4 _FbtFowBounds;
            float4 _FbtFowTexelSize;
            float _FbtFowEnabled;

            float _Mode;
            float _SoftDepth;
            float _Intensity;
            float _UseFow;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv0        : TEXCOORD0;
                float2 uv1        : TEXCOORD1;
                float3 uv2        : TEXCOORD2; // x = flipbook blend (0..1), y = heat (fire) or underGlow (smoke), z = min FoW visibility floor (0..1)
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv0        : TEXCOORD0;
                float2 uv1        : TEXCOORD1;
                float3 uv2        : TEXCOORD2;
                float4 color      : COLOR;
                float3 posWS      : TEXCOORD3;
            };

            float SampleCinemaFireFow(float3 posWS)
            {
                float2 fowUV = saturate((posWS.xz * 100.0 - _FbtFowBounds.xy) * _FbtFowBounds.zw);
                float2 d = _FbtFowTexelSize.xy * 0.85;
                float vis = SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, fowUV, 0).r * 4.0
                    + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2( d.x,  d.y)), 0).r
                    + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2(-d.x,  d.y)), 0).r
                    + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2( d.x, -d.y)), 0).r
                    + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2(-d.x, -d.y)), 0).r;
                return smoothstep(0.06, 0.52, vis * 0.125);
            }

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vp = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = vp.positionCS;
                OUT.uv0 = IN.uv0;
                OUT.uv1 = IN.uv1;
                OUT.uv2 = IN.uv2;
                OUT.color = IN.color;
                OUT.posWS = vp.positionWS;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float4 s0 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv0);
                float4 s1 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv1);
                float4 s = lerp(s0, s1, saturate(IN.uv2.x));

                float softFade = 1.0;
                if (_SoftDepth > 0.01)
                {
                    float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS.xy);
                    float rawDepth = SampleSceneDepth(screenUV);
                    float sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                    float fragEye = LinearEyeDepth(IN.positionCS.z, _ZBufferParams);
                    softFade = saturate((sceneEye - fragEye) / _SoftDepth);
                }

                float fowGain = 1.0;
                if (_UseFow > 0.5 && _FbtFowEnabled > 0.5)
                {
                    float fowVis = SampleCinemaFireFow(IN.posWS);
                    fowGain = lerp(saturate(IN.uv2.z), 1.0, fowVis);
                }

                if (_Mode < 0.5)
                {
                    // Mode 0: Rising fluid-sim FumeFX licking flames (`fire_burning_character.png`)
                    // Deep molten crimson -> rich fiery orange -> warm golden heart (minimal blue so stacked flames NEVER clip to flat white!)
                    float lum = max(s.r, max(s.g, s.b));
                    float rawD = saturate(s.a * (0.45 + 0.55 * lum));
                    float shape = smoothstep(0.08, 0.88, rawD);
                    float heat = saturate(pow(rawD, 0.92) * (0.45 + 0.65 * IN.uv2.y));

                    float3 colDeep   = float3(0.88, 0.035, 0.004);
                    float3 colOrange = float3(1.85, 0.34,  0.016);
                    float3 colCore   = float3(2.45, 1.15,  0.14);

                    float3 fireRgb = lerp(colDeep, colOrange, smoothstep(0.10, 0.58, heat));
                    fireRgb = lerp(fireRgb, colCore, smoothstep(0.60, 0.96, heat));
                    float a = saturate(shape * IN.color.a * softFade * fowGain);
                    return half4((half3)(fireRgb * IN.color.rgb * _Intensity), (half)a);
                }
                else if (_Mode < 1.5)
                {
                    // Mode 1: Volumetric rolling charcoal soot smoke (`smoke_loop.png`), warmly underlit amber from flames below!
                    float smokeD = saturate(s.a);
                    float alpha = saturate(smokeD * IN.color.a * softFade * fowGain);
                    float shade = dot(s.rgb, float3(0.3, 0.59, 0.11));
                    float3 soot = float3(0.024, 0.018, 0.020) * (0.48 + 0.90 * shade);
                    float rimScatter = (1.0 - smoothstep(0.20, 0.86, smokeD)) * 0.82 + 0.20;
                    float underGlow = saturate(IN.uv2.y) * rimScatter;
                    float3 lit = soot + float3(1.05, 0.24, 0.030) * (underGlow * _Intensity);
                    return half4((half3)(lit * IN.color.rgb), (half)alpha);
                }
                else if (_Mode < 2.5)
                {
                    // Mode 2: Soft radial volumetric fire-scatter atmospheric glow / spark (cubic radial falloff -> ZERO halo ring edges!)
                    float rDist = length(IN.uv0 * 2.0 - 1.0);
                    float radMask = 1.0 - smoothstep(0.0, 0.92, rDist);
                    float texLum = dot(s.rgb, float3(0.33, 0.34, 0.33));
                    float g = texLum * radMask * radMask * radMask;
                    float a = saturate(g * IN.color.a * softFade * fowGain);
                    return half4((half3)(IN.color.rgb * _Intensity), (half)a);
                }
                else if (_Mode < 3.5)
                {
                    // Mode 3: Charred floating ash flakes with smoldering orange-crimson glowing rims!
                    float a = saturate(s.a * IN.color.a * softFade * fowGain);
                    float emberEdge = saturate(s.r * 2.4 - s.b * 1.4);
                    float3 col = s.rgb * IN.color.rgb + float3(2.10, 0.50, 0.05) * (emberEdge * IN.uv2.y * _Intensity);
                    return half4((half3)col, (half)a);
                }
                else
                {
                    // Mode 4: Heavy alpha-blended billowing fluid combustion fireballs + dark soot outer shells (fire_particle_2.png)!
                    // Bright orange-gold areas emit rich HDR fire; grey-brown areas turn into dark smoky soot shells that give true 3D volume!
                    float a = saturate(s.a * 1.15 * IN.color.a * softFade * fowGain);
                    float sat = max(s.r, max(s.g, s.b)) - min(s.r, min(s.g, s.b));
                    float fireMask = smoothstep(0.12, 0.55, sat) * smoothstep(0.10, 0.65, s.r);
                    float coreMask = smoothstep(0.35, 0.85, s.g) * fireMask;

                    float3 sootShell = float3(0.028, 0.016, 0.014) * (0.6 + 0.8 * s.b)
                                     + float3(0.26, 0.045, 0.006) * (IN.uv2.y * 0.65);
                    float3 blazeCol = lerp(float3(1.38, 0.18, 0.012), float3(2.35, 0.82, 0.07), coreMask)
                                    * (0.62 + 0.52 * IN.uv2.y) * _Intensity;
                    float3 finalCol = lerp(sootShell, blazeCol, fireMask * (0.45 + 0.62 * IN.uv2.y));
                    return half4((half3)(finalCol * IN.color.rgb), (half)a);
                }
            }
            ENDHLSL
        }
    }
}
