using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Fbt.View
{
    /// <summary>
    /// Shared static render helpers for Ryougi Shiki's 3D FGO Arcade tanto (<c>RyougiTantoMesh.asset</c>)
    /// and minimalist ground tactical markers (<c>RyougiGroundMarker.shader</c>).
    /// Combat skill VFX for AA/Q/W/E/D/T/R are intentionally stripped pending redesign.
    /// </summary>
    internal static class RyougiShikiVfxEngine
    {
        static bool initialized;
        static bool reloadHooked;

        // Resources-owned assets (never Destroyed in DisposeSharedAssets)
        static Mesh assetTantoMesh;
        static Texture2D assetWeaponTex;

        // Runtime HideAndDontSave GPU objects (destroyed in DisposeSharedAssets)
        static Mesh fallbackTantoMesh;
        static Material matKnife;
        static Material matGround;
        static MaterialPropertyBlock mpb;

        static readonly int IdMainTex = Shader.PropertyToID("_MainTex");
        static readonly int IdAccentColor = Shader.PropertyToID("_AccentColor");
        static readonly int IdPhase = Shader.PropertyToID("_Phase");
        static readonly int IdIntensity = Shader.PropertyToID("_Intensity");
        static readonly int IdMode = Shader.PropertyToID("_Mode");
        static readonly int IdParams = Shader.PropertyToID("_Params");

        static readonly int IdEdgeGlowColor = Shader.PropertyToID("_EdgeGlowColor");
        static readonly int IdWarnColor = Shader.PropertyToID("_WarnColor");
        static readonly int IdEdgeIntensity = Shader.PropertyToID("_EdgeIntensity");
        static readonly int IdHighlight = Shader.PropertyToID("_Highlight");
        static readonly int IdWarnFrac = Shader.PropertyToID("_WarnFrac");

        static readonly Color SteelMid = new Color(0.72f, 1.12f, 1.62f, 1f);
        static readonly Color DeathCrimson = new Color(2.15f, 0.08f, 0.18f, 1f);
        static readonly Color MysticTurquoise = new Color(0.20f, 1.84f, 1.68f, 1f);

        // ── Asset Lifecycle ─────────────────────────────────────────────────

        public static void PrewarmAssets() => EnsureAssets();

        static void EnsureAssets()
        {
            if (initialized && matKnife != null && matGround != null && ActiveTantoMesh != null)
                return;

            initialized = true;
            HookReload();

            if (assetTantoMesh == null) assetTantoMesh = Resources.Load<Mesh>("Vfx/RyougiShiki/RyougiTantoMesh");
            if (assetWeaponTex == null) assetWeaponTex = Resources.Load<Texture2D>("Vfx/RyougiShiki/ryougi_weapon");

            var shKnife = ViewRuntimeUtils.ResolveShader("Vfx/RyougiShiki/RyougiKnife", "Fbt/RyougiKnife");
            var shGround = ViewRuntimeUtils.ResolveShader("Vfx/RyougiShiki/RyougiGroundMarker", "Fbt/RyougiGroundMarker");

            if (shKnife != null && matKnife == null)
            {
                matKnife = new Material(shKnife) { name = "RyougiTantoMat", hideFlags = HideFlags.HideAndDontSave };
                if (assetWeaponTex != null) matKnife.SetTexture(IdMainTex, assetWeaponTex);
                VfxPlayer.EnqueueMaterialWarmup(matKnife);
            }

            if (shGround != null && matGround == null)
            {
                matGround = new Material(shGround) { name = "RyougiGroundMarkerMat", hideFlags = HideFlags.HideAndDontSave, renderQueue = 3042 };
                VfxPlayer.EnqueueMaterialWarmup(matGround);
            }

            if (assetTantoMesh == null && fallbackTantoMesh == null) fallbackTantoMesh = BuildFallbackTantoMesh();
        }

        static Mesh ActiveTantoMesh => assetTantoMesh != null ? assetTantoMesh : fallbackTantoMesh;

        static void HookReload()
        {
            if (reloadHooked) return;
            reloadHooked = true;
#if UNITY_EDITOR
            AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
#endif
        }

        public static void DisposeSharedAssets()
        {
            assetTantoMesh = null;
            assetWeaponTex = null;

            ViewRuntimeUtils.DestroySafe(ref fallbackTantoMesh);
            ViewRuntimeUtils.DestroySafe(ref matKnife);
            ViewRuntimeUtils.DestroySafe(ref matGround);
            initialized = false;
        }

        // ── Low-Level Draw Helpers ──────────────────────────────────────────

        static void DrawTanto(Matrix4x4 mtx, Color edgeGlow, float edgeIntensity, float highlight, float warnFrac, float phase, Camera cam = null)
        {
            var mesh = ActiveTantoMesh;
            if (mesh == null || matKnife == null) return;
            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetColor(IdEdgeGlowColor, edgeGlow);
            mpb.SetColor(IdWarnColor, DeathCrimson);
            mpb.SetFloat(IdEdgeIntensity, edgeIntensity);
            mpb.SetFloat(IdHighlight, highlight);
            mpb.SetFloat(IdWarnFrac, warnFrac);
            mpb.SetFloat(IdPhase, phase);
            Graphics.DrawMesh(mesh, mtx, matKnife, 0, cam, 0, mpb, ShadowCastingMode.Off, receiveShadows: false);
        }

        static void DrawGroundMarker(Matrix4x4 mtx, float mode, float phase, float intensity, Vector4 extraParams, Camera cam = null)
        {
            if (matGround == null) return;
            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetFloat(IdMode, mode);
            mpb.SetFloat(IdPhase, phase);
            mpb.SetFloat(IdIntensity, intensity);
            mpb.SetColor(IdAccentColor, DeathCrimson);
            mpb.SetVector(IdParams, extraParams);
            Graphics.DrawMesh(ViewRuntimeUtils.GetUnitQuadXZ(), mtx, matGround, 0, cam, 0, mpb, ShadowCastingMode.Off, receiveShadows: false);
        }

        // ── 3D Tanto & Tactical Ground Markers ──────────────────────────────

        public static void DrawKnifeProjectile(Vector3 pos, Quaternion rot, float elapsed, bool scarletAccent, Camera cam = null)
        {
            EnsureAssets();
            float bank = Mathf.Sin(elapsed * 20f) * 6f;
            var bladeRot = rot * Quaternion.Euler(0f, 0f, bank);
            Color edgeGlow = scarletAccent ? DeathCrimson : SteelMid;
            DrawTanto(Matrix4x4.TRS(pos, bladeRot, new Vector3(1.18f, 1.18f, 1.24f)),
                edgeGlow, scarletAccent ? 1.45f : 0.78f, scarletAccent ? 0.50f : 0.14f, scarletAccent ? 0.88f : 0f, elapsed * 3.0f, cam);
        }

        public static void DrawGroundKnife(Vector3 worldPos, float facingRad, float remainingFrac, float pickupRadiusMeters,
            float clock, bool highlighted, Camera cam = null)
        {
            EnsureAssets();
            float yawDeg = 90f - facingRad * Mathf.Rad2Deg;
            float pulse = 0.94f + 0.06f * Mathf.Sin(clock * (highlighted ? 6.5f : 3.8f));
            float warnFrac = remainingFrac < 0.24f ? Mathf.Clamp01((0.24f - remainingFrac) / 0.24f) : 0f;
            float hi = highlighted ? 1f : 0f;

            float sigilScale = pickupRadiusMeters / 0.465f;
            DrawGroundMarker(Matrix4x4.TRS(worldPos + Vector3.up * 0.036f, Quaternion.identity, new Vector3(sigilScale, 1f, sigilScale)),
                mode: 0f, phase: clock, intensity: highlighted ? 1.15f : 0.96f,
                new Vector4(Mathf.Clamp01(remainingFrac), hi, pulse, warnFrac), cam);

            float tremble = warnFrac > 0.2f ? Mathf.Sin(clock * 42f) * 1.6f * warnFrac : 0f;
            var knifeRot = Quaternion.Euler(56f + tremble, yawDeg, 10f);
            Vector3 bladeFwd = knifeRot * Vector3.forward;
            float scale = highlighted ? 1.20f : 1.12f;
            var knifePos = worldPos + Vector3.up * 0.03f - bladeFwd * (0.44f * scale);
            DrawTanto(Matrix4x4.TRS(knifePos, knifeRot, Vector3.one * scale),
                warnFrac > 0.15f ? DeathCrimson : (highlighted ? MysticTurquoise : SteelMid),
                highlighted ? 1.05f : 0.65f, hi, warnFrac, clock, cam);
        }

        public static void DrawFallingKnife(Vector3 groundTargetPos, float elapsed, float duration, float peakHeightMeters,
            bool locked, float pickupRadiusMeters, Camera cam = null)
        {
            EnsureAssets();
            float u = duration > 1e-4f ? Mathf.Clamp01(elapsed / duration) : 1f;
            float hFrac;
            if (u < 0.32f) { float t = u / 0.32f; hFrac = 1f - (1f - t) * (1f - t); }
            else if (u < 0.70f) { float t = (u - 0.32f) / 0.38f; hFrac = 1f - 0.06f * t * t; }
            else { float t = (u - 0.70f) / 0.30f; hFrac = Mathf.Max(0f, 0.94f * (1f - t * t)); }

            var knifePos = groundTargetPos + Vector3.up * (peakHeightMeters * hFrac + 0.32f);
            bool plunging = u >= 0.70f;
            var rot = plunging
                ? Quaternion.Euler(90f, elapsed * 160f, 0f)
                : Quaternion.Euler(90f + elapsed * 780f, elapsed * 210f, 12f);

            float reticleScale = pickupRadiusMeters / 0.465f;
            DrawGroundMarker(Matrix4x4.TRS(groundTargetPos + Vector3.up * 0.040f, Quaternion.identity, new Vector3(reticleScale, 1f, reticleScale)),
                mode: 1f, phase: elapsed, intensity: locked ? 1.18f : 0.98f,
                new Vector4(u, locked ? 1f : 0f, 0f, 0f), cam);

            DrawTanto(Matrix4x4.TRS(knifePos, rot, Vector3.one * 1.18f),
                locked ? DeathCrimson : MysticTurquoise, locked ? 1.35f : 0.92f, locked ? 0.60f : 0.30f, locked ? 0.85f : 0f, elapsed * 3.0f, cam);
        }

        public static void DrawQDropPreview(
            Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, int pointCount,
            bool willSpawnKnife, Vector3 landingPos, float landingAngleRad, float pickupRadiusMeters,
            float progress, bool inFlight, bool ricocheted, float clock, Camera cam = null)
        {
            EnsureAssets();
            if (!inFlight && pointCount >= 2)
            {
                DrawPreviewSegment(p0, p1, isCrimson: false, clock, cam);
                if (pointCount >= 3) DrawPreviewSegment(p1, p2, isCrimson: true, clock, cam);
                if (pointCount >= 4) DrawPreviewSegment(p2, p3, isCrimson: true, clock, cam);
            }

            if (willSpawnKnife)
            {
                float reticleScale = pickupRadiusMeters / 0.465f;
                DrawGroundMarker(Matrix4x4.TRS(landingPos + Vector3.up * 0.042f, Quaternion.identity, new Vector3(reticleScale, 1f, reticleScale)),
                    mode: 1f, phase: clock, intensity: ricocheted ? 1.05f : 0.85f,
                    new Vector4(Mathf.Clamp01(progress), (inFlight && ricocheted) ? 1f : 0f, 0f, 0f), cam);
            }
        }

        static void DrawPreviewSegment(Vector3 a, Vector3 b, bool isCrimson, float clock, Camera cam)
        {
            Vector3 delta = b - a;
            delta.y = 0f;
            float len = delta.magnitude;
            if (len < 0.08f) return;
            Vector3 mid = (a + b) * 0.5f + Vector3.up * 0.044f;
            Quaternion rot = Quaternion.LookRotation(delta / len, Vector3.up) * Quaternion.Euler(0f, -90f, 0f);
            DrawGroundMarker(Matrix4x4.TRS(mid, rot, new Vector3(len, 1f, 0.14f)),
                mode: 2f, phase: clock, intensity: isCrimson ? 0.95f : 0.78f,
                new Vector4(isCrimson ? 1f : 0f, Mathf.Max(2f, len * 1.4f), 0f, 0f), cam);
        }

        static Mesh BuildFallbackTantoMesh()
        {
            var m = new Mesh { name = "RyougiTantoFallback", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = new[]
            {
                new Vector3(0f, 0f, 0.42f), new Vector3(-0.025f, 0f, -0.04f), new Vector3(0.025f, 0f, -0.04f),
                new Vector3(0f, 0.014f, -0.04f), new Vector3(0f, -0.014f, -0.04f), new Vector3(0f, 0f, -0.22f),
            };
            m.triangles = new[] { 0, 3, 1, 0, 2, 3, 0, 1, 4, 0, 4, 2, 5, 1, 3, 5, 3, 2, 5, 4, 1, 5, 2, 4 };
            m.RecalculateNormals();
            return m;
        }
    }
}
