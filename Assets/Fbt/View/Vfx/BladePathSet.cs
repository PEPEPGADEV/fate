using System;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Blade sweeps baked from skill clips in hero space: trails are built from the real motion, not guessed.
    /// Samples are evenly spaced along the tip's path.
    /// </summary>
    public sealed class BladePathSet : ScriptableObject
    {
        [Serializable]
        public sealed class Sweep
        {
            public string id;
            public float start, end;
            public float length;
            public Vector3 centre;
            public Vector3[] tips;
            public Vector3[] roots;
            public float[] times;

            /// <summary>Metres of the path the tip has covered at a clip time.</summary>
            public float HeadAt(float clipTime)
            {
                int last = times.Length - 1;
                if (clipTime <= times[0]) return 0f;
                if (clipTime >= times[last]) return length;
                int lo = 0, hi = last;
                while (hi - lo > 1)
                {
                    int mid = (lo + hi) >> 1;
                    if (times[mid] <= clipTime) lo = mid; else hi = mid;
                }
                float f = (clipTime - times[lo]) / Mathf.Max(1e-5f, times[hi] - times[lo]);
                return (lo + f) / last * length;
            }

            public Vector3 TipAt(float metres)
            {
                float f = Mathf.Clamp01(metres / Mathf.Max(0.01f, length)) * (tips.Length - 1);
                int i = Mathf.Min((int)f, tips.Length - 2);
                return Vector3.Lerp(tips[i], tips[i + 1], f - i);
            }
        }

        public Sweep[] sweeps = Array.Empty<Sweep>();

        public Sweep Find(string id)
        {
            foreach (var sweep in sweeps) if (sweep.id == id) return sweep;
            return null;
        }
    }
}
