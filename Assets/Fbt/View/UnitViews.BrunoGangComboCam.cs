using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        bool ShowBrunoComboStandAction(
            Entry e,
            BrunoStandLoadoutView sv,
            Simulation drawnWorld,
            Unit unit,
            BrunoStandCore core,
            BrunoStandAction action,
            bool actionChanged)
        {
            var owner = drawnWorld?.GetUnit(unit.OwnerUnitId);
            var combo = BrunoCombo.Of(owner);
            switch (action)
            {
                case BrunoStandAction.ComboDash:
                {
                    string clip = ResolveClip(e.Animation, "dash") ?? ResolveClip(e.Animation, "rush_start");
                    if (clip != null)
                    {
                        var st = e.Animation[clip];
                        if (st != null) st.wrapMode = WrapMode.Loop;
                        if (actionChanged || e.Clip != clip || !e.Animation.IsPlaying(clip))
                        {
                            e.ActionBaseRate = 1.75f;
                            e.ActionRemaining = Mathf.Max(0.28f, core.ActionRemaining);
                            e.PlayOutRate = -1f;
                            PlayFromStart(e, clip, 1.75f * unit.TimeScale, unit.TimeScale);
                        }
                        else
                        {
                            e.ActionRemaining = Mathf.Max(e.ActionRemaining, 0.14f);
                        }
                    }
                    sv.LastVerticalOffset = 0.08f;
                    sv.LastPitchDeg = 18f;
                    sv.LastForwardOffset = 0.16f;
                    return true;
                }
                case BrunoStandAction.ComboRushBarrage:
                {
                    string clip = ResolveClip(e.Animation, "rush_loop") ?? ResolveClip(e.Animation, "ari_loop");
                    if (clip != null)
                    {
                        var st = e.Animation[clip];
                        if (st != null) st.wrapMode = WrapMode.Loop;
                        if (actionChanged || e.Clip != clip || !e.Animation.IsPlaying(clip))
                        {
                            e.ActionBaseRate = 1.85f;
                            e.ActionRemaining = Mathf.Max(0.35f, core.ActionRemaining);
                            e.PlayOutRate = -1f;
                            PlayFromStart(e, clip, 1.85f * unit.TimeScale, unit.TimeScale);
                        }
                        else
                        {
                            e.ActionRemaining = Mathf.Max(e.ActionRemaining, 0.16f);
                        }
                    }
                    sv.LastVerticalOffset = 0.06f;
                    sv.LastPitchDeg = 6f;
                    sv.LastForwardOffset = 0.16f;
                    return core.ActionRemaining > 0f || (combo != null && combo.Stage == BrunoComboStage.StandRush);
                }
                case BrunoStandAction.ComboRushLaunch:
                {
                    if (actionChanged)
                    {
                        string fin = ResolveClip(e.Animation, "attack_heavy")
                            ?? ResolveClip(e.Animation, "attack_2")
                            ?? ResolveClip(e.Animation, "rush_end");
                        if (fin != null)
                            PlayBrunoStandClip(e, unit, fin, 1.55f, Mathf.Max(0.50f, core.ActionRemaining));
                    }
                    float windup = combo != null && combo.Stage == BrunoComboStage.StandRush
                        ? Mathf.Clamp01((combo.StageElapsed - combo.RushBarrageDuration) / Mathf.Max(0.05f, combo.RushFinisherWindup))
                        : 1f;
                    sv.LastVerticalOffset = Mathf.Lerp(0.02f, 0.16f, windup);
                    sv.LastPitchDeg = Mathf.Lerp(-6f, 14f, windup * windup);
                    sv.LastForwardOffset = Mathf.Lerp(-0.08f, 0.28f, windup * windup);
                    return core.ActionRemaining > 0f || (combo != null && combo.Stage == BrunoComboStage.StandRush);
                }
                default:
                    return false;
            }
        }

        bool SyncBrunoComboHeroAnims(
            BrunoLoadoutView bv,
            Entry e,
            Unit bruno,
            BrunoCombo combo,
            BrunoComboStage stage,
            bool stageChanged,
            bool hidden)
        {
            if (e == null || !bruno.IsAlive) return false;
            if (stage == BrunoComboStage.StandDash)
            {
                if (!hidden && e.Animation != null)
                {
                    if (stageChanged)
                    {
                        string clip = ResolveClip(e.Animation, "rush_start") ?? ResolveClip(e.Animation, "stand_command");
                        if (clip != null)
                        {
                            e.ActionBaseRate = 1.65f;
                            e.ActionRemaining = 0.48f;
                            e.PlayOutRate = -1f;
                            PlayFromStart(e, clip, 1.65f * bruno.TimeScale, bruno.TimeScale);
                        }
                    }
                    else
                    {
                        e.ActionRemaining = Mathf.Max(e.ActionRemaining, 0.14f);
                    }
                }
                return true;
            }

            if (stage == BrunoComboStage.StandRush)
            {
                if (!hidden && e.Animation != null)
                {
                    bool inWindup = combo.StageElapsed >= combo.RushBarrageDuration;
                    if (!inWindup)
                    {
                        bv.GangPlayedRushEndAnim = false;
                        string clip = ResolveClip(e.Animation, "rush_loop") ?? ResolveClip(e.Animation, "ari_loop");
                        if (clip != null)
                        {
                            var st = e.Animation[clip];
                            if (st != null) st.wrapMode = WrapMode.Loop;
                            if (stageChanged || e.Clip != clip || !e.Animation.IsPlaying(clip))
                            {
                                e.ActionBaseRate = 1.30f;
                                e.ActionRemaining = Mathf.Max(0.30f, combo.RushBarrageDuration - combo.StageElapsed + 0.15f);
                                e.PlayOutRate = -1f;
                                PlayFromStart(e, clip, 1.30f * bruno.TimeScale, bruno.TimeScale, fadeOverride: 0.10f);
                            }
                            else
                            {
                                e.ActionRemaining = Mathf.Max(e.ActionRemaining, 0.16f);
                            }
                        }
                    }
                    else if (!bv.GangPlayedRushEndAnim)
                    {
                        bv.GangPlayedRushEndAnim = true;
                        string clip = ResolveClip(e.Animation, "rush_end") ?? ResolveClip(e.Animation, "ari_end");
                        if (clip != null)
                        {
                            e.ActionBaseRate = 1.55f;
                            e.ActionRemaining = combo.RushFinisherWindup + 0.30f;
                            e.PlayOutRate = 1.15f;
                            PlayFromStart(e, clip, 1.55f * bruno.TimeScale, bruno.TimeScale, fadeOverride: 0.08f);
                        }
                    }
                }
                return true;
            }

            bv.GangPlayedRushEndAnim = false;
            return false;
        }

        void QueueBrunoGangComboCamera(
            BrunoLoadoutView bv,
            Simulation drawnWorld,
            Unit bruno,
            BrunoCombo combo,
            Vector3 landCenter,
            Vector3 fwd,
            Vector3 right,
            Vector3 abcStartPos,
            bool ownHeroUnit,
            Unit viewer)
        {
            // Anime cutscene camera belongs strictly to the hit victim so Bruno stays 100% free right after launching!
            bool isVictim = viewer != null && viewer.Id == combo.VictimId;
            if (!isVictim || combo.Stage < BrunoComboStage.StandRush) return;

            var podiumWorld = boundClient?.World ?? drawnWorld;
            bool suppressComboCam = net != null && (net.CurrentLobbyPhase != Fbt.Net.LobbyPhase.InMatch
                || (podiumWorld != null && podiumWorld.Rounds.Enabled && podiumWorld.Rounds.MatchEnded)
                || (net.CanPreview && net.PreviewPodium));
            if (suppressComboCam) return;

            if (combo.Stage == BrunoComboStage.Outro && combo.StageElapsed > 0.42f)
                return;

            // Keep the anime framing uncluttered by hiding overhead HP bar/outline on the held/stomped victim.
            if (combo.VictimId >= 0)
                HideCinematicChromeFor(combo.VictimId, hideBar: true, hideOutline: true);

            // Pick and lock the open side once on entering StandRush so the close side shot flows smoothly into Launching without flipping.
            if (!bv.GangRushCamSidePicked)
            {
                bv.GangRushCamSidePicked = true;
                bv.GangRushCamSideSign = 1f;
                if (drawnWorld?.Nav != null && drawnWorld.Nav.IsLoaded)
                {
                    float clearRight = MeasureSideCameraNavClearance(drawnWorld.Nav, combo.LaunchStartPos, right, 320f) * WorldScale.MetersPerUnit;
                    float clearLeft = MeasureSideCameraNavClearance(drawnWorld.Nav, combo.LaunchStartPos, -right, 320f) * WorldScale.MetersPerUnit;
                    if (clearRight < 1.95f && clearLeft > clearRight + 0.25f)
                        bv.GangRushCamSideSign = -1f;
                }
            }
            Vector3 sideAxis = right * bv.GangRushCamSideSign;

            Vector3 camPos;
            Vector3 lookTarget;
            float smoothRate;
            float fov;
            float dutch;
            int cutId;

            Vector3 victimStart = WorldScale.ToWorld(combo.LaunchStartPos);
            Vector3 victimLive = combo.Stage == BrunoComboStage.StandRush ? victimStart : landCenter;
            if (combo.VictimId >= 0 && combo.VictimId < entries.Count && entries[combo.VictimId]?.Transform != null)
                victimLive = entries[combo.VictimId].Transform.position;

            Vector3 standPos = victimStart - fwd * (combo.StandOffsetFromVictim * WorldScale.MetersPerUnit);
            var activeStand = BrunoStandController.Of(bruno)?.GetActiveStand(drawnWorld);
            if (activeStand != null && activeStand.Id >= 0 && activeStand.Id < entries.Count && entries[activeStand.Id]?.Transform != null)
                standPos = entries[activeStand.Id].Transform.position;
            Vector3 rushMid = Vector3.Lerp(standPos, victimStart, 0.50f);
            Vector3 rushExitPos = rushMid + sideAxis * 2.48f - fwd * 0.95f + Vector3.up * 1.38f;
            Vector3 rushExitLook = rushMid + fwd * 0.26f + Vector3.up * 1.04f;

            Vector3 clearOriginWorld = landCenter;
            System.Numerics.Vector2 clearOriginSim = combo.LandPos;
            float minSafeDist = 1.55f;

            float punch = bv.GangCamPunch;

            switch (combo.Stage)
            {
                case BrunoComboStage.StandRush:
                {
                    // Cut 0: Close side profile framing Sticky Fingers hammering the victim, easing slightly wider on the launch punch.
                    cutId = 0;
                    float barrageU = Mathf.Clamp01(combo.StageElapsed / Mathf.Max(0.10f, combo.RushBarrageDuration));
                    float windupU = combo.StageElapsed > combo.RushBarrageDuration
                        ? Mathf.Clamp01((combo.StageElapsed - combo.RushBarrageDuration) / Mathf.Max(0.05f, combo.RushFinisherWindup))
                        : 0f;
                    float ws = Mathf.SmoothStep(0f, 1f, windupU);

                    float sideDist = Mathf.Lerp(Mathf.Lerp(2.30f, 1.98f, barrageU), 2.48f, ws) - punch * 0.10f;
                    float along = Mathf.Lerp(Mathf.Lerp(-0.08f, -0.18f, barrageU), -0.95f, ws);
                    float height = Mathf.Lerp(Mathf.Lerp(1.14f, 1.06f, barrageU), 1.38f, ws) - punch * 0.05f;
                    camPos = rushMid + sideAxis * sideDist + fwd * along + Vector3.up * height;
                    lookTarget = rushMid + fwd * (0.08f + ws * 0.18f) + Vector3.up * (1.04f - punch * 0.04f);
                    smoothRate = 13.5f;
                    fov = Mathf.Lerp(Mathf.Lerp(45f, 47f, barrageU), 51f, ws) + punch * 1.8f;
                    dutch = Mathf.Lerp(Mathf.Lerp(-2.2f, -4.0f, barrageU), -2.5f, ws) * bv.GangRushCamSideSign
                        + bv.GangVictimFlinchSign * punch * 1.4f;
                    clearOriginWorld = victimStart;
                    clearOriginSim = combo.LaunchStartPos;
                    minSafeDist = 1.45f;
                    break;
                }
                case BrunoComboStage.Launching:
                {
                    // Cut 1: Smooth crane/orbit transition from the close side Stand Rush directly into the wide launch chase!
                    cutId = 1;
                    float u = Mathf.Clamp01(combo.StageElapsed / Mathf.Max(0.05f, combo.LaunchDuration));
                    float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.58f));
                    Vector3 trackAnchor = Vector3.Lerp(victimLive, landCenter, u * 0.45f);
                    Vector3 chasePos = trackAnchor - fwd * Mathf.Lerp(5.2f, 3.8f, u) + sideAxis * Mathf.Lerp(3.2f, 1.2f, u)
                        + Vector3.up * Mathf.Lerp(3.2f, 1.55f, u);
                    Vector3 chaseLook = Vector3.Lerp(victimLive + Vector3.up * 0.75f, landCenter + fwd * 1.15f + Vector3.up * 1.05f, u * 0.70f);
                    float chaseFov = Mathf.Lerp(56f, 50f, u);

                    camPos = Vector3.Lerp(rushExitPos, chasePos, blend);
                    lookTarget = Vector3.Lerp(rushExitLook, chaseLook, blend);
                    smoothRate = Mathf.Lerp(7.2f, 10.0f, blend);
                    fov = Mathf.Lerp(51f, chaseFov, blend);
                    dutch = -2.5f * bv.GangRushCamSideSign;
                    clearOriginWorld = victimLive;
                    clearOriginSim = WorldScale.ToSim(victimLive);
                    break;
                }
                case BrunoComboStage.Approach:
                {
                    // Cut 2: Hard low-angle anime cut past the downed victim looking UP at all 3 backs turned in poses,
                    // then pushing subtly in as Mista & Narancia step-turn and stride forward!
                    cutId = 2;
                    float u = Mathf.Clamp01(combo.StageElapsed / Mathf.Max(0.15f, combo.ApproachDuration));
                    float push = Mathf.SmoothStep(0f, 1f, u);
                    camPos = landCenter - fwd * Mathf.Lerp(3.25f, 2.75f, push) + right * Mathf.Lerp(0.45f, 0.25f, push)
                        + Vector3.up * Mathf.Lerp(1.02f, 1.12f, push);
                    lookTarget = landCenter + fwd * Mathf.Lerp(1.55f, 0.85f, push) + Vector3.up * 1.15f;
                    smoothRate = 8.0f;
                    fov = Mathf.Lerp(46f, 52f, push);
                    dutch = -3.2f;
                    break;
                }
                case BrunoComboStage.DuoBeatdown:
                {
                    if (combo.StageElapsed < 0.62f)
                    {
                        // Cut 3: Low side-3/4 angle watching Mista & Narancia's slow heavy kicks with Abbacchio back-turned behind!
                        cutId = 3;
                        float u = Mathf.Clamp01(combo.StageElapsed / 0.62f);
                        camPos = landCenter - fwd * 2.55f - right * Mathf.Lerp(1.65f, 1.40f, u)
                            + Vector3.up * (1.22f - punch * 0.12f);
                        lookTarget = landCenter + fwd * 0.65f + Vector3.up * (0.95f - punch * 0.08f);
                        smoothRate = 11.0f;
                        fov = 54f + punch * 2.0f;
                        dutch = 4.2f;
                    }
                    else
                    {
                        // Cut 4: Telephoto low-angle over-the-victim perspective framing Abbacchio's 180 deg turn
                        // and menacing stroll straight down the center between Mista & Narancia!
                        cutId = 4;
                        float u = Mathf.Clamp01((combo.StageElapsed - 0.62f) / Mathf.Max(0.25f, combo.DuoDuration - 0.62f));
                        float dolly = Mathf.SmoothStep(0f, 1f, u);
                        camPos = landCenter - fwd * Mathf.Lerp(3.35f, 2.75f, dolly) + right * Mathf.Lerp(0.32f, 0.18f, dolly)
                            + Vector3.up * (0.88f - punch * 0.08f);
                        lookTarget = Vector3.Lerp(abcStartPos + Vector3.up * 1.25f, landCenter + fwd * 0.55f + Vector3.up * 1.05f, dolly);
                        smoothRate = 9.0f;
                        fov = Mathf.Lerp(42f, 54f, dolly) + punch * 1.8f;
                        dutch = Mathf.Lerp(-2.0f, -5.0f, dolly);
                    }
                    break;
                }
                case BrunoComboStage.TrioBeatdown:
                {
                    // Cut 5: Iconic Episode 22 worm's-eye wide perspective looking UP past the downed victim!
                    cutId = 5;
                    float frenzy = Mathf.Clamp01(combo.StageElapsed / Mathf.Max(0.25f, combo.TrioDuration));
                    float sway = Mathf.Sin(combo.StageElapsed * 2.4f) * 0.24f;
                    float dist = Mathf.Lerp(2.55f, 2.25f, frenzy) - punch * 0.18f;
                    camPos = landCenter - fwd * dist + right * (0.15f + sway)
                        + Vector3.up * (Mathf.Lerp(0.84f, 0.72f, frenzy) - punch * 0.10f);
                    lookTarget = landCenter + fwd * 0.35f + Vector3.up * (0.98f - punch * 0.08f);
                    smoothRate = 14.5f;
                    fov = Mathf.Lerp(66f, 73f, frenzy) + punch * 3.5f;
                    dutch = Mathf.Lerp(-6.5f, -9.5f, frenzy) + bv.GangVictimFlinchSign * punch * 2.6f;
                    break;
                }
                default: // Outro
                {
                    cutId = 6;
                    float u = Mathf.Clamp01(combo.StageElapsed / 0.42f);
                    camPos = landCenter - fwd * Mathf.Lerp(2.45f, 3.60f, u) + right * 0.20f
                        + Vector3.up * Mathf.Lerp(0.90f, 2.15f, u);
                    lookTarget = landCenter + Vector3.up * 0.85f;
                    smoothRate = 8.5f;
                    fov = Mathf.Lerp(70f, 56f, u);
                    dutch = Mathf.Lerp(-7.0f, 0f, u);
                    break;
                }
            }

            // Clamp camera distance to nav-grid wall clearance & terrain ground so walls/floors never occlude the shot.
            Vector3 fromOrigin = camPos - clearOriginWorld;
            Vector3 horiz = new Vector3(fromOrigin.x, 0f, fromOrigin.z);
            float horizDist = horiz.magnitude;
            if (horizDist > 0.25f && drawnWorld?.Nav != null && drawnWorld.Nav.IsLoaded)
            {
                Vector3 dir = horiz / horizDist;
                float clearMeters = MeasureSideCameraNavClearance(drawnWorld.Nav, clearOriginSim, dir, horizDist / WorldScale.MetersPerUnit)
                    * WorldScale.MetersPerUnit;
                float safeDist = Mathf.Clamp(clearMeters - 0.35f, minSafeDist, horizDist);
                camPos.x = clearOriginWorld.x + dir.x * safeDist;
                camPos.z = clearOriginWorld.z + dir.z * safeDist;
            }
            float minY = WorldScale.GroundY(camPos.x, camPos.z) + 0.52f;
            if (camPos.y < minY) camPos.y = minY;

            // Smooth entry into Launching from StandRush (cutId 1) and smooth Outro exit (cutId 6); crisp anime jump cuts for Approach/Duo/Trio.
            bool hardCut = cutId != bv.GangCamCutId && cutId != 0 && cutId != 1 && cutId != 6;
            bv.GangCamCutId = cutId;

            QueueSideComboCamera(new SideComboCamera
            {
                Active = true,
                Position = camPos,
                LookTarget = lookTarget,
                SmoothRate = smoothRate,
                SnapOnEnter = cutId != 1,
                SnapImmediate = hardCut,
                FieldOfView = fov,
                DutchRollDegrees = dutch,
            });
        }

        void PoseGangHeldVictim(BrunoLoadoutView bv, BrunoCombo combo)
        {
            int vid = combo.VictimId;
            if (vid < 0 || vid >= entries.Count) return;
            var ve = entries[vid];
            if (ve == null || ve.Transform == null || !ve.Transform.gameObject.activeSelf || ve.HiddenByFog)
                return;
            if (ve.CurrentUnit != null && !ve.CurrentUnit.IsAlive)
                return;

            Vector3 fwd = new Vector3(combo.LaunchDir.X, 0f, combo.LaunchDir.Y);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            else fwd.Normalize();

            if (combo.Stage == BrunoComboStage.StandRush)
            {
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                float flinch = Mathf.Clamp01(bv.GangVictimFlinchRemaining / 0.12f);
                float pitch = -8f - flinch * 11f;
                float roll = bv.GangVictimFlinchSign * flinch * 10f;
                ve.Transform.position += fwd * (flinch * 0.10f) + right * (bv.GangVictimFlinchSign * flinch * 0.05f);
                ve.Transform.rotation = Quaternion.LookRotation(-fwd, Vector3.up) * Quaternion.Euler(pitch, 0f, roll);
                string hurtClip = ResolveClip(ve.Animation, "hurt") ?? ResolveVictimAirborneClip(ve.Animation);
                SampleVictimClip(ve, hurtClip, 0.14f + flinch * 0.24f);
                return;
            }

            if (combo.Stage == BrunoComboStage.Launching)
            {
                float t = Mathf.Clamp01(combo.StageElapsed / Mathf.Max(0.05f, combo.LaunchDuration));
                float tumble = Mathf.Sin(t * Mathf.PI) * 58f;
                ve.Transform.rotation = Quaternion.LookRotation(-fwd, Vector3.up) * Quaternion.Euler(-tumble, 0f, 0f);
                SampleVictimClip(ve, ResolveVictimAirborneClip(ve.Animation), 0.15f + t * 0.35f);
                return;
            }

            if (bv.GangPoseCheckedVictimId != vid)
            {
                bv.GangPoseCheckedVictimId = vid;
                ResolveVictimDownedPose(bv, ve);
            }

            // Sprawled flat on the ground at LandPos, visibly jolting on every boot stomp!
            float flinchU = Mathf.Clamp01(bv.GangVictimFlinchRemaining / 0.16f);
            float bounce = Mathf.Sin(flinchU * Mathf.PI) * 0.12f;
            float rollJitter = bv.GangVictimFlinchSign * flinchU * 9.5f;
            float pitchJitter = flinchU * 6.5f;

            Vector3 lieDir = -fwd;
            var baseRot = Quaternion.LookRotation(lieDir, Vector3.up);
            if (!string.IsNullOrEmpty(bv.GangPoseClip) && SampleVictimClip(ve, bv.GangPoseClip, bv.GangPoseNormTime))
            {
                ve.Transform.position += Vector3.up * bounce;
                ve.Transform.rotation = baseRot * Quaternion.Euler(pitchJitter, 0f, rollJitter);
            }
            else
            {
                // Clean face-down prone pose for heroes without a flat lying death clip (e.g. standing/kneeling seppuku deaths!).
                SampleVictimClip(ve, ResolveVictimProneFallbackClip(ve.Animation), 0.08f);
                ve.Transform.position += -lieDir * 0.68f + Vector3.up * (0.24f + bounce);
                ve.Transform.rotation = baseRot * Quaternion.Euler(86f + pitchJitter, 0f, rollJitter);
            }
        }

        static void ResolveVictimDownedPose(BrunoLoadoutView bv, Entry ve)
        {
            bv.GangPoseClip = null;
            bv.GangPoseNormTime = 0.94f;
            var anim = ve.Animation;
            if (anim == null) return;

            // 1. Dedicated lying-down loop clip (e.g. down_loop).
            if (anim["down_loop"] != null && anim["down_loop"].length > 0.01f)
            {
                bv.GangPoseClip = "down_loop";
                bv.GangPoseNormTime = 0.50f;
                return;
            }

            // 2. Standard "death" clip ONLY if live bones genuinely end flat on the ground (<= 0.85 m high).
            //    Explicitly skips "lancer2_death" (standing/kneeling seppuku!) and any vertical/kneeling deaths.
            var st = anim["death"];
            if (st == null || st.length <= 0.01f) return;

            SampleVictimClip(ve, "death", 0.94f);
            float maxBoneH = MeasureSampledBoneHeight(ve.Transform);
            if (maxBoneH > 0.05f && maxBoneH <= 0.85f)
            {
                bv.GangPoseClip = "death";
                bv.GangPoseNormTime = 0.94f;
            }
        }

        static float MeasureSampledBoneHeight(Transform root)
        {
            if (root == null) return float.PositiveInfinity;
            float baseY = root.position.y;
            float maxH = 0f;
            var transforms = root.GetComponentsInChildren<Transform>(false);
            for (int i = 0; i < transforms.Length; i++)
            {
                var t = transforms[i];
                if (t == root) continue;
                string n = t.name;
                // Ignore auxiliary FX/ring/camera markers; measure actual skeleton height.
                if (n.Contains("Ring") || n.Contains("Audio") || n.Contains("Camera")) continue;
                float h = t.position.y - baseY;
                if (h > maxH) maxH = h;
            }
            return maxH;
        }

        static string ResolveVictimAirborneClip(Animation anim)
        {
            if (anim == null) return null;
            if (anim["knockback"] != null) return "knockback";
            if (anim["hurt"] != null) return "hurt";
            if (anim["stun"] != null) return "stun";
            if (anim["lancer2_idle_true"] != null) return "lancer2_idle_true";
            if (anim["stand"] != null) return "stand";
            return anim["idle"] != null ? "idle" : null;
        }

        static string ResolveVictimProneFallbackClip(Animation anim)
        {
            if (anim == null) return null;
            if (anim["hurt"] != null) return "hurt";
            if (anim["stun"] != null) return "stun";
            if (anim["lancer2_idle_true"] != null) return "lancer2_idle_true";
            if (anim["lancer2_idle"] != null) return "lancer2_idle";
            if (anim["stand"] != null) return "stand";
            return anim["idle"] != null ? "idle" : null;
        }

        static bool SampleVictimClip(Entry ve, string clipName, float normalizedTime)
        {
            var anim = ve.Animation;
            if (anim == null || string.IsNullOrEmpty(clipName)) return false;
            var st = anim[clipName];
            if (st == null || st.length <= 0.01f) return false;

            st.wrapMode = WrapMode.ClampForever;
            anim.Play(clipName);
            st.time = Mathf.Clamp(st.length * normalizedTime, 0f, Mathf.Max(0f, st.length - 0.02f));
            st.speed = 0f;
            st.weight = 1f;
            st.enabled = true;
            anim.Sample();
            ve.Clip = clipName;
            return true;
        }

        void ReleaseGangHeldVictim(int victimId)
        {
            if (victimId < 0 || victimId >= entries.Count) return;
            var ve = entries[victimId];
            if (ve == null || ve.CurrentUnit == null || !ve.CurrentUnit.IsAlive) return;
            ve.Clip = null;
        }
    }
}
