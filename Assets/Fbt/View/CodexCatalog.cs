using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace Fbt.View
{
    internal enum CodexLinkKind : byte
    {
        None = 0,
        Recast,
        StanceForm,
        RouteCommand,
        ComboForm,
        MasterUpgrade,
        MasterAction,
    }

    internal enum CodexTagKind : byte
    {
        Neutral = 0,
        Relic,
        Combo,
        Synergy,
        OncePerRound,
        Upgrade,
        Passive,
        SharedCooldown,
    }

    internal readonly struct CodexTag
    {
        public readonly string Text;
        public readonly CodexTagKind Kind;

        public CodexTag(string text, CodexTagKind kind = CodexTagKind.Neutral)
        {
            Text = text;
            Kind = kind;
        }
    }

    internal sealed class CodexAbilityNode
    {
        public Ability Ability;
        public AbilityVisual Visual;
        public int SlotIndex = -1;
        public string KeyOverride;
        public string BranchLabel;
        public CodexLinkKind LinkKind;
        public bool IsCombo;
        public bool IsPassive;
        public bool RequiresRelic;
        public bool RequiresMasterUpgrade;
        public bool IsOncePerRound;
        public int CombatLevel;
        public bool HasCombatLevel;
        public DamageKind DamageKind;
        public float CastTime;
        public bool CastCountsUp;
        public float Cooldown;
        public int SealCost;
        public float RangeHint;
        public string Title;
        public string Description;
        public readonly List<CodexTag> Tags = new List<CodexTag>(4);
        public readonly List<CodexAbilityNode> Children = new List<CodexAbilityNode>(4);
    }

    internal sealed class CodexUnitKit
    {
        public string Loadout;
        public bool IsMaster;
        public HeroVisual Visual;
        public Unit PreviewUnit;
        public ItemId PersonalRelic;
        public ItemId SpecialMasterItem;
        public string SpecialMasterItemDescription;
        public int MaxSeals;
        public float SealRegenInterval;
        public readonly List<CodexAbilityNode> PrimaryAbilities = new List<CodexAbilityNode>(8);
        public readonly List<CodexAbilityNode> SecondaryAbilities = new List<CodexAbilityNode>(6);
    }

    internal sealed class CodexItemEntry
    {
        public ItemId Id;
        public string Title;
        public Texture2D Icon;
        public int Cost;
        public int AuctionStartPrice;
        public int CombatLevel;
        public byte InitialCharges;
        public float Cooldown;
        public float CastRange;
        public bool IsActive;
        public bool IsRelic;
        public bool IsStackable;
        public string SharedCooldownLabel;
        public BlackMarketTier? Tier;
        public int TierChancePercent;
        public string Description;
        public readonly List<CodexTag> Tags = new List<CodexTag>(4);
    }

    internal sealed class CodexItemGroup
    {
        public string Title;
        public string Subtitle;
        public BlackMarketTier? Tier;
        public readonly List<CodexItemEntry> Items = new List<CodexItemEntry>(6);
    }

    internal sealed class CodexGrailBoonEntry
    {
        public int BoonId;
        public string Title;
        public Texture2D Icon;
        public string Description;
    }

    /// <summary>
    /// Builds structured skill trees (base abilities, recasts, stance/book/route sub-commands, combos,
    /// and Master upgrades) and grouped Shop / Black Market / Relic / Grail item catalogs from live Core
    /// and KV data so UI views remain hero-agnostic.
    /// </summary>
    internal static class CodexCatalog
    {
        public static CodexUnitKit BuildHeroKit(string loadout, bool withRelic)
        {
            string heroKey = Loadouts.HeroKey(loadout);
            if (string.IsNullOrEmpty(heroKey) || !HeroData.HasHero(heroKey)) return null;

            var heroKv = HeroData.Hero(heroKey);
            var sim = new Simulation();
            var unit = sim.Spawn(0, Vec2.Zero, Kv1.Float(heroKv, "StatusHealth", 2000f), Kv1.Float(heroKv, "MovementSpeed", 300f), loadout);
            if (withRelic) sim.GiveHeroRelic(unit);

            var kit = new CodexUnitKit
            {
                Loadout = loadout,
                IsMaster = false,
                Visual = HeroVisual.For(loadout),
                PreviewUnit = unit,
                PersonalRelic = ItemCatalog.RelicForHero(loadout),
            };

            var slotIndices = Loadouts.Slots(loadout);
            for (int slot = 0; slot < slotIndices.Count; slot++)
            {
                int abIdx = slotIndices[slot];
                if (abIdx < 0 || abIdx >= unit.Abilities.Count) continue;

                var ability = unit.Abilities[abIdx];
                if (ability is BrunoZipperExitAbility) continue;
                var node = CreateNode(ability, unit, slot);
                EnrichHeroNode(node, ability, unit, withRelic);

                if (node.IsCombo) kit.SecondaryAbilities.Add(node);
                else kit.PrimaryAbilities.Add(node);
            }

            return kit;
        }

        public static CodexUnitKit BuildMasterKit(string masterLoadout, bool withUpgrade, bool withEmpowered)
        {
            if (!Loadouts.IsMaster(masterLoadout) || !HeroData.HasAbility(SealDelayedTeleport.Name)) return null;

            var sim = new Simulation();
            string dummyHeroLoadout = Loadouts.PlayableHeroes.Count > 0 && HeroData.HasHero(Loadouts.HeroKey(Loadouts.PlayableHeroes[0]))
                ? Loadouts.PlayableHeroes[0] : null;
            var hero = sim.Spawn(0, Vec2.Zero, 2000f, 300f, dummyHeroLoadout);
            var master = sim.SpawnMaster(hero, masterLoadout);
            master.MasterUpgraded = withUpgrade;
            master.MasterEmpowered = withEmpowered;
            if (masterLoadout == Loadouts.Shiro)
            {
                if (withUpgrade) sim.Rounds.UniversalShop = true;
                ShiroEvolution.Sync(sim, master);
            }
            else if (masterLoadout == Loadouts.Len)
            {
                LenPassive.Sync(sim, master);
            }

            var kit = new CodexUnitKit
            {
                Loadout = masterLoadout,
                IsMaster = true,
                Visual = HeroVisual.For(masterLoadout),
                PreviewUnit = master,
                SpecialMasterItem = masterLoadout == Loadouts.Rin ? ItemId.ZelretchSword : ItemId.None,
                SpecialMasterItemDescription = masterLoadout == Loadouts.Rin
                    ? ItemVisual.DescribeItem(ItemId.ZelretchSword, sim, hero)
                    : null,
                MaxSeals = master.MasterMaxMana,
                SealRegenInterval = MasterCore.ManaInterval(masterLoadout),
            };

            var slotIndices = Loadouts.Slots(masterLoadout);
            for (int slot = 0; slot < slotIndices.Count; slot++)
            {
                int abIdx = slotIndices[slot];
                if (abIdx < 0 || abIdx >= master.Abilities.Count) continue;
                var ab = master.Abilities[abIdx];
                if (ab is MasterProvisionPassive)
                {
                    var pNode = CreateNode(ab, master, slot);
                    pNode.Tags.Add(new CodexTag($"Макс. печатей: {master.MasterMaxMana}", CodexTagKind.Passive));
                    pNode.Tags.Add(new CodexTag($"Восстановление: 1 / {kit.SealRegenInterval:0} с", CodexTagKind.Passive));
                    if (masterLoadout == Loadouts.Kiritsugu)
                    {
                        pNode.Tags.Add(new CodexTag("+25% получаемого золота", CodexTagKind.Synergy));
                        pNode.Tags.Add(new CodexTag("2 осколка Грааля в 6-м раунде", CodexTagKind.Synergy));
                        pNode.Tags.Add(new CodexTag("+3 000 золота за убийство врага (улучшение)", CodexTagKind.Upgrade));
                        pNode.Tags.Add(new CodexTag("Аукцион Чёрного рынка (улучшение)", CodexTagKind.Upgrade));
                    }
                    else if (masterLoadout == Loadouts.Rin)
                    {
                        pNode.Tags.Add(new CodexTag("Особый предмет: Меч Зельретча", CodexTagKind.Relic));
                    }
                    else if (masterLoadout == Loadouts.Ilyasviel)
                    {
                        pNode.Tags.Add(new CodexTag("−50% перезарядки общих печатей", CodexTagKind.Synergy));
                    }
                    else if (masterLoadout == Loadouts.Len)
                    {
                        pNode.Tags.Add(new CodexTag("+25 (+50 с улучшением) к скорости · предел 700", CodexTagKind.Synergy));
                        pNode.Tags.Add(new CodexTag("Убирает самораскрытие в тумане и локализует глобальные звуки", CodexTagKind.Synergy));
                        pNode.Tags.Add(new CodexTag("Улучшение: скрыт от Observer Ward и зоны, ½ Sentry Ward и Даста прозрения", CodexTagKind.Upgrade));
                        pNode.Tags.Add(new CodexTag("Последний сон (1.5 с): защита от урона по площади", CodexTagKind.Synergy));
                    }
                    else if (masterLoadout == Loadouts.Shiro)
                    {
                        pNode.Tags.Add(new CodexTag("7 последовательных этапов (2 → 6 печатей)", CodexTagKind.Synergy));
                        pNode.Tags.Add(new CodexTag("Улучшение сразу снимает −1 макс. печать", CodexTagKind.Upgrade));
                        if (ab is MasterProvisionPassive mp && mp.ActiveProjection is ShiroProjection sp)
                        {
                            var projNode = CreateNode(sp, master, -1, "R", "ПРОЕКЦИЯ · с 1-го этапа", CodexLinkKind.MasterAction);
                            projNode.Description = AbilityVisual.DescribeShiroProjection(sp, master, includeStages: false);
                            projNode.Tags.Add(new CodexTag($"1 000 золота = 1 печать · −5%/этап (+25% на 5-м) · Чёрный рынок +{sp.BlackMarketCostBonusPercent}%", CodexTagKind.Synergy));
                            projNode.Tags.Add(new CodexTag("+1 бесплатная проекция за раунд (до 3) · Зельретч: 1 заряд", CodexTagKind.Relic));
                            pNode.Children.Add(projNode);
                        }
                    }
                    else if (masterLoadout == Loadouts.DarkSakura)
                    {
                        var dsp = ab as DarkSakuraProvisionPassive;
                        float wormCd = dsp?.Cooldown ?? DarkSakuraProvisionPassive.DefaultWormCooldown;
                        float wormDur = dsp?.WormDuration ?? DarkSakuraProvisionPassive.DefaultWormDuration;
                        float wormInv = dsp?.WormInvulnDuration ?? DarkSakuraProvisionPassive.DefaultWormInvulnDuration;
                        float wormMs = dsp?.WormMoveSpeed ?? DarkSakuraProvisionPassive.DefaultWormMoveSpeed;
                        pNode.Tags.Add(new CodexTag("5 общих стадий · пороги × число Сакур в матче", CodexTagKind.Synergy));
                        pNode.Tags.Add(new CodexTag($"За 1 Сакуру: {AngraMainyuEventState.StageThresholdFor(1, 1):N0} / {AngraMainyuEventState.StageThresholdFor(2, 1):N0} / {AngraMainyuEventState.StageThresholdFor(3, 1):N0} / {AngraMainyuEventState.StageThresholdFor(4, 1):N0} / {AngraMainyuEventState.StageThresholdFor(5, 1):N0}", CodexTagKind.Passive));
                        pNode.Tags.Add(new CodexTag($"4-я стадия: червь с 1 здоровьем при смертельном уроне ({wormDur:0.#} с · неуязвимость {wormInv:0.#} с · скорость {wormMs:0} · {wormCd:0} с)", CodexTagKind.Synergy));
                        pNode.Tags.Add(new CodexTag("Поглощает осколки Грааля (+1 макс. печать и +1 сразу)", CodexTagKind.Upgrade));
                    }
                    kit.PrimaryAbilities.Add(pNode);
                    break;
                }
            }

            const int masterUniqueSlot = 4;
            if (slotIndices.Count > masterUniqueSlot && slotIndices[masterUniqueSlot] >= 0 && slotIndices[masterUniqueSlot] < master.Abilities.Count)
            {
                var uniqueAb = master.Abilities[slotIndices[masterUniqueSlot]];
                var uniqueNode = CreateNode(uniqueAb, master, masterUniqueSlot);
                EnrichMasterUniqueNode(uniqueNode, uniqueAb, master, withUpgrade);
                kit.PrimaryAbilities.Add(uniqueNode);
            }

            const int masterUpgradeSlot = 5;
            if (slotIndices.Count > masterUpgradeSlot && slotIndices[masterUpgradeSlot] >= 0 && slotIndices[masterUpgradeSlot] < master.Abilities.Count)
            {
                var upgradeAb = master.Abilities[slotIndices[masterUpgradeSlot]];
                if (upgradeAb is HeraclesCharge heraclesAb)
                {
                    var heraclesNode = CreateNode(heraclesAb, master, masterUpgradeSlot, null, "УЛУЧШЕНИЕ МАСТЕРА", CodexLinkKind.MasterUpgrade);
                    heraclesNode.RequiresMasterUpgrade = true;
                    heraclesNode.Tags.Add(new CodexTag("Требует Улучшение Мастера", CodexTagKind.Upgrade));
                    kit.PrimaryAbilities.Add(heraclesNode);
                }
                else if (upgradeAb is LenSleepOrb sleepOrbAb)
                {
                    var orbNode = CreateNode(sleepOrbAb, master, masterUpgradeSlot, null, "УЛУЧШЕНИЕ МАСТЕРА", CodexLinkKind.MasterUpgrade);
                    orbNode.RequiresMasterUpgrade = true;
                    orbNode.Tags.Add(new CodexTag("Требует Улучшение Мастера", CodexTagKind.Upgrade));
                    orbNode.Tags.Add(new CodexTag("В кошке или рядом с героем", CodexTagKind.Synergy));
                    orbNode.Tags.Add(new CodexTag("Сквозь стены · не сталкивается с атаками", CodexTagKind.Neutral));
                    if (sleepOrbAb.Storm != null)
                    {
                        var stormNode = CreateNode(sleepOrbAb.Storm, master, -1, "R → R", "ПОВТОРНОЕ R · цель с меткой сна", CodexLinkKind.MasterUpgrade);
                        stormNode.RequiresMasterUpgrade = true;
                        stormNode.Tags.Add(new CodexTag("Изолированная буря 1 на 1 (20 с)", CodexTagKind.Synergy));
                        stormNode.Tags.Add(new CodexTag($"Враг: −{sleepOrbAb.Storm.MoveSlowPct:0}% скорости · обзор {sleepOrbAb.Storm.EnemyVisionCap:0}", CodexTagKind.Upgrade));
                        orbNode.Children.Add(stormNode);
                    }
                    kit.PrimaryAbilities.Add(orbNode);
                }
                else if (upgradeAb is DarkSakuraDevourCorpse devourAb)
                {
                    var devourNode = CreateNode(devourAb, master, masterUpgradeSlot, null, "СТАДИИ 1–2", CodexLinkKind.MasterUpgrade);
                    devourNode.Tags.Add(new CodexTag($"Труп союзника или врага · лечение {devourAb.HealPercent:0}% здоровья за {devourAb.HealDuration:0.#} с", CodexTagKind.Synergy));
                    devourNode.Tags.Add(new CodexTag($"+{devourAb.ManaRestore} мана Мастера · +макс. здоровье тела в стадии", CodexTagKind.Upgrade));
                    if (devourAb.Corruption != null)
                    {
                        var corrNode = CreateNode(devourAb.Corruption, master, -1, "R (3+)", "3-Я СТАДИЯ · ЗАМЕНА R", CodexLinkKind.MasterUpgrade);
                        corrNode.Tags.Add(new CodexTag($"Труп врага ({devourAb.Corruption.Cooldown:0} с, 4-я ст. — {devourAb.Corruption.Stage4Cooldown:0} с) или союзника ({devourAb.Corruption.AllyRaiseCooldown:0} с, 4-я ст. — {devourAb.Corruption.Stage4AllyRaiseCooldown:0} с) · засчитывается как поглощение", CodexTagKind.Synergy));
                        corrNode.Tags.Add(new CodexTag($"Распад {devourAb.Corruption.UpgradedHpDecayPctPerSec:0.#}%/с · LVL 1 · без G · копией врага могут управлять и павшие союзники", CodexTagKind.Upgrade));
                        devourNode.Children.Add(corrNode);
                    }
                    kit.PrimaryAbilities.Add(devourNode);
                }
            }

            for (int slot = 0; slot < slotIndices.Count; slot++)
            {
                int abIdx = slotIndices[slot];
                if (abIdx < 0 || abIdx >= master.Abilities.Count) continue;
                var ab = master.Abilities[abIdx];
                if (ab is MasterProvisionPassive || ab is HeraclesCharge || ab is LenSleepOrb || ab is DarkSakuraDevourCorpse || slot == masterUniqueSlot) continue;

                var sealNode = CreateNode(ab, master, slot);
                EnrichMasterSealNode(sealNode, ab, master, withUpgrade, withEmpowered);
                kit.SecondaryAbilities.Add(sealNode);
            }

            return kit;
        }

        static CodexAbilityNode CreateNode(Ability ab, Unit unit, int slotIndex, string keyOverride = null, string branchLabel = null, CodexLinkKind linkKind = CodexLinkKind.None)
        {
            var vis = AbilityVisual.For(ab, unit);
            int sealCost = ab is MasterAbilityBase mb ? mb.ManaCost(unit) : 0;
            float cd = ab.EffectiveCooldown(unit);
            return new CodexAbilityNode
            {
                Ability = ab,
                Visual = vis,
                SlotIndex = slotIndex,
                KeyOverride = keyOverride,
                BranchLabel = branchLabel,
                LinkKind = linkKind,
                IsCombo = ab.IsCombo,
                IsPassive = ab.IsPassive,
                CombatLevel = ab.EffectiveCombatLevel(unit),
                HasCombatLevel = ab.HasCombatLevelFor(unit),
                DamageKind = ab.DamageKind,
                CastTime = ab.CastTimeFor(unit),
                CastCountsUp = ab.CastCountsUp,
                Cooldown = cd,
                SealCost = sealCost,
                RangeHint = ab.RangeHintFor(unit),
                Title = vis?.Title ?? ab.GetType().Name,
                Description = vis?.GetDescription(ab, unit) ?? "",
            };
        }

        static void EnrichHeroNode(CodexAbilityNode node, Ability ability, Unit unit, bool withRelic)
        {
            switch (ability)
            {
                case IkkiQ:
                    node.Tags.Add(new CodexTag("Под F: каст быстрее + сброс блинка", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag("Под G: −3 с КД умений", CodexTagKind.Combo));
                    break;
                case IkkiW:
                    node.Tags.Add(new CodexTag("Парирование: +1 LVL и разворот", CodexTagKind.Synergy));
                    break;
                case IkkiE e when e.Recast != null:
                {
                    node.Tags.Add(new CodexTag("Есть рекаст (E → E)", CodexTagKind.Synergy));
                    var recast = CreateNode(e.Recast, unit, -1, "E → E", "РЕКАСТ · пока метка летит", CodexLinkKind.Recast);
                    node.Children.Add(recast);
                    break;
                }
                case IkkiR r when r.Dashes != null:
                {
                    node.Tags.Add(new CodexTag("Стойка: меняет Q / W / E", CodexTagKind.Synergy));
                    string[] keys = { "R → Q", "R → W", "R → E" };
                    string[] labels = { "КНИГА · Q", "КНИГА · W", "КНИГА · E" };
                    for (int i = 0; i < r.Dashes.Length && i < 3; i++)
                    {
                        var dashNode = CreateNode(r.Dashes[i], unit, -1, keys[i], labels[i], CodexLinkKind.StanceForm);
                        if (i == 0 || i == 2) dashNode.Tags.Add(new CodexTag("Сбрасывает КД Q", CodexTagKind.Synergy));
                        else dashNode.Tags.Add(new CodexTag("Отражает рывки/снаряды", CodexTagKind.Synergy));
                        node.Children.Add(dashNode);
                    }
                    break;
                }
                case IkkiD:
                    node.Tags.Add(new CodexTag("Пассивно", CodexTagKind.Passive));
                    node.Tags.Add(new CodexTag("Замедляет 1-й вражеский рывок/снаряд", CodexTagKind.Neutral));
                    break;
                case IkkiF f:
                    node.IsOncePerRound = true;
                    node.Tags.Add(new CodexTag("1× за раунд", CodexTagKind.OncePerRound));
                    node.Tags.Add(new CodexTag($"{HudFormat.AttackMoveHint()} — блинк", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag("Открывает G (и F-F с талантом)", CodexTagKind.Combo));
                    if (f.Dash != null)
                    {
                        var ffNode = CreateNode(f.Dash, unit, -1, "F → F", "РЕКАСТ · талант «Вспышка Шуры», расходует Шуру", CodexLinkKind.Recast);
                        ffNode.Tags.Add(new CodexTag("Расходует Шуру (F)", CodexTagKind.Synergy));
                        node.Children.Add(ffNode);
                    }
                    break;
                case IkkiT:
                    node.Tags.Add(new CodexTag("Реакция на каст врага в радиусе 500", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag("Обходит защиту", CodexTagKind.Neutral));
                    break;
                case IkkiCombo:
                    node.RequiresRelic = true;
                    node.Tags.Add(new CodexTag("Требует реликвию", CodexTagKind.Relic));
                    node.Tags.Add(new CodexTag("Требует активную F (Шура)", CodexTagKind.Combo));
                    node.Tags.Add(new CodexTag("Q сокращает КД −3 с", CodexTagKind.Synergy));
                    break;
                case ZenitsuQ:
                case ZenitsuW:
                    node.Tags.Add(new CodexTag("Повторное нажатие — досрочно", CodexTagKind.Neutral));
                    node.Tags.Add(new CodexTag("Ставит метки D", CodexTagKind.Synergy));
                    break;
                case ZenitsuE:
                    node.Tags.Add(new CodexTag("Повторное E — досрочно", CodexTagKind.Neutral));
                    node.Tags.Add(new CodexTag("Полный заряд взрывает D", CodexTagKind.Synergy));
                    break;
                case ZenitsuR:
                    node.Tags.Add(new CodexTag("Заряд из запаса D", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag("Повторное R — досрочно", CodexTagKind.Neutral));
                    break;
                case ZenitsuT:
                    node.Tags.Add(new CodexTag("Выбор врага · повторная T — досрочно", CodexTagKind.Neutral));
                    node.Tags.Add(new CodexTag("Разные комбо вблизи и издали", CodexTagKind.Synergy));
                    break;
                case ZenitsuD:
                    node.IsOncePerRound = true;
                    node.Tags.Add(new CodexTag("Активно: 1× за раунд", CodexTagKind.OncePerRound));
                    node.Tags.Add(new CodexTag("Пассивно: взрыв меток Q/W/E/F/R", CodexTagKind.Synergy));
                    break;
                case ZenitsuF f:
                    node.Tags.Add(new CodexTag("Талант: Отражённая вспышка", CodexTagKind.Upgrade));
                    node.Tags.Add(new CodexTag("Питается от запаса D", CodexTagKind.Synergy));
                    if (f.RouteQ != null)
                    {
                        var rq = CreateNode(f.RouteQ, unit, -1, "F → Q", "МАРШРУТ · добавить точку", CodexLinkKind.RouteCommand);
                        node.Children.Add(rq);
                    }
                    if (f.RouteW != null)
                    {
                        var rw = CreateNode(f.RouteW, unit, -1, "F → W", "МАРШРУТ · запустить рывок", CodexLinkKind.RouteCommand);
                        node.Children.Add(rw);
                    }
                    break;
                case ZenitsuCombo g:
                    node.RequiresRelic = true;
                    node.Tags.Add(new CodexTag("Требует реликвию", CodexTagKind.Relic));
                    node.Tags.Add(new CodexTag("Метки D продлевают полёт", CodexTagKind.Synergy));
                    if (g.DashAbility != null)
                    {
                        var dash = CreateNode(g.DashAbility, unit, -1, "G → Q", "В ПОЛЁТЕ · рывок через арену (колесо — угол)", CodexLinkKind.ComboForm);
                        dash.RequiresRelic = true;
                        dash.Tags.Add(new CodexTag("Заменяет Q на время полёта", CodexTagKind.Combo));
                        node.Children.Add(dash);
                    }
                    break;
                case VespaQ vq:
                    node.Tags.Add(new CodexTag("+Тремор", CodexTagKind.Neutral));
                    if (vq.Recast != null)
                    {
                        var recast = CreateNode(vq.Recast, unit, -1, "Q → Q", $"РЕКАСТ · обратный рывок ({vq.RecastWindow:0.#} с)", CodexLinkKind.Recast);
                        node.Children.Add(recast);
                    }
                    break;
                case VespaW vw:
                    node.Tags.Add(new CodexTag($"До {vw.EffectiveMaxCharges(unit)} зарядов", CodexTagKind.Neutral));
                    node.Tags.Add(new CodexTag("Щит при рывке", CodexTagKind.Neutral));
                    break;
                case VespaE ve:
                    node.Tags.Add(new CodexTag("КД сбрасывается после Q / W / R", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"Копит стаки (до {ve.HarpoonMaxStacks})", CodexTagKind.Neutral));
                    if (ve.Stinger != null)
                    {
                        var stinger = CreateNode(ve.Stinger, unit, -1, $"E (×{ve.HarpoonMaxStacks})", $"ЗАМЕНА E · при {ve.HarpoonMaxStacks} стаках The Yellow Harpoon", CodexLinkKind.Recast);
                        stinger.Tags.Add(new CodexTag("Мгновенный Tremor Burst", CodexTagKind.Synergy));
                        node.Children.Add(stinger);
                    }
                    break;
                case VespaD vd:
                    node.Tags.Add(new CodexTag("Пассивно", CodexTagKind.Passive));
                    node.Tags.Add(new CodexTag("Тремор → оглушение при Tremor Burst", CodexTagKind.Synergy));
                    if (vd.HwandoActive != null)
                    {
                        var act = CreateNode(vd.HwandoActive, unit, -1, "D", "Hwando · круговой отпор и отражение снарядов", CodexLinkKind.Recast);
                        act.Tags.Add(new CodexTag("Талант: Hwando", CodexTagKind.Upgrade));
                        act.Tags.Add(new CodexTag($"Щит LVL {vd.HwandoActive.DefenseLevel} · отражает снаряды", CodexTagKind.Synergy));
                        act.Tags.Add(new CodexTag($"Отбрасывание + оглушение {vd.HwandoActive.StunDuration:0.#} с", CodexTagKind.Synergy));
                        node.Children.Add(act);
                    }
                    break;
                case VespaF vf:
                    node.Tags.Add(new CodexTag($"Скорость {vf.FixedMoveSpeed:0} (иммунитет к замедлению)", CodexTagKind.Neutral));
                    node.Tags.Add(new CodexTag($"От {vf.MinTriggerStacks} стаков: серия рывков LVL {vf.CombatLevel}", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"За {vf.MaxStacks} ударов: доп. урон + Tremor Burst", CodexTagKind.Combo));
                    break;
                case VespaT vt:
                    node.Tags.Add(new CodexTag("Tremor Burst", CodexTagKind.Synergy));
                    if (vt.ReturnAbility != null)
                    {
                        var ret = CreateNode(vt.ReturnAbility, unit, -1, "R → R", "РЕКАСТ · вырвать гарпун", CodexLinkKind.Recast);
                        ret.Tags.Add(new CodexTag("Tremor Burst + урон по линии", CodexTagKind.Synergy));
                        node.Children.Add(ret);
                    }
                    if (vt.DashAbility != null)
                    {
                        var dash = CreateNode(vt.DashAbility, unit, -1, "R → D", "Gungnir mastery · рывок к копью", CodexLinkKind.Recast);
                        dash.Tags.Add(new CodexTag("Талант: Gungnir mastery", CodexTagKind.Upgrade));
                        dash.Tags.Add(new CodexTag("Tremor Burst + бонусы R", CodexTagKind.Synergy));
                        node.Children.Add(dash);
                    }
                    break;
                case VespaGuard vg:
                    node.Tags.Add(new CodexTag("Талант: Cautious movement", CodexTagKind.Upgrade));
                    node.Tags.Add(new CodexTag($"Щит {vg.DefenseAngle:0}° · отражает снаряды", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag("Заблокированный урон → заряд Shin", CodexTagKind.Synergy));
                    if (vg.Recast != null)
                    {
                        var recast = CreateNode(vg.Recast, unit, -1, "T → T", $"РЕКАСТ · отскок назад на {vg.BackstepDistance:0}", CodexLinkKind.Recast);
                        node.Children.Add(recast);
                    }
                    break;
                case LiShuwenF lf:
                    node.Tags.Add(new CodexTag("Талант: Совершенство ци", CodexTagKind.Upgrade));
                    if (lf.ShadowClone != null)
                    {
                        var shadow = CreateNode(lf.ShadowClone, unit, -1, "F", "Смертельная тень · невидимость и теневой клон", CodexLinkKind.StanceForm);
                        shadow.Tags.Add(new CodexTag("Талант: Смертельная тень", CodexTagKind.Upgrade));
                        node.Children.Add(shadow);
                    }
                    break;
                case LiShuwenT lt:
                    node.Tags.Add(new CodexTag($"{lt.BurstTicks} удара без оглушения · ускорен на 25%", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag("Гармония: защита от оглушения · Разрушение: фиксация цели", CodexTagKind.Synergy));
                    break;
                case LiShuwenCombo:
                    node.RequiresRelic = true;
                    node.Tags.Add(new CodexTag("Требует реликвию", CodexTagKind.Relic));
                    node.Tags.Add(new CodexTag("Глобальный телеграф", CodexTagKind.Combo));
                    node.Tags.Add(new CodexTag("Захват · Суми-э казнь", CodexTagKind.Combo));
                    break;
                case VespaCombo:
                    node.RequiresRelic = true;
                    node.Tags.Add(new CodexTag("Требует реликвию", CodexTagKind.Relic));
                    node.Tags.Add(new CodexTag("Tremor Burst + казнь", CodexTagKind.Combo));
                    break;
                case LeiHengD lhd:
                    node.Tags.Add(new CodexTag($"{lhd.EffectiveMaxAmmo(unit)} Tigermark Round · +{lhd.DashSpeedBonusPct:0}% скорость рывков", CodexTagKind.Neutral));
                    node.Tags.Add(new CodexTag("1 патрон → Burn · каждый удар умений → +1 Тремор", CodexTagKind.Synergy));
                    break;
                case LeiHengQ lhq:
                    node.Tags.Add(new CodexTag($"Зарядка {lhq.MinChargeTime:0.#}–{lhq.CastTime:0.#} с · отмена другой способностью", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"Вблизи ≤ {lhq.CloseRange:0}: серия из {lhq.CloseHitCount} ударов", CodexTagKind.Neutral));
                    if (lhq.Recast != null)
                    {
                        var recast = CreateNode(lhq.Recast, unit, -1, "Q → Q", $"РЕКАСТ · 1 разрез ({lhq.RecastWindow:0.#} с)", CodexLinkKind.Recast);
                        recast.Tags.Add(new CodexTag("Останавливает рывок в текущей точке", CodexTagKind.Synergy));
                        node.Children.Add(recast);
                    }
                    break;
                case LeiHengW lhw:
                    node.Tags.Add(new CodexTag($"Зарядка {lhw.MinChargeTime:0.#}–{lhw.CastTime:0.#} с · отмена другой способностью", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"Вблизи ≤ {lhw.CloseRange:0}: серия из {lhw.CloseHitCount} ударов", CodexTagKind.Neutral));
                    if (lhw.Recast != null)
                    {
                        var recast = CreateNode(lhw.Recast, unit, -1, "W → W", $"РЕКАСТ · 2 разреза ({lhw.RecastWindow:0.#} с)", CodexLinkKind.Recast);
                        recast.Tags.Add(new CodexTag("Останавливает рывок в текущей точке", CodexTagKind.Synergy));
                        node.Children.Add(recast);
                    }
                    break;
                case LeiHengE lhe:
                    node.Tags.Add(new CodexTag("3 шага-разреза · доводка в стойке", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"3-й удар LVL {lhe.EffectiveHit3Level(unit)} + Tremor Burst", CodexTagKind.Combo));
                    break;
                case LeiHengR lhr:
                    node.Tags.Add(new CodexTag("Прыжок через здания · тратит все патроны", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"Tremor Burst (радиус {lhr.SlamRadius:0}) + волна ({lhr.BlastOuterRadius:0})", CodexTagKind.Combo));
                    break;
                case LeiHengF lhf:
                    node.IsOncePerRound = true;
                    node.Tags.Add(new CodexTag("1× за раунд", CodexTagKind.OncePerRound));
                    node.Tags.Add(new CodexTag($"Inner Strength: до {lhf.InnerStrengthMaxStacks}, сброс {lhf.InnerStrengthOutOfCombatTime:0.#} с вне боя", CodexTagKind.Passive));
                    node.Tags.Add(new CodexTag($"Prey ({lhf.PreyDuration:0.#} с): +1 LVL при столкновении способностей", CodexTagKind.Synergy));
                    break;
                case LeiHengT lht:
                    node.Tags.Add(new CodexTag("Талант: Winged Tiger", CodexTagKind.Upgrade));
                    node.Tags.Add(new CodexTag($"Тратит 1 патрон · до {lht.MaxUsesBeforeReload}× до перезарядки · КД {lht.EffectiveCooldown(unit):0.#} с · отмена рывка Q/W", CodexTagKind.Synergy));
                    break;
                case ValencinaD vd:
                    node.Tags.Add(new CodexTag($"Глаз {vd.EyeMax} · Разгон до {vd.FutureMax}", CodexTagKind.Passive));
                    node.Tags.Add(new CodexTag("D → D → D в ритм · 3-й удар: двойной Взрыв Тремора", CodexTagKind.Combo));
                    node.Tags.Add(new CodexTag($"Мимо ритма: Разгон −{vd.MissFuturePct:0}%, −{vd.MissEye} глаза, конец серии", CodexTagKind.Passive));
                    break;
                case ValencinaQ vq:
                    node.Tags.Add(new CodexTag("В золотой зоне: +30% урона, +1 LVL, Горение, Разгон", CodexTagKind.Synergy));
                    if (vq.Recast != null)
                        node.Children.Add(CreateNode(vq.Recast, unit, -1, "Q → Q", "РЕКАСТ В РИТМ · проход сквозь врагов", CodexLinkKind.Recast));
                    break;
                case ValencinaW vw:
                    node.Tags.Add(new CodexTag("Удачное E начинает первый проход бесплатно", CodexTagKind.Synergy));
                    if (vw.Recast != null)
                        node.Children.Add(CreateNode(vw.Recast, unit, -1, "W → W", "РЕКАСТ В РИТМ · проход обратно, Взрыв Тремора", CodexLinkKind.Recast));
                    break;
                case ValencinaE ve:
                    node.Tags.Add(new CodexTag($"Окно чтения {ve.Window:0.##} с", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"Успех: бесплатный проход W и ответный разрез ({ve.SlashRange:0})", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"Промах: −{ve.MissEye} глаза · недоступно в перегреве", CodexTagKind.Passive));
                    break;
                case ValencinaF vf:
                    node.Tags.Add(new CodexTag($"{vf.StrikeCount} удара на F · два выстрела, затем разрез с Взрывом Тремора", CodexTagKind.Combo));
                    AddValencinaSeriesChildren(node, vf, unit, "F", CodexLinkKind.Recast);
                    break;
                case ValencinaR vr:
                    node.Tags.Add(new CodexTag($"{vr.StrikeCount} выпада на R · последний: двойной Взрыв Тремора", CodexTagKind.Combo));
                    AddValencinaSeriesChildren(node, vr, unit, "R", CodexLinkKind.Recast);
                    break;
                case ValencinaG vg:
                    node.RequiresRelic = true;
                    node.IsOncePerRound = true;
                    node.Tags.Add(new CodexTag("Требует реликвию · 1× за раунд", CodexTagKind.Relic));
                    node.Tags.Add(new CodexTag("Открывается в конце первого перегрева", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"{vg.StrikeCount} ударов · 4-й держит цель · сброс за убийство", CodexTagKind.Combo));
                    node.Tags.Add(new CodexTag("Сила от глаза и Разгона при первом нажатии", CodexTagKind.Synergy));
                    AddValencinaSeriesChildren(node, vg, unit, "G", CodexLinkKind.ComboForm);
                    break;
                case LeiHengCombo lhg:
                    node.RequiresRelic = true;
                    node.IsOncePerRound = true;
                    node.Tags.Add(new CodexTag("Требует реликвию · 1× за раунд", CodexTagKind.Relic));
                    node.Tags.Add(new CodexTag($"{lhg.PassCount + 1}-монетный шквал · 1 кольцо Манг (望) · Tremor - Scorch", CodexTagKind.Combo));
                    break;
                case MetalBatD mbd:
                    node.Tags.Add(new CodexTag($"Пассивно · Боевой Дух (0–{mbd.MaxSpirit(unit):0}): +{mbd.EffectiveStrengthPer10Spirit(unit):0.#} СИЛ / 10 Духа, скорость, подготовка", CodexTagKind.Passive));
                    node.Tags.Add(new CodexTag($"Глаз Бэттера: −{Mathf.RoundToInt((1f - mbd.SlowSpeedScale) * 100f)}% скорости чужих снарядов (радиус {mbd.SlowRadius:0}, {mbd.EffectiveSlowAngle(unit):0}°)", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag("Машины не разрушаются · малые объекты разбиваются о врагов", CodexTagKind.Synergy));
                    break;
                case MetalBatDHeavyBall mbhb:
                    node.Tags.Add(new CodexTag($"Талант: Тяжёлый мяч · удар в цель (дальность {mbhb.CastRange:0}) · сброс Q", CodexTagKind.Upgrade));
                    node.Tags.Add(new CodexTag($"Подбрасывание {mbhb.LaunchDuration:0.##} с → Q бьёт с +1 LVL и сметает врагов на пути", CodexTagKind.Combo));
                    break;
                case MetalBatQ mbq:
                    node.Tags.Add(new CodexTag("Отбивает снаряды и максимум 1 объект (включая W/R)", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag(
                        mbq.KnockbackStunDuration > 1e-4f
                            ? $"Оглушение {mbq.KnockbackStunDuration:0.##} с + отбрасывание {mbq.EffectiveKnockbackDistance(unit):0}"
                            : $"Отбрасывание {mbq.EffectiveKnockbackDistance(unit):0} (без оглушения; боулинг)",
                        CodexTagKind.Neutral));
                    break;
                case MetalBatW mbw:
                    int mbwShield = mbw.EffectiveShieldLevel(unit);
                    node.Tags.Add(new CodexTag(
                        mbwShield > 0
                            ? $"{mbw.EffectiveMaxCharges(unit)} заряда · щит LVL {mbwShield} ({mbw.AirDuration:0.#} с)"
                            : $"{mbw.EffectiveMaxCharges(unit)} заряда · в воздухе {mbw.AirDuration:0.#} с",
                        CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag("Отбивается Q / E / R как снаряд", CodexTagKind.Synergy));
                    break;
                case MetalBatE mbe:
                    int eMaxProps = mbe.EffectiveMaxPropsPerDash(unit);
                    string ePropWord = eMaxProps == 1 ? "1 объекта" : $"{eMaxProps} объектов";
                    node.Tags.Add(new CodexTag($"Таран своих/союзных снарядов и до {ePropWord} · LVL {mbe.EffectiveCombatLevel(unit)}", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag(
                        mbe.KnockbackStunDuration > 1e-4f
                            ? $"Оглушение {mbe.KnockbackStunDuration:0.##} с + отбрасывание {mbe.EffectiveKnockbackDistance(unit):0}"
                            : $"Отбрасывание {mbe.EffectiveKnockbackDistance(unit):0} (без оглушения; боулинг)",
                        CodexTagKind.Neutral));
                    break;
                case MetalBatF mbf:
                    node.Tags.Add(new CodexTag($"Защита LVL {mbf.EffectiveDeflectLevel(unit)} (пробивается направленными в цель)", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"Оглушение {mbf.FinalStunDuration:0.##} с финальным ударом", CodexTagKind.Synergy));
                    break;
                case MetalBatR mbr:
                    int mbrShield = MetalBatW.ResolveAirborneShieldLevel(unit);
                    string mbrPop = mbrShield > 0
                        ? $"подбрасывает {mbr.EffectivePopPropCount(unit)} щита LVL {mbrShield}"
                        : $"подбрасывает {mbr.EffectivePopPropCount(unit)} объекта";
                    node.Tags.Add(new CodexTag($"Запускает до {mbr.EffectiveMaxPropsLaunched(unit)} объектов (радиус {mbr.PropLaunchRadius:0}) · {mbrPop}", CodexTagKind.Synergy));
                    break;
                case MetalBatTUnbroken mbtu:
                    node.Tags.Add(new CodexTag($"Талант: Несломленный дух · только <50% HP / бессмертие · порог ≥ {mbtu.CounterMinDamage:0} урона", CodexTagKind.Upgrade));
                    node.Tags.Add(new CodexTag($"Тратит весь Дух (+{mbtu.SpiritDamagePctPerPoint:0.##}%/Дух) · {mbtu.MinDamageMultiplier:0.#}–{mbtu.MaxDamageMultiplier:0.#}× СИЛ", CodexTagKind.Combo));
                    break;
                case MetalBatTCatch mbtc:
                    node.Tags.Add(new CodexTag("Талант: Техничность · перехват в полёте / после удара", CodexTagKind.Upgrade));
                    node.Tags.Add(new CodexTag("Снаряд/объект → удар по земле · Герой → обратный удар + удар по земле", CodexTagKind.Combo));
                    break;
                case MetalBatCombo mbg:
                    node.RequiresRelic = true;
                    node.IsOncePerRound = true;
                    node.Tags.Add(new CodexTag("Требует реликвию · 1× за раунд", CodexTagKind.Relic));
                    node.Tags.Add(new CodexTag($"Защита LVL {mbg.EffectiveDefenseLevel(unit)} (360°) · буйство {mbg.SlamDuration:0.#} с (радиус {mbg.SlamRadius:0})", CodexTagKind.Combo));
                    node.Tags.Add(new CodexTag($"Макс. Дух при попадании · финал: отбрасывание {mbg.FinalKnockbackDistance:0}", CodexTagKind.Synergy));
                    break;
                case BillyQ bq:
                    node.Tags.Add(new CodexTag("Векторный первый рикошет", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"С D: +{bq.DExtraRicochets} авто-рикошета", CodexTagKind.Synergy));
                    break;
                case BillyW bw:
                    node.Tags.Add(new CodexTag($"Векторный разлёт · {bw.PelletCount} дробинок ({bw.SpreadAngle:0}°)", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"От земли, стен и объектов · с D: оглушение {bw.DStunPerPellet:0.##} с за дробинку", CodexTagKind.Synergy));
                    break;
                case BillyE be:
                    node.Tags.Add(new CodexTag($"Отскок · +{be.BonusRange:0} дальности Q/W · Ж2: сквозь стены и обзор 200", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"С D: веер из {be.BulletCount} пуль LVL 1", CodexTagKind.Synergy));
                    break;
                case BillyD bd:
                    node.Tags.Add(new CodexTag($"Барабан {bd.MaxBullets} патронов · дальняя атака {bd.AttackRange:0}", CodexTagKind.Passive));
                    node.Tags.Add(new CodexTag("Переключение не прерывает действия", CodexTagKind.Synergy));
                    break;
                case BillyF:
                    node.Tags.Add(new CodexTag("Мгновенная перезарядка на ходу · Ж1: −6 с КД и 600 скорости (2 с)", CodexTagKind.Neutral));
                    break;
                case BillyR br:
                    node.Tags.Add(new CodexTag($"Сужающийся конус {br.StartAngle:0}° → {br.EndAngle:0}° · до ×{br.MaxDamageMult:0.#}", CodexTagKind.Combo));
                    node.Tags.Add(new CodexTag($"С D: {br.DPurePct:0}% чистый урон и замедление", CodexTagKind.Synergy));
                    break;
                case BillyT bt:
                    node.Tags.Add(new CodexTag("Талант: Громовержец", CodexTagKind.Upgrade));
                    node.Tags.Add(new CodexTag($"Засада {bt.AmbushDuration:0.#} с · {bt.ShotCount} выстрела сквозь неуязвимость · −{bt.MrReductionPct:0.#}% маг. сопр./попадание", CodexTagKind.Combo));
                    break;
                case BillyCombo bg:
                    node.Tags.Add(new CodexTag($"От первого лица · {bg.MaxShots} сквозных выстрелов · обзор сквозь стены", CodexTagKind.Combo));
                    node.Tags.Add(new CodexTag($"6-й выстрел ×{bg.FinalShotMult:0.#} · 1 раз за раунд", CodexTagKind.OncePerRound));
                    break;
                case HeiD:
                    node.Tags.Add(new CodexTag("Скрывает здоровье · ночью +200 обзора · базовые кинжалы (A + ЛКМ)", CodexTagKind.Passive));
                    node.Tags.Add(new CodexTag("Ж2: Притворная смерть, кинжалы сквозь здания + обзор · Ж4: 6 зарядов (6 с) · импульс: скорость 600, +1 с к E", CodexTagKind.Synergy));
                    break;
                case HeiQ hq:
                    node.Tags.Add(new CodexTag($"Привязь {hq.TetherDuration:0.#} с (запрет отхода) · бросок Q2 в точку", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag("Поднимает свои кинжалы в воздух · электризует объекты · ПКМ: фильтр объектов (по умолчанию выкл.)", CodexTagKind.Neutral));
                    break;
                case HeiW hw:
                    node.Tags.Add(new CodexTag($"3D-полёт до {hw.MaxRange:0} · SS падение LVL {hw.SlamCombatLevel} · урон сбивает с оглушением", CodexTagKind.Neutral));
                    node.Tags.Add(new CodexTag("Бесплатный зацеп за парящий кинжал · не снимает невидимость E", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag("К2: +1 заряд · зацеп за союзников и врагов · воздушный захват LVL 2", CodexTagKind.Upgrade));
                    break;
                case HeiE he:
                    node.Tags.Add(new CodexTag($"Рывок (из воздуха W; Ж1 — сквозь здания) · невидимость {he.AmbushWindow:0.#} с · выпад ({he.AmbushRadius:0})", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag("Ток по Хэю продлевает E и невидимость (+1 с, до +2 с)", CodexTagKind.Combo));
                    break;
                case HeiF hf:
                    node.Tags.Add(new CodexTag($"Обездвиживание {hf.RootDuration:0.##} с (Ж2: сквозь стены · Ж4: 2 с) · в полёте W (Ж3): залп кинжалов и SS", CodexTagKind.Combo));
                    node.Tags.Add(new CodexTag("Подбор кинжалов обновляет дальность и даёт +25% урона", CodexTagKind.Synergy));
                    break;
                case HeiR hr:
                    node.Tags.Add(new CodexTag($"Неуязвимость · {hr.StrikeCount} ударов + финал · восполняет кинжалы", CodexTagKind.Combo));
                    node.Tags.Add(new CodexTag("К1: 23 с без цели · в цель (в W только в цель) с 0–5 молниями (чистый урон, на 4+ уход в тень 5/10 с и вся карта, 750/1500 объекты) и меткой на 15 с", CodexTagKind.Upgrade));
                    break;
                case HeiT ht:
                    node.Tags.Add(new CodexTag("Снимает барьеры · урон от недостающего HP · +1 заряд W при убийстве", CodexTagKind.Combo));
                    node.Tags.Add(new CodexTag($"По тросу/сети: LVL {ht.CombatLevel + 1} · разрыв F (+50%) · в полёте W (Ж3): удар рукой + электроволна 2000 (3 разряда, электризация объектов и блэкаут света ночью)", CodexTagKind.Synergy));
                    break;
                case HeiCombo hg:
                    node.RequiresRelic = true;
                    node.IsOncePerRound = true;
                    node.Tags.Add(new CodexTag("Требует реликвию · 1× за раунд", CodexTagKind.Relic));
                    node.Tags.Add(new CodexTag($"Ночь · обзор вражеских героев ≤ {hg.EnemyVisionCap:0}", CodexTagKind.Combo));
                    node.Tags.Add(new CodexTag($"+1 заряд W и −50% КД W · разряды от проводящих объектов (замедление {hg.PropShockSlowPercent:0}% на {hg.PropShockSlowDuration:0.##} с)", CodexTagKind.Synergy));
                    break;
                case RicardoD rd:
                    node.Tags.Add(new CodexTag($"Пассивно · до {rd.MaxStacks} зарядов Мести (+{rd.StrengthPerStack:0} СИЛ / заряд)", CodexTagKind.Passive));
                    node.Tags.Add(new CodexTag($"Метка мести ({rd.MarkDuration:0} с) или {rd.MaxStacks} зарядов усиливают Q / W / E / R / T / G", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"Кровотечение (до {rd.BleedMaxStacks} зарядов) · урон при применении способностей врагом", CodexTagKind.Synergy));
                    if (rd.FamilyForm != null)
                    {
                        float ricCounterMin = RicardoF.Of(unit)?.CounterMinDamage ?? RicardoF.DefaultCounterMinDamage;
                        var fam = CreateNode(rd.FamilyForm, unit, -1, "D", "ЗАМЕНА D · Красный талант «The Family»", CodexLinkKind.StanceForm);
                        fam.Tags.Add(new CodexTag("Талант: The Family", CodexTagKind.Upgrade));
                        fam.Tags.Add(new CodexTag($"Охрана союзника ({rd.FamilyForm.GuardDuration:0} с) · телепорт и перехват урона", CodexTagKind.Synergy));
                        fam.Tags.Add(new CodexTag($"На 10 зарядах (урон ≥ {ricCounterMin:0}): бесплатная контратака F", CodexTagKind.Combo));
                        node.Children.Add(fam);
                    }
                    if (rd.MiddleForm != null)
                    {
                        var mid = CreateNode(rd.MiddleForm, unit, -1, "D", "ЗАМЕНА D · Красный талант «The Middle»", CodexLinkKind.StanceForm);
                        mid.Tags.Add(new CodexTag("Талант: The Middle", CodexTagKind.Upgrade));
                        mid.Tags.Add(new CodexTag($"Сразу {rd.MaxStacks} зарядов · перегрузка на {rd.MiddleForm.OverloadDuration:0.#} с", CodexTagKind.Combo));
                        mid.Tags.Add(new CodexTag($"Во время перегрузки +{Mathf.RoundToInt(rd.MiddleForm.MagicResistBonus * 100f)}% магического сопротивления · скорость перезарядки ×{rd.MiddleForm.CooldownRate:0.#}", CodexTagKind.Synergy));
                        mid.Tags.Add(new CodexTag($"До {RicardoTalents.TheMiddleMaxMarks} Меток мести · истощение {RicardoTalents.TheMiddleCrashDuration:0} с после окончания", CodexTagKind.Synergy));
                        node.Children.Add(mid);
                    }
                    break;
                case RicardoQ rq:
                    node.Tags.Add(new CodexTag($"Серия рекастов ({rq.RecastWindow:0.#} с): 2 удара (3 при 5+ зарядах)", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag("Финальный пинок: отбрасывание · оглушение и доп. урон только о стену", CodexTagKind.Neutral));
                    node.Tags.Add(new CodexTag("Талант Don't Resist: 3 / 4 / 5 ударов", CodexTagKind.Upgrade));
                    break;
                case RicardoW rw:
                    node.Tags.Add(new CodexTag($"Управляемый рывок-захват ({rw.DashDistance:0}, LVL {rw.EffectiveCombatLevel(unit)}) · 3 удара", CodexTagKind.Neutral));
                    node.Tags.Add(new CodexTag("Обычный рывок: замедляется, прерывается обездвиживанием, вступает в столкновения", CodexTagKind.Neutral));
                    node.Tags.Add(new CodexTag("Метка или 10 зарядов: усиленный финал и оглушение", CodexTagKind.Synergy));
                    break;
                case RicardoE:
                    node.Tags.Add(new CodexTag("Направленный в цель рывок за спину сквозь препятствия", CodexTagKind.Neutral));
                    node.Tags.Add(new CodexTag("Метка или 10 зарядов: второй удар с отбрасыванием · оглушение только о стену", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"Талант Brush it Off: рывок в точку сквозь стены (перезарядка {RicardoTalents.BrushItOffPointDashCooldown:0} с)", CodexTagKind.Upgrade));
                    break;
                case RicardoF rf:
                    node.Tags.Add(new CodexTag($"Срабатывает от урона ≥ {rf.CounterMinDamage:0} · при срабатывании: барьер {rf.BarrierMissingHpPct:0}% недостающего здоровья и очищение", CodexTagKind.Neutral));
                    node.Tags.Add(new CodexTag("Контратака: 0–4 удар · 5–9 бесплатная E · 10 бесплатная T на месте (останавливает рывки, кроме комбо)", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag("Метка на атакующем: доп. оглушение · срабатывание всегда уводит F на перезарядку", CodexTagKind.Combo));
                    break;
                case RicardoR rr:
                    node.Tags.Add(new CodexTag("Управляемый рывок-захват · полёт в небе с выбором точки падения", CodexTagKind.Combo));
                    node.Tags.Add(new CodexTag($"Защита в полёте LVL {rr.EffectiveDefenseLevel(unit)} (сбивается направленными в цель и выше LVL)", CodexTagKind.Synergy));
                    break;
                case BrunoQ bq:
                    node.Tags.Add(new CodexTag($"Дальность {bq.CastRange:0} · быстрая притяжка {bq.PullSpeed:0}", CodexTagKind.Combo));
                    node.Tags.Add(new CodexTag($"Подбрасывание {bq.KnockupDuration:0.##} с · через портал F ({bq.PortalReachRadius:0})", CodexTagKind.Synergy));
                    break;
                case BrunoW bw:
                    node.Tags.Add(new CodexTag($"Длина {bw.TrackLength:0} · до {bw.TrackDuration:0.#} с · {bw.MaxRides} проезда · рывок {bw.DashSpeed:0}", CodexTagKind.Combo));
                    node.Tags.Add(new CodexTag("В рывке: Q пинок (подбрасывание) · W разворот", CodexTagKind.Neutral));
                    if (bw.RideKickForm != null)
                    {
                        var kn = CreateNode(bw.RideKickForm, unit, -1, "W → Q", "В РЫВКЕ · пинок", CodexLinkKind.StanceForm);
                        kn.Tags.Add(new CodexTag($"Подбрасывание + обездвиживание {bw.KickStunDuration:0.##} с (без оглушения)", CodexTagKind.Combo));
                        node.Children.Add(kn);
                    }
                    if (bw.RideReverseForm != null)
                        node.Children.Add(CreateNode(bw.RideReverseForm, unit, -1, "W → W", "В РЫВКЕ · разворот", CodexLinkKind.StanceForm));
                    break;
                case BrunoE be:
                    node.Tags.Add(new CodexTag($"Проскок {be.DashDistance:0} сквозь стены · круговая защита LVL {be.EffectiveDefenseLevel(unit)} · без Стенда", CodexTagKind.Combo));
                    node.Tags.Add(new CodexTag($"Уклонение: -{be.EvadeCooldownRefund:0.#} с перезарядки · +{be.EvadeBarrierRestorePercent:0}% барьера D", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"{be.RipCount} разрыва на {be.MarkDuration:0.#} с (-{be.MarkSlowPercent:0}%) → взрывы через {be.RipInterval:0.##} с (-{be.RipDashSlowPercent:0}% рывков)", CodexTagKind.Neutral));
                    if (be.UnzipForm != null)
                        node.Children.Add(CreateNode(be.UnzipForm, unit, -1, "E → E", "ПОВТОРНО · подрыв 3 разрывов", CodexLinkKind.Recast));
                    break;
                case BrunoStandBarrier bsb:
                    node.Tags.Add(new CodexTag($"Передний барьер {bsb.DefenseAngle:0}° · {bsb.BarrierHpPercent:0.#}% макс. здоровья · иммунитет к оглушению спереди (кроме G)", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"Восстановление через {bsb.RegenDelay:0.#} с без урона · не снимается оглушением Стенда", CodexTagKind.Neutral));
                    break;
                case BrunoD bd:
                    node.Tags.Add(new CodexTag($"{bd.MaxZippers} заряда ({bd.ChargeRestoreTime:0.#} с) · до {bd.MaxZippers} молний · связь ≤ {bd.LinkMaxRange:0}", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"Укрытие до {bd.MaxHideDuration:0.#} с · перезарядка входа {bd.ReenterCooldown:0.#} с · 3 выхода (Q / W / E)", CodexTagKind.Neutral));
                    if (bd.ExitQ != null)
                        node.Children.Add(CreateNode(bd.ExitQ, unit, -1, "F → Q", "ВЫХОД · обычный", CodexLinkKind.StanceForm));
                    if (bd.ExitW != null)
                    {
                        var wn = CreateNode(bd.ExitW, unit, -1, "F → W", "ВЫХОД · апперкот Sticky Fingers", CodexLinkKind.StanceForm);
                        wn.Tags.Add(new CodexTag($"Подбрасывание + обездвиживание {bd.UppercutStunDuration:0.##} с · LVL {bd.UppercutCombatLevel}", CodexTagKind.Combo));
                        node.Children.Add(wn);
                    }
                    if (bd.ExitE != null)
                    {
                        var en = CreateNode(bd.ExitE, unit, -1, "F → E", "ВЫХОД · захват и утягивание к входу", CodexLinkKind.StanceForm);
                        en.Tags.Add(new CodexTag($"Утягивает жертву в портал входа · LVL {bd.GrabCombatLevel}", CodexTagKind.Combo));
                        node.Children.Add(en);
                    }
                    break;
                case BrunoR br:
                    node.Tags.Add(new CodexTag($"Короткий рывок Стенда {br.DashDistance:0} · LVL {br.CombatLevel} · активация по 1-й цели", CodexTagKind.Combo));
                    node.Tags.Add(new CodexTag($"Круговой щит 360° · LVL {br.EffectiveShieldLevel(unit)} на Бруно и Стенде (подготовка и серия)", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"Серия {br.BarrageHitCount} ударов с проталкиванием · подбрасывание {br.KnockupDuration:0.##} с под T", CodexTagKind.Synergy));
                    break;
                case BrunoT bt:
                    node.Tags.Add(new CodexTag($"Поиск подброшенного врага вокруг Стенда ({bt.CastRadius:0})", CodexTagKind.Combo));
                    node.Tags.Add(new CodexTag($"Вбивание в землю на месте · оглушение {bt.SlamStunDuration:0.##} с · +1 заряд (до {bt.MaxStacks})", CodexTagKind.Synergy));
                    if (bt.ArrivederciForm != null)
                    {
                        var an = CreateNode(bt.ArrivederciForm, unit, -1, "T ×3", "НА 3 ЗАРЯДАХ · Arrivederci", CodexLinkKind.StanceForm);
                        an.Tags.Add(new CodexTag($"Серия {bt.ArrivederciForm.BarrageDuration:0.#} с снизу вверх · отбрасывание {bt.ArrivederciForm.FinisherKnockbackDistance:0}", CodexTagKind.Combo));
                        an.Tags.Add(new CodexTag("Иммунитет к оглушению на время серии (сбивается только комбинациями G)", CodexTagKind.Synergy));
                        an.Tags.Add(new CodexTag($"Круговой щит 360° · LVL {bt.ArrivederciForm.EffectiveShieldLevel(unit)} на Бруно и Стенде", CodexTagKind.Synergy));
                        an.Tags.Add(new CodexTag($"LVL {bt.ArrivederciForm.CombatLevel} · добивание разрывает цель на куски", CodexTagKind.Synergy));
                        node.Children.Add(an);
                    }
                    break;
                case BrunoCombo bc:
                    node.RequiresRelic = true;
                    node.IsOncePerRound = true;
                    node.Tags.Add(new CodexTag("Требует реликвию · 1× за раунд", CodexTagKind.Relic));
                    node.Tags.Add(new CodexTag($"Рывок Стенда {bc.DashDistance:0} · LVL {bc.CombatLevel}", CodexTagKind.Combo));
                    node.Tags.Add(new CodexTag($"Серия {bc.RushHitCount} ударов за {bc.RushTotalDuration:0.##} с → отбрасывание {bc.LaunchDistance:0} к банде", CodexTagKind.Synergy));
                    break;
                case RicardoT rt:
                    node.Tags.Add(new CodexTag($"Круговая защита LVL {rt.DefenseLevel} (LVL {rt.FullStacksDefenseLevel} при 10 зарядах) · сбивается оглушением", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"Метка или 10 зарядов: бонус урона и оглушение {rt.MarkedStunDuration:0.##} с", CodexTagKind.Combo));
                    break;
                case RicardoCombo rc:
                    node.RequiresRelic = true;
                    node.IsOncePerRound = true;
                    node.Tags.Add(new CodexTag("Требует реликвию · 1× за раунд", CodexTagKind.Relic));
                    node.Tags.Add(new CodexTag($"Удержание до {rc.HoldDuration:0.#} с · повторное нажатие G бросает цель", CodexTagKind.Combo));
                    node.Tags.Add(new CodexTag("От захвата до приземления Рикардо защищён от оглушения, жертве недоступны движение и W Мастера", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"Прыжок в небо и удар по площади (радиус {rc.LandingRadius:0})", CodexTagKind.Combo));
                    break;
                case RohanQ rq:
                    node.Tags.Add(new CodexTag($"Сквозь стены · {rq.HitsRequired} попадания → усиленная Q (радиус {rq.EmpoweredRange:0})", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"В радиусе {rq.MeleeRange:0} → взмахи пером (раздельная перезарядка)", CodexTagKind.Neutral));
                    if (rq.Melee != null)
                    {
                        var mq = CreateNode(rq.Melee, unit, -1, "Q · близко", "ВБЛИЗИ · взмахи пером", CodexLinkKind.StanceForm);
                        mq.Tags.Add(new CodexTag($"{rq.Melee.HitCount} удара · отбрасывание {rq.Melee.KnockbackDistance:0}", CodexTagKind.Neutral));
                        node.Children.Add(mq);

                        var eq = CreateNode(rq.Melee, unit, -1, "Q · метка", "ПОЛНАЯ МЕТКА · захват", CodexLinkKind.StanceForm);
                        eq.Visual = AbilityVisual.RohanEmpoweredQVisual;
                        eq.Title = eq.Visual.Title;
                        eq.Cooldown = 0f;
                        eq.Tags.Add(new CodexTag($"Без перезарядки · радиус {rq.EmpoweredRange:0} · вырывает случайную базовую способность", CodexTagKind.Combo));
                        node.Children.Add(eq);
                    }
                    break;
                case RohanStandController rd:
                    node.Tags.Add(new CodexTag($"3 правила за раздачу (2 + авто) · проверка через {RohanBookData.ArmGraceSeconds:0.#} с", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"Стенд Heaven's Door · поводок {rd.EffectiveLeashRange(unit):0} · маг. сопр. {Mathf.RoundToInt(rd.StandMagicResist * 100f)}%", CodexTagKind.Passive));
                    node.Tags.Add(new CodexTag("Видит КД способностей в обзоре и предметы врагов даже в тумане", CodexTagKind.Passive));
                    break;
                case RohanW rw:
                    node.Tags.Add(new CodexTag($"Векторный бросок до {rw.MaxThrowDistance:0} · работает на себя, союзников и врагов", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"Падение: радиус {rw.ImpactRadius:0} · замедление −{rw.SlowPercent:0}% на {rw.SlowDuration:0.#} с · LVL {rw.CombatLevel}", CodexTagKind.Combo));
                    break;
                case RohanE re:
                    node.Tags.Add(new CodexTag($"Оглушение {re.StunDuration:0.##} с · отключение случайной способности на {re.EffectiveDisableDuration(unit):0.#} с", CodexTagKind.Combo));
                    node.Tags.Add(new CodexTag("Отбрасывание + раздельная пачка бумаги при применении на землю", CodexTagKind.Synergy));
                    if (re.PaperStack != null)
                    {
                        var ps = CreateNode(re.PaperStack, unit, -1, "E · земля", "НА ЗЕМЛЮ · пачка бумаги", CodexLinkKind.StanceForm);
                        ps.Tags.Add(new CodexTag($"До {re.PaperStack.MaxStacks} пачек ({re.PaperStack.StackDuration:0} с) · {re.PaperStack.SheetCount} листов · {re.PaperStack.KnockbackDamageMultiplier:0.#}× при закидывании", CodexTagKind.Synergy));
                        node.Children.Add(ps);
                    }
                    break;
                case RohanR rr:
                    node.Tags.Add(new CodexTag($"Рывок Стенда {rr.EffectiveDashDistance(unit):0} · оглушение {rr.StunDuration:0.##} с · запрет атаковать Рохана {rr.LockDuration:0.#} с · LVL {rr.CombatLevel}", CodexTagKind.Combo));
                    node.Tags.Add(new CodexTag("Защищает Рохана и Стенд от атак, направленных и площадных умений цели", CodexTagKind.Synergy));
                    break;
                case RohanF rf:
                    node.Tags.Add(new CodexTag($"Развеивание · +{rf.MoveSpeedBonus:0} скорости · +{rf.AllStatsBonus:0} ко всем характеристикам ({rf.Duration:0.#} с)", CodexTagKind.Synergy));
                    if (rf.ZealDash != null)
                    {
                        var zd = CreateNode(rf.ZealDash, unit, -1, "F → F", "ТАЛАНТ «РВЕНИЕ» · перенос к союзнику", CodexLinkKind.Recast);
                        zd.Tags.Add(new CodexTag($"Дальность {RohanTalents.ZealDashRange:0} · круговая защита LVL {rf.ZealDash.EffectiveDefenseLevel(unit)}", CodexTagKind.Upgrade));
                        node.Children.Add(zd);
                    }
                    break;
                case RohanT rt:
                    node.Tags.Add(new CodexTag($"Сектор {rt.ConeAngle:0}° · дальность {rt.ConeRange:0} · длительность {rt.Duration:0.#} с", CodexTagKind.Combo));
                    node.Tags.Add(new CodexTag($"Взгляд {rt.GazeRequired:0.#} с → безмолвие и блокировка предметов на {rt.DebuffDuration:0.#} с", CodexTagKind.Synergy));
                    break;
                case RohanCombo rg:
                    node.RequiresRelic = true;
                    node.IsOncePerRound = true;
                    node.Tags.Add(new CodexTag("Требует реликвию · 1× за раунд", CodexTagKind.Relic));
                    node.Tags.Add(new CodexTag($"Скрытое окно {rg.ArmWindow:0.#} с → остановка времени {rg.TimeStopDuration:0.#} с и воскрешение ({rg.ReviveHealthPercent:0}% здоровья)", CodexTagKind.Combo));
                    node.Tags.Add(new CodexTag($"До конца раунда: +{rg.LevelBonus} LVL, +{rg.MoveSpeedBonus:0} скорости, чистый урон, T 360° и усиленная D", CodexTagKind.Synergy));
                    break;
                case KiraStandController _:
                    node.IsPassive = true;
                    node.Tags.Add(new CodexTag("Пассивно · Стенд Killer Queen", CodexTagKind.Passive));
                    node.Tags.Add(new CodexTag("Поводок 460 · маг. защита стенда 30%", CodexTagKind.Passive));
                    break;
                case KiraQ _:
                    node.Tags.Add(new CodexTag($"Выпад стенда на ходу · заряды контакта (до 2 от Q, макс. {KiraContactBombModifier.MaxStacks})", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag("Клик по объекту карты ведёт стенда точно к нему · пинает пузыри E", CodexTagKind.Synergy));
                    break;
                case KiraW kw:
                    node.Tags.Add(new CodexTag("До 3 зарядов · рикошет от стен · сигнал вблизи 140", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"Подрывается D · отбрасывание врагов только спустя {kw.CoinKnockbackDelay:0.#} с на земле", CodexTagKind.Combo));
                    break;
                case KiraE _:
                    node.Tags.Add(new CodexTag("До 2 зарядов · полупрозрачный пузырь Stray Cat", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag("Проявляется для врагов ближе 320 · пинается Q и подрывается D", CodexTagKind.Combo));
                    break;
                case KiraD kd:
                    node.Tags.Add(new CodexTag($"До 5 мин (шаг {kd.MinMineSpacing:0}) · удержание D — вектор · Alt+D — прыжок (КД {kd.BlastJumpCooldown:0.#} с) или притяжка", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"Ручная серия подрывов (+15% за звено, до {KiraD.MaxManualChainStacks}×) · «Тепловая метка»", CodexTagKind.Combo));
                    node.Tags.Add(new CodexTag("В полёте от взрыва запрещает ходьбу и останавливает рывки (без оглушения)", CodexTagKind.Neutral));
                    break;
                case KiraF _:
                    node.Tags.Add(new CodexTag("Автономная бомба (11 с) · приоритет по «Тепловой метке»", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag("Повторное F — досрочный отзыв · контроль замедляет левую руку Киры", CodexTagKind.Neutral));
                    break;
                case KiraR kr:
                    node.Tags.Add(new CodexTag("Рывок стенда с захватом → 10 ударов + взрывной финал", CodexTagKind.Combo));
                    node.Tags.Add(new CodexTag($"Накладывает +{kr.AppliedContactStacks} заряд «Первой бомбы»", CodexTagKind.Synergy));
                    break;
                case KiraT _:
                    node.Tags.Add(new CodexTag("Захват и 3 ручных направленных взрыва (D / T · снимается сильным развеиванием)", CodexTagKind.Combo));
                    node.Tags.Add(new CodexTag("Каждый взрыв запускает жертву в направлении курсора", CodexTagKind.Synergy));
                    break;
                case KiraCombo kc:
                    node.RequiresRelic = true;
                    node.IsOncePerRound = true;
                    node.Tags.Add(new CodexTag("Требует реликвию · 1× за раунд · без возврата перезарядки", CodexTagKind.Relic));
                    node.Tags.Add(new CodexTag($"Тайное внедрение в героя на {kc.ImplantDuration:0.#} с → при гибели носителя откат боя к моменту применения", CodexTagKind.Combo));
                    node.Tags.Add(new CodexTag($"Убийца: {kc.FatedBlastMaxHpPercent:0}% чистым ({kc.FatedBlastStunDuration:0.#} с оглуш.), соучастники (≥{kc.MinDoomDamagePercent:0}%): {kc.FatedAssistMaxHpPercent:0}% ({kc.FatedAssistStunDuration:0.#} с) · стенд и F отключены", CodexTagKind.Synergy));
                    break;
                case OkadaQ _:
                    node.Tags.Add(new CodexTag("Нетаргетный перенос за точку + обратный пролёт к старту · при попадании пролетает на 360 ед. сквозь цель · с D — 2 клона", CodexTagKind.Synergy));
                    break;
                case OkadaW ow:
                    node.Tags.Add(new CodexTag($"Веерный разрез + отскок · клон в иайдо-стойке (1-в-1 с E) копит урон до +{ow.MaxChargeBonusPercent:0}% для авто-капкана и рекаст-свапа", CodexTagKind.Synergy));
                    break;
                case OkadaE oe:
                    node.Tags.Add(new CodexTag($"Иайдо-стойка ({oe.TriggerRadius:0}, −{oe.DamageReductionPercent:0}% урона): заряд урона до +{oe.MaxChargeBonusPercent:0}% · авто-перехват ({oe.TrapRootDuration:0.##} с обездвиживания), повторный выпад или авто-выпад на полном заряде", CodexTagKind.Synergy));
                    break;
                case OkadaD od:
                    node.Tags.Add(new CodexTag($"Парирование LVL {od.ParryLevel} ({od.ParryDuration:0.##} с): обычное пропускает {OkadaD.ParryChipDamageFraction * 100f:0}% урона, Perfect ({OkadaD.PerfectParryWindow:0.##} с) блокирует 100% → крадёт приём в R · КД {od.ParrySuccessCooldown:0.#} / {od.Cooldown:0.#} с", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"Активно {od.ActiveDuration:0.#} с · пассивно {od.PassiveDuration:0.#} с за убийство или смерть рядом ({od.PassiveRadius:0})", CodexTagKind.Passive));
                    break;
                case OkadaF of:
                    node.Tags.Add(new CodexTag($"Клещи Хитокири ({of.Radius:0}): 2 фантома (3 под D) стягивают к центру и оглушают на {of.StunDuration:0.##} с", CodexTagKind.Synergy));
                    break;
                case OkadaShimatsuken os:
                    node.Tags.Add(new CodexTag($"Гибридное воровство приёма на {os.StolenDuration:0} с через парирование D (6 мечевых форм + свойства цели)", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag("Иконка, форма и LVL украденного скила отображаются прямо на слоте R", CodexTagKind.Passive));
                    break;
                case OkadaR or_:
                    node.Tags.Add(new CodexTag($"Домен тишины ({or_.DomainRadius:0}): невидимость + шквал чистых разрезов → выныривание-финал с оглушением {or_.FinisherStun:0.##} с (слот T)", CodexTagKind.Combo));
                    node.Tags.Add(new CodexTag("Прерывается оглушением или выходом из круга · сильное очищение в финале", CodexTagKind.Synergy));
                    break;
                case OkadaCombo oc:
                    node.RequiresRelic = true;
                    node.IsOncePerRound = true;
                    node.Tags.Add(new CodexTag("Требует реликвию · 1× за раунд", CodexTagKind.Relic));
                    node.Tags.Add(new CodexTag($"Рывок LVL 3 ({oc.DashRange:0}) → дуэль на реакцию с блефами ({oc.FlashMinDelay:0.##}–{oc.FlashMaxDelay:0.##} с) → полная чистая серия FGO, клэш ({oc.ClashDamagePercent:0}%) или отбив с кражей приёма в R", CodexTagKind.Combo));
                    break;
                case HassanD hd:
                    node.Tags.Add(new CodexTag($"Простой у стены (не пропов) {hd.StandStealthDelay:0.#} с → оптический камуфляж (не спадает при ходьбе вдоль домов; запас {hd.StealthLingerDuration:0.#} с тратится только вдали от стен, −{hd.StealthCastCost:0.##} с за применение) · >{hd.StealthDisruptDamage:0} прямого урона сбивает на {hd.StealthDisruptDuration:0.#} с", CodexTagKind.Passive));
                    node.Tags.Add(new CodexTag($"Сброс плаща + рывок ({hd.DashDistance:0}) + неуязвимость {hd.InvulnerabilityDuration:0.#} с + оптический камуфляж {hd.CloakDuration:0.#} с · без плаща сопротивление магии = 0", CodexTagKind.Synergy));
                    if (hd.Recast != null)
                    {
                        var recNode = CreateNode(hd.Recast, unit, -1, "D → D", $"ПОВТОРНОЕ ПРИМЕНЕНИЕ · укрытие в плаще ({hd.RecastWindow:0.#} с)", CodexLinkKind.Recast);
                        recNode.Tags.Add(new CodexTag($"Истинная невидимость в плаще + клон в камуфляже ({hd.CloneHealth:0} здоровья) · Q — веер кинжалов, W +{hd.CloakEmpowerWRangeBonus:0}", CodexTagKind.Combo));
                        node.Children.Add(recNode);
                    }
                    break;
                case HassanQ hq:
                    node.Tags.Add(new CodexTag($"{hq.DirkCount} кинжал сквозь стены (до {hq.BaseMaxCharges} зарядов) · со стены W — веер из {hq.WallFanDirkCount} кинжалов · из плаща D — круговой веер из {hq.FanDirkCount} кинжалов (до {hq.FanMaxHitsPerTarget} по цели) · +{hq.FlankBonusPoisonPct:0}% яда в спину", CodexTagKind.Synergy));
                    break;
                case HassanW hw:
                    node.Tags.Add(new CodexTag($"{hw.BaseMaxCharges} заряда ({hw.BetweenChargeCooldown:0.#} с между зарядами, восстановление {hw.ChargeRestoreTime:0.#} с) · перепрыгивает малые объекты, всегда останавливается на зданиях · прыжок в плащ D бесплатно вызывает веер Q", CodexTagKind.Synergy));
                    if (hw.Recast != null)
                    {
                        var recNode = CreateNode(hw.Recast, unit, -1, "W → W", $"ПОВТОРНОЕ ПРИМЕНЕНИЕ · зацеп на стене ({hw.WallPerchDuration:0.#} с)", CodexLinkKind.Recast);
                        recNode.Tags.Add(new CodexTag($"Векторный отскок на {hw.WallReboundDistance:0} ({hw.ReboundAgiMult:0.##} × ЛОВ, пролёт мимо врага поражает кинжалом и накладывает стак яда как от Q) · на стене доступны только 1 веер Q, W2, предметы и Мастер · оглушение сбивает со стены", CodexTagKind.Combo));
                        node.Children.Add(recNode);
                    }
                    break;
                case HassanE he:
                    node.Tags.Add(new CodexTag($"Срыв бинтов ({he.UnsealRadius:0}, отбрасывание {he.UnsealPushDistance:0}) + плащ на земле как от D → стойка Шайтана на {he.BaseStanceDuration:0.#} с (+{he.MoveSpeedPct:0}% скорости, удары {he.TransplantAttackRange:0} с темпом ×{he.TransplantAttackRateMult:0.##} вспарывают {he.ClawCarvePoisonPct:0}% яда в чистый урон и исцеление)", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"В стойке Q выпускает ближний веер LVL 2 из {he.ShotgunDirkCount} кинжалов на дальность {he.ShotgunRange:0} (до {he.ShotgunMaxHitsPerTarget} попаданий по одной цели)", CodexTagKind.Combo));
                    if (he.Recast != null)
                    {
                        var recNode = CreateNode(he.Recast, unit, -1, "E → E", $"ПОВТОРНОЕ ПРИМЕНЕНИЕ · завершающий удар в стойке ({he.BaseStanceDuration:0.#} с)", CodexLinkKind.Recast);
                        recNode.Tags.Add(new CodexTag($"Рубящий удар ({he.FinisherRange:0}, {he.FinisherAgiMult:0.##} × ЛОВ + вспарывание {he.FinisherCarvePoisonPct:0}% яда в чистый урон и исцеление) + зашивание плоти ({he.FinisherBaseHealAgiMult:0.##} × ЛОВ) и +1 заряд Q по герою/Мастеру → отскок назад на {he.BackhopDistance:0}", CodexTagKind.Combo));
                        node.Children.Add(recNode);
                    }
                    break;
                case HassanF hf:
                    node.Tags.Add(new CodexTag($"Ловушка на домах, деревьях и стенах (до {hf.MaxTraps}, перезарядка слота {hf.SlotCooldown:0.#} с после срабатывания/поломки, дистанция {hf.MinTrapSpacing:0}) · видна {hf.VisibleDuration:0.#} с → невидимость · авто-выстрел Q в радиусе {hf.TriggerRadius:0}", CodexTagKind.Synergy));
                    break;
                case HassanT ht:
                    node.Tags.Add(new CodexTag($"Песчаная туча ({ht.CastRange:0}, радиус {ht.BaseCloudRadius:0}, {ht.BaseCloudDuration:0.#} с): невидимость Хассана вместо маскировки, невидимые кинжалы Q, ловушки F скрыты от истинного зрения, врагам −{ht.SlowPct:0}% бега и −{ht.VisionReduction:0} обзора", CodexTagKind.Synergy));
                    break;
                case HassanR hr:
                    node.Tags.Add(new CodexTag($"Разматывание руки с доводкой ({hr.CastTime:0.#} с) → снаряд сквозь стены ({hr.BaseRange:0}, LVL {hr.BaseCombatLevel}, без урона при касании)", CodexTagKind.Combo));
                    if (hr.Recast != null)
                    {
                        var recNode = CreateNode(hr.Recast, unit, -1, "R → R", $"ПОВТОРНОЕ ПРИМЕНЕНИЕ · через {hr.ArmDelay:0.#} с · сжатие {hr.CrushWindup:0.##} с · вся карта", CodexLinkKind.Recast);
                        recNode.Tags.Add(new CodexTag($"Чистый урон ({hr.CrushAgiMult:0.##} × ЛОВ + {hr.CrushMaxHpPct:0.#}% макс. здоровья + {hr.PoisonDetonatePct:0}% яда) + «Разрыв сердца» ({hr.CurseDuration:0.#} с: −{hr.CurseSlowPct:0}% скорости, −{Mathf.Abs(hr.CurseOutgoingDmgPct):0}% урона, +{hr.CurseIncomingAmpPct:0}% входящего, −{hr.CurseHealReductionPct:0}% исцеления)", CodexTagKind.Combo));
                        node.Children.Add(recNode);
                    }
                    break;
                case HassanCombo hg:
                    node.RequiresRelic = true;
                    node.IsOncePerRound = true;
                    node.Tags.Add(new CodexTag("Требует реликвию · 1× за раунд", CodexTagKind.Relic));
                    node.Tags.Add(new CodexTag($"Истинная невидимость ({hg.StalkDuration:0.#} с, +{hg.StalkMoveSpeedBonus:0} скорости, беззвучно) → контроль врага ({hg.PossessDuration:0.#} с, без G, только Свиные кирпичи, бой на стороне команды Хассана; в 1 на 1 захват зоны отключён и овертайм продлевается) → удар в сердце из-за спины ({hg.PierceAgiMult:0.##} × ЛОВ чистым, {hg.SoloPierceAgiMult:0.##} × ЛОВ в 1 на 1 + {hg.PoisonDetonatePct:0}% яда)", CodexTagKind.Combo));
                    break;
                case TohnoShikiQ tq:
                    node.Tags.Add(new CodexTag($"С глазами: LVL {tq.CombatLevel + 1}", CodexTagKind.Synergy));
                    if (NanayaQ.Of(unit) is NanayaQ nq)
                    {
                        var nqNode = CreateNode(nq, unit, -1, "Q · Наная", "СТОЙКА НАНАИ · самонаводящийся рывок", CodexLinkKind.StanceForm);
                        nqNode.Tags.Add(new CodexTag("Чистый Наная: открывает E2 на E и сбрасывает Q за убийство", CodexTagKind.Synergy));
                        node.Children.Add(nqNode);
                        if (nq.FollowUpE2 != null)
                        {
                            var e2Node = CreateNode(nq.FollowUpE2, unit, -1, "Q → E", "ЧИСТЫЙ НАНАЯ · продолжение после Q", CodexLinkKind.Recast);
                            e2Node.Tags.Add(new CodexTag($"Окно {nq.PostQWindowDuration:0.#} с · 3 оглушающих выпада", CodexTagKind.Combo));
                            node.Children.Add(e2Node);
                        }
                    }
                    break;
                case TohnoShikiW:
                    node.Tags.Add(new CodexTag("Оглушение на каждом ударе · фронтальный блок LVL 1", CodexTagKind.Neutral));
                    if (NanayaW.Of(unit) is NanayaW nw)
                    {
                        var nwNode = CreateNode(nw, unit, -1, "W · Наная", "СТОЙКА НАНАИ · отскок, бросок ножа и сквозной проход", CodexLinkKind.StanceForm);
                        nwNode.Tags.Add(new CodexTag("Чистый Наная: проход LVL 2, отскок и проход сквозь здания · попадание ножом открывает Q2 на Q", CodexTagKind.Synergy));
                        node.Children.Add(nwNode);
                        if (nw.FollowUpQ2 != null)
                        {
                            var q2Node = CreateNode(nw.FollowUpQ2, unit, -1, "W → Q", "ЧИСТЫЙ НАНАЯ · продолжение после попадания ножом W", CodexLinkKind.Recast);
                            q2Node.Tags.Add(new CodexTag($"Окно {nw.PostWWindowDuration:0.#} с · подброс и удар о землю", CodexTagKind.Combo));
                            node.Children.Add(q2Node);
                        }
                    }
                    break;
                case TohnoShikiE:
                    node.Tags.Add(new CodexTag("Разбег издалека · подброс и удар сверху", CodexTagKind.Neutral));
                    if (NanayaE.Of(unit) is NanayaE ne)
                    {
                        var neNode = CreateNode(ne, unit, -1, "E · Наная", "СТОЙКА НАНАИ · рывок и серия скольжения", CodexLinkKind.StanceForm);
                        node.Children.Add(neNode);
                    }
                    break;
                case TohnoShikiR:
                    node.Tags.Add(new CodexTag("Без боевого уровня LVL", CodexTagKind.Neutral));
                    node.Tags.Add(new CodexTag("Истинный Тоно: раскрывает отложенный урон", CodexTagKind.Synergy));
                    if (NanayaR.Of(unit) is NanayaR nr)
                    {
                        var nrNode = CreateNode(nr, unit, -1, "R · Наная", "СТОЙКА НАНАИ · нож и чистое добивание", CodexLinkKind.StanceForm);
                        nrNode.Tags.Add(new CodexTag("Можно метать со стены во время «Сэнсы» (F)", CodexTagKind.Synergy));
                        node.Children.Add(nrNode);
                    }
                    break;
                case TohnoShikiD td:
                    node.Tags.Add(new CodexTag($"Эволюция: перевес {td.EvolutionStackDiff} очков или {td.AutoEvolutionRound}-й раунд", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag("Ночью в Нанае: убийство сбрасывает умения, кроме G", CodexTagKind.Combo));
                    break;
                case TohnoShikiCombo:
                    node.Tags.Add(new CodexTag("Истинный Тоно: остаются на F и усиливаются (срез LVL 2, −12/с)", CodexTagKind.Upgrade));
                    if (SatsujinkiF.Of(unit) is SatsujinkiF sf)
                    {
                        var sfNode = CreateNode(sf, unit, -1, "D · Истинный Тоно", "ИСТИННЫЙ ТОНО · заменяет смену стойки D", CodexLinkKind.StanceForm);
                        sfNode.Tags.Add(new CodexTag("Изгнание в пустоту и сброс рядом с Тоно", CodexTagKind.Combo));
                        node.Children.Add(sfNode);
                    }
                    if (NanayaF.Of(unit) is NanayaF nf)
                    {
                        var nfNode = CreateNode(nf, unit, -1, "F · Наная", "ЧИСТЫЙ НАНАЯ · заменяет F", CodexLinkKind.StanceForm);
                        nfNode.Tags.Add(new CodexTag("Бессрочная невидимость на здании · до 4 рикошетов", CodexTagKind.Combo));
                        node.Children.Add(nfNode);
                        if (nf.RouteQ != null)
                            node.Children.Add(CreateNode(nf.RouteQ, unit, -1, "F → Q", "СЭНСА · добавить стену", CodexLinkKind.RouteCommand));
                        if (nf.RouteW != null)
                        {
                            var rwNode = CreateNode(nf.RouteW, unit, -1, "F → W", "СЭНСА · запуск цепи", CodexLinkKind.RouteCommand);
                            if (nf.FinalStunDuration > 0f)
                                rwNode.Tags.Add(new CodexTag($"Оглушение {nf.FinalStunDuration:0.##} с при финальном ударе", CodexTagKind.Combo));
                            node.Children.Add(rwNode);
                        }
                    }
                    break;
                case TrueTohnoT ttt:
                    node.Tags.Add(new CodexTag("Истинный Тоно · 6 сквозных разрезов и алый крест", CodexTagKind.Combo));
                    node.Tags.Add(new CodexTag($"Взрывает {(int)MathF.Round(ttt.DeferredDetonatePercent)}% отложенного урона", CodexTagKind.Synergy));
                    break;
                case TrueTohnoCombo:
                    node.IsOncePerRound = true;
                    node.Tags.Add(new CodexTag("Истинный Тоно · 1× за раунд · без LVL", CodexTagKind.OncePerRound));
                    if (PureNanayaCombo.Of(unit) is PureNanayaCombo png)
                    {
                        var pngNode = CreateNode(png, unit, -1, "G · Наная", "ЧИСТЫЙ НАНАЯ · контрстойка на G", CodexLinkKind.ComboForm);
                        pngNode.IsOncePerRound = true;
                        pngNode.Tags.Add(new CodexTag("Чистый Наная · 1× за раунд · без LVL", CodexTagKind.OncePerRound));
                        node.Children.Add(pngNode);
                    }
                    break;
            }
        }

        static void AddValencinaSeriesChildren(CodexAbilityNode parent, ValencinaSeries series, Unit unit, string key, CodexLinkKind linkKind)
        {
            if (parent == null || series == null || unit == null) return;
            for (int number = 2; number <= series.StrikeCount; number++)
            {
                for (int i = 0; i < unit.Abilities.Count; i++)
                {
                    if (!(unit.Abilities[i] is ValencinaSeriesStrike strike) || strike.Series != series || strike.Number != number)
                        continue;
                    string detail = strike.Finale ? "выстрел в упор, тройной Взрыв Тремора"
                        : strike.Pins ? "клинок удерживает цель в оглушении"
                        : strike.TremorBursts > 1 ? "сквозной разрез, двойной Взрыв Тремора"
                        : strike.TremorBursts == 1 ? "сквозной разрез, Взрыв Тремора"
                        : strike.Shoots ? "выстрел и отбрасывание"
                        : "проход и оглушение";
                    parent.Children.Add(CreateNode(strike, unit, -1, $"{key} → {key}{number}", $"{number}-Й УДАР В РИТМ · {detail}", linkKind));
                    break;
                }
            }
        }

        static void EnrichMasterUniqueNode(CodexAbilityNode node, Ability ability, Unit master, bool withUpgrade)
        {
            switch (ability)
            {
                case KiritsuguShot:
                    node.Tags.Add(new CodexTag(withUpgrade ? "Пробивает неуязвимость · оглушение · засада на Мастера" : "Улучшение: пробитие неуязвимости, 25% макс. здоровья и засада", CodexTagKind.Upgrade));
                    break;
                case RinBoundedField r:
                    node.Tags.Add(new CodexTag("Ловушка для рывков · проламывается превосходящим LVL", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag(withUpgrade
                        ? $"LVL {r.UpgradedCombatLevel} · {r.UpgradedDuration:0.#} с · истинное зрение · щит от снарядов LVL {r.UpgradedProjectileBlockLevel}"
                        : $"Улучшение: LVL {r.UpgradedCombatLevel}, {r.UpgradedDuration:0.#} с, истинное зрение и щит от снарядов",
                        CodexTagKind.Upgrade));
                    break;
                case IlyasvielBlessing:
                    node.Tags.Add(new CodexTag("Работает в оглушении героя · не действует на предметы", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag(withUpgrade ? "25 с · +1 LVL (до LVL 2), +35% урона, +50% ресурсов · сильное развеивание" : "Улучшение: 25 с, +1 LVL (до LVL 2), +35% урона, +50% ресурсов и сильное развеивание", CodexTagKind.Upgrade));
                    break;
                case LenDream dream:
                {
                    node.Tags.Add(new CodexTag("Призывает невидимую кошку", CodexTagKind.Neutral));
                    node.Tags.Add(new CodexTag($"Истинное зрение кошки ({Simulation.MasterVisionRange:0})", CodexTagKind.Synergy));
                    var catDash = LenCatDash.Of(master);
                    if (catDash != null)
                    {
                        var catNode = CreateNode(catDash, master, -1, HudFormat.AttackMoveHint(), "ПРИКАЗ КОШКЕ · атака кошки", CodexLinkKind.MasterAction);
                        catNode.CombatLevel = withUpgrade ? dream.SecondDashCombatLevel : dream.CombatLevel;
                        catNode.DamageKind = DamageKind.Magical;
                        catNode.RangeHint = withUpgrade ? dream.DashDistance + dream.CarryDistance : dream.DashDistance;
                        catNode.Tags.Add(new CodexTag(withUpgrade ? "2-й рывок LVL 2 и 3 клона-ловушки" : "Улучшение: второй рывок и 3 клона-ловушки", CodexTagKind.Upgrade));
                        node.Children.Add(catNode);
                    }
                    if (dream.Swap != null)
                    {
                        var swapNode = CreateNode(dream.Swap, master, -1, "F → F", "РЕКАСТ F · Улучшение Мастера", CodexLinkKind.MasterUpgrade);
                        swapNode.RequiresMasterUpgrade = true;
                        swapNode.Tags.Add(new CodexTag("Требует Улучшение Мастера", CodexTagKind.Upgrade));
                        swapNode.Tags.Add(new CodexTag("Приманка и перенос героя", CodexTagKind.Synergy));
                        node.Children.Add(swapNode);
                    }
                    break;
                }
                case DarkSakuraShadowGiant g:
                    node.Tags.Add(new CodexTag("Открывается на 2-й стадии Чёрного Грааля", CodexTagKind.Upgrade));
                    node.Tags.Add(new CodexTag($"Задержка удара {g.SlamDelay:0.##} с · радиус {g.AoeRadius:0} · подбрасывание {g.KnockupDuration:0.##} с", CodexTagKind.Synergy));
                    break;
                case DarkSakuraCorruption dc:
                    node.Tags.Add(new CodexTag("Открывается на 3-й стадии Чёрного Грааля", CodexTagKind.Upgrade));
                    node.Tags.Add(new CodexTag($"Труп врага ({dc.Cooldown:0} с, 4-я ст. — {dc.Stage4Cooldown:0} с) или союзника ({dc.AllyRaiseCooldown:0} с, 4-я ст. — {dc.Stage4AllyRaiseCooldown:0} с) · засчитывается как поглощение", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"Распад {dc.UpgradedHpDecayPctPerSec:0.#}%/с · LVL 1 · без G · копией врага могут управлять и павшие союзники", CodexTagKind.Upgrade));
                    break;
                case DarkSakuraDevourCorpse dev:
                    node.Tags.Add(new CodexTag($"Труп союзника или врага · лечение {dev.HealPercent:0}% здоровья за {dev.HealDuration:0.#} с", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"+{dev.ManaRestore} мана Мастера · +макс. здоровье тела в стадии", CodexTagKind.Upgrade));
                    break;
                case ShiroSwordBarrage sb:
                    if (!ShiroEvolution.RoutesEnabled)
                    {
                        node.Tags.Add(new CodexTag("Этап 1: труба LVL 1 → Этап 4+: мечи LVL 1", CodexTagKind.Synergy));
                        node.Tags.Add(new CodexTag($"Этап 5 + Улучшение: орбита мечей ({sb.OrbitDuration:0} с)", CodexTagKind.Upgrade));
                        node.Tags.Add(new CodexTag("Этап 7: 4 самонаводящихся меча · замедление −30%/меч", CodexTagKind.Upgrade));
                        break;
                    }
                    node.Tags.Add(new CodexTag("Этап 1: труба LVL 1 → Этап 4+: выбор рута", CodexTagKind.Synergy));
                    node.Tags.Add(new CodexTag($"Рут UBW: мечи + орбита ({sb.OrbitDuration:0} с) + самонаведение", CodexTagKind.Upgrade));
                    if (sb.Caliburn != null)
                    {
                        var calNode = CreateNode(sb.Caliburn, master, -1, "F · Fate (1)", "РУТ FATE · Этап 4+", CodexLinkKind.MasterUpgrade);
                        calNode.Tags.Add(new CodexTag("Авалон: +сниж. урона, +МР, реген · −исх. урон, +КД", CodexTagKind.Synergy));
                        node.Children.Add(calNode);
                    }
                    if (sb.Avalon != null)
                    {
                        var avNode = CreateNode(sb.Avalon, master, -1, "F · Fate (2)", "РУТ FATE · ПКМ по F", CodexLinkKind.MasterUpgrade);
                        avNode.Tags.Add(new CodexTag("Сильное развеивание ослаблений · щит LVL 3→4 · контр-волна", CodexTagKind.Upgrade));
                        node.Children.Add(avNode);
                    }
                    if (sb.NineLives != null)
                    {
                        var nlNode = CreateNode(sb.NineLives, master, -1, "F · HF (1)", "РУТ HEAVEN'S FEEL · Этап 4+", CodexLinkKind.MasterUpgrade);
                        nlNode.Tags.Add(new CodexTag("Рука Арчера: +статы, +урон, +скорость · −МР, +вход. урон, −лечение", CodexTagKind.Synergy));
                        node.Children.Add(nlNode);
                    }
                    if (sb.Azoth != null)
                    {
                        var azNode = CreateNode(sb.Azoth, master, -1, "F · HF (2)", "РУТ HEAVEN'S FEEL · ПКМ по F", CodexLinkKind.MasterUpgrade);
                        azNode.Tags.Add(new CodexTag("Сильное развеивание · возврат КД на 5+Апгрейде", CodexTagKind.Upgrade));
                        node.Children.Add(azNode);
                    }
                    break;
            }
        }

        static void EnrichMasterSealNode(CodexAbilityNode node, Ability ability, Unit master, bool withUpgrade, bool withEmpowered)
        {
            if (withEmpowered && ability is MasterAbilityBase mb && mb.IsCommonSeal)
                node.Tags.Add(new CodexTag("Усиленная печать (−1 к стоимости)", CodexTagKind.Synergy));

            switch (ability)
            {
                case SealShortTeleport:
                    node.Tags.Add(new CodexTag("Работает при оглушении, если перенос разрешён", CodexTagKind.Synergy));
                    break;
                case SealRecoveryBurst:
                    node.Tags.Add(new CodexTag("Работает в оглушении героя", CodexTagKind.Synergy));
                    break;
                case SealProtection:
                    node.Tags.Add(new CodexTag("Работает в оглушении героя", CodexTagKind.Synergy));
                    break;
                case ManaRestoreAbility:
                    node.Tags.Add(new CodexTag("Не ускоряется режимом WTF", CodexTagKind.Passive));
                    break;
            }
        }

        public static List<CodexItemGroup> GetBaseShopGroups()
        {
            var groups = new List<CodexItemGroup>
            {
                new CodexItemGroup
                {
                    Title = "Атака и контроль",
                    Subtitle = "Общая перезарядка 15 с · 6 зарядов · вне базы ×1.5 (в инвентарь)",
                    Items =
                    {
                        CreateItemEntry(ItemId.PigBrick, sharedCd: "Общий КД: 15 с (Кирпичи)"),
                        CreateItemEntry(ItemId.PigBrickPoint, sharedCd: "Общий КД: 15 с (Кирпичи)"),
                    },
                },
                new CodexItemGroup
                {
                    Title = "Защита и мобильность",
                    Subtitle = "Безопасность в дуэлях и уход из фокуса",
                    Items =
                    {
                        CreateItemEntry(ItemId.GuardCharm),
                        CreateItemEntry(ItemId.VanishStep),
                        CreateItemEntry(ItemId.Kaleidoscope),
                        CreateItemEntry(ItemId.DoomShroom, extraTag: new CodexTag("Расходуемый · взрыв при смерти", CodexTagKind.Neutral)),
                    },
                },
                new CodexItemGroup
                {
                    Title = "Талисманы реакции",
                    Subtitle = "Общая перезарядка 20 с · срабатывают при получении > 75 урона",
                    Items =
                    {
                        CreateItemEntry(ItemId.TohsakaTokiomi, sharedCd: "Общий КД: 20 с (Реакция)", extraTag: new CodexTag("Усиливается Стражем реакции", CodexTagKind.Synergy)),
                        CreateItemEntry(ItemId.Bat, sharedCd: "Общий КД: 20 с (Реакция)", extraTag: new CodexTag("Усиливается Стражем реакции", CodexTagKind.Synergy)),
                        CreateItemEntry(ItemId.Kawarimi, sharedCd: "Общий КД: 20 с (Реакция)", extraTag: new CodexTag("Усиливается Стражем реакции", CodexTagKind.Synergy)),
                    },
                },
                new CodexItemGroup
                {
                    Title = "Расходники и обзор",
                    Subtitle = "Складываются в одну ячейку · вне базы ×1.5 (только в инвентарь)",
                    Items =
                    {
                        CreateItemEntry(ItemId.TeterivBeer),
                        CreateItemEntry(ItemId.WardObserver, extraTag: new CodexTag($"Пул лавки: {ItemCatalog.ObserverWardMaxStock} (+1/мин)", CodexTagKind.Neutral)),
                        CreateItemEntry(ItemId.WardSentry, extraTag: new CodexTag($"Пул лавки: {ItemCatalog.SentryWardMaxStock} (+1 / {ItemCatalog.SentryWardRestockInterval:0} с)", CodexTagKind.Neutral)),
                        CreateItemEntry(ItemId.DustOfAppearance),
                    },
                },
            };
            return groups;
        }

        public static List<CodexItemGroup> GetBlackMarketGroups()
        {
            var groups = new List<CodexItemGroup>(3);
            var tiers = BlackMarketState.TierDefinitions;

            var exclusives = new CodexItemGroup
            {
                Title = "Эксклюзивы Чёрного рынка",
                Subtitle = $"Уникальные лоты аукциона Кирицугу (100% цены старта). Если тир не выпал в раунде, шанс растёт в следующем (+{BlackMarketState.RedMissBonusPerRound}% красный, +{BlackMarketState.PurpleMissBonusPerRound}% фиолетовый) до выпадения.",
                Tier = BlackMarketTier.Red,
            };

            for (int t = 0; t < tiers.Count; t++)
            {
                var spec = tiers[t];
                if (spec.Tier == BlackMarketTier.Red || spec.Tier == BlackMarketTier.Purple)
                {
                    int pityStep = spec.Tier == BlackMarketTier.Red
                        ? BlackMarketState.RedMissBonusPerRound
                        : BlackMarketState.PurpleMissBonusPerRound;
                    for (int i = 0; i < spec.Items.Count; i++)
                    {
                        var entry = CreateItemEntry(spec.Items[i], tier: spec.Tier, chance: spec.ChancePercent, priceScale: spec.PriceScale);
                        entry.Tags.Add(new CodexTag(spec.Tier == BlackMarketTier.Red
                            ? $"Мифический · {spec.ChancePercent}% (+{pityStep}%)"
                            : $"Эпический · {spec.ChancePercent}% (+{pityStep}%)", CodexTagKind.Combo));
                        exclusives.Items.Add(entry);
                    }
                }
                else
                {
                    int discountPct = Mathf.RoundToInt((1f - spec.PriceScale) * 100f);
                    var grp = new CodexItemGroup
                    {
                        Title = spec.Tier == BlackMarketTier.Blue
                            ? $"Редкий тир · стартовая скидка −{discountPct}%"
                            : $"Обычный тир · стартовая скидка −{discountPct}%",
                        Subtitle = $"Шанс появления лота в аукционе: {spec.ChancePercent}%",
                        Tier = spec.Tier,
                    };
                    for (int i = 0; i < spec.Items.Count; i++)
                    {
                        var entry = CreateItemEntry(spec.Items[i], tier: spec.Tier, chance: spec.ChancePercent, priceScale: spec.PriceScale);
                        entry.Tags.Add(new CodexTag($"Скидка старта −{discountPct}%", CodexTagKind.Synergy));
                        grp.Items.Add(entry);
                    }
                    groups.Add(grp);
                }
            }

            if (!exclusives.Items.Exists(e => e.Id == ItemId.Contract))
            {
                var contractEntry = CreateItemEntry(ItemId.Contract, tier: BlackMarketTier.Purple, chance: 25, priceScale: 1f);
                contractEntry.Tags.Add(new CodexTag("Эпический · 25%", CodexTagKind.Combo));
                exclusives.Items.Add(contractEntry);
            }

            groups.Insert(0, exclusives);
            return groups;
        }

        public static List<CodexItemEntry> GetRelicItems()
        {
            var list = new List<CodexItemEntry>(Loadouts.PlayableHeroes.Count);
            for (int i = 0; i < Loadouts.PlayableHeroes.Count; i++)
            {
                string loadout = Loadouts.PlayableHeroes[i];
                var id = ItemCatalog.RelicForHero(loadout);
                if (id == ItemId.None) continue;
                var heroVis = HeroVisual.For(loadout);
                var entry = CreateItemEntry(id);
                entry.Tags.Add(new CodexTag($"Слуга: {heroVis.ShortName}", CodexTagKind.Relic));
                list.Add(entry);
            }
            return list;
        }

        public static List<CodexItemEntry> GetSpecialItems()
        {
            var zelretch = CreateItemEntry(ItemId.ZelretchSword);
            zelretch.Description = DescriptionBlocks.Create()
                .Summary("Мгновенно сбрасывает перезарядку всех способностей и предметов героя, кроме комбо G и самого меча.")
                .Stat("Перезарядка", DescriptionBlocks.Val(DescriptionBlocks.Sec(ItemCatalog.ZelretchCooldown, "0")))
                .Talent("yellow", "УЛУЧШЕННАЯ РИН",
                    $"Сбрасывает также комбо G и умения «раз за раунд»; своя перезарядка равна сумме сброшенных перезарядок {DescriptionBlocks.Muted($"(минимум {DescriptionBlocks.Sec(ItemCatalog.ZelretchEmptyCooldown, "0")})")}.")
                .ToString();
            zelretch.Tags.Add(new CodexTag($"Мастер: {HeroVisual.For(Loadouts.Rin).ShortName}", CodexTagKind.Upgrade));

            var nanatsuyoru = CreateItemEntry(ItemId.Nanatsuyoru);
            nanatsuyoru.Tags.Add(new CodexTag("Поместье Тоно", CodexTagKind.Upgrade));
            nanatsuyoru.Tags.Add(new CodexTag("Не передаётся", CodexTagKind.Neutral));

            return new List<CodexItemEntry> { zelretch, nanatsuyoru };
        }

        public static List<CodexItemEntry> GetMegaItems()
        {
            var recipes = ItemCatalog.SynthesisRecipes;
            var list = new List<CodexItemEntry>(recipes.Length);
            string shiroName = HeroVisual.For(Loadouts.Shiro).ShortName;
            for (int i = 0; i < recipes.Length; i++)
            {
                var r = recipes[i];
                var entry = CreateItemEntry(r.Result);
                entry.Tags.Add(new CodexTag($"Мастер: {shiroName}", CodexTagKind.Upgrade));
                entry.Tags.Add(new CodexTag($"{ItemVisual.TitleOf(r.First)} + {ItemVisual.TitleOf(r.Second)}", CodexTagKind.Synergy));
                list.Add(entry);
            }
            return list;
        }

        public static List<CodexGrailBoonEntry> GetGrailBoons()
        {
            var list = new List<CodexGrailBoonEntry>(RoundState.GrailBoonCount);
            for (int boon = 1; boon <= RoundState.GrailBoonCount; boon++)
            {
                list.Add(new CodexGrailBoonEntry
                {
                    BoonId = boon,
                    Title = ItemVisual.GrailBoonTitle(boon),
                    Icon = ItemVisual.GrailBoonIcon(boon),
                    Description = ItemVisual.GrailBoonDescription(boon),
                });
            }
            return list;
        }

        static CodexItemEntry CreateItemEntry(ItemId id, string sharedCd = null, BlackMarketTier? tier = null, int chance = 0, float priceScale = 1f, CodexTag? extraTag = null)
        {
            int cost = ItemCatalog.Cost(id);
            int startPrice = tier.HasValue ? (int)MathF.Floor(cost * priceScale) : 0;
            var entry = new CodexItemEntry
            {
                Id = id,
                Title = ItemVisual.TitleOf(id),
                Icon = ItemVisual.IconOf(id),
                Cost = cost,
                AuctionStartPrice = startPrice,
                CombatLevel = ItemCatalog.CombatLevelOf(id),
                InitialCharges = ItemCatalog.InitialCharges(id),
                Cooldown = ItemCatalog.BaseCooldown(id),
                CastRange = ItemCatalog.CastRange(id),
                IsActive = ItemCatalog.IsActive(id),
                IsRelic = ItemCatalog.IsRelic(id),
                IsStackable = ItemCatalog.IsStackable(id),
                SharedCooldownLabel = sharedCd,
                Tier = tier,
                TierChancePercent = chance,
                Description = ItemVisual.DescribeItem(id, null, null) ?? "",
            };

            if (!string.IsNullOrEmpty(sharedCd))
                entry.Tags.Add(new CodexTag(sharedCd, CodexTagKind.SharedCooldown));
            if (entry.IsStackable)
                entry.Tags.Add(new CodexTag("Складывается в стопку", CodexTagKind.Neutral));
            if (ItemCatalog.IsBuyableAnywhere(id))
                entry.Tags.Add(new CodexTag("Вне базы: ×1.5 (в инвентарь)", CodexTagKind.Synergy));
            if (ItemCatalog.UsableInBuyPhase(id))
                entry.Tags.Add(new CodexTag("Применяется в фазе закупки", CodexTagKind.Synergy));
            if (ItemCatalog.IsProjectionForbidden(id))
                entry.Tags.Add(new CodexTag("Нельзя спроецировать (Широ)", CodexTagKind.OncePerRound));
            if (!entry.IsActive && !entry.IsRelic)
                entry.Tags.Add(new CodexTag("Пассивный эффект", CodexTagKind.Passive));
            if (extraTag.HasValue)
                entry.Tags.Add(extraTag.Value);
            return entry;
        }
    }
}
