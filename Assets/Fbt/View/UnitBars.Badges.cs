using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public sealed partial class UnitBars
    {
        const int MaxSwordPipIcons = 6;
        static Texture2D swordPipFilledTex;
        static Texture2D swordPipEmptyTex;

        sealed partial class Bar
        {
            public VisualElement SideMarks;
            public PersonalMarkBadge PersonalMark;
            public TargetBlinkBadge TargetBlink;
            public TeamHostBadge TeamHost;
            public OverheadTimerBadge OverheadTimer;
            public Label CounterPill;
            public VisualElement LightningPill;
            public VisualElement LightningIconLeft, LightningIconRight;
            public Label LightningLabel;
            public VisualElement SwordStrip;
            public VisualElement[] SwordPips;
            public string ShownCounterPrefix;
            public int ShownCounterCount = -1;
            public int ShownCounterMax = -1;
        }

        sealed class PersonalMarkBadge
        {
            readonly VisualElement root = new VisualElement { pickingMode = PickingMode.Ignore };
            readonly Label count = new Label { pickingMode = PickingMode.Ignore };
            readonly Label time = new Label { pickingMode = PickingMode.Ignore };
            readonly VisualElement fill = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            int shownStacks, shownRequired, shownTenths;
            float shownFraction = -1f;

            public PersonalMarkBadge(VisualElement row, VisualElement insertBefore = null)
            {
                root.AddToClassList("world-personal-mark");
                count.AddToClassList("world-personal-count");
                time.AddToClassList("world-personal-time");
                fill.AddToClassList("world-personal-fill");
                root.Add(count);
                root.Add(time);
                root.Add(fill);
                if (insertBefore != null && insertBefore.parent == row)
                    row.Insert(row.IndexOf(insertBefore), root);
                else
                    row.Add(root);
            }

            public void Hide()
            {
                shownStacks = 0;
                shownRequired = 0;
                shownTenths = 0;
                shownFraction = -1f;
                SetDisplay(root, DisplayStyle.None);
            }

            public void Sync(int stacks, int required, float remaining, float duration, bool besideRule)
            {
                HudChrome.SetClass(root, "beside-rule", besideRule);
                if (shownStacks != stacks || shownRequired != required)
                {
                    shownStacks = stacks;
                    shownRequired = required;
                    count.text = $"{stacks}/{required}";
                    HudChrome.SetClass(root, "mark-ready", stacks >= required);
                }
                int tenths = Mathf.Max(1, Mathf.CeilToInt(remaining * 10f));
                if (tenths != shownTenths)
                {
                    shownTenths = tenths;
                    time.text = $"{tenths / 10}.{tenths % 10} с";
                }
                float fraction = duration > 0f ? Mathf.Clamp01(remaining / duration) : 0f;
                if (Mathf.Abs(fraction - shownFraction) > 0.002f)
                {
                    shownFraction = fraction;
                    fill.style.scale = new Scale(new Vector2(fraction, 1f));
                }
                SetDisplay(root, DisplayStyle.Flex);
            }
        }

        sealed class TargetBlinkBadge
        {
            public readonly VisualElement Root = new VisualElement { pickingMode = PickingMode.Ignore };
            readonly VisualElement icon = new VisualElement { pickingMode = PickingMode.Ignore };
            readonly Label label = new Label { pickingMode = PickingMode.Ignore };
            readonly VisualElement fill = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            Texture2D shownIcon;
            int shownTimeKey = int.MinValue;
            int shownReady = -1;
            float shownFraction = -1f;

            public TargetBlinkBadge(VisualElement row)
            {
                Root.AddToClassList("world-blink-cd");
                Root.style.display = DisplayStyle.None;
                icon.AddToClassList("world-blink-cd-icon");
                label.AddToClassList("world-blink-cd-label");
                var serif = HudAssets.LoadSerifFont();
                if (serif != null)
                    label.style.unityFontDefinition = FontDefinition.FromSDFFont(serif);
                fill.AddToClassList("world-blink-cd-fill");
                Root.Add(icon);
                Root.Add(label);
                Root.Add(fill);
                row.Add(Root);
            }

            public void Hide()
            {
                shownTimeKey = int.MinValue;
                shownReady = -1;
                shownFraction = -1f;
                SetDisplay(Root, DisplayStyle.None);
            }

            public void Sync(float remaining, float duration, bool ready, Texture2D tex, bool besideOther)
            {
                HudChrome.SetClass(Root, "beside-other", besideOther);
                if (shownIcon != tex)
                {
                    shownIcon = tex;
                    icon.style.backgroundImage = tex != null
                        ? new StyleBackground(tex)
                        : new StyleBackground(StyleKeyword.None);
                    SetDisplay(icon, tex != null ? DisplayStyle.Flex : DisplayStyle.None);
                }

                int readyKey = ready ? 1 : 0;
                if (shownReady != readyKey)
                {
                    shownReady = readyKey;
                    HudChrome.SetClass(Root, "blink-ready", ready);
                    SetDisplay(fill, ready ? DisplayStyle.None : DisplayStyle.Flex);
                }

                int timeKey = ready
                    ? -1
                    : (remaining >= 1f
                        ? 1000 + Mathf.CeilToInt(remaining)
                        : Mathf.Clamp(Mathf.CeilToInt(remaining * 10f - 1e-4f), 0, 10));
                if (timeKey != shownTimeKey)
                {
                    shownTimeKey = timeKey;
                    label.text = ready
                        ? "A"
                        : (timeKey >= 1000
                            ? HudFormat.Int(timeKey - 1000)
                            : HudFormat.Tenth(timeKey * 0.1f));
                }

                if (!ready)
                {
                    float fraction = duration > 0f ? Mathf.Clamp01(remaining / duration) : 0f;
                    if (Mathf.Abs(fraction - shownFraction) > 0.004f)
                    {
                        shownFraction = fraction;
                        fill.style.scale = new Scale(new Vector2(fraction, 1f));
                    }
                }
                else
                {
                    shownFraction = -1f;
                }

                SetDisplay(Root, DisplayStyle.Flex);
            }
        }

        sealed class TeamHostBadge
        {
            public readonly VisualElement Root = new VisualElement { pickingMode = PickingMode.Ignore };
            readonly VisualElement icon = new VisualElement { pickingMode = PickingMode.Ignore };
            readonly Label label = new Label { pickingMode = PickingMode.Ignore };
            readonly VisualElement fill = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            Texture2D shownIcon;
            int shownTimeKey = int.MinValue;
            float shownFraction = -1f;

            public TeamHostBadge(VisualElement row)
            {
                Root.AddToClassList("world-team-host");
                Root.style.display = DisplayStyle.None;
                icon.AddToClassList("world-team-host-icon");
                label.AddToClassList("world-team-host-label");
                var serif = HudAssets.LoadSerifFont();
                if (serif != null)
                    label.style.unityFontDefinition = FontDefinition.FromSDFFont(serif);
                fill.AddToClassList("world-team-host-fill");
                Root.Add(icon);
                Root.Add(label);
                Root.Add(fill);
                row.Add(Root);
            }

            public void Hide()
            {
                shownTimeKey = int.MinValue;
                shownFraction = -1f;
                SetDisplay(Root, DisplayStyle.None);
            }

            public void Sync(Texture2D tex, float remaining, float duration, bool besideOther)
            {
                HudChrome.SetClass(Root, "beside-other", besideOther);
                if (shownIcon != tex)
                {
                    shownIcon = tex;
                    icon.style.backgroundImage = tex != null
                        ? new StyleBackground(tex)
                        : new StyleBackground(StyleKeyword.None);
                    SetDisplay(icon, tex != null ? DisplayStyle.Flex : DisplayStyle.None);
                }

                int timeKey = remaining >= 1f
                    ? 1000 + Mathf.CeilToInt(remaining)
                    : Mathf.Clamp(Mathf.CeilToInt(remaining * 10f - 1e-4f), 0, 10);
                if (timeKey != shownTimeKey)
                {
                    shownTimeKey = timeKey;
                    label.text = timeKey >= 1000
                        ? HudFormat.Int(timeKey - 1000)
                        : HudFormat.Tenth(timeKey * 0.1f);
                }

                float fraction = duration > 0f ? Mathf.Clamp01(remaining / duration) : 0f;
                if (Mathf.Abs(fraction - shownFraction) > 0.004f)
                {
                    shownFraction = fraction;
                    fill.style.scale = new Scale(new Vector2(fraction, 1f));
                }

                SetDisplay(Root, DisplayStyle.Flex);
            }
        }

        static void UpdateSideMarks(Bar bar, Simulation world, Unit unit, Unit own, Unit controlled)
        {
            bool hasRule = bar.HasBookBadge;
            bool hasMark = HudModifiers.TryGetPersonalMark(unit, own, out int stacks, out int required,
                out float remaining, out float duration);
            if (hasMark)
            {
                bar.PersonalMark ??= new PersonalMarkBadge(bar.SideMarks, bar.TargetBlink?.Root ?? bar.TeamHost?.Root);
                bar.PersonalMark.Sync(stacks, required, remaining, duration, hasRule);
            }
            else bar.PersonalMark?.Hide();

            bool hasBlink = HudModifiers.TryGetTargetBlinkCooldown(unit, own, controlled, world,
                out float blinkRem, out float blinkDur, out bool blinkReady, out var blinkIcon);
            if (hasBlink)
            {
                bar.TargetBlink ??= new TargetBlinkBadge(bar.SideMarks);
                bar.TargetBlink.Sync(blinkRem, blinkDur, blinkReady, blinkIcon, hasRule || hasMark);
            }
            else bar.TargetBlink?.Hide();

            bool hasTeamHost = HudModifiers.TryGetTeamHostIcon(unit, own, out var hostIcon, out float hostRem, out float hostDur);
            if (hasTeamHost)
            {
                bar.TeamHost ??= new TeamHostBadge(bar.SideMarks);
                bar.TeamHost.Sync(hostIcon, hostRem, hostDur, hasRule || hasMark || hasBlink);
            }
            else bar.TeamHost?.Hide();

            if (hasRule || hasMark || hasBlink || hasTeamHost)
                HudChrome.SetClass(bar.SideMarks, "side-left",
                    bar.AmmoRoot != null && bar.AmmoRoot.style.display == DisplayStyle.Flex);
        }

        sealed class OverheadTimerBadge
        {
            readonly VisualElement root = new VisualElement { pickingMode = PickingMode.Ignore };
            readonly Label text = new Label { pickingMode = PickingMode.Ignore };
            readonly VisualElement track = new VisualElement { pickingMode = PickingMode.Ignore };
            readonly VisualElement fill = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            string shownLabel;
            int shownTenths = -1;
            float shownFrac = -1f;

            public OverheadTimerBadge(VisualElement row)
            {
                root.style.flexDirection = FlexDirection.Column;
                root.style.alignItems = Align.Center;
                root.style.paddingLeft = 5f;
                root.style.paddingRight = 5f;
                root.style.paddingTop = 1f;
                root.style.paddingBottom = 2f;
                root.style.marginLeft = 2f;
                root.style.marginRight = 2f;
                root.style.backgroundColor = new Color(0.05f, 0.11f, 0.12f, 0.90f);
                HudChrome.Border(root, 1f, new Color(0.28f, 0.84f, 0.72f, 0.90f), 4f);
                root.style.display = DisplayStyle.None;

                text.style.color = new Color(0.84f, 1.00f, 0.92f, 1f);
                text.style.fontSize = 10f;
                text.style.unityFontStyleAndWeight = FontStyle.Bold;
                text.style.marginLeft = 0f;
                text.style.marginRight = 0f;
                text.style.marginTop = 0f;
                text.style.marginBottom = 1f;
                text.style.paddingLeft = 0f;
                text.style.paddingRight = 0f;
                text.style.paddingTop = 0f;
                text.style.paddingBottom = 0f;
                text.style.unityTextAlign = TextAnchor.MiddleCenter;

                track.style.width = Length.Percent(100f);
                track.style.minWidth = 46f;
                track.style.height = 3f;
                track.style.backgroundColor = new Color(0.08f, 0.18f, 0.19f, 0.95f);
                track.style.overflow = Overflow.Hidden;
                track.style.borderBottomLeftRadius = 2f;
                track.style.borderBottomRightRadius = 2f;
                track.style.borderTopLeftRadius = 2f;
                track.style.borderTopRightRadius = 2f;

                fill.style.width = Length.Percent(100f);
                fill.style.height = Length.Percent(100f);
                fill.style.backgroundColor = new Color(0.32f, 0.94f, 0.76f, 1f);
                fill.style.transformOrigin = new TransformOrigin(0f, Length.Percent(50f));
                track.Add(fill);

                root.Add(text);
                root.Add(track);
                row.Add(root);
            }

            public void Hide()
            {
                shownLabel = null;
                shownTenths = -1;
                shownFrac = -1f;
                SetDisplay(root, DisplayStyle.None);
            }

            public void Sync(string label, float remaining, float duration)
            {
                int tenths = Mathf.Max(1, Mathf.CeilToInt(remaining * 10f));
                if (shownLabel != label || shownTenths != tenths)
                {
                    shownLabel = label;
                    shownTenths = tenths;
                    text.text = string.IsNullOrEmpty(label)
                        ? $"{tenths / 10}.{tenths % 10} с"
                        : $"{label} {tenths / 10}.{tenths % 10} с";
                }
                float frac = duration > 1e-4f ? Mathf.Clamp01(remaining / duration) : 0f;
                if (Mathf.Abs(frac - shownFrac) > 0.004f)
                {
                    shownFrac = frac;
                    fill.style.scale = new Scale(new Vector2(frac, 1f));
                }
                SetDisplay(root, DisplayStyle.Flex);
            }
        }

        static bool UpdateOverheadTimerBadge(Bar bar, Unit unit, Unit own)
        {
            if (unit != null && unit.IsAlive)
            {
                var abilities = unit.Abilities;
                for (int i = 0; i < abilities.Count; i++)
                {
                    if (abilities[i].TryGetOverheadTimer(unit, out string label, out float rem, out float dur, out bool ownerOnly)
                        && rem > 0f && (!ownerOnly || (own != null && own.Id == unit.Id)))
                    {
                        bar.OverheadTimer ??= new OverheadTimerBadge(bar.BadgesRow);
                        bar.OverheadTimer.Sync(label, rem, dur);
                        return true;
                    }
                }
            }
            bar.OverheadTimer?.Hide();
            return false;
        }

        static void InitCounterBadge(Bar bar)
        {
            var pill = new Label { pickingMode = PickingMode.Ignore };
            pill.AddToClassList("world-pill");
            pill.AddToClassList("world-counter");
            pill.style.display = DisplayStyle.None;
            bar.CounterPill = pill;
            bar.BadgesRow.Add(pill);

            var boltPill = new VisualElement { pickingMode = PickingMode.Ignore };
            boltPill.AddToClassList("world-pill");
            boltPill.style.flexDirection = FlexDirection.Row;
            boltPill.style.alignItems = Align.Center;
            boltPill.style.justifyContent = Justify.Center;
            boltPill.style.paddingLeft = 3f;
            boltPill.style.paddingRight = 3f;
            boltPill.style.paddingTop = 1f;
            boltPill.style.paddingBottom = 1f;
            boltPill.style.backgroundColor = new Color(0.05f, 0.10f, 0.20f, 0.92f);
            HudChrome.Border(boltPill, 1f, new Color(1.00f, 0.84f, 0.28f, 0.94f), 4f);
            boltPill.style.display = DisplayStyle.None;

            var iconL = new VisualElement { pickingMode = PickingMode.Ignore };
            iconL.style.width = 11f;
            iconL.style.height = 15f;
            iconL.style.marginRight = 2f;
            iconL.style.flexShrink = 0f;
            boltPill.Add(iconL);

            var lbl = new Label { pickingMode = PickingMode.Ignore };
            lbl.style.color = new Color(1.00f, 0.94f, 0.62f, 1f);
            lbl.style.fontSize = 11f;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.marginLeft = 0f;
            lbl.style.marginRight = 0f;
            lbl.style.marginTop = 0f;
            lbl.style.marginBottom = 0f;
            lbl.style.paddingLeft = 0f;
            lbl.style.paddingRight = 0f;
            lbl.style.paddingTop = 0f;
            lbl.style.paddingBottom = 0f;
            boltPill.Add(lbl);

            var iconR = new VisualElement { pickingMode = PickingMode.Ignore };
            iconR.style.width = 11f;
            iconR.style.height = 15f;
            iconR.style.marginLeft = 2f;
            iconR.style.flexShrink = 0f;
            boltPill.Add(iconR);

            bar.LightningPill = boltPill;
            bar.LightningIconLeft = iconL;
            bar.LightningIconRight = iconR;
            bar.LightningLabel = lbl;
            bar.BadgesRow.Add(boltPill);

            var strip = new VisualElement { pickingMode = PickingMode.Ignore };
            strip.AddToClassList("world-sword-strip");
            strip.style.display = DisplayStyle.None;
            bar.SwordPips = new VisualElement[MaxSwordPipIcons];
            for (int i = 0; i < MaxSwordPipIcons; i++)
            {
                var pip = new VisualElement { pickingMode = PickingMode.Ignore };
                pip.AddToClassList("world-sword-pip");
                pip.style.display = DisplayStyle.None;
                strip.Add(pip);
                bar.SwordPips[i] = pip;
            }
            bar.SwordStrip = strip;
            bar.BadgesRow.Add(strip);
        }

        static bool UpdateCounterBadge(Bar bar, Unit unit)
        {
            string prefix = null;
            int count = 0, max = 0;
            bool found = false;
            if (unit != null)
            {
                var mods = unit.Modifiers;
                for (int i = 0; i < mods.Count; i++)
                {
                    if (mods[i].TryGetOverheadBadge(out prefix, out count, out max))
                    {
                        found = true;
                        break;
                    }
                }
            }

            if (found)
            {
                bool useSwordStrip = prefix == "МЕЧИ" && max > 0;
                if (useSwordStrip)
                {
                    HudChrome.SetDisplay(bar.CounterPill, DisplayStyle.None);
                    HudChrome.SetDisplay(bar.LightningPill, DisplayStyle.None);
                    int shownMax = Mathf.Clamp(max, 1, MaxSwordPipIcons);
                    if (bar.ShownCounterPrefix != prefix || bar.ShownCounterCount != count || bar.ShownCounterMax != shownMax)
                    {
                        EnsureSwordPipTextures();
                        bar.ShownCounterPrefix = prefix;
                        bar.ShownCounterCount = count;
                        bar.ShownCounterMax = shownMax;
                        for (int i = 0; i < MaxSwordPipIcons; i++)
                        {
                            var pip = bar.SwordPips[i];
                            if (i < shownMax)
                            {
                                bool filled = i < count;
                                pip.style.backgroundImage = new StyleBackground(filled ? swordPipFilledTex : swordPipEmptyTex);
                                HudChrome.SetDisplay(pip, DisplayStyle.Flex);
                            }
                            else
                            {
                                HudChrome.SetDisplay(pip, DisplayStyle.None);
                            }
                        }
                    }
                    HudChrome.SetDisplay(bar.SwordStrip, DisplayStyle.Flex);
                    return true;
                }

                bool useLightningBadge = prefix == "РАЗРЯД" && max <= 0;
                if (useLightningBadge)
                {
                    HudChrome.SetDisplay(bar.CounterPill, DisplayStyle.None);
                    HudChrome.SetDisplay(bar.SwordStrip, DisplayStyle.None);
                    if (bar.ShownCounterPrefix != prefix || bar.ShownCounterCount != count || bar.ShownCounterMax != max)
                    {
                        EnsureConditionBoltTextures();
                        if (bar.ShownCounterPrefix != prefix)
                        {
                            var boltBg = new StyleBackground(condBoltMax);
                            bar.LightningIconLeft.style.backgroundImage = boltBg;
                            bar.LightningIconRight.style.backgroundImage = boltBg;
                        }
                        bar.ShownCounterPrefix = prefix;
                        bar.ShownCounterCount = count;
                        bar.ShownCounterMax = max;
                        bar.LightningLabel.text = HudFormat.Int(count);
                    }
                    HudChrome.SetDisplay(bar.LightningPill, DisplayStyle.Flex);
                    return true;
                }

                HudChrome.SetDisplay(bar.SwordStrip, DisplayStyle.None);
                HudChrome.SetDisplay(bar.LightningPill, DisplayStyle.None);
                if (bar.ShownCounterPrefix != prefix || bar.ShownCounterCount != count || bar.ShownCounterMax != max)
                {
                    bar.ShownCounterPrefix = prefix;
                    bar.ShownCounterCount = count;
                    bar.ShownCounterMax = max;
                    bar.CounterPill.text = max > 0 ? $"{prefix} {count}/{max}" : $"{prefix} {count}";
                }
                HudChrome.SetDisplay(bar.CounterPill, DisplayStyle.Flex);
                return true;
            }

            HideCounterBadge(bar);
            return false;
        }

        static void HideCounterBadge(Bar bar)
        {
            bar.ShownCounterPrefix = null;
            bar.ShownCounterCount = -1;
            bar.ShownCounterMax = -1;
            HudChrome.SetDisplay(bar.CounterPill, DisplayStyle.None);
            HudChrome.SetDisplay(bar.LightningPill, DisplayStyle.None);
            HudChrome.SetDisplay(bar.SwordStrip, DisplayStyle.None);
        }

        static void EnsureSwordPipTextures()
        {
            if (swordPipFilledTex != null && swordPipEmptyTex != null) return;
            swordPipFilledTex = BuildSwordPipTexture(filled: true);
            swordPipEmptyTex = BuildSwordPipTexture(filled: false);
        }

        // Generates crisp 16x24 upright sword silhouette textures (glowing cyan-blue filled vs hollow outline).
        static Texture2D BuildSwordPipTexture(bool filled)
        {
            const int W = 16, H = 24;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
            {
                name = filled ? "SwordPipFilled" : "SwordPipEmpty",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };

            var mask = new bool[W * H];
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    float dx = Mathf.Abs(x - 7.5f);
                    bool inside = false;
                    // Tip (y = 20..22)
                    if (y >= 20 && y <= 22) inside = dx <= (22.6f - y) * 0.9f;
                    // Blade (y = 8..19)
                    else if (y >= 8 && y <= 19) inside = dx <= 2.2f;
                    // Crossguard (y = 6..7)
                    else if (y >= 6 && y <= 7) inside = dx <= 5.6f;
                    // Grip (y = 2..5)
                    else if (y >= 2 && y <= 5) inside = dx <= 1.2f;
                    // Pommel (y = 1)
                    else if (y == 1) inside = dx <= 2.1f;
                    mask[y * W + x] = inside;
                }
            }

            var pixels = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    bool inside = mask[y * W + x];
                    bool edge = false;
                    if (inside)
                    {
                        for (int oy = -1; oy <= 1 && !edge; oy++)
                            for (int ox = -1; ox <= 1 && !edge; ox++)
                            {
                                int nx = x + ox, ny = y + oy;
                                if (nx < 0 || nx >= W || ny < 0 || ny >= H || !mask[ny * W + nx]) edge = true;
                            }
                    }

                    if (!inside)
                    {
                        pixels[y * W + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    if (filled)
                    {
                        bool core = Mathf.Abs(x - 7.5f) <= 0.8f && y >= 8 && y <= 21;
                        if (edge) pixels[y * W + x] = new Color32(24, 128, 224, 255);
                        else if (core) pixels[y * W + x] = new Color32(228, 250, 255, 255);
                        else if (y <= 7) pixels[y * W + x] = new Color32(92, 196, 255, 255);
                        else pixels[y * W + x] = new Color32(98, 218, 255, 255);
                    }
                    else
                    {
                        if (edge) pixels[y * W + x] = new Color32(98, 174, 226, 225);
                        else pixels[y * W + x] = new Color32(10, 20, 34, 155);
                    }
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return tex;
        }
    }
}
