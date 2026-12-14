// Multi-mode URP shader for Bruno Bucciarati / Sticky Fingers zipper interior & trim:
//   Mode 0: Deep 24-step raymarched 3D pocket-dimension shaft (ribbed manga chamber walls,
//           receding luminous depth-contour rings, and 3-layer parallax sapphire-violet abyss)
//   Mode 1: Cream stitched cloth tape trim with squared-off ink-bordered end caps & contact shadow
//   Mode 2: Additive HDR gold-cobalt zipper spark & slider throat rip flash
Shader "Fbt/BrunoZipperVoid"
{
    Properties
    {
        _Mode ("Mode (0=Void, 1=ClothTape, 2=RipSpark)", Float) = 0.0
        _VoidDeepColor ("Void Abyss Color", Color) = (0.004, 0.005, 0.022, 1)
        _VoidWallColor ("Void Ribbed Wall Color", Color) = (0.088, 0.112, 0.365, 1)
        _VoidNebulaColor ("Void Sapphire Mist Color", Color) = (0.09, 0.38, 1.05, 1)
        _VoidVioletColor ("Void Deep Violet Color", Color) = (0.36, 0.12, 0.84, 1)
        [HDR] _EdgeEnergyColor ("Zip Edge Energy Color", Color) = (0.24, 0.74, 2.45, 1)
        [HDR] _SparkGoldColor ("Zip Spark Gold Color", Color) = (3.40, 2.35, 0.55, 1)
        _TapeColor ("Cloth Tape Color", Color) = (0.93, 0.90, 0.84, 1)
        _TapeInkColor ("Cloth Ink Color", Color) = (0.07, 0.05, 0.09, 1)
        _SliderU ("Slider Normalized U", Range(-0.2, 1.2)) = 0.75
        _FlashIntensity ("Slider Rip Flash", Range(0.0, 3.0)) = 0.65
        _Alpha ("Alpha", Range(0.0, 1.5)) = 1.0
        _Phase ("Animation Phase", Float) = 0.0
        _DepthScale ("Parallax Depth Scale", Range(0.0, 2.5)) = 1.25
        _SrcBlend ("Src Blend", Float) = 5
        _DstBlend ("Dst Blend", Float) = 10
        _ZOffset ("Depth Bias", Float) = -4.0
        _IgnoreFow ("Ignore FoW", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+15"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "BrunoZipperVoid"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset [_ZOffset], [_ZOffset]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_FbtFowTex);
            SAMPLER(sampler_FbtFowTex);
            float4 _FbtFowBounds;
            float4 _FbtFowTexelSize;
            float _FbtFowEnabled;

            CBUFFER_START(UnityPerMaterial)
                float _Mode;
                float4 _VoidDeepColor;
                float4 _VoidWallColor;
                float4 _VoidNebulaColor;
                float4 _VoidVioletColor;
                float4 _EdgeEnergyColor;
                float4 _SparkGoldColor;
                float4 _TapeColor;
                float4 _TapeInkColor;
                float _SliderU;
                float _FlashIntensity;
                float _Alpha;
                float _Phase;
                float _DepthScale;
                float _SrcBlend;
                float _DstBlend;
                float _ZOffset;
                float _IgnoreFow;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 tangentWS : TEXCOORD2;
                float3 bitangentWS : TEXCOORD3;
                float2 uv0 : TEXCOORD4;
                float2 uv1 : TEXCOORD5;
                float4 color : COLOR;
            };

            float SampleFow(float3 posWS, float3 nWS)
            {
                if (_IgnoreFow > 0.5 || _FbtFowEnabled < 0.5) return 1.0;
                // Offset wall samples outward into the open street cell so NavSightBlocked building walls never fade wall zippers.
                float3 samplePos = posWS + float3(nWS.x, 0.0, nWS.z) * 0.72;
                float2 fowUV = saturate((samplePos.xz * 100.0 - _FbtFowBounds.xy) * _FbtFowBounds.zw);
                float2 d = _FbtFowTexelSize.xy * 0.85;
                float vis = SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, fowUV, 0).r * 4.0
                    + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2( d.x,  d.y)), 0).r
                    + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2(-d.x,  d.y)), 0).r
                    + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2( d.x, -d.y)), 0).r
                    + SAMPLE_TEXTURE2D_LOD(_FbtFowTex, sampler_FbtFowTex, saturate(fowUV + float2(-d.x, -d.y)), 0).r;
                return smoothstep(0.06, 0.65, vis * 0.125);
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm2D(float2 p)
            {
                float v = 0.56 * Noise2D(p);
                v += 0.29 * Noise2D(p * 2.09 + float2(5.7, 2.3));
                v += 0.15 * Noise2D(p * 4.21 + float2(-3.1, 7.9));
                return v;
            }

            float StarField(float2 p, float density, float phase, float size)
            {
                float2 cell = floor(p);
                float2 f = frac(p) - 0.5;
                float rnd = Hash21(cell);
                if (rnd < density) return 0.0;
                float2 off = float2(Hash21(cell + 17.1), Hash21(cell + 43.7)) - 0.5;
                float d = length(f - off * 0.54);
                float twinkle = 0.55 + 0.45 * sin(phase * (2.6 + rnd * 5.2) + rnd * 41.0);
                return smoothstep(size, size * 0.10, d) * twinkle;
            }

            // Continuous cavity radius metric at depth d (meters) below the zipper surface:
            // Returns 0 at shaft center, 1.0 right along the descending inner wall, >1.0 behind wall.
            float EvalCavityR(float2 qM, float d, float mx0, float rxM, float ryM, float maxW, float isCirc)
            {
                // True 3D perspective shaft taper: walls gently converge inward while leaving a deep cosmic abyss core open!
                float funnel = 1.0 / (1.0 + d * 0.17);
                if (isCirc > 0.5)
                    return length(qM) / max(0.04, rxM * funnel);

                float tx = qM.x / max(0.06, rxM * funnel);
                float profD = pow(saturate(1.0 - tx * tx * 0.94), 0.62);
                float prof0 = pow(saturate(1.0 - mx0 * mx0 * 0.94), 0.62);
                // Anchor seamlessly to exact surface half-width ryM at d=0, then curve along almond wall
                float localHalf = ryM * lerp(1.0, profD / max(0.14, prof0), saturate(d * 2.4)) * funnel;
                localHalf = clamp(localHalf, 0.022, maxW * funnel * 1.06);
                float ny = abs(qM.y) / localHalf;
                float nx = abs(tx);
                return max(ny, pow(nx, 1.45));
            }

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                float3 tWS = normalize(TransformObjectToWorldDir(IN.tangentOS.xyz));
                float3 bWS = normalize(cross(nWS, tWS) * (IN.tangentOS.w < 0.0 ? -1.0 : 1.0));

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = nWS;
                OUT.tangentWS = tWS;
                OUT.bitangentWS = bWS;
                OUT.uv0 = IN.uv0;
                OUT.uv1 = IN.uv1;
                OUT.color = IN.color;
                return OUT;
            }

            half4 EvalVoid(Varyings IN, float fow)
            {
                // Unified cavity coordinates for BOTH linear almond zippers & circular hatches:
                //   uv0 = normalized cavity coords (mx, my) in [-1..+1] (circular uses Cartesian cos,sin => zero seam!)
                //   uv1 = physical (rxM, ryM) in meters (linear: mouthHalfLenM, localHalfW; circular: discR, discR)
                //   color.r = maxHalfWidth (m), color.g = isCircular (0 or 1), color.b = seamU, color.a = edgeFade
                float mx = IN.uv0.x;
                float my = IN.uv0.y;
                float rxM = max(0.05, IN.uv1.x);
                float ryM = max(0.02, IN.uv1.y);
                float maxW = max(0.04, IN.color.r);
                float isCirc = IN.color.g;
                float seamU = IN.color.b;

                float rSurface = isCirc > 0.5 ? length(IN.uv0) : abs(my);
                float edgeAA = max(fwidth(rSurface) * 1.35, 0.014);
                float mouthMask = 1.0 - smoothstep(1.0 - edgeAA, 1.0 + edgeAA * 0.5, rSurface);
                float alpha = mouthMask * IN.color.a * _Alpha * fow;
                if (alpha <= 0.004) discard;

                // True tangent-space sightline plunging INTO the surface along -viewWS
                float3 nWS = normalize(IN.normalWS);
                float3 tWS = normalize(IN.tangentWS);
                float3 bWS = normalize(IN.bitangentWS);
                float3 viewWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                float vT = dot(viewWS, tWS);
                float vB = dot(viewWS, bWS);
                float vN = max(0.28, abs(dot(viewWS, nWS)));
                float2 pDir = float2(vT, vB) / vN;
                float pLen = length(pDir);
                if (pLen > 2.05) pDir *= (2.05 / pLen);

                float2 surfM = float2(mx * rxM, my * ryM);
                float maxDepth = 1.65 * _DepthScale;

                // 1) CONTINUOUS 24-STEP 3D RAYMARCH DOWN THE ZIPPER SHAFT (with linear root refinement!)
                float prevD = 0.0;
                float prevR = EvalCavityR(surfM, 0.0, mx, rxM, ryM, maxW, isCirc);
                float hitD = -1.0;
                float2 hitQ = surfM;

                [unroll]
                for (int i = 1; i <= 24; i++)
                {
                    float t = i / 24.0;
                    float d = maxDepth * (t * t * 0.62 + t * 0.38);
                    float2 q = surfM - pDir * d;
                    float r = EvalCavityR(q, d, mx, rxM, ryM, maxW, isCirc);
                    if (hitD < 0.0 && r >= 1.0)
                    {
                        float fHit = saturate((1.0 - prevR) / max(1e-4, r - prevR));
                        hitD = lerp(prevD, d, fHit);
                        hitQ = surfM - pDir * hitD;
                    }
                    prevD = d;
                    prevR = r;
                }

                // 2) BOTTOMLESS COSMIC POCKET-DIMENSION CORE (3 stacked parallax layers + deep vortex rings!)
                float3 abyssCol = _VoidDeepColor.rgb;
                {
                    // Swirling domain-warped deep sapphire & royal-violet spatial currents at 2 parallax depths
                    float2 cMid  = surfM - pDir * (1.55 * _DepthScale);
                    float2 cDeep = surfM - pDir * (3.10 * _DepthScale);
                    float2 cFar  = surfM - pDir * (4.80 * _DepthScale);

                    // Subtle hypnotic vortex twist around cavity center
                    float angM = atan2(cMid.y, cMid.x);
                    float radM = length(cMid);
                    float2 twistMid = cMid + float2(-sin(angM), cos(angM)) * (0.14 * sin(radM * 3.2 - _Phase * 1.4));

                    float n1 = Fbm2D(twistMid * 2.05 + float2(_Phase * 0.22, -_Phase * 0.14));
                    float n2 = Fbm2D(twistMid * 3.60 + float2(n1 * 1.45 - _Phase * 0.28, n1 * 1.05 + _Phase * 0.18));
                    float cloud = smoothstep(0.28, 0.80, n2);
                    // Crisp electric-sapphire dimensional rift filaments cutting across the abyss
                    float filament = pow(saturate(1.0 - abs(n2 * 2.0 - 1.0)), 3.6);

                    float deepN = Fbm2D(cDeep * 1.35 + float2(-_Phase * 0.10, _Phase * 0.09));
                    float deepCloud = smoothstep(0.34, 0.84, deepN);

                    abyssCol += _VoidVioletColor.rgb * (cloud * 0.56 + deepCloud * 0.26);
                    abyssCol += _VoidNebulaColor.rgb * (cloud * 0.48 + filament * 1.25 + deepCloud * 0.34);

                    // 3 floating deep abyssal echo contours far below the ribbed shaft
                    [unroll]
                    for (int e = 0; e < 3; e++)
                    {
                        float ed = (2.15 + e * 0.85) * _DepthScale;
                        float2 eq = surfM - pDir * ed;
                        float er = EvalCavityR(eq, ed, mx, rxM, ryM, maxW, isCirc);
                        float echoLine = exp(-pow((er - 0.86) / 0.065, 2.0));
                        float echoFade = exp(-ed * 0.58) * (0.65 + 0.35 * sin(_Phase * 2.4 - e * 1.5));
                        abyssCol += lerp(_VoidVioletColor.rgb, _EdgeEnergyColor.rgb * 0.55, 0.5) * echoLine * echoFade * 0.55;
                    }

                    // Multi-depth crisp floating gold / electric-blue / violet dimensional motes
                    float sNear = StarField(cMid  * 3.8 + float2(4.1, 1.9), 0.84, _Phase * 1.6, 0.13);
                    float sMid  = StarField(cDeep * 5.0 + float2(9.3, 6.2), 0.78, _Phase * 1.2, 0.11);
                    float sFar  = StarField(cFar  * 6.6 + float2(2.7, 8.4), 0.72, _Phase * 0.8, 0.10);

                    abyssCol += float3(2.15, 1.68, 0.65) * sNear * 1.05;
                    abyssCol += float3(0.45, 1.10, 2.35) * sMid  * 1.00;
                    abyssCol += float3(1.10, 0.68, 2.10) * sFar  * 0.72;

                    // Darken deepest pit center slightly so bright filaments & motes pop with real depth contrast
                    float pitDepthVignette = lerp(0.82, 1.15, saturate(prevR));
                    abyssCol *= pitDepthVignette;
                }

                // 3) RIBBED MANGA CHAMBER WALL SHADING (when ray hits the descending inner wall!)
                float3 finalCol = abyssCol;
                if (hitD >= 0.0)
                {
                    float dn = saturate(hitD / maxDepth);
                    float depthAtten = exp(-hitD * 1.15);

                    // Classic JoJo Part 5 manga horizontal interior ribs + fine architectural depth strata
                    float fineRib = smoothstep(-0.22, 0.58, sin(hitD * 58.0));
                    float ledgeFrac = frac(hitD * 3.10);
                    float ledgeBevel = exp(-pow((ledgeFrac - 0.10) / 0.070, 2.0));
                    float ledgeUnderAo = smoothstep(0.0, 0.18, ledgeFrac);

                    // Subtle vertical spatial flutes running down the chamber walls
                    float perimCoord = isCirc > 0.5 ? atan2(hitQ.y, hitQ.x) * rxM : hitQ.x;
                    float vertFlute = 0.86 + 0.14 * sin(perimCoord * 22.0);

                    // Smooth directional wall relief (soft denominator eliminates any centerline flip crease!)
                    float2 normQ = float2(hitQ.x / max(rxM, 0.12), hitQ.y / max(maxW, 0.06));
                    float2 wallOut2D = normQ / sqrt(dot(normQ, normQ) + 0.18);
                    Light mainLight = GetMainLight();
                    float2 light2D = float2(dot(mainLight.direction, tWS), dot(mainLight.direction, bWS));
                    float sideLit = saturate(dot(-wallOut2D, normalize(light2D + float2(0.01, 0.01))) * 0.5 + 0.5);
                    float wallLight = lerp(0.62, 1.18, sideLit);

                    // Moody deep indigo-sapphire manga walls near surface -> pitch-black pocket dimension down below
                    float3 wallNear = lerp(_VoidWallColor.rgb * 0.45, _VoidWallColor.rgb * 1.38, fineRib);
                    wallNear = lerp(wallNear, _VoidNebulaColor.rgb * 0.65, ledgeBevel * 0.46);
                    wallNear *= lerp(0.56, 1.0, ledgeUnderAo) * vertFlute * wallLight;

                    float3 wallCol = lerp(_VoidDeepColor.rgb * 1.6, wallNear, depthAtten);

                    // 4 LUMINOUS NESTED PERSPECTIVE CONTOUR RINGS descending cleanly down the shaft!
                    float ringGlow = 0.0;
                    float ringDepths[4] = { 0.18, 0.46, 0.80, 1.18 };
                    [unroll]
                    for (int k = 0; k < 4; k++)
                    {
                        float rd = ringDepths[k] * _DepthScale;
                        float pulseShift = frac(_Phase * 0.22 + k * 0.25);
                        float ringBand = exp(-pow((hitD - rd) / (0.018 + k * 0.004), 2.0));
                        ringGlow += ringBand * exp(-rd * 0.92) * (0.72 + 0.28 * sin(pulseShift * 6.28318));
                    }
                    float3 ringHue = lerp(_EdgeEnergyColor.rgb * 0.58, _VoidVioletColor.rgb * 1.65, dn);
                    wallCol += ringHue * ringGlow * 0.72;

                    // Crisp dark overhang AO cast by the 3D golden teeth right at the surface rim (hitD < 0.14m)
                    float overhangAo = lerp(0.24, 1.0, smoothstep(0.01, 0.15 * _DepthScale, hitD));
                    wallCol *= overhangAo;

                    // Seamless mist feather into the deep starry cosmic abyss so EVERY portal shows the infinite void core!
                    float deepFadeToAbyss = smoothstep(0.52, 0.96, dn);
                    finalCol = lerp(wallCol, abyssCol, deepFadeToAbyss);
                }

                // 4) CRISP INK RIM UNDER THE 3D GOLD TEETH + ELECTRIC SLIDER THROAT CRACKLE
                float lipShadow = smoothstep(0.84, 0.985, rSurface);
                finalCol = lerp(finalCol, float3(0.006, 0.005, 0.020), lipShadow * 0.82);

                // For circular portals derive true angle-based seamU so zero center-fan pie wedge appears!
                float fragSeamU = isCirc > 0.5 ? frac(atan2(my, mx) / 6.2831853 + 1.0) : seamU;
                float dSlider = abs(fragSeamU - _SliderU);
                if (isCirc > 0.5) dSlider = min(dSlider, 1.0 - dSlider);
                float sliderPulse = exp(-dSlider * dSlider / 0.016) * _FlashIntensity;
                float edgeBand = smoothstep(0.72, 0.94, rSurface) * (1.0 - smoothstep(0.94, 1.0, rSurface));
                float crackle = 0.65 + 0.35 * sin((mx * rxM) * 26.0 - _Phase * 12.0);
                finalCol += _EdgeEnergyColor.rgb * edgeBand * crackle * (0.14 + sliderPulse * 0.82);
                float sliderRimMask = isCirc > 0.5 ? smoothstep(0.68, 0.98, rSurface) : (1.0 - rSurface * 0.45);
                finalCol += _SparkGoldColor.rgb * exp(-dSlider * dSlider / 0.0024) * sliderRimMask * _FlashIntensity * 0.42;

                return half4(finalCol, saturate(alpha));
            }

            half4 EvalClothTape(Varyings IN, float fow)
            {
                // uv0.x = physical arc distance (meters)
                // uv0.y = 0 at inner teeth edge -> 1 at outer tape border + contact shadow
                // uv1.x = physical distance from nearest squared tape end cap (meters; 0 at exact end cut!)
                float arcM = IN.uv0.x;
                float v = saturate(IN.uv0.y);
                float endDistM = IN.uv1.x;
                float fade = IN.color.a * _Alpha * fow;
                if (fade <= 0.004) discard;

                // Crisp outer side border (v ~ 0.68..0.76) + soft contact shadow (v = 0.76..1.0)
                float sideTape = 1.0 - smoothstep(0.67, 0.73, v);
                float sideInk  = smoothstep(0.62, 0.67, v) * (1.0 - smoothstep(0.73, 0.79, v));
                float outerShadow = smoothstep(0.69, 0.79, v) * (1.0 - smoothstep(0.79, 1.0, v));

                // Squared-off ink border right along both ends of the fabric tape (matching manga end-stop ref!)
                float endInk = (1.0 - smoothstep(0.008, 0.022, endDistM)) * sideTape;
                float endShadow = (1.0 - smoothstep(0.0, 0.030, endDistM)) * outerShadow;

                float innerShadow = (1.0 - smoothstep(0.0, 0.20, v)) * sideTape;

                // Fine woven cream fabric + crisp JoJo stitched dash line along v ~ 0.36
                float weave = 0.94 + 0.06 * sin(arcM * 115.0 + v * 36.0) * sin(arcM * 115.0 - v * 36.0);
                float stitchBand = exp(-pow((v - 0.36) / 0.052, 2.0));
                float stitchDash = smoothstep(0.18, 0.65, sin(arcM * 54.0));
                float stitch = stitchBand * stitchDash * sideTape * smoothstep(0.025, 0.055, endDistM);

                Light mainLight = GetMainLight();
                float3 nWS = normalize(IN.normalWS);
                float ndl = saturate(dot(nWS, mainLight.direction) * 0.5 + 0.5);
                float lightScale = lerp(0.78, 1.06, ndl);

                float3 tapeRgb = _TapeColor.rgb * weave * lightScale;
                tapeRgb = lerp(tapeRgb, tapeRgb * 0.70, innerShadow * 0.52);
                tapeRgb = lerp(tapeRgb, _TapeInkColor.rgb * 1.4, stitch * 0.45);

                float inkLine = saturate(max(sideInk, endInk));
                float3 col = lerp(tapeRgb, _TapeInkColor.rgb, inkLine * 0.94);

                float tapeA = saturate(sideTape + inkLine);
                float shadowA = saturate(outerShadow + endShadow * 0.5) * 0.42;
                float outA = saturate(tapeA + shadowA * (1.0 - tapeA)) * fade;
                if (outA <= 0.004) discard;

                float3 shadowRgb = float3(0.025, 0.02, 0.045);
                float3 finalRgb = (col * tapeA + shadowRgb * shadowA * (1.0 - tapeA)) / max(tapeA + shadowA * (1.0 - tapeA), 1e-4);
                return half4(finalRgb, outA);
            }

            half4 EvalSpark(Varyings IN, float fow)
            {
                float2 c = IN.uv0 * 2.0 - 1.0;
                float r = length(c);
                if (r >= 1.0) discard;

                float starX = exp(-abs(c.y) * 11.0) * exp(-abs(c.x) * 2.6);
                float starY = exp(-abs(c.x) * 11.0) * exp(-abs(c.y) * 2.6);
                float core = exp(-r * r * 14.0);
                float halo = exp(-r * r * 3.8) * 0.55;
                float edge = smoothstep(1.0, 0.35, r);

                float mask = saturate((core * 1.35 + (starX + starY) * 0.85 + halo) * edge);
                float alpha = saturate(mask * IN.color.a * _Alpha * fow);
                if (alpha <= 0.004) discard;

                float3 tint = lerp(_EdgeEnergyColor.rgb, _SparkGoldColor.rgb, IN.color.r);
                float3 col = lerp(tint, float3(2.8, 2.7, 2.3), saturate(core * 0.9)) * (0.75 + _FlashIntensity * 0.65);
                return half4(col, alpha);
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float fow = SampleFow(IN.positionWS, normalize(IN.normalWS));
                if (fow <= 0.004) discard;

                if (_Mode < 0.5) return EvalVoid(IN, fow);
                if (_Mode < 1.5) return EvalClothTape(IN, fow);
                return EvalSpark(IN, fow);
            }
            ENDHLSL
        }
    }
}
