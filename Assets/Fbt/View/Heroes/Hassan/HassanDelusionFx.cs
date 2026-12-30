using Fbt.Core;
using UnityEngine;
using static Fbt.View.UnitViews;

namespace Fbt.View
{
    /// <summary>
    /// Phase 3 anime cinematic staging for Hassan G — Zabaniya: Delusional Illusion:
    /// Beat 1 (0.00..0.72 s): tight front close-up on the victim's face with Hassan looming right behind their shoulder;
    /// Beat 2 (0.72..1.30 s): camera pulls back to a front-3/4 kill angle as Hassan drives his cursed arm straight through the chest;
    /// Beat 3 (1.30..1.78 s): impaled hold with violent directional arterial blood eruption bursting out the front chest;
    /// Beat 4 (1.78..2.40 s): violent hand rip-out with trailing blood spray and smooth pull-out back to combat.
    /// </summary>
    internal static class HassanDelusionFx
    {
        internal const string VpcfPierceThrust = "particles/custom/vespa/cu_chulain/gae_bolg_pierce.vpcf";
        internal const string VpcfArterialCrit = "particles/units/heroes/hero_phantom_assassin_persona/pa_persona_crit_impact.vpcf";
        internal const string MdxGoreBurst = "war3mapimported/bloodex2.mdx";
        internal const string MdxBloodSpray = "war3mapimported/wos_blood impact.mdx";

        internal const string SfxPierceThrust = "Okada/okada_pierce";
        internal const string SfxFleshStab = "Billy/Knives/knife_backstab_flesh";
        internal const string SfxBloodGushA = "Okada/okada_combo_blood";
        internal const string SfxBloodGushB = "Okada/okada_combo_blood_2";
        internal const string SfxBloodyKill = "MetalBat/Sfx/mb_sfx_bloody_kill";
        internal const string SfxZabaniyaShoutVo = "Hassan/Voice/vo_zabaniya_crush";

        internal const float FaceRevealEnd = 0.84f;
        internal const float ArmThrustLead = 0.32f;
        internal const float ImpaledHoldAfterPierce = 0.50f;
        internal const float WithdrawDuration = 0.42f;

        static readonly Color ArterialBright = new Color(0.95f, 0.05f, 0.07f, 0.96f);
        static readonly Color ArterialDeep = new Color(0.42f, 0.01f, 0.03f, 0.94f);
        static readonly Color ShadowCrimson = new Color(0.16f, 0.01f, 0.04f, 0.92f);
        static readonly Color CoreFlash = new Color(1.00f, 0.36f, 0.24f, 0.95f);

        internal struct FinaleArmState
        {
            public bool StretchArm;
            public bool Retracting;
            public float RetractFrac01;
            public Vector3 ArmTipWorldPos;
            public bool DrawPiercedHeart;
            public Vector3 PiercedHeartPos;
            public Quaternion PiercedHeartRot;
            public float PiercedHeartSqueeze;
        }

        internal struct FinaleBeatTracker
        {
            public int TargetId;
            public byte SessionId;
            public bool ThrustFired;
            public bool WithdrawFired;
            public float BloodSpurtTimer;
            public int BloodSpurtIdx;

            public void Reset()
            {
                TargetId = -1;
                SessionId = 0;
                ThrustFired = false;
                WithdrawFired = false;
                BloodSpurtTimer = 0f;
                BloodSpurtIdx = 0;
            }
        }

        internal static float ResolveVictimTrueHeadMeters(Unit victimUnit, Entry victimEntry)
        {
            if (victimUnit != null && !string.IsNullOrEmpty(victimUnit.Loadout))
                return Mathf.Clamp(Loadouts.HeadHeight(victimUnit.Loadout) * WorldScale.MetersPerUnit, 0.65f, 3.20f);
            if (victimEntry != null && victimEntry.HeadHeight > 0.5f)
                return Mathf.Clamp(victimEntry.HeadHeight - 0.36f, 0.95f, 2.35f);
            return 1.75f;
        }

        internal static float ResolveVictimChestY(float trueHeadMeters) =>
            Mathf.Clamp(trueHeadMeters * 0.65f, 0.45f, 2.10f);

        internal static float EvaluateFinalePoseTime(float elapsed, float pierceT, float totalDur)
        {
            float thrustStart = Mathf.Max(FaceRevealEnd + 0.14f, pierceT - ArmThrustLead);
            float withdrawStart = Mathf.Min(totalDur - 0.16f, pierceT + ImpaledHoldAfterPierce);

            // Beat 1 (0..thrustStart): menacing tall stance right behind the victim's shoulder (white skull mask upright).
            if (elapsed < thrustStart)
            {
                float u = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, thrustStart));
                return Mathf.Lerp(1.15f, 2.35f, u);
            }
            // Beat 2 & 3 (thrustStart..withdrawStart): canonical forward-lunging Zabaniya thrust pose (noble_mot t=7.45 s)
            // so the right shoulder & torso face straight forward with zero bent-elbow twist!
            if (elapsed < withdrawStart)
            {
                float u = Mathf.Clamp01((elapsed - thrustStart) / Mathf.Max(0.05f, pierceT - thrustStart));
                return Mathf.Lerp(7.32f, 7.52f, u);
            }
            // Beat 4 (withdrawStart..end): sharp pullback follow-through as Hassan rips his cursed arm free.
            {
                float u = Mathf.Clamp01((elapsed - withdrawStart) / Mathf.Max(0.05f, totalDur - withdrawStart));
                return Mathf.Lerp(8.15f, 8.85f, u);
            }
        }

        internal static FinaleArmState EvaluateFinaleArm(
            Vector3 hassanPos,
            Vector3 victimPos,
            Vector3 fwd,
            float victimTrueHeadMeters,
            float elapsed,
            float pierceT,
            float totalDur)
        {
            FinaleArmState state = default;
            float chestY = ResolveVictimChestY(victimTrueHeadMeters);
            Vector3 victimChest = victimPos + Vector3.up * chestY;
            float thrustStart = Mathf.Max(FaceRevealEnd + 0.14f, pierceT - ArmThrustLead);
            float withdrawStart = Mathf.Min(totalDur - 0.16f, pierceT + ImpaledHoldAfterPierce);
            float withdrawEnd = Mathf.Min(totalDur - 0.04f, withdrawStart + WithdrawDuration);
            if (elapsed < thrustStart || elapsed > withdrawEnd)
                return state;

            // Keep start point strictly IN FRONT of Hassan's chest so shoulder -> tip ALWAYS points forward (never twists backward!).
            Vector3 startPos = hassanPos + Vector3.up * Mathf.Lerp(chestY + 0.18f, 1.32f, 0.45f) + fwd * 0.58f;
            Vector3 frontBurst = victimChest + fwd * 0.86f;
            Vector3 returnPos = hassanPos + Vector3.up * Mathf.Lerp(chestY + 0.16f, 1.28f, 0.45f) + fwd * 0.55f;

            if (elapsed <= pierceT)
            {
                // Straight lethal thrust punching from behind through the victim's actual chest height and bursting out the front!
                // Never spawn the heart behind the victim — the heart only appears once the claws burst out the FRONT of the chest.
                float u = Mathf.Clamp01((elapsed - thrustStart) / Mathf.Max(0.04f, pierceT - thrustStart));
                float ease = Mathf.Pow(u, 0.65f);
                state.StretchArm = true;
                state.Retracting = false;
                state.ArmTipWorldPos = Vector3.Lerp(startPos, frontBurst, ease);
            }
            else if (elapsed <= withdrawStart)
            {
                // Impaled hold: claws protrude out the FRONT of the victim's chest clutching & crushing their heart right in front of them!
                float holdU = Mathf.Clamp01((elapsed - pierceT) / Mathf.Max(0.04f, withdrawStart - pierceT));
                float tremor = Mathf.Sin(elapsed * 42f) * 0.014f * (1f - holdU * 0.4f);
                state.StretchArm = true;
                state.Retracting = false;
                state.ArmTipWorldPos = frontBurst + fwd * (0.04f * holdU + tremor);
                if (holdU < 0.76f)
                {
                    state.DrawPiercedHeart = true;
                    state.PiercedHeartPos = state.ArmTipWorldPos + fwd * 0.06f;
                    state.PiercedHeartRot = Quaternion.LookRotation(fwd, Vector3.up);
                    state.PiercedHeartSqueeze = Mathf.Lerp(0.15f, 1.0f, holdU / 0.76f);
                }
            }
            else
            {
                // Violent hand yank-out ripping straight back out through the victim's chest!
                float u = Mathf.Clamp01((elapsed - withdrawStart) / Mathf.Max(0.04f, withdrawEnd - withdrawStart));
                float ease = 1f - Mathf.Pow(1f - u, 2.35f);
                state.StretchArm = true;
                state.Retracting = true;
                state.RetractFrac01 = ease;
                state.ArmTipWorldPos = Vector3.Lerp(frontBurst, returnPos, ease);
            }

            return state;
        }

        internal static float ChooseCameraSideSign(MapNavGrid nav, System.Numerics.Vector2 victimSimPos, Vector3 fwd)
        {
            if (nav == null || !nav.IsLoaded) return 1f;
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            float cRight = MeasureSideCameraNavClearance(nav, victimSimPos, (fwd * 0.90f + right * 0.43f).normalized, 450f);
            float cLeft = MeasureSideCameraNavClearance(nav, victimSimPos, (fwd * 0.90f - right * 0.43f).normalized, 450f);
            return cLeft > cRight + 35f ? -1f : 1f;
        }

        internal static SideComboCamera EvaluateFinaleCamera(
            Vector3 hassanPos,
            Vector3 victimPos,
            Vector3 fwd,
            float victimTrueHeadMeters,
            float sideSign,
            float elapsed,
            float pierceT,
            float totalDur,
            MapNavGrid nav = null,
            System.Numerics.Vector2? victimSimPos = null)
        {
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            Vector3 side = right * sideSign;
            // Frame the victim's ACTUAL face & chest height (e.g. Zenitsu 1.20 m / 0.78 m vs Okada 1.82 m / 1.18 m)!
            float faceY = Mathf.Clamp(victimTrueHeadMeters * 0.96f, 0.62f, 2.85f);
            float chestY = ResolveVictimChestY(victimTrueHeadMeters);
            float withdrawStart = Mathf.Min(totalDur - 0.16f, pierceT + ImpaledHoldAfterPierce);

            // Strictly FRONTAL dolly-out framing (NEVER orbiting 65 deg to the side!):
            // Beat 1: tight frontal face portrait (~10 deg offset so Hassan's skull mask looms right over the victim's shoulder).
            // Beat 2-4: straight frontal pull-back (~22-26 deg front-3/4) so Hassan's arm bursts straight out the chest toward camera!
            Vector3 faceFrontDir = (fwd * 0.985f + side * 0.17f).normalized;
            Vector3 pullBackFrontDir = (fwd * 0.91f + side * 0.41f).normalized;
            Vector3 impaledFrontDir = (fwd * 0.89f + side * 0.45f).normalized;
            Vector3 endFrontDir = (fwd * 0.87f + side * 0.49f).normalized;

            Vector3 faceLook = victimPos + Vector3.up * (faceY + 0.04f) - side * 0.05f - fwd * 0.08f;
            Vector3 chestLook = victimPos + Vector3.up * (chestY + 0.12f) + fwd * 0.24f - side * 0.04f;

            Vector3 anchor;
            Vector3 lookTarget;
            Vector3 relDir;
            float camDist;
            float camHeight;
            float fov;
            float roll;
            float smoothRate;
            float minClearDist;

            if (elapsed < FaceRevealEnd)
            {
                // Beat 1: Tight frontal close-up on the victim's face with Hassan standing dead behind their back!
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / FaceRevealEnd));
                anchor = victimPos;
                lookTarget = faceLook;
                relDir = Vector3.Lerp((fwd * 0.99f + side * 0.14f).normalized, faceFrontDir, u).normalized;
                camDist = Mathf.Lerp(1.38f, 1.54f, u);
                camHeight = faceY + Mathf.Lerp(0.02f, 0.06f, u);
                fov = Mathf.Lerp(31f, 33f, u);
                roll = Mathf.Lerp(0.8f, -0.8f, u) * sideSign;
                smoothRate = 18f;
                minClearDist = 1.15f;
            }
            else if (elapsed < pierceT)
            {
                // Beat 2: Camera dollies straight back from the victim's face while Hassan drives his arm straight through their chest!
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - FaceRevealEnd) / Mathf.Max(0.05f, pierceT - FaceRevealEnd)));
                anchor = victimPos + fwd * (0.14f * u);
                lookTarget = Vector3.Lerp(faceLook, chestLook, u);
                relDir = Vector3.Lerp(faceFrontDir, pullBackFrontDir, u).normalized;
                camDist = Mathf.Lerp(1.54f, 3.38f, u);
                camHeight = Mathf.Lerp(faceY + 0.06f, chestY + 0.30f, u);
                fov = Mathf.Lerp(33f, 42f, u);
                roll = Mathf.Lerp(-0.8f, -3.2f, u) * sideSign;
                smoothRate = 13f;
                minClearDist = 1.65f;
            }
            else if (elapsed < withdrawStart)
            {
                // Beat 3: Frontal impaled hold — protruding black arm, crushed heart & arterial blood blasting forward!
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - pierceT) / Mathf.Max(0.05f, withdrawStart - pierceT)));
                float punch = Mathf.Sin(u * Mathf.PI);
                anchor = victimPos + fwd * 0.14f;
                lookTarget = chestLook;
                relDir = Vector3.Lerp(pullBackFrontDir, impaledFrontDir, u).normalized;
                camDist = Mathf.Lerp(3.38f, 3.62f, u);
                camHeight = chestY + Mathf.Lerp(0.30f, 0.36f, u);
                fov = Mathf.Lerp(42f, 40.5f, u) + punch * 2.8f;
                roll = Mathf.Lerp(-3.2f, -3.8f, u) * sideSign;
                smoothRate = 16f;
                minClearDist = 1.75f;
            }
            else
            {
                // Beat 4: Violent hand yank-out & frontal pull-away back into gameplay.
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - withdrawStart) / Mathf.Max(0.05f, totalDur - withdrawStart)));
                anchor = Vector3.Lerp(victimPos + fwd * 0.14f, victimPos, u);
                lookTarget = Vector3.Lerp(chestLook, victimPos + Vector3.up * (chestY + 0.18f), u);
                relDir = Vector3.Lerp(impaledFrontDir, endFrontDir, u).normalized;
                camDist = Mathf.Lerp(3.62f, 4.45f, u);
                camHeight = chestY + Mathf.Lerp(0.36f, 1.02f, u);
                fov = Mathf.Lerp(40.5f, 49.5f, u);
                roll = Mathf.Lerp(-3.8f, 0f, u) * sideSign;
                smoothRate = 10f;
                minClearDist = 1.85f;
            }

            if (nav != null && nav.IsLoaded && victimSimPos.HasValue)
            {
                float clearM = MeasureSideCameraNavClearance(nav, victimSimPos.Value, relDir, camDist / WorldScale.MetersPerUnit) * WorldScale.MetersPerUnit;
                camDist = Mathf.Clamp(Mathf.Min(camDist, clearM - 0.30f), minClearDist, camDist);
            }

            Vector3 desiredXZ = anchor + relDir * camDist;
            float baseY = nav != null
                ? Mathf.Max(anchor.y, WorldScale.GroundY(desiredXZ.x, desiredXZ.z))
                : anchor.y;
            Vector3 camPos = new Vector3(desiredXZ.x, baseY + camHeight, desiredXZ.z);

            return new SideComboCamera
            {
                Active = true,
                Position = camPos,
                LookTarget = lookTarget,
                SmoothRate = smoothRate,
                SnapOnEnter = elapsed < 0.12f,
                SnapOnExit = false,
                FieldOfView = fov,
                DutchRollDegrees = roll,
                ExitRevealZoom = 0.86f,
                ExitRevealFov = 54f,
                NearClipPlane = 0.10f,
                HideHud = true,
            };
        }

        /// <summary>
        /// Fires synchronized Beat 2 (arm thrust + Zabaniya shout + piercing lance VFX), Beat 3 (continuous arterial
        /// blood fountain while impaled), and Beat 4 (hand yank-out blood rip + SFX + recoil shake) during Phase 3.
        /// </summary>
        internal static void StepFinaleCinematicBeats(
            ref FinaleBeatTracker tracker,
            UnitViews owner,
            SkillFxLayer fxLayer,
            Unit caster,
            HassanCombo hg,
            Vector3 hassanPos,
            Vector3 victimPos,
            Vector3 fwd,
            float victimHeadHeight,
            bool localParticipant,
            bool visible,
            float dt)
        {
            if (hg == null || caster == null) return;
            if (tracker.TargetId != hg.TargetUnitId || tracker.SessionId != hg.SessionId)
            {
                tracker.Reset();
                tracker.TargetId = hg.TargetUnitId;
                tracker.SessionId = hg.SessionId;
            }

            float elapsed = Mathf.Max(0f, hg.StageElapsed);
            float pierceT = Mathf.Max(0.45f, hg.PierceTime);
            float totalDur = Mathf.Max(pierceT + 0.55f, hg.FinaleDuration);
            float thrustStart = Mathf.Max(FaceRevealEnd + 0.14f, pierceT - ArmThrustLead);
            float withdrawStart = Mathf.Min(totalDur - 0.16f, pierceT + ImpaledHoldAfterPierce);
            float withdrawEnd = Mathf.Min(totalDur - 0.04f, withdrawStart + WithdrawDuration);

            float chestY = ResolveVictimChestY(victimHeadHeight);
            Vector3 chest = victimPos + Vector3.up * chestY;
            Vector3 exitPos = chest + fwd * 0.34f;
            Vector3 entryPos = chest - fwd * 0.24f;
            Quaternion fwdRot = Quaternion.LookRotation(fwd, Vector3.up);
            Quaternion backRot = Quaternion.LookRotation(-fwd, Vector3.up);

            // ── Beat 2 Thrust Start: arm surges through + Zabaniya shout + lance pierce VFX/SFX ──
            if (!tracker.ThrustFired && elapsed >= thrustStart)
            {
                tracker.ThrustFired = true;
                if (visible || localParticipant)
                {
                    if (fxLayer != null)
                        EmitPierceThrustStreak(fxLayer, hassanPos + Vector3.up * (chestY + 0.05f), exitPos + fwd * 0.45f, fwd);
                    SpawnDirectedVpcf(owner, VpcfPierceThrust, caster, chest - fwd * 0.10f, fwdRot, 1.15f);
                }
                if (owner != null && (visible || localParticipant) && !PhantomSounds.ShouldSuppressRealSound())
                {
                    bool spatial = !localParticipant;
                    owner.PlayPositionalSound(SfxZabaniyaShoutVo, hassanPos + Vector3.up * 1.4f, caster.TimeScale, caster.Id, 1.00f, spatial: spatial, bypassEnvironmentMuffle: localParticipant);
                    owner.PlayPositionalSound(HassanAudio.SfxZabaniyaArmSnap, chest, caster.TimeScale, caster.Id, 0.96f, spatial: spatial, bypassEnvironmentMuffle: localParticipant);
                    owner.PlayPositionalSound(SfxPierceThrust, chest, caster.TimeScale, caster.Id, 1.00f, spatial: spatial, bypassEnvironmentMuffle: localParticipant, pitchScale: 0.96f);
                }
                if (localParticipant)
                    FollowCamera.Shake(3.2f, 0.18f);
            }

            // ── Beat 3 Continuous Arterial Blood Spurts while impaled (pierceT .. withdrawStart) ──
            if ((visible || localParticipant) && fxLayer != null && elapsed >= pierceT && elapsed <= withdrawStart)
            {
                tracker.BloodSpurtTimer -= dt;
                if (tracker.BloodSpurtTimer <= 0f)
                {
                    tracker.BloodSpurtTimer = 0.068f;
                    EmitImpaledBloodSpurt(fxLayer, exitPos, fwd, tracker.BloodSpurtIdx++);
                }
            }

            // ── Beat 4 Hand Yank-Out: violent rip-back blood spray + flesh-rip SFX + recoil kick ──
            if (!tracker.WithdrawFired && elapsed >= withdrawStart)
            {
                tracker.WithdrawFired = true;
                if (visible || localParticipant)
                {
                    if (fxLayer != null)
                    {
                        EmitWithdrawBloodSpray(fxLayer, exitPos, fwd, forwardJet: true);
                        EmitWithdrawBloodSpray(fxLayer, entryPos, -fwd, forwardJet: false);
                    }
                    SpawnDirectedVpcf(owner, HassanLoadoutView.VpcfCrushBlood, caster, exitPos, fwdRot, 1.6f);
                    SpawnDirectedMdx(owner, MdxBloodSpray, caster, exitPos, fwdRot, 1.25f, 1.2f);
                    SpawnDirectedMdx(owner, HassanLoadoutView.MdxHitBlood, caster, entryPos, backRot, 1.15f, 1.1f);
                }
                if (owner != null && (visible || localParticipant) && !PhantomSounds.ShouldSuppressRealSound())
                {
                    bool spatial = !localParticipant;
                    owner.PlayPositionalSound(HassanAudio.SfxTransplantRip, chest, caster.TimeScale, caster.Id, 1.00f, spatial: spatial, bypassEnvironmentMuffle: localParticipant, pitchScale: 0.90f);
                    owner.PlayPositionalSound(HassanAudio.SfxZabaniyaGore, chest, caster.TimeScale, caster.Id, 0.90f, spatial: spatial, bypassEnvironmentMuffle: localParticipant, pitchScale: 1.14f);
                    owner.PlayPositionalSound(HassanAudio.SfxPoisonSlosh, chest, caster.TimeScale, caster.Id, 0.80f, spatial: spatial, bypassEnvironmentMuffle: localParticipant, pitchScale: 1.06f);
                }
                if (localParticipant)
                    FollowCamera.Shake(5.8f, 0.25f);
            }

            // Trailing crimson droplets flicking off the receding claws during withdraw
            if ((visible || localParticipant) && fxLayer != null && elapsed > withdrawStart && elapsed < withdrawEnd)
            {
                tracker.BloodSpurtTimer -= dt;
                if (tracker.BloodSpurtTimer <= 0f)
                {
                    tracker.BloodSpurtTimer = 0.055f;
                    EmitWithdrawBloodSpray(fxLayer, Vector3.Lerp(exitPos, entryPos, (elapsed - withdrawStart) / Mathf.Max(0.05f, withdrawEnd - withdrawStart)), -fwd, forwardJet: false);
                }
            }
        }

        /// <summary>
        /// Massive directional anime blood eruption at the exact moment Hassan's hand punches through the heart!
        /// </summary>
        internal static void EmitHeartPierceGoreBurst(
            UnitViews owner,
            SkillFxLayer fxLayer,
            Unit caster,
            Vector3 victimPos,
            Vector3 fwd,
            float victimHeadHeight)
        {
            float chestY = ResolveVictimChestY(victimHeadHeight);
            Vector3 chest = victimPos + Vector3.up * chestY;
            Vector3 exitPos = chest + fwd * 0.36f;
            Vector3 entryPos = chest - fwd * 0.22f;
            Vector3 groundSplash = victimPos + fwd * 0.65f + Vector3.up * 0.08f;
            Quaternion fwdRot = Quaternion.LookRotation(fwd, Vector3.up);
            Quaternion backRot = Quaternion.LookRotation(-fwd, Vector3.up);

            // Multi-layered authored VPCF + MDX gore eruption from the exit wound & back entry!
            SpawnDirectedVpcf(owner, HassanLoadoutView.VpcfCrushBlood, caster, exitPos, fwdRot, 2.2f);
            SpawnDirectedVpcf(owner, HassanLoadoutView.VpcfCrushBloodMist, caster, exitPos + fwd * 0.20f, fwdRot, 2.2f);
            SpawnDirectedVpcf(owner, VpcfArterialCrit, caster, exitPos, fwdRot, 1.9f);
            SpawnDirectedMdx(owner, MdxGoreBurst, caster, exitPos + fwd * 0.14f, fwdRot, 1.65f, 1.6f);
            SpawnDirectedMdx(owner, MdxBloodSpray, caster, exitPos + fwd * 0.25f, fwdRot, 1.45f, 1.4f);
            SpawnDirectedMdx(owner, HassanLoadoutView.MdxHeartCrushBurst, caster, exitPos + fwd * 0.40f, fwdRot, 1.55f, 1.5f);
            SpawnDirectedMdx(owner, HassanLoadoutView.MdxHitBlood, caster, entryPos, backRot, 1.25f, 1.2f);
            SpawnDirectedVpcf(owner, HassanLoadoutView.VpcfCrushBlood, caster, groundSplash, fwdRot, 1.8f);

            if (fxLayer == null) return;

            HassanZabaniyaFx.EmitHeartExplosionBurst(fxLayer, exitPos + fwd * 0.24f, isVictimCenter: true, executed: true);
            fxLayer.Flash(exitPos + fwd * 0.15f, new Color(1.00f, 0.08f, 0.10f, 1f), intensity: 6.5f, range: 7.2f, seconds: 0.34f);

            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            // High-velocity forward arterial blood jets spraying 1.6..3.4 m out the front of the chest!
            for (int i = 0; i < 26; i++)
            {
                float yaw = ((i % 7) - 3f) * 0.15f + (((i * 37) % 11) - 5f) * 0.028f;
                float pitch = (((i * 53) % 13) - 5.5f) * 0.068f + 0.08f;
                Vector3 dir = (fwd + right * yaw + Vector3.up * pitch).normalized;
                float speed = 3.8f + (i % 5) * 1.15f;
                bool bright = (i % 3) != 0;
                float sz = bright ? 0.20f + (i % 3) * 0.07f : 0.34f + (i % 3) * 0.10f;
                fxLayer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = bright ? SkillFxTile.Dot : SkillFxTile.Smoke,
                    Position = exitPos + right * (((i % 5) - 2f) * 0.05f) + Vector3.up * (((i % 3) - 1f) * 0.06f),
                    Velocity = dir * speed,
                    SizeFrom = new Vector2(sz, sz * (bright ? 2.4f : 1.15f)),
                    SizeTo = new Vector2(sz * 0.55f, sz * (bright ? 1.2f : 2.1f)),
                    Life = 0.42f + (i % 4) * 0.11f,
                    Drag = 2.4f,
                    Gravity = -9.5f,
                    Stretch = bright,
                    Roll = (i * 47f) % 360f,
                    Spin = bright ? 0f : ((i & 1) == 0 ? 140f : -140f),
                    From = bright ? ArterialBright : ArterialDeep,
                    To = new Color(0.24f, 0.005f, 0.015f, 0f),
                    Cover = bright ? 0.78f : 0.88f,
                });
            }

            // Crimson-black impact flash & arterial mist cloud right at the chest rupture!
            for (int i = 0; i < 10; i++)
            {
                float ang = i * (Mathf.PI * 2f / 10f);
                Vector3 ringDir = (right * Mathf.Cos(ang) + Vector3.up * Mathf.Sin(ang)) * 1.8f + fwd * 2.2f;
                fxLayer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = (i & 1) == 0 ? SkillFxTile.Star : SkillFxTile.Smoke,
                    Position = exitPos,
                    Velocity = ringDir,
                    SizeFrom = Vector2.one * 0.48f,
                    SizeTo = Vector2.one * ((i & 1) == 0 ? 0.16f : 1.05f),
                    Life = 0.24f + (i % 3) * 0.07f,
                    Drag = 4.8f,
                    Roll = ang * Mathf.Rad2Deg,
                    Spin = (i & 1) == 0 ? 90f : -120f,
                    From = (i & 1) == 0 ? CoreFlash : ArterialBright,
                    To = new Color(0.45f, 0.02f, 0.03f, 0f),
                    Cover = (i & 1) == 0 ? 0.55f : 0.84f,
                });
            }
        }

        static void EmitPierceThrustStreak(SkillFxLayer fxLayer, Vector3 start, Vector3 end, Vector3 fwd)
        {
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            fxLayer.Flash(Vector3.Lerp(start, end, 0.65f), new Color(0.95f, 0.08f, 0.14f, 1f), intensity: 4.0f, range: 5.0f, seconds: 0.22f);
            for (int i = 0; i < 10; i++)
            {
                float t = i / 9f;
                Vector3 pos = Vector3.Lerp(start, end, t);
                bool hot = (i % 3) == 0;
                float sz = 0.22f + t * 0.12f;
                fxLayer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = hot ? SkillFxTile.Dot : SkillFxTile.Smoke,
                    Position = pos + right * (((i & 1) == 0 ? 1f : -1f) * 0.06f),
                    Velocity = fwd * (5.2f + t * 2.4f),
                    SizeFrom = new Vector2(sz, sz * (hot ? 2.8f : 1.4f)),
                    SizeTo = new Vector2(sz * 0.4f, sz * 0.8f),
                    Life = 0.24f,
                    Drag = 4.0f,
                    Stretch = hot,
                    From = hot ? CoreFlash : ShadowCrimson,
                    To = new Color(0.35f, 0.01f, 0.03f, 0f),
                    Cover = hot ? 0.55f : 0.86f,
                });
            }
        }

        static void EmitImpaledBloodSpurt(SkillFxLayer fxLayer, Vector3 exitPos, Vector3 fwd, int idx)
        {
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            for (int k = 0; k < 6; k++)
            {
                int seed = idx * 7 + k * 13;
                float yaw = (((seed % 9) - 4f) * 0.14f);
                float up = 0.12f + ((seed % 5) * 0.08f);
                Vector3 dir = (fwd + right * yaw + Vector3.up * up).normalized;
                bool bright = (k & 1) == 0;
                float sz = 0.18f + (k % 3) * 0.06f;
                fxLayer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = bright ? SkillFxTile.Dot : SkillFxTile.Smoke,
                    Position = exitPos + right * (((k % 3) - 1f) * 0.04f),
                    Velocity = dir * (2.6f + (k % 3) * 0.95f),
                    SizeFrom = new Vector2(sz, sz * (bright ? 2.2f : 1.1f)),
                    SizeTo = new Vector2(sz * 0.5f, sz * (bright ? 1.1f : 1.9f)),
                    Life = 0.36f + (k % 3) * 0.08f,
                    Drag = 2.6f,
                    Gravity = -10.5f,
                    Stretch = bright,
                    From = bright ? ArterialBright : ArterialDeep,
                    To = new Color(0.22f, 0.005f, 0.015f, 0f),
                    Cover = bright ? 0.76f : 0.88f,
                });
            }
        }

        static void EmitWithdrawBloodSpray(SkillFxLayer fxLayer, Vector3 origin, Vector3 sprayDir, bool forwardJet)
        {
            Vector3 right = Vector3.Cross(Vector3.up, sprayDir).normalized;
            if (forwardJet)
                fxLayer.Flash(origin, new Color(0.95f, 0.06f, 0.09f, 1f), intensity: 4.2f, range: 5.2f, seconds: 0.20f);
            int count = forwardJet ? 14 : 9;
            for (int i = 0; i < count; i++)
            {
                float yaw = (((i * 29) % 11) - 5f) * 0.14f;
                float up = 0.06f + (((i * 17) % 7) - 2f) * 0.09f;
                Vector3 dir = (sprayDir + right * yaw + Vector3.up * up).normalized;
                bool bright = (i & 1) == 0;
                float sz = 0.20f + (i % 3) * 0.07f;
                fxLayer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = bright ? SkillFxTile.Dot : SkillFxTile.Smoke,
                    Position = origin,
                    Velocity = dir * ((forwardJet ? 3.4f : 2.8f) + (i % 4) * 0.85f),
                    SizeFrom = new Vector2(sz, sz * (bright ? 2.4f : 1.15f)),
                    SizeTo = new Vector2(sz * 0.45f, sz * (bright ? 1.15f : 1.95f)),
                    Life = 0.38f + (i % 3) * 0.10f,
                    Drag = 2.5f,
                    Gravity = -10.0f,
                    Stretch = bright,
                    From = bright ? ArterialBright : ArterialDeep,
                    To = new Color(0.20f, 0.005f, 0.012f, 0f),
                    Cover = bright ? 0.78f : 0.88f,
                });
            }
        }

        static void SpawnDirectedVpcf(UnitViews owner, string path, Unit caster, Vector3 pos, Quaternion rot, float lifetimeSec)
        {
            var fx = owner != null
                ? owner.SpawnTimed(path, caster, -1, null, lifetimeSec, pos, rot)
                : VfxPlayer.Play(path, pos, rot);
            if (fx != null && owner == null && caster != null)
                fx.BindClock(caster.Id, 1f);
        }

        static void SpawnDirectedMdx(UnitViews owner, string path, Unit caster, Vector3 pos, Quaternion rot, float mdxScale, float lifetimeSec)
        {
            var fx = owner != null
                ? owner.SpawnTimed(path, caster, -1, null, lifetimeSec, pos, rot)
                : VfxPlayer.Play(path, pos, rot);
            if (fx == null) return;
            if (mdxScale > 0f && Mathf.Abs(mdxScale - 1f) > 1e-3f)
                fx.Scale = mdxScale;
            if (owner == null && caster != null)
                fx.BindClock(caster.Id, 1f);
        }

        internal struct FinaleStepOutput
        {
            public bool HasPose;
            public float PoseTimeSec;
            public float PoseFadeSec;
            public FinaleArmState Arm;
        }

        internal static FinaleStepOutput StepFinalePresentation(
            ref FinaleBeatTracker beatTracker,
            ref int camTargetId,
            ref float camSideSign,
            UnitViews owner,
            UnitViews.Entry hassanEntry,
            SkillFxLayer fxLayer,
            Simulation drawnWorld,
            Unit unit,
            HassanCombo hg,
            Unit ownUnit,
            bool hidden)
        {
            var output = new FinaleStepOutput();
            var victimUnit = drawnWorld.GetUnit(hg.TargetUnitId);
            var victimEntry = owner != null && (uint)hg.TargetUnitId < (uint)owner.entries.Count ? owner.entries[hg.TargetUnitId] : null;
            Vector3 hassanPos = hassanEntry.Transform.position;
            Vector3 victimPos = victimEntry?.Transform != null
                ? victimEntry.Transform.position
                : (victimUnit != null ? WorldScale.ToWorld(victimUnit.Position) : hassanPos + hassanEntry.Transform.forward * 0.95f);
            float victimHeadH = ResolveVictimTrueHeadMeters(victimUnit, victimEntry);

            Vector3 fwd = new Vector3(hg.FinaleVictimFacing.X, 0f, hg.FinaleVictimFacing.Y);
            if (fwd.sqrMagnitude < 1e-4f) fwd = hassanEntry.Transform.forward;
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;

            float elapsed = Mathf.Max(0f, hg.StageElapsed);
            float pierceT = Mathf.Max(0.45f, hg.PierceTime);
            float totalDur = Mathf.Max(pierceT + 0.55f, hg.FinaleDuration);

            if (!hidden)
            {
                output.HasPose = true;
                output.PoseTimeSec = EvaluateFinalePoseTime(elapsed, pierceT, totalDur);
                output.PoseFadeSec = elapsed < 0.06f ? 0.04f : 0f;
            }

            if (!hidden && !hassanEntry.MeshHidden)
                output.Arm = EvaluateFinaleArm(hassanPos, victimPos, fwd, victimHeadH, elapsed, pierceT, totalDur);

            bool localParticipant = ownUnit != null && (ownUnit.Id == hg.TargetUnitId || ownUnit.Id == unit.Id);
            float dt = owner != null ? (owner.wasWorldPaused ? 0f : owner.frameDt) : Time.deltaTime;
            StepFinaleCinematicBeats(
                ref beatTracker, owner, fxLayer, unit, hg,
                hassanPos, victimPos, fwd, victimHeadH,
                localParticipant, !hidden, dt);

            if (localParticipant && owner != null && owner.IsMatchCameraEligibleForCinematic())
            {
                if (camTargetId != hg.TargetUnitId)
                {
                    camTargetId = hg.TargetUnitId;
                    camSideSign = victimUnit != null
                        ? ChooseCameraSideSign(drawnWorld.Nav, victimUnit.Position, fwd)
                        : 1f;
                }

                var sideCam = EvaluateFinaleCamera(
                    hassanPos, victimPos, fwd, victimHeadH, camSideSign,
                    elapsed, pierceT, totalDur, drawnWorld.Nav, victimUnit?.Position);
                owner.QueueSideComboCamera(sideCam);
            }

            return output;
        }
    }
}
