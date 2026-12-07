using System.Collections.Generic;
using Fbt.Core;
using UnityEditor;
using UnityEngine;
using Num = System.Numerics;

namespace Fbt.Tools
{
    public sealed partial class CaptureZoneEditorWindow
    {
        void DrawTacticalMap()
        {
            Rect mapBounds = ComputeMinimapRect(GetArenaWalkBounds());
            float availW = Mathf.Max(260f, EditorGUIUtility.currentViewWidth - 30f);
            float mapH = Mathf.Clamp(availW / MinimapAspectRatio, 190f, 340f);
            float mapW = Mathf.Min(availW, mapH * MinimapAspectRatio);

            Rect outerRect = GUILayoutUtility.GetRect(mapW, mapH, GUILayout.ExpandWidth(true));
            float padX = Mathf.Max(0f, (outerRect.width - mapW) * 0.5f);
            Rect mapRect = new Rect(outerRect.x + padX, outerRect.y, mapW, mapH);

            HandleTacticalMapInput(mapRect, mapBounds);

            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(
                    new Rect(mapRect.x - 1f, mapRect.y - 1f, mapRect.width + 2f, mapRect.height + 2f),
                    new Color(0.06f, 0.08f, 0.11f, 1f));

                if (minimapTex != null)
                    GUI.DrawTexture(mapRect, minimapTex, ScaleMode.StretchToFill);
                else
                    EditorGUI.DrawRect(mapRect, new Color(0.11f, 0.14f, 0.18f, 1f));

                if (showNavOverlay || minimapTex == null)
                {
                    EnsureNavOverlayTexture(mapBounds);
                    if (navOverlayTex != null)
                        GUI.DrawTexture(mapRect, navOverlayTex, ScaleMode.StretchToFill, alphaBlend: true);
                }

                DrawTacticalMapVectors(mapRect, mapBounds);
            }

            DrawTacticalMapStatusLine();
        }

        void DrawTacticalMapVectors(Rect mapRect, Rect mapBounds)
        {
            var prevHandlesColor = Handles.color;
            var prevMatrix = Handles.matrix;
            var prevZTest = Handles.zTest;

            GUI.BeginClip(mapRect);
            try
            {
                Handles.matrix = Matrix4x4.identity;
                Handles.zTest = UnityEngine.Rendering.CompareFunction.Always;
                Vector2 sz = mapRect.size;
                float radiusPx = Mathf.Max(6f, (RoundState.DefaultZoneRadius / mapBounds.width) * sz.x);

                // Spawns + Base Shop rings.
                if (showSpawns && hasSpawns)
                {
                    float shopPx = Mathf.Max(4f, (RoundState.BaseShopRadius / mapBounds.width) * sz.x);
                    DrawMapSpawn(spawn0Sim, mapBounds, sz, shopPx, SpawnBlueColor, "B");
                    DrawMapSpawn(spawn1Sim, mapBounds, sz, shopPx, SpawnRedColor, "R");
                }

                // 5x3 column guide lines.
                if (!metadata.OverrideCaptureZone && showGridLines && HasValidSlotArray())
                {
                    var pts = metadata.CaptureZonePositions;
                    for (int c = 0; c < RoundState.ZoneColumnCount; c++)
                    {
                        if (columnFilter >= 0 && columnFilter != c) continue;
                        var col = ColumnColors[c];
                        Handles.color = new Color(col.r, col.g, col.b, 0.38f);
                        for (int r = 0; r < RoundState.ZoneRowCount - 1; r++)
                        {
                            var a = SimToMapLocal(pts[RoundState.ZoneSlotIndex(c, r)], mapBounds, sz);
                            var b = SimToMapLocal(pts[RoundState.ZoneSlotIndex(c, r + 1)], mapBounds, sz);
                            Handles.DrawAAPolyLine(1.5f, new Vector3(a.x, a.y, 0f), new Vector3(b.x, b.y, 0f));
                        }
                    }
                }

                // Selected zone A* paths.
                if (showPaths && hasSpawns)
                {
                    DrawMapPath(selectedPath0, mapBounds, sz, SpawnBlueColor);
                    DrawMapPath(selectedPath1, mapBounds, sz, SpawnRedColor);
                }

                // Capture zones.
                if (metadata.OverrideCaptureZone)
                {
                    DrawMapZoneCircle(
                        metadata.CaptureZoneCenter,
                        overrideMetrics,
                        ColumnColors[2],
                        isSelected: true,
                        code: "OVR",
                        mapBounds,
                        sz,
                        radiusPx);
                }
                else if (HasValidSlotArray())
                {
                    for (int i = 0; i < RoundState.ZoneSlotCount; i++)
                    {
                        if (i == selectedSlot || !IsSlotVisibleByFilter(i)) continue;
                        DrawMapZoneCircle(
                            metadata.CaptureZonePositions[i],
                            slotMetrics[i],
                            SlotColor(i),
                            isSelected: false,
                            code: SlotCode(i),
                            mapBounds,
                            sz,
                            radiusPx);
                    }

                    if (selectedSlot >= 0 && selectedSlot < RoundState.ZoneSlotCount && IsSlotVisibleByFilter(selectedSlot))
                    {
                        DrawMapZoneCircle(
                            metadata.CaptureZonePositions[selectedSlot],
                            slotMetrics[selectedSlot],
                            SlotColor(selectedSlot),
                            isSelected: true,
                            code: SlotCode(selectedSlot),
                            mapBounds,
                            sz,
                            radiusPx);
                    }
                }
            }
            finally
            {
                GUI.EndClip();
                Handles.zTest = prevZTest;
                Handles.matrix = prevMatrix;
                Handles.color = prevHandlesColor;
            }
        }

        void DrawMapSpawn(Num.Vector2 sim, Rect mapBounds, Vector2 viewSize, float shopRadiusPx, Color color, string tag)
        {
            var pt = SimToMapLocal(new Vector2(sim.X, sim.Y), mapBounds, viewSize);
            var c3 = new Vector3(pt.x, pt.y, 0f);
            Handles.color = new Color(color.r, color.g, color.b, 0.16f);
            Handles.DrawSolidDisc(c3, Vector3.forward, shopRadiusPx);
            Handles.color = new Color(color.r, color.g, color.b, 0.65f);
            Handles.DrawWireDisc(c3, Vector3.forward, shopRadiusPx);
            Handles.color = color;
            Handles.DrawSolidDisc(c3, Vector3.forward, 5.5f);
            GUI.Label(new Rect(pt.x - 10f, pt.y - 8f, 20f, 16f), tag, mapTagStyle);
        }

        void DrawMapPath(List<Vector2> path, Rect mapBounds, Vector2 viewSize, Color color)
        {
            if (path == null || path.Count < 2) return;
            var pts = new Vector3[path.Count];
            for (int i = 0; i < path.Count; i++)
            {
                var p = SimToMapLocal(path[i], mapBounds, viewSize);
                pts[i] = new Vector3(p.x, p.y, 0f);
            }
            Handles.color = new Color(color.r, color.g, color.b, 0.92f);
            Handles.DrawAAPolyLine(2.6f, pts);
        }

        void DrawMapZoneCircle(
            Vector2 simPos,
            ZoneMetrics metrics,
            Color baseColor,
            bool isSelected,
            string code,
            Rect mapBounds,
            Vector2 viewSize,
            float radiusPx)
        {
            bool invalid = metrics.Computed && !metrics.AllOk;
            Color c = invalid ? ErrorColor : baseColor;
            var pt = SimToMapLocal(simPos, mapBounds, viewSize);
            var center3 = new Vector3(pt.x, pt.y, 0f);

            Handles.color = new Color(c.r, c.g, c.b, isSelected ? 0.24f : 0.11f);
            Handles.DrawSolidDisc(center3, Vector3.forward, radiusPx);

            Handles.color = isSelected
                ? (invalid ? ErrorColor : Color.white)
                : new Color(c.r, c.g, c.b, 0.85f);
            DrawWireCircle2D(center3, radiusPx, isSelected ? 2.4f : 1.4f);

            if (isSelected && !invalid)
            {
                Handles.color = c;
                DrawWireCircle2D(center3, radiusPx - 2f, 1.4f);
            }

            Handles.color = new Color(0.05f, 0.07f, 0.10f, 0.88f);
            Handles.DrawSolidDisc(center3, Vector3.forward, isSelected ? 11.5f : 9.5f);
            Handles.color = isSelected ? (invalid ? ErrorColor : Color.white) : c;
            DrawWireCircle2D(center3, isSelected ? 11.5f : 9.5f, isSelected ? 2.0f : 1.3f);

            string text = invalid ? $"{code}!" : code;
            GUI.Label(new Rect(pt.x - 18f, pt.y - 8f, 36f, 16f), text, mapTagStyle);
        }

        static void DrawWireCircle2D(Vector3 center, float radius, float thickness)
        {
            const int segs = 40;
            var pts = new Vector3[segs + 1];
            float step = Mathf.PI * 2f / segs;
            for (int i = 0; i <= segs; i++)
            {
                float a = i * step;
                pts[i] = new Vector3(center.x + Mathf.Cos(a) * radius, center.y + Mathf.Sin(a) * radius, 0f);
            }
            Handles.DrawAAPolyLine(thickness, pts);
        }

        void HandleTacticalMapInput(Rect mapRect, Rect mapBounds)
        {
            var e = Event.current;
            bool inside = mapRect.Contains(e.mousePosition);

            if (inside && (e.type == EventType.MouseMove || e.type == EventType.MouseDrag))
            {
                hasHoverSim = true;
                hoverSimPos = MapLocalToSim(e.mousePosition - mapRect.position, mapBounds, mapRect.size);
                Repaint();
            }
            else if (e.type == EventType.MouseLeaveWindow)
            {
                hasHoverSim = false;
            }

            if (e.type == EventType.MouseDown && inside && e.button == 0)
            {
                int hit = PickMapSlot(e.mousePosition - mapRect.position, mapRect.size, mapBounds);
                if (hit != int.MinValue)
                {
                    if (hit >= 0) SelectSlot(hit);
                    if (e.clickCount >= 2)
                    {
                        Vector2 focusPos = hit < 0 ? metadata.CaptureZoneCenter : metadata.CaptureZonePositions[hit];
                        FrameSimPointInScene(focusPos);
                        draggingMapSlot = int.MinValue;
                    }
                    else
                    {
                        Undo.IncrementCurrentGroup();
                        dragUndoGroup = Undo.GetCurrentGroup();
                        draggingMapSlot = hit;
                    }
                    e.Use();
                }
            }
            else if (e.type == EventType.MouseDown && inside && e.button == 1)
            {
                Vector2 clickSim = MapLocalToSim(e.mousePosition - mapRect.position, mapBounds, mapRect.size);
                ShowMapContextMenu(clickSim);
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && draggingMapSlot != int.MinValue && e.button == 0)
            {
                Vector2 rawSim = MapLocalToSim(e.mousePosition - mapRect.position, mapBounds, mapRect.size);
                Vector2 snapped = ApplySnapping(rawSim);
                if (draggingMapSlot < 0)
                    SetOverridePosition(snapped, "Move Override Capture Zone");
                else
                    SetSlotPosition(draggingMapSlot, snapped, "Move Capture Zone");
                e.Use();
            }
            else if (e.rawType == EventType.MouseUp && draggingMapSlot != int.MinValue)
            {
                if (dragUndoGroup >= 0)
                    Undo.CollapseUndoOperations(dragUndoGroup);
                draggingMapSlot = int.MinValue;
                dragUndoGroup = -1;
                MarkMetricsDirty();
                Repaint();
                SceneView.RepaintAll();
            }
        }

        int PickMapSlot(Vector2 localPos, Vector2 viewSize, Rect mapBounds)
        {
            if (metadata.OverrideCaptureZone)
            {
                var p = SimToMapLocal(metadata.CaptureZoneCenter, mapBounds, viewSize);
                float radiusPx = Mathf.Max(18f, (RoundState.DefaultZoneRadius / mapBounds.width) * viewSize.x);
                return Vector2.Distance(localPos, p) <= radiusPx ? -1 : int.MinValue;
            }

            if (!HasValidSlotArray()) return int.MinValue;

            // Pass 1: center handle hit (18 px).
            int bestCenter = int.MinValue;
            float bestDist = 18f;
            for (int i = 0; i < RoundState.ZoneSlotCount; i++)
            {
                if (!IsSlotVisibleByFilter(i)) continue;
                var p = SimToMapLocal(metadata.CaptureZonePositions[i], mapBounds, viewSize);
                float d = Vector2.Distance(localPos, p);
                if (d < bestDist || (i == selectedSlot && d <= 18f && bestCenter == int.MinValue))
                {
                    bestDist = d;
                    bestCenter = i;
                }
            }
            if (bestCenter != int.MinValue) return bestCenter;

            // Pass 2: anywhere inside a zone circle (pick nearest center).
            float zoneRadiusPx = Mathf.Max(14f, (RoundState.DefaultZoneRadius / mapBounds.width) * viewSize.x);
            int bestCircle = int.MinValue;
            float bestCircleDist = zoneRadiusPx;
            for (int i = 0; i < RoundState.ZoneSlotCount; i++)
            {
                if (!IsSlotVisibleByFilter(i)) continue;
                var p = SimToMapLocal(metadata.CaptureZonePositions[i], mapBounds, viewSize);
                float d = Vector2.Distance(localPos, p);
                if (d <= bestCircleDist)
                {
                    bestCircleDist = d;
                    bestCircle = i;
                }
            }
            return bestCircle;
        }

        void ShowMapContextMenu(Vector2 clickSim)
        {
            var menu = new GenericMenu();
            string targetName = metadata.OverrideCaptureZone ? "Override-зону" : SlotTitle(selectedSlot);
            menu.AddItem(new GUIContent($"Переместить {targetName} сюда"), false, () =>
            {
                Vector2 snapped = ApplySnapping(clickSim);
                if (metadata.OverrideCaptureZone)
                    SetOverridePosition(snapped, "Move Override Capture Zone");
                else
                    SetSlotPosition(selectedSlot, snapped, "Move Capture Zone");
            });
            menu.AddItem(new GUIContent("Навести камеру Scene View сюда"), false, () => FrameSimPointInScene(clickSim));
            if (nav.IsLoaded)
            {
                menu.AddItem(new GUIContent($"Привязать {targetName} к ближайшей проходимой клетке"), false, () =>
                {
                    Vector2 snapped = ApplySnapping(clickSim, forceNavSnap: true);
                    if (metadata.OverrideCaptureZone)
                        SetOverridePosition(snapped, "Snap Override Capture Zone");
                    else
                        SetSlotPosition(selectedSlot, snapped, "Snap Capture Zone");
                });
            }
            menu.ShowAsContext();
        }

        void DrawTacticalMapStatusLine()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (hasHoverSim)
                {
                    string walkText = !nav.IsLoaded
                        ? ""
                        : nav.IsTraversableInZone(hoverSimPos.x, hoverSimPos.y, MapNavGrid.ZoneArena)
                            ? " · Проходимо"
                            : " · Непроходимо";
                    float z = nav.IsLoaded ? nav.GroundHeight(hoverSimPos.x, hoverSimPos.y) : 0f;
                    GUILayout.Label($"Курсор: ({hoverSimPos.x:0}, {hoverSimPos.y:0})  Z {z:0} u{walkText}", subLabelStyle);
                }
                else
                {
                    GUILayout.Label("ЛКМ — перетащить · 2×ЛКМ — камера Scene · ПКМ — меню точки", subLabelStyle);
                }
            }
        }

        static Vector2 SimToMapLocal(Vector2 simPos, Rect mapBounds, Vector2 viewSize)
        {
            float sx = (simPos.x - mapBounds.xMin) / mapBounds.width;
            float sy = (simPos.y - mapBounds.yMin) / mapBounds.height;
            return new Vector2(sx * viewSize.x, (1f - sy) * viewSize.y);
        }

        static Vector2 MapLocalToSim(Vector2 localPos, Rect mapBounds, Vector2 viewSize)
        {
            float sx = Mathf.Clamp01(localPos.x / Mathf.Max(1f, viewSize.x));
            float sy = Mathf.Clamp01(localPos.y / Mathf.Max(1f, viewSize.y));
            return new Vector2(
                mapBounds.xMin + sx * mapBounds.width,
                mapBounds.yMin + (1f - sy) * mapBounds.height);
        }
    }
}
