using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public static class ItemVisual
    {
        public static readonly string[] Effects =
        {
            "particles/items2_fx/refresher.vpcf",
            "particles/main/items/pig_brick/pig_brick.vpcf",
            "particles/main/items/fate_pig/pig_fate.vpcf",
            "particles/valve/techies/techies_land_mine_explode.vpcf",
            "particles/main/items/tohsaka_tokiomi/tohsaka_tokiomi.vpcf",
            "particles/main/items/bat/phantom_assassin_phantom_strike_end.vpcf",
            "particles/main/items/kagebunshin/naruto_kagebunshin_poof.vpcf",
            "particles/valve/other/items_fx/immunity_sphere_buff.vpcf",
            "particles/main/items/dante_clock/shrine_recharge_timer.vpcf",
            "particles/main/items/strashilka/strashilka_bait.vpcf",
            "particles/valve/techies/techies_stasis_trap_explode.vpcf",
            "particles/main/emoji/bo_sinn.vpcf",
            "particles/main/vfx/vfx_hit_red.vpcf",
            "particles/main/items/strashilka/strashilka_realnostrashno.vpcf",
            AbilityVisual.VespaBleedMdx,
        };

        static readonly Dictionary<string, Texture2D> iconCache = new Dictionary<string, Texture2D>();

        static Texture2D LoadIcon(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (!iconCache.TryGetValue(path, out var tex))
            {
                tex = Resources.Load<Texture2D>(path);
                iconCache[path] = tex;
            }
            return tex;
        }

        public static Texture2D RelicTokenIcon => LoadIcon("Hud/item_hero_relic");

        public static Texture2D IconOf(ItemId id) => id switch
        {
            ItemId.IkkiRelic => LoadIcon("Hud/item_ikki_relic"),
            ItemId.ZenitsuRelic => LoadIcon("Hud/item_zenitsu_relic"),
            ItemId.VespaRelic => LoadIcon("Hud/item_vespa_relic"),
            ItemId.LiShuwenRelic => LoadIcon("Hud/item_li_shuwen_relic"),
            ItemId.LeiHengRelic => LoadIcon("Hud/item_lei_heng_relic"),
            ItemId.MetalBatRelic => LoadIcon("Hud/item_metal_bat_relic"),
            ItemId.ZelretchSword => LoadIcon("Hud/item_zelretch_sword"),
            ItemId.PigBrick => LoadIcon("Hud/item_pig_brick"),
            ItemId.PigBrickPoint => LoadIcon("Hud/item_pig_brick_point"),
            ItemId.GuardCharm => LoadIcon("Hud/item_guard_charm"),
            ItemId.VanishStep => LoadIcon("Hud/item_vanish_step"),
            ItemId.TohsakaTokiomi => LoadIcon("Hud/item_tohsaka_tokiomi"),
            ItemId.Bat => LoadIcon("Hud/item_bat"),
            ItemId.Kawarimi => LoadIcon("Hud/item_kawarimi"),
            ItemId.WardObserver => LoadIcon("Hud/item_ward_observer"),
            ItemId.WardSentry => LoadIcon("Hud/item_ward_sentry"),
            ItemId.FatePig => LoadIcon("Hud/item_fate_pig"),
            ItemId.DanteClock => LoadIcon("Hud/item_dante_clock"),
            ItemId.BlackMarketGuard => LoadIcon("Hud/item_black_market_guard"),
            ItemId.BlinkDagger => LoadIcon("Hud/item_blink_dagger"),
            ItemId.Contract => LoadIcon("Hud/item_contract"),
            ItemId.DustOfAppearance => LoadIcon("Hud/item_dust_of_appearance"),
            ItemId.Strashilka => LoadIcon("Hud/item_ward_sentry"),
            ItemId.TeterivBeer => LoadIcon("Hud/item_teteriv_beer"),
            _ => null,
        };

        public static string TitleOf(ItemId id) => id switch
        {
            ItemId.IkkiRelic => "Реликвия Икки",
            ItemId.ZenitsuRelic => "Реликвия Зеницу",
            ItemId.VespaRelic => "Distortion detective",
            ItemId.LiShuwenRelic => "Реликвия Ли Шувэня",
            ItemId.LeiHengRelic => "Tributary Cigars",
            ItemId.MetalBatRelic => "Несокрушимая Стальная Бита",
            ItemId.ZelretchSword => "Меч Зельретча",
            ItemId.PigBrick => "Свиной кирпич (цель)",
            ItemId.PigBrickPoint => "Свиной кирпич (направл.)",
            ItemId.GuardCharm => "Оберег защиты",
            ItemId.VanishStep => "Шаг в тень",
            ItemId.TohsakaTokiomi => "Талисман Тосаки",
            ItemId.Bat => "Летучая мышь",
            ItemId.Kawarimi => "Каварими",
            ItemId.WardObserver => "Observer Ward",
            ItemId.WardSentry => "Sentry Ward",
            ItemId.FatePig => "Свинья Судьбы",
            ItemId.DanteClock => "Часы Данте",
            ItemId.BlackMarketGuard => "Страж реакции (Чёрный рынок)",
            ItemId.BlinkDagger => "Блинк Даггер",
            ItemId.Contract => "Контракт (НЕ СВО)",
            ItemId.DustOfAppearance => "Даст прозрения",
            ItemId.Strashilka => "Страшилка",
            ItemId.TeterivBeer => "Пиво \"Тетерiв\"",
            _ => "Предмет",
        };

        public static string DescribeItem(ItemId id, Simulation world, Unit hero)
        {
            switch (id)
            {
                case ItemId.IkkiRelic:
                    return "Открывает комбо Итто Шура (G) и при получении даёт +1 жёлтый и +1 красный талант на выбор. Не передаётся.";
                case ItemId.ZenitsuRelic:
                    return "Открывает комбо Восхождение грома (G) и при получении даёт +1 жёлтый и +1 красный талант на выбор. Не передаётся.";
                case ItemId.VespaRelic:
                    return "Открывает комбо Rend Space (G) и при получении даёт +1 жёлтый и +1 красный талант на выбор. Не передаётся.";
                case ItemId.LiShuwenRelic:
                    return "Открывает комбо Без второго удара (G) и при получении даёт +1 жёлтый и +1 красный талант на выбор. Не передаётся.";
                case ItemId.LeiHengRelic:
                    return "Открывает комбо Безупречный Шквал Истребителя Тигров (G) и при получении даёт +1 жёлтый и +1 красный талант на выбор. Не передаётся.";
                case ItemId.MetalBatRelic:
                    return "Открывает комбо Гранд-Слэм: Свирепое Избиение Дракона (G) и при получении даёт +1 жёлтый и +1 красный талант на выбор. Не передаётся.";
                case ItemId.ZelretchSword:
                {
                    var master = world?.GetMaster(hero);
                    bool upg = master?.MasterUpgraded == true;
                    bool comboOff = upg && MasterProvisionPassive.Of(master)?.DisableZelretchComboRefresh == true;
                    return upg
                        ? (comboOff
                            ? $"Улучшенная Рин (обновление комбо G отключено пассивкой Рин): сбрасывает КД всех способностей и предметов, кроме комбо, и восстанавливает умения «раз за раунд». Свой КД равен сумме сброшенных КД (или {ItemCatalog.ZelretchEmptyCooldown:0} с, если КД не было)."
                            : $"Улучшенная Рин: сбрасывает КД всех способностей и предметов (включая комбо; можно отключить кликом по пассивке Рин) и восстанавливает умения «раз за раунд». Свой КД равен сумме сброшенных КД (или {ItemCatalog.ZelretchEmptyCooldown:0} с, если КД не было).")
                        : $"Сбрасывает КД всех способностей и предметов героя, кроме комбо и самого меча. Перезарядка {ItemCatalog.ZelretchCooldown:0} с.";
                }
                case ItemId.PigBrick:
                    return $"LVL 1 (наведённый, дальность {ItemCatalog.CastRange(id):0}, {ItemCatalog.PigBrickCharges} зар., общий КД {ItemCatalog.PigBrickCooldown:0} с): наносит {ItemCatalog.PigBrickDamage:0} маг. урона, оглушает на {ItemCatalog.PigBrickStunDuration:0.#} с и слегка отталкивает. Складывается в стопку.";
                case ItemId.PigBrickPoint:
                    return $"LVL 1 (скиллшот {ItemCatalog.PigBrickPointDistance:0} u, {ItemCatalog.PigBrickCharges} зар., общий КД {ItemCatalog.PigBrickCooldown:0} с): летит в точку, наносит {ItemCatalog.PigBrickDamage:0} маг. урона, оглушает на {ItemCatalog.PigBrickStunDuration:0.#} с и слегка отталкивает. Складывается в стопку.";
                case ItemId.GuardCharm:
                    return $"Постоянная круговая защита LVL {ItemCatalog.GuardCharmLevel} на {ItemCatalog.GuardCharmDuration:0} с (КД {ItemCatalog.GuardCharmCooldown:0} с). Не заменяет защиту способностей и не ломается при пробитии.";
                case ItemId.VanishStep:
                    return $"Задержка {ItemCatalog.VanishStepHideDelay:0.#} с (сбивается оглушением), затем скрывает героя с неуязвимостью на {ItemCatalog.VanishStepHideDuration:0} с и переносит на {ItemCatalog.VanishStepBlinkRange:0} u к точке (КД {ItemCatalog.VanishStepCooldown:0} с).";
                case ItemId.TohsakaTokiomi:
                    return $"Реакция ({ItemCatalog.ReactionCharmDuration:0.#} с, общий КД {ItemCatalog.ReactionCharmCooldown:0} с): урон > {ItemCatalog.ReactionCharmThreshold:0} снимает дебаффы и оглушает врагов в радиусе {ItemCatalog.TohsakaRadius:0} u на {ItemCatalog.TohsakaStunDuration:0.#} с.";
                case ItemId.Bat:
                    return $"Реакция ({ItemCatalog.ReactionCharmDuration:0.#} с, общий КД {ItemCatalog.ReactionCharmCooldown:0} с): урон > {ItemCatalog.ReactionCharmThreshold:0} снимает дебаффы и телепортирует героя за спину атакующего ({ItemCatalog.BatBehindDistance:0} u).";
                case ItemId.Kawarimi:
                    return $"Реакция ({ItemCatalog.ReactionCharmDuration:0.#} с, общий КД {ItemCatalog.ReactionCharmCooldown:0} с): урон > {ItemCatalog.ReactionCharmThreshold:0} снимает дебаффы и мгновенно переносит в случайную точку ({ItemCatalog.KawarimiMinRadius:0}–{ItemCatalog.KawarimiMaxRadius:0} u).";
                case ItemId.WardObserver:
                    return $"Устанавливает Observer Ward в точке (цена {ItemCatalog.Cost(id):N0}, запас команды {ItemCatalog.ObserverWardMaxStock} шт., +1 каждые {ItemCatalog.WardRestockInterval:0} с; дальность {ItemCatalog.CastRange(id):0}, живёт {ItemCatalog.WardObserverLifetime:0} с, 3 удара для уничтожения, пропадает в конце раунда). Складывается в стопку. Можно покупать в любой точке карты.";
                case ItemId.WardSentry:
                    return $"Устанавливает Sentry Ward (цена {ItemCatalog.Cost(id):N0}, запас команды {ItemCatalog.SentryWardMaxStock} шт., +1 каждые {ItemCatalog.WardRestockInterval:0} с; дальность {ItemCatalog.CastRange(id):0}, живёт {ItemCatalog.WardSentryLifetime:0} с, 2 удара для уничтожения, пропадает в конце раунда): раскрывает невидимых врагов в радиусе {ItemCatalog.WardSentryTrueSightRange:0} u. Складывается в стопку. Можно покупать в любой точке карты.";
                case ItemId.DustOfAppearance:
                    return $"Расходник (складывается в стопку, КД {ItemCatalog.DustCooldown:0} с, можно купить везде): раскрывает невидимых врагов в радиусе {ItemCatalog.DustRadius:0} u на {ItemCatalog.DustDuration:0} с (5 с против улучшенной Лен).";
                case ItemId.FatePig:
                    return $"Чёрный рынок · всегда LVL 3 (1 зар.): летит к точке {ItemCatalog.FatePigChargeTime:0} с, накапливая заряд, затем взрывается по ВСЕМ юнитам (до {ItemCatalog.FatePigMaxDamage:0} урона, {ItemCatalog.FatePigMaxRadius:0} u, {ItemCatalog.FatePigMaxStun:0} с стана). При парировании отражается без взрыва. Складывается в стопку.";
                case ItemId.DanteClock:
                    return $"Чёрный рынок (КД {ItemCatalog.DanteClockCooldown:0} с): запоминает текущее ХП (и заряд Зеницу) на {ItemCatalog.DanteClockDuration:0} с. По истечении возвращает ХП и воскрешает на месте гибели, если не развеять сильным диспелом.";
                case ItemId.BlackMarketGuard:
                    return "Чёрный рынок (постоянный бафф, нельзя скопировать Проекцией Широ): усиливает талисманы реакции — Тосака лечит на 25% макс. ХП и даёт +15% маг. сопротивления на 10 с; Каварими даёт 3.5 с несбиваемой действиями невидимости, +30% скорости и +30% обзора; Летучая мышь оглушает атакующего на 0.35 с, даёт 5 с обзора по нему и повторный блинк через 1 с (игнорируя КД 20 с).";
                case ItemId.BlinkDagger:
                    return $"Чёрный рынок (1 зар., КД {ItemCatalog.BlinkDaggerCooldown:0} с): мгновенно телепортирует к точке на расстояние до {ItemCatalog.BlinkDaggerRange:0} и даёт невидимость на {ItemCatalog.BlinkDaggerInvisDuration:0.#} с. Ломается и исчезает после использования или получения урона.";
                case ItemId.Contract:
                    return $"Чёрный рынок (фиолетовый тир, 1 зар., КД {ItemCatalog.ContractCooldown:0} с, можно применить в фазу закупки): выбор вражеского героя на следующий раунд. Исчезает после использования (КД сохраняется на герое). Оба героя видят друг друга в тумане войны (без обзора союзников вокруг цели), получают ×2 урона от союзников партнёра по контракту, а при нанесении урона друг другу получают {ItemCatalog.ContractMirrorDamagePercent:0}% зеркального урона (может убить).";
                case ItemId.Strashilka:
                    return $"Чёрный рынок (1 зар., дальность {ItemCatalog.CastRange(id):0}): ставит сундук-мину (радиус {ItemCatalog.StrashilkaRadius:0} u). Враги внутри получают {ItemCatalog.StrashilkaStunDuration:0.#} с стана и блок печатей, а сзади прибегает Охотник с серией ударов и броском.";
                case ItemId.TeterivBeer:
                    return $"Расходник (складывается в стопку, КД {ItemCatalog.TeterivBeerCooldown:0} с): восстанавливает {ItemCatalog.TeterivBeerHealTotal:0} ХП за {ItemCatalog.TeterivBeerDuration:0.#} с. Эффект сбивается при получении урона. Можно покупать в любой точке карты.";
                default:
                    return "";
            }
        }

        public static Texture2D GrailBoonIcon(int boon) => boon switch
        {
            RoundState.BoonStats => LoadIcon("Hud/grail_avarice"),
            RoundState.BoonEmpoweredSeals => LoadIcon("Hud/grail_replenishment"),
            RoundState.BoonMasterUpgrade => LoadIcon("Hud/grail_prosperity"),
            _ => null,
        };

        public static string GrailBoonTitle(int boon) => boon switch
        {
            RoundState.BoonStats => "Осколок алчности",
            RoundState.BoonEmpoweredSeals => "Осколок наполнения",
            RoundState.BoonMasterUpgrade => "Осколок процветания",
            _ => "Дар Грааля",
        };

        public static string GrailBoonDescription(int boon) => boon switch
        {
            RoundState.BoonStats => $"1 осколок: навсегда +{RoundState.GrailStatBonus:0} ко всем атрибутам героя (Сила, Ловкость, Интеллект).",
            RoundState.BoonEmpoweredSeals => "1 осколок: усиливает Командные Печати (стоимость −1, Q без лимита дальности, W вдвое дальше, E вдвое сильнее, D длится 1 с, сильный диспел).",
            RoundState.BoonMasterUpgrade => "1 осколок: открывает улучшение вашего Мастера.",
            _ => "",
        };
    }
}
