using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Fbt.View
{
    /// <summary>
    /// Modular per-ability View presenter contract for Yoshikage Kira (<see cref="KiraLoadoutView"/>).
    /// Each ability (<c>Q, W, E, D, F, R, T, G</c>) owns an isolated class implementing this interface.
    /// </summary>
    internal interface IKiraAbilityView
    {
        void Clear();
        void Dispose();
        bool StepHero(UnitViews owner, UnitViews.Entry e, Simulation world, Unit kira, bool hidden, float dt);
        void DrawHeroLate(UnitViews owner, UnitViews.Entry e, Simulation world, Unit kira, Unit ownUnit, float dt, bool paused);
        void OnCastStart(UnitViews owner, UnitViews.Entry e, Unit kira, Ability ability, bool hidden);
        bool OnCue(UnitViews owner, UnitViews.Entry e, Unit kira, in SimEvent ev, bool own, bool hidden, bool cuePosVisible, Vector3 worldPos, Vector3 casterFwd);
    }

    /// <summary>
    /// Shared GPU asset, custom URP shader, bone anchor, pooled flash light, and ASBR flipbook foundation
    /// for Yoshikage Kira, Killer Queen, and Sheer Heart Attack.
    /// All runtime-generated GPU assets use <see cref="HideFlags.HideAndDontSave"/> and dispose cleanly on
    /// domain reload / <see cref="UnitViews"/> teardown.
    /// </summary>
    internal static class KiraWorldVfx
    {
        static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int IdSecondColor = Shader.PropertyToID("_SecondColor");
        static readonly int IdColor = Shader.PropertyToID("_Color");
        static readonly int IdGlowColor = Shader.PropertyToID("_GlowColor");
        static readonly int IdChargeColor = Shader.PropertyToID("_ChargeColor");
        static readonly int IdCharge = Shader.PropertyToID("_Charge");
        static readonly int IdFlash = Shader.PropertyToID("_Flash");
        static readonly int IdPhase = Shader.PropertyToID("_Phase");
        static readonly int IdAccent = Shader.PropertyToID("_Accent");
        static readonly int IdBurst = Shader.PropertyToID("_Burst");
        static readonly int IdBubbleParams = Shader.PropertyToID("_BubbleParams");
        static readonly int IdCoreColor = Shader.PropertyToID("_CoreColor");
        static readonly int IdMainTex = Shader.PropertyToID("_MainTex");
        static readonly int IdBaseMap = Shader.PropertyToID("_BaseMap");
        static readonly int IdNoiseTex = Shader.PropertyToID("_NoiseTex");
        static readonly int IdAuxTex = Shader.PropertyToID("_AuxTex");
        static readonly int IdIridescenceTex = Shader.PropertyToID("_IridescenceTex");
        static readonly int IdIntensity = Shader.PropertyToID("_Intensity");
        static readonly int IdAlpha = Shader.PropertyToID("_Alpha");

        // Calibrated JoJo Part 4 / Killer Queen HDR palettes + daytime ink contrast backings.
        public static readonly Color HdrGold = new Color(1.55f, 0.96f, 0.14f, 1f);
        public static readonly Color HdrBrightGold = new Color(1.95f, 1.38f, 0.28f, 1f);
        public static readonly Color HdrMagenta = new Color(1.65f, 0.28f, 1.18f, 1f);
        public static readonly Color HdrViolet = new Color(1.12f, 0.26f, 1.60f, 1f);
        public static readonly Color HdrBubbleCyan = new Color(0.54f, 1.25f, 1.55f, 1f);
        public static readonly Color HdrCrimson = new Color(1.80f, 0.18f, 0.22f, 1f);
        public static readonly Color CoinMetalGold = new Color(1.02f, 0.78f, 0.22f, 1f);

        public static readonly Color InkBronze = new Color(0.22f, 0.09f, 0.03f, 1f);
        public static readonly Color InkPlum = new Color(0.18f, 0.03f, 0.22f, 1f);
        public static readonly Color InkIndigo = new Color(0.06f, 0.14f, 0.28f, 1f);
        public static readonly Color InkCrimson = new Color(0.24f, 0.02f, 0.05f, 1f);

        static bool loadedShaders;
        static Mesh coinMesh;
        static Mesh sphereMesh;
        static Mesh quadXYMesh;
        static Mesh groundQuadBottomMesh;
        static Mesh flatXZCenteredMesh;
        static Mesh railXZMesh;

        static Material coinMat;
        static Material ribbonMat;
        static Material exp01Mat;
        static Material exp02Mat;
        static Material bubbleMat;
        static Material accentMat;
        static Material skullSigilMat;
        static Material strayCatMat;
        static Material swipePlumeMat;
        static Material eyeSigilMat;

        static Texture2D texExp01;
        static Texture2D texExp02;
        static Texture2D texBtdBg;
        static Texture2D texBtdEye01;
        static Texture2D texBtdEye02;
        static Texture2D texDust01;
        static Texture2D texSwipePlume;
        static Texture2D texBtdCutInSheet;
        static Texture2D texJojoSymbols;
        static Texture2D texFlowNoise;
        static Texture2D texSkullInked;
        static Texture2D texStrayCatInked;

        static MaterialPropertyBlock mpb;
        static bool reloadHooked;
        static Camera previewCameraOverride;
        static Vector3? previewCamPosOverride;
        static Quaternion? previewCamRotOverride;

        // Cached bone refs per rig root to avoid per-frame hierarchy walks.
        struct CachedRigBones
        {
            public Transform RightHand;
            public Transform RightThumb;
            public Transform LeftHand;
            public Transform Chest;
            public Transform Spine;
            public Transform Spine1;
            public Transform Pelvis;
            public Transform Head;
            public SkinnedMeshRenderer BellyRenderer;
        }
        static readonly Dictionary<int, CachedRigBones> boneCache = new Dictionary<int, CachedRigBones>(16);

        // Lightweight pooled URP point lights for bomb detonations & ricochet flashes.
        struct FlashLightSlot
        {
            public Light Light;
            public float Age;
            public float Duration;
            public float PeakIntensity;
        }
        const int MaxFlashLights = 4;
        static GameObject lightPoolRoot;
        static readonly FlashLightSlot[] flashLights = new FlashLightSlot[MaxFlashLights];

        public static Texture2D BtdCutInSheet { get { EnsureSharedAssets(); return texBtdCutInSheet; } }
        public static Texture2D JojoSymbolsAtlas { get { EnsureSharedAssets(); return texJojoSymbols; } }

        public static Mesh CoinMesh { get { EnsureSharedAssets(); return coinMesh; } }
        public static Mesh SphereMesh { get { EnsureSharedAssets(); return sphereMesh; } }
        public static Mesh QuadXYMesh { get { EnsureSharedAssets(); return quadXYMesh; } }
        public static Material RibbonMat { get { EnsureSharedAssets(); return ribbonMat; } }

        internal static Camera ActiveCamera => previewCameraOverride != null ? previewCameraOverride : Camera.main;
        internal static Camera PreviewCamera => previewCameraOverride;
        internal static void SetPreviewCameraOverride(Camera cam) => previewCameraOverride = cam;
        internal static void SetPreviewCameraPoseOverride(Vector3? pos, Quaternion? rot)
        {
            previewCamPosOverride = pos;
            previewCamRotOverride = rot;
        }

        public static Vector3 CameraPosition =>
            previewCamPosOverride ?? (ActiveCamera != null ? ActiveCamera.transform.position : Vector3.zero);

        public static Quaternion CameraRotation =>
            previewCamRotOverride ?? (ActiveCamera != null ? ActiveCamera.transform.rotation : Quaternion.Euler(55f, 0f, 0f));

        public static Vector3 ResolveCameraPullDir(Vector3 worldPos)
        {
            Vector3 toCam = CameraPosition - worldPos;
            if (toCam.sqrMagnitude > 1e-4f)
                return toCam.normalized;
            return CameraRotation * Vector3.back;
        }

        public static void PrewarmAssets()
        {
            EnsureSharedAssets();
            KiraExplosionVfx.PrewarmAssets();
            KiraSeveredHandMesh.PrewarmAssets();
            BrunoKatakanaVfx.PrewarmAssets();
            if (coinMat != null) VfxPlayer.EnqueueMaterialWarmup(coinMat);
            if (ribbonMat != null) VfxPlayer.EnqueueMaterialWarmup(ribbonMat);
            if (exp01Mat != null) VfxPlayer.EnqueueMaterialWarmup(exp01Mat);
            if (exp02Mat != null) VfxPlayer.EnqueueMaterialWarmup(exp02Mat);
            if (bubbleMat != null) VfxPlayer.EnqueueMaterialWarmup(bubbleMat);
            if (accentMat != null) VfxPlayer.EnqueueMaterialWarmup(accentMat);
            if (skullSigilMat != null) VfxPlayer.EnqueueMaterialWarmup(skullSigilMat);
            if (strayCatMat != null) VfxPlayer.EnqueueMaterialWarmup(strayCatMat);
            if (swipePlumeMat != null) VfxPlayer.EnqueueMaterialWarmup(swipePlumeMat);
            if (eyeSigilMat != null) VfxPlayer.EnqueueMaterialWarmup(eyeSigilMat);
        }

        public static void DisposeSharedAssets()
        {
            loadedShaders = false;
            previewCameraOverride = null;
            previewCamPosOverride = null;
            previewCamRotOverride = null;
            boneCache.Clear();
            KiraExplosionVfx.DisposeSharedAssets();
            KiraSeveredHandMesh.DisposeSharedAssets();

            ViewRuntimeUtils.DestroySafe(ref coinMesh);
            ViewRuntimeUtils.DestroySafe(ref sphereMesh);
            ViewRuntimeUtils.DestroySafe(ref quadXYMesh);
            ViewRuntimeUtils.DestroySafe(ref groundQuadBottomMesh);
            ViewRuntimeUtils.DestroySafe(ref flatXZCenteredMesh);
            ViewRuntimeUtils.DestroySafe(ref railXZMesh);

            ViewRuntimeUtils.DestroySafe(ref coinMat);
            ViewRuntimeUtils.DestroySafe(ref ribbonMat);
            ViewRuntimeUtils.DestroySafe(ref exp01Mat);
            ViewRuntimeUtils.DestroySafe(ref exp02Mat);
            ViewRuntimeUtils.DestroySafe(ref bubbleMat);
            ViewRuntimeUtils.DestroySafe(ref accentMat);
            ViewRuntimeUtils.DestroySafe(ref skullSigilMat);
            ViewRuntimeUtils.DestroySafe(ref strayCatMat);
            ViewRuntimeUtils.DestroySafe(ref swipePlumeMat);
            ViewRuntimeUtils.DestroySafe(ref eyeSigilMat);

            ViewRuntimeUtils.DestroySafe(ref texFlowNoise);
            ViewRuntimeUtils.DestroySafe(ref texStrayCatInked);

            if (lightPoolRoot != null)
                ViewRuntimeUtils.DestroySafe(ref lightPoolRoot);
            for (int i = 0; i < MaxFlashLights; i++)
                flashLights[i] = default;

            texExp01 = null;
            texExp02 = null;
            texBtdBg = null;
            texBtdEye01 = null;
            texBtdEye02 = null;
            texDust01 = null;
            texSwipePlume = null;
            texBtdCutInSheet = null;
            texJojoSymbols = null;
            texSkullInked = null;
            mpb = null;
        }

        static void HookReload()
        {
            if (reloadHooked) return;
            reloadHooked = true;
#if UNITY_EDITOR
            AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
#endif
        }

        public static void EnsureSharedAssets()
        {
            HookReload();

            if (texExp01 == null) texExp01 = HudAssets.LoadTexture("Vfx/Kira/exp01");
            if (texExp02 == null) texExp02 = HudAssets.LoadTexture("Vfx/Kira/exp02");
            if (texBtdBg == null) texBtdBg = HudAssets.LoadTexture("Vfx/Kira/btd_bg01");
            if (texBtdEye01 == null) texBtdEye01 = HudAssets.LoadTexture("Vfx/Kira/btd_eye01");
            if (texBtdEye02 == null) texBtdEye02 = HudAssets.LoadTexture("Vfx/Kira/btd_eye02");
            if (texDust01 == null) texDust01 = HudAssets.LoadTexture("Vfx/Kira/dust01");
            if (texSwipePlume == null) texSwipePlume = HudAssets.LoadTexture("Vfx/Kira/firbomsymbol02");
            if (texBtdCutInSheet == null) texBtdCutInSheet = HudAssets.LoadTexture("Vfx/Kira/kira_cutin_sheet");
            if (texJojoSymbols == null) texJojoSymbols = HudAssets.LoadTexture("Vfx/RohanJojoSymbols");
            if (texSkullInked == null) texSkullInked = HudAssets.LoadTexture("Vfx/Kira/kq_skull_sigil");
            if (texFlowNoise == null) texFlowNoise = BuildTileableFlowNoiseTexture();
            if (texStrayCatInked == null) texStrayCatInked = BuildInkedStrayCatTexture();

            if (!loadedShaders)
            {
                loadedShaders = true;

                var shCoin = LoadKiraShader("Vfx/Kira/Coin", "Fbt/KiraCoin");
                if (shCoin != null)
                    coinMat = new Material(shCoin) { name = "FbtKiraCoinMat", hideFlags = HideFlags.HideAndDontSave };

                var shRibbon = LoadKiraShader("Vfx/Kira/Ribbon", "Fbt/KiraRibbon");
                if (shRibbon != null)
                {
                    ribbonMat = new Material(shRibbon) { name = "FbtKiraRibbonMat", hideFlags = HideFlags.HideAndDontSave };
                    if (texFlowNoise != null) ribbonMat.SetTexture(IdNoiseTex, texFlowNoise);
                }

                var shDet = LoadKiraShader("Vfx/Kira/Detonation", "Fbt/KiraDetonation");
                if (shDet != null)
                {
                    exp01Mat = new Material(shDet) { name = "FbtKiraExp01FlipMat", hideFlags = HideFlags.HideAndDontSave };
                    if (texExp01 != null) exp01Mat.SetTexture(IdMainTex, texExp01);
                    exp02Mat = new Material(shDet) { name = "FbtKiraExp02FlipMat", hideFlags = HideFlags.HideAndDontSave };
                    if (texExp02 != null) exp02Mat.SetTexture(IdMainTex, texExp02);
                }

                var shBubble = LoadKiraShader("Vfx/Kira/Bubble", "Fbt/KiraBubble");
                if (shBubble != null)
                {
                    bubbleMat = new Material(shBubble) { name = "FbtKiraBubbleMat", hideFlags = HideFlags.HideAndDontSave };
                    if (texBtdEye02 != null) bubbleMat.SetTexture(IdIridescenceTex, texBtdEye02);
                }

                var shAccent = LoadKiraShader("Vfx/Kira/Accent", "Fbt/KiraAccent");
                if (shAccent != null)
                {
                    accentMat = new Material(shAccent) { name = "FbtKiraAccentMat", hideFlags = HideFlags.HideAndDontSave };
                    if (texBtdBg != null) accentMat.SetTexture(IdNoiseTex, texBtdBg);
                    if (texBtdEye02 != null) accentMat.SetTexture(IdAuxTex, texBtdEye02);
                }
            }

            if (coinMesh == null) coinMesh = BuildCoinMesh();
            if (sphereMesh == null) sphereMesh = BuildSphereMesh("FbtKiraSphere", 28, 20, 0.5f);
            if (quadXYMesh == null) quadXYMesh = BuildQuadXY("FbtKiraQuadXY", bottomAnchored: false);
            if (groundQuadBottomMesh == null) groundQuadBottomMesh = BuildQuadXY("FbtKiraQuadBottom", bottomAnchored: true);
            if (flatXZCenteredMesh == null) flatXZCenteredMesh = BuildFlatXZCentered("FbtKiraFlatXZ");
            if (railXZMesh == null) railXZMesh = BuildForwardRibbonXZ("FbtKiraRailXZ");

            if (skullSigilMat == null && texSkullInked != null)
                skullSigilMat = CreateKiraSpriteMat("FbtKiraSkullMat", texSkullInked, queueOffset: 49);
            if (strayCatMat == null && texStrayCatInked != null)
                strayCatMat = CreateKiraSpriteMat("FbtKiraStrayCatMat", texStrayCatInked, queueOffset: 38);
            if (swipePlumeMat == null && texSwipePlume != null)
                swipePlumeMat = CreateKiraSpriteMat("FbtKiraSwipePlumeMat", texSwipePlume, queueOffset: 47);
            if (eyeSigilMat == null && texBtdEye01 != null)
                eyeSigilMat = CreateKiraSpriteMat("FbtKiraEyeMat", texBtdEye01, queueOffset: 50);
        }

        static Shader LoadKiraShader(string resourcePath, string shaderName)
        {
            var sh = Resources.Load<Shader>(resourcePath);
            return sh != null ? sh : ViewRuntimeUtils.ResolveShader(null, shaderName);
        }

        // ── Bone Anchors ────────────────────────────────────────────────────

        static CachedRigBones GetBones(Transform root)
        {
            int id = root.GetInstanceID();
            if (boneCache.TryGetValue(id, out var cached))
                return cached;

            var bones = new CachedRigBones();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                if (n == "Hand Right Ref" || (bones.RightHand == null && n.EndsWith(" r hand", System.StringComparison.OrdinalIgnoreCase))) bones.RightHand = t;
                else if (n == "Hand Left Ref" || (bones.LeftHand == null && n.EndsWith(" l hand", System.StringComparison.OrdinalIgnoreCase))) bones.LeftHand = t;
                else if (n == "Chest Ref") bones.Chest = t;
                else if (n == "Head Ref") bones.Head = t;
                else if (bones.RightThumb == null && (n.IndexOf("r finger02", System.StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("r finger01", System.StringComparison.OrdinalIgnoreCase) >= 0)) bones.RightThumb = t;
                else if (bones.Spine1 == null && n.EndsWith(" spine1", System.StringComparison.OrdinalIgnoreCase)) bones.Spine1 = t;
                else if (bones.Spine == null && n.EndsWith(" spine", System.StringComparison.OrdinalIgnoreCase)) bones.Spine = t;
                else if (bones.Pelvis == null && n.EndsWith(" pelvis", System.StringComparison.OrdinalIgnoreCase)) bones.Pelvis = t;

                if (bones.BellyRenderer == null && n.IndexOf("belly", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    var smr = t.GetComponent<SkinnedMeshRenderer>();
                    if (smr != null) bones.BellyRenderer = smr;
                }
            }
            if (boneCache.Count > 64) boneCache.Clear();
            boneCache[id] = bones;
            return bones;
        }

        public static void SetBellyHatchOpen(UnitViews.Entry standEntry, bool open)
        {
            if (standEntry?.Transform == null) return;
            var b = GetBones(standEntry.Transform);
            if (b.BellyRenderer != null)
                b.BellyRenderer.enabled = !open;
        }

        public static Vector3 ResolveBellyPos(UnitViews.Entry standEntry, Unit unit, Vector3 fallbackFwd)
        {
            Vector3 fwd = fallbackFwd.sqrMagnitude > 1e-4f ? fallbackFwd.normalized : Vector3.forward;
            if (standEntry?.Transform != null)
            {
                var b = GetBones(standEntry.Transform);
                if (b.Spine != null && b.Spine1 != null)
                    return Vector3.Lerp(b.Spine.position, b.Spine1.position, 0.42f) + fwd * 0.10f;
                if (b.Spine1 != null)
                    return b.Spine1.position + Vector3.down * 0.08f + fwd * 0.10f;
                if (b.Spine != null)
                    return b.Spine.position + Vector3.up * 0.06f + fwd * 0.10f;
                if (b.Chest != null)
                    return b.Chest.position + Vector3.down * 0.24f + fwd * 0.10f;
                return standEntry.Transform.position + Vector3.up * 0.98f + fwd * 0.12f;
            }
            Vector3 root = unit != null ? WorldScale.ToWorld(unit.Position) : Vector3.zero;
            return root + Vector3.up * 0.98f + fwd * 0.12f;
        }

        public static Vector3 ResolveRightHandPos(UnitViews.Entry e, Unit unit, Vector3 fallbackFwd)
        {
            if (e?.Transform != null)
            {
                var b = GetBones(e.Transform);
                if (b.RightThumb != null) return b.RightThumb.position;
                if (b.RightHand != null) return b.RightHand.position;
            }
            Vector3 root = e?.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
            Vector3 fwd = fallbackFwd.sqrMagnitude > 1e-4f ? fallbackFwd.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            return root + fwd * 0.42f + right * 0.22f + Vector3.up * 1.34f;
        }

        public static Vector3 ResolveLeftHandPos(UnitViews.Entry e, Unit unit, Vector3 fallbackFwd)
        {
            if (e?.Transform != null)
            {
                var b = GetBones(e.Transform);
                if (b.LeftHand != null) return b.LeftHand.position;
            }
            Vector3 root = e?.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
            Vector3 fwd = fallbackFwd.sqrMagnitude > 1e-4f ? fallbackFwd.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            return root + fwd * 0.20f - right * 0.30f + Vector3.up * 1.15f;
        }

        public static Vector3 ResolveShaHeadPos(UnitViews.Entry shaEntry, Vector3 basePos, Vector3 fwd)
        {
            if (shaEntry?.Transform != null)
            {
                var b = GetBones(shaEntry.Transform);
                if (b.Head != null) return b.Head.position;
            }
            return basePos + fwd * 0.24f + Vector3.up * 0.30f;
        }

        // ── Pooled Point Light Flashes ──────────────────────────────────────

        public static void FlashLight(Vector3 worldPos, Color color, float intensity, float range, float duration)
        {
            if (duration <= 0.01f || intensity <= 0.01f) return;
            EnsureLightPool();
            if (lightPoolRoot == null) return;

            int pick = 0;
            float bestScore = -1f;
            for (int i = 0; i < MaxFlashLights; i++)
            {
                if (flashLights[i].Duration <= 0f || flashLights[i].Age >= flashLights[i].Duration)
                {
                    pick = i;
                    break;
                }
                float p = flashLights[i].Age / Mathf.Max(0.01f, flashLights[i].Duration);
                if (p > bestScore)
                {
                    bestScore = p;
                    pick = i;
                }
            }

            ref var slot = ref flashLights[pick];
            if (slot.Light == null) return;
            slot.Light.transform.position = worldPos;
            slot.Light.color = color;
            slot.Light.range = Mathf.Clamp(range, 1.5f, 20f);
            slot.PeakIntensity = Mathf.Clamp(intensity, 0.5f, 24f);
            slot.Age = 0f;
            slot.Duration = duration;
            slot.Light.intensity = slot.PeakIntensity;
            slot.Light.enabled = true;
        }

        public static void StepLights(float dt)
        {
            if (lightPoolRoot == null) return;
            for (int i = 0; i < MaxFlashLights; i++)
            {
                ref var slot = ref flashLights[i];
                if (slot.Light == null) continue;
                if (slot.Duration <= 0f)
                {
                    slot.Light.enabled = false;
                    continue;
                }
                slot.Age += dt;
                if (slot.Age >= slot.Duration)
                {
                    slot.Duration = 0f;
                    slot.Light.enabled = false;
                    continue;
                }
                float u = Mathf.Clamp01(slot.Age / slot.Duration);
                slot.Light.intensity = slot.PeakIntensity * (1f - u) * (1f - u);
                slot.Light.enabled = true;
            }
        }

        static void EnsureLightPool()
        {
            if (lightPoolRoot != null) return;
            lightPoolRoot = new GameObject("FbtKiraFlashLights") { hideFlags = HideFlags.HideAndDontSave };
            for (int i = 0; i < MaxFlashLights; i++)
            {
                var go = new GameObject("KiraFlash_" + i) { hideFlags = HideFlags.HideAndDontSave };
                go.transform.SetParent(lightPoolRoot.transform, false);
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                l.enabled = false;
                flashLights[i] = new FlashLightSlot { Light = l };
            }
        }

        // ── High-Craft Draw Primitives ──────────────────────────────────────

        public static void DrawCoin(
            Vector3 center,
            Quaternion rotation,
            float diameter,
            float charge = 0.20f,
            float flash = 0f,
            float phase = 0f,
            Color? chargeColor = null)
        {
            EnsureSharedAssets();
            if (coinMesh == null || coinMat == null) return;
            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetColor(IdBaseColor, CoinMetalGold);
            mpb.SetColor(IdChargeColor, chargeColor ?? HdrMagenta);
            mpb.SetFloat(IdCharge, charge);
            mpb.SetFloat(IdFlash, flash);
            mpb.SetFloat(IdPhase, phase);
            Graphics.DrawMesh(
                coinMesh,
                Matrix4x4.TRS(center, rotation, Vector3.one * diameter),
                coinMat, 0, previewCameraOverride, 0, mpb, ShadowCastingMode.Off, receiveShadows: false);
        }

        public static void DrawRibbonMesh(Mesh dynamicMesh, float phase, Camera cam = null)
        {
            EnsureSharedAssets();
            if (dynamicMesh == null || ribbonMat == null) return;
            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetFloat(IdPhase, phase);
            mpb.SetFloat(IdIntensity, 1.05f);
            mpb.SetFloat(IdAlpha, 1.0f);
            Graphics.DrawMesh(
                dynamicMesh,
                Matrix4x4.identity,
                ribbonMat, 0, cam ?? previewCameraOverride, 0, mpb, ShadowCastingMode.Off, receiveShadows: false);
        }

        /// <summary>Draws the authentic 32-frame ASBR ground bomb explosion (<c>exp01.png</c> 8×4), anchored at ground bottom.</summary>
        public static void DrawExplosionGround(
            Vector3 groundPos,
            float width,
            float height,
            float age,
            float hdrBoost = 1.65f,
            Color? tint = null)
        {
            EnsureSharedAssets();
            if (exp01Mat == null || groundQuadBottomMesh == null) return;
            var cam = ActiveCamera;
            Vector3 toCam = previewCamPosOverride.HasValue
                ? (previewCamPosOverride.Value - groundPos)
                : (cam != null ? (cam.transform.position - groundPos) : new Vector3(0f, 14f, -9f));
            toCam.y = 0f;
            if (toCam.sqrMagnitude < 1e-4f) toCam = Vector3.back;
            Quaternion upright = Quaternion.LookRotation(-toCam.normalized, Vector3.up) * Quaternion.Euler(-14f, 0f, 0f);

            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetVector(IdBurst, new Vector4(Mathf.Clamp01(age), 8f, 4f, hdrBoost));
            mpb.SetColor(IdBaseColor, tint ?? Color.white);
            Graphics.DrawMesh(
                groundQuadBottomMesh,
                Matrix4x4.TRS(groundPos + Vector3.up * 0.08f, upright, new Vector3(width, height, 1f)),
                exp01Mat, 0, previewCameraOverride, 0, mpb, ShadowCastingMode.Off, receiveShadows: false);
        }

        /// <summary>Draws the authentic 32-frame ASBR spherical air bomb explosion (<c>exp02.png</c> 4×8).</summary>
        public static void DrawExplosionAir(
            Vector3 center,
            float diameter,
            float age,
            float hdrBoost = 2.25f,
            float rollDeg = 0f,
            Color? tint = null)
        {
            EnsureSharedAssets();
            if (exp02Mat == null || quadXYMesh == null) return;
            Quaternion rot = CameraRotation * Quaternion.AngleAxis(rollDeg, Vector3.forward);
            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetVector(IdBurst, new Vector4(Mathf.Clamp01(age), 4f, 8f, hdrBoost));
            mpb.SetColor(IdBaseColor, tint ?? Color.white);
            Graphics.DrawMesh(
                quadXYMesh,
                Matrix4x4.TRS(center, rot, new Vector3(diameter, diameter, 1f)),
                exp02Mat, 0, previewCameraOverride, 0, mpb, ShadowCastingMode.Off, receiveShadows: false);
        }

        public static void DrawBubble3D(
            Vector3 center,
            Vector3 scale,
            Quaternion rot,
            float phase,
            float wobbleAmp,
            float vacuumMix,
            float launchPulse,
            Color baseCol,
            Color? coreCol = null)
        {
            EnsureSharedAssets();
            if (bubbleMat == null || sphereMesh == null || baseCol.a <= 0.004f) return;
            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetColor(IdBaseColor, baseCol);
            mpb.SetColor(IdCoreColor, coreCol ?? HdrMagenta);
            mpb.SetVector(IdBubbleParams, new Vector4(phase, wobbleAmp, vacuumMix, launchPulse));
            Graphics.DrawMesh(
                sphereMesh,
                Matrix4x4.TRS(center, rot, scale),
                bubbleMat, 0, previewCameraOverride, 0, mpb, ShadowCastingMode.Off, receiveShadows: false);
        }

        static void DrawAccentQuad(Mesh mesh, Matrix4x4 matrix, Vector4 accentData, Color primary, Color secondary)
        {
            EnsureSharedAssets();
            if (accentMat == null || mesh == null || primary.a <= 0.003f) return;
            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetVector(IdAccent, accentData);
            mpb.SetColor(IdBaseColor, primary);
            mpb.SetColor(IdSecondColor, secondary);
            Graphics.DrawMesh(mesh, matrix, accentMat, 0, previewCameraOverride, 0, mpb, ShadowCastingMode.Off, receiveShadows: false);
        }

        public static void DrawGlint(Vector3 center, float size, Color color, float roll = 0f, float cover = 0.55f, Color? contrast = null) =>
            DrawAccentQuad(
                quadXYMesh,
                Matrix4x4.TRS(center, CameraRotation * Quaternion.AngleAxis(roll, Vector3.forward), Vector3.one * size),
                new Vector4(0f, 1f, cover, 0f),
                color,
                contrast ?? InkBronze);

        public static void DrawImpact(Vector3 center, float diameter, float age, Color color, float roll = 0f, Color? contrast = null, float cover = 0.72f) =>
            DrawAccentQuad(
                quadXYMesh,
                Matrix4x4.TRS(center, CameraRotation * Quaternion.AngleAxis(roll, Vector3.forward), Vector3.one * diameter),
                new Vector4(1f, Mathf.Clamp01(age), roll, cover),
                color,
                contrast ?? InkPlum);

        public static void DrawGroundRing(
            Vector3 groundPos,
            float radius,
            float innerFrac,
            float notches,
            float phase,
            Color primary,
            Color? contrast = null,
            float yawDeg = 0f)
        {
            if (radius <= 0.01f || primary.a <= 0.003f) return;
            float d = radius * 2f;
            DrawAccentQuad(
                flatXZCenteredMesh,
                Matrix4x4.TRS(groundPos, Quaternion.Euler(0f, yawDeg, 0f), new Vector3(d, 1f, d)),
                new Vector4(2f, innerFrac, notches, phase),
                primary,
                contrast ?? InkPlum);
        }

        public static void DrawShockRing3D(
            Vector3 center,
            Quaternion rot,
            float radius,
            float innerFrac,
            float phase,
            Color primary,
            Color? contrast = null)
        {
            if (radius <= 0.01f || primary.a <= 0.003f) return;
            float d = radius * 2f;
            DrawAccentQuad(
                flatXZCenteredMesh,
                Matrix4x4.TRS(center, rot, new Vector3(d, 1f, d)),
                new Vector4(2f, innerFrac, 0f, phase),
                primary,
                contrast ?? InkPlum);
        }

        public static void DrawScorchCrater(
            Vector3 groundPos,
            float radius,
            float age,
            float seed,
            float emberHeat,
            Color emberGold,
            Color emberMagenta)
        {
            if (radius <= 0.05f || age >= 1f) return;
            float d = radius * 2f;
            DrawAccentQuad(
                flatXZCenteredMesh,
                Matrix4x4.TRS(groundPos + Vector3.up * 0.025f, Quaternion.Euler(0f, seed * 37f, 0f), new Vector3(d, 1f, d)),
                new Vector4(3f, Mathf.Clamp01(age), seed, emberHeat),
                emberGold,
                emberMagenta);
        }

        public static void DrawVectorRail(
            Vector3 start,
            Vector3 end,
            float width,
            float phase,
            float urgency,
            Color primary,
            Color secondary)
        {
            Vector3 delta = end - start;
            float len = delta.magnitude;
            if (len < 0.05f || primary.a <= 0.003f) return;
            Quaternion rot = Quaternion.LookRotation(delta / len, Vector3.up);
            DrawAccentQuad(
                railXZMesh,
                Matrix4x4.TRS(start, rot, new Vector3(width, 1f, len)),
                new Vector4(4f, len, phase, urgency),
                primary,
                secondary);
        }

        public static void DrawFateClock(
            Vector3 groundPos,
            float radius,
            float turn,
            float phase,
            Color goldCol,
            Color sweepCol)
        {
            float d = radius * 2f;
            DrawAccentQuad(
                flatXZCenteredMesh,
                Matrix4x4.TRS(groundPos, Quaternion.identity, new Vector3(d, 1f, d)),
                new Vector4(5f, turn, 0f, phase),
                goldCol,
                sweepCol);
        }

        public static void DrawTimeVortex(
            Vector3 center,
            Quaternion rot,
            float diameter,
            float spinTurn,
            float phase,
            Color goldCol,
            Color violetCol)
        {
            DrawAccentQuad(
                flatXZCenteredMesh,
                Matrix4x4.TRS(center, rot, new Vector3(diameter, 1f, diameter)),
                new Vector4(5f, spinTurn, 1f, phase),
                goldCol,
                violetCol);
        }

        public static void DrawStreak(Vector3 head, Vector3 tail, float width, Color color, Color? contrast = null, float cover = 0.65f)
        {
            Vector3 axis = head - tail;
            float length = axis.magnitude;
            if (length < 0.002f || color.a <= 0.003f) return;
            Vector3 dir = axis / length;
            Vector3 mid = (head + tail) * 0.5f;
            Vector3 viewDir = CameraPosition - mid;
            Vector3 normal = viewDir.sqrMagnitude > 1e-4f
                ? Vector3.Cross(dir, viewDir.normalized)
                : Vector3.Cross(dir, CameraRotation * Vector3.forward);
            if (normal.sqrMagnitude < 1e-5f) normal = Vector3.Cross(dir, Vector3.up);
            if (normal.sqrMagnitude < 1e-5f) normal = Vector3.Cross(dir, Vector3.right);
            if (normal.sqrMagnitude < 1e-5f) return;
            normal.Normalize();
            Vector3 fwd = Vector3.Cross(dir, normal);
            if (fwd.sqrMagnitude < 1e-5f) return;
            var rotation = Quaternion.LookRotation(fwd.normalized, normal);
            DrawAccentQuad(
                quadXYMesh,
                Matrix4x4.TRS(mid, rotation, new Vector3(length, width, 1f)),
                new Vector4(6f, 1f, cover, 0f),
                color,
                contrast ?? InkPlum);
        }

        public static void DrawGroundShadow(Vector3 groundPos, float radius, float alpha)
        {
            if (radius <= 0.01f || alpha <= 0.003f) return;
            float d = radius * 2f;
            DrawAccentQuad(
                flatXZCenteredMesh,
                Matrix4x4.TRS(groundPos + Vector3.up * 0.022f, Quaternion.identity, new Vector3(d, 1f, d)),
                new Vector4(7f, 0.72f, 0f, 0f),
                new Color(0.03f, 0.015f, 0.045f, alpha),
                Color.black);
        }

        public static void DrawGroundCaustic(Vector3 groundPos, float radius, Color tint)
        {
            if (radius <= 0.01f || tint.a <= 0.003f) return;
            float d = radius * 2f;
            DrawAccentQuad(
                flatXZCenteredMesh,
                Matrix4x4.TRS(groundPos + Vector3.up * 0.030f, Quaternion.identity, new Vector3(d, 1f, d)),
                new Vector4(7f, 0.65f, 1f, 0f),
                tint,
                InkIndigo);
        }

        public static void DrawSkullSigil(Vector3 center, Quaternion rot, float size, Color color, Color? glowColor = null)
        {
            EnsureSharedAssets();
            if (skullSigilMat == null || quadXYMesh == null || color.a <= 0.003f) return;
            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetColor(IdBaseColor, color);
            mpb.SetColor(IdColor, color);
            if (glowColor.HasValue)
                mpb.SetColor(IdGlowColor, glowColor.Value);
            Graphics.DrawMesh(
                quadXYMesh,
                Matrix4x4.TRS(center, rot, new Vector3(size, size, 1f)),
                skullSigilMat, 0, previewCameraOverride, 0, mpb, ShadowCastingMode.Off, receiveShadows: false);
        }

        public static void DrawBombMarkAura(
            Vector3 center,
            Quaternion rot,
            float size,
            float pulse,
            float phase,
            float urgency,
            Color innerColor,
            Color outerColor)
        {
            if (size <= 0.01f || innerColor.a <= 0.003f) return;
            DrawAccentQuad(
                quadXYMesh,
                Matrix4x4.TRS(center, rot, new Vector3(size, size, 1f)),
                new Vector4(8f, Mathf.Clamp01(pulse), phase, Mathf.Clamp01(urgency)),
                innerColor,
                outerColor);
        }

        public static void DrawGlowingBombMark(
            Vector3 center,
            Quaternion rot,
            float size,
            Color sigilColor,
            Color glowInner,
            Color glowOuter,
            float pulse,
            float phase,
            float urgency = 0f,
            float auraScale = 1.62f,
            float rimGlowStrength = 0.82f)
        {
            if (size <= 0.01f || sigilColor.a <= 0.003f) return;
            Vector3 backOffset = rot * Vector3.forward * 0.04f;
            var auraInner = glowInner;
            auraInner.a = sigilColor.a;
            DrawBombMarkAura(center + backOffset, rot, size * auraScale, pulse, phase, urgency, auraInner, glowOuter);

            var rimGlow = glowInner;
            rimGlow.a = Mathf.Clamp01(rimGlowStrength);
            DrawSkullSigil(center, rot, size, sigilColor, rimGlow);
        }

        public static void DrawStrayCat(Vector3 center, Quaternion rot, float size, Color color)
        {
            EnsureSharedAssets();
            if (strayCatMat == null || quadXYMesh == null || color.a <= 0.003f) return;
            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetColor(IdBaseColor, color);
            mpb.SetColor(IdColor, color);
            Graphics.DrawMesh(
                quadXYMesh,
                Matrix4x4.TRS(center, rot, new Vector3(size, size, 1f)),
                strayCatMat, 0, previewCameraOverride, 0, mpb, ShadowCastingMode.Off, receiveShadows: false);
        }

        public static void DrawSwipePlume(Vector3 center, Quaternion rot, Vector3 scale, Color color)
        {
            EnsureSharedAssets();
            if (swipePlumeMat == null || quadXYMesh == null || color.a <= 0.003f) return;
            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetColor(IdBaseColor, color);
            mpb.SetColor(IdColor, color);
            Graphics.DrawMesh(
                quadXYMesh,
                Matrix4x4.TRS(center, rot, scale),
                swipePlumeMat, 0, previewCameraOverride, 0, mpb, ShadowCastingMode.Off, receiveShadows: false);
        }

        public static void DrawEyeSigil(Vector3 center, Quaternion rot, float size, Color color)
        {
            EnsureSharedAssets();
            if (eyeSigilMat == null || quadXYMesh == null || color.a <= 0.003f) return;
            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetColor(IdBaseColor, color);
            mpb.SetColor(IdColor, color);
            Graphics.DrawMesh(
                quadXYMesh,
                Matrix4x4.TRS(center, rot, new Vector3(size, size, 1f)),
                eyeSigilMat, 0, previewCameraOverride, 0, mpb, ShadowCastingMode.Off, receiveShadows: false);
        }

        public static VfxPlayer.Effect SpawnVpcf(UnitViews owner, string path, Unit clockOwner, Vector3 pos, Quaternion rot, float duration, float uniformScale)
        {
            if (owner == null || string.IsNullOrEmpty(path)) return null;
            var fx = owner.SpawnTimed(path, clockOwner, -1, null, duration, pos, rot, destroyImmediate: false);
            fx?.SetUniformScale(uniformScale);
            return fx;
        }

        // ── Procedural Meshes & High-Craft Textures ─────────────────────────

        static Material CreateKiraSpriteMat(string name, Texture2D tex, int queueOffset)
        {
            var sh = LoadKiraShader("Vfx/Kira/Sprite", "Fbt/KiraSprite");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            var mat = new Material(sh)
            {
                name = name,
                hideFlags = HideFlags.HideAndDontSave,
                renderQueue = (int)RenderQueue.Transparent + queueOffset,
            };
            if (tex != null && mat.HasProperty(IdMainTex))
                mat.SetTexture(IdMainTex, tex);
            return mat;
        }

        /// <summary>Seamless 128×128 tileable FBM streak noise texture for <c>Fbt/KiraRibbon</c>.</summary>
        static Texture2D BuildTileableFlowNoiseTexture()
        {
            const int S = 128;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, true)
            {
                name = "FbtKiraFlowNoise",
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            {
                float fy = y / (float)S;
                for (int x = 0; x < S; x++)
                {
                    float fx = x / (float)S;
                    float n = TileNoise(fx, fy, 4, 11) * 0.50f
                            + TileNoise(fx, fy, 8, 29) * 0.30f
                            + TileNoise(fx, fy, 16, 61) * 0.20f;
                    float streak = TileNoise(fx, fy, 3, 73) * 0.45f
                                 + TileNoise(fx * 2f, fy * 6f, 4, 101) * 0.55f;
                    byte nr = (byte)Mathf.RoundToInt(Mathf.Clamp01(n) * 255f);
                    byte ng = (byte)Mathf.RoundToInt(Mathf.Clamp01(streak) * 255f);
                    px[y * S + x] = new Color32(nr, ng, nr, 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        static float TileNoise(float u, float v, int period, int seed)
        {
            float px = u * period;
            float py = v * period;
            int x0 = Mathf.FloorToInt(px);
            int y0 = Mathf.FloorToInt(py);
            float tx = px - x0;
            float ty = py - y0;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            int x1 = (x0 + 1) % period;
            int y1 = (y0 + 1) % period;
            x0 = ((x0 % period) + period) % period;
            y0 = ((y0 % period) + period) % period;

            float a = Hash2D(x0, y0, seed);
            float b = Hash2D(x1, y0, seed);
            float c = Hash2D(x0, y1, seed);
            float d = Hash2D(x1, y1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
        }

        static float Hash2D(int x, int y, int seed)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0x00FFFFFFu) / 16777216f;
        }

        /// <summary>High-contrast 256×256 inked JoJo Part 4 Stray Cat (Tama) face &amp; petal collar peeking out of Killer Queen's open stomach.</summary>
        static Texture2D BuildInkedStrayCatTexture()
        {
            const int S = 256;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, true)
            {
                name = "FbtKiraInkedStrayCat",
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color32[S * S];
            Color inkCol = new Color(0.06f, 0.05f, 0.10f, 1f);
            Color petalOuter = new Color(0.20f, 0.44f, 0.56f, 1f);
            Color petalInner = new Color(0.42f, 0.72f, 0.74f, 1f);
            Color skinCream = new Color(0.80f, 0.86f, 0.76f, 1f);
            Color skinShade = new Color(0.46f, 0.58f, 0.50f, 1f);
            Color earInner = new Color(0.30f, 0.54f, 0.52f, 1f);
            Color eyeGold = new Color(0.95f, 0.84f, 0.22f, 1f);
            Color eyeLime = new Color(0.56f, 0.86f, 0.28f, 1f);

            for (int y = 0; y < S; y++)
            {
                float ny = (y / (float)(S - 1)) * 2f - 1f;
                for (int x = 0; x < S; x++)
                {
                    float nx = (x / (float)(S - 1)) * 2f - 1f;
                    float ax = Mathf.Abs(nx);
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float ang = Mathf.Atan2(ny, nx);

                    // 7 pointed flower petals forming Stray Cat's iconic mane/collar.
                    float petalWave = 0.5f + 0.5f * Mathf.Cos(ang * 7f + 0.45f);
                    float petalReach = 0.58f + 0.34f * Mathf.Pow(petalWave, 0.68f);
                    float petalD = r - petalReach;

                    // Round feline plant head + twin pointed cat ears.
                    float headD = Vector2.Distance(new Vector2(nx * 1.02f, (ny + 0.05f) * 1.12f), Vector2.zero) - 0.48f;
                    float ex = ax - 0.30f;
                    float ey = ny - 0.36f;
                    float earD = Mathf.Max(Mathf.Max(Mathf.Abs(ex) * 1.25f + ey * 0.65f - 0.24f, -ey - 0.16f), ey - 0.36f);
                    float earInD = Mathf.Max(Mathf.Max(Mathf.Abs(ex) * 1.40f + ey * 0.68f - 0.14f, -ey - 0.08f), ey - 0.24f);
                    float faceD = Mathf.Min(headD, earD);

                    float outerD = Mathf.Min(petalD, faceD);
                    float alpha = Mathf.Clamp01((0.055f - outerD) * 26f);
                    if (alpha <= 0.004f)
                    {
                        px[y * S + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    // Petal shading with dark ribbed ink creases between petals.
                    float petalFill = Mathf.Clamp01((-0.020f - petalD) * 28f);
                    float petalCrease = Mathf.Clamp01((petalWave - 0.06f) * 6.5f);
                    float petalGrad = Mathf.Clamp01((r - 0.44f) / 0.46f);
                    Color col = Color.Lerp(inkCol, Color.Lerp(petalInner, petalOuter, petalGrad), petalFill * petalCrease);

                    // Head & ear fill over petals with crisp Araki ink border.
                    float headInk = Mathf.Clamp01((0.048f - faceD) * 32f);
                    float headFill = Mathf.Clamp01((-0.015f - faceD) * 34f);
                    if (headInk > 0.01f)
                    {
                        float shade = Mathf.Clamp01(0.42f + 0.58f * (ny * 0.65f - nx * 0.22f + 0.35f));
                        Color faceCol = Color.Lerp(skinShade, skinCream, shade);
                        if (earInD < 0f && headD > 0.01f)
                            faceCol = Color.Lerp(faceCol, earInner, Mathf.Clamp01(-earInD * 22f));
                        col = Color.Lerp(col, Color.Lerp(inkCol, faceCol, headFill), headInk);
                    }

                    // Large slanted feline eyes with slit pupils and crisp white catchlights.
                    float eyeY = ny - (0.04f + (ax - 0.21f) * 0.22f);
                    float eyeD = Vector2.Distance(new Vector2((ax - 0.21f) * 1.12f, eyeY * 1.48f), Vector2.zero) - 0.145f;
                    if (eyeD < 0.036f && headFill > 0.4f)
                    {
                        float eyeInk = Mathf.Clamp01((0.036f - eyeD) * 38f);
                        float eyeIn = Mathf.Clamp01((-0.008f - eyeD) * 42f);
                        Color iris = Color.Lerp(eyeLime, eyeGold, Mathf.Clamp01(0.5f + eyeY * 3.5f));
                        float pupil = Mathf.Clamp01((0.032f - Mathf.Abs(ax - 0.21f)) * 45f) * Mathf.Clamp01((0.088f - Mathf.Abs(eyeY)) * 35f);
                        iris = Color.Lerp(iris, inkCol, pupil);
                        float glint = Mathf.Clamp01((0.034f - Vector2.Distance(new Vector2(ax - 0.175f, eyeY - 0.036f), Vector2.zero)) * 55f);
                        iris = Color.Lerp(iris, Color.white, glint);
                        col = Color.Lerp(col, Color.Lerp(inkCol, iris, eyeIn), eyeInk);
                    }

                    // Tiny cat nose & round "o" puffing mouth ready to spit an air bomb.
                    float noseD = Mathf.Max(ax * 2.1f + (ny + 0.15f) * 1.1f - 0.11f, -(ny + 0.20f));
                    if (noseD < 0.01f && headFill > 0.4f)
                        col = Color.Lerp(col, inkCol, Mathf.Clamp01((0.01f - noseD) * 40f));

                    float mouthD = Vector2.Distance(new Vector2(nx * 1.25f, (ny + 0.28f) * 1.15f), Vector2.zero) - 0.082f;
                    if (mouthD < 0.026f && headFill > 0.4f)
                    {
                        float mInk = Mathf.Clamp01((0.026f - mouthD) * 42f);
                        float mIn = Mathf.Clamp01((-0.010f - mouthD) * 42f);
                        Color mouthInside = new Color(0.32f, 0.78f, 0.88f, 1f);
                        col = Color.Lerp(col, Color.Lerp(inkCol, mouthInside, mIn), mInk);
                    }

                    px[y * S + x] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(col.r) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(col.g) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(col.b) * 255f),
                        (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        /// <summary>
        /// High-craft 48-segment 3D minted coin mesh with recessed faces, raised beveled lips, milled edge,
        /// and UV0 = (faceX -1..1, faceY -1..1, zone 0=field/0.5=rim/1=edge, edgeAngle 0..1) for <c>Fbt/KiraCoin</c>.
        /// </summary>
        static Mesh BuildCoinMesh()
        {
            const int segments = 48;
            // Slightly thicker profile (total height ~0.16 of diameter) so the milled gold rim gleams richly from 55 deg!
            float[] radius = { 0f, 0.385f, 0.420f, 0.470f, 0.500f, 0.500f, 0.470f, 0.420f, 0.385f, 0f };
            float[] height = { 0.056f, 0.056f, 0.078f, 0.078f, 0.050f, -0.050f, -0.078f, -0.078f, -0.056f, -0.056f };
            float[] zone =   { 0.00f,  0.00f,  0.48f,  0.52f,  0.96f,   0.96f,   0.52f,   0.48f,   0.00f,  0.00f };

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv0 = new List<Vector4>();
            var triangles = new List<int>();

            for (int j = 0; j < radius.Length - 1; j++)
            {
                int first = vertices.Count;
                float dy = height[j] - height[j + 1];
                float dr = radius[j + 1] - radius[j];
                bool isBottom = (height[j] + height[j + 1]) < 0f;
                float faceSign = isBottom ? -1f : 1f;

                for (int k = 0; k <= segments; k++)
                {
                    float frac = k / (float)segments;
                    float a = frac * (2f * Mathf.PI);
                    float ca = Mathf.Cos(a);
                    float sa = Mathf.Sin(a);
                    var radial = new Vector3(ca, 0f, sa);
                    var n = (radial * dy + Vector3.up * dr).normalized;

                    float r0 = radius[j];
                    float r1 = radius[j + 1];
                    vertices.Add(radial * r0 + Vector3.up * height[j]);
                    vertices.Add(radial * r1 + Vector3.up * height[j + 1]);
                    normals.Add(n);
                    normals.Add(n);

                    float scaleFace = 1f / 0.385f;
                    uv0.Add(new Vector4(ca * r0 * scaleFace * faceSign, sa * r0 * scaleFace, zone[j], frac));
                    uv0.Add(new Vector4(ca * r1 * scaleFace * faceSign, sa * r1 * scaleFace, zone[j + 1], frac));

                    if (k == segments) continue;
                    int v = first + k * 2;
                    if (r0 > 0f)
                    {
                        triangles.Add(v);
                        triangles.Add(v + 2);
                        triangles.Add(v + 1);
                    }
                    if (r1 > 0f)
                    {
                        triangles.Add(v + 1);
                        triangles.Add(v + 2);
                        triangles.Add(v + 3);
                    }
                }
            }

            var mesh = new Mesh { name = "FbtKiraMintedCoin", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv0);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh BuildQuadXY(string name, bool bottomAnchored)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            float y0 = bottomAnchored ? 0.0f : -0.5f;
            float y1 = bottomAnchored ? 1.0f :  0.5f;
            m.vertices = new[]
            {
                new Vector3(-0.5f, y0, 0f),
                new Vector3( 0.5f, y0, 0f),
                new Vector3( 0.5f, y1, 0f),
                new Vector3(-0.5f, y1, 0f),
            };
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildFlatXZCentered(string name)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f,  0.5f),
                new Vector3(-0.5f, 0f,  0.5f),
            };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildForwardRibbonXZ(string name)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.vertices = new[]
            {
                new Vector3(-0.5f, 0f, 0f),
                new Vector3( 0.5f, 0f, 0f),
                new Vector3( 0.5f, 0f, 1f),
                new Vector3(-0.5f, 0f, 1f),
            };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildSphereMesh(string name, int lonSegs, int latSegs, float radius)
        {
            var verts = new Vector3[(lonSegs + 1) * (latSegs + 1)];
            var norms = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var tris = new int[lonSegs * latSegs * 6];
            int vi = 0;
            for (int lat = 0; lat <= latSegs; lat++)
            {
                float v = lat / (float)latSegs;
                float phi = v * Mathf.PI;
                float sp = Mathf.Sin(phi), cp = Mathf.Cos(phi);
                for (int lon = 0; lon <= lonSegs; lon++)
                {
                    float u = lon / (float)lonSegs;
                    float theta = u * Mathf.PI * 2f;
                    var dir = new Vector3(sp * Mathf.Cos(theta), cp, sp * Mathf.Sin(theta));
                    norms[vi] = dir;
                    uvs[vi] = new Vector2(u, v);
                    verts[vi++] = dir * radius;
                }
            }
            int ti = 0, stride = lonSegs + 1;
            for (int lat = 0; lat < latSegs; lat++)
            {
                for (int lon = 0; lon < lonSegs; lon++)
                {
                    int a = lat * stride + lon, b = a + stride;
                    tris[ti++] = a; tris[ti++] = a + 1; tris[ti++] = b;
                    tris[ti++] = a + 1; tris[ti++] = b + 1; tris[ti++] = b;
                }
            }
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }
    }
}
