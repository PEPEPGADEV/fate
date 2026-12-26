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
    /// Combat skill VFX live in <see cref="RyougiShikiFx"/>.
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

        static readonly Color SteelMid = new Color(1.05f, 1.38f, 1.95f, 1f);
        static readonly Color DeathCrimson = new Color(2.85f, 0.16f, 0.28f, 1f);
        static readonly Color IdleCrimsonSilver = new Color(2.05f, 0.26f, 0.38f, 1f);
        static readonly Color MysticTurquoise = new Color(0.24f, 1.85f, 1.75f, 1f);

        // ── Asset Lifecycle ─────────────────────────────────────────────────

        public static void PrewarmAssets()
        {
            EnsureAssets();
            RyougiShikiFx.PrewarmSharedAssets();
        }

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
            RyougiShikiFx.DisposeSharedAssets();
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
            float bank = Mathf.Sin(elapsed * 22f) * 7f;
            var bladeRot = rot * Quaternion.Euler(0f, 0f, bank);
            Color edgeGlow = scarletAccent ? DeathCrimson : SteelMid;
            DrawTanto(Matrix4x4.TRS(pos, bladeRot, new Vector3(1.36f, 1.36f, 1.44f)),
                edgeGlow, scarletAccent ? 1.85f : 1.05f, scarletAccent ? 0.62f : 0.24f, scarletAccent ? 0.92f : 0f, elapsed * 3.4f, cam);
        }

        public static void DrawBoomerangKnifeProjectile(Vector3 pos, Quaternion rot, float elapsed, Camera cam = null, bool returning = false)
        {
            EnsureAssets();
            float spinYaw = elapsed * 1080f;
            float tilt = 12f + Mathf.Sin(elapsed * 18f) * 4f;
            var bladeRot = Quaternion.Euler(0f, spinYaw, tilt);
            float pulse = 0.5f + 0.5f * Mathf.Sin(elapsed * 14f);
            Color edgeGlow = returning
                ? Color.Lerp(DeathCrimson, SteelMid, pulse * 0.18f)
                : Color.Lerp(MysticTurquoise, SteelMid, pulse * 0.30f);
            DrawTanto(Matrix4x4.TRS(pos, bladeRot, new Vector3(1.48f, 1.42f, 1.52f)),
                edgeGlow, returning ? 1.95f : 1.40f, returning ? 0.72f : 0.48f, returning ? 0.94f : pulse * 0.22f, elapsed * 4.4f, cam);
        }

        public static void DrawGroundKnife(Vector3 worldPos, float facingRad, float remainingFrac, float pickupRadiusMeters,
            float clock, bool highlighted, Camera cam = null)
        {
            EnsureAssets();
            float yawDeg = 90f - facingRad * Mathf.Rad2Deg;
            float pulse = 0.94f + 0.06f * Mathf.Sin(clock * (highlighted ? 6.2f : 3.4f));
            float warnFrac = remainingFrac < 0.25f ? Mathf.Clamp01((0.25f - remainingFrac) / 0.25f) : 0f;
            float hi = highlighted ? 1f : 0f;

            // Align the ground stone slit & contact shadow with the planted blade's lean direction.
            float sigilScale = pickupRadiusMeters / 0.45f;
            var sealRot = Quaternion.Euler(0f, yawDeg, 0f);
            DrawGroundMarker(Matrix4x4.TRS(worldPos + Vector3.up * 0.032f, sealRot, new Vector3(sigilScale, 1f, sigilScale)),
                mode: 0f, phase: clock, intensity: highlighted ? 1.12f : 1.00f,
                new Vector4(Mathf.Clamp01(remainingFrac), hi, pulse, warnFrac), cam);

            // Drive only the sharp tip (~10 cm) into pavement at an athletic 56° plunge angle, and orient the blade's
            // local roll so its broad 9 cm mirror-steel flat face (+Y normal, X width) always faces up toward the
            // Fuyuki game camera/sky regardless of throw yaw — never edge-on as a skinny dark stick!
            float tremble = warnFrac > 0.18f
                ? Mathf.Sin(clock * 46f) * 2.2f * warnFrac
                : (highlighted ? Mathf.Sin(clock * 10f) * 0.6f : 0f);
            Quaternion baseRot = Quaternion.Euler(56f + tremble, yawDeg, 0f);
            Vector3 bladeFwd = (baseRot * Vector3.forward).normalized;
            // Prevent knives thrown straight north from aligning with Fuyuki's 55° camera ray and foreshortening into a dot.
            Vector3 viewFwd = cam != null ? cam.transform.forward : new Vector3(0f, -0.819f, 0.574f);
            float camAlign = Vector3.Dot(bladeFwd, viewFwd);
            if (Mathf.Abs(camAlign) > 0.82f)
            {
                float deflect = (yawDeg >= 0f ? 32f : -32f) * Mathf.InverseLerp(0.82f, 0.99f, Mathf.Abs(camAlign));
                baseRot = Quaternion.Euler(52f + tremble, yawDeg + deflect, 0f);
                bladeFwd = (baseRot * Vector3.forward).normalized;
            }
            Vector3 preferredFaceUp = new Vector3(0f, 0.85f, -0.52f).normalized;
            if (cam != null)
            {
                Vector3 toCam = cam.transform.position - worldPos;
                if (toCam.sqrMagnitude > 1e-4f)
                    preferredFaceUp = Vector3.Lerp(Vector3.up, toCam.normalized, 0.55f).normalized;
            }
            Vector3 faceNormal = Vector3.ProjectOnPlane(preferredFaceUp, bladeFwd);
            if (faceNormal.sqrMagnitude < 1e-4f) faceNormal = Vector3.ProjectOnPlane(Vector3.up, bladeFwd);
            Quaternion knifeRot = Quaternion.LookRotation(bladeFwd, faceNormal.normalized);

            float scale = highlighted ? 1.38f : 1.28f;
            var knifePos = worldPos + Vector3.up * 0.015f - bladeFwd * (0.57f * scale);
            DrawTanto(Matrix4x4.TRS(knifePos, knifeRot, Vector3.one * scale),
                warnFrac > 0.15f ? DeathCrimson : (highlighted ? MysticTurquoise : IdleCrimsonSilver),
                highlighted ? 1.22f : 0.92f, hi, warnFrac, clock, cam);
        }

        public static float FallingKnifeHeightAt(float elapsed, float duration, float peakHeightMeters)
        {
            float u = duration > 1e-4f ? Mathf.Clamp01(elapsed / duration) : 1f;
            float hFrac;
            if (u < 0.32f) { float t = u / 0.32f; hFrac = 1f - (1f - t) * (1f - t); }
            else if (u < 0.70f) { float t = (u - 0.32f) / 0.38f; hFrac = 1f - 0.06f * t * t; }
            else { float t = (u - 0.70f) / 0.30f; hFrac = Mathf.Max(0f, 0.94f * (1f - t * t)); }
            // Keep visual arc apex well below the 14 m game camera so perspective never blows up the tanto.
            float visualPeak = Mathf.Min(peakHeightMeters, 3.25f);
            return visualPeak * hFrac + 0.32f;
        }

        public static void DrawFallingKnife(Vector3 groundTargetPos, float elapsed, float duration, float peakHeightMeters,
            bool locked, float pickupRadiusMeters, Camera cam = null)
        {
            EnsureAssets();
            float u = duration > 1e-4f ? Mathf.Clamp01(elapsed / duration) : 1f;
            var knifePos = groundTargetPos + Vector3.up * FallingKnifeHeightAt(elapsed, duration, peakHeightMeters);
            bool plunging = u >= 0.70f;
            var rot = plunging
                ? Quaternion.Euler(90f, elapsed * 160f, 0f)
                : Quaternion.Euler(90f + elapsed * 780f, elapsed * 210f, 12f);

            float reticleScale = pickupRadiusMeters / 0.465f;
            DrawGroundMarker(Matrix4x4.TRS(groundTargetPos + Vector3.up * 0.040f, Quaternion.identity, new Vector3(reticleScale, 1f, reticleScale)),
                mode: 1f, phase: elapsed, intensity: locked ? 1.18f : 0.98f,
                new Vector4(u, locked ? 1f : 0f, 0f, 0f), cam);

            DrawTanto(Matrix4x4.TRS(knifePos, rot, Vector3.one * 1.24f),
                locked ? DeathCrimson : MysticTurquoise, locked ? 1.45f : 0.86f, locked ? 0.58f : 0.22f, locked ? 0.90f : 0f, elapsed * 3.4f, cam);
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

        public static void DrawBoomerangPreview(Vector3[] points, int count, int hookStartIndex, Vector3 targetPos, float clock, Camera cam = null)
        {
            EnsureAssets();
            if (points == null || count < 3) return;
            for (int i = 0; i < count - 1; i++)
                DrawPreviewSegment(points[i], points[i + 1], isCrimson: i >= hookStartIndex, clock, cam);

            DrawGroundMarker(Matrix4x4.TRS(targetPos + Vector3.up * 0.042f, Quaternion.identity, new Vector3(1.30f, 1f, 1.30f)),
                mode: 1f, phase: clock, intensity: 0.96f, new Vector4(0.45f, 1f, 0f, 0f), cam);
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
