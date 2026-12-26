// Blade trails, thin crescents, wind arcs and floor scratches drawn on a mesh baked along a path (SkillFxLayer).
// uv0 = (metres along the path, 0 inner .. 1 outer edge), uv1 = (lag behind the head in metres, length multiplier).
// Premultiplied output: one pass gives both a solid body on bright ground and HDR glow for the bloom.
Shader "Fbt/SkillRibbon"
{
    Properties
    {
        _ShapeTex ("Shape: head at u=0, outer edge at v=1", 2D) = "white" {}
        _NoiseTex ("Streak noise", 2D) = "gray" {}
        _ChevTex ("Chevrons", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+50" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_ShapeTex); SAMPLER(sampler_ShapeTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            TEXTURE2D(_ChevTex);  SAMPLER(sampler_ChevTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Ramp0, _Ramp1, _Ramp2, _Ramp3, _Ramp4; // linear HDR, from the hottest to the dying colour
                float4 _HotTint;     // hot leading-edge tint (defaults to warm cream for Valencina)
                float4 _ShapeRect;   // u0, u1, v0, v1 of the drawn silhouette inside the texture
                float4 _NoiseScale;  // per metre, per width
                float4 _Chev;        // per metre, per width, strength, part of the width from the inner edge
                float4 _Pivot;       // xyz pivot of tilt and growth, w = path length in metres
                float _Head;         // metres of the path already drawn
                float _Len;          // metres from the head to the tip of the tail
                float _Age;          // 0..1 position on the colour ramp
                float _Erode;        // 0..1
                float _Alpha;
                float _Intensity;
                float _Seed;
                float _Tilt;         // radians around the local forward axis, released towards the end of the path
                float _Grow;
                float _Cover;        // 0 additive .. 1 opaque body
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; float fogFactor : TEXCOORD2; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 rel = (IN.positionOS.xyz - _Pivot.xyz) * (1.0 + _Grow);
                float ang = _Tilt * smoothstep(0.0, 1.0, _Pivot.w - IN.uv.x);
                float sn, cs; sincos(ang, sn, cs);
                rel.xy = float2(cs * rel.x + sn * rel.y, cs * rel.y - sn * rel.x);
                OUT.positionCS = TransformObjectToHClip(rel + _Pivot.xyz);
                OUT.uv = IN.uv;
                OUT.uv1 = IN.uv1;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            float3 Ramp(float g)
            {
                g = saturate(g) * 4.0;
                float3 c = lerp(_Ramp0.rgb, _Ramp1.rgb, saturate(g));
                c = lerp(c, _Ramp2.rgb, saturate(g - 1.0));
                c = lerp(c, _Ramp3.rgb, saturate(g - 2.0));
                return lerp(c, _Ramp4.rgb, saturate(g - 3.0));
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float s = IN.uv.x, v = IN.uv.y;
                float k = (_Head - IN.uv1.x - s) / max(0.01, _Len * IN.uv1.y);
                clip(min(k, 1.0 - k));
                k = saturate(k);

                float2 shapeUv = float2(lerp(_ShapeRect.x, _ShapeRect.y, k * sqrt(k)), lerp(_ShapeRect.z, _ShapeRect.w, v));
                float shape = SAMPLE_TEXTURE2D_LOD(_ShapeTex, sampler_ShapeTex, shapeUv, 0).r;
                float n = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(s * _NoiseScale.x + _Seed, v * _NoiseScale.y + _Seed * 0.37)).r;
                // Ribs start at the inner edge and take over the whole width as the trail cools.
                float ribEdge = lerp(_Chev.w, 1.05, saturate(_Age * 1.3 - 0.45));
                float rib = SAMPLE_TEXTURE2D(_ChevTex, sampler_ChevTex, float2(s * _Chev.x, v * _Chev.y)).r
                          * _Chev.z * smoothstep(ribEdge, ribEdge * 0.55, v);

                float edge = saturate(min(v, 1.0 - v) / max(fwidth(v) * 1.25, 1e-4));
                float body = smoothstep(0.03, 0.26, shape) * edge;
                float solid = shape * 0.62 + n * 0.46 + v * v * 0.26 + rib * 0.42 * saturate(_Age * 1.6);
                float cut = _Erode * 1.62;
                float a = body * smoothstep(cut - 0.20, cut + 0.03, solid) * _Alpha;

                float g = _Age + (1.0 - v) * 0.15 + k * 0.20 + rib * 0.30 - n * 0.05;
                float3 col = Ramp(g);
                // A fresh trail is white-hot in the outer half behind the head.
                float hot = saturate(1.0 - _Age * 6.0) * smoothstep(0.38, 0.72, v) * smoothstep(1.0, 0.86, v) * saturate(1.15 - k * 1.3) * (0.65 + 0.7 * n);
                float3 hotTint = (_HotTint.r + _HotTint.g + _HotTint.b) > 0.01 ? _HotTint.rgb : float3(1.0, 0.88, 0.58);
                col = lerp(col, max(col.r, max(col.g, col.b)) * hotTint, saturate(hot)) * _Intensity;
                col *= 1.0 - 0.85 * smoothstep(0.90, 0.99, v) * smoothstep(0.80, 1.0, _Age);
                float cover = saturate(_Cover);
                col = MixFogColor(col, unity_FogColor.rgb * cover, IN.fogFactor);
                return half4(col * a, a * cover);
            }
            ENDHLSL
        }
    }
}
