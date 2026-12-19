using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed partial class RicardoLoadoutView : IUnitLoadoutView
        {
            public Transform LeftHand, RightHand, LeftFoot, RightFoot, Chest, Overhead, HeadBone;
            public bool BonesSearched;

            public VfxPlayer.Effect SoundtrackAuraFx;
            public VfxPlayer.Effect GuardShieldFx;
            public VfxPlayer.Effect GuardWindFx;
            public VfxPlayer.Effect DashHandLeftFx;
            public VfxPlayer.Effect DashHandRightFx;
            public VfxPlayer.Effect TChargeFx;
            public VfxPlayer.Effect TChargeSphereFx;
            public VfxPlayer.Effect TChargeHandFx;
            public VfxPlayer.Effect CouponsAimFx;
            public VfxPlayer.Effect CouponsWindFx;
            public VfxPlayer.Effect ComboHoldVictimFx;
            public VfxPlayer.Effect QSwingFx;
            public EyeLaserRig EyeLasers;

            public float QSwingRemaining;
            public Vector3 QSwingLocalOffset;
            public float QAnimHoldRemaining;
            public float CouponsBackDashTimer;

            public bool IsPassiveHeroMusic => true;

            static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
            static readonly int EmissionRect = Shader.PropertyToID("_EmissionUVRect");
            // Bottom-left pixel coordinates on ricardo_decal. Shoe studs start at x = 1000.
            static readonly Vector4 TattooRect = new Vector4(690, 0, 1000, 204) / 1024f;
            Renderer tattooRenderer;
            int tattooSlot;
            bool searchedTattoos, tattoosLit;
            float pulsePhase;

            void FindTattoos(Renderer[] renderers)
            {
                searchedTattoos = true;
                foreach (var renderer in renderers)
                {
                    if (renderer is not SkinnedMeshRenderer) continue;
                    var materials = renderer.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++)
                    {
                        var mat = materials[i];
                        if (mat == null || !mat.HasProperty(EmissionRect) || mat.GetTexture("_BaseMap")?.name != "ricardo_decal") continue;
                        tattooRenderer = renderer;
                        tattooSlot = i;
                        return;
                    }
                }
            }

            void ClearTattoos()
            {
                if (tattoosLit && tattooRenderer != null)
                    tattooRenderer.SetPropertyBlock(null, tattooSlot);
                tattoosLit = false;
                pulsePhase = 0f;
            }

            public void SyncTattoos(Entry e, MaterialPropertyBlock block, float charge, bool full, float dt)
            {
                // A per-slot override would take precedence over the whole-renderer stealth block.
                if (charge <= 0f || e.UsingTranslucentMaterials || e.RenderedAlpha < 0.999f || e.RenderedTint != Color.white)
                {
                    ClearTattoos();
                    return;
                }
                if (!searchedTattoos && e.Renderers != null) FindTattoos(e.Renderers);
                if (tattooRenderer == null) return;

                pulsePhase = full ? Mathf.Repeat(pulsePhase + dt * 6.5f, 2f * Mathf.PI) : 0f;
                float intensity = full ? 3.6f + 0.65f * Mathf.Sin(pulsePhase) : 0.2f + 1.8f * charge;
                block.Clear();
                block.SetVector(EmissionRect, TattooRect);
                block.SetVector(EmissionColor, new Vector4(0.55f, 0.085f, 1f, 0f) * intensity);
                tattooRenderer.SetPropertyBlock(block, tattooSlot);
                tattoosLit = true;
            }

            public void EnsureBones(Transform root)
            {
                if (BonesSearched || root == null) return;
                BonesSearched = true;
                var all = root.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    var t = all[i];
                    switch (t.name)
                    {
                        case "Left Hand Ref": LeftHand = t; break;
                        case "Right Hand Ref": RightHand = t; break;
                        case "Left Foot Ref": LeftFoot = t; break;
                        case "Right Foot Ref": RightFoot = t; break;
                        case "Chest Ref": Chest = t; break;
                        case "Overhead Ref": Overhead = t; break;
                        case "G_Head_Attach": HeadBone = t; break;
                    }
                }
            }

            public void MarkSeen(Simulation drawnWorld, Unit unit, Entry e, bool resetActive)
            {
                MarkRicardoAudioSeen(this, unit, e, resetActive);
                if (resetActive)
                {
                    QAnimHoldRemaining = 0f;
                    CouponsBackDashTimer = 0f;
                    StopLoopEffects(destroy: true);
                }
            }

            public void Cleanup(UnitViews owner, Entry e, int entryIndex, bool dropTimed)
            {
                QAnimHoldRemaining = 0f;
                StopLoopEffects(destroy: true);
                EyeLasers?.Destroy();
                EyeLasers = null;
                HeadBone = null;
                CleanupRicardoAudio(e, this);
            }

            public void OnLateUpdate(UnitViews owner, Entry e, int entryIndex) =>
                owner.UpdateRicardoEyeLasers(e, entryIndex, e.CurrentUnit, this);

            public void OnPauseChanged(UnitViews owner, Entry e, bool paused) => PauseRicardoAudio(e, this, paused);

            public void OnSimEvent(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden) =>
                owner.OnRicardoAudioSimEvent(e, this, unit, in ev, hidden);

            public void StopLoopEffects(bool destroy)
            {
                ClearTattoos();
                StopOne(ref SoundtrackAuraFx, destroy);
                StopOne(ref GuardShieldFx, destroy);
                StopOne(ref GuardWindFx, destroy);
                StopOne(ref DashHandLeftFx, destroy);
                StopOne(ref DashHandRightFx, destroy);
                StopOne(ref TChargeFx, destroy);
                StopOne(ref TChargeSphereFx, destroy);
                StopOne(ref TChargeHandFx, destroy);
                StopOne(ref CouponsAimFx, destroy);
                StopOne(ref CouponsWindFx, destroy);
                StopOne(ref ComboHoldVictimFx, destroy);
                StopOne(ref QSwingFx, destroy);
                QSwingRemaining = 0f;
                if (destroy) EyeLasers?.Stop();
                else EyeLasers?.SetVisible(false);
            }

            static void StopOne(ref VfxPlayer.Effect fx, bool destroy)
            {
                if (fx == null) return;
                if (destroy) fx.Destroy();
                else if (fx.IsAlive) fx.Stop();
                fx = null;
            }

            public string ResolveIdleClip(Simulation world, Unit unit, Animation anim)
            {
                // Wide fighting stance matches every attack/spell entry & exit with zero leg-snap pop.
                if (anim != null && anim["stand_ready"] != null)
                    return "stand_ready";
                return "stand";
            }

            public string ResolveWalkClip(Simulation world, Unit unit, Animation anim, out float speedMult)
            {
                float ms = unit != null ? unit.CurrentMoveSpeed : 320f;
                speedMult = Mathf.Clamp(ms / 310f, 0.90f, 1.75f);
                return "walk";
            }

            public void OnAbilityCue(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
            {
                if (ev.AbilityIndex < 0 || ev.AbilityIndex >= unit.Abilities.Count) return;
                EnsureBones(e.Transform);
                var ab = unit.Abilities[ev.AbilityIndex];
                owner.HandleRicardoAbilityCue(e, this, unit, ab, in ev, own, hidden);
            }
        }

        readonly Dictionary<int, VfxPlayer.Effect> ricardoVendettaMarks = new Dictionary<int, VfxPlayer.Effect>(8);
        readonly Dictionary<int, VfxPlayer.Effect> ricardoFamilyGuardFx = new Dictionary<int, VfxPlayer.Effect>(8);

        static RicardoLoadoutView EnsureRicardo(Entry e)
        {
            if (e.LoadoutView is RicardoLoadoutView rv) return rv;
            rv = new RicardoLoadoutView();
            e.LoadoutView = rv;
            return rv;
        }

        void ClearRicardoWorldFx()
        {
            foreach (var fx in ricardoVendettaMarks.Values)
                fx?.Destroy();
            ricardoVendettaMarks.Clear();

            foreach (var fx in ricardoFamilyGuardFx.Values)
                fx?.Destroy();
            ricardoFamilyGuardFx.Clear();
        }

        void UpdateRicardoEyeLasers(Entry e, int entryIndex, Unit unit, RicardoLoadoutView rv)
        {
            var rd = RicardoD.Of(unit);
            bool fullStacks = unit != null && unit.IsAlive && rd != null && rd.IsFullStacks;
            if (!fullStacks && (rv.EyeLasers == null || !rv.EyeLasers.IsActive)) return;

            bool aliveVisible = unit != null && unit.IsAlive && !e.HiddenByFog && !e.HiddenInSky && !e.MeshHidden
                && e.Transform != null && e.Transform.gameObject.activeSelf;
            if (aliveVisible) rv.EnsureBones(e.Transform);

            var cam = Camera.main;
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.identity;
            var eyeAnchor = EyeLaserAnchor.FromHeadLocal(
                rv.HeadBone,
                headFwdLocal: Vector3.up,
                headUpLocal: Vector3.back,
                localEyeL: new Vector3(-0.036f, 0.132f, -0.062f),
                localEyeR: new Vector3(0.036f, 0.132f, -0.062f));
            SyncHeroEyeLasers(ref rv.EyeLasers, EyeLaserStyle.Purple, e, entryIndex, unit,
                fullStacks, aliveVisible, in eyeAnchor, cam, camRot);
        }

        void PlayRicardoClip(Entry e, Unit unit, string clip, float rate, float holdSeconds,
            bool ignoresStun = false, bool ignoresInterrupt = false, float startTime = 0f, float fade = 0.06f)
        {
            if (e == null || unit == null || !unit.IsAlive || e.Animation == null) return;
            string resolved = ResolveClip(e.Animation, clip);
            if (resolved == null) return;
            if (PlayFromStart(e, resolved, rate * unit.TimeScale, unit.TimeScale, fade))
            {
                if (startTime > 0f && e.Animation[resolved] is AnimationState st)
                    st.time = Mathf.Min(startTime, Mathf.Max(0f, st.length - 0.02f));
                e.ActionBaseRate = rate;
                e.ActionRemaining = holdSeconds;
                e.PlayOutRate = -1f;
                e.ActionIgnoresStun = ignoresStun;
                e.ActionIgnoresInterrupt = ignoresInterrupt;
            }
        }

        bool ShowRicardo(Entry e, int entryIndex, Simulation world, Unit unit, bool rollbackEvents,
            bool hidden, bool ownHeroUnit, Unit ownUnit, bool localMusic)
        {
            var rv = EnsureRicardo(e);
            rv.EnsureBones(e.Transform);

            bool basicAttackLanded = ConsumeBasicAttackLanded(unit, rollbackEvents, ref rv.PrevAttackCooldown, ref rv.SeenAttackLandTick);
            StepRicardoAudio(e, world, unit, rv, basicAttackLanded, hidden, localMusic);

            var origin = e.Transform.position;
            var rot = e.Transform.rotation;
            bool visibleAlive = !hidden && unit.IsAlive;

            // Passive D purple MDX aura loop ONLY at max stacks (10) or during Tattoo Overload.
            var rd = RicardoD.Of(unit);
            bool overload = visibleAlive && RicardoTattooOverloadModifier.Of(unit) != null;
            bool showAura = visibleAlive && (overload || (rd != null && rd.IsFullStacks));
            float charge = showAura ? 1f : visibleAlive && rd != null ? rd.Stacks / (float)rd.MaxStacks : 0f;
            block ??= new MaterialPropertyBlock();
            rv.SyncTattoos(e, block, charge, showAura, wasWorldPaused ? 0f : frameDt * unit.TimeScale);
            float auraScale = overload ? 1.35f : 1.18f;
            SyncLoopEffect(ref rv.SoundtrackAuraFx, showAura, AbilityVisual.RicardoSoundtrackLoopMdx, unit.Id,
                origin, rot, destroyOnEnd: false, fx => fx.SetUniformScale(auraScale));
            if (rv.SoundtrackAuraFx != null && rv.SoundtrackAuraFx.IsAlive)
                rv.SoundtrackAuraFx.SetUniformScale(auraScale);

            // Q punch/kick sweep attached to Ricardo so swings follow his forward lunge.
            if (rv.QSwingFx != null)
            {
                if (!wasWorldPaused)
                    rv.QSwingRemaining -= frameDt * unit.TimeScale;
                if (!visibleAlive || !rv.QSwingFx.IsAlive)
                {
                    rv.QSwingFx.Destroy();
                    rv.QSwingFx = null;
                    rv.QSwingRemaining = 0f;
                }
                else if (rv.QSwingRemaining <= 0f)
                {
                    rv.QSwingFx.Stop();
                    rv.QSwingFx = null;
                    rv.QSwingRemaining = 0f;
                }
                else
                {
                    rv.QSwingFx.SetControlPoint(0, origin + rot * rv.QSwingLocalOffset, rot);
                }
            }

            // Guard stance (F) shield + wind loops.
            var rf = RicardoF.Of(unit);
            bool guarding = visibleAlive && rf != null && rf.Guarding;
            SyncLoopEffect(ref rv.GuardShieldFx, guarding, AbilityVisual.RicardoShieldSilentMdx, unit.Id,
                origin + Vector3.up * 0.9f, rot, destroyOnEnd: true, fx => fx.SetUniformScale(1.1f));
            SyncLoopEffect(ref rv.GuardWindFx, guarding, AbilityVisual.RicardoWindwalkMdx, unit.Id,
                origin, rot, destroyOnEnd: true, fx => fx.SetUniformScale(1.0f));

            // W steerable dash hand trails (first-version AvengerMissile on both hands).
            var rw = RicardoW.Of(unit);
            bool wDashing = visibleAlive && rw != null && rw.Stage == RicardoWStage.Dashing;
            float wDashRateScale = wDashing ? Mathf.Max(0.10f, unit.DashSpeedMultiplier * (unit.Dash?.Clock.Scale ?? 1f)) : 1f;
            var lhPos = rv.LeftHand != null ? rv.LeftHand.position : origin + Vector3.up * 1.0f;
            var rhPos = rv.RightHand != null ? rv.RightHand.position : origin + Vector3.up * 1.0f;
            SyncLoopEffect(ref rv.DashHandLeftFx, wDashing, AbilityVisual.RicardoAvengerTrailMdx, unit.Id,
                lhPos, rot, destroyOnEnd: true, fx => fx.SetUniformScale(0.95f));
            SyncLoopEffect(ref rv.DashHandRightFx, wDashing, AbilityVisual.RicardoAvengerTrailMdx, unit.Id,
                rhPos, rot, destroyOnEnd: true, fx => fx.SetUniformScale(0.95f));
            if (rv.DashHandLeftFx != null && rv.DashHandLeftFx.IsAlive) rv.DashHandLeftFx.ClockMultiplier = wDashRateScale;
            if (rv.DashHandRightFx != null && rv.DashHandRightFx.IsAlive) rv.DashHandRightFx.ClockMultiplier = wDashRateScale;

            // T ground-slam windup & G post-throw ground energy charge loops.
            var rt = RicardoT.Of(unit);
            var rq = RicardoQ.Of(unit);
            var re = RicardoE.Of(unit);
            var rr = RicardoR.Of(unit);
            var rc = RicardoCombo.Of(unit);

            bool tWindup = visibleAlive && rt != null && unit.Casting == rt;
            bool tCounterSlam = visibleAlive && rt != null && rt.CounterSlamActive;
            bool tCharging = tWindup || tCounterSlam;
            bool gCharging = visibleAlive && rc != null && rc.Stage == RicardoComboStage.Charging;
            bool groundCharging = tCharging || gCharging;
            float chargeAuraScale = gCharging ? 1.32f : 1.15f;
            float chargeSphereScale = gCharging ? 1.38f : 1.25f;
            float chargeWindScale = gCharging ? 1.25f : 0.95f;
            SyncLoopEffect(ref rv.TChargeFx, groundCharging, AbilityVisual.RicardoGuiPaiChargeMdx, unit.Id,
                origin + Vector3.up * 0.25f, rot, destroyOnEnd: true, fx => fx.SetUniformScale(chargeAuraScale));
            if (rv.TChargeFx != null && rv.TChargeFx.IsAlive) rv.TChargeFx.SetUniformScale(chargeAuraScale);
            SyncLoopEffect(ref rv.TChargeSphereFx, groundCharging, AbilityVisual.RicardoGuardSphereMdx, unit.Id,
                origin + Vector3.up * 1.0f, rot, destroyOnEnd: true, fx => fx.SetUniformScale(chargeSphereScale));
            if (rv.TChargeSphereFx != null && rv.TChargeSphereFx.IsAlive) rv.TChargeSphereFx.SetUniformScale(chargeSphereScale);
            SyncLoopEffect(ref rv.TChargeHandFx, groundCharging, AbilityVisual.RicardoWindwalkMdx, unit.Id,
                gCharging ? origin : rhPos, rot, destroyOnEnd: true, fx => fx.SetUniformScale(chargeWindScale));
            if (rv.TChargeHandFx != null && rv.TChargeHandFx.IsAlive) rv.TChargeHandFx.SetUniformScale(chargeWindScale);

            if (tWindup && e.Animation != null && e.Clip != "spell_three")
            {
                float startAt = Mathf.Clamp(rt.WindupElapsed * 0.76f, 0f, 0.56f);
                PlayRicardoClip(e, unit, "spell_three", 0.76f, Mathf.Max(0.20f, unit.CastRemaining + 0.55f),
                    ignoresStun: true, ignoresInterrupt: false, startTime: startAt, fade: 0.05f);
            }
            else if (tCounterSlam && e.Animation != null && e.Clip != "spell_three")
            {
                float elapsed = Mathf.Max(0f, RicardoT.CounterSlamDelay - rt.CounterSlamRemaining);
                PlayRicardoClip(e, unit, "spell_three", 1.45f, rt.CounterSlamRemaining + 0.52f,
                    ignoresStun: true, ignoresInterrupt: true, startTime: Mathf.Clamp(0.28f + elapsed * 1.45f, 0.28f, 0.65f), fade: 0.04f);
            }

            // E / R / G high-speed dashes, hold stance, and landing aim reticles.
            bool ePointDash = visibleAlive && re != null && re.Stage == RicardoEStage.PointDash;
            bool eBehindDash = visibleAlive && re != null && re.Stage == RicardoEStage.BehindDash;
            bool eDashing = ePointDash || eBehindDash;
            bool rDashing = visibleAlive && rr != null && rr.Stage == RicardoRStage.Dashing;
            bool gDashing = visibleAlive && rc != null && rc.Stage == RicardoComboStage.Dashing;
            bool gHolding = visibleAlive && rc != null && rc.Stage == RicardoComboStage.Holding;
            bool gAirAim = visibleAlive && rc != null
                && (rc.Stage == RicardoComboStage.ThrowFollow || rc.Stage == RicardoComboStage.Charging
                    || rc.Stage == RicardoComboStage.SkyLeap || rc.Stage == RicardoComboStage.Dive);
            bool rAirAim = visibleAlive && rr != null
                && (rr.Stage == RicardoRStage.SkyCarry || rr.Stage == RicardoRStage.Dive);

            bool highSpeedDash = eDashing || rDashing || gDashing;
            float windScale = gDashing ? 1.35f : (rDashing ? 1.25f : 1.05f);
            SyncLoopEffect(ref rv.CouponsWindFx, highSpeedDash, AbilityVisual.RicardoWindwalkMdx, unit.Id,
                origin, rot, destroyOnEnd: true, fx => fx.SetUniformScale(windScale));
            if ((rDashing || gDashing || ePointDash) && !wasWorldPaused)
            {
                rv.CouponsBackDashTimer -= frameDt * unit.TimeScale;
                if (rv.CouponsBackDashTimer <= 0f)
                {
                    rv.CouponsBackDashTimer = ePointDash ? 0.09f : 0.08f;
                    SpawnRicardoMdx(AbilityVisual.RicardoBackDashMdx, unit, origin, rot, 0.55f, gDashing ? 1.25f : 1.15f);
                }
            }
            else if (!rDashing && !gDashing && !ePointDash)
            {
                rv.CouponsBackDashTimer = 0f;
            }

            // Landing / throw direction aim marker (R SkyCarry/Dive, G Holding throw preview, G ThrowFollow/SkyLeap/Dive).
            bool showAim = gHolding || gAirAim || rAirAim;
            Vector3 aimWorld = origin;
            float aimScale = 1.25f;
            if (gHolding)
            {
                var desired = unit.Position + rc.MoveDir * rc.ThrowDistance;
                if (world != null && world.Nav != null && world.Nav.IsLoaded
                    && !world.Nav.TraceDashSegment(unit.Position, desired, out var wallStop))
                    desired = wallStop;
                aimWorld = WorldScale.ToWorld(desired) + Vector3.up * 0.08f;
                aimScale = 1.15f;
            }
            else if (gAirAim)
            {
                aimWorld = WorldScale.ToWorld(rc.LandingPoint) + Vector3.up * 0.08f;
                aimScale = 1.50f;
            }
            else if (rAirAim)
            {
                aimWorld = WorldScale.ToWorld(rr.LandingPoint) + Vector3.up * 0.08f;
                aimScale = 1.25f;
            }
            SyncLoopEffect(ref rv.CouponsAimFx, showAim, AbilityVisual.RicardoAimMdx, unit.Id,
                aimWorld, Quaternion.identity, destroyOnEnd: true, fx => fx.SetUniformScale(aimScale));
            if (rv.CouponsAimFx != null && rv.CouponsAimFx.IsAlive)
                rv.CouponsAimFx.SetUniformScale(aimScale);

            // Purple grab-hold sphere on victim during G's 2 s unbreakable hold.
            bool showHoldSphere = false;
            Vector3 holdSpherePos = origin + Vector3.up * 0.95f;
            if (gHolding && rc.VictimId >= 0)
            {
                var vt = Drawn(rc.VictimId, out bool vHidden);
                if (vt != null && !vHidden)
                {
                    holdSpherePos = vt.position + Vector3.up * 0.95f;
                    showHoldSphere = true;
                }
                else
                {
                    var vu = world?.GetUnit(rc.VictimId);
                    if (vu != null && vu.IsAlive)
                    {
                        holdSpherePos = WorldScale.ToWorld(vu.Position) + Vector3.up * 0.95f;
                        showHoldSphere = true;
                    }
                }
            }
            SyncLoopEffect(ref rv.ComboHoldVictimFx, showHoldSphere, AbilityVisual.RicardoGuardSphereMdx, unit.Id,
                holdSpherePos, Quaternion.identity, destroyOnEnd: true, fx => fx.SetUniformScale(1.05f));

            // Keep active dash / counter-dash walk clip running cleanly.
            bool fCounterDash = rf != null && rf.Stage == RicardoFStage.CounterDash;
            bool anyChasing = wDashing || eDashing || fCounterDash || rDashing || gDashing;
            if (anyChasing && unit.IsAlive && e.Animation != null)
            {
                float walkRate = (eDashing || gDashing) ? 1.85f
                    : (rDashing || fCounterDash ? 1.75f : 1.65f * wDashRateScale);
                if (e.Clip != "walk")
                {
                    PlayRicardoClip(e, unit, "walk", walkRate, 0.25f, ignoresStun: true, ignoresInterrupt: true);
                }
                else if (wDashing && e.Animation["walk"] is AnimationState wState)
                {
                    e.ActionBaseRate = walkRate;
                    e.ActionRemaining = Mathf.Max(e.ActionRemaining, 0.15f);
                    wState.speed = walkRate * unit.TimeScale;
                }
            }
            else if (!anyChasing && e.Clip == "walk" && e.ActionRemaining > 0f)
            {
                e.ActionRemaining = 0f;
            }

            // W 3-hit driving choreography:
            //   Hit 1 (0.21s): attack_2 (crouch uppercut/hook, triggered on CueGrab)
            //   Hit 2 (0.57s): attack_1 (high kick + cross lunge, triggered at 0.36s)
            //   Hit 3 (0.90s): spell_two from 0.62s (spinning wide knockout haymaker, triggered at 0.70s)
            if (rw != null && rw.Stage == RicardoWStage.Driving && unit.IsAlive && e.Animation != null)
            {
                float el = rw.Elapsed;
                if (el >= 0.36f && el < 0.70f && e.Clip != "attack_1")
                    PlayRicardoClip(e, unit, "attack_1", 1.70f, 0.40f, ignoresStun: false, ignoresInterrupt: true, fade: 0.04f);
                else if (el >= 0.70f && e.Clip != "spell_two")
                    PlayRicardoClip(e, unit, "spell_two", 1.85f, 0.52f, ignoresStun: false, ignoresInterrupt: true, startTime: 0.62f, fade: 0.04f);
            }

            // R (Big Brother's Reprisal) phase-lock spell_four_one (1.70s: 0.49s apex -> 0.73s dive -> 0.97s landing -> 1.70s stand)
            // to SkyCarry (0.85s) -> Dive (0.28s) -> Recovery (0.42s).
            if (rr != null && unit.IsAlive && e.Animation != null
                && (rr.Stage == RicardoRStage.SkyCarry || rr.Stage == RicardoRStage.Dive || rr.Stage == RicardoRStage.Recovery))
            {
                if (e.Clip != "spell_four_one")
                    PlayRicardoClip(e, unit, "spell_four_one", 0.68f, 0.25f, ignoresStun: false, ignoresInterrupt: false, fade: 0.04f);
                if (e.Animation["spell_four_one"] is AnimationState rState)
                {
                    float targetRate;
                    if (rr.Stage == RicardoRStage.Dive)
                    {
                        if (rState.time < 0.60f) rState.time = 0.60f;
                        targetRate = 1.32f;
                    }
                    else if (rr.Stage == RicardoRStage.Recovery)
                    {
                        if (rState.time < 0.96f) rState.time = 0.96f;
                        targetRate = 1.55f;
                    }
                    else
                    {
                        targetRate = rr.Elapsed < 0.42f ? 0.68f : 0.22f;
                    }
                    e.ActionBaseRate = targetRate;
                    e.ActionRemaining = Mathf.Max(e.ActionRemaining, 0.15f);
                    rState.speed = targetRate * unit.TimeScale;
                }
            }
            else if (rr != null && !rr.Active && e.Clip == "spell_four_one" && e.ActionRemaining > 0f)
            {
                e.ActionRemaining = 0f;
            }

            // Preserve Q punch/kick clips (attack_2 / attack_1) across Q's forward lunge so movement-cancel doesn't truncate the kick.
            if (rv.QAnimHoldRemaining > 0f)
            {
                bool qLungeOrLock = (rq != null && rq.Active) || unit.LockRemaining > 0f;
                bool otherAct = (rw != null && rw.Active) || (re != null && re.Active) || (rf != null && rf.Active)
                    || (rr != null && rr.Active) || (rt != null && rt.Active) || (rc != null && rc.Active)
                    || unit.Casting != null || unit.Dash != null;
                if (!unit.IsAlive || otherAct || Simulation.IsEffectivelyStunned(unit)
                    || (!qLungeOrLock && unit.MoveTarget.HasValue))
                {
                    rv.QAnimHoldRemaining = 0f;
                }
                else
                {
                    if (!wasWorldPaused)
                        rv.QAnimHoldRemaining = Mathf.Max(0f, rv.QAnimHoldRemaining - frameDt * unit.TimeScale);
                    if (rv.QAnimHoldRemaining > 0f
                        && (e.Clip == "attack_1" || e.Clip == "attack_2" || e.Clip == "spell_two"
                            || e.Clip == "spell_five" || e.Clip == "spell_slam_one"))
                        e.ActionRemaining = Mathf.Max(e.ActionRemaining, rv.QAnimHoldRemaining);
                }
            }

            // G (COMPLETE AND TOTAL EXTERMINATION) fixed outstretched-hand grab hold (spell_slam_three),
            // ground energy charge (spell_one), and SkyLeap/Dive/Recovery phase-lock (spell_four_two).
            if (rc != null && unit.IsAlive && e.Animation != null)
            {
                if (rc.Stage == RicardoComboStage.Holding)
                {
                    // Ramp spell_slam_three from 0.14s into outstretched-hand grab pose at 0.255s and hold smoothly
                    // without letting the 0.467s loop wrap/snap back to stand_ready.
                    if (e.Clip != "spell_slam_three")
                        PlayRicardoClip(e, unit, "spell_slam_three", 0.0f, 0.50f, ignoresStun: true, ignoresInterrupt: true, startTime: 0.14f, fade: 0.04f);
                    if (e.Animation["spell_slam_three"] is AnimationState hState)
                    {
                        float holdT = rc.Elapsed < 0.12f
                            ? Mathf.Lerp(0.14f, 0.255f, rc.Elapsed / 0.12f)
                            : 0.255f + 0.015f * Mathf.Sin((rc.Elapsed - 0.12f) * 3.8f);
                        hState.time = holdT;
                        hState.speed = 0f;
                    }
                    e.ActionBaseRate = 0f;
                    e.ActionRemaining = Mathf.Max(e.ActionRemaining, 0.20f);
                }
                else if (rc.Stage == RicardoComboStage.Charging)
                {
                    if (e.Clip != "spell_one")
                        PlayRicardoClip(e, unit, "spell_one", 1.22f, rc.ChargeDuration + 0.20f, ignoresStun: true, ignoresInterrupt: true, startTime: 0.14f, fade: 0.05f);
                    if (e.Animation["spell_one"] is AnimationState chState)
                    {
                        float frac = Mathf.Clamp01(rc.Elapsed / Mathf.Max(0.15f, rc.ChargeDuration));
                        chState.time = Mathf.Lerp(0.14f, 1.28f, frac);
                        chState.speed = 0f;
                    }
                    e.ActionBaseRate = 0f;
                    e.ActionRemaining = Mathf.Max(e.ActionRemaining, 0.20f);
                }
                else if (rc.Stage == RicardoComboStage.SkyLeap || rc.Stage == RicardoComboStage.Dive || rc.Stage == RicardoComboStage.Recovery)
                {
                    if (e.Clip != "spell_four_two")
                        PlayRicardoClip(e, unit, "spell_four_two", 0.85f, 1.85f, ignoresStun: true, ignoresInterrupt: true, fade: 0.04f);
                    if (e.Animation["spell_four_two"] is AnimationState gState)
                    {
                        float targetRate;
                        if (rc.Stage == RicardoComboStage.Dive)
                        {
                            if (gState.time < 0.75f) gState.time = 0.75f;
                            targetRate = 1.80f;
                        }
                        else if (rc.Stage == RicardoComboStage.Recovery)
                        {
                            if (gState.time < 1.18f) gState.time = 1.18f;
                            targetRate = 1.15f;
                        }
                        else
                        {
                            targetRate = 0.85f;
                        }
                        e.ActionBaseRate = targetRate;
                        e.ActionRemaining = Mathf.Max(e.ActionRemaining, 0.15f);
                        gState.speed = targetRate * unit.TimeScale;
                    }
                }
            }

            if (rc != null && rc.Active && unit.IsAlive)
                QueueRicardoComboVictimCamera(e, unit, rc, world, ownUnit);

            bool activeSkill = (rq != null && rq.Active)
                || (rw != null && rw.Active)
                || (re != null && re.Active)
                || (rf != null && rf.Active)
                || (rr != null && rr.Active)
                || (rt != null && rt.Active)
                || (rc != null && rc.Active);
            return activeSkill;
        }

        void QueueRicardoComboVictimCamera(Entry ricardoEntry, Unit ricardo, RicardoCombo rc, Simulation drawnWorld, Unit viewer)
        {
            if (ricardoEntry?.Transform == null || ricardo == null || rc == null || viewer == null || rc.VictimId != viewer.Id)
                return;

            bool stageActive = rc.Stage == RicardoComboStage.ThrowFollow
                || rc.Stage == RicardoComboStage.Charging
                || rc.Stage == RicardoComboStage.SkyLeap
                || rc.Stage == RicardoComboStage.Dive
                || (rc.Stage == RicardoComboStage.Recovery && rc.Elapsed < 0.45f);
            if (!stageActive) return;

            var podiumWorld = boundClient?.World ?? drawnWorld;
            bool suppressComboCam = net != null && (net.CurrentLobbyPhase != Fbt.Net.LobbyPhase.InMatch
                || (podiumWorld != null && podiumWorld.Rounds.Enabled && podiumWorld.Rounds.MatchEnded)
                || (net.CanPreview && net.PreviewPodium));
            if (suppressComboCam) return;

            // Hide victim's own mesh, ring, and overhead chrome immediately (even when viewer.Id < ricardo.Id).
            FirstPersonHiddenUnitId = viewer.Id;
            HideCinematicChromeFor(viewer.Id, hideBar: true, hideOutline: true);
            Entry ve = (uint)viewer.Id < (uint)entries.Count ? entries[viewer.Id] : null;
            if (ve != null)
            {
                if (!ve.MeshHidden)
                {
                    ve.MeshHidden = true;
                    if (ve.Bodygroups != null) ve.Bodygroups.SetMeshHidden(true, ve.Renderers);
                    else if (ve.Renderers != null)
                        for (int i = 0; i < ve.Renderers.Length; i++)
                            if (ve.Renderers[i] != null) ve.Renderers[i].enabled = false;
                }
                if (ve.Ring != null) ve.Ring.enabled = false;
            }

            Vector3 victimPos = ve?.Transform != null ? ve.Transform.position : WorldScale.ToWorld(viewer.Position);
            Vector3 ricPos = ricardoEntry.Transform.position;

            var backOff = new Vector3(rc.MoveDir.X, 0f, rc.MoveDir.Y);
            if (backOff.sqrMagnitude < 1e-4f)
            {
                backOff = victimPos - ricPos;
                backOff.y = 0f;
            }
            if (backOff.sqrMagnitude < 1e-4f)
            {
                backOff = ricardoEntry.Transform.forward;
                backOff.y = 0f;
            }
            backOff = backOff.sqrMagnitude > 1e-4f ? backOff.normalized : Vector3.forward;

            Vector3 camPos;
            Vector3 lookTarget;
            float smoothRate;

            if (rc.Stage == RicardoComboStage.ThrowFollow)
            {
                camPos = victimPos + Vector3.up * 0.78f + backOff * 0.55f;
                lookTarget = ricPos + Vector3.up * 1.10f;
                smoothRate = 7.5f;
            }
            else if (rc.Stage == RicardoComboStage.Charging)
            {
                camPos = victimPos + Vector3.up * 0.46f + backOff * 0.68f;
                lookTarget = ricPos + Vector3.up * 1.05f;
                smoothRate = 5.5f;
            }
            else if (rc.Stage == RicardoComboStage.SkyLeap)
            {
                camPos = victimPos + Vector3.up * 0.46f + backOff * 0.68f;
                float u = Mathf.SmoothStep(0f, 1f, rc.Elapsed / Mathf.Max(0.15f, rc.LeapDuration));
                Vector3 lowLook = new Vector3(ricPos.x, victimPos.y + 1.15f, ricPos.z);
                Vector3 skyLook = ricPos + Vector3.up * 1.10f;
                lookTarget = Vector3.Lerp(lowLook, skyLook, u);
                smoothRate = 3.2f;
            }
            else if (rc.Stage == RicardoComboStage.Dive)
            {
                camPos = victimPos + Vector3.up * 0.46f + backOff * 0.68f;
                lookTarget = ricPos + Vector3.up * 0.75f;
                smoothRate = 18.0f;
            }
            else
            {
                camPos = victimPos + Vector3.up * 0.52f + backOff * 0.95f;
                lookTarget = ricPos + Vector3.up * 1.20f;
                smoothRate = 10.0f;
            }

            // Guarantee horizontal separation >= 0.65m so LookRotation(..., Vector3.up) never hits straight-up gimbal flip.
            var horiz = new Vector3(camPos.x - lookTarget.x, 0f, camPos.z - lookTarget.z);
            if (horiz.sqrMagnitude < 0.65f * 0.65f)
            {
                var pushDir = horiz.sqrMagnitude > 1e-4f ? horiz.normalized : backOff;
                camPos.x = lookTarget.x + pushDir.x * 0.65f;
                camPos.z = lookTarget.z + pushDir.z * 0.65f;
            }
            float minGroundY = WorldScale.GroundY(camPos.x, camPos.z) + 0.35f;
            if (camPos.y < minGroundY) camPos.y = minGroundY;

            QueueSideComboCamera(new SideComboCamera
            {
                Active = true,
                Position = camPos,
                LookTarget = lookTarget,
                SmoothRate = smoothRate,
                SnapOnEnter = rc.Stage == RicardoComboStage.ThrowFollow,
                SnapImmediate = false,
            });
        }

        void SyncRicardoVendettaMarkFx(Entry e, Unit unit, bool hidden)
        {
            if (unit == null) return;
            bool visibleAlive = unit.IsAlive && !hidden;

            // Overhead Mark of Vengeance (regular vendetta stacks OR Strict Rules non-removable mark).
            var vendetta = visibleAlive ? RicardoVendettaModifier.Of(unit) : null;
            var strict = visibleAlive ? RicardoStrictRulePenaltyModifier.Of(unit) : null;
            bool hasStrictMark = strict != null && strict.HasStrictMark;
            int stacks = vendetta != null ? vendetta.Stacks : 0;

            if (stacks > 0 || hasStrictMark)
            {
                bool highPriority = hasStrictMark || stacks >= RicardoTalents.TheMiddleMaxMarks
                    || (vendetta != null && vendetta.PermanentUntilConsumed);
                float baseScale = hasStrictMark && stacks >= RicardoTalents.TheMiddleMaxMarks ? 2.85f
                    : highPriority ? 2.65f
                    : stacks >= 2 ? 2.35f
                    : 2.10f;
                if (highPriority)
                    baseScale *= 1f + 0.08f * Mathf.Sin(Time.time * 5.5f);
                // wos_ricardovfx_vendettamark.mdx bakes its quad center at z=300 WC3 u (= 1.95 m * scale).
                var pos = e.Transform.position + Vector3.up * (e.HeadHeight + 0.85f - 1.95f * baseScale);
                if (!ricardoVendettaMarks.TryGetValue(unit.Id, out var fx) || fx == null || !fx.IsAlive)
                {
                    fx = VfxPlayer.Play(AbilityVisual.RicardoVendettaMarkMdx, pos, Quaternion.identity);
                    if (fx != null) fx.BindClock(unit.Id);
                    ricardoVendettaMarks[unit.Id] = fx;
                }
                if (fx != null)
                {
                    fx.SetUniformScale(baseScale);
                    fx.SetControlPoint(0, pos, Quaternion.identity);
                }
            }
            else if (ricardoVendettaMarks.TryGetValue(unit.Id, out var existingMark))
            {
                existingMark?.Destroy();
                ricardoVendettaMarks.Remove(unit.Id);
            }

            // Allied "БРАТАААН!" protective shield loop on guarded ally.
            bool familyGuarded = visibleAlive && RicardoFamilyGuardModifier.Of(unit) != null;
            if (familyGuarded)
            {
                var pos = e.Transform.position + Vector3.up * 0.9f;
                var rot = e.Transform.rotation;
                if (!ricardoFamilyGuardFx.TryGetValue(unit.Id, out var shieldFx) || shieldFx == null || !shieldFx.IsAlive)
                {
                    shieldFx = VfxPlayer.Play(AbilityVisual.RicardoShieldSilentMdx, pos, rot);
                    if (shieldFx != null)
                    {
                        shieldFx.BindClock(unit.Id);
                        shieldFx.SetUniformScale(0.95f);
                    }
                    ricardoFamilyGuardFx[unit.Id] = shieldFx;
                }
                if (shieldFx != null)
                {
                    shieldFx.SetUniformScale(0.95f);
                    shieldFx.SetControlPoint(0, pos, rot);
                }
            }
            else if (ricardoFamilyGuardFx.TryGetValue(unit.Id, out var existingShield))
            {
                existingShield?.Destroy();
                ricardoFamilyGuardFx.Remove(unit.Id);
            }
        }
    }
}
