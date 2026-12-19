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
        const string MdxZhanjiBlue = "war3mapimported/zhanji-blue-shu.mdx";  // QY_R 30-stack finisher diagonal slash (L129344)
        const string MdxKuriyama = "war3mapimported/kuriyamaq.mdx";          // QY_R 30-stack finisher shockwave burst (L129350)
        const string MdxNanayaAura = "war3mapimported/wos_1baise_4p1.mdx";   // Rising purple stance aura in Nanaya form
        const string MdxDeathLineCut = "war3mapimported/re1.mdx";            // YY_G projectile Death-Line slice (L53387)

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
        static readonly Color NanayaGhostTint = new Color(0.90f, 0.92f, 0.98f, 1f);
        static readonly Color NanayaGhostGlow = new Color(0.16f, 0.20f, 0.34f, 1f);
        static readonly Color NanayaAuraTint = new Color(0.76f, 0.32f, 1.00f, 0.85f);
        static readonly Color NanayaSlashTint = new Color(1.00f, 0.15f, 1.00f, 1.00f);

        const float KnifeHeightMeters = 1.05f;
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
        }

        readonly Dictionary<int, KnifeVisual> activeKnives = new Dictionary<int, KnifeVisual>(2);
        readonly List<int> staleKnives = new List<int>(2);

        VfxPlayer.Effect tohnoWFlurryFx;
        VfxPlayer.Effect tohnoWFlurryFx2;
        VfxPlayer.Effect nanayaEFlurryFx;
        VfxPlayer.Effect nanayaEFlurryFx2;
        VfxPlayer.Effect nanayaAuraFx;

        readonly NanayaG4ComboView nanayaG4 = new NanayaG4ComboView();

        bool afterimagesPrewarmed;
        int wSoundTick;
        int qVoiceToggle;
        int wVoiceToggle;
        int rSlashCounter;
        int rWindupGhostCount;
        float ghostTimer;
        bool wasDashActive;
        int lastDashAbilityIndex = -1;
        bool wasNanayaQPassThrough;
        bool wasNanayaWPassDash;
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
        Transform cachedGeosetsRoot;
        Renderer geosetGlassesOn;
        Renderer geosetGlassesOff;
        Renderer geosetGlassesProp;

        public bool PreserveAcrossModelSwap => true;
        public bool HidesUnitMesh => nanayaG4.HidesCasterMesh;
        public bool IsComboMusicActive => nanayaG4.IsComboMusicActive;
        public bool TryGetDissolveVisual(Unit unit, out float alpha, out Color tint) => nanayaG4.TryGetCasterAlpha(out alpha, out tint);

        public GameObject ResolveModelPrefab(UnitViews owner, Simulation world, Unit unit)
        {
            if (unit != null && (NanayaCombo.Of(unit)?.Active == true || unit.Casting is NanayaCombo))
                return owner.ResolveTohnoShikiModel(1);
            return null;
        }

        public void OnModelSwapped(UnitViews owner, UnitViews.Entry prev, UnitViews.Entry next)
        {
            cachedGeosetsRoot = null;
            geosetGlassesOn = null;
            geosetGlassesOff = null;
            geosetGlassesProp = null;
            forceGlassesOffThisFrame = false;
            forceGlassesOnThisFrame = false;
            afterimagesPrewarmed = false;
            nanayaG4.OnModelSwapped(owner, prev, next);
        }

        public void OnPauseChanged(UnitViews owner, UnitViews.Entry e, bool paused)
        {
            nanayaG4.OnPauseChanged(paused);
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
                wasNanayaQPassThrough = false;
                wasNanayaWPassDash = false;
                hasOwnUnit = false;
                forceGlassesOffThisFrame = false;
                forceGlassesOnThisFrame = false;
                ClearMysticEyesIfOwned();
                ClearKnives(spawnEndBurst: false, null, null);
                StopFlurryLoops(destroyImmediate: true);
                nanayaG4.Reset(destroyImmediate: true);
            }
        }

        public void Cleanup(UnitViews owner, UnitViews.Entry e, int entryIndex, bool dropTimed)
        {
            wSoundTick = 0;
            rSlashCounter = 0;
            rWindupGhostCount = 0;
            ghostTimer = 0f;
            wasDashActive = false;
            lastDashAbilityIndex = -1;
            wasNanayaQPassThrough = false;
            wasNanayaWPassDash = false;
            hasOwnUnit = false;
            forceGlassesOffThisFrame = false;
            forceGlassesOnThisFrame = false;
            cachedGeosetsRoot = null;
            geosetGlassesOn = null;
            geosetGlassesOff = null;
            geosetGlassesProp = null;
            ClearMysticEyesIfOwned();
            ClearKnives(spawnEndBurst: false, owner, null);
            StopFlurryLoops(destroyImmediate: true);
            nanayaG4.Reset(destroyImmediate: true);
        }

        public void OnLateUpdate(UnitViews owner, UnitViews.Entry e, int entryIndex)
        {
            nanayaG4.OnLateUpdate(owner, e, entryIndex);
            if ((!forceGlassesOffThisFrame && !forceGlassesOnThisFrame) || e == null || e.MeshHidden || e.Transform == null)
                return;
            EnsureGeosetRenderers(e.Transform);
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

        void EnsureGeosetRenderers(Transform root)
        {
            if (cachedGeosetsRoot == root) return;
            cachedGeosetsRoot = root;
            geosetGlassesOn = null;
            geosetGlassesOff = null;
            geosetGlassesProp = null;
            if (root == null) return;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                if (r.name == "Geoset_2") geosetGlassesOn = r;
                else if (r.name == "Geoset_4") geosetGlassesOff = r;
                else if (r.name == "Geoset_5") geosetGlassesProp = r;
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
            if (ab is TohnoShikiQ)
            {
                // Exact jo_fbt YY_Q (L53541): YY-Q.mp3 fires immediately on cast start (t = 0.00 s), not delayed until dash launch.
                UnitViews.PlaySound(e, SfxQCast, 0.88f);
            }
            else if (ab is TohnoShikiE eAb)
            {
                // Short 0.10 s cast starts [11] spell_channel_one coiled windup earlier (0.35 s) so the delayed LaunchWindup
                // flows smoothly into the upward kick at CueLaunch without snapping.
                PlayClipAt(e, unit, "spell_channel_one", 0.35f, 1.60f, eAb.CastTimeFor(unit) + eAb.LaunchWindupDuration + 0.08f, -1f, 0.08f);
            }
            else if (ab is NanayaQ)
            {
                // Exact jo_fbt QY_Q (L125753-L125782): Nanaya voice cue on cast windup (QY_YX_Q1 / Q3 / Q4).
                int pick = qVoiceToggle++ % 3;
                string voice = pick == 0 ? SfxNanayaQVoice1 : (pick == 1 ? SfxNanayaQVoice2 : SfxNanayaQVoice3);
                UnitViews.PlaySound(e, voice, 0.88f);
            }
            else if (ab is TohnoShikiCombo comboAb)
            {
                PlayClipAt(e, unit, "morph", 0f, 2.50f, comboAb.CastTimeFor(unit) + 0.08f, -1f, 0.08f);
                UnitViews.PlaySound(e, SfxRWindup, 0.85f);
            }
        }

        public void OnCastExecute(UnitViews owner, UnitViews.Entry e, Unit unit, int abilityIndex, bool hidden)
        {
            if (unit == null || !unit.IsAlive || (uint)abilityIndex >= (uint)unit.Abilities.Count)
                return;

            var ab = unit.Abilities[abilityIndex];
            var fwd = FacingRot(unit);
            var pos = e.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);

            // YY_D (L56951, L56957): play YY-D.mp3 right as LaunchWindup engages (never on an interrupted 0.10 s cast).
            if (ab is TohnoShikiE teExec && teExec.Phase == TohnoEPhase.LaunchWindup && !hidden)
            {
                ContinueOrPlayClip(e, unit, "spell_channel_one", 0.52f, 1.65f, teExec.LaunchWindupDuration + 0.08f, -1f, 0.06f);
                UnitViews.PlaySound(e, SfxELaunchVoice, 0.88f);
                return;
            }

            // YY_Q (L53440..L53465): freeze [1] attack cleanly at 0.32 s lunge + ground k3.mdx & coaxial vertical qi1.mdx behind launch.
            if (ab is TohnoShikiQ && unit.Dash != null)
            {
                if (!hidden)
                {
                    EnsureFrozenPose(e, unit, "attack", 0.32f);
                    e.ActionRemaining = 0f;
                    e.PlayOutRate = -1f;
                    var back = pos - fwd * Vector3.forward * 1.15f;
                    var k3 = owner.SpawnTimed(MdxKickBurst, unit, -1, null, 0.30f, back + Vector3.up * 0.06f, fwd, destroyImmediate: true);
                    k3?.SetUniformScale(1.60f);
                    var qi = owner.SpawnTimed(MdxAirQi, unit, -1, null, 0.30f, back + Vector3.up * 0.55f, fwd * Quaternion.Euler(-90f, 0f, 0f), destroyImmediate: true);
                    qi?.SetUniformScale(0.55f);
                }
                return;
            }

            // YY_W (L54125, L54131): [6] spell_two @ 1.00x rapid knife flurry + authentic YY-W.mp3 cast sound.
            if (ab is TohnoShikiW && !hidden)
            {
                wSoundTick = 0;
                ContinueOrPlayClip(e, unit, "spell_two", 0f, 1.00f, float.PositiveInfinity, -1f, 0.10f);
                UnitViews.PlaySound(e, SfxFlurryCast, 0.90f);
                return;
            }

            // QY_Q (L125634..L125670): [8] spell_four frozen cleanly at 0.36 s dash lunge + white-qiquan + chongfeng2 + LTL-SC.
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
                wasNanayaQPassThrough = false;
                wasNanayaWPassDash = false;
                forceGlassesOffThisFrame = false;
                forceGlassesOnThisFrame = false;
                if (ownHeroUnit) ClearMysticEyesIfOwned();
                StopFlurryLoops(destroyImmediate: false);
                nanayaG4.Reset(destroyImmediate: false);
                return false;
            }

            if (nanayaG4.Step(owner, e, entryIndex, drawnWorld, unit, hidden, ownHeroUnit))
            {
                forceGlassesOffThisFrame = false;
                forceGlassesOnThisFrame = false;
                if (ownHeroUnit) ClearMysticEyesIfOwned();
                StopFlurryLoops(destroyImmediate: false);
                return true;
            }

            var mysticMod = TohnoMysticEyesModifier.Of(unit);
            bool mysticActive = mysticMod != null && mysticMod.Active;
            bool castingGlassesOff = unit.Casting is TohnoShikiCombo;
            var nrForGlasses = NanayaR.Of(unit);
            bool inNanayaRThrow = unit.Casting is NanayaR || (nrForGlasses != null && nrForGlasses.Phase == NanayaRPhase.KnifeFlight);
            forceGlassesOffThisFrame = mysticActive && !castingGlassesOff;
            forceGlassesOnThisFrame = !mysticActive && !castingGlassesOff && (inNanayaRThrow || e.Clip == "spell_slam");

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
                    // (~0.50 -> 0.83 s @ 1.15x, glasses intact) via PlayOutRate so movement cancels cleanly with zero knee-slide.
                    if (e.Animation != null && e.Clip == "spell_four" && e.Animation["spell_four"] is AnimationState qFinSt)
                        qFinSt.speed = 1.15f * unit.TimeScale;
                    e.ActionBaseRate = 1.15f;
                    e.ActionRemaining = 0.08f;
                    e.PlayOutRate = 1.15f;
                }
                else if (endedAb is NanayaQ)
                {
                    e.ActionRemaining = 0f;
                    e.PlayOutRate = -1f;
                }
                else if (endedAb is NanayaW && wasNanayaWPassDash && !hidden && !unit.IsStunned)
                {
                    // Exact jo_fbt QY_W2_Duang5 (L127660-L127687): slow attack_1 to 1.00x + magenta crescent slash (e01H, scale 2.65, 1.75x, 0.30 s)!
                    var finFwd = FacingRot(unit);
                    var finBase = e.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
                    SpawnCleanSlashArc(owner, unit, finBase, finFwd, 2.65f, NanayaSlashTint, rate: 1.75f, fwdOffset: 0.52f, upOffset: 0.81f);
                    if (e.Animation != null && e.Clip == "attack_1" && e.Animation["attack_1"] is AnimationState finSt)
                        finSt.speed = 1.00f * unit.TimeScale;
                    e.ActionBaseRate = 1.00f;
                    e.ActionRemaining = 0.12f;
                    e.PlayOutRate = 1.00f;
                }
                else if (endedAb is NanayaW && !wasNanayaWPassDash && !hidden && !unit.IsStunned)
                {
                    // Exact jo_fbt QY_W_Duang (L127222): subtle landing dust burst bbb.mdx on backflip touchdown + smooth somersault landing.
                    var landPos = e.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
                    var landBurst = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.30f, landPos + Vector3.up * 0.08f, Quaternion.identity, destroyImmediate: true);
                    if (landBurst != null)
                    {
                        landBurst.SetUniformScale(0.55f);
                        landBurst.BindClock(unit.Id, 2.60f);
                        landBurst.TimeScale = 2.60f;
                    }
                    e.ActionRemaining = 0.04f;
                    e.PlayOutRate = 1.60f;
                }
                else if ((endedAb is TohnoShikiQ || endedAb is NanayaQ || endedAb is NanayaW || endedAb is NanayaE)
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
            wasNanayaWPassDash = dashNow && (uint)dashIdx < (uint)unit.Abilities.Count
                && unit.Abilities[dashIdx] is NanayaW nwTrack && nwTrack.Phase == NanayaWPhase.PassDash;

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
                    EnsureFrozenPose(e, unit, "attack", 0.32f);
                    e.ActionRemaining = 0f;
                }
                else if (dashAb is NanayaQ nq)
                {
                    acting = true;
                    e.ActionRemaining = 0f;
                    e.PlayOutRate = -1f;
                    // Exact jo_fbt QY_Q (L125636, L126050): freeze crouched spell_four @ 0.36 s during homing dash,
                    // then unfreeze @ 1.15x during pass-through so the same clip flows cleanly through the slash!
                    if (nq.PassThroughActive)
                        EnsureLoopingOrHeldClip(e, unit, "spell_four", 0.36f, 1.15f);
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
                        EnsureLoopingOrHeldClip(e, unit, "spell_channel_two", 0.10f, 2.25f);
                        e.ActionRemaining = 0f;
                        if (!hidden && ghostTimer <= 0f)
                        {
                            // Exact jo_fbt QY_W Ghost_Pak (L127136): dense crisp white afterimage trail during backflip.
                            ghostTimer = 0.035f;
                            SpawnCurrentPoseGhost(owner, e, unit, entryIndex, NanayaGhostTint, NanayaGhostGlow, 0.42f, 0.22f);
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

            // Nanaya stance indicator: sleek rising violet energy aura (idle & walk stay regular Tohno stand/walk).
            UnitViews.SyncLoopEffect(ref nanayaAuraFx, !hidden && TohnoShikiD.IsNanayaStance(unit),
                MdxNanayaAura, unit.Id, casterPos + Vector3.up * 0.08f, fwd, destroyOnEnd: false,
                onSpawn: fx =>
                {
                    fx.SetUniformScale(0.78f);
                    fx.SetTint(NanayaAuraTint);
                });

            // Tohno W (exact jo_fbt YY_W L54135-L54158): dual stacked ShikinDG.mdx at WC3 scale 2.25,
            // anchored 20 WC3 u (+0.13 m) forward and 30 WC3 u (+0.20 m) up.
            var tw = TohnoShikiW.Of(unit);
            bool twFlurryActive = tw != null && tw.Active;
            bool twFlurryFxOn = !hidden && twFlurryActive && tw.SlashesDone < tw.SlashCount;
            var twFxPos = casterPos + fwd * Vector3.forward * 0.13f + Vector3.up * 0.20f;
            UnitViews.SyncLoopEffect(ref tohnoWFlurryFx, twFlurryFxOn,
                MdxTohnoFlurry, unit.Id, twFxPos, fwd, destroyOnEnd: false,
                onSpawn: fx => fx.SetUniformScale(2.25f));
            UnitViews.SyncLoopEffect(ref tohnoWFlurryFx2, twFlurryFxOn,
                MdxTohnoFlurry, unit.Id, twFxPos, fwd, destroyOnEnd: false,
                onSpawn: fx => fx.SetUniformScale(2.25f));
            if (twFlurryActive)
            {
                acting = true;
                if (tw.SlashesDone < tw.SlashCount)
                    EnsureLoopingOrHeldClip(e, unit, "spell_two", 0f, 1.00f);
            }

            // Tohno E: keep animation uninterrupted across WaitingPeak, AirWindup, Slamming, and normal Falling.
            if (TohnoShikiE.Of(unit) is TohnoShikiE te && te.Phase != TohnoEPhase.None)
            {
                if (!(te.Phase == TohnoEPhase.Falling && te.InterruptedFall))
                    acting = true;
            }

            // Tohno R (exact jo_fbt YY_F 'E01E' sequence):
            //   Windup   -> [20] birth @ 0.50x + white ghosts (L58284, L58144)
            //   Leaping  -> [33] spell_three_alternate @ 1.00x + white ghosts (L58175, L58198)
            //   Slashing -> [35] spell_ready_alternate @ 1.00x (L57844)
            if (TohnoShikiR.Of(unit) is TohnoShikiR tr && tr.Phase != TohnoRPhase.None)
            {
                acting = true;
                if (tr.Phase == TohnoRPhase.Windup)
                {
                    EnsureLoopingOrHeldClip(e, unit, "birth", 0f, 0.50f);
                    if (!hidden && ghostTimer <= 0f && rWindupGhostCount < 7)
                    {
                        // Exact jo_fbt YY_F (L58135-L58158): 7 white afterimages every 0.10 s during the 0.66 s windup,
                        // each playing [20] birth faster (accelerating forward in time for 0.10 s, then freezing at alpha 0.32).
                        rWindupGhostCount++;
                        ghostTimer = 0.10f;
                        if (e.ModelPrefab != null && e.Transform != null)
                        {
                            float ghostRate = 0.60f + (rWindupGhostCount - 1) * 0.45f;
                            owner.SpawnIkkiAfterimage(
                                e.ModelPrefab,
                                e.Transform.position,
                                e.Transform.rotation,
                                "birth",
                                0f,
                                ownerEntryIndex: entryIndex,
                                timeScale: unit.TimeScale,
                                animRate: ghostRate,
                                freezeDuration: 0.10f,
                                startAlpha: 0.32f,
                                fadeDelay: 0.30f,
                                fadeDuration: 0.24f,
                                tint: TohnoGhostTint,
                                glow: TohnoGhostGlow,
                                hideWithOwner: true);
                        }
                    }
                }
                else if (tr.Phase == TohnoRPhase.Leaping)
                {
                    EnsureLoopingOrHeldClip(e, unit, "spell_three_alternate", 0f, 1.00f);
                    if (!hidden && ghostTimer <= 0f)
                    {
                        // Exact jo_fbt Ghost_Pak (L58188-L58213): crisp white leaping ghosts (alpha 0.49, 0.06 s hold, 0.32 s fade).
                        ghostTimer = 0.12f;
                        if (e.ModelPrefab != null && e.Transform != null)
                        {
                            float clipTime = e.Animation != null && e.Animation["spell_three_alternate"] is AnimationState st ? st.time : 0f;
                            owner.SpawnIkkiAfterimage(
                                e.ModelPrefab,
                                e.Transform.position,
                                e.Transform.rotation,
                                "spell_three_alternate",
                                clipTime,
                                ownerEntryIndex: entryIndex,
                                timeScale: unit.TimeScale,
                                animRate: 0f,
                                freezeDuration: 0.06f,
                                startAlpha: 0.49f,
                                fadeDelay: 0.06f,
                                fadeDuration: 0.32f,
                                tint: TohnoGhostTint,
                                glow: TohnoGhostGlow,
                                hideWithOwner: true);
                        }
                    }
                }
                else if (tr.Phase == TohnoRPhase.Slashing)
                {
                    EnsureLoopingOrHeldClip(e, unit, "spell_ready_alternate", 0f, 1.00f);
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

            // Nanaya R (exact 1:1 jo_fbt qiye1.mdx QY_R 30-stack staging on toono_shiki2.fbx):
            //   Toono shiki2.mdx [9] spell_five (15333..17000 ms) contains qiye1.mdx's exact [9] spell_five (15880..17000 ms)
            //   starting at +0.55 s:
            //   - KnifeFlight: gentle slow carry-through of spell_slam (0.56..0.68 s @ 0.25x, clamped before horizontal float)
            //   - Hold 0.00..0.08 s: spell_five 0.55 -> 0.63 s @ 1.00x (vaults upside-down directly onto victim's head)
            //   - Hold 0.08..0.94 s: spell_five 0.63 -> 1.09 s @ 0.54x (slow-motion one-hand aerial hold, clamped <= 1.11 s)
            //   - ActionRemaining stays 0 while StepHeroView owns the phase so any miss/stun/blink-break cleanly CrossFades out.
            var nrActive = NanayaR.Of(unit);
            if (nrActive != null && nrActive.Phase != NanayaRPhase.None)
            {
                acting = true;
                e.ActionRemaining = 0f;
                e.PlayOutRate = -1f;
                if (nrActive.Phase == NanayaRPhase.KnifeFlight)
                {
                    if (e.Animation != null && e.Animation["spell_slam"] is AnimationState slamSt
                        && e.Clip == "spell_slam" && e.Animation.IsPlaying("spell_slam") && slamSt.time < 0.68f)
                    {
                        slamSt.speed = 0.25f * unit.TimeScale;
                        e.ActionBaseRate = 0.25f;
                    }
                    else
                    {
                        EnsureFrozenPose(e, unit, "spell_slam", 0.68f);
                        e.ActionRemaining = 0f;
                    }
                }
                else if (nrActive.Phase == NanayaRPhase.Hold)
                {
                    // Exact jo_fbt QY_R_Duang (L129288-L129292): 0.00..0.08 s @ 1.00x (0.55 -> 0.63 s), then 0.50x (0.63 -> 1.06 s).
                    float holdRate = nrActive.HoldTimer >= 0.08f ? 0.50f : 1.00f;
                    if (e.Animation != null && e.Animation["spell_five"] is AnimationState fiveSt)
                    {
                        if (e.Clip != "spell_five" || !e.Animation.IsPlaying("spell_five"))
                        {
                            float expectedTime = nrActive.HoldTimer <= 0.08f
                                ? 0.55f + nrActive.HoldTimer
                                : Mathf.Min(1.08f, 0.63f + (nrActive.HoldTimer - 0.08f) * 0.50f);
                            PlayClipAt(e, unit, "spell_five", expectedTime, holdRate, 0f, -1f, 0.00f);
                        }
                        else if (fiveSt.time >= 1.08f)
                        {
                            fiveSt.time = 1.08f;
                            fiveSt.speed = 0f;
                            e.ActionBaseRate = 0f;
                        }
                        else
                        {
                            fiveSt.speed = holdRate * unit.TimeScale;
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
                onSpawn: fx => fx.SetUniformScale(2.25f));
            UnitViews.SyncLoopEffect(ref nanayaEFlurryFx2, neFlurryFxOn,
                MdxNanayaFlurry, unit.Id, neFxPos, fwd, destroyOnEnd: false,
                onSpawn: fx => fx.SetUniformScale(2.25f));
            if (ne != null && ne.Phase != NanayaEPhase.None && ne.Phase != NanayaEPhase.Dash)
            {
                acting = true;
                if (neWave2 && ne.Wave2HitsDone < ne.Wave2HitCount)
                    EnsureLoopingOrHeldClip(e, unit, "spell_three", 0.53f, 1.10f);
            }

            return acting;
        }

        public void OnAbilityCue(UnitViews owner, UnitViews.Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
        {
            if (unit == null || !unit.IsAlive) return;
            if ((uint)ev.AbilityIndex >= (uint)unit.Abilities.Count) return;

            var ab = unit.Abilities[ev.AbilityIndex];
            if (ab is NanayaCombo)
            {
                nanayaG4.OnAbilityCue(owner, e, unit, in ev, own, hidden);
                return;
            }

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

            // --- Tohno Q (exact jo_fbt YY_Q L53615-L53665: unfreeze [1] attack from 0.28s,
            //     blue e_basicstrike_blue crescent @ scale 2.65 / 2.0x — NO 214-KJ in empty air;
            //     enemy hit spawns QQQQQ + 214-KJ only, no re1.mdx) ---
            if (ab is TohnoShikiQ)
            {
                if (ev.SecondaryId == TohnoShikiQ.CueSlash)
                {
                    if (!hidden)
                    {
                        // Exact jo_fbt YY_Q_Duang (L53609-L53708): unfreeze [1] attack cleanly from 0.32 s through the strike
                        // across PostAttackLock (0.16 s), then PlayOutRate smoothly finishes upright recovery (cancels immediately on move/cast).
                        ContinueOrPlayClip(e, unit, "attack", 0.32f, 2.35f, 0.16f, 1.45f, 0.00f);
                        SpawnCleanSlashArc(owner, unit, casterWorld, fwd, 2.65f);
                    }
                    if (own) FollowCamera.Shake(1.20f, 0.09f);
                }
                else if (ev.SecondaryId == TohnoShikiQ.CueHit)
                {
                    if (!hidden)
                    {
                        var hitPos = cueWorld + Vector3.up * 0.95f;
                        var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.34f, hitPos, fwd, destroyImmediate: true);
                        spark?.SetUniformScale(0.90f);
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
                        EnsureLoopingOrHeldClip(e, unit, "spell_two", 0f, 1.00f);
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
                        spark?.SetUniformScale(0.80f);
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
                        // Continue spell_channel_one seamlessly from the 0.78..1.02 s cast windup into the full upward launch kick (1.02..1.61 s).
                        ContinueOrPlayClip(e, unit, "spell_channel_one", 1.02f, 1.75f, 0.34f, -1f, 0.08f);
                        var backPos = casterWorld - fwd * Vector3.forward * 0.60f;
                        // nitu.mdx birth is 1.17 s (KGAO fades to 0 at 1.17 s): 1.6x playback + destroyImmediate finishes cleanly at 0.74 s.
                        var dirt = owner.SpawnTimed(MdxLaunchDirt, unit, -1, null, 0.75f, backPos, fwd, destroyImmediate: true);
                        if (dirt != null)
                        {
                            dirt.SetUniformScale(0.65f);
                            dirt.BindClock(unit.Id, 1.60f);
                            dirt.TimeScale = 1.60f;
                        }
                        var launchOrigin = casterWorld + Vector3.up * 0.72f;
                        var launchRot = fwd * Quaternion.Euler(-45f, 0f, 0f);
                        var launchDir = launchRot * Vector3.forward;
                        SpawnCrossedCoarseBlue(owner, unit, launchOrigin, launchRot, 0.68f, 0.42f);
                        // ice2.mdx stand-1 fades KGAC (1,1,1)->(0,0,0) over 1.00 s and has a Death sequence with NO KGAC track:
                        // place coaxially along launchDir (+Y of Euler(+45) == +Z of Euler(-45)) and destroyImmediate after fadeout.
                        var spiral = owner.SpawnTimed(MdxIceSpiral, unit, -1, null, 0.52f, launchOrigin + launchDir * 0.55f, fwd * Quaternion.Euler(45f, 0f, 0f), destroyImmediate: true);
                        if (spiral != null)
                        {
                            spiral.SetUniformScale(0.78f);
                            spiral.BindClock(unit.Id, 2.00f);
                            spiral.TimeScale = 2.00f;
                        }
                        var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.36f, cueWorld + Vector3.up * 0.95f, fwd, destroyImmediate: true);
                        spark?.SetUniformScale(0.75f);
                        owner.PlayPositionalSound(SfxLaunchStrike, cueWorld, unit.TimeScale, unit.Id, 0.85f);
                    }
                    if (own) FollowCamera.Shake(1.75f, 0.11f);
                }
                else if (ev.SecondaryId == TohnoShikiE.CueAirLeap)
                {
                    if (!hidden)
                    {
                        if (e.ModelPrefab != null)
                        {
                            owner.SpawnIkkiAfterimage(
                                e.ModelPrefab,
                                cueWorld,
                                fwd,
                                "spell_channel_one",
                                1.45f,
                                ownerEntryIndex: -1,
                                timeScale: unit.TimeScale,
                                animRate: 0f,
                                freezeDuration: 0.04f,
                                startAlpha: 0.45f,
                                fadeDelay: 0.04f,
                                fadeDuration: 0.28f,
                                tint: TohnoGhostTint,
                                glow: TohnoGhostGlow,
                                hideWithOwner: false);
                        }
                        PlayClipAt(e, unit, "spell_channel_four", 0.68f, 1.90f, 0.24f, -1f, 0.09f);
                    }
                }
                else if (ev.SecondaryId == TohnoShikiE.CueSlam)
                {
                    if (!hidden)
                    {
                        // Continue spell_channel_four seamlessly from AirLeap (0.68 -> 1.06 s) through the downward slam (1.06 -> 1.84 s).
                        ContinueOrPlayClip(e, unit, "spell_channel_four", 1.06f, 1.85f, 0.42f, -1f, 0.07f);
                        // Coaxial downward slam geometry: coarse slash blue (+Z of Euler +45) and ice2/bbb rings (+Y of Euler +135)
                        // share the exact same 3D axis slamOrigin + t * slamDir so the blue beam pierces dead-center through every ring.
                        var slamOrigin = casterWorld + Vector3.up * 0.72f;
                        var slamRot = fwd * Quaternion.Euler(45f, 0f, 0f);
                        var slamDir = slamRot * Vector3.forward;
                        var slamRingRot = fwd * Quaternion.Euler(135f, 0f, 0f);
                        var slamImpactPos = slamOrigin + slamDir * 0.95f;
                        var burst = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.34f, slamImpactPos, slamRingRot, destroyImmediate: true);
                        if (burst != null)
                        {
                            burst.SetUniformScale(0.55f);
                            burst.BindClock(unit.Id, 2.80f);
                            burst.TimeScale = 2.80f;
                        }
                        SpawnCrossedCoarseBlue(owner, unit, slamOrigin, slamRot, 0.65f, 0.42f);
                        // ice2.mdx at 2.2x + destroyImmediate at 0.47 s: fades KGAC smoothly to 0 and never enters Death.
                        var spiral = owner.SpawnTimed(MdxIceSpiral, unit, -1, null, 0.47f, slamOrigin + slamDir * 0.65f, slamRingRot, destroyImmediate: true);
                        if (spiral != null)
                        {
                            spiral.SetUniformScale(0.72f);
                            spiral.BindClock(unit.Id, 2.20f);
                            spiral.TimeScale = 2.20f;
                        }
                        var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.36f, slamImpactPos, fwd, destroyImmediate: true);
                        spark?.SetUniformScale(0.80f);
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
                        crater?.SetUniformScale(0.85f);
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
                switch (ev.SecondaryId)
                {
                    case TohnoShikiR.CueWindup:
                        rSlashCounter = 0;
                        rWindupGhostCount = 0;
                        ghostTimer = 0.10f;
                        if (!hidden)
                        {
                            PlayClipAt(e, unit, "birth", 0f, 0.50f, 0.68f, -1f, 0.12f);
                            // Exact jo_fbt YY_F (L58325-L58327): scale 2.50 burst ring with crisp 0.30 s lifetime.
                            var circle = owner.SpawnTimed(MdxCastCircle, unit, -1, null, 0.30f, casterWorld + Vector3.up * 0.07f, fwd, destroyImmediate: true);
                            circle?.SetUniformScale(2.50f);
                            UnitViews.PlaySound(e, SfxRWindup, 0.90f);
                            UnitViews.PlaySound(e, SfxRWindupVoice, 0.92f);
                        }
                        if (own) FollowCamera.Shake(0.85f, 0.14f);
                        break;

                    case TohnoShikiR.CueLeap:
                        ghostTimer = 0.12f;
                        if (!hidden)
                        {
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
                            // Exact jo_fbt (L57837-L57845): deliberate 0.00 s instant cut into [35] spell_ready_alternate behind the white flash,
                            // with PlayOutRate = 1.0 so the stance holds cleanly after YY-F3 until the player moves or casts.
                            PlayClipAt(e, unit, "spell_ready_alternate", 0f, 1.00f, 0.60f, 1.00f, 0.00f);
                            var landBurst = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.34f, casterWorld + Vector3.up * 0.08f, fwd, destroyImmediate: true);
                            if (landBurst != null)
                            {
                                landBurst.SetUniformScale(0.65f);
                                landBurst.BindClock(unit.Id, 2.80f);
                                landBurst.TimeScale = 2.80f;
                            }
                            var hitSpark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.40f, cueWorld + Vector3.up * 0.95f, fwd, destroyImmediate: true);
                            hitSpark?.SetUniformScale(1.10f);
                            UnitViews.PlaySound(e, SfxRHitFlash, 0.86f);
                            UnitViews.PlaySound(e, SfxRHitVoice, 0.95f);
                        }
                        if (own) FollowCamera.Shake(2.6f, 0.16f);
                        break;

                    case TohnoShikiR.CueSlashTick:
                        rSlashCounter++;
                        if (!hidden)
                        {
                            // Exact jo_fbt YY_F_DuangFunc019T (L57784-L57804):
                            // In WC3, slash_sb3 sits at Z=+130 from the dummy origin and rotates by random yaw+pitch around the victim,
                            // forming a chaotic crisscrossing 3D slash cage (# / X) across the 300 u area — NOT rays radiating from 1 center point!
                            float angle = rSlashCounter * 137.5f * Mathf.Deg2Rad;
                            float radial = 0.40f + ((rSlashCounter * 37) % 100) * 0.0115f; // 0.40..1.55 m chord offset across the AOE
                            float h = 0.45f + ((rSlashCounter * 53) % 100) * 0.0095f;      // 0.45..1.40 m vertical spread
                            var chordCenter = cueWorld + new Vector3(Mathf.Cos(angle) * radial, h, Mathf.Sin(angle) * radial);
                            var cutRot = Quaternion.Euler(
                                ((rSlashCounter * 67) % 120) - 60f,
                                (rSlashCounter * 113) % 360f,
                                ((rSlashCounter * 89) % 160) - 80f);
                            float cutScale = 1.45f + (rSlashCounter % 3) * 0.15f;
                            SpawnDimensionSlash(owner, unit, chordCenter, cutRot, cutScale, 0.36f);

                            if ((rSlashCounter & 1) == 1)
                            {
                                var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.26f,
                                    cueWorld + new Vector3(Mathf.Cos(angle) * (radial * 0.30f), 0.95f, Mathf.Sin(angle) * (radial * 0.30f)), cutRot, destroyImmediate: true);
                                spark?.SetUniformScale(0.72f);
                            }

                            // Authentic jo_fbt YY-F1.wav rapid slash cadence (every 2nd tick -> 9 crisp cuts across 0.34 s without mixer clipping).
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
                            // Let [35] spell_ready_alternate (1.03 s) finish its cool post-slash stance via PlayOutRate (cancels immediately on move/cast).
                            e.ActionRemaining = 0.08f;
                            e.PlayOutRate = 1.00f;
                            owner.PlayPositionalSound(SfxRFinish, cueWorld + Vector3.up * 0.95f, unit.TimeScale, unit.Id, 0.86f);
                        }
                        if (own) FollowCamera.Shake(2.2f, 0.14f);
                        break;

                    case TohnoShikiR.CueMissLand:
                        if (!hidden)
                        {
                            PlayClipAt(e, unit, "spell_four_alternate", 0f, 1.65f, 0.54f, -1f, 0.10f);
                            var missBurst = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.34f, casterWorld + Vector3.up * 0.08f, fwd, destroyImmediate: true);
                            if (missBurst != null)
                            {
                                missBurst.SetUniformScale(0.65f);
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
                    ContinueOrPlayClip(e, unit, "spell_four", 0.36f, 1.15f, 0f, -1f, 0.00f);
                    SpawnCleanSlashArc(owner, unit, cueWorld, fwd, 2.65f, NanayaSlashTint, rate: 1.75f, fwdOffset: -0.29f, upOffset: 0.81f);
                    var hitPos = cueWorld + Vector3.up * 0.95f;
                    var pa1 = owner.SpawnTimed(MdxPaBlood1, unit, -1, null, 0.55f, hitPos, fwd * Quaternion.Euler(0f, -90f, 0f), destroyImmediate: true);
                    pa1?.SetUniformScale(1.85f);
                    var pa2 = owner.SpawnTimed(MdxPaBlood2, unit, -1, null, 0.55f, hitPos, fwd, destroyImmediate: true);
                    pa2?.SetUniformScale(1.65f);
                    var cut = owner.SpawnTimed(MdxCutViolet, unit, -1, null, 0.32f, hitPos, fwd, destroyImmediate: true);
                    cut?.SetUniformScale(2.10f);
                    owner.PlayPositionalSound(SfxFlurryHit, hitPos, unit.TimeScale, unit.Id, 0.82f);
                }
                if (own) FollowCamera.Shake(1.9f, 0.12f);
                return;
            }

            // --- Nanaya W (exact jo_fbt QY_W + QY_W2_Duang + QY_W2_Duang4 + QY_W2_Duang5:
            //     backflip spell_channel_two + dense white ghosts -> qi1 + shiki knive -> clean blood spray + departure ghost
            //     -> attack_alternate windup ("замах") -> attack pass dash + white-qiquan + chongfeng2 + CF2
            //     -> hero_skeletonking_n2s_e_sta12r on hit -> magenta e_basicstrike_blue finishing slash!) ---
            if (ab is NanayaW)
            {
                switch (ev.SecondaryId)
                {
                    case NanayaW.CueBackflip:
                        ghostTimer = 0.035f;
                        if (!hidden)
                        {
                            PlayClipAt(e, unit, "spell_channel_two", 0.10f, 2.25f, 0f, -1f, 0.06f);
                            // Exact jo_fbt QY_W (L127105-L127120): QY_YX_W / QY_YX_GW voice + LTL-SC dash swoosh.
                            UnitViews.PlaySound(e, SfxDash, 0.78f);
                            UnitViews.PlaySound(e, ((wVoiceToggle++ & 1) == 0) ? SfxNanayaWBackVoice1 : SfxNanayaWBackVoice2, 0.88f);
                            SpawnGhost(owner, e, unit, "spell_channel_two", 0.16f, NanayaGhostTint, NanayaGhostGlow, 0.44f, 0.22f);
                        }
                        break;

                    case NanayaW.CueThrowKnife:
                        if (!hidden)
                        {
                            var throwPos = casterWorld + Vector3.up * KnifeHeightMeters + fwd * Vector3.forward * 0.45f;
                            var qi = owner.SpawnTimed(MdxAirQi, unit, -1, null, 0.30f, throwPos, fwd * Quaternion.Euler(-60f, 0f, 0f), destroyImmediate: true);
                            qi?.SetUniformScale(0.42f);
                            owner.PlayPositionalSound(SfxKnifeThrow, throwPos, unit.TimeScale, unit.Id, 0.82f);
                        }
                        break;

                    case NanayaW.CueKnifeHit:
                        if (!hidden)
                        {
                            // Exact jo_fbt QY_W2_Duang (L127480): blood burst only (clean PA blood sprays without Stampede's grey rings, no spark/YY-W2).
                            var hitPos = cueWorld + Vector3.up * 0.85f;
                            var pa1 = owner.SpawnTimed(MdxPaBlood1, unit, -1, null, 0.55f, hitPos, fwd * Quaternion.Euler(0f, -90f, 0f), destroyImmediate: true);
                            pa1?.SetUniformScale(1.30f);
                            var pa2 = owner.SpawnTimed(MdxPaBlood2, unit, -1, null, 0.55f, hitPos, fwd, destroyImmediate: true);
                            pa2?.SetUniformScale(1.20f);
                        }
                        if (own) FollowCamera.Shake(1.10f, 0.08f);
                        break;

                    case NanayaW.CueKnifeMiss:
                        if (!hidden)
                        {
                            // Exact jo_fbt QY_W2_Duang2 (L127557): short 0.30 s ground shockwave ONLY when the knife misses / expires.
                            var missRing = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.32f, cueWorld + Vector3.up * 0.08f, Quaternion.identity, destroyImmediate: true);
                            if (missRing != null)
                            {
                                missRing.SetUniformScale(0.55f);
                                missRing.BindClock(unit.Id, 2.80f);
                                missRing.TimeScale = 2.80f;
                            }
                        }
                        break;

                    case NanayaW.CueTeleport:
                        if (!hidden)
                        {
                            // Authentic jo_fbt QY_W2_Duang (L127444-L127493): fading white afterimage left at the pre-teleport origin
                            // in Nanaya's live pose, then instant cut into [2] attack_1 @ 1.75x behind the victim's back.
                            if (e.ModelPrefab != null && ev.Position != default)
                            {
                                var toArrival = casterWorld - cueWorld;
                                toArrival.y = 0f;
                                var departRot = toArrival.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(toArrival, Vector3.up) : fwd;
                                string departClip = !string.IsNullOrEmpty(e.Clip) ? e.Clip : "stand";
                                float departTime = (e.Animation != null && e.Animation[departClip] is AnimationState dst) ? dst.time : 0f;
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
                                    startAlpha: 0.52f,
                                    fadeDelay: 0.10f,
                                    fadeDuration: 0.42f,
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
                            // StalkPause straight through the pass-through lunge + vertical air ring + sonic & dash cones + LTL-SC + QY_YX_W2!
                            ContinueOrPlayClip(e, unit, "attack_1", 0.36f, 1.75f, 0f, -1f, 0.00f);
                            SpawnNanayaDashLaunch(owner, unit, casterWorld, fwd, withSonicCone: true, withDashCone: true, scale: 1.25f);
                            UnitViews.PlaySound(e, SfxDash, 0.65f);
                            UnitViews.PlaySound(e, SfxNanayaWPassVoice, 0.90f);
                        }
                        if (own) FollowCamera.Shake(1.65f, 0.11f);
                        break;

                    case NanayaW.CuePassHit:
                        if (!hidden)
                        {
                            var hitPos = cueWorld + Vector3.up * 0.95f;
                            var flash = owner.SpawnTimed(MdxPassHitFlash, unit, -1, null, 0.48f, hitPos, fwd, destroyImmediate: true);
                            flash?.SetUniformScale(0.95f);
                            owner.PlayPositionalSound(SfxSlashCut, hitPos, unit.TimeScale, unit.Id, 0.82f);
                        }
                        if (own) FollowCamera.Shake(2.2f, 0.14f);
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
                            ContinueOrPlayClip(e, unit, "spell_three", 0.53f, 1.10f, 0.58f, -1f, 0.07f);
                        break;

                    case NanayaE.CueWave2Tick:
                        if (!hidden)
                            EnsureLoopingOrHeldClip(e, unit, "spell_three", 0.53f, 1.10f);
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
                            spark?.SetUniformScale(0.80f);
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

            // --- Nanaya R (QY_R 30-stack Gekisha·Nanaya, 1:1 jo_fbt staging on toono_shiki2.fbx:
            //     spell_slam throw -> vertical bbb + chongfeng2 flash-step -> spell_five upside-down handstand hold (0.55..1.11 s)
            //     -> plunge + crouch landing (1.14..1.67 s) + crossed diagonal zhanji-blue-shu + kuriyamaq + QQQQQ) ---
            if (ab is NanayaR)
            {
                switch (ev.SecondaryId)
                {
                    case NanayaR.CueThrowKnife:
                        if (!hidden)
                        {
                            var throwPos = casterWorld + Vector3.up * 0.88f + fwd * Vector3.forward * 0.35f;
                            var ring = owner.SpawnTimed(MdxAirRing, unit, -1, null, 0.28f,
                                throwPos, fwd * Quaternion.Euler(-90f, 0f, 0f), destroyImmediate: true);
                            ring?.SetUniformScale(0.72f);
                            var qi = owner.SpawnTimed(MdxAirQi, unit, -1, null, 0.28f,
                                throwPos + fwd * Vector3.forward * 0.15f, fwd * Quaternion.Euler(-60f, 0f, 0f), destroyImmediate: true);
                            qi?.SetUniformScale(0.42f);
                            UnitViews.PlaySound(e, SfxKnifeThrow, 0.86f);
                        }
                        if (own) FollowCamera.Shake(1.10f, 0.14f);
                        break;

                    case NanayaR.CueKnifeHit:
                        if (!hidden)
                        {
                            var hitPos = cueWorld + Vector3.up * 0.90f;
                            var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.32f, hitPos, fwd, destroyImmediate: true);
                            spark?.SetUniformScale(0.85f);
                            var pa1 = owner.SpawnTimed(MdxPaBlood1, unit, -1, null, 0.48f, hitPos, fwd * Quaternion.Euler(0f, -90f, 0f), destroyImmediate: true);
                            pa1?.SetUniformScale(1.25f);
                            var pa2 = owner.SpawnTimed(MdxPaBlood2, unit, -1, null, 0.48f, hitPos, fwd, destroyImmediate: true);
                            pa2?.SetUniformScale(1.15f);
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
                            if (e.ModelPrefab != null && ev.Position != default)
                            {
                                var toArrival = casterWorld - cueWorld;
                                toArrival.y = 0f;
                                var departRot = toArrival.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(toArrival, Vector3.up) : fwd;
                                owner.SpawnIkkiAfterimage(
                                    e.ModelPrefab,
                                    cueWorld,
                                    departRot,
                                    "spell_slam",
                                    0.58f,
                                    ownerEntryIndex: -1,
                                    timeScale: unit.TimeScale,
                                    animRate: 0f,
                                    freezeDuration: 0.08f,
                                    startAlpha: 0.50f,
                                    fadeDelay: 0.08f,
                                    fadeDuration: 0.34f,
                                    tint: NanayaGhostTint,
                                    glow: NanayaGhostGlow,
                                    hideWithOwner: false);
                                // Exact jo_fbt QY_R_Duang (L129807-L129820): vertical bbb ring pitched 90° coaxial with chongfeng2 cone.
                                var departBurst = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.30f,
                                    cueWorld - departRot * Vector3.forward * 0.16f + Vector3.up * 0.65f,
                                    departRot * Quaternion.Euler(-90f, 0f, 0f), destroyImmediate: true);
                                if (departBurst != null)
                                {
                                    departBurst.SetUniformScale(0.60f);
                                    departBurst.BindClock(unit.Id, 2.60f);
                                    departBurst.TimeScale = 2.60f;
                                }
                                var sonic = owner.SpawnTimed(MdxSonicCone, unit, -1, null, 0.28f,
                                    cueWorld - departRot * Vector3.forward * 0.60f + Vector3.up * 0.65f, departRot, destroyImmediate: true);
                                sonic?.SetUniformScale(1.05f);
                            }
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
                            // Brief upside-down afterimage at the pre-stepback hold spot bridges the flash-plunge to the crouched landing.
                            if (e.ModelPrefab != null)
                            {
                                var holdPos = cueWorld - fwd * Vector3.forward * 0.46f;
                                owner.SpawnIkkiAfterimage(
                                    e.ModelPrefab,
                                    holdPos,
                                    fwd,
                                    "spell_five",
                                    1.06f,
                                    ownerEntryIndex: -1,
                                    timeScale: unit.TimeScale,
                                    animRate: 0f,
                                    freezeDuration: 0.03f,
                                    startAlpha: 0.36f,
                                    fadeDelay: 0.03f,
                                    fadeDuration: 0.18f,
                                    tint: NanayaGhostTint,
                                    glow: NanayaGhostGlow,
                                    hideWithOwner: false);
                            }
                            // Start at 1.14 s (mid-plunge into 1.17 s crouch landing): holdSeconds matches 0.14 s PostFinisherLock,
                            // PlayOutRate = 1.25 finishes the crouched pose smoothly if idle and cancels immediately on move/cast.
                            PlayClipAt(e, unit, "spell_five", 1.14f, 1.90f, 0.14f, 1.25f, 0.00f);
                            // Exact jo_fbt QY_R_Duang (L129338-L129350): single zhanji-blue-shu (already contains 2 crossed quads)
                            // centered on the victim's neck (y = 1.60 m, scale 0.135 -> ±2.1 m so neither tip clips underground)
                            // aligned in the camera-perpendicular vertical-diagonal plane so it never flattens into a horizontal laser.
                            var cutPos = cueWorld + Vector3.up * 1.60f;
                            var cam = Camera.main;
                            var camRight = cam != null ? Vector3.ProjectOnPlane(cam.transform.right, Vector3.up) : Vector3.right;
                            if (camRight.sqrMagnitude < 1e-4f) camRight = Vector3.right;
                            camRight.Normalize();
                            float slant = Vector3.Dot(fwd * Vector3.forward, camRight) >= 0f ? 1f : -1f;
                            var slashDir = (Vector3.up * 0.88f + camRight * (0.475f * slant)).normalized;
                            var slashUp = Vector3.Cross(slashDir, camRight).normalized;
                            var diagRot = Quaternion.LookRotation(slashDir, slashUp.sqrMagnitude > 1e-4f ? slashUp : Vector3.forward);
                            var diagSlash = owner.SpawnTimed(MdxZhanjiBlue, unit, -1, null, 0.36f, cutPos, diagRot, destroyImmediate: true);
                            if (diagSlash != null)
                            {
                                diagSlash.SetUniformScale(0.185f);
                                diagSlash.BindClock(unit.Id, 0.90f);
                                diagSlash.TimeScale = 0.90f;
                            }
                            var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.34f, cueWorld + Vector3.up * 1.05f, fwd, destroyImmediate: true);
                            spark?.SetUniformScale(1.00f);
                            var shock = owner.SpawnTimed(MdxKuriyama, unit, -1, null, 0.52f, cueWorld + Vector3.up * 0.95f, fwd, destroyImmediate: true);
                            if (shock != null)
                            {
                                shock.SetUniformScale(0.72f);
                                shock.BindClock(unit.Id, 1.40f);
                                shock.TimeScale = 1.40f;
                            }
                            owner.PlayPositionalSound(SfxFlurryHit, cutPos, unit.TimeScale, unit.Id, 0.90f);
                            UnitViews.PlaySound(e, SfxNanayaRFinishVoice, 0.94f);
                        }
                        if (own) FollowCamera.Shake(2.40f, 0.16f);
                        break;

                    case NanayaR.CueKnifeMiss:
                        if (!hidden)
                        {
                            e.ActionRemaining = 0f;
                            e.PlayOutRate = -1f;
                            var missRing = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.32f,
                                cueWorld + Vector3.up * 0.08f, Quaternion.identity, destroyImmediate: true);
                            if (missRing != null)
                            {
                                missRing.SetUniformScale(0.55f);
                                missRing.BindClock(unit.Id, 2.80f);
                                missRing.TimeScale = 2.80f;
                            }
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

                        // Clean single Death-Line cut seam (re1.mdx) + jo_fbt YY-GQG slice sound.
                        var re1 = owner.SpawnTimed(MdxDeathLineCut, unit, -1, null, 0.32f, cutPos, fwd * Quaternion.Euler(0f, 0f, -28f), destroyImmediate: true);
                        re1?.SetUniformScale(2.15f);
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
            float upOffset = 0.81f)
        {
            // Authentic jo_fbt e01H (e_basicstrike_blue.mdx) with hard 0.30 s lifetime and PRE2 dust suppressed
            // so only the crisp 3-layer sweeping crescent renders (blue for Tohno, magenta for Nanaya).
            var slashPos = anchorWorld + fwd * Vector3.forward * fwdOffset + Vector3.up * upOffset;
            var arc = owner.SpawnTimed(MdxSlashArc, unit, -1, null, 0.30f, slashPos, fwd, destroyImmediate: true);
            if (arc != null)
            {
                arc.SetUniformScale(scale);
                if (tint.HasValue)
                    arc.SetTint(tint.Value);
                arc.BindClock(unit.Id, rate);
                arc.TimeScale = rate;
                arc.SetSuppressParticles(true);
            }
        }

        static void SpawnCrossedCoarseBlue(UnitViews owner, Unit unit, Vector3 origin, Quaternion rot, float scale, float duration)
        {
            // coarse slash blue.mdx is a flat horizontal quad centered on Z=+27.2 with pivot at X=-445.
            // Shift forward along the slash axis so the beam originates cleanly at Shiki's blade (zero tail behind his back)
            // and spawn a perpendicular crossed plane so it stays full-width from isometric, top-down, and side cameras.
            var beamOrigin = origin + (rot * Vector3.forward) * (CoarseBluePivotForwardMeters * scale);
            float upOffset = CoarseBlueCenterUpMeters * scale;

            var flat = owner.SpawnTimed(MdxCoarseBlue, unit, -1, null, duration, beamOrigin - (rot * Vector3.up) * upOffset, rot, destroyImmediate: true);
            flat?.SetUniformScale(scale);

            var rotCross = rot * Quaternion.Euler(0f, 0f, 90f);
            var cross = owner.SpawnTimed(MdxCoarseBlue, unit, -1, null, duration, beamOrigin - (rotCross * Vector3.up) * upOffset, rotCross, destroyImmediate: true);
            cross?.SetUniformScale(scale);
        }

        static void SpawnDimensionSlash(UnitViews owner, Unit unit, Vector3 worldCenter, Quaternion rot, float scale, float duration)
        {
            var origin = worldCenter - rot * Vector3.up * (DimensionSlashPivotY * scale);
            var fx = owner.SpawnTimed(MdxDimensionSlash, unit, -1, null, duration, origin, rot, destroyImmediate: true);
            fx?.SetUniformScale(scale);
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
            ring?.SetUniformScale(0.70f * scale);

            var back = pos - fwd * Vector3.forward * 0.65f + Vector3.up * 0.65f;
            if (withSonicCone)
            {
                var cone = owner.SpawnTimed(MdxSonicCone, unit, -1, null, 0.32f, back, fwd, destroyImmediate: true);
                cone?.SetUniformScale(1.05f * scale);
            }
            if (withDashCone)
            {
                var cf2 = owner.SpawnTimed(MdxDashCone, unit, -1, null, 0.32f, back, fwd, destroyImmediate: true);
                cf2?.SetUniformScale(0.50f * scale);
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
            float fadeDuration)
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
                freezeDuration: 0.04f,
                startAlpha: alpha,
                fadeDelay: 0.04f,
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
            float fadeDuration)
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
                freezeDuration: 0.04f,
                startAlpha: alpha,
                fadeDelay: 0.04f,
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

        static void PlayClipAt(
            UnitViews.Entry e,
            Unit unit,
            string preferredClip,
            float startTime,
            float rate,
            float holdSeconds,
            float playOutRate,
            float fadeIn,
            string fallbackClip = null)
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
                if (startTime > 0f && clip == preferredClip && e.Animation[clip] is AnimationState state && state.length > startTime)
                {
                    state.time = startTime;
                    e.Bodygroups?.ApplyAt(state.clip, state.time);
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
                    pos.y += KnifeHeightMeters;
                    var fwd = new Vector3(p.Direction.X, 0f, p.Direction.Y);
                    var rot = fwd.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(fwd, Vector3.up) : Quaternion.identity;

                    if (!activeKnives.TryGetValue(p.Id, out var kv) || kv.Anchor == null)
                    {
                        var anchor = new GameObject("NanayaKnifeAnchor").transform;
                        anchor.SetPositionAndRotation(pos, rot);
                        VfxPlayer.Effect knifeFx = null;
                        if (visible)
                        {
                            knifeFx = VfxPlayer.Play(MdxShikiKnife, pos, rot);
                            if (knifeFx != null)
                            {
                                knifeFx.BindClock(unit.Id);
                                knifeFx.Attachment = anchor;
                                knifeFx.SetUniformScale(2.15f);
                            }
                        }
                        kv = new KnifeVisual { Anchor = anchor, KnifeFx = knifeFx, LastPos = pos };
                        activeKnives[p.Id] = kv;
                    }

                    if (visible)
                    {
                        kv.Anchor.SetPositionAndRotation(pos, rot);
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
            unit != null && (unit.Casting is NanayaR || unit.Casting is NanayaQ || unit.Casting is TohnoShikiQ
                || unit.Casting is NanayaCombo
                || (NanayaCombo.Of(unit)?.Active == true)
                || (NanayaR.Of(unit) is NanayaR nr && nr.Phase != NanayaRPhase.None)
                || (NanayaW.Of(unit) is NanayaW nw && nw.Phase != NanayaWPhase.None));

        public string ResolveIdleClip(Simulation world, Unit unit, Animation anim)
        {
            if (anim == null) return "stand";
            if (TohnoShikiCombo.IsActive(unit) && anim["stand_alternate"] != null)
                return "stand_alternate";
            return anim["stand"] != null ? "stand" : null;
        }

        public string ResolveWalkClip(Simulation world, Unit unit, Animation anim, out float speedMult)
        {
            float moveSpeed = unit != null ? unit.CurrentMoveSpeed : 340f;
            speedMult = Mathf.Clamp(moveSpeed / 340f, 0.75f, 1.6f);
            if (anim == null) return null;
            if (TohnoShikiCombo.IsActive(unit) && anim["walk_alternate"] != null)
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
            return false;
        }
    }
}
