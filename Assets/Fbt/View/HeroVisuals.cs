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
        public string Portrait;
        public string TopBanner;
        public string[] Effects = System.Array.Empty<string>();

        Texture2D cachedPortrait, cachedTopBanner;
        bool portraitLoaded, topBannerLoaded;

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
        // Created by ChatGPT/Codex.
        static readonly HeroVisual Zenitsu = new HeroVisual
        {
            Name = "АГАЦУМА ЗЕНИЦУ",
            ShortName = "ЗЕНИЦУ",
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
        static readonly HeroVisual Kiritsugu = new HeroVisual
        {
            Name = "ЭМИЯ КИРИЦУГУ",
            ShortName = "КИРИЦУГУ",
            Portrait = "Hud/kiritsugu_portrait",
            Effects = new[]
            {
                AbilityVisual.SealQPreviewEffect,
                AbilityVisual.SealQWEffect,
                AbilityVisual.SealEEffect,
                AbilityVisual.SealDEffect,
                AbilityVisual.KiritsuguDashEffect,
                AbilityVisual.KiritsuguBulletStartEffect,
                AbilityVisual.KiritsuguBulletEffect,
                AbilityVisual.KiritsuguHitEffect,
                AbilityVisual.KiritsuguMarkEffect,
            },
        };
        static readonly HeroVisual Rin = new HeroVisual
        {
            Name = "ТОСАКА РИН",
            ShortName = "РИН",
            Portrait = "Hud/rin_portrait",
            Effects = new[]
            {
                AbilityVisual.SealQPreviewEffect,
                AbilityVisual.SealQWEffect,
                AbilityVisual.SealEEffect,
                AbilityVisual.SealDEffect,
                AbilityVisual.RinShotStartEffect,
                AbilityVisual.RinShotEffect,
                AbilityVisual.RinStoneEffect,
                "particles/items2_fx/refresher.vpcf",
            },
        };
        static readonly HeroVisual Ilyasviel = new HeroVisual
        {
            Name = "ИЛЛИЯСФИЛЬ",
            ShortName = "ИЛЛИЯ",
            Portrait = "Hud/ilyasviel_portrait",
            Effects = new[]
            {
                AbilityVisual.SealQPreviewEffect,
                AbilityVisual.SealQWEffect,
                AbilityVisual.SealEEffect,
                AbilityVisual.SealDEffect,
                AbilityVisual.IlyaCastEffect,
                AbilityVisual.IlyaCompleteEffect,
                AbilityVisual.HeraclesAppearEffect,
                AbilityVisual.HeraclesRoarEffect,
                AbilityVisual.HeraclesChargeEffect,
                AbilityVisual.HeraclesHitEffect,
            },
        };
        static readonly HeroVisual Len = new HeroVisual
        {
            Name = "ЛЕН",
            ShortName = "ЛЕН",
            Portrait = "Hud/len_portrait",
            Effects = new[]
            {
                AbilityVisual.SealQPreviewEffect,
                AbilityVisual.SealQWEffect,
                AbilityVisual.SealEEffect,
                AbilityVisual.SealDEffect,
                AbilityVisual.LenDashEffect,
                AbilityVisual.LenSweepEffect,
                AbilityVisual.LenCloneEffect,
                AbilityVisual.LenHitImpulseEffect,
            },
        };
        static readonly HeroVisual Unknown = new HeroVisual { Name = "ГЕРОЙ", ShortName = "ГЕРОЙ" };

        // Created by ChatGPT/Codex.
        public static HeroVisual For(string loadout) => loadout switch
        {
            Loadouts.Ikki => Ikki,
            Loadouts.Zenitsu => Zenitsu,
            Loadouts.Kiritsugu => Kiritsugu,
            Loadouts.Rin => Rin,
            Loadouts.Ilyasviel => Ilyasviel,
            Loadouts.Len => Len,
            _ => Unknown,
        };
    }
}
