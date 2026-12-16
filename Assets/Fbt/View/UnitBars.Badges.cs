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
            public Label CounterPill;
            public VisualElement SwordStrip;
            public VisualElement[] SwordPips;
            public string ShownCounterPrefix;
            public int ShownCounterCount = -1;
            public int ShownCounterMax = -1;
        }

        static void InitCounterBadge(Bar bar)
        {
            var pill = new Label { pickingMode = PickingMode.Ignore };
            pill.AddToClassList("world-pill");
            pill.AddToClassList("world-counter");
            pill.style.display = DisplayStyle.None;
            bar.CounterPill = pill;
            bar.BadgesRow.Add(pill);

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

                HudChrome.SetDisplay(bar.SwordStrip, DisplayStyle.None);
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

            bar.ShownCounterPrefix = null;
            bar.ShownCounterCount = -1;
            bar.ShownCounterMax = -1;
            HudChrome.SetDisplay(bar.CounterPill, DisplayStyle.None);
            HudChrome.SetDisplay(bar.SwordStrip, DisplayStyle.None);
            return false;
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
