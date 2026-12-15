using System.Collections.Generic;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class GameHud
    {
        struct PlacementLinkOverlay
        {
            public System.Numerics.Vector2 Center;
            public float Radius;
            public Color Color;
            public float Width;
            public bool Dashed;
            public bool DrawConnector;
        }

        const float NearClipMinCamZ = 0.65f;

        bool hasOuterCursorRing;
        System.Numerics.Vector2 outerCursorRingOrigin;
        float outerCursorRingRadius;
        Color outerCursorRingColor;

        bool hasInnerRangeCircle;
        System.Numerics.Vector2 innerRangeCircleOrigin;
        float innerRangeCircleRadius;
        Color innerRangeCircleColor;

        bool hasAimCone;
        System.Numerics.Vector2 aimConeOrigin;
        System.Numerics.Vector2 aimConeDirection;
        float aimConeRadius;
        float aimConeAngleDeg;
        Color aimConeColor;

        bool hasVectorFan;
        System.Numerics.Vector2 vectorFanOrigin;
        System.Numerics.Vector2 vectorFanDirection;
        int vectorFanRayCount;
        float vectorFanSpreadDeg;
        float vectorFanLength;
        Color vectorFanColor;

        readonly List<PlacementLinkOverlay> placementLinkCircles = new List<PlacementLinkOverlay>(8);
        bool hasPlacementLinkCandidate;
        System.Numerics.Vector2 placementLinkCandidate;

        internal void ShowOuterCursorRing(System.Numerics.Vector2 origin, float radius, Color color)
        {
            hasOuterCursorRing = radius > 0f;
            outerCursorRingOrigin = origin;
            outerCursorRingRadius = radius;
            outerCursorRingColor = color;
        }

        internal void ClearOuterCursorRing() => hasOuterCursorRing = false;

        internal void ShowInnerRangeCircle(System.Numerics.Vector2 origin, float radius, Color color)
        {
            hasInnerRangeCircle = radius > 0f;
            innerRangeCircleOrigin = origin;
            innerRangeCircleRadius = radius;
            innerRangeCircleColor = color;
        }

        internal void ClearInnerRangeCircle() => hasInnerRangeCircle = false;

        internal void ShowAimCone(System.Numerics.Vector2 origin, System.Numerics.Vector2 direction, float radius, float angleDeg, Color color)
        {
            hasAimCone = radius > 0f && angleDeg > 1f;
            aimConeOrigin = origin;
            aimConeDirection = direction.LengthSquared() > 1e-6f
                ? System.Numerics.Vector2.Normalize(direction)
                : new System.Numerics.Vector2(1f, 0f);
            aimConeRadius = radius;
            aimConeAngleDeg = Mathf.Clamp(angleDeg, 10f, 360f);
            aimConeColor = color;
        }

        internal void ClearAimCone() => hasAimCone = false;

        internal void ShowVectorFanPreview(System.Numerics.Vector2 origin, System.Numerics.Vector2 direction,
            int rayCount, float spreadDeg, float length, Color color)
        {
            hasVectorFan = rayCount > 0 && length > 1f && spreadDeg > 1f;
            vectorFanOrigin = origin;
            vectorFanDirection = direction.LengthSquared() > 1e-6f
                ? System.Numerics.Vector2.Normalize(direction)
                : new System.Numerics.Vector2(1f, 0f);
            vectorFanRayCount = Mathf.Clamp(rayCount, 1, 16);
            vectorFanSpreadDeg = Mathf.Clamp(spreadDeg, 5f, 360f);
            vectorFanLength = length;
            vectorFanColor = color;
        }

        internal void ClearVectorFanPreview() => hasVectorFan = false;

        internal void ClearPlacementLinkCircles()
        {
            placementLinkCircles.Clear();
            hasPlacementLinkCandidate = false;
        }

        internal void SetPlacementLinkCandidate(System.Numerics.Vector2 candidate)
        {
            placementLinkCandidate = candidate;
            hasPlacementLinkCandidate = true;
        }

        internal void AddPlacementLinkCircle(System.Numerics.Vector2 center, float radius, Color color, float width, bool dashed, bool drawConnector = false)
        {
            if (radius <= 0f) return;
            placementLinkCircles.Add(new PlacementLinkOverlay
            {
                Center = center,
                Radius = radius,
                Color = color,
                Width = width,
                Dashed = dashed,
                DrawConnector = drawConnector,
            });
        }

        void ProjectExtraAimOverlays(Camera cam)
        {
            for (int i = 0; i < placementLinkCircles.Count; i++)
            {
                var c = placementLinkCircles[i];
                if (c.Dashed)
                {
                    int dashes = Mathf.Clamp(Mathf.RoundToInt(c.Radius / 28f), 16, 72);
                    ProjectNearClippedDashedCircle(cam, c.Center, c.Radius, dashes, c.Color, c.Width);
                }
                else
                {
                    int segs = Mathf.Clamp(Mathf.RoundToInt(c.Radius / 18f), 32, 120);
                    ProjectNearClippedCircle(cam, c.Center, c.Radius, segs, c.Color, c.Width);
                }

                if (c.DrawConnector && hasPlacementLinkCandidate)
                {
                    var lineCol = new Color(c.Color.r, c.Color.g, c.Color.b, c.Color.a * 0.52f);
                    ProjectNearClippedDashedSegment(cam, placementLinkCandidate, c.Center, lineCol, 1.55f);
                }
            }

            if (hasInnerRangeCircle && innerRangeCircleRadius > 0f)
                ProjectClippedDashedCircleInto(cam, innerRangeCircleOrigin, innerRangeCircleRadius, 28, innerRangeCircleColor, 1.9f, projectedZoneArcs, projectedZonePoints);

            if (hasOuterCursorRing && outerCursorRingRadius > 0f)
                ProjectClippedDashedCircleInto(cam, outerCursorRingOrigin, outerCursorRingRadius, 36, outerCursorRingColor, 2.0f, projectedZoneArcs, projectedZonePoints);

            if (hasAimCone && aimConeRadius > 0f && aimConeAngleDeg > 1f)
                ProjectClippedConeInto(cam, aimConeOrigin, aimConeDirection, aimConeRadius, aimConeAngleDeg, aimConeColor, 2.4f);

            if (hasVectorFan && vectorFanLength > 1f && vectorFanRayCount > 0)
            {
                var arcColor = new Color(vectorFanColor.r, vectorFanColor.g, vectorFanColor.b, vectorFanColor.a * 0.72f);
                ProjectClippedConeInto(cam, vectorFanOrigin, vectorFanDirection, vectorFanLength, vectorFanSpreadDeg, arcColor, 2.0f);
                float centerRad = Mathf.Atan2(vectorFanDirection.Y, vectorFanDirection.X);
                float halfRad = vectorFanSpreadDeg * 0.5f * Mathf.Deg2Rad;
                var rayColor = new Color(vectorFanColor.r, vectorFanColor.g, vectorFanColor.b, vectorFanColor.a * 0.92f);
                for (int i = 0; i < vectorFanRayCount; i++)
                {
                    float t = vectorFanRayCount > 1 ? (float)i / (vectorFanRayCount - 1) : 0.5f;
                    float ang = centerRad - halfRad + 2f * halfRad * t;
                    var endPt = vectorFanOrigin + new System.Numerics.Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * vectorFanLength;
                    ProjectClippedSegment(cam, vectorFanOrigin, endPt, 6, rayColor, 1.85f);
                }
            }
        }

        void ProjectClippedConeInto(Camera cam, System.Numerics.Vector2 origin, System.Numerics.Vector2 direction,
            float radius, float angleDeg, Color color, float width)
        {
            float clampedAngle = Mathf.Clamp(angleDeg, 10f, 360f);
            float centerRad = Mathf.Atan2(direction.Y, direction.X);
            float halfRad = clampedAngle * 0.5f * Mathf.Deg2Rad;
            float startRad = centerRad - halfRad;
            float endRad = centerRad + halfRad;
            int segs = Mathf.Clamp(Mathf.CeilToInt(clampedAngle / 360f * 48f), 10, 48);
            float step = (endRad - startRad) / segs;

            int arcStart = -1;
            int arcCount = 0;
            for (int i = 0; i <= segs; i++)
            {
                float a = startRad + i * step;
                var simPt = origin + new System.Numerics.Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                if (TryProjectPoint(cam, WorldScale.ToWorld(simPt) + Vector3.up * 0.03f, out var pt))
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

            if (clampedAngle < 359f)
            {
                var leftEnd = origin + new System.Numerics.Vector2(Mathf.Cos(startRad), Mathf.Sin(startRad)) * radius;
                var rightEnd = origin + new System.Numerics.Vector2(Mathf.Cos(endRad), Mathf.Sin(endRad)) * radius;
                var edgeColor = new Color(color.r, color.g, color.b, color.a * 0.85f);
                ProjectClippedSegment(cam, origin, leftEnd, 6, edgeColor, width * 0.85f);
                ProjectClippedSegment(cam, origin, rightEnd, 6, edgeColor, width * 0.85f);
            }
        }

        bool TryProjectNearClippedSegment(Camera cam, Vector3 camPos, Vector3 camFwd, Vector3 worldA, Vector3 worldB, out Vector2 ptA, out Vector2 ptB)
        {
            ptA = default;
            ptB = default;
            float zA = Vector3.Dot(worldA - camPos, camFwd);
            float zB = Vector3.Dot(worldB - camPos, camFwd);
            if (zA < NearClipMinCamZ && zB < NearClipMinCamZ)
                return false;
            if (zA < NearClipMinCamZ)
                worldA = Vector3.Lerp(worldA, worldB, (NearClipMinCamZ - zA) / (zB - zA));
            else if (zB < NearClipMinCamZ)
                worldB = Vector3.Lerp(worldB, worldA, (NearClipMinCamZ - zB) / (zA - zB));
            return TryProjectPoint(cam, worldA, out ptA) && TryProjectPoint(cam, worldB, out ptB);
        }

        void ProjectNearClippedCircle(Camera cam, System.Numerics.Vector2 origin, float radius, int segments, Color color, float width)
        {
            if (radius <= 0f || segments < 8) return;
            var camTr = cam.transform;
            Vector3 camPos = camTr.position;
            Vector3 camFwd = camTr.forward;
            float step = Mathf.PI * 2f / segments;

            Vector3 worldPrev = WorldScale.ToWorld(origin + new System.Numerics.Vector2(radius, 0f)) + Vector3.up * 0.05f;
            float zPrev = Vector3.Dot(worldPrev - camPos, camFwd);
            int arcStart = -1;
            int arcCount = 0;

            for (int i = 1; i <= segments; i++)
            {
                float a = i == segments ? 0f : i * step;
                var simCur = origin + new System.Numerics.Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                Vector3 worldCur = WorldScale.ToWorld(simCur) + Vector3.up * 0.05f;
                float zCur = Vector3.Dot(worldCur - camPos, camFwd);

                if (zPrev >= NearClipMinCamZ && zCur >= NearClipMinCamZ)
                {
                    if (arcStart < 0 && TryProjectPoint(cam, worldPrev, out var ptPrev))
                    {
                        arcStart = projectedZonePoints.Count;
                        projectedZonePoints.Add(ptPrev);
                        arcCount = 1;
                    }
                    if (arcStart >= 0 && TryProjectPoint(cam, worldCur, out var ptCur))
                    {
                        projectedZonePoints.Add(ptCur);
                        arcCount++;
                    }
                }
                else if (zPrev >= NearClipMinCamZ && zCur < NearClipMinCamZ)
                {
                    float t = (NearClipMinCamZ - zPrev) / (zCur - zPrev);
                    Vector3 clip = Vector3.Lerp(worldPrev, worldCur, t);
                    if (arcStart < 0 && TryProjectPoint(cam, worldPrev, out var ptPrev))
                    {
                        arcStart = projectedZonePoints.Count;
                        projectedZonePoints.Add(ptPrev);
                        arcCount = 1;
                    }
                    if (arcStart >= 0 && TryProjectPoint(cam, clip, out var ptClip))
                    {
                        projectedZonePoints.Add(ptClip);
                        arcCount++;
                    }
                    if (arcCount >= 2)
                        projectedZoneArcs.Add(new ProjectedArc { StartIndex = arcStart, PointCount = arcCount, Color = color, Width = width });
                    arcStart = -1;
                    arcCount = 0;
                }
                else if (zPrev < NearClipMinCamZ && zCur >= NearClipMinCamZ)
                {
                    if (arcCount >= 2)
                        projectedZoneArcs.Add(new ProjectedArc { StartIndex = arcStart, PointCount = arcCount, Color = color, Width = width });
                    arcStart = -1;
                    arcCount = 0;

                    float t = (NearClipMinCamZ - zPrev) / (zCur - zPrev);
                    Vector3 clip = Vector3.Lerp(worldPrev, worldCur, t);
                    if (TryProjectPoint(cam, clip, out var ptClip) && TryProjectPoint(cam, worldCur, out var ptCur))
                    {
                        arcStart = projectedZonePoints.Count;
                        projectedZonePoints.Add(ptClip);
                        projectedZonePoints.Add(ptCur);
                        arcCount = 2;
                    }
                }

                worldPrev = worldCur;
                zPrev = zCur;
            }

            if (arcCount >= 2)
                projectedZoneArcs.Add(new ProjectedArc { StartIndex = arcStart, PointCount = arcCount, Color = color, Width = width });
        }

        void ProjectNearClippedDashedCircle(Camera cam, System.Numerics.Vector2 origin, float radius, int dashes, Color color, float width)
        {
            if (radius <= 0f || dashes < 4) return;
            var camTr = cam.transform;
            Vector3 camPos = camTr.position;
            Vector3 camFwd = camTr.forward;
            float pitch = Mathf.PI * 2f / dashes;
            float dashSpan = pitch * 0.56f;

            for (int d = 0; d < dashes; d++)
            {
                float a0 = d * pitch;
                float a1 = a0 + dashSpan * 0.5f;
                float a2 = a0 + dashSpan;
                Vector3 w0 = WorldScale.ToWorld(origin + new System.Numerics.Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * radius) + Vector3.up * 0.05f;
                Vector3 w1 = WorldScale.ToWorld(origin + new System.Numerics.Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * radius) + Vector3.up * 0.05f;
                Vector3 w2 = WorldScale.ToWorld(origin + new System.Numerics.Vector2(Mathf.Cos(a2), Mathf.Sin(a2)) * radius) + Vector3.up * 0.05f;

                bool ok01 = TryProjectNearClippedSegment(cam, camPos, camFwd, w0, w1, out var p0, out var p1a);
                bool ok12 = TryProjectNearClippedSegment(cam, camPos, camFwd, w1, w2, out var p1b, out var p2);
                if (ok01 && ok12 && (p1a - p1b).sqrMagnitude < 4f)
                {
                    int start = projectedZonePoints.Count;
                    projectedZonePoints.Add(p0);
                    projectedZonePoints.Add(p1a);
                    projectedZonePoints.Add(p2);
                    projectedZoneArcs.Add(new ProjectedArc { StartIndex = start, PointCount = 3, Color = color, Width = width });
                }
                else
                {
                    if (ok01)
                    {
                        int start = projectedZonePoints.Count;
                        projectedZonePoints.Add(p0);
                        projectedZonePoints.Add(p1a);
                        projectedZoneArcs.Add(new ProjectedArc { StartIndex = start, PointCount = 2, Color = color, Width = width });
                    }
                    if (ok12)
                    {
                        int start = projectedZonePoints.Count;
                        projectedZonePoints.Add(p1b);
                        projectedZonePoints.Add(p2);
                        projectedZoneArcs.Add(new ProjectedArc { StartIndex = start, PointCount = 2, Color = color, Width = width });
                    }
                }
            }
        }

        void ProjectNearClippedDashedSegment(Camera cam, System.Numerics.Vector2 from, System.Numerics.Vector2 to, Color color, float width)
        {
            var delta = to - from;
            float dist = delta.Length();
            if (dist < 130f) return;
            var dir = delta / dist;
            var camTr = cam.transform;
            Vector3 camPos = camTr.position;
            Vector3 camFwd = camTr.forward;

            float span = dist - 110f;
            int dashes = Mathf.Clamp(Mathf.RoundToInt(span / 135f), 2, 18);
            float pitch = span / dashes;
            float dashLen = pitch * 0.52f;

            for (int i = 0; i < dashes; i++)
            {
                float d0 = 55f + i * pitch;
                float d1 = d0 + dashLen;
                Vector3 w0 = WorldScale.ToWorld(from + dir * d0) + Vector3.up * 0.06f;
                Vector3 w1 = WorldScale.ToWorld(from + dir * d1) + Vector3.up * 0.06f;
                if (TryProjectNearClippedSegment(cam, camPos, camFwd, w0, w1, out var p0, out var p1))
                {
                    int start = projectedZonePoints.Count;
                    projectedZonePoints.Add(p0);
                    projectedZonePoints.Add(p1);
                    projectedZoneArcs.Add(new ProjectedArc { StartIndex = start, PointCount = 2, Color = color, Width = width });
                }
            }
        }
    }
}
