using System;
using System.Collections.Generic;
using Fbt.Core;
using Fbt.View;
using UnityEditor;
using UnityEngine;
using Num = System.Numerics;

namespace Fbt.Tools
{
    public sealed partial class CaptureZoneEditorWindow : EditorWindow
    {
        const string DefaultMetadataPath = "Assets/Art/Maps/Fuyuki/FuyukiMetadata.asset";
        const string DefaultNavPath = "Assets/Data/Resources/Maps/fuyuki.nav.bytes";
        const string ArenaMinimapPath = "Assets/Fbt/View/Resources/Hud/minimap_arena.png";

        // Matches HudMinimap.AspectRatio / HudMinimap.ZonePad so minimap_arena.png aligns 1:1.
        const float MinimapAspectRatio = 300f / 164f;
        const float MinimapZonePad = 150f;

        // Matches CaptureZoneTests invariants (slowest hero Ikki = 300 u/s).
        const float SlowestHeroSpeed = 300f;
        const float MinCaptureMarginSeconds = 3.0f;
        const float MaxCenterSymmetryDeltaSeconds = 2.5f;

        static readonly string[] ColumnShortLabels =
        {
            "C0 (-4+)",
            "C1 (-1..-3)",
            "C2 (0:0)",
            "C3 (+1..+3)",
            "C4 (+4+)",
        };

        static readonly string[] ColumnDescriptions =
        {
            "Синие отстают > 3 (ближе к Синим)",
            "Синие отстают на 1..3",
            "Ничья 0:0 (равноудалённый центр)",
            "Красные отстают на 1..3",
            "Красные отстают > 3 (ближе к Красным)",
        };

        static readonly string[] RowShortLabels = { "Bot", "Mid", "Top" };
        static readonly string[] RowDescriptions = { "Низ (Bot)", "Центр (Mid)", "Верх (Top)" };

        static readonly Color[] ColumnColors =
        {
            new Color(0.24f, 0.56f, 1.00f, 1f), // C0 Team 0 deep blue
            new Color(0.40f, 0.80f, 1.00f, 1f), // C1 Team 0 sky cyan
            new Color(1.00f, 0.84f, 0.28f, 1f), // C2 Tied gold
            new Color(1.00f, 0.56f, 0.36f, 1f), // C3 Team 1 coral
            new Color(0.96f, 0.30f, 0.28f, 1f), // C4 Team 1 crimson
        };

        static readonly Color SpawnBlueColor = new Color(0.24f, 0.64f, 1.00f, 1f);
        static readonly Color SpawnRedColor = new Color(1.00f, 0.32f, 0.28f, 1f);
        static readonly Color ErrorColor = new Color(1.00f, 0.20f, 0.22f, 1f);
        static readonly Color OkColor = new Color(0.32f, 0.86f, 0.46f, 1f);
        static readonly Color WarnColor = new Color(1.00f, 0.74f, 0.22f, 1f);

        struct ZoneMetrics
        {
            public bool Computed;
            public bool HasNav;
            public bool WalkableInArena;
            public bool InMainComponent;
            public bool OutsideSpawn0;
            public bool OutsideSpawn1;
            public float DistSpawn0;
            public float DistSpawn1;
            public float WalkTime0;
            public float WalkTime1;
            public float CaptureMargin;
            public float SymmetryDelta;
            public bool MarginOk;
            public bool SymmetryOk;
            public bool ExactVerified;
            public bool AllOk;
            public string IssueText;
        }

        readonly MapNavGrid nav = new MapNavGrid();
        readonly ZoneMetrics[] slotMetrics = new ZoneMetrics[RoundState.ZoneSlotCount];
        ZoneMetrics overrideMetrics;
        readonly List<Vector2> selectedPath0 = new List<Vector2>(32);
        readonly List<Vector2> selectedPath1 = new List<Vector2>(32);

        TextAsset loadedNavAsset;
        int loadedNavBytesLen = -1;
        string navLoadError = "";

        Simulation pathSim;
        Unit pathUnit0;
        Unit pathUnit1;
        Num.Vector2 cachedPathSpawn0;
        Num.Vector2 cachedPathSpawn1;

        Num.Vector2 spawn0Sim;
        Num.Vector2 spawn1Sim;
        Num.Vector2 spawn0Free;
        Num.Vector2 spawn1Free;
        bool hasSpawns;
        ushort mainSpawnComponent;

        float arenaCoveragePercent;
        int validSlotCount;
        bool metricsDirty = true;
        bool navOverlayDirty = true;
        Texture2D navOverlayTex;

        static int SlotColumn(int index) => index / RoundState.ZoneRowCount;
        static int SlotRow(int index) => index % RoundState.ZoneRowCount;

        static string SlotCode(int index) => $"C{SlotColumn(index)}{RowShortLabels[SlotRow(index)][0]}";

        static string SlotTitle(int index) =>
            $"C{SlotColumn(index)} · {RowShortLabels[SlotRow(index)]}";

        static Color SlotColor(int index)
        {
            int col = Mathf.Clamp(SlotColumn(index), 0, ColumnColors.Length - 1);
            return ColumnColors[col];
        }

        void EnsureNavLoaded(bool force = false)
        {
            if (navAsset == null)
            {
                loadedNavAsset = null;
                loadedNavBytesLen = -1;
                navLoadError = "Nav asset не назначен.";
                pathSim = null;
                return;
            }

            byte[] bytes = navAsset.bytes;
            int len = bytes != null ? bytes.Length : 0;
            if (!force && loadedNavAsset == navAsset && loadedNavBytesLen == len && nav.IsLoaded)
                return;

            loadedNavAsset = navAsset;
            loadedNavBytesLen = len;
            pathSim = null;
            if (bytes == null || bytes.Length == 0)
            {
                navLoadError = "Пустой nav-файл.";
                return;
            }

            if (!nav.TryLoadBytes(bytes, out navLoadError))
            {
                navLoadError = string.IsNullOrEmpty(navLoadError) ? "Ошибка чтения nav." : navLoadError;
                return;
            }

            navLoadError = "";
            metricsDirty = true;
            navOverlayDirty = true;
            InvalidateSceneRings();
        }

        void RefreshSpawns()
        {
            hasSpawns = false;
            mainSpawnComponent = 0;
            if (metadata == null) return;

            var sceneMap = FindMatchingMapWorld();
            if (sceneMap != null
                && sceneMap.TryGetTeamSpawnCenter(0, out var s0)
                && sceneMap.TryGetTeamSpawnCenter(1, out var s1))
            {
                spawn0Sim = s0;
                spawn1Sim = s1;
                hasSpawns = true;
            }
            else if (TryAverageSpawns(metadata.LeftSpawns, out s0) && TryAverageSpawns(metadata.RightSpawns, out s1))
            {
                spawn0Sim = s0;
                spawn1Sim = s1;
                hasSpawns = true;
            }

            if (hasSpawns && nav.IsLoaded)
            {
                spawn0Free = nav.NearestFree(spawn0Sim, MapNavGrid.ZoneArena);
                spawn1Free = nav.NearestFree(spawn1Sim, MapNavGrid.ZoneArena);
                mainSpawnComponent = nav.ComponentId(spawn0Free.X, spawn0Free.Y);
            }
            else
            {
                spawn0Free = spawn0Sim;
                spawn1Free = spawn1Sim;
            }
        }

        static bool TryAverageSpawns(Vector3[] list, out Num.Vector2 avg)
        {
            if (list == null || list.Length == 0)
            {
                avg = default;
                return false;
            }
            Num.Vector2 sum = default;
            for (int i = 0; i < list.Length; i++)
                sum += new Num.Vector2(list[i].x, list[i].y);
            avg = sum / list.Length;
            return true;
        }

        void EnsurePathSim()
        {
            if (!nav.IsLoaded || !hasSpawns)
            {
                pathSim = null;
                return;
            }

            if (pathSim != null
                && Num.Vector2.DistanceSquared(cachedPathSpawn0, spawn0Free) < 1e-3f
                && Num.Vector2.DistanceSquared(cachedPathSpawn1, spawn1Free) < 1e-3f)
                return;

            pathSim = new Simulation(isAuthority: true, nav: nav);
            pathUnit0 = pathSim.Spawn(0, spawn0Free, 2000f, SlowestHeroSpeed);
            pathUnit1 = pathSim.Spawn(1, spawn1Free, 2000f, SlowestHeroSpeed);
            cachedPathSpawn0 = spawn0Free;
            cachedPathSpawn1 = spawn1Free;
        }

        void MarkMetricsDirty(bool rebuildOverlay = true)
        {
            metricsDirty = true;
            if (rebuildOverlay) navOverlayDirty = true;
            InvalidateSceneRings();
        }

        void EnsureMetricsUpToDate()
        {
            if (!metricsDirty) return;
            metricsDirty = false;

            EnsureNavLoaded();
            RefreshSpawns();
            EnsurePathSim();

            validSlotCount = 0;
            if (metadata == null) return;

            if (metadata.CaptureZonePositions != null && metadata.CaptureZonePositions.Length == RoundState.ZoneSlotCount)
            {
                for (int i = 0; i < RoundState.ZoneSlotCount; i++)
                {
                    bool keepPaths = !metadata.OverrideCaptureZone && i == selectedSlot;
                    slotMetrics[i] = EvaluateZone(
                        metadata.CaptureZonePositions[i],
                        SlotColumn(i),
                        keepPaths ? selectedPath0 : null,
                        keepPaths ? selectedPath1 : null,
                        exactSim: false);
                    if (slotMetrics[i].AllOk) validSlotCount++;
                }
            }
            else
            {
                Array.Clear(slotMetrics, 0, slotMetrics.Length);
            }

            if (metadata.OverrideCaptureZone)
            {
                overrideMetrics = EvaluateZone(
                    metadata.CaptureZoneCenter,
                    column: -1,
                    selectedPath0,
                    selectedPath1,
                    exactSim: false);
            }
            else
            {
                overrideMetrics = default;
            }

            RecomputeCoverage();
        }

        void RefreshSelectedPathsOnly()
        {
            selectedPath0.Clear();
            selectedPath1.Clear();
            if (metadata == null) return;
            EnsureNavLoaded();
            RefreshSpawns();
            EnsurePathSim();

            if (metadata.OverrideCaptureZone)
            {
                overrideMetrics = EvaluateZone(metadata.CaptureZoneCenter, -1, selectedPath0, selectedPath1, exactSim: false);
            }
            else if (HasValidSlotArray() && selectedSlot >= 0 && selectedSlot < RoundState.ZoneSlotCount)
            {
                slotMetrics[selectedSlot] = EvaluateZone(
                    metadata.CaptureZonePositions[selectedSlot],
                    SlotColumn(selectedSlot),
                    selectedPath0,
                    selectedPath1,
                    exactSim: false);
                RecountValidSlots();
            }
        }

        void RecountValidSlots()
        {
            validSlotCount = 0;
            for (int i = 0; i < RoundState.ZoneSlotCount; i++)
                if (slotMetrics[i].AllOk) validSlotCount++;
        }

        void RunExactSimulationValidation()
        {
            EnsureNavLoaded();
            RefreshSpawns();
            if (metadata == null || !nav.IsLoaded || !hasSpawns) return;

            if (metadata.OverrideCaptureZone)
            {
                overrideMetrics = EvaluateZone(metadata.CaptureZoneCenter, -1, selectedPath0, selectedPath1, exactSim: true);
            }
            else if (HasValidSlotArray())
            {
                for (int i = 0; i < RoundState.ZoneSlotCount; i++)
                {
                    bool keepPaths = i == selectedSlot;
                    slotMetrics[i] = EvaluateZone(
                        metadata.CaptureZonePositions[i],
                        SlotColumn(i),
                        keepPaths ? selectedPath0 : null,
                        keepPaths ? selectedPath1 : null,
                        exactSim: true);
                }
                RecountValidSlots();
            }

            metricsDirty = false;
            RecomputeCoverage();
            Repaint();
            SceneView.RepaintAll();
        }

        ZoneMetrics EvaluateZone(
            Vector2 pos,
            int column,
            List<Vector2> outPath0,
            List<Vector2> outPath1,
            bool exactSim)
        {
            outPath0?.Clear();
            outPath1?.Clear();

            var z = new Num.Vector2(pos.x, pos.y);
            float r = RoundState.DefaultZoneRadius;
            var m = new ZoneMetrics
            {
                Computed = true,
                HasNav = nav.IsLoaded,
                WalkTime0 = float.PositiveInfinity,
                WalkTime1 = float.PositiveInfinity,
                ExactVerified = exactSim,
            };

            if (hasSpawns)
            {
                m.DistSpawn0 = Num.Vector2.Distance(spawn0Free, z);
                m.DistSpawn1 = Num.Vector2.Distance(spawn1Free, z);
                m.OutsideSpawn0 = m.DistSpawn0 > r;
                m.OutsideSpawn1 = m.DistSpawn1 > r;
            }
            else
            {
                m.OutsideSpawn0 = true;
                m.OutsideSpawn1 = true;
            }

            if (!nav.IsLoaded)
            {
                m.WalkableInArena = true;
                m.InMainComponent = true;
                m.MarginOk = true;
                m.SymmetryOk = true;
                m.AllOk = m.OutsideSpawn0 && m.OutsideSpawn1;
                m.IssueText = m.AllOk ? "" : "Спавн внутри зоны (нет nav для путей)";
                return m;
            }

            m.WalkableInArena = nav.IsTraversableInZone(z.X, z.Y, MapNavGrid.ZoneArena);
            m.InMainComponent = mainSpawnComponent == 0 || nav.ComponentId(z.X, z.Y) == mainSpawnComponent;

            if (hasSpawns && m.WalkableInArena && m.InMainComponent)
            {
                if (exactSim)
                {
                    MeasurePathAStar(pathUnit0, spawn0Free, z, r, outPath0);
                    MeasurePathAStar(pathUnit1, spawn1Free, z, r, outPath1);
                    m.WalkTime0 = MeasureExactSimWalkTime(spawn0Free, z, r);
                    m.WalkTime1 = MeasureExactSimWalkTime(spawn1Free, z, r);
                }
                else
                {
                    m.WalkTime0 = MeasurePathAStar(pathUnit0, spawn0Free, z, r, outPath0);
                    m.WalkTime1 = MeasurePathAStar(pathUnit1, spawn1Free, z, r, outPath1);
                }

                float tNear = MathF.Min(m.WalkTime0, m.WalkTime1);
                float tFar = MathF.Max(m.WalkTime0, m.WalkTime1);
                float earliestDone = MathF.Max(RoundState.DefaultZoneActivationDelay, tNear) + RoundState.ZoneCaptureTime;
                m.CaptureMargin = earliestDone - tFar;
                m.SymmetryDelta = MathF.Abs(m.WalkTime0 - m.WalkTime1);
                m.MarginOk = float.IsFinite(m.CaptureMargin) && m.CaptureMargin >= MinCaptureMarginSeconds;
                m.SymmetryOk = column != 2 || (float.IsFinite(m.SymmetryDelta) && m.SymmetryDelta <= MaxCenterSymmetryDeltaSeconds);
            }
            else
            {
                m.CaptureMargin = float.NegativeInfinity;
                m.SymmetryDelta = float.PositiveInfinity;
                m.MarginOk = false;
                m.SymmetryOk = column != 2;
            }

            if (!m.WalkableInArena) m.IssueText = "Центр вне проходимой арены";
            else if (!m.InMainComponent) m.IssueText = "Изолированный островок nav";
            else if (!m.OutsideSpawn0) m.IssueText = $"Спавн Синих внутри зоны ({m.DistSpawn0:0} < {r:0})";
            else if (!m.OutsideSpawn1) m.IssueText = $"Спавн Красных внутри зоны ({m.DistSpawn1:0} < {r:0})";
            else if (!m.MarginOk) m.IssueText = $"Запас {m.CaptureMargin:+0.0;-0.0} с < {MinCaptureMarginSeconds:0.0} с";
            else if (!m.SymmetryOk) m.IssueText = $"Разброс центра {m.SymmetryDelta:0.0} с > {MaxCenterSymmetryDeltaSeconds:0.0} с";
            else m.IssueText = "";

            m.AllOk = m.WalkableInArena && m.InMainComponent && m.OutsideSpawn0 && m.OutsideSpawn1 && m.MarginOk && m.SymmetryOk;
            return m;
        }

        float MeasurePathAStar(Unit unit, Num.Vector2 start, Num.Vector2 zoneCenter, float radius, List<Vector2> outPath)
        {
            if (pathSim == null || unit == null) return float.PositiveInfinity;
            if (Num.Vector2.Distance(start, zoneCenter) <= radius)
            {
                outPath?.Add(new Vector2(start.X, start.Y));
                return 0f;
            }

            if (!pathSim.IssueMove(unit, zoneCenter) || !unit.MoveTarget.HasValue)
                return float.PositiveInfinity;

            float totalDist = 0f;
            Num.Vector2 prev = start;
            outPath?.Add(new Vector2(prev.X, prev.Y));

            bool entered = AppendSegmentToZone(prev, unit.MoveTarget.Value, zoneCenter, radius, ref totalDist, outPath);
            prev = unit.MoveTarget.Value;

            if (!entered)
            {
                var wps = unit.MoveWaypoints;
                for (int i = 0; i < wps.Count; i++)
                {
                    var next = wps[i];
                    if (AppendSegmentToZone(prev, next, zoneCenter, radius, ref totalDist, outPath))
                    {
                        entered = true;
                        break;
                    }
                    prev = next;
                }
            }

            if (!entered && Num.Vector2.Distance(prev, zoneCenter) > radius)
                return float.PositiveInfinity;

            return totalDist / SlowestHeroSpeed;
        }

        static bool AppendSegmentToZone(
            Num.Vector2 a,
            Num.Vector2 b,
            Num.Vector2 center,
            float radius,
            ref float totalDist,
            List<Vector2> outPath)
        {
            float segLen = Num.Vector2.Distance(a, b);
            if (segLen < 1e-4f)
                return Num.Vector2.Distance(b, center) <= radius;

            if (TrySegmentCircleEntry(a, b, center, radius, out float t))
            {
                totalDist += segLen * t;
                if (outPath != null)
                {
                    var hit = a + (b - a) * t;
                    outPath.Add(new Vector2(hit.X, hit.Y));
                }
                return true;
            }

            totalDist += segLen;
            outPath?.Add(new Vector2(b.X, b.Y));
            return false;
        }

        static bool TrySegmentCircleEntry(Num.Vector2 a, Num.Vector2 b, Num.Vector2 center, float radius, out float t)
        {
            var d = b - a;
            var f = a - center;
            float rSq = radius * radius;
            if (f.LengthSquared() <= rSq)
            {
                t = 0f;
                return true;
            }

            float qa = d.LengthSquared();
            if (qa < 1e-6f)
            {
                t = 0f;
                return false;
            }

            float qb = 2f * Num.Vector2.Dot(f, d);
            float qc = f.LengthSquared() - rSq;
            float disc = qb * qb - 4f * qa * qc;
            if (disc < 0f)
            {
                t = 0f;
                return false;
            }

            float root = MathF.Sqrt(disc);
            float t0 = (-qb - root) / (2f * qa);
            if (t0 >= 0f && t0 <= 1f)
            {
                t = t0;
                return true;
            }

            float t1 = (-qb + root) / (2f * qa);
            if (t1 >= 0f && t1 <= 1f)
            {
                t = 0f;
                return true;
            }

            t = 0f;
            return false;
        }

        float MeasureExactSimWalkTime(Num.Vector2 start, Num.Vector2 zoneCenter, float radius)
        {
            var sim = new Simulation(isAuthority: true, nav: nav);
            var u = sim.Spawn(0, start, 2000f, SlowestHeroSpeed);
            if (!sim.IssueMove(u, zoneCenter)) return float.PositiveInfinity;
            float rSq = radius * radius;
            int maxTicks = Mathf.CeilToInt(65f * Simulation.TickRate);
            for (int tick = 1; tick <= maxTicks; tick++)
            {
                sim.Step();
                if (Num.Vector2.DistanceSquared(u.Position, zoneCenter) <= rSq)
                    return tick * Simulation.TickDt;
                if (!u.MoveTarget.HasValue)
                    sim.IssueMove(u, zoneCenter);
            }
            return float.PositiveInfinity;
        }

        void RecomputeCoverage()
        {
            arenaCoveragePercent = 0f;
            if (!nav.IsLoaded || metadata == null || !HasValidSlotArray()) return;

            var pts = metadata.CaptureZonePositions;
            float rSq = RoundState.DefaultZoneRadius * RoundState.DefaultZoneRadius;
            int w = nav.Width;
            int h = nav.Height;
            var flags = nav.Flags;
            var zones = nav.Zones;
            float cell = nav.Cell;
            float ox = nav.OriginX;
            float oy = nav.OriginY;

            int total = 0;
            int covered = 0;
            for (int r = 0; r < h; r++)
            {
                float cy = oy + (r + 0.5f) * cell;
                int rowOff = r * w;
                for (int c = 0; c < w; c++)
                {
                    int idx = rowOff + c;
                    if (zones[idx] != MapNavGrid.ZoneArena) continue;
                    if ((flags[idx] & MapNavGrid.NavWalkable) == 0 || (flags[idx] & MapNavGrid.NavTree) != 0) continue;
                    total++;

                    float cx = ox + (c + 0.5f) * cell;
                    for (int z = 0; z < pts.Length; z++)
                    {
                        float dx = cx - pts[z].x;
                        float dy = cy - pts[z].y;
                        if (dx * dx + dy * dy <= rSq)
                        {
                            covered++;
                            break;
                        }
                    }
                }
            }

            arenaCoveragePercent = total > 0 ? (covered * 100f) / total : 0f;
        }

        void EnsureNavOverlayTexture(Rect mapBounds)
        {
            if (!navOverlayDirty && navOverlayTex != null) return;
            navOverlayDirty = false;

            if (!nav.IsLoaded || mapBounds.width <= 1f || mapBounds.height <= 1f)
            {
                DestroyNavOverlay();
                return;
            }

            const int texW = 300;
            const int texH = 164;
            if (navOverlayTex == null)
            {
                navOverlayTex = new Texture2D(texW, texH, TextureFormat.RGBA32, mipChain: false)
                {
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave,
                };
            }

            bool hasSlots = HasValidSlotArray();
            var pts = hasSlots ? metadata.CaptureZonePositions : null;
            float rSq = RoundState.DefaultZoneRadius * RoundState.DefaultZoneRadius;

            var pixels = new Color32[texW * texH];
            var colWalk = new Color32(76, 214, 134, 72);
            var colCovered = new Color32(255, 214, 86, 98);
            var colTree = new Color32(36, 120, 62, 110);
            var colBlocked = new Color32(14, 18, 26, 148);
            var colOutside = new Color32(0, 0, 0, 180);

            for (int py = 0; py < texH; py++)
            {
                float simY = mapBounds.yMin + ((py + 0.5f) / texH) * mapBounds.height;
                int rowOff = py * texW;
                for (int px = 0; px < texW; px++)
                {
                    float simX = mapBounds.xMin + ((px + 0.5f) / texW) * mapBounds.width;
                    byte zone = nav.ZoneId(simX, simY);
                    if (zone != MapNavGrid.ZoneArena)
                    {
                        pixels[rowOff + px] = colOutside;
                        continue;
                    }

                    if (nav.HasTree(simX, simY))
                    {
                        pixels[rowOff + px] = colTree;
                        continue;
                    }

                    if (!nav.IsWalkablePoint(simX, simY))
                    {
                        pixels[rowOff + px] = colBlocked;
                        continue;
                    }

                    bool covered = false;
                    if (showCoverageOnNav && pts != null)
                    {
                        for (int i = 0; i < pts.Length; i++)
                        {
                            if (!IsSlotVisibleByFilter(i)) continue;
                            float dx = simX - pts[i].x;
                            float dy = simY - pts[i].y;
                            if (dx * dx + dy * dy <= rSq)
                            {
                                covered = true;
                                break;
                            }
                        }
                    }

                    pixels[rowOff + px] = covered ? colCovered : colWalk;
                }
            }

            navOverlayTex.SetPixels32(pixels);
            navOverlayTex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
        }

        void DestroyNavOverlay()
        {
            if (navOverlayTex != null)
            {
                DestroyImmediate(navOverlayTex);
                navOverlayTex = null;
            }
        }

        float GroundHeightWorld(float simX, float simY) =>
            nav.IsLoaded ? nav.GroundHeight(simX, simY) * WorldScale.MetersPerUnit : 0f;

        Vector3 SimToWorld(Vector2 sim, float yOffsetMeters = 0f)
        {
            float u = WorldScale.MetersPerUnit;
            return new Vector3(sim.x * u, GroundHeightWorld(sim.x, sim.y) + yOffsetMeters, sim.y * u);
        }

        static Vector2 WorldToSim(Vector3 world)
        {
            float inv = 1f / WorldScale.MetersPerUnit;
            return new Vector2(world.x * inv, world.z * inv);
        }

        Vector2 ApplySnapping(Vector2 rawSim, bool forceNavSnap = false)
        {
            Rect walk = GetArenaWalkBounds();
            if (walk.width > 1f && walk.height > 1f)
            {
                rawSim.x = Mathf.Clamp(rawSim.x, walk.xMin, walk.xMax);
                rawSim.y = Mathf.Clamp(rawSim.y, walk.yMin, walk.yMax);
            }

            float step = GridSnapUnits();
            if (step > 0f)
            {
                rawSim.x = Mathf.Round(rawSim.x / step) * step;
                rawSim.y = Mathf.Round(rawSim.y / step) * step;
            }

            if ((autoSnapNav || forceNavSnap) && nav.IsLoaded)
            {
                var snapped = nav.NearestFree(new Num.Vector2(rawSim.x, rawSim.y), MapNavGrid.ZoneArena, mainSpawnComponent);
                rawSim = new Vector2(snapped.X, snapped.Y);
            }

            // Round to whole Source units (1 cm) so YAML never serializes scientific notation or float noise.
            return new Vector2(Mathf.Round(rawSim.x), Mathf.Round(rawSim.y));
        }

        Vector2[] BuildAutoGridPositions()
        {
            var result = new Vector2[RoundState.ZoneSlotCount];
            EnsureNavLoaded();
            RefreshSpawns();

            if (nav.IsLoaded && nav.TryGetZoneWalkBounds(MapNavGrid.ZoneArena, out var min, out var max))
            {
                float spanX = max.X - min.X;
                float spanY = max.Y - min.Y;
                float padX = MathF.Min(RoundState.DefaultZoneRadius, spanX * 0.15f);
                float padY = MathF.Min(RoundState.DefaultZoneRadius, spanY * 0.18f);
                float x0 = min.X + padX;
                float x1 = max.X - padX;
                if (hasSpawns && spawn0Sim.X > spawn1Sim.X) (x0, x1) = (x1, x0);
                float y0 = min.Y + padY;
                float y1 = max.Y - padY;

                for (int c = 0; c < RoundState.ZoneColumnCount; c++)
                {
                    float tx = c / (float)(RoundState.ZoneColumnCount - 1);
                    float x = x0 + (x1 - x0) * tx;
                    for (int r = 0; r < RoundState.ZoneRowCount; r++)
                    {
                        float ty = r / (float)(RoundState.ZoneRowCount - 1);
                        float y = y0 + (y1 - y0) * ty;
                        var free = nav.NearestFree(new Num.Vector2(x, y), MapNavGrid.ZoneArena, mainSpawnComponent);
                        result[RoundState.ZoneSlotIndex(c, r)] = new Vector2(Mathf.Round(free.X), Mathf.Round(free.Y));
                    }
                }
                return result;
            }

            Rect walk = GetArenaWalkBounds();
            for (int c = 0; c < RoundState.ZoneColumnCount; c++)
            {
                float tx = (c + 0.5f) / RoundState.ZoneColumnCount;
                for (int r = 0; r < RoundState.ZoneRowCount; r++)
                {
                    float ty = (r + 0.5f) / RoundState.ZoneRowCount;
                    result[RoundState.ZoneSlotIndex(c, r)] = new Vector2(
                        Mathf.Round(walk.xMin + walk.width * tx),
                        Mathf.Round(walk.yMin + walk.height * ty));
                }
            }
            return result;
        }

        Rect GetArenaWalkBounds()
        {
            if (metadata != null)
            {
                if (metadata.Zones != null)
                {
                    for (int i = 0; i < metadata.Zones.Length; i++)
                    {
                        if (metadata.Zones[i].Name == MapWorld.ArenaZone
                            && metadata.Zones[i].WalkBounds.width > 0f
                            && metadata.Zones[i].WalkBounds.height > 0f)
                            return metadata.Zones[i].WalkBounds;
                    }
                }
                if (metadata.WalkBounds.width > 0f && metadata.WalkBounds.height > 0f)
                    return metadata.WalkBounds;
            }
            return new Rect(-8192f, -1600f, 16192f, 8832f);
        }

        static Rect ComputeMinimapRect(Rect rawWalk)
        {
            if (rawWalk.width <= 0f || rawWalk.height <= 0f) return new Rect(-3000f, -3000f, 6000f, 6000f);
            var padded = new Rect(
                rawWalk.xMin - MinimapZonePad,
                rawWalk.yMin - MinimapZonePad,
                rawWalk.width + MinimapZonePad * 2f,
                rawWalk.height + MinimapZonePad * 2f);
            float w = Mathf.Max(padded.width, padded.height * MinimapAspectRatio);
            float h = w / MinimapAspectRatio;
            var c = padded.center;
            return new Rect(c.x - w * 0.5f, c.y - h * 0.5f, w, h);
        }
    }
}
