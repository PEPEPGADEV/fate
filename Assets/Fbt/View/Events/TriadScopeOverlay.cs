using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Full-screen AWP sniper-scope blackout overlay for the Round 16 Triad Duel
    /// <see cref="TriadRole.Hands"/> pilot:
    /// - Masks everything outside the central circular aperture in deep pitch-black
    ///   (mounted above <c>#unit-bars</c> and <c>#combat-text</c> so floating enemy bars never leak);
    /// - Draws a crisp optical tube vignette, machined scope ring, classic duplex AWP crosshair with
    ///   mil-dot range ticks, crimson target-lock brackets when hovering an enemy, and a subtle rim
    ///   compass chevron pointing back toward the allied Duelist hero whenever the hero is outside the lens.
    /// </summary>
    internal sealed class TriadScopeOverlay
    {
        internal const float LensHeightFraction = 0.268f;
        const int CircleSegments = 72;

        static readonly Color BlackoutColor = new Color(0.008f, 0.010f, 0.016f, 1.0f);
        static readonly Color RimOuterColor = new Color(0.04f, 0.06f, 0.09f, 0.98f);
        static readonly Color RimHighlightColor = new Color(0.24f, 0.86f, 0.98f, 0.44f);
        static readonly Color RimLockHighlightColor = new Color(1.00f, 0.34f, 0.32f, 0.68f);
        static readonly Color RimDamagedHighlightColor = new Color(1.00f, 0.50f, 0.16f, 0.82f);
        static readonly Color HairlineColor = new Color(0.02f, 0.03f, 0.05f, 0.94f);
        static readonly Color DuplexBarColor = new Color(0.015f, 0.020f, 0.030f, 0.98f);
        static readonly Color CenterIdleColor = new Color(0.28f, 0.92f, 1.00f, 0.96f);
        static readonly Color CenterLockColor = new Color(1.00f, 0.28f, 0.26f, 1.00f);
        static readonly Color CenterOutlineColor = new Color(0.02f, 0.03f, 0.05f, 0.96f);
        static readonly Color AllyChevronColor = new Color(0.32f, 0.94f, 0.58f, 0.92f);
        static readonly Color AllyChevronBorder = new Color(0.02f, 0.06f, 0.04f, 0.95f);

        readonly VisualElement root;
        readonly VisualElement canvas;
        readonly VisualElement telemetryRow;
        readonly Label zoomLabel;
        readonly Label lockLabel;
        readonly Label damageLabel;
        readonly HudMeshBuilder mb = new HudMeshBuilder(2048, 6144);
        readonly Vector2[] triPts = new Vector2[3];

        bool visible;
        bool targetLocked;
        bool gunDamaged;
        bool freeCursor;
        bool hasAllyChevron;
        float allyChevronAngle;
        int shownZoomTenths = -1;
        bool shownTargetLocked;
        bool shownGunDamaged;
        bool shownFreeCursor;
        float lastChevronAngle = float.NaN;
        bool lastHasAllyChevron;
        float lastTelemetryTop = float.NaN;

        public bool IsVisible => visible;

        public TriadScopeOverlay(VisualElement hudRoot)
        {
            if (hudRoot == null) return;

            root = new VisualElement { name = "triad-scope-overlay", pickingMode = PickingMode.Ignore };
            root.StretchToParentSize();
            root.style.overflow = Overflow.Hidden;
            root.style.display = DisplayStyle.None;

            canvas = new VisualElement { pickingMode = PickingMode.Ignore };
            canvas.StretchToParentSize();
            canvas.generateVisualContent += DrawScope;
            root.Add(canvas);

            telemetryRow = HudChrome.Row();
            telemetryRow.style.position = Position.Absolute;
            telemetryRow.style.left = 0f;
            telemetryRow.style.right = 0f;
            telemetryRow.style.justifyContent = Justify.Center;
            telemetryRow.style.alignItems = Align.Center;
            telemetryRow.style.top = 706f;

            zoomLabel = HudChrome.Lbl("ПРИЦЕЛ · 1.4×", 10.5f, new Color(0.76f, 0.92f, 0.98f, 0.92f), FontStyle.Bold);
            zoomLabel.style.letterSpacing = 1.0f;
            HudChrome.StyleBox(
                zoomLabel,
                padV: 2f,
                padH: 9f,
                bg: new Color(0.03f, 0.05f, 0.08f, 0.90f),
                border: new Color(0.24f, 0.86f, 0.98f, 0.42f),
                radius: 4f);
            telemetryRow.Add(zoomLabel);

            lockLabel = HudChrome.Lbl("ЦЕЛЬ ЗАХВАЧЕНА", 10.5f, new Color(1.00f, 0.78f, 0.74f, 1f), FontStyle.Bold);
            lockLabel.style.letterSpacing = 0.9f;
            lockLabel.style.marginLeft = 8f;
            lockLabel.style.display = DisplayStyle.None;
            HudChrome.StyleBox(
                lockLabel,
                padV: 2f,
                padH: 9f,
                bg: new Color(0.24f, 0.05f, 0.06f, 0.94f),
                border: new Color(1.00f, 0.34f, 0.32f, 0.78f),
                radius: 4f);
            telemetryRow.Add(lockLabel);

            damageLabel = HudChrome.Lbl("НАВОДЧИК КОНТУЖЕН · ПРИЦЕЛ ТРЯСЁТСЯ И ЗАМЕДЛЕН", 10.5f, new Color(1.00f, 0.84f, 0.58f, 1f), FontStyle.Bold);
            damageLabel.style.letterSpacing = 0.85f;
            damageLabel.style.marginLeft = 8f;
            damageLabel.style.display = DisplayStyle.None;
            HudChrome.StyleBox(
                damageLabel,
                padV: 2f,
                padH: 9f,
                bg: new Color(0.28f, 0.08f, 0.04f, 0.95f),
                border: new Color(1.00f, 0.50f, 0.16f, 0.88f),
                radius: 4f);
            telemetryRow.Add(damageLabel);

            root.Add(telemetryRow);

            // Insert immediately after #combat-text so the darkness masks 3D world, ground overlays,
            // floating unit HP bars, and damage pops outside the lens, while keeping HUD bars & dock crisp on top.
            var combatText = hudRoot.Q("combat-text");
            if (combatText != null && combatText.parent == hudRoot)
                hudRoot.Insert(hudRoot.IndexOf(combatText) + 1, root);
            else
                hudRoot.Add(root);
        }

        public void Dispose()
        {
            if (canvas != null)
                canvas.generateVisualContent -= DrawScope;
            root?.RemoveFromHierarchy();
        }

        public void Update(
            Simulation world,
            Unit duelist,
            UnitViews views,
            bool active,
            bool isTargetLocked,
            bool isFreeCursor,
            float zoomPercent,
            bool isGunDamaged = false)
        {
            if (root == null) return;
            if (!active || world == null)
            {
                if (visible)
                {
                    visible = false;
                    HudChrome.SetDisplay(root, DisplayStyle.None);
                }
                return;
            }

            if (!visible)
            {
                visible = true;
                HudChrome.SetDisplay(root, DisplayStyle.Flex);
                canvas.MarkDirtyRepaint();
            }

            float zoomMult = 100f / Mathf.Clamp(zoomPercent, 35f, 150f);
            int zoomTenths = Mathf.RoundToInt(zoomMult * 10f);
            if (zoomTenths != shownZoomTenths)
            {
                shownZoomTenths = zoomTenths;
                zoomLabel.text = $"ПРИЦЕЛ · {(zoomTenths * 0.1f):0.0}×";
            }

            if (isTargetLocked != shownTargetLocked)
            {
                shownTargetLocked = isTargetLocked;
                HudChrome.SetDisplay(lockLabel, isTargetLocked);
            }

            if (isGunDamaged != shownGunDamaged)
            {
                shownGunDamaged = isGunDamaged;
                HudChrome.SetDisplay(damageLabel, isGunDamaged);
            }

            // Compute allied Duelist direction chevron whenever the allied hero lies outside the scope lens.
            bool nextHasChevron = false;
            float nextChevronAng = 0f;
            var cam = HudChrome.MainCamera;
            var rect = canvas.contentRect;
            if (cam != null && duelist != null && duelist.IsAlive && rect.width > 10f && rect.height > 10f)
            {
                float lensR = ComputeLensRadius(rect);
                var duelistTr = views != null ? views.Drawn(duelist.Id, out _) : null;
                Vector3 heroWs = duelistTr != null ? duelistTr.position : WorldScale.ToWorld(duelist.Position);
                if (HudChrome.TryWorldToLocal(canvas, cam, heroWs + Vector3.up * 0.9f, out var localPt))
                {
                    var delta = localPt - new Vector2(rect.width * 0.5f, rect.height * 0.5f);
                    if (delta.sqrMagnitude > (lensR * 0.96f) * (lensR * 0.96f))
                    {
                        nextHasChevron = true;
                        nextChevronAng = Mathf.Atan2(delta.y, delta.x);
                    }
                }
                else
                {
                    var vp = cam.WorldToViewportPoint(heroWs + Vector3.up * 0.9f);
                    float sx = vp.z < 0f ? 1f - vp.x : vp.x;
                    float sy = 1f - (vp.z < 0f ? 1f - vp.y : vp.y);
                    var dir = new Vector2((sx - 0.5f) * rect.width, (sy - 0.5f) * rect.height);
                    if (dir.sqrMagnitude > 1e-4f)
                    {
                        nextHasChevron = true;
                        nextChevronAng = Mathf.Atan2(dir.y, dir.x);
                    }
                }

                float desiredTop = Mathf.Round(rect.height * 0.5f + lensR + 8f);
                if (float.IsNaN(lastTelemetryTop) || Mathf.Abs(desiredTop - lastTelemetryTop) > 1f)
                {
                    lastTelemetryTop = desiredTop;
                    telemetryRow.style.top = desiredTop;
                }
            }

            bool dirty = isTargetLocked != targetLocked
                || isGunDamaged != gunDamaged
                || (isGunDamaged && !VfxPlayer.Paused)
                || isFreeCursor != freeCursor
                || nextHasChevron != hasAllyChevron
                || (nextHasChevron && (float.IsNaN(lastChevronAngle) || Mathf.Abs(Mathf.DeltaAngle(lastChevronAngle * Mathf.Rad2Deg, nextChevronAng * Mathf.Rad2Deg)) > 1.2f));
            targetLocked = isTargetLocked;
            gunDamaged = isGunDamaged;
            freeCursor = isFreeCursor;
            hasAllyChevron = nextHasChevron;
            allyChevronAngle = nextChevronAng;

            if (dirty || isFreeCursor != shownFreeCursor)
            {
                shownFreeCursor = isFreeCursor;
                lastHasAllyChevron = nextHasChevron;
                lastChevronAngle = nextHasChevron ? nextChevronAng : float.NaN;
                canvas.MarkDirtyRepaint();
            }
        }

        static float ComputeLensRadius(Rect rect) =>
            Mathf.Clamp(rect.height * LensHeightFraction, 150f, rect.width * 0.36f);

        void DrawScope(MeshGenerationContext ctx)
        {
            var rect = canvas.contentRect;
            if (rect.width <= 4f || rect.height <= 4f) return;

            var c = new Vector2(rect.width * 0.5f, rect.height * 0.5f);
            float r = ComputeLensRadius(rect);
            float outerR = Mathf.Sqrt(c.x * c.x + c.y * c.y) + 12f;

            Vector2 jitter = Vector2.zero;
            if (gunDamaged)
            {
                float t = Time.unscaledTime;
                jitter = new Vector2(
                    Mathf.Sin(t * 27.5f) * 3.4f + Mathf.Sin(t * 43.2f + 1.1f) * 1.9f,
                    Mathf.Cos(t * 31.1f + 0.5f) * 3.4f + Mathf.Cos(t * 47.8f + 2.0f) * 1.9f);
            }
            var cc = c + jitter;

            mb.Clear();

            // 1. Pitch-black surround outside the circular AWP lens.
            AddAnnulusGradient(c, r, outerR, BlackoutColor, BlackoutColor, CircleSegments);

            // 2. Smooth optical-tube inner glass vignette near the lens perimeter.
            AddAnnulusGradient(c, r * 0.78f, r * 0.93f, new Color(0.01f, 0.014f, 0.022f, 0f), new Color(0.01f, 0.014f, 0.022f, 0.42f), CircleSegments);
            AddAnnulusGradient(c, r * 0.93f, r + 0.5f, new Color(0.01f, 0.014f, 0.022f, 0.42f), new Color(0.01f, 0.013f, 0.020f, 0.97f), CircleSegments);

            // 3. Machined scope tube rim + subtle cyan/crimson/amber optical edge glow.
            Color rimAccent = gunDamaged ? RimDamagedHighlightColor
                : targetLocked ? RimLockHighlightColor
                : RimHighlightColor;
            var rimC = c + jitter * 0.35f;
            AddAnnulusGradient(rimC, r - 1.5f, r + 3.2f, RimOuterColor, RimOuterColor, CircleSegments);
            AddAnnulusGradient(rimC, r - 1.0f, r + 1.0f, rimAccent, rimAccent, CircleSegments);
            AddAnnulusGradient(rimC, r + 5.0f, r + 6.4f, new Color(rimAccent.r, rimAccent.g, rimAccent.b, rimAccent.a * 0.45f),
                new Color(rimAccent.r, rimAccent.g, rimAccent.b, rimAccent.a * 0.45f), CircleSegments);

            float crosshairAlpha = freeCursor ? 0.45f : 1f;
            var hairCol = new Color(HairlineColor.r, HairlineColor.g, HairlineColor.b, HairlineColor.a * crosshairAlpha);
            var barCol = new Color(DuplexBarColor.r, DuplexBarColor.g, DuplexBarColor.b, DuplexBarColor.a * crosshairAlpha);

            // 4. Classic AWP duplex crosshair: razor-thin central hairlines + heavy outer stadia posts.
            float postStart = r * 0.48f;
            // Full-span fine hairlines (with a tiny gap right at the center dot)
            float centerGap = 5.5f;
            mb.AddRectFilled(new Rect(cc.x - r, cc.y - 0.65f, r - centerGap, 1.3f), hairCol);
            mb.AddRectFilled(new Rect(cc.x + centerGap, cc.y - 0.65f, r - centerGap, 1.3f), hairCol);
            mb.AddRectFilled(new Rect(cc.x - 0.65f, cc.y - r, 1.3f, r - centerGap), hairCol);
            mb.AddRectFilled(new Rect(cc.x - 0.65f, cc.y + centerGap, 1.3f, r - centerGap), hairCol);

            // Heavy AWP duplex stadia bars on left, right, and bottom (plus shorter top mount bar)
            float barThick = 4.0f;
            mb.AddRectFilled(new Rect(cc.x - r, cc.y - barThick * 0.5f, r - postStart, barThick), barCol);
            mb.AddRectFilled(new Rect(cc.x + postStart, cc.y - barThick * 0.5f, r - postStart, barThick), barCol);
            mb.AddRectFilled(new Rect(cc.x - barThick * 0.5f, cc.y + postStart, barThick, r - postStart), barCol);
            float topPostStart = r * 0.68f;
            mb.AddRectFilled(new Rect(cc.x - barThick * 0.5f, cc.y - r, barThick, r - topPostStart), barCol);

            // Mil-dot rangefinder ticks along all 4 central arms
            const int ticks = 4;
            for (int i = 1; i <= ticks; i++)
            {
                float d = Mathf.Lerp(22f, postStart - 12f, (i - 1) / (float)(ticks - 1));
                float halfLen = (i % 2 == 0) ? 5.5f : 3.5f;
                mb.AddRectFilled(new Rect(cc.x - d - 0.6f, cc.y - halfLen, 1.2f, halfLen * 2f), hairCol);
                mb.AddRectFilled(new Rect(cc.x + d - 0.6f, cc.y - halfLen, 1.2f, halfLen * 2f), hairCol);
                mb.AddRectFilled(new Rect(cc.x - halfLen, cc.y - d - 0.6f, halfLen * 2f, 1.2f), hairCol);
                mb.AddRectFilled(new Rect(cc.x - halfLen, cc.y + d - 0.6f, halfLen * 2f, 1.2f), hairCol);
            }

            // 5. Center precision dot + crimson lock brackets on enemy hover.
            Color dotCol = targetLocked ? CenterLockColor : CenterIdleColor;
            dotCol.a *= crosshairAlpha;
            var outCol = new Color(CenterOutlineColor.r, CenterOutlineColor.g, CenterOutlineColor.b, CenterOutlineColor.a * crosshairAlpha);
            mb.AddDisc(cc, 3.8f, outCol, 16);
            mb.AddDisc(cc, 2.3f, dotCol, 16);

            if (targetLocked && !freeCursor)
            {
                float br = 16f;
                float arm = 7f;
                float bw = 2.0f;
                // 4 corner lock brackets around the center reticle
                mb.AddRectFilled(new Rect(cc.x - br, cc.y - br, arm, bw), CenterLockColor);
                mb.AddRectFilled(new Rect(cc.x - br, cc.y - br, bw, arm), CenterLockColor);
                mb.AddRectFilled(new Rect(cc.x + br - arm, cc.y - br, arm, bw), CenterLockColor);
                mb.AddRectFilled(new Rect(cc.x + br - bw, cc.y - br, bw, arm), CenterLockColor);
                mb.AddRectFilled(new Rect(cc.x - br, cc.y + br - bw, arm, bw), CenterLockColor);
                mb.AddRectFilled(new Rect(cc.x - br, cc.y + br - arm, bw, arm), CenterLockColor);
                mb.AddRectFilled(new Rect(cc.x + br - arm, cc.y + br - bw, arm, bw), CenterLockColor);
                mb.AddRectFilled(new Rect(cc.x + br - bw, cc.y + br - arm, bw, arm), CenterLockColor);
            }

            // 6. Allied Duelist hero direction chevron on the outside of the scope ring (only when hero is off-lens).
            if (hasAllyChevron)
            {
                var dir = new Vector2(Mathf.Cos(allyChevronAngle), Mathf.Sin(allyChevronAngle));
                var perp = new Vector2(-dir.y, dir.x);
                Vector2 tip = c + dir * (r + 22f);
                Vector2 baseC = c + dir * (r + 10f);
                triPts[0] = tip + dir * 2f;
                triPts[1] = baseC - dir * 1.5f + perp * 9.5f;
                triPts[2] = baseC - dir * 1.5f - perp * 9.5f;
                mb.AddTriangle(triPts[0], triPts[1], triPts[2], AllyChevronBorder, AllyChevronBorder, AllyChevronBorder);

                triPts[0] = tip;
                triPts[1] = baseC + perp * 7.2f;
                triPts[2] = baseC - perp * 7.2f;
                mb.AddTriangle(triPts[0], triPts[1], triPts[2], AllyChevronColor, AllyChevronColor, AllyChevronColor);
            }

            mb.Flush(ctx);
        }

        void AddAnnulusGradient(Vector2 center, float innerR, float outerR, Color innerCol, Color outerCol, int segments)
        {
            float step = (Mathf.PI * 2f) / segments;
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * step;
                float a1 = (i + 1) * step;
                var d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
                var d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                mb.AddQuad(
                    center + d0 * innerR,
                    center + d1 * innerR,
                    center + d1 * outerR,
                    center + d0 * outerR,
                    innerCol,
                    innerCol,
                    outerCol,
                    outerCol);
            }
        }
    }
}
