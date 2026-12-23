using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// First-person diegetic viewmodel inside Tohno Shiki's Void Mansion:
    /// <list type="bullet">
    /// <item><b>Held Antique Mansion Key</b>: once collected (<see cref="VoidTrialViewState.KeyCollected"/>),
    /// an ornate brass-gold skeleton key rises into the lower-right foreground, bobbing gently with footsteps
    /// and swaying with camera turns so the player feels the key in their hand without needing HUD text.</item>
    /// <item><b>Tsukihime Spectacles Raise/Lower</b>: whenever Tohno toggles Mystic Eyes ON/OFF, sleek dark-rimmed
    /// glasses smoothly slide down off or back up onto the first-person lens.</item>
    /// </list>
    /// </summary>
    internal sealed class TohnoVoidViewmodelView
    {
        static readonly int IdColor = Shader.PropertyToID("_Color");
        static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");

        static Mesh sharedKeyMesh;
        static Mesh sharedKeyRibbonMesh;
        static Mesh sharedGlassesFrameMesh;
        static Mesh sharedGlassesLensMesh;
        static Texture2D sharedGlassesLensTex;
        static Material sharedKeyMat;
        static Material sharedKeyRibbonMat;
        static Material sharedGlassesFrameMat;
        static Material sharedGlassesLensMat;
#if UNITY_EDITOR
        static bool reloadHooked;
#endif

        GameObject rootGo;
        GameObject keyGo;
        MeshRenderer keyRenderer;
        Transform keyRibbonTransform;
        MeshRenderer keyRibbonRenderer;
        GameObject glassesGo;
        MeshRenderer glassesFrameRenderer;
        MeshRenderer glassesLensRenderer;

        float keyRaise01;
        bool wasEyesOpen;
        bool hasEyesInit;
        float glassesAnimTimer;
        bool glassesAnimOpeningEyes;
        Vector3 prevCamForward;
        bool hasPrevCamForward;
        Vector2 swayOffset;
        MaterialPropertyBlock mpb;

        public void Step(
            in VoidTrialViewState state,
            bool fpActive,
            float walkBobPhase,
            float walkBobAmp,
            float exitProximity01,
            float pulseClock,
            float udt)
        {
            if (!state.Active || !fpActive)
            {
                Hide();
                return;
            }

            var cam = HudChrome.MainCamera ?? Camera.main;
            if (cam == null)
            {
                Hide();
                return;
            }

            EnsureBuilt();
            if (rootGo == null) return;
            if (!rootGo.activeSelf) rootGo.SetActive(true);

            // Track camera look sway smoothly without ever modifying the camera itself.
            var camTr = cam.transform;
            rootGo.transform.SetPositionAndRotation(camTr.position, camTr.rotation);

            if (!hasPrevCamForward)
            {
                prevCamForward = camTr.forward;
                hasPrevCamForward = true;
            }
            else if (udt > 1e-4f)
            {
                var deltaFwd = camTr.forward - prevCamForward;
                float swayX = Mathf.Clamp(-Vector3.Dot(deltaFwd, camTr.right) * 0.42f, -0.025f, 0.025f);
                float swayY = Mathf.Clamp(-Vector3.Dot(deltaFwd, camTr.up) * 0.36f, -0.020f, 0.020f);
                float k = 1f - Mathf.Exp(-12f * udt);
                swayOffset = Vector2.Lerp(swayOffset, new Vector2(swayX, swayY), k);
                prevCamForward = camTr.forward;
            }

            // 1. Held Antique Brass Mansion Key in lower-right foreground once collected.
            float targetKey = state.KeyCollected ? 1f : 0f;
            keyRaise01 = udt > 1e-4f ? Mathf.MoveTowards(keyRaise01, targetKey, udt * 2.6f) : targetKey;
            bool showKey = keyRaise01 > 0.01f;
            if (keyGo != null)
            {
                if (keyGo.activeSelf != showKey) keyGo.SetActive(showKey);
                if (showKey)
                {
                    float ease = 1f - (1f - keyRaise01) * (1f - keyRaise01);
                    float bobY = Mathf.Sin(walkBobPhase * 2f) * 0.014f * walkBobAmp;
                    float bobX = Mathf.Cos(walkBobPhase) * 0.010f * walkBobAmp;
                    float idleBreath = Mathf.Sin(pulseClock * 2.1f) * 0.0045f;
                    // Subtle resonant tremble & warm gleam as the held Key nears the unlocked Exit Rift,
                    // escalating into a tactile key-turning-in-lock animation during the 1.4 s Exit unlock channel!
                    float prox = Mathf.Clamp01(exitProximity01);
                    float unlock = Mathf.Clamp01(state.ExitUnlockProgress01);
                    float unlockEngage = Mathf.Clamp01(unlock * 5.0f);
                    float unlockTwist = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((unlock - 0.14f) / 0.82f));
                    float lockGrindX = unlock > 0.01f ? Mathf.Sin(pulseClock * 48f) * 0.0036f * unlockEngage : 0f;
                    float lockGrindY = unlock > 0.01f ? Mathf.Cos(pulseClock * 41f) * 0.0028f * unlockEngage : 0f;
                    float proxTrembleX = prox > 0.05f ? Mathf.Sin(pulseClock * 28f) * 0.0028f * prox : 0f;
                    float proxTrembleY = prox > 0.05f ? Mathf.Cos(pulseClock * 23f) * 0.0022f * prox : 0f;
                    var idleLp = new Vector3(
                        0.23f + bobX + swayOffset.x + proxTrembleX,
                        Mathf.Lerp(-0.42f, -0.142f, ease) + bobY + idleBreath + swayOffset.y + proxTrembleY,
                        0.405f);
                    var unlockLp = new Vector3(0.08f + lockGrindX, -0.095f + lockGrindY, 0.45f + unlockEngage * 0.04f);
                    var lp = Vector3.Lerp(idleLp, unlockLp, unlockEngage);
                    float glintRoll = Mathf.Sin(pulseClock * (1.8f + prox * 3.5f)) * (4.2f + prox * 3.2f) + swayOffset.x * 180f;
                    var idleRot = Quaternion.Euler(22f + swayOffset.y * 160f, -28f, 18f + glintRoll);
                    var unlockRot = Quaternion.Euler(8f, -4f, -108f * unlockTwist + Mathf.Sin(pulseClock * 36f) * 3.5f * unlockEngage);
                    keyGo.transform.localPosition = lp;
                    keyGo.transform.localRotation = Quaternion.Slerp(idleRot, unlockRot, unlockEngage);

                    // Neutral bronze-preserving tint so dark oxidized recesses & pale champagne specular bevels read vividly.
                    float excite = Mathf.Max(prox, unlockEngage);
                    float pulse = 0.94f + (0.06f + 0.09f * excite) * Mathf.Sin(pulseClock * (3.4f + excite * 6.0f));
                    var baseKeyTint = state.RevealTrail
                        ? new Color(0.84f, 0.72f, 0.50f, 1f)
                        : new Color(0.52f, 0.54f, 0.62f, 1f);
                    var warmExitTint = new Color(1.02f, 0.86f, 0.56f, 1f);
                    var keyTint = Color.Lerp(baseKeyTint, warmExitTint, excite);
                    keyTint.r *= pulse;
                    keyTint.g *= pulse;
                    keyTint.b *= pulse;
                    keyTint.a = Mathf.Clamp01(0.98f * ease);
                    ApplyColor(keyRenderer, keyTint);

                    if (keyRibbonTransform != null)
                    {
                        float swayZ = -18f + Mathf.Sin(walkBobPhase) * 9f * walkBobAmp + Mathf.Sin(pulseClock * 2.3f) * 4.5f
                            + swayOffset.x * 520f + unlockTwist * 34f;
                        float swayX = -16f + Mathf.Sin(walkBobPhase * 2f) * 5.5f * walkBobAmp + Mathf.Cos(pulseClock * 1.9f) * 3.2f
                            - swayOffset.y * 420f;
                        keyRibbonTransform.localRotation = Quaternion.Euler(swayX, Mathf.Sin(pulseClock * 1.6f) * 6f, swayZ);
                        var ribCol = state.RevealTrail
                            ? new Color(1.00f, 0.94f, 0.90f, 0.97f * ease)
                            : new Color(0.64f, 0.62f, 0.70f, 0.95f * ease);
                        ApplyColor(keyRibbonRenderer, ribCol);
                    }
                }
            }

            // 2. Tsukihime sleek half-rim glasses raise/lower swipe across camera lens when toggling Mystic Eyes.
            if (!hasEyesInit)
            {
                wasEyesOpen = state.RevealTrail;
                hasEyesInit = true;
            }
            else if (state.RevealTrail != wasEyesOpen)
            {
                wasEyesOpen = state.RevealTrail;
                glassesAnimOpeningEyes = state.RevealTrail;
                glassesAnimTimer = 0.36f;
            }

            if (glassesAnimTimer > 0f)
                glassesAnimTimer = Mathf.Max(0f, glassesAnimTimer - udt);

            bool showGlasses = glassesAnimTimer > 0.001f;
            if (glassesGo != null)
            {
                if (glassesGo.activeSelf != showGlasses) glassesGo.SetActive(showGlasses);
                if (showGlasses)
                {
                    float t = 1f - Mathf.Clamp01(glassesAnimTimer / 0.36f);
                    float smooth = t * t * (3f - 2f * t);
                    // Opening Eyes: frames slide down from eye level out of frame; Putting ON: slide up into place and dissolve cleanly.
                    float y = glassesAnimOpeningEyes
                        ? Mathf.Lerp(-0.008f, -0.26f, smooth)
                        : Mathf.Lerp(-0.26f, -0.006f, smooth);
                    float z = glassesAnimOpeningEyes
                        ? Mathf.Lerp(0.19f, 0.27f, smooth)
                        : Mathf.Lerp(0.27f, 0.18f, smooth);
                    float pitch = glassesAnimOpeningEyes
                        ? Mathf.Lerp(0f, 30f, smooth)
                        : Mathf.Lerp(30f, 0f, smooth);
                    float alpha = glassesAnimOpeningEyes
                        ? (1f - SmoothEdge(0.58f, 1.0f, t))
                        : (SmoothEdge(0f, 0.22f, t) * (1f - SmoothEdge(0.72f, 1.0f, t)));

                    glassesGo.transform.localPosition = new Vector3(0f, y, z);
                    glassesGo.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                    ApplyColor(glassesFrameRenderer, new Color(0.28f, 0.31f, 0.38f, alpha * 0.98f));
                    ApplyColor(glassesLensRenderer, new Color(0.76f, 0.90f, 1.00f, alpha * 0.52f));
                }
            }
        }

        public void Hide()
        {
            hasEyesInit = false;
            hasPrevCamForward = false;
            glassesAnimTimer = 0f;
            keyRaise01 = 0f;
            swayOffset = Vector2.zero;
            if (rootGo != null && rootGo.activeSelf)
                rootGo.SetActive(false);
        }

        public void Reset(bool destroyImmediate)
        {
            Hide();
            if (destroyImmediate)
            {
                ViewRuntimeUtils.DestroySafe(ref rootGo);
                keyGo = null;
                keyRenderer = null;
                keyRibbonTransform = null;
                keyRibbonRenderer = null;
                glassesGo = null;
                glassesFrameRenderer = null;
                glassesLensRenderer = null;
            }
        }

        void EnsureBuilt()
        {
            if (rootGo != null) return;
            EnsureSharedAssets();
            if (sharedKeyMesh == null || sharedKeyMat == null) return;

            rootGo = new GameObject("TohnoVoidFirstPersonViewmodel") { hideFlags = HideFlags.DontSave };

            keyRenderer = CreateMeshPart(rootGo.transform, "HeldMansionKey", sharedKeyMesh, sharedKeyMat, out var keyTr);
            keyGo = keyTr.gameObject;
            if (sharedKeyRibbonMesh != null && sharedKeyRibbonMat != null)
            {
                keyRibbonRenderer = CreateMeshPart(keyTr, "KeyCrimsonRibbon", sharedKeyRibbonMesh, sharedKeyRibbonMat, out keyRibbonTransform);
                keyRibbonTransform.localPosition = new Vector3(0f, -0.062f, 0f);
            }
            keyGo.SetActive(false);

            glassesGo = new GameObject("TohnoGlassesAnim") { hideFlags = HideFlags.DontSave };
            glassesGo.transform.SetParent(rootGo.transform, false);
            glassesFrameRenderer = CreateMeshPart(glassesGo.transform, "Frame", sharedGlassesFrameMesh, sharedGlassesFrameMat, out _);
            glassesLensRenderer = CreateMeshPart(glassesGo.transform, "Lenses", sharedGlassesLensMesh, sharedGlassesLensMat, out _);
            glassesGo.SetActive(false);
        }

        static MeshRenderer CreateMeshPart(Transform parent, string name, Mesh mesh, Material mat, out Transform tr)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            tr = go.transform;
            tr.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        void ApplyColor(MeshRenderer mr, Color col)
        {
            if (mr == null) return;
            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetColor(IdColor, col);
            mpb.SetColor(IdBaseColor, col);
            mr.SetPropertyBlock(mpb);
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
            if (sharedKeyMesh == null)
                sharedKeyMesh = BuildHeldKeyMesh();
            if (sharedKeyRibbonMesh == null)
                sharedKeyRibbonMesh = BuildHeldKeyRibbonMesh();
            if (sharedGlassesFrameMesh == null || sharedGlassesLensMesh == null)
                BuildGlassesMeshes();
            if (sharedGlassesLensTex == null)
                sharedGlassesLensTex = BuildGlassesLensTex();

            var unlit = ViewRuntimeUtils.ResolveShader(null, "Universal Render Pipeline/Particles/Unlit", "Sprites/Default");
            if (unlit == null) return;
            if (sharedKeyMat == null)
                sharedKeyMat = CreateOverlayMat(unlit, "TohnoVoidHeldKeyMat", queue: 3250, zWrite: true, cullBack: true, tex: null);
            if (sharedKeyRibbonMat == null)
                sharedKeyRibbonMat = CreateOverlayMat(unlit, "TohnoVoidKeyRibbonMat", queue: 3249, zWrite: true, cullBack: false, tex: null);
            if (sharedGlassesFrameMat == null)
                sharedGlassesFrameMat = CreateOverlayMat(unlit, "TohnoVoidGlassesFrameMat", queue: 3260, zWrite: true, cullBack: true, tex: null);
            if (sharedGlassesLensMat == null)
                sharedGlassesLensMat = CreateOverlayMat(unlit, "TohnoVoidGlassesLensMat", queue: 3258, zWrite: false, cullBack: false, tex: sharedGlassesLensTex);
        }

        static Material CreateOverlayMat(Shader shader, string name, int queue, bool zWrite, bool cullBack, Texture2D tex)
        {
            var m = new Material(shader) { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (tex != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            }
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", zWrite ? 1f : 0f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", (float)(cullBack ? CullMode.Back : CullMode.Off));
            m.renderQueue = queue;
            return m;
        }

        static Mesh BuildHeldKeyMesh() =>
            TohnoVoidPropsView.BuildVictorianKeyMesh("TohnoVoidHeldKeyMesh", scale: 1f, invertVertical: false);

        static Mesh BuildHeldKeyRibbonMesh()
        {
            // Delicate antique Tsukihime crimson silk knot + twin gracefully flowing swallowtail ribbon streamers.
            var verts = new List<Vector3>(160);
            var norms = new List<Vector3>(160);
            var cols = new List<Color>(160);
            var tris = new List<int>(240);

            var deepCrimson = new Color(0.32f, 0.045f, 0.075f, 1f);
            var silkCrimson = new Color(0.56f, 0.085f, 0.130f, 1f);
            var litCrimson  = new Color(0.76f, 0.145f, 0.185f, 1f);

            // Wrapped silk collar knot around lower finial neck.
            const int kSegs = 8;
            for (int i = 0; i < kSegs; i++)
            {
                float a0 = (i / (float)kSegs) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)kSegs) * Mathf.PI * 2f;
                float am = (a0 + a1) * 0.5f;
                var n = new Vector3(Mathf.Cos(am), 0f, Mathf.Sin(am));
                float r = 0.0052f;
                var c = Color.Lerp(deepCrimson, litCrimson, 0.5f + 0.5f * Vector3.Dot(n, new Vector3(-0.4f, 0.6f, -0.7f).normalized));
                int v = verts.Count;
                verts.Add(new Vector3(Mathf.Cos(a0) * r, -0.0032f, Mathf.Sin(a0) * r));
                verts.Add(new Vector3(Mathf.Cos(a0) * r,  0.0030f, Mathf.Sin(a0) * r));
                verts.Add(new Vector3(Mathf.Cos(a1) * r,  0.0030f, Mathf.Sin(a1) * r));
                verts.Add(new Vector3(Mathf.Cos(a1) * r, -0.0032f, Mathf.Sin(a1) * r));
                norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);
                cols.Add(c); cols.Add(c); cols.Add(c); cols.Add(c);
                tris.Add(v); tris.Add(v + 1); tris.Add(v + 2);
                tris.Add(v); tris.Add(v + 2); tris.Add(v + 3);
            }

            void AddTail(float length, float xDir, float zBias, float phase, float startW, float endW)
            {
                const int segs = 7;
                int baseV = verts.Count;
                for (int i = 0; i <= segs; i++)
                {
                    float t = i / (float)segs;
                    float y = -0.002f - t * length;
                    float x = xDir * (0.0035f + 0.015f * t + 0.0055f * Mathf.Sin(t * 4.4f + phase));
                    float z = zBias + 0.0045f * Mathf.Cos(t * 3.8f + phase);
                    float hw = Mathf.Lerp(startW, endW, Mathf.Pow(t, 0.75f)) * 0.5f;
                    float twist = 0.35f * Mathf.Sin(t * 3.1f + phase) * xDir;
                    var side = new Vector3(Mathf.Cos(twist), 0f, Mathf.Sin(twist));
                    var n = new Vector3(-Mathf.Sin(twist), 0.18f, -Mathf.Cos(twist)).normalized;
                    float waveLit = 0.5f + 0.5f * Mathf.Sin(t * 5.2f + phase);
                    var cCenter = Color.Lerp(deepCrimson, litCrimson, Mathf.Clamp01(0.28f + 0.62f * waveLit));
                    var cEdge = Color.Lerp(silkCrimson, litCrimson, 0.45f) * 0.92f;
                    cEdge.a = 1f;

                    var p = new Vector3(x, y, z);
                    verts.Add(p - side * hw);
                    verts.Add(p + side * hw);
                    norms.Add(n); norms.Add(n);
                    cols.Add(cEdge); cols.Add(cCenter);
                    if (i < segs)
                    {
                        int r0 = baseV + i * 2;
                        int r1 = r0 + 2;
                        tris.Add(r0); tris.Add(r1); tris.Add(r1 + 1);
                        tris.Add(r0); tris.Add(r1 + 1); tris.Add(r0 + 1);
                    }
                }
                // Crisp swallowtail V-notched silk tips.
                int last = baseV + segs * 2;
                var pL = verts[last];
                var pR = verts[last + 1];
                var pM = (pL + pR) * 0.5f + new Vector3(0f, 0.0048f, 0f);
                var tipL = pL + new Vector3(xDir * 0.0012f, -0.0068f, 0f);
                var tipR = pR + new Vector3(xDir * 0.0012f, -0.0068f, 0f);
                int tv = verts.Count;
                verts.Add(pL); verts.Add(pM); verts.Add(tipL);
                verts.Add(pM); verts.Add(pR); verts.Add(tipR);
                for (int k = 0; k < 6; k++)
                {
                    norms.Add(Vector3.back);
                    cols.Add(k == 2 || k == 5 ? deepCrimson : silkCrimson);
                }
                tris.Add(tv); tris.Add(tv + 2); tris.Add(tv + 1);
                tris.Add(tv + 3); tris.Add(tv + 5); tris.Add(tv + 4);
            }

            AddTail(length: 0.056f, xDir: -1f, zBias: -0.0015f, phase: 0.3f, startW: 0.0040f, endW: 0.0094f);
            AddTail(length: 0.041f, xDir:  1f, zBias:  0.0022f, phase: 2.1f, startW: 0.0036f, endW: 0.0078f);

            var m = new Mesh { name = "TohnoVoidKeyRibbonMesh", hideFlags = HideFlags.HideAndDontSave };
            m.SetVertices(verts);
            m.SetNormals(norms);
            m.SetColors(cols);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        static void BuildGlassesMeshes()
        {
            // Sleek Tsukihime half-rim silver-charcoal spectacles: rounded almond-rectangular contour,
            // razor-slim 0.0026 m upper rim + delicate lower wire, arched bridge, tiny nose pads, sweeping temple arms.
            var fv = new List<Vector3>(512);
            var fn = new List<Vector3>(512);
            var fc = new List<Color>(512);
            var ft = new List<int>(768);
            var lv = new List<Vector3>(64);
            var ln = new List<Vector3>(64);
            var lu = new List<Vector2>(64);
            var lc = new List<Color>(64);
            var lt = new List<int>(128);

            const float eyeX = 0.059f;
            const float rx = 0.0465f;
            const float ry = 0.0195f;
            const int segs = 18;
            var ring = new Vector3[segs];

            for (int side = -1; side <= 1; side += 2)
            {
                float cx = side * eyeX;
                for (int s = 0; s < segs; s++)
                {
                    float theta = (s / (float)segs) * Mathf.PI * 2f;
                    ring[s] = EvalAlmondLensPoint(side, eyeX, theta, rx, ry);
                }

                // Multi-segment contoured rim: crisp sleek upper brow bar + ultra-fine lower half-rim wire.
                for (int s = 0; s < segs; s++)
                {
                    var p0 = ring[s];
                    var p1 = ring[(s + 1) % segs];
                    float vMid = (p0.y + p1.y) * 0.5f / ry;
                    bool isUpperHalfRim = vMid > -0.22f;
                    float rThick = isUpperHalfRim ? 0.00130f : 0.00056f;
                    float rDepth = isUpperHalfRim ? 0.00210f : 0.00095f;
                    // Subtle sleek brow accent along the top outer rim.
                    if (vMid > 0.45f) rThick *= 1.18f;
                    AddFrameSegment(fv, fn, fc, ft, p0, p1, rThick, rDepth, silverWire: !isUpperHalfRim);
                }

                // Outer temple hinge lug + slender sweeping temple arm.
                var outerAnchor = EvalAlmondLensPoint(side, eyeX, side > 0 ? 0.24f : Mathf.PI - 0.24f, rx, ry);
                var lugEnd = outerAnchor + new Vector3(side * 0.0055f, 0.0005f, -0.003f);
                var armMid = lugEnd + new Vector3(side * 0.0045f, -0.001f, -0.058f);
                var armTip = armMid + new Vector3(side * 0.0015f, -0.012f, -0.046f);
                AddFrameSegment(fv, fn, fc, ft, outerAnchor, lugEnd, 0.0016f, 0.0020f, silverWire: false);
                AddFrameSegment(fv, fn, fc, ft, lugEnd, armMid, 0.00125f, 0.00155f, silverWire: false);
                AddFrameSegment(fv, fn, fc, ft, armMid, armTip, 0.00110f, 0.00135f, silverWire: false);

                // Tiny silver nose-pad arm + delicate pearl pad tucked below inner bridge.
                var padRoot = new Vector3(side * 0.0135f, 0.0048f, -0.001f);
                var padPos  = new Vector3(side * 0.0102f, -0.0035f, -0.0065f);
                AddFrameSegment(fv, fn, fc, ft, padRoot, padPos, 0.00055f, 0.00065f, silverWire: true);
                AddFrameSegment(fv, fn, fc, ft, padPos + new Vector3(0f, -0.0032f, 0f), padPos + new Vector3(0f, 0.0032f, 0f), 0.0015f, 0.0009f, silverWire: true);

                // Contoured almond-shaped crystal lens fan matching inner rim perimeter.
                int centerIdx = lv.Count;
                lv.Add(new Vector3(cx, 0f, -0.0005f));
                ln.Add(Vector3.back);
                lu.Add(new Vector2(0.5f, 0.5f));
                lc.Add(Color.white);
                for (int s = 0; s < segs; s++)
                {
                    var p = Vector3.Lerp(new Vector3(cx, 0f, -0.0005f), ring[s], 0.96f);
                    lv.Add(p);
                    ln.Add(Vector3.back);
                    lu.Add(new Vector2(
                        Mathf.Clamp01(0.5f + (p.x - cx) / (2f * rx)),
                        Mathf.Clamp01(0.5f + p.y / (2f * ry))));
                    lc.Add(Color.white);
                }
                for (int s = 0; s < segs; s++)
                {
                    int i0 = centerIdx + 1 + s;
                    int i1 = centerIdx + 1 + ((s + 1) % segs);
                    lt.Add(centerIdx); lt.Add(i1); lt.Add(i0);
                }
            }

            // Graceful 6-segment thin arched nose bridge connecting inner nasal rims.
            const int bridgeSegs = 6;
            const float bridgeHalfW = 0.0145f;
            var prevB = new Vector3(-bridgeHalfW, 0.0055f, -0.0015f);
            for (int i = 1; i <= bridgeSegs; i++)
            {
                float t = i / (float)bridgeSegs;
                float x = Mathf.Lerp(-bridgeHalfW, bridgeHalfW, t);
                float arch = Mathf.Sin(t * Mathf.PI);
                var nextB = new Vector3(x, 0.0055f + 0.0056f * arch, -0.0015f + 0.0032f * arch);
                AddFrameSegment(fv, fn, fc, ft, prevB, nextB, 0.00118f, 0.00165f, silverWire: false);
                prevB = nextB;
            }

            sharedGlassesFrameMesh = new Mesh { name = "TohnoVoidGlassesFrameMesh", hideFlags = HideFlags.HideAndDontSave };
            sharedGlassesFrameMesh.SetVertices(fv);
            sharedGlassesFrameMesh.SetNormals(fn);
            sharedGlassesFrameMesh.SetColors(fc);
            sharedGlassesFrameMesh.SetTriangles(ft, 0);
            sharedGlassesFrameMesh.RecalculateBounds();

            sharedGlassesLensMesh = new Mesh { name = "TohnoVoidGlassesLensMesh", hideFlags = HideFlags.HideAndDontSave };
            sharedGlassesLensMesh.SetVertices(lv);
            sharedGlassesLensMesh.SetNormals(ln);
            sharedGlassesLensMesh.SetUVs(0, lu);
            sharedGlassesLensMesh.SetColors(lc);
            sharedGlassesLensMesh.SetTriangles(lt, 0);
            sharedGlassesLensMesh.RecalculateBounds();
        }

        static Vector3 EvalAlmondLensPoint(int side, float eyeX, float theta, float rx, float ry)
        {
            float c = Mathf.Cos(theta), s = Mathf.Sin(theta);
            float uOut = c * side; // +1 outer temple, -1 inner nose bridge
            float u = Mathf.Sign(uOut) * Mathf.Pow(Mathf.Abs(uOut), 0.56f);
            float v = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 0.62f);
            // Subtle Tsukihime almond shaping: slight outer brow lift & gentle inner lower nasal taper.
            v += 0.10f * u * (0.35f + 0.65f * Mathf.Max(0f, v));
            if (u < 0f && v < 0f)
            {
                float tuck = (-u) * (-v);
                u += 0.10f * tuck;
                v += 0.09f * tuck;
            }
            if (v > 0f) v *= 0.92f;
            float x = side * (eyeX + u * rx);
            float y = v * ry;
            float z = -0.0035f * u * u;
            return new Vector3(x, y, z);
        }

        static void AddFrameSegment(
            List<Vector3> verts, List<Vector3> norms, List<Color> cols, List<int> tris,
            Vector3 a, Vector3 b, float rThick, float rDepth, bool silverWire)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 1e-5f) return;
            var t = d / len;
            // Extend slightly past endpoints so adjacent segments miter smoothly without pinholes.
            a -= t * (rThick * 0.45f);
            b += t * (rThick * 0.45f);
            var upRef = Mathf.Abs(Vector3.Dot(t, Vector3.forward)) > 0.92f ? Vector3.up : Vector3.forward;
            var right = Vector3.Cross(upRef, t).normalized;
            var fwd = Vector3.Cross(t, right).normalized;

            var lDir = new Vector3(-0.35f, 0.72f, -0.60f).normalized;
            var darkMetal = silverWire ? new Color(0.46f, 0.52f, 0.62f, 1f) : new Color(0.14f, 0.17f, 0.23f, 1f);
            var brightMetal = silverWire ? new Color(0.92f, 0.96f, 1.00f, 1f) : new Color(0.76f, 0.83f, 0.94f, 1f);

            var offs = new[]
            {
                 right * rThick + fwd * rDepth,
                -right * rThick + fwd * rDepth,
                -right * rThick - fwd * rDepth,
                 right * rThick - fwd * rDepth,
            };
            var faceN = new[] { fwd, -right, -fwd, right };
            for (int f = 0; f < 4; f++)
            {
                int i0 = f;
                int i1 = (f + 1) & 3;
                var n = faceN[f];
                float lit = Mathf.Pow(Mathf.Clamp01(0.5f + 0.5f * Vector3.Dot(n, lDir)), 1.35f);
                var c = Color.Lerp(darkMetal, brightMetal, lit);
                int v = verts.Count;
                verts.Add(a + offs[i0]);
                verts.Add(b + offs[i0]);
                verts.Add(b + offs[i1]);
                verts.Add(a + offs[i1]);
                norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);
                cols.Add(c); cols.Add(c); cols.Add(c); cols.Add(c);
                tris.Add(v); tris.Add(v + 2); tris.Add(v + 1);
                tris.Add(v); tris.Add(v + 3); tris.Add(v + 2);
            }
        }

        static Texture2D BuildGlassesLensTex()
        {
            // 64x64 procedural diagonal anime crystal lens sheen: transparent center + twin crisp white-cyan specular bands.
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
            {
                name = "TohnoVoidGlassesLensTex",
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            {
                float v = (y + 0.5f) / s;
                for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s;
                    // Diagonal reflection coordinate running ~36 deg across the lens.
                    float diag = (u - 0.5f) * 0.80f - (v - 0.5f) * 0.60f;
                    float mainBand = Mathf.Exp(-Mathf.Pow((diag + 0.14f) / 0.085f, 2f)) * 0.62f;
                    float crispLine = Mathf.Exp(-Mathf.Pow((diag - 0.04f) / 0.026f, 2f)) * 0.82f;
                    // Subtle upper-edge glass Fresnel polish while keeping center ultra-transparent.
                    float edgeDist = Mathf.Max(Mathf.Abs(u - 0.5f) * 2f, Mathf.Abs(v - 0.5f) * 2f);
                    float edgeRim = SmoothEdge(0.76f, 1.0f, edgeDist) * 0.24f;
                    float sheen = Mathf.Clamp01(mainBand + crispLine);
                    float alpha = Mathf.Clamp01(0.055f + sheen * 0.72f + edgeRim);
                    var col = Color.Lerp(new Color(0.68f, 0.86f, 1.00f, alpha), new Color(0.96f, 0.99f, 1.00f, alpha), sheen);
                    px[y * s + x] = col;
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        static float SmoothEdge(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(1e-5f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        public static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref sharedKeyMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedKeyRibbonMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedGlassesFrameMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedGlassesLensMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedGlassesLensTex);
            ViewRuntimeUtils.DestroySafe(ref sharedKeyMat);
            ViewRuntimeUtils.DestroySafe(ref sharedKeyRibbonMat);
            ViewRuntimeUtils.DestroySafe(ref sharedGlassesFrameMat);
            ViewRuntimeUtils.DestroySafe(ref sharedGlassesLensMat);
        }
    }
}
