using UnityEditor;
using UnityEngine;

namespace Fbt.Tools
{
    /// <summary>
    /// Shared Editor animation-curve evaluation and smooth quaternion curve writing utilities
    /// for import-time hero cloth/collision postprocessors (<see cref="KiraNecktieDrape"/>,
    /// <see cref="OkadaSleeveCollider"/>).
    /// </summary>
    internal static class HeroAnimCurveUtils
    {
        public struct BoneCurves
        {
            public AnimationCurve Px, Py, Pz;
            public AnimationCurve Rx, Ry, Rz, Rw;
            public AnimationCurve Sx, Sy, Sz;
            public Vector3 DefPos;
            public Quaternion DefRot;
            public Vector3 DefScale;

            public void Eval(float t, out Vector3 pos, out Quaternion rot, out Vector3 scale)
            {
                pos = (Px != null && Py != null && Pz != null)
                    ? new Vector3(Px.Evaluate(t), Py.Evaluate(t), Pz.Evaluate(t))
                    : DefPos;
                if (Rx != null && Ry != null && Rz != null && Rw != null)
                {
                    var q = new Quaternion(Rx.Evaluate(t), Ry.Evaluate(t), Rz.Evaluate(t), Rw.Evaluate(t));
                    float magSq = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w;
                    rot = magSq > 1e-8f ? Quaternion.Normalize(q) : DefRot;
                }
                else
                {
                    rot = DefRot;
                }
                scale = (Sx != null && Sy != null && Sz != null)
                    ? new Vector3(Sx.Evaluate(t), Sy.Evaluate(t), Sz.Evaluate(t))
                    : DefScale;
            }
        }

        public static BoneCurves BindBoneCurves(AnimationClip clip, string path, Transform tr)
        {
            AnimationCurve Get(string prop) =>
                AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), prop));
            return new BoneCurves
            {
                Px = Get("m_LocalPosition.x"),
                Py = Get("m_LocalPosition.y"),
                Pz = Get("m_LocalPosition.z"),
                Rx = Get("m_LocalRotation.x"),
                Ry = Get("m_LocalRotation.y"),
                Rz = Get("m_LocalRotation.z"),
                Rw = Get("m_LocalRotation.w"),
                Sx = Get("m_LocalScale.x"),
                Sy = Get("m_LocalScale.y"),
                Sz = Get("m_LocalScale.z"),
                DefPos = tr.localPosition,
                DefRot = tr.localRotation,
                DefScale = tr.localScale,
            };
        }

        public static void CloseLoopSeam(float[] times, Quaternion[] rots, float dur)
        {
            int n = rots.Length;
            Quaternion q0 = rots[0];
            Quaternion qEnd = rots[n - 1];
            Quaternion qTarget = Quaternion.Dot(q0, qEnd) < 0f
                ? new Quaternion(-q0.x, -q0.y, -q0.z, -q0.w)
                : q0;
            Quaternion qErr = qTarget * Quaternion.Inverse(qEnd);
            float blendDur = Mathf.Min(dur * 0.18f, 0.14f);
            float blendStart = dur - blendDur;
            for (int i = 0; i < n; i++)
            {
                if (times[i] < blendStart) continue;
                float u = Mathf.Clamp01((times[i] - blendStart) / Mathf.Max(1e-4f, blendDur));
                float s = u * u * (3f - 2f * u);
                rots[i] = Quaternion.Normalize(Quaternion.Slerp(Quaternion.identity, qErr, s) * rots[i]);
            }
            rots[n - 1] = qTarget;
        }

        public static void WriteRotationCurves(AnimationClip clip, string path, float[] times, Quaternion[] rots, bool loop)
        {
            int n = times.Length;
            var kx = new Keyframe[n];
            var ky = new Keyframe[n];
            var kz = new Keyframe[n];
            var kw = new Keyframe[n];

            Quaternion prev = Quaternion.identity;
            for (int i = 0; i < n; i++)
            {
                Quaternion q = Quaternion.Normalize(rots[i]);
                if (i > 0 && Quaternion.Dot(prev, q) < 0f)
                    q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                prev = q;
                float t = times[i];
                kx[i] = new Keyframe(t, q.x);
                ky[i] = new Keyframe(t, q.y);
                kz[i] = new Keyframe(t, q.z);
                kw[i] = new Keyframe(t, q.w);
            }

            ApplyTangents(kx, loop);
            ApplyTangents(ky, loop);
            ApplyTangents(kz, loop);
            ApplyTangents(kw, loop);

            var bindings = new[]
            {
                EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.x"),
                EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.y"),
                EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.z"),
                EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.w"),
            };
            var curves = new[]
            {
                new AnimationCurve(kx),
                new AnimationCurve(ky),
                new AnimationCurve(kz),
                new AnimationCurve(kw),
            };
            AnimationUtility.SetEditorCurves(clip, bindings, curves);
        }

        static void ApplyTangents(Keyframe[] keys, bool loop)
        {
            int n = keys.Length;
            if (n < 2) return;
            if (n == 2)
            {
                float dt = keys[1].time - keys[0].time;
                float s = dt > 1e-6f ? (keys[1].value - keys[0].value) / dt : 0f;
                keys[0].inTangent = keys[0].outTangent = s;
                keys[1].inTangent = keys[1].outTangent = s;
                keys[0].weightedMode = keys[1].weightedMode = WeightedMode.None;
                return;
            }

            var h = new float[n - 1];
            var d = new float[n - 1];
            for (int i = 0; i < n - 1; i++)
            {
                h[i] = keys[i + 1].time - keys[i].time;
                d[i] = h[i] > 1e-6f ? (keys[i + 1].value - keys[i].value) / h[i] : 0f;
            }

            for (int i = 1; i < n - 1; i++)
            {
                float slope = (d[i - 1] * d[i] <= 0f)
                    ? 0f
                    : (2f * h[i] + h[i - 1] + h[i] + 2f * h[i - 1])
                      / ((2f * h[i] + h[i - 1]) / d[i - 1] + (h[i] + 2f * h[i - 1]) / d[i]);
                keys[i].inTangent = keys[i].outTangent = slope;
                keys[i].weightedMode = WeightedMode.None;
            }

            if (loop)
            {
                float sign = Mathf.Abs(keys[0].value) > 0.05f
                    && Mathf.Abs(keys[n - 1].value + keys[0].value) < Mathf.Abs(keys[n - 1].value - keys[0].value)
                    ? -1f : 1f;
                float dEndAligned = d[n - 2] * sign;
                float seamSlope = (dEndAligned * d[0] <= 0f)
                    ? 0f
                    : (2f * h[0] + h[n - 2] + h[0] + 2f * h[n - 2])
                      / ((2f * h[0] + h[n - 2]) / dEndAligned + (h[0] + 2f * h[n - 2]) / d[0]);
                keys[0].inTangent = keys[0].outTangent = seamSlope;
                keys[0].weightedMode = WeightedMode.None;
                keys[n - 1].inTangent = keys[n - 1].outTangent = seamSlope * sign;
                keys[n - 1].weightedMode = WeightedMode.None;
            }
            else
            {
                keys[0].inTangent = keys[0].outTangent = d[0];
                keys[0].weightedMode = WeightedMode.None;
                keys[n - 1].inTangent = keys[n - 1].outTangent = d[n - 2];
                keys[n - 1].weightedMode = WeightedMode.None;
            }
        }
    }
}
