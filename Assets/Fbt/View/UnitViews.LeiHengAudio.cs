using Fbt.Core;
using Fbt.Net;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        // Limbus Company Capo IIII Lei Heng SFX (Assets/Fbt/View/Resources/Audio/LeiHeng/Sfx/)
        const string LhSfx10 = "LeiHeng/Sfx/eomcapo_1_1-0", LhSfx11 = "LeiHeng/Sfx/eomcapo_1_1-1", LhSfx12 = "LeiHeng/Sfx/eomcapo_1_1-2";
        const string LhSfx13 = "LeiHeng/Sfx/eomcapo_1_1-3", LhSfx1B = "LeiHeng/Sfx/eomcapo_1_2";
        const string LhSfx21 = "LeiHeng/Sfx/eomcapo_2_1-1", LhSfx22 = "LeiHeng/Sfx/eomcapo_2_2", LhSfx23 = "LeiHeng/Sfx/eomcapo_2_3";
        const string LhSfx31 = "LeiHeng/Sfx/eomcapo_3_1-1", LhSfx32 = "LeiHeng/Sfx/eomcapo_3_1-2", LhSfx33 = "LeiHeng/Sfx/eomcapo_3_3-2";
        const string LhSfx41 = "LeiHeng/Sfx/eomcapo_4_1-1", LhSfx42 = "LeiHeng/Sfx/eomcapo_4_1-2";
        const string LhSfx43 = "LeiHeng/Sfx/eomcapo_4_1-3", LhSfx44 = "LeiHeng/Sfx/eomcapo_4_1-4";
        const string LhSfxR1 = "LeiHeng/Sfx/eomcapo_r_1", LhSfxR2 = "LeiHeng/Sfx/eomcapo_r_2", LhSfxR3 = "LeiHeng/Sfx/eomcapo_r_3";
        const string LhSfxR4 = "LeiHeng/Sfx/eomcapo_r_4", LhSfxR5 = "LeiHeng/Sfx/eomcapo_r_5", LhSfxR6 = "LeiHeng/Sfx/eomcapo_r_6";
        const string LhSfxGuard = "LeiHeng/Sfx/zilu_p_1";

        static readonly string[] LhSfxRush = { "LeiHeng/Sfx/human_rush-1", "LeiHeng/Sfx/human_rush-2", "LeiHeng/Sfx/human_rush-3" };
        static readonly string[] LhSfxParry = { "LeiHeng/Sfx/parry_large_1", "LeiHeng/Sfx/parry_large_2", "LeiHeng/Sfx/parry_large_3" };
        static readonly float[] LhReloadThresholds = { 0.02f, 0.25f, 0.42f, 0.54f, 0.66f };
        static readonly string[] LhReloadClips = { LhSfxR1, LhSfxR2, LhSfxR3, LhSfxR4, LhSfxR5 };
        static readonly float[] LhReloadVolumes = { 0.90f, 0.95f, 0.85f, 0.90f, 1.00f };

        // Limbus Company Capo IIII Lei Heng Voice (Assets/Fbt/View/Resources/Audio/LeiHeng/Voice/)
        const string LhVoOverdrive = "LeiHeng/Voice/8SV-027", LhVoCombo = "LeiHeng/Voice/8SV-031";
        const string LhVoHeavy = "LeiHeng/Voice/8SV-BR-C-002-02", LhVoFinisher = "LeiHeng/Voice/8SV-BR-C-003";
        static readonly string[] LhVoLight = { "LeiHeng/Voice/8SV-BR-C-001-01", "LeiHeng/Voice/8SV-BR-C-001-02" };
        static readonly string[] LhVoMedium = { "LeiHeng/Voice/8SV-BR-C-001", "LeiHeng/Voice/8SV-BR-C-002-01", "LeiHeng/Voice/8SV-BR-C-003-01" };
        static readonly string[] LhVoParry = { "LeiHeng/Voice/8SV-BR-C-001-02", "LeiHeng/Voice/8SV-BR-C-001", "LeiHeng/Voice/8SV-BR-C-002-01" };
        static readonly string[] LhVoHeavyPool = { "LeiHeng/Voice/8SV-BR-C-002-02", "LeiHeng/Voice/8SV-BR-C-003-01" };
        const float LhLongLineCooldownSeconds = 7.5f;
        const string LhComboMusic = "LeiHeng/lei_heng_G_ost";
        const float LhComboMusicFadeOutSeconds = 0.45f;

        sealed partial class LeiHengLoadoutView
        {
            public bool IsComboMusicActive => Audio != null && (Audio.ComboMusicPlaying || Audio.ComboMusicFadeRemaining > 0f);
        }

        sealed class LeiHengAudioState
        {
            public AudioSource Voice3D, ComboVoice2D, ComboSfx2D;
            public int VoicePriority;
            public string LastVoiceClip;
            public float LongLineCooldown;
            public int ReloadSoundStep;
            public bool WasReloading;
            public bool PrevShinActive, ReIgniteSpinPlayed;
            public bool WasCastingCombo, WasComboActive;
            public bool ComboMusicPlaying;
            public int ComboMusicRound = -1;
            public float ComboMusicFadeRemaining;
            public LeiHengAmmoKind LastQAmmo;
            public LeiHengComboStage LastComboStage;
            public int LastRushIdx = -1, LastParryIdx = -1;
        }

        static void PrewarmLeiHengAudio() => LoadClip(LhComboMusic, defaultIkkiFolder: false);

        static LeiHengAudioState EnsureLeiHengAudio(LeiHengLoadoutView lv) => lv.Audio ??= new LeiHengAudioState();

        // Voice3D reuses the pre-created child "Audio" voice source to inherit AudioLowPassFilter without runtime AddComponent warnings.
        static AudioSource EnsureLeiHengVoice3D(Entry e, LeiHengAudioState st) =>
            st.Voice3D != null ? st.Voice3D : (e?.VoiceAudio != null ? st.Voice3D = ConfigureAudioSource(e.VoiceAudio, spatial: true) : null);

        static AudioSource EnsureLeiHengComboVoice2D(Entry e, LeiHengAudioState st) =>
            st.ComboVoice2D != null ? st.ComboVoice2D : (e?.Transform != null ? st.ComboVoice2D = AddAudioSource(e.Transform.gameObject, spatial: false) : null);

        static AudioSource EnsureLeiHengComboSfx2D(Entry e, LeiHengAudioState st) =>
            st.ComboSfx2D != null ? st.ComboSfx2D : (e?.Transform != null ? st.ComboSfx2D = AddAudioSource(e.Transform.gameObject, spatial: false) : null);

        static void StopLeiHengVoice(LeiHengAudioState st)
        {
            if (st == null) return;
            if (st.Voice3D != null) st.Voice3D.Stop();
            if (st.ComboVoice2D != null) st.ComboVoice2D.Stop();
            st.VoicePriority = 0;
        }

        static void StopLeiHengComboMusic(Entry e, LeiHengAudioState st)
        {
            if (e?.ComboMusic != null) e.ComboMusic.Stop();
            if (st != null)
            {
                st.ComboMusicPlaying = false;
                st.ComboMusicRound = -1;
                st.ComboMusicFadeRemaining = 0f;
            }
        }

        static void MarkLeiHengAudioSeen(LeiHengLoadoutView lv, Unit unit, Entry e, bool resetActive)
        {
            if (lv == null) return;
            var st = EnsureLeiHengAudio(lv);
            var gc = LeiHengCombo.Of(unit);
            st.PrevShinActive = LeiHengShinModifier.Of(unit) != null;
            st.LastQAmmo = LeiHengQ.Of(unit)?.ActiveDashAmmo ?? LeiHengW.Of(unit)?.ActiveDashAmmo ?? LeiHengAmmoKind.None;
            st.LastComboStage = gc?.Stage ?? LeiHengComboStage.None;
            st.ReIgniteSpinPlayed = gc?.Stage == LeiHengComboStage.ReIgnite && gc.StageProgress >= 0.48f;
            st.ReloadSoundStep = 0;
            st.WasReloading = unit != null && unit.IsAlive && unit.Casting is LeiHengD;
            if (st.WasReloading && unit.Casting is LeiHengD reloadAb)
            {
                float frac = Mathf.Clamp01(reloadAb.CastFraction(unit));
                while (st.ReloadSoundStep < LhReloadThresholds.Length && frac >= LhReloadThresholds[st.ReloadSoundStep])
                    st.ReloadSoundStep++;
            }
            if (unit == null || !unit.IsAlive) StopLeiHengVoice(st);
            if (resetActive || unit == null)
            {
                StopLeiHengComboMusic(e, st);
                st.WasCastingCombo = false;
                st.WasComboActive = false;
            }
        }

        static void CleanupLeiHengAudio(Entry e, LeiHengLoadoutView lv)
        {
            if (lv?.Audio == null) return;
            StopLeiHengComboMusic(e, lv.Audio);
            if (lv.Audio.Voice3D != null) { lv.Audio.Voice3D.Stop(); Destroy(lv.Audio.Voice3D); lv.Audio.Voice3D = null; }
            if (lv.Audio.ComboVoice2D != null) { lv.Audio.ComboVoice2D.Stop(); Destroy(lv.Audio.ComboVoice2D); lv.Audio.ComboVoice2D = null; }
            if (lv.Audio.ComboSfx2D != null) { lv.Audio.ComboSfx2D.Stop(); Destroy(lv.Audio.ComboSfx2D); lv.Audio.ComboSfx2D = null; }
            lv.Audio = null;
        }

        static string PickLeiHengRandom(string[] pool, ref int lastIdx)
        {
            int count = pool.Length, idx = Random.Range(0, count);
            if (count > 1 && idx == lastIdx) idx = (idx + 1 + Random.Range(0, count - 1)) % count;
            lastIdx = idx;
            return pool[idx];
        }

        static string PickLeiHengVoice(LeiHengAudioState st, string[] pool)
        {
            if (pool == null || pool.Length == 0) return null;
            if (pool.Length == 1) return pool[0];
            int idx = Random.Range(0, pool.Length);
            if (pool[idx] == st.LastVoiceClip) idx = (idx + 1 + Random.Range(0, pool.Length - 1)) % pool.Length;
            return pool[idx];
        }

        bool PlayLeiHengVoice(Entry e, LeiHengLoadoutView lv, Unit unit, string clipPath, int priority, bool onlyIfSilent = false, bool use2D = false)
        {
            if (string.IsNullOrEmpty(clipPath) || e == null || lv == null) return false;
            var st = EnsureLeiHengAudio(lv);
            var src = use2D ? EnsureLeiHengComboVoice2D(e, st) : EnsureLeiHengVoice3D(e, st);
            if (src == null || !src.isActiveAndEnabled) return false;

            bool playing = (st.Voice3D != null && st.Voice3D.isPlaying) || (st.ComboVoice2D != null && st.ComboVoice2D.isPlaying);
            if (playing) { if (onlyIfSilent || priority < st.VoicePriority) return false; }
            else st.VoicePriority = 0;

            var clip = LoadClip(clipPath, defaultIkkiFolder: false);
            if (clip == null) return false;
            if (st.Voice3D != null && st.Voice3D.isPlaying) st.Voice3D.Stop();
            if (st.ComboVoice2D != null && st.ComboVoice2D.isPlaying) st.ComboVoice2D.Stop();

            src.clip = clip;
            src.volume = GameSettings.Current.SfxVolume;
            src.pitch = use2D ? 1f : ViewClock.EffectiveAudioPitch(unit?.TimeScale ?? 1f);
            src.Play();
            if (wasWorldPaused) src.Pause();
            st.VoicePriority = priority;
            st.LastVoiceClip = clipPath;
            return true;
        }

        void PlayLeiHengVoicePool(Entry e, LeiHengLoadoutView lv, Unit unit, string[] pool, int priority, bool onlyIfSilent = false, float chance = 1f)
        {
            if (lv == null || (chance < 1f && Random.value > chance)) return;
            string clip = PickLeiHengVoice(EnsureLeiHengAudio(lv), pool);
            if (clip != null) PlayLeiHengVoice(e, lv, unit, clip, priority, onlyIfSilent);
        }

        void PlayLeiHengComboSfx2D(Entry e, LeiHengLoadoutView lv, string clipPath, float volumeScale = 1f)
        {
            if (string.IsNullOrEmpty(clipPath) || e == null || lv == null) return;
            var src = EnsureLeiHengComboSfx2D(e, EnsureLeiHengAudio(lv));
            if (src == null || !src.isActiveAndEnabled) return;
            var clip = LoadClip(clipPath, defaultIkkiFolder: false);
            if (clip == null) return;
            src.volume = GameSettings.Current.SfxVolume;
            src.PlayOneShot(clip, volumeScale);
            if (wasWorldPaused) src.Pause();
        }

        void PlayLeiHengComboLayeredSfx(Entry e, LeiHengLoadoutView lv, string clipPath, float volumeScale, bool isComboParticipant)
        {
            if (isComboParticipant) PlayLeiHengComboSfx2D(e, lv, clipPath, volumeScale);
            else PlaySound(e, clipPath, volumeScale);
        }

        void OnLeiHengAudioCastStart(Entry e, LeiHengLoadoutView lv, Unit unit, int abilityIndex, bool hidden)
        {
            if (e == null || lv == null || unit == null || abilityIndex < 0 || abilityIndex >= unit.Abilities.Count) return;
            var st = EnsureLeiHengAudio(lv);
            var ab = unit.Abilities[abilityIndex];

            if (ab is LeiHengD) { st.ReloadSoundStep = 0; st.WasReloading = true; return; }
            if (ab is LeiHengCombo gc)
            {
                st.ReIgniteSpinPlayed = false;
                LoadClip(LhComboMusic, defaultIkkiFolder: false);
                bool isParticipant = IsLeiHengComboLocalParticipant(unit, gc);
                if (!hidden) { PlaySound(e, LhSfx11, 0.85f); PlaySound(e, LhSfx42, 0.80f); }
                if (!hidden || isParticipant) PlayLeiHengVoice(e, lv, unit, LhVoCombo, priority: 4, use2D: isParticipant);
                return;
            }
            if (hidden) return;
            int ammo = LeiHengD.Of(unit)?.Ammo ?? 0;

            switch (ab)
            {
                case LeiHengSlashDashBase:
                    PlaySound(e, ammo > 0 ? LhSfx11 : LhSfx21, ammo > 0 ? 0.72f : 0.75f);
                    break;
                case LeiHengQRecast:
                case LeiHengWRecast:
                    PlaySound(e, LhSfx21, 0.68f);
                    break;
                case LeiHengE:
                    PlaySound(e, LhSfx11, 0.75f);
                    PlaySound(e, ammo > 0 ? LhSfx42 : LhSfx12, ammo > 0 ? 0.60f : 0.75f);
                    break;
                case LeiHengR:
                    PlaySound(e, LhSfx31, 0.95f);
                    if (st.LongLineCooldown <= 0f && PlayLeiHengVoice(e, lv, unit, LhVoOverdrive, priority: 3))
                        st.LongLineCooldown = LhLongLineCooldownSeconds;
                    break;
                case LeiHengF:
                    PlaySound(e, LhSfx11, 0.80f);
                    break;
            }
        }

        void OnLeiHengAudioCastExecute(Entry e, LeiHengLoadoutView lv, Unit unit, int abilityIndex, bool hidden)
        {
            if (e == null || lv == null || unit == null || abilityIndex < 0 || abilityIndex >= unit.Abilities.Count) return;
            var st = EnsureLeiHengAudio(lv);
            switch (unit.Abilities[abilityIndex])
            {
                case LeiHengD d:
                    st.ReloadSoundStep = 0;
                    st.WasReloading = false;
                    if (hidden) return;
                    PlaySound(e, LhSfxR6, 1.0f);
                    if (d.LoadedKind == LeiHengAmmoKind.Savage) PlaySound(e, LhSfx11, 0.72f);
                    break;
                case LeiHengSlashDashBase sd:
                    if (unit.Dash == null || unit.Dash.AbilityIndex != abilityIndex) break;
                    st.LastQAmmo = sd.ActiveDashAmmo;
                    if (hidden) return;
                    PlaySound(e, PickLeiHengRandom(LhSfxRush, ref st.LastRushIdx), 0.88f);
                    if (sd.ActiveDashAmmo == LeiHengAmmoKind.Tigermark) PlaySound(e, LhSfx10, 0.85f);
                    else if (sd.ActiveDashAmmo == LeiHengAmmoKind.Savage) { PlaySound(e, LhSfx10, 0.92f); PlaySound(e, LhSfx13, 0.70f); }
                    PlayLeiHengVoicePool(e, lv, unit, LhVoLight, priority: 0, onlyIfSilent: true, chance: 0.45f);
                    break;
                case LeiHengR lr:
                    if (hidden) return;
                    if (lr.LeapAmmo != LeiHengAmmoKind.None)
                    {
                        PlaySound(e, LhSfx43, 0.92f);
                        if (lr.LeapAmmo == LeiHengAmmoKind.Savage) PlaySound(e, LhSfx10, 0.75f);
                    }
                    else PlaySound(e, PickLeiHengRandom(LhSfxRush, ref st.LastRushIdx), 0.88f);
                    break;
                case LeiHengF:
                    if (hidden) return;
                    PlaySound(e, LhSfx41, 0.78f);
                    PlayLeiHengVoicePool(e, lv, unit, LhVoMedium, priority: 1, onlyIfSilent: true, chance: 0.55f);
                    break;
                case LeiHengT lt:
                    if (hidden) return;
                    PlaySound(e, PickLeiHengRandom(LhSfxRush, ref st.LastRushIdx), 0.85f);
                    if (lt.ActiveDashAmmo != LeiHengAmmoKind.None) PlaySound(e, LhSfx10, 0.82f);
                    if (lt.ActiveDashAmmo == LeiHengAmmoKind.Savage) PlaySound(e, LhSfx13, 0.68f);
                    break;
                case LeiHengCombo:
                    st.ReIgniteSpinPlayed = false;
                    if (hidden) return;
                    PlaySound(e, LhSfx41, 0.95f); PlaySound(e, LhSfx10, 0.90f); PlaySound(e, LhSfxRush[0], 0.90f);
                    break;
            }
        }

        void PlayLeiHengSlashCueAudio(Entry e, LeiHengLoadoutView lv, Unit unit, Ability ab, int slashIndex, LeiHengAmmoKind ammo, bool hidden)
        {
            if (hidden || e == null || lv == null || unit == null) return;
            if (slashIndex >= 3)
            {
                if (ammo != LeiHengAmmoKind.None) { PlaySound(e, LhSfx10, 0.82f); PlaySound(e, LhSfx23, 0.96f); }
                else PlaySound(e, LhSfx32, 0.90f);
                PlayLeiHengVoicePool(e, lv, unit, LhVoHeavyPool, priority: 2, chance: 0.75f);
            }
            else if (slashIndex == 2)
            {
                if (ammo != LeiHengAmmoKind.None) { PlaySound(e, LhSfx22, 0.90f); PlaySound(e, LhSfx10, 0.72f); }
                else PlaySound(e, LhSfx1B, 0.85f);
                PlayLeiHengVoicePool(e, lv, unit, LhVoMedium, priority: 1, chance: 0.55f);
            }
            else
            {
                if (ammo != LeiHengAmmoKind.None) { PlaySound(e, LhSfx13, 0.88f); PlaySound(e, LhSfx10, 0.68f); }
                else PlaySound(e, LhSfx1B, 0.82f);
                PlayLeiHengVoicePool(e, lv, unit, LhVoLight, priority: 0, onlyIfSilent: true, chance: 0.45f);
            }
        }

        void OnLeiHengAudioDashHit(Entry e, LeiHengLoadoutView lv, Unit unit, in SimEvent ev, bool hidden)
        {
            if (e == null || lv == null || unit == null || ev.AbilityIndex < 0 || ev.AbilityIndex >= unit.Abilities.Count) return;
            if (hidden && (ev.Position == default || !IsPointVisible(ev.Position))) return;

            var st = EnsureLeiHengAudio(lv);
            var hitPos = ev.Position != default ? WorldScale.ToWorld(ev.Position) : e.Transform.position;
            if (unit.Abilities[ev.AbilityIndex] is LeiHengSlashDashBase sd)
            {
                var ammo = sd.ActiveDashAmmo != LeiHengAmmoKind.None ? sd.ActiveDashAmmo : st.LastQAmmo;
                string clip = ammo == LeiHengAmmoKind.Savage ? LhSfx22 : ammo == LeiHengAmmoKind.Tigermark ? LhSfx13 : LhSfx1B;
                PlayPositionalSound(clip, hitPos, unit.TimeScale, unit.Id);
            }
            else if (unit.Abilities[ev.AbilityIndex] is LeiHengCombo)
            {
                if (!hidden) { PlaySound(e, LhSfx13, 0.92f); PlaySound(e, LhSfxGuard, 0.95f); }
                else { PlayPositionalSound(LhSfx13, hitPos, unit.TimeScale, unit.Id); PlayPositionalSound(LhSfxGuard, hitPos, unit.TimeScale, unit.Id); }
            }
        }

        void OnLeiHengAudioSimEvent(Entry e, LeiHengLoadoutView lv, Unit unit, in SimEvent ev, bool hidden)
        {
            if (e == null || lv == null || unit == null) return;
            var st = EnsureLeiHengAudio(lv);
            switch (ev.Kind)
            {
                case SimEventKind.CastCancel:
                    if (ev.AbilityIndex < 0 || (ev.AbilityIndex < unit.Abilities.Count && unit.Abilities[ev.AbilityIndex] is LeiHengD))
                    {
                        st.ReloadSoundStep = 0;
                        st.WasReloading = false;
                    }
                    break;
                case SimEventKind.DefenseBlocked:
                case SimEventKind.DefenseParried:
                    if (!hidden)
                    {
                        PlaySound(e, PickLeiHengRandom(LhSfxParry, ref st.LastParryIdx), 1.0f);
                        PlayLeiHengVoicePool(e, lv, unit, LhVoParry, priority: 1);
                    }
                    break;
                case SimEventKind.RelicAcquired:
                    if (!hidden && (ItemId)ev.AbilityIndex == ItemId.LeiHengRelic) { PlaySound(e, LhSfxR6, 0.95f); PlaySound(e, LhSfx31, 0.75f); }
                    break;
            }
        }

        void StepLeiHengAudio(Entry e, Simulation drawnWorld, Unit unit, LeiHengLoadoutView lv, bool isComboParticipant, bool basicAttackLanded, bool hidden)
        {
            if (e == null || unit == null || lv == null) return;
            var st = EnsureLeiHengAudio(lv);

            float sfxVol = GameSettings.Current.SfxVolume;
            if (st.Voice3D != null) { st.Voice3D.volume = sfxVol; st.Voice3D.pitch = ViewClock.EffectiveAudioPitch(unit.TimeScale); }
            if (st.ComboVoice2D != null) st.ComboVoice2D.volume = sfxVol;
            if (st.ComboSfx2D != null) st.ComboSfx2D.volume = sfxVol;
            if (st.LongLineCooldown > 0f && frameDt > 0f) st.LongLineCooldown = Mathf.Max(0f, st.LongLineCooldown - frameDt);

            var gc = LeiHengCombo.Of(unit);
            StepLeiHengComboMusic(e, drawnWorld, unit, st, gc, isComboParticipant, hidden);

            if (!unit.IsAlive)
            {
                StopLeiHengVoice(st);
                st.ReloadSoundStep = 0; st.WasReloading = st.PrevShinActive = st.ReIgniteSpinPlayed = false;
                st.LastComboStage = LeiHengComboStage.None;
                return;
            }

            // 6-step mechanical break-action revolver reload during D cast (always update WasReloading even while hidden)
            bool isReloading = unit.Casting is LeiHengD;
            if (isReloading)
            {
                float frac = Mathf.Clamp01(((LeiHengD)unit.Casting).CastFraction(unit));
                bool midReloadCatchUp = !st.WasReloading && frac > LhReloadThresholds[0] + 0.08f;
                int playIdx = -1;
                while (st.ReloadSoundStep < LhReloadThresholds.Length && frac >= LhReloadThresholds[st.ReloadSoundStep])
                    playIdx = st.ReloadSoundStep++;
                if (playIdx >= 0 && !hidden && !midReloadCatchUp)
                    PlaySound(e, LhReloadClips[playIdx], LhReloadVolumes[playIdx]);
            }
            else if (st.ReloadSoundStep != 0)
            {
                st.ReloadSoundStep = 0;
            }
            st.WasReloading = isReloading;

            // Basic attack hit completion (never fires on Order.Stop / cancelled swings)
            if (basicAttackLanded && !hidden)
            {
                PlaySound(e, LhSfx1B, 0.62f);
                PlayLeiHengVoicePool(e, lv, unit, LhVoLight, priority: 0, onlyIfSilent: true, chance: 0.35f);
            }

            // Shin (心) ignition sound when Red 1 activates after 10 rounds spent
            bool curShin = LeiHengShinModifier.Of(unit) != null;
            if (curShin && !st.PrevShinActive && !hidden) PlaySound(e, LhSfx42, 0.75f);
            st.PrevShinActive = curShin;

            // G-Combo stage transitions (Re-Ignite mid-charge spin-up & AerialBlitz launch boom)
            var curStage = gc?.Stage ?? LeiHengComboStage.None;
            if (curStage != st.LastComboStage)
            {
                if (curStage == LeiHengComboStage.ReIgnite || curStage == LeiHengComboStage.None) st.ReIgniteSpinPlayed = false;
                if (curStage == LeiHengComboStage.AerialBlitz && (!hidden || isComboParticipant))
                {
                    PlayLeiHengComboLayeredSfx(e, lv, LhSfx43, 0.95f, isComboParticipant);
                    PlayLeiHengComboLayeredSfx(e, lv, LhSfx10, 0.85f, isComboParticipant);
                }
                st.LastComboStage = curStage;
            }
            if (curStage == LeiHengComboStage.ReIgnite && gc.StageProgress >= 0.48f && !st.ReIgniteSpinPlayed)
            {
                st.ReIgniteSpinPlayed = true;
                if (!hidden || isComboParticipant) PlayLeiHengComboLayeredSfx(e, lv, LhSfx42, 0.90f, isComboParticipant);
            }
        }

        void StepLeiHengComboMusic(Entry e, Simulation drawnWorld, Unit unit, LeiHengAudioState st, LeiHengCombo gc, bool isComboParticipant, bool hidden)
        {
            if (e == null || st == null) return;

            bool alive = unit != null && unit.IsAlive;
            bool castingCombo = alive && gc != null && unit.Casting == gc;
            bool activeCombo = alive && gc != null && gc.Active;
            bool diedMidCast = !alive && st.WasCastingCombo && !st.WasComboActive;
            bool startedCast = castingCombo && !st.WasCastingCombo;
            bool joinedActive = activeCombo && !st.WasComboActive && !st.ComboMusicPlaying;
            st.WasCastingCombo = castingCombo;
            st.WasComboActive = activeCombo;

            bool previewPodium = net != null && net.CanPreview && net.PreviewPodium;
            bool leftMatch = net != null && net.CurrentLobbyPhase != LobbyPhase.InMatch;
            if (!GameSettings.Current.MusicEnabled || previewPodium || leftMatch)
            {
                if (st.ComboMusicPlaying || st.ComboMusicFadeRemaining > 0f) StopLeiHengComboMusic(e, st);
                return;
            }

            bool roundsOn = drawnWorld != null && drawnWorld.Rounds.Enabled;
            int curRound = roundsOn ? drawnWorld.Rounds.RoundNumber : -1;
            bool matchEnded = roundsOn && drawnWorld.Rounds.MatchEnded;

            var viewer = boundClient != null && boundClient.OwnUnitId >= 0 ? boundClient.World?.GetUnit(boundClient.OwnUnitId) : null;
            bool sameTeam = viewer != null && unit != null && unit.Team == viewer.Team;
            bool localMusic = !sameTeam && drawnWorld != null && drawnWorld.HasLenStealth(unit);
            if (e.ComboMusic != null && (e.ComboMusic.spatialBlend > 0.5f) != localMusic)
                ConfigureAudioSource(e.ComboMusic, localMusic);

            if ((startedCast || joinedActive) && !matchEnded && (!hidden || isComboParticipant))
            {
                if (e.ComboMusic == null && e.Transform != null)
                    e.ComboMusic = AddAudioSource(e.Transform.gameObject, spatial: localMusic);
                var ostClip = LoadClip(LhComboMusic, defaultIkkiFolder: false);
                if (e.ComboMusic != null && ostClip != null)
                {
                    e.ComboMusic.Stop();
                    e.ComboMusic.clip = ostClip;
                    e.ComboMusic.time = 0f;
                    e.ComboMusic.volume = GameSettings.Current.MusicVolume;
                    e.ComboMusic.Play();
                    if (wasWorldPaused) e.ComboMusic.Pause();
                    st.ComboMusicPlaying = true;
                    st.ComboMusicRound = curRound;
                    st.ComboMusicFadeRemaining = 0f;
                }
                return;
            }

            bool roundChanged = roundsOn && st.ComboMusicRound >= 0 && curRound != st.ComboMusicRound;
            if (st.ComboMusicPlaying)
            {
                if (diedMidCast || roundChanged || matchEnded)
                {
                    st.ComboMusicPlaying = false;
                    if (e.ComboMusic != null && e.ComboMusic.clip != null && (e.ComboMusic.isPlaying || wasWorldPaused) && LhComboMusicFadeOutSeconds > 0f)
                        st.ComboMusicFadeRemaining = LhComboMusicFadeOutSeconds;
                    else
                        StopLeiHengComboMusic(e, st);
                    return;
                }
                if (e.ComboMusic == null || (!wasWorldPaused && !e.ComboMusic.isPlaying))
                {
                    StopLeiHengComboMusic(e, st);
                    return;
                }
                e.ComboMusic.volume = GameSettings.Current.MusicVolume;
                return;
            }

            if (st.ComboMusicFadeRemaining > 0f)
            {
                if (e.ComboMusic == null || (!wasWorldPaused && !e.ComboMusic.isPlaying))
                {
                    StopLeiHengComboMusic(e, st);
                    return;
                }
                if (wasWorldPaused) return;
                st.ComboMusicFadeRemaining = Mathf.Max(0f, st.ComboMusicFadeRemaining - frameDt);
                if (st.ComboMusicFadeRemaining <= 0f) StopLeiHengComboMusic(e, st);
                else e.ComboMusic.volume = GameSettings.Current.MusicVolume * (st.ComboMusicFadeRemaining / LhComboMusicFadeOutSeconds);
            }
        }

        void PlayLeiHengTremorBurstAudio(int casterUnitId, int targetId, bool isScorch, float timeScale)
        {
            if ((uint)targetId >= (uint)entries.Count) return;
            var targetEntry = entries[targetId];
            if (targetEntry == null || targetEntry.Transform == null || targetEntry.HiddenByFog) return;
            PlayPositionalSound(isScorch ? LhSfx33 : LhSfx10, targetEntry.Transform.position, timeScale, casterUnitId);
        }

        void PlayLeiHengESlashStepAudio(Entry e, LeiHengLoadoutView lv, Unit unit, int slashIndex, LeiHengAmmoKind ammo, bool hidden)
        {
            if (hidden || e == null || lv == null || unit == null) return;
            if (slashIndex == 1)
            {
                if (ammo != LeiHengAmmoKind.None) { PlaySound(e, LhSfx10, 0.78f); PlaySound(e, LhSfx13, 0.92f); }
                else PlaySound(e, LhSfx1B, 0.85f);
                PlayLeiHengVoicePool(e, lv, unit, LhVoLight, priority: 0, onlyIfSilent: true, chance: 0.50f);
            }
            else if (slashIndex == 2)
            {
                if (ammo != LeiHengAmmoKind.None) { PlaySound(e, LhSfx10, 0.75f); PlaySound(e, LhSfx22, 0.92f); }
                else { PlaySound(e, LhSfx21, 0.70f); PlaySound(e, LhSfx1B, 0.85f); }
                PlayLeiHengVoicePool(e, lv, unit, LhVoMedium, priority: 1, chance: 0.65f);
            }
            else if (slashIndex >= 3)
            {
                if (ammo == LeiHengAmmoKind.Savage) { PlaySound(e, LhSfx10, 0.85f); PlaySound(e, LhSfx23, 0.98f); PlaySound(e, LhSfx33, 0.78f); }
                else if (ammo == LeiHengAmmoKind.Tigermark) { PlaySound(e, LhSfx10, 0.80f); PlaySound(e, LhSfx23, 0.95f); }
                else PlaySound(e, LhSfx32, 0.92f);
                PlayLeiHengVoicePool(e, lv, unit, LhVoHeavyPool, priority: 2);
            }
        }

        void PlayLeiHengRSlamAudio(Entry e, LeiHengLoadoutView lv, Unit unit, System.Numerics.Vector2 slamSimPos, LeiHengAmmoKind ammo, bool hidden)
        {
            if (e == null || lv == null || unit == null) return;
            if (hidden && (slamSimPos == default || !IsPointVisible(slamSimPos))) return;
            var slamPos = slamSimPos != default ? WorldScale.ToWorld(slamSimPos) : e.Transform.position;
            PlayPositionalSound(LhSfx32, slamPos, unit.TimeScale, unit.Id);
            if (ammo != LeiHengAmmoKind.None) PlayPositionalSound(LhSfx33, slamPos, unit.TimeScale, unit.Id);
            if (!hidden) PlayLeiHengVoice(e, lv, unit, LhVoHeavy, priority: 2, onlyIfSilent: true);
        }

        void PlayLeiHengComboPassAudio(Entry e, LeiHengLoadoutView lv, Unit unit, int passIndex, bool isComboParticipant, bool hidden)
        {
            if (e == null || lv == null || unit == null || (hidden && !isComboParticipant)) return;
            var (a, va, b, vb) = passIndex switch
            {
                0 => (LhSfx10, 0.82f, LhSfx13, 0.90f),
                1 => (LhSfx10, 0.82f, LhSfx1B, 0.88f),
                2 => (LhSfx21, 0.84f, LhSfx22, 0.92f),
                3 => (LhSfx10, 0.86f, LhSfx32, 0.95f),
                _ => (LhSfx10, 0.88f, LhSfx23, 0.98f),
            };
            PlayLeiHengComboLayeredSfx(e, lv, a, va, isComboParticipant);
            PlayLeiHengComboLayeredSfx(e, lv, b, vb, isComboParticipant);
        }

        void PlayLeiHengComboReIgniteAudio(Entry e, LeiHengLoadoutView lv, Unit unit, bool isComboParticipant, bool hidden)
        {
            if (e == null || lv == null || unit == null) return;
            EnsureLeiHengAudio(lv).ReIgniteSpinPlayed = false;
            if (hidden && !isComboParticipant) return;
            PlayLeiHengComboLayeredSfx(e, lv, LhSfx21, 0.85f, isComboParticipant);
            PlayLeiHengComboLayeredSfx(e, lv, LhSfx41, 0.95f, isComboParticipant);
        }

        void PlayLeiHengComboFinisherAudio(Entry e, LeiHengLoadoutView lv, Unit unit, System.Numerics.Vector2 finisherSimPos, bool isComboParticipant, bool hidden)
        {
            if (e == null || lv == null || unit == null || (hidden && !isComboParticipant)) return;
            if (isComboParticipant)
            {
                PlayLeiHengComboSfx2D(e, lv, LhSfx44, 1.0f);
                PlayLeiHengComboSfx2D(e, lv, LhSfx33, 0.95f);
                PlayLeiHengVoice(e, lv, unit, LhVoFinisher, priority: 5, use2D: true);
                return;
            }
            var fPos = finisherSimPos != default ? WorldScale.ToWorld(finisherSimPos) : e.Transform.position;
            PlayPositionalSound(LhSfx44, fPos, unit.TimeScale, unit.Id);
            PlayPositionalSound(LhSfx33, fPos, unit.TimeScale, unit.Id);
            PlayLeiHengVoice(e, lv, unit, LhVoFinisher, priority: 5, use2D: false);
        }
    }
}
