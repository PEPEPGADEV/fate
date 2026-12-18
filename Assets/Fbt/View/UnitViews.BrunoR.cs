using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        const string BrunoRushLaunchVoiceSfx = "Bruno/Voice/Combat/S_PL_special_01";
        const string BrunoRushAriVoice1Sfx = "Bruno/Voice/Combat/S_PL_skill_12";
        const string BrunoRushAriVoice2Sfx = "Bruno/Voice/Combat/S_PL_skill_11";
        const string BrunoRushFinisherVoiceSfx = "Bruno/Voice/Combat/S_PL_atkSL_02";

        bool ShowBrunoRStandAction(Entry e, BrunoStandLoadoutView sv, Simulation drawnWorld, Unit unit, BrunoStandCore core, BrunoStandAction action, bool actionChanged)
        {
            var owner = drawnWorld?.GetUnit(unit.OwnerUnitId);
            var r = BrunoR.Of(owner);
            switch (action)
            {
                case BrunoStandAction.RushDash:
                {
                    string clip = ResolveClip(e.Animation, "dash") ?? ResolveClip(e.Animation, "rush_start");
                    if (clip != null)
                    {
                        var st = e.Animation[clip];
                        if (st != null) st.wrapMode = WrapMode.Loop;
                        if (actionChanged || e.Clip != clip || !e.Animation.IsPlaying(clip))
                        {
                            e.ActionBaseRate = 1.60f;
                            e.ActionRemaining = Mathf.Max(0.28f, core.ActionRemaining);
                            e.PlayOutRate = -1f;
                            PlayFromStart(e, clip, 1.60f * unit.TimeScale, unit.TimeScale);
                        }
                        else
                        {
                            e.ActionRemaining = Mathf.Max(e.ActionRemaining, 0.14f);
                        }
                    }
                    sv.LastVerticalOffset = 0.08f;
                    sv.LastPitchDeg = 16f;
                    sv.LastForwardOffset = 0.14f;
                    return true;
                }
                case BrunoStandAction.RushBarrage:
                {
                    if (r == null || r.Phase != BrunoRPhase.Barrage)
                    {
                        ClearActionClip(e);
                        return false;
                    }
                    string clip = ResolveClip(e.Animation, "rush_loop") ?? ResolveClip(e.Animation, "ari_loop");
                    if (clip != null)
                    {
                        var st = e.Animation[clip];
                        if (st != null) st.wrapMode = WrapMode.Loop;
                        if (actionChanged || e.Clip != clip || !e.Animation.IsPlaying(clip))
                        {
                            e.ActionBaseRate = 2.15f;
                            e.ActionRemaining = 0.20f;
                            e.PlayOutRate = -1f;
                            PlayFromStart(e, clip, 2.15f * unit.TimeScale, unit.TimeScale);
                        }
                        else
                        {
                            e.ActionRemaining = Mathf.Max(e.ActionRemaining, 0.16f);
                        }
                    }
                    sv.LastVerticalOffset = 0.06f;
                    sv.LastPitchDeg = 6f;
                    sv.LastForwardOffset = 0.16f;
                    return core.ActionRemaining > 0f || r.Phase == BrunoRPhase.Barrage;
                }
                case BrunoStandAction.RushFinisher:
                {
                    if (actionChanged)
                    {
                        string fin = ResolveClip(e.Animation, "attack_2") ?? ResolveClip(e.Animation, "rush_end");
                        if (fin != null)
                            PlayBrunoStandClip(e, unit, fin, 1.65f, Mathf.Max(0.45f, core.ActionRemaining));
                    }
                    float rise = r != null && r.Phase == BrunoRPhase.FinisherWindup
                        ? Mathf.Clamp01(r.PhaseElapsed / Mathf.Max(0.06f, r.FinisherWindupDuration))
                        : 1f;
                    sv.LastVerticalOffset = Mathf.Lerp(-0.08f, 0.34f, rise * rise);
                    sv.LastPitchDeg = Mathf.Lerp(8f, -12f, rise);
                    sv.LastForwardOffset = Mathf.Lerp(0.06f, 0.22f, rise);
                    return core.ActionRemaining > 0f || (r != null && r.Phase == BrunoRPhase.FinisherWindup);
                }
                default:
                    return false;
            }
        }

        sealed partial class BrunoLoadoutView
        {
            public BrunoRPhase LastRPhase;
            public AudioSource RushVoiceSource;
            public AudioLowPassFilter RushVoiceLowPass;
            public bool RushVoicePaused;
            public float RushVictimFlinchRemaining;
            public float RushVictimFlinchSign = 1f;
            public int RushBarrageSoundSeq;

            void EnsureRushVoiceSource(Vector3 worldPos)
            {
                if (RushVoiceSource == null)
                {
                    var go = new GameObject("BrunoRushVoice") { hideFlags = HideFlags.DontSave };
                    go.transform.position = worldPos;
                    RushVoiceSource = go.AddComponent<AudioSource>();
                    RushVoiceSource.playOnAwake = false;
                    RushVoiceSource.loop = false;
                    RushVoiceSource.spatialBlend = 1f;
                    RushVoiceSource.rolloffMode = AudioRolloffMode.Linear;
                    RushVoiceSource.minDistance = 14f;
                    RushVoiceSource.maxDistance = 105f;
                    RushVoiceLowPass = go.AddComponent<AudioLowPassFilter>();
                    RushVoiceLowPass.enabled = false;
                }
                else
                {
                    RushVoiceSource.transform.position = worldPos;
                }
            }

            public void PlayManagedRushVoice(string clipPath, Vector3 worldPos, float unitTimeScale, float volumeScale, bool worldPaused)
            {
                var clip = LoadClip(clipPath, defaultIkkiFolder: true);
                if (clip == null) return;
                EnsureRushVoiceSource(worldPos);
                RushVoiceSource.Stop();
                RushVoiceSource.clip = clip;
                RushVoiceSource.volume = GameSettings.Current.SfxVolume * volumeScale;
                ViewClock.ApplyBulletTimeAudio(RushVoiceSource, null, RushVoiceLowPass, unitTimeScale);
                RushVoiceSource.Play();
                RushVoicePaused = worldPaused;
                if (worldPaused) RushVoiceSource.Pause();
            }

            public void StopManagedRushVoice()
            {
                if (RushVoiceSource != null && RushVoiceSource.isPlaying)
                    RushVoiceSource.Stop();
                RushVoicePaused = false;
            }

            void MarkBrunoRSeen(bool resetActive)
            {
                if (!resetActive) return;
                LastRPhase = BrunoRPhase.None;
                RushVictimFlinchRemaining = 0f;
                RushBarrageSoundSeq = 0;
                StopManagedRushVoice();
            }

            void CleanupBrunoR()
            {
                LastRPhase = BrunoRPhase.None;
                RushVictimFlinchRemaining = 0f;
                RushBarrageSoundSeq = 0;
                if (RushVoiceSource != null)
                {
                    Destroy(RushVoiceSource.gameObject);
                    RushVoiceSource = null;
                    RushVoiceLowPass = null;
                }
            }

            public bool SyncBrunoRAnims(UnitViews owner, Entry e, Unit unit, bool hidden, float dt, bool allowBodyPose)
            {
                if (RushVictimFlinchRemaining > 0f)
                    RushVictimFlinchRemaining = Mathf.Max(0f, RushVictimFlinchRemaining - dt);

                if (RushVoiceSource != null)
                {
                    if (owner.wasWorldPaused && RushVoiceSource.isPlaying)
                    {
                        RushVoiceSource.Pause();
                        RushVoicePaused = true;
                    }
                    else if (!owner.wasWorldPaused && RushVoicePaused)
                    {
                        RushVoiceSource.UnPause();
                        RushVoicePaused = false;
                    }
                    if (RushVoiceSource.isPlaying && e.Transform != null)
                    {
                        RushVoiceSource.transform.position = e.Transform.position;
                        ViewClock.ApplyBulletTimeAudio(RushVoiceSource, null, RushVoiceLowPass, unit.TimeScale);
                    }
                }

                var r = BrunoR.Of(unit);
                if (r != null && unit.IsAlive && r.Phase != BrunoRPhase.None)
                {
                    bool showHeroPose = allowBodyPose && !unit.MoveTarget.HasValue && unit.Dash == null && unit.Casting == null;
                    if (showHeroPose && !hidden && e.Animation != null)
                    {
                        if (r.Phase == BrunoRPhase.Dashing)
                        {
                            if (LastRPhase != BrunoRPhase.Dashing || e.Clip == null)
                            {
                                string clip = ResolveClip(e.Animation, "rush_start") ?? ResolveClip(e.Animation, "stand_command");
                                if (clip != null)
                                {
                                    e.ActionBaseRate = 1.65f;
                                    e.ActionRemaining = 0.45f;
                                    e.PlayOutRate = -1f;
                                    PlayFromStart(e, clip, 1.65f * unit.TimeScale, unit.TimeScale);
                                }
                            }
                            else
                            {
                                e.ActionRemaining = Mathf.Max(e.ActionRemaining, 0.14f);
                            }
                        }
                        else if (r.Phase == BrunoRPhase.Barrage)
                        {
                            string clip = ResolveClip(e.Animation, "rush_loop") ?? ResolveClip(e.Animation, "ari_loop");
                            if (clip != null)
                            {
                                var st = e.Animation[clip];
                                if (st != null) st.wrapMode = WrapMode.Loop;
                                if (LastRPhase != BrunoRPhase.Barrage || e.Clip != clip || !e.Animation.IsPlaying(clip))
                                {
                                    e.ActionBaseRate = 1.55f;
                                    e.ActionRemaining = Mathf.Max(0.30f, r.BarrageDuration - r.PhaseElapsed + 0.14f);
                                    e.PlayOutRate = -1f;
                                    PlayFromStart(e, clip, 1.55f * unit.TimeScale, unit.TimeScale, fadeOverride: 0.09f);
                                }
                                else
                                {
                                    e.ActionRemaining = Mathf.Max(e.ActionRemaining, 0.16f);
                                }
                            }
                        }
                        else if (r.Phase == BrunoRPhase.FinisherWindup)
                        {
                            if (LastRPhase != BrunoRPhase.FinisherWindup || e.Clip == null)
                            {
                                string clip = ResolveClip(e.Animation, "rush_end") ?? ResolveClip(e.Animation, "ari_end");
                                if (clip != null)
                                {
                                    e.ActionBaseRate = 1.80f;
                                    e.ActionRemaining = r.FinisherWindupDuration + 0.30f;
                                    e.PlayOutRate = 1.20f;
                                    PlayFromStart(e, clip, 1.80f * unit.TimeScale, unit.TimeScale, fadeOverride: 0.07f);
                                }
                            }
                        }
                    }
                    else if (!showHeroPose && e.Animation != null && e.Clip != null
                        && (e.Clip == "rush_start" || e.Clip == "rush_loop" || e.Clip == "ari_loop" || e.Clip == "rush_end" || e.Clip == "ari_end"))
                    {
                        ClearActionClip(e);
                    }

                    LastRPhase = r.Phase;
                    return showHeroPose;
                }

                if (LastRPhase == BrunoRPhase.Barrage || LastRPhase == BrunoRPhase.FinisherWindup)
                {
                    // Cut Ari-Ari voice immediately if interrupted before the finisher impact landed.
                    if (LastRPhase == BrunoRPhase.Barrage)
                        StopManagedRushVoice();
                }
                LastRPhase = BrunoRPhase.None;
                return false;
            }

            bool OnBrunoRAbilityCue(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
            {
                var r = BrunoR.Of(unit);
                int rIdx = r != null ? IndexOfAbility(unit, r) : -1;
                if (rIdx < 0 || ev.AbilityIndex != rIdx) return false;

                BrunoR.UnpackCue(ev.SecondaryId, out int cue, out _);
                Vector3 worldPos = WorldScale.ToWorld(ev.Position);
                bool posVisible = !hidden || owner.IsPointVisible(ev.Position);
                EnsureVfx();

                Vector3 fwd = r != null
                    ? new Vector3(r.RushDir.X, 0f, r.RushDir.Y)
                    : (e.Transform != null ? e.Transform.forward : Vector3.forward);
                if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
                fwd.Normalize();

                switch (cue)
                {
                    case BrunoR.CueDashStart:
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoStandRushSfx, worldPos + Vector3.up * 0.85f, unit.TimeScale, unit.Id, volumeScale: 0.96f);
                            owner.PlayPositionalSound(BrunoRushLaunchVoiceSfx, e.Transform != null ? e.Transform.position : worldPos, unit.TimeScale, unit.Id, volumeScale: 0.84f);
                            ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 0.75f, Vector3.up, fwd, 12, 1.05f);
                            KatakanaVfx.SpawnZipperCue(worldPos + Vector3.up * 0.70f, fwd, count: 2, scale: 0.95f);
                            if (own) FollowCamera.Shake(1.4f, 0.08f);
                        }
                        break;

                    case BrunoR.CueBarrageStart:
                        RushBarrageSoundSeq = 0;
                        RushVictimFlinchRemaining = 0.12f;
                        RushVictimFlinchSign = -RushVictimFlinchSign;
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoOramudaSfx, worldPos + Vector3.up * 1.0f, unit.TimeScale, unit.Id, volumeScale: 0.95f);
                            owner.PlayPositionalSound(BrunoBarrageHitMedSfx, worldPos + Vector3.up * 1.05f, unit.TimeScale, unit.Id, volumeScale: 0.96f);
                            string voice = (ev.Id & 1u) == 0u ? BrunoRushAriVoice1Sfx : BrunoRushAriVoice2Sfx;
                            PlayManagedRushVoice(voice, e.Transform != null ? e.Transform.position + Vector3.up * 1.1f : worldPos, unit.TimeScale, 1.06f, owner.wasWorldPaused);
                            ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 1.0f, Vector3.up, fwd, 16, 1.18f);
                            KatakanaVfx.SpawnAriBarrage(worldPos + Vector3.up * 0.35f, fwd, count: 3, scale: 0.98f);
                            if (own) FollowCamera.Shake(1.8f, 0.09f);
                        }
                        break;

                    case BrunoR.CueBarrageHit:
                    {
                        RushVictimFlinchRemaining = 0.09f;
                        RushVictimFlinchSign = -RushVictimFlinchSign;
                        int seq = RushBarrageSoundSeq++;
                        if (posVisible)
                        {
                            Vector3 hitW = worldPos + Vector3.up * (0.95f + ((seq % 3) - 1) * 0.22f);
                            owner.PlayPositionalSound((seq & 1) == 0 ? BrunoBarrageHitSmallSfx : BrunoBarrageHitMedSfx,
                                hitW, unit.TimeScale, unit.Id, volumeScale: 0.86f);
                            if (seq % 4 == 0)
                                owner.PlayPositionalSound(BrunoStandSwingSfx, hitW, unit.TimeScale, unit.Id, volumeScale: 0.68f);
                            ZipperVfx.SpawnBurstSparks(hitW, Vector3.up, fwd, 6, 0.88f);
                            if (seq % 2 == 0)
                                KatakanaVfx.SpawnAriBarrage(hitW - Vector3.up * 0.55f, fwd, count: 2, scale: 0.88f);
                            if (own) FollowCamera.Shake(0.9f, 0.045f);
                        }
                        break;
                    }

                    case BrunoR.CueFinisherWindup:
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoSlamSwingSfx, worldPos + Vector3.up * 1.0f, unit.TimeScale, unit.Id, volumeScale: 0.95f);
                            ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 0.75f, Vector3.up, fwd, 12, 1.10f);
                        }
                        break;

                    case BrunoR.CueFinisherImpact:
                        StopManagedRushVoice();
                        if (posVisible)
                        {
                            Vector3 hitW = worldPos + Vector3.up * 1.15f;
                            owner.PlayPositionalSound(BrunoStandHitHeavySfx, hitW, unit.TimeScale, unit.Id, volumeScale: 1.24f);
                            owner.PlayPositionalSound(BrunoGroundHitSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.08f);
                            owner.PlayPositionalSound(BrunoRushFinisherVoiceSfx, e.Transform != null ? e.Transform.position : hitW, unit.TimeScale, unit.Id, volumeScale: 1.08f);
                            ZipperVfx.SpawnBurstSparks(hitW, Vector3.up, fwd, 26, 1.38f);
                            KatakanaVfx.SpawnImpactBurst(hitW + Vector3.up * 0.25f, heavy: true, scale: 1.22f);
                            if (own) FollowCamera.Shake(3.4f, 0.14f);
                        }
                        break;

                    case BrunoR.CueClash:
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoStandGuardSfx, worldPos + Vector3.up * 0.9f, unit.TimeScale, unit.Id, volumeScale: 1.05f);
                            ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 0.95f, Vector3.up, fwd, 18, 1.20f);
                            if (own) FollowCamera.Shake(2.2f, 0.10f);
                        }
                        break;
                }

                return true;
            }

            void OnBrunoRLateUpdate(UnitViews owner, Entry e)
            {
                var unit = e.CurrentUnit;
                if (unit == null || !unit.IsAlive) return;

                var r = BrunoR.Of(unit);
                if (r == null || (r.Phase != BrunoRPhase.Barrage && r.Phase != BrunoRPhase.FinisherWindup))
                    return;
                if (r.VictimId < 0 || r.VictimId >= owner.entries.Count) return;

                var ve = owner.entries[r.VictimId];
                if (ve?.Transform == null || ve.CurrentUnit == null || !ve.CurrentUnit.IsAlive || ve.HiddenByFog)
                    return;

                Vector3 fwd = new Vector3(r.RushDir.X, 0f, r.RushDir.Y);
                if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
                fwd.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

                float flinchU = Mathf.Clamp01(RushVictimFlinchRemaining / 0.11f);
                float pitch = -8f - flinchU * 11f;
                float roll = RushVictimFlinchSign * flinchU * 10f;
                ve.Transform.position += fwd * (flinchU * 0.09f) + right * (RushVictimFlinchSign * flinchU * 0.05f);
                ve.Transform.rotation = Quaternion.LookRotation(-fwd, Vector3.up) * Quaternion.Euler(pitch, 0f, roll);
                string hurtClip = ResolveClip(ve.Animation, "hurt") ?? ResolveVictimAirborneClip(ve.Animation);
                SampleVictimClip(ve, hurtClip, 0.14f + flinchU * 0.24f);
            }
        }
    }
}
