using System.Collections.Generic;
using Fbt.Core;
using Fbt.View;
using UnityEditor;
using UnityEngine;
using Num = System.Numerics;

namespace Fbt.Tools
{
    public sealed partial class CaptureZoneEditorWindow
    {
        const int SceneRingSegments = 48;
        const float SceneRingLiftMeters = 0.16f;
        const float SceneBeaconHeightMeters = 2.6f;

        // Index 0..14 = 5x3 slots, index 15 = OverrideCaptureZone, 16 = Spawn0, 17 = Spawn1.
        const int CacheSlotOverride = RoundState.ZoneSlotCount;
        const int CacheSlotSpawn0 = RoundState.ZoneSlotCount + 1;
        const int CacheSlotSpawn1 = RoundState.ZoneSlotCount + 2;
        const int RingCacheCount = RoundState.ZoneSlotCount + 3;

        readonly Vector3[][] sceneRingCache = new Vector3[RingCacheCount][];
        readonly Vector2[] sceneRingCenters = new Vector2[RingCacheCount];
        readonly float[] sceneRingRadii = new float[RingCacheCount];
        readonly bool[] sceneRingValid = new bool[RingCacheCount];
        readonly List<Vector3> scenePathBuffer = new List<Vector3>(64);

        GUIStyle sceneBadgeStyle;
        GUIStyle sceneBadgeSelectedStyle;
        GUIStyle sceneBadgeErrorStyle;
        Texture2D sceneBadgeBg;
        Texture2D sceneBadgeSelectedBg;
        Texture2D sceneBadgeErrorBg;
        bool sceneDragging;

        void InvalidateSceneRings()
        {
            for (int i = 0; i < sceneRingValid.Length; i++)
                sceneRingValid[i] = false;
        }

        void DestroySceneTextures()
        {
            if (sceneBadgeBg != null) { DestroyImmediate(sceneBadgeBg); sceneBadgeBg = null; }
            if (sceneBadgeSelectedBg != null) { DestroyImmediate(sceneBadgeSelectedBg); sceneBadgeSelectedBg = null; }
            if (sceneBadgeErrorBg != null) { DestroyImmediate(sceneBadgeErrorBg); sceneBadgeErrorBg = null; }
            sceneBadgeStyle = null;
            sceneBadgeSelectedStyle = null;
            sceneBadgeErrorStyle = null;
        }

        void EnsureSceneLabelStyles()
        {
            if (sceneBadgeStyle != null && sceneBadgeBg != null) return;

            sceneBadgeBg = MakeSolidTex(new Color(0.08f, 0.10f, 0.14f, 0.80f));
            sceneBadgeSelectedBg = MakeSolidTex(new Color(0.14f, 0.18f, 0.24f, 0.94f));
            sceneBadgeErrorBg = MakeSolidTex(new Color(0.38f, 0.08f, 0.09f, 0.92f));

            sceneBadgeStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                richText = true,
                padding = new RectOffset(6, 6, 2, 2),
                normal = { textColor = new Color(0.92f, 0.94f, 0.98f, 1f), background = sceneBadgeBg },
            };

            sceneBadgeSelectedStyle = new GUIStyle(sceneBadgeStyle)
            {
                fontSize = 11,
                padding = new RectOffset(8, 8, 4, 4),
                normal = { textColor = Color.white, background = sceneBadgeSelectedBg },
            };

            sceneBadgeErrorStyle = new GUIStyle(sceneBadgeSelectedStyle)
            {
                normal = { textColor = new Color(1f, 0.88f, 0.88f, 1f), background = sceneBadgeErrorBg },
            };
        }

        static Texture2D MakeSolidTex(Color c)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
            };
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        Vector3[] GetTerrainRing(int cacheIndex, Vector2 centerSim, float radiusSim)
        {
            if (sceneRingValid[cacheIndex]
                && sceneRingCache[cacheIndex] != null
                && (sceneRingCenters[cacheIndex] - centerSim).sqrMagnitude < 1e-4f
                && Mathf.Abs(sceneRingRadii[cacheIndex] - radiusSim) < 1e-3f)
                return sceneRingCache[cacheIndex];

            var pts = sceneRingCache[cacheIndex];
            if (pts == null || pts.Length != SceneRingSegments + 1)
                pts = sceneRingCache[cacheIndex] = new Vector3[SceneRingSegments + 1];

            float u = WorldScale.MetersPerUnit;
            float step = Mathf.PI * 2f / SceneRingSegments;
            for (int i = 0; i <= SceneRingSegments; i++)
            {
                float a = i * step;
                float sx = centerSim.x + Mathf.Cos(a) * radiusSim;
                float sy = centerSim.y + Mathf.Sin(a) * radiusSim;
                pts[i] = new Vector3(sx * u, GroundHeightWorld(sx, sy) + SceneRingLiftMeters, sy * u);
            }

            sceneRingCenters[cacheIndex] = centerSim;
            sceneRingRadii[cacheIndex] = radiusSim;
            sceneRingValid[cacheIndex] = true;
            return pts;
        }

        void OnSceneGUI(SceneView sceneView)
        {
            if (!showSceneOverlay || metadata == null) return;

            EnsureMetricsUpToDate();
            EnsureSceneLabelStyles();

            var prevZTest = Handles.zTest;
            Handles.zTest = UnityEngine.Rendering.CompareFunction.LessEqual;

            if (showSpawns && hasSpawns)
                DrawSceneSpawns();

            if (metadata.OverrideCaptureZone)
            {
                DrawSceneZone(
                    cacheIndex: CacheSlotOverride,
                    slotIndex: -1,
                    simPos: metadata.CaptureZoneCenter,
                    metrics: overrideMetrics,
                    baseColor: ColumnColors[2],
                    isSelected: true,
                    shortLabel: "Override Zone");
            }
            else if (HasValidSlotArray())
            {
                if (showGridLines)
                    DrawSceneGridLinks();

                // Draw unselected zones first so the selected zone's handles and label sit cleanly on top.
                for (int i = 0; i < RoundState.ZoneSlotCount; i++)
                {
                    if (i == selectedSlot || !IsSlotVisibleByFilter(i)) continue;
                    DrawSceneZone(
                        cacheIndex: i,
                        slotIndex: i,
                        simPos: metadata.CaptureZonePositions[i],
                        metrics: slotMetrics[i],
                        baseColor: SlotColor(i),
                        isSelected: false,
                        shortLabel: SlotTitle(i));
                }

                if (selectedSlot >= 0 && selectedSlot < RoundState.ZoneSlotCount && IsSlotVisibleByFilter(selectedSlot))
                {
                    DrawSceneZone(
                        cacheIndex: selectedSlot,
                        slotIndex: selectedSlot,
                        simPos: metadata.CaptureZonePositions[selectedSlot],
                        metrics: slotMetrics[selectedSlot],
                        baseColor: SlotColor(selectedSlot),
                        isSelected: true,
                        shortLabel: SlotTitle(selectedSlot));
                }
            }

            if (showPaths && hasSpawns)
            {
                DrawScenePath(selectedPath0, SpawnBlueColor);
                DrawScenePath(selectedPath1, SpawnRedColor);
            }

            if (sceneDragging && Event.current.rawType == EventType.MouseUp)
            {
                sceneDragging = false;
                MarkMetricsDirty();
                Repaint();
                SceneView.RepaintAll();
            }

            Handles.zTest = prevZTest;
        }

        void DrawSceneSpawns()
        {
            DrawSingleSpawn(CacheSlotSpawn0, spawn0Sim, SpawnBlueColor, "Spawn Синие (Team 0)");
            DrawSingleSpawn(CacheSlotSpawn1, spawn1Sim, SpawnRedColor, "Spawn Красные (Team 1)");
        }

        void DrawSingleSpawn(int cacheIndex, Num.Vector2 sim, Color col, string label)
        {
            var simV2 = new Vector2(sim.X, sim.Y);
            var world = SimToWorld(simV2, 0.25f);
            var ring = GetTerrainRing(cacheIndex, simV2, RoundState.BaseShopRadius);

            Handles.color = new Color(col.r, col.g, col.b, 0.55f);
            Handles.DrawAAPolyLine(2.2f, ring);

            Handles.color = col;
            Handles.SphereHandleCap(0, world, Quaternion.identity, 1.1f, EventType.Repaint);

            var prevZ = Handles.zTest;
            Handles.zTest = UnityEngine.Rendering.CompareFunction.Always;
            Handles.Label(world + Vector3.up * 1.4f, label, sceneBadgeStyle);
            Handles.zTest = prevZ;
        }

        void DrawSceneGridLinks()
        {
            var pts = metadata.CaptureZonePositions;
            for (int c = 0; c < RoundState.ZoneColumnCount; c++)
            {
                if (columnFilter >= 0 && columnFilter != c) continue;
                var col = ColumnColors[c];
                Handles.color = new Color(col.r, col.g, col.b, 0.35f);
                for (int r = 0; r < RoundState.ZoneRowCount - 1; r++)
                {
                    var a = SimToWorld(pts[RoundState.ZoneSlotIndex(c, r)], 0.35f);
                    var b = SimToWorld(pts[RoundState.ZoneSlotIndex(c, r + 1)], 0.35f);
                    Handles.DrawDottedLine(a, b, 5f);
                }
            }
        }

        void DrawScenePath(List<Vector2> path, Color color)
        {
            if (path == null || path.Count < 2) return;
            scenePathBuffer.Clear();
            const float maxStepSim = 160f;
            for (int i = 0; i < path.Count - 1; i++)
            {
                var a = path[i];
                var b = path[i + 1];
                float dist = Vector2.Distance(a, b);
                int subdivs = Mathf.Max(1, Mathf.CeilToInt(dist / maxStepSim));
                for (int s = 0; s < subdivs; s++)
                {
                    var p = Vector2.Lerp(a, b, s / (float)subdivs);
                    scenePathBuffer.Add(SimToWorld(p, 0.32f));
                }
            }
            scenePathBuffer.Add(SimToWorld(path[path.Count - 1], 0.32f));

            Handles.color = new Color(color.r, color.g, color.b, 0.90f);
            Handles.DrawAAPolyLine(3.8f, scenePathBuffer.ToArray());
        }

        void DrawSceneZone(
            int cacheIndex,
            int slotIndex,
            Vector2 simPos,
            ZoneMetrics metrics,
            Color baseColor,
            bool isSelected,
            string shortLabel)
        {
            bool invalid = metrics.Computed && !metrics.AllOk;
            Color ringColor = invalid ? ErrorColor : (isSelected ? Color.Lerp(baseColor, Color.white, 0.35f) : baseColor);
            Vector3 centerWorld = SimToWorld(simPos, SceneRingLiftMeters);
            float radiusMeters = RoundState.DefaultZoneRadius * WorldScale.MetersPerUnit;

            // Translucent ground footprint disc + terrain-draped perimeter ring.
            Handles.color = new Color(ringColor.r, ringColor.g, ringColor.b, isSelected ? 0.13f : 0.06f);
            Handles.DrawSolidDisc(centerWorld, Vector3.up, radiusMeters);

            var ring = GetTerrainRing(cacheIndex, simPos, RoundState.DefaultZoneRadius);
            Handles.color = new Color(ringColor.r, ringColor.g, ringColor.b, isSelected ? 0.98f : 0.72f);
            Handles.DrawAAPolyLine(isSelected ? 4.4f : 2.4f, ring);

            // Vertical center beacon so centers stay easy to pick behind buildings.
            Vector3 topWorld = centerWorld + Vector3.up * (isSelected ? SceneBeaconHeightMeters : SceneBeaconHeightMeters * 0.75f);
            Handles.color = new Color(ringColor.r, ringColor.g, ringColor.b, isSelected ? 0.95f : 0.65f);
            Handles.DrawLine(centerWorld, topWorld);

            // Interactive XZ plane drag handle (always on top of terrain depth so buildings never block picking).
            var prevZ = Handles.zTest;
            Handles.zTest = UnityEngine.Rendering.CompareFunction.Always;

            float handleSize = HandleUtility.GetHandleSize(centerWorld) * (isSelected ? 0.18f : 0.13f);
            int sliderId = GUIUtility.GetControlID(FocusType.Passive);

            Handles.color = isSelected
                ? (invalid ? ErrorColor : Color.white)
                : new Color(ringColor.r, ringColor.g, ringColor.b, 0.90f);

            bool wasMouseDown = Event.current.type == EventType.MouseDown && Event.current.button == 0;
            EditorGUI.BeginChangeCheck();
            Vector3 movedWorld = Handles.Slider2D(
                sliderId,
                centerWorld,
                Vector3.zero,
                Vector3.up,
                Vector3.right,
                Vector3.forward,
                handleSize,
                Handles.CircleHandleCap,
                Vector2.zero);
            bool moved = EditorGUI.EndChangeCheck();

            if (!isSelected && wasMouseDown && GUIUtility.hotControl == sliderId)
            {
                SelectSlot(slotIndex);
            }

            if (moved)
            {
                sceneDragging = true;
                if (!isSelected && slotIndex >= 0) SelectSlot(slotIndex);
                ApplyDraggedWorldPosition(slotIndex, movedWorld);
            }

            // Extra precision X/Z axis arrows on the selected zone.
            if (isSelected)
            {
                float arrowSize = HandleUtility.GetHandleSize(centerWorld) * 0.85f;

                Handles.color = new Color(1f, 0.36f, 0.30f, 0.95f);
                EditorGUI.BeginChangeCheck();
                Vector3 movedX = Handles.Slider(centerWorld, Vector3.right, arrowSize, Handles.ArrowHandleCap, 0f);
                if (EditorGUI.EndChangeCheck())
                {
                    sceneDragging = true;
                    ApplyDraggedWorldPosition(slotIndex, new Vector3(movedX.x, centerWorld.y, centerWorld.z));
                }

                Handles.color = new Color(0.32f, 0.74f, 1f, 0.95f);
                EditorGUI.BeginChangeCheck();
                Vector3 movedZ = Handles.Slider(centerWorld, Vector3.forward, arrowSize, Handles.ArrowHandleCap, 0f);
                if (EditorGUI.EndChangeCheck())
                {
                    sceneDragging = true;
                    ApplyDraggedWorldPosition(slotIndex, new Vector3(centerWorld.x, centerWorld.y, movedZ.z));
                }
            }

            // Floating label badge.
            Vector3 labelWorld = topWorld + Vector3.up * 0.45f;
            if (isSelected)
            {
                string line1 = $"{shortLabel}  ({simPos.x:0}, {simPos.y:0})";
                string line2;
                if (invalid)
                    line2 = metrics.IssueText;
                else if (metrics.Computed && metrics.HasNav && hasSpawns)
                    line2 = $"B {metrics.WalkTime0:0.0}с  |  R {metrics.WalkTime1:0.0}с  |  запас {metrics.CaptureMargin:+0.0;-0.0}с";
                else
                    line2 = "OK";

                Handles.Label(labelWorld, $"{line1}\n{line2}", invalid ? sceneBadgeErrorStyle : sceneBadgeSelectedStyle);
            }
            else
            {
                string tag = invalid ? $"{shortLabel}  [!]" : shortLabel;
                Handles.Label(labelWorld, tag, invalid ? sceneBadgeErrorStyle : sceneBadgeStyle);
            }

            Handles.zTest = prevZ;
        }

        void ApplyDraggedWorldPosition(int slotIndex, Vector3 worldPos)
        {
            Vector2 snapped = ApplySnapping(WorldToSim(worldPos));
            if (slotIndex < 0)
                SetOverridePosition(snapped, "Move Override Capture Zone");
            else
                SetSlotPosition(slotIndex, snapped, "Move Capture Zone");
        }

        void FrameSimPointInScene(Vector2 simPos)
        {
            var sceneMap = FindMatchingMapWorld();
            if (sceneMap != null && sceneMap.ShownZone != MapWorld.ArenaZone)
                sceneMap.ShowZone(MapWorld.ArenaZone);

            var sv = SceneView.lastActiveSceneView;
            if (sv == null && SceneView.sceneViews.Count > 0)
                sv = SceneView.sceneViews[0] as SceneView;
            if (sv == null) return;

            Vector3 targetWorld = SimToWorld(simPos, 0.4f);
            Quaternion rot = sv.rotation;
            Vector3 euler = rot.eulerAngles;
            float pitch = euler.x > 180f ? euler.x - 360f : euler.x;
            if (pitch < 20f || pitch > 85f)
                rot = Quaternion.Euler(54f, euler.y, 0f);

            float size = Mathf.Clamp(sv.size, 15f, 24f);
            sv.LookAt(targetWorld, rot, size, sv.orthographic, instant: false);
            sv.Repaint();
        }
    }
}
