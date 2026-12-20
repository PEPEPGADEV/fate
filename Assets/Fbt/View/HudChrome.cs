using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>Common contract for transient HUD modal overlays managed uniformly by <see cref="GameHud"/>.</summary>
    internal interface IHudModal
    {
        bool IsOpen { get; }
        void Close();
    }

    /// <summary>
    /// Shared HUD projection, timeline-unit resolution, and UI Toolkit layout micro-builders.
    /// </summary>
    internal static class HudChrome
    {
        /// <summary>Spectator perspective color mode: -1 = Team colors (Blue vs Red), 0 = Blue as allies, 1 = Red as allies.</summary>
        public static int SpectatorTeam = -1;

        /// <summary>Optional hero-agnostic texture providers for sealed/torn ability slot overlays and fly-off frames in <see cref="HeroPanel"/>.</summary>
        public static System.Func<Texture2D> SlotSealedOverlayTextureProvider;
        public static System.Func<Texture2D> SlotSealedFlyerFrameTextureProvider;
        public static Texture2D GetSlotSealedOverlayTexture() => SlotSealedOverlayTextureProvider?.Invoke();
        public static Texture2D GetSlotSealedFlyerFrameTexture() => SlotSealedFlyerFrameTextureProvider?.Invoke();

        /// <summary>
        /// Resolves ally/enemy relationship for world coloring (HP bars, rings, chevrons, minimap).
        /// Players see own/allies vs enemies; spectators see Blue vs Red by default or chosen team as allies vs enemies.
        /// </summary>
        public static void ResolveTeamRelation(Unit unit, Unit own, out bool isAlly, out bool isTeamColorMode)
        {
            if (unit == null)
            {
                isAlly = false;
                isTeamColorMode = false;
                return;
            }
            if (own != null)
            {
                isTeamColorMode = false;
                isAlly = unit.Team == own.Team;
                return;
            }
            if (SpectatorTeam == 0 || SpectatorTeam == 1)
            {
                isTeamColorMode = false;
                isAlly = unit.Team == SpectatorTeam;
                return;
            }
            isTeamColorMode = true;
            isAlly = unit.Team == 0;
        }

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

        public static VisualElement El(string name = null, bool ignorePick = true)
        {
            var el = new VisualElement { pickingMode = ignorePick ? PickingMode.Ignore : PickingMode.Position };
            if (!string.IsNullOrEmpty(name)) el.name = name;
            return el;
        }

        public static Label Lbl(string text = "", float size = 12f, Color color = default, FontStyle fontStyle = FontStyle.Normal, bool ignorePick = true)
        {
            var l = new Label(text) { pickingMode = ignorePick ? PickingMode.Ignore : PickingMode.Position };
            l.style.fontSize = size;
            if (color.a > 0f) l.style.color = color;
            if (fontStyle != FontStyle.Normal) l.style.unityFontStyleAndWeight = fontStyle;
            l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0;
            l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0;
            return l;
        }

        public static void MountInHudRoot(VisualElement root, VisualElement overlay, string anchorBefore = "settings-overlay", string fallbackAnchorBefore = "menu")
        {
            var hudRoot = root?.Q("hud-root");
            if (hudRoot == null)
            {
                root?.Add(overlay);
                return;
            }
            var anchor = !string.IsNullOrEmpty(anchorBefore) ? hudRoot.Q(anchorBefore) : null;
            if (anchor == null && !string.IsNullOrEmpty(fallbackAnchorBefore))
                anchor = hudRoot.Q(fallbackAnchorBefore);
            if (anchor != null && anchor.parent == hudRoot)
                hudRoot.Insert(hudRoot.IndexOf(anchor), overlay);
            else
                hudRoot.Add(overlay);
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

        static Camera cachedMainCam;
        static int cachedMainCamFrame = -1;

        /// <summary>Frame-cached Camera.main lookup to avoid repeated tag searches across HUD/View scripts.</summary>
        public static Camera MainCamera
        {
            get
            {
                int frame = Time.frameCount;
                if (cachedMainCamFrame != frame || cachedMainCam == null)
                {
                    cachedMainCam = Camera.main;
                    cachedMainCamFrame = frame;
                }
                return cachedMainCam;
            }
        }

        public static void SetDisplay(VisualElement el, DisplayStyle next)
        {
            if (el != null && el.style.display != next)
                el.style.display = next;
        }

        public static void SetDisplay(VisualElement el, bool visible) =>
            SetDisplay(el, visible ? DisplayStyle.Flex : DisplayStyle.None);

        static readonly EventModifiers[] ButtonClickModifierCombos =
        {
            EventModifiers.Alt,
            EventModifiers.Control,
            EventModifiers.Shift,
            EventModifiers.Alt | EventModifiers.Shift,
            EventModifiers.Control | EventModifiers.Shift,
            EventModifiers.Alt | EventModifiers.Control,
        };

        /// <summary>
        /// Allows a UI Toolkit <see cref="Button"/> to fire <see cref="Button.clicked"/> even while Alt, Ctrl, or Shift
        /// is held (e.g. holding Alt for free cursor in Billy's first-person mode when opening Talents, Grail, or Shop).
        /// </summary>
        public static void AllowModifierClicks(Button button)
        {
            var activators = button?.clickable?.activators;
            if (activators == null) return;
            for (int i = 0; i < ButtonClickModifierCombos.Length; i++)
            {
                var mods = ButtonClickModifierCombos[i];
                bool exists = false;
                for (int j = 0; j < activators.Count; j++)
                {
                    if (activators[j].button == MouseButton.LeftMouse && activators[j].modifiers == mods)
                    {
                        exists = true;
                        break;
                    }
                }
                if (!exists)
                    activators.Add(new ManipulatorActivationFilter { button = MouseButton.LeftMouse, modifiers = mods });
            }
        }

        /// <summary>Applies <see cref="AllowModifierClicks(Button)"/> to every <see cref="Button"/> under <paramref name="root"/>.</summary>
        public static void AllowModifierClicks(VisualElement root)
        {
            if (root == null) return;
            root.Query<Button>().ForEach(AllowModifierClicks);
        }

        /// <summary>Walks up from an event target to its enclosing <see cref="Button"/> and enables modifier-held LMB clicks.</summary>
        public static void AllowModifierClicksOnAncestorButton(VisualElement target)
        {
            for (var el = target; el != null; el = el.parent)
            {
                if (el is Button btn)
                {
                    AllowModifierClicks(btn);
                    return;
                }
            }
        }

        public static void SetVisibility(VisualElement el, Visibility next)
        {
            if (el != null && el.style.visibility != next)
                el.style.visibility = next;
        }

        public static void SetClass(VisualElement el, string className, bool enabled)
        {
            if (el == null || string.IsNullOrEmpty(className)) return;
            if (el.ClassListContains(className) != enabled)
                el.EnableInClassList(className, enabled);
        }

        public static VisualElement AttachSocketOverlay(VisualElement slotHost)
        {
            if (slotHost == null) return null;
            var ov = new VisualElement { pickingMode = PickingMode.Ignore };
            ov.AddToClassList("socket-bevel-overlay");
            ov.style.backgroundImage = new StyleBackground(HudSurfaceTextures.SocketVignette);
            slotHost.Insert(0, ov);
            return ov;
        }
    }

    /// <summary>
    /// Shared semantic color tokens for the HUD.
    /// </summary>
    internal static class HudTheme
    {
        public static readonly Color Ground = Hex(0x0B0E15);
        public static readonly Color PanelColor = Hex(0x111521);
        public static readonly Color PanelSoft = Hex(0x171D2C);
        public static readonly Color Slot = Hex(0x1E2538);
        public static readonly Color SlotEmpty = Hex(0x121622);
        public static readonly Color Ink = Hex(0x07090F);

        public static readonly Color FrameTop = Hex(0x181F33);
        public static readonly Color FrameBottom = Hex(0x090C15);
        public static readonly Color FrameEdge = Hex(0x9C7C38);

        public static readonly Color Line = Hex(0x283044);
        public static readonly Color LineStrong = Hex(0x3B4660);

        public static readonly Color Text = Hex(0xF6F1E5);
        public static readonly Color Muted = Hex(0xAEB6C8);
        public static readonly Color Steel = Hex(0xC6CEE0);

        public static readonly Color Gold = Hex(0xF2C65E);
        public static readonly Color GoldBright = Hex(0xFFE49C);
        public static readonly Color GoldDark = Hex(0x33280E);
        public static readonly Color GoldLine = Hex(0x9C7C38);

        public static readonly Color Crimson = Hex(0xE83E4C);
        public static readonly Color CrimsonSoft = Hex(0xFF9490);
        public static readonly Color CrimsonDark = Hex(0x3A1318);
        public static readonly Color CrimsonLine = Hex(0xBE424C);
        public static readonly Color Enemy = Hex(0xE04850);

        public static readonly Color Health = Hex(0x5AE272);
        public static readonly Color HealthFill = Hex(0x32B852);
        public static readonly Color Mana = Hex(0x52A8FF);
        public static readonly Color ManaSoft = Hex(0xB0D6FF);
        public static readonly Color ManaDark = Hex(0x12264A);
        public static readonly Color ManaFill = Hex(0x3382E8);

        public static readonly Color OverchargeFill = Hex(0xE8AE32);
        public static readonly Color ShinFill = Hex(0xE2A42A);
        public static readonly Color ShinActiveFill = Hex(0xFFA21F);
        public static readonly Color ComboFill = Hex(0xA45CFF);
        public static readonly Color SealsFill = Hex(0xDC3E4C);
        public static readonly Color HarmonyFill = Hex(0x2EB89A);
        public static readonly Color DestructionFill = Hex(0xD94238);
        public static readonly Color FightingSpiritFill = Hex(0xC8D8EC);
        public static readonly Color VengeanceFill = Hex(0xA64DFF);
        public static readonly Color BarrierFill = Hex(0x3DA6FF);
        public static readonly Color InkFill = Hex(0x1FD68A);
        public static readonly Color PortalChargesFill = Hex(0xFCCE4C);
        public static readonly Color TohnoFill = Hex(0x3D8CE8);
        public static readonly Color NanayaFill = Hex(0xD93244);
        public static readonly Color LowHealthFill = Hex(0xCF3836);
        public static readonly Color MysteryHealthFill = Hex(0x0B0C10);

        public static Color Hex(int rgb, float alpha = 1f) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, alpha);

        public static Color Lighten(Color c, float amount) =>
            new Color(Mathf.Lerp(c.r, 1f, amount), Mathf.Lerp(c.g, 1f, amount), Mathf.Lerp(c.b, 1f, amount), c.a);

        public static Color Darken(Color c, float amount) =>
            new Color(c.r * (1f - amount), c.g * (1f - amount), c.b * (1f - amount), c.a);
    }

    /// <summary>
    /// Style-polymorphic architectural panel geometry:
    /// - Grimoire («Святой Грааль»): concave gothic scalloped reliquary corners, double gilded rule &amp; protruding diamond finials;
    /// - Nocturne («Клинок Фуюки»): sheared parallelogram / asymmetric katana polygon with hard solid offset drop-shadow &amp; diagonal slash ticks;
    /// - Chaldea («Атлас Халдеи»): frameless smoked-glass plane with luminous top telemetry bar &amp; crisp '+' corner registration reticles.
    /// </summary>
    internal sealed class ChamferFrame : VisualElement
    {
        const int MaxPolyPts = 28;
        readonly Vector2[] polyPts = new Vector2[MaxPolyPts];
        readonly Vector2[] innerPts = new Vector2[MaxPolyPts];
        readonly bool hasCustomTopBottom;
        readonly Color customTop, customBottom;
        Color borderColor;
        Color accentColor;
        bool hasSemanticOverride;
        readonly float cut;
        readonly float shadow;
        readonly float sheen;
        readonly bool fillInterior;

        public ChamferFrame(
            float cut = 10f,
            Color? border = null,
            Color? accent = null,
            float shadow = 6f,
            float sheen = 0.08f,
            Color? top = null,
            Color? bottom = null,
            bool fillInterior = true)
        {
            this.cut = cut;
            borderColor = border ?? HudTheme.FrameEdge;
            accentColor = accent ?? Color.clear;
            this.shadow = shadow;
            this.sheen = sheen;
            this.fillInterior = fillInterior;
            hasCustomTopBottom = top.HasValue || bottom.HasValue;
            customTop = top ?? HudTheme.FrameTop;
            customBottom = bottom ?? HudTheme.FrameBottom;
            hasSemanticOverride = border.HasValue && border.Value != HudTheme.FrameEdge && border.Value != HudTheme.Gold && border.Value != HudTheme.GoldLine;

            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0f;
            style.right = 0f;
            style.top = 0f;
            style.bottom = 0f;
            HudStyleEngine.RegisterPainted(this);
            generateVisualContent += Draw;
        }

        public static ChamferFrame Attach(
            VisualElement host,
            float cut = 10f,
            Color? border = null,
            Color? accent = null,
            float shadow = 6f,
            float sheen = 0.08f,
            bool fillInterior = true)
        {
            if (host == null) return null;
            var frame = new ChamferFrame(cut, border, accent, shadow, sheen, fillInterior: fillInterior);
            host.Insert(0, frame);
            return frame;
        }

        public void SetColors(Color border, Color accent)
        {
            bool nextSemantic = border != HudTheme.FrameEdge && border != HudTheme.Gold && border != HudTheme.GoldLine;
            if (borderColor == border && accentColor == accent && hasSemanticOverride == nextSemantic) return;
            borderColor = border;
            accentColor = accent;
            hasSemanticOverride = nextSemantic;
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext ctx)
        {
            var rect = contentRect;
            if (rect.width <= 4f || rect.height <= 4f) return;

            ref readonly var spec = ref HudStyleEngine.Current;
            Color topCol = hasCustomTopBottom ? customTop : spec.FrameTop;
            Color botCol = hasCustomTopBottom ? customBottom : spec.FrameBottom;
            Color rimCol = hasSemanticOverride ? borderColor
                : (borderColor == HudTheme.Gold ? HudTheme.Lighten(spec.FrameBorder, 0.22f) : spec.FrameBorder);
            Color accCol = accentColor.a <= 0.001f ? Color.clear
                : (hasSemanticOverride ? accentColor : spec.FrameAccent);

            int count = BuildShape(spec.Style, rect, cut, 0f, polyPts);

            if (shadow > 0f && fillInterior)
            {
                if (HudStyleEngine.IsBlade(spec.Style))
                {
                    // Bold hard-offset anime fighter shadow block (Guilty Gear / Persona style)
                    int sc = BuildShape(spec.Style, rect, cut, 0f, innerPts);
                    ShiftPoints(innerPts, sc, new Vector2(4.5f, 5.0f));
                    Color shCol = spec.Style == HudVisualStyle.NocturneCrimson
                        ? new Color(0.11f, 0.01f, 0.03f, 0.86f)
                        : spec.Style == HudVisualStyle.NocturneSakura
                            ? new Color(0.05f, 0.01f, 0.11f, 0.86f)
                            : new Color(0.01f, 0.02f, 0.05f, 0.84f);
                    DrawSolidPolygon(ctx, innerPts, sc, shCol);
                }
                else
                {
                    int sc = BuildShape(spec.Style, rect, cut, -shadow * 0.55f, innerPts);
                    ShiftPoints(innerPts, sc, new Vector2(0f, shadow * 0.55f));
                    DrawSolidPolygon(ctx, innerPts, sc, new Color(0f, 0f, 0f, 0.34f));
                }
            }

            if (fillInterior)
                DrawGradientPolygon(ctx, rect, polyPts, count, topCol, botCol);

            var p = ctx.painter2D;
            if (spec.Style == HudVisualStyle.Grimoire)
            {
                DrawGrimoireDecor(ctx, p, rect, polyPts, count, rimCol, accCol);
            }
            else if (HudStyleEngine.IsBlade(spec.Style))
            {
                DrawNocturneDecor(ctx, p, rect, polyPts, count, rimCol, accCol);
            }
            else
            {
                DrawChaldeaDecor(ctx, p, rect, rimCol, accCol);
            }
        }

        void DrawGrimoireDecor(MeshGenerationContext ctx, Painter2D p, Rect rect, Vector2[] pts, int count, Color rimCol, Color accCol)
        {
            if (sheen > 0f && rect.height > 16f)
            {
                float c = Mathf.Min(cut, Mathf.Min(rect.width, rect.height) * 0.35f);
                Color sTop = new Color(1f, 0.92f, 0.72f, sheen * 0.9f);
                Color sBot = new Color(1f, 0.92f, 0.72f, 0f);
                DrawQuadGradient(ctx,
                    new Vector2(rect.xMin + c, rect.yMin + 1.5f),
                    new Vector2(rect.xMax - c, rect.yMin + 1.5f),
                    new Vector2(rect.xMax - 4f, rect.yMin + Mathf.Min(28f, rect.height * 0.4f)),
                    new Vector2(rect.xMin + 4f, rect.yMin + Mathf.Min(28f, rect.height * 0.4f)),
                    sTop, sTop, sBot, sBot);
            }

            StrokeClosed(p, pts, count, new Color(0f, 0f, 0f, 0.90f), 3.2f);
            StrokeClosed(p, pts, count, rimCol, 1.6f);

            if (rect.width > 36f && rect.height > 28f)
            {
                int ic = BuildShape(HudVisualStyle.Grimoire, rect, cut, 4.0f, innerPts);
                Color innerCol = hasSemanticOverride
                    ? new Color(rimCol.r, rimCol.g, rimCol.b, 0.32f)
                    : HudStyleEngine.Current.FrameInnerLine;
                StrokeClosed(p, innerPts, ic, innerCol, 1.0f);
            }

            Color fin = accCol.a > 0.001f ? accCol : HudTheme.Lighten(rimCol, 0.25f);
            if (rect.width >= 96f && rect.height >= 42f)
            {
                OrnamentDivider.DrawDiamond(p, new Vector2(rect.center.x, rect.yMin), 3.8f, fin, fill: true);
                if (rect.height >= 90f)
                    OrnamentDivider.DrawDiamond(p, new Vector2(rect.center.x, rect.yMax), 3.2f, rimCol, fill: true);
            }
        }

        void DrawNocturneDecor(MeshGenerationContext ctx, Painter2D p, Rect rect, Vector2[] pts, int count, Color rimCol, Color accCol)
        {
            StrokeClosed(p, pts, count, new Color(0f, 0f, 0f, 0.92f), 2.8f);
            StrokeClosed(p, pts, count, rimCol, 1.5f);

            Color fang = accCol.a > 0.001f ? accCol : HudStyleEngine.Current.FrameAccent;
            // Bold top-left diagonal katana highlight & bottom-right crimson slash bar
            if (count >= 6)
            {
                p.strokeColor = fang;
                p.lineWidth = 2.8f;
                p.lineCap = LineCap.Butt;
                p.BeginPath();
                p.MoveTo(pts[5]);
                p.LineTo(pts[0]);
                p.LineTo(Vector2.Lerp(pts[0], pts[1], Mathf.Clamp01(48f / Mathf.Max(1f, rect.width))));
                p.Stroke();

                p.BeginPath();
                p.MoveTo(pts[2]);
                p.LineTo(pts[3]);
                p.LineTo(Vector2.Lerp(pts[3], pts[4], Mathf.Clamp01(42f / Mathf.Max(1f, rect.width))));
                p.Stroke();
            }

            // Speed-slash accent ticks in top-right header corner on medium/large panels
            if (rect.width >= 180f && rect.height >= 48f)
            {
                p.strokeColor = new Color(fang.r, fang.g, fang.b, 0.78f);
                p.lineWidth = 2.0f;
                for (int i = 0; i < 3; i++)
                {
                    float sx = rect.xMax - 18f - i * 6.5f;
                    p.BeginPath();
                    p.MoveTo(new Vector2(sx, rect.yMin + 9f));
                    p.LineTo(new Vector2(sx + 4.5f, rect.yMin + 2.5f));
                    p.Stroke();
                }
            }
            _ = ctx;
        }

        void DrawChaldeaDecor(MeshGenerationContext ctx, Painter2D p, Rect rect, Color rimCol, Color accCol)
        {
            // Hairline smoked-glass border (subtle, never boxy)
            Color hair = hasSemanticOverride
                ? new Color(rimCol.r, rimCol.g, rimCol.b, 0.55f)
                : new Color(1f, 1f, 1f, 0.13f);
            p.strokeColor = hair;
            p.lineWidth = 1.0f;
            p.BeginPath();
            p.MoveTo(new Vector2(rect.xMin, rect.yMin));
            p.LineTo(new Vector2(rect.xMax, rect.yMin));
            p.LineTo(new Vector2(rect.xMax, rect.yMax));
            p.LineTo(new Vector2(rect.xMin, rect.yMax));
            p.ClosePath();
            p.Stroke();

            // Luminous 2px top telemetry accent strip
            Color barCol = hasSemanticOverride ? rimCol : (accCol.a > 0.001f ? accCol : HudStyleEngine.Current.FrameAccent);
            float barW = Mathf.Min(rect.width * 0.36f, 96f);
            GradientBar.FillSolidRect(ctx, new Rect(rect.xMin, rect.yMin, barW, 2.2f), barCol);

            // Precision '+' corner registration reticles
            if (rect.width >= 70f && rect.height >= 36f)
            {
                Color cross = new Color(0.88f, 0.93f, 1f, 0.52f);
                DrawReticleCross(p, new Vector2(rect.xMax - 1f, rect.yMin + 1f), 4.0f, cross);
                DrawReticleCross(p, new Vector2(rect.xMin + 1f, rect.yMax - 1f), 4.0f, cross);
                DrawReticleCross(p, new Vector2(rect.xMax - 1f, rect.yMax - 1f), 4.0f, cross);
            }
        }

        static void DrawReticleCross(Painter2D p, Vector2 c, float arm, Color col)
        {
            p.strokeColor = col;
            p.lineWidth = 1.2f;
            p.BeginPath();
            p.MoveTo(new Vector2(c.x - arm, c.y));
            p.LineTo(new Vector2(c.x + arm, c.y));
            p.MoveTo(new Vector2(c.x, c.y - arm));
            p.LineTo(new Vector2(c.x, c.y + arm));
            p.Stroke();
        }

        static int BuildShape(HudVisualStyle style, Rect rect, float cutValue, float inset, Vector2[] pts)
        {
            float x0 = rect.xMin + inset;
            float y0 = rect.yMin + inset;
            float x1 = rect.xMax - inset;
            float y1 = rect.yMax - inset;
            float w = Mathf.Max(0f, x1 - x0);
            float h = Mathf.Max(0f, y1 - y0);

            if (HudStyleEngine.IsBlade(style))
            {
                // Visibly slanted asymmetric katana polygon: bold TL & BR diagonal slashes + slight horizontal shear
                float slash = Mathf.Min(Mathf.Max(cutValue * 1.45f - inset * 0.4f, 0f), Mathf.Min(w, h) * 0.45f);
                float slant = Mathf.Min(8f, h * 0.12f);
                pts[0] = new Vector2(x0 + slash + slant, y0);
                pts[1] = new Vector2(x1, y0);
                pts[2] = new Vector2(x1 - slant * 0.5f, y1 - slash);
                pts[3] = new Vector2(x1 - slash - slant, y1);
                pts[4] = new Vector2(x0, y1);
                pts[5] = new Vector2(x0 + slant * 0.5f, y0 + slash);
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

            // Grimoire: Concave gothic scalloped corners (4 inward quarter-arcs of 5 points each = 20 pts)
            float r = Mathf.Min(Mathf.Max(cutValue * 1.05f - inset * 0.35f, 0f), Mathf.Min(w, h) * 0.38f);
            if (r < 2f)
            {
                pts[0] = new Vector2(x0, y0);
                pts[1] = new Vector2(x1, y0);
                pts[2] = new Vector2(x1, y1);
                pts[3] = new Vector2(x0, y1);
                return 4;
            }

            int idx = 0;
            // Top-Left concave scoop (center at x0, y0: from 90 deg -> 0 deg => (x0, y0+r) -> (x0+r, y0))
            AppendConcaveCorner(pts, ref idx, new Vector2(x0, y0), r, 90f, 0f);
            // Top-Right concave scoop (center at x1, y0: from 180 deg -> 90 deg => (x1-r, y0) -> (x1, y0+r))
            AppendConcaveCorner(pts, ref idx, new Vector2(x1, y0), r, 180f, 90f);
            // Bottom-Right concave scoop (center at x1, y1: from 270 deg -> 180 deg => (x1, y1-r) -> (x1-r, y1))
            AppendConcaveCorner(pts, ref idx, new Vector2(x1, y1), r, 270f, 180f);
            // Bottom-Left concave scoop (center at x0, y1: from 360 deg -> 270 deg => (x0+r, y1) -> (x0, y1-r))
            AppendConcaveCorner(pts, ref idx, new Vector2(x0, y1), r, 360f, 270f);
            return idx;
        }

        static void AppendConcaveCorner(Vector2[] pts, ref int idx, Vector2 cornerOrigin, float r, float startDeg, float endDeg)
        {
            const int steps = 5;
            for (int s = 0; s < steps; s++)
            {
                float t = s / (float)(steps - 1);
                float rad = Mathf.Lerp(startDeg, endDeg, t) * Mathf.Deg2Rad;
                pts[idx++] = new Vector2(cornerOrigin.x + Mathf.Cos(rad) * r, cornerOrigin.y + Mathf.Sin(rad) * r);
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

        static void DrawSolidPolygon(MeshGenerationContext ctx, Vector2[] pts, int count, Color color)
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

        internal static void StrokeClosedPublic(Painter2D p, Vector2[] pts, int count, Color color, float width) =>
            StrokeClosed(p, pts, count, color, width);

        internal static void DrawSolidPolygonPublic(MeshGenerationContext ctx, Vector2[] pts, int count, Color color) =>
            DrawSolidPolygon(ctx, pts, count, color);

        internal static void DrawPolygonGradientPublic(MeshGenerationContext ctx, Rect rect, Vector2[] pts, int count, Color top, Color bottom) =>
            DrawGradientPolygon(ctx, rect, pts, count, top, bottom);

        static void DrawGradientPolygon(MeshGenerationContext ctx, Rect rect, Vector2[] pts, int count, Color top, Color bottom)
        {
            if (count < 3) return;
            var mesh = ctx.Allocate(count + 1, count * 3);
            float invH = 1f / Mathf.Max(rect.height, 0.001f);
            Vector2 center = rect.center;
            Color mid = Color.Lerp(top, bottom, Mathf.Clamp01((center.y - rect.yMin) * invH));

            mesh.SetNextVertex(new Vertex { position = new Vector3(center.x, center.y, Vertex.nearZ), tint = (Color32)mid });
            for (int i = 0; i < count; i++)
            {
                float t = Mathf.Clamp01((pts[i].y - rect.yMin) * invH);
                mesh.SetNextVertex(new Vertex { position = new Vector3(pts[i].x, pts[i].y, Vertex.nearZ), tint = (Color32)Color.Lerp(top, bottom, t) });
            }

            for (ushort i = 0; i < count; i++)
            {
                mesh.SetNextIndex(0);
                mesh.SetNextIndex((ushort)(i + 1));
                mesh.SetNextIndex((ushort)(((i + 1) % count) + 1));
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
}
