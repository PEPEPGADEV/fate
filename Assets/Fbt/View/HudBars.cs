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

        public void SetFill(float fraction, float trail = 0f, float reserve = 0f, float barrier = 0f)
        {
            fraction = Mathf.Clamp01(fraction);
            trail = Mathf.Clamp01(trail);
            reserve = Mathf.Clamp01(reserve);
            barrier = Mathf.Clamp01(barrier);
            if (Mathf.Abs(fillFraction - fraction) < 0.001f
                && Mathf.Abs(trailFraction - trail) < 0.001f
                && Mathf.Abs(reserveFraction - reserve) < 0.001f
                && Mathf.Abs(barrierFraction - barrier) < 0.001f)
                return;
            fillFraction = fraction;
            trailFraction = trail;
            reserveFraction = reserve;
            barrierFraction = barrier;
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

        void Draw(MeshGenerationContext ctx)
        {
            var rect = contentRect;
            if (vertical)
            {
                DrawVertical(ctx, rect);
                return;
            }
            if (rect.width <= 4f || rect.height <= 2f) return;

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

            // 1. Sculpted Empty Well
            Color wellTop = HudTheme.Darken(spec.EmptyTrack, 0.28f);
            Color wellBot = HudTheme.Lighten(spec.EmptyTrack, 0.05f);
            DrawBarSpan(ctx, xMin, xMin + usableW, yMin, yMax, skew, point, wellTop, wellTop, wellBot, wellBot);

            // 2. Reserve Segment
            if (reserveFraction > 0.001f)
            {
                float rw = usableW * reserveFraction;
                DrawBarSpan(ctx, xMin, xMin + rw, yMin, yMax, skew, reserveFraction > 0.98f ? point : 0f,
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
                DrawBarSpan(ctx, xMin, xMin + tw, yMin, yMax, skew, trailFraction > 0.98f ? point : 0f,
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

                DrawBarSpan(ctx, xMin, xMin + w, yMin, yMax, skew, fillPoint, tl, tr, br, bl);

                // Top specular band
                DrawBarSpan(ctx, xMin, xMin + w, yMin, yMin + h * 0.38f, skew * 0.38f, fillPoint * 0.4f,
                    new Color(1f, 1f, 1f, 0.14f), new Color(1f, 1f, 1f, 0.14f),
                    new Color(1f, 1f, 1f, 0.02f), new Color(1f, 1f, 1f, 0.02f));

                // Leading meniscus edge
                if (fillFraction < 0.992f)
                {
                    float edgeX = xMin + w;
                    ChamferFrame.DrawQuadGradient(ctx,
                        new Vector2(edgeX - 1.8f + skew * 0.5f, yMin),
                        new Vector2(edgeX + skew * 0.5f, yMin),
                        new Vector2(edgeX - skew * 0.5f, yMax),
                        new Vector2(edgeX - 1.8f - skew * 0.5f, yMax),
                        new Color(1f, 1f, 1f, 0.72f), new Color(1f, 1f, 1f, 0.72f),
                        new Color(1f, 1f, 1f, 0.72f), new Color(1f, 1f, 1f, 0.72f));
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
                    DrawBarSpan(ctx, bx, bx + bw, yMin, yMax, skew, 0f, bTop, bTop, bBot, bBot);
                }
            }

            var p = ctx.painter2D;
            // 6. Sculpted Outer Blade Frame
            if (largeHudBar)
            {
                int tc = BuildTrackOutline(xMin, xMax, yMin, yMax, skew, point, trackPts);
                p.lineJoin = LineJoin.Miter;
                p.strokeColor = new Color(0f, 0f, 0f, 0.85f);
                p.lineWidth = 2.4f;
                StrokeClosed(p, trackPts, tc);

                p.strokeColor = spec.Style == HudVisualStyle.Chaldea
                    ? new Color(1f, 1f, 1f, 0.20f)
                    : spec.FrameBorder;
                p.lineWidth = 1.2f;
                StrokeClosed(p, trackPts, tc);
            }

            // 7. Health / Resource Ticks (batched by stroke style)
            if (maxValue <= 0f) return;
            float tickSlant = isBlade && h >= 10f ? skew * 0.85f : 0f;
            float halfSlant = tickSlant * 0.5f;

            if (healthTicks)
            {
                if (maxValue > 1.5f && maxValue <= 10f)
                {
                    int pips = Mathf.RoundToInt(maxValue);
                    if (pips > 1)
                    {
                        p.strokeColor = new Color(0f, 0f, 0f, 0.78f);
                        p.lineWidth = 1.3f;
                        p.BeginPath();
                        for (int i = 1; i < pips; i++)
                        {
                            float x = xMin + (i / (float)pips) * usableW;
                            p.MoveTo(new Vector2(x + halfSlant, yMin));
                            p.LineTo(new Vector2(x - halfSlant, yMax));
                        }
                        p.Stroke();
                    }
                }
                else
                {
                    int count = Mathf.FloorToInt((maxValue - 1f) / 250f);
                    if (count > 0 && count < 60)
                    {
                        // Minor 250-HP ticks (1 batched stroke; i=1 is always minor since count >= 1)
                        float minorYEnd = yMin + h * 0.44f;
                        p.strokeColor = new Color(0f, 0f, 0f, 0.45f);
                        p.lineWidth = 1f;
                        p.BeginPath();
                        for (int i = 1; i <= count; i++)
                        {
                            if ((i & 3) == 0) continue;
                            float x = xMin + (i * 250f / maxValue) * usableW;
                            p.MoveTo(new Vector2(x + halfSlant, yMin));
                            p.LineTo(new Vector2(x, minorYEnd));
                        }
                        p.Stroke();

                        // Major 1000-HP ticks (1 batched stroke)
                        if (count >= 4)
                        {
                            float majorYEnd = yMin + h;
                            p.strokeColor = new Color(0f, 0f, 0f, 0.78f);
                            p.lineWidth = 1.6f;
                            p.BeginPath();
                            for (int i = 4; i <= count; i += 4)
                            {
                                float x = xMin + (i * 250f / maxValue) * usableW;
                                p.MoveTo(new Vector2(x + halfSlant, yMin));
                                p.LineTo(new Vector2(x - halfSlant, majorYEnd));
                            }
                            p.Stroke();
                        }
                    }
                }
            }
            else
            {
                if (stepTick > 0f && maxValue / stepTick <= 24f && stepTick < maxValue - 0.01f)
                {
                    p.strokeColor = new Color(0f, 0.04f, 0.08f, 0.54f);
                    p.lineWidth = 1f;
                    float yStart = yMin + h * 0.35f;
                    p.BeginPath();
                    for (float v = stepTick; v < maxValue - 0.01f; v += stepTick)
                    {
                        float x = xMin + (v / maxValue) * usableW;
                        p.MoveTo(new Vector2(x, yStart));
                        p.LineTo(new Vector2(x, yMax));
                    }
                    p.Stroke();
                }
                DrawThresholds(p, xMin, usableW, yMin, yMax, t1, t2, t3);
            }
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

            // 1. Sculpted Empty Well
            Color wellLeft = HudTheme.Darken(spec.EmptyTrack, 0.28f);
            Color wellRight = HudTheme.Lighten(spec.EmptyTrack, 0.05f);
            DrawVerticalSpan(ctx, xMin, xMax, yMin, yMax, point, wellLeft, wellRight, wellRight, wellLeft);

            // 2. Reserve Segment (bottom-up)
            if (reserveFraction > 0.001f)
            {
                float rh = usableH * reserveFraction;
                DrawVerticalSpan(ctx, xMin, xMax, yMax - rh, yMax, reserveFraction > 0.98f ? point : 0f,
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
                DrawVerticalSpan(ctx, xMin, xMax, yMax - th, yMax, trailFraction > 0.98f ? point : 0f,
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

                DrawVerticalSpan(ctx, xMin, xMax, fillTop, yMax, fillPoint, tl, tr, br, bl);

                // Left specular highlight band
                DrawVerticalSpan(ctx, xMin, xMin + w * 0.38f, fillTop, yMax, fillPoint * 0.4f,
                    new Color(1f, 1f, 1f, 0.16f), new Color(1f, 1f, 1f, 0.02f),
                    new Color(1f, 1f, 1f, 0.02f), new Color(1f, 1f, 1f, 0.16f));

                // Leading horizontal meniscus edge at top of fill
                if (fillFraction < 0.992f)
                {
                    ChamferFrame.DrawQuadGradient(ctx,
                        new Vector2(xMin, fillTop),
                        new Vector2(xMax, fillTop),
                        new Vector2(xMax, fillTop + 1.8f),
                        new Vector2(xMin, fillTop + 1.8f),
                        new Color(1f, 1f, 1f, 0.78f), new Color(1f, 1f, 1f, 0.78f),
                        new Color(1f, 1f, 1f, 0.78f), new Color(1f, 1f, 1f, 0.78f));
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
                    DrawVerticalSpan(ctx, xMin, xMax, bTop, bTop + bh, 0f, bLeft, bRight, bRight, bLeft);
                }
            }

            var p = ctx.painter2D;
            // 6. Sculpted Outer Vertical Frame
            if (largeHudBar)
            {
                int tc = BuildVerticalOutline(xMin, xMax, yMin, yMax, point, trackPts);
                p.lineJoin = LineJoin.Miter;
                p.strokeColor = new Color(0f, 0f, 0f, 0.85f);
                p.lineWidth = 2.4f;
                StrokeClosed(p, trackPts, tc);

                p.strokeColor = spec.Style == HudVisualStyle.Chaldea
                    ? new Color(1f, 1f, 1f, 0.22f)
                    : spec.FrameBorder;
                p.lineWidth = 1.2f;
                StrokeClosed(p, trackPts, tc);
            }

            // 7. Horizontal Health / Resource Ticks (bottom-up, batched by stroke style)
            if (maxValue <= 0f) return;
            if (healthTicks)
            {
                if (maxValue > 1.5f && maxValue <= 10f)
                {
                    int pips = Mathf.RoundToInt(maxValue);
                    if (pips > 1)
                    {
                        p.strokeColor = new Color(0f, 0f, 0f, 0.78f);
                        p.lineWidth = 1.3f;
                        p.BeginPath();
                        for (int i = 1; i < pips; i++)
                        {
                            float y = yMax - (i / (float)pips) * usableH;
                            p.MoveTo(new Vector2(xMin, y));
                            p.LineTo(new Vector2(xMax, y));
                        }
                        p.Stroke();
                    }
                }
                else
                {
                    int count = Mathf.FloorToInt((maxValue - 1f) / 250f);
                    if (count > 0 && count < 60)
                    {
                        // Minor 250-HP ticks (1 batched stroke)
                        float minorXEnd = xMin + w * 0.44f;
                        p.strokeColor = new Color(0f, 0f, 0f, 0.45f);
                        p.lineWidth = 1f;
                        p.BeginPath();
                        for (int i = 1; i <= count; i++)
                        {
                            if ((i & 3) == 0) continue;
                            float y = yMax - (i * 250f / maxValue) * usableH;
                            p.MoveTo(new Vector2(xMin, y));
                            p.LineTo(new Vector2(minorXEnd, y));
                        }
                        p.Stroke();

                        // Major 1000-HP ticks (1 batched stroke)
                        if (count >= 4)
                        {
                            float majorXEnd = xMin + w;
                            p.strokeColor = new Color(0f, 0f, 0f, 0.78f);
                            p.lineWidth = 1.6f;
                            p.BeginPath();
                            for (int i = 4; i <= count; i += 4)
                            {
                                float y = yMax - (i * 250f / maxValue) * usableH;
                                p.MoveTo(new Vector2(xMin, y));
                                p.LineTo(new Vector2(majorXEnd, y));
                            }
                            p.Stroke();
                        }
                    }
                }
            }
            else
            {
                if (stepTick > 0f && maxValue / stepTick <= 24f && stepTick < maxValue - 0.01f)
                {
                    p.strokeColor = new Color(0f, 0.04f, 0.08f, 0.54f);
                    p.lineWidth = 1f;
                    float xEnd = xMin + w * 0.65f;
                    p.BeginPath();
                    for (float v = stepTick; v < maxValue - 0.01f; v += stepTick)
                    {
                        float y = yMax - (v / maxValue) * usableH;
                        p.MoveTo(new Vector2(xMin, y));
                        p.LineTo(new Vector2(xEnd, y));
                    }
                    p.Stroke();
                }
                DrawVerticalThresholds(p, xMin, xMax, yMax, usableH, t1, t2, t3);
            }
        }

        static void DrawVerticalSpan(
            MeshGenerationContext ctx,
            float x0, float x1, float y0, float y1,
            float topPoint,
            Color cTl, Color cTr, Color cBr, Color cBl)
        {
            if (y1 - y0 <= 0.4f) return;
            var tl = new Vector2(x0, y0);
            var tr = new Vector2(x1, y0);
            var br = new Vector2(x1, y1);
            var bl = new Vector2(x0, y1);
            ChamferFrame.DrawQuadGradient(ctx, tl, tr, br, bl, cTl, cTr, cBr, cBl);

            if (topPoint > 0.5f)
            {
                Vector2 tip = new Vector2((x0 + x1) * 0.5f, y0 - topPoint);
                Color midT = Color.Lerp(cTl, cTr, 0.5f);
                ChamferFrame.DrawQuadGradient(ctx, tip, tip, tr, tl, midT, midT, cTr, cTl);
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

        void DrawVerticalThresholds(Painter2D p, float xMin, float xMax, float yMax, float usableH, float th1, float th2, float th3)
        {
            float limit = maxValue - 0.01f;
            bool b1 = th1 > 0f && th1 < limit;
            bool b2 = th2 > 0f && th2 < limit;
            bool b3 = th3 > 0f && th3 < limit;
            if (!b1 && !b2 && !b3) return;
            p.strokeColor = new Color(1f, 0.9f, 0.45f, 0.94f);
            p.lineWidth = 1.7f;
            p.BeginPath();
            if (b1) { float y = yMax - (th1 / maxValue) * usableH; p.MoveTo(new Vector2(xMin, y)); p.LineTo(new Vector2(xMax, y)); }
            if (b2) { float y = yMax - (th2 / maxValue) * usableH; p.MoveTo(new Vector2(xMin, y)); p.LineTo(new Vector2(xMax, y)); }
            if (b3) { float y = yMax - (th3 / maxValue) * usableH; p.MoveTo(new Vector2(xMin, y)); p.LineTo(new Vector2(xMax, y)); }
            p.Stroke();
        }

        static void DrawBarSpan(
            MeshGenerationContext ctx,
            float x0, float x1, float y0, float y1,
            float skew, float rightPoint,
            Color cTl, Color cTr, Color cBr, Color cBl)
        {
            if (x1 - x0 <= 0.4f) return;
            var tl = new Vector2(x0 + skew * 0.5f, y0);
            var tr = new Vector2(x1 + skew * 0.5f, y0);
            var br = new Vector2(x1 - skew * 0.5f, y1);
            var bl = new Vector2(x0 - skew * 0.5f, y1);
            ChamferFrame.DrawQuadGradient(ctx, tl, tr, br, bl, cTl, cTr, cBr, cBl);

            if (rightPoint > 0.5f)
            {
                Vector2 tip = new Vector2(x1 + rightPoint, (y0 + y1) * 0.5f);
                Color midR = Color.Lerp(cTr, cBr, 0.5f);
                ChamferFrame.DrawQuadGradient(ctx, tr, tip, tip, br, cTr, midR, midR, cBr);
            }
        }

        static int BuildTrackOutline(float x0, float x1, float y0, float y1, float skew, float rightPoint, Vector2[] pts)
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

        static void StrokeClosed(Painter2D p, Vector2[] pts, int count)
        {
            p.BeginPath();
            p.MoveTo(pts[0]);
            for (int i = 1; i < count; i++) p.LineTo(pts[i]);
            p.ClosePath();
            p.Stroke();
        }

        void DrawThresholds(Painter2D p, float xMin, float usableW, float yMin, float yMax, float th1, float th2, float th3)
        {
            float limit = maxValue - 0.01f;
            bool b1 = th1 > 0f && th1 < limit;
            bool b2 = th2 > 0f && th2 < limit;
            bool b3 = th3 > 0f && th3 < limit;
            if (!b1 && !b2 && !b3) return;
            p.strokeColor = new Color(1f, 0.9f, 0.45f, 0.94f);
            p.lineWidth = 1.7f;
            p.BeginPath();
            if (b1) { float x = xMin + (th1 / maxValue) * usableW; p.MoveTo(new Vector2(x, yMin)); p.LineTo(new Vector2(x, yMax)); }
            if (b2) { float x = xMin + (th2 / maxValue) * usableW; p.MoveTo(new Vector2(x, yMin)); p.LineTo(new Vector2(x, yMax)); }
            if (b3) { float x = xMin + (th3 / maxValue) * usableW; p.MoveTo(new Vector2(x, yMin)); p.LineTo(new Vector2(x, yMax)); }
            p.Stroke();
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
            var p = ctx.painter2D;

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
                            GradientBar.FillSolidRect(ctx, new Rect(vx - 1f, vy - 1f, vPipW + 2f, vPipH + 2f), PipGlow);
                            ChamferFrame.DrawQuadGradient(ctx, top, right, bot, left, spec.PipTop, spec.PipBottom, spec.PipBottom, spec.PipTop);
                        }
                        else
                        {
                            ChamferFrame.DrawQuadGradient(ctx, top, right, bot, left, spec.EmptyTrack, spec.EmptyTrack, spec.EmptyTrack, spec.EmptyTrack);
                        }
                        p.strokeColor = lit ? spec.PipBorder : HudTheme.LineStrong;
                        p.lineWidth = 1f;
                        p.BeginPath();
                        p.MoveTo(top); p.LineTo(right); p.LineTo(bot); p.LineTo(left); p.ClosePath();
                        p.Stroke();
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
                            GradientBar.FillSolidRect(ctx, new Rect(vx - 1f, vy - 1f, vPipW + 2f, vPipH + 2f), PipGlow);
                            ChamferFrame.DrawQuadGradient(ctx, tl, tr, br, bl, spec.PipTop, spec.PipTop, spec.PipBottom, spec.PipBottom);
                        }
                        else
                        {
                            ChamferFrame.DrawQuadGradient(ctx, tl, tr, br, bl, spec.EmptyTrack, spec.EmptyTrack, spec.EmptyTrack, spec.EmptyTrack);
                        }
                        p.strokeColor = lit ? spec.PipBorder : HudTheme.LineStrong;
                        p.lineWidth = 1f;
                        p.BeginPath();
                        p.MoveTo(tl); p.LineTo(tr); p.LineTo(br); p.LineTo(bl); p.ClosePath();
                        p.Stroke();
                    }
                }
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
                        GradientBar.FillSolidRect(ctx, new Rect(x - 1f, y - 1f, pipW + 2f, pipH + 2f), PipGlow);
                        ChamferFrame.DrawQuadGradient(ctx, top, right, bot, left, spec.PipTop, spec.PipBottom, spec.PipBottom, spec.PipTop);
                        OrnamentDivider.DrawDiamond(p, new Vector2(x + pipW * 0.5f, y + pipH * 0.5f), Mathf.Min(pipW, pipH) * 0.22f, new Color(1f, 0.92f, 0.90f, 0.85f), fill: true);
                    }
                    else
                    {
                        ChamferFrame.DrawQuadGradient(ctx, top, right, bot, left, spec.EmptyTrack, spec.EmptyTrack, spec.EmptyTrack, spec.EmptyTrack);
                    }

                    p.strokeColor = lit ? spec.PipBorder : HudTheme.LineStrong;
                    p.lineWidth = 1f;
                    p.BeginPath();
                    p.MoveTo(top); p.LineTo(right); p.LineTo(bot); p.LineTo(left); p.ClosePath();
                    p.Stroke();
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
                        GradientBar.FillSolidRect(ctx, new Rect(x - 1f, y - 1f, pipW + 2f, pipH + 2f), PipGlow);
                        ChamferFrame.DrawQuadGradient(ctx, tl, tr, br, bl, spec.PipTop, spec.PipTop, spec.PipBottom, spec.PipBottom);
                    }
                    else
                    {
                        ChamferFrame.DrawQuadGradient(ctx, tl, tr, br, bl, spec.EmptyTrack, spec.EmptyTrack, spec.EmptyTrack, spec.EmptyTrack);
                    }

                    p.strokeColor = lit ? spec.PipBorder : HudTheme.LineStrong;
                    p.lineWidth = 1f;
                    p.BeginPath();
                    p.MoveTo(tl); p.LineTo(tr); p.LineTo(br); p.LineTo(bl); p.ClosePath();
                    p.Stroke();
                }
            }
        }
    }
}
