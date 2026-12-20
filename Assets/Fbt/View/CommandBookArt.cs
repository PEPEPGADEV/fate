using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Shared artwork and Painter2D hand-inked strokes for <see cref="CommandBookPanel"/>:
    /// loads the illustrated open-book background (<c>Hud/rohan_command_book_bg</c>) and draws
    /// subtle brush underlines, crimson pen cross-outs, and manga-corner ink brackets.
    /// </summary>
    internal static class CommandBookArt
    {
        static readonly string[] ConditionIconPaths =
        {
            null,
            "Hud/rohan_book_cond_show_back",
            "Hud/rohan_book_cond_flee",
            "Hud/rohan_book_cond_pig",
            "Hud/rohan_book_cond_counter",
            "Hud/rohan_book_cond_ally",
            "Hud/rohan_book_cond_watch",
        };

        static readonly string[] EffectIconPaths =
        {
            null,
            "Hud/rohan_book_eff_cursors",
            "Hud/rohan_book_eff_health",
            "Hud/rohan_book_eff_friendly_fire",
            "Hud/rohan_book_eff_inventory",
            "Hud/rohan_book_eff_doubles",
            "Hud/rohan_book_eff_cooldowns",
            "Hud/rohan_book_eff_circles",
            "Hud/rohan_book_eff_sounds",
        };

        static readonly string[] AllyEffectIconPaths =
        {
            null,
            "Hud/item_guard_charm",      // 1: PlotArmor
            "Hud/rohan_f",               // 2: Protagonist
            "Hud/item_dante_clock",      // 3: Montage
            "Hud/grail_replenishment",   // 4: SecondWind
            "Hud/rohan_r",               // 5: AuthorImmunity
            "Hud/item_vanish_step",      // 6: Offscreen
            "Hud/item_ward_sentry",      // 7: OmniscientScript
        };

        static readonly Color[] AllyFallbackAccents =
        {
            Color.clear,
            new Color(0.24f, 0.78f, 0.56f, 1f), // 1: PlotArmor — emerald shield
            new Color(0.92f, 0.72f, 0.22f, 1f), // 2: Protagonist — hero gold
            new Color(0.32f, 0.74f, 0.92f, 1f), // 3: Montage — swift cyan
            new Color(0.36f, 0.84f, 0.44f, 1f), // 4: SecondWind — vitality green
            new Color(0.86f, 0.58f, 0.22f, 1f), // 5: AuthorImmunity — amber ward
            new Color(0.56f, 0.64f, 0.92f, 1f), // 6: Offscreen — cloak indigo
            new Color(0.95f, 0.84f, 0.36f, 1f), // 7: OmniscientScript — sight gold
        };

        static readonly Texture2D[] cachedCondIcons = new Texture2D[ConditionIconPaths.Length];
        static readonly bool[] triedCondIcons = new bool[ConditionIconPaths.Length];
        static readonly Texture2D[] cachedEffIcons = new Texture2D[EffectIconPaths.Length];
        static readonly bool[] triedEffIcons = new bool[EffectIconPaths.Length];
        static readonly Texture2D[] cachedAllyEffIcons = new Texture2D[AllyEffectIconPaths.Length];
        static readonly bool[] triedAllyEffIcons = new bool[AllyEffectIconPaths.Length];

        static Texture2D cachedBookBg;
        static bool bookBgTried;

        public static Texture2D GetOpenBookTexture()
        {
            if (cachedBookBg != null || bookBgTried) return cachedBookBg;
            bookBgTried = true;
            cachedBookBg = Resources.Load<Texture2D>("Hud/rohan_command_book_bg");
            return cachedBookBg;
        }

        public static Texture2D GetConditionIcon(byte condId)
        {
            if (condId >= ConditionIconPaths.Length) return null;
            if (cachedCondIcons[condId] != null || triedCondIcons[condId]) return cachedCondIcons[condId];
            triedCondIcons[condId] = true;
            string path = ConditionIconPaths[condId];
            if (!string.IsNullOrEmpty(path))
                cachedCondIcons[condId] = Resources.Load<Texture2D>(path);
            return cachedCondIcons[condId];
        }

        public static Texture2D GetEffectIcon(byte effId)
        {
            if (effId >= EffectIconPaths.Length) return null;
            if (cachedEffIcons[effId] != null || triedEffIcons[effId]) return cachedEffIcons[effId];
            triedEffIcons[effId] = true;
            string path = EffectIconPaths[effId];
            if (!string.IsNullOrEmpty(path))
                cachedEffIcons[effId] = Resources.Load<Texture2D>(path);
            return cachedEffIcons[effId];
        }

        public static Texture2D GetEffectIcon(byte effId, bool ally) =>
            ally ? GetAllyEffectIcon(effId) : GetEffectIcon(effId);

        public static Texture2D GetAllyEffectIcon(byte effId)
        {
            if (effId == 0 || effId >= AllyEffectIconPaths.Length) return null;
            if (cachedAllyEffIcons[effId] != null || triedAllyEffIcons[effId])
                return cachedAllyEffIcons[effId];
            triedAllyEffIcons[effId] = true;
            string path = AllyEffectIconPaths[effId];
            Texture2D tex = !string.IsNullOrEmpty(path) ? Resources.Load<Texture2D>(path) : null;
            if (tex == null)
                tex = BuildFallbackAllyIcon(effId);
            cachedAllyEffIcons[effId] = tex;
            return tex;
        }

        static Texture2D BuildFallbackAllyIcon(byte effId)
        {
            const int Size = 32;
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, mipChain: false, linear: false)
            {
                name = $"CommandBookAllyFallback_{effId}",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            Color accent = effId < AllyFallbackAccents.Length ? AllyFallbackAccents[effId] : new Color(0.24f, 0.78f, 0.56f, 1f);
            Color paper = new Color(0.95f, 0.91f, 0.80f, 1f);
            Color rim = new Color(0.10f, 0.36f, 0.22f, 1f);
            var pixels = new Color32[Size * Size];
            float half = (Size - 1) * 0.5f;
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    Color c;
                    if (r > 0.96f) c = Color.clear;
                    else if (r > 0.80f) c = rim;
                    else if (r > 0.56f) c = accent;
                    else if (r > 0.44f) c = paper;
                    else c = Color.Lerp(accent, paper, 0.25f);
                    pixels[y * Size + x] = c;
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return tex;
        }

        /// <summary>Draws a dramatic hand-drawn double crimson pen strikethrough across a spent word row.</summary>
        public static void DrawUsedCrossOut(MeshGenerationContext mgc)
        {
            var r = mgc.visualElement.contentRect;
            if (r.width < 12f || r.height < 12f) return;
            var p = mgc.painter2D;

            p.strokeColor = new Color(0.72f, 0.12f, 0.16f, 0.68f);
            p.lineWidth = 2.0f;
            p.BeginPath();
            p.MoveTo(new Vector2(6f, r.height * 0.56f));
            p.LineTo(new Vector2(r.width - 10f, r.height * 0.42f));
            p.Stroke();

            p.strokeColor = new Color(0.72f, 0.12f, 0.16f, 0.34f);
            p.lineWidth = 1.2f;
            p.BeginPath();
            p.MoveTo(new Vector2(12f, r.height * 0.66f));
            p.LineTo(new Vector2(r.width - 16f, r.height * 0.52f));
            p.Stroke();
        }

        /// <summary>Draws delicate Japanese manuscript ink corner brackets around the composed rule inscription.</summary>
        public static void DrawInscriptionCorners(MeshGenerationContext mgc)
        {
            var r = mgc.visualElement.contentRect;
            if (r.width < 24f || r.height < 24f) return;
            var p = mgc.painter2D;

            Color ink = new Color(0.11f, 0.10f, 0.08f, 0.72f);
            Color gold = new Color(0.68f, 0.49f, 0.14f, 0.55f);
            const float L = 14f;

            void Corner(float x, float y, float sx, float sy)
            {
                p.strokeColor = ink;
                p.lineWidth = 1.8f;
                p.BeginPath();
                p.MoveTo(new Vector2(x + sx * L, y));
                p.LineTo(new Vector2(x, y));
                p.LineTo(new Vector2(x, y + sy * L));
                p.Stroke();

                p.strokeColor = gold;
                p.lineWidth = 1f;
                p.BeginPath();
                p.MoveTo(new Vector2(x + sx * (L - 3f), y + sy * 4f));
                p.LineTo(new Vector2(x + sx * 4f, y + sy * 4f));
                p.LineTo(new Vector2(x + sx * 4f, y + sy * (L - 3f)));
                p.Stroke();
            }

            Corner(1f, 1f, 1f, 1f);
            Corner(r.width - 1f, 1f, -1f, 1f);
            Corner(1f, r.height - 1f, 1f, -1f);
            Corner(r.width - 1f, r.height - 1f, -1f, -1f);
        }

        /// <summary>Draws an ornamental tapered ink rule divider with a small diamond center mark.</summary>
        public static void DrawInkDivider(MeshGenerationContext mgc)
        {
            var r = mgc.visualElement.contentRect;
            if (r.width < 20f) return;
            var p = mgc.painter2D;
            float midY = r.height * 0.5f;
            float midX = r.width * 0.5f;

            p.strokeColor = new Color(0.16f, 0.14f, 0.11f, 0.48f);
            p.lineWidth = 1.1f;
            p.BeginPath();
            p.MoveTo(new Vector2(0f, midY));
            p.LineTo(new Vector2(midX - 8f, midY));
            p.Stroke();

            p.BeginPath();
            p.MoveTo(new Vector2(midX + 8f, midY));
            p.LineTo(new Vector2(r.width, midY));
            p.Stroke();

            p.fillColor = new Color(0.68f, 0.48f, 0.14f, 0.85f);
            p.BeginPath();
            p.MoveTo(new Vector2(midX, midY - 3.5f));
            p.LineTo(new Vector2(midX + 4.5f, midY));
            p.LineTo(new Vector2(midX, midY + 3.5f));
            p.LineTo(new Vector2(midX - 4.5f, midY));
            p.ClosePath();
            p.Fill();
        }
    }
}
