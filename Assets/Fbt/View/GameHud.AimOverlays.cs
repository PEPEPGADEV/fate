using UnityEngine;

namespace Fbt.View
{
    public sealed partial class GameHud
    {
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

        void ProjectExtraAimOverlays(Camera cam)
        {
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
    }
}
