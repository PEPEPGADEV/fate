using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public static partial class TalentVisual
    {
        const float BrunoAspect = 768f / 640f; // 1.200 exact emblem texture aspect
        const float BrunoCenterY = 0.500f;
        const string BrunoEmblemResourcePath = "Hud/bruno_stand_emblem";
        const string BrunoPartsResourcePath = "Hud/bruno_stand_parts";

        // Cached source pixel buffers & reusable dynamic composite texture (updated only on state/hover change).
        static bool brunoAssetsLoaded;
        static int brunoTexW, brunoTexH;
        static Color32[] brunoBasePixels;
        static Color32[] brunoPartPixels;
        static Color32[] brunoWorkPixels;
        static Texture2D brunoCompositeTex;

        static bool brunoCompositeValid;
        static ushort brunoLastMask, brunoLastAvail;
        static int brunoLastHover = -2, brunoLastReject = -2;

        // Post-factum constellation conduits routed strictly inside Sticky Fingers' body & arms.
        static readonly Vector2[] BrunoPath0To8 = { new Vector2(0.4515f, 0.1596f), new Vector2(0.4540f, 0.2100f), new Vector2(0.4564f, 0.2599f) };
        static readonly Vector2[] BrunoPath0To4 = { new Vector2(0.4515f, 0.1596f), new Vector2(0.5000f, 0.1320f), new Vector2(0.5485f, 0.1596f) };
        static readonly Vector2[] BrunoPath8To10 = { new Vector2(0.4564f, 0.2599f), new Vector2(0.5000f, 0.2460f), new Vector2(0.5436f, 0.2599f) };
        static readonly Vector2[] BrunoPath8To1 = { new Vector2(0.4564f, 0.2599f), new Vector2(0.4600f, 0.3650f), new Vector2(0.4400f, 0.4460f), new Vector2(0.4244f, 0.5284f) };
        static readonly Vector2[] BrunoPath9To1 = { new Vector2(0.2886f, 0.4953f), new Vector2(0.3560f, 0.5120f), new Vector2(0.4244f, 0.5284f) };
        static readonly Vector2[] BrunoPath9To12 =
        {
            new Vector2(0.2886f, 0.4953f),
            new Vector2(0.2640f, 0.6300f),
            new Vector2(0.2220f, 0.7420f),
            new Vector2(0.1625f, 0.6844f),
        };
        static readonly Vector2[] BrunoPath1To5 = { new Vector2(0.4244f, 0.5284f), new Vector2(0.5000f, 0.5160f), new Vector2(0.5756f, 0.5284f) };
        static readonly Vector2[] BrunoPath1To2 = { new Vector2(0.4244f, 0.5284f), new Vector2(0.4350f, 0.6220f), new Vector2(0.4457f, 0.7156f) };
        static readonly Vector2[] BrunoPath2To6 = { new Vector2(0.4457f, 0.7156f), new Vector2(0.5000f, 0.7080f), new Vector2(0.5543f, 0.7156f) };
        static readonly Vector2[] BrunoPath2To3 = { new Vector2(0.4457f, 0.7156f), new Vector2(0.4310f, 0.8080f), new Vector2(0.4147f, 0.8990f) };
        static readonly Vector2[] BrunoPath3To7 = { new Vector2(0.4147f, 0.8990f), new Vector2(0.5000f, 0.9160f), new Vector2(0.5853f, 0.8990f) };

        static readonly EmblemConduit[] BrunoConduits =
        {
            new EmblemConduit(0, 8, BrunoPath0To8),
            new EmblemConduit(4, 10, BrunoPath0To8, mirrorX: true),
            new EmblemConduit(0, 4, BrunoPath0To4),
            new EmblemConduit(8, 10, BrunoPath8To10),
            new EmblemConduit(8, 1, BrunoPath8To1),
            new EmblemConduit(10, 5, BrunoPath8To1, mirrorX: true),
            new EmblemConduit(9, 1, BrunoPath9To1),
            new EmblemConduit(11, 5, BrunoPath9To1, mirrorX: true),
            new EmblemConduit(9, 12, BrunoPath9To12),
            new EmblemConduit(11, 13, BrunoPath9To12, mirrorX: true),
            new EmblemConduit(1, 5, BrunoPath1To5),
            new EmblemConduit(1, 2, BrunoPath1To2),
            new EmblemConduit(5, 6, BrunoPath1To2, mirrorX: true),
            new EmblemConduit(2, 6, BrunoPath2To6),
            new EmblemConduit(2, 3, BrunoPath2To3),
            new EmblemConduit(6, 7, BrunoPath2To3, mirrorX: true),
            new EmblemConduit(3, 7, BrunoPath3To7),
        };

        enum BrunoPartMode : byte
        {
            Idle = 0,
            Available = 1,
            Hovered = 2,
            Unlocked = 3,
            UnlockedHovered = 4,
            Excluded = 5,
            ExcludedHovered = 6,
            Rejected = 7,
        }

        static EmblemSpace BrunoSpace(float stageW, float stageH)
        {
            float unit = Mathf.Min(stageH * 0.96f, (stageW * 0.94f) / BrunoAspect);
            return new EmblemSpace(stageW, stageH, unit * BrunoAspect, unit, BrunoCenterY, 432f);
        }

        static bool EnsureBrunoAssets()
        {
            if (brunoAssetsLoaded && brunoBasePixels != null && brunoPartPixels != null && brunoCompositeTex != null)
                return true;

            var baseTex = Resources.Load<Texture2D>(BrunoEmblemResourcePath);
            var partTex = Resources.Load<Texture2D>(BrunoPartsResourcePath);
            if (baseTex == null || partTex == null || !baseTex.isReadable || !partTex.isReadable)
                return false;
            if (baseTex.width != partTex.width || baseTex.height != partTex.height)
                return false;

            brunoTexW = baseTex.width;
            brunoTexH = baseTex.height;
            brunoBasePixels = baseTex.GetPixels32();
            brunoPartPixels = partTex.GetPixels32();
            brunoWorkPixels = new Color32[brunoBasePixels.Length];

            if (brunoCompositeTex != null) Object.DestroyImmediate(brunoCompositeTex);
            brunoCompositeTex = new Texture2D(brunoTexW, brunoTexH, TextureFormat.RGBA32, mipChain: false, linear: false)
            {
                name = "BrunoStandEmblemComposite",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            brunoAssetsLoaded = true;
            brunoCompositeValid = false;
            return true;
        }

        static int DecodeBrunoPartId(byte r) => r >= 8 ? ((r + 8) >> 4) - 1 : -1;

        static int HitTestBrunoEmblem(Rect rect, Vector2 localPos)
        {
            if (rect.width <= 4f || rect.height <= 4f) return -1;
            var p = BrunoSpace(rect.width, rect.height).Unmap(localPos);
            if (p.x < 0f || p.x > 1f || p.y < 0f || p.y > 1f) return -1;

            if (EnsureBrunoAssets())
            {
                int px = Mathf.Clamp(Mathf.RoundToInt(p.x * (brunoTexW - 1)), 0, brunoTexW - 1);
                int py = Mathf.Clamp(Mathf.RoundToInt((1f - p.y) * (brunoTexH - 1)), 0, brunoTexH - 1);
                int idx = py * brunoTexW + px;
                var bPix = brunoBasePixels[idx];
                var pPix = brunoPartPixels[idx];
                int pid = DecodeBrunoPartId(pPix.r);

                // 1. Direct pixel hit inside the Stand silhouette.
                if (bPix.a > 24 && (uint)pid < TalentCatalog.TotalCount)
                    return pid;

                // 2. Crisp outer contour forgiveness (within ~5px of silhouette rim).
                if (bPix.a <= 24 && pPix.g >= 180 && (uint)pid < TalentCatalog.TotalCount)
                    return pid;
            }

            // 3. Fallback to nearest diamond gem anchor.
            return HitTestNearestAnchor(p, TalentCatalog.BrunoTree, 0.024f, BrunoAspect);
        }

        static bool TryBuildBrunoBackdrop(
            Rect rect, ushort mask, ushort availMask, int hoveredNodeIndex, int rejectedNodeIndex,
            out Texture2D texture, out Rect bounds)
        {
            texture = null;
            bounds = default;
            if (rect.width <= 4f || rect.height <= 4f || !EnsureBrunoAssets())
                return false;

            if (!brunoCompositeValid || mask != brunoLastMask || availMask != brunoLastAvail
                || hoveredNodeIndex != brunoLastHover || rejectedNodeIndex != brunoLastReject)
            {
                RebuildBrunoComposite(mask, availMask, hoveredNodeIndex, rejectedNodeIndex);
                brunoLastMask = mask;
                brunoLastAvail = availMask;
                brunoLastHover = hoveredNodeIndex;
                brunoLastReject = rejectedNodeIndex;
                brunoCompositeValid = true;
            }

            var space = BrunoSpace(rect.width, rect.height);
            var tl = space.Map(0f, 0f);
            var br = space.Map(1f, 1f);
            bounds = Rect.MinMaxRect(tl.x, tl.y, br.x, br.y);
            texture = brunoCompositeTex;
            return true;
        }

        static void DrawBrunoEmblemStage(
            Painter2D p, Rect rect, IReadOnlyList<TalentNodeDef> tree,
            ushort mask, ushort availMask, int hoveredNodeIndex, int rejectedNodeIndex)
        {
            if (tree == null || tree.Count == 0) return;
            var space = BrunoSpace(rect.width, rect.height);
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;

            DrawEmblemConduits(p, space, Loadouts.Bruno, BrunoConduits, tree, mask, hoveredNodeIndex, contrastWhite: true);
            DrawEmblemGemMarkers(p, space, Loadouts.Bruno, tree, mask, availMask, hoveredNodeIndex, rejectedNodeIndex, backingExtra: 2.2f, backingAlpha: 0.90f);
        }

        static void RebuildBrunoComposite(ushort mask, ushort availMask, int hoveredNodeIndex, int rejectedNodeIndex)
        {
            var modes = new BrunoPartMode[TalentCatalog.TotalCount];
            for (int i = 0; i < modes.Length; i++)
            {
                var s = new EmblemPartState(Loadouts.Bruno, mask, availMask, i, hoveredNodeIndex, rejectedNodeIndex);
                modes[i] = s.Rejected ? BrunoPartMode.Rejected
                    : s.Excluded ? (s.Hovered ? BrunoPartMode.ExcludedHovered : BrunoPartMode.Excluded)
                    : s.Unlocked ? (s.Hovered ? BrunoPartMode.UnlockedHovered : BrunoPartMode.Unlocked)
                    : s.Hovered ? BrunoPartMode.Hovered
                    : s.Available ? BrunoPartMode.Available
                    : BrunoPartMode.Idle;
            }

            var src = brunoBasePixels;
            var map = brunoPartPixels;
            var dst = brunoWorkPixels;
            int count = src.Length;
            const float Inv255 = 1f / 255f;

            for (int i = 0; i < count; i++)
            {
                var sp = src[i];
                var mp = map[i];
                byte aByte = sp.a;
                byte auraByte = mp.g;

                if (aByte == 0 && auraByte == 0)
                {
                    dst[i] = default;
                    continue;
                }

                int pid = DecodeBrunoPartId(mp.r);
                var mode = (uint)pid < TalentCatalog.TotalCount ? modes[pid] : BrunoPartMode.Idle;

                // Pure exterior Stand aura halo pixels outside the silhouette.
                if (aByte <= 20)
                {
                    if (auraByte == 0)
                    {
                        dst[i] = default;
                        continue;
                    }
                    ComputeBrunoAuraColor(pid, mode, out float ar, out float ag, out float ab, out float aStrength);
                    float af = (auraByte * Inv255) * aStrength;
                    dst[i] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(ar * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(ag * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(ab * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(af * 255f), 0, 255));
                    continue;
                }

                float r = sp.r * Inv255;
                float g = sp.g * Inv255;
                float b = sp.b * Inv255;

                if ((uint)pid < TalentCatalog.TotalCount)
                {
                    float rim = mp.b * Inv255;
                    float gold = mp.a > 128 ? (mp.a - 128) / 127f : 0f;
                    ApplyBrunoPartGrading(pid, mode, rim, gold, ref r, ref g, ref b);
                }

                // Softly blend silhouette outer edge pixels with the Stand aura for silky anti-aliased edges.
                if (aByte < 240 && auraByte > 0)
                {
                    ComputeBrunoAuraColor(pid, mode, out float ar, out float ag, out float ab, out float aStrength);
                    float fgAlpha = aByte * Inv255;
                    float bgAlpha = (auraByte * Inv255) * aStrength * (1f - fgAlpha);
                    float outAlpha = fgAlpha + bgAlpha;
                    if (outAlpha > 1e-4f)
                    {
                        r = (r * fgAlpha + ar * bgAlpha) / outAlpha;
                        g = (g * fgAlpha + ag * bgAlpha) / outAlpha;
                        b = (b * fgAlpha + ab * bgAlpha) / outAlpha;
                        aByte = (byte)Mathf.Clamp(Mathf.RoundToInt(outAlpha * 255f), 0, 255);
                    }
                }

                dst[i] = new Color32(
                    (byte)Mathf.Clamp(Mathf.RoundToInt(r * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(g * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(b * 255f), 0, 255),
                    aByte);
            }

            brunoCompositeTex.SetPixels32(dst);
            brunoCompositeTex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
        }

        static void ComputeBrunoAuraColor(int pid, BrunoPartMode mode, out float r, out float g, out float b, out float strength)
        {
            if (mode == BrunoPartMode.Rejected)
            {
                r = 1.00f; g = 0.22f; b = 0.26f; strength = 0.90f;
                return;
            }

            // Red Arms (12, 13): blaze crimson ONLY when active/hovered, dimmed slate when excluded; cohesive cobalt aura in idle.
            if (pid == 12 || pid == 13)
            {
                if (mode == BrunoPartMode.Excluded || mode == BrunoPartMode.ExcludedHovered)
                {
                    r = 0.24f; g = 0.22f; b = 0.30f; strength = mode == BrunoPartMode.ExcludedHovered ? 0.42f : 0.22f;
                    return;
                }
                if (mode == BrunoPartMode.Unlocked || mode == BrunoPartMode.UnlockedHovered || mode == BrunoPartMode.Hovered)
                {
                    r = 1.00f; g = 0.18f; b = 0.28f; strength = mode == BrunoPartMode.UnlockedHovered || mode == BrunoPartMode.Hovered ? 0.94f : 0.84f;
                    return;
                }
            }

            // Yellow Visor (8, 10) & Shoulders (9, 11): blaze gold ONLY when active/hovered; cohesive cobalt aura in idle.
            if (pid >= 8 && pid <= 11 && (mode == BrunoPartMode.Unlocked || mode == BrunoPartMode.UnlockedHovered || mode == BrunoPartMode.Hovered))
            {
                r = 1.00f; g = 0.82f; b = 0.24f; strength = mode == BrunoPartMode.UnlockedHovered || mode == BrunoPartMode.Hovered ? 0.92f : 0.80f;
                return;
            }

            // White Helmet & Torso (0..7)
            if (pid >= 0 && pid < 8 && (mode == BrunoPartMode.Unlocked || mode == BrunoPartMode.UnlockedHovered || mode == BrunoPartMode.Hovered))
            {
                r = 0.78f; g = 0.92f; b = 1.00f; strength = mode == BrunoPartMode.UnlockedHovered || mode == BrunoPartMode.Hovered ? 0.86f : 0.72f;
                return;
            }

            // Unified cohesive electric Sticky Fingers cobalt-azure Stand aura when idle.
            r = 0.18f; g = 0.54f; b = 1.00f; strength = 0.52f;
        }

        static void ApplyBrunoPartGrading(int pid, BrunoPartMode mode, float rim, float gold, ref float r, ref float g, ref float b)
        {
            float lum = 0.299f * r + 0.587f * g + 0.114f * b;
            // Smooth ink-line guard: keeps pure black anime outlines razor sharp.
            float ink = Mathf.Clamp01((lum - 0.08f) / 0.16f);

            if (mode == BrunoPartMode.Rejected)
            {
                float k = 0.60f * ink;
                r = Mathf.Lerp(r, 0.96f, k);
                g = Mathf.Lerp(g, 0.18f, k);
                b = Mathf.Lerp(b, 0.24f, k);
                BlendRim(ref r, ref g, ref b, rim * 0.85f, 1.00f, 0.48f, 0.48f);
                return;
            }

            // --- RED ARMS (12 Left Arm, 13 Right Arm) ---
            if (pid == 12 || pid == 13)
            {
                if (mode == BrunoPartMode.Excluded || mode == BrunoPartMode.ExcludedHovered)
                {
                    float lift = mode == BrunoPartMode.ExcludedHovered ? 0.06f : 0.02f;
                    r = lum * 0.36f + lift * 1.1f;
                    g = lum * 0.38f + lift;
                    b = lum * 0.48f + lift * 1.2f;
                    BlendRim(ref r, ref g, ref b, rim * (mode == BrunoPartMode.ExcludedHovered ? 0.52f : 0.30f), 0.64f, 0.24f, 0.28f);
                    return;
                }

                if (mode == BrunoPartMode.Unlocked || mode == BrunoPartMode.UnlockedHovered || mode == BrunoPartMode.Hovered)
                {
                    bool litBright = mode == BrunoPartMode.Hovered || mode == BrunoPartMode.UnlockedHovered;
                    float preserveGold = 1f - gold * 0.82f;
                    bool isBlueSkin = b > r + 0.07f;
                    if (isBlueSkin)
                    {
                        float boost = litBright ? 1.72f : 1.54f;
                        float tr = Mathf.Clamp01(lum * boost + 0.10f);
                        float tg = Mathf.Clamp01(lum * 0.22f);
                        float tb = Mathf.Clamp01(lum * 0.28f);
                        float k = ink * preserveGold * 0.92f;
                        r = Mathf.Lerp(r, tr, k);
                        g = Mathf.Lerp(g, tg, k);
                        b = Mathf.Lerp(b, tb, k);
                    }
                    else
                    {
                        // Ribbed white gauntlet & elbow cap: rich crimson-infused ivory preserving crisp shadows & highlights.
                        float tr = Mathf.Clamp01(lum * 1.14f + 0.08f);
                        float tg = Mathf.Clamp01(lum * (litBright ? 0.62f : 0.52f));
                        float tb = Mathf.Clamp01(lum * (litBright ? 0.66f : 0.56f));
                        float k = ink * preserveGold * (litBright ? 0.80f : 0.88f);
                        r = Mathf.Lerp(r, tr, k);
                        g = Mathf.Lerp(g, tg, k);
                        b = Mathf.Lerp(b, tb, k);
                    }
                    BlendRim(ref r, ref g, ref b, rim * (litBright ? 0.86f : 0.64f), 1.00f, litBright ? 0.66f : 0.40f, litBright ? 0.68f : 0.44f);
                    return;
                }

                // Idle / Available Red Arm: pure unblemished Sticky Fingers anime artwork.
                return;
            }

            // --- YELLOW CLOSED EYE-VISOR (8 Left Visor, 10 Right Visor) ---
            if (pid == 8 || pid == 10)
            {
                if (mode == BrunoPartMode.Unlocked || mode == BrunoPartMode.UnlockedHovered || mode == BrunoPartMode.Hovered)
                {
                    bool bright = mode == BrunoPartMode.Hovered || mode == BrunoPartMode.UnlockedHovered;
                    float preserveGold = 1f - gold * 0.65f;
                    float tr = Mathf.Clamp01(lum * (bright ? 1.85f : 1.65f) + 0.24f);
                    float tg = Mathf.Clamp01(lum * (bright ? 1.45f : 1.25f) + 0.14f);
                    float tb = Mathf.Clamp01(lum * (bright ? 0.38f : 0.24f) + 0.02f);
                    float k = ink * preserveGold * (bright ? 0.90f : 0.86f);
                    r = Mathf.Lerp(r, tr, k);
                    g = Mathf.Lerp(g, tg, k);
                    b = Mathf.Lerp(b, tb, k);
                    BlendRim(ref r, ref g, ref b, rim * (bright ? 0.86f : 0.66f), 1.00f, 0.94f, 0.56f);
                    return;
                }
                // Idle / Available Visor: pure canonical closed cobalt helmet visor (zero artificial seam line).
                return;
            }

            // --- YELLOW SHOULDERS (9 Left Pauldron, 11 Right Pauldron) ---
            if (pid == 9 || pid == 11)
            {
                if (mode == BrunoPartMode.Unlocked || mode == BrunoPartMode.UnlockedHovered || mode == BrunoPartMode.Hovered)
                {
                    bool bright = mode == BrunoPartMode.Hovered || mode == BrunoPartMode.UnlockedHovered;
                    float spec = Mathf.Clamp01((lum - 0.74f) / 0.24f);
                    float tr = Mathf.Clamp01(lum * (bright ? 1.24f : 1.14f) + 0.06f);
                    float tg = Mathf.Clamp01(lum * (bright ? 0.96f : 0.84f) + 0.02f + spec * 0.10f);
                    float tb = Mathf.Clamp01(lum * (bright ? 0.32f : 0.20f) + spec * 0.36f);
                    float k = ink * (bright ? 0.88f : 0.92f);
                    r = Mathf.Lerp(r, tr, k);
                    g = Mathf.Lerp(g, tg, k);
                    b = Mathf.Lerp(b, tb, k);
                    BlendRim(ref r, ref g, ref b, rim * (bright ? 0.84f : 0.64f), 1.00f, 0.94f, 0.60f);
                    return;
                }
                // Idle / Available Shoulder: pure crisp white ribbed pauldron.
                return;
            }

            // --- WHITE HELMET DOMES (0, 4) & TORSO PLATES (1..3, 5..7) ---
            if (mode == BrunoPartMode.Unlocked || mode == BrunoPartMode.UnlockedHovered || mode == BrunoPartMode.Hovered)
            {
                bool bright = mode == BrunoPartMode.Hovered || mode == BrunoPartMode.UnlockedHovered;
                float preserveGold = 1f - gold * 0.86f;
                float k = ink * preserveGold;
                bool isBlue = b > r + 0.08f;
                if (isBlue)
                {
                    float lift = bright ? 0.26f : 0.18f;
                    r = Mathf.Clamp01(r + lift * 0.85f * k);
                    g = Mathf.Clamp01(g + lift * 1.05f * k);
                    b = Mathf.Clamp01(b + lift * 1.00f * k);
                }
                else
                {
                    float lift = bright ? 0.18f : 0.12f;
                    r = Mathf.Clamp01(r + lift * 0.90f * k);
                    g = Mathf.Clamp01(g + lift * 0.98f * k);
                    b = Mathf.Clamp01(b + lift * 1.08f * k);
                }
                BlendRim(ref r, ref g, ref b, rim * (bright ? 0.82f : 0.58f), 0.84f, 0.95f, 1.00f);
            }
        }

        static void BlendRim(ref float r, ref float g, ref float b, float t, float rr, float rg, float rb)
        {
            if (t <= 0.001f) return;
            r = Mathf.Lerp(r, rr, t);
            g = Mathf.Lerp(g, rg, t);
            b = Mathf.Lerp(b, rb, t);
        }

        static bool TryGetBrunoTitle(TalentNodeDef node, out string title)
        {
            title = node.Index switch
            {
                BrunoTalents.CapoAgility => "Хладнокровие капо",
                BrunoTalents.LongZipperArm => "Удлинённая молния",
                BrunoTalents.SwiftZipperGlide => "Скольжение по шву",
                BrunoTalents.CleanSplit => "Чистый разрез",
                BrunoTalents.LeaderResolve => "Воля лидера",
                BrunoTalents.SteadfastBarrier => "Несокрушимый барьер",
                BrunoTalents.DeepPocket => "Глубокий карман",
                BrunoTalents.RelentlessAri => "Ари-Ари!",
                BrunoTalents.AreYouPrepared => "Are you prepared?",
                BrunoTalents.HoleExpert => "ЭКСПЕРТ ПО ДЫРОЧКАМ",
                BrunoTalents.UnzipYourAss => "Unzip your ass",
                BrunoTalents.ZipperMine => "ZIPPER MINE",
                BrunoTalents.OldOpezdalMemories => "Old opezdal memories",
                BrunoTalents.RandomBullshitGo => "Random bullshit go",
                _ => null,
            };
            return title != null;
        }

        static bool TryGetBrunoDescription(TalentNodeDef node, out string desc)
        {
            float beatHitsTotal = BrunoTalents.AreYouPreparedBeatdownHits * BrunoTalents.AreYouPreparedHitAgiMult;
            int ariPct = Mathf.RoundToInt((BrunoTalents.RelentlessAriRDamageMultiplier - 1f) * 100f);
            desc = node.Index switch
            {
                BrunoTalents.CapoAgility => DescriptionBlocks.Create()
                    .Summary("Постоянно повышает Ловкость Бруно, усиливая урон всех его способностей и обычных ударов Стенда.")
                    .Stat("Ловкость", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(BrunoTalents.CapoAgilityBonus, "0")}")} {DescriptionBlocks.Muted("(66 → 76)")}")
                    .ToString(),

                BrunoTalents.LongZipperArm => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/bruno_q", "Zipper Arm")
                    .Summary("Увеличивает дальность и скорость броска руки Sticky Fingers в «Zipper Arm» (Q), а также повышает урон при первом попадании.")
                    .Stat("Дальность броска Q", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(BrunoTalents.LongZipperQRangeBonus, "0")}")} {DescriptionBlocks.Muted("(950 → 1150)")}")
                    .Stat("Скорость полёта Q", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(BrunoTalents.LongZipperQSpeedBonus, "0")}")} {DescriptionBlocks.Muted("(2100 → 2500)")}")
                    .Stat("Урон попадания Q", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(BrunoTalents.LongZipperQHitAgiBonus, "0.##")} × ЛОВ")} {DescriptionBlocks.Muted("(1.15 → 1.5 × ЛОВ)")}")
                    .ToString(),

                BrunoTalents.SwiftZipperGlide => DescriptionBlocks.Create()
                    .AbilityIcon("W", "Hud/bruno_w", "Zipper Glide")
                    .Summary("Удлиняет дорожку молнии «Zipper Glide» (W), ускоряет скольжение по ней и усиливает удар ногой при отрыве по Q.")
                    .Stat("Длина дорожки W", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(BrunoTalents.SwiftGlideWTrackLengthBonus, "0")}")} {DescriptionBlocks.Muted("(1050 → 1300)")}")
                    .Stat("Скорость рывка W", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(BrunoTalents.SwiftGlideWDashSpeedBonus, "0")}")} {DescriptionBlocks.Muted("(2150 → 2500)")}")
                    .Stat("Урон пинка W → Q", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(BrunoTalents.SwiftGlideWKickAgiBonus, "0.##")} × ЛОВ")} {DescriptionBlocks.Muted("(1.6 → 2 × ЛОВ)")}")
                    .ToString(),

                BrunoTalents.CleanSplit => DescriptionBlocks.Create()
                    .AbilityIcon("E", "Hud/bruno_e", "Zipper Split")
                    .Summary("Увеличивает дистанцию проскока «Zipper Split» (E), усиливает суммарный урон раскрытия 3 разрывов «Расстегнуть!» (E2) и продлевает его замедление.")
                    .Stat("Дальность проскока E", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(BrunoTalents.CleanSplitEDashDistanceBonus, "0")}")} {DescriptionBlocks.Muted("(600 → 690)")}")
                    .Stat("Урон раскрытия E2", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(BrunoTalents.CleanSplitE2RipAgiBonus, "0.##")} × ЛОВ")} {DescriptionBlocks.Muted("(1.8 → 2.25 × ЛОВ)")}")
                    .Stat("Замедление E2", $"{DescriptionBlocks.Ctrl($"+{DescriptionBlocks.Sec(BrunoTalents.CleanSplitE2SlowDurationBonus, "0.#")}")} {DescriptionBlocks.Muted("(1.6 → 2.2\u00A0с)")}")
                    .ToString(),

                BrunoTalents.LeaderResolve => DescriptionBlocks.Create()
                    .Summary("Постоянно повышает максимальное здоровье и базовую скорость передвижения Бруно (усиливает и прочность барьера D).")
                    .Stat("Макс. здоровье", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(BrunoTalents.LeaderResolveMaxHealthBonus, "0")}")} {DescriptionBlocks.Muted("(2000 → 2200)")}")
                    .Stat("Скорость передвижения", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(BrunoTalents.LeaderResolveMoveSpeedBonus, "0")}")} {DescriptionBlocks.Muted("(330 → 355)")}")
                    .ToString(),

                BrunoTalents.SteadfastBarrier => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/bruno_barrier", "Sticky Fingers")
                    .Summary("Увеличивает прочность и скорость восстановления переднего барьера «Sticky Fingers» (D).")
                    .Stat("Прочность барьера D", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(BrunoTalents.SteadfastBarrierHpPctBonus, "0")}%")} макс. здоровья {DescriptionBlocks.Muted("(25% → 35%)")}")
                    .Stat("Восстановление барьера D", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(BrunoTalents.SteadfastBarrierRegenPctBonus, "0.#")}%/с")} {DescriptionBlocks.Muted("(6% → 9%/с)")}")
                    .ToString(),

                BrunoTalents.DeepPocket => DescriptionBlocks.Create()
                    .AbilityIcon("F", "Hud/bruno_d", "Open Zipper")
                    .Summary("Позволяет держать открытым на один портал больше и добавляет +1 заряд «Open Zipper» (F), расширяет дальность связи между порталами и усиливает боевые выходы W и E из молнии.")
                    .Stat("Порталы и заряды F", $"{DescriptionBlocks.Guard($"+{BrunoTalents.DeepPocketBonusPortals}")} {DescriptionBlocks.Muted("(3 → 4)")}")
                    .Stat("Дальность связи порталов", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(BrunoTalents.DeepPocketLinkRangeBonus, "0")}")} {DescriptionBlocks.Muted("(2000 → 2400)")}")
                    .Stat("Урон выходов F → W и F → E", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(BrunoTalents.DeepPocketExitDamageAgiBonus, "0.##")} × ЛОВ")} {DescriptionBlocks.Muted("(1.9 → 2.25 и 1.6 → 1.95 × ЛОВ)")}")
                    .ToString(),

                BrunoTalents.RelentlessAri => DescriptionBlocks.Create()
                    .AbilityIcon("R", "Hud/bruno_r", "Ari Rush")
                    .AbilityIcon("T", "Hud/bruno_t", "Zipper Slam")
                    .Summary("Усиливает урон «Ari Rush» (R), расширяет радиус поиска подброшенных врагов для «Zipper Slam» (T) и «Arrivederci» и повышает их урон.")
                    .Stat("Урон «Ari Rush» (R)", $"{DescriptionBlocks.Accent($"+{ariPct}%")} {DescriptionBlocks.Muted("(серия и финальный удар)")}")
                    .Stat("Радиус поиска T / Arrivederci", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(BrunoTalents.RelentlessAriTSearchRadiusBonus, "0")}")} {DescriptionBlocks.Muted("(550 → 700 / 600 → 750)")}")
                    .Stat("Урон T и финишера Arrivederci", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(BrunoTalents.RelentlessAriTDamageAgiBonus, "0.##")} × ЛОВ")} {DescriptionBlocks.Muted("(2.2 → 2.6 и 4 → 4.4 × ЛОВ)")}")
                    .ToString(),

                BrunoTalents.AreYouPrepared => DescriptionBlocks.Create()
                    .AbilityIcon("F", "Hud/bruno_exit_e", "Захват в молнию (F → E)")
                    .Summary("После захвата врага через выход E из портала Бруно и Sticky Fingers сперва избивают пленника прямо внутри карманного измерения, а затем выплёвывают его из портала входа с высоким подбросом под «Zipper Slam» (T).")
                    .Stat("Избиение в портале", $"{DescriptionBlocks.Val($"{BrunoTalents.AreYouPreparedBeatdownHits} ×")} {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(BrunoTalents.AreYouPreparedHitAgiMult, "0.##")} × ЛОВ")} за {DescriptionBlocks.Val(DescriptionBlocks.Sec(BrunoTalents.AreYouPreparedBeatdownDuration, "0.##"))} {DescriptionBlocks.Muted($"(маг., всего {DescriptionBlocks.Num(beatHitsTotal, "0.##")} × ЛОВ, не добивает внутри)")}")
                    .Stat("Выброс из портала", $"{DescriptionBlocks.Accent($"{DescriptionBlocks.Num(BrunoTalents.AreYouPreparedFinisherAgiMult, "0.##")} × ЛОВ")} · подбрасывание {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(BrunoTalents.AreYouPreparedSpitKnockupDuration, "0.##"))} + обездвиживание {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(BrunoTalents.AreYouPreparedSpitRootDuration, "0.##"))} {DescriptionBlocks.Muted("(открывает окно для T и Arrivederci)")}")
                    .TalentPoints("yellow", "ARE YOU PREPARED? (F → E)", "Hud/bruno_exit_e",
                        $"Когда Sticky Fingers затягивает врага внутрь портала через {DescriptionBlocks.Val("F → E")}, внутри молнии обрушивается серия из {DescriptionBlocks.Val(BrunoTalents.AreYouPreparedBeatdownHits.ToString())} ударов по {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(BrunoTalents.AreYouPreparedHitAgiMult, "0.##")} × ЛОВ")} {DescriptionBlocks.Muted("(маг., удерживается развеиваемым оглушением)")}.",
                        $"После серии враг вылетает из портала входа с финальным уроном {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(BrunoTalents.AreYouPreparedFinisherAgiMult, "0.##")} × ЛОВ")} и высоким подбрасыванием на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(BrunoTalents.AreYouPreparedSpitKnockupDuration, "0.##"))}, позволяя сразу продолжить комбинацию через {DescriptionBlocks.Val("T")} или {DescriptionBlocks.Val("Arrivederci")}.")
                    .ToString(),

                BrunoTalents.HoleExpert => DescriptionBlocks.Create()
                    .AbilityIcon("F", "Hud/bruno_d", "Open Zipper")
                    .Summary("Добавляет Бруно второй заряд на залезание в порталы «Open Zipper» (F), позволяя дважды подряд скрываться в молниях.")
                    .Stat("Заряды входа в портал", $"{DescriptionBlocks.Guard($"1 → {BrunoTalents.HoleExpertEnterCharges}")} {DescriptionBlocks.Muted("(восстанавливаются поочерёдно, пока Бруно снаружи · индикатор над здоровьем виден только Бруно)")}")
                    .TalentPoints("yellow", "ЭКСПЕРТ ПО ДЫРОЧКАМ (F)", "Hud/bruno_d",
                        $"Бруно получает {DescriptionBlocks.Guard($"{BrunoTalents.HoleExpertEnterCharges} заряда входа")} в порталы F (при изучении сразу добавляется +1 заряд).",
                        "Заряды восстанавливаются поочерёдно с базовой перезарядкой входа, пока Бруно находится снаружи портала.")
                    .ToString(),

                BrunoTalents.UnzipYourAss => DescriptionBlocks.Create()
                    .AbilityIcon("E", "Hud/bruno_e_unzip", "Zipper Split")
                    .AbilityIcon("R", "Hud/bruno_r", "Ari Rush")
                    .AbilityIcon("T", "Hud/bruno_arrivederci", "Arrivederci")
                    .Summary("Попадания способностей Бруно и Sticky Fingers оставляют на врагах разрезающие метки молний. Когда помеченный враг находится на дистанции 600 и дальше от Бруно и новые метки не накладываются хотя бы 0,5 с, все накопленные метки взрываются одновременно.")
                    .Stat("Урон каждой метки", $"{DescriptionBlocks.Accent($"{DescriptionBlocks.Num(BrunoTalents.UnzipMarkDamagePerStackAgiMult, "0.##")} × ЛОВ")} {DescriptionBlocks.Muted("(магический урон)")}")
                    .Stat("Условие подрыва", $"дистанция {DescriptionBlocks.Val($"≥ {DescriptionBlocks.Num(BrunoTalents.UnzipMarkDetonateRange, "0")}")} от Бруно и пауза {DescriptionBlocks.Val(DescriptionBlocks.Sec(BrunoTalents.UnzipMarkDetonateGrace, "0.#"))} без новых меток · длительность {DescriptionBlocks.Val(DescriptionBlocks.Sec(BrunoTalents.UnzipMarkDuration, "0"))} {DescriptionBlocks.Muted("(снимается развеиванием)")}")
                    .Stat("Заряды по способностям", $"{DescriptionBlocks.Val("R")} и {DescriptionBlocks.Val("Arrivederci")} — по {DescriptionBlocks.Accent("5")} · {DescriptionBlocks.Val("E2")} — {DescriptionBlocks.Accent("3")} {DescriptionBlocks.Muted("(по 1 отдельной за каждый разрыв)")} · {DescriptionBlocks.Val("Q, W, T")} и {DescriptionBlocks.Val("F → W/E")} — по {DescriptionBlocks.Val("1")} · {DescriptionBlocks.Muted("G и автоатаки не накладывают")}")
                    .TalentPoints("yellow", "UNZIP YOUR ASS", "Hud/bruno_e_unzip",
                        $"Способности Бруно и Sticky Fingers накладывают складывающиеся метки молний на тело врага (обновляют таймер на {DescriptionBlocks.Val(DescriptionBlocks.Sec(BrunoTalents.UnzipMarkDuration, "0"))}). Взрыв 3 разрывов «Zipper Split» (E2) дополнительно накладывает {DescriptionBlocks.Accent("3")} отдельные метки (по 1 за каждый разрыв).",
                        $"Метки не взрываются по одной, если Бруно уже далеко: подрыв всех накопленных меток срабатывает на дистанции {DescriptionBlocks.Val($"≥ {DescriptionBlocks.Num(BrunoTalents.UnzipMarkDetonateRange, "0")}")} от Бруно только после паузы {DescriptionBlocks.Val(DescriptionBlocks.Sec(BrunoTalents.UnzipMarkDetonateGrace, "0.#"))} без новых меток, нанося по {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(BrunoTalents.UnzipMarkDamagePerStackAgiMult, "0.##")} × ЛОВ")} магического урона за каждую.")
                    .ToString(),

                BrunoTalents.ZipperMine => DescriptionBlocks.Create()
                    .AbilityIcon("F", "Hud/bruno_d", "Open Zipper")
                    .Summary("Позволяет захлопнуть любой открытый портал под ногами врага повторным нажатием F: цель проваливается по пояс и зажимается молнией с оглушением. Портал не исчезает, а уходит на отдельную перезарядку мины.")
                    .Stat("Урон и контроль", $"{DescriptionBlocks.Accent($"{DescriptionBlocks.Num(BrunoTalents.ZipperMineDamageAgiMult, "0.##")} × ЛОВ")} {DescriptionBlocks.Muted($"(маг. · LVL {BrunoTalents.ZipperMineCombatLevel})")} · оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(BrunoTalents.ZipperMineStunDuration, "0.#"))} {DescriptionBlocks.Muted("(радиус срабатывания " + DescriptionBlocks.Num(BrunoTalents.ZipperMineTriggerRadius, "0") + ")")}")
                    .Stat("Перезарядка портала", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(BrunoTalents.ZipperMinePortalCooldown, "0"))} на повторное срабатывание мины в этой же дырке {DescriptionBlocks.Muted("(отображается дугой вокруг портала)")}")
                    .Stat("Условия", $"расходует {DescriptionBlocks.Val("1 заряд F")} · работает с любой дистанции и изнутри портала")
                    .TalentPoints("yellow", "ZIPPER MINE (F)", "Hud/bruno_d",
                        $"Если вражеский герой или Мастер стоит на открытом портале Бруно, повторное нажатие {DescriptionBlocks.Val("F")} по этому порталу (на любой дистанции и даже сидя внутри молнии) захлопывает его, нанося {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(BrunoTalents.ZipperMineDamageAgiMult, "0.##")} × ЛОВ")} урона и оглушая врага на месте на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(BrunoTalents.ZipperMineStunDuration, "0.#"))} {DescriptionBlocks.Muted("(развеивается)")}.",
                        $"После срабатывания портал не исчезает: по окончании зажатия он снова открывается для перемещения, а на повторное применение «ZIPPER MINE» в этой дырке накладывается перезарядка {DescriptionBlocks.Val(DescriptionBlocks.Sec(BrunoTalents.ZipperMinePortalCooldown, "0"))} с круговым индикатором.",
                        "Если в момент захлопывания внутри этого портала находились Бруно или союзник, их безопасно выплёвывает наружу без урона и оглушения.")
                    .ToString(),

                BrunoTalents.OldOpezdalMemories => DescriptionBlocks.Create()
                    .AbilityIcon("F", "Hud/bruno_d", "Open Zipper")
                    .Summary("Усиливает игру через порталы F: позволяет открывать новые порталы прямо изнутри укрытия, восстанавливает здоровье внутри портала, продлевает укрытие на 1 с и защищает начатый вход от прерывания оглушением и отбрасыванием.")
                    .Stat("Порталы из укрытия", $"применение {DescriptionBlocks.Val("F")} внутри портала в радиусе установки ({DescriptionBlocks.Val("500")}) от любого связанного портала {DescriptionBlocks.Muted($"(видимая врагам подготовка {DescriptionBlocks.Sec(0.26f + BrunoTalents.OldOpezdalHiddenPlaceExtraDelay, "0.##")} и расход заряда F)")}")
                    .Stat("Восстановление в портале", $"{DescriptionBlocks.Guard($"{DescriptionBlocks.Num(BrunoTalents.OldOpezdalHiddenHealPercentPerSec * 100f, "0.#")}% макс. здоровья/с")} пока Бруно скрыт внутри · укрытие {DescriptionBlocks.Guard("3.0 → 4.0\u00A0с")} {DescriptionBlocks.Muted($"(+{DescriptionBlocks.Sec(BrunoTalents.OldOpezdalBonusHideDuration, "0.#")})")}")
                    .Stat("Защита входа", $"начатый вход в портал {DescriptionBlocks.Guard("не прерывается оглушением и отбрасыванием")} {DescriptionBlocks.Muted("(начать вход, уже находясь в оглушении, всё ещё нельзя)")}")
                    .TalentPoints("red", "OLD OPEZDAL MEMORIES (F)", "Hud/bruno_d",
                        $"Находясь внутри портала, Бруно может применять {DescriptionBlocks.Val("F")} и открывать новые порталы на земле в пределах дальности установки ({DescriptionBlocks.Val("500")}) от любого связанного портала с видимой врагам подготовкой {DescriptionBlocks.Val(DescriptionBlocks.Sec(0.26f + BrunoTalents.OldOpezdalHiddenPlaceExtraDelay, "0.##"))} {DescriptionBlocks.Muted($"(+{DescriptionBlocks.Sec(BrunoTalents.OldOpezdalHiddenPlaceExtraDelay, "0.#")} к базовой подготовке)")}.",
                        $"Пока Бруно сидит внутри портала, он восстанавливает {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(BrunoTalents.OldOpezdalHiddenHealPercentPerSec * 100f, "0.#")}% макс. здоровья в секунду")}, длительность нахождения внутри увеличивается на {DescriptionBlocks.Guard($"+{DescriptionBlocks.Sec(BrunoTalents.OldOpezdalBonusHideDuration, "0.#")}")} ({DescriptionBlocks.Val("3 → 4\u00A0с")}), а начатый вход в портал перестаёт прерываться оглушением и отбрасыванием.")
                    .ToString(),

                BrunoTalents.RandomBullshitGo => DescriptionBlocks.Create()
                    .AbilityIcon("F", "Hud/bruno_d", "Open Zipper")
                    .Summary("Превращает порталы в скрытую командную сеть: порталы становятся невидимыми и ставятся дальше, Бруно может применять не-телепортационные предметы прямо из портала, а союзные герои могут телепортироваться через его порталы.")
                    .Stat("Скрытые порталы", $"невидимы для врагов {DescriptionBlocks.Muted("(раскрываются истинным зрением)")} · дальность установки {DescriptionBlocks.Val("500")} → {DescriptionBlocks.Guard("700")} {DescriptionBlocks.Muted("(+200)")}")
                    .Stat("Предметы из портала", $"применение всех предметов, кроме телепортов, не выходя из укрытия {DescriptionBlocks.Muted("(вылетают из связанного портала у курсора)")}")
                    .Stat("Перемещение союзников", $"личная перезарядка {DescriptionBlocks.Val(DescriptionBlocks.Sec(BrunoTalents.AllyPortalCooldown, "0"))} · до {DescriptionBlocks.Guard(DescriptionBlocks.Sec(BrunoTalents.AllyPortalHideDuration, "0.#"))} внутри {DescriptionBlocks.Muted("(обычный вход и выход)")}")
                    .TalentPoints("red", "RANDOM BULLSHIT GO (F)", "Hud/bruno_d",
                        $"Находясь внутри портала, Бруно может применять любые предметы, кроме телепортов {DescriptionBlocks.Muted("(блинк, шаг, калейдоскоп, повторный перенос летучей мыши запрещены)")} — они вылетают или ставятся от связанного портала, ближайшего к курсору.",
                        $"Порталы Бруно становятся {DescriptionBlocks.Guard("невидимыми")} для противников (просвечиваются истинным зрением: тотемами-разоблачителями и пылью) и устанавливаются на {DescriptionBlocks.Guard("+200")} дальше ({DescriptionBlocks.Val("500 → 700")}).",
                        $"Союзные герои могут взаимодействовать с открытыми порталами Бруно кликом ПКМ {DescriptionBlocks.Muted("(или через A-клик, если включено в настройках)")} с личной перезарядкой {DescriptionBlocks.Val(DescriptionBlocks.Sec(BrunoTalents.AllyPortalCooldown, "0"))}, скрываясь до {DescriptionBlocks.Guard(DescriptionBlocks.Sec(BrunoTalents.AllyPortalHideDuration, "0.#"))} и выходя из выбранного курсором связанного портала по {DescriptionBlocks.Val("ПКМ")}, {DescriptionBlocks.Val("Q")} или {DescriptionBlocks.Val("Стоп")}.")
                    .ToString(),

                _ => null,
            };
            return desc != null;
        }
    }
}
