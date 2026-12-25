using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed partial class BrunoLoadoutView
        {
            const float WClosedU = 0.020f;
            const float WOpenU = 0.980f;

            public BrunoZipperVfx.ZipperHandle WTrackHandle;
            public int ActiveWTrackId;
            public bool WTrackVisualFlipped;
            public bool WTrackRestOpen;
            public float WTrackDisplayU = -1f;
            public float LastAppliedWTrackU = -1f;
            public float LastAppliedWTrackAlpha = -1f;
            public BrunoWPhase LastWPhase;
            public float WRideSparkAccum;
            public LineRenderer WTrackAttackGuide;
            int cachedWGuideTrackId = -1;

            void EnsureBrunoWOverlays()
            {
                if (OverlayRoot == null || WTrackAttackGuide != null) return;
                WTrackAttackGuide = CreateBrunoLine(OverlayRoot.transform, "WTrackAttackGuide", 0.085f, loop: false);
                cachedWGuideTrackId = -1;
            }

            void HideBrunoWOverlays()
            {
                SetLineActive(WTrackAttackGuide, false);
            }

            void MarkBrunoWSeen(bool resetActive)
            {
                if (!resetActive) return;
                WTrackHandle = default;
                ActiveWTrackId = 0;
                WTrackVisualFlipped = false;
                WTrackRestOpen = false;
                WTrackDisplayU = -1f;
                LastAppliedWTrackU = -1f;
                LastAppliedWTrackAlpha = -1f;
                LastWPhase = BrunoWPhase.None;
                WRideSparkAccum = 0f;
                cachedWGuideTrackId = -1;
            }

            void CleanupBrunoW()
            {
                WTrackHandle = default;
                ActiveWTrackId = 0;
                WTrackVisualFlipped = false;
                WTrackRestOpen = false;
                WTrackDisplayU = -1f;
                LastAppliedWTrackU = -1f;
                LastAppliedWTrackAlpha = -1f;
                LastWPhase = BrunoWPhase.None;
                WRideSparkAccum = 0f;
                WTrackAttackGuide = null;
                cachedWGuideTrackId = -1;
            }

            bool OnBrunoWAbilityCue(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
            {
                var w = BrunoW.Of(unit);
                int wIdx = w != null ? IndexOfAbility(unit, w) : -1;
                if (wIdx < 0 || ev.AbilityIndex != wIdx) return false;

                Vector3 worldPos = WorldScale.ToWorld(ev.Position);
                bool posVisible = !hidden || owner.IsPointVisible(ev.Position);
                EnsureVfx();

                switch (ev.SecondaryId)
                {
                    case BrunoW.CueTrackLaid:
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoGroundHitSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.05f);
                            owner.PlayPositionalSound(BrunoZipperOpenSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.08f);
                            owner.PlayPositionalSound(BrunoSkillVoice1, e.Transform != null ? e.Transform.position : worldPos, unit.TimeScale, unit.Id, volumeScale: 0.78f);
                            ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 0.25f, Vector3.up, Vector3.forward, 18, 1.15f);
                            KatakanaVfx.SpawnZipperCue(worldPos + Vector3.up * 1.15f, Vector3.forward, count: 2, scale: 1.00f);
                            if (own) FollowCamera.Shake(1.8f, 0.10f);
                        }
                        break;
                    case BrunoW.CueTrackExpired:
                        if (posVisible)
                            owner.PlayPositionalSound(BrunoZipperExitSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.75f);
                        break;
                    case BrunoW.CueRideStart:
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoZipperEnterSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.08f);
                            owner.PlayPositionalSound(BrunoStandSwingSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.90f);
                            ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 0.25f, Vector3.up, Vector3.forward, 14, 1.05f);
                            KatakanaVfx.SpawnZipperCue(worldPos + Vector3.up * 0.95f, Vector3.forward, count: 2, scale: 0.90f);
                        }
                        break;
                    case BrunoW.CueRideReverse:
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoZipperOpenSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.12f);
                            owner.PlayPositionalSound(BrunoEvadeVoice1, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.80f);
                            ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 0.30f, Vector3.up, Vector3.forward, 18, 1.15f);
                            KatakanaVfx.SpawnZipperCue(worldPos + Vector3.up * 1.05f, Vector3.forward, count: 2, scale: 0.98f);
                            if (own) FollowCamera.Shake(1.6f, 0.08f);
                        }
                        break;
                    case BrunoW.CueKickLaunch:
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoStandSwingSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.08f);
                            owner.PlayPositionalSound(BrunoSkillVoice2, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.85f);
                            ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 0.55f, Vector3.up, Vector3.forward, 14, 1.08f);
                        }
                        break;
                    case BrunoW.CueKickHit:
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoStandHitHeavySfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.18f);
                            owner.PlayPositionalSound(BrunoGroundHitSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.02f);
                            ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 0.95f, Vector3.up, Vector3.forward, 22, 1.28f);
                            KatakanaVfx.SpawnZipperCue(worldPos + Vector3.up * 1.25f, Vector3.forward, count: 3, scale: 1.08f);
                            if (own) FollowCamera.Shake(2.6f, 0.12f);
                        }
                        break;
                }
                return true;
            }

            public bool SyncBrunoWTrackAndAnims(UnitViews owner, Entry e, Unit unit, bool hidden, bool sameTeam, float dt)
            {
                var w = BrunoW.Of(unit);
                if (w == null)
                {
                    CloseWTrackIfOpen();
                    LastWPhase = BrunoWPhase.None;
                    return false;
                }

                // 1. Sync 10-second 3D ground zipper track
                if (w.TrackActive)
                {
                    bool wasRidingOrGrabbing = LastWPhase == BrunoWPhase.Grabbing || LastWPhase == BrunoWPhase.Riding;
                    bool isRidingOrGrabbing = w.Phase == BrunoWPhase.Grabbing || w.Phase == BrunoWPhase.Riding;
                    bool spawnedFresh = ActiveWTrackId != w.TrackId || !WTrackHandle.IsValid;

                    if (spawnedFresh)
                    {
                        CloseWTrackIfOpen();
                        if (isRidingOrGrabbing)
                        {
                            // Fresh W cast starts closed at Bruno's end and immediately unzips open all the way to the far end.
                            bool flipped = !w.RideForward;
                            SpawnWTrackZipper(w, flipped, WClosedU, destroyOldImmediately: false);
                            WTrackRestOpen = true;
                        }
                        else
                        {
                            // Mid-match snapshot sync onto an already-resting track.
                            WTrackRestOpen = w.TrackIsOpen;
                            SpawnWTrackZipper(w, flipped: false, WTrackRestOpen ? WOpenU : WClosedU, destroyOldImmediately: false);
                        }
                    }
                    else if (isRidingOrGrabbing && !wasRidingOrGrabbing)
                    {
                        // New ride on the existing track: align visual spine so riding ALWAYS opens a closed zipper (0 -> 1)
                        // or closes an open zipper (1 -> 0) cleanly from Bruno's starting end without teleporting the void!
                        bool currentlyOpen = WTrackRestOpen;
                        bool wantFlipped = currentlyOpen == w.RideForward;
                        if (wantFlipped != WTrackVisualFlipped)
                            SpawnWTrackZipper(w, wantFlipped, currentlyOpen ? WOpenU : WClosedU, destroyOldImmediately: true);
                        WTrackRestOpen = WTrackVisualFlipped != w.RideForward;
                    }
                    else if (isRidingOrGrabbing)
                    {
                        // Mid-ride W reverse flips travel direction along the locked visual spine:
                        // moving toward visual 1 opens all the way to WOpenU; moving toward visual 0 closes all the way to WClosedU.
                        WTrackRestOpen = WTrackVisualFlipped != w.RideForward;
                    }

                    bool visible = sameTeam
                        || owner.IsPointVisible(w.TrackStart)
                        || owner.IsPointVisible(w.TrackEnd)
                        || owner.IsPointVisible((w.TrackStart + w.TrackEnd) * 0.5f);
                    ZipperVfx.SetVisible(WTrackHandle, visible);
                    ZipperVfx.SetIgnoreFow(WTrackHandle, sameTeam);

                    float desiredU;
                    float maxStepU;
                    if (w.Phase == BrunoWPhase.Riding && e.Transform != null)
                    {
                        float visProj = ProjectOntoVisualTrack(w, e.Transform.position, WTrackVisualFlipped);
                        bool visOpening = WTrackVisualFlipped != w.RideForward;
                        float lead = visOpening ? 0.052f : -0.052f;
                        desiredU = Mathf.Clamp(visProj + lead, WClosedU, WOpenU);
                        maxStepU = dt > 0f ? Mathf.Max(0.04f, dt * 4.8f) : 1f;
                    }
                    else if (w.Phase == BrunoWPhase.Grabbing && e.Transform != null)
                    {
                        float visProj = ProjectOntoVisualTrack(w, e.Transform.position, WTrackVisualFlipped);
                        bool visOpening = WTrackVisualFlipped != w.RideForward;
                        float lead = visOpening ? 0.042f : -0.042f;
                        desiredU = Mathf.Clamp(visProj + lead, WClosedU, WOpenU);
                        maxStepU = dt > 0f ? dt * 5.2f : 1f;
                    }
                    else
                    {
                        // Outside Riding/Grabbing (normal end, early Q kick, stun, clash): always smoothly finish opening/closing ALL THE WAY to the stop!
                        desiredU = WTrackRestOpen ? WOpenU : WClosedU;
                        maxStepU = dt > 0f ? dt * 3.4f : 1f;
                    }

                    WTrackDisplayU = WTrackDisplayU < 0f
                        ? desiredU
                        : Mathf.MoveTowards(WTrackDisplayU, desiredU, maxStepU);

                    float fadeAlpha = w.TrackRemaining < 0.35f ? Mathf.Clamp01(w.TrackRemaining / 0.35f) : 1f;
                    bool reachedExactEnd = Mathf.Abs(WTrackDisplayU - desiredU) <= 1e-5f
                        && Mathf.Abs(LastAppliedWTrackU - desiredU) > 1e-5f;
                    if (Mathf.Abs(WTrackDisplayU - LastAppliedWTrackU) > 0.0025f
                        || reachedExactEnd
                        || Mathf.Abs(fadeAlpha - LastAppliedWTrackAlpha) > 0.008f)
                    {
                        ZipperVfx.SetProgress(WTrackHandle, openFrontU: WTrackDisplayU, closeTailU: 0f, alpha: fadeAlpha);
                        LastAppliedWTrackU = WTrackDisplayU;
                        LastAppliedWTrackAlpha = fadeAlpha;
                    }
                }
                else
                {
                    CloseWTrackIfOpen();
                }

                // 2. Drive Bruno's Grab (zipper_dive_start), Ride (zipper_dive_loop), End-Standup (zipper_dive_end), and Q-Kick (zipper_floor) animations!
                bool acting = false;
                var phase = unit.IsAlive ? w.Phase : BrunoWPhase.None;
                if (phase == BrunoWPhase.Grabbing)
                {
                    acting = true;
                    if (LastWPhase != BrunoWPhase.Grabbing && !hidden && e.Animation != null)
                    {
                        string clip = ResolveClip(e.Animation, "zipper_dive_start");
                        if (clip != null)
                        {
                            float clipLen = e.Animation[clip] != null ? e.Animation[clip].length : 0.87f;
                            float rate = Mathf.Clamp(clipLen / 0.18f, 2.2f, 5.2f);
                            e.ActionBaseRate = rate;
                            e.ActionRemaining = 0.22f;
                            e.PlayOutRate = -1f;
                            PlayFromStart(e, clip, rate * unit.TimeScale, unit.TimeScale);
                        }
                    }
                }
                else if (phase == BrunoWPhase.Riding)
                {
                    acting = true;
                    if (!hidden && e.Animation != null)
                    {
                        string clip = ResolveClip(e.Animation, "zipper_dive_loop");
                        if (clip != null && (LastWPhase != BrunoWPhase.Riding || e.Clip != clip))
                        {
                            e.ActionBaseRate = 1.45f;
                            e.ActionRemaining = 0.40f;
                            e.PlayOutRate = -1f;
                            PlayFromStart(e, clip, 1.45f * unit.TimeScale, unit.TimeScale);
                        }
                        else if (clip != null)
                        {
                            e.ActionRemaining = Mathf.Max(e.ActionRemaining, 0.14f);
                        }
                    }

                    // Stream golden-cobalt sparks right from Bruno's hand gripping the zipper pull tab!
                    if (!hidden && e.Transform != null && dt > 0f)
                    {
                        WRideSparkAccum += dt * 32f;
                        while (WRideSparkAccum >= 1f)
                        {
                            WRideSparkAccum -= 1f;
                            Vector3 fwd = new Vector3(w.RideDirection.X, 0f, w.RideDirection.Y);
                            if (fwd.sqrMagnitude < 1e-4f) fwd = e.Transform.forward;
                            else fwd.Normalize();
                            Vector3 handPos = e.Transform.position + fwd * 0.85f + Vector3.up * 0.16f;
                            ZipperVfx.SpawnBurstSparks(handPos, Vector3.up, -fwd, 1, 0.92f);
                        }
                    }
                }
                else if (phase == BrunoWPhase.Kicking)
                {
                    acting = true;
                    if (LastWPhase != BrunoWPhase.Kicking && !hidden && e.Animation != null)
                    {
                        string clip = ResolveClip(e.Animation, "zipper_floor");
                        if (clip != null)
                        {
                            float clipLen = e.Animation[clip] != null ? e.Animation[clip].length : 1.03f;
                            float rate = Mathf.Clamp(clipLen / Mathf.Max(0.32f, w.KickAnimDuration), 1.35f, 2.35f);
                            e.ActionBaseRate = rate;
                            e.ActionRemaining = w.KickAnimDuration + 0.14f;
                            PlayFromStart(e, clip, rate * unit.TimeScale, unit.TimeScale);
                            e.PlayOutRate = rate;
                        }
                    }
                }
                else
                {
                    WRideSparkAccum = 0f;
                    if ((LastWPhase == BrunoWPhase.Riding || LastWPhase == BrunoWPhase.Grabbing) && e.Animation != null)
                    {
                        string diveLoop = ResolveClip(e.Animation, "zipper_dive_loop");
                        string diveStart = ResolveClip(e.Animation, "zipper_dive_start");
                        bool stillOnDiveClip = (diveLoop != null && e.Clip == diveLoop)
                            || (diveStart != null && e.Clip == diveStart);
                        if (stillOnDiveClip)
                        {
                            ClearActionClip(e);
                            if (LastWPhase == BrunoWPhase.Riding && !hidden && unit.IsAlive
                                && !Simulation.IsEffectivelyStunned(unit)
                                && unit.Casting == null && unit.Dash == null && unit.MoveTarget == null)
                            {
                                string endClip = ResolveClip(e.Animation, "zipper_dive_end");
                                if (endClip != null)
                                {
                                    const float rate = 1.65f;
                                    e.ActionBaseRate = rate;
                                    PlayFromStart(e, endClip, rate * unit.TimeScale, unit.TimeScale, fadeOverride: 0.08f);
                                    e.ActionRemaining = 0f;
                                    e.PlayOutRate = rate;
                                }
                            }
                        }
                    }
                }

                LastWPhase = phase;
                return acting;
            }

            public void SyncBrunoWOverlays(UnitViews owner, Unit unit, bool ownHeroUnit)
            {
                if (!ownHeroUnit || !GameSettings.Current.GroundTrackInteractByAttackClick
                    || owner.playerInput == null || !owner.playerInput.IsAttackArmed)
                    return;
                var w = BrunoW.Of(unit);
                if (w == null || !w.CanInitiateRide(unit)) return;

                EnsureBrunoWOverlays();
                SetLineActive(WTrackAttackGuide, true);
                SetLineColor(WTrackAttackGuide, BrunoAttackHintRing, BrunoExitSapphire);

                if (cachedWGuideTrackId != w.TrackId)
                {
                    const int segs = 12;
                    if (WTrackAttackGuide.positionCount != segs) WTrackAttackGuide.positionCount = segs;
                    Vector3 a = WorldScale.ToWorld(w.TrackStart);
                    Vector3 b = WorldScale.ToWorld(w.TrackEnd);
                    for (int i = 0; i < segs; i++)
                    {
                        float t = i / (float)(segs - 1);
                        Vector3 p = Vector3.Lerp(a, b, t);
                        p.y = BrunoZipperVfx.SampleGroundConformed(p.x, p.z) + 0.12f;
                        WTrackAttackGuide.SetPosition(i, p);
                    }
                    cachedWGuideTrackId = w.TrackId;
                }
            }

            static float ProjectOntoVisualTrack(BrunoW w, Vector3 worldPos, bool flipped)
            {
                var liveSim = WorldScale.ToSim(worldPos);
                var ab = w.TrackEnd - w.TrackStart;
                float lenSq = ab.LengthSquared();
                float proj = lenSq > 1e-4f
                    ? Mathf.Clamp01(System.Numerics.Vector2.Dot(liveSim - w.TrackStart, ab) / lenSq)
                    : w.TrackSliderU;
                return flipped ? 1f - proj : proj;
            }

            void SpawnWTrackZipper(BrunoW w, bool flipped, float initialU, bool destroyOldImmediately)
            {
                if (WTrackHandle.IsValid)
                {
                    if (destroyOldImmediately) ZipperVfx?.Destroy(WTrackHandle);
                    else ZipperVfx?.BeginClose(WTrackHandle, 0.24f);
                    WTrackHandle = default;
                }

                Vector3 startW = WorldScale.ToWorld(flipped ? w.TrackEnd : w.TrackStart);
                Vector3 endW = WorldScale.ToWorld(flipped ? w.TrackStart : w.TrackEnd);
                Vector3 delta = new Vector3(endW.x - startW.x, 0f, endW.z - startW.z);
                float lenM = Mathf.Max(1.2f, delta.magnitude);
                Vector3 fwd = delta.sqrMagnitude > 1e-4f ? delta / lenM : Vector3.forward;
                Vector3 center = (startW + endW) * 0.5f;
                center.y = BrunoZipperVfx.SampleGroundConformed(center.x, center.z);

                WTrackHandle = ZipperVfx.SpawnGroundZipper(
                    center, fwd,
                    length: lenM,
                    maxHalfWidth: 0.36f,
                    openDur: 0.22f,
                    holdDur: 9999f,
                    closeDur: 0.24f,
                    toothScale: 1.04f,
                    curveBend: 0f,
                    sampleGround: true);
                ZipperVfx.SetProgress(WTrackHandle, openFrontU: initialU, closeTailU: 0f, alpha: 1f);
                ActiveWTrackId = w.TrackId;
                WTrackVisualFlipped = flipped;
                WTrackDisplayU = initialU;
                LastAppliedWTrackU = initialU;
                LastAppliedWTrackAlpha = 1f;
            }

            void CloseWTrackIfOpen()
            {
                if (WTrackHandle.IsValid)
                {
                    ZipperVfx?.BeginClose(WTrackHandle, 0.24f);
                    WTrackHandle = default;
                }
                ActiveWTrackId = 0;
                WTrackVisualFlipped = false;
                WTrackRestOpen = false;
                WTrackDisplayU = -1f;
                LastAppliedWTrackU = -1f;
                LastAppliedWTrackAlpha = -1f;
                cachedWGuideTrackId = -1;
            }
        }
    }
}
