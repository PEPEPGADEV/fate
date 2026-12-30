using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Sculpted style-polymorphic vitality &amp; resource blade:
    /// - Grimoire: pointed ceremonial lance bar with diamond major ticks &amp; gilded border;
    /// - Nocturne: 18-degree sheared parallelogram fighter lifebar with slanted chevrons &amp; hot crimson trail;
    /// - Chaldea: clean frameless telemetry gauge with crisp micro-ticks &amp; top highlight rule.
    /// </summary>
    internal sealed class GradientBar : VisualElement
    {
        readonly Vector2[] trackPts = new Vector2[6];
        Color fillBase = HudTheme.HealthFill;
        bool literalFill;
        readonly Color trailColor = new Color(0.98f, 0.80f, 0.42f, 0.95f);
        Color reserveColor = new Color(0.27f, 0.62f, 0.88f, 0.36f);
        float fillFraction;
        float trailFraction;
        float reserveFraction;
        float barrierFraction;
        float deferredFraction;
        float poisonedFraction;
        float maxValue;
        float stepTick;
        float t1, t2, t3;
        bool healthTicks;
        bool vertical;

        public bool IsVertical => vertical;

        public GradientBar()
        {
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0f;
            style.right = 0f;
            style.top = 0f;
            style.bottom = 0f;
            HudStyleEngine.RegisterPainted(this);
            generateVisualContent += Draw;
        }

        public void SetVertical(bool isVertical)
        {
            if (vertical == isVertical) return;
            vertical = isVertical;
            MarkDirtyRepaint();
        }

        public void SetColor(Color baseFill, Color? reserve = null, bool literal = false)
        {
            var res = reserve ?? reserveColor;
            if (fillBase == baseFill && reserveColor == res && literalFill == literal) return;
            fillBase = baseFill;
            reserveColor = res;
            literalFill = literal;
            MarkDirtyRepaint();
        }

        internal Color EffectiveFillColor => ResolveStyledFill(in HudStyleEngine.Current);

        public void SetFill(float fraction, float trail = 0f, float reserve = 0f, float barrier = 0f, float deferred = 0f, float poisoned = 0f)
        {
            fraction = Mathf.Clamp01(fraction);
            trail = Mathf.Clamp01(trail);
            reserve = Mathf.Clamp01(reserve);
            barrier = Mathf.Clamp01(barrier);
            deferred = Mathf.Clamp01(deferred);
            poisoned = Mathf.Clamp01(poisoned);
            if (Mathf.Abs(fillFraction - fraction) < 0.001f
                && Mathf.Abs(trailFraction - trail) < 0.001f
                && Mathf.Abs(reserveFraction - reserve) < 0.001f
                && Mathf.Abs(barrierFraction - barrier) < 0.001f
                && Mathf.Abs(deferredFraction - deferred) < 0.001f
                && Mathf.Abs(poisonedFraction - poisoned) < 0.001f)
                return;
            fillFraction = fraction;
            trailFraction = trail;
            reserveFraction = reserve;
            barrierFraction = barrier;
            deferredFraction = deferred;
            poisonedFraction = poisoned;
            MarkDirtyRepaint();
        }

        public void SetHealthTicks(float maxHp)
        {
            if (healthTicks && Mathf.Approximately(maxValue, maxHp)) return;
            healthTicks = true;
            maxValue = maxHp;
            stepTick = 250f;
            MarkDirtyRepaint();
        }

        public void SetResourceTicks(float max, float step, float th1, float th2, float th3)
        {
            if (!healthTicks && Mathf.Approximately(maxValue, max) && Mathf.Approximately(stepTick, step)
                && Mathf.Approximately(t1, th1) && Mathf.Approximately(t2, th2) && Mathf.Approximately(t3, th3))
                return;
            healthTicks = false;
            maxValue = max;
            stepTick = step;
            t1 = th1;
            t2 = th2;
            t3 = th3;
            MarkDirtyRepaint();
        }

        Color ResolveStyledFill(in HudStyleSpec spec)
        {
            if (literalFill) return fillBase;
            if (fillBase == HudTheme.HealthFill) return spec.HealthFill;
            if (fillBase == HudTheme.ManaFill) return spec.ManaFill;
            if (fillBase == HudTheme.Enemy) return spec.EnemyFill;
            return fillBase;
        }

        void Draw(MeshGenerationContext ctx) => DrawRect(ctx, contentRect);

        internal void DrawRect(MeshGenerationContext ctx, Rect rect)
        {
            if (vertical)
            {
                DrawVertical(ctx, rect);
                return;
            }
            if (!(rect.width > 4f && rect.height > 2f)) return;

            ref readonly var spec = ref HudStyleEngine.Current;
            bool isBlade = HudStyleEngine.IsBlade(spec.Style);
            bool largeHudBar = rect.height >= 14f && rect.width >= 160f;
            float skew = largeHudBar && isBlade ? Mathf.Min(9f, rect.height * 0.36f) : 0f;
            float point = largeHudBar && spec.Style == HudVisualStyle.Grimoire ? Mathf.Min(8f, rect.height * 0.34f) : 0f;

            float xMin = rect.xMin + 1f + skew * 0.5f;
            float xMax = rect.xMax - 1f - skew * 0.5f - point;
            float yMin = rect.yMin + 1f;
            float yMax = rect.yMax - 1f;
            float usableW = Mathf.Max(1f, xMax - xMin);
            float h = Mathf.Max(1f, yMax - yMin);

            var mb = HudMeshBuilder.Scratch;
            mb.Clear();

            // 1. Sculpted Empty Well
            Color wellTop = HudTheme.Darken(spec.EmptyTrack, 0.28f);
            Color wellBot = HudTheme.Lighten(spec.EmptyTrack, 0.05f);
            AddBarSpan(mb, xMin, xMin + usableW, yMin, yMax, skew, point, wellTop, wellTop, wellBot, wellBot);

            // 2. Reserve Segment
            if (reserveFraction > 0.001f)
            {
                float rw = usableW * reserveFraction;
                AddBarSpan(mb, xMin, xMin + rw, yMin, yMax, skew, reserveFraction > 0.98f ? point : 0f,
                    reserveColor, reserveColor, reserveColor, reserveColor);
            }

            // 3. Delayed Damage Trail
            if (trailFraction > fillFraction + 0.002f)
            {
                float tw = usableW * trailFraction;
                Color trCol = spec.Style == HudVisualStyle.NocturneCrimson
                    ? new Color(1f, 0.78f, 0.24f, 0.95f)
                    : spec.Style == HudVisualStyle.NocturneSakura
                        ? new Color(1f, 0.36f, 0.74f, 0.95f)
                        : isBlade
                            ? new Color(1f, 0.18f, 0.38f, 0.94f)
                            : trailColor;
                AddBarSpan(mb, xMin, xMin + tw, yMin, yMax, skew, trailFraction > 0.98f ? point : 0f,
                    trCol, trCol, trCol, trCol);
            }

            // 4. Primary Fill
            float w = usableW * fillFraction;
            if (w >= 1f)
            {
                Color activeBase = ResolveStyledFill(in spec);
                Color dark = HudTheme.Darken(activeBase, 0.44f);
                Color bright = HudTheme.Lighten(activeBase, 0.08f);
                Color left = Color.Lerp(dark, activeBase, 0.45f);
                Color tl = HudTheme.Lighten(left, 0.10f);
                Color tr = HudTheme.Lighten(bright, 0.10f);
                Color br = HudTheme.Darken(bright, 0.28f);
                Color bl = HudTheme.Darken(left, 0.34f);
                float fillPoint = fillFraction > 0.98f ? point : 0f;

                AddBarSpan(mb, xMin, xMin + w, yMin, yMax, skew, fillPoint, tl, tr, br, bl);

                // Top specular band
                AddBarSpan(mb, xMin, xMin + w, yMin, yMin + h * 0.38f, skew * 0.38f, fillPoint * 0.4f,
                    new Color(1f, 1f, 1f, 0.14f), new Color(1f, 1f, 1f, 0.14f),
                    new Color(1f, 1f, 1f, 0.02f), new Color(1f, 1f, 1f, 0.02f));

                // Leading meniscus edge
                if (fillFraction < 0.992f)
                {
                    float edgeX = xMin + w;
                    var meniscus = new Color(1f, 1f, 1f, 0.72f);
                    mb.AddQuad(
                        new Vector2(edgeX - 1.8f + skew * 0.5f, yMin),
                        new Vector2(edgeX + skew * 0.5f, yMin),
                        new Vector2(edgeX - skew * 0.5f, yMax),
                        new Vector2(edgeX - 1.8f - skew * 0.5f, yMax),
                        meniscus, meniscus, meniscus, meniscus);
                }
            }

            // 4b. Deferred Damage Segment (grey overlay on the right end of current HP)
            float shownDef = 0f;
            if (deferredFraction > 0.001f && fillFraction > 0.001f)
            {
                shownDef = Mathf.Min(fillFraction, deferredFraction);
                float defEnd = xMin + usableW * fillFraction;
                float defStart = xMin + usableW * (fillFraction - shownDef);
                if (defEnd - defStart >= 1f)
                {
                    var dTop = new Color(0.68f, 0.71f, 0.76f, 0.96f);
                    var dBot = new Color(0.38f, 0.41f, 0.47f, 0.96f);
                    float defPoint = fillFraction > 0.98f ? point : 0f;
                    AddBarSpan(mb, defStart, defEnd, yMin, yMax, skew, defPoint, dTop, dTop, dBot, dBot);
                    AddBarSpan(mb, defStart, defEnd, yMin, yMin + h * 0.38f, skew * 0.38f, defPoint * 0.4f,
                        new Color(1f, 1f, 1f, 0.14f), new Color(1f, 1f, 1f, 0.14f),
                        new Color(1f, 1f, 1f, 0.02f), new Color(1f, 1f, 1f, 0.02f));
                    if (shownDef < fillFraction - 0.002f)
                        mb.AddLine(new Vector2(defStart + skew * 0.5f, yMin), new Vector2(defStart - skew * 0.5f, yMax), 1.4f, new Color(0.08f, 0.09f, 0.12f, 0.88f));
                }
            }

            // 4c. Poisoned Health Segment (violet overlay on remaining live HP)
            float availForPoison = Mathf.Max(0f, fillFraction - shownDef);
            if (poisonedFraction > 0.001f && availForPoison > 0.001f)
            {
                float shownPois = Mathf.Min(availForPoison, poisonedFraction);
                float poisEndFrac = fillFraction - shownDef;
                float poisEnd = xMin + usableW * poisEndFrac;
                float poisStart = xMin + usableW * (poisEndFrac - shownPois);
                if (poisEnd - poisStart >= 1f)
                {
                    var pTop = new Color(0.62f, 0.22f, 0.90f, 0.96f);
                    var pBot = new Color(0.32f, 0.08f, 0.54f, 0.96f);
                    float poisPoint = poisEndFrac > 0.98f ? point : 0f;
                    AddBarSpan(mb, poisStart, poisEnd, yMin, yMax, skew, poisPoint, pTop, pTop, pBot, pBot);
                    AddBarSpan(mb, poisStart, poisEnd, yMin, yMin + h * 0.38f, skew * 0.38f, poisPoint * 0.4f,
                        new Color(0.92f, 0.72f, 1f, 0.18f), new Color(0.92f, 0.72f, 1f, 0.18f),
                        new Color(0.92f, 0.72f, 1f, 0.02f), new Color(0.92f, 0.72f, 1f, 0.02f));
                    if (shownPois < availForPoison - 0.002f)
                        mb.AddLine(new Vector2(poisStart + skew * 0.5f, yMin), new Vector2(poisStart - skew * 0.5f, yMax), 1.4f, new Color(0.14f, 0.03f, 0.24f, 0.92f));
                }
            }

            // 5. Shield Barrier
            if (barrierFraction > 0.001f)
            {
                float bw = usableW * barrierFraction;
                float bx = fillFraction + barrierFraction <= 1f ? xMin + w : xMax - bw;
                if (bw >= 1f)
                {
                    var bTop = new Color(1f, 0.98f, 0.88f, 0.95f);
                    var bBot = new Color(0.86f, 0.76f, 0.50f, 0.92f);
                    AddBarSpan(mb, bx, bx + bw, yMin, yMax, skew, 0f, bTop, bTop, bBot, bBot);
                }
            }

            // 6. Sculpted Outer Blade Frame
            if (largeHudBar)
            {
                int tc = BuildTrackOutline(xMin, xMax, yMin, yMax, skew, point, trackPts);
                mb.AddClosedPolygonOutline(trackPts, tc, 2.4f, new Color(0f, 0f, 0f, 0.85f));
                mb.AddClosedPolygonOutline(trackPts, tc, 1.2f,
                    spec.Style == HudVisualStyle.Chaldea ? new Color(1f, 1f, 1f, 0.20f) : spec.FrameBorder);
            }

            // 7. Health / Resource Ticks (batched into the single mesh flush)
            if (maxValue > 0f)
            {
                float tickSlant = isBlade && h >= 10f ? skew * 0.85f : 0f;
                float halfSlant = tickSlant * 0.5f;

                if (healthTicks)
                {
                    if (maxValue > 1.5f && maxValue <= 10f)
                    {
                        int pips = Mathf.RoundToInt(maxValue);
                        if (pips > 1)
                        {
                            var pipCol = new Color(0f, 0f, 0f, 0.78f);
                            for (int i = 1; i < pips; i++)
                            {
                                float x = xMin + (i / (float)pips) * usableW;
                                mb.AddLine(new Vector2(x + halfSlant, yMin), new Vector2(x - halfSlant, yMax), 1.3f, pipCol);
                            }
                        }
                    }
                    else
                    {
                        int count = Mathf.FloorToInt((maxValue - 1f) / 250f);
                        if (count > 0 && count < 60)
                        {
                            // Minor 250-HP ticks
                            float minorYEnd = yMin + h * 0.44f;
                            var minorCol = new Color(0f, 0f, 0f, 0.45f);
                            for (int i = 1; i <= count; i++)
                            {
                                if ((i & 3) == 0) continue;
                                float x = xMin + (i * 250f / maxValue) * usableW;
                                mb.AddLine(new Vector2(x + halfSlant, yMin), new Vector2(x, minorYEnd), 1f, minorCol);
                            }

                            // Major 1000-HP ticks
                            if (count >= 4)
                            {
                                float majorYEnd = yMin + h;
                                var majorCol = new Color(0f, 0f, 0f, 0.78f);
                                for (int i = 4; i <= count; i += 4)
                                {
                                    float x = xMin + (i * 250f / maxValue) * usableW;
                                    mb.AddLine(new Vector2(x + halfSlant, yMin), new Vector2(x - halfSlant, majorYEnd), 1.6f, majorCol);
                                }
                            }
                        }
                    }
                }
                else
                {
                    if (stepTick > 0f && maxValue / stepTick <= 24f && stepTick < maxValue - 0.01f)
                    {
                        var stepCol = new Color(0f, 0.04f, 0.08f, 0.54f);
                        float yStart = yMin + h * 0.35f;
                        for (float v = stepTick; v < maxValue - 0.01f; v += stepTick)
                        {
                            float x = xMin + (v / maxValue) * usableW;
                            mb.AddLine(new Vector2(x, yStart), new Vector2(x, yMax), 1f, stepCol);
                        }
                    }
                    AddThresholds(mb, xMin, usableW, yMin, yMax, t1, t2, t3);
                }
            }

            mb.Flush(ctx);
        }

        void DrawVertical(MeshGenerationContext ctx, Rect rect)
        {
            if (rect.width <= 2f || rect.height <= 4f) return;

            ref readonly var spec = ref HudStyleEngine.Current;
            bool isBlade = HudStyleEngine.IsBlade(spec.Style);
            bool largeHudBar = rect.height >= 100f && rect.width >= 12f;
            float point = largeHudBar && spec.Style == HudVisualStyle.Grimoire ? Mathf.Min(7f, rect.width * 0.32f) : 0f;

            float xMin = rect.xMin + 1f;
            float xMax = rect.xMax - 1f;
            float yMin = rect.yMin + 1f + point;
            float yMax = rect.yMax - 1f;
            float w = Mathf.Max(1f, xMax - xMin);
            float usableH = Mathf.Max(1f, yMax - yMin);

            var mb = HudMeshBuilder.Scratch;
            mb.Clear();

            // 1. Sculpted Empty Well
            Color wellLeft = HudTheme.Darken(spec.EmptyTrack, 0.28f);
            Color wellRight = HudTheme.Lighten(spec.EmptyTrack, 0.05f);
            AddVerticalSpan(mb, xMin, xMax, yMin, yMax, point, wellLeft, wellRight, wellRight, wellLeft);

            // 2. Reserve Segment (bottom-up)
            if (reserveFraction > 0.001f)
            {
                float rh = usableH * reserveFraction;
                AddVerticalSpan(mb, xMin, xMax, yMax - rh, yMax, reserveFraction > 0.98f ? point : 0f,
                    reserveColor, reserveColor, reserveColor, reserveColor);
            }

            // 3. Delayed Damage Trail (bottom-up)
            if (trailFraction > fillFraction + 0.002f)
            {
                float th = usableH * trailFraction;
                Color trCol = spec.Style == HudVisualStyle.NocturneCrimson
                    ? new Color(1f, 0.78f, 0.24f, 0.95f)
                    : spec.Style == HudVisualStyle.NocturneSakura
                        ? new Color(1f, 0.36f, 0.74f, 0.95f)
                        : isBlade
                            ? new Color(1f, 0.18f, 0.38f, 0.94f)
                            : trailColor;
                AddVerticalSpan(mb, xMin, xMax, yMax - th, yMax, trailFraction > 0.98f ? point : 0f,
                    trCol, trCol, trCol, trCol);
            }

            // 4. Primary Fill (bottom-up)
            float h = usableH * fillFraction;
            if (h >= 1f)
            {
                Color activeBase = ResolveStyledFill(in spec);
                Color dark = HudTheme.Darken(activeBase, 0.44f);
                Color bright = HudTheme.Lighten(activeBase, 0.08f);
                Color bot = Color.Lerp(dark, activeBase, 0.45f);
                Color tl = HudTheme.Lighten(bright, 0.12f);
                Color tr = HudTheme.Darken(bright, 0.24f);
                Color br = HudTheme.Darken(bot, 0.34f);
                Color bl = HudTheme.Lighten(bot, 0.08f);
                float fillPoint = fillFraction > 0.98f ? point : 0f;
                float fillTop = yMax - h;

                AddVerticalSpan(mb, xMin, xMax, fillTop, yMax, fillPoint, tl, tr, br, bl);

                // Left specular highlight band
                AddVerticalSpan(mb, xMin, xMin + w * 0.38f, fillTop, yMax, fillPoint * 0.4f,
                    new Color(1f, 1f, 1f, 0.16f), new Color(1f, 1f, 1f, 0.02f),
                    new Color(1f, 1f, 1f, 0.02f), new Color(1f, 1f, 1f, 0.16f));

                // Leading horizontal meniscus edge at top of fill
                if (fillFraction < 0.992f)
                    mb.AddRectFilled(xMin, fillTop, xMax, fillTop + 1.8f, new Color(1f, 1f, 1f, 0.78f));
            }

            // 4b. Deferred Damage Segment (grey overlay on top end of current vertical HP)
            if (deferredFraction > 0.001f && fillFraction > 0.001f)
            {
                float shownDef = Mathf.Min(fillFraction, deferredFraction);
                float defTop = yMax - usableH * fillFraction;
                float defBot = yMax - usableH * (fillFraction - shownDef);
                if (defBot - defTop >= 1f)
                {
                    var dLeft = new Color(0.68f, 0.71f, 0.76f, 0.96f);
                    var dRight = new Color(0.38f, 0.41f, 0.47f, 0.96f);
                    float defPoint = fillFraction > 0.98f ? point : 0f;
                    AddVerticalSpan(mb, xMin, xMax, defTop, defBot, defPoint, dLeft, dRight, dRight, dLeft);
                    if (shownDef < fillFraction - 0.002f)
                        mb.AddLine(new Vector2(xMin, defBot), new Vector2(xMax, defBot), 1.4f, new Color(0.08f, 0.09f, 0.12f, 0.88f));
                }
            }

            // 5. Shield Barrier
            if (barrierFraction > 0.001f)
            {
                float bh = usableH * barrierFraction;
                float bTop = fillFraction + barrierFraction <= 1f ? (yMax - h - bh) : yMin;
                if (bh >= 1f)
                {
                    var bLeft = new Color(1f, 0.98f, 0.88f, 0.95f);
                    var bRight = new Color(0.86f, 0.76f, 0.50f, 0.92f);
                    AddVerticalSpan(mb, xMin, xMax, bTop, bTop + bh, 0f, bLeft, bRight, bRight, bLeft);
                }
            }

            // 6. Sculpted Outer Vertical Frame
            if (largeHudBar)
            {
                int tc = BuildVerticalOutline(xMin, xMax, yMin, yMax, point, trackPts);
                mb.AddClosedPolygonOutline(trackPts, tc, 2.4f, new Color(0f, 0f, 0f, 0.85f));
                mb.AddClosedPolygonOutline(trackPts, tc, 1.2f,
                    spec.Style == HudVisualStyle.Chaldea ? new Color(1f, 1f, 1f, 0.22f) : spec.FrameBorder);
            }

            // 7. Horizontal Health / Resource Ticks (bottom-up, batched into the single mesh flush)
            if (maxValue > 0f)
            {
                if (healthTicks)
                {
                    if (maxValue > 1.5f && maxValue <= 10f)
                    {
                        int pips = Mathf.RoundToInt(maxValue);
                        if (pips > 1)
                        {
                            var pipCol = new Color(0f, 0f, 0f, 0.78f);
                            for (int i = 1; i < pips; i++)
                            {
                                float y = yMax - (i / (float)pips) * usableH;
                                mb.AddLine(new Vector2(xMin, y), new Vector2(xMax, y), 1.3f, pipCol);
                            }
                        }
                    }
                    else
                    {
                        int count = Mathf.FloorToInt((maxValue - 1f) / 250f);
                        if (count > 0 && count < 60)
                        {
                            // Minor 250-HP ticks
                            float minorXEnd = xMin + w * 0.44f;
                            var minorCol = new Color(0f, 0f, 0f, 0.45f);
                            for (int i = 1; i <= count; i++)
                            {
                                if ((i & 3) == 0) continue;
                                float y = yMax - (i * 250f / maxValue) * usableH;
                                mb.AddLine(new Vector2(xMin, y), new Vector2(minorXEnd, y), 1f, minorCol);
                            }

                            // Major 1000-HP ticks
                            if (count >= 4)
                            {
                                float majorXEnd = xMin + w;
                                var majorCol = new Color(0f, 0f, 0f, 0.78f);
                                for (int i = 4; i <= count; i += 4)
                                {
                                    float y = yMax - (i * 250f / maxValue) * usableH;
                                    mb.AddLine(new Vector2(xMin, y), new Vector2(majorXEnd, y), 1.6f, majorCol);
                                }
                            }
                        }
                    }
                }
                else
                {
                    if (stepTick > 0f && maxValue / stepTick <= 24f && stepTick < maxValue - 0.01f)
                    {
                        var stepCol = new Color(0f, 0.04f, 0.08f, 0.54f);
                        float xEnd = xMin + w * 0.65f;
                        for (float v = stepTick; v < maxValue - 0.01f; v += stepTick)
                        {
                            float y = yMax - (v / maxValue) * usableH;
                            mb.AddLine(new Vector2(xMin, y), new Vector2(xEnd, y), 1f, stepCol);
                        }
                    }
                    AddVerticalThresholds(mb, xMin, xMax, yMax, usableH, t1, t2, t3);
                }
            }

            mb.Flush(ctx);
        }

        static void AddVerticalSpan(
            HudMeshBuilder mb,
            float x0, float x1, float y0, float y1,
            float topPoint,
            Color cTl, Color cTr, Color cBr, Color cBl)
        {
            if (y1 - y0 <= 0.4f) return;
            var tl = new Vector2(x0, y0);
            var tr = new Vector2(x1, y0);
            var br = new Vector2(x1, y1);
            var bl = new Vector2(x0, y1);
            mb.AddQuad(tl, tr, br, bl, cTl, cTr, cBr, cBl);

            if (topPoint > 0.5f)
            {
                Vector2 tip = new Vector2((x0 + x1) * 0.5f, y0 - topPoint);
                Color midT = Color.Lerp(cTl, cTr, 0.5f);
                mb.AddTriangle(tip, tr, tl, midT, cTr, cTl);
            }
        }

        static int BuildVerticalOutline(float x0, float x1, float y0, float y1, float topPoint, Vector2[] pts)
        {
            if (topPoint > 0.5f)
            {
                pts[0] = new Vector2((x0 + x1) * 0.5f, y0 - topPoint);
                pts[1] = new Vector2(x1, y0);
                pts[2] = new Vector2(x1, y1);
                pts[3] = new Vector2(x0, y1);
                pts[4] = new Vector2(x0, y0);
                return 5;
            }
            pts[0] = new Vector2(x0, y0);
            pts[1] = new Vector2(x1, y0);
            pts[2] = new Vector2(x1, y1);
            pts[3] = new Vector2(x0, y1);
            return 4;
        }

        void AddVerticalThresholds(HudMeshBuilder mb, float xMin, float xMax, float yMax, float usableH, float th1, float th2, float th3)
        {
            float limit = maxValue - 0.01f;
            bool b1 = th1 > 0f && th1 < limit;
            bool b2 = th2 > 0f && th2 < limit;
            bool b3 = th3 > 0f && th3 < limit;
            if (!b1 && !b2 && !b3) return;
            var col = new Color(1f, 0.9f, 0.45f, 0.94f);
            if (b1) { float y = yMax - (th1 / maxValue) * usableH; mb.AddLine(new Vector2(xMin, y), new Vector2(xMax, y), 1.7f, col); }
            if (b2) { float y = yMax - (th2 / maxValue) * usableH; mb.AddLine(new Vector2(xMin, y), new Vector2(xMax, y), 1.7f, col); }
            if (b3) { float y = yMax - (th3 / maxValue) * usableH; mb.AddLine(new Vector2(xMin, y), new Vector2(xMax, y), 1.7f, col); }
        }

        internal static void ComputeSculptedTrackBounds(
            float rectW, float rectH, HudVisualStyle style, bool compact,
            out float skew, out float point, out float xMin, out float xMax)
        {
            bool isBlade = HudStyleEngine.IsBlade(style);
            bool isGrimoire = style == HudVisualStyle.Grimoire;
            skew = !compact && isBlade ? Mathf.Min(8f, rectH * 0.34f) : 0f;
            point = !compact && isGrimoire ? Mathf.Min(7f, rectH * 0.30f) : 0f;
            xMin = 1f + skew * 0.5f;
            xMax = rectW - 1f - skew * 0.5f - point;
        }

        internal static void AddBarSpan(
            HudMeshBuilder mb,
            float x0, float x1, float y0, float y1,
            float skew, float rightPoint,
            Color cTl, Color cTr, Color cBr, Color cBl)
        {
            if (x1 - x0 <= 0.4f) return;
            var tl = new Vector2(x0 + skew * 0.5f, y0);
            var tr = new Vector2(x1 + skew * 0.5f, y0);
            var br = new Vector2(x1 - skew * 0.5f, y1);
            var bl = new Vector2(x0 - skew * 0.5f, y1);
            mb.AddQuad(tl, tr, br, bl, cTl, cTr, cBr, cBl);

            if (rightPoint > 0.5f)
            {
                Vector2 tip = new Vector2(x1 + rightPoint, (y0 + y1) * 0.5f);
                Color midR = Color.Lerp(cTr, cBr, 0.5f);
                mb.AddTriangle(tr, tip, br, cTr, midR, cBr);
            }
        }

        internal static int BuildTrackOutline(float x0, float x1, float y0, float y1, float skew, float rightPoint, Vector2[] pts)
        {
            if (rightPoint > 0.5f)
            {
                pts[0] = new Vector2(x0, y0);
                pts[1] = new Vector2(x1, y0);
                pts[2] = new Vector2(x1 + rightPoint, (y0 + y1) * 0.5f);
                pts[3] = new Vector2(x1, y1);
                pts[4] = new Vector2(x0, y1);
                return 5;
            }
            pts[0] = new Vector2(x0 + skew * 0.5f, y0);
            pts[1] = new Vector2(x1 + skew * 0.5f, y0);
            pts[2] = new Vector2(x1 - skew * 0.5f, y1);
            pts[3] = new Vector2(x0 - skew * 0.5f, y1);
            return 4;
        }

        void AddThresholds(HudMeshBuilder mb, float xMin, float usableW, float yMin, float yMax, float th1, float th2, float th3)
        {
            float limit = maxValue - 0.01f;
            bool b1 = th1 > 0f && th1 < limit;
            bool b2 = th2 > 0f && th2 < limit;
            bool b3 = th3 > 0f && th3 < limit;
            if (!b1 && !b2 && !b3) return;
            var col = new Color(1f, 0.9f, 0.45f, 0.94f);
            if (b1) { float x = xMin + (th1 / maxValue) * usableW; mb.AddLine(new Vector2(x, yMin), new Vector2(x, yMax), 1.7f, col); }
            if (b2) { float x = xMin + (th2 / maxValue) * usableW; mb.AddLine(new Vector2(x, yMin), new Vector2(x, yMax), 1.7f, col); }
            if (b3) { float x = xMin + (th3 / maxValue) * usableW; mb.AddLine(new Vector2(x, yMin), new Vector2(x, yMax), 1.7f, col); }
        }

        internal static void FillSolidRect(MeshGenerationContext ctx, Rect r, Color c)
        {
            ChamferFrame.DrawQuadGradient(
                ctx,
                new Vector2(r.xMin, r.yMin),
                new Vector2(r.xMax, r.yMin),
                new Vector2(r.xMax, r.yMax),
                new Vector2(r.xMin, r.yMax),
                c, c, c, c);
        }
    }

    /// <summary>
    /// Style-adaptive Command Seal pips: faceted diamond runes in Grimoire,
    /// steep slanted razor shards in Nocturne, and luminous telemetry capsules in Chaldea.
    /// </summary>
    internal sealed class SealPipsView : VisualElement
    {
        static readonly Color PipGlow = new Color(1f, 0.20f, 0.30f, 0.34f);
        static readonly Color InnerGemColor = new Color(1f, 0.92f, 0.90f, 0.85f);

        readonly Vector2[] pipPts = new Vector2[4];
        int filled;
        int total = 14;
        bool vertical;

        public SealPipsView()
        {
            pickingMode = PickingMode.Ignore;
            HudStyleEngine.RegisterPainted(this);
            generateVisualContent += Draw;
        }

        public void SetVertical(bool isVertical)
        {
            if (vertical == isVertical) return;
            vertical = isVertical;
            MarkDirtyRepaint();
        }

        public void SetSeals(int current, int max)
        {
            max = Mathf.Max(1, max);
            current = Mathf.Clamp(current, 0, max);
            if (filled == current && total == max) return;
            filled = current;
            total = max;
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext ctx)
        {
            var rect = contentRect;
            if (rect.width <= 4f || rect.height <= 4f || total <= 0) return;

            ref readonly var spec = ref HudStyleEngine.Current;
            var mb = HudMeshBuilder.Scratch;
            mb.Clear();

            if (vertical)
            {
                float vGap = total > 10 ? 2.5f : 3.5f;
                float vPipH = Mathf.Max(3f, (rect.height - 2f - vGap * (total - 1)) / total);
                float vPipW = Mathf.Max(4f, rect.width - 2f);
                float vx = rect.xMin + 1f;
                for (int i = 0; i < total; i++)
                {
                    float vy = rect.yMax - 1f - (i + 1) * vPipH - i * vGap;
                    bool lit = i < filled;
                    if (spec.Style == HudVisualStyle.Grimoire && vPipH >= 7f)
                    {
                        Vector2 top = new Vector2(vx + vPipW * 0.5f, vy);
                        Vector2 right = new Vector2(vx + vPipW, vy + vPipH * 0.5f);
                        Vector2 bot = new Vector2(vx + vPipW * 0.5f, vy + vPipH);
                        Vector2 left = new Vector2(vx, vy + vPipH * 0.5f);
                        if (lit)
                        {
                            mb.AddRectFilled(vx - 1f, vy - 1f, vx + vPipW + 1f, vy + vPipH + 1f, PipGlow);
                            mb.AddQuad(top, right, bot, left, spec.PipTop, spec.PipBottom, spec.PipBottom, spec.PipTop);
                        }
                        else
                        {
                            mb.AddQuad(top, right, bot, left, spec.EmptyTrack, spec.EmptyTrack, spec.EmptyTrack, spec.EmptyTrack);
                        }
                        pipPts[0] = top; pipPts[1] = right; pipPts[2] = bot; pipPts[3] = left;
                        mb.AddClosedPolygonOutline(pipPts, 4, 1f, lit ? spec.PipBorder : HudTheme.LineStrong);
                    }
                    else
                    {
                        float skew = HudStyleEngine.IsBlade(spec.Style) ? Mathf.Min(2.4f, vPipH * 0.25f) : 0f;
                        var tl = new Vector2(vx, vy + skew);
                        var tr = new Vector2(vx + vPipW, vy);
                        var br = new Vector2(vx + vPipW, vy + vPipH - skew);
                        var bl = new Vector2(vx, vy + vPipH);
                        if (lit)
                        {
                            mb.AddRectFilled(vx - 1f, vy - 1f, vx + vPipW + 1f, vy + vPipH + 1f, PipGlow);
                            mb.AddQuad(tl, tr, br, bl, spec.PipTop, spec.PipTop, spec.PipBottom, spec.PipBottom);
                        }
                        else
                        {
                            mb.AddQuad(tl, tr, br, bl, spec.EmptyTrack, spec.EmptyTrack, spec.EmptyTrack, spec.EmptyTrack);
                        }
                        pipPts[0] = tl; pipPts[1] = tr; pipPts[2] = br; pipPts[3] = bl;
                        mb.AddClosedPolygonOutline(pipPts, 4, 1f, lit ? spec.PipBorder : HudTheme.LineStrong);
                    }
                }
                mb.Flush(ctx);
                return;
            }

            float gap = total > 12 ? 2.5f : 3.5f;
            float pipW = Mathf.Max(3f, (rect.width - gap * (total - 1)) / total);
            float pipH = rect.height - 2f;
            float y = rect.yMin + 1f;

            for (int i = 0; i < total; i++)
            {
                float x = rect.xMin + i * (pipW + gap);
                bool lit = i < filled;

                if (spec.Style == HudVisualStyle.Grimoire && pipW >= 7f)
                {
                    // Faceted crimson Command Rune lozenge
                    Vector2 top = new Vector2(x + pipW * 0.5f, y);
                    Vector2 right = new Vector2(x + pipW, y + pipH * 0.5f);
                    Vector2 bot = new Vector2(x + pipW * 0.5f, y + pipH);
                    Vector2 left = new Vector2(x, y + pipH * 0.5f);

                    if (lit)
                    {
                        mb.AddRectFilled(x - 1f, y - 1f, x + pipW + 1f, y + pipH + 1f, PipGlow);
                        mb.AddQuad(top, right, bot, left, spec.PipTop, spec.PipBottom, spec.PipBottom, spec.PipTop);
                        mb.AddDiamond(new Vector2(x + pipW * 0.5f, y + pipH * 0.5f), Mathf.Min(pipW, pipH) * 0.22f, InnerGemColor);
                    }
                    else
                    {
                        mb.AddQuad(top, right, bot, left, spec.EmptyTrack, spec.EmptyTrack, spec.EmptyTrack, spec.EmptyTrack);
                    }

                    pipPts[0] = top; pipPts[1] = right; pipPts[2] = bot; pipPts[3] = left;
                    mb.AddClosedPolygonOutline(pipPts, 4, 1f, lit ? spec.PipBorder : HudTheme.LineStrong);
                }
                else
                {
                    float skew = HudStyleEngine.IsBlade(spec.Style) ? Mathf.Min(3.4f, pipW * 0.36f) : 0f;
                    var tl = new Vector2(x + skew, y);
                    var tr = new Vector2(x + pipW + skew, y);
                    var br = new Vector2(x + pipW - skew, y + pipH);
                    var bl = new Vector2(x - skew, y + pipH);

                    if (lit)
                    {
                        mb.AddRectFilled(x - 1f, y - 1f, x + pipW + 1f, y + pipH + 1f, PipGlow);
                        mb.AddQuad(tl, tr, br, bl, spec.PipTop, spec.PipTop, spec.PipBottom, spec.PipBottom);
                    }
                    else
                    {
                        mb.AddQuad(tl, tr, br, bl, spec.EmptyTrack, spec.EmptyTrack, spec.EmptyTrack, spec.EmptyTrack);
                    }

                    pipPts[0] = tl; pipPts[1] = tr; pipPts[2] = br; pipPts[3] = bl;
                    mb.AddClosedPolygonOutline(pipPts, 4, 1f, lit ? spec.PipBorder : HudTheme.LineStrong);
                }
            }

            mb.Flush(ctx);
        }
    }
}
