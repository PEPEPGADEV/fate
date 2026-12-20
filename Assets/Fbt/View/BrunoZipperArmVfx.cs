using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// 3D anime-accurate VFX for Bruno Bucciarati's Q (Zipper Arm):
    /// extracts Sticky Fingers' real clenched right forearm &amp; fist from <c>bruno_stand.fbx</c> with a
    /// sculpted golden zipper collar, caps Sticky Fingers' unzipped elbow stump with a matching zipper cuff,
    /// and spans a live 3D stretching golden zipper chain (interlocking teeth, cream cloth tape, glowing
    /// sapphire dimensional seam, and sliding circular medallion pull tab) between elbow and detached fist.
    /// </summary>
    public sealed class BrunoZipperArmVfx : IDisposable
    {
        const string StandRightArmCutBone = "5sfg01t0 r arm bone02";
        const string StandRightForearmBone = "5sfg01t0 r forearm";
        const string StandRightHandBone = "5sfg01t0 r hand";
        const string StandRightArmMeshName = "5sfg01t0 r arm mesh01";

        static Mesh cachedDetachedArmMesh;
        static Material cachedDetachedArmMat;
        static float cachedDetachedArmLength = 0.59f;
        static Mesh cachedZipperCuffMesh;
        static Mesh cachedCutCapMesh;
        static Material cachedCutCapMat;
        static bool ownsCutCapMat;
        static bool reloadHooked;

        static void HookReload()
        {
            if (reloadHooked) return;
            reloadHooked = true;
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
#endif
        }

        internal static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref cachedDetachedArmMesh);
            cachedDetachedArmMat = null; // Imported prefab material — never destroy.
            ViewRuntimeUtils.DestroySafe(ref cachedZipperCuffMesh);
            ViewRuntimeUtils.DestroySafe(ref cachedCutCapMesh);
            if (ownsCutCapMat) ViewRuntimeUtils.DestroySafe(ref cachedCutCapMat);
            else cachedCutCapMat = null;
            ownsCutCapMat = false;
        }

        readonly GameObject root;
        readonly Transform fistRoot;
        readonly MeshFilter fistMeshFilter;
        readonly MeshRenderer fistRenderer;
        readonly MeshRenderer fistCuffRenderer;
        readonly MeshRenderer fistCapRenderer;
        readonly Transform elbowCuffRoot;
        readonly MeshRenderer elbowCuffRenderer;
        readonly MeshRenderer elbowCapRenderer;

        readonly Mesh chainVoidMesh;
        readonly Mesh chainTapeMesh;
        readonly Mesh chainTeethMesh;
        readonly MeshRenderer chainVoidRenderer;
        readonly MeshRenderer chainTapeRenderer;
        readonly MeshRenderer chainTeethRenderer;
        readonly Transform sliderTr;
        readonly MeshRenderer sliderRenderer;

        readonly MaterialPropertyBlock voidBlock = new MaterialPropertyBlock();
        readonly MaterialPropertyBlock tapeBlock = new MaterialPropertyBlock();
        readonly MaterialPropertyBlock metalBlock = new MaterialPropertyBlock();

        readonly List<Vector3> scratchPos = new List<Vector3>(2048);
        readonly List<Vector3> scratchNrm = new List<Vector3>(2048);
        readonly List<Vector4> scratchTan = new List<Vector4>(256);
        readonly List<Vector2> scratchUv0 = new List<Vector2>(2048);
        readonly List<Vector2> scratchUv1 = new List<Vector2>(256);
        readonly List<Color> scratchCol = new List<Color>(2048);
        readonly List<int> scratchTri = new List<int>(4096);

        static readonly int IdSliderU = Shader.PropertyToID("_SliderU");
        static readonly int IdFlashIntensity = Shader.PropertyToID("_FlashIntensity");
        static readonly int IdAlpha = Shader.PropertyToID("_Alpha");
        static readonly int IdPhase = Shader.PropertyToID("_Phase");
        static readonly int IdIgnoreFow = Shader.PropertyToID("_IgnoreFow");
        static readonly int IdFowOffset = Shader.PropertyToID("_FowOffset");

        float phase;
        bool active;
        bool initialized;

        public BrunoZipperArmVfx(Transform parent = null)
        {
            if (!BrunoZipperVfx.EnsureSharedAssets()) return;
            EnsureSharedArmAssets();

            root = new GameObject("BrunoZipperArmFx") { hideFlags = HideFlags.DontSave };
            if (parent != null) root.transform.SetParent(parent, false);

            // 1. Detached Sticky Fingers forearm & clenched fist + elbow cut zipper collar + dark void cap
            var fistGo = new GameObject("DetachedFist") { hideFlags = HideFlags.DontSave };
            fistGo.transform.SetParent(root.transform, false);
            fistRoot = fistGo.transform;
            fistRenderer = CreatePart(fistRoot, "FistMesh", null, null, castShadows: true);
            fistMeshFilter = fistRenderer.GetComponent<MeshFilter>();
            fistCuffRenderer = CreatePart(fistRoot, "FistZipperCuff", cachedZipperCuffMesh, BrunoZipperVfx.SharedMetalMat, castShadows: false);
            fistCapRenderer = CreatePart(fistRoot, "FistCutCap", cachedCutCapMesh, cachedCutCapMat, castShadows: false);
            fistCapRenderer.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            // 2. Unzipped elbow stump golden zipper cuff + dark void cap mounted on Sticky Fingers' elbow
            var elbowGo = new GameObject("ElbowStumpCuff") { hideFlags = HideFlags.DontSave };
            elbowGo.transform.SetParent(root.transform, false);
            elbowCuffRoot = elbowGo.transform;
            elbowCuffRenderer = CreatePart(elbowCuffRoot, "ElbowZipperCuff", cachedZipperCuffMesh, BrunoZipperVfx.SharedMetalMat, castShadows: false);
            elbowCapRenderer = CreatePart(elbowCuffRoot, "ElbowCutCap", cachedCutCapMesh, cachedCutCapMat, castShadows: false);

            // 3. Dynamic stretching 3D golden zipper chain connecting elbow stump -> detached fist
            chainVoidMesh = new Mesh { name = "BrunoArmChainVoid", hideFlags = HideFlags.DontSave };
            chainTapeMesh = new Mesh { name = "BrunoArmChainTape", hideFlags = HideFlags.DontSave };
            chainTeethMesh = new Mesh { name = "BrunoArmChainTeeth", hideFlags = HideFlags.DontSave };
            chainVoidMesh.MarkDynamic();
            chainTapeMesh.MarkDynamic();
            chainTeethMesh.MarkDynamic();

            chainVoidRenderer = CreatePart(root.transform, "ChainVoid", chainVoidMesh, BrunoZipperVfx.SharedVoidMat, castShadows: false);
            chainTapeRenderer = CreatePart(root.transform, "ChainTape", chainTapeMesh, BrunoZipperVfx.SharedTapeMat, castShadows: false);
            chainTeethRenderer = CreatePart(root.transform, "ChainTeeth", chainTeethMesh, BrunoZipperVfx.SharedMetalMat, castShadows: false);

            sliderRenderer = CreatePart(root.transform, "ChainSlider", BrunoZipperVfx.SharedSliderMesh, BrunoZipperVfx.SharedMetalMat, castShadows: false);
            sliderTr = sliderRenderer.transform;
            sliderTr.localScale = Vector3.one * 0.42f;

            root.SetActive(false);
            initialized = true;
        }

        public static Transform FindStandRightForearm(Transform standRoot)
        {
            if (standRoot == null) return null;
            Transform fallback = null;
            var all = standRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name == StandRightArmCutBone) return all[i];
                if (all[i].name == StandRightForearmBone) fallback = all[i];
            }
            return fallback;
        }

        public static SkinnedMeshRenderer FindStandRightArmRenderer(Transform standRoot)
        {
            if (standRoot == null) return null;
            var smrs = standRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < smrs.Length; i++)
                if (smrs[i] != null && smrs[i].name == StandRightArmMeshName)
                    return smrs[i];
            return null;
        }

        public void Hide()
        {
            if (!initialized || !active) return;
            active = false;
            if (root != null) root.SetActive(false);
        }

        public void UpdateArm(
            Transform standRoot,
            Vector3 elbowWorld,
            Vector3 fistTipWorld,
            Vector3 fallbackForward,
            bool pulling,
            bool retracting,
            bool ignoreFow,
            float dt,
            Camera cam,
            bool showElbowCuff = true,
            bool showFist = true)
        {
            if (!initialized) return;

            if (showFist)
            {
                EnsureDetachedArmFromStand(standRoot);
                if (cachedDetachedArmMesh != null && fistRenderer != null)
                {
                    if (fistMeshFilter != null && fistMeshFilter.sharedMesh != cachedDetachedArmMesh)
                        fistMeshFilter.sharedMesh = cachedDetachedArmMesh;
                    if (cachedDetachedArmMat != null && fistRenderer.sharedMaterial != cachedDetachedArmMat)
                        fistRenderer.sharedMaterial = cachedDetachedArmMat;
                }
            }

            if (!active)
            {
                active = true;
                root.SetActive(true);
            }
            phase += Mathf.Max(0f, dt);

            Vector3 span = fistTipWorld - elbowWorld;
            float dist = span.magnitude;
            Vector3 fwd = dist > 0.04f ? span / dist : (fallbackForward.sqrMagnitude > 1e-4f ? fallbackForward.normalized : Vector3.forward);

            float standScale = standRoot != null ? Mathf.Clamp(standRoot.lossyScale.y, 0.5f, 3f) : 1f;
            // Slightly scale detached arm up (1.16x..1.22x) so Sticky Fingers' clenched fist reads boldly from MOBA camera!
            float fistScale = standScale * (pulling ? 1.22f : 1.16f);
            float armLenWorld = cachedDetachedArmLength * fistScale;
            Vector3 fistCutWorld = showFist
                ? (dist > armLenWorld + 0.08f
                    ? fistTipWorld - fwd * armLenWorld
                    : elbowWorld + fwd * Mathf.Max(0.05f, dist * 0.20f))
                : fistTipWorld;

            Quaternion armRot = Quaternion.LookRotation(fwd, Vector3.up);
            if (fistRoot.gameObject.activeSelf != showFist)
                fistRoot.gameObject.SetActive(showFist);
            if (showFist)
            {
                fistRoot.SetPositionAndRotation(fistCutWorld, armRot);
                fistRoot.localScale = Vector3.one * fistScale;
            }

            if (elbowCuffRoot.gameObject.activeSelf != showElbowCuff)
                elbowCuffRoot.gameObject.SetActive(showElbowCuff);
            if (showElbowCuff)
            {
                elbowCuffRoot.SetPositionAndRotation(elbowWorld, armRot);
                elbowCuffRoot.localScale = Vector3.one * standScale;
            }
            sliderTr.localScale = Vector3.one * (0.42f * standScale);

            float chainLen = Vector3.Distance(elbowWorld, fistCutWorld);
            bool showChain = chainLen > 0.08f;
            if (chainVoidRenderer.enabled != showChain) chainVoidRenderer.enabled = showChain;
            if (chainTapeRenderer.enabled != showChain) chainTapeRenderer.enabled = showChain;
            if (chainTeethRenderer.enabled != showChain) chainTeethRenderer.enabled = showChain;
            if (sliderRenderer.enabled != showChain) sliderRenderer.enabled = showChain;

            if (showChain)
            {
                Vector3 toCam = cam != null ? (cam.transform.position - (elbowWorld + fistCutWorld) * 0.5f) : Vector3.up;
                Vector3 ribbonNrm = Vector3.ProjectOnPlane(toCam, fwd);
                if (ribbonNrm.sqrMagnitude < 1e-4f) ribbonNrm = Vector3.up;
                ribbonNrm.Normalize();
                // Bias slightly upward so top key light illuminates BOTH rows of sculpted gold teeth cleanly!
                ribbonNrm = Vector3.ProjectOnPlane(ribbonNrm + Vector3.up * 0.35f, fwd);
                if (ribbonNrm.sqrMagnitude < 1e-4f) ribbonNrm = Vector3.up;
                ribbonNrm.Normalize();
                Vector3 ribbonRight = Vector3.Cross(ribbonNrm, fwd).normalized;

                BuildStretchingZipperChain(elbowWorld, fistCutWorld, fwd, ribbonNrm, ribbonRight, chainLen, pulling, retracting);
            }

            float flash = pulling ? 1.55f : (retracting ? 1.15f : 1.35f);
            float sliderU = pulling ? 0.16f : (retracting ? 0.22f : 0.90f);
            float ignoreVal = ignoreFow ? 1f : 0f;

            voidBlock.SetFloat(IdSliderU, sliderU);
            voidBlock.SetFloat(IdFlashIntensity, flash);
            voidBlock.SetFloat(IdAlpha, 1f);
            voidBlock.SetFloat(IdPhase, phase);
            voidBlock.SetFloat(IdIgnoreFow, ignoreVal);
            chainVoidRenderer.SetPropertyBlock(voidBlock);

            tapeBlock.SetFloat(IdAlpha, 1f);
            tapeBlock.SetFloat(IdPhase, phase);
            tapeBlock.SetFloat(IdIgnoreFow, ignoreVal);
            chainTapeRenderer.SetPropertyBlock(tapeBlock);

            metalBlock.SetFloat(IdSliderU, sliderU);
            metalBlock.SetFloat(IdFlashIntensity, pulling ? 0.65f : 0.45f);
            metalBlock.SetFloat(IdAlpha, 1f);
            metalBlock.SetFloat(IdIgnoreFow, ignoreVal);
            metalBlock.SetVector(IdFowOffset, Vector4.zero);
            chainTeethRenderer.SetPropertyBlock(metalBlock);
            sliderRenderer.SetPropertyBlock(metalBlock);
            fistCuffRenderer.SetPropertyBlock(metalBlock);
            elbowCuffRenderer.SetPropertyBlock(metalBlock);
        }

        void BuildStretchingZipperChain(
            Vector3 start, Vector3 end, Vector3 fwd, Vector3 nrm, Vector3 right,
            float len, bool pulling, bool retracting)
        {
            const float toothScale = 0.78f;
            float halfOpen = pulling ? 0.064f : 0.084f;
            float tapeW = 0.048f;
            int segs = Mathf.Clamp(Mathf.CeilToInt(len / 0.30f), 6, 24);
            float wobbleAmp = pulling ? 0.018f : (retracting ? 0.012f : 0.026f);

            Vector3 SampleCenter(float u)
            {
                Vector3 p = Vector3.Lerp(start, end, u);
                float env = Mathf.Sin(u * Mathf.PI);
                float wave = Mathf.Sin(u * 14f - phase * 26f) * wobbleAmp * env;
                return p + right * wave;
            }

            float SampleHalfW(float u)
            {
                float taper = Mathf.SmoothStep(0f, 1f, Mathf.Min(u * 7f, (1f - u) * 7f));
                return halfOpen * Mathf.Lerp(0.32f, 1f, taper);
            }

            // 1. Central glowing sapphire void seam
            scratchPos.Clear(); scratchNrm.Clear(); scratchTan.Clear();
            scratchUv0.Clear(); scratchUv1.Clear(); scratchCol.Clear(); scratchTri.Clear();
            Vector4 tan4 = new Vector4(fwd.x, fwd.y, fwd.z, 1f);
            float halfLenM = Mathf.Max(0.08f, len * 0.5f);

            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                Vector3 c = SampleCenter(u);
                float hw = SampleHalfW(u) + 0.014f;
                float mx = u * 2f - 1f;
                for (int k = 0; k < 3; k++)
                {
                    float side = k - 1f;
                    scratchPos.Add(c + right * (side * hw));
                    scratchNrm.Add(nrm);
                    scratchTan.Add(tan4);
                    scratchUv0.Add(new Vector2(mx, side));
                    scratchUv1.Add(new Vector2(halfLenM, hw));
                    scratchCol.Add(new Color(halfOpen, 0f, u, 0.96f));
                }
                if (i < segs)
                {
                    int b0 = i * 3, b1 = (i + 1) * 3;
                    scratchTri.Add(b0); scratchTri.Add(b1); scratchTri.Add(b1 + 1);
                    scratchTri.Add(b0); scratchTri.Add(b1 + 1); scratchTri.Add(b0 + 1);
                    scratchTri.Add(b0 + 1); scratchTri.Add(b1 + 1); scratchTri.Add(b1 + 2);
                    scratchTri.Add(b0 + 1); scratchTri.Add(b1 + 2); scratchTri.Add(b0 + 2);
                }
            }
            BrunoZipperVfx.ApplyMeshData(chainVoidMesh, scratchPos, scratchNrm, scratchTan, scratchUv0, scratchUv1, scratchCol, scratchTri);

            // 2. Twin cream stitched cloth tape trims flanking the stretching zipper
            scratchPos.Clear(); scratchNrm.Clear(); scratchTan.Clear();
            scratchUv0.Clear(); scratchUv1.Clear(); scratchCol.Clear(); scratchTri.Clear();
            for (int sideIdx = 0; sideIdx < 2; sideIdx++)
            {
                float side = sideIdx == 0 ? -1f : 1f;
                int baseOff = scratchPos.Count;
                for (int i = 0; i <= segs; i++)
                {
                    float u = i / (float)segs;
                    float arcM = u * len;
                    Vector3 c = SampleCenter(u);
                    float hw = SampleHalfW(u) + 0.020f;
                    float endDist = Mathf.Min(arcM, len - arcM);

                    scratchPos.Add(c + nrm * 0.004f + right * (side * hw));
                    scratchNrm.Add(nrm); scratchTan.Add(tan4);
                    scratchUv0.Add(new Vector2(arcM, 0f)); scratchUv1.Add(new Vector2(endDist, 0f));
                    scratchCol.Add(Color.white);

                    scratchPos.Add(c + nrm * 0.004f + right * (side * (hw + tapeW)));
                    scratchNrm.Add(nrm); scratchTan.Add(tan4);
                    scratchUv0.Add(new Vector2(arcM, 1f)); scratchUv1.Add(new Vector2(endDist, 0f));
                    scratchCol.Add(Color.white);
                }
                for (int i = 0; i < segs; i++)
                {
                    int r0 = baseOff + i * 2;
                    int r1 = baseOff + (i + 1) * 2;
                    if (side > 0f)
                    {
                        scratchTri.Add(r0); scratchTri.Add(r1); scratchTri.Add(r1 + 1);
                        scratchTri.Add(r0); scratchTri.Add(r1 + 1); scratchTri.Add(r0 + 1);
                    }
                    else
                    {
                        scratchTri.Add(r0); scratchTri.Add(r1 + 1); scratchTri.Add(r1);
                        scratchTri.Add(r0); scratchTri.Add(r0 + 1); scratchTri.Add(r1 + 1);
                    }
                }
            }
            BrunoZipperVfx.ApplyMeshData(chainTapeMesh, scratchPos, scratchNrm, scratchTan, scratchUv0, scratchUv1, scratchCol, scratchTri);

            // 3. Sculpted 3D interlocking golden JoJo teeth along both sides of the stretching zipper!
            scratchPos.Clear(); scratchNrm.Clear(); scratchUv0.Clear(); scratchCol.Clear(); scratchTri.Clear();
            float pitch = Mathf.Max(0.082f * toothScale, len / 54f);
            float tSize = 0.082f * toothScale;
            int countPerSide = Mathf.Clamp(Mathf.FloorToInt(len / pitch), 4, 54);
            for (int sideIdx = 0; sideIdx < 2; sideIdx++)
            {
                float side = sideIdx == 0 ? -1f : 1f;
                float stagger = sideIdx == 0 ? 0f : 0.5f;
                Vector3 inwardX = -side * right;
                // Guarantee positive-determinant orthonormal basis on BOTH sides so normals & winding never invert!
                Vector3 toothSeamZ = Vector3.Cross(inwardX, nrm).normalized;
                for (int ti = 0; ti < countPerSide; ti++)
                {
                    float u = (ti + 0.5f + stagger) / countPerSide;
                    if (u < 0.03f || u > 0.97f) continue;
                    Vector3 c = SampleCenter(u);
                    float hw = SampleHalfW(u) + 0.022f;
                    Vector3 origin = c + right * (side * hw) + nrm * 0.008f;
                    BrunoZipperVfx.StampTooth(scratchPos, scratchNrm, scratchUv0, scratchCol, scratchTri,
                        origin, inwardX, nrm, toothSeamZ, tSize, u, 1f);
                }
            }
            BrunoZipperVfx.ApplyMeshData(chainTeethMesh, scratchPos, scratchNrm, null, scratchUv0, null, scratchCol, scratchTri);

            // 4. Golden circular medallion pull tab zipping along the chain
            float pullU = pulling ? 0.16f : (retracting ? 0.20f : 0.84f);
            Vector3 pullPos = SampleCenter(pullU) + nrm * 0.016f;
            Vector3 pullFwd = pulling || retracting ? -fwd : fwd;
            sliderTr.SetPositionAndRotation(pullPos, Quaternion.LookRotation(pullFwd, nrm));
        }

        internal static void PrewarmAssets() => PrewarmAssets(null);

        internal static void PrewarmAssets(GameObject standPrefab)
        {
            EnsureSharedArmAssets();
            VfxPlayer.EnqueueMaterialWarmup(cachedCutCapMat);
            if (standPrefab != null)
            {
                EnsureDetachedArmFromStand(standPrefab.transform);
                VfxPlayer.EnqueueMaterialWarmup(cachedDetachedArmMat);
            }
        }

        static void EnsureSharedArmAssets()
        {
            HookReload();
            BrunoZipperVfx.EnsureSharedAssets();
            if (cachedZipperCuffMesh == null)
                cachedZipperCuffMesh = BuildZipperCollarRingMesh(radius: 0.072f, teethCount: 16);
            if (cachedCutCapMesh == null)
                cachedCutCapMesh = BuildCutCapDiscMesh(radius: 0.064f, segs: 16);
            if (cachedCutCapMat == null)
            {
                var sh = ViewRuntimeUtils.ResolveShader("Vfx/BrunoZipperCutCapRef", "Fbt/BrunoZipperCutCap", fallbackShaderName: null);
                if (sh != null)
                {
                    cachedCutCapMat = new Material(sh) { name = "BrunoArmCutCapMat", hideFlags = HideFlags.HideAndDontSave };
                    cachedCutCapMat.renderQueue = 3014;
                    ownsCutCapMat = true;
                }
                else
                {
                    cachedCutCapMat = BrunoZipperVfx.SharedVoidMat;
                    ownsCutCapMat = false;
                }
            }
        }

        static void EnsureDetachedArmFromStand(Transform standRoot)
        {
            if (cachedDetachedArmMesh != null || standRoot == null) return;
            var srcSmr = FindStandRightArmRenderer(standRoot) ?? standRoot.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (srcSmr == null || srcSmr.sharedMesh == null) return;

            cachedDetachedArmMat = srcSmr.sharedMaterial;

            // Sample Sticky Fingers' clenched-fist zipper_punch pose on a temporary clone so the detached arm & fist are cleanly closed!
            GameObject temp = null;
            Mesh baked = null;
            try
            {
                var srcAnim = standRoot.GetComponentInChildren<Animation>(true);
                SkinnedMeshRenderer bakeSmr = srcSmr;

                if (srcAnim != null && srcAnim.GetClip("zipper_punch") is AnimationClip punchClip)
                {
                    temp = UnityEngine.Object.Instantiate(standRoot.gameObject);
                    temp.hideFlags = HideFlags.HideAndDontSave;
                    temp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    temp.transform.localScale = Vector3.one;
                    var tAnim = temp.GetComponentInChildren<Animation>(true);
                    bakeSmr = FindStandRightArmRenderer(temp.transform) ?? temp.GetComponentInChildren<SkinnedMeshRenderer>(true);
                    if (bakeSmr != null)
                    {
                        bakeSmr.enabled = true;
                        bakeSmr.updateWhenOffscreen = true;
                        punchClip.SampleAnimation(tAnim != null ? tAnim.gameObject : temp, punchClip.length * 0.45f);
                    }
                }
                else if (!standRoot.gameObject.scene.IsValid())
                {
                    temp = UnityEngine.Object.Instantiate(standRoot.gameObject);
                    temp.hideFlags = HideFlags.HideAndDontSave;
                    temp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    temp.transform.localScale = Vector3.one;
                    bakeSmr = FindStandRightArmRenderer(temp.transform) ?? temp.GetComponentInChildren<SkinnedMeshRenderer>(true);
                    if (bakeSmr != null)
                    {
                        bakeSmr.enabled = true;
                        bakeSmr.updateWhenOffscreen = true;
                    }
                }

                if (bakeSmr == null || bakeSmr.sharedMesh == null) return;

                Transform searchRoot = temp != null ? temp.transform : standRoot;
                Transform forearmTr = null, handTr = null;
                var allTrs = searchRoot.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < allTrs.Length; i++)
                {
                    var bt = allTrs[i];
                    if (bt.name == StandRightForearmBone) forearmTr = bt;
                    else if (bt.name == StandRightHandBone) handTr = bt;
                }
                if (forearmTr == null || handTr == null) return;

                forearmTr.localScale = Vector3.one;
                baked = new Mesh { name = "TempBakedStandArm", hideFlags = HideFlags.DontSave };
                // useScale: false keeps baked vertices in bakeSmr local space so smrToWorld maps them 1:1 to bone world positions!
                bakeSmr.BakeMesh(baked, useScale: false);

                var srcMesh = bakeSmr.sharedMesh;
                var bVerts = baked.vertices;
                var bNrms = baked.normals;
                var bUvs = srcMesh.uv;
                var bTris = srcMesh.triangles;
                if (bVerts == null || bVerts.Length == 0 || bTris == null || bTris.Length == 0) return;

                // Build clean local frame anchored at the exact proximal cut centroid with +Z pointing straight toward knuckles!
                Matrix4x4 smrToWorld = bakeSmr.transform.localToWorldMatrix;
                Vector3 elbowW = forearmTr.position;
                Vector3 handW = handTr.position;
                Vector3 axisZ = (handW - elbowW);
                axisZ = axisZ.sqrMagnitude > 1e-5f ? axisZ.normalized : Vector3.forward;
                Vector3 axisX = Vector3.Cross(Vector3.up, axisZ);
                if (axisX.sqrMagnitude < 1e-4f) axisX = Vector3.right;
                else axisX.Normalize();
                Vector3 axisY = Vector3.Cross(axisZ, axisX).normalized;

                float minZ = float.MaxValue, maxZ = float.MinValue;
                var worldPos = new Vector3[bVerts.Length];
                for (int vi = 0; vi < bVerts.Length; vi++)
                {
                    Vector3 wp = smrToWorld.MultiplyPoint3x4(bVerts[vi]);
                    worldPos[vi] = wp;
                    float z = Vector3.Dot(wp - elbowW, axisZ);
                    if (z < minZ) minZ = z;
                    if (z > maxZ) maxZ = z;
                }

                // Center local (0,0,0) squarely on the proximal mid-bicep cut edge so the golden zipper collar hugs it flush!
                Vector3 cutOriginW = Vector3.zero;
                int cutCount = 0;
                for (int vi = 0; vi < worldPos.Length; vi++)
                {
                    float z = Vector3.Dot(worldPos[vi] - elbowW, axisZ);
                    if (z <= minZ + 0.025f) { cutOriginW += worldPos[vi]; cutCount++; }
                }
                cutOriginW = cutCount > 0 ? (cutOriginW / cutCount) : (elbowW + axisZ * minZ);
                cachedDetachedArmLength = Mathf.Clamp(maxZ - minZ, 0.35f, 0.85f);

                var outPos = new List<Vector3>(bVerts.Length);
                var outNrm = new List<Vector3>(bVerts.Length);
                var outUv = new List<Vector2>(bVerts.Length);

                for (int vi = 0; vi < bVerts.Length; vi++)
                {
                    Vector3 rel = worldPos[vi] - cutOriginW;
                    outPos.Add(new Vector3(Vector3.Dot(rel, axisX), Vector3.Dot(rel, axisY), Vector3.Dot(rel, axisZ)));
                    Vector3 wn = (bNrms != null && vi < bNrms.Length)
                        ? smrToWorld.MultiplyVector(bNrms[vi]).normalized
                        : axisY;
                    outNrm.Add(new Vector3(Vector3.Dot(wn, axisX), Vector3.Dot(wn, axisY), Vector3.Dot(wn, axisZ)).normalized);
                    outUv.Add(bUvs != null && vi < bUvs.Length ? bUvs[vi] : Vector2.zero);
                }

                var armMesh = new Mesh { name = "StickyFingersDetachedForearm", hideFlags = HideFlags.DontSave };
                armMesh.SetVertices(outPos);
                armMesh.SetNormals(outNrm);
                armMesh.SetUVs(0, outUv);
                armMesh.SetTriangles(bTris, 0, true);
                cachedDetachedArmMesh = armMesh;
            }
            finally
            {
                if (baked != null) UnityEngine.Object.DestroyImmediate(baked);
                if (temp != null) UnityEngine.Object.DestroyImmediate(temp);
            }
        }

        // Builds a 3D ring of sculpted golden JoJo zipper teeth around local Z = 0 (elbow cut collar).
        static Mesh BuildZipperCollarRingMesh(float radius, int teethCount)
        {
            var pos = new List<Vector3>(1024);
            var nrm = new List<Vector3>(1024);
            var uv = new List<Vector2>(1024);
            var col = new List<Color>(1024);
            var tri = new List<int>(2048);

            for (int i = 0; i < teethCount; i++)
            {
                float u = i / (float)teethCount;
                float ang = u * Mathf.PI * 2f;
                Vector3 rad = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f);
                Vector3 tan = new Vector3(-Mathf.Sin(ang), Mathf.Cos(ang), 0f);
                Vector3 origin = rad * radius;
                BrunoZipperVfx.StampTooth(pos, nrm, uv, col, tri, origin, Vector3.forward, rad, tan, 0.044f, u, 1f);
            }

            var mesh = new Mesh { name = "BrunoArmZipperCollar", hideFlags = HideFlags.DontSave };
            BrunoZipperVfx.ApplyMeshData(mesh, pos, nrm, null, uv, null, col, tri);
            return mesh;
        }

        // Seals the hollow elbow cut plane with a clean dark-sapphire dimensional cap facing +Z.
        static Mesh BuildCutCapDiscMesh(float radius, int segs)
        {
            var pos = new List<Vector3>(segs + 2);
            var nrm = new List<Vector3>(segs + 2);
            var uv = new List<Vector2>(segs + 2);
            var col = new List<Color>(segs + 2);
            var tri = new List<int>(segs * 3);

            pos.Add(Vector3.zero);
            nrm.Add(Vector3.forward);
            uv.Add(new Vector2(0.5f, 0.5f));
            col.Add(Color.white);

            for (int i = 0; i <= segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                pos.Add(new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
                nrm.Add(Vector3.forward);
                uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
                col.Add(Color.white);
                if (i < segs)
                {
                    tri.Add(0); tri.Add(1 + i + 1); tri.Add(1 + i);
                }
            }

            var mesh = new Mesh { name = "BrunoArmCutCap", hideFlags = HideFlags.DontSave };
            BrunoZipperVfx.ApplyMeshData(mesh, pos, nrm, null, uv, null, col, tri);
            return mesh;
        }

        static MeshRenderer CreatePart(Transform parent, string name, Mesh mesh, Material mat, bool castShadows)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        public void Dispose()
        {
            if (chainVoidMesh != null) UnityEngine.Object.DestroyImmediate(chainVoidMesh);
            if (chainTapeMesh != null) UnityEngine.Object.DestroyImmediate(chainTapeMesh);
            if (chainTeethMesh != null) UnityEngine.Object.DestroyImmediate(chainTeethMesh);
            if (root != null) UnityEngine.Object.DestroyImmediate(root);
        }
    }
}
