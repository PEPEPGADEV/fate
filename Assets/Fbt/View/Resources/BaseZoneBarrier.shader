Shader "Fbt/BaseZoneBarrier"
{
    Properties
    {
        [HDR] _BarrierColor ("Barrier Color", Color) = (0.22, 0.74, 1.0, 1.0)
        [HDR] _TrimColor ("Trim Color", Color) = (1.0, 0.84, 0.42, 1.0)
        [HDR] _ImpactColor ("Impact Color", Color) = (1.0, 0.76, 0.28, 1.0)
        _Visibility ("Visibility", Range(0, 1)) = 1.0
        _Dissolve ("Dissolve", Range(0, 1)) = 0.0
        _Urgency ("Urgency", Range(0, 1)) = 0.0
        _RadiusMeters ("Radius Meters", Float) = 9.0
        _HeroPosWS ("Hero World Pos (xyz, active)", Vector) = (0, 0, 0, 0)
        _BreachMask ("Breach Sector Mask", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+10"
            "IgnoreProjector" = "True"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

        TEXTURE2D(_FbtFowTex);
        SAMPLER(sampler_FbtFowTex);
        float4 _FbtFowBounds;
        float4 _FbtFowTexelSize;
        float _FbtFowEnabled;
        float _FbtMapTime;
        float _FbtMapTimeActive;

        CBUFFER_START(UnityPerMaterial)
            float4 _BarrierColor;
            float4 _TrimColor;
            float4 _ImpactColor;
            float _Visibility;
            float _Dissolve;
            float _Urgency;
            float _RadiusMeters;
            float4 _HeroPosWS;
            float _BreachMask;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv0 : TEXCOORD0; // x = normalized circumference [0..1], y = normalized height [0..1]
            float2 uv1 : TEXCOORD1; // x = angle radians [0..2pi], y = meters above local ground
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float3 viewDirWS : TEXCOORD2;
            float2 uv0 : TEXCOORD3;
            float2 uv1 : TEXCOORD4;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings VertBarrier(Attributes input)
        {
            Varyings output;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
            output.positionWS = posWS;
            output.positionCS = TransformWorldToHClip(posWS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
            output.uv0 = input.uv0;
            output.uv1 = input.uv1;
            return output;
        }

        float SampleFowVisibility(float3 posWS)
        {
            if (_FbtFowEnabled < 0.5) return 1.0;
            float2 fowUV = saturate((posWS.xz * 100.0 - _FbtFowBounds.xy) * _FbtFowBounds.zw);
            float2 d = _FbtFowTexelSize.xy * 0.85;
            float vis = SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, fowUV, 0).r * 4.0
                + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2( d.x,  d.y)), 0).r
                + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2(-d.x,  d.y)), 0).r
                + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2( d.x, -d.y)), 0).r
                + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2(-d.x, -d.y)), 0).r;
            vis *= 0.125;
            return smoothstep(0.05, 0.40, vis);
        }

        float Hash21(float2 p)
        {
            p = frac(p * float2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return frac(p.x * p.y);
        }

        // Analytical hexagonal grid SDF: returns (edgeDistance [0..0.5], cellHash [0..1]).
        float2 HexGrid(float2 p, float wrapCols)
        {
            const float2 s = float2(1.0, 1.7320508);
            const float2 h = s * 0.5;
            float2 a = p - s * floor(p / s) - h;
            float2 ph = p - h;
            float2 b = ph - s * floor(ph / s) - h;
            float2 gv = dot(a, a) < dot(b, b) ? a : b;
            float2 id = floor((p - gv) / h + 0.5);
            float wrapId = wrapCols * 2.0;
            id.x = id.x - wrapId * floor(id.x / wrapId);

            float2 av = abs(gv);
            float edgeDist = 0.5 - max(dot(av, normalize(s)), av.x);
            return float2(edgeDist, Hash21(id));
        }

        half4 EvaluateBarrier(Varyings input, float isFrontWall)
        {
            if (_Visibility <= 0.002) discard;

            float fowMask = SampleFowVisibility(input.positionWS);
            if (fowMask < 0.004) discard;

            float v = saturate(input.uv0.y);
            float ang = input.uv1.x;
            float hGround = input.uv1.y;
            float tNow = _FbtMapTimeActive > 0.5 ? _FbtMapTime : _Time.y;

            // Seamless world-meter coordinates on the cylinder (wraps integer number of hex columns cleanly around 2*pi).
            const float hexCols = 64.0;
            float arcM = ang * max(1.0, _RadiusMeters);
            float hexX = (ang / 6.2831853) * hexCols;
            float hexY = (hGround / max(0.01, (6.2831853 * _RadiusMeters / hexCols))) - tNow * 0.34;
            float2 hex = HexGrid(float2(hexX, hexY), hexCols);
            float hexEdgeDist = hex.x;
            float cellHash = hex.y;

            // Shattered wall sections (16 sectors aligned with the 16 vertical energy ribs).
            float breachEdgeGlow = 0.0;
            uint breachMask = (uint)floor(_BreachMask + 0.5);
            if (breachMask != 0u)
            {
                float secPos = frac(ang / 6.2831853) * 16.0;
                int sec = (int)floor(secPos) & 15;
                float secFrac = frac(secPos);
                bool secBroken = ((breachMask >> sec) & 1u) != 0u;
                bool prevBroken = ((breachMask >> ((sec + 15) & 15)) & 1u) != 0u;
                bool nextBroken = ((breachMask >> ((sec + 1) & 15)) & 1u) != 0u;
                float jag = (sin(hGround * 5.2 + ang * 19.0) * 0.5 + sin(hGround * 11.7 - cellHash * 6.2831853) * 0.5) * 0.055;
                if (secBroken)
                {
                    // Leave tiny jagged crystal shards clinging to an adjacent intact rib; discard the open gap.
                    float nearPrev = prevBroken ? 1.0 : secFrac;
                    float nearNext = nextBroken ? 1.0 : (1.0 - secFrac);
                    float distToIntact = min(nearPrev, nearNext);
                    if (distToIntact > 0.045 + jag) discard;
                    breachEdgeGlow = 1.0;
                }
                else if (prevBroken || nextBroken)
                {
                    float dLeft = prevBroken ? secFrac : 1.0;
                    float dRight = nextBroken ? (1.0 - secFrac) : 1.0;
                    float dEdge = min(dLeft, dRight);
                    if (dEdge < max(0.0, -jag)) discard;
                    breachEdgeGlow = exp(-pow(max(0.0, dEdge) / 0.085, 2.0));
                }
            }

            // Smooth downward hex-panel dissolve when Buy Phase ends (_Dissolve 0 -> 1).
            float dissolveMask = 1.0;
            float dissolveFlash = 0.0;
            if (_Dissolve > 0.001)
            {
                float cutoff = 1.08 - _Dissolve * 1.28 + (cellHash - 0.5) * 0.20;
                float deltaD = cutoff - v;
                if (deltaD < -0.05) discard;
                dissolveMask = smoothstep(-0.04, 0.05, deltaD);
                dissolveFlash = exp(-pow(deltaD / 0.065, 2.0)) * saturate(_Dissolve * 4.0) * (1.0 - smoothstep(0.82, 1.0, _Dissolve));
            }

            // Crisp anti-aliased hexagonal energy lattice.
            float aaHex = max(fwidth(hexEdgeDist) * 1.35, 0.012);
            float hexLine = 1.0 - smoothstep(0.036 - aaHex, 0.048 + aaHex, hexEdgeDist);
            float hexGlow = exp(-pow(hexEdgeDist / 0.11, 2.0)) * 0.38;

            // Upward scanning energy ripple through the hex mesh.
            float scanPhase = frac(hGround * 0.42 - tNow * lerp(0.55, 1.25, _Urgency));
            float scanWave = pow(saturate(1.0 - scanPhase), 5.0) * smoothstep(0.0, 0.10, scanPhase);
            float cellPulse = 0.72 + 0.28 * sin(tNow * 2.4 + cellHash * 6.2831853);

            // 16 sleek architectural vertical energy ribs evenly spaced around the base.
            float ribCos = abs(cos(ang * 8.0)); // 16 peaks around [0..2pi]
            float ribLine = smoothstep(0.9945, 0.9996, ribCos);
            float ribGlow = pow(ribCos, 64.0) * 0.45;

            // Horizontal structural bands: ground seam, mid circuit belt, upper crown rim.
            float groundSeam = exp(-pow(max(0.0, hGround) / 0.24, 2.0));
            float groundCore = 1.0 - smoothstep(0.02, 0.10, abs(hGround - 0.05));
            float midBelt = exp(-pow((v - 0.46) / 0.018, 2.0)) * (0.45 + 0.55 * smoothstep(-0.2, 0.3, sin(ang * 32.0 + tNow * 1.4)));
            float topRim = exp(-pow((v - 0.93) / 0.026, 2.0)) * 0.92;
            float topFeather = 1.0 - smoothstep(0.94, 1.0, v);
            float bottomClip = smoothstep(-0.16, -0.02, hGround);

            // Scene depth intersection glow (traces crisp glowing contact seams on stairs, curbs, and buildings).
            float depthSeam = 0.0;
            {
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                float surfEye = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                float diffM = max(0.0, sceneEye - surfEye);
                float seam = exp(-diffM * 5.2) * smoothstep(0.0, 0.015, diffM + 0.02);
                // On the near wall (front), keep depth seam near ground so a hero standing right behind never gets a bright bar across their chest.
                float frontSeamGate = lerp(1.0, 1.0 - smoothstep(0.25, 0.65, hGround), isFrontWall);
                depthSeam = seam * frontSeamGate;
            }

            // View Fresnel makes the curved left & right walls of the cage pop dramatically.
            float3 n = SafeNormalize(input.normalWS);
            float3 viewDir = SafeNormalize(input.viewDirWS);
            float ndotv = saturate(abs(dot(n, viewDir)));
            float fresnel = pow(1.0 - ndotv, 1.65);

            // Tactile hero proximity barrier flare + concentric impact ripple when walking near the cage edge!
            float heroImpact = 0.0;
            float heroRipple = 0.0;
            if (_HeroPosWS.w > 0.5)
            {
                float3 heroChest = _HeroPosWS.xyz + float3(0.0, 1.15, 0.0);
                float3 dHero = input.positionWS - heroChest;
                float dist = length(float3(dHero.x, dHero.y * 0.55, dHero.z));
                float prox = saturate(1.0 - dist / 3.2);
                heroImpact = prox * prox;
                float ringPhase = frac(dist * 1.25 - tNow * 2.4);
                float ring = exp(-pow((ringPhase - 0.18) / 0.14, 2.0)) * heroImpact;
                heroRipple = ring * (0.55 + 0.85 * hexLine);
            }

            // Countdown urgency pulse during the final 1.5 s of Buy Phase.
            float urgencyPulse = 1.0 + _Urgency * (0.14 + 0.14 * sin(tNow * 14.0));

            // Near exterior wall (isFrontWall = 1) keeps hero readable through the middle while staying super crisp on frame/ribs/bottom/top.
            float centerCurtain = lerp(0.26, 0.11, isFrontWall);
            float hexStrength = lerp(0.56, 0.36, isFrontWall);
            float ribStrength = lerp(0.74, 0.58, isFrontWall);

            float frameEnergy = saturate(
                groundSeam * 0.78
                + groundCore * 0.55
                + depthSeam * 0.72
                + topRim * 0.82
                + midBelt * 0.42
                + ribLine * ribStrength
                + ribGlow * 0.32);

            float meshEnergy = (hexLine * hexStrength + hexGlow * 0.25) * (0.65 + 0.45 * cellPulse + scanWave * 0.85);
            float baseCurtain = (centerCurtain + fresnel * lerp(0.36, 0.26, isFrontWall)) * (0.42 + 0.58 * (1.0 - v * 0.45));

            float impactBoost = heroImpact * (0.35 + 0.95 * hexLine) + heroRipple * 0.65;

            float alpha = (baseCurtain + meshEnergy + frameEnergy * 0.85 + impactBoost + dissolveFlash * 1.15 + breachEdgeGlow * 0.95)
                * topFeather * bottomClip * urgencyPulse * dissolveMask * _Visibility * fowMask;
            alpha = saturate(alpha);
            if (alpha < 0.004) discard;

            // Color grading: deep dark-tinted arcane base for daylight contrast -> bright cyan barrier -> gold runic trim -> hot amber-white impact.
            half3 deepTint = _BarrierColor.rgb * 0.24h;
            half3 bodyCol = lerp(deepTint, _BarrierColor.rgb, (half)saturate(0.45 + hexLine * 0.65 + fresnel * 0.55 + scanWave * 0.45));
            float trimMix = saturate(ribLine * 0.78 + topRim * 0.72 + midBelt * 0.65 + groundCore * 0.65 + depthSeam * 0.35);
            half3 rgb = lerp(bodyCol, _TrimColor.rgb, (half)trimMix);

            // Shift toward bright warning amber-gold where hero pushes against the wall or along shattered fracture rims.
            float impMix = saturate(heroImpact * 0.96 + heroRipple * 0.85 + breachEdgeGlow * 0.85);
            rgb = lerp(rgb, _ImpactColor.rgb, (half)impMix);

            // White-hot energy sparks along ground core, hex impact edges, fractured borders, and dissolve frontier.
            half3 hotCore = half3(1.0h, 0.97h, 0.86h);
            float whiteMix = saturate(groundCore * 0.45 + heroImpact * hexLine * 0.42 + dissolveFlash * 0.85 + ribLine * topRim * 0.50 + breachEdgeGlow * 0.55);
            rgb = lerp(rgb, hotCore, (half)whiteMix);

            return half4(rgb, (half)alpha);
        }
        ENDHLSL

        // Pass 0: Far interior cylinder face (drawn first for clean back-to-front alpha sorting).
        Pass
        {
            Name "BaseBarrierBack"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Front

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertBarrier
            #pragma fragment FragBack

            half4 FragBack(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return EvaluateBarrier(input, 0.0);
            }
            ENDHLSL
        }

        // Pass 1: Near exterior cylinder face (drawn second; softer center keeps own hero crisp behind it).
        Pass
        {
            Name "BaseBarrierFront"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertBarrier
            #pragma fragment FragFront

            half4 FragFront(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return EvaluateBarrier(input, 1.0);
            }
            ENDHLSL
        }
    }
}
