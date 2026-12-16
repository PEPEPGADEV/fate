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
        sealed class Copy
        {
            public GameObject Root;
            public Animation Animation;
            public AnimationState[] States;
            public Bodygroups Bodygroups;
            public Renderer[] Renderers;
            public ShadowCastingMode[] DefaultShadowModes;
            public bool ShadowsDisabled;
            public string ActiveOverride;
            public int Skin = -1;
            public bool ActiveOpaque;
            public Material[][] DefaultMaterials;
            public Material[][] DefaultOpaqueMaterials;
            public OverrideMaterial[] DefaultOverrides;
            public bool DefaultHasScroll;
            public Dictionary<int, Material[][]> SkinMaterials;
            public Dictionary<int, Material[][]> SkinOpaqueMaterials;
            public Dictionary<string, Material[][]> OverrideMaterials;
            public Dictionary<string, Material[][]> OverrideOpaqueMaterials;
            public int LastSequence = -2;
            public float LastTime = float.NaN;
            public int LastBodygroupSequence = -2;
            public float LastBodygroupTime = float.NaN;
            public bool HasMeshHidden;
            public bool MeshHidden;
            public ulong LastMeshGroupMask;
            public Num.Matrix4x4 LastTransform;
            public bool HasLastTransform;
            public bool HasLastProps;
            public Num.Vector3 LastTint;
            public float LastAlpha;
            public float LastThreshold;
            public float LastVfxTime;
            public readonly Dictionary<int, SceneModelObject> Objects = new Dictionary<int, SceneModelObject>();
        }

        /// <summary>What an override material reads per instance: the dissolve threshold's variable.</summary>
        sealed class OverrideMaterial
        {
            public Material Material;
            public Material OpaqueMaterial;
            public string ThresholdVariable;
            public bool ThresholdInverted;
            public float Threshold;
            public bool HasScroll;
        }

        const int PrewarmCopiesPerModel = 2;

        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int AlphaTestRefId = Shader.PropertyToID("_AlphaTestRef");
        static readonly int VfxTimeId = Shader.PropertyToID("_VfxTime");
        static readonly int SelfIllumId = Shader.PropertyToID("_SelfIllum");
        static readonly Regex FloatToken = new Regex(@"-?(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?");

        readonly Transform parent;
        readonly Shader shader;
        readonly Dictionary<UnityParticleModel, List<Copy>> copiesByModel = new Dictionary<UnityParticleModel, List<Copy>>();
        readonly Dictionary<UnityParticleModel, int> usedByModel = new Dictionary<UnityParticleModel, int>();
        readonly Dictionary<string, OverrideMaterial> overrides = new Dictionary<string, OverrideMaterial>();
        readonly Dictionary<Material, Material> own = new Dictionary<Material, Material>();
        readonly Dictionary<Material, Material> ownOpaque = new Dictionary<Material, Material>();
        readonly Dictionary<ParticleSystemDefinition, bool> hasBindings = new Dictionary<ParticleSystemDefinition, bool>();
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
                for (int r = 0; r < upm.RendererMaterialCount; r++)
                {
                    string rVmat = upm.RendererMaterial(r);
                    if (rVmat != null) Override(rVmat);
                }
                if (!copiesByModel.TryGetValue(upm, out var copies))
                    copiesByModel[upm] = copies = new List<Copy>(PrewarmCopiesPerModel);
                while (copies.Count < PrewarmCopiesPerModel)
                {
                    var c = Create(upm);
                    if (c.Root.activeSelf) c.Root.SetActive(false);
                    copies.Add(c);
                }
            }
        }

        public void BeginFrame() => usedByModel.Clear();

        public void EndFrame()
        {
            foreach (var kv in copiesByModel)
            {
                usedByModel.TryGetValue(kv.Key, out int used);
                var list = kv.Value;
                for (int i = used; i < list.Count; i++)
                    if (list[i].Root != null && list[i].Root.activeSelf) list[i].Root.SetActive(false);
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
                ClearBoundControlPoints(s);
                if (visible && !s.Disabled && renderer.Draws(s)) renderer.Fill(s, context, instances, materialVarValues);
                else { instances.Clear(); materialVarValues.Clear(); }
                bool hasBind = HasBindings(s.Definition);
                for (int i = 0; i < instances.Count; i++)
                {
                    var inst = instances[i];
                    bool draw = inst.Visible && inst.Alpha > 0.001f;
                    if (!draw && !hasBind) continue;
                    var copy = Place(renderer, s, in inst, draw);
                    if (hasBind) BindControlPoints(s, in inst, copy);
                }
            }
            var children = s.Children;
            for (int i = 0; i < children.Count; i++) Draw(children[i], context, visible);
        }

        bool HasBindings(ParticleSystemDefinition def)
        {
            if (hasBindings.TryGetValue(def, out bool has)) return has;
            var ops = def.Operators;
            for (int i = 0; i < ops.Count; i++)
                if (ops[i] is SetControlPointsToModelParticles)
                    return hasBindings[def] = true;
            return hasBindings[def] = false;
        }

        void ClearBoundControlPoints(ParticleSystem s)
        {
            if (!HasBindings(s.Definition)) return;
            var ops = s.Definition.Operators;
            for (int i = 0; i < ops.Count; i++)
            {
                if (!(ops[i] is SetControlPointsToModelParticles binding)) continue;
                int count = binding.MaxBoundCount;
                for (int k = 0; k < count; k++)
                    s.SetControlPointModel(binding.FirstControlPoint + k, null, null);
            }
        }

        /// <summary>
        /// VRF RenderModels.BindControlPoints: the control points C_OP_SetControlPointsToModelParticles binds to
        /// this instance's particle take its model. Their place on an attachment is set by the operator itself
        /// during the step (<see cref="UnityParticleModel.TryAttachment"/>).
        /// </summary>
        // shortcut: the bound object reports the pose's sequence at rate 1 (VRF: the node's playback rate).
        void BindControlPoints(ParticleSystem s, in ModelInstance instance, Copy copy)
        {
            if (copy == null || !HasBindings(s.Definition) || !(instance.Model is UnityParticleModel upm)) return;
            var ops = s.Definition.Operators;
            for (int i = 0; i < ops.Count; i++)
            {
                if (!(ops[i] is SetControlPointsToModelParticles binding)) continue;
                int offset = instance.ParticleIndex - binding.FirstSourcePoint;
                if (offset < 0 || offset >= binding.ActiveCount(s.Particles.Count)) continue;
                int index = binding.FirstControlPoint + offset;
                if (!copy.Objects.TryGetValue(instance.Sequence, out var modelObject))
                    copy.Objects[instance.Sequence] = modelObject = new SceneModelObject(upm, copy.Root.transform, instance.Sequence);
                s.SetControlPointModel(index, instance.Model, modelObject);
            }
        }

        Copy Place(RenderModels renderer, ParticleSystem s, in ModelInstance instance, bool draw)
        {
            if (!(instance.Model is UnityParticleModel model)) return null;
            if (!copiesByModel.TryGetValue(model, out var copies)) copiesByModel[model] = copies = new List<Copy>();
            usedByModel.TryGetValue(model, out int used);
            if (used == copies.Count) copies.Add(Create(model));
            usedByModel[model] = used + 1;
            var copy = copies[used];
            bool activated = !copy.Root.activeSelf;
            if (activated) copy.Root.SetActive(true);
            if (!copy.HasLastTransform || copy.LastTransform != instance.Transform)
            {
                SetTransform(copy.Root.transform, instance.Transform);
                copy.LastTransform = instance.Transform;
                copy.HasLastTransform = true;
            }

            if (instance.Sequence >= 0 && copy.Animation != null && copy.States != null
                && (uint)instance.Sequence < (uint)copy.States.Length
                && (copy.LastSequence != instance.Sequence || copy.LastTime != instance.Time))
            {
                var state = copy.States[instance.Sequence];
                if (state != null)
                {
                    state.enabled = true;
                    state.weight = 1f;
                    state.time = instance.Time;
                    copy.Animation.Sample();
                    state.enabled = false;
                }
                copy.LastSequence = instance.Sequence;
                copy.LastTime = instance.Time;
            }

            bool hide = !draw;
            ulong mask = hide ? 0UL : (model.MeshGroupCount > 1 ? instance.MeshGroupMask : ulong.MaxValue);
            bool visibilityChanged = !copy.HasMeshHidden || copy.MeshHidden != hide || copy.LastMeshGroupMask != mask;
            if (visibilityChanged)
            {
                if (copy.Bodygroups != null && model.MeshGroupCount <= 1) copy.Bodygroups.SetMeshHidden(hide, copy.Renderers);
                else
                    for (int i = 0; i < copy.Renderers.Length; i++)
                        copy.Renderers[i].enabled = !hide && (model.MeshGroupCount <= 1 || (i < 64 && ((mask >> i) & 1UL) != 0));
                copy.MeshHidden = hide;
                copy.LastMeshGroupMask = mask;
                copy.HasMeshHidden = true;
            }
            if (!draw) return copy;

            if (copy.ShadowsDisabled != renderer.DisableShadows)
            {
                copy.ShadowsDisabled = renderer.DisableShadows;
                for (int i = 0; i < copy.Renderers.Length; i++)
                    copy.Renderers[i].shadowCastingMode = renderer.DisableShadows ? ShadowCastingMode.Off : copy.DefaultShadowModes[i];
            }

            bool bodygroupsChanged = false;
            if (instance.Sequence >= 0 && copy.Bodygroups != null && copy.Animation != null && copy.States != null
                && (uint)instance.Sequence < (uint)copy.States.Length && copy.States[instance.Sequence] != null
                && (copy.LastBodygroupSequence != instance.Sequence || copy.LastBodygroupTime != instance.Time))
            {
                copy.Bodygroups.ApplyAt(model.Clip(instance.Sequence), instance.Time);
                copy.LastBodygroupSequence = instance.Sequence;
                copy.LastBodygroupTime = instance.Time;
                bodygroupsChanged = true;
            }

            string overridePath = renderer.OverrideMaterial;
            string skinPath = overridePath == null ? model.MaterialForSkin(instance.Skin) : null;
            string activeOverride = overridePath ?? skinPath;
            var singleMat = activeOverride != null ? Override(activeOverride) : null;
            bool wantOpaque = instance.Alpha >= 0.999f;
            bool effectiveOpaque = wantOpaque && (singleMat != null ? singleMat.OpaqueMaterial != null : copy.DefaultOpaqueMaterials != null);

            bool overrideChanged = !string.Equals(copy.ActiveOverride, overridePath, System.StringComparison.Ordinal);
            bool skinChanged = overridePath == null && (overrideChanged || copy.Skin != instance.Skin);
            bool opaqueChanged = copy.ActiveOpaque != effectiveOpaque;
            bool materialsChanged = overrideChanged || skinChanged || opaqueChanged;

            if (overrideChanged)
            {
                copy.ActiveOverride = overridePath;
                copy.Skin = -1;
            }
            if (overridePath == null) copy.Skin = instance.Skin;

            if (materialsChanged)
            {
                copy.ActiveOpaque = effectiveOpaque;
                if (overridePath != null)
                {
                    var dict = effectiveOpaque
                        ? (copy.OverrideOpaqueMaterials ?? (copy.OverrideOpaqueMaterials = new Dictionary<string, Material[][]>()))
                        : (copy.OverrideMaterials ?? (copy.OverrideMaterials = new Dictionary<string, Material[][]>()));
                    if (!dict.TryGetValue(overridePath, out var ovMats))
                    {
                        ovMats = BuildUniformMaterials(copy, effectiveOpaque ? singleMat.OpaqueMaterial : singleMat.Material);
                        dict[overridePath] = ovMats;
                    }
                    for (int i = 0; i < copy.Renderers.Length; i++)
                        copy.Renderers[i].sharedMaterials = ovMats[i];
                }
                else if (skinPath != null)
                {
                    var dict = effectiveOpaque
                        ? (copy.SkinOpaqueMaterials ?? (copy.SkinOpaqueMaterials = new Dictionary<int, Material[][]>()))
                        : (copy.SkinMaterials ?? (copy.SkinMaterials = new Dictionary<int, Material[][]>()));
                    if (!dict.TryGetValue(instance.Skin, out var skinMats))
                    {
                        skinMats = BuildUniformMaterials(copy, effectiveOpaque ? singleMat.OpaqueMaterial : singleMat.Material);
                        dict[instance.Skin] = skinMats;
                    }
                    for (int i = 0; i < copy.Renderers.Length; i++)
                        copy.Renderers[i].sharedMaterials = skinMats[i];
                }
                else
                {
                    var mats = effectiveOpaque ? copy.DefaultOpaqueMaterials : copy.DefaultMaterials;
                    for (int i = 0; i < copy.Renderers.Length; i++)
                        copy.Renderers[i].sharedMaterials = mats[i];
                }
            }

            if (activated || visibilityChanged || bodygroupsChanged || materialsChanged)
                copy.HasLastProps = false;

            if (singleMat == null && copy.DefaultOverrides != null)
            {
                bool needsTime = copy.DefaultHasScroll;
                float vfxTime = needsTime ? s.Age : 0f;
                if (!copy.HasLastProps || copy.LastTint != instance.Tint || copy.LastAlpha != instance.Alpha
                    || renderer.MaterialVars.Count > 0 || (needsTime && copy.LastVfxTime != vfxTime))
                {
                    for (int i = 0; i < copy.Renderers.Length; i++)
                    {
                        if (!copy.Renderers[i].enabled) continue;
                        var ov = copy.DefaultOverrides[i];
                        float thr = ov != null ? EvalThreshold(renderer, in instance, ov) : 0f;
                        FillPropertyBlock(in instance, ov != null, thr, ov != null && ov.HasScroll ? s.Age : 0f);
                        copy.Renderers[i].SetPropertyBlock(block);
                    }
                    copy.LastTint = instance.Tint;
                    copy.LastAlpha = instance.Alpha;
                    copy.LastVfxTime = vfxTime;
                    copy.HasLastProps = true;
                }
            }
            else
            {
                bool hasMat = singleMat != null;
                float threshold = hasMat ? EvalThreshold(renderer, in instance, singleMat) : 0f;
                bool needsTime = hasMat && singleMat.HasScroll;
                float vfxTime = needsTime ? s.Age : 0f;
                if (!copy.HasLastProps || copy.LastTint != instance.Tint || copy.LastAlpha != instance.Alpha
                    || (hasMat && copy.LastThreshold != threshold) || (needsTime && copy.LastVfxTime != vfxTime))
                {
                    FillPropertyBlock(in instance, hasMat, threshold, vfxTime);
                    for (int i = 0; i < copy.Renderers.Length; i++)
                        if (copy.Renderers[i].enabled) copy.Renderers[i].SetPropertyBlock(block);
                    copy.LastTint = instance.Tint;
                    copy.LastAlpha = instance.Alpha;
                    copy.LastThreshold = threshold;
                    copy.LastVfxTime = vfxTime;
                    copy.HasLastProps = true;
                }
            }
            return copy;
        }

        float EvalThreshold(RenderModels renderer, in ModelInstance instance, OverrideMaterial material)
        {
            float threshold = material.Threshold;
            if (material.ThresholdVariable != null)
                for (int v = 0; v < renderer.MaterialVars.Count; v++)
                    if (renderer.MaterialVars[v].Name == material.ThresholdVariable)
                    {
                        float value = materialVarValues[instance.MaterialVarStart + v];
                        threshold = material.ThresholdInverted ? 1f - value : value;
                    }
            return threshold;
        }

        void FillPropertyBlock(in ModelInstance instance, bool setAlphaTestRef, float threshold, float vfxTime)
        {
            block.Clear();
            block.SetColor(TintId, new Color(instance.Tint.X, instance.Tint.Y, instance.Tint.Z, 1f));
            block.SetFloat(AlphaId, instance.Alpha);
            block.SetFloat(VfxTimeId, vfxTime);
            if (setAlphaTestRef) block.SetFloat(AlphaTestRefId, threshold);
        }

        static Material[][] BuildUniformMaterials(Copy copy, Material mat)
        {
            var result = new Material[copy.Renderers.Length][];
            for (int i = 0; i < copy.Renderers.Length; i++)
            {
                int count = copy.DefaultMaterials[i].Length;
                var arr = new Material[count];
                for (int m = 0; m < count; m++) arr[m] = mat;
                result[i] = arr;
            }
            return result;
        }

        Copy Create(UnityParticleModel model)
        {
            var root = Object.Instantiate(model.Prefab, parent);
            root.name = "VFX model " + model.Prefab.name;
            var anim = root.GetComponent<Animation>();
            AnimationState[] states = null;
            if (anim != null)
            {
                anim.playAutomatically = false;
                anim.Stop();
                var seqs = model.Sequences;
                if (seqs.Count > 0)
                {
                    states = new AnimationState[seqs.Count];
                    for (int i = 0; i < seqs.Count; i++) states[i] = anim[seqs[i]];
                }
            }
            // Clips carry bodygroup events; ApplyAt drives visibility while keeping stray animation events quiet.
            var bg = root.GetComponent<Bodygroups>();
            if (bg == null) bg = root.AddComponent<Bodygroups>();
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            bg.Init(renderers);
            var defaults = new Material[renderers.Length][];
            Material[][] defaultOpaques = null;
            OverrideMaterial[] defaultOverrides = null;
            bool defaultHasScroll = false;
            var shadowModes = new ShadowCastingMode[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                shadowModes[i] = r.shadowCastingMode;
                string rVmat = model.RendererMaterial(i);
                var srcMats = r.sharedMaterials;
                var mats = new Material[srcMats.Length];
                Material[] opMats = null;
                if (rVmat != null)
                {
                    var ov = Override(rVmat);
                    if (defaultOverrides == null) defaultOverrides = new OverrideMaterial[renderers.Length];
                    defaultOverrides[i] = ov;
                    if (ov.HasScroll) defaultHasScroll = true;
                    for (int m = 0; m < mats.Length; m++) mats[m] = ov.Material;
                    if (ov.OpaqueMaterial != null)
                    {
                        opMats = new Material[srcMats.Length];
                        for (int m = 0; m < opMats.Length; m++) opMats[m] = ov.OpaqueMaterial;
                    }
                }
                else
                {
                    opMats = new Material[srcMats.Length];
                    // Each own material gets a copy that fades with particle alpha plus a single-pass opaque variant for alpha >= 0.999.
                    for (int m = 0; m < mats.Length; m++)
                    {
                        var orig = srcMats[m];
                        mats[m] = Own(orig);
                        opMats[m] = OwnOpaque(orig);
                    }
                }
                r.sharedMaterials = mats;
                defaults[i] = mats;
                if (opMats != null)
                {
                    if (defaultOpaques == null)
                    {
                        defaultOpaques = new Material[renderers.Length][];
                        for (int prev = 0; prev < i; prev++) defaultOpaques[prev] = defaults[prev];
                    }
                    defaultOpaques[i] = opMats;
                }
                else if (defaultOpaques != null)
                {
                    defaultOpaques[i] = mats;
                }
            }
            // shortcut: m_nLOD and m_szRenderAttribute are not applied: imported models have one LOD and no Source shader combos.
            return new Copy
            {
                Root = root, Animation = anim, States = states, Bodygroups = bg, Renderers = renderers,
                DefaultShadowModes = shadowModes, DefaultMaterials = defaults, DefaultOpaqueMaterials = defaultOpaques,
                DefaultOverrides = defaultOverrides, DefaultHasScroll = defaultHasScroll,
            };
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
            var pos = new Vector3(m.M41, m.M42, m.M43);
            if (forward.sqrMagnitude < 1e-12f || up.sqrMagnitude < 1e-12f)
            {
                t.position = pos;
                t.localScale = Vector3.zero;
                return;
            }
            float signX = Vector3.Dot(Vector3.Cross(up, forward), right) < 0f ? -1f : 1f;
            t.SetPositionAndRotation(pos, Quaternion.LookRotation(forward, up));
            t.localScale = new Vector3(signX * right.magnitude, up.magnitude, forward.magnitude);
        }

        /// <summary>
        /// The override material: the addon's own .vmat when the importer brought it (hero.vfx with an
        /// alpha test, global_lit_simple translucent), otherwise the ghost stand-in for a Dota stock one.
        /// </summary>
        OverrideMaterial Override(string vmatPath)
        {
            if (overrides.TryGetValue(vmatPath, out var hit)) return hit;
            var o = new OverrideMaterial { Material = new Material(shader) { name = "VFX model " + vmatPath, enableInstancing = true } };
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
            m.SetFloat("_TexRotation", F("g_flTexCoordRotation", 0f) * Mathf.Deg2Rad);
            m.SetFloat("_Cull", On("F_RENDER_BACKFACES") ? 0f : 2f);
            m.SetFloat(SelfIllumId, On("F_TINT_SELF_ILUM") || F("g_flSelfIllumBlendToFull", 0f) >= 0.5f || On("F_FULLBRIGHT") ? 1f : 0f);

            if (vfx != null && vfx.StartsWith("hero") && On("F_ALPHA_TEST"))
            {
                m.EnableKeyword("_MODE_DISSOLVE");
                m.SetTexture("_BaseMap", Tex("TextureColor"));
                m.SetTexture("_MaskMap", Tex("TextureTranslucency"));
                var direction = V("g_vScrollUvDirection", Vector4.zero);
                var scroll = On("F_SCROLL_UV") ? direction * F("g_flScrollUvSpeed", 0f) : Vector4.zero;
                m.SetVector("_Scroll", scroll);
                o.HasScroll = scroll.x != 0f || scroll.y != 0f;
                m.SetColor("_ColorTint", (Color)V("g_vColorTint", Vector4.one));
                m.SetFloat("_Opacity", F("g_flOpacityScale", 1f));
                bool additive = On("F_ADDITIVE_BLEND");
                Blend(m, BlendMode.One, additive ? BlendMode.One : BlendMode.Zero, !additive,
                    additive ? (int)RenderQueue.Transparent : (int)RenderQueue.AlphaTest);
                o.Threshold = F("g_flAlphaTestReference", 0f);
                // DynamicParams: "return 1 - $VAR;" or "return $VAR;".
                var dyn = Regex.Match(text, "\"?g_flAlphaTestReference\"?\\s+\"return\\s+(1\\s*-\\s*)?(\\$\\w+)\\s*;\"");
                if (dyn.Success) { o.ThresholdVariable = dyn.Groups[2].Value; o.ThresholdInverted = dyn.Groups[1].Success; }
            }
            else if (vfx != null && (vfx.StartsWith("global_lit_simple") || vfx.StartsWith("hero")) && On("F_TRANSLUCENT"))
            {
                m.EnableKeyword("_MODE_TEXTURED");
                m.SetTexture("_BaseMap", Tex("TextureColor"));
                m.SetTexture("_MaskMap", Tex("TextureTranslucency"));
                var direction = V("g_vScrollUvDirection", Vector4.zero);
                var scroll = On("F_SCROLL_UV") ? direction * F("g_flScrollUvSpeed", 0f) : Vector4.zero;
                m.SetVector("_Scroll", scroll);
                o.HasScroll = scroll.x != 0f || scroll.y != 0f;
                m.SetColor("_ColorTint", (Color)V("g_vColorTint", Vector4.one));
                m.SetFloat("_Opacity", F("g_flOpacityScale", 1f));
                bool additive = On("F_ADDITIVE_BLEND");
                Blend(m, BlendMode.One, additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha, false, (int)RenderQueue.Transparent);
            }
            else if (vfx != null && (vfx.StartsWith("global_lit_simple") || vfx.StartsWith("hero")) && Tex("TextureColor") is Texture2D baseMap && baseMap != null)
            {
                m.EnableKeyword("_MODE_TEXTURED");
                m.SetTexture("_BaseMap", baseMap);
                m.SetColor("_ColorTint", (Color)V("g_vColorTint", Vector4.one));
                m.SetFloat("_TexAlpha", 0f);
                Blend(m, BlendMode.One, BlendMode.OneMinusSrcAlpha, false, (int)RenderQueue.Transparent);
                m.SetShaderPassEnabled("SRPDefaultUnlit", true);
                var opMat = new Material(m) { name = m.name + " (opaque)", enableInstancing = true };
                Blend(opMat, BlendMode.One, BlendMode.Zero, true, (int)RenderQueue.Geometry);
                o.OpaqueMaterial = opMat;
            }
            else
            {
                if (text != null) Debug.Log($"VFX: override material {vmatPath} ({vfx}) drawn as the ghost stand-in");
                m.EnableKeyword("_MODE_GHOST");
                Blend(m, BlendMode.One, BlendMode.OneMinusSrcAlpha, false, (int)RenderQueue.Transparent);
            }
            VfxPlayer.EnqueueMaterialWarmup(o.Material);
            if (o.OpaqueMaterial != null) VfxPlayer.EnqueueMaterialWarmup(o.OpaqueMaterial);
            return overrides[vmatPath] = o;
        }

        internal static Material CreateParticleModelMaterial(Shader shader, Material source, string namePrefix)
        {
            if (source == null || shader == null) return null;
            var m = new Material(shader) { name = namePrefix + source.name, enableInstancing = true };
            m.EnableKeyword("_MODE_TEXTURED");
            if (source.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", source.GetTexture("_BaseMap"));
            else if (source.HasProperty("_MainTex")) m.SetTexture("_BaseMap", source.GetTexture("_MainTex"));
            if (source.HasProperty("_BaseColor")) m.SetColor("_ColorTint", source.GetColor("_BaseColor"));
            if (source.HasProperty("_Cull")) m.SetFloat("_Cull", source.GetFloat("_Cull"));
            m.SetFloat("_TexAlpha", 0f);
            Blend(m, BlendMode.One, BlendMode.OneMinusSrcAlpha, false, (int)RenderQueue.Transparent);
            m.SetShaderPassEnabled("SRPDefaultUnlit", true);
            return m;
        }

        /// <summary>
        /// A model's own material as drawn by a particle: its base map and colour, tinted and faded by
        /// the particle, with the depth pre-pass so a faded model does not show its own inside.
        /// </summary>
        // shortcut: own materials omit normal maps and shadow casting (they receive shadows, additional
        // lights, and fog via UniversalFragmentPBR in Fbt/ParticleModel); switch back at alpha 1 if it shows.
        Material Own(Material source)
        {
            if (source == null) return null;
            if (own.TryGetValue(source, out var hit)) return hit;
            var m = CreateParticleModelMaterial(shader, source, "VFX model ");
            VfxPlayer.EnqueueMaterialWarmup(m);
            return own[source] = m;
        }

        /// <summary>Single-pass opaque variant of <see cref="Own"/> used when alpha >= 0.999 to skip the SRPDefaultUnlit depth pre-pass.</summary>
        Material OwnOpaque(Material source)
        {
            if (source == null) return null;
            if (ownOpaque.TryGetValue(source, out var hit)) return hit;
            var baseMat = Own(source);
            if (baseMat == null) return null;
            var m = new Material(baseMat) { name = "VFX model (opaque) " + source.name, enableInstancing = true };
            Blend(m, BlendMode.One, BlendMode.Zero, true, (int)RenderQueue.Geometry);
            VfxPlayer.EnqueueMaterialWarmup(m);
            return ownOpaque[source] = m;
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
            foreach (var list in copiesByModel.Values)
                foreach (var c in list) VfxPlayer.DestroySafe(c.Root);
            copiesByModel.Clear();
            usedByModel.Clear();
            foreach (var o in overrides.Values)
            {
                VfxPlayer.DestroySafe(o.Material);
                VfxPlayer.DestroySafe(o.OpaqueMaterial);
            }
            overrides.Clear();
            foreach (var m in own.Values) VfxPlayer.DestroySafe(m);
            own.Clear();
            foreach (var m in ownOpaque.Values) VfxPlayer.DestroySafe(m);
            ownOpaque.Clear();
            hasBindings.Clear();
        }
    }
}
