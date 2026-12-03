using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Vfx
{
    internal struct MdxKey<T>
    {
        public int Frame;
        public T Value;
        public T InTan;
        public T OutTan;
    }

    internal sealed class MdxTrack<T>
    {
        public MdxLineType LineType;
        public int GlobalSeqId = -1;
        public MdxKey<T>[] Keys = Array.Empty<MdxKey<T>>();
    }

    internal static class MdxTrackEvaluator
    {
        /// <summary>
        /// Sequence-scoped keyframe lookup: keys outside [fromFrame, toFrame] are strictly ignored.
        /// Returns false when zero keys lie in [fromFrame, toFrame] so callers fall back to WC3 defaults.
        /// </summary>
        public static bool TryFindSpan<T>(
            MdxTrack<T> track,
            float evalFrame,
            int fromFrame,
            int toFrame,
            out MdxKey<T> left,
            out MdxKey<T> right,
            bool isGlobal = false)
        {
            left = default;
            right = default;
            if (track == null) return false;
            var keys = track.Keys;
            int n = keys.Length;
            if (n == 0 || fromFrame > toFrame) return false;
            if (isGlobal && keys[0].Frame > toFrame)
            {
                left = right = keys[0];
                return true;
            }
            if (keys[0].Frame > toFrame || keys[n - 1].Frame < fromFrame) return false;

            // Upper bound: first index where keys[first].Frame > evalFrame.
            int first = 0, count = n;
            while (count > 0)
            {
                int step = count >> 1;
                if (keys[first + step].Frame <= evalFrame)
                {
                    first += step + 1;
                    count -= step + 1;
                }
                else
                {
                    count = step;
                }
            }

            if (first == n || keys[first].Frame > toFrame)
            {
                if (first > 0 && keys[first - 1].Frame >= fromFrame)
                {
                    left = right = keys[first - 1];
                    return true;
                }
                return false;
            }

            if (first == 0 || keys[first - 1].Frame < fromFrame)
            {
                left = right = keys[first];
                return true;
            }

            left = keys[first - 1];
            right = keys[first];
            return true;
        }

        public static bool ResolveRange<T>(
            MdxTrack<T> track,
            int activeSeqIndex,
            float activeFrame,
            IReadOnlyList<MdxSequence> sequences,
            IReadOnlyList<int> globalSeqDurations,
            float[] globalSeqFrames,
            out float evalFrame,
            out int fromFrame,
            out int toFrame,
            out bool isGlobal)
        {
            if (track != null && (uint)track.GlobalSeqId < (uint)globalSeqDurations.Count)
            {
                int gid = track.GlobalSeqId;
                evalFrame = globalSeqFrames != null && gid < globalSeqFrames.Length ? globalSeqFrames[gid] : 0f;
                fromFrame = 0;
                toFrame = globalSeqDurations[gid];
                isGlobal = true;
                return true;
            }
            isGlobal = false;
            if ((uint)activeSeqIndex < (uint)sequences.Count)
            {
                var seq = sequences[activeSeqIndex];
                evalFrame = activeFrame;
                fromFrame = seq.StartFrame;
                toFrame = seq.EndFrame;
                return true;
            }
            evalFrame = 0f;
            fromFrame = 0;
            toFrame = -1;
            return false;
        }

        public static bool TryEvalInt(
            MdxTrack<int> track,
            int activeSeqIndex,
            float activeFrame,
            IReadOnlyList<MdxSequence> sequences,
            IReadOnlyList<int> globalSeqDurations,
            float[] globalSeqFrames,
            out int result)
        {
            result = 0;
            if (track == null) return false;
            if (!ResolveRange(track, activeSeqIndex, activeFrame, sequences, globalSeqDurations, globalSeqFrames,
                out float frame, out int from, out int to, out bool isGlobal))
                return false;
            return TryEvalIntAt(track, frame, from, to, out result, isGlobal);
        }

        public static bool TryEvalIntAt(MdxTrack<int> track, float frame, int from, int to, out int result, bool isGlobal = false)
        {
            result = 0;
            if (!TryFindSpan(track, frame, from, to, out var left, out _, isGlobal)) return false;
            result = left.Value;
            return true;
        }

        public static bool TryEvalFloat(
            MdxTrack<float> track,
            int activeSeqIndex,
            float activeFrame,
            IReadOnlyList<MdxSequence> sequences,
            IReadOnlyList<int> globalSeqDurations,
            float[] globalSeqFrames,
            out float result)
        {
            result = 0f;
            if (track == null) return false;
            if (!ResolveRange(track, activeSeqIndex, activeFrame, sequences, globalSeqDurations, globalSeqFrames,
                out float frame, out int from, out int to, out bool isGlobal))
                return false;
            return TryEvalFloatAt(track, frame, from, to, out result, isGlobal);
        }

        public static bool TryEvalFloatAt(MdxTrack<float> track, float frame, int from, int to, out float result, bool isGlobal = false)
        {
            result = 0f;
            if (!TryFindSpan(track, frame, from, to, out var left, out var right, isGlobal)) return false;
            if (left.Frame == right.Frame || track.LineType == MdxLineType.DontInterp)
            {
                result = left.Value;
                return true;
            }
            float t = (frame - left.Frame) / (right.Frame - left.Frame);
            result = track.LineType switch
            {
                MdxLineType.Hermite => PMath.Hermite(left.Value, left.OutTan, right.InTan, right.Value, t),
                MdxLineType.Bezier => Bezier(left.Value, left.OutTan, right.InTan, right.Value, t),
                _ => left.Value + (right.Value - left.Value) * t,
            };
            return true;
        }

        public static bool TryEvalVector3(
            MdxTrack<Vector3> track,
            int activeSeqIndex,
            float activeFrame,
            IReadOnlyList<MdxSequence> sequences,
            IReadOnlyList<int> globalSeqDurations,
            float[] globalSeqFrames,
            out Vector3 result)
        {
            result = Vector3.Zero;
            if (track == null) return false;
            if (!ResolveRange(track, activeSeqIndex, activeFrame, sequences, globalSeqDurations, globalSeqFrames,
                out float frame, out int from, out int to, out bool isGlobal))
                return false;
            return TryEvalVector3At(track, frame, from, to, out result, isGlobal);
        }

        public static bool TryEvalVector3At(MdxTrack<Vector3> track, float frame, int from, int to, out Vector3 result, bool isGlobal = false)
        {
            result = Vector3.Zero;
            if (!TryFindSpan(track, frame, from, to, out var left, out var right, isGlobal)) return false;
            if (left.Frame == right.Frame || track.LineType == MdxLineType.DontInterp)
            {
                result = left.Value;
                return true;
            }
            float t = (frame - left.Frame) / (right.Frame - left.Frame);
            result = track.LineType switch
            {
                MdxLineType.Hermite => PMath.Hermite(left.Value, left.OutTan, right.InTan, right.Value, t),
                MdxLineType.Bezier => BezierVec3(left.Value, left.OutTan, right.InTan, right.Value, t),
                _ => Vector3.Lerp(left.Value, right.Value, t),
            };
            return true;
        }

        public static bool TryEvalQuaternion(
            MdxTrack<Quaternion> track,
            int activeSeqIndex,
            float activeFrame,
            IReadOnlyList<MdxSequence> sequences,
            IReadOnlyList<int> globalSeqDurations,
            float[] globalSeqFrames,
            out Quaternion result)
        {
            result = Quaternion.Identity;
            if (track == null) return false;
            if (!ResolveRange(track, activeSeqIndex, activeFrame, sequences, globalSeqDurations, globalSeqFrames,
                out float frame, out int from, out int to, out bool isGlobal))
                return false;
            return TryEvalQuaternionAt(track, frame, from, to, out result, isGlobal);
        }

        public static bool TryEvalQuaternionAt(MdxTrack<Quaternion> track, float frame, int from, int to, out Quaternion result, bool isGlobal = false)
        {
            result = Quaternion.Identity;
            if (!TryFindSpan(track, frame, from, to, out var left, out var right, isGlobal)) return false;
            if (left.Frame == right.Frame || track.LineType == MdxLineType.DontInterp)
            {
                result = NormalizeOrIdentity(left.Value);
                return true;
            }
            float t = (frame - left.Frame) / (right.Frame - left.Frame);
            if (track.LineType == MdxLineType.Hermite || track.LineType == MdxLineType.Bezier)
            {
                var q0 = NormalizeOrIdentity(left.Value);
                var q1Val = NormalizeOrIdentity(right.Value);
                if (Quaternion.Dot(q0, q1Val) < 0f) q1Val = -q1Val;
                var outTan = NormalizeOrIdentity(left.OutTan);
                if (Quaternion.Dot(q0, outTan) < 0f) outTan = -outTan;
                var inTan = NormalizeOrIdentity(right.InTan);
                if (Quaternion.Dot(q1Val, inTan) < 0f) inTan = -inTan;
                var q1 = Quaternion.Slerp(q0, q1Val, t);
                var q2 = Quaternion.Slerp(outTan, inTan, t);
                result = NormalizeOrIdentity(Quaternion.Slerp(q1, q2, 2f * t * (1f - t)));
                return true;
            }
            result = NormalizeOrIdentity(Quaternion.Slerp(NormalizeOrIdentity(left.Value), NormalizeOrIdentity(right.Value), t));
            return true;
        }

        static float Bezier(float a, float outTan, float inTan, float b, float t)
        {
            float inv = 1f - t;
            float inv2 = inv * inv;
            float t2 = t * t;
            return a * (inv2 * inv) + outTan * (3f * t * inv2) + inTan * (3f * t2 * inv) + b * (t2 * t);
        }

        static Vector3 BezierVec3(Vector3 a, Vector3 outTan, Vector3 inTan, Vector3 b, float t)
        {
            float inv = 1f - t;
            float inv2 = inv * inv;
            float t2 = t * t;
            return a * (inv2 * inv) + outTan * (3f * t * inv2) + inTan * (3f * t2 * inv) + b * (t2 * t);
        }

        static Quaternion NormalizeOrIdentity(Quaternion q)
        {
            float lenSq = q.LengthSquared();
            return lenSq > 1e-12f ? Quaternion.Normalize(q) : Quaternion.Identity;
        }
    }
}
