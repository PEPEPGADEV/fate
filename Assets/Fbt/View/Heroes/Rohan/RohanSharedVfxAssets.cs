using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Shared static GPU assets for Kishibe Rohan's Heaven's Door VFX classes:
    /// immutable <c>Fbt/RohanMangaPage</c>, <c>Fbt/RohanSketchAura</c>, and JoJo symbol materials,
    /// shared quads (delegating unit quad to <see cref="ViewRuntimeUtils.GetUnitQuadXY"/>),
    /// and cached procedural ring meshes with unified lifecycle disposal.
    /// </summary>
    internal static class RohanSharedVfxAssets
    {
        static readonly int UvRectId = Shader.PropertyToID("_UvRect");
        static readonly int PageMarginId = Shader.PropertyToID("_PageMargin");
        static readonly int CornerRoundId = Shader.PropertyToID("_CornerRound");

        static Material mangaPageMat;
        static Material sketchAuraMat;
        static Material jojoSymbolMat;
        static Mesh artRingMesh;
        static Mesh inspirationRingMesh;
        static Mesh reviveRingMesh;
        static Mesh safetyLockRingMesh;
        static readonly Mesh[] symbolQuadMeshes = new Mesh[4];
        static bool reloadHooked;

        static void HookReload()
        {
            if (reloadHooked) return;
            reloadHooked = true;
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
#endif
        }

        public static Shader ResolveMangaPageShader(string fallbackShader = "Universal Render Pipeline/Unlit") =>
            ViewRuntimeUtils.ResolveShader("Vfx/RohanMangaPageRef", "Fbt/RohanMangaPage", fallbackShader);

        public static Shader ResolveSketchAuraShader(string fallbackShader = "Universal Render Pipeline/Unlit") =>
            ViewRuntimeUtils.ResolveShader("Vfx/RohanSketchAuraRef", "Fbt/RohanSketchAura", fallbackShader);

        public static Material GetMangaPageMaterial()
        {
            if (mangaPageMat != null) return mangaPageMat;
            HookReload();
            var sh = ResolveMangaPageShader();
            if (sh == null) return null;
            mangaPageMat = new Material(sh) { name = "RohanSharedMangaPageMat", hideFlags = HideFlags.HideAndDontSave };
            if (mangaPageMat.HasProperty(UvRectId)) mangaPageMat.SetVector(UvRectId, new Vector4(0f, 0f, 1f, 1f));
            if (mangaPageMat.HasProperty(PageMarginId)) mangaPageMat.SetFloat(PageMarginId, 0f);
            if (mangaPageMat.HasProperty(CornerRoundId)) mangaPageMat.SetFloat(CornerRoundId, 0f);
            return mangaPageMat;
        }

        public static Material GetSketchAuraMaterial()
        {
            if (sketchAuraMat != null) return sketchAuraMat;
            HookReload();
            var sh = ResolveSketchAuraShader();
            if (sh == null) return null;
            sketchAuraMat = new Material(sh) { name = "RohanSharedSketchAuraMat", hideFlags = HideFlags.HideAndDontSave };
            return sketchAuraMat;
        }

        public static Material GetJojoSymbolMaterial()
        {
            if (jojoSymbolMat != null) return jojoSymbolMat;
            HookReload();
            var sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) return null;
            jojoSymbolMat = new Material(sh)
            {
                name = "RohanSharedJojoSymbolMat",
                hideFlags = HideFlags.HideAndDontSave,
                renderQueue = 3150,
            };
            return jojoSymbolMat;
        }

        public static Mesh GetUnitQuad() => ViewRuntimeUtils.GetUnitQuadXY();

        /// <summary>2x2 JoJo symbol atlas quad: 0=TL, 1=TR, 2=BL, 3=BR.</summary>
        public static Mesh GetSymbolQuad(int index)
        {
            if ((uint)index >= (uint)symbolQuadMeshes.Length) return GetUnitQuad();
            if (symbolQuadMeshes[index] != null) return symbolQuadMeshes[index];
            HookReload();
            float uMin = (index & 1) != 0 ? 0.5f : 0.0f;
            float vMin = index < 2 ? 0.5f : 0.0f;
            symbolQuadMeshes[index] = BuildUvQuad($"RohanSymbolQuad_{index}", uMin, vMin, uMin + 0.5f, vMin + 0.5f);
            return symbolQuadMeshes[index];
        }

        public static Mesh GetArtRingMesh()
        {
            if (artRingMesh != null) return artRingMesh;
            HookReload();
            artRingMesh = BuildRingMesh("RohanGazeRingMesh", 32, 0.78f, 1.0f,
                uvSwapped: false, uScale: 0.5f, uOffset: 0.25f, vInner: 0.25f, vOuter: 0.75f,
                calligraphyBase: 1f, calligraphyAmp: 0f, vertexAlpha: 1f);
            return artRingMesh;
        }

        public static Mesh GetInspirationRingMesh()
        {
            if (inspirationRingMesh != null) return inspirationRingMesh;
            HookReload();
            inspirationRingMesh = BuildRingMesh("RohanInspRing", 48, 0.86f, 1.0f,
                uvSwapped: true, uScale: 1f, uOffset: 0f, vInner: 0.08f, vOuter: 0.92f,
                calligraphyBase: 0.72f, calligraphyAmp: 0.28f, vertexAlpha: 0.95f);
            return inspirationRingMesh;
        }

        public static Mesh GetReviveRingMesh()
        {
            if (reviveRingMesh != null) return reviveRingMesh;
            HookReload();
            reviveRingMesh = BuildRingMesh("RohanReviveRing", 36, 0.72f, 1.0f,
                uvSwapped: false, uScale: 3f, uOffset: 0f, vInner: 0f, vOuter: 1f,
                calligraphyBase: 1f, calligraphyAmp: 0f, vertexAlpha: 1f);
            return reviveRingMesh;
        }

        public static Mesh GetSafetyLockRingMesh()
        {
            if (safetyLockRingMesh != null) return safetyLockRingMesh;
            HookReload();
            safetyLockRingMesh = BuildRingMesh("RohanSafetyLockFlashRing", 40, 0.78f, 1.0f,
                uvSwapped: true, uScale: 1f, uOffset: 0f, vInner: 0.1f, vOuter: 0.9f,
                calligraphyBase: 1f, calligraphyAmp: 0f, vertexAlpha: 1f);
            return safetyLockRingMesh;
        }

        public static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref mangaPageMat);
            ViewRuntimeUtils.DestroySafe(ref sketchAuraMat);
            ViewRuntimeUtils.DestroySafe(ref jojoSymbolMat);
            ViewRuntimeUtils.DestroySafe(ref artRingMesh);
            ViewRuntimeUtils.DestroySafe(ref inspirationRingMesh);
            ViewRuntimeUtils.DestroySafe(ref reviveRingMesh);
            ViewRuntimeUtils.DestroySafe(ref safetyLockRingMesh);
            for (int i = 0; i < symbolQuadMeshes.Length; i++)
                ViewRuntimeUtils.DestroySafe(ref symbolQuadMeshes[i]);
        }

        static Mesh BuildUvQuad(string name, float uMin, float vMin, float uMax, float vMax)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
            };
            m.uv = new[]
            {
                new Vector2(uMin, vMin),
                new Vector2(uMax, vMin),
                new Vector2(uMax, vMax),
                new Vector2(uMin, vMax),
            };
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildRingMesh(
            string name, int segments, float innerR, float outerR,
            bool uvSwapped, float uScale, float uOffset, float vInner, float vOuter,
            float calligraphyBase, float calligraphyAmp, float vertexAlpha)
        {
            var m = ViewRuntimeUtils.BuildFlatRingMesh(name, segments, innerR, outerR);
            int vCount = (segments + 1) * 2;
            var verts = calligraphyAmp > 0f ? m.vertices : null;
            var uvs = new Vector2[vCount];
            var cols = new Color[vCount];
            var col = new Color(1f, 1f, 1f, vertexAlpha);

            for (int i = 0; i <= segments; i++)
            {
                float frac = i / (float)segments;
                if (verts != null)
                {
                    float a = frac * Mathf.PI * 2f;
                    float stroke = calligraphyBase + calligraphyAmp * Mathf.Sin(a * 2f);
                    float rIn = Mathf.Lerp(outerR, innerR, stroke);
                    verts[i * 2] = new Vector3(Mathf.Cos(a) * rIn, 0f, Mathf.Sin(a) * rIn);
                }
                float along = uOffset + frac * uScale;
                if (uvSwapped)
                {
                    uvs[i * 2] = new Vector2(vInner, along);
                    uvs[i * 2 + 1] = new Vector2(vOuter, along);
                }
                else
                {
                    uvs[i * 2] = new Vector2(along, vInner);
                    uvs[i * 2 + 1] = new Vector2(along, vOuter);
                }
                cols[i * 2] = col;
                cols[i * 2 + 1] = col;
            }

            if (verts != null) m.vertices = verts;
            m.uv = uvs;
            m.colors = cols;
            m.RecalculateBounds();
            return m;
        }
    }
}
