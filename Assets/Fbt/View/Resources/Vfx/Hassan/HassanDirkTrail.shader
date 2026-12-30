Shader "Fbt/HassanDirkTrail"
{
    Properties
    {
        _NoiseTex ("Flow Noise (Authored)", 2D) = "gray" {}
        _StreakTex ("Slash Brushwork (Authored)", 2D) = "white" {}
        _DarkColor ("Shadow Ink Smoke Color", Color) = (0.012, 0.014, 0.020, 1)
        [HDR] _FilamentColor ("Air-Cut Filament HDR", Color) = (0.95, 1.02, 1.12, 1)
        [HDR] _BoostColor ("Vortex Gale Filament HDR", Color) = (2.35, 1.75, 0.72, 1)
        _Boosted ("Vortex Boosted (0..1)", Range(0.0, 1.0)) = 0.0
        _Phase ("Scroll Phase", Float) = 0.0
        _Alpha ("Master Alpha", Range(0.0, 1.0)) = 1.0
        _TrailFrac ("Visible Fraction From Head (0..1)", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+40"
            "IgnoreProjector" = "True"
        }

        // Sleek Heaven's Feel assassin slipstream strictly behind the black dirk's pommel:
        // slender torn ink-black shadow ribbon wisp in the core (clean contrast over bright sunlit tile)
        // framed by twin razor-thin aerodynamic slipstream filaments that bloom right behind the hilt
        // and gracefully taper/dissolve into the air — zero solid wedge, zero overlap on the knife.
        Pass
        {
            Name "HassanDirkTrail"
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _MapNightShare;

            TEXTURE2D(_NoiseTex);  SAMPLER(sampler_NoiseTex);
            TEXTURE2D(_StreakTex); SAMPLER(sampler_StreakTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _DarkColor;
                float4 _FilamentColor;
                float4 _BoostColor;
                float _Boosted;
                float _Phase;
                float _Alpha;
                float _TrailFrac;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0; // x = 0 (tail end) .. 1 (head behind pommel), y = 0 .. 1 across width
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                // f = 0 right behind dirk pommel (head), f = 1 at far tail tip
                float f = 1.0 - IN.uv.x;
                float visFrac = max(0.05, _TrailFrac);
                if (f > visFrac) discard;
                float u = saturate(f / visFrac); // normalized 0 (head) .. 1 (tail)

                float v = IN.uv.y; // 0 .. 1 across width
                float vSigned = (v - 0.5) * 2.0; // -1 .. +1
                float vCentered = abs(vSigned);
                float night = saturate(_MapNightShare);

                // Fast-scrolling authored turbulence along flight axis
                float scroll = _Phase * 4.8;
                float nA = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(u * 1.45 - scroll, v * 1.30 + 0.17)).r;
                float nB = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(u * 3.00 - scroll * 1.60, v * 2.10 + 0.61)).r;
                float brush = SAMPLE_TEXTURE2D(_StreakTex, sampler_StreakTex, float2(lerp(0.04, 0.96, u), lerp(0.08, 0.92, v))).r;
                float turb = nA * 0.58 + nB * 0.42;

                // Soft entry directly behind pommel + long sleek dissolve toward tail
                float headSoft = smoothstep(0.0, 0.08, u);
                float tailFade = pow(saturate(1.0 - u), 1.45);
                float env = headSoft * tailFade;

                // 1) Slender torn ink-black shadow stroke in the core (gives crisp silhouette contrast on sunlit Fuyuki concrete!)
                float sway = sin(u * 8.5 - scroll * 3.2) * 0.12 * (0.20 + 0.80 * u) + (turb - 0.5) * 0.22;
                float inkHalfW = lerp(0.28, 0.08, u);
                float vInk = abs(vSigned + sway);
                float inkMask = smoothstep(inkHalfW + 0.14, inkHalfW * 0.15, vInk)
                    * smoothstep(0.16 + u * 0.36, 0.58 + u * 0.24, turb * 0.68 + brush * 0.54);
                float darkAlpha = inkMask * env * lerp(0.72, 0.28, night) * _Alpha;

                // 2) Twin razor-thin aerodynamic slipstream filaments: open smoothly right behind the hilt,
                //    then gently curve back inward & dissolve as they trail off (sleek teardrop slipstream, never stiff railroad rails!)
                float spread = lerp(0.20, 0.66, sin(pow(u, 0.65) * 2.35));
                float waveA = (nA - 0.5) * 0.11 * (0.3 + 0.7 * u);
                float dOuter = abs(vCentered - spread + waveA);
                float twinLines = exp(-pow(dOuter / lerp(0.055, 0.078, u), 2.0)) * smoothstep(0.16, 0.66, turb + 0.32);

                // 3) Fine swirling inner air-cut thread (subtle silver on LVL 1; vivid desert-gold gale helix on LVL 2 Vortex-boosted!)
                float helix = sin(u * 12.5 - scroll * 5.0) * lerp(0.16, 0.32, _Boosted) * sin(u * 3.14159);
                float dHelix = abs(vSigned - helix);
                float helixLine = exp(-pow(dHelix / lerp(0.042, 0.072, _Boosted), 2.0))
                    * smoothstep(0.22, 0.72, brush * 0.50 + turb * 0.58)
                    * saturate(1.0 - u * 0.90);

                float filMask = saturate(twinLines * 0.94 + helixLine * lerp(0.42, 0.96, _Boosted)) * env;
                float filAlpha = filMask * lerp(0.72, 0.96, max(night, _Boosted)) * _Alpha;

                float3 filCol = lerp(_FilamentColor.rgb, _BoostColor.rgb, saturate(_Boosted));
                float3 darkCol = lerp(_DarkColor.rgb, float3(0.12, 0.08, 0.03), _Boosted * 0.45);

                float3 premulRgb = darkCol * darkAlpha + filCol * filAlpha * lerp(1.05, 1.48, max(night, _Boosted));
                float outAlpha = saturate(darkAlpha + filAlpha * lerp(0.34, 0.24, night));

                if (outAlpha < 0.004 && dot(premulRgb, premulRgb) < 1e-5) discard;
                return half4(premulRgb, outAlpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
