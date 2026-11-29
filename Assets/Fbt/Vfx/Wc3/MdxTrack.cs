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
            out MdxKey<T> right)
        {
            left = default;
            right = default;
            if (track == null) return false;
            var keys = track.Keys;
            int n = keys.Length;
            if (n == 0 || fromFrame > toFrame) return false;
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
            out int toFrame)
        {
            if (track != null && (uint)track.GlobalSeqId < (uint)globalSeqDurations.Count)
            {
                int gid = track.GlobalSeqId;
                evalFrame = globalSeqFrames != null && gid < globalSeqFrames.Length ? globalSeqFrames[gid] : 0f;
                fromFrame = 0;
                toFrame = globalSeqDurations[gid];
                return true;
            }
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
                out float frame, out int from, out int to))
                return false;
            return TryEvalIntAt(track, frame, from, to, out result);
        }

        public static bool TryEvalIntAt(MdxTrack<int> track, float frame, int from, int to, out int result)
        {
            result = 0;
            if (!TryFindSpan(track, frame, from, to, out var left, out _)) return false;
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
                out float frame, out int from, out int to))
                return false;
            return TryEvalFloatAt(track, frame, from, to, out result);
        }

        public static bool TryEvalFloatAt(MdxTrack<float> track, float frame, int from, int to, out float result)
        {
            result = 0f;
            if (!TryFindSpan(track, frame, from, to, out var left, out var right)) return false;
            if (left.Frame == right.Frame || track.LineType == MdxLineType.DontInterp)
            {
                result = left.Value;
                return true;
            }
            float t = (frame - left.Frame) / (right.Frame - left.Frame);
            result = track.LineType switch
            {
                MdxLineType.Hermite => Hermite(left.Value, left.OutTan, right.InTan, right.Value, t),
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
                out float frame, out int from, out int to))
                return false;
            return TryEvalVector3At(track, frame, from, to, out result);
        }

        public static bool TryEvalVector3At(MdxTrack<Vector3> track, float frame, int from, int to, out Vector3 result)
        {
            result = Vector3.Zero;
            if (!TryFindSpan(track, frame, from, to, out var left, out var right)) return false;
            if (left.Frame == right.Frame || track.LineType == MdxLineType.DontInterp)
            {
                result = left.Value;
                return true;
            }
            float t = (frame - left.Frame) / (right.Frame - left.Frame);
            result = track.LineType switch
            {
                MdxLineType.Hermite => HermiteVec3(left.Value, left.OutTan, right.InTan, right.Value, t),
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
                out float frame, out int from, out int to))
                return false;
            return TryEvalQuaternionAt(track, frame, from, to, out result);
        }

        public static bool TryEvalQuaternionAt(MdxTrack<Quaternion> track, float frame, int from, int to, out Quaternion result)
        {
            result = Quaternion.Identity;
            if (!TryFindSpan(track, frame, from, to, out var left, out var right)) return false;
            if (left.Frame == right.Frame || track.LineType == MdxLineType.DontInterp)
            {
                result = NormalizeOrIdentity(left.Value);
                return true;
            }
            float t = (frame - left.Frame) / (right.Frame - left.Frame);
            if (track.LineType == MdxLineType.Hermite || track.LineType == MdxLineType.Bezier)
            {
                var q1 = Quaternion.Slerp(NormalizeOrIdentity(left.Value), NormalizeOrIdentity(right.Value), t);
                var q2 = Quaternion.Slerp(NormalizeOrIdentity(left.OutTan), NormalizeOrIdentity(right.InTan), t);
                result = NormalizeOrIdentity(Quaternion.Slerp(q1, q2, 2f * t * (1f - t)));
                return true;
            }
            result = NormalizeOrIdentity(Quaternion.Slerp(NormalizeOrIdentity(left.Value), NormalizeOrIdentity(right.Value), t));
            return true;
        }

        static float Hermite(float a, float outTan, float inTan, float b, float t)
        {
            float t2 = t * t;
            float f1 = t2 * (2f * t - 3f) + 1f;
            float f2 = t2 * (t - 2f) + t;
            float f3 = t2 * (t - 1f);
            float f4 = t2 * (3f - 2f * t);
            return a * f1 + outTan * f2 + inTan * f3 + b * f4;
        }

        static float Bezier(float a, float outTan, float inTan, float b, float t)
        {
            float inv = 1f - t;
            float inv2 = inv * inv;
            float t2 = t * t;
            return a * (inv2 * inv) + outTan * (3f * t * inv2) + inTan * (3f * t2 * inv) + b * (t2 * t);
        }

        static Vector3 HermiteVec3(Vector3 a, Vector3 outTan, Vector3 inTan, Vector3 b, float t)
        {
            float t2 = t * t;
            float f1 = t2 * (2f * t - 3f) + 1f;
            float f2 = t2 * (t - 2f) + t;
            float f3 = t2 * (t - 1f);
            float f4 = t2 * (3f - 2f * t);
            return a * f1 + outTan * f2 + inTan * f3 + b * f4;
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
