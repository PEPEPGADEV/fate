// Pure cinematic optical companion to the 3D Fuyuki & hero-mesh collapse (FbtMapCommon + FbtHeroLighting):
// ZERO overlaid lines, ZERO honeycomb webs, ZERO cartoon drips, and ZERO muddy noise — instead enhances the
// crumbling 3D world with organic peripheral liquid-gravity warp, velvety edge darkening, directional chromatic
// lens split as consciousness slips, and a crisp single-beat glass-burst flash on Phase 3 entry.
Shader "Fbt/DelusionDecay"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "DelusionDecayComposite"
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment FragDelusionDecay
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _DelusionDecayParams; // x = decay (0..1), y = shatter (0..1), z = phase (sec), w = aspect

            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float Noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash12(i);
                float b = Hash12(i + float2(1.0, 0.0));
                float c = Hash12(i + float2(0.0, 1.0));
                float d = Hash12(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            half4 FragDelusionDecay(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;

                float decay = saturate(_DelusionDecayParams.x);
                float shatter = saturate(_DelusionDecayParams.y);
                float phase = _DelusionDecayParams.z;
                float aspect = max(0.5, _DelusionDecayParams.w);

                if (decay <= 0.001 && shatter <= 0.001)
                    return half4(SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb, 1.0h);

                float ramp = decay * decay * (3.0 - 2.0 * decay);
                float shatterPow = shatter * shatter;

                float2 p = (uv - 0.5) * float2(aspect, 1.0);
                float rad = length(p);
                float maxCorner = length(float2(0.5 * aspect, 0.5));
                float normRad = saturate(rad / maxCorner);
                float2 radDir = rad > 1e-4 ? (p / rad) : float2(0.0, 1.0);
                float edgeMask = smoothstep(0.28, 1.0, normRad);

                // ── 1. Optical Gravity Melt & Tunnel Pull (Subtle Peripheral Distortion Without Drawing Over the 3D World!) ──
                // Vertical organic melt ribbons softly drag pixels downward at the outer edges of vision.
                float meltCol = Noise2D(float2(uv.x * 20.0, uv.y * 2.2 + phase * 0.65)) * 0.62
                              + Noise2D(float2(uv.x * 48.0 + 3.1, uv.y * 4.5 + phase * 1.15)) * 0.38;
                float meltPullY = pow(saturate(meltCol), 1.8) * edgeMask * (0.042 * ramp);

                // Gentle peripheral barrel/tunnel pull + faint organic tremor at peak decay.
                float tunnelPull = edgeMask * edgeMask * (0.032 * ramp + 0.055 * shatterPow);
                float2 sampleUv = saturate(uv - radDir * tunnelPull * float2(1.0 / aspect, 1.0) + float2(0.0, meltPullY));

                // ── 2. Clean Peripheral Chromatic Focus Split (Center Stays 100% Razor Sharp!) ──
                float chromaAmt = (0.002 + 0.0085 * ramp + 0.014 * shatterPow) * edgeMask;
                float2 chromaVec = (radDir * 0.8 + float2(0.0, -0.35)) * chromaAmt * float2(1.0 / aspect, 1.0);

                half rCh = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, saturate(sampleUv + chromaVec), 0).r;
                half gCh = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, sampleUv, 0).g;
                half bCh = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, saturate(sampleUv - chromaVec), 0).b;
                half3 rgb = half3(rCh, gCh, bCh);

                // ── 3. Subtle Velvety Corner Vignette (Frames the 3D World Without Ever Crushing It Black!) ──
                float vig = smoothstep(lerp(1.05, 0.56, ramp), lerp(1.38, 1.12, ramp), normRad);
                half vigDark = (half)lerp(1.0, lerp(0.95, 0.58, ramp), vig);
                rgb *= vigDark;

                // Subtle cold-noir peripheral grade + ultra-fine cinema grain (zero snowy static!).
                half luma = dot(max(rgb, half3(0.0h, 0.0h, 0.0h)), half3(0.299h, 0.587h, 0.114h));
                rgb = lerp(rgb, half3(luma * 0.88h, luma * 0.90h, luma * 1.00h), (half)(ramp * 0.22 * edgeMask));
                float fineGrain = (Hash12(floor(uv * float2(1280.0, 720.0)) + floor(phase * 24.0) * 13.7) - 0.5) * 0.008 * ramp;
                rgb = max(half3(0.0h, 0.0h, 0.0h), rgb + (half)fineGrain);

                // ── 4. Crisp 0.26 s Phase-3 Reality-Break Flash (Zero Lingering Lines Over Hassan's Cinematic!) ──
                if (shatter > 0.001)
                {
                    float rimBurst = smoothstep(0.32, 1.02, normRad);
                    rgb += half3(0.85h, 0.06h, 0.08h) * (half)(rimBurst * shatterPow * 0.55);
                    rgb += half3(0.45h, 0.42h, 0.46h) * (half)(pow(shatterPow, 2.2) * 0.32 * (1.0 - normRad * 0.5));
                }

                return half4(rgb, 1.0h);
            }
            ENDHLSL
        }
    }
}
