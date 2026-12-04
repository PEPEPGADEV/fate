using Fbt.Core;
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

        sealed class LeiHengAudioState
        {
            public AudioSource Voice3D, ComboVoice2D, ComboSfx2D;
            public int VoicePriority;
            public string LastVoiceClip;
            public float LongLineCooldown;
            public int ReloadSoundStep;
            public bool PrevShinActive, PrevGuardRefunded, ReIgniteSpinPlayed;
            public float PrevAttackSwing;
            public LeiHengAmmoKind LastQAmmo;
            public LeiHengComboStage LastComboStage;
            public int LastRushIdx = -1, LastParryIdx = -1;
        }

        static LeiHengAudioState EnsureLeiHengAudio(LeiHengLoadoutView lv) => lv.Audio ??= new LeiHengAudioState();

        // Voice3D attaches to child "Audio" to inherit AudioLowPassFilter; 2D combo sources attach to root to stay unmuffled.
        static AudioSource EnsureLeiHengVoice3D(Entry e, LeiHengAudioState st) =>
            st.Voice3D != null ? st.Voice3D : (e?.Audio != null ? st.Voice3D = AddAudioSource(e.Audio.gameObject, spatial: true) : null);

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

        static void MarkLeiHengAudioSeen(LeiHengLoadoutView lv, Unit unit)
        {
            if (lv == null) return;
            var st = EnsureLeiHengAudio(lv);
            var gc = LeiHengCombo.Of(unit);
            st.PrevShinActive = LeiHengD.Of(unit)?.ShinActive ?? false;
            st.PrevGuardRefunded = LeiHengW.Of(unit)?.RefundedThisGuard ?? false;
            st.PrevAttackSwing = unit?.AttackSwingRemaining ?? 0f;
            st.LastQAmmo = LeiHengQ.Of(unit)?.ActiveDashAmmo ?? LeiHengAmmoKind.None;
            st.LastComboStage = gc?.Stage ?? LeiHengComboStage.None;
            st.ReIgniteSpinPlayed = gc?.Stage == LeiHengComboStage.ReIgnite && gc.StageProgress >= 0.48f;
            st.ReloadSoundStep = 0;
            if (unit != null && unit.IsAlive && unit.Casting is LeiHengD reloadAb)
            {
                float frac = Mathf.Clamp01(reloadAb.CastFraction(unit));
                while (st.ReloadSoundStep < LhReloadThresholds.Length && frac >= LhReloadThresholds[st.ReloadSoundStep])
                    st.ReloadSoundStep++;
            }
            if (unit == null || !unit.IsAlive) StopLeiHengVoice(st);
        }

        static void CleanupLeiHengAudio(LeiHengLoadoutView lv)
        {
            if (lv?.Audio == null) return;
            if (lv.Audio.Voice3D != null) { Destroy(lv.Audio.Voice3D); lv.Audio.Voice3D = null; }
            if (lv.Audio.ComboVoice2D != null) { Destroy(lv.Audio.ComboVoice2D); lv.Audio.ComboVoice2D = null; }
            if (lv.Audio.ComboSfx2D != null) { Destroy(lv.Audio.ComboSfx2D); lv.Audio.ComboSfx2D = null; }
            lv.Audio = null;
        }

        static void PauseLeiHengAudio(Entry e, bool paused)
        {
            if (e?.LoadoutView is not LeiHengLoadoutView lv || lv.Audio == null) return;
            PauseSource(lv.Audio.Voice3D, paused);
            PauseSource(lv.Audio.ComboVoice2D, paused);
            PauseSource(lv.Audio.ComboSfx2D, paused);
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

        static void SyncLeiHengGuardRefundAudio(Entry e, LeiHengAudioState st, Unit unit, bool hidden)
        {
            bool refunded = LeiHengW.Of(unit)?.RefundedThisGuard ?? false;
            if (refunded && !st.PrevGuardRefunded && !hidden)
                PlaySound(e, LeiHengTalents.HasSavageIgnition(unit) ? LhSfxR6 : LhSfxR4, 0.78f);
            st.PrevGuardRefunded = refunded;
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
        }

        void PlayLeiHengComboLayeredSfx(Entry e, LeiHengLoadoutView lv, string clipPath, float volumeScale, bool isComboParticipant)
        {
            if (isComboParticipant) PlayLeiHengComboSfx2D(e, lv, clipPath, volumeScale);
            else PlaySound(e, clipPath, volumeScale);
        }

        void PlayLeiHengPositional(string clipPath, Vector3 position, float volumeScale, float unitTimeScale, int unitId)
        {
            PlayPositionalSound(clipPath, position, unitTimeScale, unitId);
            if (volumeScale >= 0.999f) return;
            var clip = LoadClip(clipPath, defaultIkkiFolder: false);
            for (int i = lightningPool.Count - 1; i >= 0; i--)
            {
                var src = lightningPool[i];
                if (src != null && src.clip == clip && lightningOwners[i] == unitId
                    && (src.transform.position - position).sqrMagnitude < 1e-4f)
                {
                    src.volume = GameSettings.Current.SfxVolume * volumeScale;
                    break;
                }
            }
        }

        bool IsLeiHengComboLocalParticipant(Unit unit, LeiHengCombo gc)
        {
            if (boundClient == null || boundClient.OwnUnitId < 0 || unit == null) return false;
            int ownId = boundClient.OwnUnitId;
            if (unit.Id == ownId || (boundClient.World != null && IsLocalOwned(boundClient.World, unit, ownId))) return true;
            return gc != null && (gc.VictimId == ownId || gc.LastFinisherVictimId == ownId);
        }

        void OnLeiHengAudioCastStart(Entry e, LeiHengLoadoutView lv, Unit unit, int abilityIndex, bool hidden)
        {
            if (e == null || lv == null || unit == null || abilityIndex < 0 || abilityIndex >= unit.Abilities.Count) return;
            var st = EnsureLeiHengAudio(lv);
            var ab = unit.Abilities[abilityIndex];

            if (ab is LeiHengD) { st.ReloadSoundStep = 0; return; }
            if (ab is LeiHengCombo gc)
            {
                st.ReIgniteSpinPlayed = false;
                bool isParticipant = IsLeiHengComboLocalParticipant(unit, gc);
                if (!hidden) { PlaySound(e, LhSfx11, 0.85f); PlaySound(e, LhSfx42, 0.80f); }
                if (!hidden || isParticipant) PlayLeiHengVoice(e, lv, unit, LhVoCombo, priority: 4, use2D: isParticipant);
                return;
            }
            if (hidden) return;

            int ammo = LeiHengD.Of(unit)?.Ammo ?? 0;
            switch (ab)
            {
                case LeiHengQ:
                    PlaySound(e, ammo > 0 ? LhSfx11 : LhSfx21, ammo > 0 ? 0.65f : 0.75f);
                    break;
                case LeiHengQRecast:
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
                    PlaySound(e, LhSfx11, 0.82f);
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
                    if (hidden) return;
                    PlaySound(e, LhSfxR6, 1.0f);
                    if (d.LoadedKind == LeiHengAmmoKind.Savage) PlaySound(e, LhSfx11, 0.72f);
                    break;
                case LeiHengQ q:
                    st.LastQAmmo = q.ActiveDashAmmo;
                    if (hidden) return;
                    PlaySound(e, PickLeiHengRandom(LhSfxRush, ref st.LastRushIdx), 0.85f);
                    if (q.ActiveDashAmmo == LeiHengAmmoKind.Tigermark) PlaySound(e, LhSfx10, 0.82f);
                    else if (q.ActiveDashAmmo == LeiHengAmmoKind.Savage) { PlaySound(e, LhSfx10, 0.92f); PlaySound(e, LhSfx13, 0.70f); }
                    PlayLeiHengVoicePool(e, lv, unit, LhVoLight, priority: 0, onlyIfSilent: true, chance: 0.45f);
                    break;
                case LeiHengQRecast q2:
                    if (hidden) return;
                    if (q2.LastExecutedAmmo == LeiHengAmmoKind.Savage) { PlaySound(e, LhSfx23, 0.95f); PlaySound(e, LhSfx10, 0.80f); }
                    else if (q2.LastExecutedAmmo == LeiHengAmmoKind.Tigermark) { PlaySound(e, LhSfx22, 0.90f); PlaySound(e, LhSfx10, 0.68f); }
                    else PlaySound(e, LhSfx1B, 0.85f);
                    PlayLeiHengVoicePool(e, lv, unit, LhVoMedium, priority: 1, chance: 0.65f);
                    break;
                case LeiHengW:
                    st.PrevGuardRefunded = false;
                    if (!hidden) PlaySound(e, LhSfxGuard, 0.90f);
                    break;
                case LeiHengWEvade:
                    if (hidden) return;
                    PlaySound(e, PickLeiHengRandom(LhSfxRush, ref st.LastRushIdx), 0.85f);
                    PlaySound(e, LhSfx12, 0.80f);
                    break;
                case LeiHengE le:
                    if (hidden) return;
                    if (le.LastHitAmmo != LeiHengAmmoKind.None) { PlaySound(e, LhSfx10, 0.78f); PlaySound(e, LhSfx13, 0.92f); }
                    else PlaySound(e, LhSfx1B, 0.85f);
                    PlayLeiHengVoicePool(e, lv, unit, LhVoLight, priority: 0, onlyIfSilent: true, chance: 0.50f);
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
                    PlaySound(e, LhSfx41, 0.95f);
                    PlaySound(e, LhSfxR6, 0.88f);
                    if (st.LongLineCooldown <= 0f) { if (PlayLeiHengVoice(e, lv, unit, LhVoOverdrive, priority: 2)) st.LongLineCooldown = LhLongLineCooldownSeconds; }
                    else PlayLeiHengVoice(e, lv, unit, LhVoHeavy, priority: 2);
                    break;
                case LeiHengBlastVault:
                    if (hidden) return;
                    PlaySound(e, LhSfx10, 0.92f);
                    PlaySound(e, LhSfx41, 0.78f);
                    PlaySound(e, PickLeiHengRandom(LhSfxRush, ref st.LastRushIdx), 0.75f);
                    PlayLeiHengVoicePool(e, lv, unit, LhVoMedium, priority: 1, chance: 0.60f);
                    break;
                case LeiHengCombo:
                    st.ReIgniteSpinPlayed = false;
                    if (hidden) return;
                    PlaySound(e, LhSfx41, 0.95f); PlaySound(e, LhSfx10, 0.90f); PlaySound(e, LhSfxRush[0], 0.90f);
                    break;
            }
        }

        void OnLeiHengAudioDashHit(Entry e, LeiHengLoadoutView lv, Unit unit, in SimEvent ev, bool hidden)
        {
            if (e == null || lv == null || unit == null || ev.AbilityIndex < 0 || ev.AbilityIndex >= unit.Abilities.Count) return;
            if (hidden && (ev.Position == default || !IsPointVisible(ev.Position))) return;

            var st = EnsureLeiHengAudio(lv);
            var hitPos = ev.Position != default ? WorldScale.ToWorld(ev.Position) : e.Transform.position;
            if (unit.Abilities[ev.AbilityIndex] is LeiHengQ q)
            {
                var ammo = q.ActiveDashAmmo != LeiHengAmmoKind.None ? q.ActiveDashAmmo : st.LastQAmmo;
                if (ammo == LeiHengAmmoKind.Savage) PlayLeiHengPositional(LhSfx22, hitPos, 0.90f, unit.TimeScale, unit.Id);
                else if (ammo == LeiHengAmmoKind.Tigermark) PlayLeiHengPositional(LhSfx13, hitPos, 0.85f, unit.TimeScale, unit.Id);
                else PlayLeiHengPositional(LhSfx1B, hitPos, 0.75f, unit.TimeScale, unit.Id);
            }
            else if (unit.Abilities[ev.AbilityIndex] is LeiHengCombo)
            {
                if (!hidden) { PlaySound(e, LhSfx13, 0.92f); PlaySound(e, LhSfxGuard, 0.95f); }
                else { PlayLeiHengPositional(LhSfx13, hitPos, 0.92f, unit.TimeScale, unit.Id); PlayLeiHengPositional(LhSfxGuard, hitPos, 0.95f, unit.TimeScale, unit.Id); }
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
                        st.ReloadSoundStep = 0;
                    break;
                case SimEventKind.DefenseBlocked:
                case SimEventKind.DefenseParried:
                    if (!hidden)
                    {
                        PlaySound(e, PickLeiHengRandom(LhSfxParry, ref st.LastParryIdx), 1.0f);
                        PlayLeiHengVoicePool(e, lv, unit, LhVoParry, priority: 1);
                    }
                    SyncLeiHengGuardRefundAudio(e, st, unit, hidden);
                    break;
                case SimEventKind.DashEnd:
                    if (!hidden && ev.AbilityIndex >= 0 && ev.AbilityIndex < unit.Abilities.Count
                        && unit.Abilities[ev.AbilityIndex] is LeiHengWEvade
                        && (ev.DashEnd == DashEnd.Completed || ev.DashEnd == DashEnd.Duration))
                        PlaySound(e, LhSfx1B, 0.85f);
                    break;
                case SimEventKind.RelicAcquired:
                    if (!hidden && (ItemId)ev.AbilityIndex == ItemId.LeiHengRelic) { PlaySound(e, LhSfxR6, 0.95f); PlaySound(e, LhSfx31, 0.75f); }
                    break;
            }
        }

        void StepLeiHengAudio(Entry e, Simulation drawnWorld, Unit unit, LeiHengLoadoutView lv, bool isComboParticipant, bool hidden)
        {
            if (e == null || unit == null || lv == null) return;
            var st = EnsureLeiHengAudio(lv);

            float sfxVol = GameSettings.Current.SfxVolume;
            if (st.Voice3D != null) { st.Voice3D.volume = sfxVol; st.Voice3D.pitch = ViewClock.EffectiveAudioPitch(unit.TimeScale); }
            if (st.ComboVoice2D != null) st.ComboVoice2D.volume = sfxVol;
            if (st.ComboSfx2D != null) st.ComboSfx2D.volume = sfxVol;
            if (st.LongLineCooldown > 0f && frameDt > 0f) st.LongLineCooldown = Mathf.Max(0f, st.LongLineCooldown - frameDt);

            if (!unit.IsAlive)
            {
                StopLeiHengVoice(st);
                st.ReloadSoundStep = 0; st.PrevShinActive = st.PrevGuardRefunded = st.ReIgniteSpinPlayed = false;
                st.PrevAttackSwing = 0f; st.LastComboStage = LeiHengComboStage.None;
                return;
            }

            // 6-step mechanical break-action revolver reload during D cast
            if (unit.Casting is LeiHengD reloadAb)
            {
                float frac = Mathf.Clamp01(reloadAb.CastFraction(unit));
                int playIdx = -1;
                while (st.ReloadSoundStep < LhReloadThresholds.Length && frac >= LhReloadThresholds[st.ReloadSoundStep])
                    playIdx = st.ReloadSoundStep++;
                if (playIdx >= 0 && !hidden) PlaySound(e, LhReloadClips[playIdx], LhReloadVolumes[playIdx]);
            }
            else if (st.ReloadSoundStep != 0) st.ReloadSoundStep = 0;

            // Basic attack swing completion
            float curSwing = unit.AttackSwingRemaining;
            if (!hidden && st.PrevAttackSwing > 0f && curSwing <= 0f && !unit.IsStunned)
            {
                PlaySound(e, LhSfx1B, 0.62f);
                PlayLeiHengVoicePool(e, lv, unit, LhVoLight, priority: 0, onlyIfSilent: true, chance: 0.35f);
            }
            st.PrevAttackSwing = curSwing;

            // Shin ignition & W guard-refund edges
            bool curShin = LeiHengD.Of(unit)?.ShinActive ?? false;
            if (curShin && !st.PrevShinActive && !hidden) PlaySound(e, LhSfx42, 0.75f);
            st.PrevShinActive = curShin;
            SyncLeiHengGuardRefundAudio(e, st, unit, hidden);

            // G-Combo stage transitions (Re-Ignite mid-charge spin-up & AerialBlitz launch boom)
            var gc = LeiHengCombo.Of(unit);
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

        void PlayLeiHengTremorBurstAudio(int casterUnitId, int targetId, bool isScorch, float timeScale)
        {
            if ((uint)targetId >= (uint)entries.Count) return;
            var targetEntry = entries[targetId];
            if (targetEntry == null || targetEntry.Transform == null || targetEntry.HiddenByFog) return;
            var pos = targetEntry.Transform.position;
            PlayLeiHengPositional(isScorch ? LhSfx33 : LhSfx10, pos, isScorch ? 0.95f : 0.72f, timeScale, casterUnitId);
        }

        void PlayLeiHengESlashStepAudio(Entry e, LeiHengLoadoutView lv, Unit unit, LeiHengE le, bool hidden)
        {
            if (hidden || e == null || lv == null || unit == null || le == null) return;
            var ammo = le.LastHitAmmo;
            if (le.LastSlashIndex == 2)
            {
                if (ammo != LeiHengAmmoKind.None) { PlaySound(e, LhSfx10, 0.75f); PlaySound(e, LhSfx22, 0.92f); }
                else { PlaySound(e, LhSfx21, 0.70f); PlaySound(e, LhSfx1B, 0.85f); }
                PlayLeiHengVoicePool(e, lv, unit, LhVoMedium, priority: 1, chance: 0.65f);
            }
            else if (le.LastSlashIndex >= 3)
            {
                if (ammo == LeiHengAmmoKind.Savage) { PlaySound(e, LhSfx10, 0.85f); PlaySound(e, LhSfx23, 0.98f); PlaySound(e, LhSfx33, 0.78f); }
                else if (ammo == LeiHengAmmoKind.Tigermark) { PlaySound(e, LhSfx10, 0.80f); PlaySound(e, LhSfx23, 0.95f); }
                else PlaySound(e, LhSfx32, 0.92f);
                PlayLeiHengVoicePool(e, lv, unit, LhVoHeavyPool, priority: 2);
            }
        }

        void PlayLeiHengRSlamAudio(Entry e, LeiHengLoadoutView lv, Unit unit, LeiHengR lr, bool hidden)
        {
            if (hidden || e == null || lv == null || unit == null || lr == null) return;
            var slamPos = lr.LastSlamPosition != default ? WorldScale.ToWorld(lr.LastSlamPosition) : e.Transform.position;
            PlayLeiHengPositional(LhSfx32, slamPos, 0.95f, unit.TimeScale, unit.Id);
            if (lr.LastSlamAmmo != LeiHengAmmoKind.None) PlayLeiHengPositional(LhSfx33, slamPos, 1.0f, unit.TimeScale, unit.Id);
            PlayLeiHengVoice(e, lv, unit, LhVoHeavy, priority: 2, onlyIfSilent: true);
        }

        void PlayLeiHengComboPassAudio(Entry e, LeiHengLoadoutView lv, Unit unit, LeiHengCombo gc, bool isComboParticipant, bool hidden)
        {
            if (e == null || lv == null || unit == null || gc == null || (hidden && !isComboParticipant)) return;
            var (a, va, b, vb) = gc.PassIndex switch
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

        void PlayLeiHengComboFinisherAudio(Entry e, LeiHengLoadoutView lv, Unit unit, LeiHengCombo gc, bool isComboParticipant, bool hidden)
        {
            if (e == null || lv == null || unit == null || gc == null || (hidden && !isComboParticipant)) return;
            if (isComboParticipant)
            {
                PlayLeiHengComboSfx2D(e, lv, LhSfx44, 1.0f);
                PlayLeiHengComboSfx2D(e, lv, LhSfx33, 0.95f);
                PlayLeiHengVoice(e, lv, unit, LhVoFinisher, priority: 5, use2D: true);
                return;
            }
            var fPos = gc.LastFinisherPos != default ? WorldScale.ToWorld(gc.LastFinisherPos) : e.Transform.position;
            PlayLeiHengPositional(LhSfx44, fPos, 1.0f, unit.TimeScale, unit.Id);
            PlayLeiHengPositional(LhSfx33, fPos, 0.95f, unit.TimeScale, unit.Id);
            PlayLeiHengVoice(e, lv, unit, LhVoFinisher, priority: 5, use2D: false);
        }
    }
}
