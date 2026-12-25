using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Whisper-verified ASBR sound-effect &amp; Japanese voiceover catalog for Yoshikage Kira, Killer Queen,
    /// and Sheer Heart Attack (<c>Assets/Art/Audio/Resources/Audio/Kira/</c>).
    /// Multi-character GHA cutscene tracks containing Hayato Kawajiri screaming (<c>SPL_4kwk01_1_voice</c>,
    /// <c>SPL_4kwk01_2_voice</c>, <c>KWK_S_PL_ghha_03</c>) are strictly excluded.
    /// </summary>
    internal static class KiraAudioBank
    {
        // ── Authentic ASBR Sound Effects ─────────────────────────────────────
        public const string SfxDetonatorClick = "Kira/Sfx/S_kira";               // Iconic Killer Queen bomb thumb-click
        public const string SfxStandAppear = "Kira/Sfx/S_std_appear";
        public const string SfxStandDisappear = "Kira/Sfx/S_std_disappear";
        public const string SfxStandRush = "Kira/Sfx/S_std_rush";
        public const string SfxStandVoice = "Kira/Sfx/S_std_voice";
        public const string SfxStandGuard = "Kira/Sfx/S_guard_std";
        public const string SfxStandHitS = "Kira/Sfx/S_hit_std_S";
        public const string SfxStandHitM = "Kira/Sfx/S_hit_std_M";
        public const string SfxStandHitL = "Kira/Sfx/S_hit_std_L";
        public const string SfxDoubleHit = "Kira/Sfx/S_doubleHit";
        public const string SfxStandSwing1 = "Kira/Sfx/S_std_swing01";
        public const string SfxChainImpact = "Kira/Sfx/S_hit_S";
        public const string SfxStandSwing3 = "Kira/Sfx/S_std_swing03";
        public const string SfxStandSwing5 = "Kira/Sfx/S_std_swing05";
        public const string SfxFire1 = "Kira/Sfx/S_fire1";
        public const string SfxFire2 = "Kira/Sfx/S_fire2";
        public const string SfxFire3 = "Kira/Sfx/S_fire3";
        public const string SfxFire4 = "Kira/Sfx/S_fire4";
        public const string SfxFireHit = "Kira/Sfx/S_fireHit";
        public const string SfxShockwaveM = "Kira/Sfx/S_hit_wav_M";
        public const string SfxShockwaveL = "Kira/Sfx/S_hit_wav_L";
        public const string SfxGroundHit = "Kira/Sfx/S_groundHit";
        public const string SfxCoinFlick = "Kira/Sfx/S_steelball_hit_S";
        public const string SfxCoinRicochet = "Kira/Sfx/S_steelball_hit_L";
        public const string SfxCoinLand = "Kira/Sfx/S_metalfall_M";
        public const string SfxCoinAlert = "Kira/Sfx/S_flash1";
        public const string SfxBubbleSpawn = "Kira/Sfx/S_8jski_bubble1";
        public const string SfxBubbleFloat = "Kira/Sfx/S_8jski_bubble2";
        public const string SfxBubbleLaunch = "Kira/Sfx/S_8jski_bubble3";
        public const string SfxBubblePop = "Kira/Sfx/S_8jski_bubble_pop";
        public const string SfxSpark1 = "Kira/Sfx/S_spark1";
        public const string SfxSpark2 = "Kira/Sfx/S_spark2";
        public const string SfxWind = "Kira/Sfx/S_skill_wind";
        public const string SfxTimeSkip = "Kira/Sfx/S_timeskip";
        public const string SfxSuperHha = "Kira/Sfx/SPL_4kir01_0_se";
        public const string SfxBtdTrigger = "Kira/Sfx/SPL_4kwk01_0_se";
        public const string SfxBtdCataclysm = "Kira/Sfx/SPL_4kwk01_1_se";
        public const string SfxBtdCutSe = "Kira/Sfx/BtdCutSe";
        public const string SfxBtdMainSe = "Kira/Sfx/BtdMainSe";

        public static readonly string[] BasicSwingSfx =
        {
            "Kira/Sfx/S_std_swing02",
            "Kira/Sfx/S_std_swing04",
            SfxStandSwing1,
        };

        public static readonly string[] StandHitSfx =
        {
            SfxStandHitS,
            SfxStandHitM,
            SfxStandHitL,
        };

        public static readonly string[] FireExplosionSfx =
        {
            SfxFire1,
            SfxFire2,
            SfxFire3,
            SfxFire4,
        };

        // ── Whisper-Verified Yoshikage Kira Voice Lines (ZERO Hayato!) ──────

        // Basic / Stand summon & recall
        public static readonly string[] BasicAttackVoices =
        {
            "Kira/Voice/Combat/S_PL_atkGS_01",
            "Kira/Voice/Combat/S_PL_atkGM_01",
            "Kira/Voice/Combat/S_PL_atkGL_01",
        };
        public const string VoiceKillerQueen1 = "Kira/Voice/Combat/S_PL_styleOn_01";   // 1.20s: "キラークイーン!"
        public const string VoiceKillerQueen2 = "Kira/Voice/Combat/S_PL_skill_14";     // 2.00s: "キラークイーン!"
        public const string VoiceRecall1 = "Kira/Voice/Combat/S_PL_styleOff_01";       // 0.50s: "戻れ"
        public const string VoiceRecall2 = "Kira/Voice/Combat/S_PL_styleOff_02";       // 1.00s: "戻ってこい"
        public const string VoiceRelease = "Kira/Voice/Combat/S_PL_original_02";       // 0.50s: "解除!"

        // Q — First Bomb: Transmutation Touch
        public static readonly string[] VoiceQTouch =
        {
            "Kira/Voice/Combat/S_PL_skill_07",      // 2.00s: "第一の爆弾!" (First Bomb!)
            "Kira/Voice/Combat/S_PL_skill_01",      // 2.42s: "何であろうと爆弾に変える" (Anything becomes a bomb)
            "Kira/Voice/Combat/S_PL_skill_02",      // 2.00s: "キラークイーンの特殊能力"
        };

        // W — 100-Yen Coin Toss
        public static readonly string[] VoiceWCoinToss =
        {
            "Kira/Voice/Combat/S_PL_throwA_01",     // 0.60s: "ふん!" (Crisp flick grunt)
            "Kira/Voice/Combat/S_PL_throwC_01",     // 1.00s: "甘いな!" (Too naive!)
            "Kira/Voice/Combat/KWK_S_PL_skill_15",  // 2.00s: "小石を爆弾に変えた"
        };
        // E — Stray Cat: Air Bomb
        public static readonly string[] VoiceEBubble =
        {
            "Kira/Voice/Combat/KWK_S_PL_skill_09",  // 1.00s: "空気弾!" (Air Bomb!)
            "Kira/Voice/Combat/KWK_S_PL_skill_18",  // 2.00s: "いいぞ、ストレイ・キャット!"
            "Kira/Voice/Combat/KWK_S_PL_skill_17",  // 2.00s: "空気弾のクッション"
        };
        public const string VoiceEBubbleFire = "Kira/Voice/Combat/KWK_S_PL_skill_10";  // 0.50s: "発射!" (Fire!)

        // D — Vector Switch Detonator
        public static readonly string[] VoiceDDetonate =
        {
            "Kira/Voice/Combat/KWK_S_PL_skill_16",  // 1.14s: "スイッチ・オン!" (Switch ON!)
            "Kira/Voice/Combat/S_PL_skill_04",      // 1.40s: "よし、爆破!" (Good, detonate!)
            "Kira/Voice/Combat/S_PL_skill_09",      // 1.00s: "吹き飛ばしてやる!" (I'll blow you away!)
            "Kira/Voice/Combat/KWK_S_PL_skill_01",  // 1.00s: "吹っ飛ばす!"
        };

        // F — Second Bomb: Sheer Heart Attack
        public const string VoiceFShaDeploy1 = "Kira/Voice/Combat/S_PL_ghha_01";       // 1.70s: "シアーハートアタック!"
        public const string VoiceFShaDeploy2 = "Kira/Voice/Combat/S_PL_ghha_08";       // 2.44s: "狙った標的は必ず仕留める"
        public const string VoiceFShaKocchi1 = "Kira/Voice/Combat/S_PL_ghha_02";       // 2.00s: "こっちを見ろ!" (Kocchi wo miro!)
        public const string VoiceFHeavyHand = "Kira/Voice/Combat/S_PL_skill_18";       // 2.00s: "重てぇ!"

        // R — Killer Queen Stand Rush & Explosive Palm Finisher
        public const string VoiceRStandRush = "Kira/Voice/Combat/S_PL_styleOn_01";     // 1.20s: "キラークイーン!" (Killer Queen!)
        public const string VoiceRFinisher = "Kira/Voice/Combat/KWK_S_PL_skill_01";    // 1.00s: "吹っ飛ばす!" (I'll blow you away!)

        // T — First Bomb: Execution (3 slow juicy manual detonations using real ASBR explosions!)
        public static readonly string[] Detonations =
        {
            "Kira/Sfx/T_Detonation_1",
            "Kira/Sfx/T_Detonation_2",
            "Kira/Sfx/T_Detonation_3",
        };
        public const string VoiceTSuperStart = "Kira/Voice/Combat/S_PL_hha_01";        // 2.14s: "木っ端微塵に消し飛ばしてやる!"

        // G — Third Bomb: Bites the Dust (100% pure Kosaku/Kira lines, ZERO Hayato!)
        public const string VoiceGBtdImplant = "Kira/Voice/Combat/KWK_S_PL_ghha_04";   // 1.37s: "第三の爆弾!" (The Third Bomb!)
        public const string VoiceGBtdActivate = "Kira/Voice/Combat/KWK_S_PL_original_05"; // 3.06s: "バイツァ・ダスト、作動するんだ!"
        public const string VoiceGBtdName = "Kira/Voice/Combat/KWK_S_PL_ghha_01";      // 1.28s: "バイツァ・ダスト!"
        public const string VoiceBtdCut = "Kira/Voice/Combat/BtdCutVoice";             // 2.55s: 1.0x synced Scene 1 -> Eye cut-in voice (ZERO Hayato!)
        public const string VoiceBtdMain = "Kira/Voice/Combat/BtdMainVoice";           // 15.64s: 1.0x synced ASBR atk+atk_e voice (ZERO Hayato!)
        public const string MusicKiraTheme = "Kira/kira_theme_asbr";

        public const float DefaultVoiceVolume = 0.96f;

        static int Priority(string path) => path switch
        {
            VoiceGBtdActivate or VoiceGBtdName => 5,
            VoiceRStandRush or VoiceRFinisher or VoiceTSuperStart => 4,
            VoiceGBtdImplant or VoiceFShaDeploy1 or VoiceFShaDeploy2 or VoiceFShaKocchi1 => 3,
            _ when System.Array.IndexOf(VoiceQTouch, path) >= 0
                || System.Array.IndexOf(VoiceDDetonate, path) >= 0 => 2,
            _ => 1,
        };

        // One channel per hero. A superseded callout fades out on the unit clock.
        internal sealed class VoiceChannel
        {
            const float FadeSeconds = 0.045f;
            AudioClip pending;
            float gain;
            float remaining;
            int priority;

            public void Request(AudioSource source, AudioClip clip, string path, float volume)
            {
                int next = Priority(path);
                bool busy = source.isPlaying || pending != null;
                if (busy && next <= priority) return;
                priority = next;
                gain = volume;
                pending = clip;
                if (!source.isPlaying)
                    StartLine(source);
                else if (remaining <= 0f)
                    remaining = FadeSeconds;
            }

            public void Step(AudioSource source, float dt)
            {
                if (pending == null || dt <= 0f || source == null || !source.isActiveAndEnabled) return;
                float before = remaining;
                remaining = Mathf.Max(0f, remaining - dt);
                if (remaining > 0f)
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

            public void Cancel(AudioSource source, AudioClip clip)
            {
                if (clip == null || source == null) return;
                if (pending == clip || (pending == null && source.clip == clip))
                    Clear(source);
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

        public static void PlayVoice(UnitViews.Entry e, string clipPath, float volumeScale = DefaultVoiceVolume)
        {
            if (e == null || string.IsNullOrEmpty(clipPath)) return;
            if (e.VoiceAudio != null)
            {
                if (!e.VoiceAudio.isActiveAndEnabled || PhantomSounds.ShouldSuppressRealSound()) return;
                var clip = UnitViews.LoadClip(clipPath);
                if (clip == null) return;
                if (e.LoadoutView is KiraLoadoutView view)
                    view.Voice.Request(e.VoiceAudio, clip, clipPath, volumeScale);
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
