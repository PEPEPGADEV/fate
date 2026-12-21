using System;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Fbt.View
{
    /// <summary>
    /// Authentic 1-to-1 JoJo ASBR (<c>4kwk01ghh1</c>) 3D Bites the Dust cinematic theater for Blonde Yoshikage Kira.
    /// Drives the transplanted ASBR timeline (<c>kira_btd_cinema.fbx</c> + <c>btd_cinema_meta.bytes</c>):
    /// <list type="number">
    ///   <item>0.00–1.05 s (<c>4kwk01ghh1_cut</c>): Blonde Kira dramatic turn, outstretched hand &amp; eye zoom → Killer Queen bursts out.</item>
    ///   <item>1.05–2.05 s (<c>4kwk01ghh1_atk</c> f32..126): Inside the victim's eye (<c>btd_eye01</c> circular iris + <c>btd_eye02</c> cornea + real ASBR <c>4klq01mini</c> crouching in the pupil) + shattering anime glass cracks.</item>
    ///   <item>2.05–3.05 s (<c>4kwk01ghh1_atk</c> f131..190): Victim hero staggered → Killer Queen lunges straight into the lens clicking the detonator (<c>S_kira</c>).</item>
    ///   <item>3.05–3.75 s (<c>4kwk01ghh1_atk</c> f191..205): True 3D volumetric ASBR explosion (<c>Fbt/KiraShaBlast</c> plasma core + shock dome + real <c>btd_exp00/03/04</c> + <c>exp01/02</c> + molten shards) obliterating the victim.</item>
    ///   <item>3.75–6.15 s (<c>4kwk01ghh1_atk</c> f206..408): Reverse-imploding explosion → real ASBR 90m 3D swirling cosmic tunnel (<c>BtdTunnelMesh</c> with <c>btd_bg01</c>+<c>btd_bg02</c>) + pitch-black deep-space Universe Dome with Spiral Galaxies &amp; pinpoint stars while Blonde Kira &amp; Killer Queen tumble backward, lean back in ecstasy, click the switch, and free-fall arms-wide into the cosmos!</item>
    ///   <item>6.15–6.80 s (<c>4kwk01ghh1_atk_e</c>): Crisp white-violet temporal snap → Blonde Kira spreading arms wide in triumph → seamless return veil to rewound Fuyuki.</item>
    /// </list>
    /// </summary>
    internal sealed class KiraBtdCinematicView
    {
        internal static readonly Vector3 StageOrigin = new Vector3(0f, -240f, 0f);

        const float CutPartEnd = 1.05f;
        const float EyePartEnd = 2.05f;
        const float LungeClickTime = 2.86f;
        const float LungePartEnd = 3.05f;
        const float BlastPartEnd = 3.75f;
        const float ReverseImplodeEnd = 4.28f;
        const float CosmosPartEnd = 6.15f;
        const float PostRewindVeilDuration = 0.42f;
        const float FbxFrameRate = 30f;

        const byte VisKira = 1;
        const byte VisStand = 2;
        const byte VisMini = 4;
        const byte VisVictim = 8;
        const byte VisTunnel = 16;
        const byte VisSpeedlines = 64;

        static readonly int IdBgTex = Shader.PropertyToID("_BgTex");
        static readonly int IdBg2Tex = Shader.PropertyToID("_Bg2Tex");
        static readonly int IdStarTex = Shader.PropertyToID("_StarTex");
        static readonly int IdCosmosParams = Shader.PropertyToID("_CosmosParams");
        static readonly int IdTunnelAxis = Shader.PropertyToID("_TunnelAxis");
        static readonly int IdFlashColor = Shader.PropertyToID("_FlashColor");

        static readonly int IdEyeTex = Shader.PropertyToID("_EyeTex");
        static readonly int IdFlowTex = Shader.PropertyToID("_FlowTex");
        static readonly int IdParams = Shader.PropertyToID("_Params");
        static readonly int IdColorA = Shader.PropertyToID("_ColorA");
        static readonly int IdColorB = Shader.PropertyToID("_ColorB");
        static readonly int IdGridParams = Shader.PropertyToID("_GridParams");
        static readonly int IdZTest = Shader.PropertyToID("_ZTest");

        static readonly int IdBlastParams = Shader.PropertyToID("_BlastParams");
        static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int IdSecondColor = Shader.PropertyToID("_SecondColor");
        static readonly int IdInkColor = Shader.PropertyToID("_InkColor");

        static bool sharedLoaded;
        static bool reloadHooked;
        static GameObject cinemaFbxPrefab;
        static float[] metaVfov;
        static byte[] metaVisMask;

        static Material cosmosDomeMat;
        static Material tunnelMat;
        static Material speedlineMat;
        static Material eyeApertureMat;
        static Material crackOverlayMat;
        static Material flashVeilMat;
        static Material btdExp00Mat;
        static Material btdExp03Mat;
        static Material shaBlastMat;

        static Mesh domeSphereMesh;
        static Mesh unitQuadMesh;
        static Mesh hemisphereMesh;
        static Mesh shardMesh;

        static Texture2D texBg01;
        static Texture2D texBg02;
        static Texture2D texDust01;
        static Texture2D texEye01;
        static Texture2D texEye02;
        static Texture2D texExp00;
        static Texture2D texExp03;

        // Pooled theater hierarchy (disabled when idle, destroyed cleanly on Dispose).
        GameObject theaterRoot;
        GameObject cinemaInstance;
        Animation cinemaAnim;
        AnimationClip cinemaClip;

        SkinnedMeshRenderer[] kiraRenderers;
        SkinnedMeshRenderer[] standRenderers;
        GameObject miniKqNode;
        GameObject tunnelNode;
        Transform camPosTr;
        Transform camTargetTr;
        Transform camUpTr;
        Transform victimRootTr;

        MeshRenderer cosmosDomeRenderer;
        MeshRenderer tunnelRenderer;
        Transform eyeOverlayTr;
        MeshRenderer eyeOverlayRenderer;
        Transform crackOverlayTr;
        MeshRenderer crackOverlayRenderer;
        Transform flashVeilTr;
        MeshRenderer flashVeilRenderer;

        Light keyLight;
        Light rimLight;
        Light faceFillLight;
        Light blastLight;

        GameObject victimRoot;
        Animation victimAnim;
        string victimLoadout;
        bool victimSwappedMats;

        MaterialPropertyBlock cosmosMpb;
        MaterialPropertyBlock tunnelMpb;
        MaterialPropertyBlock eyeMpb;
        MaterialPropertyBlock crackMpb;
        MaterialPropertyBlock veilMpb;
        MaterialPropertyBlock blastMpb;

        bool theaterActive;
        int lastCutSegment = -1;
        float lastAppliedElapsed = -1f;
        float postRewindVeilRemaining;
        int audioBeatMask;
        bool katakanaCutFired;
        bool katakanaBlastFired;

        readonly BrunoKatakanaVfx katakana;

        public bool IsTheaterActive => theaterActive;

        public KiraBtdCinematicView(BrunoKatakanaVfx katakana)
        {
            this.katakana = katakana;
        }

        public static void PrewarmAssets()
        {
            EnsureSharedAssets();
            if (cosmosDomeMat != null) VfxPlayer.EnqueueMaterialWarmup(cosmosDomeMat);
            if (tunnelMat != null) VfxPlayer.EnqueueMaterialWarmup(tunnelMat);
            if (eyeApertureMat != null) VfxPlayer.EnqueueMaterialWarmup(eyeApertureMat);
            if (crackOverlayMat != null) VfxPlayer.EnqueueMaterialWarmup(crackOverlayMat);
            if (flashVeilMat != null) VfxPlayer.EnqueueMaterialWarmup(flashVeilMat);
            if (btdExp00Mat != null) VfxPlayer.EnqueueMaterialWarmup(btdExp00Mat);
            if (shaBlastMat != null) VfxPlayer.EnqueueMaterialWarmup(shaBlastMat);
        }

        public static void DisposeSharedAssets()
        {
            sharedLoaded = false;
            cinemaFbxPrefab = null;
            metaVfov = null;
            metaVisMask = null;
            ViewRuntimeUtils.DestroySafe(ref cosmosDomeMat);
            ViewRuntimeUtils.DestroySafe(ref tunnelMat);
            ViewRuntimeUtils.DestroySafe(ref eyeApertureMat);
            ViewRuntimeUtils.DestroySafe(ref crackOverlayMat);
            ViewRuntimeUtils.DestroySafe(ref flashVeilMat);
            ViewRuntimeUtils.DestroySafe(ref btdExp00Mat);
            ViewRuntimeUtils.DestroySafe(ref btdExp03Mat);
            ViewRuntimeUtils.DestroySafe(ref shaBlastMat);
            ViewRuntimeUtils.DestroySafe(ref domeSphereMesh);
            ViewRuntimeUtils.DestroySafe(ref unitQuadMesh);
            ViewRuntimeUtils.DestroySafe(ref hemisphereMesh);
            ViewRuntimeUtils.DestroySafe(ref shardMesh);
            texBg01 = texBg02 = texDust01 = texEye01 = texEye02 = texExp00 = texExp03 = null;
        }

        static void HookReload()
        {
            if (reloadHooked) return;
            reloadHooked = true;
#if UNITY_EDITOR
            AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
#endif
        }

        static void EnsureSharedAssets()
        {
            HookReload();
            if (texBg01 == null) texBg01 = HudAssets.LoadTexture("Vfx/Kira/btd_bg01");
            if (texBg02 == null) texBg02 = HudAssets.LoadTexture("Vfx/Kira/btd_bg02");
            if (texDust01 == null) texDust01 = HudAssets.LoadTexture("Vfx/Kira/btd_dust01") ?? HudAssets.LoadTexture("Vfx/Kira/dust01");
            if (texEye01 == null) texEye01 = HudAssets.LoadTexture("Vfx/Kira/btd_eye01");
            if (texEye02 == null) texEye02 = HudAssets.LoadTexture("Vfx/Kira/btd_eye02");
            if (texExp00 == null) texExp00 = HudAssets.LoadTexture("Vfx/Kira/btd_exp00");
            if (texExp03 == null) texExp03 = HudAssets.LoadTexture("Vfx/Kira/btd_exp03");
            if (cinemaFbxPrefab == null) cinemaFbxPrefab = Resources.Load<GameObject>("Vfx/Kira/kira_btd_cinema");

            if (metaVfov == null)
            {
                var ta = Resources.Load<TextAsset>("Vfx/Kira/btd_cinema_meta");
                if (ta != null && ta.bytes != null && ta.bytes.Length >= 4)
                {
                    byte[] raw = ta.bytes;
                    int count = BitConverter.ToInt32(raw, 0);
                    if (count > 0 && raw.Length >= 4 + count * 5)
                    {
                        metaVfov = new float[count];
                        metaVisMask = new byte[count];
                        int off = 4;
                        for (int i = 0; i < count; i++)
                        {
                            metaVfov[i] = BitConverter.ToSingle(raw, off);
                            metaVisMask[i] = raw[off + 4];
                            off += 5;
                        }
                    }
                }
            }

            if (!sharedLoaded)
            {
                sharedLoaded = true;
                var shCosmos = Resources.Load<Shader>("Vfx/Kira/BtdCosmos") ?? ViewRuntimeUtils.ResolveShader(null, "Fbt/KiraBtdCosmos");
                if (shCosmos != null)
                {
                    cosmosDomeMat = new Material(shCosmos) { name = "FbtBtdCosmosDomeMat", hideFlags = HideFlags.HideAndDontSave, renderQueue = (int)RenderQueue.Background + 50 };
                    if (texBg01 != null) cosmosDomeMat.SetTexture(IdBgTex, texBg01);
                    if (texBg02 != null) cosmosDomeMat.SetTexture(IdBg2Tex, texBg02);
                    if (texDust01 != null) cosmosDomeMat.SetTexture(IdStarTex, texDust01);

                    // Render ASBR 90m tunnel at Background+80 (right over the 1050 Galaxy Dome, strictly BEHIND opaque 2000 characters!)
                    tunnelMat = new Material(shCosmos) { name = "FbtBtdAsbrTunnelMat", hideFlags = HideFlags.HideAndDontSave, renderQueue = (int)RenderQueue.Background + 80 };
                    if (texBg01 != null) tunnelMat.SetTexture(IdBgTex, texBg01);
                    if (texBg02 != null) tunnelMat.SetTexture(IdBg2Tex, texBg02);
                    if (texDust01 != null) tunnelMat.SetTexture(IdStarTex, texDust01);
                }

                var shPortal = Resources.Load<Shader>("Vfx/Kira/BtdEyePortal") ?? ViewRuntimeUtils.ResolveShader(null, "Fbt/KiraBtdEyePortal");
                if (shPortal != null)
                {
                    eyeApertureMat = new Material(shPortal) { name = "FbtBtdEyeApertureMat", hideFlags = HideFlags.HideAndDontSave, renderQueue = (int)RenderQueue.Transparent + 80 };
                    if (texEye01 != null) eyeApertureMat.SetTexture(IdEyeTex, texEye01);
                    if (texEye02 != null) eyeApertureMat.SetTexture(IdFlowTex, texEye02);
                    eyeApertureMat.SetFloat(IdZTest, (float)CompareFunction.Always);

                    crackOverlayMat = new Material(shPortal) { name = "FbtBtdCrackOverlayMat", hideFlags = HideFlags.HideAndDontSave, renderQueue = (int)RenderQueue.Transparent + 86 };
                    crackOverlayMat.SetFloat(IdZTest, (float)CompareFunction.Always);

                    flashVeilMat = new Material(shPortal) { name = "FbtBtdFlashVeilMat", hideFlags = HideFlags.HideAndDontSave, renderQueue = (int)RenderQueue.Transparent + 96 };
                    flashVeilMat.SetFloat(IdZTest, (float)CompareFunction.Always);

                    btdExp00Mat = new Material(shPortal) { name = "FbtBtdExp00Mat", hideFlags = HideFlags.HideAndDontSave, renderQueue = (int)RenderQueue.Transparent + 55 };
                    if (texExp00 != null) btdExp00Mat.SetTexture(IdEyeTex, texExp00);
                    btdExp00Mat.SetFloat(IdZTest, (float)CompareFunction.LessEqual);

                    btdExp03Mat = new Material(shPortal) { name = "FbtBtdExp03Mat", hideFlags = HideFlags.HideAndDontSave, renderQueue = (int)RenderQueue.Transparent + 57 };
                    if (texExp03 != null) btdExp03Mat.SetTexture(IdEyeTex, texExp03);
                    btdExp03Mat.SetFloat(IdZTest, (float)CompareFunction.LessEqual);
                }

                var shSha = Resources.Load<Shader>("Vfx/Kira/ShaBlast") ?? ViewRuntimeUtils.ResolveShader(null, "Fbt/KiraShaBlast");
                if (shSha != null)
                {
                    shaBlastMat = new Material(shSha) { name = "FbtBtdShaBlastMat", hideFlags = HideFlags.HideAndDontSave, renderQueue = (int)RenderQueue.Transparent + 52 };
                }
            }

            if (domeSphereMesh == null) domeSphereMesh = BuildDomeSphere("FbtBtdCosmosDome", 40, 24, 95f);
            if (unitQuadMesh == null) unitQuadMesh = BuildUnitQuad("FbtBtdQuad");
            if (hemisphereMesh == null) hemisphereMesh = BuildHemisphere("FbtBtdShockDome", 24, 12);
            if (shardMesh == null) shardMesh = BuildShardMesh("FbtBtdMoltenShard");
        }

        public void BeginPostRewindVeil()
        {
            postRewindVeilRemaining = PostRewindVeilDuration;
        }

        public void ResetPlaybackState()
        {
            lastCutSegment = -1;
            lastAppliedElapsed = -1f;
            audioBeatMask = 0;
            katakanaCutFired = false;
            katakanaBlastFired = false;
            SetTheaterVisible(false);
        }

        public void Clear()
        {
            postRewindVeilRemaining = 0f;
            ResetPlaybackState();
        }

        public void Dispose()
        {
            postRewindVeilRemaining = 0f;
            SetTheaterVisible(false);
            if (victimRoot != null)
            {
                ViewRuntimeUtils.DestroySafe(victimRoot);
                victimRoot = null;
            }
            victimAnim = null;
            victimLoadout = null;
            if (theaterRoot != null)
            {
                ViewRuntimeUtils.DestroySafe(theaterRoot);
                theaterRoot = null;
            }
            cinemaInstance = null;
            cinemaAnim = null;
            cinemaClip = null;
            kiraRenderers = null;
            standRenderers = null;
            miniKqNode = tunnelNode = null;
            camPosTr = camTargetTr = camUpTr = victimRootTr = null;
            cosmosDomeRenderer = tunnelRenderer = null;
            eyeOverlayTr = crackOverlayTr = flashVeilTr = null;
            eyeOverlayRenderer = crackOverlayRenderer = flashVeilRenderer = null;
            keyLight = rimLight = faceFillLight = blastLight = null;
        }

        public void StepAndRender(
            UnitViews owner,
            UnitViews.Entry kiraEntry,
            Simulation world,
            Unit kira,
            KiraCombo combo,
            bool hidden,
            float realDt,
            bool paused)
        {
            bool suppress = owner != null && owner.ShouldSuppressGlobalComboCue(kira, hidden);
            bool inMatch = owner == null || owner.IsMatchCameraEligibleForCinematic();
            bool cinematicActive = !suppress
                && inMatch
                && kira != null
                && kira.IsAlive
                && combo != null
                && combo.Stage == KiraBtdStage.Cinematic;

            if (!cinematicActive)
            {
                if (theaterActive)
                {
                    ResetPlaybackState();
                    if (combo != null && combo.Stage == KiraBtdStage.FateLoop)
                        postRewindVeilRemaining = PostRewindVeilDuration;
                }
                StepPostRewindVeil(realDt, paused);
                return;
            }

            float duration = Mathf.Max(2.0f, combo.CinematicDuration);
            float elapsed = Mathf.Clamp(combo.CinematicElapsed, 0f, duration);
            if (lastAppliedElapsed < 0f || elapsed < lastAppliedElapsed - 0.5f)
            {
                audioBeatMask = 0;
                katakanaCutFired = false;
                katakanaBlastFired = false;
                lastCutSegment = -1;
            }
            lastAppliedElapsed = elapsed;

            string vLoadout = ResolveVictimLoadout(world, combo);
            GameObject kiraPrefab = owner?.ResolveHeroPrefabForCinematic(Loadouts.Kira);
            GameObject standPrefab = owner?.ResolveHeroPrefabForCinematic(Loadouts.KiraStand);
            GameObject victimPrefab = owner?.ResolveHeroPrefabForCinematic(vLoadout);
            EnsureTheaterBuilt(kiraPrefab, standPrefab, victimPrefab, vLoadout);
            SetTheaterVisible(true);

            StepCinematicAudio(owner, kiraEntry, kira, elapsed, paused);

            ApplyStageAtTime(
                elapsed,
                duration,
                StageOrigin,
                forceEditSampling: false,
                out Vector3 camPos,
                out Vector3 lookTarget,
                out float fovDeg,
                out float dutchDeg,
                out int cutId);

            bool hardCut = cutId != lastCutSegment;
            lastCutSegment = cutId;

            owner?.QueueSideComboCamera(new UnitViews.SideComboCamera
            {
                Active = true,
                Position = camPos,
                LookTarget = lookTarget,
                SmoothRate = paused ? 0f : 34f,
                SnapOnEnter = true,
                SnapImmediate = hardCut,
                FieldOfView = fovDeg,
                DutchRollDegrees = dutchDeg,
                FarClipPlane = 220f,
                BlackBackdrop = true,
                HideHud = true,
            });
        }

        void StepPostRewindVeil(float realDt, bool paused)
        {
            if (postRewindVeilRemaining <= 0f) return;
            if (!paused)
                postRewindVeilRemaining = Mathf.Max(0f, postRewindVeilRemaining - realDt);
            if (postRewindVeilRemaining <= 0.001f) return;

            EnsureSharedAssets();
            var cam = Camera.main;
            if (cam == null || flashVeilMat == null || unitQuadMesh == null) return;

            float k = Mathf.Clamp01(postRewindVeilRemaining / PostRewindVeilDuration);
            float alpha = k * k * 0.90f;
            veilMpb ??= new MaterialPropertyBlock();
            veilMpb.Clear();
            veilMpb.SetVector(IdParams, new Vector4(2f, 0.30f, Time.time, alpha));
            veilMpb.SetColor(IdColorA, new Color(1.00f, 0.96f, 0.92f, 1f));
            veilMpb.SetColor(IdColorB, new Color(0.68f, 0.28f, 1.00f, 1f));

            Vector3 pos = cam.transform.position + cam.transform.forward * 0.50f;
            Matrix4x4 mat = Matrix4x4.TRS(pos, cam.transform.rotation, new Vector3(2.8f, 2.0f, 1f));
            Graphics.DrawMesh(unitQuadMesh, mat, flashVeilMat, 0, cam, 0, veilMpb, ShadowCastingMode.Off, receiveShadows: false);
        }

        void StepCinematicAudio(UnitViews owner, UnitViews.Entry kiraEntry, Unit kira, float t, bool paused)
        {
            if (paused || owner == null || kira == null) return;
            Vector3 soundPos = kiraEntry?.Transform != null ? kiraEntry.Transform.position : WorldScale.ToWorld(kira.Position);

            // Beat 0 (0.00s): ASBR Cut-in — Stand appear + "Daisan no bakudan!"
            if ((audioBeatMask & 1) == 0 && t >= 0.00f)
            {
                audioBeatMask |= 1;
                KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxStandAppear, soundPos, kira, 0.92f, spatial: false);
                KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxCoinAlert, soundPos, kira, 0.44f, pitchScale: 0.85f, spatial: false);
                KiraAudioBank.PlayPositional(owner, KiraAudioBank.VoiceGBtdImplant, soundPos, kira, 1.00f, spatial: false);
            }

            // Beat 1 (1.30s): Inside the eye — "Bites za Dusto!"
            if ((audioBeatMask & 2) == 0 && t >= 1.30f)
            {
                audioBeatMask |= 2;
                KiraAudioBank.PlayPositional(owner, KiraAudioBank.VoiceGBtdName, soundPos, kira, 1.02f, spatial: false);
            }

            // Beat 2 (1.82s): Eye cracks ripping across vision!
            if ((audioBeatMask & 4) == 0 && t >= 1.80f)
            {
                audioBeatMask |= 4;
                KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxChainImpact, soundPos, kira, 0.65f, pitchScale: 1.55f, spatial: false);
                FollowCamera.Shake(3.2f, 0.14f);
            }

            // Beat 3 (2.84s): Killer Queen lunge click (S_kira)!
            if ((audioBeatMask & 8) == 0 && t >= LungeClickTime - 0.02f)
            {
                audioBeatMask |= 8;
                KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxDetonatorClick, soundPos, kira, 1.05f, spatial: false);
                FollowCamera.Shake(5.2f, 0.14f);
            }

            // Beat 4 (3.05s): MASSIVE Bites the Dust explosion on victim!
            if ((audioBeatMask & 16) == 0 && t >= LungePartEnd)
            {
                audioBeatMask |= 16;
                KiraAudioBank.PlayPositional(owner, KiraAudioBank.Detonations[2], soundPos, kira, 1.00f, spatial: false);
                KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxFireHit, soundPos, kira, 0.86f, pitchScale: 0.85f, spatial: false);
                KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxShockwaveL, soundPos, kira, 0.90f, pitchScale: 0.82f, spatial: false);
                FollowCamera.Shake(10.5f, 0.45f);
            }

            // Beat 5 (3.75s): Cosmic Universe Time Rewind engages (S_timeskip deep bass vortex!)
            if ((audioBeatMask & 32) == 0 && t >= BlastPartEnd)
            {
                audioBeatMask |= 32;
                KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxTimeSkip, soundPos, kira, 0.94f, spatial: false);
                FollowCamera.Shake(4.8f, 0.24f);
            }

            // Beat 6 (4.35s): Blonde Kira's iconic cosmic rewind activation callout!
            if ((audioBeatMask & 64) == 0 && t >= 4.35f)
            {
                audioBeatMask |= 64;
                KiraAudioBank.PlayPositional(owner, KiraAudioBank.VoiceGBtdActivate, soundPos, kira, 1.02f, spatial: false);
            }

            // Beat 7 (5.32s): Blonde Kira clenched-fist click inside the cosmos!
            if ((audioBeatMask & 128) == 0 && t >= 5.32f)
            {
                audioBeatMask |= 128;
                KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxDetonatorClick, soundPos, kira, 0.95f, pitchScale: 1.06f, spatial: false);
                FollowCamera.Shake(4.0f, 0.12f);
            }

            // Beat 8 (6.15s): Singularity snap into triumph landing!
            if ((audioBeatMask & 256) == 0 && t >= CosmosPartEnd)
            {
                audioBeatMask |= 256;
                KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxCoinAlert, soundPos, kira, 0.65f, pitchScale: 1.32f, spatial: false);
            }
        }

        /// <summary>
        /// Maps cinematic playback time (<c>0..duration</c>) onto exact ASBR master timeline frames (<c>0..691</c>)
        /// skipping empty Hayato filler while keeping every iconic ASBR Bites the Dust shot crisp and dramatic.
        /// </summary>
        static float MapTimeToAsbrFrame(float t, float duration, out int cutBucket)
        {
            float scale = 6.80f / Mathf.Max(2.0f, duration);
            float st = t * scale;

            // Seg 0 (0.00..0.62s): 4kwk01ghh1_cut f=14..60 (Blonde Kira dramatic turn + outstretched hand + glare!)
            if (st < 0.62f)
            {
                cutBucket = 0;
                return Mathf.Lerp(14f, 60f, st / 0.62f);
            }
            // Seg 1 (0.62..1.05s): 4kwk01ghh1_cut f=122..160 (Killer Queen leaps out from behind Blonde Kira!)
            if (st < CutPartEnd)
            {
                cutBucket = 1;
                return Mathf.Lerp(122f, 160f, (st - 0.62f) / (CutPartEnd - 0.62f));
            }
            // Seg 2 (1.05..2.05s): 4kwk01ghh1_atk f=32..126 -> timeline 202..296 (Inside eye: Mini KQ crouching + zoom in!)
            if (st < EyePartEnd)
            {
                cutBucket = 2;
                return 170f + Mathf.Lerp(32f, 126f, (st - CutPartEnd) / (EyePartEnd - CutPartEnd));
            }
            // Seg 3 (2.05..3.05s): 4kwk01ghh1_atk f=131..190 -> timeline 301..360 (Victim staggered -> Killer Queen lunges into lens!)
            if (st < LungePartEnd)
            {
                cutBucket = 3;
                float u = (st - EyePartEnd) / (LungePartEnd - EyePartEnd);
                float atkF = u < 0.42f
                    ? Mathf.Lerp(132f, 162f, u / 0.42f)
                    : Mathf.Lerp(168f, 190f, (u - 0.42f) / 0.58f);
                return 170f + atkF;
            }
            // Seg 4 (3.05..3.75s): 4kwk01ghh1_atk f=191..205 -> timeline 361..375 (MASSIVE volumetric explosion on victim!)
            if (st < BlastPartEnd)
            {
                cutBucket = 4;
                return 170f + Mathf.Lerp(191f, 205f, (st - LungePartEnd) / (BlastPartEnd - LungePartEnd));
            }
            // Seg 5 (3.75..6.15s): 4kwk01ghh1_atk f=206..408 -> timeline 376..578 (COSMIC UNIVERSE REWIND: tumble -> ecstasy -> click -> arms-wide fly!)
            if (st < CosmosPartEnd)
            {
                float u = (st - BlastPartEnd) / (CosmosPartEnd - BlastPartEnd);
                float atkF;
                if (u < 0.36f)
                {
                    cutBucket = 5;
                    atkF = Mathf.Lerp(208f, 290f, u / 0.36f); // Weightless tumble through 90m cosmic tunnel
                }
                else if (u < 0.78f)
                {
                    cutBucket = 6;
                    atkF = Mathf.Lerp(294f, 362f, (u - 0.36f) / 0.42f); // Iconic ecstasy close-up + clenched fist click!
                }
                else
                {
                    cutBucket = 7;
                    // Hold Blonde Kira inside the iconic arms-flung-wide cosmic free-fall (atkF 363..375; at >=376 ASBR drops Kira underground!)
                    float fallU = Mathf.Clamp01((u - 0.78f) / 0.22f);
                    atkF = Mathf.Lerp(363f, 374.5f, Mathf.SmoothStep(0f, 1f, fallU));
                }
                return 170f + atkF;
            }
            // Seg 6 (6.15..6.80s): 4kwk01ghh1_atk_e f=8..86 -> timeline 598..676 (Triumphant arms-wide landing + rewind snap!)
            cutBucket = 8;
            return 590f + Mathf.Lerp(8f, 86f, Mathf.Clamp01((st - CosmosPartEnd) / (6.80f - CosmosPartEnd)));
        }

        /// <summary>
        /// Deterministic ASBR stage evaluator used both in live Play Mode and in our EditMode HDR+PostProcess visual audit!
        /// </summary>
        internal void ApplyStageAtTime(
            float t,
            float duration,
            Vector3 origin,
            bool forceEditSampling,
            out Vector3 camPos,
            out Vector3 lookTarget,
            out float fovDeg,
            out float dutchDeg,
            out int cutId,
            Camera drawCameraOverride = null)
        {
            EnsureSharedAssets();
            KiraWorldVfx.EnsureSharedAssets();
            if (theaterRoot != null)
                theaterRoot.transform.position = origin;

            float fbxFrame = MapTimeToAsbrFrame(t, duration, out cutId);
            int frameIdx = metaVfov != null && metaVfov.Length > 0
                ? Mathf.Clamp(Mathf.RoundToInt(fbxFrame), 0, metaVfov.Length - 1)
                : 0;
            byte visMask = metaVisMask != null && frameIdx < metaVisMask.Length ? metaVisMask[frameIdx] : (byte)(VisKira | VisStand);
            fovDeg = metaVfov != null && frameIdx < metaVfov.Length ? Mathf.Clamp(metaVfov[frameIdx], 16f, 88f) : 42f;

            // Sample unified ASBR FBX timeline cleanly!
            if (cinemaAnim != null && cinemaClip != null)
            {
                float sampleSec = Mathf.Clamp(fbxFrame / FbxFrameRate, 0f, Mathf.Max(0f, cinemaClip.length - 0.005f));
                if (Application.isPlaying && !forceEditSampling)
                {
                    var st = cinemaAnim[cinemaClip.name];
                    if (st != null)
                    {
                        st.wrapMode = WrapMode.ClampForever;
                        cinemaAnim.Play(cinemaClip.name);
                        st.time = sampleSec;
                        st.speed = 0f;
                        st.weight = 1f;
                        st.enabled = true;
                        cinemaAnim.Sample();
                    }
                }
                else
                {
                    cinemaClip.SampleAnimation(cinemaAnim.gameObject, sampleSec);
                }
            }

            // Read exact synchronized ASBR camera pose directly from the FBX anchor empties!
            if (camPosTr != null && camTargetTr != null && camUpTr != null)
            {
                camPos = camPosTr.position;
                lookTarget = camTargetTr.position;
                Vector3 fwd = (lookTarget - camPos).sqrMagnitude > 1e-6f ? (lookTarget - camPos).normalized : Vector3.forward;
                Vector3 exactUp = (camUpTr.position - camPos).sqrMagnitude > 1e-6f ? (camUpTr.position - camPos).normalized : Vector3.up;
                Quaternion noRoll = Quaternion.LookRotation(fwd, Vector3.up);
                Vector3 flatUp = noRoll * Vector3.up;
                Vector3 projUp = Vector3.ProjectOnPlane(exactUp, fwd);
                dutchDeg = projUp.sqrMagnitude > 1e-5f
                    ? Vector3.SignedAngle(flatUp, projUp.normalized, fwd)
                    : 0f;
            }
            else
            {
                camPos = origin + new Vector3(0f, 1.5f, 3.0f);
                lookTarget = origin + new Vector3(0f, 1.3f, 0f);
                dutchDeg = 0f;
            }

            Vector3 camFwd = (lookTarget - camPos).sqrMagnitude > 1e-6f ? (lookTarget - camPos).normalized : Vector3.forward;
            Quaternion camRot = Quaternion.LookRotation(camFwd, Vector3.up) * Quaternion.AngleAxis(dutchDeg, Vector3.forward);

            // Toggle actor SkinnedMeshRenderers cleanly (never deactivate armature nodes so Legacy sampling stays active!)
            bool inCut = cutId <= 1;
            bool inEye = cutId == 2;
            bool inLunge = cutId == 3;
            bool inBlast = cutId == 4;
            bool inCosmos = cutId >= 5 && cutId <= 7;
            bool inLanding = cutId == 8;

            bool showKira = inCut || inCosmos || inLanding;
            bool showStand = inCut || (inLunge && fbxFrame >= 170f + 168f) || (inCosmos && fbxFrame < 170f + 363.5f);
            bool showMini = inEye;
            bool showTunnel = inCosmos && (visMask & VisTunnel) != 0;
            bool showVictim = (inLunge && fbxFrame < 170f + 167f) || inBlast;

            SetRenderersEnabled(kiraRenderers, showKira);
            SetRenderersEnabled(standRenderers, showStand);
            if (miniKqNode != null) miniKqNode.SetActive(showMini);
            if (tunnelNode != null) tunnelNode.SetActive(showTunnel);

            // Pose the real 3D Victim Hero at exact ASBR victim anchor (BtdVictimRoot) during Lunge & Explosion!
            Vector3 victimPos = victimRootTr != null ? victimRootTr.position : origin;
            if (victimRoot != null)
            {
                victimRoot.SetActive(showVictim);
                if (showVictim)
                {
                    if (inBlast)
                    {
                        float bu = Mathf.Clamp01((t - LungePartEnd) / Mathf.Max(0.05f, BlastPartEnd - LungePartEnd));
                        float recoil = 1f - Mathf.Pow(1f - bu, 2.5f);
                        Vector3 awayFromCam = (victimPos - camPos); awayFromCam.y = 0f;
                        awayFromCam = awayFromCam.sqrMagnitude > 1e-4f ? awayFromCam.normalized : Vector3.forward;
                        victimRoot.transform.position = victimPos + awayFromCam * (recoil * 1.15f) + Vector3.up * (0.20f + Mathf.Sin(bu * Mathf.PI * 0.85f) * 1.35f);
                        victimRoot.transform.rotation = Quaternion.LookRotation(-awayFromCam, Vector3.up) * Quaternion.Euler(-12f - recoil * 55f, 0f, bu * 26f);
                        SampleVictim(ResolveVictimBlastClip(victimAnim), Mathf.Lerp(0.08f, 0.68f, bu), forceEditSampling);
                    }
                    else
                    {
                        // Upright horrified close-up framed squarely at the ASBR camera height (lookTarget.y ~ 1.78m)
                        Vector3 toCam = camPos - victimPos; toCam.y = 0f;
                        Vector3 alignedPos = new Vector3(victimPos.x, lookTarget.y - 1.38f, victimPos.z);
                        victimRoot.transform.position = alignedPos;
                        victimRoot.transform.rotation = toCam.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(toCam.normalized, Vector3.up) : Quaternion.identity;
                        SampleVictim(ResolveVictimStaggerClip(victimAnim), 0.25f, forceEditSampling);
                    }
                }
            }

            // 1. Update Outer 360° Deep-Space Universe Dome (Pitch-Black Space + Grand Spiral Galaxies + Pinpoint Stars!)
            float warpAmt = inCosmos ? Mathf.SmoothStep(0.35f, 1.0f, Mathf.Clamp01((t - BlastPartEnd) / (CosmosPartEnd - BlastPartEnd))) : (inCut ? 0.15f : 0f);
            float spinAng = inCosmos ? (t - BlastPartEnd) * 4.4f : t * 0.45f;
            float domeAlpha = inEye ? 0.0f : (inCosmos ? 1.0f : (inCut ? 0.72f : 0.82f));
            Color domeFlash = inBlast
                ? new Color(0.62f, 0.14f, 0.28f, Mathf.Clamp01(1f - (t - LungePartEnd) / 0.35f) * 0.45f)
                : (inLunge ? new Color(0.24f, 0.05f, 0.34f, 0.22f) : new Color(1f, 0.94f, 0.88f, 0f));

            if (cosmosDomeRenderer != null)
            {
                cosmosDomeRenderer.enabled = domeAlpha > 0.01f;
                if (cosmosDomeRenderer.enabled)
                {
                    cosmosMpb ??= new MaterialPropertyBlock();
                    cosmosMpb.Clear();
                    cosmosMpb.SetVector(IdCosmosParams, new Vector4(t, 0f, warpAmt, spinAng));
                    cosmosMpb.SetVector(IdTunnelAxis, new Vector4(camFwd.x, camFwd.y, camFwd.z, domeAlpha));
                    cosmosMpb.SetColor(IdFlashColor, domeFlash);
                    cosmosDomeRenderer.SetPropertyBlock(cosmosMpb);
                }
            }

            // 2. Update Real ASBR 90-Meter Swirling Cosmic Tunnel Mesh (btd_bg01 + btd_bg02 + btd_dust01)!
            if (tunnelRenderer != null && showTunnel)
            {
                tunnelMpb ??= new MaterialPropertyBlock();
                tunnelMpb.Clear();
                tunnelMpb.SetVector(IdCosmosParams, new Vector4(t, 1f, warpAmt, spinAng));
                tunnelMpb.SetVector(IdTunnelAxis, new Vector4(camFwd.x, camFwd.y, camFwd.z, 0.82f));
                tunnelMpb.SetColor(IdFlashColor, new Color(1f, 0.95f, 0.90f, 0f));
                tunnelRenderer.SetPropertyBlock(tunnelMpb);
            }

            // 3. Inside-the-Eye Full-Screen Circular Iris Aperture (Mode 0 — real ASBR btd_eye01 + btd_eye02 around BtdMiniKQ!)
            if (eyeOverlayTr != null && eyeOverlayRenderer != null)
            {
                eyeOverlayRenderer.enabled = inEye;
                if (inEye)
                {
                    float eu = Mathf.Clamp01((t - CutPartEnd) / (EyePartEnd - CutPartEnd));
                    PlaceScreenQuad(eyeOverlayTr, camPos, camFwd, camRot, fovDeg, dist: 0.42f);
                    eyeMpb ??= new MaterialPropertyBlock();
                    eyeMpb.Clear();
                    eyeMpb.SetVector(IdParams, new Vector4(0f, eu, t * 1.4f, 0.96f));
                    eyeMpb.SetColor(IdColorA, new Color(1.35f, 0.95f, 0.42f, 1f));
                    eyeMpb.SetColor(IdColorB, new Color(0.95f, 0.22f, 1.35f, 1f));
                    eyeOverlayRenderer.SetPropertyBlock(eyeMpb);
                }
            }

            // 4. Shattering Anime Glass/Vision Cracks ripping across the eye right before Killer Queen detonates!
            float crackProg = 0f;
            if (inEye && t >= EyePartEnd - 0.34f)
                crackProg = Mathf.Clamp01((t - (EyePartEnd - 0.34f)) / 0.34f);
            if (crackOverlayTr != null && crackOverlayRenderer != null)
            {
                crackOverlayRenderer.enabled = crackProg > 0.01f;
                if (crackOverlayRenderer.enabled)
                {
                    PlaceScreenQuad(crackOverlayTr, camPos, camFwd, camRot, fovDeg, dist: 0.38f);
                    crackMpb ??= new MaterialPropertyBlock();
                    crackMpb.Clear();
                    crackMpb.SetVector(IdParams, new Vector4(1f, crackProg, t, 0.94f));
                    crackMpb.SetColor(IdColorA, new Color(1.55f, 0.65f, 0.20f, 1f));
                    crackMpb.SetColor(IdColorB, new Color(1.35f, 0.22f, 0.85f, 1f));
                    crackOverlayRenderer.SetPropertyBlock(crackMpb);
                }
            }

            // 5. Crisp JoJo Temporal Snap / Transition Flashes (detonation ignition, rewind snap, return to Fuyuki!)
            float veilAlpha = 0f;
            Color veilA = new Color(1.0f, 0.96f, 0.90f, 1f);
            Color veilB = new Color(0.75f, 0.28f, 1.00f, 1f);
            if (t < 0.14f)
                veilAlpha = (1f - t / 0.14f) * 0.55f;
            else if (inBlast && t < LungePartEnd + 0.10f)
            {
                veilAlpha = Mathf.Pow(1f - (t - LungePartEnd) / 0.10f, 1.6f) * 0.72f;
                veilB = new Color(1.0f, 0.38f, 0.16f, 1f);
            }
            else if (inCosmos && t < BlastPartEnd + 0.12f)
                veilAlpha = (1f - (t - BlastPartEnd) / 0.12f) * 0.68f;
            else if (inLanding && t < CosmosPartEnd + 0.14f)
                veilAlpha = (1f - (t - CosmosPartEnd) / 0.14f) * 0.78f;
            else if (t >= duration - 0.24f)
                veilAlpha = Mathf.Pow(Mathf.Clamp01((t - (duration - 0.24f)) / 0.24f), 1.5f) * 0.94f;

            if (flashVeilTr != null && flashVeilRenderer != null)
            {
                flashVeilRenderer.enabled = veilAlpha > 0.005f;
                if (flashVeilRenderer.enabled)
                {
                    PlaceScreenQuad(flashVeilTr, camPos, camFwd, camRot, fovDeg, dist: 0.34f);
                    veilMpb ??= new MaterialPropertyBlock();
                    veilMpb.Clear();
                    veilMpb.SetVector(IdParams, new Vector4(2f, 0.20f, t, veilAlpha));
                    veilMpb.SetColor(IdColorA, veilA);
                    veilMpb.SetColor(IdColorB, veilB);
                    flashVeilRenderer.SetPropertyBlock(veilMpb);
                }
            }

            // 6. Dramatic 4-Point Anime Cinema Lighting (adds soft frontal face-fill so Kira's face & hair pop cleanly in close-ups!)
            Vector3 focus = inEye && miniKqNode != null ? miniKqNode.transform.position : (inBlast ? victimPos + Vector3.up * 1.1f : lookTarget);
            Vector3 rightDir = camRot * Vector3.right;
            Vector3 upDir = camRot * Vector3.up;
            float keyInt = inEye ? 4.2f : (inBlast ? 5.6f : (inCosmos ? 4.6f : 3.8f));
            float fillInt = inEye ? 1.8f : (inBlast ? 1.2f : (cutId == 0 || cutId == 6 || inLunge ? 2.4f : 1.7f));
            Color keyCol = inBlast ? new Color(1.0f, 0.80f, 0.50f) : new Color(1.0f, 0.96f, 0.90f);
            Color rimCol = inBlast ? new Color(1.0f, 0.35f, 0.18f) : new Color(0.95f, 0.34f, 1.00f);
            float blastInt = inBlast ? 16.0f : (inCosmos ? 3.2f : 1.8f);
            SetLights(
                keyPos: focus - camFwd * 2.2f + rightDir * 1.4f + upDir * 1.1f, keyCol: keyCol, keyInt: keyInt,
                rimPos: focus + camFwd * 1.8f - rightDir * 1.8f + upDir * 0.9f, rimCol: rimCol, rimInt: 6.2f,
                fillPos: camPos + camFwd * 0.35f - rightDir * 0.35f + upDir * 0.25f, fillCol: new Color(1.0f, 0.97f, 0.92f), fillInt: fillInt,
                blastPos: focus + upDir * 0.4f, blastCol: inBlast ? new Color(1.0f, 0.55f, 0.22f) : new Color(0.72f, 0.36f, 1.0f), blastInt: blastInt);

            // 7. Dynamic Procedural 3D VFX (Thumb glint, TRUE 3D Volumetric ASBR Explosion, Reverse Implosion, Cosmic Warp Ribbons!)
            KiraWorldVfx.SetPreviewCameraOverride(drawCameraOverride);
            KiraWorldVfx.SetPreviewCameraPoseOverride(camPos, camRot);
            try
            {
                DrawDynamicVfx(t, duration, origin, victimPos, camPos, camFwd, camRot, drawCameraOverride);
            }
            finally
            {
                KiraWorldVfx.SetPreviewCameraPoseOverride(null, null);
                KiraWorldVfx.SetPreviewCameraOverride(null);
            }

            if (Application.isPlaying && katakana != null)
            {
                if (inCut && !katakanaCutFired && t > 0.15f)
                {
                    katakanaCutFired = true;
                    katakana.SpawnMenacingAura(lookTarget, radius: 1.2f, count: 4, scale: 0.85f, paletteOverride: BrunoKatakanaVfx.Palette.MenacingPurple);
                }
                if (inBlast && !katakanaBlastFired)
                {
                    katakanaBlastFired = true;
                    katakana.SpawnImpactBurst(victimPos + Vector3.up * 1.6f, heavy: true, scale: 1.35f);
                }
            }
        }

        void DrawDynamicVfx(float t, float duration, Vector3 origin, Vector3 victimPos, Vector3 camPos, Vector3 camFwd, Quaternion camRot, Camera drawCam)
        {
            // A. Crisp Detonator Click Spark on Killer Queen's fist during lunge (2.82..3.05s) and Kira's fist click in cosmos (5.30..5.52s)
            if (t >= LungeClickTime - 0.04f && t < LungePartEnd)
            {
                float cu = Mathf.Clamp01((t - (LungeClickTime - 0.04f)) / (LungePartEnd - (LungeClickTime - 0.04f)));
                Vector3 sparkPos = camPos + camFwd * 1.05f - (camRot * Vector3.right) * 0.14f - (camRot * Vector3.up) * 0.08f;
                KiraWorldVfx.DrawGlint(sparkPos, Mathf.Lerp(0.18f, 0.72f, Mathf.Sin(cu * Mathf.PI)), KiraWorldVfx.HdrBrightGold, roll: cu * 75f, cover: 0.60f, contrast: KiraWorldVfx.InkPlum);
                KiraWorldVfx.DrawShockRing3D(sparkPos, camRot * Quaternion.Euler(90f, 0f, 0f), Mathf.Lerp(0.08f, 0.62f, cu), 0.78f, t * 5f,
                    WithAlpha(KiraWorldVfx.HdrMagenta, (1f - cu) * 0.88f), KiraWorldVfx.InkPlum);
            }
            if (t >= 5.30f && t < 5.56f)
            {
                float cu = Mathf.Clamp01((t - 5.30f) / 0.26f);
                Vector3 sparkPos = camPos + camFwd * 0.95f - (camRot * Vector3.right) * 0.12f - (camRot * Vector3.up) * 0.18f;
                KiraWorldVfx.DrawGlint(sparkPos, Mathf.Lerp(0.16f, 0.65f, Mathf.Sin(cu * Mathf.PI)), KiraWorldVfx.HdrBrightGold, roll: -cu * 90f, cover: 0.60f, contrast: KiraWorldVfx.InkPlum);
            }

            // B. TRUE 3D VOLUMETRIC ASBR BITES THE DUST EXPLOSION ON VICTIM (3.05..3.75s)!
            if (t >= LungePartEnd && t < BlastPartEnd)
            {
                float u = Mathf.Clamp01((t - LungePartEnd) / (BlastPartEnd - LungePartEnd));
                float ease = 1f - Mathf.Pow(1f - u, 3f);
                Vector3 center = victimPos + Vector3.up * 1.05f;
                DrawVolumetricBtdBlast(center, victimPos, u, ease, camRot, reverse: false, drawCam);
            }

            // C. REVERSE-IMPLODING EXPLOSION (3.75..4.28s) + COSMIC WARP STREAKS (3.75..6.15s)!
            if (t >= BlastPartEnd && t < CosmosPartEnd)
            {
                float cosmosU = Mathf.Clamp01((t - BlastPartEnd) / (CosmosPartEnd - BlastPartEnd));

                // 1. Reverse explosion collapsing violently into a blazing pinpoint behind tumbling Kira & Killer Queen!
                if (t < ReverseImplodeEnd)
                {
                    float ru = Mathf.Clamp01((t - BlastPartEnd) / (ReverseImplodeEnd - BlastPartEnd));
                    float revU = 1f - ru;
                    Vector3 implodePos = camPos + camFwd * 5.2f;
                    DrawVolumetricBtdBlast(implodePos, implodePos - Vector3.up * 1.0f, revU * 0.65f, revU, camRot, reverse: true, drawCam);
                }

                // 2. 36 crisp 3D cosmic time-rewind star streaks rushing past the camera through the 90m tunnel!
                DrawCosmicRewindStreaks(camPos, camFwd, camRot, t, cosmosU);
            }
        }

        void DrawVolumetricBtdBlast(Vector3 center, Vector3 groundPos, float u, float ease, Quaternion camRot, bool reverse, Camera drawCam)
        {
            // 1. 3D Boiling Molten Plasma Core Sphere (Fbt/KiraShaBlast Mode 0!)
            if (shaBlastMat != null && KiraWorldVfx.SphereMesh != null)
            {
                float coreRadius = reverse ? Mathf.Lerp(0.25f, 2.4f, ease) : Mathf.Lerp(0.65f, 3.1f, ease);
                blastMpb ??= new MaterialPropertyBlock();
                blastMpb.Clear();
                blastMpb.SetVector(IdBlastParams, new Vector4(0f, Mathf.Clamp01(u * 0.82f), 2.7f, 2.25f));
                blastMpb.SetColor(IdBaseColor, new Color(2.10f, 1.12f, 0.34f, 1f));
                blastMpb.SetColor(IdSecondColor, reverse ? new Color(1.45f, 0.25f, 1.40f, 1f) : new Color(1.85f, 0.22f, 0.58f, 1f));
                blastMpb.SetColor(IdInkColor, new Color(0.10f, 0.02f, 0.08f, 1f));
                Graphics.DrawMesh(KiraWorldVfx.SphereMesh, Matrix4x4.TRS(center, Quaternion.Euler(u * 60f, u * 90f, 0f), Vector3.one * coreRadius),
                    shaBlastMat, 0, drawCam, 0, blastMpb, ShadowCastingMode.Off, receiveShadows: false);
            }

            // 2. 3D Hemispherical Heat-Pressure Shock Dome (Fbt/KiraShaBlast Mode 1!)
            if (!reverse && shaBlastMat != null && hemisphereMesh != null)
            {
                float domeR = Mathf.Lerp(0.8f, 5.2f, ease);
                blastMpb ??= new MaterialPropertyBlock();
                blastMpb.Clear();
                blastMpb.SetVector(IdBlastParams, new Vector4(1f, Mathf.Clamp01(u * 0.90f), 1.3f, 2.0f));
                blastMpb.SetColor(IdBaseColor, new Color(2.0f, 1.05f, 0.30f, 0.95f));
                blastMpb.SetColor(IdSecondColor, new Color(1.55f, 0.24f, 0.78f, 0.95f));
                blastMpb.SetColor(IdInkColor, new Color(0.12f, 0.02f, 0.08f, 1f));
                Graphics.DrawMesh(hemisphereMesh, Matrix4x4.TRS(groundPos, Quaternion.identity, Vector3.one * domeR),
                    shaBlastMat, 0, drawCam, 0, blastMpb, ShadowCastingMode.Off, receiveShadows: false);
            }

            // 3. REAL ASBR BITES THE DUST COSMIC EXPLOSION FLIPBOOKS (btd_exp00 4x8 + btd_exp03 8x4)!
            // Keep flipbooks inside their incandescent fiery orange -> pink -> cosmic violet rows (0.04..0.44), never muddy late smoke!
            Vector3 right = camRot * Vector3.right;
            Vector3 up = camRot * Vector3.up;
            Vector3 fwd = camRot * Vector3.forward;

            float fireAge00 = Mathf.Lerp(0.03f, 0.42f, u);
            float fireAge03 = Mathf.Lerp(0.04f, 0.38f, u);
            Color blastTint = u > 0.50f
                ? Color.Lerp(Color.white, new Color(1.12f, 0.78f, 1.25f, 1f), (u - 0.50f) * 2f)
                : Color.white;

            DrawBtdFlipbook(btdExp00Mat, center - fwd * 0.30f, camRot, Mathf.Lerp(2.2f, 7.2f, ease), fireAge00, 4f, 8f, 2.05f, blastTint, 8f, drawCam);
            DrawBtdFlipbook(btdExp03Mat, center - right * 1.25f + up * 0.35f, camRot, Mathf.Lerp(1.8f, 5.8f, ease), fireAge03, 8f, 4f, 1.85f, new Color(1.05f, 0.86f, 0.98f, 1f), -22f, drawCam);
            DrawBtdFlipbook(btdExp03Mat, center + right * 1.25f + up * 0.40f, camRot, Mathf.Lerp(1.8f, 5.6f, ease), fireAge03, 8f, 4f, 1.85f, new Color(1.05f, 0.92f, 0.80f, 1f), 26f, drawCam);
            if (!reverse)
            {
                // Sweeping horizontal cosmic detonation shockwave ring + wide fiery ground wall (ASBR exp01) + crisp front plasma burst (exp02)
                KiraWorldVfx.DrawShockRing3D(center - up * 0.25f, camRot * Quaternion.Euler(72f, 0f, 0f),
                    Mathf.Lerp(0.9f, 6.8f, ease), 0.68f, u * 5.0f,
                    WithAlpha(u > 0.5f ? KiraWorldVfx.HdrViolet : KiraWorldVfx.HdrBrightGold, (1f - u * 0.55f) * 0.92f),
                    KiraWorldVfx.InkPlum);
                KiraWorldVfx.DrawExplosionGround(groundPos, width: 8.2f, height: 5.4f, age: Mathf.Clamp01(u * 0.42f), hdrBoost: 2.30f);
                if (u > 0.14f)
                {
                    float u2 = Mathf.Clamp01((u - 0.14f) / 0.86f);
                    KiraWorldVfx.DrawExplosionAir(center - fwd * 0.55f + up * 0.30f, diameter: Mathf.Lerp(2.0f, 5.8f, u2), age: u2 * 0.32f, hdrBoost: 2.40f, rollDeg: -16f);
                }
            }

            // 4. 20 3D Tumbling Molten Jagged Shards (Fbt/KiraShaBlast Mode 2) + Incandescent Shrapnel Streaks!
            if (shaBlastMat != null && shardMesh != null)
            {
                for (int i = 0; i < 20; i++)
                {
                    float h1 = Mathf.Repeat(Mathf.Sin(i * 12.9898f) * 43758.5453f, 1f);
                    float h2 = Mathf.Repeat(Mathf.Sin(i * 78.233f + 1.7f) * 24634.6345f, 1f);
                    float az = (i / 20f) * Mathf.PI * 2f + h1 * 0.5f;
                    float el = Mathf.Lerp(-0.15f, 0.92f, h2);
                    Vector3 dir = new Vector3(Mathf.Cos(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Sin(az) * Mathf.Cos(el));
                    float dist = Mathf.Lerp(0.4f, 5.6f, ease) * (0.45f + h1 * 0.65f);
                    Vector3 p = center + dir * dist;
                    Quaternion sRot = Quaternion.Euler((u * 380f + i * 47f) * (reverse ? -1f : 1f), i * 71f, u * 260f);
                    float sc = (0.14f + h2 * 0.22f) * (1f - u * 0.35f);
                    blastMpb ??= new MaterialPropertyBlock();
                    blastMpb.Clear();
                    blastMpb.SetVector(IdBlastParams, new Vector4(2f, u * 0.75f, h1 * 9f, 2.2f));
                    blastMpb.SetColor(IdBaseColor, new Color(2.1f, 1.15f, 0.35f, 1f));
                    blastMpb.SetColor(IdSecondColor, new Color(1.6f, 0.24f, 0.75f, 1f));
                    blastMpb.SetColor(IdInkColor, new Color(0.08f, 0.02f, 0.06f, 1f));
                    Graphics.DrawMesh(shardMesh, Matrix4x4.TRS(p, sRot, Vector3.one * sc),
                        shaBlastMat, 0, drawCam, 0, blastMpb, ShadowCastingMode.Off, receiveShadows: false);
                }
            }
        }

        void DrawBtdFlipbook(Material mat, Vector3 pos, Quaternion camRot, float size, float age, float cols, float rows, float hdr, Color tint, float rollDeg, Camera drawCam)
        {
            if (mat == null || unitQuadMesh == null || size <= 0.05f) return;
            blastMpb ??= new MaterialPropertyBlock();
            blastMpb.Clear();
            blastMpb.SetVector(IdParams, new Vector4(3f, age, 0f, tint.a));
            blastMpb.SetVector(IdGridParams, new Vector4(cols, rows, hdr, 0f));
            blastMpb.SetColor(IdColorA, tint);
            Matrix4x4 m = Matrix4x4.TRS(pos, camRot * Quaternion.AngleAxis(rollDeg, Vector3.forward), new Vector3(size, size, 1f));
            Graphics.DrawMesh(unitQuadMesh, m, mat, 0, drawCam, 0, blastMpb, ShadowCastingMode.Off, receiveShadows: false);
        }

        static void DrawCosmicRewindStreaks(Vector3 camPos, Vector3 camFwd, Quaternion camRot, float t, float cosmosU)
        {
            const int Count = 36;
            Vector3 right = camRot * Vector3.right;
            Vector3 up = camRot * Vector3.up;
            float speed = Mathf.Lerp(4.0f, 12.0f, cosmosU);

            for (int i = 0; i < Count; i++)
            {
                float h1 = Mathf.Repeat(Mathf.Sin(i * 19.31f + 0.4f) * 31415.9f, 1f);
                float h2 = Mathf.Repeat(Mathf.Sin(i * 47.17f + 2.1f) * 27182.8f, 1f);
                float ang = (i / (float)Count) * Mathf.PI * 2f - t * (1.2f + cosmosU * 2.0f) + h1 * 0.6f;
                float ringRad = Mathf.Lerp(1.6f, 6.4f, h2);
                // Rush BACKWARD from foreground into distant cosmic space!
                float zCycle = Mathf.Repeat(h1 + t * (0.45f + speed * 0.08f), 1f);
                float depth = Mathf.Lerp(1.5f, 16.5f, zCycle);
                Vector3 head = camPos + camFwd * depth + right * (Mathf.Cos(ang) * ringRad) + up * (Mathf.Sin(ang) * ringRad * 0.72f);
                float len = Mathf.Lerp(0.65f, 2.8f, cosmosU) * (0.5f + h2 * 0.6f);
                Vector3 tail = head - camFwd * len;

                float fade = Mathf.Sin(zCycle * Mathf.PI) * 0.85f;
                Color col = (i % 3) switch
                {
                    0 => WithAlpha(KiraWorldVfx.HdrBubbleCyan, fade),
                    1 => WithAlpha(KiraWorldVfx.HdrViolet, fade),
                    _ => WithAlpha(KiraWorldVfx.HdrBrightGold, fade * 0.85f),
                };
                KiraWorldVfx.DrawStreak(head, tail, 0.040f + h2 * 0.055f, col, KiraWorldVfx.InkPlum, cover: 0.30f);
            }
        }

        static void PlaceScreenQuad(Transform tr, Vector3 camPos, Vector3 camFwd, Quaternion camRot, float fovDeg, float dist)
        {
            float halfH = Mathf.Tan(fovDeg * 0.5f * Mathf.Deg2Rad) * dist;
            float halfW = halfH * 1.90f; // Overscan safely for 16:9 & ultrawide
            tr.position = camPos + camFwd * dist;
            tr.rotation = camRot;
            tr.localScale = new Vector3(halfW * 2f, halfH * 2f, 1f);
        }

        void SetLights(
            Vector3 keyPos, Color keyCol, float keyInt,
            Vector3 rimPos, Color rimCol, float rimInt,
            Vector3 fillPos, Color fillCol, float fillInt,
            Vector3 blastPos, Color blastCol, float blastInt)
        {
            if (keyLight != null) { keyLight.transform.position = keyPos; keyLight.color = keyCol; keyLight.intensity = keyInt; keyLight.enabled = keyInt > 0.05f; }
            if (rimLight != null) { rimLight.transform.position = rimPos; rimLight.color = rimCol; rimLight.intensity = rimInt; rimLight.enabled = rimInt > 0.05f; }
            if (faceFillLight != null) { faceFillLight.transform.position = fillPos; faceFillLight.color = fillCol; faceFillLight.intensity = fillInt; faceFillLight.enabled = fillInt > 0.05f; }
            if (blastLight != null) { blastLight.transform.position = blastPos; blastLight.color = blastCol; blastLight.intensity = blastInt; blastLight.enabled = blastInt > 0.05f; }
        }

        static void SetRenderersEnabled(SkinnedMeshRenderer[] list, bool enabled)
        {
            if (list == null) return;
            for (int i = 0; i < list.Length; i++)
                if (list[i] != null && list[i].enabled != enabled)
                    list[i].enabled = enabled;
        }

        internal void EnsureTheaterBuilt(GameObject kiraPrefab, GameObject standPrefab, GameObject victimPrefab, string wantVictimLoadout)
        {
            EnsureSharedAssets();
            if (theaterRoot == null)
            {
                theaterRoot = new GameObject("FbtKiraBtdAsbrTheater") { hideFlags = HideFlags.DontSave };
                theaterRoot.transform.position = StageOrigin;

                // 1. Outer 360° Pitch-Black Deep-Space Universe Dome
                var domeGo = new GameObject("BtdCosmosDome") { hideFlags = HideFlags.DontSave };
                domeGo.transform.SetParent(theaterRoot.transform, false);
                domeGo.AddComponent<MeshFilter>().sharedMesh = domeSphereMesh;
                cosmosDomeRenderer = domeGo.AddComponent<MeshRenderer>();
                cosmosDomeRenderer.sharedMaterial = cosmosDomeMat;
                cosmosDomeRenderer.shadowCastingMode = ShadowCastingMode.Off;
                cosmosDomeRenderer.receiveShadows = false;

                // 2. Screen-space Inside-the-Eye Circular Iris, Shattering Cracks & Temporal Snap Flash Quads
                var eyeGo = CreateQuadChild("BtdEyeAperture", theaterRoot.transform, eyeApertureMat, out eyeOverlayRenderer);
                eyeOverlayTr = eyeGo.transform;
                var crackGo = CreateQuadChild("BtdEyeCracks", theaterRoot.transform, crackOverlayMat, out crackOverlayRenderer);
                crackOverlayTr = crackGo.transform;
                var veilGo = CreateQuadChild("BtdFlashVeil", theaterRoot.transform, flashVeilMat, out flashVeilRenderer);
                flashVeilTr = veilGo.transform;

                // 3. Dramatic 4-Point Anime Lighting (Key, Violet Rim, Soft Frontal Face-Fill, Detonation Blast)
                keyLight = CreatePointLight("BtdKeyLight", theaterRoot.transform, range: 28f);
                rimLight = CreatePointLight("BtdRimLight", theaterRoot.transform, range: 26f);
                faceFillLight = CreatePointLight("BtdFaceFillLight", theaterRoot.transform, range: 18f);
                blastLight = CreatePointLight("BtdBlastLight", theaterRoot.transform, range: 32f);

                // 4. Instantiate Unified Real ASBR Cinema FBX (Blonde Kira + Killer Queen + Mini KQ + 90m Tunnel + Camera Anchors!)
                if (cinemaFbxPrefab != null)
                {
                    cinemaInstance = UnityEngine.Object.Instantiate(cinemaFbxPrefab, theaterRoot.transform);
                    cinemaInstance.name = "BtdAsbrCinemaRig";
                    cinemaInstance.hideFlags = HideFlags.DontSave;
                    cinemaInstance.transform.localPosition = Vector3.zero;
                    cinemaInstance.transform.localRotation = Quaternion.identity;

                    cinemaAnim = cinemaInstance.GetComponentInChildren<Animation>();
                    if (cinemaAnim != null)
                    {
                        cinemaAnim.playAutomatically = false;
                        cinemaAnim.Stop();
                        cinemaAnim.cullingType = AnimationCullingType.AlwaysAnimate;
                        foreach (AnimationState st in cinemaAnim)
                        {
                            if (st != null && st.clip != null && (cinemaClip == null || st.clip.length > cinemaClip.length))
                                cinemaClip = st.clip;
                        }
                    }

                    var kiraSmrs = new System.Collections.Generic.List<SkinnedMeshRenderer>();
                    var standSmrs = new System.Collections.Generic.List<SkinnedMeshRenderer>();
                    foreach (var t in cinemaInstance.GetComponentsInChildren<Transform>(true))
                    {
                        var smr = t.GetComponent<SkinnedMeshRenderer>();
                        if (smr != null)
                        {
                            smr.updateWhenOffscreen = true;
                            smr.shadowCastingMode = ShadowCastingMode.Off;
                            smr.receiveShadows = false;
                            if (t.name.StartsWith("4kir01", StringComparison.OrdinalIgnoreCase)) kiraSmrs.Add(smr);
                            else if (t.name.StartsWith("4klq01", StringComparison.OrdinalIgnoreCase)) standSmrs.Add(smr);
                        }
                        switch (t.name)
                        {
                            case "BtdMiniKQ": miniKqNode = t.gameObject; break;
                            case "BtdTunnelMesh": tunnelNode = t.gameObject; break;
                            case "BtdSpeedlineMesh":
                            case "BtdEyeIrisMesh":
                            case "BtdEyeCorneaMesh":
                                t.gameObject.SetActive(false); // Replaced by clean URP cosmos/iris shaders without opaque speedline bars
                                break;
                            case "BtdCamPos": camPosTr = t; break;
                            case "BtdCamTarget": camTargetTr = t; break;
                            case "BtdCamUp": camUpTr = t; break;
                            case "BtdVictimRoot": victimRootTr = t; break;
                        }
                    }
                    kiraRenderers = kiraSmrs.ToArray();
                    standRenderers = standSmrs.ToArray();

                    foreach (var mr in cinemaInstance.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        mr.receiveShadows = false;
                    }

                    if (tunnelNode != null)
                    {
                        tunnelRenderer = tunnelNode.GetComponent<MeshRenderer>();
                        if (tunnelRenderer != null && tunnelMat != null)
                            tunnelRenderer.sharedMaterial = tunnelMat;
                    }
                }
            }

            // Swap Blonde Kira & Killer Queen live URP hero materials onto the cinema rig (zero duplicate 2K textures!)
            if (cinemaInstance != null && !victimSwappedMats && (kiraPrefab != null || standPrefab != null))
            {
                SwapHeroMaterials(cinemaInstance, kiraPrefab, standPrefab);
                victimSwappedMats = true;
            }

            // Spawn / swap dynamic Victim Hero matching the actual enemy who triggered Bites the Dust!
            string want = string.IsNullOrEmpty(wantVictimLoadout) ? Loadouts.Bruno : wantVictimLoadout;
            if (victimPrefab != null && (victimRoot == null || victimLoadout != want))
            {
                if (victimRoot != null) ViewRuntimeUtils.DestroySafe(victimRoot);
                victimLoadout = want;
                victimRoot = UnityEngine.Object.Instantiate(victimPrefab, theaterRoot.transform);
                victimRoot.name = "BtdActor_Victim";
                victimRoot.hideFlags = HideFlags.DontSave;
                victimAnim = victimRoot.GetComponentInChildren<Animation>();
                if (victimAnim != null)
                {
                    victimAnim.playAutomatically = false;
                    victimAnim.Stop();
                    victimAnim.cullingType = AnimationCullingType.AlwaysAnimate;
                }
                foreach (var smr in victimRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    smr.updateWhenOffscreen = true;
                    smr.shadowCastingMode = ShadowCastingMode.Off;
                    smr.receiveShadows = false;
                }
                victimRoot.SetActive(false);
            }
        }

        static void SwapHeroMaterials(GameObject targetRoot, GameObject kiraPrefab, GameObject standPrefab)
        {
            var matMap = new System.Collections.Generic.Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            CollectMaterials(kiraPrefab, matMap);
            CollectMaterials(standPrefab, matMap);

            foreach (var r in targetRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name == "BtdTunnelMesh" || r.name == "BtdSpeedlineMesh") continue;
                var shared = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    var m = shared[i];
                    if (m == null) continue;
                    string baseName = m.name.Replace(" (Instance)", "");
                    if (matMap.TryGetValue(baseName, out var replacement) && replacement != null)
                    {
                        shared[i] = replacement;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = shared;
            }
        }

        static void CollectMaterials(GameObject prefab, System.Collections.Generic.Dictionary<string, Material> map)
        {
            if (prefab == null) return;
            foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
            {
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    string key = m.name.Replace(" (Instance)", "");
                    if (!map.ContainsKey(key)) map[key] = m;
                }
            }
        }

        void SampleVictim(string clipName, float normT, bool forceEditSampling)
        {
            if (victimAnim == null || clipName == null) return;
            var st = victimAnim[clipName];
            if (st == null || st.clip == null) return;
            float t = Mathf.Clamp01(normT) * Mathf.Max(0f, st.length - 0.005f);
            if (Application.isPlaying && !forceEditSampling)
            {
                st.wrapMode = WrapMode.ClampForever;
                victimAnim.Play(clipName);
                st.time = t;
                st.speed = 0f;
                st.weight = 1f;
                st.enabled = true;
                victimAnim.Sample();
            }
            else
            {
                st.clip.SampleAnimation(victimAnim.gameObject, t);
            }
        }

        internal void SetEditModeSkinRecalc(bool enable)
        {
            if (theaterRoot == null) return;
            foreach (var smr in theaterRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                smr.forceMatrixRecalculationPerRender = enable;
        }

        internal void SetTheaterVisible(bool visible)
        {
            theaterActive = visible;
            if (theaterRoot != null && theaterRoot.activeSelf != visible)
                theaterRoot.SetActive(visible);
        }

        static string ResolveVictimLoadout(Simulation world, KiraCombo combo)
        {
            if (world != null && combo != null && combo.TriggerAttackerId >= 0)
            {
                var u = world.GetUnit(combo.TriggerAttackerId);
                if (u != null && !string.IsNullOrEmpty(u.Loadout))
                    return u.Loadout;
            }
            return Loadouts.Bruno;
        }

        static string ResolveVictimStaggerClip(Animation anim)
        {
            if (anim == null) return null;
            if (anim["stun"] != null) return "stun";
            if (anim["hurt"] != null) return "hurt";
            if (anim["stand"] != null) return "stand";
            if (anim["idle"] != null) return "idle";
            return ResolveVictimBlastClip(anim);
        }

        static string ResolveVictimBlastClip(Animation anim)
        {
            if (anim == null) return null;
            if (anim["dmg_blow_up"] != null) return "dmg_blow_up";
            if (anim["knockback"] != null) return "knockback";
            if (anim["hurt"] != null) return "hurt";
            if (anim["flail"] != null) return "flail";
            if (anim["stun"] != null) return "stun";
            if (anim["stand"] != null) return "stand";
            return anim["idle"] != null ? "idle" : null;
        }

        static GameObject CreateQuadChild(string name, Transform parent, Material mat, out MeshRenderer mr)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = unitQuadMesh;
            mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.enabled = false;
            return go;
        }

        static Light CreatePointLight(string name, Transform parent, float range)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = range;
            l.intensity = 0f;
            l.shadows = LightShadows.None;
            l.enabled = false;
            return l;
        }

        static Mesh BuildUnitQuad(string name)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildDomeSphere(string name, int lonSegs, int latSegs, float radius)
        {
            var verts = new Vector3[(lonSegs + 1) * (latSegs + 1)];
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
                    verts[vi] = new Vector3(sp * Mathf.Cos(theta), cp, sp * Mathf.Sin(theta)) * radius;
                    uvs[vi] = new Vector2(u, v);
                    vi++;
                }
            }
            int ti = 0, stride = lonSegs + 1;
            for (int lat = 0; lat < latSegs; lat++)
                for (int lon = 0; lon < lonSegs; lon++)
                {
                    int a = lat * stride + lon, b = a + stride;
                    tris[ti++] = a; tris[ti++] = a + 1; tris[ti++] = b;
                    tris[ti++] = a + 1; tris[ti++] = b + 1; tris[ti++] = b;
                }
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.vertices = verts; m.uv = uvs; m.triangles = tris; m.RecalculateBounds();
            return m;
        }

        static Mesh BuildHemisphere(string name, int lonSegs, int latSegs)
        {
            var verts = new Vector3[(lonSegs + 1) * (latSegs + 1)];
            var norms = new Vector3[verts.Length];
            var tris = new int[lonSegs * latSegs * 6];
            int vi = 0;
            for (int lat = 0; lat <= latSegs; lat++)
            {
                float phi = (lat / (float)latSegs) * (Mathf.PI * 0.5f);
                float sp = Mathf.Sin(phi), cp = Mathf.Cos(phi);
                for (int lon = 0; lon <= lonSegs; lon++)
                {
                    float theta = (lon / (float)lonSegs) * Mathf.PI * 2f;
                    var n = new Vector3(cp * Mathf.Cos(theta), sp, cp * Mathf.Sin(theta));
                    verts[vi] = n; norms[vi] = n; vi++;
                }
            }
            int ti = 0, stride = lonSegs + 1;
            for (int lat = 0; lat < latSegs; lat++)
                for (int lon = 0; lon < lonSegs; lon++)
                {
                    int a = lat * stride + lon, b = a + stride;
                    tris[ti++] = a; tris[ti++] = b; tris[ti++] = a + 1;
                    tris[ti++] = a + 1; tris[ti++] = b; tris[ti++] = b + 1;
                }
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.vertices = verts; m.normals = norms; m.triangles = tris; m.RecalculateBounds();
            return m;
        }

        static Mesh BuildShardMesh(string name)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.vertices = new[]
            {
                new Vector3(0f, 0.85f, 0f),
                new Vector3(0.45f, -0.15f, 0.30f),
                new Vector3(-0.42f, -0.10f, 0.35f),
                new Vector3(-0.35f, -0.20f, -0.42f),
                new Vector3(0.38f, -0.12f, -0.38f),
                new Vector3(0f, -0.75f, 0f),
            };
            m.triangles = new[] { 0,1,2, 0,2,3, 0,3,4, 0,4,1, 5,2,1, 5,3,2, 5,4,3, 5,1,4 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Color WithAlpha(Color c, float a) { c.a = Mathf.Clamp01(a); return c; }
    }
}
