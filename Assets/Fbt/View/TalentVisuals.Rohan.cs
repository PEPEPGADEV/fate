using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Fbt.View
{
    public static partial class TalentVisual
    {
        const float RohanAspect = 1056f / 680f; // 1.5529 exact emblem texture aspect
        const float RohanCenterY = 0.500f;
        const int RohanRow4UnityStartY = 24;
        const int RohanRow4StripHeight = 160;
        const string RohanEmblemResourcePath = "Hud/rohan_manga_emblem";
        const string RohanColorResourcePath = "Hud/rohan_manga_color";
        const string RohanPartsResourcePath = "Hud/rohan_manga_parts";
        const string RohanPigRow4BwResourcePath = "Hud/rohan_manga_row4_pig_bw";
        const string RohanPigRow4ColorResourcePath = "Hud/rohan_manga_row4_pig_color";
        const string RohanRoosterRow4BwResourcePath = "Hud/rohan_manga_row4_rooster_bw";
        const string RohanRoosterRow4ColorResourcePath = "Hud/rohan_manga_row4_rooster_color";

        // Cached source pixel buffers (B&W unlearned edition + full-color unlocked edition + Red-branch Row 4 strips + part map)
        // & reusable dynamic composite texture (updated only on state/hover change).
        static bool rohanAssetsLoaded;
        static int rohanTexW, rohanTexH;
        static Color32[] rohanBasePixels;
        static Color32[] rohanColorPixels;
        static Color32[] rohanPigRow4BwPixels;
        static Color32[] rohanPigRow4ColPixels;
        static Color32[] rohanRoosterRow4BwPixels;
        static Color32[] rohanRoosterRow4ColPixels;
        static Color32[] rohanPartPixels;
        static Color32[] rohanWorkPixels;
        static Texture2D rohanCompositeTex;

        static bool rohanCompositeValid;
        static bool rohanReloadHooked;
        static ushort rohanLastMask, rohanLastAvail;
        static int rohanLastHover = -2, rohanLastReject = -2;
        static readonly RasterEmblemPartMode[] RohanPartModes = new RasterEmblemPartMode[TalentCatalog.TotalCount];
        static readonly Vector2[] RohanCrossScratch = new Vector2[2];

        // Exact normalized manga panel polygons in 4 clean full-width rows (indexed by node id 0..13; 11 is Fountain Pen).
        // Story reads Japanese manga order (Right -> Left, Row 1 -> Row 2 -> Row 3 -> Row 4):
        // Row 1: 1 (Rohan draws) -> 8 (Golden ink stroke) -> 0 (Pig & Rooster courtyard standoff)
        // Row 2: 13 (Red Rooster roar) -> 12 (Red Classic Pig charge)
        // Row 3: 7 (Rohan strikes gong!) -> 3 (Rooster feather barrage) -> 2 (Pig iron stance) -> 9 (Bomb-fuse Pig & Rooster golden charge)
        // Row 4: Dynamic ending based on Red talent (Neutral cliffhanger / Pig Victory & Rohan feeds it / Rooster Victory & Rohan roasts it)
        static readonly Vector2[][] RohanPanelPolys =
        {
            // 0 (White): Row 1 left — courtyard standoff
            new[] { new Vector2(0.0549f, 0.0706f), new Vector2(0.2140f, 0.0706f), new Vector2(0.2008f, 0.2412f), new Vector2(0.0549f, 0.2412f) },
            // 1 (White): Row 1 right — Rohan raising pen
            new[] { new Vector2(0.4470f, 0.0706f), new Vector2(0.5966f, 0.0706f), new Vector2(0.5966f, 0.2412f), new Vector2(0.4337f, 0.2412f) },
            // 2 (White): Row 3 mid-left — mid-air collision
            new[] { new Vector2(0.2178f, 0.5529f), new Vector2(0.3352f, 0.5529f), new Vector2(0.3277f, 0.7324f), new Vector2(0.2083f, 0.7324f) },
            // 3 (White): Row 3 mid-right — Pig bracing in white steam
            new[] { new Vector2(0.3466f, 0.5529f), new Vector2(0.4640f, 0.5529f), new Vector2(0.4545f, 0.7324f), new Vector2(0.3390f, 0.7324f) },
            // 4 (White): Row 4 far-left — Smug Rohan holding finished page
            new[] { new Vector2(0.0549f, 0.7500f), new Vector2(0.1799f, 0.7500f), new Vector2(0.1875f, 0.9294f), new Vector2(0.0549f, 0.9294f) },
            // 5 (White): Row 4 mid-left — bandaged Pig & Rooster truce glare
            new[] { new Vector2(0.1913f, 0.7500f), new Vector2(0.3068f, 0.7500f), new Vector2(0.3144f, 0.9294f), new Vector2(0.1989f, 0.9294f) },
            // 6 (White): Row 4 mid-right — smoke clearing over crater
            new[] { new Vector2(0.3182f, 0.7500f), new Vector2(0.4337f, 0.7500f), new Vector2(0.4432f, 0.9294f), new Vector2(0.3258f, 0.9294f) },
            // 7 (White): Row 3 far-right — soaring Rooster feather barrage
            new[] { new Vector2(0.4754f, 0.5529f), new Vector2(0.5966f, 0.5529f), new Vector2(0.5966f, 0.7324f), new Vector2(0.4659f, 0.7324f) },
            // 8 (Yellow): Row 1 center — golden ink creation stroke
            new[] { new Vector2(0.2254f, 0.0706f), new Vector2(0.4356f, 0.0706f), new Vector2(0.4223f, 0.2412f), new Vector2(0.2121f, 0.2412f) },
            // 9 (Yellow): Row 3 far-left — lit bomb-fuse Pig & flaming Rooster golden charge
            new[] { new Vector2(0.0549f, 0.5529f), new Vector2(0.2064f, 0.5529f), new Vector2(0.1970f, 0.7324f), new Vector2(0.0549f, 0.7324f) },
            // 10 (Yellow): Row 4 far-right — colossal golden courtyard explosion
            new[] { new Vector2(0.4451f, 0.7500f), new Vector2(0.5966f, 0.7500f), new Vector2(0.5966f, 0.9294f), new Vector2(0.4545f, 0.9294f) },
            // 11 (Yellow): Separate Fountain Pen (no rectangular panel polygon)
            null,
            // 12 (Red): Row 2 left — classic low-poly Pig
            new[] { new Vector2(0.0549f, 0.2588f), new Vector2(0.3324f, 0.2588f), new Vector2(0.3059f, 0.5353f), new Vector2(0.0549f, 0.5353f) },
            // 13 (Red): Row 2 right — fierce Rooster
            new[] { new Vector2(0.3456f, 0.2588f), new Vector2(0.5966f, 0.2588f), new Vector2(0.5966f, 0.5353f), new Vector2(0.3191f, 0.5353f) },
        };

        // Post-factum ink conduits linking unlocked story beats right-to-left across manga gutters & from the pen.
        static readonly EmblemConduit[] RohanConduits =
        {
            new EmblemConduit(1, 8, new[] { new Vector2(0.5758f, 0.2088f), new Vector2(0.4420f, 0.2090f), new Vector2(0.4040f, 0.2091f) }),
            new EmblemConduit(8, 0, new[] { new Vector2(0.4040f, 0.2091f), new Vector2(0.2180f, 0.2091f), new Vector2(0.1824f, 0.2091f) }),
            new EmblemConduit(0, 12, new[] { new Vector2(0.1824f, 0.2091f), new Vector2(0.1300f, 0.2500f), new Vector2(0.0777f, 0.5000f) }),
            new EmblemConduit(8, 12, new[] { new Vector2(0.4040f, 0.2091f), new Vector2(0.2850f, 0.2500f), new Vector2(0.0777f, 0.5000f) }),
            new EmblemConduit(8, 13, new[] { new Vector2(0.4040f, 0.2091f), new Vector2(0.4600f, 0.2500f), new Vector2(0.5758f, 0.5029f) }),
            new EmblemConduit(1, 13, new[] { new Vector2(0.5758f, 0.2088f), new Vector2(0.5758f, 0.3560f), new Vector2(0.5758f, 0.5029f) }),
            new EmblemConduit(12, 9, new[] { new Vector2(0.0777f, 0.5000f), new Vector2(0.1280f, 0.5440f), new Vector2(0.1778f, 0.7001f) }),
            new EmblemConduit(12, 2, new[] { new Vector2(0.0777f, 0.5000f), new Vector2(0.2300f, 0.5440f), new Vector2(0.3082f, 0.7001f) }),
            new EmblemConduit(13, 3, new[] { new Vector2(0.5758f, 0.5029f), new Vector2(0.4600f, 0.5440f), new Vector2(0.4354f, 0.7001f) }),
            new EmblemConduit(13, 7, new[] { new Vector2(0.5758f, 0.5029f), new Vector2(0.5758f, 0.6010f), new Vector2(0.5758f, 0.7000f) }),
            new EmblemConduit(7, 3, new[] { new Vector2(0.5758f, 0.7000f), new Vector2(0.5060f, 0.7001f), new Vector2(0.4354f, 0.7001f) }),
            new EmblemConduit(3, 2, new[] { new Vector2(0.4354f, 0.7001f), new Vector2(0.3720f, 0.7001f), new Vector2(0.3082f, 0.7001f) }),
            new EmblemConduit(2, 9, new[] { new Vector2(0.3082f, 0.7001f), new Vector2(0.2430f, 0.7001f), new Vector2(0.1778f, 0.7001f) }),
            new EmblemConduit(7, 10, new[] { new Vector2(0.5758f, 0.7000f), new Vector2(0.5758f, 0.7985f), new Vector2(0.5758f, 0.8971f) }),
            new EmblemConduit(10, 6, new[] { new Vector2(0.5758f, 0.8971f), new Vector2(0.4980f, 0.8971f), new Vector2(0.4206f, 0.8972f) }),
            new EmblemConduit(6, 5, new[] { new Vector2(0.4206f, 0.8972f), new Vector2(0.3560f, 0.8971f), new Vector2(0.2922f, 0.8971f) }),
            new EmblemConduit(5, 4, new[] { new Vector2(0.2922f, 0.8971f), new Vector2(0.2280f, 0.8971f), new Vector2(0.1653f, 0.8971f) }),
            new EmblemConduit(3, 6, new[] { new Vector2(0.4354f, 0.7001f), new Vector2(0.4280f, 0.7985f), new Vector2(0.4206f, 0.8972f) }),
            new EmblemConduit(2, 5, new[] { new Vector2(0.3082f, 0.7001f), new Vector2(0.3000f, 0.7985f), new Vector2(0.2922f, 0.8971f) }),
            new EmblemConduit(9, 4, new[] { new Vector2(0.1778f, 0.7001f), new Vector2(0.1715f, 0.7985f), new Vector2(0.1653f, 0.8971f) }),
            // Fountain pen (11) ink arcs bridging to the right side of the manuscript page
            new EmblemConduit(11, 1, new[] { new Vector2(0.8223f, 0.4660f), new Vector2(0.7350f, 0.3050f), new Vector2(0.5758f, 0.2088f) }),
            new EmblemConduit(11, 13, new[] { new Vector2(0.8223f, 0.4660f), new Vector2(0.7000f, 0.4840f), new Vector2(0.5758f, 0.5029f) }),
            new EmblemConduit(11, 10, new[] { new Vector2(0.8223f, 0.4660f), new Vector2(0.6760f, 0.8650f), new Vector2(0.5758f, 0.8971f) }),
        };

        static EmblemSpace RohanSpace(float stageW, float stageH)
        {
            float unit = Mathf.Min(stageH * 0.96f, (stageW * 0.94f) / RohanAspect);
            return new EmblemSpace(stageW, stageH, unit * RohanAspect, unit, RohanCenterY, 432f);
        }

        static void DisposeRohanComposite()
        {
            ViewRuntimeUtils.DestroySafe(ref rohanCompositeTex);
            rohanAssetsLoaded = false;
            rohanCompositeValid = false;
        }

        static bool EnsureRohanAssets()
        {
            if (rohanAssetsLoaded && rohanBasePixels != null && rohanColorPixels != null && rohanPartPixels != null && rohanCompositeTex != null)
                return true;

            var baseTex = Resources.Load<Texture2D>(RohanEmblemResourcePath);
            var colorTex = Resources.Load<Texture2D>(RohanColorResourcePath);
            var partTex = Resources.Load<Texture2D>(RohanPartsResourcePath);
            if (baseTex == null || colorTex == null || partTex == null || !baseTex.isReadable || !colorTex.isReadable || !partTex.isReadable)
                return false;
            if (baseTex.width != partTex.width || baseTex.height != partTex.height
                || baseTex.width != colorTex.width || baseTex.height != colorTex.height)
                return false;

            rohanTexW = baseTex.width;
            rohanTexH = baseTex.height;
            rohanBasePixels = baseTex.GetPixels32();
            rohanColorPixels = colorTex.GetPixels32();
            rohanPartPixels = partTex.GetPixels32();
            rohanWorkPixels = new Color32[rohanBasePixels.Length];

            rohanPigRow4BwPixels = TryLoadRohanRow4Strip(RohanPigRow4BwResourcePath, rohanTexW);
            rohanPigRow4ColPixels = TryLoadRohanRow4Strip(RohanPigRow4ColorResourcePath, rohanTexW);
            rohanRoosterRow4BwPixels = TryLoadRohanRow4Strip(RohanRoosterRow4BwResourcePath, rohanTexW);
            rohanRoosterRow4ColPixels = TryLoadRohanRow4Strip(RohanRoosterRow4ColorResourcePath, rohanTexW);

            ViewRuntimeUtils.DestroySafe(ref rohanCompositeTex);
            rohanCompositeTex = new Texture2D(rohanTexW, rohanTexH, TextureFormat.RGBA32, mipChain: false, linear: false)
            {
                name = "RohanMangaEmblemComposite",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            if (!rohanReloadHooked)
            {
                rohanReloadHooked = true;
#if UNITY_EDITOR
                AssemblyReloadEvents.beforeAssemblyReload += DisposeRohanComposite;
#endif
            }
            rohanAssetsLoaded = true;
            rohanCompositeValid = false;
            return true;
        }

        static Color32[] TryLoadRohanRow4Strip(string resourcePath, int expectedW)
        {
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null || !tex.isReadable || tex.width != expectedW || tex.height != RohanRow4StripHeight)
                return null;
            return tex.GetPixels32();
        }

        static int HitTestRohanEmblem(Rect rect, Vector2 localPos)
        {
            if (rect.width <= 4f || rect.height <= 4f) return -1;
            var p = RohanSpace(rect.width, rect.height).Unmap(localPos);
            if (p.x < 0f || p.x > 1f || p.y < 0f || p.y > 1f) return -1;

            if (EnsureRohanAssets())
            {
                int px = Mathf.Clamp(Mathf.RoundToInt(p.x * (rohanTexW - 1)), 0, rohanTexW - 1);
                int py = Mathf.Clamp(Mathf.RoundToInt((1f - p.y) * (rohanTexH - 1)), 0, rohanTexH - 1);
                int idx = py * rohanTexW + px;
                var bPix = rohanBasePixels[idx];
                var pPix = rohanPartPixels[idx];
                int pid = RasterEmblemCompositor.DecodePartId(pPix.r);

                // 1. Direct pixel hit inside any manga panel or the fountain pen.
                if (bPix.a > 24 && (uint)pid < TalentCatalog.TotalCount)
                    return pid;

                // 2. Crisp outer contour forgiveness around the fountain pen silhouette.
                if (bPix.a <= 24 && pPix.g >= 165 && (uint)pid < TalentCatalog.TotalCount)
                    return pid;
            }

            // 3. Fallback polygon hit for manga panels & nearest gem pin.
            for (int i = 0; i < RohanPanelPolys.Length; i++)
                if (RohanPanelPolys[i] != null && PointInPolygon(p, RohanPanelPolys[i], false))
                    return i;

            return HitTestNearestAnchor(p, TalentCatalog.RohanTree, 0.024f, RohanAspect);
        }

        static bool TryBuildRohanBackdrop(
            Rect rect, ushort mask, ushort availMask, int hoveredNodeIndex, int rejectedNodeIndex,
            out Texture2D texture, out Rect bounds)
        {
            texture = null;
            bounds = default;
            if (rect.width <= 4f || rect.height <= 4f || !EnsureRohanAssets())
                return false;

            if (!rohanCompositeValid || mask != rohanLastMask || availMask != rohanLastAvail
                || hoveredNodeIndex != rohanLastHover || rejectedNodeIndex != rohanLastReject)
            {
                RebuildRohanComposite(mask, availMask, hoveredNodeIndex, rejectedNodeIndex);
                rohanLastMask = mask;
                rohanLastAvail = availMask;
                rohanLastHover = hoveredNodeIndex;
                rohanLastReject = rejectedNodeIndex;
                rohanCompositeValid = true;
            }

            var space = RohanSpace(rect.width, rect.height);
            var tl = space.Map(0f, 0f);
            var br = space.Map(1f, 1f);
            bounds = Rect.MinMaxRect(tl.x, tl.y, br.x, br.y);
            texture = rohanCompositeTex;
            return true;
        }

        static void DrawRohanEmblemStage(
            Painter2D p, Rect rect, IReadOnlyList<TalentNodeDef> tree,
            ushort mask, ushort availMask, int hoveredNodeIndex, int rejectedNodeIndex)
        {
            if (tree == null || tree.Count == 0) return;
            var space = RohanSpace(rect.width, rect.height);
            float scale = space.ScaleNorm;
            p.lineJoin = LineJoin.Miter;
            p.lineCap = LineCap.Butt;

            // Pass 0: subtle resting tier frames on Red & Yellow panels so tiers read cleanly before unlocking.
            // Pass 1: luminous active/hovered/rejected panel frame glows and excluded Red strike-through.
            for (int pass = 0; pass < 2; pass++)
            {
                bool focusPass = pass == 1;
                for (int i = 0; i < RohanPanelPolys.Length && i < tree.Count; i++)
                {
                    var poly = RohanPanelPolys[i];
                    if (poly == null) continue;
                    var node = tree[i];
                    var s = new EmblemPartState(Loadouts.Rohan, mask, availMask, i, hoveredNodeIndex, rejectedNodeIndex);
                    bool active = s.Unlocked || s.Hovered || s.Rejected;
                    if (focusPass != active) continue;

                    Color tierCol = TierColor(node.Tier);
                    if (s.Rejected)
                    {
                        var rejCol = new Color(1.00f, 0.24f, 0.28f, 1f);
                        DrawEmblemPolygonGlow(p, space, poly, false, 1.35f, rejCol);
                        StrokeEmblemPolygon(p, space, poly, false, new Color(1.00f, 0.56f, 0.56f, 0.98f), 2.8f * scale);
                    }
                    else if (s.Excluded)
                    {
                        StrokeEmblemPolygon(p, space, poly, false, new Color(0.28f, 0.16f, 0.18f, 0.72f), 2.0f * scale);
                        if (node.Tier == TalentTier.Red)
                        {
                            var crossCol = new Color(0.55f, 0.18f, 0.22f, s.Hovered ? 0.62f : 0.42f);
                            RohanCrossScratch[0] = poly[0];
                            RohanCrossScratch[1] = poly[2];
                            StrokeEmblemPath(p, space, RohanCrossScratch, false, crossCol, 2.2f * scale);
                            RohanCrossScratch[0] = poly[1];
                            RohanCrossScratch[1] = poly[3];
                            StrokeEmblemPath(p, space, RohanCrossScratch, false, crossCol, 2.2f * scale);
                        }
                    }
                    else if (active)
                    {
                        Color glowCol = node.Tier == TalentTier.White
                            ? new Color(0.84f, 0.94f, 1.00f, 1f)
                            : tierCol;
                        float boost = s.Hovered ? 1.25f : 0.88f;
                        DrawEmblemPolygonGlow(p, space, poly, false, boost, glowCol);
                        Color strokeCol = s.Hovered
                            ? HudTheme.Lighten(glowCol, 0.36f)
                            : HudTheme.Lighten(glowCol, 0.16f);
                        strokeCol.a = s.Hovered ? 0.98f : 0.88f;
                        StrokeEmblemPolygon(p, space, poly, false, strokeCol, (s.Hovered ? 3.0f : 2.3f) * scale);
                    }
                    else if (node.Tier == TalentTier.Red)
                    {
                        Color rim = new Color(0.88f, 0.16f, 0.24f, s.Available ? 0.82f : 0.58f);
                        StrokeEmblemPolygon(p, space, poly, false, rim, (s.Available ? 2.4f : 1.8f) * scale);
                    }
                    else if (node.Tier == TalentTier.Yellow)
                    {
                        Color rim = new Color(0.95f, 0.74f, 0.22f, s.Available ? 0.80f : 0.54f);
                        StrokeEmblemPolygon(p, space, poly, false, rim, (s.Available ? 2.2f : 1.6f) * scale);
                    }
                    else if (s.Available)
                    {
                        Color rim = new Color(0.76f, 0.90f, 1.00f, 0.48f);
                        StrokeEmblemPolygon(p, space, poly, false, rim, 1.5f * scale);
                    }
                }
            }

            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;
            DrawEmblemConduits(p, space, Loadouts.Rohan, RohanConduits, tree, mask, hoveredNodeIndex, contrastWhite: true);
            DrawEmblemGemMarkers(p, space, Loadouts.Rohan, tree, mask, availMask, hoveredNodeIndex, rejectedNodeIndex, backingExtra: 2.2f, backingAlpha: 0.92f);
        }

        static void RebuildRohanComposite(ushort mask, ushort availMask, int hoveredNodeIndex, int rejectedNodeIndex)
        {
            var modes = RohanPartModes;
            for (int i = 0; i < modes.Length; i++)
            {
                var s = new EmblemPartState(Loadouts.Rohan, mask, availMask, i, hoveredNodeIndex, rejectedNodeIndex);
                modes[i] = s.Rejected ? RasterEmblemPartMode.Rejected
                    : s.Excluded ? (s.Hovered ? RasterEmblemPartMode.ExcludedHovered : RasterEmblemPartMode.Excluded)
                    : s.Unlocked ? (s.Hovered ? RasterEmblemPartMode.UnlockedHovered : RasterEmblemPartMode.Unlocked)
                    : s.Hovered ? RasterEmblemPartMode.Hovered
                    : s.Available ? RasterEmblemPartMode.Available
                    : RasterEmblemPartMode.Idle;
            }

            var srcBw = rohanBasePixels;
            var srcCol = rohanColorPixels;
            var map = rohanPartPixels;
            var dst = rohanWorkPixels;
            int count = srcBw.Length;
            const float Inv255 = 1f / 255f;

            // Bottom row (panels 10, 6, 5, 4) dynamically rewrites its story ending based on the chosen Red capstone
            // (or previews the branch when hovering Red 12/13 before either Red is chosen):
            // 1 = Pig Victory (Rohan feeds the Pig), 2 = Rooster Victory -> Roasted (Rohan roasts the Rooster), 0 = Neutral cliffhanger.
            int row4Branch = (mask & (1 << 12)) != 0 ? 1
                : (mask & (1 << 13)) != 0 ? 2
                : hoveredNodeIndex == 12 ? 1
                : hoveredNodeIndex == 13 ? 2
                : 0;
            Color32[] branchBw = row4Branch == 1 ? rohanPigRow4BwPixels : row4Branch == 2 ? rohanRoosterRow4BwPixels : null;
            Color32[] branchCol = row4Branch == 1 ? rohanPigRow4ColPixels : row4Branch == 2 ? rohanRoosterRow4ColPixels : null;
            if (branchBw == null || branchCol == null) { branchBw = null; branchCol = null; }
            int row4Offset = RohanRow4UnityStartY * rohanTexW;

            for (int i = 0; i < count; i++)
            {
                var sp = srcBw[i];
                var mp = map[i];
                byte aByte = sp.a;
                byte auraByte = mp.g;

                if (aByte == 0 && auraByte == 0)
                {
                    dst[i] = default;
                    continue;
                }

                int pid = RasterEmblemCompositor.DecodePartId(mp.r);
                var mode = (uint)pid < TalentCatalog.TotalCount ? modes[pid] : RasterEmblemPartMode.Idle;

                // Pure exterior aura halo outside the manuscript page & fountain pen.
                if (aByte <= 20)
                {
                    if (auraByte == 0)
                    {
                        dst[i] = default;
                        continue;
                    }
                    ComputeRohanAuraColor(pid, mode, out float ar, out float ag, out float ab, out float aStrength);
                    float af = (auraByte * Inv255) * aStrength;
                    dst[i] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(ar * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(ag * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(ab * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(af * 255f), 0, 255));
                    continue;
                }

                bool useBranch = branchBw != null && (pid == 4 || pid == 5 || pid == 6 || pid == 10);
                int branchIdx = i - row4Offset;
                if (useBranch && (uint)branchIdx < (uint)branchBw.Length)
                    sp = branchBw[branchIdx];

                float r = sp.r * Inv255;
                float g = sp.g * Inv255;
                float b = sp.b * Inv255;

                if ((uint)pid < TalentCatalog.TotalCount)
                {
                    var cp = useBranch && (uint)branchIdx < (uint)branchCol.Length ? branchCol[branchIdx] : srcCol[i];
                    float cr = cp.r * Inv255;
                    float cg = cp.g * Inv255;
                    float cb = cp.b * Inv255;
                    float rim = mp.b * Inv255;
                    float gold = mp.a > 128 ? (mp.a - 128) / 127f : 0f;
                    ApplyRohanPartGrading(pid, mode, rim, gold, cr, cg, cb, ref r, ref g, ref b);
                }

                // Softly blend silhouette anti-aliased edge pixels with the outer aura.
                if (aByte < 240 && auraByte > 0)
                {
                    ComputeRohanAuraColor(pid, mode, out float ar, out float ag, out float ab, out float aStrength);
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

            rohanCompositeTex.SetPixels32(dst);
            rohanCompositeTex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
        }

        static void ComputeRohanAuraColor(int pid, RasterEmblemPartMode mode, out float r, out float g, out float b, out float strength)
        {
            if (pid == 11)
            {
                if (mode == RasterEmblemPartMode.Rejected)
                {
                    r = 1.00f; g = 0.22f; b = 0.26f; strength = 0.92f;
                    return;
                }
                if (mode == RasterEmblemPartMode.Unlocked || mode == RasterEmblemPartMode.UnlockedHovered || mode == RasterEmblemPartMode.Hovered)
                {
                    bool bright = mode == RasterEmblemPartMode.Hovered || mode == RasterEmblemPartMode.UnlockedHovered;
                    r = 1.00f; g = 0.82f; b = 0.24f; strength = bright ? 0.95f : 0.82f;
                    return;
                }
                if (mode == RasterEmblemPartMode.Available)
                {
                    r = 0.94f; g = 0.78f; b = 0.30f; strength = 0.62f;
                    return;
                }
            }

            // Cohesive Rohan emerald-mint Stand aura around the manuscript page & resting fountain pen.
            r = 0.26f; g = 0.84f; b = 0.56f; strength = 0.50f;
        }

        static void ApplyRohanPartGrading(
            int pid, RasterEmblemPartMode mode, float rim, float gold,
            float cr, float cg, float cb,
            ref float r, ref float g, ref float b)
        {
            float lum = 0.299f * r + 0.587f * g + 0.114f * b;
            // Smooth ink-line guard: keeps pure black manga ink outlines razor sharp.
            float ink = Mathf.Clamp01((lum - 0.10f) / 0.18f);

            if (mode == RasterEmblemPartMode.Rejected)
            {
                float k = 0.58f * ink;
                r = Mathf.Lerp(r, 0.96f, k);
                g = Mathf.Lerp(g, 0.18f, k);
                b = Mathf.Lerp(b, 0.24f, k);
                BlendRim(ref r, ref g, ref b, rim * 0.82f, 1.00f, 0.44f, 0.46f);
                return;
            }

            // --- EXCLUDED (unchosen Red capstone) ---
            if (mode == RasterEmblemPartMode.Excluded || mode == RasterEmblemPartMode.ExcludedHovered)
            {
                float lift = mode == RasterEmblemPartMode.ExcludedHovered ? 0.06f : 0.01f;
                r = lum * 0.35f + lift * 1.15f;
                g = lum * 0.33f + lift * 0.90f;
                b = lum * 0.37f + lift;
                BlendRim(ref r, ref g, ref b, rim * (mode == RasterEmblemPartMode.ExcludedHovered ? 0.50f : 0.28f), 0.62f, 0.22f, 0.26f);
                return;
            }

            // --- UNLOCKED: 100% FULL-COLOR JOJO MANGA ILLUSTRATION (prevailing color baked into the art!) ---
            if (mode == RasterEmblemPartMode.Unlocked || mode == RasterEmblemPartMode.UnlockedHovered)
            {
                bool hovered = mode == RasterEmblemPartMode.UnlockedHovered;
                r = cr;
                g = cg;
                b = cb;
                if (hovered)
                {
                    float lift = 0.06f * ink;
                    r = Mathf.Clamp01(r + lift);
                    g = Mathf.Clamp01(g + lift);
                    b = Mathf.Clamp01(b + lift);
                }

                if (pid == 12 || pid == 13)
                {
                    BlendRim(ref r, ref g, ref b, rim * (hovered ? 0.58f : 0.34f), 1.00f, hovered ? 0.42f : 0.24f, hovered ? 0.44f : 0.28f);
                }
                else if (pid == 11)
                {
                    if (gold > 0.15f)
                    {
                        float gb = gold * (hovered ? 0.22f : 0.14f);
                        r = Mathf.Clamp01(r + gb);
                        g = Mathf.Clamp01(g + gb * 0.88f);
                        b = Mathf.Clamp01(b + gb * 0.30f);
                    }
                    BlendRim(ref r, ref g, ref b, rim * (hovered ? 0.64f : 0.42f), 1.00f, 0.90f, 0.44f);
                }
                else if (pid >= 8 && pid <= 10)
                {
                    BlendRim(ref r, ref g, ref b, rim * (hovered ? 0.56f : 0.32f), 1.00f, 0.88f, 0.38f);
                }
                else
                {
                    BlendRim(ref r, ref g, ref b, rim * (hovered ? 0.52f : 0.28f), 0.92f, 0.97f, 1.00f);
                }
                return;
            }

            // --- HOVERED (unlearned preview): magical 65% color awakening right under the cursor! ---
            if (mode == RasterEmblemPartMode.Hovered)
            {
                const float Reveal = 0.65f;
                r = Mathf.Lerp(r, cr, Reveal);
                g = Mathf.Lerp(g, cg, Reveal);
                b = Mathf.Lerp(b, cb, Reveal);

                if (pid == 12 || pid == 13)
                    BlendRim(ref r, ref g, ref b, rim * 0.56f, 1.00f, 0.36f, 0.40f);
                else if (pid >= 8 && pid <= 11)
                    BlendRim(ref r, ref g, ref b, rim * 0.56f, 1.00f, 0.88f, 0.42f);
                else
                    BlendRim(ref r, ref g, ref b, rim * 0.50f, 0.86f, 0.95f, 1.00f);
                return;
            }

            // --- AVAILABLE (unlearned with currency): crisp B&W manga with a subtle 14% color whisper + inviting rim ---
            if (mode == RasterEmblemPartMode.Available)
            {
                const float Whisper = 0.14f;
                r = Mathf.Lerp(r, cr, Whisper);
                g = Mathf.Lerp(g, cg, Whisper);
                b = Mathf.Lerp(b, cb, Whisper);
                if (pid == 12 || pid == 13)
                    BlendRim(ref r, ref g, ref b, rim * 0.36f, 0.92f, 0.20f, 0.26f);
                else if (pid >= 8 && pid <= 11)
                    BlendRim(ref r, ref g, ref b, rim * 0.34f, 0.98f, 0.80f, 0.28f);
                else
                    BlendRim(ref r, ref g, ref b, rim * 0.24f, 0.82f, 0.92f, 1.00f);
                return;
            }

            // --- IDLE (unlearned): authentic B&W Japanese manga ink + subtle tier edge cue on Red & Yellow panels ---
            if (pid == 12 || pid == 13)
                BlendRim(ref r, ref g, ref b, rim * 0.20f, 0.88f, 0.18f, 0.24f);
            else if (pid >= 8 && pid <= 10)
                BlendRim(ref r, ref g, ref b, rim * 0.18f, 0.94f, 0.74f, 0.22f);
        }

        static bool TryGetRohanTitle(TalentNodeDef node, out string title)
        {
            title = node.Index switch
            {
                RohanTalents.VitalityAndSpeed => "Выдержка мангаки",
                RohanTalents.Intelligence => "Гений пера",
                RohanTalents.RippedPageDuration => "Глубокий вырыв",
                RohanTalents.RippedPageSlow => "Тяжёлые страницы",
                RohanTalents.RangeRW => "Твёрдая рука",
                RohanTalents.MeleeQStun => "Резкий штрих",
                RohanTalents.DamageER => "Острое перо",
                RohanTalents.SeeEnemyGold => "Редакторский взгляд",
                RohanTalents.Zeal => "Рвение",
                RohanTalents.ImmortalArt => "Бессмертное искусство",
                RohanTalents.ManuscriptDetonation => "Взрыв рукописи",
                RohanTalents.WriteStory => "Написать историю",
                RohanTalents.BeneficialArt => "Искусство во благо",
                RohanTalents.HarmfulArt => "Искусство во вред",
                _ => null,
            };
            return title != null;
        }

        static bool TryGetRohanDescription(TalentNodeDef node, out string description)
        {
            description = node.Index switch
            {
                RohanTalents.VitalityAndSpeed => DescriptionBlocks.Create()
                    .Summary("Повышает живучесть и подвижность Рохана и его Стенда.")
                    .Stat("Здоровье", DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(RohanTalents.BonusHealth, "0")}"))
                    .Stat("Скорость бега", DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(RohanTalents.BonusMoveSpeed, "0")}"))
                    .ToString(),

                RohanTalents.Intelligence => DescriptionBlocks.Create()
                    .Summary("Увеличивает основной атрибут Рохана, усиливая урон и эффекты, зависящие от интеллекта.")
                    .Stat("Интеллект", DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(RohanTalents.BonusIntelligence, "0")}"))
                    .ToString(),

                RohanTalents.RippedPageDuration => DescriptionBlocks.Create()
                    .AbilityIcon("E", "Hud/rohan_e", "Вырвать страницу")
                    .Summary("Увеличивает время, на которое вырванная страница отключает случайную базовую способность противника (E, усиленная Q, пачка бумаги и T с «Бессмертным искусством»).")
                    .Stat("Прибавка к длительности", DescriptionBlocks.Ctrl($"+{DescriptionBlocks.Sec(RohanTalents.RippedPageDurationBonus, "0")}"))
                    .ToString(),

                RohanTalents.RippedPageSlow => DescriptionBlocks.Create()
                    .AbilityIcon("E", "Hud/rohan_e", "Вырвать страницу")
                    .Summary("Каждая действующая вырванная страница дополнительно замедляет передвижение цели.")
                    .Stat("Замедление за страницу", DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(RohanTalents.RippedPageSlowPerPage, "0")}%"))
                    .Note("Суммируется за все одновременно вырванные у цели страницы и исчезает по мере их возвращения или развеивания.")
                    .ToString(),

                RohanTalents.RangeRW => DescriptionBlocks.Create()
                    .AbilityIcon("W", "Hud/rohan_w", "За шкирку")
                    .AbilityIcon("R", "Hud/rohan_r", "Предохранитель")
                    .Summary("Увеличивает дальность применения «За шкирку» (W), дальность рывка «Предохранителя» (R) и максимальный поводок Heaven's Door.")
                    .Stat("Дальность W и R", DescriptionBlocks.Val($"+{DescriptionBlocks.Num(RohanTalents.BonusRangeRW, "0")}"))
                    .ToString(),

                RohanTalents.MeleeQStun => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/rohan_q_melee", "Взмахи пером")
                    .Summary("Первый удар ближней серии взмахов пером (Q) кратковременно оглушает цель, позволяя сбивать применение способностей.")
                    .Stat("Оглушение", DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(RohanTalents.MeleeQStunDuration, "0.#")))
                    .ToString(),

                RohanTalents.DamageER => DescriptionBlocks.Create()
                    .AbilityIcon("E", "Hud/rohan_e", "Вырвать страницу")
                    .AbilityIcon("R", "Hud/rohan_r", "Предохранитель")
                    .Summary("Усиливает масштабирование урона от интеллекта у способностей «Вырвать страницу» (E, включая пачку бумаги) и «Предохранитель» (R).")
                    .Stat("Вырвать страницу (E)", DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(RohanTalents.DamageEIntBonus, "0.##")} × ИНТ"))
                    .Stat("Пачка бумаги (E)", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(RohanTalents.DamagePaperStackIntBonus, "0.##")} × ИНТ")} {DescriptionBlocks.Muted("(1 → 1.2 · закидывание 3 → 3.6 · взрыв 2.2 → 2.64)")}")
                    .Stat("Предохранитель (R)", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(RohanTalents.DamageRIntBonus, "0.##")} × ИНТ")} {DescriptionBlocks.Muted("(2 → 2.4)")}")
                    .ToString(),

                RohanTalents.SeeEnemyGold => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/rohan_d", "Heaven's Door")
                    .Summary("В дополнение к предметам врагов Рохан всегда видит их текущее количество золота — в таблице счёта, в верхней панели и при осмотре, даже если противник скрыт в тумане войны.")
                    .ToString(),

                RohanTalents.Zeal => DescriptionBlocks.Create()
                    .AbilityIcon("F", "Hud/rohan_f", "Вдохновение")
                    .Summary("«Вдохновение» (F) дополнительно восстанавливает здоровье цели и позволяет один раз стремительно перенестись со Стендом к усиленному союзнику.")
                    .Stat("Лечение", DescriptionBlocks.Guard($"{DescriptionBlocks.Num(RohanTalents.ZealHealIntMultiplier, "0.#")} × ИНТ"))
                    .Stat("Повторное F · рывок", $"дальность {DescriptionBlocks.Val(DescriptionBlocks.Num(RohanTalents.ZealDashRange, "0"))} · защита {DescriptionBlocks.Guard($"LVL {RohanTalents.ZealDashDefenseLevel}")} · проходит сквозь стены")
                    .Note("Повторное применение доступно один раз, пока эффект «Вдохновения» действует на союзнике. Если применить F на себя, цель получает лечение и усиление, но повторный рывок не открывается.")
                    .ToString(),

                RohanTalents.ImmortalArt => DescriptionBlocks.Create()
                    .AbilityIcon("T", "Hud/rohan_t", "Behold my beautiful art!")
                    .Summary("Значительно усиливает «Behold my beautiful art!» (T): расширяет сектор, накладывает сильное замедление на передвижение и рывки всех врагов в нём, вырывает страницу при обращении в книгу и отталкивает противников вблизи Рохана.")
                    .Stat("Дальность сектора T", DescriptionBlocks.Val($"+{DescriptionBlocks.Num(RohanTalents.ImmortalArtRangeBonus, "0")}"))
                    .Stat("Замедление в секторе", $"{DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(RohanTalents.ImmortalArtSlowPercent, "0")}%")} к скорости передвижения и рывков (действует даже на врагов, повернувшихся спиной)")
                    .Stat("Обращение в книгу", "дополнительно вырывает случайную базовую способность (Q, W, E или R) с учётом талантов на вырванные страницы")
                    .Stat("Отталкивание вокруг Рохана", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(RohanTalents.ImmortalArtPushRadius, "0"))} · по {DescriptionBlocks.Val(DescriptionBlocks.Num(RohanTalents.ImmortalArtPushDistance, "0"))} каждые {DescriptionBlocks.Val(DescriptionBlocks.Sec(RohanTalents.ImmortalArtPushInterval, "0.#"))} (как при комбо Икки)")
                    .Note("Замедление действует, пока противник находится в секторе T. Отталкивание не действует на врагов под защитой комбо, с невосприимчивостью к оглушению, в неостановимых рывках или с активным амулетом реакции.")
                    .ToString(),

                RohanTalents.ManuscriptDetonation => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/rohan_q", "Бумажный лист")
                    .AbilityIcon("E", "Hud/rohan_e_stack", "Пачка бумаги")
                    .Summary("Превращает «Пачку бумаги» (E на землю) в управляемую взрывную ловушку. Брошенный лист Q пробивает свою пачку насквозь и подрывает её в золотом взрыве по площади; закидывание врага в пачку также вызывает этот взрыв.")
                    .Stat("Улучшение пачек", $"+{DescriptionBlocks.Val(RohanTalents.ManuscriptBonusMaxStacks.ToString())} к макс. числу пачек · перезарядка {DescriptionBlocks.Val($"−{DescriptionBlocks.Sec(RohanTalents.ManuscriptCooldownReduction, "0")}")} · длительность {DescriptionBlocks.Val($"+{DescriptionBlocks.Sec(RohanTalents.ManuscriptDurationBonus, "0")}")}")
                    .Stat("Взрыв по площади", $"радиус {DescriptionBlocks.Val(DescriptionBlocks.Num(RohanTalents.ManuscriptExplosionRadius, "0"))} · урон {DescriptionBlocks.Damage(0f, $"{DescriptionBlocks.Num(RohanTalents.ManuscriptDamageMultiplier, "0.#")} × ИНТ", isPure: false)} · {DescriptionBlocks.Val($"+{RohanTalents.ManuscriptMarkStacks}")} заряда метки Q · отбрасывание {DescriptionBlocks.Ctrl(DescriptionBlocks.Num(RohanTalents.ManuscriptKnockbackDistance, "0"))}")
                    .Stat("Цепная детонация", $"соседние пачки в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(RohanTalents.ManuscriptExplosionRadius, "0"))} взрываются следом через {DescriptionBlocks.Val(DescriptionBlocks.Sec(RohanTalents.ManuscriptChainDelay, "0.##"))}")
                    .Note("Закинутый в пачку враг по-прежнему получает усиленный удар пачки и вырывание страницы, а также 2 заряда метки Q; остальные враги в радиусе взрыва получают урон по площади, 2 заряда метки Q и отбрасывание. Взрыв усиливается талантом «Острое перо» и пробуждением G.")
                    .ToString(),

                RohanTalents.WriteStory => DescriptionBlocks.Create()
                    .AbilityIcon("✎", "Hud/rohan_manga_color", "Написать историю")
                    .Summary("Открывает режим рисования отдельной клавишей (настраивается в «Настройки → Герои»). В этом режиме Рохан тратит медленно восстанавливающиеся чернила, рисуя чернильные стены и проходы-ластики прямо на поле боя.")
                    .Stat("ЛКМ · Чернильные стены", $"непроходимы для врагов (союзники проходят свободно) · длительность {DescriptionBlocks.Val(DescriptionBlocks.Sec(RohanTalents.StoryWallDuration, "0"))} · прочность {DescriptionBlocks.Guard($"щит LVL {RohanTalents.StoryWallShieldLevel}")} (блокируют вражеские снаряды и рывки LVL 1; пробиваются и разрушаются атаками LVL 2+)")
                    .Stat("ПКМ · Ластик", $"широкая полоса (ширина {DescriptionBlocks.Val(DescriptionBlocks.Num(RohanTalents.StoryEraserHalfWidth * 2f, "0"))}) на {DescriptionBlocks.Val(DescriptionBlocks.Sec(RohanTalents.StoryEraserDuration, "0"))} · стирает свои стены и позволяет Рохану свободно проходить сквозь стены, здания и возвышенности (внутри здания или стены — не дольше {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(RohanTalents.StoryMaxInsideObstacleDuration, "0"))}, после чего Рохана выталкивает наружу)")
                    .Stat("Чернила", $"запас {DescriptionBlocks.Val(DescriptionBlocks.Num(RohanTalents.StoryMaxInk, "0"))} · восстановление {DescriptionBlocks.Val($"{DescriptionBlocks.Num(RohanTalents.StoryInkRegenPerSec, "0.##")}/с")} (приостанавливается, пока Рохан стоит на линии ластика) · радиус холста {DescriptionBlocks.Val(DescriptionBlocks.Num(RohanTalents.StoryCanvasRadius, "0"))}")
                    .Note("Для чернил появляется отдельная полоска в интерфейсе и под полосой здоровья. Повторное нажатие клавиши режима, ESC или применение способности мгновенно закрывает режим рисования.")
                    .ToString(),

                RohanTalents.BeneficialArt => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/rohan_d", "Heaven's Door")
                    .AbilityIcon("W", "Hud/rohan_w", "За шкирку")
                    .AbilityIcon("R", "Hud/rohan_r", "Предохранитель")
                    .Summary("Перестраивает Heaven's Door в командную поддержку: превращает тетрадь D в Книгу благословений для союзников, усиливает бросок W и «Предохранитель» (R), а также делится разведкой Рохана со всей командой.")
                    .TalentPoints("red", "Эффекты таланта", null,
                        $"Книга благословений (D): накладывает на союзных героев и на самого Рохана правила из {DescriptionBlocks.Val($"{RohanBookData.AllyConditionCount}")} условий и {DescriptionBlocks.Val($"{RohanBookData.AllyEffectCount}")} благословений длительностью {DescriptionBlocks.Val(DescriptionBlocks.Sec(RohanTalents.BeneficialArtDuration, "0"))} (также применяется через верхнюю панель в радиусе в любое время; на Рохане «Плечом к плечу» требует сближения с союзным героем). После пробуждения G дальность D вырастает до {DescriptionBlocks.Val(DescriptionBlocks.Num(RohanCombo.BeneficialBookCastRange, "0"))} и открывается до {DescriptionBlocks.Val("2")} правил на одной цели; пробуждение также сбрасывает перезарядку F и делает «Вдохновение» круговым в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(RohanCombo.BeneficialInspirationRadius, "0"))}.",
                        $"Предохранитель (R): снижает весь исходящий урон цели под Предохранителем на {DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(RohanTalents.BeneficialArtSafetyLockDamageReductionPercent, "0")}%")}.",
                        $"За шкирку (W): бросок союзного героя накладывает на него барьер прочностью {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(RohanTalents.BeneficialArtWAllyBarrierIntMult, "0.#")} × ИНТ")} на {DescriptionBlocks.Val(DescriptionBlocks.Sec(RohanTalents.BeneficialArtWAllyBarrierDuration, "0"))} и сокращает перезарядку W на {DescriptionBlocks.Val(DescriptionBlocks.Sec(RohanTalents.BeneficialArtWAllyCooldownRefund, "0"))}.",
                        "Командная разведка: вся команда видит перезарядки способностей и предметы врагов, как сам Рохан (а с талантом «Редакторский взгляд» — и золото противников даже в тумане войны).")
                    .Note("Для изучения таланта в команде должен быть хотя бы один союзный герой.")
                    .ToString(),

                RohanTalents.HarmfulArt => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/rohan_d", "Heaven's Door")
                    .AbilityIcon("E", "Hud/rohan_e", "Вырвать страницу")
                    .Summary("Продлевает эффекты Heaven's Door (D), усиливает урон вырывания страниц и превращает вырванные страницы в накапливающийся неразвеиваемый эффект на вражеском герое до конца раунда.")
                    .Stat("Длительность эффектов D", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(RohanBookData.FixedDuration, "0"))} → {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(RohanBookData.FixedDuration + RohanTalents.HarmfulArtBookDurationBonus, "0"))}")
                    .Stat("Урон вырывания страницы", $"{DescriptionBlocks.Val("10%")} → {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(RohanTalents.HarmfulArtPageMaxHealthPercent, "0")}% макс. здоровья цели")}")
                    .TalentPoints("red", "Пороги вырванных за раунд страниц (складываются)", null,
                        $"3 страницы: дальность обзора снижается на {DescriptionBlocks.Ctrl(DescriptionBlocks.Num(RohanTalents.HarmfulArtVisionReduction, "0"))}.",
                        $"4 страницы: перезарядка способностей на {DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(RohanTalents.HarmfulArtCooldownIncreasePercent, "0")}%")} дольше, весь исходящий урон снижен на {DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(RohanTalents.HarmfulArtDamageReductionPercent, "0")}%")}.",
                        $"5 страниц: восстановление здоровья отключено, сопротивление магии снижено на {DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(RohanTalents.HarmfulArtMagicResistReduction * 100f, "0")}%")}.",
                        $"6 страниц: время применения способностей замедлено на {DescriptionBlocks.Ctrl($"{DescriptionBlocks.Num(RohanTalents.HarmfulArtCastSlowPercent, "0")}%")}, все боевые и защитные уровни снижены на {DescriptionBlocks.Ctrl(RohanTalents.HarmfulArtLevelReduction.ToString())}.",
                        $"7 страниц: скорость передвижения фиксируется на {DescriptionBlocks.Ctrl(DescriptionBlocks.Num(RohanTalents.HarmfulArtLockedMoveSpeed, "0"))} без возможности повысить.",
                        $"8 страниц: враг {DescriptionBlocks.Accent("гарантированно погибает")} (игнорирует неуязвимость, защиту от смертельного урона и возрождение).")
                    .Note("Заряд добавляется при каждом вырывании страницы (E, усиленная Q, пачка бумаги при отбрасывании, срабатывание правила D и обращение в книгу от T с «Бессмертным искусством»). Счётчик отображается над целью и виден ей и Рохану. Эффект нельзя развеять, он сохраняется после возрождения и сбрасывается в конце раунда.")
                    .ToString(),

                _ => null,
            };
            return description != null;
        }
    }
}
