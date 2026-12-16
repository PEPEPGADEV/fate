using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        static readonly Color HeiAnchorValidColor = new Color(0.84f, 0.90f, 0.96f, 0.82f);
        static readonly Color HeiAnchorInvalidColor = new Color(0.95f, 0.30f, 0.28f, 0.72f);
        static readonly Color HeiDaggerEmission = new Color(0.28f, 1.08f, 2.45f, 1.00f);

        static Material heiLineMat;
        static Material heiAdditiveLineMat;

        static Material GetHeiLineMaterial(bool additive)
        {
            if (additive)
            {
                if (heiAdditiveLineMat != null) return heiAdditiveLineMat;
                var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                heiAdditiveLineMat = new Material(sh) { name = "HeiElectricArcMat", hideFlags = HideFlags.DontSave };
                heiAdditiveLineMat.SetColor("_BaseColor", Color.white);
                if (heiAdditiveLineMat.HasProperty("_Surface")) heiAdditiveLineMat.SetFloat("_Surface", 1f);
                if (heiAdditiveLineMat.HasProperty("_Blend")) heiAdditiveLineMat.SetFloat("_Blend", 2f);
                if (heiAdditiveLineMat.HasProperty("_SrcBlend")) heiAdditiveLineMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (heiAdditiveLineMat.HasProperty("_DstBlend")) heiAdditiveLineMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                if (heiAdditiveLineMat.HasProperty("_ZWrite")) heiAdditiveLineMat.SetFloat("_ZWrite", 0f);
                heiAdditiveLineMat.renderQueue = 3100;
                return heiAdditiveLineMat;
            }
            if (heiLineMat != null) return heiLineMat;
            var s = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            heiLineMat = new Material(s) { name = "HeiWireCoreMat", hideFlags = HideFlags.DontSave };
            return heiLineMat;
        }

        static void DisposeSharedHeiAssets()
        {
            DestroyRuntimeObj(ref heiLineMat);
            DestroyRuntimeObj(ref heiAdditiveLineMat);
            DisposeSharedHeiCableAssets();
            DisposeSharedHeiQAssets();
            DisposeSharedHeiShadowAssets();
            DisposeSharedHeiComboAssets();
            DisposeSharedHeiAirComboAssets();
        }

        void ClearHeiWorldFx()
        {
            ClearHeiDustPuffs();
            ClearHeiExtraFx();
            ClearHeiShadowPieces();
            ClearHeiFakeCorpses();
            ClearHeiWebTraps();
            ClearHeiQFx();
            ClearHeiComboFx();
            ClearHeiTFx();
            ClearHeiAirComboFx();
            ClearHeiDaggerNetRigs();
            ClearHeiAudioState();
            nextPropShockSfxIn = 0f;
        }

        void StepHeiWorldFx(bool worldPaused)
        {
            if (!worldPaused && nextPropShockSfxIn > 0f)
                nextPropShockSfxIn = Mathf.Max(0f, nextPropShockSfxIn - frameDt);
            StepHeiDustPuffs(worldPaused);
            StepHeiExtraFx(worldPaused);
            StepHeiShadowPieces(worldPaused);
            StepHeiFakeCorpses(worldPaused);
            StepHeiQFx(worldPaused);
            StepHeiComboFx(worldPaused);
            StepHeiTFx(worldPaused);
            StepHeiAirDropWaves(worldPaused);
        }

        sealed partial class HeiLoadoutView : IUnitLoadoutView
        {
            public bool SearchedParts;
            public Renderer DaggerRenderer;
            public Transform HandBone;
            public Transform LeftHandBone;
            public Transform HeadBone;
            public Mesh BakedDaggerMesh;
            public Material DaggerGlowMat;
            public readonly List<HeiFlyingDagger> DaggerPool = new List<HeiFlyingDagger>(4);

            public HeiSteelCableRig CableRig;
            public HeiWindStreakRig WindRig;
            public HeiQShootWireRig QShootRig;
            public HeiTetherWireRig TetherRig;
            public HeiPoseRig PoseRig;
            public HeiRunThrowRig RunThrowRig;
            public HeiShadowStanceRig ShadowRig;
            public HeiRDomainRig StormRig;
            public HeiShadowHostMarkRig HostMarkRig;
            public HeiTContactRig TouchRig;
            public HeiAudioBus AudioBus;
            public GameObject AmbushBladeRoot;
            public ElectricQuadSlot AmbushBladeArc;
            public ElectricQuadSlot AmbushBladeSpark;
            public float AmbushBladePhase;
            public Renderer AmbushDaggerOverlay;

            public GameObject PreviewRoot;
            public LineRenderer PreviewRing;

            public bool WasAirborne, ShowCableThisFrame, ShowWindThisFrame, ComboMusicPlaying, ComboMusicAudible;
            public float BankAngle, PitchAngle, ComboMusicFade;
            public float LatchAfterimageRemaining;
            public float NextAfterimageIn;
            public float DashAfterimageRemaining;
            public float NextDashAfterimageIn;
            public float NextSlideDustIn;
            public float NextShadowEnterFxIn;
            public float NextElectrifyPropSfxIn;
            public float NextSpinTrailIn;
            public bool HasLastSpinOrbitPos;
            public Vector3 LastSpinOrbitWorld;
            public bool PlayedMidSpinWhoosh;
            public bool PendingWirePulse;
            public bool PendingTetherPulse;
            public bool HasPendingBlinkFrom;
            public Vector3 PendingBlinkFromWorld;
            public Vector3 PendingBackstabTargetWorld;
            public bool HasPendingClone;
            public Vector3 PendingClonePosWorld;
            public bool HasLastWebBlink;
            public Vector3 LastWebBlinkWorld;

            public void MarkSeen(Simulation drawnWorld, Unit unit, Entry e, bool resetActive)
            {
                if (resetActive)
                {
                    WasAirborne = false;
                    ShowCableThisFrame = false;
                    ShowWindThisFrame = false;
                    BankAngle = 0f;
                    PitchAngle = 0f;
                    LatchAfterimageRemaining = 0f;
                    NextAfterimageIn = 0f;
                    DashAfterimageRemaining = 0f;
                    NextDashAfterimageIn = 0f;
                    NextSlideDustIn = 0f;
                    NextShadowEnterFxIn = 0f;
                    NextElectrifyPropSfxIn = 0f;
                    NextSpinTrailIn = 0f;
                    HasLastSpinOrbitPos = false;
                    PlayedMidSpinWhoosh = false;
                    PendingWirePulse = false;
                    PendingTetherPulse = false;
                    HasPendingBlinkFrom = false;
                    HasPendingClone = false;
                    HasLastWebBlink = false;
                    StopAmbushFx();
                    HideHeiShadowStanceRig(this);
                    HideHeiRDomainRig(this);
                    HideHeiShadowHostMarkRig(this);
                    HideHeiTContactRig(this);
                    if (PoseRig != null)
                    {
                        PoseRig.CastingW = false;
                        PoseRig.HoldingShot = false;
                        PoseRig.CrouchSliding = false;
                        PoseRig.AimElevWeight = 0f;
                        PoseRig.BiteLean = 0f;
                        PoseRig.ArmAimWeight = 0f;
                        PoseRig.CoatWind = 0f;
                        PoseRig.TakeoffBlend = 1f;
                        PoseRig.AirTime = 0f;
                        PoseRig.GlideBlend = 0f;
                        PoseRig.DescendBlend = 0f;
                        PoseRig.AirChainElapsed = 99f;
                        PoseRig.AirQCastElapsed = 99f;
                        PoseRig.AirQUsesLeftHand = false;
                        PoseRig.AirQTowArmBlend = 0f;
                        PoseRig.QPullGrabBlend = 0f;
                        PoseRig.QPullElapsed = 99f;
                        PoseRig.WasTowSpinning = false;
                        PoseRig.TowThrowFollowElapsed = 99f;
                        PoseRig.QPullExitBlend = 0f;
                    }
                    StopHeiRunThrowAnim(this);
                    if (RunThrowRig != null) RunThrowRig.WasPendingGroundSwing = false;
                    HideWireAndPreview();
                    HideDaggers();
                    StopHeiComboMusic(e, this);
                }
            }

            public void Cleanup(UnitViews owner, Entry e, int entryIndex, bool dropTimed)
            {
                for (int i = 0; i < DaggerPool.Count; i++)
                    DestroyHeiDagger(DaggerPool[i]);
                DaggerPool.Clear();
                if (CableRig != null)
                {
                    if (CableRig.Root != null) Destroy(CableRig.Root);
                    DestroyRuntimeObj(ref CableRig.TubeMesh);
                    CableRig = null;
                }
                if (WindRig != null)
                {
                    if (WindRig.Root != null) Destroy(WindRig.Root);
                    WindRig = null;
                }
                DestroyHeiQShootWireRig(this);
                DestroyHeiQTetherWireRig(this);
                StopAmbushFx();
                if (AmbushBladeRoot != null) { Destroy(AmbushBladeRoot); AmbushBladeRoot = null; }
                AmbushBladeArc = null;
                AmbushBladeSpark = null;
                DestroyHeiShadowStanceRig(this);
                DestroyHeiRDomainRig(this);
                DestroyHeiShadowHostMarkRig(this);
                DestroyHeiTContactRig(this);
                if (AmbushDaggerOverlay != null)
                {
                    Destroy(AmbushDaggerOverlay.gameObject);
                    AmbushDaggerOverlay = null;
                }
                if (PreviewRoot != null) { Destroy(PreviewRoot); PreviewRoot = null; }
                DestroyRuntimeObj(ref BakedDaggerMesh);
                DestroyRuntimeObj(ref DaggerGlowMat);
                owner.DestroyHeiDaggerNetRig(entryIndex);
                PreviewRing = null;
                PoseRig = null;
                RunThrowRig = null;
                DaggerRenderer = null;
                HandBone = null;
                LeftHandBone = null;
                HeadBone = null;
                SearchedParts = false;
                WasAirborne = false;
                ShowCableThisFrame = false;
                ShowWindThisFrame = false;
                StopHeiComboMusic(e, this);
                BankAngle = PitchAngle = NextElectrifyPropSfxIn = 0f;
            }

            public void HideWireAndPreview()
            {
                ShowCableThisFrame = false;
                ShowWindThisFrame = false;
                HideHeiSteelCableRig(CableRig);
                if (WindRig != null && WindRig.Root != null && WindRig.Root.activeSelf)
                    WindRig.Root.SetActive(false);
                HideHeiQShootWireRig(this);
                HideHeiQTetherWireRig(this);
                StopAmbushFx();
                HideHeiShadowStanceRig(this);
                HideHeiRDomainRig(this);
                HideHeiShadowHostMarkRig(this);
                HideHeiTContactRig(this);
                if (PreviewRoot != null && PreviewRoot.activeSelf) PreviewRoot.SetActive(false);
            }

            public void HideAmbushBladeElectric()
            {
                if (AmbushBladeArc?.Renderer != null) AmbushBladeArc.Renderer.enabled = false;
                if (AmbushBladeSpark?.Renderer != null) AmbushBladeSpark.Renderer.enabled = false;
                if (AmbushBladeRoot != null && AmbushBladeRoot.activeSelf) AmbushBladeRoot.SetActive(false);
            }

            public void StopAmbushFx()
            {
                HideAmbushBladeElectric();
                if (AmbushDaggerOverlay != null && AmbushDaggerOverlay.enabled)
                    AmbushDaggerOverlay.enabled = false;
            }

            public void HideDaggers()
            {
                for (int i = 0; i < DaggerPool.Count; i++)
                    DeactivateHeiDagger(DaggerPool[i]);
            }

            // Snap instantly during SkyReaper air-combo slashes/dive; smooth 580 deg/s spin during free grapple flight.
            public bool SnapsTurn(Unit unit) => HeiW.Of(unit)?.State is HeiGrappleState.AirSlash or HeiGrappleState.AirSlamDive;
            public float TurnDegreesPerSecondOverride(Unit unit) => HeiW.Of(unit) is HeiW w && w.IsAirborne && !w.IsAirComboActive ? 580f : -1f;
            public bool SuppressBasicAttackClip(Unit unit, float unitSpeed) =>
                unit != null && (unit.MoveTarget.HasValue || unitSpeed > RunThreshold);
            public bool SuppressesMatchMusic => ComboMusicAudible;

            public void OnCastStart(UnitViews owner, Entry e, Unit unit, int abilityIndex, bool hidden)
            {
                if (hidden || (uint)abilityIndex >= (uint)unit.Abilities.Count) return;
                if (unit.Abilities[abilityIndex] is HeiQRecast)
                {
                    // End Q1's spell_1 tail smoothly into stand without snapping stand.time back to 0!
                    e.ActionRemaining = 0f;
                    e.PlayOutRate = -1f;
                    if (e.Animation != null && e.Clip != "stand" && e.Animation["stand"] is AnimationState st)
                    {
                        e.Clip = "stand";
                        e.Bodygroups?.ApplyAt(st.clip, 0f);
                        st.speed = unit.TimeScale;
                        e.Animation.CrossFade("stand", ViewClock.ScaledCrossFade(0.11f, unit.TimeScale));
                    }
                }
                else if (unit.Abilities[abilityIndex] is HeiT ht && ht.CastIsCloseRange)
                    owner.StartHeiTCloseCastClip(e, unit, ht);
            }

            public void OnCastExecute(UnitViews owner, Entry e, Unit unit, int abilityIndex, bool hidden)
            {
                if (hidden || unit == null || (uint)abilityIndex >= (uint)unit.Abilities.Count) return;
                if (unit.Abilities[abilityIndex] is HeiQ q
                    && HeiW.Of(unit) is HeiW w && w.IsAirborne && !w.IsAirComboActive && !w.TowSpinActive)
                {
                    owner.TriggerHeiAirQCastAnim(e, this, unit, w, q, default);
                }
            }

            public void OnAbilityCue(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
            {
                var ab = (uint)ev.AbilityIndex < (uint)unit.Abilities.Count ? unit.Abilities[ev.AbilityIndex] : null;
                if (ab is HeiQ)
                {
                    owner.HandleHeiQCue(this, e, unit, in ev, own, hidden);
                }
                else if (ab is HeiE)
                {
                    if (ev.SecondaryId == HeiE.CueDash)
                    {
                        DashAfterimageRemaining = 0.25f;
                        NextDashAfterimageIn = 0.03f;
                        if (!hidden && e.Transform != null)
                        {
                            Vector3 startW = WorldScale.ToWorld(unit.Position);
                            owner.TriggerHeiShadowEntry(this, e, unit, startW, e.Transform.rotation);
                            owner.PlayHeiCueSfx(e, this, unit, hidden: false, startW, HeiSfxChannel.CableMotion, "Vespa/vespa_w_dash", 0.64f);
                            owner.PlayHeiCueSfx(e, this, unit, hidden: false, startW, HeiSfxChannel.BlinkStep, "MetalBat/Sfx/mb_sfx_blink", 0.42f);
                        }
                    }
                    else if (ev.SecondaryId == HeiE.CueBackstabFrom)
                    {
                        Vector3 fromWorld = WorldScale.ToWorld(ev.Position);
                        PendingBlinkFromWorld = fromWorld + Vector3.up * 1.05f;
                        HasPendingBlinkFrom = true;
                        if (owner.IsPointVisible(ev.Position))
                            owner.TriggerHeiShadowDeparture(e, unit, fromWorld);
                    }
                    else if (ev.SecondaryId == HeiE.CueBackstabWindup)
                    {
                        PendingBackstabTargetWorld = WorldScale.ToWorld(ev.Position);
                        if (!hidden && PlayFromStart(e, "attack_2", 1.15f * unit.TimeScale, unit.TimeScale, fadeOverride: 0.03f))
                        {
                            e.ActionRemaining = 0.42f;
                            e.PlayOutRate = 1.20f;
                        }
                        Vector3 arriveWorld = e.Transform != null
                            ? e.Transform.position + Vector3.up * 1.05f
                            : PendingBackstabTargetWorld + Vector3.up * 1.05f;
                        bool hadFrom = HasPendingBlinkFrom;
                        HasPendingBlinkFrom = false;
                        if (!hidden || owner.IsPointVisible(ev.Position))
                            owner.TriggerHeiShadowEmerge(unit, PendingBlinkFromWorld, arriveWorld, hadFrom);
                        if (!hidden)
                            owner.PlayHeiCueSfx(e, this, unit, hidden: false, arriveWorld, HeiSfxChannel.BlinkStep, "MetalBat/Sfx/mb_sfx_blink", 0.60f);
                    }
                    else if (ev.SecondaryId == HeiE.CueCloneWindup)
                    {
                        Vector3 cloneGround = WorldScale.ToWorld(ev.Position);
                        PendingClonePosWorld = cloneGround;
                        HasPendingClone = true;
                        bool vis = owner.IsPointVisible(ev.Position);
                        if (vis || !hidden)
                            owner.TriggerHeiShadowCloneEmerge(e, unit, cloneGround, PendingBackstabTargetWorld);
                        if (vis)
                            owner.PlayHeiPosSfx(this, unit, cloneGround, HeiSfxChannel.BlinkStep, "MetalBat/Sfx/mb_sfx_blink", 0.45f);
                    }
                    else if (ev.SecondaryId == HeiE.CueBackstabHit)
                    {
                        Vector3 targetGround = WorldScale.ToWorld(ev.Position);
                        Vector3 strikeDir = e.Transform != null ? e.Transform.forward : new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                        bool vis = owner.IsPointVisible(ev.Position);
                        if (vis)
                            owner.TriggerHeiShadowStrike(unit, targetGround, strikeDir);
                        owner.PlayHeiCueSfxVariant(e, this, unit, hidden, targetGround, HeiSfxChannel.BladeSlash, PickHeiStormSlashClip, 0.74f, allowPositionalWhenHidden: vis);
                        owner.PlayHeiCueSfx(e, this, unit, hidden, targetGround, HeiSfxChannel.BladePlant, "Vespa/vespa_w_strike", 0.52f, allowPositionalWhenHidden: vis);
                        if (own && !hidden) FollowCamera.Shake(2.6f, 0.10f);
                    }
                    else if (ev.SecondaryId == HeiE.CueCloneHit)
                    {
                        Vector3 targetGround = WorldScale.ToWorld(ev.Position);
                        Vector3 fallbackDir = -(e.Transform != null ? e.Transform.forward : new Vector3(unit.Facing.X, 0f, unit.Facing.Y));
                        Vector3 cloneDir = HasPendingClone && (targetGround - PendingClonePosWorld).sqrMagnitude > 1e-4f
                            ? (targetGround - PendingClonePosWorld)
                            : fallbackDir;
                        HasPendingClone = false;
                        bool vis = owner.IsPointVisible(ev.Position);
                        if (vis)
                            owner.TriggerHeiShadowStrike(unit, targetGround, cloneDir);
                        owner.PlayHeiCueSfxVariant(e, this, unit, hidden, targetGround, HeiSfxChannel.BladeSlash, PickHeiStormSlashClip, 0.58f, allowPositionalWhenHidden: vis);
                    }
                    else if (ev.SecondaryId == HeiE.CueElectrifyProp)
                        owner.HandleHeiEElectrifyPropCue(this, e, unit, in ev, hidden);
                }
                else if (ab is HeiD hd) owner.HandleHeiDCue(this, e, unit, hd, in ev, own, hidden);
                else if (ab is HeiF hf) owner.HandleHeiFCue(this, e, unit, hf, in ev, own, hidden);
                else if (ab is HeiR hr) owner.HandleHeiRCue(this, e, unit, hr, in ev, own, hidden);
                else if (ab is HeiT ht) owner.HandleHeiTCue(this, e, unit, ht, in ev, own, hidden);
                else if (ab is HeiTAirDrop airDrop) owner.HandleHeiTAirDropCue(this, e, unit, airDrop, in ev, own, hidden);
                else if (ab is HeiCombo) owner.HandleHeiComboCue(this, e, unit, in ev, own, hidden);
                else if (ab is HeiDaggerNetwork) owner.HandleHeiDaggerNetCue(this, e, unit, in ev, own, hidden);
                else if (ab is HeiW w)
                {
                    if (ev.SecondaryId == HeiW.CueShoot)
                    {
                        if (CableRig != null)
                        {
                            CableRig.Retracting = false;
                            CableRig.HadBittenOrLatched = false;
                        }
                        if (w.IsFromAirChain)
                        {
                            PendingWirePulse = true;
                            TriggerHeiAirChainAnim(e, this, unit, w);
                            if (!hidden && e.ModelPrefab != null && e.Transform != null)
                            {
                                float snapBank = BankAngle;
                                float snapPitch = PitchAngle;
                                owner.SpawnIkkiAfterimage(
                                    e.ModelPrefab,
                                    e.Transform.position,
                                    e.Transform.rotation,
                                    "spell_2",
                                    0f,
                                    ownerEntryIndex: owner.entries.IndexOf(e),
                                    timeScale: unit.TimeScale,
                                    animRate: 0f,
                                    freezeDuration: 0f,
                                    startAlpha: 0.45f,
                                    fadeDelay: 0f,
                                    fadeDuration: 0.24f,
                                    tint: new Color(0.10f, 0.12f, 0.16f, 1f),
                                    glow: new Color(0.03f, 0.04f, 0.06f, 0.25f),
                                    postSamplePose: cloneRoot =>
                                    {
                                        var bip = FindTransformByName(cloneRoot, "Bip01");
                                        if (bip != null)
                                        {
                                            RotateBoneInWorldAxis(bip, cloneRoot.forward, snapBank);
                                            RotateBoneInWorldAxis(bip, cloneRoot.right, snapPitch);
                                        }
                                    });
                            }
                        }
                        if (!hidden) owner.PlayHeiCueSfx(e, this, unit, hidden: false, default, HeiSfxChannel.CableMotion, "Vespa/vespa_slash_2", w.IsFromAirChain ? 0.64f : 0.56f);
                    }
                    else if (ev.SecondaryId == HeiW.CueBite)
                    {
                        PendingWirePulse = true;
                        if (CableRig != null)
                        {
                            CableRig.TwangAge = 0f;
                            CableRig.PulseAge = 0f;
                            CableRig.Retracting = false;
                            CableRig.HadBittenOrLatched = true;
                        }
                        if (!hidden) owner.PlayHeiCueSfx(e, this, unit, hidden: false, default, HeiSfxChannel.BladePlant, "Vespa/vespa_r_hit", 0.56f);
                        if (own && !hidden) FollowCamera.Shake(1.4f, 0.06f);
                    }
                    else if (ev.SecondaryId == HeiW.CueLatch)
                    {
                        if (CableRig != null)
                        {
                            if (w.IsFromAirChain)
                            {
                                CableRig.TwangAge = 0f;
                                CableRig.PulseAge = 0f;
                            }
                            CableRig.Retracting = false;
                        }
                        if (w.IsFromAirChain) PendingWirePulse = true;
                        LatchAfterimageRemaining = w.IsFromAirChain ? 0.16f : 0.30f;
                        NextAfterimageIn = 0f;
                        if (!hidden)
                        {
                            owner.PlayHeiCueSfx(e, this, unit, hidden: false, default, HeiSfxChannel.CableMotion, "MetalBat/Sfx/mb_sfx_dash_wind", 0.64f);
                            if (!w.IsFromAirChain && e.Transform != null)
                            {
                                Vector3 launchDir = new Vector3(w.VelXY.X, 0f, w.VelXY.Y);
                                owner.SpawnHeiDustPuff(WorldScale.ToWorld(unit.Position), launchDir, isTakeoff: true);
                            }
                        }
                        if (own && !hidden)
                            FollowCamera.Shake(w.IsFromAirChain ? 2.6f : 2.3f, 0.10f);
                    }
                    else if (ev.SecondaryId == HeiW.CueRelease)
                    {
                        if (CableRig != null)
                        {
                            Vector3 anchorW = new Vector3(w.AnchorXY.X, w.AnchorZ, w.AnchorXY.Y) * WorldScale.MetersPerUnit;
                            CableRig.RetractAnchorWorld = CableRig.LastAnchorWorld.sqrMagnitude > 1e-4f ? CableRig.LastAnchorWorld : anchorW;
                            CableRig.RetractAge = 0f;
                            CableRig.Retracting = true;
                            CableRig.HadBittenOrLatched = false;
                        }
                        if (!hidden) owner.PlayHeiCueSfx(e, this, unit, hidden: false, default, HeiSfxChannel.CableMotion, "MetalBat/Sfx/mb_sfx_dash_wind", 0.38f);
                    }
                    else if (ev.SecondaryId == HeiW.CueLand)
                    {
                        if (!hidden)
                        {
                            Vector3 landW = WorldScale.ToWorld(ev.Position);
                            Vector3 slideDir = new Vector3(w.VelXY.X, 0f, w.VelXY.Y);
                            if (slideDir.sqrMagnitude > 220f * 220f)
                                owner.SpawnHeiDustPuff(landW, slideDir, isTakeoff: false);
                        }
                    }
                    else if (ev.SecondaryId == HeiW.CueTowStart)
                    {
                        PendingTetherPulse = true;
                        if (owner.IsPointVisible(ev.Position))
                        {
                            Vector3 towW = WorldScale.ToWorld(ev.Position);
                            owner.SpawnHeiDustPuff(towW, new Vector3(w.VelXY.X, 0f, w.VelXY.Y), isTakeoff: true);
                            owner.SpawnHeiQElectricSnap(towW + Vector3.up * 1.02f, scale: 1.05f, duration: 0.24f);
                        }
                        if (!hidden) owner.PlayHeiCueSfx(e, this, unit, hidden: false, default, HeiSfxChannel.CableMotion, "Vespa/vespa_r_recall", 0.58f);
                    }
                    else if (ev.SecondaryId == HeiW.CueTowRelease)
                    {
                        if (owner.IsPointVisible(ev.Position))
                        {
                            Vector3 relPos = WorldScale.ToWorld(ev.Position) + Vector3.up * 1.05f;
                            owner.SpawnHeiQElectricSnap(relPos, scale: 0.78f, duration: 0.20f);
                        }
                    }
                    else if (ev.SecondaryId == HeiW.CueTowSpinStart)
                    {
                        PendingTetherPulse = true;
                        bool posVis = owner.IsPointVisible(ev.Position);
                        Vector3 spinPos = LeftHandBone != null && !hidden
                            ? LeftHandBone.position
                            : (e?.Transform != null && !hidden
                                ? e.Transform.position + Vector3.up * 1.05f
                                : WorldScale.ToWorld(ev.Position) + Vector3.up * 1.05f);
                        if (posVis)
                            owner.SpawnHeiQElectricSnap(spinPos, scale: 0.62f, duration: 0.16f);
                        owner.PlayHeiCueSfx(e, this, unit, hidden, spinPos, HeiSfxChannel.CableMotion, "MetalBat/Sfx/mb_sfx_swing_whip", 0.62f, allowPositionalWhenHidden: posVis);
                    }
                    else if (ev.SecondaryId == HeiW.CueTowThrow)
                    {
                        bool posVis = owner.IsPointVisible(ev.Position);
                        Vector3 heiW = e?.Transform != null && !hidden
                            ? e.Transform.position + Vector3.up * 1.10f
                            : WorldScale.ToWorld(unit.Position) + Vector3.up * 1.10f;
                        float relLift = w.ThrownStartHeight > 1f
                            ? w.ThrownStartHeight * WorldScale.MetersPerUnit
                            : Mathf.Max(0f, heiW.y - WorldScale.GroundY(heiW.x, heiW.z) - 1.10f);
                        Vector3 relW = WorldScale.ToWorld(ev.Position) + Vector3.up * (1.10f + relLift);
                        if (posVis)
                        {
                            Vector3 dirW = new Vector3(w.ThrownDir.X, 0f, w.ThrownDir.Y);
                            if (dirW.sqrMagnitude < 1e-4f) dirW = (relW - heiW).sqrMagnitude > 1e-4f ? (relW - heiW).normalized : Vector3.forward;
                            else dirW.Normalize();
                            if (EnsureHeiShadowAssets())
                                owner.SpawnHeiShadowSlash(heiW, Quaternion.LookRotation(dirW, Vector3.up) * Quaternion.Euler(6f, 0f, -14f),
                                    radius: 2.45f, duration: 0.26f, delay: 0f, intensity: 1.15f, flipX: false);
                            owner.SpawnHeiQElectricSnap(relW, scale: 1.28f, duration: 0.26f);
                            owner.SpawnHeiBlinkTrace(heiW, relW + dirW * 2.2f, duration: 0.20f);
                        }
                        owner.PlayHeiCueSfx(e, this, unit, hidden, relW, HeiSfxChannel.BladeSlash, "Billy/Knives/knife_heavy_swing", 0.68f, allowPositionalWhenHidden: posVis);
                        owner.PlayHeiCueSfx(e, this, unit, hidden, relW, HeiSfxChannel.CableMotion, "MetalBat/Sfx/mb_sfx_dash_wind", 0.48f, allowPositionalWhenHidden: posVis);
                        if (own) FollowCamera.Shake(2.8f, 0.11f);
                    }
                    else if (ev.SecondaryId == HeiW.CueTowThrowImpact)
                    {
                        bool posVis = owner.IsPointVisible(ev.Position);
                        Vector3 hitGround = WorldScale.ToWorld(ev.Position);
                        if (posVis)
                        {
                            Quaternion randYaw = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                            owner.SpawnHeiQElectricSnap(hitGround + Vector3.up * 0.95f, scale: 1.32f, duration: 0.28f);
                            var crack = owner.SpawnTimed(AbilityVisual.HeiWSlamCrackFx, unit, -1, null, 0.45f, hitGround + Vector3.up * 0.05f, randYaw, destroyImmediate: true);
                            if (crack != null) { crack.SetUniformScale(0.55f); crack.BindClock(unit.Id, 1.25f); }
                            var wave = owner.SpawnTimed(AbilityVisual.HeiWSlamRingFx, unit, -1, null, 0.40f, hitGround + Vector3.up * 0.14f, randYaw, destroyImmediate: true);
                            if (wave != null) { wave.SetUniformScale(0.46f); wave.BindClock(unit.Id, 1.50f); }
                            owner.PlayHeiPosSfx(this, unit, hitGround, HeiSfxChannel.HeavyImpact, "MetalBat/Sfx/mb_sfx_slam_r", 0.72f);
                            owner.PlayHeiPosSfx(this, unit, hitGround, HeiSfxChannel.ElectricShock, "Zenitsu/zenitsu_e_drop", 0.50f);
                        }
                        if (own) FollowCamera.Shake(3.0f, 0.12f);
                    }
                    else if (ev.SecondaryId == HeiW.CueFastDrop)
                    {
                        DashAfterimageRemaining = 0.24f;
                        NextDashAfterimageIn = 0.01f;
                        if (!hidden && w.DaggerDiveCount <= 0)
                            owner.PlayHeiCueSfx(e, this, unit, hidden: false, default, HeiSfxChannel.CableMotion, "MetalBat/Sfx/mb_sfx_dash_wind", 0.60f);
                    }
                    else if (ev.SecondaryId == HeiW.CueSlamLand)
                    {
                        DashAfterimageRemaining = 0f;
                        if (owner.IsPointVisible(ev.Position))
                        {
                            Vector3 landW = WorldScale.ToWorld(ev.Position);
                            Vector3 fwd = e.Transform != null ? e.Transform.forward : new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                            owner.SpawnHeiWSlamLandFx(unit, landW, fwd);
                        }
                        if (!hidden) PlayHeiSlamLandingAnim(e, unit, 0.24f);
                        if (!hidden) owner.PlayHeiCueSfx(e, this, unit, hidden: false, default, HeiSfxChannel.HeavyImpact, "MetalBat/Sfx/mb_sfx_slam_crash", 0.74f);
                        if (own && !hidden) FollowCamera.Shake(3.2f, 0.12f);
                    }
                    else if (ev.SecondaryId == HeiW.CueAirGrab || ev.SecondaryId == HeiW.CueAirToss || ev.SecondaryId == HeiW.CueAirSlamStart
                        || (ev.SecondaryId >= HeiW.CueAirSlashBase && ev.SecondaryId < HeiW.CueAirSlashBase + 8))
                    {
                        owner.HandleHeiWAirComboCue(this, e, unit, w, in ev, own, hidden);
                    }
                    else if (ev.SecondaryId == HeiW.CueDaggerVolley || ev.SecondaryId == HeiW.CueDaggerBlink || ev.SecondaryId == HeiW.CueElectricSlamLand)
                        owner.HandleHeiWDaggerDiveCue(this, e, unit, in ev, own, hidden);
                }
            }

            public void OnLateUpdate(UnitViews owner, Entry e, int entryIndex)
            {
                if (e?.Transform == null || e.CurrentUnit == null || !e.CurrentUnit.IsAlive)
                {
                    HideWireAndPreview();
                    return;
                }

                // Apply stateless Bip01 diagonal pitch/bank, living airborne pose & right-arm alignment before reading HandBone!
                ApplyHeiLatePose(owner, e, this);
                owner.ApplyHeiRunThrowPose(this, e, e.CurrentUnit);

                // Update 3D razor-thin steel wire (attached or retracting) & high-speed wind streaks with zero frame lag!
                var w = HeiW.Of(e.CurrentUnit);
                bool wireAttached = ShowCableThisFrame && w != null && w.IsWireAttached;
                bool wireRetracting = ShowCableThisFrame && !wireAttached && CableRig != null && CableRig.Retracting;
                if (wireAttached || wireRetracting)
                {
                    Vector3 handPos = HandBone != null ? HandBone.position : HitPos(e, 1.05f);
                    Vector3 anchorWorld = wireAttached
                        ? owner.ResolveHeiWAnchorWorld(w, handPos)
                        : (CableRig != null ? CableRig.RetractAnchorWorld : handPos);
                    owner.UpdateHeiSteelCable(this, w, handPos, anchorWorld, e.CurrentTimeScale, retractingOnly: wireRetracting);
                }
                else if (CableRig != null && CableRig.Root != null && CableRig.Root.activeSelf)
                {
                    HideHeiSteelCableRig(CableRig);
                }

                owner.UpdateHeiWindStreaks(this, e, w, ShowWindThisFrame, e.CurrentTimeScale);
                owner.UpdateHeiQShootWire(this, e, e.CurrentUnit);
                owner.UpdateHeiQTetherWire(this, e, e.CurrentUnit);
                owner.UpdateHeiTowSpinTrailFx(this, e, e.CurrentUnit, w);
                owner.UpdateHeiAmbushChargeFx(this, e, e.CurrentUnit, e.HiddenByFog || e.MeshHidden);
                owner.UpdateHeiShadowStanceFx(this, e, e.CurrentUnit, e.HiddenByFog || e.MeshHidden);
                owner.UpdateHeiTContactFx(this, e, e.CurrentUnit, e.HiddenByFog || e.MeshHidden);
            }
        }

        static void EnsureHeiParts(Entry e, HeiLoadoutView hv)
        {
            if (hv.SearchedParts || e?.Transform == null) return;
            hv.SearchedParts = true;

            if (e.Renderers != null)
            {
                for (int r = 0; r < e.Renderers.Length; r++)
                {
                    var rend = e.Renderers[r];
                    if (rend == null) continue;
                    string meshName = rend is SkinnedMeshRenderer smr && smr.sharedMesh != null ? smr.sharedMesh.name : null;
                    if (rend.name == "Geoset_1" || meshName == "Geoset_1")
                    {
                        hv.DaggerRenderer = rend;
                        break;
                    }
                }
            }

            hv.HandBone = FindTransformByName(e.Transform, "Bip01 R Hand")
                ?? FindTransformByName(e.Transform, "Bip01 L Hand")
                ?? FindTransformByName(e.Transform, "Bip01 Spine1");
            hv.LeftHandBone = FindTransformByName(e.Transform, "Bip01 L Hand")
                ?? hv.HandBone;
            hv.HeadBone = FindTransformByName(e.Transform, "Bip01 Head");

            if (hv.DaggerRenderer != null)
                BuildHeiBakedDaggerMesh(hv);
        }

        static Transform FindTransformByName(Transform root, string targetName)
        {
            if (root == null) return null;
            if (root.name == targetName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindTransformByName(root.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }

        static void BuildHeiBakedDaggerMesh(HeiLoadoutView hv)
        {
            Mesh rawMesh = null;
            bool disposeRaw = false;
            if (hv.DaggerRenderer is SkinnedMeshRenderer smr && smr.sharedMesh != null)
            {
                rawMesh = new Mesh { name = "HeiDaggerTempBake" };
                smr.BakeMesh(rawMesh, useScale: false);
                disposeRaw = true;
            }
            else if (hv.DaggerRenderer.GetComponent<MeshFilter>() is MeshFilter mf && mf.sharedMesh != null)
            {
                rawMesh = mf.sharedMesh;
            }
            if (rawMesh == null || rawMesh.vertexCount == 0)
            {
                if (disposeRaw && rawMesh != null) Destroy(rawMesh);
                return;
            }

            var verts = rawMesh.vertices;
            var min = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
            for (int i = 0; i < verts.Length; i++)
            {
                min = Vector3.Min(min, verts[i]);
                max = Vector3.Max(max, verts[i]);
            }
            var size = max - min;
            var center = (min + max) * 0.5f;
            int axis = size.x >= size.y && size.x >= size.z ? 0 : (size.y >= size.z ? 1 : 2);
            float span = size[axis];

            // Detect sharp dagger tip by sparse vertex count at the two ends of the long axis.
            float tipSign = 1f;
            if (span > 1e-4f)
            {
                float loCut = min[axis] + span * 0.32f;
                float hiCut = max[axis] - span * 0.32f;
                int loCount = 0, hiCount = 0;
                for (int i = 0; i < verts.Length; i++)
                {
                    float c = verts[i][axis];
                    if (c <= loCut) loCount++;
                    else if (c >= hiCut) hiCount++;
                }
                tipSign = hiCount <= loCount ? 1f : -1f;
            }

            Vector3 tipDir = axis == 0 ? Vector3.right * tipSign : (axis == 1 ? Vector3.up * tipSign : Vector3.forward * tipSign);
            Vector3 upRef = Mathf.Abs(Vector3.Dot(tipDir, Vector3.up)) < 0.9f ? Vector3.up : Vector3.forward;
            var alignRot = Quaternion.Inverse(Quaternion.LookRotation(tipDir, upRef));
            const float targetLength = 0.88f;
            float normScale = span > 1e-4f ? targetLength / span : 1f;

            var aligned = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++)
                aligned[i] = alignRot * ((verts[i] - center) * normScale);

            var normals = rawMesh.normals;
            Vector3[] alignedNormals = null;
            if (normals != null && normals.Length == verts.Length)
            {
                alignedNormals = new Vector3[normals.Length];
                for (int i = 0; i < normals.Length; i++)
                    alignedNormals[i] = alignRot * normals[i];
            }

            var mesh = new Mesh { name = "HeiFlyingDaggerMesh", hideFlags = HideFlags.DontSave };
            mesh.vertices = aligned;
            if (alignedNormals != null) mesh.normals = alignedNormals;
            mesh.uv = rawMesh.uv;
            mesh.triangles = rawMesh.triangles;
            mesh.RecalculateBounds();
            if (alignedNormals == null) mesh.RecalculateNormals();
            hv.BakedDaggerMesh = mesh;

            if (disposeRaw) Destroy(rawMesh);

            var srcMat = hv.DaggerRenderer.sharedMaterial;
            if (srcMat != null)
            {
                var mat = new Material(srcMat) { name = "HeiDaggerElectricMat", hideFlags = HideFlags.DontSave };
                if (mat.HasProperty("_BaseMap") && mat.HasProperty("_EmissionMap"))
                    mat.SetTexture("_EmissionMap", mat.GetTexture("_BaseMap"));
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", HeiDaggerEmission);
                }
                hv.DaggerGlowMat = mat;
                BuildHeiAmbushDaggerOverlay(hv);
            }
        }

        static void BuildHeiAmbushDaggerOverlay(HeiLoadoutView hv)
        {
            if (hv.DaggerRenderer == null || hv.DaggerGlowMat == null || hv.AmbushDaggerOverlay != null) return;
            var go = new GameObject("HeiAmbushDaggerOverlay");
            go.transform.SetParent(hv.DaggerRenderer.transform.parent, false);
            go.transform.localPosition = hv.DaggerRenderer.transform.localPosition;
            go.transform.localRotation = hv.DaggerRenderer.transform.localRotation;
            go.transform.localScale = hv.DaggerRenderer.transform.localScale;

            if (hv.DaggerRenderer is SkinnedMeshRenderer srcSmr && srcSmr.sharedMesh != null)
            {
                var dstSmr = go.AddComponent<SkinnedMeshRenderer>();
                dstSmr.sharedMesh = srcSmr.sharedMesh;
                dstSmr.bones = srcSmr.bones;
                dstSmr.rootBone = srcSmr.rootBone;
                dstSmr.localBounds = srcSmr.localBounds;
                dstSmr.updateWhenOffscreen = srcSmr.updateWhenOffscreen;
                dstSmr.sharedMaterial = hv.DaggerGlowMat;
                dstSmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                dstSmr.receiveShadows = false;
                dstSmr.enabled = false;
                hv.AmbushDaggerOverlay = dstSmr;
            }
            else if (hv.DaggerRenderer.GetComponent<MeshFilter>() is MeshFilter srcMf && srcMf.sharedMesh != null)
            {
                var dstMf = go.AddComponent<MeshFilter>();
                dstMf.sharedMesh = srcMf.sharedMesh;
                var dstMr = go.AddComponent<MeshRenderer>();
                dstMr.sharedMaterial = hv.DaggerGlowMat;
                dstMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                dstMr.receiveShadows = false;
                dstMr.enabled = false;
                hv.AmbushDaggerOverlay = dstMr;
            }
            else
            {
                Destroy(go);
            }
        }

        static LineRenderer CreateHeiArcLine(Transform parent, string name, int points, float startW, float endW, bool additive)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.sharedMaterial = GetHeiLineMaterial(additive);
            lr.positionCount = points;
            lr.startWidth = startW;
            lr.endWidth = endW;
            return lr;
        }

        void EnsureHeiPreviewVisuals(HeiLoadoutView hv)
        {
            if (hv.PreviewRoot != null) return;
            hv.PreviewRoot = new GameObject("HeiGrapplePreview");
            hv.PreviewRoot.transform.SetParent(transform, false);
            hv.PreviewRing = CreateHeiArcLine(hv.PreviewRoot.transform, "PreviewRing", 17, 0.022f, 0.022f, additive: false);
            hv.PreviewRing.loop = true;
            hv.PreviewRoot.SetActive(false);
        }

        static bool IsHeiHandDaggerOut(Entry e, HeiLoadoutView hv, Unit unit)
        {
            if (e?.Bodygroups != null && e.Bodygroups.IsNodeHidden(hv.DaggerRenderer))
                return true;
            var f = HeiF.Of(unit);
            var w = HeiW.Of(unit);
            return (f != null && f.ActiveProjectileId >= 0)
                || (w != null && w.IsWireAttached)
                || IsHeiTUsingBarePalm(hv, unit)
                || (hv.CableRig != null && hv.CableRig.Retracting);
        }

        static void SyncHeiHandDagger(Entry e, Unit unit)
        {
            if (e.LoadoutView is HeiLoadoutView hv && hv.DaggerRenderer != null && !e.MeshHidden)
            {
                bool outOfHand = IsHeiHandDaggerOut(e, hv, unit);
                bool overlayActive = !outOfHand && !e.UsingTranslucentMaterials
                    && hv.AmbushDaggerOverlay != null && hv.AmbushDaggerOverlay.enabled;
                if ((outOfHand || overlayActive) && hv.DaggerRenderer.enabled)
                    hv.DaggerRenderer.enabled = false;
                if ((outOfHand || e.UsingTranslucentMaterials) && hv.AmbushDaggerOverlay != null && hv.AmbushDaggerOverlay.enabled)
                    hv.AmbushDaggerOverlay.enabled = false;
            }
        }

        bool ShowHei(Entry e, int unitIndex, Simulation drawnWorld, Unit unit, bool hidden, bool ownHeroUnit, Unit viewer, float unitSpeed)
        {
            EnsureLoadoutViewForUnit(e, unit);
            if (!(e.LoadoutView is HeiLoadoutView hv)) return false;
            EnsureHeiParts(e, hv);
            StepHeiRunThrowAnim(e, hv, unit, hidden, unitSpeed);
            UpdateHeiComboMusic(e, hv, drawnWorld, unit, hidden, ownHeroUnit, viewer);

            SyncHeiDaggerProjectiles(e, hv, drawnWorld, unit, viewer);
            if (!wasWorldPaused && hv.NextElectrifyPropSfxIn > 0f)
                hv.NextElectrifyPropSfxIn = Mathf.Max(0f, hv.NextElectrifyPropSfxIn - frameDt * Mathf.Max(0.05f, unit.TimeScale));
            if (hv.DashAfterimageRemaining > 0f && !wasWorldPaused)
            {
                float scaledDt = frameDt * Mathf.Max(0.05f, unit.TimeScale);
                hv.DashAfterimageRemaining = Mathf.Max(0f, hv.DashAfterimageRemaining - scaledDt);
                hv.NextDashAfterimageIn -= scaledDt;
                if (hv.NextDashAfterimageIn <= 0f && !hidden && e.ModelPrefab != null && e.Transform != null)
                {
                    hv.NextDashAfterimageIn = 0.042f;
                    string ghostClip = !string.IsNullOrEmpty(e.Clip) && e.Animation != null && e.Animation[e.Clip] != null
                        ? e.Clip : "spell_2";
                    float ghostTime = e.Animation != null && e.Animation[ghostClip] is AnimationState gst ? gst.time : 0f;
                    SpawnIkkiAfterimage(
                        e.ModelPrefab, e.Transform.position, e.Transform.rotation,
                        ghostClip, ghostTime, ownerEntryIndex: unitIndex,
                        timeScale: unit.TimeScale, animRate: 0f, freezeDuration: 0f,
                        startAlpha: 0.62f, fadeDelay: 0f, fadeDuration: 0.24f,
                        tint: HeiShadowAfterimageTint,
                        glow: HeiShadowAfterimageGlow);
                }
            }
            SyncHeiRDomain(e, hv, unit, ownHeroUnit);
            SyncHeiWebTraps(drawnWorld, hv);
            SyncHeiDaggerNetwork(e, hv, drawnWorld, unit, ownHeroUnit, viewer);
            bool wireActing = SyncHeiGrappleWire(e, unitIndex, hv, drawnWorld, unit, hidden, ownHeroUnit);
            bool touchActing = SyncHeiTContactState(e, hv, drawnWorld, unit, hidden);
            return wireActing || touchActing;
        }

        static int IndexOfAbility(Unit unit, Ability target)
        {
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] == target) return i;
            return -1;
        }

        bool SyncHeiGrappleWire(Entry e, int unitIndex, HeiLoadoutView hv, Simulation drawnWorld, Unit unit, bool hidden, bool ownHeroUnit)
        {
            var w = HeiW.Of(unit);
            EnqueueHeiTowSpinDecals(hv, unit, w);
            UpdateHeiWCastState(e, hv, unit, w);

            bool airborne = unit.IsAlive && w != null && w.IsAirborne;
            bool groundShooting = airborne && w.State == HeiGrappleState.Shooting && !w.IsFromAirChain;
            bool groundPull = airborne && w.IsGroundPulling;
            bool inFlightPose = airborne && !groundShooting && !groundPull;
            bool sliding = unit.IsAlive && w != null && w.IsSliding;
            bool crouchSlide = groundPull
                || (sliding && unit.Casting == null && w.VelXY.LengthSquared() > 300f * 300f
                    && (unit.MoveTarget == null || w.PhaseTime < 0.20f));
            float scaledDt = frameDt * Mathf.Max(0.05f, unit.TimeScale);

            if (inFlightPose)
            {
                bool nearGroundLanding = TryStepHeiNearGroundLanding(e, hv, drawnWorld, unit, w);
                bool airDaggerThrowing = !w.IsDiving
                    && (w.DaggerDiveActive || (!w.IsWireAttached && hv.PoseRig != null && hv.PoseRig.AirDaggerThrowElapsed < 0.24f));
                if (!nearGroundLanding && !airDaggerThrowing)
                {
                    if (hv.PoseRig != null) hv.PoseRig.CrouchSliding = false;
                    if (!hv.WasAirborne || e.Clip != "spell_2")
                        BeginHeiFlightAnim(e, hv, unit, w);
                    else
                        StepHeiTakeoffBlend(e, hv, unit, scaledDt);
                }
                else if (airDaggerThrowing && hv.PoseRig != null)
                {
                    hv.PoseRig.CrouchSliding = false;
                    hv.PoseRig.TakeoffBlend = 1f;
                }
                hv.WasAirborne = true;

                // True 3D physics-driven bank & smooth weighted takeoff pitch ramp (eases smoothly from 0 deg over 0.22s!).
                float targetBank = 0f;
                float brakePitchBias = 0f;
                if (e.Transform != null)
                {
                    Vector3 fwd = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                    if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
                    else fwd.Normalize();
                    Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

                    if (w.State == HeiGrappleState.Pulling)
                    {
                        Vector3 anchorW = ResolveHeiWAnchorWorld(w, e.Transform.position);
                        Vector3 toAnchor = anchorW - e.Transform.position;
                        if (toAnchor.sqrMagnitude > 1e-4f)
                        {
                            float latPull = Vector3.Dot(toAnchor.normalized, right);
                            float tensionFactor = Mathf.Clamp01(0.35f + w.WireTension * 0.65f);
                            targetBank = -latPull * 28f * tensionFactor;

                            Vector2 toFlat = new Vector2(w.AnchorXY.X - unit.Position.X, w.AnchorXY.Y - unit.Position.Y);
                            if (toFlat.sqrMagnitude > 16f)
                            {
                                float vProj = Vector2.Dot(new Vector2(w.VelXY.X, w.VelXY.Y), toFlat.normalized);
                                if (vProj < 0f)
                                    brakePitchBias = Mathf.Clamp01(-vProj / 1100f) * 20f;
                            }
                        }
                    }
                    else if (w.State == HeiGrappleState.Gliding && w.HasGlideSteer)
                    {
                        Vector3 toSteer = new Vector3(w.GlideSteerPoint.X - unit.Position.X, 0f, w.GlideSteerPoint.Y - unit.Position.Y);
                        if (toSteer.sqrMagnitude > 100f)
                            targetBank = -Vector3.Dot(toSteer.normalized, right) * 28f;
                    }
                }

                float takeoffRamp = hv.PoseRig != null ? SmoothStep01(hv.PoseRig.AirTime / HeiWTakeoffMorphDuration) : 1f;
                float targetPitch;
                if (w.TowSpinActive)
                {
                    targetBank = 0f;
                    targetPitch = 0f;
                }
                else if (w.State == HeiGrappleState.AirSlash)
                {
                    targetBank = targetPitch = hv.BankAngle = hv.PitchAngle = 0f;
                }
                else if (w.State == HeiGrappleState.StunFall)
                {
                    targetBank = 0f;
                    targetPitch = -28f;
                }
                else if (w.State == HeiGrappleState.AirCarry)
                {
                    targetBank = 0f;
                    targetPitch = w.IsAirComboTossing ? 6f : -34f;
                }
                else if (nearGroundLanding && w.State != HeiGrappleState.AirSlamDive)
                {
                    targetBank = 0f;
                    targetPitch = 0f;
                }
                else if (airDaggerThrowing)
                {
                    targetBank = hv.PoseRig != null ? hv.PoseRig.AirDaggerThrowSide * 11f : 0f;
                    targetPitch = 16f;
                }
                else if (w.IsAirTDropWindup)
                {
                    targetBank = 0f;
                    targetPitch = -18f;
                }
                else if (w.IsDiving || w.State == HeiGrappleState.AirSlamDive)
                {
                    targetBank = 0f;
                    targetPitch = w.AirTDropActive ? 38f : (w.State == HeiGrappleState.AirSlamDive ? 34f : 36f);
                }
                else
                {
                    float horizSpd = Mathf.Max(220f, w.VelXY.Length());
                    float rawPitch = Mathf.Clamp(-Mathf.Atan2(w.VelZ, horizSpd) * Mathf.Rad2Deg * 0.72f, -34f, 32f);
                    targetPitch = Mathf.Clamp(rawPitch + brakePitchBias, -34f, 34f) * takeoffRamp;
                }
                float lerp = 1f - Mathf.Exp(-(w.TowSpinActive || nearGroundLanding || w.IsDiving || w.State == HeiGrappleState.AirCarry ? 16f : 6.2f) * scaledDt);
                hv.BankAngle = Mathf.Lerp(hv.BankAngle, targetBank * takeoffRamp, lerp);
                hv.PitchAngle = Mathf.Lerp(hv.PitchAngle, targetPitch, lerp);

                // Subtle speed camera breath + look-ahead for own Hei during high-speed flight!
                if (ownHeroUnit && !hidden)
                {
                    float spd3 = Mathf.Sqrt(w.VelXY.LengthSquared() + w.VelZ * w.VelZ);
                    float speedFrac = Mathf.Clamp01((spd3 - 850f) / 1150f);
                    float heightFrac = Mathf.Clamp01(drawnWorld.UnitHeight(unit) / 550f);
                    FlightZoomBoost = Mathf.Max(FlightZoomBoost, 0.04f + 0.09f * Mathf.Max(speedFrac, heightFrac * 0.70f));
                    Vector3 velXZ = new Vector3(w.VelXY.X, 0f, w.VelXY.Y);
                    if (velXZ.sqrMagnitude > 100f)
                        FlightLookAhead = velXZ.normalized * (1.65f * speedFrac);
                }

                // 2-3 dark charcoal silhouette afterimages right during the peak 0.16s snap-yank burst!
                if (hv.LatchAfterimageRemaining > 0f && !wasWorldPaused)
                {
                    hv.LatchAfterimageRemaining = Mathf.Max(0f, hv.LatchAfterimageRemaining - scaledDt);
                    hv.NextAfterimageIn -= scaledDt;
                    if (hv.NextAfterimageIn <= 0f && !hidden && e.ModelPrefab != null && e.Transform != null
                        && (hv.PoseRig == null || hv.PoseRig.TakeoffBlend >= 0.65f)
                        && w.VelXY.LengthSquared() > 1200f * 1200f)
                    {
                        hv.NextAfterimageIn = 0.055f;
                        float snapBank = hv.BankAngle;
                        float snapPitch = hv.PitchAngle;
                        SpawnIkkiAfterimage(
                            e.ModelPrefab,
                            e.Transform.position,
                            e.Transform.rotation,
                            "spell_2",
                            0f,
                            ownerEntryIndex: unitIndex,
                            timeScale: unit.TimeScale,
                            animRate: 0f,
                            freezeDuration: 0f,
                            startAlpha: 0.42f,
                            fadeDelay: 0f,
                            fadeDuration: 0.24f,
                            tint: new Color(0.10f, 0.12f, 0.16f, 1f),
                            glow: new Color(0.03f, 0.04f, 0.06f, 0.25f),
                            postSamplePose: cloneRoot =>
                            {
                                var bip = FindTransformByName(cloneRoot, "Bip01");
                                if (bip != null)
                                {
                                    RotateBoneInWorldAxis(bip, cloneRoot.forward, snapBank);
                                    RotateBoneInWorldAxis(bip, cloneRoot.right, snapPitch);
                                }
                            });
                    }
                }
            }
            else
            {
                hv.LatchAfterimageRemaining = 0f;
                bool justLanded = hv.WasAirborne;
                if (hv.WasAirborne)
                {
                    hv.WasAirborne = false;
                    if (hv.PoseRig != null) hv.PoseRig.TakeoffBlend = 1f;
                    if (e.Clip == "spell_2") e.ActionRemaining = 0f;
                }

                if (crouchSlide)
                {
                    // Athletic low ninja crouch-slide (spell_4 f=10..17) instead of ice-skating walk cycle!
                    StepHeiCrouchSlideAnim(e, hv, unit);
                    if (!hidden && !wasWorldPaused)
                    {
                        hv.NextSlideDustIn -= scaledDt;
                        if (hv.NextSlideDustIn <= 0f)
                        {
                            hv.NextSlideDustIn = 0.065f;
                            SpawnHeiDustPuff(WorldScale.ToWorld(unit.Position), new Vector3(w.VelXY.X, 0f, w.VelXY.Y), isTakeoff: false);
                        }
                    }
                    if (hv.PoseRig != null) hv.PoseRig.CrouchSliding = true;
                }
                else
                {
                    hv.NextSlideDustIn = 0f;
                    bool exitedCrouch = hv.PoseRig != null && hv.PoseRig.CrouchSliding;
                    if (hv.PoseRig != null) hv.PoseRig.CrouchSliding = false;
                    if (justLanded && !groundShooting && unit.Casting == null && e.ActionRemaining <= 0f
                        && e.Clip == "spell_4" && e.Animation != null && e.Animation["spell_4"] is AnimationState landFinish)
                    {
                        // Let the SS-style landing animation finish smoothly on touchdown even without a high-speed slide.
                        landFinish.speed = 1.25f * unit.TimeScale;
                        e.ActionRemaining = 0.20f;
                        e.PlayOutRate = -1f;
                    }
                    else if ((justLanded || exitedCrouch) && !groundShooting && unit.Casting == null && e.ActionRemaining <= 0f
                        && e.Animation != null && (e.Clip == "spell_2" || e.Clip == "spell_4"))
                    {
                        string landClip = (sliding || unit.MoveTarget.HasValue) ? "walk" : "stand";
                        if (e.Animation[landClip] is AnimationState landSt)
                        {
                            e.Clip = landClip;
                            e.Bodygroups?.ApplyAt(landSt.clip, 0f);
                            landSt.speed = unit.TimeScale;
                            e.Animation.CrossFade(landClip, ViewClock.ScaledCrossFade(0.18f, unit.TimeScale));
                        }
                    }
                }

                float slideSpeed = (sliding || groundPull) ? w.VelXY.Length() : 0f;
                float slideLean = (sliding || groundPull) ? -Mathf.Clamp01(slideSpeed / 1000f) * (groundPull ? 8f : 11f) : 0f;
                float relax = 1f - Mathf.Exp(-14f * scaledDt);
                hv.BankAngle = Mathf.Lerp(hv.BankAngle, 0f, relax);
                hv.PitchAngle = Mathf.Lerp(hv.PitchAngle, slideLean, relax);
                if (Mathf.Abs(hv.BankAngle) < 0.10f) hv.BankAngle = 0f;
                if (Mathf.Abs(hv.PitchAngle) < 0.10f) hv.PitchAngle = 0f;
            }

            // 3D steel wire (attached or briefly retracting into sleeve) & high-speed wind streaks render in OnLateUpdate!
            bool retracting = hv.CableRig != null && hv.CableRig.Retracting && unit.IsAlive;
            hv.ShowCableThisFrame = !hidden && ((airborne && w.IsWireAttached) || retracting);
            hv.ShowWindThisFrame = !hidden && ((inFlightPose && w.State != HeiGrappleState.AirSlash && w.State != HeiGrappleState.StunFall)
                || (w != null && (w.State == HeiGrappleState.AirCarry || w.State == HeiGrappleState.AirSlamDive)));
            if (!hv.ShowCableThisFrame)
                HideHeiSteelCableRig(hv.CableRig);
            if (!hv.ShowWindThisFrame && hv.WindRig != null && hv.WindRig.Root != null && hv.WindRig.Root.activeSelf)
                hv.WindRig.Root.SetActive(false);

            // Minimal clean 3D aim ring on target obstacle when aiming W.
            bool showReticle = !hidden && ownHeroUnit && unit.IsAlive
                && playerInput != null && playerInput.HasGrapplePreview;

            if (showReticle)
            {
                EnsureHeiPreviewVisuals(hv);
                if (!hv.PreviewRoot.activeSelf) hv.PreviewRoot.SetActive(true);

                var col = playerInput.GrapplePreviewValid ? HeiAnchorValidColor : HeiAnchorInvalidColor;
                hv.PreviewRing.enabled = true;
                hv.PreviewRing.startColor = col;
                hv.PreviewRing.endColor = col;
                Vector3 hitPos = playerInput.GrapplePreviewWorld;
                Vector3 hitNorm = playerInput.GrapplePreviewNormal.sqrMagnitude > 1e-4f
                    ? playerInput.GrapplePreviewNormal.normalized : Vector3.up;
                SetRingPoints(hv.PreviewRing, hitPos + hitNorm * 0.05f, hitNorm, playerInput.GrapplePreviewValid ? 0.18f : 0.13f);
            }
            else if (hv.PreviewRoot != null && hv.PreviewRoot.activeSelf)
            {
                hv.PreviewRoot.SetActive(false);
            }

            return inFlightPose || (hv.PoseRig != null && (hv.PoseRig.CastingW || hv.PoseRig.HoldingShot || hv.PoseRig.CrouchSliding));
        }

        static void SetRingPoints(LineRenderer lr, Vector3 center, Vector3 normal, float radius)
        {
            int n = lr.positionCount;
            Vector3 tangent = Vector3.Cross(normal, Vector3.up);
            if (tangent.sqrMagnitude < 1e-4f) tangent = Vector3.Cross(normal, Vector3.right);
            tangent.Normalize();
            Vector3 bitangent = Vector3.Cross(normal, tangent).normalized;
            for (int i = 0; i < n; i++)
            {
                float ang = (float)i / (n - 1) * Mathf.PI * 2f;
                lr.SetPosition(i, center + (tangent * Mathf.Cos(ang) + bitangent * Mathf.Sin(ang)) * radius);
            }
        }
    }
}
