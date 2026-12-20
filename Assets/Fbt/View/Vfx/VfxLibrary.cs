using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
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
        static readonly Dictionary<string, ParticleSystemDefinition> definitions = new Dictionary<string, ParticleSystemDefinition>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, (Texture2D, SpriteSheet)> textures = new Dictionary<string, (Texture2D, SpriteSheet)>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<byte[], Texture2D> gradients = new Dictionary<byte[], Texture2D>();
        static readonly Dictionary<string, MdxDefinition> mdxDefinitions = new Dictionary<string, MdxDefinition>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, Texture2D> wc3Textures = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Loads and caches an imported Warcraft 3 .mdx model definition from Resources/wc3.</summary>
        public static MdxDefinition Mdx(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (mdxDefinitions.TryGetValue(path, out var def)) return def;
            string normalized = MdxPath.Normalize(path);
            if (mdxDefinitions.TryGetValue(normalized, out def))
            {
                mdxDefinitions[path] = def;
                return def;
            }
            string stem = MdxPath.StripExtension(normalized);
            var bytes = Resources.Load<TextAsset>("wc3/" + stem + ".mdx");
            if (bytes == null)
            {
                Debug.LogWarning($"VFX: no imported WC3 model {normalized}");
                mdxDefinitions[normalized] = null;
                if (!string.Equals(normalized, path, StringComparison.OrdinalIgnoreCase)) mdxDefinitions[path] = null;
                return null;
            }
            def = MdxDefinition.Parse(normalized, bytes.bytes);
            if (def.UnsupportedChunks.Count > 0)
                Debug.Log($"VFX {normalized}: skipping unsupported {string.Join(", ", def.UnsupportedChunks)}");
            mdxDefinitions[normalized] = def;
            if (!string.Equals(normalized, path, StringComparison.OrdinalIgnoreCase)) mdxDefinitions[path] = def;
            return def;
        }

        /// <summary>Loads and caches an imported Warcraft 3 texture by normalized stem (without extension) from Resources/wc3.</summary>
        public static Texture2D Wc3Texture(string normalizedStem)
        {
            if (string.IsNullOrEmpty(normalizedStem)) return null;
            if (wc3Textures.TryGetValue(normalizedStem, out var tex)) return tex;
            string key = MdxPath.StripExtension(normalizedStem);
            if (wc3Textures.TryGetValue(key, out tex))
            {
                wc3Textures[normalizedStem] = tex;
                return tex;
            }
            tex = Resources.Load<Texture2D>("wc3/" + key);
            if (tex == null)
            {
                int slash = key.LastIndexOf('/');
                if (slash >= 0)
                {
                    string bare = key.Substring(slash + 1);
                    tex = Resources.Load<Texture2D>("wc3/textures/" + bare);
                    if (tex == null) tex = Resources.Load<Texture2D>("wc3/" + bare);
                }
            }
            if (tex == null) Debug.LogWarning($"VFX: no imported WC3 texture {key}");
            wc3Textures[key] = tex;
            if (!string.Equals(key, normalizedStem, StringComparison.OrdinalIgnoreCase))
                wc3Textures[normalizedStem] = tex;
            return tex;
        }

        public static ParticleSystemDefinition Definition(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (definitions.TryGetValue(path, out var def)) return def;
            string lower = path.ToLowerInvariant();
            if (definitions.TryGetValue(lower, out def)) return def;
            definitions[lower] = null; // guards against child cycles
            var text = Resources.Load<TextAsset>("vfx/" + lower);
            if (text == null) { Debug.LogWarning($"VFX: no imported effect {lower}"); return null; }
            def = new ParticleSystemDefinition(lower, text.text, Definition);
            def.ResolveModels(Model);
            def.ResolveSheets(SheetFunc);
            if (def.Unsupported.Count > 0) Debug.Log($"VFX {lower}: skipping unsupported {string.Join(", ", def.Unsupported)}");
            definitions[lower] = def;
            return def;
        }

        /// <summary>Resolves and caches a TextureLayer's Unity texture directly on the layer to avoid per-draw string lookups.</summary>
        internal static Texture2D LayerTexture(TextureLayer layer)
        {
            if (layer.ViewTextureResolved)
            {
                var cached = layer.ViewTexture as Texture2D;
                if (cached != null || layer.ViewTexture == null) return cached;
            }
            var tex = layer.Gradient != null ? Gradient(layer) : Texture(layer.Texture).texture;
            layer.ViewTexture = tex;
            layer.ViewTextureResolved = true;
            return tex;
        }

        /// <summary>Texture and its sprite sheet (null when the texture has none). Imported sRGB, repeat, trilinear.</summary>
        public static (Texture2D texture, SpriteSheet sheet) Texture(string vtexPath)
        {
            if (string.IsNullOrEmpty(vtexPath)) return default;
            if (textures.TryGetValue(vtexPath, out var hit)) return hit;
            string key = vtexPath.ToLowerInvariant();
            if (textures.TryGetValue(key, out hit)) return hit;
            string stem = "vfx/" + (key.EndsWith(".vtex") ? key.Substring(0, key.Length - 5) : key);
            var texture = Resources.Load<Texture2D>(stem);
            if (texture == null) Debug.LogWarning($"VFX: no imported texture {vtexPath}");
            var sheetText = Resources.Load<TextAsset>(stem + ".sheet");
            var sheet = sheetText != null ? SpriteSheet.Parse(sheetText.text) : null;
            return textures[key] = (texture, sheet);
        }

        public static readonly System.Func<string, SpriteSheet> SheetFunc = Sheet;
        public static SpriteSheet Sheet(string vtexPath) => Texture(vtexPath).sheet;

        static VfxModelTable modelTable;
        static readonly Dictionary<GameObject, UnityParticleModel> models = new Dictionary<GameObject, UnityParticleModel>();
        static readonly Dictionary<string, string> vmats = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static readonly Regex VmatKeyValueRegex = new Regex(
            "^\\s*\"?(\\w+)\"?\\s+(?:\"([^\"]*)\"|(\\S+))",
            RegexOptions.Multiline | RegexOptions.Compiled);
        static readonly Dictionary<string, Texture2D> materialTextures = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
#if UNITY_EDITOR
        static bool reloadHooked;
        static void EnsureReloadHook()
        {
            if (reloadHooked) return;
            reloadHooked = true;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeEditorCaches;
        }
        static void DisposeEditorCaches()
        {
            foreach (var m in models.Values) m?.DisposeSampler();
            models.Clear();
            foreach (var g in gradients.Values) if (g != null) UnityEngine.Object.DestroyImmediate(g);
            gradients.Clear();
        }
#endif

        /// <summary>An imported model by its Source path ("models/x.vmdl"), or null when it was not imported.</summary>
        public static IParticleModel Model(string vmdlPath)
        {
            if (modelTable == null) modelTable = Resources.Load<VfxModelTable>("vfx/models");
            var prefab = modelTable != null ? modelTable.Find(vmdlPath.ToLowerInvariant()) : null;
            return prefab != null ? ModelOf(prefab) : null;
        }

        /// <summary>A model prefab as a particle model (what a control point carries, as Dota's entity model).</summary>
        public static UnityParticleModel ModelOf(GameObject prefab)
        {
#if UNITY_EDITOR
            EnsureReloadHook();
#endif
            if (!models.TryGetValue(prefab, out var m)) models[prefab] = m = new UnityParticleModel(prefab);
            return m;
        }

        /// <summary>An imported .vmat's text by its Source path, or null.</summary>
        public static string Vmat(string vmatPath)
        {
            if (string.IsNullOrEmpty(vmatPath)) return null;
            if (vmats.TryGetValue(vmatPath, out var hit)) return hit;
            string key = vmatPath.ToLowerInvariant();
            if (vmats.TryGetValue(key, out hit)) return hit;
            var asset = Resources.Load<TextAsset>("vfx/" + key);
            return vmats[key] = asset != null ? asset.text : null;
        }

        /// <summary>Parses top-level key/value entries from an imported .vmat text using a compiled regex.</summary>
        public static Dictionary<string, string> ParseVmatKeys(string vmatText)
        {
            var keys = new Dictionary<string, string>();
            if (string.IsNullOrEmpty(vmatText)) return keys;
            foreach (Match k in VmatKeyValueRegex.Matches(vmatText))
                keys[k.Groups[1].Value] = k.Groups[2].Success ? k.Groups[2].Value : k.Groups[3].Value;
            return keys;
        }

        /// <summary>An imported texture by its Source path ("materials/x.png" or ".vtex"), or null.</summary>
        public static Texture2D MaterialTexture(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (materialTextures.TryGetValue(path, out var hit)) return hit;
            string key = path.ToLowerInvariant();
            if (materialTextures.TryGetValue(key, out hit)) return hit;
            int dot = key.LastIndexOf('.');
            return materialTextures[key] = Resources.Load<Texture2D>("vfx/" + (dot > key.LastIndexOf('/') ? key.Substring(0, dot) : key));
        }

        /// <summary>A gradient layer's ramp: 64x1 sRGB, bilinear, clamped or repeating as the layer says.</summary>
        public static Texture2D Gradient(TextureLayer layer)
        {
#if UNITY_EDITOR
            EnsureReloadHook();
#endif
            if (gradients.TryGetValue(layer.Gradient, out var t) && t != null) return t;
            t = new Texture2D(TextureLayer.GradientWidth, 1, TextureFormat.RGBA32, false, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = layer.ClampUVs ? TextureWrapMode.Clamp : TextureWrapMode.Repeat,
                hideFlags = HideFlags.DontUnloadUnusedAsset,
                name = "VFX gradient",
            };
            t.SetPixelData(layer.Gradient, 0);
            t.Apply(false, true);
            return gradients[layer.Gradient] = t;
        }
    }
}
