using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Exact 1-to-1 presentation controller for Nanaya Shiki's G4 ultimate (<c>nanaya_combo</c>, WC3 <c>A0EF</c> —
    /// Nanaya·Somyungcham, <c>QY_HPS</c> + <c>QY_HPS2</c>, <c>23.00 s</c> = Act 1 <c>16.00 s</c> + Act 2 <c>7.00 s</c>).
    /// Zero speedup, zero invented choreography: untinted <c>qiye1.fbx</c> clones, exact <c>Ghost_Set</c> /
    /// <c>Ctf_Pak</c> / <c>HBQY_G_Duang2</c> math, exact <c>e01J</c> black dome freeze, and exact WC3 MDX/SFX timing.
    /// </summary>
    internal sealed class NanayaG4ComboView
    {
        // 1 WC3 unit -> meters (matches NanayaCombo.Wc3ToSim 0.65 * WorldScale.MetersPerUnit 0.01)
        const float Wc3ToMeters = NanayaCombo.Wc3ToSim * WorldScale.MetersPerUnit;

        // Exact jo_fbt WC3 MDX paths (relative to Resources/wc3/)
        const string MdxDome = "war3mapimported/[spell]hakkestart.mdx";
        const string MdxDomeOrigin = "war3mapimported/[spell]hakkestartorigin.mdx";
        const string MdxHitSpark = "war3mapimported/qqqqq.mdx";
        const string MdxStampedeHit = "abilities/spells/other/stampede/stampedemissiledeath.mdx";
        const string MdxSlashBlue1 = "war3mapimported/zhanji-bluex-shu.mdx";
        const string MdxSlashBlue2 = "war3mapimported/zhanji-bluex-shu2.mdx";
        const string MdxPurpleSlash = "war3mapimported/az_dg01_zi.mdx";
        const string MdxCrossSlash = "war3mapimported/coarse slash zi2.mdx";
        const string MdxAirSlash = "war3mapimported/mr.war3_xz4_zi.mdx";
        const string MdxStarFlash = "war3mapimported/hero_skeletonking_n2s_e_star.mdx";
        const string MdxExplosionRing = "war3mapimported/e224.mdx";
        const string MdxBloodBurst27 = "war3mapimported/27.mdx";
        const string MdxBloodSpecial2 = "war3mapimported/!blood-special-2.mdx";
        const string MdxBloodBoom = "war3mapimported/blood-boom.mdx";
        const string MdxBloodSpray = "garena/blood_by_wood_effect_blood_biaoxue_2.mdx";
        const string MdxFinalBoom = "war3mapimported/baozha.mdx";
        const string MdxShockwave = "war3mapimported/windweak(thicker).mdx";

        // Exact jo_fbt G4 Audio (Assets/Art/Audio/Resources/Audio/TohnoShiki/)
        const string SfxSlashHit1 = "TohnoShiki/YY-W2";
        const string SfxSlashHit2 = "TohnoShiki/QY-W2";
        const string SfxLaunchWhoosh = "TohnoShiki/YY-F2";
        const string SfxFinishBurst = "TohnoShiki/YY-F3";
        const string SfxSlashCut = "TohnoShiki/QY-F";
        const string SfxVoiceStart = "TohnoShiki/QY_YX_HG1";
        const string SfxVoiceMid = "TohnoShiki/QY_YX_HG12";
        const string SfxVoiceAerial = "TohnoShiki/QY_YX_HG2";
        const string SfxClaHit = "TohnoShiki/QY-ClaHit";
        const string SfxClaHit2 = "TohnoShiki/QY-ClaHit2";
        const string SfxClaHit18 = "TohnoShiki/QY-ClaHit18";
        const string SfxClaHit21 = "TohnoShiki/QY-ClaHit21";
        const string SfxClaHit22 = "TohnoShiki/QY-ClaHit22";
        const string SfxClaHit23 = "TohnoShiki/QY-ClaHit23";
        const string SfxComboBgm = "TohnoShiki/QY-CusBGM6";

        // Exact WC3 CameraMasks (extracted from War3.mpq ReplaceableTextures\CameraMasks\)
        const string MaskDreamFilter = "Hud/CameraMasks/dream_filter_mask";
        const string MaskDiagonalSlash = "Hud/CameraMasks/diagonal_slash_mask";
        const string MaskHazeFog = "Hud/CameraMasks/haze_fog_mask";

        // qiye1.fbx clip names (WC3 indices 1, 2, 6, 12, 20, 21, 22)
        const string ClipAttack = "attack";
        const string ClipAttack1 = "attack_1";
        const string ClipDashPose = "spell_two";
        const string ClipSlam3 = "spell_slam_three";
        const string ClipThrow4 = "spell_throw_four";
        const string ClipThrow5 = "spell_throw_five";
        const string ClipThrow6 = "spell_throw_six";

        // Exact WC3 timing constants (wall seconds)
        const float DomeFreezeTime = 0.94f;
        const float OpenerVoiceTime = 1.00f;
        const float MidVoiceTime = 6.20f;
        const float OpenerBackStart = 0.14f;
        const float OpenerBackEnd = 0.60f;
        const float OpenerFadeStart = 0.60f;
        const float OpenerFadeEnd = 1.62f;        // WC3 -5/0.02s -> 0 at 1.62 s (war3map.j:139521-139528)
        const float BackstepTotalDistWc3 = 480f;  // WC3 inclusive 0.14..0.60 on 0.02s = 24 ticks * 20u = 480u
        const float ConvergeBackStartRel = 0.14f; // relative to Act1LeapAndCross stage start (11.40 s)
        const float ConvergeBackEndRel = 0.60f;   // 0.46 s duration -> full 480 WC3 u
        const float ConvergeLeapRel = 1.30f;      // relative to Act1LeapAndCross stage start (12.70 s)
        const float OrbitSpeedDegPerSec = 57.5f;  // 1.15° / 0.02 s
        const float OrbitRadiusWc3 = 175f;
        const float CloneTrailInterval = 0.20f;
        const float Duang2FadeDuration = 0.765f;  // alpha 255 -> 0 by -10 / 0.03 s
        const float GhostStartAlpha = 180f / 255f;// 0.706
        const float GhostDeathFadeHalf = 0.444f;  // WC3 Ghost_Death Frame=0.50 (180 -> <20 by 7.2/0.02s)
        const float GhostDeathFadeFull = 0.889f;  // WC3 Ghost_Death Frame=1.00 (180 -> <20 by 3.6/0.02s)
        const float CtfLeapDistWc3 = 900f;
        const float CtfLeapTime = 4.50f;
        const float CtfLeapHeightWc3 = 250f;

        static readonly Color SlashMagenta = new Color(1.00f, 0.00f, 1.00f, 1f);
        static readonly Color FlashWhite85 = new Color(1.00f, 1.00f, 1.00f, 0.85f);
        static readonly Color FlashRed90 = new Color(1.00f, 0.00f, 0.00f, 0.90f);
        static readonly Color FlashRed85 = new Color(1.00f, 0.00f, 0.00f, 0.85f);
        static readonly Color FlashRed75 = new Color(1.00f, 0.00f, 0.00f, 0.75f);
        static readonly Color FlashBlack90 = new Color(0.00f, 0.00f, 0.00f, 0.90f);
        static readonly Color FlashBlackClear = new Color(0.00f, 0.00f, 0.00f, 0.00f);

        sealed class CloneActor
        {
            public GameObject Root;
            public Animation Anim;
            public Renderer[] Renderers;
            public Material[][] OpaqueMats;
            public Material[][] FadeMats;
            public bool UsingFade;
            public float AppliedAlpha = 1f;
            public string CurrentClip;
            public float FadeTimer = -1f; // >= 0 means fading out via HBQY_G_Duang2 (-10 / 0.03 s)
            public Vector3 WorldPos;
            public Vector3 BasePos;
            public float AngleOffsetDeg;
            public float FlyHeightWc3;
            public float LeapDirRad;
            public int SlotIndex;
            public bool PersistentOrbitClone;

            static readonly int TintId = Shader.PropertyToID("_Tint");
            static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
            static readonly int AlphaId = Shader.PropertyToID("_Alpha");
            static Shader fadeShader;
            static MaterialPropertyBlock fadePropBlock;

            public static CloneActor Spawn(GameObject prefab, string actorName, bool worldPaused)
            {
                if (prefab == null) return null;
                var go = Object.Instantiate(prefab);
                go.name = actorName;
                go.hideFlags = HideFlags.DontSave;
                var anim = go.GetComponentInChildren<Animation>();
                if (anim != null)
                {
                    anim.playAutomatically = false;
                    anim.Stop();
                    anim.cullingType = AnimationCullingType.AlwaysAnimate;
                    anim.enabled = !worldPaused;
                }
                var renderers = go.GetComponentsInChildren<Renderer>(true);
                var opaque = new Material[renderers.Length][];
                for (int i = 0; i < renderers.Length; i++)
                    opaque[i] = renderers[i] != null ? renderers[i].sharedMaterials : null;
                return new CloneActor
                {
                    Root = go,
                    Anim = anim,
                    Renderers = renderers,
                    OpaqueMats = opaque,
                };
            }

            void EnsureFadeMaterials()
            {
                if (FadeMats != null || Renderers == null) return;
                if (fadeShader == null) fadeShader = Shader.Find("Fbt/ParticleModel");
                if (fadeShader == null) return;
                FadeMats = new Material[Renderers.Length][];
                for (int i = 0; i < Renderers.Length; i++)
                {
                    var src = OpaqueMats[i];
                    if (src == null) continue;
                    var dst = new Material[src.Length];
                    for (int m = 0; m < src.Length; m++)
                    {
                        if (src[m] == null) continue;
                        var mat = VfxModelDrawer.CreateParticleModelMaterial(fadeShader, src[m], "NanayaG4CloneFade ");
                        if (mat != null) mat.hideFlags = HideFlags.DontSave;
                        dst[m] = mat;
                    }
                    FadeMats[i] = dst;
                }
            }

            public void SetPose(Vector3 pos, Vector3 lookTarget)
            {
                WorldPos = pos;
                if (Root == null) return;
                Root.transform.position = pos;
                Vector3 dir = lookTarget - pos;
                dir.y = 0f;
                if (dir.sqrMagnitude > 1e-4f)
                    Root.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }

            public void SetClip(string clip, float rate, float startTime = 0f, WrapMode wrap = WrapMode.ClampForever, float fade = 0f)
            {
                if (Anim == null || string.IsNullOrEmpty(clip)) return;
                var st = Anim[clip];
                if (st == null) return;
                st.wrapMode = wrap;
                if (CurrentClip != clip || !Anim.IsPlaying(clip))
                {
                    CurrentClip = clip;
                    if (fade > 0.001f) Anim.CrossFade(clip, fade);
                    else Anim.Play(clip, PlayMode.StopAll);
                    st.time = Mathf.Clamp(startTime, 0f, Mathf.Max(0f, st.length - 0.01f));
                    st.speed = rate;
                    if (fade <= 0.001f) Anim.Sample();
                }
                else
                {
                    st.speed = rate;
                }
            }

            public void SetSpeed(float rate)
            {
                if (Anim == null || string.IsNullOrEmpty(CurrentClip)) return;
                if (Anim[CurrentClip] is AnimationState st)
                    st.speed = rate;
            }

            public float GetClipTime(string clip) =>
                Anim != null && !string.IsNullOrEmpty(clip) && Anim[clip] is AnimationState st ? st.time : 0f;

            public void SetAlpha(float alpha)
            {
                alpha = Mathf.Clamp01(alpha);
                if (Root == null || Renderers == null) return;
                if (Mathf.Abs(alpha - AppliedAlpha) < 0.005f) return;
                AppliedAlpha = alpha;

                bool show = alpha > 0.01f;
                if (Root.activeSelf != show) Root.SetActive(show);
                if (!show) return;

                if (alpha < 0.985f)
                {
                    EnsureFadeMaterials();
                    if (FadeMats == null) return;
                    if (!UsingFade)
                    {
                        UsingFade = true;
                        for (int i = 0; i < Renderers.Length; i++)
                        {
                            if (Renderers[i] == null || FadeMats[i] == null) continue;
                            Renderers[i].sharedMaterials = FadeMats[i];
                            Renderers[i].shadowCastingMode = ShadowCastingMode.Off;
                        }
                    }
                    if (fadePropBlock == null) fadePropBlock = new MaterialPropertyBlock();
                    fadePropBlock.Clear();
                    fadePropBlock.SetColor(TintId, Color.white);
                    fadePropBlock.SetColor(GlowColorId, Color.clear);
                    fadePropBlock.SetFloat(AlphaId, alpha);
                    for (int i = 0; i < Renderers.Length; i++)
                    {
                        if (Renderers[i] == null || FadeMats[i] == null) continue;
                        Renderers[i].SetPropertyBlock(fadePropBlock);
                    }
                }
                else if (UsingFade)
                {
                    UsingFade = false;
                    for (int i = 0; i < Renderers.Length; i++)
                    {
                        if (Renderers[i] == null || OpaqueMats[i] == null) continue;
                        Renderers[i].SetPropertyBlock(null);
                        Renderers[i].sharedMaterials = OpaqueMats[i];
                        Renderers[i].shadowCastingMode = ShadowCastingMode.On;
                    }
                }
            }

            public void SetPaused(bool paused)
            {
                if (Anim != null) Anim.enabled = !paused;
            }

            public void DestroyActor()
            {
                if (FadeMats != null)
                {
                    for (int i = 0; i < FadeMats.Length; i++)
                    {
                        var mats = FadeMats[i];
                        if (mats == null) continue;
                        for (int m = 0; m < mats.Length; m++)
                            DestroyObj(mats[m]);
                    }
                    FadeMats = null;
                }
                if (Root != null)
                {
                    DestroyObj(Root);
                    Root = null;
                }
                Anim = null;
                Renderers = null;
                OpaqueMats = null;
                CurrentClip = null;
            }

            static void DestroyObj(Object obj)
            {
                if (obj == null) return;
                if (Application.isPlaying) Object.Destroy(obj);
                else Object.DestroyImmediate(obj);
            }
        }

        readonly NanayaG4ComboCam camDirector = new NanayaG4ComboCam();
        readonly List<CloneActor> soloClones = new List<CloneActor>(8);
        readonly List<CloneActor> fadingClones = new List<CloneActor>(8);
        CloneActor orbitCloneA; // FA07 (starts at 180°)
        CloneActor orbitCloneB; // BE37 (starts at 360°)

        VfxPlayer.Effect domeFx;
        VfxPlayer.Effect domeOriginFx;
        bool hasDomeAnchor;
        Vector3 domeAnchorWorld;
        bool domeFrozen;
        bool domeDestroyedForSlam;
        bool comboMusicStarted;
        bool ownsScreenFlash;

        NanayaComboStage lastStage = NanayaComboStage.None;
        bool playedOpenerClip;

        // Exact Ghost_Set & periodic VFX/SFX trackers (unit-clock driven, zero Time.time)
        int openerGhostsLeft;
        float openerGhostTimer;
        int convergeGhostsLeft;
        float convergeGhostTimer;
        float convergeGhostInterval;
        float convergeGhostFade;
        float orbitTrailTimer;
        float orbitTrailFreezeSec;
        float airHit18Next;
        float airHit2122Next;
        int airHit2122Toggle;
        int orbitSfxToggle;
        int e05ICycle;
        int xz4Cycle;
        float delayedBaozhaTimer = -1f;
        Vector3 delayedBaozhaPos;
        Quaternion delayedBaozhaRot;

        bool playedOpenerVoice;
        bool playedMidVoice;
        bool playedAerialVoice;
        bool playedBlackFade;
        bool heroRevealedAt20s;
        bool crossSnappedPast;
        bool isPaused;
        uint rngSeed = 0x7A49C1u;

        // Cached caster override position during Act 1 backstep (0.14..0.60s) & Act 2 reveal (20.00..23.00s)
        bool hasCasterPosOverride;
        Vector3 casterPosOverride;
        Quaternion casterRotOverride;
        bool hasCasterRotOverride;
        float currentCasterAlpha = 1f;

        UnitViews lastOwner;
        UnitViews.Entry lastCasterEntry;
        int lastCasterEntryIndex = -1;

        public void Reset(bool destroyImmediate)
        {
            if (lastOwner != null && lastCasterEntryIndex >= 0)
                lastOwner.HideIkkiAfterimagesFor(lastCasterEntryIndex);
            if (lastOwner != null && lastCasterEntry != null)
            {
                lastOwner.ApplyUnitAlpha(lastCasterEntry, 1f, Color.white);
                if (lastCasterEntry.ComboMusic != null) lastCasterEntry.ComboMusic.Stop();
            }
            if (ownsScreenFlash)
            {
                ownsScreenFlash = false;
                GameHud.ClearScreenFlash();
            }
            CleanupEffectsAndActors(destroyImmediate);
            lastStage = NanayaComboStage.None;
            playedOpenerClip = false;
            hasDomeAnchor = false;
            domeAnchorWorld = default;
            domeFrozen = false;
            domeDestroyedForSlam = false;
            comboMusicStarted = false;
            openerGhostsLeft = 0;
            openerGhostTimer = 0f;
            convergeGhostsLeft = 0;
            convergeGhostTimer = 0f;
            orbitTrailTimer = 0f;
            orbitTrailFreezeSec = 0f;
            airHit18Next = 0.90f;
            airHit2122Next = 0.90f;
            airHit2122Toggle = 0;
            orbitSfxToggle = 0;
            e05ICycle = 0;
            xz4Cycle = 0;
            delayedBaozhaTimer = -1f;
            playedOpenerVoice = false;
            playedMidVoice = false;
            playedAerialVoice = false;
            playedBlackFade = false;
            heroRevealedAt20s = false;
            crossSnappedPast = false;
            hasCasterPosOverride = false;
            hasCasterRotOverride = false;
            currentCasterAlpha = 1f;
            lastCasterEntry = null;
            lastCasterEntryIndex = -1;
            camDirector.Reset();
        }

        public bool HidesCasterMesh => lastStage != NanayaComboStage.None && currentCasterAlpha <= 0.01f;
        public bool IsComboMusicActive => comboMusicStarted;

        public bool TryGetCasterAlpha(out float alpha, out Color tint)
        {
            if (lastStage != NanayaComboStage.None && currentCasterAlpha < 0.995f)
            {
                alpha = Mathf.Clamp01(currentCasterAlpha);
                tint = Color.white;
                return true;
            }
            alpha = 1f;
            tint = Color.white;
            return false;
        }

        public void OnPauseChanged(bool paused)
        {
            isPaused = paused;
            camDirector.SetPaused(paused);
            for (int i = 0; i < soloClones.Count; i++) soloClones[i]?.SetPaused(paused);
            for (int i = 0; i < fadingClones.Count; i++) fadingClones[i]?.SetPaused(paused);
            orbitCloneA?.SetPaused(paused);
            orbitCloneB?.SetPaused(paused);
        }

        public void OnModelSwapped(UnitViews owner, UnitViews.Entry prev, UnitViews.Entry next)
        {
            lastOwner = owner;
            lastCasterEntry = next;
            float resumeMusicTime = comboMusicStarted && prev?.ComboMusic != null && prev.ComboMusic.isPlaying
                ? prev.ComboMusic.time
                : -1f;
            if (next != null && next.ModelPrefab != null)
            {
                owner.PrewarmAfterimageSlots(next.ModelPrefab, 24);
                if (currentCasterAlpha < 0.999f)
                    owner.ApplyUnitAlpha(next, currentCasterAlpha, Color.white);
                if (resumeMusicTime >= 0f && next.Transform != null && GameSettings.Current.MusicEnabled)
                {
                    var clip = UnitViews.LoadClip(SfxComboBgm);
                    if (clip != null)
                    {
                        if (next.ComboMusic == null)
                            next.ComboMusic = UnitViews.AddAudioSource(next.Transform.gameObject, spatial: false, priority: 32);
                        next.ComboMusic.clip = clip;
                        next.ComboMusic.loop = false;
                        next.ComboMusic.volume = GameSettings.Current.MusicVolume * 0.65f;
                        next.ComboMusic.time = Mathf.Clamp(resumeMusicTime, 0f, Mathf.Max(0f, clip.length - 0.05f));
                        next.ComboMusic.Play();
                        if (isPaused) next.ComboMusic.Pause();
                    }
                }
                var unit = next.CurrentUnit;
                if (unit != null)
                {
                    if (heroRevealedAt20s)
                        PlayCasterClip(next, unit, ClipThrow6, 1.00f, 0f, 0f);
                    else if (lastStage == NanayaComboStage.Act1Opener)
                        PlayCasterClip(next, unit, ClipThrow4, 1.00f, 0f, 0f);
                }
            }
        }

        public bool Step(
            UnitViews owner,
            UnitViews.Entry e,
            int entryIndex,
            Simulation drawnWorld,
            Unit unit,
            bool hidden,
            bool ownHeroUnit)
        {
            lastOwner = owner;
            lastCasterEntry = e;
            lastCasterEntryIndex = entryIndex;

            var combo = unit != null ? NanayaCombo.Of(unit) : null;
            if (combo == null || !combo.Active || !unit.IsAlive)
            {
                if (lastStage != NanayaComboStage.None)
                    Reset(destroyImmediate: false);
                return false;
            }

            float dt = (isPaused || VfxPlayer.Paused) ? 0f : Time.deltaTime * unit.TimeScale;

            float total = combo.TotalElapsed;
            var stage = combo.Stage;
            bool stageChanged = stage != lastStage;
            lastStage = stage;

            Vector3 groundVictim = WorldScale.ToWorld(combo.VictimPos);
            Vector3 victimCenter = ResolveVictimWorldCenter(owner, drawnWorld, combo);
            Vector3 groundCasterAnchor = WorldScale.ToWorld(combo.CasterAnchorPos);
            Vector3 fwd = ResolveFacing(combo);

            int viewerId = owner.ActiveOwnUnit != null ? owner.ActiveOwnUnit.Id : -1;
            bool isParticipant = ownHeroUnit || (viewerId >= 0 && viewerId == combo.VictimId);
            bool sceneVisible = isParticipant || !hidden || IsSimPointVisible(combo.VictimPos);

            // Delayed baozha.mdx (+0.03 s after Act 2 t=5.00 s blood burst, war3map.j:140552/140909)
            if (delayedBaozhaTimer >= 0f && dt > 0f)
            {
                delayedBaozhaTimer -= dt;
                if (delayedBaozhaTimer <= 0f)
                {
                    delayedBaozhaTimer = -1f;
                    if (sceneVisible)
                    {
                        var bz = owner.SpawnTimed(MdxFinalBoom, unit, -1, null, 1.80f, delayedBaozhaPos, delayedBaozhaRot, destroyImmediate: false);
                        bz?.SetUniformScale(1.15f);
                    }
                }
            }

            // Suppress overhead HP bars / outlines during entire 23s cutscene
            if (isParticipant && combo.IsCutsceneStage)
            {
                owner.HideCinematicChromeFor(unit.Id, hideBar: true, hideOutline: true);
                if (combo.VictimId >= 0)
                    owner.HideCinematicChromeFor(combo.VictimId, hideBar: true, hideOutline: true);
            }

            // Backdrop domes: e01J at initial CasterAnchorPos (freezes at 0.94 s, destroys at 21.90 s), e02B at VictimPos (20.00 s)
            if (stage == NanayaComboStage.Act2Execution && (combo.PhaseFlags & NanayaCombo.FlagGroundSlamStart) != 0)
                domeDestroyedForSlam = true;
            if (!hasDomeAnchor)
            {
                hasDomeAnchor = true;
                domeAnchorWorld = groundCasterAnchor;
            }
            bool showDome = isParticipant && !domeDestroyedForSlam;
            bool showOrigin = sceneVisible && !domeDestroyedForSlam && stage < NanayaComboStage.Act2Execution;
            SyncBackdropDomes(unit, domeAnchorWorld, groundVictim, showDome, showOrigin, total);

            // Exact jo_fbt G4 BGM (QY-CusBGM6.mp3) for both participants while Music is enabled
            SyncComboMusic(e, unit, isParticipant);

            // Opener voices (1.00 s QY_YX_HG1, 6.20 s QY_YX_HG12)
            if (!playedOpenerVoice && total >= OpenerVoiceTime)
            {
                playedOpenerVoice = true;
                if (sceneVisible)
                    Play2DOrPositional(owner, unit, SfxVoiceStart, groundVictim, isParticipant, 1.00f);
            }
            if (!playedMidVoice && total >= MidVoiceTime)
            {
                playedMidVoice = true;
                if (sceneVisible)
                    Play2DOrPositional(owner, unit, SfxVoiceMid, groundVictim, isParticipant, 1.00f);
            }

            // Act 2 air hit SFX cadence (t2 = 0.90..4.00 s: ClaHit18 every 1.20 s, alt ClaHit21/22 every 0.20 s)
            if (stage == NanayaComboStage.Act2AerialBarrage && combo.StageElapsed >= 0.90f && sceneVisible)
            {
                float t2 = combo.StageElapsed;
                if (t2 >= airHit18Next)
                {
                    airHit18Next += 1.20f;
                    Play2DOrPositional(owner, unit, SfxClaHit18, victimCenter, isParticipant, 0.72f);
                }
                if (t2 >= airHit2122Next)
                {
                    airHit2122Next += 0.20f;
                    string sfx = (airHit2122Toggle++ & 1) == 0 ? SfxClaHit21 : SfxClaHit22;
                    Play2DOrPositional(owner, unit, sfx, victimCenter, isParticipant, 0.48f);
                }
            }

            // Drive real hero (qiye1.fbx) backslide, alpha fade, reveal at 20.00s, and Ghost_Set opener trails
            UpdateCasterStaging(owner, e, unit, combo, stageChanged, total, groundCasterAnchor, groundVictim, fwd, sceneVisible, isParticipant, dt);

            // Drive fading clones (HBQY_G_Duang2: alpha 255 -> 0 over 0.765 s)
            UpdateFadingClones(dt);

            // Drive persistent dual orbit clones FA07/BE37 across 8.30..16.00 s
            UpdateDualOrbitAndLeap(owner, unit, combo, total, groundVictim, fwd, sceneVisible, dt);

            // Exact WC3 camera for both participants
            camDirector.QueueCamera(owner, drawnWorld, unit, combo, groundVictim, victimCenter, fwd, isParticipant);

            return true;
        }

        public void OnLateUpdate(UnitViews owner, UnitViews.Entry e, int entryIndex)
        {
            var unit = e?.CurrentUnit;
            var combo = unit != null ? NanayaCombo.Of(unit) : null;
            if (combo == null || !combo.Active)
                return;

            // Re-apply caster backslide / reveal transform after UnitViews.Sync positions it at sim anchor
            if (e.Transform != null)
            {
                if (hasCasterPosOverride) e.Transform.position = casterPosOverride;
                if (hasCasterRotOverride) e.Transform.rotation = casterRotOverride;
            }
            if (currentCasterAlpha < 0.999f)
                owner.ApplyUnitAlpha(e, currentCasterAlpha, Color.white);
        }

        public void OnAbilityCue(UnitViews owner, UnitViews.Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
        {
            var combo = unit != null ? NanayaCombo.Of(unit) : null;
            if (combo == null) return;

            Vector3 groundVictim = WorldScale.ToWorld(combo.VictimPos);
            Vector3 groundAnchor = WorldScale.ToWorld(combo.CasterAnchorPos);
            Vector3 victimCenter = ResolveVictimWorldCenter(owner, owner.ActiveWorld, combo);
            Vector3 fwd = ResolveFacing(combo);
            float baseAngleRad = Mathf.Atan2(fwd.z, fwd.x);
            Quaternion fwdRot = Quaternion.LookRotation(fwd, Vector3.up);

            int viewerId = owner.ActiveOwnUnit != null ? owner.ActiveOwnUnit.Id : -1;
            bool isParticipant = own || (viewerId >= 0 && viewerId == combo.VictimId);
            bool posVisible = isParticipant || !hidden || IsSimPointVisible(ev.Position != default ? ev.Position : combo.VictimPos);

            switch (ev.SecondaryId)
            {
                case NanayaCombo.CueBlocked:
                    if (posVisible)
                    {
                        owner.PlayPositionalSound(SfxClaHit, victimCenter + Vector3.up * 0.9f, unit.TimeScale, unit.Id, 0.90f);
                        var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 1.00f, victimCenter + Vector3.up * 0.9f, fwdRot, destroyImmediate: false);
                        spark?.SetUniformScale(1.10f);
                    }
                    if (isParticipant) FollowCamera.Shake(1.6f, 0.09f);
                    break;

                case NanayaCombo.CueStart:
                    Reset(destroyImmediate: false);
                    lastOwner = owner;
                    lastCasterEntry = e;
                    lastCasterEntryIndex = unit.Id;
                    hasDomeAnchor = true;
                    domeAnchorWorld = groundAnchor;
                    openerGhostsLeft = 6;
                    openerGhostTimer = 0.14f;
                    orbitTrailFreezeSec = 0f;
                    airHit18Next = 0.90f;
                    airHit2122Next = 0.90f;
                    airHit2122Toggle = 0;
                    orbitSfxToggle = 0;
                    e05ICycle = 0;
                    xz4Cycle = 0;
                    playedOpenerClip = false;
                    SyncBackdropDomes(unit, domeAnchorWorld, groundVictim, showDome: isParticipant, showOrigin: posVisible, total: 0f);
                    SyncComboMusic(e, unit, isParticipant);
                    break;

                case NanayaCombo.CueCloneSpawn:
                {
                    if (!posVisible) break;
                    int idx = Mathf.Clamp(combo.CloneSpawnIndex - 1, 0, 7);
                    SpawnSoloClone(owner, unit, idx, groundVictim, baseAngleRad);
                    break;
                }

                case NanayaCombo.CueSoloStrike:
                {
                    int idx = Mathf.Clamp(combo.HitsDone - 1, 0, 7);

                    CloneActor clone = idx < soloClones.Count ? soloClones[idx] : null;
                    if (posVisible)
                    {
                        Play2DOrPositional(owner, unit, SfxSlashHit1, groundVictim, isParticipant, 0.80f);
                        Vector3 chest = groundVictim + Vector3.up * 0.90f;
                        owner.SpawnTimed(MdxHitSpark, unit, -1, null, 1.00f, chest, fwdRot, destroyImmediate: false)?.SetUniformScale(0.95f);
                        owner.SpawnTimed(MdxStampedeHit, unit, -1, null, 1.40f, chest, fwdRot, destroyImmediate: false)?.SetUniformScale(1.0f);

                        // Scattered magenta zhanji-blueX-shu (r=10u, h=125..200u, pitch=25..60°, scale=1.0..1.8)
                        SpawnScatteredZhanji(owner, unit, MdxSlashBlue1, groundVictim, 0f, 10f, 10f, 125f, 200f, 25f, 60f, 1.0f, 1.8f);

                        // e05I (az_dg01_zi.mdx) at clone + 20 WC3 u facing victim
                        if (clone != null)
                        {
                            int mod = idx % 4;
                            int seq = mod == 0 || mod == 1 ? 2 : 0; // Birth-3 (idx 2) / Birth-1 (idx 0)
                            float hWc3 = mod == 1 ? 20f : 65f;
                            SpawnE05ISlash(owner, unit, clone.WorldPos, groundVictim, 20f, hWc3, seq, 0.80f);
                        }
                    }

                    // Clone fade logic: #6 (idx 6) becomes FA07, #7 (idx 7) becomes BE37 (NOT faded!)
                    if (clone != null)
                    {
                        clone.SetSpeed(0.20f * unit.TimeScale);
                        if (idx == 6)
                        {
                            clone.PersistentOrbitClone = true;
                            clone.AngleOffsetDeg = 180f;
                            orbitCloneA = clone;
                        }
                        else if (idx == 7)
                        {
                            clone.PersistentOrbitClone = true;
                            clone.AngleOffsetDeg = 360f;
                            orbitCloneB = clone;
                        }
                        else
                        {
                            clone.FadeTimer = 0f;
                            fadingClones.Add(clone);
                        }
                    }

                    if (isParticipant)
                    {
                        TriggerCyclicMaskFlash();
                        FollowCamera.Shake(1.6f, 0.20f);
                    }
                    break;
                }

                case NanayaCombo.CueOrbitStart:
                    orbitTrailTimer = 0.20f;
                    orbitTrailFreezeSec = 0f;
                    EnsureOrbitClonesExist(owner, unit, groundVictim, baseAngleRad);
                    if (orbitCloneA != null) orbitCloneA.SetClip(ClipDashPose, 1.00f * unit.TimeScale, 0f, WrapMode.Loop);
                    if (orbitCloneB != null) orbitCloneB.SetClip(ClipDashPose, 1.00f * unit.TimeScale, 0f, WrapMode.Loop);
                    break;

                case NanayaCombo.CueOrbitTick:
                    if (posVisible)
                    {
                        string hitSfx = ((orbitSfxToggle++ & 1) == 0) ? SfxSlashHit1 : SfxSlashHit2;
                        Play2DOrPositional(owner, unit, hitSfx, groundVictim, isParticipant, 0.78f);

                        // 2x StampedeMissileDeath at persistent e01F dummies (victim + 10u, flyHeight 125u, war3map.j:139701-139718, 139782-139783)
                        float orbitDeltaDeg = combo.StageElapsed * OrbitSpeedDegPerSec;
                        float angA = baseAngleRad + (180f + orbitDeltaDeg) * Mathf.Deg2Rad;
                        float angB = baseAngleRad + (360f + orbitDeltaDeg) * Mathf.Deg2Rad;
                        Vector3 hitOff = new Vector3(fwd.x, 0f, fwd.z) * (10f * Wc3ToMeters);
                        Vector3 hitPos = new Vector3(groundVictim.x + hitOff.x, groundVictim.y + 125f * Wc3ToMeters, groundVictim.z + hitOff.z);
                        owner.SpawnTimed(MdxStampedeHit, unit, -1, null, 1.80f, hitPos, Wc3E01FRotation(angA * Mathf.Rad2Deg, 0f), destroyImmediate: false)?.SetUniformScale(1.0f);
                        owner.SpawnTimed(MdxStampedeHit, unit, -1, null, 1.80f, hitPos, Wc3E01FRotation(angB * Mathf.Rad2Deg, 0f), destroyImmediate: false)?.SetUniformScale(1.0f);

                        // 3x zhanji-blueX-shu (10u, 100-300u, 200-500u) + 1x zhanji-blueX-shu2 (200-500u)
                        SpawnScatteredZhanji(owner, unit, MdxSlashBlue1, groundVictim, 0f, 10f, 10f, 125f, 200f, 25f, 60f, 1.0f, 1.8f);
                        SpawnScatteredZhanji(owner, unit, MdxSlashBlue1, groundVictim, 0f, 100f, 300f, 125f, 200f, 10f, 60f, 0.7f, 1.7f);
                        SpawnScatteredZhanji(owner, unit, MdxSlashBlue1, groundVictim, 0f, 200f, 500f, 125f, 200f, 10f, 60f, 0.7f, 1.7f);
                        SpawnScatteredZhanji(owner, unit, MdxSlashBlue2, groundVictim, 0f, 200f, 500f, 125f, 200f, 10f, 60f, 0.7f, 1.7f);

                        // 4x e05I (az_dg01_zi): #0,#1 at FA07+5u (#1 scale 0.7-1.2), #2,#3 at BE37+5u (war3map.j:139844-139941)
                        for (int k = 0; k < 4; k++)
                        {
                            var src = k < 2 ? orbitCloneA : orbitCloneB;
                            if (src == null) continue;
                            int seq = 2 - (e05ICycle++ % 3); // 2, 1, 0
                            float sc = (k == 1) ? Mathf.Lerp(0.7f, 1.2f, NextRand01()) : Mathf.Lerp(0.8f, 1.1f, NextRand01());
                            SpawnE05ISlash(owner, unit, src.WorldPos, groundVictim, 5f, 65f, seq, sc);
                        }
                    }
                    if (isParticipant) FollowCamera.Shake(2.6f, 0.18f);
                    break;

                case NanayaCombo.CueConvergeBackstep:
                    if (posVisible)
                        Play2DOrPositional(owner, unit, SfxLaunchWhoosh, groundVictim, isParticipant, 1.00f);
                    convergeGhostsLeft = 6;
                    convergeGhostTimer = 0.14f;
                    convergeGhostInterval = 0.04f;
                    convergeGhostFade = GhostDeathFadeHalf;
                    if (orbitCloneA != null)
                    {
                        orbitCloneA.BasePos = orbitCloneA.WorldPos;
                        orbitCloneA.LeapDirRad = Mathf.Atan2(groundVictim.z - orbitCloneA.WorldPos.z, groundVictim.x - orbitCloneA.WorldPos.x);
                        orbitCloneA.SetClip(ClipThrow4, 1.00f * unit.TimeScale, 0f, WrapMode.ClampForever);
                    }
                    if (orbitCloneB != null)
                    {
                        orbitCloneB.BasePos = orbitCloneB.WorldPos;
                        orbitCloneB.LeapDirRad = Mathf.Atan2(groundVictim.z - orbitCloneB.WorldPos.z, groundVictim.x - orbitCloneB.WorldPos.x);
                        orbitCloneB.SetClip(ClipThrow4, 1.00f * unit.TimeScale, 0f, WrapMode.ClampForever);
                    }
                    break;

                case NanayaCombo.CueConvergeLeap:
                    convergeGhostsLeft = 30;
                    convergeGhostTimer = 0f;
                    convergeGhostInterval = 0.14f;
                    convergeGhostFade = GhostDeathFadeFull;
                    if (orbitCloneA != null)
                    {
                        orbitCloneA.BasePos = orbitCloneA.WorldPos;
                        orbitCloneA.SetClip(ClipThrow5, 0.50f * unit.TimeScale, 0f, WrapMode.ClampForever);
                    }
                    if (orbitCloneB != null)
                    {
                        orbitCloneB.BasePos = orbitCloneB.WorldPos;
                        orbitCloneB.SetClip(ClipThrow5, 0.50f * unit.TimeScale, 0f, WrapMode.ClampForever);
                    }
                    break;

                case NanayaCombo.CueCrossSlash:
                {
                    crossSnappedPast = true;
                    convergeGhostsLeft = 0;
                    if (lastCasterEntryIndex >= 0)
                        owner.HideIkkiAfterimagesFor(lastCasterEntryIndex);
                    if (posVisible)
                    {
                        Play2DOrPositional(owner, unit, SfxClaHit, groundVictim, isParticipant, 1.00f);
                        Play2DOrPositional(owner, unit, SfxSlashCut, groundVictim, isParticipant, 1.00f);
                        owner.SpawnTimed(MdxStarFlash, unit, -1, null, 0.60f, groundVictim + Vector3.up * 0.90f, fwdRot, destroyImmediate: false)?.SetUniformScale(1.0f);

                        // 2x coarse slash zi2 (scale 2.0, pitch 193° at each clone's leap pos & height)
                        SpawnCrossAtClone(owner, unit, orbitCloneA, groundVictim);
                        SpawnCrossAtClone(owner, unit, orbitCloneB, groundVictim);
                    }
                    // Snap both clones 500 WC3 u past victim at h = 0 and play spell_throw_six (war3map.j:140147-140150)
                    orbitCloneA?.SetClip(ClipThrow6, 1.00f * unit.TimeScale, 0f, WrapMode.ClampForever);
                    orbitCloneB?.SetClip(ClipThrow6, 1.00f * unit.TimeScale, 0f, WrapMode.ClampForever);
                    SnapClonePastVictim(orbitCloneA, groundVictim);
                    SnapClonePastVictim(orbitCloneB, groundVictim);
                    if (isParticipant)
                    {
                        ownsScreenFlash = true;
                        GameHud.TriggerScreenFlash(FlashWhite85, FlashBlackClear, 0.50f);
                    }
                    break;
                }

                case NanayaCombo.CueAct1BloodLaunch:
                    if (posVisible)
                    {
                        Play2DOrPositional(owner, unit, SfxClaHit2, groundVictim, isParticipant, 1.00f);
                        Play2DOrPositional(owner, unit, SfxFinishBurst, groundVictim, isParticipant, 1.00f);
                        SpawnAct1BloodBurst(owner, unit, groundVictim, fwdRot);
                    }
                    // Fade out FA07 & BE37 via HBQY_G_Duang2
                    if (orbitCloneA != null) { orbitCloneA.FadeTimer = 0f; fadingClones.Add(orbitCloneA); orbitCloneA = null; }
                    if (orbitCloneB != null) { orbitCloneB.FadeTimer = 0f; fadingClones.Add(orbitCloneB); orbitCloneB = null; }
                    if (isParticipant)
                    {
                        ownsScreenFlash = true;
                        GameHud.TriggerScreenFlash(FlashRed75, FlashBlackClear, 1.00f, MaskDreamFilter);
                        FollowCamera.Shake(5.5f, 0.50f);
                    }
                    break;

                case NanayaCombo.CueAct2Peak:
                    if (!playedAerialVoice)
                    {
                        playedAerialVoice = true;
                        if (posVisible)
                            Play2DOrPositional(owner, unit, SfxVoiceAerial, victimCenter, isParticipant, 1.00f);
                    }
                    break;

                case NanayaCombo.CueAerialTick:
                    if (posVisible)
                    {
                        float vicHeightWc3 = (victimCenter.y - groundVictim.y) / Wc3ToMeters;
                        Vector3 chest = victimCenter + Vector3.up * 0.90f;
                        owner.SpawnTimed(MdxHitSpark, unit, -1, null, 1.00f, chest, fwdRot, destroyImmediate: false)?.SetUniformScale(0.95f);
                        owner.SpawnTimed(MdxStarFlash, unit, -1, null, 0.60f, chest, fwdRot, destroyImmediate: false)?.SetUniformScale(1.0f);

                        // Scattered magenta zhanji-blueX-shu (10u) + zhanji-blueX-shu2 (200-500u)
                        SpawnScatteredZhanji(owner, unit, MdxSlashBlue1, groundVictim, vicHeightWc3, 10f, 10f, 100f, 200f, 25f, 60f, 1.0f, 1.8f);
                        SpawnScatteredZhanji(owner, unit, MdxSlashBlue2, groundVictim, vicHeightWc3, 200f, 500f, 100f, 200f, 10f, 60f, 0.7f, 1.7f);

                        // 3x Mr.War3_XZ4_zi — CRITICAL: SEQ[0] is a 0-ms watermark, MUST call SetSequence(1)!
                        for (int k = 0; k < 3; k++)
                        {
                            float yawDeg;
                            float pitchDeg;
                            float sc;
                            if (k < 2)
                            {
                                int c = (xz4Cycle++ % 3) + 1;
                                yawDeg = NextRand01() * 360f;
                                pitchDeg = c == 1 ? 125f : (c == 2 ? 45f : 0f);
                                sc = Mathf.Lerp(0.6f, 1.0f, NextRand01());
                            }
                            else
                            {
                                yawDeg = baseAngleRad * Mathf.Rad2Deg + 180f;
                                pitchDeg = Mathf.Lerp(45f, 150f, NextRand01());
                                sc = Mathf.Lerp(0.6f, 1.3f, NextRand01());
                            }
                            Vector3 xzPos = new Vector3(groundVictim.x, victimCenter.y + 150f * Wc3ToMeters, groundVictim.z);
                            var xz = owner.SpawnTimed(MdxAirSlash, unit, -1, null, 0.90f, xzPos, Wc3E01FRotation(yawDeg, pitchDeg), destroyImmediate: false);
                            if (xz != null)
                            {
                                xz.SetSequence(1);
                                xz.SetUniformScale(sc);
                            }
                        }
                    }
                    if (isParticipant)
                    {
                        TriggerCyclicMaskFlash();
                        FollowCamera.Shake(2.8f, 0.18f);
                    }
                    break;

                case NanayaCombo.CueFinalSlash:
                {
                    heroRevealedAt20s = true;
                    currentCasterAlpha = 1f;
                    // Teleport real hero to sim CasterAnchorPos (+200 WC3 u behind victim, nav-clamped; flat void plane while dome is active)
                    Vector3 revealPos = WorldScale.ToWorld(combo.CasterAnchorPos);
                    revealPos.y = groundVictim.y;
                    casterPosOverride = revealPos;
                    casterRotOverride = fwdRot;
                    hasCasterPosOverride = true;
                    hasCasterRotOverride = true;
                    if (e != null)
                    {
                        if (e.Transform != null) e.Transform.SetPositionAndRotation(revealPos, fwdRot);
                        owner.ApplyUnitAlpha(e, 1f, Color.white);
                        PlayCasterClip(e, unit, ClipThrow6, 1.00f, 0f, 0f);
                    }
                    if (posVisible)
                    {
                        Play2DOrPositional(owner, unit, SfxClaHit, victimCenter, isParticipant, 1.00f);
                        owner.SpawnTimed(MdxStarFlash, unit, -1, null, 0.60f, victimCenter + Vector3.up * 0.90f, fwdRot, destroyImmediate: false)?.SetUniformScale(1.0f);
                        // GIANT vertical coarse slash zi2 (scale 4.0, yaw base+270°, pitch 270° at victim height)
                        // VRTX spans [-444..+444] around origin, so spawning at victimCenter cleaves from +11.5 m above straight through victim to ground.
                        Quaternion giantRot = Wc3E01FRotation(baseAngleRad * Mathf.Rad2Deg + 270f, 270f);
                        var giant = owner.SpawnTimed(MdxCrossSlash, unit, -1, null, 0.50f, victimCenter, giantRot, destroyImmediate: false);
                        giant?.SetUniformScale(4.0f);
                        owner.SpawnTimed(MdxShockwave, unit, -1, null, 0.85f, revealPos + Vector3.up * 0.05f, fwdRot, destroyImmediate: false)?.SetUniformScale(1.0f);
                    }
                    if (isParticipant)
                    {
                        ownsScreenFlash = true;
                        GameHud.TriggerScreenFlash(FlashRed85, FlashBlackClear, 0.50f);
                    }
                    break;
                }

                case NanayaCombo.CueFinalBlood:
                    if (posVisible)
                    {
                        Play2DOrPositional(owner, unit, SfxClaHit2, victimCenter, isParticipant, 1.00f);
                        Play2DOrPositional(owner, unit, SfxFinishBurst, victimCenter, isParticipant, 1.00f);
                        SpawnAct2BloodBurst(owner, unit, victimCenter, fwdRot);
                        // baozha.mdx delayed +0.03 s (war3map.j:140552/140909)
                        delayedBaozhaTimer = 0.03f;
                        delayedBaozhaPos = victimCenter;
                        delayedBaozhaRot = fwdRot;
                    }
                    if (isParticipant)
                    {
                        ownsScreenFlash = true;
                        GameHud.TriggerScreenFlash(FlashRed75, FlashBlackClear, 1.00f, MaskDreamFilter);
                        FollowCamera.Shake(5.5f, 0.50f);
                    }
                    break;

                case NanayaCombo.CueGroundSlamStart:
                    domeDestroyedForSlam = true;
                    if (domeFx != null)
                    {
                        if (domeFx.IsAlive) domeFx.Destroy();
                        domeFx = null;
                    }
                    break;

                case NanayaCombo.CueGroundImpact:
                    if (posVisible)
                    {
                        Play2DOrPositional(owner, unit, SfxClaHit23, groundVictim, isParticipant, 1.00f);
                        owner.SpawnTimed(MdxShockwave, unit, -1, null, 0.85f, groundVictim + Vector3.up * 0.05f, fwdRot, destroyImmediate: false)?.SetUniformScale(2.0f);
                    }
                    if (isParticipant)
                        FollowCamera.Shake(6.5f, 0.50f);
                    break;

                case NanayaCombo.CueEnd:
                    Reset(destroyImmediate: false);
                    break;
            }
        }

        void UpdateCasterStaging(
            UnitViews owner,
            UnitViews.Entry e,
            Unit unit,
            NanayaCombo combo,
            bool stageChanged,
            float total,
            Vector3 groundCasterAnchor,
            Vector3 groundVictim,
            Vector3 fwd,
            bool sceneVisible,
            bool isParticipant,
            float dt)
        {
            if (e == null) return;
            Quaternion fwdRot = Quaternion.LookRotation(fwd, Vector3.up);

            if (combo.Stage == NanayaComboStage.Act1Opener || (combo.Stage == NanayaComboStage.Act1SoloSlashes && total < OpenerFadeEnd))
            {
                // Act 1 Opener: spell_throw_four (1.0x), slide back 480u (0.14..0.60s), fade 1 -> 0 (0.60..1.62s)
                if (!playedOpenerClip)
                {
                    playedOpenerClip = true;
                    PlayCasterClip(e, unit, ClipThrow4, 1.00f, 0f, 0f);
                }
                else
                    EnsureCasterClip(e, unit, ClipThrow4, 1.00f);

                float backU = Mathf.Clamp01((total - OpenerBackStart) / (OpenerBackEnd - OpenerBackStart));
                float backDistMeters = backU * BackstepTotalDistWc3 * Wc3ToMeters;
                Vector3 pos = groundCasterAnchor - fwd * backDistMeters;
                pos.y = groundVictim.y;
                casterPosOverride = pos;
                casterRotOverride = fwdRot;
                hasCasterPosOverride = true;
                hasCasterRotOverride = true;
                if (e.Transform != null) e.Transform.SetPositionAndRotation(pos, fwdRot);

                // Ghost_Set: 6 ghosts, delay 0.14s, interval 0.04s, alpha 180/255, fade 0.444s (Frame=0.50)
                if (openerGhostsLeft > 0 && sceneVisible && dt > 0f)
                {
                    openerGhostTimer -= dt;
                    if (openerGhostTimer <= 0f)
                    {
                        openerGhostTimer += 0.04f;
                        openerGhostsLeft--;
                        float animTime = e.Animation != null && e.Animation[ClipThrow4] is AnimationState os ? os.time : 0f;
                        float openerClipTime = animTime > 0.001f ? animTime : total;
                        SpawnUntintedGhost(owner, pos, fwdRot, ClipThrow4, openerClipTime, unit.TimeScale, GhostDeathFadeHalf);
                    }
                }

                // Alpha 1 -> 0 (0.60..1.62s) + Exact WC3 full blackout (0.60..1.26s -> 100% black, held until 2.10s first hit)
                if (total >= OpenerFadeStart)
                {
                    float u = Mathf.Clamp01((total - OpenerFadeStart) / (OpenerFadeEnd - OpenerFadeStart));
                    currentCasterAlpha = 1f - u;
                    if (!playedBlackFade)
                    {
                        playedBlackFade = true;
                        if (isParticipant)
                        {
                            ownsScreenFlash = true;
                            GameHud.TriggerScreenFlash(FlashBlackClear, Color.black, 0.66f, null, holdEndDuration: 0.90f);
                        }
                    }
                }
                else
                {
                    currentCasterAlpha = 1f;
                }
                owner.ApplyUnitAlpha(e, currentCasterAlpha, Color.white);
            }
            else if (!heroRevealedAt20s && combo.Stage < NanayaComboStage.Act2Execution)
            {
                // Hero completely hidden (alpha=0) while clones act (1.62..20.00s)
                currentCasterAlpha = 0f;
                hasCasterPosOverride = false;
                hasCasterRotOverride = false;
                owner.ApplyUnitAlpha(e, 0f, Color.white);
            }
            else
            {
                // Act 2 20.00..23.00s: hero visible at sim CasterAnchorPos (+200 WC3 u behind victim) playing spell_throw_six
                currentCasterAlpha = 1f;
                owner.ApplyUnitAlpha(e, 1f, Color.white);
                bool beforeSlam = (combo.PhaseFlags & NanayaCombo.FlagGroundSlamStart) == 0;
                Vector3 revealPos = groundCasterAnchor;
                if (beforeSlam) revealPos.y = groundVictim.y;
                casterPosOverride = revealPos;
                casterRotOverride = fwdRot;
                hasCasterPosOverride = true;
                hasCasterRotOverride = true;
                if (e.Transform != null) e.Transform.SetPositionAndRotation(revealPos, fwdRot);
                EnsureCasterClip(e, unit, ClipThrow6, 1.00f);
            }
        }

        void SpawnSoloClone(UnitViews owner, Unit unit, int idx, Vector3 groundVictim, float baseAngleRad)
        {
            GameObject prefab = owner.ResolveTohnoShikiModel(1);
            if (prefab == null) return;

            int mod = idx % 4;
            float distWc3;
            float angleDeg;
            string clip;
            if (mod == 0)
            {
                distWc3 = 150f;
                angleDeg = Mathf.Lerp(45f, 90f, NextRand01());
                clip = ClipAttack;
            }
            else if (mod == 1)
            {
                distWc3 = 215f;
                angleDeg = Mathf.Lerp(225f, 270f, NextRand01());
                clip = ClipAttack1;
            }
            else if (mod == 2)
            {
                distWc3 = 175f;
                angleDeg = 180f;
                clip = ClipSlam3;
            }
            else
            {
                distWc3 = 175f;
                angleDeg = 360f;
                clip = ClipSlam3;
            }

            float rad = baseAngleRad + angleDeg * Mathf.Deg2Rad;
            Vector3 pos = groundVictim + new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad)) * (distWc3 * Wc3ToMeters);
            pos.y = groundVictim.y;

            var actor = CloneActor.Spawn(prefab, $"NanayaG4Clone_{idx}", isPaused || VfxPlayer.Paused);
            if (actor == null) return;
            actor.SlotIndex = idx;
            actor.SetPose(pos, groundVictim);
            actor.SetClip(clip, 1.00f * unit.TimeScale, 0f, WrapMode.ClampForever);
            soloClones.Add(actor);
        }

        void EnsureOrbitClonesExist(UnitViews owner, Unit unit, Vector3 groundVictim, float baseAngleRad)
        {
            if (orbitCloneA == null)
            {
                SpawnSoloClone(owner, unit, 6, groundVictim, baseAngleRad);
                if (soloClones.Count > 0)
                {
                    orbitCloneA = soloClones[soloClones.Count - 1];
                    orbitCloneA.PersistentOrbitClone = true;
                    orbitCloneA.AngleOffsetDeg = 180f;
                }
            }
            if (orbitCloneB == null)
            {
                SpawnSoloClone(owner, unit, 7, groundVictim, baseAngleRad);
                if (soloClones.Count > 0)
                {
                    orbitCloneB = soloClones[soloClones.Count - 1];
                    orbitCloneB.PersistentOrbitClone = true;
                    orbitCloneB.AngleOffsetDeg = 360f;
                }
            }
        }

        void UpdateDualOrbitAndLeap(
            UnitViews owner,
            Unit unit,
            NanayaCombo combo,
            float total,
            Vector3 groundVictim,
            Vector3 fwd,
            bool sceneVisible,
            float dt)
        {
            if (orbitCloneA == null && orbitCloneB == null)
                return;

            float baseAngleRad = Mathf.Atan2(fwd.z, fwd.x);
            var stage = combo.Stage;
            float stageElapsed = combo.StageElapsed;

            // CRITICAL: Branch strictly on combo.Stage & PhaseFlags (never float `total < 11.40f`!)
            // so float drift at tick 684 never lets UpdateSingleOrbit overwrite ClipThrow4 back to ClipDashPose.
            if (stage == NanayaComboStage.Act1DualOrbit)
            {
                // Slow dual orbit: +1.15° / 0.02 s = 57.5°/s at r = 175 WC3 u
                float orbitDeltaDeg = stageElapsed * OrbitSpeedDegPerSec;
                UpdateSingleOrbit(orbitCloneA, baseAngleRad, 180f + orbitDeltaDeg, groundVictim, unit);
                UpdateSingleOrbit(orbitCloneB, baseAngleRad, 360f + orbitDeltaDeg, groundVictim, unit);

                if (sceneVisible && dt > 0f)
                {
                    orbitTrailTimer -= dt;
                    if (orbitTrailTimer <= 0f)
                    {
                        orbitTrailTimer += CloneTrailInterval;
                        // Exact WC3 progressive freeze (war3map.j:139964-139992): +0.02 s per step, wraps at 0.20 s -> 0.00 s
                        orbitTrailFreezeSec += 0.02f;
                        if (orbitCloneA != null)
                            SpawnUntintedGhost(owner, orbitCloneA.WorldPos, orbitCloneA.Root.transform.rotation, ClipDashPose, 0f, unit.TimeScale, Duang2FadeDuration, animRate: 1.0f, freezeDuration: orbitTrailFreezeSec, startAlpha: 1f);
                        if (orbitTrailFreezeSec >= 0.20f - 1e-4f)
                            orbitTrailFreezeSec = 0f;
                        if (orbitCloneB != null)
                            SpawnUntintedGhost(owner, orbitCloneB.WorldPos, orbitCloneB.Root.transform.rotation, ClipDashPose, 0f, unit.TimeScale, Duang2FadeDuration, animRate: 1.0f, freezeDuration: orbitTrailFreezeSec, startAlpha: 1f);
                    }
                }
            }
            else if (stage == NanayaComboStage.Act1LeapAndCross && (combo.PhaseFlags & NanayaCombo.FlagConvergeLeap) == 0)
            {
                // Converge backstep: exact 480 WC3 u backward during stageElapsed 0.14..0.60 s with spell_throw_four (1.0x)
                orbitCloneA?.SetClip(ClipThrow4, 1.00f * unit.TimeScale, stageElapsed, WrapMode.ClampForever);
                orbitCloneB?.SetClip(ClipThrow4, 1.00f * unit.TimeScale, stageElapsed, WrapMode.ClampForever);
                float backU = Mathf.Clamp01((stageElapsed - ConvergeBackStartRel) / (ConvergeBackEndRel - ConvergeBackStartRel));
                float backDistMeters = backU * BackstepTotalDistWc3 * Wc3ToMeters;
                UpdateSingleBackstep(orbitCloneA, backDistMeters, groundVictim);
                UpdateSingleBackstep(orbitCloneB, backDistMeters, groundVictim);
                TickConvergeGhosts(owner, unit, ClipThrow4, stageElapsed, sceneVisible, dt);
            }
            else if (stage == NanayaComboStage.Act1LeapAndCross
                && (combo.PhaseFlags & NanayaCombo.FlagConvergeLeap) != 0
                && (combo.PhaseFlags & NanayaCombo.FlagCrossSlash) == 0
                && !crossSnappedPast)
            {
                // Exact Ctf_Pak(D=900, T=4.50, H=250) parabolic arc toward & through victim with spell_throw_five (0.5x)
                float leapT = Mathf.Max(0f, stageElapsed - ConvergeLeapRel);
                orbitCloneA?.SetClip(ClipThrow5, 0.50f * unit.TimeScale, leapT * 0.50f, WrapMode.ClampForever);
                orbitCloneB?.SetClip(ClipThrow5, 0.50f * unit.TimeScale, leapT * 0.50f, WrapMode.ClampForever);
                float u = Mathf.Clamp01(leapT / CtfLeapTime);
                float distMeters = CtfLeapDistWc3 * u * Wc3ToMeters;
                float flyWc3 = 4f * CtfLeapHeightWc3 * u * (1f - u);
                UpdateSingleLeap(orbitCloneA, distMeters, flyWc3, groundVictim);
                UpdateSingleLeap(orbitCloneB, distMeters, flyWc3, groundVictim);
                TickConvergeGhosts(owner, unit, ClipThrow5, leapT * 0.50f, sceneVisible, dt);
            }
        }

        static void UpdateSingleOrbit(CloneActor clone, float baseAngleRad, float angleOffsetDeg, Vector3 groundVictim, Unit unit)
        {
            if (clone == null || clone.Root == null) return;
            float rad = baseAngleRad + angleOffsetDeg * Mathf.Deg2Rad;
            Vector3 pos = groundVictim + new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad)) * (OrbitRadiusWc3 * Wc3ToMeters);
            pos.y = groundVictim.y;
            clone.SetPose(pos, groundVictim);
            clone.FlyHeightWc3 = 0f;
            clone.SetClip(ClipDashPose, 1.00f * unit.TimeScale, 0f, WrapMode.Loop);
        }

        static void UpdateSingleBackstep(CloneActor clone, float backDistMeters, Vector3 groundVictim)
        {
            if (clone == null || clone.Root == null) return;
            Vector3 backDir = new Vector3(-Mathf.Cos(clone.LeapDirRad), 0f, -Mathf.Sin(clone.LeapDirRad));
            Vector3 pos = clone.BasePos + backDir * backDistMeters;
            pos.y = groundVictim.y;
            clone.SetPose(pos, groundVictim);
            clone.FlyHeightWc3 = 0f;
        }

        static void UpdateSingleLeap(CloneActor clone, float distMeters, float flyWc3, Vector3 groundVictim)
        {
            if (clone == null || clone.Root == null) return;
            Vector3 moveDir = new Vector3(Mathf.Cos(clone.LeapDirRad), 0f, Mathf.Sin(clone.LeapDirRad));
            Vector3 pos = clone.BasePos + moveDir * distMeters;
            pos.y = groundVictim.y + flyWc3 * Wc3ToMeters;
            clone.FlyHeightWc3 = flyWc3;
            clone.WorldPos = pos;
            clone.Root.transform.position = pos;
            clone.Root.transform.rotation = Quaternion.LookRotation(moveDir, Vector3.up);
        }

        static void SnapClonePastVictim(CloneActor clone, Vector3 groundVictim)
        {
            if (clone == null || clone.Root == null) return;
            Vector3 dir = new Vector3(Mathf.Cos(clone.LeapDirRad), 0f, Mathf.Sin(clone.LeapDirRad));
            Vector3 pos = groundVictim + dir * (500f * Wc3ToMeters);
            pos.y = groundVictim.y;
            clone.FlyHeightWc3 = 0f;
            clone.WorldPos = pos;
            clone.Root.transform.position = pos;
            clone.Root.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
        }

        void TickConvergeGhosts(UnitViews owner, Unit unit, string clip, float fallbackClipTime, bool sceneVisible, float dt)
        {
            if (convergeGhostsLeft <= 0 || !sceneVisible || dt <= 0f) return;
            convergeGhostTimer -= dt;
            if (convergeGhostTimer <= 0f)
            {
                convergeGhostTimer += convergeGhostInterval;
                convergeGhostsLeft--;
                if (orbitCloneA != null)
                {
                    float tA = orbitCloneA.GetClipTime(clip);
                    SpawnUntintedGhost(owner, orbitCloneA.WorldPos, orbitCloneA.Root.transform.rotation, clip, tA > 0.001f ? tA : fallbackClipTime, unit.TimeScale, convergeGhostFade);
                }
                if (orbitCloneB != null)
                {
                    float tB = orbitCloneB.GetClipTime(clip);
                    SpawnUntintedGhost(owner, orbitCloneB.WorldPos, orbitCloneB.Root.transform.rotation, clip, tB > 0.001f ? tB : fallbackClipTime, unit.TimeScale, convergeGhostFade);
                }
            }
        }

        void UpdateFadingClones(float dt)
        {
            for (int i = fadingClones.Count - 1; i >= 0; i--)
            {
                var c = fadingClones[i];
                if (c == null || c.Root == null)
                {
                    fadingClones.RemoveAt(i);
                    continue;
                }
                c.FadeTimer += dt;
                float alpha = 1f - c.FadeTimer / Duang2FadeDuration;
                if (alpha <= 0f)
                {
                    c.DestroyActor();
                    fadingClones.RemoveAt(i);
                }
                else
                {
                    c.SetAlpha(alpha);
                }
            }
        }

        void SyncBackdropDomes(Unit unit, Vector3 groundAnchor, Vector3 groundVictim, bool showDome, bool showOrigin, float total)
        {
            if (showDome)
            {
                Vector3 domePos = new Vector3(groundAnchor.x, groundVictim.y + 0.01f, groundAnchor.z);
                bool spawned = UnitViews.SyncLoopEffect(ref domeFx, true, MdxDome, unit.Id, domePos, Quaternion.identity, destroyOnEnd: false,
                    onSpawn: fx => fx.SetUniformScale(10.0f));
                if (spawned) domeFrozen = false;
                // Freeze e01J Birth sequence at 0.94 s (before 1000 ms jump to 0-ms Stand)
                if (domeFx != null && domeFx.IsAlive && !domeFrozen && total >= DomeFreezeTime)
                {
                    domeFrozen = true;
                    domeFx.BindClock(unit.Id, 0f);
                }
            }
            else
            {
                if (domeFx != null)
                {
                    if (domeFx.IsAlive) domeFx.Destroy();
                    domeFx = null;
                }
                domeFrozen = false;
            }

            if (showOrigin)
            {
                Vector3 originPos = new Vector3(groundVictim.x, groundVictim.y, groundVictim.z);
                UnitViews.SyncLoopEffect(ref domeOriginFx, true, MdxDomeOrigin, unit.Id, originPos, Quaternion.identity, destroyOnEnd: false,
                    onSpawn: fx => fx.SetUniformScale(1.60f));
            }
            else if (domeOriginFx != null)
            {
                if (domeOriginFx.IsAlive) domeOriginFx.Destroy();
                domeOriginFx = null;
            }
        }

        // WC3 yaw (0°=+X, 90°=+Z) -> Unity yaw (90° - wc3YawDeg);
        // dummy2.mdx KGRT rotates around WC3 -Y (pitches +X UP toward +Z) -> Unity local X is -wc3PitchDeg.
        static Quaternion Wc3E01FRotation(float wc3YawDeg, float wc3PitchDeg) =>
            Quaternion.Euler(0f, 90f - wc3YawDeg, 0f) * Quaternion.Euler(-wc3PitchDeg, 0f, 0f);

        void SyncComboMusic(UnitViews.Entry e, Unit unit, bool isParticipant)
        {
            if (e == null || e.Transform == null) return;
            bool shouldPlay = GameSettings.Current.MusicEnabled && isParticipant && unit != null && unit.IsAlive;
            if (!shouldPlay)
            {
                if (e.ComboMusic != null && e.ComboMusic.isPlaying) e.ComboMusic.Stop();
                comboMusicStarted = false;
                return;
            }
            if (e.ComboMusic == null)
                e.ComboMusic = UnitViews.AddAudioSource(e.Transform.gameObject, spatial: false, priority: 32);
            e.ComboMusic.volume = GameSettings.Current.MusicVolume * 0.65f;
            if (!comboMusicStarted)
            {
                comboMusicStarted = true;
                var bgm = UnitViews.LoadClip(SfxComboBgm);
                if (bgm != null)
                {
                    e.ComboMusic.clip = bgm;
                    e.ComboMusic.loop = false;
                    e.ComboMusic.time = 0f;
                    e.ComboMusic.Play();
                    if (isPaused) e.ComboMusic.Pause();
                }
            }
        }

        void SpawnUntintedGhost(UnitViews owner, Vector3 pos, Quaternion rot, string clip, float clipTime, float unitTimeScale, float fadeDuration, float animRate = 0f, float freezeDuration = 0f, float startAlpha = GhostStartAlpha)
        {
            GameObject prefab = owner.ResolveTohnoShikiModel(1);
            if (prefab == null) return;
            owner.SpawnIkkiAfterimage(prefab, pos, rot, clip, clipTime,
                ownerEntryIndex: lastCasterEntryIndex, timeScale: unitTimeScale, animRate: animRate, freezeDuration: freezeDuration,
                startAlpha: startAlpha, fadeDelay: 0f, fadeDuration: fadeDuration,
                tint: Color.white, glow: Color.clear, hideWithOwner: false);
        }

        void SpawnScatteredZhanji(
            UnitViews owner, Unit unit, string mdxPath, Vector3 groundVictim,
            float baseHeightWc3, float minDistWc3, float maxDistWc3,
            float minHWc3, float maxHWc3, float minPitchDeg, float maxPitchDeg,
            float minScale, float maxScale)
        {
            float dist = Mathf.Lerp(minDistWc3, maxDistWc3, NextRand01()) * Wc3ToMeters;
            float scatterYaw = NextRand01() * 360f;
            float scatterRad = scatterYaw * Mathf.Deg2Rad;
            float hWc3 = baseHeightWc3 + Mathf.Lerp(minHWc3, maxHWc3, NextRand01());
            Vector3 pos = new Vector3(
                groundVictim.x + Mathf.Cos(scatterRad) * dist,
                groundVictim.y + hWc3 * Wc3ToMeters,
                groundVictim.z + Mathf.Sin(scatterRad) * dist);
            // Independent random facing yaw (WC3 GetRandomDirectionDeg() separate from XY scatter angle 0x56E476AA)
            float slashYaw = NextRand01() * 360f;
            float pitch = Mathf.Lerp(minPitchDeg, maxPitchDeg, NextRand01());
            float slashDur = mdxPath == MdxSlashBlue2 ? 0.70f : 0.95f;
            var fx = owner.SpawnTimed(mdxPath, unit, -1, null, slashDur, pos, Wc3E01FRotation(slashYaw, pitch), destroyImmediate: false);
            if (fx != null)
            {
                fx.SetUniformScale(Mathf.Lerp(minScale, maxScale, NextRand01()));
                fx.SetTint(SlashMagenta);
            }
        }

        void SpawnE05ISlash(UnitViews owner, Unit unit, Vector3 clonePos, Vector3 groundVictim, float fwdOffsetWc3, float hWc3, int seq, float scale)
        {
            Vector3 dir = groundVictim - clonePos;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;
            else dir.Normalize();

            Vector3 pos = clonePos + dir * (fwdOffsetWc3 * Wc3ToMeters);
            pos.y = groundVictim.y + hWc3 * Wc3ToMeters;
            var fx = owner.SpawnTimed(MdxPurpleSlash, unit, -1, null, 0.30f, pos, Quaternion.LookRotation(dir, Vector3.up), destroyImmediate: false);
            if (fx != null)
            {
                fx.SetSequence(Mathf.Clamp(seq, 0, 2));
                fx.SetUniformScale(scale);
            }
        }

        static void SpawnCrossAtClone(UnitViews owner, Unit unit, CloneActor clone, Vector3 groundVictim)
        {
            if (clone == null) return;
            float yaw = clone.LeapDirRad * Mathf.Rad2Deg;
            Vector3 pos = new Vector3(clone.WorldPos.x, groundVictim.y + clone.FlyHeightWc3 * Wc3ToMeters, clone.WorldPos.z);
            Quaternion rot = Wc3E01FRotation(yaw, 193f);
            var fx = owner.SpawnTimed(MdxCrossSlash, unit, -1, null, 0.42f, pos, rot, destroyImmediate: false);
            fx?.SetUniformScale(2.0f);
        }

        static void SpawnAct1BloodBurst(UnitViews owner, Unit unit, Vector3 groundVictim, Quaternion fwdRot)
        {
            float yaw = fwdRot.eulerAngles.y;
            owner.SpawnTimed(MdxStarFlash, unit, -1, null, 0.60f, groundVictim + Vector3.up * 0.90f, fwdRot, destroyImmediate: false)?.SetUniformScale(1.0f);
            owner.SpawnTimed(MdxExplosionRing, unit, -1, null, 4.90f, groundVictim + Vector3.up * (100f * Wc3ToMeters), fwdRot, destroyImmediate: false)?.SetUniformScale(3.5f);
            owner.SpawnTimed(MdxBloodSpray, unit, -1, null, 3.60f, groundVictim + Vector3.up * (180f * Wc3ToMeters), fwdRot, destroyImmediate: false)?.SetUniformScale(2.0f);
            owner.SpawnTimed(MdxBloodBurst27, unit, -1, null, 2.20f, groundVictim, fwdRot, destroyImmediate: false)?.SetUniformScale(2.0f);
            owner.SpawnTimed(MdxBloodSpecial2, unit, -1, null, 6.00f, groundVictim, fwdRot, destroyImmediate: false)?.SetUniformScale(1.15f);
            // WC3 CCW +180/+90/+45 -> Unity CW Euler yaw - 180 / - 90 / - 45
            owner.SpawnTimed(MdxBloodBoom, unit, -1, null, 5.50f, groundVictim, Quaternion.Euler(0f, yaw - 180f, 0f), destroyImmediate: false)?.SetUniformScale(3.0f);
            owner.SpawnTimed(MdxBloodBoom, unit, -1, null, 5.50f, groundVictim, Quaternion.Euler(0f, yaw - 90f, 0f), destroyImmediate: false)?.SetUniformScale(3.0f);
            owner.SpawnTimed(MdxBloodBoom, unit, -1, null, 5.50f, groundVictim, Quaternion.Euler(0f, yaw - 45f, 0f), destroyImmediate: false)?.SetUniformScale(3.0f);
        }

        static void SpawnAct2BloodBurst(UnitViews owner, Unit unit, Vector3 victimCenter, Quaternion fwdRot)
        {
            float yaw = fwdRot.eulerAngles.y;
            owner.SpawnTimed(MdxStarFlash, unit, -1, null, 0.60f, victimCenter + Vector3.up * 0.90f, fwdRot, destroyImmediate: false)?.SetUniformScale(1.0f);
            owner.SpawnTimed(MdxExplosionRing, unit, -1, null, 4.90f, victimCenter + Vector3.up * (100f * Wc3ToMeters), fwdRot, destroyImmediate: false)?.SetUniformScale(3.5f);
            owner.SpawnTimed(MdxBloodSpray, unit, -1, null, 3.60f, victimCenter + Vector3.up * (180f * Wc3ToMeters), fwdRot, destroyImmediate: false)?.SetUniformScale(2.0f);
            owner.SpawnTimed(MdxBloodSpecial2, unit, -1, null, 6.00f, victimCenter, fwdRot, destroyImmediate: false)?.SetUniformScale(1.5f);
            owner.SpawnTimed(MdxBloodBoom, unit, -1, null, 5.50f, victimCenter, Quaternion.Euler(0f, yaw - 180f, 0f), destroyImmediate: false)?.SetUniformScale(3.0f);
            owner.SpawnTimed(MdxBloodBoom, unit, -1, null, 5.50f, victimCenter, Quaternion.Euler(0f, yaw - 90f, 0f), destroyImmediate: false)?.SetUniformScale(3.0f);
            owner.SpawnTimed(MdxBloodBoom, unit, -1, null, 5.50f, victimCenter, Quaternion.Euler(0f, yaw - 45f, 0f), destroyImmediate: false)?.SetUniformScale(3.0f);
        }

        void TriggerCyclicMaskFlash()
        {
            ownsScreenFlash = true;
            // Exact jo_fbt GetRandomInt(1, 4) CinematicFilterGenericBJ (war3map.j:139728-139755, 140778-140806):
            // 1: DreamFilter_Mask black (90% -> 0%, 0.10s)
            // 2: White_mask red (90% -> 0%, 0.10s)
            // 3: DiagonalSlash_mask red (90% -> 0%, 0.10s)
            // 4: HazeAndFogFilter_Mask red (90% -> 0%, 0.10s)
            float pick = NextRand01();
            if (pick < 0.25f)
                GameHud.TriggerScreenFlash(FlashBlack90, FlashBlackClear, 0.10f, MaskDreamFilter);
            else if (pick < 0.50f)
                GameHud.TriggerScreenFlash(FlashRed90, FlashBlackClear, 0.10f);
            else if (pick < 0.75f)
                GameHud.TriggerScreenFlash(FlashRed90, FlashBlackClear, 0.10f, MaskDiagonalSlash);
            else
                GameHud.TriggerScreenFlash(FlashRed90, FlashBlackClear, 0.10f, MaskHazeFog);
        }

        void CleanupEffectsAndActors(bool destroyImmediate)
        {
            if (domeFx != null)
            {
                if (domeFx.IsAlive) { if (destroyImmediate) domeFx.Destroy(); else domeFx.Stop(); }
                domeFx = null;
            }
            if (domeOriginFx != null)
            {
                if (domeOriginFx.IsAlive) { if (destroyImmediate) domeOriginFx.Destroy(); else domeOriginFx.Stop(); }
                domeOriginFx = null;
            }
            for (int i = 0; i < soloClones.Count; i++)
                soloClones[i]?.DestroyActor();
            soloClones.Clear();
            fadingClones.Clear();
            orbitCloneA = null;
            orbitCloneB = null;
        }

        static void PlayCasterClip(UnitViews.Entry e, Unit unit, string clip, float rate, float startTime, float fade)
        {
            if (e?.Animation == null || e.Animation[clip] == null) return;
            var st = e.Animation[clip];
            st.wrapMode = WrapMode.ClampForever;
            if (fade > 0.001f)
            {
                UnitViews.PlayFromStart(e, clip, rate * unit.TimeScale, unit.TimeScale, fade);
                if (startTime > 0f && st.length > startTime)
                    st.time = startTime;
            }
            else
            {
                e.Animation.Play(clip, PlayMode.StopAll);
                st.time = Mathf.Clamp(startTime, 0f, Mathf.Max(0f, st.length - 0.01f));
                st.speed = rate * unit.TimeScale;
                if (e.Bodygroups != null) e.Bodygroups.ApplyAt(st.clip, st.time);
                e.Animation.Sample();
                e.Clip = clip;
            }
            e.ActionBaseRate = rate;
            e.ActionRemaining = float.PositiveInfinity;
            e.PlayOutRate = -1f;
        }

        static void EnsureCasterClip(UnitViews.Entry e, Unit unit, string clip, float rate)
        {
            if (e?.Animation == null || e.Animation[clip] == null) return;
            if (e.Clip != clip || !e.Animation.IsPlaying(clip))
                PlayCasterClip(e, unit, clip, rate, 0f, 0f);
            else if (e.Animation[clip] is AnimationState st)
            {
                st.speed = rate * unit.TimeScale;
                e.ActionBaseRate = rate;
            }
        }

        static Vector3 ResolveVictimWorldCenter(UnitViews owner, Simulation world, NanayaCombo combo)
        {
            Vector3 basePos = WorldScale.ToWorld(combo.VictimPos);
            if (world != null)
            {
                var victim = world.GetUnit(combo.VictimId);
                if (victim != null)
                {
                    if (owner.TryGetDrawnSimPosition(victim.Id, out var simPos))
                        basePos = WorldScale.ToWorld(simPos);
                    basePos.y += world.UnitHeight(victim) * WorldScale.MetersPerUnit;
                }
            }
            return basePos;
        }

        static Vector3 ResolveFacing(NanayaCombo combo)
        {
            var f = combo.FacingDir;
            var v = new Vector3(f.X, 0f, f.Y);
            return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward;
        }

        static void Play2DOrPositional(UnitViews owner, Unit unit, string clipPath, Vector3 pos, bool isParticipant, float vol)
        {
            owner.PlayPositionalSound(clipPath, pos, unit.TimeScale, unit.Id,
                volumeScale: vol, spatial: !isParticipant, bypassEnvironmentMuffle: isParticipant);
        }

        static bool IsSimPointVisible(System.Numerics.Vector2 simPos) =>
            !FogOfWarView.TrySampleSimPointVisible(simPos, out bool visible) || visible;

        float NextRand01()
        {
            rngSeed ^= rngSeed << 13;
            rngSeed ^= rngSeed >> 17;
            rngSeed ^= rngSeed << 5;
            return (rngSeed & 0xFFFFu) / 65535f;
        }
    }
}
