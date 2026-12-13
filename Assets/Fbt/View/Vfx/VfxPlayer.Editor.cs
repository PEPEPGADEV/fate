#if UNITY_EDITOR
using UnityEngine;
using ParticleSystem = Fbt.Vfx.ParticleSystem;

namespace Fbt.View
{
    public sealed partial class VfxPlayer
    {
        internal Camera EditorOverrideCamera;

        /// <summary>Activates a temporary offscreen studio <see cref="VfxPlayer"/> in Edit Mode and returns the previous singleton.</summary>
        public static VfxPlayer EditorBeginSession(VfxPlayer studioPlayer, Camera previewCamera)
        {
            var previous = instance;
            if (studioPlayer != null)
            {
                studioPlayer.EditorOverrideCamera = previewCamera;
                studioPlayer.EnsureInitialized();
            }
            return previous;
        }

        /// <summary>Restores the previous <see cref="VfxPlayer"/> singleton after an Edit Mode studio session.</summary>
        public static void EditorEndSession(VfxPlayer previous)
        {
            instance = previous;
        }

        /// <summary>Advances all effects on this studio player by <paramref name="dt"/> seconds in Edit Mode.</summary>
        public void EditorStep(float dt) => StepInternal(dt);

        /// <summary>Destroys and recycles all active effects on this studio player immediately.</summary>
        public void EditorClearEffects()
        {
            for (int i = 0; i < effects.Count; i++) effects[i].Destroyed = true;
            StepInternal(0f);
        }

        /// <summary>Returns the current Unity-space bounds of <paramref name="effect"/> if available.</summary>
        public bool EditorTryGetBounds(Effect effect, out Vector3 minWorld, out Vector3 maxWorld)
        {
            minWorld = maxWorld = Vector3.zero;
            if (effect == null || effect.Destroyed) return false;
            if (!effect.HasBounds) UpdateBounds(effect);
            if (!effect.HasBounds) return false;
            var a = ToUnity(effect.BoundsMin);
            var b = ToUnity(effect.BoundsMax);
            minWorld = Vector3.Min(a, b);
            maxWorld = Vector3.Max(a, b);
            return true;
        }

        /// <summary>Counts currently live particles across an MDX or .vpcf effect tree.</summary>
        public static int EditorActiveParticleCount(Effect effect)
        {
            if (effect == null || effect.Destroyed) return 0;
            if (effect.Mdx != null) return effect.Mdx.LiveParticleCount + effect.Mdx.Definition.GeosetCount;
            return CountTreeParticles(effect.System);
        }

        static int CountTreeParticles(ParticleSystem s)
        {
            if (s == null || s.Disabled) return 0;
            int total = s.Particles.Count;
            for (int i = 0; i < s.Children.Count; i++) total += CountTreeParticles(s.Children[i]);
            return total;
        }
    }
}
#endif
