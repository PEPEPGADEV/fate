using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public sealed partial class GameHud
    {
        bool TryProjectPoint(Camera cam, Vector3 worldPos, out Vector2 localPoint)
        {
            var screen = cam.WorldToScreenPoint(worldPos);
            if (screen.z <= 0f)
            {
                localPoint = default;
                return false;
            }
            var panel = RuntimePanelUtils.ScreenToPanel(worldOverlay.panel, new Vector2(screen.x, Screen.height - screen.y));
            localPoint = worldOverlay.WorldToLocal(panel);
            return true;
        }

        void ProjectWorldOverlays(Simulation world, Simulation remote, Unit own)
        {
            if (worldOverlay?.panel == null) return;
            var cam = Camera.main;
            projectedRoutePoints.Clear();
            projectedCirclePoints.Clear();
            projectedCursorPoints.Clear();
            projectedHoverPoints.Clear();
            projectedChevrons.Clear();
            projectedArcs.Clear();
            projectedArcPoints.Clear();
            projectedZoneArcs.Clear();
            projectedZonePoints.Clear();

            if (cam != null && !LobbyBlocking)
            {
                if (world != null && world.Rounds.Enabled)
                {
                    if (world.Rounds.HasCaptureZone)
                    {
                        int ownTeam = own?.Team ?? 0;
                        float ownProg = world.Rounds.ZoneProgressOf(ownTeam);
                        float enemyProg = world.Rounds.ZoneProgressOf(1 - ownTeam);
                        var zoneColor = world.Rounds.ZoneContested
                            ? new Color(0.98f, 0.84f, 0.28f, 0.72f)
                            : ownProg > enemyProg + 0.01f
                                ? new Color(0.42f, 0.80f, 1f, 0.62f)
                                : enemyProg > ownProg + 0.01f
                                    ? new Color(0.98f, 0.42f, 0.38f, 0.62f)
                                    : new Color(0.86f, 0.82f, 0.68f, 0.44f);
                        ProjectClippedCircle(cam, world.Rounds.ZoneCenter, world.Rounds.ZoneRadius, 64, zoneColor, 2.4f);
                    }
                    if (world.Rounds.HasSecretShop)
                    {
                        ProjectClippedCircle(cam, world.Rounds.SecretShopPosition, RoundState.SecretShopRadius, 48,
                            new Color(0.98f, 0.80f, 0.30f, 0.50f), 2.0f);
                    }
                }
                if (world != null && own != null)
                {
                    for (int i = 0; i < world.Units.Count; i++)
                    {
                        var u = world.Units[i];
                        if (u.Kind != UnitKind.Ward || !u.IsAlive || u.Team != own.Team) continue;
                        var wm = WardModifier.Of(u);
                        if (wm != null && wm.TrueSightRadius > 0f)
                            ProjectClippedCircle(cam, u.Position, wm.TrueSightRadius, 48,
                                new Color(0.32f, 0.82f, 1f, 0.42f), 1.6f);
                    }
                }

                if (world != null && views != null)
                    ProjectUnitGroundCues(cam, world, remote, own);

                if (dashRouteSimPoints.Count >= 2)
                {
                    for (int i = 0; i < dashRouteSimPoints.Count; i++)
                    {
                        if (!TryProjectPoint(cam, WorldScale.ToWorld(dashRouteSimPoints[i]), out var pt))
                        {
                            projectedRoutePoints.Clear();
                            break;
                        }
                        projectedRoutePoints.Add(pt);
                    }
                }

                if (hasRangeCircle && rangeCircleRadius > 0f)
                    ProjectCircle(cam, rangeCircleOrigin, rangeCircleRadius, projectedCirclePoints);
                if (hasCursorRing && cursorRingRadius > 0f)
                    ProjectCircle(cam, cursorRingOrigin, cursorRingRadius, projectedCursorPoints);
                if (hasHoverRing && hoverRingRadius > 0f)
                    ProjectCircle(cam, hoverRingOrigin, hoverRingRadius, projectedHoverPoints);
            }

            bool hasOverlay = projectedChevrons.Count > 0
                || projectedArcs.Count > 0
                || projectedZoneArcs.Count > 0
                || projectedRoutePoints.Count >= 2
                || projectedCirclePoints.Count >= 3
                || projectedCursorPoints.Count >= 3
                || projectedHoverPoints.Count >= 3
                || (hasAimReticle && !LobbyBlocking);
            if (hasOverlay || hadProjectedOverlay)
            {
                hadProjectedOverlay = hasOverlay;
                worldOverlay.MarkDirtyRepaint();
            }
        }

        void ProjectClippedCircle(Camera cam, System.Numerics.Vector2 origin, float radius, int segments, Color color, float width)
        {
            if (radius <= 0f || segments < 8) return;
            float step = Mathf.PI * 2f / segments;
            int arcStart = -1;
            int arcCount = 0;
            for (int i = 0; i <= segments; i++)
            {
                float a = i * step;
                var simPt = origin + new System.Numerics.Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                if (TryProjectPoint(cam, WorldScale.ToWorld(simPt), out var pt))
                {
                    if (arcStart < 0) arcStart = projectedZonePoints.Count;
                    projectedZonePoints.Add(pt);
                    arcCount++;
                }
                else
                {
                    if (arcCount >= 2)
                        projectedZoneArcs.Add(new ProjectedArc { StartIndex = arcStart, PointCount = arcCount, Color = color, Width = width });
                    arcStart = -1;
                    arcCount = 0;
                }
            }
            if (arcCount >= 2)
                projectedZoneArcs.Add(new ProjectedArc { StartIndex = arcStart, PointCount = arcCount, Color = color, Width = width });
        }

        void ProjectCircle(Camera cam, System.Numerics.Vector2 origin, float radius, List<Vector2> dest)
        {
            float step = Mathf.PI * 2f / RangeCircleSegments;
            for (int i = 0; i <= RangeCircleSegments; i++)
            {
                float a = i * step;
                var simPt = origin + new System.Numerics.Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                if (!TryProjectPoint(cam, WorldScale.ToWorld(simPt), out var pt))
                {
                    dest.Clear();
                    return;
                }
                dest.Add(pt);
            }
        }

        void ProjectUnitGroundCues(Camera cam, Simulation world, Simulation remote, Unit own)
        {
            for (int i = 0; i < world.Units.Count; i++)
            {
                var predicted = world.Units[i];
                if (predicted == null) continue;
                bool isOwn = own != null && (predicted.Id == own.Id || world.GetHero(predicted)?.Id == own.Id);
                var unit = isOwn ? predicted : (remote?.GetUnit(predicted.Id) ?? predicted);
                if (unit == null || !unit.IsTargetable || unit.IsProtected) continue;
                if (!views.TryGetHudAnchor(unit.Id, out var groundPos, out _)) continue;

                var forward = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
                else forward.Normalize();
                var right = new Vector3(forward.z, 0f, -forward.x);
                var basePos = groundPos + Vector3.up * 0.02f;

                if (TryProjectPoint(cam, basePos + forward * 0.78f, out var tip)
                    && TryProjectPoint(cam, basePos + forward * 0.56f - right * 0.22f, out var wingL)
                    && TryProjectPoint(cam, basePos + forward * 0.56f + right * 0.22f, out var wingR))
                {
                    bool sameTeam = own != null && unit.Team == own.Team;
                    projectedChevrons.Add(new ProjectedChevron
                    {
                        Left = wingL,
                        Tip = tip,
                        Right = wingR,
                        Color = isOwn ? new Color(0.38f, 0.95f, 0.52f, 0.92f)
                            : sameTeam ? new Color(0.42f, 0.78f, 0.98f, 0.9f)
                            : new Color(0.98f, 0.36f, 0.32f, 0.9f),
                    });
                }

                for (int m = 0; m < unit.Modifiers.Count; m++)
                {
                    if (!(unit.Modifiers[m] is DefenseModifier def)) continue;
                    float arcDeg = Mathf.Clamp(def.Angle, 15f, 360f);
                    int segs = Mathf.Clamp(Mathf.CeilToInt(arcDeg / 360f * DefenseArcMaxSegments), 6, DefenseArcMaxSegments);
                    float centerRad = Mathf.Atan2(forward.z, forward.x);
                    float startRad = centerRad - (arcDeg * 0.5f) * Mathf.Deg2Rad;
                    float stepRad = (arcDeg * Mathf.Deg2Rad) / segs;

                    int startIdx = projectedArcPoints.Count;
                    bool valid = true;
                    for (int s = 0; s <= segs; s++)
                    {
                        float a = startRad + s * stepRad;
                        var ptWorld = basePos + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.94f;
                        if (!TryProjectPoint(cam, ptWorld, out var ptLocal))
                        {
                            valid = false;
                            break;
                        }
                        projectedArcPoints.Add(ptLocal);
                    }

                    if (!valid)
                    {
                        projectedArcPoints.RemoveRange(startIdx, projectedArcPoints.Count - startIdx);
                        continue;
                    }

                    bool parry = def.Parry != ParryKind.None;
                    projectedArcs.Add(new ProjectedArc
                    {
                        StartIndex = startIdx,
                        PointCount = segs + 1,
                        Color = parry ? new Color(1f, 0.84f, 0.32f, 0.94f) : new Color(0.36f, 0.8f, 1f, 0.92f),
                        Width = 2.2f + Mathf.Clamp(def.Level, 1, 6) * 0.45f,
                    });
                }
            }
        }

        void DrawWorldOverlay(MeshGenerationContext context)
        {
            var painter = context.painter2D;
            painter.lineJoin = LineJoin.Round;
            painter.lineCap = LineCap.Round;

            for (int i = 0; i < projectedZoneArcs.Count; i++)
            {
                var arc = projectedZoneArcs[i];
                if (arc.PointCount < 2) continue;
                painter.lineWidth = arc.Width;
                painter.strokeColor = arc.Color;
                painter.BeginPath();
                painter.MoveTo(projectedZonePoints[arc.StartIndex]);
                for (int p = 1; p < arc.PointCount; p++)
                    painter.LineTo(projectedZonePoints[arc.StartIndex + p]);
                painter.Stroke();
            }

            for (int i = 0; i < projectedChevrons.Count; i++)
            {
                var c = projectedChevrons[i];
                painter.lineWidth = 2.2f;
                painter.strokeColor = c.Color;
                painter.BeginPath();
                painter.MoveTo(c.Left);
                painter.LineTo(c.Tip);
                painter.LineTo(c.Right);
                painter.Stroke();
            }

            for (int i = 0; i < projectedArcs.Count; i++)
            {
                var arc = projectedArcs[i];
                if (arc.PointCount < 2) continue;
                painter.lineWidth = arc.Width;
                painter.strokeColor = arc.Color;
                painter.BeginPath();
                painter.MoveTo(projectedArcPoints[arc.StartIndex]);
                for (int p = 1; p < arc.PointCount; p++)
                    painter.LineTo(projectedArcPoints[arc.StartIndex + p]);
                painter.Stroke();
            }

            DrawPolyline(painter, projectedHoverPoints, hoverRingColor, 2.0f);
            DrawPolyline(painter, projectedCirclePoints, rangeCircleColor, 1.8f);
            DrawPolyline(painter, projectedCursorPoints, cursorRingColor, 2.0f);
            DrawPolyline(painter, projectedRoutePoints, new Color(1f, 0.82f, 0.28f, 0.88f), 2.6f);

            if (hasAimReticle && worldOverlay?.panel != null && !LobbyBlocking)
            {
                var panel = RuntimePanelUtils.ScreenToPanel(worldOverlay.panel, new Vector2(aimReticleScreen.x, Screen.height - aimReticleScreen.y));
                var center = worldOverlay.WorldToLocal(panel);
                painter.lineWidth = 2.0f;
                painter.strokeColor = new Color(0.95f, 0.82f, 0.45f, 0.92f);
                painter.BeginPath();
                painter.Arc(center, 14f, 0f, 360f);
                painter.Stroke();
            }
        }

        static void DrawPolyline(Painter2D painter, List<Vector2> pts, Color color, float width)
        {
            if (pts.Count < 2) return;
            painter.lineWidth = width;
            painter.lineJoin = LineJoin.Round;
            painter.strokeColor = color;
            painter.BeginPath();
            painter.MoveTo(pts[0]);
            for (int i = 1; i < pts.Count; i++)
                painter.LineTo(pts[i]);
            painter.Stroke();
        }

    }
}
