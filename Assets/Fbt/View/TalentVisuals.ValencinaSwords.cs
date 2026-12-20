using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Valencina's talent emblem: the Game Target sign of Limbus, her rapier (Contrappunto) over her saber (Candela), points down
    /// in a red glow; the shapes are traced from the model. Each hilt is a red, the blade behind the point carries four whites, the point itself is the two yellows that suit that red.
    /// </summary>
    public static partial class TalentVisual
    {
        const float VsAspect = 1.2f;
        const float VsTilt = 0.700f;                                // 40 degrees below the horizon
        const float VsScale = 0.88f;
        const float VsRapierLength = 1.56f, VsSaberLength = 1.44f;
        const float VsSaberSag = 0.036f;                            // how far the saber bows away from its chord
        const float VsChevron = 0.020f, VsSlant = 0.017f;           // blade markings: rapier chevrons, saber oblique cuts
        const int VsRapierRed = ValencinaTalents.Contrappunto, VsSaberRed = ValencinaTalents.Candela;

        // Blade cells from the hilt to the point, in units along the sword; the hole in the middle is the crossing.
        static readonly int[] VsRapierNodes = { 0, 1, 2, 3, 8, 9 };
        static readonly int[] VsSaberNodes = { 4, 5, 6, 7, 10, 11 };
        static readonly (float a, float b)[] VsRapierCells =
        {
            (0.425f, 0.570f), (0.570f, 0.715f), (0.835f, 0.980f), (0.980f, 1.125f), (1.125f, 1.320f), (1.320f, 1.560f),
        };
        static readonly (float a, float b)[] VsSaberCells =
        {
            (0.385f, 0.522f), (0.522f, 0.660f), (0.780f, 0.915f), (0.915f, 1.050f), (1.050f, 1.235f), (1.235f, 1.440f),
        };

        // --- sword-local (along, across) to emblem space; across > 0 is the trigger side of the rapier, the edge of the saber ---

        static Vector2 VsRapier(float u, float t)
        {
            float c = Mathf.Cos(VsTilt), s = Mathf.Sin(VsTilt), k = u - VsRapierLength * 0.5f;
            return new Vector2(0.5f + (c * k + s * t) * VsScale / VsAspect, 0.5f + (s * k - c * t) * VsScale);
        }

        static Vector2 VsSaber(float u, float t)
        {
            float c = Mathf.Cos(VsTilt), s = Mathf.Sin(VsTilt), k = u - VsSaberLength * 0.5f;
            float n = u / VsSaberLength;
            float slope = VsSaberSag * 4f * (1f - 2f * n) / VsSaberLength;   // the cross-section turns with the curve
            float len = Mathf.Sqrt(1f + slope * slope);
            k -= t * slope / len;
            float y = VsSaberSag * (4f * n * (1f - n) - 0.6f) + t / len;
            return new Vector2(0.5f + (s * y - c * k) * VsScale / VsAspect, 0.5f + (s * k + c * y) * VsScale);
        }

        static float VsRapierHalf(float u) => Mathf.Lerp(0.0350f, 0.0265f, Mathf.InverseLerp(0.42f, 1.46f, u));
        static float VsSaberHalf(float u) => Mathf.Lerp(0.0380f, 0.0360f, Mathf.InverseLerp(0.37f, 1.30f, u));

        static Vector2[] VsPoly(bool saber, params float[] ut)
        {
            var pts = new Vector2[ut.Length / 2];
            for (int i = 0; i < pts.Length; i++)
                pts[i] = saber ? VsSaber(ut[i * 2], ut[i * 2 + 1]) : VsRapier(ut[i * 2], ut[i * 2 + 1]);
            return pts;
        }

        static Vector2[] VsLine(bool saber, float u0, float u1, Func<float, float> across)
        {
            var pts = new Vector2[saber ? 17 : 5];
            for (int i = 0; i < pts.Length; i++)
            {
                float u = Mathf.Lerp(u0, u1, i / (pts.Length - 1f));
                pts[i] = saber ? VsSaber(u, across(u)) : VsRapier(u, across(u));
            }
            return pts;
        }

        static Vector2[] VsRapierCell(float a, float b, bool point, bool upperFacet)
        {
            const float gap = 0.0035f;
            a += gap;
            b -= gap;
            float ha = VsRapierHalf(a), hb = VsRapierHalf(b);
            if (point)
            {
                const float shoulder = 1.470f;
                float hs = VsRapierHalf(shoulder);
                return upperFacet
                    ? VsPoly(false, a, -ha, shoulder, -hs, VsRapierLength, 0f, a + VsChevron, 0f)
                    : VsPoly(false, a, -ha, shoulder, -hs, VsRapierLength, 0f, shoulder, hs, a, ha, a + VsChevron, 0f);
            }
            return upperFacet
                ? VsPoly(false, a, -ha, b, -hb, b + VsChevron, 0f, a + VsChevron, 0f)
                : VsPoly(false, a, -ha, b, -hb, b + VsChevron, 0f, b, hb, a, ha, a + VsChevron, 0f);
        }

        static float VsPointEnd(float f) => VsSaberLength - 0.105f * Mathf.Pow(Mathf.Max(0f, (f + 1f) * 0.5f), 1.25f);

        // Saber cell between across = lo..hi (in half-widths); hi = 1 is the cutting edge, the point lies on the back of the blade.
        static Vector2[] VsSaberCell(float a, float b, bool point, float lo, float hi, int n = 7)
        {
            const float gap = 0.0035f;
            a += gap;
            b -= gap;
            var pts = new List<Vector2>(n * 2 + 2);
            for (int side = 0; side < 2; side++)
            {
                float f = side == 0 ? lo : hi;
                for (int i = 0; i < n; i++)
                {
                    float k = side == 0 ? i / (n - 1f) : 1f - i / (n - 1f);
                    float ua = a - f * VsSlant;
                    if (point)
                    {
                        // The edge sweeps up to the back: the closer to the edge, the earlier the line ends.
                        float end = VsPointEnd(f);
                        float u = Mathf.Lerp(ua, end, k);
                        pts.Add(VsSaber(u, f * VsSaberHalf(u)));
                    }
                    else
                    {
                        float u = Mathf.Lerp(ua, b - f * VsSlant, k);
                        pts.Add(VsSaber(u, f * VsSaberHalf(u)));
                    }
                }
                if (point && side == 0)
                    for (int i = 1; i < 6; i++)
                    {
                        float g = Mathf.Lerp(lo, hi, i / 6f);
                        float u = VsPointEnd(g);
                        pts.Add(VsSaber(u, g * VsSaberHalf(u)));
                    }
            }
            return pts.ToArray();
        }

        static Vector2[][] VsBuildCells(bool saber, bool accent)
        {
            var cells = saber ? VsSaberCells : VsRapierCells;
            var result = new Vector2[cells.Length][];
            for (int i = 0; i < cells.Length; i++)
            {
                bool point = i == cells.Length - 1;
                result[i] = saber
                    ? VsSaberCell(cells[i].a, cells[i].b, point, accent ? 0.30f : -1f, 1f)
                    : VsRapierCell(cells[i].a, cells[i].b, point, accent);
            }
            return result;
        }

        static readonly Vector2[][] VsRapierCellPolys = VsBuildCells(saber: false, accent: false);
        static readonly Vector2[][] VsRapierFacets = VsBuildCells(saber: false, accent: true);
        static readonly Vector2[][] VsSaberCellPolys = VsBuildCells(saber: true, accent: false);
        static readonly Vector2[][] VsSaberEdges = VsBuildCells(saber: true, accent: true);

        // Whole blades: the dark bed under the cells, the aura and the crossing.
        static readonly Vector2[] VsRapierBlade = VsPoly(false,
            0.405f, -0.0370f, 1.472f, -0.0283f, 1.566f, 0f, 1.472f, 0.0283f, 0.405f, 0.0370f);
        static readonly Vector2[] VsSaberBlade = VsSaberCell(0.365f, VsSaberLength, true, -1.07f, 1.07f, 32);

        // Few corners: every joint of a wide translucent stroke leaves a hairline seam in the glow, so the only bend is under the crossing.
        static readonly Vector2[] VsSaberGlow = VsPoly(true,
            0.365f, -0.038f, 0.720f, -0.037f, 1.440f, -0.036f, 1.335f, 0.036f, 0.720f, 0.037f, 0.365f, 0.038f);

        // Rapier hilt: capped pommel, grip, trigger bow, framed revolver drum, gold bell and the cross-guard with its two loops.
        static readonly Vector2[] VsRapierPommel = VsPoly(false, 0f, -0.030f, 0.020f, -0.030f, 0.020f, 0.030f, 0f, 0.030f);
        static readonly Vector2[] VsRapierCap = VsPoly(false, 0.020f, -0.025f, 0.066f, -0.027f, 0.086f, 0f, 0.066f, 0.027f, 0.020f, 0.025f);
        static readonly Vector2[] VsRapierGrip = VsPoly(false, 0.060f, -0.022f, 0.236f, -0.025f, 0.236f, 0.025f, 0.060f, 0.022f);
        static readonly Vector2[] VsRapierBow = VsPoly(false,
            0.084f, 0.034f, 0.100f, 0.034f, 0.100f, 0.058f, 0.112f, 0.069f, 0.235f, 0.066f, 0.252f, 0.060f, 0.306f, 0.060f,
            0.306f, 0.086f, 0.106f, 0.088f, 0.084f, 0.070f);
        static readonly Vector2[] VsRapierFrame = VsPoly(false,
            0.232f, -0.060f, 0.318f, -0.060f, 0.346f, -0.044f, 0.346f, 0.044f, 0.318f, 0.060f, 0.232f, 0.060f);
        static readonly Vector2[] VsRapierFrameHole = VsPoly(false,
            0.242f, -0.051f, 0.315f, -0.051f, 0.338f, -0.038f, 0.338f, 0.038f, 0.315f, 0.051f, 0.242f, 0.051f);
        static readonly Vector2[] VsRapierDrum = VsPoly(false, 0.248f, -0.042f, 0.330f, -0.042f, 0.330f, 0.042f, 0.248f, 0.042f);
        static readonly Vector2[] VsRapierBell = VsPoly(false,
            0.338f, -0.056f, 0.350f, -0.056f, 0.360f, -0.043f, 0.382f, -0.041f, 0.424f, -0.020f, 0.446f, 0f,
            0.424f, 0.020f, 0.382f, 0.041f, 0.360f, 0.043f, 0.350f, 0.056f, 0.338f, 0.056f);
        static readonly Vector2[] VsRapierGuard = VsPoly(false,
            0.368f, -0.140f, 0.390f, -0.112f, 0.376f, -0.082f, 0.378f, 0f, 0.376f, 0.082f, 0.390f, 0.112f, 0.368f, 0.140f,
            0.346f, 0.112f, 0.360f, 0.082f, 0.358f, 0f, 0.360f, -0.082f, 0.346f, -0.112f);
        static readonly Vector2[][] VsRapierLoops =
        {
            VsPoly(false, 0.368f, -0.126f, 0.379f, -0.111f, 0.368f, -0.094f, 0.357f, -0.111f),
            VsPoly(false, 0.368f, 0.126f, 0.379f, 0.111f, 0.368f, 0.094f, 0.357f, 0.111f),
        };
        static readonly Vector2[] VsRapierHiltZone = VsPoly(false,
            -0.010f, -0.034f, 0.226f, -0.034f, 0.226f, -0.068f, 0.336f, -0.068f, 0.346f, -0.112f, 0.368f, -0.146f, 0.394f, -0.112f,
            0.388f, -0.046f, 0.424f, -0.026f, 0.424f, 0.026f, 0.388f, 0.046f, 0.394f, 0.112f, 0.368f, 0.146f, 0.346f, 0.112f,
            0.336f, 0.092f, 0.100f, 0.094f, 0.074f, 0.074f, 0.074f, 0.034f, -0.010f, 0.034f);

        // Saber hilt: cap, braided grip with the cord crossed over it, the plain bar of the guard and the collar.
        static readonly Vector2[] VsSaberCap = VsPoly(true, 0f, -0.037f, 0.026f, -0.037f, 0.026f, 0.037f, 0f, 0.037f);
        static readonly Vector2[] VsSaberGrip = VsPoly(true,
            0.022f, -0.031f, 0.120f, -0.031f, 0.220f, -0.032f, 0.328f, -0.034f, 0.328f, 0.034f, 0.220f, 0.032f, 0.120f, 0.031f, 0.022f, 0.031f);
        static readonly Vector2[] VsSaberGuard = VsPoly(true,
            0.325f, -0.100f, 0.331f, -0.108f, 0.342f, -0.108f, 0.348f, -0.100f, 0.348f, 0.100f, 0.342f, 0.108f, 0.331f, 0.108f, 0.325f, 0.100f);
        static readonly Vector2[] VsSaberCollar = VsPoly(true, 0.345f, -0.041f, 0.380f, -0.041f, 0.380f, 0.041f, 0.345f, 0.041f);
        static readonly Vector2[] VsSaberHiltZone = VsPoly(true,
            -0.008f, -0.043f, 0.160f, -0.039f, 0.318f, -0.041f, 0.318f, -0.114f, 0.355f, -0.114f, 0.355f, -0.045f, 0.382f, -0.045f,
            0.382f, 0.045f, 0.355f, 0.045f, 0.355f, 0.114f, 0.318f, 0.114f, 0.318f, 0.041f, 0.160f, 0.039f, -0.008f, 0.043f);

        // Conduits: along the middle of the blade between neighbours, and along its edge from a red to its own yellows.
        static readonly EmblemConduit[] VsRapierConduits = VsBuildConduits(false, VsRapierRed, VsRapierNodes, VsRapierCells, 0.155f);
        static readonly EmblemConduit[] VsSaberConduits = VsBuildConduits(true, VsSaberRed, VsSaberNodes, VsSaberCells, 0.120f);

        static float VsAnchor((float a, float b) cell, bool saber, bool point) =>
            (cell.a + cell.b) * 0.5f + (saber ? 0f : VsChevron * 0.5f) - (point ? 0.030f : 0f);

        static EmblemConduit[] VsBuildConduits(bool saber, int red, int[] nodes, (float a, float b)[] cells, float gripU)
        {
            var list = new List<EmblemConduit>();
            float prevU = gripU;
            int prev = red;
            for (int i = 0; i < nodes.Length; i++)
            {
                float u = VsAnchor(cells[i], saber, i == nodes.Length - 1);
                list.Add(new EmblemConduit(prev, nodes[i], VsLine(saber, prevU, u, _ => 0f)));
                prev = nodes[i];
                prevU = u;
            }
            for (int i = 4; i < 6; i++)
            {
                float end = i == 4 ? cells[i].b : cells[i].b - 0.092f;
                Func<float, float> edge = u => saber ? VsSaberHalf(u) + 0.004f : -VsRapierHalf(u) - 0.004f;
                list.Add(new EmblemConduit(red, nodes[i], VsLine(saber, saber ? 0.380f : 0.430f, end, edge)));
            }
            return list.ToArray();
        }

        // Colours of the Game Target icon: cream and olive-gold blades, dark red grips, pure red in the gaps and in the halo.
        static readonly Color VsHalo = HudTheme.Hex(0xD80000);
        static readonly Color VsBed = HudTheme.Hex(0xB00808);
        static readonly Color VsHole = HudTheme.Hex(0x8A0509);
        static readonly Color VsMaroon = HudTheme.Hex(0x571A12);
        static readonly Color VsBrass = HudTheme.Hex(0xCDA56C);
        static readonly Color VsBrassDark = HudTheme.Hex(0x786030);
        static readonly Color VsBrassLit = HudTheme.Hex(0xFFE6B4);
        static readonly Color VsCord = HudTheme.Hex(0xF0D8C0);
        static readonly Color VsBurgundy = HudTheme.Hex(0x7A1C22);
        static readonly Color VsBurgundyDark = HudTheme.Hex(0x480D12);
        static readonly Color VsCrimsonLit = HudTheme.Hex(0xE02433);
        static readonly Color VsReject = new Color(0.90f, 0.24f, 0.26f, 1f);
        static readonly Color VsAuraCrimson = HudTheme.Hex(0xFF4A48);
        static readonly Color VsAuraGold = HudTheme.Hex(0xFFC84E);
        static readonly Color VsAuraWhite = HudTheme.Hex(0xFFF1DA);
        readonly struct VsPaint
        {
            public readonly Color Fill, Accent, Rim;
            public VsPaint(int fill, int accent, int rim, float rimAlpha)
            {
                Fill = HudTheme.Hex(fill);
                Accent = HudTheme.Hex(accent);
                Rim = HudTheme.Hex(rim);
                Rim.a = rimAlpha;
            }
        }

        static readonly VsPaint VsWhiteIdle = new VsPaint(0x7D6C40, 0xBFA283, 0xF0D8C0, 0.45f);
        static readonly VsPaint VsWhiteHover = new VsPaint(0xB9A674, 0xF0DCC0, 0xFFF6E2, 0.98f);
        static readonly VsPaint VsWhiteLit = new VsPaint(0xE4D3AC, 0xFFF9EC, 0xFFFFFF, 0.95f);
        static readonly VsPaint VsYellowIdle = new VsPaint(0x94661A, 0xD29A36, 0xF3CF80, 0.60f);
        static readonly VsPaint VsYellowHover = new VsPaint(0xD39A2C, 0xFAD06A, 0xFFF4CF, 0.98f);
        static readonly VsPaint VsYellowLit = new VsPaint(0xF2AC22, 0xFFE27C, 0xFFF6CE, 0.98f);
        static readonly VsPaint VsCellExcluded = new VsPaint(0x33261F, 0x46362C, 0x7A5A4A, 0.55f);
        static readonly VsPaint VsCellExcludedHover = new VsPaint(0x4C3A2F, 0x645045, 0xB08C78, 0.85f);
        static readonly VsPaint VsCellRejected = new VsPaint(0xC23338, 0xF0605E, 0xFFB4AE, 0.98f);
        static EmblemSpace ValencinaSpace(float stageW, float stageH)
        {
            float unit = Mathf.Min(stageH * 0.94f, stageW * 0.94f / VsAspect);
            return new EmblemSpace(stageW, stageH, unit * VsAspect, unit, 0.5f, 414f);
        }

        static int HitTestValencinaSwords(Rect rect, Vector2 localPos)
        {
            if (rect.width <= 4f || rect.height <= 4f) return -1;
            var p = ValencinaSpace(rect.width, rect.height).Unmap(localPos);
            // The cells first, exactly; then with a margin, because the blades are thin. The rapier lies on top.
            for (int pass = 0; pass < 2; pass++)
            {
                float margin = pass == 0 ? 0f : 0.016f;
                for (int i = 0; i < VsRapierNodes.Length; i++)
                    if (PointInPolygonOrNear(p, VsRapierCellPolys[i], false, margin, VsAspect)) return VsRapierNodes[i];
                for (int i = 0; i < VsSaberNodes.Length; i++)
                    if (PointInPolygonOrNear(p, VsSaberCellPolys[i], false, margin, VsAspect)) return VsSaberNodes[i];
                if (PointInPolygon(p, VsRapierHiltZone, false)) return VsRapierRed;
                if (PointInPolygon(p, VsSaberHiltZone, false)) return VsSaberRed;
            }
            return -1;
        }

        static void DrawValencinaSwordsStage(
            Painter2D p, Rect rect, IReadOnlyList<TalentNodeDef> tree,
            ushort mask, ushort availMask, int hoveredNodeIndex, int rejectedNodeIndex)
        {
            var space = ValencinaSpace(rect.width, rect.height);
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;
            var states = new EmblemPartState[TalentCatalog.TotalCount];
            for (int i = 0; i < states.Length; i++)
                states[i] = new EmblemPartState(Loadouts.Valencina, mask, availMask, i, hoveredNodeIndex, rejectedNodeIndex);

            DrawVsHalo(p, space, true, states);
            DrawVsHalo(p, space, false, states);

            DrawVsBlade(p, space, true, states);
            DrawVsSaberHilt(p, space, states[VsSaberRed]);
            if (tree != null && tree.Count > 0)
                DrawEmblemConduits(p, space, Loadouts.Valencina, VsSaberConduits, tree, mask, hoveredNodeIndex);

            // A red band lifts the rapier off the saber where they cross, as on the icon.
            StrokeEmblemPath(p, space, VsRapierCross, false, VsBed, 38f * space.ScaleNorm);
            DrawVsBlade(p, space, false, states);
            DrawVsRapierHilt(p, space, states[VsRapierRed]);
            if (tree != null && tree.Count > 0)
            {
                DrawEmblemConduits(p, space, Loadouts.Valencina, VsRapierConduits, tree, mask, hoveredNodeIndex);
                DrawEmblemGemMarkers(p, space, Loadouts.Valencina, tree, mask, availMask, hoveredNodeIndex, rejectedNodeIndex, backingExtra: 2.0f, backingAlpha: 0.86f);
            }
        }

        static readonly Vector2[] VsRapierCross = VsLine(false, 0.735f, 0.815f, _ => 0f);

        static void DrawVsHalo(Painter2D p, in EmblemSpace space, bool saber, EmblemPartState[] states)
        {
            var blade = saber ? VsSaberGlow : VsRapierBlade;
            var hilt = saber ? VsSaberHiltZone : VsRapierHiltZone;
            var red = states[saber ? VsSaberRed : VsRapierRed];
            // Both swords burn like the sign itself; a red once taken keeps the fire on its own sword only.
            float power = red.Unlocked || red.Hovered && !red.Excluded ? 1.30f : red.Excluded ? 0.30f : 0.85f;
            for (int i = 0; i < 8; i++)
            {
                var tint = new Color(VsHalo.r, VsHalo.g, VsHalo.b, Mathf.Min(1f, (0.045f + 0.040f * i) * power));
                float width = (48f - 5.6f * i) * space.ScaleNorm;
                StrokeEmblemPolygon(p, space, blade, false, tint, width);
                StrokeEmblemPolygon(p, space, hilt, false, tint, width);
            }

            var nodes = saber ? VsSaberNodes : VsRapierNodes;
            var cells = saber ? VsSaberCellPolys : VsRapierCellPolys;
            for (int i = 0; i < nodes.Length; i++)
            {
                var s = states[nodes[i]];
                if (!s.Rejected && !s.Unlocked && !s.Hovered || s.Excluded && !s.Rejected) continue;
                DrawEmblemPolygonGlow(p, space, cells[i], false, s.Hovered ? 2.4f : 1.9f,
                    s.Rejected ? VsAuraCrimson : i >= 4 ? VsAuraGold : VsAuraWhite);
            }
        }
        static void DrawVsBlade(Painter2D p, in EmblemSpace space, bool saber, EmblemPartState[] states)
        {
            float k = space.ScaleNorm;
            var blade = saber ? VsSaberBlade : VsRapierBlade;
            FillEmblemPolygon(p, space, blade, false, VsBed);
            StrokeEmblemPolygon(p, space, blade, false, VsHalo, 1.6f * k);
            FillEmblemPolygon(p, space, saber ? VsSaberPlain : VsRapierPlain, false, Color.Lerp(VsWhiteIdle.Fill, VsMaroon, saber ? 0.70f : 0.45f));
            FillEmblemPolygon(p, space, saber ? VsSaberPlainEdge : VsRapierPlainFacet, false, Color.Lerp(VsWhiteIdle.Accent, VsMaroon, 0.40f));

            var nodes = saber ? VsSaberNodes : VsRapierNodes;
            var cells = saber ? VsSaberCellPolys : VsRapierCellPolys;
            var accents = saber ? VsSaberEdges : VsRapierFacets;
            // The hovered cell goes last, so its rim is not cut by a neighbour.
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < nodes.Length; i++)
                {
                    var s = states[nodes[i]];
                    bool focus = s.Hovered || s.Rejected;
                    if (focus != (pass == 1)) continue;
                    var paint = VsCellPaint(i >= 4, s);
                    // The back of the saber is the dark, hatched part of the icon; only its edge is cream.
                    var fill = saber && !s.Rejected && !s.Excluded ? Color.Lerp(paint.Fill, VsMaroon, s.Unlocked ? 0.18f : 0.42f) : paint.Fill;
                    FillEmblemPolygon(p, space, cells[i], false, fill);
                    FillEmblemPolygon(p, space, accents[i], false, paint.Accent);
                    var cell = (saber ? VsSaberCells : VsRapierCells)[i];
                    var groove = s.Excluded ? VsMaroon : Color.Lerp(fill, VsBed, 0.70f);
                    for (int g = 0; g < 2; g++)
                        DrawVsGroove(p, space, saber, Mathf.Lerp(cell.a, i == 5 ? cell.b - 0.080f : cell.b, g == 0 ? 0.22f : 0.78f), groove);
                    StrokeEmblemPolygon(p, space, cells[i], false, paint.Rim, (focus ? 2.1f : s.Unlocked ? 1.6f : 1.0f) * k);
                }
        }

        static void DrawVsGroove(Painter2D p, in EmblemSpace space, bool saber, float u, Color color)
        {
            if (saber)
            {
                float h = VsSaberHalf(u);
                VsStroke(p, space, true, u + VsSlant, -h, u - VsSlant, h, color, 1.3f);
                return;
            }
            float r = VsRapierHalf(u);
            VsStroke(p, space, false, u, -r, u + VsChevron, 0f, color, 1.3f);
            VsStroke(p, space, false, u + VsChevron, 0f, u, r, color, 1.3f);
        }

        static VsPaint VsCellPaint(bool yellow, EmblemPartState s) =>
            s.Rejected ? VsCellRejected
            : s.Excluded ? (s.Hovered ? VsCellExcludedHover : VsCellExcluded)
            : s.Unlocked ? (yellow ? VsYellowLit : VsWhiteLit)
            : s.Hovered ? (yellow ? VsYellowHover : VsWhiteHover)
            : yellow ? VsYellowIdle : VsWhiteIdle;

        static readonly Vector2[] VsRapierPlain = VsRapierCell(VsRapierCells[1].b, VsRapierCells[2].a, false, false);
        static readonly Vector2[] VsRapierPlainFacet = VsRapierCell(VsRapierCells[1].b, VsRapierCells[2].a, false, true);
        static readonly Vector2[] VsSaberPlain = VsSaberCell(VsSaberCells[1].b, VsSaberCells[2].a, false, -1f, 1f);
        static readonly Vector2[] VsSaberPlainEdge = VsSaberCell(VsSaberCells[1].b, VsSaberCells[2].a, false, 0.30f, 1f);

        static void VsHiltColors(EmblemPartState s, out Color metal, out Color dark, out Color leather, out Color rim)
        {
            metal = s.Rejected ? VsReject : s.Excluded ? HudTheme.Hex(0x54443A) : s.Unlocked || s.Hovered ? VsBrassLit : VsBrass;
            dark = s.Excluded ? HudTheme.Hex(0x2A1F1B) : s.Unlocked ? HudTheme.Hex(0xA8622A) : VsBrassDark;
            leather = s.Rejected ? VsReject : s.Excluded ? HudTheme.Hex(0x33191B)
                : s.Unlocked ? VsCrimsonLit : s.Hovered ? HudTheme.Hex(0xAC2630) : VsBurgundy;
            rim = s.Rejected ? new Color(1f, 0.70f, 0.68f, 0.98f)
                : s.Excluded ? new Color(0.48f, 0.35f, 0.31f, 0.60f)
                : s.Unlocked || s.Hovered ? new Color(1f, 0.93f, 0.80f, 0.98f)
                : new Color(0.94f, 0.85f, 0.66f, 0.60f);
        }
        static void VsPart(Painter2D p, in EmblemSpace space, Vector2[] poly, Color fill, Color rim, float width)
        {
            FillEmblemPolygon(p, space, poly, false, fill);
            StrokeEmblemPolygon(p, space, poly, false, rim, width * space.ScaleNorm);
        }

        static void VsStroke(Painter2D p, in EmblemSpace space, bool saber, float u0, float t0, float u1, float t1, Color color, float width)
        {
            p.strokeColor = color;
            p.lineWidth = width * space.ScaleNorm;
            p.BeginPath();
            p.MoveTo(space.Map(saber ? VsSaber(u0, t0) : VsRapier(u0, t0)));
            p.LineTo(space.Map(saber ? VsSaber(u1, t1) : VsRapier(u1, t1)));
            p.Stroke();
        }

        static void DrawVsRapierHilt(Painter2D p, in EmblemSpace space, EmblemPartState s)
        {
            VsHiltColors(s, out var metal, out var dark, out var leather, out var rim);
            float w = s.Hovered || s.Rejected ? 1.8f : s.Unlocked ? 1.5f : 1.0f;
            VsPart(p, space, VsRapierBow, leather, rim, w * 0.8f);
            VsPart(p, space, VsRapierGrip, leather, rim, w);
            for (int i = 0; i < 6; i++)
                VsStroke(p, space, false, 0.098f + i * 0.024f, -0.022f, 0.106f + i * 0.024f, 0.022f, VsBurgundyDark, 1.5f);
            VsPart(p, space, VsRapierCap, metal, rim, w);
            for (int i = 0; i < 3; i++)
            {
                float u = 0.034f + i * 0.013f;
                VsStroke(p, space, false, u, -0.025f, u + 0.018f, 0f, dark, 1.4f);
                VsStroke(p, space, false, u + 0.018f, 0f, u, 0.025f, dark, 1.4f);
            }
            VsPart(p, space, VsRapierPommel, metal, rim, w);

            VsPart(p, space, VsRapierFrame, leather, rim, w);
            FillEmblemPolygon(p, space, VsRapierFrameHole, false, s.Excluded ? VsBurgundyDark : VsHole);
            VsPart(p, space, VsRapierDrum, metal, rim, w * 0.8f);
            for (int i = 0; i < 4; i++)
            {
                float t = -0.0285f + i * 0.019f;
                VsStroke(p, space, false, 0.256f, t, 0.322f, t, dark, 3.0f);
            }
            VsPart(p, space, VsRapierGuard, metal, rim, w);
            for (int i = 0; i < VsRapierLoops.Length; i++) FillEmblemPolygon(p, space, VsRapierLoops[i], false, s.Excluded ? VsBurgundyDark : VsHole);
            VsPart(p, space, VsRapierBell, metal, rim, w);
            VsStroke(p, space, false, 0.352f, 0f, 0.416f, 0f, dark, 2.2f);
        }

        static void DrawVsSaberHilt(Painter2D p, in EmblemSpace space, EmblemPartState s)
        {
            VsHiltColors(s, out var metal, out var dark, out var leather, out var rim);
            float w = s.Hovered || s.Rejected ? 1.8f : s.Unlocked ? 1.5f : 1.0f;
            VsPart(p, space, VsSaberGrip, leather, rim, w);
            for (int i = 0; i < 9; i++)
            {
                float u = 0.034f + i * 0.020f;
                VsStroke(p, space, true, u, -0.029f, u + 0.012f, 0f, VsBurgundyDark, 1.4f);
                VsStroke(p, space, true, u + 0.012f, 0f, u, 0.029f, VsBurgundyDark, 1.4f);
            }
            for (int i = 0; i < 3; i++)
            {
                float u = 0.222f + i * 0.033f;
                VsStroke(p, space, true, u, 0.034f, u + 0.032f, -0.034f, dark, 2.6f);
                VsStroke(p, space, true, u, -0.034f, u + 0.032f, 0.034f, s.Excluded ? metal : VsCord, 2.6f);
            }
            VsPart(p, space, VsSaberCap, metal, rim, w);
            VsPart(p, space, VsSaberCollar, dark, rim, w * 0.8f);
            VsPart(p, space, VsSaberGuard, metal, rim, w);
        }
    }
}
