using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    internal sealed partial class FirstPersonAimOverlay
    {
        static readonly Color LockInRangeOuterCol = new Color(1.00f, 0.302f, 0.180f, 0.96f); // #FF4D2E
        static readonly Color LockInRangeInnerCol = new Color(1.00f, 0.753f, 0.220f, 0.96f); // #FFC038
        static readonly Color LockInRangeBaseInnerCol = new Color(1.00f, 0.753f, 0.220f, 0.40f);
        static readonly Color LockInRangeOutlineCol = new Color(0.03f, 0.03f, 0.06f, 0.88f);
        static readonly Color LockOutRangeCol = new Color(0.54f, 0.84f, 0.98f, 0.84f);
        static readonly Color LockOutRangeTickCol = new Color(0.74f, 0.93f, 1.00f, 0.82f);
        static readonly Color LockOutRangeOutlineCol = new Color(0.02f, 0.04f, 0.07f, 0.76f);

        int lockCircleUnitId = -1;
        bool lockCircleAllowed;
        bool lockCircleInRange;
        bool lockCircleVisible;
        Vector2 lockCircleCenter;
        float lockCircleRadius;
        float lockCircleAnimTime;
        float lockCircleAcquirePop;
        int prevLockUnitId = -1;

        bool drawnLockVisible;
        bool drawnLockInRange;
        Vector2 drawnLockCenter;
        float drawnLockRadius;
        float drawnLockAnimTime;
        float drawnLockPop;

        void ClearTargetLockCircle(bool markDirty)
        {
            bool wasVisible = lockCircleVisible || drawnLockVisible;
            lockCircleUnitId = -1;
            lockCircleAllowed = false;
            lockCircleInRange = false;
            lockCircleVisible = false;
            prevLockUnitId = -1;
            lockCircleAnimTime = 0f;
            lockCircleAcquirePop = 0f;
            if (markDirty && wasVisible)
                reticleLayer?.MarkDirtyRepaint();
        }

        void UpdateTargetLockState(Simulation world, UnitViews views, bool allowed, int lockedTargetId, bool lockedTargetInRange)
        {
            lockCircleAllowed = allowed && lockedTargetId >= 0;
            lockCircleUnitId = lockCircleAllowed ? lockedTargetId : -1;
            lockCircleInRange = lockCircleAllowed && lockedTargetInRange;

            if (!lockCircleAllowed)
            {
                prevLockUnitId = -1;
                lockCircleAnimTime = 0f;
                lockCircleAcquirePop = 0f;
                if (lockCircleVisible || drawnLockVisible)
                {
                    lockCircleVisible = false;
                    reticleLayer.MarkDirtyRepaint();
                }
                return;
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (lockedTargetId != prevLockUnitId)
            {
                prevLockUnitId = lockedTargetId;
                lockCircleAnimTime = 0f;
                lockCircleAcquirePop = 1f;
            }
            else
            {
                lockCircleAnimTime += dt;
                if (lockCircleAcquirePop > 0f)
                    lockCircleAcquirePop = Mathf.Max(0f, lockCircleAcquirePop - dt * 8.5f);
            }

            ProjectTargetLockCircle(world, views);
        }

        /// <summary>
        /// Re-projects the on-enemy target-lock circle in <see cref="GameHud"/> LateUpdate after
        /// <see cref="FollowCamera"/> has applied the current frame's first-person mouse look.
        /// </summary>
        public void RefreshTargetLockProjection(Simulation world, UnitViews views)
        {
            if (!visible || showingComboChrome || !lockCircleAllowed || lockCircleUnitId < 0)
                return;
            ProjectTargetLockCircle(world, views);
        }

        void ProjectTargetLockCircle(Simulation world, UnitViews views)
        {
            bool nextVisible = false;
            Vector2 nextCenter = default;
            float nextRadius = 0f;

            var cam = HudChrome.MainCamera;
            var target = world != null && lockCircleUnitId >= 0 ? world.GetUnit(lockCircleUnitId) : null;
            if (cam != null && reticleLayer?.panel != null && target != null && target.IsAlive && !target.IsHiddenFromMap
                && TryProjectTargetLockAnchor(reticleLayer, cam, world, views, target, out var localPt, out float camDistM))
            {
                nextVisible = true;
                nextCenter = localPt;
                nextRadius = Mathf.Clamp(220f / Mathf.Max(2f, camDistM), 18f, 44f);
            }

            bool dirty = nextVisible != lockCircleVisible
                || nextVisible != drawnLockVisible
                || (nextVisible && (
                    lockCircleInRange != drawnLockInRange
                    || (nextCenter - drawnLockCenter).sqrMagnitude > 0.25f
                    || Mathf.Abs(nextRadius - drawnLockRadius) > 0.30f
                    || Mathf.Abs(lockCircleAcquirePop - drawnLockPop) > 0.015f
                    || (lockCircleInRange && Mathf.Abs(lockCircleAnimTime - drawnLockAnimTime) > 0.014f)));

            lockCircleVisible = nextVisible;
            lockCircleCenter = nextCenter;
            lockCircleRadius = nextRadius;

            if (dirty)
                reticleLayer.MarkDirtyRepaint();
        }

        static bool TryProjectTargetLockAnchor(
            VisualElement layer, Camera cam, Simulation world, UnitViews views, Unit target,
            out Vector2 localPt, out float camDistM)
        {
            localPt = default;
            camDistM = 0f;
            var rect = layer.contentRect;
            if (rect.width <= 1f || rect.height <= 1f) return false;

            float headM = target.Kind == UnitKind.Master && target.MasterIsLenCat
                ? 0.90f
                : Mathf.Max(1.15f, Loadouts.HeadHeight(target.Loadout) * WorldScale.MetersPerUnit);
            float torsoOffsetM = target.Kind == UnitKind.Master && target.MasterIsLenCat
                ? 0.45f
                : Mathf.Max(0.65f, headM * 0.55f);

            Vector3 basePos;
            if (views != null && views.Drawn(target.Id, out _) is Transform tr && tr != null && tr.gameObject.activeSelf)
            {
                basePos = tr.position;
            }
            else
            {
                float unitHeightM = world != null ? world.UnitHeight(target) * WorldScale.MetersPerUnit : 0f;
                basePos = WorldScale.ToWorld(target.Position) + Vector3.up * unitHeightM;
            }

            var camPos = cam.transform.position;
            var camFwd = cam.transform.forward;
            if (TryAcceptLockAnchor(layer, cam, camPos, camFwd, rect, basePos + Vector3.up * torsoOffsetM, out localPt, out camDistM))
                return true;
            if (TryAcceptLockAnchor(layer, cam, camPos, camFwd, rect, basePos + Vector3.up * headM, out localPt, out camDistM))
                return true;
            return TryAcceptLockAnchor(layer, cam, camPos, camFwd, rect, basePos + Vector3.up * 0.25f, out localPt, out camDistM);
        }

        static bool TryAcceptLockAnchor(
            VisualElement layer, Camera cam, Vector3 camPos, Vector3 camFwd, Rect rect, Vector3 worldPos,
            out Vector2 localPt, out float camDistM)
        {
            localPt = default;
            camDistM = 0f;
            Vector3 toTarget = worldPos - camPos;
            if (Vector3.Dot(toTarget, camFwd) <= 0.1f) return false;
            if (!HudChrome.TryWorldToLocal(layer, cam, worldPos, out var pt)) return false;
            float distM = toTarget.magnitude;
            float radius = Mathf.Clamp(220f / Mathf.Max(2f, distM), 18f, 44f);
            float margin = radius + 24f;
            if (pt.x < -margin || pt.x > rect.width + margin || pt.y < -margin || pt.y > rect.height + margin)
                return false;
            localPt = pt;
            camDistM = distM;
            return true;
        }

        void DrawTargetLockCircle(Painter2D p)
        {
            drawnLockVisible = lockCircleVisible;
            drawnLockInRange = lockCircleInRange;
            drawnLockCenter = lockCircleCenter;
            drawnLockRadius = lockCircleRadius;
            drawnLockAnimTime = lockCircleAnimTime;
            drawnLockPop = lockCircleAcquirePop;

            if (!lockCircleVisible || lockCircleRadius <= 1f) return;

            var c = lockCircleCenter;
            if (lockCircleInRange)
            {
                float popScale = 1f + lockCircleAcquirePop * lockCircleAcquirePop * 0.26f;
                float pulse = Mathf.Sin(lockCircleAnimTime * 7.5f);
                float r = (lockCircleRadius + pulse * 1.15f) * popScale;
                float innerR = Mathf.Max(8f, r - 4.4f);
                float spinDeg = (lockCircleAnimTime * 76f) % 360f;
                float tickOut = r + 4.4f;
                float tickIn = Mathf.Max(4f, r - 6.8f);

                // Dark backing outline for outer ring + cardinal inward ticks.
                p.lineWidth = 4.6f;
                p.strokeColor = LockInRangeOutlineCol;
                p.BeginPath();
                p.Arc(c, r, 0f, 360f);
                p.Stroke();

                p.lineWidth = 4.0f;
                DrawCardinalTicks(p, c, tickIn - 0.8f, tickOut + 0.8f);

                // Vivid orange-red outer ring (#FF4D2E).
                p.lineWidth = 2.2f;
                p.strokeColor = LockInRangeOuterCol;
                p.BeginPath();
                p.Arc(c, r, 0f, 360f);
                p.Stroke();

                // Soft continuous golden-amber inner ring + rotating bright #FFC038 highlight arcs.
                p.lineWidth = 1.15f;
                p.strokeColor = LockInRangeBaseInnerCol;
                p.BeginPath();
                p.Arc(c, innerR, 0f, 360f);
                p.Stroke();

                float glowAlpha = 0.86f + 0.14f * pulse;
                p.lineWidth = 2.0f;
                p.strokeColor = new Color(LockInRangeInnerCol.r, LockInRangeInnerCol.g, LockInRangeInnerCol.b, glowAlpha);
                const float halfArcSpan = 17f;
                for (int k = 0; k < 4; k++)
                {
                    float mid = spinDeg + k * 90f;
                    p.BeginPath();
                    p.Arc(c, innerR, mid - halfArcSpan, mid + halfArcSpan);
                    p.Stroke();
                }

                // 4 crisp inward cardinal lock ticks (#FFC038).
                p.lineWidth = 2.0f;
                p.strokeColor = LockInRangeInnerCol;
                DrawCardinalTicks(p, c, tickIn, tickOut);
            }
            else
            {
                float popScale = 1f + lockCircleAcquirePop * lockCircleAcquirePop * 0.16f;
                float r = lockCircleRadius * popScale;
                const float halfDash = 11.5f;

                p.lineWidth = 3.6f;
                p.strokeColor = LockOutRangeOutlineCol;
                for (int k = 0; k < 8; k++)
                {
                    float mid = 22.5f + k * 45f;
                    p.BeginPath();
                    p.Arc(c, r, mid - (halfDash + 1.0f), mid + (halfDash + 1.0f));
                    p.Stroke();
                }

                p.lineWidth = 3.2f;
                DrawCardinalTicks(p, c, r - 2.6f, r + 5.2f);

                p.lineWidth = 1.8f;
                p.strokeColor = LockOutRangeCol;
                for (int k = 0; k < 8; k++)
                {
                    float mid = 22.5f + k * 45f;
                    p.BeginPath();
                    p.Arc(c, r, mid - halfDash, mid + halfDash);
                    p.Stroke();
                }

                p.lineWidth = 1.6f;
                p.strokeColor = LockOutRangeTickCol;
                DrawCardinalTicks(p, c, r - 2.0f, r + 4.6f);
            }
        }

        static void DrawCardinalTicks(Painter2D p, Vector2 c, float inner, float outer)
        {
            DrawTick(p, c + new Vector2(0f, -inner), c + new Vector2(0f, -outer));
            DrawTick(p, c + new Vector2(0f,  inner), c + new Vector2(0f,  outer));
            DrawTick(p, c + new Vector2(-inner, 0f), c + new Vector2(-outer, 0f));
            DrawTick(p, c + new Vector2( inner, 0f), c + new Vector2( outer, 0f));
        }
    }
}
