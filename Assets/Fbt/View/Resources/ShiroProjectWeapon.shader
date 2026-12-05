// Gradual Fate "Trace On" weapon materialization shader (URP):
// _Progress 0..1 sweeps fine cyan-emerald magic-circuit traces from hilt (_ZMin) to tip (_ZMax),
// followed by a crystallization seam turning the blueprint into shaded brushed steel with dark hilt contrast.
Shader "Fbt/ShiroProjectWeapon"
{
    Properties
    {
        _BaseColor ("Steel Color", Color) = (0.82, 0.89, 0.96, 1.0)
        _GuardColor ("Guard Color", Color) = (0.36, 0.44, 0.56, 1.0)
        _EmissionColor ("Steel Rim Glow", Color) = (0.16, 0.62, 0.86, 1.0)
        _TraceColor ("Trace Circuit Color", Color) = (0.10, 0.95, 0.86, 1.0)
        _Progress ("Materialize Progress", Float) = 1.0
        _ZMin ("Object Z Min", Float) = -0.64
        _ZMax ("Object Z Max", Float) = 1.08
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }

        Pass
        {
            Name "ShiroProjectWeaponForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _GuardColor;
                half4 _EmissionColor;
                half4 _TraceColor;
                float _Progress;
                float _ZMin;
                float _ZMax;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float fogFactor : TEXCOORD3;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionOS = input.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionWS = pos.positionWS;
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                o.color = input.color;
                return o;
            }

            half4 Frag(Varyings input, FRONT_FACE_TYPE frontFace : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float span = max(0.01, _ZMax - _ZMin);
                float t = saturate((input.positionOS.z - _ZMin) / span);

                // Phase 1: blueprint scan reveals weapon cleanly from hilt (0) to tip (1).
                float scanHead = saturate(_Progress * 1.42);
                clip(scanHead - t + 0.002);

                // Phase 2: crystallization wave solidifies hologram into metallic steel.
                float solidHead = saturate((_Progress - 0.24) / 0.72);
                float solidMask = smoothstep(solidHead + 0.045, solidHead - 0.035, t);
                if (_Progress >= 0.995) solidMask = 1.0;

                float3 n = normalize(IS_FRONT_VFACE(frontFace, input.normalWS, -input.normalWS));
                float3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                Light mainLight = GetMainLight();
                float3 lightDir = normalize(mainLight.direction);
                float ndotl = saturate(dot(n, lightDir));
                float ndotlBack = saturate(dot(n, normalize(float3(-lightDir.x, 0.55, -lightDir.z))));
                float3 halfVec = normalize(lightDir + viewDir);
                float spec = pow(saturate(dot(n, halfVec)), 42.0);
                float fresnel = pow(1.0 - saturate(dot(n, viewDir)), 2.4);

                // Vertex color encodes part material: R = 1 blade steel, 0.5 guard/pommel, 0.12 dark wrapped grip.
                half partR = input.color.r;
                half bladeMask = smoothstep(0.70h, 0.95h, partR);
                half guardMask = smoothstep(0.30h, 0.65h, partR) * (1.0h - bladeMask);
                half3 gripCol = half3(0.11, 0.13, 0.18);
                half3 albedo = lerp(gripCol, _GuardColor.rgb, guardMask);
                albedo = lerp(albedo, _BaseColor.rgb, bladeMask);

                // Controlled brushed-steel shading (crisp metallic contrast, zero blown-out white hilt).
                half3 skyAmbient = half3(0.26, 0.32, 0.40) * albedo;
                half3 diffuse = mainLight.color * albedo * (0.34 + 0.66 * ndotl + 0.22 * ndotlBack);
                half specStrength = lerp(0.18h, 0.95h, max(bladeMask, guardMask * 0.7h));
                half3 specular = mainLight.color * half3(0.95, 0.98, 1.0) * (spec * specStrength);
                half rimWeight = lerp(0.08h, 0.52h, bladeMask) * fresnel;
                half3 steelRgb = skyAmbient + diffuse + specular + _EmissionColor.rgb * (rimWeight + 0.08h * bladeMask);

                // Completion glint right as the sword finishes materializing (0.86..0.99).
                float finishPulse = smoothstep(0.84, 0.94, _Progress) * smoothstep(1.0, 0.94, _Progress);
                float glintBand = exp(-abs(t - saturate((_Progress - 0.84) / 0.15)) * 18.0);
                steelRgb += half3(0.55, 0.96, 1.0) * (finishPulse * (0.30 + 0.85 * glintBand) * bladeMask);

                // Kinetic tip-strain heat & energy surge when _Progress > 1.0 (sword braking or carrying a target on its tip).
                float strain = saturate(_Progress - 1.0);
                float tipHeat = smoothstep(0.58, 1.0, t) * bladeMask * strain;
                float edgeSurge = (0.65 + 0.35 * sin(t * 22.0 + _Time.y * 38.0)) * bladeMask * strain;
                half3 heatCol = lerp(_TraceColor.rgb, half3(1.0, 0.98, 0.90), smoothstep(0.74, 1.0, t));
                steelRgb += heatCol * (tipHeat * 1.75 + edgeSurge * 0.30);

                // Fine organic Fate magic-circuit blueprint pattern (subtle hex/circuit veins, not chunky bars).
                float zFlow = input.positionOS.z * 11.5 - _Time.y * 1.8;
                float xScale = input.positionOS.x * 22.0;
                float cA = abs(frac(zFlow + xScale * 0.65) - 0.5);
                float cB = abs(frac(zFlow - xScale * 0.65) - 0.5);
                float cZ = abs(frac(input.positionOS.z * 8.0) - 0.5);
                float circuit = max(smoothstep(0.455, 0.495, cA), smoothstep(0.455, 0.495, cB));
                float pulseNode = smoothstep(0.45, 0.495, cZ) * circuit;
                float ridge = smoothstep(0.06, 0.0, abs(input.positionOS.x)) * 0.45;

                float scanEdge = exp(-abs(t - scanHead) * 34.0) * step(_Progress, 0.97);
                float solidSeam = exp(-abs(t - solidHead) * 24.0) * step(0.01, solidHead) * step(_Progress, 0.99);

                half3 traceRgb = _TraceColor.rgb * (0.42 + 1.15 * circuit + 0.95 * fresnel + ridge)
                    + half3(0.82, 1.0, 1.0) * (scanEdge * 1.9 + pulseNode * 0.85);
                half traceAlpha = saturate(0.22 + 0.55 * circuit + 0.58 * fresnel + scanEdge * 0.90);

                half3 finalRgb = lerp(traceRgb, steelRgb, solidMask) + half3(0.60, 0.98, 1.0) * (solidSeam * 1.35);
                half finalAlpha = lerp(traceAlpha, 1.0h, solidMask);
                finalRgb = MixFog(finalRgb, input.fogFactor);
                return half4(finalRgb, finalAlpha);
            }
            ENDHLSL
        }
    }
}
