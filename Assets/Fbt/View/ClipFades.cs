using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Each clip's vmdl fade_in_time and fade_out_time, put on the model by the vmdl importer. A switch
    /// from one sequence to another blends over the outgoing clip's fade-out, as Source's sequence
    /// transitions do.
    /// </summary>
    public sealed class ClipFades : MonoBehaviour
    {
        public string[] clips = new string[0];
        public float[] fadeIn = new float[0], fadeOut = new float[0];

        const float Default = 0.2f; // vmdl default

        public float FadeOut(string clip)
        {
            int i = System.Array.IndexOf(clips, clip);
            return i >= 0 ? fadeOut[i] : Default;
        }
    }
}
