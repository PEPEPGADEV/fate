using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public static class ItemVisual
    {
        public const string DoomShroomMdx = "war3mapimported/doomshroom.mdx";
        public const string DoomShroomBoomMdx = "war3mapimported/az_wsy_misslie.mdx";
        public const string KaleidoscopeDepartMdx = "file00005388.mdx";
        public const string KaleidoscopeArriveMdx = "file00005387.mdx";
        public const string SquashCrackMdx = "war3mapimported/fbt-dilie2.mdx";
        public const string SquashDustMdx = "war3mapimported/fuzzystomp.mdx";
        public const string HitogamiRatMdx = "units/critters/rat/rat.mdx";
        public const string HitogamiRatBlastMdx = "abilities/spells/other/acidbomb/bottleimpact.mdx";
        public const string HitogamiRatPoisonMdx = "abilities/spells/undead/plaguecloud/plaguecloudcaster.mdx";
        public const string NanatsuyoruCutMdx = "war3mapimported/re2.mdx";
        public const string NanatsuyoruSliceSfx = "TohnoShiki/YY-GQG";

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
            DoomShroomMdx,
            DoomShroomBoomMdx,
            KaleidoscopeDepartMdx,
            KaleidoscopeArriveMdx,
            SquashCrackMdx,
            SquashDustMdx,
            HitogamiRatMdx,
            HitogamiRatBlastMdx,
            HitogamiRatPoisonMdx,
            NanatsuyoruCutMdx,
        };

        static readonly Dictionary<string, Texture2D> iconCache = new Dictionary<string, Texture2D>();

        static Texture2D LoadIcon(string path) => HudAssets.LoadTexture(path);

        static Texture2D LoadMegaIcon(ItemId id, ItemId first, ItemId second)
        {
            string key = $"__mega_{(int)id}";
            if (iconCache.TryGetValue(key, out var cached)) return cached;
            var texA = IconOf(first);
            var texB = IconOf(second);
            if (texA == null) return texB;
            if (texB == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                iconCache[key] = texA;
                return texA;
            }
            var built = BuildCompositeMegaIcon(texA, texB);
            iconCache[key] = built != null ? built : texA;
            return iconCache[key];
        }

        static Texture2D BuildCompositeMegaIcon(Texture2D texA, Texture2D texB)
        {
            const int Size = 128;
            var pixA = ReadTexturePixels(texA, Size);
            var pixB = ReadTexturePixels(texB, Size);
            if (pixA == null || pixB == null) return null;

            var outPix = new Color32[Size * Size];
            var seamCyan = new Color(0.32f, 0.90f, 1.00f, 1f);
            var seamGold = new Color(1.00f, 0.78f, 0.28f, 1f);
            var frameGold = new Color(0.95f, 0.64f, 0.22f, 1f);
            var frameInner = new Color(0.28f, 0.84f, 1.00f, 1f);

            for (int y = 0; y < Size; y++)
            {
                float ny = (y + 0.5f) / Size;
                for (int x = 0; x < Size; x++)
                {
                    float nx = (x + 0.5f) / Size;
                    // Unity Texture2D y=0 is bottom; upper-left has (ny > nx), lower-right has (ny < nx).
                    float diag = ny - nx;
                    int idx = y * Size + x;
                    Color c = diag >= 0f ? (Color)pixA[idx] : (Color)pixB[idx];

                    float absDiag = Mathf.Abs(diag);
                    if (absDiag < 0.048f)
                    {
                        float t = 1f - absDiag / 0.048f;
                        float mix = Mathf.Clamp01((nx + ny) * 0.5f);
                        var seam = Color.Lerp(seamCyan, seamGold, mix);
                        float glow = absDiag < 0.014f ? 0.92f : t * t * 0.72f;
                        c = Color.Lerp(c, seam, glow);
                    }

                    int edge = Mathf.Min(Mathf.Min(x, Size - 1 - x), Mathf.Min(y, Size - 1 - y));
                    if (edge < 3)
                        c = Color.Lerp(c, frameGold, edge < 2 ? 0.92f : 0.65f);
                    else if (edge < 5)
                        c = Color.Lerp(c, frameInner, 0.42f);

                    c.a = 1f;
                    outPix[idx] = c;
                }
            }

            var result = new Texture2D(Size, Size, TextureFormat.RGBA32, mipChain: false)
            {
                name = $"MegaItemIcon_{texA.name}_{texB.name}",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            result.SetPixels32(outPix);
            result.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return result;
        }

        static Color32[] ReadTexturePixels(Texture2D src, int size)
        {
            var rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            try
            {
                Graphics.Blit(src, rt);
                RenderTexture.active = rt;
                var scratch = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
                scratch.ReadPixels(new Rect(0, 0, size, size), 0, 0, recalculateMipMaps: false);
                var pixels = scratch.GetPixels32();
                ViewRuntimeUtils.DestroySafe(scratch);
                return pixels;
            }
            catch
            {
                return null;
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        internal static float DisplayedCooldown(Unit hero, in ItemSlot item, out BatRecastModifier recast)
        {
            recast = item.Id == ItemId.Bat ? BatRecastModifier.Of(hero) : null;
            if (recast != null && recast.CanRecastNow) return 0f;
            if (recast != null && recast.LockoutRemaining > 0f) return recast.LockoutRemaining;
            return item.IsEmpty ? 0f : item.CooldownRemaining;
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
            ItemId.BillyRelic => LoadIcon("Hud/item_billy_relic"),
            ItemId.RicardoRelic => LoadIcon("Hud/item_ricardo_relic"),
            ItemId.HeiRelic => LoadIcon("Hud/item_hei_relic") ?? LoadIcon("Hud/item_hero_relic"),
            ItemId.BrunoRelic => LoadIcon("Hud/item_bruno_relic") ?? LoadIcon("Hud/item_hero_relic"),
            ItemId.RohanRelic => LoadIcon("Hud/item_rohan_relic") ?? LoadIcon("Hud/item_hero_relic"),
            ItemId.ValencinaRelic => LoadIcon("Hud/item_valencina_relic") ?? LoadIcon("Hud/item_hero_relic"),
            ItemId.KiraRelic => LoadIcon("Hud/item_kira_relic") ?? LoadIcon("Hud/item_hero_relic"),
            ItemId.OkadaRelic => LoadIcon("Hud/item_okada_relic") ?? LoadIcon("Hud/item_hero_relic"),
            ItemId.LancelotRelic => LoadIcon("Hud/item_lancelot_relic") ?? LoadIcon("Hud/item_hero_relic"),
            ItemId.ZelretchSword => LoadIcon("Hud/item_zelretch_sword"),
            ItemId.PigBrick => LoadIcon("Hud/item_pig_brick"),
            ItemId.PigBrickPoint => LoadIcon("Hud/item_pig_brick_point"),
            ItemId.GuardCharm => LoadIcon("Hud/item_guard_charm"),
            ItemId.VanishStep => LoadIcon("Hud/item_vanish_step"),
            ItemId.Kaleidoscope => LoadIcon("Hud/item_kaleidoscope"),
            ItemId.TohsakaTokiomi => LoadIcon("Hud/item_tohsaka_tokiomi"),
            ItemId.Bat => LoadIcon("Hud/item_bat"),
            ItemId.Kawarimi => LoadIcon("Hud/item_kawarimi"),
            ItemId.DoomShroom => LoadIcon("Hud/item_doom_shroom"),
            ItemId.HitogamiRat => LoadIcon("Hud/item_hitogami_rat"),
            ItemId.Squash => LoadIcon("Hud/item_squash"),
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
            ItemId.CraftBeer => LoadIcon("Hud/item_craft_beer"),
            ItemId.MegaPigShroom => LoadMegaIcon(ItemId.MegaPigShroom, ItemId.FatePig, ItemId.DoomShroom),
            ItemId.MegaStrashilkaSquash => LoadMegaIcon(ItemId.MegaStrashilkaSquash, ItemId.Strashilka, ItemId.Squash),
            ItemId.MegaBlinkShroom => LoadMegaIcon(ItemId.MegaBlinkShroom, ItemId.BlinkDagger, ItemId.DoomShroom),
            ItemId.DuelTagIn => LoadIcon("Hud/item_duel_tag_in"),
            ItemId.DuelSquashRain => LoadIcon("Hud/duel_squash_rain"),
            ItemId.DuelSquashSquad => LoadIcon("Hud/duel_squash_squad"),
            ItemId.BigBob or ItemId.DuelBigBob => LoadIcon("Hud/duel_big_bob") ?? LoadIcon("Hud/item_squash"),
            ItemId.DuelTomato => LoadIcon("Hud/item_duel_tomato"),
            ItemId.MegaShadowGuard => LoadMegaIcon(ItemId.MegaShadowGuard, ItemId.GuardCharm, ItemId.VanishStep),
            ItemId.PepsiCan => LoadIcon("Hud/item_pepsi_can"),
            ItemId.ColaCan => LoadIcon("Hud/item_cola_can"),
            ItemId.BigPepsiCan => LoadIcon("Hud/item_big_pepsi_can"),
            ItemId.Nanatsuyoru => LoadIcon("Hud/item_nanatsuyoru"),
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
            ItemId.BillyRelic => "THE THUNDERER",
            ItemId.RicardoRelic => "Книга мести",
            ItemId.HeiRelic => "Маска Чёрного Жнеца",
            ItemId.BrunoRelic => "Реликвия Бруно",
            ItemId.RohanRelic => "Реликвия Рохана",
            ItemId.ValencinaRelic => "Реликвия Валенсины",
            ItemId.KiraRelic => "Фотография отца и Стрела",
            ItemId.OkadaRelic => "Катана Хитокири",
            ItemId.LancelotRelic => "Реликвия Ланселота",
            ItemId.ZelretchSword => "Меч Зельретча",
            ItemId.PigBrick => "Свиной кирпич (цель)",
            ItemId.PigBrickPoint => "Свиной кирпич (направл.)",
            ItemId.GuardCharm => "Оберег защиты",
            ItemId.VanishStep => "Шаг в тень",
            ItemId.Kaleidoscope => "Калейдоскоп",
            ItemId.TohsakaTokiomi => "Талисман Тосаки",
            ItemId.Bat => "Летучая мышь",
            ItemId.Kawarimi => "Каварими",
            ItemId.DoomShroom => "Взрывной гриб",
            ItemId.HitogamiRat => "Апостол Хитогами",
            ItemId.Squash => "Кабачок",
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
            ItemId.CraftBeer => "Пиво",
            ItemId.MegaPigShroom => "Грибосвин Судьбы",
            ItemId.MegaStrashilkaSquash => "Кабачковая Страшилка",
            ItemId.MegaBlinkShroom => "Взрывной Блинк",
            ItemId.MegaShadowGuard => "Оберег Теней",
            ItemId.DuelTagIn => "Билет врыва на арену",
            ItemId.DuelSquashRain => "Кабачковый дождь",
            ItemId.DuelSquashSquad => "Кабачковая братва",
            ItemId.BigBob or ItemId.DuelBigBob => "Большой Боб",
            ItemId.DuelTomato => "Помидоры с трибуны",
            ItemId.PepsiCan => "Банка Пепси",
            ItemId.ColaCan => "Банка Колы",
            ItemId.BigPepsiCan => "Большая банка Пепси",
            ItemId.Nanatsuyoru => "Нанацуёру",
            _ => "Предмет",
        };

        public static string DescribeItem(ItemId id, Simulation world, Unit hero)
        {
            switch (id)
            {
                case ItemId.IkkiRelic:
                    return DescribeRelic("Итто Шура (G)");
                case ItemId.ZenitsuRelic:
                    return DescribeRelic("Восхождение грома (G)");
                case ItemId.VespaRelic:
                    return DescribeRelic("Rend Space (G)");
                case ItemId.LiShuwenRelic:
                    return DescribeRelic("Без второго удара (G)");
                case ItemId.LeiHengRelic:
                    return DescribeRelic("Безупречный Шквал Истребителя Тигров (G)");
                case ItemId.MetalBatRelic:
                    return DescribeRelic("Гранд-Слэм: Свирепое Избиение Дракона (G)");
                case ItemId.BillyRelic:
                    return DescribeRelic("Шесть выстрелов (G)");
                case ItemId.RicardoRelic:
                    return DescribeRelic("COMPLETE AND TOTAL EXTERMINATION (G)");
                case ItemId.HeiRelic:
                    return DescribeRelic("Ночь Чёрного Жнеца (G)");
                case ItemId.BrunoRelic:
                    return DescribeRelic("МЫ ТОЖЕ ОДНИ ПРИДЁМ (G)");
                case ItemId.RohanRelic:
                    return DescribeRelic("«Но я отказываюсь!» (G)");
                case ItemId.ValencinaRelic:
                    return DescribeRelic("Disposal (G)");
                case ItemId.KiraRelic:
                    return DescribeRelic("Третья бомба: Bites the Dust (G)");
                case ItemId.OkadaRelic:
                    return DescribeRelic("Симацукэн: Приговор Хитокири (G)");
                case ItemId.LancelotRelic:
                    return DescriptionBlocks.Create()
                        .Summary("Открывает комбо «Безумие (G)». Если применить реликвию, над Ланселотом появится конь. На бой это не влияет.")
                        .Stat("Перезарядка", DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.LancelotRelicCooldown, "0")))
                        .Stat("Таланты", $"{DescriptionBlocks.Accent("+1 жёлтый")} · {DescriptionBlocks.Ctrl("+1 красный")} {DescriptionBlocks.Muted("при получении")}")
                        .Note("Персональная реликвия · не передаётся.")
                        .ToString();
                case ItemId.ZelretchSword:
                {
                    var master = world?.GetMaster(hero);
                    bool upg = master?.MasterUpgraded == true;
                    bool comboOff = upg && MasterProvisionPassive.Of(master)?.DisableZelretchComboRefresh == true;
                    var desc = DescriptionBlocks.Create()
                        .Summary("Мгновенно сбрасывает перезарядку всех способностей и предметов героя.");
                    if (upg)
                    {
                        desc.Stat("Своя перезарядка", $"сумма сброшенных перезарядок {DescriptionBlocks.Muted($"(минимум {DescriptionBlocks.Sec(ItemCatalog.ZelretchEmptyCooldown, "0")})")}")
                            .Note("Не сбрасывает перезарядку другого Меча Зельретча.")
                            .Talent("yellow", "УЛУЧШЕННАЯ РИН",
                                comboOff
                                    ? "Сбрасывает умения «раз за раунд»; обновление комбо G отключено пассивной способностью Рин."
                                    : "Сбрасывает также комбо G и умения «раз за раунд» (обновление комбо отключается кликом по пассивной способности Рин).");
                    }
                    else
                    {
                        desc.Stat("Перезарядка", DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.ZelretchCooldown, "0")))
                            .Note("Не сбрасывает комбо G и другой Меч Зельретча.");
                    }
                    return desc.ToString();
                }
                case ItemId.PigBrick:
                    return DescriptionBlocks.Create()
                        .Summary("Выпускает наведённый снаряд в выбранного врага и снимает с него базовые усиления.")
                        .Stat("Урон", DescriptionBlocks.Damage(ItemCatalog.PigBrickDamage, null, isPure: false))
                        .Stat("Контроль", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(ItemCatalog.PigBrickStunDuration, "0.#"))} {DescriptionBlocks.Muted("· отбрасывание")} {DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.PigBrickKnockbackDistance, "0"))}")
                        .Stat("Развеивание", $"{DescriptionBlocks.Guard("лёгкое")} {DescriptionBlocks.Muted("(снимает базовые усиления с цели)")}")
                        .Stat("Дальность", DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.CastRange(id), "0")))
                        .Note($"Общая перезарядка с направленным кирпичом ({DescriptionBlocks.Sec(ItemCatalog.PigBrickCooldown, "0")}) · складывается в стопку · вне базы ×1.5 (только в инвентарь).")
                        .ToString();
                case ItemId.PigBrickPoint:
                    return DescriptionBlocks.Create()
                        .Summary("Выпускает снаряд в указанном направлении и поражает первого врага на пути.")
                        .Stat("Урон", DescriptionBlocks.Damage(ItemCatalog.PigBrickDamage, null, isPure: false))
                        .Stat("Контроль", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(ItemCatalog.PigBrickStunDuration, "0.#"))} {DescriptionBlocks.Muted("· отбрасывание")} {DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.PigBrickKnockbackDistance, "0"))}")
                        .Stat("Дальность", DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.PigBrickPointDistance, "0")))
                        .Note($"Общая перезарядка с наведённым кирпичом ({DescriptionBlocks.Sec(ItemCatalog.PigBrickCooldown, "0")}) · складывается в стопку · вне базы ×1.5 (только в инвентарь).")
                        .ToString();
                case ItemId.GuardCharm:
                    return DescriptionBlocks.Create()
                        .Summary("Накладывает постоянную круговую защиту вокруг героя.")
                        .Stat("Защита", $"{DescriptionBlocks.Guard($"LVL {ItemCatalog.GuardCharmLevel}")} {DescriptionBlocks.Muted("· круговая (360°)")}")
                        .Stat("Длительность", DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.GuardCharmDuration, "0.#")))
                        .Note("Не заменяет защиту способностей и не ломается при пробитии.")
                        .ToString();
                case ItemId.VanishStep:
                    return DescriptionBlocks.Create()
                        .Summary("После короткой задержки скрывает героя с полной неуязвимостью и переносит в выбранную точку.")
                        .Stat("Задержка", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.VanishStepHideDelay, "0.#"))} {DescriptionBlocks.Muted("(прерывается оглушением)")}")
                        .Stat("Скрытие", $"{DescriptionBlocks.Guard(DescriptionBlocks.Sec(ItemCatalog.VanishStepHideDuration, "0.#"))} {DescriptionBlocks.Muted("· полная неуязвимость")}")
                        .Stat("Дальность", DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.VanishStepBlinkRange, "0")))
                        .ToString();
                case ItemId.Kaleidoscope:
                    return DescriptionBlocks.Create()
                        .Summary("Отмечает текущую позицию героя. По истечении времени снимает оглушение и мгновенно возвращает героя в отмеченную точку.")
                        .Stat("Задержка возврата", DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.KaleidoscopeDuration, "0.#")))
                        .Stat("Уязвимость", $"{DescriptionBlocks.Ctrl($"+{DescriptionBlocks.Num(ItemCatalog.KaleidoscopeDamageAmpPercent, "0")}%")} получаемого урона во время действия")
                        .Stat("При возврате", $"{DescriptionBlocks.Guard("снимает оглушение")} {DescriptionBlocks.Muted("и прерывает отбрасывание")}")
                        .Note("Мгновенное применение без прерывания подготовки · не снимается развеиванием · отменяется при смерти героя.")
                        .ToString();
                case ItemId.TohsakaTokiomi:
                {
                    var desc = DescriptionBlocks.Create()
                        .Summary("При получении существенного урона снимает негативные эффекты и оглушает всех врагов вокруг героя.")
                        .Stat("Окно реакции", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.ReactionCharmDuration, "0.#"))} {DescriptionBlocks.Muted($"· порог > {DescriptionBlocks.Num(ItemCatalog.ReactionCharmThreshold, "0")} за удар или ≥ {DescriptionBlocks.Num(ItemCatalog.ReactionCharmAccumulatedThreshold, "0")} суммарно")}")
                        .Stat("Контроль", $"оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(ItemCatalog.TohsakaStunDuration, "0.#"))} {DescriptionBlocks.Muted("· радиус")} {DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.TohsakaRadius, "0"))}")
                        .Note($"Общая перезарядка всех талисманов реакции ({DescriptionBlocks.Sec(ItemCatalog.ReactionCharmCooldown, "0")}).");
                    if (hero != null && hero.HasBlackMarketGuard)
                        desc.Talent("yellow", "УСИЛЕНИЕ · СТРАЖ РЕАКЦИИ",
                            $"Восстанавливает {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(ItemCatalog.TohsakaGuardHealFraction * 100f, "0")}%")} макс. здоровья и даёт {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(ItemCatalog.TohsakaGuardMagicResist * 100f, "0")}%")} маг. сопротивления на {DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.TohsakaGuardDuration, "0"))}.",
                            "Hud/item_black_market_guard");
                    return desc.ToString();
                }
                case ItemId.Bat:
                {
                    var desc = DescriptionBlocks.Create()
                        .Summary("При получении существенного урона снимает негативные эффекты и переносит героя за спину атакующего.")
                        .Stat("Окно реакции", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.ReactionCharmDuration, "0.#"))} {DescriptionBlocks.Muted($"· порог > {DescriptionBlocks.Num(ItemCatalog.ReactionCharmThreshold, "0")} за удар или ≥ {DescriptionBlocks.Num(ItemCatalog.ReactionCharmAccumulatedThreshold, "0")} суммарно")}")
                        .Stat("Перенос", $"за спину атакующего {DescriptionBlocks.Muted($"(дистанция {DescriptionBlocks.Num(ItemCatalog.BatBehindDistance, "0")})")}")
                        .Note($"Общая перезарядка всех талисманов реакции ({DescriptionBlocks.Sec(ItemCatalog.ReactionCharmCooldown, "0")}).");
                    if (hero != null && hero.HasBlackMarketGuard)
                        desc.Talent("yellow", "УСИЛЕНИЕ · СТРАЖ РЕАКЦИИ",
                            $"Оглушает атакующего на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(ItemCatalog.BatGuardMicroStunDuration, "0.##"))}, раскрывает его на {DescriptionBlocks.Guard(DescriptionBlocks.Sec(ItemCatalog.BatGuardVisionDuration, "0"))} и открывает повторный перенос через {DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.BatGuardRecastLockout, "0"))}.",
                            "Hud/item_black_market_guard");
                    return desc.ToString();
                }
                case ItemId.Kawarimi:
                {
                    var desc = DescriptionBlocks.Create()
                        .Summary("При получении существенного урона снимает негативные эффекты, мгновенно переносит героя в случайную точку поблизости и даёт короткую невидимость.")
                        .Stat("Окно реакции", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.ReactionCharmDuration, "0.#"))} {DescriptionBlocks.Muted($"· порог > {DescriptionBlocks.Num(ItemCatalog.ReactionCharmThreshold, "0")} за удар или ≥ {DescriptionBlocks.Num(ItemCatalog.ReactionCharmAccumulatedThreshold, "0")} суммарно")}")
                        .Stat("Перенос / невидимость", $"{DescriptionBlocks.Val($"{DescriptionBlocks.Num(ItemCatalog.KawarimiMinRadius, "0")}–{DescriptionBlocks.Num(ItemCatalog.KawarimiMaxRadius, "0")}")} · невидимость {DescriptionBlocks.Guard(DescriptionBlocks.Sec(ItemCatalog.KawarimiBaseInvisDuration, "0.#"))}")
                        .Note($"Общая перезарядка всех талисманов реакции ({DescriptionBlocks.Sec(ItemCatalog.ReactionCharmCooldown, "0")}).");
                    if (hero != null && hero.HasBlackMarketGuard)
                        desc.Talent("yellow", "УСИЛЕНИЕ · СТРАЖ РЕАКЦИИ",
                            $"Даёт {DescriptionBlocks.Guard(DescriptionBlocks.Sec(ItemCatalog.KawarimiGuardDuration, "0.#"))} несбиваемой действиями невидимости, {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(ItemCatalog.KawarimiGuardMoveSpeedPercent, "0")}%")} скорости передвижения и {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(ItemCatalog.KawarimiGuardVisionPercent, "0")}%")} обзора.",
                            "Hud/item_black_market_guard");
                    return desc.ToString();
                }
                case ItemId.DoomShroom:
                    return DescriptionBlocks.Create()
                        .Summary($"Пассивно: при смерти героя на месте гибели появляется растущий гриб, который взрывается через {DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.DoomShroomFuseDuration, "0.#"))}, нанося магический урон и оглушая всех вокруг.")
                        .Stat("Центр взрыва", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.DoomShroomInnerRadius, "0"))} {DescriptionBlocks.Muted("·")} {DescriptionBlocks.Damage(ItemCatalog.DoomShroomInnerDamage, null, isPure: false)} {DescriptionBlocks.Muted("· оглушение")} {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(ItemCatalog.DoomShroomInnerStun, "0.#"))}")
                        .Stat("Внешнее кольцо", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.DoomShroomOuterRadius, "0"))} {DescriptionBlocks.Muted("·")} {DescriptionBlocks.Damage(ItemCatalog.DoomShroomOuterDamage, null, isPure: false)} {DescriptionBlocks.Muted("· оглушение")} {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(ItemCatalog.DoomShroomOuterStun, "0.#"))}")
                        .Note("Расходуется при срабатывании · срабатывает только из основного инвентаря · задевает и союзников.")
                        .ToString();
                case ItemId.HitogamiRat:
                {
                    float tickDmg = ItemCatalog.HitogamiRatPoisonDps * ItemCatalog.HitogamiRatPoisonTickInterval;
                    float totalPoison = ItemCatalog.HitogamiRatPoisonDps * ItemCatalog.HitogamiRatPoisonDuration;
                    return DescriptionBlocks.Create()
                        .Summary($"Заражает выбранное здание крысой Хитогами. Когда враг проходит рядом со зданием, крыса выбегает, преследует его до {DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.HitogamiRatChaseLifetime, "0.#"))}, запрыгивает на голову, раздувается {DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.HitogamiRatInflateDuration, "0.##"))} и взрывается по площади, нанося магический урон и заражая ядом всех врагов в радиусе взрыва.")
                        .Stat("Заражение здания", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.CastRange(id), "0"))} {DescriptionBlocks.Muted("· срабатывание в радиусе")} {DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.HitogamiRatTriggerRadius, "0"))} {DescriptionBlocks.Muted("от стен здания")}")
                        .Stat("Погоня", $"до {DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.HitogamiRatChaseLifetime, "0.#"))} {DescriptionBlocks.Muted("· скорость")} {DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.HitogamiRatMoveSpeed, "0"))}")
                        .Stat("Взрыв по площади", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.HitogamiRatExplosionRadius, "0"))} {DescriptionBlocks.Muted("·")} {DescriptionBlocks.Damage(ItemCatalog.HitogamiRatExplosionDamage, null, isPure: false)}")
                        .Stat("Заражение ядом", $"{DescriptionBlocks.Damage(tickDmg, null, isPure: false)} {DescriptionBlocks.Muted($"каждые {DescriptionBlocks.Sec(ItemCatalog.HitogamiRatPoisonTickInterval, "0.##")} ({DescriptionBlocks.Num(ItemCatalog.HitogamiRatPoisonDps, "0")}/с) в течение")} {DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.HitogamiRatPoisonDuration, "0.#"))} {DescriptionBlocks.Muted($"(всего {DescriptionBlocks.Num(totalPoison, "0")} · всем задетым врагам)")}")
                        .Note("Скрыта от врагов до срабатывания · не прерывает способности и не оглушает · яд снимается развеиванием · не даёт обзора · пропадает в конце раунда · складывается в стопку.")
                        .ToString();
                }
                case ItemId.Squash:
                {
                    float airTime = ItemCatalog.SquashRiseDuration + ItemCatalog.SquashFallDuration;
                    return DescriptionBlocks.Create()
                        .Summary("Высаживает на землю Кабачок. Заметив видимого врага поблизости, он оборачивается с реакцией, приседает, высоко подпрыгивает и падает сверху.")
                        .Stat("Прямое попадание", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.SquashDirectRadius, "0"))} {DescriptionBlocks.Muted("·")} {DescriptionBlocks.Damage(ItemCatalog.SquashDirectDamage, null, isPure: false)} {DescriptionBlocks.Muted("· оглушение")} {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(ItemCatalog.SquashDirectStunDuration, "0.#"))} {DescriptionBlocks.Muted("· впечатывает в блин")}")
                        .Stat("Вокруг точки удара", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.SquashImpactRadius, "0"))} {DescriptionBlocks.Muted("·")} {DescriptionBlocks.Damage(ItemCatalog.SquashDamage, null, isPure: false)} {DescriptionBlocks.Muted("· оглушение")} {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(ItemCatalog.SquashStunDuration, "0.#"))}")
                        .Stat("Обнаружение / прыжок", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.SquashDetectionRadius, "0"))} {DescriptionBlocks.Muted("· макс. прыжок")} {DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.SquashMaxJumpRange, "0"))}")
                        .Stat("Тайминги / жизнь", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.SquashLookDuration, "0.##"))} взгляд → {DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.SquashPreLaunchDuration, "0.##"))} присед → {DescriptionBlocks.Val(DescriptionBlocks.Sec(airTime, "0.##"))} прыжок · {DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.SquashLifetime, "0"))}")
                        .Stat("Дальность посадки", DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.CastRange(id), "0")))
                        .Note("Виден врагам · не даёт обзора · складывается в стопку · исчезает после удара или в конце раунда.")
                        .ToString();
                }
                case ItemId.WardObserver:
                    return DescriptionBlocks.Create()
                        .Summary("Устанавливает в точке наблюдательный вард, дающий обзор команде.")
                        .Stat("Дальность / жизнь", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.CastRange(id), "0"))} {DescriptionBlocks.Muted("·")} {DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.WardObserverLifetime, "0"))}")
                        .Stat("Прочность", $"{DescriptionBlocks.Val("3")} удара для уничтожения")
                        .Stat("Запас команды", $"{DescriptionBlocks.Val($"{ItemCatalog.ObserverWardMaxStock} шт.")} {DescriptionBlocks.Muted($"· +1 каждые {DescriptionBlocks.Sec(ItemCatalog.WardRestockInterval, "0")}")}")
                        .Note("Пропадает в конце раунда · складывается в стопку · вне базы ×1.5 (только в инвентарь).")
                        .ToString();
                case ItemId.WardSentry:
                    return DescriptionBlocks.Create()
                        .Summary("Устанавливает сторожевой вард, раскрывающий невидимых врагов и вражеские варды.")
                        .Stat("Истинное зрение", $"радиус {DescriptionBlocks.Guard(DescriptionBlocks.Num(ItemCatalog.WardSentryTrueSightRange, "0"))}")
                        .Stat("Дальность / жизнь", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.CastRange(id), "0"))} {DescriptionBlocks.Muted("·")} {DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.WardSentryLifetime, "0"))}")
                        .Stat("Прочность / запас", $"{DescriptionBlocks.Val("2")} удара · запас {DescriptionBlocks.Val($"{ItemCatalog.SentryWardMaxStock} шт.")} {DescriptionBlocks.Muted($"(+1 / {DescriptionBlocks.Sec(ItemCatalog.SentryWardRestockInterval, "0")})")}")
                        .Note("Пропадает в конце раунда · складывается в стопку · вне базы ×1.5 (только в инвентарь).")
                        .ToString();
                case ItemId.DustOfAppearance:
                    return DescriptionBlocks.Create()
                        .Summary("Раскрывает всех невидимых врагов вокруг героя.")
                        .Stat("Радиус", DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.DustRadius, "0")))
                        .Stat("Длительность", $"{DescriptionBlocks.Guard(DescriptionBlocks.Sec(ItemCatalog.DustDuration, "0"))} {DescriptionBlocks.Muted($"({DescriptionBlocks.Sec(ItemCatalog.DustDuration * 0.5f, "0")} против улучшенной Лен)")}")
                        .Note("Складывается в стопку · вне базы ×1.5 (только в инвентарь).")
                        .ToString();
                case ItemId.TeterivBeer:
                    return DescriptionBlocks.Create()
                        .Summary("Постепенно восстанавливает здоровье героя.")
                        .Stat("Лечение", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(ItemCatalog.TeterivBeerHealTotal, "0")} HP")} {DescriptionBlocks.Muted($"за {DescriptionBlocks.Sec(ItemCatalog.TeterivBeerDuration, "0.#")}")}")
                        .Note("Прерывается при получении урона · складывается в стопку · вне базы ×1.5 (только в инвентарь).")
                        .ToString();
                case ItemId.FatePig:
                    return DescriptionBlocks.Create()
                        .Summary("Летит к выбранной точке, накапливая заряд, затем взрывается и поражает всех вокруг (включая союзников).")
                        .Stat("Накопление", DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.FatePigChargeTime, "0.#")))
                        .Stat("Макс. урон", $"до {DescriptionBlocks.Damage(ItemCatalog.FatePigMaxDamage, null, isPure: false)}")
                        .Stat("Зона и контроль", $"радиус до {DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.FatePigMaxRadius, "0"))} {DescriptionBlocks.Muted("· оглушение до")} {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(ItemCatalog.FatePigMaxStun, "0.#"))}")
                        .Note("Всегда LVL 3 · при парировании отражается без взрыва · складывается в стопку.")
                        .ToString();
                case ItemId.DanteClock:
                    return DescriptionBlocks.Create()
                        .Summary("Запоминает текущее здоровье (и уникальный ресурс: заряд Зеницу, Боевой дух, патроны Билли, чернила Рохана, длительность «Убийцы людей» Окады) и по окончании действия возвращает его, воскрешая героя на месте гибели.")
                        .Stat("Длительность", DescriptionBlocks.Guard(DescriptionBlocks.Sec(ItemCatalog.DanteClockDuration, "0.#")))
                        .Note("Снимается лёгким развеиванием; не воскрешает при принудительной смерти от эффекта бессмертия.")
                        .ToString();
                case ItemId.BlackMarketGuard:
                    return DescriptionBlocks.Create()
                        .Summary("Постоянно усиливает все три талисмана реакции героя.")
                        .TalentPoints("yellow", "ТАЛИСМАН ТОСАКИ", "Hud/item_tohsaka_tokiomi",
                            $"Восстанавливает {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(ItemCatalog.TohsakaGuardHealFraction * 100f, "0")}%")} макс. здоровья.",
                            $"Даёт {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(ItemCatalog.TohsakaGuardMagicResist * 100f, "0")}%")} маг. сопротивления на {DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.TohsakaGuardDuration, "0"))}.")
                        .TalentPoints("yellow", "КАВАРИМИ", "Hud/item_kawarimi",
                            $"Несбиваемая действиями невидимость на {DescriptionBlocks.Guard(DescriptionBlocks.Sec(ItemCatalog.KawarimiGuardDuration, "0.#"))}.",
                            $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(ItemCatalog.KawarimiGuardMoveSpeedPercent, "0")}%")} скорости передвижения и {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(ItemCatalog.KawarimiGuardVisionPercent, "0")}%")} обзора.")
                        .TalentPoints("yellow", "ЛЕТУЧАЯ МЫШЬ", "Hud/item_bat",
                            $"Оглушает атакующего на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(ItemCatalog.BatGuardMicroStunDuration, "0.##"))} и раскрывает его на {DescriptionBlocks.Guard(DescriptionBlocks.Sec(ItemCatalog.BatGuardVisionDuration, "0"))}.",
                            $"Открывает повторный перенос через {DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.BatGuardRecastLockout, "0"))} {DescriptionBlocks.Muted("(игнорируя КД 20\u00A0с)")}.")
                        .Note("Постоянный эффект · нельзя скопировать Проекцией Широ.")
                        .ToString();
                case ItemId.BlinkDagger:
                    return DescriptionBlocks.Create()
                        .Summary("Мгновенно переносит героя к выбранной точке и даёт короткую невидимость.")
                        .Stat("Дальность", $"до {DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.BlinkDaggerRange, "0"))}")
                        .Stat("Невидимость", DescriptionBlocks.Guard(DescriptionBlocks.Sec(ItemCatalog.BlinkDaggerInvisDuration, "0.#")))
                        .Note("Одноразовый: исчезает после применения · не пропадает при получении урона.")
                        .ToString();
                case ItemId.Contract:
                    return DescriptionBlocks.Create()
                        .Summary("Назначает вражеского героя целью контракта на следующий раунд. После применения исчезает (перезарядка сохраняется на герое).")
                        .Stat("Взаимный обзор", "видят друг друга сквозь туман войны (без области вокруг)")
                        .Stat("Урон от союзников", $"{DescriptionBlocks.Accent($"×{DescriptionBlocks.Num(ItemCatalog.ContractAllyDamageMultiplier, "0.#")}")} от союзников партнёра по контракту")
                        .Stat("Зеркальный урон", $"{DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(ItemCatalog.ContractMirrorDamagePercent, "0")}%")} друг другу {DescriptionBlocks.Muted("(может убить)")}")
                        .Note("Можно применять в фазе закупки · нельзя скопировать Проекцией Широ.")
                        .ToString();
                case ItemId.Strashilka:
                    return DescriptionBlocks.Create()
                        .Summary("Устанавливает скрытый от врагов сундук-мину (виден союзникам в невидимости). Враги внутри оглушаются с блокировкой печатей (длительность зависит от времени ожидания приманки), а сзади выбегает Охотник с серией ударов и броском.")
                        .Stat("Дальность / радиус", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.CastRange(id), "0"))} {DescriptionBlocks.Muted("· радиус мины")} {DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.StrashilkaRadius, "0"))}")
                        .Stat("Мина", $"оглушение и блок печатей {DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(ItemCatalog.StrashilkaMinStunDuration, "0.#")}–{DescriptionBlocks.Sec(ItemCatalog.StrashilkaStunDuration, "0.#")}")} {DescriptionBlocks.Muted($"(полная сила за {DescriptionBlocks.Sec(ItemCatalog.StrashilkaRampDuration, "0")})")}")
                        .Stat("Охотник", $"удары {DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.StrashilkaHitDamage, "0"))} {DescriptionBlocks.Muted($"(оглушение {DescriptionBlocks.Sec(ItemCatalog.StrashilkaHitStun, "0.#")})")} · бросок {DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.StrashilkaThrowDamage, "0"))} {DescriptionBlocks.Muted($"({DescriptionBlocks.Num(ItemCatalog.StrashilkaThrowDistance, "0")})")}")
                        .ToString();
                case ItemId.CraftBeer:
                    return DescriptionBlocks.Create()
                        .Summary($"Мгновенно восстанавливает {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(ItemCatalog.CraftBeerRefillPercent, "0")}%")} уникального ресурса героя. После применения исчезает (перезарядка сохраняется на герое).")
                        .Stat("Эффект", "Зеницу — +2.5/3 заряда · Веспа — +25% Син (+375) или прогресс выхода из Двойного Мэн · Ли Шувэнь — +25 Гармонии и/или Разрушения · Лэй Хэн — +2 патрона (обычные при пустом барабане) · Металлическая Бита — +25/37.5 Боевого духа · Билли — +2 патрона · Рикардо — +3 заряда пассивки · Рохан — +37.5 чернил (с талантом «Написать историю») · Окада — +2.5 с «Убийцы людей»")
                        .Note("Мгновенное применение без прерывания подготовки · не тратит одноразовую перезарядку Лэй Хэна · у Икки, Хэя, Бруно и Рохана без таланта «Написать историю» нет уникального ресурса · нельзя скопировать Проекцией Широ.")
                        .ToString();
                case ItemId.MegaPigShroom:
                    return DescriptionBlocks.Create()
                        .Summary("Запускает Свинью Судьбы с растущим на спине Взрывным грибом. По завершении полёта оба заряда взрываются вместе.")
                        .Stat("Взрыв свиньи", $"радиус до {DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.FatePigMaxRadius, "0"))} {DescriptionBlocks.Muted("· до")} {DescriptionBlocks.Damage(ItemCatalog.FatePigMaxDamage, null, isPure: false)} {DescriptionBlocks.Muted("· оглушение до")} {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(ItemCatalog.FatePigMaxStun, "0.#"))} {DescriptionBlocks.Muted("(задевает всех)")}")
                        .Stat("Взрыв гриба", $"центр {DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.DoomShroomInnerRadius, "0"))}: {DescriptionBlocks.Damage(ItemCatalog.DoomShroomInnerDamage, null, isPure: false)} · {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(ItemCatalog.DoomShroomInnerStun, "0.#"))} {DescriptionBlocks.Muted($"· кольцо {DescriptionBlocks.Num(ItemCatalog.DoomShroomOuterRadius, "0")}:")} {DescriptionBlocks.Damage(ItemCatalog.DoomShroomOuterDamage, null, isPure: false)} · {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(ItemCatalog.DoomShroomOuterStun, "0.#"))} {DescriptionBlocks.Muted("(задевает и союзников)")}")
                        .Stat("Накопление", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.FatePigChargeTime, "0.#"))} {DescriptionBlocks.Muted("· всегда LVL 3 · отражается при парировании")}")
                        .Note("Мега-предмет синтеза Широ (Свинья Судьбы + Взрывной гриб) · складывается в стопку.")
                        .ToString();
                case ItemId.MegaStrashilkaSquash:
                    return DescriptionBlocks.Create()
                        .Summary("Устанавливает скрытый от врагов сундук Страшилки, внутри которого спрятан Кабачок. При срабатывании на врагов обрушиваются оглушение с блокировкой печатей, выпрыгивающий прямо из сундука Кабачок и Охотник.")
                        .Stat("Сундук и Охотник", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.StrashilkaRadius, "0"))} · оглушение и блок печатей {DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(ItemCatalog.StrashilkaMinStunDuration, "0.#")}–{DescriptionBlocks.Sec(ItemCatalog.StrashilkaStunDuration, "0.#")}")} · серия Охотника")
                        .Stat("Кабачок", $"прямой удар {DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.SquashDirectRadius, "0"))}: {DescriptionBlocks.Damage(ItemCatalog.SquashDirectDamage, null, isPure: false)} · {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(ItemCatalog.SquashDirectStunDuration, "0.#"))} в блин {DescriptionBlocks.Muted($"· край {DescriptionBlocks.Num(ItemCatalog.SquashImpactRadius, "0")}:")} {DescriptionBlocks.Damage(ItemCatalog.SquashDamage, null, isPure: false)} · {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(ItemCatalog.SquashStunDuration, "0.#"))}")
                        .Stat("Дальность установки", DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.CastRange(id), "0")))
                        .Note("Мега-предмет синтеза Широ (Страшилка + Кабачок) · скрыт от врагов до срабатывания.")
                        .ToString();
                case ItemId.MegaBlinkShroom:
                    return DescriptionBlocks.Create()
                        .Summary($"Мгновенно переносит героя к выбранной точке с короткой невидимостью и оставляет на месте старта растущий Взрывной гриб ({DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.DoomShroomFuseDuration, "0.#"))}).")
                        .Stat("Перенос", $"до {DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.BlinkDaggerRange, "0"))} {DescriptionBlocks.Muted("· невидимость")} {DescriptionBlocks.Guard(DescriptionBlocks.Sec(ItemCatalog.BlinkDaggerInvisDuration, "0.#"))}")
                        .Stat("Гриб на старте", $"центр {DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.DoomShroomInnerRadius, "0"))}: {DescriptionBlocks.Damage(ItemCatalog.DoomShroomInnerDamage, null, isPure: false)} · {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(ItemCatalog.DoomShroomInnerStun, "0.#"))} {DescriptionBlocks.Muted($"· кольцо {DescriptionBlocks.Num(ItemCatalog.DoomShroomOuterRadius, "0")}:")} {DescriptionBlocks.Damage(ItemCatalog.DoomShroomOuterDamage, null, isPure: false)} · {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(ItemCatalog.DoomShroomOuterStun, "0.#"))}")
                        .Note("Мега-предмет синтеза Широ (Блинк Даггер + Взрывной гриб) · одноразовый · не пропадает при получении урона · гриб задевает и союзников.")
                        .ToString();
                case ItemId.MegaShadowGuard:
                    return DescriptionBlocks.Create()
                        .Summary("Мгновенно окружает героя постоянной круговой защитой и запускает уход в тень с полной неуязвимостью и переносом.")
                        .Stat("Круговая защита", $"{DescriptionBlocks.Guard($"LVL {ItemCatalog.GuardCharmLevel}")} на {DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.MegaShadowGuardDefenseDuration, "0.#"))} {DescriptionBlocks.Muted("(прикрывает задержку и 1 с после появления)")}")
                        .Stat("Уход в тень", $"задержка {DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.VanishStepHideDelay, "0.#"))} → скрытие {DescriptionBlocks.Guard(DescriptionBlocks.Sec(ItemCatalog.VanishStepHideDuration, "0.#"))} · перенос до {DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.VanishStepBlinkRange, "0"))}")
                        .Note("Мега-предмет синтеза Широ (Оберег защиты + Шаг в тень) · постоянный (не расходуется).")
                        .ToString();
                case ItemId.DuelTagIn:
                    return DescriptionBlocks.Create()
                        .Summary($"Мгновенно переносит союзного героя из комнаты ожидания к своему дуэлянту на поле боя на {DescriptionBlocks.Val(DescriptionBlocks.Sec(DuelState.TagInDuration, "0"))}, после чего возвращает обратно.")
                        .Stat("Длительность", DescriptionBlocks.Val(DescriptionBlocks.Sec(DuelState.TagInDuration, "0")))
                        .Stat("Общий КД союзников", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(DuelState.TagInTeamCooldown, "0"))} {DescriptionBlocks.Muted("(на врагов не действует)")}")
                        .Note("Одноразовый предмет из лавки свина-торговца («БОЛЬШИЕ ВЫИГРЫШИ») · используется только союзником во время боя дуэли · исчезает после окончания дуэли.")
                        .ToString();
                case ItemId.DuelSquashRain:
                    return DescriptionBlocks.Create()
                        .Summary($"Обрушивает с потолка пещеры дождь из падающих кабачков на {DescriptionBlocks.Val(DescriptionBlocks.Sec(DuelState.SquashRainDuration, "0"))} — кабачки сразу падают сверху, трясут камеру и наносят урон только врагам.")
                        .Stat("Длительность", DescriptionBlocks.Val(DescriptionBlocks.Sec(DuelState.SquashRainDuration, "0")))
                        .Stat("Урон / оглушение", $"{DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.SquashDirectDamage, "0"))} ({DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(ItemCatalog.SquashDirectStunDuration, "0.#"))}) в центре · {DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.SquashDamage, "0"))} ({DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(ItemCatalog.SquashStunDuration, "0.#"))}) по краю")
                        .Note("Одноразовый предмет из лавки свина (макс. 1 на команду) · не бьёт союзников · используется во время боя дуэли · исчезает после дуэли.")
                        .ToString();
                case ItemId.DuelSquashSquad:
                    return DescriptionBlocks.Create()
                        .Summary($"Призывает {DescriptionBlocks.Val(DuelState.SquashSquadCount.ToString())} союзных кабачков кольцом вокруг центрального круга захвата на {DescriptionBlocks.Val(DescriptionBlocks.Sec(DuelState.SquashSquadDuration, "0"))} — охраняют зону и прыгают на врагов.")
                        .Stat("Длительность", DescriptionBlocks.Val(DescriptionBlocks.Sec(DuelState.SquashSquadDuration, "0")))
                        .Stat("Охрана зоны", $"{DescriptionBlocks.Val(DuelState.SquashSquadCount.ToString())} кабачков по периметру круга")
                        .Note("Одноразовый предмет из лавки свина (макс. 1 на команду) · не бьёт союзников · используется во время боя дуэли · исчезает после дуэли.")
                        .ToString();
                case ItemId.DuelTomato:
                    return DescriptionBlocks.Create()
                        .Summary($"Швыряет сочный спелый помидор с трибуны в выбранную точку арены ({DescriptionBlocks.Val($"{DuelState.TomatoCharges} шт.")}).")
                        .Stat("Эффект", "Чисто визуальный — без урона, без эффектов, не клэшится и не сбивает способности")
                        .Note("Продаётся у свина-торговца («БОЛЬШИЕ ВЫИГРЫШИ») 1 раз за 500 з. · используется во время боя дуэли · исчезает после дуэли.")
                        .ToString();
                case ItemId.BigBob:
                    return DescriptionBlocks.Create()
                        .Summary($"Сбрасывает с неба в выбранную точку гигантского кабачка, который не исчезает после прыжка и {DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.BigBobLifetime, "0"))} преследует прыжками ближайшего врага (даже невидимого).")
                        .Stat("Дальность установки", DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.CastRange(id), "0")))
                        .Stat("Прямой удар", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(DuelState.BigBobDirectRadius, "0"))} · {DescriptionBlocks.Damage(DuelState.BigBobDirectDamage, null, isPure: false)} · {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(DuelState.BigBobDirectStunDuration, "0.#"))} {DescriptionBlocks.Muted("в блин")}")
                        .Stat("Край удара", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(DuelState.BigBobImpactRadius, "0"))} · {DescriptionBlocks.Damage(DuelState.BigBobSplashDamage, null, isPure: false)} · {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(DuelState.BigBobSplashStunDuration, "0.#"))}")
                        .Stat("Преследование", $"дальность прыжка {DescriptionBlocks.Val(DescriptionBlocks.Num(DuelState.BigBobHopRange, "0"))} · длительность {DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.BigBobLifetime, "0"))} {DescriptionBlocks.Muted("· без LVL")}")
                        .Stat("Общий КД команды", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.BigBobCooldown, "0"))} {DescriptionBlocks.Muted("(на врагов не действует)")}")
                        .Note($"Одноразовый · не бьёт союзников · исчезает через {DescriptionBlocks.Sec(ItemCatalog.BigBobLifetime, "0")} или в конце раунда · отключён на арене события «Дуэль».")
                        .ToString();
                case ItemId.DuelBigBob:
                    return DescriptionBlocks.Create()
                        .Summary("Срабатывает автоматически на старте боя: с потолка падает гигантский кабачок, который не исчезает после прыжка и всю битву преследует прыжками даже невидимого врага.")
                        .Stat("Прямой удар", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(DuelState.BigBobDirectRadius, "0"))} · {DescriptionBlocks.Damage(DuelState.BigBobDirectDamage, null, isPure: false)} · {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(DuelState.BigBobDirectStunDuration, "0.#"))} {DescriptionBlocks.Muted("в блин")}")
                        .Stat("Край удара", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(DuelState.BigBobImpactRadius, "0"))} · {DescriptionBlocks.Damage(DuelState.BigBobSplashDamage, null, isPure: false)} · {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(DuelState.BigBobSplashStunDuration, "0.#"))}")
                        .Stat("Преследование", $"дальность прыжка {DescriptionBlocks.Val(DescriptionBlocks.Num(DuelState.BigBobHopRange, "0"))} {DescriptionBlocks.Muted("· без LVL · на всю битву")}")
                        .Note("Авто-бафф из лавки свина (макс. 1 на команду) · не занимает слот инвентаря · не бьёт союзников · исчезает после дуэли.")
                        .ToString();
                case ItemId.PepsiCan:
                    return DescriptionBlocks.Create()
                        .Summary("Направленный бросок в Пепсимена: он останавливается выпить банку, снимает с вас «Метку Колы» и полностью игнорирует вас 5 с.")
                        .Stat("Дальность броска", DescriptionBlocks.Val(DescriptionBlocks.Num(PepsimanRaceState.CanThrowRange, "0")))
                        .Stat("Пауза на глоток", DescriptionBlocks.Val(DescriptionBlocks.Sec(PepsimanRaceState.PepsiDrinkDuration, "0.#")))
                        .Stat("Личный игнор", $"{DescriptionBlocks.Guard(DescriptionBlocks.Sec(PepsimanRaceState.PepsiIgnoreDuration, "0.#"))} {DescriptionBlocks.Muted("(Пепсимен не берёт бросившего в цель и не таранит)")}")
                        .Note($"Добывается из синих автоматов Пепси с 0-й секунды раунда · общая перезарядка броска банок {DescriptionBlocks.Sec(PepsimanRaceState.CanThrowCooldown, "0.#")} · передаётся союзникам · исчезает в конце раунда.")
                        .ToString();
                case ItemId.ColaCan:
                    return DescriptionBlocks.Create()
                        .Summary("Направленный бросок во вражеского героя: вешает «Метку Колы», раскрывает цель в тумане войны и натравливает Пепсимена в режиме ярости.")
                        .Stat("Дальность броска", DescriptionBlocks.Val(DescriptionBlocks.Num(PepsimanRaceState.CanThrowRange, "0")))
                        .Stat("Длительность метки", DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(PepsimanRaceState.ColaMarkDuration, "0.#")))
                        .Stat("Ярость Пепсимена", $"{DescriptionBlocks.Val($"скорость {DescriptionBlocks.Num(PepsimanRaceState.EnragedSpeed, "0")}")} · {DescriptionBlocks.Damage(PepsimanRaceState.EnragedTackleDamage, null, isPure: true)} при таране")
                        .Note($"Добывается из красных автоматов Колы с 0-й секунды раунда · общая перезарядка броска банок {DescriptionBlocks.Sec(PepsimanRaceState.CanThrowCooldown, "0.#")} · исчезает в конце раунда.")
                        .ToString();
                case ItemId.BigPepsiCan:
                    return DescriptionBlocks.Create()
                        .Summary("При активации создаёт гигантскую банку Пепси, в которую садится герой. Управление переключается на панель способностей банки (Q — взрыв, W — уменьшить, E — увеличить).")
                        .Stat("Прочность", $"{DescriptionBlocks.Guard(DescriptionBlocks.Num(BigPepsiCanVehicleModifier.VehicleMaxHealth, "0"))} ХП · {DescriptionBlocks.Muted("0% сопротивления магии · иммунитет к оглушению")}")
                        .Stat("Движение", $"{DescriptionBlocks.Val($"{DescriptionBlocks.Num(BigPepsiCanVehicleModifier.MinSpeed, "0")} → {DescriptionBlocks.Num(BigPepsiCanVehicleModifier.MaxSpeed, "0")}")} за {DescriptionBlocks.Val(DescriptionBlocks.Sec(BigPepsiCanVehicleModifier.AccelDuration, "0.#"))} · поворот {DescriptionBlocks.Val("90° / 0,5 с")} · время {DescriptionBlocks.Val(DescriptionBlocks.Sec(BigPepsiCanDriverModifier.VehicleDuration, "0"))}")
                        .Stat("Смена размера (W / E)", $"общее КД {DescriptionBlocks.Val(DescriptionBlocks.Sec(BigPepsiCanVehicleModifier.SizeToggleCooldown, "0"))} · малая форма {DescriptionBlocks.Val("×0,5 размер и урон")}, легче поворачивает и быстрее разгоняется")
                        .Stat("Переезд врага", $"{DescriptionBlocks.Damage(0, "скорость / 2", isPure: true)} чистого + отбрасывание · перезарядка {DescriptionBlocks.Val(DescriptionBlocks.Sec(BigPepsiCanVehicleModifier.RunOverPerUnitCooldown, "0"))} на цель")
                        .Stat("Взрыв (Q / гибель / таймер)", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(BigPepsiCanVehicleModifier.ExplodeRadius, "0"))} · {DescriptionBlocks.Damage(BigPepsiCanVehicleModifier.ExplodePureDamage, null, isPure: true)} всем вокруг, включая водителя")
                        .Note("Одноразовая награда лучшему игроку победившей команды в «Прорыве Пепсимена» · можно передать союзнику · пока герой внутри, он неуязвим и не может выйти без взрыва.")
                        .ToString();
                case ItemId.Nanatsuyoru:
                    return DescriptionBlocks.Create()
                        .Summary($"{DescriptionBlocks.Accent("Активно:")} при применении на здание в Фуюки рассекает его скрытой щелью — можно свободно проходить и совершать рывки сквозь разрез.")
                        .Summary($"{DescriptionBlocks.Guard("Пассивно:")} общий пул разрезов с Сацудзинки в Мистических глазах — владелец ножа видит и использует разрезы Сацудзинки, а Сацудзинки в глазах видит и использует разрезы ножа.")
                        .Stat("Длительность щели", DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.NanatsuyoruRiftDuration, "0.#")))
                        .Stat("Дальность", DescriptionBlocks.Val(DescriptionBlocks.Num(ItemCatalog.NanatsuyoruCastRange, "0")))
                        .Stat("Перезарядка", DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.NanatsuyoruCooldown, "0.#")))
                        .Note("Трофей за победу в «Поместье Тоно» · нельзя передать, продать или выбросить.")
                        .ToString();
                default:
                    return "";
            }
        }

        static string DescribeRelic(string comboName) => DescriptionBlocks.Create()
            .Summary($"Открывает комбо «{comboName}».")
            .Stat("Таланты", $"{DescriptionBlocks.Accent("+1 жёлтый")} · {DescriptionBlocks.Ctrl("+1 красный")} {DescriptionBlocks.Muted("при получении")}")
            .Note("Персональная реликвия · не передаётся.")
            .ToString();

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
            RoundState.BoonStats => DescriptionBlocks.Create()
                .Summary("Навсегда повышает основные характеристики героя.")
                .Stat("Атрибуты", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(RoundState.GrailStatBonus, "0")}")} к Силе, Ловкости и Интеллекту")
                .ToString(),
            RoundState.BoonEmpoweredSeals => DescriptionBlocks.Create()
                .Summary("Усиливает все базовые Командные Печати Мастера и снижает их стоимость.")
                .TalentPoints("yellow", "УСИЛЕННЫЕ ПЕЧАТИ", "Hud/cmd_seal_3",
                    $"Стоимость всех печатей {DescriptionBlocks.Guard("−1")}.",
                    $"Q: перенос без ограничения дальности · W: дальность {DescriptionBlocks.Val("×2")} и сильное развеивание.",
                    $"E: лечение и бонус характеристик {DescriptionBlocks.Val("×2")} · D: неуязвимость {DescriptionBlocks.Guard("1\u00A0с")}.")
                .ToString(),
            RoundState.BoonMasterUpgrade => DescriptionBlocks.Create()
                .Summary("Открывает постоянное улучшение вашего Мастера и его уникальных способностей.")
                .ToString(),
            _ => "",
        };
    }
}
