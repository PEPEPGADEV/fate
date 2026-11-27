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
            public Label HpText, ThunderclapMark;
            public float ShownFraction = -1f;
            public int ShownHp = -1;
        }

        readonly VisualElement container;
        readonly List<Bar> bars = new List<Bar>();

        public UnitBars(VisualElement container)
        {
            this.container = container;
            container.pickingMode = PickingMode.Ignore;
        }

        public void Update(IPanel panel, Simulation world, Simulation remote, Unit own, UnitViews views)
        {
            var settings = GameSettings.Current;
            bool enabled = settings.ShowHealthBars;
            container.style.display = enabled ? DisplayStyle.Flex : DisplayStyle.None;
            if (!enabled) return;
            var cam = Camera.main;
            int count = world != null && panel != null && cam != null && views != null ? world.Units.Count : 0;
            while (bars.Count < count) bars.Add(Create());
            bool showNumbers = settings.ShowBarNumbers;
            for (int i = 0; i < bars.Count; i++)
            {
                var bar = bars[i];
                var predicted = i < count ? world.Units[i] : null;
                var unit = predicted == null ? null
                    : own != null && predicted.Id == own.Id ? predicted
                    : remote?.GetUnit(predicted.Id) ?? predicted;
                bool hidden = false;
                var at = unit != null && unit.IsAlive ? views.Drawn(unit.Id, out hidden) : null;
                Vector3 screen = at != null ? cam.WorldToScreenPoint(at.position + Vector3.up * HeadHeight) : default;
                bool show = at != null && !hidden && screen.z > 0f;
                bar.Root.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                if (!show) continue;

                var point = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screen.x, Screen.height - screen.y));
                bar.Root.style.translate = new Translate(point.x, point.y);
                bool isOwn = own != null && unit.Id == own.Id;
                bool isEnemy = own != null && unit.Team != own.Team;
                bar.Root.EnableInClassList("own", isOwn);
                bar.Root.EnableInClassList("ally", !isOwn && !isEnemy);
                bar.Root.EnableInClassList("enemy", isEnemy);

                bar.HpText.style.display = showNumbers ? DisplayStyle.Flex : DisplayStyle.None;
                if (showNumbers)
                {
                    int hp = Mathf.CeilToInt(unit.Health);
                    if (hp != bar.ShownHp)
                    {
                        bar.ShownHp = hp;
                        bar.HpText.text = hp.ToString();
                    }
                }

                // Created by ChatGPT/Codex: mark visibility uses the same timeline as its caster.
                bar.ThunderclapMark.style.display = views.HasThunderclapMark(unit.Id) ? DisplayStyle.Flex : DisplayStyle.None;
                float fraction = unit.MaxHealth > 0f ? Mathf.Clamp01(unit.Health / unit.MaxHealth) : 0f;
                if (Mathf.Abs(fraction - bar.ShownFraction) > 0.0005f)
                {
                    bar.ShownFraction = fraction;
                    bar.Fill.style.scale = new Scale(new Vector2(fraction, 1f));
                }
            }
        }

        Bar Create()
        {
            var bar = new Bar { Root = new VisualElement { pickingMode = PickingMode.Ignore }, Fill = new VisualElement { pickingMode = PickingMode.Ignore } };
            bar.Root.AddToClassList("unit-bar");
            bar.Fill.AddToClassList("unit-bar-fill");
            bar.Root.Add(bar.Fill);
            bar.HpText = new Label { pickingMode = PickingMode.Ignore };
            bar.HpText.AddToClassList("unit-bar-hp");
            bar.Root.Add(bar.HpText);
            // Created by ChatGPT/Codex.
            bar.ThunderclapMark = new Label("МЕТКА") { pickingMode = PickingMode.Ignore };
            bar.ThunderclapMark.AddToClassList("thunderclap-mark");
            bar.Root.Add(bar.ThunderclapMark);
            container.Add(bar.Root);
            return bar;
        }
    }
}
