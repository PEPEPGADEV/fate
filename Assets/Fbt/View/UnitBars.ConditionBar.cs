using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public sealed partial class UnitBars
    {
        const int MaxConditionPips = 5;

        static bool condTexturesBuilt;
        static Texture2D condBoltOff;
        static Texture2D condBoltLit;
        static Texture2D condBoltEmpowered;
        static Texture2D condBoltMax;

        static readonly Color CondBorderBase = new Color(0.24f, 0.44f, 0.66f, 0.72f);
        static readonly Color CondBorderActive = new Color(0.26f, 0.80f, 1.00f, 0.88f);
        static readonly Color CondBorderEmpoweredLo = new Color(0.28f, 0.86f, 1.00f, 0.94f);
        static readonly Color CondBorderEmpoweredHi = new Color(0.76f, 0.97f, 1.00f, 1.00f);
        static readonly Color CondBorderMaxLo = new Color(0.36f, 0.92f, 1.00f, 0.98f);
        static readonly Color CondBorderMaxHi = new Color(1.00f, 0.92f, 0.56f, 1.00f);

        // Sharp classic jagged lightning-bolt polygon in normalized [0..1] x [0..1] (y=0 bottom, y=1 top).
        static readonly Vector2[] BoltPolygon =
        {
            new Vector2(0.56f, 0.95f),
            new Vector2(0.20f, 0.48f),
            new Vector2(0.47f, 0.48f),
            new Vector2(0.34f, 0.05f),
            new Vector2(0.80f, 0.56f),
            new Vector2(0.52f, 0.56f),
        };

        sealed partial class Bar
        {
            public VisualElement CondBarRow;
            public VisualElement CondBarFrame;
            public VisualElement[] CondBarPips;
            public bool CondBarVisible;
            public int ShownCondCount = -1;
            public int ShownCondMax = -1;
            public int ShownCondTier = -1; // 0 = empty, 1 = active (1..3), 2 = empowered (4), 3 = max (5)
            public float CondPulsePhase;
            public int ShownCondPulseBucket = -1;

            // Sekiro-style center-outward Posture gauge + Deathblow banner
            public VisualElement PostureRow;
            public Label PostureBanner;
            public VisualElement PostureFrame;
            public VisualElement PostureFill;
            public bool PostureVisible;
            public float ShownPostureFill = -1f;
            public bool ShownPostureBroken;
            public float PosturePulsePhase;
            public int ShownPosturePulseBucket = -1;
        }

        static void EnsureConditionBoltTextures()
        {
            if (condTexturesBuilt) return;
            condTexturesBuilt = true;
            condBoltOff = BuildLightningBoltTexture(
                "CondBoltOff",
                fill: new Color(0.14f, 0.19f, 0.28f, 0.78f),
                core: new Color(0.24f, 0.32f, 0.46f, 0.84f),
                outline: new Color(0.03f, 0.05f, 0.09f, 0.96f),
                glow: new Color(0.18f, 0.36f, 0.56f, 0.14f),
                glowSpread: 0.05f);
            condBoltLit = BuildLightningBoltTexture(
                "CondBoltLit",
                fill: new Color(0.18f, 0.82f, 1.00f, 1.00f),
                core: new Color(0.88f, 0.98f, 1.00f, 1.00f),
                outline: new Color(0.02f, 0.08f, 0.18f, 0.98f),
                glow: new Color(0.22f, 0.84f, 1.00f, 0.52f),
                glowSpread: 0.10f);
            condBoltEmpowered = BuildLightningBoltTexture(
                "CondBoltEmpowered",
                fill: new Color(0.34f, 0.92f, 1.00f, 1.00f),
                core: new Color(1.00f, 1.00f, 1.00f, 1.00f),
                outline: new Color(0.03f, 0.12f, 0.28f, 0.98f),
                glow: new Color(0.38f, 0.94f, 1.00f, 0.76f),
                glowSpread: 0.14f);
            condBoltMax = BuildLightningBoltTexture(
                "CondBoltMax",
                fill: new Color(1.00f, 0.90f, 0.42f, 1.00f),
                core: new Color(1.00f, 1.00f, 0.96f, 1.00f),
                outline: new Color(0.14f, 0.09f, 0.02f, 0.98f),
                glow: new Color(0.36f, 0.94f, 1.00f, 0.86f),
                glowSpread: 0.16f);
        }

        static Texture2D BuildLightningBoltTexture(string name, Color fill, Color core, Color outline, Color glow, float glowSpread)
        {
            const int W = 40;
            const int H = 56;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, mipChain: false, linear: false)
            {
                name = name,
                hideFlags = HideFlags.DontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var px = new Color32[W * H];
            float aspect = (float)W / H;

            for (int y = 0; y < H; y++)
            {
                float ny = (y + 0.5f) / H;
                for (int x = 0; x < W; x++)
                {
                    float nx = (x + 0.5f) / W;
                    float signedDist = SignedDistanceToBolt(nx, ny, aspect);

                    Color c = new Color(0f, 0f, 0f, 0f);
                    if (signedDist > 0f)
                    {
                        float halo = Mathf.Exp(-(signedDist * signedDist) / Mathf.Max(1e-4f, glowSpread * glowSpread));
                        c = new Color(glow.r, glow.g, glow.b, glow.a * halo);

                        float outMask = Mathf.Clamp01((0.036f - signedDist) / 0.022f);
                        if (outMask > 0.001f)
                            c = AlphaBlend(c, new Color(outline.r, outline.g, outline.b, outline.a * outMask));
                    }
                    else
                    {
                        float depth = -signedDist;
                        float coreMask = Mathf.Clamp01((depth - 0.028f) / 0.048f);
                        Color inner = Color.Lerp(fill, core, coreMask);
                        float rimMask = Mathf.Clamp01((0.018f - depth) / 0.018f);
                        c = Color.Lerp(inner, outline, rimMask * 0.42f);
                        c.a = Mathf.Max(inner.a, fill.a);
                    }

                    px[y * W + x] = c;
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        static Color AlphaBlend(Color dst, Color src)
        {
            float outA = src.a + dst.a * (1f - src.a);
            if (outA <= 1e-5f) return new Color(0f, 0f, 0f, 0f);
            return new Color(
                (src.r * src.a + dst.r * dst.a * (1f - src.a)) / outA,
                (src.g * src.a + dst.g * dst.a * (1f - src.a)) / outA,
                (src.b * src.a + dst.b * dst.a * (1f - src.a)) / outA,
                outA);
        }

        static float SignedDistanceToBolt(float nx, float ny, float aspect)
        {
            int n = BoltPolygon.Length;
            float minDistSq = float.MaxValue;
            bool inside = false;
            Vector2 p = new Vector2(nx * aspect, ny);

            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                Vector2 a = new Vector2(BoltPolygon[j].x * aspect, BoltPolygon[j].y);
                Vector2 b = new Vector2(BoltPolygon[i].x * aspect, BoltPolygon[i].y);
                if (((a.y > p.y) != (b.y > p.y))
                    && (p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x))
                    inside = !inside;

                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                float dSq = (p - (a + ab * t)).sqrMagnitude;
                if (dSq < minDistSq) minDistSq = dSq;
            }

            float dist = Mathf.Sqrt(minDistSq);
            return inside ? -dist : dist;
        }

        static void InitConditionBar(Bar bar)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("world-cond-bar-row");
            row.style.display = DisplayStyle.None;

            var frame = new VisualElement { pickingMode = PickingMode.Ignore };
            frame.AddToClassList("world-cond-bar");

            var pips = new VisualElement[MaxConditionPips];
            for (int i = 0; i < MaxConditionPips; i++)
            {
                var pip = new VisualElement { pickingMode = PickingMode.Ignore };
                pip.AddToClassList("world-cond-bolt");
                frame.Add(pip);
                pips[i] = pip;
            }

            row.Add(frame);
            // Place cleanly right above BadgesRow (after RuleMarkRow at index 0).
            int insertIdx = bar.RuleMarkRow != null ? 1 : 0;
            bar.Root.Insert(insertIdx, row);

            bar.CondBarRow = row;
            bar.CondBarFrame = frame;
            bar.CondBarPips = pips;

            InitPostureBar(bar, insertIdx + 1);
        }

        static void InitPostureBar(Bar bar, int insertIdx)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Column;
            row.style.alignItems = Align.Center;
            row.style.marginBottom = 3f;
            row.style.display = DisplayStyle.None;

            var banner = new Label("КАЗНЬ!") { pickingMode = PickingMode.Ignore };
            banner.style.fontSize = 11f;
            banner.style.unityFontStyleAndWeight = FontStyle.Bold;
            banner.style.color = new Color(1.00f, 0.92f, 0.86f, 1f);
            banner.style.backgroundColor = new Color(0.78f, 0.06f, 0.10f, 0.95f);
            banner.style.paddingLeft = 6f;
            banner.style.paddingRight = 6f;
            banner.style.paddingTop = 1f;
            banner.style.paddingBottom = 1f;
            banner.style.marginBottom = 2f;
            banner.style.borderTopLeftRadius = 3f;
            banner.style.borderTopRightRadius = 3f;
            banner.style.borderBottomLeftRadius = 3f;
            banner.style.borderBottomRightRadius = 3f;
            banner.style.borderTopWidth = 1f;
            banner.style.borderBottomWidth = 1f;
            banner.style.borderLeftWidth = 1f;
            banner.style.borderRightWidth = 1f;
            HudChrome.BorderColor(banner, new Color(1.00f, 0.45f, 0.35f, 1f));
            banner.style.display = DisplayStyle.None;
            row.Add(banner);

            var frame = new VisualElement { pickingMode = PickingMode.Ignore };
            frame.style.width = 116f;
            frame.style.height = 10f;
            frame.style.backgroundColor = new Color(0.05f, 0.04f, 0.06f, 0.94f);
            frame.style.borderTopWidth = 1.5f;
            frame.style.borderBottomWidth = 1.5f;
            frame.style.borderLeftWidth = 1.5f;
            frame.style.borderRightWidth = 1.5f;
            frame.style.borderTopLeftRadius = 2f;
            frame.style.borderTopRightRadius = 2f;
            frame.style.borderBottomLeftRadius = 2f;
            frame.style.borderBottomRightRadius = 2f;
            HudChrome.BorderColor(frame, new Color(0.86f, 0.68f, 0.24f, 0.95f));
            frame.style.alignItems = Align.Center;
            frame.style.justifyContent = Justify.Center;
            frame.style.overflow = Overflow.Hidden;

            // Symmetrical center-outward Sekiro posture fill
            var fill = new VisualElement { pickingMode = PickingMode.Ignore };
            fill.style.height = Length.Percent(100f);
            fill.style.width = Length.Percent(0f);
            fill.style.backgroundColor = new Color(0.96f, 0.72f, 0.20f, 1f);
            frame.Add(fill);

            // Center calibration tick
            var notch = new VisualElement { pickingMode = PickingMode.Ignore };
            notch.style.position = Position.Absolute;
            notch.style.width = 2f;
            notch.style.height = Length.Percent(100f);
            notch.style.backgroundColor = new Color(0.08f, 0.04f, 0.04f, 0.78f);
            frame.Add(notch);

            row.Add(frame);
            bar.Root.Insert(Mathf.Min(insertIdx, bar.Root.childCount), row);

            bar.PostureRow = row;
            bar.PostureBanner = banner;
            bar.PostureFrame = frame;
            bar.PostureFill = fill;
        }

        static void HideConditionBar(Bar bar)
        {
            if (bar.CondBarRow != null)
            {
                bar.CondBarVisible = false;
                bar.ShownCondCount = -1;
                bar.ShownCondMax = -1;
                bar.ShownCondTier = -1;
                bar.CondPulsePhase = 0f;
                bar.ShownCondPulseBucket = -1;
                SetDisplay(bar.CondBarRow, DisplayStyle.None);
            }
            HidePostureBar(bar);
        }

        static void HidePostureBar(Bar bar)
        {
            if (bar.PostureRow == null) return;
            bar.PostureVisible = false;
            bar.ShownPostureFill = -1f;
            bar.ShownPostureBroken = false;
            bar.PosturePulsePhase = 0f;
            bar.ShownPosturePulseBucket = -1;
            SetDisplay(bar.PostureRow, DisplayStyle.None);
            if (bar.PostureBanner != null) SetDisplay(bar.PostureBanner, DisplayStyle.None);
        }

        static bool TryQueryPostureBar(Simulation sim, Unit own, Unit target, out TargetPostureBarState state)
        {
            state = default;
            if (sim == null || target == null || !target.IsAlive) return false;

            // Check own hero first (fast path), then any living hero in sim applying posture to target
            // so the target themselves and teammates also see the Sekiro Posture bar building up!
            if (own != null && own.IsAlive)
            {
                var viewer = sim.GetUnit(own.Id) ?? own;
                var ownAb = viewer.Abilities;
                for (int i = 0; i < ownAb.Count; i++)
                {
                    if (ownAb[i] is ITargetPostureBarAbility p && p.TryGetTargetPostureBar(sim, viewer, target, out state))
                        return true;
                }
            }

            var units = sim.Units;
            for (int u = 0; u < units.Count; u++)
            {
                var candidate = units[u];
                if (!candidate.IsAlive || candidate.Kind != UnitKind.Hero || candidate.Team == target.Team) continue;
                var abList = candidate.Abilities;
                for (int i = 0; i < abList.Count; i++)
                {
                    if (abList[i] is ITargetPostureBarAbility p && p.TryGetTargetPostureBar(sim, candidate, target, out state))
                        return true;
                }
            }
            return false;
        }

        static void UpdatePostureBar(Bar bar, Simulation sim, Unit own, Unit target, float dt)
        {
            if (bar.PostureRow == null) return;
            if (!TryQueryPostureBar(sim, own, target, out var state))
            {
                if (bar.PostureVisible) HidePostureBar(bar);
                else SetDisplay(bar.PostureRow, DisplayStyle.None);
                return;
            }

            float fill = state.Broken ? 1f : Mathf.Clamp01(state.Fill01);
            if (!bar.PostureVisible)
            {
                bar.PostureVisible = true;
                bar.PosturePulsePhase = 0f;
                bar.ShownPosturePulseBucket = -1;
            }
            else if (dt > 0f && (state.Broken || fill >= 0.65f))
            {
                bar.PosturePulsePhase = Mathf.Repeat(bar.PosturePulsePhase + dt * (state.Broken ? 14f : 7f), Mathf.PI * 2f);
            }

            bool fillChanged = Mathf.Abs(fill - bar.ShownPostureFill) >= 0.005f || bar.ShownPostureBroken != state.Broken;
            if (fillChanged)
            {
                bar.ShownPostureFill = fill;
                bar.ShownPostureBroken = state.Broken;
                bar.PostureFill.style.width = Length.Percent(fill * 100f);

                Color fillCol = state.Broken
                    ? new Color(1.00f, 0.14f, 0.16f, 1f)
                    : fill < 0.55f
                        ? Color.Lerp(new Color(0.95f, 0.78f, 0.24f, 1f), new Color(1.00f, 0.52f, 0.12f, 1f), fill / 0.55f)
                        : Color.Lerp(new Color(1.00f, 0.52f, 0.12f, 1f), new Color(1.00f, 0.16f, 0.14f, 1f), (fill - 0.55f) / 0.45f);
                bar.PostureFill.style.backgroundColor = fillCol;

                if (bar.PostureBanner != null)
                {
                    if (state.Broken && !string.IsNullOrEmpty(state.BrokenLabel))
                    {
                        bar.PostureBanner.text = state.BrokenLabel;
                        SetDisplay(bar.PostureBanner, DisplayStyle.Flex);
                    }
                    else
                    {
                        SetDisplay(bar.PostureBanner, DisplayStyle.None);
                    }
                }
            }

            if (state.Broken || fill >= 0.65f)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(bar.PosturePulsePhase);
                int bucket = Mathf.RoundToInt(pulse * 16f);
                if (bucket != bar.ShownPosturePulseBucket || fillChanged)
                {
                    bar.ShownPosturePulseBucket = bucket;
                    float t = bucket / 16f;
                    Color rim = state.Broken
                        ? Color.Lerp(new Color(0.95f, 0.12f, 0.16f, 1f), new Color(1.00f, 0.90f, 0.72f, 1f), t)
                        : Color.Lerp(new Color(0.92f, 0.62f, 0.18f, 1f), new Color(1.00f, 0.34f, 0.14f, 1f), t);
                    HudChrome.BorderColor(bar.PostureFrame, rim);
                    if (state.Broken && bar.PostureBanner != null)
                    {
                        bar.PostureBanner.style.backgroundColor = Color.Lerp(
                            new Color(0.72f, 0.04f, 0.08f, 0.96f),
                            new Color(1.00f, 0.14f, 0.16f, 1.00f), t);
                        HudChrome.BorderColor(bar.PostureBanner, Color.Lerp(
                            new Color(1.00f, 0.42f, 0.30f, 1f),
                            new Color(1.00f, 0.95f, 0.78f, 1f), t));
                    }
                }
            }
            else if (fillChanged)
            {
                HudChrome.BorderColor(bar.PostureFrame, new Color(0.86f, 0.68f, 0.24f, 0.95f));
            }

            SetDisplay(bar.PostureRow, DisplayStyle.Flex);
        }

        static bool TryQueryCasterConditionBar(Simulation sim, Unit own, Unit target, out TargetConditionBarState state)
        {
            state = default;
            if (sim == null || own == null || target == null || !target.IsAlive)
                return false;
            var viewer = sim.GetUnit(own.Id) ?? own;
            if (!viewer.IsAlive || !sim.AreHostile(viewer, target))
                return false;

            var abilities = viewer.Abilities;
            for (int i = 0; i < abilities.Count; i++)
            {
                if (abilities[i] is ITargetConditionBarAbility cond
                    && cond.TryGetTargetConditionBar(sim, viewer, target, out state)
                    && state.MaxCount > 0)
                    return true;
            }
            return false;
        }

        void UpdateConditionBar(Bar bar, Simulation sim, Unit own, Unit target, float dt)
        {
            UpdatePostureBar(bar, sim, own, target, dt);
            if (bar.CondBarRow == null) return;

            if (!TryQueryCasterConditionBar(sim, own, target, out var state))
            {
                if (bar.CondBarVisible) HideConditionBar(bar);
                else SetDisplay(bar.CondBarRow, DisplayStyle.None);
                return;
            }

            EnsureConditionBoltTextures();

            int maxCount = Mathf.Clamp(state.MaxCount, 1, MaxConditionPips);
            int activeCount = Mathf.Clamp(state.ActiveCount, 0, maxCount);
            int tier = state.MaxTier ? 3 : state.EmpoweredTier ? 2 : activeCount > 0 ? 1 : 0;

            if (!bar.CondBarVisible)
            {
                bar.CondBarVisible = true;
                bar.CondPulsePhase = 0f;
                bar.ShownCondPulseBucket = -1;
            }
            else if (dt > 0f && tier >= 2)
            {
                bar.CondPulsePhase = Mathf.Repeat(bar.CondPulsePhase + dt * (tier == 3 ? 8.5f : 5.5f), Mathf.PI * 2f);
            }

            if (bar.ShownCondCount != activeCount || bar.ShownCondMax != maxCount || bar.ShownCondTier != tier)
            {
                bar.ShownCondCount = activeCount;
                bar.ShownCondMax = maxCount;
                bar.ShownCondTier = tier;
                bar.ShownCondPulseBucket = -1;

                Texture2D litTex = tier == 3 ? condBoltMax : tier == 2 ? condBoltEmpowered : condBoltLit;
                for (int i = 0; i < MaxConditionPips; i++)
                {
                    var pip = bar.CondBarPips[i];
                    if (i >= maxCount)
                    {
                        SetDisplay(pip, DisplayStyle.None);
                        continue;
                    }
                    SetDisplay(pip, DisplayStyle.Flex);
                    bool lit = i < activeCount;
                    pip.style.backgroundImage = new StyleBackground(lit ? litTex : condBoltOff);
                }

                HudChrome.SetClass(bar.CondBarFrame, "cond-empowered", tier == 2);
                HudChrome.SetClass(bar.CondBarFrame, "cond-max", tier == 3);
                if (tier < 2)
                    HudChrome.BorderColor(bar.CondBarFrame, tier == 1 ? CondBorderActive : CondBorderBase);
            }

            if (tier >= 2)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(bar.CondPulsePhase);
                int bucket = Mathf.RoundToInt(pulse * 20f);
                if (bucket != bar.ShownCondPulseBucket)
                {
                    bar.ShownCondPulseBucket = bucket;
                    float t = bucket / 20f;
                    Color border = tier == 3
                        ? Color.Lerp(CondBorderMaxLo, CondBorderMaxHi, t)
                        : Color.Lerp(CondBorderEmpoweredLo, CondBorderEmpoweredHi, t);
                    HudChrome.BorderColor(bar.CondBarFrame, border);
                }
            }

            SetDisplay(bar.CondBarRow, DisplayStyle.Flex);
        }
    }
}
