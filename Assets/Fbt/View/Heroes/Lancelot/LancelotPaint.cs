using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>Whatever he takes from the street turns black with red veins; the props that stay on the map are not touched.</summary>
    static class LancelotPaint
    {
        static readonly Dictionary<Material[], Material[]> skins = new Dictionary<Material[], Material[]>(), lights = new Dictionary<Material[], Material[]>(), fine = new Dictionary<Material[], Material[]>();
        static readonly Func<Material[], Material[]> skin = own => Painted(skins, own, hot: false), light = own => Painted(lights, own, hot: true), fineSkin = own => Fine(Painted(fine, own, hot: false));
        static Shader shader;

        const float FineVeinSize = 0.27f, FineVeinWidth = 0.0055f, FineVeinPower = 0.7f;

        static Material[] Fine(Material[] painted)
        {
            for (int i = 0; painted != null && i < painted.Length; i++)
            {
                painted[i].SetFloat("_VeinSize", FineVeinSize);
                painted[i].SetFloat("_VeinWidth", FineVeinWidth);
                painted[i].SetFloat("_VeinPower", shader.GetPropertyDefaultFloatValue(shader.FindPropertyIndex("_VeinPower")) * FineVeinPower);
            }
            return painted;
        }

        /// <summary>The same prop in his colours, at its own size; the lit part of a lantern burns red. <paramref name="small"/>: thin veins for a thing the size of a gun.</summary>
        public static PropShape Take(in PropShape shape, bool small = false)
        {
            if (!shape.IsValid) return shape;
            if (shader == null) shader = Resources.Load<Shader>("LancelotProp");
            return shader == null ? shape : shape.Repainted(small ? fineSkin : skin, light);
        }

        static Material[] Painted(Dictionary<Material[], Material[]> known, Material[] own, bool hot)
        {
            if (own == null) return null;
            if (known.TryGetValue(own, out var done) && done.Length > 0 && done[0] != null) return done;
            var result = new Material[own.Length];
            for (int i = 0; i < own.Length; i++) result[i] = Paint(own[i], hot);
            return known[own] = result;
        }

        internal static void DisposeSharedAssets()
        {
            LancelotGunHold.Forget();
            foreach (var known in new[] { skins, lights, fine })
            {
                foreach (var painted in known.Values)
                    foreach (var material in painted) ViewRuntimeUtils.DestroySafe(material);
                known.Clear();
            }
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        static void HookEditorCleanup() => UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
#endif

        static Material Paint(Material own, bool hot)
        {
            var paint = new Material(shader) { name = "Lancelot prop", hideFlags = HideFlags.HideAndDontSave };
            paint.SetFloat("_Hot", hot ? 1f : 0f);
            if (own == null) return paint;
            // Leaves keep their cut-out shape and both sides.
            bool leaves = own.HasProperty("_Atlas");
            string map = leaves ? "_Atlas" : "_BaseMap";
            if (own.HasProperty(map) && own.GetTexture(map) != null) paint.SetTexture("_BaseMap", own.GetTexture(map));
            if (!leaves) return paint;
            paint.SetFloat("_Cutoff", own.HasProperty("_Cutoff") ? own.GetFloat("_Cutoff") : 0.4f);
            paint.SetFloat("_Cull", 0f);
            paint.SetFloat("_Leaves", 1f);
            return paint;
        }
    }
}