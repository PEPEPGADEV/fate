using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Fbt.Vfx;
using UnityEngine;
using UnityEngine.Rendering;
using Num = System.Numerics;
using ParticleSystem = Fbt.Vfx.ParticleSystem;
using Renderer = UnityEngine.Renderer;

namespace Fbt.View
{
    /// <summary>
    /// Draws C_OP_RenderModels as VRF does, with ordinary scene objects: one pooled copy of the model
    /// per instance <see cref="RenderModels.Fill"/> returns, placed, posed (legacy Animation sampled at
    /// the instance time) and drawn with the override material, tinted per instance.
    /// </summary>
    sealed class VfxModelDrawer
    {
        sealed class Pool
        {
            public readonly Dictionary<UnityParticleModel, List<Copy>> Copies = new Dictionary<UnityParticleModel, List<Copy>>();
            public readonly Dictionary<UnityParticleModel, int> Used = new Dictionary<UnityParticleModel, int>();
        }

        sealed class Copy
        {
            public GameObject Root;
            public Animation Animation;
            public Bodygroups Bodygroups;
            public Renderer[] Renderers;
            // Created by ChatGPT/Codex.
            public int Skin = -1;
            public Material[][] DefaultMaterials;
            public readonly Dictionary<int, PosedModelObject> Objects = new Dictionary<int, PosedModelObject>();
        }

        /// <summary>What an override material reads per instance: the dissolve threshold's variable.</summary>
        sealed class OverrideMaterial
        {
            public Material Material;
            public string ThresholdVariable;
            public bool ThresholdInverted;
            public float Threshold;
        }

        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int AlphaTestRefId = Shader.PropertyToID("_AlphaTestRef");
        static readonly int VfxTimeId = Shader.PropertyToID("_VfxTime");
        static readonly Regex FloatToken = new Regex(@"-?(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?");

        readonly Transform parent;
        readonly Shader shader;
        readonly Dictionary<RenderModels, Pool> pools = new Dictionary<RenderModels, Pool>();
        readonly Dictionary<string, OverrideMaterial> overrides = new Dictionary<string, OverrideMaterial>();
        readonly Dictionary<Material, Material> own = new Dictionary<Material, Material>();
        readonly List<ModelInstance> instances = new List<ModelInstance>();
        readonly List<float> materialVarValues = new List<float>();
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

        public VfxModelDrawer(Transform parent, Shader shader)
        {
            this.parent = parent;
            this.shader = shader;
        }

        /// <summary>Loads override/skin .vmat materials, textures and model geometry ahead of first render.</summary>
        public void Prewarm(RenderModels renderer)
        {
            if (renderer.OverrideMaterial != null) Override(renderer.OverrideMaterial);
            var models = renderer.ResolvedModels;
            for (int i = 0; i < models.Count; i++)
            {
                if (!(models[i] is UnityParticleModel upm)) continue;
                _ = upm.Geometry;
                for (int skin = 0; skin < upm.MaterialGroups.Count; skin++)
                {
                    string skinVmat = upm.MaterialForSkin(skin);
                    if (skinVmat != null) Override(skinVmat);
                }
                if (!pools.TryGetValue(renderer, out var pool)) pools[renderer] = pool = new Pool();
                if (!pool.Copies.TryGetValue(upm, out var copies) || copies.Count == 0)
                {
                    if (copies == null) pool.Copies[upm] = copies = new List<Copy>();
                    var c = Create(upm, renderer);
                    c.Root.SetActive(false);
                    copies.Add(c);
                }
            }
        }

        public void BeginFrame()
        {
            foreach (var pool in pools.Values) pool.Used.Clear();
        }

        public void EndFrame()
        {
            foreach (var pool in pools.Values)
            {
                foreach (var kv in pool.Copies)
                {
                    pool.Used.TryGetValue(kv.Key, out int used);
                    var list = kv.Value;
                    for (int i = used; i < list.Count; i++)
                        if (list[i].Root != null && list[i].Root.activeSelf) list[i].Root.SetActive(false);
                }
            }
        }

        /// <summary>Places every model instance of <paramref name="s"/> and its children; EndFrame hides leftovers.</summary>
        // shortcut: GameObjects draw once for every camera, so the distance fade uses the main camera's view.
        public void Draw(ParticleSystem s, RenderContext context, bool visible)
        {
            var renderers = s.Definition.Renderers;
            for (int rIdx = 0; rIdx < renderers.Count; rIdx++)
            {
                if (!(renderers[rIdx] is RenderModels renderer)) continue;
                if (!pools.TryGetValue(renderer, out var pool)) pools[renderer] = pool = new Pool();
                if (visible && !s.Disabled && renderer.Draws(s)) renderer.Fill(s, context, instances, materialVarValues);
                else { instances.Clear(); materialVarValues.Clear(); }
                for (int i = 0; i < instances.Count; i++) BindControlPoints(s, instances[i], Place(pool, renderer, s, instances[i]));
            }
            var children = s.Children;
            for (int i = 0; i < children.Count; i++) Draw(children[i], context, visible);
        }

        /// <summary>
        /// VRF RenderModels.BindControlPoints: the control points C_OP_SetControlPointsToModelParticles binds to
        /// this instance's particle take its model. Their place on an attachment is set by the operator itself
        /// during the step (<see cref="UnityParticleModel.TryAttachment"/>).
        /// </summary>
        // shortcut: the bound object reports the pose's sequence at rate 1 (VRF: the node's playback rate).
        void BindControlPoints(ParticleSystem s, in ModelInstance instance, Copy copy)
        {
            if (copy == null) return;
            foreach (var op in s.Definition.Operators)
            {
                if (!(op is SetControlPointsToModelParticles binding)) continue;
                int offset = instance.ParticleIndex - binding.FirstSourcePoint;
                if (offset < 0 || offset >= binding.ActiveCount(s.Particles.Count)) continue;
                int index = binding.FirstControlPoint + offset;
                if (!copy.Objects.TryGetValue(instance.Sequence, out var modelObject))
                    copy.Objects[instance.Sequence] = modelObject = new PosedModelObject(copy.Root.transform, instance.Model, instance.Sequence);
                s.SetControlPointModel(index, instance.Model, modelObject);
            }
        }

        /// <summary>A pooled copy as the object a control point is bound to: its scale and the sequence it is posed in.</summary>
        sealed class PosedModelObject : IParticleModelObject
        {
            // Created by ChatGPT/Codex: a pooled, sampled model also exposes the pose its particles follow.
            readonly UnityParticleModel model;
            readonly Transform[] bones;
            public IParticleModel Model => model;
            public System.Numerics.Matrix4x4 Transform => UnityParticleModel.SourceTransform(root);
            public void GetBonePose(System.Numerics.Matrix4x4[] pose) => model.GetPose(root, bones, pose);
            readonly Transform root;
            readonly float prefabScale;
            public PosedModelObject(Transform root, IParticleModel model, int sequence)
            {
                this.root = root;
                this.model = (UnityParticleModel)model;
                bones = this.model.FindBones(root);
                var p = (model as UnityParticleModel)?.Prefab.transform.localScale ?? Vector3.one;
                prefabScale = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y), Mathf.Abs(p.z));
                SequenceIndex = sequence;
            }
            public float Scale
            {
                get
                {
                    var s = root.lossyScale;
                    return Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)) / (prefabScale > 0f ? prefabScale : 1f);
                }
            }
            public int SequenceIndex { get; }
            public float SequenceRate => 1f;
        }

        Copy Place(Pool pool, RenderModels renderer, ParticleSystem s, in ModelInstance instance)
        {
            if (!(instance.Model is UnityParticleModel model)) return null;
            if (!pool.Copies.TryGetValue(model, out var copies)) pool.Copies[model] = copies = new List<Copy>();
            pool.Used.TryGetValue(model, out int used);
            if (used == copies.Count) copies.Add(Create(model, renderer));
            pool.Used[model] = used + 1;
            var copy = copies[used];
            copy.Root.SetActive(true);
            SetTransform(copy.Root.transform, instance.Transform);
            string skinPath = renderer.OverrideMaterial == null ? model.MaterialForSkin(instance.Skin) : null;
            // Created by ChatGPT/Codex: a selected Source skin replaces the prefab's own material.
            if (renderer.OverrideMaterial == null && copy.Skin != instance.Skin)
            {
                copy.Skin = instance.Skin;
                var skinMat = skinPath != null ? Override(skinPath).Material : null;
                for (int i = 0; i < copy.Renderers.Length; i++)
                {
                    if (skinMat != null)
                    {
                        var mats = copy.Renderers[i].sharedMaterials;
                        for (int m = 0; m < mats.Length; m++) mats[m] = skinMat;
                        copy.Renderers[i].sharedMaterials = mats;
                    }
                    else copy.Renderers[i].sharedMaterials = copy.DefaultMaterials[i];
                }
            }

            if (instance.Sequence >= 0 && copy.Animation != null)
            {
                var clip = model.Clip(instance.Sequence);
                var state = copy.Animation[clip.name];
                if (state != null)
                {
                    copy.Bodygroups?.ApplyAt(clip, instance.Time);
                    state.enabled = true;
                    state.weight = 1f;
                    state.time = instance.Time;
                    copy.Animation.Sample();
                    state.enabled = false;
                }
            }

            bool draw = instance.Visible && instance.Alpha > 0.001f;
            if (copy.Bodygroups != null) copy.Bodygroups.SetMeshHidden(!draw, copy.Renderers);
            else for (int i = 0; i < copy.Renderers.Length; i++) copy.Renderers[i].enabled = draw;
            if (!draw) return copy;

            string activeOverride = renderer.OverrideMaterial ?? skinPath;
            var material = activeOverride != null ? Override(activeOverride) : null;
            block.Clear();
            block.SetColor(TintId, new Color(instance.Tint.X, instance.Tint.Y, instance.Tint.Z, 1f));
            block.SetFloat(AlphaId, instance.Alpha);
            block.SetFloat(VfxTimeId, s.Age);
            if (material != null)
            {
                float threshold = material.Threshold;
                if (material.ThresholdVariable != null)
                    for (int v = 0; v < renderer.MaterialVars.Count; v++)
                        if (renderer.MaterialVars[v].Name == material.ThresholdVariable)
                        {
                            float value = materialVarValues[instance.MaterialVarStart + v];
                            threshold = material.ThresholdInverted ? 1f - value : value;
                        }
                block.SetFloat(AlphaTestRefId, threshold);
            }
            foreach (var r in copy.Renderers) r.SetPropertyBlock(block);
            return copy;
        }

        Copy Create(UnityParticleModel model, RenderModels renderer)
        {
            var root = Object.Instantiate(model.Prefab, parent);
            root.name = "VFX model " + model.Prefab.name;
            var anim = root.GetComponent<Animation>();
            if (anim != null) { anim.playAutomatically = false; anim.Stop(); }
            // Clips carry bodygroup events; ApplyAt drives visibility while keeping stray animation events quiet.
            var bg = root.GetComponent<Bodygroups>();
            if (bg == null) bg = root.AddComponent<Bodygroups>();
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            bg.Init(renderers);
            var material = renderer.OverrideMaterial != null ? Override(renderer.OverrideMaterial) : null;
            foreach (var r in renderers)
            {
                // The imported materials are never translucent, so an override replaces them all
                // whatever m_bOverrideTranslucentMaterials says. Without one, each own material gets
                // a copy that fades with the particle alpha (VRF keeps them opaque; Dota fades them).
                var mats = r.sharedMaterials;
                for (int m = 0; m < mats.Length; m++) mats[m] = material != null ? material.Material : Own(mats[m]);
                r.sharedMaterials = mats;
                if (renderer.DisableShadows) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            // shortcut: m_nLOD and m_szRenderAttribute are not applied: imported models have one LOD and no Source shader combos.
            // Created by ChatGPT/Codex: restore own materials when switching from a mapped skin to the default.
            var defaults = new Material[renderers.Length][];
            for (int i = 0; i < renderers.Length; i++) defaults[i] = renderers[i].sharedMaterials;
            return new Copy { Root = root, Animation = anim, Bodygroups = bg, Renderers = renderers, DefaultMaterials = defaults };
        }

        /// <summary>
        /// Source model-to-world (row vectors) to a Unity transform: Unity local → Source local
        /// (<see cref="UnityParticleModel.ToSourceLocal"/>), the particle's transform, Source world → Unity.
        /// </summary>
        // shortcut: a shear (non-uniform scale under a later turn) is dropped; no effect here combines them.
        static void SetTransform(Transform t, Num.Matrix4x4 sourceTransform)
        {
            float toSource = 1f / WorldScale.MetersPerUnit, toUnity = WorldScale.MetersPerUnit;
            var unityToSource = new Num.Matrix4x4(0f, -toSource, 0f, 0f, 0f, 0f, toSource, 0f, toSource, 0f, 0f, 0f, 0f, 0f, 0f, 1f);
            var sourceToUnity = new Num.Matrix4x4(toUnity, 0f, 0f, 0f, 0f, 0f, toUnity, 0f, 0f, toUnity, 0f, 0f, 0f, 0f, 0f, 1f);
            var m = unityToSource * sourceTransform * sourceToUnity;
            var right = new Vector3(m.M11, m.M12, m.M13);
            var up = new Vector3(m.M21, m.M22, m.M23);
            var forward = new Vector3(m.M31, m.M32, m.M33);
            t.position = new Vector3(m.M41, m.M42, m.M43);
            if (forward.sqrMagnitude < 1e-12f || up.sqrMagnitude < 1e-12f) { t.localScale = Vector3.zero; return; }
            float signX = Vector3.Dot(Vector3.Cross(up, forward), right) < 0f ? -1f : 1f;
            t.rotation = Quaternion.LookRotation(forward, up);
            t.localScale = new Vector3(signX * right.magnitude, up.magnitude, forward.magnitude);
        }

        /// <summary>
        /// The override material: the addon's own .vmat when the importer brought it (hero.vfx with an
        /// alpha test, global_lit_simple translucent), otherwise the ghost stand-in for a Dota stock one.
        /// </summary>
        OverrideMaterial Override(string vmatPath)
        {
            if (overrides.TryGetValue(vmatPath, out var hit)) return hit;
            var o = new OverrideMaterial { Material = new Material(shader) { name = "VFX model " + vmatPath } };
            var m = o.Material;
            string text = VfxLibrary.Vmat(vmatPath);
            var keys = new Dictionary<string, string>();
            if (text != null)
                foreach (Match k in Regex.Matches(text, "^\\s*\"?(\\w+)\"?\\s+(?:\"([^\"]*)\"|(\\S+))", RegexOptions.Multiline))
                    keys[k.Groups[1].Value] = k.Groups[2].Success ? k.Groups[2].Value : k.Groups[3].Value;
            keys.TryGetValue("shader", out var vfx);
            bool On(string key) => keys.TryGetValue(key, out var v) && v == "1";
            float F(string key, float def) => keys.TryGetValue(key, out var v) && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var f) ? f : def;
            Vector4 V(string key, Vector4 def)
            {
                if (!keys.TryGetValue(key, out var v)) return def;
                var n = FloatToken.Matches(v);
                var r = def;
                for (int i = 0; i < Mathf.Min(4, n.Count); i++) r[i] = float.Parse(n[i].Value, CultureInfo.InvariantCulture);
                return r;
            }
            Texture2D Tex(string key) => keys.TryGetValue(key, out var p) ? VfxLibrary.MaterialTexture(p) : null;
            var scale = V("g_vTexCoordScale", new Vector4(1f, 1f, 0f, 0f));
            var offset = V("g_vTexCoordOffset", Vector4.zero);
            m.SetVector("_TexScaleOffset", new Vector4(scale.x, scale.y, offset.x, offset.y));
            // Created by ChatGPT/Codex: the stock sphere's shield skin rotates UVs and draws both faces.
            m.SetFloat("_TexRotation", F("g_flTexCoordRotation", 0f) * Mathf.Deg2Rad);
            m.SetFloat("_Cull", On("F_RENDER_BACKFACES") ? 0f : 2f);

            if (vfx != null && vfx.StartsWith("hero") && On("F_ALPHA_TEST"))
            {
                m.EnableKeyword("_MODE_DISSOLVE");
                m.SetTexture("_BaseMap", Tex("TextureColor"));
                m.SetTexture("_MaskMap", Tex("TextureTranslucency"));
                Blend(m, BlendMode.One, BlendMode.Zero, true, (int)RenderQueue.AlphaTest);
                o.Threshold = F("g_flAlphaTestReference", 0f);
                // DynamicParams: "return 1 - $VAR;" or "return $VAR;".
                var dyn = Regex.Match(text, "g_flAlphaTestReference\\s+\"return\\s+(1\\s*-\\s*)?(\\$\\w+)\\s*;\"");
                if (dyn.Success) { o.ThresholdVariable = dyn.Groups[2].Value; o.ThresholdInverted = dyn.Groups[1].Success; }
            }
            else if (vfx != null && (vfx.StartsWith("global_lit_simple") || vfx.StartsWith("hero")) && On("F_TRANSLUCENT"))
            {
                m.EnableKeyword("_MODE_TEXTURED");
                m.SetTexture("_BaseMap", Tex("TextureColor"));
                m.SetTexture("_MaskMap", Tex("TextureTranslucency"));
                var direction = V("g_vScrollUvDirection", Vector4.zero);
                m.SetVector("_Scroll", On("F_SCROLL_UV") ? direction * F("g_flScrollUvSpeed", 0f) : Vector4.zero);
                m.SetColor("_ColorTint", (Color)V("g_vColorTint", Vector4.one));
                m.SetFloat("_Opacity", F("g_flOpacityScale", 1f));
                bool additive = On("F_ADDITIVE_BLEND");
                Blend(m, BlendMode.One, additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha, false, (int)RenderQueue.Transparent);
            }
            // Created by ChatGPT/Codex: opaque override materials (e.g. Rin's gem, Charlie bullet) draw their base texture and fade with particle alpha.
            else if (vfx != null && (vfx.StartsWith("global_lit_simple") || vfx.StartsWith("hero")) && Tex("TextureColor") is Texture2D baseMap)
            {
                m.EnableKeyword("_MODE_TEXTURED");
                m.SetTexture("_BaseMap", baseMap);
                m.SetColor("_ColorTint", (Color)V("g_vColorTint", Vector4.one));
                m.SetFloat("_TexAlpha", 0f);
                Blend(m, BlendMode.One, BlendMode.OneMinusSrcAlpha, false, (int)RenderQueue.Transparent);
                m.SetShaderPassEnabled("SRPDefaultUnlit", true);
            }
            else
            {
                if (text != null) Debug.Log($"VFX: override material {vmatPath} ({vfx}) drawn as the ghost stand-in");
                m.EnableKeyword("_MODE_GHOST");
                Blend(m, BlendMode.One, BlendMode.OneMinusSrcAlpha, false, (int)RenderQueue.Transparent);
            }
            return overrides[vmatPath] = o;
        }

        /// <summary>
        /// A model's own material as drawn by a particle: its base map and colour, tinted and faded by
        /// the particle, with the depth pre-pass so a faded model does not show its own inside.
        /// </summary>
        // shortcut: own materials lose URP Lit shading (normal maps, shadows cast and received) for the
        // particles' neutral light; switch back to the original material when the alpha is 1 if it shows.
        Material Own(Material source)
        {
            if (source == null) return null;
            if (own.TryGetValue(source, out var hit)) return hit;
            var m = new Material(shader) { name = "VFX model " + source.name };
            m.EnableKeyword("_MODE_TEXTURED");
            if (source.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", source.GetTexture("_BaseMap"));
            if (source.HasProperty("_BaseColor")) m.SetColor("_ColorTint", source.GetColor("_BaseColor"));
            m.SetFloat("_TexAlpha", 0f);
            Blend(m, BlendMode.One, BlendMode.OneMinusSrcAlpha, false, (int)RenderQueue.Transparent);
            m.SetShaderPassEnabled("SRPDefaultUnlit", true);
            return own[source] = m;
        }

        static void Blend(Material m, BlendMode src, BlendMode dst, bool zwrite, int queue)
        {
            m.SetShaderPassEnabled("SRPDefaultUnlit", false);
            m.SetFloat("_SrcBlend", (float)src);
            m.SetFloat("_DstBlend", (float)dst);
            m.SetFloat("_ZWrite", zwrite ? 1f : 0f);
            m.renderQueue = queue;
        }

        /// <summary>Destroys all pooled model copies and dynamically created materials.</summary>
        public void Dispose()
        {
            foreach (var pool in pools.Values)
                foreach (var list in pool.Copies.Values)
                    foreach (var c in list) if (c.Root != null) Object.Destroy(c.Root);
            pools.Clear();
            foreach (var o in overrides.Values) if (o.Material != null) Object.Destroy(o.Material);
            overrides.Clear();
            foreach (var m in own.Values) if (m != null) Object.Destroy(m);
            own.Clear();
        }
    }
}
