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
        /// <summary>Notified when a real mansion door swings freshly open inside Void Mansion (worldCenter, fastSlam).</summary>
        internal static Action<Vector3, bool> OnVoidDoorOpened;

        [SerializeField] DoorBinding[] doors = Array.Empty<DoorBinding>();

        float[] curAngles;
        float[] holdTimers;
        float[] lastPushSigns;
        float[] slamShudderTimers;
        bool[] wasTriggered;
        float draftClock;

        const float PhantomSlamShudderDuration = 0.42f;
        const float AuthoritativeOpenSpeed = 18f;
        const float AuthoritativeCloseSpeed = 4.4f;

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
            OnVoidDoorOpened = null;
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
                slamShudderTimers = new float[n];
                wasTriggered = new bool[n];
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
                slamShudderTimers[i] = 0f;
                wasTriggered[i] = false;
                ApplyDoorAngle(i, 0f);
            }
        }

        internal static void TriggerPhantomSlamVisual(int doorIndex)
        {
            var inst = Current;
            if (inst == null || !inst.isActiveAndEnabled || inst.doors == null) return;
            inst.EnsureStateArrays();
            if ((uint)doorIndex >= (uint)inst.slamShudderTimers.Length) return;
            inst.slamShudderTimers[doorIndex] = PhantomSlamShudderDuration;
        }

        internal static void StepActive(Simulation world, Unit ownUnit, float dt, bool ownOnly = false)
        {
            var inst = Current;
            if (inst == null || !inst.isActiveAndEnabled || world == null || inst.doors == null || inst.doors.Length == 0)
                return;
            inst.Step(world, ownUnit, dt, ownOnly);
        }

        void Step(Simulation world, Unit ownUnit, float dt, bool ownOnly)
        {
            EnsureStateArrays();
            float stepDt = Mathf.Clamp(dt, 0f, 0.08f);
            draftClock += stepDt;

            if (!ownOnly && world.Rounds.TohnoMansionEvent.Active)
            {
                StepAuthoritativeMansionEvent(world.Rounds.TohnoMansionEvent, stepDt);
                return;
            }

            bool fowActive = FogOfWarView.IsActive;
            int ownTeam = ownUnit != null ? ownUnit.Team : -1;
            var units = world.Units;
            int uCount = units.Count;

            // In Void Mansion mode, let running spectral Nanaya phantoms & guiding Tohno echoes also swing doors open,
            // while Barricaded doors and an active Door Slam Trap slam & lock shut!
            System.Span<VoidPhantomViewState> phantomBuf = stackalloc VoidPhantomViewState[8];
            System.Span<VoidGuideEchoViewState> guideBuf = stackalloc VoidGuideEchoViewState[TohnoVoidTrial.MaxGuideEchoes];
            System.Span<VoidSequenceDoorViewState> seqBuf = stackalloc VoidSequenceDoorViewState[TohnoVoidTrial.MaxSequenceDoors];
            int phantomCount = 0;
            int guideCount = 0;
            uint sealedDoorMask = 0u;
            int slammedTrapDoor = -1;
            bool hasSquash = false;
            System.Numerics.Vector2 squashPos = default;
            if (ownOnly && ownUnit != null)
            {
                var abs = ownUnit.Abilities;
                for (int a = 0; a < abs.Count; a++)
                {
                    if (abs[a] is IVoidTrialAbility vt && vt.TryGetVoidTrialState(ownUnit, out var vState) && vState.Active)
                    {
                        phantomCount = vt.CopyVoidPhantoms(ownUnit, phantomBuf);
                        guideCount = vt.CopyVoidGuideEchoes(ownUnit, guideBuf);
                        int seqCnt = vt.CopyVoidSequenceDoors(ownUnit, seqBuf);
                        for (int s = 0; s < seqCnt; s++)
                        {
                            if (!seqBuf[s].IsUnlocked && seqBuf[s].DoorIndex < doors.Length)
                                sealedDoorMask |= 1u << seqBuf[s].DoorIndex;
                        }
                        if (vState.SlammedTrapRemaining > 0.01f)
                            slammedTrapDoor = vState.SlammedTrapDoorIndex;
                        hasSquash = vState.SquashActive;
                        squashPos = vState.SquashPosition;
                        break;
                    }
                }
            }

            for (int i = 0; i < doors.Length; i++)
            {
                ref readonly var d = ref doors[i];
                bool isBarricaded = ownOnly && (sealedDoorMask & (1u << i)) != 0;
                bool isSlamTrapped = ownOnly && slammedTrapDoor == i;
                if (isBarricaded || isSlamTrapped)
                {
                    holdTimers[i] = 0f;
                    wasTriggered[i] = false;
                    float slamSpeed = isSlamTrapped ? 36f : 18f;
                    float prevClosed = curAngles[i];
                    float nextClosed = Mathf.Lerp(prevClosed, 0f, 1f - Mathf.Exp(-slamSpeed * stepDt));
                    if (Mathf.Abs(nextClosed) < 0.08f) nextClosed = 0f;
                    if (Mathf.Abs(nextClosed - prevClosed) > 0.01f)
                    {
                        curAngles[i] = nextClosed;
                        ApplyDoorAngle(i, nextClosed);
                    }
                    continue;
                }
                float baseR = d.TriggerRadius > 0.5f ? d.TriggerRadius : 4.5f;
                float bestDistSq = float.MaxValue;
                bool triggered = false;
                bool fastApproach = false;
                float pushSign = lastPushSigns[i] != 0f ? lastPushSigns[i] : 1f;

                for (int u = 0; u < uCount; u++)
                {
                    var unit = units[u];
                    if (unit == null || !unit.IsAlive || unit.Kind == UnitKind.Ward) continue;
                    if (ownOnly && (ownUnit == null || unit.Id != ownUnit.Id)) continue;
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

                for (int p = 0; p < phantomCount; p++)
                {
                    ref readonly var ph = ref phantomBuf[p];
                    if (!ph.Active) continue;
                    float px = ph.Position.X * WorldScale.MetersPerUnit;
                    float pz = ph.Position.Y * WorldScale.MetersPerUnit;
                    float dx = px - d.WorldCenter.x;
                    float dz = pz - d.WorldCenter.z;
                    float r = baseR + 1.1f;
                    float dSq = dx * dx + dz * dz;
                    if (dSq > r * r) continue;
                    float py = WorldScale.GroundY(px, pz);
                    if (Mathf.Abs(py - d.WorldCenter.y) > FloorHeightTolerance) continue;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        triggered = true;
                        fastApproach = true;
                        float side = dx * d.PassageAxis.x + dz * d.PassageAxis.z;
                        if (Mathf.Abs(curAngles[i]) < 30f && Mathf.Abs(side) > 0.15f)
                            pushSign = side >= 0f ? -1f : 1f;
                    }
                }

                for (int g = 0; g < guideCount; g++)
                {
                    ref readonly var ge = ref guideBuf[g];
                    if (!ge.Active) continue;
                    float gx = ge.Position.X * WorldScale.MetersPerUnit;
                    float gz = ge.Position.Y * WorldScale.MetersPerUnit;
                    float dx = gx - d.WorldCenter.x;
                    float dz = gz - d.WorldCenter.z;
                    float r = baseR + 0.6f;
                    float dSq = dx * dx + dz * dz;
                    if (dSq > r * r) continue;
                    float gy = WorldScale.GroundY(gx, gz);
                    if (Mathf.Abs(gy - d.WorldCenter.y) > FloorHeightTolerance) continue;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        triggered = true;
                        float side = dx * d.PassageAxis.x + dz * d.PassageAxis.z;
                        if (Mathf.Abs(curAngles[i]) < 30f && Mathf.Abs(side) > 0.15f)
                            pushSign = side >= 0f ? -1f : 1f;
                    }
                }

                if (hasSquash)
                {
                    float sx = squashPos.X * WorldScale.MetersPerUnit;
                    float sz = squashPos.Y * WorldScale.MetersPerUnit;
                    float dx = sx - d.WorldCenter.x;
                    float dz = sz - d.WorldCenter.z;
                    float r = baseR + 1.2f;
                    float dSq = dx * dx + dz * dz;
                    if (dSq <= r * r)
                    {
                        float sy = WorldScale.GroundY(sx, sz);
                        if (Mathf.Abs(sy - d.WorldCenter.y) <= FloorHeightTolerance && dSq < bestDistSq)
                        {
                            bestDistSq = dSq;
                            triggered = true;
                            fastApproach = true;
                            float side = dx * d.PassageAxis.x + dz * d.PassageAxis.z;
                            if (Mathf.Abs(curAngles[i]) < 30f && Mathf.Abs(side) > 0.15f)
                                pushSign = side >= 0f ? -1f : 1f;
                        }
                    }
                }

                if (ownOnly && triggered && !wasTriggered[i] && holdTimers[i] <= 0.05f)
                    OnVoidDoorOpened?.Invoke(d.WorldCenter, fastApproach);
                wasTriggered[i] = triggered;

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
                else if (ownOnly)
                {
                    // Abandoned Void Mansion: leave selected doors eerily half-ajar, creaking gently in a cold draft!
                    int mod = i % 3;
                    float ajarBase = mod == 0 ? 22f : (mod == 1 ? -16f : 0f);
                    float creak = ajarBase != 0f ? Mathf.Sin(draftClock * (0.65f + (i % 5) * 0.14f) + i * 1.7f) * 2.4f : 0f;
                    targetAngle = ajarBase + creak;
                    speed = 1.6f;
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

        void StepAuthoritativeMansionEvent(TohnoMansionEventState ev, float stepDt)
        {
            uint openMask = ev.OpenDoorMask;
            uint signMask = ev.DoorPushSignMask;
            for (int i = 0; i < doors.Length; i++)
            {
                uint bit = i < 32 ? (1u << i) : 0u;
                bool isOpen = (openMask & bit) != 0u;
                float pushSign = (signMask & bit) != 0u ? 1f : -1f;

                float targetAngle;
                float speed;
                if (isOpen)
                {
                    lastPushSigns[i] = pushSign;
                    slamShudderTimers[i] = 0f;
                    holdTimers[i] = 0f;
                    wasTriggered[i] = true;
                    targetAngle = pushSign * MaxOpenDegrees;
                    speed = AuthoritativeOpenSpeed;
                }
                else
                {
                    holdTimers[i] = 0f;
                    wasTriggered[i] = false;
                    targetAngle = 0f;
                    speed = AuthoritativeCloseSpeed;
                }

                float prev = curAngles[i];
                float next = Mathf.Lerp(prev, targetAngle, 1f - Mathf.Exp(-speed * stepDt));
                if (Mathf.Abs(next - targetAngle) < 0.08f) next = targetAngle;

                float shudderOffset = 0f;
                bool shuddering = !isOpen && slamShudderTimers[i] > 0f;
                if (shuddering)
                {
                    slamShudderTimers[i] = Mathf.Max(0f, slamShudderTimers[i] - stepDt);
                    float rem = slamShudderTimers[i] / PhantomSlamShudderDuration;
                    shudderOffset = rem > 0f ? Mathf.Sin(rem * Mathf.PI * 7f) * 9.5f * rem * rem : 0f;
                }

                if (Mathf.Abs(next - prev) > 0.01f || shuddering)
                {
                    curAngles[i] = next;
                    ApplyDoorAngle(i, next + shudderOffset);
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
