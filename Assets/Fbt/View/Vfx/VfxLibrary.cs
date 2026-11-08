using System.Collections.Generic;
using Fbt.Vfx;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Loads imported effects and textures by their Source path ("particles/x.vpcf", "materials/y.vtex")
    /// from Resources/vfx, where Fbt/VFX/Import Particles puts them. Cached for the session.
    /// </summary>
    // shortcut: Resources ships every imported effect in a build; move to Addressables if size matters.
    public static class VfxLibrary
    {
        static readonly Dictionary<string, ParticleSystemDefinition> definitions = new Dictionary<string, ParticleSystemDefinition>();
        static readonly Dictionary<string, (Texture2D, SpriteSheet)> textures = new Dictionary<string, (Texture2D, SpriteSheet)>();
        static readonly Dictionary<byte[], Texture2D> gradients = new Dictionary<byte[], Texture2D>();

        public static ParticleSystemDefinition Definition(string path)
        {
            path = path.ToLowerInvariant();
            if (definitions.TryGetValue(path, out var def)) return def;
            definitions[path] = null; // guards against child cycles
            var text = Resources.Load<TextAsset>("vfx/" + path);
            if (text == null) { Debug.LogWarning($"VFX: no imported effect {path}"); return null; }
            def = new ParticleSystemDefinition(path, text.text, Definition);
            if (def.Unsupported.Count > 0) Debug.Log($"VFX {path}: skipping unsupported {string.Join(", ", def.Unsupported)}");
            definitions[path] = def;
            return def;
        }

        /// <summary>Texture and its sprite sheet (null when the texture has none). Imported sRGB, repeat, trilinear.</summary>
        public static (Texture2D texture, SpriteSheet sheet) Texture(string vtexPath)
        {
            string key = vtexPath.ToLowerInvariant();
            if (textures.TryGetValue(key, out var hit)) return hit;
            string stem = "vfx/" + (key.EndsWith(".vtex") ? key.Substring(0, key.Length - 5) : key);
            var texture = Resources.Load<Texture2D>(stem);
            if (texture == null) Debug.LogWarning($"VFX: no imported texture {vtexPath}");
            var sheetText = Resources.Load<TextAsset>(stem + ".sheet");
            var sheet = sheetText != null ? SpriteSheet.Parse(sheetText.text) : null;
            return textures[key] = (texture, sheet);
        }

        public static SpriteSheet Sheet(string vtexPath) => Texture(vtexPath).sheet;

        /// <summary>A gradient layer's ramp: 64x1 sRGB, bilinear, clamped or repeating as the layer says.</summary>
        public static Texture2D Gradient(TextureLayer layer)
        {
            if (gradients.TryGetValue(layer.Gradient, out var t)) return t;
            t = new Texture2D(TextureLayer.GradientWidth, 1, TextureFormat.RGBA32, false, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = layer.ClampUVs ? TextureWrapMode.Clamp : TextureWrapMode.Repeat,
                name = "VFX gradient",
            };
            t.SetPixelData(layer.Gradient, 0);
            t.Apply(false, true);
            return gradients[layer.Gradient] = t;
        }
    }
}
