using System;
using System.Collections.Generic;

namespace Fbt.Vfx
{
    /// <summary>
    /// A .vpcf m_Curve: cubic Hermite segments between keys with Source's tangent modes, output
    /// clamped to the curve domain. Port of Source2Viewer's PiecewiseCurve.
    /// </summary>
    public sealed class Curve
    {
        const float SineSteep = 1.60305f, SineShallow = 0.0413377f;
        enum Tangent { Linear, Spline, Free, Mirror, Sine, Flat }

        readonly float[] x, y, slopeIn, slopeOut, invDx;
        readonly float domainMinY, domainMaxX, domainMaxY, invDomainMaxX;
        readonly bool looped;

        /// <summary>VRF TryGetEnd: the domain end and the last key's value, for curves with two keys or more.</summary>
        public bool TryGetEnd(out float endX, out float endY)
        {
            endX = domainMaxX;
            endY = 0f;
            if (x.Length < 2) return false;
            endY = y[y.Length - 1];
            return true;
        }

        public Curve(Kv kv, bool looped)
        {
            this.looped = looped;
            var min = kv.List("m_vDomainMins");
            var max = kv.List("m_vDomainMaxs");
            domainMinY = min.Count > 1 && min[1] is double a ? (float)a : 0f;
            domainMaxX = max.Count > 0 && max[0] is double b ? (float)b : 0f;
            domainMaxY = max.Count > 1 && max[1] is double c ? (float)c : 0f;
            invDomainMaxX = domainMaxX != 0f ? 1f / domainMaxX : 0f;

            var keys = kv.List("m_spline");
            var tangents = kv.List("m_tangents");
            int n = Math.Min(keys.Count, tangents.Count);
            x = new float[n]; y = new float[n]; slopeIn = new float[n]; slopeOut = new float[n];
            invDx = n >= 2 ? new float[n - 1] : Array.Empty<float>();
            var tin = new Tangent[n];
            var tout = new Tangent[n];
            for (int i = 0; i < n; i++)
            {
                var k = new Kv(keys[i] as Dictionary<string, object>);
                var t = new Kv(tangents[i] as Dictionary<string, object>);
                x[i] = k.Float("x");
                y[i] = k.Float("y");
                slopeIn[i] = k.Float("m_flSlopeIncoming");
                slopeOut[i] = k.Float("m_flSlopeOutgoing");
                tin[i] = Parse(t.Str("m_nIncomingTangent"));
                tout[i] = Parse(t.Str("m_nOutgoingTangent"));
                if (i > 0) x[i] = Math.Max(x[i], x[i - 1] + 0.0001f);
            }
            ComputeSlopes(tin, tout);
            for (int i = 0; i < invDx.Length; i++)
            {
                float segDx = x[i + 1] - x[i];
                invDx[i] = segDx != 0f ? 1f / segDx : 1f;
                slopeOut[i] *= segDx;
                slopeIn[i + 1] *= segDx;
            }
        }

        static Tangent Parse(string s) => s switch
        {
            "CURVE_TANGENT_LINEAR" => Tangent.Linear,
            "CURVE_TANGENT_FREE" => Tangent.Free,
            "CURVE_TANGENT_MIRROR" => Tangent.Mirror,
            "CURVE_TANGENT_SINE" => Tangent.Sine,
            "CURVE_TANGENT_FLAT" => Tangent.Flat,
            _ => Tangent.Spline,
        };

        void ComputeSlopes(Tangent[] tin, Tangent[] tout)
        {
            int last = x.Length - 1;
            for (int i = 0; i <= last; i++)
            {
                float dxPrev = 0f, dyPrev = 0f, slopePrev = 0f, dxNext = 0f, dyNext = 0f, slopeNext = 0f, central = 0f;
                if (i > 0) { dyPrev = y[i] - y[i - 1]; dxPrev = x[i] - x[i - 1]; slopePrev = dyPrev / dxPrev; }
                if (i < last)
                {
                    if (i > 0) central = (y[i + 1] - y[i - 1]) / (x[i + 1] - x[i - 1]);
                    dyNext = y[i + 1] - y[i]; dxNext = x[i + 1] - x[i]; slopeNext = dyNext / dxNext;
                }
                else if (i > 0) central = slopePrev;
                if (i == 0) central = slopeNext;

                slopeIn[i] = tin[i] switch
                {
                    Tangent.Linear => slopePrev,
                    Tangent.Spline => central,
                    Tangent.Free => slopeIn[i],
                    Tangent.Sine => (dxPrev == 0f ? 1f : 1f / dxPrev) * (dyPrev <= 0f ? -SineSteep : -SineShallow),
                    _ => 0f,
                };
                slopeOut[i] = tout[i] switch
                {
                    Tangent.Linear => slopeNext,
                    Tangent.Spline => central,
                    Tangent.Free => slopeOut[i],
                    Tangent.Mirror => slopeIn[i],
                    Tangent.Sine => (dxNext == 0f ? 1f : 1f / dxNext) * (dyNext <= 0f ? SineShallow : SineSteep),
                    _ => 0f,
                };
                if (tin[i] == Tangent.Mirror) slopeIn[i] = slopeOut[i];
            }
        }

        public float Evaluate(float v)
        {
            if (x.Length < 2) return 0f;
            if (looped && invDomainMaxX != 0f) v = (v * invDomainMaxX - MathF.Floor(v * invDomainMaxX)) * domainMaxX;
            int end = 1;
            while (end < x.Length - 1 && x[end] < v) end++;
            int start = end - 1;
            float t = Math.Clamp((v - x[start]) * invDx[start], 0f, 1f);
            float r = PMath.Hermite(y[start], slopeOut[start], slopeIn[end], y[end], t);
            return Math.Min(Math.Max(r, domainMinY), domainMaxY);
        }
    }
}
