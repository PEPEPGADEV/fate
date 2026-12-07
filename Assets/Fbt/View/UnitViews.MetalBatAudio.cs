using Fbt.Core;
using Fbt.Net;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        // Metal Bat Japanese Voice Lines (CV: Wataru Hatano, Assets/Art/Audio/Resources/Audio/MetalBat/Voice/)
        const string MbVoAtkOrya = "MetalBat/Voice/mb_vo_atk_01_orya";
        const string MbVoAtkFun = "MetalBat/Voice/mb_vo_atk_02_fun";
        const string MbVoAtkSora = "MetalBat/Voice/mb_vo_atk_03_sora";
        const string MbVoAtkYa = "MetalBat/Voice/mb_vo_atk_04_ya";
        const string MbVoAtkFu = "MetalBat/Voice/mb_vo_atk_05_fu";
        const string MbVoAtkHaa = "MetalBat/Voice/mb_vo_atk_06_haa";

        const string MbVoQKoreWaDouDa = "MetalBat/Voice/mb_vo_q_kore_wa_dou_da";
        const string MbVoQButtobe = "MetalBat/Voice/mb_vo_q_buttobe";
        const string MbVoQButtobasuZo = "MetalBat/Voice/mb_vo_q_buttobasu_zo";
        const string MbVoWYotto = "MetalBat/Voice/mb_vo_w_yotto";
        const string MbVoWHo = "MetalBat/Voice/mb_vo_w_ho";
        const string MbVoWKouIuNo = "MetalBat/Voice/mb_vo_w_kou_iu_no_wa_dou_da";
        const string MbVoEIkuZe = "MetalBat/Voice/mb_vo_e_iku_ze";
        const string MbVoEMateYoKora = "MetalBat/Voice/mb_vo_e_mate_yo_kora";
        const string MbVoFYabanTornado = "MetalBat/Voice/mb_vo_f_yaban_tornado";
        const string MbVoFDondon = "MetalBat/Voice/mb_vo_f_dondon_kakatte_koi";
        const string MbVoRButtsubusu = "MetalBat/Voice/mb_vo_r_buttsubusu";
        const string MbVoRHaaKuishibare = "MetalBat/Voice/mb_vo_r_haa_kuishibare";
        const string MbVoDKiaiHairuZe = "MetalBat/Voice/mb_vo_d_kiai_hairu_ze";
        const string MbVoT2TemeeNoDeruMaku = "MetalBat/Voice/mb_vo_t2_temee_no_deru_maku";
        const string MbVoGNaguruShika = "MetalBat/Voice/mb_vo_g_naguru_shika_dekinee";
        const string MbVoRelicYaki = "MetalBat/Voice/mb_vo_relic_yaki_irenaoshite";

        const string MbVoLowNigennaOi = "MetalBat/Voice/mb_vo_low_nigenna_oi";
        const string MbVoLowOraOraa = "MetalBat/Voice/mb_vo_low_ora_oraa";
        const string MbVoLowKuraiYagare = "MetalBat/Voice/mb_vo_low_kurai_yagare";
        const string MbVoLowButtsubushiteYaruZe = "MetalBat/Voice/mb_vo_low_buttsubushite_yaru_ze";
        const string MbVoLowKiaiIrenaosa = "MetalBat/Voice/mb_vo_low_kiai_irenaosanee";
        const string MbVoLowOraaKiaiIrete = "MetalBat/Voice/mb_vo_low_oraa_kiai_irete";
        const string MbVoLowKanarazuButtobasu = "MetalBat/Voice/mb_vo_low_kanarazu_buttobasu";
        const string MbVoUndyingYararetara = "MetalBat/Voice/mb_vo_undying_yararetara_yarikaesu";
        const string MbVoUndyingNameten = "MetalBat/Voice/mb_vo_undying_nameten_ja_nee_zo";
        const string MbVoUndyingNamennaaa = "MetalBat/Voice/mb_vo_undying_namennaaa";
        const string MbVoLowChoushiKoiten = "MetalBat/Voice/mb_vo_low_choushi_koiten_ja_nee";
        const string MbVoLowIikagenNi = "MetalBat/Voice/mb_vo_low_iikagen_ni_shitoke";
        const string MbVoLowTemeeGaYatta = "MetalBat/Voice/mb_vo_low_temee_ga_yatta_no_ka";
        const string MbVoT1KenkaUtten = "MetalBat/Voice/mb_vo_t1_kenka_utten_no_ka";
        const string MbVoT1OreGaAite = "MetalBat/Voice/mb_vo_t1_ore_ga_aite_shite_yaru";
        const string MbVoT1Otoshimae = "MetalBat/Voice/mb_vo_t1_otoshimae_tsukero";

        const string MbVoHurtGuGrit = "MetalBat/Voice/mb_vo_hurt_gu_grit";
        const string MbVoHurtGuaaa = "MetalBat/Voice/mb_vo_hurt_guaaa_death";
        const string MbVoHurtUwaaa = "MetalBat/Voice/mb_vo_hurt_uwaaa_death";
        const string MbVoHurtChiTsk = "MetalBat/Voice/mb_vo_hurt_chi_tsk";
        const string MbVoDeathKorya = "MetalBat/Voice/mb_vo_death_korya_dou_sukka";

        // Normal HP (>= 50% HP) voice pools: cocky, snappy, upbeat brawler.
        static readonly string[] MbVoAttackNormal = { MbVoAtkOrya, MbVoAtkFun, MbVoAtkYa, MbVoAtkFu };
        static readonly string[] MbVoQNormal = { MbVoAtkOrya, MbVoAtkSora, MbVoAtkYa, MbVoAtkHaa, MbVoQKoreWaDouDa };
        static readonly string[] MbVoQBoostNormal = { MbVoQButtobe, MbVoQButtobasuZo };
        static readonly string[] MbVoWNormal = { MbVoWYotto, MbVoWHo, MbVoWYotto, MbVoWKouIuNo };
        static readonly string[] MbVoENormal = { MbVoEIkuZe, MbVoEMateYoKora };
        static readonly string[] MbVoFNormal = { MbVoFYabanTornado, MbVoFYabanTornado, MbVoFDondon };
        static readonly string[] MbVoRNormal = { MbVoRButtsubusu, MbVoRHaaKuishibare };
        static readonly string[] MbVoHeavyBallNormal = { MbVoQKoreWaDouDa, MbVoWKouIuNo };
        static readonly string[] MbVoCatchRevNormal = { MbVoLowNigennaOi, MbVoEMateYoKora };
        static readonly string[] MbVoCatchSlamNormal = { MbVoT2TemeeNoDeruMaku, MbVoRButtsubusu };
        static readonly string[] MbVoDeflectNormal = { MbVoHurtChiTsk, MbVoAtkFun };
        static readonly string[] MbVoDeathNormal = { MbVoDeathKorya, MbVoHurtGuaaa };

        // Low HP (< 50% HP or Undying) voice pools: furious, ragged, unhinged Fighting Spirit!
        static readonly string[] MbVoAttackLow = { MbVoAtkSora, MbVoAtkHaa, MbVoLowOraOraa };
        static readonly string[] MbVoQLow = { MbVoQButtobasuZo, MbVoLowKuraiYagare, MbVoAtkHaa, MbVoLowOraOraa };
        static readonly string[] MbVoQBoostLow = { MbVoLowButtsubushiteYaruZe, MbVoQButtobe };
        static readonly string[] MbVoWLow = { MbVoAtkSora, MbVoQKoreWaDouDa, MbVoWHo };
        static readonly string[] MbVoELow = { MbVoLowNigennaOi, MbVoLowTemeeGaYatta };
        static readonly string[] MbVoFLow = { MbVoFYabanTornado, MbVoLowOraaKiaiIrete };
        static readonly string[] MbVoRLow = { MbVoLowButtsubushiteYaruZe, MbVoLowKuraiYagare };
        static readonly string[] MbVoHeavyBallLow = { MbVoRHaaKuishibare, MbVoLowIikagenNi };
        static readonly string[] MbVoSpiritSurgeLow = { MbVoLowKiaiIrenaosa, MbVoLowChoushiKoiten };
        static readonly string[] MbVoLowHpTrigger = { MbVoHurtChiTsk, MbVoLowKiaiIrenaosa, MbVoLowChoushiKoiten };
        static readonly string[] MbVoCatchRevLow = { MbVoT2TemeeNoDeruMaku, MbVoLowChoushiKoiten };
        static readonly string[] MbVoCatchSlamLow = { MbVoLowButtsubushiteYaruZe, MbVoLowKuraiYagare };
        static readonly string[] MbVoDeflectLow = { MbVoHurtGuGrit, MbVoAtkHaa };
        static readonly string[] MbVoDeathLow = { MbVoHurtGuaaa, MbVoHurtUwaaa };

        static readonly string[] MbVoUndyingProc = { MbVoUndyingYararetara, MbVoUndyingNameten, MbVoUndyingNamennaaa };
        static readonly string[] MbVoT1Stance = { MbVoT1KenkaUtten, MbVoT1OreGaAite };
        static readonly string[] MbVoT1CounterProc = { MbVoT1Otoshimae, MbVoUndyingYararetara };
        static readonly string[] MbVoT1Slam = { MbVoLowKanarazuButtobasu, MbVoLowButtsubushiteYaruZe };
        static readonly string[] MbVoGBerserkScreams =
        {
            MbVoLowOraOraa,
            MbVoUndyingNamennaaa,
            MbVoLowKuraiYagare,
            MbVoRButtsubusu,
            MbVoRHaaKuishibare,
            MbVoLowOraOraa,
            MbVoLowButtsubushiteYaruZe,
        };

        // Metal Bat Combat SFX (Assets/Art/Audio/Resources/Audio/MetalBat/Sfx/)
        const string MbSfxSwingLight = "MetalBat/Sfx/mb_sfx_swing_light";
        const string MbSfxSwingHomeRun = "MetalBat/Sfx/mb_sfx_swing_homerun";
        const string MbSfxSwingWhip = "MetalBat/Sfx/mb_sfx_swing_whip";
        const string MbSfxSwingUppercut = "MetalBat/Sfx/mb_sfx_swing_uppercut";
        const string MbSfxTossFlick = "MetalBat/Sfx/mb_sfx_toss_flick";
        const string MbSfxPropClack = "MetalBat/Sfx/mb_sfx_prop_clack";
        const string MbSfxBatPing1 = "MetalBat/Sfx/mb_sfx_bat_ping_1";
        const string MbSfxBatPing2 = "MetalBat/Sfx/mb_sfx_bat_ping_2";
        const string MbSfxBatPingEpic = "MetalBat/Sfx/mb_sfx_bat_ping_epic";
        const string MbSfxBatPingTap = "MetalBat/Sfx/mb_sfx_bat_ping_tap";
        const string MbSfxBatPang = "MetalBat/Sfx/mb_sfx_bat_pang";
        const string MbSfxHitThwack = "MetalBat/Sfx/mb_sfx_hit_thwack";
        const string MbSfxHitSmash = "MetalBat/Sfx/mb_sfx_hit_smash";
        const string MbSfxHitCrunch = "MetalBat/Sfx/mb_sfx_hit_crunch";
        const string MbSfxHitHeavy = "MetalBat/Sfx/mb_sfx_hit_heavy";
        const string MbSfxHitBarrage1 = "MetalBat/Sfx/mb_sfx_hit_barrage_1";
        const string MbSfxHitBarrage2 = "MetalBat/Sfx/mb_sfx_hit_barrage_2";
        const string MbSfxDeflect1 = "MetalBat/Sfx/mb_sfx_deflect_1";
        const string MbSfxDeflect2 = "MetalBat/Sfx/mb_sfx_deflect_2";
        const string MbSfxDashWind = "MetalBat/Sfx/mb_sfx_dash_wind";
        const string MbSfxBlink = "MetalBat/Sfx/mb_sfx_blink";
        const string MbSfxTornadoLoop = "MetalBat/Sfx/mb_sfx_tornado_loop";
        const string MbSfxSlamR = "MetalBat/Sfx/mb_sfx_slam_r";
        const string MbSfxSlamT = "MetalBat/Sfx/mb_sfx_slam_t";
        const string MbSfxSlamGrand = "MetalBat/Sfx/mb_sfx_slam_grand";
        const string MbSfxGrandBell = "MetalBat/Sfx/mb_sfx_grand_bell";
        const string MbSfxSubbass = "MetalBat/Sfx/mb_sfx_subbass";
        const string MbSfxWallCrash = "MetalBat/Sfx/mb_sfx_wall_crash";
        const string MbSfxPropShatter = "MetalBat/Sfx/mb_sfx_prop_shatter";
        const string MbSfxAuraIgnite = "MetalBat/Sfx/mb_sfx_aura_ignite";
        const string MbSfxSuperReveal = "MetalBat/Sfx/mb_sfx_super_reveal";
        const string MbSfxBloodyKill = "MetalBat/Sfx/mb_sfx_bloody_kill";
        const string MbSfxBatTonk = "MetalBat/Sfx/mb_sfx_bat_tonk";
        const string MbSfxSlamCrash = "MetalBat/Sfx/mb_sfx_slam_crash";

        static readonly string[] MbSfxTornadoHitBody = { MbSfxHitCrunch, MbSfxHitBarrage1, MbSfxHitHeavy };
        static readonly string[] MbSfxTornadoHitMetal = { MbSfxBatPang, MbSfxBatPing1, MbSfxBatPing2 };

        const string MbComboMusic = "MetalBat/metal_bat_G_ost";
        const float MbComboMusicFadeOutSeconds = 0.45f;
        const float MbSpiritLineCooldownSeconds = 10.0f;
        const float MbLowHpLineCooldownSeconds = 12.0f;
        const float MbVoiceGain = 0.85f;
        const float MbSfxGain = 0.68f;
        const int MbComboClangVoices = 4;

        sealed partial class MetalBatLoadoutView
        {
            public bool IsComboMusicActive => Audio != null && (Audio.ComboMusicPlaying || Audio.ComboMusicFadeRemaining > 0f);
        }

        sealed class MetalBatAudioState
        {
            public GameObject Sfx3DHost;
            public AudioLowPassFilter Sfx3DLowPass;
            public AudioSource Voice3D, SpinLoop3D, ComboVoice2D, ComboSfx2D;
            public AudioSource[] ComboClang2D, ComboClang3D;
            public float[] ComboClang3DPitchScale;
            public int NextClang2D, NextClang3D;
            public int VoicePriority;
            public string LastVoiceClip;
            public float SpiritLineCooldown, LowHpLineCooldown;
            public float ComboScreamTimer;
            public int ComboScreamIndex;
            public bool PrevAlive, PrevPumpedUp, PrevLowHp;
            public bool WasCastingCombo, WasComboActive;
            public bool ComboMusicPlaying;
            public int ComboMusicRound = -1;
            public float ComboMusicFadeRemaining;
            public int TornadoTickIndex;
        }

        static bool IsMetalBatLowHp(Unit unit) => MetalBatTUnbroken.IsLowHpConditionMet(unit);

        static void PrewarmMetalBatAudio()
        {
            LoadClip(MbComboMusic, defaultIkkiFolder: false);
            LoadClip(MbSfxTornadoLoop, defaultIkkiFolder: false);
            LoadClip(MbSfxBatTonk, defaultIkkiFolder: false);
            LoadClip(MbSfxBatPing2, defaultIkkiFolder: false);
            LoadClip(MbSfxBatPang, defaultIkkiFolder: false);
            LoadClip(MbSfxSlamCrash, defaultIkkiFolder: false);
            LoadClip(MbSfxSlamGrand, defaultIkkiFolder: false);
        }

        static MetalBatAudioState EnsureMetalBatAudio(MetalBatLoadoutView lv) => lv.Audio ??= new MetalBatAudioState();

        // Voice3D reuses the pre-created child "Audio" voice source so AudioLowPassFilter applies without runtime AddComponent warnings.
        static AudioSource EnsureMetalBatVoice3D(Entry e, MetalBatAudioState st) =>
            st.Voice3D != null ? st.Voice3D : (e?.VoiceAudio != null ? st.Voice3D = ConfigureAudioSource(e.VoiceAudio, spatial: true) : null);

        // Pre-creates all extra 3D sources + AudioLowPassFilter on an inactive child GO to avoid Unity 6 filter warnings.
        static void EnsureMetalBatSfx3DHost(Entry e, MetalBatAudioState st)
        {
            if (st.Sfx3DHost != null || e?.Transform == null) return;
            var go = new GameObject("MetalBatAudio");
            go.SetActive(false);
            go.transform.SetParent(e.Transform, false);
            var spin = AddAudioSource(go, spatial: true);
            spin.loop = true;
            var pool = new AudioSource[MbComboClangVoices];
            st.ComboClang3DPitchScale = new float[MbComboClangVoices];
            for (int i = 0; i < pool.Length; i++)
            {
                pool[i] = AddAudioSource(go, spatial: true);
                st.ComboClang3DPitchScale[i] = 1f;
            }
            var lp = go.AddComponent<AudioLowPassFilter>();
            lp.cutoffFrequency = 22000f;
            lp.lowpassResonanceQ = 1.15f;
            lp.enabled = false;
            go.SetActive(true);
            st.Sfx3DHost = go;
            st.Sfx3DLowPass = lp;
            st.SpinLoop3D = spin;
            st.ComboClang3D = pool;
        }

        static AudioSource EnsureMetalBatSpinLoop3D(Entry e, MetalBatAudioState st)
        {
            if (st.SpinLoop3D == null) EnsureMetalBatSfx3DHost(e, st);
            return st.SpinLoop3D;
        }

        static AudioSource EnsureMetalBatComboVoice2D(Entry e, MetalBatAudioState st) =>
            st.ComboVoice2D != null ? st.ComboVoice2D : (e?.Transform != null ? st.ComboVoice2D = AddAudioSource(e.Transform.gameObject, spatial: false) : null);

        static AudioSource EnsureMetalBatComboSfx2D(Entry e, MetalBatAudioState st) =>
            st.ComboSfx2D != null ? st.ComboSfx2D : (e?.Transform != null ? st.ComboSfx2D = AddAudioSource(e.Transform.gameObject, spatial: false) : null);

        static AudioSource[] EnsureMetalBatComboClang2D(Entry e, MetalBatAudioState st)
        {
            if (st.ComboClang2D != null) return st.ComboClang2D;
            if (e?.Transform == null) return null;
            var pool = new AudioSource[MbComboClangVoices];
            for (int i = 0; i < pool.Length; i++)
                pool[i] = AddAudioSource(e.Transform.gameObject, spatial: false);
            return st.ComboClang2D = pool;
        }

        static AudioSource[] EnsureMetalBatComboClang3D(Entry e, MetalBatAudioState st)
        {
            if (st.ComboClang3D == null) EnsureMetalBatSfx3DHost(e, st);
            return st.ComboClang3D;
        }

        static void StopMetalBatComboClangs(MetalBatAudioState st)
        {
            if (st == null) return;
            if (st.ComboClang2D != null)
                for (int i = 0; i < st.ComboClang2D.Length; i++)
                    if (st.ComboClang2D[i] != null && st.ComboClang2D[i].isPlaying) st.ComboClang2D[i].Stop();
            if (st.ComboClang3D != null)
                for (int i = 0; i < st.ComboClang3D.Length; i++)
                    if (st.ComboClang3D[i] != null && st.ComboClang3D[i].isPlaying) st.ComboClang3D[i].Stop();
        }

        static void StopMetalBatVoice(MetalBatAudioState st)
        {
            if (st == null) return;
            if (st.Voice3D != null) st.Voice3D.Stop();
            if (st.ComboVoice2D != null) st.ComboVoice2D.Stop();
            st.VoicePriority = 0;
        }

        static void StopMetalBatSpinLoop(MetalBatAudioState st)
        {
            if (st?.SpinLoop3D != null && st.SpinLoop3D.isPlaying) st.SpinLoop3D.Stop();
        }

        static void StopMetalBatComboMusic(Entry e, MetalBatAudioState st)
        {
            if (e?.ComboMusic != null) e.ComboMusic.Stop();
            if (st != null)
            {
                st.ComboMusicPlaying = false;
                st.ComboMusicRound = -1;
                st.ComboMusicFadeRemaining = 0f;
            }
        }

        static void PauseMetalBatAudio(MetalBatLoadoutView lv, bool paused)
        {
            var st = lv?.Audio;
            if (st == null) return;
            PauseSource(st.Voice3D, paused);
            PauseSource(st.SpinLoop3D, paused);
            PauseSource(st.ComboVoice2D, paused);
            PauseSource(st.ComboSfx2D, paused);
            if (st.ComboClang2D != null)
                for (int i = 0; i < st.ComboClang2D.Length; i++) PauseSource(st.ComboClang2D[i], paused);
            if (st.ComboClang3D != null)
                for (int i = 0; i < st.ComboClang3D.Length; i++) PauseSource(st.ComboClang3D[i], paused);
        }

        static void MarkMetalBatAudioSeen(MetalBatLoadoutView lv, Unit unit, Entry e, bool resetActive)
        {
            if (lv == null) return;
            var st = EnsureMetalBatAudio(lv);
            var d = MetalBatD.Of(unit);
            st.PrevAlive = unit != null && unit.IsAlive;
            st.PrevPumpedUp = unit != null && unit.IsAlive && d != null && d.IsPumpedUp(unit);
            st.PrevLowHp = unit != null && unit.IsAlive && IsMetalBatLowHp(unit);
            if (unit == null || !unit.IsAlive)
            {
                StopMetalBatVoice(st);
                StopMetalBatSpinLoop(st);
                st.ComboScreamTimer = 0f;
                st.ComboScreamIndex = 0;
            }
            if (resetActive || unit == null)
            {
                StopMetalBatSpinLoop(st);
                StopMetalBatComboClangs(st);
                StopMetalBatComboMusic(e, st);
                st.WasCastingCombo = false;
                st.WasComboActive = false;
                st.ComboScreamTimer = 0f;
                st.ComboScreamIndex = 0;
            }
        }

        static void CleanupMetalBatAudio(Entry e, MetalBatLoadoutView lv)
        {
            if (lv?.Audio == null) return;
            StopMetalBatSpinLoop(lv.Audio);
            StopMetalBatComboClangs(lv.Audio);
            StopMetalBatComboMusic(e, lv.Audio);
            if (lv.Audio.Voice3D != null) { lv.Audio.Voice3D.Stop(); lv.Audio.Voice3D = null; }
            if (lv.Audio.Sfx3DHost != null) { Destroy(lv.Audio.Sfx3DHost); lv.Audio.Sfx3DHost = null; }
            lv.Audio.Sfx3DLowPass = null;
            lv.Audio.SpinLoop3D = null;
            lv.Audio.ComboClang3D = null;
            if (lv.Audio.ComboVoice2D != null) { lv.Audio.ComboVoice2D.Stop(); Destroy(lv.Audio.ComboVoice2D); lv.Audio.ComboVoice2D = null; }
            if (lv.Audio.ComboSfx2D != null) { lv.Audio.ComboSfx2D.Stop(); Destroy(lv.Audio.ComboSfx2D); lv.Audio.ComboSfx2D = null; }
            if (lv.Audio.ComboClang2D != null)
            {
                for (int i = 0; i < lv.Audio.ComboClang2D.Length; i++)
                    if (lv.Audio.ComboClang2D[i] != null) { lv.Audio.ComboClang2D[i].Stop(); Destroy(lv.Audio.ComboClang2D[i]); }
                lv.Audio.ComboClang2D = null;
            }
            lv.Audio.ComboClang3DPitchScale = null;
            lv.Audio = null;
        }

        static string PickMetalBatVoice(MetalBatAudioState st, string[] pool)
        {
            if (pool == null || pool.Length == 0) return null;
            if (pool.Length == 1) return pool[0];
            int idx = Random.Range(0, pool.Length);
            if (pool[idx] == st.LastVoiceClip) idx = (idx + 1 + Random.Range(0, pool.Length - 1)) % pool.Length;
            return pool[idx];
        }

        bool IsMetalBatComboLocalParticipant(Unit caster, MetalBatCombo gc)
        {
            var viewer = boundClient != null && boundClient.OwnUnitId >= 0
                ? boundClient.World?.GetUnit(boundClient.OwnUnitId)
                : null;
            return viewer != null && caster != null && gc != null
                && (viewer.Id == caster.Id || gc.IsVictimCameraActive(viewer.Id));
        }

        bool PlayMetalBatVoice(Entry e, MetalBatLoadoutView lv, Unit unit, string clipPath, int priority, bool onlyIfSilent = false, bool use2D = false) =>
            PlayMetalBatVoice(e, lv, unit, clipPath, priority, out _, onlyIfSilent, use2D);

        bool PlayMetalBatVoice(Entry e, MetalBatLoadoutView lv, Unit unit, string clipPath, int priority, out float clipLength, bool onlyIfSilent = false, bool use2D = false)
        {
            clipLength = 0f;
            if (string.IsNullOrEmpty(clipPath) || e == null || lv == null) return false;
            var st = EnsureMetalBatAudio(lv);
            var src = use2D ? EnsureMetalBatComboVoice2D(e, st) : EnsureMetalBatVoice3D(e, st);
            if (src == null || !src.isActiveAndEnabled) return false;

            bool playing = (st.Voice3D != null && st.Voice3D.isPlaying) || (st.ComboVoice2D != null && st.ComboVoice2D.isPlaying);
            if (playing) { if (onlyIfSilent || priority < st.VoicePriority) return false; }
            else st.VoicePriority = 0;

            var clip = LoadClip(clipPath, defaultIkkiFolder: false);
            if (clip == null) return false;
            if (st.Voice3D != null && st.Voice3D.isPlaying) st.Voice3D.Stop();
            if (st.ComboVoice2D != null && st.ComboVoice2D.isPlaying) st.ComboVoice2D.Stop();

            src.clip = clip;
            src.volume = GameSettings.Current.SfxVolume * MbVoiceGain;
            src.pitch = use2D ? 1f : ViewClock.EffectiveAudioPitch(unit?.TimeScale ?? 1f);
            src.Play();
            if (wasWorldPaused) src.Pause();
            st.VoicePriority = priority;
            st.LastVoiceClip = clipPath;
            clipLength = clip.length;
            return true;
        }

        bool PlayMetalBatVoicePool(Entry e, MetalBatLoadoutView lv, Unit unit, string[] pool, int priority, bool onlyIfSilent = false, float chance = 1f, bool use2D = false)
        {
            if (lv == null || pool == null || pool.Length == 0 || (chance < 1f && Random.value > chance)) return false;
            string clip = PickMetalBatVoice(EnsureMetalBatAudio(lv), pool);
            return clip != null && PlayMetalBatVoice(e, lv, unit, clip, priority, onlyIfSilent, use2D);
        }

        bool PlayMetalBatHpVoice(Entry e, MetalBatLoadoutView lv, Unit unit, string[] normalPool, string[] lowHpPool, int priority, bool onlyIfSilent = false, float chance = 1f, bool use2D = false) =>
            PlayMetalBatVoicePool(e, lv, unit, IsMetalBatLowHp(unit) ? lowHpPool : normalPool, priority, onlyIfSilent, chance, use2D);

        void PlayMetalBatSfx(Entry e, string clipPath, float volumeScale = 1f) =>
            PlaySound(e, clipPath, volumeScale * MbSfxGain);

        void PlayMetalBatComboSfx2D(Entry e, MetalBatLoadoutView lv, string clipPath, float volumeScale = 1f)
        {
            if (string.IsNullOrEmpty(clipPath) || e == null || lv == null) return;
            var src = EnsureMetalBatComboSfx2D(e, EnsureMetalBatAudio(lv));
            if (src == null || !src.isActiveAndEnabled) return;
            var clip = LoadClip(clipPath, defaultIkkiFolder: false);
            if (clip == null) return;
            src.volume = GameSettings.Current.SfxVolume;
            src.PlayOneShot(clip, volumeScale * MbSfxGain);
            if (wasWorldPaused) src.Pause();
        }

        void PlayMetalBatComboClang(Entry e, MetalBatLoadoutView lv, Unit unit, string clipPath, float volumeScale, bool isComboParticipant)
        {
            if (string.IsNullOrEmpty(clipPath) || e == null || lv == null || unit == null) return;
            var clip = LoadClip(clipPath, defaultIkkiFolder: false);
            if (clip == null) return;
            var st = EnsureMetalBatAudio(lv);
            float jitter = Random.Range(0.95f, 1.07f);
            if (isComboParticipant)
            {
                var pool = EnsureMetalBatComboClang2D(e, st);
                if (pool == null) return;
                var src = pool[st.NextClang2D++ % pool.Length];
                if (src == null || !src.isActiveAndEnabled) return;
                src.Stop();
                src.clip = clip;
                src.volume = GameSettings.Current.SfxVolume * volumeScale * MbSfxGain;
                src.pitch = jitter;
                src.Play();
                if (wasWorldPaused) src.Pause();
            }
            else
            {
                var pool = EnsureMetalBatComboClang3D(e, st);
                if (pool == null) return;
                int slot = st.NextClang3D++ % pool.Length;
                var src = pool[slot];
                if (src == null || !src.isActiveAndEnabled) return;
                st.ComboClang3DPitchScale[slot] = jitter;
                src.Stop();
                src.clip = clip;
                src.volume = GameSettings.Current.SfxVolume * volumeScale * MbSfxGain;
                src.pitch = ViewClock.EffectiveAudioPitch(unit.TimeScale) * jitter;
                src.Play();
                if (wasWorldPaused) src.Pause();
            }
        }

        void PlayMetalBatComboLayeredSfx(Entry e, MetalBatLoadoutView lv, string clipPath, float volumeScale, bool isComboParticipant)
        {
            if (isComboParticipant) PlayMetalBatComboSfx2D(e, lv, clipPath, volumeScale);
            else PlayMetalBatSfx(e, clipPath, volumeScale);
        }

        void PlayMetalBatPositional(string clipPath, System.Numerics.Vector2 simPos, Entry fallbackEntry, Unit unit, float volumeScale = 1f)
        {
            if (string.IsNullOrEmpty(clipPath) || unit == null) return;
            var pos = simPos != default
                ? WorldScale.ToWorld(simPos)
                : (fallbackEntry?.Transform != null ? fallbackEntry.Transform.position : Vector3.zero);
            PlayPositionalSound(clipPath, pos, unit.TimeScale, unit.Id, volumeScale * MbSfxGain);
        }

        void OnMetalBatAudioCastStart(Entry e, MetalBatLoadoutView lv, Unit unit, int abilityIndex, bool hidden)
        {
            if (e == null || lv == null || unit == null || abilityIndex < 0 || abilityIndex >= unit.Abilities.Count) return;
            var ab = unit.Abilities[abilityIndex];
            if (ab is MetalBatCombo gc)
            {
                LoadClip(MbComboMusic, defaultIkkiFolder: false);
                bool isParticipant = IsMetalBatComboLocalParticipant(unit, gc);
                if (!hidden || isParticipant)
                {
                    PlayMetalBatComboLayeredSfx(e, lv, MbSfxSuperReveal, 0.88f, isParticipant);
                    PlayMetalBatComboLayeredSfx(e, lv, MbSfxAuraIgnite, 0.72f, isParticipant);
                    PlayMetalBatVoice(e, lv, unit, IsMetalBatLowHp(unit) ? MbVoUndyingNamennaaa : MbVoGNaguruShika, priority: 4, use2D: isParticipant);
                }
                return;
            }
            if (hidden) return;

            switch (ab)
            {
                case MetalBatQ:
                    PlayMetalBatSfx(e, MbSfxSwingLight, 0.42f);
                    break;
                case MetalBatW:
                    PlayMetalBatSfx(e, MbSfxTossFlick, 0.65f);
                    break;
                case MetalBatE:
                    PlayMetalBatHpVoice(e, lv, unit, MbVoENormal, MbVoELow, priority: 2, chance: 0.85f);
                    break;
                case MetalBatR:
                    PlayMetalBatSfx(e, MbSfxSwingHomeRun, 0.68f);
                    PlayMetalBatHpVoice(e, lv, unit, MbVoRNormal, MbVoRLow, priority: 3);
                    break;
                case MetalBatDHeavyBall:
                    PlayMetalBatSfx(e, MbSfxSwingUppercut, 0.70f);
                    PlayMetalBatHpVoice(e, lv, unit, MbVoHeavyBallNormal, MbVoHeavyBallLow, priority: 2);
                    break;
            }
        }

        void OnMetalBatAudioCastExecute(Entry e, MetalBatLoadoutView lv, Unit unit, int abilityIndex, bool hidden)
        {
            if (e == null || lv == null || unit == null || abilityIndex < 0 || abilityIndex >= unit.Abilities.Count) return;
            if (unit.Abilities[abilityIndex] is MetalBatCombo gc)
            {
                bool isParticipant = IsMetalBatComboLocalParticipant(unit, gc);
                if (hidden && !isParticipant) return;
                PlayMetalBatComboLayeredSfx(e, lv, MbSfxAuraIgnite, 0.82f, isParticipant);
                var st = EnsureMetalBatAudio(lv);
                st.ComboScreamIndex = 1;
                if (PlayMetalBatVoice(e, lv, unit, MbVoLowOraOraa, priority: 5, out float clipLen, use2D: isParticipant))
                    st.ComboScreamTimer = Mathf.Max(0.45f, clipLen - 0.06f);
                else
                    st.ComboScreamTimer = 0f;
            }
        }

        void OnMetalBatAudioBlink(Entry e, MetalBatLoadoutView lv, Unit unit, System.Numerics.Vector2 fromSim, bool fromVisible, bool hidden)
        {
            if (e == null || unit == null) return;
            if (!hidden) PlayMetalBatSfx(e, MbSfxBlink, 0.82f);
            else if (fromVisible) PlayMetalBatPositional(MbSfxBlink, fromSim, e, unit, 0.80f);
        }

        void OnMetalBatAudioDashHit(Entry e, MetalBatLoadoutView lv, Unit unit, in SimEvent ev, bool hidden)
        {
            if (e == null || lv == null || unit == null || ev.AbilityIndex < 0 || ev.AbilityIndex >= unit.Abilities.Count) return;
            if (unit.Abilities[ev.AbilityIndex] is MetalBatE)
            {
                if (hidden && (ev.Position == default || !IsPointVisible(ev.Position))) return;
                PlayMetalBatPositional(MbSfxHitSmash, ev.Position, e, unit, 0.85f);
                PlayMetalBatPositional(MbSfxBatPang, ev.Position, e, unit, 0.50f);
            }
        }

        void OnMetalBatAudioCue(Entry e, MetalBatLoadoutView lv, Unit unit, Ability ab, in SimEvent ev, bool hidden)
        {
            if (e == null || lv == null || unit == null || ab == null) return;
            bool posVisible = !hidden || (ev.Position != default && IsPointVisible(ev.Position));

            switch (ab)
            {
                case MetalBatD:
                    switch (ev.SecondaryId)
                    {
                        case MetalBatD.CueUndyingProc:
                            if (!hidden)
                            {
                                PlayMetalBatSfx(e, MbSfxAuraIgnite, 0.85f);
                                PlayMetalBatSfx(e, MbSfxSubbass, 0.62f);
                                PlayMetalBatVoicePool(e, lv, unit, MbVoUndyingProc, priority: 4);
                            }
                            break;
                        case MetalBatD.CueWallSlam:
                            if (posVisible)
                                PlayMetalBatPositional(MbSfxWallCrash, ev.Position, e, unit, 0.88f);
                            break;
                        case MetalBatD.CueUnitCollision:
                            if (posVisible)
                                PlayMetalBatPositional(MbSfxHitSmash, ev.Position, e, unit, 0.82f);
                            break;
                        case MetalBatD.CuePropImpact:
                            if (posVisible)
                                PlayMetalBatPositional(MbSfxHitCrunch, ev.Position, e, unit, 0.82f);
                            break;
                        case MetalBatD.CuePropShatter:
                            if (posVisible)
                                PlayMetalBatPositional(MbSfxPropShatter, ev.Position, e, unit, 0.88f);
                            break;
                        case MetalBatD.CuePropLaunch:
                            if (posVisible)
                                PlayMetalBatPositional(MbSfxBatPing1, ev.Position, e, unit, 0.55f);
                            break;
                        case MetalBatD.CueBatHomeRun:
                            if (posVisible)
                                PlayMetalBatPositional(MbSfxBatPingEpic, ev.Position, e, unit, 0.62f);
                            break;
                    }
                    break;

                case MetalBatQ:
                    if (hidden) return;
                    if (ev.SecondaryId == MetalBatQ.CueSwingBoosted)
                    {
                        PlayMetalBatSfx(e, MbSfxHitSmash, 0.78f);
                        PlayMetalBatSfx(e, MbSfxBatPang, 0.48f);
                        PlayMetalBatHpVoice(e, lv, unit, MbVoQBoostNormal, MbVoQBoostLow, priority: 2);
                    }
                    else if (ev.SecondaryId == MetalBatQ.CueSwingHit)
                    {
                        PlayMetalBatSfx(e, MbSfxHitSmash, 0.76f);
                        PlayMetalBatSfx(e, MbSfxBatPing2, 0.46f);
                        PlayMetalBatHpVoice(e, lv, unit, MbVoQNormal, MbVoQLow, priority: 1, chance: 0.78f);
                    }
                    else
                    {
                        PlayMetalBatSfx(e, MbSfxSwingHomeRun, 0.72f);
                        PlayMetalBatHpVoice(e, lv, unit, MbVoQNormal, MbVoQLow, priority: 1, chance: 0.65f);
                    }
                    break;

                case MetalBatW:
                    if (hidden || ev.SecondaryId != MetalBatW.CueToss) return;
                    PlayMetalBatSfx(e, MbSfxPropClack, 0.78f);
                    PlayMetalBatHpVoice(e, lv, unit, MbVoWNormal, MbVoWLow, priority: 1, onlyIfSilent: true, chance: 0.70f);
                    break;

                case MetalBatE:
                    if (!hidden && ev.SecondaryId == MetalBatE.CueDashStart)
                        PlayMetalBatSfx(e, MbSfxDashWind, 0.80f);
                    break;

                case MetalBatF:
                {
                    var st = EnsureMetalBatAudio(lv);
                    if (ev.SecondaryId == MetalBatF.CueSpinStart && !hidden)
                    {
                        st.TornadoTickIndex = 0;
                        PlayMetalBatSfx(e, MbSfxAuraIgnite, 0.68f);
                        PlayMetalBatHpVoice(e, lv, unit, MbVoFNormal, MbVoFLow, priority: 3);
                    }
                    else if (ev.SecondaryId == MetalBatF.CueSpinTick && !hidden)
                    {
                        int idx = st.TornadoTickIndex++;
                        PlayMetalBatSfx(e, (idx % 2 == 0) ? MbSfxSwingWhip : MbSfxSwingHomeRun, 0.68f);
                    }
                    else if (ev.SecondaryId == MetalBatF.CueSpinTickHit && posVisible)
                    {
                        int idx = st.TornadoTickIndex++;
                        string body = MbSfxTornadoHitBody[idx % MbSfxTornadoHitBody.Length];
                        string metal = MbSfxTornadoHitMetal[idx % MbSfxTornadoHitMetal.Length];
                        PlayMetalBatPositional(body, ev.Position, e, unit, 0.82f);
                        PlayMetalBatPositional(metal, ev.Position, e, unit, 0.48f);
                    }
                    else if (ev.SecondaryId == MetalBatF.CueSpinDeflect && posVisible)
                    {
                        PlayMetalBatPositional(Random.Range(0, 2) == 0 ? MbSfxDeflect1 : MbSfxDeflect2, ev.Position, e, unit, 0.82f);
                    }
                    else if (ev.SecondaryId == MetalBatF.CueSpinFinisher || ev.SecondaryId == MetalBatF.CueSpinFinisherHit)
                    {
                        StopMetalBatSpinLoop(lv.Audio);
                        bool hit = ev.SecondaryId == MetalBatF.CueSpinFinisherHit;
                        if (hit && posVisible)
                        {
                            PlayMetalBatPositional(MbSfxHitSmash, ev.Position, e, unit, 0.88f);
                            PlayMetalBatPositional(MbSfxBatPang, ev.Position, e, unit, 0.56f);
                        }
                        else if (!hidden)
                        {
                            PlayMetalBatSfx(e, MbSfxHitSmash, 0.72f);
                            PlayMetalBatSfx(e, MbSfxBatPing2, 0.46f);
                        }
                    }
                    break;
                }

                case MetalBatR:
                    if (ev.SecondaryId == MetalBatR.CueSlam && posVisible)
                    {
                        PlayMetalBatPositional(MbSfxSlamR, ev.Position, e, unit, 0.90f);
                        PlayMetalBatPositional(MbSfxSubbass, ev.Position, e, unit, 0.65f);
                        PlayMetalBatPositional(MbSfxPropShatter, ev.Position, e, unit, 0.52f);
                    }
                    break;

                case MetalBatDHeavyBall:
                    if (ev.SecondaryId == MetalBatDHeavyBall.CueLaunch && posVisible)
                    {
                        PlayMetalBatPositional(MbSfxHitSmash, ev.Position, e, unit, 0.82f);
                        PlayMetalBatPositional(MbSfxBatPang, ev.Position, e, unit, 0.56f);
                    }
                    break;

                case MetalBatTUnbroken:
                    if (ev.SecondaryId == MetalBatTUnbroken.CueStanceStart)
                    {
                        if (!hidden)
                        {
                            PlayMetalBatSfx(e, MbSfxBatPingTap, 0.88f);
                            PlayMetalBatVoicePool(e, lv, unit, MbVoT1Stance, priority: 3);
                        }
                    }
                    else if (ev.SecondaryId == MetalBatTUnbroken.CueCounterProc)
                    {
                        if (!hidden)
                        {
                            PlayMetalBatSfx(e, MbSfxDeflect2, 0.82f);
                            PlayMetalBatSfx(e, MbSfxAuraIgnite, 0.65f);
                            PlayMetalBatVoicePool(e, lv, unit, MbVoT1CounterProc, priority: 4);
                        }
                    }
                    else if (posVisible)
                    {
                        bool killed = ev.SecondaryId == MetalBatTUnbroken.CueUnbrokenKill;
                        if (killed)
                        {
                            PlayMetalBatPositional(MbSfxSlamGrand, ev.Position, e, unit, 0.82f);
                            PlayMetalBatPositional(MbSfxBloodyKill, ev.Position, e, unit, 0.90f);
                        }
                        else
                        {
                            PlayMetalBatPositional(MbSfxSlamT, ev.Position, e, unit, 0.88f);
                            PlayMetalBatPositional(MbSfxSubbass, ev.Position, e, unit, 0.60f);
                        }
                        if (!hidden) PlayMetalBatVoicePool(e, lv, unit, MbVoT1Slam, priority: 4);
                    }
                    break;

                case MetalBatTCatch:
                    if (ev.SecondaryId == MetalBatTCatch.CueCatchReverse && posVisible)
                    {
                        PlayMetalBatPositional(MbSfxHitSmash, ev.Position, e, unit, 0.82f);
                        PlayMetalBatPositional(MbSfxBatPang, ev.Position, e, unit, 0.52f);
                        if (!hidden) PlayMetalBatHpVoice(e, lv, unit, MbVoCatchRevNormal, MbVoCatchRevLow, priority: 2);
                    }
                    else if (ev.SecondaryId == MetalBatTCatch.CueCatchSlam && posVisible)
                    {
                        PlayMetalBatPositional(MbSfxSlamT, ev.Position, e, unit, 0.86f);
                        PlayMetalBatPositional(MbSfxBatPing2, ev.Position, e, unit, 0.52f);
                        if (!hidden) PlayMetalBatHpVoice(e, lv, unit, MbVoCatchSlamNormal, MbVoCatchSlamLow, priority: 3);
                    }
                    break;

                case MetalBatCombo gc:
                {
                    if (MetalBatCombo.TryDecodeVictimHitCue(ev.SecondaryId, out _, out _, out _))
                        break;
                    bool isParticipant = IsMetalBatComboLocalParticipant(unit, gc);
                    if (hidden && !isParticipant && !posVisible) return;
                    if (ev.SecondaryId == MetalBatCombo.CueRampageStart)
                    {
                        PlayMetalBatComboLayeredSfx(e, lv, MbSfxSubbass, 0.68f, isParticipant);
                    }
                    else if (MetalBatCombo.TryDecodeSlamCue(ev.SecondaryId, out int slamIdx, out bool hitEnemy, out bool isFinal))
                    {
                        if (isFinal)
                        {
                            if (isParticipant)
                            {
                                PlayMetalBatComboSfx2D(e, lv, MbSfxSlamGrand, 0.96f);
                                PlayMetalBatComboSfx2D(e, lv, MbSfxGrandBell, 0.72f);
                                PlayMetalBatComboSfx2D(e, lv, MbSfxBatPang, 0.62f);
                            }
                            else
                            {
                                PlayMetalBatPositional(MbSfxSlamGrand, ev.Position, e, unit, 0.96f);
                                PlayMetalBatPositional(MbSfxGrandBell, ev.Position, e, unit, 0.72f);
                                PlayMetalBatPositional(MbSfxBatPang, ev.Position, e, unit, 0.62f);
                            }
                            string finVo = IsMetalBatLowHp(unit) ? MbVoLowButtsubushiteYaruZe : MbVoQButtobe;
                            PlayMetalBatVoice(e, lv, unit, finVo, priority: 5, use2D: isParticipant);
                        }
                        else
                        {
                            int beat = (Mathf.Max(1, slamIdx) - 1) % 3;
                            string clangClip = beat == 0
                                ? MbSfxBatTonk
                                : (beat == 1 ? ((slamIdx % 2 == 0) ? MbSfxBatTonk : MbSfxBatPing2) : MbSfxBatPang);
                            float clangVol = beat == 2 ? 0.96f : 0.90f;
                            PlayMetalBatComboClang(e, lv, unit, clangClip, clangVol, isParticipant);
                            if (beat == 2)
                                PlayMetalBatComboLayeredSfx(e, lv, MbSfxSlamCrash, 0.78f, isParticipant);
                            else
                                PlayMetalBatComboLayeredSfx(e, lv, MbSfxHitThwack, 0.42f, isParticipant);
                            if (hitEnemy)
                            {
                                string crunchClip = (slamIdx & 1) == 0 ? MbSfxHitSmash : MbSfxHitCrunch;
                                PlayMetalBatComboLayeredSfx(e, lv, crunchClip, 0.54f, isParticipant);
                            }
                        }
                    }
                    break;
                }
            }
        }

        void OnMetalBatAudioSimEvent(Entry e, MetalBatLoadoutView lv, Unit unit, in SimEvent ev, bool hidden)
        {
            if (hidden || e == null || lv == null || unit == null) return;
            switch (ev.Kind)
            {
                case SimEventKind.DefenseBlocked:
                case SimEventKind.DefenseParried:
                case SimEventKind.Parry:
                    PlayMetalBatSfx(e, Random.Range(0, 2) == 0 ? MbSfxDeflect1 : MbSfxDeflect2, 0.78f);
                    PlayMetalBatHpVoice(e, lv, unit, MbVoDeflectNormal, MbVoDeflectLow, priority: 1, onlyIfSilent: true, chance: 0.35f);
                    break;
                case SimEventKind.RelicAcquired:
                    if ((ItemId)ev.AbilityIndex == ItemId.MetalBatRelic)
                    {
                        PlayMetalBatSfx(e, MbSfxBatPingTap, 0.85f);
                        PlayMetalBatVoice(e, lv, unit, IsMetalBatLowHp(unit) ? MbVoDKiaiHairuZe : MbVoRelicYaki, priority: 3);
                    }
                    break;
            }
        }

        void StepMetalBatAudio(Entry e, Simulation drawnWorld, Unit unit, MetalBatLoadoutView lv, bool basicAttackLanded, bool aliveVisible, bool hidden)
        {
            if (e == null || unit == null || lv == null) return;
            var st = EnsureMetalBatAudio(lv);

            float sfxVol = GameSettings.Current.SfxVolume;
            float pitch = ViewClock.EffectiveAudioPitch(unit.TimeScale);
            if (st.Voice3D != null) { st.Voice3D.volume = sfxVol * MbVoiceGain; st.Voice3D.pitch = pitch; }
            if (st.SpinLoop3D != null) { st.SpinLoop3D.volume = sfxVol * MbSfxGain * 0.82f; st.SpinLoop3D.pitch = pitch; }
            if (st.ComboVoice2D != null) st.ComboVoice2D.volume = sfxVol * MbVoiceGain;
            if (st.ComboSfx2D != null) st.ComboSfx2D.volume = sfxVol;
            if (st.Sfx3DLowPass != null && e.AudioLowPass != null)
            {
                st.Sfx3DLowPass.enabled = e.AudioLowPass.enabled;
                if (e.AudioLowPass.enabled) st.Sfx3DLowPass.cutoffFrequency = e.AudioLowPass.cutoffFrequency;
            }
            if (st.ComboClang3D != null && st.ComboClang3DPitchScale != null)
            {
                for (int i = 0; i < st.ComboClang3D.Length; i++)
                    if (st.ComboClang3D[i] != null && st.ComboClang3D[i].isPlaying)
                        st.ComboClang3D[i].pitch = pitch * st.ComboClang3DPitchScale[i];
            }

            if (st.SpiritLineCooldown > 0f && frameDt > 0f) st.SpiritLineCooldown = Mathf.Max(0f, st.SpiritLineCooldown - frameDt);
            if (st.LowHpLineCooldown > 0f && frameDt > 0f) st.LowHpLineCooldown = Mathf.Max(0f, st.LowHpLineCooldown - frameDt);

            var gc = MetalBatCombo.Of(unit);
            bool isComboParticipant = IsMetalBatComboLocalParticipant(unit, gc);
            StepMetalBatComboMusic(e, drawnWorld, unit, st, gc, isComboParticipant, hidden);

            // Death transition: stop loop & active talk, play death line once.
            if (!unit.IsAlive)
            {
                StopMetalBatSpinLoop(st);
                st.ComboScreamTimer = 0f;
                st.ComboScreamIndex = 0;
                if (st.PrevAlive && !hidden)
                {
                    StopMetalBatVoice(st);
                    PlayMetalBatVoicePool(e, lv, unit, st.PrevLowHp ? MbVoDeathLow : MbVoDeathNormal, priority: 5);
                }
                else if (!st.PrevAlive && st.VoicePriority < 5)
                {
                    StopMetalBatVoice(st);
                }
                st.PrevAlive = false;
                st.PrevPumpedUp = false;
                st.PrevLowHp = false;
                return;
            }
            st.PrevAlive = true;

            // Continuous non-stop rage screaming across all 6 seconds of G rampage.
            if (gc != null && gc.IsSlamming)
            {
                if ((!hidden || isComboParticipant) && !wasWorldPaused)
                {
                    if (st.ComboScreamTimer > 0f && frameDt > 0f)
                        st.ComboScreamTimer = Mathf.Max(0f, st.ComboScreamTimer - frameDt);
                    bool voicePlaying = (st.Voice3D != null && st.Voice3D.isPlaying)
                        || (st.ComboVoice2D != null && st.ComboVoice2D.isPlaying);
                    if (st.ComboScreamTimer <= 0f || !voicePlaying)
                    {
                        string screamClip = MbVoGBerserkScreams[st.ComboScreamIndex % MbVoGBerserkScreams.Length];
                        st.ComboScreamIndex++;
                        if (PlayMetalBatVoice(e, lv, unit, screamClip, priority: 5, out float clipLen, use2D: isComboParticipant))
                            st.ComboScreamTimer = Mathf.Max(0.45f, clipLen - 0.06f);
                        else
                            st.ComboScreamTimer = 0.45f;
                    }
                }
            }
            else
            {
                st.ComboScreamTimer = 0f;
                st.ComboScreamIndex = 0;
            }

            // Continuous F Savage Tornado whirlwind loop (cuts off instantly on end/cancel/fog).
            var f = MetalBatF.Of(unit);
            bool spinAudioOn = aliveVisible && f != null && f.IsSpinning;
            if (spinAudioOn)
            {
                var spinSrc = EnsureMetalBatSpinLoop3D(e, st);
                if (spinSrc != null && !spinSrc.isPlaying)
                {
                    var clip = LoadClip(MbSfxTornadoLoop, defaultIkkiFolder: false);
                    if (clip != null)
                    {
                        spinSrc.clip = clip;
                        spinSrc.volume = sfxVol * MbSfxGain * 0.82f;
                        spinSrc.pitch = pitch;
                        spinSrc.Play();
                        if (wasWorldPaused) spinSrc.Pause();
                    }
                }
            }
            else
            {
                StopMetalBatSpinLoop(st);
            }

            // Basic attack impact: weighty metallic crunch + subtle steel ping + light Normal/Low-HP shout.
            if (basicAttackLanded && !hidden)
            {
                PlayMetalBatSfx(e, MbSfxHitCrunch, 0.76f);
                PlayMetalBatSfx(e, Random.Range(0, 2) == 0 ? MbSfxBatPing1 : MbSfxBatPing2, 0.42f);
                PlayMetalBatHpVoice(e, lv, unit, MbVoAttackNormal, MbVoAttackLow, priority: 0, onlyIfSilent: true, chance: 0.38f);
            }

            // Fighting Spirit Pumped Up surge callout (cooldown-gated so it never spams on threshold oscillation).
            var d = MetalBatD.Of(unit);
            bool curPumped = d != null && d.IsPumpedUp(unit);
            if (curPumped && !st.PrevPumpedUp && !hidden && st.SpiritLineCooldown <= 0f)
            {
                PlayMetalBatSfx(e, MbSfxAuraIgnite, 0.62f);
                bool spoke = IsMetalBatLowHp(unit)
                    ? PlayMetalBatVoicePool(e, lv, unit, MbVoSpiritSurgeLow, priority: 2, onlyIfSilent: true)
                    : PlayMetalBatVoice(e, lv, unit, MbVoDKiaiHairuZe, priority: 2, onlyIfSilent: true);
                if (spoke) st.SpiritLineCooldown = MbSpiritLineCooldownSeconds;
            }
            st.PrevPumpedUp = curPumped;

            // Crossing below 50% HP triggers a gritty Fighting Spirit reaction once per cooldown window.
            bool curLowHp = IsMetalBatLowHp(unit);
            if (curLowHp && !st.PrevLowHp && !hidden && st.LowHpLineCooldown <= 0f)
            {
                if (PlayMetalBatVoicePool(e, lv, unit, MbVoLowHpTrigger, priority: 2, onlyIfSilent: true))
                    st.LowHpLineCooldown = MbLowHpLineCooldownSeconds;
            }
            st.PrevLowHp = curLowHp;
        }

        void StepMetalBatComboMusic(Entry e, Simulation drawnWorld, Unit unit, MetalBatAudioState st, MetalBatCombo gc, bool isComboParticipant, bool hidden)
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
                if (st.ComboMusicPlaying || st.ComboMusicFadeRemaining > 0f) StopMetalBatComboMusic(e, st);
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
                var ostClip = LoadClip(MbComboMusic, defaultIkkiFolder: false);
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
                    if (e.ComboMusic != null && e.ComboMusic.clip != null && (e.ComboMusic.isPlaying || wasWorldPaused) && MbComboMusicFadeOutSeconds > 0f)
                        st.ComboMusicFadeRemaining = MbComboMusicFadeOutSeconds;
                    else
                        StopMetalBatComboMusic(e, st);
                    return;
                }
                if (e.ComboMusic == null || (!wasWorldPaused && !e.ComboMusic.isPlaying))
                {
                    StopMetalBatComboMusic(e, st);
                    return;
                }
                e.ComboMusic.volume = GameSettings.Current.MusicVolume;
                return;
            }

            if (st.ComboMusicFadeRemaining > 0f)
            {
                if (e.ComboMusic == null || (!wasWorldPaused && !e.ComboMusic.isPlaying))
                {
                    StopMetalBatComboMusic(e, st);
                    return;
                }
                if (wasWorldPaused) return;
                st.ComboMusicFadeRemaining = Mathf.Max(0f, st.ComboMusicFadeRemaining - frameDt);
                if (st.ComboMusicFadeRemaining <= 0f) StopMetalBatComboMusic(e, st);
                else e.ComboMusic.volume = GameSettings.Current.MusicVolume * (st.ComboMusicFadeRemaining / MbComboMusicFadeOutSeconds);
            }
        }
    }
}
