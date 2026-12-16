using System;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public sealed partial class UnitBars
    {
        const int MaxOverheadChargeSegments = 4;

        sealed partial class Bar
        {
            public VisualElement ChargeBarRow;
            public VisualElement[] ChargeSegTracks;
            public VisualElement[] ChargeSegFills;
            public int ShownChargeMax = -1;
            public int ShownChargeCount = -1;
            public float ShownChargeProg = -1f;
        }

        static void InitChargeBar(Bar bar)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("world-charge-row");
            row.style.display = DisplayStyle.None;

            var tracks = new VisualElement[MaxOverheadChargeSegments];
            var fills = new VisualElement[MaxOverheadChargeSegments];
            for (int i = 0; i < MaxOverheadChargeSegments; i++)
            {
                var track = new VisualElement { pickingMode = PickingMode.Ignore };
                track.AddToClassList("world-charge-seg");
                if (i > 0) track.style.marginLeft = 2f;

                var fill = new VisualElement { pickingMode = PickingMode.Ignore };
                fill.usageHints |= UsageHints.DynamicTransform;
                fill.AddToClassList("world-charge-fill");
                track.Add(fill);
                row.Add(track);

                tracks[i] = track;
                fills[i] = fill;
            }

            bar.Root.Add(row);
            bar.ChargeBarRow = row;
            bar.ChargeSegTracks = tracks;
            bar.ChargeSegFills = fills;
        }

        static void HideChargeBar(Bar bar)
        {
            if (bar.ChargeBarRow == null) return;
            SetDisplay(bar.ChargeBarRow, DisplayStyle.None);
            bar.ShownChargeMax = -1;
            bar.ShownChargeCount = -1;
            bar.ShownChargeProg = -1f;
        }

        static IOverheadChargeBarAbility FindOverheadChargeBar(Unit unit)
        {
            if (unit == null) return null;
            var list = unit.Abilities;
            for (int i = 0; i < list.Count; i++)
                if (list[i] is IOverheadChargeBarAbility ch && ch.HasOverheadChargeBar(unit))
                    return ch;
            return null;
        }

        static void UpdateChargeBar(Bar bar, Unit unit, bool localOwned)
        {
            if (bar.ChargeBarRow == null) return;
            var chargeAb = unit != null && unit.Kind == UnitKind.Hero ? FindOverheadChargeBar(unit) : null;
            if (chargeAb == null || (chargeAb.OverheadChargeOwnerOnly && !localOwned))
            {
                if (bar.ChargeBarRow.style.display != DisplayStyle.None)
                    HideChargeBar(bar);
                return;
            }

            int max = Mathf.Clamp(chargeAb.OverheadChargeMax(unit), 1, MaxOverheadChargeSegments);
            int cur = Mathf.Clamp(chargeAb.OverheadChargeCount(unit), 0, max);
            float prog = cur < max ? Mathf.Clamp01(chargeAb.OverheadChargeProgress(unit)) : 1f;

            SetDisplay(bar.ChargeBarRow, DisplayStyle.Flex);

            bool layoutChanged = bar.ShownChargeMax != max;
            bool stateChanged = layoutChanged || bar.ShownChargeCount != cur || Mathf.Abs(prog - bar.ShownChargeProg) >= 0.008f;
            if (!stateChanged) return;

            bar.ShownChargeMax = max;
            bar.ShownChargeCount = cur;
            bar.ShownChargeProg = prog;

            for (int i = 0; i < MaxOverheadChargeSegments; i++)
            {
                bool activeSeg = i < max;
                var seg = bar.ChargeSegTracks[i];
                var fill = bar.ChargeSegFills[i];
                if (layoutChanged)
                    SetDisplay(seg, activeSeg ? DisplayStyle.Flex : DisplayStyle.None);
                if (!activeSeg) continue;

                bool ready = i < cur;
                bool charging = i == cur;
                float fillFrac = ready ? 1f : (charging ? prog : 0f);
                HudChrome.SetClass(seg, "seg-ready", ready);
                HudChrome.SetClass(seg, "seg-charging", charging);
                fill.style.scale = new Scale(new Vector3(fillFrac, 1f, 1f));
            }
        }
    }
}
