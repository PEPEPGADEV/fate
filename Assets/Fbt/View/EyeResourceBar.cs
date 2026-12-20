using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// The bar for <see cref="ResourceBarStyle.Eye"/> in three equal parts: the eye, the acceleration cells (full, they blink:
    /// the eye burns) and the drum as cartridges, a spent one leaves its casing. Overheated the eye part is burnt all over and
    /// the cells are red-hot and cool down one by one. The eye alone is what everyone may see; the other two parts are for her own side.
    /// </summary>
    internal sealed class EyeResourceBar : VisualElement
    {
        const int FutureCells = 10;
        static readonly Color EmptyCell = HudTheme.Hex(0x2B3346),
            EyeDark = HudTheme.Hex(0xA8641A), EyeLight = HudTheme.Hex(0xFFD266), FutureLow = HudTheme.Hex(0xFFB03C), FutureHigh = HudTheme.Hex(0xF03A22),
            Burnt = HudTheme.Hex(0x4C0E12), BurntDark = HudTheme.Hex(0x24070A), Char = HudTheme.Hex(0x0E0405), Ash = HudTheme.Hex(0x8A2420),
            BrassDark = HudTheme.Hex(0x8A5A1C), BrassLight = HudTheme.Hex(0xFFDD86), CopperDark = HudTheme.Hex(0x7E3018), CopperLight = HudTheme.Hex(0xF09058),
            SpentDark = HudTheme.Hex(0x262932), SpentLight = HudTheme.Hex(0x5C6272), SpentRim = HudTheme.Hex(0x868C9C);

        readonly Label number;
        readonly bool large;
        ResourceBarState shown;
        bool cellsLit = true, eyeOnly;
        float pulseTime;

        public EyeResourceBar(bool large)
        {
            this.large = large;
            eyeOnly = !large;
            pickingMode = PickingMode.Ignore;
            HudStyleEngine.RegisterPainted(this);
            generateVisualContent += Draw;
            if (!large) return;
            number = new Label { pickingMode = PickingMode.Ignore };
            number.style.position = Position.Absolute;
            number.style.left = number.style.top = number.style.bottom = 0f;
            number.style.marginLeft = number.style.marginTop = number.style.marginRight = number.style.marginBottom = 0f;
            number.style.paddingLeft = number.style.paddingTop = number.style.paddingRight = number.style.paddingBottom = 0f;
            number.style.unityTextAlign = TextAnchor.MiddleCenter;
            number.style.unityFontStyleAndWeight = FontStyle.Bold;
            number.style.fontSize = 13f;
            number.style.unityTextOutlineWidth = 0.5f;
            number.style.unityTextOutlineColor = HudTheme.Hex(0x04060C, 0.94f);
            Add(number);
        }

        /// <param name="onlyEye">For an enemy: neither acceleration nor rounds.</param>
        public void Show(in ResourceBarState state, bool onlyEye, bool paused = false)
        {
            bool atPeak = !onlyEye && state.StepTick <= 0f && state.Reserve >= state.Threshold1;
            if (atPeak)
            {
                if (!paused) pulseTime += Time.unscaledDeltaTime;
            }
            else
            {
                pulseTime = 0f;
            }
            bool lit = !atPeak || Mathf.Repeat(pulseTime, 0.4f) < 0.24f;
            bool same = state.Max == shown.Max && lit == cellsLit && onlyEye == eyeOnly && state.StepTick == shown.StepTick && Mathf.Abs(state.Reserve - shown.Reserve) < 0.05f
                && state.Threshold1 == shown.Threshold1 && state.Threshold2 == shown.Threshold2 && state.Threshold3 == shown.Threshold3
                && Mathf.Abs(state.Value - shown.Value) < 0.1f;
            if (same) return;
            shown = state;
            cellsLit = lit;
            eyeOnly = onlyEye;
            if (number != null)
            {
                number.style.width = Length.Percent(onlyEye ? 100f : 33.33f);
                number.text = Mathf.FloorToInt(state.Value).ToString();
                number.style.color = state.StepTick > 0f ? HudTheme.CrimsonSoft : HudTheme.Text;
            }
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (r.width <= 20f || r.height <= 2f || shown.Max <= 0f) return;
            ref readonly var spec = ref HudStyleEngine.Current;
            var well = spec.EmptyTrack;
            var border = new Color(spec.FrameBorder.r, spec.FrameBorder.g, spec.FrameBorder.b, 0.72f);
            if (eyeOnly) { DrawEye(ctx, r, well, border); return; }
            const float gap = 6f;
            float third = (r.width - gap * 2f) / 3f;
            DrawEye(ctx, new Rect(r.x, r.y, third, r.height), well, border);
            DrawFuture(ctx, new Rect(r.x + third + gap, r.y, third, r.height), well, border);
            DrawDrum(ctx, new Rect(r.x + (third + gap) * 2f, r.y, third, r.height), well, border);
        }

        void DrawEye(MeshGenerationContext ctx, Rect r, Color well, Color border)
        {
            bool burnt = shown.StepTick > 0f;
            GradientBar.FillSolidRect(ctx, r, well);
            var inner = Inset(r, 1f);
            if (burnt) DrawBurnt(ctx, inner);
            else
            {
                float w = inner.width * Mathf.Clamp01(shown.Value / shown.Max);
                var fill = new Rect(inner.x, inner.y, w, inner.height);
                if (w >= 1f)
                {
                    Gradient(ctx, fill, EyeDark, EyeLight, 0f, 0.30f);
                    Gradient(ctx, new Rect(fill.x, fill.y, fill.width, fill.height * 0.4f), new Color(1f, 1f, 1f, 0.20f), new Color(1f, 1f, 1f, 0.20f), 0f, 0f);
                    if (w < inner.width - 1f) GradientBar.FillSolidRect(ctx, new Rect(fill.xMax - 2f, fill.y, 2f, fill.height), HudTheme.GoldBright);
                }
            }
            Frame(ctx, r, burnt ? Ash : border);
            if (large) DrawEyeGlyph(ctx.painter2D, new Vector2(r.x + r.height * 0.95f, r.center.y), r.height * 0.62f, burnt);
        }

        /// <summary>Burnt out at once, however much was left to lose: dark red with charred cracks.</summary>
        void DrawBurnt(MeshGenerationContext ctx, Rect r)
        {
            Gradient(ctx, r, Burnt, Burnt, 0.10f, 0.45f);
            int cracks = large ? 7 : 5;
            var p = ctx.painter2D;
            for (int i = 0; i < cracks; i++)
            {
                // Fixed places: the bar must not shimmer.
                float x = r.x + r.width * ((i + 0.5f) / cracks + 0.04f * Mathf.Sin(i * 12.9f)), lean = r.height * (0.5f * Mathf.Sin(i * 7.3f + 1f));
                float bend = r.height * 0.35f * Mathf.Cos(i * 5.1f);
                Line(p, new Vector2(x - lean, r.y), new Vector2(x + bend, r.center.y), new Vector2(x + lean, r.yMax), Char, large ? 2.2f : 1.4f);
                if (large) Line(p, new Vector2(x - lean + 1.6f, r.y), new Vector2(x + bend + 1.6f, r.center.y), new Vector2(x + lean + 1.6f, r.yMax), new Color(Ash.r, Ash.g, Ash.b, 0.55f), 0.8f);
            }
            Gradient(ctx, new Rect(r.x, r.y, r.width * 0.12f, r.height), BurntDark, new Color(BurntDark.r, BurntDark.g, BurntDark.b, 0f), 0f, 0f);
            Gradient(ctx, new Rect(r.xMax - r.width * 0.12f, r.y, r.width * 0.12f, r.height), new Color(BurntDark.r, BurntDark.g, BurntDark.b, 0f), BurntDark, 0f, 0f);
        }

        static void DrawEyeGlyph(Painter2D p, Vector2 c, float w, bool shut)
        {
            float h = w * 0.42f;
            var color = shut ? Ash : HudTheme.Hex(0x2A1606);
            p.strokeColor = color;
            p.lineWidth = 1.5f;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.MoveTo(new Vector2(c.x - w * 0.5f, c.y));
            p.QuadraticCurveTo(new Vector2(c.x, c.y + h * (shut ? 1.1f : 1.6f)), new Vector2(c.x + w * 0.5f, c.y));
            if (!shut) p.QuadraticCurveTo(new Vector2(c.x, c.y - h * 1.6f), new Vector2(c.x - w * 0.5f, c.y));
            p.Stroke();
            if (shut) return;
            p.fillColor = color;
            p.BeginPath();
            p.Arc(c, w * 0.16f, 0f, 360f);
            p.Fill();
        }

        void DrawFuture(MeshGenerationContext ctx, Rect r, Color well, Color border)
        {
            bool heat = shown.StepTick > 0f;
            GradientBar.FillSolidRect(ctx, r, well);
            var inner = Inset(r, 2f);
            const float gap = 2f;
            float lean = inner.height * 0.30f, cell = (inner.width - lean - gap * (FutureCells - 1)) / FutureCells;
            for (int i = 0; i < FutureCells; i++)
            {
                float x = inner.x + i * (cell + gap);
                var color = Color.Lerp(FutureLow, FutureHigh, i / (FutureCells - 1f));
                // In overheat the last hot cell fades out; at the peak all of them blink.
                float hot = Mathf.Clamp01(shown.Reserve - i);
                if (heat) color = Color.Lerp(Burnt, FutureHigh, hot);
                else if (!cellsLit) color = Dim(color, 0.5f);
                bool lit = hot > 0f;
                var top = lit ? HudTheme.Lighten(color, 0.18f) : EmptyCell;
                var bottom = lit ? HudTheme.Darken(color, 0.35f) : HudTheme.Darken(top, 0.25f);
                ChamferFrame.DrawQuadGradient(ctx, new Vector2(x + lean, inner.y), new Vector2(x + lean + cell, inner.y), new Vector2(x + cell, inner.yMax), new Vector2(x, inner.yMax), top, top, bottom, bottom);
            }
            Frame(ctx, r, border);
        }

        void DrawDrum(MeshGenerationContext ctx, Rect r, Color well, Color border)
        {
            GradientBar.FillSolidRect(ctx, r, well);
            int rounds = Mathf.Max(1, Mathf.RoundToInt(shown.Threshold3));
            float cell = (r.width - 4f) / rounds;
            for (int i = 0; i < rounds; i++)
                DrawRound(ctx, new Vector2(r.x + 2f + (i + 0.5f) * cell, r.center.y), Mathf.Min(cell * 0.60f, r.height * 0.46f), r.height - 4f, i < shown.Threshold2);
            Frame(ctx, r, border);
        }

        /// <summary>A cartridge standing on its rim; spent, the bullet is gone and the casing is empty.</summary>
        static void DrawRound(MeshGenerationContext ctx, Vector2 c, float w, float h, bool live)
        {
            float top = c.y - h * 0.5f, bottom = c.y + h * 0.5f, mouth = top + h * 0.40f, rim = Mathf.Max(1.5f, h * 0.12f);
            Color dark = live ? BrassDark : SpentDark, light = live ? BrassLight : SpentLight;
            Round(ctx, new Rect(c.x - w * 0.5f, mouth, w, bottom - rim - 1f - mouth), dark, light);
            Round(ctx, new Rect(c.x - w * 0.5f - 1f, bottom - rim, w + 2f, rim), dark, light);
            if (!live)
            {
                Line(ctx.painter2D, new Vector2(c.x - w * 0.5f, mouth), new Vector2(c.x, mouth + 1f), new Vector2(c.x + w * 0.5f, mouth), SpentRim, 1.2f);
                return;
            }
            // The bullet in slices: a filled curve of the painter leaves stray hairlines across the whole bar.
            const int slices = 5;
            for (int i = 0; i < slices; i++)
            {
                float a = i / (float)slices, b = (i + 1) / (float)slices;
                float wa = w * 0.42f * Mathf.Sqrt(a * (2f - a)), wb = w * 0.42f * Mathf.Sqrt(b * (2f - b)), ya = Mathf.Lerp(top, mouth, a), yb = Mathf.Lerp(top, mouth, b);
                float shine = -0.3f; // the lit line of the cylinder, left of the middle
                ChamferFrame.DrawQuadGradient(ctx, new Vector2(c.x - wa, ya), new Vector2(c.x + wa * shine, ya), new Vector2(c.x + wb * shine, yb), new Vector2(c.x - wb, yb), CopperDark, CopperLight, CopperLight, CopperDark);
                ChamferFrame.DrawQuadGradient(ctx, new Vector2(c.x + wa * shine, ya), new Vector2(c.x + wa, ya), new Vector2(c.x + wb, yb), new Vector2(c.x + wb * shine, yb), CopperLight, CopperDark, CopperDark, CopperLight);
            }
        }

        /// <summary>Lit along its left third, as a cylinder is.</summary>
        static void Round(MeshGenerationContext ctx, Rect r, Color dark, Color light)
        {
            float split = r.width * 0.36f;
            Gradient(ctx, new Rect(r.x, r.y, split, r.height), dark, light, 0f, 0f);
            Gradient(ctx, new Rect(r.x + split, r.y, r.width - split, r.height), light, dark, 0f, 0f);
        }

        static void Gradient(MeshGenerationContext ctx, Rect r, Color left, Color right, float lighterTop, float darkerBottom) =>
            ChamferFrame.DrawQuadGradient(ctx, new Vector2(r.x, r.y), new Vector2(r.xMax, r.y), new Vector2(r.xMax, r.yMax), new Vector2(r.x, r.yMax),
                HudTheme.Lighten(left, lighterTop), HudTheme.Lighten(right, lighterTop), HudTheme.Darken(right, darkerBottom), HudTheme.Darken(left, darkerBottom));

        static void Frame(MeshGenerationContext ctx, Rect r, Color color)
        {
            var p = ctx.painter2D;
            p.strokeColor = color;
            p.lineWidth = 1f;
            p.lineJoin = LineJoin.Miter;
            p.BeginPath();
            p.MoveTo(new Vector2(r.x + 0.5f, r.y + 0.5f));
            p.LineTo(new Vector2(r.xMax - 0.5f, r.y + 0.5f));
            p.LineTo(new Vector2(r.xMax - 0.5f, r.yMax - 0.5f));
            p.LineTo(new Vector2(r.x + 0.5f, r.yMax - 0.5f));
            p.ClosePath();
            p.Stroke();
        }

        static void Line(Painter2D p, Vector2 a, Vector2 b, Vector2 c, Color color, float width)
        {
            p.strokeColor = color;
            p.lineWidth = width;
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.LineTo(c);
            p.Stroke();
        }

        static Rect Inset(Rect r, float by) => new Rect(r.x + by, r.y + by, r.width - by * 2f, r.height - by * 2f);

        static Color Dim(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);
    }

    /// <summary>The strip of the eye under a unit's health bar: everyone who sees her sees it, and nothing but the eye.</summary>
    internal sealed class EyeStrip
    {
        readonly EyeResourceBar bar = new EyeResourceBar(large: false);

        public EyeStrip(VisualElement unitBar)
        {
            bar.style.height = 7f;
            bar.style.marginTop = 2f;
            bar.style.display = DisplayStyle.None;
            unitBar.Add(bar);
        }

        public void Sync(Simulation sim, Unit unit)
        {
            ResourceBarState state = default;
            bool show = sim != null && unit.IsAlive && sim.TryGetResourceBar(unit, out state) && state.Style == ResourceBarStyle.Eye;
            bar.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (show) bar.Show(state, onlyEye: true, paused: sim.IsSimulationPaused);
        }
    }
}
