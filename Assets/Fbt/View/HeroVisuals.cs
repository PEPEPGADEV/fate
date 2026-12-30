using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>A hero's HUD look and precacheable effects by loadout.</summary>
    public sealed class HeroVisual
    {
        public string Name;
        public string ShortName;
        public string RoleSubtitle;
        public string UpgradeSummary;
        public Color AccentColor = Color.clear;
        public string Portrait;
        public string GlitchPortrait;
        public string TopBanner;
        public string[] Effects = System.Array.Empty<string>();

        Texture2D cachedPortrait, cachedGlitchPortrait, cachedTopBanner;
        bool portraitLoaded, glitchPortraitLoaded, topBannerLoaded;

        public Texture2D PortraitTexture
        {
            get
            {
                if (!portraitLoaded)
                {
                    portraitLoaded = true;
                    if (!string.IsNullOrEmpty(Portrait)) cachedPortrait = Resources.Load<Texture2D>(Portrait);
                }
                return cachedPortrait;
            }
        }

        public Texture2D GlitchPortraitTexture
        {
            get
            {
                if (!glitchPortraitLoaded)
                {
                    glitchPortraitLoaded = true;
                    if (!string.IsNullOrEmpty(GlitchPortrait)) cachedGlitchPortrait = Resources.Load<Texture2D>(GlitchPortrait);
                }
                return cachedGlitchPortrait;
            }
        }

        public Texture2D TopBannerTexture
        {
            get
            {
                if (!topBannerLoaded)
                {
                    topBannerLoaded = true;
                    if (!string.IsNullOrEmpty(TopBanner)) cachedTopBanner = Resources.Load<Texture2D>(TopBanner);
                }
                return cachedTopBanner;
            }
        }

        static readonly HeroVisual Ikki = new HeroVisual
        {
            Name = "КУРОГАНЭ ИККИ",
            ShortName = "ИККИ",
            RoleSubtitle = "Мечник · Стойки, рекасты и контроль темпа",
            AccentColor = HudTheme.Crimson,
            Portrait = "Hud/ikki_portrait",
            TopBanner = "Hud/ikki_top",
            Effects = new[]
            {
                AbilityVisual.ParryEffect,
                AbilityVisual.StunEffect,
                "particles/main/heroes/ikki/ikki_q/ikki_slash.vpcf",
                "particles/main/heroes/ikki/ikki_w/ikki_w_maybe.vpcf",
                "particles/main/heroes/ikki/ikki_w/ikki_w_hit.vpcf",
                "particles/main/heroes/ikki/ikki_e/ikki_e_main.vpcf",
                "particles/main/heroes/ikki/ikki_e/ikki_e_hit.vpcf",
                AbilityVisual.IkkiFCastHandEffect,
                AbilityVisual.IkkiFBurstBbbEffect,
                AbilityVisual.IkkiFBurstWhiteEffect,
                AbilityVisual.IkkiFBurstEruptEffect,
                AbilityVisual.IkkiFHandEffect,
                AbilityVisual.IkkiFBlinkRingEffect,
                AbilityVisual.IkkiFFSwordEffect,
                AbilityVisual.IkkiFFLaunchWaveEffect,
                AbilityVisual.IkkiFFBeamFlashEffect,
                AbilityVisual.IkkiFFBeamCoreEffect,
                AbilityVisual.IkkiFFHitSlashEffect,
                AbilityVisual.IkkiFFHitBloodEffect,
                AbilityVisual.IkkiFFHitBurstEffect,
                AbilityVisual.IkkiTCastRingEffect,
                AbilityVisual.IkkiTCastVortexEffect,
                AbilityVisual.IkkiTStrikeBurstEffect,
                AbilityVisual.IkkiTStrikeSlashEffect,
                AbilityVisual.IkkiTFirstHitBloodEffect,
                AbilityVisual.IkkiDRingEffect,
                AbilityVisual.IkkiDProcEffect,
                AbilityVisual.IkkiComboRingsEffect,
                AbilityVisual.IkkiComboRedOverlayEffect,
            },
        };
        static readonly HeroVisual Zenitsu = new HeroVisual
        {
            Name = "АГАЦУМА ЗЕНИЦУ",
            ShortName = "ЗЕНИЦУ",
            RoleSubtitle = "Мастер молний · Заряжаемые рывки и взрыв меток",
            AccentColor = HudTheme.Gold,
            Portrait = "Hud/zenitsu_portrait",
            TopBanner = "Hud/zenitsu_top",
            Effects = new[]
            {
                AbilityVisual.ParryEffect,
                AbilityVisual.StunEffect,
                "particles/main/heroes/zenitsu/zenitsu_d/zen_breath.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_d/zenitsu_burst_futurework.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_e/kez_katana_impale.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_dash/zen_lighting_impale_strike.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_e/zen_e_dust.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_dash/zen_aftershock_crack.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_f/zenitsu_range.vpcf",
                "particles/main/vfx/warning/zenitsu_f.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_f/zenitsu_precast_a.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_f/zenitsu_strike.vpcf",
                "particles/main/vfx/vfx_hit_impulse.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_r/earthshaker_arcana_aftershock_v2.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_shared/4261000_seal.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_g/zenitsu_g_release.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_g/zen_blinkv2.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_g/zenitsu_lighting_strike.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_shared/zenitsu_charge.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_dash/stormspirit_orchid_ball_lightning_big.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_r/zen_dash_lightning.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_f/stormspirit_orchid_ball_lightning_withtrails.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_dash/stormspirit_orchid_ball_lightning.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_shared/stormspirit_orchid_ball_lightning_simple.vpcf",
            },
        };
        static string[] MasterEffects(params string[] masterSpecific)
        {
            var list = new List<string>(10 + masterSpecific.Length)
            {
                AbilityVisual.SealQPreviewEffect,
                AbilityVisual.SealQWEffect,
                AbilityVisual.SealWDepartEffect,
                AbilityVisual.SealWArriveEffect,
                AbilityVisual.SealEBurstRingEffect,
                AbilityVisual.SealEBurstLevelUpEffect,
                AbilityVisual.SealEBurstShockEffect,
                AbilityVisual.SealEBurstPortalEffect,
                AbilityVisual.SealEHitChestEffect,
                AbilityVisual.SealDEffect,
            };
            list.AddRange(masterSpecific);
            return list.ToArray();
        }

        static readonly HeroVisual Kiritsugu = new HeroVisual
        {
            Name = "ЭМИЯ КИРИЦУГУ",
            ShortName = "КИРИЦУГУ",
            RoleSubtitle = "Убийца магов · +25% золота, развеивание и Чёрный рынок",
            UpgradeSummary = "Улучшение Мастера (Грааль): Выстрел Истока (F) пробивает неуязвимость, добавляет +25% макс. HP чистым уроном и засаду за спину вражеского Мастера (100% его HP). Открывает аукцион Чёрного рынка каждый раунд.",
            AccentColor = HudTheme.Crimson,
            Portrait = "Hud/kiritsugu_portrait",
            Effects = MasterEffects(
                AbilityVisual.KiritsuguDashEffect,
                AbilityVisual.KiritsuguBulletStartEffect,
                AbilityVisual.KiritsuguBulletEffect,
                AbilityVisual.KiritsuguHitEffect,
                AbilityVisual.KiritsuguMarkEffect),
        };
        static readonly HeroVisual Rin = new HeroVisual
        {
            Name = "ТОСАКА РИН",
            ShortName = "РИН",
            RoleSubtitle = "Маг самоцветов · Поле Тосаки и Меч Зельретча",
            UpgradeSummary = "Улучшение Мастера (Грааль): Поле Тосаки (F) усиливается до LVL 3 и 4.5 с, раскрывает невидимость внутри и гасит внешние снаряды до LVL 2. Меч Зельретча сбрасывает также комбо G и умения «раз за раунд».",
            AccentColor = HudTheme.CrimsonSoft,
            Portrait = "Hud/rin_portrait",
            Effects = MasterEffects(
                AbilityVisual.RinShotStartEffect,
                AbilityVisual.RinShotEffect,
                AbilityVisual.RinStoneEffect,
                "particles/items2_fx/refresher.vpcf"),
        };
        static readonly HeroVisual Ilyasviel = new HeroVisual
        {
            Name = "ИЛЛИЯСФИЛЬ",
            ShortName = "ИЛЛИЯ",
            RoleSubtitle = "Сосуд Грааля · 10 печатей, усиление и Геракл",
            UpgradeSummary = "Улучшение Мастера (Грааль): Благословение (F) усиливает бонусы урона (+35%) и ресурсов (+50%), даёт +1 LVL способностям не выше LVL 2 (не действует на предметы) и сильное развеивание. Открывает способность «Натиск Геракла» на R (общая печать Q сохраняется).",
            AccentColor = HudTheme.ComboFill,
            Portrait = "Hud/ilyasviel_portrait",
            Effects = MasterEffects(
                AbilityVisual.IlyaCastEffect,
                AbilityVisual.IlyaCompleteEffect,
                AbilityVisual.HeraclesAppearEffect,
                AbilityVisual.HeraclesRoarEffect,
                AbilityVisual.HeraclesDashDustEffect,
                AbilityVisual.HeraclesDashBurstEffect,
                AbilityVisual.HeraclesDashWaveEffect,
                AbilityVisual.HeraclesDashRingEffect,
                AbilityVisual.HeraclesDragDustEffect,
                AbilityVisual.HeraclesHitChestEffect,
                AbilityVisual.HeraclesSlamCrackEffect,
                AbilityVisual.HeraclesSlamSandyCrackEffect,
                AbilityVisual.HeraclesFollowupRingEffect,
                AbilityVisual.HeraclesFollowupCraterEffect),
        };
        static readonly HeroVisual Len = new HeroVisual
        {
            Name = "ЛЕН",
            ShortName = "ЛЕН",
            RoleSubtitle = "Суккуб-фамильяр · Скорость до 700, отмена подготовки и обман",
            UpgradeSummary = "Улучшение Мастера (Грааль): бонус скорости героя от Лен растёт с +25 до +50 (предел 700); герой скрыт от вражеских Observer Ward и обзора зоны захвата, а радиус истинного зрения Sentry Ward и длительность Даста прозрения на нём снижены вдвое. Сон Лен (F) длится дольше, атака кошки переходит во второй рывок LVL 2 с 3 клонами-ловушками, а повторная F открывает «Подмену Лен» (приманка и перенос).",
            AccentColor = HudTheme.Mana,
            Portrait = "Hud/len_portrait",
            Effects = MasterEffects(
                AbilityVisual.LenDashEffect,
                AbilityVisual.LenSweepEffect,
                AbilityVisual.LenCloneEffect,
                AbilityVisual.LenHitImpulseEffect,
                AbilityVisual.LenSleepBubbleEffect,
                AbilityVisual.LenSleepCastEffect,
                AbilityVisual.LenSleepHitEffect,
                AbilityVisual.LenSleepMarkEffect),
        };
        static readonly HeroVisual Shiro = new HeroVisual
        {
            Name = "ЭМИЯ ШИРО",
            ShortName = "ШИРО",
            RoleSubtitle = "Маг проекции · 7 этапов развития, мечи и копирование предметов",
            UpgradeSummary = "Улучшение Мастера (Грааль): сразу снимает штраф −1 макс. печати (до 6); на 5-м этапе открывает орбиту мечей (F по себе или союзнику); на 7-м этапе даёт 4 меча, замедление вражеских атак при столкновении (−30% за меч) и 4 самонаводящихся меча по врагу.",
            AccentColor = new Color(0.95f, 0.56f, 0.22f, 1f),
            Portrait = "Hud/shiro_portrait",
            Effects = MasterEffects(
                AbilityVisual.ShiroCastEffect,
                AbilityVisual.ShiroCaliburnCracksEffect,
                AbilityVisual.ShiroNineLivesFinisherCrackEffect),
        };
        static readonly HeroVisual BlackShadow = new HeroVisual
        {
            Name = "ЧЁРНАЯ ТЕНЬ",
            ShortName = "ЧЁРНАЯ ТЕНЬ",
            RoleSubtitle = "Сосуд Грааля · 5 стадий тени (Сакура с 3-й стадии) и пожирание трупов",
            AccentColor = new Color(0.66f, 0.10f, 0.22f, 1f),
            Portrait = "Hud/black_shadow_portrait",
            Effects = MasterEffects(),
        };
        static readonly HeroVisual DarkSakura = new HeroVisual
        {
            Name = "ТЁМНАЯ САКУРА",
            ShortName = "САКУРА",
            RoleSubtitle = "Сосуд Грааля · 5 стадий тени и пожирание трупов",
            AccentColor = new Color(0.76f, 0.14f, 0.28f, 1f),
            Portrait = "Hud/dark_sakura_portrait",
            Effects = MasterEffects(),
        };
        static readonly HeroVisual AngraGrail = new HeroVisual
        {
            Name = "АНГРА МАЙНЬЮ",
            ShortName = "ГРААЛЬ",
            RoleSubtitle = "Великий Грааль · Особый ивент 5-й стадии Сакуры",
            AccentColor = new Color(0.86f, 0.08f, 0.14f, 1f),
            Portrait = "Hud/angra_mainyu_icon",
            Effects = new[]
            {
                "war3mapimported/hero_shadowfiend_n4s_x_boom.mdx",
                "war3mapimported/hero_shadowfiend_n4s_r_missile_1.mdx",
            },
        };
        static readonly HeroVisual Vespa = new HeroVisual
        {
            Name = "ВЕСПА КРАБРО",
            ShortName = "ВЕСПА",
            RoleSubtitle = "Гарпунщик · Тремор, заряды и каскадные рекасты",
            AccentColor = HudTheme.Gold,
            Portrait = "Hud/vespa_portrait",
            TopBanner = "Hud/vespa_top",
            Effects = new[]
            {
                AbilityVisual.ParryEffect,
                AbilityVisual.StunEffect,
                AbilityVisual.VespaCastRiftEffect,
                AbilityVisual.VespaShieldEffect,
                AbilityVisual.VespaDashSlashEffect,
                AbilityVisual.VespaDashBlinkEffect,
                AbilityVisual.VespaSpearOutlineEffect,
                AbilityVisual.VespaSpearTrailEffect,
                AbilityVisual.VespaSpearHitEffect,
                AbilityVisual.VespaCracksEffect,
                AbilityVisual.VespaImpactBurstEffect,
                AbilityVisual.VespaPierceEffect,
                AbilityVisual.VespaBloodBurstEffect,
                AbilityVisual.VespaBleedMdx,
                AbilityVisual.VespaCircularSlashMdx,
                AbilityVisual.VespaLinearSlashMdx,
                AbilityVisual.VespaThrustImpactMdx,
                AbilityVisual.VespaLightningDashMdx,
                AbilityVisual.VespaWhiteDashSlashMdx,
                AbilityVisual.VespaTremorBurstMdx,
                AbilityVisual.VespaWDashMdx,
                AbilityVisual.VespaFStartDashMdx,
                AbilityVisual.VespaFSlashMdx,
                AbilityVisual.VespaFStrikeMdx,
                AbilityVisual.VespaSpearLightningMdx,
                AbilityVisual.VespaHwandoSlashWaveMdx,
                AbilityVisual.VespaHwandoDSpinMdx,
                AbilityVisual.VespaHexShieldMdx,
            },
        };
        static readonly HeroVisual LiShuwen = new HeroVisual
        {
            Name = "ЛИ ШУВЭНЬ",
            ShortName = "ЛИ ШУВЭНЬ",
            RoleSubtitle = "Мастер бацзицюань · Стойки и пронзающие выпады",
            AccentColor = HudTheme.CrimsonSoft,
            Portrait = "Hud/li_shuwen_portrait",
            TopBanner = "Hud/li_shuwen_top",
            Effects = new[]
            {
                AbilityVisual.ParryEffect,
                AbilityVisual.StunEffect,
                AbilityVisual.LiShuwenQDashEffect,
                AbilityVisual.LiShuwenEDashDustEffect,
                AbilityVisual.LiShuwenEDashBurstEffect,
                AbilityVisual.LiShuwenEHitNituEffect,
                AbilityVisual.LiShuwenEHitStompEffect,
                AbilityVisual.LiShuwenEHitEnemyEffect,
                AbilityVisual.LiShuwenEWallRingEffect,
                AbilityVisual.LiShuwenEWallStompEffect,
                AbilityVisual.LiShuwenEKnockbackTrailEffect,
                AbilityVisual.LiShuwenFTornadoEffect,
                AbilityVisual.LiShuwenFEmoteEffect,
                AbilityVisual.LiShuwenMeditationAuraEffect,
                AbilityVisual.LiShuwenComboGatherEffect,
                AbilityVisual.LiShuwenComboDragonAuraEffect,
                AbilityVisual.LiShuwenComboDragonDashEffect,
                AbilityVisual.LiShuwenComboThrustEffect,
                AbilityVisual.LiShuwenTCrimsonChargeEffect,
                AbilityVisual.LiShuwenTCrimsonArcsEffect,
                AbilityVisual.LiShuwenTJabRingsEffect,
                AbilityVisual.LiShuwenTJabFlashEffect,
                AbilityVisual.LiShuwenTConeBurstEffect,
                AbilityVisual.LiShuwenTBlastConeEffect,
                AbilityVisual.LiShuwenTBlastWaveEffect,
                AbilityVisual.LiShuwenGFlamePlumeEffect,
                AbilityVisual.LiShuwenGImpactBurstEffect,
                AbilityVisual.LiShuwenGStompCracksEffect,
                AbilityVisual.LiShuwenGStompCraterMdx,
                AbilityVisual.LiShuwenGStompRockCrackMdx,
                AbilityVisual.LiShuwenGStompFlareEffect,
                AbilityVisual.LiShuwenGFireStreaksEffect,
            },
        };
        static readonly HeroVisual LeiHeng = new HeroVisual
        {
            Name = "ЛЭЙ ХЭН",
            ShortName = "ЛЭЙ ХЭН",
            RoleSubtitle = "Капо IIII Большого Пальца · Патроны Тигра, скорость и Выжигание",
            AccentColor = HudTheme.Crimson,
            Portrait = "Hud/lei_heng_portrait",
            TopBanner = "Hud/lei_heng_top",
            Effects = new[]
            {
                AbilityVisual.ParryEffect,
                AbilityVisual.StunEffect,
                AbilityVisual.VespaBloodBurstEffect,
                AbilityVisual.LeiHengCigarExhaleEffect,
            },
        };
        static readonly HeroVisual MetalBat = new HeroVisual
        {
            Name = "СТАЛЬНАЯ БИТА",
            ShortName = "СТАЛЬ. БИТА",
            RoleSubtitle = "Герой S-класса №15 · Боевой Дух, отбивание и разрушение улиц",
            AccentColor = HudTheme.FightingSpiritFill,
            Portrait = "Hud/metal_bat_portrait",
            TopBanner = "Hud/metal_bat_top",
            Effects = new[]
            {
                AbilityVisual.ParryEffect,
                AbilityVisual.StunEffect,
                AbilityVisual.MetalBatQSwingMdx,
                AbilityVisual.MetalBatQSwingRMdx,
                AbilityVisual.MetalBatRSlamMdx,
                AbilityVisual.MetalBatOverheadSlamMdx,
                AbilityVisual.MetalBatTornadoMdx,
                AbilityVisual.MetalBatAirDashMdx,
                AbilityVisual.MetalBatBatBurstMdx,
                AbilityVisual.MetalBatProjTrailMdx,
                AbilityVisual.MetalBatBarrageMdx,
                AbilityVisual.MetalBatGatherMdx,
                AbilityVisual.MetalBatBlinkMdx,
                AbilityVisual.MetalBatGroundShatterMdx,
                AbilityVisual.MetalBatRFissureMdx,
                AbilityVisual.MetalBatTCataclysmMdx,
                AbilityVisual.MetalBatBloodBurstMdx,
                AbilityVisual.VespaBloodBurstEffect,
                AbilityVisual.VespaBleedMdx,
            },
        };
        static readonly HeroVisual Hei = new HeroVisual
        {
            Name = "ХЭЙ",
            ShortName = "ХЭЙ",
            RoleSubtitle = "Чёрный Жнец · Стальной трос, тень и ток",
            AccentColor = new Color(0.28f, 0.78f, 1.00f, 1f),
            Portrait = "Hud/hei_portrait",
            TopBanner = "Hud/hei_top",
            Effects = new[]
            {
                AbilityVisual.ParryEffect,
                AbilityVisual.StunEffect,
                AbilityVisual.HeiQHitBurstFx,
                AbilityVisual.HeiQShockJoltFx,
                AbilityVisual.HeiQDischargeRingFx,
                AbilityVisual.HeiEShadowBlinkFx,
                AbilityVisual.HeiEShadowCutFx,
                AbilityVisual.HeiERazorCutFx,
                AbilityVisual.HeiEImpactFx,
                AbilityVisual.HeiWSlamCrackFx,
                AbilityVisual.HeiWSlamRingFx,
                AbilityVisual.HeiTPalmOrbFx,
                AbilityVisual.HeiTBlueBurstFx,
                AbilityVisual.HeiTBarrierShatterFx,
            },
        };
        static readonly HeroVisual Billy = new HeroVisual
        {
            Name = "БИЛЛИ КИД",
            ShortName = "БИЛЛИ",
            RoleSubtitle = "Стрелок · Револьвер на 6 патронов, рикошеты и засада",
            AccentColor = new Color(0.95f, 0.54f, 0.18f, 1f),
            Portrait = "Hud/billy_portrait",
            TopBanner = "Hud/billy_top",
            Effects = new[]
            {
                AbilityVisual.ParryEffect,
                AbilityVisual.StunEffect,
                AbilityVisual.BillyBulletLinearFx,
                AbilityVisual.BillyBulletDFx,
                AbilityVisual.BillyComboBulletFx,
                AbilityVisual.BillyComboBulletDFx,
                AbilityVisual.BillyComboShotFx,
                AbilityVisual.BillyBurstDFx,
                AbilityVisual.BillyGunflashFx,
                AbilityVisual.BillyGunflashDFx,
                AbilityVisual.BillyGunflashTFx,
                AbilityVisual.BillyCasingFx,
                AbilityVisual.BillyRicochetDustFx,
                AbilityVisual.BillyHitsparksFx,
                AbilityVisual.BillyKnifeHitFx,
                AbilityVisual.BillyKnifeBackstabFx,
                AbilityVisual.BillyBloodSFx,
                AbilityVisual.BillyBloodMFx,
                AbilityVisual.BillyBloodLFx,
                AbilityVisual.BillyCrosshairFx,
                AbilityVisual.BillyHighnoonConeFx,
                AbilityVisual.BillyStandoffFloorFx,
                AbilityVisual.BillyHighnoonWallFx,
                AbilityVisual.BillyStandoffWallFx,
                AbilityVisual.BillyStandoffEdgeFx,
                AbilityVisual.BillyComboAuraFx,
                AbilityVisual.BillyComboWindFx,
                AbilityVisual.BillyComboDustFx,
                AbilityVisual.BillyComboRingBurstFx,
                AbilityVisual.BillyComboBlastFx,
                AbilityVisual.BillyComboMark1Fx,
                AbilityVisual.BillyComboMark2Fx,
                AbilityVisual.BillyComboMark3Fx,
                AbilityVisual.BillyWantedMarkFx,
                AbilityVisual.BillyWantedLineFx,
                AbilityVisual.BillyWantedPingFx,
            },
        };
        static readonly HeroVisual Ricardo = new HeroVisual
        {
            Name = "РИКАРДО",
            ShortName = "РИКАРДО",
            RoleSubtitle = "Большой брат Среднего · Книга мести, саундтрек и купоны на стрижку",
            AccentColor = new Color(0.68f, 0.30f, 0.96f, 1f),
            Portrait = "Hud/ricardo_portrait",
            TopBanner = "Hud/ricardo_top",
            Effects = new[]
            {
                AbilityVisual.ParryEffect,
                AbilityVisual.StunEffect,
                AbilityVisual.VespaBleedMdx,
                AbilityVisual.RicardoVendettaMarkMdx,
                AbilityVisual.RicardoCharge60Mdx,
                AbilityVisual.RicardoChargeMdx,
                AbilityVisual.RicardoWindwalkMdx,
                AbilityVisual.RicardoShieldSilentMdx,
                AbilityVisual.RicardoAimMdx,
                AbilityVisual.RicardoT1Mdx,
                AbilityVisual.RicardoBackDashMdx,
                AbilityVisual.RicardoCrystalBurstMdx,
                AbilityVisual.RicardoDivePillarsMdx,
                AbilityVisual.RicardoGoldImpactMdx,
                AbilityVisual.RicardoGroundFlashMdx,
                AbilityVisual.RicardoGroundSlamMdx,
                AbilityVisual.RicardoHairChargeMdx,
                AbilityVisual.RicardoLightningRadialMdx,
                AbilityVisual.RicardoPunchSweepMdx,
                AbilityVisual.RicardoSkyBoltMdx,
                AbilityVisual.RicardoThrowArcMdx,
                AbilityVisual.RicardoSoundtrackBurstMdx,
                AbilityVisual.RicardoSoundtrackLoopMdx,
                AbilityVisual.RicardoPurpleWaveMdx,
                AbilityVisual.RicardoPurpleHitMdx,
                AbilityVisual.RicardoHitHeavyMdx,
                AbilityVisual.RicardoBdefMdx,
                AbilityVisual.RicardoAcgMdx,
                AbilityVisual.RicardoSlash0718Mdx,
                AbilityVisual.RicardoBloodImpactMdx,
                AbilityVisual.RicardoStampedeBloodMdx,
                AbilityVisual.RicardoAvengerTrailMdx,
                AbilityVisual.RicardoFateT8Mdx,
                AbilityVisual.RicardoFireOreHitMdx,
                AbilityVisual.RicardoCrossFlashRedMdx,
                AbilityVisual.RicardoCf2Mdx,
                AbilityVisual.RicardoShikiDashMdx,
                AbilityVisual.RicardoDarkSlashMdx,
                AbilityVisual.RicardoBlackRockCrackMdx,
                AbilityVisual.RicardoMirrorWaveMdx,
                AbilityVisual.RicardoMirrorBlinkMdx,
                AbilityVisual.RicardoKyaruPurpleMdx,
                AbilityVisual.RicardoEnergyBurstMdx,
                AbilityVisual.RicardoBoom92Mdx,
                AbilityVisual.RicardoZarakiCrackMdx,
                AbilityVisual.RicardoDustGaraaMdx,
                AbilityVisual.RicardoDilieBigMdx,
                AbilityVisual.RicardoGuardSphereMdx,
                AbilityVisual.RicardoGuiPaiChargeMdx,
                AbilityVisual.RicardoOpmPurpleMdx,
                AbilityVisual.RicardoKamniLiteMdx,
                AbilityVisual.RicardoDajiPurpleMdx,
                AbilityVisual.RicardoDarkDustFastMdx,
                AbilityVisual.RicardoSaberPurpleMdx,
                AbilityVisual.RicardoDarkFlashMdx,
                AbilityVisual.RicardoShockwaveBMdx,
            },
        };
        static readonly HeroVisual Bruno = new HeroVisual
        {
            Name = "БРУНО БУЧЧАРАТИ",
            ShortName = "БРУНО",
            RoleSubtitle = "Стенд Sticky Fingers · Молнии в земле и стенах",
            AccentColor = new Color(0.24f, 0.56f, 0.96f, 1f),
            Portrait = "Hud/bruno_portrait",
            TopBanner = "Hud/bruno_top",
            Effects = new[]
            {
                AbilityVisual.ParryEffect,
                AbilityVisual.StunEffect,
            },
        };
        static readonly HeroVisual BrunoStand = new HeroVisual
        {
            Name = "STICKY FINGERS",
            ShortName = "STICKY FINGERS",
            RoleSubtitle = "Стенд Бруно Буччарати",
            AccentColor = new Color(0.24f, 0.56f, 0.96f, 1f),
            Portrait = "Hud/bruno_portrait",
            TopBanner = "Hud/bruno_top",
        };
        static readonly HeroVisual Rohan = new HeroVisual
        {
            Name = "РОХАН КИШИБЕ",
            ShortName = "РОХАН",
            RoleSubtitle = "Стенд Heaven's Door · Страницы и правила",
            AccentColor = new Color(0.28f, 0.84f, 0.56f, 1f),
            Portrait = "Hud/rohan_portrait",
            TopBanner = "Hud/rohan_top",
            Effects = new[]
            {
                AbilityVisual.StunEffect,
            },
        };
        static readonly HeroVisual RohanStand = new HeroVisual
        {
            Name = "HEAVEN'S DOOR",
            ShortName = "HEAVEN'S DOOR",
            RoleSubtitle = "Стенд Рохана Кишибе",
            AccentColor = new Color(0.28f, 0.84f, 0.56f, 1f),
            Portrait = "Hud/rohan_portrait",
            TopBanner = "Hud/rohan_top",
        };
        static readonly HeroVisual TohnoShiki = new HeroVisual
        {
            Name = "ТОНО ШИКИ",
            ShortName = "ШИКИ",
            RoleSubtitle = "Две стойки · Мистические глаза и эволюция формы",
            AccentColor = new Color(0.28f, 0.44f, 0.88f, 1f),
            Portrait = "Hud/tohno_portrait",
            GlitchPortrait = "Hud/nanaya_portrait",
            TopBanner = "Hud/tohno_top",
            Effects = new[]
            {
                AbilityVisual.ParryEffect,
                AbilityVisual.StunEffect,
                AbilityVisual.TohnoSajuSlashRedMdx,
                AbilityVisual.TohnoSajuDeathLineRedMdx,
                AbilityVisual.SatsujinkiDiveRingMdx,
                AbilityVisual.SatsujinkiImpactWebMdx,
                AbilityVisual.SatsujinkiFissureTelegraphMdx,
                AbilityVisual.SatsujinkiFissureCleaveMdx,
                AbilityVisual.TrueTohnoOrgiaMdx,
                AbilityVisual.TrueTohnoSlash1Mdx,
                AbilityVisual.TrueTohnoSlash2Mdx,
                AbilityVisual.TrueTohnoStarGlintMdx,
                AbilityVisual.PureNanayaOpenerModelMdx,
                AbilityVisual.PureNanayaStanceMdx,
                AbilityVisual.PureNanayaThrowSlashMdx,
                "abilities/spells/other/stampede/stampedemissiledeath.mdx",
                "abilities/weapons/ancientprotectormissile/ancientprotectormissile.mdx",
                "garena/blood_by_wood_effect_blood_biaoxue_2.mdx",
                "particles/main/heroes/nanaya/nanaya_f2/test_part_small1.vpcf",
                "war3mapimported/!blood-special-2.mdx",
                "war3mapimported/-!shikieye3!-.mdx",
                "war3mapimported/[spell]hakkestart.mdx",
                "war3mapimported/[spell]hakkestartorigin.mdx",
                "war3mapimported/27.mdx",
                "war3mapimported/az_dg01_zi.mdx",
                "war3mapimported/baozha.mdx",
                "war3mapimported/basicstrikenanaya.mdx",
                "war3mapimported/bbb.mdx",
                "war3mapimported/blackblink.mdx",
                "war3mapimported/blood-boom.mdx",
                "war3mapimported/cf2.mdx",
                "war3mapimported/chongfeng2.mdx",
                "war3mapimported/coarse slash blue.mdx",
                "war3mapimported/coarse slash zi2.mdx",
                "war3mapimported/deathanimve.mdx",
                "war3mapimported/e_basicstrike_blue.mdx",
                "war3mapimported/e224.mdx",
                "war3mapimported/fuzzystomp.mdx",
                "war3mapimported/hero_skeletonking_n2s_e_sta12r.mdx",
                "war3mapimported/hero_skeletonking_n2s_e_star.mdx",
                "war3mapimported/ice2.mdx",
                "war3mapimported/k3.mdx",
                "war3mapimported/k4.mdx",
                "war3mapimported/kuriyamaq.mdx",
                "war3mapimported/metal_bat_blink.mdx",
                "war3mapimported/metal_bat_gather.mdx",
                "war3mapimported/mr.war3_xz4_zi.mdx",
                "war3mapimported/nitu.mdx",
                "war3mapimported/phantomassassin_c1.mdx",
                "war3mapimported/phantomassassin_c3a.mdx",
                "war3mapimported/qi1.mdx",
                "war3mapimported/qqqqq.mdx",
                "war3mapimported/qqqqqr.mdx",
                "war3mapimported/re1.mdx",
                "war3mapimported/re211.mdx",
                "war3mapimported/shiki knive.mdx",
                "war3mapimported/shikindg.mdx",
                "war3mapimported/shikindg2.mdx",
                "war3mapimported/slash_sb3.mdx",
                "war3mapimported/sprint_cast_base.mdx",
                "war3mapimported/supershinythingy.mdx",
                "war3mapimported/white-qiquan.mdx",
                "war3mapimported/windweak(thicker).mdx",
                "war3mapimported/wos_1baise_4p1.mdx",
                "war3mapimported/wos_mdx_effect_mirrorimage_black.mdx",
                "war3mapimported/wos_vfx_darkslash.mdx",
                "war3mapimported/zhanji-blue-shu.mdx",
                "war3mapimported/zhanji-bluex-shu.mdx",
                "war3mapimported/zhanji-bluex-shu2.mdx",
            },
        };
        static readonly HeroVisual TohnoShikiSchizo = new HeroVisual
        {
            Name = TohnoShiki.Name,
            ShortName = TohnoShiki.ShortName,
            RoleSubtitle = TohnoShiki.RoleSubtitle,
            AccentColor = TohnoShiki.AccentColor,
            Portrait = TohnoShiki.Portrait,
            GlitchPortrait = TohnoShiki.GlitchPortrait,
            TopBanner = "Hud/tohno_d",
            Effects = TohnoShiki.Effects,
        };
        static readonly HeroVisual SatsujinkiShiki = new HeroVisual
        {
            Name = TohnoShiki.Name,
            ShortName = TohnoShiki.ShortName,
            RoleSubtitle = TohnoShiki.RoleSubtitle,
            AccentColor = TohnoShiki.AccentColor,
            Portrait = "Hud/satsujinki_portrait",
            TopBanner = "Hud/satsujinki_d",
            Effects = TohnoShiki.Effects,
        };
        static readonly HeroVisual NanayaShiki = new HeroVisual
        {
            Name = TohnoShiki.Name,
            ShortName = TohnoShiki.ShortName,
            RoleSubtitle = TohnoShiki.RoleSubtitle,
            AccentColor = TohnoShiki.AccentColor,
            Portrait = "Hud/nanaya_portrait",
            TopBanner = "Hud/nanaya_top",
            Effects = TohnoShiki.Effects,
        };
        static readonly HeroVisual Valencina = new HeroVisual
        {
            Name = "ВАЛЕНСИНА",
            ShortName = "ВАЛЕНСИНА",
            RoleSubtitle = "Наставница Большого Пальца · Предвидение, разгон и золотые удары в ритм",
            AccentColor = HudTheme.Gold,
            Portrait = "Hud/valencina_portrait",
            TopBanner = "Hud/valencina_top",

            Effects = new[]
            {
                AbilityVisual.ParryEffect,
                AbilityVisual.StunEffect,
            },
        };
        static readonly HeroVisual Kira = new HeroVisual
        {
            Name = "ЙОШИКАГЕ КИРА",
            ShortName = "КИРА",
            RoleSubtitle = "Стенд Killer Queen · Векторный подрыв, рикошеты мин и петля судьбы",
            AccentColor = new Color(0.82f, 0.42f, 0.94f, 1f),
            Portrait = "Hud/kira_portrait",
            TopBanner = "Hud/kira_top",
            Effects = new[]
            {
                AbilityVisual.ParryEffect,
                AbilityVisual.StunEffect,
            },
        };
        static readonly HeroVisual KiraStand = new HeroVisual
        {
            Name = "KILLER QUEEN",
            ShortName = "KILLER QUEEN",
            RoleSubtitle = "Стенд Йошикаге Киры",
            AccentColor = new Color(0.94f, 0.54f, 0.86f, 1f),
            Portrait = "Hud/kira_portrait",
            TopBanner = "Hud/kira_top",
        };
        static readonly HeroVisual SheerHeartAttack = new HeroVisual
        {
            Name = "SHEER HEART ATTACK",
            ShortName = "SHEER HEART ATTACK",
            RoleSubtitle = "Вторая бомба Killer Queen",
            AccentColor = new Color(0.32f, 0.62f, 0.98f, 1f),
            Portrait = "Hud/kira_f",
            TopBanner = "Hud/kira_f",
        };
        static readonly HeroVisual Okada = new HeroVisual
        {
            Name = "ОКАДА ИДЗО",
            ShortName = "ОКАДА",
            RoleSubtitle = "Хитокири Тосы · Парирование и кража приёмов, иайдо-клоны и дуэль Симацукэна",
            AccentColor = new Color(0.86f, 0.24f, 0.28f, 1f),
            Portrait = "Hud/okada_portrait",
            TopBanner = "Hud/okada_top",
            Effects = new[]
            {
                AbilityVisual.ParryEffect,
                AbilityVisual.StunEffect,
            },
        };
        static readonly HeroVisual OkadaSteelRhythm = new HeroVisual
        {
            Name = Okada.Name,
            ShortName = Okada.ShortName,
            RoleSubtitle = Okada.RoleSubtitle,
            AccentColor = Okada.AccentColor,
            Portrait = Okada.Portrait,
            TopBanner = "Hud/okada_top_parry",
            Effects = Okada.Effects,
        };
        static readonly HeroVisual RyougiShiki = new HeroVisual
        {
            Name = "РЁГИ ШИКИ",
            ShortName = "РЁГИ",
            RoleSubtitle = "Полигон · Рикошетные броски, рывки к клинкам, перепрыгивание и бумеранг",
            AccentColor = new Color(0.28f, 0.78f, 0.94f, 1f),
            Effects = new[]
            {
                AbilityVisual.ParryEffect,
                AbilityVisual.StunEffect,
                RyougiShikiFx.MdxCrimsonDashCone,
                RyougiShikiFx.MdxMysticSever,
                RyougiShikiFx.MdxCutSilver,
                RyougiShikiFx.MdxFlashLine,
            },
        };
        static readonly HeroVisual Hassan = new HeroVisual
        {
            Name = "ХАССАН ПРОКЛЯТОЙ РУКИ",
            ShortName = "ХАССАН",
            RoleSubtitle = "Старец Горы · Сокрытие присутствия, отравленные кинжалы и Забания",
            AccentColor = new Color(0.84f, 0.18f, 0.34f, 1f),
            Portrait = "Hud/hassan_portrait",
            TopBanner = "Hud/hassan_top",
            Effects = new[]
            {
                AbilityVisual.ParryEffect,
                AbilityVisual.StunEffect,
                HassanLoadoutView.MdxHitBlood,
                HassanLoadoutView.MdxPoisonSplash,
                HassanLoadoutView.MdxZabaniyaUnseal,
                HassanLoadoutView.MdxCloakAirBreak,
                HassanLoadoutView.MdxHeartCrushBurst,
                HassanLoadoutView.MdxSandVortex,
                HassanLeapFx.MdxAirBreak,
                HassanLeapFx.MdxGroundWind,
                HassanLeapFx.MdxPressureRing,
                HassanLeapFx.MdxFlightSheath,
                HassanLeapFx.MdxSwirlWind,
                HassanLoadoutView.VpcfWindVortex,
                HassanLoadoutView.VpcfCrimsonCharge,
                HassanLoadoutView.VpcfCrushBlood,
                HassanLoadoutView.VpcfCrushBloodMist,
                HassanDelusionFx.VpcfPierceThrust,
                HassanDelusionFx.VpcfArterialCrit,
                HassanDelusionFx.MdxBloodSpray,
            },
        };
        static readonly HeroVisual KnifeTrap = new HeroVisual
        {
            Name = "ЛОВУШКА С НОЖАМИ",
            ShortName = "ЛОВУШКА",
            RoleSubtitle = "Скрытая ловушка Хассана · 1 ед. здоровья, бросок кинжала по отравленному врагу",
            AccentColor = new Color(0.84f, 0.18f, 0.34f, 1f),
            Portrait = "Hud/hassan_f",
        };
        static readonly HeroVisual Unknown = new HeroVisual { Name = "ГЕРОЙ", ShortName = "ГЕРОЙ" };

        public static HeroVisual For(Unit unit, bool isOwnerViewer = true) =>
            For(unit, world: null, isOwnerViewer: isOwnerViewer);

        public static HeroVisual For(Unit unit, Simulation world, bool isOwnerViewer = true)
        {
            if (unit == null) return Unknown;
            if (unit.Loadout == Loadouts.DarkSakura)
                return world != null && world.Rounds.AngraMainyu.IsDarkSakuraModelUnlocked ? DarkSakura : BlackShadow;
            if (unit.Loadout == Loadouts.TohnoShiki)
            {
                if (TohnoShikiD.IsSatsujinki(unit)) return SatsujinkiShiki;
                if (TohnoShikiD.IsPureNanaya(unit)) return NanayaShiki;
                if (TohnoShikiD.IsSchizoRoute(unit) && isOwnerViewer) return TohnoShikiSchizo;
            }
            if (unit.Loadout == Loadouts.Okada && unit.HasTalent(OkadaTalents.SteelRhythm))
                return OkadaSteelRhythm;
            return For(unit.Loadout, world);
        }

        public static HeroVisual For(string loadout, Simulation world) =>
            loadout == Loadouts.DarkSakura && world != null && world.Rounds.AngraMainyu.IsDarkSakuraModelUnlocked
                ? DarkSakura
                : For(loadout);

        public static HeroVisual For(string loadout) => loadout switch
        {
            Loadouts.Ikki => Ikki,
            Loadouts.Zenitsu => Zenitsu,
            Loadouts.Vespa => Vespa,
            Loadouts.LiShuwen => LiShuwen,
            Loadouts.LeiHeng => LeiHeng,
            Loadouts.MetalBat => MetalBat,
            Loadouts.Hei => Hei,
            Loadouts.Billy => Billy,
            Loadouts.Ricardo => Ricardo,
            Loadouts.Bruno => Bruno,
            Loadouts.BrunoStand => BrunoStand,
            Loadouts.Rohan => Rohan,
            Loadouts.RohanStand => RohanStand,
            Loadouts.TohnoShiki => TohnoShiki,
            Loadouts.Valencina => Valencina,
            Loadouts.Kira => Kira,
            Loadouts.KiraStand => KiraStand,
            Loadouts.SheerHeartAttack => SheerHeartAttack,
            Loadouts.Okada => Okada,
            Loadouts.RyougiShiki => RyougiShiki,
            Loadouts.Hassan => Hassan,
            Loadouts.KnifeTrap => KnifeTrap,
            Loadouts.Kiritsugu => Kiritsugu,
            Loadouts.Rin => Rin,
            Loadouts.Ilyasviel => Ilyasviel,
            Loadouts.Len => Len,
            Loadouts.Shiro => Shiro,
            Loadouts.DarkSakura => BlackShadow,
            Loadouts.AngraGrail => AngraGrail,
            _ => Unknown,
        };
    }
}
