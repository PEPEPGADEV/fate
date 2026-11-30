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
        static readonly Dictionary<string, MdxDefinition> mdxDefinitions = new Dictionary<string, MdxDefinition>();
        static readonly Dictionary<string, Texture2D> wc3Textures = new Dictionary<string, Texture2D>();

        /// <summary>Loads and caches an imported Warcraft 3 .mdx model definition from Resources/wc3.</summary>
        public static MdxDefinition Mdx(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string normalized = MdxPath.Normalize(path);
            if (mdxDefinitions.TryGetValue(normalized, out var def)) return def;
            string stem = MdxPath.StripExtension(normalized);
            var bytes = Resources.Load<TextAsset>("wc3/" + stem + ".mdx");
            if (bytes == null)
            {
                Debug.LogWarning($"VFX: no imported WC3 model {normalized}");
                return mdxDefinitions[normalized] = null;
            }
            def = MdxDefinition.Parse(normalized, bytes.bytes);
            if (def.UnsupportedChunks.Count > 0)
                Debug.Log($"VFX {normalized}: skipping unsupported {string.Join(", ", def.UnsupportedChunks)}");
            return mdxDefinitions[normalized] = def;
        }

        /// <summary>Loads and caches an imported Warcraft 3 texture by normalized stem (without extension) from Resources/wc3.</summary>
        public static Texture2D Wc3Texture(string normalizedStem)
        {
            if (string.IsNullOrEmpty(normalizedStem)) return null;
            string key = MdxPath.StripExtension(normalizedStem);
            if (wc3Textures.TryGetValue(key, out var tex) && tex != null) return tex;
            bool hadEntry = wc3Textures.ContainsKey(key);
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
            if (tex == null && !hadEntry) Debug.LogWarning($"VFX: no imported WC3 texture {key}");
            return wc3Textures[key] = tex;
        }

        public static ParticleSystemDefinition Definition(string path)
        {
            path = path.ToLowerInvariant();
            if (definitions.TryGetValue(path, out var def)) return def;
            definitions[path] = null; // guards against child cycles
            var text = Resources.Load<TextAsset>("vfx/" + path);
            if (text == null) { Debug.LogWarning($"VFX: no imported effect {path}"); return null; }
            def = new ParticleSystemDefinition(path, text.text, Definition);
            def.ResolveModels(Model);
            def.ResolveSheets(SheetFunc);
            if (def.Unsupported.Count > 0) Debug.Log($"VFX {path}: skipping unsupported {string.Join(", ", def.Unsupported)}");
            definitions[path] = def;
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
            string key = vtexPath.ToLowerInvariant();
            if (textures.TryGetValue(key, out var hit)) return hit;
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
        static readonly Dictionary<string, string> vmats = new Dictionary<string, string>();
        static readonly Dictionary<string, Texture2D> materialTextures = new Dictionary<string, Texture2D>();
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
            foreach (var g in gradients.Values) if (g != null) Object.DestroyImmediate(g);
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
            string key = vmatPath.ToLowerInvariant();
            if (vmats.TryGetValue(key, out var hit)) return hit;
            var asset = Resources.Load<TextAsset>("vfx/" + key);
            return vmats[key] = asset != null ? asset.text : null;
        }

        /// <summary>An imported texture by its Source path ("materials/x.png" or ".vtex"), or null.</summary>
        public static Texture2D MaterialTexture(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string key = path.ToLowerInvariant();
            if (materialTextures.TryGetValue(key, out var hit)) return hit;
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
