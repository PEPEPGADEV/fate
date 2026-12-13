using Fbt.Core;
using Fbt.Net;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        // Limbus Company Middle Finger Big Brother Ricardo SFX (Assets/Art/Audio/Resources/Audio/Ricardo/Sfx/)
        const string RicSfxPunch1 = "Ricardo/Sfx/ricardo_1_1";
        const string RicSfxPunch2 = "Ricardo/Sfx/ricardo_1_2";
        const string RicSfxPunchFin = "Ricardo/Sfx/ricardo_1_3";
        const string RicSfxDrive1 = "Ricardo/Sfx/ricardo_2_1";
        const string RicSfxDrive2 = "Ricardo/Sfx/ricardo_2_2";
        const string RicSfxDriveFin = "Ricardo/Sfx/ricardo_2_3-1";
        const string RicSfxDashWhoosh = "Ricardo/Sfx/ricardo_2_3-2";
        const string RicSfxSnapWhoosh = "Ricardo/Sfx/ricardo_3_1-1";
        const string RicSfxGuardBrace = "Ricardo/Sfx/ricardo_3_1-2";
        const string RicSfxCounterHit = "Ricardo/Sfx/ricardo_3_2-2";
        const string RicSfxSlamLight = "Ricardo/Sfx/ricardo_4_1";
        const string RicSfxUppercut = "Ricardo/Sfx/ricardo_4_2";
        const string RicSfxCleaveFin = "Ricardo/Sfx/ricardo_4_3";
        const string RicSfxSlamHeavy = "Ricardo/Sfx/ricardo_5_1-2";
        const string RicSfxChargeUp = "Ricardo/Sfx/ricardo_6_1-1";
        const string RicSfxCraterShatter = "Ricardo/Sfx/ricardo_6_1-2";
        const string RicSfxAuraIgnite = "Ricardo/Sfx/ricardo_7_1-1";
        const string RicSfxSkyLaunch = "Ricardo/Sfx/ricardo_7_1-2";
        const string RicSfxSkyWind = "Ricardo/Sfx/ricardo_7_1-3";
        const string RicSfxEarthShatter = "Ricardo/Sfx/ricardo_7_1-4";
        const string RicSfxMeteorBoom = "Ricardo/Sfx/ricardo_7_1-5";
        const string RicSfxFistSurge = "Ricardo/Sfx/ricardo_add1";
        const string RicSfxDarkShockwave = "Ricardo/Sfx/verdon_3";
        const string RicSfxVendettaChime = "Ricardo/Sfx/ricardo_vendetta_chime";

        static readonly string[] RicSfxBasicHit = { RicSfxPunch1, RicSfxPunch2, RicSfxDrive1 };

        // Limbus Company Middle Finger Big Brother Ricardo Voice (Assets/Art/Audio/Resources/Audio/Ricardo/Voice/)
        const string RicVoScoffHa = "Ricardo/Voice/vo_scoff_ha";
        const string RicVoPainWindup = "Ricardo/Voice/vo_pain_windup";
        const string RicVoCarveIt = "Ricardo/Voice/vo_carve_it";
        const string RicVoLaughHaha = "Ricardo/Voice/vo_laugh_haha";
        const string RicVoGruntCheot = "Ricardo/Voice/vo_grunt_cheot";
        const string RicVoYellYaaSharp = "Ricardo/Voice/vo_yell_yaa_sharp";
        const string RicVoCouponsSetup = "Ricardo/Voice/vo_coupons_setup";
        const string RicVoCouponsExec = "Ricardo/Voice/vo_coupons_exec";
        const string RicVoGruntHeut1 = "Ricardo/Voice/vo_grunt_heut1";
        const string RicVoGruntHeut2 = "Ricardo/Voice/vo_grunt_heut2";
        const string RicVoYellChaShort = "Ricardo/Voice/vo_yell_cha_short";
        const string RicVoGruntHeot1 = "Ricardo/Voice/vo_grunt_heot1";
        const string RicVoGruntHeot2 = "Ricardo/Voice/vo_grunt_heot2";
        const string RicVoYellChaaaHeavy = "Ricardo/Voice/vo_yell_chaaa_heavy";
        const string RicVoSoundtrack = "Ricardo/Voice/vo_soundtrack_joke_over";
        const string RicVoJokeOverShort = "Ricardo/Voice/vo_joke_over_short";
        const string RicVoChargeStrain = "Ricardo/Voice/vo_charge_strain";
        const string RicVoUltRoar = "Ricardo/Voice/vo_ult_roar";
        const string RicVoYellYaaaBattle = "Ricardo/Voice/vo_yell_yaaa_battle";
        const string RicVoYellEuaaaPower = "Ricardo/Voice/vo_yell_euaaa_power";

        static readonly string[] RicVoBasicPool = { RicVoGruntHeut1, RicVoGruntHeut2, RicVoGruntHeot1 };
        static readonly string[] RicVoDashTauntPool = { RicVoScoffHa, RicVoLaughHaha };
        static readonly string[] RicQPunchVoices = { RicVoGruntHeut1, RicVoGruntHeut2, RicVoGruntHeot1, RicVoGruntHeot2 };
        static readonly string[] RicQPunchSfx = { RicSfxPunch1, RicSfxPunch2, RicSfxDrive1, RicSfxDrive2 };
        static readonly string[] RicWHitSfx = { RicSfxDrive1, RicSfxDrive2, RicSfxDriveFin };
        static readonly string[] RicWHitVoices = { RicVoGruntHeot1, RicVoGruntHeot2, RicVoYellChaaaHeavy };

        const string RicSoundtrackMusic = "Ricardo/Hero_Ricardo_Music1";
        const float RicMusicFadeOutSeconds = 0.45f;
        const float RicMusicDuckDownSeconds = 0.25f;
        const float RicMusicDuckUpSeconds = 0.35f;
        const float RicMusicGain = 1.25f;
        const float RicSfxGain = 0.68f;
        const float RicVoiceGain = 0.78f;

        static float RicardoMusicVolume(float gain = 1f) =>
            Mathf.Clamp01(GameSettings.Current.MusicVolume * RicMusicGain * gain);

        sealed partial class RicardoLoadoutView
        {
            public RicardoAudioState Audio;
            public float PrevAttackCooldown;
            public long SeenAttackLandTick = -1;

            public bool IsComboMusicActive =>
                Audio != null && (Audio.SoundtrackMusicActive || Audio.SoundtrackMusicFadeRemaining > 0f);
        }

        sealed class RicardoAudioState
        {
            public GameObject Sfx3DHost;
            public AudioLowPassFilter Charge3DLowPass;
            public AudioSource Voice3D, Charge3D, ComboVoice2D, ComboSfx2D;
            public int VoicePriority;
            public string LastVoiceClip;
            public float VoiceVolumeScale = 1f;
            public float ChargeVolumeScale = 1f;
            public int LastBasicHitIdx = -1;
            public int CouponsSkyBoltCount;
            public bool PrevAlive = true;
            public bool SoundtrackMusicActive;
            public bool SoundtrackDuckedPaused;
            public float SoundtrackDuckGain = 1f;
            public int SoundtrackMusicRound = -1;
            public float SoundtrackMusicFadeRemaining;
        }

        static void PrewarmRicardoAudio()
        {
            LoadClip(RicSoundtrackMusic, defaultIkkiFolder: false);
            LoadClip(RicSfxAuraIgnite, defaultIkkiFolder: false);
            LoadClip(RicSfxChargeUp, defaultIkkiFolder: false);
            LoadClip(RicSfxCraterShatter, defaultIkkiFolder: false);
            LoadClip(RicSfxEarthShatter, defaultIkkiFolder: false);
            LoadClip(RicSfxMeteorBoom, defaultIkkiFolder: false);
            LoadClip(RicVoSoundtrack, defaultIkkiFolder: false);
        }

        static RicardoAudioState EnsureRicardoAudio(RicardoLoadoutView rv) => rv.Audio ??= new RicardoAudioState();

        // Voice3D reuses the pre-created child "Audio" voice source so AudioLowPassFilter applies without Unity 6 warnings.
        static AudioSource EnsureRicardoVoice3D(Entry e, RicardoAudioState st) =>
            st.Voice3D != null ? st.Voice3D : (e?.VoiceAudio != null ? st.Voice3D = ConfigureAudioSource(e.VoiceAudio, spatial: true) : null);

        // Pre-creates cancellable 3D charge/wind source + AudioLowPassFilter on an inactive child GO to avoid Unity 6 filter warnings.
        static AudioSource EnsureRicardoCharge3D(Entry e, RicardoAudioState st)
        {
            if (st.Charge3D != null) return st.Charge3D;
            if (e?.Transform == null) return null;
            var go = new GameObject("RicardoAudio");
            go.SetActive(false);
            go.transform.SetParent(e.Transform, false);
            var charge = AddAudioSource(go, spatial: true, minDist: 14f, maxDist: 105f);
            var lp = go.AddComponent<AudioLowPassFilter>();
            lp.cutoffFrequency = 22000f;
            lp.lowpassResonanceQ = 1.15f;
            lp.enabled = false;
            go.SetActive(true);
            st.Sfx3DHost = go;
            st.Charge3DLowPass = lp;
            return st.Charge3D = charge;
        }

        static AudioSource EnsureRicardoComboVoice2D(Entry e, RicardoAudioState st) =>
            st.ComboVoice2D != null ? st.ComboVoice2D : (e?.Transform != null ? st.ComboVoice2D = AddAudioSource(e.Transform.gameObject, spatial: false) : null);

        static AudioSource EnsureRicardoComboSfx2D(Entry e, RicardoAudioState st) =>
            st.ComboSfx2D != null ? st.ComboSfx2D : (e?.Transform != null ? st.ComboSfx2D = AddAudioSource(e.Transform.gameObject, spatial: false) : null);

        static void StopRicardoVoice(RicardoAudioState st)
        {
            if (st == null) return;
            if (st.Voice3D != null) st.Voice3D.Stop();
            if (st.ComboVoice2D != null) st.ComboVoice2D.Stop();
            st.VoicePriority = 0;
        }

        static void StopRicardoCharge(RicardoAudioState st)
        {
            if (st?.Charge3D != null && st.Charge3D.isPlaying) st.Charge3D.Stop();
        }

        static void StopRicardoSoundtrackMusic(Entry e, RicardoAudioState st)
        {
            if (e?.ComboMusic != null)
            {
                e.ComboMusic.Stop();
                e.ComboMusic.loop = false;
            }
            if (st != null)
            {
                st.SoundtrackMusicActive = false;
                st.SoundtrackDuckedPaused = false;
                st.SoundtrackDuckGain = 1f;
                st.SoundtrackMusicRound = -1;
                st.SoundtrackMusicFadeRemaining = 0f;
            }
        }

        static void PauseRicardoAudio(Entry e, RicardoLoadoutView rv, bool paused)
        {
            var st = rv?.Audio;
            if (st == null) return;
            PauseSource(st.Charge3D, paused);
            PauseSource(st.ComboVoice2D, paused);
            PauseSource(st.ComboSfx2D, paused);
            if (!paused && st.SoundtrackDuckedPaused && e?.ComboMusic != null && e.ComboMusic.isPlaying)
                e.ComboMusic.Pause();
        }

        static void MarkRicardoAudioSeen(RicardoLoadoutView rv, Unit unit, Entry e, bool resetActive)
        {
            if (rv == null) return;
            var st = EnsureRicardoAudio(rv);
            st.PrevAlive = unit == null || unit.IsAlive;
            if (unit == null || !unit.IsAlive)
            {
                StopRicardoVoice(st);
                StopRicardoCharge(st);
            }
            if (resetActive || unit == null)
            {
                rv.PrevAttackCooldown = 0f;
                rv.SeenAttackLandTick = -1;
                st.CouponsSkyBoltCount = 0;
                StopRicardoVoice(st);
                StopRicardoCharge(st);
                StopRicardoSoundtrackMusic(e, st);
            }
        }

        static void CleanupRicardoAudio(Entry e, RicardoLoadoutView rv)
        {
            if (rv?.Audio == null) return;
            StopRicardoCharge(rv.Audio);
            StopRicardoSoundtrackMusic(e, rv.Audio);
            // Reuse Entry.VoiceAudio without destroying it (owned by Entry child "Audio").
            if (rv.Audio.Voice3D != null) { rv.Audio.Voice3D.Stop(); rv.Audio.Voice3D = null; }
            if (rv.Audio.Sfx3DHost != null) { Destroy(rv.Audio.Sfx3DHost); rv.Audio.Sfx3DHost = null; }
            rv.Audio.Charge3DLowPass = null;
            rv.Audio.Charge3D = null;
            if (rv.Audio.ComboVoice2D != null) { rv.Audio.ComboVoice2D.Stop(); Destroy(rv.Audio.ComboVoice2D); rv.Audio.ComboVoice2D = null; }
            if (rv.Audio.ComboSfx2D != null) { rv.Audio.ComboSfx2D.Stop(); Destroy(rv.Audio.ComboSfx2D); rv.Audio.ComboSfx2D = null; }
            rv.Audio = null;
        }

        static string PickRicardoRandom(string[] pool, ref int lastIdx)
        {
            int count = pool.Length, idx = Random.Range(0, count);
            if (count > 1 && idx == lastIdx) idx = (idx + 1 + Random.Range(0, count - 1)) % count;
            lastIdx = idx;
            return pool[idx];
        }

        static string PickRicardoVoice(RicardoAudioState st, string[] pool)
        {
            if (pool == null || pool.Length == 0) return null;
            if (pool.Length == 1) return pool[0];
            int idx = Random.Range(0, pool.Length);
            if (pool[idx] == st.LastVoiceClip) idx = (idx + 1 + Random.Range(0, pool.Length - 1)) % pool.Length;
            return pool[idx];
        }

        bool IsRicardoLocalParticipant(Unit caster, int victimId)
        {
            if (caster == null) return false;
            var viewer = boundClient != null && boundClient.OwnUnitId >= 0
                ? boundClient.World?.GetUnit(boundClient.OwnUnitId)
                : null;
            if (viewer == null) return false;
            return viewer.Id == caster.Id || (victimId >= 0 && viewer.Id == victimId);
        }

        bool PlayRicardoVoice(Entry e, RicardoLoadoutView rv, Unit unit, string clipPath, int priority,
            bool onlyIfSilent = false, bool use2D = false, float volumeScale = 1f)
        {
            if (string.IsNullOrEmpty(clipPath) || e == null || rv == null) return false;
            var st = EnsureRicardoAudio(rv);
            var src = use2D ? EnsureRicardoComboVoice2D(e, st) : EnsureRicardoVoice3D(e, st);
            if (src == null || !src.isActiveAndEnabled) return false;

            bool playing = (st.Voice3D != null && st.Voice3D.isPlaying) || (st.ComboVoice2D != null && st.ComboVoice2D.isPlaying);
            if (playing)
            {
                if (onlyIfSilent || priority < st.VoicePriority) return false;
            }
            else
            {
                st.VoicePriority = 0;
            }

            var clip = LoadClip(clipPath, defaultIkkiFolder: false);
            if (clip == null) return false;
            if (st.Voice3D != null && st.Voice3D.isPlaying) st.Voice3D.Stop();
            if (st.ComboVoice2D != null && st.ComboVoice2D.isPlaying) st.ComboVoice2D.Stop();

            src.clip = clip;
            st.VoiceVolumeScale = volumeScale;
            src.volume = GameSettings.Current.SfxVolume * RicVoiceGain * volumeScale;
            src.pitch = use2D ? 1f : ViewClock.EffectiveAudioPitch(unit?.TimeScale ?? 1f);
            src.Play();
            if (wasWorldPaused) src.Pause();
            st.VoicePriority = priority;
            st.LastVoiceClip = clipPath;
            return true;
        }

        void PlayRicardoVoicePool(Entry e, RicardoLoadoutView rv, Unit unit, string[] pool, int priority,
            bool onlyIfSilent = false, float chance = 1f, float volumeScale = 1f)
        {
            if (rv == null || (chance < 1f && Random.value > chance)) return;
            string clip = PickRicardoVoice(EnsureRicardoAudio(rv), pool);
            if (clip != null) PlayRicardoVoice(e, rv, unit, clip, priority, onlyIfSilent, use2D: false, volumeScale: volumeScale);
        }

        void PlayRicardoSfx(Entry e, string clipPath, float volumeScale = 1f) =>
            PlaySound(e, clipPath, RicSfxGain * volumeScale);

        void PlayRicardoPositionalSfx(string clipPath, Vector3 position, Unit unit, float volumeScale = 1f,
            float minDist = 12f, float maxDist = 95f) =>
            PlayPositionalSound(clipPath, position, unit?.TimeScale ?? 1f, unit?.Id ?? -1, RicSfxGain * volumeScale, minDist, maxDist);

        void PlayRicardoCharge(Entry e, RicardoLoadoutView rv, Unit unit, string clipPath, float volumeScale = 1f)
        {
            if (string.IsNullOrEmpty(clipPath) || e == null || rv == null) return;
            var st = EnsureRicardoAudio(rv);
            var src = EnsureRicardoCharge3D(e, st);
            if (src == null || !src.isActiveAndEnabled) return;
            var clip = LoadClip(clipPath, defaultIkkiFolder: false);
            if (clip == null) return;
            src.Stop();
            src.clip = clip;
            st.ChargeVolumeScale = volumeScale;
            src.volume = GameSettings.Current.SfxVolume * RicSfxGain * volumeScale;
            ViewClock.ApplyBulletTimeAudio(src, null, st.Charge3DLowPass, unit?.TimeScale ?? 1f);
            src.Play();
            if (wasWorldPaused) src.Pause();
        }

        void PlayRicardoComboSfx2D(Entry e, RicardoLoadoutView rv, string clipPath, float volumeScale = 1f)
        {
            if (string.IsNullOrEmpty(clipPath) || e == null || rv == null) return;
            var src = EnsureRicardoComboSfx2D(e, EnsureRicardoAudio(rv));
            if (src == null || !src.isActiveAndEnabled) return;
            var clip = LoadClip(clipPath, defaultIkkiFolder: false);
            if (clip == null) return;
            src.volume = GameSettings.Current.SfxVolume * RicSfxGain;
            src.PlayOneShot(clip, volumeScale);
            if (wasWorldPaused) src.Pause();
        }

        void PlayRicardoCouponsSfx(Entry e, RicardoLoadoutView rv, Unit unit, string clipPath, Vector3 pos,
            float volumeScale, bool isParticipant, float minDist = 14f, float maxDist = 110f)
        {
            if (isParticipant) PlayRicardoComboSfx2D(e, rv, clipPath, volumeScale);
            else PlayRicardoPositionalSfx(clipPath, pos, unit, volumeScale, minDist, maxDist);
        }

        void OnRicardoAudioSimEvent(Entry e, RicardoLoadoutView rv, Unit unit, in SimEvent ev, bool hidden)
        {
            if (e == null || rv == null || unit == null) return;
            var st = EnsureRicardoAudio(rv);
            switch (ev.Kind)
            {
                case SimEventKind.CastCancel:
                    if (ev.AbilityIndex < 0 || (ev.AbilityIndex < unit.Abilities.Count && unit.Abilities[ev.AbilityIndex] is RicardoT))
                    {
                        StopRicardoCharge(st);
                        if (st.LastVoiceClip == RicVoChargeStrain) StopRicardoVoice(st);
                    }
                    break;
                case SimEventKind.DefenseBlocked:
                    if (!hidden) PlayRicardoSfx(e, RicSfxGuardBrace, 0.82f);
                    break;
                case SimEventKind.DefenseParried:
                    if (!hidden)
                    {
                        PlayRicardoSfx(e, RicSfxCounterHit, 0.78f);
                        PlayRicardoVoice(e, rv, unit, RicVoGruntCheot, priority: 1, onlyIfSilent: true);
                    }
                    break;
                case SimEventKind.RelicAcquired:
                    if (!hidden && (ItemId)ev.AbilityIndex == ItemId.RicardoRelic)
                    {
                        PlayRicardoSfx(e, RicSfxSlamHeavy, 0.72f);
                        PlayRicardoSfx(e, RicSfxVendettaChime, 0.95f);
                        PlayRicardoVoice(e, rv, unit, RicVoJokeOverShort, priority: 3);
                    }
                    break;
            }
        }

        void StepRicardoAudio(Entry e, Simulation drawnWorld, Unit unit, RicardoLoadoutView rv,
            bool basicAttackLanded, bool hidden, bool localMusic)
        {
            if (e == null || unit == null || rv == null) return;
            var st = EnsureRicardoAudio(rv);

            float sfxVol = GameSettings.Current.SfxVolume;
            if (st.Voice3D != null)
            {
                st.Voice3D.volume = sfxVol * RicVoiceGain * st.VoiceVolumeScale;
                st.Voice3D.pitch = ViewClock.EffectiveAudioPitch(unit.TimeScale);
            }
            if (st.Charge3D != null)
            {
                st.Charge3D.volume = sfxVol * RicSfxGain * st.ChargeVolumeScale;
                ViewClock.ApplyBulletTimeAudio(st.Charge3D, null, st.Charge3DLowPass, unit.TimeScale);
            }
            if (st.ComboVoice2D != null) st.ComboVoice2D.volume = sfxVol * RicVoiceGain * st.VoiceVolumeScale;
            if (st.ComboSfx2D != null) st.ComboSfx2D.volume = sfxVol * RicSfxGain;

            StepRicardoSoundtrackMusic(e, drawnWorld, unit, st, hidden, localMusic);

            // Death cue: cut active combat charge/shouts cleanly and play iconic closing scoff/line.
            if (st.PrevAlive && !unit.IsAlive)
            {
                st.PrevAlive = false;
                StopRicardoCharge(st);
                StopRicardoVoice(st);
                if (!hidden)
                {
                    PlayRicardoSfx(e, RicSfxGuardBrace, 0.52f);
                    PlayRicardoVoice(e, rv, unit, RicVoJokeOverShort, priority: 5);
                }
                return;
            }
            if (!st.PrevAlive && unit.IsAlive)
                st.PrevAlive = true;

            if (!unit.IsAlive)
            {
                StopRicardoCharge(st);
                return;
            }

            // Safety net: ensure cancellable charge/sky-wind SFX stops whenever Ricardo leaves T cast, R carry, or G charge/leap.
            if (st.Charge3D != null && st.Charge3D.isPlaying)
            {
                bool tWindup = unit.Casting is RicardoT;
                bool rCarry = RicardoR.Of(unit)?.Stage == RicardoRStage.SkyCarry;
                var rcStage = RicardoCombo.Of(unit)?.Stage ?? RicardoComboStage.None;
                bool gChargeOrLeap = rcStage == RicardoComboStage.Charging || rcStage == RicardoComboStage.SkyLeap;
                if (!tWindup && !rCarry && !gChargeOrLeap)
                    StopRicardoCharge(st);
            }

            // Basic attack hit completion (never fires on Order.Stop / cancelled swings).
            if (basicAttackLanded && !hidden)
            {
                PlayRicardoSfx(e, PickRicardoRandom(RicSfxBasicHit, ref st.LastBasicHitIdx), 0.58f);
                PlayRicardoVoicePool(e, rv, unit, RicVoBasicPool, priority: 0, onlyIfSilent: true, chance: 0.38f, volumeScale: 0.90f);
            }
        }

        void StepRicardoSoundtrackMusic(Entry e, Simulation drawnWorld, Unit unit, RicardoAudioState st,
            bool hidden, bool localMusic)
        {
            bool previewPodium = net != null && net.CanPreview && net.PreviewPodium;
            bool leftMatch = net != null && net.CurrentLobbyPhase != LobbyPhase.InMatch;
            if (!GameSettings.Current.MusicEnabled || previewPodium || leftMatch)
            {
                if (st.SoundtrackMusicActive || st.SoundtrackMusicFadeRemaining > 0f)
                    StopRicardoSoundtrackMusic(e, st);
                return;
            }

            bool roundsOn = drawnWorld != null && drawnWorld.Rounds.Enabled;
            int curRound = roundsOn ? drawnWorld.Rounds.RoundNumber : -1;
            bool matchEnded = roundsOn && drawnWorld.Rounds.MatchEnded;
            bool fullStacks = unit.IsAlive && RicardoD.Of(unit)?.IsFullStacks == true;
            bool otherCombo = IsOtherComboMusicActive;
            bool roundChanged = roundsOn && st.SoundtrackMusicRound >= 0 && curRound != st.SoundtrackMusicRound;
            var activeCombo = RicardoCombo.Of(unit);
            bool comboPart = activeCombo != null && activeCombo.Active && IsRicardoLocalParticipant(unit, activeCombo.VictimId);

            if (e.ComboMusic != null && (e.ComboMusic.spatialBlend > 0.5f) != localMusic)
                ConfigureAudioSource(e.ComboMusic, localMusic);

            if (fullStacks && (!hidden || comboPart) && !matchEnded && !st.SoundtrackMusicActive && !otherCombo)
            {
                if (st.SoundtrackMusicFadeRemaining > 0f && !roundChanged
                    && e.ComboMusic != null && e.ComboMusic.clip != null && (e.ComboMusic.isPlaying || wasWorldPaused))
                {
                    st.SoundtrackDuckGain = Mathf.Clamp01(st.SoundtrackMusicFadeRemaining / RicMusicFadeOutSeconds);
                    st.SoundtrackDuckedPaused = false;
                    st.SoundtrackMusicActive = true;
                    st.SoundtrackMusicFadeRemaining = 0f;
                    return;
                }

                if (e.ComboMusic == null && e.Transform != null)
                    e.ComboMusic = AddAudioSource(e.Transform.gameObject, spatial: localMusic);
                var ostClip = LoadClip(RicSoundtrackMusic, defaultIkkiFolder: false);
                if (e.ComboMusic != null && ostClip != null)
                {
                    e.ComboMusic.Stop();
                    e.ComboMusic.clip = ostClip;
                    e.ComboMusic.loop = true;
                    e.ComboMusic.time = 0f;
                    st.SoundtrackDuckGain = 1f;
                    st.SoundtrackDuckedPaused = false;
                    e.ComboMusic.volume = RicardoMusicVolume();
                    e.ComboMusic.Play();
                    if (wasWorldPaused) e.ComboMusic.Pause();
                    st.SoundtrackMusicActive = true;
                    st.SoundtrackMusicRound = curRound;
                    st.SoundtrackMusicFadeRemaining = 0f;
                }
                return;
            }

            if (st.SoundtrackMusicActive)
            {
                if (!fullStacks || (hidden && !comboPart) || roundChanged || matchEnded)
                {
                    st.SoundtrackMusicActive = false;
                    if (e.ComboMusic != null && e.ComboMusic.clip != null && !st.SoundtrackDuckedPaused
                        && st.SoundtrackDuckGain > 0.01f && (e.ComboMusic.isPlaying || wasWorldPaused) && RicMusicFadeOutSeconds > 0f)
                    {
                        st.SoundtrackMusicFadeRemaining = RicMusicFadeOutSeconds * st.SoundtrackDuckGain;
                        st.SoundtrackDuckGain = 1f;
                    }
                    else
                    {
                        StopRicardoSoundtrackMusic(e, st);
                    }
                    return;
                }

                if (e.ComboMusic == null)
                {
                    StopRicardoSoundtrackMusic(e, st);
                    return;
                }

                if (otherCombo)
                {
                    if (!wasWorldPaused)
                    {
                        st.SoundtrackDuckGain = Mathf.MoveTowards(st.SoundtrackDuckGain, 0f, frameDt / RicMusicDuckDownSeconds);
                        e.ComboMusic.volume = RicardoMusicVolume(st.SoundtrackDuckGain);
                        if (st.SoundtrackDuckGain <= 0.001f && !st.SoundtrackDuckedPaused)
                        {
                            e.ComboMusic.Pause();
                            st.SoundtrackDuckedPaused = true;
                        }
                    }
                    else
                    {
                        e.ComboMusic.volume = RicardoMusicVolume(st.SoundtrackDuckGain);
                    }
                    return;
                }

                if (st.SoundtrackDuckedPaused && !wasWorldPaused)
                {
                    e.ComboMusic.UnPause();
                    st.SoundtrackDuckedPaused = false;
                }
                if (!wasWorldPaused && !e.ComboMusic.isPlaying)
                {
                    e.ComboMusic.loop = true;
                    e.ComboMusic.Play();
                }
                if (!wasWorldPaused && st.SoundtrackDuckGain < 1f)
                    st.SoundtrackDuckGain = Mathf.MoveTowards(st.SoundtrackDuckGain, 1f, frameDt / RicMusicDuckUpSeconds);
                e.ComboMusic.volume = RicardoMusicVolume(st.SoundtrackDuckGain);
                return;
            }

            if (st.SoundtrackMusicFadeRemaining > 0f)
            {
                if (e.ComboMusic == null || (!wasWorldPaused && !e.ComboMusic.isPlaying))
                {
                    StopRicardoSoundtrackMusic(e, st);
                    return;
                }
                if (wasWorldPaused) return;
                float fadeStep = otherCombo ? frameDt * 2f : frameDt;
                st.SoundtrackMusicFadeRemaining = Mathf.Max(0f, st.SoundtrackMusicFadeRemaining - fadeStep);
                if (st.SoundtrackMusicFadeRemaining <= 0f)
                    StopRicardoSoundtrackMusic(e, st);
                else
                    e.ComboMusic.volume = RicardoMusicVolume(Mathf.Clamp01(st.SoundtrackMusicFadeRemaining / RicMusicFadeOutSeconds));
            }
        }

        // --- Per-ability audio choreography called from UnitViews.RicardoVfx.cs ---

        void PlayRicardoDAudio(Entry e, RicardoLoadoutView rv, Unit unit, int cueId, Vector3 at, bool own, bool hidden, bool posVisible)
        {
            if (cueId == RicardoD.CueFullStacks || cueId == RicardoD.CueTattooOverload)
            {
                if (hidden) return;
                bool overload = cueId == RicardoD.CueTattooOverload;
                // Combo first cast already plays its own aura ignite + battle yell on the same tick.
                if (!overload && RicardoCombo.Of(unit)?.Active == true) return;
                float igniteVol = overload ? 0.96f : (own ? 0.90f : 0.92f);
                if (own) PlayRicardoComboSfx2D(e, rv, RicSfxAuraIgnite, igniteVol);
                else PlayRicardoSfx(e, RicSfxAuraIgnite, igniteVol);
                PlayRicardoSfx(e, RicSfxSlamHeavy, overload ? 0.85f : 0.78f);
                PlayRicardoVoice(e, rv, unit, overload ? RicVoUltRoar : RicVoSoundtrack, priority: 4, use2D: own);
            }
            else if (cueId == RicardoD.CueStacksLost)
            {
                if (!hidden) PlayRicardoSfx(e, RicSfxDarkShockwave, 0.52f);
            }
            else if (cueId == RicardoD.CueTattooCrash)
            {
                if (hidden) return;
                PlayRicardoSfx(e, RicSfxDarkShockwave, 0.78f);
                PlayRicardoVoice(e, rv, unit, RicVoPainWindup, priority: 3);
            }
            else if (RicardoD.TryDecodeMarkAppliedCue(cueId, out _))
            {
                if (posVisible) PlayRicardoPositionalSfx(RicSfxVendettaChime, at, unit, 0.55f);
            }
            else if (RicardoD.TryDecodeMarkConsumedCue(cueId, out _))
            {
                if (!posVisible) return;
                PlayRicardoPositionalSfx(RicSfxVendettaChime, at, unit, 0.90f);
                PlayRicardoPositionalSfx(RicSfxFistSurge, at, unit, 0.58f);
            }
            else if (RicardoD.TryDecodeWallSlamCue(cueId, out _))
            {
                if (!posVisible) return;
                PlayRicardoPositionalSfx(RicSfxUppercut, at, unit, 0.92f, minDist: 16f, maxDist: 110f);
                PlayRicardoPositionalSfx(RicSfxSlamHeavy, at, unit, 0.62f, minDist: 16f, maxDist: 110f);
            }
            else if (RicardoD.TryDecodeFamilyInterceptCue(cueId, out _))
            {
                if (posVisible)
                {
                    PlayRicardoPositionalSfx(RicSfxDashWhoosh, at, unit, 0.88f);
                    PlayRicardoPositionalSfx(RicSfxGuardBrace, at, unit, 0.78f);
                }
                if (!hidden) PlayRicardoVoice(e, rv, unit, RicVoYellYaaaBattle, priority: 4, use2D: own);
            }
            else if (RicardoD.TryDecodeStrictRuleActivatedCue(cueId, out _))
            {
                if (own) PlayRicardoComboSfx2D(e, rv, RicSfxVendettaChime, 0.90f);
                else if (posVisible) PlayRicardoPositionalSfx(RicSfxVendettaChime, at, unit, 0.88f);
                if (!hidden) PlayRicardoVoice(e, rv, unit, RicVoCarveIt, priority: 3, use2D: own);
            }
            else if (RicardoD.TryDecodeStrictRuleViolatedCue(cueId, out _))
            {
                if (posVisible) PlayRicardoPositionalSfx(RicSfxSlamHeavy, at, unit, 0.92f, minDist: 16f, maxDist: 115f);
                if (!hidden) PlayRicardoVoice(e, rv, unit, RicVoJokeOverShort, priority: 4, use2D: own);
            }
            else if (RicardoD.TryDecodeStrictRuleBlinkCue(cueId, out _))
            {
                if (posVisible) PlayRicardoPositionalSfx(RicSfxDashWhoosh, at, unit, 0.92f);
                if (!hidden)
                {
                    PlayRicardoSfx(e, RicSfxSnapWhoosh, 0.80f);
                    PlayRicardoVoice(e, rv, unit, RicVoLaughHaha, priority: 3, use2D: own);
                }
            }
            else if (RicardoD.TryDecodeVengeanceProcCue(cueId, out _) && posVisible)
            {
                PlayRicardoPositionalSfx(RicSfxVendettaChime, at, unit, 0.86f);
            }
        }

        void PlayRicardoDFamilyAudio(Entry e, RicardoLoadoutView rv, Unit unit, Vector3 at, bool own, bool hidden, bool posVisible)
        {
            if (posVisible) PlayRicardoPositionalSfx(RicSfxGuardBrace, at, unit, 0.84f);
            if (!hidden) PlayRicardoVoice(e, rv, unit, RicVoCarveIt, priority: 3, onlyIfSilent: false, use2D: own);
        }

        void PlayRicardoQAudio(Entry e, RicardoLoadoutView rv, Unit unit, int cueId, bool isKick, Vector3 at, bool hidden, bool posVisible)
        {
            if (cueId > RicardoQ.CuePunchBase && cueId < RicardoQ.CueKick)
            {
                if (hidden) return;
                int step = cueId - RicardoQ.CuePunchBase;
                PlayRicardoSfx(e, RicSfxSnapWhoosh, 0.72f);
                PlayRicardoVoice(e, rv, unit, RicQPunchVoices[(step - 1) & 3], priority: 1);
            }
            else if (cueId == RicardoQ.CueKick)
            {
                if (hidden) return;
                PlayRicardoSfx(e, RicSfxPunchFin, 0.92f);
                PlayRicardoSfx(e, RicSfxSlamLight, 0.60f);
                PlayRicardoVoice(e, rv, unit, RicVoYellChaShort, priority: 2);
            }
            else if (RicardoQ.TryDecodeHitCue(cueId, out int stepIdx, out _) && posVisible)
            {
                if (isKick)
                {
                    PlayRicardoPositionalSfx(RicSfxPunchFin, at, unit, 0.92f);
                    PlayRicardoPositionalSfx(RicSfxDriveFin, at, unit, 0.65f);
                }
                else
                {
                    PlayRicardoPositionalSfx(RicQPunchSfx[(stepIdx - 1) & 3], at, unit, 0.88f);
                }
            }
        }

        void PlayRicardoWAudio(Entry e, RicardoLoadoutView rv, Unit unit, int cueId, Vector3 at, bool hidden, bool posVisible)
        {
            if (cueId == RicardoW.CueDashStart)
            {
                if (hidden) return;
                PlayRicardoSfx(e, RicSfxDashWhoosh, 0.88f);
                PlayRicardoVoicePool(e, rv, unit, RicVoDashTauntPool, priority: 1, onlyIfSilent: true, chance: 0.55f);
            }
            else if (cueId == RicardoW.CueGrab)
            {
                if (hidden) return;
                PlayRicardoSfx(e, RicSfxUppercut, 0.72f);
                PlayRicardoSfx(e, RicSfxSnapWhoosh, 0.74f);
            }
            else if (cueId == RicardoW.CueEmpoweredFinisher)
            {
                if (posVisible) PlayRicardoPositionalSfx(RicSfxSlamHeavy, at, unit, 0.76f);
            }
            else if (RicardoW.TryDecodeHitCue(cueId, out int hitIdx, out _) && posVisible)
            {
                int idx = Mathf.Clamp(hitIdx, 0, 2);
                PlayRicardoPositionalSfx(RicWHitSfx[idx], at, unit, idx == 2 ? 0.94f : 0.86f + 0.03f * idx);
                if (!hidden) PlayRicardoVoice(e, rv, unit, RicWHitVoices[idx], priority: idx == 2 ? 2 : 1);
            }
        }

        void PlayRicardoEAudio(Entry e, RicardoLoadoutView rv, Unit unit, int cueId, Vector3 at, bool hidden, bool posVisible)
        {
            if (cueId == RicardoE.CuePointDash)
            {
                if (hidden) return;
                PlayRicardoSfx(e, RicSfxDashWhoosh, 0.88f);
                PlayRicardoVoice(e, rv, unit, RicVoScoffHa, priority: 1, onlyIfSilent: true);
            }
            else if (cueId == RicardoE.CueBehindDash)
            {
                if (posVisible) PlayRicardoPositionalSfx(RicSfxDashWhoosh, at, unit, 0.88f);
                if (!hidden) PlayRicardoSfx(e, RicSfxSnapWhoosh, 0.72f);
            }
            else if (cueId == RicardoE.CueStrike2Start)
            {
                if (hidden) return;
                PlayRicardoSfx(e, RicSfxSnapWhoosh, 0.70f);
                PlayRicardoVoice(e, rv, unit, RicVoYellYaaaBattle, priority: 2);
            }
            else if (RicardoE.TryDecodeHitCue(cueId, out int hitNum, out _))
            {
                if (posVisible) PlayRicardoPositionalSfx(hitNum == 1 ? RicSfxUppercut : RicSfxCleaveFin, at, unit, hitNum == 1 ? 0.90f : 0.96f);
                if (hitNum == 1 && !hidden) PlayRicardoVoice(e, rv, unit, RicVoLaughHaha, priority: 2);
            }
        }

        void PlayRicardoFAudio(Entry e, RicardoLoadoutView rv, Unit unit, int cueId, Vector3 at, bool hidden, bool posVisible)
        {
            if (cueId == RicardoF.CueGuardStart)
            {
                if (hidden) return;
                PlayRicardoSfx(e, RicSfxGuardBrace, 0.88f);
                PlayRicardoVoice(e, rv, unit, RicVoScoffHa, priority: 1, onlyIfSilent: true);
            }
            else if (cueId == RicardoF.CueCounterTrigger)
            {
                if (hidden) return;
                PlayRicardoSfx(e, RicSfxDarkShockwave, 0.72f);
                PlayRicardoSfx(e, RicSfxDashWhoosh, 0.84f);
                PlayRicardoVoice(e, rv, unit, RicVoGruntCheot, priority: 3);
            }
            else if (cueId == RicardoF.CueCounterE || cueId == RicardoF.CueCounterT)
            {
                if (hidden) return;
                PlayRicardoSfx(e, RicSfxSlamHeavy, 0.88f);
                PlayRicardoVoice(e, rv, unit, cueId == RicardoF.CueCounterT ? RicVoUltRoar : RicVoYellYaaaBattle, priority: 4);
            }
            else if (cueId == RicardoF.CueMarkReset)
            {
                if (!hidden) PlayRicardoSfx(e, RicSfxVendettaChime, 0.90f);
            }
            else if (RicardoF.TryDecodeCounterHitCue(cueId, out _))
            {
                if (posVisible) PlayRicardoPositionalSfx(RicSfxCounterHit, at, unit, 0.94f);
                if (!hidden) PlayRicardoVoice(e, rv, unit, RicVoYellYaaSharp, priority: 3);
            }
        }

        void PlayRicardoRAudio(Entry e, RicardoLoadoutView rv, Unit unit, RicardoR r,
            int cueId, Vector3 at, Vector3 origin, bool hidden, bool posVisible)
        {
            var st = EnsureRicardoAudio(rv);
            bool part = IsRicardoLocalParticipant(unit, r != null ? r.VictimId : -1);
            switch (cueId)
            {
                case RicardoR.CueDashStart:
                    st.CouponsSkyBoltCount = 0;
                    if (!hidden || part)
                    {
                        PlayRicardoCouponsSfx(e, rv, unit, RicSfxDashWhoosh, origin, 0.86f, part);
                        PlayRicardoCouponsSfx(e, rv, unit, RicSfxAuraIgnite, origin, 0.72f, part);
                        PlayRicardoVoice(e, rv, unit, RicVoYellEuaaaPower, priority: 3, use2D: part);
                    }
                    break;
                case RicardoR.CueGrab:
                    st.CouponsSkyBoltCount = 0;
                    if (posVisible || part) PlayRicardoCouponsSfx(e, rv, unit, RicSfxSkyLaunch, at, 0.92f, part, 18f, 120f);
                    if (!hidden || part)
                    {
                        PlayRicardoCharge(e, rv, unit, RicSfxSkyWind, 0.82f);
                        PlayRicardoVoice(e, rv, unit, RicVoCouponsSetup, priority: 4, use2D: part);
                    }
                    break;
                case RicardoR.CueSkyBolt:
                    st.CouponsSkyBoltCount++;
                    if ((!hidden || part) && (st.CouponsSkyBoltCount & 1) == 1)
                        PlayRicardoCouponsSfx(e, rv, unit, RicSfxSnapWhoosh, origin, 0.55f, part);
                    break;
                case RicardoR.CueDiveStart:
                    StopRicardoCharge(st);
                    if (posVisible || part) PlayRicardoCouponsSfx(e, rv, unit, RicSfxFistSurge, origin, 0.86f, part, 18f, 120f);
                    if (!hidden || part) PlayRicardoVoice(e, rv, unit, RicVoCouponsExec, priority: 5, use2D: part);
                    break;
                case RicardoR.CueImpact:
                    StopRicardoCharge(st);
                    if (posVisible || part)
                    {
                        PlayRicardoCouponsSfx(e, rv, unit, RicSfxMeteorBoom, at, 0.94f, part, 25f, 140f);
                        PlayRicardoCouponsSfx(e, rv, unit, RicSfxEarthShatter, at, 0.58f, part, 25f, 140f);
                    }
                    break;
            }
        }

        void PlayRicardoTAudio(Entry e, RicardoLoadoutView rv, Unit unit, int cueId, Vector3 at, bool hidden, bool posVisible)
        {
            var st = EnsureRicardoAudio(rv);
            switch (cueId)
            {
                case RicardoT.CueWindupStart:
                    if (!hidden) { PlayRicardoCharge(e, rv, unit, RicSfxChargeUp, 0.88f); PlayRicardoVoice(e, rv, unit, RicVoChargeStrain, priority: 3); }
                    break;
                case RicardoT.CueCounterSlamStart:
                    if (!hidden) { PlayRicardoSfx(e, RicSfxFistSurge, 0.88f); PlayRicardoVoice(e, rv, unit, RicVoCouponsExec, priority: 4); }
                    break;
                case RicardoT.CueGather1:
                    if (!hidden) PlayRicardoSfx(e, RicSfxFistSurge, 0.78f);
                    break;
                case RicardoT.CueGather2:
                    if (!hidden) PlayRicardoSfx(e, RicSfxSnapWhoosh, 0.76f);
                    break;
                case RicardoT.CueImpact:
                    StopRicardoCharge(st);
                    if (posVisible)
                    {
                        PlayRicardoPositionalSfx(RicSfxEarthShatter, at, unit, 0.94f, 20f, 120f);
                        PlayRicardoPositionalSfx(RicSfxCraterShatter, at, unit, 0.62f, 20f, 120f);
                    }
                    if (!hidden) PlayRicardoVoice(e, rv, unit, RicVoUltRoar, priority: 4);
                    break;
            }
        }

        void PlayRicardoComboAudio(Entry e, RicardoLoadoutView rv, Unit unit, RicardoCombo combo,
            int cueId, Vector3 at, Vector3 origin, bool hidden, bool posVisible)
        {
            var st = EnsureRicardoAudio(rv);
            bool part = IsRicardoLocalParticipant(unit, combo != null ? combo.VictimId : -1);
            if (RicardoCombo.TryDecodeThrowCollideCue(cueId, out _))
            {
                if (posVisible || part)
                {
                    PlayRicardoCouponsSfx(e, rv, unit, RicSfxCraterShatter, at, 0.90f, part, 20f, 130f);
                    PlayRicardoCouponsSfx(e, rv, unit, RicSfxSlamHeavy, at, 0.64f, part, 20f, 130f);
                }
                return;
            }
            switch (cueId)
            {
                case RicardoCombo.CueDashStart:
                    if (!hidden || part)
                    {
                        PlayRicardoCouponsSfx(e, rv, unit, RicSfxDashWhoosh, origin, 0.88f, part);
                        PlayRicardoCouponsSfx(e, rv, unit, RicSfxAuraIgnite, origin, 0.74f, part);
                        PlayRicardoVoice(e, rv, unit, RicVoYellEuaaaPower, priority: 4, use2D: part);
                    }
                    break;
                case RicardoCombo.CueGrab:
                    if (posVisible || part) PlayRicardoCouponsSfx(e, rv, unit, RicSfxSlamHeavy, at, 0.92f, part, 18f, 120f);
                    if (!hidden || part) PlayRicardoVoice(e, rv, unit, RicVoCouponsSetup, priority: 4, use2D: part);
                    break;
                case RicardoCombo.CueThrow:
                    if (!hidden || part)
                    {
                        PlayRicardoCouponsSfx(e, rv, unit, RicSfxSkyLaunch, origin, 0.90f, part, 18f, 120f);
                        PlayRicardoCouponsSfx(e, rv, unit, RicSfxCleaveFin, origin, 0.64f, part, 18f, 120f);
                        PlayRicardoVoice(e, rv, unit, RicVoYellChaaaHeavy, priority: 5, use2D: part);
                    }
                    break;
                case RicardoCombo.CueChargeStart:
                    if (!hidden || part)
                    {
                        PlayRicardoCharge(e, rv, unit, RicSfxChargeUp, 0.90f);
                        if (part) PlayRicardoComboSfx2D(e, rv, RicSfxFistSurge, 0.62f);
                        PlayRicardoVoice(e, rv, unit, RicVoChargeStrain, priority: 4, use2D: part);
                    }
                    break;
                case RicardoCombo.CueChargePulse:
                    if (!hidden || part)
                        PlayRicardoCouponsSfx(e, rv, unit, RicSfxFistSurge, origin, 0.82f, part, 18f, 120f);
                    break;
                case RicardoCombo.CueSkyLeap:
                    StopRicardoCharge(st);
                    if (!hidden || part)
                    {
                        PlayRicardoCouponsSfx(e, rv, unit, RicSfxSkyLaunch, origin, 0.88f, part, 18f, 120f);
                        PlayRicardoCharge(e, rv, unit, RicSfxSkyWind, 0.84f);
                        PlayRicardoVoice(e, rv, unit, RicVoUltRoar, priority: 5, use2D: part);
                    }
                    break;
                case RicardoCombo.CueDiveStart:
                    StopRicardoCharge(st);
                    if (posVisible || part) PlayRicardoCouponsSfx(e, rv, unit, RicSfxFistSurge, origin, 0.88f, part, 20f, 130f);
                    if (!hidden || part) PlayRicardoVoice(e, rv, unit, RicVoCouponsExec, priority: 5, use2D: part);
                    break;
                case RicardoCombo.CueImpact:
                    StopRicardoCharge(st);
                    if (posVisible || part)
                    {
                        PlayRicardoCouponsSfx(e, rv, unit, RicSfxMeteorBoom, at, 0.96f, part, 28f, 150f);
                        PlayRicardoCouponsSfx(e, rv, unit, RicSfxEarthShatter, at, 0.62f, part, 28f, 150f);
                        PlayRicardoCouponsSfx(e, rv, unit, RicSfxCraterShatter, at, 0.48f, part, 28f, 150f);
                    }
                    break;
            }
        }
    }
}
