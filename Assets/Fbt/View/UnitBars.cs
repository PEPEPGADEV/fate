using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// A health bar over every live, visible unit, placed each frame at the drawn unit's head on screen:
    /// green own, red enemy. Invisible enemies and dead units show none.
    /// </summary>
    public sealed class UnitBars
    {
        // Above the drawn origin; Ikki's model is about 1.9 m tall.
        const float HeadHeight = 2.3f;

        sealed class Bar
        {
            public VisualElement Root, Fill;
            // Created by ChatGPT/Codex.
            public Label ThunderclapMark;
            public float ShownFraction = -1f;
        }

        readonly VisualElement container;
        readonly List<Bar> bars = new List<Bar>();

        public UnitBars(VisualElement container)
        {
            this.container = container;
            container.pickingMode = PickingMode.Ignore;
        }

        public void Update(IPanel panel, Simulation world, Unit own, UnitViews views)
        {
            var cam = Camera.main;
            int count = world != null && panel != null && cam != null && views != null ? world.Units.Count : 0;
            while (bars.Count < count) bars.Add(Create());
            for (int i = 0; i < bars.Count; i++)
            {
                var bar = bars[i];
                var unit = i < count ? world.Units[i] : null;
                bool hidden = false;
                var at = unit != null && unit.IsAlive ? views.Drawn(unit.Id, out hidden) : null;
                Vector3 screen = at != null ? cam.WorldToScreenPoint(at.position + Vector3.up * HeadHeight) : default;
                bool show = at != null && !hidden && screen.z > 0f;
                bar.Root.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                if (!show) continue;

                var point = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screen.x, Screen.height - screen.y));
                bar.Root.style.left = point.x;
                bar.Root.style.top = point.y;
                bar.Root.EnableInClassList("own", own != null && unit.Id == own.Id);
                bar.Root.EnableInClassList("enemy", own != null && unit.Team != own.Team);
                // Created by ChatGPT/Codex: mark visibility uses the same timeline as its caster.
                bar.ThunderclapMark.style.display = views.HasThunderclapMark(unit.Id) ? DisplayStyle.Flex : DisplayStyle.None;
                float fraction = unit.MaxHealth > 0f ? Mathf.Clamp01(unit.Health / unit.MaxHealth) : 0f;
                if (fraction != bar.ShownFraction)
                {
                    bar.ShownFraction = fraction;
                    bar.Fill.style.width = Length.Percent(fraction * 100f);
                }
            }
        }

        Bar Create()
        {
            var bar = new Bar { Root = new VisualElement { pickingMode = PickingMode.Ignore }, Fill = new VisualElement { pickingMode = PickingMode.Ignore } };
            bar.Root.AddToClassList("unit-bar");
            bar.Fill.AddToClassList("unit-bar-fill");
            bar.Root.Add(bar.Fill);
            // Created by ChatGPT/Codex.
            bar.ThunderclapMark = new Label("МЕТКА") { pickingMode = PickingMode.Ignore };
            bar.ThunderclapMark.AddToClassList("thunderclap-mark");
            bar.Root.Add(bar.ThunderclapMark);
            container.Add(bar.Root);
            return bar;
        }
    }
}
