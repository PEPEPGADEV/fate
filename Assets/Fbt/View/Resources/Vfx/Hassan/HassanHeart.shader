Shader "Fbt/HassanHeart"
{
    Properties
    {
        _NoiseTex ("Muscle Vein Noise", 2D) = "gray" {}
        _Beat ("Cardiac Beat", Range(0, 1)) = 0
        _Urgency ("Urgency", Range(0, 1)) = 0
        _Squeeze ("Crush Squeeze", Range(0, 1)) = 0
        _Clock ("Clock", Float) = 0
        _Alpha ("Alpha", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry+5"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float _Beat;
                float _Urgency;
                float _Squeeze;
                float _Clock;
                float _Alpha;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                // r = AO / dark lumen cavity (0.04 = severed vessel hole, 0.88 = outer flesh)
                // g = tissue type (0 = ventricle muscle, 0.50 = venous trunk [vena cava / pulm], 1.0 = arterial aorta + branches)
                // b = sculpted coronary artery / sulcus mask
                // a = atrial vs ventricular height mask
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float3 posWS      : TEXCOORD1;
                float3 posOS      : TEXCOORD2;
                float3 normalOS   : TEXCOORD3;
                float4 vcol       : TEXCOORD4;
            };

            float SampleTriplanarNoise(float3 p, float3 n, float scale)
            {
                float3 w = abs(n);
                w = pow(w, 3.0);
                w /= max(w.x + w.y + w.z, 1e-4);
                float nx = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, p.zy * scale).r;
                float ny = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, p.xz * scale).r;
                float nz = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, p.xy * scale).r;
                return nx * w.x + ny * w.y + nz * w.z;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 p = IN.positionOS.xyz;
                float3 n = normalize(IN.normalOS);

                // Two-phase anatomical contraction: atria beat slightly softer than muscular ventricles
                float isAtria = saturate(IN.color.a);
                float vesselMask = smoothstep(0.25, 0.75, IN.color.g);
                float ventBeat = _Beat * (1.0 - vesselMask * 0.65);
                float beatExpand = lerp(ventBeat, _Beat * 0.50, isAtria);

                p += n * (beatExpand * 0.052 * (1.0 - _Squeeze * 0.65));

                // Violent fist-crush deformation during 0.42 s detonation buildup
                if (_Squeeze > 0.001)
                {
                    float sq = _Squeeze * _Squeeze;
                    float jitter = sin(_Clock * 72.0 + p.y * 17.0 + p.x * 13.0) * 0.024 * _Squeeze;
                    p.x *= lerp(1.0, 0.70, sq);
                    p.z *= lerp(1.0, 0.74, sq);
                    p.y *= lerp(1.0, 1.13, sq);
                    p += n * jitter;
                }

                OUT.posWS = TransformObjectToWorld(p);
                OUT.positionCS = TransformWorldToHClip(OUT.posWS);
                OUT.normalWS = TransformObjectToWorldNormal(n);
                OUT.posOS = IN.positionOS.xyz;
                OUT.normalOS = n;
                OUT.vcol = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(IN.posWS));
                float3 L1 = normalize(float3(0.45, 0.85, 0.35));
                float3 L2 = normalize(float3(-0.62, 0.25, -0.74));

                float ao = saturate(IN.vcol.r);
                float tissue = saturate(IN.vcol.g);
                float groove = saturate(IN.vcol.b);
                float atria = saturate(IN.vcol.a);

                // Seamless 3D triplanar organic tissue grain (zero UV seams, zero horizontal zebra stripes!)
                float3 nOS = normalize(IN.normalOS);
                float nCoarse = SampleTriplanarNoise(IN.posOS + float3(0.11, 0.07, 0.19), nOS, 0.85);
                float nFine   = SampleTriplanarNoise(IN.posOS + float3(-0.37, 0.29, 0.13), nOS, 2.25);
                float organic = lerp(0.82, 1.14, nCoarse * 0.65 + nFine * 0.35);

                // Distinct anatomical tissue regions:
                // - Ventricular myocardium: rich deep arterial blood-crimson (NEVER washed-out pink!)
                // - Venous trunks (Superior Vena Cava & Pulmonary Trunk, tissue ~0.50): dark venous blue-plum
                // - Arterial trunks (Aortic Arch + 3 branches, tissue ~1.00): bold ruby-scarlet muscular tube
                float venousMask   = saturate(1.0 - abs(tissue - 0.50) * 3.4);
                float arterialMask = smoothstep(0.70, 0.96, tissue);

                float3 muscleBase  = float3(0.36, 0.016, 0.024);
                float3 atriaDark   = float3(0.20, 0.012, 0.036);
                float3 venousTint  = float3(0.13, 0.028, 0.115); // unmistakable dark bluish-plum vena cava / pulmonary
                float3 aortaTint   = float3(0.50, 0.032, 0.038); // bold arterial ruby red

                float3 albedo = lerp(muscleBase, atriaDark, atria * 0.52);
                albedo = lerp(albedo, venousTint, venousMask * 0.88);
                albedo = lerp(albedo, aortaTint, arterialMask * 0.85);

                // Darken pericardial sulcus & severed hollow vessel lumens
                float lumenMask = smoothstep(0.16, 0.04, ao);
                albedo *= organic * lerp(0.22, 1.08, ao);
                albedo = lerp(albedo, float3(0.03, 0.002, 0.005), lumenMask);

                // Slightly darker bruised pressure tone during crush squeeze so scarlet cracks pop sharply
                albedo *= lerp(1.0, 0.68, _Squeeze);

                // Crisp anime-organic lighting: rich shadowed undersides + wet glossy specular bead
                float ndl1 = saturate(dot(N, L1));
                float ndl2 = saturate(dot(N, L2));
                float wrap = saturate((dot(N, L1) + 0.35) / 1.35);
                float3 H = normalize(L1 + V);
                float wetSpec = pow(saturate(dot(N, H)), 54.0) * (0.62 * ao) * (1.0 - lumenMask);
                float wetGlint = pow(saturate(dot(N, H)), 14.0) * (0.14 * ao) * (1.0 - lumenMask);

                float3 lit = albedo * (0.28 + 1.05 * wrap + 0.22 * ndl2);
                lit += float3(0.95, 0.32, 0.30) * wetGlint;
                lit += float3(1.00, 0.72, 0.68) * wetSpec;

                // Crisp dark-ink Fresnel contour so the heart stays razor-sharp against sunlit sidewalk tiles!
                float ndv = saturate(dot(N, V));
                float inkEdge = smoothstep(0.08, 0.32, ndv);
                lit *= lerp(0.14, 1.0, inkEdge);

                // Pulsing arterial glow strictly inside sculpted coronary sulcus / branching coronary vessels
                float pulsePower = (0.30 + 0.70 * _Beat) * lerp(0.45, 1.30, _Urgency);
                float3 coronaryGlow = float3(1.35, 0.07, 0.06) * groove * pulsePower * (1.0 - lumenMask);

                // Subtle deep crimson rim on heartbeat systole
                float fresnel = pow(1.0 - ndv, 3.0);
                float3 sssRim = float3(0.75, 0.03, 0.05) * fresnel * (0.35 + 0.65 * _Beat) * inkEdge * (1.0 - lumenMask);

                // Sharp branching rupture cracks glowing hot crimson-amber as Hassan crushes the heart
                float crackRidge = pow(1.0 - abs(nFine * 2.0 - 1.0), 10.0);
                float crackMask = saturate(crackRidge * 1.45 + groove * 0.85) * (1.0 - lumenMask);
                float3 crushCracks = float3(2.85, 0.28, 0.08) * crackMask * (_Squeeze * _Squeeze) * (0.85 + 0.35 * sin(_Clock * 44.0));

                float3 finalCol = lit + coronaryGlow + sssRim + crushCracks;
                return half4(finalCol, _Alpha);
            }
            ENDHLSL
        }
    }
}
