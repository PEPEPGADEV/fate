using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    internal readonly struct HudStyleSpec
    {
        public readonly HudVisualStyle Style;
        public readonly string RootClass;
        public readonly string ShortTitle;
        public readonly string FullTitle;
        public readonly string Tagline;
        public readonly Color FrameTop;
        public readonly Color FrameBottom;
        public readonly Color FrameBorder;
        public readonly Color FrameInnerLine;
        public readonly Color FrameAccent;
        public readonly Color SheenTint;
        public readonly Color HealthFill;
        public readonly Color ManaFill;
        public readonly Color EnemyFill;
        public readonly Color PipTop;
        public readonly Color PipBottom;
        public readonly Color PipBorder;
        public readonly Color EmptyTrack;

        public HudStyleSpec(
            HudVisualStyle style,
            string rootClass,
            string shortTitle,
            string fullTitle,
            string tagline,
            Color frameTop,
            Color frameBottom,
            Color frameBorder,
            Color frameInnerLine,
            Color frameAccent,
            Color sheenTint,
            Color healthFill,
            Color manaFill,
            Color enemyFill,
            Color pipTop,
            Color pipBottom,
            Color pipBorder,
            Color emptyTrack)
        {
            Style = style;
            RootClass = rootClass;
            ShortTitle = shortTitle;
            FullTitle = fullTitle;
            Tagline = tagline;
            FrameTop = frameTop;
            FrameBottom = frameBottom;
            FrameBorder = frameBorder;
            FrameInnerLine = frameInnerLine;
            FrameAccent = frameAccent;
            SheenTint = sheenTint;
            HealthFill = healthFill;
            ManaFill = manaFill;
            EnemyFill = enemyFill;
            PipTop = pipTop;
            PipBottom = pipBottom;
            PipBorder = pipBorder;
            EmptyTrack = emptyTrack;
        }
    }

    /// <summary>
    /// Central registry of the 3 distinct UI architectures (<see cref="HudVisualStyle.Grimoire"/>,
    /// <see cref="HudVisualStyle.Nocturne"/>, <see cref="HudVisualStyle.Chaldea"/>) and shared
    /// sculptural Painter2D elements (<see cref="DuelHeaderChrome"/>, <see cref="OrnamentDivider"/>,
    /// <see cref="ArcaneCrestElement"/>).
    /// </summary>
    internal static class HudStyleEngine
    {
        public static readonly List<string> ChoiceLabels = new List<string>
        {
            "Святой Грааль (Готический реликварий)",
            "Клинок Фуюки — Лёд и киноварь",
            "Атлас Халдеи (Тактическая телеметрия)",
            "Клинок Фуюки — Алое затмение (UBW)",
            "Клинок Фуюки — Ночная сакура",
        };

        public static bool IsBlade(HudVisualStyle style) =>
            style == HudVisualStyle.Nocturne
            || style == HudVisualStyle.NocturneCrimson
            || style == HudVisualStyle.NocturneSakura;

        static readonly HudStyleSpec[] Specs =
        {
            new HudStyleSpec(
                HudVisualStyle.Grimoire,
                "theme-grimoire",
                "Грааль",
                "Святой Грааль",
                "Готический реликварий и печати",
                frameTop: HudTheme.Hex(0x161B2E, 0.96f),
                frameBottom: HudTheme.Hex(0x070A13, 0.98f),
                frameBorder: HudTheme.Hex(0xC69D45),
                frameInnerLine: HudTheme.Hex(0xFFE094, 0.30f),
                frameAccent: HudTheme.Hex(0xFFE6A3),
                sheenTint: new Color(1f, 0.93f, 0.74f, 1f),
                healthFill: HudTheme.Hex(0x2BB850),
                manaFill: HudTheme.Hex(0x3282E8),
                enemyFill: HudTheme.Hex(0xDC424A),
                pipTop: HudTheme.Hex(0xFF6B74),
                pipBottom: HudTheme.Hex(0x9E1422),
                pipBorder: HudTheme.Hex(0xFFC4BE),
                emptyTrack: HudTheme.Hex(0x0A0D16)),

            new HudStyleSpec(
                HudVisualStyle.Nocturne,
                "theme-nocturne",
                "Клинок · Лёд",
                "Клинок Фуюки · Лёд",
                "Холодная сталь, циан и киноварь",
                frameTop: HudTheme.Hex(0x0D1526, 0.97f),
                frameBottom: HudTheme.Hex(0x04070E, 0.99f),
                frameBorder: HudTheme.Hex(0x36D6FF),
                frameInnerLine: HudTheme.Hex(0x9EEBFF, 0.25f),
                frameAccent: HudTheme.Hex(0xFF244C),
                sheenTint: new Color(0.60f, 0.92f, 1f, 1f),
                healthFill: HudTheme.Hex(0x1BE27C),
                manaFill: HudTheme.Hex(0x22BCFF),
                enemyFill: HudTheme.Hex(0xFF2448),
                pipTop: HudTheme.Hex(0xFF3A5E),
                pipBottom: HudTheme.Hex(0x990A26),
                pipBorder: HudTheme.Hex(0xFFA2B2),
                emptyTrack: HudTheme.Hex(0x060911)),

            new HudStyleSpec(
                HudVisualStyle.Chaldea,
                "theme-chaldea",
                "Атлас",
                "Атлас Халдеи",
                "Безрамочное стекло и телеметрия",
                frameTop: HudTheme.Hex(0x151B26, 0.86f),
                frameBottom: HudTheme.Hex(0x0B0F17, 0.91f),
                frameBorder: HudTheme.Hex(0x6E7F9B),
                frameInnerLine: HudTheme.Hex(0xFFFFFF, 0.14f),
                frameAccent: HudTheme.Hex(0xF5BE58),
                sheenTint: new Color(0.92f, 0.96f, 1f, 1f),
                healthFill: HudTheme.Hex(0x36C868),
                manaFill: HudTheme.Hex(0x4CA2FF),
                enemyFill: HudTheme.Hex(0xEA4A56),
                pipTop: HudTheme.Hex(0xF8626E),
                pipBottom: HudTheme.Hex(0xAD2030),
                pipBorder: HudTheme.Hex(0xFFC0C6),
                emptyTrack: HudTheme.Hex(0x0B0F17)),

            new HudStyleSpec(
                HudVisualStyle.NocturneCrimson,
                "blade-crimson",
                "Клинок · Алый",
                "Клинок Фуюки · Затмение",
                "Вулканический обсидиан, алый и золото",
                frameTop: HudTheme.Hex(0x1A0B10, 0.97f),
                frameBottom: HudTheme.Hex(0x080305, 0.99f),
                frameBorder: HudTheme.Hex(0xFF2D4B),
                frameInnerLine: HudTheme.Hex(0xFFD27A, 0.28f),
                frameAccent: HudTheme.Hex(0xFFC854),
                sheenTint: new Color(1f, 0.82f, 0.56f, 1f),
                healthFill: HudTheme.Hex(0x38DC6A),
                manaFill: HudTheme.Hex(0xF5A623),
                enemyFill: HudTheme.Hex(0xFF2846),
                pipTop: HudTheme.Hex(0xFFD062),
                pipBottom: HudTheme.Hex(0xC62238),
                pipBorder: HudTheme.Hex(0xFFEAA8),
                emptyTrack: HudTheme.Hex(0x0D0508)),

            new HudStyleSpec(
                HudVisualStyle.NocturneSakura,
                "blade-sakura",
                "Клинок · Сакура",
                "Клинок Фуюки · Сакура",
                "Ночной аметист, лепесток сакуры и неон",
                frameTop: HudTheme.Hex(0x160E24, 0.97f),
                frameBottom: HudTheme.Hex(0x07040F, 0.99f),
                frameBorder: HudTheme.Hex(0xFF66A8),
                frameInnerLine: HudTheme.Hex(0xE4B8FF, 0.28f),
                frameAccent: HudTheme.Hex(0xAE68FF),
                sheenTint: new Color(1f, 0.76f, 0.94f, 1f),
                healthFill: HudTheme.Hex(0x28DF8E),
                manaFill: HudTheme.Hex(0xA864FF),
                enemyFill: HudTheme.Hex(0xFF3468),
                pipTop: HudTheme.Hex(0xFF72B4),
                pipBottom: HudTheme.Hex(0x881A64),
                pipBorder: HudTheme.Hex(0xFFC8E4),
                emptyTrack: HudTheme.Hex(0x0A0513)),
        };

        static readonly Dictionary<string, VectorImage> iconCache = new Dictionary<string, VectorImage>(StringComparer.Ordinal);
        static readonly HashSet<VisualElement> livePaintedElements = new HashSet<VisualElement>();

        public static HudVisualStyle ActiveStyle { get; private set; } = HudVisualStyle.Grimoire;

        public static ref readonly HudStyleSpec Current => ref Specs[(int)ActiveStyle];

        public static ref readonly HudStyleSpec SpecFor(HudVisualStyle style)
        {
            int idx = (int)style;
            if (idx < 0 || idx >= Specs.Length) idx = 0;
            return ref Specs[idx];
        }

        public static string FormatNavBlade(HudVisualStyle style, int oneBasedIndex, string label) =>
            IsBlade(style) ? $"//  {label.ToUpperInvariant()}"
            : style == HudVisualStyle.Chaldea ? $"0{oneBasedIndex}   {label.ToUpperInvariant()}"
            : $"◆   {label.ToUpperInvariant()}";

        public static void ApplyStyle(VisualElement hudRoot, HudVisualStyle style)
        {
            if ((int)style < 0 || (int)style >= Specs.Length)
                style = HudVisualStyle.Grimoire;

            bool changed = ActiveStyle != style;
            ActiveStyle = style;

            if (hudRoot != null)
            {
                hudRoot.EnableInClassList("theme-grimoire", style == HudVisualStyle.Grimoire);
                hudRoot.EnableInClassList("theme-nocturne", IsBlade(style));
                hudRoot.EnableInClassList("theme-chaldea", style == HudVisualStyle.Chaldea);
                hudRoot.EnableInClassList("blade-crimson", style == HudVisualStyle.NocturneCrimson);
                hudRoot.EnableInClassList("blade-sakura", style == HudVisualStyle.NocturneSakura);
            }

            if (changed)
            {
                foreach (var el in livePaintedElements)
                    el?.MarkDirtyRepaint();
            }
        }

        public static void RegisterPainted(VisualElement el)
        {
            if (el == null) return;
            el.RegisterCallback<AttachToPanelEvent>(_ => livePaintedElements.Add(el));
            el.RegisterCallback<DetachFromPanelEvent>(_ => livePaintedElements.Remove(el));
            if (el.panel != null) livePaintedElements.Add(el);
        }

        public static VectorImage LoadIcon(string iconStem)
        {
            if (string.IsNullOrEmpty(iconStem)) return null;
            if (iconCache.TryGetValue(iconStem, out var cached))
            {
                if (ReferenceEquals(cached, null) || cached != null)
                    return cached;
            }
            var loaded = Resources.Load<VectorImage>("Hud/Icons/" + iconStem);
            iconCache[iconStem] = loaded;
            return loaded;
        }

        public static VisualElement CreateIcon(string iconStem, string extraClass = null)
        {
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("hud-svg-icon");
            if (!string.IsNullOrEmpty(extraClass))
                icon.AddToClassList(extraClass);
            var vi = LoadIcon(iconStem);
            if (vi != null)
                icon.style.backgroundImage = new StyleBackground(vi);
            return icon;
        }
    }

    /// <summary>
    /// Sculpted opposing team versus wings + protruding central Round/Clock crest for <c>#duel-frame</c>.
    /// Replaces a flat rectangular top bar with an arena/fighting-game versus silhouette.
    /// </summary>
    internal sealed class DuelHeaderChrome : VisualElement
    {
        readonly Vector2[] wingPts = new Vector2[8];
        readonly Vector2[] shieldPts = new Vector2[8];
        VisualElement clockBox;

        public DuelHeaderChrome()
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

        public static DuelHeaderChrome Attach(VisualElement host)
        {
            if (host == null) return null;
            var el = new DuelHeaderChrome { clockBox = host.Q("clock-box") };
            host.Insert(0, el);
            return el;
        }

        void Draw(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (r.width <= 80f || r.height <= 20f) return;

            ref readonly var spec = ref HudStyleEngine.Current;
            var p = ctx.painter2D;
            float cx = clockBox != null && clockBox.layout.width > 0f
                ? clockBox.layout.center.x
                : r.center.x;
            float shieldHalfW = 78f;
            float wingBottom = r.yMax - 12f;
            float shieldDrop = spec.Style == HudVisualStyle.Chaldea ? 0f : 6f;
            float outerSlant = HudStyleEngine.IsBlade(spec.Style) ? 26f : spec.Style == HudVisualStyle.Grimoire ? 16f : 6f;

            // Left Ally Wing (tapers toward outer left, tinted sapphire near inner score)
            wingPts[0] = new Vector2(r.xMin, r.yMin);
            wingPts[1] = new Vector2(cx - shieldHalfW + 8f, r.yMin);
            wingPts[2] = new Vector2(cx - shieldHalfW + 2f, wingBottom);
            wingPts[3] = new Vector2(r.xMin + outerSlant, wingBottom);
            ChamferFrame.DrawQuadGradient(ctx, wingPts[0], wingPts[1], wingPts[2], wingPts[3],
                spec.FrameTop, new Color(0.11f, 0.21f, 0.38f, 0.96f),
                new Color(0.06f, 0.12f, 0.24f, 0.98f), spec.FrameBottom);

            // Right Enemy Wing (tapers toward outer right, tinted crimson near inner score)
            wingPts[4] = new Vector2(cx + shieldHalfW - 8f, r.yMin);
            wingPts[5] = new Vector2(r.xMax, r.yMin);
            wingPts[6] = new Vector2(r.xMax - outerSlant, wingBottom);
            wingPts[7] = new Vector2(cx + shieldHalfW - 2f, wingBottom);
            ChamferFrame.DrawQuadGradient(ctx, wingPts[4], wingPts[5], wingPts[6], wingPts[7],
                new Color(0.34f, 0.11f, 0.16f, 0.96f), spec.FrameTop,
                spec.FrameBottom, new Color(0.20f, 0.06f, 0.09f, 0.98f));

            // Top team color accent bars along left & right wings
            GradientBar.FillSolidRect(ctx, new Rect(r.xMin + 2f, r.yMin, cx - shieldHalfW - r.xMin, 2.5f), new Color(0.28f, 0.66f, 1f, 0.90f));
            GradientBar.FillSolidRect(ctx, new Rect(cx + shieldHalfW, r.yMin, r.xMax - (cx + shieldHalfW) - 2f, 2.5f), new Color(0.96f, 0.26f, 0.32f, 0.90f));

            // Wing outlines
            p.lineJoin = LineJoin.Miter;
            p.strokeColor = spec.Style == HudVisualStyle.Chaldea ? new Color(1f, 1f, 1f, 0.18f) : spec.FrameBorder;
            p.lineWidth = spec.Style == HudVisualStyle.Chaldea ? 1f : 1.6f;

            p.BeginPath();
            p.MoveTo(wingPts[0]);
            p.LineTo(wingPts[3]);
            p.LineTo(wingPts[2]);
            p.Stroke();

            p.BeginPath();
            p.MoveTo(wingPts[5]);
            p.LineTo(wingPts[6]);
            p.LineTo(wingPts[7]);
            p.Stroke();

            // Central Protruding Round / Clock Shield (visibly drops 14-18px below side wings!)
            float shBottom = r.yMax + shieldDrop;
            int sc;
            if (spec.Style == HudVisualStyle.Chaldea)
            {
                shieldPts[0] = new Vector2(cx - shieldHalfW, r.yMin);
                shieldPts[1] = new Vector2(cx + shieldHalfW, r.yMin);
                shieldPts[2] = new Vector2(cx + shieldHalfW - 10f, shBottom);
                shieldPts[3] = new Vector2(cx - shieldHalfW + 10f, shBottom);
                sc = 4;
            }
            else if (HudStyleEngine.IsBlade(spec.Style))
            {
                shieldPts[0] = new Vector2(cx - shieldHalfW + 10f, r.yMin);
                shieldPts[1] = new Vector2(cx + shieldHalfW - 4f, r.yMin);
                shieldPts[2] = new Vector2(cx + shieldHalfW + 2f, r.yMin + 18f);
                shieldPts[3] = new Vector2(cx + shieldHalfW - 16f, shBottom - 6f);
                shieldPts[4] = new Vector2(cx, shBottom + 2f);
                shieldPts[5] = new Vector2(cx - shieldHalfW + 14f, shBottom - 6f);
                shieldPts[6] = new Vector2(cx - shieldHalfW - 2f, r.yMin + 18f);
                sc = 7;
            }
            else
            {
                shieldPts[0] = new Vector2(cx - shieldHalfW + 6f, r.yMin);
                shieldPts[1] = new Vector2(cx + shieldHalfW - 6f, r.yMin);
                shieldPts[2] = new Vector2(cx + shieldHalfW, r.yMin + 12f);
                shieldPts[3] = new Vector2(cx + shieldHalfW - 10f, shBottom - 10f);
                shieldPts[4] = new Vector2(cx, shBottom + 2f);
                shieldPts[5] = new Vector2(cx - shieldHalfW + 10f, shBottom - 10f);
                shieldPts[6] = new Vector2(cx - shieldHalfW, r.yMin + 12f);
                sc = 7;
            }

            ChamferFrame.DrawPolygonGradientPublic(ctx, new Rect(cx - shieldHalfW, r.yMin, shieldHalfW * 2f, shBottom - r.yMin),
                shieldPts, sc, HudTheme.Lighten(spec.FrameTop, 0.08f), spec.FrameBottom);

            p.strokeColor = new Color(0f, 0f, 0f, 0.88f);
            p.lineWidth = 3.2f;
            StrokePoly(p, shieldPts, sc);

            p.strokeColor = spec.Style == HudVisualStyle.Chaldea ? new Color(1f, 1f, 1f, 0.24f) : spec.FrameAccent;
            p.lineWidth = spec.Style == HudVisualStyle.Chaldea ? 1.1f : 1.7f;
            StrokePoly(p, shieldPts, sc);

            if (spec.Style == HudVisualStyle.Grimoire)
                OrnamentDivider.DrawDiamond(p, new Vector2(cx, shBottom + 2f), 3.8f, spec.FrameAccent, fill: true);
            else if (spec.Style == HudVisualStyle.Chaldea)
                GradientBar.FillSolidRect(ctx, new Rect(cx - 28f, r.yMin, 56f, 2.5f), spec.FrameAccent);
        }

        static void StrokePoly(Painter2D p, Vector2[] pts, int count)
        {
            p.BeginPath();
            p.MoveTo(pts[0]);
            for (int i = 1; i < count; i++) p.LineTo(pts[i]);
            p.ClosePath();
            p.Stroke();
        }
    }

    /// <summary>
    /// Ceremonial style-adaptive horizontal divider: gilded Grail diamond rule in Grimoire,
    /// razor triple-slash rule in Nocturne, and clean telemetry hairline in Chaldea.
    /// </summary>
    internal sealed class OrnamentDivider : VisualElement
    {
        public OrnamentDivider()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("ornament-divider");
            style.height = 14f;
            HudStyleEngine.RegisterPainted(this);
            generateVisualContent += Draw;
        }

        void Draw(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (r.width <= 16f || r.height <= 2f) return;

            ref readonly var spec = ref HudStyleEngine.Current;
            float cy = r.center.y;
            float cx = r.center.x;
            var p = ctx.painter2D;

            if (spec.Style == HudVisualStyle.Grimoire)
            {
                Color line = new Color(spec.FrameBorder.r, spec.FrameBorder.g, spec.FrameBorder.b, 0.82f);
                Color fade = new Color(spec.FrameBorder.r, spec.FrameBorder.g, spec.FrameBorder.b, 0f);
                ChamferFrame.DrawQuadGradient(ctx,
                    new Vector2(r.xMin, cy - 0.7f), new Vector2(r.xMin + 86f, cy - 0.7f),
                    new Vector2(r.xMin + 86f, cy + 0.7f), new Vector2(r.xMin, cy + 0.7f),
                    line, line, line, line);
                ChamferFrame.DrawQuadGradient(ctx,
                    new Vector2(r.xMin + 98f, cy - 0.6f), new Vector2(r.xMax, cy - 0.6f),
                    new Vector2(r.xMax, cy + 0.6f), new Vector2(r.xMin + 98f, cy + 0.6f),
                    line, fade, fade, line);
                DrawDiamond(p, new Vector2(r.xMin + 92f, cy), 4.2f, spec.FrameAccent, fill: true);
                DrawDiamond(p, new Vector2(r.xMin + 4f, cy), 2.8f, spec.FrameBorder, fill: true);
            }
            else if (HudStyleEngine.IsBlade(spec.Style))
            {
                Color cyan = new Color(spec.FrameBorder.r, spec.FrameBorder.g, spec.FrameBorder.b, 0.85f);
                Color fade = new Color(spec.FrameBorder.r, spec.FrameBorder.g, spec.FrameBorder.b, 0f);
                ChamferFrame.DrawQuadGradient(ctx,
                    new Vector2(r.xMin + 26f, cy - 1.0f), new Vector2(r.xMax, cy - 1.0f),
                    new Vector2(r.xMax, cy + 1.0f), new Vector2(r.xMin + 26f, cy + 1.0f),
                    cyan, fade, fade, cyan);

                p.strokeColor = spec.FrameAccent;
                p.lineWidth = 2.4f;
                for (int i = 0; i < 3; i++)
                {
                    float sx = r.xMin + 5f + i * 7f;
                    p.BeginPath();
                    p.MoveTo(new Vector2(sx - 3f, cy + 5f));
                    p.LineTo(new Vector2(sx + 4f, cy - 5f));
                    p.Stroke();
                }
            }
            else
            {
                GradientBar.FillSolidRect(ctx, new Rect(r.xMin, cy - 1f, 38f, 2f), spec.FrameAccent);
                Color mid = new Color(1f, 1f, 1f, 0.22f);
                Color fade = new Color(1f, 1f, 1f, 0f);
                ChamferFrame.DrawQuadGradient(ctx,
                    new Vector2(r.xMin + 42f, cy - 0.5f), new Vector2(r.xMax, cy - 0.5f),
                    new Vector2(r.xMax, cy + 0.5f), new Vector2(r.xMin + 42f, cy + 0.5f),
                    mid, fade, fade, mid);
                _ = cx;
            }
        }

        internal static void DrawDiamond(Painter2D p, Vector2 c, float radius, Color color, bool fill)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(c.x, c.y - radius));
            p.LineTo(new Vector2(c.x + radius, c.y));
            p.LineTo(new Vector2(c.x, c.y + radius));
            p.LineTo(new Vector2(c.x - radius, c.y));
            p.ClosePath();
            if (fill)
            {
                p.fillColor = color;
                p.Fill();
            }
            else
            {
                p.strokeColor = color;
                p.lineWidth = 1.2f;
                p.Stroke();
            }
        }
    }

    /// <summary>
    /// Procedural arcane astrolabe / overdrive reticle drawn behind focal medallions (Combo G, Clock, crests).
    /// </summary>
    internal sealed class ArcaneCrestElement : VisualElement
    {
        readonly float alphaScale;

        public ArcaneCrestElement(float alphaScale = 1f)
        {
            this.alphaScale = alphaScale;
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0f;
            style.right = 0f;
            style.top = 0f;
            style.bottom = 0f;
            HudStyleEngine.RegisterPainted(this);
            generateVisualContent += Draw;
        }

        void Draw(MeshGenerationContext ctx)
        {
            var r = contentRect;
            float size = Mathf.Min(r.width, r.height);
            if (size <= 12f) return;

            ref readonly var spec = ref HudStyleEngine.Current;
            var p = ctx.painter2D;
            Vector2 c = r.center;
            float outerR = size * 0.48f;

            if (spec.Style == HudVisualStyle.Grimoire)
            {
                Color ringCol = new Color(spec.FrameAccent.r, spec.FrameAccent.g, spec.FrameAccent.b, 0.34f * alphaScale);
                Color faintCol = new Color(spec.FrameBorder.r, spec.FrameBorder.g, spec.FrameBorder.b, 0.22f * alphaScale);

                p.strokeColor = ringCol;
                p.lineWidth = 1.4f;
                p.BeginPath();
                p.Arc(c, outerR, Angle.Degrees(0f), Angle.Degrees(360f));
                p.Stroke();

                p.strokeColor = faintCol;
                p.lineWidth = 1f;
                p.BeginPath();
                p.Arc(c, outerR * 0.82f, Angle.Degrees(0f), Angle.Degrees(360f));
                p.Stroke();

                for (int i = 0; i < 8; i++)
                {
                    float rad = i * Mathf.PI * 0.25f;
                    Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                    p.BeginPath();
                    p.MoveTo(c + dir * (outerR * 0.76f));
                    p.LineTo(c + dir * (outerR * 1.04f));
                    p.Stroke();
                }
            }
            else if (HudStyleEngine.IsBlade(spec.Style))
            {
                Color col = new Color(spec.FrameBorder.r, spec.FrameBorder.g, spec.FrameBorder.b, 0.38f * alphaScale);
                OrnamentDivider.DrawDiamond(p, c, outerR, col, fill: false);
                Color acc = new Color(spec.FrameAccent.r, spec.FrameAccent.g, spec.FrameAccent.b, 0.32f * alphaScale);
                OrnamentDivider.DrawDiamond(p, c, outerR * 0.84f, acc, fill: false);
            }
            else
            {
                Color col = new Color(1f, 1f, 1f, 0.20f * alphaScale);
                p.strokeColor = col;
                p.lineWidth = 1f;
                p.BeginPath();
                p.Arc(c, outerR, Angle.Degrees(-65f), Angle.Degrees(65f));
                p.Stroke();
                p.BeginPath();
                p.Arc(c, outerR, Angle.Degrees(115f), Angle.Degrees(245f));
                p.Stroke();
            }
        }
    }
}
