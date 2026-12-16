using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed class LiShuwenLoadoutView : IUnitLoadoutView
        {
            public int SeenWStrikeSeq;
            public int SeenWHitSeq;
            public int SeenWWallHitSeq;
            public float WStrikeFollowRate = 0.45f;
            public int SeenEHitSeq;
            public int SeenEWallHitSeq;
            public int SeenECloneCastSeq;
            public int SeenECloneLaunchSeq;
            public int SeenECloneHitSeq;
            public int SeenECloneEndSeq;
            public LiShuwenECloneRig ECloneRig;
            public LiShuwenECloneStage ECloneLastStage;
            public float ECloneClipTime;
            public float ECloneAlpha;
            public float ECloneHoldRemaining;
            public float ECloneFadeRemaining;
            public LiShuwenTrailState ECloneTrail;
            public Vector3 ECloneRenderPos;
            public Vector3 ECloneEndTargetPos;
            public float ECloneEndMoveSpeed;
            public long ECloneSampleTick = -1;
            public long ECloneSampleSpan = 1;
            public System.Numerics.Vector2 EClonePrevSimPos;
            public System.Numerics.Vector2 ECloneCurrSimPos;
            public Quaternion ECloneRenderRot = Quaternion.identity;
            public bool ECloneHasPos;
            public int SeenQRecastTeleportSeq;
            public int SeenQRecastHitSeq;
            public int SeenStrikeSeq;
            public int SeenHitSeq;
            public int SeenGlassesThrowSeq;
            public bool GlassesThrowWhipStarted;
            public bool GlassesBindingsSearched;
            public Renderer[] FaceGlassesRenderers;
            public Renderer[] PocketGlassesRenderers;
            public Transform LeftHandBone;
            public bool HideFaceGlasses;
            public bool HidePocketGlasses;
            public GameObject HandGlasses;
            public GameObject FlyingGlasses;
            public Transform FlyingGlassesSpinPivot;
            public VfxPlayer.BladeRibbon FlyingGlassesRibbonLeft;
            public VfxPlayer.BladeRibbon FlyingGlassesRibbonRight;
            public int LastFlyingProjectileId = -1;
            public string CastClip = "wuerda";
            public int SeenFStanceSeq;
            public int SeenFProcSeq;
            public int SeenFStrikeSeq;
            public int SeenFBurstSeq;
            public int SeenFTornadoSeq;
            public LiShuwenTrailState ComboTrail;
            public VfxPlayer.Effect ComboGatherFx;
            public VfxPlayer.Effect ComboTakeoffFx;
            public VfxPlayer.Effect ComboDragonAuraFx;
            public VfxPlayer.Effect ComboDragonDashFx;
            public VfxPlayer.Effect MeditationAuraFx;
            public float MeditationAuraAlpha;
            public Vector3 MeditationAuraPos;
            public float ComboDragonDashLinger;
            public float ComboDragonDashAlpha;
            public Vector3 ComboDragonDashPos;
            public Vector3 ComboDragonDashDir = Vector3.forward;
            public Quaternion ComboDragonDashRot = Quaternion.identity;
            public bool ComboDragonDashStopped, ComboDragonBlue;
            public int LastTargetId = -1;
            public int LastFTargetId = -1;
            public int LastStrikeIndex;
            public float StrikeFollowRate = 0.45f;
            public LiShuwenTrailState QRecastTrail;
            public Vector3 QRecastLastPos;
            public Quaternion QRecastLastRot;
            public float QRecastClipTime;
            public bool HasQRecastPose;
            public Vector3 LastPos;
            public Quaternion LastRot;
            public float CastClipTime;
            public bool HasCastPose;
            public readonly LiShuwenWCloneState WClone = new LiShuwenWCloneState();
            public readonly LiShuwenShadowFState ShadowFClone = new LiShuwenShadowFState();
            public readonly LiShuwenTViewState TState = new LiShuwenTViewState();
            public readonly LiShuwenGComboViewState GCombo = new LiShuwenGComboViewState();
            public LiShuwenTrailState RedDashTrail;

            public void MarkSeen(Simulation drawnWorld, Unit unit, Entry e, bool resetActive)
            {
                var wAb = LiShuwenW.Of(unit);
                SeenWStrikeSeq = wAb?.StrikeSeq ?? 0;
                SeenWHitSeq = wAb?.HitSeq ?? 0;
                SeenWWallHitSeq = wAb?.WallHitSeq ?? 0;
                var eAb = LiShuwenE.Of(unit);
                SeenEHitSeq = eAb?.HitSeq ?? 0;
                SeenEWallHitSeq = eAb?.WallHitSeq ?? 0;
                SeenECloneCastSeq = eAb?.CloneCastSeq ?? 0;
                SeenECloneLaunchSeq = eAb?.CloneLaunchSeq ?? 0;
                SeenECloneHitSeq = eAb?.CloneHitSeq ?? 0;
                SeenECloneEndSeq = eAb?.CloneEndSeq ?? 0;
                ECloneLastStage = eAb?.CloneStage ?? LiShuwenECloneStage.None;
                ECloneTrail.Reset();
                if (resetActive) HideEClone();
                var q2 = LiShuwenQRecast.Of(unit);
                SeenQRecastTeleportSeq = q2?.TeleportSeq ?? 0;
                SeenQRecastHitSeq = q2?.HitSeq ?? 0;
                QRecastTrail.Reset();
                HasQRecastPose = false;
                var r = LiShuwenR.Of(unit);
                SeenStrikeSeq = r?.StrikeSeq ?? 0;
                SeenHitSeq = r?.HitSeq ?? 0;
                SeenGlassesThrowSeq = r?.GlassesThrowSeq ?? 0;
                GlassesThrowWhipStarted = false;
                LastTargetId = r != null && r.TargetId >= 0 ? r.TargetId : -1;
                LastStrikeIndex = r != null && r.Active ? r.StrikeIndex : 0;
                if (resetActive)
                {
                    HideFaceGlasses = false;
                    HidePocketGlasses = false;
                    LastFlyingProjectileId = -1;
                    if (HandGlasses != null && HandGlasses.activeSelf) HandGlasses.SetActive(false);
                    if (FlyingGlassesRibbonLeft != null) { FlyingGlassesRibbonLeft.Emitting = false; FlyingGlassesRibbonLeft.Clear(); }
                    if (FlyingGlassesRibbonRight != null) { FlyingGlassesRibbonRight.Emitting = false; FlyingGlassesRibbonRight.Clear(); }
                    if (FlyingGlasses != null && FlyingGlasses.activeSelf)
                        FlyingGlasses.SetActive(false);
                }
                var f = LiShuwenF.Of(unit);
                SeenFStanceSeq = f?.StanceSeq ?? 0;
                SeenFProcSeq = f?.ProcSeq ?? 0;
                SeenFStrikeSeq = f?.StrikeSeq ?? 0;
                SeenFBurstSeq = f?.BurstSeq ?? 0;
                SeenFTornadoSeq = f?.TornadoSeq ?? 0;
                LastFTargetId = f != null && f.TargetId >= 0 ? f.TargetId : -1;
                ComboTrail.Reset();
                if (resetActive)
                {
                    WClone.Hide();
                    ShadowFClone.Hide();
                    StopComboChargeFx(destroy: true);
                    StopComboDragonDashFx();
                    StopMeditationAuraFx(destroy: true);
                    TState.Reset();
                    GCombo.Reset(destroyFx: true);
                }
                RedDashTrail.Reset();
                HasCastPose = false;
            }

            public void StopComboChargeFx(bool destroy, bool destroyDragon = false)
            {
                if (ComboGatherFx != null)
                {
                    if (ComboGatherFx.IsAlive)
                    {
                        if (destroy) ComboGatherFx.Destroy();
                        else ComboGatherFx.Stop();
                    }
                    ComboGatherFx = null;
                }
                if (ComboTakeoffFx != null)
                {
                    if (ComboTakeoffFx.IsAlive)
                    {
                        if (destroy) ComboTakeoffFx.Destroy();
                        else ComboTakeoffFx.Stop();
                    }
                    ComboTakeoffFx = null;
                }
                if (ComboDragonAuraFx != null)
                {
                    if (ComboDragonAuraFx.IsAlive)
                    {
                        if (destroy || destroyDragon) ComboDragonAuraFx.Destroy();
                        else ComboDragonAuraFx.Stop();
                    }
                    ComboDragonAuraFx = null;
                }
            }

            public void StopComboDragonDashFx()
            {
                if (ComboDragonDashFx != null)
                {
                    if (ComboDragonDashFx.IsAlive) ComboDragonDashFx.Destroy();
                    ComboDragonDashFx = null;
                }
                ComboDragonDashLinger = 0f;
                ComboDragonDashAlpha = 0f;
                ComboDragonDashStopped = false;
            }

            public void StopMeditationAuraFx(bool destroy)
            {
                if (MeditationAuraFx != null)
                {
                    if (MeditationAuraFx.IsAlive)
                    {
                        if (destroy) MeditationAuraFx.Destroy();
                        else MeditationAuraFx.Stop();
                    }
                    MeditationAuraFx = null;
                }
                MeditationAuraAlpha = 0f;
            }

            public void HideEClone()
            {
                ECloneHoldRemaining = 0f;
                ECloneFadeRemaining = 0f;
                ECloneAlpha = 0f;
                ECloneHasPos = false;
                ECloneTrail.Reset();
                if (ECloneRig?.Root != null && ECloneRig.Root.activeSelf)
                    ECloneRig.Root.SetActive(false);
            }

            public void Cleanup(UnitViews owner, Entry e, int entryIndex, bool dropTimed)
            {
                StopComboChargeFx(destroy: true);
                StopComboDragonDashFx();
                StopMeditationAuraFx(destroy: true);
                TState.Reset();
                WClone.Cleanup();
                ShadowFClone.Cleanup();
                GCombo.Cleanup();
                if (ECloneRig?.Root != null)
                {
                    if (Application.isPlaying) Destroy(ECloneRig.Root);
                    else DestroyImmediate(ECloneRig.Root);
                }
                ECloneRig = null;
                DestroyRuntimeObject(ref HandGlasses);
                if (FlyingGlassesRibbonLeft != null) { FlyingGlassesRibbonLeft.Destroy(); FlyingGlassesRibbonLeft = null; }
                if (FlyingGlassesRibbonRight != null) { FlyingGlassesRibbonRight.Destroy(); FlyingGlassesRibbonRight = null; }
                DestroyRuntimeObject(ref FlyingGlasses);
                FlyingGlassesSpinPivot = null;
            }

            public bool SnapsTurn(Unit unit) =>
                (unit.Dash is DashState dash && dash.AbilityIndex >= 0 && dash.AbilityIndex < unit.Abilities.Count
                    && unit.Abilities[dash.AbilityIndex] is LiShuwenQ or LiShuwenQRecast or LiShuwenE or LiShuwenD or LiShuwenCombo)
                || unit.Casting is LiShuwenQ or LiShuwenW or LiShuwenE or LiShuwenR or LiShuwenCombo
                || LiShuwenR.Of(unit)?.Active == true
                || LiShuwenF.Of(unit)?.Active == true
                || LiShuwenCombo.Of(unit)?.Active == true
                || LiShuwenT.Of(unit)?.Active == true;

            public void OnAbilityCue(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
            {
                if (ev.AbilityIndex < 0 || ev.AbilityIndex >= unit.Abilities.Count) return;
                var ab = unit.Abilities[ev.AbilityIndex];
                if (ab is LiShuwenT lt)
                    owner.HandleLiShuwenTCue(e, this, unit, lt, in ev, own, hidden);
                else if (ab is LiShuwenQ)
                    owner.HandleLiShuwenQHitCue(e, unit, in ev, own, hidden);
                else if (ab is LiShuwenCombo lc)
                    owner.HandleLiShuwenGComboCue(e, this, unit, lc, in ev, own, hidden);
                else if (ab is LiShuwenF)
                    owner.HandleLiShuwenFCue(unit, in ev);
                else if (ab is LiShuwenShadowF sf)
                    owner.HandleLiShuwenShadowFCue(e, this, owner.boundClient?.World, unit, sf, in ev, own, owner.boundClient?.World?.GetUnit(owner.boundUnitId));
            }
        }

        const float LiShuwenEKnockbackTrailInterval = 0.03f;
        const float LiShuwenQRecastAfterimageSpacing = 1.05f;
        const float LiShuwenComboAfterimageSpacing = 1.25f;
        const float LiShuwenRedDashAfterimageSpacing = 1.15f;
        const float LiShuwenMeditationAuraScale = 1.52f;
        const float LiShuwenMeditationFadeInSeconds = 0.40f;
        const float LiShuwenMeditationFadeOutSeconds = 0.35f;
        internal const float LiShuwenComboThrustClipTime = 8.20f;
        internal const string LiShuwenQRecastStrikeClip = "cc";
        internal const string LiShuwenQRecastHitSound = "LiShuwen/K-UW-FHit";
        // Matches WC3 K-BW D (Trig_K_UW_DActions Ghost_Pak: RGB 255/255/255, alpha 100/255, no glow).
        internal static readonly Color LiShuwenQRecastAfterimageTint = Color.white;
        internal static readonly Color LiShuwenQRecastAfterimageGlow = Color.clear;
        static readonly Color LiShuwenRedDashAfterimageTint = new Color(1.0f, 0.88f, 0.86f, 1f);
        static readonly Color LiShuwenRedDashAfterimageGlow = new Color(1.05f, 0.26f, 0.20f, 0.36f);
        internal const string LiShuwenEHitSound = "LiShuwen/K-UW-HitDuang";
        internal const string LiShuwenFProcSound = "LiShuwen/K-UW-DHB";
        internal const string LiShuwenFHitSound = "LiShuwen/K-UW-FHit";
        internal const string LiShuwenWVoiceSound = "LiShuwen/li_shuwen_w_voice";
        internal const string LiShuwenEVoiceSound = "LiShuwen/li_shuwen_e_voice";
        internal const string LiShuwenRVoiceSound = "LiShuwen/li_shuwen_r_voice";
        internal const string LiShuwenFVoiceSound = "LiShuwen/li_shuwen_f_voice";
        internal const string LiShuwenTVoiceSound = "LiShuwen/li_shuwen_t_voice";

        void UpdateLiShuwenEKnockbackTrail(Entry e, Simulation drawnWorld, Unit unit, bool hidden, bool worldPaused)
        {
            bool active = false;
            Unit owner = null;
            if (!hidden && !e.MeshHidden && unit.IsAlive && e.Transform != null
                && unit.Knockback is KnockbackState kb && kb.SourceAbilityIndex >= 0)
            {
                owner = drawnWorld.GetUnit(kb.ClockOwnerId);
                active = owner != null && kb.SourceAbilityIndex < owner.Abilities.Count
                    && owner.Abilities[kb.SourceAbilityIndex] is LiShuwenQ or LiShuwenW or LiShuwenE or LiShuwenCombo or LiShuwenT;
            }
            if (!active)
            {
                e.KnockbackTrailTimer = -1f;
                return;
            }
            if (worldPaused) return;

            float dt = frameDt * owner.TimeScale;
            if (e.KnockbackTrailTimer < 0f)
            {
                e.KnockbackTrailTimer = LiShuwenEKnockbackTrailInterval;
                SpawnLiShuwenEKnockbackPuff(e, owner);
                return;
            }
            e.KnockbackTrailTimer -= dt;
            int spawns = 0;
            while (e.KnockbackTrailTimer <= 0f && spawns < 3)
            {
                e.KnockbackTrailTimer += LiShuwenEKnockbackTrailInterval;
                SpawnLiShuwenEKnockbackPuff(e, owner);
                spawns++;
            }
        }

        void SpawnLiShuwenEKnockbackPuff(Entry victim, Unit owner)
        {
            var pos = victim.Transform.position;
            pos.y = WorldScale.GroundY(pos.x, pos.z);
            var fx = SpawnTimed(AbilityVisual.LiShuwenEKnockbackTrailEffect, owner, -1, null, 2.10f, pos,
                Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            if (fx != null) fx.Stop();
        }

        const float LiShuwenRHitstopSeconds = 0.06f;

        // Hit SFX cadence ported from K-BW F-F (no T buff, K_UW_F2_Duang); finisher uses the same heavy punch SFX.
        internal static readonly string[] LiShuwenRHitSounds =
        {
            "LiShuwen/K-UW-FHit",
            "Items/Strashilka/K-UW-F2Hit",
            "LiShuwen/K-UW-FHit3",
            "LiShuwen/K-UW-FHit2",
            "LiShuwen/K-UW-FHit2",
            "LiShuwen/K-UW-FHit",
        };

        internal static string ResolveLiShuwenRHitSound(int strikeIndex) =>
            LiShuwenRHitSounds[Mathf.Clamp(strikeIndex, 0, LiShuwenRHitSounds.Length - 1)];

        internal const string LiShuwenRTeleportSound = "YY-EXG";
        internal static readonly Color LiShuwenAfterimageTint = new Color(1.08f, 1.14f, 1.26f, 1f);
        internal static readonly Color LiShuwenAfterimageGlow = new Color(0.80f, 0.90f, 1.15f, 0.45f);
        internal static readonly Color LiShuwenFinisherAfterimageGlow = new Color(0.95f, 1.05f, 1.35f, 0.65f);

        // Adapted from WC3 Iori F / Nanaya F 15+: cool-white rim-lit frozen impact-pose silhouettes fading smoothly.
        internal static (float startAlpha, float fadeDelay, float fadeDuration, float backOffset, float sideOffset)
            ResolveLiShuwenRAfterimage(int strikeIndex, bool volleyFinisher)
        {
            float side = ((strikeIndex & 1) == 0 ? -1f : 1f) * 0.06f;
            return volleyFinisher
                ? (0.66f, 0.18f, 0.50f, 0.14f, side)
                : (0.56f, 0.14f, 0.40f, 0.14f, side);
        }

        void SpawnLiShuwenRStrikeAfterimage(Entry e, int entryIndex, Unit unit, LiShuwenR r, int strikeIndex, bool volleyFinisher)
        {
            if (e.Transform == null) return;
            var prefab = e.ModelPrefab != null ? e.ModelPrefab : (liShuwenModel != null ? liShuwenModel : unitModel);
            float windup = r.EffectiveStrikeWindup;
            var (clip, startTime, windupRate, _) = ResolveLiShuwenRStrikeClip(r.CurrentAnimIndex, windup);
            float impactTime = startTime + windup * windupRate;
            var (startAlpha, fadeDelay, fadeDuration, backOffset, sideOffset) = ResolveLiShuwenRAfterimage(strikeIndex, volleyFinisher);
            var pos = e.Transform.position - e.Transform.forward * backOffset + e.Transform.right * sideOffset;
            SpawnIkkiAfterimage(prefab, pos, e.Transform.rotation, clip, impactTime, entryIndex, unit.TimeScale,
                animRate: 0f, freezeDuration: 0f, startAlpha: startAlpha, fadeDelay: fadeDelay, fadeDuration: fadeDuration,
                tint: LiShuwenAfterimageTint, glow: volleyFinisher ? LiShuwenFinisherAfterimageGlow : LiShuwenAfterimageGlow);
        }

        void SpawnLiShuwenTeleportEffect(Entry e, Unit unit)
        {
            if (e.Transform == null) return;
            PlaySound(e, LiShuwenRTeleportSound);
        }

        // 5 distinct strike clips, each starting at coiled windup and scaling windupRate
        // to r.StrikeWindup so impact lands on the exact frame regardless of KV strike_windup tuning.
        internal static (string clip, float startTime, float windupRate, float followRate) ResolveLiShuwenRStrikeClip(int animIndex, float windupSeconds = 0.12f)
        {
            var (clip, start, impact, follow) = animIndex switch
            {
                0 => ("attack_1", 0.06f, 0.20f, 0.45f), // 0.20s = full straight punch extension
                1 => ("attack_2", 0.72f, 1.01f, 0.45f), // 1.01s = full overhead slam impact
                2 => ("attack_3", 0.20f, 0.36f, 0.45f), // 0.36s = full forward strike extension (rHand.z = 1.02)
                3 => ("zp",       0.28f, 0.43f, 0.45f), // 0.43s = explosive extended palm thrust
                _ => ("zp2",      0.22f, 0.37f, 0.45f), // 0.37s = deep-stance twisting strike impact
            };
            float rate = windupSeconds > 1e-4f ? (impact - start) / windupSeconds : 1.5f;
            return (clip, start, rate, follow);
        }

        static bool IsLiShuwenRPaired(LiShuwenR ownLiR, Unit ownUnit, Unit predicted) =>
            (ownLiR != null && ownLiR.Active && ownLiR.TargetId == predicted.Id)
            || (LiShuwenR.Of(predicted) is LiShuwenR casterLiR && casterLiR.Active && casterLiR.TargetId == ownUnit.Id)
            || (LiShuwenF.Of(ownUnit) is LiShuwenF ownLiF && ownLiF.Stage >= LiShuwenFStage.Windup && ownLiF.TargetId == predicted.Id)
            || (LiShuwenF.Of(predicted) is LiShuwenF casterLiF && casterLiF.Stage >= LiShuwenFStage.Windup && casterLiF.TargetId == ownUnit.Id)
            || (LiShuwenCombo.Of(ownUnit) is LiShuwenCombo ownLiG && ownLiG.Protected && ownLiG.VictimId == predicted.Id)
            || (LiShuwenCombo.Of(predicted) is LiShuwenCombo casterLiG && casterLiG.Protected && casterLiG.VictimId == ownUnit.Id);

        void ShowLiShuwenBlink(Entry e, int entryIndex, Unit unit, System.Numerics.Vector2 fromPos, bool fromVisible, bool hidden)
        {
            if (unit.Loadout != Loadouts.LiShuwen) return;
            if (!hidden) PlaySound(e, LiShuwenFProcSound);
            else if (fromVisible) PlayPositionalSound(LiShuwenFProcSound, WorldScale.ToWorld(fromPos), unit.TimeScale, unit.Id);
            if (fromVisible && e.Transform != null)
            {
                var prefab = e.ModelPrefab != null ? e.ModelPrefab : (liShuwenModel != null ? liShuwenModel : unitModel);
                var pos = WorldScale.ToWorld(fromPos);
                pos.y = WorldScale.GroundY(pos.x, pos.z);
                var facing = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                var rot = facing.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(facing) : e.Transform.rotation;
                string clip = !string.IsNullOrEmpty(e.Clip) ? e.Clip : "stand";
                float clipTime = e.Animation != null && e.Animation[clip] is AnimationState st ? st.time : 0f;
                bool redDash = LiShuwenTalents.HasLethalShadow(unit)
                    || (unit.Dash is DashState bd && bd.AbilityIndex >= 0 && bd.AbilityIndex < unit.Abilities.Count
                        && unit.Abilities[bd.AbilityIndex] is LiShuwenD);
                var tint = redDash ? LiShuwenRedDashAfterimageTint : LiShuwenQRecastAfterimageTint;
                var glow = redDash ? LiShuwenRedDashAfterimageGlow : LiShuwenQRecastAfterimageGlow;
                SpawnIkkiAfterimage(prefab, pos, rot, clip, clipTime, entryIndex, unit.TimeScale,
                    animRate: 0f, freezeDuration: 0f, startAlpha: 0.48f, fadeDelay: 0.16f, fadeDuration: 0.20f,
                    tint: tint, glow: glow);
            }
        }

        bool ShowLiShuwen(Entry e, int entryIndex, Simulation drawnWorld, Unit unit, bool usePredicted, bool hidden, bool own, Unit viewer, float interpT, float unitSpeed)
        {
            if (!string.Equals(unit.Loadout, Loadouts.LiShuwen, System.StringComparison.Ordinal)) return false;
            var qAb = LiShuwenQ.Of(unit);
            var dAb = LiShuwenD.Of(unit);
            var q2 = LiShuwenQRecast.Of(unit);
            var wAb = LiShuwenW.Of(unit);
            var eAb = LiShuwenE.Of(unit);
            var r = LiShuwenR.Of(unit);
            var f = LiShuwenF.Of(unit);
            var tAb = LiShuwenT.Of(unit);
            var combo = LiShuwenCombo.Of(unit);
            if (qAb == null && dAb == null && q2 == null && wAb == null && eAb == null && r == null && f == null && tAb == null && combo == null) return false;

            if (!(e.LoadoutView is LiShuwenLoadoutView lv))
            {
                lv = new LiShuwenLoadoutView();
                e.LoadoutView = lv;
            }

            bool wantMeditationAura = dAb != null && dAb.IsMeditating && unit.IsAlive && !hidden && !e.MeshHidden && e.Transform != null;
            if (wantMeditationAura)
            {
                var auraPos = e.Transform.position;
                auraPos.y = WorldScale.GroundY(auraPos.x, auraPos.z);
                lv.MeditationAuraPos = auraPos;
                if (lv.MeditationAuraFx == null || !lv.MeditationAuraFx.IsAlive)
                {
                    lv.MeditationAuraFx = VfxPlayer.Play(AbilityVisual.LiShuwenMeditationAuraEffect, auraPos, Quaternion.identity);
                    if (lv.MeditationAuraFx != null)
                    {
                        lv.MeditationAuraFx.BindClock(unit.Id);
                        lv.MeditationAuraFx.SetSequence(0);
                    }
                    lv.MeditationAuraAlpha = 0f;
                }
                if (lv.MeditationAuraFx != null)
                {
                    float dt = frameDt * unit.TimeScale;
                    lv.MeditationAuraAlpha = Mathf.MoveTowards(lv.MeditationAuraAlpha, 1f, dt / LiShuwenMeditationFadeInSeconds);
                    float eased = Mathf.SmoothStep(0f, 1f, lv.MeditationAuraAlpha);
                    lv.MeditationAuraFx.SetControlPoint(0, auraPos, Quaternion.identity);
                    lv.MeditationAuraFx.Scale = LiShuwenMeditationAuraScale * Mathf.Lerp(0.84f, 1f, eased);
                    lv.MeditationAuraFx.SetTint(new Color(1f, 1f, 1f, eased));
                }
            }
            else if (lv.MeditationAuraFx != null)
            {
                if (hidden || !unit.IsAlive || !lv.MeditationAuraFx.IsAlive)
                {
                    lv.StopMeditationAuraFx(destroy: true);
                }
                else
                {
                    float dt = frameDt * unit.TimeScale;
                    lv.MeditationAuraAlpha = Mathf.MoveTowards(lv.MeditationAuraAlpha, 0f, dt / LiShuwenMeditationFadeOutSeconds);
                    if (lv.MeditationAuraAlpha <= 0.005f)
                    {
                        lv.StopMeditationAuraFx(destroy: true);
                    }
                    else
                    {
                        float eased = Mathf.SmoothStep(0f, 1f, lv.MeditationAuraAlpha);
                        lv.MeditationAuraFx.SetControlPoint(0, lv.MeditationAuraPos, Quaternion.identity);
                        lv.MeditationAuraFx.Scale = LiShuwenMeditationAuraScale * Mathf.Lerp(0.88f, 1f, eased);
                        lv.MeditationAuraFx.SetTint(new Color(1f, 1f, 1f, eased));
                    }
                }
            }

            bool inRedDash = dAb != null && unit.IsAlive && !hidden && e.Transform != null
                && unit.Dash is DashState dDash && dDash.AbilityIndex >= 0 && dDash.AbilityIndex < unit.Abilities.Count
                && unit.Abilities[dDash.AbilityIndex] is LiShuwenD;
            if (inRedDash)
            {
                EnsureLiShuwenRedDashClip(e, unit, dAb);
                float walkTime = e.Animation != null && e.Animation["walk"] is AnimationState ws ? Mathf.Max(ws.time, 0f) : 0f;
                StepLiShuwenAfterimageTrail(ref lv.RedDashTrail, e, entryIndex, unit, e.Transform.position, e.Transform.rotation,
                    "walk", walkTime, LiShuwenRedDashAfterimageSpacing, startAlpha: 0.46f, fadeDelay: 0.08f, fadeDuration: 0.20f,
                    tint: LiShuwenRedDashAfterimageTint, glow: LiShuwenRedDashAfterimageGlow);
            }
            else lv.RedDashTrail.Reset();

            if (q2 != null)
            {
                bool inBackdash = unit.IsAlive && !hidden && e.Transform != null
                    && unit.Dash is DashState qDash && qDash.AbilityIndex >= 0 && qDash.AbilityIndex < unit.Abilities.Count
                    && unit.Abilities[qDash.AbilityIndex] is LiShuwenQRecast;
                if (inBackdash)
                {
                    lv.QRecastLastPos = e.Transform.position;
                    lv.QRecastLastRot = e.Transform.rotation;
                    lv.QRecastClipTime = e.Animation != null && e.Animation["zj"] is AnimationState zs ? zs.time : 0.12f;
                    lv.HasQRecastPose = true;
                    StepLiShuwenAfterimageTrail(ref lv.QRecastTrail, e, entryIndex, unit, e.Transform.position, e.Transform.rotation,
                        "zj", Mathf.Max(lv.QRecastClipTime, 0.12f), LiShuwenQRecastAfterimageSpacing,
                        startAlpha: 0.42f, fadeDelay: 0.10f, fadeDuration: 0.18f,
                        tint: LiShuwenQRecastAfterimageTint, glow: LiShuwenQRecastAfterimageGlow);
                }
                else lv.QRecastTrail.Reset();

                if (q2.TeleportSeq == 0 || (!usePredicted && q2.TeleportSeq < lv.SeenQRecastTeleportSeq))
                    lv.SeenQRecastTeleportSeq = q2.TeleportSeq;
                if (q2.TeleportSeq > lv.SeenQRecastTeleportSeq)
                {
                    lv.SeenQRecastTeleportSeq = q2.TeleportSeq;
                    lv.QRecastTrail.Reset();
                    if (lv.HasQRecastPose && unit.IsAlive && !hidden)
                    {
                        var prefab = e.ModelPrefab != null ? e.ModelPrefab : (liShuwenModel != null ? liShuwenModel : unitModel);
                        SpawnIkkiAfterimage(prefab, lv.QRecastLastPos, lv.QRecastLastRot, "zj", lv.QRecastClipTime, entryIndex, unit.TimeScale,
                            animRate: 0f, freezeDuration: 0f, startAlpha: 0.48f, fadeDelay: 0.18f, fadeDuration: 0.20f,
                            tint: LiShuwenQRecastAfterimageTint, glow: LiShuwenQRecastAfterimageGlow);
                    }
                    lv.HasQRecastPose = false;
                    if (e.Transform != null && unit.Facing.LengthSquared() > 1e-6f)
                        e.Transform.rotation = Quaternion.LookRotation(new Vector3(unit.Facing.X, 0f, unit.Facing.Y));
                    if (unit.IsAlive && !hidden && e.Animation != null && e.Animation[LiShuwenQRecastStrikeClip] is AnimationState strikeSt)
                    {
                        const float strikeRate = 2.60f;
                        strikeSt.speed = strikeRate * unit.TimeScale;
                        strikeSt.time = 0.24f;
                        e.Bodygroups?.ApplyAt(strikeSt.clip, 0.24f);
                        e.Animation.Play(LiShuwenQRecastStrikeClip);
                        e.Animation.Sample();
                        e.Clip = LiShuwenQRecastStrikeClip;
                        e.ActionBaseRate = strikeRate;
                        e.ActionRemaining = 0.16f;
                        e.PlayOutRate = 1.60f;
                    }
                }
                else if (!inBackdash)
                {
                    lv.HasQRecastPose = false;
                }

                if (q2.HitSeq == 0 || (!usePredicted && q2.HitSeq < lv.SeenQRecastHitSeq))
                    lv.SeenQRecastHitSeq = q2.HitSeq;
                if (q2.HitSeq > lv.SeenQRecastHitSeq)
                {
                    lv.SeenQRecastHitSeq = q2.HitSeq;
                    if (!hidden)
                    {
                        int hitId = q2.LastHitTargetId;
                        Entry targetEntry = hitId >= 0 && hitId < entries.Count ? entries[hitId] : null;
                        if (targetEntry != null && !targetEntry.HiddenByFog && targetEntry.Transform != null && targetEntry.Transform.gameObject.activeSelf)
                            SpawnWc3ChestEffect(AbilityVisual.LiShuwenEHitEnemyEffect, unit, hitId, targetEntry, 1.20f);
                        PlaySound(e, LiShuwenQRecastHitSound);
                    }
                    if (own && !hidden)
                        FollowCamera.Shake(10.0f, 0.30f);
                }
            }

            bool acting = false;
            if (wAb != null)
                acting |= ShowLiShuwenW(e, entryIndex, lv, drawnWorld, unit, wAb, usePredicted, hidden, own);

            if (eAb != null)
            {
                bool twinBargeCast = LiShuwenTalents.HasTwinBarge(unit) && eAb.CloneDuration > 0f;
                if (eAb.HitSeq == 0 || (!usePredicted && eAb.HitSeq < lv.SeenEHitSeq))
                    lv.SeenEHitSeq = eAb.HitSeq;
                if (eAb.HitSeq > lv.SeenEHitSeq)
                {
                    lv.SeenEHitSeq = eAb.HitSeq;
                    if (!hidden) SpawnLiShuwenEHit(e, unit, eAb.HitTargetId, nituOnly: twinBargeCast);
                }

                if (eAb.WallHitSeq == 0 || (!usePredicted && eAb.WallHitSeq < lv.SeenEWallHitSeq))
                    lv.SeenEWallHitSeq = eAb.WallHitSeq;
                if (eAb.WallHitSeq > lv.SeenEWallHitSeq)
                {
                    lv.SeenEWallHitSeq = eAb.WallHitSeq;
                    SpawnLiShuwenEWallHit(drawnWorld, unit, eAb.WallHitTargetId,
                        fullImpact: twinBargeCast, soundEntry: !hidden ? e : null);
                    if (twinBargeCast && own && !hidden) FollowCamera.Shake(8.5f, 0.20f);
                }

                ShowLiShuwenEClone(e, entryIndex, lv, drawnWorld, unit, eAb, usePredicted, hidden, own, interpT);
            }

            if (r != null)
            {
                acting |= ShowLiShuwenGlassesThrow(e, lv, drawnWorld, unit, r, usePredicted, hidden, viewer, interpT);

                if (unit.Casting == r && !r.IsCastingGlassesThrow(unit))
                {
                    if (!hidden && e.Transform != null)
                    {
                        lv.LastPos = e.Transform.position;
                        lv.LastRot = e.Transform.rotation;
                        lv.CastClip = "wuerda";
                        lv.CastClipTime = e.Animation != null && e.Animation["wuerda"] is AnimationState ws ? ws.time : 0.70f;
                        lv.HasCastPose = true;
                    }
                    else
                    {
                        lv.HasCastPose = false;
                    }
                }

                bool strikeAdvanced = false;
                if (r.StrikeSeq == 0 || (!usePredicted && r.StrikeSeq < lv.SeenStrikeSeq))
                    lv.SeenStrikeSeq = r.StrikeSeq;
                if (r.StrikeSeq > lv.SeenStrikeSeq)
                {
                    lv.SeenStrikeSeq = r.StrikeSeq;
                    strikeAdvanced = true;
                    bool teleportStrike = r.StrikeIndex == 0 || r.StrikeIndex == r.StrikesPerPhase;
                    if (r.StrikeIndex == 0 && lv.HasCastPose)
                    {
                        lv.HasCastPose = false;
                        if (unit.IsAlive && !hidden)
                        {
                            var prefab = e.ModelPrefab != null ? e.ModelPrefab : (liShuwenModel != null ? liShuwenModel : unitModel);
                            string depClip = !string.IsNullOrEmpty(lv.CastClip) ? lv.CastClip : "wuerda";
                            SpawnIkkiAfterimage(prefab, lv.LastPos, lv.LastRot, depClip, lv.CastClipTime, entryIndex, unit.TimeScale,
                                animRate: 0f, freezeDuration: 0f, startAlpha: 0.56f, fadeDelay: 0.06f, fadeDuration: 0.42f,
                                tint: LiShuwenAfterimageTint, glow: LiShuwenAfterimageGlow);
                        }
                    }
                    if (teleportStrike && unit.IsAlive && !hidden)
                        SpawnLiShuwenTeleportEffect(e, unit);
                    if (unit.IsAlive && !hidden && e.Animation != null)
                    {
                        float windup = r.EffectiveStrikeWindup;
                        float speedScale = r.IsProjectileCombo ? r.GlassesSpeedMultiplier : 1f;
                        var (clip, startTime, windupRate, followRate) = ResolveLiShuwenRStrikeClip(r.CurrentAnimIndex, windup);
                        if (e.Animation[clip] is AnimationState state)
                        {
                            state.speed = windupRate * unit.TimeScale;
                            state.time = startTime;
                            e.Bodygroups?.ApplyAt(state.clip, startTime);
                            if (teleportStrike)
                            {
                                e.Animation.Play(clip);
                                e.Animation.Sample();
                            }
                            else
                            {
                                e.Animation.CrossFade(clip, ViewClock.ScaledCrossFade(0.02f, unit.TimeScale));
                            }
                            e.Clip = clip;
                            e.ActionBaseRate = windupRate;
                            lv.StrikeFollowRate = followRate * speedScale;
                            e.ActionRemaining = windup + 0.16f / speedScale;
                            e.PlayOutRate = 1.6f * speedScale;
                        }
                    }
                }

                if (r.TargetId >= 0) lv.LastTargetId = r.TargetId;
                if (r.Active) lv.LastStrikeIndex = r.StrikeIndex;
                else if (strikeAdvanced && lv.LastStrikeIndex + 1 < r.StrikesPerPhase * 2) lv.LastStrikeIndex++;

                if (r.HitSeq == 0 || (!usePredicted && r.HitSeq < lv.SeenHitSeq))
                    lv.SeenHitSeq = r.HitSeq;
                if (r.HitSeq > lv.SeenHitSeq)
                {
                    lv.SeenHitSeq = r.HitSeq;
                    int hitStrikeIndex = r.Active ? r.StrikeIndex : lv.LastStrikeIndex;
                    bool volleyFinisher = !r.Active || (r.StrikesPerPhase > 0 && (hitStrikeIndex + 1) % r.StrikesPerPhase == 0);
                    int targetId = r.TargetId >= 0 ? r.TargetId : lv.LastTargetId;
                    if (!hidden)
                    {
                        Entry targetEntry = targetId >= 0 && targetId < entries.Count ? entries[targetId] : null;
                        if (targetEntry != null && !targetEntry.HiddenByFog && targetEntry.Transform != null && targetEntry.Transform.gameObject.activeSelf)
                            SpawnWc3ChestEffect(AbilityVisual.LiShuwenEHitEnemyEffect, unit, targetId, targetEntry, 1.20f);
                        PlaySound(e, ResolveLiShuwenRHitSound(hitStrikeIndex));
                        if (r.Active)
                            SpawnLiShuwenRStrikeAfterimage(e, entryIndex, unit, r, hitStrikeIndex, volleyFinisher);
                    }
                    if (own && !hidden)
                        FollowCamera.Shake(volleyFinisher ? 9.0f : 5.0f, volleyFinisher ? 0.18f : 0.10f);
                }

                if (!r.Active && unit.Casting != r && r.ActiveProjectileId < 0) lv.HasCastPose = false;

                if (r.Active && unit.IsAlive)
                {
                    if (e.Animation != null && e.Clip != null && e.Animation[e.Clip] is AnimationState st)
                    {
                        float hitstop = r.IsProjectileCombo ? LiShuwenRHitstopSeconds / r.GlassesSpeedMultiplier : LiShuwenRHitstopSeconds;
                        float rate = r.WaitingHit ? e.ActionBaseRate
                            : (r.Timer > r.EffectiveStrikeInterval - hitstop ? 0f : lv.StrikeFollowRate);
                        st.speed = rate * unit.TimeScale;
                    }
                    acting = true;
                }
            }

            if (f != null) acting |= ShowLiShuwenF(e, lv, unit, f, usePredicted, hidden, own);
            if (LiShuwenShadowF.Of(unit) is LiShuwenShadowF sf) ShowLiShuwenShadowF(e, entryIndex, lv, drawnWorld, unit, sf, own, viewer);
            if (tAb != null) acting |= ShowLiShuwenT(e, entryIndex, lv, unit, tAb, hidden, unitSpeed);
            if (qAb != null) ShowLiShuwenQ(e, entryIndex, lv, unit, qAb, hidden, viewer != null && viewer.Team == unit.Team);
            if (combo != null) acting |= ShowLiShuwenGCombo(e, entryIndex, lv, drawnWorld, unit, combo, hidden, own, viewer);
            return acting || inRedDash;
        }
    }
}
