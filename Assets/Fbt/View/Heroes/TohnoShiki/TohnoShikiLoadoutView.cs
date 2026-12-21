using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Presentation hook for Tohno Shiki across both stances (Tohno &amp; Nanaya), strictly faithful
    /// to <c>H:\jo_fbt\war3map.j</c> (<c>YY_Q/W/D/T/F</c> and <c>QY_Q/W/D</c>) VFX, SFX, and
    /// <c>Toono shiki2.mdx</c> / <c>qiye1.mdx</c> animation sequences with calibrated scales/offsets.
    /// </summary>
    internal sealed class TohnoShikiLoadoutView : UnitViews.IUnitLoadoutView
    {
        // Authentic jo_fbt WC3 MDX paths ONLY (verified in war3map.j & UnitUI.slk — zero invented VFX)
        const string MdxSlashArc = "war3mapimported/e_basicstrike_blue.mdx"; // UnitUI.slk e01H (YY_Q_Duang & QY_D_Duang)
        const string MdxSlashArcRed = AbilityVisual.TohnoSajuSlashRedMdx;    // jo_fbt E048 Satsujinki red crescent slash
        const string MdxTohnoFlurry = "war3mapimported/shikindg.mdx";        // YY_W
        const string MdxNanayaFlurry = "war3mapimported/shikindg2.mdx";      // QY_D Wave 2
        const string MdxCoarseBlue = "war3mapimported/coarse slash blue.mdx";// YY_D & YY_T
        const string MdxIceSpiral = "war3mapimported/ice2.mdx";              // YY_D & YY_T
        const string MdxKickBurst = "war3mapimported/k3.mdx";                // YY_Q dash launch
        const string MdxAirQi = "war3mapimported/qi1.mdx";                   // YY_Q & QY_W throw
        const string MdxAirRing = "war3mapimported/white-qiquan.mdx";        // QY_Q / QY_W / QY_D dash launch
        const string MdxSonicCone = "war3mapimported/chongfeng2.mdx";        // QY_Q & QY_W PassDash
        const string MdxDashCone = "war3mapimported/cf2.mdx";                // QY_W PassDash & QY_D dash
        const string MdxBurst = "war3mapimported/bbb.mdx";                   // YY_T / YY_F / QY_W land
        const string MdxCastCircle = "war3mapimported/sprint_cast_base.mdx"; // YY_F windup
        const string MdxDimensionSlash = "war3mapimported/slash_sb3.mdx";    // YY_F 17-Split
        const string MdxHitSpark = "war3mapimported/qqqqq.mdx";              // YY_Q/W/D/T/F & QY_D hit sparks
        const string MdxCutViolet = "war3mapimported/re211.mdx";             // QY_Q hit ONLY (L125968)
        const string MdxGroundStomp = "war3mapimported/fuzzystomp.mdx";      // YY_T ground impact
        const string MdxLaunchDirt = "war3mapimported/nitu.mdx";             // YY_D launch
        const string MdxPaBlood1 = "war3mapimported/phantomassassin_c1.mdx"; // QY_Q hit (L125934)
        const string MdxPaBlood2 = "war3mapimported/phantomassassin_c3a.mdx";// QY_Q hit (L125945)
        const string MdxPassHitFlash = "war3mapimported/hero_skeletonking_n2s_e_sta12r.mdx"; // QY_W2_Duang4 (L127579)
        const string MdxShikiKnife = "war3mapimported/shiki knive.mdx";      // QY_W & QY_R knife projectile
        const string MdxKnifeBurstK4 = "war3mapimported/k4.mdx";             // QY_R throw ground air burst (L128956)
        const string MdxStampedeDeath = "abilities/spells/other/stampede/stampedemissiledeath.mdx"; // QY_R knife hit blood burst (L129727)
        const string MdxZhanjiBlue = "war3mapimported/zhanji-blue-shu.mdx";  // QY_R 30-stack finisher diagonal slash (L129344)
        const string MdxKuriyama = "war3mapimported/kuriyamaq.mdx";          // QY_R 30-stack finisher blood burst (L129350)
        const string MdxNanayaAura = "war3mapimported/wos_1baise_4p1.mdx";   // Rising purple stance aura in Nanaya form
        const string MdxDeathLineCut = "war3mapimported/re1.mdx";            // YY_G projectile Death-Line slice (L53387)
        const string MdxDeathLineCutRed = AbilityVisual.TohnoSajuDeathLineRedMdx; // jo_fbt E048 Satsujinki crimson Death-Line cut

        const float SajuCrimsonHueShift = 0.41f; // Rotates WC3 sapphire-blue Tohno VFX to authentic E048 crimson red

        // Authentic jo_fbt Audio (Assets/Art/Audio/Resources/Audio/TohnoShiki/)
        const string SfxQCast = "TohnoShiki/YY-Q";
        const string SfxSlashCut = "TohnoShiki/214-KJ";
        const string SfxFlurryCast = "TohnoShiki/YY-W";
        const string SfxFlurryHit = "TohnoShiki/YY-W2";
        const string SfxELaunchVoice = "TohnoShiki/YY-D";
        const string SfxLaunchStrike = "TohnoShiki/YY-D1";
        const string SfxESlamVoice = "TohnoShiki/YY-T";
        const string SfxHeavySlam = "TohnoShiki/Hit-D2";
        const string SfxFlash = "TohnoShiki/YY-EXG";
        const string SfxRCutTick = "TohnoShiki/YY-F1";
        const string SfxRWindup = "TohnoShiki/YY-F2";
        const string SfxRWindupVoice = "TohnoShiki/YY-FYY";
        const string SfxRFinish = "TohnoShiki/YY-F3";
        const string SfxRHitFlash = "TohnoShiki/YY-F4";
        const string SfxRHitVoice = "TohnoShiki/YY-FYY2";
        const string SfxDash = "TohnoShiki/LTL-SC";
        const string SfxNanayaQVoice1 = "TohnoShiki/QY_YX_Q1";
        const string SfxNanayaQVoice2 = "TohnoShiki/QY_YX_Q3";
        const string SfxNanayaQVoice3 = "TohnoShiki/QY_YX_Q4";
        const string SfxKnifeThrow = "TohnoShiki/4D-Q";
        const string SfxNanayaWBackVoice1 = "TohnoShiki/QY_YX_W";
        const string SfxNanayaWBackVoice2 = "TohnoShiki/QY_YX_GW";
        const string SfxNanayaWPassVoice = "TohnoShiki/QY_YX_W2";
        const string SfxNanayaRImpact = "TohnoShiki/ZQ";
        const string SfxNanayaRHoldVoice = "TohnoShiki/QY_YX_R41";
        const string SfxNanayaRFinishVoice = "TohnoShiki/QY_YX_R42";
        const string SfxDeathLineSlice = "TohnoShiki/YY-GQG";

        // Subtle WC3 afterimage tones (no permanent body aura)
        static readonly Color TohnoGhostTint = new Color(0.92f, 0.96f, 1.00f, 1f);
        static readonly Color TohnoGhostGlow = new Color(0.14f, 0.24f, 0.42f, 1f);
        static readonly Color SajuGhostTint = new Color(1.00f, 0.88f, 0.90f, 1f);
        static readonly Color SajuGhostGlow = new Color(0.42f, 0.08f, 0.14f, 1f);
        static readonly Color NanayaGhostTint = new Color(0.90f, 0.92f, 0.98f, 1f);
        static readonly Color NanayaGhostGlow = new Color(0.16f, 0.20f, 0.34f, 1f);
        static readonly Color NanayaAuraTint = new Color(0.76f, 0.32f, 1.00f, 0.85f);
        static readonly Color NanayaSlashTint = new Color(1.00f, 0.15f, 1.00f, 1.00f);

        enum ModelForm : byte
        {
            BaseTohno = 0,
            Satsujinki = 1,
            PureNanaya = 2,
        }

        static ModelForm DetectModelForm(Animation anim)
        {
            if (anim == null) return ModelForm.BaseTohno;
            if (anim["spell_zhaiyanzhao"] != null) return ModelForm.Satsujinki;
            if (anim["morph"] != null) return ModelForm.BaseTohno;
            return ModelForm.PureNanaya;
        }

        const float KnifeHeightMeters = 0.88f; // Exact jo_fbt QY_R (L128966): +135 WC3 u * 0.65 * 0.01 = 0.8775 m
        // Measured slash_sb3.mdx visible beam midpoint along local +Y at scale=1.0 (1.40..3.30 m @ 2.75 -> 0.855 m/scale).
        const float DimensionSlashPivotY = 0.855f;
        // coarse slash blue.mdx PIVT[0] = (-445, 0, 27.3) in WC3 units (Wc3UnitScale 0.65 * MetersPerUnit 0.01 = 0.0065 m/u):
        // shifting forward along beam +Z puts the -445 beam tail cleanly at Shiki's blade instead of poking 2 m out his back.
        const float CoarseBluePivotForwardMeters = 2.89f;
        const float CoarseBlueCenterUpMeters = 0.177f;

        struct KnifeVisual
        {
            public Transform Anchor;
            public VfxPlayer.Effect KnifeFx;
            public Vector3 LastPos;
            public Vector3 OriginWorld;
            public float StartExtraHeight;
            public bool IsNanayaW;
            public float TotalDistanceMeters;
        }

        readonly Dictionary<int, KnifeVisual> activeKnives = new Dictionary<int, KnifeVisual>(2);
        readonly List<int> staleKnives = new List<int>(2);

        VfxPlayer.Effect tohnoWFlurryFx;
        VfxPlayer.Effect tohnoWFlurryFx2;
        VfxPlayer.Effect nanayaEFlurryFx;
        VfxPlayer.Effect nanayaEFlurryFx2;
        VfxPlayer.Effect nanayaAuraFx;

        readonly NanayaG4ComboView nanayaG4 = new NanayaG4ComboView();
        readonly TrueTohnoGComboView trueTohnoG = new TrueTohnoGComboView();
        readonly PureNanayaGComboView pureNanayaG = new PureNanayaGComboView();
        readonly TohnoShikiStage1View stage1View = new TohnoShikiStage1View();
        readonly NanayaFView nanayaFView = new NanayaFView();
        readonly NanayaPostWView postWView = new NanayaPostWView();
        readonly TohnoQteDirectorView qteDirector = new TohnoQteDirectorView();
        int lastEntryIndex = -1;

        bool afterimagesPrewarmed;
        int wSoundTick;
        int qVoiceToggle;
        int wVoiceToggle;
        int rSlashCounter;
        int rWindupGhostCount;
        float ghostTimer;
        bool wasDashActive;
        int lastDashAbilityIndex = -1;
        int nanayaRHoldTargetId = -1;
        bool wasNanayaQPassThrough;
        bool hasOwnUnit;
        System.Numerics.Vector2 lastOwnUnitPos;
        float mysticEyesBlend;
        float mysticEyesPhase;
        float mysticEyesPulse;
        float mysticEyesShockProgress;
        float mysticEyesShockSpeed = 1.65f;
        bool ownsMysticEyesPass;
        bool forceGlassesOffThisFrame;
        bool forceGlassesOnThisFrame;
        bool forceSajuBlindfoldOffThisFrame;
        Transform cachedGeosetsRoot;
        ModelForm cachedModelForm;
        Renderer geosetGlassesOn;
        Renderer geosetGlassesOff;
        Renderer geosetGlassesProp;
        Renderer geosetSajuBlindfold;

        public bool PreserveAcrossModelSwap => true;
        public bool HidesUnitMesh => nanayaG4.HidesCasterMesh || trueTohnoG.HidesCasterMesh || pureNanayaG.HidesCasterMesh || qteDirector.IsActive;
        public bool IsComboMusicActive => nanayaG4.IsComboMusicActive || qteDirector.IsMusicActive;
        public bool TryGetDissolveVisual(Unit unit, out float alpha, out Color tint) => nanayaG4.TryGetCasterAlpha(out alpha, out tint);

        public GameObject ResolveModelPrefab(UnitViews owner, Simulation world, Unit unit)
        {
            if (unit == null) return null;
            if (NanayaCombo.Of(unit)?.Active == true || unit.Casting is NanayaCombo)
                return owner.ResolveTohnoShikiModel(1);
            if (TohnoShikiD.IsPureNanaya(unit))
                return owner.ResolveTohnoShikiModel(1);
            if (TohnoShikiD.IsSatsujinki(unit))
                return owner.ResolveTohnoShikiModel(2);
            return null;
        }

        public void OnModelSwapped(UnitViews owner, UnitViews.Entry prev, UnitViews.Entry next)
        {
            cachedGeosetsRoot = null;
            cachedModelForm = ModelForm.BaseTohno;
            geosetGlassesOn = null;
            geosetGlassesOff = null;
            geosetGlassesProp = null;
            geosetSajuBlindfold = null;
            forceGlassesOffThisFrame = false;
            forceGlassesOnThisFrame = false;
            forceSajuBlindfoldOffThisFrame = false;
            afterimagesPrewarmed = false;
            nanayaG4.OnModelSwapped(owner, prev, next);
            trueTohnoG.OnModelSwapped(owner, prev, next);
            pureNanayaG.OnModelSwapped(owner, prev, next);
            nanayaFView.Reset(prev);
            postWView.Reset(destroyImmediate: true, prev);
            qteDirector.OnModelSwapped(owner, prev, next);
        }

        public void OnPauseChanged(UnitViews owner, UnitViews.Entry e, bool paused)
        {
            nanayaG4.OnPauseChanged(paused);
            trueTohnoG.OnPauseChanged(paused);
            pureNanayaG.OnPauseChanged(paused);
            qteDirector.OnPauseChanged(paused);
        }

        public void MarkSeen(Simulation drawnWorld, Unit unit, UnitViews.Entry e, bool resetActive)
        {
            if (resetActive)
            {
                wSoundTick = 0;
                rSlashCounter = 0;
                rWindupGhostCount = 0;
                ghostTimer = 0f;
                wasDashActive = false;
                lastDashAbilityIndex = -1;
                nanayaRHoldTargetId = -1;
                wasNanayaQPassThrough = false;
                hasOwnUnit = false;
                forceGlassesOffThisFrame = false;
                forceGlassesOnThisFrame = false;
                forceSajuBlindfoldOffThisFrame = false;
                ClearMysticEyesIfOwned();
                ClearKnives(spawnEndBurst: false, null, null);
                StopFlurryLoops(destroyImmediate: true);
                nanayaG4.Reset(destroyImmediate: true);
                trueTohnoG.Reset(destroyImmediate: true);
                pureNanayaG.Reset(destroyImmediate: true);
                stage1View.Reset(destroyImmediate: true);
                nanayaFView.Reset(e);
                postWView.Reset(destroyImmediate: true, e);
                qteDirector.Reset(destroyImmediate: true);
            }
        }

        public void Cleanup(UnitViews owner, UnitViews.Entry e, int entryIndex, bool dropTimed)
        {
            wSoundTick = 0;
            rSlashCounter = 0;
            rWindupGhostCount = 0;
            ghostTimer = 0f;
            wasDashActive = false;
            nanayaRHoldTargetId = -1;
            lastDashAbilityIndex = -1;
            wasNanayaQPassThrough = false;
            hasOwnUnit = false;
            forceGlassesOffThisFrame = false;
            forceGlassesOnThisFrame = false;
            forceSajuBlindfoldOffThisFrame = false;
            cachedGeosetsRoot = null;
            cachedModelForm = ModelForm.BaseTohno;
            geosetGlassesOn = null;
            geosetGlassesOff = null;
            geosetGlassesProp = null;
            geosetSajuBlindfold = null;
            ClearMysticEyesIfOwned();
            ClearKnives(spawnEndBurst: false, owner, null);
            StopFlurryLoops(destroyImmediate: true);
            nanayaG4.Reset(destroyImmediate: true);
            trueTohnoG.Reset(destroyImmediate: true);
            pureNanayaG.Reset(destroyImmediate: true);
            stage1View.Reset(destroyImmediate: true);
            nanayaFView.Reset(e);
            postWView.Reset(destroyImmediate: true, e);
            qteDirector.Reset(destroyImmediate: true);
        }

        public void OnLateUpdate(UnitViews owner, UnitViews.Entry e, int entryIndex)
        {
            nanayaG4.OnLateUpdate(owner, e, entryIndex);
            trueTohnoG.OnLateUpdate(owner, e, entryIndex);
            pureNanayaG.OnLateUpdate(owner, e, entryIndex);
            qteDirector.OnLateUpdate();
            nanayaFView.OnLateUpdate(e);
            postWView.OnLateUpdate(e);
            if (e == null || e.MeshHidden || e.Transform == null)
                return;
            EnsureGeosetRenderers(e.Transform, e.Animation);
            if (cachedModelForm == ModelForm.Satsujinki)
            {
                // tohno_saju.fbx: Geoset_5 is the blindfold wrapped around his eyes (Geoset_2 is his right-hand knife,
                // Geoset_4 is his head/face with glowing blue Mystic Eyes underneath, Geoset_9 is the unwrapped bandage prop).
                if (geosetSajuBlindfold != null)
                {
                    bool showBlindfold = !forceSajuBlindfoldOffThisFrame;
                    if (geosetSajuBlindfold.enabled != showBlindfold)
                        geosetSajuBlindfold.enabled = showBlindfold;
                }
                return;
            }
            if (cachedModelForm != ModelForm.BaseTohno || (!forceGlassesOffThisFrame && !forceGlassesOnThisFrame) || geosetGlassesOff == null)
                return;
            if (forceGlassesOffThisFrame)
            {
                if (geosetGlassesOn != null && geosetGlassesOn.enabled) geosetGlassesOn.enabled = false;
                if (geosetGlassesOff != null && !geosetGlassesOff.enabled) geosetGlassesOff.enabled = true;
                if (geosetGlassesProp != null && geosetGlassesProp.enabled) geosetGlassesProp.enabled = false;
            }
            else if (forceGlassesOnThisFrame)
            {
                if (geosetGlassesOn != null && !geosetGlassesOn.enabled) geosetGlassesOn.enabled = true;
                if (geosetGlassesOff != null && geosetGlassesOff.enabled) geosetGlassesOff.enabled = false;
                if (geosetGlassesProp != null && geosetGlassesProp.enabled) geosetGlassesProp.enabled = false;
            }
        }

        void EnsureGeosetRenderers(Transform root, Animation anim)
        {
            if (cachedGeosetsRoot == root) return;
            cachedGeosetsRoot = root;
            cachedModelForm = DetectModelForm(anim);
            geosetGlassesOn = null;
            geosetGlassesOff = null;
            geosetGlassesProp = null;
            geosetSajuBlindfold = null;
            if (root == null || cachedModelForm == ModelForm.PureNanaya) return;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                if (cachedModelForm == ModelForm.Satsujinki)
                {
                    if (r.name == "Geoset_5") geosetSajuBlindfold = r;
                }
                else
                {
                    if (r.name == "Geoset_2") geosetGlassesOn = r;
                    else if (r.name == "Geoset_4") geosetGlassesOff = r;
                    else if (r.name == "Geoset_5") geosetGlassesProp = r;
                }
            }
        }

        void ClearMysticEyesIfOwned()
        {
            mysticEyesBlend = 0f;
            mysticEyesPhase = 0f;
            mysticEyesPulse = 0f;
            mysticEyesShockProgress = 0f;
            if (ownsMysticEyesPass)
            {
                HoverOutlineRenderFeature.ClearMysticEyes();
                ownsMysticEyesPass = false;
            }
        }

        public void OnCastStart(UnitViews owner, UnitViews.Entry e, Unit unit, int abilityIndex, bool hidden)
        {
            if (hidden || unit == null || !unit.IsAlive || (uint)abilityIndex >= (uint)unit.Abilities.Count)
                return;

            var ab = unit.Abilities[abilityIndex];
            var form = DetectModelForm(e.Animation);
            if (ab is TohnoShikiQ qAb)
            {
                // Exact jo_fbt YY_Q (L53533/L53541): attack on BaseTohno, attack_1 on E011/Satsujinki + immediate YY-Q.mp3.
                if (form == ModelForm.Satsujinki)
                    PlayClipAt(e, unit, "attack_1", 0f, 2.10f, qAb.CastTimeFor(unit) + 0.04f, -1f, 0.06f);
                else
                    PlayClipAt(e, unit, "attack", 0f, 2.00f, qAb.CastTimeFor(unit) + 0.04f, -1f, 0.08f, fallbackClip: "attack_1");
                UnitViews.PlaySound(e, SfxQCast, 0.88f);
            }
            else if (ab is TohnoShikiE eAb)
            {
                // Satsujinki uses [13] spell_slam_four (0.67 s): slow coiled crouch during cast/windup -> explosive +45 deg
                // sky-high rising kick on CueLaunch (exact silhouette twin of BaseTohno's spell_channel_one launcher).
                if (form == ModelForm.Satsujinki)
                    PlayClipAt(e, unit, "spell_slam_four", 0.00f, 0.26f, eAb.CastTimeFor(unit) + eAb.LaunchWindupDuration + 0.08f, -1f, 0.06f);
                else
                    PlayClipAt(e, unit, "spell_channel_one", 0.35f, 1.60f, eAb.CastTimeFor(unit) + eAb.LaunchWindupDuration + 0.08f, -1f, 0.08f);
            }
            else if (ab is NanayaQ)
            {
                // Exact jo_fbt QY_Q (L125753-L125782): Nanaya voice cue on cast windup (QY_YX_Q1 / Q3 / Q4).
                int pick = qVoiceToggle++ % 3;
                string voice = pick == 0 ? SfxNanayaQVoice1 : (pick == 1 ? SfxNanayaQVoice2 : SfxNanayaQVoice3);
                UnitViews.PlaySound(e, voice, 0.88f);
            }
            else if (ab is NanayaR nrAb)
            {
                float hold = nrAb.CastTimeFor(unit) + 0.08f;
                if (form == ModelForm.Satsujinki)
                    PlayClipAt(e, unit, "spell_slam_one", 0f, 1.05f, hold, -1f, 0.06f, fallbackClip: "attack_1");
                else if (form == ModelForm.PureNanaya)
                    PlayClipAt(e, unit, "spell_slam_three", 0f, 1.65f, hold, -1f, 0.06f, fallbackClip: "attack_1");
                else
                    PlayClipAt(e, unit, "spell_slam", 0f, 1.55f, hold, -1f, 0.08f, fallbackClip: "attack_1");
            }
            else if (ab is TohnoShikiCombo comboAb)
            {
                if (form == ModelForm.Satsujinki)
                    PlayClipAt(e, unit, "spell_zhaiyanzhao", 0.00f, 2.60f, comboAb.CastTimeFor(unit) + 0.08f, -1f, 0.06f);
                else
                    PlayClipAt(e, unit, "morph", 0f, 2.50f, comboAb.CastTimeFor(unit) + 0.08f, -1f, 0.08f);
                UnitViews.PlaySound(e, SfxRWindup, 0.85f);
            }
        }

        public void OnCastExecute(UnitViews owner, UnitViews.Entry e, Unit unit, int abilityIndex, bool hidden)
        {
            if (unit == null || !unit.IsAlive || (uint)abilityIndex >= (uint)unit.Abilities.Count)
                return;

            var ab = unit.Abilities[abilityIndex];
            var form = DetectModelForm(e.Animation);
            var fwd = FacingRot(unit);
            var pos = e.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);

            // YY_D (L56951, L56957): play YY-D.mp3 right as LaunchWindup engages (never on an interrupted 0.10 s cast).
            if (ab is TohnoShikiE teExec && teExec.Phase == TohnoEPhase.LaunchWindup && !hidden)
            {
                if (form == ModelForm.Satsujinki)
                    ContinueOrPlayClip(e, unit, "spell_slam_four", 0.03f, 0.24f, teExec.LaunchWindupDuration + 0.08f, -1f, 0.06f);
                else
                    ContinueOrPlayClip(e, unit, "spell_channel_one", 0.52f, 1.65f, teExec.LaunchWindupDuration + 0.08f, -1f, 0.06f);
                UnitViews.PlaySound(e, SfxELaunchVoice, 0.88f);
                return;
            }

            // YY_Q (L53440..L53465): freeze attack / attack_1 cleanly in lunge + ground k3.mdx & coaxial vertical qi1.mdx behind launch.
            if (ab is TohnoShikiQ && unit.Dash != null)
            {
                if (!hidden)
                {
                    if (form == ModelForm.Satsujinki)
                        EnsureFrozenPose(e, unit, "attack_1", 0.34f);
                    else
                        EnsureFrozenPose(e, unit, "attack", 0.32f);
                    e.ActionRemaining = 0f;
                    e.PlayOutRate = -1f;
                    var back = pos - fwd * Vector3.forward * 1.15f;
                    var k3 = owner.SpawnTimed(MdxKickBurst, unit, -1, null, 0.30f, back + Vector3.up * 0.06f, fwd, destroyImmediate: true);
                    if (k3 != null) k3.Scale = 1.60f;
                    var qi = owner.SpawnTimed(MdxAirQi, unit, -1, null, 0.30f, back + Vector3.up * 0.55f, fwd * Quaternion.Euler(-90f, 0f, 0f), destroyImmediate: true);
                    if (qi != null) qi.Scale = 0.55f;
                }
                return;
            }

            // YY_W (L54125, L54131): [6] spell_two rapid knife flurry + authentic YY-W.mp3 cast sound.
            if (ab is TohnoShikiW && !hidden)
            {
                wSoundTick = 0;
                float wRate = form == ModelForm.Satsujinki ? 1.35f : 1.00f;
                ContinueOrPlayClip(e, unit, "spell_two", 0f, wRate, float.PositiveInfinity, -1f, 0.10f);
                UnitViews.PlaySound(e, SfxFlurryCast, 0.90f);
                return;
            }

            // QY_Q (L125634..L125670): [8] spell_four frozen cleanly in dash lunge + white-qiquan + chongfeng2 + LTL-SC.
            if (ab is NanayaQ && unit.Dash != null)
            {
                if (!hidden)
                {
                    EnsureFrozenPose(e, unit, "spell_four", 0.36f);
                    e.ActionRemaining = 0f;
                    e.PlayOutRate = -1f;
                    UnitViews.PlaySound(e, SfxDash, 0.78f);
                    SpawnNanayaDashLaunch(owner, unit, pos, fwd, withSonicCone: true, withDashCone: false, scale: 1.15f);
                }
                return;
            }

            // QY_D (L127907..L128017): [7] spell_three frozen at 0.34s (0.18 * 1.90) dash crouch + white-qiquan + CF2 (no Ghost_Pak in jo_fbt).
            if (ab is NanayaE && unit.Dash != null)
            {
                if (!hidden)
                {
                    EnsureFrozenPose(e, unit, "spell_three", 0.34f);
                    UnitViews.PlaySound(e, SfxDash, 0.78f);
                    SpawnNanayaDashLaunch(owner, unit, pos, fwd, withSonicCone: false, withDashCone: true, scale: 0.90f);
                }
            }
        }

        public bool StepHeroView(
            UnitViews owner,
            UnitViews.Entry e,
            int entryIndex,
            Simulation drawnWorld,
            Unit unit,
            bool hidden,
            bool ownHeroUnit,
            Unit ownUnit,
            float unitSpeed)
        {
            if (unit == null)
                return false;

            lastEntryIndex = entryIndex;
            hasOwnUnit = ownUnit != null && ownUnit.IsAlive;
            if (hasOwnUnit)
                lastOwnUnitPos = ownUnit.Position;

            if (!afterimagesPrewarmed && e.ModelPrefab != null)
            {
                afterimagesPrewarmed = true;
                owner.PrewarmAfterimageSlots(e.ModelPrefab, 12);
            }

            UpdateNanayaKnives(owner, drawnWorld, unit, e);

            if (!unit.IsAlive)
            {
                wasDashActive = false;
                lastDashAbilityIndex = -1;
                nanayaRHoldTargetId = -1;
                wasNanayaQPassThrough = false;
                forceGlassesOffThisFrame = false;
                forceGlassesOnThisFrame = false;
                if (ownHeroUnit) ClearMysticEyesIfOwned();
                StopFlurryLoops(destroyImmediate: false);
                nanayaG4.Reset(destroyImmediate: false);
                trueTohnoG.Reset(destroyImmediate: false);
                pureNanayaG.Reset(destroyImmediate: false);
                stage1View.Reset(destroyImmediate: false);
                nanayaFView.Reset(e);
                postWView.Reset(destroyImmediate: false, e);
                qteDirector.Reset(destroyImmediate: false);
                return false;
            }

            if (qteDirector.Step(owner, e, entryIndex, drawnWorld, unit, ownHeroUnit))
            {
                forceGlassesOffThisFrame = false;
                forceGlassesOnThisFrame = false;
                forceSajuBlindfoldOffThisFrame = false;
                if (ownHeroUnit) ClearMysticEyesIfOwned();
                StopFlurryLoops(destroyImmediate: false);
                return true;
            }

            if (nanayaG4.Step(owner, e, entryIndex, drawnWorld, unit, hidden, ownHeroUnit)
                || trueTohnoG.Step(owner, e, entryIndex, drawnWorld, unit, hidden, ownHeroUnit)
                || pureNanayaG.Step(owner, e, entryIndex, drawnWorld, unit, hidden, ownHeroUnit))
            {
                forceGlassesOffThisFrame = false;
                forceGlassesOnThisFrame = false;
                if (ownHeroUnit) ClearMysticEyesIfOwned();
                StopFlurryLoops(destroyImmediate: true);
                return true;
            }

            var mysticMod = TohnoMysticEyesModifier.Of(unit);
            bool mysticActive = mysticMod != null && mysticMod.Active;
            bool castingGlassesOff = unit.Casting is TohnoShikiCombo;
            var nrForGlasses = NanayaR.Of(unit);
            bool inNanayaRThrow = unit.Casting is NanayaR || (nrForGlasses != null && nrForGlasses.Phase == NanayaRPhase.KnifeFlight);
            forceGlassesOffThisFrame = mysticActive && !castingGlassesOff;
            forceGlassesOnThisFrame = !mysticActive && !castingGlassesOff && (inNanayaRThrow || e.Clip == "spell_slam");
            forceSajuBlindfoldOffThisFrame = mysticActive || (castingGlassesOff && unit.CastRemaining <= 0.12f);

            if (ownHeroUnit)
            {
                float targetBlend = mysticActive
                    ? 1f
                    : (castingGlassesOff && unit.CastRemaining <= 0.30f ? 0.45f : 0f);
                float rate = targetBlend > mysticEyesBlend ? 2.6f : 3.2f;
                float udt = Time.unscaledDeltaTime;
                mysticEyesBlend = Mathf.MoveTowards(mysticEyesBlend, targetBlend, udt * rate);
                if (mysticEyesPulse > 0f)
                    mysticEyesPulse = Mathf.Max(0f, mysticEyesPulse - udt * 1.85f);
                if (mysticEyesShockProgress > 0f)
                {
                    mysticEyesShockProgress += udt * mysticEyesShockSpeed;
                    if (mysticEyesShockProgress >= 1f)
                        mysticEyesShockProgress = 0f;
                }
                if (mysticEyesBlend > 0.001f)
                {
                    mysticEyesPhase += udt;
                    float strain = mysticMod != null ? mysticMod.VisionStrain01 : 0f;
                    float visMeters = (mysticMod != null ? mysticMod.CurrentVisionRadius : Simulation.HeroVisionRange) * WorldScale.MetersPerUnit;
                    var focusPos = e.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
                    HoverOutlineRenderFeature.SetMysticEyes(
                        mysticEyesBlend,
                        strain,
                        mysticEyesPhase,
                        focusPos,
                        visMeters,
                        mysticEyesPulse,
                        mysticEyesShockProgress);
                    ownsMysticEyesPass = true;
                }
                else if (ownsMysticEyesPass)
                {
                    HoverOutlineRenderFeature.ClearMysticEyes();
                    ownsMysticEyesPass = false;
                }
            }
            else if (ownsMysticEyesPass)
            {
                ClearMysticEyesIfOwned();
            }

            float dt = Time.deltaTime * unit.TimeScale;
            if (ghostTimer > 0f) ghostTimer = Mathf.Max(0f, ghostTimer - dt);

            bool acting = false;

            bool dashNow = unit.Dash != null;
            int dashIdx = dashNow ? unit.Dash.AbilityIndex : -1;
            if (wasDashActive && !dashNow && lastDashAbilityIndex >= 0 && lastDashAbilityIndex < unit.Abilities.Count)
            {
                var endedAb = unit.Abilities[lastDashAbilityIndex];
                if (endedAb is NanayaQ && wasNanayaQPassThrough && !hidden && !unit.IsStunned)
                {
                    // Exact jo_fbt QY_Q_Duang (L126050): let the same [8] spell_four finish its natural upright recovery
                    // via PlayOutRate so movement cancels cleanly with zero knee-slide.
                    float qPlayOut = DetectModelForm(e.Animation) == ModelForm.Satsujinki ? 1.30f : 1.15f;
                    if (e.Animation != null && e.Clip == "spell_four" && e.Animation["spell_four"] is AnimationState qFinSt)
                        qFinSt.speed = qPlayOut * unit.TimeScale;
                    e.ActionBaseRate = qPlayOut;
                    e.ActionRemaining = 0.08f;
                    e.PlayOutRate = qPlayOut;
                }
                else if (endedAb is NanayaQ)
                {
                    e.ActionRemaining = 0f;
                    e.PlayOutRate = -1f;
                }
                else if ((endedAb is TohnoShikiQ || endedAb is NanayaQ || endedAb is NanayaW || endedAb is NanayaE || endedAb is NanayaQ2)
                    && float.IsPositiveInfinity(e.ActionRemaining))
                {
                    e.ActionRemaining = 0.06f;
                    e.PlayOutRate = -1f;
                }
            }
            wasDashActive = dashNow;
            lastDashAbilityIndex = dashIdx;
            wasNanayaQPassThrough = dashNow && (uint)dashIdx < (uint)unit.Abilities.Count
                && unit.Abilities[dashIdx] is NanayaQ nqTrack && nqTrack.PassThroughActive;

            var form = DetectModelForm(e.Animation);
            bool isSajuUnit = TohnoShikiD.IsSatsujinki(unit);
            var fwd = FacingRot(unit);
            var casterPos = e.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);

            // Active dash pose supervision & afterimages (strictly matching jo_fbt TimeScale=0 freeze poses)
            if (dashNow && (uint)dashIdx < (uint)unit.Abilities.Count)
            {
                var dashAb = unit.Abilities[dashIdx];
                if (dashAb is TohnoShikiQ)
                {
                    acting = true;
                    e.ActionRemaining = 0f;
                    e.PlayOutRate = -1f;
                    if (form == ModelForm.Satsujinki)
                        EnsureFrozenPose(e, unit, "attack_1", 0.34f);
                    else
                        EnsureFrozenPose(e, unit, "attack", 0.32f);
                    e.ActionRemaining = 0f;
                }
                else if (dashAb is NanayaQ nq)
                {
                    acting = true;
                    e.ActionRemaining = 0f;
                    e.PlayOutRate = -1f;
                    float qRate = form == ModelForm.Satsujinki ? 1.65f : 1.15f;
                    // Exact jo_fbt QY_Q (L125636, L126050): freeze crouched spell_four during homing dash,
                    // then unfreeze during pass-through so the same clip flows cleanly through the slash!
                    if (nq.PassThroughActive)
                        EnsureLoopingOrHeldClip(e, unit, "spell_four", 0.36f, qRate);
                    else
                        EnsureFrozenPose(e, unit, "spell_four", 0.36f);
                    e.ActionRemaining = 0f;
                }
                else if (dashAb is NanayaW nw)
                {
                    acting = true;
                    e.ActionRemaining = 0f;
                    e.PlayOutRate = -1f;
                    if (nw.Phase == NanayaWPhase.Backflip)
                    {
                        if (form == ModelForm.Satsujinki)
                            EnsureLoopingOrHeldClip(e, unit, "spell_five", 0.04f, 2.15f);
                        else if (form == ModelForm.PureNanaya)
                            // Exact jo_fbt QY_W L127102: qiye1 [11] spell_slam_two (0.667s, touchdown @ 0.53s -> 1.42x fits 0.371s backflip).
                            EnsureLoopingOrHeldClip(e, unit, "spell_slam_two", 0.00f, 1.42f);
                        else
                            EnsureLoopingOrHeldClip(e, unit, "spell_channel_two", 0.10f, 2.25f);
                        e.ActionRemaining = 0f;
                        if (!hidden && ghostTimer <= 0f)
                        {
                            // Exact jo_fbt QY_W Ghost_Pak (L127136): dense white afterimage trail (0.02s cadence, alpha 0.39, 0.20s hold, 0.16s fade).
                            ghostTimer = 0.02f;
                            SpawnCurrentPoseGhost(owner, e, unit, entryIndex, NanayaGhostTint, NanayaGhostGlow, 0.39f, 0.16f, freezeDuration: 0.02f, fadeDelay: 0.20f);
                        }
                    }
                    else if (nw.Phase == NanayaWPhase.PassDash)
                    {
                        // Exact jo_fbt QY_W2_Duang (L127444, L127493): single unbroken [2] attack_1 @ 1.75x flowing
                        // straight from StalkPause windup (0.00..0.38 s) through the forward pass-through lunge (0.38..0.85 s).
                        EnsureLoopingOrHeldClip(e, unit, "attack_1", 0.36f, 1.75f);
                        e.ActionRemaining = 0f;
                    }
                }
                else if (dashAb is NanayaE)
                {
                    acting = true;
                    EnsureFrozenPose(e, unit, "spell_three", 0.34f);
                }
            }

            // Nanaya stance indicator: sleek rising violet energy aura (suppressed during NanayaF parkour so no
            // vertical purple pillar sticks out of rooftops or sideways wall-stands).
            bool inNanayaF = NanayaF.Of(unit)?.IsActive == true;
            UnitViews.SyncLoopEffect(ref nanayaAuraFx, !hidden && !inNanayaF && TohnoShikiD.IsNanayaStance(unit),
                MdxNanayaAura, unit.Id, casterPos + Vector3.up * 0.08f, fwd, destroyOnEnd: false,
                onSpawn: fx =>
                {
                    fx.Scale = 0.78f;
                    fx.SetTint(NanayaAuraTint);
                });

            // Tohno W (exact jo_fbt YY_W L54135-L54158): dual stacked ShikinDG.mdx at WC3 scale 2.25,
            // anchored 20 WC3 u (+0.13 m) forward and 30 WC3 u (+0.20 m) up (crimson hue-shifted for E048 Satsujinki).
            var tw = TohnoShikiW.Of(unit);
            bool twFlurryActive = tw != null && tw.Active;
            bool twFlurryFxOn = !hidden && twFlurryActive && tw.SlashesDone < tw.SlashCount;
            var twFxPos = casterPos + fwd * Vector3.forward * 0.13f + Vector3.up * 0.20f;
            UnitViews.SyncLoopEffect(ref tohnoWFlurryFx, twFlurryFxOn,
                MdxTohnoFlurry, unit.Id, twFxPos, fwd, destroyOnEnd: false,
                onSpawn: fx =>
                {
                    fx.Scale = 2.25f;
                    if (isSajuUnit) fx.SetHueShift(SajuCrimsonHueShift);
                });
            UnitViews.SyncLoopEffect(ref tohnoWFlurryFx2, twFlurryFxOn,
                MdxTohnoFlurry, unit.Id, twFxPos, fwd, destroyOnEnd: false,
                onSpawn: fx =>
                {
                    fx.Scale = 2.25f;
                    if (isSajuUnit) fx.SetHueShift(SajuCrimsonHueShift);
                });
            if (twFlurryActive)
            {
                acting = true;
                if (tw.SlashesDone < tw.SlashCount)
                    EnsureLoopingOrHeldClip(e, unit, "spell_two", 0f, form == ModelForm.Satsujinki ? 1.35f : 1.00f);
            }

            // Tohno E: keep animation uninterrupted across WaitingPeak, AirWindup, Slamming, and normal Falling.
            if (TohnoShikiE.Of(unit) is TohnoShikiE te && te.Phase != TohnoEPhase.None)
            {
                if (!(te.Phase == TohnoEPhase.Falling && te.InterruptedFall))
                    acting = true;
            }

            // Tohno R (exact jo_fbt YY_F 'E01E' & 'E011' Satsujinki sequences):
            //   BaseTohno:  [20] birth @ 0.50x -> [33] spell_three_alternate @ 1.00x -> [35] spell_ready_alternate
            //   Satsujinki: [21] spell_throw_three @ 1.50x -> [22] spell_throw_four @ 1.20x -> [23] spell_channel_three
            if (TohnoShikiR.Of(unit) is TohnoShikiR tr && tr.Phase != TohnoRPhase.None)
            {
                acting = true;
                bool sajuForm = form == ModelForm.Satsujinki;
                string windupClip = sajuForm ? "spell_throw_three" : "birth";
                string leapClip = sajuForm ? "spell_throw_four" : "spell_three_alternate";
                string slashClip = sajuForm ? "spell_channel_three" : "spell_ready_alternate";
                Color gTint = sajuForm ? SajuGhostTint : TohnoGhostTint;
                Color gGlow = sajuForm ? SajuGhostGlow : TohnoGhostGlow;
                if (tr.Phase == TohnoRPhase.Windup)
                {
                    EnsureLoopingOrHeldClip(e, unit, windupClip, sajuForm ? 0.50f : 0f, sajuForm ? 1.30f : 0.50f);
                    if (!hidden && ghostTimer <= 0f && rWindupGhostCount < 7)
                    {
                        rWindupGhostCount++;
                        ghostTimer = 0.10f;
                        if (e.ModelPrefab != null && e.Transform != null)
                        {
                            float ghostRate = sajuForm
                                ? 0.80f + (rWindupGhostCount - 1) * 0.30f
                                : 0.60f + (rWindupGhostCount - 1) * 0.45f;
                            owner.SpawnIkkiAfterimage(
                                e.ModelPrefab,
                                e.Transform.position,
                                e.Transform.rotation,
                                windupClip,
                                sajuForm ? 0.50f : 0f,
                                ownerEntryIndex: entryIndex,
                                timeScale: unit.TimeScale,
                                animRate: ghostRate,
                                freezeDuration: 0.10f,
                                startAlpha: 0.32f,
                                fadeDelay: 0.30f,
                                fadeDuration: 0.24f,
                                tint: gTint,
                                glow: gGlow,
                                hideWithOwner: true);
                        }
                    }
                }
                else if (tr.Phase == TohnoRPhase.Leaping)
                {
                    EnsureLoopingOrHeldClip(e, unit, leapClip, sajuForm ? 0.15f : 0f, sajuForm ? 0.95f : 1.00f);
                    if (!hidden && ghostTimer <= 0f)
                    {
                        ghostTimer = 0.12f;
                        if (e.ModelPrefab != null && e.Transform != null)
                        {
                            float clipTime = e.Animation != null && e.Animation[leapClip] is AnimationState st ? st.time : 0f;
                            owner.SpawnIkkiAfterimage(
                                e.ModelPrefab,
                                e.Transform.position,
                                e.Transform.rotation,
                                leapClip,
                                clipTime,
                                ownerEntryIndex: entryIndex,
                                timeScale: unit.TimeScale,
                                animRate: 0f,
                                freezeDuration: 0.06f,
                                startAlpha: 0.49f,
                                fadeDelay: 0.06f,
                                fadeDuration: 0.32f,
                                tint: gTint,
                                glow: gGlow,
                                hideWithOwner: true);
                        }
                    }
                }
                else if (tr.Phase == TohnoRPhase.Slashing)
                {
                    EnsureLoopingOrHeldClip(e, unit, slashClip, 0f, 1.00f);
                }
            }

            // Nanaya W StalkPause (exact jo_fbt QY_W2_Duang L127444 & L127493): [2] attack_1 @ 1.75x coiled knife windup
            // (0.00 -> 0.38 s across 0.22 s pause) that flows seamlessly without breaking into PassDash!
            if (NanayaW.Of(unit) is NanayaW nwActive && nwActive.Phase == NanayaWPhase.StalkPause)
            {
                acting = true;
                e.ActionRemaining = 0f;
                e.PlayOutRate = -1f;
                if (e.Animation != null && e.Animation["attack_1"] is AnimationState wSt)
                {
                    if (e.Clip != "attack_1" || !e.Animation.IsPlaying("attack_1"))
                    {
                        float expectedTime = Mathf.Min(0.45f, nwActive.StalkTimer * 1.75f);
                        PlayClipAt(e, unit, "attack_1", expectedTime, 1.75f, 0f, -1f, 0.00f);
                    }
                    else
                    {
                        wSt.speed = 1.75f * unit.TimeScale;
                        e.ActionBaseRate = 1.75f;
                    }
                }
            }

            // Nanaya R across all 3 models:
            //   BaseTohno  (toono_shiki2): spell_slam (0.68 s) -> spell_five (0.55..1.08 s hold, 1.14 s finisher)
            //   Satsujinki (tohno_saju):   spell_slam_one (0.46 s) -> tiaoyuezhanji (0.18..0.66 s upside-down hold, 0.98 s crouch landing)
            //   PureNanaya (qiye1):        spell_slam_three (0.52 s) -> spell_five (0.00..0.52 s hold, 0.58 s finisher)
            var nrActive = NanayaR.Of(unit);
            if (nrActive != null && nrActive.Phase != NanayaRPhase.None)
            {
                acting = true;
                e.ActionRemaining = 0f;
                e.PlayOutRate = -1f;
                if (nrActive.Phase == NanayaRPhase.KnifeFlight)
                {
                    string throwClip = form == ModelForm.Satsujinki ? "spell_slam_one"
                        : (form == ModelForm.PureNanaya ? "spell_slam_three" : "spell_slam");
                    float maxHoldT = form == ModelForm.Satsujinki ? 0.46f
                        : (form == ModelForm.PureNanaya ? 0.52f : 0.68f);
                    if (e.Animation != null && e.Animation[throwClip] is AnimationState slamSt
                        && e.Clip == throwClip && e.Animation.IsPlaying(throwClip) && slamSt.time < maxHoldT)
                    {
                        slamSt.speed = 0.25f * unit.TimeScale;
                        e.ActionBaseRate = 0.25f;
                    }
                    else
                    {
                        EnsureFrozenPose(e, unit, throwClip, maxHoldT);
                        e.ActionRemaining = 0f;
                    }
                }
                else if (nrActive.Phase == NanayaRPhase.Hold)
                {
                    if (nrActive.HoldTargetId >= 0) nanayaRHoldTargetId = nrActive.HoldTargetId;
                    string holdClip = form == ModelForm.Satsujinki ? "tiaoyuezhanji" : "spell_five";
                    float holdStart = form == ModelForm.Satsujinki ? 0.18f
                        : (form == ModelForm.PureNanaya ? 0.00f : 0.55f);
                    float holdMax = form == ModelForm.Satsujinki ? 0.66f
                        : (form == ModelForm.PureNanaya ? 0.52f : 1.08f);
                    float holdRate = form == ModelForm.Satsujinki
                        ? 0.52f
                        : (nrActive.HoldTimer >= 0.08f ? 0.50f : 1.00f);
                    if (e.Animation != null && e.Animation[holdClip] is AnimationState holdSt)
                    {
                        if (e.Clip != holdClip || !e.Animation.IsPlaying(holdClip))
                        {
                            float expectedTime = form == ModelForm.Satsujinki
                                ? Mathf.Min(holdMax, holdStart + nrActive.HoldTimer * 0.52f)
                                : (nrActive.HoldTimer <= 0.08f
                                    ? holdStart + nrActive.HoldTimer
                                    : Mathf.Min(holdMax, holdStart + 0.08f + (nrActive.HoldTimer - 0.08f) * 0.50f));
                            PlayClipAt(e, unit, holdClip, expectedTime, holdRate, 0f, -1f, 0.00f);
                        }
                        else if (holdSt.time >= holdMax)
                        {
                            holdSt.time = holdMax;
                            holdSt.speed = 0f;
                            e.ActionBaseRate = 0f;
                        }
                        else
                        {
                            holdSt.speed = holdRate * unit.TimeScale;
                            e.ActionBaseRate = holdRate;
                        }
                    }
                }
            }

            // Nanaya E (exact jo_fbt QY_D Wave 2 L128318-L128319): dual stacked ShikinDG2.mdx at WC3 scale 2.25,
            // anchored 20 WC3 u (+0.13 m) forward and 30 WC3 u (+0.20 m) up, with [7] spell_three continuing smoothly.
            var ne = NanayaE.Of(unit);
            bool neWave2 = ne != null && ne.Phase == NanayaEPhase.Wave2Slide;
            bool neFlurryFxOn = !hidden && neWave2 && ne.Wave2HitsDone < ne.Wave2HitCount;
            var neFxPos = casterPos + fwd * Vector3.forward * 0.13f + Vector3.up * 0.20f;
            UnitViews.SyncLoopEffect(ref nanayaEFlurryFx, neFlurryFxOn,
                MdxNanayaFlurry, unit.Id, neFxPos, fwd, destroyOnEnd: false,
                onSpawn: fx => fx.Scale = 2.25f);
            UnitViews.SyncLoopEffect(ref nanayaEFlurryFx2, neFlurryFxOn,
                MdxNanayaFlurry, unit.Id, neFxPos, fwd, destroyOnEnd: false,
                onSpawn: fx => fx.Scale = 2.25f);
            if (ne != null && ne.Phase != NanayaEPhase.None && ne.Phase != NanayaEPhase.Dash)
            {
                acting = true;
                if (neWave2 && ne.Wave2HitsDone < ne.Wave2HitCount)
                    EnsureLoopingOrHeldClip(e, unit, "spell_three", 0.53f, form == ModelForm.Satsujinki ? 0.88f : 1.10f);
            }

            if (stage1View.Step(owner, e, entryIndex, drawnWorld, unit, hidden, dt))
                acting = true;

            if (nanayaFView.Step(owner, e, entryIndex, unit, ownHeroUnit, hidden, dt))
                acting = true;

            if (postWView.Step(owner, e, drawnWorld, unit, hidden, dt))
                acting = true;

            return acting;
        }

        public void OnAbilityCue(UnitViews owner, UnitViews.Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
        {
            if (unit == null) return;
            if ((uint)ev.AbilityIndex >= (uint)unit.Abilities.Count) return;

            var ab = unit.Abilities[ev.AbilityIndex];
            bool allowWhileDead = ab is SatsujinkiF && ev.SecondaryId >= SatsujinkiF.CueFissureErupt;
            if (!unit.IsAlive && !allowWhileDead) return;

            if (ab is NanayaCombo)
            {
                nanayaG4.OnAbilityCue(owner, e, unit, in ev, own, hidden);
                return;
            }

            if (ab is TrueTohnoCombo)
            {
                trueTohnoG.OnAbilityCue(owner, e, unit, in ev, own, hidden);
                return;
            }

            if (ab is PureNanayaCombo)
            {
                pureNanayaG.OnAbilityCue(owner, e, unit, in ev, own, hidden);
                return;
            }

            if (stage1View.OnAbilityCue(owner, e, lastEntryIndex, unit, ab, ev, own, hidden, hasOwnUnit, lastOwnUnitPos))
                return;

            if (nanayaFView.OnAbilityCue(owner, e, lastEntryIndex, unit, ab, ev, own, hidden, hasOwnUnit, lastOwnUnitPos))
                return;

            if (postWView.OnAbilityCue(owner, e, lastEntryIndex, unit, ab, in ev, own, hidden, hasOwnUnit, lastOwnUnitPos))
                return;

            var form = DetectModelForm(e.Animation);
            bool isSajuUnit = TohnoShikiD.IsSatsujinki(unit);
            var fwd = FacingRot(unit);
            var casterWorld = e.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
            var cueWorld = ev.Position != default ? WorldScale.ToWorld(ev.Position) : casterWorld;

            // --- D: Stance Swap (purple Nanaya aura toggle + YY-EXG sound; idle/walk clips remain unchanged) ---
            if (ab is TohnoShikiD)
            {
                if (!hidden)
                    UnitViews.PlaySound(e, SfxFlash, 0.65f);
                if (own) FollowCamera.Shake(0.35f, 0.05f);
                return;
            }

            // --- Tohno Q (exact jo_fbt YY_Q L53615-L53665: unfreeze attack / attack_1,
            //     blue e_basicstrike_blue crescent on BaseTohno / authentic E048 red e_basicstrike_blue_red on Satsujinki) ---
            if (ab is TohnoShikiQ)
            {
                if (ev.SecondaryId == TohnoShikiQ.CueSlash)
                {
                    if (!hidden)
                    {
                        if (form == ModelForm.Satsujinki)
                            ContinueOrPlayClip(e, unit, "attack_1", 0.34f, 2.25f, 0.16f, 1.40f, 0.00f);
                        else
                            ContinueOrPlayClip(e, unit, "attack", 0.32f, 2.35f, 0.16f, 1.45f, 0.00f);
                        SpawnCleanSlashArc(owner, unit, casterWorld, fwd, isSajuUnit ? 2.25f : 2.65f,
                            useRedSaju: isSajuUnit);
                    }
                    if (own) FollowCamera.Shake(1.20f, 0.09f);
                }
                else if (ev.SecondaryId == TohnoShikiQ.CueHit)
                {
                    if (!hidden)
                    {
                        var hitPos = cueWorld + Vector3.up * 0.95f;
                        var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.34f, hitPos, fwd, destroyImmediate: true);
                        if (spark != null) spark.Scale = 0.90f;
                        owner.PlayPositionalSound(SfxSlashCut, hitPos, unit.TimeScale, unit.Id, 0.78f);
                    }
                    if (own) FollowCamera.Shake(1.65f, 0.10f);
                }
                return;
            }

            // --- Tohno W (exact jo_fbt YY_W L53956-L54158: YY-W.mp3 on cast, dual ShikinDG 2.25,
            //     QQQQQ.MDX + YY-W2.mp3 ONLY on enemy hits — no empty-air YY-W2, no 214-KJ, no re1.mdx) ---
            if (ab is TohnoShikiW)
            {
                if (ev.SecondaryId == TohnoShikiW.CueSlash)
                {
                    if (!hidden)
                        EnsureLoopingOrHeldClip(e, unit, "spell_two", 0f, form == ModelForm.Satsujinki ? 1.35f : 1.00f);
                    if (own) FollowCamera.Shake(0.45f, 0.04f);
                }
                else if (ev.SecondaryId == TohnoShikiW.CueFinalSlash)
                {
                    if (!hidden)
                    {
                        e.ActionRemaining = 0.14f;
                        e.PlayOutRate = -1f;
                    }
                    if (own) FollowCamera.Shake(1.30f, 0.08f);
                }
                else if (ev.SecondaryId == TohnoShikiW.CueHit)
                {
                    int t = wSoundTick++;
                    if (!hidden)
                    {
                        var hitPos = cueWorld + Vector3.up * 0.95f;
                        var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.30f, hitPos, fwd, destroyImmediate: true);
                        if (spark != null) spark.Scale = 0.80f;
                        float pitch = 0.97f + (t % 3) * 0.04f;
                        owner.PlayPositionalSound(SfxFlurryHit, hitPos, unit.TimeScale, unit.Id, 0.68f, pitchScale: pitch);
                    }
                }
                return;
            }

            // --- Tohno E (exact working YY_D + YY_T staging: [11] spell_channel_one launch -> [17] spell_channel_four
            //     aerial flip & slam + axis-accurate coarse slash blue (+X) & ice2 (+Z/Unity +Y) + nitu + QQQQQ + angled bbb + fuzzystomp!) ---
            if (ab is TohnoShikiE)
            {
                if (ev.SecondaryId == TohnoShikiE.CueLaunch)
                {
                    if (!hidden)
                    {
                        if (form == ModelForm.Satsujinki)
                            ContinueOrPlayClip(e, unit, "spell_slam_four", 0.10f, 1.55f, 0.36f, -1f, 0.04f);
                        else
                            ContinueOrPlayClip(e, unit, "spell_channel_one", 1.02f, 1.75f, 0.34f, -1f, 0.08f);
                        var backPos = casterWorld - fwd * Vector3.forward * 0.60f;
                        // nitu.mdx birth is 1.17 s (KGAO fades to 0 at 1.17 s): 1.6x playback + destroyImmediate finishes cleanly at 0.74 s.
                        var dirt = owner.SpawnTimed(MdxLaunchDirt, unit, -1, null, 0.75f, backPos, fwd, destroyImmediate: true);
                        if (dirt != null)
                        {
                            dirt.Scale = 0.65f;
                            dirt.BindClock(unit.Id, 1.60f);
                            dirt.TimeScale = 1.60f;
                        }
                        var launchOrigin = casterWorld + Vector3.up * 0.72f;
                        var launchRot = fwd * Quaternion.Euler(-45f, 0f, 0f);
                        var launchDir = launchRot * Vector3.forward;
                        SpawnCrossedCoarseBlue(owner, unit, launchOrigin, launchRot, 0.68f, 0.42f, crimson: isSajuUnit);
                        // ice2.mdx stand-1 fades KGAC (1,1,1)->(0,0,0) over 1.00 s and has a Death sequence with NO KGAC track:
                        // place coaxially along launchDir (+Y of Euler(+45) == +Z of Euler(-45)) and destroyImmediate after fadeout.
                        var spiral = owner.SpawnTimed(MdxIceSpiral, unit, -1, null, 0.52f, launchOrigin + launchDir * 0.55f, fwd * Quaternion.Euler(45f, 0f, 0f), destroyImmediate: true);
                        if (spiral != null)
                        {
                            spiral.Scale = 0.78f;
                            if (isSajuUnit) spiral.SetHueShift(SajuCrimsonHueShift);
                            spiral.BindClock(unit.Id, 2.00f);
                            spiral.TimeScale = 2.00f;
                        }
                        var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.36f, cueWorld + Vector3.up * 0.95f, fwd, destroyImmediate: true);
                        if (spark != null) spark.Scale = 0.75f;
                        owner.PlayPositionalSound(SfxLaunchStrike, cueWorld, unit.TimeScale, unit.Id, 0.85f);
                    }
                    if (own) FollowCamera.Shake(1.75f, 0.11f);
                }
                else if (ev.SecondaryId == TohnoShikiE.CueAirLeap)
                {
                    if (!hidden)
                    {
                        bool sajuForm = form == ModelForm.Satsujinki;
                        if (e.ModelPrefab != null)
                        {
                            owner.SpawnIkkiAfterimage(
                                e.ModelPrefab,
                                cueWorld,
                                fwd,
                                sajuForm ? "spell_slam_four" : "spell_channel_one",
                                sajuForm ? 0.40f : 1.45f,
                                ownerEntryIndex: -1,
                                timeScale: unit.TimeScale,
                                animRate: 0f,
                                freezeDuration: 0.04f,
                                startAlpha: 0.45f,
                                fadeDelay: 0.04f,
                                fadeDuration: 0.28f,
                                tint: sajuForm ? SajuGhostTint : TohnoGhostTint,
                                glow: sajuForm ? SajuGhostGlow : TohnoGhostGlow,
                                hideWithOwner: false);
                        }
                        if (sajuForm)
                            PlayClipAt(e, unit, "tiaoyuezhanji", 0.58f, 1.70f, 0.24f, 1.65f, 0.06f);
                        else
                            PlayClipAt(e, unit, "spell_channel_four", 0.68f, 1.90f, 0.24f, -1f, 0.09f);
                    }
                }
                else if (ev.SecondaryId == TohnoShikiE.CueSlam)
                {
                    if (!hidden)
                    {
                        if (form == ModelForm.Satsujinki)
                            ContinueOrPlayClip(e, unit, "tiaoyuezhanji", 0.92f, 1.65f, 0.38f, 1.20f, 0.06f);
                        else
                            ContinueOrPlayClip(e, unit, "spell_channel_four", 1.06f, 1.85f, 0.42f, -1f, 0.07f);
                        // Coaxial downward slam geometry: coarse slash blue (+Z of Euler +45) and ice2/bbb rings (+Y of Euler +135)
                        // share the exact same 3D axis slamOrigin + t * slamDir so the beam pierces dead-center through every ring.
                        var slamOrigin = casterWorld + Vector3.up * 0.72f;
                        var slamRot = fwd * Quaternion.Euler(45f, 0f, 0f);
                        var slamDir = slamRot * Vector3.forward;
                        var slamRingRot = fwd * Quaternion.Euler(135f, 0f, 0f);
                        var slamImpactPos = slamOrigin + slamDir * 0.95f;
                        var burst = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.34f, slamImpactPos, slamRingRot, destroyImmediate: true);
                        if (burst != null)
                        {
                            burst.Scale = 0.55f;
                            burst.BindClock(unit.Id, 2.80f);
                            burst.TimeScale = 2.80f;
                        }
                        SpawnCrossedCoarseBlue(owner, unit, slamOrigin, slamRot, 0.65f, 0.42f, crimson: isSajuUnit);
                        // ice2.mdx at 2.2x + destroyImmediate at 0.47 s: fades KGAC smoothly to 0 and never enters Death.
                        var spiral = owner.SpawnTimed(MdxIceSpiral, unit, -1, null, 0.47f, slamOrigin + slamDir * 0.65f, slamRingRot, destroyImmediate: true);
                        if (spiral != null)
                        {
                            spiral.Scale = 0.72f;
                            if (isSajuUnit) spiral.SetHueShift(SajuCrimsonHueShift);
                            spiral.BindClock(unit.Id, 2.20f);
                            spiral.TimeScale = 2.20f;
                        }
                        var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.36f, slamImpactPos, fwd, destroyImmediate: true);
                        if (spark != null) spark.Scale = 0.80f;
                        owner.PlayPositionalSound(SfxHeavySlam, slamImpactPos, unit.TimeScale, unit.Id, 0.90f);
                        UnitViews.PlaySound(e, SfxESlamVoice, 0.88f);
                    }
                    if (own) FollowCamera.Shake(2.5f, 0.15f);
                }
                else if (ev.SecondaryId == TohnoShikiE.CueGroundImpact)
                {
                    if (!hidden)
                    {
                        var ground = cueWorld + Vector3.up * 0.08f;
                        var crater = owner.SpawnTimed(MdxGroundStomp, unit, -1, null, 0.86f, ground, Quaternion.identity, destroyImmediate: true);
                        if (crater != null) crater.Scale = 0.85f;
                    }
                    if (own) FollowCamera.Shake(2.1f, 0.15f);
                }
                return;
            }

            // --- Tohno R (1:1 jo_fbt YY_F 'E01E' 17-Split:
            //     [20] birth @ 0.50x + sprint_cast_base 2.50 + YY-F2 ->
            //     silent slow-mo [33] spell_three_alternate @ 1.00x leap + ghosts ->
            //     white screen flash + YY-F4 + [35] spell_ready_alternate + bbb 1.15 at caster feet + QQQQQ ->
            //     17 x 0.02s centered slash_sb3 + QQQQQ + YY-F1 -> YY-F3 shatter!
            //     Miss -> [34] spell_four_alternate @ 2.00x + bbb 1.15, silent!) ---
            if (ab is TohnoShikiR)
            {
                bool sajuForm = form == ModelForm.Satsujinki;
                switch (ev.SecondaryId)
                {
                    case TohnoShikiR.CueWindup:
                        rSlashCounter = 0;
                        rWindupGhostCount = 0;
                        ghostTimer = 0.10f;
                        if (!hidden)
                        {
                            if (sajuForm)
                                PlayClipAt(e, unit, "spell_throw_three", 0.50f, 1.30f, 0.68f, -1f, 0.10f);
                            else
                                PlayClipAt(e, unit, "birth", 0f, 0.50f, 0.68f, -1f, 0.12f);
                            // Exact jo_fbt YY_F (L58325-L58327): scale 2.50 burst ring with crisp 0.30 s lifetime.
                            var circle = owner.SpawnTimed(MdxCastCircle, unit, -1, null, 0.30f, casterWorld + Vector3.up * 0.07f, fwd, destroyImmediate: true);
                            if (circle != null) circle.Scale = 2.50f;
                            UnitViews.PlaySound(e, SfxRWindup, 0.90f);
                            UnitViews.PlaySound(e, SfxRWindupVoice, 0.92f);
                        }
                        if (own) FollowCamera.Shake(0.85f, 0.14f);
                        break;

                    case TohnoShikiR.CueLeap:
                        ghostTimer = 0.12f;
                        if (!hidden)
                        {
                            if (sajuForm)
                                PlayClipAt(e, unit, "spell_throw_four", 0.15f, 0.95f, 1.70f, -1f, 0.08f);
                            else
                                PlayClipAt(e, unit, "spell_three_alternate", 0f, 1.00f, 1.70f, -1f, 0.10f);
                        }
                        break;

                    case TohnoShikiR.CueHitLand:
                        rSlashCounter = 0;
                        {
                            bool victimIsLocal = hasOwnUnit
                                && System.Numerics.Vector2.Distance(lastOwnUnitPos, ev.Position) <= 360f;
                            if (own || victimIsLocal)
                                // Softer white glint on R hit-land (readable flash without blinding full-white washout).
                                GameHud.TriggerScreenFlash(new Color(1f, 1f, 1f, 0.42f), new Color(1f, 1f, 1f, 0f), 0.12f);
                        }
                        if (!hidden)
                        {
                            if (sajuForm)
                                PlayClipAt(e, unit, "spell_channel_three", 0f, 1.00f, 0.60f, 1.00f, 0.00f);
                            else
                                PlayClipAt(e, unit, "spell_ready_alternate", 0f, 1.00f, 0.60f, 1.00f, 0.00f);
                            var landBurst = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.34f, casterWorld + Vector3.up * 0.08f, fwd, destroyImmediate: true);
                            if (landBurst != null)
                            {
                                landBurst.Scale = 0.65f;
                                landBurst.BindClock(unit.Id, 2.80f);
                                landBurst.TimeScale = 2.80f;
                            }
                            var hitSpark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.40f, cueWorld + Vector3.up * 0.95f, fwd, destroyImmediate: true);
                            if (hitSpark != null) hitSpark.Scale = 1.10f;
                            UnitViews.PlaySound(e, SfxRHitFlash, 0.86f);
                            UnitViews.PlaySound(e, SfxRHitVoice, 0.95f);
                        }
                        if (own) FollowCamera.Shake(2.6f, 0.16f);
                        break;

                    case TohnoShikiR.CueSlashTick:
                        rSlashCounter++;
                        if (!hidden)
                        {
                            float angle = rSlashCounter * 137.5f * Mathf.Deg2Rad;
                            float radial = 0.40f + ((rSlashCounter * 37) % 100) * 0.0115f; // 0.40..1.55 m chord offset across the AOE
                            float h = 0.45f + ((rSlashCounter * 53) % 100) * 0.0095f;      // 0.45..1.40 m vertical spread
                            var chordCenter = cueWorld + new Vector3(Mathf.Cos(angle) * radial, h, Mathf.Sin(angle) * radial);
                            var cutRot = Quaternion.Euler(
                                ((rSlashCounter * 67) % 120) - 60f,
                                (rSlashCounter * 113) % 360f,
                                ((rSlashCounter * 89) % 160) - 80f);
                            float cutScale = 1.45f + (rSlashCounter % 3) * 0.15f;
                            SpawnDimensionSlash(owner, unit, chordCenter, cutRot, cutScale, 0.36f, crimson: isSajuUnit);

                            if ((rSlashCounter & 1) == 1)
                            {
                                var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.26f,
                                    cueWorld + new Vector3(Mathf.Cos(angle) * (radial * 0.30f), 0.95f, Mathf.Sin(angle) * (radial * 0.30f)), cutRot, destroyImmediate: true);
                                if (spark != null) spark.Scale = 0.72f;
                            }

                            if ((rSlashCounter & 1) == 1)
                            {
                                float pitch = 0.98f + (rSlashCounter / 17f) * 0.08f;
                                owner.PlayPositionalSound(SfxRCutTick, chordCenter, unit.TimeScale, unit.Id, 0.40f, pitchScale: pitch);
                            }
                        }
                        if (own && (rSlashCounter % 3 == 1))
                            FollowCamera.Shake(0.85f, 0.05f);
                        break;

                    case TohnoShikiR.CueFinish:
                        if (!hidden)
                        {
                            e.ActionRemaining = 0.08f;
                            e.PlayOutRate = 1.00f;
                            owner.PlayPositionalSound(SfxRFinish, cueWorld + Vector3.up * 0.95f, unit.TimeScale, unit.Id, 0.86f);
                        }
                        if (own) FollowCamera.Shake(2.2f, 0.14f);
                        break;

                    case TohnoShikiR.CueMissLand:
                        if (!hidden)
                        {
                            if (sajuForm)
                                PlayClipAt(e, unit, "tiaoyuezhanji", 1.02f, 1.05f, 0.46f, 1.05f, 0.06f);
                            else
                                PlayClipAt(e, unit, "spell_four_alternate", 0f, 1.65f, 0.54f, -1f, 0.10f);
                            var missBurst = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.34f, casterWorld + Vector3.up * 0.08f, fwd, destroyImmediate: true);
                            if (missBurst != null)
                            {
                                missBurst.Scale = 0.65f;
                                missBurst.BindClock(unit.Id, 2.80f);
                                missBurst.TimeScale = 2.80f;
                            }
                        }
                        if (own) FollowCamera.Shake(0.80f, 0.07f);
                        break;
                }
                return;
            }

            // --- Nanaya Q (exact jo_fbt QY_Q L125930-L126085: unfreeze spell_four @ 1.15x during pass-through,
            //     magenta e_basicstrike_blue crescent + scaled PhantomAssassin_C1/C3A + re211 2.10 + YY-W2) ---
            if (ab is NanayaQ && ev.SecondaryId == NanayaQ.CueHit)
            {
                if (!hidden)
                {
                    float qRate = form == ModelForm.Satsujinki ? 1.65f : 1.15f;
                    ContinueOrPlayClip(e, unit, "spell_four", 0.36f, qRate, 0f, -1f, 0.00f);
                    SpawnCleanSlashArc(owner, unit, cueWorld, fwd, 2.65f, NanayaSlashTint, rate: 1.75f, fwdOffset: -0.29f, upOffset: 0.81f);
                    var hitPos = cueWorld + Vector3.up * 0.95f;
                    var pa1 = owner.SpawnTimed(MdxPaBlood1, unit, -1, null, 0.55f, hitPos, fwd * Quaternion.Euler(0f, -90f, 0f), destroyImmediate: true);
                    if (pa1 != null) pa1.Scale = 1.85f;
                    var pa2 = owner.SpawnTimed(MdxPaBlood2, unit, -1, null, 0.55f, hitPos, fwd, destroyImmediate: true);
                    if (pa2 != null) pa2.Scale = 1.65f;
                    var cut = owner.SpawnTimed(MdxCutViolet, unit, -1, null, 0.32f, hitPos, fwd, destroyImmediate: true);
                    if (cut != null) cut.Scale = 2.10f;
                    owner.PlayPositionalSound(SfxFlurryHit, hitPos, unit.TimeScale, unit.Id, 0.82f);
                }
                if (own) FollowCamera.Shake(1.9f, 0.12f);
                return;
            }

            // --- Nanaya W (exact jo_fbt QY_W + QY_W_Duang + QY_W2_Duang + QY_W2_Duang2/4/5:
            //     backflip [11] spell_slam_two + dense 0.02s white ghosts -> qi1 (1.00) + descending shiki knive (2.00, sticks 1s on miss)
            //     -> PA blood + [17] spell_throw_two departure clone -> [2] attack_1 @ 1.75x windup & pass dash
            //     + white-qiquan (1.10) + chongfeng2 (2.00, Z=0) + CF2 (0.97, Z=0) -> hero_skeletonking_n2s_e_sta12r -> magenta e_basicstrike_blue!) ---
            if (ab is NanayaW nwCue)
            {
                switch (ev.SecondaryId)
                {
                    case NanayaW.CueBackflip:
                        ghostTimer = 0.02f;
                        if (!hidden)
                        {
                            string bfClip = form == ModelForm.Satsujinki ? "spell_five"
                                : (form == ModelForm.PureNanaya ? "spell_slam_two" : "spell_channel_two");
                            float bfStart = form == ModelForm.Satsujinki ? 0.04f : (form == ModelForm.PureNanaya ? 0.00f : 0.10f);
                            float bfRate = form == ModelForm.Satsujinki ? 2.15f : (form == ModelForm.PureNanaya ? 1.42f : 2.25f);
                            PlayClipAt(e, unit, bfClip, bfStart, bfRate, 0f, -1f, 0.04f);
                            // Exact jo_fbt QY_W (L127105-L127120): QY_YX_W / QY_YX_GW voice + LTL-SC dash swoosh.
                            UnitViews.PlaySound(e, SfxDash, 0.78f);
                            UnitViews.PlaySound(e, ((wVoiceToggle++ & 1) == 0) ? SfxNanayaWBackVoice1 : SfxNanayaWBackVoice2, 0.88f);
                            SpawnGhost(owner, e, unit, bfClip, bfStart + 0.02f, NanayaGhostTint, NanayaGhostGlow, 0.39f, 0.16f, freezeDuration: 0.02f, fadeDelay: 0.20f);
                        }
                        break;

                    case NanayaW.CueBackflipLand:
                        if (!hidden && !unit.IsStunned)
                        {
                            // Exact jo_fbt QY_W_Duang (L127216-L127223): bbb.mdx at caster (Z=0, yaw+180°, scale 1.10, 1.00x, 0.30s).
                            var landPos = WorldScale.ToWorld(ev.Position != default ? ev.Position : unit.Position);
                            var landBurst = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.34f,
                                landPos, fwd * Quaternion.Euler(0f, 180f, 0f), destroyImmediate: true);
                            if (landBurst != null) landBurst.Scale = 1.10f;
                            if (form == ModelForm.PureNanaya && e.Clip == "spell_slam_two")
                            {
                                e.ActionRemaining = 0.14f;
                                e.PlayOutRate = 1.00f;
                            }
                            else
                            {
                                e.ActionRemaining = 0.04f;
                                e.PlayOutRate = 1.60f;
                            }
                        }
                        break;

                    case NanayaW.CueThrowKnife:
                        if (!hidden)
                        {
                            // Exact jo_fbt QY_WFunc019T (L127002-L127009): qi1.mdx at caster + 100u (+0.65m) fwd,
                            // FlyHeight = casterH + 150u (+0.975m), dummy2 pitch 60° UP (-60° Unity), scale 1.00.
                            var throwPos = casterWorld + Vector3.up * 0.975f + fwd * Vector3.forward * 0.65f;
                            var qi = owner.SpawnTimed(MdxAirQi, unit, -1, null, 0.34f, throwPos, fwd * Quaternion.Euler(-60f, 0f, 0f), destroyImmediate: false);
                            if (qi != null) qi.Scale = 1.00f;
                            owner.PlayPositionalSound(SfxKnifeThrow, throwPos, unit.TimeScale, unit.Id, 0.82f);
                        }
                        break;

                    case NanayaW.CueKnifeHit:
                        if (!hidden)
                        {
                            // Exact jo_fbt QY_W2_Duang (L127480): blood burst only (clean PA blood sprays without Stampede's grey rings, no spark/YY-W2).
                            var hitPos = cueWorld + Vector3.up * 0.85f;
                            var pa1 = owner.SpawnTimed(MdxPaBlood1, unit, -1, null, 0.55f, hitPos, fwd * Quaternion.Euler(0f, -90f, 0f), destroyImmediate: true);
                            if (pa1 != null) pa1.Scale = 1.30f;
                            var pa2 = owner.SpawnTimed(MdxPaBlood2, unit, -1, null, 0.55f, hitPos, fwd, destroyImmediate: true);
                            if (pa2 != null) pa2.Scale = 1.20f;
                        }
                        break;

                    case NanayaW.CueKnifeMiss:
                        if (!hidden)
                        {
                            // Exact jo_fbt QY_W2_Duang2 (L127539-L127558): bbb.mdx at knife pos (Z=0, scale 0.84, 1.00x, 0.30s)
                            // + shiki knive.mdx sticks into the ground at Z=0 for 1.00s (scale 2.00, 10° downward tilt).
                            var knifeDir2 = nwCue.KnifeDir.LengthSquared() > 1e-4f ? nwCue.KnifeDir : nwCue.AimDir;
                            var knifeFwd3 = knifeDir2.LengthSquared() > 1e-4f
                                ? new Vector3(knifeDir2.X, 0f, knifeDir2.Y).normalized
                                : fwd * Vector3.forward;
                            var knifeRot = Quaternion.LookRotation(knifeFwd3, Vector3.up);

                            var missRing = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.34f,
                                cueWorld, knifeRot * Quaternion.Euler(0f, 180f, 0f), destroyImmediate: true);
                            if (missRing != null) missRing.Scale = 0.84f;

                            var stuckKnife = owner.SpawnTimed(MdxShikiKnife, unit, -1, null, 1.00f,
                                cueWorld + Vector3.up * 0.08f, knifeRot * Quaternion.Euler(10f, 0f, 0f), destroyImmediate: true);
                            if (stuckKnife != null) stuckKnife.Scale = 2.00f;
                        }
                        break;

                    case NanayaW.CueTeleport:
                        if (!hidden)
                        {
                            // Exact jo_fbt QY_W2_Duang (L127470-L127493): departure afterimage at pre-teleport XY in
                            // qiye1 [17] spell_throw_two @ 0.20s (alpha 130/255 = 0.51, hold 0.10s, fade 0.52s),
                            // then instant cut into [2] attack_1 @ 1.75x behind the victim's back.
                            if (e.ModelPrefab != null && ev.Position != default)
                            {
                                var toArrival = casterWorld - cueWorld;
                                toArrival.y = 0f;
                                var departRot = toArrival.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(toArrival, Vector3.up) : fwd;
                                bool hasThrowTwo = form == ModelForm.PureNanaya && e.Animation != null && e.Animation["spell_throw_two"] != null;
                                string departClip = hasThrowTwo ? "spell_throw_two" : (!string.IsNullOrEmpty(e.Clip) ? e.Clip : "stand");
                                float departTime = hasThrowTwo ? 0.20f
                                    : ((e.Animation != null && e.Animation[departClip] is AnimationState dst) ? dst.time : 0f);
                                owner.SpawnIkkiAfterimage(
                                    e.ModelPrefab,
                                    cueWorld,
                                    departRot,
                                    departClip,
                                    departTime,
                                    ownerEntryIndex: -1,
                                    timeScale: unit.TimeScale,
                                    animRate: 0f,
                                    freezeDuration: 0.10f,
                                    startAlpha: 0.51f,
                                    fadeDelay: 0.10f,
                                    fadeDuration: 0.52f,
                                    tint: NanayaGhostTint,
                                    glow: NanayaGhostGlow,
                                    hideWithOwner: false);
                            }
                            PlayClipAt(e, unit, "attack_1", 0f, 1.75f, 0f, -1f, 0.00f);
                        }
                        break;

                    case NanayaW.CuePassDash:
                        if (!hidden)
                        {
                            // Exact jo_fbt QY_W2_DuangFunc030T (L127283-L127358): keep [2] attack_1 @ 1.75x flowing unbroken from
                            // StalkPause + white-qiquan (+0.65m, -90°, 1.10) + chongfeng2 (-0.975m, Z=0, 2.00) + CF2 (-0.975m, Z=0, 0.97).
                            ContinueOrPlayClip(e, unit, "attack_1", 0.36f, 1.75f, 0f, -1f, 0.00f);
                            var fwdVec = fwd * Vector3.forward;
                            var ring = owner.SpawnTimed(MdxAirRing, unit, -1, null, 0.36f,
                                casterWorld + Vector3.up * 0.65f, fwd * Quaternion.Euler(-90f, 0f, 0f), destroyImmediate: false);
                            if (ring != null) ring.Scale = 1.10f;

                            var backPos = casterWorld - fwdVec * 0.975f;
                            var cone = owner.SpawnTimed(MdxSonicCone, unit, -1, null, 0.34f, backPos, fwd, destroyImmediate: false);
                            if (cone != null) cone.Scale = 2.00f;

                            var cf2 = owner.SpawnTimed(MdxDashCone, unit, -1, null, 0.34f, backPos, fwd, destroyImmediate: false);
                            if (cf2 != null) cf2.Scale = 0.97f;

                            UnitViews.PlaySound(e, SfxDash, 0.65f);
                            UnitViews.PlaySound(e, SfxNanayaWPassVoice, 0.90f);
                        }
                        break;

                    case NanayaW.CuePassHit:
                        if (!hidden)
                        {
                            var hitPos = cueWorld + Vector3.up * 0.95f;
                            var flash = owner.SpawnTimed(MdxPassHitFlash, unit, -1, null, 0.48f, hitPos, fwd, destroyImmediate: false);
                            if (flash != null) flash.Scale = 1.00f;
                            owner.PlayPositionalSound(SfxSlashCut, hitPos, unit.TimeScale, unit.Id, 0.82f);
                        }
                        break;

                    case NanayaW.CuePassEnd:
                        if (!hidden && !unit.IsStunned)
                        {
                            // Exact jo_fbt QY_W2_Duang5 (L127660-L127687): slow attack_1 to 1.00x + magenta crescent slash
                            // (e01H, +0.52m fwd, +0.81m up, scale 2.65, 1.75x, 0.30 s) — ONLY on clean pass completion!
                            var finBase = WorldScale.ToWorld(ev.Position != default ? ev.Position : unit.Position);
                            SpawnCleanSlashArc(owner, unit, finBase, fwd, 2.65f, NanayaSlashTint, rate: 1.75f, fwdOffset: 0.52f, upOffset: 0.81f);
                            if (e.Animation != null && e.Clip == "attack_1" && e.Animation["attack_1"] is AnimationState finSt)
                                finSt.speed = 1.00f * unit.TimeScale;
                            e.ActionBaseRate = 1.00f;
                            e.ActionRemaining = 0.12f;
                            e.PlayOutRate = 1.00f;
                        }
                        break;
                }
                return;
            }

            // --- Nanaya E (exact jo_fbt QY_D L128120-L128436:
            //     [7] spell_three dash frozen -> Wave 1 magenta e_basicstrike_blue @ scale 2.65 / 2.0x (NO empty-air 214-KJ) ->
            //     Wave 2 slide spell_three + dual ShikinDG2 2.25 -> QQQQQ + 214-KJ (Wave 1) / YY-W2 (Wave 2) ONLY on enemy hits!) ---
            if (ab is NanayaE neCue)
            {
                switch (ev.SecondaryId)
                {
                    case NanayaE.CueWave1:
                        if (!hidden)
                        {
                            ContinueOrPlayClip(e, unit, "spell_three", 0.36f, 0.90f, 0.24f, -1f, 0.07f);
                            SpawnCleanSlashArc(owner, unit, casterWorld, fwd, 2.65f, NanayaSlashTint);
                        }
                        if (own) FollowCamera.Shake(1.60f, 0.10f);
                        break;

                    case NanayaE.CueWave2Start:
                        wSoundTick = 0;
                        if (!hidden)
                            ContinueOrPlayClip(e, unit, "spell_three", 0.53f, form == ModelForm.Satsujinki ? 0.88f : 1.10f, 0.58f, -1f, 0.07f);
                        break;

                    case NanayaE.CueWave2Tick:
                        if (!hidden)
                            EnsureLoopingOrHeldClip(e, unit, "spell_three", 0.53f, form == ModelForm.Satsujinki ? 0.88f : 1.10f);
                        if (own) FollowCamera.Shake(0.55f, 0.04f);
                        break;

                    case NanayaE.CueWave2Finish:
                        if (!hidden)
                        {
                            e.ActionRemaining = 0.16f;
                            e.PlayOutRate = -1f;
                        }
                        if (own) FollowCamera.Shake(1.7f, 0.11f);
                        break;

                    case NanayaE.CueHit:
                        if (!hidden)
                        {
                            var hitPos = cueWorld + Vector3.up * 0.95f;
                            var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.30f, hitPos, fwd, destroyImmediate: true);
                            if (spark != null) spark.Scale = 0.80f;
                            if (neCue.Phase == NanayaEPhase.Wave2Slide)
                            {
                                int t = wSoundTick++;
                                float pitch = 0.97f + (t % 3) * 0.04f;
                                owner.PlayPositionalSound(SfxFlurryHit, hitPos, unit.TimeScale, unit.Id, 0.68f, pitchScale: pitch);
                            }
                            else
                            {
                                owner.PlayPositionalSound(SfxSlashCut, hitPos, unit.TimeScale, unit.Id, 0.78f);
                            }
                        }
                        break;
                }
                return;
            }

            // --- Nanaya R (exact 1:1 jo_fbt QY_R / QY_R_Duang 30-stack Gekisha·Nanaya staging:
            //     L128940-L128957 white-qiquan + ground K4 -> L129727-L129728 StampedeMissileDeath + QQQQQ
            //     -> L129805-L129821 vertical BBB + ground chongfeng2 -> L129335-L129350 45° zhanji-blue-shu + kuriyamaq + QQQQQ) ---
            if (ab is NanayaR)
            {
                switch (ev.SecondaryId)
                {
                    case NanayaR.CueThrowKnife:
                        if (!hidden)
                        {
                            // Exact jo_fbt QY_RFunc013T (L128940-L128948): white-qiquan at caster origin, +100 WC3 u (0.65 m),
                            // facing + 180°, e01F seq[62] (+90° pitch -> vertical ring), scale 1.10.
                            var ringPos = casterWorld + Vector3.up * 0.65f;
                            var ringRot = fwd * Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(-90f, 0f, 0f);
                            var ring = owner.SpawnTimed(MdxAirRing, unit, -1, null, 0.60f,
                                ringPos, ringRot, destroyImmediate: false);
                            if (ring != null) ring.Scale = 1.10f;
                            // Exact jo_fbt QY_RFunc013T (L128952-L128957): K4.mdx +100 WC3 u (0.65 m) forward on ground (Z = 0),
                            // horizontal e000 facing castAngle, scale 1.00.
                            var k4Pos = casterWorld + fwd * Vector3.forward * 0.65f;
                            var k4 = owner.SpawnTimed(MdxKnifeBurstK4, unit, -1, null, 0.70f,
                                k4Pos, fwd, destroyImmediate: false);
                            if (k4 != null) k4.Scale = 1.00f;
                            UnitViews.PlaySound(e, SfxKnifeThrow, 0.86f);
                        }
                        if (own) FollowCamera.Shake(1.10f, 0.14f);
                        break;

                    case NanayaR.CueKnifeHit:
                        if (!hidden)
                        {
                            // Exact jo_fbt QY_R_DuangActions (L129727-L129728): StampedeMissileDeath + QQQQQ on victim chest, scale 1.00.
                            var victimBase = ResolveVictimBaseWorld(owner, unit, ev.Position, cueWorld, -1);
                            var hitPos = victimBase + Vector3.up * 0.90f;
                            var blood = owner.SpawnTimed(MdxStampedeDeath, unit, -1, null, 1.20f, hitPos, fwd, destroyImmediate: false);
                            if (blood != null) blood.Scale = 1.00f;
                            var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 1.05f, hitPos, fwd, destroyImmediate: false);
                            if (spark != null) spark.Scale = 1.00f;
                            owner.PlayPositionalSound(SfxSlashCut, hitPos, unit.TimeScale, unit.Id, 0.80f);
                            owner.PlayPositionalSound(SfxNanayaRImpact, hitPos, unit.TimeScale, unit.Id, 0.78f);
                        }
                        if (own) FollowCamera.Shake(1.25f, 0.09f);
                        break;

                    case NanayaR.CueTeleportHold:
                        {
                            bool victimIsLocal = hasOwnUnit
                                && System.Numerics.Vector2.Distance(lastOwnUnitPos, unit.Position) <= 180f;
                            if (own || victimIsLocal)
                                GameHud.TriggerScreenFlash(new Color(0.88f, 0.05f, 0.05f, 0.32f), new Color(0.20f, 0f, 0f, 0f), 0.26f);
                        }
                        if (!hidden)
                        {
                            if (ev.Position != default)
                            {
                                var toArrival = casterWorld - cueWorld;
                                toArrival.y = 0f;
                                var departRot = toArrival.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(toArrival, Vector3.up) : fwd;
                                // Exact jo_fbt QY_R_DuangActions (L129805-L129812): vertical BBB ring -25 WC3 u (-0.1625 m) back,
                                // +85 WC3 u (0.5525 m) up, e01F seq[62] (+90° pitch), scale 1.50, normal 1.00x speed.
                                var departBurst = owner.SpawnTimed(MdxBurst, unit, -1, null, 1.05f,
                                    cueWorld - departRot * Vector3.forward * 0.1625f + Vector3.up * 0.5525f,
                                    departRot * Quaternion.Euler(-90f, 0f, 0f), destroyImmediate: false);
                                if (departBurst != null) departBurst.Scale = 1.50f;
                                // Exact jo_fbt QY_R_DuangActions (L129816-L129821): chongfeng2 -100 WC3 u (-0.65 m) back on ground (Z = 0),
                                // horizontal e000 facing departRot, scale 1.75, full 1.50 s lifetime.
                                var sonic = owner.SpawnTimed(MdxSonicCone, unit, -1, null, 1.50f,
                                    cueWorld - departRot * Vector3.forward * 0.65f, departRot, destroyImmediate: false);
                                if (sonic != null) sonic.Scale = 1.75f;
                            }
                            if (form == ModelForm.Satsujinki)
                                PlayClipAt(e, unit, "tiaoyuezhanji", 0.18f, 0.52f, 0f, -1f, 0.00f);
                            else if (form == ModelForm.PureNanaya)
                                PlayClipAt(e, unit, "spell_five", 0.00f, 1.00f, 0f, -1f, 0.00f);
                            else
                                PlayClipAt(e, unit, "spell_five", 0.55f, 1.00f, 0f, -1f, 0.00f);
                            UnitViews.PlaySound(e, SfxFlash, 0.78f);
                            UnitViews.PlaySound(e, SfxNanayaRHoldVoice, 0.90f);
                        }
                        if (own) FollowCamera.Shake(1.45f, 0.10f);
                        break;

                    case NanayaR.CueFinisher:
                        {
                            bool victimIsLocal = hasOwnUnit
                                && System.Numerics.Vector2.Distance(lastOwnUnitPos, ev.Position) <= 180f;
                            if (own || victimIsLocal)
                                GameHud.TriggerScreenFlash(new Color(0.95f, 0.04f, 0.04f, 0.42f), new Color(0.15f, 0f, 0f, 0f), 0.18f);
                        }
                        if (!hidden)
                        {
                            var victimBase = ResolveVictimBaseWorld(owner, unit, ev.Position, cueWorld, nanayaRHoldTargetId);
                            nanayaRHoldTargetId = -1;
                            if (form == ModelForm.Satsujinki)
                                PlayClipAt(e, unit, "tiaoyuezhanji", 0.98f, 1.20f, 0.14f, 1.15f, 0.00f);
                            else if (form == ModelForm.PureNanaya)
                                PlayClipAt(e, unit, "spell_five", 0.58f, 1.65f, 0.14f, 1.25f, 0.00f);
                            else
                                PlayClipAt(e, unit, "spell_five", 1.14f, 1.90f, 0.14f, 1.25f, 0.00f);
                            // Exact jo_fbt QY_R_DuangFunc038T (L129335-L129350):
                            // 1) zhanji-blue-shu at victim (X, Y, flyHeight + 235 WC3 u = +1.5275 m), facing AngleBetweenUnits(caster, victim) = fwd,
                            //    e01F seq[31] (R2I(45 * 0.69) -> +45° pitch in fwd vertical plane), scale 0.30, 1.00x speed.
                            var cutPos = victimBase + Vector3.up * 1.5275f;
                            var diagSlash = owner.SpawnTimed(MdxZhanjiBlue, unit, -1, null, 0.40f,
                                cutPos, fwd * Quaternion.Euler(-45f, 0f, 0f), destroyImmediate: false);
                            if (diagSlash != null) diagSlash.Scale = 0.30f;
                            // 2) QQQQQ on victim chest, scale 1.00, full nonLoop playback.
                            var chestPos = victimBase + Vector3.up * 0.90f;
                            var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 1.05f, chestPos, fwd, destroyImmediate: false);
                            if (spark != null) spark.Scale = 1.00f;
                            // 3) kuriyamaq on victim chest, scale 1.00, 1.00x speed, full 1.666 s blood burst playback.
                            var shock = owner.SpawnTimed(MdxKuriyama, unit, -1, null, 1.70f, chestPos, fwd, destroyImmediate: false);
                            if (shock != null) shock.Scale = 1.00f;
                            owner.PlayPositionalSound(SfxFlurryHit, cutPos, unit.TimeScale, unit.Id, 0.90f);
                            UnitViews.PlaySound(e, SfxNanayaRFinishVoice, 0.94f);
                        }
                        else
                        {
                            nanayaRHoldTargetId = -1;
                        }
                        if (own) FollowCamera.Shake(2.40f, 0.16f);
                        break;

                    case NanayaR.CueKnifeMiss:
                        if (!hidden)
                        {
                            e.ActionRemaining = 0f;
                            e.PlayOutRate = -1f;
                        }
                        break;
                }
                return;
            }

            // --- G: Mystic Eyes of Death Perception (glasses off / on / LVL 1 projectile slice) ---
            if (ab is TohnoShikiCombo)
            {
                if (ev.SecondaryId == TohnoShikiCombo.CueGlassesOff)
                {
                    if (own)
                    {
                        mysticEyesPulse = 1f;
                        mysticEyesShockProgress = 0.01f;
                        mysticEyesShockSpeed = 1.65f;
                        GameHud.TriggerScreenFlash(new Color(0.88f, 0.06f, 0.14f, 0.30f), new Color(0.10f, 0f, 0.02f, 0f), 0.22f);
                        FollowCamera.Shake(1.20f, 0.12f);
                    }
                }
                else if (ev.SecondaryId == TohnoShikiCombo.CueGlassesOn)
                {
                    if (own)
                    {
                        mysticEyesPulse = 0f;
                        mysticEyesShockProgress = 0f;
                        GameHud.TriggerScreenFlash(new Color(0.75f, 0.88f, 1.00f, 0.18f), new Color(0f, 0f, 0f, 0f), 0.14f);
                    }
                }
                else if (ev.SecondaryId == TohnoShikiCombo.CueSliceProjectile)
                {
                    if (!hidden)
                    {
                        Vector3 cutPos = ev.Position.LengthSquared() > 1e-4f
                            ? WorldScale.ToWorld(ev.Position) + Vector3.up * 0.88f
                            : casterWorld + fwd * Vector3.forward * 1.15f + Vector3.up * 0.88f;

                        // Clean single Death-Line cut seam (re1.mdx on BaseTohno, crimson re2.mdx on Satsujinki) + YY-GQG slice sound.
                        var cutFx = owner.SpawnTimed(isSajuUnit ? MdxDeathLineCutRed : MdxDeathLineCut, unit, -1, null, 0.32f,
                            cutPos, fwd * Quaternion.Euler(0f, 0f, -28f), destroyImmediate: true);
                        if (cutFx != null) cutFx.Scale = isSajuUnit ? 1.85f : 2.15f;
                        UnitViews.PlaySound(e, SfxDeathLineSlice, 0.90f);
                    }
                    if (own)
                    {
                        mysticEyesPulse = Mathf.Max(mysticEyesPulse, 0.55f);
                        mysticEyesShockProgress = 0.01f;
                        mysticEyesShockSpeed = 2.60f;
                        FollowCamera.Shake(0.55f, 0.06f);
                    }
                }
            }
        }

        static void SpawnCleanSlashArc(
            UnitViews owner,
            Unit unit,
            Vector3 anchorWorld,
            Quaternion fwd,
            float scale,
            Color? tint = null,
            float rate = 2.0f,
            float fwdOffset = 0.81f,
            float upOffset = 0.81f,
            bool useRedSaju = false)
        {
            // Authentic jo_fbt e01H (e_basicstrike_blue.mdx / E048 e_basicstrike_blue_red.mdx) with hard 0.30 s lifetime
            // and PRE2 dust suppressed so only the crisp sweeping crescent renders.
            var slashPos = anchorWorld + fwd * Vector3.forward * fwdOffset + Vector3.up * upOffset;
            var arc = owner.SpawnTimed(useRedSaju ? MdxSlashArcRed : MdxSlashArc, unit, -1, null, 0.30f, slashPos, fwd, destroyImmediate: true);
            if (arc != null)
            {
                arc.Scale = scale;
                if (tint.HasValue)
                    arc.SetTint(tint.Value);
                arc.BindClock(unit.Id, rate);
                arc.TimeScale = rate;
                arc.SetSuppressParticles(true);
            }
        }

        static void SpawnCrossedCoarseBlue(UnitViews owner, Unit unit, Vector3 origin, Quaternion rot, float scale, float duration, bool crimson = false)
        {
            // coarse slash blue.mdx is a flat horizontal quad centered on Z=+27.2 with pivot at X=-445.
            // Shift forward along the slash axis so the beam originates cleanly at Shiki's blade (zero tail behind his back)
            // and spawn a perpendicular crossed plane so it stays full-width from isometric, top-down, and side cameras.
            var beamOrigin = origin + (rot * Vector3.forward) * (CoarseBluePivotForwardMeters * scale);
            float upOffset = CoarseBlueCenterUpMeters * scale;

            var flat = owner.SpawnTimed(MdxCoarseBlue, unit, -1, null, duration, beamOrigin - (rot * Vector3.up) * upOffset, rot, destroyImmediate: true);
            if (flat != null)
            {
                flat.Scale = scale;
                if (crimson) flat.SetHueShift(SajuCrimsonHueShift);
            }

            var rotCross = rot * Quaternion.Euler(0f, 0f, 90f);
            var cross = owner.SpawnTimed(MdxCoarseBlue, unit, -1, null, duration, beamOrigin - (rotCross * Vector3.up) * upOffset, rotCross, destroyImmediate: true);
            if (cross != null)
            {
                cross.Scale = scale;
                if (crimson) cross.SetHueShift(SajuCrimsonHueShift);
            }
        }

        static void SpawnDimensionSlash(UnitViews owner, Unit unit, Vector3 worldCenter, Quaternion rot, float scale, float duration, bool crimson = false)
        {
            var origin = worldCenter - rot * Vector3.up * (DimensionSlashPivotY * scale);
            var fx = owner.SpawnTimed(MdxDimensionSlash, unit, -1, null, duration, origin, rot, destroyImmediate: true);
            if (fx != null)
            {
                fx.Scale = scale;
                if (crimson) fx.SetHueShift(SajuCrimsonHueShift);
            }
        }

        static void SpawnNanayaDashLaunch(
            UnitViews owner,
            Unit unit,
            Vector3 pos,
            Quaternion fwd,
            bool withSonicCone,
            bool withDashCone,
            float scale)
        {
            var ring = owner.SpawnTimed(MdxAirRing, unit, -1, null, 0.30f, pos + Vector3.up * 0.72f, fwd * Quaternion.Euler(-90f, 0f, 0f), destroyImmediate: true);
            if (ring != null) ring.Scale = 0.70f * scale;

            var back = pos - fwd * Vector3.forward * 0.65f + Vector3.up * 0.65f;
            if (withSonicCone)
            {
                var cone = owner.SpawnTimed(MdxSonicCone, unit, -1, null, 0.32f, back, fwd, destroyImmediate: true);
                if (cone != null) cone.Scale = 1.05f * scale;
            }
            if (withDashCone)
            {
                var cf2 = owner.SpawnTimed(MdxDashCone, unit, -1, null, 0.32f, back, fwd, destroyImmediate: true);
                if (cf2 != null) cf2.Scale = 0.50f * scale;
            }
        }

        void StopFlurryLoops(bool destroyImmediate)
        {
            if (tohnoWFlurryFx != null)
            {
                if (tohnoWFlurryFx.IsAlive)
                {
                    if (destroyImmediate) tohnoWFlurryFx.Destroy();
                    else tohnoWFlurryFx.Stop();
                }
                tohnoWFlurryFx = null;
            }
            if (tohnoWFlurryFx2 != null)
            {
                if (tohnoWFlurryFx2.IsAlive)
                {
                    if (destroyImmediate) tohnoWFlurryFx2.Destroy();
                    else tohnoWFlurryFx2.Stop();
                }
                tohnoWFlurryFx2 = null;
            }
            if (nanayaEFlurryFx != null)
            {
                if (nanayaEFlurryFx.IsAlive)
                {
                    if (destroyImmediate) nanayaEFlurryFx.Destroy();
                    else nanayaEFlurryFx.Stop();
                }
                nanayaEFlurryFx = null;
            }
            if (nanayaEFlurryFx2 != null)
            {
                if (nanayaEFlurryFx2.IsAlive)
                {
                    if (destroyImmediate) nanayaEFlurryFx2.Destroy();
                    else nanayaEFlurryFx2.Stop();
                }
                nanayaEFlurryFx2 = null;
            }
            if (nanayaAuraFx != null)
            {
                if (nanayaAuraFx.IsAlive)
                {
                    if (destroyImmediate) nanayaAuraFx.Destroy();
                    else nanayaAuraFx.Stop();
                }
                nanayaAuraFx = null;
            }
        }

        static void SpawnCurrentPoseGhost(
            UnitViews owner,
            UnitViews.Entry e,
            Unit unit,
            int entryIndex,
            Color tint,
            Color glow,
            float alpha,
            float fadeDuration,
            float freezeDuration = 0.04f,
            float fadeDelay = 0.04f)
        {
            if (e.ModelPrefab == null || e.Transform == null) return;
            string clip = !string.IsNullOrEmpty(e.Clip) ? e.Clip : "stand";
            float clipTime = 0f;
            if (e.Animation != null && e.Animation[clip] is AnimationState st)
                clipTime = st.time;
            owner.SpawnIkkiAfterimage(
                e.ModelPrefab,
                e.Transform.position,
                e.Transform.rotation,
                clip,
                clipTime,
                ownerEntryIndex: entryIndex,
                timeScale: unit.TimeScale,
                animRate: 0f,
                freezeDuration: freezeDuration,
                startAlpha: alpha,
                fadeDelay: fadeDelay,
                fadeDuration: fadeDuration,
                tint: tint,
                glow: glow,
                hideWithOwner: true);
        }

        static void SpawnGhost(
            UnitViews owner,
            UnitViews.Entry e,
            Unit unit,
            string clip,
            float clipTime,
            Color tint,
            Color glow,
            float alpha,
            float fadeDuration,
            float freezeDuration = 0.04f,
            float fadeDelay = 0.04f)
        {
            if (e.ModelPrefab == null || e.Transform == null) return;
            owner.SpawnIkkiAfterimage(
                e.ModelPrefab,
                e.Transform.position,
                e.Transform.rotation,
                clip,
                clipTime,
                ownerEntryIndex: -1,
                timeScale: unit.TimeScale,
                animRate: 0f,
                freezeDuration: freezeDuration,
                startAlpha: alpha,
                fadeDelay: fadeDelay,
                fadeDuration: fadeDuration,
                tint: tint,
                glow: glow,
                hideWithOwner: false);
        }

        static Quaternion FacingRot(Unit unit)
        {
            var f = unit.Facing;
            var dir = new Vector3(f.X, 0f, f.Y);
            return dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir, Vector3.up) : Quaternion.identity;
        }

        static void EnsureFrozenPose(UnitViews.Entry e, Unit unit, string clip, float holdTime)
        {
            if (e.Animation == null || !(e.Animation[clip] is AnimationState st)) return;
            bool switching = e.Clip != clip || !e.Animation.IsPlaying(clip);
            if (switching)
            {
                PlayClipAt(e, unit, clip, holdTime, 0f, float.PositiveInfinity, -1f, 0.09f);
                st = e.Animation[clip];
                if (st == null) return;
            }
            st.speed = 0f;
            if (switching || Mathf.Abs(st.time - holdTime) > 0.14f)
            {
                st.time = holdTime;
                e.Bodygroups?.ApplyAt(st.clip, holdTime);
            }
            e.ActionBaseRate = 0f;
        }

        static void EnsureLoopingOrHeldClip(UnitViews.Entry e, Unit unit, string clip, float startTime, float rate)
        {
            if (e.Animation == null || e.Animation[clip] == null) return;
            if (e.Clip != clip || !e.Animation.IsPlaying(clip))
            {
                PlayClipAt(e, unit, clip, startTime, rate, float.PositiveInfinity, -1f, 0.09f);
            }
            else if (e.Animation[clip] is AnimationState st)
            {
                st.speed = rate * unit.TimeScale;
                e.ActionBaseRate = rate;
            }
        }

        static void ContinueOrPlayClip(
            UnitViews.Entry e,
            Unit unit,
            string clip,
            float fallbackStartTime,
            float rate,
            float holdSeconds,
            float playOutRate,
            float fadeIn)
        {
            if (e.Animation == null || !(e.Animation[clip] is AnimationState st)) return;
            if (e.Clip == clip && e.Animation.IsPlaying(clip))
            {
                if (st.time < fallbackStartTime - 0.15f && st.length > fallbackStartTime)
                {
                    st.time = fallbackStartTime;
                    e.Bodygroups?.ApplyAt(st.clip, st.time);
                }
                st.speed = rate * unit.TimeScale;
                e.ActionBaseRate = rate;
                e.ActionRemaining = holdSeconds;
                e.PlayOutRate = playOutRate;
                return;
            }
            PlayClipAt(e, unit, clip, fallbackStartTime, rate, holdSeconds, playOutRate, fadeIn);
        }

        internal static void PlayClipAt(
            UnitViews.Entry e,
            Unit unit,
            string preferredClip,
            float startTime,
            float rate,
            float holdSeconds,
            float playOutRate,
            float fadeIn,
            string fallbackClip = null,
            WrapMode wrap = WrapMode.Default)
        {
            if (e.Animation == null) return;
            string clip = e.Animation[preferredClip] != null ? preferredClip
                : (!string.IsNullOrEmpty(fallbackClip) && e.Animation[fallbackClip] != null ? fallbackClip : null);
            if (clip == null) return;

            if (fadeIn <= 0.001f)
            {
                e.PlayOutRate = -1f;
                e.ActionIgnoresStun = false;
                e.ActionIgnoresInterrupt = false;
                e.Animation.Play(clip, PlayMode.StopAll);
                if (e.Animation[clip] is AnimationState state)
                {
                    if (wrap != WrapMode.Default)
                        state.wrapMode = wrap;
                    state.speed = rate * unit.TimeScale;
                    state.time = (startTime > 0f && clip == preferredClip && state.length > startTime) ? startTime : 0f;
                    e.Bodygroups?.ApplyAt(state.clip, state.time);
                }
                e.Animation.Sample();
                e.Clip = clip;
                e.ActionBaseRate = rate;
                e.ActionRemaining = holdSeconds;
                e.PlayOutRate = playOutRate;
                return;
            }

            if (UnitViews.PlayFromStart(e, clip, rate * unit.TimeScale, unit.TimeScale, fadeIn))
            {
                if (e.Animation[clip] is AnimationState state)
                {
                    if (wrap != WrapMode.Default)
                        state.wrapMode = wrap;
                    if (startTime > 0f && clip == preferredClip && state.length > startTime)
                    {
                        state.time = startTime;
                        e.Bodygroups?.ApplyAt(state.clip, state.time);
                    }
                }
                e.ActionBaseRate = rate;
                e.ActionRemaining = holdSeconds;
                e.PlayOutRate = playOutRate;
            }
        }

        void UpdateNanayaKnives(UnitViews owner, Simulation drawnWorld, Unit unit, UnitViews.Entry e)
        {
            if (drawnWorld == null || unit == null)
            {
                ClearKnives(spawnEndBurst: false, owner, unit);
                return;
            }

            int nanayaWIndex = -1;
            int nanayaRIndex = -1;
            var abs = unit.Abilities;
            for (int i = 0; i < abs.Count; i++)
            {
                if (abs[i] is NanayaW) nanayaWIndex = i;
                else if (abs[i] is NanayaR) nanayaRIndex = i;
            }

            staleKnives.Clear();
            foreach (var kv in activeKnives)
                staleKnives.Add(kv.Key);

            if (nanayaWIndex >= 0 || nanayaRIndex >= 0)
            {
                var projs = drawnWorld.Projectiles;
                for (int i = 0; i < projs.Count; i++)
                {
                    var p = projs[i];
                    if (p.SourceId != unit.Id || (p.AbilityIndex != nanayaWIndex && p.AbilityIndex != nanayaRIndex)) continue;

                    staleKnives.Remove(p.Id);
                    bool visible = !e.HiddenByFog;
                    if (!visible && FogOfWarView.TrySampleSimPointVisible(p.Position, out bool fogVis))
                        visible = fogVis;

                    var pos = WorldScale.ToWorld(p.Position);
                    var fwd = new Vector3(p.Direction.X, 0f, p.Direction.Y);
                    var rot = fwd.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(fwd, Vector3.up) : Quaternion.identity;

                    if (!activeKnives.TryGetValue(p.Id, out var kv) || kv.Anchor == null)
                    {
                        bool isWKnife = p.AbilityIndex == nanayaWIndex;
                        float startExtraH = p.AbilityIndex == nanayaRIndex
                            ? Mathf.Max(0f, drawnWorld.UnitHeight(unit) * WorldScale.MetersPerUnit)
                            : 0f;
                        // Exact jo_fbt QY_WFunc019T (L127016-L127040): NanayaW knife spawns at +300u (+1.95m), scale 2.00,
                        // pitched 10° downward and descending linearly to Z=0 over its travel range.
                        float baseY = isWKnife ? 1.95f : (KnifeHeightMeters + startExtraH);
                        var spawnPos = pos + Vector3.up * baseY;
                        var spawnRot = isWKnife ? rot * Quaternion.Euler(10f, 0f, 0f) : rot;
                        var anchor = new GameObject("NanayaKnifeAnchor").transform;
                        anchor.SetPositionAndRotation(spawnPos, spawnRot);
                        VfxPlayer.Effect knifeFx = null;
                        if (visible)
                        {
                            knifeFx = VfxPlayer.Play(MdxShikiKnife, spawnPos, spawnRot);
                            if (knifeFx != null)
                            {
                                knifeFx.BindClock(unit.Id);
                                knifeFx.Attachment = anchor;
                                knifeFx.Scale = 2.00f;
                            }
                        }
                        kv = new KnifeVisual
                        {
                            Anchor = anchor,
                            KnifeFx = knifeFx,
                            LastPos = spawnPos,
                            OriginWorld = pos,
                            StartExtraHeight = startExtraH,
                            IsNanayaW = isWKnife,
                            TotalDistanceMeters = Mathf.Max(1.0f, p.Distance * WorldScale.MetersPerUnit),
                        };
                        activeKnives[p.Id] = kv;
                    }

                    var finalRot = rot;
                    if (kv.IsNanayaW)
                    {
                        float flown = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(kv.OriginWorld.x, kv.OriginWorld.z));
                        float descU = Mathf.Clamp01(flown / Mathf.Max(1.0f, kv.TotalDistanceMeters));
                        pos.y += Mathf.Lerp(1.95f, 0.08f, descU);
                        finalRot = rot * Quaternion.Euler(10f, 0f, 0f);
                    }
                    else
                    {
                        float extraH = 0f;
                        if (kv.StartExtraHeight > 0.05f)
                        {
                            float flown = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(kv.OriginWorld.x, kv.OriginWorld.z));
                            float descU = Mathf.Clamp01(flown / 3.8f);
                            extraH = kv.StartExtraHeight * (1f - descU);
                            if (descU < 0.99f)
                            {
                                float pitchDown = Mathf.Clamp(Mathf.Atan2(kv.StartExtraHeight, 3.8f) * Mathf.Rad2Deg * (1f - descU * 0.5f), 0f, 38f);
                                finalRot = rot * Quaternion.Euler(pitchDown, 0f, 0f);
                            }
                        }
                        pos.y += KnifeHeightMeters + extraH;
                    }

                    if (visible)
                    {
                        kv.Anchor.SetPositionAndRotation(pos, finalRot);
                        kv.LastPos = pos;
                        if (kv.KnifeFx != null) kv.KnifeFx.Hidden = false;
                        activeKnives[p.Id] = kv;
                    }
                    else if (kv.KnifeFx != null)
                    {
                        kv.KnifeFx.Hidden = true;
                    }
                }
            }

            for (int i = 0; i < staleKnives.Count; i++)
            {
                int id = staleKnives[i];
                if (activeKnives.TryGetValue(id, out var kv))
                {
                    if (kv.KnifeFx != null && kv.KnifeFx.IsAlive)
                        kv.KnifeFx.Stop();
                    if (kv.Anchor != null)
                        VfxPlayer.DestroySafe(kv.Anchor.gameObject);
                    activeKnives.Remove(id);
                }
            }
            staleKnives.Clear();
        }

        void ClearKnives(bool spawnEndBurst, UnitViews owner, Unit unit)
        {
            foreach (var kv in activeKnives)
            {
                if (kv.Value.KnifeFx != null && kv.Value.KnifeFx.IsAlive)
                    kv.Value.KnifeFx.Destroy();
                if (kv.Value.Anchor != null)
                    VfxPlayer.DestroySafe(kv.Value.Anchor.gameObject);
            }
            activeKnives.Clear();
            staleKnives.Clear();
        }

        public bool SnapsTurn(Unit unit) =>
            unit != null && (unit.Casting is NanayaR || unit.Casting is NanayaQ || unit.Casting is NanayaQ2 || unit.Casting is TohnoShikiQ
                || unit.Casting is NanayaCombo
                || unit.Casting is TrueTohnoCombo
                || unit.Casting is PureNanayaCombo
                || (NanayaCombo.Of(unit)?.Active == true)
                || (TrueTohnoCombo.Of(unit)?.Active == true)
                || (PureNanayaCombo.Of(unit)?.IsCutsceneStage == true)
                || (SatsujinkiF.Of(unit) is SatsujinkiF sf && sf.Phase != SatsujinkiFPhase.None)
                || (NanayaF.Of(unit) is NanayaF nf && nf.IsActive)
                || (NanayaQ2.Of(unit) is NanayaQ2 nq2 && nq2.IsActive)
                || (NanayaE2.Of(unit) is NanayaE2 ne2 && ne2.IsActive)
                || (NanayaR.Of(unit) is NanayaR nr && nr.Phase != NanayaRPhase.None)
                || (NanayaW.Of(unit) is NanayaW nw && nw.Phase != NanayaWPhase.None));

        public string ResolveIdleClip(Simulation world, Unit unit, Animation anim)
        {
            if (anim == null) return "stand";
            if (TohnoShikiD.IsSatsujinki(unit) && anim["stand_ready"] != null)
                return "stand_ready";
            if (TohnoShikiCombo.IsActive(unit) && anim["stand_alternate"] != null)
                return "stand_alternate";
            return anim["stand"] != null ? "stand" : null;
        }

        public string ResolveWalkClip(Simulation world, Unit unit, Animation anim, out float speedMult)
        {
            float moveSpeed = unit != null ? unit.CurrentMoveSpeed : 340f;
            speedMult = Mathf.Clamp(moveSpeed / 340f, 0.75f, 1.6f);
            if (anim == null) return null;
            // On tohno_saju.fbx, walk_alternate is non-looping (ClampForever); always use looping walk on Satsujinki.
            if (DetectModelForm(anim) == ModelForm.BaseTohno && TohnoShikiCombo.IsActive(unit) && anim["walk_alternate"] != null)
                return "walk_alternate";
            return anim["walk"] != null ? "walk" : null;
        }

        public bool TryResolveBasicAttackAnim(Unit unit, Animation anim, bool toggle, out string clip, out float rate, out float duration)
        {
            clip = null;
            rate = 1.65f;
            duration = 0.56f;
            if (anim == null) return false;

            if (anim["attack"] != null && anim["spell_slam"] != null)
            {
                if (toggle)
                {
                    clip = "attack";
                    rate = 1.65f;
                }
                else
                {
                    clip = "spell_slam";
                    rate = 1.85f;
                }
                return true;
            }
            if (anim["attack"] != null)
            {
                clip = "attack";
                return true;
            }
            if (anim["attack_1"] != null)
            {
                clip = toggle && anim["attack_2"] != null ? "attack_2" : "attack_1";
                rate = 1.65f;
                return true;
            }
            return false;
        }

        static Vector3 ResolveVictimBaseWorld(UnitViews owner, Unit caster, System.Numerics.Vector2 evSimPos, Vector3 cueWorld, int preferredTargetId)
        {
            if (owner == null) return cueWorld;
            if (preferredTargetId >= 0)
            {
                var prefTf = owner.Drawn(preferredTargetId, out _);
                if (prefTf != null)
                {
                    float dx = prefTf.position.x - cueWorld.x;
                    float dz = prefTf.position.z - cueWorld.z;
                    if (dx * dx + dz * dz <= 6.25f)
                        return prefTf.position;
                }
            }
            var world = owner.ActiveWorld;
            if (world != null && evSimPos != default)
            {
                Unit best = null;
                float bestSq = 160f * 160f;
                var units = world.Units;
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (u == null || u == caster || (caster != null && u.Team == caster.Team)) continue;
                    float dSq = System.Numerics.Vector2.DistanceSquared(u.Position, evSimPos);
                    if (dSq < bestSq)
                    {
                        bestSq = dSq;
                        best = u;
                    }
                }
                if (best != null)
                {
                    var tf = owner.Drawn(best.Id, out _);
                    if (tf != null) return tf.position;
                    float h = world.UnitHeight(best) * WorldScale.MetersPerUnit;
                    if (h > 0.01f) return cueWorld + Vector3.up * h;
                }
            }
            return cueWorld;
        }
    }
}
