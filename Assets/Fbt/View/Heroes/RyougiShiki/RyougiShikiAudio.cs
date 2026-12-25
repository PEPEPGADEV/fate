using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Curated <i>Melty Blood: Actress Again Current Code</i> sound-effect &amp; Japanese voiceover bank
    /// (Maaya Sakamoto) for Ryougi Shiki (<c>Assets/Art/Audio/Resources/Audio/RyougiShiki/</c>).
    /// Uses a unit-clock priority <see cref="VoiceChannel"/> on <see cref="UnitViews.Entry.VoiceAudio"/>
    /// so battle voice lines never overlap or cut mid-syllable.
    /// </summary>
    internal static class RyougiShikiAudio
    {
        // ── Melty Blood Combat Sound Effects ─────────────────────────────────
        public const string SfxSwingLight = "RyougiShiki/Sfx/sfx_swing_light";
        public const string SfxSwingMed = "RyougiShiki/Sfx/sfx_swing_med";
        public const string SfxKnifeThrow = "RyougiShiki/Sfx/sfx_knife_throw";
        public const string SfxKnifeWhistle = "RyougiShiki/Sfx/sfx_knife_whistle";
        public const string SfxKnifePlant = "RyougiShiki/Sfx/sfx_knife_plant";
        public const string SfxCutLight = "RyougiShiki/Sfx/sfx_cut_light";
        public const string SfxCutMed = "RyougiShiki/Sfx/sfx_cut_med";
        public const string SfxCutHeavy = "RyougiShiki/Sfx/sfx_cut_heavy";
        public const string SfxCutRip = "RyougiShiki/Sfx/sfx_cut_rip";
        public const string SfxBladeSlash = "RyougiShiki/Sfx/sfx_blade_slash";
        public const string SfxRicochetWall = "RyougiShiki/Sfx/sfx_ricochet_wall";
        public const string SfxRicochetRing = "RyougiShiki/Sfx/sfx_ricochet_ring";
        public const string SfxRicochetKnife = "RyougiShiki/Sfx/sfx_ricochet_knife";
        public const string SfxMysticShatter = "RyougiShiki/Sfx/sfx_mystic_shatter";
        public const string SfxDashWhoosh = "RyougiShiki/Sfx/sfx_dash_whoosh";
        public const string SfxBackhop = "RyougiShiki/Sfx/sfx_backhop";
        public const string SfxTossFlick = "RyougiShiki/Sfx/sfx_toss_flick";
        public const string SfxKnifePlunge = "RyougiShiki/Sfx/sfx_knife_plunge";
        public const string SfxMysticGlint = "RyougiShiki/Sfx/sfx_mystic_glint";
        public const string SfxWRefresh = "RyougiShiki/Sfx/sfx_w_refresh";
        public const string SfxLaunchBurst = "RyougiShiki/Sfx/sfx_launch_burst";
        public const string SfxLaunchSonic = "RyougiShiki/Sfx/sfx_launch_sonic";
        public const string SfxDeathLineCut = "RyougiShiki/Sfx/sfx_deathline_cut";
        public const string SfxFinisherSever = "RyougiShiki/Sfx/sfx_finisher_sever";
        public const string SfxFinisherCleave = "RyougiShiki/Sfx/sfx_finisher_cleave";
        public const string SfxMysticEyes = "RyougiShiki/Sfx/sfx_mystic_eyes";
        public const string SfxVaultGust = "RyougiShiki/Sfx/sfx_vault_gust";

        // ── Maaya Sakamoto Voice Lines (MBAACC Ryougi_B2AA*) ─────────────────
        public static readonly string[] VoiceBasic =
        {
            "RyougiShiki/Voice/vo_aa_1",       // 「ふっ」
            "RyougiShiki/Voice/vo_aa_2",       // 「ふっ……！」
            "RyougiShiki/Voice/vo_aa_3",       // 「ひゅっ……！」
        };

        public static readonly string[] VoiceQ =
        {
            "RyougiShiki/Voice/vo_q_sora",     // 「そら！」
            "RyougiShiki/Voice/vo_q_kaesuzo",  // 「返すぞ」
            "RyougiShiki/Voice/vo_q_tsurida",  // 「釣りだ」
        };

        public static readonly string[] VoiceW =
        {
            "RyougiShiki/Voice/vo_w_kiru",      // 「切る―――！」 (dash slash)
            "RyougiShiki/Voice/vo_w_tsumeruzo", // 「詰めるぞ」
            "RyougiShiki/Voice/vo_w_ha",        // 「はっ……！」
        };

        public static readonly string[] VoiceE =
        {
            "RyougiShiki/Voice/vo_e_fun",       // 「ふん」 (evade backhop)
            "RyougiShiki/Voice/vo_e_omakeda",   // 「おまけだ」
            "RyougiShiki/Voice/vo_e_yotto",     // 「よっと」
        };

        public static readonly string[] VoiceT =
        {
            "RyougiShiki/Voice/vo_t_ue",        // 「うえ！」
            "RyougiShiki/Voice/vo_t_yo",        // 「よっ……」
        };

        public static readonly string[] VoicePickup =
        {
            "RyougiShiki/Voice/vo_d_kamikiri",  // 「紙切り」
            "RyougiShiki/Voice/vo_d_ittou",     // 「一刀……！」
        };

        // R: 4-step rhythmic cadence: "Ichi!" -> "Ni no!" -> "San!" -> "Hanero!/Tobe!" -> "Kushizasu!/Jaa na!" -> "Mieta/Chokushi"
        public const string VoiceRThrust1 = "RyougiShiki/Voice/vo_r_ichi";
        public const string VoiceRThrust2 = "RyougiShiki/Voice/vo_r_nino";
        public const string VoiceRThrust3 = "RyougiShiki/Voice/vo_r_san";
        public static readonly string[] VoiceRLaunch =
        {
            "RyougiShiki/Voice/vo_r_hanero",    // 「跳ねろ！」
            "RyougiShiki/Voice/vo_r_tobe",      // 「飛べ……！」
        };
        public static readonly string[] VoiceRThrow =
        {
            "RyougiShiki/Voice/vo_r_kushizasu", // 「串刺す……！」
            "RyougiShiki/Voice/vo_r_jaana",     // 「じゃあな……！」
        };
        public static readonly string[] VoiceRFinisher =
        {
            "RyougiShiki/Voice/vo_r_shiageru",  // 「仕上げる！」
            "RyougiShiki/Voice/vo_r_sokomade",  // 「そこまで！」
            "RyougiShiki/Voice/vo_r_mieta",     // 「―――視えた」
        };

        public const float DefaultVoiceVolume = 0.88f;

        internal sealed class VoiceChannel
        {
            const float FadeSeconds = 0.035f;
            AudioClip pending;
            float gain;
            float remaining;
            int priority;

            public void Request(AudioSource source, AudioClip clip, int clipPriority, float volume, bool allowSamePriorityOverride = false)
            {
                if (source == null || clip == null) return;
                bool busy = source.isPlaying || pending != null;
                if (busy && (allowSamePriorityOverride ? clipPriority < priority : clipPriority <= priority))
                    return;

                priority = clipPriority;
                gain = volume;
                pending = clip;
                if (!source.isPlaying)
                    StartLine(source);
                else if (remaining <= 0f)
                    remaining = FadeSeconds;
            }

            public void Step(AudioSource source, float dt)
            {
                if (source == null) return;
                if (!source.isPlaying && pending == null)
                    priority = 0;

                if (pending == null || dt <= 0f || !source.isActiveAndEnabled) return;
                float before = remaining;
                remaining = Mathf.Max(0f, remaining - dt);
                if (remaining > 0f && before > 1e-5f)
                    source.volume *= remaining / before;
                else
                    StartLine(source);
            }

            void StartLine(AudioSource source)
            {
                source.Stop();
                source.clip = pending;
                source.volume = Mathf.Clamp01(GameSettings.Current.SfxVolume * gain);
                source.Play();
                pending = null;
                remaining = 0f;
            }

            public void Clear(AudioSource source)
            {
                pending = null;
                remaining = 0f;
                priority = 0;
                if (source != null && source.clip != null)
                {
                    source.Stop();
                    source.clip = null;
                }
            }
        }

        public static void PlayVoice(
            UnitViews.Entry e,
            VoiceChannel channel,
            string clipPath,
            int priority,
            float volumeScale = DefaultVoiceVolume,
            bool allowSamePriorityOverride = false)
        {
            if (e == null || string.IsNullOrEmpty(clipPath) || PhantomSounds.ShouldSuppressRealSound()) return;
            if (e.VoiceAudio != null && channel != null)
            {
                if (!e.VoiceAudio.isActiveAndEnabled) return;
                var clip = UnitViews.LoadClip(clipPath);
                if (clip == null) return;
                channel.Request(e.VoiceAudio, clip, priority, volumeScale, allowSamePriorityOverride);
            }
            else
            {
                UnitViews.PlaySound(e, clipPath, volumeScale);
            }
        }

        public static void PlaySfx(UnitViews.Entry e, string clipPath, float volumeScale = 1f)
        {
            if (e == null || string.IsNullOrEmpty(clipPath)) return;
            UnitViews.PlaySound(e, clipPath, volumeScale);
        }

        public static void PlayPositional(
            UnitViews owner,
            string clipPath,
            Vector3 worldPos,
            Unit sourceUnit,
            float volumeScale = 1f,
            float pitchScale = 1f,
            bool spatial = true)
        {
            if (owner == null || string.IsNullOrEmpty(clipPath)) return;
            float ts = sourceUnit != null ? Mathf.Max(0.1f, sourceUnit.TimeScale) : 1f;
            int uid = sourceUnit != null ? sourceUnit.Id : -1;
            owner.PlayPositionalSound(clipPath, worldPos, ts, uid, volumeScale, pitchScale: pitchScale, spatial: spatial);
        }
    }
}
