using System;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Animates the 24 articulated swinging double doors inside <c>ZonesExtra/mansion</c>.
    /// Runs only while the Tohno Mansion zone is active (0 ms cost outside the mansion):
    /// smoothly swings both door leaves wide open away from approaching visible units and gently closes them afterward.
    /// </summary>
    public sealed class TohnoMansionDoorController : MonoBehaviour
    {
        [Serializable]
        public struct DoorBinding
        {
            public Transform LeftPivot;
            public Transform RightPivot;
            public Vector3 WorldCenter;
            public Vector3 PassageAxis;
            public float ClosedYawLeft;
            public float ClosedYawRight;
            public float LeftOpenDir;
            public float TriggerRadius;
        }

        const float MaxOpenDegrees = 88f;
        const float DashTriggerBoost = 2.4f;
        const float FloorHeightTolerance = 1.85f;
        const float HoldOpenSeconds = 1.65f;
        const float OpenSpeed = 14f;
        const float DashOpenSpeed = 28f;
        const float CloseSpeed = 3.6f;

        public static TohnoMansionDoorController Current { get; private set; }

        [SerializeField] DoorBinding[] doors = Array.Empty<DoorBinding>();

        float[] curAngles;
        float[] holdTimers;
        float[] lastPushSigns;

        public void Configure(DoorBinding[] bindings)
        {
            doors = bindings ?? Array.Empty<DoorBinding>();
            EnsureStateArrays();
            ResetDoorsClosed();
        }

        void OnEnable()
        {
            Current = this;
            EnsureStateArrays();
            ResetDoorsClosed();
        }

        void OnDisable()
        {
            if (Current == this) Current = null;
            ResetDoorsClosed();
        }

        void EnsureStateArrays()
        {
            int n = doors != null ? doors.Length : 0;
            if (curAngles == null || curAngles.Length != n)
            {
                curAngles = new float[n];
                holdTimers = new float[n];
                lastPushSigns = new float[n];
            }
        }

        void ResetDoorsClosed()
        {
            if (doors == null) return;
            EnsureStateArrays();
            for (int i = 0; i < doors.Length; i++)
            {
                curAngles[i] = 0f;
                holdTimers[i] = 0f;
                lastPushSigns[i] = 1f;
                ApplyDoorAngle(i, 0f);
            }
        }

        internal static void StepActive(Simulation world, Unit ownUnit, float dt)
        {
            var inst = Current;
            if (inst == null || !inst.isActiveAndEnabled || world == null || inst.doors == null || inst.doors.Length == 0)
                return;
            inst.Step(world, ownUnit, dt);
        }

        void Step(Simulation world, Unit ownUnit, float dt)
        {
            EnsureStateArrays();
            float stepDt = Mathf.Clamp(dt, 0f, 0.08f);
            bool fowActive = FogOfWarView.IsActive;
            int ownTeam = ownUnit != null ? ownUnit.Team : -1;
            var units = world.Units;
            int uCount = units.Count;

            for (int i = 0; i < doors.Length; i++)
            {
                ref readonly var d = ref doors[i];
                float baseR = d.TriggerRadius > 0.5f ? d.TriggerRadius : 4.5f;
                float bestDistSq = float.MaxValue;
                bool triggered = false;
                bool fastApproach = false;
                float pushSign = lastPushSigns[i] != 0f ? lastPushSigns[i] : 1f;

                for (int u = 0; u < uCount; u++)
                {
                    var unit = units[u];
                    if (unit == null || !unit.IsAlive || unit.Kind == UnitKind.Ward) continue;
                    if (unit.Kind == UnitKind.Master && unit.MasterState != MasterState.Active) continue;
                    if (fowActive && ownTeam >= 0 && unit.Team != ownTeam && FogOfWarView.TrySampleSimPointVisible(unit.Position, out bool unitVis, ownTeam) && !unitVis)
                        continue;

                    float ux = unit.Position.X * WorldScale.MetersPerUnit;
                    float uz = unit.Position.Y * WorldScale.MetersPerUnit;
                    float dx = ux - d.WorldCenter.x;
                    float dz = uz - d.WorldCenter.z;
                    bool dashing = unit.Dash != null || unit.Knockback != null;
                    float r = dashing ? baseR + DashTriggerBoost : baseR;
                    float dSq = dx * dx + dz * dz;
                    if (dSq > r * r) continue;

                    float uy = WorldScale.GroundY(ux, uz);
                    if (Mathf.Abs(uy - d.WorldCenter.y) > FloorHeightTolerance) continue;

                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        triggered = true;
                        fastApproach |= dashing;
                        float side = dx * d.PassageAxis.x + dz * d.PassageAxis.z;
                        // Keep existing swing direction once open past halfway so doors never snap backward mid-walkthrough.
                        if (Mathf.Abs(curAngles[i]) < 30f && Mathf.Abs(side) > 0.15f)
                            pushSign = side >= 0f ? -1f : 1f;
                    }
                }

                float targetAngle;
                float speed;
                if (triggered)
                {
                    lastPushSigns[i] = pushSign;
                    holdTimers[i] = HoldOpenSeconds;
                    targetAngle = pushSign * MaxOpenDegrees;
                    speed = fastApproach ? DashOpenSpeed : OpenSpeed;
                }
                else if (holdTimers[i] > 0f)
                {
                    holdTimers[i] = Mathf.Max(0f, holdTimers[i] - stepDt);
                    targetAngle = lastPushSigns[i] * MaxOpenDegrees;
                    speed = OpenSpeed;
                }
                else
                {
                    targetAngle = 0f;
                    speed = CloseSpeed;
                }

                float prev = curAngles[i];
                float next = Mathf.Lerp(prev, targetAngle, 1f - Mathf.Exp(-speed * stepDt));
                if (Mathf.Abs(next - targetAngle) < 0.08f) next = targetAngle;
                if (Mathf.Abs(next - prev) > 0.01f)
                {
                    curAngles[i] = next;
                    ApplyDoorAngle(i, next);
                }
            }
        }

        void ApplyDoorAngle(int index, float angleDeg)
        {
            ref readonly var d = ref doors[index];
            float dir = d.LeftOpenDir >= 0f ? 1f : -1f;
            if (d.LeftPivot != null)
                d.LeftPivot.localRotation = Quaternion.Euler(0f, d.ClosedYawLeft + angleDeg * dir, 0f);
            if (d.RightPivot != null)
                d.RightPivot.localRotation = Quaternion.Euler(0f, d.ClosedYawRight - angleDeg * dir, 0f);
        }
    }
}
