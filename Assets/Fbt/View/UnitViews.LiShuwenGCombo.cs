using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        internal const string LiShuwenGVoice0 = "LiShuwen/li_shuwen_g_voice_0";
        internal const string LiShuwenGVoice1 = "LiShuwen/li_shuwen_g_voice_1";
        internal const string LiShuwenGVoice2 = "LiShuwen/li_shuwen_g_voice_2";
        internal const string LiShuwenGVoice3 = "LiShuwen/li_shuwen_g_voice_3";
        internal const string LiShuwenGExtraSound = "LiShuwen/li_shuwen_g_combo_extra";
        const float LiShuwenGExtraMissCutoff = 2.7f;

        sealed class LiShuwenGComboViewState
        {
            public GameObject AudioHost;
            public AudioSource GlobalAudio;
            public AudioSource VoiceAudio;
            public AudioSource ExtraAudio;
            public bool ExtraPlaying, ExtraHitConfirmed;
            public float ExtraElapsed;
            public VfxPlayer.Effect StanceGoldAuraFx;
            public VfxPlayer.Effect StanceSmokeFx;
            public Transform RightHandBone;
            public bool HandBoneSearched;
            public LiShuwenComboStage LastStage;
            public float DashFlameAccum = -1f;
            public LiShuwenTrailState DashGhostTrail;
            public bool ChamberWindupRingSpawned;
            public bool ChamberStompSlammed;
            public bool StrikePunchLanded;
            public byte SumiEStampFlags;
            public int FrozenVictimId = -1;
            public string FrozenVictimClip;
            public float FrozenVictimTime;

            public void StopStanceFx(bool destroy)
            {
                StopOrDestroy(ref StanceGoldAuraFx, destroy);
                StopOrDestroy(ref StanceSmokeFx, destroy);
            }

            public void ResetChamberFlags()
            {
                ChamberWindupRingSpawned = false;
                ChamberStompSlammed = false;
            }

            public void Reset(bool destroyFx)
            {
                StopStanceFx(destroyFx);
                ResetChamberFlags();
                StrikePunchLanded = false;
                SumiEStampFlags = 0;
                DashFlameAccum = -1f;
                DashGhostTrail.Reset();
                FrozenVictimId = -1;
                FrozenVictimClip = null;
                FrozenVictimTime = 0f;
                LastStage = LiShuwenComboStage.None;
            }

            public void Cleanup()
            {
                Reset(destroyFx: true);
                if (GlobalAudio != null) GlobalAudio.Stop();
                if (VoiceAudio != null) VoiceAudio.Stop();
                if (ExtraAudio != null) ExtraAudio.Stop();
                GlobalAudio = VoiceAudio = ExtraAudio = null;
                if (AudioHost != null) DestroyRuntimeObject(ref AudioHost);
                ExtraPlaying = ExtraHitConfirmed = false; ExtraElapsed = 0f;
                RightHandBone = null;
                HandBoneSearched = false;
            }

            static void StopOrDestroy(ref VfxPlayer.Effect fx, bool destroy)
            {
                if (fx == null) return;
                if (fx.IsAlive) { if (destroy) fx.Destroy(); else fx.Stop(); }
                fx = null;
            }
        }

        const float LiShuwenGStanceWuerdaEnd = 1.24f;
        const float LiShuwenGDashTskStart = 0.33f;
        const float LiShuwenGStrikeContactProgress = 0.075f;
        const float LiShuwenGStrikeWuerdaMid = 8.55f;
        const float LiShuwenGStrikeWuerdaEnd = 8.75f;
        const float LiShuwenGPierceWuerdaEnd = 8.92f;
        const float LiShuwenGSumiEWuerdaHold = 8.85f;

        const float LiShuwenGDashFlameInterval = 0.030f;
        const float LiShuwenGDashGhostSpacing = 1.20f;

        // Normalized [0..1] sRGB tints (Wc3Mdx.shader saturates v.Color.rgb to [0..1], so values >1 clip into lemon-yellow/peach!).
        static readonly Color LiShuwenGStanceGoldTint = new Color(1.0f, 0.72f, 0.24f, 0.95f);
        static readonly Color LiShuwenGStanceSmokeTint = new Color(0.28f, 0.22f, 0.95f, 0.78f);
        static readonly Color LiShuwenGDashFlameTint = new Color(1.0f, 0.42f, 0.06f, 1.0f);
        static readonly Color LiShuwenGStompFireTint = new Color(1.0f, 0.32f, 0.04f, 1.0f);
        static readonly Color LiShuwenGDashGhostTint = Color.white;
        static readonly Color LiShuwenGDashGhostGlow = Color.clear;
        static readonly Color LiShuwenGStrikeCrimsonTint = new Color(1.0f, 0.11f, 0.04f, 1.0f);
        static readonly Color LiShuwenGStrikeGoldBackTint = new Color(1.0f, 0.52f, 0.08f, 1.0f);
        static readonly Color LiShuwenGStrikeRingWhiteTint = new Color(1.0f, 0.99f, 0.96f, 1.0f);

        // Pre-creates G-combo sources on an inactive child GO so Unity 6 never warns when unit root carries AudioLowPassFilter.
        static void EnsureLiShuwenGAudioHost(Entry e, LiShuwenGComboViewState gs)
        {
            if (gs.AudioHost != null || e?.Transform == null) return;
            var go = new GameObject("LiShuwenGAudio");
            go.SetActive(false);
            go.transform.SetParent(e.Transform, false);
            gs.GlobalAudio = AddAudioSource(go, spatial: false);
            gs.VoiceAudio = AddAudioSource(go, spatial: true);
            gs.VoiceAudio.spatialBlend = 0f;
            gs.ExtraAudio = AddAudioSource(go, spatial: true);
            go.SetActive(true);
            gs.AudioHost = go;
        }

        static AudioSource EnsureLiShuwenGGlobalAudio(Entry e, LiShuwenGComboViewState gs)
        {
            if (gs.GlobalAudio == null) EnsureLiShuwenGAudioHost(e, gs);
            return gs.GlobalAudio;
        }

        static AudioSource EnsureLiShuwenGVoiceAudio(Entry e, LiShuwenGComboViewState gs)
        {
            if (gs.VoiceAudio == null) EnsureLiShuwenGAudioHost(e, gs);
            return gs.VoiceAudio;
        }

        void PlayLiShuwenGExtra(Entry e, LiShuwenGComboViewState gs, bool localOnly, bool hidden)
        {
            gs.ExtraPlaying = false; gs.ExtraHitConfirmed = false; gs.ExtraElapsed = 0f;
            if (e?.Transform == null || (localOnly && hidden)) return;
            if (gs.ExtraAudio == null) EnsureLiShuwenGAudioHost(e, gs);
            if (gs.ExtraAudio == null || !gs.ExtraAudio.isActiveAndEnabled) return;
            var clip = LoadClip(LiShuwenGExtraSound, defaultIkkiFolder: false);
            if (clip == null) return;
            gs.ExtraAudio.Stop();
            gs.ExtraAudio.spatialBlend = localOnly ? 1f : 0f;
            gs.ExtraAudio.clip = clip;
            gs.ExtraAudio.volume = GameSettings.Current.SfxVolume;
            gs.ExtraAudio.pitch = 1f;
            gs.ExtraAudio.Play();
            gs.ExtraPlaying = true;
        }

        static void PlayLiShuwenGGlobalSound(Entry e, LiShuwenGComboViewState gs, string clipPath, float volumeScale = 1f)
        {
            if (string.IsNullOrEmpty(clipPath) || e == null || gs == null) return;
            var src = EnsureLiShuwenGGlobalAudio(e, gs);
            if (src == null || !src.isActiveAndEnabled) return;
            var clip = LoadClip(clipPath, defaultIkkiFolder: false);
            if (clip != null)
                src.PlayOneShot(clip, GameSettings.Current.SfxVolume * volumeScale);
        }

        void PlayLiShuwenGVoice(Entry e, LiShuwenGComboViewState gs, Unit caster, Vector3 pos, string clipPath,
            bool forceGlobal, bool participant, bool hidden, float volumeScale = 1f)
        {
            if (string.IsNullOrEmpty(clipPath) || e == null || gs == null) return;
            if (!forceGlobal && !participant && hidden)
            {
                if (gs.VoiceAudio != null && gs.VoiceAudio.isPlaying) gs.VoiceAudio.Stop();
                if (boundClient?.World?.HasLenStealth(caster) != true)
                    PlayPositionalSound(clipPath, pos, caster.TimeScale, caster.Id);
                return;
            }
            var src = EnsureLiShuwenGVoiceAudio(e, gs);
            if (src == null || !src.isActiveAndEnabled) return;
            var clip = LoadClip(clipPath, defaultIkkiFolder: false);
            if (clip == null) return;
            src.Stop();
            src.spatialBlend = (forceGlobal || participant) ? 0f : 1f;
            src.clip = clip;
            src.volume = GameSettings.Current.SfxVolume * volumeScale;
            src.pitch = 1f;
            src.Play();
        }

        static Transform ResolveLiShuwenRightHand(Entry e, LiShuwenGComboViewState gs)
        {
            if (gs.HandBoneSearched) return gs.RightHandBone;
            gs.HandBoneSearched = true;
            if (e?.Transform == null) return null;
            var trs = e.Transform.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < trs.Length; i++)
            {
                if (trs[i].name == "Hand Right Ref") { gs.RightHandBone = trs[i]; return gs.RightHandBone; }
                if (trs[i].name == "Bip001 R Hand" && gs.RightHandBone == null) gs.RightHandBone = trs[i];
            }
            return gs.RightHandBone;
        }

        bool IsLiShuwenGParticipant(Unit caster, LiShuwenCombo combo, int targetIdOverride = -1)
        {
            if (boundUnitId < 0) return false;
            if (caster != null && boundUnitId == caster.Id) return true;
            int vId = targetIdOverride >= 0 ? targetIdOverride : (combo != null ? combo.VictimId : -1);
            return vId >= 0 && boundUnitId == vId;
        }

        void PlayLiShuwenGCueAudio(Entry e, LiShuwenGComboViewState gs, Unit caster, Vector3 pos, string clipPath,
            bool forceGlobal, bool participant, bool hidden, float volumeScale = 1f)
        {
            if (forceGlobal || participant)
                PlayLiShuwenGGlobalSound(e, gs, clipPath, volumeScale);
            else if (!hidden)
                PlaySound(e, clipPath, volumeScale);
            else if (boundClient?.World?.HasLenStealth(caster) != true)
                PlayPositionalSound(clipPath, pos, caster.TimeScale, caster.Id);
        }

        void HandleLiShuwenGComboCue(Entry e, LiShuwenLoadoutView lv, Unit unit, LiShuwenCombo combo,
            in SimEvent ev, bool own, bool hidden)
        {
            LiShuwenCombo.DecodeCue(ev.SecondaryId, out short cue, out int targetId, out bool flag);
            var gs = lv.GCombo;
            bool participant = IsLiShuwenGParticipant(unit, combo, targetId);
            var dir2 = combo.AttackDir.LengthSquared() > 1e-6f ? combo.AttackDir : Simulation.SafeForward(unit);
            var dir3 = new Vector3(dir2.X, 0f, dir2.Y).normalized;
            var rot = dir3.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir3) : (e.Transform != null ? e.Transform.rotation : Quaternion.identity);
            Vector3 casterGround;
            if (e.Transform != null) { casterGround = e.Transform.position; casterGround.y = WorldScale.GroundY(casterGround.x, casterGround.z); }
            else casterGround = WorldScale.ToWorld(unit.Position);
            var eventPos = ev.Position.LengthSquared() > 1e-4f ? WorldScale.ToWorld(ev.Position) : casterGround;
            bool visible = participant || !hidden || IsPointVisible(ev.Position);

            switch (cue)
            {
                case LiShuwenCombo.CueStanceStart:
                {
                    bool lenLocal = !own && boundClient?.World?.HasLenStealth(unit) == true;
                    // Global 2D NP activation warning (localized to 3D + FoW-gated when paired with Len).
                    PlayLiShuwenGVoice(e, gs, unit, casterGround, LiShuwenGVoice0, forceGlobal: !lenLocal, participant: participant, hidden: hidden, volumeScale: 1.05f);
                    if (!lenLocal) PlayLiShuwenGGlobalSound(e, gs, LiShuwenFProcSound, 0.70f);
                    else if (!hidden) PlaySound(e, LiShuwenFProcSound, 0.70f);
                    PlayLiShuwenGExtra(e, gs, lenLocal, hidden);
                    if (own) FollowCamera.Shake(2.6f, 0.28f);
                    break;
                }

                case LiShuwenCombo.CueDashLaunch:
                    PlayLiShuwenGCueAudio(e, gs, unit, casterGround, LiShuwenFProcSound, forceGlobal: false, participant: participant, hidden: hidden, volumeScale: 1.0f);
                    if (visible)
                    {
                        var takeoff = SpawnTimed(AbilityVisual.LiShuwenGFlamePlumeEffect, unit, -1, null, 0.72f, casterGround, rot);
                        if (takeoff != null) { takeoff.Scale = 1.35f; takeoff.SetTint(LiShuwenGDashFlameTint); takeoff.SetSequence(0); }
                        var dust = SpawnTimed(AbilityVisual.LiShuwenEDashDustEffect, unit, -1, null, 1.15f, casterGround, rot);
                        if (dust != null) { dust.Scale = 1.25f; dust.SetTint(LiShuwenGDashFlameTint); dust.SetSequence(0); }
                    }
                    if (own) FollowCamera.Shake(5.5f, 0.16f);
                    break;

                case LiShuwenCombo.CueLockHit:
                    gs.ResetChamberFlags();
                    gs.ExtraHitConfirmed = true;
                    PlayLiShuwenGVoice(e, gs, unit, eventPos, LiShuwenGVoice1, forceGlobal: false, participant: participant, hidden: hidden, volumeScale: 1.05f);
                    PlayLiShuwenGCueAudio(e, gs, unit, eventPos, "LiShuwen/K-UW-FHit2", forceGlobal: false, participant: participant, hidden: hidden, volumeScale: 0.90f);
                    if (visible)
                    {
                        var trail = SpawnTimed(AbilityVisual.LiShuwenEDashBurstEffect, unit, -1, null, 0.42f, casterGround + Vector3.up * 0.78f - dir3 * 0.30f, Quaternion.LookRotation(-dir3));
                        if (trail != null) { trail.Scale = 1.00f; trail.SetTint(LiShuwenGDashGhostTint); trail.SetSequence(0); }
                    }
                    if (participant) FollowCamera.Shake(4.0f, 0.12f);
                    break;

                case LiShuwenCombo.CueStrikePunch:
                    // Voice 2 leads the explosive wuerda whip-turn (8.11 -> 8.20s); impact ring, SFX & flash fire
                    // frame-accurately in ShowLiShuwenGCombo right as wuerda reaches full extension (F556 = 8.20s)!
                    gs.StrikePunchLanded = false;
                    PlayLiShuwenGVoice(e, gs, unit, eventPos, LiShuwenGVoice2, forceGlobal: false, participant: participant, hidden: hidden, volumeScale: 1.12f);
                    break;

                case LiShuwenCombo.CueStrikeTick:
                    if (flag)
                    {
                        // THE ONE SINGLE 20x AGI DETONATION (step_107_shot_4..6 -> step_129_shot_5):
                        // Blinding white flash -> colossal blast dome + rear jet + THE ONE continuous piercing beam born inside the blast!
                        PlayLiShuwenGCueAudio(e, gs, unit, eventPos, LiShuwenFHitSound, forceGlobal: false, participant: participant, hidden: hidden, volumeScale: 1.15f);
                        PlayLiShuwenGCueAudio(e, gs, unit, eventPos, LiShuwenEHitSound, forceGlobal: false, participant: participant, hidden: hidden, volumeScale: 1.05f);
                        if (visible)
                            SpawnStrikeCrimsonBlastBeat(e, gs, unit, combo, targetId, casterGround, eventPos, dir3, rot);
                        if (participant)
                            FollowCamera.Shake(15.0f, 0.30f);
                    }
                    break;

                case LiShuwenCombo.CueCrimsonPierce:
                    // NO second beam, NO second pop/ring/wave: the single blast-born piercing beam is already thinning & cooling smoothly
                    // into a razor ember thread against the pitch-dark burnt-crimson void (step_129_shot_2..5) — play only Voice 3!
                    PlayLiShuwenGVoice(e, gs, unit, eventPos, LiShuwenGVoice3, forceGlobal: false, participant: participant, hidden: hidden, volumeScale: 1.12f);
                    break;

                case LiShuwenCombo.CueSumiEStart:
                    gs.SumiEStampFlags = 0;
                    if (participant) FollowCamera.Shake(4.5f, 0.12f);
                    break;

                case LiShuwenCombo.CueSumiEFinisher:
                    // Kanji ink-shatter blinding white flash detonation (step_317_shot_5 -> step_317_shot_6/7)!
                    PlayLiShuwenGCueAudio(e, gs, unit, eventPos, "LiShuwen/K-UW-HitDuang", forceGlobal: false, participant: participant, hidden: hidden, volumeScale: 1.18f);
                    PlayLiShuwenGCueAudio(e, gs, unit, eventPos, LiShuwenFHitSound, forceGlobal: false, participant: participant, hidden: hidden, volumeScale: 1.05f);
                    PlayLiShuwenGCueAudio(e, gs, unit, eventPos, LiShuwenEHitSound, forceGlobal: false, participant: participant, hidden: hidden, volumeScale: 0.95f);
                    if (participant) FollowCamera.Shake(flag ? 14.5f : 12.0f, 0.32f);
                    break;

                case LiShuwenCombo.CueSurvivorBlast:
                    // Seamless momentum carry-through on exit from SumiEFreeze: no extra hit sound, no extra impact slam or shake —
                    // just subtle wind dust trailing the victim as they finish gliding back along the same trajectory!
                    if (visible)
                    {
                        var ground = eventPos;
                        ground.y = WorldScale.GroundY(ground.x, ground.z);
                        var dust = SpawnTimed(AbilityVisual.LiShuwenEDashDustEffect, unit, -1, null, 0.95f, ground, rot);
                        if (dust != null) { dust.Scale = 1.15f; dust.SetSequence(0); }
                    }
                    break;
            }
        }

        void SpawnChamberFootStompImpact(Entry e, LiShuwenGComboViewState gs, Unit unit, Vector3 casterGround, Vector3 dir3, Quaternion rot, bool participant, bool hidden)
        {
            var stompPos = casterGround + dir3 * 0.45f;
            stompPos.y = WorldScale.GroundY(stompPos.x, stompPos.z);
            var backRot = Quaternion.LookRotation(-dir3);

            // Earth-shattering Bajiquan Zhenjiao foot stomp (step_95_shot_3..5): layered thunder SFX, blazing fiery orange-red eruption, cracks & rock shatter!
            PlayLiShuwenGCueAudio(e, gs, unit, stompPos, LiShuwenEHitSound, forceGlobal: false, participant: participant, hidden: hidden, volumeScale: 1.15f);
            PlayLiShuwenGCueAudio(e, gs, unit, stompPos, LiShuwenFHitSound, forceGlobal: false, participant: participant, hidden: hidden, volumeScale: 1.05f);
            PlayLiShuwenGCueAudio(e, gs, unit, stompPos, LiShuwenFProcSound, forceGlobal: false, participant: participant, hidden: hidden, volumeScale: 0.90f);

            SpawnTimed(AbilityVisual.LiShuwenGStompCracksEffect, unit, -1, null, 2.20f, stompPos, Quaternion.identity);
            SpawnTimed(AbilityVisual.LiShuwenGStompFlareEffect, unit, -1, null, 1.40f, stompPos + Vector3.up * 0.12f, Quaternion.identity);
            SpawnTimed(AbilityVisual.LiShuwenGFireStreaksEffect, unit, -1, null, 1.00f, stompPos + Vector3.up * 0.35f, Quaternion.identity);

            var rockCrack = SpawnTimed(AbilityVisual.LiShuwenGStompRockCrackMdx, unit, -1, null, 2.20f, stompPos + Vector3.up * 0.03f, rot);
            if (rockCrack != null) { rockCrack.Scale = 1.15f; rockCrack.SetTint(LiShuwenGDashFlameTint); rockCrack.SetSequence(0); }
            var crater = SpawnTimed(AbilityVisual.LiShuwenGStompCraterMdx, unit, -1, null, 2.40f, stompPos + Vector3.up * 0.04f, rot);
            if (crater != null) { crater.Scale = 1.55f; crater.SetSequence(0); }
            var stomp = SpawnTimed(AbilityVisual.LiShuwenEHitStompEffect, unit, -1, null, 2.00f, stompPos, rot);
            if (stomp != null) { stomp.Scale = 1.75f; stomp.SetTint(LiShuwenGStompFireTint); stomp.SetSequence(0); }
            var fuzzy = SpawnTimed(AbilityVisual.LiShuwenEWallStompEffect, unit, -1, null, 1.40f, stompPos, rot);
            if (fuzzy != null) { fuzzy.Scale = 1.65f; fuzzy.SetTint(LiShuwenGStompFireTint); fuzzy.SetSequence(0); }
            var nitu = SpawnTimed(AbilityVisual.LiShuwenEHitNituEffect, unit, -1, null, 1.25f, stompPos + dir3 * 0.30f, backRot);
            if (nitu != null) { nitu.Scale = 1.45f; nitu.SetSequence(0); }
            var floorRing = SpawnTimed(AbilityVisual.LiShuwenEWallRingEffect, unit, -1, null, 0.95f, stompPos + Vector3.up * 0.08f, Quaternion.Euler(90f, 0f, 0f));
            if (floorRing != null) { floorRing.Scale = 2.20f; floorRing.SetTint(LiShuwenGStanceGoldTint); floorRing.SetSequence(0); }

            // Towering white-core fiery-orange pillar + fan-shaped blazing fire plumes behind both fighters (step_95_shot_3/4).
            SpawnLiShuwenGImpactPillar(unit.Id, stompPos + dir3 * 0.25f, dir3, 0.68f);
            var fireBurst = SpawnTimed(AbilityVisual.LiShuwenGImpactBurstEffect, unit, -1, null, 0.85f, stompPos + Vector3.up * 0.45f, rot);
            if (fireBurst != null) { fireBurst.Scale = 1.95f; fireBurst.SetTint(LiShuwenGStompFireTint); fireBurst.SetSequence(0); }
            for (int f = -1; f <= 1; f++)
            {
                var fanRot = rot * Quaternion.Euler(0f, f * 36f, 0f);
                var plume = SpawnTimed(AbilityVisual.LiShuwenGFlamePlumeEffect, unit, -1, null, 0.78f, stompPos + dir3 * (f * 0.20f), fanRot);
                if (plume != null) { plume.Scale = f == 0 ? 1.80f : 1.45f; plume.SetTint(LiShuwenGStompFireTint); plume.SetSequence(0); }
            }

            if (participant)
            {
                GameHud.TriggerScreenFlash(new Color(1f, 0.84f, 0.38f, 0.58f), new Color(1f, 0.84f, 0.38f, 0f), 0.12f);
                FollowCamera.Shake(18.5f, 0.36f);
            }
        }

        void SpawnStrikeWhiteRingBeat(Entry e, LiShuwenGComboViewState gs, Unit unit, int targetId,
            Vector3 casterGround, Vector3 victimGround, Vector3 dir3, Quaternion rot, float scale)
        {
            // Sampled directly off Bip001 R Hand at exact wuerda@8.20s (F556) contact frame (RH = 0.02, 1.25, +0.87):
            // pure-white vertical shockwave ring wraps cleanly around his outstretched right forearm/wrist!
            var hand = ResolveLiShuwenRightHand(e, gs);
            var fistWorld = hand != null ? hand.position : casterGround + Vector3.up * 1.25f + dir3 * 0.85f;

            var jabRing = SpawnTimed(AbilityVisual.LiShuwenTJabRingsEffect, unit, -1, null, 0.72f, fistWorld - dir3 * 0.14f, rot);
            if (jabRing != null)
            {
                jabRing.Scale = scale;
                jabRing.TimeScale = 0.28f;
                jabRing.SetTint(LiShuwenGStrikeRingWhiteTint);
                jabRing.SetSequence(0);
            }

            var goldRay = SpawnTimed(AbilityVisual.LiShuwenGImpactBurstEffect, unit, -1, null, 0.62f, casterGround + Vector3.up * 1.24f - dir3 * 0.35f, Quaternion.LookRotation(-dir3));
            if (goldRay != null)
            {
                goldRay.Scale = scale * 0.82f;
                goldRay.TimeScale = 0.45f;
                goldRay.SetTint(LiShuwenGDashFlameTint);
                goldRay.SetSequence(0);
            }
        }

        void SpawnStrikeCrimsonBlastBeat(Entry e, LiShuwenGComboViewState gs, Unit unit, LiShuwenCombo combo, int targetId,
            Vector3 casterGround, Vector3 victimGround, Vector3 dir3, Quaternion rot)
        {
            var hand = ResolveLiShuwenRightHand(e, gs);
            var flatDir = new Vector3(dir3.x, 0f, dir3.z).normalized;
            var fistWorld = hand != null ? hand.position : casterGround + Vector3.up * 1.23f + flatDir * 0.90f;
            var victimChest = victimGround + Vector3.up * 1.22f;
            var lanceDir = (flatDir + Vector3.up * 0.045f).normalized;
            var beamStart = new Vector3(fistWorld.x, (fistWorld.y + victimChest.y) * 0.5f, fistWorld.z);

            // Unified FGO strike blast (step_107_shot_5..7 -> step_129_shot_1..5):
            // 1) Colossal white-core crimson-rimmed parabolic dome & golden rear jet sweep outward (0.48s),
            // 2) ONE continuous piercing afterglow lance is born inside the same blast and smoothly thins across CrimsonPierce!
            float beamLife = Mathf.Max(0.45f, combo.StageRemaining) + combo.PierceDuration + 0.04f;
            SpawnLiShuwenGBlastCone(unit.Id, fistWorld, flatDir, 0.48f);
            SpawnLiShuwenGBackJet(unit.Id, casterGround + Vector3.up * 1.08f - flatDir * 0.30f, -flatDir, 0.46f);
            SpawnLiShuwenGPierceBeam(unit.Id, beamStart, lanceDir, beamLife);
            SpawnTimed(AbilityVisual.LiShuwenGFireStreaksEffect, unit, -1, null, 0.75f, fistWorld, rot);

            var coneWhite = SpawnTimed(AbilityVisual.LiShuwenTBlastConeEffect, unit, -1, null, 0.54f, fistWorld, rot);
            if (coneWhite != null) { coneWhite.Scale = 1.90f; coneWhite.SetTint(LiShuwenGStrikeRingWhiteTint); coneWhite.SetSequence(0); }

            var coneCrimson = SpawnTimed(AbilityVisual.LiShuwenTBlastConeEffect, unit, -1, null, 0.60f, fistWorld - flatDir * 0.12f, rot);
            if (coneCrimson != null) { coneCrimson.Scale = 2.25f; coneCrimson.SetTint(LiShuwenGStrikeCrimsonTint); coneCrimson.SetSequence(0); }

            var wave = SpawnTimed(AbilityVisual.LiShuwenTBlastWaveEffect, unit, -1, null, 0.62f, victimGround + flatDir * 0.85f, rot);
            if (wave != null) { wave.Scale = 2.05f; wave.SetTint(LiShuwenGStrikeCrimsonTint); wave.SetSequence(0); }

            var backJet = SpawnTimed(AbilityVisual.LiShuwenTBlastConeEffect, unit, -1, null, 0.48f, casterGround + Vector3.up * 1.08f - flatDir * 0.45f, Quaternion.LookRotation(-flatDir));
            if (backJet != null) { backJet.Scale = 1.35f; backJet.SetTint(LiShuwenGStrikeGoldBackTint); backJet.SetSequence(0); }

            var dust = SpawnTimed(AbilityVisual.LiShuwenEDashDustEffect, unit, -1, null, 0.95f, victimGround + flatDir * 1.4f, rot);
            if (dust != null) { dust.Scale = 1.60f; dust.SetTint(LiShuwenGStompFireTint); dust.SetSequence(0); }

            Entry vEntry = (uint)targetId < (uint)entries.Count ? entries[targetId] : null;
            if (vEntry != null && vEntry.Transform != null && vEntry.Transform.gameObject.activeSelf)
                SpawnWc3ChestEffect(AbilityVisual.LiShuwenEHitEnemyEffect, unit, targetId, vEntry, 0.90f, 1.35f);
        }

        bool ShowLiShuwenGCombo(Entry e, int entryIndex, LiShuwenLoadoutView lv, Simulation drawnWorld,
            Unit unit, LiShuwenCombo combo, bool hidden, bool own, Unit viewer)
        {
            var gs = lv.GCombo;
            if (gs.GlobalAudio != null)
            {
                if (wasWorldPaused && gs.GlobalAudio.isPlaying) gs.GlobalAudio.Pause();
                else if (!wasWorldPaused) gs.GlobalAudio.UnPause();
            }
            if (gs.VoiceAudio != null)
            {
                if (wasWorldPaused && gs.VoiceAudio.isPlaying) gs.VoiceAudio.Pause();
                else if (!wasWorldPaused) gs.VoiceAudio.UnPause();
            }
            if (gs.ExtraAudio != null)
            {
                if (wasWorldPaused && gs.ExtraAudio.isPlaying) gs.ExtraAudio.Pause();
                else if (!wasWorldPaused) gs.ExtraAudio.UnPause();
            }
            var stage = combo.Stage;
            if (stage >= LiShuwenComboStage.Chamber) gs.ExtraHitConfirmed = true;
            if (gs.ExtraPlaying)
            {
                if (gs.ExtraAudio == null || (!wasWorldPaused && !gs.ExtraAudio.isPlaying))
                    gs.ExtraPlaying = false;
                else if (!wasWorldPaused && !gs.ExtraHitConfirmed)
                {
                    gs.ExtraElapsed = Mathf.Max(gs.ExtraElapsed + frameDt, gs.ExtraAudio.time);
                    if (gs.ExtraElapsed >= LiShuwenGExtraMissCutoff) { gs.ExtraAudio.Stop(); gs.ExtraPlaying = false; }
                }
            }
            var prevStage = gs.LastStage;
            gs.LastStage = stage;

            bool visible = unit.IsAlive && !hidden && !e.MeshHidden && e.Transform != null;
            float dt = wasWorldPaused ? 0f : frameDt * unit.TimeScale;
            var podiumWorld = boundClient?.World ?? drawnWorld;
            bool suppressScreenFx = net != null && (net.CurrentLobbyPhase != Fbt.Net.LobbyPhase.InMatch
                || (podiumWorld != null && podiumWorld.Rounds.Enabled && podiumWorld.Rounds.MatchEnded)
                || (net.CanPreview && net.PreviewPodium));

            // Stage 1: Stance looping golden aura + dark purple smoke behind Li Shuwen (0:03 frame).
            bool inStance = visible && stage == LiShuwenComboStage.Stance;
            var groundPos = e.Transform != null ? e.Transform.position : Vector3.zero;
            if (inStance) groundPos.y = WorldScale.GroundY(groundPos.x, groundPos.z);
            var casterRot = e.Transform != null ? e.Transform.rotation : Quaternion.identity;

            SyncLoopEffect(ref gs.StanceGoldAuraFx, inStance, AbilityVisual.LiShuwenComboGatherEffect, unit.Id,
                groundPos, casterRot, destroyOnEnd: !visible || stage != LiShuwenComboStage.Stance, onSpawn: fx => fx.SetSequence(0));
            if (inStance && gs.StanceGoldAuraFx != null)
            {
                gs.StanceGoldAuraFx.SetUniformScale(Mathf.Lerp(0.58f, 0.86f, combo.StageProgress));
                gs.StanceGoldAuraFx.SetTint(LiShuwenGStanceGoldTint);
            }

            var smokePos = groundPos + Vector3.up * 0.72f - (e.Transform != null ? e.Transform.forward * 0.30f : Vector3.zero);
            SyncLoopEffect(ref gs.StanceSmokeFx, inStance, AbilityVisual.LiShuwenComboDragonAuraEffect, unit.Id,
                smokePos, Quaternion.identity, destroyOnEnd: !visible || stage != LiShuwenComboStage.Stance, onSpawn: fx => fx.SetSequence(0));
            if (inStance && gs.StanceSmokeFx != null)
            {
                gs.StanceSmokeFx.Scale = 1.25f;
                gs.StanceSmokeFx.SetTint(LiShuwenGStanceSmokeTint);
                gs.StanceSmokeFx.TimeScale = unit.TimeScale * 1.15f;
            }

            if (stage != LiShuwenComboStage.Chamber) gs.ResetChamberFlags();
            if (stage != LiShuwenComboStage.StrikeImpact) gs.StrikePunchLanded = false;
            if (stage != LiShuwenComboStage.SumiEFreeze) gs.SumiEStampFlags = 0;

            if (!combo.Active || !unit.IsAlive)
            {
                if (gs.FrozenVictimId >= 0) RestoreLiShuwenGFrozenVictimRotation(gs.FrozenVictimId);

                // Smoothly exit SumiEFreeze through the iconic 0:13->0:14 white flash back into live arena & play out wuerda tail.
                if (prevStage == LiShuwenComboStage.SumiEFreeze)
                {
                    bool wasParticipant = viewer != null && (viewer.Id == unit.Id || (gs.FrozenVictimId >= 0 && viewer.Id == gs.FrozenVictimId));
                    if (wasParticipant && !suppressScreenFx)
                        GameHud.TriggerScreenFlash(Color.white, new Color(1f, 1f, 1f, 0f), 0.20f);
                    if (visible && e.Animation != null && e.Animation["wuerda"] is AnimationState wEnd)
                    {
                        wEnd.wrapMode = WrapMode.ClampForever;
                        wEnd.time = LiShuwenGSumiEWuerdaHold;
                        wEnd.speed = 1.15f * unit.TimeScale;
                        e.Animation.Play("wuerda", PlayMode.StopAll);
                        e.Clip = "wuerda";
                        e.ActionBaseRate = 1.15f;
                        e.ActionRemaining = 0.16f;
                        e.PlayOutRate = 1.15f;
                    }
                }
                gs.DashFlameAccum = -1f;
                gs.DashGhostTrail.Reset();
                gs.FrozenVictimId = -1;
                gs.FrozenVictimClip = null;
                gs.FrozenVictimTime = 0f;
                return false;
            }

            // Stage 2: Blazing ground fire plumes + natural-color distance-spaced shoulder-barge (tsk) afterimages along the approach dash.
            if (stage == LiShuwenComboStage.Dash && visible && dt > 0f)
            {
                bool flameNow = gs.DashFlameAccum < 0f;
                if (flameNow) gs.DashFlameAccum = 0f;
                else gs.DashFlameAccum += dt;
                if (flameNow || gs.DashFlameAccum >= LiShuwenGDashFlameInterval)
                {
                    gs.DashFlameAccum %= LiShuwenGDashFlameInterval;
                    var fPos = e.Transform.position;
                    fPos.y = WorldScale.GroundY(fPos.x, fPos.z);
                    var plume = SpawnTimed(AbilityVisual.LiShuwenGFlamePlumeEffect, unit, -1, null, 0.58f, fPos, casterRot);
                    if (plume != null)
                    {
                        plume.Scale = 1.15f;
                        plume.SetTint(LiShuwenGDashFlameTint);
                        plume.SetSequence(0);
                    }
                    var burst = SpawnTimed(AbilityVisual.LiShuwenEDashBurstEffect, unit, -1, null, 0.42f, fPos + Vector3.up * 0.25f, casterRot);
                    if (burst != null)
                    {
                        burst.Scale = 1.05f;
                        burst.SetTint(LiShuwenGDashFlameTint);
                        burst.SetSequence(0);
                    }
                }

                float clipTime = e.Animation != null && e.Animation["tsk"] is AnimationState ts ? ts.time : LiShuwenGDashTskStart;
                StepLiShuwenAfterimageTrail(ref gs.DashGhostTrail, e, entryIndex, unit, e.Transform.position, e.Transform.rotation,
                    "tsk", clipTime, LiShuwenGDashGhostSpacing, startAlpha: 0.56f, fadeDelay: 0.02f, fadeDuration: 0.30f,
                    tint: LiShuwenGDashGhostTint, glow: LiShuwenGDashGhostGlow, freezeDuration: 0.04f);
            }
            else
            {
                gs.DashFlameAccum = -1f;
                if (!visible || stage != LiShuwenComboStage.Chamber || combo.StageProgress >= 0.22f)
                    gs.DashGhostTrail.Reset();
            }

            // Stage 3 (Chamber, 1.65s):
            //   p 0.00..0.25 = shoulder-barge (tsk) slow-mo slide deceleration with speed streaks (0:04.50-0:04.90)
            //   p 0.25..0.38 = snappy normal-speed rise from stance into high-knee lift (0:05.00-0:05.25)
            //   p 0.38..0.62 = heavy slow-mo hold right before foot hits floor + white floor ring & knee flame (0:05.25-0:05.65)
            //   p 0.62..1.00 = explosive normal-speed foot stomp slam (p=0.64) + ground shockwave & huge golden fire eruption (0:05.75-0:06.25)!
            bool participant = viewer != null && (viewer.Id == unit.Id || (combo.VictimId >= 0 && viewer.Id == combo.VictimId));
            if (stage == LiShuwenComboStage.Chamber && visible)
            {
                float cp = combo.StageProgress;
                var dir2 = combo.AttackDir.LengthSquared() > 1e-6f ? combo.AttackDir : Simulation.SafeForward(unit);
                var dir3 = new Vector3(dir2.X, 0f, dir2.Y).normalized;
                var cGround = e.Transform.position;
                cGround.y = WorldScale.GroundY(cGround.x, cGround.z);

                if (cp < 0.22f && dt > 0f)
                {
                    float clipTime = e.Animation != null && e.Animation["tsk"] is AnimationState ts ? ts.time : 0.72f;
                    StepLiShuwenAfterimageTrail(ref gs.DashGhostTrail, e, entryIndex, unit, e.Transform.position, e.Transform.rotation,
                        "tsk", clipTime, LiShuwenGDashGhostSpacing, startAlpha: 0.44f, fadeDelay: 0.03f, fadeDuration: 0.28f,
                        tint: LiShuwenGDashGhostTint, glow: LiShuwenGDashGhostGlow, freezeDuration: 0.05f);
                }

                if (!gs.ChamberWindupRingSpawned && cp >= 0.40f)
                {
                    gs.ChamberWindupRingSpawned = true;
                    // Slow-mo pre-stomp hold (step_95_shot_1/2): crisp flat white shockwave ring on floor + fiery orange knee flame jet!
                    var ring = SpawnTimed(AbilityVisual.LiShuwenEWallRingEffect, unit, -1, null, 0.65f, cGround + dir3 * 0.32f + Vector3.up * 0.06f, Quaternion.Euler(90f, 0f, 0f));
                    if (ring != null)
                    {
                        ring.Scale = 1.15f;
                        ring.TimeScale = 0.40f;
                        ring.SetTint(LiShuwenGStrikeRingWhiteTint);
                        ring.SetSequence(0);
                    }
                    var riseFlame = SpawnTimed(AbilityVisual.LiShuwenGFlamePlumeEffect, unit, -1, null, 0.55f, cGround + dir3 * 0.48f, casterRot);
                    if (riseFlame != null)
                    {
                        riseFlame.Scale = 1.15f;
                        riseFlame.TimeScale = 0.50f;
                        riseFlame.SetTint(LiShuwenGDashFlameTint);
                        riseFlame.SetSequence(0);
                    }
                }
                if (!gs.ChamberStompSlammed && cp >= 0.67f)
                {
                    gs.ChamberStompSlammed = true;
                    SpawnChamberFootStompImpact(e, gs, unit, cGround, dir3, casterRot, participant, hidden);
                }
            }

            // Per-kanji calligraphy stamp SFX & micro-shake synced to FGO 35-frame timestamps (0.10s Zesshou -> 0.30s Mouko -> 0.68s Kouhaizan).
            if (stage == LiShuwenComboStage.SumiEFreeze)
            {
                float sumiElapsed = combo.StageProgress * combo.StageDuration;
                var sPos = e.Transform != null ? e.Transform.position : groundPos;
                if ((gs.SumiEStampFlags & 1) == 0 && sumiElapsed >= 0.10f)
                {
                    gs.SumiEStampFlags |= 1;
                    PlayLiShuwenGCueAudio(e, gs, unit, sPos, "LiShuwen/K-UW-FHit2", forceGlobal: false, participant: participant, hidden: hidden, volumeScale: 0.92f);
                    if (participant) FollowCamera.Shake(3.6f, 0.08f);
                }
                if ((gs.SumiEStampFlags & 2) == 0 && sumiElapsed >= 0.30f)
                {
                    gs.SumiEStampFlags |= 2;
                    PlayLiShuwenGCueAudio(e, gs, unit, sPos, "LiShuwen/K-UW-FHit3", forceGlobal: false, participant: participant, hidden: hidden, volumeScale: 1.00f);
                    if (participant) FollowCamera.Shake(4.8f, 0.10f);
                }
                if ((gs.SumiEStampFlags & 4) == 0 && sumiElapsed >= 0.68f)
                {
                    gs.SumiEStampFlags |= 4;
                    PlayLiShuwenGCueAudio(e, gs, unit, sPos, "LiShuwen/K-UW-HitDuang", forceGlobal: false, participant: participant, hidden: hidden, volumeScale: 1.10f);
                    if (participant) FollowCamera.Shake(6.8f, 0.13f);
                }
            }

            // Sync exact verified FBX clip pose first so hand bones are posed before contact VFX spawn.
            SyncLiShuwenGComboClip(e, unit, combo);

            // Frame-accurate punch contact beat: fire white shockwave ring, hit SFX, flash & shake right as
            // wuerda reaches full right-arm extension (F556 = 8.20s at StrikeImpact p = 0.075)!
            if (stage == LiShuwenComboStage.StrikeImpact && !gs.StrikePunchLanded && combo.StageProgress >= LiShuwenGStrikeContactProgress)
            {
                gs.StrikePunchLanded = true;
                var dir2 = combo.AttackDir.LengthSquared() > 1e-6f ? combo.AttackDir : Simulation.SafeForward(unit);
                var dir3 = new Vector3(dir2.X, 0f, dir2.Y).normalized;
                var rot = dir3.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir3) : casterRot;
                Vector3 cGround;
                if (e.Transform != null) { cGround = e.Transform.position; cGround.y = WorldScale.GroundY(cGround.x, cGround.z); }
                else cGround = WorldScale.ToWorld(unit.Position);
                var vGround = combo.VictimId >= 0 && combo.VictimId < entries.Count && entries[combo.VictimId]?.Transform != null
                    ? entries[combo.VictimId].Transform.position
                    : WorldScale.ToWorld(combo.VictimAnchor);
                PlayLiShuwenGCueAudio(e, gs, unit, vGround, LiShuwenEHitSound, forceGlobal: false, participant: participant, hidden: hidden, volumeScale: 1.02f);
                if (visible)
                    SpawnStrikeWhiteRingBeat(e, gs, unit, combo.VictimId, cGround, vGround, dir3, rot, scale: 1.75f);
                if (participant && !suppressScreenFx)
                {
                    GameHud.TriggerScreenFlash(new Color(1f, 0.95f, 0.78f, 0.42f), new Color(1f, 0.95f, 0.78f, 0f), 0.10f);
                    FollowCamera.Shake(8.5f, 0.18f);
                }
            }

            // Freeze & tilt victim cleanly during StrikeImpact, CrimsonPierce, and SumiEFreeze (post-loop so silhouettes stay sharp even on lethal kill).
            if (stage >= LiShuwenComboStage.StrikeImpact && combo.VictimId >= 0)
            {
                float recoilPitch = stage == LiShuwenComboStage.SumiEFreeze
                    ? Mathf.Lerp(4f, 11f, combo.SumiEDriftProgress)
                    : (stage == LiShuwenComboStage.CrimsonPierce ? 4f : Mathf.Lerp(0f, 4f, combo.StageProgress));
                QueueLiShuwenGFrozenVictim(combo.VictimId, gs, recoilPitch);
            }
            else
            {
                if (gs.FrozenVictimId >= 0) RestoreLiShuwenGFrozenVictimRotation(gs.FrozenVictimId);
                gs.FrozenVictimId = -1;
                gs.FrozenVictimClip = null;
                gs.FrozenVictimTime = 0f;
            }

            // Suppress yellow invulnerability outline (and overhead HP bars for participants) on both duelists during the cinematic combo.
            if (combo.Protected)
            {
                HideCinematicChromeFor(unit.Id, hideBar: participant, hideOutline: true);
                HideCinematicChromeFor(combo.VictimId, hideBar: participant, hideOutline: true);
            }

            // Side-view cinematic camera & continuous darkened/crimson/Sumi-E screen pass strictly for Li Shuwen and the hit victim.
            if (combo.Protected && participant && !suppressScreenFx)
            {
                QueueLiShuwenSideCamera(e, gs, combo, drawnWorld);
                QueueLiShuwenGSumiEScreenFx(e, combo);
            }

            return true;
        }

        void SyncLiShuwenGComboClip(Entry e, Unit unit, LiShuwenCombo combo)
        {
            if (e.Animation == null) return;
            string clip;
            float fixedTime = -1f;
            float speed = 0f;
            WrapMode wrap = WrapMode.ClampForever;
            float p = combo.StageProgress;

            switch (combo.Stage)
            {
                case LiShuwenComboStage.Stance:
                    clip = "wuerda";
                    fixedTime = Mathf.Lerp(0.0f, LiShuwenGStanceWuerdaEnd, p);
                    break;
                case LiShuwenComboStage.Dash:
                    // Signature Bajiquan shoulder-barge (tsk, Tie Shan Kao) forward dash!
                    clip = "tsk";
                    fixedTime = Mathf.Lerp(LiShuwenGDashTskStart, 0.68f, Mathf.Clamp01(p * 1.10f));
                    break;
                case LiShuwenComboStage.Chamber:
                    // Piecewise sakuga speed-ramped sequence flowing straight into wuerda's tiger-strike coil & finisher:
                    //   0.00..0.22: shoulder-barge (tsk) slow-mo slide deceleration (0.62 -> 0.86s, ease-out!)
                    //   0.22..0.30: brief upright square-up beat before snapping knee up (attack_2 0.14 -> 0.28s)
                    //   0.30..0.40: snappy normal-speed knee-raise & overhead fist (attack_2 0.28 -> 0.45s, peak RF.y=0.81!)
                    //   0.40..0.62: TRUE ~0.25x dramatic slow-mo suspended high-knee hold before stomp (attack_2 0.45 -> 0.55s!)
                    //   0.62..0.69: whiplash explosive foot stomp slam (attack_2 0.55 -> 0.90s, exact contact at p=0.67!)
                    //   0.69..0.84: brisk torso coil windup (wuerda 7.42 -> 8.00s, F533..F550, peak RH back-coil z=-0.51!)
                    //   0.84..1.00: tense slow-mo anticipation hold on the hair-trigger edge of unleashing (wuerda 8.00 -> 8.11s, F550..F553!)
                    if (p < 0.22f)
                    {
                        float u = p / 0.22f;
                        float decel = 1f - (1f - u) * (1f - u) * (1f - u);
                        clip = "tsk";
                        fixedTime = Mathf.Lerp(0.62f, 0.86f, decel);
                    }
                    else if (p < 0.69f)
                    {
                        clip = "attack_2";
                        if (p < 0.30f)
                            fixedTime = Mathf.Lerp(0.14f, 0.28f, (p - 0.22f) / 0.08f);
                        else if (p < 0.40f)
                            fixedTime = Mathf.Lerp(0.28f, 0.45f, (p - 0.30f) / 0.10f);
                        else if (p < 0.62f)
                            fixedTime = Mathf.Lerp(0.45f, 0.55f, (p - 0.40f) / 0.22f);
                        else
                            fixedTime = Mathf.Lerp(0.55f, 0.90f, (p - 0.62f) / 0.07f);
                    }
                    else
                    {
                        clip = "wuerda";
                        fixedTime = p < 0.84f
                            ? Mathf.Lerp(7.42f, 8.00f, (p - 0.69f) / 0.15f)
                            : Mathf.Lerp(8.00f, 8.11f, (p - 0.84f) / 0.16f);
                    }
                    break;
                case LiShuwenComboStage.StrikeImpact:
                    // Native 30fps wuerda tiger-strike finisher held continuously through contact, slow-mo hold & detonation (zero clip swap!):
                    //   0.000..0.075: explosive whip snap into full extension (wuerda 8.11 -> 8.20s, F553..F556, RH.z=+0.87, y=1.25m!)
                    //   0.075..0.590: dramatic slow-mo contact hold & cloth settle (wuerda 8.20 -> 8.55s!)
                    //   0.590..1.000: continuous hold straight through Beat 3 detonation & blast dome (wuerda 8.55 -> 8.75s!)
                    clip = "wuerda";
                    if (p < LiShuwenGStrikeContactProgress)
                        fixedTime = Mathf.Lerp(8.11f, 8.20f, p / LiShuwenGStrikeContactProgress);
                    else if (p < 0.59f)
                        fixedTime = Mathf.Lerp(8.20f, LiShuwenGStrikeWuerdaMid, (p - LiShuwenGStrikeContactProgress) / (0.59f - LiShuwenGStrikeContactProgress));
                    else
                        fixedTime = Mathf.Lerp(LiShuwenGStrikeWuerdaMid, LiShuwenGStrikeWuerdaEnd, (p - 0.59f) / 0.41f);
                    break;
                case LiShuwenComboStage.CrimsonPierce:
                    clip = "wuerda";
                    fixedTime = Mathf.Lerp(LiShuwenGStrikeWuerdaEnd, LiShuwenGPierceWuerdaEnd, p);
                    break;
                case LiShuwenComboStage.SumiEFreeze:
                default:
                    clip = "wuerda";
                    fixedTime = LiShuwenGSumiEWuerdaHold;
                    break;
            }

            string resolved = ResolveClip(e.Animation, clip);
            if (resolved == null) return;

            if (e.Clip != resolved || !e.Animation.IsPlaying(resolved))
            {
                e.Clip = resolved;
                e.Animation.Play(resolved, PlayMode.StopAll);
            }
            var st = e.Animation[resolved];
            if (st != null)
            {
                st.wrapMode = wrap;
                st.speed = speed * unit.TimeScale;
                if (fixedTime >= 0f)
                {
                    st.time = st.length > 0f ? Mathf.Clamp(fixedTime, 0f, st.length) : fixedTime;
                    e.Bodygroups?.ApplyAt(st.clip, st.time);
                    e.Animation.Sample();
                }
            }
            e.ActionRemaining = 0f;
            e.PlayOutRate = -1f;
        }
    }
}
