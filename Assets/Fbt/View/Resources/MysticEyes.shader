Shader "Fbt/MysticEyes"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        // Pass 0: Mystic Eyes of Death Perception (Tsukihime) — projects organic 3D world-space
        // crimson Lines of Death & Points of Death onto every surface (ground, walls, buildings,
        // props, units) via scene depth, with subtle atmospheric cooling and escalating eye-strain vignette.
        Pass
        {
            Name "MysticEyesComposite"
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment FragMysticEyes
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _MysticEyesParams; // x = intensity (0..1), y = strain (0..1), z = phase, w = aspect
            float4 _MysticEyesFocus;  // xyz = caster world pos, w = vision radius meters
            float4 _MysticEyesTexel;  // x = 1/w, y = 1/h, z = 0, w = 0
            float4 _MysticEyesPulse;  // x = pulse (0..1), y = shockProgress (0..1), z/w unused

            float2 Hash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            // Returns (edgeDist = F2 - F1, junctionDist = F3 - F1, cellIdHash)
            float3 VoronoiCrack2D(float2 p, float phase)
            {
                // Gentle non-folding organic Tsukihime warp (Jacobian stays strictly > 0 so cracks never bloat into blobs).
                float2 q = p;
                q += 0.21 * float2(
                    sin(p.y * 1.65 + 0.7) + 0.42 * cos(p.x * 2.55 - 1.2),
                    cos(p.x * 1.75 - 0.5) + 0.42 * sin(p.y * 2.45 + 1.4));
                q += 0.065 * float2(
                    sin(q.y * 4.6 + phase * 0.50),
                    cos(q.x * 4.4 - phase * 0.44));

                float2 n = floor(q);
                float2 f = frac(q);

                float d1 = 8.0;
                float d2 = 8.0;
                float d3 = 8.0;
                float idHash = 0.0;

                [unroll]
                for (int j = -1; j <= 1; j++)
                {
                    [unroll]
                    for (int i = -1; i <= 1; i++)
                    {
                        float2 g = float2((float)i, (float)j);
                        float2 o = Hash22(n + g);
                        o = 0.14 + 0.72 * o;
                        float2 r = g + o - f;
                        float d = dot(r, r);
                        if (d < d1)
                        {
                            d3 = d2;
                            d2 = d1;
                            d1 = d;
                            idHash = o.x;
                        }
                        else if (d < d2)
                        {
                            d3 = d2;
                            d2 = d;
                        }
                        else if (d < d3)
                        {
                            d3 = d;
                        }
                    }
                }

                float s1 = sqrt(d1);
                float s2 = sqrt(d2);
                float s3 = sqrt(d3);
                return float3(s2 - s1, s3 - s1, idHash);
            }

            // Screen-space derivative anti-aliased triplanar Lines of Death:
            // stays razor-sharp and unbroken from close foreground to distant roofs with zero pixel speckles or blobs.
            void SampleTriplanarDeathLines(float3 posWS, float3 normalWS, float scale, float pxWidth, float phase,
                out float bedMask, out float lineMask, out float coreMask, out float pointMask)
            {
                float3 blend = abs(normalWS);
                blend = pow(max(blend, 0.001), 3.5);
                blend /= (blend.x + blend.y + blend.z);

                float3 vx = VoronoiCrack2D(posWS.yz * scale + float2(3.1, 7.4), phase);
                float3 vy = VoronoiCrack2D(posWS.xz * scale, phase);
                float3 vz = VoronoiCrack2D(posWS.xy * scale + float2(11.7, 2.3), phase);

                // Pick dominant weighted crack field; min-biased blend keeps seams continuous around 90-degree corners.
                float edge = vx.x * blend.x + vy.x * blend.y + vz.x * blend.z;
                float junc = vx.y * blend.x + vy.y * blend.y + vz.y * blend.z;
                float cellId = vx.z * blend.x + vy.z * blend.y + vz.z * blend.z;

                // Convert scalar distance to screen-space pixels via fwidth, clamped so world-space thickness never explodes.
                float edgeGrad = max(fwidth(edge), 0.0045);
                float juncGrad = max(fwidth(junc), 0.0065);
                float edgePx = edge / edgeGrad;
                float juncPx = junc / juncGrad;

                // Organic per-seam intensity & hairline thickness variation so main Lines of Death blaze
                // while secondary fractures whisper instead of looking like a uniform Voronoi grid.
                float seamVar = 0.55 + 0.45 * sin(posWS.x * 0.72 - posWS.z * 0.64 + posWS.y * 0.95 + cellId * 12.56);
                float wave = (0.72 + 0.28 * sin(posWS.x * 1.5 - posWS.z * 1.2 + posWS.y * 1.9 + phase * 2.4 + cellId * 6.28)) * lerp(0.70, 1.15, seamVar);
                float wPx = pxWidth * wave;

                float seamVis = smoothstep(0.18, 0.72, seamVar);
                bedMask = (1.0 - smoothstep(wPx * 0.85, wPx * 2.55, edgePx)) * seamVis;
                lineMask = (1.0 - smoothstep(wPx * 0.22, wPx * 1.18, edgePx)) * seamVis;
                coreMask = (1.0 - smoothstep(0.0, wPx * 0.42, edgePx)) * seamVis;
                // Crisp glowing Point of Death dot at triple fracture junctions.
                pointMask = (1.0 - smoothstep(wPx * 0.50, wPx * 1.95, juncPx)) * lerp(0.45, 1.0, seamVis);
            }

            half4 FragMysticEyes(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 src = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

                float intensity = saturate(_MysticEyesParams.x);
                if (intensity <= 0.001)
                    return src;

                float strain = saturate(_MysticEyesParams.y);
                float phase = _MysticEyesParams.z;
                float aspect = max(_MysticEyesParams.w, 0.25);
                float pulseBoost = saturate(_MysticEyesPulse.x);
                float shockProg = saturate(_MysticEyesPulse.y);

                float2 centered = (uv - 0.5) * float2(aspect, 1.0);
                float radial = length(centered);

                // Subtle ocular chromatic split at screen periphery (escalates gently with strain & spikes on shock/slice).
                float chromaAmt = (0.0012 + strain * 0.0028 + pulseBoost * 0.0042) * intensity * smoothstep(0.18, 0.95, radial);
                float3 col = src.rgb;
                if (chromaAmt > 0.0002)
                {
                    float2 dir = radial > 0.001 ? (uv - 0.5) / radial : float2(0.0, 0.0);
                    float rSplit = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, saturate(uv + dir * chromaAmt)).r;
                    float bSplit = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, saturate(uv - dir * chromaAmt)).b;
                    col = float3(rSplit, col.g, bSplit);
                }

                float rawDepth = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    bool isSky = rawDepth <= 0.0001;
                #else
                    bool isSky = rawDepth >= 0.9999;
                #endif

                float luma = dot(col, float3(0.299, 0.587, 0.114));

                // Tsukihime perceptual shift: cool midnight-indigo mundane world so glowing crimson Lines of Death blaze.
                float3 coolWorld = lerp(col, float3(luma * 0.68, luma * 0.74, luma * 0.90), (0.44 + 0.14 * strain) * intensity);
                col = lerp(col, coolWorld, 0.88);
                // Crisp micro-contrast so shadows deepen slightly while bright highlights stay readable.
                col = lerp(col, saturate((col - 0.45) * 1.12 + 0.45), 0.35 * intensity);

                if (!isSky)
                {
                    float3 posWS = ComputeWorldSpacePosition(uv, rawDepth, UNITY_MATRIX_I_VP);
                    float3 dpdx = ddx(posWS);
                    float3 dpdy = ddy(posWS);
                    float3 normalWS = SafeNormalize(cross(dpdx, dpdy));

                    float camDist = length(posWS - _WorldSpaceCameraPos);
                    float distFade = 1.0 - smoothstep(34.0, 92.0, camDist);

                    // Emphasize death fractures on characters, walls, pillars, and vehicles (non-flat surfaces).
                    float vertBoost = lerp(1.0, 1.42, saturate(1.0 - abs(normalWS.y)));

                    // Macro sweeping red Lines of Death across ground, buildings, walls, trees, and heroes (larger organic cells).
                    float macroBed, macroLine, macroCore, macroPoint;
                    SampleTriplanarDeathLines(posWS, normalWS, 0.24, 1.65, phase, macroBed, macroLine, macroCore, macroPoint);

                    // Secondary finer capillary death-fracture web (subtle when fresh, intensifies as Shiki's vision strains).
                    float fineBed, fineLine, fineCore, finePoint;
                    SampleTriplanarDeathLines(posWS + float3(5.3, 1.7, 9.1), normalWS, 0.64, 1.05, -phase * 0.85, fineBed, fineLine, fineCore, finePoint);
                    float fineWeight = lerp(0.24, 0.66, strain);

                    // Depth-discontinuity silhouette lines so heroes, enemies, pillars, and roof edges crackle with crimson.
                    float2 tx = _MysticEyesTexel.xy;
                    float linC = LinearEyeDepth(rawDepth, _ZBufferParams);
                    float linR = LinearEyeDepth(SampleSceneDepth(uv + float2(tx.x, 0.0)), _ZBufferParams);
                    float linL = LinearEyeDepth(SampleSceneDepth(uv - float2(tx.x, 0.0)), _ZBufferParams);
                    float linU = LinearEyeDepth(SampleSceneDepth(uv + float2(0.0, tx.y)), _ZBufferParams);
                    float linD = LinearEyeDepth(SampleSceneDepth(uv - float2(0.0, tx.y)), _ZBufferParams);
                    float depthGrad = (abs(linC - linR) + abs(linC - linL) + abs(linC - linU) + abs(linC - linD)) / max(linC, 1.0);
                    float silEdge = saturate((depthGrad - 0.040) * 8.0);
                    float silPulse = 0.68 + 0.32 * sin(posWS.x * 2.2 + posWS.y * 3.4 + posWS.z * 2.2 + phase * 3.5);
                    silEdge *= silPulse;

                    // Keep lines strongest inside/near visible zone while still softly bleeding into the fog edge.
                    float focusDist = length(posWS.xz - _MysticEyesFocus.xz);
                    float visMeters = max(_MysticEyesFocus.w, 1.8);
                    float visBoost = lerp(1.18, 0.42, smoothstep(visMeters * 0.72, visMeters * 1.45, focusDist));

                    // Expanding perceptual crimson shockwave radiating outward from Tohno on glasses-off / projectile slice.
                    float shockRing = 0.0;
                    if (pulseBoost > 0.001 && shockProg > 0.001)
                    {
                        float waveR = lerp(0.4, 17.5, shockProg);
                        float ringDist = abs(focusDist - waveR);
                        shockRing = (1.0 - smoothstep(0.0, 1.65, ringDist)) * pulseBoost;
                    }

                    float flare = 1.0 + pulseBoost * 0.50 + shockRing * 0.85;
                    float totalBed = saturate(macroBed + fineBed * fineWeight * 0.70 + silEdge * 0.50) * distFade * visBoost;
                    float totalLine = saturate((macroLine + fineLine * fineWeight) * vertBoost + silEdge * 0.62) * distFade * visBoost;
                    float totalCore = saturate((macroCore + fineCore * fineWeight * 0.70) * vertBoost + silEdge * 0.28) * distFade * visBoost;
                    float totalPoint = saturate(macroPoint + finePoint * 0.45) * distFade * visBoost;

                    // Thin dark velvet shadow under every crack makes deep crimson lines pop crisply on bright sunlit streets.
                    col *= 1.0 - saturate(totalBed * 0.48 * intensity);

                    // Deep Tsukihime blood-crimson fracture glow + razor-thin hot scarlet core + pulsing Points of Death.
                    float3 crimsonGlow = float3(1.12, 0.015, 0.045);
                    float3 hotCore = float3(1.55, 0.26, 0.32);
                    float3 pointColor = float3(1.75, 0.10, 0.16);

                    float pulse = (0.90 + 0.10 * sin(phase * 3.6)) * flare;
                    col = lerp(col, crimsonGlow * pulse, saturate(totalLine * 0.90 * intensity));
                    col += hotCore * (totalCore * 0.42 * intensity * pulse);
                    col += pointColor * (totalPoint * 0.62 * intensity * (0.85 + 0.30 * sin(phase * 5.2 + posWS.x + posWS.z)));
                    // Crisp translucent crimson wave glint on expanding shock front.
                    col += float3(1.10, 0.06, 0.10) * (shockRing * 0.24 * intensity * distFade);
                }

                // Sensory-overload / failing-vision migraine vignette around screen edges, growing tighter with strain.
                float vigStart = lerp(0.62, 0.30, strain);
                float vigEnd = lerp(1.12, 0.80, strain);
                float vig = smoothstep(vigStart, vigEnd, radial);
                float heartbeat = 0.88 + 0.12 * sin(phase * (2.6 + strain * 4.4));

                // Fine screen-space anti-aliased peripheral crimson capillary veins inside the outer vignette.
                float3 screenCrack = VoronoiCrack2D(centered * 5.4 + float2(0.0, phase * 0.025), phase * 0.50);
                float screenPx = screenCrack.x / max(fwidth(screenCrack.x), 0.0025);
                float edgeVeins = (1.0 - smoothstep(0.6, 2.2, screenPx)) * vig * vig * (0.26 + 0.66 * strain + pulseBoost * 0.35);

                float3 strainColor = float3(0.07, 0.004, 0.012);
                col = lerp(col, strainColor, vig * (0.28 + 0.58 * strain) * intensity * heartbeat);
                col += float3(1.08, 0.03, 0.07) * (edgeVeins * intensity * heartbeat);

                return half4((half3)col, src.a);
            }
            ENDHLSL
        }
    }
}
