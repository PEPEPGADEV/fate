using System;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Strictly-local diegetic atmospheric 3D FX for Tohno Shiki's Schizophrenia visions
    /// (zero arcade floor circles, zero arrows/gizmos — only grounded horror presentation):
    /// <list type="bullet">
    /// <item><b>SilhouetteGaze</b>: subtle head-sized glowing crimson pinprick eyes peering out of darkened silhouettes + soft dark ink ground shadow.</item>
    /// <item><b>BloodEclipse</b>: slow rising dark-crimson ash embers drifting upward through the night air.</item>
    /// </list>
    /// Zero gameplay impact and zero network traffic; all static GPU assets dispose cleanly on reload &amp; destroy.
    /// </summary>
    internal sealed class TohnoSchizoEventFxView
    {
        const int MaxSilhouetteSlots = 8;
        const int MaxEclipseEmbers = 16;

        static readonly int ColorId = Shader.PropertyToID("_Color");

        static Mesh sharedQuadMesh;
        static Texture2D sharedSoftDiscTex;
        static Texture2D sharedEyesTex;
        static Material sharedDiscMat;
        static Material sharedEyesMat;
#if UNITY_EDITOR
        static bool reloadHooked;
#endif

        sealed class SilhouetteFxSlot
        {
            public GameObject EyesGo;
            public MeshRenderer EyesMr;
            public GameObject MistGo;
            public MeshRenderer MistMr;
        }

        sealed class EmberSlot
        {
            public GameObject Go;
            public MeshRenderer Mr;
            public Vector3 Offset;
            public float SpeedY;
            public float Phase;
            public float Scale;
        }

        GameObject rootGo;
        MaterialPropertyBlock propBlock;

        readonly SilhouetteFxSlot[] silhouetteSlots = new SilhouetteFxSlot[MaxSilhouetteSlots];

        GameObject eclipseRoot;
        readonly EmberSlot[] eclipseEmbers = new EmberSlot[MaxEclipseEmbers];
        bool eclipseEmbersInit;

        float clock;
        bool paused;

        public void OnPauseChanged(bool isPaused)
        {
            paused = isPaused;
        }

        public void Step(
            Simulation drawnWorld,
            Unit unit,
            TohnoSchizophreniaState s,
            Vector3 heroWorldPos,
            float udt,
            float ambientMadness01 = 0f,
            bool inArena = true)
        {
            if (!paused && udt > 0f)
                clock += udt;

            bool active = drawnWorld != null && unit != null && unit.IsAlive && s != null && s.IsActive;
            var kind = active ? s.ActiveKind : TohnoSchizoKind.None;

            if (kind == TohnoSchizoKind.SilhouetteGaze)
                StepSilhouetteGazeFx(drawnWorld, unit, s);
            else
                HideSilhouettes();

            bool eclipseActive = kind == TohnoSchizoKind.BloodEclipse;
            float ambientAsh01 = inArena && kind != TohnoSchizoKind.MansionFlashback
                ? SmoothStep01(0.28f, 0.95f, ambientMadness01)
                : 0f;
            if (eclipseActive)
                StepBloodEclipseFx(s, heroWorldPos, udt, ambientAsh01: 0f);
            else if (ambientAsh01 > 0.01f && drawnWorld != null && unit != null && unit.IsAlive)
                StepBloodEclipseFx(null, heroWorldPos, udt, ambientAsh01: ambientAsh01);
            else
                HideEclipse();
        }

        void StepSilhouetteGazeFx(Simulation world, Unit ownUnit, TohnoSchizophreniaState s)
        {
            float blend = s.SubPhase == TohnoSchizoSubPhase.Aftermath
                ? (s.Duration > 1e-4f ? Mathf.Clamp01(1f - s.Elapsed / s.Duration) : 0f)
                : (s.SilhouetteGazeRampDuration > 1e-4f ? Mathf.Clamp01(s.Elapsed / s.SilhouetteGazeRampDuration) : 1f);
            float vis = SmoothStep01(0.22f, 0.78f, blend);
            if (vis <= 0.01f)
            {
                HideSilhouettes();
                return;
            }

            EnsureSharedAssets();
            if (sharedQuadMesh == null || sharedEyesMat == null || sharedDiscMat == null) return;
            EnsureRoot();

            var cam = HudChrome.MainCamera;
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.Euler(56f, 0f, 0f);
            Vector3 camBack = cam != null ? -cam.transform.forward : Vector3.back;

            int used = 0;
            for (int i = 0; i < world.Units.Count && used < MaxSilhouetteSlots; i++)
            {
                var u = world.Units[i];
                if (u == null || !u.IsAlive || u == ownUnit || u.Kind != UnitKind.Hero) continue;
                if (u.IsHiddenFromMap || !world.IsVisibleTo(u, ownUnit)) continue;

                var slot = EnsureSilhouetteSlot(used++);
                var wp = WorldScale.ToWorld(u.Position);
                float headY = Mathf.Clamp(Loadouts.HeadHeight(u.Loadout) * WorldScale.MetersPerUnit - 0.10f, 1.48f, 2.08f);
                float pulse = 0.84f + 0.16f * Mathf.Sin(clock * 5.2f + u.Id * 1.7f);

                // Subtle head-sized crimson pinprick eyes peering out from the pitch-black silhouette.
                slot.EyesGo.SetActive(true);
                slot.EyesGo.transform.SetPositionAndRotation(
                    wp + Vector3.up * headY + camBack * 0.48f,
                    camRot);
                float eyeScale = Mathf.Lerp(0.46f, 0.58f, vis) * (0.95f + 0.05f * pulse);
                slot.EyesGo.transform.localScale = new Vector3(eyeScale, eyeScale * 0.42f, 1f);
                SetColor(slot.EyesMr, new Color(0.92f, 0.05f, 0.12f, 0.86f * vis * pulse));

                // Quiet dark-ink ground shadow pooling subtly beneath the blackened figure.
                slot.MistGo.SetActive(true);
                slot.MistGo.transform.SetPositionAndRotation(
                    new Vector3(wp.x, wp.y + 0.05f, wp.z),
                    Quaternion.Euler(90f, clock * 12f + u.Id * 41f, 0f));
                float mistDiam = 1.65f + 0.35f * vis;
                slot.MistGo.transform.localScale = new Vector3(mistDiam, mistDiam, 1f);
                SetColor(slot.MistMr, new Color(0.05f, 0.008f, 0.015f, 0.40f * vis));
            }

            for (int i = used; i < MaxSilhouetteSlots; i++)
            {
                var sl = silhouetteSlots[i];
                if (sl == null) continue;
                if (sl.EyesGo != null && sl.EyesGo.activeSelf) sl.EyesGo.SetActive(false);
                if (sl.MistGo != null && sl.MistGo.activeSelf) sl.MistGo.SetActive(false);
            }
        }

        void StepBloodEclipseFx(TohnoSchizophreniaState s, Vector3 heroWorldPos, float udt, float ambientAsh01)
        {
            bool isEclipse = s != null;
            float e01;
            if (isEclipse)
            {
                float u = s.Duration > 1e-4f ? Mathf.Clamp01(s.Elapsed / s.Duration) : 1f;
                e01 = s.SubPhase == TohnoSchizoSubPhase.Telegraph ? u
                    : (s.SubPhase == TohnoSchizoSubPhase.Active ? 1f : (1f - u));
            }
            else
            {
                e01 = ambientAsh01;
            }
            if (e01 <= 0.01f)
            {
                HideEclipse();
                return;
            }
            EnsureEclipse();
            if (eclipseRoot == null) return;
            if (!eclipseRoot.activeSelf) eclipseRoot.SetActive(true);

            eclipseRoot.transform.position = new Vector3(heroWorldPos.x, heroWorldPos.y + 0.065f, heroWorldPos.z);

            int activeSlots = isEclipse ? MaxEclipseEmbers : Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(4f, 13f, ambientAsh01)), 4, MaxEclipseEmbers);
            var cam = HudChrome.MainCamera;
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.Euler(56f, 0f, 0f);
            for (int i = 0; i < MaxEclipseEmbers; i++)
            {
                var em = eclipseEmbers[i];
                if (em == null || em.Go == null) continue;
                bool show = i < activeSlots;
                if (em.Go.activeSelf != show) em.Go.SetActive(show);
                if (!show) continue;
                if (!paused && udt > 0f)
                {
                    em.Offset.y += em.SpeedY * (isEclipse ? 1f : 0.62f) * udt;
                    if (em.Offset.y > 4.4f)
                        em.Offset.y -= 4.2f;
                }
                float swayX = Mathf.Sin(clock * 1.3f + em.Phase) * 0.52f;
                float swayZ = Mathf.Cos(clock * 1.1f + em.Phase * 1.3f) * 0.52f;
                float hFade = SmoothStep01(0.20f, 0.95f, em.Offset.y) * (1f - SmoothStep01(3.3f, 4.4f, em.Offset.y));
                em.Go.transform.localPosition = new Vector3(em.Offset.x + swayX, em.Offset.y, em.Offset.z + swayZ);
                em.Go.transform.rotation = camRot;
                em.Go.transform.localScale = Vector3.one * (em.Scale * (isEclipse ? 1f : 0.78f));
                Color moteCol;
                if (isEclipse)
                {
                    moteCol = new Color(0.88f, 0.10f, 0.14f, 0.70f * e01 * hFade);
                }
                else
                {
                    bool crimsonMote = (i % 3) != 0;
                    moteCol = crimsonMote
                        ? new Color(0.86f, 0.10f, 0.18f, 0.52f * e01 * hFade)
                        : new Color(0.76f, 0.84f, 0.98f, 0.42f * e01 * hFade);
                }
                SetColor(em.Mr, moteCol);
            }
        }

        void SetColor(MeshRenderer mr, Color col)
        {
            if (mr == null) return;
            propBlock ??= new MaterialPropertyBlock();
            propBlock.SetColor(ColorId, col);
            mr.SetPropertyBlock(propBlock);
        }

        void EnsureRoot()
        {
            if (rootGo == null)
                rootGo = new GameObject("TohnoSchizoEventFx") { hideFlags = HideFlags.DontSave };
        }

        SilhouetteFxSlot EnsureSilhouetteSlot(int idx)
        {
            var sl = silhouetteSlots[idx];
            if (sl != null) return sl;
            var eyesGo = new GameObject($"SilEyes_{idx}") { hideFlags = HideFlags.DontSave };
            eyesGo.transform.SetParent(rootGo.transform, false);
            eyesGo.AddComponent<MeshFilter>().sharedMesh = sharedQuadMesh;
            var eyesMr = eyesGo.AddComponent<MeshRenderer>();
            eyesMr.sharedMaterial = sharedEyesMat;
            eyesMr.shadowCastingMode = ShadowCastingMode.Off;
            eyesMr.receiveShadows = false;

            var mistGo = new GameObject($"SilMist_{idx}") { hideFlags = HideFlags.DontSave };
            mistGo.transform.SetParent(rootGo.transform, false);
            mistGo.AddComponent<MeshFilter>().sharedMesh = sharedQuadMesh;
            var mistMr = mistGo.AddComponent<MeshRenderer>();
            mistMr.sharedMaterial = sharedDiscMat;
            mistMr.shadowCastingMode = ShadowCastingMode.Off;
            mistMr.receiveShadows = false;

            sl = new SilhouetteFxSlot { EyesGo = eyesGo, EyesMr = eyesMr, MistGo = mistGo, MistMr = mistMr };
            silhouetteSlots[idx] = sl;
            return sl;
        }

        void EnsureEclipse()
        {
            if (eclipseRoot != null) return;
            EnsureSharedAssets();
            if (sharedQuadMesh == null || sharedDiscMat == null) return;
            EnsureRoot();
            eclipseRoot = new GameObject("BloodEclipseFx") { hideFlags = HideFlags.DontSave };
            eclipseRoot.transform.SetParent(rootGo.transform, false);
            if (!eclipseEmbersInit)
            {
                eclipseEmbersInit = true;
                for (int i = 0; i < MaxEclipseEmbers; i++)
                {
                    float ang = (i / (float)MaxEclipseEmbers) * Mathf.PI * 2f + (i % 3) * 0.25f;
                    float rad = 2.4f + ((i * 37) % 100) * 0.072f;
                    var go = new GameObject($"Ember_{i}") { hideFlags = HideFlags.DontSave };
                    go.transform.SetParent(eclipseRoot.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = sharedQuadMesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = sharedDiscMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    eclipseEmbers[i] = new EmberSlot
                    {
                        Go = go,
                        Mr = mr,
                        Offset = new Vector3(Mathf.Cos(ang) * rad, 0.2f + (i % 7) * 0.55f, Mathf.Sin(ang) * rad),
                        SpeedY = 0.48f + (i % 5) * 0.12f,
                        Phase = i * 1.37f,
                        Scale = 0.14f + (i % 4) * 0.045f,
                    };
                }
            }
        }

        void HideEclipse() { if (eclipseRoot != null && eclipseRoot.activeSelf) eclipseRoot.SetActive(false); }

        void HideSilhouettes()
        {
            for (int i = 0; i < MaxSilhouetteSlots; i++)
            {
                var sl = silhouetteSlots[i];
                if (sl == null) continue;
                if (sl.EyesGo != null && sl.EyesGo.activeSelf) sl.EyesGo.SetActive(false);
                if (sl.MistGo != null && sl.MistGo.activeSelf) sl.MistGo.SetActive(false);
            }
        }

        static float SmoothStep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(1e-6f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        static void EnsureSharedAssets()
        {
#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
            }
#endif
            if (sharedQuadMesh == null)
            {
                var m = new Mesh { name = "TohnoEventFxQuad", hideFlags = HideFlags.HideAndDontSave };
                m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
                m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
                m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                m.RecalculateNormals();
                sharedQuadMesh = m;
            }

            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) return;

            if (sharedSoftDiscTex == null)
            {
                const int sz = 64;
                var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, mipChain: false) { name = "TohnoEventSoftDisc", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
                var px = new Color32[sz * sz];
                for (int y = 0; y < sz; y++)
                {
                    float ny = (y + 0.5f) / sz * 2f - 1f;
                    for (int x = 0; x < sz; x++)
                    {
                        float nx = (x + 0.5f) / sz * 2f - 1f;
                        float r = Mathf.Sqrt(nx * nx + ny * ny);
                        float a = 1f - SmoothStep01(0.18f, 0.98f, r);
                        px[y * sz + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * a * 255f));
                    }
                }
                tex.SetPixels32(px);
                tex.Apply(false, makeNoLongerReadable: true);
                sharedSoftDiscTex = tex;
            }
            if (sharedDiscMat == null)
            {
                sharedDiscMat = new Material(shader) { name = "TohnoEventSoftDiscMat", mainTexture = sharedSoftDiscTex, hideFlags = HideFlags.HideAndDontSave };
                sharedDiscMat.renderQueue = (int)RenderQueue.Transparent + 15;
            }

            if (sharedEyesTex == null)
            {
                const int w = 128, h = 64;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false) { name = "TohnoSilhouetteEyesTex", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                {
                    float ny = (y + 0.5f) / h * 2f - 1f;
                    for (int x = 0; x < w; x++)
                    {
                        float nx = (x + 0.5f) / w * 2f - 1f;
                        // Two narrow, eerie crimson almond slits with pinpoint pale-rose core.
                        float exL = (nx + 0.38f) * 2.4f;
                        float eyL = (ny + (nx + 0.38f) * 0.22f) * 3.4f;
                        float exR = (nx - 0.38f) * 2.4f;
                        float eyR = (ny - (nx - 0.38f) * 0.22f) * 3.4f;
                        float dL = Mathf.Sqrt(exL * exL + eyL * eyL);
                        float dR = Mathf.Sqrt(exR * exR + eyR * eyR);
                        float d = Mathf.Min(dL, dR);
                        float halo = 1f - SmoothStep01(0.20f, 0.94f, d);
                        float core = 1f - SmoothStep01(0.05f, 0.34f, d);
                        byte r = 255;
                        byte g = (byte)Mathf.RoundToInt(Mathf.Lerp(42f, 235f, core));
                        byte b = (byte)Mathf.RoundToInt(Mathf.Lerp(64f, 240f, core));
                        byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(halo * 0.72f + core * 0.95f) * 255f);
                        px[y * w + x] = new Color32(r, g, b, a);
                    }
                }
                tex.SetPixels32(px);
                tex.Apply(false, makeNoLongerReadable: true);
                sharedEyesTex = tex;
            }
            if (sharedEyesMat == null)
            {
                sharedEyesMat = new Material(shader) { name = "TohnoSilhouetteEyesMat", mainTexture = sharedEyesTex, hideFlags = HideFlags.HideAndDontSave };
                sharedEyesMat.renderQueue = (int)RenderQueue.Transparent + 30;
            }
        }

        public void Reset(bool destroyImmediate)
        {
            HideSilhouettes();
            HideEclipse();
            if (destroyImmediate)
            {
                ViewRuntimeUtils.DestroySafe(ref rootGo);
                eclipseRoot = null;
                Array.Clear(eclipseEmbers, 0, eclipseEmbers.Length);
                eclipseEmbersInit = false;
                Array.Clear(silhouetteSlots, 0, silhouetteSlots.Length);
            }
        }

        internal static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref sharedQuadMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedSoftDiscTex);
            ViewRuntimeUtils.DestroySafe(ref sharedEyesTex);
            ViewRuntimeUtils.DestroySafe(ref sharedDiscMat);
            ViewRuntimeUtils.DestroySafe(ref sharedEyesMat);
        }
    }
}
