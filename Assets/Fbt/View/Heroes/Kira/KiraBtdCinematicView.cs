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
    /// Authentic 1-to-1 JoJo ASBR (<c>4kwk01ghh1</c>) 3D Bites the Dust cinematic theater for Kosaku Kawajiri
    /// at native 1.0x ASBR speed (30 fps, <c>13.20 s</c>: Scene 1 finger-forward + Killer Queen pose straight into
    /// Killer Queen inside the eye and the full temporal singularity rewind, handing off smoothly to Kira's
    /// in-world <c>btd_return</c> triumph animation while the remaining synced ASBR audio finishes).
    /// </summary>
    internal sealed class KiraBtdCinematicView
    {
        internal static readonly Vector3 StageOrigin = new Vector3(0f, -240f, 0f);

        // Native 1.00x ASBR 30 fps timeline (13.20 s cinema = 1.50 s Scene 1 + 11.70 s Atk[60..411]);
        // the final 3.40 s Atk_e[0..101] ("Fuhahaha! Modotta zo!") plays on Kira's real hero model standing in Fuyuki!
        const float NativeDuration = 13.20f;
        const float CutTurnEnd = 0.30f;                     // cut f=14..23   (9 frames @ 30fps = 0.30s — turn + finger forward!)
        const float CutPartEnd = 1.50f;                     // cut f=23..43.5 (dramatic JoJo hold w/ Killer Queen — zero head-grab!)
        const float MainVoiceStartTime = CutPartEnd + 1.08f;// 2.58s: right after BtdCutVoice finishes "Daisan no Bakudan!", inside BtdMainVoice's 0..1.18s silence
        const float EyePartEnd = CutPartEnd + 2.333f;       // 3.833s: atk f=60..130  (70 frames @ 30fps = 2.333s)
        const float VictimPartEnd = CutPartEnd + 3.567f;    // 5.067s: atk f=131..167 (37 frames @ 30fps = 1.233s)
        const float LungeClickTime = CutPartEnd + 4.050f;   // 5.550s: atk f=181.5    (exact ASBR Killer Queen thumb-click!)
        const float LungePartEnd = CutPartEnd + 4.367f;     // 5.867s: atk f=168..191 (24 frames @ 30fps = 0.800s)
        const float BlastPartEnd = CutPartEnd + 4.867f;     // 6.367s: atk f=192..206 (15 frames @ 30fps = 0.500s)
        const float ReverseImplodeEnd = CutPartEnd + 6.150f;// 7.650s: atk f=207..245 (reverse explosion implosion into cosmic tunnel!)
        const float CosmosClickStart = CutPartEnd + 9.300f; // 10.800s: atk f=339     (Kosaku's fist click spark in cosmos)
        const float CosmosClickEnd = CutPartEnd + 9.780f;   // 11.280s: atk f=353.4
        const float CosmosPartEnd = NativeDuration;         // 13.200s: atk f=375..411 (spaghetti vortex suck-in into blinding temporal singularity flash!)
        const float PostRewindVeilDuration = 0.48f;
        const float FbxFrameRate = 30f;

        const byte VisKira = 1;
        const byte VisStand = 2;
        const byte VisMini = 4;
        const byte VisVictim = 8;

        static readonly int IdBgTex = Shader.PropertyToID("_BgTex");
        static readonly int IdBg2Tex = Shader.PropertyToID("_Bg2Tex");
        static readonly int IdStarTex = Shader.PropertyToID("_StarTex");
        static readonly int IdCosmosParams = Shader.PropertyToID("_CosmosParams");
        static readonly int IdTunnelAxis = Shader.PropertyToID("_TunnelAxis");
        static readonly int IdFlashColor = Shader.PropertyToID("_FlashColor");

        static readonly int IdTunnelParams = Shader.PropertyToID("_TunnelParams");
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
        static Material trueTunnelMat;
        static Material suctionLinesMat;
        static Material eyeApertureMat;
        static Material flashVeilMat;
        static Material btdExp00Mat;
        static Material btdExp03Mat;
        static Material shaBlastMat;

        static Mesh domeSphereMesh;
        static Mesh trueTunnelMesh;
        static Mesh suctionLinesMesh;
        static Mesh unitQuadMesh;
        static Mesh fullscreenQuadMesh;
        static Mesh hemisphereMesh;

        static Texture2D texBg01;
        static Texture2D texBg02;
        static Texture2D texDust01;
        static Texture2D texEye01;
        static Texture2D texEye02;
        static Texture2D texExp00;
        static Texture2D texExp03;

        // Pooled theater hierarchy (disabled when idle, destroyed cleanly on Dispose).
        GameObject theaterRoot;
        GameObject audioRoot;
        GameObject cinemaInstance;
        Animation cinemaAnim;
        AnimationClip cinemaClip;

        SkinnedMeshRenderer[] kiraRenderers;
        SkinnedMeshRenderer[] standRenderers;
        SkinnedMeshRenderer[] kiraFinRenderers;
        SkinnedMeshRenderer[] standFinRenderers;
        GameObject miniKqNode;
        Transform camPosTr;
        Transform camTargetTr;
        Transform camUpTr;
        Transform victimRootTr;
        Transform tunnelStartTr;
        Transform tunnelEndTr;

        MeshRenderer cosmosDomeRenderer;
        MeshRenderer trueTunnelRenderer;
        MeshRenderer suctionLinesRenderer;
        MeshRenderer eyeOverlayRenderer;
        MeshRenderer flashVeilRenderer;

        Light keyLight;
        Light rimLight;
        Light faceFillLight;
        Light blastLight;

        AudioSource cinemaSfxSource;
        AudioSource cinemaVoiceSource;

        GameObject victimRoot;
        GameObject victimPrefabRef;
        Renderer[] victimRenderers;
        Bodygroups victimBodygroups;
        Transform victimHeadBone;
        Animation victimAnim;
        string victimLoadout;
        bool victimSwappedMats;

        MaterialPropertyBlock cosmosMpb;
        MaterialPropertyBlock tunnelMpb;
        MaterialPropertyBlock suctionMpb;
        MaterialPropertyBlock eyeMpb;
        MaterialPropertyBlock veilMpb;
        MaterialPropertyBlock blastMpb;

        bool theaterActive;
        int lastCutSegment = -1;
        float lastAppliedElapsed = -1f;
        float postRewindVeilRemaining;
        int audioBeatMask;
        bool katakanaCutFired;
        bool katakanaVictimFired;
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
            if (trueTunnelMat != null) VfxPlayer.EnqueueMaterialWarmup(trueTunnelMat);
            if (suctionLinesMat != null) VfxPlayer.EnqueueMaterialWarmup(suctionLinesMat);
            if (eyeApertureMat != null) VfxPlayer.EnqueueMaterialWarmup(eyeApertureMat);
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
            ViewRuntimeUtils.DestroySafe(ref trueTunnelMat);
            ViewRuntimeUtils.DestroySafe(ref suctionLinesMat);
            ViewRuntimeUtils.DestroySafe(ref eyeApertureMat);
            ViewRuntimeUtils.DestroySafe(ref flashVeilMat);
            ViewRuntimeUtils.DestroySafe(ref btdExp00Mat);
            ViewRuntimeUtils.DestroySafe(ref btdExp03Mat);
            ViewRuntimeUtils.DestroySafe(ref shaBlastMat);
            ViewRuntimeUtils.DestroySafe(ref domeSphereMesh);
            ViewRuntimeUtils.DestroySafe(ref trueTunnelMesh);
            ViewRuntimeUtils.DestroySafe(ref suctionLinesMesh);
            ViewRuntimeUtils.DestroySafe(ref unitQuadMesh);
            ViewRuntimeUtils.DestroySafe(ref fullscreenQuadMesh);
            ViewRuntimeUtils.DestroySafe(ref hemisphereMesh);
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
                }

                var shTunnel = Resources.Load<Shader>("Vfx/Kira/BtdTunnel") ?? ViewRuntimeUtils.ResolveShader(null, "Fbt/KiraBtdTunnel");
                if (shTunnel != null)
                {
                    trueTunnelMat = new Material(shTunnel) { name = "FbtBtdTrueTunnelMat", hideFlags = HideFlags.HideAndDontSave, renderQueue = (int)RenderQueue.Transparent - 20 };
                    if (texBg01 != null) trueTunnelMat.SetTexture(IdBgTex, texBg01);
                    if (texBg02 != null) trueTunnelMat.SetTexture(IdBg2Tex, texBg02);
                    if (texDust01 != null) trueTunnelMat.SetTexture(IdStarTex, texDust01);

                    suctionLinesMat = new Material(shTunnel) { name = "FbtBtdSuctionLinesMat", hideFlags = HideFlags.HideAndDontSave, renderQueue = (int)RenderQueue.Transparent - 10 };
                }

                var shPortal = Resources.Load<Shader>("Vfx/Kira/BtdEyePortal") ?? ViewRuntimeUtils.ResolveShader(null, "Fbt/KiraBtdEyePortal");
                if (shPortal != null)
                {
                    eyeApertureMat = new Material(shPortal) { name = "FbtBtdEyeApertureMat", hideFlags = HideFlags.HideAndDontSave, renderQueue = (int)RenderQueue.Transparent + 80 };
                    if (texEye01 != null) eyeApertureMat.SetTexture(IdEyeTex, texEye01);
                    if (texEye02 != null) eyeApertureMat.SetTexture(IdFlowTex, texEye02);
                    eyeApertureMat.SetFloat(IdZTest, (float)CompareFunction.Always);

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

            if (domeSphereMesh == null) domeSphereMesh = BuildDomeSphere("FbtBtdCosmosDome", 64, 36, 120f);
            if (trueTunnelMesh == null) trueTunnelMesh = BuildTaperedTube("FbtBtdTrueTunnel", 64, 48, 5.45f, 1.85f);
            if (suctionLinesMesh == null) suctionLinesMesh = BuildTaperedTube("FbtBtdSuctionLines", 64, 24, 4.35f, 1.15f);
            if (unitQuadMesh == null) unitQuadMesh = BuildUnitQuad("FbtBtdQuad", hugeBounds: false);
            if (fullscreenQuadMesh == null) fullscreenQuadMesh = BuildUnitQuad("FbtBtdFullscreenQuad", hugeBounds: true);
            if (hemisphereMesh == null) hemisphereMesh = BuildHemisphere("FbtBtdShockDome", 24, 12);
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
            katakanaVictimFired = false;
            katakanaBlastFired = false;
            StopCinemaAudio();
            SetTheaterVisible(false);
        }

        void FinishTheaterIntoWorldReturn()
        {
            lastCutSegment = -1;
            lastAppliedElapsed = -1f;
            audioBeatMask = 0;
            katakanaCutFired = false;
            katakanaVictimFired = false;
            katakanaBlastFired = false;
            // Hide the dark theater and hand camera back to Fuyuki, while keeping BtdMainSe/Voice playing its final 3.40 s
            // ("Fuhahaha! Modotta zo!") in sync with Kira's in-world btd_return triumph animation!
            SetTheaterVisible(false);
            postRewindVeilRemaining = PostRewindVeilDuration;
        }

        public void SetAudioPaused(bool paused)
        {
            UnitViews.PauseSource(cinemaSfxSource, paused);
            UnitViews.PauseSource(cinemaVoiceSource, paused);
        }

        void StopCinemaAudio()
        {
            if (cinemaSfxSource != null) { cinemaSfxSource.Stop(); cinemaSfxSource.clip = null; }
            if (cinemaVoiceSource != null) { cinemaVoiceSource.Stop(); cinemaVoiceSource.clip = null; }
        }

        public void Clear()
        {
            postRewindVeilRemaining = 0f;
            ResetPlaybackState();
        }

        public void Dispose()
        {
            postRewindVeilRemaining = 0f;
            StopCinemaAudio();
            SetTheaterVisible(false);
            if (victimRoot != null)
            {
                ViewRuntimeUtils.DestroySafe(victimRoot);
                victimRoot = null;
            }
            victimPrefabRef = null;
            victimRenderers = null;
            victimBodygroups = null;
            victimHeadBone = null;
            victimAnim = null;
            victimLoadout = null;
            victimSwappedMats = false;
            if (theaterRoot != null)
            {
                ViewRuntimeUtils.DestroySafe(theaterRoot);
                theaterRoot = null;
            }
            if (audioRoot != null)
            {
                ViewRuntimeUtils.DestroySafe(audioRoot);
                audioRoot = null;
            }
            cinemaInstance = null;
            cinemaAnim = null;
            cinemaClip = null;
            kiraRenderers = null;
            standRenderers = null;
            kiraFinRenderers = null;
            standFinRenderers = null;
            miniKqNode = null;
            camPosTr = camTargetTr = camUpTr = victimRootTr = tunnelStartTr = tunnelEndTr = null;
            cosmosDomeRenderer = trueTunnelRenderer = suctionLinesRenderer = null;
            eyeOverlayRenderer = flashVeilRenderer = null;
            keyLight = rimLight = faceFillLight = blastLight = null;
            cinemaSfxSource = cinemaVoiceSource = null;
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
                    if (combo != null && combo.Stage == KiraBtdStage.FateLoop && kira != null && kira.IsAlive)
                        FinishTheaterIntoWorldReturn();
                    else
                        ResetPlaybackState();
                }
                else if (kira == null || !kira.IsAlive)
                {
                    StopCinemaAudio();
                }
                else if (!paused)
                {
                    float sfxVol = Mathf.Clamp01(GameSettings.Current.SfxVolume);
                    if (cinemaSfxSource != null && cinemaSfxSource.isPlaying)
                        cinemaSfxSource.volume = sfxVol * 0.96f;
                    if (cinemaVoiceSource != null && cinemaVoiceSource.isPlaying)
                        cinemaVoiceSource.volume = sfxVol * 1.00f;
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
                katakanaVictimFired = false;
                katakanaBlastFired = false;
                lastCutSegment = -1;
            }
            lastAppliedElapsed = elapsed;

            string vLoadout = ResolveVictimLoadout(world, combo);
            GameObject kosakuPrefab = owner?.ResolveKiraKosakuModel();
            GameObject standPrefab = owner?.ResolveHeroPrefabForCinematic(Loadouts.KiraStand);
            GameObject victimPrefab = (combo != null && combo.TriggerAttackerId >= 0 ? owner?.GetUnitModelPrefab(combo.TriggerAttackerId) : null)
                ?? owner?.ResolveHeroPrefabForCinematic(vLoadout);
            EnsureTheaterBuilt(kosakuPrefab, standPrefab, victimPrefab, vLoadout);
            SetTheaterVisible(true);

            StepCinematicAudio(elapsed, duration, paused);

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
                SmoothRate = 0f,
                SnapOnEnter = true,
                SnapImmediate = true, // Exact 1-to-1 ASBR keyframed camera pose — zero FollowCamera lag or clipping into Kosaku!
                FieldOfView = fovDeg,
                DutchRollDegrees = dutchDeg,
                NearClipPlane = 0.02f, // Prevents slicing Kosaku on close-ups and reveals 8cm 4klq01mini inside the eye!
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
            if (cam == null || flashVeilMat == null || fullscreenQuadMesh == null) return;

            float k = Mathf.Clamp01(postRewindVeilRemaining / PostRewindVeilDuration);
            float alpha = k * k * 0.90f;
            veilMpb ??= new MaterialPropertyBlock();
            veilMpb.Clear();
            veilMpb.SetVector(IdParams, new Vector4(2f, 0.30f, Time.time, alpha));
            veilMpb.SetColor(IdColorA, new Color(1.00f, 0.96f, 0.92f, 1f));
            veilMpb.SetColor(IdColorB, new Color(0.68f, 0.28f, 1.00f, 1f));

            // Fullscreen clip-space quad — completely immune to camera movement/shake, zero white rectangle edges!
            Matrix4x4 mat = Matrix4x4.TRS(cam.transform.position + cam.transform.forward * 2f, Quaternion.identity, Vector3.one);
            Graphics.DrawMesh(fullscreenQuadMesh, mat, flashVeilMat, 0, cam, 0, veilMpb, ShadowCastingMode.Off, receiveShadows: false);
        }

        void StepCinematicAudio(float t, float duration, bool paused)
        {
            if (paused) return;
            float scale = NativeDuration / Mathf.Max(2.0f, duration);
            float st = t * scale;
            float sfxVol = Mathf.Clamp01(GameSettings.Current.SfxVolume);

            if (cinemaSfxSource != null && cinemaSfxSource.isPlaying)
                cinemaSfxSource.volume = sfxVol * 0.96f;
            if (cinemaVoiceSource != null && cinemaVoiceSource.isPlaying)
                cinemaVoiceSource.volume = sfxVol * 1.00f;

            // Track 1 (0.00 s): Synced Scene 1 Cut SFX (1.50 s) + pure Kosaku voice ("Killer Queen! Daisan no Bakudan!", 2.55 s, ZERO Hayato!)
            if ((audioBeatMask & 1) == 0 && st >= 0.00f)
            {
                audioBeatMask |= 1;
                UnitViews.LoadClip(KiraAudioBank.SfxBtdMainSe)?.LoadAudioData();
                UnitViews.LoadClip(KiraAudioBank.VoiceBtdMain)?.LoadAudioData();
                PlayTrack(cinemaSfxSource, KiraAudioBank.SfxBtdCutSe, sfxVol * 0.94f);
                PlayTrack(cinemaVoiceSource, KiraAudioBank.VoiceBtdCut, sfxVol * 1.00f);
            }

            // Track 2a (1.50 s): Native 1.0x ASBR Main SFX starts right on the hard cut into Killer Queen inside the eye.
            if ((audioBeatMask & 2) == 0 && st >= CutPartEnd)
            {
                audioBeatMask |= 2;
                PlayTrack(cinemaSfxSource, KiraAudioBank.SfxBtdMainSe, sfxVol * 0.96f);
            }

            // Track 2b (2.58 s): Native 1.0x ASBR Main Voice starts right after BtdCutVoice finishes "Daisan no Bakudan!",
            // seeking to (st - CutPartEnd) (~1.08 s, inside BtdMainVoice's 0..1.18 s silence) so "Bites za Dusto!",
            // "Yatta zo! Hatsudou shita zo!", and "Fuhahaha! Modotta zo!" remain sample-synced 1-to-1 with Atk[60..411]!
            if ((audioBeatMask & 64) == 0 && st >= MainVoiceStartTime)
            {
                audioBeatMask |= 64;
                float seek = Mathf.Max(0f, st - CutPartEnd);
                PlayTrack(cinemaVoiceSource, KiraAudioBank.VoiceBtdMain, sfxVol * 1.00f, seek);
            }

            // Subtle camera shakes synced cleanly to the native ASBR SFX peaks (NO extra stacked SFX spam!)
            if ((audioBeatMask & 4) == 0 && st >= LungeClickTime)
            {
                audioBeatMask |= 4;
                FollowCamera.Shake(4.8f, 0.14f);
            }
            if ((audioBeatMask & 8) == 0 && st >= LungePartEnd)
            {
                audioBeatMask |= 8;
                FollowCamera.Shake(10.0f, 0.45f);
            }
            if ((audioBeatMask & 16) == 0 && st >= BlastPartEnd)
            {
                audioBeatMask |= 16;
                FollowCamera.Shake(4.2f, 0.24f);
            }
            if ((audioBeatMask & 32) == 0 && st >= CosmosPartEnd - 0.15f)
            {
                audioBeatMask |= 32;
                FollowCamera.Shake(5.5f, 0.22f);
            }
        }

        static void PlayTrack(AudioSource src, string clipPath, float volume, float startTime = 0f)
        {
            if (src == null || string.IsNullOrEmpty(clipPath)) return;
            var clip = UnitViews.LoadClip(clipPath);
            if (clip == null) return;
            if (clip.loadState == AudioDataLoadState.Unloaded)
                clip.LoadAudioData();
            src.Stop();
            src.clip = clip;
            src.volume = Mathf.Clamp01(volume);
            float clampedTime = startTime > 0f ? Mathf.Clamp(startTime, 0f, Mathf.Max(0f, clip.length - 0.02f)) : 0f;
            src.time = clampedTime;
            src.Play();
            if (clampedTime > 0f && Mathf.Abs(src.time - clampedTime) > 0.05f)
                src.time = clampedTime;
        }

        /// <summary>
        /// Maps cinematic playback time (<c>0..13.20 s</c>) onto exact ASBR 30 fps timeline frames:
        /// Scene 1 (finger forward + Killer Queen pose, zero head-grab / Stand send-out) cuts directly into
        /// Killer Queen inside the eye and continuous 1.0x <c>Atk[60..411]</c>, synced 1-to-1 with
        /// <c>BtdCutSe/Voice</c> and <c>BtdMainSe/Voice</c> up to the white singularity flash
        /// (after which <c>btd_return</c> plays directly on Kira's hero model standing in the real world).
        /// </summary>
        static float MapTimeToAsbrFrame(float t, float duration, out int cutBucket)
        {
            float scale = NativeDuration / Mathf.Max(2.0f, duration);
            float st = t * scale;

            // Seg 0 (0.00..1.50s): 4kwk01ghh1_cut f=14..43.5 — snappy 1.0x turn + finger forward (0.00..0.30s, f=14..23),
            // then dramatic slow-mo JoJo hold w/ Killer Queen rising behind Kosaku's shoulder (0.30..1.50s, f=23..43.5).
            if (st < CutPartEnd)
            {
                cutBucket = 0;
                if (st < CutTurnEnd)
                    return 14f + st * FbxFrameRate;
                float holdU = Mathf.Clamp01((st - CutTurnEnd) / (CutPartEnd - CutTurnEnd));
                return Mathf.Lerp(23f, 43.5f, holdU);
            }
            // Seg 2..7 (1.50..13.20s): CONTINUOUS 4kwk01ghh1_atk f=60..411 @ EXACT 30fps (1.0x!) — 1-to-1 with BtdMainSe/Voice!
            float atkF = Mathf.Min(411f, 60f + (st - CutPartEnd) * FbxFrameRate);
            if (atkF <= 130.5f) cutBucket = 2;       // Inside eye (Mini KQ + zoom 43.5 -> 81.2mm + "Bites za Dusto!")
            else if (atkF <= 191.5f) cutBucket = 3;  // Victim brace (131..167) -> Killer Queen lunge click (168..191)
            else if (atkF <= 206.5f) cutBucket = 4;  // MASSIVE 3D volumetric explosion on victim (192..206)
            else if (atkF <= 291.5f) cutBucket = 5;  // Reverse implosion -> 90m cosmic tunnel & weightless tumble (207..291)
            else if (atkF <= 363.5f) cutBucket = 6;  // Ecstasy head-back close-up + maniacal fist click ("Yatta zo!") (292..363)
            else cutBucket = 7;                      // Spaghetti vortex suck-in -> blinding white temporal singularity flash (364..411)
            return 170f + atkF;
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
                    var animSt = cinemaAnim[cinemaClip.name];
                    if (animSt != null)
                    {
                        animSt.wrapMode = WrapMode.ClampForever;
                        cinemaAnim.Play(cinemaClip.name);
                        animSt.time = sampleSec;
                        animSt.speed = 0f;
                        animSt.weight = 1f;
                        animSt.enabled = true;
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

            // Cinematic camera clearance pullback on ultra-tight Kosaku close-ups ONLY (tapers to 0 before cut 7 vortex suck-in
            // so Killer Queen & Kosaku spaghetti suck-in frames 1-to-1 with original ASBR!).
            float st = t * (NativeDuration / Mathf.Max(2.0f, duration));
            float atkFrame = fbxFrame - 170f;
            if (cutId == 0)
            {
                camPos -= camFwd * 0.24f;
            }
            else if (cutId == 6)
            {
                float c6u = Mathf.Clamp01((atkFrame - 292f) / (364f - 292f));
                float fadeEnd = 1f - Mathf.SmoothStep(0.68f, 0.96f, c6u);
                float back = Mathf.Lerp(0.60f, 0.22f, Mathf.SmoothStep(0f, 1f, c6u)) * fadeEnd;
                float lift = Mathf.Lerp(0.14f, 0.03f, Mathf.SmoothStep(0f, 1f, c6u)) * fadeEnd;
                float side = Mathf.Lerp(-0.10f, 0.0f, Mathf.SmoothStep(0f, 0.7f, c6u)) * fadeEnd;
                camPos += -camFwd * back + (camRot * Vector3.up) * lift + (camRot * Vector3.right) * side;
                lookTarget += (camRot * Vector3.up) * (lift * 0.45f) + (camRot * Vector3.right) * (side * 0.35f);
                camFwd = (lookTarget - camPos).sqrMagnitude > 1e-6f ? (lookTarget - camPos).normalized : camFwd;
                camRot = Quaternion.LookRotation(camFwd, Vector3.up) * Quaternion.AngleAxis(dutchDeg, Vector3.forward);
            }

            // Exact 1-to-1 ASBR handoff: Killer Queen swaps to 22-bone spaghetti-vortex mesh (4klq01fin1) at atkF == 365,
            // and Kosaku swaps to 22-bone spaghetti-vortex mesh (4kwk01fin1) at atkF == 375 as both get sucked down the tunnel!
            bool inVictimCloseUp = inLunge && atkFrame < 167f;
            bool showKira = inCut || (inCosmos && atkFrame < 375f) || inLanding;
            bool showKiraFin = inCosmos && atkFrame >= 375f;
            bool showStand = inCut || (inLunge && atkFrame >= 168f) || (inCosmos && atkFrame < 365f);
            bool showStandFin = inCosmos && atkFrame >= 365f;
            bool showMini = inEye;
            bool showVictim = inVictimCloseUp || inBlast;

            SetRenderersEnabled(kiraRenderers, showKira);
            SetRenderersEnabled(kiraFinRenderers, showKiraFin);
            SetRenderersEnabled(standRenderers, showStand);
            SetRenderersEnabled(standFinRenderers, showStandFin);
            if (miniKqNode != null) miniKqNode.SetActive(showMini);

            // Pose the real 3D Victim Hero with universal live head/eye-tracked framing during Dread Close-Up (131..167)
            // and grounded volumetric recoil during Detonation (192..206) — zero foot-pivot wobble, zero T-pose, full Bodygroups!
            Vector3 victimPos = victimRootTr != null ? victimRootTr.position : origin;
            Vector3 blastBasePos = new Vector3(victimPos.x, Mathf.Max(origin.y, victimPos.y), victimPos.z);
            float victimDreadU = inVictimCloseUp
                ? Mathf.Clamp01((st - EyePartEnd) / Mathf.Max(0.05f, VictimPartEnd - EyePartEnd))
                : 0f;
            float victimPushU = 0f;
            Vector3 victimEyePos = victimPos + Vector3.up * 1.60f;
            Vector3 victimFrontDir = Vector3.forward;
            if (victimRoot != null)
            {
                victimRoot.SetActive(showVictim);
                if (showVictim)
                {
                    if (inBlast)
                    {
                        float bu = Mathf.Clamp01((st - LungePartEnd) / Mathf.Max(0.05f, BlastPartEnd - LungePartEnd));
                        float recoil = 1f - Mathf.Pow(1f - bu, 2.5f);
                        Vector3 awayFromCam = (blastBasePos - camPos); awayFromCam.y = 0f;
                        awayFromCam = awayFromCam.sqrMagnitude > 1e-4f ? awayFromCam.normalized : Vector3.forward;
                        Vector3 faceBack = (-awayFromCam).sqrMagnitude > 1e-4f ? -awayFromCam : Vector3.back;
                        string blastClip = ResolveVictimBlastClip(victimAnim, out float blastStartFrac, out float blastEndFrac);
                        victimRoot.transform.SetPositionAndRotation(blastBasePos, Quaternion.LookRotation(faceBack, Vector3.up));
                        SampleVictimFrac(blastClip, Mathf.Lerp(blastStartFrac, blastEndFrac, bu), forceEditSampling);
                        Vector3 sampledEye = ResolveVictimEyePosition(blastBasePos);
                        float blastHeightComp = Mathf.Clamp(1.66f - (sampledEye.y - blastBasePos.y), -0.15f, 0.42f);
                        victimRoot.transform.position = blastBasePos
                            + awayFromCam * (recoil * 1.15f)
                            + Vector3.up * (0.20f + blastHeightComp + Mathf.Sin(bu * Mathf.PI * 0.85f) * 1.32f);
                        victimRoot.transform.rotation = Quaternion.LookRotation(faceBack, Vector3.up) * Quaternion.Euler(-12f - recoil * 55f, 0f, bu * 26f);
                        victimEyePos = ResolveVictimEyePosition(victimRoot.transform.position);
                    }
                    else
                    {
                        // Beat 3a (atkF 131..167): Plant victim cleanly on stage, play live slow-motion dread clip + Bodygroups,
                        // then lock a hero-normalized JoJo push-in + subtle Vertigo dolly-zoom + Dutch roll onto their actual live eyes!
                        Vector3 toCam = camPos - victimPos; toCam.y = 0f;
                        victimFrontDir = toCam.sqrMagnitude > 1e-4f ? toCam.normalized : Vector3.forward;
                        Vector3 plantedPos = new Vector3(victimPos.x, origin.y, victimPos.z);
                        Quaternion baseRot = Quaternion.LookRotation(victimFrontDir, Vector3.up);
                        victimRoot.transform.SetPositionAndRotation(plantedPos, baseRot);

                        string dreadClip = ResolveVictimDreadClip(victimAnim, out float dreadStartFrac, out float dreadPlaySpeed, out bool dreadLoops);
                        float dreadSpan = VictimPartEnd - EyePartEnd;
                        // Subtle time-dilation deceleration as Killer Queen's gaze freezes the victim in place (zero wobble!).
                        float slowSec = (victimDreadU - 0.22f * victimDreadU * victimDreadU) * dreadSpan * dreadPlaySpeed;
                        SampleVictimTimeline(dreadClip, dreadStartFrac, slowSec, dreadLoops, forceEditSampling);

                        victimEyePos = ResolveVictimEyePosition(plantedPos);
                        float headHeight = Mathf.Clamp(victimEyePos.y - plantedPos.y, 0.85f, 2.25f);
                        // Keep minimum scale >= 1.0 so stylized shorter heroes (Zenitsu, Billy, Len) keep generous headroom at peak zoom!
                        float sizeScale = Mathf.Clamp(headHeight / 1.72f, 1.00f, 1.12f);

                        float smoothU = Mathf.SmoothStep(0f, 1f, victimDreadU);
                        float accelU = victimDreadU * victimDreadU * (0.35f + 0.65f * victimDreadU);
                        victimPushU = Mathf.Lerp(smoothU, accelU, 0.55f);

                        Vector3 sideAxis = Vector3.Cross(Vector3.up, victimFrontDir).normalized;
                        float dist = Mathf.Lerp(1.98f, 1.08f, victimPushU) * sizeScale;
                        fovDeg = Mathf.Lerp(33.5f, 23.5f, victimPushU);
                        float lateralShift = Mathf.Lerp(0.10f, 0.0f, smoothU) * sizeScale;
                        float camVertOff = Mathf.Lerp(-0.08f, -0.01f, victimPushU);
                        float lookVertOff = Mathf.Lerp(-0.14f, 0.01f, victimPushU) * sizeScale;

                        camPos = victimEyePos + victimFrontDir * dist + sideAxis * lateralShift + Vector3.up * camVertOff;
                        lookTarget = victimEyePos + Vector3.up * lookVertOff;
                        dutchDeg = -9.5f * smoothU;
                        camFwd = (lookTarget - camPos).sqrMagnitude > 1e-6f ? (lookTarget - camPos).normalized : -victimFrontDir;
                        camRot = Quaternion.LookRotation(camFwd, Vector3.up) * Quaternion.AngleAxis(dutchDeg, Vector3.forward);
                    }
                }
            }

            // 1. Real Original ASBR 3D Perspective Horizontal Time-Rewind Tunnel (BtdTunnelStart -> BtdTunnelEnd)
            //    + Concentric 3D Suction Speedlines Cone + Outer 10-Galaxy Deep-Space Cosmos Dome!
            Vector3 tunStart = tunnelStartTr != null ? tunnelStartTr.position : (origin + new Vector3(-0.25f, 1.31f, -19.15f));
            Vector3 tunEnd = tunnelEndTr != null ? tunnelEndTr.position : (origin + new Vector3(-0.25f, 6.01f, 79.99f));
            Vector3 tunVec = tunEnd - tunStart;
            float tunLen = Mathf.Max(20f, tunVec.magnitude);
            Vector3 tunDir = tunVec / tunLen;

            float cosmosProgress = inCosmos ? Mathf.Clamp01((st - BlastPartEnd) / (CosmosPartEnd - BlastPartEnd)) : 0f;
            float tunnelFadeIn = inCosmos ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((st - BlastPartEnd) / 0.35f)) : 0f;
            // Suction ramps violently as Killer Queen (atkF=365) & Kosaku (atkF=375) stretch and spiral into the tunnel throat!
            float suctionU = inCosmos ? Mathf.Lerp(0.32f, 1.0f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((atkFrame - 340f) / 65f))) : 0f;

            if (trueTunnelRenderer != null)
            {
                trueTunnelRenderer.enabled = inCosmos && tunnelFadeIn > 0.01f;
                if (trueTunnelRenderer.enabled)
                {
                    Quaternion tunRot = Quaternion.LookRotation(tunDir, Vector3.up);
                    trueTunnelRenderer.transform.SetPositionAndRotation(tunStart, tunRot);
                    trueTunnelRenderer.transform.localScale = new Vector3(1f, 1f, tunLen);
                    tunnelMpb ??= new MaterialPropertyBlock();
                    tunnelMpb.Clear();
                    tunnelMpb.SetVector(IdTunnelParams, new Vector4(0f, st, suctionU, tunnelFadeIn));
                    trueTunnelRenderer.SetPropertyBlock(tunnelMpb);
                }
            }
            if (suctionLinesRenderer != null)
            {
                suctionLinesRenderer.enabled = inCosmos && tunnelFadeIn > 0.01f;
                if (suctionLinesRenderer.enabled)
                {
                    Quaternion tunRot = Quaternion.LookRotation(tunDir, Vector3.up);
                    suctionLinesRenderer.transform.SetPositionAndRotation(tunStart, tunRot);
                    suctionLinesRenderer.transform.localScale = new Vector3(1f, 1f, tunLen);
                    suctionMpb ??= new MaterialPropertyBlock();
                    suctionMpb.Clear();
                    suctionMpb.SetVector(IdTunnelParams, new Vector4(1f, st, suctionU, tunnelFadeIn * 0.92f));
                    suctionLinesRenderer.SetPropertyBlock(suctionMpb);
                }
            }

            // Outer 360° Rich 10-Galaxy Deep-Space Cosmos Dome (shines right through the open far throat of the 3D tunnel!)
            // Pass exact tunnel vanishing direction (tunDir) when inCosmos so the Singularity Vortex & Chronometer sit DEAD-CENTER
            // at the mouth of the 3D tunnel where Kosaku & Killer Queen get sucked in — NEVER a flat wall behind Kira!
            float warpAmt = inCosmos ? Mathf.SmoothStep(0.35f, 1.0f, cosmosProgress) : 0f;
            float vortexAmt = 0f; // Real 3D BtdTrueTunnel owns the vortex tunnel inCosmos — zero flat painted wall!
            float spinAng = inCosmos ? (st - BlastPartEnd) * 2.4f : st * 0.30f;
            float domeAlpha = (inEye || inBlast) ? 0.0f : (inCosmos ? 1.0f : (inVictimCloseUp ? 0.96f : (inCut ? 0.88f : 0.92f)));
            Vector3 cosmosAxis = inCosmos ? tunDir : camFwd;
            Color domeFlash = inVictimCloseUp
                ? new Color(0.012f, 0.004f, 0.028f, Mathf.Lerp(0.84f, 0.93f, victimPushU))
                : (inLunge
                    ? new Color(0.14f, 0.02f, 0.24f, 0.22f)
                    : new Color(1f, 0.94f, 0.88f, 0f));

            if (cosmosDomeRenderer != null)
            {
                cosmosDomeRenderer.enabled = domeAlpha > 0.01f;
                if (cosmosDomeRenderer.enabled)
                {
                    cosmosDomeRenderer.transform.position = camPos;
                    cosmosMpb ??= new MaterialPropertyBlock();
                    cosmosMpb.Clear();
                    cosmosMpb.SetVector(IdCosmosParams, new Vector4(st, vortexAmt, warpAmt, spinAng));
                    cosmosMpb.SetVector(IdTunnelAxis, new Vector4(cosmosAxis.x, cosmosAxis.y, cosmosAxis.z, domeAlpha));
                    cosmosMpb.SetColor(IdFlashColor, domeFlash);
                    cosmosDomeRenderer.SetPropertyBlock(cosmosMpb);
                }
            }

            // 2. Inside-the-Eye Clip-Space Pupil Vignette (Mode 0) + Victim Dread Manga Concentration Lines (Mode 1)
            if (eyeOverlayRenderer != null)
            {
                bool showOverlay = inEye || inVictimCloseUp;
                eyeOverlayRenderer.enabled = showOverlay;
                if (showOverlay)
                {
                    eyeOverlayRenderer.transform.position = camPos + camFwd * 2f;
                    eyeMpb ??= new MaterialPropertyBlock();
                    eyeMpb.Clear();
                    if (inEye)
                    {
                        float eu = Mathf.Clamp01((st - CutPartEnd) / (EyePartEnd - CutPartEnd));
                        eyeMpb.SetVector(IdParams, new Vector4(0f, eu, st * 1.4f, 0.94f));
                        eyeMpb.SetColor(IdColorA, new Color(1.35f, 0.95f, 0.42f, 1f));
                        eyeMpb.SetColor(IdColorB, new Color(0.95f, 0.24f, 1.35f, 1f));
                    }
                    else
                    {
                        eyeMpb.SetVector(IdParams, new Vector4(1f, victimDreadU, st, 0.94f));
                        eyeMpb.SetColor(IdColorA, new Color(1.30f, 0.86f, 0.44f, 1f));
                        eyeMpb.SetColor(IdColorB, new Color(0.84f, 0.16f, 1.15f, 1f));
                    }
                    eyeOverlayRenderer.SetPropertyBlock(eyeMpb);
                }
            }

            // 3. True Clip-Space Fullscreen Temporal Singularity Flash Veil (ZERO white rectangle edges even under CameraShake!)
            float veilAlpha = 0f;
            Color veilA = new Color(1.0f, 0.97f, 0.92f, 1f);
            Color veilB = new Color(0.76f, 0.30f, 1.00f, 1f);
            if (st < 0.22f)
                veilAlpha = (1f - st / 0.22f) * 0.55f;
            else if (inBlast && st < LungePartEnd + 0.14f)
            {
                veilAlpha = Mathf.Pow(1f - (st - LungePartEnd) / 0.14f, 1.6f) * 0.72f;
                veilB = new Color(1.0f, 0.38f, 0.16f, 1f);
            }
            else if (inCosmos && st >= CosmosPartEnd - 0.34f)
            {
                // Keep BtdKosakuFin & BtdStandFin crystal clear as they spiral into the glowing tunnel pinpoint (atkF=365..401),
                // then explode into a blinding white time-rewind singularity flash right at atkF=401..411 -> hands off to Fuyuki!
                float fIn = Mathf.Clamp01((st - (CosmosPartEnd - 0.34f)) / 0.34f);
                veilAlpha = fIn * fIn * 0.98f;
            }

            if (flashVeilRenderer != null)
            {
                flashVeilRenderer.enabled = veilAlpha > 0.005f;
                if (flashVeilRenderer.enabled)
                {
                    flashVeilRenderer.transform.position = camPos + camFwd * 2f;
                    veilMpb ??= new MaterialPropertyBlock();
                    veilMpb.Clear();
                    veilMpb.SetVector(IdParams, new Vector4(2f, 0.20f, st, veilAlpha));
                    veilMpb.SetColor(IdColorA, veilA);
                    veilMpb.SetColor(IdColorB, veilB);
                    flashVeilRenderer.SetPropertyBlock(veilMpb);
                }
            }

            // 4. Dramatic 4-Point Anime Cinema Lighting (balanced low intensity on 8cm BtdMiniKQ; JoJo chiaroscuro on Victim!)
            Vector3 focus = inEye && miniKqNode != null
                ? miniKqNode.transform.position
                : (inVictimCloseUp ? victimEyePos : (inBlast ? blastBasePos + Vector3.up * 1.1f : lookTarget));
            Vector3 rightDir = camRot * Vector3.right;
            Vector3 upDir = camRot * Vector3.up;
            if (inVictimCloseUp)
            {
                // High-contrast JoJo chiaroscuro: sculpted side-top key, razor violet-magenta rim, and subtle Killer Queen
                // violet-warm eye-reflection fill without blowing out pale anime faces!
                Color eyeReflectCol = Color.Lerp(new Color(0.95f, 0.92f, 1.00f), new Color(1.00f, 0.68f, 0.96f), victimPushU);
                SetLights(
                    keyPos: victimEyePos - camFwd * 1.75f + rightDir * 1.25f + upDir * 0.78f,
                    keyCol: new Color(1.00f, 0.96f, 0.92f),
                    keyInt: Mathf.Lerp(2.85f, 3.20f, victimPushU),
                    rimPos: victimEyePos + camFwd * 1.15f - rightDir * 1.35f + upDir * 0.58f,
                    rimCol: new Color(0.96f, 0.26f, 1.00f),
                    rimInt: Mathf.Lerp(5.8f, 7.4f, victimPushU),
                    fillPos: victimEyePos - camFwd * 1.15f - upDir * 0.14f,
                    fillCol: eyeReflectCol,
                    fillInt: Mathf.Lerp(0.45f, 0.82f, victimPushU),
                    blastPos: victimEyePos + camFwd * 1.30f + rightDir * 0.65f + upDir * 0.25f,
                    blastCol: new Color(0.76f, 0.28f, 1.00f),
                    blastInt: Mathf.Lerp(1.4f, 2.2f, victimPushU));
            }
            else
            {
                float lightScale = inEye ? 0.42f : 1.0f;
                float keyInt = inEye ? 0.72f : (inBlast ? 5.2f : (inCosmos ? 4.2f : 3.5f));
                float fillInt = inEye ? 0.28f : (inBlast ? 0.8f : (cutId == 0 || cutId == 6 || inLunge ? 1.45f : 1.05f));
                Color keyCol = inBlast ? new Color(1.0f, 0.80f, 0.50f) : new Color(1.0f, 0.96f, 0.90f);
                Color rimCol = inBlast ? new Color(1.0f, 0.35f, 0.18f) : new Color(0.95f, 0.34f, 1.00f);
                float blastInt = inEye ? 0.0f : (inBlast ? 14.0f : (inCosmos ? 2.4f : 1.2f));
                SetLights(
                    keyPos: focus - camFwd * (2.2f * lightScale) + rightDir * (1.4f * lightScale) + upDir * (1.1f * lightScale), keyCol: keyCol, keyInt: keyInt,
                    rimPos: focus + camFwd * (1.8f * lightScale) - rightDir * (1.7f * lightScale) + upDir * (0.8f * lightScale), rimCol: rimCol, rimInt: inEye ? 1.15f : 5.4f,
                    fillPos: camPos - camFwd * (1.35f * lightScale) - rightDir * (0.55f * lightScale) + upDir * (0.45f * lightScale), fillCol: new Color(1.0f, 0.97f, 0.92f), fillInt: fillInt,
                    blastPos: focus + upDir * (0.4f * lightScale), blastCol: inBlast ? new Color(1.0f, 0.55f, 0.22f) : new Color(0.72f, 0.36f, 1.0f), blastInt: blastInt);
            }

            // 7. Dynamic Procedural 3D VFX (Thumb glint, TRUE 3D Volumetric ASBR Explosion, Reverse Implosion, Cosmic Warp Ribbons!)
            KiraWorldVfx.SetPreviewCameraOverride(drawCameraOverride);
            KiraWorldVfx.SetPreviewCameraPoseOverride(camPos, camRot);
            try
            {
                DrawDynamicVfx(t, duration, origin, blastBasePos, camPos, camFwd, camRot, tunStart, tunDir, drawCameraOverride);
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
                if (inVictimCloseUp && !katakanaVictimFired && victimDreadU >= 0.08f)
                {
                    katakanaVictimFired = true;
                    Vector3 sideAxis = Vector3.Cross(Vector3.up, victimFrontDir).normalized;
                    katakana.SpawnGlyph(
                        BrunoKatakanaVfx.Glyph.Go,
                        victimEyePos - sideAxis * 0.58f - Vector3.up * 0.12f - victimFrontDir * 0.18f,
                        Vector3.up * 0.22f - sideAxis * 0.08f,
                        BrunoKatakanaVfx.Palette.MenacingPurple,
                        size: 0.34f,
                        duration: 1.15f,
                        tiltDeg: -10f,
                        tremorAmp: 0.012f);
                    katakana.SpawnGlyph(
                        BrunoKatakanaVfx.Glyph.Go,
                        victimEyePos + sideAxis * 0.54f + Vector3.up * 0.04f - victimFrontDir * 0.16f,
                        Vector3.up * 0.20f + sideAxis * 0.08f,
                        BrunoKatakanaVfx.Palette.MenacingPurple,
                        size: 0.28f,
                        duration: 1.10f,
                        tiltDeg: 11f,
                        tremorAmp: 0.010f);
                }
                if (inBlast && !katakanaBlastFired)
                {
                    katakanaBlastFired = true;
                    katakana.SpawnImpactBurst(blastBasePos + Vector3.up * 1.6f, heavy: true, scale: 1.35f);
                }
            }
        }

        void DrawDynamicVfx(float t, float duration, Vector3 origin, Vector3 victimPos, Vector3 camPos, Vector3 camFwd, Quaternion camRot, Vector3 tunStart, Vector3 tunDir, Camera drawCam)
        {
            float st = t * (NativeDuration / Mathf.Max(2.0f, duration));

            // A. Crisp Detonator Click Spark on Killer Queen's fist and Kosaku's fist click in cosmos
            if (st >= LungeClickTime - 0.07f && st < LungePartEnd)
            {
                float cu = Mathf.Clamp01((st - (LungeClickTime - 0.07f)) / (LungePartEnd - (LungeClickTime - 0.07f)));
                Vector3 sparkPos = camPos + camFwd * 0.56f - (camRot * Vector3.right) * 0.13f - (camRot * Vector3.up) * 0.09f;
                KiraWorldVfx.DrawGlint(sparkPos, Mathf.Lerp(0.14f, 0.46f, Mathf.Sin(cu * Mathf.PI)), KiraWorldVfx.HdrBrightGold, roll: cu * 75f, cover: 0.65f, contrast: KiraWorldVfx.InkPlum);
                KiraWorldVfx.DrawShockRing3D(sparkPos, camRot * Quaternion.Euler(90f, 0f, 0f), Mathf.Lerp(0.05f, 0.36f, cu), 0.78f, st * 5f,
                    WithAlpha(KiraWorldVfx.HdrMagenta, (1f - cu) * 0.88f), KiraWorldVfx.InkPlum);
            }
            if (st >= CosmosClickStart && st < CosmosClickEnd)
            {
                float cu = Mathf.Clamp01((st - CosmosClickStart) / (CosmosClickEnd - CosmosClickStart));
                Vector3 sparkPos = camPos + camFwd * 0.62f - (camRot * Vector3.right) * 0.15f - (camRot * Vector3.up) * 0.15f;
                KiraWorldVfx.DrawGlint(sparkPos, Mathf.Lerp(0.12f, 0.42f, Mathf.Sin(cu * Mathf.PI)), KiraWorldVfx.HdrBrightGold, roll: -cu * 90f, cover: 0.65f, contrast: KiraWorldVfx.InkPlum);
            }

            // B. TRUE 3D VOLUMETRIC ASBR BITES THE DUST EXPLOSION ON VICTIM (7.67..8.17s)!
            if (st >= LungePartEnd && st < BlastPartEnd)
            {
                float u = Mathf.Clamp01((st - LungePartEnd) / (BlastPartEnd - LungePartEnd));
                float ease = 1f - Mathf.Pow(1f - u, 3f);
                Vector3 center = victimPos + Vector3.up * 1.05f;
                DrawVolumetricBtdBlast(center, victimPos, u, ease, camRot, reverse: false, drawCam);
            }

            // C. REVERSE-IMPLODING EXPLOSION (8.17..9.45s) + COSMIC WARP STREAKS (8.17..15.00s)!
            if (st >= BlastPartEnd && st < CosmosPartEnd)
            {
                float cosmosU = Mathf.Clamp01((st - BlastPartEnd) / (CosmosPartEnd - BlastPartEnd));

                // 1. Reverse explosion collapsing violently into a blazing pinpoint behind tumbling Kosaku & Killer Queen!
                if (st < ReverseImplodeEnd)
                {
                    float ru = Mathf.Clamp01((st - BlastPartEnd) / (ReverseImplodeEnd - BlastPartEnd));
                    float revU = 1f - ru;
                    Vector3 implodePos = camPos + camFwd * 5.2f;
                    DrawVolumetricBtdBlast(implodePos, implodePos - Vector3.up * 1.0f, revU * 0.65f, revU, camRot, reverse: true, drawCam);
                }

                // 2. 24 sleek 3D cosmic time-rewind streaks rushing down the exact 3D tunnel axis straight into the throat!
                DrawCosmicRewindStreaks(tunStart, tunDir, camPos, st, cosmosU);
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

            // 4. 28 Sleek Incandescent Fire-Ember Streaks bursting out (or sucking inward during reverse implosion — ZERO dark square diamonds!)
            for (int i = 0; i < 28; i++)
            {
                float h1 = Mathf.Repeat(Mathf.Sin(i * 12.9898f) * 43758.5453f, 1f);
                float h2 = Mathf.Repeat(Mathf.Sin(i * 78.233f + 1.7f) * 24634.6345f, 1f);
                float az = (i / 28f) * Mathf.PI * 2f + h1 * 0.45f;
                float el = Mathf.Lerp(-0.22f, 0.92f, h2);
                Vector3 dir = new Vector3(Mathf.Cos(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Sin(az) * Mathf.Cos(el));
                float dist = Mathf.Lerp(0.55f, 6.2f, ease) * (0.45f + h1 * 0.65f);
                float len = (0.42f + h2 * 0.72f) * (1f - u * 0.30f);
                Vector3 head = center + dir * dist;
                Vector3 tail = center + dir * Mathf.Max(0.12f, dist - len);
                float fade = Mathf.Clamp01((1f - u * 0.55f) * 0.92f);
                Color col = (i % 3) switch
                {
                    0 => WithAlpha(KiraWorldVfx.HdrBrightGold, fade),
                    1 => WithAlpha(reverse ? KiraWorldVfx.HdrViolet : KiraWorldVfx.HdrMagenta, fade),
                    _ => WithAlpha(new Color(1.9f, 0.62f, 0.22f, 1f), fade),
                };
                KiraWorldVfx.DrawStreak(head, tail, 0.045f + h2 * 0.055f, col, KiraWorldVfx.InkPlum, cover: 0.42f);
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

        static void DrawCosmicRewindStreaks(Vector3 tunStart, Vector3 tunDir, Vector3 camPos, float t, float cosmosU)
        {
            const int Count = 24;
            Quaternion tunRot = Quaternion.LookRotation(tunDir, Vector3.up);
            Vector3 right = tunRot * Vector3.right;
            Vector3 up = tunRot * Vector3.up;
            float camAlong = Vector3.Dot(camPos - tunStart, tunDir);
            float speed = Mathf.Lerp(5.5f, 15.0f, cosmosU);

            for (int i = 0; i < Count; i++)
            {
                float h1 = Mathf.Repeat(Mathf.Sin(i * 19.31f + 0.4f) * 31415.9f, 1f);
                float h2 = Mathf.Repeat(Mathf.Sin(i * 47.17f + 2.1f) * 27182.8f, 1f);
                float ang = (i / (float)Count) * Mathf.PI * 2f - t * (0.9f + cosmosU * 1.4f) + h1 * 0.6f;
                // Rush straight down the interior of the 3D tunnel toward the vanishing throat!
                float zCycle = Mathf.Repeat(h1 + t * (0.38f + speed * 0.055f), 1f);
                float along = camAlong + Mathf.Lerp(2.2f, 44.0f, zCycle);
                float ringRad = Mathf.Lerp(3.6f, 1.35f, zCycle) * Mathf.Lerp(0.62f, 1.02f, h2);
                Vector3 head = tunStart + tunDir * along + right * (Mathf.Cos(ang) * ringRad) + up * (Mathf.Sin(ang) * ringRad);
                float len = Mathf.Lerp(1.2f, 4.2f, cosmosU) * (0.55f + h2 * 0.55f);
                Vector3 tail = head - tunDir * len;

                float fade = Mathf.Sin(zCycle * Mathf.PI) * 0.56f;
                Color col = (i % 3) switch
                {
                    0 => WithAlpha(KiraWorldVfx.HdrBubbleCyan, fade),
                    1 => WithAlpha(KiraWorldVfx.HdrViolet, fade * 0.90f),
                    _ => WithAlpha(KiraWorldVfx.HdrBrightGold, fade * 0.80f),
                };
                KiraWorldVfx.DrawStreak(head, tail, 0.022f + h2 * 0.028f, col, KiraWorldVfx.InkPlum, cover: 0.28f);
            }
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

                // 1. Outer 360° Pitch-Black Deep-Space Universe Dome + Real 3D Perspective ASBR Tunnel & Suction Lines Cone
                var domeGo = new GameObject("BtdCosmosDome") { hideFlags = HideFlags.DontSave };
                domeGo.transform.SetParent(theaterRoot.transform, false);
                domeGo.AddComponent<MeshFilter>().sharedMesh = domeSphereMesh;
                cosmosDomeRenderer = domeGo.AddComponent<MeshRenderer>();
                cosmosDomeRenderer.sharedMaterial = cosmosDomeMat;
                cosmosDomeRenderer.shadowCastingMode = ShadowCastingMode.Off;
                cosmosDomeRenderer.receiveShadows = false;

                CreateQuadChild("BtdTrueTunnel", theaterRoot.transform, trueTunnelMat, trueTunnelMesh, out trueTunnelRenderer);
                CreateQuadChild("BtdSuctionLines", theaterRoot.transform, suctionLinesMat, suctionLinesMesh, out suctionLinesRenderer);

                // 2. True Clip-Space Fullscreen Inside-the-Eye Vignette & Temporal Snap Flash Quads (immune to CameraShake / NearClip!)
                CreateQuadChild("BtdEyeAperture", theaterRoot.transform, eyeApertureMat, fullscreenQuadMesh, out eyeOverlayRenderer);
                CreateQuadChild("BtdFlashVeil", theaterRoot.transform, flashVeilMat, fullscreenQuadMesh, out flashVeilRenderer);

                // 3. Dedicated synced ASBR SFX + Kosaku Voice channels on an always-active audioRoot so the final 3.40 s
                //    ("Fuhahaha! Modotta zo!") plays uninterrupted after theaterRoot hides into the real Fuyuki world!
                audioRoot = new GameObject("FbtKiraBtdAudioRoot") { hideFlags = HideFlags.DontSave };
                cinemaSfxSource = UnitViews.AddAudioSource(audioRoot, spatial: false, priority: 16);
                cinemaVoiceSource = UnitViews.AddAudioSource(audioRoot, spatial: false, priority: 12);

                // 4. Dramatic 4-Point Anime Lighting (Key, Violet Rim, Soft Frontal Face-Fill, Detonation Blast)
                keyLight = CreatePointLight("BtdKeyLight", theaterRoot.transform, range: 28f);
                rimLight = CreatePointLight("BtdRimLight", theaterRoot.transform, range: 26f);
                faceFillLight = CreatePointLight("BtdFaceFillLight", theaterRoot.transform, range: 18f);
                blastLight = CreatePointLight("BtdBlastLight", theaterRoot.transform, range: 32f);

                // 5. Instantiate Unified Native Kosaku ASBR Cinema FBX (Kosaku Kawajiri + Killer Queen + Mini KQ + Camera Anchors!)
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
                    var kiraFinSmrs = new System.Collections.Generic.List<SkinnedMeshRenderer>();
                    var standFinSmrs = new System.Collections.Generic.List<SkinnedMeshRenderer>();
                    foreach (var t in cinemaInstance.GetComponentsInChildren<Transform>(true))
                    {
                        var smr = t.GetComponent<SkinnedMeshRenderer>();
                        if (smr != null)
                        {
                            smr.updateWhenOffscreen = true;
                            smr.shadowCastingMode = ShadowCastingMode.Off;
                            smr.receiveShadows = false;
                            if (t.name.Equals("BtdKosakuFinMesh", StringComparison.OrdinalIgnoreCase))
                                kiraFinSmrs.Add(smr);
                            else if (t.name.Equals("BtdStandFinMesh", StringComparison.OrdinalIgnoreCase))
                                standFinSmrs.Add(smr);
                            else if (t.name.StartsWith("4kwk01", StringComparison.OrdinalIgnoreCase) || t.name.StartsWith("4kir01", StringComparison.OrdinalIgnoreCase))
                                kiraSmrs.Add(smr);
                            else if (t.name.StartsWith("4klq01", StringComparison.OrdinalIgnoreCase))
                                standSmrs.Add(smr);
                        }
                        switch (t.name)
                        {
                            case "BtdMiniKQ": miniKqNode = t.gameObject; break;
                            case "BtdTunnelMesh":
                                t.gameObject.SetActive(false);
                                break;
                            case "BtdCamPos": camPosTr = t; break;
                            case "BtdCamTarget": camTargetTr = t; break;
                            case "BtdCamUp": camUpTr = t; break;
                            case "BtdVictimRoot": victimRootTr = t; break;
                            case "BtdTunnelStart": tunnelStartTr = t; break;
                            case "BtdTunnelEnd": tunnelEndTr = t; break;
                        }
                    }
                    kiraRenderers = kiraSmrs.ToArray();
                    standRenderers = standSmrs.ToArray();
                    kiraFinRenderers = kiraFinSmrs.ToArray();
                    standFinRenderers = standFinSmrs.ToArray();

                    foreach (var mr in cinemaInstance.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        mr.receiveShadows = false;
                    }
                }
            }

            // Swap Blonde Kira & Killer Queen live URP hero materials onto the cinema rig (zero duplicate 2K textures!)
            if (cinemaInstance != null && !victimSwappedMats && (kiraPrefab != null || standPrefab != null))
            {
                SwapHeroMaterials(cinemaInstance, kiraPrefab, standPrefab);
                victimSwappedMats = true;
            }

            // Spawn / swap dynamic Victim Hero matching the actual enemy (and active form!) who triggered Bites the Dust!
            string want = string.IsNullOrEmpty(wantVictimLoadout) ? Loadouts.Bruno : wantVictimLoadout;
            if (victimPrefab != null && (victimRoot == null || victimLoadout != want || victimPrefabRef != victimPrefab))
            {
                if (victimRoot != null) ViewRuntimeUtils.DestroySafe(victimRoot);
                victimLoadout = want;
                victimPrefabRef = victimPrefab;
                victimRoot = UnityEngine.Object.Instantiate(victimPrefab, theaterRoot.transform);
                victimRoot.name = "BtdActor_Victim";
                victimRoot.hideFlags = HideFlags.DontSave;
                victimRenderers = victimRoot.GetComponentsInChildren<Renderer>(true);
                victimBodygroups = victimRoot.GetComponent<Bodygroups>() ?? victimRoot.AddComponent<Bodygroups>();
                victimBodygroups.Init(victimRenderers);
                victimHeadBone = ResolveVictimHeadBone(victimRoot.transform, want);
                victimAnim = victimRoot.GetComponentInChildren<Animation>();
                if (victimAnim != null)
                {
                    victimAnim.playAutomatically = false;
                    victimAnim.Stop();
                    victimAnim.cullingType = AnimationCullingType.AlwaysAnimate;
                }
                for (int i = 0; i < victimRenderers.Length; i++)
                {
                    var r = victimRenderers[i];
                    if (r == null) continue;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    if (r is SkinnedMeshRenderer smr)
                        smr.updateWhenOffscreen = true;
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

        void SampleVictimFrac(string clipName, float normT, bool forceEditSampling)
        {
            if (victimAnim == null || clipName == null) return;
            var st = victimAnim[clipName];
            if (st == null || st.clip == null) return;
            float t = Mathf.Clamp01(normT) * Mathf.Max(0f, st.length - 0.005f);
            SampleVictimAtSeconds(st, clipName, t, forceEditSampling);
        }

        void SampleVictimTimeline(string clipName, float startFrac, float deltaSec, bool loop, bool forceEditSampling)
        {
            if (victimAnim == null || clipName == null) return;
            var st = victimAnim[clipName];
            if (st == null || st.clip == null) return;
            float len = Mathf.Max(0.01f, st.length);
            float rawT = Mathf.Clamp01(startFrac) * len + Mathf.Max(0f, deltaSec);
            float t = loop
                ? Mathf.Repeat(rawT, len)
                : Mathf.Clamp(rawT, 0f, Mathf.Max(0f, len - 0.005f));
            SampleVictimAtSeconds(st, clipName, t, forceEditSampling);
        }

        void SampleVictimAtSeconds(AnimationState st, string clipName, float t, bool forceEditSampling)
        {
            victimBodygroups?.ResetToDefaults(victimRenderers);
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
            victimBodygroups?.ApplyAt(st.clip, t);
        }

        static Transform ResolveVictimHeadBone(Transform root, string loadout)
        {
            if (root == null) return null;
            var resolved = UnitViews.ResolveHeadBone(root, loadout);
            if (resolved != null) return resolved;

            var all = root.GetComponentsInChildren<Transform>(true);
            string[] exactPriority = { "G_Head_Attach", "bone11", "Head Ref", "head ref", "attach_head", "Bip001 Head", "Bip01 Head" };
            for (int p = 0; p < exactPriority.Length; p++)
            {
                for (int i = 0; i < all.Length; i++)
                    if (all[i].name == exactPriority[p]) return all[i];
            }
            for (int i = 0; i < all.Length; i++)
            {
                string n = all[i].name;
                if (n.IndexOf("neck", StringComparison.OrdinalIgnoreCase) >= 0) return all[i];
            }
            return null;
        }

        Vector3 ResolveVictimEyePosition(Vector3 fallbackFeetPos)
        {
            if (victimHeadBone != null)
            {
                string n = victimHeadBone.name;
                float eyeUp = n.IndexOf("ref", StringComparison.OrdinalIgnoreCase) >= 0
                    ? 0.02f
                    : (n.IndexOf("neck", StringComparison.OrdinalIgnoreCase) >= 0
                        && n.IndexOf("upper", StringComparison.OrdinalIgnoreCase) < 0
                        ? 0.14f
                        : 0.09f);
                return victimHeadBone.position + Vector3.up * eyeUp;
            }
            if (victimRenderers != null)
            {
                bool hasBounds = false;
                Bounds b = default;
                for (int i = 0; i < victimRenderers.Length; i++)
                {
                    var r = victimRenderers[i];
                    if (r == null || !r.enabled) continue;
                    var rb = r.bounds;
                    if (rb.size.sqrMagnitude <= 1e-4f || rb.size.y > 6f) continue;
                    if (!hasBounds) { b = rb; hasBounds = true; }
                    else b.Encapsulate(rb);
                }
                if (hasBounds)
                    return new Vector3(b.center.x, Mathf.Lerp(b.min.y, b.max.y, 0.84f), b.center.z);
            }
            return fallbackFeetPos + Vector3.up * 1.55f;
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

        static string ResolveVictimDreadClip(Animation anim, out float startFrac, out float playSpeed, out bool loop)
        {
            startFrac = 0.15f;
            playSpeed = 0.52f;
            loop = true;
            if (anim == null) return null;
            if (anim["Stand_Alternate"] != null) { startFrac = 0.08f; playSpeed = 0.95f; loop = true; return "Stand_Alternate"; }
            if (anim["stun"] != null) { startFrac = 0.14f; playSpeed = 0.55f; loop = true; return "stun"; }
            if (anim["lancer2_idle_true"] != null) { startFrac = 0.12f; playSpeed = 0.52f; loop = true; return "lancer2_idle_true"; }
            if (anim["stand"] != null) return "stand";
            if (anim["stand_ready"] != null) return "stand_ready";
            if (anim["idle"] != null) return "idle";
            if (anim["lancer2_idle"] != null) return "lancer2_idle";
            if (anim["guard"] != null) { startFrac = 0.20f; playSpeed = 0.45f; loop = false; return "guard"; }
            if (anim["guard_loop"] != null) { startFrac = 0.20f; playSpeed = 0.45f; loop = true; return "guard_loop"; }
            return ResolveFirstNonEmptyClip(anim);
        }

        static string ResolveVictimBlastClip(Animation anim, out float startFrac, out float endFrac)
        {
            startFrac = 0.08f;
            endFrac = 0.68f;
            if (anim == null) return null;
            if (anim["dmg_blow_up"] != null) return "dmg_blow_up";
            if (anim["knockback"] != null) return "knockback";
            if (anim["hurt"] != null) { startFrac = 0.10f; endFrac = 0.64f; return "hurt"; }
            if (anim["flail"] != null) return "flail";
            if (anim["stand_hit_1"] != null) { startFrac = 0.12f; endFrac = 0.62f; return "stand_hit_1"; }
            if (anim["stun"] != null) { startFrac = 0.15f; endFrac = 0.72f; return "stun"; }
            if (anim["lancer2_death"] != null) { startFrac = 0.04f; endFrac = 0.28f; return "lancer2_death"; }
            if (anim["death"] != null) { startFrac = 0.05f; endFrac = 0.32f; return "death"; }
            if (anim["stand"] != null) { startFrac = 0.15f; endFrac = 0.45f; return "stand"; }
            if (anim["stand_ready"] != null) { startFrac = 0.15f; endFrac = 0.45f; return "stand_ready"; }
            if (anim["idle"] != null) { startFrac = 0.15f; endFrac = 0.45f; return "idle"; }
            startFrac = 0.15f;
            endFrac = 0.45f;
            return ResolveFirstNonEmptyClip(anim);
        }

        static string ResolveFirstNonEmptyClip(Animation anim)
        {
            if (anim == null) return null;
            foreach (AnimationState st in anim)
                if (st != null && st.clip != null && st.length > 0.01f)
                    return st.name;
            return null;
        }

        static GameObject CreateQuadChild(string name, Transform parent, Material mat, Mesh mesh, out MeshRenderer mr)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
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

        static Mesh BuildUnitQuad(string name, bool hugeBounds)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            if (hugeBounds) m.bounds = new Bounds(Vector3.zero, Vector3.one * 5000f);
            else m.RecalculateBounds();
            return m;
        }

        static Mesh BuildTaperedTube(string name, int radialSegs, int lengthSegs, float startRadius, float endRadius)
        {
            var verts = new Vector3[(radialSegs + 1) * (lengthSegs + 1)];
            var uvs = new Vector2[verts.Length];
            var tris = new int[radialSegs * lengthSegs * 6];
            int vi = 0;
            for (int iz = 0; iz <= lengthSegs; iz++)
            {
                float v = iz / (float)lengthSegs;
                // Gentle inward taper toward the far vanishing throat for dramatic 3D tunnel perspective!
                float r = Mathf.Lerp(startRadius, endRadius, Mathf.Pow(v, 0.85f));
                for (int ir = 0; ir <= radialSegs; ir++)
                {
                    float u = ir / (float)radialSegs;
                    float ang = u * Mathf.PI * 2f;
                    verts[vi] = new Vector3(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r, v);
                    uvs[vi] = new Vector2(u, v);
                    vi++;
                }
            }
            int ti = 0, stride = radialSegs + 1;
            for (int iz = 0; iz < lengthSegs; iz++)
                for (int ir = 0; ir < radialSegs; ir++)
                {
                    int a = iz * stride + ir, b = a + stride;
                    tris[ti++] = a; tris[ti++] = a + 1; tris[ti++] = b;
                    tris[ti++] = a + 1; tris[ti++] = b + 1; tris[ti++] = b;
                }
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.vertices = verts; m.uv = uvs; m.triangles = tris;
            m.bounds = new Bounds(new Vector3(0f, 0f, 0.5f), new Vector3(startRadius * 2.5f, startRadius * 2.5f, 1.5f));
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

        static Color WithAlpha(Color c, float a) { c.a = Mathf.Clamp01(a); return c; }
    }
}
