using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        internal sealed class VespaComboPoseRig
        {
            public bool Searched;
            public Transform Root;
            public Transform Hips, Spine, Chest, Neck, Head;
            public Transform ShoulderL, UpperArmL, LowerArmL, HandL;
            public Transform ShoulderR, UpperArmR, LowerArmR, HandR;
            public Transform UpperLegL, LowerLegL, UpperLegR, LowerLegR;
            public Transform CoatL0, CoatL1, CoatL3, CoatR0, CoatR1, CoatR3;
            public Transform Katana, Harpoon, Scabbard;
            public Transform[] LeftFingers;
            public Transform[] LeftThumb;
        }

        internal static VespaComboPoseRig BuildVespaComboPoseRig(Transform root)
        {
            var rig = new VespaComboPoseRig { Searched = true, Root = root };
            if (root == null) return rig;

            var all = root.GetComponentsInChildren<Transform>(true);
            var fingersL = new List<Transform>(12);
            var thumbL = new List<Transform>(3);
            for (int i = 0; i < all.Length; i++)
            {
                var t = all[i];
                switch (t.name)
                {
                    case "hips": rig.Hips = t; break;
                    case "spine": rig.Spine = t; break;
                    case "chest": rig.Chest = t; break;
                    case "neck": rig.Neck = t; break;
                    case "head": rig.Head = t; break;
                    case "shoulder.L": rig.ShoulderL = t; break;
                    case "upper_arm.L": rig.UpperArmL = t; break;
                    case "lower_arm.L": rig.LowerArmL = t; break;
                    case "hand.L": rig.HandL = t; break;
                    case "shoulder.R": rig.ShoulderR = t; break;
                    case "upper_arm.R": rig.UpperArmR = t; break;
                    case "lower_arm.R": rig.LowerArmR = t; break;
                    case "hand.R": rig.HandR = t; break;
                    case "upper_leg.L": rig.UpperLegL = t; break;
                    case "lower_leg.L": rig.LowerLegL = t; break;
                    case "upper_leg.R": rig.UpperLegR = t; break;
                    case "lower_leg.R": rig.LowerLegR = t; break;
                    case "Coat.l": rig.CoatL0 = t; break;
                    case "Coat.l.001": rig.CoatL1 = t; break;
                    case "Coat.l.003": rig.CoatL3 = t; break;
                    case "Coat.r": rig.CoatR0 = t; break;
                    case "Coat.r.001": rig.CoatR1 = t; break;
                    case "Coat.r.003": rig.CoatR3 = t; break;
                    case "katana": rig.Katana = t; break;
                    case "weapon": rig.Harpoon = t; break;
                    case "scabbard": rig.Scabbard = t; break;
                    default:
                    {
                        string n = t.name;
                        if (n.EndsWith(".L"))
                        {
                            if (n.StartsWith("index_") || n.StartsWith("middle_") || n.StartsWith("ring_") || n.StartsWith("little_"))
                                fingersL.Add(t);
                            else if (n.StartsWith("thumb_"))
                                thumbL.Add(t);
                        }
                        break;
                    }
                }
            }
            rig.LeftFingers = fingersL.Count > 0 ? fingersL.ToArray() : null;
            rig.LeftThumb = thumbL.Count > 0 ? thumbL.ToArray() : null;
            return rig;
        }

        static void ResolveVespaComboPoseRig(Entry e, VespaLoadoutView vv)
        {
            if (vv.ComboPoseRig != null && vv.ComboPoseRig.Searched) return;
            vv.ComboPoseRig = BuildVespaComboPoseRig(e?.Transform);
        }

        static AudioSource EnsureVespaComboGlobalAudio(Entry e, VespaLoadoutView vv)
        {
            if (vv.ComboGlobalAudio != null) return vv.ComboGlobalAudio;
            if (e?.Transform == null) return null;
            // Attach to root Transform (not "Audio" child) with spatial=false so everyone hears it globally without low-pass muffling.
            vv.ComboGlobalAudio = AddAudioSource(e.Transform.gameObject, spatial: false);
            return vv.ComboGlobalAudio;
        }

        static void PlayVespaGlobalSound(Entry e, VespaLoadoutView vv, string clipPath, float volumeScale = 1f)
        {
            if (string.IsNullOrEmpty(clipPath) || e == null || vv == null) return;
            var src = EnsureVespaComboGlobalAudio(e, vv);
            if (src == null || !src.isActiveAndEnabled) return;
            var clip = LoadClip(clipPath, defaultIkkiFolder: false);
            if (clip != null)
                src.PlayOneShot(clip, GameSettings.Current.SfxVolume * volumeScale);
        }

        static void HideComboGlint(VespaLoadoutView vv)
        {
            if (vv?.ComboGlintObj != null && vv.ComboGlintObj.activeSelf)
                vv.ComboGlintObj.SetActive(false);
        }

        static void CleanupVespaCombo(VespaLoadoutView vv)
        {
            if (vv == null) return;
            if (vv.ComboGlobalAudio != null) { Destroy(vv.ComboGlobalAudio); vv.ComboGlobalAudio = null; }
            if (vv.ComboGlintObj != null) { Destroy(vv.ComboGlintObj); vv.ComboGlintObj = null; }
            vv.ComboPoseRig = null;
        }

        void ResolveVespaComboHarpoon(
            Simulation drawnWorld,
            Unit unit,
            Unit viewer,
            VespaCombo vc,
            out bool showWorldHarpoon,
            out Vector3 worldPos,
            out Quaternion worldRot,
            out Quaternion flatRot,
            out Vector3 harpoonScale,
            out Projectile activeProj)
        {
            showWorldHarpoon = false;
            worldPos = default;
            worldRot = Quaternion.identity;
            flatRot = Quaternion.identity;
            harpoonScale = VespaHarpoonFlyingScale * 1.12f;
            activeProj = null;

            if (vc.Stage == VespaComboStage.HarpoonFlight)
            {
                for (int i = 0; i < drawnWorld.Projectiles.Count; i++)
                {
                    if (drawnWorld.Projectiles[i].Id == vc.ActiveProjectileId)
                    {
                        activeProj = drawnWorld.Projectiles[i];
                        break;
                    }
                }
                if (activeProj != null)
                {
                    bool ownProj = boundClient != null && IsLocalOwned(drawnWorld, drawnWorld.GetUnit(activeProj.SourceId), boundClient.OwnUnitId);
                    var projSimPos = SampleTrackedProjectileSimPos(activeProj, drawnWorld, frameInterpT, ownProj, out _, out _);
                    // Combo throw is globally telegraphed unless suppressed by Len; show flying harpoon when visible or to teammates.
                    bool revealProj = unit.RevealsOwnerToEnemies && !drawnWorld.HasLenStealth(unit);
                    bool visible = viewer == null || unit.Team == viewer.Team || IsPointVisible(projSimPos) || revealProj;
                    if (visible)
                    {
                        worldPos = WorldScale.ToWorld(projSimPos) + Vector3.up * VespaHarpoonHeight;
                        var dir = new Vector3(activeProj.Direction.X, 0f, activeProj.Direction.Y);
                        worldRot = dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir) : Quaternion.identity;
                        flatRot = worldRot;
                        showWorldHarpoon = true;
                    }
                }
            }
            else if (vc.Stage == VespaComboStage.Pursuit)
            {
                // Overshoot from victim through to HarpoonEndPos behind the victim's back in the first 35% of Pursuit,
                // then hover spinning vibrantly in midair until Vespa arrives and catches it.
                float overshootT = Mathf.Clamp01(vc.StageProgress / 0.35f);
                var simPos = System.Numerics.Vector2.Lerp(vc.VictimAnchor, vc.HarpoonEndPos, overshootT);
                bool revealPursuit = unit.RevealsOwnerToEnemies && !drawnWorld.HasLenStealth(unit);
                bool visible = viewer == null || unit.Team == viewer.Team || IsPointVisible(simPos) || revealPursuit;
                if (visible)
                {
                    float hoverBob = overshootT >= 1f ? Mathf.Sin(vc.StageProgress * Mathf.PI * 6f) * 0.08f : 0f;
                    worldPos = WorldScale.ToWorld(simPos) + Vector3.up * (VespaHarpoonHeight + 0.12f + hoverBob);
                    var dir = new Vector3(vc.ThrowDirection.X, 0f, vc.ThrowDirection.Y);
                    flatRot = dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir) : Quaternion.identity;
                    float spin = overshootT >= 1f ? (vc.StageProgress - 0.35f) * 540f : 0f;
                    worldRot = flatRot * Quaternion.Euler(overshootT >= 1f ? 10f : 0f, 0f, spin);
                    showWorldHarpoon = true;
                }
            }
        }

        bool ShowVespaCombo(
            Entry e,
            int entryIndex,
            VespaLoadoutView vv,
            Simulation drawnWorld,
            Unit unit,
            bool usePredicted,
            bool ownShake,
            bool hidden,
            Unit viewer,
            bool casterVisible,
            Vector3 casterGround,
            Quaternion casterRot)
        {
            var vc = VespaCombo.Of(unit);
            if (vc == null)
            {
                HideComboGlint(vv);
                return false;
            }

            if (vv.ComboGlobalAudio != null)
            {
                if (wasWorldPaused && vv.ComboGlobalAudio.isPlaying) vv.ComboGlobalAudio.Pause();
                else if (!wasWorldPaused) vv.ComboGlobalAudio.UnPause();
            }

            var prevStage = vv.SeenComboStage;
            var stage = vc.Stage;
            vv.SeenComboStage = stage;

            bool localGlobalAudio = !ownShake && drawnWorld.HasLenStealth(unit);
            // Stage entry cues (global 2D cues on Windup & Throw unless localized by Len).
            if (stage != prevStage && unit.IsAlive)
            {
                if (stage == VespaComboStage.Windup)
                {
                    string vo = PickVespaVoice(vv, VespaVoiceFCast);
                    if (!localGlobalAudio)
                    {
                        PlayVespaGlobalSound(e, vv, vo, 1.0f);
                        PlayVespaGlobalSound(e, vv, "Vespa/vespa_r_recall", 0.90f);
                    }
                    else if (casterVisible)
                    {
                        PlaySound(e, vo, 1.0f);
                        PlaySound(e, "Vespa/vespa_r_recall", 0.90f);
                    }
                    if (ownShake) FollowCamera.Shake(3.5f, 0.25f);
                }
                else if (stage == VespaComboStage.Pursuit)
                {
                    Entry victimEntry = vc.VictimId >= 0 && vc.VictimId < entries.Count ? entries[vc.VictimId] : null;
                    if (victimEntry != null && !victimEntry.HiddenByFog && victimEntry.Transform != null && victimEntry.Transform.gameObject.activeSelf)
                    {
                        var vHit = HitPos(victimEntry, 1.0f);
                        var throwDir = new Vector3(vc.ThrowDirection.X, 0f, vc.ThrowDirection.Y);
                        var hitRot = throwDir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(throwDir) : casterRot;
                        PlaySound(victimEntry, "Vespa/vespa_r_hit");
                        SpawnVespaMdx(unit, AbilityVisual.VespaThrustImpactMdx, vHit, hitRot, 0.85f, 1.2f, 0.9f);
                        SpawnVespaCrossSlash(unit, vHit, hitRot, 10, 14, 1.85f);
                        SpawnVespaBlood(unit, vHit, throwDir, 1.8f);
                    }
                    if (casterVisible)
                    {
                        PlaySound(e, "Vespa/vespa_w_dash", 1.1f);
                        SpawnVespaMdx(unit, AbilityVisual.VespaFStartDashMdx, casterGround, casterRot, 1.15f, 1.2f, 0.65f);
                    }
                    if (ownShake) FollowCamera.Shake(7.0f, 0.22f);
                }
                else if (stage == VespaComboStage.FinisherWindup)
                {
                    if (casterVisible)
                    {
                        PlayVespaVoicePool(e, vv, VespaVoiceFFinisher, priority: 3);
                        PlaySound(e, "Vespa/vespa_r_recall", 0.95f);
                    }
                }
                else if (stage == VespaComboStage.FinisherDash)
                {
                    if (casterVisible)
                        PlaySound(e, "Vespa/vespa_e2_dash", 1.0f);
                }
            }

            // Global throw release sound + launch slash (localized by Len).
            if (NewVespaEvent(vc.LastThrowTick, usePredicted, ref vv.SeenComboThrowTick))
            {
                if (!localGlobalAudio)
                {
                    PlayVespaGlobalSound(e, vv, "Vespa/vespa_pierce_2", 1.05f);
                    PlayVespaGlobalSound(e, vv, "Vespa/vespa_e2_dash", 0.95f);
                }
                else if (casterVisible)
                {
                    PlaySound(e, "Vespa/vespa_pierce_2", 1.05f);
                    PlaySound(e, "Vespa/vespa_e2_dash", 0.95f);
                }
                if (casterVisible)
                {
                    var dir = new Vector3(vc.ThrowDirection.X, 0f, vc.ThrowDirection.Y);
                    var dirRot = dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir) : casterRot;
                    SpawnVespaLinearSlash(unit, casterGround + Vector3.up * VespaHarpoonHeight + dir.normalized * 1.1f, dirRot, 8, 1.85f);
                }
                if (ownShake) FollowCamera.Shake(6.5f, 0.22f);
            }

            // Behind-the-back harpoon catch cue.
            if (NewVespaEvent(vc.LastCatchTick, usePredicted, ref vv.SeenComboCatchTick))
            {
                if (casterVisible)
                {
                    PlayVespaVoice(e, vv, VespaVoiceCatch, priority: 2);
                    PlaySound(e, "Vespa/vespa_slash_1", 0.85f);
                    SpawnVespaLinearSlash(unit, HitPos(e, 1.1f), casterRot, 8, 1.55f);
                }
                if (ownShake) FollowCamera.Shake(4.5f, 0.14f);
            }

            // Forward-and-back cross slashes through the victim.
            if (NewVespaEvent(vc.LastSlashTick, usePredicted, ref vv.SeenComboSlashTick))
            {
                var startPos = WorldScale.ToWorld(vc.StageStartPos) + Vector3.up * 0.95f;
                var endPos = WorldScale.ToWorld(vc.StageEndPos) + Vector3.up * 0.95f;
                var delta = endPos - startPos;
                var slopeRot = delta.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(delta.normalized, Vector3.up) : casterRot;
                var midPos = (startPos + endPos) * 0.5f;
                float slashLen = delta.magnitude;

                if (casterVisible)
                {
                    float slashScale = Mathf.Clamp(slashLen / 2.5f, 0.85f, 2.8f);
                    SpawnVespaMdx(unit, AbilityVisual.VespaFSlashMdx, midPos, slopeRot, slashScale, 1.45f, 0.95f);
                    SpawnVespaLinearSlash(unit, midPos + Vector3.up * 0.25f, slopeRot, (vc.SlashIndex % 2 == 0) ? 10 : 14, 1.75f);
                    PlaySound(e, PickVespaSlashSound(vv), 1.0f);
                    PlaySound(e, "Vespa/vespa_flurry_hit", 0.85f);
                    if (vc.SlashIndex == 1)
                        PlayVespaVoicePool(e, vv, VespaVoiceFFlurry, priority: 2);
                }
                Entry victimEntry = vc.VictimId >= 0 && vc.VictimId < entries.Count ? entries[vc.VictimId] : null;
                if (victimEntry != null && !victimEntry.HiddenByFog && victimEntry.Transform != null && victimEntry.Transform.gameObject.activeSelf)
                {
                    var vHit = HitPos(victimEntry, 1.0f);
                    SpawnVespaMdx(unit, AbilityVisual.VespaThrustImpactMdx, vHit, slopeRot, 0.72f, 1.25f, 0.75f);
                    SpawnVespaBlood(unit, vHit, delta, 1.3f);
                }
                if (ownShake || (viewer != null && viewer.Id == vc.VictimId))
                    FollowCamera.Shake(5.5f, 0.14f);
            }

            // Stage 1 of Rend Space: initial razor cut + space splits violently open while enemy is frozen for 0.55s!
            if (NewVespaEvent(vc.LastRendSpaceCutTick, usePredicted, ref vv.SeenComboRendCutTick))
            {
                var cutDir3 = new Vector3(vc.LastRendSpaceDir.X, 0f, vc.LastRendSpaceDir.Y);
                if (cutDir3.sqrMagnitude > 1e-6f) cutDir3.Normalize();
                else cutDir3 = casterRot * Vector3.forward;

                Entry victimEntry = vc.LastRendSpaceVictimId >= 0 && vc.LastRendSpaceVictimId < entries.Count
                    ? entries[vc.LastRendSpaceVictimId] : null;
                Vector3 victimGround = victimEntry?.Transform != null
                    ? victimEntry.Transform.position
                    : WorldScale.ToWorld(vc.LastRendSpacePos);
                float neckH = victimEntry != null ? Mathf.Clamp(victimEntry.HeadHeight - 0.55f, 1.15f, 1.85f) : 1.45f;
                Vector3 cutCenter = victimGround + Vector3.up * neckH;

                bool participant = viewer != null && (viewer.Id == unit.Id || viewer.Id == vc.LastRendSpaceVictimId);
                bool effectVisible = participant || casterVisible
                    || (victimEntry != null && !victimEntry.HiddenByFog)
                    || IsPointVisible(vc.LastRendSpacePos);

                if (effectVisible)
                {
                    // Participants already see the full-screen spatial shear cut; omit the 3D laser bar for them so no misaligned rope crosses it.
                    SpawnRendSpaceWorldFx(unit.Id, cutCenter, cutDir3, vc.RendFreezeDuration + vc.RendHoldDuration * 0.65f, showWorldLaser: !participant);
                    if (participant)
                    {
                        PlayVespaGlobalSound(e, vv, "Vespa/vespa_r_rip", 1.10f);
                        PlayVespaGlobalSound(e, vv, "Vespa/vespa_slash_4", 0.95f);
                    }
                    else
                    {
                        PlayPositionalSound("Vespa/vespa_r_rip", cutCenter, unit.TimeScale, unit.Id);
                    }
                }
                if (participant)
                    FollowCamera.Shake(10.0f, 0.24f);
            }

            // Stage 2 of Rend Space (after the 0.55s freeze): space snaps shut, lethal finisher hits, head flies off!
            if (NewVespaEvent(vc.LastRendSpaceTick, usePredicted, ref vv.SeenComboRendTick))
            {
                var cutDir3 = new Vector3(vc.LastRendSpaceDir.X, 0f, vc.LastRendSpaceDir.Y);
                if (cutDir3.sqrMagnitude > 1e-6f) cutDir3.Normalize();
                else cutDir3 = casterRot * Vector3.forward;
                var cutRot = Quaternion.LookRotation(cutDir3, Vector3.up);

                Entry victimEntry = vc.LastRendSpaceVictimId >= 0 && vc.LastRendSpaceVictimId < entries.Count
                    ? entries[vc.LastRendSpaceVictimId] : null;
                Unit victimUnit = vc.LastRendSpaceVictimId >= 0 ? drawnWorld.GetUnit(vc.LastRendSpaceVictimId) : null;
                Vector3 victimGround = victimEntry?.Transform != null
                    ? victimEntry.Transform.position
                    : WorldScale.ToWorld(vc.LastRendSpacePos);
                float neckH = victimEntry != null ? Mathf.Clamp(victimEntry.HeadHeight - 0.55f, 1.15f, 1.85f) : 1.45f;
                Vector3 cutCenter = victimGround + Vector3.up * neckH;

                bool participant = viewer != null && (viewer.Id == unit.Id || viewer.Id == vc.LastRendSpaceVictimId);
                bool effectVisible = participant || casterVisible
                    || (victimEntry != null && !victimEntry.HiddenByFog)
                    || IsPointVisible(vc.LastRendSpacePos);

                if (effectVisible)
                {
                    SpawnVespaMdx(unit, AbilityVisual.VespaTremorBurstMdx, cutCenter, cutRot, 1.05f, 1.1f, 0.95f);
                    SpawnTimed(AbilityVisual.VespaCracksEffect, unit, -1, null, 2.4f, victimGround, Quaternion.identity);
                    SpawnVespaCrossSlash(unit, cutCenter, cutRot, 8, 12, 2.15f);
                    SpawnVespaBlood(unit, cutCenter, cutDir3, 2.5f);

                    if (participant)
                    {
                        PlayVespaGlobalSound(e, vv, "Vespa/vespa_jump_crash", 1.15f);
                        PlayVespaGlobalSound(e, vv, "Vespa/vespa_f_thunder_tail", 1.0f);
                        PlayVespaGlobalSound(e, vv, "Vespa/vespa_r_rip", 0.95f);
                    }
                    else
                    {
                        PlayPositionalSound("Vespa/vespa_jump_crash", cutCenter, unit.TimeScale, unit.Id);
                        PlayPositionalSound("Vespa/vespa_f_thunder_tail", cutCenter, unit.TimeScale, unit.Id);
                    }
                }

                if (participant)
                    FollowCamera.Shake(13.5f, 0.36f);

                // Real 3D model decapitation strictly on lethal kills.
                if (vc.LastRendSpaceLethal && victimEntry != null && victimUnit != null && effectVisible)
                {
                    TriggerDecapitation(victimEntry, victimUnit, cutDir3);
                }
            }

            if (!vc.Active || !unit.IsAlive)
            {
                HideComboGlint(vv);
                vv.ComboAfterimageAccum = 0f;
                vv.ComboCamSide = 0;
                return false;
            }

            // Freeze the victim's animation dead-still during the 0.55s RendSpaceFreeze!
            if (stage == VespaComboStage.RendSpaceFreeze && vc.VictimId >= 0 && vc.VictimId < entries.Count)
            {
                var vEntry = entries[vc.VictimId];
                if (vEntry?.Animation != null && !string.IsNullOrEmpty(vEntry.Clip) && vEntry.Animation[vEntry.Clip] is AnimationState vSt)
                    vSt.speed = 0f;
            }

            // Keep base animation synced to each combo stage (procedural pose offsets layer on top in LateUpdate).
            SyncVespaComboBaseClip(e, unit, vc);

            // Golden 4-point star glint at weapon tip during FinisherWindup (Frame 3)!
            UpdateVespaComboGlint(e, vv, vc, casterVisible);

            // Dense golden afterimage clones during supersonic Pursuit, SlashDash, and FinisherDash!
            bool highSpeedComboMove = casterVisible && !e.MeshHidden
                && (stage == VespaComboStage.Pursuit || stage == VespaComboStage.SlashDash || stage == VespaComboStage.FinisherDash);
            if (highSpeedComboMove && frameDt > 0f)
            {
                vv.ComboAfterimageAccum += frameDt * unit.TimeScale;
                float interval = stage == VespaComboStage.Pursuit ? 0.032f : 0.024f;
                if (vv.ComboAfterimageAccum >= interval)
                {
                    vv.ComboAfterimageAccum %= interval;
                    var animState = e.Animation != null && e.Clip != null ? e.Animation[e.Clip] : null;
                    float clipTime = animState != null && animState.length > 0f ? Mathf.Repeat(animState.time, animState.length) : 0f;
                    SpawnIkkiAfterimage(
                        e.ModelPrefab != null ? e.ModelPrefab : (vespaModel != null ? vespaModel : unitModel),
                        e.Transform.position,
                        e.Transform.rotation,
                        e.Clip ?? "lancer2_walk1",
                        clipTime,
                        entryIndex,
                        unit.TimeScale,
                        animRate: 0f,
                        freezeDuration: 0.06f,
                        startAlpha: 0.78f,
                        fadeDelay: 0f,
                        fadeDuration: 0.42f,
                        tint: new Color(1.38f, 1.20f, 0.52f, 1f),
                        hideHarpoon: vc.HarpoonDetached,
                        glow: new Color(2.0f, 1.52f, 0.16f, 0.92f));
                }
            }
            else
            {
                vv.ComboAfterimageAccum = 0f;
            }

            // Cinematic Limbus Company side-view camera for Vespa and the hit victim (everyone else keeps top-down view).
            bool isComboParticipant = viewer != null
                && (viewer.Id == unit.Id || viewer.Id == vc.VictimId || viewer.Id == vc.LastRendSpaceVictimId);
            var podiumWorld = boundClient?.World ?? drawnWorld;
            bool suppressScreenFx = net != null && (net.CurrentLobbyPhase != Fbt.Net.LobbyPhase.InMatch
                || (podiumWorld != null && podiumWorld.Rounds.Enabled && podiumWorld.Rounds.MatchEnded)
                || (net.CanPreview && net.PreviewPodium));
            if (stage >= VespaComboStage.Pursuit && isComboParticipant && !suppressScreenFx)
            {
                QueueVespaSideCamera(e, vv, vc, drawnWorld);
            }

            // Screen-space Rend Space post-process for Vespa and the victim across both Freeze (0.55s) and Snapback Hold (0.50s)!
            if ((stage == VespaComboStage.RendSpaceFreeze || stage == VespaComboStage.RendSpaceHold) && isComboParticipant && !suppressScreenFx)
            {
                QueueRendSpaceScreenFx(vc, drawnWorld);
            }

            return true;
        }

        void SyncVespaComboBaseClip(Entry e, Unit unit, VespaCombo vc)
        {
            if (e.Animation == null) return;
            string desiredClip;
            float speed;
            float fixedTime = -1f;

            switch (vc.Stage)
            {
                case VespaComboStage.Windup:
                    desiredClip = "lancer2_gae_bolg_cast";
                    fixedTime = Mathf.Lerp(0.18f, 0.72f, vc.StageProgress);
                    speed = 0f;
                    break;
                case VespaComboStage.HarpoonFlight:
                    desiredClip = "lancer2_gae_bolg_cast";
                    fixedTime = Mathf.Lerp(0.88f, 1.05f, vc.StageProgress);
                    speed = 0f;
                    break;
                case VespaComboStage.Pursuit:
                    desiredClip = "lancer2_walk1";
                    speed = 3.2f * unit.TimeScale;
                    break;
                case VespaComboStage.CatchPause:
                    desiredClip = "lancer2_jump_end1";
                    fixedTime = Mathf.Lerp(0.16f, 0.42f, vc.StageProgress);
                    speed = 0f;
                    break;
                case VespaComboStage.SlashDash:
                case VespaComboStage.SlashPause:
                    if (vc.SlashIndex % 2 == 0)
                    {
                        desiredClip = "lancer2_pierce";
                        fixedTime = vc.Stage == VespaComboStage.SlashDash ? 0.36f : 0.48f;
                    }
                    else
                    {
                        desiredClip = "lancer2_attack_thrash";
                        fixedTime = vc.Stage == VespaComboStage.SlashDash ? 0.26f : 0.34f;
                    }
                    speed = 0f;
                    break;
                case VespaComboStage.FinisherWindup:
                    desiredClip = "lancer_combo_pose";
                    fixedTime = 0f;
                    speed = 0f;
                    break;
                case VespaComboStage.FinisherDash:
                case VespaComboStage.RendSpaceFreeze:
                case VespaComboStage.RendSpaceHold:
                default:
                    desiredClip = "lancer2_slash_attack";
                    fixedTime = 0.48f;
                    speed = 0f;
                    break;
            }

            string resolved = ResolveClip(e.Animation, desiredClip);
            if (resolved == null) return;

            if (e.Clip != resolved || !e.Animation.IsPlaying(resolved))
            {
                e.Clip = resolved;
                e.Animation.Play(resolved, PlayMode.StopAll);
            }
            var st = e.Animation[resolved];
            if (st != null)
            {
                st.wrapMode = fixedTime >= 0f ? WrapMode.ClampForever : WrapMode.Loop;
                st.speed = speed;
                if (fixedTime >= 0f)
                    st.time = Mathf.Clamp(fixedTime, 0f, Mathf.Max(0f, st.length - 0.001f));
                e.Bodygroups?.ApplyAt(st.clip, st.time);
            }
        }

        void StepVespaComboPoses()
        {
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (!(e.LoadoutView is VespaLoadoutView vv)) continue;
                var unit = e.CurrentUnit;
                if (unit == null || !unit.IsAlive || e.HiddenByFog || e.MeshHidden || e.Transform == null || !e.Transform.gameObject.activeSelf)
                {
                    HideVespaHarpoonHandRig(vv.HarpoonPose);
                    continue;
                }

                var vc = VespaCombo.Of(unit);
                if (vc != null && vc.Active)
                {
                    HideVespaHarpoonHandRig(vv.HarpoonPose);
                    ResolveVespaComboPoseRig(e, vv);
                    var rig = vv.ComboPoseRig;
                    if (rig == null) continue;

                    ApplyVespaComboPose(rig, vc.Stage, vc.StageProgress, vc.SlashIndex);

                    // Guarantee the victim is frozen dead-still during RendSpaceFreeze regardless of entry iteration order.
                    if (vc.Stage == VespaComboStage.RendSpaceFreeze && vc.VictimId >= 0 && vc.VictimId < entries.Count)
                    {
                        var vEntry = entries[vc.VictimId];
                        if (vEntry?.Animation != null && !string.IsNullOrEmpty(vEntry.Clip) && vEntry.Animation[vEntry.Clip] is AnimationState vSt)
                            vSt.speed = 0f;
                    }
                }
                else if (StepVespaGuardPose(e, vv, unit))
                {
                    HideVespaHarpoonHandRig(vv.HarpoonPose);
                }
                else if (StepVespaHwandoEPose(e, vv, unit))
                {
                    HideVespaHarpoonHandRig(vv.HarpoonPose);
                }
                else
                {
                    StepVespaHarpoonReturnPoseAndFx(e, vv, unit);
                }
            }
        }

        static void ApplyVespaComboPose(VespaComboPoseRig r, VespaComboStage stage, float p, int slashIndex)
        {
            if (r == null || r.Root == null) return;

            // Both `katana` and `weapon` (harpoon) are children of `hand.R` in vespa.fbx: clips keep the non-held
            // weapon stowed on Vespa's back/scabbard via counter-animation. Snapshot the stowed weapon in torso space
            // before any procedural rotation and restore it afterward so it never floats or clips off the back.
            Transform stowed = null, stowedAnchor = null;
            Vector3 stowedLocalPos = default;
            Quaternion stowedLocalRot = Quaternion.identity;
            if (r.HandR != null && r.Katana != null && r.Harpoon != null && r.Chest != null)
            {
                float katDist = Vector3.Distance(r.Katana.position, r.HandR.position);
                float harpDist = Vector3.Distance(r.Harpoon.position, r.HandR.position);
                if (harpDist > 0.14f && harpDist > katDist)
                {
                    stowed = r.Harpoon;
                    stowedAnchor = r.Chest;
                }
                else if (katDist > 0.14f && katDist >= harpDist)
                {
                    stowed = r.Katana;
                    stowedAnchor = r.Scabbard != null ? r.Scabbard : r.Chest;
                }
                if (stowed != null && stowedAnchor != null)
                {
                    stowedLocalPos = stowedAnchor.InverseTransformPoint(stowed.position);
                    stowedLocalRot = Quaternion.Inverse(stowedAnchor.rotation) * stowed.rotation;
                }
            }

            float easeOut = 1f - (1f - p) * (1f - p);

            switch (stage)
            {
                case VespaComboStage.Windup:
                    // Grounded harpoon throw coil (lancer2_gae_bolg_cast): keep gaze locked ahead and subtle coat flare.
                    RotateInRootSpace(r.Head, r.Root, -10f * easeOut, 0f, 0f);
                    BillowCoat(r, 12f * easeOut);
                    break;

                case VespaComboStage.HarpoonFlight:
                    // Release lunge follow-through: track the thrown harpoon forward; keep the clip's natural coat flow.
                    RotateInRootSpace(r.Chest, r.Root, -4f, 0f, 0f);
                    RotateInRootSpace(r.Head, r.Root, -12f, 0f, 0f);
                    break;

                case VespaComboStage.Pursuit:
                    // Supersonic forward sprint (lancer2_walk1): lift head cleanly so Vespa glares ahead instead of down.
                    RotateInRootSpace(r.Chest, r.Root, -6f, 0f, 0f);
                    RotateInRootSpace(r.Head, r.Root, -22f, 0f, 0f);
                    BillowCoat(r, 16f);
                    break;

                case VespaComboStage.CatchPause:
                    // Wide grounded catch stance (lancer2_jump_end1): lock eyes forward as harpoon snaps into hand.
                    RotateInRootSpace(r.Head, r.Root, -8f, 0f, 0f);
                    BillowCoat(r, 8f * (1f - 0.5f * p));
                    break;

                case VespaComboStage.SlashDash:
                case VespaComboStage.SlashPause:
                    // Alternating harpoon lunge (even) and katana cross-slash (odd) with clean forward focus.
                    RotateInRootSpace(r.Chest, r.Root, -4f, 0f, 0f);
                    RotateInRootSpace(r.Head, r.Root, (slashIndex % 2 == 0) ? -14f : -10f, 0f, 0f);
                    BillowCoat(r, 8f);
                    break;

                case VespaComboStage.FinisherWindup:
                    // Deep low 3-point iaido crouch (lancer_combo_pose): lift torso & head smoothly so Vespa glares straight ahead.
                    RotateInRootSpace(r.Spine, r.Root, -8f * easeOut, 0f, 0f);
                    RotateInRootSpace(r.Chest, r.Root, -10f * easeOut, 0f, 0f);
                    RotateInRootSpace(r.Head, r.Root, -26f * easeOut, 0f, 0f);
                    BillowCoat(r, 10f * easeOut + Mathf.Sin(p * Mathf.PI * 4f) * 2.5f);
                    break;

                case VespaComboStage.FinisherDash:
                case VespaComboStage.RendSpaceFreeze:
                case VespaComboStage.RendSpaceHold:
                    // Wide low follow-through slash stance (lancer2_slash_attack): keep grounded, eyes sharp forward, coat swept back.
                    RotateInRootSpace(r.Chest, r.Root, -4f, 0f, 0f);
                    RotateInRootSpace(r.Head, r.Root, -20f, 0f, 0f);
                    BillowCoat(r, 10f);
                    break;
            }

            if (stowed != null && stowedAnchor != null)
            {
                stowed.position = stowedAnchor.TransformPoint(stowedLocalPos);
                stowed.rotation = stowedAnchor.rotation * stowedLocalRot;
            }
        }

        static void RotateInRootSpace(Transform bone, Transform root, float pitchDeg, float yawDeg, float rollDeg)
        {
            if (bone == null || root == null) return;
            var rootRot = root.rotation;
            var delta = Quaternion.AngleAxis(yawDeg, rootRot * Vector3.up)
                      * Quaternion.AngleAxis(pitchDeg, rootRot * Vector3.right)
                      * Quaternion.AngleAxis(rollDeg, rootRot * Vector3.forward);
            bone.rotation = delta * bone.rotation;
        }

        static void BillowCoat(VespaComboPoseRig r, float angle)
        {
            if (r == null || r.Root == null || Mathf.Abs(angle) < 0.01f) return;
            RotateInRootSpace(r.CoatL0, r.Root, angle, 0f, -angle * 0.25f);
            RotateInRootSpace(r.CoatL1, r.Root, angle * 0.45f, 0f, 0f);
            RotateInRootSpace(r.CoatL3, r.Root, angle * 0.65f, 0f, -angle * 0.15f);
            RotateInRootSpace(r.CoatR0, r.Root, angle, 0f, angle * 0.25f);
            RotateInRootSpace(r.CoatR1, r.Root, angle * 0.45f, 0f, 0f);
            RotateInRootSpace(r.CoatR3, r.Root, angle * 0.65f, 0f, angle * 0.15f);
        }
    }
}
