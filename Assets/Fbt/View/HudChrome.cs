using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Shared HUD projection, timeline-unit resolution, and UI Toolkit layout micro-builders.
    /// </summary>
    internal static class HudChrome
    {
        public static Unit ResolveDrawnUnit(Simulation world, Simulation remote, Unit own, Unit predicted, out Simulation drawnSim)
        {
            if (predicted == null)
            {
                drawnSim = world;
                return null;
            }
            bool isOwn = own != null && (predicted.Id == own.Id || (world != null && world.GetHero(predicted)?.Id == own.Id));
            drawnSim = isOwn ? world : (remote ?? world);
            return isOwn ? predicted : (remote?.GetUnit(predicted.Id) ?? predicted);
        }

        public static bool TryWorldToPanel(IPanel panel, Camera cam, Vector3 worldPos, out Vector2 panelPoint)
        {
            if (panel == null || cam == null)
            {
                panelPoint = default;
                return false;
            }
            var screen = cam.WorldToScreenPoint(worldPos);
            if (screen.z <= 0f)
            {
                panelPoint = default;
                return false;
            }
            panelPoint = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screen.x, Screen.height - screen.y));
            return true;
        }

        public static bool TryWorldToLocal(VisualElement target, Camera cam, Vector3 worldPos, out Vector2 localPoint)
        {
            if (target?.panel == null || !TryWorldToPanel(target.panel, cam, worldPos, out var panelPt))
            {
                localPoint = default;
                return false;
            }
            localPoint = target.WorldToLocal(panelPt);
            return true;
        }

        public static VisualElement Row()
        {
            var el = new VisualElement { pickingMode = PickingMode.Ignore };
            el.style.flexDirection = FlexDirection.Row;
            el.style.alignItems = Align.Center;
            return el;
        }

        public static void Pad(VisualElement el, float v, float h)
        {
            el.style.paddingTop = el.style.paddingBottom = v;
            el.style.paddingLeft = el.style.paddingRight = h;
        }

        public static void BorderColor(VisualElement el, Color c) =>
            el.style.borderTopColor = el.style.borderBottomColor = el.style.borderLeftColor = el.style.borderRightColor = c;

        public static void Radius(VisualElement el, float r) =>
            el.style.borderTopLeftRadius = el.style.borderBottomLeftRadius = el.style.borderTopRightRadius = el.style.borderBottomRightRadius = r;

        public static void Border(VisualElement el, float w, Color c, float r = 0f)
        {
            el.style.borderTopWidth = el.style.borderBottomWidth = el.style.borderLeftWidth = el.style.borderRightWidth = w;
            BorderColor(el, c);
            if (r > 0f) Radius(el, r);
        }

        public static T StyleBox<T>(T el, float padV, float padH, Color bg, Color border, float radius) where T : VisualElement
        {
            Pad(el, padV, padH);
            el.style.backgroundColor = bg;
            Border(el, 1f, border, radius);
            return el;
        }

        public static Label AddLabel(VisualElement parent, string text, float size, Color color, bool bold = false, bool center = false, float spacing = 0f)
        {
            var lbl = new Label(text) { pickingMode = PickingMode.Ignore };
            lbl.style.fontSize = size;
            lbl.style.color = color;
            lbl.style.marginLeft = lbl.style.marginRight = lbl.style.marginTop = lbl.style.marginBottom = 0f;
            lbl.style.paddingLeft = lbl.style.paddingRight = lbl.style.paddingTop = lbl.style.paddingBottom = 0f;
            if (bold) lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            if (center) lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            if (spacing > 0f) lbl.style.letterSpacing = spacing;
            parent.Add(lbl);
            return lbl;
        }
    }

    /// <summary>
    /// Shared visual tokens matching the fate-standalone HUD theme (UiKit palette).
    /// </summary>
    internal static class HudTheme
    {
        public static readonly Color Ground = Hex(0x0E1016);
        public static readonly Color PanelColor = Hex(0x12151C);
        public static readonly Color PanelSoft = Hex(0x171A22);
        public static readonly Color Slot = Hex(0x232838);
        public static readonly Color SlotEmpty = Hex(0x161921);
        public static readonly Color Ink = Hex(0x0B0D12);

        public static readonly Color FrameTop = Hex(0x1D2538);
        public static readonly Color FrameBottom = Hex(0x0B0E16);
        public static readonly Color FrameEdge = Hex(0x7C6530);

        public static readonly Color Line = Hex(0x2B303C);
        public static readonly Color LineStrong = Hex(0x3A4152);

        public static readonly Color Text = Hex(0xF4F1EA);
        public static readonly Color Muted = Hex(0xA7AEBD);
        public static readonly Color Steel = Hex(0xC3CAD8);

        public static readonly Color Gold = Hex(0xF5C95C);
        public static readonly Color GoldBright = Hex(0xFFE28F);
        public static readonly Color GoldDark = Hex(0x33290F);
        public static readonly Color GoldLine = Hex(0x8A6F2C);

        public static readonly Color Crimson = Hex(0xE8404B);
        public static readonly Color CrimsonSoft = Hex(0xFF8E88);
        public static readonly Color CrimsonDark = Hex(0x3A1418);
        public static readonly Color CrimsonLine = Hex(0xB8434A);
        public static readonly Color Enemy = Hex(0xD9534F);

        public static readonly Color Health = Hex(0x5FDC70);
        public static readonly Color HealthFill = Hex(0x36B24A);
        public static readonly Color Mana = Hex(0x4FA3FF);
        public static readonly Color ManaSoft = Hex(0xA9D2FF);
        public static readonly Color ManaDark = Hex(0x13264A);
        public static readonly Color ManaFill = Hex(0x2F7DE0);

        public static readonly Color OverchargeFill = Hex(0xE0A82E);
        public static readonly Color ShinFill = Hex(0xDDA028);
        public static readonly Color ShinActiveFill = Hex(0xFF9E1B);
        public static readonly Color ComboFill = Hex(0x9E56E8);
        public static readonly Color SealsFill = Hex(0xD83E4A);
        public static readonly Color HarmonyFill = Hex(0x2EB89A);
        public static readonly Color DestructionFill = Hex(0xD94238);
        public static readonly Color LowHealthFill = Hex(0xC83A36);

        public static Color Hex(int rgb, float alpha = 1f) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, alpha);

        public static Color Lighten(Color c, float amount) =>
            new Color(Mathf.Lerp(c.r, 1f, amount), Mathf.Lerp(c.g, 1f, amount), Mathf.Lerp(c.b, 1f, amount), c.a);

        public static Color Darken(Color c, float amount) =>
            new Color(c.r * (1f - amount), c.g * (1f - amount), c.b * (1f - amount), c.a);
    }

    /// <summary>
    /// Procedural chamfered octagonal panel chrome ported from fate-standalone UiFrame:
    /// drop shadow, vertical gradient fill, top specular sheen, double outline, and optional corner accents.
    /// </summary>
    internal sealed class ChamferFrame : VisualElement
    {
        readonly Vector2[] octPts = new Vector2[8];
        Color topColor;
        Color bottomColor;
        Color borderColor;
        Color accentColor;
        float cut;
        float shadow;
        float sheen;

        public ChamferFrame(
            float cut = 9f,
            Color? border = null,
            Color? accent = null,
            float shadow = 5f,
            float sheen = 0.07f,
            Color? top = null,
            Color? bottom = null)
        {
            this.cut = cut;
            borderColor = border ?? HudTheme.FrameEdge;
            accentColor = accent ?? Color.clear;
            this.shadow = shadow;
            this.sheen = sheen;
            topColor = top ?? HudTheme.FrameTop;
            bottomColor = bottom ?? HudTheme.FrameBottom;

            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0f;
            style.right = 0f;
            style.top = 0f;
            style.bottom = 0f;
            generateVisualContent += Draw;
        }

        public static ChamferFrame Attach(
            VisualElement host,
            float cut = 9f,
            Color? border = null,
            Color? accent = null,
            float shadow = 5f,
            float sheen = 0.07f)
        {
            if (host == null) return null;
            var frame = new ChamferFrame(cut, border, accent, shadow, sheen);
            host.Insert(0, frame);
            return frame;
        }

        public void SetColors(Color border, Color accent)
        {
            if (borderColor == border && accentColor == accent) return;
            borderColor = border;
            accentColor = accent;
            MarkDirtyRepaint();
        }

        static void BuildOctagon(Rect rect, float cutValue, float inset, Vector2[] pts)
        {
            float x0 = rect.xMin + inset;
            float y0 = rect.yMin + inset;
            float x1 = rect.xMax - inset;
            float y1 = rect.yMax - inset;
            float w = Mathf.Max(0f, x1 - x0);
            float h = Mathf.Max(0f, y1 - y0);
            float c = Mathf.Min(Mathf.Max(cutValue - inset * 0.4f, 0f), Mathf.Min(w, h) * 0.5f);
            pts[0] = new Vector2(x0 + c, y0);
            pts[1] = new Vector2(x1 - c, y0);
            pts[2] = new Vector2(x1, y0 + c);
            pts[3] = new Vector2(x1, y1 - c);
            pts[4] = new Vector2(x1 - c, y1);
            pts[5] = new Vector2(x0 + c, y1);
            pts[6] = new Vector2(x0, y1 - c);
            pts[7] = new Vector2(x0, y0 + c);
        }

        void Draw(MeshGenerationContext ctx)
        {
            var rect = contentRect;
            if (rect.width <= 2f || rect.height <= 2f) return;

            var pts = octPts;

            // 1. Soft drop shadow polygon.
            if (shadow > 0f)
            {
                BuildOctagon(rect, cut, -shadow * 0.5f, pts);
                var shift = new Vector2(0f, shadow * 0.6f);
                for (int i = 0; i < 8; i++) pts[i] += shift;
                DrawSolidOctagon(ctx, pts, new Color(0f, 0f, 0f, 0.32f));
            }

            // 2. Vertical linear gradient fill (8-vertex fan around center).
            BuildOctagon(rect, cut, 0f, pts);
            DrawGradientOctagon(ctx, rect, pts, topColor, bottomColor);

            // 3. Top gloss sheen trapezoid.
            if (sheen > 0f && rect.height > 6f)
            {
                float glossH = Mathf.Min(rect.height * 0.45f, 26f);
                float c = Mathf.Min(cut, rect.width * 0.4f);
                DrawQuadGradient(
                    ctx,
                    new Vector2(rect.xMin + c, rect.yMin + 1f),
                    new Vector2(rect.xMax - c, rect.yMin + 1f),
                    new Vector2(rect.xMax - 1f, rect.yMin + glossH),
                    new Vector2(rect.xMin + 1f, rect.yMin + glossH),
                    new Color(1f, 1f, 1f, sheen),
                    new Color(1f, 1f, 1f, sheen),
                    new Color(1f, 1f, 1f, 0f),
                    new Color(1f, 1f, 1f, 0f));
            }

            // 4. Double outline: outer black + inner metallic edge.
            var p = ctx.painter2D;
            StrokeClosed(p, pts, new Color(0f, 0f, 0f, 0.85f), 3.0f);
            StrokeClosed(p, pts, borderColor, 1.4f);

            // 5. Optional 4 corner accents hugging the top/bottom chamfer shoulders.
            if (accentColor.a > 0.001f)
            {
                float arm = Mathf.Max(cut, 6f) + 8f;
                p.strokeColor = accentColor;
                p.lineWidth = 2.0f;
                p.lineCap = LineCap.Butt;
                p.lineJoin = LineJoin.Miter;
                DrawCornerAccent(p, pts[7], pts[0], pts[1], arm);
                DrawCornerAccent(p, pts[0], pts[1], pts[2], arm);
                DrawCornerAccent(p, pts[3], pts[4], pts[5], arm);
                DrawCornerAccent(p, pts[4], pts[5], pts[6], arm);
            }
        }

        static void StrokeClosed(Painter2D p, Vector2[] pts, Color color, float width)
        {
            p.strokeColor = color;
            p.lineWidth = width;
            p.lineJoin = LineJoin.Miter;
            p.BeginPath();
            p.MoveTo(pts[0]);
            for (int i = 1; i < pts.Length; i++) p.LineTo(pts[i]);
            p.ClosePath();
            p.Stroke();
        }

        static void DrawCornerAccent(Painter2D p, Vector2 prev, Vector2 corner, Vector2 next, float arm)
        {
            Vector2 d1 = prev - corner;
            Vector2 d2 = next - corner;
            float l1 = d1.magnitude;
            float l2 = d2.magnitude;
            if (l1 < 0.5f || l2 < 0.5f) return;
            Vector2 a = corner + d1 * (Mathf.Min(arm, l1) / l1);
            Vector2 b = corner + d2 * (Mathf.Min(arm, l2) / l2);
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(corner);
            p.LineTo(b);
            p.Stroke();
        }

        static void DrawSolidOctagon(MeshGenerationContext ctx, Vector2[] pts, Color color)
        {
            var mesh = ctx.Allocate(9, 24);
            var c32 = (Color32)color;
            Vector2 center = Vector2.zero;
            for (int i = 0; i < 8; i++) center += pts[i];
            center *= 0.125f;

            mesh.SetNextVertex(new Vertex { position = new Vector3(center.x, center.y, Vertex.nearZ), tint = c32 });
            for (int i = 0; i < 8; i++)
                mesh.SetNextVertex(new Vertex { position = new Vector3(pts[i].x, pts[i].y, Vertex.nearZ), tint = c32 });

            for (ushort i = 0; i < 8; i++)
            {
                mesh.SetNextIndex(0);
                mesh.SetNextIndex((ushort)(i + 1));
                mesh.SetNextIndex((ushort)(((i + 1) % 8) + 1));
            }
        }

        static void DrawGradientOctagon(MeshGenerationContext ctx, Rect rect, Vector2[] pts, Color top, Color bottom)
        {
            var mesh = ctx.Allocate(9, 24);
            float invH = 1f / Mathf.Max(rect.height, 0.001f);
            Vector2 center = rect.center;
            Color mid = Color.Lerp(top, bottom, Mathf.Clamp01((center.y - rect.yMin) * invH));

            mesh.SetNextVertex(new Vertex { position = new Vector3(center.x, center.y, Vertex.nearZ), tint = (Color32)mid });
            for (int i = 0; i < 8; i++)
            {
                float t = Mathf.Clamp01((pts[i].y - rect.yMin) * invH);
                mesh.SetNextVertex(new Vertex { position = new Vector3(pts[i].x, pts[i].y, Vertex.nearZ), tint = (Color32)Color.Lerp(top, bottom, t) });
            }

            for (ushort i = 0; i < 8; i++)
            {
                mesh.SetNextIndex(0);
                mesh.SetNextIndex((ushort)(i + 1));
                mesh.SetNextIndex((ushort)(((i + 1) % 8) + 1));
            }
        }

        internal static void DrawQuadGradient(
            MeshGenerationContext ctx,
            Vector2 tl, Vector2 tr, Vector2 br, Vector2 bl,
            Color cTl, Color cTr, Color cBr, Color cBl)
        {
            var mesh = ctx.Allocate(4, 6);
            mesh.SetNextVertex(new Vertex { position = new Vector3(tl.x, tl.y, Vertex.nearZ), tint = (Color32)cTl });
            mesh.SetNextVertex(new Vertex { position = new Vector3(tr.x, tr.y, Vertex.nearZ), tint = (Color32)cTr });
            mesh.SetNextVertex(new Vertex { position = new Vector3(br.x, br.y, Vertex.nearZ), tint = (Color32)cBr });
            mesh.SetNextVertex(new Vertex { position = new Vector3(bl.x, bl.y, Vertex.nearZ), tint = (Color32)cBl });
            mesh.SetNextIndex(0);
            mesh.SetNextIndex(1);
            mesh.SetNextIndex(2);
            mesh.SetNextIndex(0);
            mesh.SetNextIndex(2);
            mesh.SetNextIndex(3);
        }
    }

    /// <summary>
    /// Procedural gradient resource bar ported from fate-standalone UiBar, extended with optional
    /// delayed damage trail, reserve bar, and 250/1000-HP or threshold notches.
    /// </summary>
    internal sealed class GradientBar : VisualElement
    {
        Color fillBase = HudTheme.HealthFill;
        Color trailColor = new Color(0.91f, 0.78f, 0.49f, 0.92f);
        Color reserveColor = new Color(0.27f, 0.60f, 0.84f, 0.35f);
        float fillFraction;
        float trailFraction;
        float reserveFraction;
        float barrierFraction;
        float maxValue;
        float stepTick;
        float t1, t2, t3;
        bool healthTicks;

        public GradientBar()
        {
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0f;
            style.right = 0f;
            style.top = 0f;
            style.bottom = 0f;
            generateVisualContent += Draw;
        }

        public void SetColor(Color baseFill, Color? reserve = null)
        {
            var res = reserve ?? reserveColor;
            if (fillBase == baseFill && reserveColor == res) return;
            fillBase = baseFill;
            reserveColor = res;
            MarkDirtyRepaint();
        }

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

        void Draw(MeshGenerationContext ctx)
        {
            var rect = contentRect;
            if (rect.width <= 3f || rect.height <= 2f) return;

            var inner = new Rect(rect.xMin + 1.5f, rect.yMin + 1.5f, Mathf.Max(0f, rect.width - 3f), Mathf.Max(0f, rect.height - 3f));
            if (inner.width <= 0.5f || inner.height <= 0.5f) return;

            if (reserveFraction > 0.001f)
            {
                float rw = inner.width * reserveFraction;
                FillSolidRect(ctx, new Rect(inner.xMin, inner.yMin, rw, inner.height), reserveColor);
            }

            if (trailFraction > fillFraction + 0.002f)
            {
                float tw = inner.width * trailFraction;
                FillSolidRect(ctx, new Rect(inner.xMin, inner.yMin, tw, inner.height), trailColor);
            }

            float w = inner.width * fillFraction;
            if (w >= 1f)
            {
                Color dark = HudTheme.Darken(fillBase, 0.45f);
                Color bright = HudTheme.Lighten(fillBase, 0.20f);
                Color left = Color.Lerp(dark, bright, 0.35f);
                Color right = bright;
                Color tl = HudTheme.Lighten(left, 0.18f);
                Color tr = HudTheme.Lighten(right, 0.18f);
                Color br = HudTheme.Darken(right, 0.30f);
                Color bl = HudTheme.Darken(left, 0.35f);

                ChamferFrame.DrawQuadGradient(
                    ctx,
                    new Vector2(inner.xMin, inner.yMin),
                    new Vector2(inner.xMin + w, inner.yMin),
                    new Vector2(inner.xMin + w, inner.yMax),
                    new Vector2(inner.xMin, inner.yMax),
                    tl, tr, br, bl);

                // Top 42% specular gloss strip.
                FillSolidRect(ctx, new Rect(inner.xMin, inner.yMin, w, inner.height * 0.42f), new Color(1f, 1f, 1f, 0.16f));

                // Leading-edge 1.5px highlight.
                float edgeW = Mathf.Min(1.5f, w);
                FillSolidRect(ctx, new Rect(inner.xMin + w - edgeW, inner.yMin, edgeW, inner.height), new Color(1f, 1f, 1f, 0.45f));
            }

            if (barrierFraction > 0.001f)
            {
                float bw = inner.width * barrierFraction;
                float bx = fillFraction + barrierFraction <= 1f
                    ? inner.xMin + w
                    : inner.xMax - bw;
                if (bw >= 1f)
                {
                    var bTop = new Color(1f, 0.99f, 0.92f, 0.92f);
                    var bBot = new Color(0.84f, 0.78f, 0.58f, 0.88f);
                    ChamferFrame.DrawQuadGradient(
                        ctx,
                        new Vector2(bx, inner.yMin),
                        new Vector2(bx + bw, inner.yMin),
                        new Vector2(bx + bw, inner.yMax),
                        new Vector2(bx, inner.yMax),
                        bTop, bTop, bBot, bBot);
                    FillSolidRect(ctx, new Rect(bx, inner.yMin, Mathf.Min(1.5f, bw), inner.height), new Color(1f, 1f, 1f, 0.78f));
                }
            }

            if (maxValue <= 0f) return;
            var p = ctx.painter2D;
            if ( healthTicks )
            {
                if (maxValue > 1.5f && maxValue <= 10f)
                {
                    int pips = Mathf.RoundToInt(maxValue);
                    p.strokeColor = new Color(0f, 0f, 0f, 0.72f);
                    p.lineWidth = 1.2f;
                    for (int i = 1; i < pips; i++)
                    {
                        float x = inner.xMin + (i / (float)pips) * inner.width;
                        p.BeginPath();
                        p.MoveTo(new Vector2(x, inner.yMin));
                        p.LineTo(new Vector2(x, inner.yMax));
                        p.Stroke();
                    }
                }
                else
                {
                    int count = Mathf.FloorToInt((maxValue - 1f) / 250f);
                    if (count > 0 && count < 60)
                    {
                        for (int i = 1; i <= count; i++)
                        {
                            float x = inner.xMin + (i * 250f / maxValue) * inner.width;
                            bool major = i % 4 == 0;
                            p.strokeColor = major ? new Color(0f, 0f, 0f, 0.70f) : new Color(0f, 0f, 0f, 0.50f);
                            p.lineWidth = major ? 1.5f : 1f;
                            p.BeginPath();
                            p.MoveTo(new Vector2(x, inner.yMin));
                            p.LineTo(new Vector2(x, inner.yMin + (major ? inner.height : inner.height * 0.5f)));
                            p.Stroke();
                        }
                    }
                }
            }
            else
            {
                if (stepTick > 0f && maxValue / stepTick <= 24f)
                {
                    p.strokeColor = new Color(0f, 0.04f, 0.08f, 0.50f);
                    p.lineWidth = 1f;
                    for (float v = stepTick; v < maxValue - 0.01f; v += stepTick)
                    {
                        float x = inner.xMin + (v / maxValue) * inner.width;
                        p.BeginPath();
                        p.MoveTo(new Vector2(x, inner.yMin + inner.height * 0.35f));
                        p.LineTo(new Vector2(x, inner.yMax));
                        p.Stroke();
                    }
                }
                DrawThreshold(p, inner, t1);
                DrawThreshold(p, inner, t2);
                DrawThreshold(p, inner, t3);
            }
        }

        void DrawThreshold(Painter2D p, Rect inner, float threshold)
        {
            if (threshold <= 0f || threshold >= maxValue - 0.01f) return;
            float x = inner.xMin + (threshold / maxValue) * inner.width;
            p.strokeColor = new Color(1f, 0.9f, 0.45f, 0.92f);
            p.lineWidth = 1.6f;
            p.BeginPath();
            p.MoveTo(new Vector2(x, inner.yMin));
            p.LineTo(new Vector2(x, inner.yMax));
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
    /// Crimson segmented command-seal pips ported from fate-standalone HudSide.Pips.
    /// </summary>
    internal sealed class SealPipsView : VisualElement
    {
        static readonly Color PipTop = HudTheme.Hex(0xFF6B72);
        static readonly Color PipBottom = HudTheme.Hex(0xB81E2A);
        static readonly Color PipBorder = HudTheme.Hex(0xFFB0AC);
        static readonly Color PipGlow = new Color(1f, 0.25f, 0.30f, 0.25f);
        static readonly Color EmptyFill = HudTheme.Hex(0x151923);

        int filled;
        int total = 14;

        public SealPipsView()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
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

            float gap = total > 14 ? 2f : 3f;
            float pipW = Mathf.Max(3f, (rect.width - gap * (total - 1)) / total);
            float pipH = rect.height - 2f;
            float y = rect.yMin + 1f;
            var p = ctx.painter2D;

            for (int i = 0; i < total; i++)
            {
                float x = rect.xMin + i * (pipW + gap);
                var box = new Rect(x, y, pipW, pipH);
                bool lit = i < filled;
                if (lit)
                {
                    GradientBar.FillSolidRect(ctx, new Rect(box.xMin - 1.5f, box.yMin - 1.5f, box.width + 3f, box.height + 3f), PipGlow);
                    ChamferFrame.DrawQuadGradient(
                        ctx,
                        new Vector2(box.xMin, box.yMin),
                        new Vector2(box.xMax, box.yMin),
                        new Vector2(box.xMax, box.yMax),
                        new Vector2(box.xMin, box.yMax),
                        PipTop, PipTop, PipBottom, PipBottom);
                }
                else
                {
                    GradientBar.FillSolidRect(ctx, box, EmptyFill);
                }

                p.strokeColor = lit ? PipBorder : HudTheme.LineStrong;
                p.lineWidth = 1f;
                p.BeginPath();
                p.MoveTo(new Vector2(box.xMin + 0.5f, box.yMin + 0.5f));
                p.LineTo(new Vector2(box.xMax - 0.5f, box.yMin + 0.5f));
                p.LineTo(new Vector2(box.xMax - 0.5f, box.yMax - 0.5f));
                p.LineTo(new Vector2(box.xMin + 0.5f, box.yMax - 0.5f));
                p.ClosePath();
                p.Stroke();
            }
        }
    }
}
