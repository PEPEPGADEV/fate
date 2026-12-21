using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public sealed partial class TalentTreePanel
    {
        void OnOverlayWheel(WheelEvent e)
        {
            if (!IsOpen) return;
            float dy = e.delta.y;
            if (Mathf.Abs(dy) <= 1e-4f) return;
            if (handledWheelFrame != Time.frameCount)
            {
                handledWheelFrame = Time.frameCount;
                ScrollDetailBy(Mathf.Sign(dy) * DetailWheelStep);
            }
            e.StopPropagation();
        }

        void PollDetailWheel()
        {
            if (!IsOpen || handledWheelFrame == Time.frameCount) return;
            var mouse = Mouse.current;
            if (mouse == null) return;
            float sy = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(sy) <= 1e-4f) return;
            handledWheelFrame = Time.frameCount;
            ScrollDetailBy(-Mathf.Sign(sy) * DetailWheelStep);
        }

        void ScrollDetailBy(float deltaY)
        {
            if (detailScroll == null || Mathf.Abs(deltaY) <= 1e-4f) return;
            float contentH = detailScroll.contentContainer.layout.height;
            float viewportH = detailScroll.contentViewport.layout.height;
            float scrollerMax = detailScroll.verticalScroller != null ? detailScroll.verticalScroller.highValue : 0f;
            float maxScroll = Mathf.Max(scrollerMax, contentH - viewportH);
            if (float.IsNaN(maxScroll) || maxScroll <= 0.5f) return;
            if (detailScroll.verticalScroller != null && detailScroll.verticalScroller.highValue < maxScroll)
                detailScroll.verticalScroller.highValue = maxScroll;
            var off = detailScroll.scrollOffset;
            off.y = Mathf.Clamp(off.y + deltaY, 0f, maxScroll);
            detailScroll.scrollOffset = off;
        }

        void RefreshDetailBar()
        {
            bool showFeedback = !IsPreviewMode && !string.IsNullOrEmpty(feedbackMessage) && Time.unscaledTime < feedbackUntil;
            int inspectedIdx = InspectedNodeIndex;
            string loadout = IsPreviewMode ? previewLoadout : currentHero?.Loadout;
            bool selectionChanged = inspectedIdx != shownDetailNodeIndex || loadout != shownDetailLoadout || activeTreeVariant != shownDetailVariant;
            shownDetailNodeIndex = inspectedIdx;
            shownDetailLoadout = loadout;
            shownDetailVariant = activeTreeVariant;

            if (inspectedIdx < 0 || inspectedIdx >= nodeViews.Count)
            {
                detailTitle.text = "Выберите талант в древе";
                detailTier.style.display = DisplayStyle.None;
                detailReq.style.display = DisplayStyle.None;
                SetDetailDescription(TalentVisual.StageHint(loadout, IsPreviewMode, activeTreeVariant));
                detailStatus.EnableInClassList("status-unlocked", false);
                detailStatus.EnableInClassList("status-available", false);
                detailStatus.EnableInClassList("status-preview", false);
                detailStatus.EnableInClassList("status-error", showFeedback);
                detailStatus.style.display = showFeedback ? DisplayStyle.Flex : DisplayStyle.None;
                if (showFeedback) detailStatus.text = feedbackMessage;
                if (selectionChanged) detailScroll.scrollOffset = Vector2.zero;
                return;
            }

            var def = nodeViews[inspectedIdx].Def;
            detailTitle.text = TalentVisual.TitleOf(def, loadout);
            detailTier.style.display = DisplayStyle.Flex;
            detailTier.text = TalentVisual.TierTag(def.Tier);
            detailTier.EnableInClassList("tier-white", def.Tier == TalentTier.White);
            detailTier.EnableInClassList("tier-yellow", def.Tier == TalentTier.Yellow);
            detailTier.EnableInClassList("tier-red", def.Tier == TalentTier.Red);

            if (IsPreviewMode)
            {
                detailStatus.style.display = DisplayStyle.Flex;
                detailStatus.EnableInClassList("status-unlocked", false);
                detailStatus.EnableInClassList("status-available", false);
                detailStatus.EnableInClassList("status-error", def.Disabled);
                detailStatus.EnableInClassList("status-preview", !def.Disabled);
                detailStatus.text = def.Disabled ? "✕ НЕДОСТУПНО"
                    : def.AutoUnlocked ? "АВТО · ЭВОЛЮЦИЯ"
                    : $"{def.Cost} ({TalentVisual.CurrencyShort(def.Tier)})";

                string siblings = FormatExclusiveSiblings(def, loadout);
                if (def.Disabled)
                {
                    detailReq.text = "Выбор отключён";
                    detailReq.EnableInClassList("req-missing", true);
                    detailReq.style.display = DisplayStyle.Flex;
                }
                else if (def.AutoUnlocked)
                {
                    detailReq.text = TalentCatalog.AutoUnlockReason(loadout, def.Index);
                    detailReq.EnableInClassList("req-missing", false);
                    detailReq.style.display = DisplayStyle.Flex;
                }
                else if (!string.IsNullOrEmpty(siblings))
                {
                    detailReq.text = $"Взаимоисключающий с: {siblings} (можно выбрать 1)";
                    detailReq.EnableInClassList("req-missing", false);
                    detailReq.style.display = DisplayStyle.Flex;
                }
                else if (def.Parents != null && def.Parents.Length > 0)
                {
                    detailReq.text = $"Требуется: {FormatParentGlyphs(def.Parents, loadout)}";
                    detailReq.EnableInClassList("req-missing", false);
                    detailReq.style.display = DisplayStyle.Flex;
                }
                else
                {
                    detailReq.style.display = DisplayStyle.None;
                }
                SetDetailDescription(TalentVisual.DescriptionOf(def, loadout));
                if (selectionChanged) detailScroll.scrollOffset = Vector2.zero;
                return;
            }

            bool unlocked = currentHero != null && currentHero.HasTalent(def.Index);
            string unavailableReason = null;
            bool unavailable = currentHero != null && !unlocked && TalentCatalog.TryGetUnavailableReason(currentWorld, currentHero, def.Index, out unavailableReason);
            int chosenIdx = -1;
            bool excluded = currentHero != null && TalentCatalog.TryGetExcludedBy(loadout, currentHero.TalentMask, def.Index, out chosenIdx);
            bool prereqs = currentHero != null && TalentCatalog.ArePrerequisitesMet(loadout, currentHero.TalentMask, def.Index);
            bool canUnlock = currentHero != null && TalentCatalog.CanUnlock(currentWorld, currentHero, def.Index);
            bool nodeFeedback = showFeedback && feedbackNodeIndex == def.Index;

            bool autoPending = def.AutoUnlocked && !unlocked && !unavailable && !excluded;

            detailStatus.style.display = DisplayStyle.Flex;
            detailStatus.EnableInClassList("status-preview", !nodeFeedback && autoPending);
            detailStatus.EnableInClassList("status-unlocked", !nodeFeedback && unlocked);
            detailStatus.EnableInClassList("status-available", !nodeFeedback && canUnlock);
            detailStatus.EnableInClassList("status-error", nodeFeedback || (!unlocked && !canUnlock && !autoPending));
            detailStatus.text = nodeFeedback ? feedbackMessage
                : unlocked ? "✓ ИЗУЧЕНО"
                : unavailable ? "✕ НЕДОСТУПНО"
                : excluded ? (def.AutoUnlocked ? "✕ ДРУГАЯ ФОРМА" : "✕ ВЫБРАН ДРУГОЙ")
                : autoPending ? "АВТО · ЭВОЛЮЦИЯ"
                : canUnlock ? $"ЛКМ · {def.Cost} ({TalentVisual.CurrencyShort(def.Tier)})"
                : !prereqs ? "ЗАБЛОКИРОВАНО"
                : $"НУЖНО: {def.Cost} ({TalentVisual.CurrencyShort(def.Tier)})";

            var parents = def.Parents;
            if (unavailable)
            {
                detailReq.text = unavailableReason ?? "Выбор отключён";
                detailReq.EnableInClassList("req-missing", true);
                detailReq.style.display = DisplayStyle.Flex;
            }
            else if (excluded)
            {
                detailReq.text = def.AutoUnlocked
                    ? "Недоступно: активна противоположная форма эволюции"
                    : $"Недоступно: уже изучен альтернативный талант ({GlyphAt(chosenIdx, loadout)})";
                detailReq.EnableInClassList("req-missing", true);
                detailReq.style.display = DisplayStyle.Flex;
            }
            else if (def.AutoUnlocked)
            {
                string autoReason = TalentCatalog.AutoUnlockReason(loadout, def.Index);
                detailReq.text = unlocked ? $"{autoReason} · активно" : autoReason;
                detailReq.EnableInClassList("req-missing", false);
                detailReq.style.display = DisplayStyle.Flex;
            }
            else if (parents != null && parents.Length > 0)
            {
                string reqNames = FormatParentGlyphs(parents, loadout);
                detailReq.text = prereqs ? $"Требуется: {reqNames} · выполнено" : $"Требуется: {reqNames}";
                detailReq.EnableInClassList("req-missing", !prereqs && !unlocked);
                detailReq.style.display = DisplayStyle.Flex;
            }
            else
            {
                detailReq.style.display = DisplayStyle.None;
            }
            SetDetailDescription(TalentVisual.DescriptionOf(def, loadout));
            if (selectionChanged) detailScroll.scrollOffset = Vector2.zero;
        }

        void SetDetailDescription(string text)
        {
            text ??= "";
            if (detailStructuredDesc != null && DescriptionBlocks.IsStructured(text))
            {
                detailDesc.style.display = DisplayStyle.None;
                detailStructuredDesc.style.display = DisplayStyle.Flex;
                if (!string.Equals(lastStructuredDetailText, text, System.StringComparison.Ordinal))
                {
                    lastStructuredDetailText = text;
                    DescriptionBlocks.Populate(detailStructuredDesc, text, compact: true);
                }
            }
            else
            {
                if (detailStructuredDesc != null)
                    detailStructuredDesc.style.display = DisplayStyle.None;
                detailDesc.style.display = DisplayStyle.Flex;
                if (detailDesc.text != text)
                    detailDesc.text = text;
            }
        }

        string FormatExclusiveSiblings(TalentNodeDef def, string loadout)
        {
            if (def.ExclusiveGroup == TalentCatalog.NoExclusiveGroup || activeTree == null) return null;
            List<string> names = null;
            for (int i = 0; i < activeTree.Count; i++)
            {
                var other = activeTree[i];
                if (other.Index == def.Index || other.ExclusiveGroup != def.ExclusiveGroup) continue;
                names ??= new List<string>(2);
                names.Add(TalentVisual.TitleOf(other, loadout));
            }
            return names != null ? string.Join(", ", names) : null;
        }

        string FormatParentGlyphs(int[] parents, string loadout)
        {
            if (parents.Length == 1) return GlyphAt(parents[0], loadout);
            if (parents.Length == 2) return $"{GlyphAt(parents[0], loadout)} или {GlyphAt(parents[1], loadout)}";
            var parts = new string[parents.Length];
            for (int i = 0; i < parents.Length; i++) parts[i] = GlyphAt(parents[i], loadout);
            return string.Join(" или ", parts);
        }

        string GlyphAt(int index, string loadout) =>
            (uint)index < (uint)activeTree.Count ? TalentVisual.GlyphOf(activeTree[index], loadout) : (index + 1).ToString();
    }
}
