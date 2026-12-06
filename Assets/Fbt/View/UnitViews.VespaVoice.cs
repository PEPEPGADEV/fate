using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        static readonly string[] VespaVoiceW =
        {
            "Vespa/Voice/vespa_vo_w_1",
            "Vespa/Voice/vespa_vo_w_2",
            "Vespa/Voice/vespa_vo_w_3",
            "Vespa/Voice/vespa_vo_w_4",
        };

        static readonly string[] VespaVoiceQ1 =
        {
            "Vespa/Voice/vespa_vo_q1_1",
            "Vespa/Voice/vespa_vo_q1_2",
            "Vespa/Voice/vespa_vo_q1_3",
        };

        static readonly string[] VespaVoiceQ2 =
        {
            "Vespa/Voice/vespa_vo_q2_1",
            "Vespa/Voice/vespa_vo_q2_2",
            "Vespa/Voice/vespa_vo_q2_3",
        };

        static readonly string[] VespaVoiceE =
        {
            "Vespa/Voice/vespa_vo_e_1",
            "Vespa/Voice/vespa_vo_e_2",
            "Vespa/Voice/vespa_vo_e_3",
        };

        const string VespaVoiceE2Cast = "Vespa/Voice/vespa_vo_e2_cast";

        static readonly string[] VespaVoiceTCast =
        {
            "Vespa/Voice/vespa_vo_t_cast_1",
            "Vespa/Voice/vespa_vo_t_cast_2",
        };

        const string VespaVoiceCatch = "Vespa/Voice/vespa_vo_catch";

        static readonly string[] VespaVoiceFCast =
        {
            "Vespa/Voice/vespa_vo_f_cast_1",
            "Vespa/Voice/vespa_vo_f_cast_2",
        };

        static readonly string[] VespaVoiceFFlurry =
        {
            "Vespa/Voice/vespa_vo_f_flurry_1",
            "Vespa/Voice/vespa_vo_f_flurry_2",
        };

        static readonly string[] VespaVoiceFFinisher =
        {
            "Vespa/Voice/vespa_vo_f_finisher_1",
            "Vespa/Voice/vespa_vo_f_finisher_2",
        };

        const string VespaVoiceShin = "Vespa/Voice/vespa_vo_shin";
        const string VespaVoiceDualMang = "Vespa/Voice/vespa_vo_dual_mang";

        internal static readonly string[] VespaSlashSounds =
        {
            "Vespa/vespa_slash_1",
            "Vespa/vespa_slash_2",
            "Vespa/vespa_slash_3",
            "Vespa/vespa_slash_4",
        };

        static string PickVespaSlashSound(VespaLoadoutView vv)
        {
            int count = VespaSlashSounds.Length;
            int idx = Random.Range(0, count);
            if (vv != null && count > 1 && idx == vv.LastSlashSoundIdx)
                idx = (idx + 1 + Random.Range(0, count - 1)) % count;
            if (vv != null) vv.LastSlashSoundIdx = idx;
            return VespaSlashSounds[idx];
        }

        internal static readonly string[] AllVespaVoiceClips =
        {
            "Vespa/Voice/vespa_vo_w_1",
            "Vespa/Voice/vespa_vo_w_2",
            "Vespa/Voice/vespa_vo_w_3",
            "Vespa/Voice/vespa_vo_w_4",
            "Vespa/Voice/vespa_vo_q1_1",
            "Vespa/Voice/vespa_vo_q1_2",
            "Vespa/Voice/vespa_vo_q1_3",
            "Vespa/Voice/vespa_vo_q2_1",
            "Vespa/Voice/vespa_vo_q2_2",
            "Vespa/Voice/vespa_vo_q2_3",
            "Vespa/Voice/vespa_vo_e_1",
            "Vespa/Voice/vespa_vo_e_2",
            "Vespa/Voice/vespa_vo_e_3",
            VespaVoiceE2Cast,
            "Vespa/Voice/vespa_vo_t_cast_1",
            "Vespa/Voice/vespa_vo_t_cast_2",
            VespaVoiceCatch,
            "Vespa/Voice/vespa_vo_f_cast_1",
            "Vespa/Voice/vespa_vo_f_cast_2",
            "Vespa/Voice/vespa_vo_f_flurry_1",
            "Vespa/Voice/vespa_vo_f_flurry_2",
            "Vespa/Voice/vespa_vo_f_finisher_1",
            "Vespa/Voice/vespa_vo_f_finisher_2",
            VespaVoiceShin,
            VespaVoiceDualMang,
        };

        sealed class VespaVoiceState
        {
            public AudioSource Audio;
            public int Priority;
            public string LastClip;
            public VespaShinPhase SeenShinPhase;
        }

        static VespaVoiceState EnsureVespaVoice(VespaLoadoutView vv) => vv.Voice ??= new VespaVoiceState();

        static void MarkVespaVoiceSeen(VespaLoadoutView vv, Unit unit) =>
            EnsureVespaVoice(vv).SeenShinPhase = VespaD.Of(unit)?.ShinPhase ?? VespaShinPhase.Charging;

        static void CleanupVespaVoice(VespaLoadoutView vv)
        {
            if (vv?.Voice == null) return;
            if (vv.Voice.Audio != null) { vv.Voice.Audio.Stop(); vv.Voice.Audio = null; }
            vv.Voice = null;
        }

        static AudioSource EnsureVespaVoiceAudio(Entry e, VespaLoadoutView vv)
        {
            var vs = EnsureVespaVoice(vv);
            if (vs.Audio != null) return vs.Audio;
            if (e == null || e.VoiceAudio == null) return null;
            // Reuse the pre-created "Audio" child voice source so AudioLowPassFilter applies without runtime AddComponent warnings.
            vs.Audio = ConfigureAudioSource(e.VoiceAudio, spatial: true);
            return vs.Audio;
        }

        static void StopVespaVoice(VespaLoadoutView vv)
        {
            if (vv?.Voice == null) return;
            if (vv.Voice.Audio != null) vv.Voice.Audio.Stop();
            vv.Voice.Priority = 0;
        }

        static string PickVespaVoice(VespaLoadoutView vv, string[] pool)
        {
            if (pool == null || pool.Length == 0) return null;
            if (pool.Length == 1) return pool[0];
            var vs = EnsureVespaVoice(vv);
            int idx = Random.Range(0, pool.Length);
            if (pool[idx] == vs.LastClip)
                idx = (idx + 1 + Random.Range(0, pool.Length - 1)) % pool.Length;
            return pool[idx];
        }

        static void PlayVespaVoicePool(Entry e, VespaLoadoutView vv, string[] pool, int priority, bool onlyIfSilent = false)
        {
            string clip = PickVespaVoice(vv, pool);
            if (clip != null) PlayVespaVoice(e, vv, clip, priority, onlyIfSilent);
        }

        static void PlayVespaVoice(Entry e, VespaLoadoutView vv, string clipPath, int priority, bool onlyIfSilent = false)
        {
            if (string.IsNullOrEmpty(clipPath) || e == null || vv == null) return;
            var src = EnsureVespaVoiceAudio(e, vv);
            if (src == null || !src.isActiveAndEnabled) return;
            var vs = vv.Voice;

            if (src.isPlaying)
            {
                if (onlyIfSilent || priority < vs.Priority) return;
            }
            else
            {
                vs.Priority = 0;
            }

            var clip = LoadClip(clipPath, defaultIkkiFolder: false);
            if (clip == null) return;
            src.Stop();
            src.clip = clip;
            src.volume = GameSettings.Current.SfxVolume;
            src.Play();
            vs.Priority = priority;
            vs.LastClip = clipPath;
        }

        static void PlayVespaCastStartVoice(Entry e, Unit unit, int abilityIndex)
        {
            if (unit == null || abilityIndex < 0 || abilityIndex >= unit.Abilities.Count) return;
            var ab = unit.Abilities[abilityIndex];
            if (ab is VespaEStinger)
                PlayVespaVoice(e, EnsureVespa(e), VespaVoiceE2Cast, priority: 1);
            else if (ab is VespaT)
                PlayVespaVoicePool(e, EnsureVespa(e), VespaVoiceTCast, priority: 1);
            else if (ab is VespaF)
                PlayVespaVoicePool(e, EnsureVespa(e), VespaVoiceFCast, priority: 1);
        }

        static void PlayVespaExecuteVoice(Entry e, Unit unit, int abilityIndex)
        {
            if (unit == null || abilityIndex < 0 || abilityIndex >= unit.Abilities.Count) return;
            var ab = unit.Abilities[abilityIndex];
            if (ab is VespaQ)
                PlayVespaVoicePool(e, EnsureVespa(e), VespaVoiceQ1, priority: 0);
            else if (ab is VespaQRecast)
                PlayVespaVoicePool(e, EnsureVespa(e), VespaVoiceQ2, priority: 0);
            else if (ab is VespaW)
                PlayVespaVoicePool(e, EnsureVespa(e), VespaVoiceW, priority: 0);
            else if (ab is VespaE)
                PlayVespaVoicePool(e, EnsureVespa(e), VespaVoiceE, priority: 0);
            else if (ab is VespaTReturn)
                StopVespaVoice(EnsureVespa(e));
            else if (ab is VespaTDash)
                PlayVespaVoicePool(e, EnsureVespa(e), VespaVoiceQ2, priority: 1);
        }

        static void StepVespaPassiveVoice(Entry e, VespaLoadoutView vv, Unit unit, bool hidden)
        {
            var vs = EnsureVespaVoice(vv);
            if (!unit.IsAlive)
            {
                StopVespaVoice(vv);
                vs.SeenShinPhase = VespaD.Of(unit)?.ShinPhase ?? VespaShinPhase.Charging;
                return;
            }

            if (vs.Audio != null && vs.Audio.isPlaying)
                vs.Audio.volume = GameSettings.Current.SfxVolume;

            var d = VespaD.Of(unit);
            if (d == null) return;
            var prev = vs.SeenShinPhase;
            var cur = d.ShinPhase;
            vs.SeenShinPhase = cur;
            if (cur == prev || hidden) return;

            if (prev == VespaShinPhase.Charging && cur == VespaShinPhase.ShinActive)
                PlayVespaVoice(e, vv, VespaVoiceShin, priority: 1, onlyIfSilent: true);
            else if (prev == VespaShinPhase.ShinActive && cur == VespaShinPhase.DualMang)
                PlayVespaVoice(e, vv, VespaVoiceDualMang, priority: 1, onlyIfSilent: true);
        }
    }
}
