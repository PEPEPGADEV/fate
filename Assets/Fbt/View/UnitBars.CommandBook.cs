using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public sealed partial class UnitBars
    {
        const float BookRulePopDuration = 0.18f;
        const float BookRulePopPeakScale = 1.34f;
        static readonly string[] BookRuleRoman = { "I", "II", "III" };

        struct CommandBookSource
        {
            public Unit Owner;
            public Ability Ability;
            public ICommandBookAbility Book;
            public CommandBookViewState State;
        }

        sealed partial class Bar
        {
            public VisualElement BookRuleRoot;
            public Label BookRuleLabel;
            public VisualElement BookIconsRoot;
            public VisualElement BookCondIcon;
            public VisualElement BookEffIcon;
            public VisualElement BookIconsRoot2;
            public VisualElement BookCondIcon2;
            public VisualElement BookEffIcon2;
            public VisualElement BookCdRoot;
            public VisualElement BookCdIcon;
            public Label BookCdLabel;
            public int BookRuleUnitId = -1;
            public int ShownBookRuleMode; // 0 = hidden, 1 = prepared
            public string ShownBookRuleText;
            public float BookRulePopElapsed = 1f;
            public float ShownBookRuleScale = -1f;
            public byte ShownBookCondId;
            public byte ShownBookEffId;
            public byte ShownBookCondId2;
            public byte ShownBookEffId2;
            public bool ShownBookIsAlly;
            public float BookIconsPopElapsed = 1f;
            public float ShownBookIconsScale = -1f;
            public float LastBookIcons2Scale = -1f;
            public bool ShownBookCdVisible;
            public Texture2D ShownBookCdIcon;
            public int ShownBookCdTimeKey = int.MinValue;
            public bool HasBookBadge => ShownBookRuleMode != 0
                || (ShownBookCondId != 0 && ShownBookEffId != 0)
                || (ShownBookCondId2 != 0 && ShownBookEffId2 != 0)
                || ShownBookCdVisible;
        }

        readonly List<CommandBookSource> commandBookSources = new List<CommandBookSource>(4);
        bool commandBookSourcesPrepared;

        static void InitCommandBookBadge(Bar bar)
        {
            var root = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            root.AddToClassList("world-book-rule");
            root.style.display = DisplayStyle.None;

            var label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList("world-book-rule-label");
            var serif = HudAssets.LoadSerifFont();
            if (serif != null)
                label.style.unityFontDefinition = FontDefinition.FromSDFFont(serif);

            root.Add(label);
            bar.SideMarks.Add(root);
            bar.BookRuleRoot = root;
            bar.BookRuleLabel = label;

            var iconsRoot = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            iconsRoot.AddToClassList("world-book-icons");
            iconsRoot.style.display = DisplayStyle.None;

            var condIcon = new VisualElement { pickingMode = PickingMode.Ignore };
            condIcon.AddToClassList("world-book-icon");
            condIcon.AddToClassList("world-book-icon-cond");

            var effIcon = new VisualElement { pickingMode = PickingMode.Ignore };
            effIcon.AddToClassList("world-book-icon");
            effIcon.AddToClassList("world-book-icon-eff");

            iconsRoot.Add(condIcon);
            iconsRoot.Add(effIcon);
            bar.SideMarks.Add(iconsRoot);
            bar.BookIconsRoot = iconsRoot;
            bar.BookCondIcon = condIcon;
            bar.BookEffIcon = effIcon;

            var iconsRoot2 = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            iconsRoot2.AddToClassList("world-book-icons");
            iconsRoot2.AddToClassList("beside-prepared");
            iconsRoot2.style.display = DisplayStyle.None;

            var condIcon2 = new VisualElement { pickingMode = PickingMode.Ignore };
            condIcon2.AddToClassList("world-book-icon");
            condIcon2.AddToClassList("world-book-icon-cond");

            var effIcon2 = new VisualElement { pickingMode = PickingMode.Ignore };
            effIcon2.AddToClassList("world-book-icon");
            effIcon2.AddToClassList("world-book-icon-eff");

            iconsRoot2.Add(condIcon2);
            iconsRoot2.Add(effIcon2);
            bar.SideMarks.Add(iconsRoot2);
            bar.BookIconsRoot2 = iconsRoot2;
            bar.BookCondIcon2 = condIcon2;
            bar.BookEffIcon2 = effIcon2;

            var cdRoot = new VisualElement { pickingMode = PickingMode.Ignore };
            cdRoot.AddToClassList("world-book-cd");
            cdRoot.style.display = DisplayStyle.None;

            var cdIcon = new VisualElement { pickingMode = PickingMode.Ignore };
            cdIcon.AddToClassList("world-book-cd-icon");

            var cdLabel = new Label { pickingMode = PickingMode.Ignore };
            cdLabel.AddToClassList("world-book-cd-label");
            if (serif != null)
                cdLabel.style.unityFontDefinition = FontDefinition.FromSDFFont(serif);

            cdRoot.Add(cdIcon);
            cdRoot.Add(cdLabel);
            bar.SideMarks.Add(cdRoot);
            bar.BookCdRoot = cdRoot;
            bar.BookCdIcon = cdIcon;
            bar.BookCdLabel = cdLabel;
        }

        void ClearCommandBookSources()
        {
            commandBookSources.Clear();
        }

        void CollectCommandBookSources(Simulation world, Simulation remote, Unit own)
        {
            commandBookSources.Clear();
            if (world == null) return;

            var units = world.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var predicted = units[i];
                if (predicted == null || predicted.Kind != UnitKind.Hero || predicted.Abilities.Count == 0) continue;
                var source = ResolveDrawnUnit(world, remote, own, predicted, out var sim);
                if (source == null) continue;

                var abilities = source.Abilities;
                for (int a = 0; a < abilities.Count; a++)
                {
                    if (abilities[a] is ICommandBookAbility book
                        && book.TryGetCommandBookState(sim, source, out var cbState))
                    {
                        commandBookSources.Add(new CommandBookSource
                        {
                            Owner = source,
                            Ability = abilities[a],
                            Book = book,
                            State = cbState,
                        });
                    }
                }
            }
        }

        static void HideCommandBookBadge(Bar bar)
        {
            if (bar.BookRuleRoot != null)
            {
                bar.BookRuleUnitId = -1;
                bar.ShownBookRuleMode = 0;
                bar.ShownBookRuleText = null;
                bar.BookRulePopElapsed = BookRulePopDuration;
                bar.ShownBookRuleScale = -1f;
                SetDisplay(bar.BookRuleRoot, DisplayStyle.None);
            }
            if (bar.BookIconsRoot != null)
            {
                bar.ShownBookCondId = 0;
                bar.ShownBookEffId = 0;
                bar.ShownBookCondId2 = 0;
                bar.ShownBookEffId2 = 0;
                bar.ShownBookIsAlly = false;
                bar.BookIconsPopElapsed = BookRulePopDuration;
                bar.ShownBookIconsScale = -1f;
                bar.LastBookIcons2Scale = -1f;
                SetDisplay(bar.BookIconsRoot, DisplayStyle.None);
            }
            if (bar.BookIconsRoot2 != null)
                SetDisplay(bar.BookIconsRoot2, DisplayStyle.None);
            if (bar.BookCdRoot != null)
            {
                bar.ShownBookCdVisible = false;
                bar.ShownBookCdTimeKey = int.MinValue;
                SetDisplay(bar.BookCdRoot, DisplayStyle.None);
            }
        }

        void UpdateCommandBookBadge(Bar bar, Simulation world, Simulation remote, Unit own, Unit controlled, Unit unit, float dt)
        {
            if (bar.BookRuleRoot == null || bar.BookIconsRoot == null) return;
            if (!commandBookSourcesPrepared)
                CollectCommandBookSources(world, remote, own);

            int preparedMode = 0;
            string preparedText = null;
            byte inscribedCondId = 0;
            byte inscribedEffId = 0;
            byte inscribedCondId2 = 0;
            byte inscribedEffId2 = 0;
            bool inscribedIsAlly = false;
            float targetCd = 0f;
            Texture2D targetCdIcon = null;

            if (unit != null && unit.Kind == UnitKind.Hero && commandBookSources.Count > 0)
            {
                bool isSpectator = own == null;
                int viewerTeam = own != null ? own.Team : -1;
                int controlledTeam = controlled != null ? controlled.Team : viewerTeam;

                bool CanSeePrepared(int casterTeam) =>
                    isSpectator || casterTeam == viewerTeam || casterTeam == controlledTeam;

                // 1. Prepared active rule slot beside the CommandBook owner's own healthbar (visible to own team/spectator).
                for (int i = 0; i < commandBookSources.Count; i++)
                {
                    var src = commandBookSources[i];
                    if (src.Owner.Id != unit.Id) continue;
                    if (CanSeePrepared(src.Owner.Team) && src.State.HasPrepared
                        && src.State.ActiveSlot >= 0 && src.State.ActiveSlot < BookRuleRoman.Length)
                    {
                        preparedMode = 1;
                        preparedText = BookRuleRoman[src.State.ActiveSlot];
                        break;
                    }
                }

                // 2. Inscribed condition + effect icon pair(s) beside the target hero's healthbar (1 normally, up to 2 when Awakened).
                //    Enemy curse rules show on enemy heroes; ally blessing rules show on allied heroes (visible to allies/owner/spectators).
                for (int i = 0; i < commandBookSources.Count; i++)
                {
                    var src = commandBookSources[i];
                    bool targetsAllies = src.Book.TargetsAllies(src.Owner);
                    if (targetsAllies)
                    {
                        if (src.Owner.Team != unit.Team || !CanSeePrepared(src.Owner.Team))
                            continue;
                    }
                    else
                    {
                        if (src.Owner.Team == unit.Team)
                            continue;
                    }
                    int ruleCount = src.Book.GetInscribedRules(src.Owner, unit, out byte c1, out byte e1, out byte c2, out byte e2);
                    if (ruleCount > 0 && c1 != 0 && e1 != 0)
                    {
                        inscribedCondId = c1;
                        inscribedEffId = e1;
                        inscribedIsAlly = targetsAllies;
                        if (ruleCount > 1 && c2 != 0 && e2 != 0)
                        {
                            inscribedCondId2 = c2;
                            inscribedEffId2 = e2;
                        }
                        break;
                    }
                }

                // 3. Per-target CommandBook cooldown badge (visible to owner's team / spectators).
                if (world == null || !world.Wtf)
                {
                    for (int i = 0; i < commandBookSources.Count; i++)
                    {
                        var src = commandBookSources[i];
                        if (!CanSeePrepared(src.Owner.Team)) continue;
                        bool targetsAllies = src.Book.TargetsAllies(src.Owner);
                        if (targetsAllies ? (src.Owner.Team != unit.Team) : (src.Owner.Team == unit.Team))
                            continue;
                        float rem = src.Book.TargetCooldownRemaining(unit.Id);
                        if (rem > 0.05f && rem > targetCd)
                        {
                            targetCd = rem;
                            targetCdIcon = AbilityVisual.For(src.Ability, src.Owner)?.IconTexture;
                        }
                    }
                }
            }

            bool sameUnit = unit != null && bar.BookRuleUnitId == unit.Id;
            if (unit != null) bar.BookRuleUnitId = unit.Id;

            UpdatePreparedRuleBadge(bar, preparedMode, preparedText, sameUnit, dt);
            UpdateInscribedIconsBadge(bar, inscribedCondId, inscribedEffId, inscribedCondId2, inscribedEffId2, inscribedIsAlly, preparedMode != 0, sameUnit, dt);
            UpdateTargetCooldownBadge(bar, targetCd, targetCdIcon, besideOther: preparedMode != 0 || (inscribedCondId != 0 && inscribedEffId != 0));
        }

        static void UpdateTargetCooldownBadge(Bar bar, float remaining, Texture2D icon, bool besideOther)
        {
            if (bar.BookCdRoot == null) return;
            if (remaining <= 0.05f)
            {
                if (bar.ShownBookCdVisible)
                {
                    bar.ShownBookCdVisible = false;
                    bar.ShownBookCdTimeKey = int.MinValue;
                    SetDisplay(bar.BookCdRoot, DisplayStyle.None);
                }
                return;
            }

            HudChrome.SetClass(bar.BookCdRoot, "beside-prepared", besideOther);
            if (icon != bar.ShownBookCdIcon)
            {
                bar.ShownBookCdIcon = icon;
                bar.BookCdIcon.style.backgroundImage = icon != null
                    ? new StyleBackground(icon)
                    : new StyleBackground(StyleKeyword.None);
            }
            int timeKey = remaining >= 1f
                ? 1000 + Mathf.CeilToInt(remaining)
                : Mathf.Clamp(Mathf.CeilToInt(remaining * 10f - 1e-4f), 0, 10);
            if (timeKey != bar.ShownBookCdTimeKey)
            {
                bar.ShownBookCdTimeKey = timeKey;
                bar.BookCdLabel.text = timeKey >= 1000
                    ? HudFormat.Int(timeKey - 1000)
                    : HudFormat.Tenth(timeKey * 0.1f);
            }
            bar.ShownBookCdVisible = true;
            SetDisplay(bar.BookCdRoot, DisplayStyle.Flex);
        }

        static void UpdatePreparedRuleBadge(Bar bar, int mode, string text, bool sameUnit, float dt)
        {
            if (mode == 0)
            {
                if (bar.ShownBookRuleMode != 0)
                {
                    bar.ShownBookRuleMode = 0;
                    bar.ShownBookRuleText = null;
                    bar.BookRulePopElapsed = BookRulePopDuration;
                    bar.ShownBookRuleScale = -1f;
                }
                SetDisplay(bar.BookRuleRoot, DisplayStyle.None);
                return;
            }

            bool changed = bar.ShownBookRuleMode != mode || bar.ShownBookRuleText != text;
            if (changed)
            {
                if (bar.ShownBookRuleMode != mode)
                {
                    bar.ShownBookRuleMode = mode;
                    HudChrome.SetClass(bar.BookRuleRoot, "book-prepared", mode == 1);
                }
                bar.ShownBookRuleText = text;
                bar.BookRuleLabel.text = text;
                bar.BookRulePopElapsed = sameUnit ? 0f : BookRulePopDuration;
                bar.ShownBookRuleScale = -1f;
            }
            else if (dt > 0f && bar.BookRulePopElapsed < BookRulePopDuration)
            {
                bar.BookRulePopElapsed = Mathf.Min(BookRulePopDuration, bar.BookRulePopElapsed + dt);
            }

            ApplyBookPopScale(bar.BookRuleRoot, bar.BookRulePopElapsed, ref bar.ShownBookRuleScale);
            SetDisplay(bar.BookRuleRoot, DisplayStyle.Flex);
        }

        static void UpdateInscribedIconsBadge(Bar bar, byte condId, byte effId, byte condId2, byte effId2, bool isAlly, bool besidePrepared, bool sameUnit, float dt)
        {
            if (condId == 0 || effId == 0)
            {
                if (bar.ShownBookCondId != 0 || bar.ShownBookEffId != 0 || bar.ShownBookCondId2 != 0 || bar.ShownBookEffId2 != 0 || bar.ShownBookIsAlly)
                {
                    bar.ShownBookCondId = 0;
                    bar.ShownBookEffId = 0;
                    bar.ShownBookCondId2 = 0;
                    bar.ShownBookEffId2 = 0;
                    bar.ShownBookIsAlly = false;
                    bar.BookIconsPopElapsed = BookRulePopDuration;
                    bar.ShownBookIconsScale = -1f;
                    bar.LastBookIcons2Scale = -1f;
                }
                SetDisplay(bar.BookIconsRoot, DisplayStyle.None);
                if (bar.BookIconsRoot2 != null) SetDisplay(bar.BookIconsRoot2, DisplayStyle.None);
                return;
            }

            HudChrome.SetClass(bar.BookIconsRoot, "beside-prepared", besidePrepared);

            bool hasSecond = condId2 != 0 && effId2 != 0;
            bool changed = bar.ShownBookCondId != condId || bar.ShownBookEffId != effId
                || bar.ShownBookCondId2 != (hasSecond ? condId2 : (byte)0)
                || bar.ShownBookEffId2 != (hasSecond ? effId2 : (byte)0)
                || bar.ShownBookIsAlly != isAlly;
            if (changed)
            {
                bar.ShownBookCondId = condId;
                bar.ShownBookEffId = effId;
                bar.ShownBookCondId2 = hasSecond ? condId2 : (byte)0;
                bar.ShownBookEffId2 = hasSecond ? effId2 : (byte)0;
                bar.ShownBookIsAlly = isAlly;
                var condTex = CommandBookArt.GetConditionIcon(condId);
                var effTex = CommandBookArt.GetEffectIcon(effId, isAlly);
                bar.BookCondIcon.style.backgroundImage = condTex != null
                    ? new StyleBackground(condTex)
                    : new StyleBackground(StyleKeyword.None);
                bar.BookEffIcon.style.backgroundImage = effTex != null
                    ? new StyleBackground(effTex)
                    : new StyleBackground(StyleKeyword.None);
                if (bar.BookCondIcon2 != null && bar.BookEffIcon2 != null)
                {
                    if (hasSecond)
                    {
                        var condTex2 = CommandBookArt.GetConditionIcon(condId2);
                        var effTex2 = CommandBookArt.GetEffectIcon(effId2, isAlly);
                        bar.BookCondIcon2.style.backgroundImage = condTex2 != null
                            ? new StyleBackground(condTex2)
                            : new StyleBackground(StyleKeyword.None);
                        bar.BookEffIcon2.style.backgroundImage = effTex2 != null
                            ? new StyleBackground(effTex2)
                            : new StyleBackground(StyleKeyword.None);
                    }
                    else
                    {
                        bar.BookCondIcon2.style.backgroundImage = new StyleBackground(StyleKeyword.None);
                        bar.BookEffIcon2.style.backgroundImage = new StyleBackground(StyleKeyword.None);
                    }
                }
                bar.BookIconsPopElapsed = sameUnit ? 0f : BookRulePopDuration;
                bar.ShownBookIconsScale = -1f;
            }
            else if (dt > 0f && bar.BookIconsPopElapsed < BookRulePopDuration)
            {
                bar.BookIconsPopElapsed = Mathf.Min(BookRulePopDuration, bar.BookIconsPopElapsed + dt);
            }

            ApplyBookPopScale(bar.BookIconsRoot, bar.BookIconsPopElapsed, ref bar.ShownBookIconsScale);
            SetDisplay(bar.BookIconsRoot, DisplayStyle.Flex);
            if (bar.BookIconsRoot2 != null)
            {
                if (hasSecond)
                {
                    float scale2 = bar.ShownBookIconsScale > 0f ? bar.ShownBookIconsScale : 1f;
                    if (Mathf.Abs(scale2 - bar.LastBookIcons2Scale) > 1e-4f)
                    {
                        bar.LastBookIcons2Scale = scale2;
                        bar.BookIconsRoot2.style.scale = new Scale(new Vector2(scale2, scale2));
                    }
                }
                else
                {
                    bar.LastBookIcons2Scale = -1f;
                }
                SetDisplay(bar.BookIconsRoot2, hasSecond ? DisplayStyle.Flex : DisplayStyle.None);
            }
        }

        static void ApplyBookPopScale(VisualElement el, float elapsed, ref float shownScale)
        {
            float scale = 1f;
            if (elapsed < BookRulePopDuration)
            {
                float u = Mathf.Clamp01(elapsed / BookRulePopDuration);
                float eased = 1f - (1f - u) * (1f - u) * (1f - u);
                scale = Mathf.Lerp(BookRulePopPeakScale, 1f, eased);
            }
            if (Mathf.Abs(scale - shownScale) > 0.004f)
            {
                shownScale = scale;
                el.style.scale = new Scale(new Vector2(scale, scale));
            }
        }
    }
}
