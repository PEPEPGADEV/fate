using Fbt.Core;
using UnityEngine;
using static Fbt.View.UnitViews;

namespace Fbt.View
{
    /// <summary>
    /// Foresight: while it lasts her strikes leave golden images of herself, the outcomes the eye has already seen; past an
    /// enemy skill one bright image stays where it would have hit her.
    /// </summary>
    internal sealed class ValencinaForesight
    {
        const float Interval = 0.09f;
        static readonly Color Tint = new Color(1f, 0.66f, 0.24f, 1f), Glow = new Color(1f, 0.52f, 0.14f, 0.55f);

        float due;

        /// <summary>Call every frame after the pose; <paramref name="on"/> is false when the hero is not drawn.</summary>
        public void Step(UnitViews owner, Entry e, int entryIndex, Unit unit, bool on, float dt)
        {
            if (!on || (unit.Dash == null && ValencinaD.Of(unit)?.Stage != ValencinaCervoStage.Windup))
            {
                due = 0f;
                return;
            }
            due -= dt;
            if (due > 0f) return;
            due = Interval;
            Leave(owner, e, entryIndex, unit, alpha: 0.42f, hold: 0.02f, fade: 0.24f);
        }

        public void Slip(UnitViews owner, Entry e, Unit unit) =>
            Leave(owner, e, owner.entries.IndexOf(e), unit, alpha: 0.85f, hold: 0.12f, fade: 0.45f);

        static void Leave(UnitViews owner, Entry e, int entryIndex, Unit unit, float alpha, float hold, float fade)
        {
            if (e.ModelPrefab == null || e.Transform == null || string.IsNullOrEmpty(e.Clip) || e.Animation == null) return;
            var state = e.Animation[e.Clip];
            if (state == null) return;
            owner.SpawnAfterimage(e.ModelPrefab, e.Transform.position, e.Transform.rotation, e.Clip, state.time, entryIndex, unit.TimeScale,
                animRate: 0f, freezeDuration: hold, startAlpha: alpha, fadeDuration: fade, tint: Tint, glow: Glow);
        }
    }
}
