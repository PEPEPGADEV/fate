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
        static readonly Color BlueWingInnerTop = new Color(0.11f, 0.21f, 0.38f, 0.96f);
        static readonly Color BlueWingInnerBot = new Color(0.06f, 0.12f, 0.24f, 0.98f);
        static readonly Color BlueWingAccent = new Color(0.28f, 0.66f, 1f, 0.90f);
        static readonly Color RedWingInnerTop = new Color(0.34f, 0.11f, 0.16f, 0.96f);
        static readonly Color RedWingInnerBot = new Color(0.20f, 0.06f, 0.09f, 0.98f);
        static readonly Color RedWingAccent = new Color(0.96f, 0.26f, 0.32f, 0.90f);

        readonly Vector2[] wingPts = new Vector2[8];
        readonly Vector2[] shieldPts = new Vector2[8];
        VisualElement clockBox;
        int leftTeam;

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

        public void SetLeftTeam(int team)
        {
            int normalized = team == 1 ? 1 : 0;
            if (leftTeam == normalized) return;
            leftTeam = normalized;
            MarkDirtyRepaint();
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

            bool leftIsRed = leftTeam == 1;
            Color leftInnerTop = leftIsRed ? RedWingInnerTop : BlueWingInnerTop;
            Color leftInnerBot = leftIsRed ? RedWingInnerBot : BlueWingInnerBot;
            Color leftAccent = leftIsRed ? RedWingAccent : BlueWingAccent;
            Color rightInnerTop = leftIsRed ? BlueWingInnerTop : RedWingInnerTop;
            Color rightInnerBot = leftIsRed ? BlueWingInnerBot : RedWingInnerBot;
            Color rightAccent = leftIsRed ? BlueWingAccent : RedWingAccent;

            // Left Wing (own team, colored by actual Team 0 = Blue / Team 1 = Red)
            wingPts[0] = new Vector2(r.xMin, r.yMin);
            wingPts[1] = new Vector2(cx - shieldHalfW + 8f, r.yMin);
            wingPts[2] = new Vector2(cx - shieldHalfW + 2f, wingBottom);
            wingPts[3] = new Vector2(r.xMin + outerSlant, wingBottom);
            ChamferFrame.DrawQuadGradient(ctx, wingPts[0], wingPts[1], wingPts[2], wingPts[3],
                spec.FrameTop, leftInnerTop,
                leftInnerBot, spec.FrameBottom);

            // Right Wing (opposing team, colored by actual Team 0 = Blue / Team 1 = Red)
            wingPts[4] = new Vector2(cx + shieldHalfW - 8f, r.yMin);
            wingPts[5] = new Vector2(r.xMax, r.yMin);
            wingPts[6] = new Vector2(r.xMax - outerSlant, wingBottom);
            wingPts[7] = new Vector2(cx + shieldHalfW - 2f, wingBottom);
            ChamferFrame.DrawQuadGradient(ctx, wingPts[4], wingPts[5], wingPts[6], wingPts[7],
                rightInnerTop, spec.FrameTop,
                spec.FrameBottom, rightInnerBot);

            // Top team color accent bars along left & right wings
            GradientBar.FillSolidRect(ctx, new Rect(r.xMin + 2f, r.yMin, cx - shieldHalfW - r.xMin, 2.5f), leftAccent);
            GradientBar.FillSolidRect(ctx, new Rect(cx + shieldHalfW, r.yMin, r.xMax - (cx + shieldHalfW) - 2f, 2.5f), rightAccent);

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

    /// <summary>
    /// Style-polymorphic vertical toggle tab chrome for the right-side Stash wing (<c>#stash-toggle-btn</c>).
    /// Adapts shape, shadow, filigree/katana/telemetry trim, and glowing pulse overlay across all 5 HUD styles.
    /// </summary>
    internal sealed class StashTabChrome : VisualElement
    {
        const int MaxPts = 18;
        readonly Vector2[] polyPts = new Vector2[MaxPts];
        readonly Vector2[] auxPts = new Vector2[MaxPts];
        readonly GlowLayer glow;

        bool hasItems;
        bool isOpen;
        bool canTransfer;
        bool hovered;
        float shownPulse = -1f;

        sealed class GlowLayer : VisualElement
        {
            readonly StashTabChrome owner;
            readonly Vector2[] pts = new Vector2[MaxPts];

            public GlowLayer(StashTabChrome owner)
            {
                this.owner = owner;
                pickingMode = PickingMode.Ignore;
                usageHints |= UsageHints.DynamicColor;
                style.position = Position.Absolute;
                style.left = 0f;
                style.right = 0f;
                style.top = 0f;
                style.bottom = 0f;
                style.opacity = 0f;
                HudStyleEngine.RegisterPainted(this);
                generateVisualContent += DrawGlow;
            }

            void DrawGlow(MeshGenerationContext ctx)
            {
                if (!owner.hasItems) return;
                var r = contentRect;
                if (r.width <= 4f || r.height <= 12f) return;

                ref readonly var spec = ref HudStyleEngine.Current;
                var p = ctx.painter2D;
                int count = BuildTabShape(spec.Style, r, 0f, pts);

                if (spec.Style == HudVisualStyle.Grimoire)
                {
                    Color topGlow = owner.canTransfer
                        ? new Color(1f, 0.87f, 0.44f, 0.34f)
                        : new Color(0.98f, 0.80f, 0.36f, 0.28f);
                    Color botGlow = new Color(0.92f, 0.66f, 0.18f, 0.14f);
                    ChamferFrame.DrawPolygonGradientPublic(ctx, r, pts, count, topGlow, botGlow);

                    StrokeClosed(p, pts, count, new Color(1f, 0.90f, 0.56f, 0.32f), 4.0f);
                    StrokeClosed(p, pts, count, new Color(1f, 0.92f, 0.68f, 0.92f), 1.8f);
                }
                else if (HudStyleEngine.IsBlade(spec.Style))
                {
                    Color border = spec.FrameBorder;
                    Color acc = spec.FrameAccent;
                    Color topGlow = new Color(border.r, border.g, border.b, owner.canTransfer ? 0.34f : 0.26f);
                    Color botGlow = new Color(acc.r, acc.g, acc.b, 0.20f);
                    ChamferFrame.DrawPolygonGradientPublic(ctx, r, pts, count, topGlow, botGlow);

                    StrokeClosed(p, pts, count, new Color(border.r, border.g, border.b, 0.36f), 4.2f);
                    StrokeClosed(p, pts, count, HudTheme.Lighten(border, 0.32f), 1.8f);

                    if (count >= 6)
                    {
                        p.strokeColor = HudTheme.Lighten(acc, 0.22f);
                        p.lineWidth = 2.6f;
                        p.BeginPath();
                        p.MoveTo(pts[1]);
                        p.LineTo(pts[2]);
                        p.LineTo(pts[3]);
                        p.LineTo(pts[4]);
                        p.Stroke();
                    }
                }
                else
                {
                    Color acc = spec.FrameAccent;
                    Color near = new Color(acc.r, acc.g, acc.b, owner.canTransfer ? 0.36f : 0.28f);
                    Color far = new Color(acc.r, acc.g, acc.b, 0.04f);
                    Color leftCol = owner.isOpen ? near : far;
                    Color rightCol = owner.isOpen ? far : near;
                    ChamferFrame.DrawQuadGradient(ctx,
                        new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin),
                        new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax),
                        leftCol, rightCol, rightCol, leftCol);

                    p.strokeColor = new Color(acc.r, acc.g, acc.b, 0.85f);
                    p.lineWidth = 1.4f;
                    p.BeginPath();
                    p.MoveTo(new Vector2(r.xMin, r.yMin));
                    p.LineTo(new Vector2(r.xMax, r.yMin));
                    p.LineTo(new Vector2(r.xMax, r.yMax));
                    p.LineTo(new Vector2(r.xMin, r.yMax));
                    p.ClosePath();
                    p.Stroke();
                }
            }
        }

        public StashTabChrome()
        {
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0f;
            style.right = 0f;
            style.top = 0f;
            style.bottom = 0f;
            glow = new GlowLayer(this);
            Add(glow);
            HudStyleEngine.RegisterPainted(this);
            generateVisualContent += Draw;
        }

        public static StashTabChrome Attach(VisualElement host)
        {
            if (host == null) return null;
            var el = new StashTabChrome();
            host.Insert(0, el);
            return el;
        }

        public void SetState(bool hasItems, bool isOpen, bool canTransfer, bool hovered)
        {
            if (this.hasItems == hasItems && this.isOpen == isOpen
                && this.canTransfer == canTransfer && this.hovered == hovered)
                return;
            bool glowChanged = this.hasItems != hasItems || this.isOpen != isOpen || this.canTransfer != canTransfer;
            this.hasItems = hasItems;
            this.isOpen = isOpen;
            this.canTransfer = canTransfer;
            this.hovered = hovered;
            MarkDirtyRepaint();
            if (glowChanged) glow.MarkDirtyRepaint();
        }

        public void SetPulse(float alpha)
        {
            alpha = Mathf.Clamp01(alpha);
            if (Mathf.Abs(alpha - shownPulse) < 0.01f) return;
            shownPulse = alpha;
            glow.style.opacity = alpha;
        }

        void Draw(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (r.width <= 4f || r.height <= 12f) return;

            ref readonly var spec = ref HudStyleEngine.Current;
            bool active = hasItems || isOpen;
            int count = BuildTabShape(spec.Style, r, 0f, polyPts);

            // Drop shadow
            if (HudStyleEngine.IsBlade(spec.Style))
            {
                int sc = BuildTabShape(spec.Style, r, 0f, auxPts);
                ShiftPoints(auxPts, sc, new Vector2(3.5f, 4.0f));
                Color shCol = spec.Style == HudVisualStyle.NocturneCrimson
                    ? new Color(0.11f, 0.01f, 0.03f, active ? 0.86f : 0.52f)
                    : spec.Style == HudVisualStyle.NocturneSakura
                        ? new Color(0.05f, 0.01f, 0.11f, active ? 0.86f : 0.52f)
                        : new Color(0.01f, 0.02f, 0.05f, active ? 0.84f : 0.52f);
                DrawSolidPoly(ctx, auxPts, sc, shCol);
            }
            else if (spec.Style == HudVisualStyle.Grimoire)
            {
                int sc = BuildTabShape(spec.Style, r, -2.0f, auxPts);
                ShiftPoints(auxPts, sc, new Vector2(0f, 2.5f));
                DrawSolidPoly(ctx, auxPts, sc, new Color(0f, 0f, 0f, active ? 0.34f : 0.22f));
            }

            // Fill gradient per style & state
            ResolveFillColors(in spec, active, out Color topCol, out Color botCol);
            ChamferFrame.DrawPolygonGradientPublic(ctx, r, polyPts, count, topCol, botCol);

            var p = ctx.painter2D;
            if (spec.Style == HudVisualStyle.Grimoire)
                DrawGrimoire(p, r, count, active);
            else if (HudStyleEngine.IsBlade(spec.Style))
                DrawNocturne(p, r, count, active, in spec);
            else
                DrawChaldea(ctx, p, r, active, in spec);
        }

        void ResolveFillColors(in HudStyleSpec spec, bool active, out Color topCol, out Color botCol)
        {
            if (!active)
            {
                if (spec.Style == HudVisualStyle.Chaldea)
                {
                    topCol = new Color(0.06f, 0.08f, 0.12f, 0.66f);
                    botCol = new Color(0.04f, 0.05f, 0.09f, 0.72f);
                }
                else
                {
                    topCol = HudTheme.Darken(spec.FrameTop, 0.34f);
                    botCol = HudTheme.Darken(spec.FrameBottom, 0.34f);
                    topCol.a = 0.84f;
                    botCol.a = 0.90f;
                }
                return;
            }

            float boost = hovered ? 0.16f : isOpen ? 0.10f : 0f;
            if (spec.Style == HudVisualStyle.Grimoire)
            {
                topCol = HudTheme.Lighten(HudTheme.Hex(0x473310, 0.97f), boost);
                botCol = HudTheme.Lighten(HudTheme.Hex(0x1B1306, 0.99f), boost * 0.7f);
            }
            else if (spec.Style == HudVisualStyle.Nocturne)
            {
                topCol = HudTheme.Lighten(HudTheme.Hex(0x0E3652, 0.98f), boost);
                botCol = HudTheme.Lighten(HudTheme.Hex(0x061425, 0.99f), boost * 0.7f);
            }
            else if (spec.Style == HudVisualStyle.NocturneCrimson)
            {
                topCol = HudTheme.Lighten(HudTheme.Hex(0x4B111C, 0.98f), boost);
                botCol = HudTheme.Lighten(HudTheme.Hex(0x1B060B, 0.99f), boost * 0.7f);
            }
            else if (spec.Style == HudVisualStyle.NocturneSakura)
            {
                topCol = HudTheme.Lighten(HudTheme.Hex(0x3E154E, 0.98f), boost);
                botCol = HudTheme.Lighten(HudTheme.Hex(0x170824, 0.99f), boost * 0.7f);
            }
            else
            {
                topCol = HudTheme.Lighten(new Color(0.20f, 0.17f, 0.10f, 0.90f), boost);
                botCol = HudTheme.Lighten(new Color(0.09f, 0.12f, 0.17f, 0.93f), boost * 0.7f);
            }
        }

        void DrawGrimoire(Painter2D p, Rect r, int count, bool active)
        {
            ref readonly var spec = ref HudStyleEngine.Current;
            StrokeClosed(p, polyPts, count, new Color(0f, 0f, 0f, active ? 0.90f : 0.70f), active ? 2.8f : 2.0f);
            Color rim = !active
                ? new Color(spec.FrameBorder.r, spec.FrameBorder.g, spec.FrameBorder.b, 0.30f)
                : hovered || isOpen ? spec.FrameAccent : HudTheme.Lighten(spec.FrameBorder, 0.24f);
            StrokeClosed(p, polyPts, count, rim, active ? 1.6f : 1.1f);

            if (active && r.width > 14f && r.height > 28f)
            {
                int ic = BuildTabShape(HudVisualStyle.Grimoire, r, 3.0f, auxPts);
                StrokeClosed(p, auxPts, ic, new Color(spec.FrameAccent.r, spec.FrameAccent.g, spec.FrameAccent.b, 0.36f), 0.9f);
                OrnamentDivider.DrawDiamond(p, new Vector2(r.center.x, r.yMin), 2.8f, spec.FrameAccent, fill: true);
                OrnamentDivider.DrawDiamond(p, new Vector2(r.center.x, r.yMax), 2.6f, spec.FrameBorder, fill: true);
            }
        }

        void DrawNocturne(Painter2D p, Rect r, int count, bool active, in HudStyleSpec spec)
        {
            StrokeClosed(p, polyPts, count, new Color(0f, 0f, 0f, active ? 0.92f : 0.72f), active ? 2.6f : 2.0f);
            Color rim = !active
                ? new Color(spec.FrameBorder.r, spec.FrameBorder.g, spec.FrameBorder.b, 0.28f)
                : hovered ? HudTheme.Lighten(spec.FrameBorder, 0.28f) : spec.FrameBorder;
            StrokeClosed(p, polyPts, count, rim, active ? 1.5f : 1.1f);

            if (active && count >= 6)
            {
                p.strokeColor = spec.FrameAccent;
                p.lineWidth = 2.4f;
                p.lineCap = LineCap.Butt;
                p.BeginPath();
                p.MoveTo(polyPts[1]);
                p.LineTo(polyPts[2]);
                p.LineTo(Vector2.Lerp(polyPts[2], polyPts[3], 0.24f));
                p.Stroke();

                p.BeginPath();
                p.MoveTo(Vector2.Lerp(polyPts[2], polyPts[3], 0.76f));
                p.LineTo(polyPts[3]);
                p.LineTo(polyPts[4]);
                p.Stroke();
            }
            _ = r;
        }

        void DrawChaldea(MeshGenerationContext ctx, Painter2D p, Rect r, bool active, in HudStyleSpec spec)
        {
            Color hair = !active
                ? new Color(1f, 1f, 1f, 0.09f)
                : new Color(spec.FrameAccent.r, spec.FrameAccent.g, spec.FrameAccent.b, hovered || isOpen ? 0.68f : 0.45f);
            p.strokeColor = hair;
            p.lineWidth = 1.0f;
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMax));
            p.LineTo(new Vector2(r.xMin, r.yMax));
            p.ClosePath();
            p.Stroke();

            if (!active)
            {
                GradientBar.FillSolidRect(ctx, new Rect(r.xMin, r.yMin, r.width, 1.5f), new Color(1f, 1f, 1f, 0.14f));
                return;
            }

            float stripX = isOpen ? r.xMin : r.xMax - 2.4f;
            GradientBar.FillSolidRect(ctx, new Rect(stripX, r.yMin, 2.4f, r.height), spec.FrameAccent);
            GradientBar.FillSolidRect(ctx, new Rect(r.xMin, r.yMin, r.width, 2.0f), spec.FrameAccent);

            Color cross = new Color(0.92f, 0.95f, 1f, 0.62f);
            DrawReticle(p, new Vector2(r.xMax - 1f, r.yMin + 1f), 3.2f, cross);
            DrawReticle(p, new Vector2(r.xMax - 1f, r.yMax - 1f), 3.2f, cross);
        }

        static int BuildTabShape(HudVisualStyle style, Rect r, float inset, Vector2[] pts)
        {
            float x0 = r.xMin + inset;
            float y0 = r.yMin + inset;
            float x1 = r.xMax - inset;
            float y1 = r.yMax - inset;
            float w = Mathf.Max(0f, x1 - x0);
            float h = Mathf.Max(0f, y1 - y0);

            if (HudStyleEngine.IsBlade(style))
            {
                float slash = Mathf.Min(Mathf.Max(7f - inset * 0.4f, 0f), Mathf.Min(w * 0.42f, h * 0.25f));
                float slant = Mathf.Min(2.2f, w * 0.12f);
                pts[0] = new Vector2(x0 + slant, y0);
                pts[1] = new Vector2(x1 - slash, y0);
                pts[2] = new Vector2(x1, y0 + slash);
                pts[3] = new Vector2(x1 - slant, y1 - slash);
                pts[4] = new Vector2(x1 - slash - slant, y1);
                pts[5] = new Vector2(x0, y1);
                return 6;
            }

            if (style == HudVisualStyle.Chaldea)
            {
                pts[0] = new Vector2(x0, y0);
                pts[1] = new Vector2(x1, y0);
                pts[2] = new Vector2(x1, y1);
                pts[3] = new Vector2(x0, y1);
                return 4;
            }

            float rad = Mathf.Min(Mathf.Max(6.5f - inset * 0.35f, 0f), Mathf.Min(w * 0.40f, h * 0.22f));
            float leftCut = Mathf.Min(2.0f, rad * 0.4f);
            if (rad < 2f)
            {
                pts[0] = new Vector2(x0, y0);
                pts[1] = new Vector2(x1, y0);
                pts[2] = new Vector2(x1, y1);
                pts[3] = new Vector2(x0, y1);
                return 4;
            }

            int idx = 0;
            pts[idx++] = new Vector2(x0, y0 + leftCut);
            pts[idx++] = new Vector2(x0 + leftCut, y0);
            AppendConcave(pts, ref idx, new Vector2(x1, y0), rad, 180f, 90f);
            AppendConcave(pts, ref idx, new Vector2(x1, y1), rad, 270f, 180f);
            pts[idx++] = new Vector2(x0 + leftCut, y1);
            pts[idx++] = new Vector2(x0, y1 - leftCut);
            return idx;
        }

        static void AppendConcave(Vector2[] pts, ref int idx, Vector2 origin, float r, float startDeg, float endDeg)
        {
            const int steps = 5;
            for (int s = 0; s < steps; s++)
            {
                float rad = Mathf.Lerp(startDeg, endDeg, s / (float)(steps - 1)) * Mathf.Deg2Rad;
                pts[idx++] = new Vector2(origin.x + Mathf.Cos(rad) * r, origin.y + Mathf.Sin(rad) * r);
            }
        }

        static void ShiftPoints(Vector2[] pts, int count, Vector2 delta)
        {
            for (int i = 0; i < count; i++) pts[i] += delta;
        }

        static void StrokeClosed(Painter2D p, Vector2[] pts, int count, Color color, float width)
        {
            if (count < 3) return;
            p.strokeColor = color;
            p.lineWidth = width;
            p.lineJoin = LineJoin.Miter;
            p.BeginPath();
            p.MoveTo(pts[0]);
            for (int i = 1; i < count; i++) p.LineTo(pts[i]);
            p.ClosePath();
            p.Stroke();
        }

        static void DrawSolidPoly(MeshGenerationContext ctx, Vector2[] pts, int count, Color color)
        {
            if (count < 3) return;
            var mesh = ctx.Allocate(count + 1, count * 3);
            var c32 = (Color32)color;
            Vector2 center = Vector2.zero;
            for (int i = 0; i < count; i++) center += pts[i];
            center /= count;
            mesh.SetNextVertex(new Vertex { position = new Vector3(center.x, center.y, Vertex.nearZ), tint = c32 });
            for (int i = 0; i < count; i++)
                mesh.SetNextVertex(new Vertex { position = new Vector3(pts[i].x, pts[i].y, Vertex.nearZ), tint = c32 });
            for (ushort i = 0; i < count; i++)
            {
                mesh.SetNextIndex(0);
                mesh.SetNextIndex((ushort)(i + 1));
                mesh.SetNextIndex((ushort)(((i + 1) % count) + 1));
            }
        }

        static void DrawReticle(Painter2D p, Vector2 c, float arm, Color col)
        {
            p.strokeColor = col;
            p.lineWidth = 1.1f;
            p.BeginPath();
            p.MoveTo(new Vector2(c.x - arm, c.y));
            p.LineTo(new Vector2(c.x + arm, c.y));
            p.MoveTo(new Vector2(c.x, c.y - arm));
            p.LineTo(new Vector2(c.x, c.y + arm));
            p.Stroke();
        }
    }
}
