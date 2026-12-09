Shader "Fbt/NoirAim"
{
    Properties
    {
        _NoirGunTex ("Gun Texture", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        // Pass 0: Render enemy silhouettes into an RGBA8 X-ray buffer with dedicated self-occlusion depth.
        // R = exposed (1 = visible in front of scene depth, 0 = behind wall/building),
        // G = view-space Fresnel rim, B = cel-shade lighting, A = 1 (enemy mask).
        Pass
        {
            Name "NoirEnemyXRay"
            ZWrite On
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertXRay
            #pragma fragment FragXRay
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float _NoirUseSceneDepth;

            struct AttributesXRay
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsXRay
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            VaryingsXRay VertXRay(AttributesXRay input)
            {
                VaryingsXRay output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(posWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                return output;
            }

            half4 FragXRay(VaryingsXRay input, FRONT_FACE_TYPE frontFace : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float exposed = 1.0;
                if (_NoirUseSceneDepth > 0.5)
                {
                    float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                    float sceneDepth = SampleSceneDepth(uv);
                    #if UNITY_REVERSED_Z
                        exposed = (input.positionCS.z >= sceneDepth - 0.0012) ? 1.0 : 0.0;
                    #else
                        exposed = (input.positionCS.z <= sceneDepth + 0.0012) ? 1.0 : 0.0;
                    #endif
                }

                float3 n = SafeNormalize(IS_FRONT_VFACE(frontFace, input.normalWS, -input.normalWS));
                float3 v = SafeNormalize(input.viewDirWS);
                float rim = pow(1.0 - saturate(dot(n, v)), 2.1);
                float cel = saturate(dot(n, normalize(float3(0.32, 0.84, 0.44))) * 0.5 + 0.5);
                return half4((half)exposed, (half)rim, (half)cel, 1.0h);
            }
            ENDHLSL
        }

        // Pass 1: Fullscreen high-contrast noir monochrome world + vivid color-pop exposed enemies
        // + glowing crimson/cyan X-ray silhouettes through walls + dark ink vignette & drifting flecks.
        Pass
        {
            Name "NoirAimComposite"
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment FragNoirComposite
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            TEXTURE2D(_FbtNoirXRayTex);
            SAMPLER(sampler_FbtNoirXRayTex);

            float4 _NoirAimParams; // x = intensity (0..1), y = vignette (0..1), z = shotFlash (0..1), w = phase
            float4 _NoirAimExtra;  // x = aspect, y = 1/w, z = 1/h, w = recoilPulse (0..1)

            float Hash21Noir(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }

            float ComputeNoirFlecks(float2 uv, float aspect, float phase)
            {
                float flecks = 0.0;
                float2 baseP = float2((uv.x - 0.5) * aspect, uv.y - 0.5);
                for (int layer = 0; layer < 2; layer++)
                {
                    float scale = layer == 0 ? 11.0 : 19.0;
                    float2 drift = layer == 0 ? float2(phase * 0.22, phase * 0.35) : float2(-phase * 0.16, phase * 0.55);
                    float2 gp = baseP * scale + drift + float2(layer * 5.7, layer * 2.3);
                    float2 id = floor(gp);
                    float2 f = frac(gp) - 0.5;
                    float rnd = Hash21Noir(id + layer * 43.1);
                    if (rnd > 0.89)
                    {
                        float2 off = float2(Hash21Noir(id + 7.3) - 0.5, Hash21Noir(id + 19.1) - 0.5) * 0.42;
                        float2 d = f - off;
                        float rad = lerp(0.04, 0.13, (rnd - 0.89) / 0.11);
                        float blob = smoothstep(rad, rad * 0.25, length(d * float2(1.15, 0.80)));
                        flecks = max(flecks, blob);
                    }
                }
                return flecks;
            }

            half4 FragNoirComposite(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float intensity = saturate(_NoirAimParams.x);
                float vigStrength = saturate(_NoirAimParams.y);
                float shotFlash = saturate(_NoirAimParams.z);
                float phase = _NoirAimParams.w;
                float aspect = max(0.5, _NoirAimExtra.x);
                float2 px = _NoirAimExtra.yz;

                half3 src = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb;
                if (intensity <= 0.001) return half4(src, 1.0h);

                half4 xray = SAMPLE_TEXTURE2D_LOD(_FbtNoirXRayTex, sampler_FbtNoirXRayTex, uv, 0);

                // Dramatic graphic-novel high-contrast monochrome world (inspired by Persona / Sin City noir).
                float luma = dot((float3)src, float3(0.299, 0.587, 0.114));
                float crushed = pow(saturate(luma), 1.62);
                float crisp = smoothstep(0.05, 0.80, crushed);
                float mono = lerp(crushed * 0.78, crisp * 1.15, 0.76);
                // Keep bright sky/horizon glowing while shadows stay pitch ink-black.
                mono += pow(saturate(luma - 0.50) / 0.50, 1.8) * 0.42;
                half3 worldCol = half3((half)(mono * 0.94), (half)(mono * 0.97), (half)(mono * 1.03));

                // Preserve blazing HDR VFX (bullet tracers, muzzle sparks) so shots rip across the noir city.
                float maxCh = max((float)src.r, max((float)src.g, (float)src.b));
                float vfxKeep = smoothstep(1.15, 2.35, maxCh);
                worldCol = lerp(worldCol, src * 1.15h, (half)(vfxKeep * 0.82));

                // Dramatic atmospheric horizon spotlight behind silhouettes (like the reference image).
                float2 haloD = (uv - float2(0.50, 0.56)) * float2(aspect * 0.85, 1.30);
                float halo = exp(-dot(haloD, haloD) * 2.4) * 0.14;
                worldCol += half3(0.95h, 0.97h, 1.02h) * (half)halo;

                // Subtle floating dark ink / rain flecks (matching stylized noir frame).
                float flecks = ComputeNoirFlecks(uv, aspect, phase);
                float centerClear = smoothstep(0.10, 0.34, length((uv - float2(0.5, 0.5)) * float2(aspect, 1.0)));
                worldCol = lerp(worldCol, half3(0.012h, 0.014h, 0.020h), (half)(flecks * 0.65 * centerClear));

                // Deep cinematic radial vignette framing the edges of the screen.
                float2 vp = (uv - float2(0.50, 0.47)) * float2(1.08, 1.26);
                float vig = smoothstep(0.26, 0.94, length(vp));
                worldCol *= (half)lerp(1.0, 0.035, vig * vigStrength);

                // Subtle comic film grain.
                float grain = (Hash21Noir(floor(uv * 360.0) + floor(phase * 24.0)) - 0.5) * 0.016;
                worldCol = max(half3(0.0h, 0.0h, 0.0h), worldCol + (half)grain);

                half3 composed = worldCol;

                if (xray.a > 0.5h)
                {
                    float exposed = (float)xray.r;
                    float rim = (float)xray.g;
                    float cel = (float)xray.b;

                    // Exposed enemy (direct line of sight): keep real colors cranked to vivid comic pop + electric cyan rim.
                    float satLuma = dot((float3)src, float3(0.299, 0.587, 0.114));
                    half3 satCol = lerp(half3((half)satLuma, (half)satLuma, (half)satLuma), src, 1.85h);
                    satCol = max(half3(0.0h, 0.0h, 0.0h), satCol * 1.18h + half3(0.06h, 0.015h, 0.005h));
                    // Subtle warm fiery orange-red lift on midtones + crisp electric cyan Fresnel edge.
                    half3 exposedCol = lerp(satCol, satCol * half3(1.25h, 0.78h, 0.62h) + half3(0.14h, 0.03h, 0.01h), 0.28h);
                    float cyanRim = smoothstep(0.32, 0.82, rim);
                    exposedCol = lerp(exposedCol, half3(0.12h, 0.88h, 1.05h), (half)(cyanRim * 0.78));

                    // Occluded enemy (visible through buildings/walls): blazing stylized crimson-orange cel body + electric cyan edge.
                    float celBand = cel < 0.36 ? 0.18 : (cel < 0.68 ? 0.58 : 1.0);
                    half3 deepCrimson = half3(0.34h, 0.04h, 0.06h);
                    half3 vividOrange = half3(1.12h, 0.30h, 0.09h);
                    half3 xrayCol = lerp(deepCrimson, vividOrange, (half)celBand);
                    // Subtle diagonal comic scan/energy stripes to distinguish "behind cover" from "exposed".
                    float stripe = 0.86 + 0.14 * sin(uv.y * 260.0 + uv.x * 110.0 - phase * 7.0);
                    xrayCol *= (half)stripe;
                    float xrayRim = smoothstep(0.24, 0.78, rim);
                    xrayCol = lerp(xrayCol, half3(0.10h, 0.92h, 1.15h), (half)(xrayRim * 0.92));

                    composed = lerp(xrayCol, exposedCol, (half)smoothstep(0.25, 0.75, exposed));
                }
                else
                {
                    // Crisp silhouette outline around every enemy (both exposed and through-wall) so targets pop at any range.
                    float2 d1 = px * 2.4;
                    float2 d2 = px * 1.25;
                    float2 diag = d1 * 0.70710678;

                    half4 s0 = SAMPLE_TEXTURE2D_LOD(_FbtNoirXRayTex, sampler_FbtNoirXRayTex, uv + float2( d1.x,  0.0), 0);
                    half4 s1 = SAMPLE_TEXTURE2D_LOD(_FbtNoirXRayTex, sampler_FbtNoirXRayTex, uv + float2(-d1.x,  0.0), 0);
                    half4 s2 = SAMPLE_TEXTURE2D_LOD(_FbtNoirXRayTex, sampler_FbtNoirXRayTex, uv + float2( 0.0,  d1.y), 0);
                    half4 s3 = SAMPLE_TEXTURE2D_LOD(_FbtNoirXRayTex, sampler_FbtNoirXRayTex, uv + float2( 0.0, -d1.y), 0);
                    half4 s4 = SAMPLE_TEXTURE2D_LOD(_FbtNoirXRayTex, sampler_FbtNoirXRayTex, uv + float2( diag.x,  diag.y), 0);
                    half4 s5 = SAMPLE_TEXTURE2D_LOD(_FbtNoirXRayTex, sampler_FbtNoirXRayTex, uv + float2(-diag.x,  diag.y), 0);
                    half4 s6 = SAMPLE_TEXTURE2D_LOD(_FbtNoirXRayTex, sampler_FbtNoirXRayTex, uv + float2( diag.x, -diag.y), 0);
                    half4 s7 = SAMPLE_TEXTURE2D_LOD(_FbtNoirXRayTex, sampler_FbtNoirXRayTex, uv + float2(-diag.x, -diag.y), 0);

                    half outerA = max(max(max(s0.a, s1.a), max(s2.a, s3.a)), max(max(s4.a, s5.a), max(s6.a, s7.a)));
                    if (outerA > 0.15h)
                    {
                        half i0 = SAMPLE_TEXTURE2D_LOD(_FbtNoirXRayTex, sampler_FbtNoirXRayTex, uv + float2( d2.x,  0.0), 0).a;
                        half i1 = SAMPLE_TEXTURE2D_LOD(_FbtNoirXRayTex, sampler_FbtNoirXRayTex, uv + float2(-d2.x,  0.0), 0).a;
                        half i2 = SAMPLE_TEXTURE2D_LOD(_FbtNoirXRayTex, sampler_FbtNoirXRayTex, uv + float2( 0.0,  d2.y), 0).a;
                        half i3 = SAMPLE_TEXTURE2D_LOD(_FbtNoirXRayTex, sampler_FbtNoirXRayTex, uv + float2( 0.0, -d2.y), 0).a;
                        half innerA = max(max(i0, i1), max(i2, i3));
                        half exposedN = max(max(s0.r, s1.r), max(s2.r, s3.r));

                        // Crisp ink border right against the enemy + electric cyan/fiery halo outside.
                        half3 haloCol = lerp(half3(0.10h, 0.88h, 1.15h), half3(1.15h, 0.38h, 0.14h), exposedN * 0.65h);
                        half3 edgeCol = innerA > 0.5h ? half3(0.02h, 0.02h, 0.03h) : haloCol;
                        composed = lerp(composed, edgeCol, saturate(outerA) * 0.92h);
                    }
                }

                // Crisp white-blue recoil flash on shot fire.
                composed += half3(0.88h, 0.94h, 1.05h) * (half)(shotFlash * 0.22 * (1.0 - vig * 0.4));

                half3 outCol = lerp(src, composed, (half)intensity);
                return half4(outCol, 1.0h);
            }
            ENDHLSL
        }

        // Pass 2: First-person stylized comic-noir revolver viewmodel (pitch-black obsidian metal
        // with razor-sharp glowing white bevel/crease & Fresnel edge highlights, plus muzzle flash bounce).
        Pass
        {
            Name "NoirRevolver"
            ZWrite On
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertGun
            #pragma fragment FragGun
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_NoirGunTex);
            SAMPLER(sampler_NoirGunTex);

            float4 _NoirGunParams;    // x = intensity (0..1), y = muzzleGlow (0..1), z = edgeStrength, w = phase
            float4 _NoirGunMatParams; // x = metallic (0..1), y = smoothness (0..1), z = albedoBoost, w = rimStrength

            struct AttributesGun
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsGun
            {
                float4 positionCS : SV_POSITION;
                float3 normalVS : TEXCOORD0;
                float3 posVS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float3 posOS : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            VaryingsGun VertGun(AttributesGun input)
            {
                VaryingsGun output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float4 posVS4 = mul(UNITY_MATRIX_V, float4(posWS, 1.0));
                output.posVS = posVS4.xyz;
                output.positionCS = mul(UNITY_MATRIX_P, posVS4);
                output.normalVS = mul((float3x3)UNITY_MATRIX_V, normalWS);
                output.uv = input.uv;
                output.posOS = input.positionOS.xyz;
                return output;
            }

            half4 FragGun(VaryingsGun input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 nVS = SafeNormalize(input.normalVS);
                float3 vVS = SafeNormalize(-input.posVS);
                if (dot(nVS, vVS) < 0.0) nVS = -nVS;

                half3 tex = SAMPLE_TEXTURE2D(_NoirGunTex, sampler_NoirGunTex, input.uv).rgb;
                float topLight = saturate(dot(nVS, normalize(float3(0.10, 0.90, 0.42))));
                float sideLight = saturate(dot(nVS, normalize(float3(-0.75, 0.30, 0.55))));
                float ndv = saturate(dot(nVS, vVS));

                half3 gunCol;
                if (_NoirGunParams.z <= 0.01)
                {
                    // Natural PBR-styled lit viewmodel for Billy's permanent FPS mode (CS2 gloved hands, knives & revolver).
                    float metallic = saturate(_NoirGunMatParams.x);
                    float smoothness = saturate(_NoirGunMatParams.y);
                    float albedoBoost = _NoirGunMatParams.z > 0.01 ? _NoirGunMatParams.z : 1.0;
                    float rimBoost = _NoirGunMatParams.w > 0.001 ? _NoirGunMatParams.w : 0.18;

                    half3 albedo = tex * (half)albedoBoost;
                    float3 keyDir = normalize(float3(0.35, 0.78, 0.52));
                    float3 fillDir = normalize(float3(-0.72, 0.34, 0.60));
                    float3 rimDir = normalize(float3(0.18, 0.62, -0.76));

                    // Soft wrapped diffuse so skin and leather never crush to muddy black
                    float wrap = lerp(0.24, 0.04, metallic);
                    float keyNdl = saturate((dot(nVS, keyDir) + wrap) / (1.0 + wrap));
                    float fillNdl = saturate((dot(nVS, fillDir) + wrap) / (1.0 + wrap));

                    float specPow = lerp(12.0, 96.0, smoothness * smoothness);
                    float3 halfKey = SafeNormalize(keyDir + vVS);
                    float3 halfRim = SafeNormalize(rimDir + vVS);
                    float specKey = pow(saturate(dot(nVS, halfKey)), specPow);
                    float specRim = pow(saturate(dot(nVS, halfRim)), specPow * 0.65);

                    // Synthetic sky/studio horizon reflection for crisp CS2 metallic steel blades
                    float3 refl = reflect(-vVS, nVS);
                    float skyGrad = smoothstep(-0.35, 0.65, refl.y);
                    float glintBand = pow(saturate(dot(refl, normalize(float3(0.32, 0.75, 0.58)))), lerp(5.0, 22.0, smoothness));
                    half3 envCol = lerp(half3(0.18h, 0.21h, 0.27h), half3(0.86h, 0.91h, 0.98h), (half)skyGrad)
                        + half3(1.15h, 1.10h, 1.00h) * (half)(glintBand * (0.28 + 0.55 * smoothness));

                    float fresnel = pow(1.0 - ndv, 3.0);
                    half maxCh = max(albedo.r, max(albedo.g, albedo.b));
                    half3 metalTint = maxCh > 0.01h
                        ? albedo * (half)max(1.0, 0.60 / (float)maxCh)
                        : half3(0.55h, 0.58h, 0.62h);
                    half3 specTint = lerp(half3(0.85h, 0.87h, 0.90h), saturate(metalTint * 1.12h), (half)metallic);

                    half3 diffuseLight = half3(0.34h, 0.35h, 0.39h)
                        + half3(0.95h, 0.90h, 0.84h) * (half)keyNdl
                        + half3(0.26h, 0.33h, 0.44h) * (half)fillNdl;

                    half3 diffPart = albedo * diffuseLight * (half)(1.0 - metallic * 0.52);
                    half3 specPart = specTint * (half)(specKey * (0.22 + 0.78 * smoothness) + specRim * (0.16 + 0.35 * metallic));
                    half3 envPart = envCol * specTint * (half)(metallic * (0.35 + 0.55 * fresnel) + (1.0 - metallic) * smoothness * 0.14 * fresnel);
                    half3 rimTint = lerp(half3(0.68h, 0.78h, 0.92h), saturate(metalTint * 1.25h), (half)(metallic * 0.68));
                    half3 rimPart = rimTint * (half)(fresnel * rimBoost);

                    gunCol = diffPart + specPart + envPart + rimPart;
                }
                else
                {
                    float texLuma = dot((float3)tex, float3(0.299, 0.587, 0.114));

                    // Graphic-novel obsidian gunmetal body (deep ink-black shadow, subtle brushed charcoal highlight).
                    float shade = topLight * 0.65 + sideLight * 0.25;
                    float celShade = shade > 0.68 ? 0.24 : (shade > 0.32 ? 0.095 : 0.022);
                    half3 darkMetal = half3(0.014h, 0.016h, 0.022h)
                        + half3(0.11h, 0.12h, 0.145h) * (half)(celShade * (0.45 + texLuma * 0.85));

                    // Razor-crisp white comic edge lines ONLY on grazing rims & sharp bevel creases (Persona style!).
                    float fresnel = smoothstep(0.66, 0.88, 1.0 - ndv);
                    float crease = smoothstep(0.34, 0.78, length(fwidth(nVS)));
                    float topRailCatch = smoothstep(0.84, 0.97, nVS.y) * smoothstep(0.075, 0.098, input.posOS.y);
                    float whiteEdge = saturate(max(max(fresnel * 0.95, crease * 1.05), topRailCatch * 0.80) * _NoirGunParams.z);

                    // Crisp ink-to-pure-white step for authentic Persona/anime revolver silhouette.
                    float crispEdge = smoothstep(0.30, 0.62, whiteEdge);
                    gunCol = lerp(darkMetal, half3(0.98h, 0.99h, 1.02h), (half)crispEdge);

                    // Subtle cool royal-blue sheen on metallic grazing edges.
                    gunCol += half3(0.03h, 0.09h, 0.24h) * (half)(fresnel * (1.0 - crispEdge) * 0.55);
                }

                // Fiery muzzle-flash bounce along barrel & cylinder when firing!
                float muzzleGlow = saturate(_NoirGunParams.y);
                if (muzzleGlow > 0.005)
                {
                    float frontWeight = smoothstep(0.12, -0.22, input.posOS.z);
                    float bounce = muzzleGlow * (0.30 + 0.70 * frontWeight) * (0.45 + 0.55 * topLight);
                    gunCol += half3(1.45h, 0.88h, 0.34h) * (half)bounce;
                }

                return half4(gunCol, 1.0h);
            }
            ENDHLSL
        }
    }
}
