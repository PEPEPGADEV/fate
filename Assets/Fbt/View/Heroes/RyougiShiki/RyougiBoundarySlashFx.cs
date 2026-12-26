using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Stark-white Final Boundary sky-scale VFX for <see cref="RyougiBoundaryArenaView"/>:
    /// luminous white threshold mist cradling Void Shiki above the horizon, one minimal silver-ink boundary ring,
    /// stark ink/crimson katana aura &amp; fate threads, and a sumi-ink / crimson / pure-white calligraphic cleave
    /// synced 1-to-1 with her upper-right-to-lower-left katana swing.
    /// </summary>
    internal sealed class RyougiBoundarySlashFx
    {
        const int ThreadCount = 6;
        const int ThreadSegs = 14;
        const int MistLayerCount = 3;
        const int SlashSegs = 44;

        static readonly int IdMainTex = Shader.PropertyToID("_MainTex");
        static readonly int IdNoiseTex = Shader.PropertyToID("_NoiseTex");
        static readonly int IdColorCore = Shader.PropertyToID("_ColorCore");
        static readonly int IdColorMid = Shader.PropertyToID("_ColorMid");
        static readonly int IdColorEdge = Shader.PropertyToID("_ColorEdge");
        static readonly int IdParams = Shader.PropertyToID("_Params");

        // Stark "Final Boundary / End of Life" palette: blinding white, deep sumi-ink black, cool silver-ash, arterial crimson, icy Mystic Eye cyan
        static readonly Color HdrPureWhite = new Color(2.45f, 2.50f, 2.60f, 1f);
        static readonly Color HdrSumiInk = new Color(0.045f, 0.052f, 0.072f, 1f);
        static readonly Color HdrSilverAsh = new Color(0.56f, 0.61f, 0.70f, 1f);
        static readonly Color HdrCrimson = new Color(1.65f, 0.10f, 0.15f, 1f);
        static readonly Color HdrMysticCyan = new Color(0.10f, 0.88f, 1.35f, 1f);
        static readonly Color HdrMysticEdge = new Color(0.02f, 0.24f, 0.58f, 1f);

        static readonly Color MistAshEdge = new Color(0.78f, 0.82f, 0.88f, 1f);
        static readonly Color MistSilverMid = new Color(0.91f, 0.93f, 0.96f, 1f);
        static readonly Color MistPureWhite = new Color(1.00f, 1.00f, 1.00f, 1f);

        readonly GameObject rootGo;
        Material baseMat;
        readonly MaterialPropertyBlock mpb = new MaterialPropertyBlock();

        // Luminous white threshold mist curtains cradling Void Shiki's lower kimono beyond the mirror rim
        readonly MeshRenderer[] mistRenderers = new MeshRenderer[MistLayerCount];
        readonly Mesh[] mistMeshes = new Mesh[MistLayerCount];

        // Katana blade charge sheath (anchored live to attach_sword_base -> attach_sword_end)
        readonly MeshRenderer bladeSheathRenderer;
        Mesh bladeSheathMesh;
        readonly Vector3[] bladeVerts = new Vector3[20];
        readonly Vector2[] bladeUvs = new Vector2[20];
        readonly Color[] bladeCols = new Color[20];

        // Delicate fate/death threads drawn gently into Void Shiki's raised blade
        readonly MeshRenderer threadsRenderer;
        Mesh threadsMesh;
        readonly Vector3[] threadVerts = new Vector3[ThreadCount * (ThreadSegs + 1) * 2];
        readonly Vector2[] threadUvs = new Vector2[ThreadCount * (ThreadSegs + 1) * 2];
        readonly Color[] threadCols = new Color[ThreadCount * (ThreadSegs + 1) * 2];
        readonly Vector3[] threadAnchors = new Vector3[ThreadCount];

        // 3 layered stark calligraphic katana slash crescents (sumi-ink wake, arterial crimson body, pure white spine)
        readonly MeshRenderer[] slashRenderers = new MeshRenderer[3];
        readonly Mesh[] slashMeshes = new Mesh[3];

        // Live Chokushi no Magan (Mystic Eyes of Death Perception) iris gleam & horizontal razor glint quads (left_eye & right_eye)
        readonly MeshRenderer eyeGleamRenderer;
        Mesh eyeGleamMesh;
        readonly Vector3[] eyeVerts = new Vector3[8];
        readonly Vector2[] eyeUvs = new Vector2[8];
        readonly Color[] eyeCols = new Color[8];

        public RyougiBoundarySlashFx(Transform parent)
        {
            rootGo = new GameObject("RyougiBoundarySlashFx") { hideFlags = HideFlags.DontSave };
            rootGo.transform.SetParent(parent, false);

            var sh = ViewRuntimeUtils.ResolveShader("Vfx/RyougiShiki/RyougiBoundarySlash", "Fbt/RyougiBoundarySlash");
            baseMat = sh != null
                ? new Material(sh) { name = "RyougiBoundarySlashMat", hideFlags = HideFlags.HideAndDontSave }
                : null;
            if (baseMat != null)
            {
                var brushTex = HudAssets.LoadTexture("Vfx/Valencina/Fx_T_Shape_Slash_05_hw_Blur")
                    ?? HudAssets.LoadTexture("Vfx/Valencina/FX_T_Noise_Sheephorn_Pattern1");
                var noiseTex = HudAssets.LoadTexture("Vfx/Valencina/fx_t_noise_21_hw")
                    ?? HudAssets.LoadTexture("Vfx/Valencina/fx_t_noise_08");
                if (brushTex != null) baseMat.SetTexture(IdMainTex, brushTex);
                if (noiseTex != null) baseMat.SetTexture(IdNoiseTex, noiseTex);
            }

            // 1. Luminous White Threshold Mist Curtains cradling Void Shiki's monumental bust above the northern mirror rim
            float[] mistZ = { 25.5f, 34.5f, 45.5f };
            float[] mistSpanX = { 50f, 62f, 76f };
            float[] mistBottomY = { -13.5f, -15.5f, -17.5f };
            float[] mistHeight = { 10.0f, 12.0f, 14.5f };
            for (int i = 0; i < MistLayerCount; i++)
            {
                mistMeshes[i] = BuildCurvedCurtainMesh($"BoundaryThresholdMist_{i}", mistZ[i], mistSpanX[i], mistBottomY[i], mistHeight[i], 28);
                mistRenderers[i] = CreateLayer($"ThresholdMist_{i}", mistMeshes[i], (int)RenderQueue.Transparent + 6 + i);
            }

            // 2. Dynamic Katana Charge Sheath
            bladeSheathMesh = new Mesh { name = "BoundaryBladeSheath", hideFlags = HideFlags.HideAndDontSave };
            bladeSheathMesh.MarkDynamic();
            InitQuadStripIndices(bladeSheathMesh, 1, 9, bladeVerts, bladeUvs, bladeCols);
            bladeSheathRenderer = CreateLayer("BladeChargeSheath", bladeSheathMesh, (int)RenderQueue.Transparent + 26);

            // 4. Delicate Silk-Fine Golden Karma Threads
            threadsMesh = new Mesh { name = "BoundaryKarmaThreads", hideFlags = HideFlags.HideAndDontSave };
            threadsMesh.MarkDynamic();
            InitQuadStripIndices(threadsMesh, ThreadCount, ThreadSegs, threadVerts, threadUvs, threadCols);
            threadsRenderer = CreateLayer("KarmaThreads", threadsMesh, (int)RenderQueue.Transparent + 27);
            for (int i = 0; i < ThreadCount; i++)
            {
                float a = (i / (float)ThreadCount) * Mathf.PI * 2f + 0.45f;
                float rX = 14f + (i % 3) * 5.0f;
                float rY = 7.5f + ((i + 1) % 3) * 3.5f;
                threadAnchors[i] = new Vector3(Mathf.Cos(a) * rX, -0.2f + Mathf.Sin(a) * rY, 46.0f + (i % 2) * 4.0f);
            }

            // 4. Colossal Stark Calligraphic Katana Crescent (upper-right -> lower-left cleave synced to noble_mot 18.635..18.78 s)
            slashMeshes[0] = BuildColossalSlashArcMesh("BoundarySlashWake", widthScale: 4.4f, radiusOffset: 0.42f, zShift: 0.35f);
            slashMeshes[1] = BuildColossalSlashArcMesh("BoundarySlashBody", widthScale: 2.55f, radiusOffset: 0.0f, zShift: 0.0f);
            slashMeshes[2] = BuildColossalSlashArcMesh("BoundarySlashCore", widthScale: 0.92f, radiusOffset: -0.20f, zShift: -0.28f);
            for (int i = 0; i < 3; i++)
                slashRenderers[i] = CreateLayer($"ColossalSlash_{i}", slashMeshes[i], (int)RenderQueue.Transparent + 36 + i);

            // 5. Live Mystic Eye Gleam & Anamorphic Glint (2 quads anchored to Void Shiki's left_eye and right_eye bones)
            eyeGleamMesh = new Mesh { name = "BoundaryMysticEyeGleam", hideFlags = HideFlags.HideAndDontSave };
            eyeGleamMesh.MarkDynamic();
            eyeUvs[0] = new Vector2(0f, 0f); eyeUvs[1] = new Vector2(1f, 0f); eyeUvs[2] = new Vector2(1f, 1f); eyeUvs[3] = new Vector2(0f, 1f);
            eyeUvs[4] = new Vector2(0f, 0f); eyeUvs[5] = new Vector2(1f, 0f); eyeUvs[6] = new Vector2(1f, 1f); eyeUvs[7] = new Vector2(0f, 1f);
            eyeGleamMesh.vertices = eyeVerts;
            eyeGleamMesh.uv = eyeUvs;
            eyeGleamMesh.colors = eyeCols;
            eyeGleamMesh.triangles = new int[] { 0, 2, 1, 0, 3, 2, 4, 6, 5, 4, 7, 6 };
            eyeGleamRenderer = CreateLayer("MysticEyeGleam", eyeGleamMesh, (int)RenderQueue.Transparent + 42);
        }

        public void SetVisible(bool visible)
        {
            if (rootGo != null && rootGo.activeSelf != visible)
                rootGo.SetActive(visible);
        }

        static float Smooth01(float edge0, float edge1, float x) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge0, edge1, x));

        public void Update(
            float animTime,
            float charge01,
            float strike01,
            float return01,
            float realmAlpha,
            Vector3 bladeBaseLocal,
            Vector3 bladeEndLocal,
            bool hasBlade,
            Vector3 leftEyeLocal,
            Vector3 rightEyeLocal,
            float eyeGleam01,
            float eyeFlareStretch01,
            bool hasEyes,
            Vector3 camLocalPos)
        {
            if (rootGo == null || baseMat == null) return;
            float fadeOut = 1f - Smooth01(0f, 1f, return01);
            float alpha = Mathf.Clamp01(realmAlpha) * fadeOut;

            // 1. Luminous White Threshold Mist Curtains cradling Void Shiki's lower kimono
            for (int i = 0; i < MistLayerCount; i++)
            {
                var r = mistRenderers[i];
                if (r == null) continue;
                r.enabled = alpha > 0.01f;
                if (!r.enabled) continue;
                float layerInt = (i == 0 ? 0.56f : (i == 1 ? 0.48f : 0.40f)) * alpha * (1f + 0.35f * return01);
                mpb.Clear();
                mpb.SetColor(IdColorEdge, MistAshEdge);
                mpb.SetColor(IdColorMid, MistSilverMid);
                mpb.SetColor(IdColorCore, MistPureWhite);
                mpb.SetVector(IdParams, new Vector4(animTime * (i == 1 ? -0.45f : 0.60f) + i * 2.1f, 0f, layerInt, 1f));
                r.SetPropertyBlock(mpb);
            }

            // 2. Live Katana Blade Charge Sheath (activates in Act III as Void Shiki draws & raises her blade!)
            float bladeCharge = hasBlade
                ? Smooth01(0.56f, 0.92f, charge01) * (1f - Smooth01(0.10f, 0.34f, strike01)) * alpha
                : 0f;
            if (bladeSheathRenderer != null)
            {
                bladeSheathRenderer.enabled = bladeCharge > 0.015f;
                if (bladeSheathRenderer.enabled)
                {
                    RebuildBladeSheath(bladeBaseLocal, bladeEndLocal, camLocalPos, bladeCharge, animTime);
                    mpb.Clear();
                    mpb.SetColor(IdColorCore, HdrPureWhite);
                    mpb.SetColor(IdColorMid, Color.Lerp(HdrSumiInk * 1.4f, HdrCrimson, Smooth01(0.55f, 1.0f, charge01) * 0.72f));
                    mpb.SetColor(IdColorEdge, HdrSumiInk);
                    mpb.SetVector(IdParams, new Vector4(animTime * 0.95f, 0f, bladeCharge * 1.15f, 2f));
                    bladeSheathRenderer.SetPropertyBlock(mpb);
                }
            }

            // 4. Delicate Fate / Death Threads quietly drawn into Void Shiki's raised blade in Act III
            float threadVis = hasBlade
                ? Smooth01(0.60f, 0.92f, charge01) * (1f - Smooth01(0.0f, 0.04f, strike01)) * alpha
                : 0f;
            if (threadsRenderer != null)
            {
                threadsRenderer.enabled = threadVis > 0.015f;
                if (threadsRenderer.enabled)
                {
                    Vector3 bladeMid = Vector3.Lerp(bladeBaseLocal, bladeEndLocal, 0.65f);
                    RebuildConvergingThreads(bladeMid, camLocalPos, animTime, charge01, threadVis);
                    mpb.Clear();
                    mpb.SetColor(IdColorCore, Color.Lerp(HdrSumiInk, HdrCrimson, 0.55f));
                    mpb.SetColor(IdColorMid, HdrSumiInk);
                    mpb.SetColor(IdColorEdge, HdrSilverAsh);
                    mpb.SetVector(IdParams, new Vector4(animTime * 1.0f, 0f, threadVis * 0.65f, 2f));
                    threadsRenderer.SetPropertyBlock(mpb);
                }
            }

            // 5. Colossal Stark Calligraphic Katana Cleave (synced 1-to-1 to noble_mot 18.635..18.78 s -> strike01 0.00..0.44!)
            float slashProg = strike01 > 0.0005f ? Mathf.Clamp01(strike01 / 0.44f) : -1f;
            bool showSlash = slashProg >= 0f && slashProg < 0.995f && alpha > 0.01f;
            for (int i = 0; i < 3; i++)
            {
                var r = slashRenderers[i];
                if (r == null) continue;
                r.enabled = showSlash;
                if (!showSlash) continue;

                float layerProg = Mathf.Clamp01(slashProg * (i == 2 ? 1.12f : (i == 1 ? 1.00f : 0.92f)));
                mpb.Clear();
                if (i == 0)
                {
                    // Wide sumi-ink black calligraphy brush wake slashing across the pure white expanse!
                    mpb.SetColor(IdColorCore, HdrSumiInk);
                    mpb.SetColor(IdColorMid, HdrSumiInk * 1.25f);
                    mpb.SetColor(IdColorEdge, HdrSilverAsh * 0.65f);
                }
                else if (i == 1)
                {
                    // Arterial crimson Line-of-Death ribbon slicing cleanly inside the black ink wake!
                    mpb.SetColor(IdColorCore, HdrPureWhite * 0.95f);
                    mpb.SetColor(IdColorMid, HdrCrimson * 1.05f);
                    mpb.SetColor(IdColorEdge, HdrSumiInk);
                }
                else
                {
                    // Blinding incandescent pure-white razor spine right down the heart of the cut!
                    mpb.SetColor(IdColorCore, HdrPureWhite * 1.20f);
                    mpb.SetColor(IdColorMid, HdrPureWhite * 0.92f);
                    mpb.SetColor(IdColorEdge, HdrCrimson * 0.70f);
                }
                mpb.SetVector(IdParams, new Vector4(animTime, layerProg, alpha * (i == 0 ? 0.90f : (i == 2 ? 1.25f : 1.05f)), 0f));
                r.SetPropertyBlock(mpb);
            }

            // 6. Live Chokushi no Magan (Mystic Eyes) Iris Gleam & Razor Glint anchored directly to left_eye & right_eye!
            float eyeVis = hasEyes ? Mathf.Clamp01(eyeGleam01) * alpha : 0f;
            if (eyeGleamRenderer != null)
            {
                eyeGleamRenderer.enabled = eyeVis > 0.015f;
                if (eyeGleamRenderer.enabled)
                {
                    RebuildEyeGleamQuads(leftEyeLocal, rightEyeLocal, camLocalPos, eyeVis, eyeFlareStretch01);
                    mpb.Clear();
                    mpb.SetColor(IdColorCore, HdrPureWhite * 0.98f);
                    mpb.SetColor(IdColorMid, HdrMysticCyan * 1.10f);
                    mpb.SetColor(IdColorEdge, HdrMysticEdge * 1.15f);
                    mpb.SetVector(IdParams, new Vector4(animTime, Mathf.Clamp01(eyeFlareStretch01), eyeVis * 1.25f, 3f));
                    eyeGleamRenderer.SetPropertyBlock(mpb);
                }
            }
        }

        void RebuildEyeGleamQuads(Vector3 leftEyeLocal, Vector3 rightEyeLocal, Vector3 camLocalPos, float vis, float stretch01)
        {
            float halfW = Mathf.Lerp(0.85f, 3.30f, stretch01);
            float halfH = Mathf.Lerp(0.42f, 0.56f, stretch01);
            Color c = new Color(1f, 1f, 1f, vis);

            for (int e = 0; e < 2; e++)
            {
                Vector3 pos = e == 0 ? leftEyeLocal : rightEyeLocal;
                Vector3 toCam = (camLocalPos - pos).normalized;
                // Offset gently toward camera so the jewel-like iris gleam sits right on the cornea without fogging the bridge
                Vector3 center = pos + toCam * 0.65f;
                Vector3 right = Vector3.Cross(Vector3.up, toCam);
                if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
                else right.Normalize();
                Vector3 up = Vector3.Cross(toCam, right);

                int v = e * 4;
                eyeVerts[v]     = center - right * halfW - up * halfH;
                eyeVerts[v + 1] = center + right * halfW - up * halfH;
                eyeVerts[v + 2] = center + right * halfW + up * halfH;
                eyeVerts[v + 3] = center - right * halfW + up * halfH;
                eyeCols[v] = eyeCols[v + 1] = eyeCols[v + 2] = eyeCols[v + 3] = c;
            }

            eyeGleamMesh.vertices = eyeVerts;
            eyeGleamMesh.colors = eyeCols;
            eyeGleamMesh.RecalculateBounds();
        }

        void RebuildBladeSheath(Vector3 baseLocal, Vector3 endLocal, Vector3 camLocalPos, float charge, float t)
        {
            Vector3 dir = endLocal - baseLocal;
            float len = dir.magnitude;
            if (len < 0.05f) return;
            dir /= len;

            Vector3 pStart = baseLocal - dir * (len * 0.04f);
            Vector3 pEnd = endLocal + dir * (len * 0.20f);
            Vector3 mid = (pStart + pEnd) * 0.5f;
            Vector3 toCam = (camLocalPos - mid).normalized;
            Vector3 side = Vector3.Cross(dir, toCam);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
            else side.Normalize();

            float baseWidth = Mathf.Lerp(0.36f, 0.92f, charge) * (0.92f + 0.08f * Mathf.Sin(t * 9f));
            for (int s = 0; s <= 9; s++)
            {
                float u = s / 9f;
                Vector3 c = Vector3.Lerp(pStart, pEnd, u);
                float profile = Mathf.Max(0f, Mathf.Sin(u * Mathf.PI)) * Mathf.Lerp(0.75f, 1.25f, u);
                float w = baseWidth * Mathf.Max(0.08f, profile);
                bladeVerts[s * 2] = c - side * w;
                bladeVerts[s * 2 + 1] = c + side * w;
                bladeUvs[s * 2] = new Vector2(u, 0f);
                bladeUvs[s * 2 + 1] = new Vector2(u, 1f);
                Color col = Color.white;
                col.a = Mathf.Max(0f, Mathf.Sin(u * Mathf.PI));
                bladeCols[s * 2] = col;
                bladeCols[s * 2 + 1] = col;
            }
            bladeSheathMesh.vertices = bladeVerts;
            bladeSheathMesh.uv = bladeUvs;
            bladeSheathMesh.colors = bladeCols;
            bladeSheathMesh.RecalculateBounds();
        }

        void RebuildConvergingThreads(Vector3 targetLocal, Vector3 camLocalPos, float t, float charge01, float vis)
        {
            int vIdx = 0;
            for (int i = 0; i < ThreadCount; i++)
            {
                Vector3 p0 = threadAnchors[i];
                float orbit = t * (0.18f + (i % 3) * 0.05f) + i * 1.15f;
                p0 += new Vector3(Mathf.Cos(orbit) * 1.8f, Mathf.Sin(orbit * 1.2f) * 1.3f, 0f);

                Vector3 chord = targetLocal - p0;
                Vector3 ctrl = (p0 + targetLocal) * 0.5f
                    + new Vector3(Mathf.Sin(i * 2.1f + t * 0.5f) * 3.8f, 3.0f + Mathf.Cos(i * 1.7f) * 2.0f, -2.8f);

                Color tint = (i & 1) == 0
                    ? new Color(0.85f, 0.16f, 0.20f, vis * 0.80f)
                    : new Color(0.22f, 0.25f, 0.32f, vis * 0.72f);

                for (int s = 0; s <= ThreadSegs; s++)
                {
                    float u = s / (float)ThreadSegs;
                    float inv = 1f - u;
                    Vector3 pos = inv * inv * p0 + 2f * inv * u * ctrl + u * u * targetLocal;
                    Vector3 tang = 2f * inv * (ctrl - p0) + 2f * u * (targetLocal - ctrl);
                    if (tang.sqrMagnitude < 1e-4f) tang = chord.normalized;
                    else tang.Normalize();

                    Vector3 side = Vector3.Cross(tang, (camLocalPos - pos).normalized);
                    if (side.sqrMagnitude < 1e-4f) side = Vector3.up;
                    else side.Normalize();

                    // Ultra-fine silk incense filaments (never thick geometric spikes!)
                    float sinU = Mathf.Max(0f, Mathf.Sin(u * Mathf.PI));
                    float width = Mathf.Lerp(0.08f, 0.24f, sinU) * (0.65f + 0.45f * charge01);
                    threadVerts[vIdx] = pos - side * width;
                    threadVerts[vIdx + 1] = pos + side * width;
                    threadUvs[vIdx] = new Vector2(u, 0f);
                    threadUvs[vIdx + 1] = new Vector2(u, 1f);
                    Color c = tint;
                    c.a *= sinU;
                    threadCols[vIdx] = c;
                    threadCols[vIdx + 1] = c;
                    vIdx += 2;
                }
            }

            threadsMesh.vertices = threadVerts;
            threadsMesh.uv = threadUvs;
            threadsMesh.colors = threadCols;
            threadsMesh.RecalculateBounds();
        }

        MeshRenderer CreateLayer(string name, Mesh mesh, int renderQueue)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(rootGo.transform, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (baseMat != null)
            {
                var matInst = new Material(baseMat) { name = name + "_Mat", hideFlags = HideFlags.HideAndDontSave, renderQueue = renderQueue };
                mr.sharedMaterial = matInst;
            }
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return mr;
        }

        static void InitQuadStripIndices(Mesh mesh, int stripCount, int segs, Vector3[] verts, Vector2[] uvs, Color[] cols)
        {
            int[] tris = new int[stripCount * segs * 6];
            int t = 0;
            int vertsPerStrip = (segs + 1) * 2;
            for (int strip = 0; strip < stripCount; strip++)
            {
                int baseV = strip * vertsPerStrip;
                for (int s = 0; s < segs; s++)
                {
                    int i0 = baseV + s * 2;
                    tris[t++] = i0;
                    tris[t++] = i0 + 2;
                    tris[t++] = i0 + 1;
                    tris[t++] = i0 + 1;
                    tris[t++] = i0 + 2;
                    tris[t++] = i0 + 3;
                }
            }
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
        }

        static Mesh BuildCurvedCurtainMesh(string name, float zCenter, float spanX, float bottomY, float height, int segs)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            var verts = new Vector3[(segs + 1) * 2];
            var uvs = new Vector2[(segs + 1) * 2];
            var cols = new Color[(segs + 1) * 2];
            var tris = new int[segs * 6];

            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float x = (u - 0.5f) * spanX;
                float curveZ = zCenter - (u - 0.5f) * (u - 0.5f) * 14f;
                verts[i * 2] = new Vector3(x, bottomY, curveZ);
                verts[i * 2 + 1] = new Vector3(x, bottomY + height, curveZ);
                uvs[i * 2] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);
                cols[i * 2] = Color.white;
                cols[i * 2 + 1] = Color.white;
            }
            for (int i = 0; i < segs; i++)
            {
                int v = i * 2;
                tris[i * 6] = v;
                tris[i * 6 + 1] = v + 2;
                tris[i * 6 + 2] = v + 1;
                tris[i * 6 + 3] = v + 1;
                tris[i * 6 + 4] = v + 2;
                tris[i * 6 + 5] = v + 3;
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        // Graceful sweeping crescent arc framed cleanly for the 34 deg MOBA view:
        // arcs from Void Shiki's raised blade across the upper sky-cloud rim and down across the temple sanctuary!
        static Mesh BuildColossalSlashArcMesh(string name, float widthScale, float radiusOffset, float zShift)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            var verts = new Vector3[(SlashSegs + 1) * 2];
            var uvs = new Vector2[(SlashSegs + 1) * 2];
            var cols = new Color[(SlashSegs + 1) * 2];
            var tris = new int[SlashSegs * 6];

            // Upper-right -> lower-left diagonal cleave synced 1-to-1 with Void Shiki's real noble_mot 18.635 -> 18.78 s slash!
            Vector3 p0 = new Vector3(24.0f, 6.6f, 35.5f + zShift);
            Vector3 p1 = new Vector3(2.0f, 3.0f, 17.5f + zShift);
            Vector3 p2 = new Vector3(-25.0f, 0.6f, -2.0f + zShift);

            for (int i = 0; i <= SlashSegs; i++)
            {
                float u = i / (float)SlashSegs;
                float inv = 1f - u;
                Vector3 pos = inv * inv * p0 + 2f * inv * u * p1 + u * u * p2;
                Vector3 tang = (2f * inv * (p1 - p0) + 2f * u * (p2 - p1)).normalized;

                // Orient ribbon face toward the 34 deg elevated MOBA camera
                Vector3 outward = Vector3.Cross(tang, new Vector3(0.06f, 0.56f, -0.826f)).normalized;
                float belly = Mathf.Max(0f, Mathf.Sin(u * Mathf.PI));
                float w = widthScale * (0.24f + 0.90f * Mathf.Pow(belly, 0.65f));
                pos += outward * radiusOffset;

                verts[i * 2] = pos - outward * (w * 0.55f);
                verts[i * 2 + 1] = pos + outward * (w * 0.45f);
                uvs[i * 2] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);
                cols[i * 2] = Color.white;
                cols[i * 2 + 1] = Color.white;
            }

            for (int i = 0; i < SlashSegs; i++)
            {
                int v = i * 2;
                tris[i * 6] = v;
                tris[i * 6 + 1] = v + 2;
                tris[i * 6 + 2] = v + 1;
                tris[i * 6 + 3] = v + 1;
                tris[i * 6 + 4] = v + 2;
                tris[i * 6 + 5] = v + 3;
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        public void Dispose()
        {
            for (int i = 0; i < MistLayerCount; i++)
            {
                if (mistRenderers[i] != null && mistRenderers[i].sharedMaterial != null)
                {
                    var m = mistRenderers[i].sharedMaterial;
                    ViewRuntimeUtils.DestroySafe(ref m);
                }
                ViewRuntimeUtils.DestroySafe(ref mistMeshes[i]);
            }
            DisposeRendererMat(bladeSheathRenderer);
            DisposeRendererMat(threadsRenderer);
            DisposeRendererMat(eyeGleamRenderer);
            for (int i = 0; i < 3; i++)
            {
                DisposeRendererMat(slashRenderers[i]);
                ViewRuntimeUtils.DestroySafe(ref slashMeshes[i]);
            }
            ViewRuntimeUtils.DestroySafe(ref bladeSheathMesh);
            ViewRuntimeUtils.DestroySafe(ref threadsMesh);
            ViewRuntimeUtils.DestroySafe(ref eyeGleamMesh);
            ViewRuntimeUtils.DestroySafe(ref baseMat);
            if (rootGo != null)
            {
                var go = rootGo;
                ViewRuntimeUtils.DestroySafe(ref go);
            }
        }

        static void DisposeRendererMat(MeshRenderer mr)
        {
            if (mr == null || mr.sharedMaterial == null) return;
            var m = mr.sharedMaterial;
            ViewRuntimeUtils.DestroySafe(ref m);
        }
    }
}
